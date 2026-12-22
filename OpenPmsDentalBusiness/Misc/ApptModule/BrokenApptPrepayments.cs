// BUGS-APPTS (docs/specs/api-appointments.md, section 9, bug 23): what a missed appointment's non-refundable prepayments pay for. Each
// prepayment is worked out by itself, so nothing is moved twice and the patient's total never changes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary>What a missed appointment takes from one prepayment.</summary>
	public class BrokenApptPrepaymentUse {
		public Procedure ProcedureTp=new Procedure();
		public PaySplit PaySplitPrepaid=new PaySplit();
		///<summary>Moved to the missed appointment's procedure.</summary>
		public double AmtToBroken;
		///<summary>What is left of this prepayment, moved to the patient's unallocated prepayments, because it no longer belongs to its procedure.</summary>
		public double AmtToUnearned;
		///<summary>Splits of the procedure that cancel each other (a prepayment and its reversal). They leave the procedure with this prepayment.</summary>
		public List<PaySplit> ListPaySplitsCancelled=new List<PaySplit>();
	}

	///<summary>Moves the prepayments of an appointment's treatment planned procedures to the procedure charted for missing it (D9986), when
	///treatment plan prepayments are non-refundable.</summary>
	public static class BrokenApptPrepayments {
		///<summary>The splits that are prepayments of these procedures. A payment on a completed procedure is not one: it was earned. A split of a
		///payment plan stays with its plan.</summary>
		public static List<PaySplit> GetForProcs(List<Procedure> listProcedures) {
			Meth.NoCheckMiddleTierRole();
			List<long> listProcNums=listProcedures.FindAll(x => x.ProcStatus!=ProcStat.C).Select(x => x.ProcNum).ToList();
			return PaySplits.GetPaySplitsFromProcs(listProcNums).FindAll(x => x.PayPlanChargeNum==0);
		}

		///<summary>How much prepaid money is left on these procedures.</summary>
		public static double GetTotal(List<Procedure> listProcedures,List<PaySplit> listPaySplits) {
			return Round(Plan(listProcedures,listPaySplits,double.MaxValue).Sum(x => x.AmtToBroken));
		}

		///<summary>Uses the prepayments one after the other, by ProcNum and then by SplitNum, until amtBroken is covered. The prepayments after that
		///stay on their procedures. No database.</summary>
		public static List<BrokenApptPrepaymentUse> Plan(List<Procedure> listProcedures,List<PaySplit> listPaySplits,double amtBroken) {
			List<BrokenApptPrepaymentUse> listUses=new List<BrokenApptPrepaymentUse>();
			double amtLeftToPay=amtBroken==double.MaxValue ? amtBroken : Round(amtBroken);
			foreach(Procedure procedure in listProcedures.OrderBy(x => x.ProcNum)) {
				List<PaySplit> listPaySplitsProc=listPaySplits.FindAll(x => x.ProcNum==procedure.ProcNum).OrderBy(x => x.SplitNum).ToList();
				List<PaySplit> listPaySplitsCancelled=listPaySplitsProc.FindAll(x => x.SplitAmt<0);
				double amtReversed=Round(-listPaySplitsCancelled.Sum(x => x.SplitAmt));//money already given back or moved away from this procedure
				foreach(PaySplit paySplit in listPaySplitsProc.FindAll(x => x.SplitAmt>0)) {
					if(amtLeftToPay<=0) {
						return listUses;
					}
					double amtCancelled=Math.Min(amtReversed,paySplit.SplitAmt);
					amtReversed=Round(amtReversed-amtCancelled);
					double amtAvailable=Round(paySplit.SplitAmt-amtCancelled);
					if(amtAvailable<=0) {
						listPaySplitsCancelled.Add(paySplit);
						continue;
					}
					BrokenApptPrepaymentUse use=new BrokenApptPrepaymentUse();
					use.ProcedureTp=procedure;
					use.PaySplitPrepaid=paySplit;
					use.AmtToBroken=Math.Min(amtLeftToPay,amtAvailable);
					use.AmtToUnearned=Round(amtAvailable-use.AmtToBroken);
					use.ListPaySplitsCancelled=listPaySplitsCancelled;
					listPaySplitsCancelled=new List<PaySplit>();//they leave the procedure once
					listUses.Add(use);
					amtLeftToPay=amtBroken==double.MaxValue ? amtBroken : Round(amtLeftToPay-use.AmtToBroken);
				}
			}
			return listUses;
		}

		///<summary>Moves amtBroken of the prepayments to the missed appointment's procedure, and what is left of each prepayment used to the
		///patient's unallocated prepayments. listPaySplits comes from GetForProcs.</summary>
		public static void Transfer(List<Procedure> listProcedures,List<PaySplit> listPaySplits,Procedure procedureBroken,double amtBroken) {
			Meth.NoCheckMiddleTierRole();//composes remoted methods
			foreach(BrokenApptPrepaymentUse use in Plan(listProcedures,listPaySplits,amtBroken)) {
				foreach(PaySplit paySplitCancelled in use.ListPaySplitsCancelled) {
					paySplitCancelled.ProcNum=0;
					PaySplits.Update(paySplitCancelled);
				}
				Payments.CreateTransferForTpProcs(use.ProcedureTp,new List<PaySplit> { use.PaySplitPrepaid },procedureBroken,use.AmtToBroken);
				if(use.AmtToUnearned<=0) {
					continue;
				}
				//A payment of its own for the rest of this prepayment.
				Payment payment=new Payment();
				payment.PayAmt=0;
				payment.PayDate=DateTime.Today;
				payment.ClinicNum=use.PaySplitPrepaid.ClinicNum;
				payment.PayNote="Automatic transfer from treatment planned procedure prepayment.";
				payment.PatNum=use.PaySplitPrepaid.PatNum;//ultimately where the payment ends up.
				payment.PayType=0;
				Payments.Insert(payment);
				PaymentEdit.IncomeTransferData incomeTransferData=PaymentEdit.IncomeTransferData.CreateTransfer(use.PaySplitPrepaid,payment.PayNum,true,
					use.AmtToUnearned);
				PaySplits.InsertMany(payment.PayNum,incomeTransferData.ListSplitsCur);
				SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,payment.PatNum,"Automatic transfer of funds for treatment plan procedure pre-payments.");
				Signalods.SetInvalid(InvalidType.BillingList);
			}
		}

		private static double Round(double amt) {
			return Math.Round(amt,2,MidpointRounding.AwayFromZero);
		}
	}
}
