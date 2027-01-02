// ALERTS-ONE (docs/specs/consistency-fixes.md, section 4; owner, 2026-12-11: "one alert list, in the Alerts menu"): the program's alerts (alertitem,
// read per user in alertread) and the OpenPMS API's workflow alerts (open and acknowledged, the same for every user: owner, 2026-11-29, "All see,
// Setup acknowledges"; 2026-12-11, not filtered by Alert Categories) in one list, with no window: the Alerts menu's text, the rows of the Alerts
// window, the buttons each row allows, the selected row's detail, and where Open goes for a workflow alert (the API session's answer A4). Each
// alert stays where it is kept (the program's in the practice database, the API's in the API); the list joins them on screen only.
// CH-AUTO-2 (docs/specs/clearinghouse-automation-program.md, part C; owner, 2026-12-16, "Grow Alerts (Recommended)"): the list is the one work
// list. A workflow alert's Action (and the numbers in its ActionKeys) says where Open goes (GetOpenTarget); For says whom it waits for (the For
// column, GetForText), and Mine keeps the user's own (IsMine, GetMineAlerts: the user's provider through listWorkflowAlerts' ProvNum, and the user).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>Where a row of the Alerts window comes from.</summary>
	public enum AlertListKind {
		///<summary>The program's own (alertitem): read per user, deleted by those it allows.</summary>
		Program,
		///<summary>The OpenPMS API's workflow alert: the same for everyone, acknowledged and resolved with Workflow Setup.</summary>
		Workflow,
		///<summary>UPDATE-CHECK: this computer's own notice that a new version is available (UpdateCheck.GetNotice). Not stored: it goes when the
		///computer runs the published build. Open opens Help > Update.</summary>
		Computer,
	}

	///<summary>The Alerts window's buttons a row allows.</summary>
	[Flags]
	public enum AlertListActions {
		None=0,
		Open=1,
		MarkRead=2,
		ViewDetails=4,
		Delete=8,
		Acknowledge=16,
		Resolve=32,
	}

	///<summary>Where Open goes for a workflow alert, from its Kind and Resource.</summary>
	public enum AlertOpenKind {
		///<summary>It points nowhere the program opens: Open is disabled.</summary>
		None,
		///<summary>A payer's site needs a person (/clearinghouse/interventions/{n}): Payer Site Needs a Person (CH-INTERVENE's Respond).</summary>
		Intervention,
		///<summary>A delivery or a batch that failed (/clearinghouse/deliveries/{n}, /clearinghouse/batches/{n}): Claims to Send on Failed.</summary>
		ClaimsToSendFailed,
		///<summary>A payer (/clearinghouse/payers/{n}): Edit Payer.</summary>
		Payer,
		///<summary>A run or a job (/workflow/runs/{n}, /workflow/jobs/{n}): the Workflow window on Runs, the run (or the job's newest run) selected.
		///</summary>
		WorkflowRuns,
		///<summary>An alert that names only its job (no Resource the program knows): the job in Workflow Setup, as the Alerts tab's Open job did.</summary>
		WorkflowJob,
		///<summary>OS-ALERTS: a maintenance reminder (/maintitems/{n}): the maintenance board on the item.</summary>
		MaintItem,
		///<summary>OS-ALERTS: a stock alert (/supplies/{n}): Supply Inventory, its Supplies list on the supply.</summary>
		Supply,
		///<summary>OS-ALERTS: a radiology orders alert (/providers/{n}): the user's Radiology Order List.</summary>
		Provider,
		///<summary>OS-VENDOR: CareCredit's rows (/carecredit/responses, a batch's errors): CareCredit Transactions.</summary>
		CareCreditTransactions,
		///<summary>OS-VENDOR: a payment (/payments/{n}, a PaySimple ACH payment that failed): the payment.</summary>
		Payment,
		///<summary>OS-VENDOR: a program link (/programlinks/{n}, its credentials refused, a host key refused): its setup window.</summary>
		ProgramLink,
		///<summary>CH-AUTO-2: OpenDelivery, a held or failed delivery (ActionKeys.DeliveryNum): Claims to Send on the delivery's row.</summary>
		Delivery,
		///<summary>CH-AUTO-2: OpenMailing, a mailing to print (ActionKeys.MailingNum): Claims to Send's To mail on the mailing.</summary>
		Mailing,
		///<summary>CH-AUTO-2: OpenClaim (ActionKeys.ClaimNum): Edit Claim.</summary>
		Claim,
		///<summary>CH-AUTO-2: OpenEra, an ERA not posted (ActionKeys.EtransNum): the ERA's window.</summary>
		Era,
		///<summary>CH-AUTO-2: OpenTask, an unpaid claim's follow-up task (ActionKeys.TaskNum, not the alert's own TaskNum): the task.</summary>
		Task,
		///<summary>CH-AUTO-2: CompleteAttachments, a procedure waiting for its provider's attachments (ActionKeys.ProcNum, with its PatNum): CH-AUTO-3's
		///Attachments for the Claim.</summary>
		Attachments,
		//ALERT-OPEN (docs/specs/alert-open-targets.md): OpenSetup's windows (ActionKeys.SetupWindow), OpenAppointment and OpenPatient.
		///<summary>ALERT-OPEN: SetupWindow Clearinghouses, the Clearinghouses window.</summary>
		SetupClearinghouses,
		///<summary>ALERT-OPEN: SetupWindow Clearinghouse, Edit Clearinghouse on the practice's row ActionKeys.ClearinghouseNum.</summary>
		SetupClearinghouse,
		///<summary>ALERT-OPEN: SetupWindow ClearinghousePayers, Payers (as Setup > Family / Insurance > Payer IDs).</summary>
		SetupClearinghousePayers,
		///<summary>ALERT-OPEN: SetupWindow WorkflowSetup, Workflow Setup on Jobs, on the job ActionKeys.JobNum when it is given.</summary>
		SetupWorkflow,
		///<summary>ALERT-OPEN: SetupWindow ElectronicBilling, Electronic Billing (the statement service).</summary>
		SetupElectronicBilling,
		///<summary>ALERT-OPEN: SetupWindow PreferencesAccount, Preferences on Account - General.</summary>
		SetupPreferencesAccount,
		///<summary>ALERT-OPEN: SetupWindow PreferencesFamily, Preferences on Family - General.</summary>
		SetupPreferencesFamily,
		///<summary>ALERT-OPEN: SetupWindow ScheduledProcesses, Scheduled Processes.</summary>
		SetupScheduledProcesses,
		///<summary>ALERT-OPEN: SetupWindow PaymentTypes, Definitions on Payment Types.</summary>
		SetupPaymentTypes,
		///<summary>ALERT-OPEN: SetupWindow PracticeInfo, Practice.</summary>
		SetupPracticeInfo,
		///<summary>ALERT-OPEN: SetupWindow Providers, Providers with no provider selected.</summary>
		SetupProviders,
		///<summary>ALERT-OPEN: SetupWindow Carrier, Edit Carrier on ActionKeys.CarrierNum.</summary>
		SetupCarrier,
		///<summary>ALERT-OPEN: SetupWindow CommunicationSettings, Setup > CRM's settings.</summary>
		SetupCommunicationSettings,
		///<summary>ALERT-OPEN: SetupWindow HieSetup, HIE.</summary>
		SetupHie,
		///<summary>ALERT-OPEN: SetupWindow FrontDeskDevices, Front Desk Devices on its PINs tab.</summary>
		SetupFrontDeskDevices,
		///<summary>ALERT-OPEN: SetupWindow EmailAddress, Edit Email Address on ActionKeys.EmailAddressNum.</summary>
		SetupEmailAddress,
		///<summary>ALERT-OPEN: SetupWindow TimeSynchronization, Time Synchronization.</summary>
		SetupTimeSynchronization,
		///<summary>ALERT-OPEN: OpenAppointment (ActionKeys.AptNum), Edit Appointment with its patient selected.</summary>
		Appointment,
		///<summary>ALERT-OPEN: OpenPatient (ActionKeys.PatNum), the Account module on the patient.</summary>
		Patient,
		///<summary>PAYER-FREQ (docs/specs/payer-history-frequencies.md, section 1.1): OpenTreatPlan (ActionKeys.PatNum; AptNum names the appointment
		///it is about), the Treatment Plan module on the patient's active plan.</summary>
		TreatPlan,
		///<summary>PAYER-FREQ (section 1.2): SetupWindow PreferencesTreatPlan, Preferences on the Treatment Plan page where Freq Limit is.</summary>
		SetupPreferencesTreatPlan,
		///<summary>MOVE-PRACTICE (docs/specs/move-an-existing-practice.md, section 5.2): SetupWindow WindowsAccounts, Windows Accounts.</summary>
		SetupWindowsAccounts,
		///<summary>MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): a card transaction (/cardtransactions/{n}): Card Transactions on its row.</summary>
		CardTransaction,
		///<summary>MA-ROUTE-LEDGER: a recurring charge that nobody knows (/recurringcharges/{n}): Card Transactions on its row.</summary>
		RecurringChargeInDoubt,
		///<summary>MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md): a save of the ledger that stopped (/ledgersaves/{n}): Card Transactions on its row.</summary>
		LedgerSave,
		///<summary>MA-ROUTE-LEDGER (docs/specs/charges-not-finished.md): a run of finance, billing or late charges that did not get to its end (Code charges_stopped.{n}): Charges Not Finished on the run.
		///</summary>
		ChargeRun,
		///<summary>READS-L1 (docs/specs/api-quickbooks-online.md): nobody knows whether QuickBooks Online has a deposit (Code quickbooks_send_in_doubt.{n}): Edit Deposit Slip on it.</summary>
		Deposit,
		///<summary>READS-L1: nobody knows whether a postcard order was placed (Code postcards_order_in_doubt.{n}): Postcards on the order's clinic, where it is the first one.</summary>
		PostcardOrder,
		///<summary>READS-L1: the client certificate for prescription monitoring ends soon (Code pdmp_certificate_ends.{clinic}, 0 the default): Client Certificate of that clinic.</summary>
		PdmpCertificate,
		///<summary>OpenMedLab (ActionKeys.MedLabNum), or the resource /medlabs/{n}: Medical Lab Edit on that lab, with its patient selected.</summary>
		MedLab,
		///<summary>OpenHl7Message (ActionKeys.HL7MsgNum), or the resource /hl7msgs/{n}: HL7 Messages on that message, where it is read or sent again.</summary>
		Hl7Message,
	}

	///<summary>ALERT-OPEN (docs/specs/alert-open-targets.md, "Tabs by what to do"; owner, 2026-12-19, "By what to do"): the Alerts window's tabs,
	///in their order. An alert is on the tab of the window its Open opens; All lists every row.</summary>
	public enum AlertListTab {
		All,
		Claims,
		PatientsAppointments,
		Setup,
		JobsSystem,
	}

	///<summary>Where Open goes: the kind, the number it names (the intervention, the delivery or batch, the payer, the run, the job) and, for Runs,
	///the job whose newest run is selected when no run is named.</summary>
	public sealed class AlertOpenTarget {
		public static readonly AlertOpenTarget None=new AlertOpenTarget(AlertOpenKind.None,0,0);

		public AlertOpenKind Kind { get; }
		public long Num { get; }
		public long JobNum { get; }
		///<summary>CH-AUTO-2: the patient the action's numbers name (ActionKeys.PatNum), 0 when none.</summary>
		public long PatNum { get; }
		///<summary>PostcardOrder: the clinic of the alert, null when it names none.</summary>
		public long? ClinicNum { get; }

		public AlertOpenTarget(AlertOpenKind alertOpenKind,long num,long jobNum,long patNum=0,long? clinicNum=null) {
			Kind=alertOpenKind;
			Num=num;
			JobNum=jobNum;
			PatNum=patNum;
			ClinicNum=clinicNum;
		}

		///<summary>The window Open goes to, for the line under the Open button ("Window to open: ...").</summary>
		public string WindowName {
			get {
				switch(Kind) {
					case AlertOpenKind.Intervention:
						return "Payer Site Needs a Person";
					case AlertOpenKind.ClaimsToSendFailed:
						return "Claims to Send, Failed";
					case AlertOpenKind.Payer:
						return "Edit Payer";
					case AlertOpenKind.WorkflowRuns:
						return "Workflow, Runs";
					case AlertOpenKind.WorkflowJob:
						return "Workflow Setup, the job";
					case AlertOpenKind.MaintItem:
						return "Maintenance";
					case AlertOpenKind.Supply:
						return "Supply Inventory";
					case AlertOpenKind.Provider:
						return "Radiology Order List";
					case AlertOpenKind.CareCreditTransactions:
						return "CareCredit Transactions";
					case AlertOpenKind.CardTransaction:
					case AlertOpenKind.RecurringChargeInDoubt:
					case AlertOpenKind.LedgerSave:
						return "Card Transactions";
					case AlertOpenKind.ChargeRun:
						return "Charges Not Finished";
					case AlertOpenKind.Deposit:
						return "Edit Deposit Slip";
					case AlertOpenKind.PostcardOrder:
						return "Postcards";
					case AlertOpenKind.PdmpCertificate:
						return "Client Certificate";
					case AlertOpenKind.Payment:
						return "the payment";
					case AlertOpenKind.ProgramLink:
						return "the program link's setup";
					case AlertOpenKind.Delivery:
						return "Claims to Send, the claim";
					case AlertOpenKind.Mailing:
						return "Claims to Send, To mail";
					case AlertOpenKind.Claim:
						return "Edit Claim";
					case AlertOpenKind.Era:
						return "the ERA";
					case AlertOpenKind.Task:
						return "the task";
					case AlertOpenKind.Attachments:
						return "Attachments for the Claim";
					//ALERT-OPEN: a comma parts the window from its page, tab or record ("Window to open:" breaks the line after it)
					case AlertOpenKind.SetupClearinghouses:
						return "Clearinghouses";
					case AlertOpenKind.SetupClearinghouse:
						return "Edit Clearinghouse";
					case AlertOpenKind.SetupClearinghousePayers:
						return "Payers";
					case AlertOpenKind.SetupWorkflow:
						return "Workflow Setup, Jobs";//on the job when JobNum is given (the design's second column)
					case AlertOpenKind.SetupElectronicBilling:
						return "Electronic Billing";
					case AlertOpenKind.SetupPreferencesAccount:
						return "Preferences, Account - General";
					case AlertOpenKind.SetupPreferencesFamily:
						return "Preferences, Family - General";
					case AlertOpenKind.SetupScheduledProcesses:
						return "Scheduled Processes";
					case AlertOpenKind.SetupPaymentTypes:
						return "Definitions, Payment Types";
					case AlertOpenKind.SetupPracticeInfo:
						return "Practice";
					case AlertOpenKind.SetupProviders:
						return "Providers";
					case AlertOpenKind.SetupCarrier:
						return "Edit Carrier";
					case AlertOpenKind.SetupCommunicationSettings:
						return "CRM settings";
					case AlertOpenKind.SetupHie:
						return "HIE";
					case AlertOpenKind.SetupFrontDeskDevices:
						return "Front Desk Devices, PINs";
					case AlertOpenKind.SetupWindowsAccounts:
						return "Windows Accounts";
					case AlertOpenKind.SetupEmailAddress:
						return "Edit Email Address";
					case AlertOpenKind.SetupTimeSynchronization:
						return "Time Synchronization";
					case AlertOpenKind.Appointment:
						return "Edit Appointment";
					case AlertOpenKind.Patient:
						return "the patient's Account";
					case AlertOpenKind.TreatPlan:
						return "Treatment Plan";
					case AlertOpenKind.SetupPreferencesTreatPlan:
						return "Preferences, Treat Plan - General";
					case AlertOpenKind.MedLab:
						return "Medical Lab Edit";
					case AlertOpenKind.Hl7Message:
						return "HL7 Messages";
				}
				return "";
			}
		}
	}

	///<summary>OS-ALERTS: the signed-in user, for the workflow alerts that have a recipient (RecipientUserNum, RecipientUserGroupNum,
	///RecipientPermission; the specification's features AlertRecipients and PermissionRecipients): the user's number, the user groups they belong to,
	///the program's own permission check, and the names the detail shows.</summary>
	public sealed class AlertRecipientCaller {
		public long UserNum { get; }
		public HashSet<long> UserGroupNums { get; }
		private readonly Func<EnumPermType,bool> _funcIsAuthorized;
		///<summary>A user group's name for the detail ("" when it has none).</summary>
		public Func<long,string> FuncUserGroupName { get; set; }=x => "#"+x.ToString(CultureInfo.InvariantCulture);
		///<summary>A permission's name for the detail.</summary>
		public Func<EnumPermType,string> FuncPermissionName { get; set; }=x => x.ToString();
		///<summary>CH-AUTO-2: the provider the user is linked to (userod.ProvNum), 0 when none: Mine lists the work-list entries for it.</summary>
		public long ProvNum { get; set; }
		///<summary>CH-AUTO-2: a provider's abbreviation for the For column ("" when it has none).</summary>
		public Func<long,string> FuncProviderAbbr { get; set; }=x => "#"+x.ToString(CultureInfo.InvariantCulture);
		///<summary>CH-AUTO-2: a user's name for the For column ("" when it has none).</summary>
		public Func<long,string> FuncUserName { get; set; }=x => "#"+x.ToString(CultureInfo.InvariantCulture);

		public AlertRecipientCaller(long userNum,IEnumerable<long> enumerableUserGroupNums,Func<EnumPermType,bool> funcIsAuthorized) {
			UserNum=userNum;
			UserGroupNums=new HashSet<long>(enumerableUserGroupNums);
			_funcIsAuthorized=funcIsAuthorized;
		}

		///<summary>Whether the user holds the permission an alert names (an EnumPermType name, as WorkflowAccess maps the API's names): the program's own
		///check. A name this build does not have is held by nobody.</summary>
		public bool HoldsPermission(string? name) {
			return WorkflowAccess.TryGetPermission((name??"").Trim(),out EnumPermType enumPermType) && _funcIsAuthorized(enumPermType);
		}
	}

	///<summary>One row of the Alerts window: its cells and the alert behind it.</summary>
	public sealed class AlertListRow {
		public AlertListKind Kind { get; set; }
		///<summary>Alert #: the program's row number as Open Dental shows it, or "W" and the workflow alert's number.</summary>
		public string Number { get; set; }="";
		///<summary>Read: "X" when this user read the program's alert, "Ack" once a workflow alert is acknowledged, else "".</summary>
		public string Read { get; set; }="";
		///<summary>From: Program or Workflow.</summary>
		public string From { get; set; }="";
		///<summary>CH-AUTO-2: For, whom a workflow alert waits for (the provider's abbreviation, the user's name); "" when anyone may act.</summary>
		public string For { get; set; }="";
		public string Description { get; set; }="";
		///<summary>An open workflow alert of severity Error: drawn in the danger colour, as the Workflow window's Alerts tab did.</summary>
		public bool IsDanger { get; set; }
		public AlertItem? AlertItem { get; set; }
		public WorkflowAlert? WorkflowAlert { get; set; }
		///<summary>NAMES: a program alert's description as stored, with its numbers (Description has the names).</summary>
		public string DescriptionStored { get; set; }="";
	}

	///<summary>What the Alerts menu shows: the text after "Alerts", whether it is red, and the line the Alerts window shows about the API's alerts
	///("" when there is nothing to say).</summary>
	public sealed class AlertMenuText {
		public string Suffix { get; }
		public bool IsRed { get; }
		public string WindowLine { get; }

		public AlertMenuText(string suffix,bool isRed,string windowLine) {
			Suffix=suffix;
			IsRed=isRed;
			WindowLine=windowLine;
		}
	}

	///<summary>The workflow alerts as the Alerts window read them, or why they could not be read.</summary>
	public sealed class AlertWorkflowRead {
		public List<WorkflowAlert> ListAlerts { get; }=new List<WorkflowAlert>();
		///<summary>Why they could not be read (or that there are more than shown); "" when all were read.</summary>
		public string Problem { get; set; }="";
		///<summary>The session has ended: the window says "sign in again" and the menu stops counting the API's alerts until the next sign-in.</summary>
		public bool IsEnded { get; set; }
		///<summary>What the user may do, from the capabilities read for it (null when they could not be read); its permissions are checked when asked.
		///</summary>
		public WorkflowAccess? Access { get; set; }
		///<summary>The practice's time zone from the capabilities (null when they could not be read).</summary>
		public WorkflowTime? Time { get; set; }
	}

	///<summary>What the Alerts window needs for the workflow alerts, from the main window: what the user may do, the practice's time, the users' names,
	///the read (on a background thread) and the acknowledge or resolve (on the UI thread: it asks for the note and saves off the UI thread). Null
	///when the API does not serve workflow alerts.</summary>
	public sealed class AlertListWorkflow {
		public WorkflowAccess Access { get; set; }=new WorkflowAccess(new HashSet<string>(),x => false);
		public WorkflowTime Time { get; set; }=WorkflowTime.Utc;
		public Func<long?,string> FuncUserName { get; set; }=x => x==null ? "" : "#"+x.Value.ToString(CultureInfo.InvariantCulture);
		///<summary>Reads the open and acknowledged workflow alerts; called on a background thread.</summary>
		public Func<AlertWorkflowRead> FuncRead { get; set; }=() => new AlertWorkflowRead();
		///<summary>CH-AUTO-2: reads the open and acknowledged workflow alerts for a provider (listWorkflowAlerts' ProvNum), for Mine; called on a
		///background thread, after FuncRead.</summary>
		public Func<long,AlertWorkflowRead> FuncReadProvider { get; set; }=x => new AlertWorkflowRead();
		///<summary>Acknowledges (false) or resolves (true) the alerts with one optional note; on the UI thread. True when they were.</summary>
		public Func<List<WorkflowAlert>,bool,bool> FuncAct { get; set; }=(x,y) => false;
		///<summary>NAMES: reads the names of the records the alerts name (RecordNameReader.ReadAsSeen), called off the UI thread; none by default.</summary>
		public Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> FuncReadNames { get; set; }=x => RecordNameBook.Empty;
		///<summary>The menu's line about the API's alerts when the window opens (the poll could not read them, or the session ended).</summary>
		public string LineFirst { get; set; }="";
		///<summary>READS-L5: what to say when there is nothing to say about the alerts themselves (ApiStreamWatch.Line).</summary>
		public Func<string> FuncLineStream { get; set; }=() => "";
		///<summary>OS-ALERTS: the signed-in user, for the alerts with a recipient (who sees them, who may acknowledge them). Null: only the alerts with
		///no recipient are shown.</summary>
		public AlertRecipientCaller? Caller { get; set; }
	}

	///<summary>The one alert list (ALERTS-ONE).</summary>
	public static class AlertList {
		public const string FromProgram="Program";
		public const string FromWorkflow="Workflow";
		///<summary>UPDATE-CHECK: the From of this computer's own notice.</summary>
		public const string FromComputer="This computer";
		public const string ReadAcknowledged="Ack";
		public const string LineReading="Reading the OpenPMS API's workflow alerts...";
		public const string LineMore="The OpenPMS API has more workflow alerts than shown here.";
		public const string LineCouldNotRead="The OpenPMS API's workflow alerts could not be read: ";
		public const string LineAnswerUnreadable="The OpenPMS API's workflow alerts could not be read: its answer could not be used.";
		public const string RefusalAcknowledge="Acknowledging a workflow alert needs Workflow Setup, unless the alert is for you, a user group of yours or a "
			+"permission you hold.";
		public const string RefusalResolve="Resolving a workflow alert needs Workflow Setup.";
		public const string RefusalResolvesItself="A maintenance reminder or a stock alert is not resolved by hand: it goes away by itself once the work is "
			+"done (the maintenance recorded, the stock received or counted).";
		public const string NoteAcknowledge="(Delete or Mark Read)";
		public const string NoteAcknowledgeWorkflow="(for everyone)";
		///<summary>OS-ALERTS: one alert shared by a user group or a permission's holders: acknowledging it acknowledges it for all of them.</summary>
		public const string NoteAcknowledgeShared="(for all it is for)";
		///<summary>UPDATE-CHECK: under the disabled Acknowledge for this computer's notice: it goes by itself.</summary>
		public const string NoteAcknowledgeComputer="(goes after the update)";
		///<summary>OS-ALERTS: the kinds the API resolves only by itself (resolveWorkflowAlert answers 409 resolves_itself).</summary>
		public const string KindReminder="Reminder";
		public const string KindStock="Stock";
		///<summary>CH-AUTO-2: the work list's actions (WorkflowAlert.Action, the specification's enum).</summary>
		public const string ActionOpenDelivery="OpenDelivery";
		public const string ActionOpenMailing="OpenMailing";
		public const string ActionOpenClaim="OpenClaim";
		public const string ActionOpenEra="OpenEra";
		public const string ActionOpenTask="OpenTask";
		public const string ActionCompleteAttachments="CompleteAttachments";
		///<summary>ALERT-OPEN: the actions added 2026-12-19 within v1 (OpenPMS-Dental-API 7b3811e, b63bd9c).</summary>
		public const string ActionOpenSetup="OpenSetup";
		public const string ActionOpenAppointment="OpenAppointment";
		public const string ActionOpenPatient="OpenPatient";
		///<summary>PAYER-FREQ: the action added 2026-12-19 within v1 (OpenPMS-Dental-API c292bee): the patient's treatment plan.</summary>
		public const string ActionOpenTreatPlan="OpenTreatPlan";
		///<summary>alert-open-targets.md, "OpenMedLab": a medical lab whose message has another name or birth date than its chart.</summary>
		public const string ActionOpenMedLab="OpenMedLab";
		///<summary>An HL7 message that could not be taken or sent (docs/specs/api-hl7.md, section 4.4).</summary>
		public const string ActionOpenHl7Message="OpenHl7Message";
		///<summary>ALERT-OPEN: ActionKeys.SetupWindow's values (the specification's enum) and the kind each opens; compared exactly.</summary>
		public static readonly IReadOnlyDictionary<string,AlertOpenKind> DictSetupWindows=new Dictionary<string,AlertOpenKind>(StringComparer.Ordinal) {
			{ "Clearinghouses",AlertOpenKind.SetupClearinghouses },
			{ "Clearinghouse",AlertOpenKind.SetupClearinghouse },
			{ "ClearinghousePayers",AlertOpenKind.SetupClearinghousePayers },
			{ "WorkflowSetup",AlertOpenKind.SetupWorkflow },
			{ "ElectronicBilling",AlertOpenKind.SetupElectronicBilling },
			{ "PreferencesAccount",AlertOpenKind.SetupPreferencesAccount },
			{ "PreferencesFamily",AlertOpenKind.SetupPreferencesFamily },
			{ "ScheduledProcesses",AlertOpenKind.SetupScheduledProcesses },
			{ "PaymentTypes",AlertOpenKind.SetupPaymentTypes },
			{ "PracticeInfo",AlertOpenKind.SetupPracticeInfo },
			{ "Providers",AlertOpenKind.SetupProviders },
			{ "Carrier",AlertOpenKind.SetupCarrier },
			{ "CommunicationSettings",AlertOpenKind.SetupCommunicationSettings },
			{ "HieSetup",AlertOpenKind.SetupHie },
			{ "FrontDeskDevices",AlertOpenKind.SetupFrontDeskDevices },
			{ "EmailAddress",AlertOpenKind.SetupEmailAddress },
			{ "TimeSynchronization",AlertOpenKind.SetupTimeSynchronization },
			{ "PreferencesTreatPlan",AlertOpenKind.SetupPreferencesTreatPlan },//PAYER-FREQ (c292bee)
			{ "WindowsAccounts",AlertOpenKind.SetupWindowsAccounts },//MOVE-PRACTICE
		};
		///<summary>ALERT-OPEN: the tabs' names, in AlertListTab's order.</summary>
		public static readonly IReadOnlyList<string> ListTabNames=new[] { "All","Claims","Patients and appointments","Setup","Jobs and system" };
		///<summary>CH-AUTO-2: Mine's line when the provider's own read failed (the list read for everyone is filtered instead).</summary>
		public const string LineMineCouldNotRead="Your provider's workflow alerts could not be read on their own; Mine shows those read with the others: ";
		private static readonly Regex _regexResource=new Regex(@"^(?:/api/v1)?/(clearinghouse/deliveries|clearinghouse/batches|clearinghouse/payers|workflow/runs"
			+@"|workflow/jobs|maintitems|supplies|providers|medlabs|hl7msgs)/([1-9][0-9]{0,18})$",RegexOptions.CultureInvariant);
		///<summary>OS-VENDOR: the program links' resources (a payment, a program link, CareCredit's rows with or without a row's number).</summary>
		///<summary>NAMES: a Resource naming one record of the practice (/claims/{n}, /patients/{n}, ...).</summary>
		private static readonly Regex _regexResourceRecord=new Regex(@"^(?:/api/v1)?/(claims|patients|appointments|procedures|tasks|payments|clearinghouse/deliveries|clearinghouse/mailings|supplies)/([1-9][0-9]{0,18})$",
			RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
		private static readonly Regex _regexResourceVendor=new Regex(@"^(?:/api/v1)?/(?:(payments|programlinks)/([1-9][0-9]{0,18})"
			+@"|(carecredit/responses)(?:/[1-9][0-9]{0,18})?)$",RegexOptions.CultureInvariant);
		private static readonly Regex _regexChargesStopped=new Regex(@"\Acharges_stopped\.([1-9][0-9]{0,17})\z",RegexOptions.CultureInvariant);
		private static readonly Regex _regexServerLink=new Regex(@"\A(quickbooks_send_in_doubt|postcards_order_in_doubt|pdmp_certificate_ends)\.(0|[1-9][0-9]{0,17})\z",RegexOptions.CultureInvariant);
		private static readonly Regex _regexResourceCard=new Regex(@"^(?:/api/v1)?/(cardtransactions|recurringcharges|ledgersaves)/([1-9][0-9]{0,18})$",RegexOptions.CultureInvariant);

		///<summary>The program's unread alerts for the menu: the items less the ones this user read, as Open Dental counts them (never below 0).</summary>
		public static int GetProgramUnread(int countAlertItems,int countAlertReads) {
			return Math.Max(0,countAlertItems-countAlertReads);
		}

		///<summary>The numbers of the alerts a shown one stands for: equal alerts are shown as one, with all their numbers in its TagOD.</summary>
		public static List<long> GetAlertItemNums(AlertItem alertItem) {
			return alertItem.TagOD is List<long> listAlertItemNums && listAlertItemNums.Count>0 ? listAlertItemNums.ToList() : new List<long> { alertItem.AlertItemNum };
		}

		///<summary>The read marks of the shown alerts, one for each that is read. Of equal alerts shown as one, all must be read: a new one makes it unread again.
		///listAlertReads are the user's marks for every number of GetAlertItemNums.</summary>
		public static List<AlertRead> GetReadsOfShown(IEnumerable<AlertItem> enumerableAlertItems,IList<AlertRead> listAlertReads) {
			List<AlertRead> listAlertReadsShown=new List<AlertRead>();
			foreach(AlertItem alertItem in enumerableAlertItems) {
				AlertRead? alertRead=listAlertReads.FirstOrDefault(x => x.AlertItemNum==alertItem.AlertItemNum);
				if(alertRead!=null && GetAlertItemNums(alertItem).All(x => listAlertReads.Any(y => y.AlertItemNum==x))) {
					listAlertReadsShown.Add(alertRead);
				}
			}
			return listAlertReadsShown;
		}

		///<summary>Alerts (n): the program's unread alerts plus the API's open ones ("99+" over 99, or when the API has more than a page); the program's
		///followed by "?" when the API's could not be read or the session ended (the window says why). Off (no address, the alert check off, before the
		///first answer) and NotServed count the program's alone. Red when n is above 0, and while the API's alerts are not known. READS-L5: lineStream (ApiStreamWatch.Line), when not "",
		///is a reason for the "?" too, and the window's line unless the API's alerts have one of their own.</summary>
		public static AlertMenuText GetMenuText(int programUnread,WorkflowAlertStatus workflowAlertStatus,string lineStream="") {
			int unread=Math.Max(0,programUnread);
			switch(workflowAlertStatus.State) {
				case WorkflowAlertMonitorState.Counted: {
					int total=unread+Math.Max(0,workflowAlertStatus.Count);
					string count=workflowAlertStatus.IsMore || total>99 ? "99+" : total.ToString(CultureInfo.CurrentCulture);
					if(lineStream!="") {
						return new AlertMenuText(" ("+count+"?)",true,lineStream);
					}
					return new AlertMenuText(" ("+count+")",total>0,"");
				}
				case WorkflowAlertMonitorState.Failed: {
					string message=WorkflowView.Clean(workflowAlertStatus.Message,300);
					return new AlertMenuText(" ("+Format(unread)+"?)",true,message=="" ? LineCouldNotRead.TrimEnd(' ',':')+"." : LineCouldNotRead+message);
				}
				case WorkflowAlertMonitorState.Ended:
					return new AlertMenuText(" ("+Format(unread)+"?)",true,ApiSession.MessageEnded);
			}
			if(lineStream!="") {
				return new AlertMenuText(" ("+Format(unread)+"?)",true,lineStream);
			}
			return new AlertMenuText(" ("+Format(unread)+")",unread>0,"");
		}

		private static string Format(int count) {
			return count>99 ? "99+" : count.ToString(CultureInfo.CurrentCulture);
		}

		///<summary>OS-ALERTS: the alert names a recipient (a user, a user group or a permission's holders).</summary>
		public static bool HasRecipient(WorkflowAlert workflowAlert) {
			return (workflowAlert.RecipientUserNum??0)>0 || (workflowAlert.RecipientUserGroupNum??0)>0
				|| !string.IsNullOrWhiteSpace(workflowAlert.RecipientPermission);
		}

		///<summary>OS-ALERTS: whether the alert is for the user: one with no recipient is for everyone; otherwise it is for the user it names, the members
		///of the user group it names, or the holders of the permission it names (the program's own check). Without a caller only the alerts with no
		///recipient are.</summary>
		public static bool IsForCaller(WorkflowAlert workflowAlert,AlertRecipientCaller? alertRecipientCaller) {
			if(!HasRecipient(workflowAlert)) {
				return true;
			}
			return IsRecipient(workflowAlert,alertRecipientCaller);
		}

		///<summary>OS-ALERTS: the alert has a recipient and the user is it (the user, a member of the group, a holder of the permission). A recipient may
		///acknowledge its alert without Workflow Setup.</summary>
		public static bool IsRecipient(WorkflowAlert workflowAlert,AlertRecipientCaller? alertRecipientCaller) {
			if(alertRecipientCaller==null) {
				return false;
			}
			if((workflowAlert.RecipientUserNum??0)>0) {
				return workflowAlert.RecipientUserNum==alertRecipientCaller.UserNum;
			}
			if((workflowAlert.RecipientUserGroupNum??0)>0) {
				return alertRecipientCaller.UserGroupNums.Contains(workflowAlert.RecipientUserGroupNum!.Value);
			}
			if(!string.IsNullOrWhiteSpace(workflowAlert.RecipientPermission)) {
				return alertRecipientCaller.HoldsPermission(workflowAlert.RecipientPermission);
			}
			return false;
		}

		///<summary>OS-ALERTS: one alert shared by a user group or by a permission's holders: the first acknowledgement counts for all of them.</summary>
		public static bool IsShared(WorkflowAlert workflowAlert) {
			return (workflowAlert.RecipientUserNum??0)<=0
				&& ((workflowAlert.RecipientUserGroupNum??0)>0 || !string.IsNullOrWhiteSpace(workflowAlert.RecipientPermission));
		}

		///<summary>OS-ALERTS: a kind the API resolves only by itself, when the work is done (Reminder, Stock).</summary>
		public static bool IsResolvedOnlyByItself(WorkflowAlert workflowAlert) {
			return workflowAlert.Kind==KindReminder || workflowAlert.Kind==KindStock;
		}

		///<summary>The rows: the program's alerts in their order (Alert # their place, Read "X" when this user read them, the description as the window
		///words it), then the workflow alerts not resolved that are for this user (IsForCaller; OS-ALERTS), open ones first (the API's order kept
		///within each), as W and their number.</summary>
		public static List<AlertListRow> GetRows(IList<AlertItem> listAlertItems,IList<AlertRead> listAlertReads,IEnumerable<WorkflowAlert>? enumerableWorkflowAlerts,
			Func<AlertItem,string> funcProgramDescription,AlertRecipientCaller? alertRecipientCaller=null,RecordNameBook? recordNameBook=null)
		{
			List<AlertListRow> listRows=new List<AlertListRow>();
			HashSet<long> hashSetRead=new HashSet<long>(listAlertReads.Select(x => x.AlertItemNum));
			for(int i=0;i<listAlertItems.Count;i++) {
				AlertItem alertItem=listAlertItems[i];
				string description=funcProgramDescription(alertItem);
				listRows.Add(new AlertListRow { Kind=AlertListKind.Program,Number=(i+1).ToString(CultureInfo.CurrentCulture),
					Read=hashSetRead.Contains(alertItem.AlertItemNum) ? "X" : "",From=FromProgram,AlertItem=alertItem,DescriptionStored=description,
					//NAMES: "PatNum: 2" named, when the names were read
					Description=RecordNameText.Render(description,RecordNameText.FindLabelled(description),recordNameBook??RecordNameBook.Empty,isShort:true).Text });
			}
			if(enumerableWorkflowAlerts==null) {
				return listRows;
			}
			List<WorkflowAlert> listWorkflowAlerts=enumerableWorkflowAlerts.Where(x => x.State!="Resolved" && IsForCaller(x,alertRecipientCaller)).ToList();
			//Open first, then acknowledged (a stable sort keeps the API's order within each).
			foreach(WorkflowAlert workflowAlert in listWorkflowAlerts.Where(x => x.State=="Open").Concat(listWorkflowAlerts.Where(x => x.State!="Open"))) {
				listRows.Add(new AlertListRow { Kind=AlertListKind.Workflow,Number="W"+workflowAlert.AlertNum.ToString(CultureInfo.InvariantCulture),
					Read=workflowAlert.State=="Acknowledged" ? ReadAcknowledged : "",From=FromWorkflow,For=GetForText(workflowAlert,alertRecipientCaller),
					Description=GetWorkflowDescription(workflowAlert,recordNameBook??RecordNameBook.Empty),
					IsDanger=workflowAlert.State=="Open" && workflowAlert.Severity=="Error",WorkflowAlert=workflowAlert });
			}
			return listRows;
		}

		///<summary>CH-AUTO-2: the For column: the provider's abbreviation (For.ProvNum), the user's name (For.UserNum), both when both are set; "" when
		///the alert names neither (anyone may act on it). Names come from the caller (the program's lists), cleaned and bounded.</summary>
		public static string GetForText(WorkflowAlert workflowAlert,AlertRecipientCaller? alertRecipientCaller) {
			List<string> listParts=new List<string>();
			long provNum=workflowAlert.For?.ProvNum??0;
			long userNum=workflowAlert.For?.UserNum??0;
			if(provNum>0) {
				string abbr=alertRecipientCaller==null ? "#"+provNum.ToString(CultureInfo.InvariantCulture) : alertRecipientCaller.FuncProviderAbbr(provNum);
				listParts.Add(WorkflowView.Clean(abbr,30));
			}
			if(userNum>0) {
				string name=alertRecipientCaller==null ? "#"+userNum.ToString(CultureInfo.InvariantCulture) : alertRecipientCaller.FuncUserName(userNum);
				listParts.Add(WorkflowView.Clean(name,30));
			}
			return string.Join(", ",listParts.Where(x => x!=""));
		}

		///<summary>CH-AUTO-2: whether a workflow alert waits for the user: For names the user's provider (the user is linked to one) or the user.
		///</summary>
		public static bool IsMine(WorkflowAlert workflowAlert,AlertRecipientCaller? alertRecipientCaller) {
			if(alertRecipientCaller==null || workflowAlert.For==null) {
				return false;
			}
			long provNum=workflowAlert.For.ProvNum??0;
			long userNum=workflowAlert.For.UserNum??0;
			return (provNum>0 && provNum==alertRecipientCaller.ProvNum) || (userNum>0 && userNum==alertRecipientCaller.UserNum);
		}

		///<summary>CH-AUTO-2: Mine's workflow alerts: those of the list read for everyone, then those of the provider's read (listWorkflowAlerts with the
		///user's ProvNum; null when it was not read or failed) that the first list did not have, each kept only when it is the user's (IsMine: a server
		///that ignored ProvNum lists nobody else's here).</summary>
		public static List<WorkflowAlert> GetMineAlerts(IEnumerable<WorkflowAlert>? enumerableWorkflowAlerts,IEnumerable<WorkflowAlert>? enumerableProviderAlerts,
			AlertRecipientCaller? alertRecipientCaller)
		{
			List<WorkflowAlert> listMine=new List<WorkflowAlert>();
			HashSet<long> hashSetAlertNums=new HashSet<long>();
			foreach(WorkflowAlert workflowAlert in (enumerableWorkflowAlerts??Enumerable.Empty<WorkflowAlert>())
				.Concat(enumerableProviderAlerts??Enumerable.Empty<WorkflowAlert>()))
			{
				if(IsMine(workflowAlert,alertRecipientCaller) && hashSetAlertNums.Add(workflowAlert.AlertNum)) {
					listMine.Add(workflowAlert);
				}
			}
			return listMine;
		}

		///<summary>UPDATE-CHECK: the row of this computer's notice that a new version is available (UpdateCheck.GetNotice), shown first. Alert # is
		///blank: the notice is no stored alert and has no number.</summary>
		public static AlertListRow GetComputerRow(string notice) {
			return new AlertListRow { Kind=AlertListKind.Computer,Number="",Read="",From=FromComputer,Description=notice };
		}

		///<summary>NAMES (record-names.md, section 5): the records a workflow alert is about, from its keys (ActionKeys, then its Resource), the claim
		///first: each with the words that name it in the title or the detail ("claim 1234"), or none when the alert is about it without naming it.
		///</summary>
		public static List<RecordReference> GetReferences(WorkflowAlert workflowAlert) {
			List<(RecordKind kind,long num)> listKeys=new List<(RecordKind,long)>();
			WorkflowAlertActionKeys? workflowAlertActionKeys=workflowAlert.ActionKeys;
			void Add(RecordKind recordKind,long? num) {
				if(num!=null && num>0) {
					listKeys.Add((recordKind,num.Value));
				}
			}
			Add(RecordKind.Claim,workflowAlertActionKeys?.ClaimNum);
			Add(RecordKind.Appointment,workflowAlertActionKeys?.AptNum);
			(RecordKind kind,long num)? keyResource=GetResourceKey(workflowAlert.Resource);
			if(keyResource!=null) {
				Add(keyResource.Value.kind,keyResource.Value.num);
			}
			Add(RecordKind.Procedure,workflowAlertActionKeys?.ProcNum);
			Add(RecordKind.Task,workflowAlertActionKeys?.TaskNum);
			Add(RecordKind.Era,workflowAlertActionKeys?.EtransNum);
			Add(RecordKind.Delivery,workflowAlertActionKeys?.DeliveryNum);
			Add(RecordKind.Mailing,workflowAlertActionKeys?.MailingNum);
			Add(RecordKind.Patient,workflowAlertActionKeys?.PatNum);
			string text=(workflowAlert.Title??"")+"\n"+(workflowAlert.Detail??"");
			//The API's references when it sends them (section 8), then the keys they do not cover
			List<RecordReference> listReferencesApi=RecordNameText.FromApi(workflowAlert.References?.Select(x => ((string?)x.Kind,x.Num,(string?)x.Text,x.Name,x.Withheld)),text);
			return RecordNameText.Combine(listReferencesApi,text,listKeys);
		}

		///<summary>NAMES: the record a Resource names (/claims/{n}, /patients/{n}, /appointments/{n}, /procedures/{n}, /tasks/{n}, /payments/{n},
		////clearinghouse/deliveries/{n}, /clearinghouse/mailings/{n}, /supplies/{n}); null for any other.</summary>
		public static (RecordKind kind,long num)? GetResourceKey(string? resource) {
			Match match=(resource??"").Length<=80 ? _regexResourceRecord.Match(resource??"") : Match.Empty;
			if(!match.Success || !long.TryParse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out long num)) {
				return null;
			}
			switch(match.Groups[1].Value) {
				case "claims": return (RecordKind.Claim,num);
				case "appointments": return (RecordKind.Appointment,num);
				case "procedures": return (RecordKind.Procedure,num);
				case "tasks": return (RecordKind.Task,num);
				case "payments": return (RecordKind.Payment,num);
				case "clearinghouse/deliveries": return (RecordKind.Delivery,num);
				case "clearinghouse/mailings": return (RecordKind.Mailing,num);
				case "patients": return (RecordKind.Patient,num);
				case "supplies": return (RecordKind.Supply,num);
				default: return null;
			}
		}

		///<summary>NAMES: the records the program's own alerts name by a key's label ("PatNum: 2").</summary>
		public static List<(RecordKind kind,long num)> GetProgramRecords(IEnumerable<AlertItem> enumerableAlertItems) {
			return enumerableAlertItems.SelectMany(x => RecordNameText.FindLabelled(x.Description)).Select(x => (x.Kind,x.Num)).Distinct().ToList();
		}

		///<summary>NAMES: the names of the records the alerts are about: the OpenPMS API's names (References' Name) as they are, the rest read with
		///funcRead (RecordNameReader.ReadAsSeen, off the UI thread); a delivery or a mailing the API did not name named by its alert's claim.</summary>
		public static RecordNameBook ReadNames(IEnumerable<WorkflowAlert> enumerableWorkflowAlerts,Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> funcRead) {
			List<WorkflowAlert> listWorkflowAlerts=enumerableWorkflowAlerts.ToList();
			List<RecordReference> listReferences=listWorkflowAlerts.SelectMany(x => GetReferences(x)).ToList();
			if(listReferences.Count==0) {
				return RecordNameBook.Empty;
			}
			RecordNameBook recordNameBook=RecordNameText.ReadNames(listReferences,funcRead);
			foreach(WorkflowAlert workflowAlert in listWorkflowAlerts) {
				long claimNum=workflowAlert.ActionKeys?.ClaimNum??0;
				if(claimNum<=0) {
					continue;
				}
				RecordNameReader.NameSendingByClaim(recordNameBook,RecordKind.Delivery,workflowAlert.ActionKeys?.DeliveryNum??0,claimNum);
				RecordNameReader.NameSendingByClaim(recordNameBook,RecordKind.Mailing,workflowAlert.ActionKeys?.MailingNum??0,claimNum);
			}
			return recordNameBook;
		}

		///<summary>NAMES: a workflow alert's Description with its records named: the title's numbers replaced by the records' short names and, when
		///the title does not name the record the alert is about, that record after a colon ("An unpaid claim needs a follow-up: Sampleton, Alex,
		///06/10/2026, Example Dental Benefits (Info)").</summary>
		public static string GetWorkflowDescription(WorkflowAlert workflowAlert,RecordNameBook recordNameBook) {
			if(recordNameBook.Count==0) {
				return GetWorkflowDescription(workflowAlert);
			}
			List<RecordReference> listReferences=GetReferences(workflowAlert);
			string title=RecordNameText.Render(WorkflowView.CleanOneLine(workflowAlert.Title,200),listReferences,recordNameBook,isShort:true).Text;
			string subject=RecordNameText.GetSubject(listReferences,recordNameBook,title);
			if(subject!="") {
				title=title.TrimEnd('.',' ')+": "+subject;
			}
			return GetWorkflowDescription(workflowAlert,title);
		}

		///<summary>A workflow alert's Description: its title and, in brackets, its severity and how often it happened when more than once ("Claim delivery
		///failed (Error, 3 times)").</summary>
		public static string GetWorkflowDescription(WorkflowAlert workflowAlert) {
			return GetWorkflowDescription(workflowAlert,WorkflowView.CleanOneLine(workflowAlert.Title,200));//ALERT-OPEN: a break is a space
		}

		private static string GetWorkflowDescription(WorkflowAlert workflowAlert,string title) {
			List<string> listParts=new List<string>();
			string severity=WorkflowView.Words(workflowAlert.Severity);
			if(severity!="") {
				listParts.Add(severity);
			}
			if(workflowAlert.Occurrences>1) {
				listParts.Add(workflowAlert.Occurrences.ToString(CultureInfo.CurrentCulture)+" times");
			}
			return listParts.Count==0 ? title : title+" ("+string.Join(", ",listParts)+")";
		}

		///<summary>The buttons a row allows. A program alert: those its Actions name, as Open Dental enables them, and Acknowledge (delete or mark read).
		///A workflow alert: View Details; Open when it points somewhere the program opens; Mark Read and Acknowledge while it is open and Resolve until
		///it is resolved, when the API serves them (the click says when the user may not: GetRefusal); never Delete (it is resolved, not deleted), and
		///no Resolve on a Reminder or Stock alert, which resolves only by itself (OS-ALERTS).</summary>
		public static AlertListActions GetActions(AlertListRow alertListRow,WorkflowAccess? workflowAccess) {
			AlertListActions alertListActions=AlertListActions.None;
			if(alertListRow.Kind==AlertListKind.Computer) {
				return AlertListActions.Open;//UPDATE-CHECK: Help > Update; nothing to read, acknowledge or delete
			}
			if(alertListRow.Kind==AlertListKind.Program) {
				ActionType actionType=alertListRow.AlertItem?.Actions??ActionType.None;
				if(actionType.HasFlag(ActionType.Delete)) {
					alertListActions|=AlertListActions.Delete;
				}
				if(actionType.HasFlag(ActionType.MarkAsRead)) {
					alertListActions|=AlertListActions.MarkRead;
				}
				if(actionType.HasFlag(ActionType.ShowItemValue)) {
					alertListActions|=AlertListActions.ViewDetails;
				}
				if(actionType.HasFlag(ActionType.OpenForm)) {
					alertListActions|=AlertListActions.Open;
				}
				return alertListActions|AlertListActions.Acknowledge;
			}
			WorkflowAlert? workflowAlert=alertListRow.WorkflowAlert;
			if(workflowAlert==null) {
				return alertListActions;
			}
			alertListActions|=AlertListActions.ViewDetails;
			if(GetOpenTarget(workflowAlert).Kind!=AlertOpenKind.None) {
				alertListActions|=AlertListActions.Open;
			}
			if(workflowAccess==null) {
				return alertListActions;
			}
			if(workflowAlert.State=="Open" && workflowAccess.IsServed(ApiOperations.AcknowledgeWorkflowAlert)) {
				alertListActions|=AlertListActions.MarkRead|AlertListActions.Acknowledge;
			}
			if(workflowAlert.State!="Resolved" && !IsResolvedOnlyByItself(workflowAlert) && workflowAccess.IsServed(ApiOperations.ResolveWorkflowAlert)) {
				alertListActions|=AlertListActions.Resolve;
			}
			return alertListActions;
		}

		///<summary>Why the user may not acknowledge (isResolve false) or resolve the workflow alerts, or "" when they may; the API checks it again.
		///Resolve: Workflow Setup, and never a Reminder or Stock alert (the API answers 409 resolves_itself). Acknowledge: Workflow Setup, or (OS-ALERTS)
		///every alert is one the user is a recipient of (the user it names, a member of its user group, a holder of its permission).</summary>
		public static string GetRefusal(WorkflowAccess workflowAccess,bool isResolve,IEnumerable<WorkflowAlert> enumerableWorkflowAlerts,
			AlertRecipientCaller? alertRecipientCaller)
		{
			List<WorkflowAlert> listWorkflowAlerts=enumerableWorkflowAlerts.ToList();
			if(isResolve) {
				if(listWorkflowAlerts.Any(IsResolvedOnlyByItself)) {
					return RefusalResolvesItself;
				}
				return workflowAccess.IsAllowed(ApiOperations.ResolveWorkflowAlert) ? "" : RefusalResolve;
			}
			if(workflowAccess.IsAllowed(ApiOperations.AcknowledgeWorkflowAlert)) {
				return "";
			}
			if(listWorkflowAlerts.Count>0 && listWorkflowAlerts.All(x => IsRecipient(x,alertRecipientCaller))) {
				return "";
			}
			return RefusalAcknowledge;
		}

		///<summary>The workflow alerts Acknowledge acts on among the selected rows: the open ones (one already acknowledged is left as it is).</summary>
		public static List<WorkflowAlert> GetToAcknowledge(IEnumerable<AlertListRow> enumerableRows) {
			return enumerableRows.Where(x => x.Kind==AlertListKind.Workflow && x.WorkflowAlert!=null && x.WorkflowAlert.State=="Open")
				.Select(x => x.WorkflowAlert!).ToList();
		}

		///<summary>The line under Acknowledge: what it does for the selected rows (the program's: delete or mark read; a workflow alert: for everyone;
		///OS-ALERTS: an alert of a user group or a permission's holders, for all it is for).</summary>
		public static string GetAcknowledgeNote(IEnumerable<AlertListRow> enumerableRows) {
			List<AlertListRow> listRows=enumerableRows.ToList();
			if(listRows.Count>0 && listRows.All(x => x.Kind==AlertListKind.Computer)) {
				return NoteAcknowledgeComputer;
			}
			if(listRows.Count>0 && listRows.All(x => x.Kind==AlertListKind.Workflow)) {
				if(listRows.Any(x => x.WorkflowAlert!=null && IsShared(x.WorkflowAlert))) {
					return NoteAcknowledgeShared;
				}
				return NoteAcknowledgeWorkflow;
			}
			return NoteAcknowledge;
		}

		///<summary>OS-ALERTS: who an alert with a recipient is for, for its detail ("" for an alert for everyone): you or the user; a user group or a
		///permission's holders, one alert whose first acknowledgement counts for all of them.</summary>
		public static string GetRecipientText(WorkflowAlert workflowAlert,AlertRecipientCaller? alertRecipientCaller,Func<long?,string> funcUserName) {
			if((workflowAlert.RecipientUserNum??0)>0) {
				if(alertRecipientCaller!=null && workflowAlert.RecipientUserNum==alertRecipientCaller.UserNum) {
					return "For you.";
				}
				return "For "+WorkflowView.Clean(funcUserName(workflowAlert.RecipientUserNum),60)+".";
			}
			if((workflowAlert.RecipientUserGroupNum??0)>0) {
				string name=alertRecipientCaller==null ? "" : WorkflowView.Clean(alertRecipientCaller.FuncUserGroupName(workflowAlert.RecipientUserGroupNum!.Value),60);
				return "For the user group"+(name=="" ? "" : " "+name)+": acknowledging it acknowledges it for all its members.";
			}
			if(!string.IsNullOrWhiteSpace(workflowAlert.RecipientPermission)) {
				string permission=WorkflowView.Clean(workflowAlert.RecipientPermission,60);
				if(alertRecipientCaller!=null && WorkflowAccess.TryGetPermission(permission,out EnumPermType enumPermType)) {
					permission=WorkflowView.Clean(alertRecipientCaller.FuncPermissionName(enumPermType),60);
				}
				return "For the users with "+permission+": acknowledging it acknowledges it for all of them.";
			}
			return "";
		}

		///<summary>Where Open goes for a workflow alert (the API session's answer A4): an intervention not resolved opens Payer Site Needs a Person; a
		///delivery or a batch, Claims to Send on Failed; a payer, Edit Payer; a run or a job, the Workflow window on Runs. An alert with no Resource the
		///program knows goes by its RunNum (Runs) or its JobNum (the job in Workflow Setup); None otherwise. The Resource is bounded and must be one
		///path with a positive number; anything else points nowhere.</summary>
		public static AlertOpenTarget GetOpenTarget(WorkflowAlert workflowAlert) {
			if(workflowAlert.State=="Resolved") {
				return AlertOpenTarget.None;
			}
			AlertOpenTarget? alertOpenTargetAction=GetOpenTargetByAction(workflowAlert);
			if(alertOpenTargetAction!=null) {
				return alertOpenTargetAction;
			}
			string code=workflowAlert.Code??"";
			Match matchCharges=Ledger.LedgerCalls.IsOn() && code.Length<=80 ? _regexChargesStopped.Match(code) : Match.Empty;//its Resource is the run, as of any job's
			if(matchCharges.Success) {
				return new AlertOpenTarget(AlertOpenKind.ChargeRun,long.Parse(matchCharges.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture),0);
			}
			AlertOpenTarget? alertOpenTargetServerLink=GetOpenTargetServerLink(code,workflowAlert.ClinicNum);
			if(alertOpenTargetServerLink!=null) {
				return alertOpenTargetServerLink;
			}
			long interventionNum=OpenPmsApiInterventions.GetInterventionNum(workflowAlert.Resource);
			if(interventionNum>0) {
				return new AlertOpenTarget(AlertOpenKind.Intervention,interventionNum,0);
			}
			string resource=workflowAlert.Resource??"";
			Match match=resource.Length<=80 ? _regexResource.Match(resource) : Match.Empty;
			if(match.Success && long.TryParse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out long num)) {
				switch(match.Groups[1].Value) {
					case "clearinghouse/deliveries":
					case "clearinghouse/batches":
						return new AlertOpenTarget(AlertOpenKind.ClaimsToSendFailed,num,0);
					case "clearinghouse/payers":
						return new AlertOpenTarget(AlertOpenKind.Payer,num,0);
					case "workflow/runs":
						return new AlertOpenTarget(AlertOpenKind.WorkflowRuns,num,Math.Max(0,workflowAlert.JobNum??0));
					case "workflow/jobs":
						return new AlertOpenTarget(AlertOpenKind.WorkflowRuns,0,num);
					case "maintitems":
						return new AlertOpenTarget(AlertOpenKind.MaintItem,num,0);
					case "supplies":
						return new AlertOpenTarget(AlertOpenKind.Supply,num,0);
					case "providers":
						return new AlertOpenTarget(AlertOpenKind.Provider,num,0);
					case "medlabs":
						return new AlertOpenTarget(AlertOpenKind.MedLab,num,0);
					case "hl7msgs":
						return new AlertOpenTarget(AlertOpenKind.Hl7Message,num,0);
				}
			}
			AlertOpenTarget? alertOpenTargetVendor=GetOpenTargetVendor(resource);
			if(alertOpenTargetVendor!=null) {
				return alertOpenTargetVendor;
			}
			if(workflowAlert.RunNum!=null && workflowAlert.RunNum>0) {
				return new AlertOpenTarget(AlertOpenKind.WorkflowRuns,workflowAlert.RunNum.Value,Math.Max(0,workflowAlert.JobNum??0));
			}
			if(workflowAlert.JobNum!=null && workflowAlert.JobNum>0) {
				return new AlertOpenTarget(AlertOpenKind.WorkflowJob,workflowAlert.JobNum.Value,workflowAlert.JobNum.Value);
			}
			return AlertOpenTarget.None;
		}

		///<summary>READS-L1: the alerts of the services that the server asks in place of the program, by their Code. Null for any other, and while the program asks them itself.</summary>
		private static AlertOpenTarget? GetOpenTargetServerLink(string code,long? clinicNum) {
			Match match=code.Length<=80 ? _regexServerLink.Match(code) : Match.Empty;
			if(!match.Success) {
				return null;
			}
			long num=long.Parse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture);
			switch(match.Groups[1].Value) {
				case "quickbooks_send_in_doubt":
					return num>0 && Ledger.QuickBooksOnlineCalls.IsOn() ? new AlertOpenTarget(AlertOpenKind.Deposit,num,0) : null;
				case "postcards_order_in_doubt":
					return num>0 && ProgramLinks.PostcardCalls.IsOn() ? new AlertOpenTarget(AlertOpenKind.PostcardOrder,num,0,clinicNum:clinicNum) : null;
				default:
					return Clinical.PdmpCalls.IsOn() ? new AlertOpenTarget(AlertOpenKind.PdmpCertificate,num,0) : null;
			}
		}

		///<summary>CH-AUTO-2 (clearinghouse-automation-program.md, part C): where the alert's Action goes, with the number it needs from ActionKeys:
		///OpenDelivery (DeliveryNum), OpenMailing (MailingNum), OpenClaim (ClaimNum), OpenEra (EtransNum), OpenTask (ActionKeys.TaskNum; the alert's own
		///TaskNum is the task filed for an alert left unacknowledged), CompleteAttachments (ProcNum, with PatNum when given). Null for any other Action (OpenIntervention and OpenPayer go by Resource, as
		///before), no Action, or the number missing: the alert's Open is then today's.</summary>
		private static AlertOpenTarget? GetOpenTargetByAction(WorkflowAlert workflowAlert) {
			WorkflowAlertActionKeys? workflowAlertActionKeys=workflowAlert.ActionKeys;
			if(workflowAlertActionKeys==null) {
				return null;
			}
			long patNum=Math.Max(0,workflowAlertActionKeys.PatNum??0);
			switch(workflowAlert.Action) {
				case ActionOpenDelivery:
					return GetTarget(AlertOpenKind.Delivery,workflowAlertActionKeys.DeliveryNum,patNum);
				case ActionOpenMailing:
					return GetTarget(AlertOpenKind.Mailing,workflowAlertActionKeys.MailingNum,patNum);
				case ActionOpenClaim:
					return GetTarget(AlertOpenKind.Claim,workflowAlertActionKeys.ClaimNum,patNum);
				case ActionOpenEra:
					return GetTarget(AlertOpenKind.Era,workflowAlertActionKeys.EtransNum,patNum);
				case ActionOpenTask:
					return GetTarget(AlertOpenKind.Task,workflowAlertActionKeys.TaskNum,patNum);
				case ActionCompleteAttachments:
					return GetTarget(AlertOpenKind.Attachments,workflowAlertActionKeys.ProcNum,patNum);
				case ActionOpenSetup:
					return GetSetupTarget(workflowAlertActionKeys);
				case ActionOpenAppointment:
					return GetTarget(AlertOpenKind.Appointment,workflowAlertActionKeys.AptNum,patNum);
				case ActionOpenPatient:
					return GetTarget(AlertOpenKind.Patient,workflowAlertActionKeys.PatNum,patNum);
				case ActionOpenTreatPlan://PAYER-FREQ: without a PatNum, today's Open by Resource
					return GetTarget(AlertOpenKind.TreatPlan,workflowAlertActionKeys.PatNum,patNum);
				case ActionOpenMedLab:
					return GetTarget(AlertOpenKind.MedLab,workflowAlertActionKeys.MedLabNum,patNum);
				case ActionOpenHl7Message:
					return GetTarget(AlertOpenKind.Hl7Message,workflowAlertActionKeys.HL7MsgNum,patNum);
			}
			return null;
		}

		///<summary>ALERT-OPEN: OpenSetup's window (ActionKeys.SetupWindow), with the record it needs: the clearinghouse (ClearinghouseNum), the carrier
		///(CarrierNum), the e-mail address (EmailAddressNum); Workflow Setup on the job when JobNum is given, else on Jobs. Null for a value this
		///build does not know, none, or a record's number missing: the alert's Open is then today's (Resource, RunNum, JobNum).</summary>
		private static AlertOpenTarget? GetSetupTarget(WorkflowAlertActionKeys workflowAlertActionKeys) {
			if(!DictSetupWindows.TryGetValue(workflowAlertActionKeys.SetupWindow??"",out AlertOpenKind alertOpenKind)) {
				return null;
			}
			switch(alertOpenKind) {
				case AlertOpenKind.SetupClearinghouse:
					return GetTarget(alertOpenKind,workflowAlertActionKeys.ClearinghouseNum,0);
				case AlertOpenKind.SetupCarrier:
					return GetTarget(alertOpenKind,workflowAlertActionKeys.CarrierNum,0);
				case AlertOpenKind.SetupEmailAddress:
					return GetTarget(alertOpenKind,workflowAlertActionKeys.EmailAddressNum,0);
				case AlertOpenKind.SetupWorkflow: {
					long jobNum=Math.Max(0,workflowAlertActionKeys.JobNum??0);
					return new AlertOpenTarget(alertOpenKind,jobNum,jobNum);
				}
			}
			return new AlertOpenTarget(alertOpenKind,0,0);
		}

		///<summary>ALERT-OPEN: the tab of the window a workflow alert's Open opens (the design's table); None (no Open button) is on Jobs and system.
		///</summary>
		public static AlertListTab GetTab(AlertOpenKind alertOpenKind) {
			switch(alertOpenKind) {
				case AlertOpenKind.Intervention:
				case AlertOpenKind.ClaimsToSendFailed:
				case AlertOpenKind.Payer:
				case AlertOpenKind.Delivery:
				case AlertOpenKind.Mailing:
				case AlertOpenKind.Claim:
				case AlertOpenKind.Era:
				case AlertOpenKind.Attachments:
					return AlertListTab.Claims;
				case AlertOpenKind.Appointment:
				case AlertOpenKind.Patient:
				case AlertOpenKind.TreatPlan:
				case AlertOpenKind.Payment:
				case AlertOpenKind.CareCreditTransactions:
				case AlertOpenKind.CardTransaction:
				case AlertOpenKind.RecurringChargeInDoubt:
				case AlertOpenKind.LedgerSave:
				case AlertOpenKind.ChargeRun:
				case AlertOpenKind.Deposit://as a payment
				case AlertOpenKind.Provider://the radiology order list
				case AlertOpenKind.MedLab:
				case AlertOpenKind.Hl7Message:
					return AlertListTab.PatientsAppointments;
				case AlertOpenKind.ProgramLink:
				case AlertOpenKind.PdmpCertificate:
				case AlertOpenKind.SetupClearinghouses:
				case AlertOpenKind.SetupClearinghouse:
				case AlertOpenKind.SetupClearinghousePayers:
				case AlertOpenKind.SetupWorkflow:
				case AlertOpenKind.SetupElectronicBilling:
				case AlertOpenKind.SetupPreferencesAccount:
				case AlertOpenKind.SetupPreferencesFamily:
				case AlertOpenKind.SetupScheduledProcesses:
				case AlertOpenKind.SetupPaymentTypes:
				case AlertOpenKind.SetupPracticeInfo:
				case AlertOpenKind.SetupProviders:
				case AlertOpenKind.SetupCarrier:
				case AlertOpenKind.SetupCommunicationSettings:
				case AlertOpenKind.SetupHie:
				case AlertOpenKind.SetupFrontDeskDevices:
				case AlertOpenKind.SetupEmailAddress:
				case AlertOpenKind.SetupTimeSynchronization:
				case AlertOpenKind.SetupPreferencesTreatPlan:
				case AlertOpenKind.SetupWindowsAccounts:
					return AlertListTab.Setup;
			}
			return AlertListTab.JobsSystem;//a run or a job, maintenance, supplies, a task, nothing
		}

		///<summary>ALERT-OPEN: the tab of the window a program alert's Open opens (FormToOpen): a patient's or an appointment's window, a setup
		///window, or the rest (the boards, a reserved window, none).</summary>
		public static AlertListTab GetTab(FormType formType) {
			switch(formType) {
				case FormType.FormOnlinePayments:
				case FormType.FormRadOrderList:
				case FormType.FormApptEdit:
				case FormType.FormPatientEdit:
				case FormType.FormWebSchedAppts:
				case FormType.FormEmailInbox:
				case FormType.FormCareCreditTransactions:
				case FormType.FormWebForms:
				case FormType.FormMedLabEdit:
					return AlertListTab.PatientsAppointments;
				case FormType.FormEServicesWebSchedRecall:
				case FormType.FormEServicesSignupPortal:
				case FormType.FormEServicesWebSchedNewPat:
				case FormType.FormEServicesEConnector:
				case FormType.FormDoseSpotAssignUserId:
				case FormType.FormDoseSpotAssignClinicId:
				case FormType.FormEmailAddresses:
				case FormType.FormCloudManagement:
				case FormType.FormModuleSetup:
				case FormType.FormEServicesAutoMsging:
				case FormType.FrmStatementSendSetup:
					return AlertListTab.Setup;
			}
			return AlertListTab.JobsSystem;//the maintenance board, Supply Inventory, the reserved windows, none
		}

		///<summary>ALERT-OPEN: a row's tab: a program alert by the window its Open opens (none: Jobs and system), a workflow alert by its Open's
		///target, this computer's update notice on Jobs and system.</summary>
		public static AlertListTab GetTab(AlertListRow alertListRow) {
			switch(alertListRow.Kind) {
				case AlertListKind.Program:
					AlertItem? alertItem=alertListRow.AlertItem;
					if(alertItem==null || !alertItem.Actions.HasFlag(ActionType.OpenForm)) {
						return AlertListTab.JobsSystem;
					}
					return GetTab(alertItem.FormToOpen);
				case AlertListKind.Workflow:
					return alertListRow.WorkflowAlert==null ? AlertListTab.JobsSystem : GetTab(GetOpenTarget(alertListRow.WorkflowAlert).Kind);
			}
			return AlertListTab.JobsSystem;
		}

		///<summary>ALERT-OPEN: whether a row is listed on the tab (All lists every row).</summary>
		public static bool IsOnTab(AlertListRow alertListRow,AlertListTab alertListTab) {
			return alertListTab==AlertListTab.All || GetTab(alertListRow)==alertListTab;
		}

		///<summary>ALERT-OPEN: a row the tab's count counts, as Alerts (n) does: a program alert this user has not read, an open workflow alert, this
		///computer's update notice. An acknowledged one is listed but not counted.</summary>
		public static bool IsCounted(AlertListRow alertListRow) {
			switch(alertListRow.Kind) {
				case AlertListKind.Program:
					return alertListRow.Read=="";
				case AlertListKind.Workflow:
					return alertListRow.WorkflowAlert?.State=="Open";
			}
			return true;
		}

		///<summary>ALERT-OPEN: each tab's count of the rows it counts (IsCounted), in AlertListTab's order; All counts them all.</summary>
		public static int[] GetTabCounts(IEnumerable<AlertListRow> enumerableRows) {
			int[] arrayCounts=new int[ListTabNames.Count];
			foreach(AlertListRow alertListRow in enumerableRows.Where(IsCounted)) {
				arrayCounts[(int)AlertListTab.All]++;
				arrayCounts[(int)GetTab(alertListRow)]++;
			}
			return arrayCounts;
		}

		///<summary>ALERT-OPEN: a tab's text, its name and count ("Setup (3)"); the name already translated.</summary>
		public static string GetTabText(string name,int count) {
			return name+" ("+count.ToString(CultureInfo.CurrentCulture)+")";
		}

		///<summary>ALERT-OPEN: the window's name for the line under Open, each part after a comma on its own line ("Preferences," and "Account -
		///General"), so a line never breaks inside a name.</summary>
		public static string GetWindowLines(string windowName) {
			return (windowName??"").Replace(", ",","+Environment.NewLine);
		}

		private static AlertOpenTarget? GetTarget(AlertOpenKind alertOpenKind,long? num,long patNum) {
			return num!=null && num>0 ? new AlertOpenTarget(alertOpenKind,num.Value,0,patNum) : null;
		}

		///<summary>OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): /carecredit/responses (CareCredit Transactions), /payments/{n} (the
		///payment) and /programlinks/{n} (the program link's setup window); null for any other resource.</summary>
		private static AlertOpenTarget? GetOpenTargetVendor(string resource) {
			Match matchCard=Ledger.LedgerCalls.IsOn() && resource.Length<=80 ? _regexResourceCard.Match(resource) : Match.Empty;//before, there is no list to open
			if(matchCard.Success && long.TryParse(matchCard.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out long numCard)) {
				return new AlertOpenTarget(matchCard.Groups[1].Value=="cardtransactions" ? AlertOpenKind.CardTransaction
					: matchCard.Groups[1].Value=="ledgersaves" ? AlertOpenKind.LedgerSave : AlertOpenKind.RecurringChargeInDoubt,numCard,0);
			}
			Match match=resource.Length<=80 ? _regexResourceVendor.Match(resource) : Match.Empty;
			if(!match.Success) {
				return null;
			}
			if(match.Groups[3].Success) {
				return new AlertOpenTarget(AlertOpenKind.CareCreditTransactions,0,0);
			}
			if(!long.TryParse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out long num)) {
				return null;
			}
			if(match.Groups[1].Value=="payments") {
				return new AlertOpenTarget(AlertOpenKind.Payment,num,0);
			}
			return new AlertOpenTarget(AlertOpenKind.ProgramLink,num,0);
		}

		///<summary>The selected row's detail under the grid: a program alert's description; a workflow alert's title, detail, code, acknowledgement and
		///resolution (as the Workflow window's Alerts tab showed them), then when it was raised and last happened, how often, and what raised it (the
		///tab's columns); OS-ALERTS: who it is for, when it has a recipient (GetRecipientText).</summary>
		public static string GetDetail(AlertListRow alertListRow,WorkflowTime workflowTime,Func<long?,string> funcUserName,
			AlertRecipientCaller? alertRecipientCaller=null)
		{
			return GetNamedDetail(alertListRow,workflowTime,funcUserName,alertRecipientCaller,RecordNameBook.Empty).Text;
		}

		///<summary>NAMES: the selected row's detail (GetDetail) with the alert's records named in full, where each name is (a double-click on one
		///opens it), and last the numbers of the records named, for support ("Numbers: claim 1234, patient 2.").</summary>
		public static RecordNamedText GetNamedDetail(AlertListRow alertListRow,WorkflowTime workflowTime,Func<long?,string> funcUserName,
			AlertRecipientCaller? alertRecipientCaller,RecordNameBook recordNameBook)
		{
			WorkflowAlert? workflowAlert=alertListRow.WorkflowAlert;
			if(alertListRow.Kind==AlertListKind.Program) {
				string descriptionStored=alertListRow.DescriptionStored=="" ? alertListRow.Description : alertListRow.DescriptionStored;
				List<RecordReference> listReferencesProgram=RecordNameText.FindLabelled(descriptionStored);
				RecordNamedText recordNamedTextProgram=RecordNameText.Render(descriptionStored,listReferencesProgram,recordNameBook,isShort:false);
				string numbersProgram=RecordNameText.GetNumbersLine(listReferencesProgram,recordNameBook);
				return numbersProgram=="" ? recordNamedTextProgram
					: new RecordNamedText(recordNamedTextProgram.Text+Environment.NewLine+numbersProgram,recordNamedTextProgram.ListSpans);
			}
			if(workflowAlert==null) {
				return new RecordNamedText(alertListRow.Description,new List<RecordNameSpan>());
			}
			List<RecordReference> listReferences=GetReferences(workflowAlert);
			RecordNamedText recordNamedText=RecordNameText.Render(WorkflowView.GetAlertDetail(workflowAlert,workflowTime,funcUserName),listReferences,
				recordNameBook,isShort:false);
			List<RecordNameSpan> listSpans=new List<RecordNameSpan>(recordNamedText.ListSpans);
			List<string> listLines=new List<string> { recordNamedText.Text };
			//The records the alert is about without naming them, one line each ("About: the claim of ..."); the patient only when no other record names
			//them (a claim's name has its patient).
			List<RecordName> listNamesShown=recordNamedText.ListSpans.Select(x => x.RecordName).ToList();
			foreach(RecordReference recordReference in listReferences.Where(x => x.Text=="")) {
				RecordName? recordName=recordNameBook.Get(recordReference.Kind,recordReference.Num);
				if(recordName==null || !recordName.IsFound || listNamesShown.Any(x => x.Kind==recordName.Kind && x.Num==recordName.Num)) {
					continue;
				}
				if(recordName.Kind==RecordKind.Patient && listNamesShown.Any(x => x.PatNum==recordName.Num)) {
					continue;
				}
				string about=Lans.g("AlertList","About:")+" ";
				int start=string.Join(Environment.NewLine,listLines).Length+Environment.NewLine.Length+about.Length;
				listLines.Add(about+recordName.Full);
				listSpans.Add(new RecordNameSpan(start,recordName.Full.Length,recordName));
				listNamesShown.Add(recordName);
			}
			string recipient=GetRecipientText(workflowAlert,alertRecipientCaller,funcUserName);
			if(recipient!="") {
				listLines.Add(recipient);
			}
			string line="Raised "+workflowTime.Format(workflowAlert.DateTimeRaised);
			if(workflowAlert.DateTimeLastOccurred!=null) {
				line+=", last "+workflowTime.Format(workflowAlert.DateTimeLastOccurred);
			}
			line+=", "+(workflowAlert.Occurrences==1 ? "once" : Math.Max(0,workflowAlert.Occurrences).ToString(CultureInfo.CurrentCulture)+" times")+".";
			string source=WorkflowView.Clean(workflowAlert.Source,60);
			if(source!="") {
				line+=" From: "+source+".";
			}
			listLines.Add(line);
			string numbers=RecordNameText.GetNumbersLine(listReferences,recordNameBook);
			if(numbers!="") {
				listLines.Add(numbers);
			}
			return new RecordNamedText(string.Join(Environment.NewLine,listLines),listSpans);
		}

		///<summary>Reads the open and acknowledged workflow alerts (listWorkflowAlerts, the API's default states, up to ApiWorkflow.MaxPages pages) on the
		///calling thread (never the UI thread). Never throws an ApiException: a failure is the read's Problem.</summary>
		public static AlertWorkflowRead ReadWorkflow(Func<ApiWorkflow> funcApiWorkflow) {
			return ReadWorkflowPages(() => funcApiWorkflow().ListAlerts());
		}

		///<summary>CH-AUTO-2: Mine's read of a provider's alerts (listWorkflowAlerts with ProvNum, For.ProvNum), as ReadWorkflow reads them all, on the
		///calling thread (never the UI thread). Never throws an ApiException: a failure is the read's Problem.</summary>
		public static AlertWorkflowRead ReadWorkflowForProvider(Func<ApiWorkflow> funcApiWorkflow,long provNum) {
			return ReadWorkflowPages(() => funcApiWorkflow().ListAlerts(provNum));
		}

		private static AlertWorkflowRead ReadWorkflowPages(Func<WorkflowPage<WorkflowAlert>> funcRead) {
			AlertWorkflowRead alertWorkflowRead=new AlertWorkflowRead();
			try {
				WorkflowPage<WorkflowAlert> workflowPage=funcRead();
				alertWorkflowRead.ListAlerts.AddRange(workflowPage.Items);
				if(workflowPage.IsMore) {
					alertWorkflowRead.Problem=LineMore;
				}
			}
			catch(ApiException ex) {
				if(ex.Message==ApiSession.MessageEnded) {
					alertWorkflowRead.IsEnded=true;
					alertWorkflowRead.Problem=ApiSession.MessageEnded;
				}
				else {
					alertWorkflowRead.Problem=LineCouldNotRead+WorkflowView.Clean(ex.Message,300);
				}
			}
			catch(JsonException) {
				alertWorkflowRead.Problem=LineAnswerUnreadable;
			}
			return alertWorkflowRead;
		}

		///<summary>The Alerts window's read through the sign-in's alert monitor (on a background thread): the capabilities first when the monitor has
		///none yet (actionPolled gets the poll's status, for the menu), then, when the API serves the alerts, the open and acknowledged ones with what the
		///user may do (funcIsAuthorized, asked when the buttons are set) and the practice's time zone. The session ended: "sign in again", no call. The
		///API does not serve workflow: no rows and nothing to say.</summary>
		public static AlertWorkflowRead ReadWorkflow(WorkflowAlertMonitor workflowAlertMonitor,Func<SystemCapabilities,ApiWorkflow> funcApiWorkflow,
			Func<EnumPermType,bool> funcIsAuthorized,Action<WorkflowAlertStatus> actionPolled)
		{
			if(workflowAlertMonitor.Status.State!=WorkflowAlertMonitorState.Ended && workflowAlertMonitor.Capabilities==null) {
				actionPolled(workflowAlertMonitor.Poll());
			}
			WorkflowAlertStatus workflowAlertStatus=workflowAlertMonitor.Status;
			if(workflowAlertStatus.State==WorkflowAlertMonitorState.Ended) {
				return new AlertWorkflowRead { IsEnded=true,Problem=ApiSession.MessageEnded };
			}
			SystemCapabilities? systemCapabilities=workflowAlertMonitor.Capabilities;
			if(systemCapabilities==null) {
				AlertMenuText alertMenuText=GetMenuText(0,workflowAlertStatus);
				return new AlertWorkflowRead { Problem=alertMenuText.WindowLine!="" ? alertMenuText.WindowLine : LineCouldNotRead.TrimEnd(' ',':')+"." };
			}
			if(!ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.ListWorkflowAlerts.OperationId })) {
				return new AlertWorkflowRead();
			}
			AlertWorkflowRead alertWorkflowRead=ReadWorkflow(() => funcApiWorkflow(systemCapabilities));
			alertWorkflowRead.Access=WorkflowAccess.FromCapabilities(systemCapabilities,funcIsAuthorized);
			alertWorkflowRead.Time=WorkflowTime.FromZoneName(systemCapabilities.TimeZone);
			return alertWorkflowRead;
		}

		///<summary>The note typed in the note form ("" for none).</summary>
		public static string GetNote(System.Text.Json.Nodes.JsonObject jsonObjectResult) {
			return jsonObjectResult["Note"] is System.Text.Json.Nodes.JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text??"" : "";
		}

		///<summary>The note form's title: the alert's title, or how many alerts.</summary>
		public static string GetNoteTitle(IList<WorkflowAlert> listWorkflowAlerts,bool isResolve) {
			string what=listWorkflowAlerts.Count==1 ? WorkflowView.CleanOneLine(listWorkflowAlerts[0].Title,100)
				: listWorkflowAlerts.Count.ToString(CultureInfo.CurrentCulture)+" workflow alerts";
			return (isResolve ? "Resolve: " : "Acknowledge: ")+what;
		}

		///<summary>Acknowledges (isResolve false) or resolves the alerts, each with the note (no patient data; "" for none), on the calling thread (never
		///the UI thread). Returns "" when all were, or the message of the first refusal (the alerts before it stay done).</summary>
		public static string Act(ApiWorkflow apiWorkflow,IEnumerable<long> enumerableAlertNums,bool isResolve,string note) {
			foreach(long alertNum in enumerableAlertNums) {
				try {
					if(isResolve) {
						apiWorkflow.ResolveAlert(alertNum,note);
					}
					else {
						apiWorkflow.AcknowledgeAlert(alertNum,note);
					}
				}
				catch(ApiException ex) {
					if(ex.Status==409 && ex.Code=="resolves_itself") {
						return RefusalResolvesItself;//OS-ALERTS: a Reminder or Stock alert
					}
					return WorkflowView.GetMessage(ex,"alert");
				}
			}
			return "";
		}
	}
}
