using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormPatientListDiscount:FormODBase {
		public DiscountPlan DiscountPlanCur;
		///<summary>Null: it reads them itself.</summary>
		public List<Patient> ListPatients;
		///<summary>The patient whose insurance is to be shown; 0 for none.</summary>
		public long PatNumGoTo;

		public FormPatientListDiscount() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormPatientListDiscount_Load(object sender,EventArgs e) {
			FillGrid();
		}

		private void FillGrid() {
			if(ListPatients==null && !InsuranceL.TrySave(() => ListPatients=DiscountPlans.GetPatsForPlan(DiscountPlanCur.DiscountPlanNum).OrderBy(x => x.GetNameLFnoPref()).ToList())) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"Name"),100);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			for(int i=0;i<ListPatients.Count;i++) {
				GridRow row=new GridRow(ListPatients[i].GetNameLFnoPref());
				row.Tag=ListPatients[i].PatNum;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		///<summary>PARITY-WEB: to the patient in the Family module, where the plan is. The windows above close one after the other.</summary>
		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			PatNumGoTo=(long)gridMain.ListGridRows[e.Row].Tag;
			DialogResult=DialogResult.OK;
		}

	}
}