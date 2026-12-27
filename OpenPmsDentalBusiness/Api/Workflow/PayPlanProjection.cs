// PAYPLAN-PROJ (docs/specs/payplan-projection.md; the specification OpenPMS-Dental-API 77a8e5c and 34d34bb): a dynamic payment plan's charges to
// come, as the OpenPMS API's PayPlanCharges run will issue them (listProjectedPayPlanCharges), for the dynamic payment plan window. The answer is
// untrusted: it is checked whole and refused as an invalid answer, never shown in part. When the schedule cannot be read, the window shows the
// charges already made and the note this file words (OS-BILLING's style); there is no fallback to the program's own calculation for a saved plan.
// The log gets the operation, the plan's number and the status, never patient data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>Whether a plan's charges to come were read, and why not.</summary>
	public enum PayPlanProjectionState {
		Read,
		NoAddress,
		NotServed,
		Unavailable,
		NotFound,
		Failed,
	}

	///<summary>A dynamic plan's charges to come as the API projects them (Read), or why they could not be read with the note the window shows.</summary>
	public sealed class PayPlanProjection {
		private PayPlanProjection(PayPlanProjectionState state,List<PayPlanCharge> listCharges,string note) {
			State=state;
			ListCharges=listCharges;
			Note=note;
		}

		public PayPlanProjectionState State { get; }
		///<summary>The charges to come (none unless Read), each a PayPlanCharge of the plan with no PayPlanChargeNum.</summary>
		public List<PayPlanCharge> ListCharges { get; }
		///<summary>What the window says in place of the charges to come ("" when Read).</summary>
		public string Note { get; }

		public bool IsRead {
			get {
				return State==PayPlanProjectionState.Read;
			}
		}

		public static PayPlanProjection MakeRead(List<PayPlanCharge> listCharges) {
			return new PayPlanProjection(PayPlanProjectionState.Read,listCharges,"");
		}

		public static PayPlanProjection MakeNotRead(PayPlanProjectionState state,string note) {
			return new PayPlanProjection(state,new List<PayPlanCharge>(),note);
		}
	}

	public static class PayPlanProjections {
		///<summary>At most this many charges are taken (the program's own ceiling for one plan, PayPlanEdit.GetListExpectedCharges).</summary>
		public const int MaxCharges=2000;
		///<summary>A charge's principal or interest beyond plus or minus this is refused.</summary>
		public const decimal MaxAmount=100000000m;
		private const string OnlyMade=" Only the charges already made are listed.";

		#region Reading
		///<summary>The plan's charges to come from the API (listProjectedPayPlanCharges), or why not: never throws ApiException.</summary>
		public static PayPlanProjection Read(BillingChargesClient billingChargesClient,OpenPmsDentalBusiness.PayPlan payPlan) {
			try {
				PayPlanChargeList payPlanChargeList=billingChargesClient.ListProjectedPayPlanCharges(payPlan.PayPlanNum);
				List<PayPlanCharge> listCharges=ToPayPlanCharges(payPlanChargeList,payPlan);
				ApiLog.Write("PAYPLAN-PROJ: payment plan "+payPlan.PayPlanNum.ToString(CultureInfo.InvariantCulture)+": "
					+listCharges.Count.ToString(CultureInfo.InvariantCulture)+" charge(s) to come read.");
				return PayPlanProjection.MakeRead(listCharges);
			}
			catch(ApiException ex) {
				ApiLog.Write("PAYPLAN-PROJ: payment plan "+payPlan.PayPlanNum.ToString(CultureInfo.InvariantCulture)+": "+ex.ToLogLine());
				return FromException(ex,billingChargesClient.Address);
			}
		}

		///<summary>What the window says when the computer has no OpenPMS API address.</summary>
		public static PayPlanProjection MakeNoAddress() {
			return PayPlanProjection.MakeNotRead(PayPlanProjectionState.NoAddress,
				"The charges to come cannot be shown: this computer has no OpenPMS API address."+OnlyMade);
		}

		///<summary>Why the schedule could not be read, in staff words.</summary>
		public static PayPlanProjection FromException(ApiException ex,string address) {
			if(ex is BillingChargesNotServedException) {
				return PayPlanProjection.MakeNotRead(PayPlanProjectionState.NotServed,
					"The charges to come cannot be shown: the OpenPMS API at "+address+" does not show payment plan schedules yet."+OnlyMade);
			}
			if(ex is ApiUnavailableException) {
				return PayPlanProjection.MakeNotRead(PayPlanProjectionState.Unavailable,
					ex.GetNoAnswerText("The charges to come cannot be shown right now: the OpenPMS API at "+address+" is not answering."+OnlyMade.TrimEnd('.')
					+"; reopen the plan when it is back."));
			}
			if(ex.Status==404) {
				return PayPlanProjection.MakeNotRead(PayPlanProjectionState.NotFound,
					"The charges to come cannot be shown: the OpenPMS API has no schedule for this plan."+OnlyMade);
			}
			string reason=(ex.Message??"").Trim().TrimEnd('.');
			if(ex is ApiConfigurationException) {
				reason="the OpenPMS API cannot be used from this computer: "+reason;
			}
			if(reason=="") {
				reason="the OpenPMS API did not answer as expected";
			}
			return PayPlanProjection.MakeNotRead(PayPlanProjectionState.Failed,"The charges to come cannot be shown right now: "+reason+"."+OnlyMade);
		}
		#endregion Reading

		#region The answer
		///<summary>The answer's charges as PayPlanCharges of the plan, checked whole: a Next link, more than MaxCharges, a charge with no date or one
		///before 1880, an amount missing or beyond MaxAmount, a ChargeType other than Debit, a LinkType the program does not know, a down payment, or
		///another plan's number refuses the answer (ApiException invalid_answer). The patient and guarantor are the plan's.</summary>
		public static List<PayPlanCharge> ToPayPlanCharges(PayPlanChargeList payPlanChargeList,OpenPmsDentalBusiness.PayPlan payPlan) {
			if(!string.IsNullOrEmpty(payPlanChargeList.Next)) {
				throw Invalid("is in pages");
			}
			List<ApiPayPlanCharge> listItems=payPlanChargeList.Items??new List<ApiPayPlanCharge>();
			if(listItems.Count>MaxCharges) {
				throw Invalid("has more than "+MaxCharges.ToString(CultureInfo.InvariantCulture)+" charges");
			}
			List<PayPlanCharge> listCharges=new List<PayPlanCharge>();
			foreach(ApiPayPlanCharge? apiPayPlanCharge in listItems) {
				if(apiPayPlanCharge==null) {
					throw Invalid("has an empty charge");
				}
				if(apiPayPlanCharge.ChargeDate==null) {
					throw Invalid("has a charge with no date");
				}
				DateTime dateCharge=apiPayPlanCharge.ChargeDate.Value.ToDateTime(TimeOnly.MinValue);
				if(dateCharge.Year<1880) {
					throw Invalid("has a charge dated before 1880");
				}
				if(apiPayPlanCharge.Principal==null || apiPayPlanCharge.Interest==null || Math.Abs(apiPayPlanCharge.Principal.Value)>MaxAmount
					|| Math.Abs(apiPayPlanCharge.Interest.Value)>MaxAmount)
				{
					throw Invalid("has a charge whose amount the program does not take");
				}
				if(apiPayPlanCharge.ChargeType!=null && apiPayPlanCharge.ChargeType!=nameof(PayPlanChargeType.Debit)) {
					throw Invalid("has a charge that is not a debit");
				}
				if(apiPayPlanCharge.IsDownPayment==true) {
					throw Invalid("has a down payment");
				}
				if(apiPayPlanCharge.PayPlanNum!=null && apiPayPlanCharge.PayPlanNum!=payPlan.PayPlanNum) {
					throw Invalid("has another plan's charge");
				}
				listCharges.Add(new PayPlanCharge {
					PayPlanNum=payPlan.PayPlanNum,
					Guarantor=payPlan.Guarantor,
					PatNum=payPlan.PatNum,
					ChargeDate=dateCharge,
					Principal=(double)apiPayPlanCharge.Principal.Value,
					Interest=(double)apiPayPlanCharge.Interest.Value,
					Note="",
					ProvNum=Math.Max(0,apiPayPlanCharge.ProvNum??0),
					ClinicNum=Math.Max(0,apiPayPlanCharge.ClinicNum??0),
					ChargeType=PayPlanChargeType.Debit,
					ProcNum=Math.Max(0,apiPayPlanCharge.ProcNum??0),
					FKey=Math.Max(0,apiPayPlanCharge.FKey??0),
					LinkType=GetLinkType(apiPayPlanCharge.LinkType),
					IsOffset=apiPayPlanCharge.IsOffset??false,
					IsDownPayment=false,
				});
			}
			return listCharges;
		}

		///<summary>The program's PayPlanLinkType of the answer's name (None when there is none); any other name refuses the answer.</summary>
		public static PayPlanLinkType GetLinkType(string? linkType) {
			if(linkType==null) {
				return PayPlanLinkType.None;
			}
			foreach(PayPlanLinkType payPlanLinkType in Enum.GetValues<PayPlanLinkType>()) {
				if(string.Equals(payPlanLinkType.ToString(),linkType,StringComparison.Ordinal)) {
					return payPlanLinkType;
				}
			}
			throw Invalid("has a charge linked to something the program does not know");
		}

		private static ApiException Invalid(string what) {
			return new ApiException(ApiOperations.ListProjectedPayPlanCharges.OperationId,200,"invalid_answer","",
				"the OpenPMS API's schedule for this plan "+what);
		}
		#endregion The answer

		#region The window's rows
		///<summary>The window's charges: those in the database (the down payment and the charges made) and the charges to come, less any to come on the
		///date of a charge already made that is not the down payment (as the program's calculation left them out).</summary>
		public static List<PayPlanCharge> Combine(List<PayPlanCharge> listChargesDb,List<PayPlanCharge> listChargesToCome) {
			List<PayPlanCharge> listCharges=new List<PayPlanCharge>(listChargesDb);
			HashSet<DateTime> hashSetDatesMade=new HashSet<DateTime>(listChargesDb.Where(x => !x.IsDownPayment).Select(x => x.ChargeDate.Date));
			listCharges.AddRange(listChargesToCome.Where(x => !hashSetDatesMade.Contains(x.ChargeDate.Date)));
			return listCharges;
		}

		///<summary>Whether the terms the window shows are the plan's saved terms (the API projects only those): the same frequency, option for planned
		///treatment and dates, and amounts within half a cent (the window shows them to the cent).</summary>
		public static bool AreTermsSaved(PayPlanTerms payPlanTermsShown,PayPlanTerms payPlanTermsSaved) {
			if(payPlanTermsShown.Frequency!=payPlanTermsSaved.Frequency
				|| payPlanTermsShown.DynamicPayPlanTPOption!=payPlanTermsSaved.DynamicPayPlanTPOption
				|| payPlanTermsShown.DateFirstPayment.Date!=payPlanTermsSaved.DateFirstPayment.Date)
			{
				return false;
			}
			bool isInterestStartShown=payPlanTermsShown.DateInterestStart.Year>=1880;
			bool isInterestStartSaved=payPlanTermsSaved.DateInterestStart.Year>=1880;
			if(isInterestStartShown!=isInterestStartSaved
				|| (isInterestStartShown && payPlanTermsShown.DateInterestStart.Date!=payPlanTermsSaved.DateInterestStart.Date))
			{
				return false;
			}
			return Math.Abs(payPlanTermsShown.APR-payPlanTermsSaved.APR)<0.0000001
				&& Math.Abs(payPlanTermsShown.PeriodPayment-payPlanTermsSaved.PeriodPayment)<0.005m
				&& Math.Abs(payPlanTermsShown.PrincipalAmount-payPlanTermsSaved.PrincipalAmount)<0.005
				&& Math.Abs(payPlanTermsShown.DownPayment-payPlanTermsSaved.DownPayment)<0.005;
		}
		#endregion The window's rows
	}
}
