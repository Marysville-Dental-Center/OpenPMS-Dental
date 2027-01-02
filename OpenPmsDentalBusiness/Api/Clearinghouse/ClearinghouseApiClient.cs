// Claims, reports and eligibility through the OpenPMS API: the clearinghouse operations the program calls, X12 at the boundary. Package CH-API
// (docs/specs/clearinghouse-openpms-api.md, section 2); held claims and the payers' ElectronicClaims, package HELD-CLAIMS (docs/specs/held-claims.md); the
// mailings to print, package CH-MAIL (docs/specs/clearinghouse-followups.md, section 4). The X12 and the mailings' PDFs are patient data: they are never
// logged, only operation names, numbers and statuses.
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
		///<summary>HELD-CLAIMS (docs/specs/held-claims.md): what Held Claims and Clearinghouse Payers call, each window's own set.</summary>
		public static IReadOnlyList<string> OperationIdsDeliveries { get; }=Array.AsReadOnly(new[] {
			ApiOperations.ListClearinghouseDeliveries.OperationId,ApiOperations.SendClearinghouseDelivery.OperationId });
		public static IReadOnlyList<string> OperationIdsPayers { get; }=Array.AsReadOnly(new[] {
			ApiOperations.ListClearinghousePayers.OperationId,ApiOperations.GetClearinghousePayer.OperationId,
			ApiOperations.UpdateClearinghousePayer.OperationId });
		public const string MessageNotServedDeliveries="The OpenPMS API does not offer the held claims that this version of Open PMS uses. Check the "
			+"OpenPMS API connection in the connection settings tool.";
		public const string MessageNotServedPayers="The OpenPMS API does not offer the clearinghouse payers that this version of Open PMS uses. Check "
			+"the OpenPMS API connection in the connection settings tool.";
		///<summary>CH-PAYERS (docs/specs/clearinghouse-followups.md, section 5): Add Payer's own operation, which an API may not serve while it serves
		///the rest of the payers.</summary>
		public static IReadOnlyList<string> OperationIdsPayerCreate { get; }=Array.AsReadOnly(new[] { ApiOperations.CreateClearinghousePayer.OperationId });
		public const string MessageNotServedPayerCreate="The OpenPMS API does not offer adding payers that this version of Open PMS uses.";
		///<summary>CH-MAIL (docs/specs/clearinghouse-followups.md, section 4): what Claims to Send's To mail calls.</summary>
		public static IReadOnlyList<string> OperationIdsMailings { get; }=Array.AsReadOnly(new[] {
			ApiOperations.ListClearinghouseMailings.OperationId,ApiOperations.PrintClearinghouseMailings.OperationId,
			ApiOperations.GetClearinghouseMailingDocument.OperationId,
			ApiOperations.MarkClearinghouseMailingPrinted.OperationId,ApiOperations.MarkClearinghouseMailingMailed.OperationId,
			ApiOperations.CancelClearinghouseMailing.OperationId });
		///<summary>CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9): the report types a payer requires for procedure codes, which Send
		///Claims' checks ask for (getClearinghousePayerAttachmentRequirements).</summary>
		public static IReadOnlyList<string> OperationIdsAttachmentRequirements { get; }=Array.AsReadOnly(new[] {
			ApiOperations.GetClearinghousePayerAttachmentRequirements.OperationId });
		public const string MessageNotServedAttachmentRequirements="The OpenPMS API does not offer the payers' attachment requirements.";
		public const string MessageNotServedMailings="The OpenPMS API does not offer the mailings to print that this version of Open PMS uses.";
		///<summary>CH-RETRY (docs/specs/clearinghouse-followups.md, section 10): what Claims to Send's Retry calls, its own set: an API may serve the
		///held claims and not yet the retry.</summary>
		public static IReadOnlyList<string> OperationIdsRetry { get; }=Array.AsReadOnly(new[] {
			ApiOperations.GetClearinghouseDelivery.OperationId,ApiOperations.RetryClearinghouseDelivery.OperationId });
		public const string MessageNotServedRetry="The OpenPMS API does not offer retrying a failed claim that this version of Open PMS uses.";
		///<summary>CH-INTERVENE (docs/specs/clearinghouse-followups.md, section 6): what Payer Site Needs a Person calls.</summary>
		public static IReadOnlyList<string> OperationIdsInterventions { get; }=Array.AsReadOnly(new[] {
			ApiOperations.GetClearinghouseIntervention.OperationId,ApiOperations.RespondClearinghouseIntervention.OperationId });
		public const string MessageNotServedInterventions="The OpenPMS API does not offer the payer site requests that this version of Open PMS "
			+"answers.";
		///<summary>CH-INTERVENE: the list of interventions (listClearinghouseInterventions), its own set: no window needs it (an intervention is
		///opened from its alert).</summary>
		public static IReadOnlyList<string> OperationIdsInterventionsList { get; }=Array.AsReadOnly(new[] {
			ApiOperations.ListClearinghouseInterventions.OperationId });
		public const string StateInterventionOpen="Open";
		///<summary>CH-MAIL: the mailings' PDFs (printClearinghouseMailings, getClearinghouseMailingDocument).</summary>
		public const string MediaPdf="application/pdf";
		///<summary>CH-MAIL: where the labels go in a print (printClearinghouseMailings' Labels).</summary>
		public const string LabelsPacket="Packet";
		public const string LabelsSheet="Sheet";
		public const string LabelsNone="None";
		///<summary>CH-MAIL: the most mailings one print asks for (the API takes 500; the query stays short).</summary>
		public const int MaxMailingsPerPrint=100;
		///<summary>The most deliveries or payers one list reads (pages of ReportPageSize).</summary>
		public const int MaxListItems=2000;
		///<summary>The delivery states and channels the program asks for or sends (the specification's ClearinghouseDeliveryState, ClearinghouseChannel).
		///</summary>
		public const string StateHeld="Held";
		public const string StateFailed="Failed";
		public const string ChannelElectronic="Electronic";
		public const string ChannelMail="Mail";
		///<summary>F2b: the resource and the feature a server lists when its payers carry the values in use (AddressInUse, AddressCarrierNum,
		///TaxIdCarrierNum, AddressesDiffer, TaxIdsDiffer; OpenPMS-Dental-API 9b81d96).</summary>
		public const string ResourcePathPayers="/clearinghouse/payers";
		public const string FeatureCarrierValuesInUse="CarrierValuesInUse";
		public const string ChannelFax="Fax";
		///<summary>A payer channel's state when it can be used.</summary>
		public const string ChannelStateOk="Ok";
		public const string ElectronicClaimsHeld="Held";
		public const string ElectronicClaimsAutomatic="Automatic";

		///<summary>Every operation the clearinghouse connection calls; the server must list them all (ApiRouting.IsServed).</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] {
			ApiOperations.SubmitClearinghouseBatch.OperationId,ApiOperations.ListClearinghouseReports.OperationId,
			ApiOperations.GetClearinghouseReportX12.OperationId,ApiOperations.AcknowledgeClearinghouseReport.OperationId,
			ApiOperations.RequestClearinghouseEligibility.OperationId,ApiOperations.GetClearinghouseEligibilityX12.OperationId });

		private readonly Func<ApiSession> _funcSession;
		private bool _isServedChecked;
		///<summary>HELD-CLAIMS: the operation sets found served by this client.</summary>
		private readonly HashSet<string> _hashSetServed=new HashSet<string>(StringComparer.Ordinal);
		///<summary>F2b: whether the capabilities list FeatureCarrierValuesInUse; null until they are read.</summary>
		private bool? _isCarrierValuesInUseServed;
		private bool? _isEraPostingServed;
		private bool? _isReportImportServed;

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
		///retry replays the first answer instead of sending the claims twice. enumerableSendAnyway: the deliveries of a 409 may_be_with_payer whose claims a person decided to send again,
		///never set by software.</summary>
		public string SubmitBatch(string x837,string idempotencyKey,IEnumerable<long>? enumerableSendAnyway=null) {
			CheckServed();
			ApiCall apiCall=new ApiCall(ApiOperations.SubmitClearinghouseBatch) {
				X12Body=x837,
				IdempotencyKey=idempotencyKey,
				Timeout=TimeSpan.FromSeconds(120),
			};
			string sendAnyway=string.Join(",",(enumerableSendAnyway??Array.Empty<long>()).Select(x => x.ToString(CultureInfo.InvariantCulture)));
			if(sendAnyway!="") {
				apiCall.Query=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("SendAnyway",sendAnyway) };
			}
			ApiX12Answer apiX12Answer=_funcSession().SendX12(apiCall);
			if(apiX12Answer.X12==null) {
				throw new ApiException(apiCall.Operation.OperationId,apiX12Answer.Status,"invalid_answer","","The OpenPMS API's answer to the claim batch has no "
					+"acknowledgement (999 or TA1).");
			}
			return apiX12Answer.X12;
		}

		///<summary>LEGACY-SEND: the batch the API took in under the program's number (GS06) since dateTimeSince with this claim in it; null when it has none. The numbers begin again after 999, but not
		///within 14 days (409 batch_number_in_use).</summary>
		public ClearinghouseBatch? GetBatchTaken(int batchNum,long claimNum,DateTimeOffset dateTimeSince) {
			CheckServed(new[] { ApiOperations.ListClearinghouseBatches.OperationId },MessageNotServed);
			string groupControlNumber=batchNum.ToString(CultureInfo.InvariantCulture);
			ApiCall apiCall=new ApiCall(ApiOperations.ListClearinghouseBatches) {
				Query=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("GroupControlNumber",groupControlNumber),
					new KeyValuePair<string,string>("From",dateTimeSince.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)),
				},
			};
			return _funcSession().Send<ClearinghouseBatchList>(apiCall).Value!.Items.FirstOrDefault(x => x.GroupControlNumber==groupControlNumber && x.DateTimeReceived>=dateTimeSince
				&& x.Claims.Any(y => y.ClaimNum==claimNum));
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

		#region Deleted ERAs
		///<summary>ERA-AGAIN (docs/specs/deleted-era-again.md, section 2): where the server lists that a report says how many of its ERAs were deleted, and brings them back when it is asked. One for each of its two sources.</summary>
		public const string ResourcePathReports="/clearinghouse/reports";
		public const string ResourcePathConnectors="/clearinghouse/connectors";
		public const string FeatureImportAgain="ImportAgain";
		///<summary>The report waits already, or none of its ERAs is deleted any more.</summary>
		public const string CodeReportNotWaiting="report_not_waiting";
		///<summary>Tests only: a server that lists it for both, or for none.</summary>
		public static Func<bool>? FuncIsImportAgainServedOverride { get; set; }

		public static bool IsImportAgainServed(SystemCapabilities? systemCapabilities,string resourcePath) {
			return FuncIsImportAgainServedOverride?.Invoke()??(systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,resourcePath,FeatureImportAgain));
		}

		///<summary>For which of its two sources the server lists it now.</summary>
		public (bool isReports,bool isConnectors) GetImportAgainServed() {
			SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			return (IsImportAgainServed(systemCapabilities,ResourcePathReports),IsImportAgainServed(systemCapabilities,ResourcePathConnectors));
		}

		///<summary>The remittances of the server's own clearinghouse, available since then, of which an ERA was deleted. Only where GetImportAgainServed says so, as the three below.</summary>
		public List<ClearinghouseReport> ListReportsOfDeletedEras(DateTimeOffset dateTimeSince) {
			List<ClearinghouseReport> listReports=new List<ClearinghouseReport>();
			ClearinghouseReportList clearinghouseReportList;
			int offset=0;
			do {//to the end: what is left out could be the one that somebody looks for
				clearinghouseReportList=_funcSession().Send<ClearinghouseReportList>(new ApiCall(ApiOperations.ListClearinghouseReports) {
					Query=new List<KeyValuePair<string,string>> {
						new KeyValuePair<string,string>("State","Acknowledged"),
						new KeyValuePair<string,string>("Type","Remittance835"),
						new KeyValuePair<string,string>("From",dateTimeSince.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)),
						new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
						new KeyValuePair<string,string>("Limit",ReportPageSize.ToString(CultureInfo.InvariantCulture)),
					},
				}).Value!;
				listReports.AddRange(clearinghouseReportList.Items.Where(x => x.DeletedEras>0));
				offset+=ReportPageSize;
			} while(clearinghouseReportList.Items.Count>0 && !string.IsNullOrEmpty(clearinghouseReportList.Next));
			return listReports;
		}

		///<summary>The same of the clearinghouse connectors, imported within so many days.</summary>
		public List<ClearinghouseConnectorReport> ListConnectorReportsOfDeletedEras(int days) {
			ClearinghouseConnectorList clearinghouseConnectorList=_funcSession().Send<ClearinghouseConnectorList>(new ApiCall(ApiOperations.ListClearinghouseConnectors) {
				Query=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("ReportsOnly","true"),
					new KeyValuePair<string,string>("DecidedDays",days.ToString(CultureInfo.InvariantCulture)),
				},
			}).Value!;
			return clearinghouseConnectorList.Reports.FindAll(x => x.State=="Imported" && x.DeletedEras>0);
		}

		///<summary>The report waits again, and the server imports those of its ERAs that were deleted, by itself and at once. 409 CodeReportNotWaiting when none is deleted any more.</summary>
		public void ImportReportAgain(long reportNum,string idempotencyKey) {
			_funcSession().Send<ClearinghouseReport>(new ApiCall(ApiOperations.AcknowledgeClearinghouseReport) {
				PathValues=new Dictionary<string,long> { { "ReportNum",reportNum } },IdempotencyKey=idempotencyKey,
				Body=new AcknowledgeClearinghouseReportRequest { ImportAgain=true } });
		}

		///<summary>The same for a connector's report.</summary>
		public void ImportConnectorReportAgain(long reportNum,string idempotencyKey) {
			_funcSession().Send<ClearinghouseConnectorReport>(new ApiCall(ApiOperations.DecideClearinghouseConnectorReport) {
				PathValues=new Dictionary<string,long> { { "ReportNum",reportNum } },IdempotencyKey=idempotencyKey,
				Body=new ClearinghouseConnectorDecide { Decision="Import" } });
		}
		#endregion Deleted ERAs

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

		///<summary>HELD-CLAIMS: reads the capabilities once per set and throws ClearinghouseApiNotServedException with message unless the server offers
		///every operation of the set.</summary>
		public void CheckServed(IReadOnlyList<string> listOperationIds,string message) {
			string key=string.Join(",",listOperationIds);
			if(_hashSetServed.Contains(key)) {
				return;
			}
			SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			_isCarrierValuesInUseServed=ApiRouting.IsFeatureServed(systemCapabilities,ResourcePathPayers,FeatureCarrierValuesInUse);
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) || !ApiRouting.IsServed(systemCapabilities,listOperationIds)) {
				throw new ClearinghouseApiNotServedException(message);
			}
			_hashSetServed.Add(key);
		}

		///<summary>F2b: whether the server's payers carry the values in use (the capabilities list the feature CarrierValuesInUse for the payers'
		///resource, ResourcePathPayers); read with the capabilities, once per client.</summary>
		public bool IsCarrierValuesInUseServed() {
			if(_isCarrierValuesInUseServed==null) {
				SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
				_isCarrierValuesInUseServed=ApiRouting.IsFeatureServed(systemCapabilities,ResourcePathPayers,FeatureCarrierValuesInUse);
			}
			return _isCarrierValuesInUseServed.Value;
		}

		///<summary>OS-BILLING: whether the API imports and posts the ERAs (835s) itself (the feature EraPosting on /workflow/jobs): Get Reports then
		///leaves the Remittance835 reports to it. Read with the capabilities, once per client.</summary>
		public bool IsEraPostingServed() {
			if(_isEraPostingServed==null) {
				SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
				_isEraPostingServed=OpenPmsDentalBusiness.Api.Workflow.BillingChargesClient.IsEraPostingServed(systemCapabilities);
			}
			return _isEraPostingServed.Value;
		}

		///<summary>CH-AUTO (docs/specs/clearinghouse-automation-program.md, part A): whether the API imports this clearinghouse's reports but the ERAs
		///itself (the feature ReportImport on /workflow/jobs): Get Reports then leaves them to it. Read with the capabilities, once per client.</summary>
		public bool IsReportImportServed() {
			if(_isReportImportServed==null) {
				SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
				_isReportImportServed=OpenPmsDentalBusiness.Api.Workflow.BillingChargesClient.IsReportImportServed(systemCapabilities);
			}
			return _isReportImportServed.Value;
		}

		///<summary>CH-AUTO: whether the API imports every report of its clearinghouse itself, the ERAs (EraPosting) and the rest (ReportImport): Get
		///Reports then has nothing to pick up for it, and no report computer is needed for it.</summary>
		public bool IsEveryReportImportedByApi() {
			return IsReportImportServed() && IsEraPostingServed();
		}

		///<summary>HELD-CLAIMS: the deliveries whose overall state is state (StateHeld, StateFailed), newest first, page by page, at most MaxListItems.
		///</summary>
		public List<ClearinghouseDelivery> ListDeliveries(string state) {
			CheckServed(OperationIdsDeliveries,MessageNotServedDeliveries);
			List<ClearinghouseDelivery> listDeliveries=new List<ClearinghouseDelivery>();
			for(int offset=0;offset<MaxListItems;offset+=ReportPageSize) {
				ApiCall apiCall=new ApiCall(ApiOperations.ListClearinghouseDeliveries) {
					Query=new List<KeyValuePair<string,string>> {
						new KeyValuePair<string,string>("State",state),
						new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
						new KeyValuePair<string,string>("Limit",ReportPageSize.ToString(CultureInfo.InvariantCulture)),
					},
				};
				ClearinghouseDeliveryList clearinghouseDeliveryList=_funcSession().Send<ClearinghouseDeliveryList>(apiCall).Value!;
				listDeliveries.AddRange(clearinghouseDeliveryList.Items);
				if(clearinghouseDeliveryList.Items.Count<ReportPageSize || string.IsNullOrEmpty(clearinghouseDeliveryList.Next)) {
					break;
				}
			}
			return listDeliveries.Take(MaxListItems).ToList();
		}

		///<summary>CH-DELIVERY (docs/specs/consistency-fixes.md, section 1): the claim's newest delivery, whatever its state (listClearinghouseDeliveries
		///with ClaimNum, newest first, Limit=1); null when the API has none for the claim.</summary>
		public ClearinghouseDelivery? GetNewestDelivery(long claimNum) {
			CheckServed(OperationIdsDeliveries,MessageNotServedDeliveries);
			ApiCall apiCall=new ApiCall(ApiOperations.ListClearinghouseDeliveries) {
				Query=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("ClaimNum",claimNum.ToString(CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Limit","1"),
				},
			};
			return _funcSession().Send<ClearinghouseDeliveryList>(apiCall).Value!.Items.FirstOrDefault();
		}

		///<summary>HELD-CLAIMS: sends a held delivery (sendClearinghouseDelivery), on its electronic channel (channel null: the body {}, no Channel) or by
		///mail (ChannelMail). idempotencyKey: one per delivery and channel, so a retry replays the first answer.</summary>
		public ClearinghouseDelivery SendDelivery(long deliveryNum,string? channel,string idempotencyKey) {
			CheckServed(OperationIdsDeliveries,MessageNotServedDeliveries);
			ApiCall apiCall=new ApiCall(ApiOperations.SendClearinghouseDelivery) {
				PathValues=new Dictionary<string,long> { { "DeliveryNum",deliveryNum } },
				IdempotencyKey=idempotencyKey,
				Body=new SendClearinghouseDeliveryRequest { Channel=channel },//the operation's body is optional; the transport sends a typed one
			};
			return _funcSession().Send<ClearinghouseDelivery>(apiCall).Value!;
		}

		///<summary>CH-RETRY: one delivery, part by part (getClearinghouseDelivery), read before a retry so the question shows every part and the
		///current reason.</summary>
		public ClearinghouseDelivery GetDelivery(long deliveryNum) {
			CheckServed(OperationIdsRetry,MessageNotServedRetry);
			ApiCall apiCall=new ApiCall(ApiOperations.GetClearinghouseDelivery) {
				PathValues=new Dictionary<string,long> { { "DeliveryNum",deliveryNum } },
			};
			return _funcSession().Send<ClearinghouseDelivery>(apiCall).Value!;
		}

		///<summary>CH-RETRY: sends a delivery's failed parts again (retryClearinghouseDelivery), on their own channel (channel null: the body {}, no
		///Channel) or on channel (ChannelMail, ChannelFax). idempotencyKey: one per delivery, channel and the failed part's attempts, so a dropped
		///connection replays the first answer and a later failure can be retried again. 409: nothing failed any more; 422: the channel not offered.
		///</summary>
		public ClearinghouseDelivery RetryDelivery(long deliveryNum,string? channel,string idempotencyKey) {
			CheckServed(OperationIdsRetry,MessageNotServedRetry);
			ApiCall apiCall=new ApiCall(ApiOperations.RetryClearinghouseDelivery) {
				PathValues=new Dictionary<string,long> { { "DeliveryNum",deliveryNum } },
				IdempotencyKey=idempotencyKey,
				Body=new RetryClearinghouseDeliveryRequest { Channel=channel },//the operation's body is optional; the transport sends a typed one
			};
			return _funcSession().Send<ClearinghouseDelivery>(apiCall).Value!;
		}

		///<summary>HELD-CLAIMS: the payers the API reaches, page by page, at most MaxListItems.</summary>
		public List<ClearinghousePayer> ListPayers() {
			return ListPayers(null,null);
		}

		///<summary>PAYERS-ONE (docs/specs/consistency-fixes.md, section 5): the payers whose name holds q (Q, at most 100 characters) and that hold
		///payerId (PayerId, at most 20); null for either: no filter. Page by page, at most MaxListItems.</summary>
		public List<ClearinghousePayer> ListPayers(string? q,string? payerId) {
			CheckServed(OperationIdsPayers,MessageNotServedPayers);
			List<ClearinghousePayer> listPayers=new List<ClearinghousePayer>();
			for(int offset=0;offset<MaxListItems;offset+=ReportPageSize) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Limit",ReportPageSize.ToString(CultureInfo.InvariantCulture)),
				};
				if(!string.IsNullOrEmpty(q)) {
					listQuery.Add(new KeyValuePair<string,string>("Q",q!));
				}
				if(!string.IsNullOrEmpty(payerId)) {
					listQuery.Add(new KeyValuePair<string,string>("PayerId",payerId!));
				}
				ApiCall apiCall=new ApiCall(ApiOperations.ListClearinghousePayers) { Query=listQuery };
				ClearinghousePayerList clearinghousePayerList=_funcSession().Send<ClearinghousePayerList>(apiCall).Value!;
				listPayers.AddRange(clearinghousePayerList.Items);
				if(clearinghousePayerList.Items.Count<ReportPageSize || string.IsNullOrEmpty(clearinghousePayerList.Next)) {
					break;
				}
			}
			return listPayers.Take(MaxListItems).ToList();
		}

		///<summary>CH-ATTACH: for each procedure code, the report types the payer requires and recommends (getClearinghousePayerAttachmentRequirements):
		///one item per code asked, in the order asked; a code with no rule has empty lists. listProcCodes: at least one, none blank.</summary>
		public List<GetClearinghousePayerAttachmentRequirementsResponseItemsItem> GetAttachmentRequirements(long payerNum,IReadOnlyCollection<string> listProcCodes) {
			CheckServed(OperationIdsAttachmentRequirements,MessageNotServedAttachmentRequirements);
			ApiCall apiCall=new ApiCall(ApiOperations.GetClearinghousePayerAttachmentRequirements) {
				PathValues=new Dictionary<string,long> { { "PayerNum",payerNum } },
				Query=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("ProcCodes",string.Join(",",listProcCodes)) },
			};
			return _funcSession().Send<GetClearinghousePayerAttachmentRequirementsResponse>(apiCall).Value!.Items;
		}

		///<summary>CH-PAYERCARRIER (docs/specs/consistency-fixes.md, section 2): the payers that serve a carrier (CarrierNum), one page; a carrier
		///belongs to one payer at most.</summary>
		public List<ClearinghousePayer> ListPayersForCarrier(long carrierNum) {
			CheckServed(OperationIdsPayers,MessageNotServedPayers);
			ApiCall apiCall=new ApiCall(ApiOperations.ListClearinghousePayers) {
				Query=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("CarrierNum",carrierNum.ToString(CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Limit","10"),
				},
			};
			return _funcSession().Send<ClearinghousePayerList>(apiCall).Value!.Items;
		}

		///<summary>HELD-CLAIMS: one payer with its ETag (getClearinghousePayer).</summary>
		public ApiResponse<ClearinghousePayer> GetPayer(long payerNum) {
			CheckServed(OperationIdsPayers,MessageNotServedPayers);
			ApiCall apiCall=new ApiCall(ApiOperations.GetClearinghousePayer) {
				PathValues=new Dictionary<string,long> { { "PayerNum",payerNum } },
			};
			return _funcSession().Send<ClearinghousePayer>(apiCall);
		}

		///<summary>CH-PAYERS (replacing HELD-CLAIMS' UpdatePayerElectronicClaims): changes the fields set in changes and clears those named in
		///listNullFields (sent as null), nothing else of the payer (updateClearinghousePayer with If-Match). A 412 throws ApiException: someone changed
		///the payer since eTag was read.</summary>
		public ClearinghousePayer UpdatePayer(long payerNum,string eTag,ClearinghousePayerUpdate changes,IReadOnlyCollection<string>? listNullFields) {
			CheckServed(OperationIdsPayers,MessageNotServedPayers);
			ApiCall apiCall=new ApiCall(ApiOperations.UpdateClearinghousePayer) {
				PathValues=new Dictionary<string,long> { { "PayerNum",payerNum } },
				IfMatch=eTag,
				Body=changes,
				NullFields=listNullFields==null || listNullFields.Count==0 ? null : listNullFields,
			};
			return _funcSession().Send<ClearinghousePayer>(apiCall).Value!;
		}

		///<summary>CH-PAYERS: adds a payer the practice reaches by fax or mail (createClearinghousePayer). idempotencyKey: one per Add Payer window, so a
		///second send after a dropped connection replays the first answer.</summary>
		public ClearinghousePayer CreatePayer(ClearinghousePayerCreate clearinghousePayerCreate,string idempotencyKey) {
			CheckServed(OperationIdsPayerCreate,MessageNotServedPayerCreate);
			ApiCall apiCall=new ApiCall(ApiOperations.CreateClearinghousePayer) {
				IdempotencyKey=idempotencyKey,
				Body=clearinghousePayerCreate,
			};
			return _funcSession().Send<ClearinghousePayer>(apiCall).Value!;
		}

		///<summary>CH-MAIL: the mailings waiting to be printed or mailed (no State), oldest first, page by page, at most MaxListItems; clinicNum: only
		///that clinic's (null: all).</summary>
		public List<ClearinghouseMailing> ListMailings(long? clinicNum) {
			CheckServed(OperationIdsMailings,MessageNotServedMailings);
			List<ClearinghouseMailing> listMailings=new List<ClearinghouseMailing>();
			for(int offset=0;offset<MaxListItems;offset+=ReportPageSize) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
				if(clinicNum!=null && clinicNum>0) {
					listQuery.Add(new KeyValuePair<string,string>("ClinicNum",clinicNum.Value.ToString(CultureInfo.InvariantCulture)));
				}
				listQuery.Add(new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)));
				listQuery.Add(new KeyValuePair<string,string>("Limit",ReportPageSize.ToString(CultureInfo.InvariantCulture)));
				ApiCall apiCall=new ApiCall(ApiOperations.ListClearinghouseMailings) { Query=listQuery };
				ClearinghouseMailingList clearinghouseMailingList=_funcSession().Send<ClearinghouseMailingList>(apiCall).Value!;
				listMailings.AddRange(clearinghouseMailingList.Items);
				if(clearinghouseMailingList.Items.Count<ReportPageSize || string.IsNullOrEmpty(clearinghouseMailingList.Next)) {
					break;
				}
			}
			return listMailings.Take(MaxListItems).ToList();
		}

		///<summary>CH-MAIL: one PDF of the mailings (printClearinghouseMailings), each packet on new sheets, the labels as labels says (LabelsPacket,
		///LabelsSheet, LabelsNone). At least one and at most MaxMailingsPerPrint mailings. Fetching marks nothing printed. The PDF stays in memory.
		///</summary>
		public byte[] PrintMailings(IReadOnlyList<long> listMailingNums,string labels) {
			CheckServed(OperationIdsMailings,MessageNotServedMailings);
			if(listMailingNums.Count==0 || listMailingNums.Count>MaxMailingsPerPrint || listMailingNums.Any(x => x<=0)) {
				throw new ArgumentException("Between 1 and "+MaxMailingsPerPrint+" mailings are printed at once.",nameof(listMailingNums));
			}
			if(labels!=LabelsPacket && labels!=LabelsSheet && labels!=LabelsNone) {
				throw new ArgumentException("Labels is Packet, Sheet or None.",nameof(labels));
			}
			ApiCall apiCall=new ApiCall(ApiOperations.PrintClearinghouseMailings) {
				Query=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("MailingNums",string.Join(",",listMailingNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))),
					new KeyValuePair<string,string>("Labels",labels),
				},
				Timeout=TimeSpan.FromSeconds(120),
			};
			return ReadPdf(apiCall);
		}

		///<summary>CH-MAIL: one mailing's print-ready packet (getClearinghouseMailingDocument, Part Packet), in memory.</summary>
		public byte[] GetMailingDocument(long mailingNum) {
			CheckServed(OperationIdsMailings,MessageNotServedMailings);
			ApiCall apiCall=new ApiCall(ApiOperations.GetClearinghouseMailingDocument) {
				PathValues=new Dictionary<string,long> { { "MailingNum",mailingNum } },
				Query=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("Part","Packet") },
				Timeout=TimeSpan.FromSeconds(120),
			};
			return ReadPdf(apiCall);
		}

		///<summary>CH-MAIL: a PDF answer, refused as a whole unless it is one (application/pdf, starting with %PDF-).</summary>
		private byte[] ReadPdf(ApiCall apiCall) {
			ApiMedia apiMedia=_funcSession().SendForMedia(apiCall,new[] { MediaPdf });
			if(!IsPdf(apiMedia.Bytes)) {
				throw new ApiException(apiCall.Operation.OperationId,apiMedia.Status,"invalid_answer","","The OpenPMS API's answer to "
					+apiCall.Operation.OperationId+" is not a PDF.");
			}
			return apiMedia.Bytes;
		}

		///<summary>CH-MAIL: true when bytes start with a PDF header (%PDF-).</summary>
		public static bool IsPdf(byte[] bytes) {
			return bytes.Length>=5 && bytes[0]==(byte)'%' && bytes[1]==(byte)'P' && bytes[2]==(byte)'D' && bytes[3]==(byte)'F' && bytes[4]==(byte)'-';
		}

		///<summary>CH-MAIL: records that a mailing was printed (markClearinghouseMailingPrinted). idempotencyKey: one per mailing and action.</summary>
		public ClearinghouseMailing MarkMailingPrinted(long mailingNum,string idempotencyKey) {
			CheckServed(OperationIdsMailings,MessageNotServedMailings);
			ApiCall apiCall=new ApiCall(ApiOperations.MarkClearinghouseMailingPrinted) {
				PathValues=new Dictionary<string,long> { { "MailingNum",mailingNum } },
				IdempotencyKey=idempotencyKey,
			};
			return _funcSession().Send<ClearinghouseMailing>(apiCall).Value!;
		}

		///<summary>CH-MAIL: records that a mailing went in the mail on dateMailed, with its tracking number (null: none; at most 100 characters)
		///(markClearinghouseMailingMailed). A cancelled mailing is a 409.</summary>
		public ClearinghouseMailing MarkMailingMailed(long mailingNum,DateTime dateMailed,string? trackingNumber,string idempotencyKey) {
			CheckServed(OperationIdsMailings,MessageNotServedMailings);
			ApiCall apiCall=new ApiCall(ApiOperations.MarkClearinghouseMailingMailed) {
				PathValues=new Dictionary<string,long> { { "MailingNum",mailingNum } },
				IdempotencyKey=idempotencyKey,
				Body=new MarkClearinghouseMailingMailedRequest {
					DateMailed=DateOnly.FromDateTime(dateMailed),
					TrackingNumber=string.IsNullOrWhiteSpace(trackingNumber) ? null : trackingNumber!.Trim(),
				},
			};
			return _funcSession().Send<ClearinghouseMailing>(apiCall).Value!;
		}

		///<summary>CH-MAIL: cancels a mailing that will not be sent, with the reason (at most 255 characters) (cancelClearinghouseMailing). A mailed one
		///is a 409.</summary>
		public ClearinghouseMailing CancelMailing(long mailingNum,string reason,string idempotencyKey) {
			CheckServed(OperationIdsMailings,MessageNotServedMailings);
			ApiCall apiCall=new ApiCall(ApiOperations.CancelClearinghouseMailing) {
				PathValues=new Dictionary<string,long> { { "MailingNum",mailingNum } },
				IdempotencyKey=idempotencyKey,
				Body=new CancelClearinghouseMailingRequest { Reason=reason.Trim() },
			};
			return _funcSession().Send<ClearinghouseMailing>(apiCall).Value!;
		}

		///<summary>CH-INTERVENE: the interventions in state (Open, Answered, Done, Dismissed, Expired; "" for all), open ones first, page by page,
		///at most MaxListItems (listClearinghouseInterventions).</summary>
		public List<ClearinghouseIntervention> ListInterventions(string state) {
			CheckServed(OperationIdsInterventionsList,MessageNotServedInterventions);
			List<ClearinghouseIntervention> listInterventions=new List<ClearinghouseIntervention>();
			for(int offset=0;offset<MaxListItems;offset+=ReportPageSize) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
				if(state!="") {
					listQuery.Add(new KeyValuePair<string,string>("State",state));
				}
				listQuery.Add(new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)));
				listQuery.Add(new KeyValuePair<string,string>("Limit",ReportPageSize.ToString(CultureInfo.InvariantCulture)));
				ApiCall apiCall=new ApiCall(ApiOperations.ListClearinghouseInterventions) { Query=listQuery };
				ClearinghouseInterventionList clearinghouseInterventionList=_funcSession().Send<ClearinghouseInterventionList>(apiCall).Value!;
				listInterventions.AddRange(clearinghouseInterventionList.Items);
				if(clearinghouseInterventionList.Items.Count<ReportPageSize || string.IsNullOrEmpty(clearinghouseInterventionList.Next)) {
					break;
				}
			}
			return listInterventions.Take(MaxListItems).ToList();
		}

		///<summary>CH-INTERVENE: one intervention, a request for a person to act on a payer's site (getClearinghouseIntervention).</summary>
		public ClearinghouseIntervention GetIntervention(long interventionNum) {
			CheckServed(OperationIdsInterventions,MessageNotServedInterventions);
			ApiCall apiCall=new ApiCall(ApiOperations.GetClearinghouseIntervention) {
				PathValues=new Dictionary<string,long> { { "InterventionNum",interventionNum } },
			};
			return _funcSession().Send<ClearinghouseIntervention>(apiCall).Value!;
		}

		///<summary>CH-INTERVENE: answers an intervention with exactly one of Response (the code, passed on once and never stored), Done and Dismiss
		///(respondClearinghouseIntervention). idempotencyKey: one per intervention. 409 when it is no longer waiting; 503 when the site worker cannot
		///be reached (the intervention stays open).</summary>
		public ClearinghouseIntervention RespondIntervention(long interventionNum,RespondClearinghouseInterventionRequest request,string idempotencyKey) {
			CheckServed(OperationIdsInterventions,MessageNotServedInterventions);
			ApiCall apiCall=new ApiCall(ApiOperations.RespondClearinghouseIntervention) {
				PathValues=new Dictionary<string,long> { { "InterventionNum",interventionNum } },
				IdempotencyKey=idempotencyKey,
				Body=request,
			};
			return _funcSession().Send<ClearinghouseIntervention>(apiCall).Value!;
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
