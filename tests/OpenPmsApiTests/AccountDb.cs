// READS-RD6 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-RD6.md, part 1): a small practice for the tests of the Account: a mother and a child with a payment, a call and notes, and somebody with
// a long account; and getAccountModule over what the database has of them. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>What the API knows of one patient's account.</summary>
	internal sealed class AccountFacts {
		public List<B.Patient> Members=new List<B.Patient>();
		public B.PatientNote PatientNote=new B.PatientNote();
		///<summary>Of the whole family, oldest first.</summary>
		public List<AccountEntry> Entries=new List<AccountEntry>();
		public List<AccountCommRow> CommLog=new List<AccountCommRow>();
		public List<B.Popup> PopUps=new List<B.Popup>();
		public List<AccountPayPlan> PayPlans=new List<AccountPayPlan>();
	}

	///<summary>getAccountModule. FuncGetFacts: null for a patient that does not exist.</summary>
	internal sealed class AccountFactsPractice:ScreenPractice {
		public Func<long,AccountFacts?> FuncGetFacts=_ => null;
		///<summary>Entries that one answer has.</summary>
		public int CountInPage=1000;
		///<summary>While set, the older pages wait for it.</summary>
		public volatile ManualResetEventSlim? HoldOlder;
		///<summary>What a patient owes: getAccountCharges.</summary>
		public Func<long,AccountCharges>? FuncGetCharges;

		public AccountFactsPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith(AccountPractice.PATH,StringComparison.Ordinal);
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			if(path.EndsWith("/Charges",StringComparison.Ordinal)) {
				return ToNode(FuncGetCharges!(long.Parse(path.Split('/')[4],CultureInfo.InvariantCulture)));
			}
			long patNum=long.Parse(path=="" ? dictQuery["PatNum"] : path.Substring(AccountPractice.PATH.Length),CultureInfo.InvariantCulture);
			AccountFacts? accountFacts=FuncGetFacts(patNum);
			if(accountFacts==null) {
				return null;
			}
			bool isOlder=dictQuery.TryGetValue("EntriesBefore",out string? before);
			if(isOlder) {
				HoldOlder?.Wait(TimeSpan.FromSeconds(20));
			}
			DateOnly dateBefore=isOlder ? DateOnly.Parse(before!,CultureInfo.InvariantCulture) : DateOnly.MaxValue;
			bool isFamily=dictQuery.GetValueOrDefault("IsFamily")=="true";
			Dictionary<long,decimal> dictBalances=accountFacts.Members.ToDictionary(x => x.PatNum,x => 0m);
			List<AccountEntry> listEntries=new List<AccountEntry>();
			decimal balance=0;
			lock(accountFacts) {
				foreach(AccountEntry accountEntry in accountFacts.Entries) {
					decimal amount=(accountEntry.Charge??0)-(accountEntry.Credit??0);
					dictBalances[accountEntry.PatNum]+=amount;
					if(!isFamily && accountEntry.PatNum!=patNum) {
						continue;
					}
					balance+=amount;
					accountEntry.Balance=balance;
					listEntries.Add(accountEntry);
				}
			}
			List<AccountEntry> listOfPage=listEntries.Where(x => x.Date<dateBefore).TakeLast(CountInPage).ToList();
			B.Patient guarantor=accountFacts.Members[0];
			JsonObject jsonObject=new JsonObject {
				["PatNum"]=patNum,["IsFamily"]=isFamily,["ETags"]=new JsonArray(),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(accountFacts.Members.Select(x => (JsonNode)x.PatNum).ToArray()) },
				["Family"]=new JsonObject { ["Guarantor"]=guarantor.PatNum,["Members"]=ToArray(accountFacts.Members.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<B.Patient>(),x))) },
				["MemberFacts"]=ToArray(accountFacts.Members.Select(x => ToNode(new PatientMemberFacts { PatNum=x.PatNum }))),["OtherPatients"]=new JsonArray(),
				["PatientNote"]=ApiRowValues.ToJson(ApiRowTables.Get<B.PatientNote>(),accountFacts.PatientNote),
				["Aging"]=ToNode(new AccountModuleAging { PatNum=patNum,Guarantor=guarantor.PatNum,DateAsOf=DateOnly.FromDateTime(DateTime.Today),Bal0To30=(decimal)guarantor.Bal_0_30,Bal31To60=(decimal)guarantor.Bal_31_60,
					Bal61To90=(decimal)guarantor.Bal_61_90,BalOver90=(decimal)guarantor.BalOver90,BalTotal=(decimal)guarantor.BalTotal,EstBal=(decimal)guarantor.BalTotal,PatEstBal=dictBalances[patNum] }),
				["InsEstimates"]=new JsonArray(),["Unearned"]=new JsonArray(),["ProblemProcs"]=new JsonArray(),["PayPlans"]=ToArray(accountFacts.PayPlans.Select(ToNode)),["RepeatCharges"]=new JsonArray(),
				["Balances"]=ToArray(accountFacts.Members.Select(x => ToNode(new AccountModuleBalancesItem { PatNum=x.PatNum,Balance=dictBalances[x.PatNum] }))),
				["Entries"]=ToArray(listOfPage.Select(ToNode)),
			};
			if(listOfPage.Count>0 && listOfPage[0].Date>listEntries[0].Date) {
				jsonObject["EntriesNext"]=listOfPage[0].Date!.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}
			foreach(string part in (dictQuery.GetValueOrDefault("Parts")??"").Split(',')) {
				switch(part) {
					case "CommLog": jsonObject["CommLog"]=ToArray(accountFacts.CommLog.Select(ToNode)); break;
					case "PopUps": jsonObject["PopUps"]=ToArray(accountFacts.PopUps.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<B.Popup>(),x))); break;
					case "Insurance":
						jsonObject["Insurance"]=new JsonArray(new JsonObject { ["PatNum"]=patNum,["Items"]=new JsonArray() });
						jsonObject["BenefitsLeft"]=new JsonArray();
						break;
					case "HiddenSplits": jsonObject["HiddenSplits"]=new JsonArray(); break;
					case "PatFields": jsonObject["PatFields"]=new JsonArray(); break;
					case "SuperFamily": jsonObject["SuperFamilyMembers"]=new JsonArray(); break;
					case "Ortho": jsonObject["Ortho"]=new JsonObject { ["DateFirstProc"]=null,["MonthsTotal"]=0,["MonthsInTreatment"]=null,["LastClaims"]=new JsonArray(),["OrthoCases"]=new JsonArray() }; break;
					case "ServiceDateView": jsonObject["ServiceDateView"]=new JsonObject { ["Items"]=new JsonArray() }; break;
				}
			}
			return jsonObject;
		}
	}

	internal sealed class AccountDb {
		public readonly long ProvNum;
		public readonly long AdjType;
		public readonly B.Patient Anna;
		///<summary>Anna's child.</summary>
		public readonly B.Patient Ben;
		///<summary>60 adjustments, one a day.</summary>
		public readonly B.Patient Olga;

		private B.Patient AddPatient(string fName,long guarantor) {
			B.Patient patient=new B.Patient { LName="Sampleton",FName=fName,Birthdate=new DateTime(1984,10,12),PatStatus=B.PatientStatus.Patient,PriProv=ProvNum,Guarantor=guarantor };
			patient.PatNum=B.Crud.PatientCrud.Insert(patient);
			if(guarantor==0) {
				patient.Guarantor=patient.PatNum;
				B.Crud.PatientCrud.Update(patient);
			}
			return patient;
		}

		private void AddAdjustment(B.Patient patient,double amount,int daysAgo,string note="") {
			DateTime date=DateTime.Today.AddDays(-daysAgo);
			B.Crud.AdjustmentCrud.Insert(new B.Adjustment { PatNum=patient.PatNum,AdjAmt=amount,AdjDate=date,ProcDate=date,DateEntry=date,AdjType=AdjType,ProvNum=ProvNum,AdjNote=note });
		}

		///<summary>In the database that the program is connected to, a new one. The areas are not routed meanwhile.</summary>
		public static AccountDb Fill() {
			Func<ApiArea,bool>? funcBefore=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => false;
			try {
				return new AccountDb();
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=funcBefore;
			}
		}

		private AccountDb() {
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyNoClinics,true);
			ProvNum=B.Crud.ProviderCrud.Insert(new B.Provider { Abbr="DocS",LName="Sample",FName="Dana" });
			AdjType=B.Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.AdjTypes,ItemName="Synthetic adjustment",ItemValue="+" });
			B.Cache.Refresh(B.InvalidType.AllLocal);
			long payType=B.Defs.GetDefsForCategory(B.DefCat.PaymentTypes,true)[0].DefNum;
			Anna=AddPatient("Anna",0);
			Ben=AddPatient("Ben",Anna.PatNum);
			Olga=AddPatient("Olga",0);
			AddAdjustment(Anna,100,40);
			AddAdjustment(Ben,55,38);
			AddAdjustment(Anna,-15,35,"Courtesy");
			for(int i=0;i<60;i++) {
				AddAdjustment(Olga,i+1,100-i);
			}
			B.Payment payment=new B.Payment { PatNum=Anna.PatNum,PayType=payType,PayAmt=30,PayDate=DateTime.Today.AddDays(-30),CheckNum="1001",PayNote="Sample payment note" };
			payment.PayNum=B.Crud.PaymentCrud.Insert(payment);
			B.Crud.PaySplitCrud.Insert(new B.PaySplit { PayNum=payment.PayNum,PatNum=Anna.PatNum,SplitAmt=30,DatePay=payment.PayDate,ProcDate=payment.PayDate,ProvNum=ProvNum });
			B.Crud.CommlogCrud.Insert(new B.Commlog { PatNum=Anna.PatNum,CommDateTime=DateTime.Today.AddDays(-20).AddHours(9),Note="Sample call",CommType=B.Defs.GetDefsForCategory(B.DefCat.CommLogTypes,true)[0].DefNum,
				Mode_=B.CommItemMode.Phone,CommSource=B.CommItemSource.User });
			B.Crud.PopupCrud.Insert(new B.Popup { PatNum=Anna.PatNum,Description="Sample pop-up",PopupLevel=B.EnumPopupLevel.Family,DateTimeEntry=new DateTime(2026,1,2) });
			foreach(B.Patient patient in new[] { Anna,Ben,Olga }) {
				B.PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
			}
			B.DataCore.NonQ("UPDATE patientnote SET FamFinancial='Sample family note' WHERE PatNum="+Anna.PatNum);
			B.DataCore.NonQ("UPDATE patient SET FamFinUrgNote='Sample urgent note' WHERE PatNum="+Anna.PatNum);
			B.Ledgers.ComputeAging(Anna.PatNum,DateTime.Today);
			B.Ledgers.ComputeAging(Olga.PatNum,DateTime.Today);
		}

		///<summary>As the database has it.</summary>
		public static AccountFacts GetFacts(B.Patient patient) {
			AccountFacts accountFacts=new AccountFacts { Members=B.Patients.GetFamily(patient.PatNum).ListPats.ToList() };
			accountFacts.PatientNote=B.PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
			string patNums=string.Join(",",accountFacts.Members.Select(x => x.PatNum));
			foreach(B.Adjustment adjustment in B.Crud.AdjustmentCrud.SelectMany("SELECT * FROM adjustment WHERE PatNum IN("+patNums+") ORDER BY AdjDate,AdjNum")) {
				accountFacts.Entries.Add(new AccountEntry { Type="Adjustment",PatNum=adjustment.PatNum,ProvNum=adjustment.ProvNum,Date=DateOnly.FromDateTime(adjustment.AdjDate),
					Charge=adjustment.AdjAmt>0 ? (decimal)adjustment.AdjAmt : (decimal?)null,Credit=adjustment.AdjAmt<0 ? (decimal)-adjustment.AdjAmt : (decimal?)null,
					Adjustment=new AccountEntryAdjustment { AdjNum=adjustment.AdjNum,AdjType=adjustment.AdjType,AdjNote=adjustment.AdjNote=="" ? null : adjustment.AdjNote } });
			}
			foreach(B.PaySplit paySplit in B.Crud.PaySplitCrud.SelectMany("SELECT * FROM paysplit WHERE PatNum IN("+patNums+")")) {
				B.Payment payment=B.Payments.GetPayment(paySplit.PayNum);
				accountFacts.Entries.Add(new AccountEntry { Type="Payment",PatNum=paySplit.PatNum,ProvNum=paySplit.ProvNum,Date=DateOnly.FromDateTime(payment.PayDate),Credit=(decimal)paySplit.SplitAmt,
					Payment=new AccountEntryPayment { PayNum=payment.PayNum,PatNum=payment.PatNum,PayAmt=(decimal)payment.PayAmt,PayType=payment.PayType,CheckNum=payment.CheckNum,PayNote=payment.PayNote } });
			}
			accountFacts.Entries=accountFacts.Entries.OrderBy(x => x.Date).ToList();
			foreach(B.Commlog commlog in B.Crud.CommlogCrud.SelectMany("SELECT * FROM commlog WHERE PatNum IN("+patNums+")")) {
				accountFacts.CommLog.Add(new AccountCommRow { Type="Commlog",Number=commlog.CommlogNum,PatNum=commlog.PatNum,DateTime=PracticeClock.ToApi(commlog.CommDateTime),Note=commlog.Note,CommType=commlog.CommType,
					CommSource=commlog.CommSource.ToString(),Mode=commlog.Mode_.ToString() });
			}
			accountFacts.PopUps=B.Popups.GetForPatient(patient);
			return accountFacts;
		}

		///<summary>What the module asks the database for one patient; the drawing itself is the same both ways.</summary>
		public static void ReadDirect(long patNum) {
			B.AccountModules.GetAll(patNum,DateTime.MinValue,DateTime.MaxValue,intermingled:false,showProcBreakdown:true,showPayNotes:true,showAdjNotes:true,doMakeSecLog:true,doGetOrtho:false);
		}
	}
}
