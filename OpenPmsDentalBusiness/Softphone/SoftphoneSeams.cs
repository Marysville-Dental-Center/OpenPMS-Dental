// What CRM-3b plugs into (docs/specs/crm.md, sections 4.1.6 and 13.10): who is calling (a CallerView), the calls the softphone places and
// answers through their life, this workstation's line. CRM-3a's defaults do nothing; the service calls them on the thread pool, never on the
// engine thread. No type of the OpenPMS API here: the softphone stays free of the API (the adapters are in Api/Comm).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Softphone {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	///<summary>Looks up who a number is (CRM-3b: comm/contacts/Match), for the incoming-call notice and the softphone window's band.</summary>
	public interface ICallerLookup {
		///<summary>What the band shows at once, before any request (no request is sent here): LookingUp when LookupAsync will ask, Unavailable when
		///the API is already known not to answer, NoCallerId for a hidden number, None when nothing is looked up (no permission, no CRM, nobody
		///signed in). Cheap; called on the UI thread.</summary>
		CallerView GetInitialView(string number);
		///<summary>The caller of number (patNumPreferred: the chart an outgoing call was placed from, 0 for none). Never throws for the API's
		///failures: they come back as TimedOut, Unavailable or NotAllowed. Called on the thread pool.</summary>
		Task<CallerView> LookupAsync(string number,long patNumPreferred,CancellationToken cancellationToken);
	}

	///<summary>CRM-3a's lookup: nobody is looked up, and the notice shows the number (a hidden one says so).</summary>
	public sealed class NoCallerLookup:ICallerLookup {
		public CallerView GetInitialView(string number) {
			return CallerView.None;
		}

		public Task<CallerView> LookupAsync(string number,long patNumPreferred,CancellationToken cancellationToken) {
			return Task.FromResult(CallerView.None);
		}
	}

	///<summary>A call about to be placed (crm.md 13.5): the number as clicked or typed (digits, no dial prefix), the chart it is placed from and the
	///contact it is placed to, when there are. Click to call (CRM-3c) also gives the number's extension, its text and its kind, whose dial prefix
	///applies when the call is placed unreported; a number typed in the softphone window has no kind and is then dialled as typed.</summary>
	public sealed class SoftphoneDialRequest {
		public SoftphoneDialRequest(string number,long patNum=0,long contactNum=0) {
			Number=number??"";
			PatNum=patNum;
			ContactNum=contactNum;
		}

		public string Number { get; }
		public long PatNum { get; }
		public long ContactNum { get; }
		///<summary>The extension to send after the call connects ("" for none; CRM-3c).</summary>
		public string Extension { get; set; }="";
		///<summary>What the window shows of the number while a call is up ("" for the number; CRM-3c).</summary>
		public string DisplayText { get; set; }="";
		///<summary>Click to call's kind of number: the API's dial prefix applies to an unreported call as CallNumber.ApplyPrefix says. Null: a number
		///typed in the softphone window, dialled as typed when unreported.</summary>
		public CallKind? Kind { get; set; }
	}

	///<summary>Why a call ended, as the API's CommPlacedCallEndReason names it (crm.md 13.5's table).</summary>
	public enum PlacedCallEndReason {
		HungUp,
		TheyHungUp,
		Busy,
		NoAnswer,
		Declined,
		BadNumber,
		Refused,
		Failed,
	}

	///<summary>Reports the calls this softphone places and answers (CRM-3b: comm/placedcalls), through their life. Every call is one record, keyed by
	///the softphone's own ClientCallKey. Each method is called on the thread pool and never throws for the API's failures (they are logged, with IDs
	///only, and the call goes on unreported).</summary>
	public interface IPlacedCallReporter {
		///<summary>Before an outgoing call is dialled: records it and returns what to dial (the API's DialString), or null when it is not reported
		///(the CRM not there, a refusal, no answer before cancellationToken is cancelled: the service gives it 2 seconds). A create that answers after
		///the cancellation is ended at once as Failed, so the API holds no open call for it.</summary>
		Task<string?> StartOutboundAsync(SoftphoneDialRequest dialRequest,Guid clientCallKey,CancellationToken cancellationToken);
		///<summary>After this softphone answered an incoming call: the phone system's live call with the caller's number (phone: the lookup's E.164,
		///or the number as the phone system sent it; "" for a hidden caller) is recorded as answered here. Nothing waits for it.</summary>
		Task StartInboundAsync(Guid clientCallKey,string phone,long patNum,CancellationToken cancellationToken);
		Task AnsweredAsync(Guid clientCallKey,CancellationToken cancellationToken);
		Task EndedAsync(Guid clientCallKey,PlacedCallEndReason endReason,CancellationToken cancellationToken);
		///<summary>Got their number? (crm.md 13.4): moves a reported call from a hidden caller to the number staff typed. Returns the problem to show
		///("" when moved).</summary>
		Task<string> MoveToNumberAsync(Guid clientCallKey,string phone,CancellationToken cancellationToken);
		///<summary>True when the call has a record in the API (Got their number? is offered only then).</summary>
		bool IsReported(Guid clientCallKey);
		///<summary>Sends the updates kept while the API did not answer, oldest first (the CRM's refresh, the program's exit).</summary>
		Task FlushAsync(CancellationToken cancellationToken);
	}

	///<summary>CRM-3a's reporter: nothing is reported, and calls are dialled as the program makes them.</summary>
	public sealed class NoPlacedCallReporter:IPlacedCallReporter {
		public Task<string?> StartOutboundAsync(SoftphoneDialRequest dialRequest,Guid clientCallKey,CancellationToken cancellationToken) {
			return Task.FromResult<string?>(null);
		}

		public Task StartInboundAsync(Guid clientCallKey,string phone,long patNum,CancellationToken cancellationToken) {
			return Task.CompletedTask;
		}

		public Task AnsweredAsync(Guid clientCallKey,CancellationToken cancellationToken) {
			return Task.CompletedTask;
		}

		public Task EndedAsync(Guid clientCallKey,PlacedCallEndReason endReason,CancellationToken cancellationToken) {
			return Task.CompletedTask;
		}

		public Task<string> MoveToNumberAsync(Guid clientCallKey,string phone,CancellationToken cancellationToken) {
			return Task.FromResult("This call is not reported to the OpenPMS API.");
		}

		public bool IsReported(Guid clientCallKey) {
			return false;
		}

		public Task FlushAsync(CancellationToken cancellationToken) {
			return Task.CompletedTask;
		}
	}

	///<summary>The line and extension the API holds for this workstation (CRM-3b: comm/softphones/{ComputerNum}), shown in the softphone
	///window. Never credentials.</summary>
	public interface ISoftphoneLineSource {
		///<summary>The line text (SoftphoneLineText), or null when there is none (no session, no record, an error): the window shows CRM-3a's account
		///line then.</summary>
		Task<SoftphoneLineText?> GetLineTextAsync(CancellationToken cancellationToken);
	}

	///<summary>CRM-3a's line source: no line.</summary>
	public sealed class NoSoftphoneLineSource:ISoftphoneLineSource {
		public Task<SoftphoneLineText?> GetLineTextAsync(CancellationToken cancellationToken) {
			return Task.FromResult<SoftphoneLineText?>(null);
		}
	}

	///<summary>Where the dial prefix comes from (CRM-3c): the OpenPMS API's record of this workstation's softphone.</summary>
	public enum SoftphoneDialPrefixState {
		///<summary>This computer does not use the OpenPMS API.</summary>
		NoApi,
		///<summary>The API has no softphone record for this workstation (404).</summary>
		NoRecord,
		///<summary>The API could not be reached, refused, or answered too late.</summary>
		Unreachable,
		///<summary>The record was read: Prefix is its DialPrefix ("" for none).</summary>
		Read,
	}

	///<summary>The dial prefix as the API holds it for this workstation, with the record's ETag for a change. Only Read gives a prefix: in every
	///other state numbers are dialled as stored (owner, 2026-11-30).</summary>
	public sealed class SoftphoneDialPrefix {
		public SoftphoneDialPrefix(SoftphoneDialPrefixState state,string prefix="",string eTag="",string problem="") {
			State=state;
			Prefix=prefix;
			ETag=eTag;
			Problem=problem;
		}

		public SoftphoneDialPrefixState State { get; }
		public string Prefix { get; }
		public string ETag { get; }
		///<summary>Why there is no prefix, for Setup > Manage > Softphone ("" when read). Never a number or a credential.</summary>
		public string Problem { get; }
		public string PrefixToDial => State==SoftphoneDialPrefixState.Read ? Prefix : "";
	}

	///<summary>The dial prefix's one home (owner, 2026-11-30): the OpenPMS API's softphone record of this workstation
	///(comm/softphones/{ComputerNum}, getCommSoftphone and updateCommSoftphone). The program keeps no copy: it is read when a number is
	///dialled and when Setup > Manage > Softphone opens. The calls go off the UI thread.</summary>
	public interface ISoftphoneDialPrefixStore {
		///<summary>The record's prefix. Never throws for the API's failures: they are logged (without a number or a credential) and answered as
		///NoRecord or Unreachable.</summary>
		Task<SoftphoneDialPrefix> ReadAsync(CancellationToken cancellationToken);
		///<summary>Sets the record's DialPrefix ("" clears it) with eTag, the ETag read; "" after a read that found no record (NoRecord): the API
		///creates the record. Throws ApiException (refused, 412 when the record changed since it was read, the API down) and ArgumentException for
		///a prefix that is not 0 to 8 characters of digits, * and #.</summary>
		Task<SoftphoneDialPrefix> SaveAsync(string prefix,string eTag,CancellationToken cancellationToken);
	}

	///<summary>Without the OpenPMS API: no prefix; numbers are dialled as stored.</summary>
	public sealed class NoSoftphoneDialPrefixStore:ISoftphoneDialPrefixStore {
		public Task<SoftphoneDialPrefix> ReadAsync(CancellationToken cancellationToken) {
			return Task.FromResult(new SoftphoneDialPrefix(SoftphoneDialPrefixState.NoApi));
		}

		public Task<SoftphoneDialPrefix> SaveAsync(string prefix,string eTag,CancellationToken cancellationToken) {
			throw new InvalidOperationException("This computer does not use the OpenPMS API, which keeps the dial prefix.");
		}
	}
}
