// THE-SWITCH (docs/specs/api-reads.md, section 11): which areas can be saved and read through the OpenPMS API only together, and that a release with another choice does not start. No setting: it looks at
// what the build was made with, and at nothing else, but for whose the claims are, which is a setting of the practice.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Asked once at the program's start, before anything else (FormOpenDental), and by a test for every build. Each rule is there because the program would otherwise write a table beside the API, stop in the
	///middle of a save, or show what is old without a word.</summary>
	public static class ReleaseCombinations {
		///<summary>The program's exit code when it does not start because of this (after Hl7InterfaceGuard.EXIT_CODE_UPDATE).</summary>
		public const int EXIT_CODE=179;

		///<summary>What is said after the reason when this release is refused although the database has its steps already: the version before stops at them (ForkVersionGuard), so nobody is sent back to it.</summary>
		public const string TextAfterSteps="Once that is done, start Open PMS again. The database is updated already, so the version you had does not open it any more. To work with that version until then, the backup made before the "
			+"update has to be put back: ask your administrator.";

		///<summary>Each is written by a save of another one, so they go on in one release.</summary>
		private static readonly ApiArea[] _arrayTogether=new[] { ApiArea.SetupLists,ApiArea.Procedures,ApiArea.Patients,ApiArea.Appointments,ApiArea.InsuranceSetup,ApiArea.TreatmentPlans,ApiArea.Clinical };

		///<summary>Every area that has saves and that the build decides. The claims' owner is the practice's setting (ClaimsLegacySetting).</summary>
		public static IReadOnlyList<ApiArea> AreasSaved { get; }=Enum.GetValues<ApiArea>().Except(new[] { ApiArea.Claims,ApiArea.ReferenceData,ApiArea.Reports }).ToArray();

		///<summary>Every area that has reads. The preferences are read with the lists, the opt-outs with the patient.</summary>
		public static IReadOnlyList<ApiArea> AreasRead { get; }=Enum.GetValues<ApiArea>().Except(new[] { ApiArea.CommOptOut,ApiArea.PatientMerge,ApiArea.Preferences }).ToArray();

		///<summary>What has to be saved through the API when this area is.</summary>
		private static IEnumerable<ApiArea> GetNeeded(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.SetupLists:
				case ApiArea.Procedures://statements that are deleted write procedures, and one that is completed uses up materials
				case ApiArea.Patients:
				case ApiArea.Appointments:
				case ApiArea.InsuranceSetup:
				case ApiArea.TreatmentPlans:
				case ApiArea.Clinical:
					return _arrayTogether.Append(ApiArea.Statements).Append(ApiArea.Supplies);
				case ApiArea.Preferences://merged definitions, a deleted clearinghouse and merged problems change them
				case ApiArea.TasksCommlog://Add Family and a referral source write commlogs
				case ApiArea.Images://a renamed patient field, a merged image category, a lab's file
					return _arrayTogether;
				case ApiArea.Ledger:
					return _arrayTogether.Append(ApiArea.Accounting);
				case ApiArea.Accounting://deposits and payments write their transactions
					return new[] { ApiArea.Ledger };
				case ApiArea.Security://last, whole: users, providers and clinics are in nearly every other area
					return AreasSaved;
				default:
					return Array.Empty<ApiArea>();
			}
		}

		///<summary>Why this release does not start, for whoever sits there; "" when it does.</summary>
		public static string GetProblemOfRelease() {
			string problem=string.Join("\r\n",new[] { GetProblem(ApiRouting.AreasOfRelease,ApiRouting.AreasReadOfRelease),GetProblemOfSignIn(ApiRouting.AreasReadOfRelease,DomainLogin.IsWindowsAccountsOnlyOfRelease) }
				.Where(x => x!=""));
			return problem=="" ? "" : "This version of Open PMS - Dental is not put together correctly, so it does not start. It has changed nothing. Tell whoever made this version:\r\n\r\n"
				+problem;
		}

		///<summary>What does not go together, a line for each; "" for nothing. The start without a database needs no rule of its own: it comes with the lists (StartWithoutDatabase.IsOn), and they only with all else.
		///</summary>
		public static string GetProblem(IReadOnlyCollection<ApiArea> listAreasSaved,IReadOnlyCollection<ApiArea> listAreasRead) {
			List<string> listProblems=new List<string>();
			AddProblem(listProblems,"Not for the build to decide, or nothing to save",listAreasSaved.Except(AreasSaved));
			AddProblem(listProblems,"Nothing to read",listAreasRead.Except(AreasRead));
			foreach(ApiArea apiArea in listAreasSaved) {
				AddProblem(listProblems,"Saving "+GetText(apiArea)+" through the OpenPMS API also needs the saves of",GetNeeded(apiArea).Except(listAreasSaved));
			}
			if(listAreasRead.Count>0) {
				//A computer that writes a table itself tells nobody (api-reads.md, 4.3); and with the lists the refresh signals end, so nothing would bring a screen up to date that comes from the database.
				AddProblem(listProblems,"Reading through the OpenPMS API also needs the saves of",AreasSaved.Except(listAreasSaved));
				AddProblem(listProblems,"Either every area is read through the OpenPMS API or none. Missing",AreasRead.Except(listAreasRead));
			}
			return string.Join("\r\n",listProblems);
		}

		///<summary>The users in the lists from the API are without their passwords, and whoever signs in with one is checked against them, also when they change it. "" when it goes together.</summary>
		public static string GetProblemOfSignIn(IReadOnlyCollection<ApiArea> listAreasRead,bool isWindowsAccountsOnly) {
			return listAreasRead.Count>0 && !isWindowsAccountsOnly
				? "Reading through the OpenPMS API also needs the sign-in with Windows accounts only (DomainLogin.IsWindowsAccountsOnlyOfRelease): the lists have nobody's password." : "";
		}

		private static void AddProblem(List<string> listProblems,string text,IEnumerable<ApiArea> enumerableAreas) {
			string areas=string.Join(", ",enumerableAreas.Select(GetText));
			if(areas!="") {
				listProblems.Add(text+": "+areas+".");
			}
		}

		private static string GetText(ApiArea apiArea) {
			return ApiRouting.GetAreaText(apiArea)+" ("+apiArea+")";
		}

		///<summary>The API writes the claims' estimates with procedures and insurance plans. While the practice's setting leaves the claims to the program whole, both would write them. The release that saves these areas
		///brings the row that ends it (docs/specs/legacy-claims-sending.md, section 9), so this is a practice whose update was not finished. "" while the setting could not be read: every claim is refused then.</summary>
		public static string GetProblemOfClaims(ClaimsAreaOwner? claimsAreaOwner) {
			return GetProblemOfClaims(claimsAreaOwner,ApiRouting.AreasInThisBuild);
		}

		///<summary>Whether this build takes the claims of every practice to the API, whatever the practice's setting: with these areas the API writes their estimates.</summary>
		public static bool IsClaimsTheApis() {
			return IsClaimsTheApis(ApiRouting.AreasInThisBuild);
		}

		private static bool IsClaimsTheApis(IReadOnlyCollection<ApiArea> listAreasSaved) {
			return _arrayTogether.Any(x => listAreasSaved.Contains(x));
		}

		///<summary>With the areas, for the tests.</summary>
		public static string GetProblemOfClaims(ClaimsAreaOwner? claimsAreaOwner,IReadOnlyCollection<ApiArea> listAreasSaved) {
			if(claimsAreaOwner!=ClaimsAreaOwner.Program || !IsClaimsTheApis(listAreasSaved)) {
				return "";
			}
			return "The update of this practice's database is not finished, so Open PMS does not start: the setting Legacy Open Dental claims still has the form of an earlier version, in which the program and the OpenPMS "
				+"API would both write the claims. Ask your administrator to finish the update.";
		}
	}
}
