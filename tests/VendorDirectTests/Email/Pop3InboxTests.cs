// Tests that a POP3 address's mail is downloaded by the E-mail Inbox itself, and that the program no longer checks Open Dental's service
// heartbeat, which raised a false alert on every computer (owner, 2026-12-12; docs/port-notes/OD-MONITOR.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using VendorDirectTests.Foundation;

namespace VendorDirectTests.Email {
	[TestClass]
	public class Pop3InboxTests {
		private static string ReadRepoFile(string relativePath) {
			return File.ReadAllText(Path.Combine(FoundationLayoutTests.GetRepositoryRoot(),relativePath));
		}

		private static EmailAddress MakeAddress(OAuthType oAuthType,string emailUsername,string pop3ServerIncoming) {
			EmailAddress emailAddress=new EmailAddress();
			emailAddress.AuthenticationType=oAuthType;
			emailAddress.EmailUsername=emailUsername;
			emailAddress.Pop3ServerIncoming=pop3ServerIncoming;
			return emailAddress;
		}

		[TestMethod]
		public void IsPop3DownloadAddress_OnlyPasswordAddressesWithAnIncomingServer() {
			Assert.IsTrue(EmailAddresses.IsPop3DownloadAddress(MakeAddress(OAuthType.None,"frontdesk@example.com","pop.example.com")));
			Assert.IsFalse(EmailAddresses.IsPop3DownloadAddress(MakeAddress(OAuthType.None,"frontdesk@example.com","")),"No incoming server: sends only.");
			Assert.IsFalse(EmailAddresses.IsPop3DownloadAddress(MakeAddress(OAuthType.None,"","pop.example.com")),"No user name.");
			Assert.IsFalse(EmailAddresses.IsPop3DownloadAddress(MakeAddress(OAuthType.None,"frontdesk@example.com","  ")),"A blank server.");
			Assert.IsFalse(EmailAddresses.IsPop3DownloadAddress(MakeAddress(OAuthType.Google,"frontdesk@example.com","pop.example.com")),
				"Gmail downloads through its API.");
			Assert.IsFalse(EmailAddresses.IsPop3DownloadAddress(MakeAddress(OAuthType.Microsoft,"frontdesk@example.com","pop.example.com")),
				"Microsoft 365 downloads through its API.");
			Assert.IsFalse(EmailAddresses.IsPop3DownloadAddress(null));
		}

		[TestMethod]
		public void Inbox_DownloadsPop3MailItself_NeverAsksForAService() {
			string textInbox=ReadRepoFile(@"OpenPmsDental\Forms\FormEmailInbox.cs");
			StringAssert.Contains(textInbox,"!EmailAddresses.IsPop3DownloadAddress(emailAddress)","POP3 addresses download in the window.");
			Assert.IsFalse(textInbox.Contains("InvalidType.EmailInboxRetrieve"),"No signal asks a background service to download.");
			Assert.IsFalse(textInbox.Contains("Open Dental Service"),"No message about Open Dental's service.");
			Assert.IsFalse(textInbox.Contains("IsODServiceRunning"));
		}

		[TestMethod]
		public void Program_NoLongerChecksOpenDentalsServiceHeartbeat() {
			string textThreads=ReadRepoFile(@"OpenPmsDental\Main Modules\FormOpenDentalThreads.cs");
			Assert.IsFalse(textThreads.Contains("BeginODServiceMonitorThread"),"The monitor thread is not started.");
			string textAlerts=ReadRepoFile(@"OpenPmsDentalBusiness\Data Interface\AlertItems.cs");
			Assert.IsFalse(textAlerts.Contains("CheckODServiceHeartbeat"));
			Assert.IsFalse(textAlerts.Contains("'OpenDentalServiceHeartbeat'"),"Nothing reads the heartbeat nothing writes.");
		}
	}
}
