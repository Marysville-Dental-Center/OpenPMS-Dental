// READS-TASKS, piece B8 (docs/port-notes/READS-RECALLS.md, section 7): one e-mail message, its attachments and the addresses to choose from over the stand-in API. No database exists in this suite, so a
// read that still goes there fails. Synthetic data only.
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
	public class MessageReadTests {
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=_api.Answer;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			_api.DictAnswers["/emailmessages/4"]=new JsonObject { ["EmailMessageNum"]=4,["PatNum"]=7,["PatNumSubj"]=null,["AptNum"]=null,["UserNum"]=null,["FromAddress"]="sample@example.com",
				["ToAddress"]="ann@example.com",["CcAddress"]="",["BccAddress"]="",["RecipientAddress"]="ann@example.com",["Subject"]="Crown",["BodyText"]="The whole text",["RawEmailIn"]="",
				["FailReason"]="",["MsgDateTime"]="2026-03-02T09:00:00-08:00",["SentOrReceived"]="Received",["HideIn"]=new JsonArray("EmailInbox"),["MsgType"]="Manual",["HtmlType"]="RawHtml" };
			_api.DictAnswers["/emailattaches"]=new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["EmailAttachNum"]=8,["EmailMessageNum"]=4,["EmailTemplateNum"]=null,
				["DisplayedFileName"]="letter.pdf",["ActualFileName"]="In/20260302_letter.pdf" }),["Next"]=null,["ServerDateTime"]="2026-03-02T10:00:00-08:00" };
		}

		[TestCleanup]
		public void TestCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private static B.EmailMessage MakeRow(B.EmailSentOrReceived emailSentOrReceived,bool hasAttachment) {
			return new B.EmailMessage { EmailMessageNum=4,SentOrReceived=emailSentOrReceived,
				Attachments=hasAttachment ? new List<B.EmailAttach> { new B.EmailAttach { EmailAttachNum=8,DisplayedFileName="letter.pdf" } } : new List<B.EmailAttach>() };
		}

		private string GetAsked() => string.Join("|",_api.ListAsked.Select(x => x.request).OrderBy(x => x,StringComparer.Ordinal));

		[TestMethod]
		public void AReceivedMessage_ComesWithItsRawText_AndTheFilesOfItsAttachments() {
			B.EmailMessage emailMessage=MessageReads.ReadAsync(MakeRow(B.EmailSentOrReceived.Received,hasAttachment:true),CancellationToken.None).GetAwaiter().GetResult()!;
			Assert.AreEqual("GET /emailattaches?EmailMessageNum=4&Limit=1000|GET /emailmessages/4?WithRaw=true",GetAsked());
			Assert.AreEqual("The whole text",emailMessage.BodyText);
			Assert.AreEqual(7,emailMessage.PatNum);
			Assert.AreEqual(new DateTime(2026,3,2,9,0,0),emailMessage.MsgDateTime);
			Assert.AreEqual(B.EmailSentOrReceived.Received,emailMessage.SentOrReceived);
			Assert.AreEqual(B.HideInFlags.EmailInbox,emailMessage.HideIn);
			Assert.AreEqual(B.EmailType.RawHtml,emailMessage.HtmlType);
			B.EmailAttach emailAttach=emailMessage.Attachments.Single();
			Assert.AreEqual("letter.pdf",emailAttach.DisplayedFileName);
			Assert.AreEqual("In/20260302_letter.pdf",ApiEmail.ToApiFileName(emailAttach.ActualFileName));
		}

		[TestMethod]
		public void ASentMessage_ComesWithoutRawText_AndWithoutASecondQuestion() {
			MessageReads.ReadAsync(MakeRow(B.EmailSentOrReceived.Sent,hasAttachment:false),CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("GET /emailmessages/4?WithRaw=false",GetAsked());
		}

		///<summary>The list of sent messages can be from before somebody attached a file on another computer. Edit Email Message showed the message without it, and Save took it off.</summary>
		[TestMethod]
		public void AMessageThatCanBeChanged_AsksForItsFiles_AlsoWhenTheListKnowsOfNone() {
			foreach(B.EmailSentOrReceived emailSentOrReceived in new[] { B.EmailSentOrReceived.SendFailed,B.EmailSentOrReceived.Neither }) {
				_api.ListAsked.Clear();
				B.EmailMessage emailMessage=MessageReads.ReadAsync(MakeRow(emailSentOrReceived,hasAttachment:false),CancellationToken.None).GetAwaiter().GetResult()!;
				Assert.AreEqual("GET /emailattaches?EmailMessageNum=4&Limit=1000|GET /emailmessages/4?WithRaw=false",GetAsked(),emailSentOrReceived.ToString());
				Assert.AreEqual("letter.pdf",emailMessage.Attachments.Single().DisplayedFileName);
			}
		}

		///<summary>EmailMessages.GetOne and EmailAttaches.GetForTemplate: what Edit Email Message reads again after a message was decrypted or read anew, the reply, the preview in Chart and Account, and a template.</summary>
		[TestMethod]
		public void ByItsNumberAlone_AMessageComesWhole_AndATemplateWithItsFiles() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Email;
			try {
				B.EmailMessage emailMessage=B.EmailMessages.GetOne(4);
				Assert.AreEqual("GET /emailattaches?EmailMessageNum=4&Limit=1000|GET /emailmessages/4?WithRaw=true",GetAsked());
				Assert.AreEqual("The whole text",emailMessage.BodyText);
				Assert.AreEqual("letter.pdf",emailMessage.Attachments.Single().DisplayedFileName);
				_api.ListAsked.Clear();
				Assert.AreEqual("letter.pdf",B.EmailAttaches.GetForTemplate(6).Single().DisplayedFileName);
				Assert.AreEqual("GET /emailattaches?EmailTemplateNum=6&Limit=1000",GetAsked());
				_api.ListAsked.Clear();
				Assert.AreEqual(0,B.EmailAttaches.GetForTemplate(0).Count,"A new template.");
				Assert.IsNull(B.EmailMessages.GetOne(0));
				Assert.AreEqual("",GetAsked());
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void AMessageThatIsGone_IsNull() {
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=404,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"Type\":\"https://api.example.com/problems/not_found\",\"Title\":\"Not found\",\"Status\":404,\"Code\":\"not_found\",\"Instance\":\"req-404\",\"Detail\":\"No such message (synthetic)\"}") };
			Assert.IsNull(MessageReads.ReadAsync(MakeRow(B.EmailSentOrReceived.Received,hasAttachment:true),CancellationToken.None).GetAwaiter().GetResult());
		}

		///<summary>Chart and Account: the list still shows a message that somebody deleted since. A template whose files can't be read isn't shown as one without files.</summary>
		[TestMethod]
		public void OpenedFromAList_AMessageThatIsGone_IsSaid_AndNoAnswerIsNoEmptyTemplate() {
			List<string> listShown=new List<string>();
			OpenPmsDental.EmailReadsL.ActionShowOverride=x => listShown.Add(x);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Email;
			try {
				Assert.AreEqual("Crown",OpenPmsDental.EmailReadsL.GetOne(null,4)!.Subject);
				Assert.AreEqual("letter.pdf",OpenPmsDental.EmailReadsL.GetAttachesOfTemplate(null,6)!.Single().DisplayedFileName);
				Assert.AreEqual(0,listShown.Count);
				Assert.IsNull(OpenPmsDental.EmailReadsL.GetOne(null,0));
				Assert.AreEqual("This e-mail has been deleted by another user.",listShown.Single());
				_api.DictAnswers.Remove("/emailattaches");
				Assert.Throws<ApiException>(() => OpenPmsDental.EmailReadsL.GetAttachesOfTemplate(null,6));
			}
			finally {
				OpenPmsDental.EmailReadsL.ActionShowOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void AddressesToChooseFrom_AreAskedByMailbox_AndByWhatIsTyped() {
			_api.DictAnswers["/emailmessages/Contacts"]=new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["Address"]="ann@example.com",["NumMessages"]=9 },
				new JsonObject { ["Address"]="bob@example.com",["NumMessages"]=2 }),["HasMore"]=true,["ServerDateTime"]="2026-03-02T10:00:00-08:00" };
			MailContacts mailContacts=MessageReads.ReadContactsAsync(3,"",CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("ann@example.com,bob@example.com",string.Join(",",mailContacts.Addresses));
			Assert.IsTrue(mailContacts.HasMore);
			MessageReads.ReadContactsAsync(3,"bo",CancellationToken.None).GetAwaiter().GetResult();
			Assert.IsNull(JsonNode.Parse(_api.ListAsked[0].body)!["Text"]);
			Assert.AreEqual("bo",(string?)JsonNode.Parse(_api.ListAsked[1].body)!["Text"]);
			Assert.AreEqual(3,(long?)JsonNode.Parse(_api.ListAsked[1].body)!["EmailAddressNum"]);
		}
	}
}
