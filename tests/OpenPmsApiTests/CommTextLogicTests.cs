// CRM-2: the logic of texts without a window or a server (docs/specs/crm.md, 14.15): the counter, the band for each check code and permission, the
// draft's key, every row of the send's answers, the History's conversations, the picture made ready, the quiet hours across midnight, Recently
// closed's "texted them at", the templates. Synthetic data only: 555-01xx numbers, fictional people.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CommTextLogicTests {
		private static readonly DateTimeOffset _now=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.FromHours(-8));
		private static readonly TimeZoneInfo _timeZoneInfo=CommFormat.ResolveTimeZone("America/Los_Angeles",null);

		#region The counter
		[TestMethod]
		public void Length_PlainEnglish_160IsOneText_161IsAPictureMessage() {
			CommTextCount commTextCount=CommTextLength.Count(new string('a',160),false);
			Assert.AreEqual(CommTextKind.OneText,commTextCount.Kind);
			Assert.AreEqual("160 of 160: one text",commTextCount.Words);
			commTextCount=CommTextLength.Count(new string('a',161),false);
			Assert.AreEqual(CommTextKind.PictureMessage,commTextCount.Kind);
			Assert.IsTrue(commTextCount.Words.EndsWith("characters: goes as one picture message (MMS)",StringComparison.Ordinal),commTextCount.Words);
		}

		[TestMethod]
		public void Length_TwoCharacterSign_AtTheEdge() {
			Assert.AreEqual(CommTextKind.OneText,CommTextLength.Count(new string('a',158)+"€",false).Kind,"158 + 2 = 160 units.");
			CommTextCount commTextCount=CommTextLength.Count(new string('a',159)+"€",false);
			Assert.AreEqual(161,commTextCount.Units);
			Assert.AreEqual(CommTextKind.PictureMessage,commTextCount.Kind);
		}

		[TestMethod]
		public void Length_CyrillicOrAccented_Makes70() {
			CommTextCount commTextCount=CommTextLength.Count("Привет",false);
			Assert.AreEqual("6 of 70: one text (it has characters outside the basic set)",commTextCount.Words);
			Assert.AreEqual(CommTextKind.PictureMessage,CommTextLength.Count(new string('a',70)+"ł",false).Kind,"71 code points outside the basic set.");
			Assert.AreEqual(CommTextKind.OneText,CommTextLength.Count(new string('a',69)+"ł",false).Kind);
		}

		[TestMethod]
		public void Length_Emoji_OneCodePoint_OutsideTheBasicSet() {
			CommTextCount commTextCount=CommTextLength.Count("See you \U0001F600",false);
			Assert.AreEqual(9,commTextCount.CodePoints);
			Assert.IsFalse(commTextCount.IsGsm);
			Assert.AreEqual("9 of 70: one text (it has characters outside the basic set)",commTextCount.Words);
		}

		[TestMethod]
		public void Length_CombiningAccent_ComposedByNfc() {
			CommTextCount commTextCount=CommTextLength.Count("José",false);
			Assert.AreEqual("José",commTextCount.Composed);
			Assert.AreEqual(4,commTextCount.CodePoints);
			Assert.IsTrue(commTextCount.IsGsm,"é is in the GSM alphabet once composed.");
		}

		[TestMethod]
		public void Length_2048And2049CodePoints() {
			Assert.AreEqual(CommTextKind.PictureMessage,CommTextLength.Count(new string('a',2048),false).Kind);
			CommTextCount commTextCount=CommTextLength.Count(new string('a',2049),false);
			Assert.AreEqual(CommTextKind.TooLong,commTextCount.Kind);
			Assert.IsTrue(commTextCount.IsProblem);
			StringAssert.StartsWith(commTextCount.Words,"Too long: ");
		}

		[TestMethod]
		public void Length_ControlCharactersRefused_LineBreaksKept() {
			CommTextCount commTextCount=CommTextLength.Count("Hi\tthere",false);
			Assert.AreEqual(CommTextKind.BadCharacters,commTextCount.Kind);
			Assert.AreEqual(CommTextLength.MessageBadCharacters,commTextCount.Words);
			commTextCount=CommTextLength.Count("Hi\r\nthere",false);
			Assert.AreEqual("Hi\nthere",commTextCount.Composed);
			Assert.AreEqual(CommTextKind.OneText,commTextCount.Kind);
		}

		[TestMethod]
		public void Length_WithAPicture_AlwaysAPictureMessage() {
			Assert.AreEqual("Goes as a picture message (MMS)",CommTextLength.Count("Here it is",true).Words);
			Assert.AreEqual("",CommTextLength.Count("",false).Words);
		}
		#endregion The counter

		#region The band
		private static CrmTextBandInput Input(string? code=null,bool canSend=true,bool canCheck=true) {
			return new CrmTextBandInput { CanSend=canSend,CanCheck=canCheck,Check=code==null ? new CommSendCheck { Allowed=true } : new CommSendCheck { Allowed=false,Code=code },
				QuietHours="8:00 PM to 8:00 AM" };
		}

		[TestMethod]
		public void Band_EachCheckCode() {
			Assert.AreEqual(CrmTextBandKind.Box,CrmTextBand.Decide(Input()).Kind);
			foreach(string code in new[] { "opted_out","no_text_consent","not_textable","sending_disabled","not_on_test_allowlist" }) {
				CrmTextBandState crmTextBandState=CrmTextBand.Decide(Input(code));
				Assert.AreEqual(CrmTextBandKind.Reason,crmTextBandState.Kind,code);
				Assert.AreEqual(CommFormat.TextReason(code),crmTextBandState.Reason);
				Assert.IsTrue(crmTextBandState.IsBoxReadOnly);
				Assert.IsFalse(crmTextBandState.IsSendAllowed);
			}
			StringAssert.Contains(CommFormat.TextReason("sending_disabled",hasTextService:true),"Workflow Setup","The send switch says who can turn it on (14.18, answer 6).");
			CrmTextBandInput crmTextBandInputChart=Input("no_text_consent");
			crmTextBandInputChart.HasChart=true;
			Assert.IsTrue(CrmTextBand.Decide(crmTextBandInputChart).IsOpenChartShown,"Open chart beside Text OK's reason.");
			CrmTextBandState crmTextBandStateLimit=CrmTextBand.Decide(Input("daily_limit"));
			Assert.AreEqual(CrmTextBandKind.Box,crmTextBandStateLimit.Kind);
			Assert.IsFalse(crmTextBandStateLimit.IsSendAllowed);
			Assert.AreEqual(CommFormat.TextDailyLimit,crmTextBandStateLimit.Message);
			CrmTextBandState crmTextBandStateUnknown=CrmTextBand.Decide(Input("consent_unknown"));
			Assert.AreEqual(CommFormat.TextConsentUnknown,crmTextBandStateUnknown.Message);
			Assert.AreEqual("The OpenPMS API says a text cannot go now (something_new).",CrmTextBand.Decide(Input("something_new")).Message);
		}

		[TestMethod]
		public void Band_QuietHours_LineAndSendAnyway() {
			CrmTextBandInput crmTextBandInput=Input();
			crmTextBandInput.Check=new CommSendCheck { Allowed=true,NeedsQuietHoursConfirmation=true,Code="quiet_hours" };
			CrmTextBandState crmTextBandState=CrmTextBand.Decide(crmTextBandInput);
			Assert.IsTrue(crmTextBandState.IsQuiet);
			Assert.AreEqual("Quiet hours (8:00 PM to 8:00 AM): the practice's automatic texts are held until they end. Send anyway to send this one now.",
				crmTextBandState.QuietLine);
			crmTextBandInput.QuietHours="";
			StringAssert.StartsWith(CrmTextBand.Decide(crmTextBandInput).QuietLine,"Quiet hours: ");
		}

		[TestMethod]
		public void Band_Permissions_NotServed_NoCallerId() {
			Assert.AreEqual(CrmTextBandKind.Absent,CrmTextBand.Decide(Input(canSend:false)).Kind,"No Text Message Send, or sendCommText not served: no band.");
			CrmTextBandInput crmTextBandInputNoView=Input(canCheck:false);
			crmTextBandInputNoView.Check=null;
			CrmTextBandState crmTextBandState=CrmTextBand.Decide(crmTextBandInputNoView);
			Assert.AreEqual(CrmTextBandKind.Box,crmTextBandState.Kind,"Send without View: the box, the API's refusal at the send says why.");
			Assert.IsTrue(crmTextBandState.IsSendAllowed);
			CrmTextBandInput crmTextBandInputNoCallerId=Input();
			crmTextBandInputNoCallerId.IsNoCallerId=true;
			Assert.AreEqual(CrmTextBandKind.Absent,CrmTextBand.Decide(crmTextBandInputNoCallerId).Kind);
		}

		[TestMethod]
		public void Band_ApiDown_AndEnded() {
			CrmTextBandInput crmTextBandInput=Input();
			crmTextBandInput.IsApiAnswering=false;
			CrmTextBandState crmTextBandState=CrmTextBand.Decide(crmTextBandInput);
			Assert.AreEqual(CrmTextBandKind.Box,crmTextBandState.Kind);
			Assert.IsFalse(crmTextBandState.IsSendAllowed);
			Assert.IsFalse(crmTextBandState.IsWriteAllowed);
			Assert.IsFalse(crmTextBandState.IsBoxReadOnly,"The words are kept and can be changed.");
			Assert.AreEqual(CrmTextBand.MessageApiDown,crmTextBandState.Message);
			crmTextBandInput.State=CrmState.Ended;
			crmTextBandState=CrmTextBand.Decide(crmTextBandInput);
			Assert.IsTrue(crmTextBandState.IsBoxReadOnly);
			Assert.IsFalse(crmTextBandState.IsSendAllowed);
			Assert.AreEqual(ApiSession.MessageEnded,crmTextBandState.Message);
		}

		[TestMethod]
		public void Band_FewLeftToday() {
			CrmTextBandInput crmTextBandInput=Input();
			crmTextBandInput.Check=new CommSendCheck { Allowed=true,RemainingToday=5 };
			Assert.AreEqual("5 texts left today.",CrmTextBand.Decide(crmTextBandInput).Message);
			crmTextBandInput.Check=new CommSendCheck { Allowed=true,RemainingToday=11 };
			Assert.AreEqual("",CrmTextBand.Decide(crmTextBandInput).Message);
		}

		[TestMethod]
		public void Band_RefusedAtSend_ShowsTheReasonUntilTheCheckChanges() {
			CrmTextBandInput crmTextBandInput=Input();
			crmTextBandInput.CodeRefusedAtSend="opted_out";
			Assert.AreEqual(CrmTextBandKind.Reason,CrmTextBand.Decide(crmTextBandInput).Kind);
		}
		///<summary>A server without a text service answers with the same code as the send switch: staff were sent to a switch that was on.</summary>
		[TestMethod]
		public void Band_NoTextService_SaysSo_NotThatTextingIsTurnedOff() {
			CommLine commLineCalls=new CommLine { LineNum=1,CanCall=true,CanText=false };
			CommLine commLineTexts=new CommLine { LineNum=2,CanCall=true,CanText=true };
			CrmTextBandInput crmTextBandInput=Input("sending_disabled");
			string Reason(List<CommLine>? listLines) {
				crmTextBandInput.HasTextService=CommFormat.HasTextService(listLines);
				return CrmTextBand.Decide(crmTextBandInput).Reason;
			}
			Assert.AreEqual("No text service is set up on the server, so no texts can be sent.",Reason(new List<CommLine> { commLineCalls }));
			Assert.AreEqual("No text service is set up on the server, so no texts can be sent.",Reason(new List<CommLine>()));
			StringAssert.StartsWith(Reason(new List<CommLine> { commLineCalls,commLineTexts }),"Texting is turned off for the practice");
			Assert.AreEqual("No texts can be sent now: the server has no text service, or texting is turned off in Manage, Workflow, Settings.",Reason(null),"The lines are not known: true of both.");
			//The refusal of a send brings the server's own title, which goes before the lines.
			crmTextBandInput=Input();
			crmTextBandInput.CodeRefusedAtSend="sending_disabled";
			crmTextBandInput.TitleRefusedAtSend="No text service is set up on the server";
			Assert.AreEqual("No text service is set up on the server.",Reason(new List<CommLine> { commLineTexts }));
			//A title of one refusal is not put to another one's code.
			crmTextBandInput=Input("sending_disabled");
			crmTextBandInput.TitleRefusedAtSend="Something else";
			StringAssert.StartsWith(Reason(new List<CommLine> { commLineTexts }),"Texting is turned off for the practice");
		}

		[TestMethod]
		[DataRow("No text service is set up on the server",null,"Not sent: No text service is set up on the server.")]
		[DataRow("No text service is set up on the server",true,"Not sent: No text service is set up on the server.")]
		[DataRow("Texting is turned off",false,"Not sent: No text service is set up on the server, so no texts can be sent.")]
		[DataRow("Texting is turned off",null,"Not sent: No texts can be sent now: the server has no text service, or texting is turned off in Manage, Workflow, Settings.")]
		[DataRow("Texting is turned off",true,"Not sent: "+CommFormat.TextSwitchOff)]
		public void Send_Refused_SendingDisabled_SaysWhichOfTheTwo(string title,bool? hasTextService,string expected) {
			CrmTextSendOutcome crmTextSendOutcome=CrmTextSendResult.FromException(new ApiException("sendCommText",409,"sending_disabled","",title),hasTextService);
			Assert.AreEqual(expected,crmTextSendOutcome.Message);
			Assert.AreEqual(title,crmTextSendOutcome.ReasonTitle);
		}
		#endregion The band

		#region The draft and the send's answers
		[TestMethod]
		public void Draft_Key_KeptThroughALostAnswer_RenewedAfterEachSettledAnswer() {
			int count=0;
			CrmTextDraft crmTextDraft=new CrmTextDraft(() => "k"+(++count));
			Assert.AreEqual("",crmTextDraft.Key);
			crmTextDraft.SetWords("H");
			Assert.AreEqual("k1",crmTextDraft.Key,"Made when the box is first typed in.");
			crmTextDraft.SetWords("Hi");
			Assert.AreEqual("k1",crmTextDraft.Key);
			crmTextDraft.Apply(CrmTextSendResult.FromException(new ApiUnavailableException("sendCommText","not answering")));
			Assert.AreEqual("k1",crmTextDraft.Key,"A lost answer keeps the key: sent again, it cannot send twice.");
			Assert.AreEqual("Hi",crmTextDraft.Words);
			crmTextDraft.Apply(CrmTextSendResult.FromAnswer(new CommTextSendAnswer(Text(1,"Failed"),false),_timeZoneInfo));
			Assert.AreEqual("k2",crmTextDraft.Key,"Failed: words kept, a new key.");
			Assert.AreEqual("Hi",crmTextDraft.Words);
			crmTextDraft.Apply(CrmTextSendResult.FromException(new ApiException("sendCommText",409,"opted_out","","STOP")));
			Assert.AreEqual("k2",crmTextDraft.Key,"A refusal keeps the key until the words change.");
			crmTextDraft.SetWords("Hi again");
			Assert.AreEqual("k3",crmTextDraft.Key);
			crmTextDraft.Apply(CrmTextSendResult.FromAnswer(new CommTextSendAnswer(Text(2,"Sent"),false),_timeZoneInfo));
			Assert.AreEqual("",crmTextDraft.Words);
			Assert.AreEqual("",crmTextDraft.Key,"Sent: the box cleared; the next typing makes a new key.");
			crmTextDraft.SetWords("x");
			Assert.AreEqual("k4",crmTextDraft.Key);
			crmTextDraft.SetWords("");
			Assert.AreEqual("",crmTextDraft.Key,"Emptied: a new key next time.");
		}

		[TestMethod]
		public void Draft_Picture_ALaterChoiceOrRemoveDropsWhatAnEarlierOneFinishes() {
			CrmTextDraft crmTextDraft=new CrmTextDraft();
			int versionFirst=crmTextDraft.BeginPicture();
			int versionSecond=crmTextDraft.BeginPicture();
			Assert.IsFalse(crmTextDraft.EndPicture(versionFirst,new byte[] { 1 }));
			Assert.IsNull(crmTextDraft.Picture);
			Assert.IsTrue(crmTextDraft.IsPicturePreparing);
			Assert.IsTrue(crmTextDraft.EndPicture(versionSecond,new byte[] { 2 }));
			Assert.AreEqual(2,crmTextDraft.Picture![0]);
			int versionThird=crmTextDraft.BeginPicture();
			crmTextDraft.RemovePicture();
			Assert.IsFalse(crmTextDraft.EndPicture(versionThird,new byte[] { 3 }));
			Assert.IsNull(crmTextDraft.Picture);
		}

		private static CommText Text(long textNum,string state,string direction="Outbound",DateTimeOffset? dateTime=null) {
			return new CommText { TextNum=textNum,ContactNum=1,Direction=direction,Channel="Sms",Phone="+15555550101",Body="Hi, this is the office.",State=state,
				DateTime=dateTime??_now,SentBy=direction=="Outbound" ? "Staff" : null,SentByUserNum=direction=="Outbound" ? 7 : (long?)null,
				ErrorCode=state=="Failed" ? "invalid_destination" : null };
		}

		[TestMethod]
		public void SendResult_EveryRow() {
			CrmTextSendOutcome crmTextSendOutcome=CrmTextSendResult.FromAnswer(new CommTextSendAnswer(Text(1,"Sent"),false),_timeZoneInfo);
			Assert.IsTrue(crmTextSendOutcome.IsCleared);
			Assert.AreEqual("Sent at "+CommFormat.TimeText(_now,_timeZoneInfo)+".",crmTextSendOutcome.Message);
			Assert.IsTrue(CrmTextSendResult.FromAnswer(new CommTextSendAnswer(Text(1,"Delivered"),false),_timeZoneInfo).IsCleared);
			Assert.AreEqual(CrmTextSendResult.MessageReplayed,CrmTextSendResult.FromAnswer(new CommTextSendAnswer(Text(1,"Sent"),true),_timeZoneInfo).Message);
			crmTextSendOutcome=CrmTextSendResult.FromAnswer(new CommTextSendAnswer(Text(1,"Unknown"),false),_timeZoneInfo);
			Assert.IsTrue(crmTextSendOutcome.IsCleared);
			Assert.AreEqual(CrmTextSendResult.MessageUnknown,crmTextSendOutcome.Message);
			crmTextSendOutcome=CrmTextSendResult.FromAnswer(new CommTextSendAnswer(Text(1,"Failed"),false),_timeZoneInfo);
			Assert.IsFalse(crmTextSendOutcome.IsCleared);
			Assert.IsTrue(crmTextSendOutcome.IsNewKey);
			Assert.AreEqual("Not sent: this number cannot take texts.",crmTextSendOutcome.Message);
			crmTextSendOutcome=CrmTextSendResult.FromException(new ApiException("sendCommText",409,"quiet_hours","","Quiet"));
			Assert.IsTrue(crmTextSendOutcome.IsQuiet);
			Assert.IsFalse(crmTextSendOutcome.IsCleared);
			foreach((int status,string code) in new[] { (409,"opted_out"),(409,"no_text_consent"),(409,"not_on_test_allowlist"),(409,"sending_disabled"),
				(422,"not_textable") })
			{
				crmTextSendOutcome=CrmTextSendResult.FromException(new ApiException("sendCommText",status,code,"","Texting is turned off"));
				Assert.AreEqual(code,crmTextSendOutcome.ReasonCode);
				Assert.IsTrue(crmTextSendOutcome.IsPictureDropped);
				Assert.AreEqual("Not sent: "+CommFormat.TextReason(code),crmTextSendOutcome.Message);
			}
			Assert.AreEqual("Not sent: the practice has sent the most texts it sends in a day.",
				CrmTextSendResult.FromException(new ApiException("sendCommText",429,"daily_limit","","limit")).Message);
			Assert.AreEqual("Not sent: the STOP list or the chart's Text OK cannot be checked right now. Try again in a few minutes.",
				CrmTextSendResult.FromException(new ApiException("sendCommText",503,"consent_unknown","","unknown")).Message);
			//A 400 with the field's message is checked against the fake API (CommTextClientTests); without field errors, the problem's title.
			Assert.AreEqual("Not sent: The request is invalid.",
				CrmTextSendResult.FromException(new ApiException("sendCommText",400,"validation_failed","","The request is invalid.")).Message);
			crmTextSendOutcome=CrmTextSendResult.FromException(new ApiUnavailableException("sendCommText","not answering"));
			Assert.IsTrue(crmTextSendOutcome.IsNoAnswer);
			Assert.AreEqual(CrmTextSendResult.MessageNoAnswer,crmTextSendOutcome.Message);
			Assert.AreEqual("Not authorized for Text Message Send.",
				CrmTextSendResult.FromException(new ApiForbiddenException("sendCommText","not_granted","","Not authorized for Text Message Send.")).Message);
			Assert.IsTrue(CrmTextSendResult.FromException(new ApiException("sendCommText",401,"session_ended","",ApiSession.MessageEnded)).IsEnded);
		}
		#endregion The draft and the send's answers

		#region The History's conversations
		private static CommTimelineEntry TextEntry(CommText commText) {
			return new CommTimelineEntry { Kind="Text",Resource="/comm/texts/"+commText.TextNum,Key=commText.TextNum,DateTime=commText.DateTime,
				Direction=commText.Direction,Summary=commText.Body };
		}

		private static string Name(long userNum) {
			return userNum==7 ? "jordan" : "";
		}

		[TestMethod]
		public void Rows_FourHourRule_ACallBetweenMakesTwoConversations_OldestFirstWithin() {
			CommText commText1=Text(1,"Received","Inbound",_now.AddHours(-30));
			CommText commText2=Text(2,"Delivered","Outbound",_now.AddHours(-29));
			CommText commText3=Text(3,"Received","Inbound",_now.AddHours(-2));
			CommText commText4=Text(4,"Sent","Outbound",_now.AddHours(-1));
			commText2.DateTimeDelivered=_now.AddHours(-29).AddMinutes(1);
			List<CommTimelineEntry> listEntries=new List<CommTimelineEntry> { TextEntry(commText4),TextEntry(commText3),
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/9",Key=9,DateTime=_now.AddHours(-3),Direction="Inbound",Summary="Missed call, 0:12" },
				TextEntry(commText2),TextEntry(commText1) };
			List<CommTimelineRow> listRows=CrmTextRows.Build(listEntries,new[] { commText1,commText2,commText3,commText4 },_timeZoneInfo,Name,_now);
			Assert.AreEqual(7,listRows.Count,string.Join(" | ",listRows.Select(x => x.What+": "+x.Text)));
			Assert.IsTrue(listRows[0].IsConversationHead);
			Assert.AreEqual("2 texts",listRows[0].Text);
			Assert.AreEqual(3,listRows[1].TextMessage!.TextNum,"Oldest first within the conversation.");
			Assert.AreEqual(4,listRows[2].TextMessage!.TextNum);
			Assert.AreEqual("Call in",listRows[3].What);
			Assert.IsTrue(listRows[4].IsConversationHead);
			Assert.AreEqual(1,listRows[5].TextMessage!.TextNum);
			StringAssert.StartsWith(listRows[5].Text,"Them: ");
			StringAssert.StartsWith(listRows[6].Text,"jordan: ");
			StringAssert.Contains(listRows[6].Text,"\nDelivered "+CommFormat.TimeText(commText2.DateTimeDelivered!.Value,_timeZoneInfo));
			//Four hours or more apart: two conversations.
			CommText commTextFar=Text(5,"Received","Inbound",_now.AddHours(-5));
			listRows=CrmTextRows.Build(new List<CommTimelineEntry> { TextEntry(commText4),TextEntry(commTextFar) },new[] { commText4,commTextFar },_timeZoneInfo,Name,_now);
			Assert.AreEqual(2,listRows.Count,"Two conversations of one text each: no head rows.");
		}

		[TestMethod]
		public void Rows_ASendNotYetOnTheTimeline_PlacedByItsTime_NotesUnderTheirText() {
			CommText commTextSent=Text(9,"Sending","Outbound",_now.AddSeconds(-20));
			CommText commTextIn=Text(8,"Received","Inbound",_now.AddMinutes(-10));
			CommTimelineEntry commTimelineEntryIn=TextEntry(commTextIn);
			commTimelineEntryIn.Notes=new List<CommNote> { new CommNote { NoteNum=4,ContactNum=1,AuthorUserNum=7,Body="Asked about Saturday.",DateTimeCreated=_now } };
			List<CommTimelineEntry> listEntries=new List<CommTimelineEntry> { commTimelineEntryIn,
				new CommTimelineEntry { Kind="Note",Resource="/comm/notes/2",Key=2,DateTime=_now.AddDays(-1),UserNum=7,Summary="Called about a cleaning." } };
			List<CommTimelineRow> listRows=CrmTextRows.Build(listEntries,new[] { commTextIn,commTextSent },_timeZoneInfo,Name,_now);
			Assert.IsTrue(listRows[0].IsConversationHead);
			Assert.AreEqual(8,listRows[1].TextMessage!.TextNum);
			Assert.IsTrue(listRows[2].IsNote,"The note under its text.");
			Assert.AreEqual(9,listRows[3].TextMessage!.TextNum,"The send not yet on the timeline, by its time.");
			StringAssert.Contains(listRows[3].Text,"Sending...");
			Assert.AreEqual("Text",listRows[3].Entry!.Kind,"An entry of its own, so Add note acts on it.");
			Assert.AreEqual(9,listRows[3].Entry!.Key);
			Assert.AreEqual("Note",listRows[4].What);
		}

		[TestMethod]
		public void Rows_Who_EachKind() {
			Func<long,string> funcName=Name;
			CommText commText=Text(1,"Received","Inbound");
			commText.Keyword="Stop";
			Assert.AreEqual("Them (STOP: no more texts)",CrmTextRows.Who(commText,funcName));
			commText.Keyword="Start";
			Assert.AreEqual("Them (START: texts again)",CrmTextRows.Who(commText,funcName));
			commText.Keyword="Help";
			Assert.AreEqual("Them (HELP)",CrmTextRows.Who(commText,funcName));
			commText=Text(2,"Sent");
			Assert.AreEqual("jordan",CrmTextRows.Who(commText,funcName));
			commText.SentBy="Workflow";
			commText.Purpose="AppointmentReminder";
			Assert.AreEqual("Automatic: Appointment reminder",CrmTextRows.Who(commText,funcName));
			commText.Purpose=null;
			Assert.AreEqual("Automatic",CrmTextRows.Who(commText,funcName));
			commText.SentBy="Other";
			Assert.AreEqual("Another program",CrmTextRows.Who(commText,funcName));
			commText.SentBy="Unverified";
			Assert.AreEqual("The practice (sender not confirmed yet)",CrmTextRows.Who(commText,funcName));
		}

		[TestMethod]
		public void Rows_States_AtTheirTimeEdges_WithTheServersClockAhead() {
			//The server's clock is five minutes ahead of the workstation's: serverNow is what the window passes.
			DateTimeOffset serverNow=_now.AddMinutes(5);
			CommText commText=Text(1,"Sending","Outbound",serverNow.AddSeconds(-119));
			Assert.AreEqual("Sending...",CrmTextRows.StateText(commText,_timeZoneInfo,serverNow));
			commText.DateTime=serverNow.AddSeconds(-120);
			Assert.AreEqual("The text service did not answer, so it may have gone.",CrmTextRows.StateText(commText,_timeZoneInfo,serverNow),"Then as Unknown.");
			commText.State="Unknown";
			commText.DateTime=serverNow.AddMinutes(-15).AddSeconds(1);
			Assert.AreEqual("The text service did not answer, so it may have gone.",CrmTextRows.StateText(commText,_timeZoneInfo,serverNow));
			commText.DateTime=serverNow.AddMinutes(-15);
			Assert.AreEqual("The text service never confirmed it: it probably did not go.",CrmTextRows.StateText(commText,_timeZoneInfo,serverNow));
			commText.State="Failed";
			commText.ErrorCode="no_connection";
			Assert.AreEqual("Not sent: the text service could not be reached",CrmTextRows.StateText(commText,_timeZoneInfo,serverNow));
			commText.ErrorCode="carrier_x";
			Assert.AreEqual("Not sent: the text service refused it (carrier_x)",CrmTextRows.StateText(commText,_timeZoneInfo,serverNow));
			commText.State="Sent";
			Assert.AreEqual("",CrmTextRows.StateText(commText,_timeZoneInfo,serverNow));
			commText.State="Received";
			Assert.AreEqual("",CrmTextRows.StateText(commText,_timeZoneInfo,serverNow));
		}

		[TestMethod]
		public void Rows_PictureMessage_PicturesAndNotListedYet() {
			CommText commText=Text(1,"Received","Inbound");
			commText.Channel="Mms";
			commText.Media=new List<CommTextMediaItem> { new CommTextMediaItem { MediaIndex=1,ContentType="image/jpeg" },
				new CommTextMediaItem { MediaIndex=2,ContentType="image/png" } };
			List<CommTimelineRow> listRows=CrmTextRows.Build(new List<CommTimelineEntry> { TextEntry(commText) },new[] { commText },_timeZoneInfo,Name,_now);
			StringAssert.Contains(listRows[0].Text,"\nPicture message. Picture 1, Picture 2");
			commText.Media=null;
			commText.HasPicture=true;
			listRows=CrmTextRows.Build(new List<CommTimelineEntry> { TextEntry(commText) },new[] { commText },_timeZoneInfo,Name,_now);
			StringAssert.Contains(listRows[0].Text,"Picture sent (the text service has not listed it yet)");
		}

		[TestMethod]
		public void Merge_AChangedTextReplacesItsRow_ANewOneIsAdded_FastReadEndsAfterTwoMinutes() {
			List<CommText> listMerged=CrmTextMerge.Merge(new[] { Text(1,"Sent",dateTime:_now.AddMinutes(-1)) },
				new[] { Text(1,"Delivered",dateTime:_now.AddMinutes(-1)),Text(2,"Received","Inbound",_now) });
			Assert.AreEqual(2,listMerged.Count);
			Assert.AreEqual(2,listMerged[0].TextNum,"Newest first.");
			Assert.AreEqual("Delivered",listMerged[1].State);
			Assert.IsTrue(CrmTextMerge.IsFastReadDue(_now,_now.AddSeconds(119),true));
			Assert.IsFalse(CrmTextMerge.IsFastReadDue(_now,_now.AddMinutes(2),true));
			Assert.IsFalse(CrmTextMerge.IsFastReadDue(_now,_now.AddSeconds(30),false));
			Assert.IsTrue(CrmTextRows.IsPending(Text(1,"Sent"),new long[0]),"Sent, not yet on the timeline.");
			Assert.IsFalse(CrmTextRows.IsPending(Text(1,"Sent"),new long[] { 1 }));
		}
		#endregion The History's conversations

		#region Quiet hours, Recently closed, templates
		[TestMethod]
		public void QuietHours_AcrossMidnight() {
			WorkflowCalendar workflowCalendar=new WorkflowCalendar { TimeZone="America/Los_Angeles",Channels=new List<string> { "Text" },
				QuietHours=new List<WorkflowQuietHours> { new WorkflowQuietHours { DayOfWeek="Saturday",Start="20:00",End="08:00" } } };
			//Saturday 2026-11-28 at 23:30 and Sunday 2026-11-29 at 06:00, the practice's time: both inside Saturday's period.
			DateTimeOffset dateTimeLate=new DateTimeOffset(2026,11,28,23,30,0,TimeSpan.FromHours(-8));
			DateTimeOffset dateTimeEarly=new DateTimeOffset(2026,11,29,6,0,0,TimeSpan.FromHours(-8));
			string expected=new DateTime(2026,1,1,20,0,0).ToString("t")+" to "+new DateTime(2026,1,1,8,0,0).ToString("t");
			Assert.AreEqual(expected,CrmQuietHours.Describe(workflowCalendar,dateTimeLate,_timeZoneInfo));
			Assert.AreEqual(expected,CrmQuietHours.Describe(workflowCalendar,dateTimeEarly,_timeZoneInfo));
			Assert.IsFalse(CrmQuietHours.TryParse("24:00",out _));
			Assert.AreEqual("",CrmQuietHours.Describe(null,dateTimeLate,_timeZoneInfo));
		}

		[TestMethod]
		public void RecentlyClosed_TextedThemAt_FromTheText() {
			CommInboxItem commInboxItem=new CommInboxItem { InboxItemNum=1,ContactNum=1,Reason="InboundText",IsOpen=false,Resolution="Responded",
				ClosedByResource="/comm/texts/42",DateTimeOpened=_now.AddHours(-2),DateTimeLastEvent=_now.AddHours(-2),DateTimeResolved=_now.AddMinutes(-5) };
			Assert.AreEqual(42,CrmClosedWords.GetClosingTextNum(commInboxItem));
			CommText commText=Text(42,"Delivered",dateTime:_now.AddMinutes(-30));
			string how=CrmClosedWords.How(commInboxItem,new CommContact(),null,_timeZoneInfo,commText,Name);
			Assert.AreEqual("Closed automatically: jordan texted them at "+CommFormat.TimeText(commText.DateTime,_timeZoneInfo),how);
			StringAssert.StartsWith(CrmClosedWords.How(commInboxItem,new CommContact(),null,_timeZoneInfo),"Closed automatically: staff texted them at ",
				"Without the text: the item's close time.");
			List<CrmClosedRow> listRows=CrmClosedWords.Build(new[] { new CommInboxRow { Contact=new CommContact { ContactNum=1,Phone="+15555550101" },
				Items=new List<CommInboxItem> { commInboxItem } } },_timeZoneInfo,Name,new Dictionary<long,CommCall>(),new Dictionary<long,CommText> { { 42,commText } });
			Assert.AreEqual(how,listRows[0].How);
		}

		[TestMethod]
		public void Templates_ForAContactWithoutAChart_OnlyThoseWithoutVariables() {
			WorkflowTemplate workflowTemplateVariables=new WorkflowTemplate { TemplateNum=1,Name="Running late",Channel="Text",Language="en",
				Body="Hi {PatientFirstName}, we are running 10 minutes late." };
			WorkflowTemplate workflowTemplatePlain=new WorkflowTemplate { TemplateNum=2,Name="Directions",Channel="Text",Language="en",
				Body="We are at 100 Example St, suite 2." };
			WorkflowTemplate workflowTemplateEmail=new WorkflowTemplate { TemplateNum=3,Name="Post-op",Channel="Email",Language="en",Body="Post-op" };
			Assert.IsFalse(CrmTextTemplates.CanUse(workflowTemplateVariables,null));
			Assert.IsTrue(CrmTextTemplates.CanUse(workflowTemplateVariables,501));
			Assert.IsTrue(CrmTextTemplates.CanUse(workflowTemplatePlain,null));
			List<WorkflowTemplate> listTemplates=CrmTextTemplates.ForTexts(new[] { workflowTemplateVariables,workflowTemplatePlain,workflowTemplateEmail });
			CollectionAssert.AreEqual(new long[] { 2,1 },listTemplates.Select(x => x.TemplateNum).ToList(),"Text templates, by name.");
			Assert.AreEqual("Template 9",CrmTextTemplates.Name(new WorkflowTemplate { TemplateNum=9 }));
		}
		#endregion Quiet hours, Recently closed, templates

		#region The picture
		///<summary>A synthetic photo: noise (so it does not compress away), with an orientation tag, a camera name and a GPS reference when asked.</summary>
		private static byte[] MakeJpeg(int width,int height,ushort? orientation,bool hasMetadata) {
			byte[] arrayPixels=new byte[width*height*3];
			new Random(12345).NextBytes(arrayPixels);
			BitmapSource bitmapSource=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr24,null,arrayPixels,width*3);
			BitmapMetadata? bitmapMetadata=null;
			if(orientation!=null || hasMetadata) {
				bitmapMetadata=new BitmapMetadata("jpg");
				if(orientation!=null) {
					bitmapMetadata.SetQuery("/app1/ifd/{ushort=274}",orientation.Value);
				}
				if(hasMetadata) {
					bitmapMetadata.SetQuery("/app1/ifd/{ushort=271}","ExampleCam");
					bitmapMetadata.SetQuery("/app1/ifd/gps/{ushort=1}","N");
				}
			}
			JpegBitmapEncoder jpegBitmapEncoder=new JpegBitmapEncoder { QualityLevel=95 };
			jpegBitmapEncoder.Frames.Add(BitmapFrame.Create(bitmapSource,null,bitmapMetadata,null));
			using MemoryStream memoryStream=new MemoryStream();
			jpegBitmapEncoder.Save(memoryStream);
			return memoryStream.ToArray();
		}

		private static BitmapFrame Decode(byte[] arrayJpeg) {
			return BitmapDecoder.Create(new MemoryStream(arrayJpeg),BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
		}

		[TestMethod]
		public void Picture_ALargePhoto_ScaledTo1600_TurnedAsTheCameraMeant_LocationRemoved() {
			byte[] arrayJpeg=MakeJpeg(2400,1200,6,true);
			CommTextPictureResult commTextPictureResult=CommTextPicture.FromBytes(arrayJpeg,10_000_000);
			Assert.AreEqual("",commTextPictureResult.Problem);
			Assert.AreEqual(800,commTextPictureResult.Width,"Orientation 6 turns it a quarter: 2400 by 1200 becomes 1200 by 2400, then 800 by 1600.");
			Assert.AreEqual(1600,commTextPictureResult.Height);
			BitmapFrame bitmapFrame=Decode(commTextPictureResult.Jpeg!);
			Assert.AreEqual(800,bitmapFrame.PixelWidth);
			BitmapMetadata? bitmapMetadata=bitmapFrame.Metadata as BitmapMetadata;
			object? make=null;
			object? gps=null;
			object? orientation=null;
			try {
				make=bitmapMetadata?.GetQuery("/app1/ifd/{ushort=271}");
				gps=bitmapMetadata?.GetQuery("/app1/ifd/gps/{ushort=1}");
				orientation=bitmapMetadata?.GetQuery("/app1/ifd/{ushort=274}");
			}
			catch(NotSupportedException) {
				//No metadata block at all: nothing kept.
			}
			Assert.IsNull(make,"The camera is not kept.");
			Assert.IsNull(gps,"Where it was taken is not kept.");
			Assert.IsNull(orientation,"The pixels are turned; no tag is left to turn them again.");
		}

		[TestMethod]
		public void Picture_QualityLoweredToFitTheLimit_ElseRefused() {
			byte[] arrayJpeg=MakeJpeg(1000,800,null,false);
			CommTextPictureResult commTextPictureResultBig=CommTextPicture.FromBytes(arrayJpeg,10_000_000);
			CommTextPictureResult commTextPictureResultSmall=CommTextPicture.FromBytes(arrayJpeg,commTextPictureResultBig.Jpeg!.Length*2/3);
			Assert.AreEqual("",commTextPictureResultSmall.Problem);
			Assert.IsTrue(commTextPictureResultSmall.Jpeg!.Length<=commTextPictureResultBig.Jpeg.Length*2/3);
			Assert.AreNotEqual("",CommTextPicture.FromBytes(arrayJpeg,0).Problem,"A line that takes no pictures.");
		}

		[TestMethod]
		public void Picture_NotAPicture_OrTooLarge_Refused() {
			CommTextPictureResult commTextPictureResult=CommTextPicture.FromBytes(System.Text.Encoding.UTF8.GetBytes("%PDF-1.7 not a picture"),900000);
			Assert.IsNull(commTextPictureResult.Jpeg);
			StringAssert.StartsWith(commTextPictureResult.Problem,"Open PMS cannot use this file as a picture");
			commTextPictureResult=CommTextPicture.FromBytes(new byte[CommTextPicture.MaxFileBytes+1],900000);
			Assert.IsNull(commTextPictureResult.Jpeg);
			StringAssert.Contains(commTextPictureResult.Problem,"50 MB");
			Assert.AreEqual("",CommTextPicture.CheckReceived("image/jpeg",MakeJpeg(40,30,null,false)));
			StringAssert.StartsWith(CommTextPicture.CheckReceived("image/tiff",new byte[] { 1 }),"Open PMS cannot show this picture (its type is image/tiff)");
			StringAssert.StartsWith(CommTextPicture.CheckReceived("image/png",new byte[] { 1,2,3 }),"Open PMS cannot show this picture");
		}
		#endregion The picture

		[TestMethod]
		public void Permissions_EachTextControl_NeedsItsPermissionAndOperation() {
			HashSet<string> hashSetAll=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			CrmPermissions crmPermissionsAll=new CrmPermissions(hashSetAll,x => true);
			Assert.IsTrue(crmPermissionsAll.CanSendText && crmPermissionsAll.CanSeeTexts && crmPermissionsAll.CanCheckText && crmPermissionsAll.CanSeeTextPictures
				&& crmPermissionsAll.CanRecordOptOut && crmPermissionsAll.CanReadLines && crmPermissionsAll.CanUseTemplates && crmPermissionsAll.CanReadText);
			CrmPermissions crmPermissionsViewOnly=new CrmPermissions(hashSetAll,x => x!=EnumPermType.TextMessageSend);
			Assert.IsFalse(crmPermissionsViewOnly.CanSendText,"View without Send: no band.");
			Assert.IsFalse(crmPermissionsViewOnly.CanRecordOptOut);
			Assert.IsTrue(crmPermissionsViewOnly.CanSeeTexts);
			CrmPermissions crmPermissionsSendOnly=new CrmPermissions(hashSetAll,x => x!=EnumPermType.TextMessageView);
			Assert.IsTrue(crmPermissionsSendOnly.CanSendText);
			Assert.IsFalse(crmPermissionsSendOnly.CanCheckText,"Send without View: the band without the check.");
			Assert.IsFalse(crmPermissionsSendOnly.CanSeeTexts);
			hashSetAll.Remove("sendCommText");
			Assert.IsFalse(new CrmPermissions(hashSetAll,x => true).CanSendText,"Not served: no band.");
		}
	}
}
