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
}
