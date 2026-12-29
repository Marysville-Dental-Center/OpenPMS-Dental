// READS-ACCOUNTPAY (docs/port-notes/READS-ACCOUNTPAY.md): the Recurring Charges History from listRecurringChargeHistory, as the rows that the window reads from the database, and the names in the API's
// lists of recurring charges.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Workflow;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbRecurringCharge=OpenPmsDentalBusiness.RecurringCharge;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class RecurringChargeReads {
		///<summary>Whether this build reads the recurring charges through the API, answered without the API. They belong to the ledger.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Ledger);
		}

		///<summary>"Last, first" with the middle name, as Patient.GetNameLF. Null for a patient who is gone.</summary>
		public static string? GetName(WorkflowPatientName? workflowPatientName) {
			return workflowPatientName==null ? null
				: new DbPatient { LName=workflowPatientName.LName,FName=workflowPatientName.FName,MiddleI=workflowPatientName.MiddleI,Preferred=workflowPatientName.Preferred }.GetNameLF();
		}

		///<summary>The question for the history.</summary>
		///<param name="listClinicNums">0 for a charge without a clinic. Null: of all clinics that the user may use, and of none.</param>
		public static ApiListQuestion Ask(DateTime dateFrom,DateTime dateTo,List<long>? listClinicNums) {
			return new ApiListQuestion(ApiOperations.ListRecurringChargeHistory,new (string,string?)[] { ("DateFrom",AppointmentCalls.ToDate(dateFrom)),("DateTo",AppointmentCalls.ToDate(dateTo)),
				("ClinicNums",listClinicNums==null || listClinicNums.Count>BillingChargesClient.MaxClinicsAsked ? null : DepositReads.ToText(listClinicNums.Distinct().OrderBy(x => x))) });
		}
	}

	///<summary>An answer with all its pages, made off the window's thread.</summary>
	public sealed class RecurringChargeHistoryData:ClaimAnswer {
		private readonly Dictionary<long,string> _dictNames=new Dictionary<long,string>();
		private readonly HashSet<long> _hashSetPayNumsGone=new HashSet<long>();
		///<summary>By time, then number.</summary>
		public List<DbRecurringCharge> ListRecurringCharges { get; }=new List<DbRecurringCharge>();

		///<summary>Throws ApiException when something is missing or cannot be read: missing is not empty.</summary>
		public RecurringChargeHistoryData(JsonObject jsonObject):base(ApiOperations.ListRecurringChargeHistory) {
			HashSet<long> hashSetNums=new HashSet<long>();
			foreach(WorkflowRecurringChargeHistoryRow row in ReadFacts<List<WorkflowRecurringChargeHistoryRow>>(Need(jsonObject,"Items"),"Items")) {
				if(!hashSetNums.Add(row.RecurringChargeNum)) {
					continue;//it moved between two pages meanwhile
				}
				if(!Enum.TryParse(row.ChargeStatus,ignoreCase:false,out RecurringChargeStatus recurringChargeStatus) || recurringChargeStatus.ToString()!=row.ChargeStatus) {
					throw MakeInvalid("ChargeStatus");
				}
				ListRecurringCharges.Add(new DbRecurringCharge { RecurringChargeNum=row.RecurringChargeNum,CreditCardNum=row.CreditCardNum,PatNum=row.PatNum,ClinicNum=row.ClinicNum,
					DateTimeCharge=PracticeClock.FromApi(row.DateTimeCharge),ChargeStatus=recurringChargeStatus,UserNum=row.UserNum??0,FamBal=(double)row.FamBal,PayPlanDue=(double)row.PayPlanDue,
					TotalDue=(double)row.TotalDue,RepeatAmt=(double)row.RepeatAmt,ChargeAmt=(double)row.ChargeAmt,PayNum=row.PayNum??0,ErrorMsg=row.ErrorMsg });
				string? name=RecurringChargeReads.GetName(row.PatientName);
				if(name!=null) {
					_dictNames[row.PatNum]=name;
				}
				if(row.PayNum>0 && !row.PaymentExists) {
					_hashSetPayNumsGone.Add(row.PayNum.Value);
				}
			}
		}

		///<summary>Null for a patient who is gone.</summary>
		public string? GetPatientName(long patNum) {
			return _dictNames.GetValueOrDefault(patNum);
		}

		public bool IsPaymentGone(long payNum) {
			return _hashSetPayNumsGone.Contains(payNum);
		}
	}
}
