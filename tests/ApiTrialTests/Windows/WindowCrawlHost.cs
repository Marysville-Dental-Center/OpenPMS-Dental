// The process of the complete run (docs/specs/complete-run.md): the program with its main window, every area on, and the crawl beside it. Started by WindowRun through TestProbeHost.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using WindowChecksTests.InProc;

namespace ApiTrialTests.Windows {
	public sealed class WindowCrawlOrder {
		///<summary>Not told without a database.</summary>
		public TrialDatabaseAddress Database { get; set; }=new TrialDatabaseAddress();
		///<summary>As the release without a database: signed in with the made-up Windows account of NoDirectory, and no connection to a database at all.</summary>
		public bool IsWithoutDatabase { get; set; }
		///<summary>The kit's settings file; "" for the program with its database alone, to try the run itself.</summary>
		public string PathSettings { get; set; }="";
		public string UserName { get; set; }="";
		public string Password { get; set; }="";
		public long PatNum { get; set; }
		///<summary>An appointment of theirs, and its day. 0 for none.</summary>
		public long AptNum { get; set; }
		///<summary>Null for a run that goes through the program by itself.</summary>
		public DirectOrder? Direct { get; set; }
		public long ApptViewNum { get; set; }
		public DateTime AptDate { get; set; }
		public string PathNotPressed { get; set; }="";
		public string PathEveryRow { get; set; }="";
		public string PathTyped { get; set; }="";
		public string PathEverySave { get; set; }="";
		///<summary>The journal is here.</summary>
		public string Folder { get; set; }="";
		public string Words { get; set; }="";
		public DateTime Limit { get; set; }
		///<summary>The clicks of ClickRun instead of every window. Null: every window.</summary>
		public ClickKeys? Clicks { get; set; }
		///<summary>With Clicks: the start alone.</summary>
		public bool IsStartOnly { get; set; }
		///<summary>With Clicks: so often each is done after the first time.</summary>
		public int Rounds { get; set; }=ClickRun.ROUNDS;
	}

	public static class WindowCrawlHost {
		public const string START="Start";
		public const string RUN="Run";
		public const string ANSWER_DONE="done";
		public const string ANSWER_TIME="time";
		///<summary>What was wrong follows.</summary>
		public const string ANSWER_LOST="lost: ";
		private const int SECONDS_START=240;
		private static readonly ProgramDriver _programDriver=new ProgramDriver();
		private static WindowCrawlOrder _windowCrawlOrder=new WindowCrawlOrder();
		private static RequestRecorder? _requestRecorder;

		public static string Handle(string command,string[] args) {
			switch(command) {
				case START:
					_windowCrawlOrder=JsonSerializer.Deserialize<WindowCrawlOrder>(args[0])!;
					return Start();
				case RUN:
					return Run();
				default:
					throw new ArgumentException("Unknown command "+command);
			}
		}

		#region Without a database
		private static DatabaseGuard.Scope? _databaseGuard;
		private static ActivityListener? _activityListener;
		private static int _countRefusalsTold;
		private static readonly List<string> _listOpened=new List<string>();

		///<summary>NoDatabaseWatch sees a question when it is carried out on a connection. Here none is ever opened, so the guard refuses before that, and keeps who asked even when the program hides the
		///exception. What opens a connection past DataConnection is told by the driver.</summary>
		private static void RefuseDatabase() {
			_databaseGuard=DatabaseGuard.On();
			_activityListener=new ActivityListener {
				ShouldListenTo=x => x.Name=="MySqlConnector",
				Sample=(ref ActivityCreationOptions<ActivityContext> x) => ActivitySamplingResult.AllData,
				ActivityStarted=x => {
					if(x.OperationName!="Open") {
						return;
					}
					string way=string.Join(" < ",new StackTrace(false).GetFrames().Select(y => y.GetMethod()).Where(y => (y?.DeclaringType?.Namespace??"").StartsWith("OpenPmsDental",StringComparison.Ordinal))
						.Take(4).Select(y => y!.DeclaringType!.Name+"."+y.Name));
					lock(_listOpened) {
						_listOpened.Add("a connection of its own: "+way);
					}
				},
			};
			ActivitySource.AddActivityListener(_activityListener);
		}

		///<summary>One question on purpose: "" when it was refused and noted, else why the run would prove nothing.</summary>
		private static string CheckRefusal() {
			int count=_databaseGuard!.Refusals.Length;
			try {
				MiscData.GetMySqlVersion();
			}
			catch(DatabaseGuardException) {
			}
			string[] arrayRefusals=_databaseGuard.Refusals;
			int index=Array.FindIndex(arrayRefusals,count,x => x.Contains(nameof(MiscData)+"."+nameof(MiscData.GetMySqlVersion),StringComparison.Ordinal));
			if(index<0) {
				return "a question to the database was not refused, so this run would prove nothing";
			}
			_indexOfCheck=index;
			return "";
		}

		private static int _indexOfCheck=-1;

		///<summary>Who asked a database since the last time. Empty in a run with one: there NoDatabaseWatch tells.</summary>
		internal static List<string> TakeDatabaseQuestions() {
			if(_databaseGuard==null) {
				return new List<string>();
			}
			string[] arrayRefusals=_databaseGuard.Refusals;
			List<string> listQuestions=arrayRefusals.Select((x,i) => i==_indexOfCheck ? "" : Regex.Match(x,@" by (.+)\.$").Groups[1].Value).Skip(_countRefusalsTold).Where(x => x!="").ToList();
			_countRefusalsTold=arrayRefusals.Length;
			lock(_listOpened) {
				listQuestions.AddRange(_listOpened);
				_listOpened.Clear();
			}
			return listQuestions.Distinct().ToList();
		}
		#endregion Without a database

		///<summary>"", or why the program did not start.</summary>
		private static string Start() {
			if(_windowCrawlOrder.IsWithoutDatabase) {
				RefuseDatabase();
			}
			else {
				TrialGuard.CheckDatabase(_windowCrawlOrder.Database);
			}
			OwnDesktop.LeaveComputerAlone();
			OwnDesktop.Enter();
			TrialCulture.Set();
			DomainLogin.Directory=new NoDirectory(_windowCrawlOrder.IsWithoutDatabase ? _windowCrawlOrder.Password : "");
			if(_windowCrawlOrder.IsWithoutDatabase) {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
				StartWithoutDatabase.FuncIsOnOverride=() => true;
				_programDriver.FuncAnswerStartWindow=SignIn;
			}
			_programDriver.PatchProcessIdentity(Path.Combine(AppContext.BaseDirectory,"OpenPmsDental.exe"));
			if(_windowCrawlOrder.PathSettings!="") {
				_requestRecorder=RoutedConnection.Connect(TrialSettings.ReadFile(_windowCrawlOrder.PathSettings),(ApiArea[])Enum.GetValues(typeof(ApiArea)));
				ApiRouting.FuncIsReadRoutedOverride=x => true;
			}
			else {//its database alone, without a service, whatever the release saves and reads through one
				ApiRouting.FuncIsRoutedOverride=x => false;
				ApiRouting.FuncIsReadRoutedOverride=x => false;
			}
			InProcChecks.PatNumStart=_windowCrawlOrder.PatNum;
			Clickables.AptNum=_windowCrawlOrder.AptNum;
			Clickables.ApptViewNum=_windowCrawlOrder.ApptViewNum;
			Clickables.AptDate=_windowCrawlOrder.AptDate;
			Clickables.EveryRow=Tsv.Read(_windowCrawlOrder.PathEveryRow,2).Select(x => (new Regex("^(?:"+x[0]+")$"),new Regex("^(?:"+x[1]+")$"))).ToList();
			Clickables.Typed=Tsv.Read(_windowCrawlOrder.PathTyped,3).Select(x => (x[0],x[1],x[2])).ToList();
			Clickables.EverySave=Tsv.Read(_windowCrawlOrder.PathEverySave,1).Select(x => x[0]).ToHashSet(StringComparer.Ordinal);
			_programDriver.ActionStartThread=action => OwnDesktop.StartThread(() => {
				TrialCulture.Set();
				action();
			});
			TrialDatabaseAddress database=_windowCrawlOrder.Database;
			List<string> listArgs=new List<string> { "PatNum="+_windowCrawlOrder.PatNum.ToString(CultureInfo.InvariantCulture) };
			if(!_windowCrawlOrder.IsWithoutDatabase) {
				listArgs.AddRange(new[] { "ServerName="+database.Host+":"+database.Port.ToString(CultureInfo.InvariantCulture),"DatabaseName="+database.Name,"MySqlUser="+database.User,
				"MySqlPassword="+database.Password,"UserName="+_windowCrawlOrder.UserName,"OdPassword="+_windowCrawlOrder.Password });
			}
			if(_requestRecorder!=null && _windowCrawlOrder.Clicks!=null) {
				TellAddress(TrialSettings.ReadFile(_windowCrawlOrder.PathSettings).Address);
				_requestRecorder.IsTimesOnly=true;//it adds nothing to the time then
				_requestRecorder.Clear();
			}
			_timestampStart=Stopwatch.GetTimestamp();
			string problem=_programDriver.Start(listArgs.ToArray(),SECONDS_START);
			_timestampShown=Stopwatch.GetTimestamp();
			if(problem=="" && _windowCrawlOrder.IsWithoutDatabase) {
				problem=CheckRefusal();
			}
			return problem=="" ? "" : problem+string.Concat(_programDriver.GetExceptionsFrom(0).Select(x => " | "+x))
				+string.Concat((_requestRecorder?.GetRequests()??new List<string>()).Where(x => !x.Contains(" 200 ")).Take(10).Select(x => " | "+x));
		}

		///<summary>The program keeps a copy of its lists on the computer only when it knows the service by its address, as at an office; here the address stands in no file. WindowRun takes the copy away.</summary>
		private static void TellAddress(ApiAddress apiAddress) {
			void Set(string field,object value) {
				(typeof(ApiConnection).GetField(field,System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)??throw new MissingFieldException(nameof(ApiConnection),field)).SetValue(null,value);
			}
			Set("_apiAddress",apiAddress);
			Set("_isAddressRead",true);
		}

		private static long _timestampStart;
		private static long _timestampShown;
		private static bool _isSignedIn;

		///<summary>In the log-on window: the user is chosen where names are listed, else the account typed.</summary>
		private static bool SignIn(IntPtr hwnd) {
			if(!(Control.FromHandle(hwnd) is OpenPmsDental.FormLogOn formLogOn)) {
				return false;
			}
			if(_isSignedIn) {
				return true;
			}
			_isSignedIn=true;
			formLogOn.BeginInvoke(() => {
				OpenPmsDental.UI.ListBox listUser=(OpenPmsDental.UI.ListBox)Ui.GetField(formLogOn,"listUser");
				int index=listUser.Visible ? listUser.Items.GetAll<string>().FindIndex(x => string.Equals(x?.Trim(),_windowCrawlOrder.UserName,StringComparison.OrdinalIgnoreCase)) : -1;
				if(index>=0) {
					listUser.SetSelected(index,true);
				}
				else {
					((TextBox)Ui.GetField(formLogOn,"textUser")).Text=NoDirectory.ACCOUNT;
				}
				((TextBox)Ui.GetField(formLogOn,"textPassword")).Text=_windowCrawlOrder.Password;
				Ui.Call(formLogOn,"butOK_Click",formLogOn,EventArgs.Empty);
			});
			return true;
		}

		private static string Run() {
			CrawlJournal crawlJournal=new CrawlJournal(_windowCrawlOrder.Folder);
			CrawlLine crawlLine=new CrawlLine { Kind=CrawlLineKind.Process,Text=Environment.ProcessId.ToString(CultureInfo.InvariantCulture),Exceptions=_programDriver.GetExceptionsFrom(0),
				Requests=_requestRecorder?.GetRequests()??new List<string>(),Database=TakeDatabaseQuestions() };
			crawlJournal.Add(crawlLine);
			try {
				WindowCrawl windowCrawl=new WindowCrawl(_programDriver.UiCur,crawlJournal,_requestRecorder,NotPressed.ReadFile(_windowCrawlOrder.PathNotPressed),_windowCrawlOrder.Words,_windowCrawlOrder.Limit,
					_windowCrawlOrder.PatNum,_windowCrawlOrder.Folder);
				if(_windowCrawlOrder.Direct!=null) {
					return windowCrawl.RunDirect(_programDriver.UiCur.Invoke(() => DirectOpen.Find(_windowCrawlOrder.Direct,_windowCrawlOrder.PatNum),60000)) ? ANSWER_DONE : ANSWER_TIME;
				}
				if(_windowCrawlOrder.Clicks==null) {
					return windowCrawl.Run() ? ANSWER_DONE : ANSWER_TIME;
				}
				ClickRun clickRun=new ClickRun(_programDriver.UiCur,windowCrawl,_requestRecorder??throw new InvalidOperationException("The clicks need the kit's service."),_windowCrawlOrder.Clicks,
					_windowCrawlOrder.Folder,_windowCrawlOrder.Limit) { Rounds=_windowCrawlOrder.Rounds };
				clickRun.NoteStart(_timestampStart,_timestampShown);
				if(_windowCrawlOrder.IsStartOnly) {
					if(!System.IO.File.Exists(Path.Combine(_windowCrawlOrder.Folder,"Lists.tsv"))) {
						clickRun.MeasureLists();
					}
					return ANSWER_DONE;
				}
				return clickRun.Run() ? ANSWER_DONE : ANSWER_TIME;
			}
			catch(WindowLostException ex) {
				return ANSWER_LOST+ex.Message;
			}
		}
	}
}
