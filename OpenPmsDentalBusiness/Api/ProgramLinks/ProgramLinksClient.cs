// The program links whose outside calls the OpenPMS API makes (Podium, CareCredit, PaySimple, Transworld): their credentials and test, CareCredit's
// hosted pages and rows, PaySimple's ACH checks and webhook review, Transworld's sends. Package OS-VENDOR (docs/specs/od-service-jobs-api.md,
// section 5; the specification's /programlinks, /carecredit, /paysimple and /transworld). Credentials go one way: the program sends them and reads
// back only whether each is set. Patient data and credentials are never logged; only operation names, numbers and codes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api.ProgramLinks {
	///<summary>One program link the API serves: the feature it is listed with on /programlinks, the operations the program calls for it, and its
	///name for messages.</summary>
	public sealed class ProgramLinkPart {
		public string Feature { get; }
		public string Title { get; }
		public IReadOnlyList<string> OperationIds { get; }

		public ProgramLinkPart(string feature,string title,params ApiOperation[] arrayOperations) {
			Feature=feature;
			Title=title;
			OperationIds=Array.AsReadOnly(arrayOperations.Select(x => x.OperationId).ToArray());
		}
	}

	///<summary>The OS-VENDOR operations through one session (funcSession: ApiConnection.GetSession in the program, a test's session in the tests;
	///funcCapabilities: what the session read when it opened, read again when null). Synchronous: callers run it off the UI thread. Throws
	///ApiException for a refusal or the API down, and ProgramLinkNotServedException when the API does not list the program link's feature (there is
	///no fallback: the program's own calls to these vendors are gone).</summary>
	public sealed class ProgramLinksClient {
		///<summary>The resource the program links' features are listed on.</summary>
		public const string ResourcePath="/programlinks";
		#region Credential names (the specification's CredentialNames)
		public const string CredentialPodiumApiToken="ApiToken";
		public const string CredentialCareCreditClientId="ClientId";
		public const string CredentialCareCreditClientSecret="ClientSecret";
		public const string CredentialPaySimpleApiUserName="ApiUserName";
		public const string CredentialPaySimpleApiKey="ApiKey";
		public const string CredentialTransworldSftpPassword="SftpPassword";
		#endregion Credential names
		#region Codes the program answers on its own
		public const string CodeNotUsable="program_link_not_usable";
		public const string CodeTestNotOffered="test_not_offered";
		public const string CodeDestinationChange="destination_change_needs_permission";
		public const string CodeRunInProgress="run_in_progress";
		public const string CodePaidInFullBillingTypeMissing="paid_in_full_billing_type_missing";
		public const string CodeRowCompleted="row_completed";
		///<summary>Spec 54b174d and 6e4caae: no credentials stored, or the vendor refused them (CareCredit also during its refusal cooldown).</summary>
		public const string CodeCredentialsMissing="credentials_missing";
		public const string CodeCredentialsRejected="credentials_rejected";
		///<summary>Spec 54b174d: Transworld's placements need the collection billing type set in Transworld Setup.</summary>
		public const string CodeCollectionBillingTypeMissing="collection_billing_type_missing";
		#endregion Codes
		#region A failed test's FailureCode (spec bb690c5)
		///<summary>The SFTP server presented a key other than the remembered one; the API recorded the refusal for Setup, Advanced Setup, SSH Host Keys.</summary>
		public const string FailureHostKeyRefused="host_key_refused";
		public const string FailureCredentialsRejected="credentials_rejected";
		public const string FailureCredentialsMissing="credentials_missing";
		public const string FailureUnreachable="unreachable";
		#endregion A failed test's FailureCode

		public static ProgramLinkPart PartPodium { get; }=new ProgramLinkPart("Podium","Podium",ApiOperations.GetSystemProgramLink,
			ApiOperations.SetSystemProgramLinkCredentials);
		public static ProgramLinkPart PartCareCredit { get; }=new ProgramLinkPart("CareCredit","CareCredit",ApiOperations.GetSystemProgramLink,
			ApiOperations.SetSystemProgramLinkCredentials,ApiOperations.TestSystemProgramLink,ApiOperations.OpenCareCreditPage,
			ApiOperations.GetCareCreditResponse,ApiOperations.PullbackCareCreditResponse,ApiOperations.ClearCareCreditResponsePayment,
			ApiOperations.AcknowledgeCareCreditErrors,ApiOperations.ReprocessCareCreditBatches);
		public static ProgramLinkPart PartPaySimple { get; }=new ProgramLinkPart("PaySimple","PaySimple",ApiOperations.GetSystemProgramLink,
			ApiOperations.SetSystemProgramLinkCredentials,ApiOperations.TestSystemProgramLink,ApiOperations.ListPaySimpleWebhooks,
			ApiOperations.DeletePaySimpleWebhook);
		public static ProgramLinkPart PartPaySimpleAchStatus { get; }=new ProgramLinkPart("PaySimpleAchStatus","PaySimple's ACH status check",
			ApiOperations.CheckPaySimpleAchPayments,ApiOperations.CheckPaySimpleAchPayment);
		public static ProgramLinkPart PartTransworld { get; }=new ProgramLinkPart("Transworld","Transworld",ApiOperations.GetSystemProgramLink,
			ApiOperations.SetSystemProgramLinkCredentials,ApiOperations.TestSystemProgramLink,ApiOperations.SendTransworldPlacements,
			ApiOperations.UpdateTransworldAccountStatus);

		///<summary>How long the program waits for the ACH run it started before it says the run goes on in the API.</summary>
		public static readonly TimeSpan AchRunWait=TimeSpan.FromSeconds(90);

		private readonly Func<ApiSession> _funcSession;
		private readonly Func<SystemCapabilities?> _funcCapabilities;
		private readonly HashSet<string> _hashSetFeaturesServed=new HashSet<string>(StringComparer.Ordinal);
		private SystemCapabilities? _systemCapabilities;

		public ProgramLinksClient(Func<ApiSession> funcSession,Func<SystemCapabilities?> funcCapabilities) {
			_funcSession=funcSession;
			_funcCapabilities=funcCapabilities;
		}

		///<summary>The message when the API does not list the part's feature: the program refuses the action, and the API must be updated.</summary>
		public static string GetMessageNotServed(ProgramLinkPart programLinkPart) {
			return "The OpenPMS API does not serve "+programLinkPart.Title+" yet, which this version of Open PMS uses for it. The OpenPMS API must be "
				+"updated before "+programLinkPart.Title+" can be used.";
		}

		///<summary>Whether the API lists the part's feature on /programlinks and every operation the program calls for it. Reads the capabilities
		///(once per client).</summary>
		public bool IsServed(ProgramLinkPart programLinkPart) {
			if(_hashSetFeaturesServed.Contains(programLinkPart.Feature)) {
				return true;
			}
			SystemCapabilities systemCapabilities=GetCapabilities();
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				|| !ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,programLinkPart.Feature)
				|| !ApiRouting.IsServed(systemCapabilities,programLinkPart.OperationIds))
			{
				return false;
			}
			_hashSetFeaturesServed.Add(programLinkPart.Feature);
			return true;
		}

		///<summary>Throws ProgramLinkNotServedException unless IsServed.</summary>
		public void CheckServed(ProgramLinkPart programLinkPart) {
			if(!IsServed(programLinkPart)) {
				throw new ProgramLinkNotServedException(GetMessageNotServed(programLinkPart));
			}
		}

		private SystemCapabilities GetCapabilities() {
			if(_systemCapabilities!=null) {
				return _systemCapabilities;
			}
			ApiSession apiSession=_funcSession();
			_systemCapabilities=_funcCapabilities()??apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			return _systemCapabilities;
		}

		private T Send<T>(ApiCall apiCall) where T:class {
			return _funcSession().Send<T>(apiCall).Value!;
		}

		private static Dictionary<string,long> Path(string name,long value) {
			return new Dictionary<string,long> { { name,value } };
		}

		#region Program links
		///<summary>The program link as the API serves it: enabled, usable, its problems, which credentials are set, its tests, the last error.</summary>
		public SystemProgramLink GetLink(ProgramLinkPart programLinkPart,long programNum) {
			CheckServed(programLinkPart);
			return Send<SystemProgramLink>(new ApiCall(ApiOperations.GetSystemProgramLink) { PathValues=Path("ProgramNum",programNum) });
		}

		///<summary>Sends credentials for a clinic (0: the practice's, or Headquarters'): each name with its value, null clearing it. The values are
		///never kept or logged by the program. Returns the program link as it is after.</summary>
		public SystemProgramLink SetCredentials(ProgramLinkPart programLinkPart,long programNum,long clinicNum,IReadOnlyDictionary<string,string?> dictValues) {
			CheckServed(programLinkPart);
			if(dictValues.Count==0) {
				throw new ArgumentException("No credential to send.",nameof(dictValues));
			}
			SystemProgramLinkCredentialsSet systemProgramLinkCredentialsSet=new SystemProgramLinkCredentialsSet {
				ClinicNum=clinicNum,
				Values=JsonSerializer.SerializeToElement(dictValues),
			};
			return Send<SystemProgramLink>(new ApiCall(ApiOperations.SetSystemProgramLinkCredentials) {
				PathValues=Path("ProgramNum",programNum),Body=systemProgramLinkCredentialsSet });
		}

		///<summary>Tests the program link for a clinic: with dictValues (typed and not saved yet) or, null, the stored credentials.</summary>
		public SystemProgramLinkTest Test(ProgramLinkPart programLinkPart,long programNum,long clinicNum,IReadOnlyDictionary<string,string>? dictValues=null) {
			CheckServed(programLinkPart);
			SystemProgramLinkTestRequest systemProgramLinkTestRequest=new SystemProgramLinkTestRequest { ClinicNum=clinicNum };
			if(dictValues!=null && dictValues.Count>0) {
				systemProgramLinkTestRequest.Values=JsonSerializer.SerializeToElement(dictValues);
			}
			return Send<SystemProgramLinkTest>(new ApiCall(ApiOperations.TestSystemProgramLink) {
				PathValues=Path("ProgramNum",programNum),Body=systemProgramLinkTestRequest });
		}
		#endregion Program links

		#region CareCredit
		///<summary>Asks the API for a CareCredit hosted page: it checks the program link, the merchant number and the location, records the row and
		///returns the page's address, which the program opens. The request's Source goes only to an API that lists it (an older one refuses it).</summary>
		public SystemCareCreditPage OpenCareCreditPage(SystemCareCreditPageRequest systemCareCreditPageRequest) {
			CheckServed(PartCareCredit);
			if(systemCareCreditPageRequest.Source!=null
				&& !ApiRouting.IsFeatureServed(GetCapabilities(),CareCreditPageSource.ResourcePath,CareCreditPageSource.Feature))
			{
				systemCareCreditPageRequest.Source=null;
			}
			return Send<SystemCareCreditPage>(new ApiCall(ApiOperations.OpenCareCreditPage) { Body=systemCareCreditPageRequest });
		}

		public SystemCareCreditResponse GetCareCreditResponse(long careCreditWebResponseNum) {
			CheckServed(PartCareCredit);
			return Send<SystemCareCreditResponse>(new ApiCall(ApiOperations.GetCareCreditResponse) {
				PathValues=Path("CareCreditWebResponseNum",careCreditWebResponseNum) });
		}

		///<summary>Asks CareCredit for the row's result now. isApplyingResults: the API also applies it (the patient's fields, the payment for a
		///purchase finished in the page), as the background job does; false only records the status, for the payment window, which saves its own
		///payment.</summary>
		public SystemCareCreditResponse PullbackCareCreditResponse(long careCreditWebResponseNum,bool isApplyingResults) {
			CheckServed(PartCareCredit);
			return Send<SystemCareCreditResponse>(new ApiCall(ApiOperations.PullbackCareCreditResponse) {
				PathValues=Path("CareCreditWebResponseNum",careCreditWebResponseNum),
				Body=new PullbackCareCreditResponseRequest { ApplyResults=isApplyingResults } });
		}

		///<summary>Unlinks the row from the payment window's payment (the purchase did not finish).</summary>
		public SystemCareCreditResponse ClearCareCreditResponsePayment(long careCreditWebResponseNum) {
			CheckServed(PartCareCredit);
			return Send<SystemCareCreditResponse>(new ApiCall(ApiOperations.ClearCareCreditResponsePayment) {
				PathValues=Path("CareCreditWebResponseNum",careCreditWebResponseNum) });
		}

		public SystemCareCreditResponseChanges AcknowledgeCareCreditErrors(IReadOnlyCollection<long> listCareCreditWebResponseNums) {
			CheckServed(PartCareCredit);
			return Send<SystemCareCreditResponseChanges>(new ApiCall(ApiOperations.AcknowledgeCareCreditErrors) {
				Body=new SystemCareCreditResponseNums { CareCreditWebResponseNums=listCareCreditWebResponseNums.ToList() } });
		}

		public SystemCareCreditResponseChanges ReprocessCareCreditBatches(IReadOnlyCollection<long> listCareCreditWebResponseNums) {
			CheckServed(PartCareCredit);
			return Send<SystemCareCreditResponseChanges>(new ApiCall(ApiOperations.ReprocessCareCreditBatches) {
				Body=new SystemCareCreditResponseNums { CareCreditWebResponseNums=listCareCreditWebResponseNums.ToList() } });
		}
		#endregion CareCredit

		#region PaySimple
		///<summary>Starts the ACH status check of every tracked payment now (the PaySimpleAchStatus job, even when its hourly check is off).</summary>
		public SystemProgramLinkRunStarted CheckPaySimpleAchPayments() {
			CheckServed(PartPaySimpleAchStatus);
			return Send<SystemProgramLinkRunStarted>(new ApiCall(ApiOperations.CheckPaySimpleAchPayments));
		}

		///<summary>Checks one payment's ACH status now; only its status and one note line can change.</summary>
		public SystemPaySimpleAchCheck CheckPaySimpleAchPayment(long payNum) {
			CheckServed(PartPaySimpleAchStatus);
			return Send<SystemPaySimpleAchCheck>(new ApiCall(ApiOperations.CheckPaySimpleAchPayment) { PathValues=Path("PayNum",payNum) });
		}

		///<summary>The run checkPaySimpleAchPayments started, read until it ends or timeSpanWait passes (null then), and its items. actionSleep waits
		///between reads (a test passes one that does not wait).</summary>
		public AchRunOutcome? WaitForAchRun(long runNum,TimeSpan timeSpanWait,Action<TimeSpan> actionSleep) {
			ApiWorkflowRuns apiWorkflowRuns=new ApiWorkflowRuns(_funcSession);
			DateTime dateTimeEnd=DateTime.UtcNow+timeSpanWait;
			while(true) {
				WorkflowRun workflowRun=apiWorkflowRuns.GetRun(runNum);
				if(ProgramLinkRules.IsRunEnded(workflowRun.State)) {
					return new AchRunOutcome(workflowRun,apiWorkflowRuns.ListItems(runNum));
				}
				if(DateTime.UtcNow>=dateTimeEnd) {
					return null;
				}
				actionSleep(TimeSpan.FromSeconds(2));
			}
		}

		public List<SystemPaySimpleWebhook> ListPaySimpleWebhooks(long clinicNum) {
			CheckServed(PartPaySimple);
			return Send<SystemPaySimpleWebhookList>(new ApiCall(ApiOperations.ListPaySimpleWebhooks) {
				Query=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("ClinicNum",clinicNum.ToString(CultureInfo.InvariantCulture)) }
			}).Items;
		}

		public void DeletePaySimpleWebhook(long clinicNum,string id) {
			CheckServed(PartPaySimple);
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeletePaySimpleWebhook) { Body=new SystemPaySimpleWebhookDelete { ClinicNum=clinicNum,Id=id } });
		}
		#endregion PaySimple

		#region Transworld
		///<summary>Places the guarantors' accounts with Transworld (a reinstatement for one suspended less than 50 days ago), one file per clinic. When some may have been placed already, nothing is
		///sent and the refusal asks (ProgramLinkRules.GetSentBefore); isSentBeforeConfirmed: the user said yes to that, and all are sent.</summary>
		public SystemTransworldSendResult SendTransworldPlacements(IReadOnlyCollection<long> listPatNums,string serviceType,bool isSentBeforeConfirmed=false) {
			CheckServed(PartTransworld);
			return Rows.KeptCreates.Send<SystemTransworldSendResult>(_funcSession(),new object(),new ApiCall(ApiOperations.SendTransworldPlacements) {
				Body=new SystemTransworldPlacementRequest { PatNums=listPatNums.ToList(),ServiceType=serviceType,
					Confirm=isSentBeforeConfirmed ? new List<string> { ProgramLinkRules.ReasonSentBefore } : null } }).Value!;
		}

		///<summary>Suspends (SS) or cancels (CN) placed accounts. newBillingType: the families' billing type after (A/R Manager); source: ArManager or
		///AccountModule (which takes the paid-in-full billing type).</summary>
		public SystemTransworldSendResult UpdateTransworldAccountStatus(IReadOnlyCollection<long> listPatNums,string transType,long? newBillingType,
			string source)
		{
			CheckServed(PartTransworld);
			return Rows.KeptCreates.Send<SystemTransworldSendResult>(_funcSession(),new object(),new ApiCall(ApiOperations.UpdateTransworldAccountStatus) {
				Body=new SystemTransworldStatusRequest { PatNums=listPatNums.ToList(),TransType=transType,NewBillingType=newBillingType,Source=source } }).Value!;
		}
		#endregion Transworld
	}

	///<summary>The ACH run's end: the run and its items (the summary item says what was checked).</summary>
	public sealed class AchRunOutcome {
		public WorkflowRun Run { get; }
		public List<WorkflowRunItem> Items { get; }

		public AchRunOutcome(WorkflowRun workflowRun,List<WorkflowRunItem> listWorkflowRunItems) {
			Run=workflowRun;
			Items=listWorkflowRunItems;
		}
	}

	///<summary>The two workflow reads the ACH check needs (getWorkflowRun, listWorkflowRunItems), without the workflow window's client.</summary>
	internal sealed class ApiWorkflowRuns {
		private const int ItemsMax=500;
		private const int PageSize=100;
		private readonly Func<ApiSession> _funcSession;

		public ApiWorkflowRuns(Func<ApiSession> funcSession) {
			_funcSession=funcSession;
		}

		public WorkflowRun GetRun(long runNum) {
			return _funcSession().Send<WorkflowRun>(new ApiCall(ApiOperations.GetWorkflowRun) {
				PathValues=new Dictionary<string,long> { { "RunNum",runNum } } }).Value!;
		}

		///<summary>The run's items, page by page (Limit and Offset, as the workflow window reads them), at most ItemsMax.</summary>
		public List<WorkflowRunItem> ListItems(long runNum) {
			List<WorkflowRunItem> listWorkflowRunItems=new List<WorkflowRunItem>();
			while(listWorkflowRunItems.Count<ItemsMax) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("Limit",PageSize.ToString(CultureInfo.InvariantCulture)) };
				if(listWorkflowRunItems.Count>0) {
					listQuery.Add(new KeyValuePair<string,string>("Offset",listWorkflowRunItems.Count.ToString(CultureInfo.InvariantCulture)));
				}
				WorkflowRunItemList workflowRunItemList=_funcSession().Send<WorkflowRunItemList>(new ApiCall(ApiOperations.ListWorkflowRunItems) {
					PathValues=new Dictionary<string,long> { { "RunNum",runNum } },Query=listQuery }).Value!;
				listWorkflowRunItems.AddRange(workflowRunItemList.Items);
				if(workflowRunItemList.Next==null || workflowRunItemList.Items.Count==0) {
					break;
				}
			}
			return listWorkflowRunItems;
		}
	}

	///<summary>The API does not list the program link's feature: the program refuses the action (GetMessageNotServed).</summary>
	public sealed class ProgramLinkNotServedException:Exception {
		public ProgramLinkNotServedException(string message):base(message) {
		}
	}
}
