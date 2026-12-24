// The gallery of a supplier's hidden website password (docs/port-notes/MA-ROUTE-ACCT.md; owner, 2026-12-24): Edit Supplier with the password hidden and shown
// (FormSupplierEdit#supplier-hidden, #supplier-shown), and the Suppliers list without it (FormSuppliers#supplier-list), as FitGallery draws them at 100% and 150%.
// The state supplier-before of each puts back what it showed before. Fictional values; nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the two windows (FitGallery, after its sample content).</summary>
	public static class SupplierPasswordGallery {
		public const string STATE_PREFIX="supplier-";

		public static void Prepare(Control root,string window,string state) {
			if(!state.StartsWith(STATE_PREFIX,StringComparison.Ordinal)) {
				return;
			}
			bool isBefore=state==STATE_PREFIX+"before";
			if(window=="OpenPmsDental.FormSuppliers") {
				FillList((GridOD)Find(root,"gridMain"),isBefore);
				return;
			}
			Find(root,"textName").Text="Example Dental Supply";
			Find(root,"textPhone").Text="(555)555-0142";
			Find(root,"textCustomerId").Text="A-1042";
			Find(root,"textWebsite").Text="https://www.example.com";
			Find(root,"textUserName").Text="frontdesk";
			System.Windows.Forms.TextBox textPassword=(System.Windows.Forms.TextBox)Find(root,"textPassword");
			textPassword.Text="synthetic-secret";
			textPassword.UseSystemPasswordChar=!isBefore && state=="supplier-hidden";
			Find(root,"butShowPassword").Text=state=="supplier-hidden" ? "Show" : "Hide";
			Find(root,"butShowPassword").Visible=!isBefore;
		}

		private static void FillList(GridOD gridMain,bool isBefore) {
			(string Heading,int Width,string Value)[] arrayColumns=new[] { ("Name",110,"Example Dental Supply"),("Phone",90,"(555)555-0142"),("CustomerID",80,"A-1042"),
				("Website",180,"https://www.example.com"),("UserName",80,"frontdesk"),("Password",80,"synthetic-secret"),("Note",150,"Closed on Fridays") }
				.Where(x => isBefore || x.Item1!="Password").ToArray();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.ListGridRows.Clear();
			GridRow gridRow=new GridRow();
			foreach((string Heading,int Width,string Value) column in arrayColumns) {
				gridMain.Columns.Add(new GridColumn(column.Heading,column.Width));
				gridRow.Cells.Add(column.Value);
			}
			gridMain.ListGridRows.Add(gridRow);
			gridMain.EndUpdate();
		}

		private static Control Find(Control root,string name) {
			return FinalSweep.Walk(root).First(x => x.Name==name);
		}
	}
}
