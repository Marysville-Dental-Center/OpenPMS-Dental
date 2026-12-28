// The e-mail windows when the OpenPMS API refuses a save or does not answer: its message is shown, nothing unsaved is shown as saved, and the window stays open. The windows are built in memory and never
// shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;
using EmailAttach=OpenPmsDentalBusiness.EmailAttach;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace BPROCTests {
	[TestClass]
	public class EmailSaveRefusedDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const string REFUSAL="Synthetic refusal";
		private readonly List<string> _listShown=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			EmailSaveL.ActionShowOverride=_listShown.Add;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Email;
			ApiEmail.FuncGetSessionOverride=() => throw new ApiException("updateEmailMessage",422,"message_not_editable","r1",REFUSAL);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiEmail.FuncGetSessionOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			EmailSaveL.ActionShowOverride=null;
		}

		[TestMethod]
		public void Inbox_HidingIsRefused_TheMessageStaysAsItWas() {
			EmailMessage emailMessage=NewMessage();
			InInbox(emailMessage,form => {
				ShowNowhere(form);
				Call(form,"listHideInFlags_MouseClick",new MouseEventArgs(MouseButtons.Left,1,1,1,0));
				Assert.AreEqual(1,Get<GridOD>(form,"gridInbox").ListGridRows.Count);
			});
			Assert.AreEqual(REFUSAL,string.Join("|",_listShown));
			Assert.AreEqual(HideInFlags.None,emailMessage.HideIn);
		}

		[TestMethod]
		[DataRow("butMarkRead_Click",EmailSentOrReceived.Received)]
		[DataRow("butMarkUnread_Click",EmailSentOrReceived.Read)]
		public void Inbox_MarkingIsRefused_ItIsSaidOnce(string method,EmailSentOrReceived emailSentOrReceived) {
			EmailMessage emailMessage=NewMessage();
			EmailMessage emailMessage2=NewMessage();
			emailMessage.SentOrReceived=emailSentOrReceived;
			emailMessage2.SentOrReceived=emailSentOrReceived;
			InInbox(new[] { emailMessage,emailMessage2 },form => Call(form,method,EventArgs.Empty));
			Assert.AreEqual(REFUSAL,string.Join("|",_listShown));
			Assert.AreEqual(emailSentOrReceived,emailMessage.SentOrReceived);
		}

		[TestMethod]
		public void Inbox_WhetherASenderIsTrustedIsNotTold_TheListIsFilledAllTheSame() {
			EmailMessage emailMessage=NewMessage();
			emailMessage.Attachments.Add(new EmailAttach { DisplayedFileName="smime.p7s" });
			InInbox(new[] { emailMessage,NewMessage() },form =>
				Assert.AreEqual("?|",string.Join("|",Get<GridOD>(form,"gridInbox").ListGridRows.Select(x => x.Cells[4].Text))));
			Assert.AreEqual(0,_listShown.Count);
		}

		[TestMethod]
		public void EditEmail_SaveIsRefused_TheWindowStaysOpen() {
			Run(() => {
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(NewMessage(),new EmailAddress());
				Call(formEmailMessageEdit,"butSave_Click",EventArgs.Empty);
				Assert.AreEqual(DialogResult.None,formEmailMessageEdit.DialogResult);
				Assert.IsFalse(formEmailMessageEdit.DidEmailChange);
			});
			Assert.AreEqual(REFUSAL,string.Join("|",_listShown));
		}

		#region The windows
		private static EmailMessage NewMessage() {
			return new EmailMessage { EmailMessageNum=1,RecipientAddress="ann@example.com",FromAddress="sample@example.com",ToAddress="ann@example.com",Subject="Sample",BodyText="Sample text",
				MsgDateTime=new DateTime(2026,3,2,9,0,0),SentOrReceived=EmailSentOrReceived.Read };
		}

		private static void ShowNowhere(Form form) => Get<OpenPmsDental.UI.ListBox>(form,"listShowIn").SetAll(false);

		private static void InInbox(EmailMessage emailMessage,Action<Form> action) => InInbox(new[] { emailMessage },action);

		private static void InInbox(EmailMessage[] arrayEmailMessages,Action<Form> action) {
			Run(() => {
				using FormEmailInbox formEmailInbox=new FormEmailInbox();
				OpenPmsDental.UI.ComboBox comboBox=Get<OpenPmsDental.UI.ComboBox>(formEmailInbox,"comboEmailAddress");
				comboBox.Items.AddList(new List<EmailAddress> { new EmailAddress { EmailAddressNum=1,EmailUsername="ann@example.com" } },x => x.EmailUsername);
				comboBox.SelectedIndex=0;
				Call(formEmailInbox,"InitEmailHideInFlags");
				Set(formEmailInbox,"_isRefreshInbox",false);
				Set(formEmailInbox,"_listEmailMessagesInbox",arrayEmailMessages.ToList());
				Call(formEmailInbox,"FillGridInbox");
				Get<GridOD>(formEmailInbox,"gridInbox").SetAll(true);
				action(formEmailInbox);
			});
		}

		private static void Run(Action action) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex is TargetInvocationException && ex.InnerException!=null ? ex.InnerException : ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Start();
			Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(2)),"The window did not come back.");
			exceptionDispatchInfo?.Throw();
		}

		private static void Call(Form form,string method,EventArgs? eventArgs=null) {
			form.GetType().GetMethod(method,FLAGS)!.Invoke(form,eventArgs==null ? null : new object?[] { null,eventArgs });
		}

		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		private static void Set(Form form,string name,object value) => form.GetType().GetField(name,FLAGS)!.SetValue(form,value);
		#endregion The windows
	}
}
