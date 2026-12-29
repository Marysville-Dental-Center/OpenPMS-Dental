// READS-FILES (docs/specs/api-practice-files.md): a file of the wiki's folder that a page links to, through the OpenPMS API. A link that leads elsewhere is no file of the wiki. The wiki leaves the
// program (docs/specs/wiki-removal.md), so there is no list to choose such a file from.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness {
	public static class WikiFiles {
		private const string FOLDER="Wiki";

		///<summary>The file's name in the wiki's folder, with '/' for a folder below it. Null: the link leads elsewhere.</summary>
		public static string? GetName(string? link) {
			return GetName(link,GetRoots());
		}

		///<summary>roots: the folders that hold the practice's files, as computers write them.</summary>
		public static string? GetName(string? link,IEnumerable<string> enumerableRoots) {
			string target=Tidy(link);
			foreach(string root in enumerableRoots.Select(Tidy).Distinct(StringComparer.OrdinalIgnoreCase)) {
				string prefix=(root=="" ? "" : root+"/")+FOLDER+"/";
				if(!target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) {
					continue;
				}
				string name=target.Substring(prefix.Length);
				return name.Split('/').All(x => PathInside.IsFileName(x)) ? name : null;
			}
			return null;
		}

		///<summary>What the server keeps for the link. name: as GetName. Null: the server isn't asked (IsOn is false, or it doesn't serve the wiki's files), or the link leads elsewhere. Throws ApiException.</summary>
		public static StoredPracticeFile? Get(string? link,out string? name) {
			name=PracticeFiles.IsOn() ? GetName(link) : null;
			return name==null ? null : PracticeFiles.Get(PracticeFolder.Wiki,name);
		}

		private static string Tidy(string? path) {
			return (path??"").Replace('\\','/').Trim('/');
		}

		private static IEnumerable<string> GetRoots() {
			if(CloudStorage.IsCloudStorage) {
				return new[] { CloudStorage.AtoZPath };
			}
			return PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ ? PrefC.GetString(PrefName.DocPath).Split(';').Select(x => x.Trim()).Where(x => x!="") : Array.Empty<string>();
		}
	}
}
