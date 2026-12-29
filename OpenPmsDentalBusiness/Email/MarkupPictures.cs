// READS-FILES (docs/specs/api-practice-files.md): the pictures named in the text of an e-mail or a wiki page, through the OpenPMS API or in the program's shared folder.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.FileIO;

namespace OpenPmsDentalBusiness {
	public static class MarkupPictures {
		///<summary>Fetches the pictures of a text beforehand, so that the page is made without asking for each.</summary>
		public static void Load(string? markup,bool isEmail) {
			if(PracticeFiles.IsOn() && !string.IsNullOrEmpty(markup)) {
				PracticeFiles.Load(GetFolder(isEmail),MarkupEdit.GetImageNames(markup).Where(x => IsStored(x)).ToList());
			}
		}

		///<summary>Whether the picture is there. named: what a message calls it, its path in the program's own folder. Throws when that folder can't be used, and ApiException.</summary>
		public static bool IsThere(string name,bool isEmail,out string named) {
			named=name;
			StoredPracticeFile? storedPracticeFile=PracticeFiles.Get(GetFolder(isEmail),name);
			if(storedPracticeFile!=null) {
				return storedPracticeFile.Bytes!=null;
			}
			string? path=StoredFiles.TryGetMarkupImagePath(name,isEmail);
			named=path??name;
			return path!=null && FileAtoZ.Exists(path);
		}

		///<summary>For an e-mail: the picture of that name, which may have folders of its own, or the one directly in the folder that has its last part. False: the program opens its own folder. name and
		///arrayBytes are null when neither is there.</summary>
		internal static bool TryFindForEmail(string nameWritten,out string? name,out byte[]? arrayBytes) {
			name=null;
			arrayBytes=null;
			if(!PracticeFiles.IsOn()) {
				return false;
			}
			string nameLast=nameWritten.Substring(nameWritten.LastIndexOfAny(new[] { '\\','/' })+1);
			foreach(string nameToFind in new[] { nameWritten,nameLast }.Distinct().Where(x => IsStored(x))) {
				StoredPracticeFile? storedPracticeFile=PracticeFiles.Find(PracticeFolder.EmailImages,nameToFind.Replace('\\','/'));
				if(storedPracticeFile==null) {
					return false;
				}
				if(storedPracticeFile.Bytes!=null) {
					name=nameToFind.Replace('/','\\');
					arrayBytes=storedPracticeFile.Bytes;
					break;
				}
			}
			return true;
		}

		///<summary>Not a web address, and each part of it the name of a file: it becomes a file's name on this computer too.</summary>
		private static bool IsStored(string name) {
			return name!="" && !MiscUtils.IsValidHttpUri(name) && name.Split('\\','/').All(x => PathInside.IsFileName(x));
		}

		private static PracticeFolder GetFolder(bool isEmail) {
			return isEmail ? PracticeFolder.EmailImages : PracticeFolder.Wiki;
		}
	}
}
