// Deleting a sent or received e-mail asks for the permission Email Delete, in the Email Inbox and in Edit Email; hiding one, and deleting one that was
// never sent, ask nothing (owner, 2026-12-27). The windows are built in memory and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class EmailDeletePermissionDbTests {
		private Userod? _userodBefore;
		private readonly List<EmailMessage> _listEmailMessages=new List<EmailMessage>();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//the messages are in this database, as the API would keep them
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_userodBefore!=null) {
				Security.CurUser=_userodBefore;
			}
			_listEmailMessages.ForEach(EmailMessages.Delete);
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		[TestMethod]
		public void OnlyAMessageThatWasNeverSentAsksNothing() {
			foreach(EmailSentOrReceived emailSentOrReceived in Enum.GetValues(typeof(EmailSentOrReceived))) {
				Assert.AreEqual(emailSentOrReceived!=EmailSentOrReceived.Neither,
					EmailMessages.IsDeletePermissionNeeded(new EmailMessage { SentOrReceived=emailSentOrReceived }),emailSentOrReceived.ToString());
			}
		}

		[DataTestMethod]
		[DataRow(EmailSentOrReceived.Read,false,false)]
		[DataRow(EmailSentOrReceived.Read,true,true)]//must stay so: with the permission it is deleted
		[DataRow(EmailSentOrReceived.WebMailReceived,false,false)]
		[DataRow(EmailSentOrReceived.WebMailReceived,true,true)]//must stay so
		public void InboxDeleteAsksForThePermission(EmailSentOrReceived emailSentOrReceived,bool hasPermission,bool isDeleted) {
			EmailMessage emailMessage=NewMessage(emailSentOrReceived,0);
			LogIn(hasPermission);
			List<string> listMessages=DeleteInInbox(emailMessage);
			Assert.AreEqual(isDeleted,!IsThere(emailMessage),string.Join("; ",listMessages));
			Assert.AreEqual(!hasPermission,listMessages.Any(x => x.Contains("Email Delete")),string.Join("; ",listMessages));
		}

		///<summary>Must stay so.</summary>
		[TestMethod]
		public void InboxDeleteOfAPatientsMessageOnlyHidesItAndAsksNothing() {
			EmailMessage emailMessage=NewMessage(EmailSentOrReceived.Read,PatientT.CreatePatient("MailDelete").PatNum);
			LogIn(false);
			List<string> listMessages=DeleteInInbox(emailMessage);
			Assert.IsFalse(listMessages.Any(x => x.Contains("Email Delete")),string.Join("; ",listMessages));
			Assert.IsTrue(IsThere(emailMessage));
			Assert.IsTrue(EmailMessages.GetOne(emailMessage.EmailMessageNum).HideIn.HasFlag(HideInFlags.EmailInbox));
		}

		[TestMethod]
		public void WithoutThePermissionNothingOfAMixedChoiceIsDoneInTheInbox() {
			EmailMessage emailMessagePatient=NewMessage(EmailSentOrReceived.Read,PatientT.CreatePatient("MailDeleteMixed").PatNum);
			EmailMessage emailMessage=NewMessage(EmailSentOrReceived.Read,0);
			LogIn(false);
			DeleteInInbox(emailMessagePatient,emailMessage);
			Assert.IsTrue(IsThere(emailMessage));
			Assert.AreEqual(HideInFlags.None,EmailMessages.GetOne(emailMessagePatient.EmailMessageNum).HideIn);
		}

		[DataTestMethod]
		[DataRow(EmailSentOrReceived.Sent,false,false)]
		[DataRow(EmailSentOrReceived.Sent,true,true)]//must stay so
		[DataRow(EmailSentOrReceived.Read,false,false)]
		[DataRow(EmailSentOrReceived.WebMailSent,false,false)]
		[DataRow(EmailSentOrReceived.Neither,false,true)]//must stay so: never sent, asks nothing
		public void EditEmailDeleteAsksForThePermissionUnlessTheMessageWasNeverSent(EmailSentOrReceived emailSentOrReceived,bool hasPermission,bool isDeleted) {
			EmailMessage emailMessage=NewMessage(emailSentOrReceived,0);
			LogIn(hasPermission);
			List<string> listMessages=RunAndSayOk(() => {
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,new EmailAddress());
				WindowRig.Call(formEmailMessageEdit,"butDelete_Click");
			});
			Assert.AreEqual(isDeleted,!IsThere(emailMessage),string.Join("; ",listMessages));
			Assert.AreEqual(!isDeleted,listMessages.Any(x => x.Contains("Email Delete")),string.Join("; ",listMessages));
		}

		///<summary>Must stay so.</summary>
		[TestMethod]
		public void EditEmailClosedWithoutSendingANewMessageRemovesItWithoutAsking() {
			EmailMessage emailMessage=NewMessage(EmailSentOrReceived.Neither,0);
			LogIn(false);
			List<string> listMessages=RunAndSayOk(() => {
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,new EmailAddress()) { IsNew=true };
				WindowRig.CallWith(formEmailMessageEdit,"FormEmailMessageEdit_FormClosing",
					new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("; ",listMessages));
			Assert.IsFalse(IsThere(emailMessage));
		}

		private static List<string> DeleteInInbox(params EmailMessage[] arrayEmailMessages) {
			return RunAndSayOk(() => {
				using FormEmailInbox formEmailInbox=new FormEmailInbox();
				ComboBox comboBox=WindowRig.Get<ComboBox>(formEmailInbox,"comboEmailAddress");
				comboBox.Items.AddList(new List<EmailAddress> { new EmailAddress { EmailAddressNum=1,EmailUsername="ann@example.com" } },x => x.EmailUsername);
				comboBox.SelectedIndex=0;
				WindowRig.Call(formEmailInbox,"InitEmailHideInFlags");
				WindowRig.Set(formEmailInbox,"_isRefreshInbox",false);
				WindowRig.Set(formEmailInbox,"_listEmailMessagesInbox",arrayEmailMessages.ToList());
				WindowRig.Call(formEmailInbox,"FillGridInbox");
				GridOD gridInbox=WindowRig.Get<GridOD>(formEmailInbox,"gridInbox");
				Assert.AreEqual(arrayEmailMessages.Length,gridInbox.ListGridRows.Count);
				gridInbox.SetAll(true);
				WindowRig.Call(formEmailInbox,"butDelete_Click");
			});
		}

		///<summary>Every question is answered with OK; the program's messages have only that button.</summary>
		private static List<string> RunAndSayOk(Action action) {
			return WindowRig.Run(action,form => {
				System.Windows.Forms.Button? button=form.Controls.Find("butOK",true).OfType<System.Windows.Forms.Button>().FirstOrDefault();
				if(button==null) {
					return false;
				}
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			});
		}

		private static bool IsThere(EmailMessage emailMessage) {
			return DataCore.GetScalar("SELECT COUNT(*) FROM emailmessage WHERE EmailMessageNum="+POut.Long(emailMessage.EmailMessageNum))=="1";
		}

		private EmailMessage NewMessage(EmailSentOrReceived emailSentOrReceived,long patNum) {
			EmailMessage emailMessage=new EmailMessage { RecipientAddress="ann@example.com",FromAddress="sample@example.com",ToAddress="ann@example.com",
				Subject="Sample",BodyText="Sample text",MsgDateTime=DateTime.Now,SentOrReceived=emailSentOrReceived,PatNum=patNum,PatNumSubj=patNum };
			EmailMessages.Insert(emailMessage);
			_listEmailMessages.Add(emailMessage);
			return emailMessage;
		}

		///<summary>A user of a new group that may send e-mail, and delete it only if told so.</summary>
		private static void LogIn(bool canDelete) {
			long userGroupNum=UserGroupT.CreateUserGroup("Mail test group "+Guid.NewGuid().ToString("N").Substring(0,8));
			List<EnumPermType> listPermTypes=new List<EnumPermType> { EnumPermType.EmailSend };
			if(canDelete) {
				listPermTypes.Add(EnumPermType.EmailMessageDelete);
			}
			foreach(EnumPermType permType in listPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}
	}
}
