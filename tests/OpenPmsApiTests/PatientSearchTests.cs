// READS-S1 (docs/specs/api-reads.md, sections 5.3 and 15.4; docs/port-notes/READS-S1.md): Select Patient's search through searchPatients: what the boxes ask for, the table made of the answer, and the list
// that asks while somebody types. No database: made-up patients behind the stand-in of the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientSearchTests {
		private PatientSearchLists _patientSearchLists=null!;

		[TestInitialize]
		public void TestInitialize() {
			_patientSearchLists=new PatientSearchLists();
		}

		[TestCleanup]
		public void TestCleanup() {
			Prefs.UpdateValueForKey(new Pref { PrefName=PrefName.OmhNy.ToString(),ValueString="0" });
			_patientSearchLists.Dispose();
			ApiRows.FuncGetSessionOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
		}

		#region The question
		private static PtTableSearchParams MakeParams(bool doLimit=true,string lName="",string patNum="",string invoiceNumber="",string phone="",string clinicNums="",long initialPatNum=0,DateTime birthdate=default,
			string address="",int pageNum=1)
		{
			return new PtTableSearchParams(doLimit,lName,"",phone,address,false,"","","",patNum,"",0,false,false,birthdate,0,"","","","",clinicNums,"",invoiceNumber,initialPatNum:initialPatNum,showMerged:true,
				hasNextLastVisit:true,pageNum:pageNum);
		}

		private static string ToText(PatientSearch? patientSearch) {
			return patientSearch==null ? "nobody" : JsonSerializer.Serialize(patientSearch,ApiJson.Options);
		}

		[TestMethod]
		public void EveryBox_IsAskedFor_AsTyped() {
			PtTableSearchParams ptTableSearchParams=new PtTableSearchParams(true,"O'Sample","S%m ","5035550101","4145 S Court St",true,"Exampleton","OR","123-45","42","C\\7",11,true,true,new DateTime(1980,3,4),6,
				"SUB_1","sam@example.com","Canada","","2,5","","77",initialPatNum:9,showMerged:false,hasSpecialty:true,hasNextLastVisit:true);
			ptTableSearchParams.SetClaimNumber(" CLM1 ");
			ptTableSearchParams.SortColumn=PatientSelectSortColumn.FirstName;
			ptTableSearchParams.SortDescending=true;
			PatientSearch patientSearch=PatientSearches.MakeRequest(ptTableSearchParams)!;
			Assert.AreEqual("O'Sample",patientSearch.LName,"Not as it is written for SQL.");
			Assert.IsNull(patientSearch.LNameAnywhere);
			Assert.AreEqual("S%m ",patientSearch.FName);
			Assert.AreEqual("(503)555-0101",patientSearch.Phone);
			Assert.AreEqual("4145 S Court St",patientSearch.Address);
			Assert.AreEqual("Exampleton OR Canada",patientSearch.City+" "+patientSearch.State+" "+patientSearch.Country);
			Assert.AreEqual("123-45",patientSearch.SSN);
			Assert.AreEqual(42L,patientSearch.PatNum);
			Assert.AreEqual("C\\7",patientSearch.ChartNumber);
			Assert.AreEqual(11L,patientSearch.BillingType);
			Assert.AreEqual(6L,patientSearch.SiteNum);
			Assert.AreEqual(new DateOnly(1980,3,4),patientSearch.Birthdate);
			Assert.AreEqual("SUB_1",patientSearch.SubscriberID);
			Assert.AreEqual("sam@example.com",patientSearch.Email);
			Assert.AreEqual(77L,patientSearch.InvoiceNumber);
			Assert.AreEqual("CLM1",patientSearch.ClaimNumber);
			CollectionAssert.AreEqual(new long[] { 2,5 },patientSearch.ClinicNums);
			Assert.IsNull(patientSearch.AllClinics);
			Assert.IsTrue(patientSearch.GuarantorsOnly==true && patientSearch.IncludeArchived==true && patientSearch.IncludeInactive==false && patientSearch.IncludeMerged==false);
			Assert.AreEqual(9L,patientSearch.InitialPatNum);
			Assert.AreEqual("FName",patientSearch.Sort);
			Assert.IsTrue(patientSearch.SortDescending);
			CollectionAssert.AreEqual(new[] { "Visits","Specialty" },patientSearch.Parts);
		}

		///<summary>Without a clinic the API may leave out patients whom the user is limited from: two of one name would look like one. So it is asked for all, as the database is.</summary>
		[TestMethod]
		public void WithoutClinics_AllAreAskedFor() {
			PatientSearch patientSearch=PatientSearches.MakeRequest(MakeParams(lName:"Sample"))!;
			Assert.IsTrue(patientSearch.AllClinics);
			Assert.IsNull(patientSearch.ClinicNums);
			Assert.IsNull(patientSearch.Birthdate,"No date typed.");
			Assert.IsNull(PatientSearches.MakeRequest(MakeParams(birthdate:new DateTime(1870,1,1)))!.Birthdate);
		}

		[TestMethod]
		public void GetAll_FindsTheNameAnywhere_WithoutVisits_AndWithoutAFirstPatient() {
			PatientSearch patientSearch=PatientSearches.MakeRequest(MakeParams(doLimit:false,lName:"ample",initialPatNum:9))!;
			Assert.IsTrue(patientSearch.LNameAnywhere);
			Assert.IsNull(patientSearch.InitialPatNum);
			Assert.IsNull(patientSearch.Parts);
		}

		[TestMethod]
		public void EachSortedColumn_HasItsName() {
			string ToSort(PatientSelectSortColumn patientSelectSortColumn) {
				PtTableSearchParams ptTableSearchParams=MakeParams();
				ptTableSearchParams.SortColumn=patientSelectSortColumn;
				return PatientSearches.MakeRequest(ptTableSearchParams)!.Sort??"";
			}
			//The names of the specification.
			Assert.AreEqual(",PatNum,LName,FName,Age,PatStatus,HmPhone,WkPhone,WirelessPhone",string.Join(",",Enum.GetValues<PatientSelectSortColumn>().Select(ToSort)));
		}

		///<summary>As the database answers: nobody has such a number or so long a name.</summary>
		[TestMethod]
		public void WhatCannotBe_IsNobody_WithoutACall() {
			Assert.AreEqual("nobody",ToText(PatientSearches.MakeRequest(MakeParams(patNum:"12a"))));
			Assert.AreEqual("nobody",ToText(PatientSearches.MakeRequest(MakeParams(patNum:"0"))));
			Assert.AreEqual("nobody",ToText(PatientSearches.MakeRequest(MakeParams(invoiceNumber:"-3"))));
			Assert.AreEqual("nobody",ToText(PatientSearches.MakeRequest(MakeParams(lName:new string('a',101)))));
			Assert.AreNotEqual("nobody",ToText(PatientSearches.MakeRequest(MakeParams(lName:new string('a',100)))));
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			ApiRows.FuncGetSessionOverride=() => throw new InvalidOperationException("Nothing is to be asked.");
			Assert.AreEqual(0,Patients.GetPtDataTable(MakeParams(patNum:"12a")).Rows.Count);
		}
		#endregion The question

		#region The table
		[TestMethod]
		public void ARow_HasTheNamesOfTheLists_AndTheWordsOfTheWindow() {
			PatientSearchRow patientSearchRow=PatientSearchPractice.MakeRow(5,"Sample");
			patientSearchRow.BillingType=11;
			patientSearchRow.PriProv=3;
			patientSearchRow.SecProv=4;
			patientSearchRow.ClinicNum=2;
			patientSearchRow.SiteNum=6;
			patientSearchRow.Specialty=12;
			patientSearchRow.NextVisit=new DateOnly(2027,1,5);
			patientSearchRow.IsExactMatch=true;
			patientSearchRow.StatementNum=77;
			DataTable table=PatientSearches.MakeTable(new[] { patientSearchRow },hasMore:true);
			DataRow dataRow=table.Rows[0];
			Assert.AreEqual("5",dataRow[0],"The window takes the number from the first column.");
			Assert.AreEqual("Standard DocS HygE East School Ortho",string.Join(" ",new[] { "BillingType","PriProv","SecProv","clinic","site","Specialty" }.Select(x => dataRow[x])));
			Assert.AreEqual(new DateTime(2027,1,5).ToShortDateString(),dataRow["nextVisit"]);
			Assert.AreEqual("",dataRow["lastVisit"]);
			Assert.AreEqual("46",dataRow["age"]);
			Assert.AreEqual("1 77 1 2",dataRow["isExactMatch"]+" "+dataRow["StatementNum"]+" "+dataRow["MayOpen"]+" "+dataRow["ClinicNum"]);
			Assert.IsTrue(PatientSearches.HasMore(table));
			Assert.IsFalse(PatientSearches.HasMore(PatientSearches.MakeTable(Enumerable.Range(1,40).Select(x => PatientSearchPractice.MakeRow(x,"Sample")),hasMore:false)),"A full page may be the last one.");
		}

		///<summary>The masks come from the API; the window writes them as it writes its own.</summary>
		[TestMethod]
		public void WhatCameMasked_LooksAsTheWindowMasksIt() {
			System.Globalization.CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("en-US",false);
			try {
				Assert.AreEqual(Patients.SSNFormatHelper("123456789",true),PatientSearches.FormatSsn("xxxxx6789",isMasked:false));
				Assert.AreEqual("xxx-xx-6789",PatientSearches.FormatSsn("xxxxx6789",isMasked:true));
				Assert.AreEqual("xxx-xx-6789",PatientSearches.FormatSsn("xxx-xx-6789",isMasked:true),"As the OpenPMS API gives it.");
				Assert.AreEqual("123-45-6789",PatientSearches.FormatSsn("123456789",isMasked:false));
				Assert.AreEqual("",PatientSearches.FormatSsn("",isMasked:true));
				Assert.AreEqual("xx/xx/xxxx",PatientSearches.FormatBirthdate("","46",isMasked:false),"There is a birth date, and it is masked.");
				Assert.AreEqual("",PatientSearches.FormatBirthdate("","",isMasked:true));
				Assert.AreEqual("3/4/1980",PatientSearches.FormatBirthdate("3/4/1980","46",isMasked:false));
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfo;
			}
		}

		///<summary>New York's mental health offices: black after the admission examination or the discharge, the recall's color when one is due, orange else.</summary>
		[TestMethod]
		public void TheRecallThatColorsARow() {
			Prefs.UpdateValueForKey(new Pref { PrefName=PrefName.OmhNy.ToString(),ValueString="1" });
			string Get(bool isExamDone,DateOnly? dischargeDate,DateOnly? admitDate,long? recallTypeNum) {
				PatientSearchRow patientSearchRow=PatientSearchPractice.MakeRow(5,"Sample");
				patientSearchRow.AdmissionExamDone=isExamDone;
				patientSearchRow.DischargeDate=dischargeDate;
				patientSearchRow.AdmitDate=admitDate;
				patientSearchRow.RecallTypeNumDue=recallTypeNum;
				return PatientSearches.MakeTable(new[] { patientSearchRow },false).Rows[0]["RecallPastDue"].ToString()!;
			}
			DateOnly admit=new DateOnly(2026,5,1);
			Assert.AreEqual("ORANGE",Get(false,null,admit,8));
			Assert.AreEqual("BLACK",Get(false,admit.AddDays(3),admit,8));
			Assert.AreEqual("BLACK",Get(true,null,admit,null));
			Assert.AreEqual("PROPHY",Get(true,null,admit,8));
			CollectionAssert.AreEqual(new[] { "Visits","Admission" },PatientSearches.MakeRequest(MakeParams(doLimit:false))!.Parts,"The colors need them in every search.");
		}
		#endregion The table

		#region Behind Patients.GetPtDataTable
		private static ReadRig StartRig(out PatientSearchPractice patientSearchPractice,int countPatients) {
			ReadRig readRig=new ReadRig();
			patientSearchPractice=new PatientSearchPractice(readRig.Server,countPatients);
			ApiRows.FuncGetSessionOverride=() => readRig.Session;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			return readRig;
		}

		[TestMethod]
		public void GetPtDataTable_ReadsAllPages_EachPatientOnce() {
			using ReadRig readRig=StartRig(out PatientSearchPractice patientSearchPractice,2300);
			patientSearchPractice.ActionBefore=x => {
				if(x.Offset==1000) {//somebody is put at the beginning meanwhile, so that all others stand one row later
					patientSearchPractice.ListRows.Add(PatientSearchPractice.MakeRow(9000,"Aample"));
				}
			};
			DataTable table=Patients.GetPtDataTable(MakeParams(doLimit:false));
			Assert.AreEqual(2300,table.Rows.Count);
			Assert.AreEqual(2300,table.Select().Select(x => x["PatNum"]).Distinct().Count());
			CollectionAssert.AreEqual(new int?[] { 0,1000,2000 },PatientSearchPractice.GetAsked(readRig.Server).Select(x => x.Offset).ToList());
		}

		///<summary>An ERA opens the patient only when there is one of the name.</summary>
		[TestMethod]
		public void GetPtDataTable_OnlyWhetherItIsOne_AsksForTwo() {
			using ReadRig readRig=StartRig(out _,2300);
			PtTableSearchParams ptTableSearchParams=MakeParams(doLimit:false);
			ptTableSearchParams.RowsMax=2;
			Assert.AreEqual(2,Patients.GetPtDataTable(ptTableSearchParams).Rows.Count);
			PatientSearch patientSearch=PatientSearchPractice.GetAsked(readRig.Server).Single();
			Assert.AreEqual(2,patientSearch.Limit);
			Assert.IsTrue(patientSearch.AllClinics);
		}

		[TestMethod]
		public void GetPtDataTable_APage_SaysWhetherThereAreMore() {
			using ReadRig readRig=StartRig(out _,80);
			DataTable table=Patients.GetPtDataTable(MakeParams());
			Assert.AreEqual(40,table.Rows.Count);
			Assert.IsTrue(PatientSearches.HasMore(table));
			table=Patients.GetPtDataTable(MakeParams(pageNum:2));
			Assert.AreEqual(40,table.Rows.Count);
			Assert.IsFalse(PatientSearches.HasMore(table),"The second page is full and the last.");
			Assert.AreEqual("41",table.Rows[0]["PatNum"]);
		}
		#endregion Behind Patients.GetPtDataTable

		#region The list of the window
		private sealed class Rig:IDisposable {
			public readonly QueuedThread Thread=new QueuedThread();
			public readonly ReadRig ReadRig;
			public readonly PatientSearchPractice Practice;
			public readonly PatientSearchScreen Screen;
			public readonly List<PatientSearchFound> ListShown=new List<PatientSearchFound>();
			public readonly List<ScreenLoadState> ListStates=new List<ScreenLoadState>();
			public Exception? ExceptionFailed;

			public Rig(int countPatients) {
				ReadRig=StartRig(out Practice,countPatients);
				Screen=new PatientSearchScreen(Thread,ListShown.Add,(x,ex) => {
					ListStates.Add(x);
					ExceptionFailed=ex;
				});
			}

			public List<PatientSearch> Asked => PatientSearchPractice.GetAsked(ReadRig.Server);

			public void Dispose() {
				Practice.HoldReads?.Set();
				Screen.Dispose();
				ReadRig.Dispose();
			}
		}

		[TestMethod]
		public void WhileSomebodyTypes_OnlyTheLastLetterIsShown_AndTheOnesBetweenAreNotAsked() {
			using Rig rig=new Rig(50);
			rig.Practice.ListRows.Add(PatientSearchPractice.MakeRow(900,"Sbx"));
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			rig.Practice.HoldReads=manualResetEventSlim;
			Assert.IsTrue(rig.Screen.Ask(MakeParams(lName:"S"),isAnew:false));
			ApiEventsFollowedTests.WaitUntil(() => rig.Practice.IsReading,"the first letter");
			foreach(string lName in new[] { "Sb","Sbx" }) {
				Assert.IsTrue(rig.Screen.Ask(MakeParams(lName:lName),isAnew:false));
			}
			Assert.AreEqual(ScreenLoadState.Loading,rig.Screen.State);
			rig.Practice.HoldReads=null;
			manualResetEventSlim.Set();
			rig.Thread.RunUntil(() => rig.Screen.State==ScreenLoadState.Shown,"the list");
			rig.Thread.Settle();
			Assert.AreEqual("900",rig.ListShown.Single().Table.Rows[0]["PatNum"]);
			Assert.IsFalse(rig.Asked.Any(x => x.LName=="Sb"),"Given up before it was sent.");
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },rig.ListStates);
		}

		[TestMethod]
		public void TheSameQuestion_IsAskedOnce_AndAgainForSearch() {
			using Rig rig=new Rig(3);
			Assert.IsTrue(rig.Screen.Ask(MakeParams(lName:"S"),isAnew:true));
			Assert.IsFalse(rig.Screen.Ask(MakeParams(lName:"S"),isAnew:true),"It is on its way.");
			rig.Thread.RunUntil(() => rig.Screen.State==ScreenLoadState.Shown,"the list");
			Assert.IsFalse(rig.Screen.Ask(MakeParams(lName:"S"),isAnew:false),"The pause after the last letter has passed, and its list is there.");
			Assert.AreEqual(1,rig.Asked.Count);
			Assert.IsTrue(rig.Screen.Ask(MakeParams(lName:"S"),isAnew:true),"Search reads anew.");
			rig.Thread.RunUntil(() => rig.Screen.State==ScreenLoadState.Shown,"the list");
			Assert.AreEqual(2,rig.Asked.Count);
		}

		[TestMethod]
		public void GetAll_ShowsTheFirstAtOnce_AndThenAll() {
			using Rig rig=new Rig(3100);
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			rig.Practice.ActionBefore=x => {
				if(x.Offset>0) {
					manualResetEventSlim.Wait(TimeSpan.FromSeconds(20));
				}
			};
			rig.Screen.Ask(MakeParams(doLimit:false),isAnew:true);
			rig.Thread.RunUntil(() => rig.Screen.State==ScreenLoadState.Shown,"the first");
			PatientSearchFound patientSearchFound=rig.ListShown.Single();
			Assert.IsTrue(patientSearchFound.IsRestComing && !patientSearchFound.IsRest);
			Assert.AreEqual(1000,patientSearchFound.Table.Rows.Count);
			Assert.AreEqual(ScreenLoadState.Shown,rig.Screen.State,"Somebody can be chosen while the others are on their way.");
			manualResetEventSlim.Set();
			rig.Thread.RunUntil(() => rig.ListShown.Count==2,"all");
			patientSearchFound=rig.ListShown[1];
			Assert.IsTrue(patientSearchFound.IsRest && !patientSearchFound.IsRestComing && patientSearchFound.ExceptionRest==null);
			CollectionAssert.AreEqual(Enumerable.Range(1,3100).Select(x => x.ToString()).ToList(),patientSearchFound.Table.Select().Select(x => x["PatNum"].ToString()).ToList());
			Assert.AreEqual(4,rig.Asked.Count);
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },rig.ListStates);
		}

		///<summary>The next search gives up the rest; and when the rest does not come, the first stay, with the reason.</summary>
		[TestMethod]
		public void GetAll_TheRest_IsGivenUp_OrSaysWhyItIsNotThere() {
			using Rig rig=new Rig(5000);
			rig.Practice.ActionBefore=x => {
				if(x.Offset==1000) {
					Thread.Sleep(300);
				}
			};
			rig.Screen.Ask(MakeParams(doLimit:false),isAnew:true);
			rig.Thread.RunUntil(() => rig.ListShown.Count==1,"the first");
			rig.Screen.Ask(MakeParams(lName:"Sample0"),isAnew:false);
			rig.Thread.RunUntil(() => rig.ListShown.Count==2,"the search");
			rig.Thread.Settle();
			Assert.AreEqual(2,rig.ListShown.Count);
			Assert.AreEqual(40,rig.ListShown[1].Table.Rows.Count);
			Assert.IsTrue(rig.Asked.Max(x => x.Offset)<=1000,"No page of the search before was asked for afterwards.");
			rig.Practice.ActionBefore=x => rig.Practice.IsDown=true;//the next one is not answered
			rig.Screen.Ask(MakeParams(doLimit:false),isAnew:true);
			rig.Thread.RunUntil(() => rig.ListShown.Count==4,"the reason");
			Assert.AreEqual(1000,rig.ListShown[3].Table.Rows.Count);
			Assert.IsInstanceOfType<ApiException>(rig.ListShown[3].ExceptionRest);
			Assert.AreEqual(ScreenLoadState.Shown,rig.Screen.State);
			rig.Practice.IsDown=false;
			rig.Practice.ActionBefore=null;
			Assert.IsTrue(rig.Screen.Ask(MakeParams(doLimit:false),isAnew:false),"It is not there, so it is asked for.");
		}

		[TestMethod]
		public void WithoutAnAnswer_TheReasonIsTold_AndSearchTriesAgain() {
			using Rig rig=new Rig(3);
			rig.Practice.IsDown=true;
			rig.Screen.Ask(MakeParams(lName:"S"),isAnew:false);
			rig.Thread.RunUntil(() => rig.Screen.State==ScreenLoadState.Failed,"the reason");
			Assert.IsInstanceOfType<ApiException>(rig.ExceptionFailed);
			Assert.AreEqual(0,rig.ListShown.Count);
			rig.Practice.IsDown=false;
			Assert.IsTrue(rig.Screen.Ask(MakeParams(lName:"S"),isAnew:false));
			rig.Thread.RunUntil(() => rig.Screen.State==ScreenLoadState.Shown,"the list");
			Assert.AreEqual(3,rig.ListShown.Single().Table.Rows.Count);
		}
		#endregion The list of the window
	}
}
