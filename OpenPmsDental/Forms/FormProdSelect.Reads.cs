// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md, section 8): Select Production of a dynamic payment plan read through the OpenPMS API, in the background: what of the patient's is on no plan. Off in
// this build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;

namespace OpenPmsDental {
	public partial class FormProdSelect {
		///<summary>Null: read from the database.</summary>
		private ApiListWindow<AccountChargeRows>? _apiListWindow;

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			_apiListWindow=new ApiListWindow<AccountChargeRows>(gridProduction,LayoutManager,"Select Production",AccountChargeRows.Read,accountChargeRows => {
				_listAccountEntries=accountChargeRows.GetEntriesForPlan(_listPayPlanLinks);
				FillGrid();
			},() => {
				_listAccountEntries=new List<AccountEntry>();
				FillGrid();
			},x => {
				AccountEntry accountEntry=(AccountEntry)gridProduction.ListGridRows[x].Tag;
				return accountEntry.Tag is Adjustment ? -accountEntry.PriKey : accountEntry.PriKey;
			});
			_apiListWindow.Ask(AccountChargeRows.AskForPlan(_patient.PatNum));
			return true;
		}
	}
}
