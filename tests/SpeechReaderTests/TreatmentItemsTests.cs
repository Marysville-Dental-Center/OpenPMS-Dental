// Dictated treatment in the list (SCRIBE-4; docs/port-notes/SCRIBE-4.md), without a database: the program's checks, the ticks, the practice's Auto Codes, which planned procedure
// an item said to be done completes, and what a person changes. Each item comes through the reader, from a draft as the API answers it. Made-up codes and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class TreatmentItemsTests {
		private const ToothNumberingNomenclature UNIVERSAL=ToothNumberingNomenclature.Universal;
		private const string SAID="said";

		///<summary>PracticeSetup.CreateUsual with an extraction (666), an implant's crown (402), a tooth range (703), a quadrant that takes teeth (803), a sextant (804) and a picture of
		///the mouth (801).</summary>
		private static PracticeSetup Setup() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual().AddCode(666,TreatmentArea.Tooth).AddCode(402,TreatmentArea.Tooth).AddCode(703,TreatmentArea.ToothRange)
				.AddCode(803,TreatmentArea.Quad).AddCode(804,TreatmentArea.Sextant).AddCode(202,TreatmentArea.Tooth,isHidden:true).AddCode(203,TreatmentArea.Tooth);
			Code(practiceSetup,666).PaintType=ToothPaintingType.Extraction;
			Code(practiceSetup,401).PaintType=ToothPaintingType.Implant;
			Code(practiceSetup,803).AreaAlsoToothRange=true;
			return practiceSetup;
		}

		private static ProcedureCode Code(PracticeSetup practiceSetup,long codeNum) {
			return practiceSetup.Codes.ListProcedureCodes.Find(x => x.CodeNum==codeNum)!;
		}

		private static ChartFacts Chart(string missing="",params Procedure[] arrayProcedures) {
			return new ChartFacts(missing.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(x => new ToothInitial { ToothNum=x,InitialType=ToothInitialType.Missing }),arrayProcedures,
				x => x==666,40);
		}

		private static Procedure Proc(long procNum,long codeNum,string toothNum="",string surf="",ProcStat procStat=ProcStat.TP,string toothRange="",long aptNum=0) {
			return new Procedure { ProcNum=procNum,CodeNum=codeNum,ToothNum=toothNum,Surf=surf,ProcStatus=procStat,ToothRange=toothRange,AptNum=aptNum,DateTP=new DateTime(2026,12,1) };
		}

		private static ObservationItems Make(ChartFacts? chartFacts,long procNumStarted,params JsonObject[] arrayItems) {
			ConditionCodes conditionCodes=new ConditionCodes(Setup().Codes,new WorkCodeChoices(),"Z901");
			ObservationItems observationItems=new ObservationItems(1,conditionCodes,chartFacts??Chart());
			//A completed item is said to be that: its own sentence in the dictation, which its quote names.
			string said=string.Join(". ",new[] { SAID }.Concat(arrayItems.Select(x => (string?)x["Said"]??"").Where(x => x!="")));
			foreach(JsonObject jsonObject in arrayItems.Where(x => x["Said"]!=null)) {
				jsonObject["Quotes"]=new JsonArray(TreatmentKit.Quote(said,(string)jsonObject["Said"]!));
				jsonObject.Remove("Said");
			}
			Assert.IsTrue(observationItems.AddDraft(TreatmentKit.Read(conditionCodes.PracticeCodes,said,TreatmentKit.Content(arrayItems),findingCode:"Z901"),7,procNumStarted));
			return observationItems;
		}

		private static ObservationItems Make(ChartFacts? chartFacts,params JsonObject[] arrayItems) {
			return Make(chartFacts,0,arrayItems);
		}

		private static JsonObject Planned(string teeth,string surfaces="",long codeNum=0,string area="",int units=1,string question="",string? quote=null) {
			return TreatmentKit.Item(SAID,"PlannedTreatment",teeth,surfaces,codeNum,area,units:units,question:question,quote:quote);
		}

		private static JsonObject Completed(string teeth,string surfaces="",long codeNum=0,string area="",int units=1) {
			JsonObject jsonObject=TreatmentKit.Item(SAID,"CompletedTreatment",teeth,surfaces,codeNum,area,units:units);
			jsonObject["Said"]="Completed "+string.Join(" ",surfaces.ToCharArray())+(teeth=="" ? "" : " on "+teeth)+" "+area.Replace("U","upper ").Replace("R","right").Replace("L","left")+" it";
			return jsonObject;
		}

		private static JsonObject Existing(string teeth,string surfaces="",long codeNum=0,string area="") {
			return TreatmentKit.Item(SAID,"ExistingWork",teeth,surfaces,codeNum,area);
		}

		///<summary>"+TP 3 MO 112", "+C(11) 14 201": ticked, the status it is saved with, the planned procedure, the place, the code, the marks.</summary>
		private static string Describe(ObservationItems observationItems) {
			foreach(ObservationItem item in observationItems.ListItems) {
				List<string> listTexts=observationItems.GetMarkTexts(item,UNIVERSAL);
				int countMarks=System.Numerics.BitOperations.PopCount((ulong)item.Marks);
				Assert.IsTrue(listTexts.Count>=countMarks && (countMarks>0 || listTexts.Count==0) && listTexts.TrueForAll(x => x.Trim()!=""),"Each mark has its words: "+item.Marks);
			}
			return string.Join("; ",observationItems.ListItems.Select(x => (x.IsTicked ? "+" : "")+(x.Kind==ConditionKind.MissingTooth ? "missing" : x.GetProcStatus().ToString())
				+(x.ProcNumPlanned==0 ? "" : "("+x.ProcNumPlanned+")")+(x.ToothNum=="" ? "" : " "+x.ToothNum)+(x.ListTeeth.Count==0 ? "" : " "+string.Join(",",x.ListTeeth))
				+(x.Area=="" ? "" : " "+x.Area)+(x.Surfaces=="" ? "" : " "+x.Surfaces)+(x.CodeNum==0 ? "" : " "+x.CodeNum)+(x.Marks==ObservationMark.None ? "" : " "+x.Marks)));
		}

		#region The checks
		[TestMethod]
		//Clean ones are ticked
		[DataRow("3","MO",112,"","+TP 3 MO 112")]
		[DataRow("14","",201,"","+TP 14 201")]
		[DataRow("8","B",113,"","+TP 8 F 113")]
		[DataRow("","",802,"UR","+TP UR 802")]
		[DataRow("","",804,"2","+TP 2 804")]
		[DataRow("","",701,"U","+TP U 701")]
		[DataRow("","",801,"","+TP 801")]
		[DataRow("18,19,20","",703,"","+TP 18,19,20 703")]
		[DataRow("20-18","",703,"","+TP 18,19,20 703")]
		[DataRow("2,3,4","",803,"","+TP 2,3,4 UR 803")]
		[DataRow("2,3","",803,"UR","+TP 2,3 UR 803")]
		//The Chart's way: a line for each tooth
		[DataRow("8,9","",201,"","+TP 8 201; +TP 9 201")]
		[DataRow("3,14","MO",112,"","+TP 3 MO 112; +TP 14 MO 112")]
		[DataRow("3-5","",201,"","TP 3 201 TeethOfRange; TP 4 201 TeethOfRange; TP 5 201 TeethOfRange")]
		//What the code needs
		[DataRow("","",201,"","TP 201 CodeDoesNotFit")]
		[DataRow("3","",112,"","TP 3 112 SurfacesNotSaid")]
		[DataRow("8","MO",112,"","TP 8 MO 112 SurfacesDoNotFit")]
		[DataRow("","",802,"","TP 802 CodeDoesNotFit")]
		[DataRow("","",802,"U","TP U 802 CodeDoesNotFit")]
		[DataRow("3,14","",803,"","TP 3,14 803 CodeDoesNotFit")]
		[DataRow("3","",803,"UL","TP 3 UL 803 CodeDoesNotFit")]
		[DataRow("","",804,"UR","TP UR 804 CodeDoesNotFit")]
		[DataRow("","",703,"U","TP 703 CodeDoesNotFit")]
		[DataRow("","",0,"","TP NoCode")]
		[DataRow("3-5","",0,"","TP 3,4,5 NoCode")]
		//Said, and the code has no place for it
		[DataRow("14","MO",201,"","TP 14 MO 201 PlaceNotKept")]
		[DataRow("14","",801,"","TP 801 PlaceNotKept")]
		[DataRow("2,3","",802,"","TP UR 802 PlaceNotKept")]
		//The practice's Auto Codes decide
		[DataRow("3","MO",111,"","TP 3 MO 112 CodeByAutoCodes")]
		[DataRow("8","F",111,"","TP 8 F 113 CodeByAutoCodes")]
		[DataRow("30","",301,"","TP 30 303 CodeByAutoCodes")]
		[DataRow("","",701,"L","TP L 702 CodeByAutoCodes")]
		[DataRow("4","",501,"","TP 4 502 CodeByAutoCodes")]
		[DataRow("3","MODBL",112,"","TP 3 MODBL 112 AutoCodesGiveNone")]
		//The chart
		[DataRow("1","",201,"","TP 1 201 ToothMissing")]
		[DataRow("1","",666,"","TP 1 666 ToothMissing")]
		[DataRow("1","",401,"","+TP 1 401")]
		[DataRow("19","",401,"","TP 19 401 ToothNotMissing")]
		[DataRow("17","",401,"","+TP 17 401")]
		[DataRow("A","",201,"","TP A 201 OtherDentition")]
		[DataRow("20","",201,"","TP 20 201 AlreadyPlanned")]
		[DataRow("21","MO",112,"","TP 21 MO 112 AlreadyPlanned")]
		[DataRow("21","DO",112,"","+TP 21 OD 112")]
		public void PlannedTreatment(string teeth,string surfaces,int codeNum,string area,string expected) {
			ChartFacts chartFacts=Chart("1",Proc(11,201,"20"),Proc(12,112,"21","MO"),Proc(13,666,"17"),Proc(14,201,"14",procStat:ProcStat.C));
			Assert.AreEqual(expected,Describe(Make(chartFacts,Planned(teeth,surfaces,codeNum,area))));
		}

		[TestMethod]
		public void AHiddenCode_AndTheUnits_AndAQuestion_AndWordsNotSaid() {
			ObservationItems observationItems=Make(null,Planned("14",codeNum:201,units:2),Planned("15",codeNum:201,question:"Porcelain or zirconia?"),
				Planned("13",codeNum:201,quote:"never said"));
			Assert.AreEqual("TP 14 201 UnitsSaid; TP 15 201 Question; TP 13 201 NotFoundInDictation",Describe(observationItems));
			CollectionAssert.AreEqual(new[] { "Porcelain or zirconia?" },observationItems.GetMarkTexts(observationItems.ListItems[1],UNIVERSAL));
			CollectionAssert.AreEqual(new[] { "Not found in the dictation: check" },observationItems.GetMarkTexts(observationItems.ListItems[2],UNIVERSAL));
			observationItems.SetCode(observationItems.ListItems[0].Id,202);
			Assert.AreEqual(ObservationMark.UnitsSaid|ObservationMark.CodeDoesNotFit,observationItems.ListItems[0].Marks);
			Assert.IsFalse(observationItems.SetTicked(observationItems.ListItems[0].Id,true),"A hidden code cannot be saved, whoever ticks it.");
		}

		///<summary>An implant and its crown, a pontic and its extraction, in one statement.</summary>
		[TestMethod]
		public void WhatIsSaidTogether() {
			Assert.AreEqual("+TP 19 666; +TP 19 401; +TP 19 402",Describe(Make(null,Planned("19",codeNum:666),Planned("19",codeNum:401),Planned("19",codeNum:402))));
			Assert.AreEqual("+TP 1 401; +TP 1 402",Describe(Make(Chart("1"),Planned("1",codeNum:401),Planned("1",codeNum:402))),"The crown of an implant is on a missing tooth.");
			Assert.AreEqual("+TP 3 502; +TP 4 501; +TP 5 502",Describe(Make(Chart("4"),Planned("3",codeNum:502),Planned("4",codeNum:501),Planned("5",codeNum:502))));
			Assert.AreEqual("+TP 14 201; TP 14 201 Repeat",Describe(Make(null,Planned("14",codeNum:201),Planned("14",codeNum:201))));
			Assert.AreEqual("+TP 14 201; EC 14 201 NotPlanned",Describe(Make(null,Planned("14",codeNum:201),Completed("14",codeNum:201))),"Planned and done are two things.");
		}

		[TestMethod]
		public void ExistingWork_AndAFinding_AndMissingTeeth() {
			Assert.AreEqual("+EO 14 201",Describe(Make(null,Existing("14",codeNum:201))));
			Assert.AreEqual("EO 14 201 AlreadyOnChart",Describe(Make(Chart("",Proc(1,201,"14",procStat:ProcStat.C)),Existing("14",codeNum:201))));
			Assert.AreEqual("EO 14 NoCode",Describe(Make(null,Existing("14"))));
			const string said="Existing crown on fourteen, done here. Watch nineteen, caries on the occlusal. Missing one and sixteen.";
			ConditionCodes conditionCodes=new ConditionCodes(Setup().Codes,new WorkCodeChoices(),"Z901");
			ObservationItems observationItems=new ObservationItems(1,conditionCodes,Chart());
			observationItems.AddDraft(TreatmentKit.Read(conditionCodes.PracticeCodes,said,TreatmentKit.Content(
				TreatmentKit.Item(said,"ExistingWork","14",codeNum:201,quote:"Existing crown on fourteen",doneHere:"done here"),
				TreatmentKit.Item(said,"Finding","19","O",901,words:"caries on the occlusal",quote:"Watch nineteen, caries on the occlusal"),
				TreatmentKit.Item(said,"ExistingWork","1,16",question:"Which code?",quote:"Missing one and sixteen")),findingCode:"Z901"),7);
			Assert.AreEqual("+EC 14 201; +Cn 19 O 901; +missing 1; +missing 16",Describe(observationItems));
			Assert.AreEqual("caries on the occlusal",observationItems.ListItems[1].Spoken.Words);
			//Other words than those of a missing tooth: a code is asked for.
			Assert.AreEqual("EO 14 NoCode, Question",Describe(Make(null,TreatmentKit.Item(SAID,"ExistingWork","14",question:"What is it?"))));
		}

		[TestMethod]
		public void AFindingOfASextant_IsNoArch() {
			ObservationItems observationItems=Make(null,TreatmentKit.Item(SAID,"Finding",area:"3"),TreatmentKit.Item(SAID,"Finding",area:"UR"));
			Assert.AreEqual("+Cn; +Cn UR",Describe(observationItems));
			Assert.IsTrue(observationItems.ListItems.All(x => x.IsNoteOnly),"The practice's code for findings is of a tooth.");
		}

		///<summary>What was said live and what was dictated are one list.</summary>
		[TestMethod]
		public void BesideTheObservations() {
			ObservationItems observationItems=Make(null,Existing("14",codeNum:201),Existing("15",codeNum:201));
			observationItems.Apply(new ConditionsReader(UNIVERSAL).ReadTranscript("Crown on 14."));
			Assert.AreEqual("+EO 14 201; EO 14 201 Repeat; +EO 15 201",Describe(observationItems));
			Assert.IsTrue(observationItems.ListItems[0].Draft==null && observationItems.ListItems[1].Draft!=null);
		}

		///<summary>An item with something in it that is not valid is there, unticked, with what to settle.</summary>
		[TestMethod]
		public void HostileItems() {
			JsonObject jsonObjectKind=Planned("14",codeNum:201);
			jsonObjectKind["Kind"]="Billed";
			JsonObject jsonObjectCode=Planned("14",codeNum:4711);
			JsonObject jsonObjectTooth=Completed("99",codeNum:201);
			ObservationItems observationItems=Make(Chart("",Proc(11,201,"14")),jsonObjectKind,jsonObjectCode,jsonObjectTooth);
			Assert.AreEqual("Cn 14 901 DraftNotValid; TP 14 NoCode, DraftNotValid; EC 201 CodeDoesNotFit, DraftNotValid, OtherPlanned",Describe(observationItems));
			Assert.IsFalse(observationItems.ListItems.Any(x => x.CanSave || observationItems.SetTicked(x.Id,true)));
			CollectionAssert.AreEqual(new[] { "Planned, completed, existing or a finding?" },observationItems.GetMarkTexts(observationItems.ListItems[0],UNIVERSAL));
			//Settled by hand
			observationItems.SetKind(observationItems.ListItems[0].Id,ConditionKind.PlannedTreatment);
			observationItems.SetCode(observationItems.ListItems[1].Id,203);
			observationItems.SetTooth(observationItems.ListItems[2].Id,"14");
			Assert.AreEqual("TP 14 201 AlreadyPlanned; +TP 14 203; +C(11) 14 201",Describe(observationItems));
		}
		#endregion The checks

		#region Which planned procedure was done
		[TestMethod]
		//Exactly one
		[DataRow("14","",201,"","+C(11) 14 201")]
		[DataRow("3","OM",112,"","+C(12) 3 MO 112")]
		[DataRow("","",802,"UR","C(13) UR 802 WordsToCheck")]//"completed upper right", with two things planned there
		[DataRow("18-20","",703,"","+C(14) 18,19,20 703")]
		[DataRow("","",801,"","+C(15) 801")]
		[DataRow("2,3,4","",803,"","+C(16) 2,3,4 UR 803")]
		[DataRow("","",803,"UR","C(16) UR 803 WordsToCheck")]
		//The Auto Codes' code is matched, and the difference is still to be seen
		[DataRow("3","MO",111,"","C(12) 3 MO 112 CodeByAutoCodes")]
		//Another code or other surfaces of the same kind of work: a question
		[DataRow("3","MOD",113,"","EC 3 MOD 113 AutoCodesGiveNone, OtherPlanned")]
		[DataRow("3","O",111,"","EC 3 O 111 OtherPlanned")]
		[DataRow("3","DO",112,"","EC 3 OD 112 OtherPlanned")]
		[DataRow("3","",112,"","EC 3 112 SurfacesNotSaid, OtherPlanned")]
		[DataRow("18,19","",703,"","EC 18,19 703 OtherPlanned")]
		[DataRow("","",802,"","EC 802 CodeDoesNotFit, OtherPlanned")]
		[DataRow("14","",0,"","EC 14 NoCode, OtherPlanned")]
		[DataRow("21","",201,"","EC 21 201 OtherPlanned")]
		//Nothing: existing work of the one speaking, never billed
		[DataRow("14","",203,"","EC 14 203 NotPlanned")]
		[DataRow("15","",201,"","EC 15 201 NotPlanned")]
		[DataRow("","",802,"UL","EC UL 802 NotPlanned")]
		[DataRow("30","",201,"","EC 30 201 AlreadyOnChart, NotPlanned")]
		[DataRow("31","",201,"","EC 31 201 NotPlanned")]
		public void CompletedTreatment(string teeth,string surfaces,int codeNum,string area,string expected) {
			ChartFacts chartFacts=Chart("",Proc(11,201,"14"),Proc(12,112,"3","MO"),Proc(13,802,surf:"UR"),Proc(14,703,toothRange:"20,19,18"),Proc(15,801),
				Proc(16,803,surf:"UR",toothRange:"2,3,4"),Proc(17,201,"21",procStat:ProcStat.TPi),Proc(18,201,"30",procStat:ProcStat.C),Proc(19,201,"31",procStat:ProcStat.R));
			ObservationItems observationItems=Make(chartFacts,Completed(teeth,surfaces,codeNum,area));
			Assert.AreEqual(expected,Describe(observationItems));
			ObservationItem item=observationItems.ListItems.Single();
			Assert.AreEqual(expected.Contains("C(",StringComparison.Ordinal),item.IsSetComplete);
			if((item.Marks&ObservationMark.OtherPlanned)!=0) {
				Assert.IsFalse(observationItems.SetTicked(item.Id,true),"Not until someone says which");
				Assert.AreEqual(1,item.ListCandidates.Count);
			}
		}

		[TestMethod]
		public void SeveralPlanned_IsAQuestion() {
			ChartFacts chartFacts=Chart("",Proc(11,201,"14"),Proc(12,201,"14"),Proc(13,201,"15"));
			ObservationItems observationItems=Make(chartFacts,Completed("14",codeNum:201));
			ObservationItem item=observationItems.ListItems.Single();
			Assert.AreEqual("EC 14 201 SeveralPlanned",Describe(observationItems));
			CollectionAssert.AreEqual(new long[] { 11,12 },item.ListCandidates.Select(x => x.ProcNum).ToArray());
			Assert.IsFalse(observationItems.SetTicked(item.Id,true));
			Assert.AreEqual("Which planned procedure was completed? Z201, #14, planned 12/1/2026; Z201, #14, planned 12/1/2026",
				observationItems.GetMarkTexts(item,UNIVERSAL).Single().Replace(new DateTime(2026,12,1).ToShortDateString(),"12/1/2026",StringComparison.Ordinal));
			observationItems.SetPlanned(item.Id,12);
			Assert.AreEqual("+C(12) 14 201",Describe(observationItems));
			observationItems.SetNotPlanned(item.Id);
			Assert.AreEqual("+EC 14 201",Describe(observationItems));
			//Dictated from one of them: that one
			Assert.AreEqual("+C(12) 14 201",Describe(Make(chartFacts,12,Completed("14",codeNum:201))));
			Assert.AreEqual("+C(13) 15 201",Describe(Make(chartFacts,12,Completed("15",codeNum:201))),"What was said decides, not where it was started.");
			observationItems=Make(chartFacts,12,Completed(""));
			Assert.AreEqual("EC NoCode, OtherPlanned",Describe(observationItems),"Nothing of it was named: it is asked about.");
			Assert.AreEqual(12L,observationItems.ListItems[0].ListCandidates.Single().ProcNum);
			Assert.AreEqual("EC NoCode, NotPlanned",Describe(Make(chartFacts,Completed(""))));
		}

		///<summary>Owner-questions.md, 2026-12-22: the speaker did the work. Existing work is of another office until "done here" is said.</summary>
		[TestMethod]
		public void CompletedWithoutAPlannedOne_IsOfTheCurrentProvider() {
			ObservationItems observationItems=Make(null,Completed("14",codeNum:201),Existing("15",codeNum:201),Planned("13",codeNum:201));
			Assert.AreEqual("EC 14 201 NotPlanned; +EO 15 201; +TP 13 201",Describe(observationItems));
			int id=observationItems.ListItems[0].Id;
			observationItems.SetDoneHere(id,false);
			Assert.AreEqual(ProcStat.EO,observationItems.ListItems[0].GetProcStatus(),"A person can still say otherwise.");
			observationItems.SetKind(id,ConditionKind.ExistingWork);
			Assert.AreEqual(ProcStat.EO,observationItems.ListItems[0].GetProcStatus(),"Existing, and nobody said done here.");
			observationItems.SetKind(id,ConditionKind.CompletedTreatment);
			Assert.AreEqual(ProcStat.EC,observationItems.ListItems[0].GetProcStatus());
			observationItems.SetKind(observationItems.ListItems[2].Id,ConditionKind.CompletedTreatment);
			Assert.AreEqual(ProcStat.EC,observationItems.ListItems[2].GetProcStatus());
		}

		///<summary>One planned as another code is completed as it is planned, and only when a person has seen that.</summary>
		[TestMethod]
		public void PickingOneOfAnotherCode_StaysMarked() {
			ObservationItems observationItems=Make(Chart("",Proc(11,111,"3","O"),Proc(12,201,"14")),Completed("3","MO",112),Completed("14",codeNum:203));
			observationItems.SetPlanned(observationItems.ListItems[0].Id,11);
			observationItems.SetPlanned(observationItems.ListItems[1].Id,12);
			Assert.AreEqual("C(11) 3 MO 112 OtherPlanned; C(12) 14 203 OtherPlanned",Describe(observationItems));
			StringAssert.StartsWith(observationItems.GetMarkTexts(observationItems.ListItems[0],UNIVERSAL).Single(),"It is completed as it is planned: Z111, #3 O");
			Assert.IsTrue(observationItems.SetTicked(observationItems.ListItems[0].Id,true));
			Assert.ThrowsExactly<ArgumentException>(() => observationItems.SetPlanned(observationItems.ListItems[0].Id,99));
		}

		[TestMethod]
		public void APlannedProcedureIsDoneOnce() {
			ObservationItems observationItems=Make(Chart("",Proc(11,201,"14")),Completed("14",codeNum:201),Completed("14",codeNum:201));
			Assert.AreEqual("+C(11) 14 201; EC 14 201 Repeat, NotPlanned",Describe(observationItems));
			observationItems.SetPlanned(observationItems.ListItems[1].Id,11);
			Assert.AreEqual("EC 14 201 NotPlanned; C(11) 14 201 Repeat",Describe(observationItems),"The later line was given it by hand.");
		}

		[TestMethod]
		public void OnAnAppointmentOfAnotherDay_ItIsSaid() {
			ChartFacts chartFacts=Chart("",Proc(11,201,"14",aptNum:5),Proc(12,201,"15",aptNum:6));
			chartFacts.ListAppointments.Add(new Appointment { AptNum=5,AptDateTime=DateTime.Today.AddDays(-30).AddHours(9) });
			chartFacts.ListAppointments.Add(new Appointment { AptNum=6,AptDateTime=DateTime.Today.AddHours(9) });
			Assert.AreEqual("C(11) 14 201 OtherDate; +C(12) 15 201",Describe(Make(chartFacts,Completed("14",codeNum:201),Completed("15",codeNum:201))));
		}

		[TestMethod]
		public void TheUnitsPlanned() {
			Procedure procedure=Proc(11,801);
			procedure.UnitQty=2;
			Assert.AreEqual("+C(11) 801",Describe(Make(Chart("",procedure),Completed("",codeNum:801,units:2))));
			Assert.AreEqual("C(11) 801 UnitsSaid",Describe(Make(Chart("",procedure),Completed("",codeNum:801,units:3))));
		}

		///<summary>Completed, changed or deleted on another computer while the list is open.</summary>
		[TestMethod]
		public void ThePlannedProcedureIsGone() {
			ObservationItems observationItems=Make(Chart("",Proc(11,201,"14"),Proc(12,201,"15")),Completed("14",codeNum:201));
			Assert.AreEqual("+C(11) 14 201",Describe(observationItems));
			observationItems.SetChartFacts(Chart("",Proc(11,201,"14",procStat:ProcStat.C)));
			Assert.AreEqual("EC 14 201 AlreadyOnChart, NotPlanned",Describe(observationItems));
			observationItems=Make(Chart("",Proc(11,201,"14"),Proc(12,201,"14")),Completed("14",codeNum:201));
			observationItems.SetPlanned(observationItems.ListItems[0].Id,12);
			observationItems.SetTicked(observationItems.ListItems[0].Id,true);
			observationItems.SetChartFacts(Chart());
			Assert.AreEqual("EC 14 201 NotPlanned",Describe(observationItems));
		}

		///<summary>What a person ticked is that planned procedure; what they unticked is not ticked again by itself.</summary>
		[TestMethod]
		public void AChargeIsNotTickedAgainByItself() {
			Procedure procedureOne=Proc(11,201,"14");
			Procedure procedureTwo=Proc(12,201,"14");
			ObservationItems observationItems=Make(Chart("",procedureOne),Completed("14",codeNum:201));
			int id=observationItems.ListItems[0].Id;
			observationItems.SetTicked(id,false);
			observationItems.SetChartFacts(Chart("20",procedureOne));
			Assert.AreEqual("C(11) 14 201",Describe(observationItems));
			observationItems.SetDoneHere(id,true);
			Assert.IsFalse(observationItems.ListItems[0].IsTicked);
			observationItems.SetTicked(id,true);
			observationItems.SetChartFacts(Chart("",procedureTwo));
			Assert.AreEqual("EC 14 201 SeveralPlanned",Describe(observationItems),"Ticked for another one: which it was is a question now");
			observationItems.SetPlanned(id,12);
			observationItems.SetChartFacts(Chart("",procedureTwo));
			Assert.AreEqual("+C(12) 14 201",Describe(observationItems));
			//The one picked is gone, and one other is left: a question
			observationItems=Make(Chart("",procedureOne,procedureTwo),Completed("14",codeNum:201));
			id=observationItems.ListItems[0].Id;
			observationItems.SetPlanned(id,11);
			Assert.AreEqual("+C(11) 14 201",Describe(observationItems));
			observationItems.SetChartFacts(Chart("",procedureTwo));
			Assert.AreEqual("EC 14 201 SeveralPlanned",Describe(observationItems));
			observationItems.SetPlanned(id,12);
			Assert.AreEqual("+C(12) 14 201",Describe(observationItems));
		}
		#endregion Which planned procedure was done

		#region By hand
		[TestMethod]
		public void ByHand() {
			ObservationItems observationItems=Make(null,Planned("8,9",question:"Which crown?"));
			ObservationItem item=observationItems.ListItems.Single();
			Assert.AreEqual("TP 8,9 NoCode, Question",Describe(observationItems));
			observationItems.SetCode(item.Id,201);
			Assert.AreEqual("+TP 8 201; +TP 9 201",Describe(observationItems),"Its question is answered, and it is a line for each tooth.");
			Assert.AreEqual(2,observationItems.ListItems.Select(x => x.Id).Distinct().Count());
			observationItems.SetTeeth(observationItems.ListItems[0].Id,new[] { "5","6","7" });
			Assert.AreEqual("+TP 5 201; +TP 9 201; +TP 6 201; +TP 7 201",string.Join("; ",Describe(observationItems).Split("; ").OrderBy(x => x.Contains(" 9 ",StringComparison.Ordinal) ? 1
				: x.Contains(" 5 ",StringComparison.Ordinal) ? 0 : 2)));
			item=observationItems.ListItems[0];
			observationItems.SetTooth(item.Id,"10");
			observationItems.SetPriority(item.Id,TreatmentKit.PRIORITY_TWO);
			observationItems.SetPrognosis(item.Id,TreatmentKit.PROGNOSIS_GOOD);
			Assert.AreEqual("10 502 601",item.ToothNum+" "+item.PriorityDefNum+" "+item.PrognosisDefNum);
			observationItems.SetUnits(item.Id,2);
			Assert.AreEqual(ObservationMark.UnitsSaid,item.Marks);
			observationItems.SetCode(item.Id,802);
			Assert.AreEqual(ObservationMark.UnitsSaid|ObservationMark.PlaceNotKept,item.Marks);
			observationItems.SetArea(item.Id,"LL");
			Assert.AreEqual("LL",item.Area);
			Assert.AreEqual("",item.ToothNum);
			//A code picked by hand stays, and the Auto Codes are asked about it.
			observationItems=Make(null,Planned("3","MO",112));
			observationItems.SetCode(observationItems.ListItems[0].Id,111);
			Assert.AreEqual("TP 3 MO 111 OtherCodeSuggested",Describe(observationItems));
			Assert.AreEqual(112L,observationItems.ListItems[0].CodeNumRecommended);
			observationItems.SetKind(observationItems.ListItems[0].Id,ConditionKind.ExistingWork);
			observationItems.SetDoneHere(observationItems.ListItems[0].Id,true);
			Assert.AreEqual(ProcStat.EC,observationItems.ListItems[0].GetProcStatus());
			observationItems.SetKind(observationItems.ListItems[0].Id,ConditionKind.Finding);
			Assert.AreEqual("+Cn 3 MO 901",Describe(observationItems));
		}

		///<summary>Changing the surfaces asks the Auto Codes again, from the draft's own code.</summary>
		[TestMethod]
		public void AChangedSurfaceChangesTheCode() {
			ObservationItems observationItems=Make(null,Planned("3","MO",112));
			observationItems.SetSurfaces(observationItems.ListItems[0].Id,"o");
			Assert.AreEqual("TP 3 O 111 CodeByAutoCodes",Describe(observationItems));
			observationItems.SetSurfaces(observationItems.ListItems[0].Id,"om");
			Assert.AreEqual("+TP 3 MO 112",Describe(observationItems));
		}

		[TestMethod]
		public void AnObservationHasNothingOfADraft() {
			ObservationItems observationItems=new ObservationItems(1,new ConditionCodes(Setup().Codes,new WorkCodeChoices()),Chart());
			observationItems.Apply(new ConditionsReader(UNIVERSAL).ReadTranscript("Crown on 14."));
			Assert.ThrowsExactly<ArgumentException>(() => observationItems.SetPriority(1,5));
			Assert.ThrowsExactly<ArgumentException>(() => observationItems.SetPlanned(1,5));
			Assert.ThrowsExactly<ArgumentException>(() => observationItems.SetKind(1,ConditionKind.PlannedTreatment));
		}
		#endregion By hand

		///<summary>A dictation opened a second time is not in the list twice; thrown away, it can come again.</summary>
		[TestMethod]
		public void TheSameDictationTwice() {
			PracticeSetup practiceSetup=Setup();
			ObservationItems observationItems=new ObservationItems(1,new ConditionCodes(practiceSetup.Codes,new WorkCodeChoices()),Chart());
			JsonObject jsonObject=TreatmentKit.Content(Planned("14",codeNum:201));
			jsonObject["Questions"]=new JsonArray("Which shade?");
			Assert.IsTrue(observationItems.AddDraft(TreatmentKit.Read(practiceSetup.Codes,SAID,jsonObject),7));
			Assert.IsFalse(observationItems.AddDraft(TreatmentKit.Read(practiceSetup.Codes,SAID,jsonObject),7));
			Assert.AreEqual(1,observationItems.ListItems.Count);
			CollectionAssert.AreEqual(new[] { "Which shade?" },observationItems.ListDraftQuestions.ToArray());
			Assert.IsTrue(observationItems.ListItems[0].IsTicked,"An open question of the whole holds nothing up.");
			observationItems.Clear();
			Assert.IsFalse(observationItems.HasPending || observationItems.ListDraftQuestions.Count>0);
			Assert.IsTrue(observationItems.AddDraft(TreatmentKit.Read(practiceSetup.Codes,SAID,jsonObject),7));
		}
	}
}
