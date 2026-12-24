// The one check of a name that is joined to a folder: a plain file or folder name (IsFileName, GetFilePath), or a relative path such as the one an entry of
// an archive or a stored lab message has (GetPath). ODZip.GetSafeExtractPath, MedLabs.GetMessagePath and the image files (StoredFiles) go through it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;

namespace CodeBase {
	///<summary>Joins a name to a folder only when the result is inside that folder. Nothing here looks at the disk.</summary>
	public static class PathInside {
		///<summary>The .NET Framework's invalid path characters (GetPath).</summary>
		private static readonly char[] _arrayInvalidPathCharsNetFramework=new[] { '"','<','>','|' }
			.Concat(Enumerable.Range(0,32).Select(x => (char)x)).ToArray();
		private static readonly string[] _arrayDeviceNames=new[] { "CON","PRN","AUX","NUL","CONIN$","CONOUT$" };

		///<summary>True for the plain name of one file or folder: not blank, no separator, no ':', no control character, not only dots and spaces, and not a name
		///Windows keeps for a device (NUL, COM1, also with an extension). Everything else a name can hold is allowed: letters of any language, spaces, parentheses, two
		///dots in a row, any length.</summary>
		public static bool IsFileName(string? name) {
			if(string.IsNullOrWhiteSpace(name) || name.Trim(' ','.')=="") {
				return false;
			}
			if(name.Any(x => x=='\\' || x=='/' || x==':' || x<' ')) {
				return false;
			}
			string nameBase=name.Split('.')[0].Trim(' ').ToUpperInvariant();
			if(_arrayDeviceNames.Contains(nameBase)) {
				return false;
			}
			//COM1 to COM9 and LPT1 to LPT9; Windows counts the superscript digits 1 to 3 too.
			return !(nameBase.Length==4 && (nameBase.StartsWith("COM",StringComparison.Ordinal) || nameBase.StartsWith("LPT",StringComparison.Ordinal))
				&& "123456789\u00B9\u00B2\u00B3".Contains(nameBase[3]));
		}

		///<summary>The path of the file fileName in folder, joined as ODFileUtils.CombinePaths joins it, so folder keeps its spelling (a share, a trailing separator,
		///the '/' of cloud storage). Null when fileName is not a plain name (IsFileName), when folder is blank, or when the path is not directly in folder.</summary>
		public static string? GetFilePath(string? folder,string? fileName) {
			if(string.IsNullOrWhiteSpace(folder) || !IsFileName(fileName)) {
				return null;
			}
			string path=ODFileUtils.CombinePaths(folder,fileName);
			return IsInside(folder,path) ? path : null;
		}

		///<summary>As GetFilePath, for a name that may have folders of its own before it (sub\a.png): every part must be a plain name, so there is no "..", no drive
		///and no separator at its start. For a file a person may have put into a folder of their own under folder.</summary>
		public static string? GetPathBelow(string? folder,string? relative) {
			if(string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(relative)
				|| !ODFileUtils.RemoveTrailingSeparators(relative).Split('\\','/').All(x => IsFileName(x)))
			{
				return null;
			}
			string path=ODFileUtils.CombinePaths(folder,relative);
			return IsInside(folder,path) ? path : null;
		}

		///<summary>The full path of relative under folder, or null when that path would not be inside folder: an empty name, an absolute or rooted path, a drive letter
		///or other ':' (alternate data streams), a ".." that climbs out, a name that resolves to the folder itself, or a name that is not a valid path. Both '/' and '\'
		///count as separators.</summary>
		public static string? GetPath(string? folder,string? relative) {
			if(string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(relative)) {
				return null;
			}
			relative=relative.Replace('/','\\');
			if(relative.StartsWith('\\') || relative.Contains(':')) {
				return null;
			}
			//The characters the .NET Framework's Path.GetFullPath refused (its Path.GetInvalidPathChars: '"', '<', '>', '|' and the control
			//characters), so such a name is still refused on .NET, whose GetFullPath takes them (S3b-5).
			if(relative.IndexOfAny(_arrayInvalidPathCharsNetFramework)>=0) {
				return null;
			}
			try {
				if(Path.IsPathRooted(relative)) {
					return null;
				}
				string pathFull=Path.GetFullPath(Path.Combine(GetFolderFull(folder),relative));
				return IsInside(folder,pathFull) ? pathFull : null;
			}
			catch(Exception ex) when(IsPathException(ex)) {
				return null;//Invalid characters or a path that is too long.
			}
		}

		private static string GetFolderFull(string folder) {
			return Path.GetFullPath(folder).TrimEnd('\\','/')+"\\";
		}

		private static bool IsInside(string folder,string path) {
			try {
				string folderFull=GetFolderFull(folder);
				string pathFull=Path.GetFullPath(path);
				return pathFull.Length>folderFull.Length && pathFull.StartsWith(folderFull,StringComparison.OrdinalIgnoreCase);
			}
			catch(Exception ex) when(IsPathException(ex)) {
				return false;
			}
		}

		private static bool IsPathException(Exception ex) {
			return ex is ArgumentException || ex is NotSupportedException || ex is IOException || ex is System.Security.SecurityException;
		}
	}
}
