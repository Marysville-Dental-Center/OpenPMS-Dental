// READS-PAYMENTS, piece P4 (docs/port-notes/READS-PAYMENTS.md): Select Procedure, Add Multiple Adjustments and Income Transfer Manager, read once from the scratch database and once from the stand-in of the API:
// the same rows and figures; what each asks; and the splits of the screen, which only the window knows. The stand-in works what is left out by the program's own rule. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Crud=OpenPmsDentalBusiness.Crud;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using RepeatCharge=OpenPmsDentalBusiness.RepeatCharge;

namespace OpenPmsApi.Tests {
	public partial class LedgerListsTests {
		private const string PAYMENTS="/api/v1/payments";

		#region An account
		///<summary>A patient with two completed procedures, a planned one, an adjustment on nothing and money that is on nothing: until it is disposed.</summary>
		private sealed partial class Owed:IDisposable {
			public readonly Patient PatientCur;
			public readonly Procedure ProcedureOld;
			public readonly Procedure ProcedureNew;
			public readonly Procedure ProcedurePlanned;
			///<summary>20 on no procedure.</summary>
			public readonly long AdjNumFree;
			///<summary>40 on ProcedureNew.</summary>
			public readonly PaySplit PaySplitStored;
			private readonly List<Action> _listActionsDelete=new List<Action>();

			public Owed() {
				ScratchDb.Connect(_dbName);
				PatientCur=AddPatient("Fay","",null);
				_listActionsDelete.Add(() => Crud.PatientCrud.Delete(PatientCur.PatNum));
				ProcedureOld=AddProcedure(-10,100,ProcStat.C);
				ProcedureNew=AddProcedure(-5,60,ProcStat.C);
				ProcedurePlanned=AddProcedure(0,200,ProcStat.TP);
				AddAdjustment(-10,ProcedureOld.ProcNum,-9);
				AdjNumFree=AddAdjustment(20,0,-3);
				AddClaimProc(ProcedureOld.ProcNum);
				long payNum=AddPayment(45,payType:1);
				AddSplit(payNum,30,ProcedureOld.ProcNum,_provNum);
				AddSplit(payNum,15,0,_provNum);
				PaySplitStored=AddSplit(AddPayment(40,payType:1),40,ProcedureNew.ProcNum,_provNum);
			}

			public void Add(long key,Action<long> actionDelete) {
				_listActionsDelete.Add(() => actionDelete(key));
			}

			private Procedure AddProcedure(int days,double fee,ProcStat procStat) {
				Procedure procedure=new Procedure { PatNum=PatientCur.PatNum,ProcStatus=procStat,CodeNum=ProcedureCodes.GetProcCode(CODE).CodeNum,ProcDate=DateTime.Today.AddDays(days),ProvNum=_provNum,ProcFee=fee,UnitQty=1,
					ToothNum="4" };
				procedure.ProcNum=Crud.ProcedureCrud.Insert(procedure);
				Add(procedure.ProcNum,x => DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+POut.Long(x)));
				return Procedures.GetOneProc(procedure.ProcNum,false);
			}

			private long AddAdjustment(double amount,long procNum,int days) {
				Def def=(amount<0 ? Defs.GetNegativeAdjTypes() : Defs.GetPositiveAdjTypes())[0];
				long adjNum=Crud.AdjustmentCrud.Insert(new Adjustment { PatNum=PatientCur.PatNum,AdjType=def.DefNum,AdjAmt=amount,AdjDate=DateTime.Today.AddDays(days),ProcNum=procNum,ProvNum=_provNum,DateEntry=DateTime.Today });
				Add(adjNum,x => Crud.AdjustmentCrud.Delete(x));
				return adjNum;
			}

			private void AddClaimProc(long procNum) {
				Add(Crud.ClaimProcCrud.Insert(new ClaimProc { PatNum=PatientCur.PatNum,ProcNum=procNum,ProvNum=_provNum,Status=ClaimProcStatus.Received,InsPayAmt=12,WriteOff=3,DateCP=DateTime.Today.AddDays(-4),
					ProcDate=DateTime.Today.AddDays(-10) }),x => Crud.ClaimProcCrud.Delete(x));
			}

			public long AddPayment(double amount,long payType) {
				long payNum=Crud.PaymentCrud.Insert(new Payment { PatNum=PatientCur.PatNum,PayAmt=amount,PayDate=DateTime.Today.AddDays(-2),DateEntry=DateTime.Today,PayType=payType });
				Add(payNum,x => Crud.PaymentCrud.Delete(x));
				return payNum;
			}

			public PaySplit AddSplit(long payNum,double amount,long procNum,long provNum) {
				long splitNum=Crud.PaySplitCrud.Insert(new PaySplit { PayNum=payNum,PatNum=PatientCur.PatNum,SplitAmt=amount,ProcNum=procNum,ProvNum=provNum,DatePay=DateTime.Today.AddDays(-2),DateEntry=DateTime.Today });
				Add(splitNum,x => Crud.PaySplitCrud.Delete(x));
				return Crud.PaySplitCrud.SelectOne(splitNum);
			}

			public long AddProvider(string abbr) {
				long provNum=Crud.ProviderCrud.Insert(new Provider { Abbr=abbr,LName="Sample",FName="Drew" });
				_listActionsDelete.Add(() => {
					Crud.ProviderCrud.Delete(provNum);
					Cache.Refresh(InvalidType.Providers);
				});
				Cache.Refresh(InvalidType.Providers);
				return provNum;
			}

			///<summary>ProcedureNew on a plan, of which one charge is due.</summary>
			public void AddPlan() {
				long payPlanNum=Crud.PayPlanCrud.Insert(new PayPlan { PatNum=PatientCur.PatNum,Guarantor=PatientCur.PatNum,PayPlanDate=DateTime.Today.AddDays(-4) });
				Add(payPlanNum,x => Crud.PayPlanCrud.Delete(x));
				foreach(PayPlanCharge payPlanCharge in new[] { new PayPlanCharge { ChargeType=PayPlanChargeType.Credit,Principal=20 },new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=8,Interest=2 } }) {
					payPlanCharge.PayPlanNum=payPlanNum;
					payPlanCharge.PatNum=payPlanCharge.Guarantor=PatientCur.PatNum;
					payPlanCharge.ProvNum=_provNum;
					payPlanCharge.ProcNum=payPlanCharge.ChargeType==PayPlanChargeType.Credit ? ProcedureNew.ProcNum : 0;
					payPlanCharge.ChargeDate=DateTime.Today.AddDays(-3);
					Add(Crud.PayPlanChargeCrud.Insert(payPlanCharge),x => Crud.PayPlanChargeCrud.Delete(x));
				}
			}

			public void Dispose() {
				ScratchDb.Connect(_dbName);
				_listActionsDelete.AsEnumerable().Reverse().ToList().ForEach(x => x());
			}
		}
		#endregion An account

		#region The answers for the charges
		private static string PathCharges(Patient patient) {
			return "/api/v1/accountmodules/"+patient.PatNum+"/Charges";
		}

		private static void ServeCharges(Rig rig,Patient patient) {
			rig.Practice.DictLists[PathCharges(patient)]=dictQuery => MakeCharges(patient,dictQuery);
			rig.Practice.DictLists[PAYMENTS]=dictQuery => {
				JsonObject jsonObject=ListsPractice.MakePage(dictQuery,Payments.GetTransfers(dictQuery["PatNums"].Split(',').Select(long.Parse).ToList())
					.Select(x => OpenPmsDentalBusiness.Api.Rows.ApiRowValues.ToJson(OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<Payment>(),x)).ToList());
				jsonObject.Remove("Count");//this list only says whether there are more
				jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(dictQuery["PatNums"].Split(',').Select(x => (JsonNode?)long.Parse(x)).ToArray()) };
				return jsonObject;
			};
		}

		private static DateOnly? ToDay(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		private static AccountCharge ToCharge(AccountEntry accountEntry,decimal? left) {
			AccountCharge accountCharge=new AccountCharge { Type=accountEntry.TagTypeName,Date=ToDay(accountEntry.Date),PatNum=accountEntry.PatNum,ProvNum=accountEntry.ProvNum,AmountOriginal=accountEntry.AmountOriginal,
				AmountAvailable=accountEntry.AmountAvailable,LeftAttached=accountEntry.AmountEnd,Left=left,ProcNum=accountEntry.ProcNum>0 ? accountEntry.ProcNum : (long?)null,AdjNum=accountEntry.AdjNum>0 ? accountEntry.AdjNum : (long?)null,
				OnPlans=accountEntry.ListPayPlanPrincipalApplieds.Select(x => new AccountChargeOnPlansItem { PayPlanNum=x.PayPlanNum,Principal=x.PrincipalApplied }).ToList(),
				Splits=accountEntry.SplitCollection.Where(x => x.SplitNum>0).Select(x => new AccountChargeSplit { SplitNum=x.SplitNum,PayNum=x.PayNum,DatePay=ToDay(x.DatePay),ProvNum=x.ProvNum,Amount=(decimal)x.SplitAmt }).ToList() };
			if(accountEntry.Tag is Procedure procedure) {
				List<ClaimProc> listClaimProcs=ClaimProcs.GetForProcs(new List<long> { procedure.ProcNum });
				List<ClaimProc> listClaimProcsEstimated=listClaimProcs.FindAll(x => ClaimProcs.GetEstimatedStatuses().Contains(x.Status));
				accountCharge.Procedure=new AccountChargeProcedure { ProcStatus=procedure.ProcStatus.ToString(),CodeNum=procedure.CodeNum,ToothNum=procedure.ToothNum,Surf=procedure.Surf,Descript="Sample filling",
					Fee=(decimal)procedure.ProcFeeTotal,InsPaid=(decimal)listClaimProcs.Sum(x => x.InsPayAmt),WriteOff=(decimal)listClaimProcs.Sum(x => x.WriteOff),Adjusted=accountEntry.AdjustedAmt,
					PatientPaid=(decimal)accountEntry.AmountPaid,InsEst=(decimal)listClaimProcsEstimated.Sum(x => x.InsEstTotal),WriteOffEst=(decimal)listClaimProcsEstimated.Sum(x => x.WriteOffEst),
					IsOrthoLinked=OrthoProcLinks.IsProcLinked(procedure.ProcNum) };
			}
			if(accountEntry.Tag is Adjustment adjustment) {
				accountCharge.AdjType=adjustment.AdjType;
			}
			if(accountEntry.Tag is PaySplit paySplit) {
				accountCharge.SplitNum=paySplit.SplitNum;
				accountCharge.PayNum=paySplit.PayNum;
			}
			if(accountEntry is FauxAccountEntry fauxAccountEntry) {
				accountCharge.Type="PayPlanCharge";
				accountCharge.PayPlanNum=fauxAccountEntry.PayPlanNum;
				accountCharge.PayPlanChargeNum=fauxAccountEntry.PayPlanChargeNum;
				accountCharge.Guarantor=fauxAccountEntry.Guarantor;
				accountCharge.PlanPart=fauxAccountEntry.Interest>0 ? "Interest" : "Principal";
				accountCharge.IsOffset=fauxAccountEntry.IsOffset;
			}
			return accountCharge;
		}

		private static JsonObject MakeCharges(Patient patient,Dictionary<string,string> dictQuery) {
			bool isTransfer=dictQuery.ContainsKey("Transfer");
			PaymentEdit.ConstructResults Work(bool isExplicitOnly) => PaymentEdit.ConstructAndLinkChargeCredits(new List<long> { patient.PatNum },patient.PatNum,new List<PaySplit>(),
				new Payment { PayNum=long.Parse(dictQuery.GetValueOrDefault("ExceptPayNum","0")) },null,isIncomeTxfr:isTransfer,doIncludeExplicitCreditsOnly:isExplicitOnly,
				dateAsOf:dictQuery.TryGetValue("AsOf",out string? asOf) ? DateTime.Parse(asOf) : default,doIncludeTreatmentPlanned:dictQuery.GetValueOrDefault("Planned")=="true",
				hasInsOverpay:dictQuery.ContainsKey("InsuranceOverpaid"),hasOffsettingAdjustmets:dictQuery.GetValueOrDefault("Offsetting")!="false");
			List<AccountEntry> listAccountEntriesAll=Work(false).ListAccountEntries;
			AccountCharges accountCharges=new AccountCharges { PatNum=patient.PatNum,Scope=dictQuery.GetValueOrDefault("Scope","Family"),IsTransfer=isTransfer,
				Charges=Work(true).ListAccountEntries.Select(x => ToCharge(x,isTransfer ? (decimal?)null
					: listAccountEntriesAll.First(y => y.TagTypeName==x.TagTypeName && y.PriKey==x.PriKey && y.PayPlanDebitType==x.PayPlanDebitType).AmountEnd)).ToList(),
				Patients=new List<AccountPerson> { new AccountPerson { PatNum=patient.PatNum,LName=patient.LName,FName=patient.FName,Guarantor=patient.Guarantor,PriProv=patient.PriProv,PatStatus="Patient",IsInFamily=true } },
				Covers=new Covers { PatNums=new List<long> { patient.PatNum } } };
			if(dictQuery.ContainsKey("Unattached")) {
				List<AccountEntry> listAccountEntriesFree=PayPlanEdit.GetAccountEntriesUnattachedToDynamicPaymentPlan(new DynamicPaymentPlanModuleData { Patient=patient,Family=Patients.GetFamily(patient.PatNum) });
				accountCharges.Charges.RemoveAll(x => !listAccountEntriesFree.Exists(y => y.TagTypeName==x.Type && y.PriKey==(x.Type=="Procedure" ? x.ProcNum : x.AdjNum)));
			}
			if(isTransfer) {
				accountCharges.CanTransfer=true;
				accountCharges.CanTransferFifo=false;
			}
			else {
				accountCharges.Credits=PaySplits.GetForPats(new List<long> { patient.PatNum }).Where(x => dictQuery.GetValueOrDefault("ExceptPayNum")!=x.PayNum.ToString()).OrderBy(x => x.SplitNum).Select(x => new AccountCredit {
					Type="PaySplit",SplitNum=x.SplitNum,PayNum=x.PayNum,ProcNum=x.ProcNum,PatNum=x.PatNum,ProvNum=x.ProvNum,Date=ToDay(x.DatePay),Amount=(decimal)x.SplitAmt,
					LeftAttached=x.ProcNum>0 ? 0 : (decimal)x.SplitAmt }).ToList();
			}
			return ScreenPractice.ToNode(accountCharges);
		}
		#endregion The answers for the charges

		#region Select Procedure
		private static readonly string[] _arrayBreakdown=new[] { "labelAmtOriginal","labelPositiveAdjs","labelNegativeAdjs","labelPayPlanProduction","labelPaySplits","labelInsEst","labelInsPay","labelWriteOff","labelWriteOffEst",
			"labelCurrentSplits","labelAmtEnd" };

		///<summary>For each of the three ways to count credits the rows, and the breakdown of each row.</summary>
		private static List<string> ReadChoices(Form form) {
			GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
			List<string> listTexts=new List<string>();
			foreach(string name in new[] { "radioIncludeAllCredits","radioOnlyAllocatedCredits","radioExcludeAllCredits" }) {
				WindowRig.Get<RadioButton>(form,name).Checked=true;
				WindowRig.Call(form,"radioCreditCalc_Click");
				listTexts.Add(name);
				List<string> listRows=GetRows(grid);
				for(int i=0;i<listRows.Count;i++) {
					grid.SetAll(false);
					grid.SetSelected(i,true);
					WindowRig.Call(form,"RefreshBreakdown");
					listTexts.Add(listRows[i]+" : "+string.Join(" ",_arrayBreakdown.Select(x => WindowRig.Get<Control>(form,x).Text)));
				}
			}
			return listTexts;
		}

		private static List<string> CompareSelectProcedure(Owed owed,Func<List<PaySplit>> funcGetSplits,string asked) {
			List<string>[] arrayTexts=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					ServeCharges(rig,owed.PatientCur);
				}
				InWindow(() => new FormProcSelect(owed.PatientCur.PatNum,false,doShowAdjustments:true) { ListPaySplits=funcGetSplits(),IsPrepayAllowedForTpProcs=true },"FormProcSelect_Load",form => {
					if(i==1) {
						WaitUntil(() => WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count>0,"the charges");
					}
					arrayTexts[i]=ReadChoices(form);
					if(i==1) {
						Assert.AreEqual(asked,rig.TakeAsked(),"One call, whatever is counted.");
					}
				});
			}
			CollectionAssert.AreEqual(arrayTexts[0],arrayTexts[1],"Database:\n"+string.Join("\n",arrayTexts[0])+"\nAPI:\n"+string.Join("\n",arrayTexts[1]));
			return arrayTexts[1];
		}

		[TestMethod]
		public void SelectProcedure_IsTheSame_InOneCall() {
			using Owed owed=new Owed();
			List<string> listTexts=CompareSelectProcedure(owed,() => new List<PaySplit>(),"/accountmodules/"+owed.PatientCur.PatNum+"/Charges?Scope=Patient&Planned=true");
			Assert.AreEqual(3+4*3,listTexts.Count,string.Join("\n",listTexts));
			StringAssert.Contains(listTexts[1],"|100.00|30.00 : ","The money that is on nothing pays the oldest.");
			StringAssert.Contains(listTexts[6],"|100.00|45.00 : ");
		}

		///<summary>Of a planned one the estimates of insurance and write-off are not the patient's; one that insurance paid too much on is shown as that much too much, as the breakdown has it.</summary>
		[TestMethod]
		public void SelectProcedure_APlannedOneWithEstimates_AndOnePaidTooMuch_AreTheSame() {
			using Owed owed=new Owed();
			long Insert(double fee,ProcStat procStat,ClaimProc claimProc) {
				long procNum=Crud.ProcedureCrud.Insert(new Procedure { PatNum=owed.PatientCur.PatNum,ProcStatus=procStat,CodeNum=owed.ProcedureOld.CodeNum,ProcDate=DateTime.Today.AddDays(-1),ProvNum=_provNum,ProcFee=fee,UnitQty=1 });
				owed.Add(procNum,x => DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+POut.Long(x)));
				claimProc.PatNum=owed.PatientCur.PatNum;
				claimProc.ProcNum=procNum;
				claimProc.ProvNum=_provNum;
				claimProc.InsEstTotalOverride=claimProc.WriteOffEstOverride=-1;
				owed.Add(Crud.ClaimProcCrud.Insert(claimProc),x => Crud.ClaimProcCrud.Delete(x));
				return procNum;
			}
			Insert(301,ProcStat.TP,new ClaimProc { Status=ClaimProcStatus.Estimate,InsEstTotal=70.2,WriteOffEst=13 });
			Insert(5,ProcStat.C,new ClaimProc { Status=ClaimProcStatus.Received,ClaimNum=900003,InsPayAmt=99,WriteOffEst=-1 });
			List<string> listTexts=CompareSelectProcedure(owed,() => new List<PaySplit>(),"/accountmodules/"+owed.PatientCur.PatNum+"/Charges?Scope=Patient&Planned=true");
			Assert.IsTrue(listTexts.Exists(x => x.Contains("|301.00|217.80 : ")),string.Join("\n",listTexts));
			Assert.IsTrue(listTexts.Exists(x => x.Contains("|5.00|-94.00 : ")),string.Join("\n",listTexts));
		}

		///<summary>A dynamic plan has all that is left of it, and that is less by the estimates: nothing is left, and nothing was paid too much.</summary>
		[TestMethod]
		public void SelectProcedure_APlannedOneOnADynamicPlan_HasNothingLeft() {
			using Rig rig=new Rig(isApi:true);
			AccountCharges accountCharges=new AccountCharges { PatNum=_patientDora.PatNum,Scope="Patient",Covers=new Covers { PatNums=new List<long> { _patientDora.PatNum } },
				Charges=new List<AccountCharge> { new AccountCharge { Type="Procedure",ProcNum=_procedure.ProcNum,PatNum=_patientDora.PatNum,ProvNum=_provNum,Date=DateOnly.FromDateTime(DateTime.Today),AmountOriginal=100,AmountAvailable=100,
					LeftAttached=0,Left=0,OnPlans=new List<AccountChargeOnPlansItem> { new AccountChargeOnPlansItem { PayPlanNum=4,Principal=100,IsDynamic=true } },
					Procedure=new AccountChargeProcedure { ProcStatus="TP",CodeNum=_procedure.CodeNum,Fee=100,InsEst=40,WriteOffEst=15 } } } };
			foreach(bool isAll in new[] { false,true }) {
				AccountEntry accountEntry=AccountChargeRows.Read(AccountChargeRows.AskPatient(_patientDora.PatNum,true,false),ScreenPractice.ToNode(accountCharges)).GetEntriesToSelect(isAll,true,new List<PaySplit>()).Single();
				Assert.AreEqual(0m,accountEntry.AmountEnd);
				Assert.AreEqual(45d,((ProcExtended)accountEntry.Tag).PayPlanCreditTotal);
			}
		}

		///<summary>The split has another clinic than its procedure, so the account's rule keeps it beside the charge. The window counts it, as from the database: what is paid isn't offered once more.</summary>
		[TestMethod]
		public void SelectProcedure_APaymentInAnotherClinic_PaysItsProcedure() {
			using Rig rig=new Rig(isApi:true);
			foreach((decimal paid,decimal left) in new[] { (58m,0m),(20m,38m),(0m,58m) }) {
				AccountCharges accountCharges=new AccountCharges { PatNum=_patientDora.PatNum,Scope="Patient",Covers=new Covers { PatNums=new List<long> { _patientDora.PatNum } },
					Charges=new List<AccountCharge> { new AccountCharge { Type="Procedure",ProcNum=_procedure.ProcNum,PatNum=_patientDora.PatNum,ProvNum=_provNum,Date=DateOnly.FromDateTime(DateTime.Today),AmountOriginal=58,
						AmountAvailable=58,LeftAttached=58,Left=58,Procedure=new AccountChargeProcedure { ProcStatus="C",CodeNum=_procedure.CodeNum,Fee=58,PatientPaid=paid } } } };
				foreach(bool isAll in new[] { false,true }) {
					Assert.AreEqual(left,AccountChargeRows.Read(AccountChargeRows.AskPatient(_patientDora.PatNum,false,false),ScreenPractice.ToNode(accountCharges)).GetEntriesToSelect(isAll,false,new List<PaySplit>()).Single().AmountEnd);
				}
			}
		}

		///<summary>Edit Payment, with one stored split made smaller and one added: neither is stored.</summary>
		[TestMethod]
		public void SelectProcedure_CountsTheSplitsOfTheScreen() {
			using Owed owed=new Owed();
			List<string> listTexts=CompareSelectProcedure(owed,() => {
				PaySplit paySplit=owed.PaySplitStored.Copy();
				paySplit.SplitAmt=25;
				return new List<PaySplit> { paySplit,new PaySplit { PayNum=paySplit.PayNum,PatNum=paySplit.PatNum,ProvNum=paySplit.ProvNum,ProcNum=owed.ProcedureOld.ProcNum,SplitAmt=10,DatePay=DateTime.Today } };
			},"/accountmodules/"+owed.PatientCur.PatNum+"/Charges?Scope=Patient&Planned=true&ExceptPayNum="+owed.PaySplitStored.PayNum);
			StringAssert.Contains(listTexts[1],"|100.00|20.00 : ");
			StringAssert.Contains(listTexts[2],"|60.00|35.00 : ");
		}

		///<summary>A split that was taken away on the screen no longer counts: the database still has it.</summary>
		[TestMethod]
		public void SelectProcedure_ASplitTakenAwayOnTheScreen_NoLongerCounts() {
			using Owed owed=new Owed();
			using Rig rig=new Rig(isApi:true);
			ServeCharges(rig,owed.PatientCur);
			PaySplit paySplitNew=new PaySplit { PayNum=owed.PaySplitStored.PayNum,PatNum=owed.PatientCur.PatNum,ProvNum=_provNum,SplitAmt=0 };
			InWindow(() => new FormProcSelect(owed.PatientCur.PatNum,false) { ListPaySplits=new List<PaySplit> { paySplitNew } },"FormProcSelect_Load",form => {
				WaitUntil(() => WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count>0,"the charges");
				StringAssert.EndsWith(GetRows(WindowRig.Get<GridOD>(form,"gridMain"))[1],"|60.00|60.00");
			});
		}
		#endregion Select Procedure

		#region Add Multiple Adjustments
		[TestMethod]
		public void AddMultipleAdjustments_IsTheSame_InOneCall() {
			using Owed owed=new Owed();
			List<string>[] arrayTexts=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					ServeCharges(rig,owed.PatientCur);
				}
				arrayTexts[i]=new List<string>();
				InWindow(() => new FormAdjMulti(owed.PatientCur,new List<long> { owed.ProcedureNew.ProcNum }),"FormMultiAdj_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					if(i==1) {
						WaitUntil(() => grid.ListGridRows.Count>0,"the charges");
					}
					arrayTexts[i].Add("Selected: "+string.Join(",",grid.SelectedTags<Procedure>().Select(x => x.ProcNum)));
					OpenPmsDental.UI.ListBox listTypeNeg=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listTypeNeg");
					listTypeNeg.SelectedIndex=0;
					WindowRig.Get<RadioButton>(form,"radioPercentRemBal").Checked=true;
					WindowRig.Get<Control>(form,"textAmt").Text="50";
					WindowRig.Call(form,"butAdd_Click");
					foreach(string name in new[] { "radioIncludeAll","radioAllocatedOnly" }) {
						WindowRig.Get<RadioButton>(form,name).Checked=true;
						WindowRig.Call(form,"radioCredits_Click");
						arrayTexts[i].Add(name);
						arrayTexts[i].AddRange(GetRows(grid));
					}
					if(i==1) {
						Assert.AreEqual("/accountmodules/"+owed.PatientCur.PatNum+"/Charges?Scope=Patient&Planned=false&InsuranceOverpaid=true",rig.TakeAsked(),"One call, whatever is counted.");
					}
				});
			}
			CollectionAssert.AreEqual(arrayTexts[0],arrayTexts[1],"Database:\n"+string.Join("\n",arrayTexts[0])+"\nAPI:\n"+string.Join("\n",arrayTexts[1]));
			Assert.AreEqual("Selected: "+owed.ProcedureNew.ProcNum,arrayTexts[1][0]);
			Assert.IsTrue(arrayTexts[1].Exists(x => x.EndsWith("|("+10.ToString("c")+")|"+10.ToString("c")) || x.EndsWith("|"+(-10).ToString("c")+"|"+10.ToString("c"))),string.Join("\n",arrayTexts[1]));
		}

		///<summary>Refused in the same words; the answer has it, so nothing is asked.</summary>
		[TestMethod]
		public void AddMultipleAdjustments_AProcedureOfAnOrthoCase_IsRefusedBothWays() {
			using Owed owed=new Owed();
			long orthoProcLinkNum=Crud.OrthoProcLinkCrud.Insert(new OrthoProcLink { OrthoCaseNum=1,ProcNum=owed.ProcedureNew.ProcNum,ProcLinkType=OrthoProcType.Visit });
			owed.Add(orthoProcLinkNum,x => Crud.OrthoProcLinkCrud.Delete(x));
			string[] arrayMessages=new string[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					ServeCharges(rig,owed.PatientCur);
				}
				arrayMessages[i]=string.Join("\n",InWindow(() => new FormAdjMulti(owed.PatientCur,new List<long> { owed.ProcedureNew.ProcNum }),"FormMultiAdj_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count>0,"the charges");
					rig.Kit?.Server.ClearRequests();
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listTypeNeg").SelectedIndex=0;
					WindowRig.Get<Control>(form,"textAmt").Text="5";
					int count=grid.ListGridRows.Count;
					WindowRig.Call(form,"butAdd_Click");
					Assert.AreEqual(count,grid.ListGridRows.Count);
					if(i==1) {
						Assert.AreEqual("",rig.TakeAsked());
					}
				}));
			}
			StringAssert.Contains(arrayMessages[0],"attached to an ortho case");
			Assert.AreEqual(arrayMessages[0],arrayMessages[1]);
		}

		///<summary>No to the question about more than what remains: nothing is saved, and the window stays open for another amount.</summary>
		[TestMethod]
		public void AddMultipleAdjustments_NoToMoreThanWhatRemains_StaysOpen() {
			using Owed owed=new Owed();
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					ServeCharges(rig,owed.PatientCur);
				}
				List<string> listMessages=InWindow(() => new FormAdjMulti(owed.PatientCur,new List<long> { owed.ProcedureNew.ProcNum }),"FormMultiAdj_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count>0,"the charges");
					rig.Kit?.Server.ClearRequests();
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listTypeNeg").SelectedIndex=0;
					WindowRig.Get<Control>(form,"textAmt").Text="500";
					WindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.None,form.DialogResult);
					if(i==1) {
						Assert.AreEqual("",rig.TakeAsked());
					}
				});
				Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],"is negative. Continue?");
			}
		}

		///<summary>A save that got no answer may have been done: the window asks before it closes, as Edit Payment does. What was saved, and a window that has saved nothing, close without a word.</summary>
		[TestMethod]
		public void AWindowWhoseSaveGotNoAnswer_AsksBeforeItCloses() {
			using Owed owed=new Owed();
			foreach((string name,Func<Form> funcMake,Func<Form,object> funcGetSaved,string text) in new (string,Func<Form>,Func<Form,object>,string)[] {
				("Edit Adjustment",() => new FormAdjust(owed.PatientCur,new Adjustment { PatNum=owed.PatientCur.PatNum }) { IsNew=true },x => WindowRig.Get<object>(x,"_adjustment"),"Press Save again"),
				("Add Multiple Adjustments",() => new FormAdjMulti(owed.PatientCur),x => x,"Press Save again"),
				("Repeating Charge",() => new FormRepeatChargeEdit(new RepeatCharge { PatNum=owed.PatientCur.PatNum }) { IsNew=true },x => WindowRig.Get<object>(x,"_repeatCharge"),"Press Save again"),
				("Add Manual",() => new FormRepeatChargeEdit(new RepeatCharge { PatNum=owed.PatientCur.PatNum }),x => x,"The last Add Manual got no answer") })
			{
				using Rig rig=new Rig(isApi:true);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger;
				bool Closes(bool isLost,DialogResult dialogResult,out List<string> listMessages) {
					bool isClosed=false;
					listMessages=WindowRig.Run(() => {
						using Form form=funcMake();
						form.StartPosition=FormStartPosition.Manual;
						form.Location=new System.Drawing.Point(-6000,0);
						if(isLost) {
							ApiRows.FuncGetSessionOverride!().KeptSaves.Keep(funcGetSaved(form),new ApiKeptSave("saved","",new JsonObject()));
						}
						form.DialogResult=dialogResult;
						FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
						form.GetType().GetMethod("OnFormClosing",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,new object[] { formClosingEventArgs });
						isClosed=!formClosingEventArgs.Cancel;
					},x => {
						if(!string.Join(" ",x.Controls.Cast<Control>().Select(y => y.Text)).Contains("Close the window all the same?")) {
							return false;
						}
						x.GetType().GetMethod("Answer",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)!.Invoke(x,new object[] { DialogResult.No });
						return true;
					});
					return isClosed;
				}
				Assert.IsFalse(Closes(isLost:true,DialogResult.Cancel,out List<string> listAsked),name);
				StringAssert.Contains(listAsked.Single(),text,name);
				Assert.IsTrue(Closes(isLost:true,DialogResult.OK,out listAsked) && listAsked.Count==0,name);
				Assert.IsTrue(Closes(isLost:false,DialogResult.Cancel,out listAsked) && listAsked.Count==0,name);
			}
		}
		#endregion Add Multiple Adjustments

		#region Income Transfer Manager
		///<summary>Somebody without the right to make a payment sees what insurance paid by total, which nobody has transferred: one row for each claim, patient, provider and clinic.</summary>
		[TestMethod]
		public void IncomeTransferManager_WhatInsurancePaidByTotal_IsAmongTheCharges() {
			using Rig rig=new Rig(isApi:true);
			AccountChargesClaimPaysAsTotalItem Make(long claimProcNum,long claimNum,decimal amount) => new AccountChargesClaimPaysAsTotalItem { ClaimProcNum=claimProcNum,ClaimNum=claimNum,PatNum=_patientDora.PatNum,
				ProvNum=_provNum,Date=DateOnly.FromDateTime(DateTime.Today),Amount=amount };
			AccountCharges accountCharges=new AccountCharges { PatNum=_patientDora.PatNum,Scope="Family",IsTransfer=true,CanTransfer=false,CanTransferFifo=false,Covers=new Covers { PatNums=new List<long> { _patientDora.PatNum } },
				ClaimPaysAsTotal=new List<AccountChargesClaimPaysAsTotalItem> { Make(3,8,5),Make(1,7,30),Make(2,7,-10),Make(4,9,4),Make(5,9,-4) } };
			List<AccountEntry> listAccountEntries=AccountChargeRows.Read(AccountChargeRows.AskTransfer(_patientDora.PatNum,DateTime.Today),ScreenPractice.ToNode(accountCharges)).GetEntriesOfTransfer();
			CollectionAssert.AreEqual(new[] { "PayAsTotal 7 -20","PayAsTotal 8 -5" },listAccountEntries.Select(x => x.TagTypeName+" "+((PayAsTotal)x.Tag).ClaimNum+" "+x.AmountEnd.ToString("0")).ToArray());
			Assert.AreEqual(_patientDora.PatNum+" "+_provNum+" "+DateTime.Today,listAccountEntries[0].PatNum+" "+listAccountEntries[0].ProvNum+" "+listAccountEntries[0].Date);
		}

		[TestMethod]
		public void IncomeTransferManager_IsTheSame_InOneCallForEachGrid() {
			using Owed owed=new Owed();
			owed.AddPlan();
			owed.AddSplit(owed.AddPayment(50,payType:1),50,0,owed.AddProvider("DocT"));
			owed.AddPayment(0,payType:0);
			List<string>[] arrayTexts=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					ServeCharges(rig,owed.PatientCur);
					rig.Kit!.Api.Serve(ApiOperations.TransferClaimsPayAsTotal,call => ScreenPractice.ToNode(new TransferClaimsPayAsTotalResponse()));
				}
				arrayTexts[i]=new List<string>();
				InWindow(() => new FormIncomeTransferManage(Patients.GetFamily(owed.PatientCur.PatNum),owed.PatientCur),"FormIncomeTransferManage_Load",form => {
					GridOD gridImbalances=WindowRig.Get<GridOD>(form,"gridImbalances");
					GridOD gridTransfers=WindowRig.Get<GridOD>(form,"gridTransfers");
					if(i==1) {
						WaitUntil(() => gridImbalances.ListGridRows.Count>0 && gridTransfers.ListGridRows.Count>0,"the charges and the transfers");
						List<string> listAsked=rig.TakeAsked().Split('\n').Where(x => !x.StartsWith("POST ")).Order().ToList();
						CollectionAssert.AreEqual(new[] { "/accountmodules/"+owed.PatientCur.PatNum+"/Charges?Transfer=true&AsOf="+ToDate(DateTime.Today),"/payments?PatNums="+owed.PatientCur.PatNum+"&PayType=0" },listAsked,
							string.Join("\n",listAsked));
						Assert.IsTrue(WindowRig.Get<Control>(form,"butTransfer").Enabled);
						Assert.IsFalse(WindowRig.Get<Control>(form,"butFIFO").Enabled,"The API says that it would move nothing.");
					}
					arrayTexts[i].AddRange(GetRows(gridTransfers));
					arrayTexts[i].AddRange(GetRows(gridImbalances));
					OpenPmsDental.UI.CheckBox checkShowBreakdown=WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkShowBreakdown");
					checkShowBreakdown.Checked=true;
					WindowRig.Call(form,"checkShowBreakdown_CheckedChanged");
					arrayTexts[i].AddRange(GetRows(gridImbalances));
					if(i==1) {
						Assert.AreEqual("",rig.TakeAsked(),"The breakdown is in the answer.");
					}
				});
			}
			CollectionAssert.AreEqual(arrayTexts[0],arrayTexts[1],"Database:\n"+string.Join("\n",arrayTexts[0])+"\nAPI:\n"+string.Join("\n",arrayTexts[1]));
			StringAssert.Contains(string.Join("\n",arrayTexts[1]),"DocT|Fay Sampleton|");
			StringAssert.Contains(string.Join("\n",arrayTexts[1]),"Interest","A plan's charge.");
		}

		///<summary>The claims are the API's too: what insurance paid by total goes onto the procedures as the window opens.</summary>
		private static void OpenIncomeTransfer(Owed owed,Func<TransferClaimsPayAsTotalResponse> funcTransfer,Action<Rig,FormIncomeTransferManage> action,Action<List<string>> actionMessages) {
			using Rig rig=new Rig(isApi:true);
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger || x==ApiArea.Claims;
			ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
			try {
				Assert.IsTrue(Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today,true),"Without the right nothing is transferred.");
				ServeCharges(rig,owed.PatientCur);
				rig.Practice.PathInSaves=PathCharges(owed.PatientCur);
				rig.Kit!.Api.Serve(ApiOperations.TransferClaimsPayAsTotal,call => ScreenPractice.ToNode(funcTransfer()));
				Family family=Patients.GetFamily(owed.PatientCur.PatNum);
				rig.TakeAsked();
				actionMessages(InWindow(() => new FormIncomeTransferManage(family,owed.PatientCur),"FormIncomeTransferManage_Load",form => action(rig,form)));
			}
			finally {
				ApiClaims.FuncGetSessionOverride=null;
			}
		}

		private static string AskedCharges(Patient patient) {
			return "/accountmodules/"+patient.PatNum+"/Charges?Transfer=true&AsOf="+ToDate(DateTime.Today);
		}

		///<summary>CLICKS: the window waited for the save, then asked for the charges. Now the save is sent beside the question for the transfers, brings the charges, and the window waits for nothing.</summary>
		[TestMethod]
		public void IncomeTransferManager_TheSaveAsItOpens_BringsTheCharges_AndTheWindowDoesNotWait() {
			using Owed owed=new Owed();
			owed.AddPayment(0,payType:0);
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			OpenIncomeTransfer(owed,() => {
				Assert.IsTrue(manualResetEventSlim.Wait(TimeSpan.FromSeconds(20)),"The window waits for its save.");
				return new TransferClaimsPayAsTotalResponse();
			},(rig,form) => {
				GridOD gridImbalances=WindowRig.Get<GridOD>(form,"gridImbalances");
				WaitUntil(() => WindowRig.Get<GridOD>(form,"gridTransfers").ListGridRows.Count==1,"the transfers, which do not wait for the save");
				Assert.AreEqual(0,gridImbalances.ListGridRows.Count);
				Assert.IsFalse(WindowRig.Get<Control>(form,"butTransfer").Enabled);
				manualResetEventSlim.Set();
				WaitUntil(() => gridImbalances.ListGridRows.Count>0,"the charges");
				Pump();
				Assert.AreEqual("getAccountCharges?PatNum="+owed.PatientCur.PatNum+"&Transfer=true&AsOf="+ToDate(DateTime.Today),
					Uri.UnescapeDataString(rig.Kit!.Server.GetRequests().Single(x => x.Method=="POST").GetHeader("Openpms-Screen")));
				CollectionAssert.AreEqual(new[] { "/payments?PatNums="+owed.PatientCur.PatNum+"&PayType=0","POST /claimprocs/TransferPayAsTotal" },rig.TakeAsked().Split('\n').Order(StringComparer.Ordinal).ToArray());
				WindowRig.Get<DateTimePicker>(form,"datePickerAsOf").Value=DateTime.Today.AddDays(-1);
				WindowRig.Call(form,"RefreshWindow");
				Pump();
				Assert.IsFalse(rig.TakeAsked().Contains("POST "),"Once, as the window opens.");
			},listMessages => Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages)));
		}

		///<summary>Money of a claim without procedures becomes a payment, which belongs among the transfers: they were asked for before it was there.</summary>
		[TestMethod]
		public void IncomeTransferManager_APaymentMadeAsItOpens_IsAmongTheTransfers() {
			using Owed owed=new Owed();
			OpenIncomeTransfer(owed,() => ListsPractice.FromDatabase(() => new TransferClaimsPayAsTotalResponse { PaymentNums=new List<long> { owed.AddPayment(0,payType:0) },PaySplitNums=new List<long> { 990001 } }),
				(rig,form) => {
					WaitUntil(() => WindowRig.Get<GridOD>(form,"gridImbalances").ListGridRows.Count>0 && WindowRig.Get<GridOD>(form,"gridTransfers").ListGridRows.Count==1,"the payment that the save made");
					Pump();
					Assert.AreEqual(2,rig.TakeAsked().Split('\n').Count(x => x.StartsWith("/payments?")),"Once beside the save, and once after it.");
				},
				listMessages => Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages)));
		}

		///<summary>It is said, and the window has the account as it is.</summary>
		[TestMethod]
		public void IncomeTransferManager_TheSaveAsItOpens_Refused_IsSaid_AndTheChargesAreThere() {
			using Owed owed=new Owed();
			OpenIncomeTransfer(owed,() => throw new FakeSetupListsApi.Refusal(422,"validation_failed","Not this one."),(rig,form) => {
				WaitUntil(() => WindowRig.Get<GridOD>(form,"gridImbalances").ListGridRows.Count>0,"the charges");
				Pump();
				CollectionAssert.Contains(rig.TakeAsked().Split('\n'),AskedCharges(owed.PatientCur));
			},listMessages => Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages)));
		}
		#endregion Income Transfer Manager
	}
}
