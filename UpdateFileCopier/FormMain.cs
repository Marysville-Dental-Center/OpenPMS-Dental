using CodeBase;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using OpenPmsDentalBusiness;//Only ReleaseManifest and ReleaseInstaller, linked from OpenPmsDentalBusiness/Misc/ForkRelease.

namespace UpdateFileCopier {
	public partial class FormMain:Form {
		private string _sourceDirectory;
		private string _destDirectory;
		private string _serverName;
		private string _databaseName;
		private string _mySqlUser;
		private string _mySqlPassHash;
		///<summary>How the last install ended (ReleaseInstaller, UPDATE-SVC: the copy moved out of this window so the updater service installs with
		///the same code). Null until a run ends.</summary>
		private ReleaseInstallResult _releaseInstallResult;
		///<summary>If anything goes wrong with the file copying, this string should be used to hold more details about the error to show later.</summary>
		private string _error="";
		///<summary>This indicates whether the file copier should kill all services before copying files.</summary>
		private bool _doKillServices=true;
		///<summary>UpdaterSetup.EXIT_NOT_UNDER_PROGRAM_FILES: a program folder outside Program Files has no updater service.</summary>
		private const int UPDATER_NOT_UNDER_PROGRAM_FILES=10;
		///<summary>What the person who updates is told when the program is updated and its updater service is not. "" when all is well.</summary>
		private string _updaterProblem="";
		///<summary>Indicates whether the copied files will be opened after copying is complete.</summary>
		private bool _doLaunchOpenDental=true;
		///<summary>The copier's own temporary folder: ReleaseInstaller makes its "local" (the backup) and "source" (the local copy) folders there.
		///</summary>
		private string TempPathCopier {
			get {
				return ODFileUtils.CombinePaths(Path.GetTempPath(),ProgramNames.TempFolderName,ProgramNames.UpdateFileCopierTempFolderName);
			}
		}

		public FormMain(string sourceDirectory,string openDentProcessId,string destDirectory,bool doKillServices,bool doLaunchOpenDental,
			string serverName=null,string databaseName=null,string mySqlUser=null,string mySqlPassHash=null)
		{
			InitializeComponent();
			UiPlainWindow.Attach(this);//UI-PLAIN: the look of the program's windows (docs/port-notes/UI-PLAIN.md)
			_sourceDirectory=sourceDirectory;
			_destDirectory=destDirectory;
			_doKillServices=doKillServices;
			_doLaunchOpenDental=doLaunchOpenDental;
			_serverName=serverName;
			_databaseName=databaseName;
			_mySqlUser=mySqlUser;
			_mySqlPassHash=mySqlPassHash;
		}

		private void FormMain_Load(object sender,EventArgs e) {

		}

		private void FormMain_Shown(object sender,EventArgs e) {
			StartFileCopierThread();
		}

		///<summary>Stops the processes that run from the installation directory and then starts a file copier thread.</summary>
		private void StartFileCopierThread() {
			Cursor=Cursors.WaitCursor;
			if(_doKillServices) {//Generally kill except when dealing with DynamicMode
				//Only the processes that run from the installation folder (UPDATE-CHECK F3, docs/specs/update-check.md section 3): the program, the
				//ServiceManager, the connection settings tool, the helper and the HL7 service there share its runtime files (S3b-7). A program of the
				//same name in another folder (another install, a test copy) is not this folder's and is left running; before, every process named
				//like the program or a few other tools was stopped, wherever it ran from.
				KillProcessesInFolder(_destDirectory);
				//Create a separate thread to copy over the files from the UpdateFiles folder share.
				//In putting this logic in a thread, the user can close the window and not disrupt the copying process.
			}
			ODThread odThread=new ODThread(OnThreadStart);
			odThread.AddExceptionHandler((e) => {
				ShowCriticalError(e.Message);
			});
			odThread.AddExitHandler(OnThreadComplete);
			odThread.Start(true);
		}

		private void ShowCriticalError(string error) {
			if(this.InvokeRequired) {
				this.Invoke(() => ShowCriticalError(error));
				return;
			}
			SetLabelText("Critical Error: "+error
				+"\r\n\r\nPlease address the error above, make sure all instances of Open PMS - Dental are closed, then click Retry.");
			butRetry.Visible=true;
		}

		///<summary>Stops every process whose program file is in the folder or one of its sub folders (Helper32\), except this one. A process whose
		///path cannot be read (another user's, a protected one) is left alone; the files-in-use check then names the file it holds.</summary>
		private static void KillProcessesInFolder(string folder) {
			if(string.IsNullOrWhiteSpace(folder)) {
				return;
			}
			string folderFull=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
			int processIdThis=Environment.ProcessId;
			foreach(Process process in Process.GetProcesses()) {
				try {
					if(process.Id==processIdThis) {
						continue;
					}
					string path=GetProcessPath(process);
					if(path!="" && Path.GetFullPath(path).StartsWith(folderFull,StringComparison.OrdinalIgnoreCase)) {
						process.Kill();
					}
				}
				catch {
					//The process ended meanwhile, or it may not be stopped by this user. The files-in-use check reports a file it still holds.
				}
				finally {
					process.Dispose();
				}
			}
		}

		///<summary>The full path of the process's program file, or "" when it cannot be read.</summary>
		private static string GetProcessPath(Process process) {
			try {
				return process.MainModule?.FileName??"";
			}
			catch {
				return "";
			}
		}

		///<summary>Installs the release with ReleaseInstaller: verifies it, checks that no program file is in use, backs up the program folder's
		///files, copies the release to a local folder, verifies that copy, copies it over the program folder with the release manifest last, and puts
		///the backup back when a copy fails.</summary>
		private void OnThreadStart(ODThread odThread) {
			SetLabelText("Preparing to Copy Files...");
			//Delay the thread for 300 milliseconds to make sure the above processes have really exited.
			Thread.Sleep(300);
			//Any file exclusions happened when the release was published (OpenPmsDentalBusiness.ForkReleases.ShouldPublishFile). Ex: FreeDentalConfig.xml
			_releaseInstallResult=null;
			string folderTemp=TempPathCopier;
			if(SignedReleasesOnly.IsOn) {
				//UPDATE-API (docs/specs/update-through-api.md, section 5): the copy that is checked and then installed lies where nobody but an administrator can change it in between.
				folderTemp=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"SystemTemp",ProgramNames.UpdateFileCopierTempFolderName);
				string problem=PrepareFolder(folderTemp);
				if(problem!="") {
					_releaseInstallResult=new ReleaseInstallResult { Outcome=ReleaseInstallOutcome.VerifyFailed,Error="The folder "+folderTemp+" can't be used ("+problem+"). Nothing was copied." };
					_error=_releaseInstallResult.Error;
					return;
				}
			}
			ReleaseInstaller releaseInstaller=new ReleaseInstaller(_sourceDirectory,_destDirectory,folderTemp,x => SetLabelText(x));
			releaseInstaller.FuncCheckManifest=arrayManifest => {
				string code=SignedReleasesOnly.CheckInCopier(arrayManifest,_sourceDirectory,_destDirectory,SignedReleasesOnly.ReadTrustedKey());
				return code=="" ? "" : "This release is not signed with the release key that this computer trusts ("+code+"). Nothing was copied.";
			};
			_releaseInstallResult=releaseInstaller.Install();
			_error=_releaseInstallResult.Error;
			if(_releaseInstallResult.Outcome==ReleaseInstallOutcome.Installed) {
				InstallUpdater();
			}
		}

		///<summary>Makes the folder anew. "" when it can be used, else why not.</summary>
		private static string PrepareFolder(string folder) {
			try {
				if(Directory.Exists(folder)) {
					string problem=PrivateFolder.GetProblem(folder);
					if(problem!="") {
						return problem;
					}
					Directory.Delete(folder,true);
				}
				PrivateFolder.EnsureNew(folder);
				return PrivateFolder.GetProblem(folder);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) {
				return ex.GetType().Name;
			}
		}

		///<summary></summary>
		private void OnThreadComplete(ODThread odThread) {
			LaunchOpenDental();
		}

		///<summary>After a successful update (UPDATE-SVC, docs/specs/update-service.md section 6.2): this copier runs as an administrator, so it
		///starts the updater's install step from the program folder, which registers or refreshes the updater service and asks once to trust the
		///office's release key. It does nothing when the updater is already current. A failure is logged and said (_updaterProblem): the update itself is done.</summary>
		private void InstallUpdater() {
			string pathUpdater=Path.Combine(_destDirectory,ProgramNames.UpdaterExeFileName);
			_updaterProblem="";
			if(!File.Exists(pathUpdater)) {
				return;//A release before UPDATE-SVC.
			}
			string reason="";
			SetLabelText("Checking the updater service...");
			try {
				using Process process=new Process();
				process.StartInfo.FileName=pathUpdater;
				process.StartInfo.ArgumentList.Add("install");
				process.StartInfo.UseShellExecute=false;//This copier is elevated already; the updater runs with its rights, without another prompt.
				process.StartInfo.CreateNoWindow=true;
				process.Start();
				if(!process.WaitForExit(5*60*1000)) {
					Logger.WriteLine("The updater's install step did not end within 5 minutes.","UpdateFileCopier");
				}
				else if(process.ExitCode!=0 && process.ExitCode!=UPDATER_NOT_UNDER_PROGRAM_FILES) {
					reason="code "+process.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
					Logger.WriteLine("The updater's install step ended with "+reason+".","UpdateFileCopier");
				}
			}
			catch(Exception ex) when(ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) {
				reason="its install step did not start";
				Logger.WriteLine("The updater's install step could not start: "+ex.Message,"UpdateFileCopier");
			}
			if(reason!="") {
				_updaterProblem="Open PMS - Dental is updated. Its updater service could not be renewed ("+reason+"), so Windows may ask for an administrator at the next updates.\r\n\r\n"
					+"To repair it, run the setup of this release on this computer.";
			}
		}

		///<summary></summary>
		private void SetLabelText(string text, bool isLongText=false) {
			if(this.InvokeRequired) {
				this.Invoke((Action)delegate() { SetLabelText(text); });
				return;
			}
			if(isLongText) {
				labelFile.MaximumSize = new Size(labelFile.Width,0);
				labelFile.AutoSize=true;
				labelFile.Text=text;
				labelFile.AutoSize=false;
				return;
			}
			labelFile.Text=text;
		}

		///<summary>Checks and displays messages for any errors that occurred during the file copying.
		///If no errors, attempts to launch a new instance of Open Dental with the freshly copied binaries.</summary>
		private void LaunchOpenDental() {
			if(this.InvokeRequired) {
				this.Invoke((Action)delegate() { LaunchOpenDental(); });
				return;
			}
			Cursor=Cursors.Default;
			if(_updaterProblem!="") {
				MessageBox.Show(this,_updaterProblem,"Update File Copier",MessageBoxButtons.OK,MessageBoxIcon.Warning);
				_updaterProblem="";
			}
			ReleaseInstallOutcome releaseInstallOutcome=_releaseInstallResult?.Outcome??ReleaseInstallOutcome.CopyFailed;
			if(releaseInstallOutcome==ReleaseInstallOutcome.FilesInUse) {
				string error="There are files still in use.  Please make sure all instances of Open PMS - Dental are closed then click Retry.";
				if(!string.IsNullOrEmpty(_error)) {
					error=_error+"\r\n\r\nPlease address the error above, make sure all instances of Open PMS - Dental are closed, then click Retry.";
				}
				SetLabelText(error,isLongText:true);
				butRetry.Visible=true;
			}
			else if(releaseInstallOutcome==ReleaseInstallOutcome.VerifyFailed) {
				//A failed check is not retried: the files will not change. The workstation keeps its current program.
				SetLabelText(_error+"\r\n\r\nPublish the release again from the update server, then start the program.",isLongText:true);
			}
			else if(releaseInstallOutcome==ReleaseInstallOutcome.RuntimeMismatch) {
				//Not retried: the runtime files of the folder are not the release's. Only the setup puts the whole runtime back.
				SetLabelText(_error+"\r\n\r\nRun the setup of this release on this workstation as an administrator: it carries the full runtime.",
					isLongText:true);
			}
			else if(releaseInstallOutcome==ReleaseInstallOutcome.CopyFailed) {
				SetLabelText("Some files failed to copy.  Verify network access and permissions are correct, then click Retry.");
				butRetry.Visible=true;
			}
			else if(_doLaunchOpenDental && !PersonAtScreen.IsThisProcess()) {
				//Somebody else's password allowed the update. Started from here the program would run as that administrator, and since people sign in with Windows it would be open under their name at a computer
				//where others work. So nothing is started: the person starts it as themselves.
				SetLabelText("The update is done.\r\n\r\nClose this window and start Open PMS - Dental from the desktop.",isLongText:true);
			}
			else {//Everything copied correctly, try and launch Open Dental.
				SetLabelText("Done");
				Thread.Sleep(300);//Give SetLabelText some time to finish to make sure Application.Exit doesn't get called too soon.
				//The program exe name comes from ProgramNames, the one place a rename changes it.
				try {
					if(_doLaunchOpenDental) {
						string destFileName=ODFileUtils.CombinePaths(_destDirectory,ProgramNames.ExeFileName);
						//Arguments: servername, database name, sql username, sql password hash
						Process proc=new Process();
						proc.StartInfo.UseShellExecute=true;//Through the shell, which asks for consent if the program needs elevation (the .NET default is false).
						if(!string.IsNullOrWhiteSpace(_serverName)) {
							proc.StartInfo.Arguments=" ServerName="+_serverName
								+" DatabaseName="+_databaseName
								+" MySqlUser="+_mySqlUser;
							//The program passes a password hash only for a server on this computer. For a server over the network the restarted program
							//uses the password stored on this computer (docs/specs/db-connection-security.md), so none is passed on.
							if(!string.IsNullOrEmpty(_mySqlPassHash)) {
								proc.StartInfo.Arguments+=" MySqlPassHash="+_mySqlPassHash;
							}
						}
						proc.StartInfo.FileName=destFileName;
						proc.Start();
					}
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
				Application.Exit();//To close the form.
			}
		}

		private void butRetry_Click(object sender,EventArgs e) {
			butRetry.Visible=false;
			StartFileCopierThread();
		}

	}	
}
