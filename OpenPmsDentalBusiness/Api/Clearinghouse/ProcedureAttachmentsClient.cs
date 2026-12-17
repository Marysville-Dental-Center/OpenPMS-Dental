// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): a procedure's attachments and narrative as the OpenPMS API keeps them (the
// feature ProcedureAttachments on /procedurelogs; OpenPMS-Dental-API adece29): what the payers need for its code, the images and the narrative
// chosen, and whether its provider completed them (getProcedureAttachments, putProcedureAttachments, completeProcedureAttachments). Synchronous:
// callers run it off the UI thread. The narrative is the provider's words: it is never logged; the log gets operation names, numbers and codes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Clearinghouse {
	///<summary>A procedure's attachments as read or written, with the ETag the next write sends as If-Match.</summary>
	public sealed class ProcedureAttachmentsRead {
		public ProcedureAttachments Value { get; }
		public string ETag { get; }

		public ProcedureAttachmentsRead(ProcedureAttachments procedureAttachments,string eTag) {
			Value=procedureAttachments;
			ETag=eTag;
		}
	}

	public sealed class ProcedureAttachmentsClient {
		///<summary>The resource and the feature the capabilities list when the API keeps procedures' attachments.</summary>
		public const string ResourcePath="/procedurelogs";
		public const string Feature="ProcedureAttachments";
		///<summary>The states (ProcedureAttachments.State).</summary>
		public const string StateNotNeeded="NotNeeded";
		public const string StateNeeded="Needed";
		public const string StateDraft="Draft";
		public const string StateCompleted="Completed";
		///<summary>The refusals of completeProcedureAttachments the program tells apart.</summary>
		public const string CodeNotProcedureProvider="not_procedure_provider";
		public const string CodeAttachmentsMissing="attachments_missing";
		public const string CodeNotNeeded="not_needed";
		///<summary>The report type of the narrative (PWK01 03) in Requirements and Missing.</summary>
		public const string ReportTypeNarrative="03";
		///<summary>The three operations; the server must list them all, with the feature, for the program to use them.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] { ApiOperations.GetProcedureAttachments.OperationId,
			ApiOperations.PutProcedureAttachments.OperationId,ApiOperations.CompleteProcedureAttachments.OperationId });

		private readonly Func<ApiSession> _funcSession;

		///<summary>funcSession: ApiConnection.GetSession in the program, a test's session in the tests.</summary>
		public ProcedureAttachmentsClient(Func<ApiSession> funcSession) {
			_funcSession=funcSession;
		}

		///<summary>Whether the server keeps procedures' attachments: a supported API version, the feature ProcedureAttachments on /procedurelogs and
		///the three operations. False for null (the capabilities could not be read).</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,Feature) && ApiRouting.IsServed(systemCapabilities,OperationIds);
		}

		///<summary>Whether the state asks the provider for something: Needed (nothing chosen) or Draft (chosen, not completed).</summary>
		public static bool IsWaitingForProvider(string state) {
			return state==StateNeeded || state==StateDraft;
		}

		///<summary>The procedure's attachments (getProcedureAttachments) and their ETag.</summary>
		public ProcedureAttachmentsRead Get(long procNum) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetProcedureAttachments) {
				PathValues=new Dictionary<string,long> { { "ProcNum",procNum } },
			};
			ApiResponse<ProcedureAttachments> apiResponse=_funcSession().Send<ProcedureAttachments>(apiCall);
			return new ProcedureAttachmentsRead(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>Saves the choice as a draft (putProcedureAttachments, If-Match eTag): the images (the patient's DocNums) and the narrative (blank
		///sent as null: none). A draft releases nothing; saving after a completion reopens it.</summary>
		public ProcedureAttachmentsRead Save(long procNum,IEnumerable<long> docNums,string? narrative,string eTag) {
			string narrativeTrimmed=(narrative??"").Trim();
			ApiCall apiCall=new ApiCall(ApiOperations.PutProcedureAttachments) {
				PathValues=new Dictionary<string,long> { { "ProcNum",procNum } },
				IfMatch=eTag,
				Body=new PutProcedureAttachmentsRequest {
					DocNums=docNums.Distinct().ToList(),
					Narrative=narrativeTrimmed=="" ? null : narrative,
				},
				NullFields=narrativeTrimmed=="" ? new[] { "Narrative" } : null,
			};
			ApiResponse<ProcedureAttachments> apiResponse=_funcSession().Send<ProcedureAttachments>(apiCall);
			return new ProcedureAttachmentsRead(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>Completes them as the procedure's provider (completeProcedureAttachments, If-Match eTag). idempotencyKey: one per attempt, so a retry
		///after a dropped answer replays the first. Refused 403 not_procedure_provider for anyone else, 409 attachments_missing or not_needed.</summary>
		public ProcedureAttachmentsRead Complete(long procNum,string eTag,string idempotencyKey) {
			ApiCall apiCall=new ApiCall(ApiOperations.CompleteProcedureAttachments) {
				PathValues=new Dictionary<string,long> { { "ProcNum",procNum } },
				IfMatch=eTag,
				IdempotencyKey=idempotencyKey,
			};
			ApiResponse<ProcedureAttachments> apiResponse=_funcSession().Send<ProcedureAttachments>(apiCall);
			return new ProcedureAttachmentsRead(apiResponse.Value!,apiResponse.ETag);
		}
	}
}
