// The conditions reader (SCRIBE-2; docs/specs/scribe-structured-entry.md, section 4; docs/port-notes/SCRIBE-2.md): what a dentist says at an exam, in every tooth
// numbering and with the known mishearings, the phrases that must not be read, corrections, and phrases cut in awkward places. Synthetic phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	///<summary>A dictation as the window has it: the answers applied one after another.</summary>
	internal sealed class ExamDictation {
		public readonly ConditionsReader Reader;
		public readonly SortedDictionary<int,SpokenCondition> DictItems=new SortedDictionary<int,SpokenCondition>();
		public readonly List<WordsNotRead> ListNotRead=new List<WordsNotRead>();
		public ConditionReading ReadingLast=new ConditionsReader(ToothNumberingNomenclature.Universal).Finish();

		public ExamDictation(ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal) {
			Reader=new ConditionsReader(numbering);
		}

		///<summary>Phrases separated by "|"; "(lost)" is a phrase lost. Then the end.</summary>
		public static ExamDictation Of(string text,ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal) {
			ExamDictation examDictation=new ExamDictation(numbering);
			foreach(string phrase in text.Split('|')) {
				examDictation.Say(phrase);
			}
			examDictation.Apply(examDictation.Reader.Finish());
			return examDictation;
		}

		public ConditionReading Say(string phrase) {
			ConditionReading reading=phrase.Trim()=="(lost)" ? Reader.Lost() : Reader.Read(phrase);
			Apply(reading);
			return reading;
		}

		public void Apply(ConditionReading reading) {
			ReadingLast=reading;
			foreach(int id in reading.Removed) {
				Assert.IsTrue(DictItems.Remove(id),"Removed twice, or never there.");
			}
			foreach(SpokenCondition item in reading.Changed) {
				Assert.IsTrue(DictItems.ContainsKey(item.Id),"Changed and never there.");
				DictItems[item.Id]=item;
			}
			foreach(SpokenCondition item in reading.Added) {
				Assert.IsFalse(DictItems.ContainsKey(item.Id),"Added twice.");
				DictItems[item.Id]=item;
				Assert.AreEqual(item.Words,Reader.Text.Substring(item.Start,item.Length).Replace('\n',' '),"The words it came from");
			}
			foreach(WordsNotRead wordsNotRead in reading.NotRead) {
				ListNotRead.Add(wordsNotRead);
				Assert.AreEqual(wordsNotRead.Words,Reader.Text.Substring(wordsNotRead.Start,wordsNotRead.Length));
			}
		}

		///<summary>"-19" missing, "14 Crown", "3 Amalgam MO", "14 Crown here", "19 finding O", "U Denture"; "?" after one that is doubted.</summary>
		public static string Describe(SpokenCondition item) {
			string place=item.ToothNum+item.Area+(item.IsMouth ? "mouth" : "");
			string text=item.Kind==ConditionKind.MissingTooth ? "-"+place : (item.Kind==ConditionKind.Finding ? place+" finding" : place+" "+item.WorkKey);
			return text+(item.Surfaces=="" ? "" : " "+item.Surfaces)+(item.IsDoneHere ? " here" : "")
				+(item.ListTeethReplaced.Count==0 ? "" : " for "+string.Join(" ",item.ListTeethReplaced))+(item.Doubts==ConditionDoubt.None ? "" : "?");
		}

		public string Items {
			get {
				return string.Join(", ",DictItems.Values.Select(x => Describe(x)));
			}
		}
	}

	[TestClass]
	public class ConditionsReaderTests {
		private static void AssertReads(string text,string expected,ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal) {
			ExamDictation examDictation=ExamDictation.Of(text,numbering);
			Assert.AreEqual(expected,examDictation.Items,text);
			Assert.AreEqual("",string.Join("/",examDictation.ListNotRead.Select(x => x.Reason)),"All of it: "+text);
		}

		[TestMethod]
		//Missing teeth
		[DataRow("Nineteen missing.","-19")]
		[DataRow("Tooth 19 is missing.","-19")]
		[DataRow("Number nineteen missing","-19")]
		[DataRow("#19 missing","-19")]
		[DataRow("Missing one, sixteen, seventeen and thirty-two.","-1, -16, -17, -32")]
		[DataRow("Missing teeth 1, 16, 17, and 32.","-1, -16, -17, -32")]
		[DataRow("Missing teeth are 1, 16, 17, and 32.","-1, -16, -17, -32")]
		[DataRow("1, 16, 17 and 32 are missing","-1, -16, -17, -32")]
		[DataRow("missing 1 16 17 32","-1, -16, -17, -32")]
		[DataRow("Missing No. 14.","-14")]
		[DataRow("Congenitally missing 7 and 10","-7, -10")]
		[DataRow("Missing fourteen through sixteen","-14, -15, -16")]
		[DataRow("Missing 14 to 16","-14, -15, -16")]
		[DataRow("Missing 14-16","-14, -15, -16")]
		[DataRow("Missing 3 and 14 through 16","-3, -14, -15, -16")]
		[DataRow("All wisdom teeth are missing","-1, -16, -17, -32")]
		[DataRow("Missing all four third molars","-1, -16, -17, -32")]
		[DataRow("Both lower wisdom teeth are missing","-17, -32")]
		[DataRow("Edentulous lower right quadrant","-25, -26, -27, -28, -29, -30, -31, -32")]
		[DataRow("Upper left quadrant is edentulous","-9, -10, -11, -12, -13, -14, -15, -16")]
		[DataRow("um, nineteen, uh, missing","-19")]
		//Existing work
		[DataRow("Existing crown on fourteen.","14 Crown")]
		[DataRow("Crown on 14","14 Crown")]
		[DataRow("There's an existing crown on tooth number 14","14 Crown")]
		[DataRow("Crown on No. 14","14 Crown")]
		[DataRow("Fourteen has a crown","14 Crown")]
		[DataRow("fourteen crown","14 Crown")]
		[DataRow("On 14 there is a PFM crown.","14 CrownPfm")]
		[DataRow("P.F.M. on 14","14 CrownPfm")]
		[DataRow("Porcelain fused to metal crown on 14","14 CrownPfm")]
		[DataRow("zirconia crown on nineteen","19 CrownZirconia")]
		[DataRow("e.max crown on 8","8 CrownCeramic")]
		[DataRow("full gold crown on 31","31 CrownGold")]
		[DataRow("MO amalgam on three","3 Amalgam MO")]
		[DataRow("Mesial occlusal amalgam on tooth three","3 Amalgam MO")]
		[DataRow("M.O.D. amalgam on 3","3 Amalgam MOD")]
		[DataRow("M O D composite on 3","3 Composite MOD")]
		[DataRow("Tooth 3, MO, amalgam.","3 Amalgam MO")]
		[DataRow("three MO amalgam","3 Amalgam MO")]
		[DataRow("Amalgam on three, MO","3 Amalgam MO")]
		[DataRow("amalgam MO on 3","3 Amalgam MO")]
		[DataRow("Buccal composite on 19","19 Composite B")]
		[DataRow("Composite on 3","3 Composite")]
		[DataRow("DO onlay on 30","30 Onlay OD")]
		[DataRow("Root canal on thirty","30 RootCanal")]
		[DataRow("Root canal and crown on thirty","30 RootCanal, 30 Crown")]
		[DataRow("root canal, crown on 30","30 RootCanal, 30 Crown")]
		[DataRow("Root canal, post and core, and zirconia crown on 30","30 RootCanal, 30 PostCore, 30 CrownZirconia")]
		[DataRow("Thirty has a root canal and a crown","30 RootCanal, 30 Crown")]
		[DataRow("Implant at nineteen","19 Implant")]
		[DataRow("implant crown on 19","19 ImplantCrown")]
		[DataRow("Sealants on 3, 14, 19 and 30","3 Sealant, 14 Sealant, 19 Sealant, 30 Sealant")]
		[DataRow("Two crowns on 8 and 9","8 Crown, 9 Crown")]
		[DataRow("Veneers on six through eleven","6 Veneer, 7 Veneer, 8 Veneer, 9 Veneer, 10 Veneer, 11 Veneer")]
		[DataRow("Upper denture","U Denture")]
		[DataRow("full upper denture and lower partial","U Denture, L PartialDenture")]
		[DataRow("Upper and lower dentures","U Denture, L Denture")]
		[DataRow("lower partial denture replacing 18, 19 and 30","L PartialDenture for 18 19 30")]
		[DataRow("The patient has a night guard","mouth NightGuard")]
		[DataRow("upper night guard","U NightGuard")]
		[DataRow("Scaling and root planing upper right and lower right","UR ScalingRootPlaning, LR ScalingRootPlaning")]
		[DataRow("Crown on 14, done here","14 Crown here")]
		[DataRow("Crown done here on 14","14 Crown here")]
		[DataRow("Root canal on thirty, done elsewhere.","30 RootCanal")]
		[DataRow("Crown on 14, MO amalgam on 3, and 19 is missing","14 Crown, 3 Amalgam MO, -19")]
		[DataRow("Crown on 14. MO amalgam on 3. 19 missing.","14 Crown, 3 Amalgam MO, -19")]
		[DataRow("crown on fourteen MO amalgam on three nineteen missing","14 Crown, 3 Amalgam MO, -19")]
		//Bridges
		[DataRow("Bridge from 3 to 5 with pontic on 4","3 BridgeRetainer, 4 Pontic, 5 BridgeRetainer")]
		[DataRow("Three-unit bridge three to five, four is the pontic","3 BridgeRetainer, 4 Pontic, 5 BridgeRetainer")]
		[DataRow("Bridge with abutments 3 and 5 and pontic 4","3 BridgeRetainer, 5 BridgeRetainer, 4 Pontic")]
		[DataRow("Bridge on 3, 4 and 5, abutments 3 and 5","3 BridgeRetainer, 4 Pontic, 5 BridgeRetainer")]
		[DataRow("Bridge 18 to 21, pontics 19 and 20","18 BridgeRetainer, 19 Pontic, 20 Pontic, 21 BridgeRetainer")]
		[DataRow("Bridge from 3 to 5","3 Bridge?, 4 Bridge?, 5 Bridge?")]
		[DataRow("Pontic on 4","4 Pontic")]
		//Bridges by material
		[DataRow("PFM bridge from 3 to 5 with pontic on 4","3 BridgeRetainerPfm, 4 PonticPfm, 5 BridgeRetainerPfm")]
		[DataRow("P.F.M. bridge 3 to 5, pontic 4","3 BridgeRetainerPfm, 4 PonticPfm, 5 BridgeRetainerPfm")]
		[DataRow("Three-unit porcelain fused to metal bridge 3 to 5, 4 is the pontic","3 BridgeRetainerPfm, 4 PonticPfm, 5 BridgeRetainerPfm")]
		[DataRow("PFM three unit bridge 3 to 5, 4 is the pontic","3 BridgeRetainerPfm, 4 PonticPfm, 5 BridgeRetainerPfm")]
		[DataRow("Ceramic bridge 3 to 5, pontic on 4","3 BridgeRetainerCeramic, 4 PonticCeramic, 5 BridgeRetainerCeramic")]
		[DataRow("There's an existing zirconia bridge 3 to 5, pontic on 4","3 BridgeRetainerCeramic, 4 PonticCeramic, 5 BridgeRetainerCeramic")]
		[DataRow("3 to 5 is a zirconia bridge, 4 is the pontic","3 BridgeRetainerCeramic, 4 PonticCeramic, 5 BridgeRetainerCeramic")]
		[DataRow("Full metal bridge with abutments 18 and 20 and pontic 19","18 BridgeRetainerMetal, 20 BridgeRetainerMetal, 19 PonticMetal")]
		[DataRow("gold bridge 18 to 20, pontic 19, done here","18 BridgeRetainerMetal here, 19 PonticMetal here, 20 BridgeRetainerMetal here")]
		[DataRow("fixed PFM bridge 3 to 5, pontic on 4","3 BridgeRetainerPfm, 4 PonticPfm, 5 BridgeRetainerPfm")]
		[DataRow("PFM bridge 3 to 5","3 BridgePfm?, 4 BridgePfm?, 5 BridgePfm?")]
		[DataRow("zirconia pontic on 4","4 PonticCeramic")]
		[DataRow("gold bridge with abutments 28 and 30 and pontic 20","28 BridgeRetainerMetal?, 30 BridgeRetainerMetal?, 20 PonticMetal?")]
		[DataRow("PFM retainer crown on 3","3 BridgeRetainerPfm")]
		[DataRow("Crown on 14, PFM bridge 3 to 5, pontic on 4","14 Crown, 3 BridgeRetainerPfm, 4 PonticPfm, 5 BridgeRetainerPfm")]
		[DataRow("PFM crown on 14, bridge 3 to 5, pontic on 4","14 CrownPfm, 3 BridgeRetainer, 4 Pontic, 5 BridgeRetainer")]
		//Findings
		[DataRow("Watch nineteen occlusal","19 finding O")]
		[DataRow("Watch nineteen, incipient caries on the occlusal.","19 finding O")]
		[DataRow("Caries on three mesial","3 finding M")]
		[DataRow("three mesial caries","3 finding M")]
		[DataRow("MO caries into dentin on 3","3 finding MO")]
		[DataRow("caries on the distal of 14","14 finding D")]
		[DataRow("Fracture on eight","8 finding")]
		[DataRow("Tooth 8 is fractured","8 finding")]
		[DataRow("broken MO amalgam on 3","3 finding MO")]
		[DataRow("recurrent decay under the crown on 14","14 finding")]
		[DataRow("caries and fracture on 8","8 finding")]
		[DataRow("17 and 32 are impacted","17 finding, 32 finding")]
		[DataRow("heavy wear on the lower arch","L finding")]
		[DataRow("generalized attrition","mouth finding")]
		[DataRow("Caries on 3 mesial, fracture on 8","3 finding M, 8 finding")]
		[DataRow("30 has a fractured lingual cusp","30 finding L")]
		[DataRow("Watch the crown on 30.","30 finding")]
		[DataRow("failing implant at 19","19 finding")]
		[DataRow("14 mesial caries 15 crown","14 finding M, 15 Crown")]
		//How it is written
		[DataRow("Number nineteen, M-O-D amalgam.","19 Amalgam MOD")]
		[DataRow("Tooth #19: MOD amalgam","19 Amalgam MOD")]
		[DataRow("#3-MO amalgam","3 Amalgam MO")]
		[DataRow("missing #3 & #4","-3, -4")]
		[DataRow("Missing 1-3, 14-16.","-1, -2, -3, -14, -15, -16")]
		[DataRow("I see an old crown on 14","14 Crown")]
		[DataRow("Number 8 has had a root canal.","8 RootCanal")]
		//The known mishearings
		[DataRow("ammo amalgam on three","3 Amalgam MO")]
		[DataRow("buckle composite on 19","19 Composite B")]
		[DataRow("crown on tooth for","4 Crown")]
		[DataRow("crown on tooth to","2 Crown")]
		[DataRow("crown on to 14","14 Crown?")]
		//A correction in the same breath
		[DataRow("Missing sixteen, no, seventeen","-17")]
		[DataRow("Missing 1, 16, sorry, 17","-1, -17")]
		[DataRow("Missing 1, 16, I mean 17, and 32","-1, -17, -32")]
		public void Read(string text,string expected) {
			AssertReads(text,expected);
			ExamDictation examDictation=new ExamDictation();
			examDictation.Apply(examDictation.Reader.ReadTranscript(text));
			Assert.AreEqual(expected,examDictation.Items,"As a recording: "+text);
		}

		[TestMethod]
		public void CompletelyEdentulous() {
			AssertReads("Completely edentulous.",string.Join(", ",Enumerable.Range(1,32).Select(x => "-"+x.ToString(CultureInfo.InvariantCulture))));
			AssertReads("Edentulous upper arch",string.Join(", ",Enumerable.Range(1,16).Select(x => "-"+x.ToString(CultureInfo.InvariantCulture))));
			AssertReads("Missing all lower teeth",string.Join(", ",Enumerable.Range(17,16).Select(x => "-"+x.ToString(CultureInfo.InvariantCulture))));
		}

		///<summary>Phrases that must not be read: every one is given back as it was said, and no item comes of it.</summary>
		[TestMethod]
		//Not said to be there
		[DataRow("no crown on 14",ConditionNotReadReason.NotUnderstood)]
		[DataRow("No missing teeth.",ConditionNotReadReason.NotUnderstood)]
		[DataRow("No caries on three",ConditionNotReadReason.NotUnderstood)]
		[DataRow("19 is not missing",ConditionNotReadReason.NotUnderstood)]
		[DataRow("nothing on 14",ConditionNotReadReason.NotUnderstood)]
		[DataRow("crown on 14?",ConditionNotReadReason.Question)]
		[DataRow("crown on 14 or 15",ConditionNotReadReason.NotUnderstood)]
		[DataRow("maybe a crown on 14",ConditionNotReadReason.NotUnderstood)]
		[DataRow("missing all but 8",ConditionNotReadReason.NotUnderstood)]
		[DataRow("missing all teeth except 8 and 9",ConditionNotReadReason.NotUnderstood)]
		[DataRow("There used to be a crown on 14.",ConditionNotReadReason.NotUnderstood)]
		[DataRow("The crown on 14 is missing.",ConditionNotReadReason.Incomplete)]
		[DataRow("Missing filling on 14.",ConditionNotReadReason.Incomplete)]
		[DataRow("14 is missing a crown",ConditionNotReadReason.Incomplete)]
		[DataRow("19 implant, no crown",ConditionNotReadReason.NotUnderstood)]
		[DataRow("the implant at 19 failed",ConditionNotReadReason.Incomplete)]
		//Of how many teeth
		[DataRow("Implants at 19 and 30 with crowns",ConditionNotReadReason.Incomplete)]
		[DataRow("Implants at 19 and 30 have crowns",ConditionNotReadReason.Incomplete)]
		[DataRow("missing 5, 3 has a crown and 14 have crowns",ConditionNotReadReason.Incomplete)]
		//Treatment, not an observation
		[DataRow("Plan MO composite on three",ConditionNotReadReason.Treatment)]
		[DataRow("three MO caries, plan composite",ConditionNotReadReason.Treatment)]
		[DataRow("14 needs a crown",ConditionNotReadReason.Treatment)]
		[DataRow("Do a crown on 14",ConditionNotReadReason.Treatment)]
		[DataRow("Completed MO composite on three",ConditionNotReadReason.Treatment)]
		[DataRow("Crown on 14 done today",ConditionNotReadReason.Treatment)]
		[DataRow("extraction of 32",ConditionNotReadReason.Treatment)]
		[DataRow("replace the crown on 14",ConditionNotReadReason.Treatment)]
		//A tooth that is not certain
		[DataRow("crown on two fourteen",ConditionNotReadReason.Ambiguous)]
		[DataRow("missing 2 14 and 19",ConditionNotReadReason.Ambiguous)]
		[DataRow("missing one to sixteen",ConditionNotReadReason.Incomplete)]
		[DataRow("missing twenty, three",ConditionNotReadReason.Ambiguous)]
		[DataRow("missing twenty 3",ConditionNotReadReason.Ambiguous)]
		[DataRow("missing fifteen, thirty two has a veneer",ConditionNotReadReason.Ambiguous)]
		[DataRow("missing 1617",ConditionNotReadReason.NotUnderstood)]
		[DataRow("missing 116",ConditionNotReadReason.NotUnderstood)]
		[DataRow("crown on 33",ConditionNotReadReason.Incomplete)]
		[DataRow("crown on 0",ConditionNotReadReason.Incomplete)]
		[DataRow("missing 14-16-18",ConditionNotReadReason.Incomplete)]
		[DataRow("missing 14 to 19",ConditionNotReadReason.Incomplete)]
		[DataRow("missing 14, 14",ConditionNotReadReason.Incomplete)]
		[DataRow("missing teeth",ConditionNotReadReason.Incomplete)]
		[DataRow("wisdom teeth missing",ConditionNotReadReason.Incomplete)]
		[DataRow("missing 16, no 17",ConditionNotReadReason.NotUnderstood)]
		//A count is not a tooth
		[DataRow("three crowns",ConditionNotReadReason.Incomplete)]
		[DataRow("one crown",ConditionNotReadReason.Incomplete)]
		[DataRow("one missing",ConditionNotReadReason.Incomplete)]
		[DataRow("two cavities",ConditionNotReadReason.Incomplete)]
		[DataRow("two crowns on 8, 9 and 10",ConditionNotReadReason.Incomplete)]
		[DataRow("four unit bridge 3 to 5",ConditionNotReadReason.Incomplete)]
		[DataRow("three surface amalgam on 14",ConditionNotReadReason.NotUnderstood)]
		//Numbers that are something else
		[DataRow("mobility two on 19",ConditionNotReadReason.NotUnderstood)]
		[DataRow("class two mobility 19",ConditionNotReadReason.NotUnderstood)]
		[DataRow("recession 3",ConditionNotReadReason.NotUnderstood)]
		[DataRow("shade A2",ConditionNotReadReason.NotUnderstood)]
		[DataRow("class two composite on three",ConditionNotReadReason.NotUnderstood)]
		//Which surface is of which tooth
		[DataRow("composites on 8 and 9 mesial",ConditionNotReadReason.Incomplete)]
		[DataRow("MO and DO amalgams on 3 and 4",ConditionNotReadReason.Incomplete)]
		[DataRow("MO crown on 14",ConditionNotReadReason.Incomplete)]
		[DataRow("caries on three mesial fracture on eight",ConditionNotReadReason.Ambiguous)]
		[DataRow("crown on 2, 3, 4 MO amalgam",ConditionNotReadReason.Ambiguous)]
		//Porcelain can be ceramic or PFM; a material is said once
		[DataRow("porcelain bridge 3 to 5 pontic 4",ConditionNotReadReason.Incomplete)]
		[DataRow("PFM zirconia bridge 3 to 5 pontic 4",ConditionNotReadReason.Incomplete)]
		//The bridge's parts do not fit
		[DataRow("bridge 3 to 5 pontic 12",ConditionNotReadReason.Incomplete)]
		//Not a kind of work of the list, or one that is two things
		[DataRow("retainer on 8",ConditionNotReadReason.Incomplete)]
		[DataRow("new crown on 14",ConditionNotReadReason.NotUnderstood)]
		[DataRow("temporary crown on 14",ConditionNotReadReason.NotUnderstood)]
		[DataRow("crown on 14 is fractured",ConditionNotReadReason.Incomplete)]
		//Half a statement
		[DataRow("fourteen",ConditionNotReadReason.Incomplete)]
		[DataRow("MO amalgam",ConditionNotReadReason.Incomplete)]
		[DataRow("denture",ConditionNotReadReason.Incomplete)]
		[DataRow("seventeen",ConditionNotReadReason.Incomplete)]
		//Talk
		[DataRow("Open a little wider please",ConditionNotReadReason.NotUnderstood)]
		[DataRow("How have you been",ConditionNotReadReason.NotUnderstood)]
		[DataRow("the crown came off last week",ConditionNotReadReason.NotUnderstood)]
		[DataRow("I'll see you at three",ConditionNotReadReason.Treatment)]
		public void NotRead(string text,ConditionNotReadReason reason) {
			ExamDictation examDictation=ExamDictation.Of(text);
			Assert.AreEqual("",examDictation.Items,text);
			Assert.AreEqual(1,examDictation.ListNotRead.Count,text);
			Assert.AreEqual(text.TrimEnd('.','?'),examDictation.ListNotRead[0].Words,"As it was said");
			Assert.AreEqual(reason,examDictation.ListNotRead[0].Reason,text);
			examDictation=new ExamDictation();
			examDictation.Apply(examDictation.Reader.ReadTranscript(text));
			Assert.AreEqual("",examDictation.Items,"As a recording: "+text);
		}

		#region Numberings
		///<summary>Every tooth in every form it is said, in each numbering, first and last in its sentence and in a list.</summary>
		[TestMethod]
		[DataRow(ToothNumberingNomenclature.Universal)]
		[DataRow(ToothNumberingNomenclature.FDI)]
		[DataRow(ToothNumberingNomenclature.Haderup)]
		[DataRow(ToothNumberingNomenclature.Palmer)]
		public void EveryToothInEveryForm(ToothNumberingNomenclature numbering) {
			for(int tooth=1;tooth<=32;tooth++) {
				string toothNum=tooth.ToString(CultureInfo.InvariantCulture);
				string toothOther=tooth==32 ? "31" : (tooth+1).ToString(CultureInfo.InvariantCulture);
				string labelOther=Tooth.Display(toothOther,numbering);
				foreach(string form in SpokenDentalTests.GetForms(Tooth.Display(toothNum,numbering),numbering)) {
					AssertReads("crown on "+form,toothNum+" Crown",numbering);
					AssertReads("tooth "+form+" is missing","-"+toothNum,numbering);
					AssertReads("caries on "+form+" distal",toothNum+" finding D",numbering);
					if(tooth==2 && numbering==ToothNumberingNomenclature.Universal) {
						continue;
					}
					AssertReads("missing "+form+" and "+labelOther,"-"+toothNum+", -"+toothOther,numbering);
				}
			}
		}

		///<summary>The primary teeth, as they are said in each numbering.</summary>
		[TestMethod]
		[DataRow(ToothNumberingNomenclature.Universal)]
		[DataRow(ToothNumberingNomenclature.FDI)]
		[DataRow(ToothNumberingNomenclature.Haderup)]
		[DataRow(ToothNumberingNomenclature.Palmer)]
		public void EveryPrimaryTooth(ToothNumberingNomenclature numbering) {
			for(char letter='A';letter<='T';letter++) {
				string toothNum=letter.ToString();
				string label=Tooth.Display(toothNum,numbering);
				AssertReads("stainless steel crown on tooth "+label,toothNum+" CrownStainless",numbering);
				AssertReads("tooth "+label+" is missing","-"+toothNum,numbering);
				if(numbering==ToothNumberingNomenclature.Palmer) {
					string words=(label[0]=='U' ? "upper " : "lower ")+(label[1]=='R' ? "right " : "left ")+label[2];
					AssertReads("stainless steel crown on "+words,toothNum+" CrownStainless",numbering);
				}
			}
		}

		[TestMethod]
		[DataRow("Sealants on A, J, K and T","A Sealant, J Sealant, K Sealant, T Sealant")]
		[DataRow("Stainless steel crowns on teeth B and I","B CrownStainless, I CrownStainless")]
		[DataRow("SSC on S","S CrownStainless")]
		[DataRow("MO composite on K","K Composite MO")]
		[DataRow("K, L and S are missing","-K, -L, -S")]
		[DataRow("Sealant on 3 and A","3 Sealant, A Sealant")]
		[DataRow("Tooth K has a crown","K Crown")]
		//A letter that is also a surface or a word is no tooth by itself
		[DataRow("caries on L","")]
		[DataRow("sealant on a","")]
		[DataRow("A crown on 14","14 Crown")]
		[DataRow("a crown","")]
		[DataRow("Missing #s 3 and 4","")]
		[DataRow("MO composite on B","")]
		public void PrimaryLetters(string text,string expected) {
			Assert.AreEqual(expected,ExamDictation.Of(text).Items,text);
		}

		[TestMethod]
		[DataRow("missing 18, 28, 38 and 48",ToothNumberingNomenclature.FDI,"-1, -16, -17, -32")]
		[DataRow("missing one eight and two eight",ToothNumberingNomenclature.FDI,"-1, -16")]
		[DataRow("missing one eight two eight",ToothNumberingNomenclature.FDI,"-1, -16")]
		[DataRow("veneers on 13 to 23",ToothNumberingNomenclature.FDI,"6 Veneer, 7 Veneer, 8 Veneer, 9 Veneer, 10 Veneer, 11 Veneer")]
		[DataRow("missing 1, 8",ToothNumberingNomenclature.FDI,"")]
		[DataRow("missing 8 plus and plus 8",ToothNumberingNomenclature.Haderup,"-1, -16")]
		[DataRow("missing upper right eight and seven",ToothNumberingNomenclature.Palmer,"-1, -2")]
		[DataRow("missing upper right 8, upper left 8",ToothNumberingNomenclature.Palmer,"-1, -16")]
		[DataRow("missing upper right 6 through 8",ToothNumberingNomenclature.Palmer,"-3, -2, -1")]
		[DataRow("missing 8",ToothNumberingNomenclature.Palmer,"")]
		[DataRow("fracture on upper right 6",ToothNumberingNomenclature.Palmer,"3 finding")]
		[DataRow("fracture on upper right|six",ToothNumberingNomenclature.Palmer,"3 finding")]
		public void ListsInOtherNumberings(string text,ToothNumberingNomenclature numbering,string expected) {
			Assert.AreEqual(expected,ExamDictation.Of(text,numbering).Items,text);
		}
		#endregion Numberings

		#region Live phrases
		[TestMethod]
		//Cut in the middle: what waits is joined
		[DataRow("existing crown on|fourteen","14 Crown")]
		[DataRow("existing|crown on fourteen","14 Crown")]
		[DataRow("root|canal on 30","30 RootCanal")]
		[DataRow("root canal and|crown on 30","30 RootCanal, 30 Crown")]
		[DataRow("root canal|and crown on 30","30 RootCanal, 30 Crown")]
		[DataRow("fourteen.|MO amalgam.","14 Amalgam MO")]
		[DataRow("M O.|D amalgam on 3.","3 Amalgam MOD")]
		[DataRow("tooth|nineteen|is missing","-19")]
		[DataRow("nineteen|missing","-19")]
		[DataRow("bridge from three|to five with pontic|on four","3 BridgeRetainer, 4 Pontic, 5 BridgeRetainer")]
		//Whole, and going on
		[DataRow("Missing one, sixteen,|seventeen and thirty-two.","-1, -16, -17, -32")]
		[DataRow("Missing one, sixteen|and seventeen.","-1, -16, -17")]
		[DataRow("Missing 1.|16.|17.|and 32","-1, -16?, -17?, -32?")]
		[DataRow("crown on fourteen|and nineteen","14 Crown, 19 Crown")]
		[DataRow("crown on fourteen|and a crown on nineteen","14 Crown, 19 Crown")]
		[DataRow("crown on fourteen|and nineteen|MO amalgam on three","14 Crown, 19 Crown, 3 Amalgam MO")]
		[DataRow("crown on fourteen|and nineteen|is missing","14 Crown, -19")]
		[DataRow("crown on fourteen and nineteen|is missing","14 Crown, -19")]
		[DataRow("crown on fourteen|done here","14 Crown here")]
		[DataRow("root canal and crown on 30|done here","30 RootCanal here, 30 Crown here")]
		[DataRow("bridge three to five|pontic on four","3 BridgeRetainer, 4 Pontic, 5 BridgeRetainer")]
		[DataRow("zirconia bridge three to five|pontic on four","3 BridgeRetainerCeramic, 4 PonticCeramic, 5 BridgeRetainerCeramic")]
		[DataRow("PFM|bridge three to five with pontic on four","3 BridgeRetainerPfm, 4 PonticPfm, 5 BridgeRetainerPfm")]
		[DataRow("bridge three to five|with pontic on four","3 BridgeRetainer, 4 Pontic, 5 BridgeRetainer")]
		[DataRow("amalgam on three|MO","3 Amalgam MO")]
		[DataRow("watch nineteen|occlusal","19 finding O")]
		[DataRow("crown on fourteen, nineteen missing|MO amalgam on three","14 Crown, -19, 3 Amalgam MO")]
		[DataRow("crown on fourteen, nineteen missing|one and sixteen","14 Crown, 19 Crown, -1, -16")]
		[DataRow("upper|denture","U Denture")]
		[DataRow("two crowns on 8|and 9","8 Crown, 9 Crown")]
		public void Phrases(string text,string expected) {
			AssertReads(text,expected);
		}

		///<summary>What was said next to an item, and lost or not understood, may change what it means: the item is doubted.</summary>
		[TestMethod]
		[DataRow("(lost)|crown on fourteen","14 Crown?")]
		[DataRow("(lost)|crown on fourteen|MO amalgam on three","14 Crown?, 3 Amalgam MO")]
		[DataRow("she always had a|crown on fourteen","14 Crown?")]
		[DataRow("crown on fourteen|not thirteen","14 Crown?")]
		[DataRow("crown on fourteen|needs to be replaced","14 Crown?")]
		[DataRow("three MO caries|plan composite","3 finding MO?")]
		[DataRow("three MO caries|plan composite on 5","3 finding MO")]
		[DataRow("we'll plan a|crown on fourteen","")]
		[DataRow("plan|MO composite on three|crown on fourteen","14 Crown?")]
		[DataRow("plan a crown on 14|MO composite on three","3 Composite MO?")]
		[DataRow("crown on twenty|three","20 Crown?")]
		[DataRow("crown on twenty|three MO amalgam","20 Crown?, 3 Amalgam MO?")]
		[DataRow("crowns on fourteen and nineteen|missing","14 Crown, 19 Crown?")]
		[DataRow("fourteen crown|on nineteen","14 Crown?")]
		[DataRow("crown on fourteen|nineteen|MO amalgam on three","14 Crown, 3 Amalgam MO?")]
		[DataRow("crown|fourteen missing","14?")]
		[DataRow("three MO caries, MO composite on three","3 finding MO, 3 Composite MO?")]
		[DataRow("do composite on three","3 Composite OD?")]
		[DataRow("three missing","-3?")]
		public void Doubted(string text,string expected) {
			Assert.AreEqual(expected=="14?" ? "-14?" : expected,ExamDictation.Of(text).Items,text);
		}

		[TestMethod]
		public void WhatWaitsIsShown_AndGivenBack() {
			ExamDictation examDictation=new ExamDictation();
			ConditionReading reading=examDictation.Say("Existing crown on");
			Assert.AreEqual("Existing crown on",reading.WordsHeld);
			Assert.AreEqual(0,reading.NotRead.Count);
			reading=examDictation.Say("lovely weather");
			Assert.AreEqual("",reading.WordsHeld);
			CollectionAssert.AreEqual(new[] { "Existing crown on","lovely weather" },reading.NotRead.Select(x => x.Words).ToArray());
			examDictation.Say("nineteen");
			Assert.AreEqual(ConditionNotReadReason.Incomplete,examDictation.Reader.Finish().NotRead.Single().Reason);
		}

		[TestMethod]
		public void ALostPhraseHasNoWords() {
			ConditionReading reading=new ConditionsReader(ToothNumberingNomenclature.Universal).Read("[BLANK_AUDIO]");
			Assert.AreEqual(ConditionNotReadReason.Lost,reading.NotRead.Single().Reason);
			Assert.AreEqual("",reading.NotRead.Single().Words);
		}

		[TestMethod]
		public void StopEndsTheMode_AndWhatWaitedIsRead() {
			ExamDictation examDictation=new ExamDictation();
			examDictation.Say("missing 1");
			examDictation.Say("and 16");
			Assert.IsTrue(examDictation.Say("Stop.").IsStop);
			Assert.AreEqual("-1, -16",examDictation.Items);
		}
		#endregion Live phrases

		#region Corrections
		[TestMethod]
		[DataRow("nineteen missing|no, eighteen","-18")]
		[DataRow("nineteen missing|No. Eighteen.","-18")]
		[DataRow("missing one, sixteen and eighteen|no, seventeen","-1, -16, -17")]
		[DataRow("missing one, sixteen and eighteen|no, seventeen|no, nineteen","-1, -16, -19")]
		[DataRow("root canal and crown on thirty|sorry, thirty-one","31 RootCanal, 31 Crown")]
		[DataRow("MO amalgam on three|no, DO","3 Amalgam OD")]
		[DataRow("MO amalgam on three|no, composite","3 Composite MO")]
		[DataRow("MO amalgam on three|correction, DO composite","3 Composite OD")]
		[DataRow("crown on fourteen|correction, crown on fifteen","15 Crown")]
		[DataRow("crown on fourteen|scratch that","")]
		[DataRow("crown on fourteen|MO amalgam on three|undo","14 Crown")]
		[DataRow("crown on fourteen|MO amalgam on three|undo|undo","")]
		[DataRow("crown on fourteen. MO amalgam on three|undo","")]
		[DataRow("crown on fourteen. MO amalgam on three. Undo","14 Crown")]
		[DataRow("crown on fourteen, scratch that","")]
		[DataRow("crown on fourteen|scratch that, crown on fifteen","15 Crown")]
		[DataRow("missing one|and sixteen|crown on 3|undo|undo","-1")]
		[DataRow("nineteen missing|no, eighteen|undo","-19")]
		[DataRow("crown on fourteen|lovely weather|undo","14 Crown")]
		[DataRow("crown on fourteen|crown on|undo","14 Crown")]
		public void Corrected(string text,string expected) {
			Assert.AreEqual(expected,ExamDictation.Of(text).Items,text);
		}

		///<summary>What cannot be a correction for certain changes nothing, and what it may have been about is doubted.</summary>
		[TestMethod]
		[DataRow("nineteen missing|No. 18","-19?")]
		[DataRow("caries on two|no, caries on three","2 finding?")]
		[DataRow("missing fourteen through sixteen|no, seventeen","-14?, -15?, -16?")]
		[DataRow("missing one and sixteen|no, one","-1?, -16?")]
		[DataRow("root canal and crown on thirty|no, DO","30 RootCanal?, 30 Crown?")]
		[DataRow("nineteen missing|no, the other one","-19?")]
		[DataRow("no, seventeen","")]
		[DataRow("crown on fourteen|(lost)|no, seventeen","14 Crown")]
		[DataRow("crown on fourteen|(lost)|undo","14 Crown")]
		public void NotCorrected(string text,string expected) {
			Assert.AreEqual(expected,ExamDictation.Of(text).Items,text);
		}

		[TestMethod]
		public void ACorrectedFindingKeepsItsWordsAndItsId() {
			ExamDictation examDictation=new ExamDictation();
			examDictation.Say("Watch nineteen, incipient caries on the occlusal.");
			ConditionReading reading=examDictation.Say("no, eighteen");
			Assert.AreEqual(1,reading.Changed.Single().Id);
			Assert.AreEqual("Watch eighteen, incipient caries on the occlusal",reading.Changed.Single().Words);
		}
		#endregion Corrections

		[TestMethod]
		public void ItemsAndWordsSayNothingByAccident() {
			ConditionReading reading=new ConditionsReader(ToothNumberingNomenclature.Universal).Read("Crown on 14. Lovely weather");
			Assert.AreEqual("SpokenCondition",reading.Added[0].ToString());
			Assert.AreEqual("WordsNotRead",reading.NotRead[0].ToString());
		}

		[TestMethod]
		public void PlacesInTheWholeText() {
			ConditionsReader reader=new ConditionsReader(ToothNumberingNomenclature.Universal);
			reader.Read("Crown on 14.");
			SpokenCondition item=reader.Read("  And there's an MO amalgam on 3. ").Added.Single();
			Assert.AreEqual("an MO amalgam on 3",item.Words);
			Assert.AreEqual("an MO amalgam on 3",reader.Text.Substring(item.Start,item.Length));
		}

		///<summary>A long recording without a period is not worked on for ever.</summary>
		[TestMethod]
		[Timeout(20000)]
		public void LongTextWithoutPunctuation() {
			ConditionsReader reader=new ConditionsReader(ToothNumberingNomenclature.Universal);
			reader.ReadTranscript(string.Join(" ",Enumerable.Repeat("crown on fourteen caries on three mesial occlusal and missing one sixteen seventeen",100)));
			reader.Reset();
			reader.ReadTranscript("missing "+string.Join(" ",Enumerable.Range(1,55).Select(x => "3")));
			reader.Reset();
			reader.ReadTranscript(string.Join(" ",Enumerable.Repeat("watch the old deep caries",11)));
			reader.Reset();
			reader.ReadTranscript(string.Join(" and ",Enumerable.Repeat("m o d amalgam",14)));
		}
	}
}
