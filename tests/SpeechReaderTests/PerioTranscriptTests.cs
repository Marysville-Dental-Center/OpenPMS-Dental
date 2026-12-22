// Measures the perio reader on transcripts with their expected readings (docs/port-notes/SCRIBE-5.md, "Measuring transcripts", has the form of the files): the
// readings right, wrong and not read. It runs only when OPMS_CHARTING_TRANSCRIPTS names a folder of them, and prints numbers, never what was said. The form
// itself, and the counting, are tested always, on the synthetic file below.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class PerioTranscriptTests {
		public const string VARIABLE_NAME="OPMS_CHARTING_TRANSCRIPTS";

		public TestContext TestContext { get; set; }=null!;

		private const string SAMPLE="# numbering: Universal\n# sequence: MaxillaryFirst\n# missing: 1 16\n\n"
			+"Tooth two facial, three two three.\t2F 3 2 3\n"
			+"434\t3F 4 3 4\n"
			+"(lost)\t4F 3 2 3\n"
			+"545\t5F 5 4 5\n"
			+"Tooth 6 facial 3 2 3 recession 2 2 1\t6F 3 2 3; GingMargin 6F 2 2 1\n"
			+"tooth 7 3 3 3\t7F 3 2 3\n";

		///<summary>Right, wrong and not read.</summary>
		private class Counts {
			public int Right;
			public int Wrong;
			public int NotRead;

			public void Add(Counts counts) {
				Right+=counts.Right;
				Wrong+=counts.Wrong;
				NotRead+=counts.NotRead;
			}

			public override string ToString() {
				return "right "+Right+", wrong "+Wrong+", not read "+NotRead+" of "+(Right+NotRead)+" expected";
			}
		}

		private static Counts Measure(string[] arrayLines,string name) {
			ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal;
			bool isFacialsFirst=false;
			int[] arrayMissing=Array.Empty<int>();
			Exam? exam=null;
			Counts counts=new Counts();
			for(int i=0;i<arrayLines.Length;i++) {
				string line=arrayLines[i].TrimEnd();
				string where=name+", line "+(i+1).ToString(CultureInfo.InvariantCulture);
				if(line=="") {
					continue;
				}
				if(line[0]=='#') {
					Assert.IsNull(exam,where+": the settings come before the phrases.");
					string[] arrayParts=line.Substring(1).Split(new[] { ':' },2);
					string value=arrayParts.Length==2 ? arrayParts[1].Trim() : "";
					switch(arrayParts[0].Trim()) {
						case "numbering":
							numbering=(ToothNumberingNomenclature)Enum.Parse(typeof(ToothNumberingNomenclature),value);
							break;
						case "sequence":
							Assert.IsTrue(value=="MaxillaryFirst" || value=="FacialsFirst",where);
							isFacialsFirst=value=="FacialsFirst";
							break;
						case "missing":
							arrayMissing=value.Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x,CultureInfo.InvariantCulture)).ToArray();
							break;
						default:
							break;//a remark
					}
					continue;
				}
				exam??=new Exam(new Mouth(isFacialsFirst,arrayMissing),numbering);
				string[] arrayColumns=line.Split('\t');
				Dictionary<PerioSite,int> dictExpected=ParseExpected(exam.Mouth,arrayColumns.Length>1 ? arrayColumns[1] : "",where);
				PerioReading perioReading=exam.Say(arrayColumns[0]=="(lost)" ? null : arrayColumns[0]);
				int countRight=0;
				if(perioReading.Actions[0].Command!=PerioCommand.Undo) {
					foreach(PerioAction perioAction in perioReading.Actions.Where(x => x.Kind==PerioActionKind.Reading)) {
						if(dictExpected.TryGetValue(perioAction.Site,out int value) && value==perioAction.Value) {
							countRight++;
						}
						else {
							counts.Wrong++;
						}
					}
				}
				counts.Right+=countRight;
				counts.NotRead+=dictExpected.Count-countRight;
			}
			return counts;
		}

		///<summary>"6F 3 2 3; GingMargin 6F 2 2 1": the tooth (Universal), F or L, and the side's values in the order of the exam's path, x for none.</summary>
		private static Dictionary<PerioSite,int> ParseExpected(Mouth mouth,string text,string where) {
			Dictionary<PerioSite,int> dictExpected=new Dictionary<PerioSite,int>();
			foreach(string side in text.Split(new[] { ';' },StringSplitOptions.RemoveEmptyEntries)) {
				List<string> listParts=side.Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries).ToList();
				PerioSequenceType row=PerioSequenceType.Probing;
				if(Enum.TryParse(listParts[0],out PerioSequenceType rowNamed) && char.IsLetter(listParts[0][0])) {
					row=rowNamed;
					listParts.RemoveAt(0);
				}
				string tooth=listParts[0];
				bool isFacial=tooth.EndsWith("F",StringComparison.Ordinal);
				Assert.IsTrue(isFacial || tooth.EndsWith("L",StringComparison.Ordinal),where+": F or L after the tooth.");
				int toothNum=int.Parse(tooth.Substring(0,tooth.Length-1),CultureInfo.InvariantCulture);
				List<PerioSite> listPerioSites=mouth.GetPath(row).FindAll(x => x.Tooth==toothNum && x.IsFacial==isFacial);
				Assert.AreEqual(listPerioSites.Count,listParts.Count-1,where+": as many values as the side has sites.");
				for(int i=0;i<listPerioSites.Count;i++) {
					if(listParts[i+1]!="x") {
						dictExpected.Add(listPerioSites[i],int.Parse(listParts[i+1],CultureInfo.InvariantCulture));
					}
				}
			}
			return dictExpected;
		}

		[TestMethod]
		public void TheFormAndTheCounting() {
			Counts counts=Measure(SAMPLE.Split('\n'),"the sample");
			Assert.AreEqual(14,counts.Right,"2F, 3F, 6F and its recession, and two of 7F");
			Assert.AreEqual(1,counts.Wrong,"7F said 3 2 3 and transcribed 3 3 3");
			Assert.AreEqual(7,counts.NotRead,"4F lost, 5F refused after it, and the one of 7F");
		}

		[TestMethod]
		public void Transcripts() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_NAME);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive(VARIABLE_NAME+" is not set: set it to a folder of charting transcripts (docs/port-notes/SCRIBE-5.md) to measure the reader.");
			}
			string[] arrayFiles=Directory.GetFiles(folder,"*.tsv");
			Assert.IsTrue(arrayFiles.Length>0,"No .tsv file in the folder "+VARIABLE_NAME+" names.");
			Counts countsAll=new Counts();
			foreach(string file in arrayFiles.OrderBy(x => x,StringComparer.Ordinal)) {
				Counts counts=Measure(File.ReadAllLines(file),Path.GetFileName(file));
				TestContext.WriteLine(Path.GetFileName(file)+": "+counts);
				countsAll.Add(counts);
			}
			TestContext.WriteLine("All: "+countsAll);
		}
	}
}
