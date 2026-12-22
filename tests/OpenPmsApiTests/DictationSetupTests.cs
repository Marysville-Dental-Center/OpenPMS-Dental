// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): Setup > Dictation without its window: this computer's settings kept and read, the shortcut
// keys, the microphone's test and its file, "Press the button" and the devices put back, what each list and line says, and the API's parts: read,
// saved, changed elsewhere (412), refused (422), not served, not permitted. Synthetic data only; no microphone, no keyboard, no sound.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	///<summary>The program's button source, driven by a test.</summary>
	public sealed class FakeButtonSource:IDictationButtonSource {
		public event Action<DictationButtonPress>? Pressed;
		///<summary>What SetDevices was given, in order; null is every device.</summary>
		public List<List<string>?> ListSet { get; }=new List<List<string>?>();
		public bool IsDisposed { get; private set; }

		public void SetDevices(IReadOnlyCollection<string>? deviceKeys) {
			ListSet.Add(deviceKeys?.ToList());
		}

		///<summary>A press, raised as the real source raises it: only of a device asked for.</summary>
		public void Press(DictationButtonPress dictationButtonPress) {
			List<string>? listKeys=ListSet.Count==0 ? new List<string>() : ListSet.Last();
			if(listKeys==null || listKeys.Contains(dictationButtonPress.DeviceKey)) {
				Pressed?.Invoke(dictationButtonPress);
			}
		}

		public void Dispose() {
			IsDisposed=true;
		}
	}

	[TestClass]
	public class DictationSetupTests {
		private const string _address="pms.example.com:8443";
		private static readonly List<ApiSettingChoice> _listProviders=new List<ApiSettingChoice> { new ApiSettingChoice(1,"DOC1 - Provider, Alex"),
			new ApiSettingChoice(2,"DOC2 - Example, Sam",isHidden:true),new ApiSettingChoice(3,"HYG1 - Sample, Robin") };

		private static DictationMicrophone Microphone(string id,string key,string name,int sampleRate=48000,bool isDefault=false) {
			return new DictationMicrophone { DeviceId=id,DeviceKey=key,Name=name,SampleRate=sampleRate,IsDefault=isDefault,
				IsKeyUnique=DictationSetupTexts.IsKeyUnique(key) };
		}

		private static SpeechDevice Device(string key,string kind,string name,long provNum,params (string button,string action)[] arrayButtons) {
			return new SpeechDevice { DeviceKey=key,Kind=kind,Name=name,ProvNum=provNum,
				Buttons=arrayButtons.Select(x => new SpeechDeviceButton { Button=x.button,Action=x.action }).ToList() };
		}

		private static DictationSetupClient Client(DictationRig rig) {
			return new DictationSetupClient(() => rig.Session,new ApiETags(),_address);
		}

		///<summary>A 422 as the transport gives it: one field refused.</summary>
		private static ApiException Refused(string code,string field,string message) {
			ApiException apiException=new ApiException("test",422,code,"req","The list was not saved.");
			typeof(ApiException).GetProperty(nameof(ApiException.FieldErrors))!.SetValue(apiException,new[] { new ApiFieldError(field,message,code) });
			return apiException;
		}

		private static string MakeFolder() {
			string folder=Path.Combine(Path.GetTempPath(),"OpmsDictationSetup"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			return folder;
		}

		#region This computer
		[TestMethod]
		public void ComputerSettings_KeptAndRead_DefaultsForNoneAndForABadFile() {
			string folder=MakeFolder();
			try {
				string path=Path.Combine(folder,"sub","dictation.xml");
				DictationComputerSettings dictationComputerSettings=DictationComputerSettings.Load(path);
				Assert.AreEqual("",dictationComputerSettings.MicrophoneDeviceId+dictationComputerSettings.MicrophoneDeviceKey+dictationComputerSettings.ShortcutKey);
				Assert.IsTrue(dictationComputerSettings.AreTonesOn,"Tones are on until turned off.");
				Assert.AreEqual(5,dictationComputerSettings.PerioPauseMinutes);
				new DictationComputerSettings { MicrophoneDeviceId="{0.0.1.00000000}.{example}",MicrophoneDeviceKey="usb:1111:2222:a<b&c",ShortcutKey="Ctrl+Shift+D",
					AreTonesOn=false,PerioPauseMinutes=12 }.Save(path);
				dictationComputerSettings=DictationComputerSettings.Load(path);
				Assert.AreEqual("{0.0.1.00000000}.{example}",dictationComputerSettings.MicrophoneDeviceId);
				Assert.AreEqual("usb:1111:2222:a<b&c",dictationComputerSettings.MicrophoneDeviceKey);
				Assert.AreEqual("Ctrl+Shift+D",dictationComputerSettings.ShortcutKey);
				Assert.IsFalse(dictationComputerSettings.AreTonesOn);
				Assert.AreEqual(12,dictationComputerSettings.PerioPauseMinutes);
				Assert.ThrowsExactly<ArgumentException>(() => new DictationComputerSettings { ShortcutKey="Enter" }.Save(path));
				Assert.ThrowsExactly<ArgumentException>(() => new DictationComputerSettings { MicrophoneDeviceId=new string('x',401) }.Save(path));
				foreach(string bad in new[] { "","<Dictation>","<!DOCTYPE a [<!ENTITY b \"c\">]><Dictation><ShortcutKey>&b;</ShortcutKey></Dictation>","<Other/>",
					"<Dictation><ShortcutKey>Enter</ShortcutKey></Dictation>",
					"<Dictation><ShortcutKey>F13</ShortcutKey><PerioPauseMinutes>61</PerioPauseMinutes></Dictation>",
					"<Dictation><ShortcutKey>F13</ShortcutKey><PerioPauseMinutes>-1</PerioPauseMinutes></Dictation>",
					"<Dictation><ShortcutKey>F13</ShortcutKey><PerioPauseMinutes>five</PerioPauseMinutes></Dictation>",
					"<Dictation>"+new string(' ',20000)+"</Dictation>" })
				{
					File.WriteAllText(path,bad);
					dictationComputerSettings=DictationComputerSettings.Load(path);
					Assert.AreEqual("",dictationComputerSettings.ShortcutKey,bad.Length>100 ? "too long" : bad);
					Assert.IsTrue(dictationComputerSettings.AreTonesOn);
					Assert.AreEqual(5,dictationComputerSettings.PerioPauseMinutes);
				}
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		[TestMethod]
		public void PerioPause_From1To60Minutes_Or0ForNever_And5InAFileFromBefore() {
			string folder=MakeFolder();
			try {
				string path=Path.Combine(folder,"dictation.xml");
				foreach(int minutes in new[] { 0,1,5,60 }) {
					new DictationComputerSettings { PerioPauseMinutes=minutes }.Save(path);
					Assert.AreEqual(minutes,DictationComputerSettings.Load(path).PerioPauseMinutes);
				}
				foreach(int minutes in new[] { -1,61 }) {
					Assert.ThrowsExactly<ArgumentException>(() => new DictationComputerSettings { PerioPauseMinutes=minutes }.Save(path));
				}
				File.WriteAllText(path,"<Dictation><MicrophoneDeviceId /><MicrophoneDeviceKey /><ShortcutKey>F13</ShortcutKey><Tones>false</Tones></Dictation>");
				DictationComputerSettings dictationComputerSettings=DictationComputerSettings.Load(path);
				Assert.AreEqual(5,dictationComputerSettings.PerioPauseMinutes);
				Assert.AreEqual("F13",dictationComputerSettings.ShortcutKey,"What was saved before stays.");
				Assert.IsFalse(dictationComputerSettings.AreTonesOn);
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		[TestMethod]
		public void Microphone_FoundAgainByItsKeyWhenItsIdChanged() {
			DictationComputerSettings dictationComputerSettings=new DictationComputerSettings { MicrophoneDeviceId="id-old",MicrophoneDeviceKey="bt:001122aabbcc" };
			List<DictationMicrophone> listConnected=new List<DictationMicrophone> { Microphone("id-1","usb:1111:2222:9","Desk Microphone",isDefault:true),
				Microphone("id-new","bt:001122aabbcc","Example Lapel Mic") };
			Assert.AreEqual("id-new",dictationComputerSettings.GetDeviceId(listConnected));
			List<DictationMicrophoneItem> listItems=DictationSetupTexts.GetMicrophoneItems(listConnected,dictationComputerSettings,out int index);
			CollectionAssert.AreEqual(new[] { "Windows' default: Desk Microphone","Desk Microphone","Example Lapel Mic" },listItems.Select(x => x.Text).ToArray());
			Assert.AreEqual(2,index);
			listConnected.RemoveAt(1);
			Assert.AreEqual("",dictationComputerSettings.GetDeviceId(listConnected),"Windows' default while it is not connected.");
			listItems=DictationSetupTexts.GetMicrophoneItems(listConnected,dictationComputerSettings,out index);
			Assert.IsTrue(listItems[index].IsNotConnected,"It stays chosen.");
			DictationSetupTexts.GetMicrophoneItems(listConnected,new DictationComputerSettings(),out index);
			Assert.AreEqual(0,index);
		}

		[TestMethod]
		public void Shortcut_TextAndKeys_AndWhichCanBeUsed() {
			foreach((string text,Keys keys) in new[] { ("F13",Keys.F13),("F24",Keys.F24),("Ctrl+Shift+D",Keys.Control|Keys.Shift|Keys.D),
				("Ctrl+Shift+7",Keys.Control|Keys.Shift|Keys.D7),("Alt+F15",Keys.Alt|Keys.F15) })
			{
				Assert.AreEqual(keys,DictationShortcut.Parse(text));
				Assert.AreEqual(text,DictationShortcut.Format(keys));
				Assert.AreEqual("",DictationShortcut.GetProblem(keys),text);
			}
			foreach(Keys keys in new[] { Keys.None,Keys.D,Keys.Enter,Keys.Control|Keys.C,Keys.Alt|Keys.F4,Keys.F5,Keys.Control|Keys.F5,Keys.Control|Keys.Alt|Keys.R,
				Keys.Control|Keys.Shift|Keys.Alt|Keys.D,Keys.Control|Keys.Shift|Keys.F,Keys.Shift|Keys.A })
			{
				Assert.AreNotEqual("",DictationShortcut.GetProblem(keys),keys.ToString());
			}
			foreach(string bad in new[] { "","F0","F25","F013","Ctrl","Ctrl+","+D","Ctrl+Ctrl+D","ctrl+D","Win+D","Ctrl+Shift+Alt+Win+D","dd" }) {
				Assert.AreEqual(Keys.None,DictationShortcut.Parse(bad),bad);
			}
		}

		[TestMethod]
		public void Test_RecordsPlaysBackAndLeavesNoFile() {
			string folder=MakeFolder();
			try {
				string pathOld=Path.Combine(folder,"OpenPMS-microphone-test-"+DictationFolder.MakeId()+".wav");
				File.WriteAllText(pathOld,"left by a crash");
				File.SetLastWriteTimeUtc(pathOld,DateTime.UtcNow.AddHours(-1));
				FakeDictationRecorder fakeDictationRecorder=new FakeDictationRecorder();
				DictationMicrophoneTestResult dictationMicrophoneTestResult=DictationMicrophoneTest.Run(fakeDictationRecorder,"id-1",folder,
					TimeSpan.FromMilliseconds(20),(level,elapsed) => { },CancellationToken.None);
				Assert.AreEqual("",dictationMicrophoneTestResult.Problem);
				Assert.AreEqual("id-1",fakeDictationRecorder.DeviceId);
				Assert.AreEqual(2*32000+44,dictationMicrophoneTestResult.Bytes.Length);
				Assert.AreEqual(0.5f,dictationMicrophoneTestResult.PeakLevel);
				Assert.IsTrue(fakeDictationRecorder.IsDisposed);
				Assert.AreEqual(0,Directory.GetFiles(folder).Length,"No recording stays, an earlier one neither.");
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		[TestMethod]
		public void Test_NotStarted_Disconnected_DiskFull_Stopped() {
			string folder=MakeFolder();
			try {
				DictationMicrophoneTestResult Run(FakeDictationRecorder fakeDictationRecorder,CancellationToken cancellationToken) {
					return DictationMicrophoneTest.Run(fakeDictationRecorder,"",folder,TimeSpan.FromSeconds(30),(level,elapsed) => { },cancellationToken);
				}
				Assert.AreEqual("The microphone is in use.",Run(new FakeDictationRecorder { StartProblem="The microphone is in use." },CancellationToken.None).Problem);
				Assert.AreEqual("The microphone was disconnected.",Run(new FakeDictationRecorder { IsLostAtOnce=true,EndOfStop=DictationRecorderEnd.DeviceLost },
					CancellationToken.None).Problem,"At once, not after the whole time.");
				Assert.AreEqual("The test could not be recorded on this computer.",Run(new FakeDictationRecorder { IsLostAtOnce=true,
					EndOfStop=DictationRecorderEnd.WriteFailed },CancellationToken.None).Problem);
				DictationMicrophoneTestResult dictationMicrophoneTestResult=Run(new FakeDictationRecorder(),new CancellationToken(canceled:true));
				Assert.IsTrue(dictationMicrophoneTestResult.IsCancelled);
				Assert.AreEqual(0,dictationMicrophoneTestResult.Bytes.Length);
				Assert.AreEqual(0,Directory.GetFiles(folder).Length);
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		[TestMethod]
		public void Test_WhatItSays() {
			Assert.IsTrue(DictationSetupTexts.GetTestText(48000,0.4f,out bool isWarning).Contains(48000.ToString("N0",CultureInfo.CurrentCulture)+" Hz"));
			Assert.IsFalse(isWarning);
			StringAssert.Contains(DictationSetupTexts.GetTestText(8000,0.4f,out isWarning),"misheard");
			Assert.IsTrue(isWarning,"Under 16 kHz.");
			DictationSetupTexts.GetTestText(16000,0.4f,out isWarning);
			Assert.IsFalse(isWarning);
			StringAssert.StartsWith(DictationSetupTexts.GetTestText(48000,0.001f,out isWarning),"Nothing was heard.");
			Assert.IsTrue(isWarning);
			DictationSetupTexts.GetTestText(0,0.4f,out isWarning);
			Assert.IsFalse(isWarning,"A rate Windows does not give is not a warning.");
		}
		#endregion This computer

		#region Press the button
		[TestMethod]
		public void PressTheButton_HearsEveryDeviceOnlyMeanwhile_AndPutsTheDevicesBack() {
			FakeButtonSource fakeButtonSource=new FakeButtonSource();
			string[] arrayKeysAfter={ "bt:001122aabbcc" };
			DictationButtonLearner dictationButtonLearner=new DictationButtonLearner(fakeButtonSource,arrayKeysAfter,"","");
			Assert.AreEqual(0,fakeButtonSource.ListSet.Count,"Nothing before Start.");
			dictationButtonLearner.Start();
			Assert.IsNull(fakeButtonSource.ListSet.Single());
			fakeButtonSource.Press(new DictationButtonPress { DeviceKey="usb:1111:2222:7",Button="Key.F13",DeviceName="Example Remote" });
			fakeButtonSource.Press(new DictationButtonPress { DeviceKey="usb:1111:2222:7",Button="Key.F14",DeviceName="Example Remote" });
			Assert.AreEqual("Key.F13",dictationButtonLearner.Press!.Button,"The first counts.");
			dictationButtonLearner.Dispose();
			dictationButtonLearner.Dispose();
			Assert.AreEqual(2,fakeButtonSource.ListSet.Count);
			CollectionAssert.AreEqual(arrayKeysAfter,fakeButtonSource.ListSet[1]);
			Assert.IsFalse(fakeButtonSource.IsDisposed,"The program's one source is its owner's.");
			//Cancelled before a press: put back too. Never started: left alone.
			dictationButtonLearner=new DictationButtonLearner(fakeButtonSource,arrayKeysAfter,"","");
			dictationButtonLearner.Start();
			dictationButtonLearner.Dispose();
			Assert.IsNull(dictationButtonLearner.Press);
			CollectionAssert.AreEqual(arrayKeysAfter,fakeButtonSource.ListSet.Last());
			new DictationButtonLearner(fakeButtonSource,arrayKeysAfter,"","").Dispose();
			Assert.AreEqual(4,fakeButtonSource.ListSet.Count);
		}

		[TestMethod]
		public void PressTheButton_OfOneDevice_RefusesAnothers() {
			FakeButtonSource fakeButtonSource=new FakeButtonSource();
			using DictationButtonLearner dictationButtonLearner=new DictationButtonLearner(fakeButtonSource,new string[0],"bt:1","Example Ring");
			List<string> listRefused=new List<string>();
			dictationButtonLearner.Refused+=listRefused.Add;
			dictationButtonLearner.Start();
			fakeButtonSource.Press(new DictationButtonPress { DeviceKey="bt:2",Button="Key.A",DeviceName="Office Keyboard" });
			fakeButtonSource.Press(new DictationButtonPress { DeviceKey="",Button="Key.B",DeviceName="" });
			Assert.IsNull(dictationButtonLearner.Press);
			Assert.AreEqual("That button is on another device: Office Keyboard. Press one on Example Ring.",listRefused[0]);
			StringAssert.Contains(listRefused[1],"cannot be assigned");
			fakeButtonSource.Press(new DictationButtonPress { DeviceKey="bt:1",Button="Consumer.00CD",DeviceName="Example Ring" });
			Assert.AreEqual("Consumer.00CD",dictationButtonLearner.Press!.Button);
		}

		[TestMethod]
		public void Buttons_ByTheirNames_AndTheActionsOfLaterVersionsSaySo() {
			foreach((string button,string text) in new[] { ("Key.F13","F13"),("Key.Num7","Number pad 7"),("Key.NumEnter","Number pad Enter"),
				("Key.MediaPlayPause","Play/Pause"),("Key.PageUp","Page Up"),("Consumer.00CD","Play/Pause"),("Consumer.0999","Media button 0999"),
				("Key.SCE06F","Button E06F"),("Key.A","A") })
			{
				Assert.AreEqual(text,DictationSetupTexts.GetButtonText(button));
			}
			Assert.AreEqual("Note",DictationSetupTexts.GetActionText("Note"));
			Assert.AreEqual("Next Tooth",DictationSetupTexts.GetActionText("NextTooth"));
			Assert.AreEqual("Perio",DictationSetupTexts.GetActionText("Perio"));
			Assert.AreEqual("Observations",DictationSetupTexts.GetActionText("Observations"));
			Assert.AreEqual("Treatment (coming in a later version)",DictationSetupTexts.GetActionText("Treatment"));
			SpeechDevice speechDevice=Device("bt:1",DictationDevices.KindButtons,"Example Ring",1,("Key.F13","Note"),("Consumer.00CD","Pause"));
			Assert.AreEqual("F13 Note, Play/Pause Pause",DictationSetupTexts.GetButtonsText(speechDevice));
			Assert.AreEqual("Note",DictationSetupTexts.GetActionNew(new List<SpeechDeviceButton>()));
			Assert.AreEqual("",DictationSetupTexts.GetActionNew(speechDevice.Buttons),"A second Note is not assumed.");
		}
		#endregion Press the button

		#region Providers' devices
		[TestMethod]
		public void Devices_ReadSaved_AndAHiddenProviderIsNamedAndKept() {
			using DictationRig rig=new DictationRig();
			rig.Fake.HashSetProvNums.UnionWith(new long[] { 1,2,3 });
			rig.Fake.ListDevices.Add(Device("bt:1",DictationDevices.KindMicrophone,"Example Lapel Mic",2));
			DictationSetupClient dictationSetupClient=Client(rig);
			DictationDevicesRead dictationDevicesRead=dictationSetupClient.ReadDevices();
			Assert.AreEqual("",dictationDevicesRead.Message);
			Assert.AreEqual("DOC2 - Example, Sam (hidden)",DictationSetupTexts.GetProviderText(_listProviders,dictationDevicesRead.Devices[0].ProvNum));
			CollectionAssert.AreEqual(new long[] { 1,3 },DictationSetupTexts.GetOffered(_listProviders,new long[0]).Select(x => x.Num).ToArray());
			CollectionAssert.AreEqual(new long[] { 1,2,3 },DictationSetupTexts.GetOffered(_listProviders,new long[] { 2 }).Select(x => x.Num).ToArray(),
				"A hidden provider only for the device that has it.");
			//A second microphone for a provider, beside the hidden provider's.
			List<SpeechDevice> listDevices=DictationSetupTexts.GetListWith(dictationDevicesRead.Devices,Device("bt:2",DictationDevices.KindMicrophone,"Mic A",1));
			listDevices=DictationSetupTexts.GetListWith(listDevices,Device("bt:3",DictationDevices.KindMicrophone,"Mic B",1));
			dictationDevicesRead=dictationSetupClient.SaveDevices(listDevices,dictationDevicesRead.ETag);
			Assert.AreEqual(3,rig.Fake.ListDevices.Count);
			//Saved again with the ETag of the answer; the device of the same key is replaced, and the list given is not changed.
			listDevices=DictationSetupTexts.GetListWith(dictationDevicesRead.Devices,Device("bt:2",DictationDevices.KindMicrophone,"Mic A2",3));
			Assert.AreEqual("Mic A",dictationDevicesRead.Devices[1].Name);
			dictationSetupClient.SaveDevices(listDevices,dictationDevicesRead.ETag);
			CollectionAssert.AreEqual(new[] { "Example Lapel Mic","Mic A2","Mic B" },rig.Fake.ListDevices.Select(x => x.Name).ToArray());
			CollectionAssert.AreEqual(new[] { "Mic B","Example Lapel Mic","Mic A2" },
				DictationSetupTexts.GetOrdered(rig.Fake.ListDevices,_listProviders).Select(x => x.Name).ToArray(),"By provider.");
		}

		[TestMethod]
		public void Devices_ChangedElsewhere_SaysSoAndSavesNothing() {
			using DictationRig rig=new DictationRig();
			DictationSetupClient dictationSetupClient=Client(rig);
			DictationDevicesRead dictationDevicesRead=dictationSetupClient.ReadDevices();
			rig.Fake.ChangeDevicesElsewhere(new List<SpeechDevice> { Device("bt:9",DictationDevices.KindMicrophone,"Theirs",3) });
			ApiPreconditionFailedException exception=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => dictationSetupClient.SaveDevices(
				new List<SpeechDevice> { Device("bt:1",DictationDevices.KindMicrophone,"Ours",1) },dictationDevicesRead.ETag));
			Assert.AreEqual(SpeechClient.MessageDevicesChanged,exception.Message);
			Assert.AreEqual("Theirs",rig.Fake.ListDevices.Single().Name);
			Assert.AreEqual("Theirs",dictationSetupClient.ReadDevices().Devices.Single().Name);
		}

		[TestMethod]
		public void Devices_RefusalsInStaffWords() {
			using DictationRig rig=new DictationRig();
			rig.Fake.HashSetProvNums.Add(1);
			DictationSetupClient dictationSetupClient=Client(rig);
			string eTag=dictationSetupClient.ReadDevices().ETag;
			List<SpeechDevice> listDevices=new List<SpeechDevice> { Device("bt:1",DictationDevices.KindMicrophone,"Mic A",1),
				Device("bt:2",DictationDevices.KindMicrophone,"Mic B",99) };
			ApiException exception=Assert.ThrowsExactly<ApiException>(() => dictationSetupClient.SaveDevices(listDevices,eTag));
			Assert.AreEqual(422,exception.Status);
			Assert.AreEqual("Mic B: its provider is no longer in the practice. Choose another provider.",
				DictationSetupTexts.GetDevicesSaveProblem(exception,listDevices));
			//The program refuses the two duplicates before they are sent; the API's own answers are worded all the same.
			List<SpeechDevice> listSent=new List<SpeechDevice> { Device("bt:1",DictationDevices.KindButtons,"Ring",1,("Key.F13","Note"),("Key.F14","Pause")) };
			string Refusal(string code,string field) {
				return DictationSetupTexts.GetDevicesSaveProblem(Refused(code,field,"As the API says it."),listSent);
			}
			Assert.AreEqual("Ring: this device is in the list twice.",Refusal("duplicate_device","Items[0].DeviceKey"));
			Assert.AreEqual("Ring: the button F14 is in the list twice.",Refusal("duplicate_button","Items[0].Buttons[1].Button"));
			Assert.AreEqual("a button is in the list twice.",Refusal("duplicate_button","Items[7]"),"A field outside the list sent.");
			Assert.AreEqual("Ring: As the API says it.",Refusal("something_new","Items[0].Name"));
			Assert.AreEqual("The list was not saved.",DictationSetupTexts.GetDevicesSaveProblem(new ApiException("setSpeechDevices",422,"x","req",
				"The list was not saved."),listSent));
		}

		[TestMethod]
		public void Devices_WhatIsSaidOfAModel() {
			Assert.AreEqual("",DictationSetupTexts.GetModelAdvice("bt:001122aabbcc"));
			Assert.AreEqual("",DictationSetupTexts.GetModelAdvice("usb:1111:2222:9"));
			StringAssert.Contains(DictationSetupTexts.GetModelAdvice("name:1111:2222:USB Keyboard"),"only by its model");
			Assert.AreEqual("",DictationSetupTexts.GetRateAdvice(16000));
			StringAssert.Contains(DictationSetupTexts.GetRateAdvice(8000),"misheard");
			//The list: a device known by its model only is marked, and the line under the list says what that means.
			SpeechDevice speechDevice=Device("name:1111:2222:USB Keyboard",DictationDevices.KindButtons,"Example Clicker",1);
			SpeechDevice speechDeviceMicrophone=Device("bt:1",DictationDevices.KindMicrophone,"Mic A",1);
			Assert.AreEqual("Example Clicker (model only)",DictationSetupTexts.GetDeviceText(speechDevice));
			Assert.AreEqual("Mic A",DictationSetupTexts.GetDeviceText(speechDeviceMicrophone));
			StringAssert.Contains(DictationSetupTexts.GetDevicesNote(new[] { speechDevice },true),"Model only:");
			Assert.IsFalse(DictationSetupTexts.GetDevicesNote(new[] { speechDeviceMicrophone },true).Contains("Model only"));
			StringAssert.StartsWith(DictationSetupTexts.GetDevicesNote(new SpeechDevice[0],true),"No device yet.");
			StringAssert.StartsWith(DictationSetupTexts.GetDevicesNote(new SpeechDevice[0],false),DictationSetupTexts.GetReadOnlyNote());
			Assert.AreEqual("Not known",DictationSetupTexts.GetConnectedText(speechDevice,new DictationMicrophone[0]));
			Assert.AreEqual("No",DictationSetupTexts.GetConnectedText(speechDeviceMicrophone,new DictationMicrophone[0]));
			Assert.AreEqual("Yes",DictationSetupTexts.GetConnectedText(speechDeviceMicrophone,new[] { Microphone("id","bt:1","Mic A") }));
			Assert.AreEqual("A provider this computer does not know",DictationSetupTexts.GetProviderText(_listProviders,77),"Never a number.");
		}
		#endregion Providers' devices

		#region Not served, not permitted, not answering
		[TestMethod]
		public void PartsNotServed_SayWhy_AndLeaveTheOthers() {
			using DictationRig rig=new DictationRig();
			rig.Fake.IsNewer=false;
			DictationSetupClient dictationSetupClient=Client(rig);
			StringAssert.Contains(dictationSetupClient.ReadDevices().Message,_address+" does not keep the providers' microphones");
			StringAssert.Contains(dictationSetupClient.ReadComputer(false).Message,"does not say how the transcription computer is");
			DictationAssistantsRead dictationAssistantsRead=dictationSetupClient.ReadAssistants();
			Assert.AreEqual("",dictationAssistantsRead.Message,"Who may review is served.");
			Assert.AreEqual(1,dictationAssistantsRead.Assistants.Count);
			//The API is updated meanwhile: Reload (Forget) finds it.
			rig.Fake.IsNewer=true;
			Assert.AreNotEqual("",dictationSetupClient.ReadDevices().Message);
			dictationSetupClient.Forget();
			Assert.AreEqual("",dictationSetupClient.ReadDevices().Message);
			rig.Server.Settings.IsServed=false;
			dictationSetupClient.Forget();
			StringAssert.Contains(dictationSetupClient.ReadAssistants().Message,"does not keep who may review");
		}

		[TestMethod]
		public void ApiNotAnswering_EachPartSaysSo_AndIsReadLater() {
			using DictationRig rig=new DictationRig();
			bool isDown=true;
			DictationSetupClient dictationSetupClient=new DictationSetupClient(() => isDown
				? throw new ApiUnavailableException("getCapabilities","The OpenPMS API is not answering.") : rig.Session,new ApiETags(),_address);
			Assert.AreEqual("The OpenPMS API is not answering.",dictationSetupClient.ReadDevices().Message);
			Assert.AreEqual("The OpenPMS API is not answering.",dictationSetupClient.ReadAssistants().Message);
			Assert.AreEqual("The OpenPMS API is not answering.",dictationSetupClient.ReadComputer(true).Message);
			isDown=false;
			Assert.AreEqual("",dictationSetupClient.ReadDevices().Message);
		}

		[TestMethod]
		public void WithoutSecurityAdmin_TheNoteNamesThePermission() {
			Assert.AreEqual("Only a user with the permission "+GroupPermissions.GetDesc(EnumPermType.SecurityAdmin)+" can change this.",
				DictationSetupTexts.GetReadOnlyNote());
		}
		#endregion Not served, not permitted, not answering

		#region Practice
		private static SystemSetting Entry(string key,string group,string type,int order,string label) {
			return new SystemSetting { Part="Speech",Key=key,Group=group,Kind="Setting",Type=type,Order=order,Label=label,Permission="SecurityAdmin" };
		}

		private static ApiSettingsSection Section(bool isEnabled,string folder) {
			return new ApiSettingsSection { Part="Speech",ETag="\"1\"",
				Entries=new List<SystemSetting> { Entry("Speech.DraftsEnabled","Drafts","Boolean",1,"Drafts"),Entry("Speech.RetentionDays","Keeping","Integer",2,"Days"),
					Entry(SpeechSetup.KeyDictationFolder,"Dictation","Text",3,"Dictation folder"),Entry("Speech.Other","Dictation","Boolean",0,"Other"),
					Entry(SpeechSetup.KeyEnabled,"Dictation","Boolean",9,"Dictation") },
				Values=new JsonObject { ["Speech.DraftsEnabled"]=false,["Speech.RetentionDays"]=7,[SpeechSetup.KeyDictationFolder]=folder,["Speech.Other"]=true,
					[SpeechSetup.KeyEnabled]=isEnabled } };
		}

		[TestMethod]
		public void Practice_DictationsTwoSettingsFirst_AndWhetherItIsOn() {
			ApiSettingsEditor Editor(bool isEnabled,string folder) {
				return ApiSettingsEditor.FromSection(DictationSetupTexts.WithDictationFirst(Section(isEnabled,folder)),ApiSettingReferences.None);
			}
			CollectionAssert.AreEqual(new[] { SpeechSetup.KeyEnabled,SpeechSetup.KeyDictationFolder,"Speech.Other","Speech.DraftsEnabled","Speech.RetentionDays" },
				Editor(true,"").Rows.Select(x => x.Key).ToArray());
			Assert.AreEqual("Dictation is off.",DictationSetupTexts.GetPracticeNote(Editor(false,@"\\server\dictation")));
			Assert.AreEqual("Dictation stays off until the dictation folder is named.",DictationSetupTexts.GetPracticeNote(Editor(true,"")));
			StringAssert.StartsWith(DictationSetupTexts.GetPracticeNote(Editor(true,@"\\server\dictation")),"Dictation is on");
			Assert.AreEqual(DictationFolder.TextNotShared,DictationSetupTexts.GetPracticeNote(Editor(true,@"C:\Dictation")));
			ApiSettingsSection apiSettingsSection=Section(true,"");
			apiSettingsSection.Entries.RemoveAll(x => x.Key==SpeechSetup.KeyEnabled);
			Assert.AreEqual("The OpenPMS API does not offer dictation yet.",DictationSetupTexts.GetPracticeNote(ApiSettingsEditor.FromSection(
				DictationSetupTexts.WithDictationFirst(apiSettingsSection),ApiSettingReferences.None)),"An older API.");
		}

		///<summary>SCRIBE-8b.</summary>
		[TestMethod]
		public void Practice_RecordedVisits_InStaffWords_AndWhatIsMissing() {
			ApiSettingsSection apiSettingsSection=Section(true,@"\\server\dictation");
			ApiSettingsEditor Editor() {
				return ApiSettingsEditor.FromSection(DictationSetupTexts.WithDictationFirst(apiSettingsSection),ApiSettingReferences.None);
			}
			Assert.AreEqual("",DictationSetupTexts.GetVisitsNote(Editor()),"An API without them.");
			int order=20;
			foreach((string key,string type,JsonNode? jsonNode) in new[] { (VisitSettings.KeyEnabled,"Boolean",(JsonNode?)false),(VisitSettings.KeyConsentText,"Text",""),
				(VisitSettings.KeyAnnouncement,"Text"," "),(VisitSettings.KeyAppointmentTypes,"Reference",new JsonArray()),(VisitSettings.KeyAgreeSeconds,"Integer",120) })
			{
				apiSettingsSection.Entries.Add(Entry(key,"Ambient recording",type,order++,"Ambient"));
				apiSettingsSection.Values[key]=jsonNode;
			}
			Assert.AreEqual("",DictationSetupTexts.GetVisitsNote(Editor()),"Off, nothing is said.");
			apiSettingsSection.Values[VisitSettings.KeyEnabled]=true;
			string note=DictationSetupTexts.GetVisitsNote(Editor());
			StringAssert.StartsWith(note,"Record Visit is not offered yet. Missing: drafts turned on, your consent text, your announcement, the appointment types. ");
			StringAssert.Contains(note,"Recording laws differ by state");
			apiSettingsSection.Values["Speech.DraftsEnabled"]=true;
			apiSettingsSection.Values[VisitSettings.KeyConsentText]="May we?";
			apiSettingsSection.Values[VisitSettings.KeyAnnouncement]="We record.";
			apiSettingsSection.Values[VisitSettings.KeyAppointmentTypes]=new JsonArray(5L);
			StringAssert.StartsWith(DictationSetupTexts.GetVisitsNote(Editor()),"Recording visits is on. Recording laws");
			apiSettingsSection.Values[SpeechSetup.KeyEnabled]=false;
			StringAssert.Contains(DictationSetupTexts.GetVisitsNote(Editor()),"Missing: dictation turned on.");
			foreach(ApiSettingRow apiSettingRow in Editor().Rows.Where(x => x.Key.StartsWith("Speech.Ambient."))) {
				Assert.AreEqual(DictationSetupTexts.GroupVisits,apiSettingRow.Group);
				Assert.IsFalse((apiSettingRow.Label+apiSettingRow.Description).Contains("ambient",StringComparison.OrdinalIgnoreCase),apiSettingRow.Label);
				Assert.AreNotEqual("",apiSettingRow.Description);
			}
			Assert.IsTrue(DictationSetupTexts.IsTurningVisitsOn(new JsonObject { [VisitSettings.KeyEnabled]=true }));
			Assert.IsFalse(DictationSetupTexts.IsTurningVisitsOn(new JsonObject { [VisitSettings.KeyEnabled]=false,[SpeechSetup.KeyEnabled]=true }));
		}

		[TestMethod]
		public void Practice_TheFolderIsTriedOnlyWhenItChanged() {
			List<string> listTried=new List<string>();
			string Test(DictationFolder dictationFolder) {
				listTried.Add(dictationFolder.Path);
				return "The folder "+dictationFolder.Path+" could not be reached from this computer.";
			}
			Assert.AreEqual("",DictationSetupTexts.GetFolderProblem(new JsonObject { [SpeechSetup.KeyEnabled]=true },Test,out bool isRefused));
			Assert.AreEqual("",DictationSetupTexts.GetFolderProblem(new JsonObject { [SpeechSetup.KeyDictationFolder]="" },Test,out isRefused),"Cleared.");
			Assert.AreEqual(DictationFolder.TextNotShared,DictationSetupTexts.GetFolderProblem(new JsonObject { [SpeechSetup.KeyDictationFolder]=@"D:\Audio" },Test,
				out isRefused));
			Assert.IsTrue(isRefused,"The API refuses it too.");
			Assert.AreEqual(0,listTried.Count);
			StringAssert.Contains(DictationSetupTexts.GetFolderProblem(new JsonObject { [SpeechSetup.KeyDictationFolder]=@"\\server\dictation" },Test,out isRefused),
				"could not be reached");
			Assert.IsFalse(isRefused,"Staff may save it all the same.");
			//The real test: a file made and deleted.
			string folder=MakeFolder();
			try {
				Assert.AreEqual("",DictationFolder.ForTests(folder).GetTestProblem());
				Assert.AreEqual(0,Directory.GetFiles(folder).Length);
				StringAssert.Contains(DictationFolder.ForTests(Path.Combine(folder,"none")).GetTestProblem(),"was not found");
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		[TestMethod]
		public void Assistants_ReadSaved_ChangedElsewhere_ByName() {
			using DictationRig rig=new DictationRig();
			DictationSetupClient dictationSetupClient=Client(rig);
			DictationAssistantsRead dictationAssistantsRead=dictationSetupClient.ReadAssistants();
			List<SpeechReviewAssistant> listAssistants=dictationAssistantsRead.Assistants.ToList();
			listAssistants.Add(new SpeechReviewAssistant { UserNum=8,ProvNums=new List<long> { 3 } });
			DictationAssistantsRead dictationAssistantsReadSaved=dictationSetupClient.SaveAssistants(listAssistants,dictationAssistantsRead.ETag);
			Assert.AreEqual(2,dictationAssistantsReadSaved.Assistants.Count);
			ApiPreconditionFailedException exception=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => dictationSetupClient.SaveAssistants(
				listAssistants,dictationAssistantsRead.ETag),"With the ETag of before.");
			Assert.AreEqual(DictationSetupClient.MessageAssistantsChanged,exception.Message);
			List<ApiSettingChoice> listUsers=new List<ApiSettingChoice> { new ApiSettingChoice(8,"Pat Example") };
			Assert.AreEqual("DOC1 - Provider, Alex; DOC2 - Example, Sam (hidden)",DictationSetupTexts.GetProvidersText(_listProviders,new long[] { 1,2,1 }));
			Assert.AreEqual("Pat Example: No such provider.",DictationSetupTexts.GetAssistantsSaveProblem(
				Refused("no_such_provider","Items[1].ProvNums[0]","No such provider."),listAssistants,listUsers));
		}
		#endregion Practice

		#region Transcription computer
		private static DictationComputerRead Computer(Action<SpeechTranscriber> action,SpeechQueue? speechQueue=null) {
			DateTimeOffset now=new DateTimeOffset(2026,12,21,16,0,0,TimeSpan.Zero);
			SpeechTranscriber speechTranscriber=new SpeechTranscriber { State="Ready",Device="Gpu",DeviceName="Example GPU",Model="large-v3",Version="1.0.0",
				ServerDateTime=now,DateTimeLastHeard=now.AddSeconds(-20),DateTimeStarted=now.AddHours(-3) };
			action(speechTranscriber);
			if(speechQueue!=null) {
				speechQueue.ServerDateTime=now;
			}
			return new DictationComputerRead { Transcriber=speechTranscriber,Queue=speechQueue,PracticeTime=new ApiPracticeTime(TimeZoneInfo.Utc,true) };
		}

		[TestMethod]
		public void Computer_EveryStateInWords() {
			DictationComputerLines dictationComputerLines=DictationSetupTexts.GetComputerLines(Computer(x => { }));
			Assert.AreEqual("Ready",dictationComputerLines.State);
			Assert.IsFalse(dictationComputerLines.IsStateWarning || dictationComputerLines.IsRunsOnWarning);
			Assert.AreEqual("Example GPU",dictationComputerLines.RunsOn);
			StringAssert.StartsWith(dictationComputerLines.LastHeard,"less than a minute ago");
			Assert.AreEqual("Not known",dictationComputerLines.Waiting,"No queue served.");
			dictationComputerLines=DictationSetupTexts.GetComputerLines(Computer(x => x.Device="Cpu"));
			Assert.AreEqual(DictationTexts.DeviceCpu,dictationComputerLines.RunsOn);
			Assert.IsTrue(dictationComputerLines.IsRunsOnWarning);
			Assert.AreEqual(DictationTexts.Loading,DictationSetupTexts.GetComputerLines(Computer(x => x.State="Loading")).State);
			Assert.AreEqual(DictationTexts.Paused,DictationSetupTexts.GetComputerLines(Computer(x => x.State="PausedForOtherProgram")).State);
			dictationComputerLines=DictationSetupTexts.GetComputerLines(Computer(x => x.Problem="FolderUnreachable"));
			Assert.AreEqual(DictationTexts.FolderUnreachable,dictationComputerLines.State);
			Assert.IsTrue(dictationComputerLines.IsStateWarning);
			dictationComputerLines=DictationSetupTexts.GetComputerLines(Computer(x => x.State="Offline"));
			Assert.AreEqual(DictationTexts.Offline,dictationComputerLines.State);
			Assert.AreEqual("Not running",dictationComputerLines.RunsOn);
			Assert.AreEqual("Not running",dictationComputerLines.RunningSince);
			dictationComputerLines=DictationSetupTexts.GetComputerLines(Computer(x => { x.State="Offline"; x.DateTimeLastHeard=null; x.Model=null; }));
			StringAssert.StartsWith(dictationComputerLines.State,"No transcription computer has reported");
			Assert.AreEqual("Never",dictationComputerLines.LastHeard);
			Assert.AreEqual("Not known",dictationComputerLines.Model);
		}

		[TestMethod]
		public void Computer_WhatWaits() {
			DateTimeOffset now=new DateTimeOffset(2026,12,21,16,0,0,TimeSpan.Zero);
			DictationComputerLines dictationComputerLines=DictationSetupTexts.GetComputerLines(Computer(x => { },
				new SpeechQueue { Waiting=3,Transcribing=1,OldestWaiting=now.AddMinutes(-12) }));
			Assert.AreEqual("3, and 1 being transcribed",dictationComputerLines.Waiting);
			StringAssert.StartsWith(dictationComputerLines.Oldest,"Has waited 12 minutes (since ");
			dictationComputerLines=DictationSetupTexts.GetComputerLines(Computer(x => { },new SpeechQueue()));
			Assert.AreEqual("0",dictationComputerLines.Waiting);
			Assert.AreEqual("None",dictationComputerLines.Oldest);
			foreach((TimeSpan age,string text) in new[] { (TimeSpan.FromSeconds(-5),"less than a minute"),(TimeSpan.FromMinutes(1),"1 minute"),
				(TimeSpan.FromMinutes(119),"1 hour"),(TimeSpan.FromHours(23.9),"23 hours"),(TimeSpan.FromDays(2.5),"2 days") })
			{
				Assert.AreEqual(text,DictationSetupTexts.GetAge(age));
			}
		}

		[TestMethod]
		public void Computer_ReadWithItsQueue() {
			using DictationRig rig=new DictationRig();
			rig.Fake.Add(DictationRig.UserNum,"Waiting",x => x.DateTimeCreated=DateTimeOffset.UtcNow.AddMinutes(-90));
			rig.Fake.Add(DictationRig.UserNum,"Transcribing");
			DictationComputerRead dictationComputerRead=Client(rig).ReadComputer(isBackground:true);
			Assert.AreEqual("",dictationComputerRead.Message);
			DictationComputerLines dictationComputerLines=DictationSetupTexts.GetComputerLines(dictationComputerRead);
			Assert.AreEqual("1, and 1 being transcribed",dictationComputerLines.Waiting);
			StringAssert.StartsWith(dictationComputerLines.Oldest,"Has waited 1 hour");
		}
		#endregion Transcription computer
	}
}
