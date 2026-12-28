// The two databases of the service's kit: A for the program's own way, B with the service on it (docs/specs/api-trial.md, sections 2 and 11).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MySqlConnector;

namespace ApiTrialTests {
	public sealed class KitPair:ITrialPair {
		private static readonly TimeSpan _timeSpanResetLimit=TimeSpan.FromMinutes(5);
		private static readonly TimeSpan _timeSpanClocksApart=TimeSpan.FromSeconds(2);
		public TrialDatabaseAddress AddressA { get; }
		public TrialDatabaseAddress AddressB { get; }
		public string FolderA { get; }
		public string FolderB { get; }
		public TrialMail? Mail { get; }
		public bool IsRouted => true;

		///<summary>Starts with a reset: nobody knows what the last run left.</summary>
		public KitPair(TrialSettings trialSettings) {
			AddressA=trialSettings.DatabaseDirect;
			AddressB=trialSettings.DatabaseRouted;
			FolderA=trialSettings.FolderImagesDirect;
			FolderB=trialSettings.FolderImagesRouted;
			Mail=trialSettings.Mail;
			Reset(Array.Empty<string>());
		}

		///<summary>The kit puts back all three databases, the service's own too, whatever changed.</summary>
		public void Reset(IEnumerable<string> tablesChanged) {
			TrialGuard.CheckMarks(AddressA,AddressB);
			RunReset();
			TrialGuard.CheckPair(AddressA,AddressB);
			CheckClock(AddressA);
			CheckClock(AddressB);
			KeyNumbers.SetApart(AddressA,AddressB);
			ExportSetting.Prepare(AddressA);
			ExportSetting.Prepare(AddressB);
			CheckFolder(AddressA,FolderA);
			CheckFolder(AddressB,FolderB);
			ImageFolders.Prepare(FolderA);//the reset has emptied both
			ImageFolders.Prepare(FolderB);
		}

		public void Dispose() {
			//TrialRun leaves both as at the start.
		}

		private static void RunReset() {
			string? command=Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_RESET);
			if(string.IsNullOrEmpty(command)) {
				throw new TrialRefusedException("Set "+TrialSettings.VARIABLE_RESET+" to the command that resets the service's kit.");
			}
			//A batch file's rules for quotes and percent signs are not those of a command line, so the command goes as it is.
			ProcessStartInfo processStartInfo=new ProcessStartInfo("cmd.exe","/d /s /c \""+command+"\"") { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
				RedirectStandardInput=true,WorkingDirectory=Environment.SystemDirectory };//what the command leaves running (the kit) must not hold the test folder
			StringBuilder stringBuilder=new StringBuilder();
			void Keep(object sender,DataReceivedEventArgs e) {
				lock(stringBuilder) {
					stringBuilder.AppendLine(e.Data);
				}
			}
			using Process process=Process.Start(processStartInfo)!;
			process.StandardInput.Close();
			process.OutputDataReceived+=Keep;
			process.ErrorDataReceived+=Keep;
			process.BeginOutputReadLine();
			process.BeginErrorReadLine();
			if(!process.WaitForExit((int)_timeSpanResetLimit.TotalMilliseconds)) {
				process.Kill(entireProcessTree:true);
				throw new TimeoutException("The kit was not reset within "+_timeSpanResetLimit.TotalMinutes.ToString(CultureInfo.InvariantCulture)+" minutes.");
			}
			if(process.ExitCode!=0) {
				lock(stringBuilder) {
					throw new InvalidOperationException("The kit's reset ended with "+process.ExitCode.ToString(CultureInfo.InvariantCulture)+": "
						+string.Join(" | ",stringBuilder.ToString().Split('\n').Select(x => x.Trim()).Where(x => x!="").TakeLast(5)));
				}
			}
		}

		///<summary>Each side writes its files into the folder that its own database names, and nowhere else.</summary>
		private static void CheckFolder(TrialDatabaseAddress trialDatabaseAddress,string folder) {
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT ValueString FROM preference WHERE PrefName='DocPath'",mySqlConnection);
			string docPath=Convert.ToString(mySqlCommand.ExecuteScalar(),CultureInfo.InvariantCulture)??"";
			if(!string.Equals(docPath.TrimEnd('\\'),folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)) {
				throw new TrialRefusedException("The image folder that "+trialDatabaseAddress.Name+" names is not the one of the settings.");
			}
			if(!Directory.Exists(folder)) {
				throw new TrialRefusedException("The image folder of "+trialDatabaseAddress.Name+" is not there.");
			}
		}

		///<summary>The database's clock against this computer's, the time of day too: both sides write both. (The kit compares the service's.)</summary>
		private static void CheckClock(TrialDatabaseAddress trialDatabaseAddress) {
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT NOW(6)",mySqlConnection);
			DateTime dateTimeDatabase=Convert.ToDateTime(mySqlCommand.ExecuteScalar(),CultureInfo.InvariantCulture);
			if((dateTimeDatabase-DateTime.Now).Duration()>_timeSpanClocksApart) {
				throw new TrialRefusedException("The clock of "+trialDatabaseAddress.Name+" says "+dateTimeDatabase.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+", this computer's "
					+DateTime.Now.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+": times could not be compared.");
			}
		}
	}
}
