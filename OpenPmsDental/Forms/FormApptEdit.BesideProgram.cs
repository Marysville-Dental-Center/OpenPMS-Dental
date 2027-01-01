// FB-2d-3 (docs/specs/fb2d-windows-beside-the-program.md, section 3, Edit Appointment): what a patient change asks of Edit Appointment open
// beside the program, and the save-time check of an appointment moved elsewhere (ApptEditCheck, section 8).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	public partial class FormApptEdit {
		///<summary>Where the appointment was in the database when the window opened, or after the window's own last save; null for a new one.</summary>
		private ApptPlace? _apptPlaceKept;
		///<summary>The user's edits since the window was shown; null until then (and in a blocking window).</summary>
		private UnsavedEditWatch? _unsavedEditWatch;
		///<summary>Set when the window is beside the program: opens the appointment again in a fresh window (after a refused save).</summary>
		public Action<long>? ActionReopen;

		private void BesideProgram_KeepPlace() {
			_apptPlaceKept=(_appointment==null || _appointment.AptNum==0) ? (ApptPlace?)null : ApptPlace.Of(_appointment);
		}

		///<summary>The check at the start of Save: false, with the reason shown, when the appointment was moved elsewhere since the window opened.
		///Beside the program the window offers to open it again with its current values.</summary>
		private bool BesideProgram_IsPlaceUnchangedElsewhere() {
			if(_appointment==null || IsNew) {
				return true;
			}
			if(AppointmentCalls.IsOn() && AppointmentEdits.IsUnanswered(_appointment)) {
				return true;//this window's own save may have moved it: that one is asked for first, and the save looks at the place itself
			}
			string? refusal=null;
			if(!IsReadThroughApi) {
				refusal=ApptEditCheck.GetRefusal(_appointment.AptNum,_apptPlaceKept,x => Lan.g(this,x));
			}
			else if(!_isChangedElsewhere) {
				return true;//nothing was told; the save has the version of the appointment that this window shows, and is refused when it is no longer the stored one
			}
			else if(!AppointmentL.TrySave(this,() => refusal=ApptEditCheck.GetRefusal(_appointment.AptNum,_apptPlaceKept,x => Lan.g(this,x),ApiRows.Get<Appointment>))) {
				return false;
			}
			if(refusal==null) {
				return true;
			}
			DataConnectionBase.ProgramWrites.Note();//SPEED step 2: another computer's change, met before its signal: the schedule loads when this window closes
			if(ActionReopen==null) {
				MessageBox.Show(this,refusal+"\r\n\r\n"+Lan.g(this,ApptEditCheck.TEXT_CLOSE));
				return false;
			}
			if(MessageBox.Show(this,refusal+"\r\n\r\n"+Lan.g(this,ApptEditCheck.TEXT_REOPEN),Text,MessageBoxButtons.YesNo)!=DialogResult.Yes) {
				return false;
			}
			long aptNum=_appointment.AptNum;
			Action<long> actionReopen=ActionReopen;
			FormClosed+=(sender,e) => actionReopen(aptNum);
			Close();//as Cancel: the window's own changes are not kept
			return false;
		}

		///<summary>Starts noting the user's edits; called when the window is first shown beside the program.</summary>
		public void WatchUnsavedEdits() {
			if(IsReadThroughApi && !_isFilled) {
				_isWatchWanted=true;//the filling is no edit
				return;
			}
			_unsavedEditWatch=UnsavedEditWatch.Attach(this,nameof(butSave),nameof(butAudit));
		}

		///<summary>True when closing now could lose edits.</summary>
		public bool HasUnsavedChanges() {
			return _unsavedEditWatch?.IsChanged??false;
		}

		///<summary>Save with every check (the window closes itself when not blocking). False when a check refused: the window stays open.</summary>
		public bool SaveAndCloseBeside() {
			butSave_Click(this,EventArgs.Empty);
			return IsDisposed;
		}
	}
}
