// PARITY (docs/specs/api-procedures.md, 9, 33): Add Existing Adj in the window of a new procedure puts an adjustment that was there before on the procedure at once. Cancel,
// which deletes the adjustments made in the window, puts that one back as it was: before, it was deleted with them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormProcEdit {
		///<summary>The adjustments put on the new procedure by Add Existing Adj, as they were before.</summary>
		private readonly List<Adjustment> _listAdjustmentsBefore=new List<Adjustment>();

		private void ExistingAdj_Attach(Adjustment adjustment) {
			Adjustment adjustmentBefore=adjustment.Clone();
			adjustment.ProcNum=_procedure.ProcNum;
			adjustment.ProcDate=_procedure.ProcDate;
			if(!LedgerL.TrySave(this,() => Adjustments.UpdateChanged(adjustment,adjustmentBefore))) {//somebody else has put it on a procedure since, among others
				return;
			}
			if(IsNew) {
				_listAdjustmentsBefore.Add(adjustmentBefore);
			}
		}

		///<summary>Cancel of a new procedure: they are of no procedure again, with whatever else was changed in them. One deleted meanwhile, or moved elsewhere, stays so.</summary>
		private void ExistingAdj_PutBack() {
			foreach(Adjustment adjustmentBefore in _listAdjustmentsBefore) {
				Adjustment adjustment=Adjustments.GetOne(adjustmentBefore.AdjNum);
				if(adjustment==null || adjustment.ProcNum!=_procedure.ProcNum) {
					continue;
				}
				Adjustment adjustmentStored=adjustment.Clone();
				adjustment.ProcNum=adjustmentBefore.ProcNum;
				adjustment.ProcDate=adjustmentBefore.ProcDate;
				LedgerL.TrySave(this,() => Adjustments.UpdateChanged(adjustment,adjustmentStored));
			}
		}
	}
}
