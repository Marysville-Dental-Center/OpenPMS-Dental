// What a claim's windows say when something of the claim could not be done (SILENT-READS; docs/port-notes/SILENT-READS.md). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string AWAY="_notstored";

		///<summary>The table can't be read meanwhile.</summary>
		private static void WithoutTable(string table,Action action) {
			DataCore.NonQ("RENAME TABLE "+table+" TO "+table+AWAY);
			try {
				action();
			}
			finally {
				DataCore.NonQ("RENAME TABLE "+table+AWAY+" TO "+table);
			}
		}

		///<summary>It fails at the first question, long before a printer is asked.</summary>
		[TestMethod]
		public void TheCdaClaimForm_ThatCannotBePrinted_IsSaid() {
			List<string> listMessages=new List<string>();
			WithoutTable("patient",() => listMessages=LedgerWindowRig.Run(() => FormClaimPrint.PrintCdaClaimForm(new Claim { ClaimNum=9001,PatNum=9002 })));
			Assert.IsTrue(listMessages.Any(x => x.Contains("The claim form could not be printed")),string.Join("\n",listMessages));
		}

		///<summary>Closing sends the narrative to DentalXChange. Before, a failure closed the window without a word, and the insurance kept the old one.</summary>
		[TestMethod]
		public void TheNarrativeOfClaimAttachments_ThatCannotBeChanged_IsSaid_AndTheWindowStays() {
			foreach(DialogResult dialogResult in new[] { DialogResult.No,DialogResult.Yes }) {
				FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
				Claim claim=new Claim { ClaimNum=9001,PatNum=9002,AttachmentID="A1",Narrative="Old" };
				List<string> listMessages=new List<string>();
				WithoutTable("claim",() => listMessages=LedgerWindowRig.Run(() => {
					using FormClaimAttachHistory formClaimAttachHistory=new FormClaimAttachHistory { ClaimCur=claim };
					LedgerWindowRig.Get<Control>(formClaimAttachHistory,"textNarrative").Text="New";
					LedgerWindowRig.Call(formClaimAttachHistory,"FormClaimAttachHistory_FormClosing",null,formClosingEventArgs);
				},text => dialogResult));
				Assert.IsTrue(listMessages.Any(x => x.Contains("The narrative could not be changed at DentalXChange")),string.Join("\n",listMessages));
				Assert.AreEqual(dialogResult==DialogResult.No,formClosingEventArgs.Cancel);
				Assert.AreEqual("Old",claim.Narrative);
			}
		}
	}
}
