// What an independent review of dictated treatment found (docs/port-notes/SCRIBE-4b.md, "After the review"), without a database or a window: a tooth, area or surface nobody said
// beside one that was; a line of a dictation of another day; a planned procedure asked about that answers itself; the same work completed already that day; a fee changed on another
// computer; which completed lines may tick themselves; and what was dictated and rests on no line. Made-up codes and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class DictatedTreatmentReviewTests {
		private const ToothNumberingNomenclature UNIVERSAL=ToothNumberingNomenclature.Universal;

		#region Kit
		private static PracticeSetup Setup() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual().AddCode(666,TreatmentArea.Tooth).AddCode(804,TreatmentArea.Sextant);
			void Paint(long codeNum,ToothPaintingType toothPaintingType) {
				practiceSetup.Codes.ListProcedureCodes.Find(x => x.CodeNum==codeNum)!.PaintType=toothPaintingType;
			}
			Paint(666,ToothPaintingType.Extraction);
			Paint(201,ToothPaintingType.CrownLight);
			Paint(303,ToothPaintingType.RCT);
			Paint(112,ToothPaintingType.FillingLight);
			return practiceSetup;
		}

		private static ChartFacts Chart(params Procedure[] arrayProcedures) {
			return new ChartFacts(null,arrayProcedures,x => x==666,40);
		}

		private static DictatedExam Exam(params Procedure[] arrayProcedures) {
			ConditionCodes conditionCodes=new ConditionCodes(Setup().Codes,new WorkCodeChoices(),"Z901");
			return new DictatedExam(new ObservationItems(1,conditionCodes,Chart(arrayProcedures)),UNIVERSAL) {
				FuncDefs=x => (x==DefCat.TxPriorities ? TreatmentKit.Priorities : TreatmentKit.Prognoses).ToList() };
		}

		private static bool Add(DictatedExam dictatedExam,string said,JsonObject content,int daysAgo=0,long jobNum=7) {
			TreatmentDraft treatmentDraft=TreatmentKit.Read(dictatedExam.Items.ConditionCodes.PracticeCodes,said,content,findingCode:"Z901");
			return dictatedExam.AddTreatment(new DictationListResult(new DictationTarget(DictationPlaceKind.Treatment,1,0),jobNum,"TreatmentPlan",treatmentDraft,null,said,
				dateDictated:DateTime.Today.AddDays(-daysAgo)));
		}

		private static Procedure Proc(long procNum,long codeNum,string toothNum="",string surf="",ProcStat procStat=ProcStat.TP,double fee=100,DateTime date=default,string toothRange="") {
			return new Procedure { ProcNum=procNum,CodeNum=codeNum,ToothNum=toothNum,Surf=surf,ProcStatus=procStat,ProcFee=fee,UnitQty=1,DateTP=new DateTime(2026,12,1),ProcDate=date,ToothRange=toothRange };
		}

		private static JsonObject Sentence(string said,string text,params string[] arrayQuotes) {
			return new JsonObject { ["Text"]=text,["Quotes"]=new JsonArray(arrayQuotes.Select(x => (JsonNode)TreatmentKit.Quote(said,x)).ToArray()),["Verified"]=true };
		}

		private static string Describe(DictatedExam dictatedExam) {
			return string.Join("; ",dictatedExam.ListLines.Select(x => (x.IsTicked ? "+" : "")+x.KindText+(x.PlaceText=="" ? "" : " "+x.PlaceText)
				+(x.Role==ChartLineRole.Entry && x.CodeText!="" ? "" : " '"+(x.DescriptionText!="" ? x.DescriptionText : x.WordsText)+"'")));
		}
		#endregion Kit

		#region Said of each tooth, area and surface
		///<summary>"Completed the MO on three" with teeth 3 and 14: 14 was charged, because 3 was named.</summary>
		[TestMethod]
		//Teeth
		[DataRow("Completed the MO on three","3,14","MO",112,"","The words name another tooth: check")]
		[DataRow("Completed the MO on three and fourteen","3,14","MO",112,"","")]
		[DataRow("Completed on three MO and fourteen MO","3,14","MO",112,"","")]
		[DataRow("Completed the MO on three, two carpules","2,3","MO",112,"","The words name another tooth: check")]
		[DataRow("Crowns on three and five","3-5","",201,"","The words name another tooth: check")]
		[DataRow("Crowns on three to five","3-5","",201,"","")]
		[DataRow("Crowns on 3-5","3-5","",201,"","")]
		[DataRow("Crowns on teeth 3 through 5","3-5","",201,"","")]
		[DataRow("Crown on A","A","",201,"","")]
		[DataRow("Crown on A","B","",201,"","The words name another tooth: check")]
		//Quadrants, arches, sextants
		[DataRow("Scaling upper left","","",802,"UR","The words name another area: check")]
		[DataRow("Scaling upper right","","",802,"UR","")]
		[DataRow("Scaling upper and lower right","","",802,"LR","")]
		[DataRow("Scaling all four quadrants","","",802,"LL","")]
		[DataRow("Scaling, the lower","","",802,"UR","The words name another area: check")]
		[DataRow("Upper denture","","",702,"L","The words name another area: check")]
		[DataRow("Lower denture","","",702,"L","")]
		[DataRow("Flap surgery sextant two","","",804,"3","The words name another area: check")]
		[DataRow("Flap surgery sextant two","","",804,"2","")]
		//Surfaces
		[DataRow("Composite MO on three","3","MOD",113,"","The words name other surfaces: check")]
		[DataRow("Composite mesial occlusal on three","3","MO",112,"","")]
		[DataRow("Composite on the mesial and the occlusal of three","3","MO",112,"","")]
		[DataRow("I did a composite on three","3","MO",112,"","")]
		public void EachToothAreaAndSurface_MustHaveBeenSaid(string said,string teeth,string surfaces,int codeNum,string area,string mark) {
			DictatedExam dictatedExam=Exam();
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment",teeth,surfaces,codeNum,area)));
			foreach(IChartLine chartLine in dictatedExam.ListLines.Where(x => x.IsEntry)) {
				List<string> listMarks=chartLine.ListMarks.Where(x => x.StartsWith("The words name",StringComparison.Ordinal)).ToList();
				Assert.AreEqual(mark,string.Join("/",listMarks),said);
				Assert.IsFalse(mark!="" && chartLine.IsTicked,said);
			}
		}
		#endregion Said of each tooth, area and surface

		#region Which lines tick themselves
		///<summary>A completed line is a charge: it ticks itself only when its own words say plainly that this was done.</summary>
		[TestMethod]
		[DataRow("Completed the MO composite on three",true)]
		[DataRow("I did the MO filling on three, two carpules",true)]
		[DataRow("Placed MO composite on number three, no complications",true)]
		[DataRow("MO composite three finished",true)]
		[DataRow("Seated and cemented MO on three",true)]
		//Not said to be done
		[DataRow("MO composite on three",false)]
		[DataRow("The complete MO composite on three",false)]
		[DataRow("Completed the plan for MO on three",false)]
		[DataRow("We will have completed the MO on three",false)]
		[DataRow("The MO on three needs to be completed",false)]
		[DataRow("The MO on three was not completed",false)]
		[DataRow("Didn't finish, only placed the liner, MO on three",false)]
		[DataRow("MO on three to be completed next visit",false)]
		[DataRow("Was the MO on three completed?",false)]
		[DataRow("If completed, MO on three",false)]
		[DataRow("Placed a temporary MO filling on three",false)]
		[DataRow("MO on three, no, on four, completed",false)]
		[DataRow("MO composite on three completed last year",false)]
		//Other work, surfaces or teeth than the line's
		[DataRow("Completed the crown on three",false)]
		[DataRow("Completed the DO composite on three",false)]
		[DataRow("Completed the composite on three",false)]
		[DataRow("Completed MO and DO composites on three",false)]
		[DataRow("Completed the MO composite",false)]
		[DataRow("Extracted three, MO on fourteen",false)]
		public void ACompletedLine_TicksItself_OnlyWhenItsWordsSaySo(string said,bool isTicked) {
			DictatedExam dictatedExam=Exam(Proc(11,112,"3","MO"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","3","MO",112)));
			IChartLine chartLine=dictatedExam.ListLines[0];
			Assert.IsTrue(chartLine.IsSetComplete);
			Assert.AreEqual(isTicked,chartLine.IsTicked,said+": "+string.Join("/",chartLine.ListMarks));
			Assert.AreEqual(isTicked,chartLine.ListMarks.Count==0,"What waits says why.");
			chartLine.SetTicked(true);
			Assert.IsTrue(dictatedExam.ListLines[0].IsTicked,"A person's tick is enough.");
		}

		///<summary>What stands around the quote in its sentence: the draft quoted around the "not".</summary>
		[TestMethod]
		[DataRow("We have not completed the crown on fourteen.",false)]
		[DataRow("If we have completed the crown on fourteen, call her.",false)]
		[DataRow("Has he completed the crown on fourteen?",false)]
		[DataRow("I completed the crown on fourteen two years ago.",false)]
		[DataRow("Plan a filling on three, completed the crown on fourteen.",true)]
		[DataRow("I completed the crown on fourteen and plan a filling on three.",true)]
		public void WhatStandsAroundTheWords_Counts(string said,bool isTicked) {
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201,quote:"completed the crown on fourteen")));
			Assert.AreEqual(isTicked,dictatedExam.ListLines[0].IsTicked,said);
		}

		///<summary>"Completed tooth fourteen", with a crown and a root canal planned there: which of them was a guess of the draft's.</summary>
		[TestMethod]
		public void WordsThatNameNoWork_TickOnlyTheOneThingPlannedThere() {
			const string said="Completed tooth fourteen";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"),Proc(12,303,"14"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201)));
			Assert.IsFalse(dictatedExam.ListLines[0].IsTicked);
			dictatedExam=Exam(Proc(11,201,"14"),Proc(12,303,"15"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201)));
			Assert.IsTrue(dictatedExam.ListLines[0].IsTicked);
			dictatedExam=Exam(Proc(11,666,"14"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",666)));
			Assert.IsFalse(dictatedExam.ListLines[0].IsTicked,"An extraction is said to be one.");
			dictatedExam=Exam(Proc(11,666,"14"));
			Add(dictatedExam,"Extracted fourteen",TreatmentKit.Content(TreatmentKit.Item("Extracted fourteen","CompletedTreatment","14","",666)));
			Assert.IsTrue(dictatedExam.ListLines[0].IsTicked);
		}
		#endregion Which lines tick themselves

		#region Which planned procedure
		///<summary>Asked which of two; one of them goes; the line answered itself with the other one, and ticked itself.</summary>
		[TestMethod]
		public void AskedWhich_OnlyAPersonAnswers() {
			const string said="Completed the crown on fourteen";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"),Proc(12,201,"14"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201)));
			IChartLine Line() => dictatedExam.ListLines[0];
			Assert.IsFalse(Line().IsSetComplete);
			dictatedExam.Items.SetChartFacts(Chart(Proc(12,201,"14")));
			Assert.IsFalse(Line().IsSetComplete || Line().IsTicked,"The other one was completed on another computer: that is still a question.");
			StringAssert.Contains(string.Join("/",Line().ListMarks),"Which planned procedure was completed?");
			Line().ListChoices.Single(x => x.Text=="Which Planned Procedure?").ListOptions[0].Action();
			Assert.IsTrue(Line().IsSetComplete && Line().IsTicked,"A person said it.");
		}

		[TestMethod]
		public void AnotherPlannedProcedureThanBefore_IsAskedAbout() {
			const string said="Completed the crown on fourteen";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201)));
			Assert.IsTrue(dictatedExam.ListLines[0].IsTicked);
			dictatedExam.Items.SetChartFacts(Chart(Proc(12,201,"14")));
			Assert.IsFalse(dictatedExam.ListLines[0].IsSetComplete || dictatedExam.ListLines[0].IsTicked);
			dictatedExam.Items.SetChartFacts(Chart(Proc(12,201,"14")));
			Assert.IsFalse(dictatedExam.ListLines[0].IsSetComplete,"However often the chart is read.");
		}

		///<summary>The crown on 14 is complete since this morning, and there is one more planned for the same tooth.</summary>
		[TestMethod]
		public void TheSameCompletedThatDayAlready_IsMarked() {
			const string said="Completed the crown on fourteen";
			foreach(int days in new[] { 0,-1 }) {
				DictatedExam dictatedExam=Exam(Proc(11,201,"14",procStat:ProcStat.C,date:DateTime.Today.AddDays(days).AddHours(9)),Proc(12,201,"14"));
				Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201)));
				Assert.AreEqual(days!=0,dictatedExam.ListLines[0].IsTicked);
				Assert.AreEqual(days==0,dictatedExam.ListLines[0].ListMarks.Any(x => x.Contains("completed on "+DateTime.Today.ToShortDateString(),StringComparison.Ordinal)));
			}
		}

		///<summary>The fee was $100.00 on the button when it was ticked, and is $900.00 when it is pressed.</summary>
		[TestMethod]
		public void AnotherFeeThanWasShown_IsShownAnew() {
			const string said="Completed the crown on fourteen";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201)));
			IChartLine Line() => dictatedExam.ListLines[0];
			Line().SetTicked(true);
			dictatedExam.Items.SetChartFacts(Chart(Proc(11,201,"14",fee:900)));
			Assert.IsFalse(Line().IsTicked);
			StringAssert.Contains(string.Join("/",Line().ListMarks),900d.ToString("c"));
			Assert.AreEqual(900d,Line().Fee);
			dictatedExam.Items.SetChartFacts(Chart(Proc(11,201,"14",fee:900)));
			Assert.IsFalse(Line().IsTicked,"Until a person ticks it.");
			Line().SetTicked(true);
			dictatedExam.Items.SetChartFacts(Chart(Proc(11,201,"14",fee:900)));
			Assert.IsTrue(Line().IsTicked);
			Assert.AreEqual(0,Line().ListMarks.Count);
		}
		#endregion Which planned procedure

		#region A dictation of another day
		///<summary>Dictated yesterday, opened today: each line names the day it is entered with, and none ticks itself.</summary>
		[TestMethod]
		public void OfAnotherDay_EachLineNamesTheDay_AndWaits() {
			const string said="Completed the crown on fourteen. Plan a crown on fifteen. There is an old crown on nineteen. Tooth thirty, MB 21.5 millimeters. She tolerated it well. Missing one.";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"));
			JsonObject content=TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201,quote:"Completed the crown on fourteen"),
				TreatmentKit.Item(said,"PlannedTreatment","15","",201,quote:"Plan a crown on fifteen"),TreatmentKit.Item(said,"ExistingWork","19","",201,quote:"There is an old crown on nineteen"),
				TreatmentKit.Item(said,"ExistingWork","1",quote:"Missing one"));
			content["Sentences"]=new JsonArray(Sentence(said,"Tolerated well.","She tolerated it well"));
			Add(dictatedExam,said,content,daysAgo:1);
			string day=DateTime.Today.AddDays(-1).ToShortDateString();
			foreach(IChartLine chartLine in dictatedExam.ListLines) {
				bool hasDay=chartLine.KindText!="Missing";//a missing tooth is marked with no date
				Assert.AreEqual(hasDay,string.Join("/",chartLine.ListMarks).Contains(day,StringComparison.Ordinal),chartLine.KindText);
				Assert.AreEqual(!hasDay,chartLine.IsTicked,chartLine.KindText);
			}
			dictatedExam.ListLines[0].SetTicked(true);
			Assert.IsTrue(dictatedExam.ListLines[0].IsTicked);
			StringAssert.Contains(ObservationTexts.GetTreatment(dictatedExam.ListLines),day,"What is asked before it is added says it too.");
		}
		#endregion A dictation of another day

		#region What was said and is in no line
		///<summary>The sentence rests on the crown's words and on others; it was left out, and the fainting with it.</summary>
		[TestMethod]
		public void ASentenceThatSaysMore_IsOffered() {
			const string said="Completed the crown on fourteen, shade A2. She fainted for a minute.";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"));
			JsonObject content=TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201,note:"shade A2",quote:"Completed the crown on fourteen, shade A2"));
			content["Sentences"]=new JsonArray(Sentence(said,"Crown #14 completed; the patient fainted for a minute.","Completed the crown on fourteen","She fainted for a minute"),
				Sentence(said,"Shade A2.","shade A2"));
			Add(dictatedExam,said,content);
			Assert.AreEqual("+Set complete 14; +For the note 'Crown #14 completed; the patient fainted for a minute.'",Describe(dictatedExam));
		}

		///<summary>All its words are the line's own, but the line does not write the fainting: its note is empty.</summary>
		[TestMethod]
		public void ASentenceTheLineDoesNotWrite_IsOffered() {
			const string said="Completed the crown on fourteen, she fainted";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"));
			JsonObject content=TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201));
			content["Sentences"]=new JsonArray(Sentence(said,"The patient fainted.","she fainted"));
			Add(dictatedExam,said,content);
			Assert.AreEqual("+Set complete 14; +For the note 'The patient fainted.'",Describe(dictatedExam));
		}

		///<summary>The line that would have written it is taken away: the sentence is wanted after all.</summary>
		[TestMethod]
		public void WhenItsLineIsTakenAway_TheSentenceComesBack() {
			const string said="Crown on fourteen, shade A2.";
			DictatedExam dictatedExam=Exam();
			JsonObject content=TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment","14","",201,note:"shade A2",quote:"Crown on fourteen, shade A2"));
			content["Sentences"]=new JsonArray(Sentence(said,"Shade A2.","shade A2"));
			Add(dictatedExam,said,content);
			Assert.AreEqual("+Plan 14",Describe(dictatedExam));
			dictatedExam.ListLines[0].Remove();
			Assert.AreEqual("+For the note 'Shade A2.'",Describe(dictatedExam));
			Assert.AreEqual(0,dictatedExam.TakeJobsDone().Count);
		}

		///<summary>The draft left it out altogether: it is listed as said, as an exam's words that were not read, and the recording stays while it is there.</summary>
		[TestMethod]
		public void WhatRestsOnNoLine_IsListedAsSaid() {
			const string said="Okay, so. Completed the crown on fourteen, and she is allergic to latex. Next, thank you.";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201,quote:"Completed the crown on fourteen")));
			Assert.AreEqual("+Set complete 14; Not read 'she is allergic to latex'",Describe(dictatedExam));
			IChartLine chartLine=dictatedExam.ListLines[1];
			Assert.AreEqual(ChartLineRole.Words,chartLine.Role);
			Assert.IsFalse(chartLine.CanTick);
			dictatedExam.ListLines[0].Remove();
			Assert.IsTrue(dictatedExam.HasPending);
			Assert.AreEqual(0,dictatedExam.TakeJobsDone().Count);
			dictatedExam.ListLines[0].Remove();
			CollectionAssert.AreEqual(new long[] { 7 },dictatedExam.TakeJobsDone());
		}

		[TestMethod]
		public void WhatRestsOnNoLine_CanBePutInTheNote() {
			const string said="Completed the crown on fourteen, and she is allergic to latex.";
			DictatedExam dictatedExam=Exam(Proc(11,201,"14"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","14","",201,quote:"Completed the crown on fourteen")));
			dictatedExam.ListLines[1].ListChoices.Single(x => x.Text=="Put in the Note").Action();
			Assert.AreEqual("+Set complete 14; +For the note 'she is allergic to latex'",Describe(dictatedExam));
			Assert.AreEqual(0,dictatedExam.ListLines[1].ListChoices.Count);
		}
		#endregion What was said and is in no line

		#region An exam by voice
		private static ExamAnswer Say(DictatedExam dictatedExam,string text) {
			return dictatedExam.Read(new PhraseHeard(new SpokenPhrase(0,0,new short[16]),text,false));
		}

		///<summary>Said before midnight, added after it: entered with the day it was said, once a person saw that.</summary>
		[TestMethod]
		public void AnExamOfAnotherDay_LiveOrRecorded_Waits() {
			string day=DateTime.Today.AddDays(-1).ToShortDateString();
			DictatedExam dictatedExam=Exam();
			dictatedExam.FuncToday=() => DateTime.Today.AddDays(-1);
			Say(dictatedExam,"crown on fourteen");
			dictatedExam.FuncToday=() => DateTime.Today;
			Say(dictatedExam,"crown on fifteen");
			Say(dictatedExam,"missing one");
			dictatedExam.ReadTranscript("Crown on nineteen. Watch thirty occlusal.",5,DateTime.Today.AddDays(-1));
			foreach(IChartLine chartLine in dictatedExam.ListLines) {
				bool isOther=chartLine.PlaceText!="15" && chartLine.PlaceText!="1";
				Assert.AreEqual(!isOther,chartLine.IsTicked,chartLine.PlaceText);
				Assert.AreEqual(isOther,chartLine.ListMarks.Any(x => x.Contains(day,StringComparison.Ordinal)),chartLine.PlaceText);
			}
			IChartLine Line() => dictatedExam.ListLines.First(x => x.PlaceText=="14");
			Line().ListChanges.Single(x => x.Text=="Date").ListOptions[1].Action();
			Assert.IsTrue(Line().IsTicked && Line().ListMarks.Count==0,"Today was chosen.");
			Assert.AreEqual(0,dictatedExam.ListLines.First(x => x.PlaceText=="15").ListChanges.Count);
		}

		///<summary>A finding that is only a line of the note, and measurements, are compared with the note itself: the chart shows nothing of them.</summary>
		[TestMethod]
		public void WhatTheVisitsNoteHas_IsNotAddedAgain() {
			ConditionCodes conditionCodes=new ConditionCodes(Setup().Codes,new WorkCodeChoices(),"");
			ChartFacts Facts(string note) {
				return new ChartFacts(null,null,x => false,40) { FuncGetNote=x => x==DateTime.Today ? note : "" };
			}
			DictatedExam dictatedExam=new DictatedExam(new ObservationItems(1,conditionCodes,Facts("Seen.\r\n#19 O: watch nineteen occlusal\r\n#30: MB 21.5 mm")),UNIVERSAL);
			Say(dictatedExam,"watch nineteen occlusal");
			Say(dictatedExam,"watch eighteen occlusal");
			Say(dictatedExam,"tooth thirty MB 21.5 millimeters");
			Assert.AreEqual("19 The visit's note has this already; 18 ; 30 The visit's note has this already",
				string.Join("; ",dictatedExam.ListLines.Select(x => x.PlaceText+" "+string.Join("/",x.ListMarks))));
			Assert.AreEqual("18",string.Join(" ",dictatedExam.ListLines.Where(x => x.IsTicked).Select(x => x.PlaceText)));
		}

		///<summary>What a visit's note did not take is in the list again, and its recording stays.</summary>
		[TestMethod]
		public void LinesANoteDidNotTake_ComeBack() {
			DictatedExam dictatedExam=Exam();
			dictatedExam.ReturnNotes(new[] { new ObservationNoteLine() },"Refused");
			Assert.IsTrue(dictatedExam.HasPending);
			Assert.IsFalse(dictatedExam.ListLines.Single().IsTicked);
			Assert.AreEqual("Refused",dictatedExam.ListLines.Single().ListMarks[0]);
		}
		#endregion An exam by voice

		#region Next steps
		private static readonly System.Globalization.CultureInfo _us=new System.Globalization.CultureInfo("en-US",false);

		private static DictatedOrders Orders(string said,string text,string quote,params Procedure[] arrayProcedures) {
			DictatedOrders dictatedOrders=new DictatedOrders(1,UNIVERSAL,x => { }) { FuncProcCode=x => "Z"+x,FuncProvider=x => "AEX" };
			dictatedOrders.Refresh(new PatientData { PatNum=1,ListProcedures=arrayProcedures.ToList() });
			OrderDraft orderDraft=ReadSteps(said,new JsonObject { ["Kind"]="Appointment",["Text"]=text,["ProcCodes"]=new JsonArray("Z201"),["Quotes"]=new JsonArray(TreatmentKit.Quote(said,quote)),
				["Verified"]=true });
			dictatedOrders.AddDraft(new DictationListResult(new DictationTarget(DictationPlaceKind.NextSteps,1,0),7,"NextSteps",null,orderDraft,said),_us);
			return dictatedOrders;
		}

		private static OrderDraft ReadSteps(string said,JsonObject step) {
			DictationDraftRequest dictationDraftRequest=DictationDraftRequest.ForOrders("NextSteps",UNIVERSAL,TreatmentDraftLists.Create(Setup().Codes,TreatmentKit.Priorities,TreatmentKit.Prognoses,"",UNIVERSAL),
				Array.Empty<Provider>());
			return DictationDraftReader.ReadOrders(new SpeechDraft { Kind="NextSteps",Content=System.Text.Json.JsonSerializer.SerializeToElement(new JsonObject { ["Steps"]=new JsonArray(step) }) },
				dictationDraftRequest,said);
		}

		///<summary>"Crown on fifteen", and the crown planned is on 14: it was selected for the appointment by its code alone.</summary>
		[TestMethod]
		public void AnAppointment_TakesOnlyTheTeethThatWereNamed() {
			Procedure[] arrayProcedures={ Proc(11,201,"14"),Proc(12,201,"15") };
			foreach((string said,string text,string expected) in new[] { ("Crown on fifteen in two weeks","Crown prep","12"),("Crown in two weeks","Crown prep #14","11"),
				("Crown on thirty in two weeks","Crown prep",""),("Crowns in two weeks","Crowns","11,12"),("Crowns on 14 and 15 in two weeks","Crowns","11,12") })
			{
				DictatedOrders dictatedOrders=Orders(said,text,said,arrayProcedures);
				OrderItem orderItem=new OrderItem(1,7,ReadSteps(said,new JsonObject { ["Kind"]="Appointment",["Text"]=text,["ProcCodes"]=new JsonArray("Z201"),
					["Quotes"]=new JsonArray(TreatmentKit.Quote(said,said)),["Verified"]=true }).Items[0]);
				Assert.AreEqual(expected,string.Join(",",dictatedOrders.GetProceduresFor(orderItem).Select(x => x.ProcNum)),said);
				Assert.AreEqual(expected=="",dictatedOrders.ListLines[0].ListMarks.Any(x => x.StartsWith("Nothing planned",StringComparison.Ordinal)),said);
			}
		}

		///<summary>Dictated on another day: "in two weeks" names that day, a due date is counted from it and says so when it has passed, and what rests on no step is listed.</summary>
		[TestMethod]
		public void StepsOfAnotherDay_SayTheDay_AndWhatTheyLeaveOutIsListed() {
			const string said="Crown on fourteen in two weeks. She has a new heart valve.";
			OrderDraft orderDraft=ReadSteps(said,new JsonObject { ["Kind"]="Appointment",["Text"]="Crown",["When"]="in two weeks",["ProcCodes"]=new JsonArray(),
				["Quotes"]=new JsonArray(TreatmentKit.Quote(said,"Crown on fourteen in two weeks")),["Verified"]=true });
			DictatedOrders dictatedOrders=new DictatedOrders(1,UNIVERSAL,x => { });
			DateTime date=DateTime.Today.AddDays(-3);
			dictatedOrders.AddDraft(new DictationListResult(new DictationTarget(DictationPlaceKind.NextSteps,1,0),7,"NextSteps",null,orderDraft,said,dateDictated:date),_us);
			Assert.AreEqual("Appointment/Not read",string.Join("/",dictatedOrders.ListLines.Select(x => x.KindText)));
			StringAssert.Contains(dictatedOrders.ListLines[0].ListMarks.Single(),date.ToShortDateString());
			Assert.AreEqual("She has a new heart valve",dictatedOrders.ListLines[1].WordsText);
			int id=0;
			OrderItem orderItem=DictatedOrders.Create(new DictationListResult(new DictationTarget(DictationPlaceKind.NextSteps,1,0),7,"NextSteps",null,orderDraft,said,dateDictated:date),_us,ref id)[0];
			Assert.AreEqual("Crown\r\nWhen: in two weeks (said on "+date.ToShortDateString()+")",orderItem.GetNote());
			dictatedOrders.SetDone(orderItem);
			dictatedOrders.ListLines[0].Remove();
			Assert.IsTrue(dictatedOrders.HasPending && dictatedOrders.TakeJobsDone().Count==0,"The recording stays until someone has read it.");
			dictatedOrders.ListLines[0].Remove();
			CollectionAssert.AreEqual(new long[] { 7 },dictatedOrders.TakeJobsDone());
			dictatedOrders.AddDraft(new DictationListResult(new DictationTarget(DictationPlaceKind.NextSteps,1,0),7,"NextSteps",null,orderDraft,said),_us);
			StringAssert.StartsWith(dictatedOrders.ListLines[0].ListMarks.Single(),"Another line of this dictation was done before");
		}

		[TestMethod]
		public void AReferralSource_IsNotChosenForAnotherFirstName_NorForAnOrdinaryWord() {
			Referral[] arrayReferrals={ new Referral { ReferralNum=1,LName="Example",FName="Alex",BusinessName="" },new Referral { ReferralNum=2,LName="Post",FName="Robin",BusinessName="" },
				new Referral { ReferralNum=3,LName="",FName="",BusinessName="Smiles" } };
			foreach((string said,long referralNum) in new[] { ("Refer to Doctor Example",1L),("Refer to Alex Example",1L),("Refer to Dr. A. Example",1L),("Refer to Doctor Alex Example",1L),
				("Refer to Sam Example",0L),("Refer to Doctor Sam Example",0L),("Give the post op instructions",0L),("Post and core next, then refer her",0L),("Refer to Dr. Post",2L),
				("Lots of smiles",0L) })
			{
				Assert.AreEqual(referralNum,SpokenReferral.Find(said,arrayReferrals),said);
			}
		}
		#endregion Next steps
	}
}
