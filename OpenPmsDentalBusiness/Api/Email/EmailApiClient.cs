// OS-EMAIL (docs/specs/od-service-jobs-api.md, section 6): the e-mail area's operations of the OpenPMS API, one method each. The API is the one
// writer of the e-mail tables, sends and receives every address's mail and keeps every credential (OpenPMS-Dental-API 65ee37f, 1db2b33, 426ff72).
// Message bodies, addresses and passwords are patient data or secrets: never logged; only operation names, numbers and states are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>The e-mail area's operations through one session (funcSession: ApiConnection.GetSession in the program, a test's session in the tests).
	///Synchronous: the business methods call it as they called the database. Throws ApiException (its kinds) for a refusal or the API down.</summary>
	public sealed class EmailApiClient {
		///<summary>The resource and the feature a server lists when it serves the whole e-mail area (the specification's EmailArea on /emailmessages).
		///</summary>
		public const string ResourcePath="/emailmessages";
		public const string FeatureEmailArea="EmailArea";
		///<summary>Whether runEmailMaintenance takes DatesNoZeros.</summary>
		public const string FeatureEmailDateCheck="EmailDateCheck";
		///<summary>The codes of the refusals the windows answer themselves.</summary>
		public const string CodeAddressNotReady="address_not_ready";
		public const string CodeOptedOut="opted_out";
		public const string CodeDoNotContact="do_not_contact";
		public const string CodeConsentUnknown="consent_unknown";
		public const string CodeSendingLimit="sending_limit";
		///<summary>409: the message may have been sent, so it can't get another text, subject, address or file.</summary>
		public const string CodeSendInDoubt="email_send_in_doubt";
		///<summary>The Reason of a 409 confirm_required of sendEmailMessage, and the word that confirms it.</summary>
		public const string ReasonSendInDoubt="send_in_doubt";
		public const string CodeWrongMailbox="wrong_mailbox";
		///<summary>422 of trustEmailCorrespondent: no public certificate is published for the address.</summary>
		public const string CodeNoCertificateFound="no_certificate_found";
		///<summary>409: bulk e-mail (Recall, Confirmation, Reminder, General) is held until the practice sets its unsubscribe page
		///(Comm.Email.UnsubscribePageUrl, OS-OPTOUT).</summary>
		public const string CodeUnsubscribePageNotSet="unsubscribe_page_not_set";
		///<summary>checkEmailRecipients takes at most this many patients in one call.</summary>
		public const int RecipientsMax=1000;
		///<summary>The event the API emits when it records received mail (OpenPMS-Dental-API-Service docs/email-area.md).</summary>
		public const string EventReceived="emailmessage.received";

		///<summary>The operations the program's e-mail area calls (tools/api-client/operations.txt, OS-EMAIL). The area is served when the server lists
		///every one and the feature.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] {
			ApiOperations.GetEmailAddress,ApiOperations.CreateEmailAddress,ApiOperations.UpdateEmailAddress,ApiOperations.DeleteEmailAddress,
			ApiOperations.SetEmailAddressPassword,ApiOperations.StartEmailAddressSignIn,ApiOperations.GetEmailAddressSignIn,
			ApiOperations.CompleteEmailAddressSignIn,ApiOperations.SignOutEmailAddress,ApiOperations.ListEmailAddressCertificates,
			ApiOperations.ImportEmailAddressCertificate,ApiOperations.ListEmailTrustAnchors,ApiOperations.ImportEmailTrustAnchor,ApiOperations.GetEmailTrust,
			ApiOperations.TrustEmailCorrespondent,ApiOperations.ListEmailOAuthClients,ApiOperations.SetEmailOAuthClientSecret,ApiOperations.AllocateEmailAttach,
			ApiOperations.GetEmailAttach,ApiOperations.CreateEmailAttach,ApiOperations.DeleteEmailAttach,ApiOperations.GetEmailAutograph,
			ApiOperations.CreateEmailAutograph,ApiOperations.UpdateEmailAutograph,ApiOperations.DeleteEmailAutograph,ApiOperations.GetEmailTemplate,
			ApiOperations.CreateEmailTemplate,ApiOperations.UpdateEmailTemplate,ApiOperations.DeleteEmailTemplate,ApiOperations.GetEmailMessage,
			ApiOperations.CreateEmailMessage,ApiOperations.UpdateEmailMessage,ApiOperations.DeleteEmailMessage,ApiOperations.SendEmailMessage,
			ApiOperations.CheckEmailRecipients,ApiOperations.ReceiveEmailMessages,ApiOperations.SetEmailMessageRead,ApiOperations.SetEmailMessagePatient,
			ApiOperations.SetEmailMessageAttachments,ApiOperations.DecryptEmailMessage,ApiOperations.ReprocessEmailMessage,
			ApiOperations.DeleteEmailMessagesBefore,ApiOperations.RunEmailMaintenance,
		}.Select(x => x.OperationId).ToArray());

		private readonly Func<ApiSession> _funcSession;

		public EmailApiClient(Func<ApiSession> funcSession) {
			_funcSession=funcSession;
		}

		///<summary>Whether these capabilities serve the e-mail area: the API version, every operation and the feature EmailArea.</summary>
		public static bool IsServed(SystemCapabilities systemCapabilities) {
			return ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) && ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Email);
		}

		///<summary>Whether these capabilities list the maintenance check of the messages' dates.</summary>
		public static bool IsDateCheckServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureEmailDateCheck);
		}

		private ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return _funcSession().Send<T>(apiCall);
		}

		///<summary>Something new. saved, actionChanged: KeptCreates.Send.</summary>
		private T SendNew<T>(object saved,ApiCall apiCall,Func<T,object?> funcReadStored,Action<T>? actionChanged=null) where T:class {
			return Rows.KeptCreates.Send<T>(_funcSession(),saved,apiCall,actionChanged,funcIsThere:x => funcReadStored(x)!=null).Value!;
		}

		private static Dictionary<string,long> Path(string name,long value) {
			return new Dictionary<string,long> { { name,value } };
		}

		private static string Number(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}

		#region Addresses
		public ApiResponse<EmailAddress> GetAddress(long emailAddressNum) {
			return Send<EmailAddress>(new ApiCall(ApiOperations.GetEmailAddress) { PathValues=Path("EmailAddressNum",emailAddressNum) });
		}

		///<summary>saved: the window's row, so that the same one pressed again after a lost answer is there once; also of the other creates. actionChanged: the row was changed since then (KeptCreates.Send).</summary>
		public EmailAddress CreateAddress(object saved,EmailAddressCreate emailAddressCreate,Action<EmailAddress>? actionChanged=null) {
			return SendNew<EmailAddress>(saved,new ApiCall(ApiOperations.CreateEmailAddress) { Body=emailAddressCreate },x => GetAddress(x.EmailAddressNum??0).Value,actionChanged);
		}

		///<summary>body: the fields of EmailAddressUpdate that change (UserNum null: no user).</summary>
		public EmailAddress UpdateAddress(long emailAddressNum,string eTag,JsonObject body) {
			return Send<EmailAddress>(new ApiCall(ApiOperations.UpdateEmailAddress) { PathValues=Path("EmailAddressNum",emailAddressNum),IfMatch=eTag,Body=body }).Value!;
		}

		public void DeleteAddress(long emailAddressNum,string eTag) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEmailAddress) { PathValues=Path("EmailAddressNum",emailAddressNum),IfMatch=eTag });
		}

		///<summary>Write-only: the API keeps the password sealed and never returns it.</summary>
		public EmailAddress SetPassword(long emailAddressNum,string password) {
			return Send<EmailAddress>(new ApiCall(ApiOperations.SetEmailAddressPassword) {
				PathValues=Path("EmailAddressNum",emailAddressNum),
				Body=new SetEmailAddressPasswordRequest { Password=password },
			}).Value!;
		}

		public EmailSignIn StartSignIn(long emailAddressNum,EmailSignInRequest emailSignInRequest) {
			return Send<EmailSignIn>(new ApiCall(ApiOperations.StartEmailAddressSignIn) {
				PathValues=Path("EmailAddressNum",emailAddressNum),
				Body=emailSignInRequest,
			}).Value!;
		}

		public EmailSignIn GetSignIn(long emailAddressNum) {
			return Send<EmailSignIn>(new ApiCall(ApiOperations.GetEmailAddressSignIn) { PathValues=Path("EmailAddressNum",emailAddressNum) }).Value!;
		}

		///<summary>The browser's redirect, forwarded: its state and code, or its error.</summary>
		public EmailSignIn CompleteSignIn(long emailAddressNum,string state,string? code,string? error) {
			return Send<EmailSignIn>(new ApiCall(ApiOperations.CompleteEmailAddressSignIn) {
				PathValues=Path("EmailAddressNum",emailAddressNum),
				Body=new CompleteEmailAddressSignInRequest { State=state,Code=code,Error=error },
			}).Value!;
		}

		public EmailAddress SignOut(long emailAddressNum) {
			return Send<EmailAddress>(new ApiCall(ApiOperations.SignOutEmailAddress) { PathValues=Path("EmailAddressNum",emailAddressNum) }).Value!;
		}

		public List<EmailCertificate> ListCertificates(long emailAddressNum) {
			return Send<EmailCertificateList>(new ApiCall(ApiOperations.ListEmailAddressCertificates) {
				PathValues=Path("EmailAddressNum",emailAddressNum) }).Value!.Items;
		}

		///<summary>pkcs12Base64: the .pfx or .p12 file, base64. isDryRun: the Certificate window's Check (nothing kept).</summary>
		public EmailCertificateImport ImportCertificate(long emailAddressNum,string pkcs12Base64,string password,bool isDryRun,List<string>? listReplaceThumbprints) {
			return Send<EmailCertificateImport>(new ApiCall(ApiOperations.ImportEmailAddressCertificate) {
				PathValues=Path("EmailAddressNum",emailAddressNum),
				Body=new ImportEmailAddressCertificateRequest { Pkcs12=pkcs12Base64,Password=password,DryRun=isDryRun,
					ReplaceThumbprints=listReplaceThumbprints!=null && listReplaceThumbprints.Count>0 ? listReplaceThumbprints : null },
			}).Value!;
		}

		public List<EmailCertificate> ListTrustAnchors() {
			return Send<EmailCertificateList>(new ApiCall(ApiOperations.ListEmailTrustAnchors)).Value!.Items;
		}

		///<summary>certificate: the anchor file's text (PEM) or its bytes base64 (DER).</summary>
		public EmailCertificateImport ImportTrustAnchor(string certificate,bool isDryRun) {
			return Send<EmailCertificateImport>(new ApiCall(ApiOperations.ImportEmailTrustAnchor) {
				Body=new ImportEmailTrustAnchorRequest { Certificate=certificate,DryRun=isDryRun },
			}).Value!;
		}

		public List<EmailTrustListItemsItem> GetTrust(IEnumerable<string> listAddresses) {
			return Send<EmailTrustList>(new ApiCall(ApiOperations.GetEmailTrust) {
				Query=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("Addresses",string.Join(",",listAddresses)) },
			}).Value!.Items;
		}

		///<summary>Trusts a correspondent: by address (its certificate looked up in DNS or LDAP) or by a received message's signature (emailAttachNum of
		///its smime.p7s).</summary>
		public List<EmailTrustListItemsItem> Trust(string? address,long? emailAttachNum) {
			return Send<EmailTrustList>(new ApiCall(ApiOperations.TrustEmailCorrespondent) {
				Body=new TrustEmailCorrespondentRequest { Address=address,EmailAttachNum=emailAttachNum },
			}).Value!.Items;
		}

		public List<EmailOAuthClientListItemsItem> ListOAuthClients() {
			return Send<EmailOAuthClientList>(new ApiCall(ApiOperations.ListEmailOAuthClients)).Value!.Items;
		}

		///<summary>provider: "Google" or "Microsoft". Write-only: kept sealed by the API.</summary>
		public List<EmailOAuthClientListItemsItem> SetOAuthClientSecret(string provider,string clientSecret) {
			return Send<EmailOAuthClientList>(new ApiCall(ApiOperations.SetEmailOAuthClientSecret) {
				Body=new SetEmailOAuthClientSecretRequest { Provider=provider,ClientSecret=clientSecret },
			}).Value!.Items;
		}
		#endregion Addresses

		#region Attachments, autographs, templates
		///<summary>A new attachment file's name in the e-mail attachments folder (Out); the caller writes the file there.</summary>
		public EmailAttachAllocation AllocateAttach(string displayedFileName) {
			return Send<EmailAttachAllocation>(new ApiCall(ApiOperations.AllocateEmailAttach) {
				Body=new AllocateEmailAttachRequest { DisplayedFileName=displayedFileName },
			}).Value!;
		}

		///<summary>A new attachment's file, which the API names and stores (EmailAttachStore).</summary>
		public EmailAttachFileStored UploadAttach(string displayedFileName,byte[] arrayFile,Guid fileKey) {
			return ImagesArea.ImagesCalls.SendFile<EmailAttachFileStored>(_funcSession(),ImagesArea.ImagesCalls.MakeFileCall(ApiOperations.UploadEmailAttach,"Attach",
				new System.Text.Json.Nodes.JsonObject { ["DisplayedFileName"]=displayedFileName },arrayFile,fileKey,null)).Value!;
		}

		///<summary>An attachment's file, as it is stored.</summary>
		public void GetAttachFile(long emailAttachNum,System.IO.Stream stream) {
			_funcSession().SendForFile(new ApiCall(ApiOperations.GetEmailAttachFile) { PathValues=Path("EmailAttachNum",emailAttachNum),Timeout=TimeSpan.FromMinutes(10) },stream,long.MaxValue);
		}

		public ApiResponse<EmailAttach> GetAttach(long emailAttachNum) {
			return Send<EmailAttach>(new ApiCall(ApiOperations.GetEmailAttach) { PathValues=Path("EmailAttachNum",emailAttachNum) });
		}

		public EmailAttach CreateAttach(object saved,EmailAttachCreate emailAttachCreate) {
			return SendNew<EmailAttach>(saved,new ApiCall(ApiOperations.CreateEmailAttach) { Body=emailAttachCreate },x => GetAttach(x.EmailAttachNum??0).Value);
		}

		public void DeleteAttach(long emailAttachNum,string eTag) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEmailAttach) { PathValues=Path("EmailAttachNum",emailAttachNum),IfMatch=eTag });
		}

		public ApiResponse<EmailAutograph> GetAutograph(long emailAutographNum) {
			return Send<EmailAutograph>(new ApiCall(ApiOperations.GetEmailAutograph) { PathValues=Path("EmailAutographNum",emailAutographNum) });
		}

		public EmailAutograph CreateAutograph(object saved,EmailAutographCreate emailAutographCreate,Action<EmailAutograph>? actionChanged=null) {
			return SendNew<EmailAutograph>(saved,new ApiCall(ApiOperations.CreateEmailAutograph) { Body=emailAutographCreate },x => GetAutograph(x.EmailAutographNum??0).Value,actionChanged);
		}

		///<summary>body: the fields of EmailAutographUpdate that change.</summary>
		public EmailAutograph UpdateAutograph(long emailAutographNum,string eTag,JsonObject body) {
			return Send<EmailAutograph>(new ApiCall(ApiOperations.UpdateEmailAutograph) {
				PathValues=Path("EmailAutographNum",emailAutographNum),IfMatch=eTag,Body=body }).Value!;
		}

		public void DeleteAutograph(long emailAutographNum,string eTag) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEmailAutograph) { PathValues=Path("EmailAutographNum",emailAutographNum),IfMatch=eTag });
		}

		public ApiResponse<EmailTemplate> GetTemplate(long emailTemplateNum) {
			return Send<EmailTemplate>(new ApiCall(ApiOperations.GetEmailTemplate) { PathValues=Path("EmailTemplateNum",emailTemplateNum) });
		}

		public EmailTemplate CreateTemplate(object saved,EmailTemplateCreate emailTemplateCreate,Action<EmailTemplate>? actionChanged=null) {
			return SendNew<EmailTemplate>(saved,new ApiCall(ApiOperations.CreateEmailTemplate) { Body=emailTemplateCreate },x => GetTemplate(x.EmailTemplateNum??0).Value,actionChanged);
		}

		///<summary>body: the fields of EmailTemplateUpdate that change.</summary>
		public EmailTemplate UpdateTemplate(long emailTemplateNum,string eTag,JsonObject body) {
			return Send<EmailTemplate>(new ApiCall(ApiOperations.UpdateEmailTemplate) {
				PathValues=Path("EmailTemplateNum",emailTemplateNum),IfMatch=eTag,Body=body }).Value!;
		}

		public void DeleteTemplate(long emailTemplateNum,string eTag) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEmailTemplate) { PathValues=Path("EmailTemplateNum",emailTemplateNum),IfMatch=eTag });
		}
		#endregion Attachments, autographs, templates

		#region Messages
		public ApiResponse<EmailMessage> GetMessage(long emailMessageNum) {
			return Send<EmailMessage>(new ApiCall(ApiOperations.GetEmailMessage) { PathValues=Path("EmailMessageNum",emailMessageNum) });
		}

		///<summary>Records a message without sending it (a draft, a web mail record).</summary>
		public EmailMessage CreateMessage(object saved,EmailMessageWithAttachments emailMessageWithAttachments,Action<EmailMessage>? actionChanged=null) {
			return SendNew<EmailMessage>(saved,new ApiCall(ApiOperations.CreateEmailMessage) { Body=emailMessageWithAttachments },x => GetMessage(x.EmailMessageNum??0).Value,actionChanged);
		}

		public ApiResponse<EmailMessage> UpdateMessage(long emailMessageNum,string eTag,EmailMessageUpdate emailMessageUpdate,IReadOnlyCollection<string>? listNullFields=null) {
			return Send<EmailMessage>(new ApiCall(ApiOperations.UpdateEmailMessage) {
				PathValues=Path("EmailMessageNum",emailMessageNum),
				IfMatch=eTag,
				Body=emailMessageUpdate,
				NullFields=listNullFields!=null && listNullFields.Count>0 ? listNullFields : null,
			});
		}

		public void DeleteMessage(long emailMessageNum,string eTag) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEmailMessage) { PathValues=Path("EmailMessageNum",emailMessageNum),IfMatch=eTag });
		}

		///<summary>Sends (sendEmailMessage). The answer is the recorded message: SendFailed with its FailReason when the mail service refused it.
		///idempotencyKey: one per click, so a retry of the same send is answered once and never sent twice.</summary>
		public EmailMessage SendMessage(EmailMessageSend emailMessageSend,string idempotencyKey) {
			return Send<EmailMessage>(new ApiCall(ApiOperations.SendEmailMessage) {
				Body=emailMessageSend,
				NullFields=GetNullFields(emailMessageSend),
				IdempotencyKey=idempotencyKey,
				Timeout=TimeSpan.FromMinutes(3),//A large message through a slow mail server.
			}).Value!;
		}

		///<summary>A saved draft is changed by the fields sent: what it had and the message has no more is sent as null. A new message has nothing to take away.</summary>
		private static List<string>? GetNullFields(EmailMessageSend emailMessageSend) {
			if(emailMessageSend.EmailMessageNum==null) {
				return null;
			}
			return new (string name,object? value)[] { (nameof(EmailMessageSend.PatNum),emailMessageSend.PatNum),(nameof(EmailMessageSend.PatNumSubj),emailMessageSend.PatNumSubj),
				(nameof(EmailMessageSend.AptNum),emailMessageSend.AptNum),(nameof(EmailMessageSend.HtmlText),emailMessageSend.HtmlText) }.Where(x => x.value==null).Select(x => x.name).ToList();
		}

		///<summary>For the list windows: whether each patient would be sent to or skipped for the purpose, and why. At most RecipientsMax at once.</summary>
		public List<EmailRecipientCheckItemsItem> CheckRecipients(string purpose,List<CheckEmailRecipientsRequestRecipientsItem> listRecipients) {
			return Send<EmailRecipientCheck>(new ApiCall(ApiOperations.CheckEmailRecipients) {
				Body=new CheckEmailRecipientsRequest { Purpose=purpose,Recipients=listRecipients },
			}).Value!.Items;
		}

		///<summary>Downloads an address's new mail now (the Inbox's opening and Refresh), waiting up to waitSeconds.</summary>
		public EmailReceiveResult Receive(long emailAddressNum,int waitSeconds) {
			return Send<EmailReceiveResult>(new ApiCall(ApiOperations.ReceiveEmailMessages) {
				Body=new ReceiveEmailMessagesRequest { EmailAddressNum=emailAddressNum,WaitSeconds=waitSeconds },
				Timeout=TimeSpan.FromSeconds(waitSeconds+30),
			}).Value!;
		}

		public EmailMessage SetRead(long emailMessageNum,bool isRead) {
			return Send<EmailMessage>(new ApiCall(ApiOperations.SetEmailMessageRead) {
				PathValues=Path("EmailMessageNum",emailMessageNum),Body=new SetEmailMessageReadRequest { Read=isRead } }).Value!;
		}

		public EmailMessage SetPatient(long emailMessageNum,long patNum) {
			return Send<EmailMessage>(new ApiCall(ApiOperations.SetEmailMessagePatient) {
				PathValues=Path("EmailMessageNum",emailMessageNum),Body=new SetEmailMessagePatientRequest { PatNum=patNum } }).Value!;
		}

		public EmailMessage SetAttachments(long emailMessageNum,List<EmailAttachSource> listAttachments) {
			return Send<EmailMessage>(new ApiCall(ApiOperations.SetEmailMessageAttachments) {
				PathValues=Path("EmailMessageNum",emailMessageNum),Body=new SetEmailMessageAttachmentsRequest { Attachments=listAttachments } }).Value!;
		}

		public EmailMessage Decrypt(long emailMessageNum,bool isTrustingSender) {
			return Send<EmailMessage>(new ApiCall(ApiOperations.DecryptEmailMessage) {
				PathValues=Path("EmailMessageNum",emailMessageNum),Body=new DecryptEmailMessageRequest { TrustSender=isTrustingSender } }).Value!;
		}

		public EmailMessage Reprocess(long emailMessageNum) {
			return Send<EmailMessage>(new ApiCall(ApiOperations.ReprocessEmailMessage) { PathValues=Path("EmailMessageNum",emailMessageNum) }).Value!;
		}

		///<summary>Backup's archive: deletes the messages dated on or before dateTime (their attachment files stay). Returns how many.</summary>
		public long DeleteBefore(DateTimeOffset dateTime) {
			return Send<DeleteEmailMessagesBeforeResponse>(new ApiCall(ApiOperations.DeleteEmailMessagesBefore) {
				Body=new DeleteEmailMessagesBeforeRequest { DateTime=dateTime } }).Value!.Deleted;
		}

		///<summary>One of Database Maintenance's e-mail checks (name: the check's method name), Check or Fix. Returns the check's log text.</summary>
		public RunEmailMaintenanceResponse RunMaintenance(string name,bool isFix) {
			return Send<RunEmailMaintenanceResponse>(new ApiCall(ApiOperations.RunEmailMaintenance) {
				Body=new RunEmailMaintenanceRequest { Name=name,Mode=isFix ? "Fix" : "Check" },
				Timeout=TimeSpan.FromMinutes(10),
			}).Value!;
		}
		#endregion Messages

		///<summary>For a list's query: a number invariantly.</summary>
		public static string ToQueryNumber(long value) {
			return Number(value);
		}
	}
}
