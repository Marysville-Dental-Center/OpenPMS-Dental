// What the program decides on its own about the program links the OpenPMS API serves (package OS-VENDOR, docs/specs/od-service-jobs-api.md,
// section 5): the practice's own identifiers (Podium's integration name, CareCredit's partner code; never Open Dental's), how a credential's state
// reads in a setup window, and the texts of the API's answers. No database, no window: tested without either.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Api.ProgramLinks {
	///<summary>The program links' rules the program applies itself. Pure functions.</summary>
	public static class ProgramLinkRules {
		#region The practice's own identifiers (owner 2026-12-12, "Practice's own, as settings")
		///<summary>Podium's program link property with the integration name Podium issued the practice (Headquarters' row, made blank by the program).
		///</summary>
		public const string PodiumIntegrationNameDesc="Integration name";
		///<summary>Open Dental's integration name at Podium, refused (compared without case).</summary>
		public const string PodiumIntegrationNameRefused="opendental";
		///<summary>Open Dental's partner code at Synchrony, refused.</summary>
		public const string CareCreditPartnerCodeRefused="1065";
		public const string ProblemPodiumIntegrationName="Enter the integration name Podium issued the practice.";
		public const string ProblemCareCreditPartnerCode="Enter the partner code Synchrony issued the practice.";
		///<summary>The longest identifier the setup windows take.</summary>
		public const int IdentifierLengthMax=100;

		///<summary>"" when the integration name can be used; otherwise why not: blank, Open Dental's, too long, or with a character that is not
		///printable.</summary>
		public static string GetPodiumIntegrationNameProblem(string? value) {
			string valueTrim=(value??"").Trim();
			if(valueTrim=="" || string.Equals(valueTrim,PodiumIntegrationNameRefused,StringComparison.OrdinalIgnoreCase)) {
				return ProblemPodiumIntegrationName;
			}
			return GetIdentifierTextProblem("integration name",valueTrim);
		}

		///<summary>"" when the partner code can be used; otherwise why not: blank, Open Dental's, too long, or with a character that is not printable.
		///</summary>
		public static string GetCareCreditPartnerCodeProblem(string? value) {
			string valueTrim=(value??"").Trim();
			if(valueTrim=="" || valueTrim==CareCreditPartnerCodeRefused) {
				return ProblemCareCreditPartnerCode;
			}
			return GetIdentifierTextProblem("partner code",valueTrim);
		}

		///<summary>True when the value is the practice's own identifier (no problem).</summary>
		public static bool IsPodiumIntegrationNameUsable(string? value) {
			return GetPodiumIntegrationNameProblem(value)=="";
		}

		public static bool IsCareCreditPartnerCodeUsable(string? value) {
			return GetCareCreditPartnerCodeProblem(value)=="";
		}

		///<summary>What a setup window shows in an identifier's box: the saved value, or "" for Open Dental's (so it is never shown as if it were the
		///practice's).</summary>
		public static string GetIdentifierShown(string? value,bool isPodium) {
			string valueTrim=(value??"").Trim();
			if(isPodium ? string.Equals(valueTrim,PodiumIntegrationNameRefused,StringComparison.OrdinalIgnoreCase) : valueTrim==CareCreditPartnerCodeRefused) {
				return "";
			}
			return valueTrim;
		}

		private static string GetIdentifierTextProblem(string name,string valueTrim) {
			if(valueTrim.Length>IdentifierLengthMax) {
				return "The "+name+" is longer than "+IdentifierLengthMax.ToString(CultureInfo.InvariantCulture)+" characters.";
			}
			if(valueTrim.Any(x => char.IsControl(x))) {
				return "The "+name+" has a character that is not printable.";
			}
			return "";
		}
		#endregion The practice's own identifiers

		#region Credentials
		///<summary>The text beside a credential's box: "Set" (with the date when the API gives it), "Not set", or for a clinic without its own value
		///"Not set (uses the default)" when the default is set. The value itself is never read back.</summary>
		public static string GetCredentialStateText(SystemProgramLink? systemProgramLink,string name,long clinicNum,string defaultName="the default") {
			if(systemProgramLink==null) {
				return "Unknown";
			}
			SystemProgramLinkCredential? systemProgramLinkCredential=FindCredential(systemProgramLink,name,clinicNum);
			if(systemProgramLinkCredential!=null && systemProgramLinkCredential.IsSet) {
				if(systemProgramLinkCredential.DateTimeSet==null) {
					return "Set";
				}
				return "Set "+systemProgramLinkCredential.DateTimeSet.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}
			if(clinicNum!=0) {
				SystemProgramLinkCredential? systemProgramLinkCredentialDefault=FindCredential(systemProgramLink,name,0);
				if(systemProgramLinkCredentialDefault!=null && systemProgramLinkCredentialDefault.IsSet) {
					return "Not set (uses "+defaultName+")";
				}
			}
			return "Not set";
		}

		///<summary>Whether the credential is set for the clinic itself (not counting the default).</summary>
		public static bool IsCredentialSet(SystemProgramLink? systemProgramLink,string name,long clinicNum) {
			return systemProgramLink!=null && FindCredential(systemProgramLink,name,clinicNum)?.IsSet==true;
		}

		private static SystemProgramLinkCredential? FindCredential(SystemProgramLink systemProgramLink,string name,long clinicNum) {
			return systemProgramLink.Credentials.FirstOrDefault(x => string.Equals(x.Name,name,StringComparison.Ordinal) && x.ClinicNum==clinicNum);
		}

		///<summary>The values a Save sends: each typed credential (trimmed of nothing: a key or a password is sent as typed); a box left empty keeps
		///what the API has, so it is not sent.</summary>
		public static Dictionary<string,string?> GetCredentialsToSend(IEnumerable<KeyValuePair<string,string>> enumerableTyped) {
			Dictionary<string,string?> dictValues=new Dictionary<string,string?>(StringComparer.Ordinal);
			foreach(KeyValuePair<string,string> pair in enumerableTyped) {
				if(string.IsNullOrEmpty(pair.Value)) {
					continue;
				}
				dictValues[pair.Key]=pair.Value;
			}
			return dictValues;
		}

		///<summary>The program link's status lines for a setup window: not usable with its problems, the last error, or usable.</summary>
		public static string GetLinkStatusText(SystemProgramLink? systemProgramLink) {
			if(systemProgramLink==null) {
				return "";
			}
			StringBuilder stringBuilder=new StringBuilder();
			if(systemProgramLink.Usable) {
				stringBuilder.Append("Usable.");
			}
			else {
				stringBuilder.Append("Not usable");
				List<string> listProblems=systemProgramLink.Problems??new List<string>();
				if(listProblems.Count>0) {
					stringBuilder.Append(": "+string.Join(" ",listProblems));
				}
				else {
					stringBuilder.Append(".");
				}
			}
			if(!string.IsNullOrWhiteSpace(systemProgramLink.LastError)) {
				stringBuilder.Append(" Last error: "+systemProgramLink.LastError!.Trim());
			}
			return stringBuilder.ToString();
		}

		///<summary>A test's result as a sentence for the setup window.</summary>
		public static string GetTestText(SystemProgramLinkTest systemProgramLinkTest) {
			string message=(systemProgramLinkTest.Message??"").Trim();
			if(systemProgramLinkTest.Passed) {
				return message=="" ? "The connection test passed." : "The connection test passed. "+message;
			}
			return message=="" ? "The connection test failed." : "The connection test failed: "+message;
		}

		///<summary>True when the test failed because the SFTP server's host key is not the remembered one: FailureCode host_key_refused (spec bb690c5),
		///never Message's wording. An answer without a FailureCode is a generic failure (GetTestText shows its Message).</summary>
		public static bool IsHostKeyRefused(SystemProgramLinkTest systemProgramLinkTest) {
			return !systemProgramLinkTest.Passed
				&& string.Equals(systemProgramLinkTest.FailureCode,ProgramLinksClient.FailureHostKeyRefused,StringComparison.Ordinal);
		}
		#endregion Credentials

		#region Answers
		///<summary>The text a window shows for an API refusal of a program link's action: the API's own message for the codes it explains (not usable,
		///a test not offered, a run in progress), else what was refused.</summary>
		public static string GetRefusalText(ApiException apiException,string action) {
			string message=(apiException.Message??"").Trim();
			switch(apiException.Code) {
				case ProgramLinksClient.CodeNotUsable:
				case ProgramLinksClient.CodeTestNotOffered:
				case ProgramLinksClient.CodeDestinationChange:
				case ProgramLinksClient.CodeRunInProgress:
				case ProgramLinksClient.CodePaidInFullBillingTypeMissing:
				case ProgramLinksClient.CodeRowCompleted:
				case ProgramLinksClient.CodeCredentialsMissing:
				case ProgramLinksClient.CodeCredentialsRejected:
				case ProgramLinksClient.CodeCollectionBillingTypeMissing:
					return message;
			}
			if(apiException.IsMaybeSaved) {
				return message;
			}
			if(apiException.Status==0 && apiException.IsMaybeDone) {
				return action+" may have been done: the OpenPMS API did not answer. "+message;
			}
			if(apiException.Status==0) {
				return action+" could not be done: the OpenPMS API could not be reached. "+message;
			}
			return action+" was refused by the OpenPMS API: "+message;
		}

		///<summary>Whether a workflow run's state is one it ends in.</summary>
		public static bool IsRunEnded(string? state) {
			return state=="Succeeded" || state=="PartlySucceeded" || state=="Failed" || state=="Cancelled";
		}

		///<summary>The ACH run's summary for PaySimple Setup: the summary item's detail, then each problem.</summary>
		public static string GetAchRunSummary(AchRunOutcome? achRunOutcome) {
			if(achRunOutcome==null) {
				return "The ACH status check is still running in the OpenPMS API. Its result is in Workflow, Runs.";
			}
			StringBuilder stringBuilder=new StringBuilder();
			WorkflowRunItem? workflowRunItemSummary=achRunOutcome.Items.FirstOrDefault(x => x.Step=="Summary");
			if(workflowRunItemSummary!=null && !string.IsNullOrWhiteSpace(workflowRunItemSummary.ReasonDetail)) {
				stringBuilder.Append(workflowRunItemSummary.ReasonDetail!.Trim());
			}
			else {
				stringBuilder.Append("The ACH status check ended: "+achRunOutcome.Run.State+".");
			}
			List<string> listProblems=achRunOutcome.Items.Where(x => x.Outcome=="Failed" && !string.IsNullOrWhiteSpace(x.ReasonDetail))
				.Select(x => x.ReasonDetail!.Trim()).Distinct().Take(10).ToList();
			if(listProblems.Count>0) {
				stringBuilder.Append("\r\n\r\n"+string.Join("\r\n",listProblems));
			}
			return stringBuilder.ToString();
		}

		///<summary>The payment window's text after one payment's ACH check.</summary>
		public static string GetAchCheckText(SystemPaySimpleAchCheck systemPaySimpleAchCheck) {
			if(!systemPaySimpleAchCheck.Checked) {
				if(systemPaySimpleAchCheck.SkippedNoCredentials==true) {
					return "The payment was not checked: its clinic has no PaySimple credentials in the OpenPMS API.";
				}
				string reason=(systemPaySimpleAchCheck.SkipReason??"").Trim();
				return reason=="" ? "The payment was not checked." : "The payment was not checked: "+reason;
			}
			StringBuilder stringBuilder=new StringBuilder();
			if(systemPaySimpleAchCheck.PaymentStatusBefore!=systemPaySimpleAchCheck.PaymentStatus) {
				stringBuilder.Append("The payment's status changed from "+(systemPaySimpleAchCheck.PaymentStatusBefore??"")+" to "
					+(systemPaySimpleAchCheck.PaymentStatus??"")+".");
			}
			else {
				stringBuilder.Append("PaySimple has no change for this payment.");
			}
			List<string> listProblems=systemPaySimpleAchCheck.Problems??new List<string>();
			if(listProblems.Count>0) {
				stringBuilder.Append("\r\n"+string.Join("\r\n",listProblems));
			}
			return stringBuilder.ToString();
		}

		public const string ReasonSentBefore="sent_before";
		private const int SENT_BEFORE_MAX=20;

		///<summary>Of the accounts asked, those that were sent to Transworld before, when the refusal is that question; empty for any other.</summary>
		public static List<ProblemAccountsItem> GetSentBefore(ApiException apiException,IReadOnlyCollection<long> listPatNumsAsked) {
			if(apiException.Code!=SetupLists.SetupListCalls.CodeConfirmRequired || apiException.ConfirmReason!=ReasonSentBefore) {
				return new List<ProblemAccountsItem>();
			}
			return apiException.AccountsSentBefore.Where(x => listPatNumsAsked.Contains(x.PatNum)).GroupBy(x => x.PatNum).Select(x => x.First()).ToList();
		}

		///<summary>The question about them: who, and when each was sent. funcGetName: the guarantor as the list shows them.</summary>
		public static string GetSentBeforeText(List<ProblemAccountsItem> listSentBefore,Func<long,string> funcGetName,int countAsked) {
			StringBuilder stringBuilder=new StringBuilder(listSentBefore.Count==1 ? "This account may have been placed with Transworld already:\r\n" : "These accounts may have been placed with Transworld already:\r\n");
			foreach(ProblemAccountsItem problemAccountsItem in listSentBefore.Take(SENT_BEFORE_MAX)) {
				stringBuilder.Append("\r\n"+funcGetName(problemAccountsItem.PatNum)+", sent "+PracticeClock.FromApi(problemAccountsItem.SentAt).ToString("g")
					+(problemAccountsItem.IsUnsettled ? " (not known yet whether it arrived)" : ""));
			}
			if(listSentBefore.Count>SENT_BEFORE_MAX) {
				stringBuilder.Append("\r\nand "+(listSentBefore.Count-SENT_BEFORE_MAX).ToString(CultureInfo.InvariantCulture)+" more");
			}
			stringBuilder.Append("\r\n\r\nNothing has been sent now. ");
			if(countAsked>listSentBefore.Count) {
				stringBuilder.Append("Send them again?\r\n\r\nPress Yes to send all of the selected accounts, these too.\r\n\r\nPress No to leave these out and send the others.\r\n\r\nPress Cancel to send none.");
			}
			else {
				stringBuilder.Append(listSentBefore.Count==1 ? "Send it again?" : "Send them again?");
			}
			return stringBuilder.ToString();
		}

		///<summary>Transworld's answer for the A/R Manager and the Account module: the guarantors not sent, and the message about them (each reason
		///once, with how many it held back) and about what still follows of a message that was sent; "" when every one was sent and nothing follows.</summary>
		public static TransworldSendSummary GetTransworldSendSummary(SystemTransworldSendResult systemTransworldSendResult,
			IReadOnlyCollection<long> listPatNumsAsked)
		{
			HashSet<long> hashSetSent=new HashSet<long>(systemTransworldSendResult.Items.Where(x => x.Sent).Select(x => x.PatNum));
			List<long> listPatNumsNotSent=listPatNumsAsked.Where(x => !hashSetSent.Contains(x)).Distinct().ToList();
			StringBuilder stringBuilder=new StringBuilder();
			if(listPatNumsNotSent.Count>0) {
				stringBuilder.Append(listPatNumsNotSent.Count.ToString(CultureInfo.InvariantCulture)
					+(listPatNumsNotSent.Count==1 ? " account was" : " accounts were")+" not sent to Transworld and must be sent again.");
				foreach(IGrouping<string,SystemTransworldSendOutcome> grouping in systemTransworldSendResult.Items.Where(x => !x.Sent)
					.GroupBy(x => string.IsNullOrWhiteSpace(x.Reason) ? "" : x.Reason!.Trim()).Where(x => x.Key!=""))
				{
					stringBuilder.Append("\r\n"+grouping.Key);
					if(grouping.Count()>1) {
						stringBuilder.Append(" ("+grouping.Count().ToString(CultureInfo.InvariantCulture)+" accounts)");
					}
				}
			}
			List<string> listClinicProblems=(systemTransworldSendResult.ClinicProblems??new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x))
				.Select(x => x.Trim()).Distinct().ToList();
			if(listClinicProblems.Count>0) {
				if(stringBuilder.Length>0) {
					stringBuilder.Append("\r\n\r\n");
				}
				stringBuilder.Append(string.Join("\r\n",listClinicProblems));
			}
			foreach(IGrouping<string,SystemTransworldSendOutcome> grouping in systemTransworldSendResult.Items.Where(x => x.Sent && !string.IsNullOrWhiteSpace(x.Note)).GroupBy(x => x.Note!.Trim())) {
				stringBuilder.Append((stringBuilder.Length>0 ? "\r\n\r\n" : "")+grouping.Count().ToString(CultureInfo.InvariantCulture)+(grouping.Count()==1 ? " account was" : " accounts were")
					+" sent to Transworld and must not be sent again. "+grouping.Key);
			}
			return new TransworldSendSummary(listPatNumsNotSent,stringBuilder.ToString());
		}

		///<summary>The openCareCreditPage request for a landing page (QS, AP, LU, PR, RF, HM) and service type (C, L, R, A). Amounts are rounded to
		///cents and left out when zero; blank texts are left out; a merchant number given is sent instead of the provider. The API finds the merchant
		///number, the QuickScreen's original batch reference and the user itself.</summary>
		public static SystemCareCreditPageRequest GetCareCreditPageRequest(string landingPage,string serviceType,long patNum,long clinicNum,long provNum,
			bool isProvOverride,string? merchantNum,double purchaseAmt,double refundAmt,double estimatedFeeAmt,string? invoiceNumber,string? noteMemo,
			string? promoCode,long payNum)
		{
			SystemCareCreditPageRequest systemCareCreditPageRequest=new SystemCareCreditPageRequest();
			systemCareCreditPageRequest.LandingPage=landingPage;
			systemCareCreditPageRequest.ServiceType=serviceType;
			systemCareCreditPageRequest.ClinicNum=clinicNum;
			systemCareCreditPageRequest.PatNum=(patNum>0) ? (long?)patNum : null;
			systemCareCreditPageRequest.PayNum=(payNum>0) ? (long?)payNum : null;
			if(!string.IsNullOrWhiteSpace(merchantNum)) {
				systemCareCreditPageRequest.MerchantNumber=merchantNum!.Trim();
			}
			else {
				systemCareCreditPageRequest.ProvNum=(provNum>0) ? (long?)provNum : null;
				systemCareCreditPageRequest.IsProvOverride=isProvOverride;
			}
			systemCareCreditPageRequest.PurchaseAmount=GetAmountOrNull(purchaseAmt);
			systemCareCreditPageRequest.RefundAmount=GetAmountOrNull(refundAmt);
			systemCareCreditPageRequest.EstimatedFeeAmount=GetAmountOrNull(estimatedFeeAmt);
			systemCareCreditPageRequest.InvoiceNumber=GetTextOrNull(invoiceNumber);
			systemCareCreditPageRequest.NoteMemo=GetTextOrNull(noteMemo);
			systemCareCreditPageRequest.PromoCode=GetTextOrNull(promoCode);
			return systemCareCreditPageRequest;
		}

		///<summary>The refund page for a recorded CareCredit row: the API takes its patient, amount, payment, reference and merchant number. source: the
		///window that asks, one of CareCreditPageSource.</summary>
		public static SystemCareCreditPageRequest GetCareCreditRefundRequest(long careCreditWebResponseNum,long clinicNum,string source) {
			return new SystemCareCreditPageRequest {
				LandingPage="RF",
				ServiceType="C",
				ClinicNum=clinicNum,
				RefundOfCareCreditWebResponseNum=careCreditWebResponseNum,
				Source=source,
			};
		}

		private static decimal? GetAmountOrNull(double amount) {
			if(double.IsNaN(amount) || double.IsInfinity(amount) || amount<=0) {
				return null;
			}
			return Math.Round((decimal)amount,2,MidpointRounding.AwayFromZero);
		}

		private static string? GetTextOrNull(string? text) {
			return string.IsNullOrWhiteSpace(text) ? null : text!.Trim();
		}

		///<summary>The specification's service types for Transworld's placements, from the program's TsiServiceType names.</summary>
		public static string GetTransworldServiceType(string tsiServiceTypeName) {
			switch(tsiServiceTypeName) {
				case "Accelerator":
					return "Accelerator";
				case "ProfitRecovery":
					return "ProfitRecovery";
				case "Collection":
				case "ProfessionalCollections":
					return "ProfessionalCollections";
			}
			throw new ArgumentException("Unknown Transworld service type.",nameof(tsiServiceTypeName));
		}
		#endregion Answers
	}

	///<summary>The guarantors Transworld's answer did not send, and the message about them ("" when all were sent).</summary>
	public sealed class TransworldSendSummary {
		public List<long> PatNumsNotSent { get; }
		public string Message { get; }

		public TransworldSendSummary(List<long> listPatNumsNotSent,string message) {
			PatNumsNotSent=listPatNumsNotSent;
			Message=message;
		}
	}
}
