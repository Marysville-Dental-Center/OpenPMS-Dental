// PREDET-2 (docs/specs/predetermination-decision.md, section 2): the Appointments module's copy of the predetermination states of the patients whose
// appointments carry the PreAuth tag, so the tag reads the provider's decisions without asking the API on every paint. Owned by one panel (no static
// state); a patient's states are read again after a while, or when the panel's data is refreshed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Workflow {
	public sealed class PredetStatesCache {
		///<summary>How long a read counts, so a decision made on another computer shows on the next paint after it.</summary>
		public static readonly TimeSpan MaxAge=TimeSpan.FromMinutes(2);
		private readonly TimeProvider _timeProvider;
		private readonly Dictionary<long,(PredetRead Read,DateTimeOffset DateTimeRead)> _dictReads=new Dictionary<long,(PredetRead,DateTimeOffset)>();
		private readonly HashSet<long> _hashSetReading=new HashSet<long>();

		public PredetStatesCache(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		///<summary>The patient's states, or null when not read yet (or read too long ago).</summary>
		public PredetRead? Get(long patNum) {
			if(!_dictReads.TryGetValue(patNum,out (PredetRead Read,DateTimeOffset DateTimeRead) entry)) {
				return null;
			}
			if(_timeProvider.GetUtcNow()-entry.DateTimeRead>MaxAge) {
				return null;
			}
			return entry.Read;
		}

		///<summary>True when the patient's states should be read now (none, or too old) and are not being read: the caller reads them and calls Set.
		///Marks them as being read.</summary>
		public bool StartRead(long patNum) {
			if(patNum<=0 || Get(patNum)!=null || _hashSetReading.Contains(patNum)) {
				return false;
			}
			_hashSetReading.Add(patNum);
			return true;
		}

		///<summary>Keeps a read (null: the read gave nothing, the patient is not read again until MaxAge passes).</summary>
		public void Set(long patNum,PredetRead? predetRead) {
			_hashSetReading.Remove(patNum);
			_dictReads[patNum]=(predetRead??new PredetRead { PatNum=patNum,NotShownMessage="-" },_timeProvider.GetUtcNow());
		}

		public void Clear() {
			_dictReads.Clear();
		}
	}
}
