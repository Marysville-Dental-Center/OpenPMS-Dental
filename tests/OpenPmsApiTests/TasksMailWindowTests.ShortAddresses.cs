// What somebody types in an e-mail is not looked through for the short addresses of Open Dental's own servers (the preference RedirectShortURLsFromHQ, which nothing reads any more). While the preference was
// empty, as in a new database, every typed message was refused. With the practice of the Email Inbox's tests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class TasksMailWindowTests {
		///<summary>The window opens without a text: what it opened with was let through.</summary>
		[TestMethod]
		[Timeout(300000)]
		[DataRow("")]
		[DataRow("go.example.com,example.com/s")]
		public void ATypedMessage_IsSent_WhateverTheShortAddressesAre(string shortAddresses) {
			string before=B.PrefC.GetString(B.PrefName.RedirectShortURLsFromHQ);
			B.Prefs.UpdateString(B.PrefName.RedirectShortURLsFromHQ,shortAddresses);
			try {
				string told=string.Join("|",InEditEmail(100,(form,emailPreview) => {
					emailPreview.BodyText="Directions: https://go.example.com/map";
					WindowRig.Call(form,"butSend_Click");
				},bodyText:""));
				Assert.AreEqual(1,_emailApi.CountSends,told);
				StringAssert.Contains(_emailApi.DictMessages.Values.Single().BodyText,"https://go.example.com/map");
			}
			finally {
				B.Prefs.UpdateString(B.PrefName.RedirectShortURLsFromHQ,before);
			}
		}
	}
}
