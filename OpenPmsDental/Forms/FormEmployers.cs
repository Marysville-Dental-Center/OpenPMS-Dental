using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormEmployers : FormODBase {
		private List<Employer> _listEmployers;
		//<summary>Set to true if using this dialog to select an employer.</summary>
		//public bool IsSelectMode;

		///<summary></summary>
		public FormEmployers()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_listEmployers=new List<Employer>();
		}

		private void FormEmployers_Load(object sender, System.EventArgs e) {
			FillGrid();
		}

		private void FillGrid(){
			Employers.RefreshCache();
			_listEmployers.Clear();
			List<Employer> listEmployersAll=Employers.GetListDeep();
			for(int i=0;i<listEmployersAll.Count;i++) {
				_listEmployers.Add(listEmployersAll[i]);
			}
			_listEmployers.Sort(CompareEmployers);
			listEmp.Items.Clear();
			for(int i=0;i<_listEmployers.Count;i++){
				listEmp.Items.Add(_listEmployers[i].EmpName);
				//if(IsSelectMode && ListEmployers[i].EmployerNum==Employers.Cur.EmployerNum){
				//	listEmp.SetSelected(i);
				//}
			}
		}

		private int CompareEmployers(Employer employer1,Employer employer2) {
			return employer1.EmpName.CompareTo(employer2.EmpName);
		}

		private void listEmp_DoubleClick(object sender, System.EventArgs e) {
			if(listEmp.SelectedIndices.Count==0) {
				return;
			}
			//EmployerCur=
			//if(IsSelectMode){
			//	DialogResult=DialogResult.OK;
			//	return;
			//}
			FrmEmployerEdit frmEmployerEdit=new FrmEmployerEdit();
			frmEmployerEdit.EmployerCur=_listEmployers[listEmp.SelectedIndices[0]];
			frmEmployerEdit.ShowDialog();
			if(!frmEmployerEdit.IsDialogOK)
				return;
			FillGrid();
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			FrmEmployerEdit frmEmployerEdit=new FrmEmployerEdit();
			frmEmployerEdit.EmployerCur=new Employer();
			frmEmployerEdit.IsNew=true;
			frmEmployerEdit.ShowDialog();
			FillGrid();
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(listEmp.SelectedIndices.Count!=1){
				MessageBox.Show(Lan.g(this,"Please select one item first."));
				return;
			}
			if(PatientCalls.IsDirect() && IsUsed(_listEmployers[listEmp.SelectedIndices[0]])) {//the API looks itself, and names who uses it
				return;
			}
			if(MessageBox.Show(Lan.g(this,"Delete Employer?"),"",MessageBoxButtons.OKCancel)!=DialogResult.OK){
				return;
			}
			SetupListsL.TrySave(() => Employers.Delete(_listEmployers[listEmp.SelectedIndices[0]]));
			FillGrid();
		}

		///<summary>True, having said by whom, when the employer can't be deleted.</summary>
		private bool IsUsed(Employer employer) {
			//make sure no dependent patients:
			string dependentNames=Employers.DependentPatients(employer);
			if(dependentNames!=""){
				MessageBox.Show(Lan.g(this,"Not allowed to delete this employer because it it attached to "
					+"the following patients.  You should combine employers instead.")
					+"\r\n\r\n"+dependentNames);
				return true;
			}
			//make sure no dependent insplans:
			dependentNames=Employers.DependentInsPlans(employer);
			if(dependentNames!=""){
				MessageBox.Show(Lan.g(this,"Not allowed to delete this employer because it is attached to "
					+"the following insurance plans.  You should combine employers instead.")
					+"\r\n\r\n"+dependentNames);
				return true;
			}
			return false;
		}

		private void butEdit_Click(object sender, System.EventArgs e) {
			if(listEmp.SelectedIndices.Count!=1){
				MessageBox.Show(Lan.g(this,"Please select one item first."));
				return;
			}
			FrmEmployerEdit frmEmployerEdit=new FrmEmployerEdit();
			frmEmployerEdit.EmployerCur=_listEmployers[listEmp.SelectedIndices[0]];
			frmEmployerEdit.ShowDialog();
			if(!frmEmployerEdit.IsDialogOK)
				return;
			FillGrid();
		}

		private void butCombine_Click(object sender, System.EventArgs e) {
			if(OpenPmsDentalBusiness.Api.AskedRights.IsClosed(OpenPmsDentalBusiness.Api.ApiOperations.CombineEmployers)) {
				MessageBox.Show(this,OpenPmsDentalBusiness.Api.AskedRights.GetText(OpenPmsDentalBusiness.Api.ApiOperations.CombineEmployers));
				return;
			}
			if(listEmp.SelectedIndices.Count<2){
				MessageBox.Show(Lan.g(this,"Please select multiple items first while holding down the control key."));
				return;
			}
			if(MessageBox.Show(Lan.g(this,"Combine all these employers into a single employer? This will affect all patients using these employers."),""
				,MessageBoxButtons.OKCancel)!=DialogResult.OK){
				return;
			}
			List<long> listEmployerNums=new List<long>();
			for(int i=0;i<listEmp.SelectedIndices.Count;i++) {
				listEmployerNums.Add(_listEmployers[listEmp.SelectedIndices[i]].EmployerNum);
			}
			using(IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<Employer>(listEmp.SelectedIndices.Select(x => _listEmployers[x])).Begin()) {
				SetupListsL.TrySave(() => Employers.Combine(listEmployerNums));
			}
			FillGrid();
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			/*if(IsSelectMode){
				if(listEmp.SelectedIndices.Count!=1){
					Employers.Cur=new Employer();
					//MessageBox.Show(Lan.g(this,"Please select one item first."));
					//return;
				}
				else
					Employers.Cur=ListEmployers[listEmp.SelectedIndices[0]];
			}
			else{
				//update the other computers:
				//DataValid.SetInvalid();//not needed due to intelligent refreshing
			}*/
			if(OpenPmsDentalBusiness.Api.PatientsArea.PatientCalls.IsDirect()) {
				DataValid.SetInvalid(InvalidType.Employers);
			}
			else {//MA-ROUTE-PAT: the API told the other computers with each save
				DataValid.SetInvalidNoSignal(InvalidType.Employers);
			}
			DialogResult=DialogResult.OK;
		}

	}
}