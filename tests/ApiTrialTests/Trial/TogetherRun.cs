// Runs the actions of one area on the routed side alone, and has every save that names an ETag sent several times at the same moment (docs/specs/api-trial.md, 4.12).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	public enum TogetherVerdict {
		///<summary>One was taken, and the others were told that the record changed or is gone.</summary>
		One,
		///<summary>None was taken: a question, or a refusal that has nothing to do with the others.</summary>
		None,
		///<summary>Several were taken, and the ETag is as it was: the save changed nothing.</summary>
		Unchanged,
		///<summary>Several were taken, and so was one more that was sent when they were through: the operation takes a save that is already stored, or makes a new record each time. No other save's change is lost by that.</summary>
		Repeated,
		///<summary>Several were taken: the later one wrote over the first without looking.</summary>
		Several,
		///<summary>One was taken, and another got an answer that says neither.</summary>
		Unclear,
	}

	///<summary>One save, sent several times at the same moment, each time as a request of its own.</summary>
	public sealed class TogetherTry {
		public string OperationId { get; set; }="";
		public string ETagSent { get; set; }="";
		public List<int> Statuses { get; set; }=new List<int>();
		public List<string> RequestIds { get; set; }=new List<string>();
		///<summary>Of the answers that took it.</summary>
		public List<string> ETagsBack { get; set; }=new List<string>();
		///<summary>Of the refusals.</summary>
		public List<string> Codes { get; set; }=new List<string>();
		///<summary>When several were taken: one more was sent afterwards, with the ETag that was old by then, and was taken too.</summary>
		public bool IsTakenLater { get; set; }

		public bool IsTakenBySeveral => Statuses.Count(IsTaken)>1 && !(ETagsBack.Count>1 && ETagsBack.All(x => x==ETagSent));

		public TogetherVerdict GetVerdict() {
			int countTaken=Statuses.Count(IsTaken);
			if(countTaken==0) {
				return Statuses.Any(x => x>=500) ? TogetherVerdict.Unclear : TogetherVerdict.None;
			}
			if(countTaken>1) {
				return !IsTakenBySeveral ? TogetherVerdict.Unchanged : IsTakenLater ? TogetherVerdict.Repeated : TogetherVerdict.Several;
			}
			//404: the one that was taken deleted it. 403: a row that is gone does not say any more that this user made it.
			return Statuses.Where(x => !IsTaken(x)).All(x => x==412 || x==409 || x==404 || x==403) ? TogetherVerdict.One : TogetherVerdict.Unclear;
		}

		private static bool IsTaken(int status) {
			return status>=200 && status<300;
		}
	}

	///<summary>What the side's process gives back of one action.</summary>
	public sealed class TogetherAnswer {
		public ActAnswer Act { get; set; }=new ActAnswer();
		public List<TogetherTry> Tries { get; set; }=new List<TogetherTry>();
	}

	public sealed class TogetherResult {
		private readonly string _area;
		private readonly IReadOnlyCollection<string> _collectionOperations;
		private readonly List<(string Action,TogetherTry Try)> _listTries=new List<(string Action,TogetherTry Try)>();
		public List<string> Problems { get; }=new List<string>();
		public string NotRunBecause="";
		public int CountActions;

		///<summary>operations: those of the area that need an ETag.</summary>
		public TogetherResult(string area,IReadOnlyCollection<string> operations) {
			_area=area;
			_collectionOperations=operations;
		}

		public void Add(string action,TogetherTry togetherTry) {
			_listTries.Add((action,togetherTry));
		}

		public bool IsGood => NotRunBecause=="" && Problems.Count==0 && _listTries.Count>0 && !_listTries.Any(x => x.Try.GetVerdict()==TogetherVerdict.Several || x.Try.GetVerdict()==TogetherVerdict.Unclear);

		public override string ToString() {
			List<string> listLines=new List<string> { "API trial, "+_area+", each save several times at once: "+(NotRunBecause!="" ? "NOT RUN. "+NotRunBecause : IsGood ? "GOOD" : "NOT GOOD") };
			List<IGrouping<string,(string Action,TogetherTry Try)>> listOperations=_listTries.GroupBy(x => x.Try.OperationId).OrderBy(x => x.Key,StringComparer.Ordinal).ToList();
			int CountOperations(TogetherVerdict togetherVerdict) => listOperations.Count(x => x.Any(y => y.Try.GetVerdict()==togetherVerdict));
			List<string> listNotSent=_collectionOperations.Except(listOperations.Select(x => x.Key)).OrderBy(x => x,StringComparer.Ordinal).ToList();
			listLines.Add("  COUNTS actions "+CountActions+"; saves "+_listTries.Count+", of "+listOperations.Count+" operations; operations that took several "+CountOperations(TogetherVerdict.Several)
				+", unclear "+CountOperations(TogetherVerdict.Unclear)+", took one "+CountOperations(TogetherVerdict.One)+"; not sent by an action "+listNotSent.Count+"; problems "+Problems.Count);
			listLines.Add("  Operations of the area that need an ETag and that no action sends "+listNotSent.Count+(listNotSent.Count==0 ? "" : ": "+string.Join(", ",listNotSent)));
			listLines.Add("  Never taken once, so nothing is shown: "+string.Join(", ",listOperations.Where(x => x.All(y => y.Try.GetVerdict()==TogetherVerdict.None || y.Try.GetVerdict()==TogetherVerdict.Unchanged)).Select(x => x.Key)));
			listLines.AddRange(Problems.Select(x => "  PROBLEM "+x));
			foreach(IGrouping<string,(string Action,TogetherTry Try)> group in listOperations) {
				listLines.Add("  "+group.Key+": "+string.Join(", ",group.GroupBy(x => x.Try.GetVerdict()).OrderByDescending(x => x.Key).Select(x => x.Key+" "+x.Count())));
				foreach((string action,TogetherTry togetherTry) in group.Where(x => x.Try.GetVerdict()>=TogetherVerdict.Several).Take(4)) {
					listLines.Add("    "+togetherTry.GetVerdict()+": "+string.Join(", ",togetherTry.Statuses.Zip(togetherTry.RequestIds,(x,y) => x+" "+y))
						+(togetherTry.Codes.Count==0 ? "" : " ("+string.Join(", ",togetherTry.Codes.Distinct())+")")+", in: "+action);
				}
			}
			return string.Join("\r\n",listLines);
		}

		///<summary>Into the run's folder: (area)-routed-together.txt.</summary>
		public string Write() {
			string path=Path.Combine(TrialResult.GetFolder(),_area+"-routed-together.txt");
			File.WriteAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+ToString()+"\r\n");
			return path;
		}
	}

	public sealed class TogetherRun:IDisposable {
		private readonly ITrialPair _trialPair;
		private readonly Actions.ActionList _actionList;
		private readonly string _area;
		private readonly Dictionary<string,List<(string Kind,long Key)>> _dictKinds;
		private SideProcess? _sideProcess;
		public TogetherResult Result { get; }
		public DateTime Limit { get; set; }=DateTime.MaxValue;
		///<summary>As TrialRun.Words.</summary>
		public string Words { get; set; }="";

		public TogetherRun(ITrialPair trialPair,string area) {
			if(!trialPair.IsRouted) {
				throw new ArgumentException("Only the API is asked several times at once.");
			}
			_trialPair=trialPair;
			_area=area;
			_actionList=Actions.ActionLists.Get(area);
			Actions.ActionLists.CheckMail(area,trialPair);
			Result=new TogetherResult(area,Enum.TryParse(area,out ApiArea apiArea) ? ApiRouting.GetOperationIds(apiArea).Where(x => RequestRecorder.FindOperation(x)?.RequiresIfMatch==true).ToList() : new List<string>());
			using(DatabaseWatcher databaseWatcher=new DatabaseWatcher(trialPair.AddressB)) {
				_dictKinds=_actionList.Actions.Select(x => x.KindsOf).Where(x => x!="").Distinct().ToDictionary(x => x,x => databaseWatcher.ReadKinds(x));
			}
			Start();
			Result.NotRunBecause=_sideProcess!.Call(SideHost.NOT_SERVED,area);
		}

		public void Dispose() {
			_sideProcess?.Dispose();
			_trialPair.Reset(Array.Empty<string>());
		}

		private void Start() {
			TrialGuard.CheckPair(_trialPair.AddressA,_trialPair.AddressB);
			_sideProcess=new SideProcess(_trialPair.AddressB,string.Join(",",_actionList.AreasRouted));
		}

		private void Reset() {
			_sideProcess?.Dispose();
			_sideProcess=null;
			_trialPair.Reset(Array.Empty<string>());
			Start();
		}

		///<summary>The result is written after each action: a run that was stopped can be read too.</summary>
		public void RunArea() {
			foreach(TrialAction trialAction in _actionList.Actions.Where(x => TrialRun.IsAskedFor(x.Name,Words))) {
				if(DateTime.Now>Limit) {
					Result.Problems.Add("not run, the time for the area was over: "+trialAction.Name);
					continue;
				}
				(string kind,long key)=("",0);
				if(trialAction.KindsOf!="") {//how a save looks at its ETag does not depend on how old the row is
					List<(string Kind,long Key)> listKinds=_dictKinds[trialAction.KindsOf].Where(x => !trialAction.RowsLeftOut.ContainsKey(x.Key)).ToList();
					if(listKinds.Count==0) {
						continue;
					}
					(kind,key)=listKinds[0];
				}
				Result.CountActions++;
				try {
					Run(trialAction,kind,key);
				}
				catch(Exception ex) when((ex is TimeoutException || ex is InvalidOperationException) && !ex.Message.Contains(nameof(TrialRefusedException))) {
					Result.Problems.Add(trialAction.Name+": "+ex.GetType().Name+": "+ex.Message.Split('\n')[0].Trim());
					Reset();
				}
				Result.Write();
			}
		}

		private void Run(TrialAction trialAction,string kind,long key) {
			_sideProcess!.Call(SideHost.SIGN_IN,trialAction.User);
			_sideProcess.Call(SideHost.ARRANGE,_area,trialAction.Name,kind,key.ToString(CultureInfo.InvariantCulture));
			if(trialAction.Read!=null) {
				_sideProcess.Call(SideHost.READ,_area,trialAction.Name);
			}
			if(trialAction.Between!=null) {
				_sideProcess.Call(SideHost.BETWEEN,_area,trialAction.Name);
			}
			TogetherAnswer togetherAnswer=JsonSerializer.Deserialize<TogetherAnswer>(_sideProcess.Call(SideHost.ACT_TOGETHER,_area,trialAction.Name))!;
			togetherAnswer.Tries.ForEach(x => Result.Add(trialAction.Name,x));
			if(!togetherAnswer.Act.IsDone) {
				Result.Problems.Add(trialAction.Name+": "+trialAction.User+" may not do it: the action needs another user.");
			}
			if(trialAction.ChangeBack!=null) {
				_sideProcess.Call(SideHost.CHANGE_BACK,_area,trialAction.Name);
			}
		}
	}
}
