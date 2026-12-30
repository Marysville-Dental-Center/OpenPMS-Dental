// READS-INSPAY (docs/port-notes/READS-INSPAY.md): the list of deposits read through the OpenPMS API (getDepositList). Off in this build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormDeposits {
		///<summary>Null: read from the database.</summary>
		private ReadsPagedGrid<DepositListQuestion,DepositListData>? _readsPagedGrid;
		///<summary>By DepositNum: sent to QuickBooks Online, and not settled. Empty as long as the program sends itself.</summary>
		private IReadOnlyDictionary<long,QuickBooksOnlineOutcome> _dictUnsettled=new Dictionary<long,QuickBooksOnlineOutcome>();

		///<summary>False: not read this way.</summary>
		private bool Reads_Ask() {
			if(!DepositReads.IsOn()) {
				return false;
			}
			_readsPagedGrid??=new ReadsPagedGrid<DepositListQuestion,DepositListData>(this,grid,LayoutManager,"Deposits",Lan.g(this,"The deposits cannot be shown now."),(x,y) => new DepositListData(x,y),
				depositListData => {
					_listDeposits=depositListData.ListDeposits.ToList();
					_dictUnsettled=depositListData.GetUnsettled();
					DrawGrid();
				},x => _listDeposits[x].DepositNum);
			List<long>? listClinicNums=null;//all that the user may see: the API knows which those are
			if(PrefC.HasClinicsEnabled && !comboClinics.IsAllSelected) {
				if(comboClinics.ListClinicNumsToShow.Count==0) {
					listClinicNums=new List<long> { Clinics.ClinicNum };//none selected: the current one, as from the database
				}
				else if(!comboClinics.IsNothingSelected) {//else, for a user who is limited to clinics, all of theirs, as from the database
					listClinicNums=comboClinics.ListClinicNumsToShow;
				}
			}
			_readsPagedGrid.Ask(new DepositListQuestion(listClinicNums,IsSelectionMode));
			return true;
		}

		///<summary>"Check QBO", as the button in the deposit reads then; "" for a deposit that has nothing open.</summary>
		private string GetQuickBooksText(long depositNum) {
			if(!_dictUnsettled.TryGetValue(depositNum,out QuickBooksOnlineOutcome quickBooksOnlineOutcome)) {
				return "";
			}
			return quickBooksOnlineOutcome==QuickBooksOnlineOutcome.Sending ? Lan.g("TableDepositSlips","Sending") : Lan.g("TableDepositSlips","Check QBO");
		}
	}
}
