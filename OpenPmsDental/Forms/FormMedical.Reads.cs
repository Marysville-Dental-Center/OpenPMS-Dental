// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 1): Medical filled from one answer of the OpenPMS API, getMedicalHistory, or from the database as before. The check boxes and a change of the window's size
// then only draw again. What is typed and not saved stays when a later answer comes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using Allergy=OpenPmsDentalBusiness.Allergy;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDental {
	public partial class FormMedical {
		///<summary>Null: read from the database.</summary>
		private CoveredWindowReads<MedicalHistoryQuestion,MedicalHistoryData>? _windowReads;
		///<summary>What the window shows. Null: from the database, or it has not come yet.</summary>
		private MedicalHistoryData? _medicalHistoryData;
		private Patient? _patientWhole;
		///<summary>What the user is shown of rules and references: read once for the window, not for each row of its lists. Through the API it is read with the answer, off the window's thread.</summary>
		private readonly Lazy<CDSPermission> _lazyCDSPermission=new Lazy<CDSPermission>(() => CDSPermissions.GetForUser(Security.CurUser.UserNum));

		///<summary>The window is open and shows nothing yet.</summary>
		private bool IsReadsWaiting => _windowReads!=null && _medicalHistoryData==null;

		#region Opening
		///<summary>False: not read this way. Else the rest of Load is done when the answer is there.</summary>
		private bool Reads_Open() {
			if(!ApiRouting.IsReadInThisBuild(ApiArea.Clinical)) {
				return false;
			}
			_windowReads=new CoveredWindowReads<MedicalHistoryQuestion,MedicalHistoryData>(this,PanelClient,LayoutManager,"Medical",new CoveredWindowTexts(Lan.g(this,"Loading..."),
				Lan.g(this,"The medical history cannot be shown now."),Lan.g(this,"Open PMS keeps trying. The medical history shows here as soon as there is an answer."),Lan.g(this,"The patient has been deleted.")),
				(x,y) => {
					_=_lazyCDSPermission.Value;
					return new MedicalHistoryData(x,y);
				},Reads_Fill,Reads_Take);
			_windowReads.Ask(new MedicalHistoryQuestion(_patient.PatNum,PrefC.GetBool(PrefName.ShowFeatureEhr)));
			return true;
		}

		private void Reads_Fill(MedicalHistoryData medicalHistoryData) {
			_medicalHistoryData=medicalHistoryData;
			SetStored(medicalHistoryData);
			LoadHistory();
			ShowHealthWaiting();
		}

		///<summary>What Save compares with.</summary>
		private void SetStored(MedicalHistoryData medicalHistoryData) {
			foreach(Patient patient in new[] { _patient,_patOld }.Where(x => x!=null)) {
				patient.Premed=medicalHistoryData.Premed;
				patient.MedUrgNote=medicalHistoryData.MedUrgNote;
				patient.SmokingSnoMed=medicalHistoryData.SmokingSnoMed;
			}
			_patientNote.Medical=medicalHistoryData.NoteMedical;
			_patientNote.MedicalComp=medicalHistoryData.NoteMedicalComp;
			_patientNote.Service=medicalHistoryData.NoteService;
		}
		#endregion Opening

		#region Later answers
		private void Reads_Take(MedicalHistoryData medicalHistoryData) {
			MedicalHistoryData medicalHistoryDataBefore=_medicalHistoryData!;
			bool isSmokingAsStored=comboSmokeStatus.SelectedIndex>=0
				&& SmokingStatusBox.GetSmokingSnoMed(comboSmokeStatus.SelectedIndex,_patient.SmokingSnoMed)==SmokingStatusBox.GetSmokingSnoMed(-1,_patient.SmokingSnoMed);
			_medicalHistoryData=medicalHistoryData;
			string medUrgNote=TakeText(textMedUrgNote,_patOld.MedUrgNote,medicalHistoryData.MedUrgNote);
			string medical=TakeText(textMedical,_patientNote.Medical,medicalHistoryData.NoteMedical);
			string medicalComp=TakeText(textMedicalComp,_patientNote.MedicalComp,medicalHistoryData.NoteMedicalComp);
			string service=TakeText(textService,_patientNote.Service,medicalHistoryData.NoteService);
			SetStored(medicalHistoryData);
			_patient.MedUrgNote=medUrgNote;
			_patOld.MedUrgNote=medUrgNote;
			_patientNote.Medical=medical;
			_patientNote.MedicalComp=medicalComp;
			_patientNote.Service=service;
			if(checkPremed.Checked==medicalHistoryDataBefore.Premed) {
				checkPremed.Checked=medicalHistoryData.Premed;
			}
			if(isSmokingAsStored) {
				SelectSmokingStatus();
			}
			TakeDocumentedToday(medicalHistoryDataBefore);
			if(!medicalHistoryData.IsSame(medicalHistoryDataBefore,nameof(MedicalHistory.Medications))) {
				DrawAgain(gridMeds,() => _listMedicationPats,x => x.MedicationPatNum,() => FillMeds());
			}
			if(!medicalHistoryData.IsSame(medicalHistoryDataBefore,nameof(MedicalHistory.Problems))) {
				DrawAgain(gridDiseases,() => _listDiseases,x => x.DiseaseNum,FillProblems);
			}
			if(!medicalHistoryData.IsSame(medicalHistoryDataBefore,nameof(MedicalHistory.Allergies))) {
				DrawAgain(gridAllergies,() => _listAllergies,x => x.AllergyNum,FillAllergies);
			}
			if(!medicalHistoryData.IsSame(medicalHistoryDataBefore,nameof(MedicalHistory.Vitalsigns))) {
				DrawAgain(gridVitalSigns,() => _listVitalSigns,x => x.VitalsignNum,FillVitalSigns);
			}
			if(!medicalHistoryData.IsSame(medicalHistoryDataBefore,nameof(MedicalHistory.HealthWaiting))) {
				ShowHealthWaiting();
			}
			if(medicalHistoryData.Tobacco==null) {
				return;
			}
			if(!medicalHistoryData.IsSame(medicalHistoryDataBefore,nameof(MedicalHistory.FamilyHealths))) {
				DrawAgain(gridFamilyHealth,() => _listFamilyHealths,x => x.FamilyHealthNum,FillFamilyHealth);
			}
			if(!medicalHistoryData.IsSame(medicalHistoryDataBefore,nameof(MedicalHistory.Tobacco),nameof(MedicalHistory.Medications))) {
				FillGridAssessments();
				FillGridInterventions();
			}
		}

		///<summary>What is typed stays, and with it the text that it began from: Save then finds what somebody else wrote meanwhile, and asks. Returns the text that the box begins from now.</summary>
		private static string TakeText(Control control,string textBegun,string text) {
			if(control.Text.Replace("\r","")!=textBegun.Replace("\r","")) {
				return textBegun;
			}
			if(text!=textBegun) {
				control.Text=text;
			}
			return text;
		}

		///<summary>The row selected stays so while it is there.</summary>
		private static void DrawAgain<T>(GridOD gridOD,Func<List<T>> funcGetRows,Func<T,long> funcGetKey,Action actionFill) {
			int idxSelected=gridOD.GetSelectedIndex();
			long key=idxSelected>=0 && idxSelected<funcGetRows().Count ? funcGetKey(funcGetRows()[idxSelected]) : 0;
			actionFill();
			idxSelected=key==0 ? -1 : funcGetRows().FindIndex(x => funcGetKey(x)==key);
			if(idxSelected>=0) {
				gridOD.SetSelected(idxSelected,true);
			}
		}

		///<summary>What was chosen for today stays.</summary>
		private void TakeDocumentedToday(MedicalHistoryData medicalHistoryDataBefore) {
			bool isYesBefore=medicalHistoryDataBefore.EhrMeasureEventNumToday>0;
			bool isAsStored=radioMedsDocumentedYes.Checked==isYesBefore && radioMedsDocumentedNo.Checked==(!isYesBefore && medicalHistoryDataBefore.EhrNotPerformedNumToday>0);
			_EhrMeasureEventNum=_medicalHistoryData!.EhrMeasureEventNumToday;
			_EhrNotPerfNum=_medicalHistoryData.EhrNotPerformedNumToday;
			if(isAsStored) {
				radioMedsDocumentedYes.Checked=_EhrMeasureEventNum>0;
				radioMedsDocumentedNo.Checked=_EhrMeasureEventNum==0 && _EhrNotPerfNum>0;
			}
		}

		///<summary>Around what changes a row: the answer of its save brings the window.</summary>
		private IDisposable? Reads_Saves() {
			return ApiSaveScope.For(_windowReads?.Saved);
		}

		///<summary>After a row's window. Through the API the list is drawn when the answer has it, which came with the save.</summary>
		private void ShowChanged(Action actionFill) {
			if(_windowReads!=null) {
				_windowReads.AskAgain(isAnew:false);
				return;
			}
			actionFill();
		}
		#endregion Later answers

		#region What the window shows, either way
		private List<MedicationPat> GetMedicationPats() {
			return _medicalHistoryData?.MakeMedicationPats(checkDiscontinued.Checked)??MedicationPats.Refresh(_patient.PatNum,checkDiscontinued.Checked);
		}

		private List<Disease> GetDiseases() {
			return _medicalHistoryData?.MakeDiseases(checkShowInactiveProblems.Checked)??Diseases.GetPatientDiseases(_patient.PatNum,checkShowInactiveProblems.Checked);
		}

		private List<Allergy> GetAllergies() {
			return _medicalHistoryData?.MakeAllergies(checkShowInactiveAllergies.Checked)??Allergies.GetAll(_patient.PatNum,checkShowInactiveAllergies.Checked);
		}

		///<summary>Of the allergies that the window lists. None through the API: the answer has the names.</summary>
		private List<AllergyDef> GetAllergyDefs() {
			return _medicalHistoryData!=null ? new List<AllergyDef>() : AllergyDefs.GetMultAllergyDefs(_listAllergies.ConvertAll(x => x.AllergyDefNum));
		}

		///<summary>Null when its definition is gone.</summary>
		private string? GetAllergyName(Allergy allergy,List<AllergyDef> listAllergyDefs) {
			return _medicalHistoryData!=null ? _medicalHistoryData.GetAllergyName(allergy.AllergyNum) : listAllergyDefs.Find(x => x.AllergyDefNum==allergy.AllergyDefNum)?.Description;
		}

		private List<Vitalsign> GetVitalsigns() {
			return _medicalHistoryData?.MakeVitalsigns()??Vitalsigns.Refresh(_patient.PatNum);
		}

		private List<FamilyHealth> GetFamilyHealths() {
			return _medicalHistoryData?.MakeFamilyHealths()??FamilyHealths.GetFamilyHealthForPat(_patient.PatNum);
		}

		///<summary>Whether current medications were documented today, or why not.</summary>
		private void ShowDocumentedToday() {
			if(_medicalHistoryData!=null) {
				_EhrMeasureEventNum=_medicalHistoryData.EhrMeasureEventNumToday;
				_EhrNotPerfNum=_medicalHistoryData.EhrNotPerformedNumToday;
			}
			else {
				(_ehrMeasureEventMedsDocumented,_EhrNotPerfNum)=MedicalHistoryDirect.GetDocumentedToday(_patient.PatNum);
				_EhrMeasureEventNum=_ehrMeasureEventMedsDocumented?.EhrMeasureEventNum??0;
			}
			if(_EhrMeasureEventNum>0) {
				radioMedsDocumentedYes.Checked=true;
			}
			else if(_EhrNotPerfNum>0) {
				radioMedsDocumentedNo.Checked=true;
			}
		}

		///<summary>For the reference window, which shows the birth date: the answer for a module or a list can have it masked.</summary>
		private Patient GetPatientWhole() {
			if(_windowReads==null) {
				return _patient;
			}
			_patientWhole??=Patients.GetPat(_patient.PatNum);
			return _patientWhole??_patient;
		}
		#endregion What the window shows, either way

		#region Tobacco use, either way
		private void SelectSmokingStatus() {
			SmokingStatusBox.SelectStored(comboSmokeStatus,_patient.SmokingSnoMed,x => _medicalHistoryData==null ? Snomeds.GetByCode(x)?.Description : _medicalHistoryData.Tobacco!.DictSmokingStatuses.GetValueOrDefault(x));
		}

		///<summary>The codes to choose from, and the names of the smoking statuses.</summary>
		private MedicalTobacco GetTobaccoCodes() {
			return _medicalHistoryData!=null ? _medicalHistoryData.Tobacco! : MedicalHistoryDirect.GetTobaccoCodes();
		}

		private List<CodedRow<EhrMeasureEvent>> GetAssessments() {
			if(_medicalHistoryData!=null) {
				return _medicalHistoryData.Tobacco!.ListAssessments.ConvertAll(x => new CodedRow<EhrMeasureEvent>(x.Row.Copy(),x.Name,x.NameResult));
			}
			return MedicalHistoryDirect.GetAssessments(_patient.PatNum);
		}

		private List<CodedRow<Intervention>> GetInterventions() {
			if(_medicalHistoryData!=null) {
				return _medicalHistoryData.Tobacco!.ListInterventions.ConvertAll(x => new CodedRow<Intervention>(x.Row.Copy(),x.Name));
			}
			return MedicalHistoryDirect.GetInterventions(_patient.PatNum);
		}

		///<summary>The patient's medications to stop, also those that were ended.</summary>
		private List<CodedRow<MedicationPat>> GetCessationMedicationPats() {
			if(_medicalHistoryData!=null) {
				return _medicalHistoryData.Tobacco!.ListMedicationPats.ConvertAll(x => new CodedRow<MedicationPat>(x.Row.Clone(),x.Name));
			}
			return MedicalHistoryDirect.GetCessationMedicationPats(_patient.PatNum);
		}
		#endregion Tobacco use, either way
	}
}
