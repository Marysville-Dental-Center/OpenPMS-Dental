// The list of a dictated exam and the practice's codes for it (SCRIBE-2; docs/port-notes/SCRIBE-2.md), without a database: which code a kind of work gets, and what
// marks and ticks each item. Made-up procedure codes and synthetic phrases only.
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
	public class ConditionCodesTests {
		private static WorkCode Get(PracticeSetup practiceSetup,string workKey,string toothNum="",string surfaces="",string arch="",WorkCodeChoices? workCodeChoices=null,
			bool willBeMissing=false)
		{
			return new ConditionCodes(practiceSetup.Codes,workCodeChoices??new WorkCodeChoices()).GetForWork(workKey,toothNum,arch,surfaces,willBeMissing,40);
		}

		[TestMethod]
		[DataRow("Amalgam","3","MO","",102)]
		[DataRow("Amalgam","3","MOD","",103)]
		[DataRow("Composite","3","MO","",112)]
		[DataRow("Composite","8","F","",113)]
		[DataRow("RootCanal","8","","",301)]
		[DataRow("RootCanal","4","","",302)]
		[DataRow("RootCanal","30","","",303)]
		[DataRow("Crown","30","","",201)]
		[DataRow("Implant","19","","",401)]
		[DataRow("PonticPfm","4","","",501)]
		[DataRow("BridgeRetainerPfm","4","","",502)]
		[DataRow("PonticCeramic","4","","",503)]
		[DataRow("BridgeRetainerCeramic","4","","",504)]
		[DataRow("Denture","","","U",701)]
		[DataRow("Denture","","","L",702)]
		public void WhatThePracticesSetupDecides(string workKey,string toothNum,string surfaces,string arch,int codeNum) {
			WorkCode workCode=Get(PracticeSetup.CreateUsual(),workKey,toothNum,surfaces,arch);
			Assert.AreEqual((long)codeNum,workCode.CodeNum);
			Assert.AreEqual(WorkCodeSource.PracticeSetup,workCode.Source);
			Assert.AreEqual(WorkCodeProblem.None,workCode.Problem);
		}

		///<summary>AutoCodeItems.GetCodeNum gives the first code of an AutoCode when no condition is met. That is a guess, and here it is none.</summary>
		[TestMethod]
		public void NoConditionMet_NoCode() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual();
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"Amalgam","3","MODBL").Problem);
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"Composite","8","MI").Problem);
			Assert.AreEqual(0L,Get(practiceSetup,"Composite","8","MI").CodeNum);
		}

		///<summary>Owner, 2026-12-22, bridges by material: with none said the code is asked, whatever the practice's buttons, or an older choice of it, say.</summary>
		[TestMethod]
		public void ABridgeWithoutItsMaterial_Asked() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual();
			practiceSetup.AddAutoCode("Bridge",(501,new[] { AutoCondition.Pontic }),(502,new[] { AutoCondition.Retainer }));
			WorkCodeChoices workCodeChoices=new WorkCodeChoices(new[] { new WorkCodeChoice("Pontic","Z501") });
			Assert.AreEqual(WorkCodeProblem.MaterialNotSaid,Get(practiceSetup,"Pontic","4",workCodeChoices:workCodeChoices).Problem);
			Assert.AreEqual(WorkCodeProblem.MaterialNotSaid,Get(practiceSetup,"BridgeRetainer","4").Problem);
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"PonticMetal","4").Problem,"The practice's Bridge says no material.");
			Assert.AreEqual(501L,Get(practiceSetup,"PonticPfm","4").CodeNum);
		}

		[TestMethod]
		public void NothingIsNearEnough() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual();
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"Veneer","8").Problem,"No code for 'veneer'");
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"CrownPfm","8").Problem,"The practice's Crown is not its PFM crown.");
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"Filling","3","MO").Problem,"Of what?");
			Assert.AreEqual(WorkCodeProblem.SurfacesNotSaid,Get(practiceSetup,"Amalgam","3").Problem);
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"NoSuchKey","3").Problem);
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(new PracticeSetup(),"Crown","3").Problem,"The program ships no codes.");
		}

		[TestMethod]
		public void SeveralCodes_None() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual();
			practiceSetup.AddQuick("Crown",303);
			Assert.AreEqual(WorkCodeProblem.SeveralCodes,Get(practiceSetup,"Crown","30").Problem);
			practiceSetup=PracticeSetup.CreateUsual();
			practiceSetup.AddAutoCode("composite",(101,new[] { AutoCondition.Two_Surf }));
			Assert.AreEqual(WorkCodeProblem.SeveralCodes,Get(practiceSetup,"Composite","3","MO").Problem);
		}

		[TestMethod]
		public void AButtonOfSeveralCodes_AndAHiddenCode_DecideNothing() {
			PracticeSetup practiceSetup=new PracticeSetup().AddCode(201,TreatmentArea.Tooth).AddCode(202,TreatmentArea.Tooth).AddCode(203,TreatmentArea.Tooth,isHidden:true);
			practiceSetup.AddButton("PFM crown",new ProcButtonItem { CodeNum=201 },new ProcButtonItem { CodeNum=202 });
			practiceSetup.AddButton("Veneer",new ProcButtonItem { CodeNum=203 });
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"CrownPfm","3").Problem);
			Assert.AreEqual(WorkCodeProblem.NoCode,Get(practiceSetup,"Veneer","8").Problem);
		}

		[TestMethod]
		public void QuickButtonsUnderTheirLabel() {
			PracticeSetup practiceSetup=new PracticeSetup();
			foreach(long codeNum in new long[] { 101,102,103,104 }) {
				practiceSetup.AddCode(codeNum,TreatmentArea.Surf);
			}
			practiceSetup.AddQuick("Post. Composite",isLabel:true);
			practiceSetup.AddQuick("MO",101,"MO");
			practiceSetup.AddQuick("DO",102,"DO");
			practiceSetup.AddQuick("",isLabel:true);
			practiceSetup.AddQuick("OL",104,"OL");
			practiceSetup.AddQuick("Ant. Composite",isLabel:true);
			practiceSetup.AddQuick("DL",103,"DL");
			Assert.AreEqual(101L,Get(practiceSetup,"Composite","3","MO").CodeNum);
			Assert.AreEqual(102L,Get(practiceSetup,"Composite","3","OD").CodeNum,"In any order");
			Assert.AreEqual(103L,Get(practiceSetup,"Composite","8","DL").CodeNum);
			Assert.AreEqual(0L,Get(practiceSetup,"Composite","3","DL").CodeNum,"That button is for anterior teeth.");
			Assert.AreEqual(0L,Get(practiceSetup,"Composite","3","OL").CodeNum,"A blank label ends the group.");
			Assert.AreEqual(0L,Get(practiceSetup,"Composite","3","MOD").CodeNum,"Two surfaces say nothing of three.");
			Assert.AreEqual(0L,Get(practiceSetup,"Amalgam","3","MO").CodeNum);
		}

		[TestMethod]
		public void TheSavedChoiceComesFirst_TheOneWithMostConditions() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual();
			WorkCodeChoices workCodeChoices=new WorkCodeChoices(new[] { new WorkCodeChoice("Crown","Z901"),new WorkCodeChoice("Composite","Z101"),
				new WorkCodeChoice("Composite","Z103",surfaceCount:3),new WorkCodeChoice("RootCanal","Z303",position:WorkPosition.Molar) });
			WorkCode workCode=Get(practiceSetup,"Crown","30",workCodeChoices:workCodeChoices);
			Assert.AreEqual(901L,workCode.CodeNum);
			Assert.AreEqual(WorkCodeSource.SavedChoice,workCode.Source);
			Assert.AreEqual(101L,Get(practiceSetup,"Composite","3","MO",workCodeChoices:workCodeChoices).CodeNum);
			Assert.AreEqual(103L,Get(practiceSetup,"Composite","3","MOD",workCodeChoices:workCodeChoices).CodeNum);
			Assert.AreEqual(301L,Get(practiceSetup,"RootCanal","8",workCodeChoices:workCodeChoices).CodeNum,"The choice is for molars; the AutoCode decides.");
			workCodeChoices=new WorkCodeChoices(new[] { new WorkCodeChoice("Crown","Z999") });
			Assert.AreEqual(201L,Get(practiceSetup,"Crown","30",workCodeChoices:workCodeChoices).CodeNum,"A code the practice no longer has");
		}

		[TestMethod]
		public void RememberedWithWhatTheCodeDependsOn() {
			WorkCodeChoice choice=WorkCodeChoice.Create(new WorkFacts("Composite","3","",2),"Z1");
			Assert.IsTrue(choice.IsFor(new WorkFacts("Composite","14","",2)));
			Assert.IsFalse(choice.IsFor(new WorkFacts("Composite","14","",3)));
			Assert.IsFalse(choice.IsFor(new WorkFacts("Composite","8","",2)));
			Assert.IsFalse(choice.IsFor(new WorkFacts("Composite","A","",2)));
			choice=WorkCodeChoice.Create(new WorkFacts("RootCanal","4"),"Z1");
			Assert.IsTrue(choice.IsFor(new WorkFacts("RootCanal","29")));
			Assert.IsFalse(choice.IsFor(new WorkFacts("RootCanal","30")));
			Assert.IsFalse(choice.IsFor(new WorkFacts("RootCanal","8")));
			choice=WorkCodeChoice.Create(new WorkFacts("Denture","","U"),"Z1");
			Assert.IsFalse(choice.IsFor(new WorkFacts("Denture","","L")));
			choice=WorkCodeChoice.Create(new WorkFacts("Veneer","8"),"Z1");
			Assert.IsTrue(choice.IsFor(new WorkFacts("Veneer","30")));
		}

		[TestMethod]
		public void ChoicesAsText_AndBack() {
			WorkCodeChoices workCodeChoices=new WorkCodeChoices().With(new WorkCodeChoice("Composite","Z1",2,WorkPosition.Posterior,"",WorkDentition.Permanent))
				.With(new WorkCodeChoice("Denture","Z2",arch:"U")).With(new WorkCodeChoice("Crown","Z3")).With(new WorkCodeChoice("Crown","Z4"));
			Assert.AreEqual("Composite|2|Posterior||Permanent=Z1;Denture|||U|=Z2;Crown||||=Z4",workCodeChoices.ToText());
			WorkCodeChoices workCodeChoicesRead=WorkCodeChoices.Parse(workCodeChoices.ToText(),out bool isValid);
			Assert.IsTrue(isValid);
			Assert.AreEqual(workCodeChoices.ToText(),workCodeChoicesRead.ToText());
		}

		[TestMethod]
		[DataRow("Crown||||=Z3;Crown")]
		[DataRow("NoSuchKey||||=Z3")]
		[DataRow("Crown|9|||=Z3")]
		[DataRow("Crown||7||=Z3")]
		[DataRow("Crown|||X|=Z3")]
		[DataRow("Crown||||=")]
		[DataRow("Crown||||=0123456789012345")]
		[DataRow("Crown||||=Z3=Z4")]
		public void TextThatIsNotOfTheForm_IsNoChoices(string text) {
			Assert.AreEqual(0,WorkCodeChoices.Parse("Denture|||U|=Z2;"+text,out bool isValid).ListChoices.Count);
			Assert.IsFalse(isValid);
		}

		///<summary>Each name and key once, and each way it is said found again.</summary>
		[TestMethod]
		public void TheWordList() {
			Assert.AreEqual(WorkWords.ListWords.Count,WorkWords.ListWords.Select(x => x.Key).Distinct().Count());
			Assert.AreEqual(WorkWords.ListWords.Count,WorkWords.ListWords.Select(x => x.Name).Distinct().Count());
			foreach(WorkWord workWord in WorkWords.ListWords) {
				Assert.IsTrue(workWord.Key.All(x => char.IsLetter(x)),workWord.Key);
				foreach(string spoken in workWord.Spoken) {
					Assert.AreSame(workWord,WorkWords.FindByName(spoken),spoken);
					Assert.AreSame(workWord,WorkWords.FindByName(spoken.ToUpperInvariant()+"S"),spoken);
				}
			}
		}
	}

	[TestClass]
	public class ObservationItemsTests {
		private static ToothInitial Missing(string toothNum) {
			return new ToothInitial { ToothNum=toothNum,InitialType=ToothInitialType.Missing };
		}

		private static ChartFacts Chart(IEnumerable<ToothInitial>? toothInitials=null,params Procedure[] arrayProcedures) {
			return new ChartFacts(toothInitials,arrayProcedures,x => x==666,40);
		}

		private static ObservationItems Dictate(string text,ChartFacts? chartFacts=null,string findingCode="",PracticeSetup? practiceSetup=null,ConditionsReader? reader=null) {
			ObservationItems observationItems=new ObservationItems(1,new ConditionCodes((practiceSetup??PracticeSetup.CreateUsual()).Codes,new WorkCodeChoices(),findingCode),
				chartFacts??Chart());
			Say(observationItems,reader??new ConditionsReader(ToothNumberingNomenclature.Universal),text);
			return observationItems;
		}

		private static void Say(ObservationItems observationItems,ConditionsReader reader,string text) {
			foreach(string phrase in text.Split('|')) {
				observationItems.Apply(reader.Read(phrase));
			}
			observationItems.Apply(reader.Finish());
		}

		///<summary>"3 MO 102" with its marks, and "+" when it is ticked.</summary>
		private static string Describe(ObservationItems observationItems) {
			return string.Join("; ",observationItems.ListItems.Select(x => (x.IsTicked ? "+" : "")+x.ToothNum+x.Area+(x.Surfaces=="" ? "" : " "+x.Surfaces)
				+(x.CodeNum==0 ? "" : " "+x.CodeNum)+(x.Marks==ObservationMark.None ? "" : " "+x.Marks)));
		}

		[TestMethod]
		//Clean items are ticked
		[DataRow("MO amalgam on 3","+3 MO 102")]
		[DataRow("root canal and crown on 30","+30 303; +30 201")]
		[DataRow("missing 1 and 16","+1; +16")]
		[DataRow("19 missing|implant at 19","+19; +19 401")]
		[DataRow("implant at 19|19 missing","+19 401; +19")]
		[DataRow("upper denture","+U 701")]
		[DataRow("watch 19 occlusal","+19 O")]
		[DataRow("PFM bridge from 3 to 5 with pontic on 4|4 is missing","+3 502; +4 501; +5 502; +4")]
		[DataRow("zirconia bridge from 3 to 5 with pontic on 4|4 is missing","+3 504; +4 503; +5 504; +4")]
		//Letters in the tooth's own
		[DataRow("buccal composite on 8","+8 F 113")]
		[DataRow("facial composite on 3","+3 B 111")]
		//Marked ones are not
		[DataRow("veneer on 8","8 NoCode")]
		[DataRow("amalgam on 3","3 SurfacesNotSaid")]
		[DataRow("MO composite on 8","8 MO SurfacesDoNotFit")]
		[DataRow("incisal amalgam on 3","3 I SurfacesDoNotFit")]
		[DataRow("implant at 19","19 401 ToothNotMissing")]
		[DataRow("crown on 19|19 missing","19 201 ToothMissing; +19")]
		[DataRow("bridge from 3 to 5","3 PonticsNotSaid; 4 PonticsNotSaid; 5 PonticsNotSaid")]
		[DataRow("PFM bridge from 3 to 5","3 PonticsNotSaid; 4 PonticsNotSaid; 5 PonticsNotSaid")]
		[DataRow("bridge from 3 to 5 with pontic on 4|4 is missing","3 MaterialNotSaid; 4 MaterialNotSaid; 5 MaterialNotSaid; +4")]
		[DataRow("full metal bridge from 3 to 5 with pontic on 4|4 is missing","3 NoCode; 4 NoCode; 5 NoCode; +4")]
		[DataRow("crown on 14|crown on 14","+14 201; 14 201 Repeat")]
		[DataRow("MO amalgam on 3|MO composite on 3","+3 MO 102; 3 MO 112 Repeat")]
		[DataRow("MO amalgam on 3|DO amalgam on 3","+3 MO 102; +3 OD 102")]
		[DataRow("missing 1|1 and 16 are missing","+1; 1 Repeat; +16")]
		[DataRow("(lost)|crown on 14","14 201 HeardDoubtfully")]
		[DataRow("stainless steel crown on tooth K","K OtherDentition, NoCode")]
		[DataRow("tooth A is missing","A OtherDentition")]
		public void MarksAndTicks(string text,string expected) {
			if(text.StartsWith("(lost)|",StringComparison.Ordinal)) {
				ConditionsReader reader=new ConditionsReader(ToothNumberingNomenclature.Universal);
				reader.Lost();
				Assert.AreEqual(expected,Describe(Dictate(text.Substring(7),reader:reader)));
				return;
			}
			Assert.AreEqual(expected,Describe(Dictate(text)),text);
		}

		[TestMethod]
		public void WhatTheChartHas() {
			ChartFacts chartFacts=Chart(new[] { Missing("19"),new ToothInitial { ToothNum="4",InitialType=ToothInitialType.Primary } },
				new Procedure { CodeNum=201,ToothNum="14",ProcStatus=ProcStat.EO },new Procedure { CodeNum=102,ToothNum="3",Surf="OM",ProcStatus=ProcStat.C },
				new Procedure { CodeNum=201,ToothNum="15",ProcStatus=ProcStat.TP },new Procedure { CodeNum=666,ToothNum="1",ProcStatus=ProcStat.C },
				new Procedure { CodeNum=666,ToothNum="32",ProcStatus=ProcStat.TP });
			Assert.AreEqual("14 201 AlreadyOnChart; 3 MO 102 AlreadyOnChart; +15 201; +3 OD 102",Describe(Dictate("crown on 14|MO amalgam on 3|crown on 15|DO amalgam on 3",chartFacts)));
			Assert.AreEqual("19 AlreadyOnChart; 1 AlreadyOnChart; +32",Describe(Dictate("missing 19, 1 and 32",chartFacts)));
			Assert.AreEqual("19 201 ToothMissing; 1 201 ToothMissing; +32 201; +19 401",Describe(Dictate("crowns on 19, 1 and 32|implant at 19",chartFacts)));
			Assert.AreEqual("4 201 OtherDentition; +A 201",Describe(Dictate("crown on 4|crown on tooth A",chartFacts)));
		}

		[TestMethod]
		public void AFindingWithThePracticesCode_AndWithout() {
			ObservationItems observationItems=Dictate("watch 19 occlusal");
			Assert.IsTrue(observationItems.ListItems[0].IsNoteOnly);
			Assert.IsTrue(observationItems.ListItems[0].CanSave);
			Assert.AreEqual(ProcStat.Cn,observationItems.ListItems[0].GetProcStatus());
			observationItems=Dictate("watch 19 occlusal|heavy wear on the lower arch",findingCode:"Z901");
			Assert.AreEqual("+19 O 901; +L",Describe(observationItems));
			Assert.IsFalse(observationItems.ListItems[0].IsNoteOnly);
			Assert.IsTrue(observationItems.ListItems[1].IsNoteOnly,"The practice's code is of a tooth.");
			Assert.AreEqual("#19 O: watch 19 occlusal",ObservationSaver.GetNoteLine(observationItems.ListItems[0],ToothNumberingNomenclature.Universal));
			Assert.AreEqual("L: heavy wear on the lower arch",ObservationSaver.GetNoteLine(observationItems.ListItems[1],ToothNumberingNomenclature.Universal));
		}

		[TestMethod]
		public void ACodeMustTakeWhatWasSaid() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual();
			ObservationItems observationItems=Dictate("veneer on 8",practiceSetup:practiceSetup);
			observationItems.SetCode(1,801);
			Assert.AreEqual("8 801 CodeDoesNotFit",Describe(observationItems),"A code of the whole mouth loses the tooth.");
			Assert.IsFalse(observationItems.SetTicked(1,true));
			observationItems.SetCode(1,103);
			Assert.AreEqual("8 103 CodeDoesNotFit",Describe(observationItems),"It wants surfaces.");
			observationItems.SetCode(1,201);
			Assert.AreEqual("+8 201",Describe(observationItems));
			Assert.AreEqual(WorkCodeSource.Picked,observationItems.ListItems[0].CodeSource);
		}

		[TestMethod]
		public void TheAutoCodesSuggestAnother() {
			ObservationItems observationItems=Dictate("root canal on 8");
			observationItems.SetCode(1,303);
			Assert.AreEqual("8 303 OtherCodeSuggested",Describe(observationItems));
			Assert.AreEqual(301L,observationItems.ListItems[0].CodeNumRecommended);
			CollectionAssert.AreEqual(new[] { "The Auto Codes suggest Z301" },observationItems.GetMarkTexts(observationItems.ListItems[0],ToothNumberingNomenclature.Universal));
			Assert.IsTrue(observationItems.SetTicked(1,true),"The user may keep it, as in the Chart.");
		}

		[TestMethod]
		public void ByHand() {
			ObservationItems observationItems=Dictate("implant at 19|amalgam on 3|crown on 14|PFM bridge 28 to 30");
			observationItems.SetTicked(1,true);
			observationItems.SetSurfaces(2,"DO");
			observationItems.SetTicked(3,false);
			observationItems.SetPontic(4,false);
			observationItems.SetPontic(5,true);
			observationItems.SetPontic(6,false);
			observationItems.SetTicked(5,true);
			Assert.AreEqual("+19 401 ToothNotMissing; +3 OD 102; 14 201; +28 502; +29 501 ToothNotMissing; +30 502",Describe(observationItems));
			observationItems.SetTooth(3,"15");
			Assert.AreEqual("15 201",Describe(observationItems).Split(';')[2].Trim(),"It is checked anew, and stays unticked: a person unticked it.");
			observationItems.SetWork(3,"Veneer");
			observationItems.SetDoneHere(1,true);
			Assert.AreEqual(ProcStat.EC,observationItems.ListItems[0].GetProcStatus());
			Assert.AreEqual(ObservationMark.NoCode,observationItems.ListItems[2].Marks);
			observationItems.Remove(3);
			Assert.AreEqual(5,observationItems.ListItems.Count);
			observationItems.Clear();
			Assert.IsFalse(observationItems.HasPending);
		}

		///<summary>Its material picked for one tooth is the whole bridge's, and of no other.</summary>
		[TestMethod]
		public void TheMaterialOfABridge() {
			ObservationItems observationItems=Dictate("bridge 28 to 30, pontic on 29|bridge 3 to 5, pontic on 4");

			observationItems.SetMaterial(2,BridgeMaterial.Pfm);
			Assert.AreEqual("+28 502; 29 501 ToothNotMissing; +30 502; 3 MaterialNotSaid; 4 ToothNotMissing, MaterialNotSaid; 5 MaterialNotSaid",Describe(observationItems));
			Assert.AreEqual(1,observationItems.ListItems.Select(x => x.Spoken.Doubts).Distinct().Count(),"Two bridges, each said whole");
			observationItems.SetMaterial(4,BridgeMaterial.Ceramic);
			observationItems.SetPontic(5,false);
			Assert.AreEqual("+3 504; +4 504; +5 504",string.Join("; ",Describe(observationItems).Split("; ").Skip(3)),"A tooth's part changed keeps the material.");
			observationItems.SetCode(4,201);
			Assert.AreEqual(201L,observationItems.ListItems[3].CodeNum);
		}

		///<summary>"Also mark #19 missing" (owner, 2026-12-22): offered, never set by itself; it settles the mark for every line of that tooth.</summary>
		[TestMethod]
		public void AlsoMarkMissing() {
			ConditionsReader reader=new ConditionsReader(ToothNumberingNomenclature.Universal);
			ObservationItems observationItems=Dictate("implant at 19|crown on 19|crown on 14",reader:reader);
			Assert.IsTrue(observationItems.ListItems[0].CanMarkMissingToo);
			Assert.IsFalse(observationItems.ListItems[0].IsMarkMissingToo);
			Assert.IsFalse(observationItems.ListItems[1].CanMarkMissingToo,"A crown is on a tooth.");
			observationItems.SetMarkMissingToo(1,true);
			observationItems.SetMarkMissingToo(3,true);
			Assert.AreEqual("+19 401; 19 201 ToothMissing; +14 201",Describe(observationItems));
			Assert.IsTrue(observationItems.ListItems[0].CanMarkMissingToo,"It can be unticked again.");
			Assert.IsFalse(observationItems.ListItems[2].IsMarkMissingToo);
			observationItems.SetMarkMissingToo(1,false);
			Assert.AreEqual("19 401 ToothNotMissing; +19 201; +14 201",Describe(observationItems));
			observationItems.SetMarkMissingToo(1,true);
			Say(observationItems,reader,"19 is missing");
			Assert.IsFalse(observationItems.ListItems[0].IsMarkMissingToo,"The list says it now.");
			observationItems.Remove(4);
			observationItems.SetMarkMissingToo(1,true);
			observationItems.SetTooth(1,"20");
			Assert.IsFalse(observationItems.ListItems[0].IsMarkMissingToo && observationItems.ListItems[0].ToothNum=="20","Asked of tooth 19, not of 20.");
		}

		///<summary>A mark that was not there when the user ticked the line takes the tick away; the marks they saw do not.</summary>
		[TestMethod]
		public void ANewMarkUnticks() {
			ObservationItems observationItems=Dictate("implant at 19");
			observationItems.SetTicked(1,true);
			observationItems.SetChartFacts(Chart());
			Assert.IsTrue(observationItems.ListItems[0].IsTicked);
			observationItems.SetChartFacts(Chart(null,new Procedure { CodeNum=401,ToothNum="19",ProcStatus=ProcStat.EO }));
			Assert.AreEqual("19 401 AlreadyOnChart, ToothNotMissing",Describe(observationItems));
		}

		///<summary>Whatever changes afterwards: the chart, the line itself, what is said, an "undo" that takes it out and gives it back.</summary>
		[TestMethod]
		public void WhatAPersonUnticked_NeverTicksItself() {
			ConditionsReader reader=new ConditionsReader(ToothNumberingNomenclature.Universal);
			ObservationItems observationItems=Dictate("nineteen is missing|crown on 14|watch 8|implant at 30",Chart(null,new Procedure { CodeNum=201,ToothNum="14",ProcStatus=ProcStat.EO }),
				reader:reader);
			foreach(ObservationItem item in observationItems.ListItems.ToList()) {
				observationItems.SetTicked(item.Id,false);
			}
			void AssertNone(string when) {
				Assert.AreEqual("",string.Join(" ",observationItems.ListItems.Where(x => x.IsTicked).Select(x => x.ToothNum)),when);
			}
			observationItems.SetChartFacts(Chart(new[] { new ToothInitial { ToothNum="30",InitialType=ToothInitialType.Missing } }));
			Assert.IsTrue(observationItems.ListItems.All(x => x.Marks==ObservationMark.None),"The marks are gone.");
			AssertNone("The chart changed.");
			Say(observationItems,reader,"crown on 5");
			observationItems.Remove(observationItems.ListItems.Last().Id);
			AssertNone("Another line came and went.");
			observationItems.SetTooth(observationItems.ListItems.Single(x => x.ToothNum=="14").Id,"15");
			AssertNone("Changed by hand.");
			Assert.IsTrue(observationItems.SetTicked(observationItems.ListItems[0].Id,true));
			observationItems.SetChartFacts(Chart(new[] { new ToothInitial { ToothNum="30",InitialType=ToothInitialType.Missing } }));
			Assert.IsTrue(observationItems.ListItems[0].IsTicked,"Ticked by hand it is as any other.");
			//Corrected by voice, and the correction taken back
			reader=new ConditionsReader(ToothNumberingNomenclature.Universal);
			observationItems=Dictate("crown on 14",reader:reader);
			observationItems.SetTicked(observationItems.ListItems[0].Id,false);
			Say(observationItems,reader,"no, 15");
			Assert.AreEqual("15 201",Describe(observationItems));
			Say(observationItems,reader,"undo");
			Assert.AreEqual("14 201",Describe(observationItems));
			int id=observationItems.ListItems[0].Id;
			SpokenCondition spokenCondition=observationItems.ListItems[0].Spoken;
			ConditionReading conditionReadingOut=new ConditionReading();
			((List<int>)conditionReadingOut.Removed).Add(id);
			observationItems.Apply(conditionReadingOut);
			Assert.AreEqual("",Describe(observationItems));
			ConditionReading conditionReadingBack=new ConditionReading();
			((List<SpokenCondition>)conditionReadingBack.Added).Add(spokenCondition);
			observationItems.Apply(conditionReadingBack);
			Assert.AreEqual("14 201",Describe(observationItems),"Given back by an undo.");
		}

		[TestMethod]
		public void CorrectionsByVoice() {
			ConditionsReader reader=new ConditionsReader(ToothNumberingNomenclature.Universal);
			ObservationItems observationItems=Dictate("crown on 14",reader:reader);
			Say(observationItems,reader,"no, 15");
			Assert.AreEqual("+15 201",Describe(observationItems));
			observationItems.SetTooth(1,"13");
			Say(observationItems,reader,"no, 12");
			Assert.AreEqual("13 201 CorrectedAfterEdit",Describe(observationItems),"What a person set is not changed under them.");
			Say(observationItems,reader,"undo|undo|undo");
			Assert.AreEqual("13 201 CorrectedAfterEdit",Describe(observationItems));
			observationItems.Remove(1);
			Say(observationItems,reader,"crown on 5|undo");
			Assert.AreEqual("",Describe(observationItems));
			Assert.AreEqual(0,observationItems.ListChangedAfterSaving.Count);
		}

		[TestMethod]
		public void WhatWasNotReadIsKeptForAPerson() {
			ObservationItems observationItems=Dictate("three MO caries, plan composite|the blah on 5");
			Assert.AreEqual(0,observationItems.ListItems.Count);
			Assert.IsTrue(observationItems.HasPending);
			Assert.AreEqual(ConditionNotReadReason.Treatment,observationItems.ListNotRead[0].Reason);
			observationItems.RemoveNotRead(observationItems.ListNotRead[0]);
			observationItems.RemoveNotRead(observationItems.ListNotRead[0]);
			Assert.IsFalse(observationItems.HasPending);
		}

		[TestMethod]
		public void MarksInWords() {
			ObservationItems observationItems=Dictate("veneer on 8|crown on|(silence)|amalgam on 3|crown on 14 and 19|and what else|crown on 21");
			CollectionAssert.AreEqual(new[] { "No code for 'Veneer'" },observationItems.GetMarkTexts(observationItems.ListItems[0],ToothNumberingNomenclature.Universal));
			CollectionAssert.AreEqual(new[] { "The surfaces were not said","Something said before this was not caught" },
				observationItems.GetMarkTexts(observationItems.ListItems[1],ToothNumberingNomenclature.Universal).Take(2).ToArray());
			CollectionAssert.AreEqual(new[] { "Something said right before this was not understood" },
				observationItems.GetMarkTexts(observationItems.ListItems.Last(),ToothNumberingNomenclature.Universal));
			foreach(ObservationMark observationMark in ((ObservationMark[])Enum.GetValues(typeof(ObservationMark))).Where(x => x!=ObservationMark.None && x!=ObservationMark.HeardDoubtfully
				&& x!=ObservationMark.SaveFailed && x<ObservationMark.NotFoundInDictation))//from there on, a draft's (TreatmentItemsTests)
			{
				typeof(ObservationItem).GetProperty(nameof(ObservationItem.Marks))!.SetValue(observationItems.ListItems[0],observationMark);
				Assert.AreEqual(1,observationItems.GetMarkTexts(observationItems.ListItems[0],ToothNumberingNomenclature.Universal).Count,"Each has its words: "+observationMark);
			}
		}
	}
}
