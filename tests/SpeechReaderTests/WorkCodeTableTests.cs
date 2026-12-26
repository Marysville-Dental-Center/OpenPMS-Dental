// Setup > Chart > Dictation, Words, without its window (SCRIBE-2b; docs/port-notes/SCRIBE-2b.md): a kind of work found in the words of a practice's own code list, exactly one code or
// none, what is not sure said with it, and the page made of saved choices, AutoCodes and buttons, and the list. Made-up codes and descriptions only: no text of a code set.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class WorkCodeMatcherTests {
		private static WorkCodeMatch Match(PracticeSetup practiceSetup,string workKey,int surfaceCount=0,WorkPosition position=WorkPosition.Any,string arch="",
			WorkDentition dentition=WorkDentition.Any)
		{
			return new WorkCodeMatcher(practiceSetup.Codes).Match(WorkWords.Find(workKey)!,new WorkCodeChoice(workKey,"",surfaceCount,position,arch,dentition));
		}

		[TestMethod]
		[DataRow("Amalgam",1,WorkPosition.Posterior,"","Z1101")]
		[DataRow("Amalgam",4,WorkPosition.Anterior,"","Z1104")]
		[DataRow("Amalgam",5,WorkPosition.Posterior,"","Z1104")]
		[DataRow("Composite",2,WorkPosition.Anterior,"","Z1202")]
		[DataRow("Composite",2,WorkPosition.Posterior,"","Z1302")]
		[DataRow("Sealant",0,WorkPosition.Any,"","Z1401")]
		[DataRow("CrownPfm",0,WorkPosition.Any,"","Z2101")]
		[DataRow("CrownCeramic",0,WorkPosition.Any,"","Z2102")]
		[DataRow("CrownGold",0,WorkPosition.Any,"","Z2103")]
		[DataRow("Buildup",0,WorkPosition.Any,"","Z2201")]
		[DataRow("PostCore",0,WorkPosition.Any,"","Z2202")]
		[DataRow("RootCanal",0,WorkPosition.Anterior,"","Z3101")]
		[DataRow("RootCanal",0,WorkPosition.Premolar,"","Z3102")]
		[DataRow("RootCanal",0,WorkPosition.Molar,"","Z3103")]
		[DataRow("Implant",0,WorkPosition.Any,"","Z4101")]
		[DataRow("PonticPfm",0,WorkPosition.Any,"","Z5101")]
		[DataRow("PonticCeramic",0,WorkPosition.Any,"","Z5102")]
		[DataRow("BridgeRetainerPfm",0,WorkPosition.Any,"","Z5201")]
		[DataRow("BridgeRetainerCeramic",0,WorkPosition.Any,"","Z5202")]
		[DataRow("Denture",0,WorkPosition.Any,"U","Z6101")]
		[DataRow("Denture",0,WorkPosition.Any,"L","Z6102")]
		[DataRow("NightGuard",0,WorkPosition.Any,"","Z7101")]
		public void TheOneThatSaysIt(string workKey,int surfaceCount,WorkPosition position,string arch,string procCode) {
			WorkCodeMatch workCodeMatch=Match(MadeUpList.Create(),workKey,surfaceCount,position,arch,workKey=="Amalgam" || workKey=="Composite" ? WorkDentition.Permanent : WorkDentition.Any);
			Assert.AreEqual(procCode,workCodeMatch.ProcedureCode?.ProcCode,string.Join(",",workCodeMatch.ListSeveral));
			Assert.AreEqual("",string.Join(" ",workCodeMatch.ListDoubts));
		}

		///<summary>What the list does not say is not guessed, however near something else is.</summary>
		[TestMethod]
		[DataRow("Veneer","")]
		[DataRow("Crown","")]
		[DataRow("Filling","")]
		[DataRow("GlassIonomer","")]
		[DataRow("Inlay","")]
		[DataRow("PonticMetal","")]
		[DataRow("BridgeRetainerMetal","")]
		[DataRow("BondedRetainer","")]
		[DataRow("Post","")]
		//Two that fit are none
		[DataRow("ImplantCrown","Z4102,Z4103")]
		[DataRow("ScalingRootPlaning","Z7201,Z7202")]
		public void NoneOrSeveral(string workKey,string several) {
			WorkCodeMatch workCodeMatch=Match(MadeUpList.Create(),workKey,WorkWords.Find(workKey)!.Area==WorkArea.Surfaces ? 1 : 0);
			Assert.IsNull(workCodeMatch.ProcedureCode,workCodeMatch.ProcedureCode?.ProcCode);
			Assert.AreEqual(several,string.Join(",",workCodeMatch.ListSeveral));
		}

		[TestMethod]
		public void OtherTeethAndHiddenCodes() {
			PracticeSetup practiceSetup=MadeUpList.Create();
			Assert.IsNull(Match(practiceSetup,"Composite",2,WorkPosition.Posterior,"",WorkDentition.Primary).ProcedureCode,"It says permanent.");
			Assert.AreEqual("Z2105",Match(practiceSetup,"CrownStainless",dentition:WorkDentition.Primary).ProcedureCode!.ProcCode);
			Assert.IsNull(Match(practiceSetup,"CrownStainless",dentition:WorkDentition.Permanent).ProcedureCode);
			MadeUpList.Add(practiceSetup,2301,TreatmentArea.Tooth,"Veneer",isHidden:true);
			Assert.IsNull(Match(practiceSetup,"Veneer").ProcedureCode,"It cannot be entered.");
			MadeUpList.Add(practiceSetup,2302,TreatmentArea.Mouth,"Veneer");
			Assert.IsNull(Match(practiceSetup,"Veneer").ProcedureCode,"A code of the whole mouth is not a tooth's.");
		}

		///<summary>What is not sure is said, never hidden.</summary>
		[TestMethod]
		public void Doubts() {
			PracticeSetup practiceSetup=MadeUpList.Create();
			Assert.AreEqual("The description says ceramic or porcelain, not zirconia.",string.Join(" ",Match(practiceSetup,"CrownZirconia").ListDoubts));
			Assert.AreEqual("It asks for the teeth it replaces, which must be said too.",string.Join(" ",Match(practiceSetup,"PartialDenture",arch:"U").ListDoubts));
			MadeUpList.Add(practiceSetup,1501,TreatmentArea.Surf,"Glass ionomer","GI",isProsth:true,paintType:ToothPaintingType.FillingDark);
			Assert.AreEqual("The description does not say how many surfaces. The tooth chart draws this code as a dark filling. This code is marked as a prosthesis.",
				string.Join(" ",Match(practiceSetup,"GlassIonomer",2,WorkPosition.Posterior).ListDoubts));
			MadeUpList.Add(practiceSetup,2301,TreatmentArea.Tooth,"Veneer, lumineer style");
			Assert.AreEqual("The description also says \"lumineer style\".",string.Join(" ",Match(practiceSetup,"Veneer").ListDoubts));
			//Its own zirconia code is taken before the ceramic one
			MadeUpList.Add(practiceSetup,2108,TreatmentArea.Tooth,"Crown, zirconia");
			Assert.AreEqual("Z2108",Match(practiceSetup,"CrownZirconia").ProcedureCode!.ProcCode);
			Assert.AreEqual("Z2102",Match(practiceSetup,"CrownCeramic").ProcedureCode!.ProcCode);
		}

		///<summary>The abbreviation alone, as many practices write it.</summary>
		[TestMethod]
		public void Abbreviations() {
			PracticeSetup practiceSetup=new PracticeSetup();
			MadeUpList.Add(practiceSetup,1,TreatmentArea.Surf,"Resin","2SurfPost");
			MadeUpList.Add(practiceSetup,2,TreatmentArea.Surf,"Resin","4+SurfPost");
			MadeUpList.Add(practiceSetup,3,TreatmentArea.Surf,"Resin","1-3SurfAnt");
			Assert.AreEqual("Z1",Match(practiceSetup,"Composite",2,WorkPosition.Posterior).ProcedureCode!.ProcCode);
			Assert.AreEqual("Z2",Match(practiceSetup,"Composite",5,WorkPosition.Posterior).ProcedureCode!.ProcCode);
			Assert.AreEqual("Z3",Match(practiceSetup,"Composite",2,WorkPosition.Anterior).ProcedureCode!.ProcCode);
			Assert.IsNull(Match(practiceSetup,"Composite",3,WorkPosition.Posterior).ProcedureCode);
		}
	}

	[TestClass]
	public class WorkCodeTableTests {
		private static WorkCodeTable Create(PracticeSetup practiceSetup,string saved="",string findingCode="") {
			WorkCodeChoices workCodeChoices=WorkCodeChoices.Parse(saved,out bool isValid);
			Assert.IsTrue(isValid);
			return WorkCodeTable.Create(new ConditionCodes(practiceSetup.Codes,workCodeChoices,findingCode),findingCode);
		}

		private static string Describe(IEnumerable<WorkCodeRow> rows) {
			return string.Join("; ",rows.Select(x => (x.GetCaseText()+" "+(x.Choice.ProcCode=="" ? "none" : x.Choice.ProcCode)+" "+x.Origin+(x.IsDoubted ? "?" : "")).Trim()));
		}

		private static string Describe(WorkCodeTable workCodeTable,string workKey) {
			return Describe(workCodeTable.GetRows().Where(x => x.Word.Key==workKey));
		}

		///<summary>Cases with the same code are one row, and what has none comes first.</summary>
		[TestMethod]
		public void FilledInBeforehand() {
			WorkCodeTable workCodeTable=Create(MadeUpList.Create());
			Assert.AreEqual("1 surface Z1101 CodeList; 2 surfaces Z1102 CodeList; 3 surfaces Z1103 CodeList; 4 surfaces Z1104 CodeList; 5 surfaces Z1104 CodeList",
				Describe(workCodeTable,"Amalgam"));
			Assert.AreEqual("Anterior Z3101 CodeList; Premolar Z3102 CodeList; Molar Z3103 CodeList",Describe(workCodeTable,"RootCanal"));
			Assert.AreEqual("Lower none None; Upper Z6201 CodeList?",Describe(workCodeTable,"PartialDenture"));
			Assert.AreEqual("none None",Describe(workCodeTable,"Veneer"));
			Assert.AreEqual("Several codes fit: Z4102, Z4103.",workCodeTable.GetRows().First(x => x.Word.Key=="ImplantCrown").Note);
			List<int> listRanks=workCodeTable.GetRows().ConvertAll(x => x.Choice.ProcCode=="" ? 0 : x.IsDoubted ? 1 : 2);
			CollectionAssert.AreEqual(listRanks.OrderBy(x => x).ToList(),listRanks);
			Assert.IsFalse(workCodeTable.GetRows().Exists(x => x.Word.IsCodeAsked),"A bridge without its material is always asked.");
			Assert.IsTrue(workCodeTable.IsToSave);
			Assert.IsFalse(workCodeTable.IsChangedByHand);
		}

		///<summary>What is used today comes before what the code list says; when they differ, that is said.</summary>
		[TestMethod]
		public void AutoCodesAndButtonsFirst() {
			PracticeSetup practiceSetup=MadeUpList.Create();
			practiceSetup.AddButton("Sealant",new ProcButtonItem { CodeNum=1401 });
			practiceSetup.AddButton("Ceramic crown",new ProcButtonItem { CodeNum=2106 });
			practiceSetup.AddAutoCode("Root Canal",(3101,new[] { AutoCondition.Anterior }),(3102,new[] { AutoCondition.Premolar }));
			practiceSetup.AddAutoCode("Amalgam",(1101,new[] { AutoCondition.One_Surf,AutoCondition.Maxillary }),(1102,new[] { AutoCondition.Two_Surf }),(1103,new[] { AutoCondition.Two_Surf }));
			WorkCodeTable workCodeTable=Create(practiceSetup);
			Assert.AreEqual("Z1401 PracticeSetup",Describe(workCodeTable,"Sealant"));
			Assert.AreEqual("Z2106 PracticeSetup?",Describe(workCodeTable,"CrownCeramic"));
			Assert.AreEqual("By its description, Z2102 fits too.",workCodeTable.GetRows().First(x => x.Word.Key=="CrownCeramic").Note);
			Assert.AreEqual("Anterior Z3101 PracticeSetup; Premolar Z3102 PracticeSetup; Molar Z3103 CodeList",Describe(workCodeTable,"RootCanal"));
			Assert.AreEqual("1 surface Z1101 PracticeSetup?; 2 surfaces Z1102 CodeList?; 3 surfaces Z1103 CodeList; 4 surfaces Z1104 CodeList; 5 surfaces Z1104 CodeList",
				Describe(workCodeTable,"Amalgam"));
		}

		///<summary>What is saved reads back as it was, and is used as it was shown for every tooth and surface.</summary>
		[TestMethod]
		public void SavedAndReadBack() {
			PracticeSetup practiceSetup=MadeUpList.Create();
			WorkCodeTable workCodeTable=Create(practiceSetup);
			string text=workCodeTable.GetChoices().ToText();
			Assert.IsTrue(text.Length<ForkSettings.VALUE_LENGTH_MAX,"It fits the setting: "+text.Length);
			WorkCodeTable workCodeTableSaved=Create(practiceSetup,text);
			Assert.AreEqual(text,workCodeTableSaved.GetChoices().ToText());
			Assert.IsFalse(workCodeTableSaved.IsToSave);
			Assert.IsTrue(workCodeTableSaved.GetRows().TrueForAll(x => x.Origin==WorkCodeOrigin.None || x.Origin==WorkCodeOrigin.Saved));
			ConditionCodes conditionCodes=new ConditionCodes(practiceSetup.Codes,workCodeTable.GetChoices());
			foreach(string toothNum in new[] { "3","4","8","20","30" }) {
				string surfaces=Tooth.IsAnterior(toothNum) ? "MIF" : "MOD";
				WorkCode workCode=conditionCodes.GetForWork("Composite",toothNum,"",surfaces,false,40);
				Assert.AreEqual(Tooth.IsAnterior(toothNum) ? 1203L : 1303L,workCode.CodeNum);
				Assert.AreEqual(WorkCodeSource.SavedChoice,workCode.Source);
			}
			//Written another way, it is the same page
			Assert.IsFalse(Create(practiceSetup,text.Replace("RootCanal||Anterior||=Z3101;","")+";RootCanal||Anterior||=Z3101").IsToSave);
		}

		[TestMethod]
		public void ByHand() {
			PracticeSetup practiceSetup=MadeUpList.Create();
			WorkCodeTable workCodeTable=Create(practiceSetup,"Sealant||||=Z9999");
			WorkCodeRow row=workCodeTable.GetRows().First(x => x.Word.Key=="Sealant");
			Assert.IsTrue(row.IsDoubted && row.Note.StartsWith("The saved code Z9999 is not in your list any more",StringComparison.Ordinal),row.Note);
			Assert.AreEqual("",workCodeTable.GetCodeProblem(new WorkCodeChoice("GlassIonomer","Z1101")));
			workCodeTable.SetCode(new WorkCodeChoice("GlassIonomer","Z1101",1,WorkPosition.Posterior));
			Assert.AreEqual("1 surface, anterior none None; 2 surfaces none None; 3 surfaces none None; 4 surfaces none None; 5 surfaces none None; 1 surface, posterior Z1101 Picked",
				Describe(workCodeTable,"GlassIonomer"));
			Assert.IsTrue(workCodeTable.IsChangedByHand);
			workCodeTable.SetCode(new WorkCodeChoice("Amalgam",""));
			Assert.AreEqual("none None",Describe(workCodeTable,"Amalgam"));
			StringAssert.Contains(workCodeTable.GetChoices().ToText(),"GlassIonomer|1|Posterior||=Z1101");
			Assert.AreEqual("This code is entered for the mouth, and veneer is said of a tooth.",workCodeTable.GetCodeProblem(new WorkCodeChoice("Veneer","Z7101")));
			Assert.AreEqual("This code is not in your list, or its category is hidden.",workCodeTable.GetCodeProblem(new WorkCodeChoice("Veneer","Z7")));
		}

		///<summary>No kind of work is forgotten: each has a rule, and with nothing in the list each is one row without a code.</summary>
		[TestMethod]
		public void EveryKindIsThere() {
			WorkCodeTable workCodeTable=Create(new PracticeSetup());
			CollectionAssert.AreEqual(WorkWords.ListWords.Where(x => !x.IsCodeAsked).Select(x => x.Key).ToList(),workCodeTable.GetRows().ConvertAll(x => x.Word.Key));
			foreach(WorkWord workWord in WorkWords.ListWords.Where(x => !x.IsCodeAsked && x.Key!="Filling" && x.Key!="Crown")) {
				PracticeSetup practiceSetup=new PracticeSetup();
				TreatmentArea treatmentArea=workWord.Area==WorkArea.Surfaces ? TreatmentArea.Surf : workWord.Area==WorkArea.Arch ? TreatmentArea.Arch
					: workWord.Area==WorkArea.Quadrant ? TreatmentArea.Quad : workWord.Area==WorkArea.Mouth ? TreatmentArea.Mouth : TreatmentArea.Tooth;
				MadeUpList.Add(practiceSetup,1,treatmentArea,workWord.Name);
				Assert.IsTrue(Create(practiceSetup).GetRows().Exists(x => x.Word==workWord && x.Choice.ProcCode=="Z1"),"Its own name in a list: "+workWord.Name);
			}
		}
	}
}
