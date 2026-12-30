// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, part 7): what the A/R Manager, the Patient Status Setter, the receivers of postcards and the export of patients ask the OpenPMS API, and its answers made
// into what the windows work with. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientListReadTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider> { new B.Provider { ProvNum=3,Abbr="DOC1" } },"Provider"));
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic> { new B.Clinic { ClinicNum=4,Abbr="North",Description="North Clinic" } }));
			B.Sites.FillCacheFromTable(B.Crud.SiteCrud.ListToTable(new List<B.Site> { new B.Site { SiteNum=6,Description="School" } },"Site"));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider>(),"Provider"));
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic>()));
			B.Sites.FillCacheFromTable(B.Crud.SiteCrud.ListToTable(new List<B.Site>(),"Site"));
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private static string ToText(IEnumerable<(string name,string? value)> parameters) => string.Join("&",parameters.Select(x => x.name+"="+x.value));

		private static JsonObject MakeAnswer(params JsonObject[] arrayRows) {
			return FakeTasksApi.FromNetwork(new JsonObject { ["Items"]=new JsonArray(arrayRows.Select(x => (JsonNode?)x).ToArray()),["Next"]=null,["Count"]=arrayRows.Length,["ServerDateTime"]="2026-03-02T10:00:00-08:00" });
		}

		#region A/R Manager
		private static JsonObject MakeAccount(string? lastTransType=null,string? lastTransDateTime=null,string? lastStatusType=null,string? lastStatusDateTime=null,string? dateTimeSuspended=null,string? serviceType=null) {
			return new JsonObject { ["PatNum"]=9,["LName"]="Sample",["FName"]="Bo",["MiddleI"]="",["Preferred"]="",["ClinicNum"]=null,["PriProv"]=3,["BillingType"]=21,["Bal_0_30"]=10m,["Bal_31_60"]=20m,["Bal_61_90"]=30m,
				["BalOver90"]=40m,["BalTotal"]=100m,["InsEst"]=25.5m,["PayPlanDue"]=5m,["DateLastPay"]="2026-01-02",["DateLastProc"]=null,["DateBalBegan"]="2025-06-01",["HasInsPending"]=true,["HasUnreceivedClaim"]=true,["HasUnsentProcs"]=false,
				["HasAddress"]=false,["IsAdult"]=true,["LastTransType"]=lastTransType,["LastTransDateTime"]=lastTransDateTime,["LastStatusType"]=lastStatusType,["LastStatusDateTime"]=lastStatusDateTime,
				["DateTimeSuspended"]=dateTimeSuspended,["ServiceType"]=serviceType };
		}

		[TestMethod]
		public void Accounts_AreAsTheWindowWorksWithThem() {
			Assert.AreEqual("",ToText(ReceivableReads.OfAccounts(new long[0])));
			Assert.AreEqual("ClinicNums=0,4",ToText(ReceivableReads.OfAccounts(new long[] { 0,4 })));
			B.PatAging patAging=ReceivableReads.ReadAccounts(MakeAnswer(MakeAccount())).Single();
			Assert.AreEqual("9 9 Sample, Bo 0 3 21",string.Join(" ",patAging.PatNum,patAging.Guarantor,patAging.PatName,patAging.ClinicNum,patAging.PriProv,patAging.BillingType));
			Assert.AreEqual("10 20 30 40 100 25.5 74.5 5",FormattableString.Invariant($"{patAging.Bal_0_30} {patAging.Bal_31_60} {patAging.Bal_61_90} {patAging.BalOver90} {patAging.BalTotal} {patAging.InsEst} {patAging.AmountDue} {patAging.PayPlanDue}"));
			Assert.AreEqual(new DateTime(2025,6,1),patAging.DateBalBegan);
			Assert.AreEqual(DateTime.MinValue,patAging.DateLastProc);
			Assert.AreEqual("True False True False",string.Join(" ",patAging.HasInsPending,patAging.HasUnsentProcs,patAging.IsAdult(),patAging.HasAddress()));
			Assert.AreEqual(0,patAging.ListTsiLogs.Count);
		}

		///<summary>The question before Send counts capitation claims, which the filter for pending insurance leaves out.</summary>
		[TestMethod]
		[DataRow(false,true,"9")]
		[DataRow(true,false,"")]
		public void OutstandingClaims_AreThoseNotReceived_NotThePendingOnesOfTheFilter(bool hasInsPending,bool hasUnreceivedClaim,string guarNums) {
			JsonObject account=MakeAccount();
			account["HasInsPending"]=hasInsPending;
			account["HasUnreceivedClaim"]=hasUnreceivedClaim;
			List<B.PatAging> listPatAging=ReceivableReads.ReadAccounts(MakeAnswer(account));
			Assert.AreEqual(hasInsPending,listPatAging.Single().HasInsPending);
			Assert.AreEqual(guarNums,string.Join(",",OpenPmsDental.FormArManager.GetGuarantorsSaidOutstanding(listPatAging)));
		}

		///<summary>An account from the database says it by its birth date and address.</summary>
		[TestMethod]
		public void AnAccountFromTheDatabase_SaysItItself() {
			B.PatAging patAging=new B.PatAging { Birthdate=DateTime.Today.AddYears(-18),Address="1 Sample St",City="Sampleton",State="WA",Zip="98000" };
			Assert.IsTrue(patAging.IsAdult() && patAging.HasAddress());
			patAging.Birthdate=DateTime.Today.AddYears(-18).AddDays(1);
			patAging.Zip=" ";
			Assert.IsFalse(patAging.IsAdult() || patAging.HasAddress());
			patAging.Birthdate=DateTime.MinValue;
			Assert.IsFalse(patAging.IsAdult());
		}

		///<summary>What the window looks for in the messages: the first, the last status, the suspension and the service of the last placement.</summary>
		[TestMethod]
		public void Accounts_HaveTheMessagesThatTheWindowLooksFor() {
			string Say(JsonObject account) {
				return string.Join(" ",ReceivableReads.ReadAccounts(MakeAnswer(account)).Single().ListTsiLogs.Select(x => x.TransType+(x.TransType==B.TsiTransType.PL ? ":"+x.ServiceType : "")));
			}
			Assert.AreEqual("PL:ProfitRecovery",Say(MakeAccount("PL","2026-01-05T18:00:00Z","PL","2026-01-05T18:00:00Z",null,"ProfitRecovery")));
			Assert.AreEqual("SS PL:Accelerator",Say(MakeAccount("SS","2026-02-05T18:00:00Z","SS","2026-02-05T18:00:00Z","2026-02-05T18:00:00Z","Accelerator")));
			Assert.AreEqual("PP RI SS PL:Accelerator",Say(MakeAccount("PP","2026-03-01T18:00:00Z","RI","2026-02-20T18:00:00Z","2026-02-05T18:00:00Z","Accelerator")));
		}
		#endregion A/R Manager

		#region Patient Status Setter
		[TestMethod]
		public void PatientsForStatus_AreAskedForAndRead() {
			Assert.AreEqual("PatStatus=Patient&Since=2024-03-02&Without=TreatmentPlanned,Completed,Appointments&ClinicNums=4",
				ToText(ReceivableReads.OfPatientsForStatus(B.PatientStatus.Patient,new DateTime(2024,3,2),true,true,true,new long[] { 4 })));
			Assert.AreEqual("PatStatus=Inactive&Since=2024-03-02&Without=Completed",ToText(ReceivableReads.OfPatientsForStatus(B.PatientStatus.Inactive,new DateTime(2024,3,2),false,true,false,new long[0])));
			JsonObject MakePatient(long patNum,string? birthdate) => new JsonObject { ["PatNum"]=patNum,["LName"]="Sample",["FName"]="Ann",["MiddleI"]="B",["PatStatus"]="Inactive",["Birthdate"]=birthdate,["ClinicNum"]=4 };
			List<B.Patient> listPatients=ReceivableReads.ReadPatientsForStatus(MakeAnswer(MakePatient(5,"1985-02-03"),MakePatient(6,null)));
			Assert.AreEqual("5 Sample Ann B Inactive 4",string.Join(" ",listPatients[0].PatNum,listPatients[0].LName,listPatients[0].FName,listPatients[0].MiddleI,listPatients[0].PatStatus,listPatients[0].ClinicNum));
			Assert.AreEqual(new DateTime(1985,2,3),listPatients[0].Birthdate);
			Assert.AreEqual(DateTime.MinValue,listPatients[1].Birthdate);
		}
		#endregion Patient Status Setter

		#region Receivers of postcards, export
		[TestMethod]
		public void Receivers_AreAskedForByEveryFilter() {
			Assert.AreEqual("",ToText(MailingListReads.OfReceivers(new MailingListFilter())));
			Assert.AreEqual("PatStatuses=Patient,Inactive&BillingTypes=21,22&PreferContactMethod=Mail&AgeFrom=18&AgeTo=64&SeenSince=2024-01-01&NotSeenSince=2025-01-01&WithoutNextAppointment=true&ClinicNums=0,4",
				ToText(MailingListReads.OfReceivers(new MailingListFilter { PatStatuses=new[] { B.PatientStatus.Patient,B.PatientStatus.Inactive },BillingTypes=new long[] { 21,22 },PreferContactMethod=B.ContactMethod.Mail,
					AgeFrom=18,AgeTo=64,DateSeenSince=new DateTime(2024,1,1),DateNotSeenSince=new DateTime(2025,1,1),IsWithoutNextAppointment=true,ClinicNums=new long[] { 0,4 } })));
		}

		[TestMethod]
		public void Receivers_AreTheRowsOfToday() {
			JsonObject MakePatient(long patNum,string? birthdate,string? dateLastVisit,string? dateNext) => new JsonObject { ["PatNum"]=patNum,["LName"]="Sample",["FName"]="Ann",["Preferred"]="",["Birthdate"]=birthdate,
				["AgeYears"]=41,["Email"]="ann@example.com",["Address"]="1 Sample St",["Address2"]="",["City"]="Sampleton",["State"]="WA",["Zip"]="98000",["Country"]="",["PatStatus"]="Inactive",["PreferContactMethod"]="Mail",
				["Guarantor"]=5,["GuarantorLName"]="Sample",["GuarantorFName"]="Ann",["GuarantorPreferred"]="",["ClinicNum"]=null,["DateLastVisit"]=dateLastVisit,["DateNextAppointment"]=dateNext,["NextAptNum"]=dateNext==null ? (int?)null : 80,
				["Guarantor"]=patNum==5 ? 9 : (int?)null,["GuarantorLName"]=patNum==5 ? "Sample" : "",["GuarantorFName"]=patNum==5 ? "Bo" : "",["GuarantorPreferred"]="" };
			DataTable table=MailingListReads.ReadReceivers(MakeAnswer(MakePatient(5,"1985-02-03","2025-01-02","2026-05-06"),MakePatient(6,null,null,null)));
			Assert.AreEqual("5|"+(int)B.PatientStatus.Inactive+"|"+(int)B.ContactMethod.Mail+"|0|80",string.Join("|",new[] { "PatNum","PatStatus","PreferContactMethod","ClinicNum","NextAptNum" }.Select(x => table.Rows[0][x])));
			Assert.AreEqual(new DateTime(2025,1,2),table.Rows[0]["DateTimeLastApt"]);
			Assert.AreEqual(new DateTime(2026,5,6),table.Rows[0]["DateTimeNextApt"]);
			Assert.IsTrue(new[] { "Birthdate","DateTimeLastApt","DateTimeNextApt" }.All(x => table.Rows[1][x]==DBNull.Value));
			Assert.AreEqual("",table.Rows[1]["NextAptNum"]);
			//One card for each household: to the guarantor, or without their record to the patient.
			List<B.PatientInfo> listPatientInfos=B.PatientInfo.GetListPatientInfos(table);
			listPatientInfos.ForEach(x => x.Zip+=x.PatNum);//two households
			Dictionary<long,B.Patient> dictGuarantors=B.AdvertisingPostcards.GetGuarantorsByPatNum(listPatientInfos);
			Assert.AreEqual("Bo 9",dictGuarantors.Single(x => x.Key==5).Value.FName+" "+dictGuarantors[5].PatNum);
			Assert.IsFalse(dictGuarantors.ContainsKey(6));
		}

		///<summary>Names go in the body: an address is kept in logs.</summary>
		[TestMethod]
		public void Export_AsksInTheBody_AndNamesFromMemory() {
			PatientsForExportQuery patientsForExportQuery=MailingListReads.OfExport(0,"An","",3,0,6);
			Assert.AreEqual(" An  3  6 ",string.Join(" ",patientsForExportQuery.PatNum,patientsForExportQuery.FName,patientsForExportQuery.LName,patientsForExportQuery.PriProv,patientsForExportQuery.ClinicNum,
				patientsForExportQuery.SiteNum,patientsForExportQuery.Offset));
			Assert.AreEqual("POST",ApiOperations.ListPatientsForExport.Method);
			JsonObject jsonObject=FakeTasksApi.FromNetwork(new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["PatNum"]=5,["LName"]="Sample",["FName"]="Ann",["PriProv"]=3,["ClinicNum"]=4,["SiteNum"]=6 },
				new JsonObject { ["PatNum"]=6,["LName"]="Sample",["FName"]="Bo",["PriProv"]=3,["ClinicNum"]=null,["SiteNum"]=null }),["HasMore"]=true,["ServerDateTime"]="2026-03-02T10:00:00-08:00" });
			DataTable table=MailingListReads.ReadExport(jsonObject,out bool hasMore);
			Assert.IsTrue(hasMore);
			Assert.AreEqual("5|Ann|Sample|DOC1|North Clinic|School",string.Join("|",table.Rows[0].ItemArray));
			Assert.AreEqual("6|Bo|Sample|DOC1||",string.Join("|",table.Rows[1].ItemArray));
		}
		#endregion Receivers of postcards, export

		///<summary>Never an empty list in place of an answer that cannot be read.</summary>
		[TestMethod]
		public void AnAnswerThatCannotBeUsed_IsRefused() {
			JsonObject jsonObject=new JsonObject { ["Count"]=0 };
			foreach(Action action in new Action[] { () => ReceivableReads.ReadAccounts(jsonObject),() => ReceivableReads.ReadPatientsForStatus(jsonObject),() => MailingListReads.ReadReceivers(jsonObject),
				() => MailingListReads.ReadExport(jsonObject,out bool hasMore) })
			{
				Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(action).Code);
			}
		}
	}
}
