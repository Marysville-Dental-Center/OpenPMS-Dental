// The gallery of CH-AUTO (docs/specs/clearinghouse-automation-program.md, part A): Clearinghouses with the line under the report computer's
// settings that the API's report import shows, as FitGallery draws it, only when OPMS_UI_CHAUTO_GALLERY_STATE=1. Edit Clearinghouse's part B is
// ChApiGallery's state, drawn by the window's own ShowOpenPmsApi. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Reflection;
using System.Windows.Forms;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Clearinghouses (FitGallery, after its sample content).</summary>
	public static class ChAutoGallery {
		public const string VARIABLE_STATE="OPMS_UI_CHAUTO_GALLERY_STATE";
		public const string WINDOW="OpenPmsDental.FormClearinghouses";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			if(Environment.GetEnvironmentVariable(VARIABLE_STATE)!="1" || window!=WINDOW) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			MethodInfo methodInfo=form.GetType().GetMethod("ShowReportsByApi",FLAGS) ?? throw new MissingMethodException(form.GetType().Name,"ShowReportsByApi");
			methodInfo.Invoke(form,new object[] { true });
			//Made after FitGallery's 150% font pass: it takes the font of the label beside it, as LayoutManager gives it on screen.
			Control labelReportComputerName=(Control)form.GetType().GetField("labelReportComputerName",FLAGS)!.GetValue(form)!;
			Control labelReportsByApi=(Control)form.GetType().GetField("_labelReportsByApi",FLAGS)!.GetValue(form)!;
			labelReportsByApi.Font=labelReportComputerName.Font;
		}
	}
}
