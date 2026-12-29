using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormPatientMerge:FormODBase {
		///<summary>For display purposes only.  Reloaded from the db when merge actually occurs.</summary>
		private Patient _patientTo;
		///<summary>For display purposes only.  Reloaded from the db when merge actually occurs.</summary>
		private Patient _patientFrom;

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
				textPatNumInto.Text=patNumSelected.ToString();
				_patientTo=Patients.GetPat(patNumSelected);
				textPatientNameInto.Text=_patientTo.GetNameFLFormal();
				textPatToBirthdate.Text=_patientTo.Birthdate.ToShortDateString();
			}
			CheckUIState();
		}

		private void butChangePatientFrom_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogOK) {
				long patNumSelected=frmPatientSelect.PatNumSelected;//to prevent warning about marshal-by-reference
				textPatNumFrom.Text=patNumSelected.ToString();
				_patientFrom=Patients.GetPat(patNumSelected);
				textPatientNameFrom.Text=_patientFrom.GetNameFLFormal();
				textPatFromBirthdate.Text=_patientFrom.Birthdate.ToShortDateString();
			}
			CheckUIState();
		}

		private void CheckUIState(){
			butMerge.Enabled=(_patientTo!=null && _patientFrom!=null);
		}

		private void butMerge_Click(object sender,EventArgs e) {
			if(_patientTo.PatNum==_patientFrom.PatNum) {
				MsgBox.Show(this,"Cannot merge a patient account into itself. Please select a different patient to merge from.");
				return;
			}
			//Can have multiple insurance plans, but not an insurance plan and discount plan
			bool patFromHasDiscountPlan=DiscountPlanSubs.HasDiscountPlan(_patientFrom.PatNum);
			bool patToHasDiscountPlan=DiscountPlanSubs.HasDiscountPlan(_patientTo.PatNum);
			if((PatPlans.GetPatPlansForPat(_patientTo.PatNum).Count>0 && patFromHasDiscountPlan)
				|| (PatPlans.GetPatPlansForPat(_patientFrom.PatNum).Count>0 && patToHasDiscountPlan))
			{
				MsgBox.Show(this,"Cannot merge patients that have both insurance plans and discount plans. One patient must drop their insurance plan or discount plan.");
				return;
			}
			string msgText="";
			if(patToHasDiscountPlan && patFromHasDiscountPlan) {
				msgText="Both patients have discount plans, the patient at the top will keep their original discount plan. Continue?";
				if(MessageBox.Show(Lan.g(this,msgText),"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return;//The user chose not to merge
				}
			}
			if(_patientFrom.FName.Trim().ToLower()!=_patientTo.FName.Trim().ToLower()
				|| _patientFrom.LName.Trim().ToLower()!=_patientTo.LName.Trim().ToLower()
				|| _patientFrom.Birthdate!=_patientTo.Birthdate) 
			{//mismatch
				msgText=Lan.g(this,"The two patients do not have the same first name, last name, and birthdate.");
				if(Programs.UsingEcwTightOrFullMode()) {
					msgText+="\r\n"+Lan.g(this,"The patients must first be merged from within eCW, then immediately merged in the same order in Open PMS - Dental.  "
						+"If the patients are not merged in this manner, some information may not properly bridge between eCW and Open PMS - Dental.");
				}
				msgText+="\r\n\r\n"
					+Lan.g(this,"Into patient name")+": "+Patients.GetNameFLnoPref(_patientTo.LName,_patientTo.FName,"")+", "//using Patients.GetNameFLnoPref to omit MiddleI
					+Lan.g(this,"Into patient birthdate")+": "+_patientTo.Birthdate.ToShortDateString()+"\r\n"
					+Lan.g(this,"From patient name")+": "+Patients.GetNameFLnoPref(_patientFrom.LName,_patientFrom.FName,"")+", "//using Patients.GetNameFLnoPref to omit MiddleI
					+Lan.g(this,"From patient birthdate")+": "+_patientFrom.Birthdate.ToShortDateString()+"\r\n\r\n"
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
			if(_patientFrom.PatNum==_patientFrom.Guarantor) {
				Family family=Patients.GetFamily(_patientFrom.PatNum);
				if(family.ListPats.Length>1) {
					msgText=Lan.g(this,"The patient you have chosen to merge from is a guarantor.  Merging this patient into another account will cause all "
						+"family members of the patient being merged from to be moved into the same family as the patient account being merged into.")+"\r\n"
						+Lan.g(this,"Do you wish to continue with the merge?");
					if(MessageBox.Show(msgText,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
						return;//The user chose not to merge.
					}
				}
			}
			//The question for each patient field both have with different values (Patients.MergeTwoPatients asked it before SP-STMT). Cancel: the
			//API is never called.
			List<OpenPmsDentalBusiness.Api.PatFieldConflict> listPatFieldConflicts=OpenPmsDentalBusiness.Api.ApiPatientMerge.GetPatFieldConflicts(
				PatFields.Refresh(_patientTo.PatNum),PatFields.Refresh(_patientFrom.PatNum));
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
			MergeThroughApi(listPatFieldsFromMerged);
		}

		///<summary>SP-STMT: the merge through the OpenPMS API (mergePatients, feature PatientMerge), the one writer of every table it changes: the
		///records, the image files, the families' aging, the tasks' refresh signals and the security log entries. The program then refreshes its own
		///open task lists, says when files stayed behind, and moves to the kept patient.</summary>
		private void MergeThroughApi(List<string> listPatFieldsFromMerged) {
			try {
				OpenPmsDentalBusiness.Api.ApiRouting.IsRouted(OpenPmsDentalBusiness.Api.ApiArea.PatientMerge);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);//Not served: the merge is refused, never done directly.
				return;
			}
			List<Task> listTasksPatient=Tasks.RefreshPatientTickets(_patientFrom.PatNum);//Before the merge, which moves Task.KeyNum.
			long patNumFrom=_patientFrom.PatNum;
			long patNumInto=_patientTo.PatNum;
			Guid guidAttempt=Guid.NewGuid();
			UI.ProgressWin progressWin=new UI.ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Merging patients...");
			int? countFilesNotMoved=null;
			progressWin.ActionMain=() => {
				countFilesNotMoved=OpenPmsDentalBusiness.Api.ApiPatientMerge.Merge(patNumFrom,patNumInto,listPatFieldsFromMerged,guidAttempt).FilesNotMoved;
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
			FormOpenDental.S_HandleRefreshedTasks(listSignals,listTasksPatient.Select(x => x.TaskNum).ToList(),listTasksPatient,new List<TaskNote>()
				,new List<UserOdPref>());
			#endregion
			//The API moves the files of an image folder; a file it could not copy keeps its document on the merged chart.
			if(countFilesNotMoved==null && PrefC.AtoZfolderUsed!=DataStorageType.InDatabase) {//from a server that does not say it
				countFilesNotMoved=Documents.GetAllWithPat(patNumFrom).Length;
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
				GlobalFormOpenDental.PatientSelected(Patients.GetPat(patNumInto),true);
			}
			//This will cause CheckUIState() to disabled the merge button until the user selects a new _patFrom.
			_patientFrom=null;
			CheckUIState();
			MsgBox.Show(this,"Patients merged successfully.");
		}

	}
}