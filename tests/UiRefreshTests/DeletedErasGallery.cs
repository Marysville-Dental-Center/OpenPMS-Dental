// ERA-AGAIN (docs/specs/deleted-era-again.md): the window Deleted ERAs as FitGallery draws it, with fictional carriers: the list (state deletederas-list), the same where the program fetches the reports itself
// (deletederas-legacy), and an empty list (deletederas-none). And the window ERAs with its button and as it was before (states deletederas-eras, deletederas-erasbefore).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Eclaims;

namespace UiRefreshTests {
	public static class DeletedErasGallery {
		public const string WINDOW="OpenPmsDental.FormDeletedEras";
		public const string WINDOW_ERAS="OpenPmsDental.FormEtrans835s";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static bool IsState(string window,string state) {
			return (window==WINDOW || window==WINDOW_ERAS) && state.StartsWith("deletederas-",StringComparison.Ordinal);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form form=root as Form??root.FindForm()??throw new InvalidOperationException(window+" has no form.");
			if(window==WINDOW_ERAS) {
				((Control)form.GetType().GetField("butDeletedEras",FLAGS)!.GetValue(form)!).Visible=state!="deletederas-erasbefore";
				return;
			}
			List<DeletedEraRow> listRows=new List<DeletedEraRow>();
			if(state!="deletederas-none") {
				listRows.Add(new DeletedEraRow { ReportNum=3,DateTimeReport=new DateTime(2026,12,29),CarrierName="Sample Dental Plan",TraceNumber="EX20261229001",Amount=1284.5m });
				listRows.Add(new DeletedEraRow { ReportNum=2,IsOfConnector=true,DateTimeReport=new DateTime(2026,12,11),CarrierName="Example Mutual Insurance Company of the West",TraceNumber="EX-000123, EX-000124",Amount=96 });
				listRows.Add(new DeletedEraRow { ReportNum=1,DateTimeReport=new DateTime(2026,11,20),CarrierName="Fictional Benefits",TraceNumber="EX777888",Amount=0 });
			}
			form.GetType().GetMethod("SetTexts",FLAGS)!.Invoke(form,new object[] { state=="deletederas-legacy" });
			form.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(form,new object[] { listRows });
			((Control)form.GetType().GetField("labelNote",FLAGS)!.GetValue(form)!).Text=listRows.Count==0 ? "No ERA was deleted. Not listed: ERAs of the clearinghouse connectors (needs Setup)." : "";
			if(listRows.Count>0) {
				((OpenPmsDental.UI.GridOD)form.GetType().GetField("gridMain",FLAGS)!.GetValue(form)!).SetSelected(0,true);
			}
		}
	}
}
