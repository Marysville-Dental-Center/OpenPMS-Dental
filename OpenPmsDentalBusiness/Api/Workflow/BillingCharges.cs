// OS-BILLING (docs/specs/od-service-jobs-api.md, section 7, "As specified"; the specification OpenPMS-Dental-API 40d8829 and e676d48, the service
// design OpenPMS-Dental-API-Service 9b44673 docs/billing-charges.md, section 11): the billing runs the program's windows ask the OpenPMS API for.
// Repeating Charges (runRepeatingCharges), the Recurring Charges list (listDueRecurringCharges, runRecurringCharges, resolveRecurringChargeInDoubt),
// the Family Balancer (runFamilyBalancer), a run's progress (getBillingChargeRun) and its Stop (cancelWorkflowRun), and a dynamic payment plan's
// charges when its window opens (issueDynamicPayPlanCharges) and those to come (listProjectedPayPlanCharges, PAYPLAN-PROJ). Each needs its feature on /workflow/jobs: without it the run is refused with a message,
// and the program never runs the work itself (no fallback). Synchronous: the windows call it on a background thread. The log gets operation names,
// numbers and status codes, never patient data. BillingChargeRuns is what the windows show of a run; no window code here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>A billing run the API does not offer (its feature on /workflow/jobs is not listed, or the API's version is not this build's). Message is
	///for staff.</summary>
	public sealed class BillingChargesNotServedException:ApiException {
		public BillingChargesNotServedException(string operationId,string message)
			:base(operationId,0,"not_served","",message)
		{
		}
	}

	///<summary>The tools whose runs moved to the API, with their feature on /workflow/jobs and their name in a sentence.</summary>
	public enum BillingChargeTool {
		RepeatingCharges,
		PayPlanCharges,
		RecurringCharges,
		FamilyBalancer,
	}

	public sealed class BillingChargesClient {
		public const string ResourcePath="/workflow/jobs";
		public const string FeatureRepeatingCharges="RepeatingCharges";
		public const string FeaturePayPlanCharges="PayPlanCharges";
		public const string FeatureRecurringCharges="RecurringCharges";
		public const string FeatureFamilyBalancer="FamilyBalancer";
		public const string FeatureEraPosting="EraPosting";
		///<summary>CH-AUTO (docs/specs/clearinghouse-automation-program.md, part A): the API imports its clearinghouse's reports but the ERAs itself.
		///</summary>
		public const string FeatureReportImport="ReportImport";
		public const string CodeRunInProgress="run_in_progress";
		public const string CodeNotOpenDynamic="not_open_dynamic";
		public const string CodeNotInDoubt="not_in_doubt";
		///<summary>issueDynamicPayPlanCharges: another writer (the nightly run, for example) holds the plan (specification 77a8e5c).</summary>
		public const string CodePlanBusy="plan_busy";
		///<summary>resolveRecurringChargeInDoubt: Charged while the practice has no payment type (specification d4edf6a).</summary>
		public const string CodeNoPaymentType="no_payment_type";
		///<summary>resolveRecurringChargeInDoubt: a run in progress holds the card (specification d4edf6a).</summary>
		public const string CodeCardBusy="card_busy";
		public const string OutcomeCharged="Charged";
		public const string OutcomeNotCharged="NotCharged";
		///<summary>At most this many cards are sent in one run (the specification's maxItems).</summary>
		public const int MaxCardsPerRun=10000;
		///<summary>At most this many clinics are asked for (the specification's maxItems).</summary>
		public const int MaxClinicsAsked=500;
		///<summary>The most pages of recurring charges due read for one list.</summary>
		public const int MaxDuePages=200;
		private readonly Func<ApiSession> _funcSession;
		private readonly Func<SystemCapabilities?> _funcCapabilities;

		///<summary>funcSession: ApiConnection.GetSession in the program (opens the sign-in's session). funcCapabilities: what the server serves, read when
		///the session opened (ApiConnection.GetCapabilities); null: they are read here. address: the API's, for messages.</summary>
		public BillingChargesClient(Func<ApiSession> funcSession,Func<SystemCapabilities?> funcCapabilities,string address) {
			_funcSession=funcSession;
			_funcCapabilities=funcCapabilities;
			Address=address;
		}

		public string Address { get; }

		#region Features
		public static string GetFeature(BillingChargeTool billingChargeTool) {
			switch(billingChargeTool) {
				case BillingChargeTool.RepeatingCharges:
					return FeatureRepeatingCharges;
				case BillingChargeTool.PayPlanCharges:
					return FeaturePayPlanCharges;
				case BillingChargeTool.RecurringCharges:
					return FeatureRecurringCharges;
				default:
					return FeatureFamilyBalancer;
			}
		}

		///<summary>How staff read the tool in a sentence.</summary>
		public static string GetToolText(BillingChargeTool billingChargeTool) {
			switch(billingChargeTool) {
				case BillingChargeTool.RepeatingCharges:
					return "repeating charges";
				case BillingChargeTool.PayPlanCharges:
					return "dynamic payment plan charges";
				case BillingChargeTool.RecurringCharges:
					return "recurring charges";
				default:
					return "the Family Balancer";
			}
		}

		///<summary>Whether the capabilities list the tool's feature on /workflow/jobs (with a supported API version).</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities,BillingChargeTool billingChargeTool) {
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,GetFeature(billingChargeTool));
		}

		///<summary>Whether the API imports and posts the OpenPMS API clearinghouse's ERAs itself (feature EraPosting on /workflow/jobs): the program then
		///picks up no 835 report of it.</summary>
		public static bool IsEraPostingServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureEraPosting);
		}

		///<summary>CH-AUTO: whether the API imports the OpenPMS API clearinghouse's other reports itself (feature ReportImport on /workflow/jobs): the
		///program then picks up none of them.</summary>
		public static bool IsReportImportServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureReportImport);
		}

		///<summary>The capabilities of this sign-in's session: those read when it opened, else read now. Opens the session first.</summary>
		private SystemCapabilities GetCapabilities(ApiSession apiSession) {
			return _funcCapabilities()??apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
		}

		///<summary>Opens the session and throws BillingChargesNotServedException unless the API lists the tool's feature.</summary>
		public ApiSession GetSessionServed(BillingChargeTool billingChargeTool,ApiOperation apiOperation) {
			ApiSession apiSession=_funcSession();
			if(!IsServed(GetCapabilities(apiSession),billingChargeTool)) {
				ApiLog.Write("OS-BILLING: "+apiOperation.OperationId+" refused here: the API does not list the feature "+GetFeature(billingChargeTool)+".");
				throw new BillingChargesNotServedException(apiOperation.OperationId,GetNotServedMessage(billingChargeTool,Address));
			}
			return apiSession;
		}
		#endregion Features

		#region Messages
		///<summary>The refusal when the API does not run the tool yet: Open PMS does not run it itself.</summary>
		public static string GetNotServedMessage(BillingChargeTool billingChargeTool,string address) {
			return "The OpenPMS API at "+address+" does not run "+GetToolText(billingChargeTool)+" yet, so nothing was run. Open PMS runs "
				+GetToolText(billingChargeTool)+" only in the OpenPMS API: they run here once it is updated.";
		}

		///<summary>A charge in doubt that can't be settled by this user (resolveRecurringChargeInDoubt, 404): since the list was read its card was moved to another clinic or deleted. The list is read again
		///then.</summary>
		public const string TextNotInYourClinics="This charge isn't in your clinics any more, so it was not settled: its card was moved to another clinic or deleted. The list is read again now. If the charge isn't in "
			+"it, ask somebody who sees all clinics to settle it.";

		public static bool IsNotInYourClinics(ApiException apiException) {
			return apiException.Status==404 && apiException.OperationId==ApiOperations.ResolveRecurringChargeInDoubt.OperationId;
		}

		///<summary>A refused or failed call, in staff words.</summary>
		public static string GetFailureMessage(Exception ex,BillingChargeTool billingChargeTool,string address) {
			if(ex is BillingChargesNotServedException) {
				return ex.Message;
			}
			if(ex is ApiConfigurationException) {
				return "The OpenPMS API cannot be used from this computer: "+ex.Message;
			}
			if(ex is ApiException apiExceptionSent && apiExceptionSent.IsMaybeDone && GetTextMaybeDone(apiExceptionSent.OperationId)!="") {
				return apiExceptionSent.GetNoAnswerText("The OpenPMS API at "+address+" did not answer, "+GetTextMaybeDone(apiExceptionSent.OperationId));
			}
			if(ex is ApiUnavailableException apiUnavailableException) {
				return apiUnavailableException.GetNoAnswerText("The OpenPMS API at "+address+" is not answering, so "+GetToolText(billingChargeTool)+" could not be run or read. Try again when it is "
					+"back.");
			}
			if(ex is ApiForbiddenException) {
				return "The OpenPMS API refused: "+ex.Message;
			}
			if(ex is ApiException apiException) {
				if(IsNotInYourClinics(apiException)) {
					return TextNotInYourClinics;
				}
				if(apiException.Status==409 && apiException.Code==CodeRunInProgress) {
					return "A run of "+GetToolText(billingChargeTool)+" is already waiting or running in the OpenPMS API. Wait for it to finish, then try "
						+"again.";
				}
				if(apiException.Status==409 && apiException.Code==CodeNotOpenDynamic) {
					return "This payment plan is not an open dynamic payment plan, so no charges were issued.";
				}
				if(apiException.Status==409 && apiException.Code==CodePlanBusy) {
					return "This payment plan is being charged in the OpenPMS API right now, so its charges due were not issued now. Reopen the plan "
						+"shortly to see them.";
				}
				if(apiException.Status==409 && (apiException.Code==CodeNoPaymentType || apiException.Code==CodeCardBusy)) {
					return "The charge in doubt was not settled: "+GetInDoubtTitle(apiException)+" The charge stays in doubt and is asked about again at "
						+"the next Send.";
				}
				return "The OpenPMS API did not run "+GetToolText(billingChargeTool)+": "+ex.Message;
			}
			return "The OpenPMS API did not run "+GetToolText(billingChargeTool)+": "+ex.Message;
		}

		///<summary>What was asked for went out, and no answer came: what may be going on by now, and where to look before it is asked for again. "" for a question, which leaves nothing behind.</summary>
		private static string GetTextMaybeDone(string operationId) {
			if(operationId==ApiOperations.RunRepeatingCharges.OperationId) {
				return "so the repeating charges may be under way. Look at the account of a patient whose charge is due before you run them again.";
			}
			if(operationId==ApiOperations.RunRecurringCharges.OperationId) {
				return "so the cards may be being charged now. Click Refresh, and look at History, before you press Send again.";
			}
			if(operationId==ApiOperations.RunFamilyBalancer.OperationId) {
				return "so the Family Balancer may be under way. Look at the account of a family that it would change before you run it again.";
			}
			if(operationId==ApiOperations.IssueDynamicPayPlanCharges.OperationId) {
				return "so the plan's charges due may be issued by now. Close the plan and open it again in a minute to see them.";
			}
			if(operationId==ApiOperations.ResolveRecurringChargeInDoubt.OperationId) {
				return "so the charge in doubt may be settled by now. Click Refresh before you settle it again.";
			}
			return "";
		}

		///<summary>The problem's title of a charge in doubt that could not be settled (409 no_payment_type, card_busy), or the program's own words
		///when the API gave none.</summary>
		public static string GetInDoubtTitle(ApiException apiException) {
			string title=(apiException.Message??"").Trim();
			if(title!="" && !title.StartsWith("The OpenPMS API answered ",StringComparison.Ordinal)) {
				return title.EndsWith(".",StringComparison.Ordinal) ? title : title+".";
			}
			if(apiException.Code==CodeNoPaymentType) {
				return "No payment type is defined. Add one in Setup, Definitions, Payment Types, then resolve this charge again.";
			}
			return "A run in progress holds this card. Settle the charge after the run.";
		}

		///<summary>A key for one click (the tool, the moment, a discriminator such as the cards' hash), so a retried request is answered once.</summary>
		public static string MakeIdempotencyKey(string tool,string discriminator,DateTimeOffset dateTimeClick) {
			byte[] arrayHash=System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(discriminator??""));
			return "opms-billing-"+tool.ToLowerInvariant()+"-"+Convert.ToHexString(arrayHash,0,8).ToLowerInvariant()+"-"
				+dateTimeClick.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
		}
		#endregion Messages

		#region Runs
		///<summary>Tools > Repeating Charges, OK: queues a run of the practice's RepeatingCharges job (202). Throws ApiException (409 run_in_progress, 403).</summary>
		public WorkflowBillingChargeRun RunRepeatingCharges(bool isRunAging,string idempotencyKey) {
			ApiSession apiSession=GetSessionServed(BillingChargeTool.RepeatingCharges,ApiOperations.RunRepeatingCharges);
			WorkflowBillingChargeRun workflowBillingChargeRun=apiSession.Send<WorkflowBillingChargeRun>(new ApiCall(ApiOperations.RunRepeatingCharges) {
				Body=new RunRepeatingChargesRequest { RunAging=isRunAging },IdempotencyKey=idempotencyKey }).Value!;
			ApiLog.Write("OS-BILLING: repeating charges run "+workflowBillingChargeRun.RunNum.ToString(CultureInfo.InvariantCulture)+" queued.");
			return workflowBillingChargeRun;
		}

		///<summary>A run's progress and results (getBillingChargeRun).</summary>
		public WorkflowBillingChargeRun GetRun(long runNum) {
			return _funcSession().Send<WorkflowBillingChargeRun>(new ApiCall(ApiOperations.GetBillingChargeRun) {
				PathValues=new Dictionary<string,long> { { "RunNum",runNum } } }).Value!;
		}

		///<summary>Stops a run between its units (cancelWorkflowRun): the Recurring Charges list's Stop, the Family Balancer's Stop. The API allows it
		///to the job's start permission (PaymentCreate, SecurityAdmin) or WorkflowSetup (specification ec467f3); the program checks none itself.</summary>
		public WorkflowRun CancelRun(long runNum) {
			WorkflowRun workflowRun=_funcSession().Send<WorkflowRun>(new ApiCall(ApiOperations.CancelWorkflowRun) {
				PathValues=new Dictionary<string,long> { { "RunNum",runNum } } }).Value!;
			ApiLog.Write("OS-BILLING: run "+runNum.ToString(CultureInfo.InvariantCulture)+" asked to stop.");
			return workflowRun;
		}

		///<summary>The recurring charges due now for the clinics (null or empty: all the user may see), inactive cards too when isIncludeInactive
		///(listDueRecurringCharges). Every page: the API's Next link is followed (its query, on this operation's path) until it is null, so a long
		///list is never cut short; at most MaxDuePages pages, else the list is refused (invalid_answer) rather than shown short.</summary>
		public List<WorkflowRecurringChargeDue> ListDueRecurringCharges(IEnumerable<long>? enumerableClinicNums,bool isIncludeInactive) {
			ApiSession apiSession=GetSessionServed(BillingChargeTool.RecurringCharges,ApiOperations.ListDueRecurringCharges);
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			List<long> listClinicNums=(enumerableClinicNums??Enumerable.Empty<long>()).Where(x => x>=0).Distinct().OrderBy(x => x).ToList();
			if(listClinicNums.Count>MaxClinicsAsked) {
				listClinicNums.Clear();//More than the API takes: all the user may see, filtered by the window.
			}
			if(listClinicNums.Count>0) {
				listQuery.Add(new KeyValuePair<string,string>("ClinicNums",string.Join(",",listClinicNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))));
			}
			listQuery.Add(new KeyValuePair<string,string>("IncludeInactive",isIncludeInactive ? "true" : "false"));
			List<WorkflowRecurringChargeDue> listDue=new List<WorkflowRecurringChargeDue>();
			HashSet<long> hashSetCreditCardNums=new HashSet<long>();
			for(int page=0;page<MaxDuePages;page++) {
				WorkflowRecurringChargeDueList workflowRecurringChargeDueList=apiSession.Send<WorkflowRecurringChargeDueList>(
					new ApiCall(ApiOperations.ListDueRecurringCharges) { Query=listQuery }).Value!;
				foreach(WorkflowRecurringChargeDue workflowRecurringChargeDue in workflowRecurringChargeDueList.Items??new List<WorkflowRecurringChargeDue>()) {
					if(workflowRecurringChargeDue!=null && hashSetCreditCardNums.Add(workflowRecurringChargeDue.CreditCardNum)) {
						listDue.Add(workflowRecurringChargeDue);//A card seen again (the list moved between pages) is kept once.
					}
				}
				if(string.IsNullOrEmpty(workflowRecurringChargeDueList.Next)) {
					return listDue;
				}
				listQuery=GetNextQuery(workflowRecurringChargeDueList.Next!,ApiOperations.ListDueRecurringCharges);
			}
			ApiLog.Write("OS-BILLING: the recurring charges due did not end after "+MaxDuePages.ToString(CultureInfo.InvariantCulture)+" pages.");
			throw new ApiException(ApiOperations.ListDueRecurringCharges.OperationId,200,"invalid_answer","",
				"The OpenPMS API's list of recurring charges due did not end after "+MaxDuePages.ToString(CultureInfo.InvariantCulture)+" pages.");
		}

		///<summary>The query of the API's Next link for the same operation: the link must be on the operation's path (with or without the API's base
		///path), and its parameters are names of letters only with values of at most 2000 characters, at most 50 of them; anything else is refused
		///as an invalid answer (the program never follows a link elsewhere).</summary>
		public static List<KeyValuePair<string,string>> GetNextQuery(string next,ApiOperation apiOperation) {
			string link=next.Trim();
			int indexQuery=link.IndexOf('?');
			string path=indexQuery<0 ? link : link.Substring(0,indexQuery);
			string query=indexQuery<0 ? "" : link.Substring(indexQuery+1);
			string pathOperation=apiOperation.GetRelativePath(null);
			if(!path.EndsWith(pathOperation,StringComparison.Ordinal)
				|| (path.Length>pathOperation.Length && !path.Substring(0,path.Length-pathOperation.Length).StartsWith("/",StringComparison.Ordinal)
				&& !path.StartsWith("http",StringComparison.Ordinal)))
			{
				throw new ApiException(apiOperation.OperationId,200,"invalid_answer","","The OpenPMS API's next page is not on "+apiOperation.OperationId+".");
			}
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			foreach(string pair in query.Split(new[] { '&' },StringSplitOptions.RemoveEmptyEntries)) {
				int indexEquals=pair.IndexOf('=');
				string name=Uri.UnescapeDataString((indexEquals<0 ? pair : pair.Substring(0,indexEquals)).Replace('+',' '));
				string value=indexEquals<0 ? "" : Uri.UnescapeDataString(pair.Substring(indexEquals+1).Replace('+',' '));
				if(name.Length==0 || name.Length>50 || !name.All(x => (x>='A' && x<='Z') || (x>='a' && x<='z')) || value.Length>2000 || listQuery.Count>=50) {
					throw new ApiException(apiOperation.OperationId,200,"invalid_answer","","The OpenPMS API's next page has a query this program does not take.");
				}
				listQuery.Add(new KeyValuePair<string,string>(name,value));
			}
			return listQuery;
		}

		///<summary>The Recurring Charges list's Send: queues a run charging the cards (202). forceDuplicates: the window's box, or null for each clinic's
		///property. Throws ApiException (409 run_in_progress, 403, 422).</summary>
		public WorkflowBillingChargeRun RunRecurringCharges(List<long> listCreditCardNums,bool? forceDuplicates,string idempotencyKey) {
			List<long> listCards=listCreditCardNums.Where(x => x>0).Distinct().ToList();
			if(listCards.Count==0 || listCards.Count>MaxCardsPerRun) {
				throw new ArgumentException("Between 1 and "+MaxCardsPerRun.ToString(CultureInfo.InvariantCulture)+" cards are charged in one run.",
					nameof(listCreditCardNums));
			}
			ApiSession apiSession=GetSessionServed(BillingChargeTool.RecurringCharges,ApiOperations.RunRecurringCharges);
			WorkflowBillingChargeRun workflowBillingChargeRun=apiSession.Send<WorkflowBillingChargeRun>(new ApiCall(ApiOperations.RunRecurringCharges) {
				Body=new RunRecurringChargesRequest { CreditCardNums=listCards,ForceDuplicates=forceDuplicates },IdempotencyKey=idempotencyKey }).Value!;
			ApiLog.Write("OS-BILLING: recurring charges run "+workflowBillingChargeRun.RunNum.ToString(CultureInfo.InvariantCulture)+" queued for "
				+listCards.Count.ToString(CultureInfo.InvariantCulture)+" card(s).");
			return workflowBillingChargeRun;
		}

		///<summary>Settles a recurring charge whose outcome was not known (resolveRecurringChargeInDoubt): isCharged with the processor's transaction
		///number posts the payment; not charged leaves the card due again. Throws ApiException (409 not_in_doubt, 422).</summary>
		public WorkflowRecurringChargeAttempt ResolveRecurringChargeInDoubt(long recurringChargeNum,bool isCharged,string? transactionId,string idempotencyKey) {
			string transaction=(transactionId??"").Trim();
			if(isCharged && (transaction=="" || transaction.Length>100)) {
				throw new ArgumentException("A charge settled as charged needs the processor's transaction number (at most 100 characters).",nameof(transactionId));
			}
			ApiSession apiSession=GetSessionServed(BillingChargeTool.RecurringCharges,ApiOperations.ResolveRecurringChargeInDoubt);
			WorkflowRecurringChargeAttempt workflowRecurringChargeAttempt=apiSession.Send<WorkflowRecurringChargeAttempt>(
				new ApiCall(ApiOperations.ResolveRecurringChargeInDoubt) {
					PathValues=new Dictionary<string,long> { { "RecurringChargeNum",recurringChargeNum } },
					Body=new ResolveRecurringChargeInDoubtRequest { Outcome=isCharged ? OutcomeCharged : OutcomeNotCharged,TransactionId=isCharged ? transaction : null },
					IdempotencyKey=idempotencyKey }).Value!;
			ApiLog.Write("OS-BILLING: recurring charge "+recurringChargeNum.ToString(CultureInfo.InvariantCulture)+" in doubt settled as "
				+(isCharged ? OutcomeCharged : OutcomeNotCharged)+".");
			return workflowRecurringChargeAttempt;
		}

		///<summary>The session for a request of the Family Balancer. With Delete All Transfers it is refused unless the API looks at the amounts: server 1.0.0 deletes every payment without a type, with its money.</summary>
		private ApiSession GetSessionOfFamilyBalancer(WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest) {
			ApiSession apiSession=GetSessionServed(BillingChargeTool.FamilyBalancer,ApiOperations.RunFamilyBalancer);
			if(workflowFamilyBalancerRequest.DeleteTransfers==true && !FamilyBalancerRuns.IsTransfersChecked(GetCapabilities(apiSession))) {
				ApiLog.Write("OS-BILLING: runFamilyBalancer with DeleteTransfers refused here: the API does not list the feature "+FamilyBalancerRuns.FeatureTransfersChecked+".");
				throw new BillingChargesNotServedException(ApiOperations.RunFamilyBalancer.OperationId,FamilyBalancerRuns.GetTextNotChecked(Address));
			}
			return apiSession;
		}

		///<summary>What Delete All Transfers would delete and leave, with the same settings as the run. Nothing is changed by it. Throws ApiException; nothing was run then.</summary>
		public FamilyBalancerPreview PreviewFamilyBalancer(WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest) {
			ApiSession apiSession=GetSessionOfFamilyBalancer(workflowFamilyBalancerRequest);
			JsonObject body=Procs.ProcedureCalls.ToBody(workflowFamilyBalancerRequest);
			body[nameof(WorkflowFamilyBalancerRequest.PreviewOnly)]=true;//a server without the feature passes over it and starts the run: GetSessionOfFamilyBalancer
			JsonObject jsonObject;
			try {
				jsonObject=apiSession.Send<JsonObject>(new ApiCall(ApiOperations.RunFamilyBalancer) { Body=body,
					IdempotencyKey=MakeIdempotencyKey(FeatureFamilyBalancer,"preview",DateTimeOffset.UtcNow)+"-"+Guid.NewGuid().ToString("N").Substring(0,8) }).Value!;
			}
			catch(ApiException ex) when(ex.IsMaybeDone) {//a question: nothing is under way
				throw new ApiException(ex.OperationId,0,"not_read",ex.RequestId,"It could not be found out which transfers would be deleted, so nothing was run. Try again later.",null,ex);
			}
			if(!TryGetCount(jsonObject,"TransfersToDelete",out int countToDelete) || !TryGetCount(jsonObject,"PaymentsKept",out int countKept)) {
				throw new ApiException(ApiOperations.RunFamilyBalancer.OperationId,200,"invalid_answer","","The OpenPMS API did not say which transfers would be deleted.");
			}
			return new FamilyBalancerPreview(countToDelete,countKept);
		}

		private static bool TryGetCount(JsonObject jsonObject,string name,out int count) {
			count=0;
			return jsonObject[name] is JsonValue jsonValue && jsonValue.TryGetValue(out count) && count>=0;
		}

		///<summary>One of the Family Balancer's tools (runFamilyBalancer, 202). Throws ApiException (409 run_in_progress, 403, 422).</summary>
		public WorkflowBillingChargeRun RunFamilyBalancer(WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest,string idempotencyKey) {
			ApiSession apiSession=GetSessionOfFamilyBalancer(workflowFamilyBalancerRequest);
			WorkflowBillingChargeRun workflowBillingChargeRun=apiSession.Send<WorkflowBillingChargeRun>(new ApiCall(ApiOperations.RunFamilyBalancer) {
				Body=workflowFamilyBalancerRequest,IdempotencyKey=idempotencyKey }).Value!;
			ApiLog.Write("OS-BILLING: Family Balancer run "+workflowBillingChargeRun.RunNum.ToString(CultureInfo.InvariantCulture)+" ("
				+workflowFamilyBalancerRequest.Tool+") queued.");
			return workflowBillingChargeRun;
		}

		///<summary>A dynamic payment plan's charges due up to today and its prepayments moved onto them (issueDynamicPayPlanCharges), as its window opens.
		///Throws ApiException (409 not_open_dynamic, 409 plan_busy).</summary>
		public PayPlan IssueDynamicPayPlanCharges(long payPlanNum,string idempotencyKey) {
			ApiSession apiSession=GetSessionServed(BillingChargeTool.PayPlanCharges,ApiOperations.IssueDynamicPayPlanCharges);
			PayPlan payPlan=apiSession.Send<PayPlan>(new ApiCall(ApiOperations.IssueDynamicPayPlanCharges) {
				PathValues=new Dictionary<string,long> { { "PayPlanNum",payPlanNum } },IdempotencyKey=idempotencyKey }).Value!;
			ApiLog.Write("OS-BILLING: dynamic payment plan "+payPlanNum.ToString(CultureInfo.InvariantCulture)+"'s charges issued by the API.");
			return payPlan;
		}

		///<summary>PAYPLAN-PROJ: a dynamic payment plan's charges to come as the PayPlanCharges run will issue them (listProjectedPayPlanCharges), for
		///the plan's window. BillingChargesNotServedException when the API does not list the operation; ApiException (404 for no such dynamic plan).
		///The answer is unchecked here: PayPlanProjections.ToPayPlanCharges checks it.</summary>
		public PayPlanChargeList ListProjectedPayPlanCharges(long payPlanNum) {
			ApiSession apiSession=_funcSession();
			SystemCapabilities systemCapabilities=GetCapabilities(apiSession);
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				|| !ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.ListProjectedPayPlanCharges.OperationId }))
			{
				ApiLog.Write("PAYPLAN-PROJ: listProjectedPayPlanCharges refused here: the API does not list it.");
				throw new BillingChargesNotServedException(ApiOperations.ListProjectedPayPlanCharges.OperationId,
					"The OpenPMS API at "+Address+" does not show payment plan schedules yet.");
			}
			return apiSession.Send<PayPlanChargeList>(new ApiCall(ApiOperations.ListProjectedPayPlanCharges) {
				Query=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("PayPlanNum",payPlanNum.ToString(CultureInfo.InvariantCulture)) }
			}).Value!;
		}
		#endregion Runs
	}

	///<summary>What the windows show of a billing run (WorkflowBillingChargeRun): whether it ended, its progress line, the counts in the program's words.
	///</summary>
	public static class BillingChargeRuns {
		public const string StateQueued="Queued";
		public const string StateRunning="Running";
		public const string StateSucceeded="Succeeded";
		public const string StatePartlySucceeded="PartlySucceeded";
		public const string StateFailed="Failed";
		public const string StateCancelled="Cancelled";
		public const string ToolIncomeTransferFifo="IncomeTransferFifo";
		public const string ToolIncomeTransferRigorous="IncomeTransferRigorous";
		public const string ToolRecreateSplits="RecreateSplits";
		public const string ToolInsuranceOverpayments="InsuranceOverpayments";
		///<summary>The windows ask for a run's progress this often.</summary>
		public static readonly TimeSpan PollInterval=TimeSpan.FromSeconds(1.5);
		///<summary>At most this many characters of the API's message are shown (untrusted text).</summary>
		public const int MaxMessageLength=2000;
		///<summary>At most this many of the Family Balancer's output lines are kept by a window.</summary>
		public const int MaxOutputLines=100000;

		///<summary>Whether the run ended (succeeded, partly, failed or stopped): the windows stop asking.</summary>
		public static bool IsEnded(WorkflowBillingChargeRun? workflowBillingChargeRun) {
			if(workflowBillingChargeRun==null) {
				return false;
			}
			string state=workflowBillingChargeRun.State;
			return state==StateSucceeded || state==StatePartlySucceeded || state==StateFailed || state==StateCancelled;
		}

		///<summary>The progress line: waiting in the API's billing lane (and for what), running with how far, or how it ended. unitPlural: "repeating
		///charges", "cards", "families".</summary>
		public static string GetProgressText(WorkflowBillingChargeRun workflowBillingChargeRun,string unitPlural) {
			string state=workflowBillingChargeRun.State;
			if(state==StateQueued) {
				string waiting=ApiTransport.CleanText(workflowBillingChargeRun.Waiting??"",60);
				return waiting=="" ? "Waiting in the OpenPMS API..." : "Waiting in the OpenPMS API for "+waiting+" to finish...";
			}
			string progress=GetCountText(workflowBillingChargeRun.Done)+" of "+GetCountText(workflowBillingChargeRun.Total)+" "+unitPlural;
			if(state==StateRunning) {
				return "Running in the OpenPMS API: "+progress+".";
			}
			if(state==StateCancelled) {
				return "Stopped in the OpenPMS API after "+progress+".";
			}
			if(state==StateFailed) {
				return "Failed in the OpenPMS API after "+progress+".";
			}
			return "Done in the OpenPMS API: "+progress+".";
		}

		///<summary>N0 in the user's culture (a person reads it).</summary>
		public static string GetCountText(int count) {
			return Math.Max(0,count).ToString("N0",CultureInfo.CurrentCulture);
		}

		///<summary>The API's message, cleaned and bounded ("" when none).</summary>
		public static string GetMessage(WorkflowBillingChargeRun workflowBillingChargeRun) {
			string message=(workflowBillingChargeRun.Message??"").Replace("\r\n","\n").Replace("\n","\r\n");
			string[] arrayLines=message.Split(new[] { "\r\n" },StringSplitOptions.None);
			string cleaned=string.Join("\r\n",arrayLines.Select(x => ApiTransport.CleanText(x,MaxMessageLength)).Where(x => x!=""));
			return cleaned.Length>MaxMessageLength ? cleaned.Substring(0,MaxMessageLength) : cleaned;
		}

		///<summary>Repeating Charges' counts as the window showed them: "N procedures added." and "M claims added.".</summary>
		public static string GetRepeatingChargesMetrics(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return (workflowBillingChargeRun.ProceduresAdded??0).ToString(CultureInfo.CurrentCulture)+" procedures added.\r\n"
				+(workflowBillingChargeRun.ClaimsAdded??0).ToString(CultureInfo.CurrentCulture)+" claims added.";
		}

		///<summary>What Repeating Charges says once its run ended: the counts, how it ended when not in full, and the API's message (its problems).</summary>
		public static string GetRepeatingChargesDoneText(WorkflowBillingChargeRun workflowBillingChargeRun) {
			List<string> listParts=new List<string> { GetRepeatingChargesMetrics(workflowBillingChargeRun) };
			if(workflowBillingChargeRun.State==StateCancelled) {
				listParts.Add("The run was stopped before every repeating charge was posted.");
			}
			else if(workflowBillingChargeRun.State==StateFailed) {
				listParts.Add("The run failed in the OpenPMS API before every repeating charge was posted.");
			}
			string message=GetMessage(workflowBillingChargeRun);
			if(message!="") {
				listParts.Add(message);
			}
			return string.Join("\r\n\r\n",listParts);
		}

		///<summary>The failure e-mail counts as the window showed them (blank when the run sent none and left none).</summary>
		public static string GetFailEmailSummary(WorkflowBillingChargeRun workflowBillingChargeRun) {
			int sent=workflowBillingChargeRun.FailEmailsSent??0;
			int notSent=workflowBillingChargeRun.FailEmailsNotSent??0;
			if(sent==0 && notSent==0) {
				return "";
			}
			return "Failure e-mails sent: "+sent.ToString(CultureInfo.CurrentCulture)+"\r\nFailure e-mails not sent: "+notSent.ToString(CultureInfo.CurrentCulture);
		}

		///<summary>What the Recurring Charges list says once its run ended: the window's text, the cards in doubt, the failure e-mail counts and the API's
		///message.</summary>
		public static string GetRecurringChargesDoneText(WorkflowBillingChargeRun workflowBillingChargeRun) {
			List<string> listParts=new List<string>();
			listParts.Add(workflowBillingChargeRun.State==StateCancelled ? "Charging stopped. Cards not reached were not charged."
				: "Done charging cards.\r\nIf there are any patients remaining in list, print the list and handle each one manually.");
			if(workflowBillingChargeRun.State==StateFailed) {
				listParts.Add("The run failed in the OpenPMS API before every card was reached.");
			}
			int inDoubt=workflowBillingChargeRun.InDoubt??0;
			if(inDoubt>0) {
				listParts.Add(inDoubt.ToString(CultureInfo.CurrentCulture)+" charge(s) may have reached the card processor without an answer. They are not "
					+"charged again: settle each at the next Send, after looking it up in the processor's portal.");
			}
			string failEmailSummary=GetFailEmailSummary(workflowBillingChargeRun);
			if(failEmailSummary!="") {
				listParts.Add(failEmailSummary);
			}
			string message=GetMessage(workflowBillingChargeRun);
			if(message!="") {
				listParts.Add(message);
			}
			return string.Join("\r\n\r\n",listParts);
		}

		///<summary>The Recurring Charges list's counts: charged, failed (declined too) and in doubt.</summary>
		public static (int charged,int failed,int inDoubt) GetRecurringCounts(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return (workflowBillingChargeRun.Charged??0,(workflowBillingChargeRun.Failed??0)+(workflowBillingChargeRun.Declined??0),
				workflowBillingChargeRun.InDoubt??0);
		}

		///<summary>The Family Balancer's output lines not shown yet: those after countShown (all of them when the API's list got shorter), cleaned.</summary>
		public static List<string> GetNewOutputLines(WorkflowBillingChargeRun workflowBillingChargeRun,int countShown) {
			List<string> listOutput=workflowBillingChargeRun.Output??new List<string>();
			int skip=countShown>listOutput.Count ? 0 : Math.Max(0,countShown);
			return listOutput.Skip(skip).Take(MaxOutputLines).Select(x => ApiTransport.CleanText(x??"",MaxMessageLength)).ToList();
		}
	}
}
