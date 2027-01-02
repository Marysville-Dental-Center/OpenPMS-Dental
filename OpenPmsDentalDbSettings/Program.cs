// The connection settings tool: OpenPmsDentalDbSettings.exe, in the program folder, run as an administrator.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalDbSettings {
	///<summary>Sets up and changes this computer's connection settings only: the OpenPMS API's address, the office CA and this computer's client
	///certificate (docs/specs/connection-settings-without-database.md). The installer runs it with
	///switches; an administrator runs it to change the settings later. Its manifest asks for administrator rights.</summary>
	internal static class Program {
		[STAThread]
		private static int Main(string[] arrayArgs) {
			//Before anything creates a window (S3b-4 of docs/specs/net10-plan.md): the body font (UiTheme.FontBody, Segoe UI 9 since UI-2b,
			//section 5.1 of docs/specs/ui-refresh-plan.md; SetDefaultFont throws once a window exists), then per-monitor DPI awareness, the program's mode (the
			//.NET Framework build of the program set it in its app.config, which .NET does not read).
			Application.SetDefaultFont(new System.Drawing.Font("Segoe UI",9f));
			Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
			//The UI refresh's token renderer (UI-6, docs/specs/ui-refresh-plan.md section 3.6) for every stock menu and tool strip of this thread.
			CodeBase.UiTheme.InitWinForms();
			//Then the Windows code pages for Encoding.GetEncoding (.NET has only the Unicode encodings, ASCII and Latin-1 built in). This
			//program does not call ODInitialize.Initialize, which registers them for the others (S3b-2).
			System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			bool isSilentRaw=arrayArgs.Any(x => x.Trim().Equals("/silent",StringComparison.OrdinalIgnoreCase)
				|| x.Trim().Equals("-silent",StringComparison.OrdinalIgnoreCase) || x.Trim().Equals("/check",StringComparison.OrdinalIgnoreCase)
				|| x.Trim().StartsWith("/replaces=",StringComparison.OrdinalIgnoreCase));
			DbSettingsArgs dbSettingsArgs;
			try {
				dbSettingsArgs=DbSettingsArgs.Parse(arrayArgs);
			}
			catch(DbSettingsException ex) {
				DbSettingsResult dbSettingsResult=new DbSettingsResult(ex.ExitCode,ex.Message);
				if(!isSilentRaw) {
					MessageBox.Show(ex.Message+"\r\n\r\n"+DbSettingsArgs.Usage(),FormDbSettings.TITLE,MessageBoxButtons.OK,MessageBoxIcon.Error);
				}
				return dbSettingsResult.ExitCode;
			}
			if(dbSettingsArgs.IsHelp) {
				MessageBox.Show(DbSettingsArgs.Usage(),FormDbSettings.TITLE);
				return DbSettingsRunner.EXIT_OK;
			}
			if(dbSettingsArgs.FolderReplaced!=null) {//PUBLIC-INSTALL: setup asks, before it changes a file
				DbSettingsResult dbSettingsResult=ReplaceCheck.Run(dbSettingsArgs,name => FormSecretPrompt.Ask("The password of the client certificate file "+name+":"));
				DbSettingsRunner.AppendLog(dbSettingsArgs.LogFile,dbSettingsResult);
				return dbSettingsResult.ExitCode;
			}
			string problemDatabase=dbSettingsArgs.GetDatabaseSwitchProblem();
			if(problemDatabase!="") {
				DbSettingsResult dbSettingsResult=new DbSettingsResult(DbSettingsRunner.EXIT_BAD_ARGS,problemDatabase);
				DbSettingsRunner.AppendLog(dbSettingsArgs.LogFile,dbSettingsResult);
				if(!isSilentRaw) {
					MessageBox.Show(problemDatabase,FormDbSettings.TITLE,MessageBoxButtons.OK,MessageBoxIcon.Error);
				}
				return dbSettingsResult.ExitCode;
			}
			string configPath=DbConnectionConfig.GetConfigPath(Application.StartupPath);
			if(dbSettingsArgs.IsCheck) {
				DbSettingsResult dbSettingsResult=DbSettingsApi.Check(configPath);
				DbSettingsRunner.AppendLog(dbSettingsArgs.LogFile,dbSettingsResult);
				return dbSettingsResult.ExitCode;
			}
			if(dbSettingsArgs.IsOldForgotten || dbSettingsArgs.IsGoingBack) {//MOVE-PRACTICE
				string caCopyPath=DbConnectionConfig.GetOfficeCaCopyPath(Application.StartupPath);
				DbSettingsResult dbSettingsResult=dbSettingsArgs.IsGoingBack ? OldConnection.BeginGoingBack(caCopyPath) : OldConnection.ForgetWhenDue(configPath,caCopyPath);
				DbSettingsRunner.AppendLog(dbSettingsArgs.LogFile,dbSettingsResult);
				return dbSettingsResult.ExitCode;
			}
			if(dbSettingsArgs.IsSilent && !dbSettingsArgs.HasChanges && (dbSettingsArgs.ApiAddress!=null || dbSettingsArgs.IsApiOff)) {
				//API-0: only the OpenPMS API's address (DbSettingsArgs.CheckCombination); with certificates RunSilent saves both. Without /silent the
				//window opens with it (API-0b).
				DbSettingsResult dbSettingsResult=dbSettingsArgs.IsTest ? DbSettingsApi.TestAndSave(dbSettingsArgs.ApiAddress,configPath,DbSettingsApi.Test)
					: DbSettingsRunner.ApplyApiAddress(dbSettingsArgs.IsApiOff ? "" : dbSettingsArgs.ApiAddress,configPath);
				DbSettingsRunner.AppendLog(dbSettingsArgs.LogFile,dbSettingsResult);
				return dbSettingsResult.ExitCode;
			}
			if(dbSettingsArgs.IsSilent) {
				DbSettingsResult dbSettingsResult=RunSilent(dbSettingsArgs,configPath);
				DbSettingsRunner.AppendLog(dbSettingsArgs.LogFile,dbSettingsResult);
				return dbSettingsResult.ExitCode;
			}
			DbSettingsSecrets dbSettingsSecrets=null;
			if(dbSettingsArgs.SecretsFile!=null) {
				try {
					dbSettingsSecrets=DbSettingsSecrets.ReadFile(dbSettingsArgs.SecretsFile);
				}
				catch(DbSettingsException ex) {
					MessageBox.Show(ex.Message,FormDbSettings.TITLE,MessageBoxButtons.OK,MessageBoxIcon.Error);
					return ex.ExitCode;
				}
			}
			using(FormDbSettings formDbSettings=new FormDbSettings(configPath,DbConnectionConfig.GetOfficeCaCopyPath(Application.StartupPath),
				DbSettingsRunner.RequestFromArgs(dbSettingsArgs,dbSettingsSecrets)))
			{
				Application.Run(formDbSettings);
				DbSettingsResult dbSettingsResult=formDbSettings.Result??new DbSettingsResult(DbSettingsRunner.EXIT_CANCELLED,"Cancelled: nothing was saved.");
				DbSettingsRunner.AppendLog(dbSettingsArgs.LogFile,dbSettingsResult);
				return dbSettingsResult.ExitCode;
			}
		}

		///<summary>/silent: the switches, the secrets file or the prompt, apply, and /test. No window except the prompt.</summary>
		private static DbSettingsResult RunSilent(DbSettingsArgs dbSettingsArgs,string configPath) {
			DbSettingsSecrets dbSettingsSecrets=new DbSettingsSecrets();
			try {
				if(dbSettingsArgs.SecretsFile!=null) {
					dbSettingsSecrets=DbSettingsSecrets.ReadFile(dbSettingsArgs.SecretsFile);
				}
				DbSettingsRequest dbSettingsRequest=DbSettingsRunner.RequestFromArgs(dbSettingsArgs,dbSettingsSecrets);
				if(dbSettingsArgs.IsPrompt) {
					if(dbSettingsRequest.PfxFile!=null && dbSettingsRequest.PfxPassword==null) {
						dbSettingsRequest.PfxPassword=FormSecretPrompt.Ask("The password of the client certificate file "+Path.GetFileName(dbSettingsRequest.PfxFile)+":");
					}
				}
				if(dbSettingsArgs.IsConnect) {//PUBLIC-INSTALL
					return ConnectRun.Run(dbSettingsRequest,dbSettingsArgs.IsConnectOther,configPath,DbConnectionConfig.GetOfficeCaCopyPath(Application.StartupPath),ConnectRun.Ask,DbSettingsApi.Test);
				}
				return DbSettingsApi.ApplyAll(dbSettingsRequest,configPath,DbConnectionConfig.GetOfficeCaCopyPath(Application.StartupPath),dbSettingsArgs.IsTest,DbSettingsApi.Test);
			}
			catch(DbSettingsException ex) {
				return new DbSettingsResult(ex.ExitCode,ex.Message);
			}
		}
	}
}
