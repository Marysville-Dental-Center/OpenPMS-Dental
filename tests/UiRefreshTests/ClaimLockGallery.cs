// The gallery of FB-2d-1 part C (docs/specs/fb2d-windows-beside-the-program.md, 3.2; docs/port-notes/FB-2d-1.md): Edit Claim read-only
// while someone else has the claim, with the band naming them, and the band offering Edit now once they closed it. FitGallery runs no Load
// and has no database, so the window is made read-only and the band shown here (Edit Claim's own methods, by name), with a fictional holder,
// only when OPMS_UI_CLAIMLOCK_GALLERY is "held" or "edit-now": Edit Claim's other pictures stay as they are. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	public static class ClaimLockGallery {
		public const string VARIABLE="OPMS_UI_CLAIMLOCK_GALLERY";
		public const string WINDOW="OpenPmsDental.FormClaimEdit";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;

		public static void Prepare(Control root,string window) {
			string mode=Environment.GetEnvironmentVariable(VARIABLE);
			if(window!=WINDOW || (mode!="held" && mode!="edit-now")) {
				return;
			}
			Form form=root as Form ?? root.FindForm();//FitGallery gives the window's client panel
			Type type=form.GetType();
			type.GetMethod("Lock_MakeReadOnly",FLAGS).Invoke(form,null);
			string text=mode=="held"
				? ClaimEditLocks.GetTextHeld("Dana Devlin","FRONT-2",new DateTime(2026,12,3,10,42,0))
				: ClaimEditLocks.GetTextFreed("Dana Devlin");
			type.GetMethod("Lock_ShowBand",FLAGS).Invoke(form,new object[] { text,mode=="edit-now",false });
			//The band is added after FitGallery's font pass (which scales each control's font as Windows does at the gallery's scale): its label and
			//buttons take the scaled font of the Save button beside them, as the window's font is at that scale in the program.
			Control butSave=(Control)type.GetField("butSave",FLAGS|BindingFlags.Public).GetValue(form);
			foreach(string name in new[] { "_labelLockBand","_butLockEditNow","_butLockRelease" }) {
				((Control)type.GetField(name,FLAGS).GetValue(form)).Font=butSave.Font;
			}
		}
	}
}
