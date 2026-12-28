// Reads what an action changed in one side's image folder, beside DatabaseWatcher.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace ApiTrialTests {
	public sealed class FileWatcher {
		///<summary>The program makes them for itself, when it shows an image.</summary>
		private const string THUMBNAILS="Thumbnails";
		private readonly string _folder;
		private IReadOnlyDictionary<string,string> _dictFiles;

		public FileWatcher(string folder) {
			_folder=folder;
			_dictFiles=ReadFiles();
		}

		///<summary>The files before and now. From here on, now is before.</summary>
		public void AddChanges(SideResult sideResult) {
			sideResult.FolderFiles=_folder;
			sideResult.FilesBefore=_dictFiles;
			sideResult.FilesAfter=_dictFiles=ReadFiles();
		}

		///<summary>After a reset.</summary>
		public void ReadAgain() {
			_dictFiles=ReadFiles();
		}

		///<summary>By the path from the image folder, with / between its parts: the length and the SHA-256.</summary>
		private IReadOnlyDictionary<string,string> ReadFiles() {
			Dictionary<string,string> dictFiles=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string path in Directory.EnumerateFiles(_folder,"*",SearchOption.AllDirectories)) {
				string[] arrayParts=Path.GetRelativePath(_folder,path).Split(Path.DirectorySeparatorChar);
				if(!arrayParts.SkipLast(1).Contains(THUMBNAILS,StringComparer.OrdinalIgnoreCase) && arrayParts.Last()!=ImageFolders.FILE_KEEP) {
					byte[] arrayBytes=ReadFile(path);
					dictFiles[string.Join("/",arrayParts)]=Describe(arrayBytes);
				}
			}
			return dictFiles;
		}

		public static string Describe(byte[] arrayBytes) {
			if(DicomBytes.TryGetWithoutItsOwn(arrayBytes,out byte[] arrayRest,out bool isOneNumber)) {
				return DescribeBytes(arrayRest)+" of a DICOM file, but for its number and time"+(isOneNumber ? "" : "; its header and its data have not the same number");
			}
			return DescribeBytes(arrayBytes);
		}

		private static string DescribeBytes(byte[] arrayBytes) {
			return arrayBytes.Length.ToString(CultureInfo.InvariantCulture)+" bytes, SHA-256 "+Convert.ToHexString(SHA256.HashData(arrayBytes)).Substring(0,16);
		}

		///<summary>Somebody may still be closing it.</summary>
		private static byte[] ReadFile(string path) {
			for(int i=0;;i++) {
				try {
					return File.ReadAllBytes(path);
				}
				catch(IOException) when(i<20) {
					Thread.Sleep(100);
				}
			}
		}
	}

	///<summary>The image folders of the two sides, empty as after a reset but for the folders the program looks for.</summary>
	public static class ImageFolders {
		///<summary>In each folder, so that it is not empty: a clean-up of the temporary files takes empty folders away, also under a run.</summary>
		public const string FILE_KEEP="opms-api-trial-keep.txt";

		public static void Prepare(string folder) {
			foreach(string name in new[] { "A","EOBs","Amendments" }) {//a folder without A is none for the program (FileAtoZ.GetValidPathFromString)
				Directory.CreateDirectory(Path.Combine(folder,name));
				File.WriteAllText(Path.Combine(folder,name,FILE_KEEP),"The trial's image folder.");
			}
		}
	}
}
