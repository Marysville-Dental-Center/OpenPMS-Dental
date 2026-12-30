// READS-G10 (docs/port-notes/READS-G10.md): the windows' own switches between the database and the API (ApiRouting.IsReadInThisBuild), and which read of the trial compares what stands behind each.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;

namespace ApiTrialTests.Reads {
	///<summary>A window asks with IsReadInThisBuild which way it goes, and what it then reads has no line of its own that a read could name in Covers. So each such place stands here once: with the read that
	///compares it, or with the reason why none does. tests/ProjectFileTests (ReadTrialTests) fails for a place that is missing here and for a line whose place is gone; ReadComparerTests for a name that is
	///wrong.</summary>
	public static class WindowSwitches {
		///<summary>Starts the reason of what has to be compared still.</summary>
		public const string OPEN="Open: ";

		///<summary>Class.Method or Class.Property, and the name of a read.</summary>
		public static readonly IReadOnlyDictionary<string,string> ComparedBy=new Dictionary<string,string>(StringComparer.Ordinal) {
			["ControlAppt.IsPeriodReadThroughApi"]="Schedule, the day as the module shows it",
			["ControlApptPanel.IsReadThroughApi"]="Schedule, the day as the module shows it",//which draws that answer
			["ScheduleCopies.IsInThisBuild"]="Schedule, the day as the module shows it",//the copy that is kept is that answer
			["FormApptEdit.IsReadThroughApi"]="Edit Appointment",//and a new one, by its own name
			["ApiListWindow.IsReadThroughApi"]="Unscheduled List",//and the other lists of appointments, each by its own name
			["AccountingReads.IsOn"]="Chart of Accounts",//and the others of AccountingAreaReads, each by its own name
			["SupplyReads.IsOn"]="Supplies, the list",//and the others of SupplyAreaReads, each by its own name
			["FormTreatPlanEdit.IsReadThroughApi"]=TreatPlanReads.SAVED,
			["FormTreatPlanCurEdit.IsReadThroughApi"]=TreatPlanReads.CURRENT,
			["FormDiscountPlanSubEdit.IsReadThroughApi"]=TreatPlanReads.DISCOUNT_PLAN,
			["EhrLabReads.IsOn"]=EhrReads.LAB_ORDERS,
			["OrthoAutoClaimReads.IsOn"]=OrthoReads.CLAIMS,
			["OrthoCaseReads.IsOn"]=OrthoReads.CASE,
			["OrthoChartReads.IsOn"]=OrthoReads.CHART,
			["ControlChart.IsReadThroughApi"]="Chart, a patient as the module shows them",
			["FormMedical.Reads_Open"]="Clinical, Medical, a patient as the window shows them",
			["FormRxEdit.GetToOpen"]="Clinical, Edit Rx",
			["FormRxEdit.Reads_Open"]="Clinical, Edit Rx",
			["FamilyPopupList.IsOn"]="Clinical, pop-ups of a family",
			["DashboardReads.IsOn"]="Clinical, the patient dashboard",
			["TransworldHistoryReads.IsOn"]="Messages to the collection agency",
			["ControlFamily.IsReadThroughApi"]="Family, a patient as the module shows them",
			["FrmPatientSelect.ReadsLoad"]="Select Patient, the list of a search",
			["ImageFiles.IsOn"]=ImagesReads.DOCUMENT,//the files themselves are looked at in the module, not here
			["InsPlanEditData.IsOn"]="Edit Insurance Plan, as it opens",
			["InsuranceLists.IsOn"]="Lists, Insurance Plans",
			["InsurancePaymentReads.IsOn"]=InsPaymentReads.LIST,//and the others of that class, each by its own name
			["DepositReads.IsOn"]=InsPaymentReads.DEPOSITS,
			["AdjustmentReads.IsOn"]=AccountPaymentReads.ADJUSTMENT,
			["RecurringChargeReads.IsOn"]=AccountPaymentReads.HISTORY,
			["QuickBooksOnlineCalls.IsOn"]="QuickBooks Online, the state of the connection",
			["PostcardCalls.IsOn"]="Postcards, the state of a clinic's account",
			["PatientEditReads.IsOn"]="Edit Patient, everything it opens with",//and the referrals, by their own names
			["FormProvEdit.ShowOutstandingClaims"]="Setup, Claims.GetOutstandingClaimsByProvider",
			["ComputerPrefs.TryGetForLocalComputer"]="Setup, ComputerPrefs",
			["FormComputers.listComputer_MouseDoubleClick"]="Setup, ComputerPrefs",
			["FormMaintBoard.butEdit_Click"]="Setup, MaintItems.GetForWindow",//the window reads the item with the rest
			["MailboxReads.IsOn"]="Email Inbox, a box",
			["MessageFactReads.IsOn"]="E-mail template, what it says of a patient",
			["ReportRuns.IsByApi"]="Report, Payments",//and each other report by its own name
			["ReportLists.IsByApi"]="Report, Referred Procedure Tracking",//Supply Usage and Laser Labels are open still
			["ControlTreat.IsReadThroughApi"]="Treatment Plan, a patient as the module shows them",
			["FormInsRemain.IsReadThroughApi"]="Insurance Remaining",
			["FormImportRecords.IsOn"]="The import of a form, what the patient's records say",
			["ClaimReads.IsOn"]="Edit Claim",//and its parts, Edit Claim Procedure and the others of ClaimPartReads and EraWindowReads, each by its own name
			["ClearinghouseCalls.IsReadOn"]="Setup, Edit Clearinghouse",
			["MaintenanceChecks.IsOn"]="Setup, Database Maintenance, the checks",
			["ControlAccount.IsReadThroughApi"]=AccountReads.ACCOUNT,
			["FormRpServiceDateView.IsReadThroughApi"]=AccountReads.SERVICE_DATES,
			["FormRecallList.IsReadThroughApi"]=PatientListReads.RECALLS,//and its other two tabs, by their own names
			["FormRecallListUndo.odDatePicker_DateTextChanged"]=PatientListReads.UNDO,
			["FormBilling.IsReadThroughApi"]=PatientListReads.BILLING,//and what is chosen in it, by its own name
			["FormStatementOptions.IsReadThroughApi"]=PatientListReads.STATEMENT,
			["FormArManager.IsReadThroughApi"]=PatientListReads.RECEIVABLES,
			["FormAdvertisingPatientList.GetPatientDataTable"]=PatientListReads.MAILING,
			["FormEhrPatientExport.FillGridMain"]=PatientListReads.EXPORT,
			["FormPatientStatusTool.FillGrid"]=PatientListReads.STATUS,
			["ProcedureReads.IsOn"]="Edit Procedure",
			["FormPerio.FormPerio_Load"]="Perio Chart",
			["FormPerio.Reads_Open"]="Perio Chart",
			["FormOrthoPat.IsReadThroughApi"]=WindowReads.BANDING,
			["FormClinicEdit.FormClinicEdit_Load"]=WindowReads.CLINIC,
			["FormProvEdit.FormProvEdit_Load"]=WindowReads.PROVIDER,
			["FormMaintBoard.RefreshData"]=WindowReads.BOARD,
			["FormMaintBoard.GiveFromBoard"]=WindowReads.BOARD,//hands on the day and the work days of that answer
			["FormOperatoryEdit.ButUpdateProvs_Click"]=WindowReads.APPOINTMENTS,
			["FormReqStudentEdit.FormReqStudentEdit_Load"]=WindowReads.APPOINTMENTS,
			["FormRecallsPat.FillGrid"]="Recalls.GetList",
			["FormUserEdit.FormUserEdit_Load"]="Setup, Edit User, the user",
			["Userods.GetAll"]="List Userods",//the list in memory instead of the table
			["EhrPatients.IsReadThroughApi"]=EhrReads.PATIENT,
			["EhrCCD.PrepareCodes"]="Setup, Snomeds",//the codes of a section at once; and Loincs and Icd10s, each by its own name
			["TreatmentPlanModules.GetDateOfVersion17_1"]="Lists, all at once",//from the list of the updates
			["MountDefEdit.ReadSlots"]="Setup, Slots and guides of a mount layout",
		};

		///<summary>Class.Method or Class.Property, and why no read compares it.</summary>
		public static readonly IReadOnlyDictionary<string,string> NotCompared=new Dictionary<string,string>(StringComparer.Ordinal) {
			["PatientRows.WithHiddenValues"]="every question enters a line in the Audit Trail and says what the values are for: PatientRowsTests (OpenPmsApiTests)",
			["Patients.GetHiddenFieldNamed"]="reads nothing: which fields of a text this user may not see",
			["ClaimsEditRouted.GetNoteToSend"]="reads nothing: the service takes card numbers out of the note of an insurance payment",
			["ImportCalls.IsCanadianListKept"]="reads nothing: through the API the service keeps the list that was imported last",
			["InsuranceCalls.CheckFirst"]="reads nothing: through the API the save checks it",
			["InsuranceCalls.IsCheckedFirst"]="reads nothing: through the API the save checks it",
			["FormProviderSetup.butReassign_Click"]="reads nothing: through the API the save finds the patients",
			["FormStatementOptions.SaveToDb"]="a save",
			["Carriers.Update"]="a save: through the API it is the service that refuses a changed number of a Canadian carrier, which the program looks up before it saves to the database",
			["ForkSettings.SaveOwnByApi"]="a save: after one that was refused the settings in memory are read anew, which are compared by themselves",
			["FormTPsign.GetRowsOfPlan"]="reads nothing through the API: who opens the window hands over the rows of the plan, which are compared with the plan",
			["SheetDataTableUtil.GetTable_StatementInvoicePayment"]="reads nothing: through the API the service makes the invoices",
			["SheetDrawingJob.CreatePdf"]="reads nothing: through the API the account of a statement comes from who prints it",
			["SheetPrintingJob.Print"]="reads nothing: through the API the account of a statement comes from who prints it",
			["Patients.GetHiddenFieldNamed"]="reads nothing: by the user's rights alone (PatientRowsTests)",
			["PatientRows.WithHiddenValues"]="reads nothing for a user who may see birth dates and Social Security numbers, as the trial's; for others PatientRowsTests (OpenPmsApiTests)",
			["ErxServer.IsAlwaysByServer"]="reads nothing: says that the server asks DoseSpot, not this computer",
			["FormUserQuery.AreQueriesOffered"]="reads nothing: whether the menus have queries and report files of the practice's own, which end",
			["FormReplicationSetup.IsOffered"]="reads nothing: whether the menu has the window",
			["PracticeFiles.IsOn"]="files, not rows: what comes and what becomes of it is tried by PracticeFilesTests, LetterFilesTests and WikiFilesTests (OpenPmsApiTests)",
			["PdmpCalls.IsOn"]="asks the prescription monitoring service, which the trial never calls",
			["FormPatientMerge.MergeThroughApi"]="reads nothing: after a merge it says that the number of files is not known",
			["FormComputers.FillList"]="the server's name; what the API says of the server is not what the program asks MariaDB (Computers.GetServiceInfo)",
			["AppointmentL.MakeEditOfNew"]="reads nothing: hands the appointment to Edit Appointment, which stands below",
			["BesideProgramWindows.ShowApptEdit"]="reads nothing through the API: Edit Appointment does, which stands below",
			["FormRxEdit.SaveRx"]="reads nothing: only from the database is the saved row read again",
			["EhrProvKeys.GetSaveError"]="reads nothing: looks for the name among the providers in memory, which are compared by themselves",
			["FormVitalsignEdit2014.ShowInterventions"]="reads nothing: hands the patient's number to the rules, which are compared by their own name",
			["FormEhrMeasureCalc.IsReadThroughApi"]="reads nothing: says that the calculation isn't available yet",
			["ServerBackups.IsOn"]="the server's own backups, of which the database has nothing",
			["LedgerL.IsReadThroughApi"]=OPEN+"the windows of payments, payment plans and cards (READS-PAYMENTS)",
			["MedLabReads.IsOn"]=OPEN+"the list of Medical Labs",
			["ControlManage.butBilling_Click"]="only whether there are statements that are not sent: the count of the Billing List, which is compared",
			["Patients.GetByGUID"]="reads nothing: the API has no question for the number that another system gave, so the user attaches the patient (READS-EHR, part 2)",
			["FormChargeRun.ShowRun"]=OPEN+"the names of the patients of a run of charges: getBillingChargeRun, listPatients",
			["AccountChargeRuns.GetPatients"]=OPEN+"the same names",
			["AccountChargeRunL.ShowSkipped"]=OPEN+"the same names, of those that were skipped",
			["ProcedureSaves.IsLeftToApi"]="no read: a save that sends less. What the API fills in is held against tests/BTPTests/ProcedureEntryCases.json",
			["FormCCDPrint.Init"]=OPEN+"what the Canadian form needs of a claim; the API has nothing for it yet, and the window says so",
			["FormLabCaseSelect.FillGrid"]=OPEN+"the lab cases of a patient to choose from",
			["FormRxSelect.RxSelected"]=OPEN+"what is asked when a prescription was chosen",
			["FormScheduleBlockEdit.IsReadThroughApi"]=OPEN+"one blockout",
			["Patients.GetPatBySSN"]=OPEN+"searchPatients by the number, for a bridge that hands it over",
			["PredetPreAuths.GetDeclinedOnly"]=OPEN+"the states of a patient's procedures are the API's in both ways",
			["CanadaL.IsRequestAvailable"]=OPEN+"nothing is read: the window says that these requests are not available yet",
			["FormBillingOptions.ReadDunnings"]="Dunnings",
			["ControlAccount.IsStatementReadThroughApi"]=OPEN+"a new statement's first day comes with its save, its e-mail from previewStatementEmail",
			["StatementRunL.GetLayout"]=OPEN+"getStatement",
			["PredetPreAuths.FillDeclinedOnly"]=OPEN+"the states of a patient's procedures are the API's in both ways",
			["PredetPreAuths.ClearAlerts"]="Alerts of the user",
		};
	}
}
