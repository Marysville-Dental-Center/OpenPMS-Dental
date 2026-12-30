// READS-APPT-LISTS (docs/port-notes/READS-APPT-LISTS.md): an e-mail template filled in from one answer about the patient (getPatient, Parts=MessageFacts). No database exists in this suite, so a field that
// still asked one would fail. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MessageFactsTests {
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private TasksKit _kit=null!;
		private readonly B.Patient _patient=new B.Patient { PatNum=7,Guarantor=6 };

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=_api.Answer;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new System.Collections.Generic.List<B.Provider> { new B.Provider { ProvNum=3,Abbr="DOC",FName="Ida",LName="Sample" } }));//in memory since the sign-in
		}

		[TestCleanup]
		public void TestCleanup() {
			B.Providers.ClearCache();
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private static JsonObject MakeReferral(long referralNum,string fName,bool isDoctor) {
			return new JsonObject { ["ReferralNum"]=referralNum,["IsDoctor"]=isDoctor,["FName"]=fName,["LName"]="Sample",["Telephone"]="5035550111",["Address"]="",["Address2"]="",["City"]="",["ST"]="OR",["Zip"]="" };
		}

		private static JsonObject MakeFacts() {
			return new JsonObject {
				["NextAppointment"]=new JsonObject { ["AptNum"]=5,["AptDateTime"]="2031-05-06T10:30:00-07:00",["DateTimeAskedToArrive"]="2031-05-06T10:15:00-07:00",["ProvNum"]=3,["Procedures"]=new JsonArray(
					new JsonObject { ["ProcNum"]=1,["ProcDate"]="2031-05-06",["ProcCode"]="D0120",["Descript"]="Exam" },new JsonObject { ["ProcNum"]=2,["ProcDate"]="2031-05-06",["ProcCode"]="D1110",["Descript"]="Cleaning" }) },
				["RecallDateDue"]="2031-06-07",["MonthlyCardsOnFile"]="XXXXXXXXXXXX1111 exp:09/28",
				["Guarantor"]=new JsonObject { ["PatNum"]=6,["Title"]="Dr.",["FName"]="Gil",["LName"]="Example",["MiddleI"]="Q",["HmPhone"]="5035550101",["WkPhone"]="",["Address"]="1 Sample St",["Address2"]="",
					["City"]="Example City",["State"]="OR",["Zip"]="97000" },
				["Family"]=new JsonArray(new JsonObject { ["PatNum"]=6,["LName"]="Example",["FName"]="Gil",["MiddleI"]="",["Preferred"]="" },new JsonObject { ["PatNum"]=7,["LName"]="Example",["FName"]="Ann",["MiddleI"]="",["Preferred"]="Annie" }),
				["ReferredFrom"]=new JsonArray(MakeReferral(1,"Friend",false),MakeReferral(2,"Ben",true),MakeReferral(3,"Cat",true)) };
		}

		private B.MessageFacts Read(JsonObject? facts) {
			JsonObject jsonObject=new JsonObject { ["PatNum"]=7 };
			if(facts!=null) {
				jsonObject["MessageFacts"]=facts;
			}
			_api.DictAnswers["/patients/7"]=jsonObject;
			return MessageFactReads.Read(7);
		}

		[TestMethod]
		public void OneQuestion_FillsAllThatIsNotOfThePatientsOwnRecord() {
			B.MessageFacts messageFacts=Read(MakeFacts());
			Assert.AreEqual("GET /patients/7?Parts=MessageFacts",_api.ListAsked.Single().request);
			Assert.AreEqual("6 Dr. Gil Q. Example, 1 Sample St, Example City OR 97000",B.Patients.ReplaceGuarantor(
				"[GuarantorPatNum] [GuarantorTitle] [GuarantorNameF] [GuarantorMiddleInitial]. [GuarantorNameL], [GuarantorAddress], [GuarantorCity] [GuarantorState] [GuarantorZip]",_patient,messageFacts:messageFacts));
			Assert.AreEqual("Gil Example,Annie Example",B.Family.ReplaceFamily("[FamilyList]",_patient,messageFacts:messageFacts));
			Assert.AreEqual("2 Ben, 3 Cat",B.Referrals.ReplaceRefProvider("[ReferredFromProvInitialReferralNum] [ReferredFromProvInitialNameF], [ReferredFromProvMostRecentReferralNum] [ReferredFromProvMostRecentNameF]",
				_patient,messageFacts:messageFacts),"The doctors among them.");
			Assert.AreEqual("Friend",messageFacts.ListReferralsFrom[0].FName,"[ReferredFromProvNameFL] takes the first of all.");
			Assert.AreEqual("Due "+new DateTime(2031,6,7).ToShortDateString(),B.Recalls.ReplaceRecall("Due [DueDate]",_patient,messageFacts:messageFacts));
			Assert.AreEqual("XXXXXXXXXXXX1111 exp:09/28",messageFacts.MonthlyCardsOnFile);
			DateTime date=new DateTime(2031,5,6);
			Assert.AreEqual("DOC "+date.AddHours(10.5).ToShortTimeString()+" ("+date.AddHours(10.25).ToShortTimeString()+"), "+date.DayOfWeek+": "+date.ToShortDateString()+" D0120 Exam\n"+date.ToShortDateString()+" D1110 Cleaning",
				B.Appointments.ReplaceAppointment("[ProvAbbr] [ApptTime] ([ApptTimeAskedArrive]), [ApptDayOfWeek]: [ApptProcsList]",messageFacts.AppointmentNext,messageFacts:messageFacts));
			Assert.AreEqual(1,_api.ListAsked.Count,"Nothing more was asked.");
		}

		[TestMethod]
		public void WithoutAnyOfThem_NothingStandsInTheirPlaces() {
			B.MessageFacts messageFacts=Read(new JsonObject { ["NextAppointment"]=null,["RecallDateDue"]=null,["MonthlyCardsOnFile"]="",["Guarantor"]=null,["Family"]=new JsonArray(),["ReferredFrom"]=new JsonArray() });
			Assert.AreEqual("||||",B.Patients.ReplaceGuarantor("[GuarantorNameF]|",_patient,messageFacts:messageFacts)+B.Family.ReplaceFamily("[FamilyList]|",_patient,messageFacts:messageFacts)
				+B.Referrals.ReplaceRefProvider("[ReferredFromProvInitialNameF]|",_patient,messageFacts:messageFacts)+B.Recalls.ReplaceRecall("[DueDate]|",_patient,messageFacts:messageFacts));
			Assert.IsNull(messageFacts.AppointmentNext);
			Assert.AreEqual(".",B.Appointments.ReplaceAppointment("[ApptProcsList][ApptTime].",null,messageFacts:messageFacts));
		}

		///<summary>A service from before this part answers without it: that is no patient without an appointment.</summary>
		[TestMethod]
		public void AnAnswerWithoutTheFacts_IsRefused() {
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => Read(null)).Code);
			JsonObject jsonObject=MakeFacts();
			jsonObject.Remove("Guarantor");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => Read(jsonObject)).Code);
		}
	}
}
