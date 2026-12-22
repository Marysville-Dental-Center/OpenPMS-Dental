// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ImagingCapture.Settings;
using ImagingCapture.UI;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests {
	///<summary>IMG-DISP-2 (docs/specs/xray-display-rendering.md 4.1, 6.2, 6.3): the two shared device settings DisplayItem and RawCategory, their
	///parsing and checks, the device and file hashes (unchanged without them, pinned; changed with them), Capture settings' line, picker and New...,
	///Test capture's line and record, and Image Info's words. No database: fake stores and temporary files, fictional names.</summary>
	[TestClass]
	public class DisplaySettingsTests {
		private string _tempDir;
		private string _path;
		private FakeCaptureSettingsStore _store;
		private FakeDeviceSettingsStore _deviceStore;
		private List<ImageCategoryItem> _listCategories;
		private List<string> _listCreated;

		[TestInitialize]
		public void Init() {
			_tempDir=Path.Combine(Path.GetTempPath(),"DisplaySettingsTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_tempDir);
			_path=Path.Combine(_tempDir,"capture.ini");
			File.WriteAllBytes(_path,new UTF8Encoding(false).GetBytes("[Session]\r\nEnabled=1\r\n[Device.12]\r\nBits=16\r\n"));
			_store=new FakeCaptureSettingsStore();
			_deviceStore=new FakeDeviceSettingsStore { LogStore=_store };
			_listCategories=new List<ImageCategoryItem> {
				new ImageCategoryItem(20,"X-Rays","X",false),
				new ImageCategoryItem(21,"Photos","P",false),
				new ImageCategoryItem(31,"X-ray originals","",false),
				new ImageCategoryItem(32,"Old originals","",true),
			};
			_listCreated=new List<string>();
		}

		[TestCleanup]
		public void Cleanup() {
			try {
				Directory.Delete(_tempDir,true);
			}
			catch {
			}
		}

		private CaptureSettingsModel Model() {
			CaptureSettingsModel model=new CaptureSettingsModel(new CaptureSettingsDevice { ImagingDeviceNum=12,Description="Intraoral sensor",
				TwainName="Example Sensor DS" },new CaptureSettingsServices {
					Store=_store,
					FuncLoadConfig=() => LocalCaptureConfig.Load(_path),
					FuncGetComputerName=() => "OPERATORY1",
					FuncNow=() => new DateTime(2026,12,2,9,30,0),
					DeviceSettingsStore=_deviceStore,
					CategoryRule=new ImageCategoryRule(() => _listCategories),
					FuncGetMountTemplates=() => new List<MountTemplateCategory> { new MountTemplateCategory { Description="FMX",DefaultCat=20 } },
					FuncCreateImageCategory=name => {
						_listCreated.Add(name);
						_listCategories.Add(new ImageCategoryItem(40,name,"",false));
						return 40;
					},
				});
			model.Load();
			return model;
		}

		#region Parsing
		[TestMethod]
		public void DisplayItem_HexInTheCustomRangeOnly() {
			string reason;
			Assert.AreEqual((ushort)0x8001,TwainCaptureOptions.ParseDisplayItem("0x8001",out reason));
			Assert.AreEqual((ushort)0x8001,TwainCaptureOptions.ParseDisplayItem("8001",out reason));
			Assert.AreEqual((ushort)0xFFFF,TwainCaptureOptions.ParseDisplayItem("0xffff",out reason));
			Assert.IsNull(TwainCaptureOptions.ParseDisplayItem("",out reason));
			Assert.AreEqual("",reason,"Empty is off, with no reason.");
			foreach(string value in new[] { "0x124B","0x7FFF","0x10000","zz","0x","-1","8001 2" }) {
				Assert.IsNull(TwainCaptureOptions.ParseDisplayItem(value,out reason),value);
				Assert.AreNotEqual("",reason,value);
			}
			LocalCaptureConfig config=LocalCaptureConfig.Load((string)null);
			config.Set("Device.12","DisplayItem","0x124B");
			TwainCaptureOptions options=TwainCaptureOptions.FromConfig(config,12);
			Assert.IsNull(options.DisplayItem,"A standard TWEI_ number is refused.");
			Assert.IsTrue(options.ListWarnings.Any(x => x.Contains("DisplayItem")));
		}

		[TestMethod]
		public void RawCategory_DigitsAboveZeroOnly() {
			Assert.AreEqual(31,DeviceSettingsState.ParseRawCategory("31"));
			Assert.AreEqual(0,DeviceSettingsState.ParseRawCategory("0"));
			Assert.AreEqual(0,DeviceSettingsState.ParseRawCategory("-3"));
			Assert.AreEqual(0,DeviceSettingsState.ParseRawCategory("3a"));
			Assert.AreEqual(0,DeviceSettingsState.ParseRawCategory(""));
		}

		[TestMethod]
		public void DeviceRows_DisplayKeysShared_AndCheckedAsUntrustedText() {
			List<ImagingDeviceSetting> listRows=new List<ImagingDeviceSetting> {
				new ImagingDeviceSetting { ImagingDeviceNum=12,SettingKey="Bits",SettingValue="16" },
				new ImagingDeviceSetting { ImagingDeviceNum=12,SettingKey="DisplayItem",SettingValue="0x8001" },
				new ImagingDeviceSetting { ImagingDeviceNum=12,SettingKey="RawCategory",SettingValue="31" },
				new ImagingDeviceSetting { ImagingDeviceNum=12,SettingKey="Stored",SettingValue="1" },
			};
			DeviceSettingsState state=DeviceSettingsState.FromRows(12,listRows);
			Assert.IsTrue(state.IsStored,state.Error);
			Assert.AreEqual("0x8001",state.GetValue("DisplayItem"));
			listRows[1].SettingValue="0x124B";
			Assert.IsFalse(DeviceSettingsState.FromRows(12,listRows).IsStored,"A standard item refuses the device's values as a whole.");
			listRows[1].SettingValue="0x8001";
			listRows[2].SettingValue="x";
			Assert.IsFalse(DeviceSettingsState.FromRows(12,listRows).IsStored);
			Assert.IsTrue(DeviceSettingsKeys.IsFixedKey("rawcategory"));
			Assert.IsFalse(DeviceSettingsKeys.IsImageKey("DisplayItem"));
		}
		#endregion Parsing

		#region Hashes
		[TestMethod]
		public void DeviceHash_UnchangedWithoutTheKeys_Pinned_ChangedWithEither() {
			Dictionary<string,string> dictValues=new Dictionary<string,string> { { "Bits","16" },{ "ByteOrder16","LE" } };
			//The text of capture-device-settings/1 as DEVSET wrote it, pinned: a device without the display keys keeps its hash.
			string textBefore="capture-device-settings/1\nDevice=12\nDevice.Bits=16\nDevice.ByteOrder16=le\nDevice.Polarity=\nPerComputerKeys=\n";
			Assert.AreEqual(textBefore,DeviceSettingsHash.GetCanonicalText(12,dictValues,new List<string>()));
			Assert.AreEqual(GatedSettingsHash.ComputeFromCanonicalText(textBefore),DeviceSettingsHash.Compute(12,dictValues,new List<string>()));
			string hashBefore=DeviceSettingsHash.Compute(12,dictValues,new List<string>());
			dictValues["DisplayItem"]="0x8001";
			string hashItem=DeviceSettingsHash.Compute(12,dictValues,new List<string>());
			Assert.AreNotEqual(hashBefore,hashItem,"Turning it on changes the device's hash, so its Test capture record goes stale.");
			dictValues["RawCategory"]="31";
			Assert.AreNotEqual(hashItem,DeviceSettingsHash.Compute(12,dictValues,new List<string>()));
			StringAssert.Contains(DeviceSettingsHash.GetCanonicalText(12,dictValues,new List<string>()),"Device.DisplayItem=0x8001\nDevice.RawCategory=31\n");
		}

		[TestMethod]
		public void FileHash_UnchangedWithoutTheKeys_ChangedWithThem_AndGated() {
			LocalCaptureConfig config=LocalCaptureConfig.Load(_path);
			string textBefore=GatedSettingsHash.GetCanonicalText(config,12);
			Assert.IsFalse(textBefore.Contains("displayitem"),"Without them the text is what it was.");
			config.Set("Device.12","DisplayItem","0x8001");
			config.Set("Device.12","RawCategory","31");
			string textAfter=GatedSettingsHash.GetCanonicalText(config,12);
			StringAssert.Contains(textAfter,"Device.displayitem=0x8001\n");
			StringAssert.Contains(textAfter,"Device.rawcategory=31\n");
			Assert.IsTrue(GatedSettingsHash.IsGatedKey("Device.12","DisplayItem"));
			Assert.IsTrue(GatedSettingsHash.IsGatedKey("Device.12","RawCategory"));
		}
		#endregion Hashes

		#region Capture settings
		[TestMethod]
		public void CaptureSettings_LineOffThenOn_TheRowsAllComputers() {
			CaptureSettingsModel model=Model();
			Assert.AreEqual(CaptureSettingsModel.TextDisplayOff,model.GetDisplayImageText());
			Assert.AreEqual(CaptureSettingShareKind.Fixed,model.RowDisplayItem.ShareKind,"Shared like Bits (owner, Q2).");
			Assert.AreEqual(CaptureSettingShareKind.Fixed,model.RowRawCategory.ShareKind);
			Assert.IsTrue(model.RowDisplayItem.Def.IsGated);
			model.SetText(model.ListRows.ToList().IndexOf(model.RowDisplayItem),"0x8001");
			Assert.AreEqual(CaptureSettingsModel.TextDisplayOff,model.GetDisplayImageText(),"Both are needed.");
			model.SetText(model.ListRows.ToList().IndexOf(model.RowRawCategory),"31");
			Assert.AreEqual("16-bit originals are kept in \"X-ray originals\"; staff work with the sensor software's display image.",model.GetDisplayImageText());
			Assert.IsTrue(model.IsDisplayChanged);
			model.SetText(model.ListRows.ToList().IndexOf(model.RowDisplayItem),"0x124B");
			StringAssert.Contains(model.RowDisplayItem.Problem,"custom range");
		}

		[TestMethod]
		public void CaptureSettings_Picker_HiddenOnlyWhenCurrent_PictureWarning_MountDefaultRefused() {
			CaptureSettingsModel model=Model();
			int idx=model.ListRows.ToList().IndexOf(model.RowRawCategory);
			CollectionAssert.AreEqual(new long[] { 20,21,31 },model.GetRawCategoryChoices().Select(x => x.DefNum).ToList());
			model.SetText(idx,"32");
			CollectionAssert.AreEqual(new long[] { 20,21,31,32 },model.GetRawCategoryChoices().Select(x => x.DefNum).ToList(),"The current one if hidden.");
			Assert.AreEqual("",model.RowRawCategory.Problem);
			model.SetText(idx,"21");
			StringAssert.Contains(model.GetRawCategoryWarning(),"patient picture");
			model.SetText(idx,"20");
			StringAssert.Contains(model.RowRawCategory.Problem,"default category of the mount template \"FMX\"");
			model.SetText(idx,"99");
			StringAssert.Contains(model.RowRawCategory.Problem,"not an image category that exists");
		}

		[TestMethod]
		public void CaptureSettings_New_RefusesBlankAndExisting_CreatesAnother() {
			CaptureSettingsModel model=Model();
			StringAssert.Contains(model.CreateRawCategory(" "),"Type a name");
			StringAssert.Contains(model.CreateRawCategory("x-ray ORIGINALS"),"already exists");
			Assert.AreEqual("",model.CreateRawCategory("Originals 2026"));
			CollectionAssert.AreEqual(new[] { "Originals 2026" },_listCreated);
			Assert.AreEqual("40",model.RowRawCategory.Text,"Selected in the row.");
			_store.HashSetPermsDenied.Add(EnumPermType.DefEdit);
			StringAssert.Contains(model.CreateRawCategory("Another"),"no category was created","Setup > Definitions asks DefEdit, so New... does.");
			_store.IsAuthorizedResult=false;
			StringAssert.Contains(model.CreateRawCategory("Another"),"Setup");
			CollectionAssert.AreEqual(new[] { "Originals 2026" },_listCreated);
		}
		#endregion Capture settings

		#region Image Info and Test capture
		[TestMethod]
		public void ImageInfoWords_RenderingAndOrientation() {
			DocumentPair documentPair=new DocumentPair { Rendering="vendor8-hd",Adjustments="rotate=90;flip=h;sharpen=2" };
			Assert.AreEqual("vendor8-hd, sharpen 2, rotated 90 degrees and mirrored left to right",DocumentPairText.DescribeRendering(documentPair));
			Assert.AreEqual("The display image was rotated 90 degrees and mirrored left to right by the sensor software.",
				DocumentPairText.DescribeOrientationDifference(documentPair));
			Assert.AreEqual("rendering not reported",DocumentPairText.DescribeRendering(new DocumentPair()));
			Assert.AreEqual("",DocumentPairText.DescribeOrientationDifference(new DocumentPair { Adjustments="sharpen=2" }));
			Assert.AreEqual("mirrored top to bottom",DocumentPairText.DescribeAdjustments("flip=v"));
		}

		[TestMethod]
		public void VerificationRecord_DisplayKeys_RoundTrip_OnlyWhenSet() {
			CaptureVerificationRecord record=new CaptureVerificationRecord { ImagingDeviceNum=12,DisplayItem="0x8001",Display="received",
				ImageSettingsHash=new string('a',64),DriverIdentity=new TwainDriverIdentity("Example Sensor DS",1,5,"1.5.0") };
			CaptureVerificationRecord read;
			Assert.IsTrue(CaptureVerificationRecord.TryParse(record.ToLogText(),out read));
			Assert.AreEqual("0x8001",read.DisplayItem);
			Assert.AreEqual("received",read.Display);
			Assert.IsFalse(new CaptureVerificationRecord { ImagingDeviceNum=12 }.ToLogText().Contains("displayItem"),"Other records read as before.");
		}
		#endregion Image Info and Test capture
	}
}
