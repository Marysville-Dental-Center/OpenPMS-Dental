// The spoken endodontic measurements (SCRIBE-2; docs/port-notes/SCRIBE-2.md): canal, working length, reference point and file size into a line for the note, and what
// must not be read. Synthetic phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class EndoReaderTests {
		[TestMethod]
		[DataRow("Tooth thirty, MB twenty-one, reference MB cusp, size 25.","#30: MB 21 mm, reference MB cusp, file 25")]
		[DataRow("30 mesiobuccal canal 21 millimeters from the mesiobuccal cusp","#30: MB 21 mm, reference MB cusp")]
		[DataRow("Tooth 30: MB 21, ML 20.5, D 22","#30: MB 21 mm; ML 20.5 mm; D 22 mm")]
		[DataRow("tooth 30 MB twenty one and a half to a 30 file","#30: MB 21.5 mm, file 30")]
		[DataRow("tooth 30 distal twenty point five mm, master apical file 40","#30: D 20.5 mm, file 40")]
		[DataRow("tooth 14 MB2 19 mm","#14: MB2 19 mm")]
		[DataRow("tooth 14 MB two canal nineteen, palatal 22, palatal cusp, file size 35","#14: MB2 19 mm; P 22 mm, reference P cusp, file 35")]
		[DataRow("tooth 8 single canal working length 23, reference incisal edge","#8: Canal 23 mm, reference incisal edge")]
		[DataRow("tooth 8 canal 23 size 45 incisal edge reference","#8: Canal 23 mm, reference incisal edge, file 45")]
		[DataRow("number 19 mid mesial 20 and distolingual 21","#19: MM 20 mm; DL 21 mm")]
		public void Read(string text,string line) {
			EndoReading endoReading=new EndoReader(ToothNumberingNomenclature.Universal).Read(text);
			Assert.AreEqual(line,endoReading.Line,text);
			Assert.IsTrue(endoReading.IsRead);
			Assert.AreEqual("",endoReading.WordsNotRead);
		}

		[TestMethod]
		//Two numbers, and nothing says which is which
		[DataRow("tooth 30 MB 21 25")]
		[DataRow("tooth 30 MB twenty, one")]
		//No length of a canal
		[DataRow("tooth 30 MB 9")]
		[DataRow("tooth 30 MB 45")]
		[DataRow("tooth 30 MB 211")]
		[DataRow("tooth 30 MB")]
		//No file size
		[DataRow("tooth 30 MB 21 size 27")]
		[DataRow("tooth 30 MB 21, 25")]
		//Not of the grammar
		[DataRow("tooth 30 MB 21 maybe 22")]
		[DataRow("tooth 30 MB is calcified")]
		[DataRow("tooth 30 MB 21 MB 22")]
		[DataRow("tooth 33 MB 21")]
		[DataRow("the canals are open")]
		[DataRow("")]
		public void NotRead(string text) {
			EndoReading endoReading=new EndoReader(ToothNumberingNomenclature.Universal).Read(text);
			Assert.IsFalse(endoReading.IsRead,text);
			Assert.AreEqual("",endoReading.Line);
			Assert.AreEqual(text,endoReading.WordsNotRead);
		}

		[TestMethod]
		[DataRow("tooth 46 MB 21",ToothNumberingNomenclature.FDI,"#46: MB 21 mm")]
		[DataRow("tooth four six MB 21",ToothNumberingNomenclature.FDI,"#46: MB 21 mm")]
		[DataRow("lower right six MB 21",ToothNumberingNomenclature.Palmer,"#LR6: MB 21 mm")]
		public void InOtherNumberings(string text,ToothNumberingNomenclature numbering,string line) {
			EndoReading endoReading=new EndoReader(numbering).Read(text);
			Assert.AreEqual(line,endoReading.Line);
			Assert.AreEqual("30",endoReading.ToothNum);
		}

		[TestMethod]
		public void TheToothHoldsForThePhrasesAfterIt_UntilOneIsLostOrNotRead() {
			EndoReader endoReader=new EndoReader(ToothNumberingNomenclature.Universal);
			Assert.IsTrue(endoReader.Read("MB 21").IsToothMissing);
			Assert.AreEqual("30",endoReader.Read("tooth thirty").ToothNum);
			Assert.AreEqual("#30: MB 21 mm",endoReader.Read("MB 21").Line);
			Assert.AreEqual("#30: ML 20 mm",endoReader.Read("and ML 20").Line);
			endoReader.Lost();
			Assert.IsTrue(endoReader.Read("D 22").IsToothMissing);
			endoReader.SetTooth("19");
			Assert.AreEqual("#19: D 22 mm",endoReader.Read("D 22").Line);
			endoReader.Read("let me see that film");
			Assert.IsTrue(endoReader.Read("D 22").IsToothMissing);
		}
	}
}
