// READS-PAYMENTS, piece P4 (docs/port-notes/READS-PAYMENTS.md, part 1): Select Procedure read through the OpenPMS API: what is left on each procedure is worked out by the one rule of the account. The splits on
// the screen of the payment that opened the window are put on the charges here, since nothing has stored them yet.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormProcSelect {
		///<summary>Null: read from the database.</summary>
		private ApiListWindow<AccountChargeRows>? _apiListWindow;
		///<summary>What is drawn; null while there is none.</summary>
		private AccountChargeRows? _accountChargeRows;

		private bool IsPlannedShown => IsPrepayAllowedForTpProcs && _doShowTreatmentPlanProcs;

		private void Reads_Ask() {
			_apiListWindow=new ApiListWindow<AccountChargeRows>(gridMain,LayoutManager,"Select Procedure",AccountChargeRows.Read,Reads_Draw,() => Reads_Draw(null),Reads_GetKey,() => {
				if(!_isSimpleView) {
					RefreshBreakdown();
				}
			});
			_apiListWindow.Ask(AccountChargeRows.AskPatient(_patNum,IsPlannedShown,isInsuranceOverpaid:false,exceptPayNum:ListPaySplits.Select(x => x.PayNum).FirstOrDefault(x => x>0)));
		}

		private void Reads_Draw(AccountChargeRows? accountChargeRows) {
			_accountChargeRows=accountChargeRows;
			FillGrid();
		}

		private List<AccountEntry> Reads_GetEntries(bool isAll) {
			return _accountChargeRows?.GetEntriesToSelect(isAll,IsPlannedShown,ListPaySplits)??new List<AccountEntry>();
		}

		///<summary>Of a procedure that was selected here: whether it belongs to an ortho case.</summary>
		public bool IsOrthoLinked(long procNum) {
			return _accountChargeRows==null ? OrthoProcLinks.IsProcLinked(procNum) : _accountChargeRows.IsOrthoLinked(procNum);
		}

		///<summary>An adjustment's below 0.</summary>
		private long Reads_GetKey(int index) {
			AccountEntry accountEntry=(AccountEntry)gridMain.ListGridRows[index].Tag;
			return accountEntry.GetType()==typeof(Adjustment) ? -accountEntry.PriKey : accountEntry.PriKey;
		}
	}
}
