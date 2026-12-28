// The reports of patients, birthdays and recalls, and the accounting reports. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ListReportsDbTests {
		private static readonly DateTime DATE=new DateTime(2005,3,10);

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static string Unique(string text) {
			return text+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		#region Patients
		[TestMethod]
		public void ActivePatients_AllBillingTypes_HasAPatientOfAHiddenOne() {
			Def def=DefT.CreateDefinition(DefCat.BillingTypes,Unique("Type "),isHidden:true);
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"),billingType:def.DefNum);
			ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"",100,DATE);
			List<long> listBillingTypes=Defs.GetDefsForCategory(DefCat.BillingTypes,true).Select(x => x.DefNum).ToList();//what the window lists
			foreach(bool hasAllBilling in new[] { true,false }) {
				DataTable table=RpActivePatients.GetActivePatientTable(DATE,DATE,new List<long>(),new List<long>(),listBillingTypes,new List<long> { (long)PatientStatus.Patient },
					true,true,hasAllBilling);
				Assert.AreEqual(hasAllBilling ? 1 : 0,table.Select().Count(x => x["name"].ToString()!.StartsWith(patient.LName)),"hasAllBilling "+hasAllBilling);
			}
		}

		[TestMethod]
		public void NewPatients_TwoReferralsOfTheSameOrder_IsOnePatient() {
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"",100,DATE);
			string name=Unique("Ref");
			foreach(string letter in new[] { "B","A" }) {
				RefAttachT.CreateRefAttach(ReferralT.CreateReferralWithoutRefAttach(0,lName:name+letter,fName:"Sam"),patient.PatNum,DATE,ReferralType.RefFrom,ReferralToStatus.None);
			}
			DataRow row=RpNewPatients.GetNewPatients(DATE,DATE,new List<long>(),false,false,true).Select().Single(x => x["LName"].ToString()==patient.LName);
			Assert.AreEqual(name+"B, Sam",row["refname"].ToString(),"the one entered first");
		}

		[TestMethod]
		public void Birthdays_BornOnFebruary29_CountOnFebruary28_InAYearWithoutThatDay() {
			string lName=Unique("Test");
			PatientT.CreatePatient(lName:lName,fName:"Leap",birthDate:new DateTime(2000,2,29));
			PatientT.CreatePatient(lName:lName,fName:"Before",birthDate:new DateTime(2000,2,28));
			PatientT.CreatePatient(lName:lName,fName:"After",birthDate:new DateTime(2000,3,1));
			foreach((string from,string to,string names) in new[] {
				("2027-02-28","2027-02-28","Before 27, Leap 27"),
				("2027-02-01","2027-02-27",""),
				("2027-03-01","2027-03-31","After 27"),
				("2027-02-01","2027-03-31","Before 27, Leap 27, After 27"),
				("2028-02-28","2028-02-28","Before 28"),
				("2028-02-29","2028-02-29","Leap 28"),
				("2028-03-01","2028-03-31","After 28"),
				("2026-12-01","2027-02-28","Before 27, Leap 27"),//over the new year
				("2026-12-01","2027-02-27",""),
			}) {
				DateTime dateFrom=DateTime.Parse(from,CultureInfo.InvariantCulture);
				DateTime dateTo=DateTime.Parse(to,CultureInfo.InvariantCulture);
				Assert.AreEqual(names,string.Join(", ",RpBirthday.GetBirthdayTable(dateFrom,dateTo).Select().Where(x => x["LName"].ToString()==lName)
					.Select(x => x["FName"]+" "+x["Age"])),from+" to "+to);
				//The labels for birthdays ask with the same condition.
				Assert.AreEqual(names=="" ? 0 : names.Split(',').Length,
					Reports.GetTable("SELECT PatNum FROM patient WHERE "+RpBirthday.GetSqlHasBirthday(dateFrom,dateTo)+" AND LName='"+lName+"'").Rows.Count,"labels, "+from+" to "+to);
			}
		}
		#endregion

		#region The report of the Recall List
		private static string GetRecallQuery(long recallNum) {
			string query="";
			WindowRig.Run(() => {
				using FormRpRecall formRpRecall=new FormRpRecall(new List<long> { recallNum });
				WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpRecall,"listPatientSelect2").SetAll(true);
				WindowRig.Call(formRpRecall,"CreateSQL");
				query=WindowRig.Get<string>(formRpRecall,"SQLstatement");
			});
			return query;
		}

		[TestMethod]
		public void RecallReport_AnIntervalOfOneYearIsTwelveMonths() {
			Patient patient=PatientT.CreatePatient();
			foreach((Interval interval,int months) in new[] { (new Interval(0,0,1,0),1),(new Interval(0,0,6,0),6),(new Interval(0,0,0,1),12),(new Interval(1,0,3,2),27) }) {
				Recall recall=RecallT.CreateRecall(patient.PatNum,0,DATE,interval);
				Assert.AreEqual(months,PIn.Int(Reports.GetTable(GetRecallQuery(recall.RecallNum)).Rows[0]["MonthInterval"].ToString()),interval.ToString());
			}
		}

		[TestMethod]
		public void RecallReport_WithTranslatedNames_AsksForTheSameColumns() {
			Recall recall=RecallT.CreateRecall(PatientT.CreatePatient().PatNum,0,DATE,new Interval(0,0,6,0));
			string query=GetRecallQuery(recall.RecallNum);
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			string queryTranslated="";
			string name="";
			try {
				CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("es-MX");
				LanguageForeigns.Insert(new LanguageForeign { ClassType="FormRpRecall",English="LName",Culture="es-MX",Translation="Apellido del paciente",Comments="" });
				Lans.g("FormRpRecall","LName");//the first time only records the phrase
				LanguageForeigns.RefreshCache();
				WindowRig.Run(() => {
					CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("es-MX");
					using FormRpRecall formRpRecall=new FormRpRecall(new List<long> { recall.RecallNum });
					OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpRecall,"listPatientSelect");
					name=listBox.Items.GetTextShowingAt(0);
					WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpRecall,"listPatientSelect2").SetAll(true);
					WindowRig.Call(formRpRecall,"CreateSQL");
					queryTranslated=WindowRig.Get<string>(formRpRecall,"SQLstatement");
				});
			}
			finally {
				CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("es-MX");
				DataCore.NonQ("DELETE FROM languageforeign WHERE ClassType='FormRpRecall'");
				LanguageForeigns.RefreshCache();
				CultureInfo.CurrentCulture=cultureInfo;
				LanguageForeigns.RefreshCache();
			}
			Assert.AreEqual("Apellido del paciente",name);
			Assert.AreEqual(query,queryTranslated);
			Assert.AreEqual(1,Reports.GetTable(queryTranslated).Rows.Count);
		}
		#endregion

		#region Accounting
		private static Account AddAccount(AccountType accountType,string description,bool isRetainedEarnings=false) {
			Account account=new Account { AcctType=accountType,Description=description,IsRetainedEarnings=isRetainedEarnings,BankNumber="" };
			account.AccountNum=OpenPmsDentalBusiness.Crud.AccountCrud.Insert(account);
			return account;
		}

		///<summary>A transaction of two entries.</summary>
		private static void AddEntries(DateTime date,double amount,Account accountDebit,Account accountCredit) {
			foreach((Account account,bool isDebit) in new[] { (accountDebit,true),(accountCredit,false) }) {
				OpenPmsDentalBusiness.Crud.JournalEntryCrud.Insert(new JournalEntry { TransactionNum=1,AccountNum=account.AccountNum,DateDisplayed=date,
					DebitAmt=isDebit ? amount : 0,CreditAmt=isDebit ? 0 : amount,Memo="",Splits="",CheckNumber="",Payee="",Notes="" });
			}
		}

		///<summary>The entries here are all of the transaction 1, which another class's test may get for its own.</summary>
		[TestCleanup]
		public void TestCleanup() {
			ClearAccounts();
		}

		private static void ClearAccounts() {
			DataCore.NonQ("DELETE FROM journalentry");
			DataCore.NonQ("DELETE FROM account");
		}

		[TestMethod]
		public void BalanceSheet_RetainedEarningsWithoutAnEntry_HoldsTheEarlierYears_AndTheSheetBalances() {
			ClearAccounts();
			Account accountCash=AddAccount(AccountType.Asset,"Cash");
			Account accountFees=AddAccount(AccountType.Income,"Fees");
			AddAccount(AccountType.Equity,"Retained Earnings",isRetainedEarnings:true);
			AddAccount(AccountType.Equity,"Never used");
			AddEntries(new DateTime(2004,5,5),700,accountCash,accountFees);
			AddEntries(new DateTime(2005,5,5),300,accountCash,accountFees);
			DateTime dateAsOf=new DateTime(2005,12,31);
			DataRow row=Accounts.GetAccountTotalByType(dateAsOf,AccountType.Equity).Select().Single();//and none that was never used
			Assert.AreEqual("Retained Earnings",row["Description"].ToString());
			double equity=PIn.Double(row["SumTotal"].ToString());
			Assert.AreEqual(700,equity,0.001);
			Assert.AreEqual(PIn.Double(Accounts.GetAccountTotalByType(dateAsOf,AccountType.Asset).Select().Single()["SumTotal"].ToString()),
				equity+Accounts.NetIncomeThisYear(dateAsOf),0.001);
		}

		[TestMethod]
		public void GeneralLedger_TheOpeningBalanceIsOfTheDayBefore() {
			ClearAccounts();
			Account accountCash=AddAccount(AccountType.Asset,"Cash");
			Account accountFees=AddAccount(AccountType.Income,"Fees");
			AddEntries(new DateTime(2004,5,5),700,accountCash,accountFees);
			AddEntries(new DateTime(2005,3,5),300,accountCash,accountFees);
			DataRow row=Accounts.GetGeneralLedger(new DateTime(2005,6,1),new DateTime(2005,6,30)).Select("Description='Cash' AND DebitAmt>0").Single();
			Assert.AreEqual(1000,PIn.Double(row["DebitAmt"].ToString()),0.001);
			Assert.AreEqual(new DateTime(2005,5,31),PIn.Date(row["DateDisplayed"].ToString()));
		}

		[TestMethod]
		public void GeneralLedger_TwoAccountsOfTheSameName_AreTwoGroups() {
			ClearAccounts();
			Account accountCheckingA=AddAccount(AccountType.Asset,"Checking");
			Account accountCheckingB=AddAccount(AccountType.Asset,"Checking");
			Account accountFees=AddAccount(AccountType.Income,"Fees");
			foreach(int day in new[] { 5,6 }) {
				AddEntries(new DateTime(2005,6,day),10,accountCheckingA,accountFees);
				AddEntries(new DateTime(2005,6,day),20,accountCheckingB,accountFees);
			}
			CollectionAssert.AreEqual(new[] { "Checking 10","Checking 10","Checking (2) 20","Checking (2) 20" },
				Accounts.GetGeneralLedger(new DateTime(2005,6,1),new DateTime(2005,6,30)).Select("DebitAmt>0")
					.Select(x => x["Description"]+" "+PIn.Double(x["DebitAmt"].ToString())).ToArray());
		}
		#endregion
	}
}
