// READS-SETUP (docs/port-notes/READS-SETUP.md, Database Maintenance): what the window's checks and tools read, through the OpenPMS API. Every check is one call to the operation of its area, in the mode
// that the window asks for; the service counts, lists and fixes, writes its own maintenance log, and keeps that it was run. Here is only which operation has which check, and what the window shows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDentalBusiness.Api {
	public static class MaintenanceChecks {
		private const string LAN="FormDatabaseMaintenance";
		private const int ROWS_OF_PAGE=1000;
		///<summary>A safety bound: more runs than anybody reads.</summary>
		private const int PAGES_MAX=10;
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(10);
		///<summary>The checks of each operation, by the names of their methods in DatabaseMaintenances. A check that goes over every table is with each area that has some of the tables.</summary>
		private static readonly (ApiArea apiArea,ApiOperation apiOperation,string checks)[] _arrayOperations={
			(ApiArea.Patients,ApiOperations.RunPatientsMaintenanceCheck,"BillingTypesInvalid DatesNoZeros InsSubInvalidSubscriber PatFieldsDeleteDuplicates PatientBadGuarantor "
				+"PatientBadGuarantorWithAnotherGuarantor PatientDeletedWithClinicNumSet PatientInvalidGradeLevel PatientInvalidSuperFamilyHead PatientNoClinicSet PatientPriProvHidden "
				+"PatientPriProvMissing PatientUnDeleteWithBalance PhoneNumbersWithEmptyDigits RecallDuplicatesWarn RefAttachDeleteWithInvalidReferral RefAttachesWithDuplicateOrder "
				+"SpecialCharactersInNotes TablesWithClinicNumNegative"),
			(ApiArea.Procedures,ApiOperations.RunProceduresMaintenanceCheck,"DatesNoZeros GroupNoteWithInvalidAptNum GroupNoteWithInvalidProcStatus ProcedurecodeCategoryNotSet "
				+"ProcedurecodeCodeHasSeparator ProcedurecodeFixDuplicateProcedureCodes ProcedurecodeInvalidPaintType ProcedurecodeInvalidProvNum ProcedurelogAttachedToApptWithProcStatusDeleted "
				+"ProcedurelogAttachedToWrongApptDate ProcedurelogAttachedToWrongAppts ProcedurelogBaseUnitsZero ProcedurelogCodeNumInvalid ProcedurelogDeletedWithAttachedIncome "
				+"ProcedurelogFixInvalidToothranges ProcedurelogLabAttachedToDeletedProc ProcedurelogNotCompletedAttachedToReceivedClaimprocOrPaySplitOrAdj ProcedurelogProvNumMissing "
				+"ProcedurelogToothNums ProcedurelogUnitQtyZero ProcedurelogWithInvalidAptNum ProcedurelogWithInvalidClinicNum ProcedurelogWithInvalidProvNum SpecialCharactersInNotes "
				+"TablesWithClinicNumNegative"),
			(ApiArea.Appointments,ApiOperations.RunAppointmentsMaintenanceCheck,"AppointmentCompleteWithTpAttached AppointmentPlannedDuplicateItemOrderPlanned "
				+"AppointmentScheduledWithCompletedProcs AppointmentsEndingOnDifferentDay AppointmentsNoDateOrProcs AppointmentsNoPattern AuditTrailDeleteDuplicateApptCreate DatesNoZeros "
				+"LabCaseWithInvalidLaboratory LaboratoryWithInvalidSlip OperatoryInvalidReference ProviderHiddenOnAppointmentView ScheduleOpsInvalidScheduleNum SchedulesBlockoutStopBeforeStart "
				+"SchedulesDeleteDuplicateBlockouts SchedulesDeleteHiddenProviders SchedulesDeleteProvClosed SchedulesDeleteShort SpecialCharactersInNotes TablesWithClinicNumNegative "
				+"UnscheduledApptsWithInvalidOpNum"),
			(ApiArea.Clinical,ApiOperations.RunClinicalMaintenanceCheck,"AllergyWithInvalidAllergyDef DatesNoZeros DiseaseWithInvalidDiseaseDef EduResourceInvalidDiseaseDefNum Icd9InvalidCodes "
				+"MedicationPatWithInvalidMedNum MedicationWithInvalidGenericNum OrthoChartFieldsWithoutValues PerioMeasureDuplicateMissingTeeth PerioMeasureWithInvalidIntTooth "
				+"PreferenceAllergiesIndicateNone PreferenceMedicationsIndicateNone PreferenceProblemsIndicateNone RxAlertBadAllergyDefNum SpecialCharactersInNotes "
				+"SummaryOfCaresWithoutReferralsAttached ToothChartInvalidDrawingSegments ToothChartInvalidInitialTypes"),
			(ApiArea.Images,ApiOperations.RunImagesMaintenanceCheck,"DatesNoZeros DocumentWithInvalidDate DocumentWithNoCategory SheetDepositSlips SheetFieldsWithEmptyItemColor "
				+"SheetsWithNoSheetFields"),
			(ApiArea.Ledger,ApiOperations.RunLedgerMaintenanceCheck,"ClaimProcAttachedToPatientPaymentPlans DatesNoZeros DepositsWithIncorrectAmount InsPayPlanWithNonZeroGuarantor "
				+"InsPayPlanWithPatientPayments PayPlanChargeProvNum PayPlanChargeWithInvalidPayPlanNum PayPlanLinkWithInvalidPayPlanNum PaySplitAttachedToDeletedProc "
				+"PaySplitAttachedToInsurancePaymentPlan PaySplitAttachedToItself PaySplitTransfersWithNoUnearnedType PaySplitUnearnedAttachedToCompletedProcedures PaySplitWithInvalidPayNum "
				+"PaySplitWithInvalidPayPlanChargeNum PaySplitWithInvalidPayPlanNum PaySplitWithInvalidPrePayNum PaymentAmtNotMatchPaySplitTotal PaymentDetachMissingDeposit "
				+"PaymentIncomeTransferIssues PaymentMissingPaySplit SpecialCharactersInNotes StatementDateRangeMax StatementsWithInvalidDocNum TablesWithClinicNumNegative "
				+"TransactionsWithFutureDates"),
			(ApiArea.Claims,ApiOperations.RunClaimsMaintenanceCheck,"CanadaClaimProcForWrongPatient ClaimDeleteWithNoClaimProcs ClaimMissingProcedures ClaimPaymentCheckAmt "
				+"ClaimPaymentDetachMissingDeposit ClaimPaymentsNotPartialWithNoClaimProcs ClaimProcDateNotMatchCapComplete ClaimProcDateNotMatchPayment ClaimProcDeleteCapEstimateWithProcComplete "
				+"ClaimProcDeleteDroppedInsPlanEstimates ClaimProcDeleteDuplicateEstimateForSameInsPlan ClaimProcDeleteEstimateWithInvalidProcNum ClaimProcDeleteInvalidAdjustments "
				+"ClaimProcDeleteMismatchPatNum ClaimProcDeleteWithInvalidClaimNum ClaimProcEstNoBillIns ClaimProcEstWithInsPaidAmt ClaimProcEstimateAttachedToGroupNote ClaimProcPatNumMissing "
				+"ClaimProcPreauthNotMatchClaim ClaimProcProvNumMissing ClaimProcStatusNotMatchClaim ClaimProcTotalPaymentWithInvalidDate ClaimProcUpdateStatusWithInvalidClaim "
				+"ClaimProcWithInvalidClaimNum ClaimProcWithInvalidClaimPaymentNum ClaimProcWithInvalidPayPlanNum ClaimProcWithInvalidProvNum ClaimProcWithInvalidSubNum ClaimProcWriteOffNegative "
				+"ClaimWithInvalidInsSub ClaimWithInvalidPatNum ClaimWithInvalidProvTreat ClaimWriteoffSum DatesNoZeros Etrans835AttachWithInvalidClaimNum Etrans835MultipleForEtrans "
				+"EtransInvalidRotResponses InsPlanInvalidNum InsSubNumMismatchPlanNum ProcedurelogMultipleClaimProcForInsSub ProcedurelogTpAttachedToClaim TablesWithClinicNumNegative"),
			(ApiArea.InsuranceSetup,ApiOperations.RunInsuranceMaintenanceCheck,"BenefitsWithExactDuplicatesForInsPlan BenefitsWithPartialDuplicatesForInsPlan BenefitYearlyMaxWithInvalidBenefit CanadaCarriersCdaMissingInfo "
				+"ClearinghouseInvalidCommBridge ClearinghouseInvalidFormat DatesNoZeros DiscountPlanSubWithInvalidDiscountPlanNum FeeDeleteDuplicates FeeDeleteForInvalidProc "
				+"FeeScheduleHiddenWithPatient InsPendingWithInvalidPatient InsPlanInvalidCarrier InsPlanNoClaimForm InsVerifyRedundantEntries PatPlanDeleteWithInvalidInsSubNum "
				+"PatPlanDeleteWithInvalidPatNum PatPlanOrdinalDuplicates PatPlanOrdinalTwoToOne PatPlanOrdinalZeroToOne"),
			(ApiArea.TasksCommlog,ApiOperations.RunTasksMaintenanceCheck,"DatesNoZeros SigMessageInFuture SignalInFuture SmsFromMobilesInvalidClinicNum SpecialCharactersInNotes "
				+"TablesWithClinicNumNegative TaskListsAbandonedRepeating TaskListsWithCircularParentChild TaskSubscriptionsInvalid TaskUnreadsWithoutTasksAttached "
				+"TasksCompletedWithInvalidFinishDateTime"),
			(ApiArea.TimeClock,ApiOperations.RunTimeCardMaintenanceCheck,"ClockEventInFuture DatesNoZeros EmployeeMissingSupervisor PreferenceTimeCardOvertimeFirstDayOfWeek "
				+"TablesWithClinicNumNegative TimeCardRuleEmployeeNumInvalid"),
			(ApiArea.Accounting,ApiOperations.RunAccountingMaintenanceCheck,"DatesNoZeros JournalEntryInvalidAccountNum JournalEntryInvalidTransactionNum TransactionsNotBalanced"),
			(ApiArea.Supplies,ApiOperations.RunSuppliesMaintenanceCheck,"DatesNoZeros"),
			(ApiArea.TreatmentPlans,ApiOperations.RunTreatPlansMaintenanceCheck,"DatesNoZeros TreatPlanAttachDuplicateProc TreatPlanOrphanedProcTps TreatPlansInvalid"),
			(ApiArea.SetupLists,ApiOperations.RunSetupMaintenanceCheck,"DatesNoZeros EClipboardOrphanedSheetDefRow EbillDuplicates EbillMissingDefaultEntry SpecialCharactersInNotes"),
			(ApiArea.SetupLists,ApiOperations.RunProgramLinksMaintenanceCheck,"AutoCodeItemsWithNoAutoCode AutoCodesDeleteWithNoItems AutomationTriggersWithNoSheetDefs ComputerPrefDuplicates "
				+"MessageButtonDuplicateButtonIndex ProcButtonItemsDeleteWithInvalidAutoCode ProgramPropertiesDuplicateLocalPath ProgramPropertiesDuplicatesForHQ ProgramPropertiesMissingForClinic "
				+"QuickPasteNoteWithInvalidCatNum"),
			(ApiArea.Security,ApiOperations.RunSecurityMaintenanceCheck,"ClinicNumMissingInvalid DatesNoZeros GroupPermissionInvalidNewerDays PreferenceInsBillingProv PreferencePracticeProv "
				+"ProviderHiddenWithClaimPayments ProviderMissingFromDB ProviderWithInvalidFeeSched UserodDuplicateUser UserodInvalidClinicNum UserodInvalidRestrictedClinic UserodWithoutPassword"),
			(ApiArea.Email,ApiOperations.RunEmailMaintenance,"DatesNoZeros EmailAttachWithTemplateNumAndMessageNum EmailmessageInvalidCharactersInBodyText"),
			(ApiArea.Recalls,ApiOperations.RepairRecallsWithMissingType,"RecallsWithInvalidRecallType"),
			(ApiArea.Recalls,ApiOperations.RepairRecallTriggersWithBadCode,"RecallTriggerDeleteBadCodeNum"),
		};
		///<summary>This one has a break down in the program, and none at the service: Check says the same.</summary>
		private static readonly string[] _arrayChecksWithoutBreakdown={ nameof(DatabaseMaintenances.PaySplitAttachedToItself) };

		///<summary>Whether Database Maintenance asks the OpenPMS API for everything. Answered without the API: for the windows.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.SetupLists);
		}

		#region The list of checks
		///<summary>What is remembered of the checks that were run or hidden once. Its rows have no key of their own.</summary>
		internal static List<DatabaseMaintenance> GetRows() {
			return ToRows(SetupListCalls.Send<MaintenanceCheckList>(new ApiCall(ApiOperations.ListMaintenanceChecks)).Value!);
		}

		private static List<DatabaseMaintenance> ToRows(MaintenanceCheckList maintenanceCheckList) {
			return maintenanceCheckList.Items.ConvertAll(x => new DatabaseMaintenance { MethodName=x.Check,IsHidden=x.IsHidden,IsOld=x.IsOld,DateLastRun=ApiMaintenance.FromDateTime(x.DateLastRun) });
		}

		///<summary>With a row for each name: a check that was never run nor hidden is shown, is not old and never ran.</summary>
		internal static List<DatabaseMaintenance> AddMissing(List<DatabaseMaintenance> listDatabaseMaintenances,List<string> listNames) {
			return listDatabaseMaintenances.Concat(listNames.Except(listDatabaseMaintenances.Select(x => x.MethodName)).Select(x => new DatabaseMaintenance { MethodName=x })).ToList();
		}

		internal static void SetHidden(List<string> listNames,bool isHidden) {
			SetupListCalls.Send<MaintenanceCheckList>(new ApiCall(ApiOperations.UpdateMaintenanceChecks) { Body=new UpdateMaintenanceChecksRequest { Checks=listNames,IsHidden=isHidden } });
		}
		#endregion The list of checks

		#region A check
		///<summary>What this check finds or fixes, as the text of its row. A check that the service refuses says why, and the next ones go on; when the service can't be reached at all, it throws.
		///patNum: only this patient, for the checks that take one.</summary>
		public static string Run(string checkName,DbmMode dbmMode,bool verbose,long patNum=0) {
			if(checkName==nameof(DatabaseMaintenances.RecallsWithInvalidRecallType)) {
				return DatabaseMaintenances.RecallsWithInvalidRecallType(verbose,dbmMode);//both ask the service themselves
			}
			if(checkName==nameof(DatabaseMaintenances.RecallTriggerDeleteBadCodeNum)) {
				return DatabaseMaintenances.RecallTriggerDeleteBadCodeNum(verbose,dbmMode);
			}
			List<(ApiArea apiArea,ApiOperation apiOperation)> listOperations=GetOperations(checkName,dbmMode);
			if(listOperations.Count==0) {
				return checkName+": "+Lans.g(LAN,"not checked: the OpenPMS API does not have this check.")+"\r\n";
			}
			if(listOperations.Count>1) {
				return RunOverEveryTable(listOperations,checkName,dbmMode,verbose);
			}
			try {
				(long numberFound,string log)=Send(listOperations[0].apiOperation,checkName,dbmMode,verbose,patNum);
				if(listOperations[0].apiArea==ApiArea.Email) {
					return GetEmailLog(checkName,dbmMode,verbose,numberFound,log);
				}
				return log;
			}
			catch(ApiException ex) when(ex.Status>0) {
				return GetRefusedLine(checkName,listOperations[0].apiOperation,checkName,dbmMode,ex);
			}
		}

		///<summary>Which operations have the check, in this mode. None: the service does not have it.</summary>
		public static List<(ApiArea apiArea,ApiOperation apiOperation)> GetOperations(string checkName,DbmMode dbmMode) {
			if(checkName==nameof(DatabaseMaintenances.ClaimPaymentCheckAmt) && dbmMode==DbmMode.Breakdown) {
				return new List<(ApiArea,ApiOperation)> { (ApiArea.Patients,ApiOperations.RunPatientsMaintenanceCheck) };//it can make a patient who is missing
			}
			return _arrayOperations.Where(x => x.checks.Split(' ').Contains(checkName)).Select(x => (x.apiArea,x.apiOperation)).ToList();
		}

		///<summary>Every operation with the names of its checks: for the tests and the trial.</summary>
		public static List<(ApiOperation apiOperation,List<string> listChecks)> GetAll() {
			return _arrayOperations.Select(x => (x.apiOperation,x.checks.Split(' ').ToList())).ToList();
		}

		///<summary>The mode the service is asked for. The Fix of special characters is the Spec Char tool's alone: in the list the program only counts them, whichever button was clicked.</summary>
		private static string GetModeAsked(string checkName,DbmMode dbmMode) {
			bool isCheck=(dbmMode==DbmMode.Fix && checkName==nameof(DatabaseMaintenances.SpecialCharactersInNotes)) || (dbmMode==DbmMode.Breakdown && _arrayChecksWithoutBreakdown.Contains(checkName));
			return isCheck ? nameof(DbmMode.Check) : dbmMode.ToString();
		}

		///<summary>Throws ApiException.</summary>
		private static (long numberFound,string log) Send(ApiOperation apiOperation,string checkName,DbmMode dbmMode,bool verbose,long patNum) {
			bool isEmail=apiOperation==ApiOperations.RunEmailMaintenance;
			JsonObject body=new JsonObject { [isEmail ? "Name" : "Check"]=checkName,["Mode"]=GetModeAsked(checkName,dbmMode) };
			if(patNum>0) {
				body["PatNum"]=patNum;
			}
			if(verbose && !isEmail) {
				body["Verbose"]=true;
			}
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(apiOperation) { Timeout=_timeout,Body=body }).Value!;
			if(!(jsonObject["Log"] is JsonValue jsonValueLog) || !jsonValueLog.TryGetValue(out string? log)
				|| !(jsonObject[isEmail ? "Count" : "NumberFound"] is JsonValue jsonValueNumber) || !jsonValueNumber.TryGetValue(out long numberFound))
			{
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Log");
			}
			return (numberFound,EndLine(log)+(dbmMode==DbmMode.Breakdown ? GetNames(jsonObject) : ""));
		}

		///<summary>Who the records are that a break down names by number, for those that the user may see.</summary>
		private static string GetNames(JsonObject jsonObject) {
			List<ApiRecordReference> listReferences=new List<ApiRecordReference>();
			foreach(JsonNode? jsonNode in jsonObject["References"] as JsonArray??new JsonArray()) {
				if(jsonNode is JsonObject row && row["Kind"] is JsonValue jsonValueKind && jsonValueKind.TryGetValue(out string? kind) && row["Num"] is JsonValue jsonValueNum && jsonValueNum.TryGetValue(out long num)) {
					listReferences.Add(new ApiRecordReference { Kind=kind,Num=num,Name=row["Name"] is JsonValue jsonValueName && jsonValueName.TryGetValue(out string? name) ? name : null,
						Withheld=row["Withheld"] is JsonValue jsonValueWithheld && jsonValueWithheld.TryGetValue(out bool isWithheld) && isWithheld });
				}
			}
			List<RecordName> listRecordNames=TaskReferenceNames.GetBook(listReferences).GetAll().Where(x => !x.IsHidden).OrderBy(x => x.Kind).ThenBy(x => x.Num).ToList();
			if(listRecordNames.Count==0) {
				return "";
			}
			return "\r\n"+Lans.g(LAN,"The names of these records:")+"\r\n"+string.Concat(listRecordNames.Select(x => "   "+RecordReferenceText.Capitalize(RecordReferenceText.Of(x.Kind,x.Num))+": "+x.Full+"\r\n"));
		}

		private static string EndLine(string log) {
			return log=="" || log.EndsWith("\r\n",StringComparison.Ordinal) ? log : log+"\r\n";
		}

		///<summary>The service's check of e-mail only counts: the program's words for it.</summary>
		private static string GetEmailLog(string checkName,DbmMode dbmMode,bool verbose,long numberFound,string log) {
			if(numberFound==0 && !verbose) {
				return "";
			}
			if(dbmMode!=DbmMode.Check) {
				return log;
			}
			if(checkName==nameof(DatabaseMaintenances.EmailAttachWithTemplateNumAndMessageNum)) {
				return Lans.g(LAN,"Email attachments attached to both an email and a template found")+": "+numberFound+"\r\n";
			}
			return Lans.g(LAN,"Email messages with invalid characters in the body text:")+" "+numberFound+"\r\n"
				+(numberFound>0 ? "   "+Lans.g(LAN,"Double click to see a break down.")+"\r\n" : "");
		}

		private static string GetRefusedLine(string what,ApiOperation apiOperation,string checkName,DbmMode dbmMode,ApiException ex) {
			ApiLog.Write("READS-SETUP: "+apiOperation.OperationId+" "+checkName+" "+dbmMode+" refused: "+ex.ToLogLine());
			return what+": "+(GetModeAsked(checkName,dbmMode)==nameof(DbmMode.Fix) ? Lans.g(LAN,"not fixed:") : Lans.g(LAN,"not checked:"))+" "+ex.Message+"\r\n";
		}

		///<summary>A check that goes over every table: each area looks at its own. The sum in the program's words, then what each area says; the columns that a break down of the dates names are
		///one list, whatever the area.</summary>
		private static string RunOverEveryTable(List<(ApiArea apiArea,ApiOperation apiOperation)> listOperations,string checkName,DbmMode dbmMode,bool verbose) {
			long countAll=0;
			StringBuilder stringBuilder=new StringBuilder();
			bool hasColumns=checkName==nameof(DatabaseMaintenances.DatesNoZeros) && dbmMode==DbmMode.Breakdown;
			List<string> listColumns=new List<string>();
			foreach((ApiArea apiArea,ApiOperation apiOperation) in listOperations) {
				string area=RecordReferenceText.Capitalize(ApiRouting.GetAreaText(apiArea));
				try {
					(long numberFound,string log)=Send(apiOperation,checkName,dbmMode,verbose:false,patNum:0);
					countAll+=numberFound;
					List<string> listLines=log.Split(new[] { "\r\n","\n" },StringSplitOptions.RemoveEmptyEntries).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
					if(hasColumns) {
						listColumns.AddRange(listLines.Where(IsColumnLine).Select(x => x.Trim()));
						listLines.RemoveAll(IsColumnLine);
					}
					if(listLines.Count>0) {
						stringBuilder.Append(area+":\r\n"+string.Concat(listLines.Select(x => "   "+x.TrimEnd()+"\r\n")));
					}
				}
				catch(ApiException ex) when(ex.Status>0) {
					stringBuilder.Append(GetRefusedLine(area,apiOperation,checkName,dbmMode,ex));
				}
			}
			if(countAll==0 && stringBuilder.Length==0 && !verbose) {
				return "";
			}
			string columns=listColumns.Count==0 ? "" : Lans.g(LAN,"The following table.Column(s) have rows with invalid dates:")+"\r\n"
				+string.Concat(listColumns.OrderBy(x => x,StringComparer.Ordinal).Select(x => x+"\r\n"));
			return GetSum(checkName,dbmMode,countAll)+"\r\n"+columns+stringBuilder;
		}

		///<summary>"patient.DateFirstVisit: ...", as the program's own break down of the dates names a column with its rows.</summary>
		private static bool IsColumnLine(string line) {
			return Regex.IsMatch(line,@"^\s*\w+\.\w+:",RegexOptions.CultureInvariant);
		}

		private static string GetSum(string checkName,DbmMode dbmMode,long countAll) {
			switch(checkName) {
				case nameof(DatabaseMaintenances.DatesNoZeros):
					return (dbmMode==DbmMode.Fix ? Lans.g(LAN,"Number of rows with invalid dates fixed:") : Lans.g(LAN,"Number of rows with invalid dates found:"))+" "+countAll;
				case nameof(DatabaseMaintenances.TablesWithClinicNumNegative):
					return (dbmMode==DbmMode.Fix ? Lans.g(LAN,"Total rows fixed with invalid ClinicNums: ") : Lans.g(LAN,"Total rows found with invalid ClinicNums: "))+countAll;
				default:
					return countAll+" "+Lans.g(LAN,"total special characters found.  The Spec Char tool will remove these characters.");
			}
		}
		#endregion A check

		#region The runs
		///<summary>What was run in these days, newest first. The service keeps this in place of the text files in the shared folder.</summary>
		public static List<MaintenanceRun> GetRuns(DateTime dateFrom,DateTime dateTo) {
			List<MaintenanceRun> listMaintenanceRuns=new List<MaintenanceRun>();
			for(int page=0;page<PAGES_MAX;page++) {
				MaintenanceRunList maintenanceRunList=SetupListCalls.Send<MaintenanceRunList>(new ApiCall(ApiOperations.ListMaintenanceRuns) { Query=new[] {
					KeyValuePair.Create("From",ToText(dateFrom)),KeyValuePair.Create("To",ToText(dateTo)),
					KeyValuePair.Create("Limit",ROWS_OF_PAGE.ToString(CultureInfo.InvariantCulture)),KeyValuePair.Create("Offset",(page*ROWS_OF_PAGE).ToString(CultureInfo.InvariantCulture)) } }).Value!;
				listMaintenanceRuns.AddRange(maintenanceRunList.Items);
				if(string.IsNullOrEmpty(maintenanceRunList.Next)) {
					break;
				}
			}
			List<string> listFailed=listMaintenanceRuns.Where(x => !string.IsNullOrEmpty(x.ProblemCode)).Select(x => x.Check+" "+x.ProblemCode).Distinct().ToList();
			if(listFailed.Count>0) {//the window says it in words
				ApiLog.Write("Database Maintenance: runs that failed: "+string.Join(", ",listFailed.Take(20))+(listFailed.Count>20 ? ", and more" : ""));
			}
			return listMaintenanceRuns;
		}

		private static string ToText(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		///<summary>What was done, for its row.</summary>
		public static string GetModeText(string mode) {
			switch(mode) {
				case "Check":
					return Lans.g(LAN,"Check");
				case "Breakdown":
					return Lans.g(LAN,"Break Down");
				case "Fix":
					return Lans.g(LAN,"Fix");
				default:
					return mode;
			}
		}

		///<summary>How a run ended, for its row.</summary>
		public static string GetResultText(MaintenanceRun maintenanceRun) {
			switch(maintenanceRun.Outcome) {
				case "Done":
					return (maintenanceRun.Mode=="Fix" ? Lans.g(LAN,"Fixed:") : Lans.g(LAN,"Found:"))+" "+(maintenanceRun.NumberFound??0);
				case "NotFinished":
					return Lans.g(LAN,"Not finished: it still runs, or it was stopped. Run it again: it finds what is left.");
				default:
					return GetFailedText(maintenanceRun.ProblemCode);
			}
		}

		///<summary>Why a run failed, in words. The code itself is in the log (GetRuns).</summary>
		private static string GetFailedText(string? problemCode) {
			switch(problemCode) {
				case "database_unavailable":
				case "settings_unavailable":
					return Lans.g(LAN,"Failed: the server could not reach the database.");
				case "database_right_missing":
					return Lans.g(LAN,"Failed: the server does not have the right to fix this in the database yet.");
				case "record_busy":
					return Lans.g(LAN,"Failed: something else was saving the same records. Run it again.");
				case "service_stopping":
					return Lans.g(LAN,"Failed: the server was being restarted. Run it again.");
				case "claims_owned_by_program":
					return Lans.g(LAN,"Failed: the server does not look after the claims yet.");
				case "count_changed":
					return Lans.g(LAN,"Failed: there were more or fewer than the user was shown. Run it again.");
				case "no_image_category":
					return Lans.g(LAN,"Failed: every image category is hidden.");
				case "no_billing_type":
					return Lans.g(LAN,"Failed: there is no billing type to give.");
				case "no_default_provider":
					return Lans.g(LAN,"Failed: the practice has no default provider.");
				default:
					return Lans.g(LAN,"Failed. The server's log says why.");
			}
		}
		#endregion The runs

		#region Tools
		///<summary>clearOldTransactionTexts. numberExpected: how many the user was shown, for the Fix; null only counts. Throws ApiException.</summary>
		public static OldTransactionTextsResult ClearOldTransactionTexts(long? numberExpected) {
			return SetupListCalls.Send<OldTransactionTextsResult>(new ApiCall(ApiOperations.ClearOldTransactionTexts) { Timeout=_timeout,
				Body=new ClearOldTransactionTextsRequest { Mode=GetMode(numberExpected!=null),NumberExpected=numberExpected } }).Value!;
		}

		///<summary>recalculateDroppedPlanEstimates, as ClearOldTransactionTexts. The service computes the estimates after it has answered. Throws ApiException.</summary>
		public static DroppedPlanEstimatesResult RecalculateDroppedPlanEstimates(long? numberExpected) {
			return SetupListCalls.Send<DroppedPlanEstimatesResult>(new ApiCall(ApiOperations.RecalculateDroppedPlanEstimates) { Timeout=_timeout,
				Body=new RecalculateDroppedPlanEstimatesRequest { Mode=GetMode(numberExpected!=null),NumberExpected=numberExpected } }).Value!;
		}

		///<summary>replaceNullTexts, its Fix. Throws ApiException.</summary>
		public static NullTextsResult ReplaceNullTexts() {
			return SetupListCalls.Send<NullTextsResult>(new ApiCall(ApiOperations.ReplaceNullTexts) { Timeout=_timeout,Body=new ReplaceNullTextsRequest { Mode=GetMode(true) } }).Value!;
		}

		///<summary>The Fix of the tool Active TP's; the service finds the patients itself. Throws ApiException.</summary>
		public static string CreateMissingActiveTPs() {
			return Send(ApiOperations.RunTreatPlansMaintenanceCheck,"CreateMissingActiveTPs",DbmMode.Fix,verbose:true,patNum:0).log.TrimEnd();
		}

		private static string GetMode(bool isFix) {
			return isFix ? nameof(DbmMode.Fix) : nameof(DbmMode.Check);
		}

		///<summary>cleanNotesWhiteSpace over all of its columns. Throws ApiException.</summary>
		internal static string CleanWhiteSpace(List<string> listColumns,bool verbose,DbmMode dbmMode) {
			return EndLine(SetupListCalls.Send<WhiteSpaceResult>(new ApiCall(ApiOperations.CleanNotesWhiteSpace) { Timeout=_timeout,
				Body=new CleanNotesWhiteSpaceRequest { Columns=listColumns,Mode=dbmMode.ToString(),Verbose=verbose ? true : (bool?)null } }).Value!.Log);
		}

		///<summary>cleanInvalidCharacters, its Scan. Throws ApiException.</summary>
		internal static List<DbmInvalidCharResult> ScanInvalidCharacters(List<string> listColumns,int maxPreviews) {
			InvalidCharactersResult invalidCharactersResult=SetupListCalls.Send<InvalidCharactersResult>(new ApiCall(ApiOperations.CleanInvalidCharacters) { Timeout=_timeout,
				Body=new CleanInvalidCharactersRequest { Columns=listColumns,Mode="Scan",MaxPreviews=maxPreviews } }).Value!;
			return invalidCharactersResult.Columns.ConvertAll(x => new DbmInvalidCharResult { Label=x.Column,CountRows=x.CountRows,CountChars=x.CountChars,CountRowsSigned=x.CountRowsSigned,
				ListPreviews=invalidCharactersResult.Previews.Where(y => y.Column==x.Column).Select(y => new DbmInvalidCharPreview { Label=y.Column,PriKey=y.PriKey,IsSigned=y.IsSigned,CountChars=y.CountChars,
					ValueShown=y.ValueShown }).ToList() });
		}

		///<summary>How many documents still have their file as text in the note, and what the service says of them. Throws ApiException.</summary>
		public static (long numberFound,string log) CountBase64Documents() {
			return Send(ApiOperations.RunImagesMaintenanceCheck,"CreateDocumentsFromBase64Notes",DbmMode.Check,verbose:false,patNum:0);
		}

		///<summary>How many patients have planned procedures and no active treatment plan. Throws ApiException.</summary>
		public static long CountPatientsWithoutActivePlan() {
			return Send(ApiOperations.RunTreatPlansMaintenanceCheck,"CreateMissingActiveTPs",DbmMode.Check,verbose:false,patNum:0).numberFound;
		}

		///<summary>listConversionIncomeTransfers. A patient who is gone has no name: the number stands in its place. Throws ApiException.</summary>
		internal static List<DbmConvPaymentDateRow> GetConversionTransfers(DateTime dateConversion) {
			return SetupListCalls.Send<ConversionTransferList>(new ApiCall(ApiOperations.ListConversionIncomeTransfers) { Timeout=_timeout,
				Query=new[] { KeyValuePair.Create("DateConversion",ToText(dateConversion)) } }).Value!.Items.ConvertAll(x => new DbmConvPaymentDateRow { PayNum=x.PayNum,PatNum=x.PatNum,
					PatientName=x.PatientName==null ? RecordReferenceText.Capitalize(RecordReferenceText.Of(RecordKind.Patient,x.PatNum)) : Patients.GetNameLF(x.PatientName.LName,x.PatientName.FName,"",""),
					PayDate=x.PayDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,DateEntry=x.DateEntry?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
					CountSplits=x.SplitCounts.Converted+x.SplitCounts.AfterConversion+x.SplitCounts.PayPlan+x.SplitCounts.Unattached,CountSplitsConverted=x.SplitCounts.Converted,
					CountSplitsAfterConversion=x.SplitCounts.AfterConversion,CountSplitsPayPlan=x.SplitCounts.PayPlan,CountSplitsUnattached=x.SplitCounts.Unattached });
		}
		#endregion Tools
	}
}
