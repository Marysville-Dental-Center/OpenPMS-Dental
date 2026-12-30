// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md, "Add Charge on a dynamic plan"): the next charge of a dynamic payment plan was added, and no answer came: what staff read before Add Charge offers
// a charge again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;

	public sealed class PayPlanChargeUnanswered {
		private const string LAN="FormPayPlanDynamic";
		private readonly ApiSession _apiSession;
		private readonly ApiKeptSave _apiKeptSave;
		public DateTime ChargeDate { get; }
		///<summary>0: it is not there.</summary>
		public long PayPlanChargeNum { get; }
		public bool IsThere => PayPlanChargeNum!=0;

		internal PayPlanChargeUnanswered(ApiSession apiSession,ApiKeptSave apiKeptSave,DateTime chargeDate,long payPlanChargeNum) {
			_apiSession=apiSession;
			_apiKeptSave=apiKeptSave;
			ChargeDate=chargeDate;
			PayPlanChargeNum=payPlanChargeNum;
		}

		///<summary>The charge that is typed in now goes with the key of the one that is not there: should that one still arrive, there is only one of them.</summary>
		public void Keep(PayPlanCharge payPlanCharge) {
			_apiSession.KeptSaves.Keep(payPlanCharge,_apiKeptSave);
		}

		///<summary>dateNext: of the charge that the window would offer. Null: the window does not show the stored one yet, so it can't say which is next, and staff press Add Charge once more. Else a question.</summary>
		public string GetText(DateTime? dateNext) {
			string text=string.Format(G("The charge of {0} got no answer."),ChargeDate.ToShortDateString())+" ";
			if(!IsThere) {
				return text+G("It is not there now. Enter it again? Should the first one still arrive, there is only one of them.");
			}
			text+=G("It is there now.")+" ";
			return text+(dateNext==null ? G("The plan is read again. To add the next charge too, press Add Charge once more.")
				: string.Format(G("Add the next one too, the charge of {0}?"),dateNext.Value.ToShortDateString()));
		}

		private static string G(string text) {
			return Lans.g(LAN,text);
		}
	}
}
