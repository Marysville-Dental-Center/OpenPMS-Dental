// Runs the actions of one area on both sides and compares after each (docs/specs/api-trial.md, section 3).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using OpenPmsDentalBusiness;
using Task=System.Threading.Tasks.Task;

namespace ApiTrialTests {
	///<summary>The two databases, from the same start.</summary>
	public interface ITrialPair:IDisposable {
		TrialDatabaseAddress AddressA { get; }
		TrialDatabaseAddress AddressB { get; }
		///<summary>The image folder of each side, which its database names (DocPath).</summary>
		string FolderA { get; }
		string FolderB { get; }
		///<summary>Database B is the service's; false when the program writes both itself.</summary>
		bool IsRouted { get; }
		///<summary>The stand-in for the mail server; null for a trial without one.</summary>
		TrialMail? Mail { get; }
		///<summary>Both as at the start, and B's next numbers far from A's (KeyNumbers.SetApart).</summary>
		void Reset(IEnumerable<string> tablesChanged);
	}

	public sealed class TrialRun:IDisposable {
		private static readonly TimeSpan _timeSpanMidnight=TimeSpan.FromMinutes(2);
		///<summary>Between the last write before an action and the action, so that a time it writes again is another one, whatever clock it is from.</summary>
		private static readonly TimeSpan _timeSpanBeforeAct=TimeSpan.FromMilliseconds(1050);
		private readonly ITrialPair _trialPair;
		private readonly AllowedList _allowedList;
		private readonly KnownFaults _knownFaults;
		private readonly ClassDefaults _classDefaults=ClassDefaults.Read();
		private readonly HashSet<string> _hashSetChangedSinceReset=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The actions since the last reset that left the databases apart in a way that is allowed: only a difference that is not allowed costs a reset.</summary>
		private readonly HashSet<string> _hashSetAllowedSinceReset=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The tables in which the two databases differ since the last reset, as an allowed difference left them.</summary>
		private readonly HashSet<string> _hashSetTablesAllowed=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The rows since the last reset that only one side added and may add, or that only the other side deleted and may delete, "table<tab>key": at the end they are nobody's partners, not each other's either.</summary>
		private readonly HashSet<string> _hashSetAloneA=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetAloneB=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The files since the last reset that only this side left when their row went, as an allowed line says.</summary>
		private readonly HashSet<string> _hashSetFilesLeftA=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetFilesLeftB=new HashSet<string>(StringComparer.Ordinal);
		///<summary>Those of them that came when a save was sent again. That is reported there; that changing back deletes them too is not a second difference.</summary>
		private readonly HashSet<string> _hashSetSentAgainB=new HashSet<string>(StringComparer.Ordinal);
		private readonly DateTime _dateTimeStart=DateTime.Now;
		private DateTime _dateTimeActed;
		///<summary>When the last arranged row, or somebody else's change, was written at the latest.</summary>
		private DateTime _dateTimeWritten;
		private KeyPairs _keyPairs=new KeyPairs();
		private ColumnRules _columnRules=new ColumnRules();
		private DatabaseWatcher? _databaseWatcherA;
		private DatabaseWatcher? _databaseWatcherB;
		private FileWatcher? _fileWatcherA;
		private FileWatcher? _fileWatcherB;
		///<summary>Of a list that sends mail: what each side sent. Null for any other.</summary>
		private MailWatcher? _mailWatcherA;
		private MailWatcher? _mailWatcherB;
		private SideProcess? _sideProcessA;
		private SideProcess? _sideProcessB;
		///<summary>Another computer on database B, for what two do at once.</summary>
		private SideProcess? _sideProcessOther;
		///<summary>The two databases do not hold the same any more (two at once).</summary>
		private bool _isApart;
		///<summary>Whether the last race's SayAfter said something.</summary>
		private bool _isSaidAfter;
		///<summary>What the comparisons of the last race noted (Comparer.Notes).</summary>
		private List<string> _listNotesOfRace=new List<string>();
		///<summary>What the two and what looks afterwards asked of the service.</summary>
		private readonly List<string> _listRequestsOfRace=new List<string>();
		///<summary>The action that ran last since the start or the reset: rows that turn up later are its.</summary>
		private ActionResult? _actionResultLast;
		public TrialResult Result { get; }
		///<summary>Which of the areas that are on together the service does not serve, and what is missing; "" when nothing is. Such an area is not run.</summary>
		public string NotServed { get; private set; }="";
		///<summary>After this no action begins any more; what was not run is a problem of the result.</summary>
		public DateTime Limit { get; set; }=DateTime.MaxValue;
		///<summary>Part of the name of the actions to run, or a name with the beginning of an old row: "An old row is set complete [zero-date". Several are separated by ";;". "": all actions.</summary>
		public string Words { get; set; }="";
		private const string WORDS_SEPARATOR=";;";
		///<summary>Two times that differ by less may differ because something else kept the computer busy.</summary>
		private static readonly TimeSpan _timeSpanBusy=TimeSpan.FromMinutes(1);

		///<summary>knownFaults: of the service's build, null for direct against direct.</summary>
		public TrialRun(ITrialPair trialPair,string area,AllowedList allowedList,KnownFaults? knownFaults=null) {
			_trialPair=trialPair;
			_allowedList=allowedList;
			_knownFaults=knownFaults??new KnownFaults("");
			Actions.ActionList actionList=Actions.ActionLists.Get(area);
			Result=new TrialResult(area,Actions.ActionLists.GetTables(area),trialPair.IsRouted) { AreasWithoutOperations=actionList.AreasWithoutOperations,HasPrivateList=_knownFaults.HasPrivateList };
			Result.AreasTested.AddRange(actionList.AreasTestedToo);
			Actions.ActionLists.CheckMail(area,trialPair);
			Start();
		}

		///<summary>Leaves both databases as at the start.</summary>
		public void Dispose() {
			Stop();
			_databaseWatcherA?.Dispose();
			_databaseWatcherB?.Dispose();
			_trialPair.Reset(_hashSetChangedSinceReset.ToList());
		}

		private void Stop() {
			_sideProcessA?.Dispose();
			_sideProcessB?.Dispose();
			_sideProcessOther?.Dispose();
			_sideProcessOther=null;
		}

		///<summary>New processes on both databases as they are now.</summary>
		private void Start() {
			Stopwatch stopwatch=Stopwatch.StartNew();
			TrialGuard.CheckPair(_trialPair.AddressA,_trialPair.AddressB);
			KeyNumbers.CheckApart(_trialPair.AddressA,_trialPair.AddressB);
			Both(() => _sideProcessA=new SideProcess(_trialPair.AddressA),() => _sideProcessB=MakeSideProcessB());
			if(_trialPair.IsRouted) {
				NotServed=_sideProcessB!.Call(SideHost.NOT_SERVED,Result.Area);
			}
			//After the processes have started: what the program's start writes is no action's.
			TimeSpan timeSpanProcesses=stopwatch.Elapsed;
			if(_databaseWatcherA==null) {
				Both(() => _databaseWatcherA=new DatabaseWatcher(_trialPair.AddressA),() => _databaseWatcherB=new DatabaseWatcher(_trialPair.AddressB));
				_fileWatcherA=new FileWatcher(_trialPair.FolderA);
				_fileWatcherB=new FileWatcher(_trialPair.FolderB);
				_columnRules=ReadColumnRules(_databaseWatcherA!);
			}
			else {
				_fileWatcherA!.ReadAgain();
				_fileWatcherB!.ReadAgain();
				Both(() => _databaseWatcherA.ReadAgain(_hashSetChangedSinceReset),() => _databaseWatcherB!.ReadAgain(_hashSetChangedSinceReset));
			}
			if(Actions.ActionLists.Get(Result.Area).NeedsMail) {//a reset has emptied the folders and begins the numbers again
				_mailWatcherA=new MailWatcher(_trialPair.Mail!.FolderDirect);
				_mailWatcherB=_trialPair.Mail.FolderRouted==_trialPair.Mail.FolderDirect ? _mailWatcherA : new MailWatcher(_trialPair.Mail.FolderRouted);
			}
			_keyPairs=new KeyPairs();
			_hashSetChangedSinceReset.Clear();
			_hashSetAllowedSinceReset.Clear();
			_hashSetTablesAllowed.Clear();
			_hashSetAloneA.Clear();
			_hashSetAloneB.Clear();
			_hashSetFilesLeftA.Clear();
			_hashSetFilesLeftB.Clear();
			_hashSetSentAgainB.Clear();
			_isApart=false;
			_actionResultLast=null;
			Result.Starts.Add(timeSpanProcesses.TotalSeconds.ToString("0.0",CultureInfo.InvariantCulture)+" s for the two processes, "
				+(stopwatch.Elapsed-timeSpanProcesses).TotalSeconds.ToString("0.0",CultureInfo.InvariantCulture)+" s to read the databases");
		}

		private SideProcess MakeSideProcessB() {
			return new SideProcess(_trialPair.AddressB,_trialPair.IsRouted ? string.Join(",",Actions.ActionLists.Get(Result.Area).AreasRouted) : "");
		}

		private void Reset() {
			Stop();
			_trialPair.Reset(_hashSetChangedSinceReset.ToList());
			Start();
		}

		///<summary>isPart: the database has only some of the program's tables.</summary>
		public static ColumnRules ReadColumnRules(DatabaseWatcher databaseWatcher,bool isPart=false) {
			ColumnRules columnRules=new ColumnRules();
			columnRules.AddFile(RepoFile.Find("tests","ApiTrialTests","Columns.tsv"),databaseWatcher.Shapes,isPart);
			databaseWatcher.ColumnsOnUpdate.ForEach(x => columnRules.Add(x.Table,x.Column,new ColumnRule(ColumnKind.Time)));
			columnRules.AddFromClasses(RepoFile.Find("OpenPmsDentalBusiness","TableTypes"),databaseWatcher.Shapes);
			return columnRules;
		}

		///<summary>Everything is done as this user of the start instead of each action's own; "" for the usual run. What the program does not let that user begin must not be possible on
		///the routed side either, and everything else has to be the same.</summary>
		public string UserAsked {
			get => Result.User;
			set => Result.User=value=="" ? "" : TrialUser.All.Contains(value) ? value : throw new ArgumentException("The start has no user "+value+".");
		}

		public bool IsAskedFor(string name) {
			return IsAskedFor(name,Words);
		}

		public static bool IsAskedFor(string name,string words) {
			return words.Split(WORDS_SEPARATOR).Any(x => name.Contains(x,StringComparison.OrdinalIgnoreCase) || x.StartsWith(name+" [",StringComparison.OrdinalIgnoreCase));
		}

		///<summary>Whether what is allowed for the action has to happen in this run: not for two at once, where chance decides who is first and how far the second gets, nor when only some of
		///its old rows are asked for.</summary>
		public static bool MustHappen(Actions.ActionList actionList,string words,string name) {
			return !actionList.Races.Any(x => x.Name==name) && words.Split(WORDS_SEPARATOR).Any(x => name.Contains(x,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>name: with its old row. The action's own name asks for all its rows.</summary>
		private bool IsRowAskedFor(string name) {
			return Words.Split(WORDS_SEPARATOR).Any(x => name.Contains(x,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>All actions of the area that are asked for, the old rows last because they are many, and then what two do at once. The result is written after each: what is known so far
		///can be read, also after a run that was stopped.</summary>
		public void RunArea(params string[] namesExcept) {
			Actions.ActionList actionList=Actions.ActionLists.Get(Result.Area);
			Result.IsPart=Words!="";
			bool areOldRowsBegun=false;
			foreach(TrialAction trialAction in actionList.Actions.Where(x => IsAskedFor(x.Name) && !namesExcept.Contains(x.Name)).OrderBy(x => x.KindsOf!="")) {
				if(trialAction.KindsOf!="" && !areOldRowsBegun) {
					areOldRowsBegun=true;
					ResetBeforeOldRows();
				}
				Run(trialAction);
				Result.Write();
				if(IsNothingAsked()) {
					return;
				}
			}
			Finish(isEverythingCompared:true);
			int roundsOfStart=0;
			foreach(TrialRace trialRace in actionList.Races.Where(x => IsAskedFor(x.Name) && !namesExcept.Contains(x.Name) && !IsOverLimit(x.Name))) {
				for(_round=1;_round<=Rounds && !(_round>1 && DateTime.Now>Limit);_round++) {
					if(roundsOfStart==ROUNDS_OF_A_START || _drawingHandlesMost>DRAWING_HANDLES_OF_A_START) {
						LookForLateRows();
						Reset();
						roundsOfStart=0;
						_drawingHandlesMost=0;
					}
					roundsOfStart++;
					Run(trialRace);
					Result.Write();
				}
			}
		}

		///<summary>The old rows are those of the start: an action before them (a correction of Database Maintenance) may have deleted or changed some.</summary>
		private void ResetBeforeOldRows() {
			if(!_isApart) {
				LookForLateRows();//resets when they differ
			}
			if(!_isApart && _hashSetChangedSinceReset.Count==0) {
				return;
			}
			if(!_isApart) {
				CompareEverything("before the old rows");
			}
			Reset();
		}

		///<summary>True when the run goes past the API, and then the result says that it was stopped.</summary>
		private bool IsNothingAsked() {
			if(!Result.IsNothingAsked()) {
				return false;
			}
			Result.Problems.Add("stopped: "+TrialResult.MAX_CHANGES_WITHOUT_REQUEST+" actions changed something, and none of them asked anything of the service. What comes after them was not run.");
			Result.Write();
			return true;
		}

		#region One action
		public void Run(TrialAction trialAction) {
			if(IsOverLimit(trialAction.Name)) {
				return;
			}
			if(UserAsked!="" && trialAction.User==TrialUser.Administrator && trialAction.Permission==EnumPermType.None) {
				Result.Actions.Add(new ActionResult { ActionName=trialAction.Name,Name=trialAction.Name,SkippedBecause="only an administrator does it, and the action does not say what the window asks" });
				return;
			}
			if(trialAction.KindsOf=="") {
				Run(trialAction,"",0);
				return;
			}
			List<(string Kind,long Key)> listKinds=_databaseWatcherA!.ReadKinds(trialAction.KindsOf);
			if(listKinds.Count==0) {
				Result.Actions.Add(new ActionResult { ActionName=trialAction.Name,Name=trialAction.Name,SkippedBecause="the start has no old rows of "+trialAction.KindsOf });
			}
			if(UserAsked!="") {//what a user may do does not depend on how old the row is
				listKinds=listKinds.Where(x => !trialAction.RowsLeftOut.ContainsKey(x.Key)).Take(1).ToList();
			}
			foreach((string kind,long key) in listKinds) {
				if(!IsRowAskedFor(GetName(trialAction,kind,key))) {
					continue;
				}
				if(trialAction.RowsLeftOut.TryGetValue(key,out string? reason)) {
					Result.Actions.Add(new ActionResult { ActionName=trialAction.Name,Name=GetName(trialAction,kind,key),SkippedBecause=reason });
					continue;
				}
				if(IsOverLimit(GetName(trialAction,kind,key)+" and the old rows after it")) {
					return;
				}
				Run(trialAction,kind,key);
				Result.Write();//its old rows can take half an hour
				if(Result.IsNothingAsked()) {
					return;
				}
			}
		}

		///<summary>kind and key: the old row it runs on, "" and 0 for an action that arranges its own. Through the API, beside other work on the computer: what only the moment may have made
		///is run once more, by itself on databases that were just reset, before it counts. So is what an allowed difference of an earlier action may have made: a check of Database Maintenance
		///also finds the rows that only one side had left.</summary>
		public ActionResult Run(TrialAction trialAction,string kind,long key) {
			HashSet<string> hashSetTablesApart=new HashSet<string>(_hashSetTablesAllowed,StringComparer.Ordinal);
			ActionResult actionResult=RunGuarded(trialAction,kind,key);
			if(!_trialPair.IsRouted || actionResult.DifferencesNotAllowed.Count==0
				|| (!actionResult.DifferencesNotAllowed.All(IsOfTheMoment) && !IsInTablesApart(actionResult.DifferencesNotAllowed,hashSetTablesApart)))
			{
				return actionResult;
			}
			Result.Actions.Remove(actionResult);
			ActionResult actionResultAgain=RunGuarded(trialAction,kind,key);
			actionResultAgain.FirstRun=actionResult.DifferencesNotAllowed.Select(x => x.ToString()).ToList();
			return actionResultAgain;
		}

		///<summary>Whether a difference is in a table that was not the same on both sides before the action began. What is said has no table: it alone is no reason.</summary>
		public static bool IsInTablesApart(IEnumerable<Difference> differences,ICollection<string> collectionTablesApart) {
			return differences.Any(x => x.Kind!=DifferenceKind.Said && collectionTablesApart.Contains(x.Table));
		}

		///<summary>A time that is a little different, or an answer that did not come.</summary>
		private static bool IsOfTheMoment(Difference difference) {
			return IsNoAnswer(difference.ValueA) || IsNoAnswer(difference.ValueB) || (difference.Kind==DifferenceKind.Value && IsMoment(difference.ValueA,out DateTime dateTimeA)
				&& IsMoment(difference.ValueB,out DateTime dateTimeB) && (dateTimeA-dateTimeB).Duration()<_timeSpanBusy);
		}

		private static bool IsNoAnswer(string value) {
			return Regex.IsMatch(value,@"is not answering|\bdid not answer in\b|TimeoutException|TaskCanceledException",RegexOptions.CultureInvariant);
		}

		private static bool IsMoment(string value,out DateTime dateTime) {
			return DateTime.TryParseExact(value,new[] { "yyyy-MM-dd HH:mm:ss","yyyy-MM-dd HH:mm:ss.FFFFFF" },CultureInfo.InvariantCulture,DateTimeStyles.None,out dateTime);
		}

		private ActionResult RunGuarded(TrialAction trialAction,string kind,long key) {
			return RunGuarded(trialAction.Name,GetName(trialAction,kind,key),() => RunOnce(trialAction,kind,key));
		}

		///<summary>A run is long: an action that hangs (SideProcess ends its process after its limit), whose process ends, or that cannot be arranged is reported, and the next one starts clean.</summary>
		private ActionResult RunGuarded(string actionName,string name,Func<ActionResult> funcRun) {
			int count=Result.Actions.Count;
			try {
				return funcRun();
			}
			catch(Exception ex) when((ex is TimeoutException || ex is InvalidOperationException) && !ex.Message.Contains(nameof(TrialRefusedException))) {
				Result.Actions.RemoveRange(count,Result.Actions.Count-count);
				ActionResult actionResult=new ActionResult { ActionName=actionName,Name=name };
				actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.Said,"said","","","","The action did not come to its end:",ex.GetType().Name+": "+ex.Message));
				Result.Actions.Add(actionResult);
				Stop();
				ReadChanges();//what it wrote before it failed: direct against direct, only the tables that are known to have changed are put back
				Reset();
				return actionResult;
			}
		}

		///<summary>Each difference by itself.</summary>
		private void Explain(ActionResult actionResult) {
			actionResult.KnownFaults=_knownFaults.Find(Result.Area,actionResult.Name,actionResult.Requests);
			actionResult.AreEmptyFormsKnown=_knownFaults.HasEmptyForms;
			List<(Difference Difference,KnownFault? Fault)> listFaults=actionResult.DifferencesNotAllowed.Except(actionResult.GetEmptyForms())
				.Select(x => (Difference: x,Fault: _knownFaults.FindFor(Result.Area,actionResult.Name,actionResult.Requests,x))).Where(x => x.Fault!=null).ToList();
			actionResult.Explanations=listFaults.ToDictionary(x => x.Difference,x => x.Fault!.ToString());
			actionResult.ExplainedByPrivateList=new HashSet<Difference>(listFaults.Where(x => x.Fault!.IsPrivate).Select(x => x.Difference));
		}

		private static string GetName(TrialAction trialAction,string kind,long key) {
			return trialAction.Name+(kind=="" ? "" : " ["+kind+" "+key.ToString(CultureInfo.InvariantCulture)+"]");
		}

		///<summary>True once the limit is over, and then the result names what was left out.</summary>
		private bool IsOverLimit(string name) {
			if(DateTime.Now<Limit) {
				return false;
			}
			Result.Problems.Add("not run, the time for the area was over: "+name);
			return true;
		}

		private ActionResult RunOnce(TrialAction trialAction,string kind,long key) {
			WaitForMidnight();
			Stopwatch stopwatch=Stopwatch.StartNew();
			if(_isApart) {
				Reset();
			}
			ActionResult actionResult=new ActionResult { ActionName=trialAction.Name,Name=GetName(trialAction,kind,key) };
			LookForLateRows();
			if(!IsUserAskedAllowed(trialAction.Name)) {//that the API refuses it too, a run as each action's own user checks (CheckWithoutPermission)
				actionResult.HasChangedNothing=true;
				actionResult.ChangesNothingBecause=TrialResult.NOT_ALLOWED;
				actionResult.Elapsed=stopwatch.Elapsed;
				Result.Actions.Add(actionResult);
				return actionResult;
			}
			List<Difference> listDifferences=Arrange(trialAction,kind,key);
			if(listDifferences.Count>0 && _actionResultLast!=null) {
				//The action's own fault, or rows that the one before it wrote late, in the middle of this one's: once more on databases that nobody works on.
				ActionResult actionResultBefore=_actionResultLast;
				//Where an allowed difference left a table different, arranging differs too (the providers are numbered from another order): nobody wrote late.
				List<Difference> listDifferencesFirst=listDifferences.Where(x => !_hashSetTablesAllowed.Contains(x.Table)).ToList();
				Reset();
				listDifferences=Arrange(trialAction,kind,key);
				if(listDifferences.Count==0) {
					AddLate(actionResultBefore,listDifferencesFirst);
				}
			}
			else if(listDifferences.Count==0 && LookForLateRows()) {//the databases are reset
				listDifferences=Arrange(trialAction,kind,key);
			}
			Result.Actions.Add(actionResult);
			if(listDifferences.Count>0) {
				actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.Said,"said","","","","The two sides did not start alike:",""));
				actionResult.DifferencesNotAllowed.AddRange(listDifferences);
			}
			else {
				Act(trialAction,actionResult);
			}
			actionResult.Elapsed=stopwatch.Elapsed;
			if(actionResult.DifferencesNotAllowed.Count>0) {
				Explain(actionResult);
				Reset();
			}
			else {
				_actionResultLast=actionResult;
			}
			return actionResult;
		}

		///<summary>Whether the window would let the one user of the run begin; true when each action has its own.</summary>
		private bool IsUserAskedAllowed(string name) {
			if(UserAsked=="") {
				return true;
			}
			CallBoth(SideHost.SIGN_IN,UserAsked);
			return _sideProcessA!.Call(SideHost.IS_ALLOWED,Result.Area,name)=="1";
		}

		///<summary>What is there before the action, direct on both sides, and then the pause. Comparing it pairs the keys of its rows; what it returns is a fault of the action or of
		///the harness.</summary>
		private List<Difference> Arrange(TrialAction trialAction,string kind,long key) {
			CallBoth(SideHost.SIGN_IN,UserAsked!="" ? UserAsked : trialAction.User);
			List<Difference> listDifferences=CompareDirect(SideHost.ARRANGE,trialAction.Name,kind,key.ToString(CultureInfo.InvariantCulture));
			if(trialAction.Read!=null) {
				CallBoth(SideHost.READ,Result.Area,trialAction.Name);
			}
			if(trialAction.Between!=null) {
				listDifferences.AddRange(CompareDirect(SideHost.BETWEEN,trialAction.Name));
			}
			//Database Maintenance starts from a clean list: what an allowed difference left on one side only is deleted there.
			listDifferences.RemoveAll(x => KeyPairs.IsEndOfOneLeftAlone(x,_hashSetAloneA,_hashSetAloneB));
			TimeSpan timeSpanLeft=_dateTimeWritten+_timeSpanBeforeAct-DateTime.Now;
			if(timeSpanLeft>TimeSpan.Zero) {
				Thread.Sleep(timeSpanLeft);
			}
			return listDifferences;
		}

		///<summary>Rows written after an action was compared (by a job, or after the answer): they are that action's, not the next one's. True when they differ and the databases were
		///reset.</summary>
		private bool LookForLateRows() {
			if(_actionResultLast==null) {
				return false;
			}
			(SideResult sideResultA,SideResult sideResultB)=ReadChanges();
			if(sideResultA.After.Count==0 && !sideResultA.AreFilesChanged && !sideResultB.AreFilesChanged) {
				return false;
			}
			sideResultA.Start=sideResultB.Start=_dateTimeActed;
			sideResultA.End=sideResultB.End=DateTime.Now;
			ActionResult actionResultBefore=_actionResultLast;
			actionResultBefore.TablesChanged=actionResultBefore.TablesChanged.Union(sideResultA.After.Keys).OrderBy(x => x,StringComparer.Ordinal).ToList();
			if(!AddLate(actionResultBefore,new Comparer(_columnRules,_keyPairs).Compare(sideResultA,sideResultB))) {
				return false;
			}
			Reset();
			return true;
		}

		///<summary>False when all of it is allowed.</summary>
		private bool AddLate(ActionResult actionResultBefore,List<Difference> listDifferences) {
			List<Difference> listNotAllowed=_allowedList.GetNotAllowed(actionResultBefore.ActionName,listDifferences);
			actionResultBefore.CountDifferencesAllowed+=listDifferences.Count-listNotAllowed.Count;
			AddAlone(listDifferences.Except(listNotAllowed));
			actionResultBefore.DifferencesNotAllowed.AddRange(listNotAllowed.Select(x => x.WithHint("(written after the action was done and compared)")));
			Explain(actionResultBefore);
			return listNotAllowed.Count>0;
		}

		private void Act(TrialAction trialAction,ActionResult actionResult) {
			ActAnswer actAnswerA=new ActAnswer();
			ActAnswer actAnswerB=new ActAnswer();
			_dateTimeActed=DateTime.Now;
			List<Difference> listDifferencesOfMail=new List<Difference>();
			List<string> listNotesOfMail=new List<string>();
			if(_mailWatcherA!=null) {//one after the other, so that each message is known to be of the one or of the other
				actAnswerA=_sideProcessA!.Act(Result.Area,trialAction.Name);
				List<MailFound> listMailA=_mailWatcherA.ReadNew();
				actAnswerB=_sideProcessB!.Act(Result.Area,trialAction.Name);
				List<MailFound> listMailB=_mailWatcherB!.ReadNew();
				listDifferencesOfMail=MailComparer.Compare(listMailA,listMailB);
				listNotesOfMail.AddRange(listMailA.Select(x => "the program sent: "+x).Concat(listMailB.Select(x => "the API sent: "+x)));
				if(_trialPair.IsRouted) {
					listDifferencesOfMail.AddRange(_mailWatcherA.ReadNew().Select(MailComparer.SentByTheProgram));
				}
			}
			else Both(() => actAnswerA=_sideProcessA!.Act(Result.Area,trialAction.Name),() => {
				if(!_trialPair.IsRouted) {
					//Direct against direct, the second side acts in the next second: what is the time of the write then differs, and is not equal by chance.
					Thread.Sleep(TimeSpan.FromMilliseconds(1020-DateTime.Now.Millisecond));
				}
				actAnswerB=_sideProcessB!.Act(Result.Area,trialAction.Name);
			});
			(SideResult sideResultA,SideResult sideResultB)=ReadChanges();
			SetAnswer(sideResultA,actAnswerA);
			SetAnswer(sideResultB,actAnswerB);
			actionResult.TablesChanged=sideResultA.After.Keys.OrderBy(x => x,StringComparer.Ordinal).ToList();
			(bool hasChangedA,bool hasChangedB)=(sideResultA.HasChanged(),sideResultB.HasChanged());
			actionResult.HasChangedNothing=!hasChangedA && !hasChangedB;
			actionResult.HasChangedBoth=hasChangedA && hasChangedB;
			actionResult.ChangesNothingBecause=trialAction.ChangesNothing!="" ? trialAction.ChangesNothing
				: trialAction.KindsOf!="" && actAnswerA.Said.Any(x => x.StartsWith("Message [",StringComparison.Ordinal) || x.StartsWith("Not possible:",StringComparison.Ordinal))
				? "old rows that the window refuses on both sides"
				: UserAsked!="" && actAnswerA.Said.Any(x => x.StartsWith("Message [",StringComparison.Ordinal)) ? "the window refuses it to this user" : "";
			actionResult.RowsChangedDirect=sideResultA.CountRowsChanged();
			if(UserAsked=="" && actionResult.ChangesNothingBecause=="") {
				actionResult.VoidBecause=ActionResult.GetVoidReason(actionResult.RowsChangedDirect,sideResultA.AreFilesChanged,actAnswerA.Said.Any(x => x.StartsWith(SideHost.FAILED,StringComparison.Ordinal)));
			}
			actionResult.Requests=actAnswerB.Requests;
			Result.OperationIds.UnionWith(actAnswerB.OperationIds);
			Comparer comparer=new Comparer(_columnRules,_keyPairs);
			List<Difference> listDifferences=_classDefaults.AddHints(comparer.Compare(sideResultA,sideResultB,isActCompared:true),sideResultB);
			listDifferences.AddRange(listDifferencesOfMail);
			actionResult.Notes=comparer.Notes.Concat(listNotesOfMail).ToList();
			Result.TablesMade.UnionWith(sideResultB.After.Keys.Where(x => sideResultB.GetAdded(x).Count>0));
			actionResult.DifferencesNotAllowed=_allowedList.GetNotAllowed(trialAction.Name,listDifferences);
			actionResult.CountDifferencesAllowed=listDifferences.Count-actionResult.DifferencesNotAllowed.Count;
			if(actionResult.CountDifferencesAllowed>0) {
				_hashSetAllowedSinceReset.Add(trialAction.Name);
				_hashSetTablesAllowed.UnionWith(listDifferences.Except(actionResult.DifferencesNotAllowed).Select(x => x.Table));
				AddAlone(listDifferences.Except(actionResult.DifferencesNotAllowed));
			}
			actionResult.Said=sideResultA.Said;
			const string directBroke="The direct side broke: nothing is known about the action.";
			string fault=!actAnswerA.IsDone ? (UserAsked!="" ? "" : trialAction.User+" may not do it: the action needs another user.")//with a user asked for, that is what both have to say
				: actAnswerA.Said.Any(x => x.StartsWith(SideHost.FAILED,StringComparison.Ordinal)) ? directBroke
				: actionResult.TablesChanged.Count==0 && actAnswerA.Said.Count==0 && !sideResultA.AreFilesChanged ? "Nothing was changed and nothing said: the action compares nothing." : "";
			if(fault!="" && !(fault==directBroke && _allowedList.IsFaultExplained(trialAction.Name,fault))) {
				actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.Said,"said","","","",fault,""));
			}
			if(_trialPair.IsRouted && sideResultB.AreFilesChanged && !actAnswerB.HasSaved) {
				actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.File,FileComparer.NOBODYS,"","","","","The program wrote into the image folder itself: the service was asked to save nothing."));
			}
			CheckSentAgain(actionResult,SideHost.SEND_AGAIN);
			CheckSentAgain(actionResult,SideHost.SEND_STALE);
			CheckWithoutPermission(trialAction,actionResult);
		}

		private static void SetAnswer(SideResult sideResult,ActAnswer actAnswer) {
			sideResult.Start=actAnswer.Start;
			sideResult.End=actAnswer.End;
			sideResult.Said=actAnswer.IsDone ? actAnswer.Said : new List<string> { "The user may not do it." };
		}

		///<summary>The routed side's saves once more: the answers must be right, and no row may change. The direct side has nothing to send.</summary>
		private void CheckSentAgain(ActionResult actionResult,string command,string who="") {
			List<string>? listProblems=JsonSerializer.Deserialize<List<string>?>(_sideProcessB!.Call(command));
			if(listProblems==null) {
				return;
			}
			List<string> listChanged=_databaseWatcherB!.FindChanged();
			if(listChanged.Count>0) {
				SideResult sideResult=new SideResult();
				_databaseWatcherB.AddChanges(sideResult,listChanged);
				List<string> listOnTop=Comparer.FollowWrittenAgain(sideResult,_columnRules,_keyPairs);
				_hashSetSentAgainB.UnionWith(listOnTop);
				_hashSetAloneB.UnionWith(listOnTop);
				_hashSetChangedSinceReset.UnionWith(listChanged);
				if(!RoutedConnection.IsReadsOn || command!=SideHost.SEND_AGAIN || listChanged.Any(x => x!="securitylog")) {//with the reads on, the module beside the answer is read anew, with its line of the audit trail
					listProblems.Add("Rows changed in "+string.Join(", ",listChanged)+" when the saves were sent again ("+command+").");
				}
			}
			SideResult sideResultFiles=new SideResult();
			_fileWatcherB!.AddChanges(sideResultFiles);
			if(sideResultFiles.AreFilesChanged) {
				listProblems.Add("Files changed when the saves were sent again ("+command+").");
			}
			if(_mailWatcherA!=null) {
				listProblems.AddRange(_mailWatcherA.ReadNew().Concat(_mailWatcherB!.ReadNew()).Select(x => "Mail was sent when the saves were sent again ("+command+"): "+x));
			}
			actionResult.DifferencesNotAllowed.AddRange(listProblems.Select(x => new Difference(DifferenceKind.Request,"request","","","","",who+x)));
		}

		///<summary>Everybody of the start whom the window would not let begin sends the saves all the same. Who may do it is a run of its own (UserAsked): their requests would be done.
		///</summary>
		private void CheckWithoutPermission(TrialAction trialAction,ActionResult actionResult) {
			if(trialAction.Permission==EnumPermType.None || UserAsked!="") {
				return;
			}
			if(trialAction.ChangeBack!=null) {
				List<Difference> listDifferences=CompareDirect(SideHost.CHANGE_BACK,trialAction.Name)
					.Where(x => !(x.Kind==DifferenceKind.Deleted && x.KeyA=="" && _hashSetSentAgainB.Contains(x.Table+"\t"+x.KeyB))).ToList();
				List<Difference> listNotAllowed=_allowedList.GetNotAllowed(trialAction.Name,listDifferences);
				if(listNotAllowed.Count<listDifferences.Count) {
					actionResult.CountDifferencesAllowed+=listDifferences.Count-listNotAllowed.Count;
					_hashSetAllowedSinceReset.Add(trialAction.Name);
					AddAlone(listDifferences.Except(listNotAllowed));
				}
				if(listNotAllowed.Count>0) {
					actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.Said,"said","","","","The two sides were not changed back alike:",""));
					actionResult.DifferencesNotAllowed.AddRange(listNotAllowed);
				}
			}
			foreach(string user in TrialUser.All) {
				CallBoth(SideHost.SIGN_IN,user);
				if(_sideProcessA!.Call(SideHost.IS_ALLOWED,Result.Area,trialAction.Name)!="1") {
					CheckSentAgain(actionResult,SideHost.SEND_WITHOUT_PERMISSION,user+", who may not do it: ");
				}
				else if(user==TrialUser.NoPermission) {
					actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.Request,"request","","","","A user without "+trialAction.Permission+" may do it.",""));
				}
			}
		}
		#endregion One action

		#region Two at once
		///<summary>On the direct side one after the other, in both orders; on the routed side both at once, from two computers. The routed side must have done what one of the two orders
		///did: the same rows, and the same said afterwards. Direct against direct they run one after the other on both sides: the program itself promises nothing for two at once.
		///</summary>
		public ActionResult Run(TrialRace trialRace) {
			return RunGuarded(trialRace.Name,GetNameOfRound(trialRace),() => RunOnce(trialRace));
		}

		///<summary>How often each pair of two people runs (RoutedTests.VARIABLE_ROUNDS): one race is one chance. In every second round the first save of each of the two goes out at the same
		///moment; in the others they start together, one of them a little later each time.</summary>
		public int Rounds { get; set; }=1;
		///<summary>RoutedTests.VARIABLE_APART.</summary>
		public int[] ApartMs { get; set; }=Array.Empty<int>();
		///<summary>After so many rounds, of one pair or of several, both databases and all processes begin again: a window of the program that is opened a hundred times may use up what one process can have.</summary>
		private const int ROUNDS_OF_A_START=40;
		///<summary>Sooner, when a process has more than this: a round may take several hundred, and with 10000 the windows break.</summary>
		private const int DRAWING_HANDLES_OF_A_START=6000;
		private int _drawingHandlesMost;
		private int _round=1;

		private string GetNameOfRound(TrialRace trialRace) {
			return trialRace.Name+(Rounds==1 ? "" : " [round "+_round.ToString(CultureInfo.InvariantCulture)+"]");
		}

		private ActionResult RunOnce(TrialRace trialRace) {
			WaitForMidnight();
			Stopwatch stopwatch=Stopwatch.StartNew();
			LookForLateRows();
			ActionResult actionResult=new ActionResult { ActionName=trialRace.Name,Name=GetNameOfRound(trialRace) };
			Result.Actions.Add(actionResult);
			if(UserAsked!="" && trialRace.User==TrialUser.Administrator && trialRace.Permission==EnumPermType.None) {
				actionResult.SkippedBecause="only an administrator does it, and the action does not say what the window asks";
				return actionResult;
			}
			if(!IsUserAskedAllowed(trialRace.Name)) {
				actionResult.HasChangedNothing=true;
				actionResult.ChangesNothingBecause=TrialResult.NOT_ALLOWED;
				return actionResult;
			}
			CallBoth(SideHost.SIGN_IN,UserAsked!="" ? UserAsked : trialRace.User);
			SideResult sideResultFirstSecond=RunInOrder(trialRace,SideHost.RACE_FIRST,SideHost.RACE_SECOND);
			SideResult sideResultSecondFirst=RunInOrder(trialRace,SideHost.RACE_SECOND,SideHost.RACE_FIRST);
			_listRequestsOfRace.Clear();
			_listNotesOfRace=new List<string>();
			SideResult sideResultB=RunAtOnce(trialRace);
			actionResult.Requests=_listRequestsOfRace.ToList();
			List<Difference> listDifferences=CompareRace(trialRace,sideResultFirstSecond,sideResultB);
			if(listDifferences.Count>0) {
				List<Difference> listDifferencesFirstSecond=listDifferences;
				List<Difference> listDifferencesSecondFirst=CompareRace(trialRace,sideResultSecondFirst,sideResultB);
				listDifferences=_knownFaults.GetNearer(Result.Area,trialRace.Name,actionResult.Requests,listDifferencesFirstSecond,listDifferencesSecondFirst);
				actionResult.DifferencesNotAllowed.AddRange(listDifferences);
				Explain(actionResult);
				if(actionResult.GetUnexplained().Count>0) {
					actionResult.DifferencesNotAllowed.Insert(0,new Difference(DifferenceKind.Said,"said","","","","Neither order of the two gives what the routed side did. The nearer one differs in:",""));
					//Which order the two had shows only in what happened, so the other one is there to be judged too.
					bool isFirstSecondNearer=ReferenceEquals(listDifferences,listDifferencesFirstSecond);
					_listNotesOfRace.AddRange((isFirstSecondNearer ? listDifferencesSecondFirst : listDifferencesFirstSecond)
						.Select(x => "the other order ("+(isFirstSecondNearer ? "the second one first" : "the first one first")+") differs in: "+x));
				}
			}
			actionResult.Notes=_listNotesOfRace;
			actionResult.Said=sideResultFirstSecond.Said;
			string fault=sideResultFirstSecond.Said.Any(x => x.Contains(SideHost.FAILED)) ? "The direct side broke: nothing is known about the two actions."
				: !_isSaidAfter ? "SayAfter says nothing: which state do both have to agree on?" : "";
			if(fault!="") {
				actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.Said,"said","","","",fault,""));
			}
			actionResult.HasChangedBoth=sideResultFirstSecond.HasChanged() && sideResultB.HasChanged();
			actionResult.HasChangedNothing=!sideResultFirstSecond.HasChanged() && !sideResultB.HasChanged();
			actionResult.RowsChangedDirect=sideResultFirstSecond.CountRowsChanged();
			actionResult.VoidBecause=UserAsked!="" ? "" : ActionResult.GetVoidReason(actionResult.RowsChangedDirect,sideResultFirstSecond.AreFilesChanged,sideResultFirstSecond.Said.Any(x => x.Contains(SideHost.FAILED)));
			actionResult.TablesChanged=sideResultFirstSecond.After.Keys.Union(sideResultB.After.Keys).OrderBy(x => x,StringComparer.Ordinal).ToList();
			actionResult.Elapsed=stopwatch.Elapsed;
			_isApart=true;
			return actionResult;
		}

		///<summary>What is arranged counts as done by the race too: each run has rows of its own, so they are all new. What it knows of keys is tried on a copy, for one order only.</summary>
		private List<Difference> CompareRace(TrialRace trialRace,SideResult sideResultA,SideResult sideResultB) {
			SideResult sideResultCopyA=WithTablesOf(sideResultA,sideResultB,_databaseWatcherA!);
			SideResult sideResultCopyB=WithTablesOf(sideResultB,sideResultA,_databaseWatcherB!);
			Comparer comparer=new Comparer(_columnRules,new KeyPairs(_keyPairs));
			List<Difference> listDifferences=comparer.Compare(sideResultCopyA,sideResultCopyB);
			_listNotesOfRace=_listNotesOfRace.Union(comparer.Notes).ToList();
			//Two at once may write their lines in turns. A process makes the workstation's own row the first time it needs it, and each run has the rows of the start again, but not a new process.
			return _allowedList.GetNotAllowed(trialRace.Name,listDifferences.Where(x => x.Kind!=DifferenceKind.Order && !IsMadeAtFirstUse(x)));
		}

		///<summary>The computer, its settings, and the fork's own setting of how claims go out: whichever process asks first makes the row.</summary>
		private static bool IsMadeAtFirstUse(Difference difference) {
			return difference.Table=="computer" || difference.Table=="computerpref"
				|| (difference.Table=="forksetting" && difference.Kind==DifferenceKind.Added && (difference.ValueA+difference.ValueB).Contains("SettingKey=ClaimsLegacySendingOnly",StringComparison.Ordinal));
		}

		private static SideResult WithTablesOf(SideResult sideResult,SideResult sideResultOther,DatabaseWatcher databaseWatcher) {
			SideResult sideResultCopy=new SideResult { Start=sideResult.Start,End=sideResult.End,Said=sideResult.Said,FuncGetRows=databaseWatcher.GetRows };
			foreach(string table in sideResult.After.Keys) {
				sideResultCopy.Add(sideResult.Before[table],sideResult.After[table]);
			}
			foreach(string table in sideResultOther.After.Keys.Where(x => !sideResult.After.ContainsKey(x))) {
				sideResultCopy.AddUnchanged(databaseWatcher.GetRows(table));
			}
			return sideResultCopy;
		}

		private SideResult RunInOrder(TrialRace trialRace,string commandFirst,string commandSecond) {
			return RunRace(trialRace,_sideProcessA!,_databaseWatcherA!,keys => new[] { commandFirst,commandSecond }
				.SelectMany(x => NoteRequests(_sideProcessA!.Race(x,Result.Area,trialRace.Name,keys)).Said).ToList(),_sideProcessA!);
		}

		private SideResult RunAtOnce(TrialRace trialRace) {
			_sideProcessOther??=MakeSideProcessB();
			_sideProcessOther.Call(SideHost.SIGN_IN,UserAsked!="" ? UserAsked : trialRace.User);
			string meeting=trialRace.SavedBefore!="" || (Rounds>1 && (_round%2==0 || trialRace.MeetAt.Length>0)) ? "ApiTrial-"+Guid.NewGuid().ToString("N") : "";
			if(meeting!="" && trialRace.MeetAt.Length>0 && trialRace.SavedBefore=="") {
				meeting+="~"+(ApartMs.Length>0 ? ApartMs[(_round-1)%ApartMs.Length] : (_round%9-4)*15).ToString(CultureInfo.InvariantCulture);
			}
			int waitMs=Rounds==1 || meeting!="" ? 0 : ((_round/2)%7-3)*120;//below 0: the second one is the first to start
			return RunRace(trialRace,_sideProcessB!,_databaseWatcherB!,keys => {
				List<string> listFirst=new List<string>();
				List<string> listSecond=new List<string>();
				Action actionFirst=() => {
					Thread.Sleep(Math.Max(0,-waitMs));
					listFirst=NoteRequests(_sideProcessB!.Race(SideHost.RACE_FIRST,Result.Area,trialRace.Name,keys,meeting)).Said;
				};
				Action actionSecond=() => {
					Thread.Sleep(Math.Max(0,waitMs));
					listSecond=NoteRequests(_sideProcessOther!.Race(SideHost.RACE_SECOND,Result.Area,trialRace.Name,keys,meeting)).Said;
				};
				if(_trialPair.IsRouted) {
					Both(actionFirst,actionSecond);
				}
				else {
					actionFirst();
					actionSecond();
				}
				return listFirst.Concat(listSecond).ToList();
			},_sideProcessOther!);
		}

		///<summary>The two answer at once. The direct side asks nothing of a service.</summary>
		private ActAnswer NoteRequests(ActAnswer actAnswer) {
			lock(_listRequestsOfRace) {
				_drawingHandlesMost=Math.Max(_drawingHandlesMost,actAnswer.DrawingHandles);
				_listRequestsOfRace.AddRange(actAnswer.Requests);
				Result.OperationIds.UnionWith(actAnswer.OperationIds);
			}
			return actAnswer;
		}

		///<summary>One line of a race, whoever said it first. A window counts once: of two at once both open it, and of two after each other perhaps only the first.</summary>
		public static string JoinSaid(IEnumerable<string> enumerableSaid) {
			return string.Join("; ",enumerableSaid.GroupBy(x => x).SelectMany(x => x.Key.StartsWith("Window: ",StringComparison.Ordinal) ? x.Take(1) : x).OrderBy(x => x,StringComparer.Ordinal));
		}

		///<summary>What was changed, and in one line what was said by the two and afterwards, whoever said it first.</summary>
		private SideResult RunRace(TrialRace trialRace,SideProcess sideProcess,DatabaseWatcher databaseWatcher,Func<string,List<string>> funcAct,SideProcess sideProcessSay) {
			SideResult sideResult=new SideResult { Start=DateTime.Now };
			string keys=sideProcess.Call(SideHost.RACE_ARRANGE,Result.Area,trialRace.Name);
			List<string> listSaid=funcAct(keys);
			List<string> listSaidAfter=NoteRequests(sideProcessSay.Race(SideHost.RACE_SAY,Result.Area,trialRace.Name,keys)).Said;
			_isSaidAfter=listSaidAfter.Count>0;
			if(_mailWatcherA!=null) {
				listSaidAfter.Add("Messages sent: "+(databaseWatcher==_databaseWatcherA ? _mailWatcherA : _mailWatcherB!).ReadNew().Count.ToString(CultureInfo.InvariantCulture));
			}
			sideResult.End=DateTime.Now;
			sideResult.Said=new List<string> { JoinSaid(listSaid.Where(x => !trialRace.IsSaidAfterOnly || x.Contains(SideHost.FAILED,StringComparison.Ordinal)
				|| x.StartsWith("Refused with",StringComparison.Ordinal) || x.StartsWith("Closed with",StringComparison.Ordinal)
				|| x.Contains("changed on another computer",StringComparison.Ordinal)).Concat(listSaidAfter)) };
			List<string> listChanged=databaseWatcher.FindChanged();
			_hashSetChangedSinceReset.UnionWith(listChanged);
			databaseWatcher.AddChanges(sideResult,listChanged);
			return sideResult;
		}
		#endregion Two at once

		private void AddAlone(IEnumerable<Difference> differencesAllowed) {
			foreach(Difference difference in differencesAllowed) {
				if(_keyPairs.FindAlone(difference) is (bool isA,string key)) {
					(isA ? _hashSetAloneA : _hashSetAloneB).Add(difference.Table+"\t"+key);
				}
				if(difference.FileLeft!="") {
					(difference.ValueA==FileComparer.LEFT ? _hashSetFilesLeftA : _hashSetFilesLeftB).Add(difference.FileLeft);
				}
			}
		}

		///<summary>At the end of the area. isEverythingCompared: all rows of both databases once more, as if all were new, so that nothing depends on the comparisons on the
		///way but the partners of rows that are deleted since.</summary>
		public void Finish(bool isEverythingCompared) {
			LookForLateRows();
			if(isEverythingCompared) {
				CompareEverything("at the end");
			}
			HashSet<string> hashSetRun=new HashSet<string>(Result.Actions.Where(x => x.SkippedBecause=="" && MustHappen(Actions.ActionLists.Get(Result.Area),Words,x.ActionName)).Select(x => x.ActionName),
				StringComparer.Ordinal);
			Result.Problems.AddRange(_knownFaults.GetGone(Result.Area,Result.Actions.SelectMany(x => x.Requests).ToList()));
			if(UserAsked=="") {//as one user, much is refused, and an old row stands for all: what is allowed need not happen
				Result.Problems.AddRange(_allowedList.GetNotSeen(hashSetRun,Result.IsPart).Select(x => "an allowed difference that did not happen: "+x));
			}
		}

		private void CompareEverything(string when) {
			List<Difference> listDifferences=new Comparer(_columnRules,new KeyPairs(_keyPairs)).Compare(ReadEverything(_databaseWatcherA!,_hashSetAloneA),ReadEverything(_databaseWatcherB!,_hashSetAloneB));
			foreach(string actionName in _hashSetAllowedSinceReset) {
				listDifferences=_allowedList.GetNotAllowed(actionName,listDifferences);
			}
			//The order of the Audit Trail's lines was compared after each action. Over all of them, two lines with the same words of two actions may be taken for each other's partner.
			Result.Problems.AddRange(listDifferences.Where(x => x.Kind!=DifferenceKind.Order).Take(20).Select(x => when+" the databases differ: "+x));
		}

		private SideResult ReadEverything(DatabaseWatcher databaseWatcher,HashSet<string> hashSetAlone) {
			SideResult sideResultNow=new SideResult();
			databaseWatcher.AddChanges(sideResultNow,databaseWatcher.Shapes.Keys.Where(x => x!=Comparer.TABLE_SIGNALS));
			(databaseWatcher==_databaseWatcherA ? _fileWatcherA! : _fileWatcherB!).AddChanges(sideResultNow);
			SideResult sideResult=new SideResult { Start=_dateTimeStart,End=DateTime.Now,FolderFiles=sideResultNow.FolderFiles,FilesBefore=new Dictionary<string,string>(),
				FilesAfter=sideResultNow.FilesAfter,FuncGetRows=databaseWatcher.GetRows,FilesLeftAllowed=databaseWatcher==_databaseWatcherA ? _hashSetFilesLeftA : _hashSetFilesLeftB };
			foreach(TableRows tableRows in sideResultNow.After.Values) {
				sideResult.Add(new TableRows(tableRows.Shape,new Row[0]),new TableRows(tableRows.Shape,tableRows.Rows.Values.Where(x => !hashSetAlone.Contains(tableRows.Shape.Name+"\t"+x.Key))));
			}
			return sideResult;
		}

		#region Both sides
		private List<Difference> CompareDirect(string command,params string[] arrayArgs) {
			DateTime dateTimeStart=DateTime.Now;
			CallBoth(command,arrayArgs.Prepend(Result.Area).ToArray());
			_dateTimeWritten=DateTime.Now;
			(SideResult sideResultA,SideResult sideResultB)=ReadChanges();
			sideResultA.Start=sideResultB.Start=dateTimeStart;
			sideResultA.End=sideResultB.End=DateTime.Now;
			return new Comparer(_columnRules,_keyPairs).Compare(sideResultA,sideResultB);
		}

		private void CallBoth(string command,params string[] arrayArgs) {
			Both(() => _sideProcessA!.Call(command,arrayArgs),() => _sideProcessB!.Call(command,arrayArgs));
		}

		private static void Both(Action actionA,Action actionB) {
			Task task=Task.Run(actionB);
			try {
				actionA();
			}
			finally {
				task.GetAwaiter().GetResult();//also after a failure: nothing may still work on B while both are reset
			}
		}

		private (SideResult SideResultA,SideResult SideResultB) ReadChanges() {
			List<string> listChangedA=new List<string>();
			List<string> listChangedB=new List<string>();
			Both(() => listChangedA=_databaseWatcherA!.FindChanged(),() => listChangedB=_databaseWatcherB!.FindChanged());
			List<string> listChanged=listChangedA.Union(listChangedB).ToList();
			_hashSetChangedSinceReset.UnionWith(listChanged);
			SideResult sideResultA=new SideResult();
			SideResult sideResultB=new SideResult();
			Both(() => _databaseWatcherA!.AddChanges(sideResultA,listChanged),() => _databaseWatcherB!.AddChanges(sideResultB,listChanged));
			Both(() => _fileWatcherA!.AddChanges(sideResultA),() => _fileWatcherB!.AddChanges(sideResultB));
			sideResultA.FuncGetRows=_databaseWatcherA!.GetRows;
			sideResultB.FuncGetRows=_databaseWatcherB!.GetRows;
			return (sideResultA,sideResultB);
		}

		///<summary>An action must not have one side on each of two days.</summary>
		private static void WaitForMidnight() {
			while(DateTime.Today.AddDays(1)-DateTime.Now<_timeSpanMidnight || DateTime.Now.TimeOfDay<TimeSpan.FromSeconds(5)) {
				Thread.Sleep(1000);
			}
		}
		#endregion Both sides
	}
}
