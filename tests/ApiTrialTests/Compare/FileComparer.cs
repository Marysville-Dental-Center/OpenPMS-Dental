// The files under the two image folders, after the rows are paired (docs/specs/api-trial.md, 4.4). The two sides may name a file as they like: a file has its partner through
// the row that names it, and then its bytes, and whether it is there at all, must be the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ApiTrialTests {
	public sealed class FileComparer {
		///<summary>In Difference.Table, for a file that no row names.</summary>
		public const string NOBODYS="file";
		public const string COLUMN="FileName";
		private const string NO_FILE="no file";
		private const string DOCUMENT="document";
		private const string PATIENT="patient";
		///<summary>The tables whose rows name a file, the folder it is in (a document's is its patient's) and the column with its name.</summary>
		private static readonly Dictionary<string,(string Folder,string Column)> _dictTables=new Dictionary<string,(string Folder,string Column)>(StringComparer.Ordinal) { { DOCUMENT,("",COLUMN) },
			{ "eobattach",("EOBs",COLUMN) },{ "ehramendment",("Amendments",COLUMN) },{ "claimattach",("EmailAttachments","ActualFileName") },{ "emailattach",("EmailAttachments","ActualFileName") } };
		///<summary>The tables whose rows name a file, and the column with its name.</summary>
		public static IEnumerable<(string Table,string Column)> Named => _dictTables.Select(x => (x.Key,x.Value.Column));
		public const string LEFT="left";
		private readonly KeyPairs _keyPairs;
		private readonly Func<string,string,bool> _funcIsSameFolder;
		private readonly Func<string,string,bool> _funcIsSamePdfText;
		private readonly List<Difference> _listDifferences=new List<Difference>();
		///<summary>What is no difference, but somebody should know: both sides left a file that no row names.</summary>
		public List<string> Notes { get; }=new List<string>();

		///<summary>What one side's rows say about its files.</summary>
		private sealed class Side {
			public readonly SideResult Result;
			///<summary>By "table key": the path the row names, "" for none; before the action and now.</summary>
			public readonly Dictionary<string,string> Before;
			public readonly Dictionary<string,string> Now;
			public readonly ILookup<string,string> RowsByPath;
			///<summary>Added, changed or deleted.</summary>
			public readonly HashSet<string> Changed;

			public Side(SideResult sideResult) {
				Result=sideResult;
				Now=GetPaths(x => sideResult.FuncGetRows!(x));
				Before=GetPaths(x => sideResult.Before.TryGetValue(x,out TableRows? tableRows) ? tableRows : sideResult.FuncGetRows!(x));
				RowsByPath=Now.Where(x => x.Value!="").ToLookup(x => x.Value,x => x.Key,StringComparer.Ordinal);
				Changed=new HashSet<string>(sideResult.FilesBefore!.Keys.Union(sideResult.FilesAfter!.Keys).Where(x => Describe(sideResult.FilesBefore,x)!=Describe(sideResult.FilesAfter,x)),
					StringComparer.Ordinal);
			}

			public bool IsTouched(string row) {
				return Before.GetValueOrDefault(row)!=Now.GetValueOrDefault(row) || Changed.Contains(Now.GetValueOrDefault(row)??"");
			}

			///<summary>Whether the file that the row named before the action is still there though nothing names it any more.</summary>
			public bool IsLeft(string row) {
				string path=Before[row];
				return path!="" && path!=Now.GetValueOrDefault(row) && !RowsByPath.Contains(path) && Result.FilesAfter!.ContainsKey(path);
			}
		}

		///<summary>funcIsSameFolder: a folder of the direct side and one of the routed side, whose names may have the number of a new patient.</summary>
		///<param name="funcIsSamePdfText">The text of a PDF of the direct side and of one of the routed side, which can hold the time of the print and keys.</param>
		public FileComparer(KeyPairs keyPairs,Func<string,string,bool> funcIsSameFolder,Func<string,string,bool> funcIsSamePdfText) {
			_funcIsSamePdfText=funcIsSamePdfText;
			_keyPairs=keyPairs;
			_funcIsSameFolder=funcIsSameFolder;
		}

		public static bool IsNeeded(SideResult sideResultA,SideResult sideResultB) {
			return new[] { sideResultA,sideResultB }.All(x => x.FilesBefore!=null && x.FilesAfter!=null && x.FuncGetRows!=null)
				&& (sideResultA.AreFilesChanged || sideResultB.AreFilesChanged || _dictTables.Keys.Append(PATIENT).Any(sideResultA.After.ContainsKey));
		}

		private static string GetFolderOfPatient(TableRows? tableRowsPatient,string patNum) {
			string folder=tableRowsPatient!=null && tableRowsPatient.Rows.TryGetValue(patNum,out Row? rowPatient) ? rowPatient.Values[tableRowsPatient.Shape.GetPosition("ImageFolder")]??"" : "";
			return folder=="" ? "" : folder.Substring(0,1).ToUpperInvariant()+"/"+folder;
		}

		///<summary>What is in a document's file now; no bytes when there is none, as ImageStore.GetBytes.</summary>
		public static byte[] ReadDocument(TableShape tableShape,Row row,Func<string,TableRows?> funcGetRows,string folderFiles) {
			string folder=GetFolderOfPatient(funcGetRows(PATIENT),row.Values[tableShape.GetPosition("PatNum")]??"");
			string name=row.Values[tableShape.GetPosition(COLUMN)]??"";
			string path=folderFiles=="" || folder=="" || name=="" ? "" : Path.Combine(folderFiles,folder.Replace('/',Path.DirectorySeparatorChar),name);
			return path!="" && File.Exists(path) ? File.ReadAllBytes(path) : Array.Empty<byte>();
		}

		///<summary>The path of a file from the image folder, as the program makes it (StoredFiles.TryGetPatientFolder).</summary>
		private static Dictionary<string,string> GetPaths(Func<string,TableRows?> funcGetRows) {
			Dictionary<string,string> dictPaths=new Dictionary<string,string>(StringComparer.Ordinal);
			TableRows? tableRowsPatient=funcGetRows(PATIENT);
			foreach((string table,(string folderOfTable,string column)) in _dictTables) {
				TableRows? tableRows=funcGetRows(table);
				if(tableRows==null) {
					continue;
				}
				int positionName=tableRows.Shape.GetPosition(column);
				int positionPatNum=table==DOCUMENT ? tableRows.Shape.GetPosition("PatNum") : -1;
				foreach(Row row in tableRows.Rows.Values) {
					string name=(row.Values[positionName]??"").Replace('\\','/');//an attachment's may begin with a folder
					string folder=folderOfTable;
					if(table==DOCUMENT) {
						folder=GetFolderOfPatient(tableRowsPatient,row.Values[positionPatNum]??"");
					}
					dictPaths[table+" "+row.Key]=name=="" || folder=="" ? "" : folder+"/"+name;
				}
			}
			return dictPaths;
		}

		private static string Describe(IReadOnlyDictionary<string,string> dictFiles,string path) {
			return dictFiles.TryGetValue(path,out string? content) ? content : NO_FILE;
		}

		public List<Difference> Compare(SideResult sideResultA,SideResult sideResultB) {
			Side sideA=new Side(sideResultA);
			Side sideB=new Side(sideResultB);
			HashSet<string> hashSetGivenUpA=new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> hashSetGivenUpB=new HashSet<string>(StringComparer.Ordinal);
			foreach(string rowA in sideA.Before.Keys.Union(sideA.Now.Keys).OrderBy(x => x,StringComparer.Ordinal)) {
				string[] arrayParts=rowA.Split(new[] { ' ' },2);
				string? keyB=_keyPairs.ToB(arrayParts[0],arrayParts[1]);
				string rowB=arrayParts[0]+" "+keyB;
				if(keyB==null || (!sideA.IsTouched(rowA) && !sideB.IsTouched(rowB))) {
					continue;//a row that only one side has is a difference already
				}
				if(sideA.Before.ContainsKey(rowA) && sideB.Before.ContainsKey(rowB) && (sideA.Before[rowA]!=sideA.Now.GetValueOrDefault(rowA) || sideB.Before[rowB]!=sideB.Now.GetValueOrDefault(rowB))) {
					hashSetGivenUpA.Add(sideA.Before[rowA]);
					hashSetGivenUpB.Add(sideB.Before[rowB]);
					if(sideA.IsLeft(rowA)!=sideB.IsLeft(rowB)) {
						Add(arrayParts,keyB,sideA.IsLeft(rowA) ? LEFT : "deleted",sideB.IsLeft(rowB) ? LEFT : "deleted","(the file that the row named before)");
						_listDifferences[_listDifferences.Count-1].FileLeft=sideA.IsLeft(rowA) ? sideA.Before[rowA] : sideB.Before[rowB];
					}
				}
				if(sideA.Now.ContainsKey(rowA) && sideB.Now.ContainsKey(rowB)) {
					CompareFiles(arrayParts,keyB,sideA,sideB,sideA.Now[rowA],sideB.Now[rowB]);
				}
			}
			CompareNobodys(sideA,hashSetGivenUpA,sideB,hashSetGivenUpB);
			return _listDifferences;
		}

		private void Add(string[] arrayRow,string keyB,string valueA,string valueB,string hint) {
			_listDifferences.Add(new Difference(DifferenceKind.File,arrayRow[0],_dictTables[arrayRow[0]].Column,arrayRow[1],keyB,valueA,valueB,hint));
		}

		private void CompareFiles(string[] arrayRow,string keyB,Side sideA,Side sideB,string pathA,string pathB) {
			string contentA=pathA=="" ? "no name" : Describe(sideA.Result.FilesAfter!,pathA);
			string contentB=pathB=="" ? "no name" : Describe(sideB.Result.FilesAfter!,pathB);
			if(contentA!=contentB && !IsSamePdf(arrayRow,GetFullPath(sideA,pathA),GetFullPath(sideB,pathB))) {
				(contentA,contentB)=NameThingsDrawn(contentA,contentB,GetFullPath(sideA,pathA),GetFullPath(sideB,pathB));
				Add(arrayRow,keyB,contentA,contentB,contentA!=NO_FILE && contentB!=NO_FILE ? FileHints.Get(GetFullPath(sideA,pathA),GetFullPath(sideB,pathB))
					: HasInOtherLetters(contentA==NO_FILE ? sideA : sideB,contentA==NO_FILE ? pathA : pathB) ? "(it is there in other capital letters)" : "");
			}
			int countA=sideA.RowsByPath[pathA].Count();
			int countB=sideB.RowsByPath[pathB].Count();
			if(countA!=countB) {
				Add(arrayRow,keyB,"named by "+countA.ToString(CultureInfo.InvariantCulture)+" rows","named by "+countB.ToString(CultureInfo.InvariantCulture)+" rows","");
			}
		}

		///<summary>Two PDFs that are the same but for the time they were made and their own number, or else by their pages and what these say.</summary>
		private bool IsSamePdf(string[] arrayRow,string pathA,string pathB) {
			if(!IsPdf(pathA) || !IsPdf(pathB)) {
				return false;
			}
			if(FileHints.Get(pathA,pathB)==FileHints.SAME_PDF) {
				return true;
			}
			try {
				if(!_funcIsSamePdfText(PdfText.Read(pathA),PdfText.Read(pathB))) {
					return false;
				}
			}
			catch(InvalidDataException) {
				return false;//no PDF, whatever its name says: the bytes decide
			}
			Notes.Add("a PDF was compared by its pages and their text: "+arrayRow[0]+" "+arrayRow[1]);
			return true;
		}

		///<summary>For two PDFs with the same pages and the same text, of which one draws more: "205, 19 things drawn, all else the same" instead of their bytes, so that the difference can be named by itself.</summary>
		private (string contentA,string contentB) NameThingsDrawn(string contentA,string contentB,string pathA,string pathB) {
			if(!IsPdf(pathA) || !IsPdf(pathB)) {
				return (contentA,contentB);
			}
			try {
				string textA=PdfText.Read(pathA);
				string textB=PdfText.Read(pathB);
				return _funcIsSamePdfText(PdfText.WithoutThingsDrawn(textA),PdfText.WithoutThingsDrawn(textB)) ? (PdfText.GetThingsDrawn(textA),PdfText.GetThingsDrawn(textB)) : (contentA,contentB);
			}
			catch(InvalidDataException) {
				return (contentA,contentB);
			}
		}

		private static bool IsPdf(string path) {
			return path.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase) && File.Exists(path);
		}

		private static string GetFullPath(Side side,string path) {
			return side.Result.FolderFiles=="" || path=="" ? "" : Path.Combine(side.Result.FolderFiles,path.Replace('/',Path.DirectorySeparatorChar));
		}

		private static bool HasInOtherLetters(Side side,string path) {
			return side.Result.FilesAfter!.Keys.Any(x => string.Equals(x,path,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>Without a row there is only the folder, the kind of file and what is in it.</summary>
		private void CompareNobodys(Side sideA,HashSet<string> hashSetGivenUpA,Side sideB,HashSet<string> hashSetGivenUpB) {
			//The files of rows that only one side has are nobody's here: they come with the difference of the row.
			List<string> listA=GetNobodys(sideA,hashSetGivenUpA);
			List<string> listB=GetNobodys(sideB,hashSetGivenUpB);
			foreach(string pathA in listA) {
				string? pathB=listB.FirstOrDefault(x => _funcIsSameFolder(GetFolder(pathA),GetFolder(x)) && GetEnding(pathA)==GetEnding(x) && DescribeChange(sideA,pathA)==DescribeChange(sideB,x));
				if(pathB==null) {
					_listDifferences.Add(new Difference(DifferenceKind.File,NOBODYS,"","","",DescribeChange(sideA,pathA)+": "+pathA,"","(no row names it)"));
					continue;
				}
				listB.Remove(pathB);
				Notes.Add("no row names a file, on both sides: "+DescribeChange(sideA,pathA)+": "+pathA);
			}
			_listDifferences.AddRange(listB.Select(x => new Difference(DifferenceKind.File,NOBODYS,"","","","",DescribeChange(sideB,x)+": "+x,"(no row names it)")));
		}

		private static List<string> GetNobodys(Side side,HashSet<string> hashSetGivenUp) {
			return side.Changed.Where(x => !side.RowsByPath.Contains(x) && !hashSetGivenUp.Contains(x) && !side.Result.FilesLeftAllowed.Contains(x)).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		private static string DescribeChange(Side side,string path) {
			string before=Describe(side.Result.FilesBefore!,path);
			string after=Describe(side.Result.FilesAfter!,path);
			return before==NO_FILE ? "added, "+after : after==NO_FILE ? "deleted, "+before : "changed to "+after;
		}

		private static string GetFolder(string path) {
			return path.Contains('/') ? path.Substring(0,path.LastIndexOf('/')) : "";
		}

		///<summary>".jpg"; "" for a name without a dot.</summary>
		public static string GetEnding(string name) {
			return Path.GetExtension(name);
		}
	}
}
