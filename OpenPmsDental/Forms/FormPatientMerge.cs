using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FormPatientMerge:FormODBase {
		///<summary>For display purposes only.  Reloaded from the db when merge actually occurs.</summary>
		private PatientForMerge _patientTo;
		///<summary>For display purposes only.  Reloaded from the db when merge actually occurs.</summary>
		private PatientForMerge _patientFrom;

		public FormPatientMerge() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormPatientMerge_Load(object sender,EventArgs e) {
		}

		private void butChangePatientInto_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogOK){
				long patNumSelected=frmPatientSelect.PatNumSelected;//to prevent warning about marshal-by-reference
				PatientForMerge patientForMerge=null;
				if(!TryRead(() => patientForMerge=PatientForMerge.GetShown(patNumSelected))) {
					return;
				}
				_patientTo=patientForMerge;
				textPatNumInto.Text=patNumSelected.ToString();
				textPatientNameInto.Text=_patientTo.PatientCur.GetNameFLFormal();
				textPatToBirthdate.Text=_patientTo.PatientCur.Birthdate.ToShortDateString();
			}
			CheckUIState();
		}

		private void butChangePatientFrom_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogOK) {
				long patNumSelected=frmPatientSelect.PatNumSelected;//to prevent warning about marshal-by-reference
				PatientForMerge patientForMerge=null;
				if(!TryRead(() => patientForMerge=PatientForMerge.GetShown(patNumSelected))) {
					return;
				}
				_patientFrom=patientForMerge;
				textPatNumFrom.Text=patNumSelected.ToString();
				textPatientNameFrom.Text=_patientFrom.PatientCur.GetNameFLFormal();
				textPatFromBirthdate.Text=_patientFrom.PatientCur.Birthdate.ToShortDateString();
			}
			CheckUIState();
		}

		///<summary>READS-SETUP: false when the OpenPMS API refused or did not answer, and staff have been told.</summary>
		private bool TryRead(Action actionRead) {
			try {
				actionRead();
				return true;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,PatientForMerge.GetUserText(ex));
				return false;
			}
		}

		private void CheckUIState(){
			butMerge.Enabled=(_patientTo!=null && _patientFrom!=null);
		}

		///<summary>The patient whose insurance staff want to put in order, to go to once this window is closed; 0 for none.</summary>
		public long PatNumGoTo;

		private void butMerge_Click(object sender,EventArgs e) {
			if(_patientTo.PatientCur.PatNum==_patientFrom.PatientCur.PatNum) {
				MsgBox.Show(this,"Cannot merge a patient account into itself. Please select a different patient to merge from.");
				return;
			}
			PatientForMerge patientInto=null;//as they are now
			PatientForMerge patientMerged=null;
			OpenPmsDentalBusiness.Api.Rows.ShownRecords shownRecords=null;//what the questions are about
			if(!TryRead(() => {
				shownRecords=OpenPmsDentalBusiness.Api.Rows.ShownRecords.ReadNow<Patient>(_patientTo.PatientCur.PatNum,_patientFrom.PatientCur.PatNum);
				patientInto=PatientForMerge.Get(_patientTo.PatientCur.PatNum);
				patientMerged=PatientForMerge.Get(_patientFrom.PatientCur.PatNum);
			})) {
				return;
			}
			//Can have multiple insurance plans, but not an insurance plan and discount plan
			if((patientInto.HasInsurance && patientMerged.HasDiscountPlan) || (patientMerged.HasInsurance && patientInto.HasDiscountPlan))
			{
				MsgBox.Show(this,"Cannot merge patients that have both insurance plans and discount plans. One patient must drop their insurance plan or discount plan.");
				return;
			}
			string msgText="";
			if(patientInto.HasDiscountPlan && patientMerged.HasDiscountPlan) {
				msgText="Both patients have discount plans, the patient at the top will keep their original discount plan. Continue?";
				if(MessageBox.Show(Lan.g(this,msgText),"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return;//The user chose not to merge
				}
			}
			if(!_patientFrom.IsSamePersonAs(_patientTo)) {//mismatch
				msgText=Lan.g(this,"The two patients do not have the same first name, last name, and birthdate.");
				if(Programs.UsingEcwTightOrFullMode()) {
					msgText+="\r\n"+Lan.g(this,"The patients must first be merged from within eCW, then immediately merged in the same order in Open PMS - Dental.  "
						+"If the patients are not merged in this manner, some information may not properly bridge between eCW and Open PMS - Dental.");
				}
				msgText+="\r\n\r\n"
					+Lan.g(this,"Into patient name")+": "+Patients.GetNameFLnoPref(_patientTo.PatientCur.LName,_patientTo.PatientCur.FName,"")+", "//using Patients.GetNameFLnoPref to omit MiddleI
					+Lan.g(this,"Into patient birthdate")+": "+_patientTo.PatientCur.Birthdate.ToShortDateString()+"\r\n"
					+Lan.g(this,"From patient name")+": "+Patients.GetNameFLnoPref(_patientFrom.PatientCur.LName,_patientFrom.PatientCur.FName,"")+", "//using Patients.GetNameFLnoPref to omit MiddleI
					+Lan.g(this,"From patient birthdate")+": "+_patientFrom.PatientCur.Birthdate.ToShortDateString()+"\r\n\r\n"
					+Lan.g(this,"Merge the patient on the bottom into the patient shown on the top?");
				if(MessageBox.Show(msgText,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return;//The user chose not to merge
				}
			}
			else {//name and bd match
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Merge the patient at the bottom into the patient shown at the top?")) {
					return;//The user chose not to merge.
				}
			}
			if(patientMerged.CountMoved>1) {
				msgText=Lan.g(this,"The patient you have chosen to merge from is a guarantor.  Merging this patient into another account will cause all "
					+"family members of the patient being merged from to be moved into the same family as the patient account being merged into.")+"\r\n"
					+Lan.g(this,"Do you wish to continue with the merge?");
				if(MessageBox.Show(msgText,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return;//The user chose not to merge.
				}
			}
			//The question for each patient field both have with different values (Patients.MergeTwoPatients asked it before SP-STMT). Cancel: the
			//API is never called.
			List<OpenPmsDentalBusiness.Api.PatFieldConflict> listPatFieldConflicts=OpenPmsDentalBusiness.Api.ApiPatientMerge.GetPatFieldConflicts(
				patientInto.ListPatFields,patientMerged.ListPatFields);
			List<string> listPatFieldsFromMerged=new List<string>();
			foreach(OpenPmsDentalBusiness.Api.PatFieldConflict patFieldConflict in listPatFieldConflicts) {
				DialogResult dialogResult=MessageBox.Show(OpenPmsDentalBusiness.Api.ApiPatientMerge.GetPatFieldQuestion(patFieldConflict),"Warning",
					MessageBoxButtons.YesNoCancel);
				if(dialogResult==DialogResult.Cancel) {
					return;//Completely cancels the entire merge. No changes have been made at this point.
				}
				if(dialogResult==DialogResult.Yes) {
					listPatFieldsFromMerged.Add(patFieldConflict.FieldName);
				}
			}
			MergeThroughApi(listPatFieldsFromMerged,shownRecords);
		}

		///<summary>SP-STMT: the merge through the OpenPMS API (mergePatients, feature PatientMerge), the one writer of every table it changes: the
		///records, the image files, the families' aging, the tasks' refresh signals and the security log entries. The program then refreshes its own
		///open task lists, says when files stayed behind, and moves to the kept patient.</summary>
		private void MergeThroughApi(List<string> listPatFieldsFromMerged,OpenPmsDentalBusiness.Api.Rows.ShownRecords shownRecords) {
			try {
				OpenPmsDentalBusiness.Api.ApiRouting.IsRouted(OpenPmsDentalBusiness.Api.ApiArea.PatientMerge);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);//Not served: the merge is refused, never done directly.
				return;
			}
			long patNumFrom=_patientFrom.PatientCur.PatNum;
			long patNumInto=_patientTo.PatientCur.PatNum;
			//Before the merge, which moves Task.KeyNum. READS-SETUP: a program that reads its tasks through the API hears of each task that moved.
			List<Task> listTasksPatient=TaskReads.IsOn() ? new List<Task>() : Tasks.RefreshPatientTickets(patNumFrom);
			Guid guidAttempt=Guid.NewGuid();
			UI.ProgressWin progressWin=new UI.ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Merging patients...");
			int? countFilesNotMoved=null;
			List<long> listCoveragesToOrder=null;
			progressWin.ActionMain=() => {
				using IDisposable shown=shownRecords.Begin();
				OpenPmsDentalBusiness.Api.PatientMerged patientMerged=OpenPmsDentalBusiness.Api.ApiPatientMerge.Merge(patNumFrom,patNumInto,listPatFieldsFromMerged,guidAttempt);
				countFilesNotMoved=patientMerged.FilesNotMoved;
				listCoveragesToOrder=patientMerged.CoveragesToOrder;
			};
			try {
				progressWin.ShowDialog();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			if(progressWin.IsCancelled) {
				//The merge cannot be undone and may have gone on in the API: say so instead of guessing.
				MsgBox.Show(this,"The merge may still finish in the OpenPMS API. Check the patient at the bottom before merging again.");
				return;
			}
			#region Refresh Patient's Tasks
			//The API inserted the signals; this computer's own open task lists refresh now, as before.
			List<Signalod> listSignals=new List<Signalod>();
			for(int i=0;i<listTasksPatient.Count;i++) {
				Signalod signal=new Signalod();
				signal.IType=InvalidType.Task;
				signal.FKeyType=KeyType.Task;
				signal.FKey=listTasksPatient[i].TaskNum;
				signal.DateViewing=DateTime.MinValue;
				listSignals.Add(signal);
			}
			if(!TaskReads.IsOn()) {
				FormOpenDental.S_HandleRefreshedTasks(listSignals,listTasksPatient.Select(x => x.TaskNum).ToList(),listTasksPatient,new List<TaskNote>()
					,new List<UserOdPref>());
			}
			#endregion
			//The API moves the files of an image folder; a file it could not copy keeps its document on the merged chart.
			if(countFilesNotMoved==null && PrefC.AtoZfolderUsed!=DataStorageType.InDatabase) {//from a server that does not say it
				if(OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Patients)) {//READS-SETUP: the database is not asked
					MessageBox.Show(Lan.g(this,"The patients were merged, but it is not known whether all files of the from patient were copied. Please check the images of both patients."));
				}
				else {
					countFilesNotMoved=Documents.GetAllWithPat(patNumFrom).Length;
				}
			}
			if(countFilesNotMoved>0) {
				MessageBox.Show(Lan.g(this,"Some files belonging to the from patient were not copied.")+"\r\n"
					+Lan.g(this,"Number of files not copied")+": "+countFilesNotMoved);
			}
			textPatNumFrom.Text="";
			textPatientNameFrom.Text="";
			textPatFromBirthdate.Text="";
			//Set currently selected patient to Merge From patient
			if(FormOpenDental.PatNumCur==patNumFrom) {
				PatientForMerge patientKept=null;
				if(TryRead(() => patientKept=PatientForMerge.Get(patNumInto))) {
					GlobalFormOpenDental.PatientSelected(patientKept.PatientCur,true);
				}
			}
			//This will cause CheckUIState() to disabled the merge button until the user selects a new _patFrom.
			_patientFrom=null;
			CheckUIState();
			if(listCoveragesToOrder==null || listCoveragesToOrder.Count==0) {
				MsgBox.Show(this,"Patients merged successfully.");
				return;
			}
			AskOrder(patNumInto,listCoveragesToOrder);
		}

		///<summary>PARITY-WEB: the patients are merged, and both had insurance. Only staff know which one pays first. Without the carriers' names it asks all the same.</summary>
		private async void AskOrder(long patNumInto,IReadOnlyList<long> listCoveragesToOrder) {
			List<string> listCarriers=new List<string>();
			string patientName=_patientTo.PatientCur.GetNameLF();
			try {
				listCarriers=await System.Threading.Tasks.Task.Run(() => OpenPmsDentalBusiness.Api.ApiPatientMerge.GetCarriersToOrder(patNumInto,listCoveragesToOrder));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//an async void method lets nothing through
				OpenPmsDentalBusiness.Api.ApiLog.Write("PARITY-WEB: the carriers after a merge were not read: "
					+(ex is OpenPmsDentalBusiness.Api.ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
			}
			if(IsDisposed) {
				return;//closed meanwhile
			}
			if(MessageBox.Show(this,OpenPmsDentalBusiness.Api.ApiPatientMerge.GetOrderQuestion(patientName,listCarriers),"",MessageBoxButtons.YesNo)==DialogResult.Yes) {
				PatNumGoTo=patNumInto;
				Close();
			}
		}

	}
}