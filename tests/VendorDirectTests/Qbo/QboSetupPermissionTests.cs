// The QuickBooks Online setup window asks Accounting Edit Entry at every button that stores something, before anything is stored or asked of Intuit (owner, 2026-12-23: the
// accounting setup needs Accounting Edit; MA-ROUTE-1). Read from the source: the buttons open message boxes and the browser.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VendorDirectTests.Foundation;

namespace VendorDirectTests.Qbo {
	[TestClass]
	public class QboSetupPermissionTests {
		[TestMethod]
		public void ConnectDisconnectAndSave_AskAccountingEditFirst() {
			string source=File.ReadAllText(Path.Combine(FoundationLayoutTests.GetRepositoryRoot(),"OpenPmsDental","Forms","FormQuickBooksOnlineSetup.cs")).Replace("\r\n","\n");
			foreach(string button in new[] { "butConnect","butDisconnect","butSave" }) {
				string head="private void "+button+"_Click(object sender,EventArgs e) {\n";
				int index=source.IndexOf(head,StringComparison.Ordinal);
				Assert.IsTrue(index>0,button);
				StringAssert.StartsWith(source.Substring(index+head.Length).TrimStart(),"if(!AccountingAccess.IsEditAllowed()) {",button);
			}
		}
	}
}
