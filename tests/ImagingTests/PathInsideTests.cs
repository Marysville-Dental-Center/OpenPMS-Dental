// CodeBase.PathInside: which names are the name of a file, and which paths are inside their folder. No disk, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingTests {
	[TestClass]
	public class PathInsideTests {
		///<summary>Names the program, Open Dental and other programs give to files and to patients' folders.</summary>
		internal static readonly string[] ArrayNames=new[] { "AimgSynthetic1234.jpg","M\u00FCller\u00D8\u5C7112.png","Scan (2).pdf","a..b.jpg","..a.jpg","a.jpg...",".jpg","_12_a.png"," a.jpg","a b.c.d.dcm",
			"20260302_101112_55.jpg","a_t.jpg","Mount12.jpg","NULL1.jpg","CONNOR7.jpg","COM10.jpg","COM.jpg","LPT0.jpg","a-CON.jpg","AUXa","PRN1.pdf","a&b's #1,=~!+[x]{y}@$%^.jpg",
			new string('n',255) };
		internal static readonly string[] ArrayNotNames=new[] { ".","..","...",". .",".. "," ","a/b.jpg","a\\b.jpg","/a.jpg","\\a.jpg","a.jpg\\","a.jpg/","..\\a.jpg","../a.jpg","C:a.jpg","C:\\a.jpg",
			"\\\\server.example.com\\share\\a.jpg","a.jpg:b","a\tb.jpg","a\nb.jpg","NUL","nul.jpg","Con.tar.gz","COM1","lpt9.jpg"," AUX .jpg","COM\u00B2.jpg","CONIN$" };

		[TestMethod]
		public void IsFileName_TheNamesOfFiles() {
			foreach(string name in ArrayNames) {
				Assert.IsTrue(PathInside.IsFileName(name),name);
			}
			foreach(string? name in ArrayNotNames.Append("").Append(null)) {
				Assert.IsFalse(PathInside.IsFileName(name),name);
				Assert.IsNull(PathInside.GetFilePath("C:\\Images",name),name);
			}
		}

		[TestMethod]
		public void GetFilePath_KeepsTheSpellingOfTheFolder() {
			foreach(string folder in new[] { "C:\\Images","C:\\Images\\","\\\\server.example.com\\share\\Images","\\\\server.example.com\\share\\Images\\","\\\\server.example.com\\share","C:/Images/","C:\\",
				"/Images/A/Aimg1","Images\\A","C:\\Images\\..\\Images" }) {
				foreach(string name in ArrayNames) {
					Assert.AreEqual(ODFileUtils.CombinePaths(folder,name),PathInside.GetFilePath(folder,name),folder);
				}
			}
			Assert.IsNull(PathInside.GetFilePath("","a.jpg"));
			Assert.IsNull(PathInside.GetFilePath(null,"a.jpg"));
		}

		///<summary>Letters, images of sheets and claim forms, the wiki: a person may keep them in a folder of their own under the program's.</summary>
		[TestMethod]
		public void GetPathBelow_TakesFoldersOfTheirOwn() {
			foreach(string name in ArrayNames.Concat(new[] { "sub\\a.jpg","sub/a.jpg","A.rvg\\A0000012","A.rvg\\A0000012\\","MedLabHL7\\Processed\\in 1.txt" })) {
				Assert.AreEqual(ODFileUtils.CombinePaths("C:\\Images\\",name),PathInside.GetPathBelow("C:\\Images\\",name),name);
			}
			foreach(string name in ArrayNotNames.Where(x => x.IndexOfAny(new[] { '\\','/' })<0).Concat(ArrayNotNamesBelow)) {
				Assert.IsNull(PathInside.GetPathBelow("C:\\Images",name),name);
			}
			Assert.IsNull(PathInside.GetPathBelow("","a.jpg"));
		}

		internal static readonly string[] ArrayNotNamesBelow=new[] { "\\a.jpg","/a.jpg","..\\a.jpg","sub/../a.jpg","sub\\..\\..\\a.jpg","sub\\.\\a.jpg","sub\\\\a.jpg","C:\\a.jpg","sub\\a.jpg:b",
			"\\\\server.example.com\\share\\a.jpg","NUL\\a.jpg","sub/COM1.jpg","\\","sub\\ \\a.jpg" };

		[TestMethod]
		public void IsAttachName_InTheFolderOrInAndOut() {
			foreach(string name in ArrayNames) {
				Assert.IsTrue(StoredFiles.IsAttachName(name) && StoredFiles.IsAttachName("In\\"+name) && StoredFiles.IsAttachName("Out/"+name) && StoredFiles.IsAttachName("out\\"+name),name);
				Assert.IsFalse(StoredFiles.IsAttachName("Sent\\"+name) || StoredFiles.IsAttachName("In\\Out\\"+name) || StoredFiles.IsAttachName("\\"+name),name);
			}
			foreach(string name in ArrayNotNames.Concat(new[] { "","..\\In\\a.jpg" })) {
				Assert.IsFalse(StoredFiles.IsAttachName(name) || StoredFiles.IsAttachName("In\\"+name),name);
			}
		}

		[TestMethod]
		public void GetPath_TakesARelativePathInside() {
			Assert.AreEqual("C:\\Images\\MedLabHL7\\in.txt",PathInside.GetPath("C:\\Images\\","MedLabHL7/in.txt"));
			Assert.AreEqual("C:\\Images\\in.txt",PathInside.GetPath("C:\\Images","sub\\..\\in.txt"));
			foreach(string relative in new[] { "","..\\in.txt","sub/../../in.txt","..\\ImagesOther\\in.txt","C:in.txt","\\in.txt","sub\\..","in.txt:b","a<b" }) {
				Assert.IsNull(PathInside.GetPath("C:\\Images",relative),relative);
			}
		}

		///<summary>The log says which record, never the name; a blank name is no file and no line.</summary>
		[TestMethod]
		public void TheLogHasTheNumberAndNotTheName() {
			List<string> listLines=new List<string>();
			foreach(string name in ArrayNotNames.Where(x => x.Trim()!="")) {
				Assert.IsNull(StoredFiles.TryGetPath("C:\\Images",name,"DocNum 4711",x => listLines.Add(x)));
				StringAssert.StartsWith(listLines.Last(),"DocNum 4711: ");
				Assert.IsFalse(name.Length>3 && listLines.Last().Contains(name),name);
			}
			int count=listLines.Count;
			Assert.AreEqual(ArrayNotNames.Count(x => x.Trim()!=""),count);
			Assert.IsNull(StoredFiles.TryGetPath("C:\\Images","","DocNum 4711",x => listLines.Add(x)));
			Assert.AreEqual(Path.Combine("C:\\Images","a.jpg"),StoredFiles.TryGetPath("C:\\Images","a.jpg","DocNum 4711",x => listLines.Add(x)));
			Assert.AreEqual(count,listLines.Count);
		}
	}
}
