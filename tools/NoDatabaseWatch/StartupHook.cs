// .NET itself calls it in every process that has this assembly's path in DOTNET_STARTUP_HOOKS (README.md). For tests only; it is no part of the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

///<summary>The name, the empty namespace and Initialize are what .NET looks for.</summary>
internal static class StartupHook {
	public static void Initialize() {
		string folder=Environment.GetEnvironmentVariable(NoDatabaseWatch.Watch.VARIABLE_FOLDER)??"";
		if(folder!="") {
			NoDatabaseWatch.Watch.Start(folder,Environment.GetEnvironmentVariable(NoDatabaseWatch.Watch.VARIABLE_STOP)=="1");
		}
	}
}
