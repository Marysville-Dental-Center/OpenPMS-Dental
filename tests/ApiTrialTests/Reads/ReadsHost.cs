// READS-G10: the part of a side's process (SideHost) that reads: both ways one after the other in this one process and on the database that the service is on, so nothing but the way differs. The areas are
// switched for this process alone, and every switch empties the lists in memory: neither way answers from what the other, or the user before, had read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace ApiTrialTests.Reads {
	///<summary>What one read's cases came to, for one user.</summary>
	public sealed class ReadAnswer {
		///<summary>Of all cases of the read for this user: the caller goes on until it has asked for them all.</summary>
		public int CountCases { get; set; }
		public int CountCompared { get; set; }
		public int CountRows { get; set; }
		///<summary>That no row of Allowed/Reads explains, each with its case and the requests' IDs; at most ReadsHost.COUNT_TOLD of a case, and then how many more there are.</summary>
		public List<string> Differences { get; set; }=new List<string>();
		public int CountDifferences { get; set; }
		///<summary>Of them, those that KnownFaults/Reads names: the read is not the same all the same.</summary>
		public int CountKnown { get; set; }
		///<summary>The rows of KnownFaults/Reads that were met, by their place.</summary>
		public HashSet<int> KnownSeen { get; set; }=new HashSet<int>();
		///<summary>The rows of Allowed/Reads that explained one, by their place.</summary>
		public HashSet<int> AllowedSeen { get; set; }=new HashSet<int>();
		public SortedSet<string> LeftOut { get; set; }=new SortedSet<string>(StringComparer.Ordinal);
		public SortedSet<string> Rounded { get; set; }=new SortedSet<string>(StringComparer.Ordinal);
		public SortedSet<string> SortedAlike { get; set; }=new SortedSet<string>(StringComparer.Ordinal);
		///<summary>The API was asked, with whatever outcome.</summary>
		public int CountRequests { get; set; }
		///<summary>For a user without the permission: how many cases the API refused, as it must.</summary>
		public int CountRefused { get; set; }
		///<summary>The case with the most rows, for the times.</summary>
		public int IndexLargest { get; set; }
		public int RowsLargest { get; set; }=-1;
	}

	///<summary>Both ways of one case, measured: medians.</summary>
	public sealed class ReadTime {
		public string Case { get; set; }="";
		public int Pairs { get; set; }
		public double DirectMs { get; set; }
		public double RoutedMs { get; set; }
		///<summary>The slowest of the measured pairs.</summary>
		public double DirectMsSlowest { get; set; }
		public double RoutedMsSlowest { get; set; }
		///<summary>The questions to the database.</summary>
		public int DirectCommands { get; set; }
		///<summary>Requests to the service, and questions to the database that the routed way still asks.</summary>
		public int RoutedCalls { get; set; }
		public int RoutedCommands { get; set; }
		///<summary>The answers of the service over the network, and as they are read.</summary>
		public long RoutedBytes { get; set; }
		public long RoutedBytesRead { get; set; }
		///<summary>The service's own time by its header Server-Timing, medians of all calls of the read together.</summary>
		public double ServerMs { get; set; }
		public double CallerMs { get; set; }
		public double WaitMs { get; set; }
		public double DbMs { get; set; }
		public int Statements { get; set; }
		///<summary>The slowest call: operation, request ID and header.</summary>
		public string Slowest { get; set; }="";

		///<summary>With so much more time for each round trip, worked out, not measured: each question and each call waits once.</summary>
		public (double direct,double routed) WithRoundTrip(double ms) {
			return (DirectMs+DirectCommands*ms,RoutedMs+(RoutedCalls+RoutedCommands)*ms);
		}
	}

	public sealed class ReadsHost:IDisposable {
		public const int COUNT_TOLD=25;
		///<summary>Of these at most so many of one column, so that one that differs in every row does not hide the others.</summary>
		private const int COUNT_TOLD_OF_COLUMN=5;
		///<summary>A pair more may take as long as the first ones: together they stay under the limit of a call to this process (SideProcess).</summary>
		private static readonly TimeSpan _timeSpanPairs=TimeSpan.FromSeconds(60);
		private readonly RequestRecorder? _requestRecorder;
		private readonly Uri? _uriBase;
		private readonly DatabaseWatcher _databaseWatcher;
		private readonly ActivityListener _activityListener;
		private readonly Dictionary<string,ReadWrites> _dictWrites=new Dictionary<string,ReadWrites>(StringComparer.Ordinal);
		private readonly StatementWatch _statementWatch=new StatementWatch();
		private int _countCommands;
		private DateTime _now;

		///<param name="requestRecorder">Null for a process without a service: both ways are then the program's own.</param>
		public ReadsHost(RequestRecorder? requestRecorder,Uri? uriBase,TrialDatabaseAddress trialDatabaseAddress) {
			_requestRecorder=requestRecorder;
			_uriBase=uriBase;
			_databaseWatcher=new DatabaseWatcher(trialDatabaseAddress);
			_activityListener=new ActivityListener { ShouldListenTo=x => x.Name=="MySqlConnector",Sample=(ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
				ActivityStarted=x => {
					if(x.OperationName=="Execute") {
						Interlocked.Increment(ref _countCommands);
						_statementWatch.Start();
					}
				},
				ActivityStopped=x => {
					if(x.OperationName=="Execute") {
						_statementWatch.Stop(StatementWatch.GetText(x));
					}
				} };
			ActivitySource.AddActivityListener(_activityListener);
		}

		public void Dispose() {
			_activityListener.Dispose();
			_databaseWatcher.Dispose();
		}

		///<summary>A user has signed in: this computer's row and what the sign-in wrote are there from now on.</summary>
		public void NoteSignIn() {
			UseDirect();
			Computers.GetTableFromCache(true);//makes the row when there is none
			if(_requestRecorder!=null) {
				_requestRecorder.WaitUntilIdle(_uriBase!);
			}
			_dictWrites.Clear();
			_databaseWatcher.AddChanges(new SideResult(),_databaseWatcher.FindChanged());
		}

		#region The two ways
		private static void ClearLists() {
			Cache.ClearCaches();
			//Security.CurUser keeps its groups by itself; its permissions are asked of the list.
		}

		///<summary>As the program without the API.</summary>
		private static void UseDirect() {
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiLists.ListsOverride=null;
			ClearLists();
		}

		///<summary>As the release that reads through the API: then its areas save through it too, a line of the Audit Trail included.</summary>
		private void UseRouted() {
			if(_requestRecorder==null) {
				UseDirect();
				return;
			}
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			ApiRouting.FuncIsRoutedOverride=x => true;
			ApiLists.ListsOverride=new ListsInMemory(new ReferenceData(ApiConnection.GetSession),() => null);
			ClearLists();
		}

		private void Use(bool isRouted) {
			if(isRouted) {
				UseRouted();
			}
			else {
				UseDirect();
			}
		}
		#endregion The two ways

		private List<ReadCase> GetCases(ReadTrial readTrial) {
			UseDirect();
			if(_now==DateTime.MinValue || _now.Date!=DateTime.Today) {
				_now=DateTime.Now;
				_now=_now.AddTicks(-(_now.Ticks%TimeSpan.TicksPerSecond));
			}
			AppointmentPeriodReads.FuncGetNowOverride=() => _now;//who waits, and how long, to the same second both ways
			return CheckNames(readTrial.Name,readTrial.Cases(new ReadData(Security.CurUser,_now)),_now);
		}

		///<summary>A name says what a case asks, so two with the same name are a slip. On the last and the first day of a month they are not: until today and the whole month, or the first day and today, are the same days then, and the first of the two stands for both.</summary>
		internal static List<ReadCase> CheckNames(string name,IEnumerable<ReadCase> enumerableReadCases,DateTime now) {
			List<ReadCase> listReadCases=enumerableReadCases.ToList();
			if(now.Day==1 || now.Date.AddDays(1).Day==1) {
				return listReadCases.DistinctBy(x => x.Name).ToList();
			}
			string? nameTwice=listReadCases.GroupBy(x => x.Name).FirstOrDefault(x => x.Count()>1)?.Key;
			return nameTwice==null ? listReadCases : throw new InvalidOperationException(name+" has two cases with the name "+nameTwice+".");
		}

		#region Comparing
		private sealed class Outcome {
			public ReadResult? Result;
			///<summary>Null when it gave a result.</summary>
			public Exception? Exception;
			public List<string> Requests=new List<string>();
			public bool IsRefused;
			public List<(ReadWritten written,DateTime dateTime)> Written=new List<(ReadWritten written,DateTime dateTime)>();
		}

		///<summary>The cases from the first on, as many as there is time for: a call to this process has a limit (SideProcess).</summary>
		public ReadAnswer Compare(ReadTrial readTrial,int first,int count,AllowedList allowedList,AllowedList knownFaults) {
			List<ReadCase> listReadCases=GetCases(readTrial);
			ReadAnswer readAnswer=new ReadAnswer { CountCases=listReadCases.Count };
			bool isAllowed=readTrial.IsAllowed();
			listReadCases=listReadCases.Skip(first).Take(count).ToList();
			if(listReadCases.Count==0) {
				return readAnswer;
			}
			string nameOfLine=readTrial.NameOfLine=="" ? readTrial.Name : readTrial.NameOfLine;
			if(!_dictWrites.TryGetValue(nameOfLine,out ReadWrites? readWrites)) {
				_dictWrites[nameOfLine]=readWrites=new ReadWrites(readTrial.Writes.Select(x => ((int)x).ToString(CultureInfo.InvariantCulture)),readTrial.IsLineEachTime || _requestRecorder==null,
					readTrial.IsReread && _requestRecorder!=null,readTrial.IsLineEachHour && _requestRecorder!=null,readTrial.IsRawReport && _requestRecorder!=null);//the program's own way has a line each time, on both sides
			}
			TakeChanges();//what finding the arguments wrote is none of the reading
			//The API first: the line of an opening is then its own.
			UseRouted();
			List<Outcome> listRouted=listReadCases.Select(x => Read(GetRouted(x),isRouted:true,_requestRecorder!=null && readWrites.IsAskedAgain ? 2 : 1,
				isReread:readTrial.IsReread && !x.IsOpenedTwice)).ToList();
			UseDirect();
			List<Outcome> listDirect=!isAllowed && _requestRecorder!=null ? new List<Outcome>() : listReadCases.Select(x => Read(x.Direct,isRouted:false,1)).ToList();
			if(_requestRecorder==null) {
				TakeChanges();
			}
			for(int i=0;i<listReadCases.Count;i++) {
				List<Difference> listDifferences=new List<Difference>();
				if(listDirect.Count==0) {
					listDifferences.AddRange(CompareRefused(listRouted[i],readTrial,readAnswer));
				}
				else {
					listDifferences.AddRange(CompareResults(readTrial,listReadCases[i],listDirect[i],listRouted[i],readAnswer));
				}
				if(!readTrial.IsOnlyTimed) {
					ReadWritten readWrittenDirect=listDirect.Count==0 ? new ReadWritten() : listDirect[i].Written[0].written;
					listDifferences.AddRange(listReadCases[i].IsOpenedTwice ? readWrites.JudgeOpenings(readWrittenDirect,listRouted[i].Written) : readWrites.Judge(readWrittenDirect,listRouted[i].Written,listRouted[i].IsRefused));
				}
				Note(readTrial,listReadCases[i],listDifferences,listRouted[i],allowedList,knownFaults,readAnswer);
				readAnswer.CountRequests+=listRouted[i].Requests.Count;
				int countRows=listDirect.Count==0 ? 0 : listDirect[i].Result?.CountRows??0;
				readAnswer.CountRows+=countRows;
				if(countRows>readAnswer.RowsLargest) {
					readAnswer.RowsLargest=countRows;
					readAnswer.IndexLargest=first+i;
				}
			}
			readAnswer.CountCompared=listReadCases.Count;
			return readAnswer;
		}

		///<summary>What was written up to here is looked at no more. Without a service Read asks the database only after a statement that may have written: here it is asked in any case, so nothing else goes unseen.</summary>
		private void TakeChanges() {
			bool mayHaveWritten=_statementWatch.TakeMayHaveWritten();
			List<string> listChanged=_databaseWatcher.FindChanged();
			if(_requestRecorder==null && !mayHaveWritten && listChanged.Count>0) {
				throw new InvalidOperationException("Something wrote to "+string.Join(", ",listChanged)+" that is no statement of this process.");
			}
			_databaseWatcher.AddChanges(new SideResult(),listChanged);
		}

		///<summary>Without a service the program's own way stands on both sides.</summary>
		private Func<object?> GetRouted(ReadCase readCase) {
			return _requestRecorder==null ? readCase.Direct : readCase.Routed;
		}

		///<param name="isReread">All but the first are marked as readings of what is shown already.</param>
		private Outcome Read(Func<object?> read,bool isRouted,int times,bool isReread=false) {
			Outcome outcome=new Outcome();
			for(int i=0;i<times;i++) {
				_requestRecorder?.Clear();
				if(_requestRecorder!=null) {
					_requestRecorder.IsRecording=true;
					_requestRecorder.IsReread=isReread && i>0;
				}
				try {
					ReadResult readResult=ReadResult.Make(read());//here, with the lists of this way: a property may ask one
					outcome.Result??=readResult;
				}
				catch(Exception ex) {//whatever it is, it is this case's outcome, and the others are to be compared too
					outcome.Exception=ex;
				}
				if(_requestRecorder!=null) {
					_requestRecorder.IsReread=false;
					_requestRecorder.IsRecording=false;
					_requestRecorder.ThrowIfRefused();//the harness's own: another service, or another database
					if(isRouted) {
						_requestRecorder.WaitUntilIdle(_uriBase!);
						outcome.Requests.AddRange(_requestRecorder.GetRequests());
						outcome.IsRefused|=outcome.Requests.Exists(x => IsRefusal(x));//also one that the program swallows
					}
				}
				SideResult sideResult=new SideResult();
				//With a service somebody else writes too, so the database is asked. Without one only this process does, and it knows its statements.
				if(_requestRecorder!=null || _statementWatch.TakeMayHaveWritten()) {
					_databaseWatcher.AddChanges(sideResult,_databaseWatcher.FindChanged());
				}
				ReadWritten readWritten=ReadWritten.From(sideResult);
				outcome.Written.Add((readWritten,DateTime.Now));
			}
			return outcome;
		}

		///<summary>Of a line of RequestRecorder.GetRequests: "operation status ...", or "method path status ..." for an operation that it has no name for.</summary>
		public static bool IsRefusal(string request) {
			string[] arrayParts=request.Split(' ');
			return arrayParts.Length>1 && (arrayParts[1].StartsWith('/') ? arrayParts.ElementAtOrDefault(2) : arrayParts[1])=="403";
		}

		///<summary>The user may not open the window, so there is nothing to compare with: the API has to refuse.</summary>
		private static IEnumerable<Difference> CompareRefused(Outcome outcomeRouted,ReadTrial readTrial,ReadAnswer readAnswer) {
			if(outcomeRouted.IsRefused) {
				readAnswer.CountRefused++;
			}
			else if(outcomeRouted.Requests.Count>0) {//nothing was asked for: nothing could be refused
				yield return new Difference(DifferenceKind.Refused,ReadResult.NAME,"","","","the user has none of "+string.Join(", ",readTrial.Rights),"answered");
			}
		}

		private List<Difference> CompareResults(ReadTrial readTrial,ReadCase readCase,Outcome outcomeDirect,Outcome outcomeRouted,ReadAnswer readAnswer) {
			List<Difference> listDifferences=new List<Difference>();
			if(outcomeRouted.IsRefused) {
				listDifferences.Add(new Difference(DifferenceKind.Refused,ReadResult.NAME,"","","","shown to this user","refused"));
				return listDifferences;
			}
			if(outcomeDirect.Exception!=null || outcomeRouted.Exception!=null) {//both failing alike would look as if they were the same
				listDifferences.Add(new Difference(DifferenceKind.Said,ReadResult.NAME,"","","",Describe(outcomeDirect.Exception),Describe(outcomeRouted.Exception)));
				return listDifferences;
			}
			if(readTrial.IsOnlyTimed) {
				return listDifferences;
			}
			readTrial.AsShown?.Invoke(new ReadShown(outcomeDirect.Result!,readCase,Security.CurUser));
			if(_requestRecorder==null) {
				readTrial.AsShown?.Invoke(new ReadShown(outcomeRouted.Result!,readCase,Security.CurUser));
			}
			ReadComparison readComparison=ReadComparer.Compare(outcomeDirect.Result!,outcomeRouted.Result!,_requestRecorder==null ? readCase.Rules.WithoutLeftOut() : readCase.Rules);
			readAnswer.LeftOut.UnionWith(readComparison.LeftOut);
			readAnswer.Rounded.UnionWith(readComparison.Rounded);
			readAnswer.SortedAlike.UnionWith(readComparison.SortedAlike);
			return readComparison.Differences;
		}

		private static string Describe(Exception? exception) {
			return exception==null ? "a result" : SideHost.DescribeFailure(exception,"");
		}

		private static void Note(ReadTrial readTrial,ReadCase readCase,List<Difference> listDifferences,Outcome outcomeRouted,AllowedList allowedList,
			AllowedList knownFaults,ReadAnswer readAnswer)
		{
			List<Difference> listNotAllowed=allowedList.GetNotAllowed(readTrial.Name,listDifferences);
			readAnswer.AllowedSeen.UnionWith(Enumerable.Range(0,allowedList.Entries.Count).Where(x => allowedList.Entries[x].HasHappened));
			readAnswer.CountDifferences+=listNotAllowed.Count;
			if(listNotAllowed.Count==0) {
				return;
			}
			HashSet<Difference> hashSetUnknown=new HashSet<Difference>(knownFaults.GetNotAllowed(readTrial.Name,listNotAllowed),ReferenceEqualityComparer.Instance);
			readAnswer.KnownSeen.UnionWith(Enumerable.Range(0,knownFaults.Entries.Count).Where(x => knownFaults.Entries[x].HasHappened));
			readAnswer.CountKnown+=listNotAllowed.Count-hashSetUnknown.Count;
			//what is new first, and of that a table, a column or a row that only one way has: it often explains the values
			listNotAllowed=listNotAllowed.OrderBy(x => hashSetUnknown.Contains(x) ? 0 : 1).ThenBy(x => x.Kind==DifferenceKind.Column || x.Kind==DifferenceKind.Missing || x.Kind==DifferenceKind.Added ? 0 : 1).ToList();
			List<Difference> listTold=listNotAllowed.GroupBy(x => (x.Kind,x.Table,x.Column,hashSetUnknown.Contains(x))).SelectMany(x => x.Take(COUNT_TOLD_OF_COLUMN)).Take(COUNT_TOLD).ToList();
			readAnswer.Differences.AddRange(listTold.Select(x => (hashSetUnknown.Contains(x) ? "" : "KNOWN ("+knownFaults.Entries.First(y => y.Allows(readTrial.Name,x)).ParityRow+") ")
				+readCase.Name+": "+x));
			if(listNotAllowed.Count>listTold.Count) {
				readAnswer.Differences.Add(readCase.Name+": and "+(listNotAllowed.Count-listTold.Count).ToString(CultureInfo.InvariantCulture)+" more, in "
					+string.Join(", ",listNotAllowed.Where(x => !listTold.Contains(x)).Select(x => x.Kind+" "+x.Table+(x.Column=="" ? "" : "."+x.Column)).Distinct().Take(20)));
			}
			readAnswer.Differences.AddRange(outcomeRouted.Requests.Take(5).Select(x => readCase.Name+":   asked "+x));
		}
		#endregion Comparing

		///<summary>The lists in memory while the event stream runs, for the user signed in (ListsFollowed).</summary>
		public FollowAnswer Follow() {
			if(_requestRecorder==null) {
				throw new InvalidOperationException("Without a service there is no event stream.");
			}
			UseDirect();
			_requestRecorder.IsRecording=false;
			try {
				return new ListsFollowed().Run();
			}
			finally {
				UseDirect();
				_requestRecorder.ThrowIfRefused();
			}
		}

		#region Times
		///<summary>pairs: with the first, which is left out. The order changes each time, and each measured call comes after one of the same way that is not measured: the lists that it needs are then in memory,
		///and the database has the rows at hand, for both ways alike. ReadTrial.IsMeasuredCold: without that one, and with empty lists. A read that takes long, a report in its window, has fewer pairs.</summary>
		public ReadTime Measure(ReadTrial readTrial,int index,int pairs) {
			ReadCase readCase=GetCases(readTrial)[index];
			ReadTime readTime=new ReadTime { Case=readCase.Name,Pairs=pairs-1 };
			List<double> listDirect=new List<double>();
			List<double> listRouted=new List<double>();
			List<(string operationId,string requestId,string timing)[]> listServer=new List<(string,string,string)[]>();
			long ticksStart=Stopwatch.GetTimestamp();
			for(int i=0;i<pairs;i++) {
				if(i>1 && Stopwatch.GetElapsedTime(ticksStart)>_timeSpanPairs) {
					readTime.Pairs=i-1;
					readTime.Case+=" ("+readTime.Pairs+(readTime.Pairs==1 ? " pair)" : " pairs)");
					break;
				}
				foreach(bool isRouted in new[] { i%2==0,i%2!=0 }) {
					Func<object?> read=isRouted ? GetRouted(readCase) : readCase.Direct;
					Use(isRouted);
					if(!readTrial.IsMeasuredCold) {
						read();
					}
					_requestRecorder?.Clear();
					if(_requestRecorder!=null) {
						_requestRecorder.IsRecording=true;
						_requestRecorder.IsTimesOnly=i>0;//the first pair, which is left out of the times, has the calls and sizes
					}
					Interlocked.Exchange(ref _countCommands,0);
					long ticks=Stopwatch.GetTimestamp();
					read();
					double ms=Stopwatch.GetElapsedTime(ticks).TotalMilliseconds;
					int countCommands=Interlocked.Exchange(ref _countCommands,0);
					if(_requestRecorder!=null) {
						_requestRecorder.IsTimesOnly=false;
						_requestRecorder.ThrowIfRefused();
					}
					if(isRouted && i==0) {
						readTime.RoutedCalls=_requestRecorder?.GetRequests().Count??0;
						(readTime.RoutedBytes,readTime.RoutedBytesRead)=_requestRecorder?.GetAnswerBytes()??(0,0);
						readTime.RoutedCommands=countCommands;
					}
					else if(!isRouted) {
						readTime.DirectCommands=countCommands;
					}
					if(i>0) {
						if(isRouted) {
							listServer.Add(_requestRecorder?.GetServerTimings().ToArray()??Array.Empty<(string,string,string)>());
						}
						(isRouted ? listRouted : listDirect).Add(ms);
					}
				}
			}
			if(_requestRecorder!=null) {
				_requestRecorder.IsRecording=false;
			}
			UseDirect();
			readTime.DirectMs=GetMedian(listDirect);
			readTime.RoutedMs=GetMedian(listRouted);
			readTime.DirectMsSlowest=listDirect.DefaultIfEmpty(0).Max();
			readTime.RoutedMsSlowest=listRouted.DefaultIfEmpty(0).Max();
			double GetPart(string part) => GetMedian(listServer.Select(x => x.Sum(y => ServerTime.GetMs(y.timing,part))).ToList());
			readTime.ServerMs=GetPart("total");
			readTime.CallerMs=GetPart("caller");
			readTime.WaitMs=GetPart("wait");
			readTime.DbMs=GetPart("db");
			readTime.Statements=listServer.Select(x => x.Sum(y => ServerTime.GetCountStatements(y.timing))).DefaultIfEmpty(0).Max();
			(string operationId,string requestId,string timing) slowest=listServer.SelectMany(x => x).OrderByDescending(x => ServerTime.GetMs(x.timing,"total")).FirstOrDefault();
			readTime.Slowest=string.IsNullOrEmpty(slowest.timing) ? "" : slowest.operationId+" "+slowest.requestId+" "+slowest.timing;
			return readTime;
		}

		///<summary>Where the time of one read goes, in lines (CallParts). name "": the service's health.</summary>
		public string MeasureParts(string name,int index,TrialSettings trialSettings,Action actionSignIn) {
			if(_requestRecorder==null) {
				throw new InvalidOperationException("Without a service there are no parts.");
			}
			CallParts callParts=new CallParts(trialSettings,_requestRecorder);
			if(name=="") {
				return CallParts.Describe("The service's health (nobody signed in, no database asked for a user)",callParts.RunHealth());
			}
			UseDirect();
			ReadCase readCase=GetCases(ReadLists.Find(name))[index];
			try {
				Use(true);
				return CallParts.Describe(name+", "+readCase.Name,callParts.Run(readCase.Routed,() => {
					UseDirect();
					actionSignIn();
					Use(true);
				}));
			}
			finally {
				UseDirect();
				_requestRecorder.ThrowIfRefused();
			}
		}

		public static double GetMedian(List<double> listValues) {
			List<double> listSorted=listValues.OrderBy(x => x).ToList();
			return listSorted.Count==0 ? 0 : (listSorted[(listSorted.Count-1)/2]+listSorted[listSorted.Count/2])/2;
		}
		#endregion Times
	}
}
