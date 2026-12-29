// UPDATE-API (docs/specs/update-through-api.md, section 3): where the updater reads an update from: the OpenPMS API (ApiReleaseSource, shared with the program) or the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Net.Http;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalUpdater {
	///<summary>Where an update is read from: one source for the whole of it, never a part from each.</summary>
	public static class UpdaterReleaseSources {
		///<summary>Tests only.</summary>
		public static Func<bool>? FuncIsApiAskedOverride;

		///<summary>Off in this build: the release that changes over turns it on, together with the program's reading.</summary>
		public static bool IsApiAsked {
			get { return FuncIsApiAskedOverride?.Invoke()??false; }
		}

		///<summary>The API when it has a release to tell of, or says that there is none. When it has not the operation yet or cannot be reached: the database, where the settings name one. Null: neither.
		///Throws ReleaseBusyException when the service says to come back later: then no other source is asked.</summary>
		public static IUpdaterDatabase? Open(Func<IUpdaterDatabase?> funcOpenApi,Func<IUpdaterDatabase?> funcOpenDatabase) {
			return (IsApiAsked ? funcOpenApi() : null)??funcOpenDatabase();
		}

		///<summary>By the settings of the program folder.</summary>
		public static IUpdaterDatabase? Open(string folderProgram,Action<string> actionLog) {
			return Open(() => ApiUpdaterDatabase.From(ApiReleaseSource.FromProgramFolder(folderProgram,actionLog)),() => {
				MySqlUpdaterDatabase? mySqlUpdaterDatabase=MySqlUpdaterDatabase.FromProgramFolder(folderProgram,out string error);
				if(mySqlUpdaterDatabase==null) {
					actionLog("no database ("+error+")");
				}
				return mySqlUpdaterDatabase;
			});
		}
	}

	///<summary>The service's answer in the place of the updater's rows.</summary>
	public sealed class ApiUpdaterDatabase:IUpdaterDatabase,IDisposable {
		private readonly ApiReleaseSource _apiReleaseSource;

		private ApiUpdaterDatabase(ApiReleaseSource apiReleaseSource) {
			_apiReleaseSource=apiReleaseSource;
		}

		public static ApiUpdaterDatabase? From(ApiReleaseSource? apiReleaseSource) {
			return apiReleaseSource==null ? null : new ApiUpdaterDatabase(apiReleaseSource);
		}

		public string? GetPartBase64(ForkReleasePartTypeNumber partType) {
			return _apiReleaseSource.GetPartBase64(partType);
		}

		public System.Collections.Generic.List<string> GetSegmentsBase64(ForkReleasePartTypeNumber partType) {
			return _apiReleaseSource.GetSegmentsBase64(partType);
		}

		public string GetPref(string prefName) {
			return _apiReleaseSource.GetPref(prefName);
		}

		public bool IsStillPublished(string manifestBase64) {
			return _apiReleaseSource.IsStillPublished(manifestBase64);
		}

		public void Dispose() {
			_apiReleaseSource.Dispose();
		}
	}
}
