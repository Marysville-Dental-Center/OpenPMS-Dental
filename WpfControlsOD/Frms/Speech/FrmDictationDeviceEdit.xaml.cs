// SCRIBE-1d (docs/specs/scribe-1-dictation.md, sections 7 and 8): one device a provider wears: a microphone (chosen among those connected when it is
// added), or a button device and what each of its buttons does, learned with "Press the button". Save sends the practice's whole list (Setup >
// Dictation does it) and keeps the window open with what was entered when it is refused; when another computer changed the list, it closes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What a save from an edit window of Setup > Chart > Dictation came to: Problem "" when it was saved; IsStale when the list changed elsewhere, so what
	///was entered has to be made again on the new one.</summary>
	public sealed class DictationSaveAnswer {
		public string Problem { get; }
		public bool IsStale { get; }

		public DictationSaveAnswer(string problem="",bool isStale=false) {
			Problem=problem;
			IsStale=isStale;
		}
	}

	///<summary>What the edit window of a device needs.</summary>
	public sealed class DictationDeviceEditData {
		///<summary>The device to edit, or a button device just learned; null to add a microphone.</summary>
		public SpeechDevice? Device { get; set; }
		public bool IsNew { get; set; }
		///<summary>The practice's list, for what cannot be added twice.</summary>
		public IReadOnlyList<SpeechDevice> ListDevices { get; set; }=Array.Empty<SpeechDevice>();
		///<summary>The microphones connected here (to add one).</summary>
		public IReadOnlyList<DictationMicrophone> ListConnected { get; set; }=Array.Empty<DictationMicrophone>();
		public IReadOnlyList<ApiSettingChoice> ListProviders { get; set; }=Array.Empty<ApiSettingChoice>();
		///<summary>The press the device was learned with, for its advice; null else.</summary>
		public DictationButtonPress? PressFirst { get; set; }
		///<summary>Waits for a button of the device; null when cancelled. Null: this computer hears no buttons.</summary>
		public Func<SpeechDevice,DictationButtonPress?>? FuncPress { get; set; }
		public Func<SpeechDevice,System.Threading.Tasks.Task<DictationSaveAnswer>> FuncSave { get; set; }=x =>
			System.Threading.Tasks.Task.FromResult(new DictationSaveAnswer());
	}

	public partial class FrmDictationDeviceEdit:FrmODBase {
		private readonly DictationDeviceEditData _dictationDeviceEditData;
		private readonly SpeechDevice _speechDevice;
		private readonly bool _isChoosing;
		private readonly bool _isMicrophone;
		private string _nameSet="";
		private bool _isBusy;

		public FrmDictationDeviceEdit(DictationDeviceEditData dictationDeviceEditData) {
			_dictationDeviceEditData=dictationDeviceEditData;
			_isChoosing=dictationDeviceEditData.Device==null;
			_speechDevice=dictationDeviceEditData.Device==null ? new SpeechDevice { Kind=DictationDevices.KindMicrophone }
				: DictationSetupTexts.Copy(dictationDeviceEditData.Device);
			_isMicrophone=_speechDevice.Kind==DictationDevices.KindMicrophone;
			InitializeComponent();
			Load+=FrmDictationDeviceEdit_Load;
			PreviewKeyDown+=FrmDictationDeviceEdit_PreviewKeyDown;
			FormClosing+=(sender,e) => e.Cancel=_isBusy;
			comboMicrophone.SelectionChangeCommitted+=(sender,e) => TakeMicrophone();
			gridButtons.SelectionCommitted+=(sender,e) => ShowSelectedButton();
			comboAction.SelectionChangeCommitted+=(sender,e) => TakeAction();
		}

		private void FrmDictationDeviceEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text=(_dictationDeviceEditData.IsNew || _isChoosing ? "Add " : "Edit ")+(_isMicrophone ? "Microphone" : "Buttons");
			labelAdvice.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			textName.Text=_speechDevice.Name;
			foreach(ApiSettingChoice apiSettingChoice in DictationSetupTexts.GetOffered(_dictationDeviceEditData.ListProviders,new[] { _speechDevice.ProvNum })) {
				int index=comboProvider.Items.Add(apiSettingChoice.ToString(),apiSettingChoice);
				if(apiSettingChoice.Num==_speechDevice.ProvNum) {
					comboProvider.SelectedIndex=index;
				}
			}
			labelAdvice.Text=_isChoosing ? "" : DictationSetupTexts.GetModelAdvice(_speechDevice.DeviceKey);
			LayOut();
			if(_isChoosing) {
				foreach(DictationMicrophone dictationMicrophone in _dictationDeviceEditData.ListConnected) {
					comboMicrophone.Items.Add(DictationSetupTexts.CleanName(dictationMicrophone.Name),dictationMicrophone);
				}
				//The first that can be added; when none can, the first with the reason.
				int indexFirst=_dictationDeviceEditData.ListConnected.ToList().FindIndex(x => GetAddProblem(x)=="");
				comboMicrophone.SelectedIndex=Math.Max(0,indexFirst);
				TakeMicrophone();
				return;
			}
			if(_isMicrophone) {
				return;
			}
			gridButtons.BeginUpdate();
			gridButtons.Columns.Clear();
			gridButtons.Columns.Add(new GridColumn("Button",130));
			gridButtons.Columns.Add(new GridColumn("What it does",200) { IsWidthDynamic=true });
			gridButtons.EndUpdate();
			foreach(string action in SpeechButtonActions.All) {
				comboAction.Items.Add(DictationSetupTexts.GetActionText(action),action);
			}
			butPress.IsEnabled=_dictationDeviceEditData.FuncPress!=null;
			FillButtons(_speechDevice.Buttons.Count>0 ? 0 : -1);
			if(_dictationDeviceEditData.PressFirst!=null) {
				ShowPressAdvice(_dictationDeviceEditData.PressFirst);
			}
		}

		///<summary>Only the rows this device has, one under the other.</summary>
		private void LayOut() {
			labelMicrophone.Visible=_isChoosing;
			comboMicrophone.Visible=_isChoosing;
			foreach(FrameworkElement frameworkElement in new FrameworkElement[] { gridButtons,butPress,butRemove,labelAction,comboAction,labelButtonAdvice }) {
				frameworkElement.Visibility=_isMicrophone ? Visibility.Collapsed : Visibility.Visible;
			}
			double shift=_isChoosing ? 0 : 27;//the microphone's row
			if(shift>0) {
				foreach(FrameworkElement frameworkElement in new FrameworkElement[] { labelName,textName,labelProvider,comboProvider,labelAdvice,gridButtons,butPress,
					butRemove,labelAction,comboAction,labelButtonAdvice })
				{
					frameworkElement.Margin=new Thickness(frameworkElement.Margin.Left,frameworkElement.Margin.Top-shift,0,0);
				}
			}
			double heightButtons=_isMicrophone ? labelButtonAdvice.Margin.Top+labelButtonAdvice.Height-labelAdvice.Margin.Top-labelAdvice.Height : 0;
			double heightAdvice=0;
			if(!_isChoosing) {//what is said of the device is known already: only the room it needs
				heightAdvice=labelAdvice.Height+4;
				if(labelAdvice.Text!="") {
					labelAdvice.Height=36;
					heightAdvice-=36+4;
				}
				labelAdvice.Visible=labelAdvice.Text!="";
				foreach(FrameworkElement frameworkElement in new FrameworkElement[] { gridButtons,butPress,butRemove,labelAction,comboAction,labelButtonAdvice }) {
					frameworkElement.Margin=new Thickness(frameworkElement.Margin.Left,frameworkElement.Margin.Top-heightAdvice,0,0);
				}
			}
			Height-=shift+heightButtons+heightAdvice;
		}

		private string GetAddProblem(DictationMicrophone dictationMicrophone) {
			return DictationDevices.GetAddProblem(_dictationDeviceEditData.ListDevices,dictationMicrophone.DeviceKey,dictationMicrophone.IsKeyUnique);
		}

		///<summary>The microphone chosen: its name, unless staff typed one, and what is said of it.</summary>
		private void TakeMicrophone() {
			if(!(comboMicrophone.SelectedItem is DictationMicrophone dictationMicrophone)) {
				return;
			}
			_speechDevice.DeviceKey=dictationMicrophone.DeviceKey;
			if(textName.Text.Trim()=="" || textName.Text==_nameSet) {
				_nameSet=DictationSetupTexts.CleanName(dictationMicrophone.Name);
				textName.Text=_nameSet;
			}
			string problem=GetAddProblem(dictationMicrophone);
			string rateAdvice=DictationSetupTexts.GetRateAdvice(dictationMicrophone.SampleRate);
			labelAdvice.ColorText=UiTheme.GetColorWpf(problem!="" ? EnumUiColor.Danger : rateAdvice!="" ? EnumUiColor.Warning : EnumUiColor.TextSecondary);
			labelAdvice.Text=problem!="" ? problem : (rateAdvice+" "+DictationSetupTexts.GetModelAdvice(dictationMicrophone.DeviceKey)).Trim();
		}

		#region Buttons
		private void FillButtons(int indexSelected) {
			gridButtons.BeginUpdate();
			gridButtons.ListGridRows.Clear();
			foreach(SpeechDeviceButton speechDeviceButton in _speechDevice.Buttons) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(DictationSetupTexts.GetButtonText(speechDeviceButton.Button));
				gridRow.Cells.Add(speechDeviceButton.Action=="" ? "Choose what it does" : DictationSetupTexts.GetActionText(speechDeviceButton.Action));
				if(speechDeviceButton.Action=="") {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
				}
				gridRow.Tag=speechDeviceButton;
				gridButtons.ListGridRows.Add(gridRow);
			}
			gridButtons.EndUpdate();
			if(indexSelected>=0 && indexSelected<_speechDevice.Buttons.Count) {
				gridButtons.SetSelected(indexSelected);
			}
			ShowSelectedButton();
		}

		private SpeechDeviceButton? GetSelectedButton() {
			int index=gridButtons.GetSelectedIndex();
			return index==-1 ? null : gridButtons.ListGridRows[index].Tag as SpeechDeviceButton;
		}

		private void ShowSelectedButton() {
			SpeechDeviceButton? speechDeviceButton=GetSelectedButton();
			comboAction.IsEnabled=speechDeviceButton!=null;
			butRemove.IsEnabled=speechDeviceButton!=null;
			labelAction.Text=speechDeviceButton==null ? "It does" : DictationSetupTexts.GetButtonText(speechDeviceButton.Button);
			comboAction.SelectedIndex=speechDeviceButton==null ? -1 : SpeechButtonActions.All.ToList().IndexOf(speechDeviceButton.Action);
		}

		private void TakeAction() {
			SpeechDeviceButton? speechDeviceButton=GetSelectedButton();
			if(speechDeviceButton==null || !(comboAction.SelectedItem is string action)) {
				return;
			}
			speechDeviceButton.Action=action;
			FillButtons(gridButtons.GetSelectedIndex());
		}

		private void ShowPressAdvice(DictationButtonPress dictationButtonPress) {
			string advice=DictationDevices.GetButtonAdvice(dictationButtonPress);
			labelButtonAdvice.ColorText=UiTheme.GetColorWpf(EnumUiColor.Warning);
			labelButtonAdvice.Text=advice=="" ? "" : DictationSetupTexts.GetButtonText(dictationButtonPress.Button)+": "+advice;
		}

		private void butPress_Click(object? sender,EventArgs e) {
			if(_isBusy || _dictationDeviceEditData.FuncPress==null) {
				return;
			}
			DictationButtonPress? dictationButtonPress=_dictationDeviceEditData.FuncPress(_speechDevice);
			if(dictationButtonPress!=null) {
				TakePress(dictationButtonPress);
			}
		}

		///<summary>The button pressed, selected in the list; a new one is added.</summary>
		public void TakePress(DictationButtonPress dictationButtonPress) {
			int index=_speechDevice.Buttons.FindIndex(x => string.Equals(x.Button,dictationButtonPress.Button,StringComparison.Ordinal));
			if(index==-1) {
				if(_speechDevice.Buttons.Count>=DictationDevices.MaxButtons) {
					MsgBox.Show(this,"A device has at most "+DictationDevices.MaxButtons+" buttons here.");
					return;
				}
				_speechDevice.Buttons.Add(new SpeechDeviceButton { Button=dictationButtonPress.Button,Action=DictationSetupTexts.GetActionNew(_speechDevice.Buttons) });
				index=_speechDevice.Buttons.Count-1;
			}
			FillButtons(index);
			ShowPressAdvice(dictationButtonPress);
		}

		private void butRemove_Click(object? sender,EventArgs e) {
			SpeechDeviceButton? speechDeviceButton=GetSelectedButton();
			if(_isBusy || speechDeviceButton==null) {
				return;
			}
			_speechDevice.Buttons.Remove(speechDeviceButton);
			labelButtonAdvice.Text="";
			FillButtons(Math.Min(gridButtons.GetSelectedIndex(),_speechDevice.Buttons.Count-1));
		}
		#endregion Buttons

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			butSave.IsEnabled=!isBusy;
			butCancel.IsEnabled=!isBusy;
		}

		private async void butSave_Click(object? sender,EventArgs e) {
			try {
				if(_isBusy) {
					return;
				}
				if(_isChoosing) {
					string problem=comboMicrophone.SelectedItem is DictationMicrophone dictationMicrophone ? GetAddProblem(dictationMicrophone) : "Choose a microphone.";
					if(problem!="") {
						MsgBox.Show(this,problem);
						return;
					}
				}
				_speechDevice.Name=textName.Text.Trim();
				_speechDevice.ProvNum=comboProvider.SelectedItem is ApiSettingChoice apiSettingChoice ? apiSettingChoice.Num : 0;
				SetBusy(true);
				DictationSaveAnswer dictationSaveAnswer;
				try {
					dictationSaveAnswer=await _dictationDeviceEditData.FuncSave(DictationSetupTexts.Copy(_speechDevice));
				}
				finally {
					SetBusy(false);
				}
				if(dictationSaveAnswer.Problem=="") {
					IsDialogOK=true;
					return;
				}
				MsgBox.Show(this,dictationSaveAnswer.Problem);
				if(dictationSaveAnswer.IsStale) {
					IsDialogOK=false;
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Dictation Setup: the device could not be saved: "+ex.GetType().Name);
				MsgBox.Show(this,"The device could not be saved: "+ex.Message);
			}
		}

		private void FrmDictationDeviceEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,EventArgs.Empty);
			}
			else if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,EventArgs.Empty);
			}
			else if(butPress.IsAltKey(Key.P,e)) {
				butPress_Click(this,EventArgs.Empty);
			}
			else if(butRemove.IsAltKey(Key.R,e)) {
				butRemove_Click(this,EventArgs.Empty);
			}
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
