// The gallery of CLAIMS-MOVE (docs/specs/claims-move-program.md, sections 2 and 5): Clearinghouses with its Claims group (Legacy Open Dental
// claims and the time the OpenPMS API makes each day's claims), as FitGallery draws it, only when OPMS_UI_CLAIMSMOVE_GALLERY_STATE is set: 1, the
// group with the program owning the claims area (every connection listed); 2, the group with the API owning it (only the OpenPMS API
// connection, Add and the report computer's settings hidden). Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Reflection;
using System.Windows.Forms;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Clearinghouses (FitGallery, after its sample content).</summary>
	public static class ClaimsMoveGallery {
		public const string VARIABLE_STATE="OPMS_UI_CLAIMSMOVE_GALLERY_STATE";
		public const string WINDOW="OpenPmsDental.FormClearinghouses";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			string? state=Environment.GetEnvironmentVariable(VARIABLE_STATE);
			if((state!="1" && state!="2") || window!=WINDOW) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			Show(form,state=="2");
			if(state=="2") {//the API owns the area only with the setting off
				Control checkLegacyClaims=(Control)form.GetType().GetField("_checkLegacyClaims",FLAGS)!.GetValue(form)!;
				checkLegacyClaims.GetType().GetProperty("Checked")!.SetValue(checkLegacyClaims,false);
			}
			//Made after FitGallery's 150% font pass: the group's controls take the font of the window's own labels, as LayoutManager gives it on screen.
			Control labelReportComputerName=(Control)form.GetType().GetField("labelReportComputerName",FLAGS)!.GetValue(form)!;
			Control groupClaims=(Control)form.GetType().GetField("_groupClaims",FLAGS)!.GetValue(form)!;
			groupClaims.Font=labelReportComputerName.Font;
			foreach(Control control in groupClaims.Controls) {
				control.Font=labelReportComputerName.Font;
			}
		}

		///<summary>Makes the Claims group (as Load does with an API address) and, when isServed, lays the window out as with the API owning the claims
		///area. Also used by the window's tests.</summary>
		public static void Show(Form form,bool isServed) {
			MethodInfo methodInfo=form.GetType().GetMethod("MakeGroupClaims",FLAGS) ?? throw new MissingMethodException(form.GetType().Name,"MakeGroupClaims");
			methodInfo.Invoke(form,null);
			if(isServed) {
				MethodInfo methodInfoServed=form.GetType().GetMethod("ShowClaimsAreaServed",FLAGS)
					?? throw new MissingMethodException(form.GetType().Name,"ShowClaimsAreaServed");
				methodInfoServed.Invoke(form,null);
			}
		}
	}
}
