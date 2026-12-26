// Images that a practice keeps in the database, as base64 in a column of their row (DataStorageType.InDatabase). MariaDB cuts what doesn't fit into a column
// without an error, because the program's sessions have a blank sql_mode, so every file gets its base64 here, which refuses one that is too large before
// anything is stored, and every base64 is read here, which says when it was cut (docs/specs/api-images-forms.md, bug 75).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>A file that is not stored because it is too large, or one that was cut when it was stored. The message is for staff, without the file's name.</summary>
	public class ImageInDatabaseException:ODException {
		public ImageInDatabaseException(string message):base(message) {
		}
	}

	///<summary>The columns: eobattach.RawBase64 is a text and document.RawBase64 a mediumtext; both belong to Open Dental and stay as they are. ehramendment.RawBase64 is a
	///longtext, larger than any string.</summary>
	public static class ImagesInDatabase {
		public const int MAX_LENGTH_EOB=65535;
		public const int MAX_LENGTH_DOCUMENT=16777215;

		///<summary>The largest file whose base64, four characters for each three bytes, fits into a column of that length.</summary>
		public static int GetMaxBytes(int maxLength) {
			return maxLength/4*3;
		}

		///<summary>Throws an ImageInDatabaseException when the file doesn't fit into eobattach.RawBase64.</summary>
		public static string ToRawBase64Eob(byte[] arrayBytes) {
			return ToRawBase64(arrayBytes,Lans.g("ImageStore","This EOB"),MAX_LENGTH_EOB);
		}

		///<summary>Throws an ImageInDatabaseException when the file doesn't fit into document.RawBase64.</summary>
		public static string ToRawBase64Document(byte[] arrayBytes) {
			return ToRawBase64(arrayBytes,Lans.g("ImageStore","This image or document"),MAX_LENGTH_DOCUMENT);
		}

		private static string ToRawBase64(byte[] arrayBytes,string what,int maxLength) {
			int maxBytes=GetMaxBytes(maxLength);
			if(arrayBytes.Length>maxBytes) {
				throw new ImageInDatabaseException(what+" "+Lans.g("ImageStore","is too large to be stored")+": "+GetSize(arrayBytes.Length,isRoundedUp:true)+". "
					+Lans.g("ImageStore","With the images in the database, it can have at most")+" "+GetSize(maxBytes,isRoundedUp:false)+". "
					+Lans.g("ImageStore","Nothing was stored. Scan it smaller (a lower resolution or quality, black and white, fewer pages), or keep the images in a folder (Setup, Advanced Setup, Data Paths)."));
			}
			return Convert.ToBase64String(arrayBytes);
		}

		///<summary>The bytes of eobattach.RawBase64. Throws an ImageInDatabaseException when it was cut when it was stored.</summary>
		public static byte[] FromRawBase64Eob(string? rawBase64) {
			ThrowIfCutEob(rawBase64);
			return Convert.FromBase64String(rawBase64!);
		}

		///<summary>The bytes of document.RawBase64. Throws an ImageInDatabaseException when it was cut when it was stored.</summary>
		public static byte[] FromRawBase64Document(string? rawBase64) {
			ThrowIfCutDocument(rawBase64);
			return Convert.FromBase64String(rawBase64!);
		}

		public static void ThrowIfCutEob(string? rawBase64) {
			ThrowIfCut(rawBase64,Lans.g("ImageStore","This EOB"),MAX_LENGTH_EOB);
		}

		public static void ThrowIfCutDocument(string? rawBase64) {
			ThrowIfCut(rawBase64,Lans.g("ImageStore","This image or document"),MAX_LENGTH_DOCUMENT);
		}

		///<summary>Whole base64 has a multiple of four characters, which neither column's length is: a value that fills its column to the last character was cut.</summary>
		private static bool IsCut(string? rawBase64,int maxLength) {
			return rawBase64!=null && rawBase64.Length==maxLength;
		}

		private static void ThrowIfCut(string? rawBase64,string what,int maxLength) {
			if(IsCut(rawBase64,maxLength)) {
				throw new ImageInDatabaseException(what+" "+Lans.g("ImageStore","was cut when it was stored, because it was larger than the database can hold")+" ("
					+GetSize(GetMaxBytes(maxLength),isRoundedUp:false)+"). "
					+Lans.g("ImageStore","The rest of it is missing, so it cannot be opened. Scan or import it again, smaller, and delete this one."));
			}
		}

		///<summary>What to show when a file could not be saved: the reason, with the file's name (blank: none, for a scan), when it is too large; else textElse.</summary>
		public static string GetTextNotSaved(Exception ex,string? path,string textElse) {
			if(!(ex is ImageInDatabaseException)) {
				return textElse;
			}
			return string.IsNullOrEmpty(path) ? ex.Message : Path.GetFileName(path)+": "+ex.Message;
		}

		///<summary>With one decimal. Rounded so that a file that is just too large never shows the size of the limit.</summary>
		private static string GetSize(int countBytes,bool isRoundedUp) {
			bool isMB=countBytes>=1024*1024;
			decimal tenths=(decimal)countBytes*10/(isMB ? 1024*1024 : 1024);
			return ((isRoundedUp ? Math.Ceiling(tenths) : Math.Floor(tenths))/10).ToString("0.0")+(isMB ? " MB" : " KB");
		}
	}
}
