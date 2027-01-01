// What a run of an area compared, and what it did not (docs/specs/api-trial.md, 4.9).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	public sealed class ActionResult {
		public string Name="";
		///<summary>Name without the old row it ran on: Allowed/*.tsv has this one.</summary>
		public string ActionName="";
		///<summary>"" when it ran.</summary>
		public string SkippedBecause="";
		///<summary>The tables that either side changed, signals included.</summary>
		public List<string> TablesChanged=new List<string>();
		///<summary>No row and no file was changed, on either side: what is said is all that was compared.</summary>
		public bool HasChangedNothing;
		public bool HasChangedBoth;
		///<summary>The rows that the direct side added, deleted and changed, by table. Two sides that do nothing are always equal, so an action proves something only by these.</summary>
		public SortedDictionary<string,int> RowsChangedDirect=new SortedDictionary<string,int>(StringComparer.Ordinal);
		///<summary>Why the action proves nothing though it is equal (GetVoidReason); "" when it does, or when it is one that has to change nothing.</summary>
		public string VoidBecause="";
		///<summary>With HasChangedNothing: why that is right, TrialAction.ChangesNothing or that the window refused an old row; "" when nobody knows why.</summary>
		public string ChangesNothingBecause="";
		public int CountDifferencesAllowed;
		public List<Difference> DifferencesNotAllowed=new List<Difference>();
		public List<string> Requests=new List<string>();
		///<summary>What staff saw on the direct side.</summary>
		public List<string> Said=new List<string>();
		///<summary>The known fault that makes a difference, for each that has one. An action is known only when every difference of it is explained.</summary>
		public Dictionary<Difference,string> Explanations=new Dictionary<Difference,string>();
		///<summary>Of Explanations: those that the private list explains (KnownFaults.VARIABLE_PRIVATE).</summary>
		public HashSet<Difference> ExplainedByPrivateList=new HashSet<Difference>();
		///<summary>Beside a failure: known faults of its operations that name no difference.</summary>
		public List<string> KnownFaults=new List<string>();
		///<summary>The empty values that the known faults name as a class are told once for each table.</summary>
		public bool AreEmptyFormsKnown;
		public TimeSpan Elapsed;
		///<summary>What only the moment may have made, a time or a wait that was too long, is run once more by itself: what the first run showed.</summary>
		public List<string> FirstRun=new List<string>();
		///<summary>What is no difference, but somebody should know (Comparer.Notes).</summary>
		public List<string> Notes=new List<string>();

		///<summary>What an opening, a sign-in or a refusal leaves by itself: where the direct side changed only these, the action did not do what its name says.</summary>
		private static readonly HashSet<string> _hashSetTablesBeside=new HashSet<string>(StringComparer.Ordinal) { "activeinstance","computer","computerpref","entrylog","hiequeue","patientnote","securitylog","securityloghash","signalod" };

		public static string GetVoidReason(IReadOnlyDictionary<string,int> dictRowsDirect,bool areFilesChanged,bool hasFailed) {
			return hasFailed ? "the direct side failed"
				: areFilesChanged || dictRowsDirect.Keys.Any(x => !_hashSetTablesBeside.Contains(x)) ? ""
				: dictRowsDirect.Count==0 ? "the direct side changed nothing" : "the direct side changed only "+string.Join(", ",dictRowsDirect.Keys);
		}

		public List<Difference> GetEmptyForms() {
			return DifferencesNotAllowed.Where(x => AreEmptyFormsKnown && x.IsEmptyForm).ToList();
		}

		///<summary>What neither the class of empty values nor a known fault explains.</summary>
		public List<Difference> GetUnexplained() {
			return GetTold().Where(x => !Explanations.ContainsKey(x)).ToList();
		}

		private List<Difference> GetTold() {
			return DifferencesNotAllowed.Except(GetEmptyForms()).ToList();
		}

		public override string ToString() {
			string state=SkippedBecause!="" ? "SKIPPED, "+SkippedBecause : GetUnexplained().Count>0 ? "DIFFERENT, "+GetUnexplained().Count+" of "+DifferencesNotAllowed.Count+" unexplained" : DifferencesNotAllowed.Count>0 ? "DIFFERENT in a known way"+(ExplainedByPrivateList.Count>0 ? ", explained by the private list" : "") : CountDifferencesAllowed>0 ? "same, but for "+CountDifferencesAllowed+" allowed differences" : "same";
			return string.Join("\r\n    ",new[] { Name+": "+state+" ["+string.Join(", ",TablesChanged)+"] "+Elapsed.TotalSeconds.ToString("0.0",CultureInfo.InvariantCulture)+" s" }
				.Concat(RowsChangedDirect.Count==0 ? Array.Empty<string>() : new[] { "direct rows: "+string.Join(", ",RowsChangedDirect.Select(x => x.Key+" "+x.Value)) })
				.Concat(Said.Select(x => "said "+x.Replace("\r"," ").Replace("\n"," "))).Concat(GetUnexplained().Select(x => "UNEXPLAINED "+x))
				.Concat(Explanations.OrderBy(x => x.Value,StringComparer.Ordinal).Select(x => "known: "+x.Key+" <- "+x.Value)).Concat(GetEmptyForms().GroupBy(x => x.Table)
					.Select(x => "known: empty values of "+x.Key+" stay as they were stored, "+x.Count()+": "+string.Join(", ",x.Select(y => y.Column).Distinct()))).Concat(KnownFaults)
				.Concat(Notes.Select(x => "note: "+x)).Concat(FirstRun.Select(x => "run twice, the first time: "+x)).Concat(DifferencesNotAllowed.Count>0 ? Requests.Select(x => "request "+x) : Array.Empty<string>()));
		}
	}

	public sealed class TrialResult {
		public string Area { get; }
		///<summary>Through the OpenPMS API; false for direct against direct.</summary>
		public bool IsRouted { get; }
		public List<ActionResult> Actions { get; }=new List<ActionResult>();
		///<summary>Entries of Allowed/*.tsv whose difference did not happen, and what else is wrong with the run as a whole.</summary>
		public List<string> Problems { get; }=new List<string>();
		///<summary>"" when the area was run; otherwise why not.</summary>
		public string NotRunBecause="";
		///<summary>How long each start took: the first and those after a difference.</summary>
		public List<string> Starts { get; }=new List<string>();
		///<summary>In which the second side made a row.</summary>
		public HashSet<string> TablesMade { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The one user everything was done as (TrialRun.UserAsked); "" when each action was done by its own.</summary>
		public string User { get; set; }="";
		public SortedSet<string> OperationIds { get; }=new SortedSet<string>(StringComparer.Ordinal);
		///<summary>The areas under test: the one of the result's name, and what ActionList.AreasTestedToo adds.</summary>
		public List<ApiArea> AreasTested { get; }=new List<ApiArea>();
		///<summary>ActionList.AreasWithoutOperations.</summary>
		public IReadOnlyDictionary<ApiArea,string> AreasWithoutOperations { get; set; }=new Dictionary<ApiArea,string>();
		///<summary>A private list of known faults was given: how many actions it explains is always told, also when it explains none.</summary>
		public bool HasPrivateList { get; set; }
		///<summary>Only the actions with some words were run: they need not be ones that ask the area's operations.</summary>
		public bool IsPart { get; set; }
		private readonly IReadOnlyCollection<string> _collectionTablesOfArea;

		public TrialResult(string area,IReadOnlyCollection<string> collectionTablesOfArea,bool isRouted=false) {
			Area=area;
			IsRouted=isRouted;
			_collectionTablesOfArea=collectionTablesOfArea;
			if(Enum.TryParse(area,out ApiArea apiArea)) {
				AreasTested.Add(apiArea);
			}
		}

		///<summary>The operations that only this area needs; all it needs when it shares every one. One that another area needs too is called for that area, whether this one is on or not.</summary>
		public static List<string> GetOwnOperations(ApiArea apiArea) {
			IReadOnlyList<string> listOperationIds=ApiRouting.GetOperationIds(apiArea);
			List<string> listOwn=listOperationIds.Except(Enum.GetValues(typeof(ApiArea)).Cast<ApiArea>().Where(x => x!=apiArea).SelectMany(ApiRouting.GetOperationIds)).ToList();
			return listOwn.Count==0 ? listOperationIds.ToList() : listOwn;
		}

		///<summary>With those that were only refused: they went to the service too.</summary>
		private HashSet<string> GetOperationsAsked() {
			return new HashSet<string>(OperationIds.Concat(Actions.SelectMany(x => x.Requests).Select(x => x.Split(' ')[0])),StringComparer.Ordinal);
		}

		///<summary>Routed: the areas under test of which no operation was called, not even one that was refused. Both sides then did the same thing in the same way, and no difference means nothing (an area that is
		///missing in its row of ActionLists.cs). A user to whom the whole area is closed calls none.</summary>
		public List<ApiArea> GetAreasNotCalled() {
			HashSet<string> hashSetAsked=GetOperationsAsked();
			if(!IsRouted || NotRunBecause!="" || IsClosedToUser || Actions.All(x => x.SkippedBecause!="") || (IsPart && (hashSetAsked.Count>0 || Actions.All(x => x.SkippedBecause!="" || x.HasChangedNothing)))) {
				return new List<ApiArea>();
			}
			return AreasTested.Where(x => !AreasWithoutOperations.ContainsKey(x) && !GetOwnOperations(x).Any(hashSetAsked.Contains)).ToList();
		}

		private IEnumerable<string> GetProblemsOfAreas() {
			return GetAreasNotCalled().Select(x => "  PROBLEM NOT ROUTED: no operation of "+x+" was called. Both sides were the program itself, so the run says nothing about the API and does not count. Is the area in its row of ActionLists.cs?")
				.Concat(AreasTested.Where(x => IsRouted && AreasWithoutOperations.ContainsKey(x)).Select(x => "  No operation of "+x+" has to be called: "+AreasWithoutOperations[x]));
		}

		///<summary>So many actions may change something without any request before the run is stopped.</summary>
		public const int MAX_CHANGES_WITHOUT_REQUEST=10;

		///<summary>For a run that has begun: it changes rows, and nothing was asked of the service. The kit is not held for that.</summary>
		public bool IsNothingAsked() {
			return GetAreasNotCalled().Count>0 && GetOperationsAsked().Count==0 && Actions.Count(x => x.SkippedBecause=="" && !x.HasChangedNothing)>=MAX_CHANGES_WITHOUT_REQUEST;
		}

		public List<string> GetTablesCompared() {
			return Actions.SelectMany(x => x.TablesChanged).Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		///<summary>Tables the area writes and no action has touched yet: nothing is known about them.</summary>
		public List<string> GetTablesNotTouched() {
			return _collectionTablesOfArea.Except(GetTablesCompared()).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		///<summary>Routed: the operations the area needs that no action has called with success yet. An area is complete when none is left (docs/specs/api-trial.md, section 5).</summary>
		public List<string> GetOperationsNotCalled() {
			return !IsRouted ? new List<string>() : AreasTested.SelectMany(ApiRouting.GetOperationIds).Except(OperationIds).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		///<summary>The reason of an action that the one user of a run may not begin. That the API refuses it too, the run as each action's own user checks.</summary>
		public const string NOT_ALLOWED="the program does not let this user begin";

		///<summary>An area in which nothing was compared is not good, unless it is closed as a whole to the one user of the run.</summary>
		public bool IsGood => NotRunBecause=="" && Problems.Count==0 && GetIdle().Count==0 && GetAreasNotCalled().Count==0 && Actions.All(x => x.DifferencesNotAllowed.Count==0) && (GetTablesCompared().Count>0 || IsClosedToUser);

		///<summary>What this user may begin of the area, if anything, is a neighbour's (a payment that makes its entries): it asked the API, though no operation of the area. Or a window opened
		///and refused the user itself, on both sides.</summary>
		private bool IsClosedToUser => User!="" && Actions.Any(x => x.SkippedBecause=="" && x.ChangesNothingBecause==NOT_ALLOWED) && Actions.All(x => x.SkippedBecause!="" || x.ChangesNothingBecause==NOT_ALLOWED || x.Requests.Count>0
			|| x.Said.Any(y => y.Contains("Not authorized",StringComparison.Ordinal)));

		///<summary>Two people at once, several times: what was refused in how many answers, and which rounds differ.</summary>
		private IEnumerable<string> GetRounds() {
			foreach(IGrouping<string,ActionResult> grouping in Actions.Where(x => x.Name.Contains(" [round ",StringComparison.Ordinal)).GroupBy(x => x.ActionName)) {
				List<ActionResult> listDifferent=grouping.Where(x => x.GetUnexplained().Count>0).ToList();
				yield return "  ROUNDS "+grouping.Key+": "+grouping.Count()+", with a difference that nothing explains "+listDifferent.Count
					+(listDifferent.Count==0 ? "" : " ("+string.Join(", ",listDifferent.Select(x => x.Name.Substring(x.Name.LastIndexOf(' ')+1).TrimEnd(']')))+")")+"; answers but success: "
					+string.Join(", ",grouping.SelectMany(x => x.Requests).Select(x => x.Split(' ')).Where(x => x.Length>1 && !x[1].StartsWith("2",StringComparison.Ordinal))
						.GroupBy(x => x[0]+" "+x[1]).OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+" x "+x.Count()));
			}
		}

		public override string ToString() {
			List<string> listNotTouched=GetTablesNotTouched();
			List<string> listNotCalled=GetOperationsNotCalled();
			return string.Join("\r\n",new[] { "API trial, "+Area+(IsRouted ? ", through the API" : ", direct against direct")+(User=="" ? "" : ", as "+User)+": "+(NotRunBecause!="" ? "NOT RUN. "+NotRunBecause : IsGood ? "GOOD" : "NOT GOOD") }.Concat(GetProblemsOfAreas()).Concat(new[] {
				"  Actions run "+Actions.Count(x => x.SkippedBecause=="")+", skipped "+Actions.Count(x => x.SkippedBecause!="")+"; tables compared with changes "+GetTablesCompared().Count
					+"; tables of the area not touched "+listNotTouched.Count+(listNotTouched.Count==0 ? "" : ": "+string.Join(", ",listNotTouched)) })
				.Concat(GetCounts()).Concat(GetCountOfVoid()).Concat(GetCountOfNothing()).Concat(GetCountOfDifferent()).Concat(GetCountOfPrivate()).Concat(new[] { "  Started: "+string.Join("; ",Starts) }).Concat(OperationIds.Count==0 ? Array.Empty<string>() : new[] { "  Operations called: "+string.Join(", ",OperationIds) })
				.Concat(listNotCalled.Count==0 ? Array.Empty<string>() : new[] { "  Operations of the area not called yet "+listNotCalled.Count+": "+string.Join(", ",listNotCalled) })
				.Concat(GetRounds()).Concat(GetDefaultsNotChecked()).Concat(GetEmptyForms()).Concat(Problems.Select(x => "  PROBLEM "+x)).Concat(Actions.Select(x => "  "+x)));
		}

		///<summary>Routed: the area's tables whose class starts with a value (docs/specs/api-class-defaults.tsv) and in which no action has made a row yet.</summary>
		private IEnumerable<string> GetDefaultsNotChecked() {
			List<string> listTables=!IsRouted || NotRunBecause!="" ? new List<string>() : ClassDefaults.Read().GetTables(_collectionTablesOfArea).Where(x => !TablesMade.Contains(x)).OrderBy(x => x,StringComparer.Ordinal).ToList();
			if(listTables.Count>0) {
				yield return "  Class defaults not checked yet, no row was made: "+string.Join(", ",listTables);
			}
		}

		///<summary>The actions that did nothing, and nobody knows why. As a user who may do little, that is what most do.</summary>
		private List<ActionResult> GetIdle() {
			return User!="" ? new List<ActionResult>() : Actions.Where(x => x.HasChangedNothing && x.ChangesNothingBecause=="").ToList();
		}

		///<summary>What is told of an area, in one line. It is quiet when nothing is unexplained and there is no problem, as each user.</summary>
		private IEnumerable<string> GetCounts() {
			if(NotRunBecause!="") {
				yield break;
			}
			yield return "  COUNTS changed something on both sides "+Actions.Count(x => x.HasChangedBoth)+"; on one side only "+Actions.Count(x => x.SkippedBecause=="" && !x.HasChangedBoth && !x.HasChangedNothing)
				+"; nothing, with a reason "+Actions.Count(x => x.HasChangedNothing && x.ChangesNothingBecause!="")+", without one "+Actions.Count(x => x.HasChangedNothing && x.ChangesNothingBecause=="")
				+"; skipped "+Actions.Count(x => x.SkippedBecause!="")+string.Concat(Actions.Where(x => x.SkippedBecause!="").GroupBy(x => x.SkippedBecause).Select(x => " ("+x.Count()+" "+x.Key+")"))
				+"; unexplained "+Actions.Count(x => x.GetUnexplained().Count>0)+(HasPrivateList ? "; explained by the private list "+Actions.Count(x => x.ExplainedByPrivateList.Count>0) : "")+"; problems "+(Problems.Count+GetIdle().Count+GetAreasNotCalled().Count);
			List<string> listOneSide=Actions.Where(x => x.SkippedBecause=="" && !x.HasChangedBoth && !x.HasChangedNothing).Select(x => x.Name).ToList();
			if(listOneSide.Count>0) {
				yield return "  Changed something on one side only: "+string.Join("; ",listOneSide);
			}
		}

		///<summary>A list of its own: equal, and nothing proven. An old row that its window refuses is not in it (the refusal is what was compared), but among those that changed nothing.</summary>
		private IEnumerable<string> GetCountOfVoid() {
			List<ActionResult> listVoid=Actions.Where(x => x.VoidBecause!="").ToList();
			if(listVoid.Count>0) {
				yield return "  VOID "+listVoid.Count+", they prove nothing: "+string.Join("; ",listVoid.Select(x => x.Name+" ("+x.VoidBecause+")"));
			}
		}

		private IEnumerable<string> GetCountOfNothing() {
			List<ActionResult> listNothing=Actions.Where(x => x.HasChangedNothing).ToList();
			if(listNothing.Count>0) {
				yield return "  Changed nothing on either side "+listNothing.Count+", so only what is said was compared: "+string.Join("; ",listNothing.GroupBy(x => x.ChangesNothingBecause=="" ? "for no known reason" : x.ChangesNothingBecause)
					.OrderByDescending(x => x.Count()).Select(x => x.Count()+" "+x.Key));
			}
			foreach(ActionResult actionResult in GetIdle()) {
				yield return "  PROBLEM it did nothing on either side, and does not say why (TrialAction.ChangesNothing): "+actionResult.Name;
			}
		}

		///<summary>Counted by difference: an action with one that nothing explains is not known, whatever else of it is.</summary>
		private IEnumerable<string> GetCountOfDifferent() {
			List<ActionResult> listDifferent=Actions.Where(x => x.DifferencesNotAllowed.Count>0).ToList();
			List<ActionResult> listUnexplained=listDifferent.Where(x => x.GetUnexplained().Count>0).ToList();
			if(listDifferent.Count>0) {
				yield return "  Different actions "+listDifferent.Count+": in "+(listDifferent.Count-listUnexplained.Count)+" a known fault explains every difference, "+listUnexplained.Count
					+" with a difference that nothing explains"+(listUnexplained.Count==0 ? "" : ": "+string.Join("; ",listUnexplained.Select(x => x.Name+" ("+x.GetUnexplained().Count+")")));
			}
		}

		///<summary>Under a heading of its own, so that no action of it is taken for quiet.</summary>
		private IEnumerable<string> GetCountOfPrivate() {
			if(HasPrivateList && NotRunBecause=="") {
				List<ActionResult> listPrivate=Actions.Where(x => x.ExplainedByPrivateList.Count>0).ToList();
				yield return "  NOT QUIET, explained by the private list: "+listPrivate.Count+(listPrivate.Count==0 ? "" : ": "+string.Join("; ",listPrivate.Select(x => x.Name+" ("+x.ExplainedByPrivateList.Count+")")));
			}
		}

		private IEnumerable<string> GetEmptyForms() {
			List<ActionResult> listActionResults=Actions.Where(x => x.GetEmptyForms().Count>0).ToList();
			if(listActionResults.Count>0) {
				yield return "  Known: empty values that stay as they were stored: "+listActionResults.Sum(x => x.GetEmptyForms().Count)+" in "+listActionResults.Count+" actions, in "
					+string.Join(", ",listActionResults.SelectMany(x => x.GetEmptyForms()).Select(x => x.Table).Distinct().OrderBy(x => x,StringComparer.Ordinal));
			}
		}

		///<summary>The folder of the run's results. Without it %TEMP%\opms-api-trial, for a run of the tests by themselves.</summary>
		private const string VARIABLE_RESULTS="OPMS_API_TRIAL_RESULTS";

		public static string GetFolder() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_RESULTS);
			if(string.IsNullOrEmpty(folder)) {
				folder=Path.Combine(Path.GetTempPath(),"opms-api-trial");
			}
			Directory.CreateDirectory(folder);
			return folder;
		}

		///<summary>Outside the repository: (area).txt, and (area)-routed.txt for a run through the API, with the user when one was asked for.</summary>
		public string Write() {
			string path=Path.Combine(GetFolder(),Area+(IsRouted ? "-routed" : "")+(User=="" ? "" : "-"+User)+".txt");
			File.WriteAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+ToString()+"\r\n");
			return path;
		}
	}
}
