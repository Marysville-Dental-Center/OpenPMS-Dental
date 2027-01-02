// The gallery of the payment plans' lists (docs/specs/payment-plans-reckoning.md): Select Payment Plan, and Edit Sheet Grid with the grid of a payment plan, as FitGallery draws them. FitGallery runs no Load and has no
// database, so the states payplan-before and payplan-after fill them with made-up figures.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace UiRefreshTests {
	public static class PayPlanListsGallery {
		public const string STATE="payplan-";

		public static void Prepare(Control root,string window,string state) {
			if(!state.StartsWith(STATE,StringComparison.Ordinal)) {
				return;
			}
			bool isAfter=state=="payplan-after";
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			Control Get(string name) => form.Controls.Find(name,true).FirstOrDefault()??throw new InvalidOperationException(form.Name+" has no "+name+".");
			if(window=="OpenPmsDental.FormSheetFieldGrid") {
				foreach((string name,string text) in new[] { ("textGridType","PayPlanMain"),("textXPos","80"),("textYPos","455"),("textWidth",isAfter ? "729" : "720"),("textHeight","30") }) {
					Get(name).Text=text;
				}
				Get("labelEnableGrowthBehavior").Visible=false;
				Get("checkBoxGrowthBehavior").Visible=false;
				Get("checkPaidLeft").Visible=isAfter;
				((OpenPmsDental.UI.CheckBox)Get("checkPaidLeft")).Checked=isAfter;
				return;
			}
			if(window!="OpenPmsDental.FormPayPlanSelect") {
				return;
			}
			GridOD gridOD=(GridOD)Get("gridMain");
			gridOD.BeginUpdate();
			gridOD.Columns.Clear();
			gridOD.ListGridRows.Clear();
			foreach((string heading,int width) in new[] { ("Date",70),("Patient",100),("Category",80),("Total Cost",80),("Balance",80),("Due Now",80),("Active",80) }) {
				gridOD.Columns.Add(new GridColumn(heading,width));
			}
			gridOD.NoteSpanStart=1;
			gridOD.NoteSpanStop=gridOD.Columns.Count-1;
			foreach((string date,string balance,string due,decimal paidAhead) in new[] { ("10/1/2026","900.00","100.00",0m),("11/15/2026","450.00","0.00",150m) }) {
				GridRow gridRow=new GridRow();
				foreach(string text in new[] { date,"Example, Jane","None","1200.00",balance,due,"X" }) {
					gridRow.Cells.Add(text);
				}
				gridRow.Note=isAfter ? PayPlanStandingWords.GetNoteOfList(null,paidAhead,null) : "";
				gridOD.ListGridRows.Add(gridRow);
			}
			gridOD.EndUpdate();
		}
	}
}
