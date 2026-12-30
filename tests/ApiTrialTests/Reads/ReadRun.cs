// READS-G10: runs the reads as each user and writes what came of it. The reading itself is in the process of a side (ReadsHost).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using MySqlConnector;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Reads {
	public sealed class ReadRun:IDisposable {
		///<summary>As the harness has them (TrialUser): every right, a front desk, no right, one clinic. A limit of days is for changes.</summary>
		public static readonly string[] Users=new[] { TrialUser.Administrator,TrialUser.FrontDesk,TrialUser.NoPermission,TrialUser.OneClinic };
		///<summary>One call to the side's process has a limit of three minutes.</summary>
		private const int COUNT_CASES_OF_A_CALL=10;
		private readonly TrialDatabaseAddress _trialDatabaseAddress;
		private readonly SideProcess _sideProcess;
		private readonly bool _isRouted;
		private readonly string _folderAllowed;
		private readonly AllowedList _allowedList;
		private readonly string _pathKnown;
		private readonly AllowedList _knownFaults;
		private readonly List<string> _listProblems=new List<string>();
		///<summary>By their place: the user, then the read.</summary>
		private readonly SortedDictionary<(int user,int read),string> _dictLines=new SortedDictionary<(int user,int read),string>();
		private readonly SortedDictionary<int,string> _dictTimes=new SortedDictionary<int,string>();
		private readonly HashSet<string> _hashSetAsked=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetWithRows=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetWithCases=new HashSet<string>(StringComparer.Ordinal);
		private bool _isAllReached=true;
		private readonly List<string> _listEmpty=new List<string>();
		public DateTime Limit { get; set; }=DateTime.MaxValue;
		///<summary>Only the reads with these words in their names, separated by ";;"; those with a word after "!" are left out; "": all.</summary>
		public string Words { get; set; }="";
		///<summary>Words has whole names: "Edit Claim" does not bring "Edit Claim Procedure" along.</summary>
		public bool AreWholeNames { get; set; }
		///<summary>"": all of them.</summary>
		public string UserAsked { get; set; }="";
		public bool IsMeasured { get; set; }=true;
		///<summary>As in a practice without clinics: the preference is set in each database for this run, and back at its end. The data keep their clinics.</summary>
		public bool IsWithoutClinics { get; set; }
		///<summary>With the first pair, which is left out.</summary>
		public int Pairs { get; set; }=11;
		public int CountCompared { get; private set; }
		public int CountDifferences { get; private set; }
		///<summary>Of CountDifferences.</summary>
		public int CountKnown { get; private set; }
		///<summary>By the read's name.</summary>
		public Dictionary<string,ReadTime> Times { get; }=new Dictionary<string,ReadTime>(StringComparer.Ordinal);
		///<summary>By the read's name: the case with the most rows for the first user.</summary>
		public Dictionary<string,int> Largest { get; }=new Dictionary<string,int>(StringComparer.Ordinal);
		public IReadOnlyList<string> Problems => _listProblems;
		///<summary>Of these only the columns were compared.</summary>
		public IReadOnlyList<string> NamesWithoutRow => _listEmpty;
		///<summary>More databases with the same rows, each with the settings file of the service that stands for it ("" for the program's own way): the reads and users are divided among all of them and run at
		///the same time. Nothing is left out by it. One database can not have two at once: what the one writes would be found by the other.</summary>
		public IReadOnlyList<(TrialDatabaseAddress address,string pathSettings)> Beside { get; set; }=Array.Empty<(TrialDatabaseAddress,string)>();

		///<param name="isRouted">Through the service; false: the program's own way twice.</param>
		///<param name="folderAllowed">Allowed/Reads, or "" for none.</param>
		///<param name="pathKnown">KnownFaults/Reads/(build).tsv, or "".</param>
		///<param name="pathSettings">Of the service; "" for the one that TrialSettings.VARIABLE_FILE names.</param>
		public ReadRun(TrialDatabaseAddress trialDatabaseAddress,bool isRouted,string folderAllowed,string pathKnown="",string pathSettings="") {
			_trialDatabaseAddress=trialDatabaseAddress;
			_pathKnown=pathKnown;
			_knownFaults=AllowedList.ReadIfThere(pathKnown);
			_isRouted=isRouted;
			_folderAllowed=folderAllowed;
			_allowedList=AllowedList.ReadFolder(folderAllowed);
			_sideProcess=new SideProcess(trialDatabaseAddress,isRouted ? string.Join(",",Enum.GetNames(typeof(ApiArea))) : "",pathSettings);
		}

		public void Dispose() {
			_sideProcess.Dispose();
		}

		///<summary>As the administrator, in a process of its own: the lists in memory while the event stream runs.</summary>
		public static FollowAnswer Follow(TrialDatabaseAddress trialDatabaseAddress,string pathSettings="") {
			using SideProcess sideProcess=new SideProcess(trialDatabaseAddress,string.Join(",",Enum.GetNames(typeof(ApiArea))),pathSettings);
			sideProcess.Call(SideHost.READS_SIGN_IN,TrialUser.Administrator);
			return JsonSerializer.Deserialize<FollowAnswer>(sideProcess.Call(SideHost.READS_FOLLOW))!;
		}

		///<summary>The smallest question, a patient and a day.</summary>
		public static readonly string[] NamesOfParts=new[] { "UserodApptViews.GetOneForUserAndClinic","Family, a patient as the module shows them","Schedule, the day as the module shows it" };

		///<summary>As the administrator: where the time of these reads (NamesOfParts) goes (CallParts), each in a process of its own, so that its first call is a first one. What the reads answer is not judged here.</summary>
		public static string RunParts(TrialDatabaseAddress trialDatabaseAddress,string[] arrayNames,string pathSettings="") {
			Dictionary<string,int> dictLargest;
			using(ReadRun readRun=new ReadRun(trialDatabaseAddress,isRouted:true,"",pathSettings:pathSettings) { Words=string.Join(";;",arrayNames),UserAsked=TrialUser.Administrator,IsMeasured=false }) {
				readRun.Run();
				dictLargest=readRun.Largest;
			}
			List<string> listTexts=new List<string>();
			foreach(string name in new[] { "" }.Concat(arrayNames)) {
				using SideProcess sideProcess=new SideProcess(trialDatabaseAddress,string.Join(",",Enum.GetNames(typeof(ApiArea))),pathSettings);
				sideProcess.Call(SideHost.READS_SIGN_IN,TrialUser.Administrator);
				listTexts.Add(sideProcess.Call(SideHost.READS_PARTS,name,(name=="" ? 0 : dictLargest[name]).ToString(CultureInfo.InvariantCulture),TrialUser.Administrator));
			}
			return "API trial, Reads, where the time goes: GOOD\r\nIn ms, "+CallParts.COUNT_REPEATS+" repeats after "+CallParts.COUNT_WARM+" that are left out; the slowest tenth: nine of ten are not slower. A report, not a fault.\r\n\r\n"
				+string.Join("\r\n\r\n",listTexts);
		}

		public bool IsGood => _listProblems.Count==0 && CountDifferences==0 && CountCompared>0;
		///<summary>Every difference is one that KnownFaults/Reads names, and each of those still happens. Good only for the stand-in: against the service a known fault is a fault.</summary>
		public bool IsAsKnown => _listProblems.Count==0 && CountDifferences==CountKnown && CountCompared>0;

		public void Run() {
			if(!IsWithoutClinics) {
				RunAll();
				return;
			}
			try {
				SetClinics(isWithout:true);
				RunAll();
			}
			finally {
				SetClinics(isWithout:false);
			}
		}

		///<summary>With the signal by which every program and the service read their preferences again.</summary>
		private void SetClinics(bool isWithout) {
			foreach(TrialDatabaseAddress trialDatabaseAddress in Beside.Select(x => x.address).Prepend(_trialDatabaseAddress)) {
				using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
				using MySqlCommand mySqlCommand=new MySqlCommand("UPDATE preference SET ValueString=@value WHERE PrefName='EasyNoClinics';"
					+"INSERT INTO signalod (SigDateTime,FKey,FKeyType,IType,RemoteRole,MsgValue) VALUES (NOW(),0,'',@type,0,'')",mySqlConnection);
				mySqlCommand.Parameters.AddWithValue("@value",isWithout ? "1" : "0");
				mySqlCommand.Parameters.AddWithValue("@type",(int)OpenPmsDentalBusiness.InvalidType.Prefs);
				mySqlCommand.ExecuteNonQuery();
			}
		}

		private void RunAll() {
			HashSet<string> hashSetNotServed=new HashSet<string>(JsonSerializer.Deserialize<List<string>>(_sideProcess.Call(SideHost.READS_NOT_SERVED))!,StringComparer.Ordinal);
			List<ReadTrial> listReadTrials=ReadLists.All.Where(x => AreWholeNames ? Words=="" || Words.Split(";;").Contains(x.Name) : ReadLists.IsAskedFor(x.Name,Words)).ToList();
			foreach(ReadTrial readTrial in listReadTrials.Where(x => x.Operations.Any(y => hashSetNotServed.Contains(y.OperationId))).ToList()) {
				_listProblems.Add("NOT SERVED "+readTrial.Name+": the service does not list "+string.Join(", ",readTrial.Operations.Select(x => x.OperationId).Where(hashSetNotServed.Contains)));
				listReadTrials.Remove(readTrial);
			}
			string[] arrayUsers=UserAsked=="" ? Users : new[] { UserAsked };
			int count=Beside.Count+1;
			//Every part as each user: a process signs in as few times as it can, and the reads that take long stand side by side in the list
			ConcurrentQueue<ReadPart> queue=new ConcurrentQueue<ReadPart>(arrayUsers.SelectMany((user,index) => Enumerable.Range(0,count).Select(part => new ReadPart(index,user,
				listReadTrials.Select((readTrial,place) => (readTrial,place)).Where(x => x.place%count==part).ToList()))));
			if(count==1) {
				RunReads(queue);
			}
			else {
				RunBeside(queue);
			}
			foreach(ReadTrial readTrial in listReadTrials) {
				if(!_hashSetWithCases.Contains(readTrial.Name)) {
					_listProblems.Add("NO ARGUMENTS "+readTrial.Name+": the data have nothing to ask it for, so nothing was compared.");
				}
				else if(_isRouted && !_hashSetAsked.Contains(readTrial.Name)) {
					_listProblems.Add("NOT ROUTED "+readTrial.Name+": the service was not asked. Both ways were the program itself, so it says nothing about the API.");
				}
				else if(!_hashSetWithRows.Contains(readTrial.Name)) {
					_listEmpty.Add(readTrial.Name);
				}
			}
			if(_isAllReached && UserAsked=="") {//with one user alone a difference of the others does not happen
				HashSet<string> hashSetRun=new HashSet<string>(listReadTrials.Select(x => x.Name),StringComparer.Ordinal);
				_listProblems.AddRange(_allowedList.GetNotSeen(hashSetRun,isPart:Words!="").Where(x => _isRouted).Select(x => "Allowed and did not happen, take it off the list: "+x));
				_listProblems.AddRange(_knownFaults.GetNotSeen(hashSetRun,isPart:Words!="").Where(x => _isRouted).Select(x => "A known fault that is gone, take it off KnownFaults/Reads: "+x));
			}
		}

		///<summary>Some of the reads, as one user.</summary>
		private sealed class ReadPart {
			public int IndexUser { get; }
			public string User { get; }
			public List<(ReadTrial readTrial,int place)> Reads { get; }

			public ReadPart(int indexUser,string user,List<(ReadTrial readTrial,int place)> reads) {
				IndexUser=indexUser;
				User=user;
				Reads=reads;
			}
		}

		///<summary>Each database takes the next part as soon as it is done with one. What they found is put together in the order of a run that has one database.</summary>
		private void RunBeside(ConcurrentQueue<ReadPart> queue) {
			List<ReadRun> listReadRuns=new List<ReadRun>();
			try {
				Task taskSelf=Task.Factory.StartNew(() => RunReads(queue),TaskCreationOptions.LongRunning);
				Task[] arrayTasks=Beside.Select(x => Task.Factory.StartNew(() => {
					ReadRun readRun=new ReadRun(x.address,_isRouted,_folderAllowed,_pathKnown,x.pathSettings) { Limit=Limit,IsMeasured=IsMeasured,Pairs=Pairs };
					lock(listReadRuns) {
						listReadRuns.Add(readRun);
					}
					readRun.RunReads(queue);
				},TaskCreationOptions.LongRunning)).Append(taskSelf).ToArray();
				Task.WaitAll(arrayTasks);
				listReadRuns.ForEach(Add);
			}
			finally {
				listReadRuns.ForEach(x => x.Dispose());
			}
		}

		private void Add(ReadRun readRun) {
			CountCompared+=readRun.CountCompared;
			CountDifferences+=readRun.CountDifferences;
			CountKnown+=readRun.CountKnown;
			_isAllReached&=readRun._isAllReached;
			_listProblems.AddRange(readRun._listProblems);
			_hashSetAsked.UnionWith(readRun._hashSetAsked);
			_hashSetWithRows.UnionWith(readRun._hashSetWithRows);
			_hashSetWithCases.UnionWith(readRun._hashSetWithCases);
			readRun._dictLines.ToList().ForEach(x => _dictLines.Add(x.Key,x.Value));
			readRun._dictTimes.ToList().ForEach(x => _dictTimes.Add(x.Key,x.Value));
			readRun.Times.ToList().ForEach(x => Times.Add(x.Key,x.Value));
			readRun.Largest.ToList().ForEach(x => Largest.Add(x.Key,x.Value));
			foreach((AllowedList mine,AllowedList others) in new[] { (_allowedList,readRun._allowedList),(_knownFaults,readRun._knownFaults) }) {//read from the same files
				for(int i=0;i<mine.Entries.Count;i++) {
					mine.Entries[i].HasHappened|=others.Entries[i].HasHappened;
				}
			}
		}

		private void RunReads(ConcurrentQueue<ReadPart> queue) {
			string userNow="";
			while(queue.TryDequeue(out ReadPart? readPart)) {
				if(readPart.User!=userNow) {
					_sideProcess.Call(SideHost.READS_SIGN_IN,readPart.User);
					userNow=readPart.User;
				}
				foreach((ReadTrial readTrial,int place) in readPart.Reads) {
					ReadAnswer? readAnswer=DateTime.Now>Limit ? null : Compare(readTrial,readPart.User,(readPart.IndexUser,place));
					if(readAnswer==null) {
						_isAllReached=false;
						_listProblems.Add("NOT REACHED within the time: "+readTrial.Name+" as "+readPart.User);
						continue;
					}
					if(readAnswer.CountRequests>0) {
						_hashSetAsked.Add(readTrial.Name);
					}
					if(readAnswer.CountRows>0) {
						_hashSetWithRows.Add(readTrial.Name);
					}
					if(readAnswer.CountCases>0) {
						_hashSetWithCases.Add(readTrial.Name);
					}
					if(readPart.IndexUser==0) {
						Largest[readTrial.Name]=readAnswer.IndexLargest;
					}
				}
				if(readPart.IndexUser==0 && IsMeasured) {//as the first user, who may do the most
					readPart.Reads.Where(x => _hashSetWithCases.Contains(x.readTrial.Name)).ToList().ForEach(x => _isAllReached&=Measure(x.readTrial,Largest[x.readTrial.Name],x.place));
				}
			}
		}

		///<summary>Null when the time was over before all its cases were asked for.</summary>
		private ReadAnswer? Compare(ReadTrial readTrial,string user,(int user,int read) place) {
			try {
				return CompareAll(readTrial,user,place);
			}
			catch(InvalidOperationException ex) {//the harness's own fault, or the read's row: the others go on
				_listProblems.Add("BROKE "+readTrial.Name+" as "+user+": "+ex.Message.ReplaceLineEndings(" "));
				return new ReadAnswer { CountCases=1,CountRequests=1,CountRows=1 };
			}
		}

		private ReadAnswer? CompareAll(ReadTrial readTrial,string user,(int user,int read) place) {
			ReadAnswer readAnswerAll=new ReadAnswer();
			do {
				if(DateTime.Now>Limit) {
					return null;
				}
				ReadAnswer readAnswer=JsonSerializer.Deserialize<ReadAnswer>(_sideProcess.Call(SideHost.READS_COMPARE,readTrial.Name,readAnswerAll.CountCompared.ToString(CultureInfo.InvariantCulture),
					COUNT_CASES_OF_A_CALL.ToString(CultureInfo.InvariantCulture),_folderAllowed,_pathKnown))!;
				readAnswerAll.CountCases=readAnswer.CountCases;
				readAnswerAll.CountCompared+=readAnswer.CountCompared;
				readAnswerAll.CountRows+=readAnswer.CountRows;
				readAnswerAll.CountDifferences+=readAnswer.CountDifferences;
				readAnswerAll.CountKnown+=readAnswer.CountKnown;
				readAnswerAll.CountRequests+=readAnswer.CountRequests;
				readAnswerAll.CountRefused+=readAnswer.CountRefused;
				readAnswerAll.Differences.AddRange(readAnswer.Differences);
				readAnswerAll.LeftOut.UnionWith(readAnswer.LeftOut);
				readAnswerAll.Rounded.UnionWith(readAnswer.Rounded);
				readAnswerAll.SortedAlike.UnionWith(readAnswer.SortedAlike);
				if(readAnswer.RowsLargest>readAnswerAll.RowsLargest) {
					readAnswerAll.RowsLargest=readAnswer.RowsLargest;
					readAnswerAll.IndexLargest=readAnswer.IndexLargest;
				}
				foreach(int index in readAnswer.AllowedSeen) {
					_allowedList.Entries[index].HasHappened=true;
				}
				foreach(int index in readAnswer.KnownSeen) {
					_knownFaults.Entries[index].HasHappened=true;
				}
				if(readAnswer.CountCompared==0) {
					break;
				}
			} while(readAnswerAll.CountCompared<readAnswerAll.CountCases);
			CountCompared+=readAnswerAll.CountCompared;
			CountDifferences+=readAnswerAll.CountDifferences;
			CountKnown+=readAnswerAll.CountKnown;
			_dictLines.Add(place,readTrial.Name+" as "+user+": "+(readAnswerAll.CountDifferences==0 ? "the same" : "DIFFERENT, "+readAnswerAll.CountDifferences)+" ["+readAnswerAll.CountCompared+" cases, "
				+readAnswerAll.CountRows+" rows, "+readAnswerAll.CountRequests+" requests"+(readAnswerAll.CountRefused==0 ? "" : ", "+readAnswerAll.CountRefused+" refused as they must be")+"]"
				+(readAnswerAll.LeftOut.Count==0 ? "" : "\r\n    left out by the specification: "+string.Join(", ",readAnswerAll.LeftOut))
				+(readAnswerAll.Rounded.Count==0 ? "" : "\r\n    more than two decimals in the database, rounded to the cent by the API: "+string.Join(", ",readAnswerAll.Rounded))
				+(readAnswerAll.SortedAlike.Count==0 ? "" : "\r\n    rows that are sorted alike came in another order: "+string.Join(", ",readAnswerAll.SortedAlike))
				+string.Concat(readAnswerAll.Differences.Select(x => "\r\n    "+x.ReplaceLineEndings(" "))));
			return readAnswerAll;
		}

		///<summary>False when the time was over.</summary>
		private bool Measure(ReadTrial readTrial,int index,int place) {
			if(DateTime.Now>Limit) {
				_listProblems.Add("NOT REACHED within the time: the times of "+readTrial.Name);
				return false;
			}
			ReadTime readTime;
			try {
				readTime=JsonSerializer.Deserialize<ReadTime>(_sideProcess.Call(SideHost.READS_MEASURE,readTrial.Name,index.ToString(CultureInfo.InvariantCulture),Pairs.ToString(CultureInfo.InvariantCulture)))!;
			}
			catch(InvalidOperationException ex) {//what it runs into is a difference already, in its own line
				_dictTimes.Add(place,readTrial.Name+"\tnot measured: "+ex.Message.Split('\n')[0].Trim());
				return true;
			}
			Times[readTrial.Name]=readTime;
			_dictTimes.Add(place,GetTimeLine(readTrial.Name,readTime));
			return true;
		}

		///<summary>A line of the table of times. Slower is said, and nothing else follows from it.</summary>
		public static string GetTimeLine(string name,ReadTime readTime) {
			static string Tell(double ms) => ms.ToString("0.0",CultureInfo.InvariantCulture);
			string line=string.Join("\t",name,readTime.Case,readTime.DirectCommands,readTime.RoutedCalls+(readTime.RoutedCommands==0 ? "" : " and "+readTime.RoutedCommands+" to the database"),
				Tell(readTime.RoutedBytes/1024.0)+" ("+Tell(readTime.RoutedBytesRead/1024.0)+")",Tell(readTime.ServerMs)+" ("+Tell(readTime.CallerMs)+", "+Tell(readTime.WaitMs)+", "+Tell(readTime.DbMs)+" for "
					+readTime.Statements+")",Tell(Math.Max(0,readTime.RoutedMs-readTime.ServerMs)),Tell(readTime.DirectMsSlowest)+" / "+Tell(readTime.RoutedMsSlowest));
			List<string> listSlower=new List<string>();
			foreach(double roundTrip in new[] { 0,0.3,3,10 }) {
				(double direct,double routed)=readTime.WithRoundTrip(roundTrip);
				line+="\t"+Tell(direct)+" / "+Tell(routed);
				if(routed>direct) {
					listSlower.Add(roundTrip.ToString(CultureInfo.InvariantCulture));
				}
			}
			return line+"\t"+(listSlower.Count==0 ? "" : "slower than the direct read with "+string.Join(", ",listSlower)+" ms")+"\t"+readTime.Slowest;
		}

		public override string ToString() {
			return string.Join("\r\n",new[] { "API trial, Reads, "+(_isRouted ? "through the API" : "direct against direct")+(UserAsked=="" ? "" : ", as "+UserAsked)+(IsWithoutClinics ? ", without clinics" : "")+": "+(IsGood ? "GOOD" : "NOT GOOD"),
				"  Reads with a case compared: "+CountCompared+" cases of "+_dictLines.Values.Select(x => x.Split(" as ")[0]).Distinct().Count()+" reads, "+CountDifferences+" differences that nothing explains"
					+(CountKnown==0 ? "" : ", "+CountKnown+" of them known faults of this build") }
				.Concat(_listEmpty.Count==0 ? Array.Empty<string>() : new[] { "  Without a row for any user, so only the columns were compared, "+_listEmpty.Count+": "+string.Join(", ",_listEmpty) })
				.Concat(_listProblems.Select(x => "  PROBLEM "+x)).Concat(_dictLines.Values.Select(x => "  "+x))
				.Concat(_dictTimes.Count==0 ? Array.Empty<string>() : new[] { "","Times, direct / through the API in ms, medians of "+(Pairs-1)+" pairs in changing order after one that is left out. Only the first is measured; "
					+"the others add the round trip once for each question and each call. A report, not a fault.",
					"read\tcase\tquestions, direct\tcalls\tKB of the answers (unpacked)\tservice in ms (caller, wait, db for so many statements)\tnetwork and program\tthe slowest\tas measured\t+0.3 ms\t+3 ms\t+10 ms\t\tthe slowest call" }).Concat(_dictTimes.Values));
		}

		public string Write() {
			string path=Path.Combine(TrialResult.GetFolder(),"Reads"+(_isRouted ? "-routed" : "")+(UserAsked=="" ? "" : "-"+UserAsked)+(IsWithoutClinics ? "-noclinics" : "")+".txt");
			File.WriteAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+ToString()+"\r\n");
			return path;
		}
	}
}
