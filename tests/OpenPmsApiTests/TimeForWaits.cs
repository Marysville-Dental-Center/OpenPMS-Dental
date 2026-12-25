// LEGACY-SEND: a clock that only the waits of the code under test move, so that minutes of asking again take no time in a test.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsApi.Tests {
	public sealed class TimeForWaits:TimeProvider {
		private DateTimeOffset _dateTimeNow=DateTimeOffset.UtcNow;
		public readonly List<TimeSpan> ListWaits=new List<TimeSpan>();

		public void Wait(TimeSpan timeSpan) {
			ListWaits.Add(timeSpan);
			_dateTimeNow+=timeSpan;
		}

		public override DateTimeOffset GetUtcNow() {
			return _dateTimeNow;
		}

		public override long TimestampFrequency => TimeSpan.TicksPerSecond;

		public override long GetTimestamp() {
			return _dateTimeNow.UtcTicks;
		}
	}
}
