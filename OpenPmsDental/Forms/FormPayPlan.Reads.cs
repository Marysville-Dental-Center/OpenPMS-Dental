// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md, section 8): the window of insurance payment plans and older patient plans read through the OpenPMS API: one answer, with what was paid on the plan.
// With the area off, the database is read. The fields are filled by the same code either way (Fill, FillCharges).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormPayPlan {
		///<summary>Null: read from the database.</summary>
		private ApiDialog<PayPlanEditQuestion,PayPlanEditData>? _apiDialog;
		///<summary>Of the plan that the window was filled with, until it is saved. A later answer does not change it: somebody else's change is told at the save.</summary>
		private string _eTagShown="";
		///<summary>Who was chosen here as the guarantor.</summary>
		private Patient? _patientGuarantorChosen;

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			_apiDialog=new ApiDialog<PayPlanEditQuestion,PayPlanEditData>(this,butSave.Parent!,LayoutManager,"Payment Plan",(payPlanEditQuestion,jsonObject) => new PayPlanEditData(payPlanEditQuestion,jsonObject),
				Reads_Fill,Reads_Take,Lan.g(this,"The payment plan cannot be shown now."),Lan.g(this,"The payment plan has been deleted."));
			_apiDialog.Ask(PayPlanEditQuestion.For(_payPlan));
			return true;
		}

		private bool Reads_Fill() {
			PayPlanEditData payPlanEditData=_apiDialog!.Data!;
			_patient=payPlanEditData.Patient;
			_family=payPlanEditData.Family;
			if(payPlanEditData.Stored!=null) {
				LedgerCalls.TakeStored(_payPlan,payPlanEditData.Stored.PayPlanCur);
				_payPlanOld=_payPlan.Copy();
				_eTagShown=payPlanEditData.WholeETag;
				_formPayPlanOptions.Dispose();
				_formPayPlanOptions=new FormPaymentPlanOptions(_payPlan.PaySchedule);
				IsInsPayPlan=_payPlan.PlanNum!=0;
			}
			Fill();
			return true;
		}

		///<summary>What was paid. The charges are the window's own until they are saved, and what is typed stays.</summary>
		private void Reads_Take() {
			_family=_apiDialog!.Data!.Family;
			_amtPaid=GetAmtPaid();
			textAmtPaid.Text=_amtPaid.ToStringNetFx("f");
			string amount=textAmount.Text;
			string dateFirstPay=textDateFirstPay.Text;
			FillCharges();
			textAmount.Text=amount;
			textDateFirstPay.Text=dateFirstPay;
		}

		#region How the plan stands
		///<summary>Null where the server doesn't work it out, and while the charges here are others than the stored ones: it would speak of what isn't on the screen.</summary>
		private PayPlanStandingShown? GetStanding() {
			if(_apiDialog?.Data?.Standing==null || _apiDialog.Data.Stored==null) {
				return null;
			}
			string getKey(PayPlanCharge payPlanCharge) {
				return payPlanCharge.PayPlanChargeNum+" "+payPlanCharge.ChargeDate.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture)+" "+((decimal)payPlanCharge.Principal).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)
					+" "+((decimal)payPlanCharge.Interest).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
			}
			IEnumerable<string> getKeys(IEnumerable<PayPlanCharge> payPlanCharges) {
				return payPlanCharges.Where(x => x.ChargeType==PayPlanChargeType.Debit).Select(getKey).OrderBy(x => x,System.StringComparer.Ordinal);
			}
			return getKeys(_listPayPlanCharges).SequenceEqual(getKeys(_apiDialog.Data.Stored.ListCharges)) ? _apiDialog.Data.Standing : null;
		}

		private void butMoveMoney_Click(object sender,System.EventArgs e) {
			using System.IDisposable? saves=_apiDialog?.Saves();
			if(PayPlanL.TryMoveMoney(this,_payPlan.Guarantor,_payPlan.PayPlanNum)) {
				_apiDialog?.Ask(PayPlanEditQuestion.For(_payPlan),isAnew:true);
			}
		}
		#endregion How the plan stands

		#region Where the window's facts come from
		private List<PayPlanCharge> GetChargesStored() {
			return _apiDialog==null ? PayPlanCharges.GetForPayPlan(_payPlan.PayPlanNum) : _apiDialog.Data!.Stored!.ListCharges.Select(x => x.Copy()).ToList();
		}

		///<summary>By the status of its procedure; without that (added here, or an API of before) by its date: the credit of a procedure that is not completed has none yet.</summary>
		private bool IsCreditPlanned(PayPlanCharge payPlanCharge) {
			IReadOnlyDictionary<long,ProcStat>? dictStatuses=_apiDialog!.Data!.CreditedProcedures;
			return dictStatuses!=null && dictStatuses.TryGetValue(payPlanCharge.ProcNum,out ProcStat procStat) ? procStat!=ProcStat.C : payPlanCharge.ChargeDate.Date==DateTime.MaxValue.Date;
		}

		private double GetAmtPaid() {
			return _apiDialog==null ? PayPlans.GetAmtPaid(_payPlan) : _apiDialog.Data!.AmtPaid;
		}

		private DataTable GetTablePaySplits() {
			return _apiDialog==null ? PaySplits.GetForPayPlan(_payPlan.PayPlanNum) : _apiDialog.Data!.TablePaySplits;
		}

		private List<PaySplit> GetPaySplits(DataTable table) {
			return _apiDialog==null ? PaySplits.GetFromBundled(table) : _apiDialog.Data!.ListPaySplits.ToList();
		}

		private DataTable GetTableInsurancePayments() {
			return _apiDialog==null ? ClaimProcs.GetBundlesForPayPlan(_payPlan.PayPlanNum) : _apiDialog.Data!.TableInsurancePayments;
		}

		private string GetInsuranceText() {
			return _apiDialog==null ? InsPlans.GetDescript(_payPlan.PlanNum,_family,_listInsPlans,_payPlan.InsSubNum,_listInsSubs) : _apiDialog.Data!.GetInsuranceText();
		}

		///<summary>Of the plan that was just chosen.</summary>
		private string GetInsuranceText(InsPlanChoice insPlanChoice) {
			//The family has each plan that can be chosen, as subscriber or covered.
			return _apiDialog==null ? GetInsuranceText() : PayPlanEditData.GetInsuranceText(insPlanChoice.CarrierName,insPlanChoice.SubscriberNameFL,isOfOtherFamily:false);
		}

		///<summary>Somebody who is not in the answer was just chosen, and is read. Null when that failed, which is said.</summary>
		private Patient? GetPatientLim(long patNum) {
			if(_apiDialog==null) {
				return Patients.GetLim(patNum);
			}
			return LedgerL.FindPatient(this,_apiDialog.Data!,patNum,ref _patientGuarantorChosen);
		}

		///<summary>Of the plan as the window has it now.</summary>
		private string GetSignatureKey() {
			if(_apiDialog==null) {
				return PayPlans.GetKeyDataForSignature(_payPlan);
			}
			return LedgerL.GetPayPlanSignatureKey(this,_apiDialog.Data!,_payPlan,_patient,ref _patientGuarantorChosen);
		}

		///<summary>With every column, for the window of a payment or a claim. Out of the family, which the same click nearly always needs too: one question (CLICKS).</summary>
		private Patient GetPatientWhole() {
			return _apiDialog==null ? _patient : GetFamilyWhole().GetPatient(_payPlan.PatNum)??_patient;
		}

		private Family GetFamilyWhole() {
			return _apiDialog==null ? _family : Patients.GetFamily(_payPlan.PatNum);
		}
		#endregion Where the window's facts come from
	}
}
