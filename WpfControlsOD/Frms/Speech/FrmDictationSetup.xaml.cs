// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): Setup > Chart > Dictation. This Computer: the microphone and its test, the shortcut key, the tones,
// and the user's own press or hold. Providers' Devices: who wears which microphone and buttons, and what each button does; each change is saved at
// once. Practice: the Speech part of the OpenPMS API's settings catalog, dictation on or off and its folder first, and who may review for whom.
// Transcription Computer: how it is, read again while the tab is open. A part the API does not serve says so in its place and leaves the others
// usable. Practice and Providers' Devices need Security Admin; without it they are read only and say so. The API, the disk, the share, the database
// and the devices are reached on background threads; the logic is OpenPmsDentalBusiness\Api\Speech's (DictationSetup...).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmDictationSetup:FrmODBase {
		private const int _indexTabThisComputer=0;
		private const int _indexTabDevices=1;
		private const int _indexTabPractice=2;
		private const int _indexTabWords=3;
		private const int _indexTabComputer=4;
		private readonly DictationSetupWindowData _dictationSetupWindowData;
		private readonly ApiSettingsTab _apiSettingsTab;
		private readonly bool _canChangePractice;
		///<summary>The service reports at least once a minute, and its state's event does not come when only its problem changes: the tab asks again.
		///</summary>
		private readonly DispatcherTimer _dispatcherTimerComputer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(15) };
		private DictationComputerSettings _dictationComputerSettings=new DictationComputerSettings();
		private bool _isHoldToTalk;
		private DictationView _dictationViewFirst;
		private bool _isComputerLoaded;
		private int _indexMicrophoneLoaded;
		private List<DictationMicrophone> _listConnected=new List<DictationMicrophone>();
		private DictationDevicesRead _dictationDevicesRead=new DictationDevicesRead();
		private DictationAssistantsRead _dictationAssistantsRead=new DictationAssistantsRead();
		private CancellationTokenSource? _cancellationTokenSourceTest;
		private IDisposable? _playback;
		private bool _isReadingComputer;
		///<summary>The dictation folder tried last from this computer, and what was wrong with it ("" nothing).</summary>
		private string _folderTested="";
		private string _folderProblem="";
		private bool _isBusy;
		private bool _isClosed;

		public FrmDictationSetup(DictationSetupWindowData dictationSetupWindowData) {
			_dictationSetupWindowData=dictationSetupWindowData;
			_canChangePractice=dictationSetupWindowData.CanChangePractice;
			InitializeComponent();
			ApiSettingsWindowData apiSettingsWindowData=dictationSetupWindowData.Settings;
			Func<string,ApiSettingsSection> funcRead=apiSettingsWindowData.FuncRead;
			apiSettingsWindowData.FuncRead=part => DictationSetupTexts.WithDictationFirst(funcRead(part));
			_apiSettingsTab=new ApiSettingsTab(this,ApiSettingsParts.Speech,apiSettingsWindowData,gridSettings,labelSettingsMessage,labelSettingsNote,
				butEditSetting,butSaveSettings,butReloadSettings,"");
			_apiSettingsTab.ReadOnlyNote=_canChangePractice ? "" : DictationSetupTexts.GetReadOnlyNote();
			_apiSettingsTab.FuncNote=GetPracticeNote;
			_apiSettingsTab.FuncConfirmSave=ConfirmSettingsAsync;
			Load+=FrmDictationSetup_Load;
			Shown+=FrmDictationSetup_Shown;
			FormClosing+=FrmDictationSetup_FormClosing;
			FormClosed+=FrmDictationSetup_FormClosed;
			PreviewKeyDown+=FrmDictationSetup_PreviewKeyDown;
			textShortcut.PreviewKeyDown+=textShortcut_PreviewKeyDown;
			comboMicrophone.SelectionChangeCommitted+=(sender,e) => ShowComputerNote();
			comboShowFirst.Items.Add("As Dictated",DictationView.AsDictated);
			comboShowFirst.Items.Add("Summary",DictationView.Summary);
			comboShowFirst.Items.Add("Filled Template",DictationView.FilledTemplate);
			comboShowFirst.SelectionChangeCommitted+=(sender,e) => ShowComputerNote();
			textVIntPerioPause.TextChanged+=(sender,e) => ShowComputerNote();
			gridDevices.CellDoubleClick+=(sender,e) => butEditDevice_Click(sender,EventArgs.Empty);
			gridAssistants.CellDoubleClick+=(sender,e) => butEditAssistant_Click(sender,EventArgs.Empty);
			gridWords.CellDoubleClick+=(sender,e) => butEditWord_Click(sender,EventArgs.Empty);
			_dispatcherTimerComputer.Tick+=dispatcherTimerComputer_Tick;
			//The grid fits its columns to its width only when it has rows: an empty list, filled before its tab was laid out, is filled again.
			gridDevices.SizeChanged+=(sender,e) => {
				if(gridDevices.ListGridRows.Count==0) {
					FillDevices();
				}
			};
			gridAssistants.SizeChanged+=(sender,e) => {
				if(gridAssistants.ListGridRows.Count==0) {
					FillAssistants();
				}
			};
		}

		#region Opening and closing
		private void FrmDictationSetup_Load(object? sender,EventArgs e) {
			Lang.F(this);
			foreach(Label label in new[] { labelMicrophoneNote,labelShowFirstNote,labelShowFirstSends,labelComputerNote,labelDevicesMessage,labelDevicesNote,labelAssistantsMessage,labelAssistantsNote,
				labelComputerMessage,labelComputerFoot })
			{
				label.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			}
			borderLevel.BorderBrush=UiTheme.GetBrushWpf(EnumUiColor.StrokeStrong);
			borderLevel.Background=UiTheme.GetBrushWpf(EnumUiColor.SurfaceRaised);
			borderLevelBar.Background=UiTheme.GetBrushWpf(EnumUiColor.Accent);
			gridDevices.BeginUpdate();
			gridDevices.Columns.Clear();
			gridDevices.Columns.Add(new GridColumn("Provider",190));
			gridDevices.Columns.Add(new GridColumn("Device",210));
			gridDevices.Columns.Add(new GridColumn("Kind",80));
			gridDevices.Columns.Add(new GridColumn("Buttons",180) { IsWidthDynamic=true });
			gridDevices.Columns.Add(new GridColumn("Connected here",100));
			gridDevices.EndUpdate();
			gridAssistants.BeginUpdate();
			gridAssistants.Columns.Clear();
			gridAssistants.Columns.Add(new GridColumn("User",200));
			gridAssistants.Columns.Add(new GridColumn("May review the dictations of",300) { IsWidthDynamic=true });
			gridAssistants.EndUpdate();
			ShowWords(null,"Reading your codes...");
			ShowDevices(new DictationDevicesRead { Message="Asking the OpenPMS API..." });
			ShowAssistants(new DictationAssistantsRead { Message="Asking the OpenPMS API..." });
			ShowComputer(new DictationComputerRead { Message="Asking the OpenPMS API..." });
			ShowThisComputer(_dictationComputerSettings,_listConnected,isHoldToTalk:false);
			_isComputerLoaded=false;
			butSaveComputer.IsEnabled=false;
			labelComputerNote.Text="Reading this computer's settings...";
		}

		private async void FrmDictationSetup_Shown(object? sender,EventArgs e) {
			try {
				await ReadThisComputerAsync();
				await ReadWordsAsync();
				if(_isClosed || _dictationSetupWindowData.Client==null) {
					return;
				}
				await _apiSettingsTab.LoadAsync();
				ShowDraftsOn();
				await ReadDevicesAsync();
				await ReadAssistantsAsync();
				await ReadComputerAsync(isBackground:false);
				if(!_isClosed) {
					_dispatcherTimerComputer.Start();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("Dictation Setup could not be read",ex);
			}
		}

		private void FrmDictationSetup_FormClosing(object? sender,CancelEventArgs e) {
			if(_isBusy || _apiSettingsTab.IsBusy) {
				e.Cancel=true;
				return;
			}
			if((_apiSettingsTab.HasChanges || IsThisComputerChanged() || _workCodeTable?.IsChangedByHand==true)
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Close without saving the changed settings?"))
			{
				e.Cancel=true;
			}
		}

		private void FrmDictationSetup_FormClosed(object? sender,EventArgs e) {
			_isClosed=true;
			_dispatcherTimerComputer.Stop();
			_cancellationTokenSourceTest?.Cancel();//the test ends in the background and deletes its file
			StopPlayback();
			_dictationSetupWindowData.ActionSetupChanged();
		}

		private void ShowFailure(string what,Exception ex) {
			ApiLog.Write("Dictation Setup: "+what+": "+ex.GetType().Name);
			if(!_isClosed) {
				MsgBox.Show(this,what+": "+ex.Message);
			}
		}

		public void SelectTab(int index) {
			tabControl.SelectedIndex=index;
		}

		///<summary>For the gallery: the settings given beforehand (ApiSettingsWindowData.SectionsPreloaded).</summary>
		public void ShowSettings(ApiSettingsSection apiSettingsSection) {
			ApiSettingsGridView.SetColumns(gridSettings,300,160);
			_apiSettingsTab.Show(DictationSetupTexts.WithDictationFirst(apiSettingsSection));
			ShowDraftsOn();
			ShowPracticeButtons();
		}
		#endregion Opening and closing

		#region This Computer
		private async System.Threading.Tasks.Task ReadThisComputerAsync() {
			DictationSetupWindowData dictationSetupWindowData=_dictationSetupWindowData;
			DictationComputerSettings dictationComputerSettings=new DictationComputerSettings();
			List<DictationMicrophone> listConnected=new List<DictationMicrophone>();
			bool isHoldToTalk=false;
			DictationView dictationViewFirst=DictationView.AsDictated;
			await System.Threading.Tasks.Task.Run(() => {
				dictationComputerSettings=dictationSetupWindowData.FuncLoadComputer();
				listConnected=dictationSetupWindowData.FuncGetMicrophones();
				isHoldToTalk=dictationSetupWindowData.FuncGetIsHoldToTalk();
				dictationViewFirst=dictationSetupWindowData.FuncGetShowFirst();
			});
			if(!_isClosed) {
				ShowThisComputer(dictationComputerSettings,listConnected,isHoldToTalk,dictationViewFirst);
			}
		}

		///<summary>This computer's settings as read or saved, with the microphones connected now.</summary>
		public void ShowThisComputer(DictationComputerSettings dictationComputerSettings,List<DictationMicrophone> listConnected,bool isHoldToTalk,
			DictationView dictationViewFirst=DictationView.AsDictated)
		{
			_dictationComputerSettings=dictationComputerSettings;
			_isHoldToTalk=isHoldToTalk;
			_dictationViewFirst=dictationViewFirst;
			comboShowFirst.SelectedIndex=(int)dictationViewFirst;
			ShowDraftsOn();
			textShortcut.Text=dictationComputerSettings.ShortcutKey;
			ShowShortcutNote("");
			checkTones.Checked=dictationComputerSettings.AreTonesOn;
			textVIntPerioPause.Value=dictationComputerSettings.PerioPauseMinutes;
			radioPress.Checked=!isHoldToTalk;
			radioHold.Checked=isHoldToTalk;
			ShowMicrophones(listConnected);
			_isComputerLoaded=true;
			butSaveComputer.IsEnabled=true;
			ShowComputerNote();
		}

		///<summary>SCRIBE-3: Show First has an effect only while the practice has drafts on, as the settings were last read.</summary>
		private void ShowDraftsOn() {
			bool areOn=DictationSetupTexts.AreDraftsOn(_apiSettingsTab.Editor);
			comboShowFirst.IsEnabled=areOn;
			labelShowFirstSends.Text=areOn ? DictationDraftTexts.ShowFirstSends : "";
			labelShowFirstNote.Text=areOn ? "What you see first when a dictation is ready to check. You can show the others there too."
				: "Used when the practice turns drafts on (the Practice tab). Until then a dictation is shown as dictated.";
		}

		private void ShowMicrophones(List<DictationMicrophone> listConnected) {
			_listConnected=listConnected;
			List<DictationMicrophoneItem> listItems=DictationSetupTexts.GetMicrophoneItems(listConnected,_dictationComputerSettings,out int indexSelected);
			comboMicrophone.Items.Clear();
			foreach(DictationMicrophoneItem dictationMicrophoneItem in listItems) {
				comboMicrophone.Items.Add(dictationMicrophoneItem.Text,dictationMicrophoneItem);
			}
			comboMicrophone.SelectedIndex=indexSelected;
			_indexMicrophoneLoaded=indexSelected;
			if(listConnected.Count==0) {
				ShowTest("No microphone is connected to this computer. Connect one, then press Refresh List.",EnumUiColor.Warning);
			}
			else {
				ShowTest("Test records 5 seconds and plays them back. Nothing is sent, and the recording is deleted.",EnumUiColor.TextSecondary);
			}
			FillDevices();//which of the providers' microphones are connected here
		}

		///<summary>What the tab shows, as it would be saved.</summary>
		private DictationComputerSettings GetThisComputer() {
			DictationComputerSettings dictationComputerSettings=new DictationComputerSettings {
				MicrophoneDeviceId=_dictationComputerSettings.MicrophoneDeviceId,MicrophoneDeviceKey=_dictationComputerSettings.MicrophoneDeviceKey,
				ShortcutKey=textShortcut.Text,AreTonesOn=checkTones.Checked==true,
				PerioPauseMinutes=textVIntPerioPause.IsValid() ? textVIntPerioPause.Value : _dictationComputerSettings.PerioPauseMinutes };
			if(comboMicrophone.SelectedItem is DictationMicrophoneItem dictationMicrophoneItem && !dictationMicrophoneItem.IsNotConnected) {
				dictationComputerSettings.MicrophoneDeviceId=dictationMicrophoneItem.Microphone?.DeviceId??"";
				dictationComputerSettings.MicrophoneDeviceKey=dictationMicrophoneItem.Microphone?.DeviceKey??"";
			}
			return dictationComputerSettings;
		}

		private bool IsThisComputerChanged() {
			return _isComputerLoaded && (comboMicrophone.SelectedIndex!=_indexMicrophoneLoaded || textShortcut.Text!=_dictationComputerSettings.ShortcutKey
				|| (checkTones.Checked==true)!=_dictationComputerSettings.AreTonesOn || radioHold.Checked!=_isHoldToTalk
				|| comboShowFirst.SelectedIndex!=(int)_dictationViewFirst
				|| textVIntPerioPause.Text!=_dictationComputerSettings.PerioPauseMinutes.ToString());
		}

		private void ShowComputerNote() {
			labelComputerNote.Text=IsThisComputerChanged() ? "Changed. Press Save to keep it." : "";
		}

		private async void butSaveComputer_Click(object? sender,EventArgs e) {
			try {
				if(_isBusy || !_isComputerLoaded) {
					return;
				}
				if(!textVIntPerioPause.IsValid()) {
					MsgBox.Show(this,"Please fix entry errors first.");
					return;
				}
				DictationComputerSettings dictationComputerSettings=GetThisComputer();
				bool isHoldToTalk=radioHold.Checked;
				bool isHoldChanged=isHoldToTalk!=_isHoldToTalk;
				DictationView dictationViewFirst=(DictationView)comboShowFirst.SelectedIndex;
				bool isShowFirstChanged=dictationViewFirst!=_dictationViewFirst;
				DictationSetupWindowData dictationSetupWindowData=_dictationSetupWindowData;
				if(isShowFirstChanged && _dictationViewFirst==DictationView.AsDictated && !dictationSetupWindowData.FuncConfirm(this,DictationDraftTexts.AskShowFirst)) {
					comboShowFirst.SelectedIndex=(int)_dictationViewFirst;//nothing is saved; the other changes are still there to save
					ShowComputerNote();
					return;
				}
				SetBusy(true);
				try {
					await System.Threading.Tasks.Task.Run(() => {
						dictationSetupWindowData.ActionSaveComputer(dictationComputerSettings);
						if(isHoldChanged) {
							dictationSetupWindowData.ActionSetIsHoldToTalk(isHoldToTalk);
						}
						if(isShowFirstChanged) {
							dictationSetupWindowData.ActionSetShowFirst(dictationViewFirst);
						}
					});
				}
				finally {
					SetBusy(false);
				}
				_dictationComputerSettings=dictationComputerSettings;
				_isHoldToTalk=isHoldToTalk;
				_dictationViewFirst=dictationViewFirst;
				_indexMicrophoneLoaded=comboMicrophone.SelectedIndex;
				labelComputerNote.Text="Saved.";
				dictationSetupWindowData.ActionSetupChanged();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("This computer's settings could not be saved",ex);
			}
		}

		private async void butRefreshMicrophones_Click(object? sender,EventArgs e) {
			try {
				if(_isBusy || _cancellationTokenSourceTest!=null) {
					return;
				}
				//The choice not saved yet stays when it is still there.
				DictationComputerSettings dictationComputerSettings=GetThisComputer();
				bool isChanged=comboMicrophone.SelectedIndex!=_indexMicrophoneLoaded;
				DictationSetupWindowData dictationSetupWindowData=_dictationSetupWindowData;
				List<DictationMicrophone> listConnected=await System.Threading.Tasks.Task.Run(() => dictationSetupWindowData.FuncGetMicrophones());
				if(_isClosed) {
					return;
				}
				ShowMicrophones(listConnected);
				if(isChanged) {
					DictationSetupTexts.GetMicrophoneItems(listConnected,dictationComputerSettings,out int index);
					if(index<comboMicrophone.Items.Count) {
						comboMicrophone.SelectedIndex=index;
					}
				}
				ShowComputerNote();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("The microphones could not be listed",ex);
			}
		}

		private void ShowTest(string text,EnumUiColor enumUiColor) {
			labelTest.ColorText=UiTheme.GetColorWpf(enumUiColor);
			labelTest.Text=text;
		}

		///<summary>The level, 0 to 1, as a bar. The ear hears sound by its order of magnitude: 60 decibels fill the bar.</summary>
		public void ShowLevel(float level) {
			double part=level<=0 ? 0 : Math.Max(0,Math.Min(1,1+20*Math.Log10(level)/60));
			borderLevelBar.Width=part*Math.Max(0,borderLevel.Width-borderLevel.BorderThickness.Left-borderLevel.BorderThickness.Right);
		}

		private void ShowTestLevel(float level,TimeSpan elapsed) {
			if(_cancellationTokenSourceTest!=null && !_isClosed) {//else a level that came after the end
				ShowTesting(level,elapsed);
			}
		}

		///<summary>A test under way.</summary>
		public void ShowTesting(float level,TimeSpan elapsed) {
			SetTesting(true);
			ShowLevel(level);
			int seconds=Math.Max(1,(int)Math.Ceiling((DictationMicrophoneTest.Length-elapsed).TotalSeconds));
			ShowTest("Speak now. "+seconds+(seconds==1 ? " second" : " seconds")+" left.",EnumUiColor.Text);
		}

		///<summary>What a test found.</summary>
		public void ShowTestResult(DictationMicrophoneTestResult dictationMicrophoneTestResult,int sampleRate) {
			ShowLevel(0);
			if(dictationMicrophoneTestResult.IsCancelled) {
				ShowTest("The test was stopped. The recording is deleted.",EnumUiColor.TextSecondary);
				return;
			}
			if(dictationMicrophoneTestResult.Problem!="") {
				ShowTest(dictationMicrophoneTestResult.Problem,EnumUiColor.Danger);
				return;
			}
			string text=DictationSetupTexts.GetTestText(sampleRate,dictationMicrophoneTestResult.PeakLevel,out bool isWarning);
			ShowTest(text,isWarning ? EnumUiColor.Warning : EnumUiColor.Success);
		}

		private async void butTest_Click(object? sender,EventArgs e) {
			try {
				if(_cancellationTokenSourceTest!=null) {
					_cancellationTokenSourceTest.Cancel();
					return;
				}
				Func<IDictationRecorder>? funcMakeRecorder=_dictationSetupWindowData.FuncMakeRecorder;
				if(_isBusy || funcMakeRecorder==null || !(comboMicrophone.SelectedItem is DictationMicrophoneItem dictationMicrophoneItem)) {
					return;
				}
				if(_listConnected.Count==0 || dictationMicrophoneItem.IsNotConnected) {
					ShowTest(_listConnected.Count==0 ? "No microphone is connected to this computer." : "This microphone is not connected. Connect it, then press "
						+"Refresh List, or choose another.",EnumUiColor.Warning);
					return;
				}
				string problem=_dictationSetupWindowData.FuncTestProblem();
				if(problem!="") {
					ShowTest(problem,EnumUiColor.Warning);
					return;
				}
				StopPlayback();
				DictationMicrophone? dictationMicrophone=dictationMicrophoneItem.Microphone??_listConnected.FirstOrDefault(x => x.IsDefault);
				string deviceId=dictationMicrophoneItem.Microphone?.DeviceId??"";
				CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
				_cancellationTokenSourceTest=cancellationTokenSource;
				SetTesting(true);
				ShowTest("Starting the microphone",EnumUiColor.TextSecondary);
				DictationMicrophoneTestResult dictationMicrophoneTestResult;
				try {
					dictationMicrophoneTestResult=await System.Threading.Tasks.Task.Run(() => DictationMicrophoneTest.Run(funcMakeRecorder(),deviceId,
						Path.GetTempPath(),DictationMicrophoneTest.Length,(level,elapsed) => Dispatcher.BeginInvoke(new Action(() => ShowTestLevel(level,elapsed))),
						cancellationTokenSource.Token));
				}
				finally {
					_cancellationTokenSourceTest=null;
					cancellationTokenSource.Dispose();
				}
				if(_isClosed) {
					return;
				}
				SetTesting(false);
				ShowTestResult(dictationMicrophoneTestResult,dictationMicrophone?.SampleRate??0);
				if(dictationMicrophoneTestResult.Bytes.Length==0) {
					return;
				}
				Func<byte[],IDisposable> funcPlay=_dictationSetupWindowData.FuncPlay;
				IDisposable playback=await System.Threading.Tasks.Task.Run(() => funcPlay(dictationMicrophoneTestResult.Bytes));
				_playback=playback;
				if(_isClosed) {
					StopPlayback();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				if(!_isClosed) {
					SetTesting(false);
					ShowLevel(0);
				}
				ShowFailure("The microphone could not be tested",ex);
			}
		}

		private void SetTesting(bool isTesting) {
			butTest.Text=isTesting ? "S_top" : "_Test";
			comboMicrophone.IsEnabled=!isTesting;
			butRefreshMicrophones.IsEnabled=!isTesting;
		}

		private void StopPlayback() {
			_playback?.Dispose();
			_playback=null;
		}

		private void ShowShortcutNote(string problem) {
			labelShortcutNote.ColorText=UiTheme.GetColorWpf(problem=="" ? EnumUiColor.TextSecondary : EnumUiColor.Danger);
			labelShortcutNote.Text=problem!="" ? problem : "Click the box and press the key that does the same as Dictate, or the foot pedal that sends it.";
		}

		///<summary>The box takes the key itself, not its letter.</summary>
		private void textShortcut_PreviewKeyDown(object sender,KeyEventArgs e) {
			Key key=e.Key==Key.System ? e.SystemKey : e.Key;
			if(key==Key.Tab || key==Key.Escape || key==Key.LeftCtrl || key==Key.RightCtrl || key==Key.LeftShift || key==Key.RightShift || key==Key.LeftAlt
				|| key==Key.RightAlt || key==Key.LWin || key==Key.RWin)
			{
				return;
			}
			e.Handled=true;
			System.Windows.Forms.Keys keys=(System.Windows.Forms.Keys)KeyInterop.VirtualKeyFromKey(key);
			ModifierKeys modifierKeys=Keyboard.Modifiers;
			if((modifierKeys & ModifierKeys.Control)!=0) {
				keys|=System.Windows.Forms.Keys.Control;
			}
			if((modifierKeys & ModifierKeys.Shift)!=0) {
				keys|=System.Windows.Forms.Keys.Shift;
			}
			if((modifierKeys & ModifierKeys.Alt)!=0) {
				keys|=System.Windows.Forms.Keys.Alt;
			}
			TakeShortcut(keys);
		}

		///<summary>The key pressed in the box: kept when it can be the shortcut, else why not.</summary>
		public void TakeShortcut(System.Windows.Forms.Keys keys) {
			string problem=DictationShortcut.GetProblem(keys);
			ShowShortcutNote(problem);
			if(problem=="") {
				textShortcut.Text=DictationShortcut.Format(keys);
				ShowComputerNote();
			}
		}

		private void butClearShortcut_Click(object? sender,EventArgs e) {
			textShortcut.Text="";
			ShowShortcutNote("");
			ShowComputerNote();
		}

		private void checkTones_Click(object? sender,EventArgs e) {
			ShowComputerNote();
		}

		private void radioHold_Click(object? sender,EventArgs e) {
			ShowComputerNote();
		}
		#endregion This Computer

		#region Providers' Devices
		private async System.Threading.Tasks.Task ReadDevicesAsync() {
			DictationSetupClient? dictationSetupClient=_dictationSetupWindowData.Client;
			if(dictationSetupClient==null) {
				return;
			}
			DictationDevicesRead dictationDevicesRead=await System.Threading.Tasks.Task.Run(() => dictationSetupClient.ReadDevices());
			if(!_isClosed) {
				ShowDevices(dictationDevicesRead);
			}
		}

		///<summary>The practice's devices, or why they are not shown, in the list's place.</summary>
		public void ShowDevices(DictationDevicesRead dictationDevicesRead) {
			_dictationDevicesRead=dictationDevicesRead;
			bool isShown=dictationDevicesRead.Message=="";
			gridDevices.Visible=isShown;
			labelDevicesMessage.Visible=!isShown;
			labelDevicesMessage.Text=dictationDevicesRead.Message;
			foreach(Button button in new[] { butAddMicrophone,butAddButtons,butEditDevice,butRemoveDevice }) {
				button.Visible=isShown;
			}
			labelDevicesNote.Text=!isShown ? "" : DictationSetupTexts.GetDevicesNote(dictationDevicesRead.Devices,_canChangePractice);
			SetEnabled();
			FillDevices();
		}

		private void FillDevices() {
			string deviceKeySelected=GetSelected<SpeechDevice>(gridDevices)?.DeviceKey??"";
			gridDevices.BeginUpdate();
			gridDevices.ListGridRows.Clear();
			foreach(SpeechDevice speechDevice in DictationSetupTexts.GetOrdered(_dictationDevicesRead.Devices,_dictationSetupWindowData.ListProviders)) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(DictationSetupTexts.GetProviderText(_dictationSetupWindowData.ListProviders,speechDevice.ProvNum));
				gridRow.Cells.Add(DictationSetupTexts.GetDeviceText(speechDevice));
				gridRow.Cells.Add(DictationSetupTexts.GetKindText(speechDevice.Kind));
				gridRow.Cells.Add(DictationSetupTexts.GetButtonsText(speechDevice));
				gridRow.Cells.Add(DictationSetupTexts.GetConnectedText(speechDevice,_listConnected));
				gridRow.Tag=speechDevice;
				gridDevices.ListGridRows.Add(gridRow);
			}
			gridDevices.EndUpdate();
			int index=gridDevices.ListGridRows.FindIndex(x => ((SpeechDevice)x.Tag).DeviceKey==deviceKeySelected);
			if(index!=-1) {
				gridDevices.SetSelected(index);
			}
		}

		private static T? GetSelected<T>(Grid grid) where T:class {
			int index=grid.GetSelectedIndex();
			return index==-1 ? null : grid.ListGridRows[index].Tag as T;
		}

		private bool CanChangeDevices() {
			if(!_canChangePractice) {
				MsgBox.Show(this,DictationSetupTexts.GetReadOnlyNote());
				return false;
			}
			return !_isBusy && _dictationDevicesRead.Message=="";
		}

		///<summary>Sends the whole list with the device added or changed.</summary>
		private System.Threading.Tasks.Task<DictationSaveAnswer> SaveDeviceAsync(SpeechDevice speechDevice) {
			return SaveDevicesAsync(DictationSetupTexts.GetListWith(_dictationDevicesRead.Devices,speechDevice));
		}

		private async System.Threading.Tasks.Task<DictationSaveAnswer> SaveDevicesAsync(List<SpeechDevice> listDevices) {
			DictationSetupClient? dictationSetupClient=_dictationSetupWindowData.Client;
			if(dictationSetupClient==null) {
				return new DictationSaveAnswer("There is no OpenPMS API.");
			}
			string problem=DictationDevices.GetListProblem(listDevices);
			if(problem!="") {
				return new DictationSaveAnswer(problem);
			}
			string eTag=_dictationDevicesRead.ETag;
			SetBusy(true);
			try {
				ShowDevices(await System.Threading.Tasks.Task.Run(() => dictationSetupClient.SaveDevices(listDevices,eTag)));
			}
			catch(ApiPreconditionFailedException ex) {
				await ReadDevicesAsync();
				return new DictationSaveAnswer(ex.Message,isStale:true);
			}
			catch(ApiException ex) {
				return new DictationSaveAnswer(DictationSetupTexts.GetDevicesSaveProblem(ex,listDevices));
			}
			finally {
				SetBusy(false);
			}
			_dictationSetupWindowData.ActionSetupChanged();
			return new DictationSaveAnswer();
		}

		private void EditDevice(DictationDeviceEditData dictationDeviceEditData) {
			dictationDeviceEditData.ListDevices=_dictationDevicesRead.Devices;
			dictationDeviceEditData.ListProviders=_dictationSetupWindowData.ListProviders;
			dictationDeviceEditData.FuncSave=SaveDeviceAsync;
			if(_dictationSetupWindowData.ButtonSource!=null) {
				dictationDeviceEditData.FuncPress=x => AskPress(x.DeviceKey,DictationSetupTexts.CleanName(x.Name));
			}
			FrmDictationDeviceEdit frmDictationDeviceEdit=new FrmDictationDeviceEdit(dictationDeviceEditData);
			frmDictationDeviceEdit.ShowDialog();
		}

		///<summary>"Press the button". While it is open the program's button source hears every device; then the practice's again.</summary>
		private DictationButtonPress? AskPress(string deviceKeyWanted,string nameWanted) {
			IDictationButtonSource? dictationButtonSource=_dictationSetupWindowData.ButtonSource;
			if(dictationButtonSource==null) {
				return null;
			}
			FrmDictationPressButton frmDictationPressButton=new FrmDictationPressButton(dictationButtonSource,
				DictationDevices.GetKeysListened(_dictationDevicesRead.Devices),deviceKeyWanted,nameWanted);
			frmDictationPressButton.ShowDialog();
			return frmDictationPressButton.Press;
		}

		private async void butAddMicrophone_Click(object? sender,EventArgs e) {
			try {
				if(!CanChangeDevices()) {
					return;
				}
				DictationSetupWindowData dictationSetupWindowData=_dictationSetupWindowData;
				List<DictationMicrophone> listConnected=await System.Threading.Tasks.Task.Run(() => dictationSetupWindowData.FuncGetMicrophones());
				if(_isClosed) {
					return;
				}
				if(listConnected.Count==0) {
					MsgBox.Show(this,"No microphone is connected to this computer. Connect the provider's microphone or its receiver first.");
					return;
				}
				EditDevice(new DictationDeviceEditData { ListConnected=listConnected });
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("The microphone could not be added",ex);
			}
		}

		private void butAddButtons_Click(object? sender,EventArgs e) {
			if(!CanChangeDevices()) {
				return;
			}
			if(_dictationSetupWindowData.ButtonSource==null) {
				MsgBox.Show(this,"This computer cannot listen to buttons now. Close Open PMS, start it again, and try once more.");
				return;
			}
			DictationButtonPress? dictationButtonPress=AskPress("","");
			if(dictationButtonPress==null) {
				return;
			}
			string problem=DictationDevices.GetAddProblem(_dictationDevicesRead.Devices,dictationButtonPress.DeviceKey,dictationButtonPress.IsKeyUnique);
			if(problem!="") {
				MsgBox.Show(this,DictationSetupTexts.CleanName(dictationButtonPress.DeviceName)+": "+problem);
				return;
			}
			SpeechDevice speechDevice=new SpeechDevice { Kind=DictationDevices.KindButtons,DeviceKey=dictationButtonPress.DeviceKey,
				Name=DictationSetupTexts.CleanName(dictationButtonPress.DeviceName) };
			speechDevice.Buttons.Add(new SpeechDeviceButton { Button=dictationButtonPress.Button,Action=SpeechButtonActions.Note });
			EditDevice(new DictationDeviceEditData { Device=speechDevice,IsNew=true,PressFirst=dictationButtonPress });
		}

		private void butEditDevice_Click(object? sender,EventArgs e) {
			if(!CanChangeDevices()) {
				return;
			}
			SpeechDevice? speechDevice=GetSelected<SpeechDevice>(gridDevices);
			if(speechDevice==null) {
				MsgBox.Show(this,"Select a device first.");
				return;
			}
			EditDevice(new DictationDeviceEditData { Device=speechDevice });
		}

		private async void butRemoveDevice_Click(object? sender,EventArgs e) {
			try {
				if(!CanChangeDevices()) {
					return;
				}
				SpeechDevice? speechDevice=GetSelected<SpeechDevice>(gridDevices);
				if(speechDevice==null) {
					MsgBox.Show(this,"Select a device first.");
					return;
				}
				string provider=DictationSetupTexts.GetProviderText(_dictationSetupWindowData.ListProviders,speechDevice.ProvNum);
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Remove "+DictationSetupTexts.CleanName(speechDevice.Name)+" of "+provider+"? "
					+(speechDevice.Kind==DictationDevices.KindButtons ? "Its buttons then do nothing in Open PMS." : "It then no longer says who is speaking.")))
				{
					return;
				}
				DictationSaveAnswer dictationSaveAnswer=await SaveDevicesAsync(_dictationDevicesRead.Devices.Where(x => x.DeviceKey!=speechDevice.DeviceKey).ToList());
				if(dictationSaveAnswer.Problem!="") {
					MsgBox.Show(this,dictationSaveAnswer.Problem);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("The device could not be removed",ex);
			}
		}

		private async void butReloadDevices_Click(object? sender,EventArgs e) {
			try {
				await ReloadAsync(ReadDevicesAsync);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("The devices could not be read",ex);
			}
		}
		#endregion Providers' Devices

		#region Practice
		///<summary>Before the settings are sent: turning drafts on is confirmed once, with what then leaves the practice (SCRIBE-3); a new dictation folder is
		///tried from this computer. One it cannot use may still be right (this computer off the practice's network), so staff decide.</summary>
		private async System.Threading.Tasks.Task<bool> ConfirmSettingsAsync(System.Text.Json.Nodes.JsonObject jsonObjectChanges) {
			if(DictationSetupTexts.IsTurningDraftsOn(jsonObjectChanges) && !_dictationSetupWindowData.FuncConfirm(this,DictationDraftTexts.AskTurnOn)) {
				return false;
			}
			if(DictationSetupTexts.IsTurningVisitsOn(jsonObjectChanges) && !_dictationSetupWindowData.FuncConfirm(this,DictationSetupTexts.AskVisitsOn)) {
				return false;
			}
			if(!jsonObjectChanges.ContainsKey(SpeechSetup.KeyDictationFolder)) {
				return true;
			}
			labelSettingsNote.Text="Trying the dictation folder from this computer...";
			Func<DictationFolder,string> funcTestFolder=_dictationSetupWindowData.FuncTestFolder;
			(string problem,bool isRefused)=await System.Threading.Tasks.Task.Run(() => {
				string problemFound=DictationSetupTexts.GetFolderProblem(jsonObjectChanges,funcTestFolder,out bool isRefusedFound);
				return (problemFound,isRefusedFound);
			});
			_folderTested=jsonObjectChanges[SpeechSetup.KeyDictationFolder]?.ToString()??"";
			_folderProblem=problem;
			if(problem=="") {
				return true;
			}
			if(isRefused) {
				MsgBox.Show(this,problem);
				return false;
			}
			return MsgBox.Show(this,MsgBoxButtons.YesNo,problem+"\r\n\r\nSave it all the same? No one can dictate from a computer that cannot use the folder.");
		}

		///<summary>Whether dictation is on, and what this computer found when it tried the folder.</summary>
		private string GetPracticeNote(ApiSettingsEditor apiSettingsEditor) {
			ShowDraftsOn();
			string noteVisits=DictationSetupTexts.GetVisitsNote(apiSettingsEditor);
			//Under the list, in its own lines: the list gives up their height only while visits are recorded.
			labelVisitsNote.Text=noteVisits;
			labelVisitsNote.Visible=noteVisits!="";
			gridSettings.Margin=new System.Windows.Thickness(8,8,164,noteVisits=="" ? 30 : 30+labelVisitsNote.Height);
			string note=DictationSetupTexts.GetPracticeNote(apiSettingsEditor);
			ApiSettingRow? apiSettingRow=apiSettingsEditor.FindRow(SpeechSetup.KeyDictationFolder);
			if(_folderTested=="" || apiSettingRow==null || apiSettingsEditor.GetEditText(apiSettingRow)!=_folderTested) {
				return note;
			}
			return note+" "+(_folderProblem=="" ? "This computer can use the dictation folder." : _folderProblem);
		}

		private async System.Threading.Tasks.Task ReadAssistantsAsync() {
			DictationSetupClient? dictationSetupClient=_dictationSetupWindowData.Client;
			if(dictationSetupClient==null) {
				return;
			}
			DictationAssistantsRead dictationAssistantsRead=await System.Threading.Tasks.Task.Run(() => dictationSetupClient.ReadAssistants());
			if(!_isClosed) {
				ShowAssistants(dictationAssistantsRead);
			}
		}

		public void ShowAssistants(DictationAssistantsRead dictationAssistantsRead) {
			long userNumSelected=GetSelected<SpeechReviewAssistant>(gridAssistants)?.UserNum??0;
			_dictationAssistantsRead=dictationAssistantsRead;
			ShowPracticeButtons();
			FillAssistants();
			int index=gridAssistants.ListGridRows.FindIndex(x => ((SpeechReviewAssistant)x.Tag).UserNum==userNumSelected);
			if(index!=-1) {
				gridAssistants.SetSelected(index);
			}
		}

		private void FillAssistants() {
			gridAssistants.BeginUpdate();
			gridAssistants.ListGridRows.Clear();
			foreach(SpeechReviewAssistant speechReviewAssistant in _dictationAssistantsRead.Assistants
				.OrderBy(x => DictationSetupTexts.GetUserText(_dictationSetupWindowData.ListUsers,x.UserNum),StringComparer.CurrentCultureIgnoreCase))
			{
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(DictationSetupTexts.GetUserText(_dictationSetupWindowData.ListUsers,speechReviewAssistant.UserNum));
				gridRow.Cells.Add(DictationSetupTexts.GetProvidersText(_dictationSetupWindowData.ListProviders,speechReviewAssistant.ProvNums));
				gridRow.Tag=speechReviewAssistant;
				gridAssistants.ListGridRows.Add(gridRow);
			}
			gridAssistants.EndUpdate();
		}

		private void ShowPracticeButtons() {
			bool isShown=_dictationAssistantsRead.Message=="";
			gridAssistants.Visible=isShown;
			labelAssistantsMessage.Visible=!isShown;
			labelAssistantsMessage.Text=_dictationAssistantsRead.Message;
			foreach(Button button in new[] { butAddAssistant,butEditAssistant,butRemoveAssistant }) {
				button.Visible=isShown;
			}
			labelAssistantsNote.Text=!isShown ? "" : _canChangePractice ? "Everyone reviews their own dictations. Changes to this list are saved at once."
				: DictationSetupTexts.GetReadOnlyNote();
			SetEnabled();
		}

		private bool CanChangeAssistants() {
			if(!_canChangePractice) {
				MsgBox.Show(this,DictationSetupTexts.GetReadOnlyNote());
				return false;
			}
			return !_isBusy && _dictationAssistantsRead.Message=="";
		}

		private async System.Threading.Tasks.Task<DictationSaveAnswer> SaveAssistantsAsync(List<SpeechReviewAssistant> listAssistants) {
			DictationSetupClient? dictationSetupClient=_dictationSetupWindowData.Client;
			if(dictationSetupClient==null) {
				return new DictationSaveAnswer("There is no OpenPMS API.");
			}
			string eTag=_dictationAssistantsRead.ETag;
			SetBusy(true);
			try {
				ShowAssistants(await System.Threading.Tasks.Task.Run(() => dictationSetupClient.SaveAssistants(listAssistants,eTag)));
				return new DictationSaveAnswer();
			}
			catch(ApiPreconditionFailedException ex) {
				await ReadAssistantsAsync();
				return new DictationSaveAnswer(ex.Message,isStale:true);
			}
			catch(ApiException ex) {
				return new DictationSaveAnswer(DictationSetupTexts.GetAssistantsSaveProblem(ex,listAssistants,_dictationSetupWindowData.ListUsers));
			}
			finally {
				SetBusy(false);
			}
		}

		private void EditAssistant(SpeechReviewAssistant? speechReviewAssistant) {
			FrmDictationAssistantEdit frmDictationAssistantEdit=new FrmDictationAssistantEdit(speechReviewAssistant,
				_dictationAssistantsRead.Assistants.Select(x => x.UserNum).ToList(),_dictationSetupWindowData.ListUsers,_dictationSetupWindowData.ListProviders,
				x => {
					List<SpeechReviewAssistant> listAssistants=_dictationAssistantsRead.Assistants.Where(y => y.UserNum!=x.UserNum).ToList();
					listAssistants.Add(x);
					return SaveAssistantsAsync(listAssistants);
				});
			frmDictationAssistantEdit.ShowDialog();
		}

		private void butAddAssistant_Click(object? sender,EventArgs e) {
			if(CanChangeAssistants()) {
				EditAssistant(null);
			}
		}

		private void butEditAssistant_Click(object? sender,EventArgs e) {
			if(!CanChangeAssistants()) {
				return;
			}
			SpeechReviewAssistant? speechReviewAssistant=GetSelected<SpeechReviewAssistant>(gridAssistants);
			if(speechReviewAssistant==null) {
				MsgBox.Show(this,"Select a user first.");
				return;
			}
			EditAssistant(speechReviewAssistant);
		}

		private async void butRemoveAssistant_Click(object? sender,EventArgs e) {
			try {
				if(!CanChangeAssistants()) {
					return;
				}
				SpeechReviewAssistant? speechReviewAssistant=GetSelected<SpeechReviewAssistant>(gridAssistants);
				if(speechReviewAssistant==null) {
					MsgBox.Show(this,"Select a user first.");
					return;
				}
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Remove "+DictationSetupTexts.GetUserText(_dictationSetupWindowData.ListUsers,speechReviewAssistant.UserNum)
					+" from this list? They then review only their own dictations."))
				{
					return;
				}
				DictationSaveAnswer dictationSaveAnswer=await SaveAssistantsAsync(_dictationAssistantsRead.Assistants
					.Where(x => x.UserNum!=speechReviewAssistant.UserNum).ToList());
				if(dictationSaveAnswer.Problem!="") {
					MsgBox.Show(this,dictationSaveAnswer.Problem);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("The user could not be removed",ex);
			}
		}

		private async void butReloadAssistants_Click(object? sender,EventArgs e) {
			try {
				await ReloadAsync(ReadAssistantsAsync);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("Who may review could not be read",ex);
			}
		}
		#endregion Practice

		#region Transcription Computer
		private async System.Threading.Tasks.Task ReadComputerAsync(bool isBackground) {
			DictationSetupClient? dictationSetupClient=_dictationSetupWindowData.Client;
			if(dictationSetupClient==null || _isReadingComputer) {
				return;
			}
			_isReadingComputer=true;
			try {
				DictationComputerRead dictationComputerRead=await System.Threading.Tasks.Task.Run(() => dictationSetupClient.ReadComputer(isBackground));
				if(!_isClosed) {
					ShowComputer(dictationComputerRead);
				}
			}
			finally {
				_isReadingComputer=false;
			}
		}

		///<summary>How the transcription computer is, or why that is not known, in the lines' place.</summary>
		public void ShowComputer(DictationComputerRead dictationComputerRead) {
			bool isShown=dictationComputerRead.Message=="";
			labelComputerMessage.Visible=!isShown;
			labelComputerMessage.Text=dictationComputerRead.Message;
			foreach(Label label in new[] { labelState,labelStateValue,labelRunsOn,labelRunsOnValue,labelModel,labelModelValue,labelVersion,labelVersionValue,
				labelSince,labelSinceValue,labelHeard,labelHeardValue,labelWaiting,labelWaitingValue,labelOldest,labelOldestValue })
			{
				label.Visible=isShown;
			}
			labelComputerFoot.Text=!isShown ? "" : ("Read again every 15 seconds while this tab is open. "+dictationComputerRead.PracticeTime.GetNote()).Trim();
			DictationComputerLines dictationComputerLines=DictationSetupTexts.GetComputerLines(dictationComputerRead);
			labelStateValue.Text=dictationComputerLines.State;
			labelStateValue.ColorText=UiTheme.GetColorWpf(dictationComputerLines.IsStateWarning ? EnumUiColor.Danger
				: dictationComputerLines.State=="Ready" ? EnumUiColor.Success : EnumUiColor.Text);
			LayOutComputer();
			labelRunsOnValue.Text=dictationComputerLines.RunsOn;
			labelRunsOnValue.ColorText=UiTheme.GetColorWpf(dictationComputerLines.IsRunsOnWarning ? EnumUiColor.Danger : EnumUiColor.Text);
			labelModelValue.Text=dictationComputerLines.Model;
			labelVersionValue.Text=dictationComputerLines.Version;
			labelSinceValue.Text=dictationComputerLines.RunningSince;
			labelHeardValue.Text=dictationComputerLines.LastHeard;
			labelWaitingValue.Text=dictationComputerLines.Waiting;
			labelOldestValue.Text=dictationComputerLines.Oldest;
		}

		///<summary>The lines follow the state's text, which has one line or several.</summary>
		private void LayOutComputer() {
			//600: the width the label has in the window as it opens; a wider window only leaves room.
			System.Windows.Thickness thickness=labelStateValue.Margin;
			labelStateValue.Height=double.NaN;
			labelStateValue.Measure(new System.Windows.Size(600+thickness.Left+thickness.Right,double.PositiveInfinity));
			double height=Math.Max(18,Math.Ceiling(labelStateValue.DesiredSize.Height-thickness.Top-thickness.Bottom));
			labelStateValue.Height=height;
			double top=labelStateValue.Margin.Top+height+8;
			foreach((Label label,Label labelValue) in new[] { (labelRunsOn,labelRunsOnValue),(labelModel,labelModelValue),(labelVersion,labelVersionValue),
				(labelSince,labelSinceValue),(labelHeard,labelHeardValue),(labelWaiting,labelWaitingValue),(labelOldest,labelOldestValue) })
			{
				if(label==labelWaiting) {
					top+=8;//what waits, apart from the computer itself
				}
				label.Margin=new System.Windows.Thickness(label.Margin.Left,top,0,0);
				labelValue.Margin=new System.Windows.Thickness(labelValue.Margin.Left,top,labelValue.Margin.Right,0);
				top+=26;
			}
		}

		private async void dispatcherTimerComputer_Tick(object? sender,EventArgs e) {
			try {
				if(tabControl.SelectedIndex==_indexTabComputer) {
					await ReadComputerAsync(isBackground:true);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Dictation Setup: the transcription computer could not be read: "+ex.GetType().Name);//the next tick asks again
			}
		}

		private async void butRefreshComputer_Click(object? sender,EventArgs e) {
			try {
				_dictationSetupWindowData.Client?.Forget();
				await ReadComputerAsync(isBackground:false);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("The transcription computer could not be read",ex);
			}
		}
		#endregion Transcription Computer

		///<summary>Reload of a list, with what the API serves asked again.</summary>
		private async System.Threading.Tasks.Task ReloadAsync(Func<System.Threading.Tasks.Task> funcRead) {
			if(_isBusy) {
				return;
			}
			SetBusy(true);
			try {
				_dictationSetupWindowData.Client?.Forget();
				await funcRead();
			}
			finally {
				SetBusy(false);
			}
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			SetEnabled();
		}

		///<summary>What only a user with Security Admin changes is greyed without it; the note under each list says why.</summary>
		private void SetEnabled() {
			foreach(Button button in new[] { butAddMicrophone,butAddButtons,butEditDevice,butRemoveDevice,butAddAssistant,butEditAssistant,butRemoveAssistant }) {
				button.IsEnabled=!_isBusy && _canChangePractice;
			}
			foreach(Button button in new[] { butReloadDevices,butReloadAssistants,butClose }) {
				button.IsEnabled=!_isBusy;
			}
			butSaveComputer.IsEnabled=!_isBusy && _isComputerLoaded;
			SetWordsEnabled();
		}

		private void FrmDictationSetup_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,EventArgs.Empty);
				return;
			}
			//Each tab's buttons with their Alt keys. Edit, Save and Reload of the settings are ApiSettingsTab's own.
			(int index,Button button,Key key,EventHandler handler)[] arrayButtons=new (int,Button,Key,EventHandler)[] {
				(_indexTabThisComputer,butTest,_cancellationTokenSourceTest==null ? Key.T : Key.O,butTest_Click),
				(_indexTabThisComputer,butRefreshMicrophones,Key.R,butRefreshMicrophones_Click),
				(_indexTabThisComputer,butClearShortcut,Key.L,butClearShortcut_Click),
				(_indexTabThisComputer,butSaveComputer,Key.S,butSaveComputer_Click),
				(_indexTabDevices,butAddMicrophone,Key.M,butAddMicrophone_Click),
				(_indexTabDevices,butAddButtons,Key.B,butAddButtons_Click),
				(_indexTabDevices,butEditDevice,Key.E,butEditDevice_Click),
				(_indexTabDevices,butRemoveDevice,Key.V,butRemoveDevice_Click),
				(_indexTabDevices,butReloadDevices,Key.L,butReloadDevices_Click),
				(_indexTabPractice,butAddAssistant,Key.A,butAddAssistant_Click),
				(_indexTabPractice,butEditAssistant,Key.U,butEditAssistant_Click),
				(_indexTabPractice,butRemoveAssistant,Key.R,butRemoveAssistant_Click),
				(_indexTabPractice,butReloadAssistants,Key.I,butReloadAssistants_Click),
				(_indexTabWords,butEditWord,Key.E,butEditWord_Click),
				(_indexTabWords,butClearWord,Key.T,butClearWord_Click),
				(_indexTabWords,butSaveWords,Key.S,butSaveWords_Click),
				(_indexTabWords,butReloadWords,Key.L,butReloadWords_Click),
				(_indexTabWords,butPickFinding,Key.P,butPickFinding_Click),
				(_indexTabWords,butNoFinding,Key.N,butNoFinding_Click),
				(_indexTabComputer,butRefreshComputer,Key.R,butRefreshComputer_Click),
			};
			foreach((int index,Button button,Key key,EventHandler handler) in arrayButtons) {
				if(tabControl.SelectedIndex==index && button.IsAltKey(key,e)) {
					handler(this,EventArgs.Empty);
					e.Handled=true;
					return;
				}
			}
			if(tabControl.SelectedIndex==_indexTabPractice) {
				_apiSettingsTab.PressAltKey(e);
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
