// PARITY (docs/specs/api-procedures.md, 9, 33): Add Existing Adj in the window of a new procedure puts an adjustment that was there before on the procedure at once. Cancel,
// which deletes the adjustments made in the window, puts that one back as it was: before, it was deleted with them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormProcEdit {
		///<summary>The adjustments put on the new procedure by Add Existing Adj, as they were before.</summary>
		private readonly List<Adjustment> _listAdjustmentsBefore=new List<Adjustment>();
		///<summary>The numbers of those that came with the new procedure (a discount plan's, sales tax) or were made in this window. Cancel deletes these alone: any other was on the account before, or is somebody
		///else's, whatever this window knows of how it came to the procedure. Null until the window has shown them.</summary>
		private HashSet<long> _hashSetAdjNumsOwn;
		///<summary>Tests put a lost answer in its place.</summary>
		private Action<Adjustment,Adjustment> _actionSaveExistingAdj=Adjustments.UpdateChanged;

		private void ExistingAdj_Attach(Adjustment adjustment) {
			Adjustment adjustmentBefore=adjustment.Clone();
			adjustment.ProcNum=_procedure.ProcNum;
			adjustment.ProcDate=_procedure.ProcDate;
			if(IsNew) {//before the save: one that got no answer may have been done. After a refusal, Cancel finds it is not on this procedure
				_listAdjustmentsBefore.Add(adjustmentBefore);
			}
			LedgerL.TrySave(this,() => _actionSaveExistingAdj(adjustment,adjustmentBefore));//refused when somebody else has put it on a procedure since, among others
		}

		///<summary>The first time the window shows the procedure's adjustments.</summary>
		private void ExistingAdj_KeepOwn() {
			_hashSetAdjNumsOwn??=new HashSet<long>(_listAdjustments.ConvertAll(x => x.AdjNum));
		}

		///<summary>One that this window made.</summary>
		private void ExistingAdj_Made(Adjustment adjustment) {
			_hashSetAdjNumsOwn?.Add(adjustment.AdjNum);//0 when no answer came: then nobody knows its number, and it is not deleted
		}

		///<summary>Cancel of a new procedure.</summary>
		private void ExistingAdj_Cancel() {
			ExistingAdj_PutBack();
			foreach(Adjustment adjustment in _listAdjustments) {
				if(_hashSetAdjNumsOwn?.Contains(adjustment.AdjNum)==true && !_listAdjustmentsBefore.Exists(x => x.AdjNum==adjustment.AdjNum)) {
					Adjustments.Delete(adjustment);
				}
			}
		}

		///<summary>Cancel of a new procedure: they are of no procedure again, with whatever else was changed in them. One deleted meanwhile, or moved elsewhere, stays so.</summary>
		private void ExistingAdj_PutBack() {
			foreach(Adjustment adjustmentBefore in _listAdjustmentsBefore) {
				LedgerL.TrySave(this,() => {
					Adjustment adjustment=Adjustments.GetOne(adjustmentBefore.AdjNum);
					if(adjustment==null || adjustment.ProcNum!=_procedure.ProcNum) {
						return;
					}
					Adjustment adjustmentStored=adjustment.Clone();
					adjustment.ProcNum=adjustmentBefore.ProcNum;
					adjustment.ProcDate=adjustmentBefore.ProcDate;
					_actionSaveExistingAdj(adjustment,adjustmentStored);
				},funcGetText:ex => LedgerCalls.GetUserText(ex)+"\r\n\r\n"+string.Format(Lan.g(this,"The adjustment of {0}, {1}, may still be on this procedure, and the procedure then stays too. Look at the Account: detach "
					+"the adjustment there, then delete the procedure."),adjustmentBefore.AdjDate.ToShortDateString(),adjustmentBefore.AdjAmt.ToStringNetFx("c")));
			}
		}
	}
}
