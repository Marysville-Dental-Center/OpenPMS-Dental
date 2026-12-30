// READS-REPORTS (docs/port-notes/READS-REPORTS.md): the Service Date View window read through the OpenPMS API: the account's one read without its entries, asked for in the background, since the window follows the
// module and must not hold it up. Off in this build, where the database answers; the rows are drawn by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;

namespace OpenPmsDental {
	public partial class FormRpServiceDateView {
		private ApiListWindow<AccountModuleData>? _apiList;

		///<summary>With the Account module, whose patient the window shows.</summary>
		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Ledger);

		///<summary>The patient or family of PatNum and IsFamily. What is shown costs no call, and what changes is drawn by itself; isAnew reads in any case.</summary>
		private void Reads_Ask(bool isAnew=false) {
			_apiList??=new ApiListWindow<AccountModuleData>(gridMain,LayoutManager,"Service Date View",(x,y) => ((ServiceDateViewQuestion)x).Read(y),Reads_Draw,() => DrawRows(new List<ServiceDateViewRow>()),
				Reads_GetKey,isFollowed:true);
			if(_fam!=null && _fam.GetPatient(PatNum)==null) {//of the patient before
				_fam=null;
			}
			SetTitle();
			if(isAnew) {
				_apiList.Forget();
			}
			_apiList.Ask(new ServiceDateViewQuestion(PatNum,IsFamily));
		}

		private void Reads_Draw(AccountModuleData accountModuleData) {
			_fam=accountModuleData.LoadData.Fam;
			SetTitle();
			DrawRows(accountModuleData.GetServiceDateRows(checkDetailedView.Checked));
		}

		///<summary>By what a row shows: its number alone is that of a procedure, an adjustment or a payment.</summary>
		private long Reads_GetKey(int idxRow) {
			ServiceDateViewRow row=(ServiceDateViewRow)gridMain.ListGridRows[idxRow].Tag;
			return HashCode.Combine(row.RowKind,row.TranType,row.TranNum,row.DateService);
		}
	}
}
