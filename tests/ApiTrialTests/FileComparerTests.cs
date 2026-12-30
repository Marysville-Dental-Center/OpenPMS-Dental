// The comparison of the files under the two image folders, on rows and files made up here (docs/specs/api-trial.md, 4.4). No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class FileComparerTests {
		private const string BYTES="5 bytes, SHA-256 A";
		private const string BYTES_OTHER="5 bytes, SHA-256 B";
		private static readonly Dictionary<string,TableShape> _dictShapes=new[] {
			new TableShape("patient",new[] { "PatNum","LName","ImageFolder" },new[] { "PatNum" },true),
			new TableShape("document",new[] { "DocNum","PatNum","Description","FileName" },new[] { "DocNum" },true),
			new TableShape("eobattach",new[] { "EobAttachNum","ClaimPaymentNum","FileName" },new[] { "EobAttachNum" },true),
			new TableShape("securitylog",new[] { "SecurityLogNum","PatNum","PermType","LogText" },new[] { "SecurityLogNum" },true),
			new TableShape("claimattach",new[] { "ClaimAttachNum","ClaimNum","ActualFileName" },new[] { "ClaimAttachNum" },true),
		}.ToDictionary(x => x.Name);
		private readonly Side _sideA=new Side("Example7");
		private readonly Side _sideB=new Side("Example7");
		private Comparer _comparer=new Comparer(new ColumnRules(),new KeyPairs());

		///<summary>One side with patient 7: his rows and the files under the image folder, before and after.</summary>
		private sealed class Side {
			private readonly Dictionary<string,List<string?[]>> _dictBefore=_dictShapes.Keys.ToDictionary(x => x,x => new List<string?[]>());
			private readonly Dictionary<string,List<string?[]>> _dictAfter=_dictShapes.Keys.ToDictionary(x => x,x => new List<string?[]>());
			public readonly Dictionary<string,string> FilesBefore=new Dictionary<string,string>(StringComparer.Ordinal);
			public readonly Dictionary<string,string> FilesAfter=new Dictionary<string,string>(StringComparer.Ordinal);

			public Side(string imageFolder) {
				Had("patient","7","Example",imageFolder);
			}

			public Side Had(string table,params string?[] values) {
				_dictBefore[table].Add(values);
				_dictAfter[table].Add(values);
				return this;
			}

			public Side HadFile(string path,string content=BYTES) {
				FilesBefore[path]=content;
				FilesAfter[path]=content;
				return this;
			}

			public Side Adds(string table,params string?[] values) {
				_dictAfter[table].Add(values);
				return this;
			}

			public Side Deletes(string table,string key) {
				_dictAfter[table].RemoveAll(x => x[0]==key);
				return this;
			}

			public Side Writes(string path,string content=BYTES) {
				FilesAfter[path]=content;
				return this;
			}

			public Side Removes(string path) {
				FilesAfter.Remove(path);
				return this;
			}

			public SideResult ToResult(params string[] arrayTables) {
				TableRows MakeRows(Dictionary<string,List<string?[]>> dictRows,string table) {
					return new TableRows(_dictShapes[table],dictRows[table].Select(x => new Row(_dictShapes[table],x)));
				}
				SideResult sideResult=new SideResult { FilesBefore=FilesBefore,FilesAfter=FilesAfter,FuncGetRows=x => _dictShapes.ContainsKey(x) ? MakeRows(_dictAfter,x) : null };
				foreach(string table in arrayTables) {
					sideResult.Add(MakeRows(_dictBefore,table),MakeRows(_dictAfter,table));
				}
				return sideResult;
			}
		}

		///<summary>arrayTables: those that changed on either side, as DatabaseWatcher gives them.</summary>
		private string Compare(params string[] arrayTables) {
			return string.Join("\n",FindDifferences(arrayTables).Select(x => x.Kind+" "+x.Table+"."+x.Column+" ["+x.ValueA+"] ["+x.ValueB+"]"+(x.Hint=="" ? "" : " "+x.Hint)));
		}

		///<summary>filesLeftB: SideResult.FilesLeftAllowed of side B.</summary>
		private List<Difference> FindDifferences(string[] arrayTables,params string[] filesLeftB) {
			ColumnRules columnRules=new ColumnRules();
			columnRules.Add("document","PatNum",new ColumnRule(ColumnKind.Reference,new[] { "patient" }));
			columnRules.Add("document","FileName",new ColumnRule(ColumnKind.FileName));
			columnRules.Add("eobattach","FileName",new ColumnRule(ColumnKind.FileName));
			columnRules.Add("claimattach","ActualFileName",new ColumnRule(ColumnKind.FileName));
			columnRules.Add("securitylog","LogText",new ColumnRule(ColumnKind.Text));
			columnRules.Add("patient","ImageFolder",new ColumnRule(ColumnKind.Text,new[] { "patient" }));
			_comparer=new Comparer(columnRules,new KeyPairs());
			SideResult sideResultB=_sideB.ToResult(arrayTables);
			sideResultB.FilesLeftAllowed=filesLeftB;
			return _comparer.Compare(_sideA.ToResult(arrayTables),sideResultB,isActCompared:true);
		}

		private static byte[] MakeElement(ushort group,ushort element,string vr,string value) {
			byte[] arrayValue=Encoding.ASCII.GetBytes(value.Length%2==0 ? value : value+"\0");
			bool isLong=vr=="OW" || vr=="SQ";
			return BitConverter.GetBytes(group).Concat(BitConverter.GetBytes(element)).Concat(Encoding.ASCII.GetBytes(vr))
				.Concat(isLong ? new byte[2].Concat(BitConverter.GetBytes(arrayValue.Length)) : BitConverter.GetBytes((ushort)arrayValue.Length)).Concat(arrayValue).ToArray();
		}

		private static byte[] MakeDicom(string number,string numberMeta,string time,string study,string tooth,string pixels) {
			return new byte[128].Concat(Encoding.ASCII.GetBytes("DICM")).Concat(MakeElement(0x0002,0x0000,"UL",numberMeta.Length>4 ? "long" : "shrt")).Concat(MakeElement(0x0002,0x0003,"UI",numberMeta))
				.Concat(MakeElement(0x0008,0x0012,"DA","2026"+time)).Concat(MakeElement(0x0008,0x0013,"TM",time)).Concat(MakeElement(0x0008,0x0018,"UI",number)).Concat(MakeElement(0x0008,0x2228,"SQ",tooth))
				.Concat(MakeElement(0x0020,0x000D,"UI",study)).Concat(MakeElement(0x7FE0,0x0010,"OW",pixels)).ToArray();
		}

		[TestMethod]
		public void ADicomFile_IsComparedWithoutItsNumberAndItsTime() {
			string described=FileWatcher.Describe(MakeDicom("1.2.3","1.2.3","1001","9.1","8","pixels"));
			Assert.AreEqual(described,FileWatcher.Describe(MakeDicom("1.2.34567","1.2.34567","1002","9.22222","8","pixels")));
			Assert.AreNotEqual(described,FileWatcher.Describe(MakeDicom("1.2.3","1.2.3","1001","9.1","9","pixels")),"another tooth");
			Assert.AreNotEqual(described,FileWatcher.Describe(MakeDicom("1.2.3","1.2.3","1001","9.1","8","pixelz")),"other pixels");
			Assert.AreNotEqual(described,FileWatcher.Describe(MakeDicom("1.2.3","1.2.4","1001","9.1","8","pixels")),"two numbers");
		}

		[TestMethod]
		public void ADicomFileThatCannotBeRead_IsComparedAsItIs() {
			byte[] arrayBytes=MakeDicom("1.2.3","1.2.3","1001","9.1","8","pixels");
			byte[] arrayBytesOther=MakeDicom("1.2.4","1.2.4","1001","9.1","8","pixels");
			Assert.AreNotEqual(FileWatcher.Describe(arrayBytes.SkipLast(1).ToArray()),FileWatcher.Describe(arrayBytesOther.SkipLast(1).ToArray()),"cut off");
			StringAssert.StartsWith(FileWatcher.Describe(arrayBytes.SkipLast(1).ToArray()),(arrayBytes.Length-1)+" bytes");
			Assert.IsFalse(FileWatcher.Describe(Encoding.ASCII.GetBytes("no DICOM file")).Contains("DICOM"));
		}

		///<summary>Each side names it as it likes: only the row says that the two files are one.</summary>
		[TestMethod]
		public void AFileUnderAnotherName_IsTheSame() {
			_sideA.Adds("document","1","7","Letter","Robin1.jpg").Writes("E/Example7/Robin1.jpg");
			_sideB.Adds("document","500","7","Letter","a8f0.jpg").Writes("E/Example7/a8f0.jpg");
			Assert.AreEqual("",Compare("document"));
			Assert.AreEqual(0,_comparer.Notes.Count);
		}

		///<summary>Its name is a time and random digits, in a column of another name.</summary>
		[TestMethod]
		public void AnAttachmentOfAClaim_IsComparedByItsFile() {
			_sideA.Adds("claimattach","1","9","2026_1234.jpg").Writes("EmailAttachments/2026_1234.jpg");
			_sideB.Adds("claimattach","501","9","2026_9876.jpg").Writes("EmailAttachments/2026_9876.jpg");
			Assert.AreEqual("",Compare("claimattach"));
			Assert.AreEqual(0,_comparer.Notes.Count);
			_sideB.Writes("EmailAttachments/2026_9876.jpg",BYTES_OTHER);
			Assert.AreEqual("File claimattach.ActualFileName ["+BYTES+"] ["+BYTES_OTHER+"]",Compare("claimattach"));
		}

		[TestMethod]
		public void AnotherEnding_OtherBytes_AndAMissingFile_AreFound() {
			_sideA.Adds("document","1","7","Letter","Robin1.jpg").Writes("E/Example7/Robin1.jpg").Adds("document","2","7","Photo","Robin2.jpg").Writes("E/Example7/Robin2.jpg")
				.Adds("eobattach","3","9","Eob3.pdf").Writes("EOBs/Eob3.pdf");
			_sideB.Adds("document","501","7","Letter","a8f0.png").Writes("E/Example7/a8f0.png").Adds("document","502","7","Photo","b2.jpg").Writes("E/Example7/b2.jpg",BYTES_OTHER)
				.Adds("eobattach","503","9","c3.pdf");
			Assert.AreEqual("Value document.FileName [Robin1.jpg] [a8f0.png]\nFile document.FileName ["+BYTES+"] ["+BYTES_OTHER+"]\nFile eobattach.FileName ["+BYTES+"] [no file]",
				Compare("document","eobattach"));
		}

		///<summary>On Linux it is another file.</summary>
		[TestMethod]
		public void OtherCapitalLetters_AreToldAsSuch() {
			_sideA.Adds("document","1","7","Letter","Robin1.jpg").Writes("E/Example7/Robin1.jpg");
			_sideB.Adds("document","1","7","Letter","robin1.jpg").Writes("E/Example7/Robin1.jpg");
			StringAssert.StartsWith(Compare("document"),"File document.FileName ["+BYTES+"] [no file] (it is there in other capital letters)");
		}

		///<summary>No row changes when a file is written again.</summary>
		[TestMethod]
		public void AStoredFileWrittenOnOneSideOnly_IsFound() {
			_sideA.Had("document","1","7","Letter","Robin1.jpg").HadFile("E/Example7/Robin1.jpg").Writes("E/Example7/Robin1.jpg",BYTES_OTHER);
			_sideB.Had("document","1","7","Letter","Robin1.jpg").HadFile("E/Example7/Robin1.jpg");
			Assert.AreEqual("File document.FileName ["+BYTES_OTHER+"] ["+BYTES+"]",Compare());
		}

		[TestMethod]
		public void TheFileOfADeletedRow_LeftOnOneSideOnly_IsFound() {
			_sideA.Had("document","1","7","Letter","Robin1.jpg").HadFile("E/Example7/Robin1.jpg").Deletes("document","1").Removes("E/Example7/Robin1.jpg");
			_sideB.Had("document","1","7","Letter","Robin1.jpg").HadFile("E/Example7/Robin1.jpg").Deletes("document","1");
			Assert.AreEqual("File document.FileName [deleted] [left] (the file that the row named before)",Compare("document"));
			_sideB.Removes("E/Example7/Robin1.jpg");
			Assert.AreEqual("",Compare("document"));
		}

		///<summary>An allowed line says that one side leaves the file when its row goes. Before the old rows all files are compared as if they were new: the same file is then nobody's.</summary>
		[TestMethod]
		public void AFileThatMayBeLeft_IsToldOnce_AnotherOneIsFound() {
			_sideA.Had("document","1","7","Letter","Robin1.jpg").HadFile("E/Example7/Robin1.jpg").Deletes("document","1").Removes("E/Example7/Robin1.jpg");
			_sideB.Had("document","1","7","Letter","Robin1.jpg").HadFile("E/Example7/Robin1.jpg").Deletes("document","1");
			string fileLeft=FindDifferences(new[] { "document" }).Single().FileLeft;
			Assert.AreEqual("E/Example7/Robin1.jpg",fileLeft);
			_sideA.FilesBefore.Clear();
			_sideB.FilesBefore.Clear();
			Assert.AreEqual("added, "+BYTES+": E/Example7/Robin1.jpg",FindDifferences(Array.Empty<string>()).Single().ValueB);
			Assert.AreEqual(0,FindDifferences(Array.Empty<string>(),fileLeft).Count);
			_sideB.Writes("E/Example7/Robin2.jpg");
			Assert.AreEqual("added, "+BYTES+": E/Example7/Robin2.jpg",FindDifferences(Array.Empty<string>(),fileLeft).Single().ValueB);
		}

		[TestMethod]
		public void TwoRowsWithOneFile_AreFound() {
			_sideA.Adds("document","1","7","Letter","Robin1.jpg").Writes("E/Example7/Robin1.jpg").Adds("document","2","7","Photo","Robin2.jpg").Writes("E/Example7/Robin2.jpg");
			_sideB.Adds("document","501","7","Letter","a.jpg").Writes("E/Example7/a.jpg").Adds("document","502","7","Photo","a.jpg");
			Assert.AreEqual("File document.FileName [named by 1 rows] [named by 2 rows]\nFile document.FileName [named by 1 rows] [named by 2 rows]",Compare("document"));
		}

		[TestMethod]
		public void AFileThatNoRowNames_IsADifferenceOnOneSide_AndANoteOnBoth() {
			_sideA.Writes("E/Example7/left.pdf");
			Assert.AreEqual("File file. [added, "+BYTES+": E/Example7/left.pdf] [] (no row names it)",Compare());
			_sideB.Writes("E/Example7/other name.pdf");
			Assert.AreEqual("",Compare());
			Assert.AreEqual("no row names a file, on both sides: added, "+BYTES+": E/Example7/left.pdf",_comparer.Notes.Single());
			_sideB.Writes("EOBs/more.pdf");
			Assert.AreEqual("File file. [] [added, "+BYTES+": EOBs/more.pdf] (no row names it)",Compare());
		}

		///<summary>A new patient's folder ends with the number, which is another one on the other side.</summary>
		[TestMethod]
		public void TheFolderOfANewPatient_IsTheSame() {
			_sideA.Adds("patient","30","Sample","SampleKim30").Adds("document","1","30","Letter","x.jpg").Writes("S/SampleKim30/x.jpg").Writes("S/SampleKim30/loose.txt");
			_sideB.Adds("patient","800","Sample","SampleKim800").Adds("document","9","800","Letter","y.jpg").Writes("S/SampleKim800/y.jpg").Writes("S/SampleKim800/loose.txt");
			Assert.AreEqual("",Compare("patient","document"));
			Assert.AreEqual(1,_comparer.Notes.Count);
		}

		///<summary>Read from a folder: what the program makes for itself does not count, and a hint tells a picture that is only packed in another way.</summary>
		[TestMethod]
		public void TheWatcher_ReadsFolders_AndHintsAreGiven() {
			string folder=Directory.CreateTempSubdirectory("opms-api-trial-test-").FullName;
			try {
				FileWatcher fileWatcher=new FileWatcher(folder);
				ImageFolders.Prepare(folder);
				Assert.AreEqual(0,Directory.GetDirectories(folder).Count(x => !Directory.EnumerateFiles(x).Any()),"An empty folder may be cleaned up under a run.");
				string folderPatient=Directory.CreateDirectory(Path.Combine(folder,"E","Example7","Thumbnails")).Parent!.FullName;
				File.WriteAllText(Path.Combine(folderPatient,"Thumbnails","t.jpg"),"x");
				string pathPng=Path.Combine(folderPatient,"p.png");
				string pathBmp=Path.Combine(folderPatient,"p.bmp");
				string pathOther=Path.Combine(folderPatient,"other.png");
				using(Bitmap bitmap=new Bitmap(4,3)) {
					bitmap.SetPixel(1,1,Color.White);
					bitmap.Save(pathPng,ImageFormat.Png);
					bitmap.Save(pathBmp,ImageFormat.Bmp);
					bitmap.SetPixel(2,1,Color.White);
					bitmap.Save(pathOther,ImageFormat.Png);
				}
				SideResult sideResult=new SideResult();
				fileWatcher.AddChanges(sideResult);
				CollectionAssert.AreEquivalent(new[] { "E/Example7/p.png","E/Example7/p.bmp","E/Example7/other.png" },sideResult.FilesAfter!.Keys.ToArray());
				Assert.IsTrue(sideResult.AreFilesChanged);
				Assert.AreEqual("(another picture)",FileHints.Get(pathPng,pathOther));
				Assert.AreEqual("(the same picture in other bytes)",FileHints.Get(pathOther,SaveAgain(pathOther)));
				string pathPdfA=Path.Combine(folderPatient,"a.pdf");
				string pathPdfB=Path.Combine(folderPatient,"b.pdf");
				File.WriteAllText(pathPdfA,"%PDF-1.7 /CreationDate (D:20260302100000) /ID [<01><02>] text",Encoding.Latin1);
				File.WriteAllText(pathPdfB,"%PDF-1.7 /CreationDate (D:20260302100001) /ID [<03><04>] text",Encoding.Latin1);
				Assert.AreEqual("(the same PDF but for its dates and its ID)",FileHints.Get(pathPdfA,pathPdfB));
				File.WriteAllText(pathPng,"no picture");
				StringAssert.Contains(FileHints.Get(pathPng,pathOther),"could not be read");
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		///<summary>"Photo Created: Robin30.jpg": the name is each side's own, but it must be the one of the row's partner.</summary>
		[TestMethod]
		public void ATextThatNamesTheFile_IsTheSame_WhenItIsThePartnersFile() {
			_sideA.Adds("document","30","7","Photo","Robin30.jpg").Adds("document","31","7","X-ray","Robin31.jpg").Writes("E/Example7/Robin30.jpg").Writes("E/Example7/Robin31.jpg")
				.Adds("securitylog","1","7","44","Photo Created: Robin30.jpg");
			_sideB.Adds("document","30","7","Photo","a8f0.jpg").Adds("document","31","7","X-ray","b9e1.jpg").Writes("E/Example7/a8f0.jpg").Writes("E/Example7/b9e1.jpg")
				.Adds("securitylog","1","7","44","Photo Created: a8f0.jpg");
			Assert.AreEqual("",Compare("document","securitylog"));
			_sideB.Deletes("securitylog","1").Adds("securitylog","1","7","44","Photo Created: b9e1.jpg");
			StringAssert.Contains(Compare("document","securitylog"),"securitylog");
		}

		[TestMethod]
		public void WhatIsSaid_IsWithoutTheSidesImageFolder() {
			Assert.AreEqual(@"File not found: (images)\O\Old7\1.jpg, (images)/O/Old7/1.jpg",
				new TrialContext().WithoutFolder(@"File not found: C:\Trial_a\O\Old7\1.jpg, c:/trial_a/O/Old7/1.jpg",@"C:\Trial_a\"));
		}

		///<summary>One page with each line drawn by itself. Without a table of its objects, which PDFium then makes itself.</summary>
		private static void SavePdf(string path,params string[] arrayLines) {
			string drawing=string.Concat(arrayLines.Select((x,i) => "BT /F1 11 Tf 40 "+(700-i*20)+" Td ("+x+") Tj ET\n"));
			File.WriteAllText(path,"%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n"
				+"3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>\nendobj\n"
				+"4 0 obj\n<< /Length "+drawing.Length+" >>\nstream\n"+drawing+"endstream\nendobj\n5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n"
				+"trailer\n<< /Root 1 0 R /Size 6 >>\n%%EOF\n",Encoding.Latin1);
		}

		///<summary>The copy of a signed plan: the time it was signed is printed, and a number that is the key of a row.</summary>
		[TestMethod]
		public void APdf_IsComparedByWhatItSays() {
			string folder=Directory.CreateTempSubdirectory("opms-api-trial-test-").FullName;
			try {
				string CompareTexts(string[] arrayLinesA,string[] arrayLinesB) {
					List<SideResult> listSideResults=new List<SideResult>();
					foreach((string name,Side side,string key,string[] arrayLines,int seconds) in new[] { ("a",new Side("Example7"),"30",arrayLinesA,0),("b",new Side("Example7"),"800",arrayLinesB,7) }) {
						string folderSide=Path.Combine(folder,name);
						Directory.CreateDirectory(Path.Combine(folderSide,"E","Example7"));
						SavePdf(Path.Combine(folderSide,"E","Example7",name+".pdf"),arrayLines);
						side.Adds("document",key,"7","Signed plan",name+".pdf").Writes("E/Example7/"+name+".pdf",name=="a" ? BYTES : BYTES_OTHER);
						SideResult sideResult=side.ToResult("document");
						sideResult.FolderFiles=folderSide;
						sideResult.Start=new DateTime(2026,3,2,10,0,seconds);
						sideResult.End=sideResult.Start.AddSeconds(1);
						listSideResults.Add(sideResult);
					}
					ColumnRules columnRules=new ColumnRules();
					columnRules.Add("document","FileName",new ColumnRule(ColumnKind.FileName));
					_comparer=new Comparer(columnRules,new KeyPairs());
					return string.Join("\n",_comparer.Compare(listSideResults[0],listSideResults[1],isActCompared:true).Select(x => x.Kind+" "+(x.ValueA.Contains("bytes") ? "" : "["+x.ValueA+"], ["+x.ValueB+"] ")+x.Hint));
				}
				const string AREA_BELOW_THE_PAGE=") Tj ET 0 -50 5 5 re f BT /F1 11 Tf (";
				StringAssert.StartsWith(CompareTexts(new[] { "Crown, tooth 3" },new[] { "Crown, tooth 3",AREA_BELOW_THE_PAGE }),"File [1 things drawn, all else the same], [2 things drawn, all else the same]");
				Assert.AreEqual("",CompareTexts(new[] { "Crown, tooth 3","$1,200.00" },new[] { "Crown, tooth 3","$1,200.00" }));
				Assert.AreEqual("",CompareTexts(new[] { "Signed 3/2/2026 10:00:01 AM","Copy 30" },new[] { "Signed 3/2/2026 10:00:08 AM","Copy 800" }));
				StringAssert.StartsWith(_comparer.Notes.Single(),"a PDF was compared by its pages");
				Assert.AreEqual("File (the PDFs' first other line: [$1,200.00], [$1,201.00])",CompareTexts(new[] { "Crown, tooth 3","$1,200.00" },new[] { "Crown, tooth 3","$1,201.00" }));
				StringAssert.StartsWith(CompareTexts(new[] { "Signed 3/2/2026 10:00:01 AM" },new[] { "Signed 3/1/2026 10:00:08 AM" }),"File (the PDFs' first other line: [Signed 3/2/2026");
				StringAssert.Contains(CompareTexts(new[] { "Crown, tooth 3" },new[] { "Crown, tooth 3","A line more" }),"1 things drawn");
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		///<summary>The same pixels as a bitmap file under a .png name: other bytes.</summary>
		private static string SaveAgain(string path) {
			string pathAgain=path+".again.png";
			using MemoryStream memoryStream=new MemoryStream(File.ReadAllBytes(path));
			using Bitmap bitmap=new Bitmap(memoryStream);
			bitmap.Save(pathAgain,ImageFormat.Tiff);
			return pathAgain;
		}
	}
}
