// IMG-16ALL slice 1 (docs/specs/xray-16bit-originals.md, section 11), through the windows themselves, never shown: the double-click on a DICOM X-ray in the
// Chart's image strip, Copy, and Export with its Save dialog answered by the test. The user's clipboard is not touched and no dialog or message box
// opens. A scratch database and folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class DicomXrayWindowsDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private string _atoZ="";
		private Patient _patient=new Patient();
		private Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			_atoZ=Path.Combine(Path.GetTempPath(),"bproc_dicomwin_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			for(char c='A';c<='Z';c++) {
				Directory.CreateDirectory(Path.Combine(_atoZ,c.ToString()));
			}
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.DocPath,_atoZ);
			_patient=PatientT.CreatePatient(suffix:"DicomWindows",lName:"Sample",fName:"Jane");
			long userGroupNum=UserGroupT.CreateUserGroup("Dicom windows group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in new[] { EnumPermType.ImagingModule,EnumPermType.ImageExport,EnumPermType.ImageCreate }) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			PrefT.RevertPrefChanges();
			Directory.Delete(_atoZ,true);
		}

		///<summary>300 x 200, seen through its window: the left half black, the right half white.</summary>
		private Document ImportXray() {
			Document document=ImageStore.Import(SyntheticDicom.Gray16(300,200,(x,y) => (ushort)((x<150 ? 100 : 150)*256)),
				Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,ImageType.Radiograph,_patient,"application/dicom",".dcm");
			Document documentOld=document.Copy();
			document.WindowingMin=100;
			document.WindowingMax=150;
			Documents.Update(document,documentOld);
			return Documents.GetByNum(document.DocNum);
		}

		private void OnDisplay(NodeTypeAndKey nodeTypeAndKey,Action<ControlImageDisplay> action) {
			List<string> listMessages=WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(700,600) };
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,Size=new Size(600,500),
					PatFolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath()) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImageDisplay.CreateControl();
				if(nodeTypeAndKey.NodeType==EnumImageNodeType.Document) {//as ControlImages.SelectTreeNode1
					controlImageDisplay.SetDocumentShowing(0,Documents.GetByNum(nodeTypeAndKey.PriKey));
				}
				controlImageDisplay.SelectTreeNode2(nodeTypeAndKey);
				WindowRig.WaitForPictures(controlImageDisplay);
				action(controlImageDisplay);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		private static void AssertThroughItsWindow(string path,ImageFormat imageFormat,string message) {
			using Bitmap bitmap=new Bitmap(path);
			Assert.AreEqual(imageFormat.Guid,bitmap.RawFormat.Guid,message+": the file is what its name says.");
			Assert.IsTrue(bitmap.GetPixel(bitmap.Width/4,bitmap.Height/2).R<20,message);
			Assert.IsTrue(bitmap.GetPixel(bitmap.Width*3/4,bitmap.Height/2).R>235,message);
		}

		[TestMethod]
		public void Copy_GivesOtherProgramsAJpegFileAndAPicture() {
			Document document=ImportXray();
			System.Windows.DataObject? dataObject=null;
			string pathCopy="";
			OnDisplay(new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum),controlImageDisplay => {
				WindowRig.Set(controlImageDisplay,"_actionSetClipboard",(Action<System.Windows.DataObject>)(x => dataObject=x));
				controlImageDisplay.ToolBarCopy_Click(this,EventArgs.Empty);
				Assert.IsNotNull(dataObject,"Nothing was copied.");
				pathCopy=((string[])dataObject!.GetData(DataFormats.FileDrop)).Single();
				Assert.IsTrue(dataObject.GetDataPresent(DataFormats.Bitmap));
			});
			try {
				Assert.AreEqual(".jpg",Path.GetExtension(pathCopy),"It was a JPEG named .dcm, or the DICOM file.");
				AssertThroughItsWindow(pathCopy,ImageFormat.Jpeg,"The file for other programs");
			}
			finally {
				File.Delete(pathCopy);
			}
		}

		[TestMethod]
		public void Export_ASingleXray_OffersAJpegFirst_AndDicom() {
			Export(ImportXray(),null);
		}

		[TestMethod]
		public void Export_AnXrayInASlot_OffersAJpegFirst_AndDicom() {
			Mount mount=new Mount { PatNum=_patient.PatNum,DocCategory=Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,DateCreated=DateTime.Now,Description="One",Note="",
				Width=320,Height=220,ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=1,Xpos=10,Ypos=10,Width=300,Height=200,ToothNumbers="",TextShowing="" });
			Document document=ImportXray();
			Document documentOld=document.Copy();
			document.MountItemNum=MountItems.GetItemsForMount(mount.MountNum).Single().MountItemNum;
			Documents.Update(document,documentOld);
			Export(document,mount);
		}

		private void Export(Document document,Mount? mount) {
			string folder=Path.Combine(_atoZ,"export");
			Directory.CreateDirectory(folder);
			OnDisplay(mount==null ? new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum) : new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum),
				controlImageDisplay => {
					if(mount!=null) {
						controlImageDisplay.SetIdxSelectedInMount(0);
						Assert.IsTrue(controlImageDisplay.IsMountItemSelected());
					}
					string fileName="";
					string suggested="";
					string filter="";
					int countDone=0;
					WindowRig.Set(controlImageDisplay,"_funcShowSaveDialog",(Func<SaveFileDialog,DialogResult>)(saveFileDialog => {
						suggested=saveFileDialog.FileName;
						filter=saveFileDialog.Filter;
						saveFileDialog.FileName=Path.Combine(folder,fileName);
						return DialogResult.OK;
					}));
					WindowRig.Set(controlImageDisplay,"_actionShowExportDone",(Action)(() => countDone++));
					foreach((string name,ImageFormat imageFormat) in new[] { ("a.jpg",ImageFormat.Jpeg),("b.png",ImageFormat.Png),("c.tiff",ImageFormat.Tiff),("d.bmp",ImageFormat.Bmp) }) {
						fileName=name;
						controlImageDisplay.ToolBarExport_Click();
						AssertThroughItsWindow(Path.Combine(folder,name),imageFormat,name);
					}
					Assert.AreEqual(Path.ChangeExtension(document.FileName,".jpg"),suggested,"A JPEG is offered.");
					StringAssert.StartsWith(filter,"JPEG picture|*.jpg|");
					fileName="e.dcm";
					controlImageDisplay.ToolBarExport_Click();
					CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath()),document.FileName)),
						File.ReadAllBytes(Path.Combine(folder,"e.dcm")),"DICOM is the stored file.");
					Assert.AreEqual(5,countDone);
				});
		}

		[TestMethod]
		public void Chart_DoubleClickOnADicomXray_OpensItInImages() {
			Document document=ImportXray();
			EventArgsImageClick? eventArgsImageClick=null;
			List<string> listMessages=WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(900,700) };
				ControlChart controlChart=new ControlChart();
				form.Controls.Add(controlChart);
				ListView listView=WindowRig.Get<ListView>(controlChart,"listViewImages");
				controlChart.Pd=new PatientData { PatNum=_patient.PatNum,ListDocuments=new List<Document> { document } };
				WindowRig.Set(controlChart,"_patFolder","Z:\\does-not-exist");//handed to Windows, it would fail with a message
				Type typeInfo=typeof(ControlChart).GetNestedType("ImageInfo",BindingFlags.NonPublic)!;
				object imageInfo=Activator.CreateInstance(typeInfo,nonPublic:true)!;
				typeInfo.GetField("DocNum",FLAGS)!.SetValue(imageInfo,document.DocNum);
				IList listInfos=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(typeInfo))!;
				listInfos.Add(imageInfo);
				WindowRig.Set(controlChart,"_listImageInfos",listInfos);
				listView.Items.Clear();
				listView.Items.Add("X-ray");
				Assert.AreNotEqual(IntPtr.Zero,listView.Handle);
				listView.Items[0].Selected=true;
				Assert.AreEqual(1,listView.SelectedIndices.Count);
				controlChart.EventImageClick+=(sender,e) => eventArgsImageClick=e;
				WindowRig.Call(controlChart,"listViewImages_DoubleClick");
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsNotNull(eventArgsImageClick,"It was handed to Windows, not to Images.");
			Assert.AreEqual(document.DocNum,eventArgsImageClick!.DocNum);
			Assert.AreEqual(_patient.PatNum,eventArgsImageClick.PatNum);
		}
	}
}
