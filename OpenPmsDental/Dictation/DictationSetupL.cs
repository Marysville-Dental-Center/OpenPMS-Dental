// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): opens Setup > Chart > Dictation with this computer's microphones, recorder and buttons. The program
// has one button source, because Windows sends the keys of a program to one window: the one that dictation listens with is given here and stays its
// owner's; without one, a source is made for the window and disposed with it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public static class DictationSetupL {
		///<summary>On the UI thread. dictationButtonSource: the program's one (DictationHost.ButtonSource); null makes one for the window.
		///actionSetupChanged: called after a save and when the window closes (DictationHost.ReadSetupAgain); null for none. Nothing opens without an
		///OpenPMS API address. funcMicrophoneProblem: why the microphone is not to be tested now (DictationHost.GetTestProblem).</summary>
		public static void ShowSetup(IDictationButtonSource? dictationButtonSource,Action? actionSetupChanged,Func<string>? funcMicrophoneProblem=null) {
			DictationSetupWindowData? dictationSetupWindowData=DictationSetupWindowData.ForThisComputer();
			if(dictationSetupWindowData==null) {
				return;
			}
			Microphones microphones=new Microphones();
			dictationSetupWindowData.FuncGetMicrophones=microphones.GetMicrophones;
			dictationSetupWindowData.FuncMakeRecorder=() => new MicrophoneRecorder();
			dictationSetupWindowData.FuncTestProblem=funcMicrophoneProblem??(() => "");
			dictationSetupWindowData.FuncPickProcedureCode=PickProcedureCode;
			if(actionSetupChanged!=null) {
				dictationSetupWindowData.ActionSetupChanged=actionSetupChanged;
			}
			using RawInputButtons? rawInputButtonsOwn=dictationButtonSource==null ? new RawInputButtons() : null;
			dictationSetupWindowData.ButtonSource=dictationButtonSource??rawInputButtonsOwn;
			FrmDictationSetup frmDictationSetup=new FrmDictationSetup(dictationSetupWindowData);
			frmDictationSetup.ShowDialog();
		}

		private static long PickProcedureCode() {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			return formProcCodes.ShowDialog()==System.Windows.Forms.DialogResult.OK ? formProcCodes.CodeNumSelected : 0;
		}
	}
}
