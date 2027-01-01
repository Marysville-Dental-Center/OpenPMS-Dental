// RD-9 (docs/port-notes/READS-RD9.md, sections 1 and 8): the program's start without a database: how it goes on, by what the OpenPMS API says to this computer's certificate alone. Off in this
// build: the release that puts all reads in, with Windows accounts only, turns it on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	public enum StartOutcome {
		///<summary>On to the plug-ins and the sign-in.</summary>
		GoOn,
		///<summary>This computer has no address of the API.</summary>
		NoAddress,
		///<summary>The API did not say whether this program may go on. It can be asked again.</summary>
		NoAnswer,
		///<summary>Another release is published, which this computer takes first.</summary>
		Update,
		///<summary>An update is running on another computer. It can be asked again.</summary>
		Wait,
		///<summary>Not with this program.</summary>
		Refused,
	}

	///<summary>What the start does next, and what the person reads.</summary>
	public sealed class StartAnswer {
		public StartOutcome Outcome { get; }
		///<summary>"" with GoOn.</summary>
		public string Message { get; }
		///<summary>With GoOn: this build is not the published one, and this computer may publish it: asked once somebody has signed in. Else null.</summary>
		public ReleaseDecision? DecisionPublish { get; internal set; }
		///<summary>With NoAddress and Refused, where the program ends.</summary>
		public int ExitCode { get; internal set; }=106;//as without a connection to the database

		public StartAnswer(StartOutcome startOutcome,string message) {
			Outcome=startOutcome;
			Message=message;
		}
	}

	public static class StartWithoutDatabase {
		///<summary>The program's exit code when a release is not published because card payments would stop (after ReleaseCombinations.EXIT_CODE).</summary>
		public const int EXIT_CODE_CARDS=180;
		///<summary>The program's exit code when it is started with IsSilentUpdate=true, which there is no more without a database (after ClaimsLegacySetting.EXIT_CODE_CANADA).</summary>
		public const int EXIT_CODE_SILENT_UPDATE=182;

		///<summary>Tests only.</summary>
		public static Func<bool>? FuncIsOnOverride;

		///<summary>Whom the start may sign in without asking: the users of the Windows account that runs the program (DomainLogin.GetStartupUsers, GetUsersToSignIn). Empty for the log-on window, also when the domain or
		///the API does not answer; the log then always has the step that ended it, and why, without a name. actionLog: tests only.</summary>
		public static List<KeyValuePair<long,string>> GetUsersOfWindowsAccount(string domainUserFromCmd,string userName,Action<string>? actionLog=null) {
			void TellWhy(string why) {
				(actionLog??ApiLog.Write)("RD-9: the start signs nobody in without asking: "+why+".");
			}
			try {
				IDictionary<long,string> dictUserNames=DomainLogin.GetStartupUsers(domainUserFromCmd,Environment.UserName,actionTellWhy:TellWhy);
				List<KeyValuePair<long,string>> listUserNames=GetUsersToSignIn(dictUserNames,userName);
				if(listUserNames.Count==0 && dictUserNames.Count>0) {
					TellWhy("the user named on the command line is none of the Windows account's");
				}
				return listUserNames;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//told by GetStartupUsers; the log-on window says it when somebody tries
				return new List<KeyValuePair<long,string>>();
			}
		}

		///<summary>Of the users who are linked to the Windows account that runs the program, those whom it may sign in without asking. userName is what another program handed over (eClinicalWorks, UserName= on the
		///command line): it chooses among them and never signs in anybody else; when it is none of them, the log-on window comes. "" for all.</summary>
		public static List<KeyValuePair<long,string>> GetUsersToSignIn(IDictionary<long,string> dictUserNames,string userName) {
			return dictUserNames.Where(x => userName=="" || string.Equals(x.Value,userName,StringComparison.OrdinalIgnoreCase)).ToList();
		}

		///<summary>True since version 1.0; the tests begin with the way of before (tests/Shared/TestAreas.cs). Without a database nobody can be signed in with a password of the program, and no list can be read but through the API, so it needs both, as the service's sign-in does
		///(SignInSource).</summary>
		public static bool IsOn {
			get { return FuncIsOnOverride?.Invoke()??(DomainLogin.IsWindowsAccountsOnly && ApiLists.IsOn()); }
		}

		///<summary>"" when IsSilentUpdate=true on the command line can still be done. It connects to the database with the names and passwords of the command line, updates it and publishes the release; no window of the program and
		///no script of its own ever starts it so, only a script of the practice. Without a database it could only fail, as if a word were missing on the command line (104) or the server were away (106). For whoever reads the
		///script's output, so not translated.</summary>
		public static string GetRefusalOfSilentUpdate() {
			return !IsOn ? "" : "IsSilentUpdate=true is not used any more: Open PMS - Dental works without a connection to the database. Every computer takes the published version by itself when the program is started. Take the line out "
				+"of your script. Nothing was updated.";
		}

		///<summary>Asks the API and says how to go on. Not on the UI thread: it waits. releaseIdentityRunning: null in a Debug build.</summary>
		public static StartAnswer Ask(ProgramGate? programGate,ReleaseIdentity? releaseIdentityRunning,Func<string,bool> funcIsThisComputer,CancellationToken cancellationToken) {
			if(programGate==null) {
				return new StartAnswer(StartOutcome.NoAddress,Lans.g("StartWithoutDatabase","This computer has no address of the OpenPMS API, and the program works through it. An administrator sets it with "
					+"OpenPmsDentalDbSettings.exe in the program folder, or with the setup."));
			}
			RunningProgramCheck runningProgramCheck;
			try {
				runningProgramCheck=programGate.CheckAsync(cancellationToken).GetAwaiter().GetResult();
			}
			catch(ApiException ex) {
				ApiLog.Write("RD-9: the start could not ask for the program's status: "+ex.ToLogLine());
				return new StartAnswer(StartOutcome.NoAnswer,ex.Message);
			}
			StartAnswer startAnswer=Judge(runningProgramCheck);
			if(startAnswer.Outcome==StartOutcome.Update && releaseIdentityRunning!=null && programGate.StatusLast!=null) {
				//Judge says only that this build may not go on beside the published one. A build that is newer, on a computer that may not publish it, finds nothing to fetch: it says so and ends (174),
				//as with a database (PrefL.CheckProgramVersion).
				RunningProgramFacts runningProgramFacts=ProgramGate.GetFacts(programGate.StatusLast,funcIsThisComputer);
				ReleaseIdentity? releaseIdentityPublished=ForkReleases.ParseProgramVersion(runningProgramFacts.State.ForkProgramVersion);
				ReleaseDecision? releaseDecisionStart=releaseIdentityPublished==null ? null : ForkReleases.Decide(runningProgramFacts.FuncGetManifest(releaseIdentityPublished),releaseIdentityRunning,
					runningProgramFacts.FuncGetUpdateServerRole(),isDebugBuild:false,programGate.StatusLast.UpdateServerName??"");
				if(releaseDecisionStart?.Action==ReleaseAction.RefuseNewerThanPublished) {
					return new StartAnswer(StartOutcome.Refused,releaseDecisionStart.Message) { ExitCode=ForkVersionGuard.EXIT_CODE_RELEASE_NEWER_THAN_PUBLISHED };
				}
			}
			if(startAnswer.Outcome==StartOutcome.GoOn && !runningProgramCheck.IsPublishedBuild && releaseIdentityRunning!=null && programGate.StatusLast!=null) {
				ReleaseDecision releaseDecision=ProgramGate.Decide(programGate.StatusLast,releaseIdentityRunning,funcIsThisComputer);
				startAnswer.DecisionPublish=releaseDecision.Action==ReleaseAction.Publish ? releaseDecision : null;
			}
			return startAnswer;
		}

		public static StartAnswer Judge(RunningProgramCheck runningProgramCheck) {
			if(runningProgramCheck.CanGoOn) {
				return new StartAnswer(StartOutcome.GoOn,"");
			}
			return new StartAnswer(runningProgramCheck.IsNewBuildPublished ? StartOutcome.Update : runningProgramCheck.IsUpdateRunning ? StartOutcome.Wait : StartOutcome.Refused,runningProgramCheck.Message);
		}

		///<summary>What a start with a database asks of the practice's settings before it goes on (FormOpenDental.PrefsStartup, PrefL), and what only the lists can say here, so it is asked once they are read: why
		///this program must not go on, for whoever sits there; "" when it may. isPublishing: this computer is about to publish this release; else HL7 messages and card companies are no question for it. It can
		///wait for the API. exitCode: 0 with "".</summary>
		public static string GetProblemOfPractice(bool isPublishing,string cultureName,out int exitCode) {
			return GetProblemOfPractice(isPublishing,cultureName,ClaimsLegacySetting.TryGetOwner(),() => Hl7InterfaceGuard.GetReasonNotToUpdate(isAfterSteps:true),
				() => Ledger.CardCompanyCheck.GetReasonNotToPublish(ApiConnection.GetCapabilitiesOpening),out exitCode);
		}

		///<summary>With its inputs, for the tests.</summary>
		public static string GetProblemOfPractice(bool isPublishing,string cultureName,ClaimsAreaOwner? claimsAreaOwner,Func<string> funcGetHl7Reason,Func<string> funcGetCardReason,
			out int exitCode)
		{
			exitCode=0;
			string problem=ClaimsLegacySetting.GetCanadaRefusal(claimsAreaOwner,cultureName);
			if(problem!="") {
				return problem;//no code of its own with a database either
			}
			problem=ReleaseCombinations.GetProblemOfClaims(claimsAreaOwner);
			if(problem!="") {
				exitCode=ReleaseCombinations.EXIT_CODE;
				return problem;
			}
			problem=isPublishing ? funcGetHl7Reason() : "";
			if(problem!="") {
				exitCode=Hl7InterfaceGuard.EXIT_CODE_UPDATE;
				return problem;
			}
			problem=isPublishing ? funcGetCardReason() : "";
			if(problem!="") {
				exitCode=EXIT_CODE_CARDS;
				return "This version was not published. "+problem+" "+ReleaseCombinations.TextAfterSteps;//without a database the API applied the steps before this program started
			}
			return "";
		}
	}
}
