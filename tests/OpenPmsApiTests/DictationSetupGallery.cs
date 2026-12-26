// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8; docs/port-notes/SCRIBE-1d.md): the gallery and the layout audit of Setup > Chart > Dictation, each
// tab in its states, and of its small windows (Press the Button, a device, who may review); and the window read from the tests' API as the program
// reads it. The real windows with fictional values: no microphone, no keyboard, no sound. The audit runs everywhere; the pictures are opt-in
// (OPMS_SCRIBE1D_GALLERY: scribe1d-<window>-<state>-<100|150>.png; OPMS_UI_DOC_SCREENSHOTS: the how-to pictures) and need a connected desktop.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationSetupGallery {
		private const string _address="pms.example.com:8443";
		private static readonly DateTimeOffset _now=new DateTimeOffset(2026,12,21,22,30,0,TimeSpan.Zero);
		private static readonly string[] _arrayStates={
			"computer1-saved","computer1-changed","computer1-testing","computer1-heard","computer1-lowrate","computer1-silent","computer1-shortcutrefused",
			"computer1-nomicrophone","computer1-drafts",
			"devices-list","devices-readonly","devices-empty","devices-notserved",
			"practice-on","practice-visits-off","practice-visits-missing","practice-visits","setting-visits","setting-visits-consent","practice-drafts","setting-drafts","practice-off","practice-changed","practice-nofolder","practice-folderunreachable","practice-readonly","practice-notserved",
			"transcription-ready","transcription-cpu","transcription-paused","transcription-folder","transcription-off","transcription-never",
			"transcription-notserved",
			"press-waiting","press-other","press-heard",
			"microphone-add","microphone-add-model","microphone-add-again","microphone-edit",
			"buttons-add","buttons-edit",
			"review-add","review-edit",
			"words-suggested","words-filled","words-changed","words-saved","words-readonly","words-notread",
			"word-surfaces","word-bridge","word-denture",
		};

		[TestMethod]
		public void Gallery_DictationSetup_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_SCRIBE1D_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_SCRIBE1D_GALLERY names the folder for Setup > Chart > Dictation's pictures.");
			}
			Draw(folder!,_arrayStates.Select(x => (x,"scribe1d-"+x)),new[] { 1f,1.5f });
		}

		///<summary>The how-to's pictures (docs/how-to/set-up-dictation.md), at 100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder
		///(docs/screenshots/README.md).</summary>
		[TestMethod]
		public void HowToScreenshots_Dictation() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Draw(folder!,new[] { ("setting-drafts","howto-dictation-drafts-setting"),("practice-on","howto-dictation-practice"),("computer1-heard","howto-dictation-microphone"),
				("devices-list","howto-dictation-devices"),("buttons-edit","howto-dictation-buttons"),("transcription-ready","howto-dictation-computer"),
				("words-suggested","howto-dictation-words"),("word-surfaces","howto-dictation-word") },new[] { 1f });
		}

		private static void Draw(string folder,IEnumerable<(string state,string name)> listStates,float[] arrayScales) {
			Directory.CreateDirectory(folder);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run it on a connected desktop.");
				}
				foreach((string state,string name) in listStates) {
					foreach(float scale in arrayScales) {
						string suffix=arrayScales.Length==1 ? "" : "-"+(int)Math.Round(scale*100);
						WpfGalleryKit.Render(CreateWindow(state),Path.Combine(folder,name+suffix+".png"),scale);
					}
				}
			});
		}

		///<summary>The audit measures in the window's own units, in which 150% lays out as 100% does; the pictures at 150% are looked at.</summary>
		[TestMethod]
		public void LayoutAudit_EveryWindowAndState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			WpfGalleryKit.RunSta(() => {
				foreach(string state in _arrayStates) {
					listProblems.AddRange(WpfGalleryKit.Audit(CreateWindow(state)).Select(x => state+": "+x));
				}
			});
			Assert.AreEqual(0,listProblems.Count,string.Join(Environment.NewLine,listProblems));
		}

		#region The windows' own logic
		[TestMethod]
		public void WithoutSecurityAdmin_OnlyThisComputerCanBeChanged() {
			WpfGalleryKit.RunSta(() => {
				foreach(string state in new[] { "devices-readonly","practice-readonly" }) {
					FrmDictationSetup frmDictationSetup=(FrmDictationSetup)CreateWindow(state);
					foreach(string name in new[] { "butAddMicrophone","butAddButtons","butEditDevice","butRemoveDevice","butEditSetting","butSaveSettings","butAddAssistant",
						"butEditAssistant","butRemoveAssistant" })
					{
						Assert.IsFalse(Field<WpfControls.UI.Button>(frmDictationSetup,name).IsEnabled,name);
					}
					foreach(string name in new[] { "butSaveComputer","butTest","butReloadDevices","butReloadSettings","butRefreshComputer" }) {
						Assert.IsTrue(Field<WpfControls.UI.Button>(frmDictationSetup,name).IsEnabled,name);
					}
					foreach(string name in new[] { "labelDevicesNote","labelSettingsNote","labelAssistantsNote" }) {
						StringAssert.StartsWith(Field<WpfControls.UI.Label>(frmDictationSetup,name).Text,DictationSetupTexts.GetReadOnlyNote(),name);
					}
				}
			});
		}

		[TestMethod]
		public void PerioPause_IsShownTypedAndSaved_WithinItsBounds() {
			WpfGalleryKit.RunSta(() => {
				SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
				DictationSetupWindowData dictationSetupWindowData=MakeData(canChange:false);//anyone may set their computer
				DictationComputerSettings? dictationComputerSettingsSaved=null;
				dictationSetupWindowData.ActionSaveComputer=x => dictationComputerSettingsSaved=x;
				FrmDictationSetup frmDictationSetup=new FrmDictationSetup(dictationSetupWindowData);
				WpfGalleryKit.RaiseLoad(frmDictationSetup);
				frmDictationSetup.ShowThisComputer(new DictationComputerSettings { ShortcutKey="F13" },MakeMicrophones(),isHoldToTalk:false);
				WpfControls.UI.TextVInt textVInt=Field<WpfControls.UI.TextVInt>(frmDictationSetup,"textVIntPerioPause");
				WpfControls.UI.Label labelNote=Field<WpfControls.UI.Label>(frmDictationSetup,"labelComputerNote");
				Assert.AreEqual("5",textVInt.Text);
				Assert.AreEqual("",labelNote.Text);
				foreach((string text,bool isValid) in new[] { ("",false),("61",false),("-1",false),("five",false),("0",true),("1",true),("60",true),("12",true) }) {
					textVInt.Text=text;
					Assert.AreEqual(isValid,textVInt.IsValid(),text);
					Assert.AreEqual("Changed. Press Save to keep it.",labelNote.Text,text);
				}
				Call(frmDictationSetup,"butSaveComputer_Click");
				PumpUntil(() => labelNote.Text=="Saved.");
				Assert.AreEqual(12,dictationComputerSettingsSaved!.PerioPauseMinutes);
				Assert.AreEqual("F13",dictationComputerSettingsSaved.ShortcutKey);
			});
		}

		private static void Call(FrmDictationSetup frmDictationSetup,string name) {
			typeof(FrmDictationSetup).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmDictationSetup,new object?[] { null,EventArgs.Empty });
		}

		[TestMethod]
		public void PressTheButton_ClosesWithTheFirstPress_AndPutsTheDevicesBack() {
			WpfGalleryKit.RunSta(() => {
				FakeButtonSource fakeButtonSource=new FakeButtonSource();
				FrmDictationPressButton frmDictationPressButton=new FrmDictationPressButton(fakeButtonSource,new[] { "bt:1" },"","");
				WpfGalleryKit.RaiseLoad(frmDictationPressButton);
				Assert.AreEqual(0,fakeButtonSource.ListSet.Count);
				Raise(frmDictationPressButton,"Shown");
				Assert.IsNull(fakeButtonSource.ListSet.Single(),"Every device, while it is open.");
				fakeButtonSource.Press(Press("Key.F13",isActing:false));
				Assert.AreEqual("Key.F13",frmDictationPressButton.Press!.Button);
				Raise(frmDictationPressButton,"FormClosed");
				CollectionAssert.AreEqual(new[] { "bt:1" },fakeButtonSource.ListSet.Last());
			});
		}

		[TestMethod]
		public void Buttons_LearnedOnce_SelectedWhenPressedAgain() {
			WpfGalleryKit.RunSta(() => {
				FrmDictationDeviceEdit frmDictationDeviceEdit=(FrmDictationDeviceEdit)CreateWindow("buttons-add");
				WpfControls.UI.Grid grid=Field<WpfControls.UI.Grid>(frmDictationDeviceEdit,"gridButtons");
				Assert.AreEqual(1,grid.ListGridRows.Count);
				frmDictationDeviceEdit.TakePress(Press("Key.F14",isActing:false));
				Assert.AreEqual(2,grid.ListGridRows.Count);
				Assert.AreEqual(1,grid.GetSelectedIndex());
				Assert.AreEqual("Choose what it does",grid.ListGridRows[1].Cells[1].Text,"Only the first is taken for Note.");
				frmDictationDeviceEdit.TakePress(Press("Key.VolumeUp",isActing:true));
				Assert.AreEqual(2,grid.ListGridRows.Count,"The button it was added with.");
				Assert.AreEqual(0,grid.GetSelectedIndex());
				StringAssert.Contains(Field<WpfControls.UI.Label>(frmDictationDeviceEdit,"labelButtonAdvice").Text,"F13 to F24");
			});
		}

		///<summary>SCRIBE-3: turning drafts on is confirmed once, with what then leaves the practice; No leaves them off, and turning them off asks nothing.
		///What a user sees first can be chosen while they are on, and is saved for the user.</summary>
		[TestMethod]
		public void Drafts_TurnedOnOnlyAfterYes_AndShowFirstIsTheUsersOwn() {
			using DictationRig rig=new DictationRig();
			foreach(SystemSetting systemSetting in MakeEntries()) {
				rig.Server.Settings.AddEntry(systemSetting,GetValue(systemSetting.Key));
			}
			WpfGalleryKit.RunSta(() => {
				SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
				DictationSetupWindowData dictationSetupWindowData=MakeData(canChange:true);
				ApiETags apiETags=new ApiETags();
				dictationSetupWindowData.Client=new DictationSetupClient(() => rig.Session,apiETags,_address);
				dictationSetupWindowData.Settings.FuncRead=part => ApiSettingsClient.Read(() => rig.Session,apiETags,part,_address);
				dictationSetupWindowData.Settings.FuncSave=(part,changes,eTag,entries) => new ApiSettingsClient(() => rig.Session,apiETags).SaveValues(part,changes,eTag,entries);
				List<string> listAsked=new List<string>();
				bool isYes=false;
				dictationSetupWindowData.FuncConfirm=(x,text) => {
					listAsked.Add(text);
					return isYes;
				};
				List<DictationView> listSaved=new List<DictationView>();
				dictationSetupWindowData.ActionSetShowFirst=listSaved.Add;
				FrmDictationSetup frmDictationSetup=new FrmDictationSetup(dictationSetupWindowData);
				WpfGalleryKit.RaiseLoad(frmDictationSetup);
				Raise(frmDictationSetup,"Shown");
				WpfControls.UI.Label labelStateValue=Field<WpfControls.UI.Label>(frmDictationSetup,"labelStateValue");
				PumpUntil(() => labelStateValue.Visible && labelStateValue.Text!="");
				ApiSettingsTab apiSettingsTab=Field<ApiSettingsTab>(frmDictationSetup,"_apiSettingsTab");
				WpfControls.UI.ComboBox comboShowFirst=Field<WpfControls.UI.ComboBox>(frmDictationSetup,"comboShowFirst");
				Assert.IsFalse(comboShowFirst.IsEnabled);
				StringAssert.Contains(apiSettingsTab.Editor!.GetRow("Speech.DraftsEnabled").Description,"leaves the practice","In the setting's own place.");
				StringAssert.Contains(apiSettingsTab.Editor.GetRow("Speech.DraftsEnabled").Description,"agreement");
				void Save(string value) {
					Assert.AreEqual("",apiSettingsTab.Editor!.SetValue("Speech.DraftsEnabled",value));
					WpfControls.UI.Button butSaveSettings=Field<WpfControls.UI.Button>(frmDictationSetup,"butSaveSettings");
					((EventHandler?)butSaveSettings.GetType().GetField("Click",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(butSaveSettings))!.Invoke(butSaveSettings,
						EventArgs.Empty);
					PumpUntil(() => !apiSettingsTab.IsBusy);
				}
				Save("true");
				CollectionAssert.AreEqual(new[] { DictationDraftTexts.AskTurnOn },listAsked);
				StringAssert.Contains(listAsked[0],"leave the practice");
				Assert.IsTrue(apiSettingsTab.HasChanges,"Not saved.");
				Assert.IsFalse(comboShowFirst.IsEnabled);
				isYes=true;
				Save("true");
				Assert.AreEqual(2,listAsked.Count);
				Assert.IsFalse(apiSettingsTab.HasChanges);
				Assert.IsTrue(comboShowFirst.IsEnabled);
				StringAssert.EndsWith(Field<WpfControls.UI.Label>(frmDictationSetup,"labelSettingsNote").Text,DictationDraftTexts.SettingsNote);
				Assert.AreEqual(DictationDraftTexts.ShowFirstSends,Field<WpfControls.UI.Label>(frmDictationSetup,"labelShowFirstSends").Text);
				void SaveShowFirst(DictationView dictationView) {
					comboShowFirst.SelectedIndex=(int)dictationView;
					Field<WpfControls.UI.Label>(frmDictationSetup,"labelComputerNote").Text="";
					typeof(FrmDictationSetup).GetMethod("butSaveComputer_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmDictationSetup,
						new object?[] { frmDictationSetup,EventArgs.Empty });
				}
				//Each dictation's text is then sent by itself: asked once, and No leaves it as it was.
				isYes=false;
				SaveShowFirst(DictationView.Summary);
				Assert.AreEqual(DictationDraftTexts.AskShowFirst,listAsked.Last());
				StringAssert.Contains(listAsked.Last(),"sent by itself as soon as it is ready");
				Assert.AreEqual((int)DictationView.AsDictated,comboShowFirst.SelectedIndex);
				Assert.AreEqual(0,listSaved.Count);
				isYes=true;
				SaveShowFirst(DictationView.FilledTemplate);
				PumpUntil(() => Field<WpfControls.UI.Label>(frmDictationSetup,"labelComputerNote").Text=="Saved.");
				CollectionAssert.AreEqual(new[] { DictationView.FilledTemplate },listSaved);
				Assert.AreEqual(4,listAsked.Count);
				SaveShowFirst(DictationView.Summary);
				PumpUntil(() => Field<WpfControls.UI.Label>(frmDictationSetup,"labelComputerNote").Text=="Saved.");
				Assert.AreEqual(4,listAsked.Count,"Another draft first is nothing new.");
				Save("false");
				Assert.AreEqual(4,listAsked.Count,"Turning them off asks nothing.");
				Assert.AreEqual("",Field<WpfControls.UI.Label>(frmDictationSetup,"labelShowFirstSends").Text);
				Assert.IsFalse(comboShowFirst.IsEnabled);
				Raise(frmDictationSetup,"FormClosed");
			});
		}

		///<summary>As the program opens it: this computer, then each part of the API in the background; a device saved; what was called when it closed.
		///</summary>
		[TestMethod]
		public void Window_ReadsEveryPart_SavesADevice_AndTellsTheProgram() {
			using DictationRig rig=new DictationRig();
			rig.Fake.ListDevices.AddRange(MakeDevices());
			foreach(SystemSetting systemSetting in MakeEntries()) {
				rig.Server.Settings.AddEntry(systemSetting,GetValue(systemSetting.Key));
			}
			WpfGalleryKit.RunSta(() => {
				SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
				DictationSetupWindowData dictationSetupWindowData=MakeData(canChange:true);
				dictationSetupWindowData.Client=new DictationSetupClient(() => rig.Session,new ApiETags(),_address);
				dictationSetupWindowData.Settings.FuncRead=part => ApiSettingsClient.Read(() => rig.Session,new ApiETags(),part,_address);
				int threadIdUi=Environment.CurrentManagedThreadId;
				List<string> listOnUiThread=new List<string>();
				List<DictationMicrophone> listMicrophones=MakeMicrophones();
				dictationSetupWindowData.FuncGetMicrophones=() => {
					if(Environment.CurrentManagedThreadId==threadIdUi) {
						listOnUiThread.Add("microphones");
					}
					return listMicrophones;
				};
				dictationSetupWindowData.FuncLoadComputer=() => {
					if(Environment.CurrentManagedThreadId==threadIdUi) {
						listOnUiThread.Add("settings");
					}
					return new DictationComputerSettings { ShortcutKey="F13" };
				};
				int countChanged=0;
				dictationSetupWindowData.ActionSetupChanged=() => countChanged++;
				FrmDictationSetup frmDictationSetup=new FrmDictationSetup(dictationSetupWindowData);
				WpfGalleryKit.RaiseLoad(frmDictationSetup);
				Raise(frmDictationSetup,"Shown");
				WpfControls.UI.Label labelStateValue=Field<WpfControls.UI.Label>(frmDictationSetup,"labelStateValue");
				PumpUntil(() => labelStateValue.Visible && labelStateValue.Text!="");
				Assert.AreEqual("",string.Join(", ",listOnUiThread),"Read on the UI thread.");
				Assert.AreEqual("Ready",labelStateValue.Text);
				Assert.AreEqual("F13",Field<WpfControls.UI.TextBox>(frmDictationSetup,"textShortcut").Text);
				WpfControls.UI.Grid gridDevices=Field<WpfControls.UI.Grid>(frmDictationSetup,"gridDevices");
				Assert.AreEqual(MakeDevices().Count,gridDevices.ListGridRows.Count);
				Assert.AreEqual("Dictation",Field<WpfControls.UI.Grid>(frmDictationSetup,"gridSettings").ListGridRows[1].Cells[0].Text,"Under its group's heading.");
				Assert.AreEqual(1,Field<WpfControls.UI.Grid>(frmDictationSetup,"gridAssistants").ListGridRows.Count);
				//A device saved: the list as the API has it, and the program told.
				DictationSaveAnswer dictationSaveAnswer=Save(frmDictationSetup,new SpeechDevice { DeviceKey="usb:1111:2222:77",Kind=DictationDevices.KindMicrophone,
					Name="Example Desk Mic",ProvNum=3 });
				Assert.AreEqual("",dictationSaveAnswer.Problem);
				Assert.AreEqual(MakeDevices().Count+1,gridDevices.ListGridRows.Count);
				Assert.AreEqual(1,countChanged);
				//Changed elsewhere: said, the list read again, and the edit window told to close.
				rig.Fake.ChangeDevicesElsewhere(MakeDevices().Take(1).ToList());
				dictationSaveAnswer=Save(frmDictationSetup,new SpeechDevice { DeviceKey="usb:1111:2222:78",Kind=DictationDevices.KindMicrophone,Name="Mic",ProvNum=3 });
				Assert.AreEqual(SpeechClient.MessageDevicesChanged,dictationSaveAnswer.Problem);
				Assert.IsTrue(dictationSaveAnswer.IsStale);
				Assert.AreEqual(1,gridDevices.ListGridRows.Count);
				Raise(frmDictationSetup,"FormClosed");
				Assert.AreEqual(2,countChanged,"When it closes, for the practice's settings too.");
			});
		}

		private static DictationSaveAnswer Save(FrmDictationSetup frmDictationSetup,SpeechDevice speechDevice) {
			MethodInfo methodInfo=typeof(FrmDictationSetup).GetMethod("SaveDeviceAsync",BindingFlags.Instance|BindingFlags.NonPublic)!;
			System.Threading.Tasks.Task<DictationSaveAnswer> task=(System.Threading.Tasks.Task<DictationSaveAnswer>)methodInfo.Invoke(frmDictationSetup,
				new object[] { speechDevice })!;
			PumpUntil(() => task.IsCompleted);
			return task.GetAwaiter().GetResult();
		}

		private static void PumpUntil(Func<bool> func) {
			DateTime dateTimeEnd=DateTime.UtcNow.AddSeconds(30);
			while(!func()) {
				Assert.IsTrue(DateTime.UtcNow<dateTimeEnd,"The window did not finish reading.");
				Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),DispatcherPriority.Background);
				Thread.Sleep(5);
			}
		}

		///<summary>Raises an event of the Frm as its frame does.</summary>
		private static void Raise(FrmODBase frmODBase,string name) {
			((EventHandler?)typeof(FrmODBase).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(frmODBase))?.Invoke(frmODBase,EventArgs.Empty);
		}

		private static T Field<T>(object instance,string name) {
			return (T)instance.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(instance)!;
		}
		#endregion The windows' own logic

		#region Fictional values
		private static List<ApiSettingChoice> MakeProviders() {
			return new List<ApiSettingChoice> { new ApiSettingChoice(1,"DOC1 - Provider, Alex"),new ApiSettingChoice(2,"DOC2 - Example, Sam"),
				new ApiSettingChoice(3,"HYG1 - Sample, Robin"),new ApiSettingChoice(4,"DOC0 - Former, Lee",isHidden:true) };
		}

		private static List<ApiSettingChoice> MakeUsers() {
			return new List<ApiSettingChoice> { new ApiSettingChoice(7,"Jordan"),new ApiSettingChoice(8,"Morgan"),new ApiSettingChoice(9,"Pat"),
				new ApiSettingChoice(10,"Taylor") };
		}

		private static List<DictationMicrophone> MakeMicrophones() {
			return new List<DictationMicrophone> {
				new DictationMicrophone { DeviceId="id-1",DeviceKey="usb:1111:2222:9",IsKeyUnique=true,Name="Microphone (Example Webcam)",SampleRate=48000,IsDefault=true },
				new DictationMicrophone { DeviceId="id-2",DeviceKey="usb:1111:3333:a1b2",IsKeyUnique=true,Name="Microphone (Example Lapel Receiver)",SampleRate=48000 },
				new DictationMicrophone { DeviceId="id-3",DeviceKey="name:1111:4444:Headset (Example Headset)",Name="Headset (Example Headset)",SampleRate=8000 },
			};
		}

		private static List<SpeechDevice> MakeDevices() {
			SpeechDeviceButton Button(string button,string action) {
				return new SpeechDeviceButton { Button=button,Action=action };
			}
			return new List<SpeechDevice> {
				new SpeechDevice { DeviceKey="usb:1111:3333:a1b2",Kind=DictationDevices.KindMicrophone,Name="Lapel microphone, chair 1",ProvNum=1 },
				new SpeechDevice { DeviceKey="usb:1111:3333:a1b3",Kind=DictationDevices.KindMicrophone,Name="Lapel microphone, chair 2",ProvNum=1 },
				new SpeechDevice { DeviceKey="bt:001122aabb01",Kind=DictationDevices.KindButtons,Name="Example Ring Remote",ProvNum=1,
					Buttons=new List<SpeechDeviceButton> { Button("Key.F13","Note"),Button("Key.F14","Pause"),Button("Key.F15","Perio") } },
				new SpeechDevice { DeviceKey="bt:001122aabb02",Kind=DictationDevices.KindMicrophone,Name="Example Headband Mic",ProvNum=3 },
				new SpeechDevice { DeviceKey="name:1111:5555:Example Clicker",Kind=DictationDevices.KindButtons,Name="Example Clicker",ProvNum=3,
					Buttons=new List<SpeechDeviceButton> { Button("Consumer.00CD","Note") } },
				new SpeechDevice { DeviceKey="bt:001122aabb03",Kind=DictationDevices.KindMicrophone,Name="Example Clip Mic",ProvNum=4 },
			};
		}

		private static JsonElement? Json(string json) {
			return JsonDocument.Parse(json).RootElement.Clone();
		}

		private static List<SystemSetting> MakeEntries() {
			SystemSetting Entry(int order,string key,string group,string type,string label,string defaultJson,string description="") {
				return new SystemSetting { Part="Speech",Order=order,Key=key,Group=group,Kind="Setting",Type=type,Label=label,Default=Json(defaultJson),
					Description=description,Permission="SecurityAdmin" };
			}
			List<SystemSetting> listEntries=new List<SystemSetting> {
				Entry(1,"Speech.DraftsEnabled","Drafts","Boolean","Drafts by the language model","false"),
				Entry(2,"Speech.Ambient.Enabled","Ambient recording","Boolean","Offer ambient recording","false"),
				Entry(3,"Speech.Ambient.MaxMinutes","Ambient recording","Integer","A recording stops after","60"),
				Entry(4,"Speech.RetentionDays","Keeping","Integer","Jobs are kept for","7"),
				Entry(5,"Speech.Enabled","Dictation","Boolean","Dictation","false"),
				Entry(6,"Speech.DictationFolder","Dictation","Text","Dictation folder","\"\""),
			};
			listEntries.AddRange(new[] {
				Entry(7,"Speech.Ambient.AppointmentTypes","Ambient recording","ReferenceList","Appointment types","[]"),
				Entry(8,"Speech.Ambient.ConsentText","Ambient recording","Text","Consent text","\"\""),
				Entry(9,"Speech.Ambient.Announcement","Ambient recording","Text","Announcement","\"\""),
				Entry(10,"Speech.Ambient.ResumeLine","Ambient recording","Text","Resume line","\"We're recording again.\""),
				Entry(11,"Speech.Ambient.AgreeSeconds","Ambient recording","Integer","Agree seconds","120"),
				Entry(12,"Speech.Ambient.OtherPatientSeconds","Ambient recording","Integer","Other patient seconds","60"),
			});
			listEntries[6].ReferenceKind="AppointmentType";
			listEntries[6].IsNullable=false;
			listEntries[6].MaxItems=100;
			foreach(SystemSetting systemSetting in listEntries.Where(x => x.Key.EndsWith("Seconds"))) {
				systemSetting.Unit="seconds";
				systemSetting.Minimum=10;
				systemSetting.Maximum=600;
			}
			listEntries[7].MaxLength=4000;
			listEntries[8].MaxLength=2000;
			listEntries[9].MaxLength=500;
			listEntries[2].Unit="minutes";
			listEntries[3].Unit="days";
			return listEntries;
		}

		private static System.Text.Json.Nodes.JsonNode? GetValue(string key) {
			switch(key) {
				case "Speech.Enabled": return true;
				case "Speech.DictationFolder": return @"\\server.example.com\dictation";
				case "Speech.RetentionDays": return 7L;
				case "Speech.Ambient.MaxMinutes": return 60L;
				case "Speech.Ambient.AppointmentTypes": return new System.Text.Json.Nodes.JsonArray();
				case "Speech.Ambient.ConsentText":
				case "Speech.Ambient.Announcement": return "";
				case "Speech.Ambient.ResumeLine": return "We're recording again.";
				case "Speech.Ambient.AgreeSeconds": return 120L;
				case "Speech.Ambient.OtherPatientSeconds": return 60L;
			}
			return false;
		}

		private static ApiSettingsSection MakeSection() {
			ApiSettingsSection apiSettingsSection=new ApiSettingsSection { Part="Speech",ETag="\"1\"",Entries=MakeEntries() };
			foreach(SystemSetting systemSetting in apiSettingsSection.Entries) {
				apiSettingsSection.Values[systemSetting.Key]=GetValue(systemSetting.Key);
			}
			return apiSettingsSection;
		}

		private static DictationComputerRead MakeComputer(Action<SpeechTranscriber>? action=null) {
			SpeechTranscriber speechTranscriber=new SpeechTranscriber { State="Ready",Device="Gpu",DeviceName="Example Graphics 16 GB",Model="large-v3-q5_0",
				Version="1.0.0",ServerDateTime=_now,DateTimeLastHeard=_now.AddSeconds(-20),DateTimeStarted=_now.AddHours(-6) };
			action?.Invoke(speechTranscriber);
			return new DictationComputerRead { Transcriber=speechTranscriber,PracticeTime=ApiPracticeTime.FromName("America/Los_Angeles"),
				Queue=new SpeechQueue { Waiting=2,Transcribing=1,OldestWaiting=_now.AddMinutes(-3),ServerDateTime=_now } };
		}

		private static DictationButtonPress Press(string button,bool isActing) {
			return new DictationButtonPress { DeviceKey="bt:001122aabb09",IsKeyUnique=true,DeviceName="Example Ring Remote",Button=button,ActsElsewhere=isActing };
		}

		private static ApiSettingReferences MakeReferences() {
			return ApiSettingReferences.FromLists(new Dictionary<string,List<ApiSettingChoice>> { ["AppointmentType"]=new List<ApiSettingChoice> {
				new ApiSettingChoice(5,"Consultation",false),new ApiSettingChoice(8,"New patient exam",false),new ApiSettingChoice(9,"Hygiene",false) } });
		}

		private static DictationSetupWindowData MakeData(bool canChange) {
			DictationSetupWindowData dictationSetupWindowData=new DictationSetupWindowData();
			dictationSetupWindowData.Settings.Address=_address;
			dictationSetupWindowData.Settings.FuncIsAuthorized=x => canChange;
			dictationSetupWindowData.Settings.References=MakeReferences();
			dictationSetupWindowData.ListProviders=MakeProviders();
			dictationSetupWindowData.ListUsers=MakeUsers();
			dictationSetupWindowData.ButtonSource=new FakeButtonSource();
			return dictationSetupWindowData;
		}
		#endregion Fictional values

		///<summary>A window in a state, its Load raised.</summary>
		private static FrmODBase CreateWindow(string state) {
			string window=state.Substring(0,state.IndexOf('-'));
			state=state.Substring(window.Length+1);
			switch(window) {
				case "press": {
					FakeButtonSource fakeButtonSource=new FakeButtonSource();
					FrmDictationPressButton frmDictationPressButton=new FrmDictationPressButton(fakeButtonSource,new string[0],
						state=="other" ? "bt:001122aabb01" : "",state=="other" ? "Example Ring Remote" : "");
					WpfGalleryKit.RaiseLoad(frmDictationPressButton);
					Raise(frmDictationPressButton,"Shown");
					if(state=="other") {
						fakeButtonSource.Press(new DictationButtonPress { DeviceKey="usb:1111:2222:5",DeviceName="Example Office Keyboard",Button="Key.A" });
					}
					else if(state=="heard") {
						fakeButtonSource.Press(Press("Key.F13",isActing:false));
					}
					return frmDictationPressButton;
				}
				case "setting": {//SCRIBE-3: Edit Setting of what turns drafts on, with what then leaves the practice
					ApiSettingsSection apiSettingsSectionSetting=MakeSection();
					apiSettingsSectionSetting.Values["Speech.Ambient.ConsentText"]="We would like to record what we say in your visits, so that your dentist can listen to you instead of typing.\n\n"
						+"The recording is turned into a note for your chart and then deleted. You can say no, and you can change your mind at any time.";
					ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(DictationSetupTexts.WithDictationFirst(apiSettingsSectionSetting),MakeReferences());
					FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(apiSettingsEditor,apiSettingsEditor.GetRow(
						state=="visits" ? "Speech.Ambient.Enabled" : state=="visits-consent" ? "Speech.Ambient.ConsentText" : "Speech.DraftsEnabled"));
					WpfGalleryKit.RaiseLoad(frmApiSettingEdit);
					return frmApiSettingEdit;
				}
				case "microphone":
				case "buttons": {
					DictationDeviceEditData dictationDeviceEditData=new DictationDeviceEditData { ListProviders=MakeProviders(),ListDevices=MakeDevices(),
						ListConnected=MakeMicrophones(),FuncPress=x => null };
					if(window=="buttons" && state=="add") {
						dictationDeviceEditData.IsNew=true;
						dictationDeviceEditData.PressFirst=Press("Key.VolumeUp",isActing:true);
						dictationDeviceEditData.Device=new SpeechDevice { Kind=DictationDevices.KindButtons,DeviceKey="bt:001122aabb09",Name="Example Ring Remote",
							Buttons=new List<SpeechDeviceButton> { new SpeechDeviceButton { Button="Key.VolumeUp",Action="Note" } } };
					}
					else if(window=="buttons") {
						int number=12;
						dictationDeviceEditData.Device=new SpeechDevice { Kind=DictationDevices.KindButtons,DeviceKey="name:1111:5555:Example Keypad",Name="Example Keypad",
							ProvNum=1,Buttons=SpeechButtonActions.All.Select(x => new SpeechDeviceButton { Button="Key.F"+(++number),Action=x }).ToList() };
					}
					else if(state=="edit") {
						dictationDeviceEditData.Device=MakeDevices().Last();//its provider is hidden
					}
					else if(state=="add-model") {
						dictationDeviceEditData.ListConnected=MakeMicrophones().Skip(2).ToList();
					}
					else if(state=="add-again") {
						dictationDeviceEditData.ListConnected=MakeMicrophones().Skip(1).Take(1).ToList();
					}
					FrmDictationDeviceEdit frmDictationDeviceEdit=new FrmDictationDeviceEdit(dictationDeviceEditData);
					WpfGalleryKit.RaiseLoad(frmDictationDeviceEdit);
					return frmDictationDeviceEdit;
				}
				case "review": {
					FrmDictationAssistantEdit frmDictationAssistantEdit=new FrmDictationAssistantEdit(state=="add" ? null
						: new SpeechReviewAssistant { UserNum=7,ProvNums=new List<long> { 1,4 } },new long[] { 7 },MakeUsers(),MakeProviders(),
						x => System.Threading.Tasks.Task.FromResult(new DictationSaveAnswer()));
					WpfGalleryKit.RaiseLoad(frmDictationAssistantEdit);
					return frmDictationAssistantEdit;
				}
			}
			if(window=="word") {
				WorkCodeTable workCodeTable=MakeWords("suggested");
				WorkCodeRow workCodeRow=state=="surfaces" ? workCodeTable.GetRows().First(x => x.Word.Key=="Composite" && x.Choice.ProcCode!="")
					: workCodeTable.GetRows().First(x => x.Word.Key==(state=="bridge" ? "PonticMetal" : "Denture"));
				FrmDictationWordEdit frmDictationWordEdit=new FrmDictationWordEdit(workCodeTable,workCodeRow,() => 0);
				WpfGalleryKit.RaiseLoad(frmDictationWordEdit);
				return frmDictationWordEdit;
			}
			DictationSetupWindowData dictationSetupWindowData=MakeData(canChange:state!="readonly");
			dictationSetupWindowData.FuncCanChangeWords=() => state!="readonly";
			FrmDictationSetup frmDictationSetup=new FrmDictationSetup(dictationSetupWindowData);
			WpfGalleryKit.RaiseLoad(frmDictationSetup);
			frmDictationSetup.ShowWords(window=="words" && state=="notread" ? null : MakeWords(state),"Your procedure codes could not be read. Press Reload.");
			ShowComputer1(frmDictationSetup,window=="computer1" ? state : "saved");
			frmDictationSetup.ShowDevices(window=="devices" && state=="notserved"
				? new DictationDevicesRead { Message="The OpenPMS API at "+_address+" does not keep the providers' microphones and buttons. Dictation works without them: it "
					+"starts on the screen, with this computer's microphone." }
				: new DictationDevicesRead { Devices=state=="empty" ? new List<SpeechDevice>() : MakeDevices(),ETag="\"1\"" });
			ApiSettingsSection apiSettingsSection=MakeSection();
			if(state=="drafts") {
				apiSettingsSection.Values["Speech.DraftsEnabled"]=true;
			}
			if(state.StartsWith("visits-missing") || state=="visits") {
				apiSettingsSection.Values["Speech.Ambient.Enabled"]=true;
			}
			if(state=="visits") {
				apiSettingsSection.Values["Speech.DraftsEnabled"]=true;
				apiSettingsSection.Values["Speech.Ambient.AppointmentTypes"]=new System.Text.Json.Nodes.JsonArray(5L,8L);
				apiSettingsSection.Values["Speech.Ambient.ConsentText"]="We would like to record what we say in your visits, so that your dentist can listen to you instead of typing.";
				apiSettingsSection.Values["Speech.Ambient.Announcement"]="Before we begin: I would like to record this visit. Is that all right with everyone in the room?";
			}
			if(state=="nofolder" || state=="off") {
				apiSettingsSection.Values["Speech.DictationFolder"]="";
				apiSettingsSection.Values["Speech.Enabled"]=state=="nofolder";
			}
			if(window=="practice" && state=="notserved") {
				frmDictationSetup.ShowSettings(ApiSettingsSection.NotServed("Speech","The OpenPMS API at "+_address+" does not offer the practice settings this version of "
					+"Open PMS edits."));
			}
			else {
				frmDictationSetup.ShowSettings(apiSettingsSection);
			}
			if(state=="folderunreachable") {
				SetField(frmDictationSetup,"_folderTested",@"\\server.example.com\dictation");
				SetField(frmDictationSetup,"_folderProblem",@"The folder \\server.example.com\dictation could not be reached from this computer.");
				frmDictationSetup.ShowSettings(apiSettingsSection);
			}
			if(window=="practice" && state=="changed") {
				ApiSettingsTab apiSettingsTab=Field<ApiSettingsTab>(frmDictationSetup,"_apiSettingsTab");
				apiSettingsTab.Editor!.SetValue("Speech.RetentionDays","14");
				typeof(ApiSettingsTab).GetMethod("Fill",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(apiSettingsTab,null);
			}
			frmDictationSetup.ShowAssistants(window=="practice" && state=="notserved"
				? new DictationAssistantsRead { Message="The OpenPMS API at "+_address+" does not keep who may review for whom. Each user then reviews only their own "
					+"dictations." }
				: window=="practice" && state=="off" ? new DictationAssistantsRead()//as a practice finds it
				: new DictationAssistantsRead { Assistants=new List<SpeechReviewAssistant> { new SpeechReviewAssistant { UserNum=7,ProvNums=new List<long> { 1,2 } },
					new SpeechReviewAssistant { UserNum=9,ProvNums=new List<long> { 3 } } } });
			frmDictationSetup.ShowComputer(window!="transcription" ? MakeComputer()
				: state=="cpu" ? MakeComputer(x => { x.Device="Cpu"; x.DeviceName=null; })
				: state=="paused" ? MakeComputer(x => x.State="PausedForOtherProgram")
				: state=="folder" ? MakeComputer(x => x.Problem="FolderUnreachable")
				: state=="off" ? MakeComputer(x => { x.State="Offline"; x.DateTimeLastHeard=_now.AddHours(-2); })
				: state=="never" ? MakeComputer(x => { x.State="Offline"; x.DateTimeLastHeard=null; x.DateTimeStarted=null; x.Model=null; x.Version=null; })
				: state=="notserved" ? new DictationComputerRead { Message="The OpenPMS API at "+_address+" does not say how the transcription computer is. Recordings are "
					+"transcribed all the same when it runs." }
				: MakeComputer());
			frmDictationSetup.SelectTab(Array.IndexOf(new[] { "computer1","devices","practice","words","transcription" },window));
			if(state=="filled") {
				//Without what has no code, which stands first: the rest of the page, which a grid that is not on screen cannot be scrolled to.
				WpfControls.UI.Grid grid=Field<WpfControls.UI.Grid>(frmDictationSetup,"gridWords");
				grid.BeginUpdate();
				List<WpfControls.UI.GridRow> listRows=grid.ListGridRows.Where(x => ((WorkCodeRow)x.Tag).Choice.ProcCode!="").ToList();
				grid.ListGridRows.Clear();
				listRows.ForEach(x => grid.ListGridRows.Add(x));
				grid.EndUpdate();
			}
			if(state=="changed" && window=="words") {
				WpfControls.UI.Grid grid=Field<WpfControls.UI.Grid>(frmDictationSetup,"gridWords");
				grid.SetSelected(grid.ListGridRows.FindIndex(x => ((WorkCodeRow)x.Tag).Word.Key=="Veneer"));
			}
			return frmDictationSetup;
		}

		///<summary>The page of a made-up practice: as it finds it, with a code chosen by hand, and as it saved it.</summary>
		private static WorkCodeTable MakeWords(string state) {
			SpeechReaderTests.PracticeSetup practiceSetup=SpeechReaderTests.MadeUpList.Create();
			practiceSetup.AddAutoCode("Amalgam",(1101,new[] { AutoCondition.One_Surf }),(1102,new[] { AutoCondition.Two_Surf }),(1103,new[] { AutoCondition.Three_Surf }));
			practiceSetup.AddQuick("Night guard",7101);
			WorkCodeTable workCodeTable=WorkCodeTable.Create(new ConditionCodes(practiceSetup.Codes,new WorkCodeChoices()),"");
			if(state=="suggested" || state=="filled") {
				return workCodeTable;
			}
			SpeechReaderTests.MadeUpList.Add(practiceSetup,1501,TreatmentArea.Tooth,"Veneer made by the lab");
			SpeechReaderTests.MadeUpList.Add(practiceSetup,9001,TreatmentArea.Tooth,"Watch");
			workCodeTable.SetCode(new WorkCodeChoice("Veneer","Z1501"));
			workCodeTable.SetFindingCode("Z9001");
			return state=="changed" ? workCodeTable : WorkCodeTable.Create(new ConditionCodes(practiceSetup.Codes,workCodeTable.GetChoices()),"Z9001");
		}

		private static void ShowComputer1(FrmDictationSetup frmDictationSetup,string state) {
			DictationComputerSettings dictationComputerSettings=new DictationComputerSettings { MicrophoneDeviceId="id-1",MicrophoneDeviceKey="usb:1111:2222:9",
				ShortcutKey="F13" };
			if(state=="changed") {
				dictationComputerSettings.MicrophoneDeviceId="id-gone";
				dictationComputerSettings.MicrophoneDeviceKey="bt:001122aabb77";
			}
			frmDictationSetup.ShowThisComputer(dictationComputerSettings,state=="nomicrophone" ? new List<DictationMicrophone>() : MakeMicrophones(),
				isHoldToTalk:false,state=="drafts" ? DictationView.Summary : DictationView.AsDictated);
			DictationMicrophoneTestResult Result(float peakLevel) {
				DictationMicrophoneTestResult dictationMicrophoneTestResult=new DictationMicrophoneTestResult();
				typeof(DictationMicrophoneTestResult).GetProperty("PeakLevel")!.SetValue(dictationMicrophoneTestResult,peakLevel);
				return dictationMicrophoneTestResult;
			}
			switch(state) {
				case "changed":
					frmDictationSetup.TakeShortcut(System.Windows.Forms.Keys.Control|System.Windows.Forms.Keys.Shift|System.Windows.Forms.Keys.D);
					Field<WpfControls.UI.TextVInt>(frmDictationSetup,"textVIntPerioPause").Text="0";
					break;
				case "testing":
					frmDictationSetup.ShowTesting(0.12f,TimeSpan.FromSeconds(2.2));
					break;
				case "heard":
					frmDictationSetup.ShowTestResult(Result(0.4f),48000);
					break;
				case "lowrate":
					frmDictationSetup.ShowTestResult(Result(0.4f),8000);
					break;
				case "silent":
					frmDictationSetup.ShowTestResult(Result(0f),48000);
					break;
				case "shortcutrefused":
					frmDictationSetup.TakeShortcut(System.Windows.Forms.Keys.F5);
					break;
			}
		}

		private static void SetField(object instance,string name,object value) {
			instance.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(instance,value);
		}
	}
}
