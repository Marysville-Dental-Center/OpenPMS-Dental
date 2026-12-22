// AUTONOTE-PROCS (docs/specs/autonote-completed-procedures.md): the built-in Completed Procedures auto note prompt. The rules (on the scratch
// database only because a Procedure reads a preference when it is made); then on it (Fb2Db): each treatment area's line as an appointment writes it, a group note on planned procedures filled when
// they are set complete, a signed one left alone, and a code's default note carrying the prompt. Synthetic patients and notes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class AutoNoteProceduresRulesTests {
		private static readonly string _prompt=AutoNoteProcedures.GetPromptText();

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();//a Procedure reads a preference when it is made
		}

		private static string GetLineTest(Procedure procedure) {
			return "line"+procedure.ProcNum;
		}

		[TestMethod]
		public void PromptText_IsAPromptOfTheAutoNoteSyntax() {
			Assert.AreEqual("[Prompt:\"Completed Procedures\"]",_prompt);
			Assert.AreEqual(1,AutoNoteControls.GetPrompts("Done: "+_prompt).Count,"the composer's own pattern finds it");
			Assert.IsTrue(AutoNoteProcedures.HasPrompt("a "+_prompt+" b"));
			Assert.IsFalse(AutoNoteProcedures.HasPrompt("[Prompt:\"Shade\"]"));
			Assert.IsFalse(AutoNoteProcedures.HasPrompt(null));
		}

		[TestMethod]
		public void GetLines_CompletedOnly_InTheOrderEntered_EachOnce() {
			List<Procedure> listProcedures=new List<Procedure> {
				new Procedure { ProcNum=30,ProcStatus=ProcStat.C },
				new Procedure { ProcNum=10,ProcStatus=ProcStat.C },
				new Procedure { ProcNum=20,ProcStatus=ProcStat.TP },
				new Procedure { ProcNum=40,ProcStatus=ProcStat.EC },
				new Procedure { ProcNum=10,ProcStatus=ProcStat.C },
			};
			CollectionAssert.AreEqual(new[] { "line10","line30" },AutoNoteProcedures.GetLines(listProcedures,GetLineTest));
		}

		[TestMethod]
		public void Fill_ThePromptReplacedInPlace_OneLineEach_TheTextAroundKept() {
			List<Procedure> listProcedures=new List<Procedure> {
				new Procedure { ProcNum=1,ProcStatus=ProcStat.C },
				new Procedure { ProcNum=2,ProcStatus=ProcStat.C },
			};
			Assert.AreEqual("Procedures:\r\nline1\r\nline2\r\nBP 120/80.",
				AutoNoteProcedures.Fill("Procedures:\r\n"+_prompt+"\r\nBP 120/80.",listProcedures,isBuiltIn:true,GetLineTest));
		}

		[TestMethod]
		public void Fill_NoneComplete_ThePromptWaits() {
			List<Procedure> listProcedures=new List<Procedure> { new Procedure { ProcNum=1,ProcStatus=ProcStat.TP } };
			string note="Procedures: "+_prompt;
			Assert.AreEqual(note,AutoNoteProcedures.Fill(note,listProcedures,isBuiltIn:true,GetLineTest));
			Assert.AreEqual(note,AutoNoteProcedures.Fill(note,new List<Procedure>(),isBuiltIn:true,GetLineTest));
		}

		[TestMethod]
		public void Fill_NotAProceduresNote_ThePromptRemoved() {
			Assert.AreEqual("Task: .",AutoNoteProcedures.Fill("Task: "+_prompt+".",null,isBuiltIn:true,GetLineTest));
		}

		[TestMethod]
		public void Fill_ThePracticesOwnPromptOfTheName_LeftToIt() {
			List<Procedure> listProcedures=new List<Procedure> { new Procedure { ProcNum=1,ProcStatus=ProcStat.C } };
			string note="Procedures: "+_prompt;
			Assert.AreEqual(note,AutoNoteProcedures.Fill(note,listProcedures,isBuiltIn:false,GetLineTest));
			Assert.AreEqual(note,AutoNoteProcedures.Fill(note,null,isBuiltIn:false,GetLineTest));
		}
	}

	[TestClass]
	public class AutoNoteProceduresDbTests {
		private static readonly DateTime _dateVisit=new DateTime(2026,12,8);
		private static readonly string _prompt=AutoNoteProcedures.GetPromptText();
		private Userod _userod=null!;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_userod=Fb2Db.LogInWith(EnumPermType.Setup,EnumPermType.ProcComplCreate,EnumPermType.ProcCompleteEdit,EnumPermType.ProcedureNoteFull);
			SetDefaultNote("D0140","");
			SetDefaultNote("D2391","");
		}

		[TestCleanup]
		public void Cleanup() {
			SetDefaultNote("D0140","");
			SetDefaultNote("D2391","");
		}

		private static void SetDefaultNote(string code,string note) {
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(code);
			procedureCode.DefaultNote=note;
			procedureCode.DefaultTPNote="";
			ProcedureCodes.Update(procedureCode);
			ProcedureCodes.RefreshCache();
		}

		private static Patient NewPatient() {
			return PatientT.CreatePatient(lName:"Sampleton",fName:"Prompt"+Guid.NewGuid().ToString("N").Substring(0,6));
		}

		private static string Abbr(string code) {
			return ProcedureCodes.GetProcCode(code).AbbrDesc;
		}

		///<summary>The patient's planned procedures on an appointment of the visit's date: a filling on tooth 3, occlusal, and a limited exam.</summary>
		private static (Appointment appointment,List<Procedure> listProcedures) PlanVisit(Patient patient) {
			Operatory operatory=OperatoryT.CreateOperatory("ANP"+Guid.NewGuid().ToString("N").Substring(0,6));
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,_dateVisit.AddHours(9),operatory.OperatoryNum,patient.PriProv);
			List<Procedure> listProcedures=new List<Procedure> {
				ProcedureT.CreateProcedure(patient,"D2391",ProcStat.TP,"3",100,_dateVisit,aptNum:appointment.AptNum,surf:"O"),
				ProcedureT.CreateProcedure(patient,"D0140",ProcStat.TP,"",60,_dateVisit,aptNum:appointment.AptNum),
			};
			return (appointment,listProcedures);
		}

		///<summary>A group note on the procedures, with the note given, as the Chart's Group Note makes one.</summary>
		private static Procedure MakeGroupNote(Patient patient,List<Procedure> listProcedures,string note) {
			Procedure procedureGroup=new Procedure {
				PatNum=patient.PatNum,
				ProcStatus=ProcStat.EC,
				ProcDate=_dateVisit,
				DateEntryC=DateTime.Now,
				ProvNum=patient.PriProv,
				CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode),
				Note=note,
			};
			Procedures.Insert(procedureGroup);
			foreach(Procedure procedure in listProcedures) {
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureGroup.ProcNum });
			}
			return procedureGroup;
		}

		private static void SetComplete(Patient patient,Appointment appointment) {
			Procedures.SetCompleteInAppt(appointment,new List<InsPlan>(),new List<PatPlan>(),patient,new List<InsSub>(),false);
		}

		[TestMethod]
		public void GetLine_AsTheAppointmentWritesEachProcedure() {
			Patient patient=NewPatient();
			Assert.AreEqual("#3-O-"+Abbr("D2391"),AutoNoteProcedures.GetLine(ProcedureT.CreateProcedure(patient,"D2391",ProcStat.C,"3",100,_dateVisit,surf:"O")),"surface");
			Assert.AreEqual("#30-"+Abbr("D2740"),AutoNoteProcedures.GetLine(ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"30",900,_dateVisit)),"tooth");
			Assert.AreEqual(Abbr("D0140"),AutoNoteProcedures.GetLine(ProcedureT.CreateProcedure(patient,"D0140",ProcStat.C,"",60,_dateVisit)),"mouth");
			Assert.AreEqual("UL-"+Abbr("D4341"),AutoNoteProcedures.GetLine(ProcedureT.CreateProcedure(patient,"D4341",ProcStat.C,"",200,_dateVisit,surf:"UL")),"quadrant");
		}

		[TestMethod]
		public void GroupNoteOnPlannedProcedures_FilledWhenTheyAreSetComplete() {
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> listProcedures)=PlanVisit(patient);
			Procedure procedureGroup=MakeGroupNote(patient,listProcedures,"Procedures:\r\n"+_prompt+"\r\nBP 120/80.");
			Assert.AreEqual("Procedures:\r\n"+_prompt+"\r\nBP 120/80.",
				AutoNoteProcedures.FillForProcedures(Procedures.GetOneProc(procedureGroup.ProcNum,true).Note,AutoNoteProcedures.GetProceduresForNote(procedureGroup.ProcNum)),
				"none complete yet: the prompt waits");
			SetComplete(patient,appointment);
			Procedure procedureGroupNow=Procedures.GetOneProc(procedureGroup.ProcNum,true);
			Assert.AreEqual("Procedures:\r\n#3-O-"+Abbr("D2391")+"\r\n"+Abbr("D0140")+"\r\nBP 120/80.",procedureGroupNow.Note,"one line each, in the order entered");
			Assert.AreEqual(_userod.UserNum,procedureGroupNow.UserNum,"written by the user who set them complete");
		}

		[TestMethod]
		public void SignedGroupNote_KeepsThePrompt() {
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> listProcedures)=PlanVisit(patient);
			Procedure procedureGroup=MakeGroupNote(patient,listProcedures,"Procedures: "+_prompt);
			Fb2Db.Execute("UPDATE procnote SET Signature='signed-by-test' WHERE ProcNum="+procedureGroup.ProcNum);
			SetComplete(patient,appointment);
			Procedure procedureGroupNow=Procedures.GetOneProc(procedureGroup.ProcNum,true);
			Assert.AreEqual("Procedures: "+_prompt,procedureGroupNow.Note);
			Assert.AreEqual("signed-by-test",procedureGroupNow.Signature);
		}

		[TestMethod]
		public void DefaultNoteCarryingThePrompt_TheVisitsGroupNoteListsItsProcedures() {
			SetDefaultNote("D0140","Exam.\r\n"+_prompt);
			SetDefaultNote("D2391","Filling.");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> _)=PlanVisit(patient);
			SetComplete(patient,appointment);
			long codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			Procedure procedureGroup=Procedures.Refresh(patient.PatNum).Single(x => x.CodeNum==codeNumGroup);
			string note=Procedures.GetOneProc(procedureGroup.ProcNum,true).Note;
			//FB-3g's order of the texts; the prompt, in the exam's text, is filled with both procedures the group note took
			StringAssert.Contains(note,"Exam.\r\n#3-O-"+Abbr("D2391")+"\r\n"+Abbr("D0140"));
			StringAssert.Contains(note,"Filling.");
			Assert.IsFalse(AutoNoteProcedures.HasPrompt(note),note);
		}

		///<summary>SCRIBE-3: a template filled from a dictation has the visit's completed procedures at the prompt, here and in an auto note a response brings
		///in; what is asked of the language model has nothing of them.</summary>
		[TestMethod]
		public void TemplateFilledFromADictation_ListsTheProcedures_AndNeverSendsThem() {
			string unique=Guid.NewGuid().ToString("N").Substring(0,8);
			string response="Filled : {Procs "+unique+"}";
			AutoNoteControls.Insert(new AutoNoteControl { Descript="Kind "+unique,ControlType="OneResponse",ControlLabel="",ControlOptions="None\r\n"+response });
			AutoNotes.Insert(new AutoNote { AutoNoteName="Procs "+unique,MainText="Again: "+_prompt+"\r\n" });
			AutoNote autoNote=new AutoNote { AutoNoteName="Visit "+unique,MainText="Procedures:\r\n"+_prompt+" [Prompt:\"Kind "+unique+"\"]" };
			AutoNotes.Insert(autoNote);
			AutoNoteControls.RefreshCache();
			AutoNotes.RefreshCache();
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> listProcedures)=PlanVisit(patient);
			Procedure procedureGroup=MakeGroupNote(patient,listProcedures,"");
			SetComplete(patient,appointment);
			AutoNoteTemplate autoNoteTemplate=AutoNoteTemplate.Build(autoNote);
			string sent=System.Text.Json.JsonSerializer.Serialize(DictationDraftRequest.ForTemplate(ToothNumberingNomenclature.Universal,autoNoteTemplate).Context);
			Assert.IsFalse(sent.Contains("#3") || sent.Contains(Abbr("D2391")) || sent.Contains(AutoNoteProcedures.PROMPT_NAME),sent);
			string lines="#3-O-"+Abbr("D2391")+"\r\n"+Abbr("D0140");
			Assert.AreEqual("Procedures:\r\n"+lines+" Filled \r\nAgain: "+lines,
				autoNoteTemplate.Fill(x => response,AutoNoteProcedures.GetProceduresForNote(procedureGroup.ProcNum)).Text);
			Assert.AreEqual("Procedures:\r\n"+_prompt+" [Prompt:\"Kind "+unique+"\"]",autoNoteTemplate.Fill(x => null,new List<Procedure>()).Text,"None complete: it waits.");
			Assert.AreEqual("Procedures:\r\n None",autoNoteTemplate.Fill(x => "None",null).Text,"Not a procedure's note.");
		}

		[TestMethod]
		public void DefaultNoteCarryingThePrompt_ListsTheWholeVisit_ProceduresWithoutDefaultNotesToo() {
			SetDefaultNote("D0140","Exam.\r\n"+_prompt);
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> _)=PlanVisit(patient);
			SetComplete(patient,appointment);
			long codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			Procedure procedureGroup=Procedures.Refresh(patient.PatNum).Single(x => x.CodeNum==codeNumGroup);
			//the filling's code has no default note: it is listed all the same
			Assert.AreEqual("Exam.\r\n#3-O-"+Abbr("D2391")+"\r\n"+Abbr("D0140"),Procedures.GetOneProc(procedureGroup.ProcNum,true).Note);
		}

		[TestMethod]
		public void GetProceduresForNote_AGroupNotesProcedures_ElseTheProcedure() {
			Patient patient=NewPatient();
			(Appointment _,List<Procedure> listProcedures)=PlanVisit(patient);
			Procedure procedureGroup=MakeGroupNote(patient,listProcedures,"");
			CollectionAssert.AreEquivalent(listProcedures.Select(x => x.ProcNum).ToList(),
				AutoNoteProcedures.GetProceduresForNote(procedureGroup.ProcNum).Select(x => x.ProcNum).ToList());
			CollectionAssert.AreEqual(new[] { listProcedures[0].ProcNum },
				AutoNoteProcedures.GetProceduresForNote(listProcedures[0].ProcNum).Select(x => x.ProcNum).ToArray());
		}
	}
}
