// RD-9 (docs/port-notes/READS-RD9.md, section 8): the main window's start without a database, up to the lists of the user who signed in. The way of every start since version 1.0 (StartWithoutDatabase.IsOn).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using ScheduleCopies=OpenPmsDentalBusiness.Api.AppointmentsArea.ScheduleCopies;
using ScheduleCopy=OpenPmsDentalBusiness.Api.AppointmentsArea.ScheduleCopy;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>In place of ConnectToDatabase: whether this program may go on, and the plug-ins. False: the program ends.</summary>
		private bool PrepareWithoutDatabase(FormSplash formSplash) {
			if(!AskHowToStart()) {
				return false;
			}
			Cursor=Cursors.WaitCursor;
			while(true) {
				try {
					SignInSource.Get().Open();//names, settings and plug-ins, once for all that follows
					break;
				}
				catch(ApiException ex) {
					if(!AskAgain(SignInFromApi.GetText(ex),isCopyOffered:ScheduleCopies.IsHelpFor(ex))) {
						return false;
					}
				}
			}
			try {
				PluginLoader.LoadAllPlugins(this);
			}
			catch(Exception ex) {//as with a database: the start goes on without them
				Logger.LogToPath("Plugins.LoadAllPlugins failed: "+ex.Message,LogPath.Startup,LogPhase.Unspecified);
			}
			if(CommandLineArgs_.ArrayCommandLineArgs.Length==0) {
				formSplash.Show(this);
			}
			return true;
		}

		///<summary>IsSilentUpdate=true on the command line, where there is no database: the program ends with an exit code of its own. No window, as nobody may be there to close it: the reason is in the program's log, and on the
		///error output for a script that reads it. False: it can go on.</summary>
		private static bool RefuseSilentUpdate() {
			string refusal=StartWithoutDatabase.GetRefusalOfSilentUpdate();
			if(refusal=="") {
				return false;
			}
			ApiLog.Write("RD-9: "+refusal);
			Console.Error.WriteLine(refusal);
			ExitCode=StartWithoutDatabase.EXIT_CODE_SILENT_UPDATE;
			Environment.Exit(ExitCode);
			return true;
		}

		///<summary>Asks the API whether this program may go on, again for as long as the person wants. A release that takes its place is fetched, and one that this computer publishes is asked about after
		///the sign-in.</summary>
		private bool AskHowToStart() {
			while(true) {
				StartAnswer startAnswer=null;
				ProgressWin progressWin=new ProgressWin { ShowCancelButton=false };
				progressWin.ActionMain=() => startAnswer=StartWithoutDatabase.Ask(ApiConnection.ProgramGateCur,ODBuild.IsDebug() ? null : ForkReleases.GetRunningIdentity(),
					x => ODEnvironment.IdIsThisComputer(x.ToLower()),CancellationToken.None);
				progressWin.ShowDialog();
				switch(startAnswer.Outcome) {
					case StartOutcome.GoOn:
						PrefL.NotePublishAfterSignIn(startAnswer.DecisionPublish);
						return true;
					case StartOutcome.NoAnswer:
					case StartOutcome.Wait:
						if(AskAgain(startAnswer.Message,isCopyOffered:startAnswer.Outcome==StartOutcome.NoAnswer)) {
							continue;
						}
						return false;
					case StartOutcome.Update:
						bool isPulled=PrefL.PullAtStart(out string whyNot);//ends this program when the updater installs the release
						if(SignedReleasesOnly.IsRefused(ForkReleases.ParseProgramVersion(ProgramGate.GetState(ApiConnection.ProgramGateCur.StatusLast).ForkProgramVersion)?.BuildId)) {
							continue;//not installed here: the program goes on in its own release
						}
						if(!isPulled) {//it closed here, after a message that did not say so or after none
							if(AskAgain((whyNot=="" ? "" : whyNot+"\r\n\r\n")+Lan.g(this,"This computer needs the published version before Open PMS can start here. It did not get it, and nothing was changed."),
								isCopyOffered:false,exitCode:312))
							{
								continue;
							}
							return false;
						}
						ExitCode=312;//as with a database
						Environment.Exit(ExitCode);
						return false;
					default:
						MessageBox.Show(startAnswer.Message,"Open PMS - Dental");
						ExitCode=startAnswer.ExitCode;
						Environment.Exit(ExitCode);
						return false;
				}
			}
		}

		///<summary>Once the OpenPMS API's lists are here: what a start with a database asks of the practice's settings (Canada's claims, whose the claims are, HL7 messages before this release is published; PrefsStartup
		///has asked it where there is one), and the card companies, whose logins no computer has any more. False: the program ends.</summary>
		private static bool CheckPracticeWithLists() {
			if(!ApiLists.IsOn()) {
				return true;
			}
			bool isPublishing=StartWithoutDatabase.IsOn && PrefL.IsPublishNoted;
			int exitCode=0;
			string problem=StartWithoutDatabase.IsOn ? StartWithoutDatabase.GetProblemOfPractice(isPublishing,System.Globalization.CultureInfo.CurrentCulture.Name,out exitCode) : "";
			if(problem=="") {
				if(!isPublishing && Security.IsAuthorized(EnumPermType.Setup,true)) {//in use already: only card payments suffer, so it is said to whoever can change it, and the day goes on
					string reasonCards=OpenPmsDentalBusiness.Api.Ledger.CardCompanyCheck.GetReasonNotToPublish(ApiConnection.GetCapabilitiesOpening);
					if(reasonCards!="") {
						MessageBox.Show(reasonCards,"Open PMS - Dental");
					}
				}
				return true;
			}
			ApiLog.Write("RD-9: the program does not go on with this practice, exit code "+exitCode+".");
			MessageBox.Show(problem,"Open PMS - Dental");
			ExitCode=exitCode;
			Environment.Exit(ExitCode);
			return false;
		}

		///<summary>False: the program ends. isCopyOffered: the server is away, so the copy of the schedule is offered beside Retry when this computer has one for the Windows user.</summary>
		private bool AskAgain(string message,bool isCopyOffered,int exitCode=106) {
			ScheduleCopy scheduleCopy=null;
			if(isCopyOffered) {
				ProgressWin progressWin=new ProgressWin { ShowCancelButton=false,ActionMain=() => scheduleCopy=StartAgainL.FindCopy() };
				progressWin.ShowDialog();
			}
			if(StartAgainL.Ask(message,scheduleCopy)) {
				return true;
			}
			ExitCode=exitCode;
			Environment.Exit(ExitCode);
			return false;
		}

		///<summary>In place of the database's sign-in (docs/specs/api-reads.md, 8.1): the Windows user who runs the program, when their account is linked and active; else the log-on window.</summary>
		private void LogOnWithoutDatabase(string odUser,string odPassword,string domainUserFromCmd) {
			if(odPassword!="") {
				MsgBox.Show(this,"A password on the command line is not used any more. People sign in with their Windows account.");
			}
			Userod userod=null;
			List<KeyValuePair<long,string>> listUserNames=StartWithoutDatabase.GetUsersOfWindowsAccount(domainUserFromCmd,odUser);//writes into the log why it is nobody
			if(listUserNames.Count==1) {
				userod=new Userod { UserNum=listUserNames[0].Key,UserName=listUserNames[0].Value };
			}
			else if(listUserNames.Count>1) {
				InputBox inputBox=new InputBox(Lan.g(this,"Select an Open PMS - Dental user to log in with:"),listUserNames.Select(x => x.Value).ToList());
				inputBox.ShowDialog();
				if(inputBox.IsDialogOK) {
					userod=new Userod { UserNum=listUserNames[inputBox.SelectedIndex].Key,UserName=listUserNames[inputBox.SelectedIndex].Value };
				}
				else {
					ApiLog.Write("RD-9: the start signs nobody in without asking: none of the Windows account's users was chosen.");
				}
			}
			if(userod==null) {
				ShowLogOn();
			}
			else {
				ApiLog.Write("RD-9: the start signs in user "+userod.UserNum+" with the Windows account, without asking.");
				ApiConnection.NoteSignIn(userod,ApiAuthMethod.OperatingSystem);
				Security.CurUser=userod;
				ApiConnection.OpenSessionSoon();
			}
			Security.IsUserLoggedIn=Security.CurUser!=null;//not when the window was cancelled: the program is closing
		}

		///<summary>The image folder is known now: newer copies of the plug-ins are put beside the program for its next start.</summary>
		private static void FetchPlugInsSoon() {
			if(!StartWithoutDatabase.IsOn) {
				return;//looked for before the plug-ins were loaded
			}
			List<SignInPlugIn> listPlugIns=SignInSource.Get().GetPlugIns();
			System.Threading.Tasks.Task.Run(() => PluginLoader.FetchNewer(listPlugIns));
		}

		///<summary>Without a database a user is only a number and a name until their lists are here. Then their whole row takes its place (Security.SyncCurUser, when the list of users is filled).</summary>
		private static void TakeRowOfUser() {
			if(StartWithoutDatabase.IsOn && Security.CurUser!=null) {
				Userods.SetIsCacheAllowed(true);
				Security.SyncCurUser();
			}
		}
	}
}
