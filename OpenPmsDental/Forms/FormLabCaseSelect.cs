using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDental.UI;
using System.Linq;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormLabCaseSelect : FormODBase {
		public long PatNum;
		///<summary>The patient with PatNum, from the window that has read them: the provider of a new lab case. Null: read when it is needed.</summary>
		public Patient PatientCur;
		///<summary>This only has a value when DialogResult=OK.</summary>
		public List<long> ListLabCaseNumsSelected;
		public bool IsPlanned;
		public bool IsSelectingUnattached;
		public long AptNum;
		private List<LabCase> _listLabCases=new List<LabCase>();
		private List<Laboratory> _listLaboratories=new List<Laboratory>();

		///<summary></summary>
		public FormLabCaseSelect(){
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormLabCaseSelect_Load(object sender, System.EventArgs e) {
			if(IsSelectingUnattached) {
				labelInfo.Text="Select a lab case from the list below or create a new one.  This list will not show lab cases that are already attached to other appointments.";
			}
			else {
				Text="Lab Cases for Appointment";
				labelInfo.Text="";
			}
			if(!FillGrid()) {
				DialogResult=DialogResult.Cancel;//without the list there is nothing to choose from
				return;
			}
			if(_listLabCases.Count>0){
				gridMain.SetSelected(0,true);
			}
		}

		///<summary>READS-APPT: false, having said why, when the API gave no answer; the list then stays as it was.</summary>
		private bool FillGrid(){
			if(!ApiRouting.IsReadInThisBuild(ApiArea.Appointments)) {
				ReadLists();
			}
			else if(!ApiListWindow.TryRead(this,ReadLists)) {
				return false;
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableLabCaseSelect","Date Created"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCaseSelect","Lab"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCaseSelect","Phone"),100){ IsPhoneNumber=true };//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the cell's menu when the softphone is on
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCaseSelect","Instructions"),200);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			DateTime dateCreated;
			Laboratory laboratory;
			for(int i=0;i<_listLabCases.Count;i++){
				row=new GridRow();
				dateCreated=_listLabCases[i].DateTimeCreated;
				row.Cells.Add(dateCreated.ToString("ddd")+" "+dateCreated.ToShortDateString()+" "+dateCreated.ToShortTimeString());
				laboratory=_listLaboratories.Find(x => x.LaboratoryNum==_listLabCases[i].LaboratoryNum);
				if(laboratory==null) {//Lab wasn't found in the db, but we only require the LabCaseNum later.
					row.Cells.Add(Lan.g(this,"Lab Not Found"));
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(laboratory.Description);
					row.Cells.Add(laboratory.Phone);
				}
				row.Cells.Add(_listLabCases[i].Instructions);
				row.Tag=_listLabCases[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			return true;
		}

		private void ReadLists() {
			List<LabCase> listLabCases;
			if(IsSelectingUnattached) {
				listLabCases=LabCases.GetForPat(PatNum,IsPlanned);
			}
			else if(IsPlanned) {
				listLabCases=LabCases.GetForPlanned(AptNum);
			}
			else {
				listLabCases=LabCases.GetForApt(AptNum);
			}
			_listLaboratories=Laboratories.GetMany(listLabCases.Select(x => x.LaboratoryNum).Distinct().ToList());
			_listLabCases=listLabCases;
		}

		private void butAdd_Click(object sender,EventArgs e) {
			if(IsSelectingUnattached) {
				LabCase labCase=new LabCase();
				labCase.PatNum=PatNum;
				PatientCur??=Patients.GetPat(PatNum);
				labCase.ProvNum=Patients.GetProvNum(PatientCur);
				labCase.DateTimeCreated=MiscData.GetNowDateTime();
				if(!AppointmentCalls.IsOn()) {//else its window's Save stores it
					LabCases.Insert(labCase);
				}
				using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit();
				formLabCaseEdit.LabCaseCur=labCase;
				formLabCaseEdit.PatientCur=PatientCur;
				formLabCaseEdit.IsNew=true;
				formLabCaseEdit.ShowDialog();
				if(formLabCaseEdit.DialogResult!=DialogResult.OK){
					return;
				}
				ListLabCaseNumsSelected=new List<long>() { formLabCaseEdit.LabCaseCur.LabCaseNum };
				DialogResult=DialogResult.OK;
			}
			else {
				//so let user pick one to add
				using FormLabCaseSelect formLabCaseSelect=new FormLabCaseSelect();
				formLabCaseSelect.PatNum=PatNum;
				formLabCaseSelect.PatientCur=PatientCur;
				formLabCaseSelect.IsPlanned=IsPlanned;
				formLabCaseSelect.IsSelectingUnattached=true;
				formLabCaseSelect.ShowDialog();
				if(formLabCaseSelect.DialogResult!=DialogResult.OK) {
					return;
				}
				AppointmentL.TrySave(this,() => {
					if(IsPlanned) {
						LabCases.AttachToPlannedAppt(formLabCaseSelect.ListLabCaseNumsSelected,AptNum);
					}
					else {
						LabCases.AttachToAppt(formLabCaseSelect.ListLabCaseNumsSelected,AptNum);
					}
				});
				FillGrid();
			}
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			LabCase labCaseSelected=gridMain.SelectedTag<LabCase>();
			if(IsSelectingUnattached) {
				ListLabCaseNumsSelected=new List<long>() { labCaseSelected.LabCaseNum };
				DialogResult=DialogResult.OK;
			}
			else {
				using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit();
				formLabCaseEdit.LabCaseCur=labCaseSelected;
				formLabCaseEdit.ShowDialog();
				if(formLabCaseEdit.DialogResult!=DialogResult.OK) {
					return;
				}
				//Deleting or detaching labcase would have been done from in that window
				FillGrid();
			}
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(IsSelectingUnattached) {
				if(gridMain.GetSelectedIndex()==-1){
					MsgBox.Show(this,"Please select an item first.");
					return;
				}
				ListLabCaseNumsSelected=gridMain.SelectedTags<LabCase>().Select(x => x.LabCaseNum).ToList();
				DialogResult=DialogResult.OK;
			}
			else {
				DialogResult=DialogResult.OK;
			}
		}

	}
}