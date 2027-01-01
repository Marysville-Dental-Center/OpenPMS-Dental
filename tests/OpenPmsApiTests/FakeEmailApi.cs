// OS-EMAIL and OS-OPTOUT: the e-mail area and the chart's communication opt-outs of the fake OpenPMS API (docs/specs/od-service-jobs-api.md,
// section 6; OpenPMS-Dental-API-Service docs/email-area.md and docs/comm-optouts-area.md), served by FakeApiServer when a test sets its Email. In
// memory: messages (ETag, If-Match, 412), the send with its refusals (409 address_not_ready, opted_out, do_not_contact, unsubscribe_page_not_set;
// 200 SendFailed), the recipients' check, read and patient, the backup's delete, an address's sign-in (browser and device code), the certificates'
// import with its dry run and 409 would_replace, and a patient's opt-outs (If-Match, 412, 422 statements_not_optional). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;

namespace OpenPmsApi.Tests {
	public sealed class FakeEmailApi {
		private readonly object _lock=new object();
		private long _numLast=100;
		///<summary>The messages, by number, as the API records them, and their versions (the ETag).</summary>
		public Dictionary<long,EmailMessage> DictMessages { get; }=new Dictionary<long,EmailMessage>();
		public Dictionary<long,int> DictMessageVersions { get; }=new Dictionary<long,int>();
		///<summary>The names of a message's attachments, once they were set on their own.</summary>
		public Dictionary<long,List<string>> DictAttachments { get; }=new Dictionary<long,List<string>>();
		///<summary>The addresses, templates and autographs that a test stores, by their path ("emailaddresses/11"), and how often each was changed (the ETag). An update changes the fields sent.</summary>
		public Dictionary<string,System.Text.Json.Nodes.JsonObject> DictSetup { get; }=new Dictionary<string,System.Text.Json.Nodes.JsonObject>();
		private readonly Dictionary<string,int> _dictSetupVersions=new Dictionary<string,int>();
		private static readonly Dictionary<string,string> _dictSetupKeys=new Dictionary<string,string> { ["emailaddresses"]="EmailAddressNum",["emailtemplates"]="EmailTemplateNum",["emailautographs"]="EmailAutographNum" };
		///<summary>The files of templates that are recorded, by number, and the shown name of one that is refused.</summary>
		public Dictionary<long,EmailAttach> DictAttaches { get; }=new Dictionary<long,EmailAttach>();
		public string AttachRefused { get; set; }="";
		///<summary>Every request: "METHOD path".</summary>
		public List<string> ListRequests { get; }=new List<string>();
		///<summary>Every body sent, by "METHOD path".</summary>
		public List<(string request,string body)> ListBodies { get; }=new List<(string,string)>();
		///<summary>The send is refused with this problem code (409, or 503 for consent_unknown), when set.</summary>
		public string SendRefuseCode { get; set; }="";
		///<summary>The mail service refuses the send: recorded SendFailed with this reason, when set.</summary>
		public string SendFailReason { get; set; }="";
		///<summary>The mail service takes the message and the end isn't known: recorded SendFailed with IsSendInDoubt.</summary>
		public bool IsSendInDoubt { get; set; }
		///<summary>With IsSendInDoubt: the program gets no answer either (503).</summary>
		public bool IsSendAnswerLost { get; set; }
		///<summary>A Direct message is asked for and nothing comes back (the connection is closed): nothing was sent or recorded.</summary>
		public bool IsDirectUnanswered { get; set; }
		///<summary>How often a message went to the mail service.</summary>
		public int CountSends { get; set; }
		///<summary>False: a service from before a message whose sending failed could be changed; it refuses that with 422 message_not_editable.</summary>
		public bool IsFailedEditable { get; set; }=true;
		///<summary>checkEmailRecipients: the patients skipped, with their reason.</summary>
		public Dictionary<long,string> DictSkipped { get; }=new Dictionary<long,string>();
		///<summary>checkEmailRecipients is refused with this problem code (409), when set.</summary>
		public string CheckRefuseCode { get; set; }="";
		public int CountChecks { get; set; }
		///<summary>updateEmailAddress needs the password again.</summary>
		public bool IsPasswordNeededAgain { get; set; }
		///<summary>trustEmailCorrespondent is refused so; nobody is trusted then. Null: the front desk's own address is trusted.</summary>
		public (int status,string code)? TrustRefusal { get; set; }
		///<summary>getEmailTrust is refused (403).</summary>
		public bool IsTrustReadRefused { get; set; }
		///<summary>What runEmailMaintenance answers as Count.</summary>
		public long CountMaintenance { get; set; }
		///<summary>The redirect address the browser sign-in was started with, and the state it expects back.</summary>
		public string SignInRedirectUri { get; set; }="";
		public string SignInState { get; } ="st-"+Guid.NewGuid().ToString("N");
		///<summary>The device code's reads that still answer Pending.</summary>
		public int SignInPendingReads { get; set; }=2;
		public int CountSignInReads { get; set; }
		///<summary>The certificates the practice's key store holds for an address.</summary>
		public bool IsCertificatesRefused { get; set; }
		public List<EmailCertificate> ListCertificates { get; }=new List<EmailCertificate>();
		///<summary>The certificate an import of any file keeps.</summary>
		public EmailCertificate CertificateInFile { get; set; }=new EmailCertificate { Subject="frontdesk@example.com",Thumbprint="AA11",
			Purpose="Both",Binding="Address",NotAfter=new DateTimeOffset(2028,1,31,0,0,0,TimeSpan.Zero),IsValidToday=true };
		///<summary>A patient's opt-outs: (Text kinds, Email kinds, version).</summary>
		public Dictionary<long,(List<string> text,List<string> email,int version)> DictOptOuts { get; }=
			new Dictionary<long,(List<string>,List<string>,int)>();

		public static SystemPart MakePart(bool isEmailArea=true,bool isCommOptOutArea=true,bool isEmailDateCheck=false) {
			SystemPart systemPart=new SystemPart { Name="email",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=EmailApiClient.ResourcePath,Since="1.0",
				Operations=ApiRouting.GetOperationIds(ApiArea.Email).ToList(),
				Features=isEmailArea ? new List<string> { EmailApiClient.FeatureEmailArea } : null });
			if(isEmailDateCheck) {
				systemPart.Resources[0].Features!.Add(EmailApiClient.FeatureEmailDateCheck);
			}
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=PatientCommOptOutsApi.ResourcePath,Since="1.0",
				Operations=ApiRouting.GetOperationIds(ApiArea.CommOptOut).ToList(),
				Features=isCommOptOutArea ? new List<string> { PatientCommOptOutsApi.FeatureCommOptOutArea } : null });
			return systemPart;
		}

		private static string ETagMessage(int version) {
			return "\"m"+version.ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private static string ETagOptOuts(int version) {
			return "\"o"+version.ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private static T Read<T>(string body) where T:class,new() {
			return JsonSerializer.Deserialize<T>(body,ApiJson.Options)??new T();
		}

		private static (int,string,string,string,bool,bool) WithETag((int,string,string,string,bool,bool) answer,string eTag) {
			return (answer.Item1,answer.Item2,eTag,answer.Item4,answer.Item5,answer.Item6);
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path) {
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);
			string ifMatch=recordedRequest.GetHeader("If-Match");
			lock(_lock) {
				ListRequests.Add(method+" "+path);
				ListBodies.Add((method+" "+path,recordedRequest.Body));
				if(arrayParts[0]=="patients" && arrayParts.Length==3 && arrayParts[2]=="CommOptOuts") {
					return AnswerOptOuts(method,long.Parse(arrayParts[1],CultureInfo.InvariantCulture),recordedRequest.Body,ifMatch);
				}
				if(DictSetup.TryGetValue(string.Join("/",arrayParts),out System.Text.Json.Nodes.JsonObject? jsonObjectStored) && !(IsPasswordNeededAgain && method=="PUT"
					&& !recordedRequest.Body.Contains("\"Password\":\"",StringComparison.Ordinal)))
				{
					return AnswerSetup(method,string.Join("/",arrayParts),jsonObjectStored,recordedRequest.Body,ifMatch);
				}
				if(method=="POST" && arrayParts.Length==1 && _dictSetupKeys.TryGetValue(arrayParts[0],out string? nameKey)) {
					System.Text.Json.Nodes.JsonObject jsonObjectNew=System.Text.Json.Nodes.JsonNode.Parse(recordedRequest.Body)!.AsObject();
					jsonObjectNew[nameKey]=++_numLast;
					DictSetup[arrayParts[0]+"/"+_numLast.ToString(CultureInfo.InvariantCulture)]=jsonObjectNew;
					return (201,jsonObjectNew.ToJsonString(),"\"s0\"","application/json",false,false);
				}
				if(arrayParts[0]=="emailattaches") {
					return AnswerAttaches(method,arrayParts,recordedRequest.Body);
				}
				if(arrayParts[0]=="emailaddresses") {
					return AnswerAddresses(method,arrayParts,recordedRequest.Body);
				}
				if(arrayParts[0]=="emailmessages") {
					return AnswerMessages(method,arrayParts,recordedRequest.Body,ifMatch);
				}
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}

		private (int,string,string,string,bool,bool) AnswerAttaches(string method,string[] arrayParts,string body) {
			if(method=="POST" && arrayParts.Length==1) {
				EmailAttach emailAttach=Read<EmailAttach>(body);
				if(emailAttach.DisplayedFileName==AttachRefused) {
					return FakeApiServer.Problem(422,"file_not_found","There is no such file.");
				}
				emailAttach.EmailAttachNum=++_numLast;
				DictAttaches[_numLast]=emailAttach;
				return FakeApiServer.Json(201,emailAttach);
			}
			if(arrayParts.Length!=2 || !DictAttaches.TryGetValue(long.Parse(arrayParts[1],CultureInfo.InvariantCulture),out EmailAttach? emailAttachStored)) {
				return FakeApiServer.Problem(404,"not_found","No such file.");
			}
			if(method=="DELETE") {
				DictAttaches.Remove(emailAttachStored.EmailAttachNum!.Value);
				return (204,"","","",false,false);
			}
			return WithETag(FakeApiServer.Json(200,emailAttachStored),"\"f1\"");
		}

		private (int,string,string,string,bool,bool) AnswerSetup(string method,string path,System.Text.Json.Nodes.JsonObject jsonObjectStored,string body,string ifMatch) {
			string GetETag() => "\"s"+_dictSetupVersions.GetValueOrDefault(path).ToString(CultureInfo.InvariantCulture)+"\"";
			if(method=="PUT") {
				if(ifMatch!=GetETag()) {
					return FakeApiServer.Problem(412,"precondition_failed","Changed meanwhile.");
				}
				foreach(KeyValuePair<string,System.Text.Json.Nodes.JsonNode?> pair in System.Text.Json.Nodes.JsonNode.Parse(body)!.AsObject().Where(x => x.Key!="Password")) {
					jsonObjectStored[pair.Key]=pair.Value?.DeepClone();
				}
				_dictSetupVersions[path]=_dictSetupVersions.GetValueOrDefault(path)+1;
			}
			return (200,jsonObjectStored.ToJsonString(),GetETag(),"application/json",false,false);
		}

		#region Messages
		private (int,string,string,string,bool,bool) AnswerMessages(string method,string[] arrayParts,string body,string ifMatch) {
			if(arrayParts.Length==1 && method=="POST") {
				EmailMessageWithAttachments emailMessageWithAttachments=Read<EmailMessageWithAttachments>(body);
				if(emailMessageWithAttachments.SentOrReceived=="Sent") {
					return FakeApiServer.Problem(422,"use_send","Only the server sends.");
				}
				EmailMessage emailMessage=new EmailMessage { EmailMessageNum=++_numLast,PatNum=emailMessageWithAttachments.PatNum,
					Subject=emailMessageWithAttachments.Subject,SentOrReceived=emailMessageWithAttachments.SentOrReceived,
					FromAddress=emailMessageWithAttachments.FromAddress,ToAddress=emailMessageWithAttachments.ToAddress,BodyText=emailMessageWithAttachments.BodyText,
					FailReason=emailMessageWithAttachments.FailReason };
				DictMessages[emailMessage.EmailMessageNum.Value]=emailMessage;
				DictMessageVersions[emailMessage.EmailMessageNum.Value]=1;
				return WithETag(FakeApiServer.Json(201,emailMessage),ETagMessage(1));
			}
			if(arrayParts.Length==2 && method=="POST" && arrayParts[1]=="Send") {
				return Send(Read<EmailMessageSend>(body));
			}
			if(arrayParts.Length==2 && method=="POST" && arrayParts[1]=="CheckRecipients") {
				CountChecks++;
				if(CheckRefuseCode!="") {
					return FakeApiServer.Problem(409,CheckRefuseCode,"Refused.");
				}
				CheckEmailRecipientsRequest checkEmailRecipientsRequest=Read<CheckEmailRecipientsRequest>(body);
				if(checkEmailRecipientsRequest.Recipients.Count>EmailApiClient.RecipientsMax) {
					return FakeApiServer.Problem(400,"validation_failed","Too many recipients.");
				}
				EmailRecipientCheck emailRecipientCheck=new EmailRecipientCheck();
				foreach(CheckEmailRecipientsRequestRecipientsItem item in checkEmailRecipientsRequest.Recipients) {
					bool isSkipped=DictSkipped.TryGetValue(item.PatNum,out string? reason);
					emailRecipientCheck.Items.Add(new EmailRecipientCheckItemsItem { PatNum=item.PatNum,Address=item.Address,Allowed=!isSkipped,
						Reason=isSkipped ? reason! : "" });
				}
				return FakeApiServer.Json(200,emailRecipientCheck);
			}
			if(arrayParts.Length==2 && method=="POST" && arrayParts[1]=="Maintenance") {
				return FakeApiServer.Json(200,new RunEmailMaintenanceResponse { Count=CountMaintenance,Log="Fixed: "+CountMaintenance.ToString(CultureInfo.InvariantCulture) });
			}
			if(arrayParts.Length==2 && method=="POST" && arrayParts[1]=="DeleteBefore") {
				DeleteEmailMessagesBeforeRequest deleteEmailMessagesBeforeRequest=Read<DeleteEmailMessagesBeforeRequest>(body);
				List<long> listNums=DictMessages.Values.Where(x => x.MsgDateTime!=null && x.MsgDateTime<=deleteEmailMessagesBeforeRequest.DateTime)
					.Select(x => x.EmailMessageNum!.Value).ToList();
				listNums.ForEach(x => DictMessages.Remove(x));
				return FakeApiServer.Json(200,new DeleteEmailMessagesBeforeResponse { Deleted=listNums.Count });
			}
			if(arrayParts.Length<2 || !long.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out long num)) {
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
			if(!DictMessages.TryGetValue(num,out EmailMessage? emailMessageStored)) {
				return FakeApiServer.Problem(404,"not_found","No such message.");
			}
			int version=DictMessageVersions[num];
			if(arrayParts.Length==2 && method=="GET") {
				return WithETag(FakeApiServer.Json(200,emailMessageStored),ETagMessage(version));
			}
			if(arrayParts.Length==2 && (method=="PUT" || method=="DELETE") && ifMatch!=ETagMessage(version)) {
				return FakeApiServer.Problem(412,"precondition_failed","Changed meanwhile.");
			}
			if(arrayParts.Length==2 && method=="PUT") {
				EmailMessageUpdate emailMessageUpdate=Read<EmailMessageUpdate>(body);
				System.Text.Json.Nodes.JsonObject jsonObjectSent=System.Text.Json.Nodes.JsonNode.Parse(body)!.AsObject();
				if(emailMessageStored.IsSendInDoubt==true
					&& ((jsonObjectSent.ContainsKey("Subject") && emailMessageUpdate.Subject!=emailMessageStored.Subject) || (jsonObjectSent.ContainsKey("BodyText") && emailMessageUpdate.BodyText!=emailMessageStored.BodyText)
						|| (jsonObjectSent.ContainsKey("ToAddress") && emailMessageUpdate.ToAddress!=emailMessageStored.ToAddress)))
				{
					return FakeApiServer.Problem(409,"email_send_in_doubt","It may have been sent (synthetic)");
				}
				if(!IsEditable(emailMessageStored)
					&& new[] { "ToAddress","FromAddress","CcAddress","BccAddress","Subject","BodyText","SentOrReceived" }.Any(x => jsonObjectSent.ContainsKey(x)))
				{
					return FakeApiServer.Problem(422,"message_not_editable","Only a draft can be edited (synthetic)");
				}
				if(jsonObjectSent.ContainsKey("Subject")) {
					emailMessageStored.Subject=emailMessageUpdate.Subject;
				}
				if(jsonObjectSent.ContainsKey("BodyText")) {
					emailMessageStored.BodyText=emailMessageUpdate.BodyText;
				}
				if(jsonObjectSent.ContainsKey("PatNum")) {
					emailMessageStored.PatNum=emailMessageUpdate.PatNum;
				}
				if(jsonObjectSent.ContainsKey("HideIn")) {
					emailMessageStored.HideIn=emailMessageUpdate.HideIn;
				}
				if(jsonObjectSent.ContainsKey("FailReason") && emailMessageStored.SentOrReceived=="Neither") {//of one that failed the service alone says why
					emailMessageStored.FailReason=emailMessageUpdate.FailReason;
				}
				DictMessageVersions[num]=version+1;
				return WithETag(FakeApiServer.Json(200,emailMessageStored),ETagMessage(version+1));
			}
			if(arrayParts.Length==2 && method=="DELETE") {
				DictMessages.Remove(num);
				return (204,"","","",false,false);
			}
			if(arrayParts.Length==3 && method=="POST" && arrayParts[2]=="Read") {
				bool isRead=Read<SetEmailMessageReadRequest>(body).Read;
				emailMessageStored.SentOrReceived=isRead ? "Read" : "Received";
				DictMessageVersions[num]=version+1;
				return FakeApiServer.Json(200,emailMessageStored);
			}
			if(arrayParts.Length==3 && arrayParts[2]=="Attachments") {
				if(!IsEditable(emailMessageStored)) {
					return FakeApiServer.Problem(422,"message_not_editable","Only a draft can be edited (synthetic)");
				}
				DictAttachments[num]=Read<SetEmailMessageAttachmentsRequest>(body).Attachments.Select(x => x.DisplayedFileName).ToList();
				DictMessageVersions[num]=version+1;
				return FakeApiServer.Json(200,emailMessageStored);
			}
			if(arrayParts.Length==3 && method=="POST" && arrayParts[2]=="Patient") {
				emailMessageStored.PatNum=Read<SetEmailMessagePatientRequest>(body).PatNum;
				DictMessageVersions[num]=version+1;
				return FakeApiServer.Json(200,emailMessageStored);
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}

		private bool IsEditable(EmailMessage emailMessage) => emailMessage.SentOrReceived=="Neither" || (IsFailedEditable && emailMessage.SentOrReceived=="SendFailed");

		private (int,string,string,string,bool,bool) Send(EmailMessageSend emailMessageSend) {
			if(SendRefuseCode!="") {
				return FakeApiServer.Problem(SendRefuseCode==EmailApiClient.CodeConsentUnknown ? 503 : 409,SendRefuseCode,"Refused.");
			}
			if(emailMessageSend.EmailMessageNum!=null && DictMessages.TryGetValue(emailMessageSend.EmailMessageNum.Value,out EmailMessage? emailMessageStored) && emailMessageStored.IsSendInDoubt==true) {
				if(emailMessageSend.Subject!=emailMessageStored.Subject || emailMessageSend.BodyText!=emailMessageStored.BodyText || emailMessageSend.ToAddress!=emailMessageStored.ToAddress) {
					return FakeApiServer.Problem(409,"email_send_in_doubt","It may have been sent (synthetic)");
				}
				if(emailMessageSend.Confirm?.Contains("send_in_doubt")!=true) {
					Problem problem=new Problem { Type="https://api.example.com/problems/confirm_required",Title="It may have been sent.",Status=409,Code="confirm_required",Reason="send_in_doubt" };
					return (409,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
				}
			}
			if(emailMessageSend.Direct==true && IsDirectUnanswered) {
				return (0,"","","",false,true);
			}
			if(emailMessageSend.Direct==true && TrustRefusal!=null) {
				return FakeApiServer.Problem(422,"recipient_not_trusted","The recipient has no trusted certificate (synthetic).");
			}
			CountSends++;
			EmailMessage emailMessage=new EmailMessage { EmailMessageNum=emailMessageSend.EmailMessageNum??++_numLast,PatNum=emailMessageSend.PatNum,
				Subject=emailMessageSend.Subject,FromAddress=emailMessageSend.FromAddress,ToAddress=emailMessageSend.ToAddress,BodyText=emailMessageSend.BodyText,UserNum=7,
				MsgDateTime=new DateTimeOffset(2026,12,12,9,30,0,TimeSpan.Zero) };
			if(IsSendInDoubt) {
				emailMessage.SentOrReceived="SendFailed";
				emailMessage.FailReason="Sent failed with error: the mail server did not answer (synthetic)";
				emailMessage.IsSendInDoubt=true;
			}
			else if(SendFailReason!="") {
				emailMessage.SentOrReceived="SendFailed";
				emailMessage.FailReason=SendFailReason;
			}
			else {
				emailMessage.SentOrReceived=emailMessageSend.Direct==true ? "SentDirect" : "Sent";
			}
			DictMessages[emailMessage.EmailMessageNum.Value]=emailMessage;
			DictMessageVersions[emailMessage.EmailMessageNum.Value]=DictMessageVersions.TryGetValue(emailMessage.EmailMessageNum.Value,out int versionBefore) ? versionBefore+1 : 1;
			return IsSendInDoubt && IsSendAnswerLost ? FakeApiServer.Problem(503,"unavailable","No answer (synthetic)") : FakeApiServer.Json(200,emailMessage);
		}
		#endregion Messages

		#region Addresses
		private (int,string,string,string,bool,bool) AnswerAddresses(string method,string[] arrayParts,string body) {
			if(arrayParts.Length==2 && long.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out long emailAddressNumWhole)) {
				if(method!="GET" && IsPasswordNeededAgain && !body.Contains("\"Password\":\"",StringComparison.Ordinal)) {
					return (409,FakeSetupWholesApi.MakeSecretNeeded("Password").ToJsonString(),"","application/problem+json",false,false);
				}
				return WithETag(FakeApiServer.Json(200,new EmailAddress { EmailAddressNum=emailAddressNumWhole }),"\"a1\"");
			}
			if(arrayParts.Length==2 && arrayParts[1]=="Trust" && (method=="GET" ? IsTrustReadRefused : TrustRefusal!=null)) {
				return FakeApiServer.Problem(method=="GET" ? 403 : TrustRefusal!.Value.status,method=="GET" ? "permission_denied" : TrustRefusal!.Value.code,"The trust was refused (synthetic).");
			}
			if(arrayParts.Length==2 && arrayParts[1]=="Trust" && method=="GET") {
				EmailTrustList emailTrustList=new EmailTrustList();
				emailTrustList.Items.Add(new EmailTrustListItemsItem { Address="frontdesk@example.com",Trusted=TrustRefusal==null,UntrustedCount=0 });
				return FakeApiServer.Json(200,emailTrustList);
			}
			if(arrayParts.Length!=3 || !long.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out long emailAddressNum)) {
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
			switch(arrayParts[2]) {
				case "SignIn" when method=="POST": {
					EmailSignInRequest emailSignInRequest=Read<EmailSignInRequest>(body);
					EmailSignIn emailSignIn=new EmailSignIn { EmailAddressNum=emailAddressNum,Status=EmailSignInFlow.StatusPending,State=SignInState,
						ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(10) };
					if(emailSignInRequest.Method=="DeviceCode") {
						emailSignIn.UserCode="ABCD-EFGH";
						emailSignIn.VerificationUri="https://login.example.com/device";
					}
					else {
						SignInRedirectUri=emailSignInRequest.RedirectUri??"";
						emailSignIn.AuthorizeUrl="https://login.example.com/authorize?state="+SignInState;
					}
					return FakeApiServer.Json(200,emailSignIn);
				}
				case "SignIn" when method=="GET": {
					CountSignInReads++;
					bool isPending=CountSignInReads<=SignInPendingReads;
					return FakeApiServer.Json(200,new EmailSignIn { EmailAddressNum=emailAddressNum,State=SignInState,
						Status=isPending ? EmailSignInFlow.StatusPending : EmailSignInFlow.StatusSignedIn,SignedInAs=isPending ? null : "frontdesk@example.com",
						ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(10) });
				}
				case "CompleteSignIn": {
					CompleteEmailAddressSignInRequest completeRequest=Read<CompleteEmailAddressSignInRequest>(body);
					if(completeRequest.State!=SignInState) {
						return FakeApiServer.Problem(409,"sign_in_not_pending","No such sign-in.");
					}
					bool isSignedIn=!string.IsNullOrEmpty(completeRequest.Code) && completeRequest.Error==null;
					return FakeApiServer.Json(200,new EmailSignIn { EmailAddressNum=emailAddressNum,State=SignInState,
						Status=isSignedIn ? EmailSignInFlow.StatusSignedIn : EmailSignInFlow.StatusFailed,Error=completeRequest.Error,
						SignedInAs=isSignedIn ? "frontdesk@example.com" : null,ReadAccessGranted=isSignedIn,ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(10) });
				}
				case "Certificates" when method=="GET": {
					if(IsCertificatesRefused) {
						return FakeApiServer.Problem(403,"forbidden","EmailSend or Setup is needed.");
					}
					EmailCertificateList emailCertificateList=new EmailCertificateList();
					emailCertificateList.Items.AddRange(ListCertificates);
					return FakeApiServer.Json(200,emailCertificateList);
				}
				case "Certificates" when method=="POST": {
					ImportEmailAddressCertificateRequest importRequest=Read<ImportEmailAddressCertificateRequest>(body);
					if(importRequest.Password!="synthetic-password") {
						return FakeApiServer.Problem(422,"wrong_password","The password does not open the file.");
					}
					EmailCertificateImport emailCertificateImport=new EmailCertificateImport();
					emailCertificateImport.Kept.Add(CertificateInFile);
					emailCertificateImport.Replaced.AddRange(ListCertificates.Where(x => x.Purpose==CertificateInFile.Purpose
						&& x.Thumbprint!=CertificateInFile.Thumbprint));
					if(importRequest.DryRun==true) {
						return FakeApiServer.Json(200,emailCertificateImport);
					}
					List<string> listAllowed=importRequest.ReplaceThumbprints??new List<string>();
					if(emailCertificateImport.Replaced.Any(x => !listAllowed.Contains(x.Thumbprint))) {
						return FakeApiServer.Problem(409,EmailCertificateWindow.CodeWouldReplace,"The import would replace certificates.");
					}
					ListCertificates.RemoveAll(x => emailCertificateImport.Replaced.Any(y => y.Thumbprint==x.Thumbprint));
					ListCertificates.Add(CertificateInFile);
					return FakeApiServer.Json(200,emailCertificateImport);
				}
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}
		#endregion Addresses

		#region Opt-outs
		private (int,string,string,string,bool,bool) AnswerOptOuts(string method,long patNum,string body,string ifMatch) {
			if(!DictOptOuts.TryGetValue(patNum,out (List<string> text,List<string> email,int version) state)) {
				state=(new List<string>(),new List<string>(),1);
			}
			if(method=="PUT") {
				if(ifMatch!=ETagOptOuts(state.version)) {
					return FakeApiServer.Problem(412,"precondition_failed","Changed meanwhile.");
				}
				PatientCommOptOutsUpdate patientCommOptOutsUpdate=Read<PatientCommOptOutsUpdate>(body);
				if((patientCommOptOutsUpdate.Text??new List<string>()).Concat(patientCommOptOutsUpdate.Email??new List<string>()).Contains("Statements")) {
					return FakeApiServer.Problem(422,PatientCommOptOutsApi.CodeStatementsNotOptional,"Statements are not optional.");
				}
				state=(patientCommOptOutsUpdate.Text??state.text,patientCommOptOutsUpdate.Email??state.email,state.version+1);
				DictOptOuts[patNum]=state;
			}
			PatientCommOptOuts patientCommOptOuts=new PatientCommOptOuts { PatNum=patNum,Text=state.text.ToList(),Email=state.email.ToList() };
			return WithETag(FakeApiServer.Json(200,patientCommOptOuts),ETagOptOuts(state.version));
		}

		///<summary>Moves a patient's opt-outs as another computer (or the patient's unsubscribe link) does.</summary>
		public void ChangeOptOutsElsewhere(long patNum,List<string> listText,List<string> listEmail) {
			lock(_lock) {
				int version=DictOptOuts.TryGetValue(patNum,out (List<string> text,List<string> email,int version) state) ? state.version : 1;
				DictOptOuts[patNum]=(listText,listEmail,version+1);
			}
		}
		#endregion Opt-outs
	}
}
