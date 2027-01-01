// CRM-2: the logic of texts in the CRM's windows (docs/specs/crm.md, section 14.13), out of the windows and tested without one: the counter
// (CommTextLength), the Send a text band's state (CrmTextBand), the draft and its Idempotency-Key (CrmTextDraft), a send's answer to the band's next
// state (CrmTextSendResult), the History's conversations (CrmTextRows), the quiet hours' words (CrmQuietHours), the templates (CrmTextTemplates) and
// the words of 14.4 to 14.6 (CommFormat). No window, no database, no static mutable state. The words, the number and the picture of a text are never
// logged (CLAUDE.md, "Patient data").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>sendCommText's answer: the text as recorded, and whether it replays the first attempt of the same draft (Idempotent-Replayed).</summary>
	public sealed class CommTextSendAnswer {
		public CommText Text { get; }
		public bool IsReplayed { get; }

		public CommTextSendAnswer(CommText commText,bool isReplayed) {
			Text=commText;
			IsReplayed=isReplayed;
		}
	}

	#region The counter (14.3.1)
	///<summary>Which a text will be, as phones count it.</summary>
	public enum CommTextKind {
		Empty,
		///<summary>One text: 160 characters of the GSM 7-bit alphabet, or 70 of any other.</summary>
		OneText,
		///<summary>Longer than one text, or with a picture: one picture message (MMS); never split into several texts.</summary>
		PictureMessage,
		///<summary>More than the API's 2048 characters.</summary>
		TooLong,
		///<summary>A control character other than a line break, which the API refuses.</summary>
		BadCharacters,
	}

	///<summary>The counter's reading of a draft.</summary>
	public sealed class CommTextCount {
		///<summary>The words as they are sent: NFC, line breaks as "\n".</summary>
		public string Composed { get; set; }="";
		///<summary>Unicode code points (the API's limit counts them).</summary>
		public int CodePoints { get; set; }
		///<summary>Whether every character is of the GSM 7-bit alphabet.</summary>
		public bool IsGsm { get; set; }
		///<summary>The length one text counts: GSM units (the two-character signs count two), or code points.</summary>
		public int Units { get; set; }
		public CommTextKind Kind { get; set; }
		///<summary>The counter's words ("38 of 160: one text").</summary>
		public string Words { get; set; }="";
		///<summary>Whether the words are a problem (Danger) and Send text is disabled.</summary>
		public bool IsProblem { get; set; }
	}

	///<summary>The counter (14.3.1): the words composed first (NFC, as phones show them), counted in code points against the API's 1 to 2048, and as
	///one text of 160 GSM 7-bit units or 70 of any other character, else one picture message. A guide: the API decides, and its answer's Channel is shown
	///afterwards.</summary>
	public static class CommTextLength {
		public const int MaxCodePoints=2048;
		public const int MaxGsmUnits=160;
		public const int MaxUnicodeUnits=70;
		public const string MessageBadCharacters="Remove the special characters from the text (only line breaks are allowed).";
		///<summary>The GSM 03.38 basic character set (one unit each), with the line feed and carriage return.</summary>
		private const string GsmBasic="@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà";
		///<summary>The GSM extension set: an escape and the sign, two units each.</summary>
		private const string GsmExtension="^{}\\[~]|€";

		///<summary>The words as sent: NFC, every line break as "\n", nothing else changed (no trimming inside).</summary>
		public static string Compose(string? text) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			string textNfc=text!.Normalize(NormalizationForm.FormC);
			return textNfc.Replace("\r\n","\n").Replace('\r','\n');
		}

		///<summary>Unicode code points (a surrogate pair is one).</summary>
		public static int CountCodePoints(string text) {
			int count=0;
			for(int i=0;i<text.Length;i++) {
				if(char.IsHighSurrogate(text[i]) && i+1<text.Length && char.IsLowSurrogate(text[i+1])) {
					i++;
				}
				count++;
			}
			return count;
		}

		///<summary>Whether the text has a control character other than a line break (the API refuses those).</summary>
		public static bool HasBadCharacters(string text) {
			return text.Any(x => char.IsControl(x) && x!='\n' && x!='\r');
		}

		///<summary>The GSM units of the text, or -1 when a character is outside the GSM 7-bit alphabet.</summary>
		public static int CountGsmUnits(string text) {
			int units=0;
			foreach(char c in text) {
				if(GsmBasic.IndexOf(c)>=0) {
					units++;
				}
				else if(GsmExtension.IndexOf(c)>=0) {
					units+=2;
				}
				else {
					return -1;
				}
			}
			return units;
		}

		///<summary>The counter for the box's text; hasPicture: a picture goes with it (then always a picture message).</summary>
		public static CommTextCount Count(string? text,bool hasPicture) {
			string composed=Compose(text);
			CommTextCount commTextCount=new CommTextCount { Composed=composed,CodePoints=CountCodePoints(composed) };
			int gsmUnits=CountGsmUnits(composed);
			commTextCount.IsGsm=gsmUnits>=0;
			commTextCount.Units=commTextCount.IsGsm ? gsmUnits : commTextCount.CodePoints;
			if(HasBadCharacters(composed)) {
				commTextCount.Kind=CommTextKind.BadCharacters;
				commTextCount.Words=MessageBadCharacters;
				commTextCount.IsProblem=true;
				return commTextCount;
			}
			if(commTextCount.CodePoints>MaxCodePoints) {
				commTextCount.Kind=CommTextKind.TooLong;
				commTextCount.Words="Too long: "+commTextCount.CodePoints.ToString("N0",CultureInfo.CurrentCulture)+" of "
					+MaxCodePoints.ToString("N0",CultureInfo.CurrentCulture)+" characters.";
				commTextCount.IsProblem=true;
				return commTextCount;
			}
			if(composed.Trim().Length==0) {
				commTextCount.Kind=CommTextKind.Empty;
				commTextCount.Words=hasPicture ? "Goes as a picture message (MMS); write the words too." : "";
				return commTextCount;
			}
			if(hasPicture) {
				commTextCount.Kind=CommTextKind.PictureMessage;
				commTextCount.Words="Goes as a picture message (MMS)";
				return commTextCount;
			}
			int max=commTextCount.IsGsm ? MaxGsmUnits : MaxUnicodeUnits;
			if(commTextCount.Units<=max) {
				commTextCount.Kind=CommTextKind.OneText;
				commTextCount.Words=commTextCount.Units.ToString(CultureInfo.CurrentCulture)+" of "+max.ToString(CultureInfo.CurrentCulture)+": one text"
					+(commTextCount.IsGsm ? "" : " (it has characters outside the basic set)");
				return commTextCount;
			}
			commTextCount.Kind=CommTextKind.PictureMessage;
			commTextCount.Words=commTextCount.CodePoints.ToString("N0",CultureInfo.CurrentCulture)+" characters: goes as one picture message (MMS)";
			return commTextCount;
		}
	}
	#endregion The counter

	#region The band (14.3, 14.4, 14.10, 14.11)
	public enum CrmTextBandKind {
		///<summary>No band: no Text Message Send, not served, or the contact for callers with no caller ID.</summary>
		Absent,
		///<summary>The box, its row and the hint.</summary>
		Box,
		///<summary>The reason a text cannot go, in place of the box (the words typed stay readable, to copy).</summary>
		Reason,
	}

	///<summary>What decides the band.</summary>
	public sealed class CrmTextBandInput {
		///<summary>Text Message Send and sendCommText served.</summary>
		public bool CanSend { get; set; }
		///<summary>Text Message View and checkCommTextable served: the check is asked.</summary>
		public bool CanCheck { get; set; }
		public bool IsNoCallerId { get; set; }
		public CrmState State { get; set; }=CrmState.Available;
		///<summary>API-RECONNECT: the words while Ended (CrmSession.MessageEnded): the time-out's or the early end's.</summary>
		public string MessageEnded { get; set; }=ApiSession.MessageEnded;
		public bool IsApiAnswering { get; set; }=true;
		///<summary>The last check's answer; null before the first, or without Text Message View.</summary>
		public CommSendCheck? Check { get; set; }
		///<summary>A refusal of the last send that put a reason in place of the box (14.5), until the next check says otherwise.</summary>
		public string? CodeRefusedAtSend { get; set; }
		///<summary>That refusal's title, the server's own words (CommFormat.TextReason), or "".</summary>
		public string TitleRefusedAtSend { get; set; }="";
		///<summary>Whether the server has a text service: one of the practice's lines takes texts (CommFormat.HasTextService). Null: the lines are not known.</summary>
		public bool? HasTextService { get; set; }
		///<summary>The quiet hours' times ("8:00 PM to 8:00 AM"), or "" when not known.</summary>
		public string QuietHours { get; set; }="";
		///<summary>The last send was refused for quiet hours (409 quiet_hours): Send anyway is offered.</summary>
		public bool IsQuietRefusedAtSend { get; set; }
		///<summary>A chart is linked: Open chart beside the Text OK reason.</summary>
		public bool HasChart { get; set; }
	}

	///<summary>The band as it is shown.</summary>
	public sealed class CrmTextBandState {
		public CrmTextBandKind Kind { get; set; }
		///<summary>The reason in place of the box (Kind Reason).</summary>
		public string Reason { get; set; }="";
		public bool IsOpenChartShown { get; set; }
		///<summary>The quiet-hours line and Send anyway.</summary>
		public bool IsQuiet { get; set; }
		public string QuietLine { get; set; }="";
		///<summary>Whether Send text may be pressed (apart from what is typed): the API answering, the daily limit not reached.</summary>
		public bool IsSendAllowed { get; set; }
		///<summary>The box keeps the words but cannot be typed in (a reason, or the session ended).</summary>
		public bool IsBoxReadOnly { get; set; }
		///<summary>Picture... and Asked not to be texted? may be pressed.</summary>
		public bool IsWriteAllowed { get; set; }
		///<summary>The check's words for the message line ("5 texts left today."), "" for none.</summary>
		public string Message { get; set; }="";
		public bool IsMessageProblem { get; set; }
		///<summary>The code the band shows (the check's or the refused send's), "" when the text may go.</summary>
		public string Code { get; set; }="";
	}

	///<summary>The band's state from the permissions, what is served, the availability (11.1), the contact, the check and the last send (14.4, 14.10,
	///14.11), as a pure function.</summary>
	public static class CrmTextBand {
		public const string MessageApiDown="Texts wait for the OpenPMS API.";
		///<summary>RemainingToday at or under this: the message line says how many are left.</summary>
		public const int RemainingWarn=10;

		public static CrmTextBandState Decide(CrmTextBandInput crmTextBandInput) {
			CrmTextBandState crmTextBandState=new CrmTextBandState();
			if(!crmTextBandInput.CanSend || crmTextBandInput.IsNoCallerId
				|| (crmTextBandInput.State!=CrmState.Available && crmTextBandInput.State!=CrmState.Ended))
			{
				crmTextBandState.Kind=CrmTextBandKind.Absent;
				return crmTextBandState;
			}
			crmTextBandState.Kind=CrmTextBandKind.Box;
			if(crmTextBandInput.State==CrmState.Ended) {
				//The banner's words, the draft can still be copied (14.11): for good after an early end, until the CRM reconnects after a time-out.
				crmTextBandState.IsBoxReadOnly=true;
				crmTextBandState.Message=crmTextBandInput.MessageEnded;
				crmTextBandState.IsMessageProblem=true;
				return crmTextBandState;
			}
			string code=crmTextBandInput.CodeRefusedAtSend??"";
			CommSendCheck? commSendCheck=crmTextBandInput.Check;
			if(code=="" && commSendCheck!=null && !commSendCheck.Allowed) {
				code=ApiTransport.CleanText(commSendCheck.Code,40).Trim();
			}
			crmTextBandState.Code=code;
			crmTextBandState.IsSendAllowed=crmTextBandInput.IsApiAnswering;
			crmTextBandState.IsWriteAllowed=crmTextBandInput.IsApiAnswering;
			if(IsReasonCode(code)) {
				crmTextBandState.Kind=CrmTextBandKind.Reason;
				crmTextBandState.Reason=CommFormat.TextReason(code,crmTextBandInput.HasTextService,
					code==crmTextBandInput.CodeRefusedAtSend ? crmTextBandInput.TitleRefusedAtSend : "");
				crmTextBandState.IsOpenChartShown=code=="no_text_consent" && crmTextBandInput.HasChart;
				crmTextBandState.IsBoxReadOnly=true;
				crmTextBandState.IsSendAllowed=false;
				crmTextBandState.IsWriteAllowed=false;
			}
			else if(code=="daily_limit") {
				crmTextBandState.IsSendAllowed=false;
				crmTextBandState.Message=CommFormat.TextDailyLimit;
				crmTextBandState.IsMessageProblem=true;
			}
			else if(code=="consent_unknown") {
				crmTextBandState.Message=CommFormat.TextConsentUnknown;
				crmTextBandState.IsMessageProblem=true;
			}
			else if(code=="quiet_hours") {
				crmTextBandState.IsQuiet=true;
			}
			else if(code!="") {
				crmTextBandState.Message="The OpenPMS API says a text cannot go now ("+code+").";
				crmTextBandState.IsMessageProblem=true;
			}
			if(crmTextBandInput.IsQuietRefusedAtSend || (commSendCheck!=null && commSendCheck.Allowed && commSendCheck.NeedsQuietHoursConfirmation==true)) {
				crmTextBandState.IsQuiet=crmTextBandState.Kind==CrmTextBandKind.Box;
			}
			if(crmTextBandState.IsQuiet) {
				crmTextBandState.QuietLine=CommFormat.TextQuietLine(crmTextBandInput.QuietHours);
			}
			if(crmTextBandState.Message=="" && commSendCheck?.RemainingToday!=null && commSendCheck.RemainingToday.Value<=RemainingWarn
				&& crmTextBandState.Kind==CrmTextBandKind.Box && code=="")
			{
				int remaining=Math.Max(0,commSendCheck.RemainingToday.Value);
				crmTextBandState.Message=remaining.ToString(CultureInfo.CurrentCulture)+(remaining==1 ? " text left today." : " texts left today.");
			}
			if(!crmTextBandInput.IsApiAnswering) {
				crmTextBandState.IsSendAllowed=false;
				crmTextBandState.IsWriteAllowed=false;
				crmTextBandState.Message=MessageApiDown;
				crmTextBandState.IsMessageProblem=false;
			}
			return crmTextBandState;
		}

		///<summary>The codes that put their reason in place of the box (14.4): opted out, no consent, not textable, the send switch off, test mode.</summary>
		public static bool IsReasonCode(string? code) {
			switch(code) {
				case "opted_out":
				case "no_text_consent":
				case "not_textable":
				case "sending_disabled":
				case "not_on_test_allowlist":
					return true;
				default:
					return false;
			}
		}
	}
	#endregion The band

	#region The draft and the send (14.5)
	///<summary>The box's draft: its words, its picture (made ready on a background thread; a later choice or Remove drops what an earlier one finishes)
	///and its Idempotency-Key: made when the box is first typed in, kept through a lost answer (so a send pressed again cannot send twice), renewed
	///after an answer that settles the draft, after a refusal the user then changes the words for, and when the box is emptied (14.5).</summary>
	public sealed class CrmTextDraft {
		private readonly Func<string> _funcNewKey;
		private bool _isRefused;

		public string Words { get; private set; }="";
		///<summary>The draft's Idempotency-Key; "" until the box is first typed in.</summary>
		public string Key { get; private set; }="";
		///<summary>The picture made ready (a JPEG), in memory only; null for none.</summary>
		public byte[]? Picture { get; private set; }
		public bool IsPicturePreparing { get; private set; }
		private int _pictureVersion;

		///<summary>funcNewKey: a new key (a new GUID in the program; the tests pass their own).</summary>
		public CrmTextDraft(Func<string>? funcNewKey=null) {
			_funcNewKey=funcNewKey??(() => Guid.NewGuid().ToString("N"));
		}

		///<summary>The box's words changed (typed, pasted, a template).</summary>
		public void SetWords(string words) {
			if(words==Words) {
				return;
			}
			Words=words;
			if(words.Length==0) {
				Key="";
				_isRefused=false;
				return;
			}
			if(Key=="" || _isRefused) {
				Key=_funcNewKey();
				_isRefused=false;
			}
		}

		///<summary>The key a send goes with (made now when the words came without typing).</summary>
		public string KeyForSend() {
			if(Key=="") {
				Key=_funcNewKey();
			}
			return Key;
		}

		///<summary>Starts making a picture ready; returns its version, which EndPicture needs.</summary>
		public int BeginPicture() {
			_pictureVersion++;
			Picture=null;
			IsPicturePreparing=true;
			return _pictureVersion;
		}

		///<summary>A picture made ready; false (and nothing kept) when a later choice or Remove came since.</summary>
		public bool EndPicture(int version,byte[]? arrayJpeg) {
			if(version!=_pictureVersion) {
				return false;
			}
			IsPicturePreparing=false;
			Picture=arrayJpeg;
			return true;
		}

		public void RemovePicture() {
			_pictureVersion++;
			Picture=null;
			IsPicturePreparing=false;
		}

		///<summary>Applies a send's outcome: the box cleared, the picture dropped, a new key, or the key kept for the refusal (14.5).</summary>
		public void Apply(CrmTextSendOutcome crmTextSendOutcome) {
			if(crmTextSendOutcome.IsCleared) {
				Words="";
				Key="";
				RemovePicture();
				_isRefused=false;
				return;
			}
			if(crmTextSendOutcome.IsPictureDropped) {
				RemovePicture();
			}
			if(crmTextSendOutcome.IsNewKey) {
				Key=_funcNewKey();
				_isRefused=false;
				return;
			}
			if(crmTextSendOutcome.IsRefusal) {
				_isRefused=true;//the key is renewed when the user changes the words
			}
		}
	}

	///<summary>What a send's answer does to the band (14.5's table).</summary>
	public sealed class CrmTextSendOutcome {
		///<summary>The words, picture and key cleared (201 Sent, Delivered, Unknown, or a replay).</summary>
		public bool IsCleared { get; set; }
		///<summary>A new key with the words kept (201 Failed).</summary>
		public bool IsNewKey { get; set; }
		///<summary>A refusal: the key is renewed once the words change.</summary>
		public bool IsRefusal { get; set; }
		public bool IsPictureDropped { get; set; }
		///<summary>The code whose reason goes in place of the box (409 opted_out ...), or null.</summary>
		public string? ReasonCode { get; set; }
		///<summary>The refusal's title, the server's own words, with ReasonCode; else "".</summary>
		public string ReasonTitle { get; set; }="";
		///<summary>409 quiet_hours: the quiet-hours line and Send anyway.</summary>
		public bool IsQuiet { get; set; }
		///<summary>No answer: the text may have gone; the banner shows the API is not answering.</summary>
		public bool IsNoAnswer { get; set; }
		public bool IsEnded { get; set; }
		///<summary>The message line's words.</summary>
		public string Message { get; set; }="";
		public bool IsProblem { get; set; }
		///<summary>The text sent (201), to show at once in the History.</summary>
		public CommText? Text { get; set; }
	}

	///<summary>A send's answer or failure to the band's next state and words (14.5).</summary>
	public static class CrmTextSendResult {
		public const string MessageReplayed="This text had already gone; it was not sent a second time.";
		public const string MessageUnknown="The text service did not answer, so it may have gone: the History shows it once it is known.";
		public const string MessageNoAnswer="Open PMS did not hear back, so the text may have gone. Look at the History in a moment; Send text again sends it "
			+"only if it did not go.";

		public static CrmTextSendOutcome FromAnswer(CommTextSendAnswer commTextSendAnswer,TimeZoneInfo timeZoneInfo) {
			CommText commText=commTextSendAnswer.Text;
			CrmTextSendOutcome crmTextSendOutcome=new CrmTextSendOutcome { Text=commText };
			if(commText.State=="Failed" && !commTextSendAnswer.IsReplayed) {
				crmTextSendOutcome.IsNewKey=true;
				crmTextSendOutcome.Message="Not sent: "+CommFormat.TextErrorReason(commText.ErrorCode)+".";
				crmTextSendOutcome.IsProblem=true;
				return crmTextSendOutcome;
			}
			crmTextSendOutcome.IsCleared=true;
			if(commTextSendAnswer.IsReplayed) {
				crmTextSendOutcome.Message=MessageReplayed;
			}
			else if(commText.State=="Unknown") {
				crmTextSendOutcome.Message=MessageUnknown;
			}
			else {
				crmTextSendOutcome.Message="Sent at "+CommFormat.TimeText(commText.DateTime,timeZoneInfo)+".";
			}
			return crmTextSendOutcome;
		}

		///<summary>hasTextService: as in CrmTextBandInput.</summary>
		public static CrmTextSendOutcome FromException(Exception exception,bool? hasTextService=null) {
			CrmTextSendOutcome crmTextSendOutcome=new CrmTextSendOutcome { IsProblem=true };
			if(exception is ApiUnavailableException apiUnavailableException) {
				//Words, picture and key kept: the same draft sent again gets the first attempt's answer back (14.5, 14.11).
				crmTextSendOutcome.IsNoAnswer=true;
				crmTextSendOutcome.Message=apiUnavailableException.GetNoAnswerText(MessageNoAnswer);
				return crmTextSendOutcome;
			}
			if(!(exception is ApiException apiException)) {
				crmTextSendOutcome.IsRefusal=true;
				crmTextSendOutcome.Message="Not sent: "+exception.Message;
				return crmTextSendOutcome;
			}
			if(ApiSession.IsTimedOutException(apiException)) {
				//API-RECONNECT (openpms-api-mode.md 3.13): refused before anything was sent; words, picture and key kept, and pressed again it goes
				//through the session opened for the sign-in after this very input.
				crmTextSendOutcome.IsNoAnswer=true;
				crmTextSendOutcome.Message=ApiSession.MessageTimedOut;
				return crmTextSendOutcome;
			}
			if(apiException.Message==ApiSession.MessageEnded) {
				crmTextSendOutcome.IsEnded=true;
				crmTextSendOutcome.Message=ApiSession.MessageEnded;
				return crmTextSendOutcome;
			}
			crmTextSendOutcome.IsRefusal=true;
			string code=apiException.Code;
			if((apiException.Status==409 || apiException.Status==422) && CrmTextBand.IsReasonCode(code)) {
				crmTextSendOutcome.ReasonCode=code;
				crmTextSendOutcome.IsPictureDropped=true;
				crmTextSendOutcome.ReasonTitle=apiException.Message;
				crmTextSendOutcome.Message="Not sent: "+CommFormat.TextReason(code,hasTextService,apiException.Message);
				return crmTextSendOutcome;
			}
			if(apiException.Status==409 && code=="quiet_hours") {
				crmTextSendOutcome.IsQuiet=true;
				crmTextSendOutcome.IsProblem=false;
				return crmTextSendOutcome;
			}
			if(apiException.Status==429 || code=="daily_limit") {
				crmTextSendOutcome.Message="Not sent: the practice has sent the most texts it sends in a day.";
				return crmTextSendOutcome;
			}
			if(apiException.Status==503 || code=="consent_unknown") {
				crmTextSendOutcome.Message="Not sent: the STOP list or the chart's Text OK cannot be checked right now. Try again in a few minutes.";
				return crmTextSendOutcome;
			}
			if(apiException.Status==400) {
				ApiFieldError? apiFieldError=apiException.FieldErrors.FirstOrDefault(x => x.Field=="Body" || x.Field=="Picture")
					??apiException.FieldErrors.FirstOrDefault();
				string reason=apiFieldError==null ? apiException.Message : CommFormat.Clean(apiFieldError.Message,200);
				crmTextSendOutcome.Message="Not sent: "+reason;
				return crmTextSendOutcome;
			}
			//403 (API-0's message in display names: "Not authorized for Text Message Send."), and anything else.
			crmTextSendOutcome.Message=apiException.Status==403 ? apiException.Message : "Not sent: "+apiException.Message;
			return crmTextSendOutcome;
		}
	}
	#endregion The draft and the send

	#region The History's conversations (14.6)
	///<summary>The History's rows with texts: the timeline's entries and the contact's texts drawn together, texts with nothing else between them and
	///less than four hours apart one conversation (its texts oldest first), the entries newest first; a text not yet on the timeline placed by its
	///time; notes under their text; who sent each, its state and its pictures (14.6).</summary>
	public static class CrmTextRows {
		///<summary>The website's rule of how the list is drawn, not a behaviour setting.</summary>
		public static readonly TimeSpan ConversationGap=TimeSpan.FromHours(4);
		public static readonly TimeSpan SendingFor=TimeSpan.FromMinutes(2);
		public static readonly TimeSpan UnknownFor=TimeSpan.FromMinutes(15);
		public const string MessageHidden="Texts are hidden: seeing them needs the permission Text Message View.";
		public const string ResourceText="/comm/texts/";

		///<summary>listEntries: a page of the timeline, newest first; listTexts: the texts read (any order); serverNow: the server's clock now (the
		///workstation's moved by how far the server's was ahead, as CrmInboxAge); isTimelineWhole: the page is the timeline's first one (a text newer
		///than every entry is then shown; on a later page only texts within it). commTimelineEntryWaiting: the call waiting for its note.</summary>
		public static List<CommTimelineRow> Build(IReadOnlyList<CommTimelineEntry> listEntries,IReadOnlyList<CommText> listTexts,TimeZoneInfo timeZoneInfo,
			Func<long,string> funcUserName,DateTimeOffset serverNow,bool isFirstPage=true,CommTimelineEntry? commTimelineEntryWaiting=null)
		{
			Dictionary<long,CommText> dictTexts=new Dictionary<long,CommText>();
			foreach(CommText commText in listTexts) {
				dictTexts[commText.TextNum]=commText;
			}
			//The items, newest first: the entries, with each Text entry's text; the texts not on the page placed by their time.
			List<HistoryItem> listItems=new List<HistoryItem>();
			HashSet<long> hashSetOnTimeline=new HashSet<long>();
			foreach(CommTimelineEntry commTimelineEntry in listEntries) {
				CommText? commText=null;
				if(commTimelineEntry.Kind=="Text" && commTimelineEntry.Key>0) {
					hashSetOnTimeline.Add(commTimelineEntry.Key!.Value);
					dictTexts.TryGetValue(commTimelineEntry.Key.Value,out commText);
				}
				listItems.Add(new HistoryItem(commTimelineEntry,commText,commTimelineEntry.DateTime));
			}
			DateTimeOffset? dateTimeOldest=listEntries.Count==0 ? (DateTimeOffset?)null : listEntries.Min(x => x.DateTime);
			DateTimeOffset? dateTimeNewest=listEntries.Count==0 ? (DateTimeOffset?)null : listEntries.Max(x => x.DateTime);
			foreach(CommText commText in dictTexts.Values.Where(x => !hashSetOnTimeline.Contains(x.TextNum))) {
				bool isInPage=dateTimeOldest==null || (commText.DateTime>=dateTimeOldest.Value && (isFirstPage || commText.DateTime<=dateTimeNewest!.Value));
				if(!isInPage) {
					continue;
				}
				listItems.Add(new HistoryItem(MakeEntry(commText),commText,commText.DateTime));
			}
			//Newest first; the timeline's own order kept among equal times.
			listItems=listItems.Select((x,index) => (x,index)).OrderByDescending(x => x.x.DateTime).ThenBy(x => x.index).Select(x => x.x).ToList();
			List<CommTimelineRow> listRows=new List<CommTimelineRow>();
			int i=0;
			while(i<listItems.Count) {
				if(listItems[i].Entry.Kind!="Text") {
					listRows.AddRange(CommTimelineRows.Build(new[] { listItems[i].Entry },timeZoneInfo,funcUserName,commTimelineEntryWaiting));
					i++;
					continue;
				}
				//A conversation: this text and the older ones right after it, each less than four hours after the next older.
				List<HistoryItem> listConversation=new List<HistoryItem> { listItems[i] };
				int j=i+1;
				while(j<listItems.Count && listItems[j].Entry.Kind=="Text" && listConversation[listConversation.Count-1].DateTime-listItems[j].DateTime<ConversationGap) {
					listConversation.Add(listItems[j]);
					j++;
				}
				i=j;
				listConversation.Reverse();//oldest first, as a conversation reads
				if(listConversation.Count>1) {
					listRows.Add(HeadRow(listConversation,timeZoneInfo,serverNow));
				}
				foreach(HistoryItem historyItem in listConversation) {
					listRows.AddRange(TextRows(historyItem,timeZoneInfo,funcUserName,serverNow,listConversation.Count>1));
				}
			}
			return listRows;
		}

		///<summary>A text not yet on the timeline, as an entry of its own, so Add note and the strip act on it.</summary>
		public static CommTimelineEntry MakeEntry(CommText commText) {
			return new CommTimelineEntry { Kind="Text",Resource=ResourceText+commText.TextNum.ToString(CultureInfo.InvariantCulture),Key=commText.TextNum,
				DateTime=commText.DateTime,Direction=commText.Direction,PatNum=commText.PatNum,
				Summary=CommTimelineRows.OneLine(commText.Body),UserNum=commText.SentByUserNum };
		}

		private static CommTimelineRow HeadRow(List<HistoryItem> listConversation,TimeZoneInfo timeZoneInfo,DateTimeOffset serverNow) {
			int countNotSent=listConversation.Count(x => x.Text?.State=="Failed");
			int countUnsure=listConversation.Count(x => x.Text!=null && IsUnsure(x.Text,serverNow));
			List<string> listParts=new List<string> { listConversation.Count.ToString(CultureInfo.CurrentCulture)+" texts" };
			if(countNotSent>0) {
				listParts.Add(countNotSent.ToString(CultureInfo.CurrentCulture)+" not sent");
			}
			if(countUnsure>0) {
				listParts.Add(countUnsure.ToString(CultureInfo.CurrentCulture)+" not confirmed");
			}
			HistoryItem historyItemLatest=listConversation[listConversation.Count-1];
			return new CommTimelineRow { What="Texts",Text=string.Join(", ",listParts),When=CommFormat.DateTimeText(historyItemLatest.DateTime,timeZoneInfo),
				IsConversationHead=true };
		}

		private static bool IsUnsure(CommText commText,DateTimeOffset serverNow) {
			return commText.State=="Unknown" || (commText.State=="Sending" && serverNow-commText.DateTime>=SendingFor);
		}

		private static IEnumerable<CommTimelineRow> TextRows(HistoryItem historyItem,TimeZoneInfo timeZoneInfo,Func<long,string> funcUserName,
			DateTimeOffset serverNow,bool isIndented)
		{
			CommTimelineEntry commTimelineEntry=historyItem.Entry;
			CommText? commText=historyItem.Text;
			string indent=isIndented ? "   " : "";
			CommTimelineRow commTimelineRow=new CommTimelineRow {
				What=indent+(commTimelineEntry.Direction=="Outbound" ? "Text out" : "Text in"),
				When=CommFormat.DateTimeText(historyItem.DateTime,timeZoneInfo),
				Entry=commTimelineEntry,
				TextMessage=commText,
			};
			if(commText==null) {
				//On the timeline but not read (an older page of texts): the API's summary.
					commTimelineRow.InOut=CommFormat.DirectionText(commTimelineEntry.Direction);
				string by=commTimelineEntry.UserNum>0 ? funcUserName(commTimelineEntry.UserNum!.Value) : "";
				string summary=CommTimelineRows.OneLine(commTimelineEntry.Summary);
				commTimelineRow.By=by;
				commTimelineRow.Text=(by=="" ? "" : by+": ")+summary;
			}
			else {
				List<string> listLines=new List<string> { Who(commText,funcUserName)+": "+Words(commText.Body) };
				string state=StateText(commText,timeZoneInfo,serverNow);
				List<string> listUnder=new List<string>();
				if(state!="") {
					listUnder.Add(state);
				}
				if(commText.Channel=="Mms") {
					listUnder.Add("Picture message");
				}
				int countPictures=commText.Media?.Count??0;
				if(countPictures>0) {
					listUnder.Add(string.Join(", ",Enumerable.Range(1,countPictures).Select(x => "Picture "+x.ToString(CultureInfo.CurrentCulture))));
				}
				else if(commText.HasPicture==true) {
					listUnder.Add("Picture sent (the text service has not listed it yet)");
				}
				if(listUnder.Count>0) {
					listLines.Add(string.Join(". ",listUnder));
				}
				commTimelineRow.Text=string.Join("\n",listLines);
				commTimelineRow.IsDanger=commText.State=="Failed";
			}
			yield return commTimelineRow;
			foreach(CommNote commNote in commTimelineEntry.Notes??new List<CommNote>()) {
				bool isEdited=commNote.RevisionCount>0 || commNote.DateTimeModified!=null;
				string author=funcUserName(commNote.AuthorUserNum);
				yield return new CommTimelineRow {
					Text=(author=="" ? "Note" : author)+", "+CommFormat.DateTimeText(commNote.DateTimeCreated,timeZoneInfo)+(isEdited ? ", edited" : ""),
					NoteText=CommTimelineRows.OneLine(commNote.Body),
					By=author,
					IsNote=true,
					Entry=commTimelineEntry,
					Note=commNote,
				};
			}
		}

		///<summary>A text's words on the History's line: line breaks kept as spaces, control characters removed, at most the API's 2048.</summary>
		public static string Words(string? body) {
			if(string.IsNullOrEmpty(body)) {
				return "";
			}
			string text=new string(body!.Select(x => char.IsControl(x) ? ' ' : x).ToArray()).Trim();
			while(text.Contains("  ")) {
				text=text.Replace("  "," ");
			}
			return text.Length>CommTextLength.MaxCodePoints ? text.Substring(0,CommTextLength.MaxCodePoints)+"..." : text;
		}

		///<summary>Who sent a text (14.6): "Them", the user's name, "Automatic: <what for>", "Another program", "The practice (sender not confirmed yet)";
		///a STOP, START or HELP keyword after it.</summary>
		public static string Who(CommText commText,Func<long,string> funcUserName) {
			string who;
			if(commText.Direction!="Outbound") {
				who="Them";
			}
			else {
				switch(commText.SentBy) {
					case "Staff":
						string name=commText.SentByUserNum>0 ? funcUserName(commText.SentByUserNum!.Value) : "";
						who=name=="" ? "Staff" : name;
						break;
					case "Workflow":
						string purpose=CommFormat.TextPurpose(commText.Purpose);
						who=purpose=="" ? "Automatic" : "Automatic: "+purpose;
						break;
					case "Other":
						who="Another program";
						break;
					case "Unverified":
						who="The practice (sender not confirmed yet)";
						break;
					default:
						who="The practice";
						break;
				}
			}
			switch(commText.Keyword) {
				case "Stop": return who+" (STOP: no more texts)";
				case "Start": return who+" (START: texts again)";
				case "Help": return who+" (HELP)";
				default: return who;
			}
		}

		///<summary>A text's state where it says something (14.6), at serverNow: Sending for two minutes, then as Unknown; Unknown for 15 minutes, then
		///"probably did not go"; Delivered with its time; Failed with its reason; Sent and Received nothing.</summary>
		public static string StateText(CommText commText,TimeZoneInfo timeZoneInfo,DateTimeOffset serverNow) {
			TimeSpan timeSpanAge=serverNow-commText.DateTime;
			switch(commText.State) {
				case "Sending":
					if(timeSpanAge<SendingFor) {
						return "Sending...";
					}
					return UnknownText(timeSpanAge);
				case "Unknown":
					return UnknownText(timeSpanAge);
				case "Delivered":
					return commText.DateTimeDelivered==null ? "Delivered" : "Delivered "+CommFormat.TimeText(commText.DateTimeDelivered.Value,timeZoneInfo);
				case "Failed":
					return "Not sent: "+CommFormat.TextErrorReason(commText.ErrorCode);
				default:
					return "";
			}
		}

		private static string UnknownText(TimeSpan timeSpanAge) {
			return timeSpanAge<UnknownFor ? "The text service did not answer, so it may have gone."
				: "The text service never confirmed it: it probably did not go.";
		}

		///<summary>Whether a text of the window still needs the fast read after a send (14.9): Sending, Unknown, or sent and not yet on the timeline.
		///</summary>
		public static bool IsPending(CommText commText,IReadOnlyCollection<long> listTextNumsOnTimeline) {
			return commText.State=="Sending" || commText.State=="Unknown" || !listTextNumsOnTimeline.Contains(commText.TextNum);
		}

		private sealed class HistoryItem {
			public CommTimelineEntry Entry { get; }
			public CommText? Text { get; }
			public DateTimeOffset DateTime { get; }

			public HistoryItem(CommTimelineEntry commTimelineEntry,CommText? commText,DateTimeOffset dateTime) {
				Entry=commTimelineEntry;
				Text=commText;
				DateTime=dateTime;
			}
		}
	}

	///<summary>The texts a window shows, merged with a fresh read (14.9): a changed text replaces its row by TextNum, a new one is added; newest first.
	///</summary>
	public static class CrmTextMerge {
		public static List<CommText> Merge(IEnumerable<CommText> listShown,IEnumerable<CommText> listFresh) {
			Dictionary<long,CommText> dictTexts=new Dictionary<long,CommText>();
			foreach(CommText commText in listShown) {
				dictTexts[commText.TextNum]=commText;
			}
			foreach(CommText commText in listFresh) {
				dictTexts[commText.TextNum]=commText;
			}
			return dictTexts.Values.OrderByDescending(x => x.DateTime).ThenByDescending(x => x.TextNum).ToList();
		}

		///<summary>The fast read after a send (14.9): every 10 seconds for at most two minutes after the send, while a text is pending.</summary>
		public static readonly TimeSpan FastReadEvery=TimeSpan.FromSeconds(10);
		public static readonly TimeSpan FastReadFor=TimeSpan.FromMinutes(2);

		public static bool IsFastReadDue(DateTimeOffset? dateTimeLastSend,DateTimeOffset now,bool hasPending) {
			return hasPending && dateTimeLastSend!=null && now-dateTimeLastSend.Value<FastReadFor;
		}
	}
	#endregion The History's conversations

	#region Quiet hours and templates
	///<summary>The quiet hours' words (14.4): the calendar's quiet period now, in the practice's time ("8:00 PM to 8:00 AM"), or "".</summary>
	public static class CrmQuietHours {
		public static string Describe(WorkflowCalendar? workflowCalendar,DateTimeOffset now,TimeZoneInfo timeZoneInfo) {
			if(workflowCalendar==null || workflowCalendar.QuietHours.Count==0) {
				return "";
			}
			DateTime dateTimeNow=CommFormat.ToPractice(now,timeZoneInfo);
			//Today's period, or yesterday's that runs past midnight.
			foreach(DateTime dateDay in new[] { dateTimeNow.Date,dateTimeNow.Date.AddDays(-1) }) {
				string day=dateDay.DayOfWeek.ToString();
				foreach(WorkflowQuietHours workflowQuietHours in workflowCalendar.QuietHours.Where(x => x.DayOfWeek==day)) {
					if(!TryParse(workflowQuietHours.Start,out TimeSpan timeSpanStart) || !TryParse(workflowQuietHours.End,out TimeSpan timeSpanEnd)) {
						continue;
					}
					DateTime dateTimeStart=dateDay+timeSpanStart;
					DateTime dateTimeEnd=timeSpanEnd<=timeSpanStart ? dateDay.AddDays(1)+timeSpanEnd : dateDay+timeSpanEnd;
					if(dateTimeNow>=dateTimeStart && dateTimeNow<dateTimeEnd) {
						return dateTimeStart.ToString("t",CultureInfo.CurrentCulture)+" to "+dateTimeEnd.ToString("t",CultureInfo.CurrentCulture);
					}
				}
			}
			//Not inside one now (the API said so anyway): the first period's times.
			WorkflowQuietHours workflowQuietHoursFirst=workflowCalendar.QuietHours[0];
			if(TryParse(workflowQuietHoursFirst.Start,out TimeSpan timeSpanStartFirst) && TryParse(workflowQuietHoursFirst.End,out TimeSpan timeSpanEndFirst)) {
				return DateTime.Today.Add(timeSpanStartFirst).ToString("t",CultureInfo.CurrentCulture)+" to "
					+DateTime.Today.Add(timeSpanEndFirst).ToString("t",CultureInfo.CurrentCulture);
			}
			return "";
		}

		///<summary>"HH:MM" as the specification writes it, read invariantly.</summary>
		public static bool TryParse(string? text,out TimeSpan timeSpan) {
			timeSpan=TimeSpan.Zero;
			if(string.IsNullOrEmpty(text) || text!.Length!=5 || text[2]!=':') {
				return false;
			}
			if(!int.TryParse(text.Substring(0,2),NumberStyles.None,CultureInfo.InvariantCulture,out int hours)
				|| !int.TryParse(text.Substring(3,2),NumberStyles.None,CultureInfo.InvariantCulture,out int minutes) || hours>23 || minutes>59)
			{
				return false;
			}
			timeSpan=new TimeSpan(hours,minutes,0);
			return true;
		}
	}

	///<summary>The templates beside the box (14.18, answer 2): the practice's shared text templates, filled by the API for the contact's chart. A contact
	///with no chart can take only a template without variables: the API fills a template from a chart only (14.12, gap 3), and never with sample
	///values in a real text.</summary>
	public static class CrmTextTemplates {
		public const string TipNeedsChart="This template fills in a patient's details: link the contact to a chart first.";

		public static string Name(WorkflowTemplate workflowTemplate) {
			string name=CommFormat.Clean(workflowTemplate.Name,100).Trim();
			return name=="" ? "Template "+workflowTemplate.TemplateNum.ToString(CultureInfo.CurrentCulture) : name;
		}

		///<summary>Whether the template has variables (braces) the API must fill.</summary>
		public static bool HasVariables(WorkflowTemplate workflowTemplate) {
			return (workflowTemplate.Body??"").Contains('{');
		}

		///<summary>Whether the template can be used for this contact or patient: filled for a chart, or one without variables as it is.</summary>
		public static bool CanUse(WorkflowTemplate workflowTemplate,long? patNum) {
			return patNum>0 || !HasVariables(workflowTemplate);
		}

		///<summary>The templates offered: text templates, by name.</summary>
		public static List<WorkflowTemplate> ForTexts(IEnumerable<WorkflowTemplate> listTemplates) {
			return listTemplates.Where(x => x.Channel=="Text").OrderBy(x => Name(x),StringComparer.CurrentCultureIgnoreCase).ToList();
		}
	}
	#endregion Quiet hours and templates

	public static partial class CommFormat {
		#region Texts (crm.md 14.4 to 14.6)
		public const string TextDailyLimit="The practice has sent the most texts it sends in a day. Try again tomorrow.";
		public const string TextConsentUnknown="The STOP list or the chart's Text OK cannot be checked right now, so a text would not go. Try again in a few "
			+"minutes.";
		public const string TextHint="Keep health details out of texts: they are not private.";
		public const string TextHintTip="One text holds 160 letters of the basic set, or 70 when any other character is in it (accented letters, emoji). A "
			+"longer text goes as one picture message (MMS), up to 2,048 characters; it is never split.";
		public const string TextAskedNotToBeTextedRule="Only a START texted from their phone turns texts back on.";

		///<summary>The title of a refusal for the send switch. A server before the one that names a missing text service gives it for both.</summary>
		private const string TitleSwitchOff="Texting is turned off";
		public const string TextNoService="No text service is set up on the server, so no texts can be sent.";
		public const string TextSwitchOff="Texting is turned off for the practice (the OpenPMS API's send switch). A user with Workflow Setup can turn it on in Manage, "
			+"Workflow, Settings.";
		///<summary>Which of the two it is, is not known: true of both.</summary>
		public const string TextNoServiceOrSwitchOff="No texts can be sent now: the server has no text service, or texting is turned off in Manage, Workflow, Settings.";

		///<summary>Whether the server has a text service: one of its lines takes texts. Null when the lines are not known.</summary>
		public static bool? HasTextService(IReadOnlyCollection<CommLine>? listLines) {
			return listLines==null ? (bool?)null : listLines.Any(x => x.CanText);
		}

		///<summary>The reason in place of the box (14.4; the send switch: 14.18, answer 6). The code sending_disabled is both the switch and a server without a text service: title, a refused send's words from
		///the server, says which; the check before a send has no title, and then the lines say it (hasTextService, null when not known).</summary>
		public static string TextReason(string? code,bool? hasTextService=null,string title="") {
			switch(code) {
				case "opted_out":
					return "They replied STOP: no texts are sent to them until they reply START.";
				case "no_text_consent":
					return "Their chart says not OK to text, or a chart with this number does (Edit Patient, Text OK).";
				case "not_textable":
					return "This number cannot take texts: only mobile numbers that are not toll-free, and not the practice's own.";
				case "sending_disabled":
					string titleClean=Clean(title,200).TrimEnd('.');
					if(titleClean!="" && !titleClean.Equals(TitleSwitchOff,StringComparison.OrdinalIgnoreCase)) {
						return titleClean+".";
					}
					return hasTextService==null ? TextNoServiceOrSwitchOff : hasTextService.Value ? TextSwitchOff : TextNoService;
				case "not_on_test_allowlist":
					return "Only the test numbers can be texted now (the practice's test mode).";
				default:
					return "The OpenPMS API says a text cannot go now ("+ApiTransport.CleanText(code,40)+").";
			}
		}

		///<summary>The quiet-hours line (14.3, item 3).</summary>
		public static string TextQuietLine(string quietHours) {
			return (quietHours=="" ? "Quiet hours" : "Quiet hours ("+quietHours+")")
				+": the practice's automatic texts are held until they end. Send anyway to send this one now.";
		}

		///<summary>Why a text failed, from its ErrorCode (14.6).</summary>
		public static string TextErrorReason(string? errorCode) {
			switch(errorCode) {
				case "invalid_destination": return "this number cannot take texts";
				case "message_too_long": return "it is too long for the text service";
				case "limit_reached": return "the text service's daily limit is reached";
				case "no_connection": return "the text service could not be reached";
				case "no_answer": return "the text service did not answer";
				case null:
				case "":
					return "the text service refused it";
				default:
					return "the text service refused it ("+ApiTransport.CleanText(errorCode,40)+")";
			}
		}

		///<summary>What an automatic text was for (Purpose): "Appointment reminder", "Recall reminder", ...; "" for none or Manual.</summary>
		public static string TextPurpose(string? purpose) {
			string text=ApiTransport.CleanText(purpose,60).Trim();
			if(text=="" || text=="Manual") {
				return "";
			}
			if(text=="KeywordReply") {
				return "reply to a keyword";
			}
			//A job type's name in words: AppointmentReminder to "Appointment reminder".
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<text.Length;i++) {
				char c=text[i];
				if(i>0 && char.IsUpper(c) && !char.IsUpper(text[i-1])) {
					stringBuilder.Append(' ');
					stringBuilder.Append(char.ToLowerInvariant(c));
				}
				else {
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}

		///<summary>A picture's size as people read it ("412 KB").</summary>
		public static string SizeText(long bytes) {
			if(bytes<1024) {
				return bytes.ToString(CultureInfo.CurrentCulture)+" bytes";
			}
			if(bytes<1024L*1024) {
				return ((bytes+512)/1024).ToString(CultureInfo.CurrentCulture)+" KB";
			}
			//Tenths of a megabyte in whole numbers (no floating-point text, FormatParityTests).
			long tenths=(bytes*10+512L*1024)/(1024L*1024);
			return (tenths/10).ToString(CultureInfo.CurrentCulture)+NumberFormatInfo.CurrentInfo.NumberDecimalSeparator
				+(tenths%10).ToString(CultureInfo.CurrentCulture)+" MB";
		}

		///<summary>The band's title row ("To (555) 555-0123, from Main line.").</summary>
		public static string TextToFrom(string? phone,string lineName) {
			string to="To "+FormatPhone(phone);
			return lineName=="" ? to+"." : to+", from "+lineName+".";
		}

		///<summary>The STOP label's tool tip with since when (14.8).</summary>
		public static string TextStopTip(DateTimeOffset? dateTimeChanged,TimeZoneInfo timeZoneInfo) {
			if(dateTimeChanged==null) {
				return "They replied STOP: no texts are sent to them until they reply START.";
			}
			return "They replied STOP on "+ShortDateText(dateTimeChanged.Value,timeZoneInfo)+": no texts are sent to them until they reply START.";
		}
		#endregion Texts
	}
}
