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
		public long ApptViewNum { get; set; }
		public DateTime AptDate { get; set; }
		public string PathNotPressed { get; set; }="";
		public string PathEveryRow { get; set; }="";
		///<summary>The journal is here.</summary>
		public string Folder { get; set; }="";
		public string Words { get; set; }="";
		public DateTime Limit { get; set; }
		///<summary>The clicks of ClickRun instead of every window. Null: every window.</summary>
		public ClickKeys? Clicks { get; set; }
		///<summary>With Clicks: the start alone.</summary>
		public bool IsStartOnly { get; set; }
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

		///<summary>"", or why the program did not start.</summary>
		private static string Start() {
			if(!_windowCrawlOrder.IsWithoutDatabase) {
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
			InProcChecks.PatNumStart=_windowCrawlOrder.PatNum;
			Clickables.AptNum=_windowCrawlOrder.AptNum;
			Clickables.ApptViewNum=_windowCrawlOrder.ApptViewNum;
			Clickables.AptDate=_windowCrawlOrder.AptDate;
			Clickables.EveryRow=Tsv.Read(_windowCrawlOrder.PathEveryRow,2).Select(x => (new Regex("^(?:"+x[0]+")$"),new Regex("^(?:"+x[1]+")$"))).ToList();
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
				_requestRecorder.IsTimesOnly=true;//it adds nothing to the time then
				_requestRecorder.Clear();
			}
			_timestampStart=Stopwatch.GetTimestamp();
			string problem=_programDriver.Start(listArgs.ToArray(),SECONDS_START);
			_timestampShown=Stopwatch.GetTimestamp();
			return problem=="" ? "" : problem+string.Concat(_programDriver.GetExceptionsFrom(0).Select(x => " | "+x))
				+string.Concat((_requestRecorder?.GetRequests()??new List<string>()).Where(x => !x.Contains(" 200 ")).Take(10).Select(x => " | "+x));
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
				Requests=_requestRecorder?.GetRequests()??new List<string>() };
			crawlJournal.Add(crawlLine);
			try {
				WindowCrawl windowCrawl=new WindowCrawl(_programDriver.UiCur,crawlJournal,_requestRecorder,NotPressed.ReadFile(_windowCrawlOrder.PathNotPressed),_windowCrawlOrder.Words,_windowCrawlOrder.Limit,
					_windowCrawlOrder.PatNum);
				if(_windowCrawlOrder.Clicks==null) {
					return windowCrawl.Run() ? ANSWER_DONE : ANSWER_TIME;
				}
				ClickRun clickRun=new ClickRun(_programDriver.UiCur,windowCrawl,_requestRecorder??throw new InvalidOperationException("The clicks need the kit's service."),_windowCrawlOrder.Clicks,
					_windowCrawlOrder.Folder,_windowCrawlOrder.Limit);
				clickRun.NoteStart(_timestampStart,_timestampShown);
				return _windowCrawlOrder.IsStartOnly || clickRun.Run() ? ANSWER_DONE : ANSWER_TIME;
			}
			catch(WindowLostException ex) {
				return ANSWER_LOST+ex.Message;
			}
		}
	}
}
