// Putting payments on a deposit (BUGS-LEDGER; docs/specs/api-ledger.md, 4.25): only the deposit's number is written, never a payment's other columns, which may be older here than in the
// database; what another user changed is found before anything is written; an insurance payment that is refused leaves the deposit as it is, to go on with.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>What DepositPayments.Attach did.</summary>
	public sealed class DepositAttachResult {
		public List<long> ListPayNums { get; }=new List<long>();
		public List<long> ListClaimPaymentNums { get; }=new List<long>();
		///<summary>What was not attached and why, for staff; "" when everything was.</summary>
		public string Error { get; internal set; }="";
	}

	public static class DepositPayments {
		///<summary>Whether the payments are still what the window shows: "" or what to tell staff. The deposit's amount is the sum of what is shown.</summary>
		public static string GetChangedMeanwhile(List<Payment> listPayments,List<ClaimPayment> listClaimPayments) {
			List<Payment> listPaymentsDb=listPayments.Count==0 ? new List<Payment>() : Payments.GetPayments(listPayments.Select(x => x.PayNum).ToList());
			List<ClaimPayment> listClaimPaymentsDb=listClaimPayments.Count==0 ? new List<ClaimPayment>()
				: ClaimPayments.GetByClaimPaymentNums(listClaimPayments.Select(x => x.ClaimPaymentNum).ToList());
			int count=listPayments.Count(x => !listPaymentsDb.Any(y => y.PayNum==x.PayNum && CompareDouble.IsEqual(y.PayAmt,x.PayAmt)))
				+listClaimPayments.Count(x => !listClaimPaymentsDb.Any(y => y.ClaimPaymentNum==x.ClaimPaymentNum && CompareDouble.IsEqual(y.CheckAmt,x.CheckAmt)));
			if(count==0) {
				return "";
			}
			return count+" "+Lans.g("FormDepositEdit","of these payments was changed or deleted by another user meanwhile. Nothing was saved. Click Refresh, check the deposit, and save again.");
		}

		///<summary>Puts the payments on the deposit, which is stored already: the patients' in one statement, then the insurance payments one by one, ending at the first that is
		///refused. actionAttachClaimPayment is given each insurance payment with the deposit's number on it and throws ApplicationException for a refusal.</summary>
		public static DepositAttachResult Attach(long depositNum,List<Payment> listPayments,List<ClaimPayment> listClaimPayments,Action<ClaimPayment> actionAttachClaimPayment) {
			DepositAttachResult depositAttachResult=new DepositAttachResult();
			Payments.AttachToDeposit(listPayments.Select(x => x.PayNum).ToList(),depositNum);
			foreach(Payment payment in listPayments) {
				payment.DepositNum=depositNum;
				depositAttachResult.ListPayNums.Add(payment.PayNum);
			}
			int countOther=Payments.GetCountAttachedToDeposit(depositAttachResult.ListPayNums,depositNum);
			if(countOther>0) {//put on another deposit in the moment between the check and this
				depositAttachResult.Error=countOther+" "+Lans.g("FormDepositEdit","patient payments are already attached to another deposit")+".";
				return depositAttachResult;
			}
			for(int i=0;i<listClaimPayments.Count;i++) {
				long depositNumOld=listClaimPayments[i].DepositNum;
				listClaimPayments[i].DepositNum=depositNum;
				try {
					actionAttachClaimPayment(listClaimPayments[i]);
				}
				catch(ApplicationException ex) {
					listClaimPayments[i].DepositNum=depositNumOld;
					depositAttachResult.Error=GetRefusedText(listPayments.Count+i,listClaimPayments.Skip(i).ToList(),ex.Message);
					return depositAttachResult;
				}
				depositAttachResult.ListClaimPaymentNums.Add(listClaimPayments[i].ClaimPaymentNum);
			}
			return depositAttachResult;
		}

		private static string GetRefusedText(int countAttached,List<ClaimPayment> listClaimPaymentsNot,string reason) {
			return reason+"\r\n\r\n"+Lans.g("FormDepositEdit","The deposit was saved with")+" "+countAttached+" "+Lans.g("FormDepositEdit","payment(s). Not on it:")+"\r\n"
				+string.Join("\r\n",listClaimPaymentsNot.Select(x => "  "+x.CheckDate.ToShortDateString()+" "+x.CarrierName+" "+x.CheckAmt.ToStringNetFx("c")))+"\r\n"
				+Lans.g("FormDepositEdit","Save again to put them on this deposit, or clear them first.");
		}
	}
}
