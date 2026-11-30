// What CRM-3b plugs into (docs/specs/crm.md, section 4.1.6): who is calling, the calls the softphone placed, this workstation's line.
// CRM-3a's defaults do nothing; the engine calls them on the thread pool, never on its own thread.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Softphone {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	///<summary>Who a number belongs to: a contact of the CRM, a patient, or both.</summary>
	public sealed class SoftphoneCallerMatch {
		public string Name { get; }
		public long PatNum { get; }
		public long ContactNum { get; }

		public SoftphoneCallerMatch(string name,long patNum,long contactNum) {
			Name=name??"";
			PatNum=patNum;
			ContactNum=contactNum;
		}
	}

	///<summary>Looks up the caller of an incoming call. CRM-3b: comm/contacts/Match.</summary>
	public interface ICallerLookup {
		///<summary>The match for number, or null when nobody has it.</summary>
		Task<SoftphoneCallerMatch?> LookupAsync(string number,CancellationToken cancellationToken);
	}

	///<summary>CRM-3a's lookup: nobody is found, and the incoming-call notice shows the number.</summary>
	public sealed class NoCallerLookup:ICallerLookup {
		public Task<SoftphoneCallerMatch?> LookupAsync(string number,CancellationToken cancellationToken) {
			return Task.FromResult<SoftphoneCallerMatch?>(null);
		}
	}

	///<summary>A call this softphone placed, when it ended.</summary>
	public sealed class SoftphonePlacedCall {
		public string Number { get; }
		public long PatNum { get; }
		public DateTime StartedUtc { get; }
		///<summary>MinValue when never connected.</summary>
		public DateTime ConnectedUtc { get; }
		public DateTime EndedUtc { get; }
		///<summary>The last SIP status (200 answered; 486 busy; ...).</summary>
		public int LastCode { get; }

		public SoftphonePlacedCall(string number,long patNum,DateTime startedUtc,DateTime connectedUtc,DateTime endedUtc,int lastCode) {
			Number=number??"";
			PatNum=patNum;
			StartedUtc=startedUtc;
			ConnectedUtc=connectedUtc;
			EndedUtc=endedUtc;
			LastCode=lastCode;
		}
	}

	///<summary>Reports the calls this softphone placed. CRM-3b: comm/placedcalls.</summary>
	public interface IPlacedCallReporter {
		Task ReportAsync(SoftphonePlacedCall placedCall,CancellationToken cancellationToken);
	}

	///<summary>CRM-3a's reporter: nothing is reported.</summary>
	public sealed class NoPlacedCallReporter:IPlacedCallReporter {
		public Task ReportAsync(SoftphonePlacedCall placedCall,CancellationToken cancellationToken) {
			return Task.CompletedTask;
		}
	}

	///<summary>The line and extension the API holds for this workstation (CRM-3b: comm/softphones/{ComputerNum}), shown in the softphone
	///window. Never credentials.</summary>
	public interface ISoftphoneLineSource {
		///<summary>A short text such as "Front desk, extension 201", or "" when there is none.</summary>
		Task<string> GetLineTextAsync(CancellationToken cancellationToken);
	}

	///<summary>CRM-3a's line source: no line.</summary>
	public sealed class NoSoftphoneLineSource:ISoftphoneLineSource {
		public Task<string> GetLineTextAsync(CancellationToken cancellationToken) {
			return Task.FromResult("");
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
		///<summary>Why there is no prefix, for Setup > Softphone ("" when read). Never a number or a credential.</summary>
		public string Problem { get; }
		public string PrefixToDial => State==SoftphoneDialPrefixState.Read ? Prefix : "";
	}

	///<summary>The dial prefix's one home (owner, 2026-11-30): the OpenPMS API's softphone record of this workstation
	///(comm/softphones/{ComputerNum}, getCommSoftphone and updateCommSoftphone). The program keeps no copy: it is read when a number is
	///dialled and when Setup > Softphone opens. The calls go off the UI thread.</summary>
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
