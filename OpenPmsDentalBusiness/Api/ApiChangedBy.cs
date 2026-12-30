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
		///<summary>With the users whose marks the answer shows, or with the caller where the answer has no such member (ApiChangedBy.IsUserOfCaller).</summary>
		UserNum,
		///<summary>With the one record that the operation is about, by its key.</summary>
		Key,
		///<summary>With the mailboxes that were asked for.</summary>
		EmailAddressNum,
		///<summary>The specification says something that this program does not know: every event of these types concerns the screen.</summary>
		Unknown
	}

	///<summary>Some types of events, or families of them (patient.*), and what to compare.</summary>
	public sealed class ApiChangedByEvents {
		public IReadOnlyList<string> Types { get; }
		public ApiChangedByMember By { get; }
		///<summary>Names of parameters or of yes-or-no preferences: the entry counts only while one of them was sent, or is on. Null, and WhenParts too: always.</summary>
		public IReadOnlyCollection<string>? When { get; set; }
		///<summary>Parts of the answer, where the server decides which it has: the entry counts only while the answer names one of them (Parts), or one of When holds. Null: none.</summary>
		public IReadOnlyCollection<string>? WhenParts { get; set; }
		///<summary>A parameter for several keys: instead of the whole it is enough to ask for the events' keys with it (ApiChangedBy.IsKeyEnough). Null: there is none.</summary>
		public string? With { get; set; }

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
		private HashSet<long>? _hashSetPatNums;
		private readonly HashSet<long>? _hashSetClinicNums;
		private HashSet<long>? _hashSetTaskListNums;
		private HashSet<long>? _hashSetUserNums;
		private readonly DateTime? _dateFirst;
		private readonly DateTime? _dateLast;
		private HashSet<string>? _hashSetParameters;
		private HashSet<string>? _hashSetParts;
		private Func<string,bool>? _funcIsPreferenceOn;
		private long? _key;
		private long? _userNumCaller;
		private HashSet<long>? _hashSetEmailAddressNums;
		private Func<DateTime>? _funcGetDayMore;

		public ApiScreenScope(IEnumerable<long>? patNums=null,DateTime? dateFirst=null,DateTime? dateLast=null,IEnumerable<long>? clinicNums=null,IEnumerable<long>? taskListNums=null) {
			_hashSetPatNums=patNums?.ToHashSet();
			_hashSetClinicNums=clinicNums?.ToHashSet();
			_hashSetTaskListNums=taskListNums?.ToHashSet();
			_dateFirst=dateFirst?.Date;
			_dateLast=(dateLast??dateFirst)?.Date;
		}

		///<summary>The same with what else was asked. parameters: the names of all query parameters that are sent; null: not known, so each counts as sent. funcIsPreferenceOn: whether a yes-or-no preference is
		///on now; null or an exception: it counts as on. key: the one record that the operation is about. userNumCaller: the signed-in user. emailAddressNums: the mailboxes; null: any.</summary>
		public ApiScreenScope WithRequest(IEnumerable<string>? parameters=null,Func<string,bool>? funcIsPreferenceOn=null,long? key=null,long? userNumCaller=null,IEnumerable<long>? emailAddressNums=null) {
			ApiScreenScope apiScreenScope=(ApiScreenScope)MemberwiseClone();
			apiScreenScope._hashSetParameters=parameters?.ToHashSet(StringComparer.Ordinal);
			apiScreenScope._funcIsPreferenceOn=funcIsPreferenceOn;
			apiScreenScope._key=key;
			apiScreenScope._userNumCaller=userNumCaller;
			apiScreenScope._hashSetEmailAddressNums=emailAddressNums?.ToHashSet();
			return apiScreenScope;
		}

		///<summary>The same with one more day, as it is when an event comes: today, for a part of the answer that is today's whatever days were asked for.</summary>
		public ApiScreenScope WithDay(Func<DateTime> funcGetDay) {
			ApiScreenScope apiScreenScope=(ApiScreenScope)MemberwiseClone();
			apiScreenScope._funcGetDayMore=funcGetDay;
			return apiScreenScope;
		}

		///<summary>The same days and clinics with the patients that an answer says it covers (Covers).</summary>
		public ApiScreenScope WithPatients(IEnumerable<long> patNums) {
			return WithAnswer(patNums,null,null);
		}

		///<summary>False: it has all of them already, or is not limited to patients.</summary>
		internal bool TryAddPatients(IReadOnlyCollection<long> patNums,out ApiScreenScope apiScreenScope) {
			if(_hashSetPatNums==null || patNums.All(_hashSetPatNums.Contains)) {
				apiScreenScope=this;
				return false;
			}
			apiScreenScope=WithPatients(_hashSetPatNums.Concat(patNums));
			return true;
		}

		///<summary>The same with what an answer says of itself: Covers, TaskListNums, UserNums. Null: the answer does not say, and what was asked for stays.</summary>
		public ApiScreenScope WithAnswer(IEnumerable<long>? patNums,IEnumerable<long>? taskListNums,IEnumerable<long>? userNums) {
			ApiScreenScope apiScreenScope=(ApiScreenScope)MemberwiseClone();
			apiScreenScope._hashSetPatNums=patNums?.ToHashSet()??_hashSetPatNums;
			apiScreenScope._hashSetTaskListNums=taskListNums?.ToHashSet()??_hashSetTaskListNums;
			apiScreenScope._hashSetUserNums=userNums?.ToHashSet()??_hashSetUserNums;
			return apiScreenScope;
		}

		///<summary>The same with the parts that an answer says it has (Parts), where the server decides which (WhenParts). Null: not known, so each counts as there.</summary>
		public ApiScreenScope WithParts(IEnumerable<string>? parts) {
			ApiScreenScope apiScreenScope=(ApiScreenScope)MemberwiseClone();
			apiScreenScope._hashSetParts=parts?.ToHashSet(StringComparer.Ordinal);
			return apiScreenScope;
		}

		///<summary>Whether one of the names in When holds. preferences: the operation's, by name; any other name is a parameter.</summary>
		internal bool IsAnyOn(IReadOnlyCollection<string> names,IReadOnlyCollection<string> preferences) {
			return names.Any(x => preferences.Contains(x) ? IsPreferenceOn(x) : _hashSetParameters==null || _hashSetParameters.Contains(x));
		}

		internal bool HasAnyPart(IReadOnlyCollection<string> parts) {
			return _hashSetParts==null || parts.Any(_hashSetParts.Contains);
		}

		private bool IsPreferenceOn(string name) {
			try {
				return _funcIsPreferenceOn==null || _funcIsPreferenceOn(name);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Events: whether the preference "+name+" is on is not known: "+ex.GetType().Name);
				return true;
			}
		}

		///<summary>An event without the member to compare concerns every screen.</summary>
		internal bool IsConcerned(ApiEvent apiEvent,ApiChangedByMember by,bool isUserOfCaller=false) {
			switch(by) {
				case ApiChangedByMember.PatNum:
					return _hashSetPatNums==null || apiEvent.PatNum==null || apiEvent.PatNum==0 || _hashSetPatNums.Contains(apiEvent.PatNum.Value);
				case ApiChangedByMember.ClinicNum:
					return _hashSetClinicNums==null || apiEvent.ClinicNum==null || _hashSetClinicNums.Contains(apiEvent.ClinicNum.Value);
				case ApiChangedByMember.Day:
					return _dateFirst==null || apiEvent.Days==null || apiEvent.Days.Any(x => x>=_dateFirst && x<=_dateLast) || (_funcGetDayMore!=null && apiEvent.Days.Contains(_funcGetDayMore().Date));
				case ApiChangedByMember.TaskListNum:
					return _hashSetTaskListNums==null || apiEvent.TaskListNums==null || apiEvent.TaskListNums.Any(_hashSetTaskListNums.Contains);
				case ApiChangedByMember.Key:
					return _key==null || apiEvent.Key==null || apiEvent.Key==_key;
				case ApiChangedByMember.EmailAddressNum:
					if(apiEvent.EmailAddressNums!=null && apiEvent.EmailAddressNums.Count==0) {
						return false;//none of this user's mailboxes, so also when the screen's are not known
					}
					return _hashSetEmailAddressNums==null || apiEvent.EmailAddressNums==null || apiEvent.EmailAddressNums.Any(_hashSetEmailAddressNums.Contains);
				case ApiChangedByMember.UserNum when isUserOfCaller:
					return _userNumCaller==null || apiEvent.UserNum==null || apiEvent.UserNum==_userNumCaller;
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
		///<summary>A list that staff work down: no event tells of a row that newly belongs in it. So opening it and Refresh always ask the service, and an answer that was kept is never shown alone.</summary>
		public bool IsNewRows { get; }
		///<summary>The answer has no member UserNums, so an event compared by user is the caller's or not. Where it has one, a null in it is any user, and that must not be taken for the caller.</summary>
		public bool IsUserOfCaller { get; }
		///<summary>The specification says something of the whole that this program does not know: every event concerns the screen.</summary>
		public bool IsUnknown { get; }

		public ApiChangedBy(IEnumerable<ApiChangedByEvents> events,bool isByDate=false,bool isByClock=false,bool isByRights=false,IEnumerable<string>? preferences=null,bool isNewRows=false,
			bool isUserOfCaller=false,bool isUnknown=false)
		{
			ListEvents=events.ToList();
			IsByDate=isByDate;
			IsByClock=isByClock;
			IsByRights=isByRights;
			IsNewRows=isNewRows;
			IsUserOfCaller=isUserOfCaller;
			IsUnknown=isUnknown;
			Preferences=new HashSet<string>(preferences??Array.Empty<string>(),StringComparer.Ordinal);
		}

		///<summary>Whether the event may have changed an answer with this scope.</summary>
		public bool IsConcerned(ApiEvent apiEvent,ApiScreenScope apiScreenScope) {
			return IsUnknown || (apiEvent.Type==TypeChangesUnknown && apiEvent.Types==null) || ListEvents.Any(x => IsConcerned(x,apiEvent,apiScreenScope));
		}

		private bool IsConcerned(ApiChangedByEvents apiChangedByEvents,ApiEvent apiEvent,ApiScreenScope apiScreenScope) {
			if(apiEvent.Type==TypeChangesUnknown) {
				return apiChangedByEvents.Types.Any(x => apiEvent.Types!.Any(y => IsOverlapping(x,y))) && IsCounted(apiChangedByEvents,apiScreenScope);
			}
			return apiChangedByEvents.Types.Any(x => ApiEventParser.IsMatch(x,apiEvent.Type)) && IsCounted(apiChangedByEvents,apiScreenScope)
				&& apiScreenScope.IsConcerned(apiEvent,apiChangedByEvents.By,IsUserOfCaller);
		}

		private bool IsCounted(ApiChangedByEvents apiChangedByEvents,ApiScreenScope apiScreenScope) {
			if((apiChangedByEvents.When==null && apiChangedByEvents.WhenParts==null) || apiChangedByEvents.By==ApiChangedByMember.Unknown) {
				return true;
			}
			return (apiChangedByEvents.When!=null && apiScreenScope.IsAnyOn(apiChangedByEvents.When,Preferences)) || (apiChangedByEvents.WhenParts!=null && apiScreenScope.HasAnyPart(apiChangedByEvents.WhenParts));
		}

		///<summary>For an event that concerns the screen: whether it is enough to ask for its Key with the parameter, instead of the whole again. What is asked for so and is not in the answer is not on the screen
		///any more. False when one of the entries that it concerns needs the whole.</summary>
		public bool IsKeyEnough(ApiEvent apiEvent,ApiScreenScope apiScreenScope,out string parameter) {
			parameter="";
			if(IsUnknown || apiEvent.Key==null || apiEvent.Type==TypeChangesUnknown) {
				return false;
			}
			List<string?> listWith=ListEvents.Where(x => IsConcerned(x,apiEvent,apiScreenScope)).Select(x => x.By==ApiChangedByMember.Unknown ? null : x.With).Distinct().ToList();
			if(listWith.Count!=1 || listWith[0]==null) {
				return false;
			}
			parameter=listWith[0]!;
			return true;
		}

		///<summary>Whether a type or family has a type in common with another.</summary>
		internal static bool IsOverlapping(string pattern,string patternOther) {
			return ApiEventParser.IsMatch(pattern,patternOther) || ApiEventParser.IsMatch(patternOther,pattern);
		}
	}
}
