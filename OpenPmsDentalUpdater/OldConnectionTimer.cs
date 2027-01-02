// MOVE-PRACTICE (docs/specs/move-an-existing-practice.md, section 4.3): once a day the service has the connection settings tool look whether the old connection that it keeps for the way back has to go.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using CodeBase;

namespace OpenPmsDentalUpdater {
	///<summary>The tool decides and deletes (/forgetold), since it knows the certificate that goes too. The service starts it only where something is kept, so on most computers it does nothing. A day on which the computer
	///was off is made up for at the next start.</summary>
	public sealed class OldConnectionTimer:IDisposable {
		private static readonly TimeSpan _first=TimeSpan.FromMinutes(10);
		private static readonly TimeSpan _period=TimeSpan.FromDays(1);
		private readonly string _folderProgram;
		private readonly Action<string> _actionLog;
		private readonly Func<string,string,int> _funcRun;
		private Timer? _timer;

		///<summary>funcRun: runs a program with its arguments to the end and returns its exit code (the tests give their own).</summary>
		public OldConnectionTimer(string folderProgram,Action<string> actionLog,Func<string,string,int>? funcRun=null) {
			_folderProgram=folderProgram;
			_actionLog=actionLog;
			_funcRun=funcRun??Run;
		}

		public void Start() {
			_timer=new Timer(x => Look(),null,_first,_period);
		}

		///<summary>Never throws: the service goes on without it.</summary>
		public void Look() {
			try {
				if(!Directory.Exists(Path.Combine(_folderProgram,ProgramNames.DbSettingsFolderName,ProgramNames.OldConnectionFolderName))) {
					return;
				}
				string pathTool=Path.Combine(_folderProgram,ProgramNames.DbSettingsExeFileName);
				if(File.Exists(pathTool)) {
					_actionLog("old connection: looked whether it has to go; exit code "+_funcRun(pathTool,"/silent /forgetold"));
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception || ex is InvalidOperationException) {
				_actionLog("old connection: "+ex.GetType().Name+"; tried again tomorrow");
			}
		}

		///<summary>The tool lies in the program folder, where only administrators can write, like the service itself. -1: it didn't end in time.</summary>
		private static int Run(string pathTool,string arguments) {
			using Process? process=Process.Start(new ProcessStartInfo(pathTool,arguments) { UseShellExecute=false,CreateNoWindow=true });
			if(process==null) {
				return -1;
			}
			if(!process.WaitForExit(TimeSpan.FromMinutes(5))) {
				process.Kill();
				return -1;
			}
			return process.ExitCode;
		}

		public void Dispose() {
			_timer?.Dispose();
		}
	}
}
