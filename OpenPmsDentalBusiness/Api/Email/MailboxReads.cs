// READS-TASKS, piece B7 (docs/port-notes/READS-RECALLS.md, section 6): the mailbox of the Email Inbox in one answer of the OpenPMS API (searchEmailMessages) that follows its events. One box at a time, the
// newest first; every search is the API's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TasksArea;
using DbEmailAttach=OpenPmsDentalBusiness.EmailAttach;
using DbEmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>Not changed any more once it was asked. Dates: MinValue for none.</summary>
	public sealed class MailboxQuestion {
		///<summary>What the window shows at first, and how many more with each "more".</summary>
		public const int CountPage=200;
		///<summary>The API gives no more in one answer.</summary>
		public const int CountMax=1000;
		///<summary>0: the first of the user's mailboxes.</summary>
		public long EmailAddressNum { get; set; }
		public bool IsSent { get; set; }
		public string Text { get; set; }="";
		public string Address { get; set; }="";
		public long PatNum { get; set; }
		public DateTime DateStart { get; set; }
		public DateTime DateEnd { get; set; }
		public bool HasAttachments { get; set; }
		public bool WithHidden { get; set; }
		///<summary>Sent only.</summary>
		public bool WithFailed { get; set; }
		///<summary>Sent only: names of EmailMessageSource, with commas between them. Null: every one.</summary>
		public string? MsgTypes { get; set; }
		public int Count { get; set; }=CountPage;

		public MailboxQuestion Copy() => (MailboxQuestion)MemberwiseClone();

		///<summary>The two ask for the same.</summary>
		public bool IsSame(MailboxQuestion mailboxQuestion) => ToText()==mailboxQuestion.ToText();

		private string ToText() => JsonSerializer.Serialize((EmailMessageSearch)ToCall().Body!,ApiJson.Options);

		public ApiCall ToCall() {
			return new ApiCall(ApiOperations.SearchEmailMessages) { Body=new EmailMessageSearch {
				EmailAddressNum=ApiEmail.KeyOrNull(EmailAddressNum),Box=IsSent ? "Sent" : "Inbox",Text=Text=="" ? null : Text,Address=Address=="" ? null : Address,PatNum=ApiEmail.KeyOrNull(PatNum),
				DateStart=ToDate(DateStart),DateEnd=ToDate(DateEnd),HasAttachments=HasAttachments ? true : (bool?)null,WithoutHidden=WithHidden ? (bool?)null : true,WithoutFailed=!IsSent || WithFailed ? (bool?)null : true,
				MsgTypes=IsSent ? MsgTypes?.Split(',').ToList() : null,Limit=Math.Min(Count,CountMax) } };
		}

		private static DateOnly? ToDate(DateTime dateTime) => dateTime.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(dateTime);
	}

	///<summary>The messages without their texts. Immutable.</summary>
	public sealed class MailboxAnswer {
		///<summary>0: the user has none.</summary>
		public long EmailAddressNum { get; }
		///<summary>Those that the window offers, in its order.</summary>
		public IReadOnlyList<long> EmailAddressNums { get; }
		public IReadOnlyList<DbEmailMessage> Messages { get; }
		public bool HasMore { get; }
		private readonly Dictionary<long,EmailMessageSearchRow> _dictRows;

		private MailboxAnswer(EmailMessageSearchResult emailMessageSearchResult) {
			EmailAddressNum=emailMessageSearchResult.EmailAddressNum??0;
			EmailAddressNums=emailMessageSearchResult.EmailAddressNums;
			HasMore=emailMessageSearchResult.HasMore;
			_dictRows=emailMessageSearchResult.Items.ToDictionary(x => x.EmailMessageNum);
			Messages=emailMessageSearchResult.Items.Select(ToMessage).ToList();
		}

		///<summary>Of the patient it is about; "" for none.</summary>
		public string GetPatientName(DbEmailMessage emailMessage) {
			PatientNames? patientNames=_dictRows.TryGetValue(emailMessage.EmailMessageNum,out EmailMessageSearchRow? emailMessageSearchRow) ? emailMessageSearchRow.PatientName : null;
			return patientNames==null ? "" : Patients.GetNameLF(patientNames.LName,patientNames.FName,patientNames.Preferred,patientNames.MiddleI);
		}

		///<summary>The column Sig: "" for a message that is not signed, Y for a trusted sender, else N.</summary>
		public string GetSignature(DbEmailMessage emailMessage) {
			string signature=_dictRows.TryGetValue(emailMessage.EmailMessageNum,out EmailMessageSearchRow? emailMessageSearchRow) ? emailMessageSearchRow.Signature : "None";
			return signature=="None" ? "" : signature=="Trusted" ? "Y" : "N";
		}

		///<summary>For ApiScreenRefresh. Throws ApiException (invalid_answer) for an answer that cannot be used.</summary>
		public static ApiScreenAnswer<MailboxAnswer> ToScreen(ApiAsOf asOf,JsonObject? jsonObject,string eTag) {
			if(jsonObject==null) {
				return new ApiScreenAnswer<MailboxAnswer>(asOf,null,eTag:eTag);
			}
			EmailMessageSearchResult emailMessageSearchResult;
			try {
				emailMessageSearchResult=jsonObject.Deserialize<EmailMessageSearchResult>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SearchEmailMessages.OperationId,"Items");//the reason could quote a value
			}
			return new ApiScreenAnswer<MailboxAnswer>(asOf,new MailboxAnswer(emailMessageSearchResult),emailMessageSearchResult.Covers.PatNums,eTag:eTag);
		}

		private static DbEmailMessage ToMessage(EmailMessageSearchRow emailMessageSearchRow) {
			return new DbEmailMessage { EmailMessageNum=emailMessageSearchRow.EmailMessageNum,PatNum=emailMessageSearchRow.PatNum??0,PatNumSubj=emailMessageSearchRow.PatNumSubj??0,
				FromAddress=emailMessageSearchRow.FromAddress,ToAddress=emailMessageSearchRow.ToAddress,RecipientAddress=emailMessageSearchRow.RecipientAddress,Subject=emailMessageSearchRow.Subject,
				MsgDateTime=PracticeClock.FromApi(emailMessageSearchRow.MsgDateTime),SentOrReceived=ApiEmail.ParseEnum(emailMessageSearchRow.SentOrReceived,EmailSentOrReceived.Neither),
				HideIn=ApiEmail.FromHideIn(emailMessageSearchRow.HideIn),MsgType=ApiEmail.ParseEnum(emailMessageSearchRow.MsgType,EmailMessageSource.Undefined),FailReason=emailMessageSearchRow.FailReason,
				IsSendInDoubt=emailMessageSearchRow.IsSendInDoubt??false,
				Attachments=emailMessageSearchRow.Attachments.Select(x => new DbEmailAttach { EmailAttachNum=x.EmailAttachNum,EmailMessageNum=emailMessageSearchRow.EmailMessageNum,
					DisplayedFileName=x.DisplayedFileName }).ToList() };
		}
	}

	public static class MailboxReads {
		public static bool IsOn() => ApiRouting.IsReadInThisBuild(ApiArea.Email);

		///<summary>Tests: another stream than the sign-in's.</summary>
		public static Func<ApiEventStream?> FuncGetEvents { get; set; }=ApiConnection.GetEvents;

		///<summary>Not started. actionNoAnswer: on any thread, after each question that brought nothing.</summary>
		public static ApiScreenRefresh<MailboxAnswer> Create(MailboxQuestion mailboxQuestion,long userNum,Action<MailboxAnswer> actionDraw,Action<Action> actionInvoke,Action<Exception> actionNoAnswer,
			TimeProvider timeProvider)
		{
			return TaskScreens.Create("Email Inbox",ApiOperations.SearchEmailMessages.ChangedBy!,mailboxQuestion.ToCall,MailboxAnswer.ToScreen,ToScope(mailboxQuestion,userNum),actionDraw,actionInvoke,
				actionNoAnswer,FuncGetEvents(),TimeSpan.FromHours(1),timeProvider);
		}

		private static ApiScreenScope ToScope(MailboxQuestion mailboxQuestion,long userNum) {
			return new ApiScreenScope().WithRequest(new[] { "EmailAddressNum" },userNumCaller:userNum,
				emailAddressNums:mailboxQuestion.EmailAddressNum==0 ? null : new[] { mailboxQuestion.EmailAddressNum });//which one is the first is known only with the answer
		}
	}
}
