using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	partial class FormOpenDental {
		#region Fields
		///<summary>Changes based on if OD HQ.</summary>
		private MenuItemOD _menuItemAccount;
		private MenuItemOD _menuItemAdvertising;
		private MenuItemOD _menuItemAlerts;
		private MenuItemOD _menuItemCareCreditTransactions;
		private MenuItemOD _menuItemClinicsMain;
		private MenuItemOD _menuItemClinics;
		private MenuItemOD _menuItemCounties;
		///<summary>Not available if in Unix.</summary>
		private MenuItemOD _menuItemCreateAtoZ;
		private MenuItemOD _menuItemCustomReports;
		///<summary>Only available in OD HQ.</summary>
		private MenuItemOD _menuItemDefaultCCProcs;
		private MenuItemOD _menuItemDentalSchoolClass;
		private MenuItemOD _menuItemDentalSchoolCourses;
		private MenuItemOD _menuItemDentalSchools;
		private MenuItemOD _menuItemEForms;
		///<summary> Only available in OD HQ when Introspection.IsTestingMode is true. </summary>
		private MenuItemOD _menuItemEditTestModeOverrides;
		private MenuItemOD _menuItemEvaluations;
		private MenuItemOD _menuItemFeeSchedGroups;
		///<summary>API-1: Setup > Front Desk Devices, on a computer with an OpenPMS API address (RefreshMenuFrontDesk); the click needs Security Admin.
		///</summary>
		private MenuItemOD _menuItemFrontDeskDevices;
		///<summary>SCRIBE-1d: Setup > Dictation.</summary>
		private MenuItemOD _menuItemDictation;
		///<summary>API-1: File > Get a new PIN for the shared devices, on a computer with an OpenPMS API address (RefreshMenuFrontDesk).</summary>
		private MenuItemOD _menuItemFrontDeskPin;
		///<summary>Only available if Billing/Finance Charges are enabled on the Show Features window.</summary>
		private MenuItemOD _menuItemFinanceCharges;
		private MenuItemOD _menuItemHL7;
		private MenuItemOD _menuItemEHR;
		///<summary>Only available if Late Charges are enabled on the Show Features window.</summary>
		private MenuItemOD _menuItemLateCharges;
		private MenuItemOD _menuItemNoAlerts;
		///<summary>API-SET-3: Setup > Appointments > Online Scheduling, on a computer with an OpenPMS API address (RefreshMenuFrontDesk).</summary>
		private MenuItemOD _menuItemOnlineScheduling;
		///<summary>PREDET-2: Setup > Family / Insurance > Predeterminations, on a computer with an OpenPMS API address (RefreshMenuFrontDesk).</summary>
		private MenuItemOD _menuItemPredeterminations;
		private MenuItemOD _menuItemPatDashboards;
		private MenuItemOD _menuItemPatPortalTransactions;
		private MenuItemOD _menuItemPayloadMonitor;
		private MenuItemOD _menuItemOnlinePayments;
		///<summary>Procedure Lock Tool Pref.</summary>
		private MenuItemOD _menuItemProcLockTool;
		private MenuItemOD _menuItemPublicHealthScreening;
		private MenuItemOD _menuItemQueryFavorites;
		private MenuItemOD _menuItemQueryMonitor;
		private MenuItemOD _menuItemReports;
		///<summary>Only show enterprise setup if it is enabled.</summary>
		private MenuItemOD _menuItemReactivation;
		private MenuItemOD _menuItemRepeatingCharges;

		private MenuItemOD _menuItemReplication;
		private MenuItemOD _menuItemRequirementsNeeded;

		private MenuItemOD _menuItemServiceManager;
		private MenuItemOD _menuItemSites;
		private MenuItemOD _menuItemStandard;
		private MenuItemOD _menuItemStandardFiltered;
		private MenuItemOD _menuItemStudentRequirements;

		private MenuItemOD _menuItemPrinter;
		///<summary>Available if OD is not set to English Translation.</summary>
		private MenuItemOD _menuItemTranslation;
		private MenuItemOD _menuItemUnfinalizedPay;
		private MenuItemOD _menuItemUserQuery;
		private MenuItemOD _menuItemXChargeReconcile;
		#endregion Fields

		#region MainMenu
		private void LayoutMenu() {
			menuMain.BeginUpdate();
			//Log Off--------------------------------------------------------------------------------------------------------
			menuMain.Add(new MenuItemOD("Log &Off",menuItemLogOff_Click));
			//File-----------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemFile=new MenuItemOD("&File");
			menuMain.Add(menuItemFile);
			LayoutMenuFile(menuItemFile);
			//Setup----------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemSetup=new MenuItemOD("&Setup");
			menuMain.Add(menuItemSetup);
			LayoutMenuSetup(menuItemSetup);
			//Lists----------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemLists=new MenuItemOD("&Lists");
			menuMain.Add(menuItemLists);
			LayoutMenuLists(menuItemLists);
			//Reports--------------------------------------------------------------------------------------------------------
			_menuItemReports=new MenuItemOD("&Reports");
			menuMain.Add(_menuItemReports);
			LayoutMenuReports(_menuItemReports);
			//Custom Reports-------------------------------------------------------------------------------------------------
			_menuItemCustomReports=new MenuItemOD("Custom Reports");
			menuMain.Add(_menuItemCustomReports);
			//Tools----------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemTools=new MenuItemOD("&Tools");
			menuMain.Add(menuItemTools);
			LayoutMenuTools(menuItemTools);
			//Clinics--------------------------------------------------------------------------------------------------------
			_menuItemClinicsMain=new MenuItemOD("&Clinics");
			menuMain.Add(_menuItemClinicsMain);
			//eServices were hosted by Open Dental and are not available in this build, so there is no eServices menu.
			//Alerts---------------------------------------------------------------------------------------------------------
			_menuItemAlerts=new MenuItemOD("Alerts (0)",menuItemAlerts_Click);
			menuMain.Add(_menuItemAlerts);
			//CRM-3a: the softphone, shown only when it is on at this workstation (RefreshMenuPhone).
			_menuItemPhone=new MenuItemOD("Phone",menuItemPhone_Click);
			_menuItemPhone.Available=false;
			menuMain.Add(_menuItemPhone);
			//_menuItemNoAlerts=new MenuItemOD("No alerts");
			//_menuItemAlerts.Add(_menuItemNoAlerts);
			//Help-----------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemHelp=new MenuItemOD("&Help");
			menuMain.Add(menuItemHelp);
			LayoutMenuHelp(menuItemHelp);
			menuMain.EndUpdate();
		}
		#endregion MainMenu

		#region File
		///<summary>File Main</summary>
		private void LayoutMenuFile(MenuItemOD menuItemFile) {
			if(!DomainLogin.IsWindowsAccountsOnly) {//else nobody has a password here (docs/specs/api-reads.md, 8.6)
				menuItemFile.Add("User Password",menuItemPassword_Click);
			}
			menuItemFile.Add("User Email Address",menuItemUserEmailAddress_Click);
			menuItemFile.Add("User Settings",menuItemUserSettings_Click);
			//API-1: the signed-in user's PIN for the practice's shared devices (docs/specs/openpms-api-mode.md, 3.8).
			_menuItemFrontDeskPin=new MenuItemOD("Get a new PIN for the shared devices",menuItemFrontDeskPin_Click);
			_menuItemFrontDeskPin.Available=false;
			menuItemFile.Add(_menuItemFrontDeskPin);
			menuItemFile.AddSeparator();
			_menuItemPrinter=new MenuItemOD("&Printer",menuItemPrinter_Click);
			menuItemFile.Add(_menuItemPrinter);
			menuItemFile.Add("Graphics",menuItemGraphics_Click);
			menuItemFile.AddSeparator();
			//Choose Database is for local testing and debugging only (docs/specs/db-connection-security.md). A Release build's connection is
			//changed with the connection settings tool (OpenPmsDentalDbSettings.exe, as an administrator).
			if(ODBuild.IsDebug()) {
				menuItemFile.Add("&Choose Database",menuItemConfig_Click);
				menuItemFile.AddSeparator();
			}
			menuItemFile.Add("E&xit",menuItemExit_Click);
		}
		#endregion File

		#region Setup
		///<summary>Setup Main</summary>
		private void LayoutMenuSetup(MenuItemOD menuItemSetup) {
			//SETUP-MENU (docs/specs/setup-menu.md, section 2; owner, 2026-12-26): what the whole program shares, one submenu per module, then the practice's
			//tools. A new entry goes into the submenu of its module or its group; a new entry at this level needs the owner (ui-organization.md, U2).
			menuItemSetup.Add("Preferences",menuItemPreferences_Click);
			menuItemSetup.Add("Definitions",menuItemDefinitions_Click);
			menuItemSetup.Add("Display Fields",menuItemDisplayFields_Click);
			menuItemSetup.Add("Practice",menuItemPractice_Click);
			menuItemSetup.AddSeparator();
			//Appointments----------------------------------------------------------------------------------------------------
			MenuItemOD menuItemAppts=new MenuItemOD("Appointments");
			menuItemSetup.Add(menuItemAppts);
			LayoutSubMenuAppts(menuItemAppts);
			//Family / Insurance----------------------------------------------------------------------------------------------
			MenuItemOD menuItemFamIns=new MenuItemOD("Family / Insurance");
			menuItemSetup.Add(menuItemFamIns);
			LayoutSubMenuFamIns(menuItemFamIns);
			//Account---------------------------------------------------------------------------------------------------------
			_menuItemAccount=new MenuItemOD("Account");
			menuItemSetup.Add(_menuItemAccount);
			LayoutSubMenuAccount(_menuItemAccount);
			//Chart-----------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemChart=new MenuItemOD("Chart");
			menuItemSetup.Add(menuItemChart);
			LayoutSubMenuChart(menuItemChart);
			//Imaging---------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemImaging=new MenuItemOD("Imaging");
			menuItemSetup.Add(menuItemImaging);
			LayoutSubMenuImaging(menuItemImaging);
			//Manage----------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemManage=new MenuItemOD("Manage");
			menuItemSetup.Add(menuItemManage);
			LayoutSubMenuManage(menuItemManage);
			//CRM-1: the CRM's setup (docs/specs/crm.md, 11.5; FormOpenDentalCrm.cs): its refresh settings and (UI-ORG-1) the Communication settings the
			//OpenPMS API keeps; shown whenever this computer has an OpenPMS API address (docs/specs/ui-organization.md #13).
			_menuItemSetupCrm=new MenuItemOD("CRM",menuItemSetupCrm_Click) { Available=false };
			menuItemSetup.Add(_menuItemSetupCrm);
			menuItemSetup.AddSeparator();
			//Forms and Notes-------------------------------------------------------------------------------------------------
			MenuItemOD menuItemFormsNotes=new MenuItemOD("Forms and Notes");
			menuItemSetup.Add(menuItemFormsNotes);
			LayoutSubMenuFormsNotes(menuItemFormsNotes);
			//Users and Security----------------------------------------------------------------------------------------------
			MenuItemOD menuItemUsersSecurity=new MenuItemOD("Users and Security");
			menuItemSetup.Add(menuItemUsersSecurity);
			LayoutSubMenuUsersSecurity(menuItemUsersSecurity);
			menuItemSetup.Add("Program Links",menuItemLinks_Click);
			//Advanced Setup--------------------------------------------------------------------------------------------------
			MenuItemOD menuItemAdvSetup=new MenuItemOD("Advanced Setup");
			menuItemSetup.Add(menuItemAdvSetup);
			LayoutSubMenuAdvSetup(menuItemAdvSetup);
			//API-SET-1 (docs/specs/api-practice-settings.md, section 4): Setup > OpenPMS API > Practice settings is gone; each part's settings are edited
			//where the part is set up (Setup > CRM, Front Desk Devices, the Workflow window, the Settings and Patient App tabs of eForms).
			//Web Forms were hosted by Open Dental and are not available in this build.
		}

		///<summary>Setup: Appointments</summary>
		private void LayoutSubMenuAppts(MenuItemOD menuItemAppts) {
			menuItemAppts.Add("Appointment Field Defs",menuItemApptFieldDefs_Click);
			menuItemAppts.Add("Appointment Rules",menuItemApptRules_Click);
			menuItemAppts.Add("Appointment Types",menuItemApptTypes_Click);
			//API-SET-3: the online scheduling booking rule sets the OpenPMS API keeps, after Appointment Types (docs/specs/api-practice-settings.md,
			//section 4; ui-organization.md #44): shown whenever this computer has an OpenPMS API address (U8), set again at each sign-in
			//(RefreshMenuFrontDesk); the window says why when the API does not serve the rule sets.
			_menuItemOnlineScheduling=new MenuItemOD("Online Scheduling",menuItemOnlineScheduling_Click);
			bool hasApiAddress=false;
			ODException.SwallowAnyException(() => hasApiAddress=OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()!=null);
			_menuItemOnlineScheduling.Available=OpenPmsDentalBusiness.Api.Scheduling.SchedulingRuleLogic.IsMenuShown(hasApiAddress);
			menuItemAppts.Add(_menuItemOnlineScheduling);
			menuItemAppts.Add("Appointment Views",menuItemApptViews_Click);
			menuItemAppts.Add("Confirmations",menuItemConfirmations_Click);
			menuItemAppts.Add("Operatories",menuItemOperatories_Click);
			menuItemAppts.Add("Recall",menuItemRecall_Click);
			menuItemAppts.Add("Recall Types",menuItemRecallTypes_Click);
			_menuItemReactivation=new MenuItemOD("Reactivation",menuItemReactivation_Click);
			menuItemAppts.Add(_menuItemReactivation);
			menuItemAppts.Add("Schedules",menuItemSched_Click);
		}

		///<summary>Setup: Family / Insurance</summary>
		private void LayoutSubMenuFamIns(MenuItemOD menuItemFamIns) {
			menuItemFamIns.Add("Claim Forms",menuItemClaimForms_Click);
			menuItemFamIns.Add("Clearinghouses",menuItemClearinghouses_Click);
			menuItemFamIns.Add("Insurance Blue Book",menuItemInsBlueBook_Click);
			menuItemFamIns.Add("Insurance Categories",menuItemInsCats_Click);
			menuItemFamIns.Add("Insurance Filing Codes",menuItemInsFilingCodes_Click);
			menuItemFamIns.Add("Insurance Verification",menuItemInsVerify_Click);
			menuItemFamIns.Add("Patient Field Defs",menuItemPatFieldDefs_Click);
			menuItemFamIns.Add("Payer IDs",menuItemPayerIDs_Click);
			//PREDET-2: the Predet column's candidate codes and quiet time, and the follow-up settings the OpenPMS API keeps
			//(docs/specs/predetermination-decision.md, section 2; ui-organization.md #45): shown whenever this computer has an OpenPMS API address.
			_menuItemPredeterminations=new MenuItemOD("Predeterminations",menuItemPredeterminations_Click);
			bool hasApiAddressFamIns=false;
			ODException.SwallowAnyException(() => hasApiAddressFamIns=OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()!=null);
			_menuItemPredeterminations.Available=hasApiAddressFamIns;
			menuItemFamIns.Add(_menuItemPredeterminations);
			menuItemFamIns.Add("Required Fields",menuItemRequiredFields_Click);
		}

		///<summary>Setup: Account</summary>
		private void LayoutSubMenuAccount(MenuItemOD menuItemAccount) {
			menuItemAccount.Add("Allocations",menuItemAllocations_Click);
			_menuItemDefaultCCProcs=new MenuItemOD("Default CC Procedures",menuItemDefaultCCProcs_Click);
			menuItemAccount.Add(_menuItemDefaultCCProcs);
			menuItemAccount.Add("Fee Schedules",menuItemFeeScheds_Click);
			_menuItemFeeSchedGroups=new MenuItemOD("Fee Schedule Groups",menuFeeSchedGroups_Click);
			menuItemAccount.Add(_menuItemFeeSchedGroups);
			menuItemAccount.Add("Pay Plan Templates",menuItemPayPlanTemplates_Click);
		}

		///<summary>Setup: Chart</summary>
		private void LayoutSubMenuChart(MenuItemOD menuItemChart) {
			menuItemChart.Add("Auto Codes",menuItemAutoCodes_Click);
			menuItemChart.Add("Auto Notes",menuItemAutoNotes_Click);
			menuItemChart.Add("Code Groups",menuItemCodeGroups_Click);
			//SCRIBE-1d: dictation's setup (docs/specs/scribe-1-dictation.md, section 8; ui-organization.md #76): shown whenever this computer has an
			//OpenPMS API address (U8), set again at each sign-in (RefreshMenuFrontDesk).
			_menuItemDictation=new MenuItemOD("Dictation",menuItemDictation_Click) { Available=false };
			menuItemChart.Add(_menuItemDictation);
			_menuItemEHR=new MenuItemOD("EHR",menuItemEHR_Click);
			menuItemChart.Add(_menuItemEHR);
			menuItemChart.Add("Laboratories",menuItemLaboratories_Click);
			menuItemChart.Add("Procedure Buttons",menuItemProcedureButtons_Click);
		}

		///<summary>Setup: Imaging</summary>
		private void LayoutSubMenuImaging(MenuItemOD menuItemImaging) {
			//UI-ORG-1: this computer's camera settings, also from Setup (docs/specs/ui-organization.md #31): the camera starts for the live picture.
			menuItemImaging.Add("Camera",menuItemImagingCamera_Click);
			MenuItemOD menuItemImagingDevices=new MenuItemOD("Devices",menuItemImagingDevices_Click);
			menuItemImaging.Add(menuItemImagingDevices);
			menuItemImaging.Add("Mounts",menuItemMounts_Click);
			menuItemImaging.Add("Scanning",menuItemScanning_Click);
		}

		///<summary>Setup: Manage</summary>
		private void LayoutSubMenuManage(MenuItemOD menuItemManage) {
			menuItemManage.Add("Automation",menuItemAutomation_Click);
			menuItemManage.Add("E-mail",menuItemEmail_Click);
			//UI-ORG-1: inventory tracking's setup and the default materials, also from Setup (docs/specs/ui-organization.md #20 and #21).
			menuItemManage.Add("Inventory",menuItemInventorySetup_Click);
			menuItemManage.Add("Messaging",menuItemMessaging_Click);
			menuItemManage.Add("Messaging Buttons",menuItemMessagingButs_Click);
			menuItemManage.Add("Reports",menuItemReports_Click);
			menuItemManage.Add("Softphone",menuItemSoftphoneSettings_Click);
			menuItemManage.Add("Tasks",menuItemTask_Click);
			menuItemManage.Add("Time Cards",menuItemTimeCards_Click);
			//API-2b: shown whenever this computer has an OpenPMS API address; the window says why when the API cannot serve workflow
			//(docs/specs/openpms-api-mode.md, 3.7.1; owner, 2026-12-02). Set again at each sign-in (BeginWorkflowAlertsThread). UI-ORG-1: workflow's
			//setup part (jobs, templates, settings); its daily part is the Manage module's Workflow button (docs/specs/ui-organization.md #6).
			_menuItemWorkflow=new MenuItemOD("Workflow",menuItemWorkflow_Click);
			bool hasApiAddress=false;
			ODException.SwallowAnyException(() => hasApiAddress=OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()!=null);
			_menuItemWorkflow.Available=OpenPmsDentalBusiness.Api.Workflow.WorkflowEntry.IsMenuShown(hasApiAddress);
			menuItemManage.Add(_menuItemWorkflow);
		}

		///<summary>Setup: Advanced Setup</summary>
		private void LayoutSubMenuAdvSetup(MenuItemOD menuItemAdvSetup) {
			menuItemAdvSetup.Add("Computers",menuItemComputers_Click);
			menuItemAdvSetup.Add("Data Paths",menuItemDataPath_Click);
			_menuItemDentalSchools=new MenuItemOD("Dental Schools",menuItemDentalSchools_Click);
			menuItemAdvSetup.Add(_menuItemDentalSchools);
			menuItemAdvSetup.Add("HIE",menuItemHIE_Click);
			_menuItemHL7=new MenuItemOD("HL7",menuItemHL7_Click);
			menuItemAdvSetup.Add(_menuItemHL7);
			_menuItemReplication=new MenuItemOD("Replication",menuItemReplication_Click);
			_menuItemReplication.Available=FormReplicationSetup.IsOffered();
			menuItemAdvSetup.Add(_menuItemReplication);
			_menuItemRequirementsNeeded=new MenuItemOD("Requirements Needed",menuItemRequirementsNeeded_Click);
			menuItemAdvSetup.Add(_menuItemRequirementsNeeded);
			menuItemAdvSetup.Add("Show Features",menuItemEasy_Click);
			menuItemAdvSetup.Add("Scheduled Processes",MenuItemScheduledProcesses_Click);
			//The remembered host keys of the SSH servers: SFTP image storage (Data Paths), the SFTP clearinghouses, TSI and HL7.
			menuItemAdvSetup.Add("SSH Host Keys",menuItemSshHostKeys_Click);
		}

		///<summary>Setup: Forms and Notes</summary>
		private void LayoutSubMenuFormsNotes(MenuItemOD menuItemFormsNotes) {
			_menuItemEForms=new MenuItemOD("eForms",menuItemEForms_Click);
			menuItemFormsNotes.Add(_menuItemEForms);
			menuItemFormsNotes.Add("Letters",menuItemLetters_Click);
			menuItemFormsNotes.Add("Questionnaire",menuItemQuestions_Click);
			menuItemFormsNotes.Add("Quick Paste Notes",menuItemQuickPasteNotes_Click);
			menuItemFormsNotes.Add("Sheets",menuItemSheets_Click);
			menuItemFormsNotes.Add("Spell Check",menuItemSpellCheck_Click);
		}

		///<summary>Setup: Users and Security</summary>
		private void LayoutSubMenuUsersSecurity(MenuItemOD menuItemUsersSecurity) {
			menuItemUsersSecurity.Add("Alert Categories",menuItemAlertCategories_Click);
			//API-1: the practice's shared devices, their settings and the staff PINs (docs/specs/openpms-api-mode.md, 3.8).
			_menuItemFrontDeskDevices=new MenuItemOD("Front Desk Devices",menuItemFrontDeskDevices_Click);
			_menuItemFrontDeskDevices.Available=false;
			menuItemUsersSecurity.Add(_menuItemFrontDeskDevices);
			menuItemUsersSecurity.Add("Security",menuItemSecurity_Click);
			menuItemUsersSecurity.Add("Security Add User",menuItemSecurityAddUser_Click);
			menuItemUsersSecurity.Add("Security Badges",menuItemSecurityBadges_Click);
		}
		#endregion Setup

		#region Lists
		///<summary>Lists Main</summary>
		private void LayoutMenuLists(MenuItemOD menuItemLists) {
			MenuItemOD menuItemProcedureCodes=new MenuItemOD("&Procedure Codes",menuItemProcCodes_Click);
			menuItemProcedureCodes.ShortcutKeys=Keys.Control|Keys.Shift|Keys.F;
			menuItemLists.Add(menuItemProcedureCodes);
			menuItemLists.AddSeparator();
			menuItemLists.Add("Allergies",menuItemAllergies_Click);
			_menuItemClinics=new MenuItemOD("Clinics",menuItemClinics_Click);
			menuItemLists.Add(_menuItemClinics);
			MenuItemOD menuItemContacts=new MenuItemOD("&Contacts",menuItemContacts_Click);
			menuItemContacts.ShortcutKeys=Keys.Control|Keys.Shift|Keys.C;
			menuItemLists.Add(menuItemContacts);
			_menuItemCounties=new MenuItemOD("Counties",menuItemCounties_Click);
			menuItemLists.Add(_menuItemCounties);
			_menuItemDentalSchoolClass=new MenuItemOD("Dental School Classes",menuItemSchoolClass_Click);
			menuItemLists.Add(_menuItemDentalSchoolClass);
			_menuItemDentalSchoolCourses=new MenuItemOD("Dental School Courses",menuItemSchoolCourses_Click);
			menuItemLists.Add(_menuItemDentalSchoolCourses);
			menuItemLists.Add("Discount Plans",menuItemDiscountPlans_Click);
			menuItemLists.Add("&Employees",menuItemEmployees_Click);
			menuItemLists.Add("Employers",menuItemEmployers_Click);
			menuItemLists.Add("Insurance Carriers",menuItemCarriers_Click);
			menuItemLists.Add("&Insurance Plans",menuItemInsPlans_Click);
			menuItemLists.Add("Lab Cases",menuItemLabCases_Click);
			menuItemLists.Add("&Medications",menuItemMedications_Click);
			menuItemLists.Add("Pharmacies",menuItemPharmacies_Click);
			menuItemLists.Add("Pre&scriptions",menuItemPrescriptions_Click);
			menuItemLists.Add("Problems",menuItemProblems_Click);
			menuItemLists.Add("Providers",menuItemProviders_Click);
			menuItemLists.Add("&Referrals",menuItemReferrals_Click);
			_menuItemSites=new MenuItemOD("Sites",menuItemSites_Click);
			menuItemLists.Add(_menuItemSites);
			menuItemLists.Add("State Abbreviations",menuItemStateAbbrs_Click);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				menuItemLists.Add("Postal Codes",menuItemZipCodes_Click);
			}
			else{
				menuItemLists.Add("&Zip Codes",menuItemZipCodes_Click);
			}
		}
		#endregion Lists

		#region Reports
		///<summary>Reports Main</summary>
		private void LayoutMenuReports(MenuItemOD menuItemReports) {
			_menuItemStandard=new MenuItemOD("&Standard",menuItemReportsStandard_Click);
			menuItemReports.Add(_menuItemStandard);
			_menuItemStandardFiltered=new MenuItemOD("Standard Favorites",menuItemReportsFilteredClick_Click);
			menuItemReports.Add(_menuItemStandardFiltered);
			menuItemReports.Add("&Graphic",menuItemReportsGraphic_Click);
			_menuItemUserQuery=new MenuItemOD("&User Query",menuItemReportsUserQuery_Click);
			menuItemReports.Add(_menuItemUserQuery);
			_menuItemQueryFavorites=new MenuItemOD("User Query Favorites",menuItemReportsQueryFavorites_Click);
			_menuItemReports.Add(_menuItemQueryFavorites);
			menuItemReports.AddSeparator();
			_menuItemUnfinalizedPay=new MenuItemOD("Unfinalized Payments",menuItemReportsUnfinalizedPay_Click);
			menuItemReports.Add(_menuItemUnfinalizedPay);
			menuItemReports.DropDownOpening+=menuItemReports_DropDownOpening;//READS-TASKS B6
		}
		#endregion Reports

		#region Tools
		///<summary>Tools Main</summary>
		private void LayoutMenuTools(MenuItemOD menuItemTools) {
			//Snipping Tool-----------------------------------------------------------------------------------------------
			menuItemTools.Add("&Screen Snipping Tool",menuItemScreenSnip_Click);
			//Print Screen Tool-----------------------------------------------------------------------------------------------
			menuItemTools.Add("&Print Screen Tool",menuItemPrintScreen_Click);
			//Misc Tools------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemMiscTools=new MenuItemOD("Misc Tools");
			menuItemTools.Add(menuItemMiscTools);
			LayoutSubMenuMiscTools(menuItemMiscTools);
			menuItemTools.AddSeparator();
			//Advertising-----------------------------------------------------------------------------------------------------
			_menuItemAdvertising=new MenuItemOD("Advertising");
			//Shown only while the PostcardMania program link is enabled (and so configured); the Programs cache refresh keeps this current.
			_menuItemAdvertising.Available=VendorDirect.PostcardsMenu.IsAvailable();
			menuItemTools.Add(_menuItemAdvertising);
			LayoutSubMenuAdvertising(_menuItemAdvertising);
			//Menus below have no submenus (name as shown)--------------------------------------------------------------------
			menuItemTools.Add("Audit Trail",menuItemAuditTrail_Click);
			_menuItemFinanceCharges=new MenuItemOD("Billing/&Finance Charges",menuItemFinanceCharge_Click);
			menuItemTools.Add(_menuItemFinanceCharges);
			if(OpenPmsDentalBusiness.Api.Ledger.LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): in Patient Portal Transactions' place, by the alphabet
				_menuItemPatPortalTransactions=new MenuItemOD("Card Transactions",menuItemXWebTrans_Click);
				menuItemTools.Add(_menuItemPatPortalTransactions);
			}
			_menuItemCareCreditTransactions=new MenuItemOD("CareCredit Transactions",menuItemCareCreditTrans_Click);
			menuItemTools.Add(_menuItemCareCreditTransactions);
			menuItemTools.Add("CC Recurring Charges",menuItemCCRecurring_Click);
			menuItemTools.Add("Certifications",menuItemCertifications_Click);
			menuItemTools.Add("Database Maintenance",menuItemDatabaseMaintenance_Click);
			//menuItemTools.Add("Dispensary",menuItemDispensary_Click);//FormDispensary is not fully functional and should not be an available option at this time
			_menuItemEvaluations=new MenuItemOD("Evaluations",menuItemEvaluations_Click);
			menuItemTools.Add(_menuItemEvaluations);
			menuItemTools.Add("Kiosk",menuItemTerminal_Click);
			menuItemTools.Add("Kiosk Manager",menuItemTerminalManager_Click);
			_menuItemTranslation=new MenuItemOD("Language Translation",menuItemTranslation_Click);
			menuItemTools.Add(_menuItemTranslation);
			_menuItemLateCharges=new MenuItemOD("Late Charges",menuItemLateCharges_Click);
			menuItemTools.Add(_menuItemLateCharges);
			menuItemTools.Add("Ortho Auto Claims",menuItemOrthoAuto_Click);
			_menuItemPatDashboards=new MenuItemOD("Patient Dashboards");
			menuItemTools.Add(_menuItemPatDashboards);
			if(!OpenPmsDentalBusiness.Api.Ledger.LedgerCalls.IsOn()) {
				_menuItemPatPortalTransactions=new MenuItemOD("Patient Portal Transactions",menuItemXWebTrans_Click);
				menuItemTools.Add(_menuItemPatPortalTransactions);
			}
			_menuItemOnlinePayments=new MenuItemOD("&Online Payments",menuItemOnlinePayments_Click);
			menuItemTools.Add(_menuItemOnlinePayments);
			_menuItemPublicHealthScreening=new MenuItemOD("Public Health Screening",menuItemScreening_Click);
			menuItemTools.Add(_menuItemPublicHealthScreening);
			_menuItemRepeatingCharges=new MenuItemOD("Repeating Charges",menuItemRepeatingCharges_Click);
			menuItemTools.Add(_menuItemRepeatingCharges);
			menuItemTools.Add("Setup Wizard",menuItemSetupWizard_Click);
			_menuItemStudentRequirements=new MenuItemOD("Student Requirements",menuItemReqStudents_Click);
			menuItemTools.Add(_menuItemStudentRequirements);
			MenuItemOD menuItemWiki=new MenuItemOD("Wiki",menuItemWiki_Click);
			menuItemWiki.ShortcutKeys=Keys.Control|Keys.Shift|Keys.W;
			menuItemTools.Add(menuItemWiki);
			menuItemTools.Add("Zoom",menuItemZoom_Click);
		}

		/// <summary>Tools: Advertising</summary>
		private void LayoutSubMenuAdvertising(MenuItemOD menuItemAdvertisingTools) {
			menuItemAdvertisingTools.Add("Postcards",menuItemAdvertisingPostcards_Click);
		}

		///<summary>Tools: Misc Tools</summary>
		private void LayoutSubMenuMiscTools(MenuItemOD menuItemMiscTools) {
			menuItemMiscTools.Add("Close Payment Plans",menuItemAutoClosePayPlans_Click);
			_menuItemCreateAtoZ=new MenuItemOD("Create A to Z Folders",menuItemCreateAtoZFolders_Click);
			menuItemMiscTools.Add(_menuItemCreateAtoZ);
			menuItemMiscTools.Add("Database Maintenance Pat",menuItemDatabaseMaintenancePat_Click);
			menuItemMiscTools.Add("Merge Billing Types",menuItemMergeBillingType_Click);
			menuItemMiscTools.Add("Merge Discount Plans",menuItemMergeDPs_Click);
			menuItemMiscTools.Add("Merge Image Categories",menuItemMergeImageCat_Click);
			menuItemMiscTools.Add("Merge Medications",menuItemMergeMedications_Click);
			menuItemMiscTools.Add("Merge Patients",menuItemMergePatients_Click);
			menuItemMiscTools.Add("Merge Providers",menuItemMergeProviders_Click);
			menuItemMiscTools.Add("Merge Referrals",menuItemMergeReferrals_Click);
			menuItemMiscTools.Add("Move Subscribers",menuItemMoveSubscribers_Click);
			menuItemMiscTools.Add("Patient Status Setter",menuPatientStatusSetter_Click);
			_menuItemProcLockTool=new MenuItemOD("Procedure Lock Tool",menuItemProcLockTool_Click);
			menuItemMiscTools.Add(_menuItemProcLockTool);
			_menuItemServiceManager=new MenuItemOD("Service Manager",menuItemServiceManager_Click);
			menuItemMiscTools.Add(_menuItemServiceManager);
			menuItemMiscTools.Add("Shutdown All Workstations",menuItemShutdown_Click);
			menuItemMiscTools.Add("Telephone Numbers",menuTelephone_Click);
			menuItemMiscTools.Add("Test Latency",menuItemTestLatency_Click);
			_menuItemEditTestModeOverrides=new MenuItemOD("Testing Mode Overrides",menuItemEditTestModeOverrides_Click);
			menuItemMiscTools.Add(_menuItemEditTestModeOverrides);
			_menuItemXChargeReconcile=new MenuItemOD("X-Charge Reconcile",menuItemXChargeReconcile_Click);
			menuItemMiscTools.Add(_menuItemXChargeReconcile);
		}
		#endregion Tools

		#region Help
		///<summary>Help Main</summary>
		private void LayoutMenuHelp(MenuItemOD menuItemHelp) {
			//Online Support, Training Videos, Request Features, Support Status, Remote Support and Online Help (documentation and search)
			//were Open Dental Software, Inc. services and were removed.
			_menuItemPayloadMonitor=new MenuItemOD("Payload Monitor",MenuItemQueryMonitor_Click);
			menuItemHelp.Add(_menuItemPayloadMonitor);
			_menuItemQueryMonitor=new MenuItemOD("Query Monitor",MenuItemQueryMonitor_Click);
			menuItemHelp.Add(_menuItemQueryMonitor);
			menuItemHelp.Add("File Monitor",menuItemFileMonitor_Click);//25.3, FormOpenDentalBShell.cs
			//The update window no longer checks Open Dental's servers. It keeps update history, update setup and local workstation updates.
			menuItemHelp.Add("&Update",menuItemUpdate_Click);
			menuItemHelp.AddSeparator();
			menuItemHelp.Add("About",menuItemAbout_Click);
		}
		#endregion Help
	}
}
