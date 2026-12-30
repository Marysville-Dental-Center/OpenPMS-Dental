// READS-PAYMENTS, piece P6 (docs/port-notes/READS-PAYMENTS.md, section 5): made-up accounts whose payment is split both ways, as from the database (ConstructAndLinkChargeCredits) and from the charges of
// getAccountCharges (LinkToAccountCharges): the suggested splits and what is left on each charge, row by row. Families, super families, payment plans, money that is on nothing, adjustments below 0, insurance, planned
// work, other providers, and the preferences that change the rule. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Crud=OpenPmsDentalBusiness.Crud;
using Payment=OpenPmsDentalBusiness.Payment;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using PaySplit=OpenPmsDentalBusiness.PaySplit;

namespace OpenPmsApi.Tests {
	public partial class LedgerListsTests {
		///<summary>Two families of one super family, with nothing on their accounts until a case puts it there. All their rows go when it is disposed.</summary>
		private sealed class Household:IDisposable {
			public readonly Patient Ann;
			///<summary>In Ann's family.</summary>
			public readonly Patient Bob;
			///<summary>In the super family that Ann is the head of, with an account of their own.</summary>
			public readonly Patient Cleo;
			public readonly long ProvNumOther;
			public readonly List<PaySplit> ListPaySplitsScreen=new List<PaySplit>();
			public readonly List<AccountEntry> ListPayFirst=new List<AccountEntry>();
			///<summary>Of the payment on the screen; 0: a new one.</summary>
			public long PayNum;
			private readonly List<(PrefName prefName,string value)> _listPrefsWere=new List<(PrefName,string)>();

			public Household() {
				ScratchDb.Connect(_dbName);
				Ann=Insert("Ann",0,0);
				Bob=Insert("Bob",Ann.PatNum,Ann.PatNum);
				Cleo=Insert("Cleo",0,Ann.PatNum);
				ProvNumOther=Crud.ProviderCrud.Insert(new Provider { Abbr="DocH",LName="Sample",FName="Hal" });
				Cache.Refresh(InvalidType.Providers);
			}

			private Patient Insert(string fName,long guarantor,long superFamily) {
				Patient patient=new Patient { LName="Sampleton",FName=fName,PatStatus=PatientStatus.Patient,PriProv=_provNum,BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
				patient.PatNum=Crud.PatientCrud.Insert(patient);
				patient.Guarantor=guarantor==0 ? patient.PatNum : guarantor;
				patient.SuperFamily=fName=="Ann" ? patient.PatNum : superFamily;
				Crud.PatientCrud.Update(patient);
				return patient;
			}

			public void Set(PrefName prefName,int value) {
				_listPrefsWere.Add((prefName,PrefC.GetString(prefName)));
				Prefs.UpdateStringNoCache(prefName,value.ToString(CultureInfo.InvariantCulture));
				Cache.Refresh(InvalidType.Prefs);
			}

			public long Procedure(Patient patient,double fee,int days,ProcStat procStat=ProcStat.C,long provNum=0) {
				return Crud.ProcedureCrud.Insert(new Procedure { PatNum=patient.PatNum,ProcStatus=procStat,CodeNum=ProcedureCodes.GetProcCode(CODE).CodeNum,ProcDate=DateTime.Today.AddDays(-days),ProvNum=provNum==0 ? _provNum : provNum,
					ProcFee=fee,UnitQty=1 });
			}

			public long Adjustment(Patient patient,double amount,int days,long procNum=0) {
				return Crud.AdjustmentCrud.Insert(new Adjustment { PatNum=patient.PatNum,AdjType=(amount<0 ? Defs.GetNegativeAdjTypes() : Defs.GetPositiveAdjTypes())[0].DefNum,AdjAmt=amount,AdjDate=DateTime.Today.AddDays(-days),
					ProcNum=procNum,ProvNum=_provNum,DateEntry=DateTime.Today });
			}

			public void Insurance(Patient patient,long procNum,ClaimProcStatus claimProcStatus,double paid,double estimate,double writeOff) {
				Crud.ClaimProcCrud.Insert(new ClaimProc { PatNum=patient.PatNum,ProcNum=procNum,ClaimNum=procNum==0 ? 900001 : 0,ProvNum=_provNum,Status=claimProcStatus,InsPayAmt=paid,InsPayEst=estimate,WriteOff=writeOff,WriteOffEst=-1,
					WriteOffEstOverride=-1,DateCP=DateTime.Today.AddDays(-4),ProcDate=DateTime.Today.AddDays(-10) });
			}

			public PaySplit Paid(Patient patient,double amount,int days,long procNum=0,long provNum=-1,long unearnedType=0,long adjNum=0,long payPlanNum=0,long payPlanChargeNum=0,bool isOfScreen=false) {
				long payNum=Crud.PaymentCrud.Insert(new Payment { PatNum=patient.PatNum,PayAmt=amount,PayDate=DateTime.Today.AddDays(-days),DateEntry=DateTime.Today,PayType=1 });
				if(isOfScreen) {
					PayNum=payNum;
				}
				PaySplit paySplit=new PaySplit { PayNum=payNum,PatNum=patient.PatNum,SplitAmt=amount,ProcNum=procNum,ProvNum=provNum==-1 ? _provNum : provNum,DatePay=DateTime.Today.AddDays(-days),DateEntry=DateTime.Today,
					UnearnedType=unearnedType,AdjNum=adjNum,PayPlanNum=payPlanNum,PayPlanChargeNum=payPlanChargeNum,PayPlanDebitType=payPlanChargeNum==0 ? PayPlanDebitTypes.Unknown : PayPlanDebitTypes.Principal };
				paySplit=Crud.PaySplitCrud.SelectOne(Crud.PaySplitCrud.Insert(paySplit));
				if(isOfScreen) {
					ListPaySplitsScreen.Add(paySplit);
				}
				return paySplit;
			}

			///<summary>With a credit for the procedure and charges a month apart, the first of them due. Returns the number of the plan and of its first charge.</summary>
			public (long payPlanNum,long payPlanChargeNum) Plan(Patient patient,Patient patientGuarantor,long procNum,double credit,double principal,double interest,bool isDynamic=false) {
				long payPlanNum=Crud.PayPlanCrud.Insert(new PayPlan { PatNum=patient.PatNum,Guarantor=patientGuarantor.PatNum,PayPlanDate=DateTime.Today.AddDays(-40),IsDynamic=isDynamic,DatePayPlanStart=DateTime.Today.AddDays(-35),
					PayAmt=principal,ChargeFrequency=PayPlanFrequency.Monthly,DynamicPayPlanTPOption=DynamicPayPlanTPOptions.TreatAsComplete });
				if(isDynamic) {
					Crud.PayPlanLinkCrud.Insert(new PayPlanLink { PayPlanNum=payPlanNum,LinkType=PayPlanLinkType.Procedure,FKey=procNum });
				}
				else {
					Crud.PayPlanChargeCrud.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,ProvNum=_provNum,ProcNum=procNum,ChargeType=PayPlanChargeType.Credit,Principal=credit,
						ChargeDate=DateTime.Today.AddDays(-38) });
				}
				long payPlanChargeNum=0;
				for(int i=0;i<3;i++) {
					long num=Crud.PayPlanChargeCrud.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=patient.PatNum,Guarantor=patientGuarantor.PatNum,ProvNum=_provNum,ChargeType=PayPlanChargeType.Debit,Principal=principal,
						Interest=interest,ChargeDate=DateTime.Today.AddDays(-35).AddMonths(i),LinkType=isDynamic ? PayPlanLinkType.Procedure : PayPlanLinkType.None,FKey=isDynamic ? procNum : 0 });
					payPlanChargeNum=payPlanChargeNum==0 ? num : payPlanChargeNum;
				}
				return (payPlanNum,payPlanChargeNum);
			}

			public void Dispose() {
				ScratchDb.Connect(_dbName);
				string patNums=Ann.PatNum+","+Bob.PatNum+","+Cleo.PatNum;
				DataCore.NonQ("DELETE payplanlink FROM payplanlink INNER JOIN payplan ON payplan.PayPlanNum=payplanlink.PayPlanNum WHERE payplan.PatNum IN ("+patNums+")");
				foreach(string table in new[] { "procedurelog","adjustment","claimproc","paysplit","payment","payplancharge","payplan","patient" }) {
					DataCore.NonQ("DELETE FROM "+table+" WHERE PatNum IN ("+patNums+")");
				}
				Crud.ProviderCrud.Delete(ProvNumOther);
				_listPrefsWere.AsEnumerable().Reverse().ToList().ForEach(x => Prefs.UpdateStringNoCache(x.prefName,x.value));
				Cache.Refresh(InvalidType.Prefs,InvalidType.Providers);
			}
		}

		///<summary>getAccountCharges for the group, without the splits of the payment: the charges after what is attached to them, and the credits in the order in which they pay, each with what it still has.</summary>
		private static AccountChargeRows ReadCharges(Household household,List<long> listPatNums) {
			List<PaySplit> listPaySplitsNone=new List<PaySplit>();
			List<AccountEntry> Work(bool isExplicitOnly) => PaymentEdit.ConstructAndLinkChargeCredits(listPatNums,household.Ann.PatNum,new List<PaySplit>(),new Payment { PayNum=household.PayNum },null,
				doIncludeExplicitCreditsOnly:isExplicitOnly).ListAccountEntries;
			List<AccountEntry> listAttached=Work(true);
			List<AccountEntry> listAll=Work(false);
			PaymentEdit.ConstructChargesData constructChargesData=PaymentEdit.GetConstructChargesData(listPatNums,household.Ann.PatNum,listPaySplitsNone,household.PayNum,false);
			AccountCharges accountCharges=new AccountCharges { PatNum=household.Ann.PatNum,Scope=listPatNums.Contains(household.Cleo.PatNum) ? "SuperFamily" : "Family",Covers=new Covers { PatNums=listPatNums },
				Charges=listAttached.Select(x => ToCharge(x,listAll.First(y => y.TagTypeName==x.TagTypeName && y.PriKey==x.PriKey && y.PayPlanDebitType==x.PayPlanDebitType).AmountEnd)).ToList(),
				Patients=new[] { household.Ann,household.Bob,household.Cleo }.Select(ToPerson).ToList() };
			accountCharges.Credits=constructChargesData.ListInsPayAsTotal.Select(x => new AccountCredit { Type="ClaimPayAsTotal",ClaimNum=x.ClaimNum,PatNum=x.PatNum,ProvNum=x.ProvNum,ClinicNum=x.ClinicNum,Date=ToDay(x.DateEntry),
					Amount=(decimal)x.SummedInsPayAmt,LeftAttached=(decimal)x.SummedInsPayAmt })
				.Concat(constructChargesData.ListPaySplits.Where(x => x.PayNum!=household.PayNum || household.PayNum==0).Select(x => new AccountCredit { Type="PaySplit",SplitNum=x.SplitNum,PayNum=x.PayNum,ProcNum=x.ProcNum,AdjNum=x.AdjNum,
					PayPlanNum=x.PayPlanNum,PayPlanChargeNum=x.PayPlanChargeNum,PayPlanDebitType=x.PayPlanDebitType.ToString(),UnearnedType=x.UnearnedType,PatNum=x.PatNum,ProvNum=x.ProvNum,ClinicNum=x.ClinicNum,Date=ToDay(x.DatePay),
					Amount=(decimal)x.SplitAmt,LeftAttached=(decimal)x.SplitAmt-listAttached.SelectMany(y => y.SplitCollection).Where(y => y.SplitNum==x.SplitNum).Sum(y => (decimal)y.SplitAmt) })).ToList();
			ApiListQuestion apiListQuestion=AccountChargeRows.AskForPayment(household.Ann.PatNum,listPatNums.Contains(household.Cleo.PatNum),isTransfer:false,household.PayNum);
			return AccountChargeRows.Read(apiListQuestion,(JsonObject)JsonNode.Parse(ScreenPractice.ToNode(accountCharges).ToJsonString())!);
		}

		private static List<string> DescribeSplits(PaymentEdit.AutoSplit autoSplit) {
			string Name(AccountEntry x) => x.TagTypeName+" "+x.PriKey+" "+x.PayPlanDebitType;
			return autoSplit.ListPaySplitsSuggested.Select((x,i) => "split "+i+": "+x.SplitAmt.ToString("0.00##",CultureInfo.InvariantCulture)+" pat "+x.PatNum+" prov "+x.ProvNum+" clinic "+x.ClinicNum+" proc "+x.ProcNum+" adj "+x.AdjNum
					+" plan "+x.PayPlanNum+"/"+x.PayPlanChargeNum+" "+x.PayPlanDebitType+" unearned "+x.UnearnedType)
				.Concat(autoSplit.ListAccountEntries.Select(x => "left on "+Name(x)+": "+x.AmountEnd.ToString("0.00##",CultureInfo.InvariantCulture)).OrderBy(x => x,StringComparer.Ordinal)).ToList();
		}

		///<summary>Both ways, for the family and the super family, several amounts, the patient's own charges first or not, and for only what is attached.</summary>
		private static void CompareAutoSplit(string what,Action<Household> actionFill) {
			using Household household=new Household();
			actionFill(household);
			List<string> listProblems=new List<string>();
			int countSplits=0;
			foreach(bool isSuperFamily in new[] { false,true }) {
				List<long> listPatNums=new[] { household.Ann,household.Bob }.Concat(isSuperFamily ? new[] { household.Cleo } : Array.Empty<Patient>()).Select(x => x.PatNum).ToList();
				AccountChargeRows accountChargeRows=ReadCharges(household,listPatNums);
				foreach((double amount,bool isPatPrefer,bool isExplicitOnly) in new[] { (0.0,false,false),(20,false,false),(73.35,false,false),(73.35,true,false),(73.35,false,true),(5000,false,false) }) {
					Payment payment=new Payment { PayNum=household.PayNum,PatNum=household.Ann.PatNum,PayAmt=amount,PayDate=DateTime.Today };
					List<PaySplit> GetSplits() => household.ListPaySplitsScreen.Select(x => x.Copy()).ToList();
					List<string> Describe(PaymentEdit.AutoSplit autoSplit) {
						autoSplit.ListAccountEntries.RemoveAll(x => x.AmountEnd==0 && !listPatNums.Contains(x.PatNum));//of somebody outside the group: nothing is left on it, so no window shows it
						return DescribeSplits(autoSplit);
					}
					List<string> listDatabase=Describe(PaymentEdit.AutoSplitForPayment(household.Ann.PatNum,listPatNums,GetSplits(),payment,household.ListPayFirst,false,isPatPrefer,doIncludeExplicitCreditsOnly:isExplicitOnly));
					List<string> listApi=Describe(PaymentEdit.AutoSplitForPayment(PaymentEdit.LinkToAccountCharges(accountChargeRows,household.Ann.PatNum,listPatNums,GetSplits(),payment,household.ListPayFirst,isIncomeTxfr:false,
						isPreferCurPat:isPatPrefer,doIncludeExplicitCreditsOnly:isExplicitOnly),listAccountEntriesPayFirst:household.ListPayFirst));
					countSplits+=listDatabase.Count(x => x.StartsWith("split",StringComparison.Ordinal));
					List<string> listDifferent=listDatabase.Except(listApi).Select(x => "  database: "+x).Concat(listApi.Except(listDatabase).Select(x => "  API:      "+x)).ToList();
					if(listDifferent.Count>0) {
						listProblems.Add(what+", "+(isSuperFamily ? "super family" : "family")+", "+amount.ToString(CultureInfo.InvariantCulture)+(isPatPrefer ? ", patient first" : "")+(isExplicitOnly ? ", only what is attached" : "")
							+"\n"+string.Join("\n",listDifferent));
					}
				}
			}
			Assert.IsEmpty(listProblems,string.Join("\n",listProblems));
			Assert.IsGreaterThan(0,countSplits,what+": nothing was split.");
		}

		private static void FillPlain(Household household) {
			household.Procedure(household.Ann,100,30);
			household.Procedure(household.Bob,55.5,20,provNum:household.ProvNumOther);
			household.Procedure(household.Ann,40,10,provNum:household.ProvNumOther);
			household.Procedure(household.Cleo,70,25);
		}

		private static readonly Dictionary<string,Action<Household>> _dictAccounts=new Dictionary<string,Action<Household>> {
			["Procedures of a family and a super family"]=FillPlain,
			["Adjustments on procedures and on nothing"]=x => {
				long procNum=x.Procedure(x.Ann,100,30);
				x.Adjustment(x.Ann,-15.25,29,procNum);
				x.Adjustment(x.Ann,4,28,procNum);
				x.Adjustment(x.Ann,20,27);
				x.Procedure(x.Bob,60,5);
			},
			["An adjustment below 0 on nothing"]=x => {
				FillPlain(x);
				x.Adjustment(x.Ann,-30,26);
				x.Adjustment(x.Ann,12,24);
			},
			["An adjustment that is more than its procedure"]=x => {
				long procNum=x.Procedure(x.Ann,40,30);
				x.Adjustment(x.Ann,-65,29,procNum);
				x.Procedure(x.Ann,80,12);
				x.Procedure(x.Bob,30,11);
			},
			["Money that is on nothing, of the same and of another provider"]=x => {
				FillPlain(x);
				x.Paid(x.Ann,35,9);
				x.Paid(x.Ann,12.5,8,provNum:x.ProvNumOther);
				x.Paid(x.Bob,7,7,provNum:0);
				x.Paid(x.Cleo,9,6);
			},
			["Unearned money and hidden unearned money"]=x => {
				FillPlain(x);
				List<Def> listDefs=Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true);
				x.Paid(x.Ann,33,9,provNum:0,unearnedType:PrefC.GetLong(PrefName.PrepaymentUnearnedType));
				x.Paid(x.Bob,14,8,unearnedType:listDefs.Last().DefNum);
			},
			["A procedure that was paid too much"]=x => {
				x.Paid(x.Ann,130,9,procNum:x.Procedure(x.Ann,100,30));
				x.Procedure(x.Ann,45,12);
				x.Procedure(x.Bob,45,13);
			},
			["Insurance: received, expected and by total"]=x => {
				long procNum=x.Procedure(x.Ann,200,30);
				x.Insurance(x.Ann,procNum,ClaimProcStatus.Received,80,0,20);
				x.Insurance(x.Bob,x.Procedure(x.Bob,120,25),ClaimProcStatus.NotReceived,0,60,10);
				x.Insurance(x.Ann,0,ClaimProcStatus.Received,25,0,5);
				x.Procedure(x.Ann,50,8);
			},
			["Insurance that paid too much"]=x => {
				x.Insurance(x.Ann,x.Procedure(x.Ann,60,30),ClaimProcStatus.Received,75,0,0);
				x.Procedure(x.Ann,50,8);
			},
			["Expected insurance that the balance doesn't count"]=x => {
				x.Set(PrefName.BalancesDontSubtractIns,1);
				x.Insurance(x.Ann,x.Procedure(x.Ann,120,25),ClaimProcStatus.NotReceived,0,60,10);
				x.Procedure(x.Bob,50,8);
			},
			["An older payment plan with interest, a part of it paid"]=x => {
				long procNum=x.Procedure(x.Ann,300,45);
				(long payPlanNum,long payPlanChargeNum)=x.Plan(x.Ann,x.Ann,procNum,300,100,3.5);
				x.Paid(x.Ann,40,20,payPlanNum:payPlanNum,payPlanChargeNum:payPlanChargeNum);
				x.Procedure(x.Bob,25,10);
			},
			["An older payment plan for a part, of another family's guarantor"]=x => {
				long procNum=x.Procedure(x.Cleo,300,45);
				x.Plan(x.Cleo,x.Ann,procNum,180,60,0);
				x.Procedure(x.Ann,25,10);
			},
			["Money on a payment plan and on none of its charges"]=x => {
				long procNum=x.Procedure(x.Ann,300,45);
				(long payPlanNum,long _)=x.Plan(x.Ann,x.Ann,procNum,300,100,2);
				x.Paid(x.Ann,55,20,payPlanNum:payPlanNum);
				x.Procedure(x.Ann,25,10);
			},
			["A dynamic payment plan"]=x => {
				long procNum=x.Procedure(x.Ann,240,45);
				(long payPlanNum,long payPlanChargeNum)=x.Plan(x.Ann,x.Ann,procNum,0,80,1.25,isDynamic:true);
				x.Paid(x.Ann,30,20,procNum:procNum,payPlanNum:payPlanNum,payPlanChargeNum:payPlanChargeNum);
				x.Procedure(x.Bob,25,10);
			},
			["Payment plans by the version without charges"]=x => {
				x.Set(PrefName.PayPlansVersion,(int)PayPlanVersions.NoCharges);
				x.Plan(x.Ann,x.Ann,x.Procedure(x.Ann,300,45),300,100,3.5);
				x.Procedure(x.Ann,25,10);
			},
			["Planned work that can be paid ahead"]=x => {
				x.Set(PrefName.PrePayAllowedForTpProcs,1);
				long procNum=x.Procedure(x.Ann,150,0,ProcStat.TP);
				x.Paid(x.Ann,20,5,procNum:procNum,unearnedType:PrefC.GetLong(PrefName.TpUnearnedType));
				x.Procedure(x.Ann,35,10);
			},
			["Planned work that can't"]=x => {
				x.Set(PrefName.PrePayAllowedForTpProcs,2);
				x.Procedure(x.Ann,150,0,ProcStat.TP);
				x.Procedure(x.Ann,35,10);
			},
			["Adjustments that do not settle each other"]=x => {
				x.Set(PrefName.AdjustmentsOffsetEachOther,0);
				x.Adjustment(x.Ann,-30,26);
				x.Adjustment(x.Ann,42,24);
				x.Procedure(x.Ann,35,10);
			},
			["Rigorous accounting, no prepayment with a provider"]=x => {
				x.Set(PrefName.RigorousAccounting,(int)RigorousAccounting.EnforceFully);
				x.Set(PrefName.AllowPrepayProvider,0);
				FillPlain(x);
				x.Paid(x.Ann,35,9);
			},
			["Accounting that is only automatic, prepayments with a provider"]=x => {
				x.Set(PrefName.RigorousAccounting,(int)RigorousAccounting.AutoSplitOnly);
				x.Set(PrefName.AllowPrepayProvider,1);
				FillPlain(x);
				x.Paid(x.Bob,35,9,provNum:x.ProvNumOther);
			},
			["What was chosen before is paid first"]=x => {
				FillPlain(x);
				(long payPlanNum,long _)=x.Plan(x.Bob,x.Ann,x.Procedure(x.Bob,90,45),90,30,1);
				x.ListPayFirst.Add(new AccountEntry(Procedures.GetOneProc(x.Procedure(x.Ann,33,2),false)));
				x.ListPayFirst.Add(new AccountEntry(PayPlanCharges.GetForPayPlan(payPlanNum).First(y => y.ChargeType==PayPlanChargeType.Debit)));
			},
			["A payment that has a split on a procedure and one on nothing"]=x => {
				long procNum=x.Procedure(x.Ann,100,30);
				PaySplit paySplit=x.Paid(x.Ann,25,3,procNum:procNum,isOfScreen:true);
				PaySplit paySplitFree=new PaySplit { PayNum=paySplit.PayNum,PatNum=x.Ann.PatNum,SplitAmt=11,ProvNum=_provNum,DatePay=paySplit.DatePay,DateEntry=DateTime.Today };
				x.ListPaySplitsScreen.Add(Crud.PaySplitCrud.SelectOne(Crud.PaySplitCrud.Insert(paySplitFree)));
				x.Procedure(x.Bob,30,20);
				x.Paid(x.Ann,8,6);
			},
		};

		public static IEnumerable<object[]> GetAccounts() {
			return _dictAccounts.Keys.Select(x => new object[] { x });
		}

		[TestMethod]
		[DynamicData(nameof(GetAccounts))]
		public void APayment_IsSplitTheSame(string account) {
			CompareAutoSplit(account,_dictAccounts[account]);
		}
	}
}
