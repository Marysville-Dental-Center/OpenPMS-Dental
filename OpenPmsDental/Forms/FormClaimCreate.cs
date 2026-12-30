using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental{
///<summary>Lists all insurance plans for which the supplied patient is the subscriber. Lets you select an insurance plan based on a patNum. InsPlanSelected will contain the plan selected.</summary>
	public partial class FormClaimCreate : FormODBase {
		//private OpenPmsDental.TableInsPlans tbPlans;
		///<summary></summary>
		public Relat RelatPat;
		//<summary>Set to true to view the relationship selection</summary>
		//public bool ViewRelat;
		//private Patient PatientCur;
		///<summary>The subscriptions of the family, in one read (READS-INS): through the OpenPMS API once this build reads so.</summary>
		private InsPlanChoices _insPlanChoices;
		///<summary>After closing this form, this will contain the selected plan.</summary>
		public InsPlan InsPlanSelected;
		public InsSub InsSubSelected;
		private long _patNum;
		//public long ClaimFormNum;

		///<summary></summary>
		public FormClaimCreate(long patNum) {
			InitializeComponent();
			InitializeLayoutManager();
			_patNum=patNum;
			//tbPlans.CellDoubleClicked += new OpenPmsDental.ContrTable.CellEventHandler(tbPlans_CellDoubleClicked);
			Lan.F(this);
		}

		private void FormClaimCreate_Load(object sender, System.EventArgs e) {
			//usage: eg. from coverage.  Since can be totally new subscriber, get all plans for them.
			if(!InsuranceL.TryRead(() => _insPlanChoices=InsPlanChoices.Read(_patNum))) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			FillPlanData();
			//FillClaimForms();
    }

		/*
		private void FillClaimForms(){
			for(int i=0;i<ClaimForms.ListShort.Length;i++) {
				comboClaimForm.Items.Add(ClaimForms.ListShort[i].Description);
				if(ClaimForms.ListShort[i].ClaimFormNum==PrefC.GetLong(PrefName.DefaultClaimForm)) {
					comboClaimForm.SelectedIndex=i;
				}
			}
		}*/

		private void FillPlanData(){
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableInsPlans","Plan"),50);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Subscriber"),140);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Ins Carrier"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Date Effect."),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsPlans","Date Term."),90);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			List<GridRow> listGridRows=new List<GridRow>(); //create a list of gridrows so that we can order them by Ordinal after creating them.
			foreach(InsPlanChoice insPlanChoice in _insPlanChoices.Items) {
				if(!insPlanChoice.IsOfPatient && !checkShowPlansNotInUse.Checked) {//Only show insurance plans for PatCur.
					continue;
				}
				row=new GridRow();
				row.Tag=insPlanChoice;
				row.Cells.Add(!insPlanChoice.IsOfPatient ? "Not Used" : insPlanChoice.Ordinal==1 ? "Pri" : insPlanChoice.Ordinal==2 ? "Sec" : "Other");
				row.Cells.Add(insPlanChoice.SubscriberName);
				row.Cells.Add(insPlanChoice.CarrierName);
				row.Cells.Add(insPlanChoice.DateEffective.Year<1880 ? "" : insPlanChoice.DateEffective.ToString("d"));
				row.Cells.Add(insPlanChoice.DateTerm.Year<1880 ? "" : insPlanChoice.DateTerm.ToString("d"));
				listGridRows.Add(row);
			}
			listGridRows=listGridRows.OrderBy(x => x.Cells[0].Text != "Pri")
				.ThenBy(x => x.Cells[0].Text !="Sec")
				.ThenBy(x => x.Cells[0].Text !="Other")
				.ThenBy(x => x.Cells[0].Text !="Not Used").ToList();
			for(int i=0; i<listGridRows.Count;i++) {
				gridMain.ListGridRows.Add(listGridRows[i]);
			}
			gridMain.EndUpdate();
			listRelat.Items.Clear();
			string[] stringArrayEnumRelats=Enum.GetNames(typeof(Relat));
			for(int i=0;i<stringArrayEnumRelats.Length;i++){
				listRelat.Items.Add(Lan.g("enumRelat",stringArrayEnumRelats[i]));
			}
		}

		private void checkPlansNotInUse_Click(object sender,EventArgs e) {
			FillPlanData();
		}

		private void gridMain_CellDoubleClick(object sender,OpenPmsDental.UI.ODGridClickEventArgs e) {
			if(listRelat.SelectedIndex==-1) {
				MessageBox.Show(Lan.g(this,"Please select a relationship first."));
				return;
			}
			Choose(e.Row);
		}

		private void Choose(int idxRow) {
			InsPlanChoice insPlanChoice=(InsPlanChoice)gridMain.ListGridRows[idxRow].Tag;
			if(insPlanChoice.IsPlanGone) {
				MsgBox.Show(this,"The insurance plan of this subscriber no longer exists. Please select another one.");
				return;
			}
			if(InsPlanChoices.IsOn()) {//what a claim made by the OpenPMS API takes of them
				InsSubSelected=new InsSub { InsSubNum=insPlanChoice.InsSubNum,PlanNum=insPlanChoice.PlanNum };
				InsPlanSelected=new InsPlan { PlanNum=insPlanChoice.PlanNum,ClaimFormNum=insPlanChoice.ClaimFormNum,IsMedical=insPlanChoice.IsMedical };
			}
			else {
				InsSubSelected=InsSubs.GetOne(insPlanChoice.InsSubNum);
				InsPlanSelected=InsPlans.RefreshOne(insPlanChoice.PlanNum);
			}
			RelatPat=(Relat)listRelat.SelectedIndex;
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1){
				MessageBox.Show(Lan.g(this,"Please select a plan first."));
				return;
			}
			if(listRelat.SelectedIndex==-1){
				MessageBox.Show(Lan.g(this,"Please select a relationship first."));
				return;
			}
			//if(comboClaimForm.SelectedIndex==-1) {
			//	MessageBox.Show(Lan.g(this,"Please select a claimform first."));
			//	return;
			//}
			//ClaimFormNum=ClaimForms.ListShort[comboClaimForm.SelectedIndex].ClaimFormNum;
			Choose(gridMain.GetSelectedIndex());
		}

	}
}