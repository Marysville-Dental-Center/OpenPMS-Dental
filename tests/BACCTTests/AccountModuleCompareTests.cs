// READS-RD6 (docs/port-notes/READS-RD6.md): the tables of the Account made from the OpenPMS API's answer against those read from the database, column by column, for the same records. The facts of the
// answer are worked out by hand, so both ways are held against them. On the scratch database; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.Rows;
using ApiAccountEntry=OpenPmsDentalBusiness.Api.AccountEntry;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using Statement=OpenPmsDentalBusiness.Statement;

namespace BACCTTests {
	[TestClass]
	public class AccountModuleCompareTests {
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull };
		private readonly Dictionary<PrefName,string> _dictPrefsBefore=new Dictionary<PrefName,string>();

		[TestInitialize]
		public void TestInitialize() {
			TestDbAssembly.ConnectOrSkip();
			SalesTaxData.EnsureCodes();
			foreach(PrefName prefName in new[] { PrefName.PayPlansVersion,PrefName.AccountShowPaymentNums,PrefName.BalancesDontSubtractIns,PrefName.InsWriteoffDescript }) {
				_dictPrefsBefore[prefName]=PrefC.GetString(prefName);
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			foreach(KeyValuePair<PrefName,string> pref in _dictPrefsBefore) {
				Prefs.UpdateRaw(pref.Key.ToString(),pref.Value);
			}
			if(_dictPrefsBefore.Count>0) {
				Prefs.RefreshCache();
			}
		}

		private static DateOnly Day(int daysAgo) {
			return DateOnly.FromDateTime(DateTime.Today.AddDays(-daysAgo));
		}

		internal static Payment AddPayment(Patient patientPayer,long payType,double payAmt,int daysAgo,string checkNum,string payNote,params PaySplit[] arraySplits) {
			Payment payment=new Payment { PatNum=patientPayer.PatNum,PayType=payType,PayAmt=payAmt,PayDate=DateTime.Today.AddDays(-daysAgo),CheckNum=checkNum,PayNote=payNote };
			payment.PayNum=OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(payment);
			foreach(PaySplit paySplit in arraySplits) {
				paySplit.PayNum=payment.PayNum;
				paySplit.DatePay=payment.PayDate;
				paySplit.ProcDate=payment.PayDate;
				paySplit.ProvNum=SalesTaxData.ProvNumDefault();
				paySplit.SplitNum=OpenPmsDentalBusiness.Crud.PaySplitCrud.Insert(paySplit);
			}
			return payment;
		}

		internal static ClaimProc AddClaimProc(InsPlan insPlan,InsSub insSub,Patient patient,Procedure? procedure,Claim? claim,ClaimProcStatus claimProcStatus,Action<ClaimProc> action) {
			ClaimProc claimProc=new ClaimProc {
				ClaimNum=claim?.ClaimNum??0,ProcNum=procedure?.ProcNum??0,PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,ProvNum=SalesTaxData.ProvNumDefault(),Status=claimProcStatus,
				AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,InsEstTotalOverride=-1,ProcDate=procedure?.ProcDate??claim!.DateService,DateCP=procedure?.ProcDate??claim!.DateService,LineNumber=1,
			};
			action(claimProc);
			claimProc.ClaimProcNum=OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(claimProc);
			return claimProc;
		}

		internal static Claim AddClaim(InsPlan insPlan,InsSub insSub,Patient patient,string claimType,string claimStatus,int daysAgo,Action<Claim> action) {
			Claim claim=new Claim {
				PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType=claimType,ClaimStatus=claimStatus,DateService=DateTime.Today.AddDays(-daysAgo),
				DateSent=DateTime.Today.AddDays(-daysAgo),ProvTreat=SalesTaxData.ProvNumDefault(),ProvBill=SalesTaxData.ProvNumDefault(),ReasonUnderPaid="",
			};
			action(claim);
			claim.ClaimNum=OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(claim);
			return claim;
		}

		internal static JsonNode? ToNode(object value) {
			return JsonSerializer.SerializeToNode(value,value.GetType(),_jsonSerializerOptions);
		}

		private static PatientNames ToNames(Patient patient) {
			return new PatientNames { PatNum=patient.PatNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI??"",Preferred=patient.Preferred??"" };
		}

		///<summary>With the running balance, as the service works it out over all entries.</summary>
		internal static JsonObject ToAnswer(Family family,PatientNote patientNote,IEnumerable<ApiAccountEntry> entries,AccountModuleAging aging,Action<JsonObject>? action=null) {
			decimal balance=0;
			List<ApiAccountEntry> listEntries=entries.ToList();
			foreach(ApiAccountEntry entry in listEntries) {
				balance+=(entry.Charge??0)-(entry.Credit??0);
				entry.Balance=balance;
			}
			JsonArray ToArray(IEnumerable<object> values) {
				return new JsonArray(values.Select(ToNode).ToArray());
			}
			JsonObject jsonObject=new JsonObject {
				["PatNum"]=family.ListPats[0].PatNum,["IsFamily"]=false,["ETags"]=new JsonArray(),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },
				["Family"]=new JsonObject { ["Guarantor"]=family.ListPats[0].PatNum,["Members"]=new JsonArray(family.ListPats.Select(x => (JsonNode)ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),x)).ToArray()) },
				["MemberFacts"]=ToArray(family.ListPats.Select(x => new PatientMemberFacts { PatNum=x.PatNum })),
				["OtherPatients"]=new JsonArray(),["PatientNote"]=ApiRowValues.ToJson(ApiRowTables.Get<PatientNote>(),patientNote),["Aging"]=ToNode(aging),
				["InsEstimates"]=new JsonArray(),["Unearned"]=new JsonArray(),["ProblemProcs"]=new JsonArray(),["PayPlans"]=new JsonArray(),["RepeatCharges"]=new JsonArray(),
				["Balances"]=ToArray(family.ListPats.Select(x => new AccountModuleBalancesItem { PatNum=x.PatNum,Balance=x.PatNum==family.ListPats[0].PatNum ? balance : 0 })),
				["Entries"]=ToArray(listEntries),
			};
			foreach(JsonNode? jsonNode in jsonObject["MemberFacts"]!.AsArray()) {//required, though it may be null
				jsonNode!["AgeYears"]=null;
				jsonNode["AgeMonths"]=null;
			}
			action?.Invoke(jsonObject);
			return jsonObject;
		}

		private static string ToText(object value) {
			return value is DBNull ? "(null)" : value is DateTime dateTime ? dateTime.ToString("s",CultureInfo.InvariantCulture)
				: value is decimal number ? number.ToString("0.00",CultureInfo.InvariantCulture) : value.ToString()!;
		}

		///<summary>dateTimeSort is what the database's way sorts by; the answer is sorted.</summary>
		internal static void AssertSame(DataTable tableDatabase,DataTable tableApi,params string[] arrayLeftOut) {
			AssertSame(tableDatabase,tableApi,false,arrayLeftOut);
		}

		///<summary>isNullBlank: whoever shows the table takes both for blank.</summary>
		internal static void AssertSame(DataTable tableDatabase,DataTable tableApi,bool isNullBlank,params string[] arrayLeftOut) {
			CollectionAssert.AreEqual(tableDatabase.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToList(),tableApi.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToList());
			string GetKinds(DataTable table) {
				return string.Join("\r\n",table.Select().Select(x => table.Columns.Contains("description") ? x["date"]+" "+x["description"].ToString()!.Split('\r')[0] : x[0].ToString()));
			}
			Assert.AreEqual(GetKinds(tableDatabase),GetKinds(tableApi),"the rows");
			List<string> listProblems=new List<string>();
			for(int i=0;i<tableDatabase.Rows.Count;i++) {
				for(int c=0;c<tableDatabase.Columns.Count;c++) {
					string textDatabase=ToText(isNullBlank && tableDatabase.Rows[i][c] is DBNull ? "" : tableDatabase.Rows[i][c]);
					string textApi=ToText(isNullBlank && tableApi.Rows[i][c] is DBNull ? "" : tableApi.Rows[i][c]);
					if(textDatabase!=textApi && tableDatabase.Columns[c].ColumnName!="dateTimeSort" && !arrayLeftOut.Contains(tableDatabase.Columns[c].ColumnName)) {
						listProblems.Add("row "+i+", "+tableDatabase.Columns[c].ColumnName+": the database <"+textDatabase+">, the API <"+textApi+">");
					}
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listProblems));
		}

		private static AccountModules.LoadData GetAll(Patient patient,DateTime dateFrom,bool isShowingBreakdown) {
			return AccountModules.GetAll(patient.PatNum,dateFrom,DateTime.Today.AddDays(1),intermingled:false,showProcBreakdown:isShowingBreakdown,showPayNotes:true,showAdjNotes:true,doMakeSecLog:false,doGetOrtho:false);
		}

		[TestMethod]
		[DataRow(true,false,false,"")]
		[DataRow(false,true,true,"Contractual")]
		public void Account_FromTheAnswer_EveryColumnAsFromTheDatabase(bool isShowingBreakdown,bool isShowingNumbers,bool isBalanceWithoutIns,string nameWriteOff) {
			Prefs.UpdateInt(PrefName.PayPlansVersion,(int)PayPlanVersions.AgeCreditsAndDebits);
			Prefs.UpdateBool(PrefName.AccountShowPaymentNums,isShowingNumbers);
			Prefs.UpdateBool(PrefName.BalancesDontSubtractIns,isBalanceWithoutIns);
			Prefs.UpdateString(PrefName.InsWriteoffDescript,nameWriteOff);
			long provNum=SalesTaxData.ProvNumDefault();
			Patient patient=SalesTaxData.CreatePatient("Comparison");
			Patient patientOther=SalesTaxData.CreatePatient("Otherfamily");
			(InsPlan insPlan,InsSub insSub,PatPlan _)=SalesTaxData.AddInsurance(patient);
			List<ApiAccountEntry> listEntries=new List<ApiAccountEntry>();
			ApiAccountEntry Add(string type,int daysAgo,decimal charge,decimal credit,bool isWithProvider=true) {
				ApiAccountEntry entry=new ApiAccountEntry { Type=type,PatNum=patient.PatNum,Date=Day(daysAgo),ProvNum=isWithProvider ? provNum : (long?)null,Charge=charge==0 ? (decimal?)null : charge,
					Credit=credit==0 ? (decimal?)null : credit };
				listEntries.Add(entry);
				return entry;
			}
			AccountEntryProcedureBreakdown? MakeBreakdown(decimal patPaid,decimal adjustments,decimal insPaid,decimal writeOff,decimal insEst,decimal patPortion) {
				return !isShowingBreakdown ? null : new AccountEntryProcedureBreakdown { PatPaid=patPaid,Adjustments=adjustments,InsPaid=insPaid,WriteOff=writeOff,InsEst=insEst,PatPortion=patPortion };
			}
			//A procedure of two units on a claim that was sent, partly paid, with an adjustment
			Procedure procedure1=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,100,ProcStat.C,DateTime.Today.AddDays(-40));
			DataCore.NonQ("UPDATE procedurelog SET UnitQty=2,BillingNote='Sample billing note',ToothNum='3',Surf='MO' WHERE ProcNum="+procedure1.ProcNum);
			Add("Procedure",40,200,0).Procedure=new AccountEntryProcedure { ProcNum=procedure1.ProcNum,CodeNum=procedure1.CodeNum,ToothNum="3",Surf="MO",BillingNote="Sample billing note",
				Breakdown=MakeBreakdown(30,10,0,5,80,125) };
			//One for the medical plan, on a claim that was received
			Procedure procedure2=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,100,ProcStat.C,DateTime.Today.AddDays(-39));
			DataCore.NonQ("UPDATE procedurelog SET MedicalCode='ZMED1',ToothRange='4,5' WHERE ProcNum="+procedure2.ProcNum);
			Add("Procedure",39,100,0).Procedure=new AccountEntryProcedure { ProcNum=procedure2.ProcNum,CodeNum=procedure2.CodeNum,ToothRange="4,5",IsMedical=true,Breakdown=MakeBreakdown(0,0,60,7,0,33) };
			//One that is on no claim yet, and one that is not to be billed; an invoice has it
			Procedure procedure3=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,50,ProcStat.C,DateTime.Today.AddDays(-38));
			AddClaimProc(insPlan,insSub,patient,procedure3,null,ClaimProcStatus.Estimate,x => { });
			Add("Procedure",38,50,0).Procedure=new AccountEntryProcedure { ProcNum=procedure3.ProcNum,CodeNum=procedure3.CodeNum,IsUnsent=true,Breakdown=MakeBreakdown(0,0,0,0,0,50) };
			Procedure procedure4=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_NOBILL,60,ProcStat.C,DateTime.Today.AddDays(-37));
			AddClaimProc(insPlan,insSub,patient,procedure4,null,ClaimProcStatus.Estimate,x => x.NoBillIns=true);
			DataCore.NonQ("UPDATE procedurelog SET StatementNum=987654 WHERE ProcNum="+procedure4.ProcNum);
			Add("Procedure",37,60,0).Procedure=new AccountEntryProcedure { ProcNum=procedure4.ProcNum,CodeNum=procedure4.CodeNum,NoBillIns=true,StatementNum=987654,Breakdown=MakeBreakdown(0,0,0,0,0,60) };
			//Adjustments: of a procedure, and of none with a note and a payment on it
			long adjType=SalesTaxData.OtherAdjType();
			Adjustment adjustment1=SalesTaxData.CreateAdjustment(patient,10,DateTime.Today.AddDays(-36),adjType,procedure1.ProcNum);
			ApiAccountEntry entryAdjustment1=Add("Adjustment",36,10,0);
			entryAdjustment1.ProcNums=new List<long> { procedure1.ProcNum };
			entryAdjustment1.Adjustment=new AccountEntryAdjustment { AdjNum=adjustment1.AdjNum,AdjType=adjType };
			Adjustment adjustment2=SalesTaxData.CreateAdjustment(patient,-15,DateTime.Today.AddDays(-35),adjType);
			DataCore.NonQ("UPDATE adjustment SET AdjNote='Courtesy' WHERE AdjNum="+adjustment2.AdjNum);
			Add("Adjustment",35,0,15).Adjustment=new AccountEntryAdjustment { AdjNum=adjustment2.AdjNum,AdjType=adjType,AdjNote="Courtesy",PatPaid=4 };
			//Payments: by somebody of another family and split, a transfer, one for another family, unearned money
			long payType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum;
			long unearnedType=Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true).First(x => x.ItemValue=="").DefNum;
			Payment payment1=AddPayment(patientOther,payType,50,34,"1001","Sample payment note",new PaySplit { PatNum=patient.PatNum,SplitAmt=30,ProcNum=procedure1.ProcNum },
				new PaySplit { PatNum=patient.PatNum,SplitAmt=4,AdjNum=adjustment2.AdjNum },new PaySplit { PatNum=patientOther.PatNum,SplitAmt=16 });
			ApiAccountEntry entryPayment1=Add("Payment",34,0,34);
			entryPayment1.ProcNums=new List<long> { procedure1.ProcNum };
			entryPayment1.AdjNums=new List<long> { adjustment2.AdjNum };
			entryPayment1.Payment=new AccountEntryPayment { PayNum=payment1.PayNum,PatNum=patientOther.PatNum,PayAmt=50,PayType=payType,CheckNum="1001",PayNote="Sample payment note" };
			Payment payment2=AddPayment(patient,0,0,33,"","Moved to the right account",new PaySplit { PatNum=patient.PatNum,SplitAmt=12 });
			Add("Payment",33,0,12).Payment=new AccountEntryPayment { PayNum=payment2.PayNum,PatNum=patient.PatNum,PayNote="Moved to the right account" };
			Payment payment3=AddPayment(patient,payType,25,32,"","",new PaySplit { PatNum=patientOther.PatNum,SplitAmt=25 });
			Add("Payment",32,0,0).Payment=new AccountEntryPayment { PayNum=payment3.PayNum,PatNum=patient.PatNum,PayAmt=25,PayType=payType,IsToOtherFamily=true };
			Payment payment4=AddPayment(patient,payType,40,31,"","",new PaySplit { PatNum=patient.PatNum,SplitAmt=40,UnearnedType=unearnedType });
			Add("Payment",31,0,40).Payment=new AccountEntryPayment { PayNum=payment4.PayNum,PatNum=patient.PatNum,PayAmt=40,PayType=payType,UnearnedType=unearnedType };
			//Claims
			Claim claim1=AddClaim(insPlan,insSub,patient,"P","S",30,x => { x.ClaimFee=200;x.InsPayEst=80;x.WriteOff=5; });
			AddClaimProc(insPlan,insSub,patient,procedure1,claim1,ClaimProcStatus.NotReceived,x => { x.FeeBilled=200;x.InsPayEst=80;x.WriteOff=5; });
			ApiAccountEntry entryClaim1=Add("Claim",30,0,0);
			entryClaim1.ProcNums=new List<long> { procedure1.ProcNum };
			entryClaim1.Claim=new AccountEntryClaim { ClaimNum=claim1.ClaimNum,ClaimType="P",ClaimStatus="S",CarrierNum=insPlan.CarrierNum,DateSent=Day(30),ClaimFee=200,InsPayEst=80,WriteOff=5,PatPortion=125 };
			Claim claim2=AddClaim(insPlan,insSub,patient,"S","R",29,x => { x.ClaimFee=100;x.InsPayAmt=60;x.WriteOff=7;x.DedApplied=11;x.DateReceived=DateTime.Today.AddDays(-28);x.ReasonUnderPaid="Sample reason"; });
			AddClaimProc(insPlan,insSub,patient,procedure2,claim2,ClaimProcStatus.Received,x => { x.FeeBilled=100;x.InsPayAmt=60;x.WriteOff=7;x.DateCP=DateTime.Today.AddDays(-28); });
			ApiAccountEntry entryClaim2=Add("Claim",29,0,0);
			entryClaim2.ProcNums=new List<long> { procedure2.ProcNum };
			entryClaim2.Claim=new AccountEntryClaim { ClaimNum=claim2.ClaimNum,ClaimType="S",ClaimStatus="R",CarrierNum=insPlan.CarrierNum,DateSent=Day(29),DateReceived=Day(28),ClaimFee=100,InsPayAmt=60,WriteOff=7,
				DedApplied=11,ReasonUnderPaid="Sample reason" };
			//What insurance paid, and an overpayment
			Add("InsPayment",28,0,67).InsPayment=new AccountEntryInsPayment { ClaimNum=claim2.ClaimNum,ProcDate=Day(39),InsPayAmt=60,WriteOff=7,IsNotFinalized=true };
			AddClaimProc(insPlan,insSub,patient,null,claim2,ClaimProcStatus.Received,x => { x.IsOverpay=true;x.InsEstTotalOverride=-22;x.DateCP=DateTime.Today.AddDays(-27); });
			Add("InsPayment",27,0,0).InsPayment=new AccountEntryInsPayment { ClaimNum=claim2.ClaimNum,ProcDate=Day(29),Overpaid=-22 };
			//Payment plans: the patient's with a charge, a credit and a payment; the insurance's
			PayPlan AddPayPlan(long planNum,int daysAgo) {
				PayPlan payPlan=new PayPlan { PatNum=patient.PatNum,Guarantor=patient.PatNum,PayPlanDate=DateTime.Today.AddDays(-daysAgo),PlanNum=planNum,InsSubNum=planNum==0 ? 0 : insSub.InsSubNum,Note="",Signature="" };
				payPlan.PayPlanNum=OpenPmsDentalBusiness.Crud.PayPlanCrud.Insert(payPlan);
				return payPlan;
			}
			PayPlanCharge AddCharge(PayPlan payPlan,PayPlanChargeType payPlanChargeType,int daysAgo,double principal,double interest,string note,long procNum) {
				PayPlanCharge payPlanCharge=new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,ChargeType=payPlanChargeType,ChargeDate=DateTime.Today.AddDays(-daysAgo),
					Principal=principal,Interest=interest,Note=note,ProvNum=provNum,ProcNum=procNum };
				payPlanCharge.PayPlanChargeNum=OpenPmsDentalBusiness.Crud.PayPlanChargeCrud.Insert(payPlanCharge);
				return payPlanCharge;
			}
			PayPlan payPlan1=AddPayPlan(0,26);
			PayPlanCharge payPlanCharge1=AddCharge(payPlan1,PayPlanChargeType.Debit,26,50,2,"Sample charge",0);
			Add("PayPlanCharge",26,52,0).PayPlan=new AccountEntryPayPlan { PayPlanNum=payPlan1.PayPlanNum,PayPlanChargeNum=payPlanCharge1.PayPlanChargeNum,PatNum=patient.PatNum,Principal=50,Interest=2,Note="Sample charge" };
			PayPlanCharge payPlanCharge2=AddCharge(payPlan1,PayPlanChargeType.Credit,25,50,0,"Sample credit",procedure3.ProcNum);
			ApiAccountEntry entryCredit=Add("PayPlanCredit",25,0,50);
			entryCredit.ProcNums=new List<long> { procedure3.ProcNum };
			entryCredit.PayPlan=new AccountEntryPayPlan { PayPlanNum=payPlan1.PayPlanNum,PayPlanChargeNum=payPlanCharge2.PayPlanChargeNum,PatNum=patient.PatNum,Principal=50,Note="Sample credit" };
			PayPlan payPlan2=AddPayPlan(insPlan.PlanNum,24);
			PayPlanCharge payPlanCharge3=AddCharge(payPlan2,PayPlanChargeType.Credit,24,8,0,"",0);
			Add("PayPlanCredit",24,0,8).PayPlan=new AccountEntryPayPlan { PayPlanNum=payPlan2.PayPlanNum,PayPlanChargeNum=payPlanCharge3.PayPlanChargeNum,PatNum=patient.PatNum,CarrierNum=insPlan.CarrierNum,Principal=8 };
			Payment payment5=AddPayment(patient,payType,20,23,"","",new PaySplit { PatNum=patient.PatNum,SplitAmt=20,PayPlanNum=payPlan1.PayPlanNum });
			Add("Payment",23,0,20).Payment=new AccountEntryPayment { PayNum=payment5.PayNum,PatNum=patient.PatNum,PayAmt=20,PayType=payType,PayPlanNum=payPlan1.PayPlanNum };
			InstallmentPlan installmentPlan=new InstallmentPlan { PatNum=patient.PatNum,DateAgreement=DateTime.Today.AddDays(-22),DateFirstPayment=DateTime.Today,MonthlyPayment=25,Note="" };
			installmentPlan.InstallmentPlanNum=OpenPmsDentalBusiness.Crud.InstallmentPlanCrud.Insert(installmentPlan);
			AccountPayPlan[] arrayPayPlans=new[] {
				new AccountPayPlan { Type="Patient",PayPlanNum=payPlan1.PayPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,Date=Day(26),Principal=50,TotalCost=52,Paid=20,PrincipalPaid=18,Balance=32,Due=32,
					AccumulatedDue=52 },
				new AccountPayPlan { Type="Insurance",PayPlanNum=payPlan2.PayPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,CarrierNum=insPlan.CarrierNum,Date=Day(24) },
				new AccountPayPlan { Type="Installment",InstallmentPlanNum=installmentPlan.InstallmentPlanNum,PatNum=patient.PatNum,Date=Day(22),Due=25 },
			};
			//A statement and an invoice that is not sent
			Statement AddStatement(StatementMode statementMode,bool isSent,bool isInvoice,int daysAgo) {
				Statement statement=new Statement { PatNum=patient.PatNum,DateSent=DateTime.Today.AddDays(-daysAgo),Mode_=statementMode,IsSent=isSent,IsInvoice=isInvoice,Note="",NoteBold="" };
				statement.StatementNum=OpenPmsDentalBusiness.Crud.StatementCrud.Insert(statement);
				return statement;
			}
			Statement statement1=AddStatement(StatementMode.InPerson,true,false,21);
			Add("Statement",21,0,0,false).Statement=new AccountEntryStatement { StatementNum=statement1.StatementNum,Mode="InPerson",IsSent=true };
			Statement statement2=AddStatement(StatementMode.Email,false,true,20);
			Add("Statement",20,0,0,false).Statement=new AccountEntryStatement { StatementNum=statement2.StatementNum,Mode="Email",IsInvoice=true };
			//A payment by somebody who is no longer in the database
			Payment paymentPayerGone=AddPayment(new Patient { PatNum=999999999 },payType,9,19,"","",new PaySplit { PatNum=patient.PatNum,SplitAmt=8 });
			Add("Payment",19,0,8).Payment=new AccountEntryPayment { PayNum=paymentPayerGone.PayNum,PatNum=999999999,PayAmt=9,PayType=payType };
			//Compared
			PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
			DataCore.NonQ("UPDATE patientnote SET FamFinancial='Sample family note' WHERE PatNum="+patient.PatNum);
			AccountModules.LoadData loadDataDatabase=GetAll(patient,DateTime.MinValue,isShowingBreakdown);
			AccountModuleAging aging=new AccountModuleAging { PatNum=patient.PatNum,Guarantor=patient.PatNum,DateAsOf=Day(0),Bal0To30=1,Bal31To60=2,Bal61To90=3,BalOver90=4,BalTotal=10,InsEst=80,InsWriteOffEst=5,Unearned=40 };
			AccountModuleParts parts=isShowingBreakdown ? AccountModuleParts.Breakdown : AccountModuleParts.None;
			JsonObject MakeAnswer(IEnumerable<ApiAccountEntry> entries) {
				return ToAnswer(loadDataDatabase.Fam,loadDataDatabase.PatNote,entries,aging,x => {
					x["OtherPatients"]=new JsonArray(ToNode(ToNames(patientOther)));
					x["PayPlans"]=new JsonArray(arrayPayPlans.Select(y => ToNode(y)).ToArray());
					x["InsEstimates"]=new JsonArray(new JsonObject { ["ClaimProcNum"]=1,["ClaimNum"]=claim1.ClaimNum,["PatNum"]=patient.PatNum,["ProcNum"]=procedure1.ProcNum,["CodeNum"]=procedure1.CodeNum,
						["DateService"]=Day(30).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),["InsPayEst"]=80,["WriteOff"]=5,["IsClaimSent"]=true });
				});
			}
			AccountModuleData accountModuleData=new AccountModuleData(new AccountModuleQuestion(patient.PatNum) { Parts=parts },MakeAnswer(listEntries));
			DataSet dataSetApi=accountModuleData.LoadData.DataSetMain;
			AssertSame(loadDataDatabase.DataSetMain.Tables["account"]!,dataSetApi.Tables["account"]!);
			AssertSame(loadDataDatabase.DataSetMain.Tables["patient"]!,dataSetApi.Tables["patient"]!);
			AssertSame(loadDataDatabase.DataSetMain.Tables["payplan"]!,dataSetApi.Tables["payplan"]!,"MobileAppDeviceNum");//nothing shows it
			Dictionary<string,decimal> dictMisc=dataSetApi.Tables["misc"]!.Select().Where(x => x["descript"].ToString()!="FamFinancial").ToDictionary(x => x["descript"].ToString()!,x => PIn.Decimal(x["value"].ToString()));
			foreach(DataRow dataRow in loadDataDatabase.DataSetMain.Tables["misc"]!.Select().Where(x => x["descript"].ToString()!="FamFinancial")) {
				Assert.AreEqual(PIn.Decimal(dataRow["value"].ToString()),dictMisc[dataRow["descript"].ToString()!],dataRow["descript"].ToString());
			}
			Assert.AreEqual("Sample family note",accountModuleData.LoadData.PatNote.FamFinancial);
			Assert.AreEqual("Sample family note",dataSetApi.Tables["misc"]!.Rows[0]["value"]);
			//That there was something to compare
			string descriptions=string.Join("\r\n",dataSetApi.Tables["account"]!.Select().Select(x => x["description"].ToString()));
			foreach(string text in new[] { "(medical)","(No Bill Ins)","(unsent)","Paid by ","(split)","(split to another family)","(Attached to payment plan)","PAYMENT NEEDS TO BE FINALIZED","Insurance Overpayment",
				"Expected payments from ","Sample charge","Courtesy","Invoice #" })
			{
				StringAssert.Contains(descriptions,text);
			}
			Assert.AreEqual(isShowingBreakdown,descriptions.Contains("Pat Port: ") && descriptions.Contains("Pat Paid: "+4.ToString("c")));
			Assert.AreEqual(isShowingNumbers,descriptions.Contains("Claim Number: "+claim1.ClaimNum));
			Assert.AreEqual(!isBalanceWithoutIns,descriptions.Contains("Est. Patient Portion:"));
			Assert.AreEqual(nameWriteOff!="",descriptions.Contains("Contractual: "));
			//The figures of now, not those stored
			Patient guarantor=accountModuleData.LoadData.Fam.ListPats[0];
			Assert.AreEqual("1 2 3 4 10 85",string.Join(" ",guarantor.Bal_0_30,guarantor.Bal_31_60,guarantor.Bal_61_90,guarantor.BalOver90,guarantor.BalTotal,guarantor.InsEst));
			Assert.AreEqual((double)listEntries.Last().Balance,guarantor.EstBalance);
			//With a first day: the rows from then on, under the balance of what came before
			DateTime dateFrom=DateTime.Today.AddDays(-30);
			JsonObject jsonObjectFrom=MakeAnswer(listEntries);
			JsonNode[] arrayFrom=jsonObjectFrom["Entries"]!.AsArray().Where(x => string.CompareOrdinal(x!["Date"]!.GetValue<string>(),Day(30).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))>=0).Select(x => x!.DeepClone()).ToArray();
			jsonObjectFrom["Entries"]=new JsonArray(arrayFrom);
			jsonObjectFrom["BalanceForward"]=listEntries.Last(x => x.Date<Day(30)).Balance;
			AccountModuleQuestion questionFrom=new AccountModuleQuestion(patient.PatNum,dateFrom:dateFrom,dateTo:DateTime.Today.AddDays(1)) { Parts=parts };
			AccountModuleData accountModuleDataFrom=new AccountModuleData(questionFrom,jsonObjectFrom);
			DataTable tableFrom=GetAll(patient,dateFrom,isShowingBreakdown).DataSetMain.Tables["account"]!;
			Assert.AreEqual("Balance Forward",tableFrom.Rows[0]["description"]);
			AssertSame(tableFrom,accountModuleDataFrom.LoadData.DataSetMain.Tables["account"]!);
		}

		[TestMethod]
		public void PayPlans_AsOneCredit_AsFromTheDatabase() {
			Prefs.UpdateInt(PrefName.PayPlansVersion,(int)PayPlanVersions.DoNotAge);
			Patient patient=SalesTaxData.CreatePatient("Planversion");
			(InsPlan insPlan,InsSub insSub,PatPlan _)=SalesTaxData.AddInsurance(patient);
			List<ApiAccountEntry> listEntries=new List<ApiAccountEntry>();
			foreach(long planNum in new[] { 0,insPlan.PlanNum }) {
				PayPlan payPlan=new PayPlan { PatNum=patient.PatNum,Guarantor=patient.PatNum,PayPlanDate=DateTime.Today.AddDays(planNum==0 ? -5 : -4),PlanNum=planNum,InsSubNum=planNum==0 ? 0 : insSub.InsSubNum,CompletedAmt=30,Note="",
					Signature="" };
				payPlan.PayPlanNum=OpenPmsDentalBusiness.Crud.PayPlanCrud.Insert(payPlan);
				listEntries.Add(new ApiAccountEntry { Type="PayPlan",PatNum=patient.PatNum,Date=Day(planNum==0 ? 5 : 4),Credit=30,
					PayPlan=new AccountEntryPayPlan { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,CarrierNum=planNum==0 ? (long?)null : insPlan.CarrierNum } });
			}
			AccountModules.LoadData loadDataDatabase=GetAll(patient,DateTime.MinValue,false);
			AccountModuleData accountModuleData=new AccountModuleData(new AccountModuleQuestion(patient.PatNum),ToAnswer(loadDataDatabase.Fam,loadDataDatabase.PatNote,listEntries,new AccountModuleAging()));
			Assert.AreEqual(2,accountModuleData.LoadData.DataSetMain.Tables["account"]!.Rows.Count);
			AssertSame(loadDataDatabase.DataSetMain.Tables["account"]!,accountModuleData.LoadData.DataSetMain.Tables["account"]!);
		}

		#region What the answer says
		private static JsonObject MakeSmallAnswer(Patient patient,params ApiAccountEntry[] arrayEntries) {
			return ToAnswer(new Family(new List<Patient> { patient }),new PatientNote { PatNum=patient.PatNum },arrayEntries,new AccountModuleAging());
		}

		private static ApiAccountEntry MakeAdjustment(Patient patient,int daysAgo,decimal charge) {
			return new ApiAccountEntry { Type="Adjustment",PatNum=patient.PatNum,Date=Day(daysAgo),Charge=charge,Adjustment=new AccountEntryAdjustment { AdjNum=daysAgo,AdjType=SalesTaxData.OtherAdjType() } };
		}

		///<summary>55.10 and 142.20 are 197.29999999999998 where the database adds them up.</summary>
		[TestMethod]
		public void PaymentWhoseRowsAddUpToIt_IsNotCalledSplit() {
			Patient patient=SalesTaxData.CreatePatient("Splitrounding");
			long payType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum;
			AddPayment(patient,payType,197.30,3,"","whole",new PaySplit { PatNum=patient.PatNum,SplitAmt=55.10 },new PaySplit { PatNum=patient.PatNum,SplitAmt=142.20 });
			AddPayment(patient,payType,197.31,2,"","a cent more",new PaySplit { PatNum=patient.PatNum,SplitAmt=55.10 },new PaySplit { PatNum=patient.PatNum,SplitAmt=142.20 });
			string[] arrayDescriptions=GetAll(patient,DateTime.Today.AddYears(-1),false).DataSetMain.Tables["account"]!.Select("PayNum<>0").Select(x => x["description"].ToString()!).ToArray();
			Assert.AreEqual(2,arrayDescriptions.Length);
			Assert.IsFalse(arrayDescriptions.Single(x => x.Contains("whole")).Contains("(split)"));
			Assert.IsTrue(arrayDescriptions.Single(x => x.Contains("a cent more")).Contains("(split)"));
		}

		[TestMethod]
		[DataRow(197.30,false)]
		[DataRow(197.31,true)]
		public void InsurancePaymentOfAPayPlan_WhoseClaimsAddUpToIt_IsNotCalledSplit(double checkAmt,bool isSplit) {
			DataTable tableRows=new DataTable();
			foreach(string name in new[] { "ChargeDate","Provider","Description","Principal","Interest","Due","Payment","Adjustment","Balance","Type" }) {
				tableRows.Columns.Add(name);
			}
			DataTable tableBundled=new DataTable();
			foreach(string name in new[] { "PayType","CheckNum","ClaimPaymentNum","CheckAmt","InsPayAmt","DateCP","ProvNum" }) {
				tableBundled.Columns.Add(name,typeof(object));
			}
			DataRow dataRow=tableBundled.Rows.Add(0L,"",1L,checkAmt,55.10+142.20,DateTime.Today,SalesTaxData.ProvNumDefault());
			Assert.AreEqual(isSplit,PayPlanEdit.CreateRowForClaimProcsDT(tableRows,dataRow,false)["Description"].ToString()!.Contains("(split)"));
		}

		[TestMethod]
		public void LabFee_UnderItsProcedure_IsMarked_AndAloneItIsNot() {
			Patient patient=SalesTaxData.CreatePatient("Labfee");
			long codeNum=SalesTaxData.CodeNum(SalesTaxData.CODE_PLAIN);
			ApiAccountEntry MakeProcedure(long procNum,long? procNumLab) {
				return new ApiAccountEntry { Type="Procedure",PatNum=patient.PatNum,Date=Day(3),Charge=10,Procedure=new AccountEntryProcedure { ProcNum=procNum,CodeNum=codeNum,ProcNumLab=procNumLab } };
			}
			DataTable table=new AccountModuleData(new AccountModuleQuestion(patient.PatNum),MakeSmallAnswer(patient,MakeProcedure(1,null),MakeProcedure(2,1),MakeProcedure(3,99))).LoadData.DataSetMain.Tables["account"]!;
			CollectionAssert.AreEqual(new[] { false,true,false },table.Select().Select(x => x["description"].ToString()!.StartsWith(AccountEntryWords.LAB_FEE_MARK,StringComparison.Ordinal)).ToArray());
		}

		[TestMethod]
		public void OlderEntries_ComeBeforeTheOthers_AndTheBalanceForwardOnlyWhenAllAreThere() {
			Patient patient=SalesTaxData.CreatePatient("Olderentries");
			ApiAccountEntry[] arrayEntries=new[] { MakeAdjustment(patient,9,1),MakeAdjustment(patient,8,2),MakeAdjustment(patient,7,4) };
			JsonObject jsonObjectAll=MakeSmallAnswer(patient,arrayEntries);
			JsonObject MakePage(int index,DateOnly? dateNext) {
				JsonObject jsonObject=jsonObjectAll.DeepClone().AsObject();
				jsonObject["Entries"]=new JsonArray(jsonObjectAll["Entries"]![index]!.DeepClone());
				jsonObject["EntriesNext"]=dateNext?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
				jsonObject["BalanceForward"]=100;
				return jsonObject;
			}
			AccountModuleData accountModuleData=new AccountModuleData(new AccountModuleQuestion(patient.PatNum,dateFrom:DateTime.Today.AddDays(-30)),MakePage(2,Day(7)));
			string[] GetRows() {
				return accountModuleData.LoadData.DataSetMain.Tables["account"]!.Select().Select(x => x["description"].ToString()=="Balance Forward" ? "Forward" : x["charges"].ToString()!).ToArray();
			}
			CollectionAssert.AreEqual(new[] { 4.ToString("n") },GetRows());
			Assert.AreEqual(DateTime.Today.AddDays(-7),accountModuleData.DateEntriesNext);
			accountModuleData.AddOlder(accountModuleData.MakeQuestionForOlder(),MakePage(1,Day(8)));
			CollectionAssert.AreEqual(new[] { 4.ToString("n") },GetRows(),"Until all are here a row of the grid stays the row of the table that it was.");
			accountModuleData.AddOlder(accountModuleData.MakeQuestionForOlder(),MakePage(0,null));
			CollectionAssert.AreEqual(new[] { "Forward",1.ToString("n"),2.ToString("n"),4.ToString("n") },GetRows());
			Assert.AreEqual(1,accountModuleData.DateEntriesNext.Year);
			Assert.ThrowsExactly<ApiException>(() => {
				AccountModuleData accountModuleDataLoop=new AccountModuleData(new AccountModuleQuestion(patient.PatNum),MakePage(2,Day(7)));
				accountModuleDataLoop.AddOlder(accountModuleDataLoop.MakeQuestionForOlder(),MakePage(1,Day(7)));
			},"a page that does not go back");
		}

		///<summary>The warning about incomplete procedures that a claim has names the surfaces, as from the database: ToothNum only tells how a stored V is shown.</summary>
		[TestMethod]
		public void ProceduresNotComplete_HaveTheirSurfaces() {
			Patient patient=SalesTaxData.CreatePatient("Surfaces");
			JsonObject jsonObject=MakeSmallAnswer(patient,MakeAdjustment(patient,1,1));
			long codeNum=ProcedureCodes.GetFirstOrDefault(x => x.TreatArea==TreatmentArea.Surf).CodeNum;
			jsonObject["ProblemProcs"]=new JsonArray(new JsonObject { ["ClaimNum"]=5,["ProcNum"]=6,["CodeNum"]=codeNum,["ProcDate"]="2026-02-03",["ProcStatus"]="TP",["Surf"]="MOD",["ToothNum"]="3" });
			OpenPmsDentalBusiness.Procedure procedure=new AccountModuleData(new AccountModuleQuestion(patient.PatNum),jsonObject).GetProceduresNotComplete().Single();
			StringAssert.StartsWith(Procedures.ConvertProcToString(procedure.CodeNum,procedure.Surf,procedure.ToothNum,true),"MOD");
		}

		[TestMethod]
		[DataRow("Family")]
		[DataRow("MemberFacts")]
		[DataRow("OtherPatients")]
		[DataRow("PatientNote")]
		[DataRow("Aging")]
		[DataRow("InsEstimates")]
		[DataRow("Unearned")]
		[DataRow("Balances")]
		[DataRow("Entries")]
		[DataRow("ProblemProcs")]
		[DataRow("PayPlans")]
		[DataRow("RepeatCharges")]
		public void WhatIsMissing_IsNotEmpty(string name) {
			Patient patient=SalesTaxData.CreatePatient("Missing");
			JsonObject jsonObject=MakeSmallAnswer(patient,MakeAdjustment(patient,1,1));
			jsonObject.Remove(name);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => new AccountModuleData(new AccountModuleQuestion(patient.PatNum),jsonObject));
			StringAssert.Contains(apiException.Message,name);
			if(name=="Entries") {
				Assert.AreEqual(0,new AccountModuleData(new AccountModuleQuestion(patient.PatNum) { HasEntries=false },jsonObject).LoadData.DataSetMain.Tables["account"]!.Rows.Count,"not asked for");
			}
		}

		[TestMethod]
		public void Question_HasTheNamesOfTheSpecification() {
			string GetText(AccountModuleQuestion accountModuleQuestion) {
				return string.Join("&",accountModuleQuestion.ToParameters().Select(x => x.Key+"="+x.Value));
			}
			Assert.AreEqual("",GetText(new AccountModuleQuestion(5)));
			AccountModuleQuestion question=new AccountModuleQuestion(5,isFamily:true,new DateTime(2026,2,3),new DateTime(2026,3,4)) { HasEntries=false,Parts=AccountModuleParts.PatFields|AccountModuleParts.CommLog };
			Assert.AreEqual("IsFamily=true&DateFrom=2026-02-03&DateTo=2026-03-04&Entries=false&Parts=CommLog,PatFields",GetText(question));
			Assert.AreEqual("DateFrom=2026-02-03&EntriesBefore=2025-01-02",GetText(new AccountModuleQuestion(5,dateFrom:new DateTime(2026,2,3)).MakeForOlder(new DateTime(2025,1,2),DateTime.MinValue)));
			Assert.AreEqual("",GetText(new AccountModuleQuestion(5,dateTo:DateTime.MaxValue)),"no last day");
			Assert.AreEqual(new AccountModuleQuestion(5),new AccountModuleQuestion(5));
			Assert.AreNotEqual(new AccountModuleQuestion(5),new AccountModuleQuestion(6));
		}
		#endregion What the answer says
	}
}
