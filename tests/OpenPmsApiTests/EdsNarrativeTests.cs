// The window of the attachments for EDS: a narrative belongs to an attachment of the kind Narrative. Typed before one was chosen, it said so and then ended in an error. No window is shown, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Eclaims;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EdsNarrativeTests {
		[TestMethod]
		[Timeout(120000)]
		public void ANarrativeTypedWithNothingChosen_SaysSo_AndTheWindowGoesOn() {
			using TasksKit tasksKit=new TasksKit();
			List<string> listMessages=WindowRig.Run(() => {
				using FormClaimAttachment formClaimAttachment=new FormClaimAttachment(new B.Claim { ClaimNum=3,PatNum=5 },B.EclaimsCommBridge.EDS);
				Control textNarrative=WindowRig.Get<Control>(formClaimAttachment,"textNarrative");
				Control labelCharCount=WindowRig.Get<Control>(formClaimAttachment,"labelCharCount");
				Assert.AreNotEqual(IntPtr.Zero,formClaimAttachment.Handle);
				Assert.AreNotEqual(IntPtr.Zero,textNarrative.Handle);//a rich text box without a handle tells no change
				textNarrative.Text="Fractured";
				Assert.AreEqual("",textNarrative.Text);
				Assert.AreEqual("0/2000",labelCharCount.Text);
				EDS.ImageAttachment imageAttachment=new EDS.ImageAttachment { FileDisplayName="narrative.jpg",DocumentTypeCode=EDS.EnumDocumentTypeCode.Narrative,Narrative="" };
				WindowRig.Get<List<EDS.ImageAttachment>>(formClaimAttachment,"_listImageAttachmentsEDS").Add(imageAttachment);
				WindowRig.Call(formClaimAttachment,"FillGrid");
				WindowRig.Get<GridOD>(formClaimAttachment,"gridAttachedImages").SetSelected(0,true);
				textNarrative.Text="Fractured cusp";
				Assert.AreEqual("Fractured cusp",imageAttachment.Narrative);
				WindowRig.Get<GridOD>(formClaimAttachment,"gridAttachedImages").SetSelected(0,false);
				WindowRig.Call(formClaimAttachment,"gridAttachedImages_SelectionCommitted");//nothing is chosen any more
				Assert.AreEqual("",textNarrative.Text);
				Assert.AreEqual("Fractured cusp",imageAttachment.Narrative,"The one that was chosen before keeps its own.");
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Please select an attachment of type Narrative");
		}
	}
}
