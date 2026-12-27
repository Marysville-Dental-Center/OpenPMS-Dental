// API-READS, piece G4 (docs/specs/api-reads.md, section 4.3): what makes a screen out of date, as its operation says it in the specification (x-changed-by), and whether an event concerns it. The
// specification names the types and what to compare, system.screens_changed too, which stands for one that the user may not see; no list of types is kept here. In doubt an event concerns: a call too many is cheaper than an old screen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>What an event of a type is compared with (By in x-changed-by).</summary>
	public enum ApiChangedByMember {
		///<summary>With nothing: every such event concerns the screen.</summary>
		All,
		///<summary>With the patients that the answer covers.</summary>
		PatNum,
		///<summary>With the days that were asked for.</summary>
		Day,
		///<summary>With the clinics that were asked for.</summary>
		ClinicNum,
		///<summary>With the task lists that were asked for or that the answer shows, 0 for the main trunk.</summary>
		TaskListNum,
		///<summary>With the users whose marks the answer shows.</summary>
		UserNum
	}

	///<summary>Some types of events, or families of them (patient.*), and what to compare.</summary>
	public sealed class ApiChangedByEvents {
		public IReadOnlyList<string> Types { get; }
		public ApiChangedByMember By { get; }

		public ApiChangedByEvents(ApiChangedByMember by,params string[] types) {
			if(types.Length==0 || !types.All(ApiEventParser.IsPattern)) {
				throw new ArgumentException("Not types of events.",nameof(types));
			}
			By=by;
			Types=types;
		}
	}

	///<summary>What one answer is about: the patients it covers, the days and the clinics that were asked for, the task lists and the users it shows. Null: not known, or all of them, so every event passes that comparison.</summary>
	public sealed class ApiScreenScope {
		private readonly HashSet<long>? _hashSetPatNums;
		private readonly HashSet<long>? _hashSetClinicNums;
		private readonly HashSet<long>? _hashSetTaskListNums;
		private readonly HashSet<long>? _hashSetUserNums;
		private readonly DateTime? _dateFirst;
		private readonly DateTime? _dateLast;

		public ApiScreenScope(IEnumerable<long>? patNums=null,DateTime? dateFirst=null,DateTime? dateLast=null,IEnumerable<long>? clinicNums=null,IEnumerable<long>? taskListNums=null) {
			_hashSetPatNums=patNums?.ToHashSet();
			_hashSetClinicNums=clinicNums?.ToHashSet();
			_hashSetTaskListNums=taskListNums?.ToHashSet();
			_dateFirst=dateFirst?.Date;
			_dateLast=(dateLast??dateFirst)?.Date;
		}

		private ApiScreenScope(ApiScreenScope apiScreenScope,IEnumerable<long>? patNums,IEnumerable<long>? taskListNums,IEnumerable<long>? userNums) {
			_hashSetPatNums=patNums?.ToHashSet()??apiScreenScope._hashSetPatNums;
			_hashSetTaskListNums=taskListNums?.ToHashSet()??apiScreenScope._hashSetTaskListNums;
			_hashSetUserNums=userNums?.ToHashSet()??apiScreenScope._hashSetUserNums;
			_hashSetClinicNums=apiScreenScope._hashSetClinicNums;
			_dateFirst=apiScreenScope._dateFirst;
			_dateLast=apiScreenScope._dateLast;
		}

		///<summary>The same days and clinics with the patients that an answer says it covers (Covers).</summary>
		public ApiScreenScope WithPatients(IEnumerable<long> patNums) {
			return WithAnswer(patNums,null,null);
		}

		///<summary>The same with what an answer says of itself: Covers, TaskListNums, UserNums. Null: the answer does not say, and what was asked for stays.</summary>
		public ApiScreenScope WithAnswer(IEnumerable<long>? patNums,IEnumerable<long>? taskListNums,IEnumerable<long>? userNums) {
			return new ApiScreenScope(this,patNums,taskListNums,userNums);
		}

		///<summary>An event without the member to compare concerns every screen.</summary>
		internal bool IsConcerned(ApiEvent apiEvent,ApiChangedByMember by) {
			switch(by) {
				case ApiChangedByMember.PatNum:
					return _hashSetPatNums==null || apiEvent.PatNum==null || apiEvent.PatNum==0 || _hashSetPatNums.Contains(apiEvent.PatNum.Value);
				case ApiChangedByMember.ClinicNum:
					return _hashSetClinicNums==null || apiEvent.ClinicNum==null || _hashSetClinicNums.Contains(apiEvent.ClinicNum.Value);
				case ApiChangedByMember.Day:
					return _dateFirst==null || apiEvent.Days==null || apiEvent.Days.Any(x => x>=_dateFirst && x<=_dateLast);
				case ApiChangedByMember.TaskListNum:
					return _hashSetTaskListNums==null || apiEvent.TaskListNums==null || apiEvent.TaskListNums.Any(_hashSetTaskListNums.Contains);
				case ApiChangedByMember.UserNum:
					return _hashSetUserNums==null || apiEvent.UserNum==null || _hashSetUserNums.Contains(apiEvent.UserNum.Value);
				default:
					return true;
			}
		}
	}

	///<summary>x-changed-by of one operation. A list of one table's rows has none; its events are those of its resource, compared with nothing.</summary>
	public sealed class ApiChangedBy {
		///<summary>Something may have changed that no other event tells. It concerns every screen that has one of the types it names, and without types every screen.</summary>
		public const string TypeChangesUnknown="system.changes_unknown";
		public IReadOnlyList<ApiChangedByEvents> ListEvents { get; }
		///<summary>Another day changes the answer.</summary>
		public bool IsByDate { get; }
		///<summary>The answer changes with time by itself.</summary>
		public bool IsByClock { get; }
		///<summary>The user's permissions or clinics change the answer. Told by ApiEventStream.NoteRightsChanged.</summary>
		public bool IsByRights { get; }
		///<summary>The preferences that change the answer, by name.</summary>
		public IReadOnlyCollection<string> Preferences { get; }

		public ApiChangedBy(IEnumerable<ApiChangedByEvents> events,bool isByDate=false,bool isByClock=false,bool isByRights=false,IEnumerable<string>? preferences=null) {
			ListEvents=events.ToList();
			IsByDate=isByDate;
			IsByClock=isByClock;
			IsByRights=isByRights;
			Preferences=new HashSet<string>(preferences??Array.Empty<string>(),StringComparer.Ordinal);
		}

		///<summary>Whether the event may have changed an answer with this scope.</summary>
		public bool IsConcerned(ApiEvent apiEvent,ApiScreenScope apiScreenScope) {
			if(apiEvent.Type==TypeChangesUnknown) {
				return apiEvent.Types==null || ListEvents.Any(x => x.Types.Any(y => apiEvent.Types.Any(z => IsOverlapping(y,z))));
			}
			foreach(ApiChangedByEvents apiChangedByEvents in ListEvents) {
				foreach(string pattern in apiChangedByEvents.Types) {
					if(ApiEventParser.IsMatch(pattern,apiEvent.Type) && apiScreenScope.IsConcerned(apiEvent,apiChangedByEvents.By)) {
						return true;
					}
				}
			}
			return false;
		}

		///<summary>Whether a type or family has a type in common with another.</summary>
		internal static bool IsOverlapping(string pattern,string patternOther) {
			return ApiEventParser.IsMatch(pattern,patternOther) || ApiEventParser.IsMatch(patternOther,pattern);
		}
	}
}
