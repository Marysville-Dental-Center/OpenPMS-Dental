// Routine maintenance (docs/specs/routine-maintenance.md, "Result fields and validation"): where attachments are stored.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using OpenPmsDentalBusiness.FileIO;

namespace OpenPmsDentalBusiness {
	///<summary>Attachments of maintenance results live in the images folder (A to Z folder, or its cloud equivalent) under
	///Maintenance\&lt;MaintItemNum&gt;\, named yyyyMMdd-HHmmss_&lt;original name&gt;. The recorded value holds the file name only. Files are written
	///and read through the FileAtoZ helpers, so local and cloud storage both work; when images are stored in the database there is no folder and
	///attachments are not available.</summary>
	public static class MaintAttachments {
		///<summary>The folder under the images folder.</summary>
		public const string FOLDER="Maintenance";
		///<summary>Longest original file name kept in the stored name.</summary>
		private const int MAX_NAME_LENGTH=150;

		///<summary>False when the office stores images in the database, so there is no folder to put attachments in.</summary>
		public static bool IsAvailable() {
			return PrefC.AtoZfolderUsed!=DataStorageType.InDatabase;
		}

		///<summary>Whether a file can be added on this computer: it reaches the images folder, or the files go through the OpenPMS API.</summary>
		public static bool CanAdd() {
			return IsAvailable() && (Api.ImagesArea.MaintFiles.IsOn || !string.IsNullOrEmpty(FileAtoZ.GetPreferredAtoZpath()));
		}

		///<summary>The item's folder relative to the images folder: Maintenance\&lt;MaintItemNum&gt;.</summary>
		public static string GetFolderRelative(long maintItemNum) {
			return FileAtoZ.CombinePaths(FOLDER,maintItemNum.ToString(CultureInfo.InvariantCulture));
		}

		///<summary>The item's folder in the images folder. Null when attachments are not available.</summary>
		public static string GetFolder(long maintItemNum) {
			string pathAtoZ=FileAtoZ.GetPreferredAtoZpath();
			if(!IsAvailable() || string.IsNullOrEmpty(pathAtoZ)) {
				return null;
			}
			return FileAtoZ.CombinePaths(pathAtoZ,GetFolderRelative(maintItemNum));
		}

		///<summary>The full path of a stored attachment. Null when attachments are not available, or the stored name is not used (StoredFiles).</summary>
		public static string GetFilePath(long maintItemNum,string fileName) {
			string folder=GetFolder(maintItemNum);
			return StoredFiles.TryGetPath(folder,fileName,"An attachment of MaintItemNum "+maintItemNum.ToString(CultureInfo.InvariantCulture));
		}

		///<summary>The stored name of a file picked at dateTime: yyyyMMdd-HHmmss_ and the original name, with characters a file name cannot hold
		///replaced by '_' and the name shortened to 150 characters (keeping the extension).</summary>
		public static string MakeFileName(string pathOriginal,DateTime dateTime) {
			//The last part of the path, without Path.GetFileName, which throws on characters a path cannot hold.
			string name=pathOriginal??"";
			int indexSeparator=Math.Max(name.LastIndexOf('\\'),name.LastIndexOf('/'));
			if(indexSeparator>=0) {
				name=name.Substring(indexSeparator+1);
			}
			char[] arrayInvalid=Path.GetInvalidFileNameChars();
			name=new string(name.Select(x => arrayInvalid.Contains(x) ? '_' : x).ToArray()).Trim();
			if(name=="") {
				name="attachment";
			}
			if(name.Length>MAX_NAME_LENGTH) {
				string extension=Path.GetExtension(name);
				if(extension.Length>20) {
					extension="";
				}
				name=Path.GetFileNameWithoutExtension(name);
				name=name.Substring(0,Math.Max(1,MAX_NAME_LENGTH-extension.Length))+extension;
			}
			return dateTime.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"_"+name;
		}

		#region Step pictures (MAINT-2)
		///<summary>The folder of an item's step pictures, under the item's folder.</summary>
		public const string FOLDER_STEPS="Steps";
		///<summary>The largest step picture accepted, in bytes (20 MB).</summary>
		public const long PICTURE_BYTES_MAX=20L*1024*1024;
		///<summary>The picture types accepted, by extension (lower case).</summary>
		public static readonly string[] ArrayPictureExtensions={ ".jpg",".jpeg",".png",".bmp",".gif" };

		///<summary>The item's step picture folder in the images folder: Maintenance\&lt;MaintItemNum&gt;\Steps. Null when attachments are not
		///available.</summary>
		public static string GetStepPictureFolder(long maintItemNum) {
			string folder=GetFolder(maintItemNum);
			if(folder==null) {
				return null;
			}
			return FileAtoZ.CombinePaths(folder,FOLDER_STEPS);
		}

		///<summary>The full path of a step's picture. Null when attachments are not available, the step has no picture, or the stored name is not
		///one this class makes (IsPictureFileNameSafe), so a path never leaves the item's folder.</summary>
		public static string GetStepPicturePath(long maintItemNum,string fileName) {
			if(!IsPictureFileNameSafe(fileName)) {
				return null;
			}
			string folder=GetStepPictureFolder(maintItemNum);
			if(folder==null) {
				return null;
			}
			return FileAtoZ.CombinePaths(folder,fileName);
		}

		///<summary>True when a character may be in a step picture's stored name: a letter, a digit, a space, '-', '_' or '.'.</summary>
		private static bool IsPictureNameChar(char c) {
			return char.IsLetterOrDigit(c) || c==' ' || c=='-' || c=='_' || c=='.';
		}

		///<summary>True when the stored name of a step picture is safe to put in a path: not empty, at most 255 characters, only letters, digits,
		///spaces, '-', '_' and '.', not "." or "..", and an accepted picture extension.</summary>
		public static bool IsPictureFileNameSafe(string fileName) {
			if(string.IsNullOrWhiteSpace(fileName) || fileName.Length>255 || fileName.Trim('.')=="" || !fileName.All(IsPictureNameChar)) {
				return false;
			}
			return ArrayPictureExtensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());
		}

		///<summary>The stored name of a step picture picked at dateTime: yyyyMMdd-HHmmss_ and the original name reduced to letters, digits, spaces,
		///'-', '_' and '.' (other characters become '_'), shortened to 150 characters keeping the extension.</summary>
		public static string MakeStepPictureFileName(string pathOriginal,DateTime dateTime) {
			string fileName=MakeFileName(pathOriginal,dateTime);
			return new string(fileName.Select(x => IsPictureNameChar(x) ? x : '_').ToArray());
		}

		///<summary>Why a file cannot be a step picture, by its name and size, or null: an accepted type (.jpg, .jpeg, .png, .bmp, .gif) and at most
		///20 MB, not empty. GetPictureContentError checks that it opens as a picture.</summary>
		public static string GetPictureFileError(string pathOriginal,long length) {
			string extension=Path.GetExtension(pathOriginal??"").ToLowerInvariant();
			if(!ArrayPictureExtensions.Contains(extension)) {
				return Lans.g("MaintAttachments","Please choose a picture: a .jpg, .jpeg, .png, .bmp or .gif file.");
			}
			if(length<=0) {
				return Lans.g("MaintAttachments","The file is empty.");
			}
			if(length>PICTURE_BYTES_MAX) {
				return Lans.g("MaintAttachments","The picture is larger than 20 MB. Please choose a smaller one.");
			}
			return null;
		}

		///<summary>Why the bytes are not a picture, or null when they open as one (decoded once, with the image data checked).</summary>
		public static string GetPictureContentError(byte[] arrayBytes) {
			if(arrayBytes==null || arrayBytes.Length==0) {
				return Lans.g("MaintAttachments","The file is empty.");
			}
			try {
				using MemoryStream memoryStream=new MemoryStream(arrayBytes,writable:false);
				using System.Drawing.Image image=System.Drawing.Image.FromStream(memoryStream,useEmbeddedColorManagement:false,validateImageData:true);
				if(image.Width<1 || image.Height<1) {
					return Lans.g("MaintAttachments","The file does not open as a picture.");
				}
			}
			catch(ArgumentException) {
				return Lans.g("MaintAttachments","The file does not open as a picture.");
			}
			catch(System.Runtime.InteropServices.ExternalException) {
				return Lans.g("MaintAttachments","The file does not open as a picture.");
			}
			catch(OutOfMemoryException) {
				return Lans.g("MaintAttachments","The file does not open as a picture.");
			}
			return null;
		}
		#endregion Step pictures (MAINT-2)
	}
}
