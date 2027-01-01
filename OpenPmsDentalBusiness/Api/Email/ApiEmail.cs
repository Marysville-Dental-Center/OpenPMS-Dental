// OS-EMAIL (docs/specs/od-service-jobs-api.md, section 6; OpenPMS-Dental-API-Service docs/email-area.md, section 13): the e-mail area's writes
// through the OpenPMS API, one method per business method the area routes, with the same results; the mapping between the API's objects and the
// program's table classes. Reads stay direct (the program keeps reading the tables and the attachment files).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.FileIO;
using DbEmailAddress=OpenPmsDentalBusiness.EmailAddress;
using DbEmailAttach=OpenPmsDentalBusiness.EmailAttach;
using DbEmailAutograph=OpenPmsDentalBusiness.EmailAutograph;
using DbEmailMessage=OpenPmsDentalBusiness.EmailMessage;
using DbEmailTemplate=OpenPmsDentalBusiness.EmailTemplate;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>The e-mail area through the signed-in user's session (ApiConnection). The business methods (EmailMessages, EmailAttaches,
	///EmailAddresses, EmailTemplates, EmailAutographs) call these once ApiRouting.IsRouted(ApiArea.Email) is true. The API writes the security log
	///entries and the refresh signals, so these methods write none. Throws ApiException (its kinds).</summary>
	public static class ApiEmail {
		///<summary>Tests only: the session the calls go through (one to the fake API). Null in the program, which uses ApiConnection's.</summary>
		public static Func<ApiSession>? FuncGetSessionOverride { get; set; }

		public static EmailApiClient GetClient() {
			return new EmailApiClient(FuncGetSessionOverride??ApiConnection.GetSession);
		}

		private static string NewKey() {
			return Guid.NewGuid().ToString("N");
		}

		#region Mapping
		public static long? KeyOrNull(long key) {
			return key==0 ? (long?)null : key;
		}

		///<summary>The flags as the API's list of names (None is the empty list).</summary>
		public static List<string> ToHideIn(HideInFlags hideInFlags) {
			return Enum.GetValues(typeof(HideInFlags)).Cast<HideInFlags>().Where(x => x!=HideInFlags.None && hideInFlags.HasFlag(x))
				.Select(x => x.ToString()).ToList();
		}

		///<summary>The API's list of names as the flags; a name this build does not know is ignored (the API adds values within v1).</summary>
		public static HideInFlags FromHideIn(List<string>? listHideIn) {
			HideInFlags hideInFlags=HideInFlags.None;
			foreach(string name in listHideIn??new List<string>()) {
				if(Enum.TryParse(name,false,out HideInFlags hideInFlag) && !int.TryParse(name,out _)) {
					hideInFlags|=hideInFlag;
				}
			}
			return hideInFlags;
		}

		///<summary>An enum value of the API by its member's name; a name this build does not know is valueDefault.</summary>
		public static T ParseEnum<T>(string? name,T valueDefault) where T:struct,Enum {
			if(name!=null && Enum.TryParse(name,false,out T value) && Enum.IsDefined(typeof(T),value) && !int.TryParse(name,out _)) {
				return value;
			}
			return valueDefault;
		}

		///<summary>The program's attachment file name as the API takes it: relative to the e-mail attachments folder, with '/' separators.</summary>
		public static string ToApiFileName(string actualFileName) {
			return (actualFileName??"").Replace('\\','/');
		}

		public static List<EmailAttachSource> ToAttachSources(List<DbEmailAttach>? listEmailAttaches) {
			return (listEmailAttaches??new List<DbEmailAttach>()).Select(x => new EmailAttachSource {
				DisplayedFileName=x.DisplayedFileName??"",
				ActualFileName=ToApiFileName(x.ActualFileName),
			}).ToList();
		}

		///<summary>A message to record without sending (createEmailMessage), with its attachments.</summary>
		public static EmailMessageWithAttachments ToCreate(DbEmailMessage emailMessage) {
			return new EmailMessageWithAttachments {
				PatNum=KeyOrNull(emailMessage.PatNum),
				ToAddress=emailMessage.ToAddress??"",
				FromAddress=emailMessage.FromAddress??"",
				Subject=emailMessage.Subject??"",
				BodyText=emailMessage.BodyText??"",
				MsgDateTime=PracticeClock.ToApiOrByThisComputer(emailMessage.MsgDateTime),
				SentOrReceived=emailMessage.SentOrReceived.ToString(),
				RecipientAddress=emailMessage.RecipientAddress??"",
				PatNumSubj=KeyOrNull(emailMessage.PatNumSubj),
				CcAddress=emailMessage.CcAddress??"",
				BccAddress=emailMessage.BccAddress??"",
				HideIn=ToHideIn(emailMessage.HideIn),
				AptNum=KeyOrNull(emailMessage.AptNum),
				UserNum=KeyOrNull(emailMessage.UserNum),
				HtmlType=emailMessage.HtmlType.ToString(),
				MsgType=emailMessage.MsgType.ToString(),
				FailReason=emailMessage.FailReason??"",
				Attachments=ToAttachSources(emailMessage.Attachments),
			};
		}

		///<summary>Every field of the message for updateEmailMessage; listNullFields gets the ones sent as null (no patient, no appointment, no user, no
		///date).</summary>
		public static EmailMessageUpdate ToUpdate(DbEmailMessage emailMessage,out List<string> listNullFields) {
			listNullFields=new List<string>();
			EmailMessageUpdate emailMessageUpdate=new EmailMessageUpdate {
				PatNum=KeyOrNull(emailMessage.PatNum),
				ToAddress=emailMessage.ToAddress??"",
				FromAddress=emailMessage.FromAddress??"",
				Subject=emailMessage.Subject??"",
				BodyText=emailMessage.BodyText??"",
				MsgDateTime=PracticeClock.ToApiOrByThisComputer(emailMessage.MsgDateTime),
				SentOrReceived=emailMessage.SentOrReceived.ToString(),
				RecipientAddress=emailMessage.RecipientAddress??"",
				PatNumSubj=KeyOrNull(emailMessage.PatNumSubj),
				CcAddress=emailMessage.CcAddress??"",
				BccAddress=emailMessage.BccAddress??"",
				HideIn=ToHideIn(emailMessage.HideIn),
				AptNum=KeyOrNull(emailMessage.AptNum),
				UserNum=KeyOrNull(emailMessage.UserNum),
				HtmlType=emailMessage.HtmlType.ToString(),
				MsgType=emailMessage.MsgType.ToString(),
				FailReason=emailMessage.FailReason??"",
			};
			AddNullField(listNullFields,"PatNum",emailMessageUpdate.PatNum==null);
			AddNullField(listNullFields,"MsgDateTime",emailMessageUpdate.MsgDateTime==null);
			AddNullField(listNullFields,"PatNumSubj",emailMessageUpdate.PatNumSubj==null);
			AddNullField(listNullFields,"AptNum",emailMessageUpdate.AptNum==null);
			AddNullField(listNullFields,"UserNum",emailMessageUpdate.UserNum==null);
			return emailMessageUpdate;
		}

		private static void AddNullField(List<string> listNullFields,string name,bool isNull) {
			if(isNull) {
				listNullFields.Add(name);
			}
		}

		///<summary>The send of a message through an address: a saved draft (EmailMessageNum) changed by the fields sent, or a new one. The program's
		///HTML is rendered already (HtmlText) for Html; RawHtml sends BodyText as it is. The API finds the pictures by their name (EmailPictures.ToNames).</summary>
		public static EmailMessageSend ToSend(DbEmailMessage emailMessage,long emailAddressNum,EmailPurpose emailPurpose,bool isSigned,bool isDirect) {
			return new EmailMessageSend {
				EmailMessageNum=KeyOrNull(emailMessage.EmailMessageNum),
				EmailAddressNum=emailAddressNum,
				FromAddress=emailMessage.FromAddress??"",
				ToAddress=emailMessage.ToAddress??"",
				CcAddress=emailMessage.CcAddress??"",
				BccAddress=emailMessage.BccAddress??"",
				Subject=emailMessage.Subject??"",
				BodyText=emailMessage.HtmlType==EmailType.RawHtml ? EmailPictures.ToNames(emailMessage.BodyText??"") : emailMessage.BodyText??"",
				HtmlType=emailMessage.HtmlType.ToString(),
				HtmlText=emailMessage.HtmlType==EmailType.Html ? EmailPictures.ToNames(emailMessage.HtmlText??"") : null,
				AreImagesDownloaded=emailMessage.AreImagesDownloaded,
				PatNum=KeyOrNull(emailMessage.PatNum),
				PatNumSubj=KeyOrNull(emailMessage.PatNumSubj),
				AptNum=KeyOrNull(emailMessage.AptNum),
				MsgType=emailMessage.MsgType.ToString(),
				HideIn=ToHideIn(emailMessage.HideIn),
				Attachments=ToAttachSources(emailMessage.Attachments),
				Sign=isSigned,
				Direct=isDirect,
				Purpose=emailPurpose.ToString(),
			};
		}

		///<summary>What the API recorded, copied onto the program's message: its number, state, failure, date and user.</summary>
		public static void CopyRecorded(EmailMessage emailMessageApi,DbEmailMessage emailMessage) {
			emailMessage.EmailMessageNum=emailMessageApi.EmailMessageNum??emailMessage.EmailMessageNum;
			emailMessage.SentOrReceived=ParseEnum(emailMessageApi.SentOrReceived,emailMessage.SentOrReceived);
			emailMessage.FailReason=emailMessageApi.FailReason??"";
			emailMessage.IsSendInDoubt=emailMessageApi.IsSendInDoubt??false;
			if(emailMessageApi.MsgDateTime!=null) {
				emailMessage.MsgDateTime=PracticeClock.FromApi(emailMessageApi.MsgDateTime);
			}
			if(emailMessageApi.UserNum!=null) {
				emailMessage.UserNum=emailMessageApi.UserNum.Value;
			}
			for(int i=0;i<(emailMessage.Attachments?.Count??0);i++) {
				emailMessage.Attachments![i].EmailMessageNum=emailMessage.EmailMessageNum;
			}
		}

		public static EmailAddressCreate ToCreate(DbEmailAddress emailAddress) {
			return new EmailAddressCreate {
				SMTPserver=emailAddress.SMTPserver??"",
				EmailUsername=emailAddress.EmailUsername??"",
				ServerPort=emailAddress.ServerPort,
				UseSSL=emailAddress.UseSSL,
				SenderAddress=emailAddress.SenderAddress??"",
				Pop3ServerIncoming=emailAddress.Pop3ServerIncoming??"",
				ServerPortIncoming=emailAddress.ServerPortIncoming,
				UserNum=KeyOrNull(emailAddress.UserNum),
				DownloadInbox=emailAddress.DownloadInbox,
				QueryString=emailAddress.QueryString??"",
				AuthenticationType=emailAddress.AuthenticationType.ToString(),
			};
		}

		public static EmailAddressUpdate ToUpdate(DbEmailAddress emailAddress,out List<string> listNullFields) {
			listNullFields=new List<string>();
			EmailAddressUpdate emailAddressUpdate=new EmailAddressUpdate {
				SMTPserver=emailAddress.SMTPserver??"",
				EmailUsername=emailAddress.EmailUsername??"",
				ServerPort=emailAddress.ServerPort,
				UseSSL=emailAddress.UseSSL,
				SenderAddress=emailAddress.SenderAddress??"",
				Pop3ServerIncoming=emailAddress.Pop3ServerIncoming??"",
				ServerPortIncoming=emailAddress.ServerPortIncoming,
				UserNum=KeyOrNull(emailAddress.UserNum),
				DownloadInbox=emailAddress.DownloadInbox,
				QueryString=emailAddress.QueryString??"",
				AuthenticationType=emailAddress.AuthenticationType.ToString(),
			};
			AddNullField(listNullFields,"UserNum",emailAddressUpdate.UserNum==null);
			return emailAddressUpdate;
		}

		///<summary>An update's body with its nulls, by the names of the fields.</summary>
		private static JsonObject ToBody(object update,List<string>? listNullFields=null) {
			JsonObject jsonObject=JsonSerializer.SerializeToNode(update,update.GetType(),ApiJson.Options)!.AsObject();
			listNullFields?.ForEach(x => jsonObject[x]=null);
			return jsonObject;
		}

		private static DbEmailAddress ToDb(EmailAddress emailAddress) {
			return new DbEmailAddress { EmailAddressNum=emailAddress.EmailAddressNum??0,SMTPserver=emailAddress.SMTPserver??"",EmailUsername=emailAddress.EmailUsername??"",
				ServerPort=emailAddress.ServerPort??0,UseSSL=emailAddress.UseSSL??false,SenderAddress=emailAddress.SenderAddress??"",Pop3ServerIncoming=emailAddress.Pop3ServerIncoming??"",
				ServerPortIncoming=emailAddress.ServerPortIncoming??0,UserNum=emailAddress.UserNum??0,DownloadInbox=emailAddress.DownloadInbox??false,QueryString=emailAddress.QueryString??"",
				AuthenticationType=ParseEnum(emailAddress.AuthenticationType,OAuthType.None) };
		}

		private static DbEmailTemplate ToDb(EmailTemplate emailTemplate) {
			return new DbEmailTemplate { EmailTemplateNum=emailTemplate.EmailTemplateNum??0,Description=emailTemplate.Description??"",Subject=emailTemplate.Subject??"",
				BodyText=emailTemplate.BodyText??"",TemplateType=ParseEnum(emailTemplate.TemplateType,EmailType.Regular) };
		}

		private static DbEmailAutograph ToDb(EmailAutograph emailAutograph) {
			return new DbEmailAutograph { EmailAutographNum=emailAutograph.EmailAutographNum??0,Description=emailAutograph.Description??"",EmailAddress=emailAutograph.EmailAddress??"",
				AutographText=emailAutograph.AutographText??"" };
		}
		#endregion Mapping

		#region Messages
		///<summary>EmailMessages.Insert: records the message and its attachments (createEmailMessage).</summary>
		public static long InsertMessage(DbEmailMessage emailMessage) {
			EmailApiClient emailApiClient=GetClient();
			MoveUnallocatedAttaches(emailApiClient,emailMessage.Attachments);
			bool isChanged=false;
			void SaveChange(EmailMessage emailMessageFirst) {//what was typed since a try without an answer
				isChanged=true;
				emailMessage.EmailMessageNum=emailMessageFirst.EmailMessageNum??0;
				UpdateMessage(emailMessage,isAttachmentSyncNeeded:true);
			}
			EmailMessage emailMessageApi=emailApiClient.CreateMessage(emailMessage,ToCreate(emailMessage),
				IsEditable(emailMessage.SentOrReceived) ? SaveChange : (Action<EmailMessage>?)null);//the text of any other can't be changed: the API refuses it, and staff are told
			if(!isChanged) {
				CopyRecorded(emailMessageApi,emailMessage);
			}
			return emailMessage.EmailMessageNum;
		}

		///<summary>A message that can still be changed: a draft, or one whose sending failed.</summary>
		internal static bool IsEditable(EmailSentOrReceived emailSentOrReceived) {
			return emailSentOrReceived==EmailSentOrReceived.Neither || emailSentOrReceived==EmailSentOrReceived.SendFailed;
		}

		///<summary>For the window that opens a draft: the message as it is stored now, with the state that its save names (DbEmailMessage.ETagOpened). What the window shows and that state are of one answer.
		///Nothing is asked for a message whose text is closed, or one that was read through the API already.</summary>
		public static void Open(DbEmailMessage emailMessage) {
			emailMessage.HideInOpened=emailMessage.HideIn;
			if(emailMessage.EmailMessageNum==0 || !IsEditable(emailMessage.SentOrReceived) || !string.IsNullOrEmpty(emailMessage.ETagOpened)) {
				return;
			}
			ApiResponse<EmailMessage> apiResponse=GetClient().GetMessage(emailMessage.EmailMessageNum);
			EmailMessage emailMessageApi=apiResponse.Value!;
			emailMessage.SentOrReceived=ParseEnum(emailMessageApi.SentOrReceived,emailMessage.SentOrReceived);
			emailMessage.IsSendInDoubt=emailMessageApi.IsSendInDoubt??false;
			emailMessage.FailReason=emailMessageApi.FailReason??"";
			emailMessage.FromAddress=emailMessageApi.FromAddress??"";
			emailMessage.ToAddress=emailMessageApi.ToAddress??"";
			emailMessage.CcAddress=emailMessageApi.CcAddress??"";
			emailMessage.BccAddress=emailMessageApi.BccAddress??"";
			emailMessage.Subject=emailMessageApi.Subject??"";
			emailMessage.BodyText=emailMessageApi.BodyText??"";
			emailMessage.HtmlType=ParseEnum(emailMessageApi.HtmlType,emailMessage.HtmlType);
			emailMessage.HideIn=FromHideIn(emailMessageApi.HideIn);
			emailMessage.HideInOpened=emailMessage.HideIn;
			emailMessage.PatNum=emailMessageApi.PatNum??0;
			emailMessage.PatNumSubj=emailMessageApi.PatNumSubj??0;
			emailMessage.AptNum=emailMessageApi.AptNum??0;
			emailMessage.ETagOpened=apiResponse.ETag;
		}

		///<summary>For a window that stays open after its own save or send, which changed the message: the state from which its next save starts. Without an answer that save reads the state itself.</summary>
		public static void OpenAgain(DbEmailMessage emailMessage) {
			emailMessage.ETagOpened="";
			if(emailMessage.EmailMessageNum==0) {
				return;
			}
			try {
				emailMessage.ETagOpened=GetClient().GetMessage(emailMessage.EmailMessageNum).ETag;
			}
			catch(ApiException) {
				//The next save says so, if it still holds.
			}
		}

		///<summary>After a refused save of a draft: what somebody else did with it since the window opened it, in the user's words. Never the other one's text.</summary>
		public static string GetTextOfChange(long emailMessageNum) {
			try {
				EmailMessage emailMessageApi=GetClient().GetMessage(emailMessageNum).Value!;
				if(emailMessageApi.IsSendInDoubt==true) {//so it stands while the server hands it over, too
					return Lans.g("FormEmailMessageEdit","This message is being sent on another computer, or may have been sent. Yours was neither saved nor sent.");
				}
				if(!IsEditable(ParseEnum(emailMessageApi.SentOrReceived,EmailSentOrReceived.Neither))) {
					return Lans.g("FormEmailMessageEdit","This message was sent on another computer since you opened it. Yours was neither saved nor sent.");
				}
			}
			catch(ApiException ex) when(ex.Status==404) {
				return Lans.g("FormEmailMessageEdit","This message was deleted on another computer since you opened it. Yours was neither saved nor sent.");
			}
			catch(ApiException) {
				//That it was changed is known.
			}
			return Lans.g("FormEmailMessageEdit","This message was changed on another computer since you opened it. Yours was neither saved nor sent.");
		}

		///<summary>Whether a save was refused because somebody else changed, sent or deleted the draft since a window opened it.</summary>
		public static bool IsChangedElsewhere(ApiException apiException) {
			return apiException is ApiPreconditionFailedException || (apiException.Status==404 && (apiException.OperationId==ApiOperations.UpdateEmailMessage.OperationId
				|| apiException.OperationId==ApiOperations.GetEmailMessage.OperationId));
		}

		///<summary>EmailMessages.Update: every field of a draft or of a message whose sending failed (updateEmailMessage), then the attachments when isAttachmentSyncNeeded (setEmailMessageAttachments).
		///From a window with the ETag of its opening (ETagOpened): what somebody else changed since is refused (ApiPreconditionFailedException), never written over. Otherwise the ETag is read first. Of a
		///message that was sent or received only where it is hidden: the API refuses its text, addresses, state and attachments (422
		///message_not_editable). isOnlyHiding: nothing else was changed, so nothing else is sent; the Email Inbox holds only the start of the text.
		///The text of a message that may have been sent is closed in its window too.</summary>
		public static void UpdateMessage(DbEmailMessage emailMessage,bool isAttachmentSyncNeeded,bool isOnlyHiding=false) {
			EmailApiClient emailApiClient=GetClient();
			if(isOnlyHiding || emailMessage.IsSendInDoubt || !IsEditable(emailMessage.SentOrReceived)) {
				ApiResponse<EmailMessage> apiResponse=emailApiClient.GetMessage(emailMessage.EmailMessageNum);
				//Its state changes when it is read, so what is compared is the one field that is saved.
				HideInFlags hideInFlagsStored=FromHideIn(apiResponse.Value!.HideIn);
				if(emailMessage.HideInOpened!=null && hideInFlagsStored!=FromHideIn(ToHideIn(emailMessage.HideInOpened.Value)) && hideInFlagsStored!=FromHideIn(ToHideIn(emailMessage.HideIn))) {
					throw new ApiPreconditionFailedException(ApiOperations.UpdateEmailMessage.OperationId,"precondition_failed","","message");
				}
				emailApiClient.UpdateMessage(emailMessage.EmailMessageNum,apiResponse.ETag,new EmailMessageUpdate { HideIn=ToHideIn(emailMessage.HideIn) });
				return;
			}
			EmailMessageUpdate emailMessageUpdate=ToUpdate(emailMessage,out List<string> listNullFields);
			string eTag=string.IsNullOrEmpty(emailMessage.ETagOpened) ? emailApiClient.GetMessage(emailMessage.EmailMessageNum).ETag : emailMessage.ETagOpened;
			eTag=emailApiClient.UpdateMessage(emailMessage.EmailMessageNum,eTag,emailMessageUpdate,listNullFields).ETag;
			emailMessage.ETagOpened=isAttachmentSyncNeeded ? "" : eTag;
			if(isAttachmentSyncNeeded) {
				MoveUnallocatedAttaches(emailApiClient,emailMessage.Attachments);
				emailApiClient.SetAttachments(emailMessage.EmailMessageNum,ToAttachSources(emailMessage.Attachments));
				for(int i=0;i<(emailMessage.Attachments?.Count??0);i++) {
					emailMessage.Attachments![i].EmailMessageNum=emailMessage.EmailMessageNum;
				}
			}
		}

		///<summary>EmailMessages.UpdateSentOrReceivedRead and Unread (setEmailMessageRead). Returns the state the API recorded.</summary>
		public static EmailSentOrReceived SetRead(DbEmailMessage emailMessage,bool isRead) {
			EmailMessage emailMessageApi=GetClient().SetRead(emailMessage.EmailMessageNum,isRead);
			return ParseEnum(emailMessageApi.SentOrReceived,emailMessage.SentOrReceived);
		}

		///<summary>EmailMessages.UpdatePatNum (setEmailMessagePatient; the API moves the message's summaries of care with it).</summary>
		public static void SetPatient(DbEmailMessage emailMessage) {
			GetClient().SetPatient(emailMessage.EmailMessageNum,emailMessage.PatNum);
		}

		///<summary>EmailMessages.Delete (deleteEmailMessage). A message already gone is not an error, as the program's DELETE was not. eTagOpened: of the window that shows a draft; one that
		///somebody else changed since is refused.</summary>
		public static void DeleteMessage(long emailMessageNum,string? eTagOpened=null) {
			EmailApiClient emailApiClient=GetClient();
			try {
				emailApiClient.DeleteMessage(emailMessageNum,string.IsNullOrEmpty(eTagOpened) ? emailApiClient.GetMessage(emailMessageNum).ETag : eTagOpened);
			}
			catch(ApiException ex) when(ex.Status==404) {
				//Deleted meanwhile.
			}
		}

		///<summary>EmailMessages.DeleteBeforeDate (deleteEmailMessagesBefore). Returns how many were deleted.</summary>
		public static long DeleteBefore(DateTime dateCutoff) {
			return GetClient().DeleteBefore(PracticeClock.ToApiOrByThisComputer(dateCutoff)??DateTimeOffset.MinValue);
		}

		///<summary>EmailMessages.SendEmail (sendEmailMessage): sends from emailAddress for the purpose, signed or Direct, and copies what the API
		///recorded onto emailMessage. Throws ApplicationException with the API's reason when the mail service refused it (the message is recorded
		///SendFailed, as the program recorded it); EmailSendRefusedException for a refusal the windows answer (address not ready, opted out, do not
		///contact); ODException when a picture of the message is not in the e-mail pictures (EmailPictures.Check; nothing sent or recorded); ApiException
		///otherwise. EmailSendInDoubtException when the message may have gone. funcConfirmSendAgain: asked when the message may have gone with an earlier
		///send; ApiConfirmDeclinedException for a No. Without it, it isn't sent again (EmailSendInDoubtException).</summary>
		public static void Send(DbEmailMessage emailMessage,DbEmailAddress emailAddress,EmailPurpose emailPurpose,bool isSigned,bool isDirect,
			Func<bool>? funcConfirmSendAgain=null)
		{
			if(emailAddress==null || emailAddress.EmailAddressNum==0) {
				throw new ApplicationException(Lans.g("EmailMessages","No e-mail address in e-mail setup was chosen to send from."));
			}
			EmailPictures.Check(emailMessage);
			EmailApiClient emailApiClient=GetClient();
			MoveUnallocatedAttaches(emailApiClient,emailMessage.Attachments);
			EmailMessage emailMessageApi;
			try {
				emailMessageApi=SendAsking(emailApiClient,ToSend(emailMessage,emailAddress.EmailAddressNum,emailPurpose,isSigned,isDirect),funcConfirmSendAgain);
			}
			catch(ApiException ex) when(EmailSendRefusedException.IsRefusal(ex)) {
				throw new EmailSendRefusedException(ex,emailAddress.EmailAddressNum,emailMessage.PatNum);
			}
			CopyRecorded(emailMessageApi,emailMessage);
			if(emailMessage.IsSendInDoubt) {
				throw new EmailSendInDoubtException();
			}
			if(emailMessage.SentOrReceived==EmailSentOrReceived.SendFailed) {
				throw new ApplicationException(emailMessage.FailReason);
			}
		}

		///<summary>Never sends a message again that may have gone unless the user says so.</summary>
		private static EmailMessage SendAsking(EmailApiClient emailApiClient,EmailMessageSend emailMessageSend,Func<bool>? funcConfirmSendAgain) {
			try {
				return emailApiClient.SendMessage(emailMessageSend,NewKey());
			}
			catch(ApiException ex) when(ex.Code==SetupLists.SetupListCalls.CodeConfirmRequired && ex.ConfirmReason==EmailApiClient.ReasonSendInDoubt) {
				if(funcConfirmSendAgain==null) {
					throw new EmailSendInDoubtException();
				}
				if(!funcConfirmSendAgain()) {
					throw new SetupLists.ApiConfirmDeclinedException(ex);
				}
			}
			emailMessageSend.Confirm=new List<string> { EmailApiClient.ReasonSendInDoubt };
			return emailApiClient.SendMessage(emailMessageSend,NewKey());//another request than the refused one: a key of its own
		}

		///<summary>The Inbox's download of one address (receiveEmailMessages).</summary>
		public static EmailReceiveResult Receive(long emailAddressNum,int waitSeconds) {
			return GetClient().Receive(emailAddressNum,waitSeconds);
		}
		#endregion Messages

		#region Attachments
		///<summary>EmailAttaches.CreateAttach for an outgoing file: the API gives its name in the e-mail attachments folder (allocateEmailAttach), then
		///the file is written there, as the program wrote it. The name is checked: a relative path under Out, nothing else.</summary>
		public static DbEmailAttach CreateOutboundAttach(string displayedFileName,byte[] byteArrayData) {
			if(string.IsNullOrEmpty(displayedFileName)) {
				displayedFileName="attach";
			}
			if(EmailAttachStore.IsOn) {//READS-SETUP: the file itself goes to the API
				return new DbEmailAttach { DisplayedFileName=displayedFileName,ActualFileName=EmailAttachStore.Give(GetClient(),displayedFileName,byteArrayData,Guid.NewGuid()) };
			}
			EmailAttachAllocation emailAttachAllocation=GetClient().AllocateAttach(displayedFileName);
			string actualFileName=ToProgramFileName(CheckAllocatedName(emailAttachAllocation.ActualFileName));
			string attachFilePath=FileAtoZ.CombinePaths(EmailAttaches.GetAttachPath(),actualFileName);
			if(FileAtoZ.Exists(attachFilePath)) {
				throw new ApplicationException("Email attachment could not be saved because a file with the same name already exists.");
			}
			CreateFolderFor(attachFilePath);
			FileAtoZ.WriteAllBytes(attachFilePath,byteArrayData);
			DbEmailAttach emailAttach=new DbEmailAttach();
			emailAttach.DisplayedFileName=displayedFileName;
			emailAttach.ActualFileName=actualFileName;
			return emailAttach;
		}

		///<summary>The API's name ("Out/name") as the program keeps it: joined with the file store's separator, as EmailAttaches.CreateAttach did.
		///</summary>
		public static string ToProgramFileName(string apiFileName) {
			string[] arrayParts=apiFileName.Split('/');
			return FileAtoZ.CombinePaths(arrayParts[0],arrayParts[1]);
		}

		///<summary>The Out folder on a local file store, made when missing as EmailAttaches.CreateAttach makes it (cloud storage has no folders).
		///</summary>
		private static void CreateFolderFor(string filePath) {
			if(CloudStorage.IsCloudStorage) {
				return;
			}
			string? folder=System.IO.Path.GetDirectoryName(filePath);
			if(!string.IsNullOrEmpty(folder)) {
				System.IO.Directory.CreateDirectory(folder);
			}
		}

		///<summary>Whether an attachment's file is in the In or Out folder under one name, as the API and EmailAttaches.CreateAttach name them.</summary>
		public static bool IsInSubfolder(string actualFileName) {
			string[] arrayParts=ToApiFileName(actualFileName).Split('/');
			return arrayParts.Length==2 && (arrayParts[0]=="Out" || arrayParts[0]=="In") && arrayParts[1]!="";
		}

		///<summary>An outgoing file a compose window wrote at the attachments folder's root under its own name (a receipt, a statement, a sheet, a
		///treatment plan, the clinical summary) is moved to the name the API gives (allocateEmailAttach) before the message is recorded or sent, so
		///every file the API records is one it named. Attachments already recorded, or already in In or Out, are left as they are.</summary>
		public static void MoveUnallocatedAttaches(EmailApiClient emailApiClient,List<DbEmailAttach>? listEmailAttaches) {
			if(listEmailAttaches==null) {
				return;
			}
			string? attachPath=null;//read only when a file is moved
			foreach(DbEmailAttach emailAttach in listEmailAttaches) {
				if(emailAttach.EmailAttachNum!=0 || string.IsNullOrEmpty(emailAttach.ActualFileName) || IsInSubfolder(emailAttach.ActualFileName)) {
					continue;
				}
				string pathOld=StoredFiles.GetAttachPath(emailAttach);
				string displayedFileName=string.IsNullOrEmpty(emailAttach.DisplayedFileName) ? System.IO.Path.GetFileName(emailAttach.ActualFileName)
					: emailAttach.DisplayedFileName;
				if(EmailAttachStore.IsOn) {//READS-SETUP: the window wrote it into a folder of this computer
					byte[] arrayFile=System.IO.File.ReadAllBytes(pathOld);
					emailAttach.ActualFileName=EmailAttachStore.Give(emailApiClient,displayedFileName,arrayFile,EmailAttachStore.MakeFileKey(emailAttach.ActualFileName,arrayFile));
					System.IO.File.Delete(pathOld);
					continue;
				}
				EmailAttachAllocation emailAttachAllocation=emailApiClient.AllocateAttach(displayedFileName);
				string actualFileName=ToProgramFileName(CheckAllocatedName(emailAttachAllocation.ActualFileName));
				attachPath??=EmailAttaches.GetAttachPath();
				string filePathNew=FileAtoZ.CombinePaths(attachPath,actualFileName);
				CreateFolderFor(filePathNew);
				FileAtoZ.Move(pathOld,filePathNew);
				emailAttach.ActualFileName=actualFileName;
			}
		}

		///<summary>The allocated name if it is a relative path inside Out with no parent steps; throws ApiException otherwise (an answer this program
		///does not write a file for).</summary>
		public static string CheckAllocatedName(string actualFileName) {
			string name=(actualFileName??"").Replace('\\','/');
			string[] arrayParts=name.Split('/');
			bool isValid=arrayParts.Length==2 && arrayParts[0]=="Out" && CodeBase.PathInside.IsFileName(arrayParts[1])
				&& arrayParts[1].IndexOfAny(System.IO.Path.GetInvalidFileNameChars())<0 && !name.Contains(':');
			if(!isValid) {
				throw new ApiException(ApiOperations.AllocateEmailAttach.OperationId,200,"invalid_answer","",
					"The OpenPMS API gave an attachment name this program does not write a file for.");
			}
			return name;
		}

		///<summary>EmailAttaches.Sync for a template's attachments: new ones recorded with the template (createEmailAttach), removed ones deleted. listEmailAttachesOld gets each that is recorded, so one stored before a
		///refusal can still be taken away.</summary>
		public static void SyncTemplateAttaches(long emailTemplateNum,List<DbEmailAttach> listEmailAttachesNew,List<DbEmailAttach> listEmailAttachesOld) {
			EmailApiClient emailApiClient=GetClient();
			foreach(DbEmailAttach emailAttach in listEmailAttachesNew.Where(x => x.EmailAttachNum==0)) {
				EmailAttach emailAttachApi=emailApiClient.CreateAttach(emailAttach,new EmailAttachCreate { EmailTemplateNum=emailTemplateNum,
					DisplayedFileName=emailAttach.DisplayedFileName??"",ActualFileName=ToApiFileName(emailAttach.ActualFileName) });
				emailAttach.EmailAttachNum=emailAttachApi.EmailAttachNum??0;
				emailAttach.EmailTemplateNum=emailTemplateNum;
				listEmailAttachesOld.Add(emailAttach);
			}
			HashSet<long> hashSetKept=new HashSet<long>(listEmailAttachesNew.Select(x => x.EmailAttachNum));
			foreach(DbEmailAttach emailAttach in listEmailAttachesOld.Where(x => x.EmailAttachNum!=0 && !hashSetKept.Contains(x.EmailAttachNum))) {
				try {
					ApiResponse<EmailAttach> apiResponse=emailApiClient.GetAttach(emailAttach.EmailAttachNum);
					emailApiClient.DeleteAttach(emailAttach.EmailAttachNum,apiResponse.ETag);
				}
				catch(ApiException ex) when(ex.Status==404) {
					//Deleted meanwhile.
				}
			}
		}
		#endregion Attachments

		#region Addresses, templates, autographs
		public static long InsertAddress(DbEmailAddress emailAddress) {
			EmailAddress emailAddressApi=GetClient().CreateAddress(emailAddress,ToCreate(emailAddress),x => {//what was changed since a try without an answer
				emailAddress.EmailAddressNum=x.EmailAddressNum??0;
				UpdateAddress(emailAddress,null);
			});
			emailAddress.EmailAddressNum=emailAddressApi.EmailAddressNum??0;
			return emailAddress.EmailAddressNum;
		}

		///<summary>What was changed since emailAddressOld, the window's last reading; whatever else somebody changed since stays (ChangedFields.Save). Null, for a caller without a window: what differs from
		///the address as it is stored. Never the credentials (the password through setEmailAddressPassword, a sign-in through startEmailAddressSignIn). funcAskSecrets: asks for the password when a server is
		///changed, then goes with the save (SecretsAgain.Save).</summary>
		public static void UpdateAddress(DbEmailAddress emailAddress,DbEmailAddress? emailAddressOld,Func<IReadOnlyList<SecretNeeded>,IReadOnlyList<string>?>? funcAskSecrets=null) {
			EmailApiClient emailApiClient=GetClient();
			(DbEmailAddress,string) Read() {
				ApiResponse<EmailAddress> apiResponse=emailApiClient.GetAddress(emailAddress.EmailAddressNum);
				return (ToDb(apiResponse.Value!),apiResponse.ETag);
			}
			DbEmailAddress emailAddressBefore=emailAddressOld??Read().Item1;
			SecretsAgain.Save(dictTyped => ChangedFields.Save(emailAddress,emailAddressBefore,"e-mail address",ApiOperations.UpdateEmailAddress,
				x => ToBody(ToUpdate(x,out List<string> listNullFields),listNullFields),Read,(body,eTag) => {
					if(dictTyped.TryGetValue(nameof(EmailAddressUpdate.Password),out string? password)) {
						body[nameof(EmailAddressUpdate.Password)]=password;
					}
					return ToDb(emailApiClient.UpdateAddress(emailAddress.EmailAddressNum,eTag,body));
				}),funcAskSecrets);
		}

		public static void DeleteAddress(long emailAddressNum) {
			EmailApiClient emailApiClient=GetClient();
			ApiResponse<EmailAddress> apiResponse;
			try {
				apiResponse=emailApiClient.GetAddress(emailAddressNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return;
			}
			emailApiClient.DeleteAddress(emailAddressNum,apiResponse.ETag);
		}

		public static long InsertTemplate(DbEmailTemplate emailTemplate) {
			EmailTemplate emailTemplateApi=GetClient().CreateTemplate(emailTemplate,new EmailTemplateCreate { Description=emailTemplate.Description??"",
				Subject=emailTemplate.Subject??"",BodyText=emailTemplate.BodyText??"",TemplateType=emailTemplate.TemplateType.ToString() },x => {
					emailTemplate.EmailTemplateNum=x.EmailTemplateNum??0;
					UpdateTemplate(emailTemplate,ToDb(GetClient().GetTemplate(emailTemplate.EmailTemplateNum).Value!));
				});
			emailTemplate.EmailTemplateNum=emailTemplateApi.EmailTemplateNum??0;
			return emailTemplate.EmailTemplateNum;
		}

		///<summary>What was changed since emailTemplateOld, the window's last reading (ChangedFields.Save).</summary>
		public static void UpdateTemplate(DbEmailTemplate emailTemplate,DbEmailTemplate emailTemplateOld) {
			EmailApiClient emailApiClient=GetClient();
			ChangedFields.Save(emailTemplate,emailTemplateOld,"e-mail template",ApiOperations.UpdateEmailTemplate,
				x => ToBody(new EmailTemplateUpdate { Description=x.Description??"",Subject=x.Subject??"",BodyText=x.BodyText??"",TemplateType=x.TemplateType.ToString() }),() => {
					ApiResponse<EmailTemplate> apiResponse=emailApiClient.GetTemplate(emailTemplate.EmailTemplateNum);
					return (ToDb(apiResponse.Value!),apiResponse.ETag);
				},(body,eTag) => ToDb(emailApiClient.UpdateTemplate(emailTemplate.EmailTemplateNum,eTag,body)));
		}

		public static void DeleteTemplate(long emailTemplateNum) {
			EmailApiClient emailApiClient=GetClient();
			try {
				ApiResponse<EmailTemplate> apiResponse=emailApiClient.GetTemplate(emailTemplateNum);
				emailApiClient.DeleteTemplate(emailTemplateNum,apiResponse.ETag);
			}
			catch(ApiException ex) when(ex.Status==404) {
				//Deleted meanwhile.
			}
		}

		public static long InsertAutograph(DbEmailAutograph emailAutograph) {
			EmailAutograph emailAutographApi=GetClient().CreateAutograph(emailAutograph,new EmailAutographCreate { Description=emailAutograph.Description??"",
				EmailAddress=emailAutograph.EmailAddress??"",AutographText=emailAutograph.AutographText??"" },x => {
					emailAutograph.EmailAutographNum=x.EmailAutographNum??0;
					UpdateAutograph(emailAutograph,ToDb(GetClient().GetAutograph(emailAutograph.EmailAutographNum).Value!));
				});
			emailAutograph.EmailAutographNum=emailAutographApi.EmailAutographNum??0;
			return emailAutograph.EmailAutographNum;
		}

		///<summary>What was changed since emailAutographOld, the window's last reading (ChangedFields.Save).</summary>
		public static void UpdateAutograph(DbEmailAutograph emailAutograph,DbEmailAutograph emailAutographOld) {
			EmailApiClient emailApiClient=GetClient();
			ChangedFields.Save(emailAutograph,emailAutographOld,"autograph",ApiOperations.UpdateEmailAutograph,
				x => ToBody(new EmailAutographUpdate { Description=x.Description??"",EmailAddress=x.EmailAddress??"",AutographText=x.AutographText??"" }),() => {
					ApiResponse<EmailAutograph> apiResponse=emailApiClient.GetAutograph(emailAutograph.EmailAutographNum);
					return (ToDb(apiResponse.Value!),apiResponse.ETag);
				},(body,eTag) => ToDb(emailApiClient.UpdateAutograph(emailAutograph.EmailAutographNum,eTag,body)));
		}

		public static void DeleteAutograph(long emailAutographNum) {
			EmailApiClient emailApiClient=GetClient();
			try {
				ApiResponse<EmailAutograph> apiResponse=emailApiClient.GetAutograph(emailAutographNum);
				emailApiClient.DeleteAutograph(emailAutographNum,apiResponse.ETag);
			}
			catch(ApiException ex) when(ex.Status==404) {
				//Deleted meanwhile.
			}
		}
		#endregion Addresses, templates, autographs

		#region Database Maintenance
		///<summary>One of Database Maintenance's e-mail fixes or tools, run by the API (runEmailMaintenance, Fix). Returns the log line as the
		///program's method returned it: empty when nothing changed and verbose is false.</summary>
		public static string RunMaintenance(string name,bool verbose) {
			RunEmailMaintenanceResponse runEmailMaintenanceResponse=GetClient().RunMaintenance(name,isFix:true);
			if(runEmailMaintenanceResponse.Count==0 && !verbose) {
				return "";
			}
			string log=runEmailMaintenanceResponse.Log??"";
			if(log!="" && !log.EndsWith("\r\n",StringComparison.Ordinal)) {
				log+="\r\n";
			}
			return log;
		}
		#endregion Database Maintenance

		#region Direct
		///<summary>The name a message from this address is signed as (the address, or its domain for a domain-bound certificate), or "" when the
		///practice's key store holds no valid signing certificate for it, or the API can't be asked (logged).</summary>
		public static string GetSigningSubject(string emailUsername) {
			string address=EmailMessages.GetAddressSimple(emailUsername??"");
			DbEmailAddress? emailAddress=EmailAddresses.GetFirstOrDefault(x => string.Equals(EmailMessages.GetAddressSimple(x.EmailUsername??""),address,
				StringComparison.OrdinalIgnoreCase));
			if(emailAddress==null || !address.Contains("@")) {
				return "";
			}
			if(!GroupPermissions.HasPermission(Security.CurUser,EnumPermType.EmailSend,0) && !GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Setup,0)) {//from memory
				return "";//the API tells the name to those only; who just writes a draft sends nothing
			}
			List<EmailCertificate> listEmailCertificates;
			try {
				listEmailCertificates=GetClient().ListCertificates(emailAddress.EmailAddressNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("Signing certificate not read for EmailAddressNum "+emailAddress.EmailAddressNum+": "+ex.ToLogLine());
				return "";
			}
			EmailCertificate? emailCertificate=listEmailCertificates.FirstOrDefault(x => (x.Purpose=="Signing" || x.Purpose=="Both") && x.IsValidToday!=false);
			if(emailCertificate==null) {
				return "";
			}
			return emailCertificate.Binding=="Domain" ? address.Substring(address.IndexOf('@')+1) : address;
		}

		///<summary>EmailMessages.GetReceiverUntrustedCount through the API (getEmailTrust): -1 when the address is trusted, else how many of its
		///certificates are not (0 when none was found), as the program counted.</summary>
		public static int GetUntrustedCount(string address) {
			EmailTrustListItemsItem? item=GetClient().GetTrust(new[] { address }).FirstOrDefault();
			if(item==null) {
				return 0;
			}
			return item.Trusted ? -1 : item.UntrustedCount;
		}

		///<summary>EmailMessages.TryAddTrustDirect through the API (trustEmailCorrespondent by address). True when the address is trusted now, false when no
		///certificate of it was found, which the API refuses and each window says in its own words.</summary>
		public static bool TrustAddress(string address) {
			EmailTrustListItemsItem? item;
			try {
				item=GetClient().Trust(address,null).FirstOrDefault();
			}
			catch(ApiException ex) when(ex.Status==422 && ex.Code==EmailApiClient.CodeNoCertificateFound) {
				return false;
			}
			return item!=null && item.Trusted;
		}
		#endregion Direct
	}
}
