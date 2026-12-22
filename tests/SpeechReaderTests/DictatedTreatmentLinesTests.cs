// Dictated treatment as lines of the Chart's Dictation tab (SCRIBE-4b; docs/port-notes/SCRIBE-4b.md), without a database or a window: what each line says it will do and charge, what
// can be changed of it, the draft's questions, what goes into the visit's note and what would stand there twice, and endodontic measurements said live or in a recording.
// Made-up codes and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class DictatedTreatmentLinesTests {
		private const ToothNumberingNomenclature UNIVERSAL=ToothNumberingNomenclature.Universal;

		private static DictatedExam Exam(params Procedure[] arrayProcedures) {
			ConditionCodes conditionCodes=new ConditionCodes(PracticeSetup.CreateUsual().Codes,new WorkCodeChoices(),"Z901");
			return new DictatedExam(new ObservationItems(1,conditionCodes,new ChartFacts(null,arrayProcedures,x => false,40)),UNIVERSAL) {
				FuncDefs=x => (x==DefCat.TxPriorities ? TreatmentKit.Priorities : TreatmentKit.Prognoses).ToList() };
		}

		private static bool Add(DictatedExam dictatedExam,string said,JsonObject content,long jobNum=7,long procNumStarted=0,string toothNumStarted="") {
			TreatmentDraft treatmentDraft=TreatmentKit.Read(dictatedExam.Items.ConditionCodes.PracticeCodes,said,content,findingCode:"Z901");
			return dictatedExam.AddTreatment(new DictationListResult(new DictationTarget(DictationPlaceKind.Treatment,1,procNumStarted),jobNum,"TreatmentPlan",treatmentDraft,null,said),toothNumStarted);
		}

		private static Procedure Planned(long procNum,long codeNum,string toothNum,string surf="",double fee=100) {
			return new Procedure { ProcNum=procNum,CodeNum=codeNum,ToothNum=toothNum,Surf=surf,ProcStatus=ProcStat.TP,ProcFee=fee,UnitQty=1,DateTP=new DateTime(2026,12,1) };
		}

		private static string Describe(DictatedExam dictatedExam) {
			return string.Join("; ",dictatedExam.ListLines.Select(x => (x.IsTicked ? "+" : "")+x.KindText+(x.PlaceText=="" ? "" : " "+x.PlaceText)+(x.SurfacesText=="" ? "" : " "+x.SurfacesText)
				+(x.Role==ChartLineRole.Entry && x.CodeText!="" ? " "+x.CodeText : x.CodeText=="" && x.DescriptionText!="" ? " '"+x.DescriptionText+"'" : "")));
		}

		#region What it will do, and charge
		[TestMethod]
		public void EachLine_SaysWhatWillHappen_AndACompletedOneItsFee() {
			CultureInfo cultureInfoBefore=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US",false);
			try {
				const string said="Crown on fourteen planned. MO filling on three completed. Crown on thirty completed. There is an old crown on nineteen.";
				DictatedExam dictatedExam=Exam(Planned(11,112,"3","MO",240));
				Assert.IsTrue(Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment","14","",201,quote:"Crown on fourteen planned"),
					TreatmentKit.Item(said,"CompletedTreatment","3","MO",112,quote:"MO filling on three completed"),
					TreatmentKit.Item(said,"CompletedTreatment","30","",201,quote:"Crown on thirty completed"),
					TreatmentKit.Item(said,"ExistingWork","19","",201,quote:"an old crown on nineteen"))));
				Assert.AreEqual("+Plan 14 Z201; +Set complete 3 MO Z112; Done here 30 Z201; +Existing 19 Z201",Describe(dictatedExam));
				IReadOnlyList<IChartLine> listLines=dictatedExam.ListLines;
				Assert.AreEqual("",listLines[0].EffectText);
				Assert.IsTrue(listLines[0].IsPlan && !listLines[0].IsSetComplete && listLines[0].Fee==0);
				Assert.AreEqual("Planned 12/1/2026, fee $240.00",listLines[1].EffectText);
				Assert.IsTrue(listLines[1].IsSetComplete && listLines[1].Fee==240 && listLines[1].ListMarks.Count==0);
				Assert.AreEqual("",listLines[2].EffectText,"The mark says it.");
				StringAssert.Contains(listLines[2].ListMarks[0],"not billed");
				Assert.IsTrue(!listLines[2].IsSetComplete && listLines[2].Fee==0);
				Assert.AreEqual("Existing work, not billed",listLines[3].EffectText);
				Assert.AreEqual("MO filling on three completed",listLines[1].WordsText,"The dictation's words, not the draft's.");
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoBefore;
			}
		}

		///<summary>Which planned procedure, chosen from the menu: the one that is planned is what it says and charges from then on.</summary>
		[TestMethod]
		public void WhichPlannedProcedure_IsAsked_AndTheChoiceCanBeChanged() {
			const string said="Completed the filling on three";
			DictatedExam dictatedExam=Exam(Planned(11,112,"3","MO",240),Planned(12,111,"3","O",150));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment","3","DO",112)));
			IChartLine Line() => dictatedExam.ListLines.Single();
			Assert.IsFalse(Line().IsTicked || Line().CanTick,"Nothing is billed while it is not known what.");
			Assert.AreEqual("Completed",Line().KindText);
			ChartLineChoice choice=Line().ListChoices.Single(x => x.Text=="Which Planned Procedure?");
			Assert.AreEqual(3,choice.ListOptions.Count);
			choice.ListOptions[1].Action();
			Assert.AreEqual("Set complete",Line().KindText);
			Assert.AreEqual("Z111 O 150",Line().CodeText+" "+Line().SurfacesText+" "+Line().Fee.ToString(CultureInfo.InvariantCulture),"It is completed as it is planned.");
			Assert.IsFalse(Line().IsTicked,"Another code and surfaces than were said: a person ticks it.");
			Line().SetTicked(true);
			Assert.IsTrue(Line().IsTicked);
			Line().ListChoices.Single(x => x.ListOptions.Count>0).ListOptions.Last().Action();
			Assert.IsTrue(!Line().IsSetComplete && Line().Fee==0,"None of them: existing work.");
			Assert.AreEqual("Done here",Line().KindText);
		}

		[TestMethod]
		public void More_ChangesKindAreaAndUnits() {
			const string said="Scaling upper right, and a crown on fourteen";
			DictatedExam dictatedExam=Exam();
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment","","",802),TreatmentKit.Item(said,"PlannedTreatment","14","",201)));
			void Choose(int index,params string[] arrayTexts) {
				IReadOnlyList<ChartLineChoice> listOptions=dictatedExam.ListLines[index].ListChanges;
				foreach(string text in arrayTexts.SkipLast(1)) {
					listOptions=listOptions.Single(x => x.Text==text).ListOptions;
				}
				listOptions.Single(x => x.Text==arrayTexts.Last()).Action();
			}
			Assert.AreEqual("Plan Z802; +Plan 14 Z201",Describe(dictatedExam),"No quadrant: it cannot be added, and does not say Mouth.");
			dictatedExam.ListLines[0].ListChoices.Single(x => x.Text=="Which Area?").ListOptions.Single(x => x.Text=="LL").Action();
			Choose(0,"Area","UR");
			Choose(1,"Units","2");
			Assert.AreEqual("+Plan UR Z802; Plan 14 Z201",Describe(dictatedExam));
			Assert.IsTrue(dictatedExam.ListLines[1].ListChanges.Single(x => x.Text=="Units").ListOptions.Single(x => x.IsChecked).Text=="2");
			Choose(1,"Kind","Existing work");
			Assert.AreEqual("Existing",dictatedExam.ListLines[1].KindText);
			Assert.IsFalse(dictatedExam.ListLines[1].ListChanges.Any(x => x.Text=="Priority"),"Existing work has none.");
			Choose(1,"Kind","Missing tooth");
			Assert.AreEqual("Missing",dictatedExam.ListLines[1].KindText);
			Assert.AreEqual(0,Exam().ListLines.Count);
		}

		///<summary>The quote is in the dictation, and the tooth beside it is another: a charge on the wrong tooth, were it ticked by itself.</summary>
		[TestMethod]
		[DataRow("Completed the MO filling on nineteen","3",true,false)]
		[DataRow("Completed the MO, tooth 14","3",true,false)]
		[DataRow("Completed the MO filling on three","3",false,true)]
		[DataRow("Completed the MO on 14 and 3","3",false,true)]
		[DataRow("Completed the MO filling, two carpules","3",false,false)]//no tooth is named: no other one, and not this one
		[DataRow("Completed the MO on number three","3",false,true)]
		public void AnotherToothThanTheWordsName_IsMarked(string said,string tooth,bool isMarked,bool isTicked) {
			DictatedExam dictatedExam=Exam(Planned(11,112,"3","MO"));
			Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment",tooth,"MO",112)));
			Assert.AreEqual(isTicked,dictatedExam.ListLines[0].IsTicked);
			Assert.AreEqual(isMarked,dictatedExam.ListLines[0].ListMarks.Contains("The words name another tooth: check"));
		}

		///<summary>The API finds "6-" where "6+" was said: every charge of that numbering waits for a person, also one whose words are right.</summary>
		[TestMethod]
		[DataRow("CompletedTreatment",true)]
		[DataRow("PlannedTreatment",true)]
		[DataRow("ExistingWork",false)]
		public void HaderupsSign_IsCheckedByAPerson(string kind,bool isMarked) {
			const string said="Zirconia crown on 6+";
			ConditionCodes conditionCodes=new ConditionCodes(PracticeSetup.CreateUsual().Codes,new WorkCodeChoices(),"Z901");
			foreach(string signed in new[] { "6-","6+" }) {
				DictatedExam dictatedExam=new DictatedExam(new ObservationItems(1,conditionCodes,new ChartFacts(null,Array.Empty<Procedure>(),x => false,40)),ToothNumberingNomenclature.Haderup);
				TreatmentDraft treatmentDraft=TreatmentKit.Read(conditionCodes.PracticeCodes,said,TreatmentKit.Content(TreatmentKit.Item(said,kind,signed,"",201)),ToothNumberingNomenclature.Haderup);
				dictatedExam.AddTreatment(new DictationListResult(new DictationTarget(DictationPlaceKind.Treatment,1,0),7,"TreatmentPlan",treatmentDraft,null,said),"");
				IChartLine Line() => dictatedExam.ListLines[0];
				Assert.AreEqual(isMarked,Line().ListMarks.Any(x => x.StartsWith("Check the jaw",StringComparison.Ordinal)),signed);
				Assert.IsTrue(!isMarked || !Line().IsTicked,signed);
				Line().SetTooth(signed=="6-" ? "30" : "14");//picked on the chart
				Assert.IsFalse(Line().ListMarks.Any(x => x.StartsWith("Check the jaw",StringComparison.Ordinal)),signed);
			}
		}

		[TestMethod]
		public void ALineOfTheReader_HasNoMenu() {
			DictatedExam dictatedExam=Exam();
			dictatedExam.ReadTranscript("crown on fourteen",1);
			Assert.AreEqual(0,dictatedExam.ListLines.Single().ListChanges.Count);
			Assert.AreEqual("",dictatedExam.ListLines.Single().EffectText);
		}
		#endregion What it will do, and charge

		#region Questions and jobs
		[TestMethod]
		public void TheDraftsQuestions_AreListed_AndHoldNothingUp() {
			const string said="Crown on fourteen";
			DictatedExam dictatedExam=Exam();
			JsonObject content=TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment","14","",201));
			content["Questions"]=new JsonArray("Which visit?","Before the root canal?");
			Assert.IsTrue(Add(dictatedExam,said,content));
			Assert.IsFalse(Add(dictatedExam,said,content),"Once");
			Assert.AreEqual("+Plan 14 Z201; Question 'Which visit?'; Question 'Before the root canal?'",Describe(dictatedExam));
			dictatedExam.ListLines[1].Remove();
			Assert.AreEqual(2,dictatedExam.ListLines.Count);
			dictatedExam.ListLines[0].Remove();
			Assert.IsFalse(dictatedExam.HasPending);
			Assert.AreEqual(0,dictatedExam.ListLines.Count);
			CollectionAssert.AreEqual(new long[] { 7 },dictatedExam.TakeJobsDone());
			Assert.IsTrue(Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment","14","",201)),jobNum:8));
			Assert.AreEqual(1,dictatedExam.ListLines.Count,"The questions of the one before do not come back.");
		}

		[TestMethod]
		public void ThrownAway_TheJobStays() {
			const string said="Crown on fourteen. Patient tolerated well.";
			DictatedExam dictatedExam=Exam();
			JsonObject content=TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment","14","",201,quote:"Crown on fourteen"));
			content["Sentences"]=new JsonArray(new JsonObject { ["Text"]="Tolerated well.",["Quotes"]=new JsonArray(TreatmentKit.Quote(said,"Patient tolerated well")),["Verified"]=true });
			Add(dictatedExam,said,content);
			Assert.AreEqual(2,dictatedExam.ListLines.Count);
			dictatedExam.Clear();
			Assert.IsTrue(!dictatedExam.HasPending && dictatedExam.ListLines.Count==0 && dictatedExam.TakeJobsDone().Count==0);
			Assert.IsTrue(Add(dictatedExam,said,content),"It can be opened again from Dictations.");
		}
		#endregion Questions and jobs

		#region The visit's note
		///<summary>What was said of an item is the item's own line of the note. A sentence of the draft's note is offered only when it rests on other words.</summary>
		[TestMethod]
		public void TheDraftsNote_IsOfferedOnlyForWhatNoLineSays() {
			const string said="Crown on fourteen, shade A2. She tolerated it well. Next visit in two weeks.";
			DictatedExam dictatedExam=Exam();
			JsonObject content=TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment","14","",201,note:"shade A2",quote:"Crown on fourteen, shade A2"));
			JsonObject Sentence(string text,string quote,bool isVerified) {
				return new JsonObject { ["Text"]=text,["Quotes"]=new JsonArray(TreatmentKit.Quote(said,quote)),["Verified"]=isVerified };
			}
			content["Sentences"]=new JsonArray(Sentence("Crown #14 planned, shade A2.","shade A2",true),Sentence("Tolerated well.","She tolerated it well",true),
				Sentence("Consent obtained.","consent was signed",false));
			Add(dictatedExam,said,content);
			Assert.AreEqual("+Plan 14 Z201; +For the note 'Tolerated well.'; For the note 'Consent obtained.'; Not read",Describe(dictatedExam));
			Assert.AreEqual("Next visit in two weeks",dictatedExam.ListLines[3].WordsText,"The draft says nothing of it.");
			Assert.AreEqual("Not found in the dictation: check",dictatedExam.ListLines[2].ListMarks.Single());
			Assert.AreEqual("She tolerated it well",dictatedExam.ListLines[1].WordsText);
		}

		[TestMethod]
		public void Measurements_InARecordedTreatment_AreALineOfTheNote_AndNotTwice() {
			const string said="Root canal on thirty done. Tooth thirty. MB twenty-one and a half, reference MB cusp, size 25. Shade A2.";
			DictatedExam dictatedExam=Exam();
			JsonObject Content(string note) {
				return TreatmentKit.Content(TreatmentKit.Item(said,"PlannedTreatment","30","",201,note:note,quote:"Root canal on thirty done"));
			}
			Add(dictatedExam,said,Content(""));
			Assert.AreEqual("+Plan 30 Z201; +For the note 30 '#30: MB 21.5 mm, reference MB cusp, file 25'; Not read",Describe(dictatedExam));
			Assert.AreEqual("Shade A2",dictatedExam.ListLines[2].WordsText);
			dictatedExam=Exam();
			Add(dictatedExam,said,Content("MB 21.5 mm, reference MB cusp"));
			Assert.AreEqual("+Plan 30 Z201; Not read",Describe(dictatedExam),"The item's own line has them.");
		}

		///<summary>No tooth said: asked for, unless it was dictated of a planned procedure of one.</summary>
		[TestMethod]
		public void Measurements_WithoutTheirTooth_AreAsked() {
			const string said="Completed. MB 21.5, DL 20.";
			foreach(string toothNumStarted in new[] { "","30" }) {
				DictatedExam dictatedExam=Exam(Planned(11,301,"30"));
				Add(dictatedExam,said,TreatmentKit.Content(TreatmentKit.Item(said,"CompletedTreatment",quote:"Completed")),7,11,toothNumStarted);
				IChartLine chartLine=dictatedExam.ListLines.Single(x => x.KindText=="For the note");
				if(toothNumStarted=="") {
					Assert.IsFalse(chartLine.IsTicked || chartLine.CanTick);
					Assert.AreEqual("Which tooth?",chartLine.ListMarks.Single());
					Assert.AreEqual(ChartLineEdits.Tooth,chartLine.Edits);
					chartLine.SetTooth("30");
				}
				Assert.IsTrue(chartLine.IsTicked);
				Assert.AreEqual("#30: MB 21.5 mm; DL 20 mm",chartLine.DescriptionText);
			}
		}
		#endregion The visit's note

		#region Measurements at an exam
		private static ExamAnswer Say(DictatedExam dictatedExam,string? text) {
			return dictatedExam.Read(new PhraseHeard(new SpokenPhrase(0,0,new short[16]),text,false));
		}

		[TestMethod]
		public void Measurements_SaidLive_AndTakenBack() {
			DictatedExam dictatedExam=Exam();
			Say(dictatedExam,"crown on fourteen");
			Say(dictatedExam,"tooth thirty");
			ExamAnswer examAnswer=Say(dictatedExam,"MB twenty-one and a half, reference MB cusp");
			Assert.AreEqual("#30: MB 21.5 mm, reference MB cusp",examAnswer.TextNote);
			Say(dictatedExam,"DL twenty");
			Assert.AreEqual("+Existing 14 Z201; +For the note 30 '#30: MB 21.5 mm, reference MB cusp'; +For the note 30 '#30: DL 20 mm'",Describe(dictatedExam),"Tooth thirty waited for them.");
			Assert.IsTrue(Say(dictatedExam,"undo").IsUndone);
			Assert.AreEqual(2,dictatedExam.ListLines.Count);
			Assert.AreEqual("14",dictatedExam.ListLines[0].PlaceText,"Undo took back what was said last, not the crown.");
			Say(dictatedExam,"crown on fifteen");
			dictatedExam.Undo();
			Assert.AreEqual("+Existing 14 Z201; +For the note 30 '#30: MB 21.5 mm, reference MB cusp'",Describe(dictatedExam));
		}

		///<summary>What an exam holds too is the exam's: places of teeth read as lengths would be wrong measurements, and lost findings.</summary>
		[TestMethod]
		[DataRow("fourteen distal, fifteen")]
		[DataRow("14 distal 15")]
		[DataRow("mesial 12, distal 13")]
		[DataRow("crown on 30")]
		public void WhatAnExamCanHold_IsNoMeasurement(string said) {
			DictatedExam dictatedExam=Exam();
			Assert.AreEqual("",Say(dictatedExam,said).TextNote);
			Assert.IsFalse(dictatedExam.ListLines.Any(x => x.KindText=="For the note"),said);
		}

		///<summary>"Crown on" waits for its tooth: what follows is that, whatever it looks like.</summary>
		[TestMethod]
		public void InTheMiddleOfASentence_NothingIsAMeasurement() {
			DictatedExam dictatedExam=Exam();
			Say(dictatedExam,"existing crown on");
			Assert.AreEqual("",Say(dictatedExam,"30 MB 21").TextNote);
			dictatedExam=Exam();
			Say(dictatedExam,"tooth thirty");
			Say(dictatedExam,null);
			Assert.AreEqual("MB 21",Say(dictatedExam,"MB 21").TextNote,"A phrase was lost: the tooth is asked.");
			Assert.IsFalse(dictatedExam.ListLines.Last().IsTicked);
		}

		[TestMethod]
		public void Measurements_InARecordedExam_AreNoExamsWords() {
			DictatedExam dictatedExam=Exam();
			dictatedExam.ReadTranscript("Crown on fourteen. Tooth thirty, MB 21.5 millimeters, DL 20. Crown on fifteen.",5);
			Assert.AreEqual("+Existing 14 Z201; +Existing 15 Z201; +For the note 30 '#30: MB 21.5 mm; DL 20 mm'",Describe(dictatedExam));
			CollectionAssert.AreEqual(new long[] { 5 },dictatedExam.ListJobNums.ToArray());
		}
		#endregion Measurements at an exam
	}
}
