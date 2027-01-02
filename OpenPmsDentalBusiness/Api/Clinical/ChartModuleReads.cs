// READS-CHART (docs/specs/api-reads.md, section 15; docs/port-notes/READS-CHART.md, section 1): everything the Chart module shows of a patient from getChartModule, in one answer. The answer has facts; here
// they are made into the lists of PatientData, so that the module draws the same either way, and into what the module else asked the database for one by one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.Scheduling;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>What an answer has beside the family. The names are the specification's.</summary>
	[Flags]
	public enum ChartModuleParts {
		None=0,
		ProgressNotes=1,
		ToothChart=2,
		PlannedAppts=4,
		Appointments=8,
		Ortho=16,
		OrthoChart=32,
		PatientNote=64,
		Insurance=128,
		Benefits=256,
		PatFields=512,
		PatRestrictions=1024,
		Referrals=2048,
		PayorType=4096,
		Discharge=8192,
		PopUps=16384,
		Specialty=32768,
		Tobacco=65536,
		BrokenAppts=131072,
		Allergies=262144,
		Problems=524288,
		Medications=1048576,
		TreatPlans=2097152,
		Images=4194304,
		Buttons=8388608,
		///<summary>Only of a server that has the feature (ImageShareCalls.IsServed).</summary>
		BeforeAndAfter=16777216,
	}

	///<summary>The question for one patient. Two are equal when they ask the same.</summary>
	public sealed class ChartModuleQuestion:IApiScreenAsked,IEquatable<ChartModuleQuestion> {
		public long PatNum { get; }
		public ChartModuleParts Parts { get; }
		///<summary>Deleted rows and every version of a note too.</summary>
		public bool IsAudit { get; }
		public bool IsSuperFamilyCommlogs { get; }

		public ChartModuleQuestion(long patNum,ChartModuleParts parts,bool isAudit=false,bool isSuperFamilyCommlogs=false) {
			PatNum=patNum;
			Parts=parts;
			IsAudit=isAudit;
			IsSuperFamilyCommlogs=isSuperFamilyCommlogs;
		}

		///<summary>What was asked of the same patient before stays in the question: a box or tab that hides something needs no answer, the module leaves those rows out itself. Deleted rows are the
		///exception, asked for exactly.</summary>
		public ChartModuleQuestion WithPartsOf(ChartModuleQuestion? chartModuleQuestionBefore) {
			if(chartModuleQuestionBefore==null || chartModuleQuestionBefore.PatNum!=PatNum) {
				return this;
			}
			return new ChartModuleQuestion(PatNum,Parts|chartModuleQuestionBefore.Parts,IsAudit,IsSuperFamilyCommlogs || chartModuleQuestionBefore.IsSuperFamilyCommlogs);
		}

		///<summary>What the module shows as the practice has set it up. The three parameters: what is open in the module.</summary>
		public static ChartModuleParts GetPartsShown(bool isTreatPlansShown,bool isOrthoChartShown,bool isImagesShown) {
			ChartModuleParts parts=ChartModuleParts.ProgressNotes|ChartModuleParts.ToothChart|ChartModuleParts.PlannedAppts|ChartModuleParts.Appointments|ChartModuleParts.Ortho
				|ChartModuleParts.PatientNote|ChartModuleParts.Insurance|ChartModuleParts.Benefits|ChartModuleParts.PopUps|ChartModuleParts.Buttons;
			if(isTreatPlansShown) {
				parts|=ChartModuleParts.TreatPlans;
			}
			if(isOrthoChartShown) {
				parts|=ChartModuleParts.OrthoChart;
			}
			if(isImagesShown) {
				parts|=ChartModuleParts.Images;
			}
			if(ImagesArea.ImageShareCalls.IsServed()) {
				parts|=ChartModuleParts.BeforeAndAfter;
			}
			foreach(DisplayField displayField in DisplayFields.GetForCategory(DisplayFieldCategory.ChartPatientInformation)) {
				parts|=displayField.InternalName switch {
					"Allergies" => ChartModuleParts.Allergies,
					"Broken Appts" => ChartModuleParts.BrokenAppts,
					"Discharge Date" => ChartModuleParts.Discharge,
					"Medications" => ChartModuleParts.Medications,
					"PatFields" => ChartModuleParts.PatFields,
					"Pat Restrictions" => ChartModuleParts.PatRestrictions,
					"Payor Types" => ChartModuleParts.PayorType,
					"Problems" => ChartModuleParts.Problems,
					"Referred From" => ChartModuleParts.Referrals,
					"Specialty" => ChartModuleParts.Specialty,
					"Tobacco Use" => ChartModuleParts.Tobacco,
					_ => ChartModuleParts.None,
				};
			}
			return parts;
		}

		public bool Has(ChartModuleParts chartModuleParts) {
			return (Parts & chartModuleParts)==chartModuleParts;
		}

		private static string GetPartsText(ChartModuleParts parts) {
			return string.Join(",",Enum.GetValues<ChartModuleParts>().Where(x => x!=ChartModuleParts.None && (parts & x)==x));
		}

		private List<KeyValuePair<string,string>> MakeQuery(ChartModuleParts parts) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { KeyValuePair.Create(nameof(Parts),GetPartsText(parts)) };
			if(IsAudit) {
				listQuery.Add(KeyValuePair.Create("Audit","true"));
			}
			if(IsSuperFamilyCommlogs) {
				listQuery.Add(KeyValuePair.Create("SuperFamilyCommlogs","true"));
			}
			return listQuery;
		}

		private ApiCall MakeCall(List<KeyValuePair<string,string>> listQuery) {
			return new ApiCall(ApiOperations.GetChartModule) { PathValues=new Dictionary<string,long> { [nameof(PatNum)]=PatNum },Query=listQuery.ToArray() };
		}

		public ApiCall MakeCall() {
			return MakeCall(MakeQuery(Parts));
		}

		///<summary>The older rows of the progress notes, before the day that an answer ends with (NotesNext). Never an opening of the record.</summary>
		public ApiCall MakeCallOlder(DateOnly dateNotesBefore) {
			List<KeyValuePair<string,string>> listQuery=MakeQuery(ChartModuleParts.ProgressNotes);
			listQuery.Add(KeyValuePair.Create("NotesBefore",dateNotesBefore.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)));
			ApiCall apiCall=MakeCall(listQuery);
			apiCall.IsBackground=true;
			return apiCall;
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(MakeQuery(Parts).Select(x => x.Key),funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:PatNum);
		}

		///<summary>Another box or tab of the same patient's chart is no second opening of the record.</summary>
		public bool IsSameOpening(IApiScreenAsked apiScreenAskedBefore) {
			return apiScreenAskedBefore is ChartModuleQuestion chartModuleQuestion && chartModuleQuestion.PatNum==PatNum;
		}

		public bool Equals(ChartModuleQuestion? other) {
			return other!=null && PatNum==other.PatNum && Parts==other.Parts && IsAudit==other.IsAudit && IsSuperFamilyCommlogs==other.IsSuperFamilyCommlogs;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ChartModuleQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(PatNum,Parts,IsAudit,IsSuperFamilyCommlogs);
		}
	}

	///<summary>A treatment plan with the procedures on it.</summary>
	public sealed class ChartTreatPlan {
		public TreatPlan TreatPlan { get; }
		public IReadOnlyList<TreatPlanAttach> ListTreatPlanAttaches { get; }

		public ChartTreatPlan(TreatPlan treatPlan,IReadOnlyList<TreatPlanAttach> listTreatPlanAttaches) {
			TreatPlan=treatPlan;
			ListTreatPlanAttaches=listTreatPlanAttaches;
		}
	}

	///<summary>An answer, made into the module's lists off the window's thread.</summary>
	public sealed class ChartModuleData {
		private static readonly string _operationId=ApiOperations.GetChartModule.OperationId;
		private readonly PatientData _patientData=new PatientData();
		private Dictionary<long,Patient> _dictNames;
		private readonly Dictionary<long,PatientMemberFacts> _dictMemberFacts;
		private readonly Dictionary<long,string?> _dictAllergyNames=new Dictionary<long,string?>();
		private readonly Dictionary<long,string> _dictTobaccoNames=new Dictionary<long,string>();
		private Dictionary<long,List<ChartModuleProcNote>> _dictProcNotes=new Dictionary<long,List<ChartModuleProcNote>>();
		private Dictionary<long,ChartRow> _dictSheetRows=new Dictionary<long,ChartRow>();
		public ChartModuleQuestion Question { get; }
		public IReadOnlyList<ChartRow> ListRows { get; private set; }
		///<summary>From this day on all rows are here; null when all are.</summary>
		public DateOnly? DateNotesNext { get; private set; }
		///<summary>What the menus ask of a row before they offer something: procedures, claims, payments and so on, with no more in them than those questions need. Never shown and never saved from.</summary>
		public PatientData Facts { get; }
		///<summary>To show when the patient is opened.</summary>
		public IReadOnlyList<Popup> ListPopups { get; }
		public IReadOnlyList<ProcButtonQuick> ListProcButtonQuicks { get; }
		///<summary>The active one first. Empty when they were not asked for.</summary>
		public IReadOnlyList<ChartTreatPlan> ListTreatPlans { get; }
		public int CountBroken { get; }
		public DateTime DateDischarge { get; }
		///<summary>"" for none.</summary>
		public string Specialty { get; }
		///<summary>What the Scheduling column says of a planned appointment, by its number; those without a release are not here.</summary>
		public IReadOnlyDictionary<long,string> DictReleaseTexts { get; }
		private readonly Dictionary<long,ChartModuleBeforeAndAfterItem> _dictBeforeAfters;
		///<summary>The subscriptions of the patient's coverage whose plan is gone: the coverage is not in the answer, and they are to be repaired.</summary>
		public IReadOnlyList<long> ListInsSubNumsToRepair { get; }
		///<summary>The documents, by number, that have a small picture that shows them as they look now.</summary>
		public IReadOnlySet<long> SetDocNumsWithSmallPicture { get; }
		///<summary>Another when the pictures' tab would show something else.</summary>
		public string ImagesKey { get; private set; }="";

		///<summary>Throws ApiException when a part that was asked for is missing or cannot be read.</summary>
		public ChartModuleData(ChartModuleQuestion chartModuleQuestion,JsonObject jsonObject) {
			Question=chartModuleQuestion;
			ChartModule chartModule=ReadFacts(jsonObject);
			CheckParts(chartModuleQuestion,jsonObject);
			long patNum=chartModuleQuestion.PatNum;
			_dictMemberFacts=chartModule.MemberFacts.ToDictionary(x => x.PatNum);
			_dictNames=ToNames(chartModule.OtherPatients);
			FillFamily(jsonObject);
			ListRows=ReadChartRows(chartModule.ProgressNotes,patNum);
			DateNotesNext=chartModule.NotesNext;
			_dictSheetRows=ToSheetRows();
			Facts=new PatientData { PatNum=patNum };
			FillInsurance(jsonObject);
			ListInsSubNumsToRepair=(chartModule.InvalidPatPlans??new List<PatPlanInvalid>()).Where(x => x.PatNum==patNum && !x.IsSubscriptionGone).Select(x => x.InsSubNum).Distinct().ToList();
			_patientData.PatientNote=ReadRow<PatientNote>(jsonObject["PatientNote"])??new PatientNote();
			//The program leaves out what has no time and is on the unscheduled list: a new appointment on the pinboard.
			_patientData.ListAppointments=ReadRows<Appointment>(jsonObject["Appointments"]).FindAll(x => x.AptDateTime.Year>=1880 || x.AptStatus!=ApptStatus.UnschedList);
			_patientData.ListToothInitials=ReadRows<ToothInitial>(jsonObject["ToothInitials"]);
			_patientData.ListOrthoHardwares=ReadRows<OrthoHardware>(jsonObject["OrthoHardwares"]);
			_patientData.ListPatFields=ReadRows<PatField>(jsonObject["PatFields"]);
			_patientData.ListPatRestrictions=ReadRows<PatRestriction>(jsonObject["PatRestrictions"]);
			_patientData.ListRefAttaches=ReadRows<RefAttach>(jsonObject["RefAttaches"]);
			_patientData.ListPayorTypes=ReadRow<PayorType>(jsonObject["PayorType"]) is PayorType payorType ? new List<PayorType> { payorType } : new List<PayorType>();
			FillOrthoChart(chartModule);
			FillHealth(chartModule);
			SetDocNumsWithSmallPicture=(chartModule.Images??new List<ChartModuleImagesItem>()).Where(x => x.DocNum!=null && x.HasSmallPicture==true).Select(x => x.DocNum!.Value).ToHashSet();
			FillImages(chartModule);
			ListPopups=ReadRows<Popup>(jsonObject["PopUps"]);
			ListProcButtonQuicks=ReadRows<ProcButtonQuick>(jsonObject["ProcButtonQuicks"]);
			ListTreatPlans=(chartModule.TreatPlans??new List<ChartModuleTreatPlansItem>()).Select(x => new ChartTreatPlan(new TreatPlan { TreatPlanNum=x.TreatPlanNum,PatNum=patNum,Heading=x.Heading,Note=x.Note,
				TPStatus=(TreatPlanStatus)ChartRow.ToNumber<TreatPlanStatus>(x.TPStatus,"TPStatus") },
				x.Rows.Select(y => new TreatPlanAttach { TreatPlanNum=x.TreatPlanNum,ProcNum=y.ProcNum,Priority=y.Priority??0 }).ToList())).ToList();
			CountBroken=chartModule.BrokenAppts??0;
			DateDischarge=ChartRow.ToDate(chartModule.DischargeDate);
			Specialty=chartModule.Specialty==null ? "" : Defs.GetName(DefCat.ClinicSpecialty,chartModule.Specialty.Value);
			List<ChartModulePlanned> listPlanned=chartModule.PlannedAppts??new List<ChartModulePlanned>();
			_patientData.TablePlannedAppts=ChartModules.MakePlannedApt(listPlanned.OrderBy(x => x.ItemOrder).Select(ToPlannedAptRaw).ToList());
			DictReleaseTexts=listPlanned.Where(x => x.Release!=null).ToDictionary(x => x.AptNum,x => GetReleaseText(x.Release!));
			_dictBeforeAfters=(chartModule.BeforeAndAfter??new List<ChartModuleBeforeAndAfterItem>()).ToDictionary(x => x.ProcNum);
			FillFacts();
		}

		///<summary>Of a completed procedure that changes how teeth look: its before and after, or which picture is missing. Null for any other, and without the feature.</summary>
		public ChartModuleBeforeAndAfterItem? GetBeforeAfter(long procNum) {
			return _dictBeforeAfters.TryGetValue(procNum,out ChartModuleBeforeAndAfterItem? item) ? item : null;
		}

		#region The answer
		private static ChartModule ReadFacts(JsonObject jsonObject) {
			try {
				return jsonObject.Deserialize<ChartModule>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
		}

		///<summary>Missing is not empty.</summary>
		private static void CheckParts(ChartModuleQuestion chartModuleQuestion,JsonObject jsonObject) {
			foreach((ChartModuleParts part,string name,bool isNullAllowed) in new[] {
				(ChartModuleParts.ProgressNotes,nameof(ChartModule.ProgressNotes),false),
				(ChartModuleParts.ProgressNotes,nameof(ChartModule.NotesNext),true),
				(ChartModuleParts.ToothChart,nameof(ChartModule.ToothInitials),false),
				(ChartModuleParts.PlannedAppts,nameof(ChartModule.PlannedAppts),false),
				(ChartModuleParts.Appointments,nameof(ChartModule.Appointments),false),
				(ChartModuleParts.Ortho,nameof(ChartModule.OrthoHardwares),false),
				(ChartModuleParts.OrthoChart,nameof(ChartModule.OrthoChartRows),false),
				(ChartModuleParts.PatientNote,nameof(ChartModule.PatientNote),false),
				(ChartModuleParts.Insurance,nameof(ChartModule.Insurance),false),
				(ChartModuleParts.Benefits,nameof(ChartModule.Benefits),false),
				(ChartModuleParts.PatFields,nameof(ChartModule.PatFields),false),
				(ChartModuleParts.PatRestrictions,nameof(ChartModule.PatRestrictions),false),
				(ChartModuleParts.Referrals,nameof(ChartModule.RefAttaches),false),
				(ChartModuleParts.PayorType,nameof(ChartModule.PayorType),true),
				(ChartModuleParts.Discharge,nameof(ChartModule.DischargeDate),true),
				(ChartModuleParts.PopUps,nameof(ChartModule.PopUps),false),
				(ChartModuleParts.Specialty,nameof(ChartModule.Specialty),true),
				(ChartModuleParts.Tobacco,nameof(ChartModule.TobaccoUses),false),
				(ChartModuleParts.BrokenAppts,nameof(ChartModule.BrokenAppts),false),
				(ChartModuleParts.Allergies,nameof(ChartModule.Allergies),false),
				(ChartModuleParts.Problems,nameof(ChartModule.Problems),false),
				(ChartModuleParts.Medications,nameof(ChartModule.Medications),false),
				(ChartModuleParts.TreatPlans,nameof(ChartModule.TreatPlans),false),
				(ChartModuleParts.Images,nameof(ChartModule.Images),false),
				(ChartModuleParts.Buttons,nameof(ChartModule.ProcButtonQuicks),false),
				(ChartModuleParts.BeforeAndAfter,nameof(ChartModule.BeforeAndAfter),false),
			}) {
				if(chartModuleQuestion.Has(part) && (isNullAllowed ? !jsonObject.ContainsKey(name) : jsonObject[name]==null)) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,name);
				}
			}
		}

		private static T? ReadRow<T>(JsonNode? jsonNode) where T:TableBase {
			return jsonNode==null ? null
				: (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),(jsonNode as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row"),_operationId);
		}

		private static List<T> ReadRows<T>(JsonNode? jsonNode) where T:TableBase {
			return jsonNode==null ? new List<T>()
				: ((jsonNode as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a list")).Select(x => ReadRow<T>(x)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row")).ToList();
		}

		private static Dictionary<long,Patient> ToNames(IEnumerable<PatientNames> listPatientNames) {
			return listPatientNames.GroupBy(x => x.PatNum).ToDictionary(x => x.Key,
				x => new Patient { PatNum=x.Key,LName=x.First().LName,FName=x.First().FName,MiddleI=x.First().MiddleI,Preferred=x.First().Preferred });
		}

		private static List<ChartRow> ReadChartRows(List<ChartModuleRow>? listChartModuleRows,long patNum) {
			return (listChartModuleRows??new List<ChartModuleRow>()).Select(x => new ChartRow(x,patNum)).ToList();
		}
		#endregion The answer

		#region The patient
		private void FillFamily(JsonObject jsonObject) {
			List<Patient> listPatients=ReadRows<Patient>(jsonObject["Family"]?["Members"]);
			foreach(Patient patient in listPatients) {
				if(!_dictMemberFacts.TryGetValue(patient.PatNum,out PatientMemberFacts? patientMemberFacts)) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(ChartModule.MemberFacts));
				}
				PatientsArea.PatientEditReads.TakeAge(patient,patientMemberFacts.AgeYears);
			}
			_patientData.PatNum=Question.PatNum;
			_patientData.ListPatients=listPatients;
			_patientData.Family=new Family(listPatients);
			_patientData.Patient=listPatients.Find(x => x.PatNum==Question.PatNum)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"the patient");
			_patientData.PatientSuperFamHead=_patientData.Patient.SuperFamily==0 ? null : GetPatientNamed(_patientData.Patient.SuperFamily);
		}

		///<summary>Of the family, else of those whom the answer names: then only the name is known. Null when the patient is gone.</summary>
		public Patient? GetPatientNamed(long patNum) {
			return _patientData.ListPatients.Find(x => x.PatNum==patNum)??_dictNames.GetValueOrDefault(patNum);
		}

		///<summary>As PatientLogic.DateToAgeString says it.</summary>
		public string GetAgeText() {
			PatientMemberFacts patientMemberFacts=_dictMemberFacts[Question.PatNum];
			return patientMemberFacts.AgeYears==null ? "" : PatientLogic.GetAgeText(patientMemberFacts.AgeYears.Value,patientMemberFacts.AgeMonths??0);
		}

		private void FillInsurance(JsonObject jsonObject) {
			_patientData.ListPatPlans=new List<PatPlan>();
			List<InsSub> listInsSubs=new List<InsSub>();
			List<InsPlan> listInsPlans=new List<InsPlan>();
			JsonArray? jsonArrayItems=(jsonObject["Insurance"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => (long?)x["PatNum"]==Question.PatNum)?["Items"] as JsonArray;
			foreach(JsonNode? item in jsonArrayItems??new JsonArray()) {
				_patientData.ListPatPlans.Add(ReadRow<PatPlan>(item?["PatPlan"])??throw ApiRowValues.MakeInvalidAnswer(_operationId,"PatPlan"));
				listInsSubs.Add(ReadRow<InsSub>(item?["InsSub"])??throw ApiRowValues.MakeInvalidAnswer(_operationId,"InsSub"));
				listInsPlans.Add(ReadRow<InsPlan>(item?["InsPlan"])??throw ApiRowValues.MakeInvalidAnswer(_operationId,"InsPlan"));
			}
			_patientData.ListInsSubs=listInsSubs.GroupBy(x => x.InsSubNum).Select(x => x.First()).ToList();
			_patientData.ListInsPlans=listInsPlans.GroupBy(x => x.PlanNum).Select(x => x.First()).ToList();
			_patientData.ListBenefits=ReadRows<Benefit>(jsonObject["Benefits"]);
			_patientData.ListBenefits.Sort();//the program's own order, which the API does not know
			CarrierNames=(jsonArrayItems??new JsonArray()).Where(x => x?["InsPlan"]?["PlanNum"]!=null).GroupBy(x => (long)x!["InsPlan"]!["PlanNum"]!).ToDictionary(x => x.Key,x => (string?)x.First()!["Carrier"]?["CarrierName"]??"");
		}

		///<summary>The carrier's name by the plan's number.</summary>
		public IReadOnlyDictionary<long,string> CarrierNames { get; private set; }=new Dictionary<long,string>();

		private void FillOrthoChart(ChartModule chartModule) {
			if(chartModule.OrthoChartRows==null) {
				return;//null, as while the module does not show it
			}
			long patNum=Question.PatNum;
			_patientData.ListOrthoCharts=chartModule.OrthoChartRows.SelectMany(x => x.Cells).Select(x => new OrthoChart { OrthoChartNum=x.OrthoChartNum??0,PatNum=x.PatNum??patNum,DateService=ChartRow.ToDate(x.DateService),
				FieldName=x.FieldName??"",FieldValue=x.FieldValue??"",UserNum=x.UserNum??0,ProvNum=x.ProvNum??0,OrthoChartRowNum=x.OrthoChartRowNum??0 }).ToList();
			_patientData.ListOrthoChartRows=chartModule.OrthoChartRows.Select(x => new OrthoChartRow { OrthoChartRowNum=x.OrthoChartRowNum??0,PatNum=x.PatNum??patNum,
				DateTimeService=PracticeClock.FromApi(x.DateTimeService),UserNum=x.UserNum??0,ProvNum=x.ProvNum??0,Signature=x.Signature??"" }).ToList();
		}

		private HealthWaiting? _healthWaiting;

		///<summary>What the patient's eForms say and somebody still has to look at.</summary>
		public List<HealthWaitingLine> GetHealthWaiting(HealthWaitingKind healthWaitingKind) {
			return HealthWaitingLines.Get(_healthWaiting,healthWaitingKind);
		}

		private void FillHealth(ChartModule chartModule) {
			_healthWaiting=chartModule.HealthWaiting;
			long patNum=Question.PatNum;
			_patientData.ListAllergies=new List<Allergy>();
			foreach(ChartModuleAllergiesItem allergy in chartModule.Allergies??new List<ChartModuleAllergiesItem>()) {
				_patientData.ListAllergies.Add(new Allergy { AllergyNum=allergy.AllergyNum,AllergyDefNum=allergy.AllergyDefNum??0,PatNum=patNum,Reaction=allergy.Reaction,StatusIsActive=true });
				_dictAllergyNames[allergy.AllergyNum]=allergy.Description;
			}
			_patientData.ListDiseases=(chartModule.Problems??new List<ChartModuleProblemsItem>())
				.Select(x => new Disease { DiseaseNum=x.DiseaseNum,DiseaseDefNum=x.DiseaseDefNum??0,PatNum=patNum,PatNote=x.PatNote,ProbStatus=ProblemStatus.Active }).ToList();
			_patientData.ListMedicationPats=(chartModule.Medications??new List<ChartModuleMedicationsItem>()).Select(x => new MedicationPat { MedicationPatNum=x.MedicationPatNum,
				MedicationNum=x.MedicationNum??0,PatNum=patNum,PatNote=x.PatNote,MedDescript=x.MedDescript,DateStop=ChartRow.ToDate(x.DateStop) }).ToList();
			_patientData.ListEhrMeasureEvents=new List<EhrMeasureEvent>();
			foreach(ChartModuleTobaccoUsesItem tobaccoUse in chartModule.TobaccoUses??new List<ChartModuleTobaccoUsesItem>()) {
				_patientData.ListEhrMeasureEvents.Add(new EhrMeasureEvent { EhrMeasureEventNum=tobaccoUse.EhrMeasureEventNum,DateTEvent=PracticeClock.FromApi(tobaccoUse.DateTEvent),PatNum=patNum,
					EventType=EhrMeasureEventType.TobaccoUseAssessed,MoreInfo=tobaccoUse.MoreInfo });
				_dictTobaccoNames[tobaccoUse.EhrMeasureEventNum]=tobaccoUse.Description;
			}
		}

		///<summary>Null when its definition is gone.</summary>
		public string? GetAllergyName(Allergy allergy) {
			return _dictAllergyNames.GetValueOrDefault(allergy.AllergyNum);
		}

		public string GetTobaccoName(EhrMeasureEvent ehrMeasureEvent) {
			return _dictTobaccoNames.GetValueOrDefault(ehrMeasureEvent.EhrMeasureEventNum,"");
		}

		private void FillImages(ChartModule chartModule) {
			if(chartModule.Images==null) {
				return;//null, as while the module does not show them
			}
			long patNum=Question.PatNum;
			ImagesKey=string.Join("|",chartModule.Images.Select(x => string.Join(",",x.DocNum,x.MountNum,x.MountItemNum,x.DocCategory,x.DateCreated?.UtcTicks,x.FileName,x.SmallPictureVersion,x.Description)));
			_patientData.ListDocuments=chartModule.Images.Where(x => x.DocNum!=null).Select(x => new Document { DocNum=x.DocNum!.Value,PatNum=patNum,DocCategory=x.DocCategory??0,Description=x.Description,
				DateCreated=PracticeClock.FromApi(x.DateCreated),FileName=x.FileName??"",ImgType=(ImageType)ChartRow.ToNumber<ImageType>(x.ImgType,"ImgType"),IsFlipped=x.IsFlipped??false,
				DegreesRotated=(float)(x.DegreesRotated??0),MountItemNum=x.MountItemNum??0,Note="",ToothNumbers="",Signature="",Thumbnail="" }).ToList();
			_patientData.ListMounts=chartModule.Images.Where(x => x.DocNum==null && x.MountNum!=null).Select(x => new Mount { MountNum=x.MountNum!.Value,PatNum=patNum,DocCategory=x.DocCategory??0,
				Description=x.Description,DateCreated=PracticeClock.FromApi(x.DateCreated),Note="" }).ToList();
		}
		#endregion The patient

		#region Planned appointments
		private static PlannedAptRaw ToPlannedAptRaw(ChartModulePlanned planned) {
			return new PlannedAptRaw { AptNum=planned.AptNum,Pattern=planned.Pattern,Note=planned.Note,ProcDescript=planned.ProcDescript,
				AppointmentLinked=planned.Scheduled==null ? null : new Appointment { AptNum=planned.Scheduled.AptNum,NextAptNum=planned.AptNum,AptDateTime=PracticeClock.FromApi(planned.Scheduled.AptDateTime),
					AptStatus=(ApptStatus)ChartRow.ToNumber<ApptStatus>(planned.Scheduled.AptStatus,"AptStatus") },
				ListProcedures=planned.Procs.Select(x => new Procedure { ProcNum=x.ProcNum,ProcStatus=(ProcStat)ChartRow.ToNumber<ProcStat>(x.ProcStatus,"ProcStatus"),PlannedAptNum=planned.AptNum }).ToList() };
		}

		private static string GetReleaseText(ChartModulePlannedRelease chartModulePlannedRelease) {
			SchedulingRelease schedulingRelease=new SchedulingRelease { ReleaseNum=chartModulePlannedRelease.ReleaseNum,State=chartModulePlannedRelease.State,Mode=chartModulePlannedRelease.Mode,
				DateLatest=chartModulePlannedRelease.DateLatest,RuleName=chartModulePlannedRelease.RuleName,WaitingFor=chartModulePlannedRelease.WaitingFor,
				Preferences=new SchedulingReleasePreferences { Urgency=chartModulePlannedRelease.Urgency },BookedAptNum=chartModulePlannedRelease.BookedAptDateTime==null ? (long?)null : 1 };
			return SchedulingReleaseLogic.GetStateText(schedulingRelease,x => PracticeClock.FromApi(chartModulePlannedRelease.BookedAptDateTime));
		}
		#endregion Planned appointments

		#region The progress notes
		///<summary>What the module's boxes leave of the rows, without another question.</summary>
		public DataTable MakeProgNotes(ChartModuleFilters chartModuleFilters) {
			return ChartModules.MakeProgNotes(ChartModuleRows.ToRaw(Question.PatNum,Question.IsAudit,chartModuleFilters,ListRows,_dictProcNotes,_patientData.ListPatients,_dictNames),chartModuleFilters);
		}

		private Dictionary<long,ChartRow> ToSheetRows() {
			return ListRows.Where(x => x.Row.ObjectType=="Sheet").GroupBy(x => x.Row.ObjectNum).ToDictionary(x => x.Key,x => x.First());
		}

		///<summary>The ETag of each procedure that can be deleted from here: one that is not done, deleted or locked.</summary>
		public Dictionary<long,string> GetProcedureETags() {
			return ListRows.Where(x => !string.IsNullOrEmpty(x.Row.Procedure?.ETag)).GroupBy(x => x.Row.ObjectNum).ToDictionary(x => x.Key,x => x.First().Row.Procedure!.ETag!);
		}

		///<summary>What a menu asks of a sheet: its kind, its time, its definition and the letter that was kept of it. Null when it is not among the rows.</summary>
		public Sheet? GetSheetFacts(long sheetNum) {
			if(!_dictSheetRows.TryGetValue(sheetNum,out ChartRow? chartRow)) {
				return null;
			}
			return new Sheet { SheetNum=sheetNum,PatNum=chartRow.PatNum,DateTimeSheet=chartRow.DateTimeRow,DocNum=chartRow.Row.Sheet!.DocNum??0,SheetDefNum=chartRow.SheetDefNum,
				SheetType=(SheetTypeEnum)ChartRow.ToNumber<SheetTypeEnum>(chartRow.Row.Sheet.SheetType,"SheetType") };
		}

		///<summary>This answer with older rows of the progress notes behind it. A row that is in both is this answer's.</summary>
		public ChartModuleData WithOlder(ChartOlderRows chartOlderRows) {
			ChartModuleData chartModuleData=(ChartModuleData)MemberwiseClone();
			HashSet<(string,long)> hashSetKeys=ListRows.Select(x => (x.Row.ObjectType,x.Row.ObjectNum)).ToHashSet();
			chartModuleData.ListRows=chartOlderRows.ListRows.Where(x => !hashSetKeys.Contains((x.Row.ObjectType,x.Row.ObjectNum))).Concat(ListRows).ToList();
			chartModuleData._dictProcNotes=_dictProcNotes.Concat(chartOlderRows.DictProcNotes.Where(x => !_dictProcNotes.ContainsKey(x.Key))).ToDictionary(x => x.Key,x => x.Value);
			chartModuleData._dictNames=_dictNames.Concat(chartOlderRows.DictNames.Where(x => !_dictNames.ContainsKey(x.Key))).ToDictionary(x => x.Key,x => x.Value);
			chartModuleData.DateNotesNext=chartOlderRows.DateNotesNext;
			chartModuleData._dictSheetRows=chartModuleData.ToSheetRows();
			return chartModuleData;
		}

		///<summary>One more page. Throws ApiException when it is not whole.</summary>
		internal static ChartOlderRows ReadOlder(JsonObject jsonObject,long patNum) {
			ChartModule chartModule=ReadFacts(jsonObject);
			foreach(string name in new[] { nameof(ChartModule.ProgressNotes),nameof(ChartModule.ProcNotes) }) {
				if(jsonObject[name]==null) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,name);
				}
			}
			if(!jsonObject.ContainsKey(nameof(ChartModule.NotesNext))) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(ChartModule.NotesNext));
			}
			return new ChartOlderRows(ReadChartRows(chartModule.ProgressNotes,patNum),
				chartModule.ProcNotes!.GroupBy(x => x.ProcNum).ToDictionary(x => x.Key,x => x.SelectMany(y => y.Notes).ToList()),ToNames(chartModule.OtherPatients),chartModule.NotesNext);
		}
		#endregion The progress notes

		#region For the module
		///<summary>The module's lists. Those that the answer has not are cleared: the module then reads what a command needs.</summary>
		public void FillInto(PatientData patientData) {
			patientData.ClearAll();
			patientData.PatNum=Question.PatNum;
			patientData.Family=_patientData.Family;
			patientData.Patient=_patientData.Patient;
			patientData.ListPatients=_patientData.ListPatients;
			patientData.PatientNote=_patientData.PatientNote;
			patientData.PatientSuperFamHead=_patientData.PatientSuperFamHead;
			patientData.ListPatPlans=_patientData.ListPatPlans;
			patientData.ListInsSubs=_patientData.ListInsSubs;
			patientData.ListInsPlans=_patientData.ListInsPlans;
			patientData.ListBenefits=_patientData.ListBenefits;
			patientData.ListAppointments=_patientData.ListAppointments;
			patientData.ListToothInitials=_patientData.ListToothInitials.ToList();//the module adds to it
			patientData.ListOrthoHardwares=_patientData.ListOrthoHardwares;
			patientData.ListOrthoCharts=_patientData.ListOrthoCharts;
			patientData.ListOrthoChartRows=_patientData.ListOrthoChartRows;
			patientData.ListPatFields=_patientData.ListPatFields;
			patientData.ListPatRestrictions=_patientData.ListPatRestrictions;
			patientData.ListPayorTypes=_patientData.ListPayorTypes;
			patientData.ListRefAttaches=_patientData.ListRefAttaches;
			patientData.ListAllergies=_patientData.ListAllergies;
			patientData.ListDiseases=_patientData.ListDiseases;
			patientData.ListMedicationPats=_patientData.ListMedicationPats;
			patientData.ListEhrMeasureEvents=_patientData.ListEhrMeasureEvents;
			patientData.ListDocuments=_patientData.ListDocuments;
			patientData.ListMounts=_patientData.ListMounts;
			patientData.ListProcGroupItems=ChartModuleRows.GetProcGroupItems(ListRows);
			patientData.TablePlannedAppts=_patientData.TablePlannedAppts.Copy();//the module moves its rows
		}

		private void FillFacts() {
			long patNum=Question.PatNum;
			List<ChartRow> listChartRows=ListRows.Where(x => x.Row.Procedure!=null).ToList();
			Facts.Family=_patientData.Family;
			Facts.Patient=_patientData.Patient;
			Facts.ListPatients=_patientData.ListPatients;
			Facts.ListAppointments=_patientData.ListAppointments;
			Facts.ListProcedures=listChartRows.Select(ToProcedure).Where(x => x.ProcStatus!=ProcStat.D).OrderBy(x => x.ProcDate).ToList();
			Facts.ListProcGroupItems=ChartModuleRows.GetProcGroupItems(listChartRows);
			Facts.ListAdjustments=listChartRows.Where(x => x.Row.Procedure!.HasAdjustments==true).Select(x => new Adjustment { ProcNum=x.Row.ObjectNum,PatNum=patNum }).ToList();
			Facts.ListPaySplits=listChartRows.Where(x => x.Row.Procedure!.HasPaySplits==true).Select(x => new PaySplit { ProcNum=x.Row.ObjectNum,PatNum=patNum,SplitAmt=1 }).ToList();
			Facts.ListClaimProcs=listChartRows.Where(x => x.Row.Procedure!.IsOnClaim==true)
				.Select(x => new DbClaimProc { ProcNum=x.Row.ObjectNum,PatNum=patNum,ClaimNum=long.MaxValue,Status=ClaimProcStatus.NotReceived })//which claim it is, nobody asks
				.Concat(listChartRows.SelectMany(x => (x.Row.Procedure!.PreauthClaimNums??new List<long>())
					.Select(y => new DbClaimProc { ProcNum=x.Row.ObjectNum,PatNum=patNum,ClaimNum=y,Status=ClaimProcStatus.Preauth }))).ToList();
			Facts.ListOrthoCases=new List<OrthoCase>();
			Facts.ListOrthoProcLinks=listChartRows.Where(x => x.Row.Procedure!.IsOnOrthoCase==true).Select(x => new OrthoProcLink { ProcNum=x.Row.ObjectNum }).ToList();
			Facts.ListProcMultiVisits=listChartRows.Where(x => x.Row.Procedure!.MultiVisit!=null).Select(x => new ProcMultiVisit { ProcNum=x.Row.ObjectNum,
				GroupProcMultiVisitNum=x.Row.Procedure!.MultiVisit!.GroupProcMultiVisitNum,IsInProcess=x.Row.Procedure.MultiVisit.IsInProcess,
				ProcStatus=(ProcStat)ChartRow.ToNumber<ProcStat>(x.Row.Procedure.ProcStatus,"ProcStatus") }).ToList();
			SetProcNumsInProcess=Facts.ListProcMultiVisits.Where(x => x.IsInProcess && x.ProcStatus==ProcStat.C).Select(x => x.ProcNum).ToHashSet();
			SetProcNumsLingualClassV=listChartRows.Where(x => x.Row.Procedure!.IsLingualClassV==true).Select(x => x.Row.ObjectNum).ToHashSet();
		}

		///<summary>Complete, and part of a treatment of several visits that is not.</summary>
		public IReadOnlySet<long> SetProcNumsInProcess { get; private set; }=new HashSet<long>();
		public IReadOnlySet<long> SetProcNumsLingualClassV { get; private set; }=new HashSet<long>();

		private Procedure ToProcedure(ChartRow chartRow) {
			ChartModuleProcedure procedure=chartRow.Row.Procedure!;
			return new Procedure { ProcNum=chartRow.Row.ObjectNum,PatNum=Question.PatNum,CodeNum=procedure.CodeNum,ProcStatus=(ProcStat)ChartRow.ToNumber<ProcStat>(procedure.ProcStatus,"ProcStatus"),
				ProcDate=chartRow.DateRow,DateTP=ChartRow.ToDate(procedure.DateTP),DateEntryC=ChartRow.ToDate(procedure.DateEntryC),ProcFee=(double)(procedure.ProcFee??0),UnitQty=procedure.UnitQty??0,
				BaseUnits=procedure.BaseUnits??0,ToothNum=procedure.ToothNum??"",ToothRange=procedure.ToothRange??"",Surf=procedure.Surf??"",Dx=procedure.Dx??0,Priority=procedure.Priority??0,
				Prognosis=procedure.Prognosis??0,ProvNum=chartRow.Row.ProvNum??0,ClinicNum=chartRow.Row.ClinicNum??0,AptNum=procedure.AptNum??0,PlannedAptNum=procedure.PlannedAptNum??0,
				ProcNumLab=procedure.ProcNumLab??0,IsLocked=procedure.IsLocked??false,HideGraphics=procedure.HideGraphics??false };
		}
		#endregion For the module
	}

	///<summary>Rows of the progress notes from before those of the first answer.</summary>
	public sealed class ChartOlderRows {
		public IReadOnlyList<ChartRow> ListRows { get; }
		public IReadOnlyDictionary<long,List<ChartModuleProcNote>> DictProcNotes { get; }
		public IReadOnlyDictionary<long,Patient> DictNames { get; }
		public DateOnly? DateNotesNext { get; }

		public ChartOlderRows(IReadOnlyList<ChartRow> listRows,IReadOnlyDictionary<long,List<ChartModuleProcNote>> dictProcNotes,IReadOnlyDictionary<long,Patient> dictNames,DateOnly? dateNotesNext) {
			ListRows=listRows;
			DictProcNotes=dictProcNotes;
			DictNames=dictNames;
			DateNotesNext=dateNotesNext;
		}
	}

	///<summary>Brings the older rows of the progress notes behind an answer that has the newest, page by page. What was read once is kept with its version, so that after a small change the same rows are there
	///at once, and only asked whether they still hold.</summary>
	public sealed class ChartOlderReads {
		private readonly object _lock=new object();
		///<summary>How many times rows came that were not here, or not like this.</summary>
		public int CountRead { get; private set; }
		private readonly Dictionary<(ChartModuleQuestion,DateOnly),(string eTag,ChartOlderRows chartOlderRows)> _dictKept=new Dictionary<(ChartModuleQuestion,DateOnly),(string,ChartOlderRows)>();

		///<summary>Another patient.</summary>
		public void Forget() {
			lock(_lock) {
				_dictKept.Clear();
			}
		}

		private bool TryGetKept(ChartModuleQuestion chartModuleQuestion,DateOnly dateNotesBefore,out (string eTag,ChartOlderRows chartOlderRows) kept) {
			lock(_lock) {
				return _dictKept.TryGetValue((chartModuleQuestion,dateNotesBefore),out kept);
			}
		}

		///<summary>With the older rows that were read before, without asking.</summary>
		public ChartModuleData WithKept(ChartModuleData chartModuleData) {
			while(chartModuleData.DateNotesNext!=null && TryGetKept(chartModuleData.Question,chartModuleData.DateNotesNext.Value,out (string eTag,ChartOlderRows chartOlderRows) kept)) {
				chartModuleData=chartModuleData.WithOlder(kept.chartOlderRows);
			}
			return chartModuleData;
		}

		///<summary>With all older rows. The answers belong together: an event that concerns the screen brings a new first answer, and with it this again. Off the window's thread. Throws ApiException.</summary>
		public async Task<ChartModuleData> ReadAllAsync(ChartModuleData chartModuleData,CancellationToken cancellationToken) {
			while(chartModuleData.DateNotesNext!=null) {
				DateOnly dateNotesBefore=chartModuleData.DateNotesNext.Value;
				ApiCall apiCall=chartModuleData.Question.MakeCallOlder(dateNotesBefore);
				apiCall.CancellationToken=cancellationToken;
				bool isKept=TryGetKept(chartModuleData.Question,dateNotesBefore,out (string eTag,ChartOlderRows chartOlderRows) kept);
				if(isKept && kept.eTag!="") {
					apiCall.IfNoneMatch=kept.eTag;
				}
				ApiSession apiSession=ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride() : await ApiConnection.GetSessionAsync().ConfigureAwait(false);
				ApiResponse<JsonObject> apiResponse=await apiSession.SendAsync<JsonObject>(apiCall).ConfigureAwait(false);
				if(!apiResponse.IsUnchanged) {
					kept=(apiResponse.ETag,ChartModuleData.ReadOlder(apiResponse.Value!,chartModuleData.Question.PatNum));
					lock(_lock) {
						_dictKept[(chartModuleData.Question,dateNotesBefore)]=kept;
						CountRead++;
					}
				}
				if(kept.chartOlderRows.DateNotesNext>=dateNotesBefore) {//would never end
					throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,nameof(ChartModule.NotesNext));
				}
				chartModuleData=chartModuleData.WithOlder(kept.chartOlderRows);
			}
			return chartModuleData;
		}
	}
}
