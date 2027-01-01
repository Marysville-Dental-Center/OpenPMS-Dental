using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class FormReconcileMedication:FormODBase {
		public List<MedicationPat> ListMedicationPatsNew;
		///<summary>Those of ListMedicationPatsNew that the sender marks as completed without an end date (EhrCCD.GetListMedicationPats).  Their rows say so; nothing of that is saved.</summary>
		public List<MedicationPat> ListMedicationPatsCompleted=new List<MedicationPat>();
		private List<MedicationPat> _listMedicationPatsReconcile;
		private List<MedicationPat> _listMedicationPats;
		private List<Medication> _listMedications;
		private Patient _patient;
		private HealthNames _healthNames;

		///<summary>Patient must be valid.  Do not pass null.</summary>
		public FormReconcileMedication(Patient patient) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_patient=patient;
		}

		private void FormReconcileMedication_Load(object sender,EventArgs e) {
			if(!TaskSideWindows.TryRead(this,FillWindow)) {//a box that was never filled is no choice: nothing is saved of it
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			for(int i=0;i<ListMedicationPatsNew.Count;i++) {
				ListMedicationPatsNew[i].PatNum=_patient.PatNum;
			}
			FillExistingGrid();
			_listMedicationPatsReconcile=new List<MedicationPat>(_listMedicationPats);
			_healthNames=HealthNames.ForMedications(MedicationPats.Refresh(_patient.PatNum,includeDiscontinued:true));
			#region Delete after testing
			//ListMedicationPatNew=new List<MedicationPat>();
			//MedicationPat medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(5));
			//medP.MedDescript="Valpax";
			//medP.PatNote="Two a day";
			//medP.RxCui=542687;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			//medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(2));
			//medP.MedDescript="Usept";
			//medP.PatNote="Three a day";
			//medP.RxCui=405384;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			//medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(1));
			//medP.MedDescript="SmileGuard";
			//medP.PatNote="Two a day";
			//medP.RxCui=1038751;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			//medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(4));
			//medP.MedDescript="Slozem";
			//medP.PatNote="One a day";
			//medP.RxCui=151154;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			//medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(6));
			//medP.MedDescript="Prax";
			//medP.PatNote="Four a day";
			//medP.RxCui=219336;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			//medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(5));
			//medP.MedDescript="PrameGel";
			//medP.PatNote="Two a day";
			//medP.RxCui=93822;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			//medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(7));
			//medP.MedDescript="Pramotic";
			//medP.PatNote="Five a day";
			//medP.RxCui=405268;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			//medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(3));
			//medP.MedDescript="Medetomidine";
			//medP.PatNote="Three a day";
			//medP.RxCui=52016;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			//medP=new MedicationPat();
			//medP.DateStart=DateTime.Now.Subtract(TimeSpan.FromDays(4));
			//medP.MedDescript="Medcodin";
			//medP.PatNote="One a day";
			//medP.RxCui=218274;
			//medP.IsNew=true;
			//medP.PatNum=PatCur.PatNum;
			//ListMedicationPatNew.Add(medP);
			#endregion
			//Automation to initially fill reconcile grid with "recommended" rows.
			bool isValid;
			for(int i=0;i<ListMedicationPatsNew.Count;i++) {
				isValid=true;
				for(int j=0;j<_listMedicationPatsReconcile.Count;j++) {
					if(IsSameMedication(_listMedicationPatsReconcile[j],ListMedicationPatsNew[i])) {
						isValid=false;
						break;
					}
				}
				if(isValid) {
					_listMedicationPatsReconcile.Add(ListMedicationPatsNew[i]);
				}
			}
			FillImportGrid();
			FillReconcileGrid();
		}

		///<summary>By their code; one that comes without a code by its name.</summary>
		private static bool IsSameMedication(MedicationPat medicationPat,MedicationPat medicationPatNew) {
			if(medicationPatNew.RxCui!=0) {
				return medicationPat.RxCui==medicationPatNew.RxCui;
			}
			string name=medicationPat.IsNew ? medicationPat.MedDescript??"" : GetMedName(medicationPat,Medications.GetMedication(medicationPat.MedicationNum));
			return string.Equals(name.Trim(),(medicationPatNew.MedDescript??"").Trim(),StringComparison.OrdinalIgnoreCase);
		}

		///<summary>What the row says beside what is saved.  Never part of the note: that holds the directions, and goes out with the next summary of care.</summary>
		private string GetMark(MedicationPat medicationPat) {
			return ListMedicationPatsCompleted.Contains(medicationPat) ? Lan.g(this,"The sender marks this one as completed, without an end date.") : "";
		}

		///<summary>An incoming medication, with what its name looks almost like. Nothing of one that the patient has already: it is not added.</summary>
		private string GetNameNew(MedicationPat medicationPatNew) {
			string hint="";
			if(!_listMedicationPats.Exists(x => IsSameMedication(x,medicationPatNew))) {
				bool isInList=medicationPatNew.RxCui!=0 && Medications.GetWhere(x => x.RxCui==medicationPatNew.RxCui).Count>0;
				hint=_healthNames.GetHint(medicationPatNew.MedDescript,isListToo:!isInList);
			}
			return (medicationPatNew.MedDescript??"")+(hint=="" ? "" : "\r\n"+hint);
		}

		private void FillImportGrid() {
			gridMedImport.BeginUpdate();
			gridMedImport.Columns.Clear();
			GridColumn col=new GridColumn("Last Modified",100,HorizontalAlignment.Center);
			gridMedImport.Columns.Add(col);
			col=new GridColumn("Date Start",100,HorizontalAlignment.Center);
			gridMedImport.Columns.Add(col);
			col=new GridColumn("Date Stop",100,HorizontalAlignment.Center);
			gridMedImport.Columns.Add(col);
			col=new GridColumn("Description",220);
			gridMedImport.Columns.Add(col);
			gridMedImport.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<ListMedicationPatsNew.Count;i++) {
				row=new GridRow();
				row.Cells.Add(DateTime.Now.ToShortDateString());
				if(ListMedicationPatsNew[i].DateStart.Year<1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(ListMedicationPatsNew[i].DateStart.ToShortDateString());
				}
				if(ListMedicationPatsNew[i].DateStop.Year<1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(ListMedicationPatsNew[i].DateStop.ToShortDateString());
				}
				row.Cells.Add(string.Join("\r\n",new[] { GetNameNew(ListMedicationPatsNew[i]),GetMark(ListMedicationPatsNew[i]) }.Where(x => !string.IsNullOrEmpty(x))));
				gridMedImport.ListGridRows.Add(row);
			}
			gridMedImport.EndUpdate();
		}

		private void FillExistingGrid() {
			gridMedExisting.BeginUpdate();
			gridMedExisting.Columns.Clear();
			GridColumn col=new GridColumn("Last Modified",100,HorizontalAlignment.Center);
			gridMedExisting.Columns.Add(col);
			col=new GridColumn("Date Start",100,HorizontalAlignment.Center);
			gridMedExisting.Columns.Add(col);
			col=new GridColumn("Date Stop",100,HorizontalAlignment.Center);
			gridMedExisting.Columns.Add(col);
			col=new GridColumn("Description",320);
			gridMedExisting.Columns.Add(col);
			gridMedExisting.ListGridRows.Clear();
			_listMedicationPats=MedicationPats.GetMedPatsForReconcile(_patient.PatNum);
			List<long> medicationNums=new List<long>();
			for(int i=0;i<_listMedicationPats.Count;i++) {
				if(_listMedicationPats[i].MedicationNum > 0) {
					medicationNums.Add(_listMedicationPats[i].MedicationNum);
				}
			}
			_listMedications=Medications.GetMultMedications(medicationNums);
			GridRow row;
			Medication medication;
			for(int i=0;i<_listMedicationPats.Count;i++) {
				row=new GridRow();
				medication=Medications.GetMedication(_listMedicationPats[i].MedicationNum);//Possibly change if we decided to postpone caching medications
				row.Cells.Add(_listMedicationPats[i].DateTStamp.ToShortDateString());
				if(_listMedicationPats[i].DateStart.Year<1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listMedicationPats[i].DateStart.ToShortDateString());
				}
				if(_listMedicationPats[i].DateStop.Year<1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listMedicationPats[i].DateStop.ToShortDateString());
				}
				row.Cells.Add(GetMedName(_listMedicationPats[i],medication));
				gridMedExisting.ListGridRows.Add(row);
			}
			gridMedExisting.EndUpdate();
		}

		///<summary>A medication that came from eRx or an eForm has no medication in the list: its own description is shown.</summary>
		private static string GetMedName(MedicationPat medicationPat,Medication medication) {
			return (medication==null ? medicationPat.MedDescript : medication.MedName)??"";
		}

		private void FillReconcileGrid() {
			gridMedReconcile.BeginUpdate();
			gridMedReconcile.Columns.Clear();
			GridColumn col=new GridColumn("Last Modified",130,HorizontalAlignment.Center);
			gridMedReconcile.Columns.Add(col);
			col=new GridColumn("Date Start",100,HorizontalAlignment.Center);
			gridMedReconcile.Columns.Add(col);
			col=new GridColumn("Date Stop",100,HorizontalAlignment.Center);
			gridMedReconcile.Columns.Add(col);
			col=new GridColumn("Description",328);
			gridMedReconcile.Columns.Add(col);
			col=new GridColumn("Notes",150);
			gridMedReconcile.Columns.Add(col);
			col=new GridColumn("Is Incoming",72,HorizontalAlignment.Center);
			gridMedReconcile.Columns.Add(col);
			gridMedReconcile.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listMedicationPatsReconcile.Count;i++) {
				row=new GridRow();
				row.Cells.Add(DateTime.Now.ToShortDateString());
				if(_listMedicationPatsReconcile[i].DateStart.Year<1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listMedicationPatsReconcile[i].DateStart.ToShortDateString());
				}
				if(_listMedicationPatsReconcile[i].DateStop.Year<1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listMedicationPatsReconcile[i].DateStop.ToShortDateString());
				}
				if(_listMedicationPatsReconcile[i].IsNew) {
					row.Cells.Add(GetNameNew(_listMedicationPatsReconcile[i]));
				}
				else {
					Medication medication=Medications.GetMedication(_listMedicationPatsReconcile[i].MedicationNum);
					row.Cells.Add(GetMedName(_listMedicationPatsReconcile[i],medication));
				}
				row.Cells.Add(string.Join("\r\n",new[] { _listMedicationPatsReconcile[i].PatNote,GetMark(_listMedicationPatsReconcile[i]) }.Where(x => !string.IsNullOrEmpty(x))));
				row.Cells.Add(_listMedicationPatsReconcile[i].IsNew?"X":"");
				gridMedReconcile.ListGridRows.Add(row);
			}
			gridMedReconcile.EndUpdate();
		}

		private void butAddNew_Click(object sender,EventArgs e) {
			if(gridMedImport.SelectedIndices.Length==0) {
				MsgBox.Show(this,"A row must be selected to add");
				return;
			}
			MedicationPat medicationPat;
			int skipCount=0;
			bool isValid;
			for(int i=0;i<gridMedImport.SelectedIndices.Length;i++) {
				isValid=true;
				//Since gridMedImport and ListMedicationPatNew are a 1:1 list we can use the selected index position to get our medP
				medicationPat=ListMedicationPatsNew[gridMedImport.SelectedIndices[i]];
				for(int j=0;j<gridMedReconcile.ListGridRows.Count;j++) {
					if(medicationPat.RxCui > 0 && medicationPat.RxCui==_listMedicationPatsReconcile[j].RxCui) {
						isValid=false;
						skipCount++;
						break;
					}
				}
				if(isValid) {
					_listMedicationPatsReconcile.Add(medicationPat);
				}
			}
			if(skipCount>0) {
				MessageBox.Show(Lan.g(this," Row(s) skipped because medication already present in the reconcile list")+": "+skipCount);
			}
			FillReconcileGrid();
		}

		private void butAddExist_Click(object sender,EventArgs e) {
			if(gridMedExisting.SelectedIndices.Length==0) {
				MsgBox.Show(this,"A row must be selected to add");
				return;
			}
			MedicationPat medicationPat;
			int skipCount=0;
			bool isValid;
			for(int i=0;i<gridMedExisting.SelectedIndices.Length;i++) {
				isValid=true;
				//Since gridMedImport and ListMedicationPatNew are a 1:1 list we can use the selected index position to get our medP
				medicationPat=_listMedicationPats[gridMedExisting.SelectedIndices[i]];
				for(int j=0;j<gridMedReconcile.ListGridRows.Count;j++) {
					//A medication that comes in with the same code, or this very one: the patient may have two of one medication, of different strengths.
					if(_listMedicationPatsReconcile[j].IsNew ? medicationPat.RxCui > 0 && medicationPat.RxCui==_listMedicationPatsReconcile[j].RxCui
						: medicationPat.MedicationPatNum==_listMedicationPatsReconcile[j].MedicationPatNum)
					{
						isValid=false;
						skipCount++;
						break;
					}
				}
				if(isValid) {
					_listMedicationPatsReconcile.Add(medicationPat);
				}
			}
			if(skipCount>0) {
				MessageBox.Show(Lan.g(this," Row(s) skipped because medication already present in the reconcile list")+": "+skipCount);
			}
			FillReconcileGrid();
		}

		private void butRemoveRec_Click(object sender,EventArgs e) {
			if(gridMedReconcile.SelectedIndices.Length==0) {
				MsgBox.Show(this,"A row must be selected to remove");
				return;
			}
			MedicationPat medicationPat;
			for(int i=gridMedReconcile.SelectedIndices.Length-1;i>-1;i--) {//Loop backwards so that we can remove from the list as we go
				medicationPat=_listMedicationPatsReconcile[gridMedReconcile.SelectedIndices[i]];
				_listMedicationPatsReconcile.Remove(medicationPat);
			}
			FillReconcileGrid();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_listMedicationPatsReconcile.Count==0) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"The reconcile list is empty which will cause all existing medications to be removed.  Continue?")) {
					return;
				}
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: one save, with its lines in the security log
				if(!ClinicalL.TrySave(() => HealthSaves.Reconcile(_patient.PatNum,_listMedicationPatsReconcile,_listMedicationPats,
					() => MedicationPats.Refresh(_patient.PatNum,includeDiscontinued:false),ListMedicationPatsNew))) {
					return;
				}
				ShowInterventions();
				DialogResult=DialogResult.OK;
				return;
			}
			//Discontinue any current medications that are not present in the reconcile list.
			for(int i=0;i<_listMedicationPats.Count;i++) {//Start looping through all current medications
				if(!MedicationPats.IsInReconciledList(_listMedicationPats[i],_listMedicationPatsReconcile)) {
					MedicationPats.Discontinue(_listMedicationPats[i]);
				}
			}
			//Always update every current medication for the patient so that DateTStamp reflects the last reconcile date.
			if(_listMedicationPats.Count>0) {
				MedicationPats.ResetTimeStamps(_patient.PatNum,true);
			}
			Medication medication;
			bool isMedicationMade=false;
			int index;
			for(int i=0;i<_listMedicationPatsReconcile.Count;i++) {
				index=ListMedicationPatsNew.IndexOf(_listMedicationPatsReconcile[i]);
				if(index<0) {
					continue;
				}
				if(_listMedicationPatsReconcile[i]!=ListMedicationPatsNew[index]) {
					continue;
				}
				if(_listMedicationPatsReconcile[i].RxCui!=0) {
					medication=Medications.GetMedicationFromDbByRxCui(_listMedicationPatsReconcile[i].RxCui);
				}
				else {//Without a code there is only the name to find it by.
					medication=Medications.GetMedicationFromDbByName((_listMedicationPatsReconcile[i].MedDescript??"").Trim());
				}
				if(medication==null) {
					medication=new Medication();
					medication.MedName=ListMedicationPatsNew[index].MedDescript;
					medication.RxCui=ListMedicationPatsNew[index].RxCui;
					ListMedicationPatsNew[index].MedicationNum=Medications.Insert(medication);
					medication.GenericNum=medication.MedicationNum;
					Medications.Update(medication);
					isMedicationMade=true;
				}
				else {
					ListMedicationPatsNew[index].MedicationNum=medication.MedicationNum;
				}
				ListMedicationPatsNew[index].ProvNum=0;//Since imported, set provnum to 0 so it does not affect CPOE.
				MedicationPats.Insert(ListMedicationPatsNew[index]);
			}
			if(isMedicationMade) {
				DataValid.SetInvalid(InvalidType.Medications);
			}
			EhrMeasureEvent ehrMeasureEvent=new EhrMeasureEvent();
			ehrMeasureEvent.DateTEvent=DateTime.Now;
			ehrMeasureEvent.EventType=EhrMeasureEventType.MedicationReconcile;
			ehrMeasureEvent.PatNum=_patient.PatNum;
			ehrMeasureEvent.MoreInfo="";
			EhrMeasureEvents.Insert(ehrMeasureEvent);
			ShowInterventions();
			DialogResult=DialogResult.OK;
		}

		private void ShowInterventions() {
			CDSPermission cDSPermission=CDSPermissions.GetForUser(Security.CurUser.UserNum);
			if(!cDSPermission.ShowCDS || !cDSPermission.MedicationCDS) {
				return;
			}
			List<Medication> listMedications=new List<Medication>();
			for(int i=0;i<_listMedicationPatsReconcile.Count;i++) {
				Medication medicationInter=null;
				if(_listMedicationPatsReconcile[i].MedicationNum!=0) {//one made just now may not be in the list in memory yet
					medicationInter=Medications.GetMedication(_listMedicationPatsReconcile[i].MedicationNum)??Medications.GetMedicationFromDb(_listMedicationPatsReconcile[i].MedicationNum);
				}
				if(medicationInter==null && _listMedicationPatsReconcile[i].RxCui>0) {//without a code, the search would find any medication without one
					medicationInter=Medications.GetMedicationFromDbByRxCui(_listMedicationPatsReconcile[i].RxCui);
				}
				if(medicationInter!=null) {
					listMedications.Add(medicationInter);
				}
			}
			FormCDSIntervention.ShowForEach(listMedications,_patient);
		}

	}
}