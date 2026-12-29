// The connection settings tool: OpenPmsDentalDbSettings.exe, in the program folder, run as an administrator.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalDbSettings {
	///<summary>Sets up and changes this computer's database connection settings only: server, database, user, the office CA, the client
	///certificate or the password (owner decision Q7 of 2026-11-02, docs/specs/db-connection-security.md section 4). The installer runs it with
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
				|| x.Trim().Equals("-silent",StringComparison.OrdinalIgnoreCase) || x.Trim().Equals("/check",StringComparison.OrdinalIgnoreCase));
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
			string configPath=DbConnectionConfig.GetConfigPath(Application.StartupPath);
			if(dbSettingsArgs.IsCheck) {
				DbSettingsResult dbSettingsResult=DbSettingsRunner.Check(configPath);
				DbSettingsRunner.AppendLog(dbSettingsArgs.LogFile,dbSettingsResult);
				return dbSettingsResult.ExitCode;
			}
			if(dbSettingsArgs.IsSilent && (dbSettingsArgs.ApiAddress!=null || dbSettingsArgs.IsApiOff)) {
				//API-0: only the OpenPMS API's address, with /silent and nothing else but /log (DbSettingsArgs.CheckCombination). Without /silent the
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
					DbConnectionConfig dbConnectionConfigCurrent=DbSettingsRunner.ReadCurrent(configPath);
					DbSettingsAuth dbSettingsAuth=DbSettingsRunner.ResolveAuth(dbSettingsRequest,dbConnectionConfigCurrent);
					if(dbSettingsAuth==DbSettingsAuth.Certificate && dbSettingsRequest.PfxFile!=null && dbSettingsRequest.PfxPassword==null) {
						dbSettingsRequest.PfxPassword=FormSecretPrompt.Ask("The password of the client certificate file "+Path.GetFileName(dbSettingsRequest.PfxFile)+":");
					}
					if(dbSettingsAuth==DbSettingsAuth.Password && dbSettingsRequest.DbPassword==null) {
						dbSettingsRequest.DbPassword=FormSecretPrompt.Ask("The database password of the user "
							+(dbSettingsRequest.User??dbConnectionConfigCurrent.User)+":");
					}
				}
				DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(dbSettingsRequest,configPath,DbConnectionConfig.GetOfficeCaCopyPath(Application.StartupPath));
				if(dbSettingsResult.ExitCode!=DbSettingsRunner.EXIT_OK || !dbSettingsArgs.IsTest) {
					return dbSettingsResult;
				}
				DbSettingsResult dbSettingsResultTest=DbSettingsRunner.TestSaved(configPath);
				if(dbSettingsResultTest.ExitCode!=DbSettingsRunner.EXIT_OK) {
					return new DbSettingsResult(DbSettingsRunner.EXIT_TEST_FAILED,dbSettingsResult.Message+" "+dbSettingsResultTest.Message);
				}
				return new DbSettingsResult(DbSettingsRunner.EXIT_OK,dbSettingsResult.Message+" "+dbSettingsResultTest.Message);
			}
			catch(DbSettingsException ex) {
				return new DbSettingsResult(ex.ExitCode,ex.Message);
			}
		}
	}
}
