// READS-TASKS, piece B7 (docs/port-notes/READS-RECALLS.md, section 6): the mailbox of the Email Inbox over the stand-in API and its events. No database exists in this suite, so a read that still goes there
// fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MailboxReadTests {
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private readonly TimersClock _clock=new TimersClock();
		private ApiEventStream _stream=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=_api.Answer;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			_stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),_clock,isPosition:true,x => { });
			_stream.History.NotePosition(new ApiEventPosition("s1",100,DateTimeOffset.UnixEpoch),out _);
			MailboxReads.FuncGetEvents=() => _stream;
		}

		[TestCleanup]
		public void TestCleanup() {
			MailboxReads.FuncGetEvents=ApiConnection.GetEvents;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_stream.Dispose();
			_kit.Dispose();
		}

		private static JsonObject MakeRow(long emailMessageNum,string subject,string signature="None",long? patNum=null) {
			return new JsonObject { ["EmailMessageNum"]=emailMessageNum,["PatNum"]=patNum,["PatNumSubj"]=null,["FromAddress"]="sample@example.com",["ToAddress"]="ann@example.com",
				["RecipientAddress"]="ann@example.com",["Subject"]=subject,["BodyStart"]="Hello",["MsgDateTime"]="2026-03-02T09:00:00-08:00",["SentOrReceived"]="Received",["HideIn"]=new JsonArray("EmailInbox"),
				["MsgType"]="Manual",["FailReason"]="",["ETag"]="\"m1\"",["Signature"]=signature,
				["Attachments"]=new JsonArray(new JsonObject { ["EmailAttachNum"]=8,["DisplayedFileName"]="letter.pdf" }),
				["PatientName"]=patNum==null ? null : new JsonObject { ["PatNum"]=patNum,["LName"]="Sample",["FName"]="Ann",["Preferred"]="",["MiddleI"]="" } };
		}

		private static JsonObject MakeAnswer(bool hasMore,params JsonObject[] arrayRows) {
			return new JsonObject { ["EmailAddressNum"]=3,["EmailAddressNums"]=new JsonArray(3,5),["Items"]=new JsonArray(arrayRows.Select(x => (JsonNode?)x).ToArray()),["HasMore"]=hasMore,
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(arrayRows.Where(x => x["PatNum"]!=null).Select(x => (JsonNode?)x["PatNum"]!.DeepClone()).ToArray()) },
				["ServerDateTime"]="2026-03-02T10:00:00-08:00" };
		}

		private static string ToBody(MailboxQuestion mailboxQuestion) {
			return JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(mailboxQuestion.ToCall().Body,typeof(EmailMessageSearch),ApiJson.Options))!.ToJsonString();
		}

		[TestMethod]
		public void TheQuestion_SaysOnlyWhatIsAsked() {
			Assert.AreEqual("{\"Box\":\"Inbox\",\"Limit\":200,\"WithoutHidden\":true}",ToSorted(ToBody(new MailboxQuestion())));
			Assert.AreEqual("{\"Address\":\"sample\",\"Box\":\"Sent\",\"DateEnd\":\"2026-03-02\",\"DateStart\":\"2026-02-01\",\"EmailAddressNum\":3,\"HasAttachments\":true,\"Limit\":1000,\"MsgTypes\":[\"Manual\",\"Recall\"],\"PatNum\":7,\"Text\":\"crown\"}",
				ToSorted(ToBody(new MailboxQuestion { EmailAddressNum=3,IsSent=true,Text="crown",Address="sample",PatNum=7,DateStart=new DateTime(2026,2,1),DateEnd=new DateTime(2026,3,2),HasAttachments=true,
					WithHidden=true,WithFailed=true,MsgTypes="Manual,Recall",Count=1200 })));
		}

		private static string ToSorted(string json) {
			return new JsonObject(JsonNode.Parse(json)!.AsObject().OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => new KeyValuePair<string,JsonNode?>(x.Key,x.Value?.DeepClone()))).ToJsonString();
		}

		[TestMethod]
		public void TheAnswer_IsReadAsTheProgramHasIt() {
			MailboxAnswer mailboxAnswer=MailboxAnswer.ToScreen(new ApiAsOf(),FakeTasksApi.FromNetwork(MakeAnswer(true,MakeRow(1,"One","Trusted",7),MakeRow(2,"Two","NotTrusted"),MakeRow(3,"Three"))),"").Body!;
			B.EmailMessage emailMessage=mailboxAnswer.Messages[0];
			Assert.AreEqual(3,mailboxAnswer.EmailAddressNum);
			CollectionAssert.AreEqual(new long[] { 3,5 },mailboxAnswer.EmailAddressNums.ToArray());
			Assert.IsTrue(mailboxAnswer.HasMore);
			Assert.AreEqual(new DateTime(2026,3,2,9,0,0),emailMessage.MsgDateTime);
			Assert.AreEqual(B.EmailSentOrReceived.Received,emailMessage.SentOrReceived);
			Assert.AreEqual(B.HideInFlags.EmailInbox,emailMessage.HideIn);
			Assert.AreEqual(B.EmailMessageSource.Manual,emailMessage.MsgType);
			Assert.AreEqual("letter.pdf",emailMessage.Attachments.Single().DisplayedFileName);
			Assert.AreEqual("Y,N,",string.Join(",",mailboxAnswer.Messages.Select(mailboxAnswer.GetSignature)));
			Assert.AreEqual("Sample, Ann||",string.Join("|",mailboxAnswer.Messages.Select(mailboxAnswer.GetPatientName)));
		}

		[TestMethod]
		public void AnAnswerThatCannotBeUsed_IsRefused() {
			JsonObject jsonObject=MakeAnswer(false,MakeRow(1,"One"));
			jsonObject.Remove("HasMore");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => MailboxAnswer.ToScreen(new ApiAsOf(),FakeTasksApi.FromNetwork(jsonObject),"")).Code);
		}

		///<summary>MB4: one question for the box, whatever is signed or attached; and again for its own events only: new mail, and what others do with a message (read, hidden, moved to another patient, deleted).</summary>
		[TestMethod]
		[DataRow("emailmessage.received")]
		[DataRow("emailmessage.updated")]
		[DataRow("emailmessage.deleted")]
		public void TheBox_IsAskedOnce_AndForItsOwnEventsOnly(string type) {
			_api.DictAnswers["/emailmessages/Search"]=MakeAnswer(false,MakeRow(1,"One","Trusted"),MakeRow(2,"Two","NotTrusted"));
			List<string> listShown=new List<string>();
			using ApiScreenRefresh<MailboxAnswer> apiScreenRefresh=MailboxReads.Create(new MailboxQuestion { EmailAddressNum=3 },TasksKit.UserNumMe,
				x => { lock(listShown) { listShown.Add(string.Join(",",x.Messages.Select(y => y.Subject))); } },x => x(),x => { },_clock);
			apiScreenRefresh.Start();
			WaitUntil(() => { lock(listShown) { return listShown.Count==1; } },"the first answer");
			Assert.AreEqual("POST /emailmessages/Search",_api.ListAsked.Single().request);
			Happens(apiScreenRefresh,type,5);//another mailbox
			Happens(apiScreenRefresh,"task.updated");
			_clock.Advance(TimeSpan.FromMinutes(5));
			Thread.Sleep(100);
			Assert.AreEqual(1,_api.ListAsked.Count);
			_api.DictAnswers["/emailmessages/Search"]=MakeAnswer(false,MakeRow(4,"New"));
			Happens(apiScreenRefresh,type,3);
			_clock.Advance(TimeSpan.FromSeconds(5));
			WaitUntil(() => { lock(listShown) { return listShown.Count==2; } },"the second answer");
			Assert.AreEqual("One,Two|New",string.Join("|",listShown));
			Assert.AreEqual(2,_api.ListAsked.Count);
		}

		private void Happens(IApiEventFollower apiEventFollower,string type,params long[] arrayEmailAddressNums) {
			ApiEvent apiEvent=new ApiEvent { EventNum=++_api.Num,Type=type,Key=4,EmailAddressNums=arrayEmailAddressNums.Length==0 ? null : arrayEmailAddressNums };
			_stream.History.Add(apiEvent,out _);
			apiEventFollower.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
		}

		private static void WaitUntil(Func<bool> func,string what) {
			Assert.IsTrue(SpinWait.SpinUntil(func,TimeSpan.FromSeconds(10)),"Waited for "+what+".");
		}
	}
}
