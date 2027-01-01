// The program's own process, started by ProgramProcess, in a build that works through the OpenPMS API only: .NET calls this before the program's Main, and the program then starts on the scratch database as the releases
// before did (WinChkEnv.VARIABLE_DIRECT). The program itself has nothing for it: DOTNET_STARTUP_HOOKS names this assembly, for that one process. The rule for its name and place (no namespace) is .NET's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using WindowChecksTests;

internal class StartupHook {
	public const string VARIABLE="DOTNET_STARTUP_HOOKS";

	public static void Initialize() {
		Environment.SetEnvironmentVariable(VARIABLE,null);//not for what the program starts
		StartOnDatabaseWhereAsked();
	}

	///<summary>In this process only.</summary>
	public static void StartOnDatabaseWhereAsked() {
		if(Environment.GetEnvironmentVariable(WinChkEnv.VARIABLE_DIRECT)!="1") {
			return;
		}
		OpenPmsDentalTests.TestAreas.SetAsBefore();//with it goes the sign-in with Windows accounts only (DomainLogin)
		OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
	}
}
