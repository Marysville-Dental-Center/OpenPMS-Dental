// RX-IMPORT (docs/specs/rx-setup-import.md, sections 2 and 3): the file rules, without a database or a window. The header, quoting (commas,
// quotes, line breaks), a byte-order mark, each column's limits and characters, the booleans, RxCui, the size and row bounds, repeated rows,
// "already there", and that a refused file yields no rows to write. Synthetic templates only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace RXIMPORTTests {
	[TestClass]
	public class RxDefImportTests {
		private const string HEADER="Drug,Sig,Disp,Refills,Notes,IsControlled,IsProcRequired,PatientInstruction,RxCui";

		private static RxDefImportResult ParseText(string text,bool hasBom=false) {
			byte[] arrayBytes=new UTF8Encoding(hasBom).GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray();
			return RxDefImport.Parse(arrayBytes);
		}

		private static RxDefImportResult AssertRefused(string text,string problemPart) {
			RxDefImportResult result=ParseText(text);
			Assert.IsTrue(result.IsRefused,"Refused: "+text);
			Assert.AreEqual(0,result.ListRows.Count,"A refused file yields no rows to write.");
			Assert.IsTrue(result.ListProblems.Any(x => x.Contains(problemPart)),string.Join("\r\n",result.ListProblems));
			return result;
		}

		private static RxDefImportResult AssertAccepted(string text) {
			RxDefImportResult result=ParseText(text);
			Assert.IsFalse(result.IsRefused,string.Join("\r\n",result.ListProblems));
			return result;
		}

		#region The file
		[TestMethod]
		public void EveryColumn_ReadIntoTheTemplate() {
			RxDefImportResult result=AssertAccepted(HEADER+"\r\n"
				+"Amoxicillin 500 mg,Take 1 capsule three times a day,21,0,Give with food,0,1,Finish every capsule.,308191\r\n");
			Assert.AreEqual(1,result.ListRows.Count);
			RxDefImportRow row=result.ListRows[0];
			Assert.AreEqual(2,row.RowNumber,"Rows are numbered as a spreadsheet shows them: the header is row 1.");
			Assert.AreEqual("Amoxicillin 500 mg",row.RxDef.Drug);
			Assert.AreEqual("Take 1 capsule three times a day",row.RxDef.Sig);
			Assert.AreEqual("21",row.RxDef.Disp);
			Assert.AreEqual("0",row.RxDef.Refills);
			Assert.AreEqual("Give with food",row.RxDef.Notes);
			Assert.IsFalse(row.RxDef.IsControlled);
			Assert.IsTrue(row.RxDef.IsProcRequired);
			Assert.AreEqual("Finish every capsule.",row.RxDef.PatientInstruction);
			Assert.AreEqual(308191,row.RxDef.RxCui);
		}

		[TestMethod]
		public void OnlyDrug_TheRestBlank() {
			RxDefImportResult result=AssertAccepted("Drug\nIbuprofen 600 mg\nChlorhexidine 0.12%\n");
			Assert.AreEqual(2,result.ListRows.Count);
			RxDef rxDef=result.ListRows[1].RxDef;
			Assert.AreEqual("Chlorhexidine 0.12%",rxDef.Drug);
			Assert.AreEqual("",rxDef.Sig);
			Assert.AreEqual("",rxDef.PatientInstruction);
			Assert.AreEqual(0,rxDef.RxCui);
			Assert.IsFalse(rxDef.IsControlled);
		}

		[TestMethod]
		public void Header_AnyOrder_CaseAndSpacesIgnored() {
			RxDefImportResult result=AssertAccepted(" sig , DRUG,is controlled,Patient Instruction\r\nTwice a day,Ibuprofen 600 mg,yes,With water\r\n");
			RxDef rxDef=result.ListRows[0].RxDef;
			Assert.AreEqual("Ibuprofen 600 mg",rxDef.Drug);
			Assert.AreEqual("Twice a day",rxDef.Sig);
			Assert.IsTrue(rxDef.IsControlled);
			Assert.AreEqual("With water",rxDef.PatientInstruction);
		}

		[TestMethod]
		public void Header_UnknownMissingOrRepeated_Refused() {
			AssertRefused("Drug,Sgi\nIbuprofen,x\n","unknown column \"Sgi\"");
			AssertRefused("Sig\nTwice a day\n","the column Drug is missing");
			AssertRefused("Drug,Sig,sig\nIbuprofen,a,b\n","the column Sig is there twice");
			AssertRefused("Drug,,Sig\nIbuprofen,,a\n","a column without a name");
		}

		[TestMethod]
		public void Quoting_CommasQuotesAndLineBreaks() {
			RxDefImportResult result=AssertAccepted("Drug,Sig,Notes\r\n"
				+"\"Acetaminophen, 325 mg\",\"Take \"\"as needed\"\"\",\"Line one\r\nLine two\"\r\n");
			RxDef rxDef=result.ListRows[0].RxDef;
			Assert.AreEqual("Acetaminophen, 325 mg",rxDef.Drug);
			Assert.AreEqual("Take \"as needed\"",rxDef.Sig);
			Assert.AreEqual("Line one\r\nLine two",rxDef.Notes);
			Assert.AreEqual(2,result.ListRows[0].RowNumber);
		}

		[TestMethod]
		public void LineBreaks_LfAlone_BecomeCrLf_InTheMultiLineColumns() {
			RxDefImportResult result=AssertAccepted("Drug,PatientInstruction\n\"Ibuprofen\",\"Morning\nEvening\"\n");
			Assert.AreEqual("Morning\r\nEvening",result.ListRows[0].RxDef.PatientInstruction);
		}

		[TestMethod]
		public void Quoting_Mistakes_Refused() {
			AssertRefused("Drug,Sig\n\"Ibuprofen\" 600,x\n","text after a closing quote");
			AssertRefused("Drug,Sig\nIbu\"profen,x\n","a quote inside a cell");
			AssertRefused("Drug,Sig\n\"Ibuprofen,x\n","not closed before the end of the file");
		}

		[TestMethod]
		public void ByteOrderMark_Read() {
			RxDefImportResult result=ParseText("Drug\nIbuprofen\n",hasBom:true);
			Assert.IsFalse(result.IsRefused,string.Join("\r\n",result.ListProblems));
			Assert.AreEqual("Ibuprofen",result.ListRows[0].RxDef.Drug);
		}

		[TestMethod]
		public void NotUtf8_Refused() {
			byte[] arrayBytes=Encoding.ASCII.GetBytes("Drug\nIbuprofen ").Concat(new byte[] { 0xE9,0x0A }).ToArray();//Latin-1 "é"
			RxDefImportResult result=RxDefImport.Parse(arrayBytes);
			Assert.IsTrue(result.IsRefused);
			StringAssert.Contains(result.ListProblems[0],"not UTF-8");
		}

		[TestMethod]
		public void EmptyOrHeaderOnly_Refused() {
			AssertRefused("","The file is empty");
			AssertRefused("\r\n\r\n","The file is empty");
			AssertRefused("Drug,Sig\r\n","no prescription rows");
		}

		[TestMethod]
		public void BlankLinesAtTheEnd_Ignored_ABlankLineInside_Refused() {
			Assert.AreEqual(1,AssertAccepted("Drug,Sig\nIbuprofen,x\n\n\n").ListRows.Count);
			AssertRefused("Drug,Sig\nIbuprofen,x\n\nNaproxen,y\n","Row 3: 1 cells; the header has 2.");
		}

		[TestMethod]
		public void CellCount_DiffersFromTheHeader_Refused() {
			AssertRefused("Drug,Sig\nIbuprofen,x,extra\n","Row 2: 3 cells; the header has 2.");
			AssertRefused("Drug,Sig\nIbuprofen\n","Row 2: 1 cells; the header has 2.");
		}
		#endregion The file

		#region The cells
		[TestMethod]
		public void Cells_Trimmed() {
			RxDef rxDef=AssertAccepted("Drug,Sig\n  Ibuprofen  ,\" Twice a day \"\n").ListRows[0].RxDef;
			Assert.AreEqual("Ibuprofen",rxDef.Drug);
			Assert.AreEqual("Twice a day",rxDef.Sig);
		}

		[TestMethod]
		public void Lengths_AtTheLimit_Accepted_OverIt_Refused() {
			AssertAccepted("Drug,Sig,Disp,Refills,Notes,PatientInstruction\n"+new string('d',255)+","+new string('s',255)+","+new string('p',255)+","
				+new string('r',30)+","+new string('n',255)+","+new string('i',4000)+"\n");
			AssertRefused("Drug\n"+new string('d',256)+"\n","Row 2, Drug: 256 characters; at most 255.");
			AssertRefused("Drug,Sig\nx,"+new string('s',302)+"\n","Row 2, Sig: 302 characters; at most 255.");
			AssertRefused("Drug,Disp\nx,"+new string('p',256)+"\n","Row 2, Disp: 256 characters");
			AssertRefused("Drug,Refills\nx,"+new string('r',31)+"\n","Row 2, Refills: 31 characters; at most 30.");
			AssertRefused("Drug,Notes\nx,"+new string('n',256)+"\n","Row 2, Notes: 256 characters");
			AssertRefused("Drug,PatientInstruction\nx,"+new string('i',4001)+"\n","Row 2, PatientInstruction: 4001 characters; at most 4000.");
		}

		[TestMethod]
		public void Drug_Blank_Refused() {
			AssertRefused("Drug,Sig\n   ,Twice a day\n","Row 2, Drug: blank");
		}

		[TestMethod]
		public void ControlCharacters_Refused_LineBreaksOnlyInNotesAndPatientInstruction() {
			AssertRefused("Drug,Sig\nx,\"Twice\na day\"\n","Row 2, Sig: a line break or control character.");
			AssertRefused("Drug,Sig\nx,Twice\ta day\n","Row 2, Sig: a line break or control character.");
			AssertRefused("Drug,Notes\nx,Bell\u0007\n","Row 2, Notes: a control character; only line breaks are allowed.");
			AssertAccepted("Drug,Notes,PatientInstruction\nx,\"a\nb\",\"c\r\nd\"\n");
		}

		[TestMethod]
		public void Booleans_TheAllowedWords_AnythingElse_Refused() {
			foreach(string yes in new[] { "1","true","TRUE","yes","Yes" }) {
				Assert.IsTrue(AssertAccepted("Drug,IsControlled\nx,"+yes+"\n").ListRows[0].RxDef.IsControlled,yes);
			}
			foreach(string no in new[] { "","0","false","no","NO" }) {
				Assert.IsFalse(AssertAccepted("Drug,IsProcRequired\nx,"+no+"\n").ListRows[0].RxDef.IsProcRequired,no);
			}
			AssertRefused("Drug,IsControlled\nx,Y\n","Row 2, IsControlled: \"Y\"; use 1 or 0, true or false, yes or no.");
			AssertRefused("Drug,IsProcRequired\nx,2\n","Row 2, IsProcRequired");
		}

		[TestMethod]
		public void RxCui_WholeNumberOrBlank() {
			Assert.AreEqual(0,AssertAccepted("Drug,RxCui\nx,\n").ListRows[0].RxDef.RxCui);
			Assert.AreEqual(0,AssertAccepted("Drug,RxCui\nx,0\n").ListRows[0].RxDef.RxCui);
			Assert.AreEqual(1049621,AssertAccepted("Drug,RxCui\nx,1049621\n").ListRows[0].RxDef.RxCui);
			foreach(string bad in new[] { "-1","1.5","1,000","12a","+5","9999999999999999999" }) {
				string text="Drug,RxCui\nx,"+(bad.Contains(',') ? "\""+bad+"\"" : bad)+"\n";
				AssertRefused(text,"Row 2, RxCui");
			}
		}

		[TestMethod]
		public void RepeatedRow_Refused_NamingTheEarlierRow() {
			AssertRefused("Drug,Sig\nIbuprofen,x\nNaproxen,y\nIbuprofen,x\n","Row 4 repeats row 2.");
			Assert.AreEqual(2,AssertAccepted("Drug,Sig\nIbuprofen,x\nIbuprofen,y\n").ListRows.Count,"The same drug with another Sig is another template.");
		}

		[TestMethod]
		public void ManyProblems_FiftyShown_ThenHowManyMore() {
			StringBuilder stringBuilder=new StringBuilder("Drug,IsControlled\n");
			for(int i=0;i<60;i++) {
				stringBuilder.Append("Drug ").Append(i).Append(",maybe\n");
			}
			RxDefImportResult result=AssertRefused(stringBuilder.ToString(),"Row 61, IsControlled");
			Assert.AreEqual(60,result.ListProblems.Count);
			string text=result.GetRefusalText();
			StringAssert.StartsWith(text,"The file was not imported; nothing was added.");
			StringAssert.Contains(text,"Row 51, IsControlled");
			Assert.IsFalse(text.Contains("Row 52, IsControlled"),"Only the first 50.");
			StringAssert.EndsWith(text,"... and 10 more problems.");
		}
		#endregion The cells

		#region Bounds
		[TestMethod]
		public void Size_OverOneMegabyte_Refused() {
			byte[] arrayBytes=new byte[RxDefImport.FILE_BYTES_MAX+1];
			RxDefImportResult result=RxDefImport.Parse(arrayBytes);
			Assert.IsTrue(result.IsRefused);
			StringAssert.Contains(result.ListProblems[0],"larger than 1 MB");
		}

		[TestMethod]
		public void ReadFile_OverOneMegabyte_RefusedBeforeItIsRead() {
			string path=Path.Combine(Path.GetTempPath(),"rximport_"+Guid.NewGuid().ToString("N")+".csv");
			try {
				using(FileStream fileStream=new FileStream(path,FileMode.CreateNew)) {
					fileStream.SetLength(RxDefImport.FILE_BYTES_MAX+1);
				}
				RxDefImportResult result=RxDefImport.ReadFile(path);
				Assert.IsTrue(result.IsRefused);
				StringAssert.Contains(result.ListProblems[0],"larger than 1 MB");
				File.WriteAllText(path,"Drug\nIbuprofen\n");
				Assert.AreEqual("Ibuprofen",RxDefImport.ReadFile(path).ListRows[0].RxDef.Drug);
			}
			finally {
				File.Delete(path);
			}
		}

		[TestMethod]
		public void Rows_TwoThousandAccepted_OneMoreRefused() {
			StringBuilder stringBuilder=new StringBuilder("Drug\n");
			for(int i=0;i<RxDefImport.DATA_ROWS_MAX;i++) {
				stringBuilder.Append("Drug ").Append(i).Append('\n');
			}
			Assert.AreEqual(2000,AssertAccepted(stringBuilder.ToString()).ListRows.Count);
			stringBuilder.Append("Drug 2000\n");
			AssertRefused(stringBuilder.ToString(),"more than 2000 rows");
		}
		#endregion Bounds

		#region Already there
		[TestMethod]
		public void AlreadyThere_EveryColumnCompared_Trimmed_Ordinal() {
			RxDefImportResult result=AssertAccepted("Drug,Sig,Notes,IsControlled\n"
				+"Ibuprofen,Twice a day,,0\n"//the same as the first template
				+"Ibuprofen,Three times a day,,0\n"//another Sig
				+"ibuprofen,Twice a day,,0\n"//another case: ordinal
				+"Ibuprofen,Twice a day,,1\n"//controlled
				+"Ibuprofen,Twice a day,\"a\nb\",0\n");//the same as the second template, whose note has CRLF and spaces
			List<RxDef> listExisting=new List<RxDef> {
				new RxDef { Drug=" Ibuprofen ",Sig="Twice a day",Disp="",Refills="",Notes="",PatientInstruction="" },
				new RxDef { Drug="Ibuprofen",Sig="Twice a day",Disp="",Refills="",Notes="a\r\nb ",PatientInstruction="" },
			};
			RxDefImport.MarkAlreadyThere(result.ListRows,listExisting);
			CollectionAssert.AreEqual(new[] { true,false,false,false,true },result.ListRows.Select(x => x.IsAlreadyThere).ToArray());
		}

		[TestMethod]
		public void Write_SkipsAlreadyThere_InFileOrder_StopsAtAFailure() {
			RxDefImportResult result=AssertAccepted("Drug\nA\nB\nC\nD\n");
			result.ListRows[1].IsAlreadyThere=true;
			List<string> listInserted=new List<string>();
			RxDefImportWriteResult writeResult=RxDefImport.Write(result.ListRows,rxDef => {
				if(rxDef.Drug=="D") {
					throw new ApplicationException("Insert failed.");
				}
				listInserted.Add(rxDef.Drug);
			});
			CollectionAssert.AreEqual(new[] { "A","C" },listInserted);
			Assert.AreEqual(2,writeResult.CountAdded);
			Assert.AreEqual(5,writeResult.RowNumberFailed,"Row 5 (D) failed; the import stopped there.");
		}

		[TestMethod]
		public void LogTexts_FileNameOnly() {
			Assert.AreEqual("Rx Setup: imported 3 prescription templates from templates.csv",
				RxDefImport.GetLogText(3,Path.Combine("C:\\","Shared","templates.csv")));
			Assert.AreEqual("Rx Setup: imported 1 prescription template from a.csv",RxDefImport.GetLogText(1,"a.csv"));
			Assert.AreEqual("Rx Setup import refused b.csv: 2 problems.",RxDefImport.GetLogTextRefused(2,Path.Combine("D:\\","b.csv")));
		}
		#endregion Already there
	}
}
