// READS-RECALLS, section 4 (docs/port-notes/READS-RECALLS.md): the Billing List read through the OpenPMS API: asked for in the background, in all its pages, so that Send never goes with a part of the list, and not
// drawn anew under the hands of who chooses in it. Off in this build, where the database answers; the rows are drawn by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.StatementsArea;
using Statement=OpenPmsDentalBusiness.Statement;

namespace OpenPmsDental {
	public partial class FormBilling {
		private ApiListWindow<DataTable>? _apiList;
		///<summary>To choose in the list when it is there: the statements that Billing Options made and that are being sent. Null for none.</summary>
		private List<long>? _listStatementNumsToSelect;

		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Statements);

		private long GetStatementNum(int idxRow) {
			return PIn.Long(((DataRow)gridBill.ListGridRows[idxRow].Tag)["StatementNum"].ToString());
		}

		private void Reads_Ask() {
			_apiList??=new ApiListWindow<DataTable>(gridBill,LayoutManager,"The Billing List",(x,y) => BillingReads.ReadBilling(y),ShowBills,() => ShowBills(Statements.MakeBillingTable()),GetStatementNum,Reads_Drawn);
			(DateTime dateFrom,DateTime dateTo,List<long> listClinicNums)=GetFilters();
			_apiList.Ask(BillingReads.AskBilling(radioSent.Checked,comboOrder.SelectedIndex,dateFrom,dateTo,listClinicNums));
		}

		///<summary>After the rows chosen before are chosen again.</summary>
		private void Reads_Drawn() {
			if(_isInitial) {
				gridBill.SetAll(true);
				_isInitial=false;
			}
			if(_listStatementNumsToSelect!=null) {
				SelectStatements(_listStatementNumsToSelect);
				_listStatementNumsToSelect=null;
			}
			ShowCounts();
		}

		///<summary>For the whole of a handler that opens a window that saves. Null when the database is read.</summary>
		private IDisposable? Reads_BeginSaves() {
			return _apiList?.Saves(isSeveral:true);
		}

		///<summary>What Send and the Statement window for many work with. Null, having said why, when they cannot be read.</summary>
		private List<Statement>? GetStatementsChosen(List<long> listStatementNums) {
			if(!IsReadThroughApi) {
				return Statements.GetStatements(listStatementNums);
			}
			List<Statement>? listStatements=null;
			return ApiListWindow.TryRead(this,() => listStatements=BillingReads.GetChosen(listStatementNums)) ? listStatements : null;
		}

		///<summary>Edit Statement for one that is read through the API.</summary>
		private void ShowStatementOptions(long statementNum) {
			StatementEditAnswer? statementEditAnswer=null;
			if(ApiListWindow.TryRead(this,() => statementEditAnswer=BillingReads.GetStatementEdit(statementNum))) {
				ShowStatementOptions(statementEditAnswer?.Statement,statementEditAnswer);
			}
		}
	}
}
