// TEXT-LENGTHS (docs/specs/text-lengths.md, sections 2, 4 and 5): the table of the columns' widths is what db/init/new-database.sql says, and how a text the program
// builds or takes from another program is made to fit. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FormatParityTests {
	[TestClass]
	public class TextLengthsTests {
		private static readonly ColumnWidth _columnWidthTen=new ColumnWidth("example","Ten",10,isBytes:false);
		private const string EMOJI="\U0001F600";

		private static string GetRoot([System.Runtime.CompilerServices.CallerFilePath] string path="") {
			return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"..",".."));
		}

		#region Widths
		[TestMethod]
		public void Widths_AreThoseOfTheNewDatabase() {
			string sql=File.ReadAllText(Path.Combine(GetRoot(),"db","init","new-database.sql")).Replace("\r\n","\n");
			string[] arrayExpected=Regex.Matches(sql,@"^CREATE TABLE `(\w+)` \(\n(.*?)\n\)",RegexOptions.Singleline|RegexOptions.Multiline)
				.SelectMany(x => Regex.Matches(x.Groups[2].Value,@"^  `(\w+)` (?:(?:varchar|char)\((\d+)\)|(tinytext|text|mediumtext|longtext)\b)",RegexOptions.Multiline)
					.Select(y => x.Groups[1].Value+"."+y.Groups[1].Value+" "+(y.Groups[2].Success ? y.Groups[2].Value+" characters"
						: y.Groups[3].Value switch { "tinytext" => "255","text" => "65535","mediumtext" => "16777215",_ => "4294967295" }+" bytes")))
				.OrderBy(x => x,StringComparer.Ordinal).ToArray();
			Assert.IsTrue(arrayExpected.Length>1400,arrayExpected.Length+" text columns found");
			string[] arrayActual=ColumnWidths.All.Select(x => x+" "+x.Max+(x.IsBytes ? " bytes" : " characters")).OrderBy(x => x,StringComparer.Ordinal).ToArray();
			string differ=string.Join("\r\n",arrayExpected.Except(arrayActual).Concat(arrayActual.Except(arrayExpected)).Take(20));
			Assert.AreEqual("",differ,"Run python3 tools/column_widths.py after db/init/new-database.sql was made again.");
		}

		///<summary>A text field of a table class without a width could not be limited anywhere.</summary>
		[TestMethod]
		public void Widths_AreKnownByTheClassAndItsField() {
			Assert.AreEqual("rxpat.Sig 255",ColumnWidths.Get<RxPat>(nameof(RxPat.Sig))+" "+ColumnWidths.Get<RxPat>(nameof(RxPat.Sig)).Max);
			Assert.AreEqual(65535,ColumnWidths.Get<Commlog>(nameof(Commlog.Note)).Max);
			Assert.AreEqual("payment.CheckNum",ColumnWidths.Get("payment","checknum").ToString());
			Assert.IsNull(ColumnWidths.Find("rxpat","RxNum"),"not a text column");
			Assert.ThrowsExactly<ArgumentException>(() => ColumnWidths.Get<RxPat>("Sigg"));
		}

		[TestMethod]
		public void Length_IsCountedAsTheColumnCounts() {
			Assert.IsTrue(_columnWidthTen.Fits(new string('é',10)));
			Assert.IsTrue(_columnWidthTen.Fits(string.Concat(Enumerable.Repeat(EMOJI,10))),"an emoji is one character of the column");
			Assert.IsFalse(_columnWidthTen.Fits(new string('x',11)));
			Assert.IsTrue(_columnWidthTen.Fits(null));
			ColumnWidth columnWidthBytes=new ColumnWidth("example","Bytes",10,isBytes:true);
			Assert.IsTrue(columnWidthBytes.Fits(new string('x',10)));
			Assert.IsTrue(columnWidthBytes.Fits(new string('é',5)));
			Assert.IsFalse(columnWidthBytes.Fits(new string('é',6)));
			Assert.IsFalse(columnWidthBytes.Fits(new string('\u2019',4)));
		}
		#endregion Widths

		#region Texts
		[TestMethod]
		public void AtWord_CutsAtTheEndOfAWord() {
			Assert.AreEqual("one two 45",TextFit.AtWord("one two 45",_columnWidthTen),"it fits");
			Assert.AreEqual("",TextFit.AtWord(null,_columnWidthTen));
			Assert.AreEqual("one two...",TextFit.AtWord("one two three",_columnWidthTen));
			Assert.AreEqual("one tw...",TextFit.AtWord("one tw three",_columnWidthTen));
			Assert.AreEqual("abcdefg...",TextFit.AtWord("abcdefghijklm",_columnWidthTen),"one long word");
			ColumnWidth columnWidthSig=ColumnWidths.Get<RxPat>(nameof(RxPat.Sig));
			foreach(int length in Enumerable.Range(250,20)) {
				string text=string.Concat(Enumerable.Repeat("take one ",40)).Substring(0,length);
				string fitted=TextFit.AtWord(text,columnWidthSig);
				Assert.IsTrue(fitted.Length<=255,length+": "+fitted.Length);
				Assert.AreEqual(length<=255,fitted==text);
			}
		}

		[TestMethod]
		public void Cut_NeverInTheMiddleOfACharacter() {
			ColumnWidth columnWidthBytes=new ColumnWidth("example","Bytes",10,isBytes:true);
			Assert.AreEqual("xxxxxxx",TextFit.Start("xxxxxxx"+EMOJI,columnWidthBytes));
			Assert.AreEqual("xxxxxx"+EMOJI,TextFit.Start("xxxxxx"+EMOJI+"x",columnWidthBytes));
			Assert.AreEqual("éééé",TextFit.Start("ééééé",new ColumnWidth("example","Bytes",9,isBytes:true)));
		}

		[TestMethod]
		public void Newest_KeepsTheLastLines() {
			ColumnWidth columnWidth=new ColumnWidth("example","Bytes",20,isBytes:true);
			Assert.AreEqual("one\r\ntwo",TextFit.Newest("one\r\ntwo",columnWidth));
			Assert.AreEqual("...\r\nthree\r\nfour",TextFit.Newest("one\r\ntwo\r\nthree\r\nfour",columnWidth));
			Assert.AreEqual("...\r\n"+new string('x',15),TextFit.Newest(new string('x',60),columnWidth),"one long line");
		}

		[TestMethod]
		public void WithEnd_KeepsTheEnd() {
			Assert.AreEqual("Letter 12",TextFit.WithEnd("Letter ","12",_columnWidthTen));
			Assert.AreEqual("Welco12345",TextFit.WithEnd("Welcome letter","12345",_columnWidthTen));
			Assert.AreEqual("Wel (Copy)",TextFit.WithEnd("Welcome letter"," (Copy)",_columnWidthTen));
		}

		[TestMethod]
		public void ARowOfAnotherSystem_FitsItsColumns() {
			LabResult labResult=new LabResult { ObsValue=string.Concat(Enumerable.Repeat("value ",60)),TestName="Short" };
			TextFit.FitRow(labResult);
			Assert.IsTrue(labResult.ObsValue.Length<=255 && labResult.ObsValue.EndsWith("value...",StringComparison.Ordinal),labResult.ObsValue);
			Assert.AreEqual("Short",labResult.TestName);
		}

		///<summary>What the API says of a field, as every window shows it.</summary>
		[TestMethod]
		public void TheApisRefusal_IsSaidWithTheFieldInWords() {
			Assert.AreEqual("\"Bank Branch\" is too long to save: it can have 25 characters. Please shorten it.",TextFit.GetTooLongText("Payment.BankBranch","at most 25 characters"));
			Assert.AreEqual("\"Note\" is too long to save. Please shorten it.",TextFit.GetTooLongText("Items[3].Note",""));
		}

		[TestMethod]
		public void WholeItems_HasNoPartOfAnItem() {
			Assert.AreEqual("10,20,30",TextFit.WholeItems(new[] { "10","20","30","40" },",",_columnWidthTen));
			Assert.AreEqual("10,20",TextFit.WholeItems(new[] { "10","20" },",",_columnWidthTen));
			Assert.AreEqual("",TextFit.WholeItems(Array.Empty<string>(),",",_columnWidthTen));
		}
		#endregion Texts

		#region File names
		[TestMethod]
		public void FileName_KeepsTheEnding_AndFitsEverySystem() {
			Assert.AreEqual("Statement Dec.pdf",TextFit.FileName("Statement Dec.pdf"));
			string fitted=TextFit.FileName(new string('a',300)+".pdf");
			Assert.AreEqual(new string('a',116)+".pdf",fitted);
			string fittedAccents=TextFit.FileName(new string('é',300)+".docx");
			Assert.IsTrue(Encoding.UTF8.GetByteCount(fittedAccents)<=TextFit.FILE_NAME_BYTES && fittedAccents.EndsWith("é.docx",StringComparison.Ordinal),fittedAccents);
			Assert.AreEqual(120,TextFit.FileName("note."+new string('b',300)).Length,"what follows the dot is no ending");
			Assert.AreEqual("a.b",TextFit.FileName("a.b"));
			Assert.AreEqual("attach",TextFit.FileName("attach. "),"Windows drops a dot or a space at the end of a name");
		}

		///<summary>The columns are utf8mb3: such a character was in the file's name, and the row had another sign.</summary>
		[TestMethod]
		public void FileName_HasNoCharacterTheColumnCannotHold() {
			Assert.AreEqual("x-ray _.png",TextFit.FileName("x-ray "+EMOJI+".png"));
			Assert.AreEqual("a_b_c.txt",TextFit.FileName("a\uD83Db\uDE00c.txt"),"half a character");
			Assert.AreEqual("a_b_c.txt",TextFit.FileName("a/b:c.txt"));
			Assert.AreEqual("José 日本.txt",TextFit.FileName("José 日本.txt"));
		}

		[TestMethod]
		public void PatientsFolderAndFiles_KeepTheNumber() {
			Patient patient=new Patient { PatNum=1234567890123456789,LName=new string('A',100),FName=new string('B',100) };
			string folder=ImageStore.GetImageFolderName(patient);
			Assert.IsTrue(ColumnWidths.Get<Patient>(nameof(Patient.ImageFolder)).Fits(folder),folder.Length.ToString());
			StringAssert.EndsWith(folder,"A1234567890123456789");
			Assert.AreNotEqual(folder,ImageStore.GetImageFolderName(new Patient { PatNum=1234567890123456788,LName=patient.LName,FName=patient.FName }));
			Assert.AreEqual("OBrienSmithAnaMaría1001",ImageStore.GetImageFolderName(new Patient { PatNum=1001,LName="O'Brien-Smith",FName="Ana María" }));
			Assert.AreEqual("Sm_ith7",ImageStore.GetImageFolderName(new Patient { PatNum=7,LName="Sm\U00020000ith",FName="" }),"a letter beyond U+FFFF");
			string fileName=Documents.GenerateUniqueFileName(".jpg",patient,"987");
			StringAssert.EndsWith(fileName,"B987.jpg");
			Assert.IsTrue(fileName.Length<=127);
			Assert.AreEqual("SampleJane987.jpg",Documents.GenerateUniqueFileName(".jpg",new Patient { LName="Sample",FName="Jane" },"987"));
		}
		#endregion File names

		#region Prescriptions of an e-prescribing service
		private static readonly string _directions=string.Join(" ",Enumerable.Range(1,60).Select(x => "word"+x));

		[TestMethod]
		public void Directions_ThatFit_AreAsTheyWere() {
			RxPat rxPat=new RxPat { Sig="Take 1 daily",Notes="Call first" };
			Assert.AreEqual("Take 1 daily",ErxTexts.MakeStored(rxPat,null));
			Assert.AreEqual("Take 1 daily|Call first|",rxPat.Sig+"|"+rxPat.Notes+"|"+rxPat.PatientInstruction);
		}

		[TestMethod]
		public void Directions_TooLong_AreWholeInPatientInstructions_Once() {
			RxPat rxPatOld=new RxPat { Sig="Take 1 daily",PatientInstruction="Drink water." };
			RxPat rxPat=new RxPat { Sig=_directions };
			Assert.AreEqual(_directions,ErxTexts.MakeStored(rxPat,rxPatOld),"the medication list has them whole");
			Assert.IsTrue(rxPat.Sig.Length<=255 && rxPat.Sig.EndsWith("... (see Patient Instructions)",StringComparison.Ordinal),rxPat.Sig);
			Assert.IsTrue(_directions.StartsWith(rxPat.Sig.Replace(ErxTexts.SIG_MARK,"")+" ",StringComparison.Ordinal),"at the end of a word");
			Assert.AreEqual("Directions:\r\n"+_directions+"\r\n\r\nDrink water.",rxPat.PatientInstruction);
			//The next sync, with nothing changed.
			RxPat rxPatAgain=new RxPat { Sig=_directions };
			ErxTexts.MakeStored(rxPatAgain,rxPat);
			Assert.AreEqual(rxPat.Sig+"|"+rxPat.PatientInstruction,rxPatAgain.Sig+"|"+rxPatAgain.PatientInstruction);
			//After Edit Rx saved it, whose box ends a line with one character.
			rxPat.PatientInstruction=rxPat.PatientInstruction.Replace("\r\n","\n");
			RxPat rxPatEdited=new RxPat { Sig=_directions };
			ErxTexts.MakeStored(rxPatEdited,rxPat);
			Assert.AreEqual("Directions:\r\n"+_directions+"\r\n\r\nDrink water.",rxPatEdited.PatientInstruction);
		}

		///<summary>The old directions must not stay in what prints for the patient.</summary>
		[TestMethod]
		public void Directions_Changed_ReplaceTheOldOnes() {
			RxPat rxPat=new RxPat { Sig=_directions+"\r\n\r\nthen stop" };
			ErxTexts.MakeStored(rxPat,new RxPat { PatientInstruction="Drink water." });
			Assert.AreEqual("Directions:\r\n"+_directions+"\r\nthen stop\r\n\r\nDrink water.",rxPat.PatientInstruction,"no blank line within");
			RxPat rxPatShort=new RxPat { Sig="Take 1 daily" };
			ErxTexts.MakeStored(rxPatShort,rxPat);
			Assert.AreEqual("Take 1 daily|Drink water.",rxPatShort.Sig+"|"+rxPatShort.PatientInstruction);
		}

		///<summary>Notes do not print: too long, they are cut, and no word of them is in a field that prints.</summary>
		[TestMethod]
		public void Notes_TooLong_AreCut_AndAreInNoOtherField() {
			RxPat rxPat=new RxPat { Sig=_directions,Notes=string.Concat(Enumerable.Repeat("internal remark ",40)) };
			ErxTexts.MakeStored(rxPat,null);
			Assert.IsTrue(rxPat.Notes.Length<=255 && rxPat.Notes.EndsWith("...",StringComparison.Ordinal),rxPat.Notes);
			foreach(FieldInfo fieldInfo in typeof(RxPat).GetFields().Where(x => x.FieldType==typeof(string) && x.Name!=nameof(RxPat.Notes))) {
				Assert.IsFalse(((string?)fieldInfo.GetValue(rxPat)??"").Contains("internal"),fieldInfo.Name);
			}
		}
		#endregion Prescriptions of an e-prescribing service
	}
}
