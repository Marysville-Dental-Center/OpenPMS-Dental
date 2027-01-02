// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 1): everything the window Medical shows of a patient from getMedicalHistory, in one answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>The question for a patient's medical history. Two are equal when they ask the same.</summary>
	public sealed class MedicalHistoryQuestion:IApiScreenAsked,IEquatable<MedicalHistoryQuestion> {
		public long PatNum { get; }
		///<summary>With the family's health and the use of tobacco, for the preference ShowFeatureEhr.</summary>
		public bool IsEhr { get; }

		public MedicalHistoryQuestion(long patNum,bool isEhr) {
			PatNum=patNum;
			IsEhr=isEhr;
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetMedicalHistory) { PathValues=new Dictionary<string,long> { [nameof(PatNum)]=PatNum },
				Query=IsEhr ? new[] { KeyValuePair.Create("Parts","FamilyHealth,Tobacco") } : Array.Empty<KeyValuePair<string,string>>() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(IsEhr ? new[] { "Parts" } : Array.Empty<string>());
		}

		public bool Equals(MedicalHistoryQuestion? other) {
			return other!=null && PatNum==other.PatNum && IsEhr==other.IsEhr;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as MedicalHistoryQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(PatNum,IsEhr);
		}
	}

	///<summary>What the tab Tobacco Use shows.</summary>
	public sealed class MedicalTobacco {
		public List<CodedRow<EhrMeasureEvent>> ListAssessments { get; set; }=new List<CodedRow<EhrMeasureEvent>>();
		public List<CodedRow<Intervention>> ListInterventions { get; set; }=new List<CodedRow<Intervention>>();
		public List<CodedRow<MedicationPat>> ListMedicationPats { get; set; }=new List<CodedRow<MedicationPat>>();
		///<summary>By SNOMED CT code; the patient's own too when it is none of the eight.</summary>
		public Dictionary<string,string?> DictSmokingStatuses { get; set; }=new Dictionary<string,string?>();
		public List<EhrCode> ListCodesAssessment { get; set; }=new List<EhrCode>();
		public List<EhrCode> ListCodesUser { get; set; }=new List<EhrCode>();
		public List<EhrCode> ListCodesNonUser { get; set; }=new List<EhrCode>();
		public List<EhrCode> ListCodesStatusUsed { get; set; }=new List<EhrCode>();
		public List<EhrCode> ListCodesCounseling { get; set; }=new List<EhrCode>();
		public List<EhrCode> ListCodesMedication { get; set; }=new List<EhrCode>();
		public List<EhrCode> ListCodesInterventionUsed { get; set; }=new List<EhrCode>();
	}

	///<summary>An answer, made into the program's rows off the window's thread. What it gives are copies: the windows of a row change it before they save it.</summary>
	public sealed class MedicalHistoryData {
		private static readonly string _operationId=ApiOperations.GetMedicalHistory.OperationId;
		private readonly JsonObject _jsonObject;
		private readonly MedicalHistory _medicalHistory;
		private readonly List<MedicationPat> _listMedicationPats;
		private readonly List<Disease> _listDiseases;
		private readonly List<Allergy> _listAllergies;
		private readonly List<Vitalsign> _listVitalsigns;
		private readonly List<FamilyHealth> _listFamilyHealths;
		private readonly PatientNote _patientNote;
		public MedicalHistoryQuestion Question { get; }
		///<summary>Null when it was not asked for.</summary>
		public MedicalTobacco? Tobacco { get; }

		///<summary>Throws ApiException when a part is missing or cannot be read.</summary>
		public MedicalHistoryData(MedicalHistoryQuestion medicalHistoryQuestion,JsonObject jsonObject) {
			Question=medicalHistoryQuestion;
			_jsonObject=jsonObject;
			try {
				_medicalHistory=jsonObject.Deserialize<MedicalHistory>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
			if(medicalHistoryQuestion.IsEhr && (_medicalHistory.FamilyHealths==null || _medicalHistory.Tobacco==null)) {//missing is not empty
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"Parts");
			}
			_patientNote=ReadRow<PatientNote>(jsonObject[nameof(MedicalHistory.PatientNote)]);
			_listMedicationPats=ReadRows<MedicationPat>(jsonObject[nameof(MedicalHistory.Medications)]);
			_listDiseases=ReadRows<Disease>(jsonObject[nameof(MedicalHistory.Problems)]);
			_listAllergies=ReadRows<Allergy>(jsonObject[nameof(MedicalHistory.Allergies)]);
			_listVitalsigns=ReadRows<Vitalsign>(jsonObject[nameof(MedicalHistory.Vitalsigns)]);
			_listFamilyHealths=medicalHistoryQuestion.IsEhr ? ReadRows<FamilyHealth>(jsonObject[nameof(MedicalHistory.FamilyHealths)]) : new List<FamilyHealth>();
			Tobacco=medicalHistoryQuestion.IsEhr ? MakeTobacco(_medicalHistory.Tobacco!,jsonObject[nameof(MedicalHistory.Tobacco)]!) : null;
		}

		private static T ReadRow<T>(JsonNode? jsonNode) where T:TableBase {
			return (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),(jsonNode as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row"),_operationId);
		}

		private static List<T> ReadRows<T>(JsonNode? jsonNode) where T:TableBase {
			return ((jsonNode as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a list")).Select(ReadRow<T>).ToList();
		}

		private MedicalTobacco MakeTobacco(MedicalHistoryTobacco medicalHistoryTobacco,JsonNode jsonNode) {
			List<EhrCode> ToCodes(List<MedicalHistoryCode> listCodes) => listCodes.ConvertAll(x => new EhrCode { CodeValue=x.CodeValue,CodeSystem=x.CodeSystem,Description=x.Description });
			return new MedicalTobacco {
				ListAssessments=ReadRows<EhrMeasureEvent>(jsonNode[nameof(MedicalHistoryTobacco.Assessments)])
					.Select((x,i) => new CodedRow<EhrMeasureEvent>(x,medicalHistoryTobacco.Assessments[i].EventDescription,medicalHistoryTobacco.Assessments[i].ResultDescription)).ToList(),
				ListInterventions=ReadRows<Intervention>(jsonNode[nameof(MedicalHistoryTobacco.Interventions)])
					.Select((x,i) => new CodedRow<Intervention>(x,medicalHistoryTobacco.Interventions[i].CodeDescription)).ToList(),
				ListMedicationPats=medicalHistoryTobacco.CessationMedications.ConvertAll(x => new CodedRow<MedicationPat>(
					_listMedicationPats.Find(y => y.MedicationPatNum==x.MedicationPatNum)??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(MedicalHistoryTobacco.CessationMedications)),x.CodeDescription)),
				DictSmokingStatuses=medicalHistoryTobacco.SmokingStatuses.GroupBy(x => x.SnomedCode).ToDictionary(x => x.Key,x => x.First().Description),
				ListCodesAssessment=ToCodes(medicalHistoryTobacco.AssessmentCodes),ListCodesUser=ToCodes(medicalHistoryTobacco.UserCodes),ListCodesNonUser=ToCodes(medicalHistoryTobacco.NonUserCodes),
				ListCodesStatusUsed=ToCodes(medicalHistoryTobacco.UsedStatusCodes),ListCodesCounseling=ToCodes(medicalHistoryTobacco.CounselingCodes),ListCodesMedication=ToCodes(medicalHistoryTobacco.MedicationCodes),
				ListCodesInterventionUsed=ToCodes(medicalHistoryTobacco.UsedInterventionCodes) };
		}

		public bool Premed => _medicalHistory.Patient.Premed;
		public string MedUrgNote => _medicalHistory.Patient.MedUrgNote;
		public string SmokingSnoMed => _medicalHistory.Patient.SmokingSnoMed;
		public string NoteMedical => _patientNote.Medical??"";
		public string NoteMedicalComp => _patientNote.MedicalComp??"";
		public string NoteService => _patientNote.Service??"";
		///<summary>Today's event for current medications documented; 0 for none.</summary>
		public long EhrMeasureEventNumToday => _medicalHistory.DocumentedToday.EhrMeasureEventNum??0;
		///<summary>Today's reason why they were not; 0 for none.</summary>
		public long EhrNotPerformedNumToday => _medicalHistory.DocumentedToday.EhrNotPerformedNum??0;

		public List<MedicationPat> MakeMedicationPats(bool includeDiscontinued) => _listMedicationPats.Where(x => includeDiscontinued || MedicationPats.IsMedActive(x)).Select(x => x.Clone()).ToList();

		///<summary>Without the inactive ones: active and resolved.</summary>
		public List<Disease> MakeDiseases(bool includeInactive) => _listDiseases.Where(x => includeInactive || x.ProbStatus==ProblemStatus.Active || x.ProbStatus==ProblemStatus.Resolved).Select(x => x.Copy()).ToList();

		public List<Allergy> MakeAllergies(bool includeInactive) => _listAllergies.Where(x => includeInactive || x.StatusIsActive).Select(x => x.Copy()).ToList();

		public List<Vitalsign> MakeVitalsigns() => _listVitalsigns.ConvertAll(x => x.Copy());

		public List<FamilyHealth> MakeFamilyHealths() => _listFamilyHealths.ConvertAll(x => x.Clone());

		///<summary>What the patient's eForms say and somebody still has to look at.</summary>
		public List<HealthWaitingLine> GetHealthWaiting(HealthWaitingKind healthWaitingKind) => HealthWaitingLines.Get(_medicalHistory.HealthWaiting,healthWaitingKind);

		///<summary>Null when the definition is gone.</summary>
		public string? GetAllergyName(long allergyNum) => _medicalHistory.Allergies.Find(x => x.AllergyNum==allergyNum)?.Description;

		///<summary>Whether the lists of these names are as in an answer before: then their grids are not drawn again.</summary>
		public bool IsSame(MedicalHistoryData medicalHistoryDataBefore,params string[] arrayNames) {
			return arrayNames.All(x => JsonNode.DeepEquals(_jsonObject[x],medicalHistoryDataBefore._jsonObject[x]));
		}
	}
}
