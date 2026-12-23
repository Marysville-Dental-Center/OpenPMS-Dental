// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md): tells a card swiped into a text box from digits typed there. The badge reader types the card's 8 digits, all of them
// within about a tenth of a second.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness {
	///<summary>One for a text box, which hands it every character.</summary>
	public sealed class BadgeSwipe {
		private const int COUNT_DIGITS=8;
		private static readonly TimeSpan _timeSpanBetweenDigits=TimeSpan.FromMilliseconds(100);
		private readonly TimeProvider _timeProvider;
		private string _digits="";
		private long _timestampLast;

		public BadgeSwipe(TimeProvider? timeProvider=null) {
			_timeProvider=timeProvider??TimeProvider.System;
		}

		///<summary>The number of the card once all its digits have come; the box then shows that and nothing else. Null for any other character.</summary>
		public string? Add(char character) {
			long timestamp=_timeProvider.GetTimestamp();
			bool isNext=_digits!="" && _timeProvider.GetElapsedTime(_timestampLast,timestamp)<_timeSpanBetweenDigits;
			_timestampLast=timestamp;
			if(!char.IsAsciiDigit(character)) {
				_digits="";
				return null;
			}
			_digits=(isNext ? _digits : "")+character;
			return _digits.Length<COUNT_DIGITS ? null : _digits;
		}
	}
}
