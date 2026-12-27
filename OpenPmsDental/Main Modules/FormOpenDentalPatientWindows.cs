// FB-2d (docs/specs/fb2d-windows-beside-the-program.md, section 4, rules 5 and 6): the main window's side of the windows beside the program.
// Before the patient changes, windows of another patient close, asking first about unsaved edits; before a log off or close, every window.
// The Ortho Chart (Open Dental 25.3) keeps its own list of open windows; its windows are added here before each question.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>The windows open beside the program (FB-2d). Given to the modules that open them.</summary>
		private readonly PatientWindows _patientWindows=new PatientWindows();

		///<summary>The windows open beside the program, for the modules that open them.</summary>
		internal PatientWindows PatientWindowsOpen => _patientWindows;

		///<summary>Startup: the modules get the registry, and every patient change (whatever changed it) closes the other patient's windows.</summary>
		private void PatientWindows_Start() {
			controlChart.PatientWindowsOpen=_patientWindows;
			controlTreat.PatientWindowsOpen=_patientWindows;
			controlAccount.PatientWindowsOpen=_patientWindows;//FB-2d-1 part C: Edit Claim
			controlFamily.PatientWindowsOpen=_patientWindows;//FB-2d-2: Edit Patient, Insurance Plan
			controlAppt.PatientWindowsOpen=_patientWindows;//FB-2d-3: Edit Appointment
			controlAppt.FuncAreSignalsFollowed=AreSignalsFollowed;
			ODEvent.Fired+=PatientWindows_ODEventFired;
		}

		///<summary>SPEED step 2: whether the timer applies the changes of other computers as they happen. Not when the practice set no interval, nor while they are held back
		///(the computer was idle, nobody is logged on) or the timer was stopped for good (a shutdown, a failed log-on through the Middle Tier).</summary>
		private bool AreSignalsFollowed() {
			return PrefC.GetInt(PrefName.ProcessSigsIntervalInSecs)>0 && !_onlyProcessHighPrioritySignals && timerSignals.Tag?.ToString()!="shutdown" && !RemotingClient.HasLoginFailed;
		}

		///<summary>Rule 5 before a patient change the main window makes itself (Select Patient, the family menu): Yes, No or Cancel. False when
		///the user chose Cancel or a save was refused: the main window stays on its patient.</summary>
		private bool PatientWindows_TryLeave(long patNumNew) {
			if(patNumNew==PatNumCur) {
				return true;
			}
			if(!controlChart.Observations_TryLeave(patNumNew,Lan.g(this,"Stay with This Patient"))) {//SCRIBE-2b: dictated lines not on the chart yet
				return false;
			}
			PatientWindows_AddOrthoCharts();
			return _patientWindows.TryLeavePatient(patNumNew,canCancel:true,(patientWindow,canCancel) => PatientWindows_Ask(patientWindow,canCancel,false));
		}

		///<summary>Rule 5 after a patient change made elsewhere (a module, a list, automation): the patient is already the new one, so the
		///question has no Cancel; a window whose save is refused stays open.</summary>
		private void PatientWindows_ODEventFired(ODEventArgs e) {
			if(e.EventType!=ODEventType.Patient || !(e.Tag is long patNum) || patNum==0) {
				return;
			}
			this.InvokeIfRequired(() => {
				PatientWindows_AskDictated(patNum);
				PatientWindows_AddOrthoCharts();
				_patientWindows.TryLeavePatient(patNum,canCancel:false,(patientWindow,canCancel) => PatientWindows_Ask(patientWindow,canCancel,false));
			});
		}

		///<summary>SCRIBE-2b: lines dictated for the patient who was just left. The change is made already, so staying is to go back to that patient, once the change is
		///through.</summary>
		private void PatientWindows_AskDictated(long patNumNew) {
			long patNumDictated=controlChart.Observations_PatNumPending;
			if(!controlChart.Observations_TryLeave(patNumNew,Lan.g(this,"Go Back to That Patient"))) {
				BeginInvoke(() => {
					GotoModule_ModuleSelected(EnumModuleType.Chart,patNum:patNumDictated);
					controlChart.Observations_Open();
				});
			}
		}

		///<summary>Rule 6, a log off or close the user started: every window closes, asking first. False on Cancel.</summary>
		private bool PatientWindows_TryCloseAll() {
			bool isClosed=true;
			this.InvokeIfRequired(() => {
				if(!controlChart.Observations_TryLeave(0,Lan.g(this,"Stay with This Patient"))) {
					isClosed=false;
					return;
				}
				PatientWindows_AddOrthoCharts();
				isClosed=_patientWindows.TryCloseAll(canCancel:true,(patientWindow,canCancel) => PatientWindows_Ask(patientWindow,canCancel,true));
			});
			return isClosed;
		}

		private PatientWindowAnswer PatientWindows_Ask(IPatientWindow patientWindow,bool canCancel,bool isLogOff) {
			string question=PatientWindows.GetQuestion(patientWindow,isLogOff,x => Lan.g(nameof(FormOpenDental),x));
			DialogResult dialogResult=MessageBox.Show(this,question,patientWindow.WindowName,
				canCancel ? MessageBoxButtons.YesNoCancel : MessageBoxButtons.YesNo);
			if(dialogResult==DialogResult.Yes) {
				return PatientWindowAnswer.Yes;
			}
			if(dialogResult==DialogResult.No) {
				return PatientWindowAnswer.No;
			}
			return PatientWindowAnswer.Cancel;
		}

		///<summary>The open Ortho Charts, added to the registry (it keeps one per patient; an Ortho Chart already in it is not added again).</summary>
		private void PatientWindows_AddOrthoCharts() {
			foreach(IPatientWindow patientWindow in FormOrthoChart.GetOpenAsPatientWindows()) {
				_patientWindows.Add(patientWindow);
			}
		}
	}
}
