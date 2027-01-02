// OS-EMAIL and OS-OPTOUT (docs/specs/od-service-jobs-api.md, section 6; OpenPMS-Dental-API-Service docs/email-area.md and docs/comm-optouts-area.md):
// the program's e-mail business methods with the area routed, against the fake API's e-mail part (FakeEmailApi). No database exists in this suite,
// so a routed method that reached the tables would fail here. Also the mapping, the send's purposes and refusals, the list windows' check, the
// sign-in (browser through the loopback listener, and Microsoft's device code), the certificate window's texts and the Edit Patient opt-out box.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EmailApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private CultureInfo _cultureBefore=null!;
		private CultureInfo _cultureUiBefore=null!;
		private FakeEmailApi Fake => _server.Email!;

		[TestInitialize]
		public void TestInitialize() {
			_cultureBefore=Thread.CurrentThread.CurrentCulture;
			_cultureUiBefore=Thread.CurrentThread.CurrentUICulture;
			//Lans.g gives the English text without a database in en-US.
			Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("en-US");
			Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("en-US");
			_server=ApiTestKit.StartServer();
			_server.Email=new FakeEmailApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiConnection.ETags.Clear();
			ApiEmail.FuncGetSessionOverride=() => _session;
			PatientCommOptOutsApi.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Email || x==ApiArea.CommOptOut;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiEmail.FuncGetSessionOverride=null;
			WideMaintenance.FuncGetCapabilitiesOverride=null;
			PatientCommOptOutsApi.FuncGetSessionOverride=null;
			ApiConnection.ETags.Clear();
			_transport.Dispose();
			_server.Dispose();
			Thread.CurrentThread.CurrentCulture=_cultureBefore;
			Thread.CurrentThread.CurrentUICulture=_cultureUiBefore;
		}

		private static B.EmailAddress NewAddress() {
			return new B.EmailAddress { EmailAddressNum=11,EmailUsername="frontdesk@example.com",SMTPserver="smtp.example.com",ServerPort=587 };
		}

		private static B.EmailMessage NewMessage() {
			return new B.EmailMessage { PatNum=4001,ToAddress="pat.example@example.com",FromAddress="frontdesk@example.com",Subject="Your visit",
				BodyText="See you soon.",SentOrReceived=B.EmailSentOrReceived.Neither,MsgType=B.EmailMessageSource.Manual };
		}

		///<summary>A password that is typed again goes with the same save, and is left out of every other. Without somebody to ask, the refusal stands.</summary>
		[TestMethod]
		public void UpdateAddress_AnotherServer_SendsThePasswordAgain() {
			List<string> takeBodies() => _server.Email!.ListBodies.Where(x => !x.request.StartsWith("GET ",StringComparison.Ordinal)).Select(x => x.body).ToList();
			ApiEmail.UpdateAddress(NewAddress(),null,x => throw new AssertFailedException("Asked without need."));
			Assert.IsFalse(takeBodies().Single().Contains("Password"));
			_server.Email!.IsPasswordNeededAgain=true;
			Assert.AreEqual("secret_needed_again",Assert.ThrowsExactly<ApiException>(() => ApiEmail.UpdateAddress(NewAddress(),null)).Code);
			_server.Email!.ListBodies.Clear();
			B.EmailAddresses.Update(NewAddress(),new B.EmailAddress { EmailAddressNum=11 },x => x.Select(y => y.Field+"-again").ToList());
			Assert.AreEqual(2,takeBodies().Count);
			StringAssert.Contains(takeBodies()[1],"\"Password\":\"Password-again\"");
		}

		///<summary>LOST-CHANGES: every field went with each save, so the window put back what somebody else had changed meanwhile.</summary>
		[TestMethod]
		public void AddressTemplateAndAutograph_SaveWhatChanged_AndSayWhatSomebodyElseChanged() {
			List<string> takeBodies() {
				List<string> listBodies=Fake.ListBodies.Where(x => x.request.StartsWith("PUT ",StringComparison.Ordinal)).Select(x => x.body).ToList();
				Fake.ListBodies.Clear();
				return listBodies;
			}
			void assertConflict(Action action,string name,string value) {
				OpenPmsDentalBusiness.Api.Rows.ApiFieldsChangedException ex=Assert.ThrowsExactly<OpenPmsDentalBusiness.Api.Rows.ApiFieldsChangedException>(action);
				Assert.AreEqual(name+"="+value,string.Join(",",ex.Stored.Select(x => x.Key+"="+x.Value)));
				Assert.AreEqual(0,takeBodies().Count,"Nothing is sent before the user has seen it.");
				ex.Accept();
				action();
				Assert.AreEqual(1,takeBodies().Count,"The user has seen it.");
			}
			//An address
			System.Text.Json.Nodes.JsonObject stored=new System.Text.Json.Nodes.JsonObject { ["EmailAddressNum"]=11,["EmailUsername"]="frontdesk@example.com",["SMTPserver"]="smtp.example.com",["ServerPort"]=587,
				["UseSSL"]=false,["SenderAddress"]="",["Pop3ServerIncoming"]="",["ServerPortIncoming"]=0,["UserNum"]=null,["DownloadInbox"]=false,["QueryString"]="",["AuthenticationType"]="None" };
			Fake.DictSetup["emailaddresses/11"]=stored;
			B.EmailAddress emailAddressOld=NewAddress();
			B.EmailAddress emailAddress=NewAddress();
			B.EmailAddresses.Update(emailAddress,emailAddressOld,x => null!);
			Assert.AreEqual(0,Fake.ListRequests.Count,"Nothing was changed.");
			stored["SenderAddress"]="Example Dental Office <front@example.com>";
			emailAddress.ServerPort=465;
			B.EmailAddresses.Update(emailAddress,emailAddressOld,x => null!);
			Assert.AreEqual("{\"ServerPort\":465}",takeBodies().Single());
			Assert.AreEqual("Example Dental Office <front@example.com>",(string?)stored["SenderAddress"],"Theirs stays.");
			emailAddress.UseSSL=true;
			B.EmailAddresses.Update(emailAddress,emailAddressOld,x => null!);
			Assert.AreEqual("{\"UseSSL\":true}",takeBodies().Single(),"The window's own save before is no change of somebody else's.");
			stored["ServerPort"]=25;
			emailAddress.ServerPort=2525;
			assertConflict(() => B.EmailAddresses.Update(emailAddress,emailAddressOld,x => null!),"ServerPort","25");
			Assert.AreEqual(2525,(int)stored["ServerPort"]!);
			//A template
			stored=new System.Text.Json.Nodes.JsonObject { ["EmailTemplateNum"]=12,["Description"]="Before a visit",["Subject"]="Your visit",["BodyText"]="Dear [NameF]\nSee you soon",["TemplateType"]="Regular" };
			Fake.DictSetup["emailtemplates/12"]=stored;
			B.EmailTemplate emailTemplateOld=new B.EmailTemplate { EmailTemplateNum=12,Description="Before a visit",Subject="Your visit",BodyText="Dear [NameF]\nSee you soon",TemplateType=B.EmailType.Regular };
			B.EmailTemplate emailTemplate=emailTemplateOld.Copy();
			emailTemplate.BodyText="Dear [NameF]\r\nSee you soon";//as a text box writes it back
			stored["Subject"]="Your appointment";
			emailTemplate.Description="Reminder";
			B.EmailTemplates.Update(emailTemplate,emailTemplateOld);
			Assert.AreEqual("{\"Description\":\"Reminder\"}",takeBodies().Single());
			emailTemplate.Subject="Tomorrow";
			assertConflict(() => B.EmailTemplates.Update(emailTemplate,emailTemplateOld),"Subject","Your appointment");
			//An autograph
			stored=new System.Text.Json.Nodes.JsonObject { ["EmailAutographNum"]=13,["Description"]="Front desk",["EmailAddress"]="",["AutographText"]="Example Dental Office" };
			Fake.DictSetup["emailautographs/13"]=stored;
			B.EmailAutograph emailAutographOld=new B.EmailAutograph { EmailAutographNum=13,Description="Front desk",EmailAddress="",AutographText="Example Dental Office" };
			B.EmailAutograph emailAutograph=emailAutographOld.Copy();
			stored["EmailAddress"]="office@example.com";
			emailAutograph.AutographText="Another text";
			B.EmailAutographs.Update(emailAutograph,emailAutographOld);
			Assert.AreEqual("{\"AutographText\":\"Another text\"}",takeBodies().Single());
			Assert.AreEqual("office@example.com",(string?)stored["EmailAddress"]);
			stored["AutographText"]="Theirs";
			emailAutograph.AutographText="Ours";
			assertConflict(() => B.EmailAutographs.Update(emailAutograph,emailAutographOld),"AutographText","Theirs");
		}

		///<summary>A template's file that was stored before another was refused can be taken away again in the same window.</summary>
		[TestMethod]
		public void TemplateFiles_OneStoredBeforeARefusal_CanBeTakenAway() {
			List<B.EmailAttach> listOld=new List<B.EmailAttach>();
			List<B.EmailAttach> listNew=new[] { "first.pdf","second.pdf" }.Select(x => new B.EmailAttach { DisplayedFileName=x,ActualFileName="Out/"+x }).ToList();
			Fake.AttachRefused="second.pdf";
			Assert.AreEqual("file_not_found",Assert.ThrowsExactly<ApiException>(() => B.EmailAttaches.SyncOfTemplate(12,listNew,listOld)).Code);
			Assert.AreEqual("first.pdf",Fake.DictAttaches.Values.Single().DisplayedFileName);
			Fake.AttachRefused="";
			listNew.RemoveAt(0);
			B.EmailAttaches.SyncOfTemplate(12,listNew,listOld);
			Assert.AreEqual("second.pdf",Fake.DictAttaches.Values.Single().DisplayedFileName);
		}

		#region Areas and operations
		[TestMethod]
		public void Operations_AreTheSpecificationsAndListed() {
			string[] arrayListed=File.ReadAllLines(Path.Combine(FindRoot(),"tools","api-client","operations.txt"))
				.Select(x => x.Trim()).Where(x => x!="" && !x.StartsWith("#",StringComparison.Ordinal)).ToArray();
			Assert.AreEqual(43,EmailApiClient.OperationIds.Count);
			Assert.AreEqual(EmailApiClient.OperationIds.Count,EmailApiClient.OperationIds.Distinct().Count());
			foreach(string operationId in EmailApiClient.OperationIds.Concat(PatientCommOptOutsApi.OperationIds)) {
				CollectionAssert.Contains(arrayListed,operationId,"Generated for the client: "+operationId);
			}
			CollectionAssert.AreEquivalent(new[] { "getPatientCommOptOuts","updatePatientCommOptOuts" },PatientCommOptOutsApi.OperationIds.ToList());
			Assert.AreEqual("emailmessage.received",EmailApiClient.EventReceived,"The inbox refreshes on the API's event.");
		}

		private static string FindRoot() {
			for(DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				if(Directory.Exists(Path.Combine(directoryInfo.FullName,"tools","api-client"))) {
					return directoryInfo.FullName;
				}
			}
			throw new AssertInconclusiveException("The repository's tools/api-client folder is not above the test's folder.");
		}
		#endregion Areas and operations

		#region The archive
		[TestMethod]
		public void DeleteBeforeDate_TheWindowWritesItsLineOnlyWithoutTheApi() {
			DateTime date=new DateTime(2020,1,31);
			Assert.AreEqual("",B.EmailMessages.GetLogTextDeleteBeforeDate(date),"deleteEmailMessagesBefore writes the line itself: the window's would be a second one.");
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.AreEqual($"EmailMessages on/before {date} deleted.",B.EmailMessages.GetLogTextDeleteBeforeDate(date));
		}
		#endregion The archive

		#region Mapping
		[TestMethod]
		public void Mapping_NoneIsNull_HideInByName_UnknownNamesIgnored_FileNamesWithSlashes() {
			B.EmailMessage emailMessage=NewMessage();
			emailMessage.PatNum=0;
			emailMessage.MsgDateTime=DateTime.MinValue;
			emailMessage.HideIn=B.HideInFlags.EmailInbox|B.HideInFlags.ApptEdit;
			EmailMessageUpdate emailMessageUpdate=ApiEmail.ToUpdate(emailMessage,out List<string> listNullFields);
			Assert.IsNull(emailMessageUpdate.PatNum);
			CollectionAssert.AreEquivalent(new[] { "PatNum","MsgDateTime","PatNumSubj","AptNum","UserNum" },listNullFields);
			CollectionAssert.AreEquivalent(new[] { "EmailInbox","ApptEdit" },emailMessageUpdate.HideIn);
			Assert.AreEqual(B.HideInFlags.EmailInbox|B.HideInFlags.ApptEdit,ApiEmail.FromHideIn(new List<string> { "EmailInbox","ApptEdit","LaterValue","3" }));
			Assert.AreEqual(B.EmailSentOrReceived.Read,ApiEmail.ParseEnum("Read",B.EmailSentOrReceived.Neither));
			Assert.AreEqual(B.EmailSentOrReceived.Neither,ApiEmail.ParseEnum("ANewState",B.EmailSentOrReceived.Neither),"A state of a later API.");
			Assert.AreEqual(B.EmailSentOrReceived.Neither,ApiEmail.ParseEnum("5",B.EmailSentOrReceived.Neither),"Names only, never numbers.");
			Assert.AreEqual("Out/2026/a.pdf",ApiEmail.ToApiFileName("Out\\2026\\a.pdf"));
		}

		[TestMethod]
		public void AllocatedNames_OnlyRelativeUnderOut_ElseRefusedAsAWhole() {
			Assert.AreEqual("Out/ab12.pdf",ApiEmail.CheckAllocatedName("Out\\ab12.pdf"));
			foreach(string bad in new[] { "","../x.pdf","Out/../x.pdf","Out/..","C:/x.pdf","/Out/x.pdf","In/x.pdf","Out/2026/x.pdf","Out/x:y.pdf",
				"\\\\server\\x.pdf" })
			{
				Assert.ThrowsExactly<ApiException>(() => ApiEmail.CheckAllocatedName(bad),"Refused: "+bad);
			}
			Assert.IsTrue(ApiEmail.IsInSubfolder("Out\\a.pdf"));
			Assert.IsFalse(ApiEmail.IsInSubfolder("20261212a.pdf"),"A compose window's file at the folder's root is moved to an allocated name first.");
		}
		#endregion Mapping

		#region Messages
		[TestMethod]
		public void Insert_Read_Patient_Delete_GoThroughTheApi_NumbersSetBack() {
			B.EmailMessage emailMessage=NewMessage();
			long emailMessageNum=B.EmailMessages.Insert(emailMessage);
			Assert.IsTrue(emailMessageNum>0);
			Assert.AreEqual(emailMessageNum,emailMessage.EmailMessageNum);
			Fake.DictMessages[emailMessageNum].SentOrReceived="Received";
			emailMessage.SentOrReceived=B.EmailSentOrReceived.Received;
			Assert.AreEqual(B.EmailSentOrReceived.Read,B.EmailMessages.UpdateSentOrReceivedRead(emailMessage));
			emailMessage.SentOrReceived=B.EmailSentOrReceived.Read;
			Assert.AreEqual(B.EmailSentOrReceived.Read,B.EmailMessages.UpdateSentOrReceivedRead(emailMessage),"Nothing to do: no call.");
			emailMessage.PatNum=4002;
			B.EmailMessages.UpdatePatNum(emailMessage);
			Assert.AreEqual(4002L,Fake.DictMessages[emailMessageNum].PatNum);
			B.EmailMessages.Delete(emailMessage);
			Assert.IsFalse(Fake.DictMessages.ContainsKey(emailMessageNum));
			B.EmailMessages.Delete(emailMessage);//Gone already: not an error.
			CollectionAssert.AreEqual(new[] { "POST /emailmessages","POST /emailmessages/"+emailMessageNum+"/Read","POST /emailmessages/"+emailMessageNum+"/Patient",
				"GET /emailmessages/"+emailMessageNum,"DELETE /emailmessages/"+emailMessageNum,"GET /emailmessages/"+emailMessageNum },Fake.ListRequests);
		}

		///<summary>As the Email Inbox hides it: with the start of the text only, and with its attachments when a message of a patient is deleted.</summary>
		[TestMethod]
		[DataRow("Received",false)]
		[DataRow("Read",true)]
		[DataRow("Sent",true)]
		public void Update_OfAMessageSentOrReceived_SendsOnlyWhereItIsHidden(string sentOrReceived,bool isAttachmentSyncNeeded) {
			B.EmailMessage emailMessage=NewMessage();
			B.EmailMessages.Insert(emailMessage);
			Fake.DictMessages[emailMessage.EmailMessageNum].SentOrReceived=sentOrReceived;
			emailMessage.SentOrReceived=Enum.Parse<B.EmailSentOrReceived>(sentOrReceived);
			B.EmailMessage emailMessageOld=emailMessage.Copy();
			emailMessage.BodyText="See you";
			emailMessage.HideIn=B.HideInFlags.EmailInbox;
			B.EmailMessages.Update(emailMessage,emailMessageOld,isAttachmentSyncNeeded);
			EmailMessage emailMessageStored=Fake.DictMessages[emailMessage.EmailMessageNum];
			CollectionAssert.AreEqual(new[] { "EmailInbox" },emailMessageStored.HideIn);
			Assert.AreEqual("{\"HideIn\":[\"EmailInbox\"]}",Fake.ListBodies.Last().body);
			Assert.AreEqual("PUT /emailmessages/"+emailMessage.EmailMessageNum,Fake.ListRequests.Last(),"nothing about its attachments");
		}

		///<summary>Hidden in the Email Inbox, which has only the start of the text: a draft and a message whose sending failed keep their text.</summary>
		[TestMethod]
		[DataRow("Neither")]
		[DataRow("SendFailed")]
		public void Update_OfWhatCanBeChanged_WhenItIsOnlyHidden_SendsOnlyThat(string sentOrReceived) {
			B.EmailMessage emailMessage=NewMessage();
			B.EmailMessages.Insert(emailMessage);
			Fake.DictMessages[emailMessage.EmailMessageNum].SentOrReceived=sentOrReceived;
			emailMessage.SentOrReceived=Enum.Parse<B.EmailSentOrReceived>(sentOrReceived);
			emailMessage.BodyText="See";
			B.EmailMessage emailMessageOld=emailMessage.Copy();
			emailMessage.HideIn=B.HideInFlags.EmailInbox;
			B.EmailMessages.Update(emailMessage,emailMessageOld);
			Assert.AreEqual("{\"HideIn\":[\"EmailInbox\"]}",Fake.ListBodies.Last().body);
			Assert.AreEqual("See you soon.",Fake.DictMessages[emailMessage.EmailMessageNum].BodyText);
		}

		///<summary>As the database stored it: the text and the attachments of a message whose sending failed can be changed; it stays a failed one.</summary>
		[TestMethod]
		public void Update_OfAMessageWhoseSendingFailed_StoresAllOfIt() {
			B.EmailMessage emailMessage=NewMessage();
			Fake.SendFailReason="Sent failed with error: synthetic";
			Assert.ThrowsExactly<ApplicationException>(() => B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Individual));
			emailMessage.BodyText="See you on Monday.";
			emailMessage.Attachments.Add(new B.EmailAttach { DisplayedFileName="map.pdf",ActualFileName="Out\\map.pdf" });
			B.EmailMessages.Update(emailMessage);
			EmailMessage emailMessageStored=Fake.DictMessages[emailMessage.EmailMessageNum];
			Assert.AreEqual("See you on Monday.",emailMessageStored.BodyText);
			Assert.AreEqual("SendFailed",emailMessageStored.SentOrReceived);
			CollectionAssert.AreEqual(new[] { "map.pdf" },Fake.DictAttachments[emailMessage.EmailMessageNum]);
		}

		///<summary>Sent from another computer meanwhile: what was written here is not left out in silence.</summary>
		[TestMethod]
		public void Update_OfADraftThatWasSentMeanwhile_IsRefused() {
			B.EmailMessage emailMessage=NewMessage();
			B.EmailMessages.Insert(emailMessage);
			Fake.DictMessages[emailMessage.EmailMessageNum].SentOrReceived="Sent";
			emailMessage.BodyText="See you on Monday.";
			Assert.AreEqual("message_not_editable",Assert.ThrowsExactly<ApiException>(() => B.EmailMessages.Update(emailMessage)).Code);
		}

		[TestMethod]
		public void Update_SendsEveryFieldWithIfMatch_ChangedMeanwhileIs412() {
			B.EmailMessage emailMessage=NewMessage();
			B.EmailMessages.Insert(emailMessage);
			emailMessage.Subject="Your visit on Monday";
			B.EmailMessages.Update(emailMessage,isAttachmentSyncNeeded:false);
			Assert.AreEqual("Your visit on Monday",Fake.DictMessages[emailMessage.EmailMessageNum].Subject);
			Assert.IsTrue(_server.GetRequests().Any(x => x.Method=="PUT" && x.GetHeader("If-Match")=="\"m1\""),"The ETag read first.");
		}

		///<summary>As the message's window: what it shows and the state it saves with are of one answer, and what somebody else saved since stays.</summary>
		[TestMethod]
		public void ADraftOfAWindow_ChangedByAnotherSinceItWasOpened_IsNeitherWrittenOverNorDeleted() {
			B.EmailMessage emailMessage=NewMessage();
			B.EmailMessages.Insert(emailMessage);
			EmailMessage emailMessageStored=Fake.DictMessages[emailMessage.EmailMessageNum];
			emailMessageStored.Subject="Changed before it was opened";
			ApiEmail.Open(emailMessage);
			Assert.AreEqual("Changed before it was opened",emailMessage.Subject);
			emailMessage.Subject="The first change here";
			B.EmailMessages.Update(emailMessage,isAttachmentSyncNeeded:false);
			emailMessage.Subject="The second change here";
			B.EmailMessages.Update(emailMessage,isAttachmentSyncNeeded:false);
			Assert.AreEqual("The second change here",emailMessageStored.Subject,"Its own save is no change of somebody else.");
			emailMessageStored.Subject="Changed by the other one";
			Fake.DictMessageVersions[emailMessage.EmailMessageNum]++;
			emailMessage.BodyText="See you on Monday.";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.EmailMessages.Update(emailMessage));
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.EmailMessages.Delete(emailMessage));
			Assert.AreEqual("Changed by the other one: See you soon.",emailMessageStored.Subject+": "+emailMessageStored.BodyText);
		}

		///<summary>Of a message whose text is closed only its place is saved. That somebody read it meanwhile is nothing against that.</summary>
		[TestMethod]
		public void ThePlaceOfAReceivedMessage_ChangedByAnotherSinceItWasOpened_IsNotWrittenOver() {
			B.EmailMessage emailMessage=NewMessage();
			B.EmailMessages.Insert(emailMessage);
			EmailMessage emailMessageStored=Fake.DictMessages[emailMessage.EmailMessageNum];
			emailMessageStored.SentOrReceived="Read";
			emailMessage.SentOrReceived=B.EmailSentOrReceived.Read;
			Fake.ListRequests.Clear();
			ApiEmail.Open(emailMessage);
			Assert.AreEqual(0,Fake.ListRequests.Count,"Nothing is asked for it.");
			Fake.DictMessageVersions[emailMessage.EmailMessageNum]++;
			emailMessage.HideIn=B.HideInFlags.EmailInbox;
			B.EmailMessages.Update(emailMessage);
			CollectionAssert.AreEqual(new[] { "EmailInbox" },emailMessageStored.HideIn);
			emailMessage.HideInOpened=B.HideInFlags.None;
			emailMessage.HideIn=B.HideInFlags.AccountCommLog;
			StringAssert.StartsWith(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.EmailMessages.Update(emailMessage)).Message,"This message was changed on another computer.");
			CollectionAssert.AreEqual(new[] { "EmailInbox" },emailMessageStored.HideIn);
		}

		///<summary>A saved draft is changed by the fields sent, so what the message has no more is said.</summary>
		[TestMethod]
		public void Send_OfASavedDraft_SaysWhatItHasNoMore_ANewMessageDoesNot() {
			B.EmailMessage emailMessage=NewMessage();
			emailMessage.AptNum=0;
			emailMessage.HtmlType=B.EmailType.Regular;
			B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Recall);
			Assert.IsFalse(GetLast().ContainsKey("AptNum"));
			Assert.IsFalse(GetLast().ContainsKey("HtmlText"));
			B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Recall);
			foreach(string name in new[] { "AptNum","HtmlText" }) {
				Assert.IsTrue(GetLast().ContainsKey(name),name);
				Assert.IsNull(GetLast()[name],name);
			}
			Assert.AreEqual(emailMessage.PatNum,(long)GetLast()["PatNum"]!);

			System.Text.Json.Nodes.JsonObject GetLast() {
				return System.Text.Json.Nodes.JsonNode.Parse(Fake.ListBodies.Last(x => x.request=="POST /emailmessages/Send").body)!.AsObject();
			}
		}

		[TestMethod]
		public void Send_ForThePurpose_SignedOrDirect_RecordedStateCopiedBack() {
			B.EmailMessage emailMessage=NewMessage();
			B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Recall,isSigned:true);
			Assert.AreEqual(B.EmailSentOrReceived.Sent,emailMessage.SentOrReceived);
			Assert.IsTrue(emailMessage.EmailMessageNum>0);
			Assert.AreEqual(7L,emailMessage.UserNum);
			EmailMessageSend emailMessageSend=JsonSerializer.Deserialize<EmailMessageSend>(Fake.ListBodies.Single(x => x.request=="POST /emailmessages/Send").body,
				ApiJson.Options)!;
			Assert.AreEqual("Recall",emailMessageSend.Purpose);
			Assert.AreEqual(true,emailMessageSend.Sign);
			Assert.AreEqual(false,emailMessageSend.Direct);
			Assert.AreEqual(11L,emailMessageSend.EmailAddressNum);
			Assert.IsTrue(_server.GetRequests().Single(x => x.PathAndQuery.EndsWith("/emailmessages/Send",StringComparison.Ordinal)).GetHeader("Idempotency-Key")!="",
				"One key per click: a retry is never sent twice.");
			//The older overload: a person's e-mail is Individual; Direct goes as Direct.
			B.EmailMessage emailMessageDirect=NewMessage();
			B.EmailMessages.SendEmail(emailMessageDirect,NewAddress(),null,useDirect:true);
			Assert.AreEqual(B.EmailSentOrReceived.SentDirect,emailMessageDirect.SentOrReceived);
			EmailMessageSend emailMessageSendDirect=JsonSerializer.Deserialize<EmailMessageSend>(Fake.ListBodies.Last().body,ApiJson.Options)!;
			Assert.AreEqual("Individual",emailMessageSendDirect.Purpose);
			Assert.AreEqual(true,emailMessageSendDirect.Direct);
		}

		///<summary>EMAIL-PICTURES: a message with a picture that is not in the e-mail pictures is not sent, whichever way its HTML is written, and nothing is recorded.</summary>
		[TestMethod]
		public void Send_APictureFromElsewhere_IsRefusedWithoutACall() {
			//The preferences of an earlier test stay, with the images in the database: there is no folder of e-mail pictures.
			List<B.Pref> listPrefsBefore=B.Prefs.DictIsNull() ? new List<B.Pref>() : Enum.GetNames<B.PrefName>().Where(x => B.Prefs.GetContainsKey(x)).Select(x => B.Prefs.GetOne(x)).ToList();
			bool isNullBefore=B.Prefs.DictIsNull();
			const string FOLDER_USED=nameof(B.PrefName.AtoZfolderUsed);
			B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(listPrefsBefore.Where(x => x.PrefName!=FOLDER_USED).Append(new B.Pref { PrefName=FOLDER_USED,ValueString="0" }).ToList()));
			try {
				foreach(B.EmailType emailType in new[] { B.EmailType.RawHtml,B.EmailType.Html }) {
					B.EmailMessage emailMessage=NewMessage();
					emailMessage.HtmlType=emailType;
					emailMessage.BodyText="Hello <img src=\"C:\\Pictures\\logo.png\"></img>";
					emailMessage.HtmlText=emailMessage.BodyText;
					foreach(bool isDirect in new[] { false,true }) {
						ApplicationException ex=Assert.Throws<ApplicationException>(() => B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Individual,useDirect:isDirect));
						Assert.AreEqual("A picture in this message is not in the e-mail pictures: logo.png. Insert it with the picture button.",ex.Message);
					}
				}
				Assert.AreEqual(0,Fake.ListRequests.Count);
				//A web address and a name go as they are written; the API looks for the name.
				B.EmailMessage emailMessageSent=NewMessage();
				emailMessageSent.HtmlType=B.EmailType.RawHtml;
				emailMessageSent.BodyText="<img src=\"https://www.example.com/a.png\"><img src='logo.png'><img src=\"sub\\a &amp; b.png\">";
				B.EmailMessages.SendEmail(emailMessageSent,NewAddress(),B.EmailPurpose.Individual);
				EmailMessageSend emailMessageSend=JsonSerializer.Deserialize<EmailMessageSend>(Fake.ListBodies.Single(x => x.request=="POST /emailmessages/Send").body,ApiJson.Options)!;
				Assert.AreEqual("<img src=\"https://www.example.com/a.png\"><img src=\"logo.png\"><img src=\"sub/a &amp; b.png\">",emailMessageSend.BodyText);
			}
			finally {
				if(isNullBefore) {
					B.Prefs.ClearCache();
				}
				else {
					B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(listPrefsBefore));
				}
			}
		}

		[TestMethod]
		public void Send_RefusedByTheMailService_RecordedFailed_ReasonThrown() {
			Fake.SendFailReason="550 mailbox unavailable";
			B.EmailMessage emailMessage=NewMessage();
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(
				() => B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Individual));
			Assert.AreEqual("550 mailbox unavailable",ex.Message);
			Assert.AreEqual(B.EmailSentOrReceived.SendFailed,emailMessage.SentOrReceived);
		}

		///<summary>Where nobody can be asked, a message that may have gone isn't sent again.</summary>
		[TestMethod]
		public void Send_OfAMessageThatMayHaveBeenSent_IsAsked_NeverSentAgainByItself() {
			Fake.IsSendInDoubt=true;
			B.EmailMessage emailMessage=NewMessage();
			Assert.ThrowsExactly<EmailSendInDoubtException>(() => B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Individual));
			Assert.IsTrue(emailMessage.IsSendInDoubt);
			Assert.AreEqual(B.EmailSentOrReceived.SendFailed,emailMessage.SentOrReceived);
			Assert.AreEqual("May have been sent",B.EmailMessages.GetStateText(emailMessage));
			Fake.IsSendInDoubt=false;
			Assert.ThrowsExactly<EmailSendInDoubtException>(() => B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Individual));
			Assert.ThrowsExactly<OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException>(
				() => B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Individual,funcConfirmSendAgain:() => false));
			Assert.AreEqual(1,Fake.CountSends);
			B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Individual,funcConfirmSendAgain:() => true);
			Assert.AreEqual(2,Fake.CountSends);
			Assert.AreEqual(B.EmailSentOrReceived.Sent,emailMessage.SentOrReceived);
			Assert.IsFalse(emailMessage.IsSendInDoubt);
		}

		[TestMethod]
		public void AMessageThatMayHaveBeenSent_IsHidden_AndANewOneTakesItsTextAlong() {
			Fake.IsSendInDoubt=true;
			B.EmailMessage emailMessage=NewMessage();
			emailMessage.Attachments.Add(new B.EmailAttach { EmailAttachNum=5,DisplayedFileName="map.pdf",ActualFileName="Out\\map.pdf" });
			emailMessage.Attachments.Add(new B.EmailAttach { EmailAttachNum=6,DisplayedFileName="smime.p7s",ActualFileName="Out\\smime.p7s" });
			Assert.ThrowsExactly<EmailSendInDoubtException>(() => B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Individual));
			emailMessage.HideIn=B.HideInFlags.EmailInbox;
			B.EmailMessages.Update(emailMessage);
			Assert.AreEqual("{\"HideIn\":[\"EmailInbox\"]}",Fake.ListBodies.Last().body);
			B.EmailMessage emailMessageNew=B.EmailMessages.CreateFromSendInDoubt(emailMessage);
			Assert.AreEqual(0L,emailMessageNew.EmailMessageNum);
			Assert.AreEqual(B.EmailSentOrReceived.Neither,emailMessageNew.SentOrReceived);
			Assert.IsFalse(emailMessageNew.IsSendInDoubt);
			Assert.AreEqual("",emailMessageNew.FailReason);
			Assert.AreEqual(B.HideInFlags.None,emailMessageNew.HideIn);
			Assert.AreEqual("See you soon.",emailMessageNew.BodyText);
			Assert.AreEqual("map.pdf:0",string.Join("|",emailMessageNew.Attachments.Select(x => x.DisplayedFileName+":"+x.EmailAttachNum)));
			Assert.AreEqual(5L,emailMessage.Attachments[0].EmailAttachNum);
		}

		[TestMethod]
		public void Send_Refusals_AnsweredByTheWindows() {
			Dictionary<string,Func<EmailSendRefusedException,bool>> dictChecks=new Dictionary<string,Func<EmailSendRefusedException,bool>> {
				{ EmailApiClient.CodeAddressNotReady,x => x.IsAddressNotReady && !x.IsRecipientSkipped },
				{ EmailApiClient.CodeOptedOut,x => x.IsRecipientSkipped && x.Reason==EmailRecipients.ReasonOptedOut },
				{ EmailApiClient.CodeDoNotContact,x => x.IsRecipientSkipped && x.Reason==EmailRecipients.ReasonDoNotContact },
				{ EmailApiClient.CodeConsentUnknown,x => x.IsRecipientSkipped && x.Status==503 },
				{ EmailApiClient.CodeUnsubscribePageNotSet,x => x.IsUnsubscribePageNotSet && !x.IsRecipientSkipped },
			};
			foreach(KeyValuePair<string,Func<EmailSendRefusedException,bool>> keyValuePair in dictChecks) {
				Fake.SendRefuseCode=keyValuePair.Key;
				B.EmailMessage emailMessage=NewMessage();
				EmailSendRefusedException ex=Assert.ThrowsExactly<EmailSendRefusedException>(
					() => B.EmailMessages.SendEmail(emailMessage,NewAddress(),B.EmailPurpose.Confirmation),keyValuePair.Key);
				Assert.IsTrue(keyValuePair.Value(ex),keyValuePair.Key);
				Assert.AreEqual(4001L,ex.PatNum);
				Assert.AreEqual(11L,ex.EmailAddressNum);
				Assert.AreEqual(0L,emailMessage.EmailMessageNum,"Nothing sent or recorded.");
				StringAssert.DoesNotMatch(ex.Message,new System.Text.RegularExpressions.Regex("Synthetic detail"),"The problem's detail never reaches the user.");
			}
			Fake.SendRefuseCode=EmailApiClient.CodeUnsubscribePageNotSet;
			EmailSendRefusedException exPage=Assert.ThrowsExactly<EmailSendRefusedException>(
				() => B.EmailMessages.SendEmail(NewMessage(),NewAddress(),B.EmailPurpose.Recall));
			StringAssert.Contains(exPage.Message,"Setup > CRM","Says where the unsubscribe page is set.");
			StringAssert.Contains(exPage.Message,"Unsubscribe page");
		}

		[TestMethod]
		public void Send_NoAddressChosen_RefusedWithoutACall() {
			Assert.ThrowsExactly<ApplicationException>(() => B.EmailMessages.SendEmail(NewMessage(),new B.EmailAddress(),B.EmailPurpose.Statement));
			Assert.AreEqual(0,Fake.ListRequests.Count);
		}

		[TestMethod]
		public void DeleteBeforeDate_TheBackupsArchive_ReturnsHowMany() {
			Fake.DictMessages[1]=new EmailMessage { EmailMessageNum=1,MsgDateTime=new DateTimeOffset(2020,1,2,0,0,0,TimeSpan.Zero) };
			Fake.DictMessages[2]=new EmailMessage { EmailMessageNum=2,MsgDateTime=new DateTimeOffset(2026,12,1,0,0,0,TimeSpan.Zero) };
			Fake.DictMessageVersions[1]=1;
			Fake.DictMessageVersions[2]=1;
			Assert.AreEqual(1L,B.EmailMessages.DeleteBeforeDate(new DateTime(2025,1,1)));
			CollectionAssert.AreEqual(new[] { 2L },Fake.DictMessages.Keys.ToList());
		}

		///<summary>The area is routed in every build, also with a server that would answer 400 to this check: only one that lists EmailDateCheck is asked.</summary>
		[TestMethod]
		public void TheMessagesDates_AreCheckedOnlyByAServerThatHasTheCheck() {
			WideArea wideArea=WideMaintenance.GetAreas(B.DbmMode.Fix).Single();
			Assert.AreEqual("Email emailmessage",wideArea.Area+" "+string.Join(" ",wideArea.Tables));
			SystemCapabilities systemCapabilities=new SystemCapabilities();
			systemCapabilities.Parts.Add(FakeEmailApi.MakePart());
			foreach(SystemCapabilities? systemCapabilitiesOld in new[] { null,systemCapabilities }) {
				WideMaintenance.FuncGetCapabilitiesOverride=() => systemCapabilitiesOld;
				WideFix wideFixOld=WideMaintenance.RunFix(wideArea,"DatesNoZeros");
				Assert.IsTrue(wideFixOld.IsRefused);
				Assert.AreEqual("DatesNoZeros (e-mail): not fixed: not available in this version of the OpenPMS API.\r\n",wideFixOld.Log);
			}
			Assert.AreEqual(0,Fake.ListRequests.Count,"nothing is sent");
			systemCapabilities=new SystemCapabilities();
			systemCapabilities.Parts.Add(FakeEmailApi.MakePart(isEmailDateCheck:true));
			WideMaintenance.FuncGetCapabilitiesOverride=() => systemCapabilities;
			Fake.CountMaintenance=3;
			WideFix wideFix=WideMaintenance.RunFix(wideArea,"DatesNoZeros");
			Assert.AreEqual("Fixed: 3 3 False",wideFix.Log+" "+wideFix.NumberFixed+" "+wideFix.IsRefused);
			Assert.AreEqual("POST /emailmessages/Maintenance",Fake.ListBodies.Single().request);
			using JsonDocument jsonDocument=JsonDocument.Parse(Fake.ListBodies.Single().body);
			Assert.AreEqual("Mode=Fix Name=DatesNoZeros",string.Join(" ",jsonDocument.RootElement.EnumerateObject().Select(x => x.Name+"="+x.Value.GetString()).OrderBy(x => x,StringComparer.Ordinal)));
		}
		#endregion Messages

		#region The list windows' check
		[TestMethod]
		public void Check_SkippedWithReasons_InChunksOfAThousand() {
			List<EmailRecipient> listRecipients=Enumerable.Range(1,1501).Select(x => new EmailRecipient { PatNum=x,Address="pat"+x+"@example.com",
				Name="Patient "+x }).ToList();
			Fake.DictSkipped[3]=EmailRecipients.ReasonOptedOut;
			Fake.DictSkipped[1200]=EmailRecipients.ReasonDoNotContact;
			List<EmailRecipientSkipped> listSkipped=EmailRecipients.CheckBeforeSend(B.EmailPurpose.Recall,listRecipients);
			Assert.AreEqual(2,Fake.CountChecks,"1501 patients: two calls.");
			CollectionAssert.AreEqual(new[] { 3L,1200L },listSkipped.Select(x => x.PatNum).ToList());
			Assert.IsTrue(EmailRecipients.IsSkipped(listSkipped,3," PAT3@example.com "));
			Assert.IsFalse(EmailRecipients.IsSkipped(listSkipped,4,"pat4@example.com"));
			//Patients Not E-mailed: a row each (the reason as a sentence, the list), Copy's tab-separated text, and the line above the list.
			CollectionAssert.AreEqual(new[] { "Patient 3","Unsubscribed, or opted out of e-mail in the chart.","Recall" },
				EmailRecipients.GetSkippedCells(listSkipped[0],"Recall"));
			Assert.AreEqual("Patient\tReason\tList\r\nPatient 3\tUnsubscribed, or opted out of e-mail in the chart.\tRecall\r\n"
				+"Patient 1200\tThe contact preference is Do Not Contact.\tRecall",EmailRecipients.GetSkippedCopyText(listSkipped,"Recall"));
			Assert.AreEqual("No e-mail is sent: every selected patient is skipped (2).",EmailRecipients.GetSkippedIntro(EmailSkippedWhen.AllSkipped,2));
			Assert.AreEqual("These selected patients are not e-mailed (2). The others are e-mailed after you close this window and confirm.",
				EmailRecipients.GetSkippedIntro(EmailSkippedWhen.BeforeSending,2));
			EmailCheckPurposeSent("Recall");
		}

		private void EmailCheckPurposeSent(string purpose) {
			CheckEmailRecipientsRequest checkEmailRecipientsRequest=JsonSerializer.Deserialize<CheckEmailRecipientsRequest>(
				Fake.ListBodies.First(x => x.request=="POST /emailmessages/CheckRecipients").body,ApiJson.Options)!;
			Assert.AreEqual(purpose,checkEmailRecipientsRequest.Purpose);
		}

		[TestMethod]
		public void Check_NotRouted_NothingAsked_UnsubscribePageRefusalSaysWhere() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.AreEqual(0,EmailRecipients.CheckBeforeSend(B.EmailPurpose.Confirmation,new List<EmailRecipient> { new EmailRecipient { PatNum=1 } }).Count);
			Assert.AreEqual(0,Fake.CountChecks);
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Email;
			Fake.CheckRefuseCode=EmailApiClient.CodeUnsubscribePageNotSet;
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => EmailRecipients.CheckBeforeSend(B.EmailPurpose.Confirmation,
				new List<EmailRecipient> { new EmailRecipient { PatNum=1,Address="pat1@example.com" } }));
			Assert.AreEqual(EmailApiClient.CodeUnsubscribePageNotSet,ex.Code);
			StringAssert.Contains(EmailRecipients.GetUnsubscribePageNotSetText(),"Email > Unsubscribe page");
		}

		[TestMethod]
		public void Match_ByPatientAndAddress_ThenPatient_ThenPlace() {
			List<EmailRecipient> listChunk=new List<EmailRecipient> {
				new EmailRecipient { PatNum=1,Address="a@example.com",Name="A" },
				new EmailRecipient { PatNum=1,Address="b@example.com",Name="B" },
				new EmailRecipient { PatNum=2,Address="c@example.com",Name="C" },
			};
			List<EmailRecipientCheckItemsItem> listAnswers=new List<EmailRecipientCheckItemsItem> {
				new EmailRecipientCheckItemsItem { PatNum=1,Address="B@EXAMPLE.COM",Allowed=false,Reason=EmailRecipients.ReasonInvalidAddress },
				new EmailRecipientCheckItemsItem { PatNum=1,Address=null,Allowed=true },
				new EmailRecipientCheckItemsItem { PatNum=2,Address="c@example.com",Allowed=false,Reason="SomethingLater" },
			};
			List<EmailRecipientSkipped> listSkipped=EmailRecipients.Match(listChunk,listAnswers);
			CollectionAssert.AreEqual(new[] { "B","C" },listSkipped.Select(x => x.Name).ToList());
			Assert.AreEqual("skipped by the OpenPMS API (SomethingLater)",EmailRecipients.GetReasonText("SomethingLater"),"A reason of a later API.");
		}
		#endregion The list windows' check

		#region Sign-in
		[TestMethod]
		public void SignIn_Browser_TheRedirectComesBackToTheLoopbackListener_TheApiCompletesIt() {
			string urlOpened="";
			EmailSignInFlow emailSignInFlow=new EmailSignInFlow(ApiEmail.GetClient(),url => {
				urlOpened=url;
				//The browser: Google or Microsoft redirect to the loopback address with the code and the state.
				System.Threading.Tasks.Task.Run(async () => {
					using HttpClient httpClient=new HttpClient();
					await httpClient.GetAsync(Fake.SignInRedirectUri+"?code=synthetic-code&state="+Fake.SignInState);
				});
			},(code,uri) => Assert.Fail("No device code for the browser."));
			emailSignInFlow.BrowserTimeoutOverride=TimeSpan.FromSeconds(30);
			EmailSignIn emailSignIn=emailSignInFlow.RunAsync(11,EmailSignInMethod.Browser,isDownloading:true,"127.0.0.1",CancellationToken.None)
				.GetAwaiter().GetResult();
			Assert.AreEqual(EmailSignInFlow.StatusSignedIn,emailSignIn.Status);
			Assert.AreEqual("frontdesk@example.com",emailSignIn.SignedInAs);
			StringAssert.StartsWith(urlOpened,"https://login.example.com/authorize");
			StringAssert.StartsWith(Fake.SignInRedirectUri,"http://127.0.0.1:");
			EmailSignInRequest emailSignInRequest=JsonSerializer.Deserialize<EmailSignInRequest>(
				Fake.ListBodies.First(x => x.request=="POST /emailaddresses/11/SignIn").body,ApiJson.Options)!;
			Assert.AreEqual(true,emailSignInRequest.Download);
			Assert.AreEqual("Browser",emailSignInRequest.Method);
			CompleteEmailAddressSignInRequest completeRequest=JsonSerializer.Deserialize<CompleteEmailAddressSignInRequest>(
				Fake.ListBodies.First(x => x.request=="POST /emailaddresses/11/CompleteSignIn").body,ApiJson.Options)!;
			Assert.AreEqual("synthetic-code",completeRequest.Code,"The code goes to the API, which exchanges it; the program keeps no token.");
		}

		[TestMethod]
		public void SignIn_DeviceCode_ShownThenPolledUntilSignedIn() {
			string shown="";
			EmailSignInFlow emailSignInFlow=new EmailSignInFlow(ApiEmail.GetClient(),url => Assert.Fail("No browser for the device code."),
				(code,uri) => shown=code+" at "+uri);
			emailSignInFlow.PollIntervalOverride=TimeSpan.FromMilliseconds(10);
			EmailSignIn emailSignIn=emailSignInFlow.RunAsync(11,EmailSignInMethod.DeviceCode,isDownloading:false,"localhost",CancellationToken.None)
				.GetAwaiter().GetResult();
			Assert.AreEqual(EmailSignInFlow.StatusSignedIn,emailSignIn.Status);
			Assert.AreEqual("ABCD-EFGH at https://login.example.com/device",shown);
			Assert.AreEqual(3,Fake.CountSignInReads,"Read until it ended.");
		}

		[TestMethod]
		public void SignIn_Texts_RedirectHost() {
			Assert.AreEqual("localhost",EmailSignInFlow.GetRedirectHost(B.OAuthType.Microsoft,"http://localhost"));
			Assert.AreEqual("127.0.0.1",EmailSignInFlow.GetRedirectHost(B.OAuthType.Microsoft,"http://127.0.0.1"));
			Assert.AreEqual("127.0.0.1",EmailSignInFlow.GetRedirectHost(B.OAuthType.Google,"http://localhost"));
			Assert.AreEqual("The sign-in was cancelled.",EmailSignInFlow.GetFailureText(new EmailSignIn { Status="Failed",Error="access_denied" }));
			Assert.AreEqual("The sign-in took longer than 10 minutes and expired. Try again.",EmailSignInFlow.GetFailureText(new EmailSignIn { Status="Expired" }));
			Assert.AreEqual("No password is stored.",EmailCredentialText.GetPasswordText(null));
			Assert.AreEqual("A password is stored.",
				EmailCredentialText.GetPasswordText(new EmailAddress { CredentialState=EmailCredentialText.StateStored }));
			Assert.AreEqual("Signed in as frontdesk@example.com",
				EmailCredentialText.GetSignInText(new EmailAddress { CredentialState=EmailCredentialText.StateStored,SignedInAs="frontdesk@example.com" }));
		}
		#endregion Sign-in

		#region Certificates
		[TestMethod]
		public void Certificates_CheckIsADryRun_ReplacingNeedsTheThumbprints_TheTextsSayWhat() {
			Fake.ListCertificates.Add(new EmailCertificate { Subject="frontdesk@example.com",Thumbprint="OLD1",Purpose="Both",Binding="Address",
				NotAfter=new DateTimeOffset(2027,1,31,0,0,0,TimeSpan.Zero),IsValidToday=true });
			EmailApiClient emailApiClient=ApiEmail.GetClient();
			EmailCertificateImport emailCertificateImportCheck=emailApiClient.ImportCertificate(11,"AAAA","synthetic-password",isDryRun:true,null);
			CollectionAssert.AreEqual(new[] { "OLD1" },EmailCertificateWindow.GetReplaceThumbprints(emailCertificateImportCheck));
			Assert.AreEqual(1,Fake.ListCertificates.Count,"The dry run keeps nothing.");
			StringAssert.Contains(EmailCertificateWindow.DescribeImport(emailCertificateImportCheck),"Replaces, after asking:");
			StringAssert.Contains(EmailCertificateWindow.GetReplaceQuestion(emailCertificateImportCheck),"OLD1");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => emailApiClient.ImportCertificate(11,"AAAA","synthetic-password",isDryRun:false,null));
			Assert.AreEqual(EmailCertificateWindow.CodeWouldReplace,ex.Code);
			emailApiClient.ImportCertificate(11,"AAAA","synthetic-password",isDryRun:false,new List<string> { "OLD1" });
			CollectionAssert.AreEqual(new[] { "AA11" },Fake.ListCertificates.Select(x => x.Thumbprint).ToList());
			Assert.AreEqual(422,Assert.ThrowsExactly<ApiException>(() => emailApiClient.ImportCertificate(11,"AAAA","wrong",isDryRun:true,null)).Status);
			string inStore=EmailCertificateWindow.GetInStoreText(emailApiClient,11,"frontdesk@example.com");
			StringAssert.Contains(inStore,"frontdesk@example.com, signing and encryption, for the address, valid until");
			StringAssert.Contains(inStore,"Trusted by a trust anchor of the practice: yes");
			Assert.IsFalse(Fake.ListBodies.Any(x => x.request.EndsWith("/Certificates",StringComparison.Ordinal) && x.request.StartsWith("GET",StringComparison.Ordinal)
				&& x.body.Contains("synthetic-password")),"Nothing echoes the password.");
		}

		[TestMethod]
		public void CertificateFile_MissingEmptyOrTooLarge_RefusedAsAWhole() {
			Assert.AreNotEqual("",EmailCertificateWindow.ReadFile("",EmailCertificateWindow.MaxBytesPkcs12).Error);
			string folder=Path.Combine(Path.GetTempPath(),"opms-email-cert-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				string pathEmpty=Path.Combine(folder,"empty.pfx");
				File.WriteAllBytes(pathEmpty,Array.Empty<byte>());
				Assert.AreNotEqual("",EmailCertificateWindow.ReadFile(pathEmpty,EmailCertificateWindow.MaxBytesPkcs12).Error);
				string pathLarge=Path.Combine(folder,"large.pfx");
				File.WriteAllBytes(pathLarge,new byte[EmailCertificateWindow.MaxBytesPkcs12+1]);
				Assert.AreNotEqual("",EmailCertificateWindow.ReadFile(pathLarge,EmailCertificateWindow.MaxBytesPkcs12).Error);
				string pathOk=Path.Combine(folder,"ok.pfx");
				File.WriteAllBytes(pathOk,new byte[] { 1,2,3 });
				EmailCertificateFile emailCertificateFile=EmailCertificateWindow.ReadFile(pathOk,EmailCertificateWindow.MaxBytesPkcs12);
				Assert.AreEqual("",emailCertificateFile.Error);
				Assert.AreEqual("AQID",emailCertificateFile.Base64);
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
			Assert.IsTrue(EmailCertificateWindow.MaxBytesPkcs12*4/3<=200000,"Within the specification's bound on Pkcs12 once in base64.");
			Assert.IsTrue(EmailCertificateWindow.MaxBytesAnchor*4/3<=100000,"Within the bound on Certificate once in base64.");
		}
		#endregion Certificates

		#region Edit Patient's opt-out box (OS-OPTOUT)
		[TestMethod]
		public void OptOuts_BoxShowsAll_SavesOnlyTheChangedMode_WithIfMatch() {
			Fake.DictOptOuts[4001]=(new List<string> { "All" },new List<string> { "WebSchedRecall" },3);
			CommOptOutEdit commOptOutEdit=CommOptOutEdit.Load(4001);
			Assert.IsTrue(commOptOutEdit.IsTextAll);
			Assert.IsFalse(commOptOutEdit.IsEmailAll,"A kind other than All is not All.");
			Assert.AreEqual(CommOptOutSaveOutcome.Saved,commOptOutEdit.Save(isTextAll:true,isEmailAll:true));
			RecordedRequest recordedRequestPut=_server.GetRequests().Single(x => x.Method=="PUT");
			Assert.AreEqual("\"o3\"",recordedRequestPut.GetHeader("If-Match"));
			PatientCommOptOutsUpdate patientCommOptOutsUpdate=JsonSerializer.Deserialize<PatientCommOptOutsUpdate>(recordedRequestPut.Body,ApiJson.Options)!;
			Assert.IsNull(patientCommOptOutsUpdate.Text,"Text did not change: left out, so its kinds stay.");
			CollectionAssert.AreEqual(new[] { "All" },patientCommOptOutsUpdate.Email);
			Assert.IsTrue(commOptOutEdit.IsEmailAll);
			int countRequests=Fake.ListRequests.Count;
			Assert.AreEqual(CommOptOutSaveOutcome.Saved,commOptOutEdit.Save(isTextAll:true,isEmailAll:true));
			Assert.AreEqual(countRequests,Fake.ListRequests.Count,"Nothing changed: no call.");
			Assert.AreEqual(CommOptOutSaveOutcome.Saved,commOptOutEdit.Save(isTextAll:false,isEmailAll:true));
			Assert.AreEqual(0,Fake.DictOptOuts[4001].text.Count,"Off is the empty list.");
		}

		[TestMethod]
		public void OptOuts_ChangedElsewhere_412RefillsTheBox_NothingSaved() {
			CommOptOutEdit commOptOutEdit=CommOptOutEdit.Load(4001);
			Fake.ChangeOptOutsElsewhere(4001,new List<string>(),new List<string> { "All" });
			Assert.AreEqual(CommOptOutSaveOutcome.ChangedMeanwhile,commOptOutEdit.Save(isTextAll:true,isEmailAll:false));
			Assert.IsTrue(commOptOutEdit.IsEmailAll,"The box shows what the other computer saved.");
			Assert.IsFalse(commOptOutEdit.IsTextAll);
			CollectionAssert.AreEqual(new[] { "All" },Fake.DictOptOuts[4001].email);
			Assert.AreEqual(0,Fake.DictOptOuts[4001].text.Count,"The refused change was not saved.");
			StringAssert.Contains(PatientCommOptOutsApi.GetChangedText(),"changed on another computer");
		}

		[TestMethod]
		public void OptOuts_ApiDown_UnchangedSaves_ChangeRefused_NeverTheTable() {
			CommOptOutEdit commOptOutEdit=CommOptOutEdit.Load(4001);
			commOptOutEdit.FuncIsRoutedOverride=() => throw ApiAreaUnavailableException.MakeNoAddress(ApiArea.CommOptOut);
			Assert.AreEqual(CommOptOutSaveOutcome.Saved,commOptOutEdit.Save(isTextAll:false,isEmailAll:false),"Nothing to save: the patient saves.");
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => commOptOutEdit.Save(isTextAll:true,isEmailAll:false));
			Assert.IsNull(commOptOutEdit.CommOptOutDirect,"Never the table.");
		}

		[TestMethod]
		public void OptOuts_StatementsNeverOffered_TheApiRefusesThem() {
			PatientCommOptOutsState state=PatientCommOptOutsApi.Get(4001);
			using IDisposable allowed=ReleasedServer.Allow("updatePatientCommOptOuts Email[]=Statements");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => PatientCommOptOutsApi.Update(state,
				new PatientCommOptOutsUpdate { Email=new List<string> { "Statements" } }));
			Assert.AreEqual(422,ex.Status);
			Assert.AreEqual(PatientCommOptOutsApi.CodeStatementsNotOptional,ex.Code);
			Assert.IsNull(PatientCommOptOutsApi.MakeUpdate(state,false,false));
			Assert.IsFalse(typeof(CommOptOutEdit).GetMethods().Any(x => x.GetParameters().Any(y => y.Name!=null
				&& y.Name.Contains("Statement",StringComparison.OrdinalIgnoreCase))),"The box offers Text and Email only.");
		}

		[TestMethod]
		public void OptOuts_Upsert_RefusedWhenRouted() {
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => B.CommOptOuts.Upsert(new B.CommOptOut { PatNum=4001 }));
			StringAssert.Contains(ex.Message,"OpenPMS API");
			Assert.AreEqual(0,Fake.ListRequests.Count);
		}
		#endregion Edit Patient's opt-out box (OS-OPTOUT)
	}
}
