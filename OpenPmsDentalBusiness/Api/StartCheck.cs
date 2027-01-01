// PUBLIC-INSTALL (docs/specs/public-install.md, section 4): OpenPmsDental.exe /check-start: whether the program itself would start on this computer, up to the sign-in, without a window. It goes the way of the
// start (FormOpenDental.StartWorkstation and AskHowToStart), with the settings that the program finds for itself, so that a computer whose settings tool is content and whose program is not is found at once.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Text;
using System.Threading;
using CodeBase;

namespace OpenPmsDentalBusiness.Api {
	public static class StartCheck {
		public const string SWITCH="/check-start";
		public const int EXIT_READY=0;
		public const int EXIT_BAD_SWITCH=1;
		///<summary>No address of the API.</summary>
		public const int EXIT_NO_ADDRESS=2;
		///<summary>No answer: the settings lack something, or the API is away. The line says which.</summary>
		public const int EXIT_NO_ANSWER=3;
		///<summary>An update is running; ask again.</summary>
		public const int EXIT_WAIT=4;
		public const int EXIT_REFUSED=5;
		///<summary>The program itself could not begin (ProgramEntry.Main).</summary>
		public const int EXIT_BROKEN=6;
		private const string SWITCH_LOG="/log=";

		public static bool IsAsked(string[] arrayArgs) {
			return arrayArgs.Length>0 && string.Equals(arrayArgs[0],SWITCH,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>The exit code; the reason goes into the file of /log=, one line, and into the API connection's log. funcAsk: AskThisComputer (the tests have their own).</summary>
		public static int Run(string[] arrayArgs,Func<StartAnswer> funcAsk) {
			if(!TryGetPathLog(arrayArgs,out string pathLog)) {
				return EXIT_BAD_SWITCH;
			}
			(int exitCode,string line)=Judge(funcAsk);
			return Tell(pathLog,exitCode,line);
		}

		///<summary>For ProgramEntry.Main, where a start shows a window and ends: the exit code and the line in place of the window.</summary>
		public static int TellBroken(string[] arrayArgs,Exception exception) {
			TryGetPathLog(arrayArgs,out string pathLog);
			return Tell(pathLog,EXIT_BROKEN,"The program cannot begin on this computer: "+exception.GetType().Name+".");
		}

		private static bool TryGetPathLog(string[] arrayArgs,out string pathLog) {
			pathLog="";
			for(int i=1;i<arrayArgs.Length;i++) {
				if(!arrayArgs[i].StartsWith(SWITCH_LOG,StringComparison.OrdinalIgnoreCase) || pathLog!="") {
					return false;
				}
				pathLog=arrayArgs[i].Substring(SWITCH_LOG.Length).Trim('"');
			}
			return true;
		}

		private static int Tell(string pathLog,int exitCode,string line) {
			ApiLog.Write("Start check, exit code "+exitCode+": "+line);
			if(pathLog!="") {
				try {
					File.AppendAllText(pathLog,line.Replace("\r\n"," ").Replace('\n',' ')+Environment.NewLine,new UTF8Encoding(false));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) {
					ApiLog.Write("Start check: the file for the answer could not be written: "+ex.GetType().Name);
				}
			}
			return exitCode;
		}

		private static (int exitCode,string line) Judge(Func<StartAnswer> funcAsk) {
			StartAnswer startAnswer;
			try {
				startAnswer=funcAsk();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the start would end with it
				return (EXIT_NO_ANSWER,"The program could not ask the OpenPMS API: "+ex.GetType().Name+".");
			}
			switch(startAnswer.Outcome) {
				case StartOutcome.GoOn:
					return (EXIT_READY,"The program gets through to its sign-in on this computer.");
				case StartOutcome.Update:
					return (EXIT_READY,"The practice has published another release: the first start fetches it.");
				case StartOutcome.NoAddress:
					return (EXIT_NO_ADDRESS,startAnswer.Message);
				case StartOutcome.NoAnswer:
					return (EXIT_NO_ANSWER,startAnswer.Message);
				case StartOutcome.Wait:
					return (EXIT_WAIT,startAnswer.Message);
				default:
					return (EXIT_REFUSED,startAnswer.Message);
			}
		}

		///<summary>As the start asks: the address, the certificate and the office CA that the program folder's settings name, nothing handed in; then what the log-on window needs, which can be refused by itself.</summary>
		public static StartAnswer AskThisComputer(string softwareName) {
			ProgramGate? programGate=ApiConnection.TransportOverride==null && ApiConnection.GetAddress()==null ? null : ProgramGate.ForThisProgram(() => softwareName,(runningProgramCheck,isUserAway) => { });
			StartAnswer startAnswer=StartWithoutDatabase.Ask(programGate,ODBuild.IsDebug() ? null : ForkReleases.GetRunningIdentity(),x => ODEnvironment.IdIsThisComputer(x.ToLower()),CancellationToken.None);
			if(startAnswer.Outcome!=StartOutcome.GoOn) {
				return startAnswer;
			}
			try {
				SignInSource.Get().Open();
				return startAnswer;
			}
			catch(ApiException ex) {
				ApiLog.Write("Start check: the names and settings of the sign-in could not be asked for: "+ex.ToLogLine());
				return new StartAnswer(StartOutcome.NoAnswer,SignInFromApi.GetText(ex));
			}
		}
	}
}
