// The trial's end of one side's process (SideHost).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using TestProbeHost;

namespace ApiTrialTests {
	public sealed class SideProcess:IDisposable {
		private readonly ProbeProcess _probeProcess;
		///<summary>For the files of its actions (TrialContext.Folder).</summary>
		private readonly string _folder=Directory.CreateTempSubdirectory("opms-api-trial-side-").FullName;

		///<summary>areasRouted: comma-separated, "" for the program's own way. pathSettings: the settings file of the service that it asks; "" for the one that TrialSettings.VARIABLE_FILE names.</summary>
		public SideProcess(TrialDatabaseAddress trialDatabaseAddress,string areasRouted="",string pathSettings="") {
			_probeProcess=ProbeProcess.Start(Path.GetDirectoryName(typeof(SideHost).Assembly.Location)!,null,typeof(SideHost),TimeSpan.FromMinutes(3));
			try {
				_probeProcess.Call(SideHost.CONNECT,JsonSerializer.Serialize(trialDatabaseAddress),areasRouted,_folder,pathSettings);
			}
			catch(Exception) {
				Dispose();
				throw;
			}
		}

		public void Dispose() {
			_probeProcess.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,recursive:true);
			}
		}

		///<summary>Where an exception that the action ran into came from.</summary>
		public string ErrorOutput => _probeProcess.ErrorOutput;

		public string Call(string command,params string[] arrayArgs) {
			return _probeProcess.Call(command,arrayArgs);
		}

		public ActAnswer Act(string area,string name) {
			return JsonSerializer.Deserialize<ActAnswer>(Call(SideHost.ACT,area,name))!;
		}

		///<summary>meeting: a name that both of the two get, so that their first saves go out at the same moment; "" for as it comes.</summary>
		public ActAnswer Race(string command,string area,string name,string keys,string meeting="") {
			return JsonSerializer.Deserialize<ActAnswer>(Call(command,area,name,keys,meeting))!;
		}
	}
}
