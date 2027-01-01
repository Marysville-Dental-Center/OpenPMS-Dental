// The areas of the program that can move to the OpenPMS API, whether one is routed, and what a server's capabilities serve. Package API-0
// (docs/specs/openpms-api-mode.md, sections 3.1 and 3.11); the first area, routine maintenance, and fail-fast: MAINT-API-1
// (docs/specs/maintenance-api.md, section 5). An area routes with the release that brings it, on every computer, with no switch (owner,
// 2026-12-05).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The areas this build has adapters for, one value per area (3.1), each with its operations (ApiRouting.GetOperationIds) and the
	///fork schema step of the release that routed it (ApiRouting.GetStepLevel). Its name is shown in Help > About.</summary>
	public enum ApiArea {
		///<summary>Routine maintenance: maintitem, maintstep, maintfield, maintrecord, maintrecordvalue (docs/specs/maintenance-api.md).</summary>
		Maintenance,
		///<summary>OS-EMAIL: the e-mail area, emailaddress, emailmessage, emailattach, emailmessageuid, emailtemplate, emailautograph and the attachment
		///files' names, sending and receiving (docs/specs/od-service-jobs-api.md, section 6). Served when the capabilities list the feature EmailArea on
		////emailmessages and every operation of Api.Email.EmailApiClient.</summary>
		Email,
		///<summary>OS-OPTOUT (with OS-EMAIL): the chart's communication opt-outs, commoptout (OpenPMS-Dental-API-Service docs/comm-optouts-area.md,
		///section 10). Served when the capabilities list the feature CommOptOutArea on /patients and both its operations.</summary>
		CommOptOut,
		///<summary>SP-RECALL: the recalls area, recall, recalltype and recalltrigger and the automatic Prophy and Perio switch
		///(docs/specs/scheduled-processes-api.md, section 3): every write goes through the API, which keeps the one recall rule.</summary>
		Recalls,
		///<summary>SP-STMT: the statements area and aging, statement, statementprod, stmtlink, dunning, ebill, a statement's document and the stored
		///aging (docs/specs/scheduled-processes-api.md, section 4): every write goes through the API, which makes, draws and sends statements.</summary>
		Statements,
		///<summary>SP-STMT, last part: Merge Patients (mergePatients, feature PatientMerge on /patients), which the API does whole, the image files
		///with it, since it is the one writer of the statements area's tables a merge moves (owner, 2026-12-12: "Merge through the API").</summary>
		PatientMerge,
		///<summary>CLAIMS-MOVE: the claims area, claim, claimproc (estimates included), claimattach, claimattachkind, claimtracking, claimvalcodelog,
		///claimcondcodelog, claimsnapshot, claimpayment, the claims' etrans and message texts, etrans835, etrans835attach and the batch number
		///(docs/specs/claims-move-program.md). Not in AreasInThisBuild: the one area with a setting (Legacy Open Dental claims, owner, 2026-12-16),
		///decided by ApiClaims.IsClaimsAreaServed, which answers false instead of refusing while the API does not serve it.</summary>
		Claims,
		///<summary>API-ROWS, MA-ROUTE-1: the setup lists (Rows.ApiSetupLists), the plain tables by the one adapter (docs/specs/api-rows.md), the other saves by
		///Api.SetupLists (docs/specs/api-setup-lists-1.md). Without it in
		///AreasInThisBuild the program writes them itself.</summary>
		SetupLists,
		///<summary>MA-ROUTE-PROC: procedures, their notes, codes, code groups and orthodontic cases (docs/specs/api-procedures.md, saves in Api/Procedures).
		///Not in AreasInThisBuild: switched on together with appointments and treatment plans (docs/specs/api-migration.md).</summary>
		Procedures,
		///<summary>MA-ROUTE-PAT: patients and families, referrals, employers, popups and what else is kept with a patient (docs/specs/api-patients.md, saves in
		///Api.Patients). Not in AreasInThisBuild: switched on together with insurance plans (docs/specs/api-migration.md).</summary>
		Patients,
		///<summary>MA-ROUTE-APPT: appointments, schedules and blockouts, operatories, appointment types, rules and views, lab cases and laboratories
		///(docs/specs/api-appointments.md, saves in Api/Appointments). Not in AreasInThisBuild: switched on together with procedures and treatment plans.</summary>
		Appointments,
		///<summary>MA-ROUTE-INS: insurance plans, subscribers, coverage, benefits, carriers, fees and what their setup lists are (docs/specs/api-insurance-setup.md,
		///saves in Api/InsuranceSetup). Not in AreasInThisBuild: switched on together with patients (docs/specs/api-migration.md).</summary>
		InsuranceSetup,
		///<summary>MA-ROUTE-TP: treatment plans, active, inactive and saved, with their procedures, rows and signatures (docs/specs/api-treatment-plans.md, saves in
		///Api/TreatPlans). Not in AreasInThisBuild: switched on together with procedures and appointments.</summary>
		TreatmentPlans,
		///<summary>MA-ROUTE-CHART: the chart's clinical records: problems, allergies, medications and their lists, family history, vital signs, prescriptions, perio, the
		///tooth chart's marks and the orthodontic chart (docs/specs/api-chart-clinical.md, saves in Api/Clinical). Not in AreasInThisBuild: switched on together with
		///procedures.</summary>
		Clinical,
		///<summary>MA-ROUTE-TASKS: tasks with their notes, attachments, lists, subscriptions, unread marks and history, commlogs, alerts with their categories and
		///subscriptions, and staff messages (docs/specs/api-tasks-commlog.md, saves in Api/Tasks). Not in AreasInThisBuild: switched on with patients or after them.</summary>
		TasksCommlog,
		///<summary>MA-ROUTE-FORMS: the whole of images: sheets, eForms, their layouts, chart letters, EOBs and screenings, and with the documents' half documents, mounts and
		///captures (docs/specs/api-images-forms.md, saves in Api/Images). Not in AreasInThisBuild: switched on whole.</summary>
		Images,
		///<summary>MA-ROUTE-ACCT: clock events, time adjustments, pay periods, time card rules and employees (docs/specs/api-accounting-time-supplies.md, saves in Api/TimeClock).
		///Not in AreasInThisBuild: it shares nothing with another area and can be switched on by itself.</summary>
		TimeClock,
		///<summary>MA-ROUTE-ACCT: suppliers, supplies with their settings, lots, stock ledger and counts, supply orders, needed supplies and the default materials of a code
		///(docs/specs/api-accounting-time-supplies.md, saves in Api/SuppliesArea). Not in AreasInThisBuild: switched on with procedures or before them.</summary>
		Supplies,
		///<summary>MA-ROUTE-ACCT: the chart of accounts, transactions with their entries and documents, reconciles, the accounting setup and the lock date
		///(docs/specs/api-accounting-time-supplies.md, saves in Api/AccountingArea). Not in AreasInThisBuild: switched on together with deposits and payments, which write their own
		///transactions.</summary>
		Accounting,
		///<summary>MA-ROUTE-PREFS: the practice's settings kept as preferences, each window's Save one request (docs/specs/api-preferences.md, saves in Api/Preferences). Not in
		///AreasInThisBuild: switched on with the setup lists or after them.</summary>
		Preferences,
		///<summary>MA-ROUTE-LEDGER: the ledger: adjustment, payment, paysplit, payplan, payplancharge, payplanlink, payplantemplate, deposit, installmentplan, creditcard, recurringcharge,
		///repeatcharge, payterminal, tsitranslog and the card transactions (docs/specs/api-ledger.md, section 7). Not in AreasInThisBuild until the service serves it.</summary>
		Ledger,
		///<summary>MA-ROUTE-SECURITY: users, their passwords' hashes, user groups and permissions, a user's own settings (docs/specs/api-security-practice.md, saves in Api/SecurityArea); providers,
		///clinics and their own preferences, replication servers, SSH host keys, old Audit Trail entries and Database Maintenance's checks of these. Not in AreasInThisBuild: switched on last of all and
		///whole. Signing in works without it.</summary>
		Security,
		///<summary>RD-1 (docs/specs/api-reads.md, section 3.3): the lists the program keeps in memory. An area for reading only (IsReadRouted): each list is saved by the area it belongs to.</summary>
		ReferenceData,
		///<summary>RD-8 (docs/specs/api-reads.md, section 3.4; docs/port-notes/READS-REPORTS.md): the standard reports, by runReport. An area for reading only (IsReadRouted): nothing is saved by it.
		///Which reports are read this way so far: ReportsArea.ReportRuns.ReportsInThisBuild.</summary>
		Reports,
	}

	///<summary>Whether a business method's area goes to the API (3.1): every area this build has does, on every computer, from the release that
	///brought it (owner, 2026-12-05: "it's auto switched at next release. No need for extra configuration."), and the server must serve every
	///operation the area's adapters use. An area that cannot be used (no API address on this computer, not served, the API down) is unavailable
	///(ApiAreaUnavailableException): it is never written directly instead, so each table keeps one writer. The release that routes an area
	///carries a fork schema step (GetStepLevel), so a computer still on an earlier release stops at the version guard instead of writing the
	///area's tables itself.</summary>
	public static class ApiRouting {
		///<summary>The areas that this release saves through the API, in their order: the switch. Which may go on together: ReleaseCombinations. Whoever asks what this program does asks AreasInThisBuild.</summary>
		public static IReadOnlyList<ApiArea> AreasOfRelease { get; }=new[] { ApiArea.Maintenance,ApiArea.Email,ApiArea.CommOptOut,ApiArea.Recalls,ApiArea.Statements,ApiArea.PatientMerge,
			ApiArea.SetupLists,ApiArea.Procedures,ApiArea.Patients,ApiArea.Appointments,ApiArea.InsuranceSetup,ApiArea.TreatmentPlans,ApiArea.Clinical,ApiArea.TasksCommlog,ApiArea.Images,
			ApiArea.TimeClock,ApiArea.Supplies,ApiArea.Accounting,ApiArea.Preferences,ApiArea.Ledger,ApiArea.Security };

		///<summary>The areas this build has, in their order.</summary>
		public static IReadOnlyList<ApiArea> AreasInThisBuild => AreasInThisBuildOverride??AreasOfRelease;

		///<summary>Tests only: the areas in place of the release's. tests/Shared/TestAreas.cs sets this one and the next before the first test of every project, to what was so before the areas moved: a test that says
		///nothing about it tests the program's own way with a database, whatever this release does. A test of the way through the API says so with the two functions (FuncIsRoutedOverride). Null in the program.</summary>
		public static IReadOnlyList<ApiArea>? AreasInThisBuildOverride { get; set; }

		///<summary>Tests only, as AreasInThisBuildOverride: the areas that are read through the API. While it is set, people sign in as before too (DomainLogin.IsWindowsAccountsOnly).</summary>
		public static IReadOnlyList<ApiArea>? AreasReadInThisBuildOverride { get; set; }

		///<summary>The operations of routine maintenance: the specification's Equipment Maintenance part, 24 of its 26 (docs/specs/maintenance-api.md,
		///section 3; OpenPMS-Dental-API 69f9d67), and the settings catalog's values, where the work days are kept since API-SET-1 (the part's own
		///deprecated getMaintWorkDaySettings and updateMaintWorkDaySettings are no longer called). Until the server lists all of them, maintenance is
		///not served.</summary>
		private static readonly string[] _arrayOperationsMaintenance=new[] {
			"listMaintFields","createMaintField","getMaintField","updateMaintField","deleteMaintField",
			"listMaintItems","createMaintItem","getMaintItem","updateMaintItem","deleteMaintItem",
			"listMaintRecords","createMaintRecord","getMaintRecord","correctMaintRecord",
			"listMaintRecordValues","getMaintRecordValue",
			"listMaintSteps","createMaintStep","getMaintStep","updateMaintStep","deleteMaintStep",
			"createMaintItemSetup","saveMaintItemSetup","getMaintWorkDays","getSettingValues","updateSettingValues",
		};

		///<summary>Whether the business methods of the area go to the API on this workstation: true for every area of this build when this
		///sign-in's server serves it. Throws ApiAreaUnavailableException when it cannot be used (no API address on this computer, not served, the
		///API down: a call got no answer and none has answered since, ApiFailFast), and ApiConfigurationException when no user is signed in or the certificate is not set up.
		///Never false in the program, unless a test sets FuncIsRoutedOverride.</summary>
		public static bool IsRouted(ApiArea apiArea) {
			if(FuncIsRoutedOverride!=null) {
				return FuncIsRoutedOverride(apiArea);
			}
			return IsRouted(apiArea,ApiConnection.GetAddress()!=null,ApiConnection.GetCapabilitiesOpening,ApiConnection.FailFast,
				ApiConnection.GetAddressText());
		}

		///<summary>Tests, two of the program's own tools and the Middle Tier server only (tools/DevDbTool, tools/AdoptionValidation, OpenPmsDentalServer; RoutingOverrideTests): decides IsRouted instead of the server. True runs the business methods against the fake
		///API without a database (any direct database access then fails, which is the write guard of docs/specs/maintenance-api.md, section 5);
		///false runs them against a test database (the rules' database tests, synthetic data). Null in the program, which has no direct mode for
		///a routed area.</summary>
		public static Func<ApiArea,bool>? FuncIsRoutedOverride { get; set; }

		///<summary>IsRouted with its inputs, for the tests: hasAddress, whether this computer has an API address; funcGetCapabilities opens the
		///session when needed and returns what the server serves (null when they could not be read); it throws ApiException when the API cannot
		///be reached. False only for an area this build does not have.</summary>
		public static bool IsRouted(ApiArea apiArea,bool hasAddress,Func<SystemCapabilities?> funcGetCapabilities,ApiFailFast apiFailFast,string addressText)
		{
			if(!AreasInThisBuild.Contains(apiArea)) {
				return false;
			}
			ThrowIfUnavailable(apiArea,hasAddress,funcGetCapabilities,x => IsAreaServed(x,apiArea),apiFailFast,addressText);
			return true;
		}

		///<summary>READS-G6 (docs/specs/api-reads.md, section 11): the areas whose screens and lists this release reads through the API: the switch. Empty: every area lands switched off, and the one
		///release that has everything puts them all in at once. Only tests switch one on (FuncIsReadRoutedOverride). An area goes in together with its operations (GetReadOperationIds),
		///and only when no table its screens show is still written directly (ReadAreaTests). ReferenceData also only from a server that makes the card companies' calls (GetReadFeatures).</summary>
		public static IReadOnlyList<ApiArea> AreasReadOfRelease { get; }=new[] { ApiArea.ReferenceData,ApiArea.Maintenance,ApiArea.Email,ApiArea.Recalls,ApiArea.Statements,ApiArea.Claims,
			ApiArea.SetupLists,ApiArea.Procedures,ApiArea.Patients,ApiArea.Appointments,ApiArea.InsuranceSetup,ApiArea.TreatmentPlans,ApiArea.Clinical,ApiArea.TasksCommlog,ApiArea.Images,
			ApiArea.TimeClock,ApiArea.Supplies,ApiArea.Accounting,ApiArea.Ledger,ApiArea.Security,ApiArea.Reports };

		///<summary>The areas whose screens and lists this build reads through the API.</summary>
		public static IReadOnlyList<ApiArea> AreasReadInThisBuild => AreasReadInThisBuildOverride??AreasReadOfRelease;

		///<summary>READS-L5: whether this build reads anything through the API. False: the start, the session, the stream and the heartbeat are as they were before it. Asks nothing.</summary>
		public static bool IsReadOn() {
			return FuncIsReadRoutedOverride==null ? AreasReadInThisBuild.Count>0 : FuncIsReadRoutedOverride(ApiArea.ReferenceData);
		}

		///<summary>READS-G6: whether the area's screens and lists are read through the API: the first line of a reading method, as IsRouted is of a writing one. False, without
		///asking anything, for an area that AreasReadInThisBuild has not. For one it has: true, or as IsRouted an ApiAreaUnavailableException when the API cannot be used, never the
		///database instead.</summary>
		public static bool IsReadRouted(ApiArea apiArea) {
			if(FuncIsReadRoutedOverride!=null) {
				return FuncIsReadRoutedOverride(apiArea);
			}
			if(!AreasReadInThisBuild.Contains(apiArea)) {
				return false;
			}
			return IsReadRouted(apiArea,AreasReadInThisBuild,ApiConnection.GetAddress()!=null,ApiConnection.GetCapabilitiesOpening,ApiConnection.FailFast,
				ApiConnection.GetAddressText());
		}

		///<summary>READS-S2: whether this build reads the area's screens through the API, without asking whether the API can be used: nothing is sent and nothing thrown, so it is for the window's
		///thread, to choose between loading in the background and today's way. The call itself then says when the API does not answer.</summary>
		public static bool IsReadInThisBuild(ApiArea apiArea) {
			return FuncIsReadRoutedOverride==null ? AreasReadInThisBuild.Contains(apiArea) : FuncIsReadRoutedOverride(apiArea);
		}

		///<summary>Tests and the trial only, and the programs that have a database themselves and no API (tools/DevDbTool, tools/AdoptionValidation, OpenPmsDentalServer), for which it is always false: decides IsReadRouted, by itself: an area
		///can be saved through the API and read from the database, as before the release, or the other way round for a comparison. Null in the program.</summary>
		public static Func<ApiArea,bool>? FuncIsReadRoutedOverride { get; set; }

		///<summary>IsReadRouted with its inputs, for the tests, as IsRouted's; listAreasRead in place of AreasReadInThisBuild.</summary>
		public static bool IsReadRouted(ApiArea apiArea,IReadOnlyList<ApiArea> listAreasRead,bool hasAddress,Func<SystemCapabilities?> funcGetCapabilities,ApiFailFast apiFailFast,
			string addressText,Func<ApiArea,IReadOnlyList<string>>? funcGetReadOperationIds=null)
		{
			if(!listAreasRead.Contains(apiArea)) {
				return false;
			}
			IReadOnlyList<string> listOperationIds=(funcGetReadOperationIds??GetReadOperationIds)(apiArea);
			ThrowIfUnavailable(apiArea,hasAddress,funcGetCapabilities,x => IsServed(x,listOperationIds) && GetReadFeatures(apiArea).All(y => IsFeatureServed(x,y.path,y.feature)),apiFailFast,addressText);
			return true;
		}

		///<summary>What a server has to list beside the operations before the area is read through it. The lists: their program links come without the card companies' logins, so the server has to make those
		///calls itself (CardCompanyCheck).</summary>
		public static IReadOnlyList<(string path,string feature)> GetReadFeatures(ApiArea apiArea) {
			return apiArea==ApiArea.ReferenceData ? Ledger.CardCompanyCheck.FeaturesOfLists : Array.Empty<(string path,string feature)>();
		}

		///<summary>READS-G6: the operations that the area's reads use; the server must list them all. Each screen adds its own with the piece that builds it. Empty is "not served", so an
		///area without its operations cannot be switched on. READS-L5: streamEvents belongs to each: what is read follows the stream (api-reads.md, 4.4), and a screen of a server without it would
		///grow old without a word. And getProgramStatus, which is asked before the stream is opened (ProgramGate).</summary>
		public static IReadOnlyList<string> GetReadOperationIds(ApiArea apiArea) {
			string[] arrayOperationIds;
			switch(apiArea) {
				case ApiArea.ReferenceData:
					//the settings of the program links come without their credentials: with the lists go the calls that need them (READS-L1)
					arrayOperationIds=new[] { "getReferenceData","getRecordNames","listPreferences",ApiOperations.ShowProgramLinkCredentials.OperationId,ApiOperations.CallPhoneNumber.OperationId,ApiOperations.GetProgramLinkToken.OperationId,ApiOperations.ListCreditCardsStoredAtXCharge.OperationId,
						ApiOperations.ShowCreditCardXChargeToken.OperationId }.Concat(Ledger.QuickBooksOnlineCalls.Operations.Concat(Clinical.PdmpCalls.Operations).Concat(ProgramLinks.PostcardCalls.Operations).Select(x => x.OperationId)).ToArray();
					break;
				case ApiArea.Appointments://READS-APPT: the schedule, Edit Appointment with the patient's commlogs, the lists beside the schedule, Lab Cases, and Schedule with Edit Day; from listAppointments on READS-SETUP. ReadAreaTests compares it with the code
					arrayOperationIds=new[] { "getAppointmentPeriod","getPatientAppointments","getWaitingRoom","listUserodApptViews","listPatFields","getAppointmentEdit","getNewAppointmentEdit","getAppointment","listCommlogs","listAppointmentWorklist",
						"listConfirmations","listRecallList","getLabCase","getLabCaseEdit","listLabCases","listLabCasesShown","getScheduleMonth","getScheduleDay","listAppointments","getLaboratory","listLaboratories","listLabTurnarounds","searchAppointmentOpenings","listSchedules" };
					break;
				case ApiArea.TasksCommlog:
					arrayOperationIds=new[] { "listTaskAttachments","getTaskView","getTaskEdit","getTaskListTree","getMyTasks","searchTasks","refreshDatedTasks","getMyAlertItems","countUnfinalizedInsPayments","listSigMessages",
						"getPatient","getAppointment","getCommlog" };
					break;
				case ApiArea.Email:
					arrayOperationIds=new[] { "searchEmailMessages","getEmailMessage","listEmailAttaches","listEmailContacts","uploadEmailAttach","getEmailAttachFile" };//the last two: EmailAttachStore
					break;
				case ApiArea.Statements://READS-RECALLS, sections 4 and 5
					arrayOperationIds=new[] { "listDunnings","getStatement","getBillingList","getStatementEdit","listStatementMailings","previewStatementEmail","getStatementCsv" };
					break;
				case ApiArea.Recalls://READS-RECALLS, sections 1 to 3; READS-SETUP
					arrayOperationIds=new[] { "getRecall","listRecallList","listRecallReminders","listReactivationList","getRecallUndoCount","listCommlogs","listRecordUses","listRecalls" };
					break;
				case ApiArea.Security://READS-SETUP, from countPatientsBy on
					arrayOperationIds=new[] { "getAuditTrail","getRecordAuditTrail","countPatientsBy","countProviderUses","reassignPrimaryProviders","getProviderWhole","getClinicWhole",
						"listProviderOpenClaims","getSshHostKey","listSshHostKeys","getProviderClinic","listProviderClinics","listCareCreditMerchants" };
					break;
				case ApiArea.Patients://READS-S1, S3 and EDITPAT; READS-RECALLS, part 7; from listRecordUses on READS-SETUP
					arrayOperationIds=new[] { "getPatientFormImport","listPatientRaces","searchPatients","showPatientField","getFamilyModule","getPatientEdit","getNextChartNumber","getPatientReferrals","listReceivableAccounts","listPatientsForStatus","listPatientsForMailing",
						"listRefAttachs","listPatientsForDemandForce","listTrophyFoldersInUse","getPatient","getPatientForProgramLink","listPatPlans","getInsSub","getInsPlan","listDiseases","listCreditCards","listAppointments","getPatientDashboard","listPopups","listPatientsForExport","listRecordUses","listPatFields","getPatientsToMerge","getReferralWhole","listCommlogs","listReferralClinicLinks","listPatients","listFamilyPopups","listTransworldHistory","getTransworldMessage","listGuardians","listCdcrecs","getPatientMergedInto","getPatientFamily","listPayorTypes","listPatRestrictions","getPatField","listInsPendings" };
					break;
				case ApiArea.Reports://RD-8
					arrayOperationIds=new[] { "runReport","getReportRun","listReportRunRows","cancelReportRun" };
					break;
				case ApiArea.TreatmentPlans://READS-TP
					arrayOperationIds=new[] { "getTreatPlanModule","getTreatPlan","getTreatPlanEdit","getPatientInsuranceSummary" };
					break;
				case ApiArea.InsuranceSetup://READS-INS; READS-SETUP; READS-TP
					arrayOperationIds=new[] { "getInsPlansToChoose","getInsPlanEdit","listInsPlanSubscribers","getInsPlanBenefitNotes","getInsSubUse","getDiscountPlan","listDiscountPlans",
						"listFeeSchedGroups","getFeeSchedNote","listFeeSchedNotes","listDiscountPlanPatients","listRecordUses","listCarriersShown","listInsPlansShown",
						"countUnusedInsPlans","getProcedureCodeWhole","listFees","listInsBlueBookRules","getDiscountPlanSub","listClearinghouses","getClearinghouseEdit","listInsPlanChanges","listPatPlanChanges","listInsPlans","listBenefits",
						"listInsSubs","listPatPlans","getProcedureInsuranceHistoryEdit","listInsPendings","listPatients","listInsVerifyWorklist","getEtransEdit","listInsPlanBenefitRequests" };
					break;
				case ApiArea.Claims://READS-RD6, part 2; READS-INSPAY
					arrayOperationIds=new[] { "getClaimPayment","listClaimPayments","listClaimTrackings","listClaimProcs","getClaimEdit","getClaimsToSend","getClaimHistory","getClaimAttachFile","uploadClaimAttach","getEobFile","getClaimPaymentEdit","listInsurancePayments","listOutstandingClaims",
						"getEraList","getEraAutoProcessedReport","getEraEdit","getEraClaimChoices","getEtransEdit","listEtrans" };
					break;
				case ApiArea.Ledger://READS-ACCOUNT and READS-INSPAY; READS-SETUP
					arrayOperationIds=new[] { "getPayment","getDeposit","getAccountModule","getDepositList","getDepositWhole","getNewDepositEdit","listPayPlanTemplates","listPayTerminals","listRepeatCharges","listCreditCards" };
					break;
				case ApiArea.Clinical://READS-CHART; from getAllergyDef on READS-SETUP; READS-SCHOOL; from listAllergies on READS-CLINICAL
					arrayOperationIds=new[] { "listAutomationsToRun","getChartModule","getPerioChart","getAllergyDef","listAllergyDefs","listCDSPermissions","listDiseases","listEduResources","listEhrProvKeys","listEhrTriggers",
						"getEvaluationCriterionDef","listEvaluationCriterionDefs","getEvaluationDef","listEvaluationDefs","getGradingScale","listGradingScales",
						"getGradingScaleItem","listGradingScaleItems","getHieClinic","listHieClinics","listOIDInternals","listReminderRules","getReqNeeded","listReqNeededs",
						"getReqStudent","listReqStudents","listRecordUses","listMedicationsInUse","countCodeSystemCodes","listCodeSystems","listSnomeds","listLoincs",
						"listRxNorms","listIcd10s","listCpts","listHcpcses","listMedicationPats","listClassRequirements","getEvaluation","listEvaluations","getEvaluationWhole","getGradingScaleWhole",
						"listAllergies","listRxPats","listInterventions","listEncounters","listFamilyHealths","listRadiologyOrders","getMedicalHistory","listRxAlertMatches","matchEhrTriggers",
						"listMedLabOrders","getMedLabReport","getMedLabMessage","listVaccinePats","listVaccineObses","listEhrNotPerformeds","listEhrAmendments","listEhrCarePlans","listEhrAptObses","getMedicalOrder","listMedicalOrders","getLabPanel","listLabPanels","listLabResults","listEhrSummaryCcds","getMedicationPat","getDrugUnit","getPerioExam","listPerioExams","getEhrLab","listEhrLabs","getEhrLabWhole","listEhrLabImages","listEhrLabResults","listEhrCodes","listUcums","listReminderRulesForPatient","getRxPatEdit","getNewRxPatEdit",
						"getFormPat","listQuestions","listToothInitials","listOrthoCharts","listOrthoChartRows","listOrthoHardwares","listVitalsigns","getVitalsign","getEhrNotPerformed","getDisease","getRxPat","listEhrMeasureEvents","listCvxs" };
					break;
				case ApiArea.Procedures://READS-CHART
					arrayOperationIds=new[] { "getProcedureEditData","getProcedureGroupNote","listProcNotes","listClaimProcs","listPaySplits","listProcedures","listProcedureGroupNotes","listAppointments","listOrthoCases","listOrthoProcLinks" };
					break;
				case ApiArea.SetupLists://READS-SETUP; listEquipments RD-7
					arrayOperationIds=new[] { "getMountDefWhole","listMountItemDefs","listMountItemDefGuides","getRxDefWhole","getProcButtonWhole","listEquipments","listImageAdjustPresets","listContacts","listCounties","listPharmClinics","listProcButtonQuicks","listQuestionDefs","listScheduledProcesses","getServerInfo",
						"listStudentRequirements","getRxDef","listRxDefs","getDefLink","listDefLinks","getHL7Msg","listHL7Msgs","getDashboardGroup",
						//Database Maintenance (MaintenanceChecks)
						"listMaintenanceChecks","listMaintenanceRuns","cleanInvalidCharacters","cleanNotesWhiteSpace","clearOldTransactionTexts","listConversionIncomeTransfers",
						"recalculateDroppedPlanEstimates","repairRecallTriggersWithBadCode","repairRecallsWithMissingType","replaceNullTexts","runAccountingMaintenanceCheck","runAppointmentsMaintenanceCheck",
						"runClaimsMaintenanceCheck","runClinicalMaintenanceCheck","runEmailMaintenance","runImagesMaintenanceCheck","runInsuranceMaintenanceCheck","runLedgerMaintenanceCheck",
						"runPatientsMaintenanceCheck","runProceduresMaintenanceCheck","runProgramLinksMaintenanceCheck","runSecurityMaintenanceCheck","runSetupMaintenanceCheck",
						"runSuppliesMaintenanceCheck","runTasksMaintenanceCheck","runTimeCardMaintenanceCheck","runTreatPlansMaintenanceCheck","listComputerPrefs" };
					break;
				case ApiArea.Maintenance://READS-SETUP
					arrayOperationIds=new[] { "getMaintBoard","getMaintItemWhole" };
					break;
				case ApiArea.Images://READS-IMAGES; the screenings READS-SCHOOL
					arrayOperationIds=new[] { "listDocuments","getImagesModule","getDocumentView","getMountView","getImagesToChoose","getDocumentFile","getDocumentThumbnail","getMountThumbnail",
						"getImagingDeviceSettings","getRecordsForSheet","getLetterToothChart","saveDocumentThumbnail","saveMountThumbnail","listDocumentPairs","listSheets","getScreenGroup","listScreenGroups","getScreen","listScreens","listScreenPats","getScreenGroupEdit","getLetterMergeData","getChartLetter","listChartLetters","getPatientForms","getSheetWhole","getEFormWhole","fillSheet","fillEForm","listFrontdeskKiosks","getFrontdeskKiosk","getPatientKioskForms" };
					break;
				case ApiArea.Accounting://RD-7
					arrayOperationIds=new[] { "listAccountChoices","getAccountRegister","getNextCheckNumber","getTransactionEdit","getTransactionInvoice","listReconcilesShown","getReconcileEdit" };
					break;
				case ApiArea.TimeClock://RD-7
					arrayOperationIds=new[] { "getClockEventTimecard","listTimeCardsManaged","listClockStates","listClockEvents" };
					break;
				case ApiArea.Supplies://RD-7
					arrayOperationIds=new[] { "listSuppliesShown","listSupplies","getSupply","listSuppliers","getSupplier","listSuppliersShown","listSupplyOrders","getSupplyOrder","getSupplyOrderWhole","getSupplyOrderItem","listSupplyNeededs",
						"listSupplyProcPendingsShown","listSupplyProcCodes","listSupplyLots","getSupplyStock","getSupplyCountOpen","getSupplyMaterials","listDispSuppliesShown" };
					break;
				default:
					return Array.Empty<string>();
			}
			return arrayOperationIds.Append(ApiEventStream.OperationId).Append(ApiOperations.GetProgramStatus.OperationId).ToArray();
		}

		///<summary>Throws ApiAreaUnavailableException when the area cannot be used now: no address, no answer, or not served (funcIsServed).</summary>
		private static void ThrowIfUnavailable(ApiArea apiArea,bool hasAddress,Func<SystemCapabilities?> funcGetCapabilities,Func<SystemCapabilities,bool> funcIsServed,
			ApiFailFast apiFailFast,string addressText)
		{
			if(!hasAddress) {
				throw ApiAreaUnavailableException.MakeNoAddress(apiArea);
			}
			if(apiFailFast.IsFailing()) {
				throw ApiAreaUnavailableException.MakeNotAnswering(apiArea,addressText);
			}
			SystemCapabilities? systemCapabilities;
			try {
				systemCapabilities=funcGetCapabilities();
			}
			catch(ApiConfigurationException) {
				throw;
			}
			catch(ApiException ex) when(ex.Status==0 && ex.Code!="signed_out") {//No answer came.
				apiFailFast.NoteFailure(ex);
				throw ApiAreaUnavailableException.MakeNotAnswering(apiArea,addressText,ex);
			}
			if(systemCapabilities==null || !IsApiVersionSupported(systemCapabilities.ApiVersion) || !funcIsServed(systemCapabilities)) {
				throw ApiAreaUnavailableException.MakeNotServed(apiArea);
			}
			//PERF-FIX (performance-fixes.md, 2.1): capabilities kept from the session's opening are no answer; only the transport notes success.
		}

		///<summary>How staff read the area's name in a sentence.</summary>
		///<summary>The level of the fork schema step that came with the release that routed the area (2026120510 for maintenance, which also
		///removes the switch rows of before; 2026121231 for recalls; 2026121240 for statements). A computer on an earlier release finds that level unknown and stops at the version guard
		///(ForkVersionGuard, NeedsNewerBuild), so it never writes a routed area's tables itself. A test checks that each area's step exists.</summary>
		public static string GetStepLevel(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.Maintenance:
					return "2026120510";
				case ApiArea.Email:
				case ApiArea.CommOptOut:
					//OS-EMAIL routes the e-mail area and the opt-outs in the release that also brings 2026121101 (the procedure button visits,
					//unreleased until then): a computer on an earlier release stops at the version guard, so it never writes those tables itself.
					return "2026121101";
				case ApiArea.Recalls:
					return "2026121231";
				case ApiArea.Statements:
				case ApiArea.PatientMerge://the same release
					return "2026121240";
				case ApiArea.Claims://CLAIMS-MOVE: the step that writes Legacy Open Dental claims, off
					return ClaimsLegacySetting.STEP_LEVEL;
				case ApiArea.SetupLists://THE-SWITCH: one step for all that go on together, or after them; it also leaves the claims' data to the API (ReleaseCombinations)
				case ApiArea.Procedures:
				case ApiArea.Patients:
				case ApiArea.Appointments:
				case ApiArea.InsuranceSetup:
				case ApiArea.TreatmentPlans:
				case ApiArea.Clinical:
				case ApiArea.TasksCommlog:
				case ApiArea.Images:
				case ApiArea.TimeClock:
				case ApiArea.Supplies:
				case ApiArea.Accounting:
				case ApiArea.Preferences:
				case ApiArea.Ledger:
				case ApiArea.Security:
					return "2026123001";
				case ApiArea.ReferenceData://nothing is saved by it
				case ApiArea.Reports:
					return "";
				default:
					throw new ArgumentOutOfRangeException(nameof(apiArea),apiArea,"An area without its step.");
			}
		}

		public static string GetAreaText(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.Maintenance:
					return "maintenance";
				case ApiArea.Email:
					return "e-mail";
				case ApiArea.CommOptOut:
					return "communication opt-outs";
				case ApiArea.Recalls:
					return "the recalls area";//"The recalls area works through the OpenPMS API, ..." 
				case ApiArea.Statements:
					return "the statements area (statements and aging)";
				case ApiArea.PatientMerge:
					return "Merge Patients";
				case ApiArea.Claims:
					return "the claims area";
				case ApiArea.SetupLists:
					return "setup lists";
				case ApiArea.Procedures:
					return "procedures";
				case ApiArea.Patients:
					return "patients and families";
				case ApiArea.Appointments:
					return "appointments and schedules";
				case ApiArea.InsuranceSetup:
					return "insurance setup and fees";
				case ApiArea.TreatmentPlans:
					return "treatment plans";
				case ApiArea.Clinical:
					return "the chart's clinical records";
				case ApiArea.TasksCommlog:
					return "tasks, commlogs and alerts";
				case ApiArea.Images:
					return "images, sheets and forms";
				case ApiArea.TimeClock:
					return "the time clock";
				case ApiArea.Supplies:
					return "supplies";
				case ApiArea.Accounting:
					return "accounting";
				case ApiArea.Preferences:
					return "saving the practice's settings";
				case ApiArea.Ledger:
					return "payments, adjustments and payment plans";
				case ApiArea.Security:
					return "saving users, user groups and permissions";
				case ApiArea.ReferenceData:
					return "the program's lists";
				case ApiArea.Reports:
					return "reports";
				default:
					return apiArea.ToString();
			}
		}

		///<summary>The operationIds the area's adapters use; the server must list them all for the area to be served. Empty for an area this build does
		///not have.</summary>
		public static IReadOnlyList<string> GetOperationIds(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.Maintenance:
					return _arrayOperationsMaintenance;
				case ApiArea.Email:
					return Email.EmailApiClient.OperationIds;
				case ApiArea.CommOptOut:
					return Email.PatientCommOptOutsApi.OperationIds;
				case ApiArea.Recalls:
					return ApiRecalls.OperationIds;
				case ApiArea.Statements:
					return ApiStatements.OperationIds;
				case ApiArea.PatientMerge:
					return ApiPatientMerge.OperationIds;
				case ApiArea.Claims:
					return ApiClaims.OperationIds;
				case ApiArea.SetupLists:
					return Rows.ApiSetupLists.OperationIds;
				case ApiArea.Procedures:
					return Procs.ProceduresArea.OperationIds;
				case ApiArea.Patients:
					return PatientsArea.PatientOperations.OperationIds;
				case ApiArea.Appointments:
					return AppointmentsArea.AppointmentOperations.OperationIds;
				case ApiArea.InsuranceSetup:
					return InsuranceSetup.InsuranceOperations.OperationIds;
				case ApiArea.TreatmentPlans:
					return TreatPlansArea.TreatPlanOperations.OperationIds;
				case ApiArea.Clinical:
					return Clinical.ClinicalOperations.OperationIds;
				case ApiArea.TasksCommlog:
					return TasksArea.TaskOperations.OperationIds;
				case ApiArea.Images:
					return ImagesArea.ImagesOperations.OperationIds;
				case ApiArea.TimeClock:
					return TimeClock.TimeClockOperations.OperationIds;
				case ApiArea.Supplies:
					return SuppliesArea.SupplyOperations.OperationIds;
				case ApiArea.Accounting:
					return AccountingArea.AccountingOperations.OperationIds;
				case ApiArea.Preferences:
					return PreferencesArea.PreferenceOperations.OperationIds;
				case ApiArea.Ledger:
					return Ledger.LedgerOperations.OperationIds;
				case ApiArea.Security:
					return SecurityArea.SecurityOperations.OperationIds;
				default:
					return Array.Empty<string>();
			}
		}

		///<summary>OS-EMAIL: the feature the capabilities must list for the area (its resource path and name), or null when its operations are enough.
		///</summary>
		public static (string path,string feature)? GetFeature(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.Email:
					return (Email.EmailApiClient.ResourcePath,Email.EmailApiClient.FeatureEmailArea);
				case ApiArea.CommOptOut:
					return (Email.PatientCommOptOutsApi.ResourcePath,Email.PatientCommOptOutsApi.FeatureCommOptOutArea);
				case ApiArea.Recalls://SP-RECALL: RecallsArea on /recalls, listed only once the API does every recall write the program does
					return (ApiRecalls.ResourcePath,ApiRecalls.FeatureRecallsArea);
				case ApiArea.Statements://SP-STMT: StatementsArea on /statements, listed only once the API does every statement and aging write
					return (ApiStatements.ResourcePath,ApiStatements.FeatureStatementsArea);
				case ApiArea.PatientMerge://SP-STMT: PatientMerge on /patients, listed once the API merges as the program did
					return (ApiPatientMerge.ResourcePath,ApiPatientMerge.FeaturePatientMerge);
				case ApiArea.Claims://CLAIMS-MOVE: ClaimsArea on /claims, listed once the API is the area's one writer
					return (ApiClaims.ResourcePath,ApiClaims.FeatureClaimsArea);
				case ApiArea.SetupLists:
					return (Rows.ApiSetupLists.ResourcePath,Rows.ApiSetupLists.FeatureSetupListsArea);
				case ApiArea.Procedures://MA-ROUTE-PROC: ProceduresArea on /procedurelogs, listed once the API does every write of the area
					return (Procs.ProceduresArea.ResourcePath,Procs.ProceduresArea.FeatureProceduresArea);
				case ApiArea.Patients://listed once the API does every write of the area
					return (PatientsArea.PatientOperations.ResourcePath,PatientsArea.PatientOperations.FeaturePatientsArea);
				case ApiArea.Appointments://listed once the API does every write of the area (its second round)
					return (AppointmentsArea.AppointmentOperations.ResourcePath,AppointmentsArea.AppointmentOperations.FeatureAppointmentsArea);
				case ApiArea.InsuranceSetup://the same
					return (InsuranceSetup.InsuranceOperations.ResourcePath,InsuranceSetup.InsuranceOperations.FeatureInsuranceSetupArea);
				case ApiArea.TreatmentPlans://the same
					return (TreatPlansArea.TreatPlanOperations.ResourcePath,TreatPlansArea.TreatPlanOperations.FeatureTreatmentPlansArea);
				case ApiArea.Clinical://the same
					return (Clinical.ClinicalOperations.ResourcePath,Clinical.ClinicalOperations.FeatureClinicalArea);
				case ApiArea.TasksCommlog://the same
					return (TasksArea.TaskOperations.ResourcePath,TasksArea.TaskOperations.FeatureTasksCommlogArea);
				case ApiArea.Images://the same
					return (ImagesArea.ImagesOperations.ResourcePath,ImagesArea.ImagesOperations.FeatureImagesArea);
				case ApiArea.TimeClock://the same
					return (TimeClock.TimeClockOperations.ResourcePath,TimeClock.TimeClockOperations.FeatureTimeClockArea);
				case ApiArea.Supplies://the same
					return (SuppliesArea.SupplyOperations.ResourcePath,SuppliesArea.SupplyOperations.FeatureSuppliesArea);
				case ApiArea.Accounting://the same
					return (AccountingArea.AccountingOperations.ResourcePath,AccountingArea.AccountingOperations.FeatureAccountingArea);
				case ApiArea.Preferences://the same
					return (PreferencesArea.PreferenceOperations.ResourcePath,PreferencesArea.PreferenceOperations.FeaturePreferencesArea);
				case ApiArea.Ledger://the same
					return (Ledger.LedgerOperations.ResourcePath,Ledger.LedgerOperations.FeatureLedgerArea);
				case ApiArea.Security://the same
					return (SecurityArea.SecurityOperations.ResourcePath,SecurityArea.SecurityOperations.FeatureSecurityArea);
				default:
					return null;
			}
		}

		///<summary>SP-STMT: the job types the area's runs need besides its feature, as features of /workflow/jobs (the statements area: Statements
		///and Aging, which the API lists with StatementsArea). Empty for every other area.</summary>
		public static IReadOnlyList<(string path,string feature)> GetJobFeatures(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.Statements:
					return ApiStatements.JobFeatures;
				case ApiArea.Ledger:
					return Ledger.LedgerOperations.JobFeatures;
				default:
					return Array.Empty<(string,string)>();
			}
		}

		///<summary>Whether the capabilities serve the area: every operation of GetOperationIds, its feature (GetFeature) when it has one, and its
		///job types (GetJobFeatures).</summary>
		public static bool IsAreaServed(SystemCapabilities systemCapabilities,ApiArea apiArea) {
			if(!IsServed(systemCapabilities,GetOperationIds(apiArea))) {
				return false;
			}
			(string path,string feature)? feature=GetFeature(apiArea);
			if(feature!=null && !IsFeatureServed(systemCapabilities,feature.Value.path,feature.Value.feature)) {
				return false;
			}
			return GetJobFeatures(apiArea).All(x => IsFeatureServed(systemCapabilities,x.path,x.feature));
		}

		///<summary>The areas of this build whose every operation the capabilities list in an enabled part.</summary>
		public static List<ApiArea> GetAreasServed(SystemCapabilities systemCapabilities) {
			return AreasInThisBuild.Where(x => IsAreaServed(systemCapabilities,x)).ToList();
		}

		///<summary>Whether the server serves a feature that uses these operations (3.1): every one listed by a resource of a part that is not turned off.
		///A resource that lists no Operations serves none; an empty list of operations is not served. For the areas and for the API-owned features
		///(Front Desk Devices, Workflow Alerts) alike.</summary>
		public static bool IsServed(SystemCapabilities systemCapabilities,IReadOnlyCollection<string> operationIds) {
			if(operationIds.Count==0) {
				return false;
			}
			HashSet<string> hashSetOperations=GetOperationsListed(systemCapabilities);
			return operationIds.All(x => hashSetOperations.Contains(x));
		}

		///<summary>SREL-3: whether the capabilities list the named addition (SystemPartResourcesItem.Features) for the resource at path, in a part that is
		///not turned off. A server older than the addition lists no Features.</summary>
		public static bool IsFeatureServed(SystemCapabilities systemCapabilities,string path,string feature) {
			foreach(SystemPart systemPart in systemCapabilities.Parts) {
				if(systemPart.Enabled==false) {
					continue;
				}
				foreach(SystemPartResourcesItem systemPartResourcesItem in systemPart.Resources) {
					if(string.Equals(systemPartResourcesItem.Path,path,StringComparison.Ordinal) && systemPartResourcesItem.Features!=null
						&& systemPartResourcesItem.Features.Contains(feature,StringComparer.Ordinal))
					{
						return true;
					}
				}
			}
			return false;
		}

		///<summary>Every operationId the capabilities list, in the parts that are not turned off.</summary>
		public static HashSet<string> GetOperationsListed(SystemCapabilities systemCapabilities) {
			HashSet<string> hashSetOperations=new HashSet<string>(StringComparer.Ordinal);
			foreach(SystemPart systemPart in systemCapabilities.Parts) {
				if(systemPart.Enabled==false) {
					continue;
				}
				foreach(SystemPartResourcesItem systemPartResourcesItem in systemPart.Resources) {
					foreach(string operationId in systemPartResourcesItem.Operations??new List<string>()) {
						hashSetOperations.Add(operationId);
					}
				}
			}
			return hashSetOperations;
		}

		///<summary>Whether this build can use a server that implements the specification version apiVersion: the same major version (the base path
		///is api/v1; within v1 changes are additive only).</summary>
		public static bool IsApiVersionSupported(string? apiVersion) {
			string version=(apiVersion??"").Trim();
			int indexDot=version.IndexOf('.');
			string major=indexDot<0 ? version : version.Substring(0,indexDot);
			return major=="1";
		}
	}
}
