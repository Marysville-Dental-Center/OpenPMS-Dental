// READS-TASKS, piece B8 (docs/port-notes/READS-RECALLS.md, section 7): one e-mail message as the preview, Edit Email Message, a reply and a forward need it, and the addresses that are offered while
// somebody writes one, read through the OpenPMS API. Each is asked for once, when it is needed, and nothing is followed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api.TasksArea;
using DbEmailAttach=OpenPmsDentalBusiness.EmailAttach;
using DbEmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>Those in most messages first. HasMore: there are others, to be found by what is typed.</summary>
	public sealed class MailContacts {
		public IReadOnlyList<string> Addresses { get; }
		public bool HasMore { get; }

		public MailContacts(IReadOnlyList<string> addresses,bool hasMore) {
			Addresses=addresses;
			HasMore=hasMore;
		}
	}

	public static class MessageReads {
		///<summary>As many addresses as one answer has.</summary>
		private const int COUNT_CONTACTS=500;
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(30);

		public static bool IsOn() => MailboxReads.IsOn();

		///<summary>emailMessageRow: as the inbox has it, with its state and its attachments. Null: it is not there any more. Throws ApiException.
		///The raw text can be many megabytes. It comes with a received message only: that is shown from it (EmailPreviewControl.ParseMIME), and quoted from it in a reply.</summary>
		public static async Task<DbEmailMessage?> ReadAsync(DbEmailMessage emailMessageRow,CancellationToken cancellationToken) {
			string num=emailMessageRow.EmailMessageNum.ToString(CultureInfo.InvariantCulture);
			ApiCall apiCall=new ApiCall(ApiOperations.GetEmailMessage) { PathValues=new Dictionary<string,long> { ["EmailMessageNum"]=emailMessageRow.EmailMessageNum },Timeout=_timeout,
				CancellationToken=cancellationToken,Query=new[] { KeyValuePair.Create("WithRaw",EmailMessages.IsReceived(emailMessageRow.SentOrReceived) ? "true" : "false") } };
			Task<ApiResponse<EmailAttachList>>? taskAttaches=null;
			if(emailMessageRow.Attachments.Count>0) {//the row has their names, but not those of their files
				taskAttaches=TaskCalls.GetSession().SendAsync<EmailAttachList>(new ApiCall(ApiOperations.ListEmailAttaches) { Timeout=_timeout,CancellationToken=cancellationToken,
					Query=new[] { KeyValuePair.Create("EmailMessageNum",num),KeyValuePair.Create("Limit","1000") } });
			}
			DbEmailMessage emailMessage;
			try {
				ApiResponse<EmailMessage> apiResponse=await TaskCalls.GetSession().SendAsync<EmailMessage>(apiCall).ConfigureAwait(false);
				emailMessage=ToMessage(apiResponse.Value!);
				emailMessage.ETagOpened=apiResponse.ETag;
			}
			catch(ApiException ex) {
				if(taskAttaches!=null) {
					_=taskAttaches.ContinueWith(x => x.Exception,CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);//its failure says nothing more
				}
				if(ex.Status==404) {
					return null;
				}
				throw;
			}
			if(taskAttaches!=null) {
				emailMessage.Attachments=(await taskAttaches.ConfigureAwait(false)).Value!.Items.Select(ToAttach).ToList();
			}
			return emailMessage;
		}

		///<summary>text: "" for those used most in the last year, else those that contain it, of all years. Throws ApiException.</summary>
		public static async Task<MailContacts> ReadContactsAsync(long emailAddressNum,string text,CancellationToken cancellationToken) {
			EmailContacts emailContacts=(await TaskCalls.GetSession().SendAsync<EmailContacts>(new ApiCall(ApiOperations.ListEmailContacts) { Timeout=_timeout,CancellationToken=cancellationToken,
				Body=new EmailContactsQuery { EmailAddressNum=emailAddressNum,Limit=COUNT_CONTACTS,Text=text=="" ? null : text } }).ConfigureAwait(false)).Value!;
			return new MailContacts(emailContacts.Items.Select(x => x.Address).ToList(),emailContacts.HasMore);
		}

		private static DbEmailMessage ToMessage(EmailMessage emailMessage) {
			return new DbEmailMessage { EmailMessageNum=emailMessage.EmailMessageNum??0,PatNum=emailMessage.PatNum??0,PatNumSubj=emailMessage.PatNumSubj??0,AptNum=emailMessage.AptNum??0,
				UserNum=emailMessage.UserNum??0,FromAddress=emailMessage.FromAddress??"",ToAddress=emailMessage.ToAddress??"",CcAddress=emailMessage.CcAddress??"",BccAddress=emailMessage.BccAddress??"",
				RecipientAddress=emailMessage.RecipientAddress??"",Subject=emailMessage.Subject??"",BodyText=emailMessage.BodyText??"",RawEmailIn=emailMessage.RawEmailIn??"",
				FailReason=emailMessage.FailReason??"",IsSendInDoubt=emailMessage.IsSendInDoubt??false,MsgDateTime=PracticeClock.FromApi(emailMessage.MsgDateTime),SecDateTEntry=PracticeClock.FromApi(emailMessage.SecDateTEntry),SecDateTEdit=PracticeClock.FromApi(emailMessage.SecDateTEdit),
				SentOrReceived=ApiEmail.ParseEnum(emailMessage.SentOrReceived,EmailSentOrReceived.Neither),HideIn=ApiEmail.FromHideIn(emailMessage.HideIn),
				MsgType=ApiEmail.ParseEnum(emailMessage.MsgType,EmailMessageSource.Undefined),HtmlType=ApiEmail.ParseEnum(emailMessage.HtmlType,EmailType.Regular),
				Attachments=new List<DbEmailAttach>() };
		}

		private static DbEmailAttach ToAttach(EmailAttach emailAttach) {
			string actualFileName=emailAttach.ActualFileName??"";
			return new DbEmailAttach { EmailAttachNum=emailAttach.EmailAttachNum??0,EmailMessageNum=emailAttach.EmailMessageNum??0,EmailTemplateNum=emailAttach.EmailTemplateNum??0,
				DisplayedFileName=emailAttach.DisplayedFileName??"",ActualFileName=ApiEmail.IsInSubfolder(actualFileName) ? ApiEmail.ToProgramFileName(ApiEmail.ToApiFileName(actualFileName)) : actualFileName };
		}
	}
}
