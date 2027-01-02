// API-ROWS (docs/specs/api-rows.md, section 3, "Retries"): the Idempotency-Key of a save whose answer never came, kept for the same save sent again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>A save as it was sent: its Idempotency-Key, what the program was saving (Signature), and the request with the answers to the API's questions
	///(Confirm, the reasons with commas), for a save that must be repeated word for word. Immutable, but for a key that says nothing (RenewKey).</summary>
	public sealed class ApiKeptSave {
		public string IdempotencyKey { get; private set; }
		public string Signature { get; }
		public string ETag { get; }
		public JsonObject Body { get; }
		public string Confirm { get; }
		///<summary>A payment on a claim, whose answer names no row: the numbers of the claim's rows before its first try, so that only a row with another number can be it. Null: not known.</summary>
		public IReadOnlyCollection<long>? NumsBefore { get; internal set; }
		///<summary>It is stored, and the change that its window had made since was on its way when no answer came: the change is saved once more, also when the window has the first content again.</summary>
		internal bool IsChangeOnItsWay { get; set; }
		///<summary>For something new that staff enter: how the same is known when it is entered again; null for any other save.</summary>
		public ApiKeptEntry? Entry { get; }
		///<summary>Who signs with it, when it is not the signed-in user: they are no part of the body. Only they can send it again.</summary>
		internal string Signers { get; set; }="";

		///<summary>idempotencyKey: null for a save not sent before. isAsTyped: the texts go as they are, an emoji too (ApiTexts.Clean).</summary>
		public ApiKeptSave(string signature,string eTag,JsonObject body,string? idempotencyKey=null,string confirm="",ApiKeptEntry? entry=null,bool isAsTyped=false) {
			IdempotencyKey=idempotencyKey??Guid.NewGuid().ToString("N");
			Signature=signature;
			ETag=eTag;
			Body=isAsTyped ? (JsonObject)body.DeepClone() : ApiTexts.Clean(body);
			Confirm=confirm;
			Entry=entry;
		}

		///<summary>For a save that was changed after the API had written nothing of it: the API takes one key for one request.</summary>
		internal void RenewKey() {
			IdempotencyKey=Guid.NewGuid().ToString("N");
		}
	}

	///<summary>What staff entered: a payment, an adjustment. Two of the same kind, for the same patient or record and of the same amount, may be the same one, entered again after no answer came. Only a person knows.
	///Immutable.</summary>
	public sealed class ApiKeptEntry {
		///<summary>The kind and whose it is, "payment 5".</summary>
		public string Key { get; }
		///<summary>What each of them is of; several for a save that makes several.</summary>
		public IReadOnlyList<decimal> Amounts { get; }
		///<summary>For staff, "A payment of 100.00 for this patient"; without a name, for it is in the window. Never logged.</summary>
		public string Text => _funcText==null ? _text : _funcText();
		private readonly string _text;
		private readonly Func<string>? _funcText;
		public ApiOperation Operation { get; }
		///<summary>Staff are asked before this one is saved. Not when it is surely one of its own (a card was run for it).</summary>
		public bool IsAsked { get; }
		///<summary>The numbers of those that were there before it, where a new one is told from them by that; empty otherwise.</summary>
		public IReadOnlyList<long> ListNumsBefore { get; }
		///<summary>What to do when staff aren't sure; "": look at the account.</summary>
		public string TextUnsure { get; }

		///<summary>funcText: makes Text once staff are asked, which is hardly ever, so that a save needs nothing for it.</summary>
		public ApiKeptEntry(string key,IReadOnlyList<decimal> amounts,string text,ApiOperation operation,bool isAsked=true,IReadOnlyList<long>? listNumsBefore=null,string textUnsure="",
			Func<string>? funcText=null)
		{
			Key=key;
			Amounts=amounts;
			_text=text;
			_funcText=funcText;
			Operation=operation;
			IsAsked=isAsked;
			ListNumsBefore=listNumsBefore??Array.Empty<long>();
			TextUnsure=textUnsure;
		}

		///<summary>One of the same amount; for several against one, when one of them has it.</summary>
		public bool IsMaybeSame(ApiKeptEntry apiKeptEntry) {
			if(Key!=apiKeptEntry.Key) {
				return false;
			}
			return (Amounts.Count==1)!=(apiKeptEntry.Amounts.Count==1) ? Amounts.Intersect(apiKeptEntry.Amounts).Any() : Amounts.Sum()==apiKeptEntry.Amounts.Sum();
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
		///<summary>The keys of saves that the API surely wrote nothing of, for the record was busy at every try (ApiException.IsRecordBusy): the key, and a hash of what was sent with it.</summary>
		private readonly Dictionary<string,string> _dictBusy=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>Saves of money that nobody knows the end of, by what was saved: also when the window was closed and the same is entered again, and whatever was saved in between.</summary>
		private readonly Dictionary<string,(ApiKeptSave apiKeptSave,DateTimeOffset dateTime,string record)> _dictUnsettled=new Dictionary<string,(ApiKeptSave apiKeptSave,DateTimeOffset dateTime,string record)>(StringComparer.Ordinal);
		///<summary>The keys of those that SettleRecord ended: a window that still has one takes a new key.</summary>
		private readonly HashSet<string> _hashSetSettled=new HashSet<string>(StringComparer.Ordinal);
		///<summary>Of the saves of money, the entries (ApiKeptEntry), with the time of their first try: one key can have two, when the entry was changed in its window after no answer came.</summary>
		private readonly List<(ApiKeptSave apiKeptSave,DateTimeOffset dateTime)> _listUnanswered=new List<(ApiKeptSave apiKeptSave,DateTimeOffset dateTime)>();
		///<summary>By what a window saves: the keys of the unanswered entries that this one is not, as staff said.</summary>
		private readonly ConditionalWeakTable<object,HashSet<string>> _conditionalWeakTableOthers=new ConditionalWeakTable<object,HashSet<string>>();
		///<summary>The keys of saves without an answer of which staff have read since that they are there.</summary>
		private readonly HashSet<string> _hashSetTold=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The keys of saves of which the API said at the last try that nothing is there.</summary>
		private readonly HashSet<string> _hashSetNotThere=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The API keeps a key 24 hours.</summary>
		private static readonly TimeSpan _timeUnsettled=TimeSpan.FromHours(23);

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

		///<summary>The save of money with this signature that got no answer, from any window; null for none. Sent again, it goes with its key, and is never there twice.</summary>
		public ApiKeptSave? GetUnsettled(string signature) {
			lock(_lock) {
				return _dictUnsettled.TryGetValue(signature,out (ApiKeptSave apiKeptSave,DateTimeOffset dateTime,string record) unsettled) && _timeProvider.GetUtcNow()-unsettled.dateTime<_timeUnsettled
					? unsettled.apiKeptSave : null;
			}
		}

		///<summary>The saves without an answer whose signature begins so, the oldest first, with the time of their first try: other tries about the same thing. isTooOld: those whose key the API may have forgotten, so that
		///nobody can find out any more what became of them.</summary>
		public List<(ApiKeptSave apiKeptSave,DateTimeOffset dateTime)> GetUnsettledOf(string signatureStart,bool isTooOld=false) {
			lock(_lock) {
				DateTimeOffset dateTimeOldest=_timeProvider.GetUtcNow()-_timeUnsettled;
				return _dictUnsettled.Where(x => x.Key.StartsWith(signatureStart,StringComparison.Ordinal) && (x.Value.dateTime<=dateTimeOldest)==isTooOld).OrderBy(x => x.Value.dateTime)
					.Select(x => (x.Value.apiKeptSave,x.Value.dateTime)).ToList();
			}
		}

		///<summary>After a later save of the same record went through (record: "ClaimNum=81"): the API lets none through while an earlier one is unfinished, so the earlier ones are over, and what became of them is
		///what the record shows. The same content again is meant anew: with the old key it would be answered as the first time, and not be done.</summary>
		public void SettleRecord(string record) {
			lock(_lock) {
				foreach(KeyValuePair<string,(ApiKeptSave apiKeptSave,DateTimeOffset dateTime,string record)> pair in new List<KeyValuePair<string,(ApiKeptSave apiKeptSave,DateTimeOffset dateTime,string record)>>(_dictUnsettled)) {
					if(record!="" && pair.Value.record==record) {
						_hashSetSettled.Add(pair.Value.apiKeptSave.IdempotencyKey);
						_dictUnsettled.Remove(pair.Key);
					}
				}
			}
		}

		public bool IsSettledByRecord(ApiKeptSave apiKeptSave) {
			lock(_lock) {
				return _hashSetSettled.Contains(apiKeptSave.IdempotencyKey);
			}
		}

		///<summary>isSettled: the API answered it, or refused it. Else nobody knows whether it was done. record: SettleRecord; "": no later save says anything of it.</summary>
		public void NoteMoney(ApiKeptSave apiKeptSave,bool isSettled,string record="") {
			lock(_lock) {
				if(apiKeptSave.Entry!=null) {
					DateTimeOffset dateTime=_timeProvider.GetUtcNow();
					int index=_listUnanswered.FindIndex(x => x.apiKeptSave.IdempotencyKey==apiKeptSave.IdempotencyKey);
					if(index>=0) {
						dateTime=_listUnanswered[index].dateTime;
					}
					_listUnanswered.RemoveAll(x => x.apiKeptSave.IdempotencyKey==apiKeptSave.IdempotencyKey && (isSettled || x.apiKeptSave.Signature==apiKeptSave.Signature));
					if(!isSettled) {
						_listUnanswered.Add((apiKeptSave,dateTime));
					}
					return;
				}
				if(isSettled) {
					_dictUnsettled.Remove(apiKeptSave.Signature);
				}
				else {
					//The API counts from the first try with the key: another try does not make it remember longer.
					DateTimeOffset dateTimeFirst=_dictUnsettled.Values.Where(x => x.apiKeptSave.IdempotencyKey==apiKeptSave.IdempotencyKey).Select(x => x.dateTime).DefaultIfEmpty(_timeProvider.GetUtcNow()).Min();
					_dictUnsettled[apiKeptSave.Signature]=(apiKeptSave,dateTimeFirst,record);
				}
			}
		}

		///<summary>The entries without an answer that this one may be, the oldest first, with the time of their first try; without those that staff said it is not (NoteOther).</summary>
		public List<(ApiKeptSave apiKeptSave,DateTimeOffset dateTime)> GetUnanswered(object saved,ApiKeptEntry apiKeptEntry) {
			lock(_lock) {
				DateTimeOffset dateTimeOldest=_timeProvider.GetUtcNow()-_timeUnsettled;
				_listUnanswered.RemoveAll(x => x.dateTime<=dateTimeOldest);
				_conditionalWeakTableOthers.TryGetValue(saved,out HashSet<string>? hashSetOthers);
				return _listUnanswered.Where(x => x.apiKeptSave.Entry!.IsMaybeSame(apiKeptEntry) && hashSetOthers?.Contains(x.apiKeptSave.IdempotencyKey)!=true).OrderBy(x => x.dateTime).ToList();
			}
		}

		///<summary>Staff said that what this window saves is another one: it is not asked about again.</summary>
		public void NoteOther(object saved,ApiKeptSave apiKeptSave) {
			lock(_lock) {
				_conditionalWeakTableOthers.GetOrCreateValue(saved).Add(apiKeptSave.IdempotencyKey);
			}
		}

		///<summary>The API said that this save stopped before anything was there, and asked something: the next try with its key makes it.</summary>
		public void NoteNotThere(ApiKeptSave apiKeptSave) {
			lock(_lock) {
				_hashSetNotThere.Add(apiKeptSave.IdempotencyKey);
			}
		}

		///<summary>Whether the last try with this key said that nothing is there (NoteNotThere). True once, for the try that comes now: when that one gets no answer, nobody knows any more.</summary>
		public bool TakeNotThere(ApiKeptSave apiKeptSave) {
			lock(_lock) {
				return _hashSetNotThere.Remove(apiKeptSave.IdempotencyKey);
			}
		}

		///<summary>Staff have read that this save is there, though its answer never came.</summary>
		public void NoteTold(ApiKeptSave apiKeptSave) {
			lock(_lock) {
				_hashSetTold.Add(apiKeptSave.IdempotencyKey);
			}
		}

		private void SetLast(ApiKeptSave? apiKeptSave) {
			lock(_lock) {
				_apiKeptSaveLast=apiKeptSave;
				_dateTimeLast=_timeProvider.GetUtcNow();
			}
		}

		///<summary>A save that the API only asked something about did nothing: what was the last one before it is so again.</summary>
		private void RestoreLast((ApiKeptSave? apiKeptSave,DateTimeOffset dateTime) last) {
			lock(_lock) {
				if(_apiKeptSaveLast==null) {//else another save got no answer meanwhile
					(_apiKeptSaveLast,_dateTimeLast)=last;
				}
			}
		}

		///<summary>Whether the operation takes something away. Afterwards the same content as that of the last save is meant anew: what that one made may be what was taken away (EndLast).</summary>
		internal static bool IsTakingAway(ApiOperation apiOperation) {
			if(apiOperation==ApiOperations.CancelReportRun) {//the program sends it by itself, and it takes away nothing that is stored
				return false;
			}
			return apiOperation.Method=="DELETE" || apiOperation.OperationId.StartsWith("delete",StringComparison.Ordinal) || apiOperation.OperationId.StartsWith("cancel",StringComparison.Ordinal);
		}

		internal void EndLast() {
			SetLast(null);
		}

		///<summary>What the last save made could not be looked up, so the same content, pressed again, still goes with its key.</summary>
		internal void KeepAsLast(ApiKeptSave apiKeptSave) {
			SetLast(apiKeptSave);
		}

		private (ApiKeptSave? apiKeptSave,DateTimeOffset dateTime) GetLast() {
			lock(_lock) {
				return (_apiKeptSaveLast,_dateTimeLast);
			}
		}

		public ApiKeptSave? Get(object saved) {
			return _conditionalWeakTable.TryGetValue(saved,out ApiKeptSave? apiKeptSave) ? apiKeptSave : null;
		}

		///<summary>Whether a save of this object may have been done: no answer came, or it stopped part-way. Not when its record was only busy, nor when staff have read since that it is there.</summary>
		public bool IsMaybeDone(object saved) {
			ApiKeptSave? apiKeptSave=Get(saved);
			lock(_lock) {
				return IsUnanswered(saved) && !_hashSetTold.Contains(apiKeptSave!.IdempotencyKey);
			}
		}

		///<summary>As IsMaybeDone, and also when staff have read since that it is there.</summary>
		public bool IsUnanswered(object saved) {
			ApiKeptSave? apiKeptSave=Get(saved);
			lock(_lock) {
				return apiKeptSave!=null && !_dictBusy.ContainsKey(apiKeptSave.IdempotencyKey);
			}
		}

		///<summary>Before a save is sent. Returns whether an earlier try with its key may have been done. After tries that surely wrote nothing, the same request goes with the same key, and one that was
		///changed since with a new one: the old key would be refused for it.</summary>
		private bool Begin(object saved,ApiKeptSave apiKeptSave,string content) {
			lock(_lock) {
				if(_dictBusy.Remove(apiKeptSave.IdempotencyKey,out string? contentBefore)) {
					if(contentBefore!=content) {
						apiKeptSave.RenewKey();
					}
					return false;
				}
				return Get(saved)?.IdempotencyKey==apiKeptSave.IdempotencyKey || _apiKeptSaveLast?.IdempotencyKey==apiKeptSave.IdempotencyKey;
			}
		}

		private void NoteBusy(ApiKeptSave apiKeptSave,string content) {
			lock(_lock) {
				_dictBusy[apiKeptSave.IdempotencyKey]=content;
			}
		}

		private static bool IsOtherContent(ApiKeptSave apiKeptSave,ApiCall apiCall) {
			return apiCall.Body!=null && (apiCall.Body as JsonObject??Procs.ProcedureCalls.ToBody(apiCall.Body)).ToJsonString()!=apiKeptSave.Body.ToJsonString();
		}

		private static string GetContent(ApiCall apiCall) {
			byte[] arrayBody=apiCall.Body==null ? Array.Empty<byte>() : ApiTransport.SerializeBody(apiCall);
			return apiCall.IfMatch+" "+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(arrayBody));
		}

		public void Keep(object saved,ApiKeptSave apiKeptSave) {
			_conditionalWeakTable.AddOrUpdate(saved,apiKeptSave);
		}

		public void Forget(object saved) {
			_conditionalWeakTable.Remove(saved);
		}

		///<summary>Sends a save with its key (when the operation takes one), kept under saved until the caller has read the answer (Forget). A refusal did
		///nothing, so its key is forgotten; no answer, a server error, the first request still running, a record that another save holds, or a refusal before the API looked at the save keeps it.</summary>
		public static ApiResponse<T> Send<T>(ApiSession apiSession,object saved,ApiKeptSave apiKeptSave,ApiCall apiCall) where T:class {
			string content=GetContent(apiCall);
			bool isMaybeDone=apiCall.Operation.TakesIdempotencyKey && apiSession.KeptSaves.Begin(saved,apiKeptSave,content);
			(ApiKeptSave? apiKeptSave,DateTimeOffset dateTime) last=apiSession.KeptSaves.GetLast();
			if(!apiCall.IsBackground) {
				apiSession.KeptSaves.SetLast(null);
			}
			if(!apiCall.Operation.TakesIdempotencyKey) {
				return apiSession.Send<T>(apiCall);
			}
			apiCall.IdempotencyKey=apiKeptSave.IdempotencyKey;
			ApiKeptSave? apiKeptSaveBefore=apiSession.KeptSaves.Get(saved);
			apiSession.KeptSaves.Keep(saved,apiKeptSave);
			try {
				return apiSession.Send<T>(apiCall);
			}
			catch(ApiException ex) when(ex.Status>=400 && ex.Status<500 && ex.Status!=401 && ex.Status!=408 && ex.Status!=429 && ex.Code!="idempotency_in_progress"
				&& !ex.IsRecordBusy)
			{
				if(ex.Code=="idempotency_mismatch" && apiKeptSaveBefore?.IdempotencyKey==apiKeptSave.IdempotencyKey && IsOtherContent(apiKeptSaveBefore,apiCall)) {
					apiSession.KeptSaves.Keep(saved,apiKeptSaveBefore);//something new, changed since it was stored: the first one is there, and no further press of this window may make a second one
				}
				else {
					apiSession.KeptSaves.Forget(saved);
				}
				if(ex.Question!=null && !apiCall.IsBackground) {
					apiSession.KeptSaves.RestoreLast(last);
				}
				if(ex.Code=="idempotency_mismatch") {
					throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,"This was saved before, but the OpenPMS API's answer did not arrive, and it was "
						+"changed since. Close the window and open it again to see what was saved.",null,ex);
				}
				throw;
			}
			catch(ApiException ex) {
				if(ex.IsRecordBusy && !isMaybeDone && !ex.IsEarlierTryLost) {
					apiSession.KeptSaves.NoteBusy(apiKeptSave,content);
				}
				if(isMaybeDone) {
					ex.IsEarlierTryLost=true;//"Nothing was saved" would be wrong: the try before this one may be what the server is still at
				}
				if(!apiCall.IsBackground && ex.Status!=401 && ex.Status!=429) {//those two are refusals as well: nothing was begun
					apiSession.KeptSaves.SetLast(apiKeptSave);
				}
				throw;
			}
		}
	}
}
