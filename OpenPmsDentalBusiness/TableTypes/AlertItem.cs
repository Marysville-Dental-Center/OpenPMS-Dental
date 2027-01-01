using System;
using System.Collections.Generic;
using System.ComponentModel;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>Any row in this table will show up in the main menu of Open Dental to get the attention of the user.
	///The user will be able to click on the alert and take an action.  The actions available to the user are also determined in this row.</summary>
	[Serializable()]
	[CrudTable(IsSynchable=true)]
	public class AlertItem:TableBase{
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long AlertItemNum;
		///<summary>FK to clinic.ClinicNum. Can be 0 or -1. -1 indicates show the alert in all clinics.</summary>
		public long ClinicNum;
		///<summary>What is displayed in the menu item.</summary>
		public string Description;
		///<summary>Enum:AlertType Identifies what type of alert this row is.</summary>
		public AlertType Type;
		///<summary>Enum:SeverityType The severity will help determine what color this alert should be in the main menu.</summary>
		public SeverityType Severity;
		///<summary>Enum:ActionType Bitwise flag that represents what actions are available for this alert.</summary>
		public ActionType Actions;
		///<summary>Enum:FormType The form to open when the user clicks "Open Form".</summary>
		public FormType FormToOpen;
		///<summary>A FK to a table associated with the AlertType.  0 indicates not in use.</summary>
		public long FKey;
		///<summary>Like description, but more specific. When set use ActionType.ShowItemValue to show this variable within a MsgBoxCopyPaste window.</summary>
		public string ItemValue;
		///<summary>FK to Userod.UserNum.  Will only be shown to that specific user.  0 is all users.</summary>
		public long UserNum;
		///<summary>Date this row was added to the database. Not editable by the user</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.DateTEntry)]
		public DateTime SecDateTEntry;
		///<summary>Helper dictionary for sorting the ActionType enum in a particular way for display purposes.</summary>
		private static Dictionary<ActionType,int> _dictActionTypeOrder=new Dictionary<ActionType, int> 
		{
			{ ActionType.OpenForm, 1 },
			{ ActionType.ShowItemValue, 2 },
			{ ActionType.MarkAsRead, 3 },
			{ ActionType.Delete, 4 },
			{ ActionType.None, 5 },
		};

		public AlertItem() {
			
		}

		///<summary></summary>
		public AlertItem Copy() {
			return (AlertItem)this.MemberwiseClone();
		}

		public override bool Equals(object obj) {
			AlertItem alert=obj as AlertItem;
			if(alert==null) {
				return false;
			}
			return this.AlertItemNum==alert.AlertItemNum
				&& this.ClinicNum==alert.ClinicNum
				&& this.Description==alert.Description
				&& this.Type==alert.Type
				&& this.Severity==alert.Severity
				&& this.Actions==alert.Actions;
		}

		public override int GetHashCode() {
			return base.GetHashCode();
		}

		///<summary>Comparer used to order the ActionType for display purposes.</summary>
		public static int CompareActionType(ActionType x, ActionType y) {
			return _dictActionTypeOrder[x].CompareTo(_dictActionTypeOrder[y]);
		}
	}

	///<summary>Enum representing different alert types. Any additional entries to this enum will need to be linked to the AlertCategory table. Do so with by calling the helper method in ConvertDatabases8. There will be one link to this type's specific category and one link to AlertCategory with InternalName 'OdAllTypes'.</summary>
	public enum AlertType {
		//1 to 38, as marked: nothing raises them any more, neither the program nor the OpenPMS API (2026-12-31). Alert Categories does not list them; a stored alert is
		//still read and shown, and a stored link stays when its category is saved.
		///<summary>0 - Generic. Informational. Has no action of its own, but may name a window to open (FormMedLabEdit)</summary>
		Generic,
		///<summary>1 - Opens the Online Payments Window when clicked</summary>
		[Description("Online Payments Pending"),ReservedEnumValue("Nothing raises it any more.")]
		OnlinePaymentsPending,
		///<summary>2 - Only used by Open Dental HQ. The server monitoring incoming voicemails is not working.</summary>
		[Description("Voice Mail Monitor Issues"),IsODHQ()]
		VoiceMailMonitor,
		///<summary>3 - Opens the Radiology Order List window when clicked.</summary>
		[Description("Radiology Orders"),ReservedEnumValue("Nothing raises it any more.")]
		RadiologyProcedures,
		///<summary>4 - A patient has clicked "Request Callback" on an e-Confirmation.</summary>
		[Description("Patient Requests Callback"),ReservedEnumValue("Nothing raises it any more.")]
		CallbackRequested,
		///<summary>5 - Alerts related to the Web Sched New Pat eService.</summary>
		[Description("Online Scheduling, New Patient"),ReservedEnumValue("Nothing raises it any more.")]
		WebSchedNewPat,
		///<summary>6 - Alerts related to Web Sched New Patient Appointments.</summary>
		[Description("Online Scheduling, New Patient Appointment Created"),ReservedEnumValue("Nothing raises it any more.")]
		WebSchedNewPatApptCreated,
		///<summary>7 - A number is not able to receive text messages.</summary>
		[Description("Number Barred From Texting"),ReservedEnumValue("Nothing raises it any more.")]
		NumberBarredFromTexting,
		///<summary>8 - The number of MySQL connections to the server has exceeded half the allowed number of connections.</summary>
		[Description("MySQL Maximum Connection Issues"),ReservedEnumValue("Nothing raises it any more.")]
		MaxConnectionsMonitor,
		///<summary>9 - Alerts related to new ASAP appointments via web sched.</summary>
		[Description("Online Scheduling, ASAP Appointment Created"),ReservedEnumValue("Nothing raises it any more.")]
		WebSchedASAPApptCreated,
		///<summary>10 - Only used by Open Dental HQ. The Asterisk Server is not processing messages or is getting all blank payloads.</summary>
		[Description("Phone Tracking Server Issues"),IsODHQ()]
		AsteriskServerMonitor,
		///<summary>11 - Multiple computers are running eConnector services. There should only ever be one.</summary>
		[Description("Multiple Connection Services"),ReservedEnumValue("Nothing raises it any more.")]
		MultipleEConnectors,
		///<summary>12 - The eConnector is in a critical state and not currently turned on. There should only ever be one.</summary>
		[Description("Connection Service Down"),ReservedEnumValue("Nothing raises it any more.")]
		EConnectorDown,
		///<summary>13 - The eConnector has an error that is not critical but is worth looking into. There should only ever be one.</summary>
		[Description("Connection Service Error"),ReservedEnumValue("Nothing raises it any more.")]
		EConnectorError,
		///<summary>14 - Alerts related to DoseSpot provider registration.</summary>
		[Description("DoseSpot Provider Registered"),ReservedEnumValue("Nothing raises it any more.")]
		DoseSpotProviderRegistered,
		///<summary>15 - Alerts related to DoseSpot clinic registration.</summary>
		[Description("DoseSpot Clinic Registered"),ReservedEnumValue("Nothing raises it any more.")]
		DoseSpotClinicRegistered,
		///<summary>16 - An appointment has been created via Web Sched Recall.</summary>
		[Description("Online Scheduling, Recall Appointment Created"),ReservedEnumValue("Nothing raises it any more.")]
		WebSchedRecallApptCreated,
		///<summary>17 - Alerts related to turning clinics on or off for eServices.</summary>
		[Description("Clinic Feature Changed"),ReservedEnumValue("Nothing raises it any more.")]
		ClinicsChanged,
		///<summary>18 - Alerts related to turning clinics on or off for eServices. Internal, not displayed to the customer.
		///Will be processed by the eConnector and then deleted.</summary>
		[Description("Clinic Feature Changed (internal)"),ReservedEnumValue("Nothing raises it any more.")]
		ClinicsChangedInternal,
		///<summary>19 - Multiple computers are running OpenDentalServices. There should only ever be one.</summary>
		[Description("Multiple OpenDentalServices"),ReservedEnumValue("Nothing raises it any more.")]
		MultipleOpenDentalServices,
		///<summary>20 - OpenDentalService is down.</summary>
		[Description("OpenDentalService Down"),ReservedEnumValue("Nothing raises it any more.")]
		OpenDentalServiceDown,
		///<summary>21 - Triggered when a new WebMail is received from the patient portal.</summary>
		[Description("New WebMail"),ReservedEnumValue("Nothing raises it any more.")]
		WebMailReceived,
		///<summary>22 - Triggered when the consecutive count of failed emails for clinic reaches greater than the value set in 
		///EmailAlertMaxConsecutiveFails preference.</summary>
		[Description("E-mail Send Failures"),ReservedEnumValue("Nothing raises it any more.")]
		EconnectorEmailTooManySendFails,
		///<summary>23 - Alert the user for things like not making a local supplemental backup within the last month.</summary>
		[Description("Supplemental Backups"),ReservedEnumValue("Nothing raises it any more.")]
		SupplementalBackups,
		///<summary>24 - Alert the user that the local time on the eConnector does not closely match the time of the database.  Intended to only have
		///one instance max.</summary>
		[Description("Connection Service Time"),ReservedEnumValue("Nothing raises it any more.")]
		EConnectorMySqlTime,
		///<summary>25 - Alert the user that there are CareCredit batch errors.</summary>
		[Description("CareCredit Batch Errors"),ReservedEnumValue("Nothing raises it any more.")]
		CareCreditBatchError,
		///<summary>26 - Alert the user that there are patients who have texted to indicate they have arrived for their appointment.</summary>
		[Description("Patient Arrival"),ReservedEnumValue("Nothing raises it any more.")]
		PatientArrival,
		///<summary>27 - Alert the user that there are new secure emails that have been downloaded.</summary>
		[Description("New Secure Email"),ReservedEnumValue("Nothing raises it any more.")]
		EmailSecure,
		///<summary>28 - An appointment has been created via Web Sched Exising Pat</summary>
		[Description("Online Scheduling, Existing Patient Appointment Created"),ReservedEnumValue("Nothing raises it any more.")]
		WebSchedExistingPatApptCreated,
		///<summary>29 - Alert the user when they're approaching their Cloud Session Limit (determined by CloudAlertWithinLimit pref)</summary>
		[Description("Cloud Sessions Limit"),ReservedEnumValue("Nothing raises it any more.")]
		CloudAlertWithinLimit,
		///<summary>30 - Alert that web forms are ready to be retrieved.</summary>
		[Description("Web Forms Ready to Retrieve"),ReservedEnumValue("Nothing raises it any more.")]
		WebFormsReady,
		///<summary>31 - Alert HQ that a push hub client has reached its failure threshold or all push hub clients are failing</summary>
		[Description("Push Hub client is down"),IsODHQ]
		PushHubDown,
		///<summary>32 - Alert that user action is required after an update.</summary>
		[Description("Update Completed - Action Required"),ReservedEnumValue("Nothing raises it any more.")]
		Update,
		///<summary>33 - Alert.</summary>
		[Description("Replication Monitor Warning"),ReservedEnumValue("Nothing raises it any more.")]
		ReplicationMonitor,
		///<summary>34 - Alert that no recalls have sent in a period of time.</summary>
		[Description("Online Scheduling, Recall Messages Not Sending"),ReservedEnumValue("Nothing raises it any more.")]
		WebSchedRecallsNotSending,
		///<summary>35 - Alert if an account using 10DLC goes over their daily max limit or if we've neglected to set up our pref correctly</summary>
		[Description("Clinic Has Gone Over Daily Max Message Limit for TenDlc"),ReservedEnumValue("Nothing raises it any more.")]
		TenDlc,
		///<summary>36 - Alert if a clinic is not signed for eConfirmations but is trying to use the AddToCalendar tag. FKey on this alert type is used to determine
		///the type of autocomm that created this alert rather than a FKey to a db row.</summary>
		[Description("Invalid Tag in Automated Messages (AddToCalendar)"),ReservedEnumValue("Nothing raises it any more.")]
		AddToCalendar,
		///<summary>37 - Alert that is created when an eClipboard/ODM/ODT device tries to get a tooth chart image, but their eConn server is missing 
		///a specific redistributable that allows the creation of the image.</summary>
		[Description("Couldn't generate a tooth chart or perio chart image in the mobile app"),ReservedEnumValue("Nothing raises it any more.")]
		EConnectorRedistributableMissing,
		///<summary>38 - Alert that is created when the SMSQueuer is turned on but no Broadcaster Servers are configured to send out text messages. Requires Engineers to update BroadcasterThreadSettings.</summary>
		[Description("The SMS thread is not configured to run and we have queued messages."),ReservedEnumValue("Nothing raises it any more.")]
		SMSThread,
		///<summary>39 - Alert that is created when a procedure or group note's signature is cleared by another user editing that note.</summary>
		[Description("Procedure or Group Note's Signature Cleared")]
		SignatureCleared,
		///<summary>40 - Alert that is created when an error occurs while uploading an image to Pearl or processing Pearl results.</summary>
		[Description("Pearl AI Imaging Error")]
		Pearl,
		//41 to 45 were added by Open Dental 25.1. They belong to services this program does not have, so nothing here raises them. They are defined
		//so that alertitem and alertcategorylink rows written by Open Dental load, and they are hidden from alert category setup.
		///<summary>41 - Reserved. Upload or result errors from the BetterDiagnostics imaging service (not in this program).</summary>
		[Description("BetterDiagnostics Error"),ReservedEnumValue("BetterDiagnostics is an Open Dental hosted service.")]
		BetterDiagnostics,
		///<summary>42 - Reserved. Billing found email and text templates without the Message-to-Pay link tag (Message-to-Pay is not in this program).</summary>
		[Description("Message-to-Pay Tag Missing"),ReservedEnumValue("Message-to-Pay is an Open Dental hosted service.")]
		MessageToPayTag,
		///<summary>43 - Reserved. Progress of a mass email audience upload (mass email is not in this program).</summary>
		[Description("Mass Email Upload"),ReservedEnumValue("Mass email is an Open Dental hosted service.")]
		MassEmailUpload,
		///<summary>44 - Reserved. Commlogs were made for a sent mass email (mass email is not in this program).</summary>
		[Description("Mass Email Receipt"),ReservedEnumValue("Mass email is an Open Dental hosted service.")]
		MassEmailReceipt,
		///<summary>45 - Reserved. Open Dental HQ only: a notification HQ sent to an office.</summary>
		[Description("HQ Notification"),IsODHQ]
		HQNotification,
		//46 to 50 were added by Open Dental 25.4 and 51 by 26.1 (OpenDentalDiffDocumentation25-4.xml, 26-1.xml). 46 to 49 and 51 are raised by
		//Open Dental's eConnector, ODTouch and eClipboard, which this program does not have. 50 belongs to the PaySuite integration, which is not
		//built yet; it stays hidden until that integration is enabled. All are defined so that rows written by Open Dental load.
		///<summary>46 - Reserved. The eConnector could not save signed treatment plan PDFs to the patient's image folder.</summary>
		[Description("Treatment Plan Images Folder Inaccessible"),ReservedEnumValue("Raised by the Open Dental eConnector.")]
		TreatmentPlanImagesFolderInaccesible,
		///<summary>47 - Reserved. The eConnector could not save signed payment plan PDFs to the patient's image folder.</summary>
		[Description("Payment Plan Images Folder Inaccessible"),ReservedEnumValue("Raised by the Open Dental eConnector.")]
		PaymentPlanImagesFolderInaccesible,
		///<summary>48 - Reserved. A mobile app could not create or open a patient's image folder.</summary>
		[Description("Cannot Create or Access Patient Folder"),ReservedEnumValue("Raised by Open Dental's mobile apps through the eConnector.")]
		CannotCreateOrAccessPatientFolder,
		///<summary>49 - Reserved. No default email address is set for eServices.</summary>
		[Description("Default Email Not Set"),ReservedEnumValue("Raised by Open Dental eServices.")]
		DefaultEmailNotSet,
		///<summary>50 - Reserved until the PaySuite integration is built: a summary of PaySuite postings and problems. Opens FrmPaySuiteReconciliation
		///(FormType 21).</summary>
		[Description("PaySuite"),ReservedEnumValue("PaySuite is not built yet; vendor items stay hidden until the office enables them.")]
		PaySuite,
		///<summary>51 - Reserved (Open Dental 26.1). eConnector listener firewall rules failed.</summary>
		[Description("Connection Service Listener Error"),ReservedEnumValue("Raised by the Open Dental eConnector.")]
		EServiceListenerError,
		//52 to 54 were added by Open Dental 26.2 (OpenDentalDiffDocumentation26-2.xml). They are raised by the Open Dental Service's MariaDB backups
		//and by the Open Dental eConnector, which this program does not have. Defined so that rows written by Open Dental load.
		///<summary>52 - Reserved (Open Dental 26.2). The Open Dental Service's full MariaDB backup encountered an error.</summary>
		[Description("MariaDB Full Backup Error"),ReservedEnumValue("Raised by the Open Dental Service's MariaDB backup.")]
		MariaDbFullBackupError=52,
		///<summary>53 - Reserved (Open Dental 26.2). The Open Dental Service's incremental MariaDB backup encountered an error.</summary>
		[Description("MariaDB Incremental Backup Error"),ReservedEnumValue("Raised by the Open Dental Service's MariaDB backup.")]
		MariaDbIncrementalBackupError=53,
		///<summary>54 - Reserved (Open Dental 26.2). The eConnector failed to connect.</summary>
		[Description("Connection Service Critical"),ReservedEnumValue("Raised by the Open Dental eConnector.")]
		EConnectorCritical=54,
		//This program's own values count down from 127: alertitem.Type, alertcategorylink.AlertType and alertsub.Type are tinyint(4), so 10000 and up
		//do not fit, and Open Dental's own values count up from 0 (docs/port-notes/FORK-ENUMS.md, "tinyint enums"). 127 to 120: routine maintenance;
		//119 to 112: inventory tracking; 111 to 104: the OpenPMS API.
		//126, 127, 118 and 119 are no longer raised since OS-ALERTS (docs/specs/od-service-jobs-api.md, section 3; owner, 2026-12-12): the OpenPMS
		//API's alert checks raise these reminders as workflow alerts (MaintenanceReminders, InventoryAlerts), and each of its passes deletes the
		//program's rows of these types with their read marks. They stay defined because alertitem, alertread, alertsub and alertcategorylink rows
		//still hold them and are still read (the Alerts menu, Open), and a fork value is never reused. Alert Categories does not list them, nor 111, as the types of Open Dental's that nothing raises.
		///<summary>127 - Routine maintenance (fork only): a maintenance item entered its reminder lead time. One per item and assigned user
		///(UserNum), FKey the MaintItemNum. No longer raised (OS-ALERTS); its rows are still read.</summary>
		[Description("Maintenance Due Soon"),ReservedEnumValue("Nothing raises it any more.")]
		MaintenanceDueSoon=127,
		///<summary>126 - Routine maintenance (fork only): a maintenance item is overdue. One per item and assigned user (UserNum), FKey the
		///MaintItemNum. Replaced MaintenanceDueSoon. No longer raised (OS-ALERTS); its rows are still read.</summary>
		[Description("Maintenance Overdue"),ReservedEnumValue("Nothing raises it any more.")]
		MaintenanceOverdue=126,
		///<summary>119 - Inventory tracking (fork only): a supply's on hand is at or below its reorder level. FKey is the SupplyNum. Opens the Supply
		///Inventory window. No longer raised (OS-ALERTS); its rows are still read.</summary>
		[Description("Inventory Low Stock"),ReservedEnumValue("Nothing raises it any more.")]
		InventoryLowStock=119,
		///<summary>118 - Inventory tracking (fork only): a lot with stock expires within the lead days of the ForkInventoryExpiryAlertDays preference
		///(InventoryTracking.KEY_EXPIRY_ALERT_DAYS), or has expired. FKey is the SupplyLotNum. Opens the Supply Inventory window. No longer raised
		///(OS-ALERTS); its rows are still read.</summary>
		[Description("Inventory Expiring"),ReservedEnumValue("Nothing raises it any more.")]
		InventoryExpiring=118,
		///<summary>111 - OpenPMS API (fork only, PREDET-2, docs/specs/predetermination-decision.md, section 3): a predetermination the provider ticked
		///could not be made or sent by the program; the reason is the ItemValue. FKey is the PatNum. No longer raised since PREDET-4 (the owner,
		///2026-12-09: the OpenPMS API's workflow alert instead, PredetPreAuths reports it); kept because alertitem and alertcategorylink rows of
		///databases that ran PREDET-2 hold it, which PredetPreAuths.ClearAlerts removes, and a fork value is never reused.</summary>
		[Description("Predetermination Not Sent"),ReservedEnumValue("Nothing raises it any more.")]
		PredeterminationNotSent=111,
	}

	///<summary>Represents the urgency of the alert.  Also determines the color for the menu item in the main menu.</summary>
	public enum SeverityType {
		///<summary>0 - White</summary>
		Normal,
		///<summary>1 - Yellow</summary>
		Low,
		///<summary>2 - Orange</summary>
		Medium,
		///<summary>3 - Red</summary>
		High
	}

	///<summary>The possible actions that can be taken on this alert.  Multiple actions can be available for one alert.</summary>
	[Flags]
	public enum ActionType {
		///<summary></summary>
		None=0,
		///<summary></summary>
		MarkAsRead=1,
		///<summary></summary>
		OpenForm=2,
		///<summary></summary>
		Delete=4,
		///<summary></summary>
		ShowItemValue=8
	}

	///<summary>Add this.</summary>
	public enum FormType {
		///<summary>0 - No form.</summary>
		None,
		///<summary>1 - FormEServicesWebSchedRecall.</summary>
		[Description("Online Scheduling, Recall")]
		FormEServicesWebSchedRecall,
		///<summary>2 - FormOnlinePayments.</summary>
		[Description("Online Payments")]
		FormOnlinePayments,
		///<summary>3 - FormRadOrderList.</summary>
		[Description("Radiology Orders")]
		FormRadOrderList,
		///<summary>4 - FormEServicesSetup.</summary>
		[Description("Online Services Setup")]
		FormEServicesSignupPortal,
		///<summary>5 - FormEServicesSetup. FKey will be the AptNum of the appointment to open.</summary>
		[Description("Appointment")]
		FormApptEdit,
		///<summary>6 - FormEServicesSetup Web Sched New Pat.</summary>
		[Description("Online Scheduling, New Patient Setup")]
		FormEServicesWebSchedNewPat,
		///<summary>7 - FormWebSchedAppts.</summary>
		[Description("Online Scheduling, Appointments")]
		FormWebSchedAppts,
		///<summary>8 - FormPatientEdit. FKey will be PatNum.</summary>
		[Description("Edit Patient Information")]
		FormPatientEdit,
		///<summary>9 - FormEServicesSetup eConnector Service.</summary>
		[Description("Connection Service")]
		FormEServicesEConnector,
		///<summary>10 - FormDoseSpotAssignUserId.</summary>
		[Description("DoseSpot Assign User ID")]
		FormDoseSpotAssignUserId,
		///<summary>11 - FormDoseSpotAssignClinicId.</summary>
		[Description("DoseSpot Assign Clinic ID")]
		FormDoseSpotAssignClinicId,
		///<summary>12 - FormWebMailMessageEdit</summary>
		[Description("WebMail Inbox")]
		FormEmailInbox,
		///<summary>13 - FormEmailAddresses</summary>
		[Description("Email Addresses Setup")]
		FormEmailAddresses,
		///<summary>14 - FormCareCreditTransactions</summary>
		[Description("CareCredit Transactions")]
		FormCareCreditTransactions,
		///<summary>15 - FormCloudUserManagement</summary>
		[Description("Cloud User Managements")]
		FormCloudManagement,
		///<summary>16 - FormWebForms</summary>
		[Description("Web Forms")]
		FormWebForms,		
		///<summary>17 - FormModuleSetup</summary>
		[Description("Module Preferences")]
		FormModuleSetup,
		///<summary>18 - FormEServicesAutoMsging</summary>
		[Description("Automated Messages")]
		FormEServicesAutoMsging,
		///<summary>19 - Reserved (Open Dental 25.1). Statement Send Setup, a Message-to-Pay window this program does not have. Opening it does nothing.</summary>
		[Description("Statement Send Setup"),ReservedEnumValue("Message-to-Pay is an Open Dental hosted service.")]
		FrmStatementSendSetup,
		///<summary>20 - Reserved (Open Dental 25.1). Mass email audience upload window, not in this program. Opening it does nothing.</summary>
		[Description("Mass Email Upload"),ReservedEnumValue("Mass email is an Open Dental hosted service.")]
		FormAdvertisingMassEmailUpload,
		///<summary>21 - Reserved (Open Dental 25.4). PaySuite reconciliation window, not built yet. Opening it does nothing.</summary>
		[Description("PaySuite Reconciliation"),ReservedEnumValue("PaySuite is not built yet.")]
		FrmPaySuiteReconciliation,
		//This program's own values count down from 127, because alertitem.FormToOpen is tinyint(4) (docs/port-notes/FORK-ENUMS.md, "tinyint
		//enums"). 127 to 120: routine maintenance; 119 to 112: inventory tracking; 103: medical labs.
		///<summary>127 - Routine maintenance (fork only): FormMaintBoard, the maintenance board.</summary>
		[Description("Maintenance Board")]
		FormMaintenanceBoard=127,
		///<summary>119 - Inventory tracking (fork only): FormSupplyInventory, for the low-stock and expiring alerts.</summary>
		[Description("Supply Inventory")]
		FormSupplyInventory=119,
		///<summary>103 - Medical labs (fork only): FormMedLabEdit, for a lab whose message has another name or birth date than the chart it went into. FKey is the MedLabNum. Seen by who may open the Chart.</summary>
		[Description("Medical Lab")]
		FormMedLabEdit=103,
	}

}
