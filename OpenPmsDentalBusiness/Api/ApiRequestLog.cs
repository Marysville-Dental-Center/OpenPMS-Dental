// PARITY-WEB (docs/specs/parity-web.md, section 4): what the program has asked the OpenPMS API, for Diagnostics: when, the operation's name, how long, and how it ended. Nothing else is ever taken: an
// address, a query, a body or a token can tell of a patient or a user. In memory only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The last requests, the oldest forgotten first. Thread-safe.</summary>
	public sealed class ApiRequestLog {
		public const int COUNT_MAX=200;
		private readonly Queue<ApiRequestNoted> _queue=new Queue<ApiRequestNoted>();
		private readonly object _lock=new object();

		///<summary>A request goes out now. Dispose what is returned when it has ended, whichever way.</summary>
		public ApiRequestNoted Begin(ApiOperation apiOperation,TimeProvider timeProvider) {
			ApiRequestNoted apiRequestNoted=new ApiRequestNoted(apiOperation.OperationId,timeProvider);
			lock(_lock) {
				_queue.Enqueue(apiRequestNoted);
				if(_queue.Count>COUNT_MAX) {
					_queue.Dequeue();
				}
			}
			return apiRequestNoted;
		}

		///<summary>The newest first.</summary>
		public List<ApiRequestNoted> GetAll() {
			lock(_lock) {
				return _queue.Reverse().ToList();
			}
		}
	}

	///<summary>One request, from when it went out. Each try of one is a request of its own.</summary>
	public sealed class ApiRequestNoted:IDisposable {
		private readonly TimeProvider _timeProvider;
		private readonly long _timestampStart;
		private readonly object _lock=new object();
		private TimeSpan? _duration;
		private int _status;
		private string _ending="";

		public string OperationId { get; }
		///<summary>By this computer's clock.</summary>
		public DateTimeOffset DateTimeStart { get; }

		internal ApiRequestNoted(string operationId,TimeProvider timeProvider) {
			OperationId=operationId;
			_timeProvider=timeProvider;
			DateTimeStart=timeProvider.GetLocalNow();
			_timestampStart=timeProvider.GetTimestamp();
		}

		///<summary>The answer has begun.</summary>
		public void NoteStatus(int status) {
			lock(_lock) {
				_status=status;
			}
		}

		///<summary>It ended in another way than with a whole answer.</summary>
		public void NoteEnding(string ending) {
			lock(_lock) {
				_ending=ending;
			}
		}

		public void Dispose() {
			lock(_lock) {
				_duration??=_timeProvider.GetElapsedTime(_timestampStart);
			}
		}

		///<summary>"200, 84 ms", "no answer, 20,004 ms", or "still waiting".</summary>
		public string GetOutcomeText() {
			lock(_lock) {
				if(_duration==null) {
					return "still waiting";
				}
				string status=_status==0 ? "" : _status.ToString(CultureInfo.InvariantCulture);
				string ending=_ending!="" ? _ending : _status==0 ? "no answer" : "";
				return string.Join(", ",new[] { status,ending,_duration.Value.TotalMilliseconds.ToStringNetFx("N0",CultureInfo.InvariantCulture)+" ms" }.Where(x => x!=""));
			}
		}
	}
}
