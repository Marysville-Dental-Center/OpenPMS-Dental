// READS-FORMS (docs/port-notes/READS-FORMS.md, section 9): what the patient's records say of what a filled form can say, for the window that imports it: from the database as before, or from one answer (getPatientFormImport).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbAllergyDef=OpenPmsDentalBusiness.AllergyDef;
using DbCarrier=OpenPmsDentalBusiness.Carrier;
using DbEForm=OpenPmsDentalBusiness.EForm;
using DbEmployer=OpenPmsDentalBusiness.Employer;
using DbFamily=OpenPmsDentalBusiness.Family;
using DbInsPending=OpenPmsDentalBusiness.InsPending;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbPatField=OpenPmsDentalBusiness.PatField;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatientNote=OpenPmsDentalBusiness.PatientNote;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;
using DbReferral=OpenPmsDentalBusiness.Referral;
using DbVitalsign=OpenPmsDentalBusiness.Vitalsign;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>A scan of one side of an insurance card, and what was read from it.</summary>
	public sealed class FormImportCard {
		public EnumOcrCaptureType ImageCaptureType { get; }
		public Bitmap? Picture { get; }
		///<summary>Null: nothing was read.</summary>
		public OcrInsScanResponse? Read { get; }

		public FormImportCard(EnumOcrCaptureType enumOcrCaptureType,Bitmap? picture,OcrInsScanResponse? ocrInsScanResponse) {
			ImageCaptureType=enumOcrCaptureType;
			Picture=picture;
			Read=ocrInsScanResponse;
		}
	}

	///<summary>As it was when the window opened.</summary>
	public sealed class FormImportRecords {
		public static bool IsOn => ApiRouting.IsReadInThisBuild(ApiArea.Patients);

		///<summary>Of the API's answer it has only what a form can change, and its status.</summary>
		public DbPatient Patient { get; private set; }=null!;
		///<summary>Of the API's answer it has only the emergency contact.</summary>
		public DbPatientNote PatientNote { get; private set; }=null!;
		///<summary>Of the API's answer the others have only their names and statuses.</summary>
		public DbFamily Family { get; private set; }=null!;
		public bool IsAddressSameForFamily { get; private set; }
		///<summary>Whether the form has another birth date than the stored one; null: not told, and then the two are compared here.</summary>
		public bool? BirthdateDiffers { get; private set; }
		public bool? SSNDiffers { get; private set; }
		public List<DbPatPlan> ListPatPlans { get; private set; }=new List<DbPatPlan>();
		public List<DbInsSub> ListInsSubs { get; private set; }=new List<DbInsSub>();
		public List<DbInsPlan> ListInsPlans { get; private set; }=new List<DbInsPlan>();
		public List<FormImportCard> ListCards { get; private set; }=new List<FormImportCard>();
		///<summary>Null: read from the database, and what follows is read when a form asks for it.</summary>
		private PatientFormImportWindow? _patientFormImportWindow;
		private List<DbInsPending> _listInsPendings=new List<DbInsPending>();
		private List<Allergy>? _listAllergies;
		private List<DbAllergyDef>? _listAllergyDefs;
		private List<Disease>? _listDiseases;
		private List<MedicationPat>? _listMedicationPats;
		///<summary>The problems under "Other" whose note is the staff's. Null: asked when needed.</summary>
		private HashSet<long>? _hashSetNotesOfStaff;

		private FormImportRecords() {
		}

		///<summary>funcCard: the scan with its picture. Its answer is null for one that is no side of a card.</summary>
		public static FormImportRecords FromDatabase(long patNum,Func<OpenPmsDentalBusiness.Document,FormImportCard?> funcCard) {
			DbPatient patient=Patients.GetPat(patNum);
			FormImportRecords formImportRecords=new FormImportRecords { Patient=patient,PatientNote=PatientNotes.Refresh(patNum,patient.Guarantor) };
			formImportRecords.ListCards=Documents.GetOcrDocumentsForPat(patNum).GroupBy(x => x.ImageCaptureType).Select(x => funcCard(x.First())).OfType<FormImportCard>().ToList();//the newest of each side
			formImportRecords.Family=Patients.GetFamily(patNum);
			formImportRecords.IsAddressSameForFamily=formImportRecords.Family.ListPats.All(x => patient.HmPhone==x.HmPhone && patient.Address==x.Address && patient.Address2==x.Address2 && patient.City==x.City
				&& patient.State==x.State && patient.Zip==x.Zip);
			formImportRecords.ListPatPlans=PatPlans.Refresh(patNum);
			formImportRecords.ListInsSubs=InsSubs.RefreshForFam(formImportRecords.Family);
			formImportRecords.ListInsPlans=InsPlans.RefreshForSubList(formImportRecords.ListInsSubs);
			return formImportRecords;
		}

		///<summary>One of the two numbers is 0. Waits for the answers; throws ApiException.</summary>
		///<param name="isHealth">The form has allergies, medications or problems.</param>
		public static FormImportRecords Read(long patNum,long sheetNum,long eFormNum,bool isHealth) {
			string operationId=ApiOperations.GetPatientFormImport.OperationId;
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetPatientFormImport) { PathValues=SetupListCalls.Path("PatNum",patNum),
				Query=new[] { new KeyValuePair<string,string>(sheetNum==0 ? "EFormNum" : "SheetNum",(sheetNum==0 ? eFormNum : sheetNum).ToString(System.Globalization.CultureInfo.InvariantCulture)) } }).Value!;
			PatientFormImportWindow patientFormImportWindow=FamilyAnswers.ReadPart<PatientFormImportWindow>(jsonObject,operationId,"the answer");
			FormImportRecords formImportRecords=new FormImportRecords { _patientFormImportWindow=patientFormImportWindow,Patient=ReadPatient(patNum,jsonObject,operationId),
				PatientNote=new DbPatientNote { PatNum=patNum,ICEName=patientFormImportWindow.Note.ICEName,ICEPhone=patientFormImportWindow.Note.ICEPhone },
				IsAddressSameForFamily=patientFormImportWindow.IsAddressSameForFamily,BirthdateDiffers=patientFormImportWindow.BirthdateDiffers,SSNDiffers=patientFormImportWindow.SSNDiffers,
				_listInsPendings=FamilyAnswers.ReadRows<DbInsPending>(jsonObject["InsPendings"],operationId) };
			formImportRecords.Family=new DbFamily(patientFormImportWindow.Members.Select(x => x.PatNum==patNum ? formImportRecords.Patient : new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,
				MiddleI=x.MiddleI,Preferred=x.Preferred,PatStatus=ToEnum<PatientStatus>(x.PatStatus) }).ToList());
			formImportRecords.Family.SetPatientsOther(patientFormImportWindow.OtherPatients.Select(x => new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred }).ToList());
			foreach(PatientFormImportWindowCoveragesItem coverage in patientFormImportWindow.Coverages) {
				formImportRecords.ListPatPlans.Add(new DbPatPlan { PatPlanNum=coverage.PatPlanNum,PatNum=patNum,InsSubNum=coverage.InsSubNum??0,Ordinal=(byte)coverage.Ordinal,
					Relationship=ToEnum<Relat>(coverage.Relationship) });
				formImportRecords.ListInsSubs.Add(new DbInsSub { InsSubNum=coverage.InsSubNum??0,PlanNum=coverage.PlanNum??0,Subscriber=coverage.Subscriber??0,SubscriberID=coverage.SubscriberID });
				if(coverage.PlanNum!=null) {
					formImportRecords.ListInsPlans.Add(new DbInsPlan { PlanNum=coverage.PlanNum.Value,GroupName=coverage.GroupName,GroupNum=coverage.GroupNum,CarrierNum=coverage.CarrierNum??0,
						EmployerNum=coverage.EmployerNum??0 });
				}
			}
			formImportRecords.ListCards=patientFormImportWindow.InsuranceCards.Select(x => new FormImportCard(ToEnum<EnumOcrCaptureType>(x.ImageCaptureType),TryGetPicture(x.DocNum,patNum),ToOcr(x.Read))).ToList();
			if(isHealth) {
				formImportRecords._listAllergies=patientFormImportWindow.Allergies.ConvertAll(x => new Allergy { AllergyNum=x.AllergyNum,PatNum=patNum,AllergyDefNum=x.AllergyDefNum??0,Reaction=x.Reaction,
					StatusIsActive=x.IsActive,DateTStamp=ToChanged(x.DateTStamp,nameof(patientFormImportWindow.Allergies)) });
				formImportRecords._listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);//the practice's list, which the names on the form are looked up in
				formImportRecords._listDiseases=patientFormImportWindow.Problems.ConvertAll(x => new Disease { DiseaseNum=x.DiseaseNum,PatNum=patNum,DiseaseDefNum=x.DiseaseDefNum??0,PatNote=x.PatNote,
					ProbStatus=ToEnum<ProblemStatus>(x.ProbStatus),DateTStamp=ToChanged(x.DateTStamp,nameof(patientFormImportWindow.Problems)) });
				formImportRecords._listMedicationPats=patientFormImportWindow.Medications.ConvertAll(x => new MedicationPat { MedicationPatNum=x.MedicationPatNum,PatNum=patNum,MedicationNum=x.MedicationNum??0,
					MedDescript=x.MedName,PatNote=x.PatNote,RxCui=x.RxCui??0,DateStart=x.DateStart?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,DateStop=x.DateStop?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
					DateTStamp=ToChanged(x.DateTStamp,nameof(patientFormImportWindow.Medications)) });
				if(eFormNum>0) {//only there the window says what the patient took off
					PatientsOwnWords patientsOwnWords=new PatientsOwnWords(patNum);
					formImportRecords._hashSetNotesOfStaff=formImportRecords._listDiseases.Where(x => x.ProbStatus==ProblemStatus.Active && OtherEntryConverts.IsOtherProblem(x) && !patientsOwnWords.IsProblem(x.PatNote))
						.Select(x => x.DiseaseNum).ToHashSet();
				}
			}
			return formImportRecords;
		}

		///<summary>When the entry was changed last: whether an eForm had shown it goes by that (HealthImportMatch.WasShown), so an answer without it is none.</summary>
		private static DateTime ToChanged(DateTimeOffset? dateTimeOffset,string part) {
			return dateTimeOffset==null ? throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetPatientFormImport.OperationId,part) : PracticeClock.FromApi(dateTimeOffset);
		}

		private static DbPatient ReadPatient(long patNum,JsonObject jsonObject,string operationId) {
			JsonObject jsonObjectPatient=jsonObject["Patient"] as JsonObject??throw ApiRowValues.MakeInvalidAnswer(operationId,"Patient");
			DbPatient patient=new DbPatient { PatNum=patNum };
			ApiRowValues.Fill(patient,jsonObjectPatient,operationId,nameof(DbPatient.PatStatus),nameof(DbPatient.LName),nameof(DbPatient.FName),nameof(DbPatient.MiddleI),nameof(DbPatient.Preferred),
				nameof(DbPatient.Gender),nameof(DbPatient.Position),nameof(DbPatient.SSN),nameof(DbPatient.WkPhone),nameof(DbPatient.WirelessPhone),nameof(DbPatient.Email),nameof(DbPatient.PreferContactMethod),
				nameof(DbPatient.PreferConfirmMethod),nameof(DbPatient.PreferRecallMethod),nameof(DbPatient.StudentStatus),nameof(DbPatient.Address),nameof(DbPatient.Address2),nameof(DbPatient.City),
				nameof(DbPatient.State),nameof(DbPatient.Zip),nameof(DbPatient.HmPhone));
			if(jsonObjectPatient.ContainsKey(nameof(DbPatient.Birthdate))) {
				ApiRowValues.Fill(patient,jsonObjectPatient,operationId,nameof(DbPatient.Birthdate));
			}
			else {
				patient.AddColumnNotKnown(nameof(DbPatient.Birthdate));
			}
			return patient;
		}

		private static TEnum ToEnum<TEnum>(string name) where TEnum:struct,Enum {
			return Enum.TryParse(name,out TEnum value) && Enum.IsDefined(value) ? value : default;
		}

		private static Bitmap? TryGetPicture(long docNum,long patNum) {
			try {
				return ImageFiles.GetBitmapOfDocument(docNum,patNum,isForScreen:true);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Form import: the scan of an insurance card, document "+docNum+", could not be shown: "+ex.GetType().Name);
				return null;
			}
		}

		private static OcrInsScanResponse? ToOcr(PatientFormImportWindowInsuranceCardsItemRead? read) {
			if(read==null) {
				return null;
			}
			OcrInsScanResponse ocrInsScanResponse=MakeBlankOcr();
			ocrInsScanResponse.Member.Name=read.SubscriberName;
			ocrInsScanResponse.Member.Employer=read.EmployerName;
			ocrInsScanResponse.IdNumber.Number=read.SubscriberID;//with its prefix
			ocrInsScanResponse.Insurer=read.CarrierName;
			ocrInsScanResponse.Payer.PhoneNumber=read.CarrierPhone;
			ocrInsScanResponse.GroupNumber=read.GroupNum;
			return ocrInsScanResponse;
		}

		///<summary>What stands for a card that is not there, or that cannot be shown.</summary>
		public static OcrInsScanResponse MakeBlankOcr() {
			return new OcrInsScanResponse { Member=new Member(),Dependents=new Dependent[0],IdNumber=new IdNumber(),PrescriptionInfo=new PrescriptionInfo(),Copays=new Copay[0],Payer=new Payer(),
				Plan=new OpenPmsDentalBusiness.Plan() };
		}

		private PatientFormImportWindowCoveragesItem? FindCoverage(DbInsPlan insPlan) {
			return _patientFormImportWindow?.Coverages.Find(x => x.PlanNum==insPlan.PlanNum);
		}

		public DbCarrier GetCarrier(DbInsPlan insPlan) {
			return FindCoverage(insPlan) is PatientFormImportWindowCoveragesItem coverage ? new DbCarrier { CarrierNum=insPlan.CarrierNum,CarrierName=coverage.CarrierName,Phone=coverage.CarrierPhone }
				: Carriers.GetCarrier(insPlan.CarrierNum);
		}

		public DbEmployer GetEmployer(DbInsPlan insPlan) {
			return FindCoverage(insPlan) is PatientFormImportWindowCoveragesItem coverage ? new DbEmployer { EmployerNum=insPlan.EmployerNum,EmpName=coverage.EmployerName }
				: Employers.GetEmployer(insPlan.EmployerNum);
		}

		///<summary>Who referred the patient; null for nobody.</summary>
		public DbReferral? GetReferral() {
			if(_patientFormImportWindow==null) {
				return Referrals.GetReferralForPat(Patient.PatNum);
			}
			return _patientFormImportWindow.ReferredFrom!=null && Referrals.TryGetReferral(_patientFormImportWindow.ReferredFrom.ReferralNum,out DbReferral referral) ? referral : null;
		}

		public List<DbInsPending> GetInsPendings() {
			return _patientFormImportWindow==null ? InsPendings.GetForPat(Patient.PatNum) : _listInsPendings;
		}

		public List<EFormPatFieldImport> GetPatFieldImports(DbEForm eForm) {
			if(_patientFormImportWindow==null) {
				return EFormPatFields.GetImports(eForm);
			}
			return EFormPatFields.GetImports(eForm,PatFieldDefs.GetDeepCopy(),PatFieldPickItems.GetDeepCopy(),_patientFormImportWindow.PatFields.Select(x => new DbPatField { PatFieldNum=x.PatFieldNum,
				PatNum=Patient.PatNum,FieldName=x.FieldName,FieldValue=x.FieldValue }).ToList());
		}

		///<summary>The newest; null for none.</summary>
		public DbVitalsign? GetVitalsign() {
			if(_patientFormImportWindow==null) {
				return Vitalsigns.GetMostRecent(Patient.PatNum);
			}
			PatientFormImportWindowVitalsign? vitalsign=_patientFormImportWindow.Vitalsign;
			return vitalsign==null ? null : new DbVitalsign { VitalsignNum=vitalsign.VitalsignNum,PatNum=Patient.PatNum,DateTaken=vitalsign.DateTaken?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
				Height=(float)(vitalsign.Height??0),Weight=(float)(vitalsign.Weight??0),BpSystolic=vitalsign.BpSystolic??0,BpDiastolic=vitalsign.BpDiastolic??0,Pulse=vitalsign.Pulse??0 };
		}

		public List<Allergy> GetAllergies(bool showInactive) {
			return _listAllergies==null ? Allergies.GetAll(Patient.PatNum,showInactive) : _listAllergies.FindAll(x => showInactive || x.StatusIsActive);
		}

		///<summary>All of them, the hidden ones too.</summary>
		public List<DbAllergyDef> GetAllergyDefs() {
			return _listAllergyDefs??AllergyDefs.GetAll(includeHidden:true);
		}

		///<summary>As AllergyDefs.GetForName, also a hidden one.</summary>
		public DbAllergyDef? GetAllergyDefForName(string name) {
			if(_listAllergyDefs==null) {
				return AllergyDefs.GetForName(name);
			}
			return string.IsNullOrWhiteSpace(name) ? null : _listAllergyDefs.Where(x => DatabaseText.IsSame(x.Description,name.Trim())).OrderBy(x => x.IsHidden).ThenBy(x => x.AllergyDefNum).FirstOrDefault();
		}

		public List<Disease> GetDiseases(bool showActiveOnly) {
			return _listDiseases==null ? Diseases.Refresh(Patient.PatNum,showActiveOnly) : _listDiseases.FindAll(x => !showActiveOnly || x.ProbStatus==ProblemStatus.Active);
		}

		///<summary>Whether an eForm shows the patient this problem under "Other": not one with a note of the staff (EFormFiller).</summary>
		public bool IsShownToPatient(Disease disease) {
			return _hashSetNotesOfStaff==null ? new PatientsOwnWords(Patient.PatNum).IsProblem(disease.PatNote) : !_hashSetNotesOfStaff.Contains(disease.DiseaseNum);
		}

		public List<MedicationPat> GetMedicationPats(bool includeDiscontinued) {
			return _listMedicationPats==null ? MedicationPats.Refresh(Patient.PatNum,includeDiscontinued) : _listMedicationPats.FindAll(x => includeDiscontinued || MedicationPats.IsMedActive(x));
		}
	}
}
