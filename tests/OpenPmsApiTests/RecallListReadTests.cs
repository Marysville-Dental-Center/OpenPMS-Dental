// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, sections 1 to 3): what the three tabs of the Recall List ask the OpenPMS API, and its answers made into the rows that the window draws. No database
// exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.RecallsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class RecallListReadTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			TasksKit.FillDefs(new B.Def { DefNum=11,Category=B.DefCat.RecallUnschedStatus,ItemName="Mailed" },new B.Def { DefNum=21,Category=B.DefCat.BillingTypes,ItemName="Standard" });
			B.RecallTypes.FillCacheFromTable(B.Crud.RecallTypeCrud.ListToTable(new List<B.RecallType> { new B.RecallType { RecallTypeNum=8,Description="PROPHY" } },"RecallType"));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.RecallTypes.FillCacheFromTable(B.Crud.RecallTypeCrud.ListToTable(new List<B.RecallType>(),"RecallType"));
			TasksKit.FillDefs();
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private static string ToText(IEnumerable<(string name,string? value)> parameters) => string.Join("&",parameters.Select(x => x.name+"="+x.value));

		#region What is asked
		///<summary>An open end is said: left out, it would be the days of the practice's preferences.</summary>
		[TestMethod]
		public void Recalls_WithoutFilters_SayTheirOpenEnds() {
			Assert.AreEqual("DateStart=0001-01-01&DateEnd=9999-12-31&Order=DueDate",ToText(RecallListQuestions.OfRecalls(new RecallListFilter())));
		}

		[TestMethod]
		public void Recalls_EveryFilter_IsAsked() {
			Assert.AreEqual("DateStart=2026-02-01&DateEnd=2026-03-31&ProvNum=3&ClinicNum=0&SiteNum=4&RecallTypeNums=8,9&NumReminders=0&IncludeReminded=true&ConflictingTypesOnly=true&GroupByFamily=true&Order=Name",
				ToText(RecallListQuestions.OfRecalls(new RecallListFilter { DateFrom=new DateTime(2026,2,1),DateTo=new DateTime(2026,3,31),ProvNum=3,ClinicNum=0,SiteNum=4,RecallTypeNums=new long[] { 8,9,8 },
					ShowReminders=B.RecallListShowNumberReminders.Zero,DoShowReminded=true,IsConflictingTypesOnly=true,DoGroupFamilies=true,Sort=B.RecallListSort.Alphabetical })));
		}

		[TestMethod]
		public void Recalls_EachCountAndOrder_HasItsWord() {
			Assert.AreEqual(",0,1,2,3,4,5,6",string.Join(",",Enum.GetValues<B.RecallListShowNumberReminders>().Select(x => Ask(new RecallListFilter { ShowReminders=x },"NumReminders"))));
			Assert.AreEqual("DueDate,Name,BillingType",string.Join(",",Enum.GetValues<B.RecallListSort>().Select(x => Ask(new RecallListFilter { Sort=x },"Order"))));
		}

		private static string Ask(RecallListFilter recallListFilter,string name) => RecallListQuestions.OfRecalls(recallListFilter).FirstOrDefault(x => x.name==name).value??"";

		[TestMethod]
		public void Reminders_AskForTheirDaysAndClinics() {
			Assert.AreEqual("",ToText(RecallListQuestions.OfReminders(DateTime.MinValue,DateTime.MaxValue,new long[0])));
			Assert.AreEqual("DateFrom=2026-02-01&DateTo=2026-03-01&ClinicNums=0,3",ToText(RecallListQuestions.OfReminders(new DateTime(2026,2,1),new DateTime(2026,3,1),new long[] { 0,3 })));
		}

		[TestMethod]
		public void Reactivations_EveryFilter_IsAsked() {
			Assert.AreEqual("Order=LastSeen",ToText(RecallListQuestions.OfReactivations(new ReactivationListFilter { Sort=B.ReactivationListSort.LastSeen },-1)));
			Assert.AreEqual("DateLastSeenFrom=2021-03-01&DateLastSeenBefore=2024-03-01&ProvNum=3&ClinicNum=5&SiteNum=4&BillingType=21&NumContacts=6&IncludeInactive=true&IncludeDoNotContact=true&GroupByFamily=true&Order=LastContact",
				ToText(RecallListQuestions.OfReactivations(new ReactivationListFilter { DateStop=new DateTime(2021,3,1),DateSince=new DateTime(2024,3,1),ProvNum=3,ClinicNum=5,SiteNum=4,BillingType=21,
					ShowContacts=B.RecallListShowNumberReminders.SixPlus,IsInactiveIncluded=true,DoShowDoNotContact=true,DoGroupFamilies=true,Sort=B.ReactivationListSort.LastContacted },-1)));
		}

		///<summary>As the list from the database: a number above the practice's limit asks for the limit.</summary>
		[TestMethod]
		public void Reactivations_ACountAboveTheLimit_IsTheLimit() {
			string Count(B.RecallListShowNumberReminders showContacts,int countContactMax) {
				return RecallListQuestions.OfReactivations(new ReactivationListFilter { ShowContacts=showContacts },countContactMax).FirstOrDefault(x => x.name=="NumContacts").value??"";
			}
			Assert.AreEqual("2",Count(B.RecallListShowNumberReminders.Four,2));
			Assert.AreEqual("4",Count(B.RecallListShowNumberReminders.Four,-1));
			Assert.AreEqual("0",Count(B.RecallListShowNumberReminders.Zero,2));
			Assert.AreEqual("",Count(B.RecallListShowNumberReminders.All,2));
		}
		#endregion What is asked

		#region What is answered
		private static JsonObject MakeAnswer(params JsonObject[] arrayRows) {
			return FakeTasksApi.FromNetwork(new JsonObject { ["Items"]=new JsonArray(arrayRows.Select(x => (JsonNode?)x).ToArray()),["Next"]=null,["Count"]=arrayRows.Length,
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },["ServerDateTime"]="2026-03-02T10:00:00-08:00" });
		}

		private static JsonObject MakeReminder(string way,string? mode,long? recallNum=null) {
			JsonObject jsonObject=new JsonObject { ["DateTimeSent"]="2026-03-02T17:30:00Z",["PatNum"]=5,["LName"]="Sample",["FName"]="Ann",["MiddleI"]="B",["Preferred"]="Annie",["AgeYears"]=41,["Way"]=way,
				["CommSource"]=way=="Commlog" ? "User" : "WebSched",["ClinicNum"]=null };
			if(mode!=null) {
				jsonObject["Mode_"]=mode;
			}
			if(recallNum!=null) {
				jsonObject["RecallNum"]=recallNum;
				jsonObject["RecallTypeNum"]=8;
				jsonObject["DateDue"]="2026-04-01";
				jsonObject["RecallStatus"]=11;
			}
			return jsonObject;
		}

		[TestMethod]
		public void Reminders_AreTheRowsOfToday() {
			List<B.Recalls.RecallRecent> listRecallsRecent=RecallListReads.ReadReminders(MakeAnswer(MakeReminder("OnlineByItself",null,recallNum:70),MakeReminder("OnlineByHand",null),
				MakeReminder("Commlog","PhoneAndText"),MakeReminder("Commlog",null)));
			Assert.AreEqual("Online Scheduling, Automatic|Online Scheduling, Manual|Phone and Text|UNKNOWN",string.Join("|",listRecallsRecent.Select(x => x.ReminderType)));
			B.Recalls.RecallRecent recallRecent=listRecallsRecent[0];
			Assert.AreEqual("Sample, Ann",recallRecent.PatientName);
			Assert.AreEqual(new DateTime(2026,3,2,9,30,0),recallRecent.DateSent);//the practice's time
			Assert.AreEqual(new DateTime(2026,4,1),recallRecent.DueDate);
			Assert.AreEqual("5 70 41 PROPHY Mailed WebSched",string.Join(" ",recallRecent.PatNum,recallRecent.RecallNum,recallRecent.Age,recallRecent.RecallType,recallRecent.RecallStatus,recallRecent.CommSource));
			Assert.AreEqual("0  ",string.Join(" ",listRecallsRecent[2].RecallNum,listRecallsRecent[2].RecallType,listRecallsRecent[2].RecallStatus));
			Assert.AreEqual(DateTime.MinValue,listRecallsRecent[2].DueDate);
		}

		private static JsonObject MakeReactivation(long patNum,bool isContacted) {
			return new JsonObject { ["PatNum"]=patNum,["LName"]="Sample",["FName"]="Ann",["MiddleI"]="",["Preferred"]="",["PatStatus"]="Patient",["AgeYears"]=isContacted ? 41 : (int?)null,["PriProv"]=3,["BillingType"]=21,
				["ClinicNum"]=null,["SiteNum"]=null,["PreferRecallMethod"]="Email",["Email"]="ann@example.com",["GuarantorEmail"]="guarantor@example.com",["HmPhone"]="(555)555-0101",["WkPhone"]="",
				["WirelessPhone"]="(555)555-0102",["Guarantor"]=9,["GuarantorLName"]="Sample",["GuarantorFName"]="Bo",["GuarantorPreferred"]="",["DateLastSeen"]="2023-02-01",["NumContacts"]=isContacted ? 2 : 0,
				["DateTimeLastContact"]=isContacted ? "2026-01-05T18:00:00Z" : null,["ReactivationNum"]=isContacted ? 30 : (int?)null,["ReactivationStatus"]=isContacted ? 11 : (int?)null,["DoNotContact"]=isContacted,
				["ReactivationNote"]=isContacted ? "Moved" : null,["ETag"]=isContacted ? "\"r1\"" : null };
		}

		[TestMethod]
		public void Reactivations_AreTheRowsOfToday() {
			DataTable table=RecallListReads.ReadReactivations(MakeAnswer(MakeReactivation(5,isContacted:true),MakeReactivation(6,isContacted:false)),doGroupFamilies:false);
			string[] arrayNames=new[] { "PatNum","Age","BillingType","ClinicNum","ContactMethod","Email","PreferRecallMethod","ContactedCount","ReactivationNum","ReactivationStatus","DoNotContact","ReactivationNote","GuarNum" };
			Assert.AreEqual("5|41|Standard|0|ann@example.com|ann@example.com|"+(int)B.ContactMethod.Email+"|2|30|11|1|Moved|9",string.Join("|",arrayNames.Select(x => table.Rows[0][x])));
			Assert.AreEqual("6|0|Standard|0|ann@example.com|ann@example.com|"+(int)B.ContactMethod.Email+"|0|0|0|0||9",string.Join("|",arrayNames.Select(x => table.Rows[1][x])));
			Assert.AreEqual(new DateTime(2023,2,1),table.Rows[0]["DateLastProc"]);
			Assert.AreEqual(new DateTime(2026,1,5,10,0,0).ToString(),table.Rows[0]["DateLastContacted"]);//LB6: as this computer writes it
			Assert.AreEqual("",table.Rows[1]["DateLastContacted"]);
		}

		[TestMethod]
		public void Reactivations_ByFamily_UseTheGuarantorsEmail() {
			DataRow row=RecallListReads.ReadReactivations(MakeAnswer(MakeReactivation(5,isContacted:true)),doGroupFamilies:true).Rows[0];
			Assert.AreEqual("guarantor@example.com guarantor@example.com",row["Email"]+" "+row["ContactMethod"]);
		}

		///<summary>Never an empty list in place of an answer that cannot be read.</summary>
		[TestMethod]
		public void AnAnswerThatCannotBeUsed_IsRefused() {
			JsonObject jsonObject=MakeAnswer();
			jsonObject.Remove("Items");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => RecallListReads.ReadReminders(jsonObject)).Code);
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => RecallListReads.ReadReactivations(jsonObject,false)).Code);
		}
		#endregion What is answered
	}
}
