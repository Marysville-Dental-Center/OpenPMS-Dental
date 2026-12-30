// SP-STMT (docs/specs/scheduled-processes-api.md, section 4): the words the billing windows show for the OpenPMS API's statement runs (createBillingStatements,
// sendStatements): the progress line, the results as the program's own messages said them, the statements a run skipped and why, and the Billing
// Options' choices as the run's options. Kept out of the windows so they are tested without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Api {
	public static class StatementRunText {
		///<summary>Of the statements that a run made, those that go by e-mail. The run names them; funcGetStatements reads the statements for an API that does not name them yet.</summary>
		public static List<long> GetStatementNumsForEmail(WorkflowStatementRun workflowStatementRun,Func<List<long>,List<OpenPmsDentalBusiness.Statement>> funcGetStatements) {
			List<long> listStatementNumsCreated=(workflowStatementRun.StatementNumsCreated??new List<long>()).ToList();
			if(workflowStatementRun.StatementNumsForEmail!=null || listStatementNumsCreated.Count==0) {
				return (workflowStatementRun.StatementNumsForEmail??new List<long>()).ToList();
			}
			return funcGetStatements(listStatementNumsCreated).Where(x => x.Mode_==OpenPmsDentalBusiness.StatementMode.Email).Select(x => x.StatementNum).ToList();
		}

		///<summary>The progress window's line for a run: waiting, aging, making or sending, with the count when it is known.</summary>
		public static string GetProgressText(WorkflowStatementRun workflowStatementRun) {
			if(workflowStatementRun.State=="Queued") {
				if(!string.IsNullOrWhiteSpace(workflowStatementRun.Waiting)) {
					return Lans.g("Billing","Waiting for the run of")+" "+workflowStatementRun.Waiting+"...";
				}
				return Lans.g("Billing","Waiting to start...");
			}
			switch(workflowStatementRun.Step) {
				case "Aging":
					return Lans.g("Billing","Calculating aging for all patients...");
				case "Create":
					return Lans.g("Billing","Creating statements")+GetCountText(workflowStatementRun);
				case "Send":
					return Lans.g("Billing","Sending statements")+GetCountText(workflowStatementRun);
				default:
					return Lans.g("Billing","Working...");
			}
		}

		private static string GetCountText(WorkflowStatementRun workflowStatementRun) {
			if(workflowStatementRun.StatementsTotal<=0) {
				return "...";
			}
			return ": "+workflowStatementRun.StatementsDone.ToString("N0",CultureInfo.CurrentCulture)+" "+Lans.g("Billing","of")+" "
				+workflowStatementRun.StatementsTotal.ToString("N0",CultureInfo.CurrentCulture);
		}

		///<summary>Billing Options' results, as its own message said them: per clinic "Clinic - Statements created: n" (with clinics), or the count.
		///Empty when nothing was made (the caller says "List of created bills is empty").</summary>
		public static string GetCreateResultText(WorkflowStatementRun workflowStatementRun,bool hasClinics,Func<long,string> funcGetClinicAbbr) {
			if(workflowStatementRun.Created==0) {
				return "";
			}
			StringBuilder stringBuilder=new StringBuilder();
			List<WorkflowStatementRunCreatedByClinicItem> listCreatedByClinic=workflowStatementRun.CreatedByClinic??new List<WorkflowStatementRunCreatedByClinicItem>();
			if(!hasClinics || listCreatedByClinic.Count==0) {
				stringBuilder.Append(Lans.g("Billing","Statements created")+": "+workflowStatementRun.Created.ToString(CultureInfo.CurrentCulture)+"\r\n");
				return stringBuilder.ToString();
			}
			foreach(WorkflowStatementRunCreatedByClinicItem item in listCreatedByClinic.OrderBy(x => x.ClinicNum)) {
				string clinicAbbr=item.ClinicNum==0 ? Lans.g("Billing","Unassigned") : funcGetClinicAbbr(item.ClinicNum);
				if(item.Created==0) {
					stringBuilder.Append(clinicAbbr+" - "+Lans.g("Billing","List of created bills is empty.")+"\r\n");
					continue;
				}
				stringBuilder.Append(clinicAbbr+" - "+Lans.g("Billing","Statements created")+": "+item.Created.ToString(CultureInfo.CurrentCulture)+"\r\n");
			}
			return stringBuilder.ToString();
		}

		///<summary>The words for why a statement was not sent (the API's WorkflowItemReason), as staff read them.</summary>
		public static string GetReasonText(string reason) {
			switch(reason) {
				case "NoAddress":
					return Lans.g("Billing","no e-mail address");
				case "InvalidAddress":
					return Lans.g("Billing","the e-mail address is not valid");
				case "NoEmailConsent":
				case "OptedOut":
				case "DoNotContact":
					return Lans.g("Billing","the patient does not want e-mail");
				case "NotEligible":
					return Lans.g("Billing","the statement can no longer be sent");
				case "PatientInactive":
					return Lans.g("Billing","the patient is inactive");
				case "Deceased":
					return Lans.g("Billing","the patient is deceased");
				case "AlreadySent":
					return Lans.g("Billing","already sent");
				case "SendingDisabled":
					return Lans.g("Billing","sending is turned off");
				case "ChannelUnavailable":
					return Lans.g("Billing","the sending service is not set up");
				case "ProviderRejected":
					return Lans.g("Billing","the sending service refused it");
				case "ProviderUnavailable":
					return Lans.g("Billing","the sending service could not be reached");
				case "RenderFailed":
					return Lans.g("Billing","the statement could not be drawn");
				case "ValidationFailed":
					return Lans.g("Billing","the statement's data is not valid");
				case "NeedsPerson":
					return Lans.g("Billing","a person must act");
				case "InternalError":
					return Lans.g("Billing","an error in the OpenPMS API");
				default:
					return reason;
			}
		}

		///<summary>The words for why a statement of this mode was not sent. ChannelUnavailable says which service is not set up (spec cd92d6b: an
		///e-mail statement while the API has no e-mail area or the clinic's sending address is not set; an electronic one while the statement service
		///has no credentials), and AlreadySent that one to be printed may wait in Print Batches; every other reason, or an unknown mode, reads as GetReasonText.</summary>
		public static string GetReasonText(string reason,StatementMode? statementMode) {
			if(reason=="ChannelUnavailable") {
				switch(statementMode) {
					case StatementMode.Email:
						return Lans.g("Billing","not e-mailed: e-mail is not set up in the OpenPMS API");
					case StatementMode.Electronic:
						return Lans.g("Billing","not sent electronically: the statement service is not set up in the OpenPMS API");
				}
			}
			if(reason=="AlreadySent" && (statementMode==StatementMode.Mail || statementMode==StatementMode.InPerson)) {//one in a print batch that nobody printed yet has this reason too
				return Lans.g("Billing","waits in Print Batches, or was sent already");
			}
			return GetReasonText(reason);
		}

		///<summary>The statements a run did not send, one line each: the patient (funcGetPatientText, from the program's own database), why (by the
		///statement's mode when funcGetMode knows it), and the API's detail. Empty when none.</summary>
		public static string GetSkippedText(WorkflowStatementRun workflowStatementRun,Func<long,string> funcGetPatientText,
			Func<long,StatementMode?>? funcGetMode=null)
		{
			if(workflowStatementRun.Skipped.Count==0) {
				return "";
			}
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append(Lans.g("Billing","Statements not sent")+": "+workflowStatementRun.Skipped.Count.ToString(CultureInfo.CurrentCulture)+"\r\n");
			foreach(WorkflowStatementRunSkippedItem item in workflowStatementRun.Skipped) {
				stringBuilder.Append(funcGetPatientText(item.PatNum)+" - "+GetReasonText(item.Reason,funcGetMode?.Invoke(item.StatementNum)));
				if(!string.IsNullOrWhiteSpace(item.Detail)) {
					stringBuilder.Append(" ("+item.Detail!.Trim()+")");
				}
				stringBuilder.Append("\r\n");
			}
			return stringBuilder.ToString();
		}

		///<summary>The Send results the Billing window's counters show: Printed (put in the print batch), E-mailed, SentElect.</summary>
		public static (int printed,int emailed,int sentElectronically) GetCounts(WorkflowStatementRun workflowStatementRun) {
			return (workflowStatementRun.Printed,workflowStatementRun.Emailed,workflowStatementRun.SentElectronically);
		}

		///<summary>Whether a run ended well enough for its results to be shown as results (Succeeded or PartlySucceeded).</summary>
		public static bool IsDone(WorkflowStatementRun workflowStatementRun) {
			return workflowStatementRun.State=="Succeeded" || workflowStatementRun.State=="PartlySucceeded";
		}

		///<summary>The text for a run that failed or was cancelled: the API's message, or the state.</summary>
		public static string GetFailureText(WorkflowStatementRun workflowStatementRun) {
			string message=string.IsNullOrWhiteSpace(workflowStatementRun.Message) ? "" : "\r\n"+workflowStatementRun.Message!.Trim();
			if(workflowStatementRun.State=="Cancelled") {
				return Lans.g("Billing","The run was cancelled. What it did before stays done.")+message;
			}
			return Lans.g("Billing","The run failed.")+message;
		}

		///<summary>Staff pressed Cancel, and the run has not ended yet, or nobody knows. apiException: why the API did not cancel it, null when it did or has not answered yet.</summary>
		public static string GetCancelledText(ApiException? apiException) {
			if(apiException!=null) {
				return Lans.g("StatementRun","The run could not be cancelled, and may go on. Look in the Billing List and in Print Batches.")+"\r\n"+apiException.Message;
			}
			return Lans.g("StatementRun","Cancelled. Some statements may have been made or sent already: look in the Billing List.");
		}

		///<summary>The run could not be started, or (isStarted) no longer be watched. It is not the end of a run that the API has started.</summary>
		public static string GetLostText(ApiException apiException,bool isStarted) {
			if(isStarted) {
				return apiException.Message+"\r\n\r\n"+Lans.g("StatementRun","The run goes on. Look in the Billing List and in Print Batches.");
			}
			if(apiException is ApiUnavailableException apiUnavailableException && apiUnavailableException.MayHaveReachedApi) {
				return apiException.Message+"\r\n\r\n"+Lans.g("StatementRun","The run may have started all the same. Look in the Billing List before you try again.");
			}
			return apiException.Message;
		}

		///<summary>Of these statements, how many stand in a print batch that nobody has printed.</summary>
		public static int CountWaitingToPrint(IEnumerable<WorkflowStatementMailing> enumerableMailings,IEnumerable<long> enumerableStatementNums) {
			HashSet<long> hashSetStatementNums=enumerableStatementNums.ToHashSet();
			hashSetStatementNums.IntersectWith(enumerableMailings.Where(x => x.State=="Waiting").SelectMany(x => x.StatementNums));
			return hashSetStatementNums.Count;
		}

		///<summary>For the question whether to delete the unsent statements: those that wait to be printed are unsent too. countWaiting: null when the API did not say.</summary>
		public static string GetWaitingToPrintText(int? countWaiting) {
			switch(countWaiting) {
				case null:
					return "\r\n\r\n"+Lans.g("Billing","Some of them may wait in Print Batches to be printed: that could not be read now. They would be deleted too.");
				case 0:
					return "";
				default:
					return "\r\n\r\n"+Lans.g("Billing","Waiting in Print Batches to be printed:")+" "+countWaiting.Value.ToString(CultureInfo.CurrentCulture)+". "
						+Lans.g("Billing","They would be deleted too, and could not be printed any more.");
			}
		}

		///<summary>A print batch as the Print Batches list shows it: when it was made, its clinic when it has one, its statements and pages.</summary>
		public static string GetMailingText(WorkflowStatementMailing workflowStatementMailing,Func<long,string> funcGetClinicAbbr) {
			string text=PracticeClock.FromApi(workflowStatementMailing.DateTimeCreated).ToString("g",CultureInfo.CurrentCulture);
			if(workflowStatementMailing.ClinicNum is long clinicNum) {
				text+=" - "+funcGetClinicAbbr(clinicNum);
			}
			text+=" - "+workflowStatementMailing.StatementNums.Count.ToString(CultureInfo.CurrentCulture)+" "+Lans.g("Billing","statements")+", "
				+workflowStatementMailing.Pages.ToString(CultureInfo.CurrentCulture)+" "+Lans.g("Billing","pages");
			return text;
		}

		///<summary>Where the Billing window saves a run's electronic statement files without asking: the folder of the vendor's output path setting
		///(POS, EDS) when it exists, else "" (the user picks the file). initialDirectory is the folder the file dialog opens in.</summary>
		public static string GetRunFileFolder(BillingUseElectronicEnum billingUseElectronicEnum,string outputPathPos,string outputPathEds,
			Func<string,bool> funcFolderExists,out string initialDirectory)
		{
			initialDirectory="";
			string folder="";
			switch(billingUseElectronicEnum) {
				case BillingUseElectronicEnum.POS:
					folder=outputPathPos;
					break;
				case BillingUseElectronicEnum.EDS:
					folder=outputPathEds;
					break;
				case BillingUseElectronicEnum.ClaimX:
					initialDirectory=@"C:\StatementX\";//The vendor's own default folder, as before.
					break;
			}
			if(string.IsNullOrWhiteSpace(folder) || !funcFolderExists(folder)) {
				return "";
			}
			return folder;
		}

		///<summary>The clinics to send for the clinics marked in Billing Options. "All" is sent as an empty list: only then does the OpenPMS API take the dunning messages of "All" clinics, as the program
		///did. For a user who is limited to some clinics "All" is only those, so they are sent, with ApiStatements.DunningAllClinics for the messages of "All" clinics when the API takes it
		///(isDunningAllClinicsServed); an older API refuses it, and the messages are not taken (SP-STMT.md).</summary>
		public static List<long> GetClinicNumsToSend(List<long> listClinicNums,bool isAllSelected,bool isUserRestricted,bool isDunningAllClinicsServed) {
			if(isAllSelected && !isUserRestricted) {
				return new List<long>();
			}
			List<long> listClinicNumsToSend=listClinicNums.ToList();
			if(isAllSelected && isDunningAllClinicsServed && listClinicNumsToSend.Count>0) {//an empty list is every clinic
				listClinicNumsToSend.Add(ApiStatements.DunningAllClinics);
			}
			return listClinicNumsToSend;
		}

		///<summary>Billing Options' choices as the run's options (createBillingStatements). ageIndex is the Age of Account box's index (0 any, 1 over 30,
		///2 over 60, 3 over 90); insFilingIndex0 is the first selected index of the filing codes box (0 None, 1 all, else the codes chosen).</summary>
		public static WorkflowStatementBillingOptions MakeBillingOptions(List<long> listClinicNums,bool isUseClinicDefaults,DateTime dateLastStatement,
			int ageIndex,List<long> listBillingTypes,int insFilingIndex0,List<long> listInsFilingCodeNums,bool isExcludeBadAddresses,bool isShowNegative,
			decimal excludeLessThan,bool isExcludeInactive,bool isIgnoreInPerson,bool isIncludeChanged,bool isExcludeInsPending,int daysInsPendingExclude,
			bool isExcludeIfUnsentProcs,bool isSuperFamily,bool isSinglePatient,bool isIntermingled,DateTime dateRangeFrom,DateTime dateRangeTo,
			bool isShowTransSinceBalZero,bool isServiceDateView,string? note)
		{
			WorkflowStatementBillingOptions workflowStatementBillingOptions=new WorkflowStatementBillingOptions {
				ClinicNums=listClinicNums.ToList(),
				UseClinicDefaults=isUseClinicDefaults,
				LastStatementBefore=ApiStatements.ToDate(dateLastStatement),
				AgeOfAccount=ageIndex switch { 1 => "Over30",2 => "Over60",3 => "Over90",_ => "Any" },
				BillingTypes=listBillingTypes.ToList(),
				InsFilingCodes=insFilingIndex0 switch { 0 => "None",1 => "All",_ => "Chosen" },
				InsFilingCodeNums=insFilingIndex0>1 ? listInsFilingCodeNums.ToList() : new List<long>(),
				ExcludeBadAddresses=isExcludeBadAddresses,
				ExcludeNegative=!isShowNegative,
				ExcludeLessThan=excludeLessThan,
				ExcludeInactive=isExcludeInactive,
				IgnoreInPerson=isIgnoreInPerson,
				IncludeChanged=isIncludeChanged,
				ExcludeInsPending=isExcludeInsPending,
				DaysInsPendingExclude=Math.Max(0,daysInsPendingExclude),
				ExcludeIfUnsentProcs=isExcludeIfUnsentProcs,
				SuperFamily=isSuperFamily,
				SinglePatient=isSinglePatient,
				Intermingled=isIntermingled,
				DateRangeFrom=ApiStatements.ToDate(dateRangeFrom),
				DateRangeTo=ApiStatements.ToDate(dateRangeTo),
				ShowTransSinceBalZero=isShowTransSinceBalZero,
				IsServiceDateView=isServiceDateView,
				Note=note,
			};
			return workflowStatementBillingOptions;
		}
	}
}
