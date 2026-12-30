// PLAIN-READS (docs/port-notes/PLAIN-READS.md): payments, their splits, payment plans and adjustments as the plain readers of Payments, PaySplits, PayPlans and Adjustments read them from the database,
// here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbAdjustment=OpenPmsDentalBusiness.Adjustment;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbPayment=OpenPmsDentalBusiness.Payment;
using DbPayPlan=OpenPmsDentalBusiness.PayPlan;
using DbPayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
using DbPayPlanLink=OpenPmsDentalBusiness.PayPlanLink;
using DbPaySplit=OpenPmsDentalBusiness.PaySplit;
using DbRepeatCharge=OpenPmsDentalBusiness.RepeatCharge;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class LedgerRows {
		///<summary>Whether the plain readers of the ledger's tables ask the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadRouted(ApiArea.Ledger);
		}

		///<summary>In the order of their numbers, each once.</summary>
		public static List<DbPayment> GetPayments(IEnumerable<long> enumerablePayNums) {
			return ApiRows.GetMany<DbPayment>(ToKeys(enumerablePayNums));
		}

		public static List<DbPaySplit> GetPaySplitsOfAdjustments(IEnumerable<long> enumerableAdjNums) {
			return ListPaySplits(new PaySplitFilter { AdjNums=ToKeys(enumerableAdjNums) });
		}

		public static List<DbPaySplit> GetPaySplitsOfProcedures(IEnumerable<long> enumerableProcNums) {
			return ListPaySplits(new PaySplitFilter { ProcNums=ToKeys(enumerableProcNums) });
		}

		///<summary>By their dates.</summary>
		public static List<DbPaySplit> GetPaySplitsOfPayPlans(IEnumerable<long> enumerablePayPlanNums) {
			return ListPaySplits(new PaySplitFilter { PayPlanNums=ToKeys(enumerablePayPlanNums) }).OrderBy(x => x.DatePay).ThenBy(x => x.SplitNum).ToList();
		}

		///<summary>Everything that a patient paid, or that these patients moved with a transfer.</summary>
		public static List<DbPayment> GetPaymentsOfPatients(IEnumerable<long> enumerablePatNums,long? payType=null) {
			return ApiRows.List(new PaymentFilter { PatNums=ToKeys(enumerablePatNums),PayType=payType }).OrderBy(x => x.PayNum).ToList();
		}

		public static List<DbPaySplit> GetPaySplitsOfPayment(long payNum) {
			return payNum<=0 ? new List<DbPaySplit>() : ListPaySplits(new PaySplitFilter { PayNum=payNum });
		}

		public static List<DbPaySplit> GetPaySplitsOfPayments(IEnumerable<long> enumerablePayNums) {
			return ListPaySplits(new PaySplitFilter { PayNums=ToKeys(enumerablePayNums) });
		}

		///<summary>What a payment without splits is divided by: this patient and then the rest of the family by number, EstBalance without what insurance is expected to pay and write off on claims that were
		///sent (isInsuranceSubtracted). Empty when there is no such patient. isFamily: false for the patient alone.</summary>
		public static List<Patient> GetEstBalances(long patNum,bool isFamily,bool isInsuranceSubtracted) {
			Patient? patient=patNum<=0 ? null : ApiRows.Get<Patient>(patNum);
			if(patient==null) {
				return new List<Patient>();
			}
			List<Patient> listPatients=new List<Patient> { patient };
			if(isFamily) {
				listPatients.AddRange(ApiRows.List(new PatientFilter { Guarantor=patient.Guarantor }).Where(x => x.PatNum!=patNum).OrderBy(x => x.PatNum));
			}
			if(isInsuranceSubtracted) {
				ILookup<long,DbClaimProc> lookupClaimProcs=ApiRows.List(new ClaimProcFilter { PatNums=ToKeys(listPatients.Select(x => x.PatNum)),Statuses=new[] { ClaimProcStatus.NotReceived } }).ToLookup(x => x.PatNum);
				listPatients.ForEach(x => x.EstBalance-=lookupClaimProcs[x.PatNum].Sum(y => y.InsPayEst+y.WriteOff));
			}
			return listPatients;
		}

		public static List<DbPaySplit> GetPaySplitsOfPatients(IEnumerable<long> enumerablePatNums) {
			return ListPaySplits(new PaySplitFilter { PatNums=ToKeys(enumerablePatNums) });
		}

		public static List<DbPaySplit> GetPaySplitsOfPayPlanCharges(IEnumerable<long> enumerablePayPlanChargeNums) {
			return ListPaySplits(new PaySplitFilter { PayPlanChargeNums=ToKeys(enumerablePayPlanChargeNums) });
		}

		///<summary>What was paid on a plan: by a patient, or by the insurance of an insurance's plan.</summary>
		public static double GetPaidOnPayPlan(DbPayPlan payPlan) {
			if(payPlan.PlanNum==0) {
				return (double)GetPaySplitsOfPayPlans(new[] { payPlan.PayPlanNum }).Sum(x => (decimal)x.SplitAmt);
			}
			return (double)ApiRows.List(new ClaimProcFilter { PayPlanNum=payPlan.PayPlanNum,Statuses=new[] { ClaimProcStatus.Received,ClaimProcStatus.Supplemental,ClaimProcStatus.CapClaim } }).Sum(x => (decimal)x.InsPayAmt);
		}

		///<summary>Null when there is none.</summary>
		public static DbPayPlanCharge? GetPayPlanCharge(long payPlanChargeNum) {
			return payPlanChargeNum<=0 ? null : ApiRows.Get<DbPayPlanCharge>(payPlanChargeNum);
		}

		///<summary>In the order of their numbers, each once.</summary>
		public static List<DbPayPlanCharge> GetPayPlanCharges(IEnumerable<long> enumerablePayPlanChargeNums) {
			return ApiRows.GetMany<DbPayPlanCharge>(ToKeys(enumerablePayPlanChargeNums));
		}

		///<summary>By their dates.</summary>
		public static List<DbPayPlanCharge> GetPayPlanChargesOfPayPlans(IEnumerable<long> enumerablePayPlanNums) {
			return ApiRows.List(new PayPlanChargeFilter { PayPlanNums=ToKeys(enumerablePayPlanNums) }).OrderBy(x => x.ChargeDate).ThenBy(x => x.PayPlanChargeNum).ToList();
		}

		///<summary>Of those plans that are not an insurance's and whose patient or guarantor is one of these.</summary>
		public static List<DbPayPlanCharge> GetPayPlanChargesOfPayPlans(IEnumerable<long> enumerablePayPlanNums,IReadOnlyCollection<long> listPatNums) {
			return GetPayPlanChargesOfPayPlans(GetPayPlans(enumerablePayPlanNums).Where(x => x.PlanNum==0 && (listPatNums.Contains(x.PatNum) || listPatNums.Contains(x.Guarantor))).Select(x => x.PayPlanNum));
		}

		///<summary>What older plans took over from these procedures.</summary>
		public static List<DbPayPlanCharge> GetPayPlanCreditsOfProcedures(IEnumerable<long> enumerableProcNums) {
			return ApiRows.List(new PayPlanChargeFilter { ProcNums=ToKeys(enumerableProcNums) }).Where(x => x.ChargeType==PayPlanChargeType.Credit).OrderBy(x => x.PayPlanChargeNum).ToList();
		}

		///<summary>The periods of a dynamic plan that no charge comes for any more. No table of their own is served: they are in the answer for the plan's window.</summary>
		public static List<DateTime> GetDatesSkipped(long payPlanNum) {
			return payPlanNum<=0 ? new List<DateTime>() : PayPlanEditData.Read(PayPlanEditQuestion.For(new DbPayPlan { PayPlanNum=payPlanNum })).GetDatesSkipped();
		}

		public static List<DbPayPlanLink> GetPayPlanLinks(IEnumerable<long> enumerablePayPlanNums) {
			return ApiRows.List(new PayPlanLinkFilter { PayPlanNums=ToKeys(enumerablePayPlanNums) }).OrderBy(x => x.PayPlanLinkNum).ToList();
		}

		///<summary>Of procedures or of adjustments. The numbers of the two are not told apart in the question.</summary>
		public static List<DbPayPlanLink> GetPayPlanLinksOf(IEnumerable<long> enumerableFKeys,PayPlanLinkType payPlanLinkType) {
			return ApiRows.List(new PayPlanLinkFilter { FKeys=ToKeys(enumerableFKeys) }).Where(x => x.LinkType==payPlanLinkType).OrderBy(x => x.PayPlanLinkNum).ToList();
		}

		///<summary>By number.</summary>
		public static List<InstallmentPlan> GetInstallmentPlans(IEnumerable<long> enumerablePatNums) {
			return ApiRows.List(new InstallmentPlanFilter { PatNums=ToKeys(enumerablePatNums) }).OrderBy(x => x.InstallmentPlanNum).ToList();
		}

		public static List<DbRepeatCharge> GetRepeatCharges(long patNum) {
			return patNum<=0 ? new List<DbRepeatCharge>() : ApiRows.List(new RepeatChargeFilter { PatNum=patNum }).OrderBy(x => x.RepeatChargeNum).ToList();
		}

		///<summary>Null when there is none.</summary>
		public static DbPayPlan? GetPayPlan(long payPlanNum) {
			return ApiRows.Get<DbPayPlan>(payPlanNum);
		}

		///<summary>In the order of their numbers, each once.</summary>
		public static List<DbPayPlan> GetPayPlans(IEnumerable<long> enumerablePayPlanNums) {
			return ApiRows.GetMany<DbPayPlan>(ToKeys(enumerablePayPlanNums));
		}

		///<summary>Of these patients, and those that the guarantor pays, also for somebody in another family.</summary>
		public static List<DbPayPlan> GetPayPlansOf(IEnumerable<long> enumerablePatNums,long guarantor) {
			List<DbPayPlan> listPayPlans=ApiRows.List(new PayPlanFilter { PatNums=ToKeys(enumerablePatNums) });
			if(guarantor>0) {
				listPayPlans.AddRange(ApiRows.List(new PayPlanFilter { Guarantor=guarantor }));
			}
			return listPayPlans.GroupBy(x => x.PayPlanNum).Select(x => x.First()).OrderBy(x => x.PayPlanNum).ToList();
		}

		///<summary>Null when there is none.</summary>
		public static DbAdjustment? GetAdjustment(long adjNum) {
			return adjNum<=0 ? null : ApiRows.Get<DbAdjustment>(adjNum);
		}

		public static List<DbAdjustment> GetAdjustmentsOfPatients(IEnumerable<long> enumerablePatNums) {
			return ApiRows.List(new AdjustmentFilter { PatNums=ToKeys(enumerablePatNums) }).OrderBy(x => x.AdjNum).ToList();
		}

		///<summary>In the order of their numbers, each once.</summary>
		public static List<DbAdjustment> GetAdjustments(IEnumerable<long> enumerableAdjNums) {
			return ApiRows.GetMany<DbAdjustment>(ToKeys(enumerableAdjNums));
		}

		///<summary>By their dates.</summary>
		public static List<DbAdjustment> GetAdjustmentsOfProcedures(IEnumerable<long> enumerableProcNums) {
			return ListAdjustments(new AdjustmentFilter { ProcNums=ToKeys(enumerableProcNums) });
		}

		///<summary>By their dates.</summary>
		public static List<DbAdjustment> GetAdjustmentsOfPatient(long patNum) {
			return patNum<=0 ? new List<DbAdjustment>() : ListAdjustments(new AdjustmentFilter { PatNum=patNum });
		}

		private static List<DbPaySplit> ListPaySplits(PaySplitFilter paySplitFilter) {
			return ApiRows.List(paySplitFilter).OrderBy(x => x.SplitNum).ToList();
		}

		private static List<DbAdjustment> ListAdjustments(AdjustmentFilter adjustmentFilter) {
			return ApiRows.List(adjustmentFilter).OrderBy(x => x.AdjDate).ThenBy(x => x.AdjNum).ToList();
		}

		private static List<long> ToKeys(IEnumerable<long> enumerableNums) {
			return enumerableNums.Where(x => x>0).Distinct().ToList();
		}
	}
}
