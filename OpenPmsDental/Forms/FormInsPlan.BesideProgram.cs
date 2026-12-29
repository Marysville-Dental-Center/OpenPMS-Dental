// FB-2d-2 (docs/specs/fb2d-windows-beside-the-program.md, section 3, Insurance Plan): what a patient change asks of Insurance Plan open beside
// the program, and the save-time check of a plan changed elsewhere (InsPlanEditCheck, section 8).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormInsPlan {
		///<summary>The plan whose stamp the window keeps, and the stamp as the window opened it (or as the plan picked from the list was).</summary>
		private long _planNumStamped;
		private DateTime? _dateTPlanStampAtOpen;
		///<summary>The user's edits since the window was shown; null until then (and in a blocking window).</summary>
		private UnsavedEditWatch? _unsavedEditWatch;

		///<summary>Keeps the plan's edit stamp: at Load and when another plan is picked from the list.</summary>
		private void BesideProgram_KeepPlanStamp(DateTime? dateTPlanStamp) {
			_planNumStamped=_insPlan?.PlanNum??0;
			_dateTPlanStampAtOpen=IsNewPlan ? null : dateTPlanStamp;
		}

		///<summary>The check at the start of Save, after TryReadNow: false, with the reason shown, when the plan was changed elsewhere since the window opened.</summary>
		private bool BesideProgram_IsPlanUnchangedElsewhere() {
			if(_insPlan==null || _insPlan.PlanNum!=_planNumStamped) {
				return true;
			}
			string? refusal=InsPlanEditCheck.GetRefusal(_dateTPlanStampAtOpen,_insPlanEditDataNow?.Plan?.SecDateTEdit,x => Lan.g(this,x));
			if(refusal==null) {
				return true;
			}
			MessageBox.Show(this,refusal);
			return false;
		}

		///<summary>Starts noting the user's edits; called when the window is first shown beside the program.</summary>
		public void WatchUnsavedEdits() {
			_unsavedEditWatch=UnsavedEditWatch.Attach(this,nameof(butSave),nameof(butHistory),nameof(butHistoryElect),nameof(butAudit),
				nameof(butAuditPat),nameof(butLabel));
		}

		///<summary>True when closing now could lose edits.</summary>
		public bool HasUnsavedChanges() {
			return _unsavedEditWatch?.IsChanged??false;
		}

		///<summary>Save with every check, then close. False when a check refused: the window stays open.</summary>
		public bool SaveAndClose() {
			butSave_Click(this,EventArgs.Empty);
			if(DialogResult==DialogResult.OK) {
				Close();
				return true;
			}
			if(DialogResult!=DialogResult.None) {//a check found the plan removed: the window ends, as it does when blocking, without saving
				Close();
				return true;
			}
			return false;
		}
	}
}
