// The texts that Capture settings and Test capture write into the Audit Trail, side by side with what the program reads from them
// (docs/specs/api-images-forms.md, "The settings of a device, and what a capture checks them with"). The test checks each example;
// with OPMS_CAPTURE_LOG_TEXTS naming a file it writes them there too, as JSON. One list for each kind of entry (Examples). Made-up devices and computers only. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using ImagingCapture.Session;
using ImagingCapture.Settings;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests {
	[TestClass]
	public class CaptureLogTextsTests {
		public const string VARIABLE_FILE="OPMS_CAPTURE_LOG_TEXTS";
		private const long DEVICE=12;
		private const string COMPUTER="OPERATORY2";
		private const string KEY_XRAY="Source.Sensor.XRaySource";
		private const string KEY_USB="Source.Sensor.UsbDevice";
		private static readonly DateTime _dateTimeSaved=new DateTime(2026,12,1,8,30,5);
		///<summary>Of nothing in particular: a reader compares them and never reckons them.</summary>
		private static readonly string _hashFile=GatedSettingsHash.ComputeFromCanonicalText("the settings of a computer");
		private static readonly string _hashImage=GatedSettingsHash.ComputeFromCanonicalText("the settings of the image");
		private static readonly string _hashDevice=GatedSettingsHash.ComputeFromCanonicalText("the settings that all computers share");

		///<summary>One text. Facts: what is to be read from it, null when nothing.</summary>
		private sealed class Example {
			public string Name { get; set; }
			public string Kind { get; set; }
			public long ImagingDeviceNum { get; set; }
			public string LogText { get; set; }
			public object Facts { get; set; }
		}

		private sealed class DeviceSettingsSaved {
			public string ComputerName { get; set; }
			public string DeviceSettingsHash { get; set; }
			public List<SettingValuePair> Values { get; set; }
			public List<string> PerComputerKeys { get; set; }
		}

		private sealed class SettingsSaved {
			public string ComputerName { get; set; }
			public string SettingsHash { get; set; }
			public List<SettingValuePair> Values { get; set; }
		}

		///<summary>A test capture.</summary>
		private sealed class Tested {
			public string ComputerName { get; set; }=COMPUTER;
			public string SourceName { get; set; }="Example Sensor DS";
			public string DriverProductName { get; set; }="Example Sensor DS";
			public string DriverVersion { get; set; }="2.5";
			public string DriverVersionInfo { get; set; }="2.5.0 build 7";
			public string ImageSettingsHash { get; set; }=_hashImage;
			public string DeviceSettingsHash { get; set; }
			public int BitsRequested { get; set; }=16;
			public int? BitDepthInEffect { get; set; }=16;
			public int BitsDelivered { get; set; }=16;
			public string TransferMechanism { get; set; }="Memory";
			public string ByteOrderCheck { get; set; }="LooksRight";
			public bool IsByteOrderConfirmed { get; set; }=true;
			public string Polarity { get; set; }="AsDelivered";
			public string PixelFlavor { get; set; }="Chocolate";
			public bool IsPolarityConfirmed { get; set; }=true;
			public int? MaxValue { get; set; }=61000;

			public Tested With(Action<Tested> actionChange) {
				Tested tested=(Tested)MemberwiseClone();
				actionChange(tested);
				return tested;
			}
		}

		private sealed class SettingValuePair {
			public string SettingKey { get; set; }
			public string SettingValue { get; set; }
		}

		///<summary>Every kind that has examples. Another kind is one list more, and its reader in ReadFacts.</summary>
		private static List<Example> Examples() {
			return ExamplesSettings().Concat(ExamplesDeviceSettings()).Concat(ExamplesTest()).ToList();
		}

		///<summary>What the program reads from the text for this device, as its checks do (the latest entry of the device, for the settings of one computer of that computer too), or null.
		///</summary>
		private static object ReadFacts(string kind,long imagingDeviceNum,string logText) {
			SecurityLog securityLog=new SecurityLog { SecurityLogNum=1,FKey=imagingDeviceNum,PermType=EnumPermType.Setup,LogDateTime=_dateTimeSaved,LogText=logText };
			switch(kind) {
				case "DeviceSettingsSaved":
					DeviceSettingsLogEntry entry=DeviceSettingsLogEntry.FindLatest(new[] { securityLog },imagingDeviceNum);
					return entry==null ? null : FactsOf(entry);
				case "SettingsSaved":
					CaptureSettingsLogEntry entryComputer;
					//The computer is the one that the text names: the check asks for the entries of its own.
					entryComputer=CaptureSettingsLogEntry.TryParse(logText,out entryComputer)
						? CaptureSettingsLogEntry.FindLatest(new[] { securityLog },imagingDeviceNum,entryComputer.ComputerName) : null;
					return entryComputer==null ? null : new SettingsSaved { ComputerName=entryComputer.ComputerName,SettingsHash=entryComputer.GatedSettingsHash,
						Values=entryComputer.DictGatedValues.Select(x => new SettingValuePair { SettingKey=x.Key,SettingValue=x.Value }).ToList() };
				case "Test":
					CaptureVerificationRecord record=CaptureVerificationRecords.FindLatest(new[] { securityLog },imagingDeviceNum);
					return record==null || record.IsLegacyFormat ? null : new Tested { ComputerName=record.ComputerName,SourceName=record.SourceName,
						DriverProductName=record.DriverIdentity.ProductName,DriverVersion=record.DriverIdentity.VersionText,DriverVersionInfo=record.DriverIdentity.Info,
						ImageSettingsHash=record.ImageSettingsHash,DeviceSettingsHash=record.DeviceSettingsHash=="" ? null : record.DeviceSettingsHash,
						BitsRequested=record.BitsRequested,BitDepthInEffect=record.BitDepthInEffect,BitsDelivered=record.BitsDelivered,TransferMechanism=record.TransferMechanism,
						ByteOrderCheck=record.ByteOrderCheck,IsByteOrderConfirmed=record.IsByteOrderConfirmed,Polarity=record.Polarity,PixelFlavor=record.PixelFlavor,
						IsPolarityConfirmed=record.IsPolarityConfirmed,MaxValue=record.MaxValue };
				default:
					throw new ArgumentOutOfRangeException(nameof(kind),kind);
			}
		}

		private static DeviceSettingsSaved FactsOf(DeviceSettingsLogEntry entry) {
			return Facts(entry.ComputerName,entry.DeviceSettingsHash,entry.DictValues.Select(x => x.Key+"="+x.Value).ToArray(),entry.ListPerComputerKeys.ToArray());
		}

		///<summary>arrayValues: "Key=value", split at the first '='.</summary>
		private static DeviceSettingsSaved Facts(string computerName,string hash,string[] arrayValues,params string[] arrayPerComputerKeys) {
			return new DeviceSettingsSaved {
				ComputerName=computerName,
				DeviceSettingsHash=hash,
				Values=arrayValues.Select(x => new SettingValuePair { SettingKey=x.Substring(0,x.IndexOf('=')),SettingValue=x.Substring(x.IndexOf('=')+1) }).ToList(),
				PerComputerKeys=arrayPerComputerKeys.ToList(),
			};
		}

		[TestMethod]
		public void EveryText_IsReadAsTheExampleSays() {
			List<Example> listExamples=Examples();
			CollectionAssert.AllItemsAreUnique(listExamples.Select(x => x.Kind+": "+x.Name).ToList());
			foreach(Example example in listExamples) {
				Assert.AreEqual(ToJson(example.Facts),ToJson(ReadFacts(example.Kind,example.ImagingDeviceNum,example.LogText)),example.Kind+": "+example.Name);
			}
			foreach(IGrouping<string,Example> grouping in listExamples.GroupBy(x => x.Kind)) {
				Assert.IsTrue(grouping.Any(x => x.Facts==null) && grouping.Any(x => x.Facts!=null),grouping.Key);
			}
			string file=Environment.GetEnvironmentVariable(VARIABLE_FILE);
			if(!string.IsNullOrWhiteSpace(file)) {
				File.WriteAllText(file,ToJson(listExamples)+"\n",new UTF8Encoding(false));
			}
		}

		private static string ToJson(object value) {
			return JsonSerializer.Serialize(value,new JsonSerializerOptions { WriteIndented=true }).Replace("\r\n","\n");
		}

		#region Capture settings saved
		///<summary>arrayValues: "Section.Key=value" as in GatedSettingsHash's names, split at the first '='.</summary>
		private static CaptureSettingsLogEntry EntryComputer(params string[] arrayValues) {
			return new CaptureSettingsLogEntry {
				ImagingDeviceNum=DEVICE,
				DeviceDescription="Sensor, operatory 2",
				ComputerName=COMPUTER,
				FilePath=@"C:\ProgramData\OpenPmsDental\capture.ini",
				GatedSettingsHash=_hashFile,
				DateTimeSaved=_dateTimeSaved,
				Note="Saved in Capture settings.",
				DictGatedValues=arrayValues.ToDictionary(x => x.Substring(0,x.IndexOf('=')),x => x.Substring(x.IndexOf('=')+1),StringComparer.OrdinalIgnoreCase),
			};
		}

		private static SettingsSaved FactsComputer(string computerName,params string[] arrayValues) {
			return new SettingsSaved { ComputerName=computerName,SettingsHash=_hashFile,Values=Facts("","",arrayValues).Values };
		}

		private static List<Example> ExamplesSettings() {
			List<Example> listExamples=new List<Example>();
			void Add(string name,string text,SettingsSaved facts,long imagingDeviceNum=DEVICE) {
				listExamples.Add(new Example { Name=name,Kind="SettingsSaved",ImagingDeviceNum=imagingDeviceNum,LogText=text,Facts=facts });
			}
			string[] arrayValues={ "Session.Enabled=1","Session.IdleDisableMinutes=","Twain.Allow16Bit=1","Twain.RestrictSources=","Twain.AllowedSources=Example Sensor DS|Example Camera DS",
				"Device.Bits=16","Device.Polarity=AsDelivered" };
			//The forms that the releases have written.
			CaptureSettingsLogEntry entry=EntryComputer(arrayValues);
			entry.ListChanges.Add(new CaptureSettingChange { Section="Twain",Key="Allow16Bit",OldValue="0",NewValue="1",IsGated=true });
			entry.ListChanges.Add(new CaptureSettingChange { Section="Keys",Key="Next",OldValue="",NewValue="F9" });
			string logText=entry.ToLogText();
			Add("the first save on a computer, with empty values",logText,FactsComputer(COMPUTER,arrayValues));
			entry=EntryComputer(arrayValues);
			entry.PreviousGatedSettingsHash=GatedSettingsHash.ComputeFromCanonicalText("before");
			entry.ListChanges.Add(new CaptureSettingChange { Section="Device.12",Key="Bits",OldValue="8",NewValue="16",IsGated=true,IsChangedOutside=true });
			Add("a save that accepts a value changed outside the program",entry.ToLogText(),FactsComputer(COMPUTER,arrayValues));
			entry=EntryComputer();
			entry.DeviceDescription="";
			entry.FilePath="";
			entry.Note="";
			Add("nothing but the device, the computer and the hash",entry.ToLogText(),FactsComputer(COMPUTER));
			string[] arrayDevice={ "Device.SettingsCap=0x8124","Device.DisplayItem=0x8123","Device.RawCategory=345","Device.Source.Image.Filter=Endo","Device.Source.Sensor.XRaySource=Wall" };
			Add("the driver's own settings and the display image",EntryComputer(arrayDevice).ToLogText(),FactsComputer(COMPUTER,arrayDevice));
			//Values.
			string[] arraySpecial={ "Twain.AllowedSources=50% ; a=b","Device.Source.Image.Script=line 1\r\nline 2","Device.Source.Image.Wild=%3B%25 %0d" };
			entry=EntryComputer(arraySpecial);
			entry.DeviceDescription="Sensor; 100% = \"best\"";
			Add("percent, semicolon, equals sign and line ends in values",entry.ToLogText(),FactsComputer(COMPUTER,arraySpecial));
			string[] arrayCase={ "Device.Bits=16","Twain.AllowedSources=\u00c9t\u00e9 \u4e2d WALL left" };
			Add("capitals and letters of other languages stay as they are",EntryComputer(arrayCase).ToLogText(),FactsComputer(COMPUTER,arrayCase));
			Add("blanks and a line end around a value and a key",logText+"; Gated.Device.Headless =  1 %0A ",FactsComputer(COMPUTER,arrayValues.Concat(new[] { "Device.Headless=1" }).ToArray()));
			Add("an equals sign that was not encoded belongs to the value",logText+"; Gated.Device.Headless=a=b",FactsComputer(COMPUTER,arrayValues.Concat(new[] { "Device.Headless=a=b" }).ToArray()));
			//Keys.
			Add("a value twice: the last one counts, in the place of the first",logText+"; Gated.Session.Enabled=0",
				FactsComputer(COMPUTER,new[] { "Session.Enabled=0" }.Concat(arrayValues.Skip(1)).ToArray()));
			Add("the computer twice: the last one counts",logText+"; Computer=OPERATORY3",FactsComputer("OPERATORY3",arrayValues));
			Add("keys in small letters, and their own letters kept",CaptureSettingsLogEntry.LogPrefix+"device=12; computer="+COMPUTER+"; gatedsettingshash="+_hashFile
				+"; gated.device.bits=16; GATED.Device.Polarity=Invert",FactsComputer(COMPUTER,"device.bits=16","Device.Polarity=Invert"));
			Add("a key that is not known, a part without a key, and Gated. without a name",logText+"; Later=1; ; loose; =x; Gated.=1",FactsComputer(COMPUTER,arrayValues));
			Add("the computer in small letters",logText.Replace("Computer="+COMPUTER,"Computer="+COMPUTER.ToLowerInvariant()),FactsComputer(COMPUTER.ToLowerInvariant(),arrayValues));
			Add("the hash in capitals",logText.Replace(_hashFile,_hashFile.ToUpperInvariant()),FactsComputer(COMPUTER,arrayValues));
			//Cut or foreign.
			Add("cut inside a value: the values are not the ones saved, the hash is",logText.Substring(0,logText.Length-2),
				FactsComputer(COMPUTER,arrayValues.Take(arrayValues.Length-1).Concat(new[] { "Device.Polarity=AsDeliver" }).ToArray()));
			Add("cut inside the hash",logText.Substring(0,logText.IndexOf(_hashFile,StringComparison.Ordinal)+40),null);
			Add("cut before the hash",logText.Substring(0,logText.IndexOf("; GatedSettingsHash=",StringComparison.Ordinal)),null);
			Add("nothing after the beginning",CaptureSettingsLogEntry.LogPrefix,null);
			Add("no device",logText.Replace("Device=12; ",""),null);
			Add("no computer",logText.Replace("Computer="+COMPUTER+"; ",""),null);
			Add("an empty computer",logText.Replace("Computer="+COMPUTER+"; ","Computer= ; "),null);
			Add("the number of another device",logText,null,imagingDeviceNum:13);
			Add("a device that is no number",logText.Replace("Device=12;","Device=twelve;"),null);
			Add("a later version of the text",logText.Replace("(capture-settings/1)","(capture-settings/2)"),null);
			Add("something before the beginning"," "+logText,null);
			Add("another kind of entry",EntryDevice(new[] { "Bits=16" }).ToLogText(),null);
			Add("an empty text","",null);
			return listExamples;
		}
		#endregion Capture settings saved

		#region Capture verification record
		///<summary>A test on 16 bits that was found good, as new Tested() has it.</summary>
		private static CaptureVerificationRecord Record(Action<CaptureVerificationRecord> actionChange=null) {
			CaptureVerificationRecord record=new CaptureVerificationRecord {
				ImagingDeviceNum=DEVICE,DeviceDescription="Sensor, operatory 2",SourceName="Example Sensor DS",SourceProductName="Example Sensor DS",
				DriverIdentity=new TwainDriverIdentity("Example Sensor DS",2,5,"2.5.0 build 7"),ComputerName=COMPUTER,ImageSettingsHash=_hashImage,GatedSettingsHash=_hashFile,
				DateTimeVerified=_dateTimeSaved,BitsRequested=16,BitDepthInEffect=16,BitsDelivered=16,TransferMechanism="Memory",Width=1300,Height=1706,XDpi=1270,YDpi=1270.5,ByteOrder16="LE",
				ByteOrderCheck="LooksRight",IsByteOrderConfirmed=true,Polarity="AsDelivered",PixelFlavor="Chocolate",IsPolarityConfirmed=true,MinValue=12,MaxValue=61000,EffectiveBitsMeasured=16,
				EffectiveBitsReported=14,BitsStoredRule=16,WindowLow=100,WindowHigh=60000,Serial="SN-0001",Model="Size 2",DsVersion="2.5",IsMetadataPresent=true,
			};
			actionChange?.Invoke(record);
			return record;
		}

		private static List<Example> ExamplesTest() {
			List<Example> listExamples=new List<Example>();
			void Add(string name,string text,Tested tested,long imagingDeviceNum=DEVICE) {
				listExamples.Add(new Example { Name=name,Kind="Test",ImagingDeviceNum=imagingDeviceNum,LogText=text,Facts=tested });
			}
			Tested good=new Tested();
			//The forms that the releases have written.
			string logText=Record().ToLogText();
			Add("a good test at 16 bits, of a device without shared settings",logText,good);
			string logTextShared=Record(x => x.DeviceSettingsHash=_hashDevice).ToLogText();
			Add("the same of a device with shared settings",logTextShared,good.With(x => x.DeviceSettingsHash=_hashDevice));
			Add("the same with a display image",Record(x => { x.DeviceSettingsHash=_hashDevice; x.DisplayItem="0x8123"; x.Display="received"; }).ToLogText(),good.With(x => x.DeviceSettingsHash=_hashDevice));
			Add("the display image was refused, of a device without shared settings",Record(x => { x.DisplayItem="0x8123"; x.Display="refused"; }).ToLogText(),good);
			Add("the first form, which the program takes for no test any more",CaptureBitDepthDecisionTests.LegacyRecordText,null);
			//What was measured and confirmed.
			Add("a good test at 14 bits of a device set to 16",Record(x => { x.BitDepthInEffect=14; x.MaxValue=16383; }).ToLogText(),good.With(x => { x.BitDepthInEffect=14; x.MaxValue=16383; }));
			Add("8 bits: no check of the byte order, no largest sample",
				Record(x => { x.BitsRequested=8; x.BitDepthInEffect=8; x.BitsDelivered=8; x.TransferMechanism="Native"; x.ByteOrderCheck=CaptureVerificationRecord.ByteOrderCheckNotApplicable;
					x.IsByteOrderConfirmed=false; x.MaxValue=null; }).ToLogText(),
				good.With(x => { x.BitsRequested=8; x.BitDepthInEffect=8; x.BitsDelivered=8; x.TransferMechanism="Native"; x.ByteOrderCheck="n/a"; x.IsByteOrderConfirmed=false; x.MaxValue=null; }));
			Add("a failed test: the bytes look swapped and nothing is confirmed",Record(x => { x.ByteOrderCheck="LooksSwapped"; x.IsByteOrderConfirmed=false; x.IsPolarityConfirmed=false; }).ToLogText(),
				good.With(x => { x.ByteOrderCheck="LooksSwapped"; x.IsByteOrderConfirmed=false; x.IsPolarityConfirmed=false; }));
			Add("a failed test: turned round and not set so",Record(x => { x.PixelFlavor="Vanilla"; x.IsPolarityConfirmed=false; }).ToLogText(),
				good.With(x => { x.PixelFlavor="Vanilla"; x.IsPolarityConfirmed=false; }));
			Add("a good test that turns the image round",Record(x => { x.PixelFlavor="Vanilla"; x.Polarity="Invert"; x.ByteOrderCheck="Inconclusive"; }).ToLogText(),
				good.With(x => { x.PixelFlavor="Vanilla"; x.Polarity="Invert"; x.ByteOrderCheck="Inconclusive"; }));
			//Values.
			Add("percent, semicolon, equals sign and line ends in the names",
				Record(x => { x.SourceName="Sensor; 50% = a"; x.DriverIdentity=new TwainDriverIdentity("Sensor %3B DS",0,10,"a=b;\r\nc%"); }).ToLogText(),
				good.With(x => { x.SourceName="Sensor; 50% = a"; x.DriverProductName="Sensor %3B DS"; x.DriverVersion="0.10"; x.DriverVersionInfo="a=b;\r\nc%"; }));
			Add("a driver without a name or a build",Record(x => x.DriverIdentity=new TwainDriverIdentity("",1,0,"")).ToLogText(),
				good.With(x => { x.DriverProductName=""; x.DriverVersion="1.0"; x.DriverVersionInfo=""; }));
			Add("zeros before the driver's numbers are left out",logText.Replace("DriverVersion=2.5;","DriverVersion=02.05;"),good);
			Add("no computer",logText.Replace("Computer="+COMPUTER+"; ",""),good.With(x => x.ComputerName=""));
			Add("no depth in effect",logText.Replace("BitDepthInEffect=16; ",""),good.With(x => x.BitDepthInEffect=null));
			Add("confirmed is 1 and nothing else",logText.Replace("ByteOrderConfirmed=1","ByteOrderConfirmed=true"),good.With(x => x.IsByteOrderConfirmed=false));
			Add("a largest sample that is no number",logText.Replace("Max=61000","Max=many"),good.With(x => x.MaxValue=null));
			//Keys.
			Add("a value twice: the last one counts",logText+"; Polarity=Invert",good.With(x => x.Polarity="Invert"));
			Add("keys in other letters",logTextShared.Replace("deviceSettingsHash=","DEVICESETTINGSHASH=").Replace("Source=","source=").Replace("Max=","max="),good.With(x => x.DeviceSettingsHash=_hashDevice));
			Add("a key that is not known, and a part without a key",logText+"; Later=1; ; loose; =x",good);
			Add("the hashes in capitals",logTextShared.Replace(_hashImage,_hashImage.ToUpperInvariant()).Replace(_hashDevice,_hashDevice.ToUpperInvariant()),good.With(x => x.DeviceSettingsHash=_hashDevice));
			//Cut or foreign.
			Add("cut after the driver and the hash: nothing was confirmed",logText.Substring(0,logText.IndexOf("; ByteOrderConfirmed=",StringComparison.Ordinal)),
				good.With(x => { x.IsByteOrderConfirmed=false; x.IsPolarityConfirmed=false; x.Polarity=""; x.PixelFlavor=""; x.MaxValue=null; }));
			Add("cut inside the hash of the image settings",logText.Substring(0,logText.IndexOf(_hashImage,StringComparison.Ordinal)+40),null);
			Add("nothing after the beginning",CaptureVerificationRecord.LogPrefix,null);
			Add("no device",logText.Replace("Device=12; ",""),null);
			Add("no version of the driver",logText.Replace("DriverVersion=2.5; ",""),null);
			Add("a version of the driver in three parts",logText.Replace("DriverVersion=2.5;","DriverVersion=2.5.0;"),null);
			Add("the number of another device",logText,null,imagingDeviceNum:13);
			Add("a device that is no number",logText.Replace("Device=12;","Device=twelve;"),null);
			Add("a later version of the text",logText.Replace("(capture-verification/2)","(capture-verification/3)"),null);
			Add("something before the beginning"," "+logText,null);
			Add("another kind of entry",EntryComputer("Device.Bits=16").ToLogText(),null);
			Add("an empty text","",null);
			return listExamples;
		}
		#endregion Capture verification record

		#region Capture device settings saved
		///<summary>An entry as a save of Capture settings makes it, with the hash of its values.</summary>
		private static DeviceSettingsLogEntry EntryDevice(string[] arrayValues,params string[] arrayPerComputerKeys) {
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			foreach(string value in arrayValues) {
				dictValues[value.Substring(0,value.IndexOf('='))]=value.Substring(value.IndexOf('=')+1);
			}
			return new DeviceSettingsLogEntry {
				ImagingDeviceNum=DEVICE,
				DeviceDescription="Sensor, operatory 2",
				ComputerName=COMPUTER,
				DeviceSettingsHash=DeviceSettingsHash.Compute(DEVICE,dictValues,arrayPerComputerKeys),
				DateTimeSaved=_dateTimeSaved,
				Note="Saved in Capture settings.",
				ListChangedKeys=dictValues.Keys.ToList(),
				ListPerComputerKeys=arrayPerComputerKeys.ToList(),
				DictValues=dictValues,
			};
		}

		private static List<Example> ExamplesDeviceSettings() {
			List<Example> listExamples=new List<Example>();
			void Add(string name,string text,DeviceSettingsSaved facts,long imagingDeviceNum=DEVICE) {
				listExamples.Add(new Example { Name=name,Kind="DeviceSettingsSaved",ImagingDeviceNum=imagingDeviceNum,LogText=text,Facts=facts });
			}
			string[] arrayImage={ "Bits=16","ByteOrder16=LE","Polarity=AsDelivered" };
			//The forms that the releases have written.
			DeviceSettingsLogEntry entry=EntryDevice(arrayImage);
			entry.Note="Moved to the database from capture.ini on "+COMPUTER+" in Capture settings: every computer uses these values now.";
			entry.ListChangedKeys.Add("Stored");
			Add("the first save of a device",entry.ToLogText(),Facts(COMPUTER,entry.DeviceSettingsHash,arrayImage));
			entry=EntryDevice(new string[0]);
			entry.DeviceDescription="";
			entry.Note="";
			Add("nothing but the device, the computer and the hash",entry.ToLogText(),Facts(COMPUTER,entry.DeviceSettingsHash,new string[0]));
			string[] arrayAll={ "Bits=14","ByteOrder16=BE","DisplayItem=0x8123","Polarity=Invert","RawCategory=345","Source.Image.Filter=Endo",KEY_XRAY+"=Wall" };
			entry=EntryDevice(arrayAll,"Source.Link.ComPort",KEY_USB);
			entry.PreviousDeviceSettingsHash=EntryDevice(arrayImage).DeviceSettingsHash;
			entry.ListChangedKeys.Add("PerComputerKeys");
			string logTextAll=entry.ToLogText();
			DeviceSettingsSaved factsAll=Facts(COMPUTER,entry.DeviceSettingsHash,arrayAll,"Source.Link.ComPort",KEY_USB);
			Add("everything set, with the display image and two keys of each computer",logTextAll,factsAll);
			entry=EntryDevice(arrayImage);
			entry.Note="Saved in Capture settings while the database's values were not the ones last saved (ChangedOutside): the values shown were reviewed and accepted."
				+" 1 value(s) changed outside Open PMS - Dental were accepted.";
			Add("a repair of values changed outside the program",entry.ToLogText(),Facts(COMPUTER,entry.DeviceSettingsHash,arrayImage));
			//Values.
			string[] arraySpecial={ "Bits=16","Source.Image.Label=50% ; a=b","Source.Image.Script=line 1\r\nline 2","Source.Image.Wild=%3B%25 %0d" };
			entry=EntryDevice(arraySpecial);
			entry.DeviceDescription="Sensor; 100% = \"best\"";
			Add("percent, semicolon, equals sign and line ends in values",entry.ToLogText(),Facts(COMPUTER,entry.DeviceSettingsHash,arraySpecial));
			string[] arrayCase={ "Bits=16","Source.Sensor.Mode=\u00c9t\u00e9 \u4e2d",KEY_XRAY+"=WALL left" };
			entry=EntryDevice(arrayCase);
			Add("capitals and letters of other languages stay as they are",entry.ToLogText(),Facts(COMPUTER,entry.DeviceSettingsHash,arrayCase));
			entry=EntryDevice(arrayImage);
			string hash=entry.DeviceSettingsHash;
			string logText=entry.ToLogText();
			Add("an empty value is no value",logText+"; Value."+KEY_XRAY+"=",Facts(COMPUTER,hash,arrayImage));
			Add("blanks around a value and a key",logText+"; Value."+KEY_XRAY+" =  Wall  ",Facts(COMPUTER,hash,arrayImage.Concat(new[] { KEY_XRAY+"=Wall" }).ToArray()));
			Add("small letters after the percent sign are not decoded",logText+"; Value."+KEY_XRAY+"=a%3bb",
				Facts(COMPUTER,hash,arrayImage.Concat(new[] { KEY_XRAY+"=a%3bb" }).ToArray()));
			Add("an equals sign that was not encoded belongs to the value",logText+"; Value."+KEY_XRAY+"=a=b",
				Facts(COMPUTER,hash,arrayImage.Concat(new[] { KEY_XRAY+"=a=b" }).ToArray()));
			//Keys.
			Add("a value twice: the last one counts",logText+"; Value.Bits=8",Facts(COMPUTER,hash,new[] { "Bits=8","ByteOrder16=LE","Polarity=AsDelivered" }));
			Add("the computer twice: the last one counts",logText+"; Computer=OPERATORY3",Facts("OPERATORY3",hash,arrayImage));
			Add("keys in small letters",DeviceSettingsLogEntry.LogPrefix+"device=12; computer="+COMPUTER+"; devicesettingshash="+hash+"; percomputerkeys="+KEY_USB
				+"; value.Bits=16; VALUE.Polarity=Invert",Facts(COMPUTER,hash,new[] { "Bits=16","Polarity=Invert" },KEY_USB));
			Add("a key that is not known, and a part without a key",logText+"; Later=1; ; loose; =x",Facts(COMPUTER,hash,arrayImage));
			Add("blanks and nothing in the list of each computer's keys",DeviceSettingsLogEntry.LogPrefix+"Device=12; Computer="+COMPUTER+"; DeviceSettingsHash="+hash
				+"; PerComputerKeys= "+KEY_USB+" || Source.Link.ComPort|",Facts(COMPUTER,hash,new string[0],KEY_USB,"Source.Link.ComPort"));
			Add("the hash in capitals",logText.Replace(hash,hash.ToUpperInvariant()),Facts(COMPUTER,hash,arrayImage));
			Add("no computer",DeviceSettingsLogEntry.LogPrefix+"Device=12; DeviceSettingsHash="+hash+"; Value.Bits=16",Facts("",hash,new[] { "Bits=16" }));
			//Cut or foreign.
			Add("cut inside a value: the hash decides that it is not the one saved",logTextAll.Substring(0,logTextAll.Length-2),
				Facts(COMPUTER,factsAll.DeviceSettingsHash,arrayAll.Take(arrayAll.Length-1).Concat(new[] { KEY_XRAY+"=Wa" }).ToArray(),"Source.Link.ComPort",KEY_USB));
			Add("cut inside the hash",logText.Substring(0,logText.IndexOf(hash,StringComparison.Ordinal)+40),null);
			Add("cut before the hash",logText.Substring(0,logText.IndexOf("; DeviceSettingsHash=",StringComparison.Ordinal)),null);
			Add("nothing after the beginning",DeviceSettingsLogEntry.LogPrefix,null);
			Add("no device",logText.Replace("Device=12; ",""),null);
			Add("the number of another device",logText,null,imagingDeviceNum:13);
			Add("a device that is no number",logText.Replace("Device=12;","Device=twelve;"),null);
			Add("a later version of the text",logText.Replace("(capture-device-settings/1)","(capture-device-settings/2)"),null);
			Add("something before the beginning"," "+logText,null);
			Add("another kind of entry","Capture settings saved (capture-settings/1): Device=12; Computer="+COMPUTER+"; GatedSettingsHash="+hash,null);
			Add("an empty text","",null);
			return listExamples;
		}
		#endregion Capture device settings saved
	}
}
