// SCRIBE-1d (docs/specs/scribe-1-dictation.md, sections 7 and 8): "Press the button": waits for one press of a button device and closes with it. The
// program's button source hears every device only while this window is open (DictationButtonLearner). Windows also gives the key to this window, so it
// takes no key but Esc, and stays a moment after the press so that the key does not act on the window behind.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	///<summary>Press the Button. Press is what was learned, null when it was cancelled.</summary>
	public partial class FrmDictationPressButton:FrmODBase {
		private readonly DictationButtonLearner _dictationButtonLearner;
		private readonly string _nameWanted;
		private readonly DispatcherTimer _dispatcherTimerClose=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(600) };
		private bool _isCancelled;

		public DictationButtonPress? Press {
			get {
				return _isCancelled ? null : _dictationButtonLearner.Press;
			}
		}

		///<summary>listKeysAfter: the devices the source listens to again when this closes. deviceKeyWanted and nameWanted: a button of this device
		///only; "" for any.</summary>
		public FrmDictationPressButton(IDictationButtonSource dictationButtonSource,IReadOnlyCollection<string> listKeysAfter,string deviceKeyWanted,
			string nameWanted)
		{
			_nameWanted=nameWanted;
			_dictationButtonLearner=new DictationButtonLearner(dictationButtonSource,listKeysAfter,deviceKeyWanted,nameWanted);
			InitializeComponent();
			Load+=FrmDictationPressButton_Load;
			Shown+=(sender,e) => _dictationButtonLearner.Start();
			FormClosed+=FrmDictationPressButton_FormClosed;
			PreviewKeyDown+=FrmDictationPressButton_PreviewKeyDown;
			_dictationButtonLearner.Learned+=ShowLearned;
			_dictationButtonLearner.Refused+=ShowRefused;
			_dispatcherTimerClose.Tick+=dispatcherTimerClose_Tick;
		}

		private void FrmDictationPressButton_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelPrompt.Text=_nameWanted=="" ? "Press a button on the device you want to add. The first one pressed is kept."
				: "Press the button on "+_nameWanted+".";
			labelHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
		}

		private void ShowLearned(DictationButtonPress dictationButtonPress) {
			labelHeard.ColorText=UiTheme.GetColorWpf(EnumUiColor.Success);
			labelHeard.Text=DictationSetupTexts.GetButtonText(dictationButtonPress.Button)+" on "+DictationSetupTexts.CleanName(dictationButtonPress.DeviceName);
			_dispatcherTimerClose.Start();
		}

		public void ShowRefused(string message) {
			labelHeard.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelHeard.Text=message;
		}

		private void dispatcherTimerClose_Tick(object? sender,EventArgs e) {
			_dispatcherTimerClose.Stop();
			IsDialogOK=true;
		}

		private void FrmDictationPressButton_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,EventArgs.Empty);
			}
			e.Handled=true;
		}

		private void FrmDictationPressButton_FormClosed(object? sender,EventArgs e) {
			_dispatcherTimerClose.Stop();
			_dictationButtonLearner.Dispose();
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			_isCancelled=true;
			IsDialogOK=false;
		}
	}
}
