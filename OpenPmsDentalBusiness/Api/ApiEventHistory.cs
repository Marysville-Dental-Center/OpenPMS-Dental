// API-READS, piece G4 (docs/specs/api-reads.md, section 4.3): the events of the stream that an open screen may still need. An answer says "all up to N is in me", and which patients it covers; so
// each event above N is judged once more with every answer, whenever it came. The number of events kept is bounded: what is dropped above a screen's number makes the screen ask again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The events above a number ("from") of one series, without a gap: whoever shows "from" or more misses only what is kept here. Thread-safe.</summary>
	public sealed class ApiEventHistory {
		public const int MaxEvents=1000;
		private readonly object _lock=new object();
		///<summary>In the order of their numbers.</summary>
		private readonly List<ApiEvent> _listEvents=new List<ApiEvent>();
		private string _series="";
		///<summary>Null: not known, from the opening of a stream, or a reset, to its first "up to N".</summary>
		private long? _numFrom;
		private long _numNewest;

		///<summary>The series that the stream said last; "" before.</summary>
		public string Series {
			get {
				lock(_lock) {
					return _series;
				}
			}
		}

		public int Count {
			get {
				lock(_lock) {
					return _listEvents.Count;
				}
			}
		}

		///<summary>The highest number heard of in this series, by an event or by "up to N".</summary>
		public long NumNewest {
			get {
				lock(_lock) {
					return _numNewest;
				}
			}
		}

		///<summary>Keeps an event. False when it is here already. isGapNew: the oldest were dropped to make room, so some screens may miss something.</summary>
		public bool Add(ApiEvent apiEvent,out bool isGapNew) {
			isGapNew=false;
			lock(_lock) {
				_numNewest=Math.Max(_numNewest,apiEvent.EventNum);
				if(apiEvent.EventNum<=_numFrom) {
					return true;//dropped already, or late: the number of each screen decides
				}
				int index=_listEvents.Count;
				while(index>0 && _listEvents[index-1].EventNum>apiEvent.EventNum) {
					index--;
				}
				for(int i=index-1;i>=0 && _listEvents[i].EventNum==apiEvent.EventNum;i--) {
					//The number alone does not tell: system.screens_changed has that of an event it stands for, and there may be one for each patient.
					if(_listEvents[i].Type==apiEvent.Type && _listEvents[i].PatNum==apiEvent.PatNum) {
						return false;
					}
				}
				_listEvents.Insert(index,apiEvent);
				if(_listEvents.Count>MaxEvents) {
					//Half of them at once, so that a full list makes the screens ask now and then and not at every event.
					Drop(_listEvents.Count/2);
					isGapNew=true;
				}
				return true;
			}
		}

		///<summary>"Up to N" of a stream. True when the count begins anew with it: the first one, one after Clear, or another series.</summary>
		public bool NotePosition(ApiEventPosition apiEventPosition,out bool isSeriesNew) {
			lock(_lock) {
				isSeriesNew=_series!="" && _series!=apiEventPosition.Series;
				if(isSeriesNew) {
					ClearLocked();
				}
				_series=apiEventPosition.Series;
				_numNewest=Math.Max(_numNewest,apiEventPosition.EventNum);
				if(_numFrom!=null) {
					return false;
				}
				_numFrom=apiEventPosition.EventNum;
				_listEvents.RemoveAll(x => x.EventNum<=_numFrom);
				return true;
			}
		}

		///<summary>Events were lost, or a stream begins without a number to go on from.</summary>
		public void Clear() {
			lock(_lock) {
				ClearLocked();
			}
		}

		///<summary>Drops what no open screen needs: every one of them shows num or more.</summary>
		public void Trim(long num) {
			lock(_lock) {
				int count=_listEvents.FindIndex(x => x.EventNum>num);
				Drop(count<0 ? _listEvents.Count : count);
			}
		}

		///<summary>What a screen that shows asOf must have: the number of the highest event above it that concerns it, or the number up to which events were dropped. Null: nothing.</summary>
		public ApiAsOf? GetMustHave(ApiAsOf asOf,Func<ApiEvent,bool> funcIsConcerned) {
			lock(_lock) {
				if(_numFrom==null || asOf.Series!=_series) {
					return null;
				}
				long num=Math.Max(asOf.Num,_numFrom.Value);
				for(int i=_listEvents.Count-1;i>=0 && _listEvents[i].EventNum>num;i--) {
					if(funcIsConcerned(_listEvents[i])) {
						num=_listEvents[i].EventNum;
					}
				}
				return num==asOf.Num ? (ApiAsOf?)null : new ApiAsOf(_series,num);
			}
		}

		///<summary>Under _lock.</summary>
		private void ClearLocked() {
			_listEvents.Clear();
			_numFrom=null;
			_numNewest=0;
		}

		///<summary>The oldest. Under _lock.</summary>
		private void Drop(int count) {
			if(count==0) {
				return;
			}
			if(_numFrom!=null) {
				_numFrom=_listEvents[count-1].EventNum;
			}
			_listEvents.RemoveRange(0,count);
		}
	}
}
