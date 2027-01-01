// The actions of each area. An area's list is a class of its own beside this file (README.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Actions {
	public sealed class ActionList {
		///<summary>The track of the migration plan, by which tests/ProjectFileTests/DirectWriters.tsv lists the tables the program writes; "" for none.</summary>
		public string Track { get; }
		///<summary>Those that are on together on the routed side: the area's group of the migration plan with the groups before it. An area alone, which no practice will have, would find
		///faults that nobody can meet.</summary>
		public IReadOnlyList<ApiArea> AreasRouted { get; }
		public IReadOnlyList<TrialAction> Actions { get; }
		public IReadOnlyList<TrialRace> Races { get; }
		///<summary>Areas beside the one the list is named after that its actions are for as well: of each of them a run through the API has to call an operation (TrialResult).</summary>
		public IReadOnlyList<ApiArea> AreasTestedToo { get; set; }=Array.Empty<ApiArea>();
		///<summary>Why a run may call no operation of one of its areas; the reason stands in the result. Empty for every area so far.</summary>
		public IReadOnlyDictionary<ApiArea,string> AreasWithoutOperations { get; set; }=new Dictionary<ApiArea,string>();
		///<summary>Its actions send mail or read it: it runs only on a trial that has the stand-in for the mail server (TrialMail).</summary>
		public bool NeedsMail { get; set; }
		///<summary>The tables of an area that is the API's already: DirectWriters.tsv has them all under one track, "routed".</summary>
		public IReadOnlyList<string> Tables { get; }=Array.Empty<string>();

		///<summary>For an area that is the API's already, with its tables.</summary>
		public ActionList(IReadOnlyList<string> tables,IReadOnlyList<ApiArea> areasRouted,IReadOnlyList<TrialAction> actions,IReadOnlyList<TrialRace> races):this("",areasRouted,actions,races) {
			Tables=tables;
		}

		public ActionList(string track,IReadOnlyList<ApiArea> areasRouted,IReadOnlyList<TrialAction> actions,IReadOnlyList<TrialRace> races) {
			Track=track;
			AreasRouted=areasRouted;
			Actions=actions;
			Races=races;
		}
	}

	public static class ActionLists {
		///<summary>The harness's own actions, for its tests.</summary>
		public const string HARNESS="Harness";
		//Without e-mail: only a kit with the stand-in for the mail server serves the area, and only the list Email sends anything.
		//With the claims, which the API keeps in every practice that uses it, whoever sends them: a procedure, a plan or a payment changes them there.
		private static readonly ApiArea[] _arrayGroupOne=ApiRouting.AreasInThisBuild.Where(x => x!=ApiArea.Email).Union(new[] { ApiArea.Claims,ApiArea.Procedures,ApiArea.Appointments,ApiArea.TreatmentPlans }).ToArray();
		private static readonly ApiArea[] _arrayGroupTwo=_arrayGroupOne.Union(new[] { ApiArea.Patients,ApiArea.InsuranceSetup,ApiArea.Clinical }).ToArray();
		private static readonly Dictionary<string,ActionList> _dictLists=new Dictionary<string,ActionList>(StringComparer.Ordinal) {
			{ HARNESS,new ActionList("",Array.Empty<ApiArea>(),HarnessActions.Actions,HarnessActions.Races) },
			{ "Procedures",new ActionList("M-B",_arrayGroupOne,ProceduresActions.Actions.Concat(ProceduresOtherActions.Actions).Concat(ProceduresSigningActions.Actions).Select(RecallRule.Follow).Select(TrialAction.In(EnumPermType.ChartModule)).Concat(MaintenanceActions.Procedures).ToArray(),ProceduresActions.Races) },
			{ "Patients",new ActionList("M-C",_arrayGroupTwo,PatientsActions.Actions.Concat(PatientsListsActions.Actions).Concat(MaintenanceActions.Patients).ToArray(),PatientsActions.Races) },
			{ "Appointments",new ActionList("M-D",_arrayGroupOne,AppointmentsActions.Actions.Concat(AppointmentsSetupActions.Actions).Select(RecallRule.Follow).Select(TrialAction.In(EnumPermType.AppointmentsModule)).Concat(MaintenanceActions.Appointments).ToArray(),AppointmentsActions.Races) },
			{ "TreatmentPlans",new ActionList("M-E",_arrayGroupOne,TreatmentPlansActions.Actions.Concat(TreatmentPlansSigningActions.Actions).Concat(BenefitYearActions.Actions).Concat(DiscountYearActions.Actions).Select(TreatmentPlansActions.WithModule).Concat(TreatmentPlansMaintenanceActions.Actions).ToArray(),TreatmentPlansActions.Races) },
			{ "Preferences",new ActionList("M-K",_arrayGroupTwo.Union(new[] { ApiArea.Preferences }).ToArray(),PreferencesActions.Actions,PreferencesActions.Races) },
			{ "Images",new ActionList("M-H",_arrayGroupTwo.Union(new[] { ApiArea.Images }).ToArray(),ImagesActions.Actions.Concat(ImagesMountsActions.Actions)
				.Concat(ImagesCaptureActions.Actions).Concat(ImagesDrawingsActions.Actions).Concat(ImagesFormsActions.Actions).Concat(ImagesLayoutsActions.Actions).Concat(ImagesScreensActions.Actions).ToArray(),
				ImagesActions.Races.Concat(ImagesMountsActions.Races).Concat(ImagesCaptureActions.Races).Concat(ImagesDrawingsActions.Races).Concat(ImagesFormsActions.Races)
				.Concat(ImagesScreensActions.Races).ToArray()) },
			{ "TimeClock",new ActionList("M-L",_arrayGroupTwo.Union(new[] { ApiArea.TimeClock }).ToArray(),TimeClockActions.Actions.Concat(MaintenanceActions.TimeClock).ToArray(),TimeClockActions.Races) },
			{ "Supplies",new ActionList("M-L",_arrayGroupTwo.Union(new[] { ApiArea.Supplies }).ToArray(),SuppliesActions.Actions.Concat(MaintenanceActions.Supplies).ToArray(),SuppliesActions.Races) },
			{ "TasksCommlog",new ActionList("M-I",_arrayGroupTwo.Union(new[] { ApiArea.TasksCommlog }).ToArray(),AskedRight.Give(TasksCommlogActions.Actions.Concat(TasksCommlogListsActions.Actions)
				.Concat(TasksCommlogCommlogActions.Actions).Concat(TasksCommlogAlertsActions.Actions),TasksCommlogRights.All,EnumPermType.None),TasksCommlogActions.Races.Concat(TasksCommlogListsActions.Races).ToArray()) },
			{ "Clinical",new ActionList("M-G",_arrayGroupTwo,AskedRight.Give(ClinicalActions.Actions.Concat(ClinicalChartActions.Actions).Concat(ClinicalEhrActions.Actions)
				.Concat(ClinicalSchoolActions.Actions),ClinicalRights.All,EnumPermType.ChartModule),AskedRight.Give(ClinicalActions.Races.Concat(ClinicalChartActions.Races),EnumPermType.ChartModule)) },
			{ "InsuranceSetup",new ActionList("M-F",_arrayGroupTwo,InsuranceSetupActions.Actions.Concat(InsuranceSetupFeesActions.Actions).Concat(InsuranceSetupListsActions.Actions)
				.Concat(InsuranceSetupListsActions.WholePractice).Concat(InsuranceSetupMaintenanceActions.Actions).ToArray(),
				InsuranceSetupActions.Races.Concat(InsuranceSetupFeesActions.Races).Concat(InsuranceSetupListsActions.Races).ToArray()) },
			{ "SetupLists",new ActionList("M-A",_arrayGroupTwo.Union(new[] { ApiArea.SetupLists }).ToArray(),SetupListsActions.Actions.Concat(SetupListsWholeActions.Actions).Concat(SetupListsOtherActions.Actions).Concat(SetupListsMoreActions.Actions).ToArray(),
				SetupListsActions.Races.Concat(SetupListsWholeActions.Races).ToArray()) },
			{ "Ledger",new ActionList("M-J",_arrayGroupTwo.Union(new[] { ApiArea.Ledger }).ToArray(),LedgerActions.Actions.Concat(LedgerPlansActions.Actions).Concat(LedgerChargesActions.Actions)
				.Concat(LedgerCardsActions.Actions).Concat(LedgerMaintenanceActions.Actions).Select(LedgerWindows.WithChangeBack).ToArray(),LedgerActions.Races) },
			{ "Accounting",new ActionList("M-L",_arrayGroupTwo.Union(new[] { ApiArea.Ledger,ApiArea.Accounting }).ToArray(),AccountingActions.Actions.Select(LedgerWindows.WithChangeBackOfAccounting).ToArray(),AccountingActions.Races) },
			{ "Security",new ActionList("M-K",_arrayGroupTwo.Union(new[] { ApiArea.Security }).ToArray(),SecurityActions.Actions,SecurityActions.Races) },
			{ "Claims",new ActionList(new[] { "claim","claimattach","claimcondcodelog","claimpayment","claimproc","claimsnapshot","claimtracking","claimvalcodelog","etrans","etrans835","etrans835attach","etransmessagetext" },_arrayGroupTwo.Union(new[] { ApiArea.Claims }).ToArray(),ClaimsActions.Actions.Concat(ClaimsPaymentsActions.Actions).Concat(ClaimsPaymentsActions.ActionsOfTransfers).Concat(ClaimsErasActions.Actions)
				.Concat(ClaimsOtherActions.Actions).Concat(ClaimsSendActions.Actions).Concat(ClaimsDailyActions.Actions).Concat(ClaimsLockActions.Actions).Concat(ClaimsMaintenanceActions.Actions).ToArray(),
				ClaimsActions.Races.Concat(ClaimsPaymentsActions.Races).Concat(ClaimsErasActions.Races).Concat(ClaimsSendActions.Races).Concat(ClaimsMaintenanceActions.Races).ToArray()) },
			{ "Maintenance",new ActionList(new[] { "maintfield","maintitem","maintrecord","maintrecordvalue","maintstep" },_arrayGroupTwo,MaintenanceAreaActions.Actions,Array.Empty<TrialRace>()) },
			{ "PatientMerge",new ActionList(new[] { "patient","patientlink" },_arrayGroupTwo,PatientMergeActions.Actions,PatientMergeActions.Races) },
			{ "CommOptOut",new ActionList(new[] { "commoptout" },_arrayGroupTwo,CommOptOutActions.Actions,Array.Empty<TrialRace>()) },
			{ "Statements",new ActionList(new[] { "dunning","ebill","famaging","statement","statementprod","stmtlink" },_arrayGroupTwo,StatementsActions.Actions,StatementsActions.Races) },
			{ "Email",new ActionList(new[] { "emailaddress","emailattach","emailautograph","emailmessage","emailmessageuid","emailtemplate" },_arrayGroupTwo.Union(new[] { ApiArea.Email }).ToArray(),
				EmailActions.Actions.Concat(EmailInboxActions.Actions).Select(EmailWindows.InAMailbox).Concat(EmailSetupActions.Actions).ToArray(),EmailActions.Races.Concat(EmailInboxActions.Races).ToArray()) { NeedsMail=true } },
			{ "Recalls",new ActionList(new[] { "recall","recalltrigger","recalltype" },_arrayGroupTwo,RecallsActions.Actions.Concat(RecallsAreaActions.Actions).ToArray(),RecallsActions.Races) },
		};

		public static IEnumerable<string> Areas => _dictLists.Keys;

		public static ActionList Get(string area) {
			return _dictLists[area];
		}

		///<summary>Before anything is written.</summary>
		public static void CheckMail(string area,ITrialPair trialPair) {
			if(Get(area).NeedsMail && trialPair.Mail==null) {
				throw new TrialRefusedException("The actions of "+area+" send mail, and this trial has no stand-in for the mail server (TrialMail in its settings file).");
			}
		}

		public static TrialAction Find(string area,string name) {
			return Get(area).Actions.Single(x => x.Name==name);
		}

		public static TrialRace FindRace(string area,string name) {
			return Get(area).Races.Single(x => x.Name==name);
		}

		///<summary>The tables the area writes.</summary>
		public static IReadOnlyCollection<string> GetTables(string area) {
			string track=Get(area).Track;
			return track=="" ? Get(area).Tables : Tsv.Read(RepoFile.Find("tests","ProjectFileTests","DirectWriters.tsv"),4).Where(x => x[0]==track).Select(x => x[1]).ToList();
		}
	}
}
