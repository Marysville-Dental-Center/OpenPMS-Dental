// The settings of a measurement, from the environment: OPMS_PERF=1 turns the measurements on, OPMS_PERF_OUT is the folder of the results.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PerfTests {
	public static class PerfEnv {
		public const string VARIABLE_ON="OPMS_PERF";
		public const string VARIABLE_OUT="OPMS_PERF_OUT";
		///<summary>The folder of the program to start instead of the repository's Debug output: a copy published another way (ReadyToRun).</summary>
		public const string VARIABLE_PROGRAM="OPMS_PERF_PROGRAM";
		///<summary>A word that goes into the results' file names, to tell runs apart.</summary>
		public const string VARIABLE_LABEL="OPMS_PERF_LABEL";
		///<summary>How often MeasureTimes repeats the start of the program (default 1).</summary>
		public const string VARIABLE_RUNS="OPMS_PERF_RUNS";

		public static void RequireOn() {
			if(Environment.GetEnvironmentVariable(VARIABLE_ON)!="1") {
				Assert.Inconclusive("Measurements are opt-in: set "+VARIABLE_ON+"=1 and "+VARIABLE_OUT+" to a folder for the results.");
			}
			if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(VARIABLE_OUT))) {
				Assert.Inconclusive("Set "+VARIABLE_OUT+" to a folder for the results.");
			}
			Directory.CreateDirectory(OutFolder);
		}

		public static string OutFolder {
			get { return Path.GetFullPath(Environment.GetEnvironmentVariable(VARIABLE_OUT)); }
		}

		public static string Label {
			get { return Environment.GetEnvironmentVariable(VARIABLE_LABEL)??""; }
		}

		public static int Runs {
			get { return int.TryParse(Environment.GetEnvironmentVariable(VARIABLE_RUNS),out int runs) && runs>0 ? runs : 1; }
		}

		public static string GetOutFile(string name) {
			return Path.Combine(OutFolder,(Label=="" ? "" : Label+"-")+name);
		}

		///<summary>The repository's root: the first folder above the test's own that holds OpenDental.sln.</summary>
		public static string Root {
			get {
				DirectoryInfo directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
				while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"OpenDental.sln"))) {
					directoryInfo=directoryInfo.Parent;
				}
				return directoryInfo?.FullName??throw new DirectoryNotFoundException("OpenDental.sln was not found above "+AppContext.BaseDirectory);
			}
		}

		public static string ProgramFolder {
			get {
				string folder=Environment.GetEnvironmentVariable(VARIABLE_PROGRAM);
				return string.IsNullOrEmpty(folder) ? Path.Combine(Root,"OpenPmsDental","bin","Debug") : Path.GetFullPath(folder);
			}
		}
	}
}
