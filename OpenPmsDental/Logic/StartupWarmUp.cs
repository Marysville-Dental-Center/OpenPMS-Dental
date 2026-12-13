// PERF-FIX (docs/specs/performance-fixes.md, 3.2): what the start-up's version checks read from the program's own files and types, computed on a
// background thread while the main window is made: the release identity (the hash of the program's files), the fork migration steps, the
// migration runner and the fork tables. Each is kept by its own class, once per process and thread-safe; the checks call the same methods as
// before and find the result ready, or compute it themselves on the UI thread when the warm-up has not got there. Nothing waits for this thread,
// and nothing here writes: the version guard still runs before the first write.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace OpenPmsDental {
	public static class StartupWarmUp {
		public const string LOG_FOLDER="Startup";

		///<summary>The parts, in the order the start-up needs them.</summary>
		public static List<(string Name,Action Action)> GetParts() {
			return new List<(string Name,Action Action)> {
				("the release identity",() => ForkReleases.GetRunningIdentity()),
				("the fork migration steps",() => ForkMigrationRunner.GetSteps()),
				("the fork migration runner",() => { _=ForkMigrationHandOff.Runner; }),
				("the fork tables",() => ForkTables.GetSets()),
			};
		}

		///<summary>Starts the warm-up on a background thread and returns at once. Never waited for.</summary>
		public static Thread Start(Action<string>? actionLog=null) {
			Thread thread=new Thread(() => Run(GetParts(),actionLog??(x => Logger.WriteLine(x,LOG_FOLDER))));
			thread.Name="StartupWarmUp";
			thread.IsBackground=true;
			thread.Priority=ThreadPriority.BelowNormal;
			thread.Start();
			return thread;
		}

		///<summary>Runs each part. A part that throws is logged (its exception type and message, no patient data: these read the program's own files)
		///and left to the start-up, which computes it again and reports the problem where it always has. The other parts still run.</summary>
		public static void Run(List<(string Name,Action Action)> listParts,Action<string> actionLog) {
			foreach((string Name,Action Action) part in listParts) {
				try {
					part.Action();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					//Any failure here is the start-up's to report: it calls the same method on the UI thread and shows what it threw.
					actionLog("Start-up warm-up: "+part.Name+" was not computed ahead ("+ex.GetType().Name+": "+ex.Message+"); the start-up computes it.");
				}
			}
		}
	}
}
