using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using System.Linq;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormAdjustmentPicker:FormODBase {
		private bool _isUnattachedMode;
		private long _patNum;
		private Patient _patient;
		private long _clinicNum;
		private long _provNum;
		private List<Adjustment> _listAdjustments;
		private List<Adjustment> _listAdjustmentsFiltered;
		public Adjustment AdjustmentSelected;

		///<summary>patient: the one of patNum, when the caller has it, for the name in the list.</summary>
		public FormAdjustmentPicker(long patNum,bool isUnattachedMode=false,List<Adjustment> listAdjustments=null,long clinicNum=-1,long provNum=0,Patient patient=null) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_patNum=patNum;
			_clinicNum=clinicNum;
			_provNum=provNum;
			_isUnattachedMode=isUnattachedMode;
			_listAdjustments=listAdjustments;
			_patient=patient;
		}

		private void FormAdjustmentPicker_Load(object sender,EventArgs e) {
			if(_isUnattachedMode) {
				checkUnattached.Checked=true;
				checkUnattached.Enabled=false;
			}
			if(Reads_Open()) {
				return;
			}
			if(_listAdjustments==null) {
				_listAdjustments=Adjustments.Refresh(_patNum).ToList();
			}
			//Because this window is only opened when linking adjustments, and we cannot link those associated with a paysplit, we filter those out.
			List<PaySplit> listPaySplits=PaySplits.GetForAdjustments(_listAdjustments.Select(x => x.AdjNum).ToList());
			_listAdjustments.RemoveAll(x => listPaySplits.Exists(y => y.AdjNum==x.AdjNum));
			//Because this window is only opened when linking adjustments, and we cannot link those associated with a payplan, we filter those out.
			List<long> listPayPlanAdjNums=PayPlanLinks.GetListForLinkTypeAndFKeys(PayPlanLinkType.Adjustment,_listAdjustments.Select(x => x.AdjNum).ToList());
			_listAdjustments.RemoveAll(x => listPayPlanAdjNums.Contains(x.AdjNum));
			FillGrid();
		}

		///<summary>NAMES-2: the family members' first names (their preferred name when they have one), read once.</summary>
		private Dictionary<long,string> _dictPatientFirstNames;

		private string GetPatientFirstName(long patNum) {
			if(_dictPatientFirstNames==null) {
				_dictPatientFirstNames=new Dictionary<long,string>();
				List<long> listPatNums=_listAdjustments.Select(x => x.PatNum).Distinct().ToList();
				List<Patient> listPatients=_patient!=null && listPatNums.All(x => x==_patient.PatNum) ? new List<Patient> { _patient } : Patients.GetLimForPats(listPatNums);
				foreach(Patient patient in listPatients) {
					_dictPatientFirstNames[patient.PatNum]=string.IsNullOrWhiteSpace(patient.Preferred) ? patient.FName : patient.Preferred;
				}
			}
			return _dictPatientFirstNames.TryGetValue(patNum,out string name) ? name : RecordReferenceText.Of(RecordKind.Patient,patNum);
		}

		private void FillGrid(){
			if(_listAdjustments==null) {
				return;//on their way
			}
			_listAdjustmentsFiltered=_listAdjustments;
			if(checkUnattached.Checked) {
				_listAdjustmentsFiltered=_listAdjustments.FindAll(x => x.ProcNum==0);
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g(this,"Date"),75);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Patient"),65);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Provider"),75);
			gridMain.Columns.Add(col);
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g(this,"Clinic"),100);
				gridMain.Columns.Add(col);
			}
			col=new GridColumn(Lan.g(this,"Type"),120);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Amount"),100);
			gridMain.Columns.Add(col);
			if(!_isUnattachedMode) { 
				col=new GridColumn(Lan.g(this,"Has Proc"),0,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
			}
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listAdjustmentsFiltered.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listAdjustmentsFiltered[i].AdjDate.ToShortDateString());
				//NAMES-2 (record-names-2.md, section 6.1): the family member by first name, not the number.
				row.Cells.Add(GetPatientFirstName(_listAdjustmentsFiltered[i].PatNum));
				row.Cells.Add(Providers.GetAbbr(_listAdjustmentsFiltered[i].ProvNum));
				if(PrefC.HasClinicsEnabled) {
					row.Cells.Add(Clinics.GetAbbr(_listAdjustmentsFiltered[i].ClinicNum));
				}
				row.Cells.Add(Defs.GetName(DefCat.AdjTypes,_listAdjustmentsFiltered[i].AdjType));
				row.Cells.Add(_listAdjustmentsFiltered[i].AdjAmt.ToStringNetFx("F"));
				string attachedProc="";
				if(_listAdjustmentsFiltered[i].ProcNum!=0){
					attachedProc="X";
				}
				if(!_isUnattachedMode) { 
					row.Cells.Add(attachedProc);
				}
				row.Tag=_listAdjustmentsFiltered[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private bool IsSameProvClinic(Adjustment adjustment) {
			if(_provNum==0 && _clinicNum==-1) {
				return true; //calling method for form didn't pass in the values, so we don't care about checking them
			}
			if(adjustment.ProvNum==_provNum && _clinicNum == -1) {
				return true;
			}
			return adjustment.ProvNum==_provNum && adjustment.ClinicNum==_clinicNum;

		}

		private void checkUnattached_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			AdjustmentSelected=_listAdjustmentsFiltered[gridMain.GetSelectedIndex()];
			if(!IsSameProvClinic(AdjustmentSelected)) {
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected adjustment's provider and/or clinic do not match the procedure. Would you like to continue?")) {
					return;
				}
			}
				DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender,EventArgs e) {
			int index=gridMain.GetSelectedIndex();
			if(index<0) {
				MsgBox.Show("You must select an adjustment.");
				return;
			}
			AdjustmentSelected=_listAdjustmentsFiltered[index];
			if(!IsSameProvClinic(AdjustmentSelected)) {
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected adjustment's provider and/or clinic do not match the procedure. Would you like to continue?")) {
					return;
				}
			}
			DialogResult=DialogResult.OK;
		}

	}
}