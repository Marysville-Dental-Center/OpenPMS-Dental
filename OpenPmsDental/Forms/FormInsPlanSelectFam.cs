using System;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;

namespace OpenPmsDental{
	///<summary>Lists the insurance plans of a patient's family, to choose one for the patient. InsPlanChoiceSelected will contain the one chosen.</summary>
	public partial class FormInsPlanSelectFam : FormODBase {
		///<summary></summary>
		public Relat Relat;
		///<summary>Set to true to view the relationship selection</summary>
		public bool ViewRelat;
		public bool ShowNoneButton;
		///<summary>After closing this form, this will contain the selected plan with its subscription.  May be null to indicate none. Set before the form is shown when the patient has exactly one coverage.</summary>
		public InsPlanChoice InsPlanChoiceSelected;
		private InsPlanChoices _insPlanChoices;
		///<summary>Why there is nothing to choose from, null when the plans could be read.</summary>
		private ApiException _apiException;

		///<summary></summary>
		public FormInsPlanSelectFam(long patNum) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			try {
				_insPlanChoices=InsPlanChoices.Read(patNum);
			}
			catch(ApiException ex) {
				_apiException=ex;//said when the form is shown, which every caller does while nothing is chosen
				return;
			}
			InsPlanChoiceSelected=_insPlanChoices.Only;
			Relat=_insPlanChoices.RelatOfOnly;
		}

		private void FormInsPlansSelect_Load(object sender, System.EventArgs e) {
			if(_apiException!=null) {
				TaskSideWindows.TellNoAnswer(this,_apiException);
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!ViewRelat){
				labelRelat.Visible=false;
				listRelat.Visible=false;
			}
			FillPlanData();
			if(!ShowNoneButton) {
				butNone.Visible=false;
			}
		}

		private void FillPlanData(){
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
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
			foreach(InsPlanChoice insPlanChoice in _insPlanChoices.Items) {
				if(!checkShowPlansNotInUse.Checked && !insPlanChoice.IsOfPatient) {//Only show insurance plans of the patient.
					continue;
				}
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
			listRelat.Items.Clear();
			listRelat.Items.AddEnums<Relat>();
		}
		
		private void checkPlansNotInUse_Click(object sender,EventArgs e) {
			FillPlanData();
		}

		private void gridMain_CellDoubleClick(object sender,OpenPmsDental.UI.ODGridClickEventArgs e) {
			Choose(e.Row);
		}

		private void Choose(int idxRow) {
			if(ViewRelat && listRelat.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select a relationship first.");
				return;
			}
			InsPlanChoice insPlanChoice=(InsPlanChoice)gridMain.ListGridRows[idxRow].Tag;
			if(insPlanChoice.IsPlanGone) {
				TaskSideWindows.Tell(this,"The insurance plan of this subscriber no longer exists. Please select another one.");
				return;
			}
			if(ViewRelat) {
				Relat=listRelat.GetSelected<Relat>();
			}
			InsPlanChoiceSelected=insPlanChoice;
			DialogResult=DialogResult.OK;
		}

		private void butNone_Click(object sender,EventArgs e) {
			InsPlanChoiceSelected=null;
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1){
				MsgBox.Show(this,"Please select a plan first.");
				return;
			}
			Choose(gridMain.GetSelectedIndex());
		}

	}
}
