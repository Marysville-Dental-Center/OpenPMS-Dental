using System;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormPlansForFamily : FormODBase {
		///<summary>Set this externally.</summary>
		public Family FamilyCur;

		///<summary></summary>
		public FormPlansForFamily() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormPlansForFamily_Load(object sender,EventArgs e) {
			if(!FillGrid()) {
				DialogResult=DialogResult.Cancel;
			}
		}

		///<summary>False, having said why, when there is no answer: the list stays as it is.</summary>
		private bool FillGrid(){
			InsPlanChoices insPlanChoices=null;
			if(FamilyCur.ListPats.Length>0 && !InsuranceReadsL.TryRead(this,() => insPlanChoices=InsPlanChoices.ReadRepaired(FamilyCur.ListPats[0].PatNum))) {
				return false;
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			//=new ODGridColumn(Lan.g("TableInsPlans","#"),20);
			//gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Subscriber"),140);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Ins Carrier"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Date Effect."),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Date Term."),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Used By"),90);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			for(int i=0;insPlanChoices!=null && i<insPlanChoices.Items.Count;i++){
				InsPlanChoice insPlanChoice=insPlanChoices.Items[i];
				GridRow row=new GridRow();
				row.Tag=insPlanChoice;
				row.Cells.Add(insPlanChoice.SubscriberName);
				row.Cells.Add(insPlanChoice.CarrierName);
				row.Cells.Add(insPlanChoice.DateEffective.Year<1880 ? "" : insPlanChoice.DateEffective.ToString("d"));
				row.Cells.Add(insPlanChoice.DateTerm.Year<1880 ? "" : insPlanChoice.DateTerm.ToString("d"));
				row.Cells.Add(insPlanChoice.PatPlanCount.ToString());
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			return true;
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			InsPlanChoice insPlanChoice=(InsPlanChoice)gridMain.ListGridRows[e.Row].Tag;
			InsPlan insPlan=null;
			InsSub insSub=null;
			if(InsPlanChoices.IsOn()) {
				if(!insPlanChoice.IsPlanGone) {
					insPlan=new InsPlan { PlanNum=insPlanChoice.PlanNum };//Edit Insurance Plan reads both, and says so when one is gone
					insSub=new InsSub { InsSubNum=insPlanChoice.InsSubNum,PlanNum=insPlanChoice.PlanNum };
				}
			}
			else {
				insSub=InsSubs.GetOne(insPlanChoice.InsSubNum);
				insPlan=insSub==null ? null : InsPlans.GetPlan(insSub.PlanNum,null);
			}
			if(insPlan==null) {
				MsgBox.Show(this,"This plan was removed by another user and no longer exists.");
				FillGrid();
				return;
			}
			using FormInsPlan formInsPlan=new FormInsPlan(insPlan,null,insSub);
			formInsPlan.ShowDialog();
			FillGrid();
		}

	}
}