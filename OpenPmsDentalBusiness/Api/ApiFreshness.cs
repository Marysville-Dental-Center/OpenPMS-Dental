// API-READS, piece G3 (docs/specs/api-reads.md, section 4.1): how new a screen, or a list kept in memory, is, and what follows from it. It decides whether an
// answer may be drawn, whether an event counts, and when to ask again. It knows no window, sends nothing and starts no thread or timer: the caller asks GetWait after
// each thing it told, and begins the call when the wait is over. Answers, events and saves come on threads of their own; every method may be called from any.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>AsOf: a series and the number of an event in it. On a read's answer: this change and all before it are certainly in it. On a save's answer: what its screens must have from now on.
	///Numbers of two series are never compared: the API gets a new series when a database is made or restored.</summary>
	public readonly struct ApiAsOf:IEquatable<ApiAsOf> {
		public const int MaxSeriesChars=100;
		public string Series { get; }
		public long Num { get; }

		///<summary>Throws ArgumentException for what the API never sends: no series, one that is too long, a number below 0.</summary>
		public ApiAsOf(string series,long num) {
			if(string.IsNullOrEmpty(series) || series.Length>MaxSeriesChars) {
				throw new ArgumentException("The series of an AsOf is empty or too long.",nameof(series));
			}
			ArgumentOutOfRangeException.ThrowIfNegative(num);
			Series=series;
			Num=num;
		}

		public bool Equals(ApiAsOf other) {
			return Series==other.Series && Num==other.Num;
		}

		public override bool Equals(object? obj) {
			return obj is ApiAsOf asOf && Equals(asOf);
		}

		public override int GetHashCode() {
			return HashCode.Combine(Series,Num);
		}

		public override string ToString() {
			return Series+"."+Num;
		}
	}

	///<summary>One call that is on its way, from TryBeginRead or BeginSave. It ends once: with Take, TakeUnchanged or ReadFailed, or with SaveAnswered, SaveBrought or SaveFailed.</summary>
	public sealed class ApiFreshnessCall {
		internal long Order { get; }
		internal long CountDraws { get; }
		internal long TimestampBegun { get; }
		///<summary>What the answer was asked to have.</summary>
		internal IReadOnlyList<ApiAsOf> ListAsked { get; }
		public bool IsSave { get; }
		///<summary>A save that names this screen, so its answer brings it.</summary>
		public bool IsScreenNamed { get; }
		///<summary>A read may ask "has it changed?" with the version of what is shown (If-None-Match). False: ask for the whole.</summary>
		public bool IsVersionAllowed { get; }
		///<summary>A save that was answered and has not ended yet (SaveDone).</summary>
		internal bool IsDone { get; set; }
		///<summary>With IsDone: its answer has the screen, which waits to be drawn.</summary>
		internal bool IsScreenHere { get; set; }

		internal ApiFreshnessCall(long order,long countDraws,long timestampBegun,IReadOnlyList<ApiAsOf> listAsked,bool isSave,bool isScreenNamed,bool isVersionAllowed) {
			Order=order;
			CountDraws=countDraws;
			TimestampBegun=timestampBegun;
			ListAsked=listAsked;
			IsSave=isSave;
			IsScreenNamed=isScreenNamed;
			IsVersionAllowed=isVersionAllowed;
		}
	}

	///<summary>What became of an answer.</summary>
	public enum ApiFreshnessOutcome {
		///<summary>It is on the screen now.</summary>
		Drawn,
		///<summary>The API said "unchanged", and that holds for what is shown.</summary>
		Unchanged,
		///<summary>It lacks something that is shown already, or a save of this computer. Not drawn.</summary>
		TooOld,
		///<summary>Somebody is typing. Not drawn; asked again when they are done.</summary>
		HeldBack,
		///<summary>The screen was closed.</summary>
		Closed
	}

	///<summary>Why a screen is asked for again without a number that says so.</summary>
	public enum ApiFreshnessReason {
		///<summary>The event stream lost events (reset).</summary>
		EventsLost,
		///<summary>Something it depends on changed without an event: the date, a preference, the user's rights.</summary>
		ChangedWithoutEvent,
		///<summary>Somebody clicked Refresh: at once, and never "unchanged".</summary>
		Refresh
	}

	///<summary>READS-ASOF: until when what is shown is known to be right, for "What you see is as of 10:42 AM" (ApiStreamWatch.GetNotice).</summary>
	public readonly struct ApiShownAsOf {
		///<summary>When the API said it last: with an answer that was drawn or said "unchanged", or with a sign of life of the event stream while nothing was missing. By this computer's clock.</summary>
		public DateTimeOffset DateTime { get; }
		///<summary>The screen has been asked for in vain for a while.</summary>
		public bool IsUnanswered { get; }
		///<summary>A save of this computer is done and not in what is shown: it could not be read since, or that takes longer than usual.</summary>
		public bool IsOwnSaveMissing { get; }

		public ApiShownAsOf(DateTimeOffset dateTime,bool isUnanswered,bool isOwnSaveMissing=false) {
			DateTime=dateTime;
			IsUnanswered=isUnanswered;
			IsOwnSaveMissing=isOwnSaveMissing;
		}
	}

	///<summary>The two numbers of one open screen (one patient, one day) or one list in memory. "Shows" is what is certainly on it, "must have" what has to be on it. Another patient or day is another
	///object; the old one is closed.</summary>
	public sealed class ApiFreshness {
		///<summary>Events ask again at most this often. The first one asks at once.</summary>
		public static readonly TimeSpan GapForEvents=TimeSpan.FromSeconds(1);
		///<summary>A read waits this long for a save that names the screen: the save's event may arrive before its answer, which has the screen.</summary>
		public static readonly TimeSpan HoldForSave=TimeSpan.FromSeconds(2);
		///<summary>The first wait after an answer that lacked something it was asked for; doubled each time, up to WaitBehindMax.</summary>
		public static readonly TimeSpan WaitBehind=TimeSpan.FromMilliseconds(100);
		public static readonly TimeSpan WaitBehindMax=TimeSpan.FromSeconds(5);
		private static readonly int[] _arraySecondsAfterFailure=new[] { 1,2,5,10,30 };

		private readonly TimeProvider _timeProvider;
		///<summary>Held while an answer is judged and drawn, so two answers never overtake each other between the two. Always taken before _lock.</summary>
		private readonly object _lockDraw=new object();
		private readonly object _lock=new object();
		private readonly List<Need> _listNeeds=new List<Need>();
		private readonly List<ApiFreshnessCall> _listSaves=new List<ApiFreshnessCall>();
		private ApiFreshnessCall? _callRead;
		private ApiAsOf? _asOfShown;
		///<summary>The call whose answer is shown.</summary>
		private long _orderShown;
		///<summary>When the series that is shown was learned.</summary>
		private long _orderSeries;
		///<summary>Counts what begins, so that "before" and "after" need no clock.</summary>
		private long _order;
		private long _countDraws;
		private long? _timestampReadBegun;
		private long _timestampReadEnded;
		private int _countBehind;
		private int _countFailures;
		private bool _isDrawing;
		private bool _isEditing;
		private bool _isClosed;
		private DateTimeOffset _dateTimeRight;
		///<summary>When the first of the questions began that have had no answer since the last one that was shown; null: none.</summary>
		private long? _timestampUnanswered;
		///<summary>Since when a save of this computer is missing on the screen; null: none is.</summary>
		private long? _timestampOwnMissing;
		///<summary>It is missing since a save of an OK that is still saving: the last of its saves brings the screen, or asks for it.</summary>
		private bool _isOwnMissingInOk;

		///<summary>Something that has to be on the screen: one for each series, and there one for the saves of this computer and one for all else. The highest number stands for the lower ones.</summary>
		private sealed class Need {
			///<summary>"" for what has no number: any call that began later has it.</summary>
			public string Series="";
			///<summary>0: the series was heard of, without a number to have.</summary>
			public long Num;
			public long Order;
			///<summary>A save of this computer: an answer without it is never drawn.</summary>
			public bool IsOwn;
			public bool IsUrgent;
			public bool IsWholeAsked;

			public bool IsMetBy(ApiFreshnessCall call,ApiAsOf asOf) {
				return Series==asOf.Series ? asOf.Num>=Num : call.Order>Order;
			}
		}

		public ApiFreshness(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		///<summary>What is certainly shown; null before the first answer.</summary>
		public ApiAsOf? Shows {
			get {
				lock(_lock) {
					return _asOfShown;
				}
			}
		}

		///<summary>Until when it is known to be right; null before the first answer.</summary>
		public ApiShownAsOf? ShownAsOf {
			get {
				lock(_lock) {
					if(_asOfShown==null) {
						return null;
					}
					//With its answer here already it only waits for the drawing, for example under a dialog.
					bool isOwnSaveMissing=_timestampOwnMissing!=null && !_isOwnMissingInOk && !_listSaves.Any(x => x.IsScreenHere)
						&& (_timestampUnanswered!=null || _timeProvider.GetElapsedTime(_timestampOwnMissing.Value)>=ApiStreamWatch.TellOwnSaveAfter);
					return new ApiShownAsOf(_dateTimeRight,_timestampUnanswered!=null && _timeProvider.GetElapsedTime(_timestampUnanswered.Value)>=ApiStreamWatch.TellAfter,isOwnSaveMissing);
				}
			}
		}

		///<summary>What has to be shown, in the series that is shown; null before the first answer. A stream that says "up to" less than this for long is behind.</summary>
		public ApiAsOf? MustHave {
			get {
				lock(_lock) {
					if(_asOfShown==null) {
						return null;
					}
					string series=_asOfShown.Value.Series;
					return new ApiAsOf(series,_listNeeds.Where(x => x.Series==series).Select(x => x.Num).Append(_asOfShown.Value.Num).Max());
				}
			}
		}

		///<summary>Something is missing, or nothing is shown yet.</summary>
		public bool IsOutOfDate {
			get {
				lock(_lock) {
					return IsDue();
				}
			}
		}

		///<summary>Somebody has typed something that is not saved: nothing is drawn over it and nothing is asked. Set false before the answer to its save is taken.</summary>
		public bool IsEditing {
			get {
				lock(_lock) {
					return _isEditing;
				}
			}
			set {
				lock(_lock) {
					_isEditing=value;
				}
			}
		}

		///<summary>The record that is being edited was changed elsewhere. Not said while a save is on its way, whose own event it may be, nor for an event up to such a save's number.</summary>
		public bool IsChangedElsewhere {
			get {
				lock(_lock) {
					return _isEditing && _listSaves.Count==0 && _listNeeds.Any(x => x.Num>0 && !x.IsOwn && !_listNeeds.Any(y => y.IsOwn && y.Series==x.Series && y.Num>=x.Num));
				}
			}
		}

		///<summary>An event that concerns this screen. True when it counts, false when the screen has it already.</summary>
		public bool NoteEvent(ApiAsOf asOfEvent) {
			lock(_lock) {
				if(_isClosed || IsShown(asOfEvent)) {
					return false;
				}
				AddNeed(new Need { Series=asOfEvent.Series,Num=asOfEvent.Num });
				return true;
			}
		}

		///<summary>The series of a sign of life. Another one than what is shown: a database was made anew or restored.</summary>
		public void NoteSeries(string series) {
			lock(_lock) {
				NoteSeriesLocked(new ApiAsOf(series,0));
			}
		}

		///<summary>A sign of life of the event stream, "up to N": what is shown is right now too, unless something is missing.</summary>
		public void NoteUpToNow() {
			lock(_lock) {
				if(!IsDue()) {
					_dateTimeRight=_timeProvider.GetLocalNow();
				}
			}
		}

		public void RequireAnew(ApiFreshnessReason apiFreshnessReason) {
			lock(_lock) {
				bool isRefresh=apiFreshnessReason==ApiFreshnessReason.Refresh;
				if(isRefresh) {
					_countBehind=0;
					_countFailures=0;
				}
				AddNeed(new Need { IsUrgent=isRefresh,IsWholeAsked=isRefresh });
			}
		}

		///<summary>Somebody sees the screen again, for which nothing was asked meanwhile: what a save of this computer waits for begins now.</summary>
		public void NoteSeenAgain() {
			lock(_lock) {
				NoteOwnAwaitedAnew();
			}
		}

		///<summary>The API can be reached again: what is due does not wait any longer for the failures before.</summary>
		public void NoteReachable() {
			lock(_lock) {
				_countFailures=0;
				_countBehind=0;
			}
		}

		///<summary>How long until the screen is to be asked for again; zero for now, null for not at all. Ask after each thing that was told here; when the wait is over, TryBeginRead decides.</summary>
		public TimeSpan? GetWait() {
			lock(_lock) {
				return GetWaitLocked();
			}
		}

		///<summary>Begins a read when one is due now: one at a time, whichever thread comes first. Null: none is.</summary>
		public ApiFreshnessCall? TryBeginRead() {
			lock(_lock) {
				if(GetWaitLocked()!=TimeSpan.Zero) {
					return null;
				}
				bool isVersionAllowed=_asOfShown!=null && !_listNeeds.Any(x => x.IsWholeAsked || (x.Series!="" && x.Series!=_asOfShown.Value.Series));
				_callRead=MakeCall(isSave:false,isScreenNamed:false,isVersionAllowed);
				_timestampReadBegun=_callRead.TimestampBegun;
				return _callRead;
			}
		}

		///<summary>The answer to a read. Judges it and, when it may be, draws it with actionDraw as one step: no other answer gets in between. Call it on the thread that draws. actionDraw must not wait
		///for another thread. When it throws, the screen counts as not drawn and is asked for as a whole.</summary>
		public ApiFreshnessOutcome Take(ApiFreshnessCall call,ApiAsOf asOf,Action actionDraw) {
			lock(_lockDraw) {
				lock(_lock) {
					End(call,isSave:false);
				}
				return JudgeAndDraw(call,asOf,actionDraw);
			}
		}

		///<summary>"Unchanged" (304), the answer to a read that asked with the version of what was shown.</summary>
		public ApiFreshnessOutcome TakeUnchanged(ApiFreshnessCall call,ApiAsOf asOf) {
			lock(_lockDraw) {
				lock(_lock) {
					End(call,isSave:false);
					if(_isClosed) {
						return ApiFreshnessOutcome.Closed;
					}
					//When something else was drawn since the question, the answer says nothing of what is shown now.
					bool isOfWhatIsShown=!_isDrawing && call.IsVersionAllowed && call.CountDraws==_countDraws && _asOfShown!=null && asOf.Series==_asOfShown.Value.Series;
					if(!isOfWhatIsShown || IsTooOld(call,asOf)) {
						NoteSeriesLocked(asOf);
						NoteBehind(call,asOf);
						return ApiFreshnessOutcome.TooOld;
					}
					SetShown(call,asOf);
					return ApiFreshnessOutcome.Unchanged;
				}
			}
		}

		///<summary>A read got no answer to use. The next one waits, longer each time.</summary>
		public void ReadFailed(ApiFreshnessCall call) {
			lock(_lock) {
				End(call,isSave:false);
				_timestampUnanswered??=call.TimestampBegun;
				NoteFailure();
			}
		}

		///<summary>Before a save is sent that changes this screen. isScreenNamed: its answer is to bring the screen.</summary>
		public ApiFreshnessCall BeginSave(bool isScreenNamed) {
			lock(_lock) {
				ApiFreshnessCall call=MakeCall(isSave:true,isScreenNamed,isVersionAllowed:false);
				_listSaves.Add(call);
				return call;
			}
		}

		///<summary>The answer to a save has come, and the screen is still on its way: it waits for the thread that draws (isScreenHere), or comes with a later save of the same OK. For asOf see SaveAnswered.
		///Once this has returned, no answer without the save is drawn, and nothing is asked: with the screen here until it is drawn, else for HoldForSave. The save ends with SaveAnswered or
		///SaveBrought.</summary>
		public void SaveDone(ApiFreshnessCall call,ApiAsOf? asOf,bool isScreenHere) {
			lock(_lockDraw) {
				lock(_lock) {
					if(!_listSaves.Contains(call)) {
						throw new InvalidOperationException("This is no save, or it has ended already.");
					}
					bool isFirst=_timestampOwnMissing==null;
					NoteOwn(call,asOf);
					_isOwnMissingInOk|=isFirst && _timestampOwnMissing!=null;
					call.IsScreenHere=isScreenHere;
				}
			}
		}

		///<summary>The answer to a save, without the screen. asOf: the answer's number, null when it had none: then only a call that begins now can have the save. Once this has returned, no answer without the
		///save is drawn.</summary>
		public void SaveAnswered(ApiFreshnessCall call,ApiAsOf? asOf) {
			lock(_lockDraw) {
				lock(_lock) {
					End(call,isSave:true);
					NoteOwn(call,asOf);
				}
			}
		}

		///<summary>The answer to a save, with the screen, whose own number is asOfScreen. For actionDraw see Take.</summary>
		public ApiFreshnessOutcome SaveBrought(ApiFreshnessCall call,ApiAsOf? asOf,ApiAsOf asOfScreen,Action actionDraw) {
			lock(_lockDraw) {
				lock(_lock) {
					End(call,isSave:true);
					NoteOwn(call,asOf);
				}
				return JudgeAndDraw(call,asOfScreen,actionDraw);
			}
		}

		///<summary>A save was refused, or got no answer (isOutcomeUnknown): then it may have been done, and the screen is asked for.</summary>
		public void SaveFailed(ApiFreshnessCall call,bool isOutcomeUnknown) {
			lock(_lock) {
				End(call,isSave:true);
				if(isOutcomeUnknown) {
					AddNeed(new Need { IsUrgent=true });
				}
			}
		}

		///<summary>The window was closed, or shows another patient or day. Once this has returned, nothing is drawn.</summary>
		public void Close() {
			lock(_lockDraw) {
				lock(_lock) {
					_isClosed=true;
					_listNeeds.Clear();
				}
			}
		}

		///<summary>Under _lockDraw.</summary>
		private ApiFreshnessOutcome JudgeAndDraw(ApiFreshnessCall call,ApiAsOf asOf,Action actionDraw) {
			lock(_lock) {
				ApiFreshnessOutcome apiFreshnessOutcome=Judge(call,asOf);
				if(apiFreshnessOutcome!=ApiFreshnessOutcome.Drawn) {
					return apiFreshnessOutcome;
				}
				_isDrawing=true;
			}
			bool isDrawn=false;
			try {
				actionDraw();
				isDrawn=true;
			}
			finally {
				lock(_lock) {
					_isDrawing=false;
					_countDraws++;
					if(isDrawn) {
						SetShown(call,asOf);
					}
					else {
						AddNeed(new Need { IsWholeAsked=true });
						NoteFailure();
					}
				}
			}
			return ApiFreshnessOutcome.Drawn;
		}

		#region Under _lock
		private bool IsDue() {
			return !_isClosed && (_asOfShown==null || _listNeeds.Count>0);
		}

		private bool IsShown(ApiAsOf asOf) {
			return _asOfShown!=null && asOf.Series==_asOfShown.Value.Series && asOf.Num<=_asOfShown.Value.Num;
		}

		private TimeSpan? GetWaitLocked() {
			if(!IsDue() || _callRead!=null || _isDrawing || _isEditing || _listSaves.Any(x => x.IsScreenHere)) {
				return null;
			}
			TimeSpan timeSpanWait=TimeSpan.Zero;
			void WaitUntil(TimeSpan timeSpan,long timestamp) {
				TimeSpan timeSpanLeft=timeSpan-_timeProvider.GetElapsedTime(timestamp);
				if(timeSpanLeft>timeSpanWait) {
					timeSpanWait=timeSpanLeft;
				}
			}
			if(_countFailures>0) {
				WaitUntil(TimeSpan.FromSeconds(_arraySecondsAfterFailure[Math.Min(_countFailures,_arraySecondsAfterFailure.Length)-1]),_timestampReadEnded);
			}
			if(_countBehind>0) {
				double ticks=WaitBehind.Ticks*Math.Pow(2,Math.Min(_countBehind,20)-1);
				WaitUntil(TimeSpan.FromTicks((long)Math.Min(ticks,WaitBehindMax.Ticks)),_timestampReadEnded);
			}
			if(_timestampReadBegun!=null && _asOfShown!=null && !_listNeeds.Any(x => x.IsUrgent)) {
				WaitUntil(GapForEvents,_timestampReadBegun.Value);
			}
			ApiFreshnessCall? callSave=_listSaves.FirstOrDefault(x => x.IsScreenNamed);//the oldest
			if(callSave!=null) {
				WaitUntil(HoldForSave,callSave.TimestampBegun);
			}
			return timeSpanWait;
		}

		private ApiFreshnessCall MakeCall(bool isSave,bool isScreenNamed,bool isVersionAllowed) {
			List<ApiAsOf> listAsked=_listNeeds.Where(x => x.Series!="").Select(x => new ApiAsOf(x.Series,x.Num)).ToList();
			if(_asOfShown!=null) {
				listAsked.Add(_asOfShown.Value);
			}
			return new ApiFreshnessCall(++_order,_countDraws,_timeProvider.GetTimestamp(),listAsked,isSave,isScreenNamed,isVersionAllowed);
		}

		private void End(ApiFreshnessCall call,bool isSave) {
			if(call.IsSave!=isSave) {
				throw new ArgumentException("This call is "+(call.IsSave ? "a save." : "a read."),nameof(call));
			}
			if(isSave) {
				if(!_listSaves.Remove(call)) {
					throw new InvalidOperationException("This save has ended already.");
				}
				if(_isOwnMissingInOk && !_listSaves.Any(x => x.IsDone)) {
					_isOwnMissingInOk=false;
					NoteOwnAwaitedAnew();
				}
				return;
			}
			if(_callRead!=call) {
				throw new InvalidOperationException("This read has ended already.");
			}
			_callRead=null;
			_timestampReadEnded=_timeProvider.GetTimestamp();
		}

		private void NoteOwnAwaitedAnew() {
			if(_timestampOwnMissing!=null) {
				_timestampOwnMissing=_timeProvider.GetTimestamp();
			}
		}

		private void NoteFailure() {
			_countFailures++;
			_timestampReadEnded=_timeProvider.GetTimestamp();
		}

		///<summary>Once for each save: said again when it ends, a save without a number would count as a later one.</summary>
		private void NoteOwn(ApiFreshnessCall call,ApiAsOf? asOf) {
			if(call.IsDone) {
				return;
			}
			call.IsDone=true;
			if(asOf==null) {
				AddNeed(new Need { IsOwn=true,IsUrgent=true });
			}
			else if(!IsShown(asOf.Value)) {
				AddNeed(new Need { Series=asOf.Value.Series,Num=asOf.Value.Num,IsOwn=true,IsUrgent=true });
			}
		}

		private void NoteSeriesLocked(ApiAsOf asOf) {
			if(_asOfShown!=null && asOf.Series!=_asOfShown.Value.Series) {
				AddNeed(new Need { Series=asOf.Series });
			}
		}

		private void AddNeed(Need need) {
			if(_isClosed) {
				return;
			}
			need.Order=++_order;
			if(need.IsOwn) {
				_timestampOwnMissing??=_timeProvider.GetTimestamp();
			}
			Need? needSame=_listNeeds.FirstOrDefault(x => x.Series==need.Series && x.IsOwn==need.IsOwn);
			if(needSame==null) {
				_listNeeds.Add(need);
				return;
			}
			needSame.Num=Math.Max(needSame.Num,need.Num);
			needSame.Order=need.Order;
			needSame.IsUrgent|=need.IsUrgent;
			needSame.IsWholeAsked|=need.IsWholeAsked;
		}

		private ApiFreshnessOutcome Judge(ApiFreshnessCall call,ApiAsOf asOf) {
			if(_isClosed) {
				return ApiFreshnessOutcome.Closed;
			}
			if(_isDrawing) {
				//The drawing itself let another answer in, on the same thread. It is asked for again after the drawing.
				AddNeed(new Need());
				return ApiFreshnessOutcome.TooOld;
			}
			if(IsTooOld(call,asOf)) {
				NoteSeriesLocked(asOf);
				NoteBehind(call,asOf);
				return ApiFreshnessOutcome.TooOld;
			}
			if(_isEditing) {
				AddNeed(new Need());
				return ApiFreshnessOutcome.HeldBack;
			}
			return ApiFreshnessOutcome.Drawn;
		}

		///<summary>Whether the answer lacks something that is shown, or a save of this computer. One that only lacks an event is not too old: it is no step back, and while events keep coming no answer would
		///ever be new enough.</summary>
		private bool IsTooOld(ApiFreshnessCall call,ApiAsOf asOf) {
			if(_listNeeds.Any(x => x.IsOwn && !x.IsMetBy(call,asOf))) {
				return true;
			}
			if(_asOfShown==null) {
				return false;
			}
			if(asOf.Series!=_asOfShown.Value.Series) {
				return call.Order<_orderSeries;//asked before the series that is shown was learned: the older of the two
			}
			//With the same number, what was asked for earlier may still lack a change that is shown and has no number yet.
			return asOf.Num<_asOfShown.Value.Num || (asOf.Num==_asOfShown.Value.Num && call.Order<_orderShown);
		}

		private void SetShown(ApiFreshnessCall call,ApiAsOf asOf) {
			if(_asOfShown==null || _asOfShown.Value.Series!=asOf.Series) {
				_orderSeries=++_order;
			}
			_asOfShown=asOf;
			_dateTimeRight=_timeProvider.GetLocalNow();
			_timestampUnanswered=null;
			_orderShown=call.Order;
			_listNeeds.RemoveAll(x => x.IsMetBy(call,asOf));
			if(!_listNeeds.Any(x => x.IsOwn)) {
				_timestampOwnMissing=null;
				_isOwnMissingInOk=false;
			}
			_countFailures=0;
			NoteBehind(call,asOf);
		}

		///<summary>An answer below what was known when it was asked for: the API is not that far yet, so the next one waits.</summary>
		private void NoteBehind(ApiFreshnessCall call,ApiAsOf asOf) {
			if(!call.IsSave) {
				_countBehind=call.ListAsked.Any(x => x.Series==asOf.Series && x.Num>asOf.Num) ? _countBehind+1 : 0;
			}
		}
		#endregion
	}
}
