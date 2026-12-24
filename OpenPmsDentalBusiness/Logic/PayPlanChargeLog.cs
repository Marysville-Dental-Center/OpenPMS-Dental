// The Audit Trail's lines of a payment plan's charge (bug 71 of docs/specs/api-ledger.md): which plan, which charge, and what became of it. One line for each charge, in the same words as the OpenPMS
// API writes, from every window that adds, changes, zeroes or deletes one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenPmsDentalBusiness {
	public static class PayPlanChargeLog {
		public static string GetAdded(PayPlanCharge payPlanCharge) {
			return GetStart(payPlanCharge)+"added, principal "+ToText(payPlanCharge.Principal)+", interest "+ToText(payPlanCharge.Interest)+".";
		}

		public static string GetDeleted(PayPlanCharge payPlanCharge) {
			return GetStart(payPlanCharge)+"deleted, principal "+ToText(payPlanCharge.Principal)+", interest "+ToText(payPlanCharge.Interest)+".";
		}

		///<summary>payPlanChargeOld: the charge as it was.</summary>
		public static string GetZeroed(PayPlanCharge payPlanChargeOld) {
			return GetStart(payPlanChargeOld)+"principal and interest zeroed out, from "+ToText(payPlanChargeOld.Principal)+" and "+ToText(payPlanChargeOld.Interest)+".";
		}

		///<summary>payPlanChargeOld: the charge as it was, whose date names it. listChanges: the names of the fields that changed, as Edit Payment Plan Charge gives them.</summary>
		public static string GetChanged(PayPlanCharge payPlanChargeOld,List<string> listChanges) {
			return GetStart(payPlanChargeOld)+PayPlans.GetChangeLog(listChanges);
		}

		///<summary>Under the charge's own patient, with the plan as the line's key. With the ledger saved through the OpenPMS API the API writes it.</summary>
		public static void MakeEntry(PayPlanCharge payPlanCharge,string logText) {
			if(Api.Ledger.LedgerCalls.IsOn()) {
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.PayPlanChargeEdit,payPlanCharge.PatNum,logText,payPlanCharge.PayPlanNum,DateTime.MinValue);
		}

		private static string GetStart(PayPlanCharge payPlanCharge) {
			return RecordReferenceText.Capitalize(RecordReferenceText.Of(RecordKind.PayPlan,payPlanCharge.PayPlanNum))+", charge of "+payPlanCharge.ChargeDate.ToShortDateString()+": ";
		}

		private static string ToText(double amount) {
			return Math.Round((decimal)amount,2,MidpointRounding.AwayFromZero).ToString("0.00",CultureInfo.InvariantCulture);
		}
	}
}
