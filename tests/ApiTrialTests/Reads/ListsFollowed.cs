// READS-G10: the lists in memory while the event stream runs, with the program's own classes (ListsInMemory, ReferenceDataFollower, ApiEventStream) and the service. A comparison of two results can't show
// this: that a change by somebody else reaches the lists, that a list which is still right is not sent again, that a reset reads everything held again once, and that no answer takes newer rows away.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Reads {
	public sealed class FollowAnswer {
		///<summary>What was seen, one line for each step.</summary>
		public List<string> Lines { get; set; }=new List<string>();
		public List<string> Problems { get; set; }=new List<string>();

		public override string ToString() {
			return string.Join("\r\n",new[] { "API trial, Reads, the lists while the event stream runs: "+(Problems.Count==0 ? "GOOD" : "NOT GOOD") }.Concat(Problems.Select(x => "  PROBLEM "+x)).Concat(Lines.Select(x => "  "+x)));
		}

		///<summary>isAlone: nothing else is run, so it is the result that Run-ApiTrial.ps1 looks for.</summary>
		public string Write(bool isAlone) {
			string path=Path.Combine(TrialResult.GetFolder(),isAlone ? "Reads-routed.txt" : "Reads-routed-stream.txt");
			File.WriteAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+ToString()+"\r\n");
			return path;
		}
	}

	///<summary>For one signed-in user, in the process of a side. It adds one definition and deletes it, as somebody at another computer.</summary>
	public sealed class ListsFollowed:IReferenceData,IApiEventFollower {
		private const string DEFS=nameof(Defs);
		private static readonly string[] _arrayNames=new[] { DEFS,nameof(Sites),nameof(ZipCodes) };
		///<summary>Waits for what must come, and how long nothing more may come after it.</summary>
		private static readonly TimeSpan _timeSpanLimit=TimeSpan.FromSeconds(15);
		private static readonly TimeSpan _timeSpanQuiet=TimeSpan.FromSeconds(8);
		private readonly IReferenceData _referenceData=new ReferenceData(ApiConnection.GetSession);
		private readonly FollowAnswer _followAnswer=new FollowAnswer();
		private readonly object _lock=new object();
		///<summary>Under _lock, as all below: the names that each call asked for.</summary>
		private readonly List<string[]> _listCalls=new List<string[]>();
		private readonly List<string> _listSentAgain=new List<string>();
		private ApiAsOf? _asOfNewest;
		private long _eventNumDefinition;
		private int _countLost;
		private bool _isNextOpenedWithAnotherSeries;

		#region The calls, as they pass
		public IReadOnlyDictionary<string,ReferenceDataKind> Kinds => _referenceData.Kinds;

		public ReferenceDataAnswer Read(IReadOnlyDictionary<string,string> dictVersions,bool isBackground,CancellationToken cancellationToken) {
			lock(_lock) {
				_listCalls.Add(dictVersions.Keys.ToArray());
			}
			ReferenceDataAnswer referenceDataAnswer;
			try {
				referenceDataAnswer=_referenceData.Read(dictVersions,isBackground,cancellationToken);
			}
			catch(Exception ex) when(!(ex is OperationCanceledException)) {//the program logs it and asks again later; here it is a fault
				AddProblem("getReferenceData for "+string.Join(", ",dictVersions.Keys)+" failed with "+ex.GetType().Name+": "+ex.Message);
				throw;
			}
			lock(_lock) {
				_listSentAgain.AddRange(referenceDataAnswer.Lists.Where(x => x.Rows!=null && x.Version==dictVersions[x.Name]).Select(x => x.Name));
				if(_asOfNewest!=null && _asOfNewest.Value.Series==referenceDataAnswer.AsOf.Series && _asOfNewest.Value.Num>referenceDataAnswer.AsOf.Num) {
					_followAnswer.Problems.Add("An answer for "+string.Join(", ",dictVersions.Keys)+" is older than the one before it (Openpms-As-Of "+referenceDataAnswer.AsOf.Num+" after "+_asOfNewest.Value.Num+").");
				}
				else {
					_asOfNewest=referenceDataAnswer.AsOf;
				}
			}
			return referenceDataAnswer;
		}

		public IReadOnlyList<TableBase> ToRows(ReferenceDataList referenceDataList) {
			return _referenceData.ToRows(referenceDataList);
		}

		public void Fill(IReadOnlyDictionary<string,IReadOnlyList<TableBase>> dictRows) {
			_referenceData.Fill(dictRows);
		}
		#endregion The calls, as they pass

		#region The stream, as it passes
		public ApiAsOf? Shows => null;

		public ApiAsOf? MustHave => null;

		public void Hear(ApiEventNews apiEventNews) {
			lock(_lock) {
				if(apiEventNews.Kind==ApiEventNewsKind.Lost) {
					_countLost++;
				}
				else if(apiEventNews.Kind==ApiEventNewsKind.Event && apiEventNews.Event!.Type.StartsWith("definition.",StringComparison.Ordinal)) {
					_eventNumDefinition=apiEventNews.Event.EventNum;
				}
			}
		}

		private Task<ApiEventConnection> OpenAsync(ApiEventStreamRequest apiEventStreamRequest,CancellationToken cancellationToken) {
			lock(_lock) {
				if(_isNextOpenedWithAnotherSeries) {
					_isNextOpenedWithAnotherSeries=false;
					apiEventStreamRequest.Series="another-series";//as after the server's database was restored
				}
			}
			return ApiConnection.GetSession().OpenEventsAsync(apiEventStreamRequest,cancellationToken);
		}
		#endregion The stream, as it passes

		private T Get<T>(Func<T> func) {
			lock(_lock) {
				return func();
			}
		}

		private void AddProblem(string problem) {
			lock(_lock) {
				if(!_followAnswer.Problems.Contains(problem)) {
					_followAnswer.Problems.Add(problem);
				}
			}
		}

		private void AddLine(string line) {
			lock(_lock) {
				_followAnswer.Lines.Add(line);
			}
		}

		///<summary>How long it took; null when it did not come.</summary>
		private static TimeSpan? WaitUntil(Func<bool> func) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!func()) {
				if(stopwatch.Elapsed>_timeSpanLimit) {
					return null;
				}
				Thread.Sleep(25);
			}
			return stopwatch.Elapsed;
		}

		private static string Tell(TimeSpan? timeSpan) {
			return timeSpan!.Value.TotalSeconds.ToString("0.0",CultureInfo.InvariantCulture)+" s";
		}

		public FollowAnswer Run() {
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilitiesOpening();
			if(!ApiEventStream.IsPositionServed(systemCapabilities)) {
				AddProblem("NOT SERVED: the service does not list streamEvents with Position.");
				return _followAnswer;
			}
			ListsInMemory listsInMemory=new ListsInMemory(this,() => null);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			ApiLists.ListsOverride=listsInMemory;
			Cache.ClearCaches();
			ApiSession? apiSessionOther=null;
			long defNum=0;
			ApiEventStream apiEventStream=new ApiEventStream(OpenAsync,TimeProvider.System,isPosition:true,x => AddLine("log: "+x));
			try {
				apiEventStream.Follow(this);
				ApiLists.FollowIfOn(apiEventStream,() => Security.CurUser.UserNum,TimeProvider.System);
				apiEventStream.Start(() => true);
				if(WaitUntil(() => apiEventStream.History.Series!="")==null) {
					AddProblem("The stream said no position within "+_timeSpanLimit.TotalSeconds+" seconds: "+apiEventStream.State+" "+apiEventStream.Why);
					return _followAnswer;
				}
				listsInMemory.Load(_arrayNames,isAgain:false,isBackground:false);
				AddLine("The lists as of "+listsInMemory.GetAsOf(DEFS)!.Value.Num+", "+Defs.GetDefsForCategory(DefCat.SupplyCats).Count+" definitions of the category.");
				AskAgain(listsInMemory);
				apiSessionOther=ApiSession.Open(ApiConnection.GetSession().Transport,TimeProvider.System,Security.CurUser.UserNum,ApiAuthMethod.Password,"TRIAL-COMPUTER-2");
				Get(() => _eventNumDefinition=0);
				int countCalls=Get(() => _listCalls.Count);//before the change: the lists are often asked for before the other session has its answer
				defNum=AddDefinition(apiSessionOther);
				CheckChange(listsInMemory,countCalls,"added",() => Defs.GetDef(DefCat.SupplyCats,defNum)!=null);
				CheckReset(listsInMemory,apiEventStream);
				if(Defs.GetDef(DefCat.SupplyCats,defNum)==null) {
					AddProblem("After the reset the definition that had been added is gone from the list, although it is there: newer rows were taken away.");
				}
				long defNumDeleted=defNum;
				Get(() => _eventNumDefinition=0);
				countCalls=Get(() => _listCalls.Count);
				DeleteDefinition(apiSessionOther,defNum);
				defNum=0;
				CheckChange(listsInMemory,countCalls,"deleted",() => Defs.GetDef(DefCat.SupplyCats,defNumDeleted)==null);
			}
			finally {
				apiEventStream.Dispose();
				try {
					if(defNum>0) {
						DeleteDefinition(apiSessionOther!,defNum);
					}
				}
				finally {
					apiSessionOther?.SignOut();
					ApiLists.ListsOverride=null;
					ApiRouting.FuncIsReadRoutedOverride=x => false;
					Cache.ClearCaches();
				}
			}
			return _followAnswer;
		}

		#region The steps
		///<summary>Nothing changed: the versions are confirmed, no rows come, and the lists stay as they are.</summary>
		private void AskAgain(ListsInMemory listsInMemory) {
			int countCalls=Get(() => _listCalls.Count);
			int countRows=Defs.GetDefsForCategory(DefCat.SupplyCats).Count;
			IReadOnlyList<ListChanged> listListsChanged=listsInMemory.Load(_arrayNames,isAgain:false,isBackground:false);
			if(Get(() => _listCalls.Count)!=countCalls+1) {
				AddProblem("To ask for the lists held once more took "+(Get(() => _listCalls.Count)-countCalls)+" calls, not one.");
			}
			List<string> listSentAgain=Get(() => _listSentAgain.ToList());
			if(listSentAgain.Count>0) {
				AddProblem("Sent again although the version that was named still holds: "+string.Join(", ",listSentAgain)+".");
			}
			if(listListsChanged.Count>0 || Defs.GetDefsForCategory(DefCat.SupplyCats).Count!=countRows) {
				AddProblem("Another list than before although nothing was changed: "+string.Join(", ",listListsChanged.Select(x => x.Name))+". (Somebody else at work on this database?)");
			}
			AddLine("Asked again: one call, every version confirmed without rows.");
		}

		///<summary>Nobody here asks: only the event can bring it.</summary>
		private void CheckChange(ListsInMemory listsInMemory,int countCalls,string what,Func<bool> funcIsHere) {
			TimeSpan? timeSpan=WaitUntil(funcIsHere);
			if(timeSpan==null) {
				AddProblem("A definition that somebody else "+what+" did not reach the list within "+_timeSpanLimit.TotalSeconds+" seconds"+(Get(() => _eventNumDefinition)==0 ? "; no event told of it" : "")+".");
				return;
			}
			if(WaitUntil(() => Get(() => _eventNumDefinition)>0 && listsInMemory.GetAsOf(DEFS)!.Value.Num>=Get(() => _eventNumDefinition))==null) {
				AddProblem("The answer that has the definition "+what+" says that it is older (Openpms-As-Of "+listsInMemory.GetAsOf(DEFS)!.Value.Num+") than the event that told of it ("+Get(() => _eventNumDefinition)+").");
			}
			Thread.Sleep(_timeSpanQuiet);
			List<string[]> listCalls=Get(() => _listCalls.Skip(countCalls).ToList());
			List<string> listNotConcerned=listCalls.SelectMany(x => x).Distinct().Where(x => !Kinds[x].Events.Any(y => y.StartsWith("definition.",StringComparison.Ordinal))).ToList();
			if(listNotConcerned.Count>0) {
				AddProblem("Asked for although the event does not concern them: "+string.Join(", ",listNotConcerned)+".");
			}
			AddLine("A definition that somebody else "+what+" is here after "+Tell(timeSpan)+", with "+listCalls.Count+" calls.");
		}

		private void CheckReset(ListsInMemory listsInMemory,ApiEventStream apiEventStream) {
			List<string> listNamesHeld=listsInMemory.GetNamesHeld();
			int countCalls=Get(() => _listCalls.Count);
			Get(() => _isNextOpenedWithAnotherSeries=true);
			apiEventStream.ComputerWoke();//opens the stream again at once
			TimeSpan? timeSpan=WaitUntil(() => Get(() => _countLost>0 && listNamesHeld.All(x => _listCalls.Skip(countCalls).Any(y => y.Contains(x)))));
			if(timeSpan==null) {
				AddProblem("With the number of another series the stream "+(Get(() => _countLost)==0 ? "sent no reset" : "sent a reset, and the lists held were not all asked for")+" within "+_timeSpanLimit.TotalSeconds+" seconds.");
				return;
			}
			Thread.Sleep(_timeSpanQuiet);
			int countLost=Get(() => _countLost);
			if(countLost>1) {
				AddProblem("One reset was due, and "+countLost+" came: the lists are read again and again.");
			}
			List<string[]> listCalls=Get(() => _listCalls.Skip(countCalls).ToList());
			List<string> listAgain=listNamesHeld.Where(x => listCalls.Count(y => y.Contains(x))>1).ToList();
			if(listAgain.Count>0) {
				AddProblem("After the reset asked for more than once: "+string.Join(", ",listAgain)+" ("+listCalls.Count+" calls).");
			}
			AddLine("After a reset the "+listNamesHeld.Count+" lists held were asked for again after "+Tell(timeSpan)+", with "+listCalls.Count+" calls.");
		}
		#endregion The steps

		#region Somebody else
		private static long AddDefinition(ApiSession apiSession) {
			return apiSession.Send<ApiDef>(new ApiCall(ApiOperations.CreateDefinition) { Body=new DefCreate { Category=DefCat.SupplyCats.ToString(),
				ItemName="Trial "+DateTime.Now.ToString("HHmmss",CultureInfo.InvariantCulture),ItemValue="",ItemColor=0,IsHidden=false,Supp="" } }).Value!.DefNum!.Value;
		}

		private static void DeleteDefinition(ApiSession apiSession,long defNum) {
			Dictionary<string,long> dictPath=new Dictionary<string,long> { ["DefNum"]=defNum };
			string eTag=apiSession.Send<ApiDef>(new ApiCall(ApiOperations.GetDefinition) { PathValues=dictPath }).ETag;
			apiSession.Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteDefinition) { PathValues=dictPath,IfMatch=eTag });
		}
		#endregion Somebody else
	}
}
