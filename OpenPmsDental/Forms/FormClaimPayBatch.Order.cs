// The Up and Down buttons of the Insurance Payment window: the whole new order is one save, and a refusal is said. Before, two claims that were moved together changed places with each other, and a refusal was
// only in the log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using ClaimPaySplit=OpenPmsDentalBusiness.ClaimPaySplit;

namespace OpenPmsDental {
	public partial class FormClaimPayBatch {
		private void MoveAttached(bool isUp) {
			if(gridAttached.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item in the grid first.");
				return;
			}
			List<int> listSelectedIndices=gridAttached.SelectedIndices.OrderBy(x => x).ToList();//remember the selected rows so that we can reselect them
			if(isUp ? listSelectedIndices[0]==0 : listSelectedIndices[listSelectedIndices.Count-1]==gridAttached.ListGridRows.Count-1) {
				return;//at the top, or at the bottom, already
			}
			List<ClaimPaySplit> listMoved=ClaimPaymentOrder.Move(gridAttached.ListGridRows.Select(x => (ClaimPaySplit)x.Tag).ToList(),listSelectedIndices,isUp);
			using ApiSaveScope? apiSaveScope=Reads_BeginSaves();
			if(!TrySaveOrder(listMoved)) {
				_isSaved=false;
				return;
			}
			_isChanged=true;
			FillGrids(false);
			if(IsReadThroughApi) {
				return;//the claims that were moved stay selected
			}
			listSelectedIndices.ForEach(x => gridAttached.SetSelected(isUp ? x-1 : x+1,true));
		}

		///<summary>False when it was refused, which was said: the claims keep their order.</summary>
		private bool TrySaveOrder(List<ClaimPaySplit> listClaimPaySplits) {
			List<(long claimNum,int paymentRow)> listRows=listClaimPaySplits.Select((x,i) => (claimNum:x.ClaimNum,rowOld:x.PaymentRow,paymentRow:i+1)).Where(x => x.rowOld!=x.paymentRow)
				.Select(x => (x.claimNum,x.paymentRow)).ToList();
			try {
				if(ApiClaims.IsClaimsAreaServed()) {
					ApiClaims.SetClaimPaymentRowOrder(_claimPayment.ClaimPaymentNum,listRows);
					return true;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: setClaimPaymentRowOrder of payment "+_claimPayment.ClaimPaymentNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				return false;
			}
			ClaimProcs.SetPaymentRow(listRows.ConvertAll(x => x.claimNum),_claimPayment.ClaimPaymentNum,listRows.ConvertAll(x => x.paymentRow));
			return true;
		}
	}
}
