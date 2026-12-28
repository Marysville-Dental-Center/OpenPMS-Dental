// The inbox and its search show the messages of the chosen mailbox and no others. The window is built in memory and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class EmailInboxMailboxDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		[DataTestMethod]
		[DataRow("ann@example.com","ann@example.com",true)]
		[DataRow("Ann@Example.com"," ann@example.COM ",true)]
		[DataRow("Front Desk <ann@example.com>","ann@example.com",true)]
		[DataRow("ann@example.com","Front Desk <ann@example.com>",true)]
		[DataRow("joann@example.com","ann@example.com",false)]
		[DataRow("ann@example.com.au","ann@example.com",false)]
		[DataRow("ann@example.com","",false)]
		[DataRow("","",false)]
		[DataRow(null,null,false)]
		[DataRow("","ann@example.com",false)]
		public void TheWholeAddressDecides(string? recipientAddress,string? emailUsername,bool isExpected) {
			Assert.AreEqual(isExpected,EmailMessages.IsRecipientMailbox(recipientAddress,emailUsername));
		}

		[DataTestMethod]
		[DataRow(false,"ann@example.com","For Ann")]
		[DataRow(true,"ann@example.com","For Ann")]
		[DataRow(false,"","")]
		[DataRow(true,"","")]
		public void TheGridShowsOnlyTheChosenMailbox(bool isSearching,string emailUsername,string subjectsExpected) {
			List<EmailMessage> listEmailMessages=new List<EmailMessage> { NewMessage("ann@example.com","For Ann"),NewMessage("joann@example.com","For Joann") };
			List<string> listSubjects=new List<string>();
			List<string> listMessages=WindowRig.Run(() => {
				using FormEmailInbox formEmailInbox=new FormEmailInbox();
				ComboBox comboBox=WindowRig.Get<ComboBox>(formEmailInbox,"comboEmailAddress");
				comboBox.Items.AddList(new List<EmailAddress> { new EmailAddress { EmailAddressNum=1,EmailUsername=emailUsername } },x => x.EmailUsername);
				comboBox.SelectedIndex=0;
				WindowRig.Call(formEmailInbox,"InitEmailHideInFlags");
				WindowRig.Set(formEmailInbox,"_isSearching",isSearching);
				WindowRig.Set(formEmailInbox,"_isRefreshInbox",false);
				WindowRig.Set(formEmailInbox,isSearching ? "_listEmailMessagesInboxSearched" : "_listEmailMessagesInbox",listEmailMessages);
				WindowRig.Set(formEmailInbox,isSearching ? "_listEmailMessagesInbox" : "_listEmailMessagesInboxSearched",new List<EmailMessage>());
				WindowRig.Call(formEmailInbox,"FillGridInbox");
				listSubjects.AddRange(WindowRig.Get<GridOD>(formEmailInbox,"gridInbox").ListGridRows.Select(x => x.Cells[1].Text));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("; ",listMessages));
			Assert.AreEqual(subjectsExpected,string.Join("|",listSubjects));
		}

		private static EmailMessage NewMessage(string recipientAddress,string subject) {
			return new EmailMessage { RecipientAddress=recipientAddress,FromAddress="sample@example.com",ToAddress=recipientAddress,Subject=subject,
				MsgDateTime=new DateTime(2026,3,2,9,0,0),SentOrReceived=EmailSentOrReceived.Read };
		}
	}
}
