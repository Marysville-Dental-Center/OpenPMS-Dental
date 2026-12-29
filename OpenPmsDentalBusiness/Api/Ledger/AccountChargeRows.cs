// READS-PAYMENTS, piece P4 (docs/port-notes/READS-PAYMENTS.md, part 1): what is owed on an account, charge by charge, in one answer of the OpenPMS API (getAccountCharges), made into the entries that the
// program's own windows work with (AccountEntry). What is left on a charge is the API's figure: nothing is linked here a second time.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using AccountEntry=OpenPmsDentalBusiness.AccountEntry;//the API has classes of its own by these names
	using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
	using PayPlanLink=OpenPmsDentalBusiness.PayPlanLink;

	///<summary>One charge of the answer with its entry. The entry's Tag has the columns of the answer and is no whole row: it is never saved as one.</summary>
	public sealed class AccountChargeRow {
		public AccountCharge Charge { get; }
		///<summary>AmountEnd is what is left after what is attached to the charge.</summary>
		public AccountEntry Entry { get; }

		public AccountChargeRow(AccountCharge accountCharge,AccountEntry accountEntry) {
			Charge=accountCharge;
			Entry=accountEntry;
		}
	}

	///<summary>Of one answer. The entries are the window's to change.</summary>
	public sealed class AccountChargeRows {
		private static readonly string _operationId=ApiOperations.GetAccountCharges.OperationId;
		public AccountCharges Answer { get; }
		///<summary>In the order of the answer: the oldest first.</summary>
		public List<AccountChargeRow> ListRows { get; }
		///<summary>Name, guarantor, provider and clinic of everybody in the answer.</summary>
		public List<Patient> ListPatients { get; }

		private AccountChargeRows(AccountCharges accountCharges) {
			Answer=accountCharges;
			ListRows=accountCharges.Charges.Select(x => new AccountChargeRow(x,ToEntry(x))).ToList();
			Dictionary<long,AccountEntry> dictProcEntries=ListRows.Where(x => x.Charge.Type=="Procedure").GroupBy(x => x.Entry.ProcNum).ToDictionary(x => x.Key,x => x.First().Entry);
			foreach(FauxAccountEntry fauxAccountEntry in ListRows.Select(x => x.Entry).OfType<FauxAccountEntry>()) {
				fauxAccountEntry.AccountEntryProc=dictProcEntries.GetValueOrDefault(fauxAccountEntry.ProcNum);
			}
			ListPatients=accountCharges.Patients.Select(LedgerCalls.ToPatient).ToList();
		}

		#region The question
		///<summary>The account as an income transfer sees it: Income Transfer Manager.</summary>
		public static ApiListQuestion AskTransfer(long patNum,DateTime dateAsOf) {
			return Ask(patNum,("Transfer","true"),("AsOf",dateAsOf.Year>1880 ? LedgerLists.ToDate(dateAsOf) : ""));
		}

		///<summary>What is owed by one patient. isPlanned: with planned procedures. isInsuranceOverpaid: a procedure on which insurance paid too much is below 0 by all of it. exceptPayNum: the payment whose splits
		///are on the screen and are put on the charges there; 0 for none.</summary>
		public static ApiListQuestion AskPatient(long patNum,bool isPlanned,bool isInsuranceOverpaid,long exceptPayNum=0) {
			return Ask(patNum,("Scope","Patient"),("Planned",isPlanned ? "true" : "false"),("ExceptPayNum",exceptPayNum>0 ? ProcedureCalls.ToText(exceptPayNum) : ""),("InsuranceOverpaid",isInsuranceOverpaid ? "true" : ""));
		}

		///<summary>What is owed by the family, with planned procedures: the treatment credits of an older payment plan. Credits of the family reach the patient's procedures.</summary>
		public static ApiListQuestion AskFamily(long patNum) {
			return Ask(patNum,("Scope","Family"),("Planned","true"));
		}

		///<summary>What a dynamic payment plan of the patient can be for: planned and completed procedures and adjustments that are on no plan, after what is attached to them.</summary>
		public static ApiListQuestion AskForPlan(long patNum) {
			return Ask(patNum,("Transfer","true"),("Planned","true"),("Offsetting","false"),("Unattached","true"));
		}

		private static ApiListQuestion Ask(long patNum,params (string,string?)[] arrayParameters) {
			return new ApiListQuestion(ApiOperations.GetAccountCharges,arrayParameters,path:("PatNum",patNum),patNums:new[] { patNum });
		}
		#endregion The question

		///<summary>For a window that needs them at once. Waits for them. Throws ApiException.</summary>
		public static AccountChargeRows Read(ApiListQuestion apiListQuestion) {
			return Read(apiListQuestion,LedgerCalls.ReadNow(apiListQuestion.MakeCall()));
		}

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public static AccountChargeRows Read(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			try {
				return new AccountChargeRows(jsonObject.Deserialize<AccountCharges>(ApiJson.Options)!);
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a charge");//the reason could quote a value
			}
		}

		#region What is left
		///<summary>For a window to work with: entries of its own, with what is left on each in AmountEnd.</summary>
		///<param name="isAll">After all credits of the account; false: after what is attached to it.</param>
		///<param name="listPaySplitsScreen">Of the payment on the screen, whose number was asked with (exceptPayNum). They stay as they are.</param>
		public List<AccountChargeRow> GetRows(bool isAll,IReadOnlyCollection<PaySplit>? listPaySplitsScreen=null) {
			List<AccountChargeRow> listAccountChargeRows=ListRows.Select(x => new AccountChargeRow(x.Charge,x.Entry.Copy())).ToList();
			if(listPaySplitsScreen==null || listPaySplitsScreen.Count==0) {
				if(isAll) {
					listAccountChargeRows.ForEach(x => x.Entry.AmountEnd=x.Charge.Left??x.Charge.LeftAttached);
				}
				return listAccountChargeRows;
			}
			List<PaySplit> listPaySplitsCredits=Answer.Credits.Where(x => x.Type=="PaySplit").Select(x => new PaySplit { SplitNum=x.SplitNum??0,PayNum=x.PayNum??0,DatePay=ToDate(x.Date),SplitAmt=(double)x.LeftAttached,
				PatNum=x.PatNum,ProvNum=x.ProvNum??0,ClinicNum=x.ClinicNum??0,ProcNum=x.ProcNum??0,AdjNum=x.AdjNum??0,PayPlanNum=x.PayPlanNum??0,PayPlanChargeNum=x.PayPlanChargeNum??0,UnearnedType=x.UnearnedType??0,
				PayPlanDebitType=ReadDebitType(x.PayPlanDebitType) }).ToList();
			List<PayAsTotal> listPayAsTotals=Answer.Credits.Where(x => x.Type=="ClaimPayAsTotal").Select(x => new PayAsTotal { ClaimNum=x.ClaimNum??0,PatNum=x.PatNum,ProvNum=x.ProvNum??0,
				ClinicNum=x.ClinicNum??0,SummedInsPayAmt=(double)x.LeftAttached,DateEntry=ToDate(x.Date) }).ToList();
			PaymentEdit.LinkSplitsOfScreen(listAccountChargeRows.ConvertAll(x => x.Entry),listPaySplitsScreen.Select(x => x.Copy()).ToList(),listPaySplitsCredits,listPayAsTotals,Answer.PatNum,isExplicitOnly:!isAll);
			return listAccountChargeRows;
		}

		///<summary>For Select Procedure: the procedures of the patient, with what the window's breakdown shows, and the adjustments above 0 that are on no procedure.</summary>
		public List<AccountEntry> GetEntriesToSelect(bool isAll,bool isPlanned,IReadOnlyCollection<PaySplit> listPaySplitsScreen) {
			List<AccountEntry> listAccountEntries=new List<AccountEntry>();
			//What the stored splits of the payment on the screen are on is always there: also a planned procedure, and somebody else's.
			foreach(AccountChargeRow accountChargeRow in GetRows(isAll,listPaySplitsScreen).Where(x => x.Charge.PatNum==Answer.PatNum)) {
				if(accountChargeRow.Charge.Type=="Adjustment" && accountChargeRow.Entry.ProcNum==0 && accountChargeRow.Entry.AmountOriginal>0) {
					listAccountEntries.Add(accountChargeRow.Entry);
				}
				if(!(accountChargeRow.Entry.Tag is Procedure procedure) || (procedure.ProcStatus==ProcStat.TP && !isPlanned)) {
					continue;
				}
				AccountChargeProcedure accountChargeProcedure=accountChargeRow.Charge.Procedure!;
				List<PaySplit> listPaySplitsOnIt=listPaySplitsScreen.Where(x => x.ProcNum==procedure.ProcNum).ToList();
				ProcExtended procExtended=new ProcExtended { Proc=procedure,SplitsCur=listPaySplitsOnIt,
					Adjustments=ListRows.Select(x => x.Entry.Tag).OfType<Adjustment>().Where(x => x.ProcNum==procedure.ProcNum).ToList(),
					PaySplits=listPaySplitsOnIt.Append(new PaySplit { SplitAmt=(double)accountChargeProcedure.PatientPaid }).ToList(),
					ClaimProcs=new List<ClaimProc> { new ClaimProc { Status=ClaimProcStatus.Received,InsPayAmt=(double)accountChargeProcedure.InsPaid,WriteOff=(double)accountChargeProcedure.WriteOff },
						new ClaimProc { Status=ClaimProcStatus.NotReceived,InsEstTotal=(double)accountChargeProcedure.InsEst,InsEstTotalOverride=-1,WriteOffEst=(double)accountChargeProcedure.WriteOffEst,WriteOffEstOverride=-1 } },
					PayPlanCredits=accountChargeRow.Charge.OnPlans.Select(x => new PayPlanCharge { Principal=(double)x.Principal }).ToList() };
				listAccountEntries.Add(new AccountEntry(procExtended) { AmountOriginal=accountChargeRow.Entry.AmountOriginal,AmountAvailable=accountChargeRow.Entry.AmountAvailable,AmountEnd=accountChargeRow.Entry.AmountEnd });
			}
			return listAccountEntries;
		}

		///<summary>Of AskForPlan, as PayPlanEdit.GetAccountEntriesUnattachedToDynamicPaymentPlan: less what the window has added to its plan already. AmountEnd of a planned procedure is with its tax.</summary>
		public List<AccountEntry> GetEntriesForPlan(IReadOnlyCollection<PayPlanLink> listPayPlanLinks) {
			List<AccountEntry> listAccountEntries=new List<AccountEntry>();
			foreach(AccountChargeRow accountChargeRow in GetRows(isAll:false).Where(x => x.Charge.PatNum==Answer.PatNum && x.Entry.AmountEnd!=0)) {
				AccountEntry accountEntry=accountChargeRow.Entry;
				bool isProcedure=accountChargeRow.Charge.Type=="Procedure";
				if((!isProcedure && accountChargeRow.Charge.Type!="Adjustment") || (!isProcedure && accountEntry.ProcNum==0 && accountEntry.AmountOriginal<0)
					|| listPayPlanLinks.Any(x => x.LinkType==(isProcedure ? PayPlanLinkType.Procedure : PayPlanLinkType.Adjustment) && x.FKey==accountEntry.PriKey))
				{
					continue;
				}
				if(accountEntry.Tag is Procedure procedure && procedure.ProcStatus==ProcStat.TP) {
					accountEntry.AmountEnd+=accountChargeRow.Charge.Procedure!.Tax;
				}
				listAccountEntries.Add(accountEntry);
			}
			return listAccountEntries;
		}
		#endregion What is left

		#region An entry
		private static AccountEntry ToEntry(AccountCharge accountCharge) {
			AccountEntry accountEntry;
			switch(accountCharge.Type) {
				case "Procedure":
					accountEntry=new AccountEntry(ToProcedure(accountCharge));
					break;
				case "Adjustment":
					accountEntry=new AccountEntry(new Adjustment { AdjNum=accountCharge.AdjNum??0,AdjType=accountCharge.AdjType??0,AdjAmt=(double)accountCharge.AmountOriginal,AdjDate=ToDate(accountCharge.Date),
						ProcNum=accountCharge.ProcNum??0,PatNum=accountCharge.PatNum,ProvNum=accountCharge.ProvNum??0,ClinicNum=accountCharge.ClinicNum??0 });
					break;
				case "PayPlanCharge":
					accountEntry=ToPlanEntry(accountCharge);
					break;
				case "PaySplit":
					accountEntry=new AccountEntry(new PaySplit { SplitNum=accountCharge.SplitNum??0,PayNum=accountCharge.PayNum??0,SplitAmt=-(double)accountCharge.AmountOriginal,DatePay=ToDate(accountCharge.Date),
						ProcNum=accountCharge.ProcNum??0,AdjNum=accountCharge.AdjNum??0,PayPlanNum=accountCharge.PayPlanNum??0,PayPlanChargeNum=accountCharge.PayPlanChargeNum??0,
						PayPlanDebitType=ReadDebitType(accountCharge.PayPlanDebitType),
						UnearnedType=accountCharge.UnearnedType??0,PatNum=accountCharge.PatNum,ProvNum=accountCharge.ProvNum??0,ClinicNum=accountCharge.ClinicNum??0 });
					break;
				default:
					throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(accountCharge.Type));
			}
			accountEntry.AmountOriginal=accountCharge.AmountOriginal;
			accountEntry.AmountAvailable=accountCharge.AmountAvailable;
			accountEntry.AmountEnd=accountCharge.LeftAttached;
			accountEntry.ListPayPlanPrincipalApplieds=accountCharge.OnPlans.Select(x => new PayPlanPrincipalApplied(x.PayPlanNum,x.Principal)).ToList();
			foreach(AccountChargeSplit accountChargeSplit in accountCharge.Type=="PaySplit" ? new List<AccountChargeSplit>() : accountCharge.Splits) {//a split has itself already
				accountEntry.SplitCollection.Add(new PaySplit { SplitNum=accountChargeSplit.SplitNum,PayNum=accountChargeSplit.PayNum,DatePay=ToDate(accountChargeSplit.DatePay),ProvNum=accountChargeSplit.ProvNum??0,
					SplitAmt=(double)accountChargeSplit.Amount,PatNum=accountEntry.PatNum,ProcNum=accountEntry.ProcNum,AdjNum=accountEntry.AdjNum,PayPlanNum=accountEntry.PayPlanNum,
					PayPlanChargeNum=accountEntry.PayPlanChargeNum });
			}
			return accountEntry;
		}

		private static Procedure ToProcedure(AccountCharge accountCharge) {
			AccountChargeProcedure accountChargeProcedure=accountCharge.Procedure??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(accountCharge.Procedure));
			return new Procedure { ProcNum=accountCharge.ProcNum??0,PatNum=accountCharge.PatNum,ProcDate=ToDate(accountCharge.Date),ProcStatus=ReadEnum<ProcStat>(accountChargeProcedure.ProcStatus,nameof(accountChargeProcedure.ProcStatus)),
				CodeNum=accountChargeProcedure.CodeNum,ToothNum=accountChargeProcedure.ToothNum,Surf=accountChargeProcedure.Surf,ProcFee=(double)accountChargeProcedure.Fee,BaseUnits=0,UnitQty=1,//the fee is for all units
				ProvNum=accountCharge.ProvNum??0,ClinicNum=accountCharge.ClinicNum??0 };
		}

		private static FauxAccountEntry ToPlanEntry(AccountCharge accountCharge) {
			bool isPrincipal=accountCharge.PlanPart=="Principal";
			if(!isPrincipal && accountCharge.PlanPart!="Interest") {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(accountCharge.PlanPart));
			}
			bool isOfAdjustment=accountCharge.AdjNum>0;
			PayPlanCharge payPlanCharge=new PayPlanCharge { PayPlanChargeNum=accountCharge.PayPlanChargeNum??0,PayPlanNum=accountCharge.PayPlanNum??0,ChargeType=PayPlanChargeType.Debit,ChargeDate=ToDate(accountCharge.Date),
				Guarantor=accountCharge.Guarantor??0,PatNum=accountCharge.PatNum,ProvNum=accountCharge.ProvNum??0,ClinicNum=accountCharge.ClinicNum??0,ProcNum=accountCharge.ProcNum??0,
				LinkType=isOfAdjustment ? PayPlanLinkType.Adjustment : PayPlanLinkType.None,FKey=accountCharge.AdjNum??0,IsOffset=accountCharge.IsOffset==true,
				Principal=isPrincipal ? (double)accountCharge.AmountOriginal : 0,Interest=isPrincipal ? 0 : (double)accountCharge.AmountOriginal };
			return new FauxAccountEntry(payPlanCharge,isPrincipal) { ProcNum=isPrincipal ? accountCharge.ProcNum??0 : 0,AdjNum=isPrincipal ? accountCharge.AdjNum??0 : 0 };
		}

		private static PayPlanDebitTypes ReadDebitType(string? text) {
			return string.IsNullOrEmpty(text) ? PayPlanDebitTypes.Unknown : ReadEnum<PayPlanDebitTypes>(text,nameof(AccountCharge.PayPlanDebitType));
		}

		private static DateTime ToDate(DateOnly? dateOnly) {
			return dateOnly?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
		}

		private static TEnum ReadEnum<TEnum>(string text,string name) where TEnum:struct,Enum {
			return Enum.TryParse(text,out TEnum value) && Enum.IsDefined(value) ? value : throw ApiRowValues.MakeInvalidAnswer(_operationId,name);
		}
		#endregion An entry
	}
}
