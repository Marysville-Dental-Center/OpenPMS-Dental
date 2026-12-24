// CRM-2: texts against the fake API (docs/specs/crm.md, 14.15): a send from the contact, from the patient (filed under the number's contact), with a
// picture (the multipart parts checked); a lost answer sent again with the same key and answered as replayed, never stored twice; each refusal to its
// words with the words kept; quiet hours refused, then sent with AllowQuietHours; the check; DateTStamp reads and a delivery replacing its row;
// Recently closed's "texted them at"; Asked not to be texted?; the lines and their picture limit; the pictures read; the templates; 403 without Text
// Message Send; and nothing of a text in the log. Synthetic data only: 555-01xx numbers, fictional people.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CommTextClientTests {
		private const long UserNum=7;
		private const string Words="Hi Alex, this is the office: your cleaning is on Tuesday at 9:00 AM.";
		private static readonly TimeZoneInfo _timeZoneInfo=CommFormat.ResolveTimeZone("America/Los_Angeles",null);

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public FakeCommApi Comm { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public ApiETags ETags { get; }=new ApiETags();
			public CommClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();
			public CommContact Contact { get; }

			public Rig() {
				Server=ApiTestKit.StartServer();
				Comm=new FakeCommApi(Server);
				Contact=Comm.AddContact("+15555550121","Alex","Sample","Lead");
				Server.Comm=Comm;
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new CommClient(() => Session,ETags);
			}

			public List<RecordedRequest> Sends() {
				return Server.GetRequests().Where(x => x.Method=="POST" && x.PathAndQuery.EndsWith("/comm/texts",StringComparison.Ordinal)).ToList();
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		[TestMethod]
		public void Send_FromTheContact_Json_TheDraftsKey_TheInboxItemClosed() {
			using Rig rig=new Rig();
			CommInboxItem commInboxItem=rig.Comm.AddInboxItem(rig.Contact.ContactNum,"InboundText",rig.Comm.ServerNow.AddMinutes(-20));
			CommTextSendAnswer commTextSendAnswer=rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words },"draft-key-1");
			Assert.IsFalse(commTextSendAnswer.IsReplayed);
			Assert.AreEqual(rig.Contact.ContactNum,commTextSendAnswer.Text.ContactNum);
			Assert.AreEqual("draft-key-1",rig.Sends().Single().GetHeader("Idempotency-Key"));
			StringAssert.StartsWith(rig.Comm.LastSendContentType,"application/json");
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Comm.LastSendJson)) {
				Assert.AreEqual(rig.Contact.ContactNum,jsonDocument.RootElement.GetProperty("ContactNum").GetInt64());
				Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("AllowQuietHours",out _));
			}
			CrmTextSendOutcome crmTextSendOutcome=CrmTextSendResult.FromAnswer(commTextSendAnswer,_timeZoneInfo);
			Assert.IsTrue(crmTextSendOutcome.IsCleared);
			StringAssert.StartsWith(crmTextSendOutcome.Message,"Sent at ");
			Assert.IsFalse(rig.Comm.GetItem(commInboxItem.InboxItemNum).IsOpen,"A reply closes the contact's open items (Responded).");
			Assert.AreEqual("/comm/texts/"+commTextSendAnswer.Text.TextNum,rig.Comm.GetItem(commInboxItem.InboxItemNum).ClosedByResource);
		}

		[TestMethod]
		public void Send_FromThePatient_FiledUnderTheNumbersContact_PatNumNullUntilLinked() {
			using Rig rig=new Rig();
			rig.Comm.DictPatientPhones[601]="+15555550131";
			CommTextSendAnswer commTextSendAnswer=rig.Client.SendText(new CommTextSend { PatNum=601,Body=Words },"draft-key-2");
			long contactNum=commTextSendAnswer.Text.ContactNum!.Value;
			Assert.AreNotEqual(rig.Contact.ContactNum,contactNum,"A new Unreviewed contact for the number.");
			Assert.IsNull(commTextSendAnswer.Text.PatNum,"Sending by PatNum does not link the contact: the text's PatNum is null until it is linked.");
			Assert.AreEqual(0,rig.Client.ListTexts(null,601).Items.Count,"So a read by PatNum does not have it yet...");
			Assert.AreEqual(1,rig.Client.ListTexts(contactNum,null).Items.Count,"...and the window reads it by the answer's ContactNum.");
			//The same number again: the same contact.
			Assert.AreEqual(contactNum,rig.Client.SendText(new CommTextSend { PatNum=601,Body="Second" },"draft-key-3").Text.ContactNum);
		}

		[TestMethod]
		public void Send_WithAPicture_Multipart_TheTextAndPictureParts() {
			using Rig rig=new Rig();
			byte[] arrayJpeg=new byte[] { 0xFF,0xD8,0xFF,0xE0,1,2,3,4,0xFF,0xD9 };
			CommTextSendAnswer commTextSendAnswer=rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body="The form, as a picture." },"draft-key-4",
				arrayJpeg);
			StringAssert.StartsWith(rig.Comm.LastSendContentType,"multipart/form-data");
			CollectionAssert.AreEqual(arrayJpeg,rig.Comm.LastSendPicture);
			Assert.AreEqual("image/jpeg",rig.Comm.LastSendPictureType);
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Comm.LastSendJson)) {
				Assert.AreEqual("The form, as a picture.",jsonDocument.RootElement.GetProperty("Body").GetString());
			}
			Assert.AreEqual("Mms",commTextSendAnswer.Text.Channel);
			Assert.IsTrue(commTextSendAnswer.Text.HasPicture==true);
			Assert.AreEqual("draft-key-4",rig.Sends().Single().GetHeader("Idempotency-Key"));
		}

		[TestMethod]
		public void Send_APictureOverTheLinesLimit_400_ToThePicturesWords() {
			using Rig rig=new Rig();
			rig.Comm.Lines[0].MaxPictureBytes=4;
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body="Here." },
				"draft-key-5",new byte[] { 0xFF,0xD8,0,0,0,0xFF,0xD9 }));
			Assert.AreEqual(400,apiException.Status);
			Assert.AreEqual("Not sent: The picture is larger than the texting line takes.",CrmTextSendResult.FromException(apiException).Message);
			Assert.AreEqual(4,rig.Client.ListLines().Single(x => x.IsDefaultForTexts==true).MaxPictureBytes,"The line says its limit.");
		}

		[TestMethod]
		public void Send_ALostAnswer_SentAgainWithTheSameKey_Replayed_NeverStoredTwice() {
			using Rig rig=new Rig();
			rig.Comm.IsNextSendAnswerLost=true;
			CommTextSendAnswer commTextSendAnswer=rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words },"draft-key-6");
			//The transport sent it once more with the same key after the connection failed: the first attempt's answer, replayed.
			Assert.IsTrue(commTextSendAnswer.IsReplayed);
			Assert.AreEqual(1,rig.Comm.GetTextsStored().Count);
			Assert.IsTrue(rig.Sends().All(x => x.GetHeader("Idempotency-Key")=="draft-key-6"));
			Assert.AreEqual(CrmTextSendResult.MessageReplayed,CrmTextSendResult.FromAnswer(commTextSendAnswer,_timeZoneInfo).Message);
			//Send text pressed again from the same box (the program did not hear back): still one text.
			Assert.IsTrue(rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words },"draft-key-6").IsReplayed);
			Assert.AreEqual(1,rig.Comm.GetTextsStored().Count);
		}

		[TestMethod]
		public void Send_EachRefusal_ToItsWords_TheWordsKept() {
			using Rig rig=new Rig();
			foreach(string code in new[] { "opted_out","no_text_consent","not_on_test_allowlist","sending_disabled","not_textable","daily_limit","consent_unknown" }) {
				rig.Comm.TextRefuseCode=code;
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words },
					"draft-"+code),code);
				CrmTextSendOutcome crmTextSendOutcome=CrmTextSendResult.FromException(apiException);
				Assert.IsFalse(crmTextSendOutcome.IsCleared,code);
				StringAssert.StartsWith(crmTextSendOutcome.Message,"Not sent: ",code);
				Assert.AreEqual(code,rig.Client.CheckTextable(rig.Contact.ContactNum,null).Code,"The check says the same.");
			}
			Assert.AreEqual(0,rig.Comm.GetTextsStored().Count);
		}

		[TestMethod]
		public void Send_QuietHours_Refused_ThenSentWithAllowQuietHours() {
			using Rig rig=new Rig();
			rig.Comm.IsQuietHours=true;
			CommSendCheck commSendCheck=rig.Client.CheckTextable(rig.Contact.ContactNum,null);
			Assert.IsTrue(commSendCheck.Allowed);
			Assert.IsTrue(commSendCheck.NeedsQuietHoursConfirmation==true);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words },
				"draft-key-7"));
			Assert.IsTrue(CrmTextSendResult.FromException(apiException).IsQuiet);
			CommTextSendAnswer commTextSendAnswer=rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words,AllowQuietHours=true },"draft-key-7");
			Assert.AreEqual("Sent",commTextSendAnswer.Text.State);
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Comm.LastSendJson)) {
				Assert.IsTrue(jsonDocument.RootElement.GetProperty("AllowQuietHours").GetBoolean());
			}
		}

		[TestMethod]
		public void Read_DateTStamp_OnlyChanged_ADeliveryReplacesItsRow() {
			using Rig rig=new Rig();
			CommText commTextOld=rig.Comm.AddText(rig.Contact.ContactNum,"Inbound","Is Saturday open?",rig.Comm.ServerNow.AddHours(-1),"Received");
			CommTextList commTextListFirst=rig.Client.ListTexts(rig.Contact.ContactNum,null);
			Assert.AreEqual(1,commTextListFirst.Items.Count);
			rig.Comm.ServerNow=rig.Comm.ServerNow.AddMinutes(1);
			CommText commTextSent=rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body="Yes, 8 to noon." },"draft-key-8").Text;
			rig.Comm.ServerNow=rig.Comm.ServerNow.AddMinutes(1);
			rig.Comm.SetTextState(commTextSent.TextNum,"Delivered",rig.Comm.ServerNow);
			CommTextList commTextListChanged=rig.Client.ListTexts(rig.Contact.ContactNum,null,commTextListFirst.ServerDateTime.AddSeconds(1));
			Assert.AreEqual(1,commTextListChanged.Items.Count,"Only what changed since the last answer's ServerDateTime.");
			StringAssert.Contains(rig.Server.GetRequests().Last().PathAndQuery,"DateTStamp=");
			List<CommText> listMerged=CrmTextMerge.Merge(new[] { commTextOld,commTextSent },commTextListChanged.Items);
			Assert.AreEqual("Delivered",listMerged.Single(x => x.TextNum==commTextSent.TextNum).State);
			Assert.AreEqual(2,listMerged.Count);
		}

		[TestMethod]
		public void RecentlyClosed_TextedThemAt_FromGetCommText() {
			using Rig rig=new Rig();
			CommInboxItem commInboxItem=rig.Comm.AddInboxItem(rig.Contact.ContactNum,"InboundText",rig.Comm.ServerNow.AddMinutes(-20));
			CommText commText=rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body="We are open Saturday." },"draft-key-9").Text;
			CommInboxItem commInboxItemClosed=rig.Comm.GetItem(commInboxItem.InboxItemNum);
			long? textNum=CrmClosedWords.GetClosingTextNum(commInboxItemClosed);
			Assert.AreEqual(commText.TextNum,textNum);
			CommText commTextRead=rig.Client.GetText(textNum!.Value);
			Assert.AreEqual("Closed automatically: jordan texted them at "+CommFormat.TimeText(commText.DateTime,_timeZoneInfo),
				CrmClosedWords.How(commInboxItemClosed,rig.Contact,null,_timeZoneInfo,commTextRead,x => x==UserNum ? "jordan" : ""));
		}

		[TestMethod]
		public void AskedNotToBeTexted_RecordsTheOptOut_TheCheckThenSaysStop() {
			using Rig rig=new Rig();
			CommOptOutRecorded commOptOut=rig.Client.RecordTextOptOut(rig.Contact.Phone!,"asked at the front desk");
			Assert.AreEqual("Text",commOptOut.Channel);
			Assert.AreEqual("OptedOut",commOptOut.State);
			Assert.AreEqual("asked at the front desk",rig.Comm.GetOptOutsStored().Single().Note);
			Assert.AreEqual("opted_out",rig.Client.CheckTextable(rig.Contact.ContactNum,null).Code);
			CommOptOutStatus commOptOutStatus=rig.Client.GetOptOutStatus(rig.Contact.Phone!);
			Assert.AreEqual("OptedOut",commOptOutStatus.State);
			Assert.IsNotNull(commOptOutStatus.DateTimeChanged);
			StringAssert.StartsWith(CommFormat.TextStopTip(commOptOutStatus.DateTimeChanged,_timeZoneInfo),"They replied STOP on ");
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.RecordTextOptOut(rig.Contact.Phone!,new string('x',256)),"How they asked: 255 characters.");
		}

		[TestMethod]
		public void AskedNotToBeTexted_TheAnswerSaysWhatBecameOfTheText() {
			using Rig rig=new Rig();
			Assert.IsNull(rig.Client.RecordTextOptOut(rig.Contact.Phone!,"").OptOutText,"An API that does not say.");
			rig.Comm.OptOutTextNext=new CommOptOutRecordedOptOutText { State="Failed",Reason="ProviderUnavailable",TextNum=77 };
			CommOptOutRecorded commOptOutRecorded=rig.Client.RecordTextOptOut(rig.Contact.Phone!,"");
			Assert.AreEqual("OptedOut",commOptOutRecorded.State);
			Assert.AreEqual("Texts are off for this patient. The text that confirms it was not sent: the text service could not be reached.",OptOutTexts.GetMessage(commOptOutRecorded.OptOutText!.State,commOptOutRecorded.OptOutText.Reason));
		}

		[TestMethod]
		public void Pictures_ReadAsImage_AnotherTypeRefusedAsAWhole() {
			using Rig rig=new Rig();
			CommText commText=rig.Comm.AddText(rig.Contact.ContactNum,"Inbound","My insurance card",rig.Comm.ServerNow,"Received");
			commText.Media=new List<CommTextMediaItem> { new CommTextMediaItem { MediaIndex=1,ContentType="image/png" } };
			rig.Comm.PictureBytes=new byte[] { 0x89,0x50,0x4E,0x47,1,2,3 };
			ApiMedia apiMedia=rig.Client.GetTextMedia(commText.TextNum,1);
			Assert.AreEqual("image/png",apiMedia.MediaType);
			CollectionAssert.AreEqual(rig.Comm.PictureBytes,apiMedia.Bytes);
			rig.Comm.PictureMediaType="image/svg+xml";
			Assert.ThrowsExactly<ApiException>(() => rig.Client.GetTextMedia(commText.TextNum,1),"An image type not on the list is refused.");
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.GetTextMedia(commText.TextNum,2));
			Assert.AreEqual(CommClient.MessagePictureGone,apiException.Message);
		}

		[TestMethod]
		public void Templates_ListedAndFilledForTheChart_NeverWithSampleValues() {
			using Rig rig=new Rig();
			List<WorkflowTemplate> listTemplates=rig.Client.ListTextTemplates();
			StringAssert.Contains(rig.Server.GetRequests().Last().PathAndQuery,"Channel=Text");
			WorkflowTemplate workflowTemplate=CrmTextTemplates.ForTexts(listTemplates).First();
			WorkflowTemplatePreview workflowTemplatePreview=rig.Client.FillTemplate(workflowTemplate.TemplateNum,501);
			Assert.IsFalse(workflowTemplatePreview.Body.Contains("{PatientFirstName}"));
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.FillTemplate(workflowTemplate.TemplateNum,0),"Sample values never go into a real text.");
		}

		[TestMethod]
		public void WithoutTextMessageSend_403_InDisplayNames() {
			using Rig rig=new Rig();
			rig.Comm.SetPermissions(UserNum,"CommContacts","TextMessageView");
			ApiForbiddenException apiForbiddenException=Assert.ThrowsExactly<ApiForbiddenException>(() =>
				rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words },"draft-key-10"));
			Assert.IsFalse(apiForbiddenException.Message.Contains("TextMessageSend"),"Display names, not enum names: "+apiForbiddenException.Message);
			Assert.AreEqual(apiForbiddenException.Message,CrmTextSendResult.FromException(apiForbiddenException).Message);
			Assert.AreEqual(0,rig.Comm.GetTextsStored().Count);
			rig.Comm.SetPermissions(UserNum,"CommContacts","TextMessageSend");
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.ListTexts(rig.Contact.ContactNum,null),"Texts are hidden without Text Message View.");
		}

		[TestMethod]
		public void NothingOfATextInTheLog() {
			using Rig rig=new Rig();
			rig.Comm.TextRefuseCode="opted_out";
			Assert.ThrowsExactly<ApiException>(() => rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words },"draft-key-11",
				new byte[] { 0xFF,0xD8,0xFF,0xD9 }));
			rig.Comm.TextRefuseCode=null;
			rig.Client.SendText(new CommTextSend { ContactNum=rig.Contact.ContactNum,Body=Words },"draft-key-12");
			rig.Comm.SetPermissions(UserNum);
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.ListTexts(rig.Contact.ContactNum,null));
			string log=string.Join("\n",rig.ListLog);
			Assert.IsFalse(log.Contains("cleaning") || log.Contains("555") || log.Contains("Synthetic detail") || log.Contains("Bearer"),"The log: "+log);
		}
	}
}
