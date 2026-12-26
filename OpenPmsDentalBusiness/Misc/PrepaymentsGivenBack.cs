// BUGS-LEDGER-2 (docs/specs/api-ledger.md, section 9, number 89): money that was paid ahead for planned work, and is given back after the work was completed, comes off the work. When a procedure is
// completed, an automatic transfer takes the prepayment out of its hidden unearned type and puts it on the procedure. A void, a refund or a delete of the prepayment goes back to that hidden type,
// which the balance leaves out: without the rows written here the account would say that the work is paid. The rules are worked out without a database (Plan).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>What a void, a refund, a delete or a change of a payment does to one of its splits of money paid ahead.</summary>
	public class PrepaymentChange {
		///<summary>Whose money, with which provider, of which unearned type, and what it is on.</summary>
		public PaySplit PaySplitPrepaid;
		///<summary>As a split of the change has it: below 0 is given back, above 0 is money that comes back (a refund is voided).</summary>
		public double Amt;
		///<summary>The whole split that is given back, when only a part of it is. It finds the work that this money paid.</summary>
		public double AmtWhole;
		///<summary>The day of the payment that is given back, or MinValue when nobody knows which one it is.</summary>
		public DateTime DatePaid;

		public PrepaymentChange(PaySplit paySplitPrepaid,double amt,double amtWhole,DateTime datePaid) {
			PaySplitPrepaid=paySplitPrepaid;
			Amt=amt;
			AmtWhole=Math.Abs(amtWhole);
			DatePaid=datePaid.Date;
		}
	}

	///<summary>What becomes of the money of one automatic transfer.</summary>
	public class PrepaymentReturn {
		///<summary>The split that the automatic transfer had put on the work.</summary>
		public PaySplit PaySplitWork=new PaySplit();
		///<summary>True when it is taken off the work, false when it is put there again.</summary>
		public bool IsTakenOff;
		///<summary>Taken off (or put on) the procedure, above 0. PaySplitWork.ProcNum says which.</summary>
		public double AmtProcedure;
		///<summary>Taken off (or put on) unearned money, above 0: what no longer stood on the procedure, or was never on one.</summary>
		public double AmtUnearned;
		///<summary>Add up to 0.</summary>
		public List<PaySplit> ListPaySplits=new List<PaySplit>();
	}

	public static class PrepaymentsGivenBack {
		///<summary>The note of the transfer that a completed procedure or a missed appointment makes. The OpenPMS API writes the same.</summary>
		public const string NOTE_TRANSFER="Automatic transfer from treatment planned procedure prepayment.";
		///<summary>The note of the transfer that takes it back.</summary>
		public const string NOTE_RETURN="Automatic transfer: money paid ahead for this work was given back.";
		private const string NOTE_AGAIN="Automatic transfer: money paid ahead for this work is there again.";

		#region What is given back
		///<summary>The splits of a void or a return, which has them in the order of the payment's own.</summary>
		public static List<PrepaymentChange> ForVoid(List<PaySplit> listPaySplits,List<PaySplit> listPaySplitsVoid,DateTime datePaid) {
			Meth.NoCheckMiddleTierRole();
			return listPaySplitsVoid.Select((x,i) => new PrepaymentChange(x,x.SplitAmt,i<listPaySplits.Count ? listPaySplits[i].SplitAmt : x.SplitAmt,datePaid)).ToList();
		}

		///<summary>The splits of a payment that is deleted.</summary>
		public static List<PrepaymentChange> ForDelete(List<PaySplit> listPaySplits,DateTime datePaid) {
			Meth.NoCheckMiddleTierRole();
			return listPaySplits.Select(x => new PrepaymentChange(x,-x.SplitAmt,x.SplitAmt,datePaid)).ToList();
		}

		///<summary>A new payment: only what it gives back. New money paid ahead is no matter of this class. datePaid: of the payment that is refunded, MinValue when it isn't known.</summary>
		public static List<PrepaymentChange> ForNew(List<PaySplit> listPaySplits,DateTime datePaid) {
			Meth.NoCheckMiddleTierRole();
			return listPaySplits.FindAll(x => x.SplitAmt<0).Select(x => new PrepaymentChange(x,x.SplitAmt,x.SplitAmt,datePaid)).ToList();
		}

		///<summary>A stored payment that is changed: the difference of each split, for the money that is paid ahead before or after. Another provider for the same money is no difference.</summary>
		public static List<PrepaymentChange> ForEdit(List<PaySplit> listPaySplitsOld,List<PaySplit> listPaySplitsNew,DateTime datePaid,ICollection<long> listTypesHidden) {
			Meth.NoCheckMiddleTierRole();
			List<PrepaymentChange> listChanges=new List<PrepaymentChange>();
			List<PaySplit> listPaySplitsAdded=listPaySplitsNew.FindAll(x => IsLoose(x,listTypesHidden));
			foreach(PaySplit paySplitOld in listPaySplitsOld.FindAll(x => IsLoose(x,listTypesHidden))) {
				PaySplit? paySplitNew=paySplitOld.SplitNum==0 ? null : listPaySplitsAdded.Find(x => x.SplitNum==paySplitOld.SplitNum && x.PatNum==paySplitOld.PatNum && x.UnearnedType==paySplitOld.UnearnedType);
				if(paySplitNew!=null) {
					listPaySplitsAdded.Remove(paySplitNew);
				}
				//More of a refund given back: its own day is not the day the money was paid.
				double amt=Round((paySplitNew?.SplitAmt??0)-paySplitOld.SplitAmt);
				listChanges.Add(new PrepaymentChange(paySplitOld,amt,paySplitOld.SplitAmt,paySplitOld.SplitAmt<0 && amt<0 ? DateTime.MinValue : datePaid));
			}
			listChanges.AddRange(listPaySplitsAdded.Select(x => new PrepaymentChange(x,x.SplitAmt,x.SplitAmt,x.SplitAmt<0 ? DateTime.MinValue : datePaid)));
			//What only went from one split of the patient to another is not given back.
			foreach(PrepaymentChange changeLess in listChanges.FindAll(x => x.Amt<0)) {
				foreach(PrepaymentChange changeMore in listChanges.FindAll(x => x.Amt>0 && x.PaySplitPrepaid.PatNum==changeLess.PaySplitPrepaid.PatNum && x.PaySplitPrepaid.UnearnedType==changeLess.PaySplitPrepaid.UnearnedType)) {
					double amtBoth=Math.Min(-changeLess.Amt,changeMore.Amt);
					changeLess.Amt=Round(changeLess.Amt+amtBoth);
					changeMore.Amt=Round(changeMore.Amt-amtBoth);
				}
			}
			return listChanges.FindAll(x => !CompareDouble.IsZero(x.Amt));
		}

		///<summary>The splits that bring a payment from what is stored to what will be, for GetPlanned.</summary>
		public static List<PaySplit> GetDifference(List<PaySplit> listPaySplitsStored,List<PaySplit> listPaySplitsNew) {
			Meth.NoCheckMiddleTierRole();
			List<PaySplit> listPaySplits=listPaySplitsStored.Select(x => x.Copy()).ToList();
			listPaySplits.ForEach(x => x.SplitAmt*=-1);
			listPaySplits.AddRange(listPaySplitsNew);
			return listPaySplits;
		}
		#endregion What is given back

		#region The rules, without a database
		///<summary>One automatic transfer: the split that took the money out of the hidden type, and the one that put it on the work.</summary>
		private class Transfer {
			public PaySplit PaySplitOut=new PaySplit();
			public PaySplit PaySplitWork=new PaySplit();
			///<summary>Given back already.</summary>
			public double AmtBack;
			///<summary>The part of AmtBack that came off the procedure.</summary>
			public double AmtBackProcedure;
			///<summary>The days on which it was given back.</summary>
			public List<DateTime> ListDatesBack=new List<DateTime>();
			public double AmtLeft { get { return Round(-PaySplitOut.SplitAmt-AmtBack); } }
		}

		///<summary>Money paid ahead that is on nothing, of a type that the balance leaves out.</summary>
		private static bool IsLoose(PaySplit paySplit,ICollection<long> listTypesHidden) {
			return listTypesHidden.Contains(paySplit.UnearnedType) && paySplit.ProcNum==0 && paySplit.AdjNum==0 && paySplit.PayPlanNum==0 && paySplit.PayPlanChargeNum==0;
		}

		///<summary>What has to be written so that the account owes the work again. listPaySplits: every split of the patients concerned, with the change made already, and all the splits of the
		///automatic transfers (listPayNumsTransfers). typeUnearned: where money that is no longer on the procedure comes off; isProvAllowed: whether unearned money may have a provider.</summary>
		public static List<PrepaymentReturn> Plan(List<PrepaymentChange> listChanges,List<PaySplit> listPaySplits,ICollection<long> listPayNumsTransfers,ICollection<long> listTypesHidden,
			long typeUnearned,bool isProvAllowed)
		{
			Meth.NoCheckMiddleTierRole();
			List<PrepaymentReturn> listReturns=new List<PrepaymentReturn>();
			List<Transfer> listTransfers=GetTransfers(listPaySplits,listPayNumsTransfers,listTypesHidden);
			List<PaySplit> listPaySplitsNow=new List<PaySplit>(listPaySplits);
			foreach(PrepaymentChange change in listChanges.FindAll(x => IsLoose(x.PaySplitPrepaid,listTypesHidden))) {
				PaySplit paySplitPrepaid=change.PaySplitPrepaid;
				bool isSameMoney(PaySplit paySplit) => paySplit.PatNum==paySplitPrepaid.PatNum && paySplit.ProvNum==paySplitPrepaid.ProvNum && paySplit.UnearnedType==paySplitPrepaid.UnearnedType;
				bool isTakenOff=change.Amt<0;
				double amtToDo=Round(Math.Abs(change.Amt));
				if(!isTakenOff || change.DatePaid.Year<1880) {
					//Never more than what the hidden type is short of, or has too much of: a prepayment that no work has used yet is given back without touching any work.
					double amtHidden=Round(listPaySplitsNow.FindAll(x => IsLoose(x,listTypesHidden) && isSameMoney(x)).Sum(x => x.SplitAmt));
					amtToDo=Math.Min(amtToDo,Math.Max(0,isTakenOff ? -amtHidden : amtHidden));
				}
				List<Transfer> listTransfersInOrder=listTransfers.FindAll(x => isSameMoney(x.PaySplitOut))
					//Several can't always be told apart. First the one of the same amount (of a refund that is voided: the one that it was given back from), then the work completed last.
					.OrderByDescending(x => isTakenOff || x.ListDatesBack.Contains(change.DatePaid))
					.ThenByDescending(x => CompareDouble.IsEqual(-x.PaySplitOut.SplitAmt,change.AmtWhole) || CompareDouble.IsEqual(-x.PaySplitOut.SplitAmt,Math.Abs(change.Amt)))
					.ThenByDescending(x => x.PaySplitOut.DatePay.Date).ThenByDescending(x => x.PaySplitOut.SplitNum).ToList();
				if(isTakenOff) {
					listTransfersInOrder.RemoveAll(x => x.PaySplitOut.DatePay.Date<change.DatePaid);//made before this money was paid
				}
				foreach(Transfer transfer in listTransfersInOrder) {
					double amt=Math.Min(amtToDo,isTakenOff ? transfer.AmtLeft : transfer.AmtBack);
					if(amt<=0) {
						continue;
					}
					double amtProcedure=0;
					if(transfer.PaySplitWork.ProcNum!=0) {
						double amtOnProcedure=Round(listPaySplitsNow.FindAll(x => x.ProcNum==transfer.PaySplitWork.ProcNum && x.PayPlanNum==0).Sum(x => x.SplitAmt));//what was moved on since is not there
						amtProcedure=Math.Min(amt,Math.Max(0,isTakenOff ? amtOnProcedure : transfer.AmtBackProcedure));
					}
					PrepaymentReturn prepaymentReturn=MakeReturn(transfer,isTakenOff,amt,amtProcedure,typeUnearned,isProvAllowed);
					listReturns.Add(prepaymentReturn);
					listPaySplitsNow.AddRange(prepaymentReturn.ListPaySplits);
					transfer.AmtBack=Round(transfer.AmtBack+(isTakenOff ? amt : -amt));
					transfer.AmtBackProcedure=Round(transfer.AmtBackProcedure+(isTakenOff ? amtProcedure : -amtProcedure));
					amtToDo=Round(amtToDo-amt);
				}
			}
			return listReturns;
		}

		private static List<Transfer> GetTransfers(List<PaySplit> listPaySplits,ICollection<long> listPayNumsTransfers,ICollection<long> listTypesHidden) {
			List<Transfer> listTransfers=new List<Transfer>();
			List<PaySplit> listPaySplitsWork=listPaySplits.FindAll(x => listPayNumsTransfers.Contains(x.PayNum) && x.SplitAmt>0 && !listTypesHidden.Contains(x.UnearnedType)).OrderBy(x => x.SplitNum).ToList();
			foreach(PaySplit paySplitOut in listPaySplits.FindAll(x => listPayNumsTransfers.Contains(x.PayNum) && x.SplitAmt<0 && IsLoose(x,listTypesHidden)).OrderBy(x => x.SplitNum)) {
				PaySplit? paySplitWork=listPaySplitsWork.Find(x => x.PayNum==paySplitOut.PayNum && CompareDouble.IsEqual(x.SplitAmt,-paySplitOut.SplitAmt));
				if(paySplitWork==null) {
					continue;//changed by hand
				}
				listPaySplitsWork.Remove(paySplitWork);
				Transfer transfer=new Transfer { PaySplitOut=paySplitOut,PaySplitWork=paySplitWork };
				//Only from another payment: older versions linked the two splits of a transfer itself by FSplitNum, and that takes nothing back.
				List<PaySplit> listPaySplitsLater=listPaySplits.FindAll(x => x.PayNum!=paySplitOut.PayNum);
				List<PaySplit> listPaySplitsBack=listPaySplitsLater.FindAll(x => x.FSplitNum==paySplitOut.SplitNum);
				transfer.AmtBack=Round(listPaySplitsBack.Sum(x => x.SplitAmt));
				transfer.AmtBackProcedure=paySplitWork.ProcNum==0 ? 0 : Round(-listPaySplitsLater.FindAll(x => x.FSplitNum==paySplitWork.SplitNum && x.ProcNum==paySplitWork.ProcNum).Sum(x => x.SplitAmt));
				transfer.ListDatesBack=listPaySplitsBack.FindAll(x => x.SplitAmt>0).Select(x => x.DatePay.Date).ToList();
				listTransfers.Add(transfer);
			}
			return listTransfers;
		}

		private static PrepaymentReturn MakeReturn(Transfer transfer,bool isTakenOff,double amt,double amtProcedure,long typeUnearned,bool isProvAllowed) {
			PaySplit paySplitWork=transfer.PaySplitWork;
			double amtUnearned=Round(amt-amtProcedure);
			int sign=isTakenOff ? 1 : -1;
			PrepaymentReturn prepaymentReturn=new PrepaymentReturn { PaySplitWork=paySplitWork,IsTakenOff=isTakenOff,AmtProcedure=amtProcedure,AmtUnearned=amtUnearned };
			prepaymentReturn.ListPaySplits.Add(MakeOpposite(transfer.PaySplitOut,sign*amt));
			if(amtProcedure>0) {
				prepaymentReturn.ListPaySplits.Add(MakeOpposite(paySplitWork,-sign*amtProcedure));
			}
			if(amtUnearned>0) {
				PaySplit paySplit=MakeOpposite(paySplitWork,-sign*amtUnearned);
				if(paySplitWork.ProcNum!=0) {
					paySplit.ProcNum=0;
					paySplit.UnearnedType=typeUnearned;
					paySplit.ProvNum=isProvAllowed ? paySplitWork.ProvNum : 0;
				}
				prepaymentReturn.ListPaySplits.Add(paySplit);
			}
			return prepaymentReturn;
		}

		///<summary>FSplitNum, which nothing else uses any more, says which split it takes back.</summary>
		private static PaySplit MakeOpposite(PaySplit paySplit,double amt) {
			return new PaySplit { PatNum=paySplit.PatNum,ProvNum=paySplit.ProvNum,ClinicNum=paySplit.ClinicNum,ProcNum=paySplit.ProcNum,ProcDate=paySplit.ProcDate,UnearnedType=paySplit.UnearnedType,
				SplitAmt=Round(amt),FSplitNum=paySplit.SplitNum };
		}

		private static double Round(double amt) {
			return Math.Round(amt,2,MidpointRounding.AwayFromZero);
		}
		#endregion The rules, without a database

		#region Words
		///<summary>What staff are told: "This money was paid ahead for work that is completed: D2740 of 12/10/2026 will be owed again, $80.00." "" when nothing will be owed again. isDone: afterwards, for
		///a void that could not be asked about. listProcedures and funcGetCode: of the procedures in listReturns.</summary>
		public static string GetSentence(List<PrepaymentReturn> listReturns,List<Procedure> listProcedures,Func<long,string> funcGetCode,bool isDone=false) {
			Meth.NoCheckMiddleTierRole();
			List<PrepaymentReturn> listTakenOff=listReturns.FindAll(x => x.IsTakenOff);
			if(listTakenOff.Count==0) {
				return "";
			}
			List<(string work,string amt)> listWork=new List<(string,string)>();
			foreach(IGrouping<long,PrepaymentReturn> grouping in listTakenOff.FindAll(x => x.AmtProcedure>0).GroupBy(x => x.PaySplitWork.ProcNum)) {
				Procedure? procedure=listProcedures.Find(x => x.ProcNum==grouping.Key);
				string work=procedure==null ? Lans.g(nameof(PrepaymentsGivenBack),"a procedure")
					: funcGetCode(procedure.CodeNum)+" "+Lans.g(nameof(PrepaymentsGivenBack),"of")+" "+procedure.ProcDate.ToShortDateString();
				listWork.Add((work,grouping.Sum(x => x.AmtProcedure).ToStringNetFx("c")));
			}
			double amtUnearned=Round(listTakenOff.Sum(x => x.AmtUnearned));
			string text="";
			if(listWork.Count==1) {
				text=Lans.g(nameof(PrepaymentsGivenBack),"This money was paid ahead for work that is completed:")+" "+listWork[0].work+" "
					+(isDone ? Lans.g(nameof(PrepaymentsGivenBack),"is owed again") : Lans.g(nameof(PrepaymentsGivenBack),"will be owed again"))+", "+listWork[0].amt+".";
			}
			else if(listWork.Count>1) {
				text=Lans.g(nameof(PrepaymentsGivenBack),"This money was paid ahead for work that is completed.")+" "
					+(isDone ? Lans.g(nameof(PrepaymentsGivenBack),"Owed again:") : Lans.g(nameof(PrepaymentsGivenBack),"These will be owed again:"))
					+string.Concat(listWork.Select(x => "\r\n"+x.work+", "+x.amt));
			}
			if(amtUnearned>0) {
				text+=(text=="" ? Lans.g(nameof(PrepaymentsGivenBack),"This money was paid ahead and has been used since.")+" " : listWork.Count>1 ? "\r\n" : " ")+amtUnearned.ToStringNetFx("c")+" "
					+(isDone ? Lans.g(nameof(PrepaymentsGivenBack),"came off the patient's unearned money.") : Lans.g(nameof(PrepaymentsGivenBack),"will come off the patient's unearned money."));
			}
			return text;
		}

		///<summary>The line in the Audit Trail. reason: "payment #12 voided".</summary>
		public static string GetLogText(PrepaymentReturn prepaymentReturn,string reason) {
			Meth.NoCheckMiddleTierRole();
			string unearned="unearned money";
			string from=prepaymentReturn.AmtProcedure>0 ? RecordReferenceText.Of(RecordKind.Procedure,prepaymentReturn.PaySplitWork.ProcNum) : unearned;
			string text="Automatic transfer: "+(prepaymentReturn.AmtProcedure+prepaymentReturn.AmtUnearned).ToStringNetFx("c")+" "+(prepaymentReturn.IsTakenOff ? "taken off " : "put back on ")+from;
			if(prepaymentReturn.AmtProcedure>0 && prepaymentReturn.AmtUnearned>0) {
				text+=", "+prepaymentReturn.AmtUnearned.ToStringNetFx("c")+" of it "+(prepaymentReturn.IsTakenOff ? "from " : "on ")+unearned;
			}
			return text+", because the money paid ahead for it "+(prepaymentReturn.IsTakenOff ? "was given back" : "is there again")+" ("+reason+").";
		}
		#endregion Words

		#region Database
		///<summary>What Write would write once these splits are stored. listPaySplitsAdded: the splits of the void or the refund; of a payment that is deleted or changed, what brings it to its new state.</summary>
		public static List<PrepaymentReturn> GetPlanned(List<PrepaymentChange> listChanges,List<PaySplit> listPaySplitsAdded) {
			Meth.NoCheckMiddleTierRole();
			List<long> listTypesHidden=PaySplits.GetHiddenUnearnedDefNums();
			listChanges=listChanges.FindAll(x => IsLoose(x.PaySplitPrepaid,listTypesHidden) && !CompareDouble.IsZero(x.Amt));
			if(listChanges.Count==0) {
				return new List<PrepaymentReturn>();
			}
			List<long> listPatNums=listChanges.Select(x => x.PaySplitPrepaid.PatNum).Distinct().ToList();
			List<PaySplit> listPaySplits=PaySplits.GetForPats(listPatNums);
			List<long> listPayNums=Payments.GetPayments(listPaySplits.FindAll(x => x.SplitAmt<0 && IsLoose(x,listTypesHidden)).Select(x => x.PayNum).Distinct().ToList())
				.FindAll(x => x.PayType==0 && CompareDouble.IsZero(x.PayAmt) && (x.PayNote??"").StartsWith(NOTE_TRANSFER,StringComparison.Ordinal)).Select(x => x.PayNum).ToList();
			if(listPayNums.Count==0) {
				return new List<PrepaymentReturn>();//the money never left the hidden type
			}
			//The work can be another patient's when somebody has moved it: then that patient's splits too.
			List<long> listPatNumsMore=PaySplits.GetForPayments(listPayNums).Select(x => x.PatNum).Except(listPatNums).ToList();
			if(listPatNumsMore.Count>0) {
				listPaySplits.AddRange(PaySplits.GetForPats(listPatNumsMore));
			}
			listPaySplits.AddRange(listPaySplitsAdded);
			return Plan(listChanges,listPaySplits,listPayNums,listTypesHidden,PrefC.GetLong(PrefName.PrepaymentUnearnedType),PrefC.GetBool(PrefName.AllowPrepayProvider));
		}

		///<summary>Call after the void, the refund, the delete or the change is stored: writes the transfer, dated on that day, and its lines in the Audit Trail. Nothing when no completed work was paid
		///with the money. Never refuses: the money has moved.</summary>
		public static List<PrepaymentReturn> Write(List<PrepaymentChange> listChanges,DateTime date,string reason) {
			Meth.NoCheckMiddleTierRole();
			List<PrepaymentReturn> listReturns=GetPlanned(listChanges,new List<PaySplit>());
			if(listReturns.Count==0) {
				return listReturns;
			}
			PaySplit paySplitWork=listReturns[0].PaySplitWork;
			List<PaySplit> listPaySplits=listReturns.SelectMany(x => x.ListPaySplits).ToList();
			listPaySplits.ForEach(x => x.DatePay=date.Date);
			Payment payment=new Payment { PatNum=paySplitWork.PatNum,ClinicNum=paySplitWork.ClinicNum,PayDate=date.Date,PayAmt=0,PayType=0,IsSplit=true,
				PayNote=listReturns.Exists(x => x.IsTakenOff) ? NOTE_RETURN : NOTE_AGAIN };
			Payments.Insert(payment,listPaySplits);
			listReturns.ForEach(x => SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,x.PaySplitWork.PatNum,GetLogText(x,reason)));
			return listReturns;
		}

		///<summary>GetSentence with the procedures read.</summary>
		public static string GetSentence(List<PrepaymentReturn> listReturns,bool isDone=false) {
			Meth.NoCheckMiddleTierRole();
			List<long> listProcNums=listReturns.FindAll(x => x.IsTakenOff && x.AmtProcedure>0).Select(x => x.PaySplitWork.ProcNum).Distinct().ToList();
			List<Procedure> listProcedures=listProcNums.Count==0 ? new List<Procedure>() : Procedures.GetManyProc(listProcNums,false);
			return GetSentence(listReturns,listProcedures,x => ProcedureCodes.GetProcCode(x).ProcCode,isDone);
		}
		#endregion Database
	}
}
