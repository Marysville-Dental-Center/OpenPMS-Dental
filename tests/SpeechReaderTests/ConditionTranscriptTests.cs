// Measures the conditions reader on transcripts with what was meant (docs/port-notes/SCRIBE-2.md, "Measuring transcripts", has the form of the files): items right,
// right but doubted, wrong, and not read. It runs only when OPMS_CONDITION_TRANSCRIPTS names a folder of them, and prints numbers, never what was said. The form itself,
// and the counting, are tested always, on the synthetic file below.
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
	public class ConditionTranscriptTests {
		public const string VARIABLE_NAME="OPMS_CONDITION_TRANSCRIPTS";

		public TestContext TestContext { get; set; }=null!;

		private const string SAMPLE="# numbering: Universal\n\n"
			+"Missing one, sixteen,\t-1, -16\n"
			+"17 and 32.\t-17, -32\n"
			+"Existing crown on fourteen.\t14 Crown\n"
			+"(lost)\t15 Crown\n"
			+"MO amalgam on three.\t3 Amalgam MO\n"
			+"Root canal on 13\t30 RootCanal\n"
			+"Open a little wider.\t\n";

		private class Counts {
			public int Right;
			public int Doubted;
			///<summary>Given without a doubt, and not what was meant. This is the figure that matters.</summary>
			public int Wrong;
			///<summary>Doubted, and not what was meant.</summary>
			public int WrongDoubted;
			public int NotRead;

			public void Add(Counts counts) {
				Right+=counts.Right;
				Doubted+=counts.Doubted;
				Wrong+=counts.Wrong;
				WrongDoubted+=counts.WrongDoubted;
				NotRead+=counts.NotRead;
			}

			public override string ToString() {
				return "right "+Right+" ("+Doubted+" of them doubted), wrong "+Wrong+", wrong and doubted "+WrongDoubted+", not read "+NotRead+" of "+(Right+NotRead)+" expected";
			}
		}

		private static Counts Measure(string[] arrayLines,string name) {
			ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal;
			ExamDictation? examDictation=null;
			List<string> listMeant=new List<string>();
			for(int i=0;i<arrayLines.Length;i++) {
				string line=arrayLines[i].TrimEnd('\r','\n');
				if(line.Trim()=="") {
					continue;
				}
				if(line[0]=='#') {
					Assert.IsNull(examDictation,name+", line "+(i+1).ToString(CultureInfo.InvariantCulture)+": the settings come before the phrases.");
					string[] arrayParts=line.Substring(1).Split(new[] { ':' },2);
					if(arrayParts.Length==2 && arrayParts[0].Trim()=="numbering") {
						numbering=(ToothNumberingNomenclature)Enum.Parse(typeof(ToothNumberingNomenclature),arrayParts[1].Trim());
					}
					continue;
				}
				examDictation??=new ExamDictation(numbering);
				string[] arrayColumns=line.Split('\t');
				examDictation.Say(arrayColumns[0]);
				if(arrayColumns.Length>1) {
					listMeant.AddRange(arrayColumns[1].Split(',').Select(x => x.Trim()).Where(x => x!=""));
				}
			}
			Counts counts=new Counts();
			if(examDictation==null) {
				return counts;
			}
			examDictation.Apply(examDictation.Reader.Finish());
			foreach(SpokenCondition item in examDictation.DictItems.Values) {
				bool isDoubted=item.Doubts!=ConditionDoubt.None;
				if(listMeant.Remove(ExamDictation.Describe(item).TrimEnd('?'))) {
					counts.Right++;
					counts.Doubted+=isDoubted ? 1 : 0;
				}
				else if(isDoubted) {
					counts.WrongDoubted++;
				}
				else {
					counts.Wrong++;
				}
			}
			counts.NotRead=listMeant.Count;
			return counts;
		}

		[TestMethod]
		public void TheFormAndTheCounting() {
			Counts counts=Measure(SAMPLE.Split('\n'),"the sample");
			Assert.AreEqual(6,counts.Right);
			Assert.AreEqual(1,counts.Doubted,"The amalgam after the phrase lost");
			Assert.AreEqual(1,counts.Wrong,"30 said and 13 transcribed: no text can tell");
			Assert.AreEqual(0,counts.WrongDoubted);
			Assert.AreEqual(2,counts.NotRead);
		}

		[TestMethod]
		public void Transcripts() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_NAME);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive(VARIABLE_NAME+" is not set: set it to a folder of transcripts of exams (docs/port-notes/SCRIBE-2.md) to measure the reader.");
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
