// API-ROWS (docs/specs/api-rows.md, section 3, "Retries"): the Idempotency-Key of a save whose answer never came, kept for the same save sent again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>A save as it was sent: its Idempotency-Key, what the program was saving (Signature), and the request with the answers to the API's questions
	///(Confirm, the reasons with commas), for a save that must be repeated word for word. Immutable.</summary>
	public sealed class ApiKeptSave {
		public string IdempotencyKey { get; }
		public string Signature { get; }
		public string ETag { get; }
		public JsonObject Body { get; }
		public string Confirm { get; }

		///<summary>idempotencyKey: null for a save not sent before.</summary>
		public ApiKeptSave(string signature,string eTag,JsonObject body,string? idempotencyKey=null,string confirm="") {
			IdempotencyKey=idempotencyKey??Guid.NewGuid().ToString("N");
			Signature=signature;
			ETag=eTag;
			Body=ApiTexts.Clean(body);
			Confirm=confirm;
		}
	}

	///<summary>One session's saves that got no answer, by the row or list being saved (the object the window holds, not its content), and forgotten with
	///it. The API keeps a key 24 hours. Thread-safe.</summary>
	public sealed class ApiKeptSaves {
		private readonly ConditionalWeakTable<object,ApiKeptSave> _conditionalWeakTable=new ConditionalWeakTable<object,ApiKeptSave>();

		public ApiKeptSave? Get(object saved) {
			return _conditionalWeakTable.TryGetValue(saved,out ApiKeptSave? apiKeptSave) ? apiKeptSave : null;
		}

		public void Keep(object saved,ApiKeptSave apiKeptSave) {
			_conditionalWeakTable.AddOrUpdate(saved,apiKeptSave);
		}

		public void Forget(object saved) {
			_conditionalWeakTable.Remove(saved);
		}

		///<summary>Sends a save with its key (when the operation takes one), kept under saved until the caller has read the answer (Forget). A refusal did
		///nothing, so its key is forgotten; no answer, a server error, the first request still running, or a refusal before the API looked at the save keeps it.</summary>
		public static ApiResponse<T> Send<T>(ApiSession apiSession,object saved,ApiKeptSave apiKeptSave,ApiCall apiCall) where T:class {
			if(!apiCall.Operation.TakesIdempotencyKey) {
				return apiSession.Send<T>(apiCall);
			}
			apiCall.IdempotencyKey=apiKeptSave.IdempotencyKey;
			apiSession.KeptSaves.Keep(saved,apiKeptSave);
			try {
				return apiSession.Send<T>(apiCall);
			}
			catch(ApiException ex) when(ex.Status>=400 && ex.Status<500 && ex.Status!=401 && ex.Status!=408 && ex.Status!=429 && ex.Code!="idempotency_in_progress") {
				apiSession.KeptSaves.Forget(saved);
				if(ex.Code=="idempotency_mismatch") {
					throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,"This was saved before, but the OpenPMS API's answer did not arrive, and it was "
						+"changed since. Close the window and open it again to see what was saved.",null,ex);
				}
				throw;
			}
		}
	}
}
