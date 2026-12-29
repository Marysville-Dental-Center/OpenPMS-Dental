// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md, section 9): Select Payment Plan read through the OpenPMS API: the figures of the plans that it was opened with. Off in this build, where the database is
// read. The grid is filled by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	public partial class FormPayPlanSelect {
		///<summary>Null: read from the database.</summary>
		private ApiListWindow<PayPlanFigureList>? _apiListWindow;
		///<summary>What is drawn, in the order of the plans that the window was opened with.</summary>
		private List<PayPlanFigures> _listPayPlanFigures=new List<PayPlanFigures>();
		private bool _isFirstDrawn;

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			_apiListWindow=new ApiListWindow<PayPlanFigureList>(gridMain,LayoutManager,"Select Payment Plan",(apiListQuestion,jsonObject) => {
				try {
					return jsonObject.Deserialize<PayPlanFigureList>(ApiJson.Options)!;
				}
				catch(JsonException) {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListPayPlanFigures.OperationId,"a plan");//the reason could quote a value
				}
			},Reads_Draw,() => Reads_Draw(null),x => (long)gridMain.ListGridRows[x].Tag,() => {
				if(!_isFirstDrawn && gridMain.ListGridRows.Count>0) {
					_isFirstDrawn=true;
					gridMain.SetSelected(0,true);
				}
			});
			_apiListWindow.Ask(PayPlanEditData.AskFigures(_listPayPlansValid));
			return true;
		}

		private void Reads_Draw(PayPlanFigureList? payPlanFigureList) {
			Dictionary<long,PayPlanFigures> dictFigures=(payPlanFigureList?.Items??new List<PayPlanFigures>()).ToDictionary(x => x.PayPlanNum);
			_listPayPlanFigures=_listPayPlansValid.Where(x => dictFigures.ContainsKey(x.PayPlanNum)).Select(x => dictFigures[x.PayPlanNum]).ToList();
			FillGrid();
		}

		private List<PayPlanFigures> GetFigures() {
			if(_apiListWindow!=null || LedgerL.IsReadThroughApi) {
				return _listPayPlanFigures;
			}
			List<PaySplit> listPaySplits=PaySplits.GetForPayPlans(_listPayPlansValid.Select(x => x.PayPlanNum).ToList());
			List<Patient> listPatients=Patients.GetLimForPats(_listPayPlansValid.Select(x => x.PatNum).ToList());
			return _listPayPlansValid.Select(x => {
				Patient patient=listPatients.First(y => y.PatNum==x.PatNum);
				return new PayPlanFigures { PayPlanNum=x.PayPlanNum,PatNum=x.PatNum,PatientName=new PatientNames { PatNum=x.PatNum,LName=patient.LName,FName=patient.FName },
					PayPlanDate=DateOnly.FromDateTime(x.PayPlanDate),PlanCategory=x.PlanCategory,IsClosed=x.IsClosed,TotalCost=(decimal)PayPlans.GetTotalCost(x.PayPlanNum,_listPayPlanCharges),
					Balance=(decimal)PayPlans.GetBalance(x.PayPlanNum,_listPayPlanCharges,listPaySplits),Due=(decimal)PayPlans.GetDueNow(x.PayPlanNum,_listPayPlanCharges,listPaySplits) };
			}).ToList();
		}
	}
}
