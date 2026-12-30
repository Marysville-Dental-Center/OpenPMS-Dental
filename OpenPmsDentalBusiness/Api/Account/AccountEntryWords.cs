// READS-RD6 (docs/port-notes/READS-RD6.md, section 3): the words of the account's rows, from the facts as getAccountModule names them. AccountModules.GetAccount gives the facts that it read from the
// database, AccountModuleTables those of the answer, so that a row says the same either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.AccountArea {
	///<summary>Stateless. The translations keep the class names that they are stored under.</summary>
	public static class AccountEntryWords {
		///<summary>Before the text of a lab fee that stands right under its procedure.</summary>
		public const string LAB_FEE_MARK="^ ^ ";
		private const string LAN_CONTROL="ContrAccount";
		private const string LAN_MODULE="AccountModule";
		private const string NEW_LINE="\r\n";

		#region Colors
		///<summary>The color's place in the definitions of AccountColors.</summary>
		public enum EnumColor {
			Adjustment=1,
			Payment=3,
			Claim=4,
			Statement=5,
			PayPlan=6,
			InsPayment=7,
			ClaimReceived=8,
		}

		public static string GetColorText(EnumColor enumColor) {
			return ToText(Defs.GetDefsForCategory(DefCat.AccountColors)[(int)enumColor].ItemColor);
		}

		///<summary>A missed and a canceled appointment's procedures have their own colors.</summary>
		public static string GetColorTextProcedure(string procCode) {
			string itemName=procCode=="D9986" ? "Broken Appointment Procedure" : procCode=="D9987" ? "Canceled Appointment Procedure" : "Default";
			return ToText(Defs.GetDefByExactName(DefCat.AccountColors,itemName).ItemColor);
		}

		private static string ToText(Color color) {
			return color.ToArgb().ToString();
		}
		#endregion Colors

		///<summary>Without the mark of a lab fee. Its Breakdown is shown when it is there.</summary>
		public static string GetProcedure(AccountEntryProcedure procedure) {
			string text=Procedures.ConvertProcToString(procedure.CodeNum,Tooth.SurfMarkLingualClassV(procedure.Surf??"",procedure.IsLingualClassV==true),procedure.ToothNum??"",true)+" ";
			if(procedure.IsMedical==true) {
				text+=Lans.g(LAN_CONTROL,"(medical)")+" ";
			}
			if(!string.IsNullOrEmpty(procedure.ToothRange)) {
				text+=" #"+Tooth.DisplayRange(procedure.ToothRange);
			}
			if(procedure.NoBillIns==true) {
				text+=" "+Lans.g(LAN_CONTROL,"(No Bill Ins)");
			}
			if(procedure.IsInProcess==true) {
				text+=" "+Lans.g(LAN_CONTROL,"(In Process)");
			}
			else if(procedure.IsUnsent==true) {
				text+=" "+Lans.g(LAN_CONTROL,"(unsent)");
			}
			string textBreakdown=procedure.Breakdown==null ? "" : GetBreakdown(procedure.Breakdown);
			if(textBreakdown!="") {
				text+=NEW_LINE+textBreakdown;
			}
			if(!string.IsNullOrEmpty(procedure.BillingNote)) {
				text+=NEW_LINE+procedure.BillingNote;
			}
			return text;
		}

		private static string GetBreakdown(AccountEntryProcedureBreakdown breakdown) {
			List<string> listParts=new List<string>();
			if(breakdown.PatPaid>0) {
				listParts.Add(Lans.g(LAN_MODULE,"Pat Paid: ")+breakdown.PatPaid.ToString("c"));
			}
			if(breakdown.Adjustments!=0) {
				listParts.Add(Lans.g(LAN_MODULE,"Adj: ")+breakdown.Adjustments.ToString("c"));
			}
			if(breakdown.InsPaid>0 || breakdown.WriteOff>0) {
				listParts.Add(Lans.g(LAN_MODULE,"Ins Paid: ")+breakdown.InsPaid.ToString("c"));
			}
			if(breakdown.WriteOff>0) {
				listParts.Add(GetWriteOffName(LAN_MODULE)+": "+breakdown.WriteOff.ToString("c"));
			}
			if(breakdown.InsEst>0) {
				listParts.Add(Lans.g(LAN_MODULE,"Ins Est: ")+breakdown.InsEst.ToString("c"));
			}
			if(breakdown.PatPortion>0 && !breakdown.IsCapitation) {//with the write-off of a capitation plan the patient's portion would be wrong
				listParts.Add(Lans.g(LAN_MODULE,"Pat Port: ")+breakdown.PatPortion.ToString("c"));
			}
			return string.Join(", ",listParts);
		}

		///<summary>isWithPatPaid: what was paid on it is shown, which is for an adjustment that belongs to no procedure.</summary>
		public static string GetAdjustment(AccountEntryAdjustment adjustment,bool isWithPatPaid,bool isWithNote) {
			string text=Defs.GetName(DefCat.AdjTypes,adjustment.AdjType);
			if(isWithPatPaid && (adjustment.PatPaid??0)!=0) {
				text+=NEW_LINE+Lans.g(LAN_MODULE,"Pat Paid: ")+adjustment.PatPaid!.Value.ToString("c");
			}
			if(isWithNote && !string.IsNullOrEmpty(adjustment.AdjNote)) {
				text+=NEW_LINE+adjustment.AdjNote;
			}
			return text;
		}

		///<summary>Whether a row has only a part of the payment, to the cent: what the database adds up of several parts can be off by its rounding (55.10 and 142.20 make 197.29999999999998).</summary>
		public static bool IsSplit(decimal amountPayment,decimal amountRow) {
			return Math.Round(amountPayment-amountRow,2)!=0;
		}

		///<summary>amount: what the row has of the payment. namePayer: who paid, when it is not the patient of the row; otherwise blank.</summary>
		public static string GetPayment(AccountEntryPayment payment,decimal amount,string? namePayer,bool isWithNote) {
			bool isTransfer=(payment.PayType??0)==0;
			string text="";
			if(!isTransfer) {//a transfer has only its note
				text=Defs.GetName(DefCat.PaymentTypes,payment.PayType!.Value);
				if(!string.IsNullOrEmpty(payment.CheckNum)) {
					text+=" #"+payment.CheckNum;
				}
				text+=" "+payment.PayAmt.ToString("c");
				if(!string.IsNullOrEmpty(namePayer)) {//none: the payer is no longer in the database
					text+=" ("+Lans.g(LAN_CONTROL,"Paid by ")+namePayer+")";
				}
				if(IsSplit(payment.PayAmt,amount)) {
					text+=" "+(payment.IsToOtherFamily==true ? Lans.g(LAN_CONTROL,"(split to another family)") : Lans.g(LAN_CONTROL,"(split)"));
				}
				if((payment.UnearnedType??0)!=0) {
					text+=" - "+Defs.GetName(DefCat.PaySplitUnearnedType,payment.UnearnedType!.Value);
				}
			}
			if(isWithNote && !string.IsNullOrEmpty(payment.PayNote)) {
				text+=(isTransfer ? "" : NEW_LINE)+payment.PayNote;
			}
			if(PrefC.GetBool(PrefName.AccountShowPaymentNums)) {
				text+=NEW_LINE+Lans.g(LAN_MODULE,"Payment Number: ")+payment.PayNum.ToString();
			}
			if((payment.PayPlanNum??0)!=0 && payment.IsToOtherFamily!=true) {
				text+=" "+Lans.g(LAN_CONTROL,"(Attached to payment plan)");
			}
			return text;
		}

		public static string GetClaim(AccountEntryClaim claim,string carrierName) {
			string text="";
			switch(claim.ClaimType) {
				case "P":
					text=Lans.g(LAN_CONTROL,"Pri")+" ";
					break;
				case "S":
					text=Lans.g(LAN_CONTROL,"Sec")+" ";
					break;
				case "Cap":
					text=Lans.g(LAN_CONTROL,"Cap")+" ";
					break;
			}
			text+=Lans.g(LAN_CONTROL,"Claim")+" "+claim.ClaimFee.ToString("c")+" "+carrierName;
			switch(claim.ClaimStatus) {
				case "R":
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"Received")+" "+(claim.DateReceived==null ? Lans.g(LAN_CONTROL,"(no date)") : ApiMaintenance.FromDate(claim.DateReceived).ToShortDateString());
					break;
				case "U":
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"Unsent");
					break;
				case "H":
					text+=NEW_LINE+Lans.g(LAN_CONTROL,ClaimReceiveRelated.HOLD_UNTIL_PRIOR_RECEIVED);//26.1 text (M2-CLAIMRCV)
					break;
				case "W":
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"Waiting to Send");
					break;
				case "S":
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"Sent");
					break;
				case "I":
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"Hold for In Process");
					break;
			}
			if(PrefC.GetBool(PrefName.AccountShowPaymentNums)) {
				//CHART-PATNUM (patient-number-shown.md; owner, 2026-12-19): the claim's number under it, as a payment's, with the same setting
				text+=NEW_LINE+Lans.g(LAN_MODULE,"Claim Number: ")+claim.ClaimNum.ToString();
			}
			if((claim.LabFees??0)>0) {
				text+=NEW_LINE+Lans.g(LAN_CONTROL,"Lab Fees")+" "+claim.LabFees!.Value.ToString("c");
			}
			bool isCapitation=claim.ClaimType=="Cap";
			bool isWithEstimate=!PrefC.GetBool(PrefName.BalancesDontSubtractIns) && (claim.ClaimStatus=="W" || claim.ClaimStatus=="S") && !isCapitation;
			decimal insPayEst=claim.InsPayEst??0;
			decimal insPayAmt=claim.InsPayAmt??0;
			if(isWithEstimate) {
				if(insPayAmt!=0 && insPayEst-insPayAmt>=0) {//show additional info on resubmits
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"Remaining Est. Payment Pending:")+" "+(insPayEst-insPayAmt).ToString("c");
				}
				else {
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"Estimated Payment Pending:")+" "+insPayEst.ToString("c");
				}
			}
			if(!isCapitation) {
				if(insPayAmt!=0) {
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"Payment:")+" "+insPayAmt.ToString("c");
				}
				else if(claim.ClaimStatus=="R") {
					text+=NEW_LINE+Lans.g(LAN_CONTROL,"NO PAYMENT");
				}
			}
			if((claim.WriteOff??0)!=0) {
				text+=NEW_LINE+GetWriteOffName(LAN_CONTROL)+": "+claim.WriteOff!.Value.ToString("c");
			}
			if((claim.DedApplied??0)!=0) {
				text+=NEW_LINE+Lans.g(LAN_CONTROL,"Deductible Applied:")+" "+claim.DedApplied!.Value.ToString("c");
			}
			if(isWithEstimate) {
				text+=NEW_LINE+Lans.g(LAN_CONTROL,"Est. Patient Portion:")+" "+(claim.PatPortion??0).ToString("c");
			}
			if(!string.IsNullOrEmpty(claim.ReasonUnderPaid)) {
				text+=NEW_LINE+claim.ReasonUnderPaid;
			}
			return text;
		}

		///<summary>IsNotFinalized is said to the staff only: a statement passes it as false.</summary>
		public static string GetInsPayment(AccountEntryInsPayment insPayment) {
			string text;
			if(insPayment.Overpaid!=null) {
				text=Lans.g(LAN_MODULE,insPayment.Overpaid<0 ? "Insurance Overpayment" : "Insurance Underpayment")+": "+((double)insPayment.Overpaid.Value).ToStringNetFx("f");
			}
			else {
				bool isInPayPlan=(insPayment.PayPlanNum??0)!=0;
				decimal writeOff=insPayment.WriteOff??0;
				text=Lans.g(LAN_MODULE,"Insurance Payment for Claim")+" "+ApiMaintenance.FromDate(insPayment.ProcDate).ToShortDateString();
				if(isInPayPlan) {
					text+=NEW_LINE+"("+Lans.g(LAN_MODULE,"Payments Tracked in Payment Plan")+")";
				}
				if(isInPayPlan || writeOff!=0) {
					text+=NEW_LINE+Lans.g(LAN_MODULE,"Payment")+": "+(insPayment.InsPayAmt??0).ToString("c");
				}
				if(writeOff!=0) {
					text+=NEW_LINE+GetWriteOffName(LAN_MODULE)+": "+writeOff.ToString("c");
				}
			}
			if(insPayment.IsNotFinalized==true) {
				//Not all claim payments have been finalized and are not yet attached to claim payments (checks).
				//Indicate to the user that they need to finalize this payment before reports will be accurate.
				text+=NEW_LINE+Lans.g(LAN_MODULE,"PAYMENT NEEDS TO BE FINALIZED");
			}
			return text;
		}

		///<summary>A whole payment plan, as one credit. carrierName: of an insurance payment plan; null for a patient's.</summary>
		public static string GetPayPlan(string? carrierName) {
			return carrierName==null ? Lans.g(LAN_CONTROL,"Payment Plan") : GetExpectedPayments(carrierName);
		}

		///<summary>A charge or a credit of a payment plan.</summary>
		public static string GetPayPlanCharge(string? note,string? carrierName) {
			return carrierName==null ? note??"" : GetExpectedPayments(carrierName);
		}

		private static string GetExpectedPayments(string carrierName) {
			return Lans.g(LAN_CONTROL,"Expected payments from ")+carrierName;
		}

		///<summary>The row's kind, as it stands in the column of the codes.</summary>
		public static string GetPayPlanChargeKind(PayPlanChargeType payPlanChargeType) {
			return Lans.g(LAN_MODULE,"PayPln:")+" "+payPlanChargeType.GetDescription();
		}

		public static string GetStatement(AccountEntryStatement statement) {
			string text=statement.IsInvoice==true ? Lans.g(LAN_CONTROL,"Invoice")+" #"+statement.StatementNum.ToString() : Lans.g(LAN_CONTROL,"Statement");
			text+="-"+Lans.g("enumStatementMode",statement.Mode);
			if(statement.IsSent!=true) {
				text+=" "+Lans.g(LAN_CONTROL,"(unsent)");
			}
			return text;
		}

		private static string GetWriteOffName(string classType) {
			string name=PrefC.GetString(PrefName.InsWriteoffDescript);
			return name=="" ? Lans.g(classType,"Writeoff") : name;
		}
	}
}
