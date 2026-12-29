// READS-FILES (docs/specs/api-practice-files.md): the files of one letter merge on this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>A folder of its own for each merge, below the Windows user's own folders: the data file, which holds one patient's data, and a copy of the template for the word processor to open. So two
	///computers never write the same data file, and none is left in the practice's shared folder. Dispose when the word processor has let go of the files; what it still has open is deleted by the next
	///DeleteLeftovers.</summary>
	public sealed class LetterMergeFiles:IDisposable {
		///<summary>Held open for as long as the folder is in use, so that another window or another copy of the program leaves it alone.</summary>
		private const string LOCK_FILE_NAME="merge.lock";
		private readonly FileStream _fileStreamLock;
		private readonly string? _pathOpened;
		public string FolderPath { get; }
		public string DataPath { get; }
		///<summary>The copy of the template. Blank when none was asked for.</summary>
		public string TemplatePath { get; }="";

		///<summary>bytesTemplate: null when the word processor opens the template itself (pathOpened: the data is kept while that file is open). Throws IOException or UnauthorizedAccessException when the
		///folder can't be written, and ApplicationException when dataFileName is not the name of a file.</summary>
		public LetterMergeFiles(string? dataFileName,string data,string? templateName=null,byte[]? bytesTemplate=null,string? pathOpened=null,string? root=null) {
			_pathOpened=pathOpened;
			FolderPath=Path.Combine(root??GetRoot(),"Merge_"+Guid.NewGuid().ToString("N"));
			string? pathData=PathInside.GetPathBelow(Path.Combine(FolderPath,"Data"),dataFileName??"");
			if(pathData==null) {
				throw new ApplicationException(Lans.g("FormLetterMerges","The data file's name in this letter's setup is not the name of a file."));
			}
			DataPath=pathData;
			Directory.CreateDirectory(Path.GetDirectoryName(DataPath)!);
			_fileStreamLock=new FileStream(Path.Combine(FolderPath,LOCK_FILE_NAME),FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);
			try {
				File.WriteAllText(DataPath,data);
				if(bytesTemplate!=null) {
					string folder=Path.Combine(FolderPath,"Letter");
					Directory.CreateDirectory(folder);
					TemplatePath=Path.Combine(folder,Path.GetFileName((templateName??"").Replace('\\','/')));
					File.WriteAllBytes(TemplatePath,DocxMailMerge.IsSupportedTemplate(TemplatePath) ? DocxMailMerge.RemoveDataSource(bytesTemplate) : bytesTemplate);
				}
			}
			catch(Exception) {
				Dispose();
				throw;
			}
		}

		///<summary>Below the Windows user's local application data; below the temporary folder when there is none.</summary>
		public static string GetRoot() {
			string folder=ProgramNames.GetLocalAppDataFolders(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)).FirstOrDefault()??Path.GetTempPath();
			return Path.Combine(folder,"LetterMerge");
		}

		///<summary>What a word processor's mail merge reads: a line with the names of the fields, then the patient's, with tabs between.</summary>
		public static string GetData(LetterMerge letterMerge,DataTable tableReadable) {
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append(string.Join("\t",letterMerge.Fields.Select(LetterMergesQueries.GetDataFieldName))).Append("\r\n");
			foreach(DataRow row in tableReadable.Rows) {
				stringBuilder.Append(string.Join("\t",row.ItemArray.Select(x => (x?.ToString()??"").Replace("\r","").Replace("\n","").Replace("\t","").Replace("\"","")))).Append("\r\n");
			}
			return stringBuilder.ToString();
		}

		///<summary>A path in this folder, for what the word processor saves.</summary>
		public string GetPathForResult(string fileName) {
			return Path.Combine(FolderPath,fileName);
		}

		public void Dispose() {
			_fileStreamLock.Dispose();
			if(_pathOpened==null || !IsOpen(_pathOpened)) {
				TryDelete(FolderPath);
			}
		}

		///<summary>Deletes the folders of earlier merges that nobody uses any more. Never throws.</summary>
		public static void DeleteLeftovers(string? root=null) {
			List<string> listFolders;
			try {
				root=root??GetRoot();
				if(!Directory.Exists(root)) {
					return;
				}
				listFolders=Directory.GetDirectories(root,"Merge_*").ToList();
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return;//the next time
			}
			foreach(string folder in listFolders) {
				string pathLock=Path.Combine(folder,LOCK_FILE_NAME);
				if(!File.Exists(pathLock) || !IsOpen(pathLock)) {
					TryDelete(folder);
				}
			}
		}

		///<summary>Another program has the file open.</summary>
		private static bool IsOpen(string path) {
			try {
				using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None);
				return false;
			}
			catch(FileNotFoundException) {
				return false;
			}
			catch(DirectoryNotFoundException) {
				return false;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return true;
			}
		}

		private static void TryDelete(string folder) {
			try {
				Directory.Delete(folder,true);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ex.DoNothing();//the word processor still has a file of it open: the next DeleteLeftovers
			}
		}
	}
}
