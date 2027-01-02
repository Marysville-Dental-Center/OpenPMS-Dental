// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md): the window of insurance payment plans and older patient plans, read from a scratch database and from the stand-in of the OpenPMS API over the same rows:
// the same texts and the same picture, one call, and no question to the database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class PayPlanReadTests {
		private static readonly DateTime _date=DateTime.Today.AddMonths(-3);
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static B.Patient _patient=null!;
		private static B.Patient _patientOther=null!;
		private static long _payPlanNum;
		private static long _payPlanNumIns;
		private static long _payPlanNumInsOther;
		private static long _payPlanNumClosed;
		private static long _payPlanNumOther;
		private static long _procNumPlanned;
		private static long _procNumDynamic;
		///<summary>On a dynamic plan that has not charged anything yet.</summary>
		private static long _procNumLinked;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsPayPlans").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			Fill();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				B.LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ClaimWindowRig.UsePracticeTime();
		}

		private static B.Patient AddPatient(string lName,string fName,long guarantor) {
			B.Patient patient=new B.Patient { LName=lName,FName=fName,PatStatus=B.PatientStatus.Patient,PriProv=B.Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,
				BillingType=B.Defs.GetDefsForCategory(B.DefCat.BillingTypes,true)[0].DefNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=guarantor==0 ? patient.PatNum : guarantor;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private static long AddPlan(long guarantor,double amount,bool isClosed=false,long planNum=0,long insSubNum=0) {
			return Crud.PayPlanCrud.Insert(new B.PayPlan { PatNum=_patient.PatNum,Guarantor=guarantor,PayPlanDate=_date,NumberOfPayments=4,PayAmt=amount/4,CompletedAmt=amount,Note="Sample terms",IsClosed=isClosed,
				PlanNum=planNum,InsSubNum=insSubNum,APR=0,DownPayment=0,Signature=isClosed ? "" : "none",PaySchedule=B.PaymentSchedule.MonthlyDayOfWeek });
		}

		private static long AddProcedure(double fee,int days,B.ProcStat procStat,string toothNum="",int units=1) {
			return Crud.ProcedureCrud.Insert(new B.Procedure { PatNum=_patient.PatNum,ProcDate=_date.AddDays(days),ProcStatus=procStat,ProcFee=fee,UnitQty=units,ToothNum=toothNum,ProvNum=_patient.PriProv,
				CodeNum=B.ProcedureCodes.GetFirstOrDefault(x => x.Descript!="").CodeNum });
		}

		private static void AddCharge(long payPlanNum,int months,double principal,double interest,string note="",B.PayPlanChargeType payPlanChargeType=B.PayPlanChargeType.Debit,long procNum=0) {
			Crud.PayPlanChargeCrud.Insert(new B.PayPlanCharge { PayPlanNum=payPlanNum,PatNum=_patient.PatNum,Guarantor=_patient.PatNum,ChargeDate=months==int.MaxValue ? DateTime.MaxValue.Date : _date.AddMonths(months),
				Principal=principal,Interest=interest,Note=note,ChargeType=payPlanChargeType,ProcNum=procNum,ProvNum=_patient.PriProv });
		}

		private static void AddPayment(long payPlanNum,double payAmt,double splitAmt,string checkNum,int months) {
			long payNum=Crud.PaymentCrud.Insert(new B.Payment { PatNum=_patient.PatNum,PayDate=_date.AddMonths(months),PayAmt=payAmt,DateEntry=_date,CheckNum=checkNum,
				PayType=B.Defs.GetDefsForCategory(B.DefCat.PaymentTypes,true)[0].DefNum });
			Crud.PaySplitCrud.Insert(new B.PaySplit { PatNum=_patient.PatNum,PayNum=payNum,SplitAmt=splitAmt,PayPlanNum=payPlanNum,DatePay=_date.AddMonths(months),ProvNum=_patient.PriProv });
		}

		private static void Fill() {
			_patient=AddPatient("Sampleton","Ben",AddPatient("Sampleton","Anna",0).PatNum);
			_patientOther=AddPatient("Fictional","Carl",0);
			long provNum=_patient.PriProv;
			long procNum=AddProcedure(400,0,B.ProcStat.C);
			//For the credits: one of two units, one that is paid, one that money without a procedure pays only when that counts, a planned one, and one on a dynamic plan.
			AddProcedure(60,1,B.ProcStat.C,"8",units:2);
			long procNumPaid=AddProcedure(45,2,B.ProcStat.C,"9");
			AddProcedure(30,-40,B.ProcStat.C,"10");
			_procNumPlanned=AddProcedure(250,3,B.ProcStat.TP,"14");
			_procNumDynamic=AddProcedure(90,4,B.ProcStat.C,"15");
			long payNumOther=Crud.PaymentCrud.Insert(new B.Payment { PatNum=_patient.PatNum,PayDate=_date.AddDays(5),PayAmt=75,DateEntry=_date });
			Crud.PaySplitCrud.Insert(new B.PaySplit { PatNum=_patient.PatNum,PayNum=payNumOther,SplitAmt=45,ProcNum=procNumPaid,DatePay=_date.AddDays(5),ProvNum=provNum });
			Crud.PaySplitCrud.Insert(new B.PaySplit { PatNum=_patient.PatNum,PayNum=payNumOther,SplitAmt=30,DatePay=_date.AddDays(5),ProvNum=provNum });
			FillDynamic(provNum);
			_payPlanNum=AddPlan(_patient.Guarantor,400);
			for(int i=0;i<6;i++) {
				AddCharge(_payPlanNum,i,i==0 ? 50 : 70,i==0 ? 0 : 1.25);
			}
			AddCharge(_payPlanNum,4,-20,0,"Adjustment");
			AddCharge(_payPlanNum,0,380,0,"D0120: Sample",B.PayPlanChargeType.Credit,procNum);
			_procNumLinked=AddProcedure(65,7,B.ProcStat.C,"18");
			Crud.PayPlanLinkCrud.Insert(new B.PayPlanLink { LinkType=B.PayPlanLinkType.Procedure,FKey=_procNumLinked,AmountOverride=40,
				PayPlanNum=Crud.PayPlanCrud.Insert(new B.PayPlan { PatNum=_patient.PatNum,Guarantor=_patient.Guarantor,PayPlanDate=_date,IsDynamic=true }) });
			AddCharge(_payPlanNum,int.MaxValue,20,0,"Planned",B.PayPlanChargeType.Credit,_procNumPlanned);
			AddPayment(_payPlanNum,60,50,"1001",0);
			AddPayment(_payPlanNum,30,30,"",1);
			_payPlanNumClosed=AddPlan(_patient.Guarantor,100,isClosed:true);
			AddCharge(_payPlanNumClosed,0,100,0,"Close Out Charge");
			AddPayment(_payPlanNumClosed,100,100,"",1);
			_payPlanNumOther=AddPlan(_patientOther.PatNum,80);
			AddCharge(_payPlanNumOther,5,80,0);
			//The insurance's.
			long carrierNum=Crud.CarrierCrud.Insert(new B.Carrier { CarrierName="Sample Dental Insurance of Nowhere",ElectID="00000" });
			long planNum=Crud.InsPlanCrud.Insert(new B.InsPlan { CarrierNum=carrierNum,GroupName="Sample" });
			long insSubNum=Crud.InsSubCrud.Insert(new B.InsSub { PlanNum=planNum,Subscriber=_patient.Guarantor,SubscriberID="S1" });
			_payPlanNumIns=AddPlan(0,300,planNum:planNum,insSubNum:insSubNum);
			for(int i=0;i<4;i++) {
				AddCharge(_payPlanNumIns,i,75,0);
			}
			AddCharge(_payPlanNumIns,0,300,0,"Expected Payments from Sample",B.PayPlanChargeType.Credit);
			long planNumOther=Crud.InsPlanCrud.Insert(new B.InsPlan { CarrierNum=carrierNum,GroupName="Other" });
			_payPlanNumInsOther=AddPlan(0,50,planNum:planNumOther,insSubNum:Crud.InsSubCrud.Insert(new B.InsSub { PlanNum=planNumOther,Subscriber=_patientOther.PatNum,SubscriberID="S2" }));
			long claimPaymentNum=Crud.ClaimPaymentCrud.Insert(new B.ClaimPayment { CheckDate=_date.AddMonths(1),CheckAmt=90,CheckNum="7001",CarrierName="Sample",PayType=B.Defs.GetDefsForCategory(B.DefCat.InsurancePaymentType,true)[0].DefNum });
			long claimNum=Crud.ClaimCrud.Insert(new B.Claim { PatNum=_patient.PatNum,DateService=_date,ClaimStatus="R",PlanNum=planNum,InsSubNum=insSubNum,ProvTreat=provNum,ProvBill=provNum,ClaimType="P" });
			foreach((double amount,long claimPaymentNumOf,int months,B.ClaimProcStatus claimProcStatus) in new[] { (40.0,claimPaymentNum,1,B.ClaimProcStatus.Received),(35.0,claimPaymentNum,1,B.ClaimProcStatus.Received),
				(12.5,0L,2,B.ClaimProcStatus.Supplemental),(99.0,0L,2,B.ClaimProcStatus.NotReceived) })
			{
				Crud.ClaimProcCrud.Insert(new B.ClaimProc { PatNum=_patient.PatNum,ClaimNum=claimNum,ProcNum=0,Status=claimProcStatus,InsPayAmt=amount,ClaimPaymentNum=claimPaymentNumOf,DateCP=_date.AddMonths(months),
					PayPlanNum=_payPlanNumIns,PlanNum=planNum,InsSubNum=insSubNum,ProvNum=provNum });
			}
			Crud.CreditCardCrud.Insert(new B.CreditCard { PatNum=_patient.Guarantor,PayPlanNum=_payPlanNum,CCNumberMasked="XXXXXXXXXXXX4321",CCExpiration=new DateTime(2031,5,1) });
			B.SheetDef sheetDef=B.SheetsInternal.GetSheetDef(B.SheetInternalType.PaymentPlan);
			sheetDef.IsNew=true;
			sheetDef.Description="Sample plan sheet";
			sheetDef.SheetFieldDefs.Add(B.SheetFieldDef.NewOutput("ccNumberMaskedWithExp",8,"Arial",false,50,900,300,14));
			B.SheetDefs.InsertOrUpdate(sheetDef);
			B.Cache.Refresh(B.InvalidType.AllLocal);
		}
		#endregion The practice

		#region The stand-in
		///<summary>getPayPlanEdit and getNewPayPlanEdit over the rows that the database had when it was made.</summary>
		private sealed partial class PayPlanPractice:ScreenPractice {
			private readonly object _lockFacts=new object();
			private readonly List<B.PayPlan> _listPayPlans;
			private readonly List<B.PayPlanCharge> _listPayPlanCharges;
			private readonly List<B.PaySplit> _listPaySplits;
			private readonly List<B.Payment> _listPayments;
			private readonly List<B.ClaimProc> _listClaimProcs;
			private readonly List<B.ClaimPayment> _listClaimPayments;
			private readonly List<B.InsSub> _listInsSubs;
			private const string CARDS="/api/v1/creditcards";
			private readonly List<B.Patient> _listPatients;
			private readonly List<B.CreditCard> _listCreditCards;
			private readonly JsonArray _jsonArrayCharges;
			private readonly JsonArray _jsonArrayUnattached;
			private readonly Dictionary<long,JsonObject> _dictDynamic;
			public volatile string PartMissing="";
			///<summary>Of a server with the feature PayPlanReckoning: how the plan stands. Null: one that hasn't it.</summary>
			public Func<long,PayPlanStanding?>? FuncGetStanding;

			public PayPlanPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
				_listPayPlans=Crud.PayPlanCrud.SelectMany("SELECT * FROM payplan");
				_listPayPlanCharges=Crud.PayPlanChargeCrud.SelectMany("SELECT * FROM payplancharge ORDER BY ChargeDate,PayPlanChargeNum");
				_listPaySplits=Crud.PaySplitCrud.SelectMany("SELECT * FROM paysplit ORDER BY DatePay,SplitNum");
				_listPayments=Crud.PaymentCrud.SelectMany("SELECT * FROM payment ORDER BY PayNum");
				_listClaimProcs=Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc");
				_listClaimPayments=Crud.ClaimPaymentCrud.SelectMany("SELECT * FROM claimpayment");
				_listInsSubs=Crud.InsSubCrud.SelectMany("SELECT * FROM inssub");
				_listPatients=Crud.PatientCrud.SelectMany("SELECT * FROM patient ORDER BY PatNum");
				_listCreditCards=Crud.CreditCardCrud.SelectMany("SELECT * FROM creditcard ORDER BY CreditCardNum");
				_jsonArrayCharges=MakeCharges();
				_jsonArrayUnattached=MakeUnattached();
				_dictDynamic=_listPayPlans.Where(x => x.IsDynamic).ToDictionary(x => x.PayPlanNum,MakeDynamicParts);
			}

			///<summary>getAccountCharges has the program's own rule: what is left is that of PaymentEdit, once with only what is attached and once with everything.</summary>
			private static JsonArray MakeCharges() {
				List<B.AccountEntry> listEntries=B.PaymentEdit.ConstructAndLinkChargeCredits(_patient.PatNum,doIncludeTreatmentPlanned:true).ListAccountEntries;
				List<B.AccountEntry> listEntriesAttached=B.PaymentEdit.ConstructAndLinkChargeCredits(_patient.PatNum,isIncomeTxfr:true,doIncludeTreatmentPlanned:true).ListAccountEntries;
				List<B.PayPlanLink> listLinks=Crud.PayPlanLinkCrud.SelectMany("SELECT * FROM payplanlink WHERE LinkType="+(int)B.PayPlanLinkType.Procedure);
				List<JsonObject> listCharges=new List<JsonObject>();
				foreach(B.AccountEntry accountEntry in listEntries) {
					bool isProcedure=accountEntry.GetType()==typeof(B.Procedure);
					if(!isProcedure && (accountEntry.GetType()!=typeof(B.FauxAccountEntry) || accountEntry.PayPlanChargeNum==0)) {
						continue;
					}
					B.AccountEntry accountEntryAttached=listEntriesAttached.Find(x => x.GetType()==accountEntry.GetType() && x.PriKey==accountEntry.PriKey && x.PayPlanDebitType==accountEntry.PayPlanDebitType)!;
					JsonObject jsonObject=new JsonObject { ["Type"]=isProcedure ? "Procedure" : "PayPlanCharge",["ProcNum"]=ToKey(accountEntry.ProcNum),["PayPlanNum"]=ToKey(accountEntry.PayPlanNum),
						["PayPlanChargeNum"]=ToKey(accountEntry.PayPlanChargeNum),["Date"]=ToDate(accountEntry.Date),["PatNum"]=accountEntry.PatNum,["ProvNum"]=ToKey(accountEntry.ProvNum),["ClinicNum"]=null,
						["AmountOriginal"]=accountEntry.AmountOriginal,["AmountAvailable"]=accountEntry.AmountAvailable,["LeftAttached"]=accountEntryAttached.AmountEnd,["Left"]=accountEntry.AmountEnd,
						["Splits"]=new JsonArray(),["OnPlans"]=ToArray(accountEntry.ListPayPlanPrincipalApplieds.Select(x => new JsonObject { ["PayPlanNum"]=x.PayPlanNum,["Principal"]=x.PrincipalApplied })
							.Concat(listLinks.Where(x => isProcedure && x.FKey==accountEntry.ProcNum && !accountEntry.ListPayPlanPrincipalApplieds.Exists(y => y.PayPlanNum==x.PayPlanNum))
								.Select(x => new JsonObject { ["PayPlanNum"]=x.PayPlanNum,["Principal"]=0 }))) };
					if(accountEntry is B.FauxAccountEntry fauxAccountEntry) {
						jsonObject["PlanPart"]=fauxAccountEntry.Interest>0 ? "Interest" : "Principal";
					}
					if(isProcedure) {
						B.Procedure procedure=(B.Procedure)accountEntry.Tag;
						jsonObject["Procedure"]=new JsonObject { ["ProcStatus"]=procedure.ProcStatus.ToString(),["CodeNum"]=procedure.CodeNum,["ToothNum"]=procedure.ToothNum,["Surf"]=procedure.Surf,
							["Descript"]="Sample",["Fee"]=(decimal)procedure.ProcFeeTotal,["Tax"]=0,["WriteOff"]=0,["WriteOffEst"]=0,["InsPaid"]=0,["InsEst"]=0,["Adjusted"]=0,["PatientPaid"]=0,["IsOrthoLinked"]=false };
					}
					listCharges.Add(jsonObject);
				}
				return ToArray(listCharges);
			}

			private JsonObject MakeAccountCharges(long patNum,bool isUnattached) {
				JsonObject jsonObject=new JsonObject { ["PatNum"]=patNum,["Scope"]="Family",["IsTransfer"]=isUnattached,["Charges"]=(isUnattached ? _jsonArrayUnattached : _jsonArrayCharges).DeepClone(),["SettledLeftOut"]=0,["Credits"]=new JsonArray(),
					["Unearned"]=new JsonArray(),["ClaimPaysAsTotal"]=new JsonArray(),["Problems"]=new JsonArray(),["CanTransfer"]=null,["CanTransferFifo"]=null,["Patients"]=new JsonArray(),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) } };
				if(PartMissing!="") {
					jsonObject.Remove(PartMissing);
				}
				return jsonObject;
			}

			///<summary>Somebody pays the procedure elsewhere, as far as the credits show it.</summary>
			public void PayProcedure(long procNum) {
				lock(_lockFacts) {
					foreach(JsonNode? jsonNode in _jsonArrayCharges.Where(x => (string?)x!["Type"]=="Procedure" && (long)x["ProcNum"]! ==procNum)) {
						jsonNode!["Left"]=0;
						jsonNode["LeftAttached"]=0;
					}
				}
				Change();
			}

			protected override bool IsOfScreen(string path) {
				return (path.StartsWith("/api/v1/payplans/",StringComparison.Ordinal) && path.EndsWith("Edit",StringComparison.Ordinal))
					|| path==CARDS || (path.StartsWith("/api/v1/accountmodules/",StringComparison.Ordinal) && path.EndsWith("/Charges",StringComparison.Ordinal));
			}

			///<summary>Somebody takes a payment on another computer. In the stand-in only: the database stays as it is.</summary>
			public void Pay(long payPlanNum,double amount) {
				lock(_lockFacts) {
					_listPayments.Add(new B.Payment { PayNum=990000,PatNum=_patient.PatNum,PayAmt=amount,CheckNum="" });
					_listPaySplits.Add(new B.PaySplit { SplitNum=990000,PayNum=990000,PatNum=_patient.PatNum,PayPlanNum=payPlanNum,SplitAmt=amount,DatePay=DateTime.Today,ProvNum=_patient.PriProv });
				}
				Change();
			}

			public void Delete(long payPlanNum) {
				lock(_lockFacts) {
					_listPayPlans.RemoveAll(x => x.PayPlanNum==payPlanNum);
				}
				Change();
			}

			private static JsonArray ToRows<T>(IEnumerable<T> rows) where T:B.TableBase {
				return ToArray(rows.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<T>(),x)));
			}

			private static string? ToDate(DateTime dateTime) {
				return dateTime.Year<1880 ? null : dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}

			private static JsonNode? ToKey(long num) {
				return num==0 ? null : (JsonNode)num;
			}

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				if(path==CARDS) {
					return new JsonObject { ["Items"]=ToArray(_listCreditCards.Where(x => x.PatNum.ToString(CultureInfo.InvariantCulture)==dictQuery["PatNum"]).Select(x => new JsonObject { ["CreditCardNum"]=x.CreditCardNum,
						["PatNum"]=x.PatNum,["CCNumberMasked"]=x.CCNumberMasked,["CCExpiration"]=ToDate(x.CCExpiration),["CCSource"]=x.CCSource.ToString(),["PayPlanNum"]=ToKey(x.PayPlanNum),["HasToken"]=false,["ItemOrder"]=x.ItemOrder })) };
				}
				JsonObject jsonObject;
				lock(_lockFacts) {
					if(path.EndsWith("/Charges",StringComparison.Ordinal)) {
						return MakeAccountCharges(long.Parse(path.Split('/')[4],CultureInfo.InvariantCulture),dictQuery.TryGetValue("Unattached",out string? unattached) && unattached=="true");
					}
					B.PayPlan? payPlan=null;
					if(!path.EndsWith("/NewEdit",StringComparison.Ordinal)) {
						long payPlanNum=long.Parse(path.Split('/')[4],CultureInfo.InvariantCulture);
						payPlan=_listPayPlans.Find(x => x.PayPlanNum==payPlanNum);
						if(payPlan==null) {
							return null;
						}
					}
					long payPlanNumAsked=payPlan?.PayPlanNum??-1;
					B.Patient patient=_listPatients.Find(x => x.PatNum==(payPlan?.PatNum??long.Parse(dictQuery["PatNum"],CultureInfo.InvariantCulture)))!;
					List<B.PayPlanCharge> listCharges=_listPayPlanCharges.FindAll(x => x.PayPlanNum==payPlanNumAsked);
					List<B.PaySplit> listPaySplits=_listPaySplits.FindAll(x => x.PayPlanNum==payPlanNumAsked);
					B.InsSub? insSub=_listInsSubs.Find(x => x.InsSubNum==payPlan?.InsSubNum);
					HashSet<long> hashSetPatNums=new HashSet<long> { patient.PatNum,payPlan?.Guarantor??0,insSub?.Subscriber??0 };
					jsonObject=new JsonObject { ["PatNum"]=patient.PatNum,["Type"]=payPlan==null ? null : payPlan.IsDynamic ? "Dynamic" : payPlan.PlanNum!=0 ? "Insurance" : "Patient",
						["PayPlan"]=payPlan==null ? null : ApiRowValues.ToJson(ApiRowTables.Get<B.PayPlan>(),payPlan),["WholeETag"]=payPlan==null ? null : "\"sample\"",
						["Charges"]=ToRows(listCharges),["Links"]=new JsonArray(),["IsUnfinished"]=false,["Figures"]=null,["Splits"]=ToRows(listPaySplits),
						["Payments"]=ToArray(_listPayments.Where(x => listPaySplits.Exists(y => y.PayNum==x.PayNum)).Select(x => new JsonObject { ["PayNum"]=x.PayNum,["PayType"]=ToKey(x.PayType),["CheckNum"]=x.CheckNum,
							["PayAmt"]=(decimal)x.PayAmt })),
						["InsurancePayments"]=ToArray(_listClaimProcs.Where(x => x.PayPlanNum==payPlanNumAsked && x.Status!=B.ClaimProcStatus.NotReceived).GroupBy(x => (x.ClaimNum,x.DateCP,x.ClaimPaymentNum,x.ProvNum))
							.OrderBy(x => x.Key.DateCP).Select(x => MakeInsurancePayment(x.Key.ClaimNum,x.Key.DateCP,x.Key.ClaimPaymentNum,x.Key.ProvNum,x.Sum(y => (decimal)y.InsPayAmt)))),
						["InsurancePlan"]=insSub==null ? null : new JsonObject { ["PlanNum"]=insSub.PlanNum,["InsSubNum"]=insSub.InsSubNum,["Subscriber"]=insSub.Subscriber,["CarrierNum"]=1,
							["CarrierName"]="Sample Dental Insurance of Nowhere",["IsOfFamily"]=_listPatients.Exists(x => x.PatNum==insSub.Subscriber && x.Guarantor==patient.Guarantor) },
						["Production"]=new JsonArray(),["Projected"]=new JsonArray(),["ChargesDue"]=false,["OrthoCaseNum"]=null,["Signature"]=null,["ProvNum"]=ToKey(listCharges.FirstOrDefault()?.ProvNum??patient.PriProv),
						["ClinicNum"]=null,["IsGuarantorInCollections"]=false,
						["Patients"]=ToArray(_listPatients.Where(x => x.Guarantor==patient.Guarantor || hashSetPatNums.Contains(x.PatNum)).Select(x => new JsonObject { ["PatNum"]=x.PatNum,["LName"]=x.LName,["FName"]=x.FName,
							["MiddleI"]=x.MiddleI,["Preferred"]=x.Preferred,["Guarantor"]=x.Guarantor,["PriProv"]=x.PriProv,["ClinicNum"]=null,["PatStatus"]=x.PatStatus.ToString(),
							["IsInFamily"]=x.Guarantor==patient.Guarantor,["IsInSuperFamily"]=false,["IsMerged"]=false })),
						["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patient.PatNum) } };
				}
				if(jsonObject["PayPlan"] is JsonObject jsonObjectPlan && _dictDynamic.TryGetValue((long)jsonObjectPlan["PayPlanNum"]!,out JsonObject? jsonObjectParts)) {
					foreach((string name,JsonNode? jsonNode) in jsonObjectParts) {
						jsonObject[name]=jsonNode?.DeepClone();
					}
				}
				if(jsonObject["PayPlan"] is JsonObject jsonObjectStanding && FuncGetStanding?.Invoke((long)jsonObjectStanding["PayPlanNum"]!) is PayPlanStanding payPlanStanding) {
					jsonObject["Standing"]=ToNode(payPlanStanding);
				}
				if(IsNewer) {
					AddNewer(jsonObject,_listPayPlans.Find(x => x.PayPlanNum==(long?)jsonObject["PayPlan"]?["PayPlanNum"]));
				}
				if(PartMissing!="") {
					jsonObject.Remove(PartMissing);
				}
				return jsonObject;
			}

			private JsonObject MakeInsurancePayment(long claimNum,DateTime dateCP,long claimPaymentNum,long provNum,decimal amount) {
				B.ClaimPayment? claimPayment=_listClaimPayments.Find(x => x.ClaimPaymentNum==claimPaymentNum);
				return new JsonObject { ["ClaimNum"]=claimNum,["DateCP"]=ToDate(dateCP),["ClaimPaymentNum"]=ToKey(claimPaymentNum),["CheckNum"]=claimPayment?.CheckNum,["PayType"]=ToKey(claimPayment?.PayType??0),
					["CheckAmt"]=claimPayment==null ? null : (JsonNode)(decimal)claimPayment.CheckAmt,["ProvNum"]=ToKey(provNum),["InsPayAmt"]=amount };
			}
		}

		private sealed partial class Rig:ClaimWindowRig {
			public PayPlanPractice? Practice;

			public Rig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					Route(x => Practice=new PayPlanPractice(x));
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Ledger;
					FakeRowsApi fakeRowsApi=new FakeRowsApi(ApiRowTables.All.ToArray());
					ApiRowTable apiRowTable=ApiRowTables.Get(typeof(B.Procedure));
					Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog").ForEach(x => fakeRowsApi.AddStored(apiRowTable,ApiRowValues.ToJson(apiRowTable,x)));
					ApiRowTable apiRowTablePlans=ApiRowTables.Get(typeof(B.PayPlan));
					Crud.PayPlanCrud.SelectMany("SELECT * FROM payplan").ForEach(x => fakeRowsApi.AddStored(apiRowTablePlans,ApiRowValues.ToJson(apiRowTablePlans,x)));
					Kit!.Server.Rows=fakeRowsApi;
				}
				SignIn();
			}

			///<summary>What covers the window while it has no answer.</summary>
			public new ScreenNoticePanel Notice => (ScreenNoticePanel)GetOfDialog("_screenNoticePanel");

			private object GetOfDialog(string name) {
				object apiDialog=WindowRig.Get<object>(WindowShown!,"_apiDialog");
				return apiDialog.GetType().GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(apiDialog)!;
			}

			public bool IsFilled {
				get {
					object apiDialog=WindowRig.Get<object>(WindowShown!,"_apiDialog");
					return (bool)apiDialog.GetType().GetProperty("IsFilled")!.GetValue(apiDialog)!;
				}
			}

			///<summary>The window's question once more, as after an event.</summary>
			public void AskDialogAnew() {
				object apiDialog=WindowRig.Get<object>(WindowShown!,"_apiDialog");
				apiDialog.GetType().GetMethod("Ask")!.Invoke(apiDialog,new object[] { apiDialog.GetType().GetProperty("Question")!.GetValue(apiDialog)!,true });
			}

			public T Get<T>(string name) where T:Control {
				return WindowRig.Get<T>(WindowShown!,name);
			}

			public void Show(long payPlanNum) {
				ShowAway(new FormPayPlan(IsApi ? new B.PayPlan { PayPlanNum=payPlanNum } : B.PayPlans.GetOne(payPlanNum)));
				WaitFilled();
			}

			public void ShowNew(bool isInsurance) {
				ShowAway(new FormPayPlan(new B.PayPlan { PatNum=_patient.PatNum,Guarantor=isInsurance ? 0 : _patient.Guarantor,PayPlanDate=DateTime.Today }) { IsNew=true,IsInsPayPlan=isInsurance,TotalAmt=120.5 });
				WaitFilled();
			}

			public void ShowCredits(long payPlanNum) {
				List<B.PayPlanCharge> listCredits=Crud.PayPlanChargeCrud.SelectMany("SELECT * FROM payplancharge WHERE ChargeType="+(int)B.PayPlanChargeType.Credit+" AND PayPlanNum="+payPlanNum+" ORDER BY PayPlanChargeNum");
				ShowAway(new FormPayPlanCredits(_patient,Crud.PayPlanCrud.SelectOne(payPlanNum),_patient.PriProv) { ListPayPlanChargesCredit=listCredits });
				WaitFilled();
			}

			///<summary>The row of a procedure, or that of its first credit.</summary>
			public void SelectCredit(long procNum,bool isCharge=false) {
				GridOD gridOD=Get<GridOD>("gridMain");
				gridOD.SetAll(false);
				int index=gridOD.ListGridRows.FindIndex(x => ((B.PayPlanEdit.PayPlanEntry)x.Tag).ProcNumOrd==procNum && ((B.PayPlanEdit.PayPlanEntry)x.Tag).IsChargeOrd==isCharge);
				Assert.IsGreaterThanOrEqualTo(0,index,"No row of procedure "+procNum+".\n"+GetText());
				gridOD.SetSelected(index,true);
				WindowRig.Call(WindowShown!,"SetTextBoxes");
			}

			public void ShowOther(Form form) {
				ShowAway(form);
				Pump(100);
			}

			public void WaitFilled() {
				if(IsApi) {
					WaitUntil(() => IsFilled,"the plan");
				}
				Pump(100);
			}

			///<summary>As Create Schedule does after its question.</summary>
			public void CreateSchedule() {
				WindowRig.Get<List<B.PayPlanCharge>>(WindowShown!,"_listPayPlanCharges").RemoveAll(x => x.ChargeType==B.PayPlanChargeType.Debit);
				typeof(FormPayPlan).GetMethod("CreateOrRecalculateScheduleCharges",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(WindowShown,new object[] { false });
				WindowRig.Call(WindowShown!,"FillSignatureBox");
			}

			public void AskAgain() {
				AskDialogAnew();
			}
		}
		#endregion The stand-in

		private static void AssertSame(Action<Rig> action,string what,params string[] arrayTexts) {
			List<(string text,Bitmap bitmap)> listShown=new List<(string,Bitmap)>();
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				action(rig);
				rig.Draw().Dispose();//the first picture of a process can differ from its own second one
				listShown.Add((rig.WindowShown!.Text+"\n"+rig.GetText(),rig.Draw()));
			}
			Assert.AreEqual(listShown[0].text,listShown[1].text,what);
			Assert.AreEqual("",ClaimWindowRig.Compare(listShown[0].bitmap,listShown[1].bitmap),what);
			foreach(string text in arrayTexts) {
				StringAssert.Contains(listShown[1].text,text,what);
			}
			listShown.ForEach(x => x.bitmap.Dispose());
		}

		///<summary>Change Plan offers what somebody of the family has or is covered by. The subscriber can be of another family: the plan is the family's all the same.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePlanThatWasJustChosen_IsNamedAsFromTheDatabase() {
			ScratchDb.Connect(_dbName);
			B.PayPlan payPlanOther=B.PayPlans.GetOne(_payPlanNumInsOther);
			B.PatPlan patPlan=new B.PatPlan { PatNum=_patient.PatNum,Ordinal=9,InsSubNum=payPlanOther.InsSubNum,PatID="" };
			patPlan.PatPlanNum=Crud.PatPlanCrud.Insert(patPlan);
			try {
				OpenPmsDentalBusiness.Api.InsuranceSetup.InsPlanChoice insPlanChoice=OpenPmsDentalBusiness.Api.InsuranceSetup.InsPlanChoices.Read(_patient.PatNum).Items.Single(x => x.InsSubNum==payPlanOther.InsSubNum);
				List<string> listTexts=new List<string>();
				WindowRig.Run(() => {
					foreach(bool isApi in new[] { false,true }) {
						using Rig rig=new Rig(isApi);
						rig.Show(_payPlanNumIns);
						B.PayPlan payPlan=WindowRig.Get<B.PayPlan>(rig.WindowShown!,"_payPlan");
						payPlan.PlanNum=insPlanChoice.PlanNum;
						payPlan.InsSubNum=insPlanChoice.InsSubNum;
						listTexts.Add((string)typeof(FormPayPlan).GetMethod("GetInsuranceText",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,new[] { insPlanChoice.GetType() })!
							.Invoke(rig.WindowShown,new object[] { insPlanChoice })!);
					}
				});
				Assert.AreEqual("Sample Dental Insura... (Carl Fictional)",listTexts[0]);
				Assert.AreEqual(listTexts[0],listTexts[1]);
			}
			finally {
				ScratchDb.Connect(_dbName);
				Crud.PatPlanCrud.Delete(patPlan.PatPlanNum);
			}
		}

		[TestMethod]
		[Timeout(300000)]
		public void EachKindOfPlan_LooksTheSame() {
			WindowRig.Run(() => {
				AssertSame(x => x.Show(_payPlanNum),"a patient's","Old Payment Plan","textAmtPaid: 80.00","#1001","textTotalTxAmt: 400.00","Sampleton, Anna");
				AssertSame(x => x.Show(_payPlanNumIns),"an insurance's","Insurance Payment Plan","textInsPlan: Sample Dental Insura... (Anna Sampleton)","textAmtPaid: 87.50","#7001","No Finalized Payment");
				AssertSame(x => x.Show(_payPlanNumInsOther),"of another family's insurance","textInsPlan: (other fam):Sample Dental Insura... (Carl Fictional)");
				AssertSame(x => x.Show(_payPlanNumClosed),"a closed one","Reopen");
				AssertSame(x => x.Show(_payPlanNumOther),"with a guarantor of another family","Fictional, Carl");
				AssertSame(x => x.ShowNew(isInsurance:false),"a new one","textAmount: 120.50");
				AssertSame(x => x.ShowNew(isInsurance:true),"a new one of an insurance","textAmount: 120.50");
			});
		}

		[TestMethod]
		[Timeout(300000)]
		public void WhatIsDone_LooksTheSame() {
			WindowRig.Run(() => {
				AssertSame(x => { x.Show(_payPlanNum); x.Get<OpenPmsDental.UI.CheckBox>("checkExcludePast").Checked=!x.Get<OpenPmsDental.UI.CheckBox>("checkExcludePast").Checked; },"the past hidden");
				AssertSame(x => { x.Show(_payPlanNumOther); x.Get<Control>("textPaymentCount").Text="4"; x.CreateSchedule(); },"a new schedule");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void APlan_IsOneCall_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				foreach(long payPlanNum in new[] { _payPlanNum,_payPlanNumIns }) {
					List<string> listCommands=ClaimWindowRig.Listen(() => {
						rig.Show(payPlanNum);
						rig.Get<OpenPmsDental.UI.CheckBox>("checkExcludePast").Checked=!rig.Get<OpenPmsDental.UI.CheckBox>("checkExcludePast").Checked;
						WindowRig.Call(rig.WindowShown!,"FillSignatureBox");
					});
					Assert.AreEqual("",string.Join("\r\n",listCommands));
					CollectionAssert.AreEqual(new[] { "GET /payplans/"+payPlanNum+"/Edit" },rig.TakeCalls());
				}
				rig.ShowNew(isInsurance:true);
				CollectionAssert.AreEqual(new[] { "GET /payplans/NewEdit?PatNum="+_patient.PatNum },rig.TakeCalls());
			});
		}

		///<summary>What the patient paid meanwhile is in the grid and in the figures. What was typed stays, and the guarantor of a plan with payments stays too.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APaymentElsewhere_Shows_AndLeavesWhatWasTyped() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Show(_payPlanNumOther);
				rig.Get<Control>("textAmount").Text="77";
				rig.Get<Control>("textNote").Text="Typed here";
				int countRows=rig.Get<GridOD>("gridCharges").ListGridRows.Count;
				rig.Practice!.Pay(_payPlanNumOther,15.25);
				rig.AskAgain();
				rig.WaitUntil(() => rig.Get<Control>("textAmtPaid").Text=="15.25","the payment");
				Assert.HasCount(countRows+1,rig.Get<GridOD>("gridCharges").ListGridRows);
				Assert.AreEqual("77",rig.Get<Control>("textAmount").Text);
				Assert.AreEqual("Typed here",rig.Get<Control>("textNote").Text);
				WindowRig.Call(rig.WindowShown!,"butChangeGuar_Click");
			});
			Assert.HasCount(1,listMessages);
			StringAssert.StartsWith(listMessages[0].Trim(),"Not allowed to change the guarantor because payments are attached.");
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADeletedOne_IsSaid_AndClosesTheWindow() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Practice!.Delete(_payPlanNumOther);
				Form form=new FormPayPlan(new B.PayPlan { PayPlanNum=_payPlanNumOther });
				rig.WindowShown=form;
				form.StartPosition=FormStartPosition.Manual;
				form.Location=new Point(-6000,0);
				form.Show();
				rig.WaitUntil(() => form.IsDisposed || !form.Visible,"closed");
			});
			Assert.HasCount(1,listMessages);
			StringAssert.StartsWith(listMessages[0].Trim(),"The payment plan has been deleted.");
		}

		///<summary>A new plan that Print has stored, cancelled while the server is away or refuses: it cannot be deleted, and nobody could leave the window. No goes back; Yes closes, and the text says where the plan
		///is. When the program logs off by itself nothing is asked, and the user reads it at the next sign-in.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(503,"It may still be on the account.")]
		[DataRow(409,"It stays on the account until somebody deletes it there.")]
		public void ANewOneThatWasPrinted_AndCannotBeDeleted_CanBeLeft(int status,string stays) {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			bool isLeaving=false;
			List<Form> OpenPrinted(Rig rig) {
				rig.Show(_payPlanNumOther);
				((FormPayPlan)rig.WindowShown!).IsNew=true;
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger;
				rig.Kit!.Server.FuncRaw=x => new FakeRawAnswer { Status=status,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now\",\"status\":"+status+"}") };
				return new List<Form> { rig.WindowShown };
			}
			try {
				List<string> listMessages=WindowRig.Run(() => {
					using(Rig rig=new Rig(isApi:true)) {
						Form form=OpenPrinted(rig).Single();
						form.Close();
						Assert.IsTrue(form.Visible,"No goes back.");
						isLeaving=true;
						form.Close();
						Assert.IsFalse(form.Visible);
					}
					using(Rig rig=new Rig(isApi:true)) {
						Form form=OpenPrinted(rig).Single();
						PatientNoteL.IsLogOffForced=true;
						form.Close();
						Assert.IsFalse(form.Visible);
						Assert.AreEqual(0,listTold.Count);
					}
				},form => {//the rig presses No
					System.Windows.Forms.Button? button=isLeaving ? form.Controls.OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text=="&Yes") : null;
					button?.BeginInvoke(new Action(() => button.PerformClick()));
					return button!=null;
				});
				List<string> listAsked=listMessages.Where(x => x.Contains("This new payment plan was stored when it was printed",StringComparison.Ordinal)).ToList();
				Assert.HasCount(2,listAsked,string.Join(" | ",listMessages));
				Assert.HasCount(2,listMessages,"Nobody is told to press Save, which would store it again: "+string.Join(" | ",listMessages));
				StringAssert.Contains(listAsked[0],stays);
				PatientNoteL.TellWaiting();
				StringAssert.Contains(listTold.Single(),stays);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
		}

		///<summary>Without an answer nothing can be typed or saved, and the reason is on the window.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APartThatIsMissing_IsNotEmpty() {
			WindowRig.Run(() => {
				foreach(string part in new[] { "PayPlan","Charges","Splits","Payments","InsurancePayments","Patients" }) {
					using Rig rig=new Rig(isApi:true);
					rig.Practice!.PartMissing=part;
					FormPayPlan formPayPlan=new FormPayPlan(new B.PayPlan { PayPlanNum=_payPlanNum });
					rig.WindowShown=formPayPlan;
					formPayPlan.StartPosition=FormStartPosition.Manual;
					formPayPlan.Location=new Point(-6000,0);
					formPayPlan.Show();
					rig.WaitUntil(() => rig.Notice.Visible && rig.Notice.Text.Contains("The payment plan cannot be shown now."),part);
					Assert.IsFalse(rig.Get<Control>("butSave").Enabled,part);
					Assert.AreEqual("",rig.Get<Control>("textAmount").Text,part);
				}
			});
		}

		///<summary>The credits: what is left with everything counted and with only what is attached; procedures without a credit hidden; one chosen, one added.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void TheCredits_LookTheSame() {
			WindowRig.Run(() => {
				AssertSame(x => x.ShowCredits(_payPlanNum),"the credits","120.00","380.00","None");
				AssertSame(x => { x.ShowCredits(_payPlanNum); x.Get<OpenPmsDental.UI.CheckBox>("checkShowImplicit").Checked=true; },"only what is attached");
				AssertSame(x => { x.ShowCredits(_payPlanNum); x.Get<OpenPmsDental.UI.CheckBox>("checkHideUnattached").Checked=true; },"hidden");
				AssertSame(x => x.ShowCredits(_payPlanNumClosed),"a plan without credits");
				AssertSame(x => { x.ShowCredits(_payPlanNum); x.SelectCredit(_procNumPlanned,isCharge:true); },"a credit chosen","butAddOrUpdate: Update");
				AssertSame(x => { x.ShowCredits(_payPlanNum); x.SelectCredit(_procNumPlanned); WindowRig.Call(x.WindowShown!,"butAddOrUpdate_Click"); },"one added");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheCredits_AreOneCall_AndWhatIsPaidElsewhereShows() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.ShowCredits(_payPlanNum);
				List<string> listCalls=rig.TakeCalls();
				Assert.AreEqual("GET /accountmodules/"+_patient.PatNum+"/Charges?Scope=Family&Planned=true",listCalls[0]);
				Assert.HasCount(2,listCalls,string.Join(" | ",listCalls));
				StringAssert.StartsWith(listCalls[1],"GET /payplans?","The kind of the plans, which the answer doesn't have.");
				List<string> listCommands=ClaimWindowRig.Listen(() => {
					rig.Get<OpenPmsDental.UI.CheckBox>("checkShowImplicit").Checked=true;
					rig.Get<OpenPmsDental.UI.CheckBox>("checkShowImplicit").Checked=false;
					rig.SelectCredit(_procNumPlanned);
				});
				Assert.AreEqual("",string.Join("\r\n",listCommands));
				Assert.HasCount(0,rig.TakeCalls());
				rig.Get<Control>("textAmt").Text="12";
				int countRows=rig.Get<GridOD>("gridMain").ListGridRows.Count;
				rig.Practice!.PayProcedure(_procNumDynamic);
				rig.AskDialogAnew();
				rig.WaitUntil(() => rig.Get<GridOD>("gridMain").ListGridRows.Count==countRows-1,"the payment");
				Assert.AreEqual("12",rig.Get<Control>("textAmt").Text);
				Assert.AreEqual(_procNumPlanned,rig.Get<GridOD>("gridMain").SelectedTags<B.PayPlanEdit.PayPlanEntry>().Single().ProcNumOrd);
			});
		}

		///<summary>A procedure on a dynamic plan, one that has charged for it and one that has not yet.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACreditForAProcedureOnADynamicPlan_IsRefusedBothWays() {
			foreach((bool isApi,long procNum) in new[] { (false,_procNumDynamic),(true,_procNumDynamic),(false,_procNumLinked),(true,_procNumLinked) }) {
				List<string> listMessages=WindowRig.Run(() => {
					using Rig rig=new Rig(isApi);
					rig.ShowCredits(_payPlanNum);
					int countCredits=WindowRig.Get<List<B.PayPlanCharge>>(rig.WindowShown!,"ListPayPlanChargesCredit").Count;
					rig.SelectCredit(procNum);
					rig.Get<Control>("textAmt").Text="5";//all of it can be on the other plan
					WindowRig.Call(rig.WindowShown!,"butAddOrUpdate_Click");
					Assert.HasCount(countCredits,WindowRig.Get<List<B.PayPlanCharge>>(rig.WindowShown!,"ListPayPlanChargesCredit"));
				});
				Assert.HasCount(1,listMessages);
				StringAssert.StartsWith(listMessages[0].Trim(),"This procedure is already linked to a payment plan.");
			}
		}

		///<summary>The sheet that is printed and signed: its fields, with the card that pays the plan, and its schedule. From one more answer, and the cards' where the sheet has their field.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void TheSheetOfAPlan_IsTheSame() {
			foreach(long payPlanNum in new[] { _payPlanNum,_payPlanNumIns,_payPlanNumOther,_payPlanNumDynamic }) {
				string[] arrayTexts=new string[2];
				for(int i=0;i<2;i++) {
					WindowRig.Run(() => {
						using Rig rig=new Rig(isApi:i==1);
						if(payPlanNum==_payPlanNumDynamic) {
							rig.ShowDynamic(payPlanNum);
						}
						else {
							rig.Show(payPlanNum);
						}
						B.PayPlan payPlan=B.PayPlans.GetOne(payPlanNum);
						if(i==1) {
							rig.TakeCalls();//also the plan's row, which the test itself asked for
						}
						B.Sheet sheet=(B.Sheet)rig.WindowShown!.GetType().GetMethod("PayPlanToSheet",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(rig.WindowShown,new object[] { payPlan })!;
						using DataTable table=B.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(sheet,null,"PayPlanMain",null,null);
						arrayTexts[i]=string.Join("\n",sheet.SheetFields.Where(x => x.FieldName!="").Select(x => x.FieldName+": "+x.FieldValue))+"\n"
							+string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join("|",table.Columns.Cast<DataColumn>().Select(y => x[y]))));
						if(i==1) {
							List<string> listCalls=rig.TakeCalls();
							Assert.AreEqual("GET /payplans/"+payPlanNum+"/Edit",listCalls[0]);
							Assert.IsTrue(listCalls.Skip(1).All(x => x.StartsWith("GET /creditcards?PatNum=") || x.StartsWith("GET /procedurelogs?")),string.Join("\n",listCalls));
						}
					});
				}
				Assert.AreEqual(arrayTexts[0],arrayTexts[1],"Plan "+payPlanNum);
				Assert.AreEqual(payPlanNum==_payPlanNum,arrayTexts[1].Contains("ccNumberMaskedWithExp: XXXXXXXXXXXX4321 Exp "),arrayTexts[1]);
			}
		}

		#region Paid and Left on the sheet
		///<summary>As a server would say of these plans, which have nothing of its finer rules: one installment for each day, those that a dynamic plan is still to charge too, and the plan's money on the oldest first.</summary>
		private static PayPlanStanding MakeStanding(long payPlanNum) {
			B.PayPlan payPlan=B.PayPlans.GetOne(payPlanNum);
			List<(DateTime date,decimal amount,long num)> listCharges=B.PayPlanCharges.GetForPayPlan(payPlanNum).Where(x => x.ChargeType==B.PayPlanChargeType.Debit)
				.Select(x => (x.ChargeDate.Date,(decimal)(x.Principal+x.Interest),x.PayPlanChargeNum)).ToList();
			if(payPlan.IsDynamic) {
				listCharges.AddRange(MakeProjected(payPlan).Select(x => (x.ChargeDate!.Value.ToDateTime(TimeOnly.MinValue),(x.Principal??0)+(x.Interest??0),0L)));
			}
			List<PayPlanInstallment> listInstallments=listCharges.GroupBy(x => x.date).OrderBy(x => x.Key).Select(x => new PayPlanInstallment { Date=DateOnly.FromDateTime(x.Key),IsToCome=x.Key>DateTime.Today || x.All(y => y.num==0),
				Owed=x.Sum(y => y.amount),Charges=x.Where(y => y.num!=0).Select(y => new PayPlanInstallmentChargesItem { PayPlanChargeNum=y.num }).ToList() }).ToList();
			decimal money=(decimal)B.PaySplits.GetForPayPlans(new List<long> { payPlanNum }).Sum(x => x.SplitAmt);
			foreach(PayPlanInstallment payPlanInstallment in listInstallments) {
				payPlanInstallment.Paid=Math.Min(money,payPlanInstallment.Owed);
				payPlanInstallment.Left=payPlanInstallment.Owed-payPlanInstallment.Paid;
				money-=payPlanInstallment.Paid;
			}
			return new PayPlanStanding { PayPlanNum=payPlanNum,DateAsOf=DateOnly.FromDateTime(DateTime.Today),Installments=listInstallments };
		}

		private static B.Sheet MakeSheet(Rig rig,long payPlanNum) {
			if(payPlanNum==_payPlanNumDynamic) {
				rig.ShowDynamic(payPlanNum);
			}
			else {
				rig.Show(payPlanNum);
			}
			return (B.Sheet)rig.WindowShown!.GetType().GetMethod("PayPlanToSheet",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(rig.WindowShown,new object[] { B.PayPlans.GetOne(payPlanNum) })!;
		}

		///<summary>PLAN-RECKON: the built-in sheet has the columns Paid and Left, with a figure on the last line of each installment's day and their sums. A sheet of the practice's own has them only when they were chosen.
		///From a server 1.0.0 they are left out, the other columns are as wide as ever, and the sheet is drawn.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void TheSheetOfAPlan_HasPaidAndLeft_OnlyFromAServerThatWorksThemOut() {
			string folder=Environment.GetEnvironmentVariable("OPMS_PLAN_LISTS_GALLERY")??"";
			foreach(long payPlanNum in new[] { _payPlanNum,_payPlanNumDynamic }) {
				foreach(bool isServed in new[] { false,true }) {
					WindowRig.Run(() => {
						using Rig rig=new Rig(isApi:true);
						PayPlanStanding payPlanStanding=MakeStanding(payPlanNum);
						rig.Practice!.FuncGetStanding=x => isServed ? payPlanStanding : null;
						B.Sheet sheet=MakeSheet(rig,payPlanNum);
						B.SheetField sheetField=sheet.SheetFields.Single(x => x.FieldName=="PayPlanMain");
						using DataTable table=B.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(sheet,null,"PayPlanMain",null,null);
						List<B.DisplayField> listColumns=B.SheetUtil.GetGridColumnsAvailable("PayPlanMain",sheetField.FieldValue,table);
						List<B.DisplayField> listColumnsOwn=B.SheetUtil.GetGridColumnsAvailable("PayPlanMain","",table);
						Assert.AreEqual(isServed,table.Columns.Contains("Paid"));
						Assert.AreEqual(isServed ? "Paid Left" : "Adjustment balance",string.Join(" ",listColumns.Skip(listColumns.Count-2).Select(x => x.InternalName)));
						Assert.AreEqual(720,listColumnsOwn.Sum(x => x.ColumnWidth),"A sheet of the practice's own, not chosen.");
						Assert.AreEqual(isServed ? 729 : 720,listColumns.Sum(x => x.ColumnWidth));
						if(isServed) {
							List<DataRow> listRows=table.Rows.Cast<DataRow>().ToList();
							Assert.HasCount(payPlanStanding.Installments.Count,listRows.SkipLast(1).Where(x => x["Left"].ToString()!="").ToList());
							Assert.AreEqual(payPlanStanding.Installments.Sum(x => x.Paid).ToString("n")+" "+payPlanStanding.Installments.Sum(x => x.Left).ToString("n"),listRows.Last()["Paid"]+" "+listRows.Last()["Left"]);
							DataRow dataRowFirst=listRows.First(x => x["Left"].ToString()!="");
							Assert.AreEqual(payPlanStanding.Installments[0].Paid.ToString("n")+" "+payPlanStanding.Installments[0].Left.ToString("n"),dataRowFirst["Paid"]+" "+dataRowFirst["Left"]);
						}
						B.SheetUtil.CalculateHeights(sheet);
						string file=Path.Combine(folder=="" ? _folderTemp : folder,"printed-"+(payPlanNum==_payPlanNumDynamic ? "dynamic" : "older")+"-"+(isServed ? "after" : "before")+".pdf");
						Directory.CreateDirectory(Path.GetDirectoryName(file)!);
						((B.PayPlan)B.SheetParameter.GetParamByName(sheet.Parameters,"payplan").ParamValue).Signature="";//the made-up one is none; the window gives its key at the print
						//By its name: what it returns is of a library that this project doesn't know.
						typeof(SheetPrinting).GetMethod("CreatePdf")!.Invoke(null,new object?[] { sheet,file,null,null,null,null,null,true });
						Assert.IsTrue(new FileInfo(file).Length>1000,file);
					});
				}
			}
		}

		///<summary>Edit Sheet Grid: the columns are off in a grid that is new or was there before, and are kept in the field that a grid has empty otherwise. Other grids haven't the choice.</summary>
		[TestMethod]
		public void EditSheetGrid_TheColumnsPaidAndLeft_AreChosenThere() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				foreach(string gridType in new[] { "PayPlanMain","StatementMain" }) {
					B.SheetFieldDef sheetFieldDef=B.SheetFieldDef.NewGrid(gridType,80,455,720,30,fontSize:9,fontName:"Tahoma");
					using FormSheetFieldGrid formSheetFieldGrid=new FormSheetFieldGrid { SheetDefCur=new B.SheetDef(B.SheetTypeEnum.PaymentPlan),SheetFieldDefCur=sheetFieldDef,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-6000,0) };
					formSheetFieldGrid.Show();
					OpenPmsDental.UI.CheckBox checkPaidLeft=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSheetFieldGrid,"checkPaidLeft");
					Assert.AreEqual(gridType=="PayPlanMain",checkPaidLeft.Visible);
					Assert.IsFalse(checkPaidLeft.Checked);
					if(gridType=="PayPlanMain") {
						checkPaidLeft.Checked=true;
						WindowRig.Call(formSheetFieldGrid,"checkPaidLeft_Click");
					}
					WindowRig.Call(formSheetFieldGrid,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formSheetFieldGrid.DialogResult);
					Assert.AreEqual(gridType=="PayPlanMain" ? "PaidLeft 729" : " "+sheetFieldDef.Width,sheetFieldDef.FieldValue+" "+sheetFieldDef.Width);
				}
			});
		}
		#endregion Paid and Left on the sheet

		[TestMethod]
		public void TheInsurance_IsNamedAsBefore() {
			Assert.AreEqual("Twenty characters ok (A)",PayPlanEditData.GetInsuranceText("Twenty characters ok","A",isOfOtherFamily:false));
			Assert.AreEqual("(other fam):Twenty-one character... (A)",PayPlanEditData.GetInsuranceText("Twenty-one characters","A",isOfOtherFamily:true));
		}
	}
}
