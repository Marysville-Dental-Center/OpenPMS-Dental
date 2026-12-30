// CRM-3c slice 6 (docs/specs/click-to-call.md, section 13): the CRM windows with this workstation's click to call: the contact window's Call
// button (CRM-1's seam) as CRM-1 left it while the softphone is off, disabled with the reason while it is not registered or the contact has no
// number, enabled when ready; Add a number's call button; and the CRM windows' layout audit in the ready state (nothing moves or is cut).
// Fictional contacts, 555-01xx numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsApi.Tests {
	public partial class CrmWindowGallery {
		private const BindingFlags FLAGS_C2C=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>TYPED-TEXT: what the window asks about before it closes.</summary>
		[TestMethod]
		public void Contact_KnowsANoteThatIsNotSaved_InBothBoxes() {
			RunSta(() => {
				WpfControls.UI.TextBox Box(FrmCrmContact frm,string name) => (WpfControls.UI.TextBox)typeof(FrmCrmContact).GetField(name,FLAGS_C2C)!.GetValue(frm)!;
				FrmCrmContact frmCrmContact=(FrmCrmContact)Create("contact-lead");
				Assert.IsFalse(frmCrmContact.HasUnsavedNote());
				Box(frmCrmContact,"textNote").Text="Called back";
				Assert.IsTrue(frmCrmContact.HasUnsavedNote());
				frmCrmContact=(FrmCrmContact)Create("contact-note-edit");
				Assert.IsFalse(frmCrmContact.HasUnsavedNote(),"open and not changed");
				Box(frmCrmContact,"textBox").Text+=" Friday at noon.";
				Assert.IsTrue(frmCrmContact.HasUnsavedNote());
			});
		}

		[TestMethod]
		public void ClickToCall_ContactCallButton_FollowsTheSoftphone() {
			RunSta(() => {
				foreach((string clickToCall,string state,bool isEnabled,string toolTip) in new[] {
					("","contact-lead",false,"Calling comes with the softphone."),
					("off","contact-lead",false,"Calling comes with the softphone."),
					("notregistered","contact-lead",false,ClickToCallTexts.NotRegistered),
					("ready","contact-lead",true,"Call "),
					("ready","contact-nocallerid",false,CallNumber.TextNoNumber) })
				{
					Environment.SetEnvironmentVariable("OPMS_CRM1_CLICKTOCALL",clickToCall=="" ? null : clickToCall);
					try {
						FrmCrmContact frmCrmContact=(FrmCrmContact)Create(state);
						WpfControls.UI.Button butCall=(WpfControls.UI.Button)typeof(FrmCrmContact).GetField("butCall",FLAGS_C2C)!.GetValue(frmCrmContact)!;
						Assert.AreEqual(isEnabled,butCall.IsEnabled,clickToCall+" "+state);
						StringAssert.StartsWith(butCall.ToolTipText,toolTip,clickToCall+" "+state);
						//WPF's ToolTip: a Window here (WpfControls.UI.ToolTip) crashed on hover, "Window must be the root of the tree".
						Assert.IsInstanceOfType(butCall.ToolTip,typeof(System.Windows.Controls.ToolTip),clickToCall+" "+state);
					}
					finally {
						Environment.SetEnvironmentVariable("OPMS_CRM1_CLICKTOCALL",null);
					}
				}
			});
		}

		[TestMethod]
		public void ClickToCall_ReadyState_LayoutAudit_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			RunSta(() => {
				Environment.SetEnvironmentVariable("OPMS_CRM1_CLICKTOCALL","ready");
				try {
					foreach(string state in new[] { "contact-lead","contact-patient-matched","add-number","patient-comm","inbox","calls","voicemail","contact-pick" }) {
						listProblems.AddRange(Audit(Create(state)).Select(x => state+" (click to call ready): "+x));
					}
				}
				finally {
					Environment.SetEnvironmentVariable("OPMS_CRM1_CLICKTOCALL",null);
				}
			});
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" problem(s): "+string.Join(" | ",listProblems));
			}
		}
	}
}
