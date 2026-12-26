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
		///<summary>How long the same save, pressed again, is taken for another try of the last one.</summary>
		private static readonly TimeSpan _timeLast=TimeSpan.FromMinutes(10);
		private readonly ConditionalWeakTable<object,ApiKeptSave> _conditionalWeakTable=new ConditionalWeakTable<object,ApiKeptSave>();
		private readonly TimeProvider _timeProvider;
		private readonly object _lock=new object();
		///<summary>The session's last save, when its answer never came or could not be read; null after any other save.</summary>
		private ApiKeptSave? _apiKeptSaveLast;
		private DateTimeOffset _dateTimeLast;

		public ApiKeptSaves(TimeProvider? timeProvider=null) {
			_timeProvider=timeProvider??TimeProvider.System;
		}

		///<summary>The kept save of this object. A bare new object() says nothing of what is saved, so for it the session's last save, when that got no answer and is the same as
		///this one (signature, with the operation): pressed again, it goes with the same key and is not done twice. Another save in between, and it is a new one: what it sets
		///may be meant again. A row or list of a window's is itself: the window that made a new one after it read what is stored means a new save.</summary>
		public ApiKeptSave? Get(object saved,string signature) {
			ApiKeptSave? apiKeptSave=Get(saved);
			if(apiKeptSave!=null || saved.GetType()!=typeof(object)) {
				return apiKeptSave;
			}
			lock(_lock) {
				return _apiKeptSaveLast!=null && _apiKeptSaveLast.Signature==signature && _timeProvider.GetUtcNow()-_dateTimeLast<_timeLast ? _apiKeptSaveLast : null;
			}
		}

		private void SetLast(ApiKeptSave? apiKeptSave) {
			lock(_lock) {
				_apiKeptSaveLast=apiKeptSave;
				_dateTimeLast=_timeProvider.GetUtcNow();
			}
		}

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
			if(!apiCall.IsBackground) {
				apiSession.KeptSaves.SetLast(null);
			}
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
			catch(ApiException ex) {
				if(!apiCall.IsBackground && ex.Status!=401 && ex.Status!=429) {//those two are refusals as well: nothing was begun
					apiSession.KeptSaves.SetLast(apiKeptSave);
				}
				throw;
			}
		}
	}
}
