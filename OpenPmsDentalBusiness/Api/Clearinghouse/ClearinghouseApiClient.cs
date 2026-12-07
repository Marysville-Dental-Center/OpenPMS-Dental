// Claims, reports and eligibility through the OpenPMS API: the clearinghouse operations the program calls, X12 at the boundary. Package CH-API
// (docs/specs/clearinghouse-openpms-api.md, section 2). The X12 is patient data: it is never logged, only operation names, numbers and statuses.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Clearinghouse {
	///<summary>The clearinghouse operations through one session (funcSession: ApiConnection.GetSession in the program, a test's session in the tests).
	///Synchronous: callers run it off the UI thread. Throws ApiException (its kinds) for a refusal or the API down, and ClearinghouseApiNotServedException
	///when the API does not offer the clearinghouse.</summary>
	public sealed class ClearinghouseApiClient {
		///<summary>The wait the program asks for an eligibility answer (Prefer: wait=), the most the API waits (specification, requestClearinghouseEligibility).
		///</summary>
		public const int EligibilityWaitSeconds=120;
		///<summary>The page size of the report list, and the most reports one Get Reports picks up (the rest come at the next).</summary>
		public const int ReportPageSize=100;
		public const int MaxReportsPerRun=2000;
		public const string MessageNotServed="The OpenPMS API does not offer the clearinghouse (claims, reports and eligibility) that this version of Open PMS "
			+"uses. Check the OpenPMS API connection in the connection settings tool.";
		///<summary>Every operation the clearinghouse connection calls; the server must list them all (ApiRouting.IsServed).</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] {
			ApiOperations.SubmitClearinghouseBatch.OperationId,ApiOperations.ListClearinghouseReports.OperationId,
			ApiOperations.GetClearinghouseReportX12.OperationId,ApiOperations.AcknowledgeClearinghouseReport.OperationId,
			ApiOperations.RequestClearinghouseEligibility.OperationId,ApiOperations.GetClearinghouseEligibilityX12.OperationId });

		private readonly Func<ApiSession> _funcSession;
		private bool _isServedChecked;

		public ClearinghouseApiClient(Func<ApiSession> funcSession) {
			_funcSession=funcSession;
		}

		///<summary>Reads the capabilities once per client and throws ClearinghouseApiNotServedException unless the server offers every operation.</summary>
		public void CheckServed() {
			if(_isServedChecked) {
				return;
			}
			SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) || !ApiRouting.IsServed(systemCapabilities,OperationIds)) {
				throw new ClearinghouseApiNotServedException(MessageNotServed);
			}
			_isServedChecked=true;
		}

		///<summary>Sends an 837 batch (submitClearinghouseBatch) and returns its acknowledgement, a 999 or a TA1. idempotencyKey: one per batch, so a
		///retry replays the first answer instead of sending the claims twice.</summary>
		public string SubmitBatch(string x837,string idempotencyKey) {
			CheckServed();
			ApiCall apiCall=new ApiCall(ApiOperations.SubmitClearinghouseBatch) {
				X12Body=x837,
				IdempotencyKey=idempotencyKey,
				Timeout=TimeSpan.FromSeconds(120),
			};
			ApiX12Answer apiX12Answer=_funcSession().SendX12(apiCall);
			if(apiX12Answer.X12==null) {
				throw new ApiException(apiCall.Operation.OperationId,apiX12Answer.Status,"invalid_answer","","The OpenPMS API's answer to the claim batch has no "
					+"acknowledgement (999 or TA1).");
			}
			return apiX12Answer.X12;
		}

		///<summary>The reports not yet acknowledged, oldest first (listClearinghouseReports), at most MaxReportsPerRun.</summary>
		public List<ClearinghouseReport> ListReports() {
			CheckServed();
			List<ClearinghouseReport> listReports=new List<ClearinghouseReport>();
			for(int offset=0;offset<MaxReportsPerRun;offset+=ReportPageSize) {
				ApiCall apiCall=new ApiCall(ApiOperations.ListClearinghouseReports) {
					Query=new List<KeyValuePair<string,string>> {
						new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
						new KeyValuePair<string,string>("Limit",ReportPageSize.ToString(CultureInfo.InvariantCulture)),
					},
				};
				ClearinghouseReportList clearinghouseReportList=_funcSession().Send<ClearinghouseReportList>(apiCall).Value!;
				listReports.AddRange(clearinghouseReportList.Items);
				if(clearinghouseReportList.Items.Count<ReportPageSize || string.IsNullOrEmpty(clearinghouseReportList.Next)) {
					break;
				}
			}
			return listReports.Take(MaxReportsPerRun).ToList();
		}

		///<summary>A report as raw X12 (getClearinghouseReportX12). Fetching does not acknowledge it.</summary>
		public string GetReportX12(long reportNum) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetClearinghouseReportX12) {
				PathValues=new Dictionary<string,long> { { "ReportNum",reportNum } },
			};
			ApiX12Answer apiX12Answer=_funcSession().SendX12(apiCall);
			if(apiX12Answer.X12==null) {
				throw new ApiException(apiCall.Operation.OperationId,apiX12Answer.Status,"invalid_answer","","The OpenPMS API's report "+reportNum
					.ToString(CultureInfo.InvariantCulture)+" has no X12.");
			}
			return apiX12Answer.X12;
		}

		///<summary>Marks a report picked up once imported (acknowledgeClearinghouseReport), with the etrans that holds it (0: none).</summary>
		public void AcknowledgeReport(long reportNum,long etransNum) {
			ApiCall apiCall=new ApiCall(ApiOperations.AcknowledgeClearinghouseReport) {
				PathValues=new Dictionary<string,long> { { "ReportNum",reportNum } },
				Body=new AcknowledgeClearinghouseReportRequest { EtransNum=etransNum>0 ? etransNum : (long?)null },
			};
			_funcSession().Send<ClearinghouseReport>(apiCall);
		}

		///<summary>Sends a 270 (requestClearinghouseEligibility), waiting up to EligibilityWaitSeconds for the payer. The answer has the 271 (or a 999 or
		///TA1), or none with the inquiry's number when the payer is slow (a 202: ask GetEligibilityX12 after RetryAfterSeconds).</summary>
		public ApiX12Answer RequestEligibility(string x270) {
			CheckServed();
			ApiCall apiCall=new ApiCall(ApiOperations.RequestClearinghouseEligibility) {
				X12Body=x270,
				Prefer="wait="+EligibilityWaitSeconds.ToString(CultureInfo.InvariantCulture),
				Timeout=TimeSpan.FromSeconds(EligibilityWaitSeconds+30),
			};
			ApiX12Answer apiX12Answer=_funcSession().SendX12(apiCall);
			if(apiX12Answer.X12==null && GetInquiryNum(apiX12Answer)==null) {
				throw new ApiException(apiCall.Operation.OperationId,apiX12Answer.Status,"invalid_answer","","The OpenPMS API's answer to the eligibility "
					+"request has neither the 271 nor the inquiry to ask again.");
			}
			return apiX12Answer;
		}

		///<summary>An inquiry's 271 (getClearinghouseEligibilityX12): X12 null while it is pending (a 202 with RetryAfterSeconds). isRequest: the 270 as it
		///was sent instead (Request=true).</summary>
		public ApiX12Answer GetEligibilityX12(long inquiryNum,bool isRequest=false) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetClearinghouseEligibilityX12) {
				PathValues=new Dictionary<string,long> { { "InquiryNum",inquiryNum } },
			};
			if(isRequest) {
				apiCall.Query=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("Request","true") };
			}
			return _funcSession().SendX12(apiCall);
		}

		///<summary>The inquiry an eligibility answer names: its Openpms-Inquiry header, else the number at the end of Location
		///(/clearinghouse/eligibility/{InquiryNum}); null when neither has one.</summary>
		public static long? GetInquiryNum(ApiX12Answer apiX12Answer) {
			if(apiX12Answer.InquiryNum!=null) {
				return apiX12Answer.InquiryNum;
			}
			string location=apiX12Answer.Location.TrimEnd('/');
			int indexSlash=location.LastIndexOf('/');
			if(indexSlash>=0 && location.Substring(0,indexSlash).EndsWith("/clearinghouse/eligibility",StringComparison.Ordinal)
				&& long.TryParse(location.Substring(indexSlash+1),NumberStyles.None,CultureInfo.InvariantCulture,out long inquiryNum) && inquiryNum>0)
			{
				return inquiryNum;
			}
			return null;
		}
	}

	///<summary>The API does not offer the clearinghouse operations this build calls (ClearinghouseApiClient.CheckServed).</summary>
	public sealed class ClearinghouseApiNotServedException:Exception {
		public ClearinghouseApiNotServedException(string message):base(message) {
		}
	}
}
