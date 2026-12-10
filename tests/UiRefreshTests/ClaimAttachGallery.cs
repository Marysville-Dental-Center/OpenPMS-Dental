// The gallery of CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9): Edit Claim's Attachments tab on its NEA/Manual page, as FitGallery
// draws it in its state "attach" (OpenPmsDental.FormClaimEdit#attach: that tab and page shown), with two images attached and two radiographs counted.
// FitGallery runs no Load and has no database, so the rest is made here, only when
// OPMS_UI_CHATTACH_GALLERY_STATE is set: "other" a claim whose clearinghouse is another connection (the page as Open Dental has it); "api" a claim
// whose clearinghouse is the OpenPMS API (Edit Claim's own Attach_ShowOpenPmsApi, by name, when the build has it: the before pictures, drawn from
// main, have no such method and show the page unchanged). Fictional claim number and file names only. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Reflection;
using System.Windows.Forms;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Edit Claim's attachments (FitGallery, after its sample content).</summary>
	public static class ClaimAttachGallery {
		public const string VARIABLE_STATE="OPMS_UI_CHATTACH_GALLERY_STATE";
		public const string WINDOW="OpenPmsDental.FormClaimEdit";
		public const long CLAIM_NUM_EXAMPLE=1234;
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if(window!=WINDOW || (state!="api" && state!="other")) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			//The Attachments tab and its NEA/Manual page are shown by FitGallery's state "attach" (before its 150% font pass).
			OpenPmsDental.UI.ListBox listAttachments=(OpenPmsDental.UI.ListBox)Get(form,"listAttachments");
			listAttachments.Items.Clear();
			listAttachments.Items.Add("bitewing-right.jpg");
			listAttachments.Items.Add("periapical-30.png");
			((Control)Get(form,"textRadiographs")).Text="2";
			if(state=="api") {
				MethodInfo? methodInfo=form.GetType().GetMethod("Attach_ShowOpenPmsApi",FLAGS);
				methodInfo?.Invoke(form,new object[] { CLAIM_NUM_EXAMPLE,false });
			}
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}
	}
}
