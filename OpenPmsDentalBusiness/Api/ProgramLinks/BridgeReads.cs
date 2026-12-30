// READS-LINKS (docs/port-notes/READS-LINKS.md): what a program link sends to the program that it starts, and what a file of such a program is about: from the database, or from the OpenPMS API once patients are
// read there. Everything is asked for each start and kept nowhere. Through the API each throws ApiException when it gets no answer: the other program is then not started.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbDisease=OpenPmsDentalBusiness.Disease;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;
using DbProgram=OpenPmsDentalBusiness.Program;
using DbRefAttach=OpenPmsDentalBusiness.RefAttach;

namespace OpenPmsDentalBusiness.Api.ProgramLinks {
	public static class BridgeReads {
		///<summary>The links whose bridge itself sends the Social Security number or the birth date, or needs one of them (docs/specs/api-program-links.tsv, which a test compares). Any other sends one only
		///where its own texts have the tag. DemandForce is not here: it sends the whole practice, and nothing of this patient.</summary>
		public static IReadOnlyList<string> ProgNamesPrivate { get; }=new[] {
			"ActeonImagingSuite","Adstra","AlliedstarConnect","Apixia","Apteryx","AudaxCeph","BioPAK","CADI","Camsight","Carestream","Cerec","CleverOne","CliniView","ClioSoft",
			"DBSWin","DentalEye","DentalStudio","DentX","DentForms","Dexis","DexisIntegrator","Dimaxis","Dolphin","EvaSoft","EzDenti","Ez3Di","Guru","iCat",
			"HdxWill","ImageFX","PatientGallery","iRYS","JazzClassicCapture","JazzClassicExamView","JazzClassicPatientUpdate","NewTomNNT","MediaDent","MiPACS","One2",
			"OrthoInsight3d","PandaPerio","PandaPerioAdvanced","PDMP","Bamboo","Pearl","PerioPal","PORTRAY","PreXionAcquire","PreXionViewer","Progeny","PT","PTupdate",
			"RayBridge","Romexis","Scanora","Sirona","SOTACloud","ThreeShape","TigerView","Triana","TrophyEnhanced","Tscan","Vipersoft","visOra","VisionX","VistaDent","XDR",
			"XVWeb","ZImage"
		};
		///<summary>The most names in one question.</summary>
		private const int COUNT_FOLDERS=500;
		private static readonly string[] _arrayTagsPrivate=new[] { "[SSN]","[Birthdate" };

		public static bool IsOn() {
			return ApiRouting.IsReadRouted(ApiArea.Patients);
		}

		///<summary>Whether this link, with its settings, sends the Social Security number or the birth date.</summary>
		public static bool IsPrivateSent(DbProgram program) {
			if(program.PluginDllName!="") {
				return false;//a plug-in gets the patient's number and reads for itself
			}
			return ProgNamesPrivate.Contains(program.ProgName)
				|| new[] { program.CommandLine,program.Path,program.FileTemplate }.Concat(ProgramProperties.GetForProgram(program.ProgramNum).Where(x => x.IsValueTold()).Select(x => x.PropertyValue))
					.Any(x => x!=null && _arrayTagsPrivate.Any(y => x.Contains(y,StringComparison.OrdinalIgnoreCase)));
		}

		///<summary>Through the OpenPMS API only: the patient as the link sends it, whatever the user may see on the screens (owner, 2026-12-28), with a line in the Audit Trail. In place of a clone its original
		///(isOriginalOfClone), where the practice uses clones. Null when there is no such patient.</summary>
		public static DbPatient? AskPatient(DbProgram program,long patNum,bool isOriginalOfClone) {
			if(patNum==0) {
				return null;
			}
			bool isPrivateSent=IsPrivateSent(program);
			PatientForProgramLink? patientForProgramLink=null;
			if(isPrivateSent || (isOriginalOfClone && PrefC.GetBool(PrefName.ShowFeaturePatientClone))) {
				try {
					patientForProgramLink=SetupListCalls.Send<PatientForProgramLink>(new ApiCall(ApiOperations.GetPatientForProgramLink) { PathValues=SetupListCalls.Path("PatNum",patNum),
						Body=new GetPatientForProgramLinkRequest { ProgramNum=program.ProgramNum },IsAnswerSecret=true }).Value!;
				}
				catch(ApiException ex) when(ex.Status==404 && ex.Code=="not_found") {
					return null;
				}
				if(isOriginalOfClone) {
					patNum=patientForProgramLink.PatNum;
				}
				else if(patientForProgramLink.PatNum!=patNum) {//what is private would be another chart's
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetPatientForProgramLink.OperationId,nameof(PatientForProgramLink.PatNum));
				}
			}
			DbPatient? patient=ApiRows.Get<DbPatient>(patNum);
			if(patient==null || !isPrivateSent) {
				return patient;
			}
			PatientEditReads.TellSsn(patient,patientForProgramLink!.SSN??"");//also when there is none, or the program gets none: an empty number then, and no error
			PatientEditReads.TellBirthdate(patient,patientForProgramLink.Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue);
			patient.Age=Patients.DateToAge(patient.Birthdate);
			return patient;
		}

		///<summary>Whom a file of another program is about. Null when there is no such patient.</summary>
		public static DbPatient? GetPatient(long patNum) {
			return IsOn() ? ApiRows.Get<DbPatient>(patNum) : Patients.GetPat(patNum);
		}

		///<summary>The same by the chart number.</summary>
		public static DbPatient? GetPatientByChartNumber(string chartNumber) {
			if(!IsOn()) {
				return Patients.GetPatByChartNumber(chartNumber);
			}
			return chartNumber=="" ? null : ApiRows.List(new PatientFilter { ChartNumber=chartNumber }).OrderBy(x => x.PatNum).FirstOrDefault();
		}

		///<summary>In their order, as RefAttaches.Refresh.</summary>
		public static List<DbRefAttach> GetRefAttaches(long patNum) {
			return IsOn() ? ApiRows.List(new RefAttachFilter { PatNum=patNum }).OrderBy(x => x.ItemOrder).ToList() : RefAttaches.Refresh(patNum);
		}

		///<summary>The patient's first coverage. Null for each that there is not.</summary>
		public static (DbInsSub? insSub,DbInsPlan? insPlan) GetPrimaryInsurance(long patNum) {
			if(!IsOn()) {
				DbPatPlan? patPlan=PatPlans.Refresh(patNum).FirstOrDefault();
				DbInsSub? insSub=patPlan==null ? null : InsSubs.GetSub(patPlan.InsSubNum,null);
				return (insSub,insSub==null ? null : InsPlans.GetPlan(insSub.PlanNum,null));
			}
			DbPatPlan? patPlanAnswered=ApiRows.List(new PatPlanFilter { PatNum=patNum }).OrderBy(x => x.Ordinal).FirstOrDefault();
			DbInsSub? insSubAnswered=patPlanAnswered==null ? null : ApiRows.Get<DbInsSub>(patPlanAnswered.InsSubNum);
			return (insSubAnswered,insSubAnswered==null ? null : ApiRows.Get<DbInsPlan>(insSubAnswered.PlanNum));
		}

		///<summary>The patient's row of this problem, null when there is none.</summary>
		public static DbDisease? GetProblem(long patNum,long diseaseDefNum) {
			return IsOn() ? ApiRows.List(new DiseaseFilter { PatNum=patNum,DiseaseDefNum=diseaseDefNum }).OrderBy(x => x.DiseaseNum).FirstOrDefault()
				: Diseases.GetSpecificDiseaseForPatient(patNum,diseaseDefNum);
		}

		///<summary>Which of these folders of the Trophy bridge a patient has already, whatever the patient's status.</summary>
		public static HashSet<string> GetTrophyFoldersInUse(IReadOnlyCollection<string> folderNames) {
			if(!IsOn()) {
				return folderNames.Where(x => Patients.IsTrophyFolderInUse(x)).ToHashSet(StringComparer.Ordinal);
			}
			return folderNames.Distinct(StringComparer.Ordinal).Chunk(COUNT_FOLDERS).SelectMany(x => SetupListCalls.Send<TrophyFoldersInUse>(new ApiCall(ApiOperations.ListTrophyFoldersInUse) {
				Body=new ListTrophyFoldersInUseRequest { FolderNames=x.ToList() } }).Value!.FolderNames).ToHashSet(StringComparer.Ordinal);
		}

		///<summary>As HouseCallsQueries.GetHouseCalls, through the OpenPMS API: the scheduled appointments of the days with their patients, by time.</summary>
		internal static DataTable AskHouseCalls(DateTime dateFrom,DateTime dateTo) {
			List<DbAppointment> listAppointments=ApiRows.List(new AppointmentFilter { AptStatus=ApptStatus.Scheduled,DateStart=dateFrom,DateEnd=dateTo })
				.FindAll(x => x.AptDateTime>dateFrom && x.AptDateTime<dateTo.AddDays(1)).OrderBy(x => x.AptDateTime).ThenBy(x => x.AptNum).ToList();
			Dictionary<long,DbPatient> dictPatients=ApiRows.GetMany<DbPatient>(listAppointments.Select(x => x.PatNum).Distinct()).ToDictionary(x => x.PatNum);
			DataTable table=new DataTable();
			foreach(string column in new[] { "LName","FName","Preferred","PatNum","ChartNumber","HmPhone","WkPhone","Email","Address","Address2","City","State","Zip","AptDateTime","ProcDescript","PriProv","IsNewPatient",
				"WirelessPhone" })
			{
				table.Columns.Add(column,column=="AptDateTime" ? typeof(DateTime) : typeof(string));
			}
			foreach(DbAppointment appointment in listAppointments) {
				if(!dictPatients.TryGetValue(appointment.PatNum,out DbPatient? patient)) {
					continue;
				}
				table.Rows.Add(patient.LName,patient.FName,patient.Preferred,patient.PatNum,patient.ChartNumber,patient.HmPhone,patient.WkPhone,patient.Email,patient.Address,patient.Address2,patient.City,patient.State,
					patient.Zip,appointment.AptDateTime,appointment.ProcDescript,patient.PriProv,appointment.IsNewPatient ? "1" : "0",patient.WirelessPhone);
			}
			return table;
		}

		///<summary>For the tag [MonthlyCardsOnFile], through the OpenPMS API: the cards with a monthly charge that has not stopped, none made in the Patient Portal. As CreditCards.GetMonthlyCardsOnFile.</summary>
		internal static string AskMonthlyCardsOnFile(long patNum) {
			DateTime dateTimeNow=PracticeClock.FromApi(DateTimeOffset.Now);
			return string.Join(", ",SetupListCalls.Send<SavedCardList>(new ApiCall(ApiOperations.ListCreditCards) { Query=new[] { KeyValuePair.Create("PatNum",patNum.ToString(System.Globalization.CultureInfo.InvariantCulture)) } })
				.Value!.Items.Where(x => x.ChargeAmt>0 && x.CCSource!=nameof(CreditCardSource.XWeb) && x.CCSource!=nameof(CreditCardSource.XWebPortalLogin)
					&& (x.DateStop==null || x.DateStop.Value.ToDateTime(TimeOnly.MinValue)>dateTimeNow))
				.OrderBy(x => x.CreditCardNum).Select(x => CardNumberMask.Mask(x.CCNumberMasked??"")+" exp:"+(x.CCExpiration?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue).ToString("MM/yy")));
		}
	}
}
