// READS-G10: runs the reads as each user and writes what came of it. The reading itself is in the process of a side (ReadsHost).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Reads {
	public sealed class ReadRun:IDisposable {
		///<summary>As the harness has them (TrialUser): every right, a front desk, no right, one clinic. A limit of days is for changes.</summary>
		public static readonly string[] Users=new[] { TrialUser.Administrator,TrialUser.FrontDesk,TrialUser.NoPermission,TrialUser.OneClinic };
		///<summary>One call to the side's process has a limit of three minutes.</summary>
		private const int COUNT_CASES_OF_A_CALL=10;
		private readonly SideProcess _sideProcess;
		private readonly bool _isRouted;
		private readonly string _folderAllowed;
		private readonly AllowedList _allowedList;
		private readonly string _pathKnown;
		private readonly AllowedList _knownFaults;
		private readonly List<string> _listProblems=new List<string>();
		private readonly List<string> _listLines=new List<string>();
		private readonly List<string> _listTimes=new List<string>();
		private readonly List<string> _listEmpty=new List<string>();
		public DateTime Limit { get; set; }=DateTime.MaxValue;
		///<summary>Only the reads with these words in their names, separated by ";;"; "": all.</summary>
		public string Words { get; set; }="";
		///<summary>"": all of them.</summary>
		public string UserAsked { get; set; }="";
		public bool IsMeasured { get; set; }=true;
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

		///<param name="isRouted">Through the service that TrialSettings.VARIABLE_FILE names; false: the program's own way twice.</param>
		///<param name="folderAllowed">Allowed/Reads, or "" for none.</param>
		///<param name="pathKnown">KnownFaults/Reads/(build).tsv, or "".</param>
		public ReadRun(TrialDatabaseAddress trialDatabaseAddress,bool isRouted,string folderAllowed,string pathKnown="") {
			_pathKnown=pathKnown;
			_knownFaults=AllowedList.ReadIfThere(pathKnown);
			_isRouted=isRouted;
			_folderAllowed=folderAllowed;
			_allowedList=AllowedList.ReadFolder(folderAllowed);
			_sideProcess=new SideProcess(trialDatabaseAddress,isRouted ? string.Join(",",Enum.GetNames(typeof(ApiArea))) : "");
		}

		public void Dispose() {
			_sideProcess.Dispose();
		}

		///<summary>As the administrator, in a process of its own: the lists in memory while the event stream runs.</summary>
		public static FollowAnswer Follow(TrialDatabaseAddress trialDatabaseAddress) {
			using SideProcess sideProcess=new SideProcess(trialDatabaseAddress,string.Join(",",Enum.GetNames(typeof(ApiArea))));
			sideProcess.Call(SideHost.READS_SIGN_IN,TrialUser.Administrator);
			return JsonSerializer.Deserialize<FollowAnswer>(sideProcess.Call(SideHost.READS_FOLLOW))!;
		}

		///<summary>The smallest question, a patient and a day.</summary>
		public static readonly string[] NamesOfParts=new[] { "UserodApptViews.GetOneForUserAndClinic","Family, a patient as the module shows them","Schedule, the day as the module shows it" };

		///<summary>As the administrator: where the time of these reads (NamesOfParts) goes (CallParts), each in a process of its own, so that its first call is a first one. What the reads answer is not judged here.</summary>
		public static string RunParts(TrialDatabaseAddress trialDatabaseAddress,string[] arrayNames) {
			Dictionary<string,int> dictLargest;
			using(ReadRun readRun=new ReadRun(trialDatabaseAddress,isRouted:true,"") { Words=string.Join(";;",arrayNames),UserAsked=TrialUser.Administrator,IsMeasured=false }) {
				readRun.Run();
				dictLargest=readRun.Largest;
			}
			List<string> listTexts=new List<string>();
			foreach(string name in new[] { "" }.Concat(arrayNames)) {
				using SideProcess sideProcess=new SideProcess(trialDatabaseAddress,string.Join(",",Enum.GetNames(typeof(ApiArea))));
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
			HashSet<string> hashSetNotServed=new HashSet<string>(JsonSerializer.Deserialize<List<string>>(_sideProcess.Call(SideHost.READS_NOT_SERVED))!,StringComparer.Ordinal);
			List<ReadTrial> listReadTrials=ReadLists.All.Where(x => Words=="" || Words.Split(";;").Any(y => x.Name.Contains(y,StringComparison.OrdinalIgnoreCase))).ToList();
			foreach(ReadTrial readTrial in listReadTrials.Where(x => x.Operations.Any(y => hashSetNotServed.Contains(y.OperationId))).ToList()) {
				_listProblems.Add("NOT SERVED "+readTrial.Name+": the service does not list "+string.Join(", ",readTrial.Operations.Select(x => x.OperationId).Where(hashSetNotServed.Contains)));
				listReadTrials.Remove(readTrial);
			}
			HashSet<string> hashSetAsked=new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> hashSetWithRows=new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> hashSetWithCases=new HashSet<string>(StringComparer.Ordinal);
			string[] arrayUsers=UserAsked=="" ? Users : new[] { UserAsked };
			bool isAllReached=true;
			for(int i=0;i<arrayUsers.Length;i++) {
				_sideProcess.Call(SideHost.READS_SIGN_IN,arrayUsers[i]);
				foreach(ReadTrial readTrial in listReadTrials) {
					ReadAnswer? readAnswer=DateTime.Now>Limit ? null : Compare(readTrial,arrayUsers[i]);
					if(readAnswer==null) {
						isAllReached=false;
						_listProblems.Add("NOT REACHED within the time: "+readTrial.Name+" as "+arrayUsers[i]);
						continue;
					}
					if(readAnswer.CountRequests>0) {
						hashSetAsked.Add(readTrial.Name);
					}
					if(readAnswer.CountRows>0) {
						hashSetWithRows.Add(readTrial.Name);
					}
					if(readAnswer.CountCases>0) {
						hashSetWithCases.Add(readTrial.Name);
					}
					if(i==0) {
						Largest[readTrial.Name]=readAnswer.IndexLargest;
					}
				}
				if(i==0 && IsMeasured) {//as the first user, who may do the most
					listReadTrials.Where(x => hashSetWithCases.Contains(x.Name)).ToList().ForEach(x => isAllReached&=Measure(x,Largest[x.Name]));
				}
			}
			foreach(ReadTrial readTrial in listReadTrials) {
				if(!hashSetWithCases.Contains(readTrial.Name)) {
					_listProblems.Add("NO ARGUMENTS "+readTrial.Name+": the data have nothing to ask it for, so nothing was compared.");
				}
				else if(_isRouted && !hashSetAsked.Contains(readTrial.Name)) {
					_listProblems.Add("NOT ROUTED "+readTrial.Name+": the service was not asked. Both ways were the program itself, so it says nothing about the API.");
				}
				else if(!hashSetWithRows.Contains(readTrial.Name)) {
					_listEmpty.Add(readTrial.Name);
				}
			}
			if(isAllReached && UserAsked=="") {//with one user alone a difference of the others does not happen
				HashSet<string> hashSetRun=new HashSet<string>(listReadTrials.Select(x => x.Name),StringComparer.Ordinal);
				_listProblems.AddRange(_allowedList.GetNotSeen(hashSetRun,isPart:Words!="").Where(x => _isRouted).Select(x => "Allowed and did not happen, take it off the list: "+x));
				_listProblems.AddRange(_knownFaults.GetNotSeen(hashSetRun,isPart:Words!="").Where(x => _isRouted).Select(x => "A known fault that is gone, take it off KnownFaults/Reads: "+x));
			}
		}

		///<summary>Null when the time was over before all its cases were asked for.</summary>
		private ReadAnswer? Compare(ReadTrial readTrial,string user) {
			try {
				return CompareAll(readTrial,user);
			}
			catch(InvalidOperationException ex) {//the harness's own fault, or the read's row: the others go on
				_listProblems.Add("BROKE "+readTrial.Name+" as "+user+": "+ex.Message.ReplaceLineEndings(" "));
				return new ReadAnswer { CountCases=1,CountRequests=1,CountRows=1 };
			}
		}

		private ReadAnswer? CompareAll(ReadTrial readTrial,string user) {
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
			_listLines.Add(readTrial.Name+" as "+user+": "+(readAnswerAll.CountDifferences==0 ? "the same" : "DIFFERENT, "+readAnswerAll.CountDifferences)+" ["+readAnswerAll.CountCompared+" cases, "
				+readAnswerAll.CountRows+" rows, "+readAnswerAll.CountRequests+" requests"+(readAnswerAll.CountRefused==0 ? "" : ", "+readAnswerAll.CountRefused+" refused as they must be")+"]"
				+(readAnswerAll.LeftOut.Count==0 ? "" : "\r\n    left out by the specification: "+string.Join(", ",readAnswerAll.LeftOut))
				+(readAnswerAll.SortedAlike.Count==0 ? "" : "\r\n    rows that are sorted alike came in another order: "+string.Join(", ",readAnswerAll.SortedAlike))
				+string.Concat(readAnswerAll.Differences.Select(x => "\r\n    "+x.ReplaceLineEndings(" "))));
			return readAnswerAll;
		}

		///<summary>False when the time was over.</summary>
		private bool Measure(ReadTrial readTrial,int index) {
			if(DateTime.Now>Limit) {
				_listProblems.Add("NOT REACHED within the time: the times of "+readTrial.Name);
				return false;
			}
			ReadTime readTime;
			try {
				readTime=JsonSerializer.Deserialize<ReadTime>(_sideProcess.Call(SideHost.READS_MEASURE,readTrial.Name,index.ToString(CultureInfo.InvariantCulture),Pairs.ToString(CultureInfo.InvariantCulture)))!;
			}
			catch(InvalidOperationException ex) {//what it runs into is a difference already, in its own line
				_listTimes.Add(readTrial.Name+"\tnot measured: "+ex.Message.Split('\n')[0].Trim());
				return true;
			}
			Times[readTrial.Name]=readTime;
			_listTimes.Add(GetTimeLine(readTrial.Name,readTime));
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
			return string.Join("\r\n",new[] { "API trial, Reads, "+(_isRouted ? "through the API" : "direct against direct")+(UserAsked=="" ? "" : ", as "+UserAsked)+": "+(IsGood ? "GOOD" : "NOT GOOD"),
				"  Reads with a case compared: "+CountCompared+" cases of "+_listLines.Select(x => x.Split(" as ")[0]).Distinct().Count()+" reads, "+CountDifferences+" differences that nothing explains"
					+(CountKnown==0 ? "" : ", "+CountKnown+" of them known faults of this build") }
				.Concat(_listEmpty.Count==0 ? Array.Empty<string>() : new[] { "  Without a row for any user, so only the columns were compared, "+_listEmpty.Count+": "+string.Join(", ",_listEmpty) })
				.Concat(_listProblems.Select(x => "  PROBLEM "+x)).Concat(_listLines.Select(x => "  "+x))
				.Concat(_listTimes.Count==0 ? Array.Empty<string>() : new[] { "","Times, direct / through the API in ms, medians of "+(Pairs-1)+" pairs in changing order after one that is left out. Only the first is measured; "
					+"the others add the round trip once for each question and each call. A report, not a fault.",
					"read\tcase\tquestions, direct\tcalls\tKB of the answers (unpacked)\tservice in ms (caller, wait, db for so many statements)\tnetwork and program\tthe slowest\tas measured\t+0.3 ms\t+3 ms\t+10 ms\t\tthe slowest call" }).Concat(_listTimes));
		}

		public string Write() {
			string path=Path.Combine(TrialResult.GetFolder(),"Reads"+(_isRouted ? "-routed" : "")+(UserAsked=="" ? "" : "-"+UserAsked)+".txt");
			File.WriteAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+ToString()+"\r\n");
			return path;
		}
	}
}
