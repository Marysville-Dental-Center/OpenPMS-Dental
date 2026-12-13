// The updater: OpenPmsDentalUpdater.exe (UPDATE-SVC, docs/specs/update-service.md section 6).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalUpdater {
	///<summary>Its verbs: install (the setup and the elevated copier, from the program folder; install-quiet for a silent setup, which asks no
	///trust question), trust (the program, elevated, when this computer's
	///updater does not trust the published key), uninstall (the setup's uninstaller) and service (the service manager, from Updater\). Anything
	///else is refused.</summary>
	internal static class Program {
		[STAThread]
		private static int Main(string[] arrayArgs) {
			string verb=arrayArgs.Length==1 ? arrayArgs[0] : "";
			string folderOwn=AppContext.BaseDirectory.TrimEnd('\\');
			string folderProgramFiles=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
			UpdaterLog updaterLog=new UpdaterLog(UpdaterLog.GetDefaultFolder());
			switch(verb) {
				case "install":
				case "install-quiet": {
					UpdaterSetup.MakeLogFolders(updaterLog.Write);
					bool isQuiet=verb=="install-quiet";
					return UpdaterSetup.Install(folderOwn,folderProgramFiles,new ScServiceRegistrar(updaterLog.Write),updaterLog.Write,
						() => isQuiet ? UpdaterSetup.EXIT_OK : RunTrust(folderOwn,updaterLog,isAfterInstall:true));
				}
				case "trust": {
					//From the program folder (the program starts it there) or from Updater\.
					string folderProgram=IsUpdaterFolder(folderOwn) ? Path.GetDirectoryName(folderOwn)??folderOwn : folderOwn;
					if(!ProgramFolderRules.IsUnderProgramFiles(folderProgram,folderProgramFiles)) {
						updaterLog.Write("trust: refused not-under-program-files");
						return UpdaterSetup.EXIT_NOT_UNDER_PROGRAM_FILES;
					}
					return RunTrust(folderProgram,updaterLog,isAfterInstall:false);
				}
				case "uninstall": {
					try {
						new ScServiceRegistrar(updaterLog.Write).Delete();
					}
					catch(Exception ex) when(ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) {
						updaterLog.Write("uninstall: "+ex.GetType().Name);
					}
					new RegistryTrustedKeyStore().Clear();
					return UpdaterSetup.EXIT_OK;
				}
				case "service": {
					if(!IsUpdaterFolder(folderOwn) || !ProgramFolderRules.IsUnderProgramFiles(folderOwn,folderProgramFiles)) {
						updaterLog.Write("service: refused not-under-program-files");
						return UpdaterSetup.EXIT_NOT_UNDER_PROGRAM_FILES;
					}
					ServiceBase.Run(new UpdaterService(Path.GetDirectoryName(folderOwn)??folderOwn,folderOwn,updaterLog));
					return UpdaterSetup.EXIT_OK;
				}
				default:
					return 2;
			}
		}

		private static bool IsUpdaterFolder(string folder) {
			return Path.GetFileName(folder.TrimEnd('\\')).Equals(ProgramNames.UpdaterFolderName,StringComparison.OrdinalIgnoreCase);
		}

		private static int RunTrust(string folderProgram,UpdaterLog updaterLog,bool isAfterInstall) {
			MySqlUpdaterDatabase? mySqlUpdaterDatabase=MySqlUpdaterDatabase.FromProgramFolder(folderProgram,out string error);
			if(mySqlUpdaterDatabase==null) {
				updaterLog.Write("trust: no database ("+error+")");
			}
			int exitCode=UpdaterSetup.Trust(mySqlUpdaterDatabase,new RegistryTrustedKeyStore(),
				question => MessageBox.Show(question,"Open PMS - Dental",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)
					==DialogResult.Yes,
				updaterLog.Write,
				text => {
					if(!isAfterInstall) {
						MessageBox.Show(text,"Open PMS - Dental",MessageBoxButtons.OK,MessageBoxIcon.Warning);
					}
				});
			//After install, no key yet, or a key declined, is not a failure of the install.
			return isAfterInstall ? UpdaterSetup.EXIT_OK : exitCode;
		}
	}

	///<summary>The service: the pipe on a thread of its own. At its start it deletes files an earlier update renamed and its own leftover
	///downloads, and opens the pipe first (a squatter on the name makes it stop).</summary>
	public class UpdaterService:ServiceBase {
		private readonly string _folderProgram;
		private readonly string _folderUpdater;
		private readonly UpdaterLog _updaterLog;
		private PipeServer? _pipeServer;
		private Thread? _thread;

		public UpdaterService(string folderProgram,string folderUpdater,UpdaterLog updaterLog) {
			_folderProgram=folderProgram;
			_folderUpdater=folderUpdater;
			_updaterLog=updaterLog;
			ServiceName=ProgramNames.UpdaterServiceName;
			CanStop=true;
		}

		protected override void OnStart(string[] args) {
			ReleaseInstaller.DeleteRenamedLeftovers(_folderProgram);
			//GetTempPath2: C:\Windows\SystemTemp for SYSTEM, not readable by users.
			string folderTemp=Path.Combine(Path.GetTempPath(),ProgramNames.UpdaterServiceName);
			try {
				if(Directory.Exists(folderTemp)) {
					Directory.Delete(folderTemp,true);
				}
				Directory.CreateDirectory(folderTemp);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_updaterLog.Write("start: the temporary folder could not be emptied ("+ex.GetType().Name+")");
			}
			UpdateRunner updateRunner=new UpdateRunner(_folderProgram,folderTemp,
				() => MySqlUpdaterDatabase.FromProgramFolder(_folderProgram,out string error),
				new OfficeKeyTrust(new RegistryTrustedKeyStore()),new ProcessInspector(_folderUpdater),new UserProcessLauncher(),
				x => ODEnvironment.IdIsThisComputer(x.Trim().ToLower()),_updaterLog.Write);
			_pipeServer=new PipeServer(ProgramNames.UpdaterPipeName,updateRunner,_updaterLog.Write,doTakeToken:true);
			try {
				_pipeServer.Open();
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_updaterLog.Write("start: the pipe name is taken; the service stops ("+ex.GetType().Name+")");
				throw;
			}
			_thread=new Thread(_pipeServer.Run) { IsBackground=true,Name="UpdaterPipe" };
			_thread.Start();
			_updaterLog.Write("start: "+new OfficeKeyTrust(new RegistryTrustedKeyStore()).Name+" trust; key "
				+new OfficeKeyTrust(new RegistryTrustedKeyStore()).Describe());
		}

		protected override void OnStop() {
			_pipeServer?.Stop();
			_thread?.Join(TimeSpan.FromSeconds(30));
			_updaterLog.Write("stop");
		}
	}
}
