using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace UpdateFileCopier {
	static class Program {
		/// <summary>The main entry point for the application. Takes the arguments of OpenPmsDentalBusiness.CopierArguments: sourcedir processid
		/// destdir doKillProcesses doLaunchProgram [server database user passhash].</summary>
		[STAThread]
		static void Main(string[] arguments) {
			//Before anything creates a window (S3b-4 of docs/specs/net10-plan.md): the body font (UiTheme.FontBody, Segoe UI 9 since UI-2b,
			//section 5.1 of docs/specs/ui-refresh-plan.md; SetDefaultFont throws once a window exists), then per-monitor DPI awareness, the program's mode (the
			//.NET Framework build of the program set it in its app.config, which .NET does not read).
			Application.SetDefaultFont(new System.Drawing.Font("Segoe UI",9f));
			Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
			//Then the Windows code pages for Encoding.GetEncoding (.NET has only the Unicode encodings, ASCII and Latin-1 built in). This
			//program does not call ODInitialize.Initialize, which registers them for the others (S3b-2).
			System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			//The arguments are read strictly (UPDATE-CHECK F2, docs/specs/update-check.md section 3): the five or nine the program passes, or the
			//three that the line of releases 0.1 to 0.3.1 becomes, repaired. Anything else, or folders that are not a verified download and a program
			//folder, stops here: nothing is stopped and nothing is copied. There is no fixed folder to fall back to.
			OpenPmsDentalBusiness.CopierArguments copierArguments=OpenPmsDentalBusiness.CopierArguments.Parse(arguments,out string error);
			if(copierArguments!=null) {
				error=copierArguments.GetFolderProblem(CodeBase.ProgramNames.ExeFileName);
			}
			if(error!="") {
				MessageBox.Show(error+"\r\n\r\nNothing was copied and no program was closed. Start Open PMS - Dental again: it offers the update again.",
					"Update File Copier",MessageBoxButtons.OK,MessageBoxIcon.Error);
				Environment.ExitCode=2;
				return;
			}
			Application.Run(new FormMain(copierArguments.FolderSource,copierArguments.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture),
				copierArguments.FolderDest,copierArguments.DoKillProcesses,copierArguments.DoLaunchProgram,copierArguments.ServerName,
				copierArguments.DatabaseName,copierArguments.MySqlUser,copierArguments.MySqlPassHash));
		}
	}
}
