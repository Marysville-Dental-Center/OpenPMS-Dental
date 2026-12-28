// The practice's settings (docs/specs/api-preferences.md; port note MA-ROUTE-PREFS): each page of Setup, Preferences with every box changed, the other windows that save settings, a page that refuses,
// two computers, and the checks of Database Maintenance. What another computer or program reads of a setting is not tried here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	///<summary>Not here: the reporting and read-only servers, the archive and Central Manager (the program writes them itself), the day of the backup reminder, which is sent in the background,
	///and the Account module's box for completed payment plans, which needs a whole module: its right follows the module's, as the windows of the Appointments module below.</summary>
	public static class PreferencesActions {
		///<summary>A key that no table has.</summary>
		private const long GONE=6999998;

		public static readonly TrialAction[] Actions=new[] {
			#region Setup, Preferences: every box of a page
			Page("Main Window","userControlMainWindow",("textMainWindowTitle","Trial \"Dental\" & more"),("textPopupsDisableDays","1"),("textPopupsDisableTimeSpan","02:30:00")),
			PageOf("Main Window, Miscellaneous","userControlMainWindowMisc",x => Computers.EnsureComputerInDB(ODEnvironment.MachineName,Environment.MachineName),("textAlertInterval","90"),("textInactiveAlert","15"),("textAuditEntries","500"),("textWebServiceServerName","server.example.com"),
				("textSignalInactiveMinutes","45"),("textProcessSigsIntervalInSecs","12")),
			Page("Appointment","userControlApptGeneral",("textApptWithoutProcsDefaultLength","30"),("textApptAutoRefreshRange","4")),
			Page("Appointment, Appearance","userControlApptAppearance",("textApptBubNoteLength","120"),("textApptFontSize","9.5"),("textApptProvbarWidth","14"),("textWaitRoomWarn","20")),
			Page("Family","userControlFamilyGeneral",("textClaimSnapshotRunTime","11:15 PM")),
			Page("Family, Insurance","userControlFamilyInsurance",("textPerVisitPatAmountProcCode","D0120"),("textPerVisitInsAmountProcCode","D0140")),
			Page("Account","userControlAccountGeneral",("textAgingServiceTimeDue","5:30 AM")),
			Page("Account, Adjustments","userControlAccountAdjustments",("textTaxPercent","8.25"),("textSalesTaxProcCode","D2740")),
			Page("Account, Claim Send","userControlAccountClaimSend",("textClaimIdPrefix","TR[PatNum]-"),("textInsWriteoffDescript","Write-off & more")),
			Page("Account, Claim Receive","userControlAccountClaimReceive",("textClaimEditLockMinutes","20")),
			Page("Account, Payments","userControlAccountPayments",("textDynamicPayPlan","4:45 AM")),
			PageOf("Account, Recurring and Repeating Charges","userControlAccountRecAndRepCharges",x => PrefT.UpdateBool(PrefName.EasyHideRepeatCharges,false),("textRepeatingChargesAutomatedTime","5:15 AM"),("textRecurringChargesTime","6:15 AM")),
			Page("Treat Plan","userControlTreatPlanGeneral",("textDiscountPercentage","12.5")),
			Page("Treat Plan, Frequency Limitations","userControlTreatPlanFreqLimit",("textDiscountExamCodes","D0120,D0140"),("textDiscountProphyCodes","D1110")),
			Page("Chart","userControlChartGeneral",("textMedDefaultStopDays","45"),("textICD9DefaultForNewProcs","K02.9")),
			Page("Chart, Procedures","userControlChartProcedures"),
			Page("Imaging","userControlImagingGeneral",("textScale","12.5"),("textDecimals","2"),("textUnits","mm")),
			Page("Manage","userControlManageGeneral",("textClaimsReceivedDays","30"),("textEraNoAutoProcessCarcCodes","97, CO-45")),
			Page("Manage, Billing Statements","userControlManageBillingStatements",("textStatementsCalcDueDate","20"),("textPayPlansBillInAdvanceDays","10"),("textBillingElectBatchMax","250")),
			Page("Ortho","userControlOrtho",("textOrthoMonthsTreat","18"),("textBandingCodes","D8080"),("textDebondCodes","D8680")),
			Page("Enterprise","userControlEnterpriseGeneral",("textPatientSelectSearchMinChars","2"),("textPatientSelectSearchPauseMs","300"),
				("textEnterpriseExactMatchPhoneNumDigits","7")),
			Page("Enterprise, Account","userControlEnterpriseAccount"),
			Page("Enterprise, Appointments","userControlEnterpriseAppts"),
			Page("Enterprise, Manage","userControlEnterpriseManage"),
			#endregion Setup, Preferences: every box of a page

			#region Setup, Preferences: a save as a whole
			Make("Settings of four pages are changed in one save",x => {
				PrefT.UpdateString(PrefName.MainWindowTitle,"Before");
				PrefT.UpdateBool(PrefName.BrokenApptCommLog,false);
				PrefT.UpdateBool(PrefName.EnterpriseCommlogOmitDefaults,false);
				PrefT.UpdateInt(PrefName.MedDefaultStopDays,30);
			},x => InPreferences(x,form => {
				Type(GetPage(form,"userControlMainWindow"),"textMainWindowTitle","Trial Dental");
				Click(Get<Control>(GetPage(form,"userControlApptGeneral"),"checkBrokenApptCommLog"));
				Click(Get<Control>(GetPage(form,"userControlEnterpriseGeneral"),"checkEnterpriseCommlogOmitDefaults"));
				Type(GetPage(form,"userControlChartGeneral"),"textMedDefaultStopDays","60");
				Press(form,"butSave_Click");
			})),
			Make("Strong passwords are no longer asked for, and the users' marks go",x => {
				PrefT.UpdateBool(PrefName.PasswordsMustBeStrong,true);
				DataCore.NonQ("UPDATE userod SET PasswordIsStrong=1 WHERE UserName='"+POut.String(TrialUser.FrontDesk)+"'");
			},x => InWindow(x,new FormGlobalSecurity(),form => {
				Click(Get<Control>(form,"checkPasswordsMustBeStrong"));
				Press(form,"butSave_Click");
			}),permission:EnumPermType.SecurityAdmin),
			Make("Preferences is saved and nothing was changed",x => { },x => InPreferences(x,form => Press(form,"butSave_Click")),"nothing was changed"),
			Make("Preferences is cancelled",x => { },x => InPreferences(x,form => Type(GetPage(form,"userControlMainWindow"),"textMainWindowTitle","Not saved")),"it is closed without Save"),
			Make("A later page refuses and the window is cancelled",x => PrefT.UpdateString(PrefName.MainWindowTitle,"Before"),x => InPreferences(x,form => {
				Type(GetPage(form,"userControlMainWindow"),"textMainWindowTitle","Saved by the page before");
				Type(GetPage(form,"userControlOrtho"),"textOrthoMonthsTreat","999");
				Press(form,"butSave_Click");
			})),
			Make("A discount percent over 100 is refused",x => PrefT.UpdateDouble(PrefName.TreatPlanDiscountPercent,5),x => InPreferences(x,form => {
				Type(GetPage(form,"userControlTreatPlanGeneral"),"textDiscountPercentage","1000");
				Press(form,"butSave_Click");
			}),"the page refuses it"),
			Make("A percent is typed with a decimal comma",x => PrefT.UpdateDouble(PrefName.TreatPlanDiscountPercent,5),x => {
				CultureInfo cultureInfo=CultureInfo.CurrentCulture;
				CultureInfo.CurrentCulture=new CultureInfo("fr-CA");
				try {
					InPreferences(x,form => {
						Type(GetPage(form,"userControlTreatPlanGeneral"),"textDiscountPercentage","7,5");
						Press(form,"butSave_Click");
					});
				}
				finally {
					CultureInfo.CurrentCulture=cultureInfo;
				}
			}),
			Make("Text with every kind of character is a setting",x => PrefT.UpdateString(PrefName.InsWriteoffDescript,""),x => InPreferences(x,form => {
				Type(GetPage(form,"userControlAccountClaimSend"),"textInsWriteoffDescript","It's \"50%\" \\ <b>caf\u00e9</b>; \u4e2d");
				Press(form,"butSave_Click");
			})),
			#endregion Setup, Preferences: a save as a whole

			#region Another computer
			MakeKept("A setting nobody touched here is changed on another computer meanwhile",x => PrefT.UpdateInt(PrefName.MedDefaultStopDays,30),() => new FormPreferences(),"FormModulePrefs_Load",
				PrefName.MedDefaultStopDays,"77",form => Type(GetPage(form,"userControlMainWindow"),"textMainWindowTitle","Changed at this desk"),null),
			MakeKept("One setting is changed on two computers, and this one's is wanted",x => PrefT.UpdateInt(PrefName.MedDefaultStopDays,30),() => new FormPreferences(),"FormModulePrefs_Load",
				PrefName.MedDefaultStopDays,"77",form => Type(GetPage(form,"userControlChartGeneral"),"textMedDefaultStopDays","60"),DialogResult.Yes),
			MakeKept("One setting is changed on two computers, and the other one's is kept",x => PrefT.UpdateInt(PrefName.MedDefaultStopDays,30),() => new FormPreferences(),"FormModulePrefs_Load",
				PrefName.MedDefaultStopDays,"77",form => Type(GetPage(form,"userControlChartGeneral"),"textMedDefaultStopDays","60"),DialogResult.No,"the other computer's value stays"),
			MakeKept("The days of the unscheduled list are changed on two computers",ArrangeUnscheduled,() => new FormUnschedListSetup(),"FormUnschedListSetup_Load",
				PrefName.UnschedDaysPast,"77",form => Type(form,"textDaysPast","90"),DialogResult.No,permission:EnumPermType.AppointmentsModule),
			MakeKept("The other box of the unscheduled list is changed on another computer",ArrangeUnscheduled,() => new FormUnschedListSetup(),"FormUnschedListSetup_Load",
				PrefName.UnschedDaysFuture,"77",form => Type(form,"textDaysPast","90"),null,permission:EnumPermType.AppointmentsModule),
			#endregion Another computer

			#region Other windows
			Make("The practice's address and phone are changed",x => { },x => InWindow(x,new FormPractice(),form => {
				Type(form,"textPracticeTitle","Example Dental");
				Type(form,"textAddress","1 Example Street");
				Type(form,"textCity","Anytown");
				Type(form,"textST","NY");
				Type(form,"textZip","10001");
				Type(form,"textPhone","(212)555-0142");
				Type(form,"textFax","");
				Click(Get<Control>(form,"checkUseBillingAddressOnClaims"));
				Type(form,"textBillingAddress","2 Example Street");
				Type(form,"textBankNumber","000000000");
				Press(form,"butSave_Click");
			})),
			Make("The practice's phone is refused",x => { },x => InWindow(x,new FormPractice(),form => {
				Type(form,"textPhone","555-01");
				Press(form,"butSave_Click");
			}),"the number is too short"),
			Make("The recall setup is changed",x => { },x => InWindow(x,new FormRecallSetup(),form => {
				ChangeEvery(form,new[] { ("textPostcardsPerSheet","3"),("textDaysPast","400"),("textDaysFuture","14"),("textMaxReminders","4"),("textDaysFirstReminder","20"),("textDaysSecondReminder","40"),
					("textRight","1.25"),("textDown","-0.5") },"comboLanguage");
				Press(form,"butSave_Click");
			})),
			Make("The reactivation setup is changed",x => { },x => InWindow(x,new FormReactivationSetup(),form => {
				ChangeEvery(form,new[] { ("textPostcardsPerSheet","4"),("textDaysPast","700"),("textDaysContactInterval","30"),("textMaxReminders","2") });
				Press(form,"butSave_Click");
			})),
			Make("The confirmation setup is changed",x => { },x => InWindow(x,new FormConfirmationSetup(),form => {
				ChangeEvery(form,Array.Empty<(string,string)>());
				Press(form,"butSave_Click");
			})),
			Make("Features are shown and hidden",x => { },x => InWindow(x,new FormShowFeatures(),form => {
				ChangeEvery(form,Array.Empty<(string,string)>(),"checkEnableClinics","checkEhr");//clinics change every other window
				Press(form,"butSave_Click");
			})),
			Make("The global security settings are changed",x => { },x => InWindow(x,new FormGlobalSecurity(),form => {
				foreach(string box in new[] { "checkTimecardSecurityEnabled","checkCannotEditPastPayPeriods",//the first turns the second on
					"checkUserNameManualEntry","checkBadgeLogIn","checkPasswordsMustBeStrong","checkPasswordsStrongIncludeSpecial","checkAllowLogoffOverride","checkMaintainPatient",
					"checkDomainLoginForSigBoxes","checkAuditPatientSelected" })
				{
					Click(Get<Control>(form,box));
				}
				Type(form,"textLogOffAfterMinutes","120");
				Press(form,"butSave_Click");
			}),permission:EnumPermType.SecurityAdmin),
			Make("The global lock is set",x => { },x => InWindow(x,new FormSecurityLock(),form => {
				Type(form,"textDays","3000");//older than any row of the trial
				Click(Get<Control>(form,"checkPayPlansExcluded"));
				Click(Get<Control>(form,"checkAdmin"));
				Press(form,"butSave_Click");
			}),permission:EnumPermType.SecurityAdmin),
			Make("The global lock is taken off",x => PrefT.UpdateInt(PrefName.SecurityLockDays,3000),x => InWindow(x,new FormSecurityLock(),form => {
				Type(form,"textDays","");
				Press(form,"butSave_Click");
			}),permission:EnumPermType.SecurityAdmin),
			Make("A date of the global lock is set",x => { },x => InWindow(x,new FormSecurityLock(),form => {
				Type(form,"textDate",new DateTime(2010,3,4).ToShortDateString());//older than any row of the trial
				Press(form,"butSave_Click");
			}),permission:EnumPermType.SecurityAdmin),
			Make("The date of the global lock is changed",x => PrefT.UpdateString(PrefName.SecurityLockDate,"2010-03-04"),x => InWindow(x,new FormSecurityLock(),form => {
				Type(form,"textDate",new DateTime(2010,11,12).ToShortDateString());
				Press(form,"butSave_Click");
			}),permission:EnumPermType.SecurityAdmin),
			Make("The rules for allocations are changed",x => {
				PrefT.UpdateInt(PrefName.RigorousAccounting,(int)RigorousAccounting.EnforceFully);
				PrefT.UpdateInt(PrefName.RigorousAdjustments,(int)RigorousAdjustments.EnforceFully);
			},x => InWindow(x,new FormAllocationsSetup(),form => {
				Get<RadioButton>(form,"radioPayAuto").Checked=true;
				Get<RadioButton>(form,"radioAdjustLink").Checked=true;
				ChangeEvery(form,Array.Empty<(string,string)>());
				Press(form,"butSave_Click");
			})),
			Make("The task preferences are changed",x => { },x => WithMainWindow(() => InWindow(x,new FormTaskPreferences(),form => {
				ChangeEvery(form,Array.Empty<(string,string)>(),"checkBoxTaskKeepListHidden");//this computer's own
				Press(form,"butSave_Click");
			}))),
			Make("The usual values of billing are changed",x => { },x => InWindow(x,new FormBillingDefaults(),form => {
				if(Get<TextBoxBase>(form,"textNote").ReadOnly) {
					Click(Get<Control>(form,"checkUsePracticeDefaults"));//the clinic of somebody limited to it: it gets values of its own
				}
				ChangeEvery(form,new[] { ("textDays","45"),("textNote","Thank you.\r\nCall (212)555-0142."),("textBillingEmailSubject","Your statement"),("textInvoiceNote","Due now") },
					"comboClinic","checkUsePracticeDefaults");
				Press(form,"butSave_Click");
			}),permission:EnumPermType.Billing),
			Make("The setup of electronic billing is changed",x => { },x => InWindow(x,new FormEbillSetup(),form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listElectBilling").SelectedIndex=1;//the one format that has these boxes
				ChangeEvery(form,new[] { ("textVendorId","EXAMPLE1"),("textVendorPMScode","EXAMPLE2") },"comboClinic","comboPracticeAddr","comboRemitAddr");
				Press(form,"butSave_Click");
			}),permission:EnumPermType.Billing),
			Make("The days of insurance verification are changed",x => { },x => InWindow(x,new FormInsVerificationSetup(),form => {
				ChangeEvery(form,new[] { ("textInsBenefitEligibilityDaysStandard","80"),("textPatientEnrollmentDaysStandard","25"),("textScheduledAppointmentDaysStandard","9"),("textPastDueDaysStandard","3"),
					("textInsBenefitEligibilityDaysMedicaid","70"),("textPatientEnrollmentDaysMedicaid","20"),("textScheduledAppointmentDaysMedicaid","8"),("textPastDueDaysMedicaid","2") });
				Press(form,"butSave_Click");
			})),
			Make("The days of the planned list are changed",x => { },x => InWindow(x,new FormTrackNextSetup(),form => {
				Type(form,"textDaysPast","200");
				Type(form,"textDaysFuture","");//blank is without an end
				Press(form,"butSave_Click");
			}),permission:EnumPermType.AppointmentsModule),
			Make("The print setup of the schedule is changed",x => { },x => InWindow(x,new FormApptPrintSetup(new List<long>(),DateTime.Today,false),form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboStart").SelectedIndex=7;
				Get<OpenPmsDental.UI.ComboBox>(form,"comboStop").SelectedIndex=18;
				Type(form,"textFontSize","9");
				Type(form,"textColumnsPerPage","4");
				Get<RadioButton>(form,"radioLandscape").Checked=!Get<RadioButton>(form,"radioLandscape").Checked;
				Get<RadioButton>(form,"radioGrayscale").Checked=true;
				Press(form,"butSave_Click");
			}),permission:EnumPermType.AppointmentsModule),
			Make("The colors of the graphical perio chart are changed",x => { },x => InWindow(x,new FormPerioGraphicalSetup(),form => {
				string[] arrayButtons=new[] { "butColorCal","butColorFurc","butColorFurcRed","butColorGM","butColorMGJ","butColorProbing","butColorProbingRed" };
				for(int i=0;i<arrayButtons.Length;i++) {
					Get<Control>(form,arrayButtons[i]).BackColor=Color.FromArgb(10+i,20,200);//as picked in the window of colors
				}
				Press(form,"butSave_Click");
			}),permission:EnumPermType.ChartModule),
			Make("The box Auto Group of Procedures Not Billed to Insurance is changed as its window closes",x => { },x => {
				using Form formParent=new Form();
				_=formParent.Handle;//the window asks on which screen it is
				InWindow(x,new FormRpProcNotBilledIns(formParent),form => {
					Click(Get<Control>(form,"checkAutoGroupProcs"));
					form.Close();
				});
			},permission:EnumPermType.ClaimSend),
			Make("A code is asked for on prescriptions, by one click",x => { },x => InWindow(x,new FormRxSetup(),form => Click(Get<Control>(form,"checkProcCodeRequired")))),
			Make("The time cards show decimals, by one click",x => {
				//The window does not close while an employee has rules of both kinds, and the trial's database has one.
				DataCore.NonQ("DELETE FROM timecardrule");
			},x => InWindow(x,new FormTimeCardSetup(),form => Click(Get<Control>(form,"checkUseDecimal"))),permission:EnumPermType.ManageModule),//its Time Cards window opens this one too
			Make("The batch of insurance checks is changed as its window closes",x => { },x => InWindow(x,new FormScheduledProcesses(),form => {
				ChangeEvery(form,Array.Empty<(string,string)>());
				form.Close();
			})),
			#endregion Other windows

			#region Database Maintenance
			Maintain(nameof(DatabaseMaintenances.PreferenceInsBillingProv),DatabaseMaintenances.PreferenceInsBillingProv,PrefName.InsBillingProv),
			Maintain(nameof(DatabaseMaintenances.PreferencePracticeProv),DatabaseMaintenances.PreferencePracticeProv,PrefName.PracticeDefaultProv,""),
			Maintain(nameof(DatabaseMaintenances.PreferenceTimeCardOvertimeFirstDayOfWeek),DatabaseMaintenances.PreferenceTimeCardOvertimeFirstDayOfWeek,PrefName.TimeCardOvertimeFirstDayOfWeek,"9"),
			Maintain(nameof(DatabaseMaintenances.PreferenceAllergiesIndicateNone),DatabaseMaintenances.PreferenceAllergiesIndicateNone,PrefName.AllergiesIndicateNone),
			Maintain(nameof(DatabaseMaintenances.PreferenceMedicationsIndicateNone),DatabaseMaintenances.PreferenceMedicationsIndicateNone,PrefName.MedicationsIndicateNone),
			Maintain(nameof(DatabaseMaintenances.PreferenceProblemsIndicateNone),DatabaseMaintenances.PreferenceProblemsIndicateNone,PrefName.ProblemsIndicateNone),
			#endregion Database Maintenance
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two windows save different settings",ArrangeRace,x => SaveUnscheduled(x,"textDaysPast","90"),x => SaveUnscheduled(x,"textDaysFuture","120"),x => {
				x.Say("Days past",PrefC.GetInt(PrefName.UnschedDaysPast));
				x.Say("Days future",PrefC.GetInt(PrefName.UnschedDaysFuture));
			}) { User=TrialUser.Usual,Permission=EnumPermType.AppointmentsModule },
			new TrialRace("Two windows of Preferences save two pages",ArrangeRace,x => InPreferences(x,form => {
				Type(GetPage(form,"userControlMainWindow"),"textMainWindowTitle","Trial Dental");
				Press(form,"butSave_Click");
			}),x => InPreferences(x,form => {
				Type(GetPage(form,"userControlChartGeneral"),"textMedDefaultStopDays","60");
				Press(form,"butSave_Click");
			}),x => {
				x.Say("Title",PrefC.GetString(PrefName.MainWindowTitle));
				x.Say("Stop days",PrefC.GetInt(PrefName.MedDefaultStopDays));
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
		};

		#region Actions
		///<summary>Every box of one page of Preferences is changed, with the texts given, and saved. What a click would change in every plan or appointment is answered with No: those are operations of
		///other areas.</summary>
		private static TrialAction Page(string name,string page,params (string field,string text)[] arrayTexts) {
			return PageOf(name,page,x => { },arrayTexts);
		}

		///<summary>arrange: what has to be on for the boxes of the page to be on.</summary>
		private static TrialAction PageOf(string name,string page,Action<TrialContext> arrange,params (string field,string text)[] arrayTexts) {
			return Make("Every setting of the page "+name+" is changed",arrange,x => {
				x.Answers["Would you like to"]=DialogResult.No;
				x.Answers["one-time sync of patient phone numbers"]=DialogResult.Cancel;
				InPreferences(x,form => {
					//The camera button's photo mount needs a layout; a server that is not there would stop the program.
					ChangeEvery(GetPage(form,page),arrayTexts,"comboCameraButtonOpens","checkReportingServerCompNameOrURI");
					Press(form,"butSave_Click");
				});
			});
		}

		///<summary>permission: what leads to the window. Setup and security are the administrator's; what a module or Billing leads to, the front desk's.</summary>
		private static TrialAction Make(string name,Action<TrialContext> arrange,Action<TrialContext> act,string changesNothing="",EnumPermType permission=EnumPermType.Setup) {
			return new TrialAction(name,x => {
				arrange(x);
				x.Kept["preferences"]=ReadSettings();
			},act) { User=permission==EnumPermType.Setup || permission==EnumPermType.SecurityAdmin ? TrialUser.Administrator : TrialUser.Usual,Permission=permission,ChangesNothing=changesNothing,ChangeBack=ChangeBack };
		}

		///<summary>The window is open while another computer changes a setting. answer: to the question which value is wanted; null when none is expected.</summary>
		private static TrialAction MakeKept(string name,Action<TrialContext> arrange,Func<Form> funcOpen,string load,PrefName prefName,string valueElsewhere,Action<Form> actionChange,DialogResult? answer,
			string changesNothing="",EnumPermType permission=EnumPermType.Setup)
		{
			TrialAction trialAction=Make(name,arrange,x => {
				if(answer!=null) {
					x.Answers["Save your values over the other computer's?"]=answer.Value;
				}
				Prefs.RefreshCache();//this computer hears of it while the window is open
				using Form form=(Form)x.Kept["window"];
				actionChange(form);
				Press(form,"butSave_Click");
				if(form.DialogResult!=DialogResult.None) {
					Press(form,"OnFormClosing",new FormClosingEventArgs(CloseReason.None,false));//it was never shown, so it does not close by itself: Preferences signals then
				}
				x.Say("Closed with",form.DialogResult);
			},changesNothing,permission);
			trialAction.Read=x => {
				Form form=funcOpen();
				_=form.Handle;//its controls need one
				Press(form,load);
				x.Kept["window"]=form;
			};
			trialAction.Between=x => DataCore.NonQ("UPDATE preference SET ValueString='"+POut.String(valueElsewhere)+"' WHERE PrefName='"+prefName+"'");
			return trialAction;
		}

		///<summary>value: the wrong one that is stored; without one it is a key that no table has.</summary>
		private static TrialAction Maintain(string check,Func<bool,DbmMode,string> func,PrefName prefName,string? value=null) {
			return Make("Database Maintenance fixes "+check,x => PrefT.UpdateString(prefName,value??GONE.ToString(CultureInfo.InvariantCulture)),x => {
				x.Say("The window's text",func(true,DbmMode.Fix));
				DatabaseMaintenances.UpdateDateLastRun(check);//as the window does
				DataValid.SetInvalid(Cache.GetAllCachedInvalidTypes().ToArray());//as the window does when it closes after a fix: every computer reads everything again
			});
		}
		#endregion Actions

		#region Rows
		private static void ArrangeUnscheduled(TrialContext trialContext) {
			PrefT.UpdateInt(PrefName.UnschedDaysPast,365);
			PrefT.UpdateInt(PrefName.UnschedDaysFuture,-1);
		}

		private static void ArrangeRace(TrialContext trialContext) {
			ArrangeUnscheduled(trialContext);
			//The checks of Database Maintenance leave their wrong values, because the row is changed back at their end.
			PrefT.UpdateString(PrefName.AllergiesIndicateNone,"");
			PrefT.UpdateString(PrefName.MedicationsIndicateNone,"");
			PrefT.UpdateString(PrefName.ProblemsIndicateNone,"");
			PrefT.UpdateString(PrefName.TimeCardOvertimeFirstDayOfWeek,"0");
			PrefT.UpdateLong(PrefName.InsBillingProv,0);
			PrefT.UpdateLong(PrefName.PracticeDefaultProv,Providers.GetFirst(true).ProvNum);
			PrefT.UpdateString(PrefName.MainWindowTitle,"Before");
			PrefT.UpdateInt(PrefName.MedDefaultStopDays,30);
		}

		private static DataTable ReadSettings() {
			return DataCore.GetTable("SELECT PrefName AS Name,ValueString AS Value,0 AS IsFork FROM preference UNION ALL SELECT SettingKey,SettingValue,1 FROM forksetting");
		}

		///<summary>Each setting as it was: one that is stored already changes nothing for anybody.</summary>
		private static void ChangeBack(TrialContext trialContext) {
			Dictionary<string,string> dictBefore=((DataTable)trialContext.Kept["preferences"]).Select().ToDictionary(x => x["IsFork"]+" "+x["Name"],x => x["Value"].ToString()!);
			foreach(DataRow dataRow in ReadSettings().Select()) {
				bool isFork=dataRow["IsFork"].ToString()=="1";
				string where=isFork ? " WHERE SettingKey='"+POut.String(dataRow["Name"].ToString())+"'" : " WHERE PrefName='"+POut.String(dataRow["Name"].ToString())+"'";
				if(!dictBefore.TryGetValue(dataRow["IsFork"]+" "+dataRow["Name"],out string? value)) {
					DataCore.NonQ("DELETE FROM "+(isFork ? "forksetting" : "preference")+where);
				}
				else if(value!=dataRow["Value"].ToString()) {
					DataCore.NonQ((isFork ? "UPDATE forksetting SET SettingValue='" : "UPDATE preference SET ValueString='")+POut.String(value)+"'"+where);
				}
			}
			Prefs.RefreshCache();
			ForkSettings.ClearCache();
		}
		#endregion Rows

		#region Clicks
		private static void InPreferences(TrialContext trialContext,Action<Form> action) {
			InWindow(trialContext,new FormPreferences(),action);
		}

		///<summary>With a main window whose dashboard is closed: the task preferences ask for it.</summary>
		private static void WithMainWindow(Action action) {
			const BindingFlags FLAGS=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
			FieldInfo fieldInfoMain=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",FLAGS)!;
			object? formOpenDentalBefore=fieldInfoMain.GetValue(null);
			object formOpenDental=RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
			using OpenPmsDental.UI.SplitContainer splitContainer=new OpenPmsDental.UI.SplitContainer { Panel2Collapsed=true };
			typeof(FormOpenDental).GetField("splitContainer",FLAGS)!.SetValue(formOpenDental,splitContainer);
			fieldInfoMain.SetValue(null,formOpenDental);
			try {
				action();
			}
			finally {
				fieldInfoMain.SetValue(null,formOpenDentalBefore);
			}
		}

		private static void InWindow(TrialContext trialContext,Form formNew,Action<Form> action) {
			using Form form=formNew;
			trialContext.Windows[form.GetType().Name]=action;
			trialContext.Say("Closed with",form.ShowDialog());
		}

		private static void SaveUnscheduled(TrialContext trialContext,string field,string text) {
			InWindow(trialContext,new FormUnschedListSetup(),form => {
				Type(form,field,text);
				Press(form,"butSave_Click");
			});
		}

		private static Control GetPage(Form form,string page) {
			return Get<Control>(form,page);
		}

		///<summary>Changes what staff could change there: clicks every box that is shown and on, takes the next choice of every list, and types the texts. In the order of the names, because one box can
		///turn another on or off.</summary>
		private static void ChangeEvery(Control container,(string field,string text)[] arrayTexts,params string[] arraySkip) {
			foreach(Control control in GetControls(container).Where(x => x.Name!="" && !arraySkip.Contains(x.Name)).OrderBy(x => x.Name,StringComparer.Ordinal).ToList()) {
				if(!control.Visible || !control.Enabled) {
					continue;
				}
				if(control is OpenPmsDental.UI.CheckBox) {
					Click(control);
				}
				else if(control is OpenPmsDental.UI.ComboBox comboBox && !comboBox.SelectionModeMulti && comboBox.Items.Count>1) {
					comboBox.SelectedIndex=(comboBox.SelectedIndex+1)%comboBox.Items.Count;
					Get<EventHandler?>(comboBox,"SelectionChangeCommitted")?.Invoke(comboBox,EventArgs.Empty);
				}
			}
			foreach((string field,string text) in arrayTexts) {
				TypeAndLeave(container,field,text);
			}
		}

		///<summary>With what the window does as the box is left: a setting of two pages goes to the other one then.</summary>
		private static void TypeAndLeave(Control container,string field,string text) {
			Type(container,field,text);
			Press(Get<Control>(container,field),"OnValidating",new CancelEventArgs());
		}

		private static IEnumerable<Control> GetControls(Control container) {
			return container.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(GetControls(x)));
		}

		///<summary>As the mouse does it: the box changes, then its handler runs.</summary>
		private static void Click(Control control) {
			if(!control.Enabled) {
				throw new ControlIsOffException(control.Name+" is off");
			}
			Press(control,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,3,3,0));
		}
		#endregion Clicks
	}
}
