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

		///<summary>The windows of the DentalXChange attachments on a claim whose plan or carrier is not found, or whose carrier has no electronic ID. It ended the program. Now it is said, and the window closes: nothing is
		///asked at DentalXChange, and the claim keeps its narrative, which is shown first (an empty box would take it away as the history closes).</summary>
		[TestMethod]
		[DataRow(false,"","Invalid insurance plan associated to claim.")]
		[DataRow(true,"","Invalid ElectID.")]
		[DataRow(true,"7","Invalid ElectID.")]
		[DataRow(true,null,"Invalid carrier associated to claim.")]
		public void ClaimAttachments_OfAClaimWithoutAUsablePayer_SaySo_AndClose(bool hasPlan,string? electId,string reason) {
			(long planNum,long carrierNum)=hasPlan ? MakePlan(electId) : (0,0);
			try {
				foreach((Func<Claim,Form> funcWindow,string load) in new (Func<Claim,Form>,string)[] { (x => new FormClaimAttachHistory { ClaimCur=x },"FormClaimAttachHistory_Load"),
					(x => new FormClaimAttachPasteDXC { ClaimCur=x },"FormClaimAttachPasteDXC_Load"),(x => new FormImagePickerDXC { ClaimCur=x },"FormImagePickerPatient_Load"),
					(x => new FormClaimAttachSnipDXC { ClaimCur=x },"FormClaimAttachmentItemEdit_Load") })
				{
					Claim claim=new Claim { ClaimNum=9001,PatNum=9002,PlanNum=planNum,AttachmentID="A1",Narrative="Old" };
					List<string> listMessages=LedgerWindowRig.Run(() => {
						using Form form=funcWindow(claim);
						Assert.AreNotEqual(IntPtr.Zero,form.Handle);
						string narrative="";
						Control controlNarrative=LedgerWindowRig.Get<Control>(form,"textNarrative");
						Assert.AreNotEqual(IntPtr.Zero,controlNarrative.Handle);//a rich text box without a handle tells no change
						controlNarrative.TextChanged+=(sender,e) => narrative=controlNarrative.Text;
						LedgerWindowRig.Call(form,load);
						Assert.AreEqual("Old",narrative,load);
						Assert.IsTrue(FormODBase.IsDisposedOrClosed(form),load+": closed.");
					});
					Assert.HasCount(1,listMessages,load+": "+string.Join(" | ",listMessages));
					StringAssert.Contains(listMessages[0],"This claim cannot be used with DentalXChange:",load);
					StringAssert.Contains(listMessages[0],reason,load);
					Assert.AreEqual("Old",claim.Narrative);
				}
				Assert.IsNull(ClaimL.GetClearinghouseOrNull(new Claim { ClaimNum=9001,PlanNum=planNum }),"Its menu is grey.");
			}
			finally {
				DataCore.NonQ("DELETE FROM insplan WHERE PlanNum="+POut.Long(planNum));
				DataCore.NonQ("DELETE FROM carrier WHERE CarrierNum="+POut.Long(carrierNum));
				Carriers.RefreshCache();
			}
		}

		///<summary>electId null: the plan's carrier is not in the database.</summary>
		private static (long planNum,long carrierNum) MakePlan(string? electId) {
			long carrierNum=999999;
			if(electId!=null) {
				carrierNum=OpenPmsDentalBusiness.Crud.CarrierCrud.Insert(new Carrier { CarrierName="Example Dental",ElectID=electId });
			}
			Carriers.RefreshCache();
			return (OpenPmsDentalBusiness.Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=carrierNum }),carrierNum);
		}

		///<summary>The menu of the account's claims, for one that somebody else has just deleted. It ended the program.</summary>
		[TestMethod]
		public void AClaimThatIsGone_HasNoClearinghouse() {
			Assert.IsNull(ClaimL.GetClearinghouseOrNull(null));
		}
	}
}
