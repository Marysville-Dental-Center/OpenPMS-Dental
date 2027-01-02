// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md, section 8): the window of dynamic payment plans read through the OpenPMS API: one answer with the plan, what it is for, what was paid and what is
// to come, and the plan's procedures beside it. What is shown for terms that are not saved yet stays the program's calculation, from the window's own facts (PayPlanFacts). With the area off, the
// database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Workflow;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;
using PayPlan=OpenPmsDentalBusiness.PayPlan;

namespace OpenPmsDental {
	public partial class FormPayPlanDynamic {
		///<summary>Null: read from the database.</summary>
		private ApiDialog<PayPlanEditQuestion,PayPlanEditData>? _apiDialog;
		///<summary>Of the plan as _payPlanOld has it; "" when that is not known, and a save then reads the plan and compares.</summary>
		private string _eTagShown="";
		///<summary>Who was chosen here as the guarantor.</summary>
		private Patient? _patientGuarantorChosen;
		///<summary>For a new plan of an ortho case, whose procedures it starts with.</summary>
		private AccountChargeRows? _accountChargeRows;
		private bool _isIssueAsked;
		///<summary>Why the charges due were not issued; "" for nothing to say.</summary>
		private string _textNotIssued="";

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			_apiDialog=new ApiDialog<PayPlanEditQuestion,PayPlanEditData>(this,butSave.Parent!,LayoutManager,"Dynamic Payment Plan",Reads_Read,Reads_Fill,Reads_Take,
				Lan.g(this,"The payment plan cannot be shown now."),Lan.g(this,"The payment plan has been deleted."));
			_apiDialog.Ask(PayPlanEditQuestion.For(_dynamicPaymentPlanData.PayPlan));
			return true;
		}

		///<summary>Off the window's thread. The first time the API issues the charges that are due, and only when there are any.</summary>
		private PayPlanEditData Reads_Read(PayPlanEditQuestion payPlanEditQuestion,JsonObject jsonObject) {
			PayPlanEditData payPlanEditData=new PayPlanEditData(payPlanEditQuestion,jsonObject);
			if(!_isIssueAsked && payPlanEditData.Answer.ChargesDue) {
				_textNotIssued=BillingChargesL.IssueDynamicPayPlanChargesInBackground(payPlanEditQuestion.PayPlanNum);
				if(_textNotIssued=="") {
					payPlanEditData=PayPlanEditData.Read(payPlanEditQuestion);
				}
			}
			_isIssueAsked=true;
			if(_accountChargeRows==null && payPlanEditQuestion.PayPlanNum==0 && !ListOrthoCaseProcsForNewPayPlan.IsNullOrEmpty()) {
				_accountChargeRows=AccountChargeRows.Read(AccountChargeRows.AskForPlan(payPlanEditQuestion.PatNum));
			}
			return payPlanEditData;
		}

		private bool Reads_Fill() {
			PayPlanEditData payPlanEditData=_apiDialog!.Data!;
			if(payPlanEditData.Stored!=null) {
				LedgerCalls.TakeStored(_dynamicPaymentPlanData.PayPlan,payPlanEditData.Stored.PayPlanCur);
				_payPlanOld=_dynamicPaymentPlanData.PayPlan.Copy();
			}
			Reads_Load(payPlanEditData);
			if(_textNotIssued!="") {
				MsgBox.Show(_textNotIssued);
			}
			Fill();
			return true;
		}

		///<summary>All but the window's PayPlan, as LoadPayDataFromDB.</summary>
		private void Reads_Load(PayPlanEditData payPlanEditData) {
			PayPlan payPlan=_dynamicPaymentPlanData.PayPlan;
			_dynamicPaymentPlanData=payPlanEditData.ToModuleData(payPlan);
			NoteOverridesRead(_dynamicPaymentPlanData.ListPayPlanLinks);
			_payPlanProjection=null;
			_payPlanTermsSaved=null;
			_eTagShown="";
			if(payPlanEditData.Stored==null) {
				return;
			}
			_payPlanProjection=PayPlanProjection.MakeRead(payPlanEditData.ListProjected);
			_payPlanTermsSaved=PayPlanEdit.GetPayPlanTerms(payPlan,_dynamicPaymentPlanData.ListPayPlanLinks,_dynamicPaymentPlanData.Facts);
			if(LedgerCalls.GetChanged(payPlanEditData.Stored.PayPlanCur,_payPlanOld).Count==0) {
				_eTagShown=payPlanEditData.WholeETag;
			}
		}

		///<summary>What was charged and paid, and the production. While staff have production or an override here that is not saved, or somebody else changed the terms, only what was paid: somebody else's change
		///is told at the save.</summary>
		private void Reads_Take() {
			PayPlanEditData payPlanEditData=_apiDialog!.Data!;
			if(payPlanEditData.Stored==null || payPlanEditData.Question.PayPlanNum!=_dynamicPaymentPlanData.PayPlan.PayPlanNum) {
				return;//a new plan is the window's own
			}
			if(HasProductionNotSaved() || LedgerCalls.GetChanged(payPlanEditData.Stored.PayPlanCur,_payPlanOld).Count>0) {
				DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=payPlanEditData.ToModuleData(_dynamicPaymentPlanData.PayPlan);
				_dynamicPaymentPlanData.AmountPaid=dynamicPaymentPlanModuleData.AmountPaid;
				_dynamicPaymentPlanData.ListPaySplits=dynamicPaymentPlanModuleData.ListPaySplits;
				_dynamicPaymentPlanData.ListPaySplitsForCharges=dynamicPaymentPlanModuleData.ListPaySplitsForCharges;
				_dynamicPaymentPlanData.Facts=new PayPlanFacts(_dynamicPaymentPlanData,_dynamicPaymentPlanData.Family,_dynamicPaymentPlanData.Facts.ListDatesSkipped,payPlanEditData.TablePaySplits,
					payPlanEditData.ListPaySplits,_dynamicPaymentPlanData.Facts.ETag);
			}
			else {
				Reads_Load(payPlanEditData);
				textTotalPrincipal.Text=_sumAttachedProduction.ToString("f");
			}
			textAmtPaid.Text=_dynamicPaymentPlanData.AmountPaid.ToStringNetFx("f");
			FillCharges(isSilent:true);
			FillProduction();
		}

		private bool HasProductionNotSaved() {
			return _dynamicPaymentPlanData.ListPayPlanLinks.Any(x => x.PayPlanLinkNum==0
				|| (_dictOverridesRead.TryGetValue(x.PayPlanLinkNum,out double amountRead) && !CompareDouble.IsEqual(amountRead,x.AmountOverride)));
		}

		///<summary>For a handler that goes on with what it has just stored. Nothing is changed when it cannot be read, which is said; it comes later then (Reads_Take).</summary>
		private void Reads_LoadNow() {
			PayPlanEditQuestion payPlanEditQuestion=PayPlanEditQuestion.For(_dynamicPaymentPlanData.PayPlan);
			PayPlanEditData? payPlanEditData=null;
			if(LedgerL.TrySave(this,() => payPlanEditData=PayPlanEditData.Read(payPlanEditQuestion))) {
				Reads_Load(payPlanEditData!);
			}
			_apiDialog!.Ask(payPlanEditQuestion);//by its number from now on
		}

		///<summary>After the window's own save, when it stays open. Without the API SaveData does this.</summary>
		private void Reads_ShowSaved() {
			if(_apiDialog==null) {
				return;
			}
			LoadPayDataFromDB();
			FillUiForSavedPayPlan();
		}

		///<summary>What Edit Payment Plan Charge left.</summary>
		private void SaveChargeRouted(PayPlanCharge payPlanCharge,PayPlanCharge payPlanChargeOld,bool isDeleted) {
			if(!LedgerL.TrySavePayPlanCharge(this,payPlanCharge,payPlanChargeOld,isDeleted)) {
				Reads_AskAnew();
			}
		}

		///<summary>After a refusal: what the grid has may have been changed for the save.</summary>
		private void Reads_AskAnew() {
			_apiDialog?.Ask(PayPlanEditQuestion.For(_dynamicPaymentPlanData.PayPlan),isAnew:true);
		}

		#region How the plan stands
		///<summary>As the server worked it out. False where it doesn't.</summary>
		private bool IsPaidInFull(List<long> listPayPlanChargeNums) {
			return _apiDialog?.Data?.Standing?.IsPaidInFull(listPayPlanChargeNums)==true;
		}

		private void butMoveMoney_Click(object sender,System.EventArgs e) {
			using System.IDisposable? saves=_apiDialog?.Saves();
			if(PayPlanL.TryMoveMoney(this,_dynamicPaymentPlanData.PayPlan.Guarantor,_dynamicPaymentPlanData.PayPlan.PayPlanNum)) {
				Reads_AskAnew();
			}
		}
		#endregion How the plan stands

		#region Where the window's facts come from
		private List<AccountEntry> GetAccountEntriesUnattached() {
			return _apiDialog==null ? PayPlanEdit.GetAccountEntriesUnattachedToDynamicPaymentPlan(_dynamicPaymentPlanData)
				: _accountChargeRows?.GetEntriesForPlan(_dynamicPaymentPlanData.ListPayPlanLinks)??new List<AccountEntry>();
		}

		private bool IsOfOrthoCase() {
			return _apiDialog==null ? OrthoPlanLinks.GetOrthoPlanLinkOfType(OrthoPlanLinkType.PatPayPlan,_dynamicPaymentPlanData.PayPlan.PayPlanNum)!=null : _apiDialog.Data!.Answer.OrthoCaseNum!=null;
		}

		private bool IsOvercharged() {
			return _apiDialog==null ? PayPlans.GetOverChargedPayPlans(new List<long> { _dynamicPaymentPlanData.PayPlan.PayPlanNum }).Any(x => x.PayPlanNum==_dynamicPaymentPlanData.PayPlan.PayPlanNum)
				: _apiDialog.Data!.Answer.Figures?.IsOvercharged==true;
		}

		private List<PayPlanCharge> GetChargesStored(List<long> listPayPlanChargeNums) {
			return _apiDialog==null ? PayPlanCharges.GetMany(listPayPlanChargeNums) : _dynamicPaymentPlanData.ListPayPlanChargesDb.FindAll(x => listPayPlanChargeNums.Contains(x.PayPlanChargeNum));
		}

		private List<PaySplit> GetPaySplitsOn(List<long> listPayPlanChargeNums) {
			return _apiDialog==null ? PaySplits.GetForPayPlanCharges(listPayPlanChargeNums) : _dynamicPaymentPlanData.ListPaySplits.FindAll(x => listPayPlanChargeNums.Contains(x.PayPlanChargeNum));
		}

		///<summary>Null when somebody who was just chosen could not be read, which is said.</summary>
		private Patient? GetPatientLim(long patNum) {
			return _apiDialog==null ? Patients.GetLim(patNum) : LedgerL.FindPatient(this,_apiDialog.Data!,patNum,ref _patientGuarantorChosen);
		}

		///<summary>Of the plan as the window has it now.</summary>
		private string GetSignatureKey() {
			if(_apiDialog==null) {
				return PayPlans.GetKeyDataForSignature(_dynamicPaymentPlanData.PayPlan);
			}
			return LedgerL.GetPayPlanSignatureKey(this,_apiDialog.Data!,_dynamicPaymentPlanData.PayPlan,_dynamicPaymentPlanData.Patient,ref _patientGuarantorChosen);
		}

		///<summary>With every column, for the window of a payment or a claim. Out of the family, which the same click nearly always needs too: one question (CLICKS).</summary>
		private Patient GetPatientWhole() {
			return _apiDialog==null ? _dynamicPaymentPlanData.Patient : GetFamilyWhole().GetPatient(_dynamicPaymentPlanData.PayPlan.PatNum)??_dynamicPaymentPlanData.Patient;
		}

		private Family GetFamilyWhole() {
			return _apiDialog==null ? _dynamicPaymentPlanData.Family : Patients.GetFamily(_dynamicPaymentPlanData.PayPlan.PatNum);
		}
		#endregion Where the window's facts come from
	}
}
