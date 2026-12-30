// The process of the complete run (docs/specs/complete-run.md): the program with its main window, every area on, and the crawl beside it. Started by WindowRun through TestProbeHost.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using WindowChecksTests.InProc;

namespace ApiTrialTests.Windows {
	public sealed class WindowCrawlOrder {
		public TrialDatabaseAddress Database { get; set; }=new TrialDatabaseAddress();
		///<summary>The kit's settings file; "" for the program with its database alone, to try the run itself.</summary>
		public string PathSettings { get; set; }="";
		public string UserName { get; set; }="";
		public string Password { get; set; }="";
		public long PatNum { get; set; }
		///<summary>An appointment of theirs, and its day. 0 for none.</summary>
		public long AptNum { get; set; }
		public DateTime AptDate { get; set; }
		public string PathNotPressed { get; set; }="";
		public string PathEveryRow { get; set; }="";
		///<summary>The journal is here.</summary>
		public string Folder { get; set; }="";
		public string Words { get; set; }="";
		public DateTime Limit { get; set; }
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
			TrialGuard.CheckDatabase(_windowCrawlOrder.Database);
			OwnDesktop.LeaveComputerAlone();
			OwnDesktop.Enter();
			TrialCulture.Set();
			DomainLogin.Directory=new NoDirectory();
			_programDriver.PatchProcessIdentity(Path.Combine(AppContext.BaseDirectory,"OpenPmsDental.exe"));
			if(_windowCrawlOrder.PathSettings!="") {
				_requestRecorder=RoutedConnection.Connect(TrialSettings.ReadFile(_windowCrawlOrder.PathSettings),(ApiArea[])Enum.GetValues(typeof(ApiArea)));
				ApiRouting.FuncIsReadRoutedOverride=x => true;
			}
			InProcChecks.PatNumStart=_windowCrawlOrder.PatNum;
			Clickables.AptNum=_windowCrawlOrder.AptNum;
			Clickables.AptDate=_windowCrawlOrder.AptDate;
			Clickables.EveryRow=Tsv.Read(_windowCrawlOrder.PathEveryRow,2).Select(x => (new Regex("^(?:"+x[0]+")$"),new Regex("^(?:"+x[1]+")$"))).ToList();
			_programDriver.ActionStartThread=action => OwnDesktop.StartThread(() => {
				TrialCulture.Set();
				action();
			});
			TrialDatabaseAddress database=_windowCrawlOrder.Database;
			string problem=_programDriver.Start(new[] { "ServerName="+database.Host+":"+database.Port.ToString(CultureInfo.InvariantCulture),"DatabaseName="+database.Name,"MySqlUser="+database.User,
				"MySqlPassword="+database.Password,"UserName="+_windowCrawlOrder.UserName,"OdPassword="+_windowCrawlOrder.Password,
				"PatNum="+_windowCrawlOrder.PatNum.ToString(CultureInfo.InvariantCulture) },SECONDS_START);
			return problem=="" ? "" : problem+string.Concat(_programDriver.GetExceptionsFrom(0).Select(x => " | "+x))
				+string.Concat((_requestRecorder?.GetRequests()??new List<string>()).Where(x => !x.Contains(" 200 ")).Take(10).Select(x => " | "+x));
		}

		private static string Run() {
			CrawlJournal crawlJournal=new CrawlJournal(_windowCrawlOrder.Folder);
			CrawlLine crawlLine=new CrawlLine { Kind=CrawlLineKind.Process,Text=Environment.ProcessId.ToString(CultureInfo.InvariantCulture),Exceptions=_programDriver.GetExceptionsFrom(0),
				Requests=_requestRecorder?.GetRequests()??new List<string>() };
			crawlJournal.Add(crawlLine);
			try {
				return new WindowCrawl(_programDriver.UiCur,crawlJournal,_requestRecorder,NotPressed.ReadFile(_windowCrawlOrder.PathNotPressed),_windowCrawlOrder.Words,_windowCrawlOrder.Limit,
					_windowCrawlOrder.PatNum).Run() ? ANSWER_DONE : ANSWER_TIME;
			}
			catch(WindowLostException ex) {
				return ANSWER_LOST+ex.Message;
			}
		}
	}
}
