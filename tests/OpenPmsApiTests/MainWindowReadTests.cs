// READS-MAIN (docs/port-notes/READS-SIGNALS.md, "The main window otherwise"): what the main window asks for when a patient is chosen or named by another program, and going to a patient who is gone.
// No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;
using Rows=OpenPmsDentalBusiness.Api.Rows.ApiRowTables;
using Values=OpenPmsDentalBusiness.Api.Rows.ApiRowValues;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MainWindowReadTests {
		private AreaKit _kit=null!;
		private JsonObject? _answer;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Patients);
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			_kit.Server.FuncRaw=x => _answer!=null && (x.PathAndQuery.Contains("/popups/ByFamily",StringComparison.Ordinal) || x.PathAndQuery.EndsWith("/patients/Search",StringComparison.Ordinal))
				? new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(_answer.ToJsonString()),DictHeaders={ ["Openpms-As-Of"]="s1.1" } } : null;
			AddRow(new B.Patient { PatNum=5,LName="Sampleton",FName="Alex",MiddleI="",Preferred="",ChartNumber="SAMPLE5" });
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private void AddRow<T>(T row) where T:B.TableBase {
			_kit.Rows.AddStored(Rows.Get<T>(),Values.ToJson(Rows.Get<T>(),row));
		}

		private static JsonObject MakePopup(long popupNum,bool isForPatient,string? dateTimeDisabled=null) {
			return new JsonObject { ["PopupNum"]=popupNum,["PatNum"]=5,["Description"]="Synthetic "+popupNum,["PopupLevel"]="Patient",["UserNum"]=null,["DateTimeEntry"]="2026-09-01T10:00:00-07:00",["IsArchived"]=false,
				["PopupNumArchive"]=null,["DateTimeDisabled"]=dateTimeDisabled,["IsForPatient"]=isForPatient,["ETag"]="\"a\"",["IsOver"]=false,["IsDisabled"]=false,["LName"]="Sampleton",["FName"]="Alex",["Preferred"]="",["MiddleI"]="" };
		}

		[TestMethod]
		public void ThePopupsThatComeUp_AreThePatients_AndNotTheDisabledOnes() {
			_answer=new JsonObject { ["PatNum"]=5,["ServerDateTime"]="2026-09-01T10:00:00-07:00",["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(5) },["Items"]=new JsonArray(MakePopup(4,true),MakePopup(2,true,"2999-01-01T00:00:00-08:00"),MakePopup(3,true,"2020-01-01T00:00:00-08:00"),MakePopup(1,false)) };
			Assert.AreEqual("2,4",string.Join(",",B.Popups.GetForPatient(new B.Patient { PatNum=5 }).Select(x => x.PopupNum)));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void AnotherProgram_NamesAPatient() {
			Assert.AreEqual(5,B.Patients.GetPatByChartNumber("SAMPLE5").PatNum);
			_answer=new JsonObject { ["HasMore"]=false,["ServerDateTime"]="2026-09-01T10:00:00-07:00",["Items"]=new JsonArray(
				new JsonObject { ["PatNum"]=5,["LName"]="Sampleton",["FName"]="Alex",["Guarantor"]=5,["PatStatus"]="Patient" }) };
			_kit.TakeRequests();
			Assert.AreEqual(5,B.Patients.GetPatBySSN("000112222").PatNum);
			CollectionAssert.AreEqual(new[] { "POST /patients/Search","GET /patients/5" },_kit.TakeRequests(),"The number itself is in the body, never in an address.");
			_answer["Items"]=new JsonArray();
			Assert.IsNull(B.Patients.GetPatBySSN("000112223"));
		}

		///<summary>The server names a record as this user may see it, so nothing is asked or hidden here once more; without an answer the numbers stay.</summary>
		[TestMethod]
		public void TheNamesOfAScreen_AreOneQuestion_AndAWithheldOneIsShownAsItsKind() {
			int count=0;
			bool isAway=false;
			B.RecordNameReader.FuncAskApi=x => {
				count++;
				return isAway ? throw new InvalidOperationException("Synthetic") : new[] { new ApiRecordReference { Kind="Patient",Num=5,Text="patient 5",Name="Sampleton, Alex" },
					new ApiRecordReference { Kind="Claim",Num=6,Text="claim 6",Withheld=true } };
			};
			try {
				(B.RecordKind,long)[] arrayRecords=new[] { (B.RecordKind.Patient,5L),(B.RecordKind.Claim,6L),(B.RecordKind.Patient,5L),(B.RecordKind.Task,0L) };
				foreach(Func<B.RecordNameBook> func in new Func<B.RecordNameBook>[] { () => B.RecordNameReader.ReadAsSeen(arrayRecords),() => B.RecordNameReader.Read(arrayRecords) }) {
					B.RecordNameBook recordNameBook=func();
					Assert.AreEqual("Sampleton, Alex",recordNameBook.Get(B.RecordKind.Patient,5)!.Full);
					Assert.AreEqual("the claim",recordNameBook.Get(B.RecordKind.Claim,6)!.Full);
				}
				Assert.AreEqual(2,count);
				isAway=true;
				Assert.IsNull(B.RecordNameReader.ReadAsSeen(arrayRecords).Get(B.RecordKind.Patient,5));
			}
			finally {
				B.RecordNameReader.FuncAskApi=null;
			}
		}

		///<summary>getRecordNames: the kinds in the API's words, the short name for a list, whose record it is, and one that is gone.</summary>
		[TestMethod]
		public void TheNamesOfAScreen_ComeWithTheirShortForm_AndAnImageIsADocument() {
			_kit.Server.FuncRaw=x => !x.PathAndQuery.EndsWith("/records/Names",StringComparison.Ordinal) ? null : new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(new JsonObject { ["References"]=new JsonArray(
				new JsonObject { ["Kind"]="Claim",["Num"]=6,["Text"]="claim #6",["Name"]="the claim of Sampleton, Alex, 06/10/2026, Example Dental Benefits (primary), $412.00, Sent 06/12/2026",
					["Short"]="the claim of Sampleton, Alex, 06/10/2026, Example Dental Benefits",["Subject"]="Sampleton, Alex, 06/10/2026, Example Dental Benefits",["PatNum"]=5 },
				new JsonObject { ["Kind"]="Document",["Num"]=40,["Text"]="image #40",["Name"]="Bitewing, 12/01/2026",["Short"]="Bitewing, 12/01/2026",["Subject"]="Bitewing, 12/01/2026",["PatNum"]=5 },
				new JsonObject { ["Kind"]="Task",["Num"]=88,["Text"]="task #88",["Name"]="a deleted task",["Short"]="a deleted task",["Subject"]="a deleted task",["IsGone"]=true }) }.ToJsonString()) };
			B.RecordNameBook recordNameBook=B.RecordNameReader.ReadAsSeen(new[] { (B.RecordKind.Claim,6L),(B.RecordKind.Image,40L),(B.RecordKind.Task,88L) });
			CollectionAssert.AreEqual(new[] { "POST /records/Names" },_kit.TakeRequests());
			B.RecordName recordName=recordNameBook.Get(B.RecordKind.Claim,6)!;
			StringAssert.EndsWith(recordName.Full,"Sent 06/12/2026");
			StringAssert.EndsWith(recordName.Short,"Example Dental Benefits");
			Assert.AreEqual("Sampleton, Alex, 06/10/2026, Example Dental Benefits",recordName.Subject);
			Assert.AreEqual((5L,true),(recordName.PatNum,recordName.IsFound));
			Assert.AreEqual("Bitewing, 12/01/2026",recordNameBook.Get(B.RecordKind.Image,40)!.Full);
			Assert.IsFalse(recordNameBook.Get(B.RecordKind.Task,88)!.IsFound);
			Assert.AreEqual("Document,Mount",B.RecordNames.GetApiKind(B.RecordKind.Image)+","+B.RecordNames.GetApiKind(B.RecordKind.Mount));
			Assert.IsFalse(B.RecordNames.TryGetKindOfApi("Spaceship",out _));
		}

		///<summary>The lights at the start, one that an event named, and the Manage module's list.</summary>
		[TestMethod]
		public void TheMessagesOfTheLights_AreAskedForAsEachPlaceNeedsThem() {
			B.SigMessage sigMessage=new B.SigMessage { SigMessageNum=7,ToUser="Front",MessageDateTime=new DateTime(2026,9,1,9,0,0),ButtonText="",FromUser="",SigText="" };
			AddRow(sigMessage);
			Assert.AreEqual("Front",B.SigMessages.GetSigMessages(new List<long> { 7 }).Single().ToUser);
			StringAssert.StartsWith(_kit.TakeRequests().Single(),"GET /sigmessages?SigMessageNums=7");
			Assert.AreEqual(0,B.SigMessages.GetSigMessages(new List<long>()).Count);
			List<string> listAsked=new List<string>();
			_kit.Server.FuncRaw=x => {
				listAsked.Add(Uri.UnescapeDataString(x.PathAndQuery.Substring("/api/v1".Length)));
				return new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(new JsonObject { ["Items"]=new JsonArray(),["Next"]=null,["ServerDateTime"]="2026-09-01T10:00:00-07:00" }.ToJsonString()),
					DictHeaders={ ["Openpms-As-Of"]="s1.1" } };
			};
			B.SigMessages.RefreshCurrentButState();
			B.SigMessages.GetSigMessagesSinceDateTime(new DateTime(2026,9,1));
			StringAssert.Contains(listAsked[0],"Acknowledged=false");
			StringAssert.Contains(listAsked[1],"OpenOrSince=2026-09-01T00:00:00");
			Assert.AreEqual(2,listAsked.Count);
		}

		///<summary>The data layer's own readers, for an alert and for every window that has only the number.</summary>
		[TestMethod]
		public void APaymentOrADepositByItsNumber_IsOneQuestion_AndNullWhenItIsGone() {
			AddRow(new B.Payment { PayNum=61,PatNum=5,PayAmt=12.5,PayDate=new DateTime(2026,9,1),CheckNum="100",BankBranch="",PayNote="",Receipt="",ExternalId="" });
			AddRow(new B.Deposit { DepositNum=71,DateDeposit=new DateTime(2026,9,1),Amount=80,BankAccountInfo="",Memo="Synthetic",Batch="" });
			Assert.AreEqual(12.5,B.Payments.GetPayment(61).PayAmt);
			Assert.AreEqual("Synthetic",B.Deposits.GetOne(71).Memo);
			Assert.IsNull(B.Payments.GetPayment(62));
			Assert.IsNull(B.Payments.GetPayment(0));
			Assert.IsNull(B.Deposits.GetOne(72));
			CollectionAssert.AreEqual(new[] { "GET /payments/61","GET /deposits/71","GET /payments/62","GET /deposits/72" },_kit.TakeRequests());
		}

		///<summary>READS-TP: what the recall windows and the pinboard ask by number, and a problem of the patient's by its definition.</summary>
		[TestMethod]
		public void RecallsByNumber_AndTheProblemsOfOneDefinition_AreAskedForOnce() {
			AddRow(new B.Recall { RecallNum=81,PatNum=5,DateDue=new DateTime(2026,9,3),RecallInterval=new B.Interval(0,0,6,0),RecallTypeNum=2,Note="Synthetic",TimePatternOverride="" });
			AddRow(new B.Recall { RecallNum=82,PatNum=6,DateDue=new DateTime(2026,9,4),RecallInterval=new B.Interval(0,0,6,0),RecallTypeNum=2,Note="",TimePatternOverride="" });
			Assert.AreEqual("Synthetic",B.Recalls.GetRecall(81).Note);
			Assert.IsNull(B.Recalls.GetRecall(83));
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			Assert.IsNull(B.Recalls.GetRecall(0));
			Assert.AreEqual(0,B.Recalls.GetList(new List<long> { 0 }).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			Assert.AreEqual("81,82",string.Join(",",B.Recalls.GetMultRecalls(new List<long> { 82,81,82 }).Select(x => x.RecallNum)));
			Assert.AreEqual("82",string.Join(",",B.Recalls.GetList(new List<long> { 6,7 }).Select(x => x.RecallNum)));
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			AddRow(new B.Disease { DiseaseNum=91,PatNum=5,DiseaseDefNum=3,ProbStatus=B.ProblemStatus.Active,PatNote="",SnomedProblemType="" });
			AddRow(new B.Disease { DiseaseNum=92,PatNum=5,DiseaseDefNum=3,ProbStatus=B.ProblemStatus.Resolved,PatNote="",SnomedProblemType="" });
			AddRow(new B.Disease { DiseaseNum=93,PatNum=5,DiseaseDefNum=4,ProbStatus=B.ProblemStatus.Active,PatNote="",SnomedProblemType="" });
			Assert.AreEqual("91",string.Join(",",B.Diseases.GetDiseasesForPatient(5,3,showActiveOnly:true).Select(x => x.DiseaseNum)));
			Assert.AreEqual("91,92",string.Join(",",B.Diseases.GetDiseasesForPatient(5,3,showActiveOnly:false).Select(x => x.DiseaseNum)));
		}

		///<summary>READS-TP: a program that reads through the API is connected to no server of the database, so it asks for none and has no image folder of one.</summary>
		[TestMethod]
		public void TheNumberOfTheDatabasesServer_IsNotAskedFor() {
			Assert.AreEqual(0,B.ReplicationServers.GetServerId());
		}

		[TestMethod]
		public void AppointmentsOfAPatient_AreInTheirOrder() {
			AddRow(new B.Appointment { AptNum=1,PatNum=5,AptDateTime=new DateTime(2026,9,2,9,0,0),AptStatus=B.ApptStatus.Scheduled });
			AddRow(new B.Appointment { AptNum=2,PatNum=5,AptDateTime=new DateTime(2026,9,1,9,0,0),AptStatus=B.ApptStatus.Complete });
			AddRow(new B.Appointment { AptNum=3,PatNum=6,AptDateTime=new DateTime(2026,9,1,9,0,0),AptStatus=B.ApptStatus.Complete });
			Assert.AreEqual("2,1",string.Join(",",B.Appointments.GetAppointmentsForPat(5).Select(x => x.AptNum)));
		}
	}
}
