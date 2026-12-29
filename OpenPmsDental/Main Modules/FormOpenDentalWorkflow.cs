// API-2: the main window's part of the Workflow window (docs/specs/openpms-api-mode.md, section 3.7.1): the alert monitor on its own thread,
// the toolbar count, Manage > Workflow, the Family module's Workflow history, and the one Workflow window. Nothing here runs without an API
// address; the state is this window's (fields), made at sign-in and dropped at log off, as the API session is.
// UI-ORG-1 (docs/specs/ui-organization.md, 4.2; owner, 2026-12-02, answers 1, 2 and 4): the daily part (Alerts, Runs, History) opens from the Manage
// module's Workflow button, the toolbar's Workflow alerts (on Alerts) and the Family module's Workflow history (on History); the setup part (Jobs,
// Templates, Settings) from Setup > Manage > Workflow. One window per part, of the one class. Every entry is shown from sign-in whenever this
// computer has an API address (the toolbar's count also needs the alert check on); a window that cannot show its part says why.
// ALERTS-ONE (docs/specs/consistency-fixes.md, section 4; owner, 2026-12-11, "one alert list, in the Alerts menu"): the poll stays (same thread and
// interval, and at once on workflow.alert.*) but feeds Alerts (n); the toolbar's Workflow alerts (n) and the daily window's Alerts tab are gone. The
// Alerts window lists the API's alerts with the program's (AlertList); their acknowledge, resolve and Open are here (GetAlertListWorkflow,
// OpenWorkflowAlert). The daily part (Runs, History) opens from the Manage module's Workflow on Runs.
// OS-ALERTS (docs/specs/od-service-jobs-api.md, section 3): the alerts with a recipient are read for this user (ForCaller) and shown to whom they
// are for (AlertRecipientCaller); Open goes to the maintenance board, Supply Inventory or the Radiology Order List.
// CH-AUTO-2 (docs/specs/clearinghouse-automation-program.md, part C): the Alerts window is the one work list: Open goes where the alert's Action says
// (Claims to Send on the delivery or the mailing, Edit Claim, the ERA, the task), the For column names the user's provider and users, and Mine reads
// the provider's alerts through listWorkflowAlerts' ProvNum.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using Etrans=OpenPmsDentalBusiness.Etrans;//the specification's Etrans (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.Etrans

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>The poll of the open workflow alerts for this sign-in; null before sign-in and after log off.</summary>
		private WorkflowAlertMonitor? _workflowAlertMonitor;
		///<summary>What the poll found, counted in Alerts (n) (ALERTS-ONE); Off until a poll says otherwise.</summary>
		private WorkflowAlertStatus _workflowAlertStatus=new WorkflowAlertStatus(WorkflowAlertMonitorState.Off,0,false,"");
		///<summary>The daily Workflow window (Runs, History), while it is open.</summary>
		private FrmWorkflow? _frmWorkflowDaily;
		///<summary>The setup Workflow window (Jobs, Templates, Settings), while it is open.</summary>
		private FrmWorkflow? _frmWorkflowSetup;
		private MenuItemOD? _menuItemWorkflow;

		///<summary>Starts the poll of the open workflow alerts (3.7.1) at the program's alert interval (AlertCheckFrequencySeconds; 0: never), on a thread of
		///its own; its first poll runs at once (API-2b: promptly after sign-in). Nothing when this computer has no API address. Workflow's entries are
		///shown by the address alone (WorkflowEntry), so they are set here too, at each sign-in.</summary>
		private void BeginWorkflowAlertsThread() {
			bool hasAddress=ApiConnection.GetAddress()!=null;
			this.InvokeIfRequired(() => SetWorkflowMenuItem(hasAddress));
			int seconds=PrefC.GetInt(PrefName.AlertCheckFrequencySeconds);
			if(!WorkflowEntry.IsPollStarted(hasAddress,Security.CurUser!=null,seconds)) {
				return;
			}
			if(IsThreadAlreadyRunning(FormODThreadNames.WorkflowAlerts)) {
				return;
			}
			WorkflowAlertMonitor workflowAlertMonitor=GetOrCreateWorkflowMonitor();
			ODThread odThread=new ODThread((int)TimeSpan.FromSeconds(seconds).TotalMilliseconds,(o) => {
				WorkflowAlertStatus workflowAlertStatus=workflowAlertMonitor.Poll();
				this.InvokeIfRequired(() => ApplyWorkflowStatus(workflowAlertMonitor,workflowAlertStatus));
			});
			odThread.AddExceptionHandler((ex) => ApiLog.Write("Workflow alerts: the poll failed: "+ex.GetType().Name));
			odThread.GroupName=FormODThreadNames.WorkflowAlerts.GetDescription();
			odThread.Name=FormODThreadNames.WorkflowAlerts.GetDescription();
			odThread.Start(true);
		}

		///<summary>The sign-in's alert monitor, made on first use (the poll's thread, or the Workflow window opened while the alert check is off). The user
		///counts as active from the sign-in on, so the first poll is not skipped for the time before it (3.7.1, API-2b).</summary>
		private WorkflowAlertMonitor GetOrCreateWorkflowMonitor() {
			if(_workflowAlertMonitor!=null) {
				return _workflowAlertMonitor;
			}
			TimeSpan timeSpanInactive=WorkflowAlertMonitor.GetInactiveLimit(PrefC.GetInt(PrefName.AlertInactiveMinutes),
				PrefC.GetInt(PrefName.SecurityLogOffAfterMinutes));
			DateTime dateTimeSignIn=DateTime.Now;
			_workflowAlertMonitor=new WorkflowAlertMonitor(() => ApiConnection.GetAddress()!=null,ApiConnection.GetSession,ApiConnection.ETags,ApiLog.Write,
				() => Security.DateTimeLastActivity>dateTimeSignIn ? Security.DateTimeLastActivity : dateTimeSignIn,() => DateTime.Now,timeSpanInactive);
			return _workflowAlertMonitor;
		}

		///<summary>Workflow's entries, set at each sign-in from the address alone (WorkflowEntry; owner, 2026-12-02; UI-ORG-1, U8): Setup > Manage >
		///Workflow, the Manage module's Workflow button (on Runs; ALERTS-ONE) and the Family module's Workflow history.</summary>
		private void SetWorkflowMenuItem(bool hasAddress) {
			bool isShown=WorkflowEntry.IsMenuShown(hasAddress);
			if(_menuItemWorkflow!=null) {
				_menuItemWorkflow.Available=isShown;
			}
			controlManage.ActionOpenWorkflow=() => OpenWorkflow(WorkflowPart.Daily,WorkflowTab.Runs,0);
			controlManage.SetWorkflowShown(isShown);
			controlFamily.FuncIsWorkflowHistoryShown=() => isShown;
			controlFamily.ActionWorkflowHistory=patNum => OpenWorkflow(WorkflowPart.Daily,WorkflowTab.History,patNum);
			LayoutToolBar();
		}

		///<summary>Shows a poll's status (on the UI thread): ALERTS-ONE, in Alerts (n) (SetAlertsMenuText), when what the menu shows changes. A status of
		///a monitor that is no longer this sign-in's is ignored. Whether the entries are shown does not depend on it (API-2b, UI-ORG-1).</summary>
		private void ApplyWorkflowStatus(WorkflowAlertMonitor workflowAlertMonitor,WorkflowAlertStatus workflowAlertStatus) {
			if(workflowAlertMonitor!=_workflowAlertMonitor) {
				return;
			}
			AlertMenuText alertMenuTextBefore=AlertList.GetMenuText(0,_workflowAlertStatus);
			_workflowAlertStatus=workflowAlertStatus;
			AlertMenuText alertMenuTextAfter=AlertList.GetMenuText(0,workflowAlertStatus);
			if(alertMenuTextBefore.Suffix!=alertMenuTextAfter.Suffix || alertMenuTextBefore.IsRed!=alertMenuTextAfter.IsRed) {
				SetAlertsMenuText();
			}
		}

		///<summary>ALERTS-ONE: the poll once more now, off the UI thread (after an alert was acknowledged, resolved or answered here), so Alerts (n) does
		///not wait for the next interval or the event stream.</summary>
		private void PollWorkflowAlertsSoon() {
			if(_workflowAlertMonitor==null) {
				return;
			}
			System.Threading.Tasks.Task.Run(() => {
				try {
					PollWorkflowAlertsNow();
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
					ApiLog.Write("Workflow alerts: the count could not be shown: "+ex.GetType().Name);
				}
			});
		}

		///<summary>ALERTS-ONE: what the Alerts window needs for the API's alerts (AlertList; consistency-fixes.md, section 4): its read through the
		///sign-in's monitor (the capabilities first when they were not read), the acknowledge or resolve with a note (FrmWorkflowForm, saved off the UI
		///thread), the users' names and the line the menu has. Null without an API address or a signed-in user.</summary>
		private AlertListWorkflow? GetAlertListWorkflow() {
			if(Security.CurUser==null || ApiConnection.GetAddress()==null) {
				return null;
			}
			WorkflowAlertMonitor workflowAlertMonitor=GetOrCreateWorkflowMonitor();
			AlertListWorkflow alertListWorkflow=new AlertListWorkflow();
			SystemCapabilities? systemCapabilities=workflowAlertMonitor.Capabilities;
			if(systemCapabilities!=null) {
				alertListWorkflow.Access=WorkflowAccess.FromCapabilities(systemCapabilities,x => Security.IsAuthorized(x,true));
				alertListWorkflow.Time=WorkflowTime.FromZoneName(systemCapabilities.TimeZone);
			}
			alertListWorkflow.FuncUserName=x => x==null ? "" : Userods.GetName(x.Value);
			//OS-ALERTS: who the alerts with a recipient are for (the user, their user groups, the permissions they hold: the program's own check).
			Userod userodCur=Security.CurUser;
			alertListWorkflow.Caller=new AlertRecipientCaller(userodCur.UserNum,userodCur.GetGroups().Select(x => x.UserGroupNum),
				x => Security.IsAuthorized(x,true)) {
				FuncUserGroupName=x => UserGroups.GetGroup(x)?.Description??"",
				FuncPermissionName=x => GroupPermissions.GetDesc(x),
				ProvNum=userodCur.ProvNum,//CH-AUTO-2: Mine, the user's provider
				FuncProviderAbbr=x => Providers.GetAbbr(x),
				FuncUserName=x => Userods.GetName(x),
			};
			alertListWorkflow.LineFirst=AlertList.GetMenuText(0,_workflowAlertStatus,GetApiStreamLine()).WindowLine;
			alertListWorkflow.FuncLineStream=GetApiStreamLine;
			alertListWorkflow.FuncRead=() => AlertList.ReadWorkflow(workflowAlertMonitor,
				x => new ApiWorkflow(ApiConnection.GetSession(),ApiConnection.ETags,x),x => Security.IsAuthorized(x,true),
				x => BeginInvoke(() => ApplyWorkflowStatus(workflowAlertMonitor,x)));
			alertListWorkflow.FuncReadProvider=provNum => {
				SystemCapabilities? systemCapabilitiesRead=workflowAlertMonitor.Capabilities;
				if(systemCapabilitiesRead==null) {
					return new AlertWorkflowRead { Problem=AlertList.LineCouldNotRead.TrimEnd(' ',':')+"." };
				}
				return AlertList.ReadWorkflowForProvider(() => new ApiWorkflow(ApiConnection.GetSession(),ApiConnection.ETags,systemCapabilitiesRead),provNum);
			};
			alertListWorkflow.FuncAct=(listWorkflowAlerts,isResolve) => ActOnWorkflowAlerts(workflowAlertMonitor,listWorkflowAlerts,isResolve);
			alertListWorkflow.FuncReadNames=RecordNameReader.ReadAsSeen;//NAMES: the records the alerts name the API did not name, by their names
			return alertListWorkflow;
		}

		///<summary>ALERTS-ONE: acknowledges or resolves workflow alerts with an optional note (the Workflow window's Alerts tab's form), saved through the
		///API off the UI thread; true when they were. The count is read again after.</summary>
		private bool ActOnWorkflowAlerts(WorkflowAlertMonitor workflowAlertMonitor,List<WorkflowAlert> listWorkflowAlerts,bool isResolve) {
			SystemCapabilities? systemCapabilities=workflowAlertMonitor.Capabilities;
			if(systemCapabilities==null || listWorkflowAlerts.Count==0) {
				return false;
			}
			WorkflowTime workflowTime=WorkflowTime.FromZoneName(systemCapabilities.TimeZone);
			WorkflowWindowContext workflowWindowContext=new WorkflowWindowContext { Time=workflowTime,IsLoadAutomatic=false,
				Access=WorkflowAccess.FromCapabilities(systemCapabilities,x => Security.IsAuthorized(x,true)) };
			WorkflowForm workflowForm=new WorkflowForm(WorkflowForm.ParseSchema(WorkflowSchemas.GetNote(1000,isResolve ? "What fixed it" : "What was done")),null,
				workflowTime);
			FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm(AlertList.GetNoteTitle(listWorkflowAlerts,isResolve),workflowForm,workflowWindowContext,false);
			List<long> listAlertNums=listWorkflowAlerts.Select(x => x.AlertNum).ToList();
			frmWorkflowForm.FuncSave=(jsonObjectResult,jsonObjectChanges) => AlertList.Act(
				new ApiWorkflow(ApiConnection.GetSession(),ApiConnection.ETags,systemCapabilities),listAlertNums,isResolve,AlertList.GetNote(jsonObjectResult));
			if(!frmWorkflowForm.ShowDialog()) {
				return false;
			}
			PollWorkflowAlertsSoon();
			return true;
		}

		///<summary>ALERTS-ONE: the Alerts window's Open on a workflow alert (AlertList.GetOpenTarget; the API session's answer A4): Payer Site Needs a
		///Person (Claim Send), Claims to Send on Failed, Edit Payer (Carrier Edit), the Workflow window on Runs, or the job in Workflow Setup; OS-ALERTS:
		///the maintenance board on an item, Supply Inventory on a supply, the Radiology Order List; ALERT-OPEN: OpenSetup's setup windows,
		///OpenAppointment's Edit Appointment and OpenPatient's Account module (docs/specs/alert-open-targets.md); PAYER-FREQ: OpenTreatPlan's Treatment
		///Plan module and Preferences on Treat Plan's Frequency Limitations (docs/specs/payer-history-frequencies.md).</summary>
		private void OpenWorkflowAlert(WorkflowAlert workflowAlert) {
			AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(workflowAlert);
			try {
				switch(alertOpenTarget.Kind) {
					case AlertOpenKind.Intervention:
						if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
							return;
						}
						FrmClearinghouseIntervention frmClearinghouseIntervention=new FrmClearinghouseIntervention(
							InterventionWindowData.ForIntervention(alertOpenTarget.Num));
						if(frmClearinghouseIntervention.ShowDialog()) {
							PollWorkflowAlertsSoon();
						}
						return;
					case AlertOpenKind.ClaimsToSendFailed:
						using(FormClaimsHeld formClaimsHeld=new FormClaimsHeld()) {
							formClaimsHeld.ViewStart=OpenPmsDentalBusiness.Eclaims.ClaimsToSendView.Failed;//CH-DELIVERY's start view
							formClaimsHeld.ShowDialog();
						}
						return;
					case AlertOpenKind.Payer:
						if(!Security.IsAuthorized(EnumPermType.CarrierEdit)) {
							return;
						}
						using(FormClearinghousePayerEdit formClearinghousePayerEdit=new FormClearinghousePayerEdit()) {
							formClearinghousePayerEdit.PayerNum=alertOpenTarget.Num;
							formClearinghousePayerEdit.ShowDialog();
						}
						return;
					case AlertOpenKind.ChargeRun://MA-ROUTE-LEDGER: finance, billing or late charges that are not finished; as any run when it can't be read
						if(!AccountChargeRunL.TryOpen(alertOpenTarget.Num)) {
							OpenWorkflow(WorkflowPart.Daily,WorkflowTab.Runs,0,x => x.SelectRun(alertOpenTarget.Num,0));
						}
						return;
					case AlertOpenKind.WorkflowRuns:
						OpenWorkflow(WorkflowPart.Daily,WorkflowTab.Runs,0,x => x.SelectRun(alertOpenTarget.Num,alertOpenTarget.JobNum));
						return;
					case AlertOpenKind.WorkflowJob:
						OpenWorkflow(WorkflowPart.Setup,WorkflowTab.Jobs,0,x => x.EditJobOnOpen(alertOpenTarget.Num));
						return;
					case AlertOpenKind.MaintItem://OS-ALERTS: a maintenance reminder, the board on its item (Manage > Maintenance asks no permission either)
						using(FormMaintBoard formMaintBoard=new FormMaintBoard()) {
							formMaintBoard.MaintItemNumShown=alertOpenTarget.Num;
							formMaintBoard.ShowDialog();
						}
						return;
					case AlertOpenKind.Supply://OS-ALERTS: a stock alert, Supply Inventory with its Supplies list on the supply
						OpenSupply(alertOpenTarget.Num);
						return;
					case AlertOpenKind.Provider://OS-ALERTS: a radiology orders alert, the user's Radiology Order List (as the program's alert opened it)
						FormRadOrderList? formRadOrderListOpen=System.Windows.Forms.Application.OpenForms.OfType<FormRadOrderList>().FirstOrDefault();
						if(formRadOrderListOpen!=null) {
							formRadOrderListOpen.RefreshRadOrdersForUser(Security.CurUser);
							formRadOrderListOpen.BringToFront();
							return;
						}
						FormRadOrderList formRadOrderList=new FormRadOrderList(Security.CurUser);
						formRadOrderList.Show();
						return;
					case AlertOpenKind.CareCreditTransactions://OS-VENDOR: a batch's errors, CareCredit Transactions as the Reports menu opens it
						menuItemCareCreditTrans_Click(this,EventArgs.Empty);
						return;
					case AlertOpenKind.CardTransaction://MA-ROUTE-LEDGER: one that nobody knows, or that somebody has to look at, on its row
						OpenCardTransactions(alertOpenTarget.Num,0);
						return;
					case AlertOpenKind.RecurringChargeInDoubt:
						OpenCardTransactions(0,alertOpenTarget.Num);
						return;
					case AlertOpenKind.LedgerSave:
						OpenCardTransactions(0,0,alertOpenTarget.Num);
						return;
					case AlertOpenKind.Deposit://READS-L1: whether QuickBooks Online has it, the deposit slip with its question
						OpenWorkflowAlertDeposit(alertOpenTarget.Num);
						return;
					case AlertOpenKind.PostcardOrder://READS-L1: whether the order was placed, Postcards (with its menu's checks) on the order's clinic
						VendorDirect.PostcardsMenu.Open(alertOpenTarget.ClinicNum);
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.PdmpCertificate://READS-L1: the certificate ends soon, where another one is imported
						OpenWorkflowAlertPdmpCertificate(alertOpenTarget.Num);
						return;
					case AlertOpenKind.Payment://OS-VENDOR: a PaySimple ACH payment that failed
						OpenWorkflowAlertPayment(alertOpenTarget.Num);
						return;
					case AlertOpenKind.ProgramLink://OS-VENDOR: a program link's credentials or host key refused, its setup window
						OpenWorkflowAlertProgramLink(alertOpenTarget.Num);
						return;
					case AlertOpenKind.Delivery://CH-AUTO-2: a held or failed delivery, Claims to Send on its row (Held or Failed, wherever it is)
						using(FormClaimsHeld formClaimsHeld=new FormClaimsHeld()) {
							formClaimsHeld.DeliveryNumShown=alertOpenTarget.Num;
							formClaimsHeld.ShowDialog();
						}
						return;
					case AlertOpenKind.Mailing://CH-AUTO-2: a mailing to print, Claims to Send's To mail on it
						using(FormClaimsHeld formClaimsHeld=new FormClaimsHeld()) {
							formClaimsHeld.ViewStart=OpenPmsDentalBusiness.Eclaims.ClaimsToSendView.ToMail;
							formClaimsHeld.MailingNumShown=alertOpenTarget.Num;
							formClaimsHeld.ShowDialog();
						}
						return;
					case AlertOpenKind.Claim://CH-AUTO-2: Edit Claim, as Claims to Send opens it
						OpenWorkflowAlertClaim(alertOpenTarget.Num);
						return;
					case AlertOpenKind.Era://CH-AUTO-2: an ERA not posted, its window as the ERA list opens it
						OpenWorkflowAlertEra(alertOpenTarget.Num);
						return;
					case AlertOpenKind.Task://CH-AUTO-2: an unpaid claim's follow-up task, as Task Search opens it
						OpenWorkflowAlertTask(alertOpenTarget.Num);
						return;
					case AlertOpenKind.Attachments://CH-AUTO-2: a procedure waiting for its provider's attachments, CH-AUTO-3's window
						OpenWorkflowAlertAttachments(alertOpenTarget.Num,alertOpenTarget.PatNum);
						return;
					//ALERT-OPEN (docs/specs/alert-open-targets.md): OpenSetup's windows, each as its menu opens it (its permission check included)
					case AlertOpenKind.SetupClearinghouses:
						menuItemClearinghouses_Click(this,EventArgs.Empty);//Setup
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupClearinghouse:
						OpenWorkflowAlertClearinghouse(alertOpenTarget.Num);
						return;
					case AlertOpenKind.SetupClearinghousePayers:
						menuItemPayerIDs_Click(this,EventArgs.Empty);//Setup; Payers, as PAYERS-ONE picks it
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupWorkflow://the API's permissions, as an alert with only a JobNum opens today
						if(alertOpenTarget.Num>0) {
							OpenWorkflow(WorkflowPart.Setup,WorkflowTab.Jobs,0,x => x.EditJobOnOpen(alertOpenTarget.Num));
						}
						else {
							OpenWorkflow(WorkflowPart.Setup,WorkflowTab.Jobs,0);
						}
						return;
					case AlertOpenKind.SetupElectronicBilling:
						if(!Security.IsAuthorized(EnumPermType.Billing)) {
							return;
						}
						using(FormEbillSetup formEbillSetup=new FormEbillSetup()) {
							formEbillSetup.ShowDialog();
						}
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupPreferencesAccount:
						LaunchPrerencesWithMenuItem(3);//Setup; the tree's Account - General
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupPreferencesFamily:
						LaunchPrerencesWithMenuItem(2);//Setup; the tree's Family - General
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupPreferencesTreatPlan://PAYER-FREQ: the tree's Treat Plan - General, its Frequency Limitations page (Freq Limit)
						LaunchPrerencesWithMenuItem(4,0);//Setup
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupScheduledProcesses:
						if(!Security.IsAuthorized(EnumPermType.Setup)) {//Setup > Advanced Setup
							return;
						}
						MenuItemScheduledProcesses_Click(this,EventArgs.Empty);
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupPaymentTypes:
						if(!Security.IsAuthorized(EnumPermType.DefEdit)) {
							return;
						}
						using(FormDefinitions formDefinitions=new FormDefinitions(DefCat.PaymentTypes)) {
							formDefinitions.ShowDialog();
						}
						RefreshCurrentModule(true);
						SecurityLogs.MakeLogEntry(EnumPermType.DefEdit,0,"Definitions");
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupPracticeInfo:
						menuItemPractice_Click(this,EventArgs.Empty);//Setup
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupProviders:
						menuItemProviders_Click(this,EventArgs.Empty);//its own checks, no provider selected
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupCarrier:
						OpenWorkflowAlertCarrier(alertOpenTarget.Num);
						return;
					case AlertOpenKind.SetupCommunicationSettings:
						menuItemSetupCrm_Click(this,EventArgs.Empty);//Setup; opens whether or not the CRM is shown
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupHie:
						menuItemHIE_Click(this,EventArgs.Empty);//Setup
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupFrontDeskDevices:
						if(OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()==null) {
							MsgBox.Show(this,"Front Desk Devices needs this computer's OpenPMS API address.");
							return;
						}
						if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
							return;
						}
						FrmFrontDeskDevices frmFrontDeskDevices=new FrmFrontDeskDevices();
						frmFrontDeskDevices.SelectTab(1);//PINs
						frmFrontDeskDevices.ShowDialog();
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.SetupEmailAddress:
						OpenWorkflowAlertEmailAddress(alertOpenTarget.Num);
						return;
					case AlertOpenKind.SetupTimeSynchronization:
						using(FormEhrTimeSynch formEhrTimeSynch=new FormEhrTimeSynch()) {//the window checks Setup to set the clock
							formEhrTimeSynch.ShowDialog();
						}
						PollWorkflowAlertsSoon();
						return;
					case AlertOpenKind.Appointment://ALERT-OPEN: OpenAppointment, as a program alert's appointment opens
						OpenWorkflowAlertAppointment(alertOpenTarget.Num);
						return;
					case AlertOpenKind.Patient://ALERT-OPEN: OpenPatient, the Account module on the patient
						if(!Security.IsAuthorized(EnumPermType.AccountModule)) {
							return;
						}
						if(Patients.GetLim(alertOpenTarget.Num)==null) {
							MsgBox.Show(this,"The patient has been deleted.");
							return;
						}
						GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:alertOpenTarget.Num);
						return;
					case AlertOpenKind.TreatPlan://PAYER-FREQ: OpenTreatPlan, the Treatment Plan module on the patient (its active plan)
						if(!Security.IsAuthorized(EnumPermType.TPModule)) {
							return;
						}
						if(Patients.GetLim(alertOpenTarget.Num)==null) {
							MsgBox.Show(this,"This patient was not found. It may have been deleted or merged.");
							return;
						}
						GlobalFormOpenDental.GoToModule(EnumModuleType.TreatPlan,patNum:alertOpenTarget.Num);
						return;
					case AlertOpenKind.MedLab://a medical lab with another name or birth date than its chart, as the program's own alert opens it (it asks for the Chart module)
						OpenMedLab(alertOpenTarget.Num);
						PollWorkflowAlertsSoon();
						return;
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is InvalidOperationException) {
				ApiLog.Write("Alerts: a workflow alert's window could not be opened: "+ex.GetType().Name);
				MsgBox.Show(this,ex.Message);
			}
		}

		///<summary>Supply Inventory, its Supplies list on the supply.</summary>
		private static void OpenSupply(long supplyNum) {
			using FormSupplyInventory formSupplyInventory=new FormSupplyInventory();
			formSupplyInventory.SupplyNumShown=supplyNum;
			formSupplyInventory.ShowDialog();
		}

		///<summary>NAMES (record-names.md, section 6): a record whose name was double-clicked, opened where its own list opens it: a claim in Edit
		///Claim, an ERA, a task, a payment, a delivery or a mailing as Open on their alert does; a patient in the Account module, a procedure in the
		///patient's Chart, an appointment in the Appointments module on its day. Each says so when the record is gone.</summary>
		private void OpenRecordName(RecordName recordName) {
			try {
				switch(recordName.Kind) {
					case RecordKind.Claim:
						OpenWorkflowAlertClaim(recordName.Num);
						return;
					case RecordKind.Era:
						OpenWorkflowAlertEra(recordName.Num);
						return;
					case RecordKind.Task:
						OpenWorkflowAlertTask(recordName.Num);
						return;
					case RecordKind.Payment:
						OpenWorkflowAlertPayment(recordName.Num);
						return;
					case RecordKind.CardTransaction:
						OpenCardTransactions(recordName.Num,0);
						return;
					case RecordKind.Supply:
						OpenSupply(recordName.Num);
						return;
					case RecordKind.Delivery:
						using(FormClaimsHeld formClaimsHeld=new FormClaimsHeld()) {
							formClaimsHeld.DeliveryNumShown=recordName.Num;
							formClaimsHeld.ShowDialog();
						}
						return;
					case RecordKind.Mailing:
						using(FormClaimsHeld formClaimsHeld=new FormClaimsHeld()) {
							formClaimsHeld.ViewStart=OpenPmsDentalBusiness.Eclaims.ClaimsToSendView.ToMail;
							formClaimsHeld.MailingNumShown=recordName.Num;
							formClaimsHeld.ShowDialog();
						}
						return;
					case RecordKind.Patient:
						if(Patients.GetLim(recordName.Num)==null) {
							MsgBox.Show(this,"This patient no longer exists.");
							return;
						}
						GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:recordName.Num);
						return;
					case RecordKind.Procedure:
						long patNumProc=recordName.PatNum>0 ? recordName.PatNum : Procedures.GetOneProc(recordName.Num,false)?.PatNum??0;//NAMES-API: no PatNum
						if(patNumProc<=0) {
							MsgBox.Show(this,"This procedure no longer exists.");
							return;
						}
						GlobalFormOpenDental.GoToModule(EnumModuleType.Chart,patNum:patNumProc);
						return;
					case RecordKind.Appointment:
						Appointment? appointment=Appointments.GetOneApt(recordName.Num);
						if(appointment==null) {
							MsgBox.Show(this,"This appointment no longer exists.");
							return;
						}
						GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments,dateSelected:appointment.AptDateTime.Date,selectedAptNum:appointment.AptNum,
							patNum:appointment.PatNum);
						return;
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is InvalidOperationException) {
				ApiLog.Write("Alerts: a named record's window could not be opened: "+ex.GetType().Name);
				MsgBox.Show(this,ex.Message);
			}
		}

		///<summary>ALERT-OPEN: OpenSetup Clearinghouse, Edit Clearinghouse on the practice's clearinghouse at the clinic selected now, with its
		///clinics' rows, as Clearinghouses' double-click opens it (Setup, as its menu).</summary>
		private void OpenWorkflowAlertClearinghouse(long clearinghouseNum) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			if(!FormClearinghouses.ShowEditForHq(clearinghouseNum,Clinics.ClinicNum)) {
				MsgBox.Show(this,"The clearinghouse has been deleted.");
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Clearinghouses");
			PollWorkflowAlertsSoon();
		}

		///<summary>ALERT-OPEN: OpenSetup Carrier, Edit Carrier as the carrier list opens it (read-only without CarrierEdit, the window's own check).
		///</summary>
		private void OpenWorkflowAlertCarrier(long carrierNum) {
			Carrier carrier=Carriers.GetCarrier(carrierNum);
			if(carrier==null || carrier.CarrierNum==0) {
				MsgBox.Show(this,"The carrier has been deleted.");
				return;
			}
			using FormCarrierEdit formCarrierEdit=new FormCarrierEdit();
			formCarrierEdit.CarrierCur=carrier.Copy();
			formCarrierEdit.ShowDialog();
			if(formCarrierEdit.DialogResult==System.Windows.Forms.DialogResult.OK) {
				DataValid.SetInvalid(InvalidType.Carriers);
			}
			PollWorkflowAlertsSoon();
		}

		///<summary>ALERT-OPEN: OpenSetup EmailAddress, Edit Email Address as Setup > E-mail's list opens it (Setup, as its menu).</summary>
		private void OpenWorkflowAlertEmailAddress(long emailAddressNum) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			OpenPmsDentalBusiness.EmailAddress? emailAddress=EmailAddresses.GetOne(emailAddressNum);//the specification's EmailAddress is the Api one
			if(emailAddress==null) {
				MsgBox.Show(this,"The e-mail address has been deleted.");
				return;
			}
			using FormEmailAddressEdit formEmailAddressEdit=new FormEmailAddressEdit(emailAddress,isOpenedFromEmailSetup:true);
			formEmailAddressEdit.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Email");
			PollWorkflowAlertsSoon();
		}

		///<summary>ALERT-OPEN: OpenAppointment, Edit Appointment with its patient selected, as a program alert's appointment opens it; the window's own
		///check (AppointmentEdit, or AppointmentCompleteEdit for a completed one).</summary>
		private void OpenWorkflowAlertAppointment(long aptNum) {
			Appointment? appointment=Appointments.GetOneApt(aptNum);
			Patient? patient=appointment==null ? null : Patients.GetPat(appointment.PatNum);
			if(appointment==null || patient==null) {
				MsgBox.Show(this,"The appointment has been deleted.");
				return;
			}
			GlobalFormOpenDental.PatientSelected(patient,false);
			using FormApptEdit formApptEdit=new FormApptEdit(appointment.AptNum);
			formApptEdit.ShowDialog();
			PollWorkflowAlertsSoon();
		}

		///<summary>CH-AUTO-2: the claim an alert names (OpenClaim), in Edit Claim, as Claims to Send opens it.</summary>
		private void OpenWorkflowAlertClaim(long claimNum) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			OpenPmsDentalBusiness.Claim? claim=Claims.GetClaim(claimNum);//the specification's Claim is OpenPmsDentalBusiness.Api.Claim
			if(claim==null) {
				MsgBox.Show(this,"The claim has been deleted.");
				return;
			}
			using FormClaimEdit formClaimEdit=new FormClaimEdit(claim,Patients.GetPat(claim.PatNum),Patients.GetFamily(claim.PatNum));
			formClaimEdit.ShowDialog();
		}

		///<summary>CH-AUTO-2: the ERA an alert names (OpenEra), in the ERA's window, as the ERA list opens it.</summary>
		private void OpenWorkflowAlertEra(long etransNum) {
			Etrans? etrans=Etranss.GetEtrans(etransNum);
			if(etrans==null || etrans.Etype!=EtransType.ERA_835) {
				MsgBox.Show(this,"This ERA no longer exists.");
				return;
			}
			EtransL.ViewFormForEra(etrans,this);
		}

		///<summary>CH-AUTO-2: the task an alert names (OpenTask: ActionKeys.TaskNum, the follow-up task, not the alert's own), as Task Search opens it.
		///</summary>
		private void OpenWorkflowAlertTask(long taskNum) {
			FormTaskEdit? formTaskEdit=FormTaskEdit.CreateFor(taskNum);
			if(formTaskEdit==null) {
				MsgBox.Show(this,"The task no longer exists.");
				return;
			}
			formTaskEdit.Show();
		}

		///<summary>CH-AUTO-2: the procedure an alert names (CompleteAttachments), in Attachments for the Claim (CH-AUTO-3), where anyone may save a
		///draft and its provider completes them. The patient is the alert's PatNum, or the procedure's when the alert gives none.</summary>
		private void OpenWorkflowAlertAttachments(long procNum,long patNum) {
			if(patNum<=0) {
				patNum=Procedures.GetOneProc(procNum,false)?.PatNum??0;
			}
			if(patNum<=0) {
				MsgBox.Show(this,"This procedure no longer exists.");
				return;
			}
			FormProcedureAttachments.ShowForProcedures(this,patNum,new List<long> { procNum });
			PollWorkflowAlertsSoon();
		}

		///<summary>OS-VENDOR: the payment an alert names, in the payment window, as CareCredit Transactions opens one.</summary>
		private void OpenWorkflowAlertPayment(long payNum) {
			Payment? payment=Payments.GetPayment(payNum);
			if(payment==null) {
				MsgBox.Show(this,"This payment no longer exists.");
				return;
			}
			Patient? patient=Patients.GetPat(payment.PatNum);
			if(patient==null) {
				MsgBox.Show(this,"This payment's patient no longer exists.");
				return;
			}
			Family family=Patients.GetFamily(patient.PatNum);
			using FormPayment formPayment=new FormPayment(patient,family,payment,false);
			formPayment.ShowDialog();
		}

		///<summary>READS-L1: the deposit whose send to QuickBooks Online is in doubt, with the permission of Manage > Deposits.</summary>
		private async void OpenWorkflowAlertDeposit(long depositNum) {
			if(!Security.IsAuthorized(EnumPermType.DepositSlips,DateTime.Today)) {
				return;
			}
			try {
				OpenPmsDentalBusiness.Deposit? deposit=await System.Threading.Tasks.Task.Run(() => Deposits.GetOne(depositNum));
				if(IsDisposed) {
					return;
				}
				if(deposit==null) {
					MsgBox.Show(this,"This deposit no longer exists.");
					return;
				}
				using FormDepositEdit formDepositEdit=new FormDepositEdit(deposit);
				formDepositEdit.ShowDialog();
				PollWorkflowAlertsSoon();
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"The deposit could not be opened."),ex);
			}
		}

		///<summary>READS-L1: Client Certificate as the setup of the program link opens it, with both permissions.</summary>
		private void OpenWorkflowAlertPdmpCertificate(long clinicNum) {
			if(!Security.IsAuthorized(EnumPermType.Setup) || !Security.IsAuthorized(EnumPermType.ManageHighSecurityProgProperties)) {
				return;
			}
			using FormPdmpClientCertificate formPdmpClientCertificate=new FormPdmpClientCertificate(Programs.GetCur(ProgramName.Bamboo),clinicNum);
			formPdmpClientCertificate.ShowDialog();
			PollWorkflowAlertsSoon();
		}

		///<summary>OS-VENDOR: the setup window of the program link an alert names (Podium, CareCredit, PaySimple, Transworld), as Program Links opens
		///it.</summary>
		private void OpenWorkflowAlertProgramLink(long programNum) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			Program? program=Programs.GetProgram(programNum);
			switch(program?.ProgName) {
				case nameof(ProgramName.Podium):
					using(FormPodiumSetup formPodiumSetup=new FormPodiumSetup()) {
						formPodiumSetup.ShowDialog();
					}
					return;
				case nameof(ProgramName.CareCredit):
					using(FormCareCreditSetup formCareCreditSetup=new FormCareCreditSetup()) {
						formCareCreditSetup.ShowDialog();
					}
					return;
				case nameof(ProgramName.PaySimple):
					using(FormPaySimpleSetup formPaySimpleSetup=new FormPaySimpleSetup()) {
						formPaySimpleSetup.ShowDialog();
					}
					return;
				case nameof(ProgramName.Transworld):
					using(FormTransworldSetup formTransworldSetup=new FormTransworldSetup()) {
						formTransworldSetup.ShowDialog();
					}
					return;
			}
			MsgBox.Show(this,"This alert's program link has no setup window to open.");
		}

		private WorkflowAccess? GetWorkflowAccess() {
			SystemCapabilities? systemCapabilities=_workflowAlertMonitor?.Capabilities;
			if(systemCapabilities==null) {
				return null;
			}
			return WorkflowAccess.FromCapabilities(systemCapabilities,x => Security.IsAuthorized(x,true));
		}

		///<summary>Setup > Manage > Workflow: the setup part (UI-ORG-1, U9).</summary>
		private void menuItemWorkflow_Click(object sender,EventArgs e) {
			OpenWorkflow(WorkflowPart.Setup,WorkflowTab.Jobs,0);
		}

		///<summary>Opens the Workflow window of a part on a tab (brings it to the front when it is open); patNum, for History, the patient to show. When the
		///capabilities were not read yet (the alert check off, or its first poll not back), they are read now, on a background thread. When the API cannot
		///serve the part, the window opens and says why (WorkflowEntry; owner, 2026-12-02). ALERTS-ONE: actionOnWindow, instead of the tab, for an
		///alert's Open (its run on Runs, or its job).</summary>
		private async void OpenWorkflow(WorkflowPart workflowPart,WorkflowTab workflowTab,long patNum,Action<FrmWorkflow>? actionOnWindow=null) {
			try {
				await OpenWorkflowAsync(workflowPart,workflowTab,patNum,actionOnWindow);
			}
			catch(Exception ex) when(ex is ApiException || ex is InvalidOperationException) {
				ApiLog.Write("Workflow: the window could not be opened: "+ex.GetType().Name);
				MsgBox.Show(this,ex.Message);
			}
		}

		private FrmWorkflow? GetWorkflowWindow(WorkflowPart workflowPart) {
			return workflowPart==WorkflowPart.Daily ? _frmWorkflowDaily : _frmWorkflowSetup;
		}

		private async System.Threading.Tasks.Task OpenWorkflowAsync(WorkflowPart workflowPart,WorkflowTab workflowTab,long patNum,
			Action<FrmWorkflow>? actionOnWindow)
		{
			FrmWorkflow? frmWorkflowOpen=GetWorkflowWindow(workflowPart);
			if(frmWorkflowOpen!=null) {
				frmWorkflowOpen.Activate();
				if(frmWorkflowOpen.UnavailableText!="") {
					frmWorkflowOpen.Recheck();//its empty state: look again
				}
				else if(actionOnWindow!=null) {
					actionOnWindow(frmWorkflowOpen);
				}
				else if(workflowTab==WorkflowTab.History && patNum!=0) {
					frmWorkflowOpen.ShowPatientHistory(patNum);
				}
				else {
					frmWorkflowOpen.SelectTab(workflowTab);
				}
				return;
			}
			WorkflowWindowContext workflowWindowContext=await GetWorkflowContextAsync(workflowPart,patNum,isRecheck:false);
			frmWorkflowOpen=GetWorkflowWindow(workflowPart);
			if(frmWorkflowOpen!=null) {
				frmWorkflowOpen.Activate();//opened meanwhile
				return;
			}
			FrmWorkflow frmWorkflow=new FrmWorkflow(workflowWindowContext) { TabInitial=workflowTab };
			if(workflowWindowContext.UnavailableText=="") {
				actionOnWindow?.Invoke(frmWorkflow);//before Show: the tab it opens on, and the run or job
			}
			if(workflowPart==WorkflowPart.Daily) {
				_frmWorkflowDaily=frmWorkflow;
				frmWorkflow.FormClosed+=(sender,e) => _frmWorkflowDaily=null;
			}
			else {
				_frmWorkflowSetup=frmWorkflow;
				frmWorkflow.FormClosed+=(sender,e) => _frmWorkflowSetup=null;
			}
			frmWorkflow.Show();
		}

		///<summary>The Workflow window's context for a part: reads the capabilities first when they were not read (or, isRecheck, anew: the empty state's
		///Refresh), on a background thread; the empty state's when the API cannot serve the part (WorkflowEntry; owner, 2026-12-02). Its FuncRecheck looks
		///again.</summary>
		private async System.Threading.Tasks.Task<WorkflowWindowContext> GetWorkflowContextAsync(WorkflowPart workflowPart,long patNum,bool isRecheck) {
			bool hasAddress=ApiConnection.GetAddress()!=null;
			if(hasAddress && (isRecheck || GetWorkflowAccess()==null) && _workflowAlertStatus.State!=WorkflowAlertMonitorState.Ended
				&& Security.CurUser!=null)
			{
				WorkflowAlertMonitor workflowAlertMonitor=GetOrCreateWorkflowMonitor();
				if(isRecheck) {
					workflowAlertMonitor.ForgetCapabilities();
				}
				Cursor=System.Windows.Forms.Cursors.WaitCursor;
				try {
					WorkflowAlertStatus workflowAlertStatus=await System.Threading.Tasks.Task.Run(workflowAlertMonitor.Poll);
					ApplyWorkflowStatus(workflowAlertMonitor,workflowAlertStatus);
				}
				finally {
					Cursor=System.Windows.Forms.Cursors.Default;
				}
			}
			WorkflowAccess? workflowAccess=GetWorkflowAccess();
			WorkflowUnavailable? workflowUnavailable=WorkflowEntry.GetUnavailable(hasAddress,_workflowAlertStatus,workflowAccess,workflowPart);
			WorkflowWindowContext workflowWindowContext=workflowUnavailable==null ? CreateWorkflowContext(workflowAccess!,patNum)
				: new WorkflowWindowContext { UnavailableText=workflowUnavailable.Text,IsLoadAutomatic=false };
			workflowWindowContext.Part=workflowPart;
			workflowWindowContext.FuncRecheck=() => GetWorkflowContextAsync(workflowPart,patNum,isRecheck:true);
			return workflowWindowContext;
		}

		///<summary>What the Workflow window needs from the program: the API through this sign-in's session, the practice's time zone, the names and the
		///pick lists of the program's records.</summary>
		private WorkflowWindowContext CreateWorkflowContext(WorkflowAccess workflowAccess,long patNum) {
			SystemCapabilities systemCapabilities=_workflowAlertMonitor!.Capabilities!;
			WorkflowWindowContext workflowWindowContext=new WorkflowWindowContext();
			workflowWindowContext.Access=workflowAccess;
			workflowWindowContext.Time=WorkflowTime.FromZoneName(systemCapabilities.TimeZone);
			workflowWindowContext.FuncCreateLoader=() => new WorkflowLoader(new ApiWorkflow(ApiConnection.GetSession(),ApiConnection.ETags,systemCapabilities),workflowAccess);
			workflowWindowContext.HasClinics=PrefC.HasClinicsEnabled;
			workflowWindowContext.FuncClinicName=x => x==null ? "" : Clinics.GetAbbr(x.Value);
			workflowWindowContext.FuncUserName=x => x==null ? "" : Userods.GetName(x.Value);
			Dictionary<long,string> dictPatientNames=new Dictionary<long,string>();
			workflowWindowContext.FuncPatientName=x => {
				if(x==null || x.Value<=0) {
					return "";
				}
				lock(dictPatientNames) {
					if(!dictPatientNames.TryGetValue(x.Value,out string? name)) {
						name=Patients.GetNameLF(x.Value);
						dictPatientNames[x.Value]=name;
					}
					return name;
				}
			};
			workflowWindowContext.FuncChoices=GetWorkflowChoices;
			workflowWindowContext.FuncReadNames=RecordNameReader.ReadAsSeen;//NAMES: the claims and appointments run items are about, named
			workflowWindowContext.ActionOpenRecord=x => BeginInvoke(() => OpenRecordName(x));//NAMES: a double-click on a run item
			workflowWindowContext.FuncSelectPatient=() => {
				FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
				frmPatientSelect.ShowDialog();
				return frmPatientSelect.IsDialogOK ? frmPatientSelect.PatNumSelected : 0;
			};
			//SEAT-DATE-3: the code groups window's picker, Procedure Codes in selection mode with several codes at once.
			workflowWindowContext.FuncPickProcCodes=() => {
				using FormProcCodes formProcCodes=new FormProcCodes();
				formProcCodes.IsSelectionMode=true;
				formProcCodes.CanAllowMultipleSelections=true;
				if(formProcCodes.ShowDialog()!=System.Windows.Forms.DialogResult.OK) {
					return new List<string>();
				}
				return formProcCodes.ListProcedureCodesSelected.Select(x => x.ProcCode).ToList();
			};
			//SEAT-DATE-3: the records the Settings tab's ReferenceList entries name (the carriers of the claims dated on the seat), from the caches.
			workflowWindowContext.References=ApiSettingReferences.ForThisDatabase();
			workflowWindowContext.PatNumCurrent=patNum!=0 ? patNum : PatNumCur;
			workflowWindowContext.RefreshInterval=TimeSpan.FromSeconds(Math.Max(0,PrefC.GetInt(PrefName.AlertCheckFrequencySeconds)));
			WorkflowAlertMonitor workflowAlertMonitor=_workflowAlertMonitor;
			workflowWindowContext.FuncIsInactive=workflowAlertMonitor.IsInactive;
			//INSCHECK-TIME (consistency-fixes.md, section 3): the insurance check's times are Scheduled Processes' Ins Verify Batch rows.
			workflowWindowContext.IsPracticeScheduleServed=InsuranceCheckSchedule.IsServed(systemCapabilities);
			workflowWindowContext.IsRecallSyncServed=RecallSyncSchedule.IsServed(systemCapabilities);//SP-RECALL: and Recall Sync's, its Recall Sync rows
			workflowWindowContext.ActionOpenScheduledProcesses=() => MenuItemScheduledProcesses_Click(this,EventArgs.Empty);
			//OS-DATA (od-service-jobs-api.md, section 4): the claim snapshot job's time is Preferences' run time (Family - General, the third top node),
			//an HIE export job's the export time of HIE Setup.
			workflowWindowContext.IsClaimSnapshotServed=DataJobs.IsServed(systemCapabilities,DataJobs.FeatureClaimSnapshot);
			workflowWindowContext.ActionOpenPreferences=() => LaunchPrerencesWithMenuItem(2);
			workflowWindowContext.ActionOpenHieSetup=() => menuItemHIE_Click(this,EventArgs.Empty);
			return workflowWindowContext;
		}

		///<summary>The program's records a Reference field picks from: clinics, task lists, task priorities, users (not hidden).</summary>
		private static List<KeyValuePair<long,string>> GetWorkflowChoices(WorkflowReferenceKind workflowReferenceKind) {
			switch(workflowReferenceKind) {
				case WorkflowReferenceKind.Clinic:
					return Clinics.GetDeepCopy(true).Select(x => new KeyValuePair<long,string>(x.ClinicNum,x.Abbr)).ToList();
				case WorkflowReferenceKind.TaskList:
					return TaskLists.GetAll().Select(x => new KeyValuePair<long,string>(x.TaskListNum,x.Descript)).ToList();
				case WorkflowReferenceKind.TaskPriority:
					return Defs.GetDefsForCategory(DefCat.TaskPriorities,true).Select(x => new KeyValuePair<long,string>(x.DefNum,x.ItemName)).ToList();
				case WorkflowReferenceKind.User:
					return Userods.GetDeepCopy(true).Select(x => new KeyValuePair<long,string>(x.UserNum,x.UserName)).ToList();
			}
			return new List<KeyValuePair<long,string>>();
		}

		///<summary>At log off and exit: both windows closed, the monitor dropped (the session is ended by ApiConnection.EndSession).</summary>
		private void EndWorkflow() {
			_workflowAlertMonitor=null;
			_workflowAlertStatus=new WorkflowAlertStatus(WorkflowAlertMonitorState.Off,0,false,"");
			FrmWorkflow? frmWorkflowDaily=_frmWorkflowDaily;
			FrmWorkflow? frmWorkflowSetup=_frmWorkflowSetup;
			_frmWorkflowDaily=null;
			_frmWorkflowSetup=null;
			frmWorkflowDaily?.Close();
			frmWorkflowSetup?.Close();
		}
	}
}
