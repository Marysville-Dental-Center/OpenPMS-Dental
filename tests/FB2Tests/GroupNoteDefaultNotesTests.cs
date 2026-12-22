// FB-3g (docs/specs/fb3g-default-notes.md): a procedure code's default notes go into the visit's group note, never into the procedure. The rules
// without a database; then on the scratch database (Fb2Db): an appointment set complete, a second completion the same day, a signed group note, a
// code with no default note, the Auto Note preference; and a source check that no other path writes a default note into a procedure.
// Synthetic patients and notes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class GroupNoteDefaultNotesRulesTests {
		[TestMethod]
		public void GetText_TpThenCompleted_EachOnItsOwnLine() {
			Assert.AreEqual("Planned.\r\nDone: \"\".",GroupNoteDefaultNotes.GetText("Planned.","Done: \"\".",isPromptForAutoNote:true));
			Assert.AreEqual("Done.",GroupNoteDefaultNotes.GetText("","Done.",true));
			Assert.AreEqual("Planned.",GroupNoteDefaultNotes.GetText("Planned.","",true));
			Assert.AreEqual("",GroupNoteDefaultNotes.GetText("","",true));
		}

		[TestMethod]
		public void GetText_AutoNotePromptsRemoved_WhenNotPrompted() {
			Assert.AreEqual("Anesthetic: [[Anesthetic]].",GroupNoteDefaultNotes.GetText("","Anesthetic: [[Anesthetic]].",isPromptForAutoNote:true));
			Assert.AreEqual("Anesthetic: .",GroupNoteDefaultNotes.GetText("","Anesthetic: [[Anesthetic]].",isPromptForAutoNote:false));
		}

		[TestMethod]
		public void Append_AddsANewLineOnlyBetweenTexts() {
			Assert.AreEqual("A\r\nB",GroupNoteDefaultNotes.Append("A","B"));
			Assert.AreEqual("B",GroupNoteDefaultNotes.Append("","B"));
			Assert.AreEqual("A",GroupNoteDefaultNotes.Append("A",""));
		}

		///<summary>No path writes a code's default note into a procedure: ProcCodeNotes.GetNote is read only by GroupNoteDefaultNotes, by the
		///making of a group note (GroupNoteL, for the Chart's Group Note menu item and Dictate in Edit Procedure: the ~GRP~ code's own note, for the group
		///note) and by ProcCodeNotes itself.</summary>
		[TestMethod]
		public void Source_DefaultNotesAreReadOnlyForGroupNotes() {
			string root=Path.GetDirectoryName(Fb2Db.FindRepoFile("OpenPmsDentalBusiness/OpenPmsDentalBusiness.csproj"))!;
			root=Path.GetDirectoryName(root)!;
			List<string> listFound=new List<string>();
			foreach(string folder in new[] { "OpenPmsDental","OpenPmsDentalBusiness" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					if(path.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar,StringComparison.Ordinal)
						|| path.Contains(Path.DirectorySeparatorChar+"bin"+Path.DirectorySeparatorChar,StringComparison.Ordinal))
					{
						continue;
					}
					int count=Regex.Matches(File.ReadAllText(path),@"ProcCodeNotes\.GetNote\(").Count;
					if(count>0) {
						listFound.Add(Path.GetFileName(path)+":"+count);
					}
				}
			}
			listFound.Sort(StringComparer.Ordinal);
			CollectionAssert.AreEqual(new[] { "GroupNoteDefaultNotes.cs:3","GroupNoteL.cs:1" },listFound.ToArray(),string.Join(", ",listFound));
		}
	}

	[TestClass]
	public class GroupNoteDefaultNotesDbTests {
		private const string NOTE_EXAM="Limited exam. Findings: \"\".";
		private const string NOTE_FILLING="Anesthetic: \"\" carpules. Shade: \"\".";
		private const string NOTE_FILLING_TP="Patient chose composite.";
		private static readonly DateTime _dateVisit=new DateTime(2026,12,4);
		private Userod _userod=null!;
		private bool _isPromptBefore;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_userod=Fb2Db.LogInWith(EnumPermType.Setup,EnumPermType.ProcComplCreate,EnumPermType.ProcCompleteEdit,EnumPermType.ProcedureNoteFull);
			_isPromptBefore=PrefC.GetBool(PrefName.ProcPromptForAutoNote);
			SetDefaultNotes("D0140",NOTE_EXAM,"");
			SetDefaultNotes("D2391",NOTE_FILLING,NOTE_FILLING_TP);
		}

		[TestCleanup]
		public void Cleanup() {
			SetDefaultNotes("D0140","","");
			SetDefaultNotes("D2391","","");
			Prefs.UpdateBool(PrefName.ProcPromptForAutoNote,_isPromptBefore);
		}

		private static void SetDefaultNotes(string code,string note,string noteTp) {
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(code);
			procedureCode.DefaultNote=note;
			procedureCode.DefaultTPNote=noteTp;
			ProcedureCodes.Update(procedureCode);
			ProcedureCodes.RefreshCache();
		}

		private static Patient NewPatient() {
			return PatientT.CreatePatient(lName:"Sampleton",fName:"Visit"+Guid.NewGuid().ToString("N").Substring(0,6));
		}

		///<summary>The patient's group notes (~GRP~, not deleted), with their newest notes, oldest first.</summary>
		private static List<Procedure> GetGroupNotes(long patNum) {
			long codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			List<long> listProcNums=Procedures.Refresh(patNum).Where(x => x.CodeNum==codeNumGroup).Select(x => x.ProcNum).ToList();
			return Procedures.GetManyProc(listProcNums,true).OrderBy(x => x.ProcNum).ToList();
		}

		private static List<long> GetAttached(long groupNum) {
			return ProcGroupItems.GetForGroup(groupNum).Select(x => x.ProcNum).OrderBy(x => x).ToList();
		}

		///<summary>Completes the patient's planned procedures on an appointment of the visit's date, as Set Complete on the appointment does.</summary>
		private static List<Procedure> CompleteOnAppointment(Patient patient,params string[] arrayCodes) {
			Operatory operatory=OperatoryT.CreateOperatory("FB3g"+Guid.NewGuid().ToString("N").Substring(0,6));
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,_dateVisit.AddHours(9),operatory.OperatoryNum,patient.PriProv);
			List<Procedure> listProcedures=arrayCodes.Select(x => ProcedureT.CreateProcedure(patient,x,ProcStat.TP,x=="D2391" ? "3" : "",100,_dateVisit,
				aptNum:appointment.AptNum,surf:x=="D2391" ? "O" : "")).ToList();
			Procedures.SetCompleteInAppt(appointment,new List<InsPlan>(),new List<PatPlan>(),patient,new List<InsSub>(),false);
			return listProcedures;
		}

		///<summary>Rules, here because a Procedure reads a preference when it is made.</summary>
		[TestMethod]
		public void CanTakeText_OnlyAnUnsignedUnlockedGroupNote() {
			Assert.IsTrue(GroupNoteDefaultNotes.CanTakeText(new Procedure { ProcStatus=ProcStat.EC }));
			Assert.IsFalse(GroupNoteDefaultNotes.CanTakeText(new Procedure { ProcStatus=ProcStat.EC,Signature="sig" }));
			Assert.IsFalse(GroupNoteDefaultNotes.CanTakeText(new Procedure { ProcStatus=ProcStat.EC,Signature2="sig" }));
			Assert.IsFalse(GroupNoteDefaultNotes.CanTakeText(new Procedure { ProcStatus=ProcStat.EC,IsLocked=true }));
			Assert.IsFalse(GroupNoteDefaultNotes.CanTakeText(new Procedure { ProcStatus=ProcStat.D }));
		}

		[TestMethod]
		public void PickGroupNote_SameDateAndClinic_AttachedFirst_ThenNewest() {
			DateTime date=new DateTime(2026,12,4);
			List<Procedure> listGroups=new List<Procedure> {
				new Procedure { ProcNum=10,ProcStatus=ProcStat.EC,ProcDate=date,ClinicNum=1 },
				new Procedure { ProcNum=11,ProcStatus=ProcStat.EC,ProcDate=date,ClinicNum=1 },
				new Procedure { ProcNum=12,ProcStatus=ProcStat.EC,ProcDate=date,ClinicNum=1,Signature="sig" },
				new Procedure { ProcNum=13,ProcStatus=ProcStat.EC,ProcDate=date.AddDays(1),ClinicNum=1 },
				new Procedure { ProcNum=14,ProcStatus=ProcStat.EC,ProcDate=date,ClinicNum=2 },
			};
			Assert.AreEqual(11,GroupNoteDefaultNotes.PickGroupNote(listGroups,date,1,new List<long>())?.ProcNum,"the newest");
			Assert.AreEqual(10,GroupNoteDefaultNotes.PickGroupNote(listGroups,date,1,new List<long> { 10 })?.ProcNum,"one already attached");
			Assert.IsNull(GroupNoteDefaultNotes.PickGroupNote(listGroups,date.AddDays(2),1,new List<long>()),"none of that date");
			Assert.IsNull(GroupNoteDefaultNotes.PickGroupNote(listGroups.FindAll(x => x.ProcNum==12),date,1,new List<long>()),"only a signed one");
		}

		///<summary>Rules, here because a Procedure reads a preference when it is made. AUTONOTE-PROCS: the whole visit is attached.</summary>
		[TestMethod]
		public void GetProcNumsToAttach_TheTextsThenTheVisitsOtherCompletedProcedures_InNoGroupNote() {
			DateTime date=new DateTime(2026,12,4);
			const long codeNumGroup=900;
			List<Procedure> listPatient=new List<Procedure> {
				new Procedure { ProcNum=1,ProcStatus=ProcStat.C,ProcDate=date,ClinicNum=1 },//brought a text
				new Procedure { ProcNum=2,ProcStatus=ProcStat.C,ProcDate=date,ClinicNum=1 },//no default note: attached too
				new Procedure { ProcNum=3,ProcStatus=ProcStat.TP,ProcDate=date,ClinicNum=1 },//not complete
				new Procedure { ProcNum=4,ProcStatus=ProcStat.C,ProcDate=date.AddDays(-1),ClinicNum=1 },//another date
				new Procedure { ProcNum=5,ProcStatus=ProcStat.C,ProcDate=date,ClinicNum=2 },//another clinic
				new Procedure { ProcNum=6,ProcStatus=ProcStat.C,ProcDate=date,ClinicNum=1 },//in another group note
				new Procedure { ProcNum=7,ProcStatus=ProcStat.C,ProcDate=date,ClinicNum=1 },//already attached
				new Procedure { ProcNum=8,ProcStatus=ProcStat.EC,ProcDate=date,ClinicNum=1,CodeNum=codeNumGroup },//a group note
			};
			List<ProcGroupItem> listItems=new List<ProcGroupItem> {
				new ProcGroupItem { ProcNum=6,GroupNum=50 },
				new ProcGroupItem { ProcNum=7,GroupNum=60 },
			};
			CollectionAssert.AreEqual(new List<long> { 1,2 },
				GroupNoteDefaultNotes.GetProcNumsToAttach(listPatient,date,1,new List<long> { 1 },listItems,60,codeNumGroup));
			CollectionAssert.AreEqual(new List<long> { 2 },
				GroupNoteDefaultNotes.GetProcNumsToAttach(listPatient,date,1,new List<long> { 1 },
					listItems.Append(new ProcGroupItem { ProcNum=1,GroupNum=60 }).ToList(),60,codeNumGroup),"one already attached is left out");
		}

		[TestMethod]
		public void AppointmentSetComplete_TextsInOneNewGroupNote_ProceduresWithoutNotes() {
			Patient patient=NewPatient();
			List<Procedure> listProcedures=CompleteOnAppointment(patient,"D0140","D2391");
			foreach(Procedure procedure in listProcedures) {
				Procedure procedureNow=Procedures.GetOneProc(procedure.ProcNum,true);
				Assert.AreEqual(ProcStat.C,procedureNow.ProcStatus);
				Assert.AreEqual("",procedureNow.Note,"no default note in the procedure");
			}
			List<Procedure> listGroups=GetGroupNotes(patient.PatNum);
			Assert.AreEqual(1,listGroups.Count,"one group note for the visit");
			Assert.AreEqual(NOTE_EXAM+"\r\n"+NOTE_FILLING_TP+"\r\n"+NOTE_FILLING,listGroups[0].Note,"in order; the TP text before the completed text");
			Assert.AreEqual(ProcStat.EC,listGroups[0].ProcStatus);
			Assert.AreEqual(_dateVisit,listGroups[0].ProcDate.Date);
			Assert.AreEqual("",listGroups[0].Signature??"");
			Assert.AreEqual(_userod.UserNum,listGroups[0].UserNum);
			CollectionAssert.AreEqual(listProcedures.Select(x => x.ProcNum).OrderBy(x => x).ToList(),GetAttached(listGroups[0].ProcNum));
		}

		[TestMethod]
		public void SecondCompletionTheSameDay_AddsToTheSameGroupNote() {
			Patient patient=NewPatient();
			List<Procedure> listFirst=CompleteOnAppointment(patient,"D0140");
			List<Procedure> listSecond=CompleteOnAppointment(patient,"D2391");
			List<Procedure> listGroups=GetGroupNotes(patient.PatNum);
			Assert.AreEqual(1,listGroups.Count);
			Assert.AreEqual(NOTE_EXAM+"\r\n"+NOTE_FILLING_TP+"\r\n"+NOTE_FILLING,listGroups[0].Note);
			Assert.AreEqual(2,GetAttached(listGroups[0].ProcNum).Count);
		}

		[TestMethod]
		public void SignedGroupNote_LeftAlone_ANewOneMade() {
			Patient patient=NewPatient();
			CompleteOnAppointment(patient,"D0140");
			Procedure procedureGroup=GetGroupNotes(patient.PatNum).Single();
			Fb2Db.Execute("UPDATE procnote SET Signature='signed-by-test' WHERE ProcNum="+procedureGroup.ProcNum);
			CompleteOnAppointment(patient,"D2391");
			List<Procedure> listGroups=GetGroupNotes(patient.PatNum);
			Assert.AreEqual(2,listGroups.Count);
			Assert.AreEqual(NOTE_EXAM,listGroups[0].Note,"the signed note unchanged");
			Assert.AreEqual("signed-by-test",listGroups[0].Signature);
			Assert.AreEqual(NOTE_FILLING_TP+"\r\n"+NOTE_FILLING,listGroups[1].Note);
		}

		[TestMethod]
		public void VisitsProcedureWithoutDefaultNote_AttachedToTheGroupNote() {
			Patient patient=NewPatient();
			List<Procedure> listProcedures=CompleteOnAppointment(patient,"D0140","D0120");
			Procedure procedureGroup=GetGroupNotes(patient.PatNum).Single();
			Assert.AreEqual(NOTE_EXAM,procedureGroup.Note,"D0120 brings no text");
			CollectionAssert.AreEqual(listProcedures.Select(x => x.ProcNum).OrderBy(x => x).ToList(),GetAttached(procedureGroup.ProcNum),"but is attached");
		}

		[TestMethod]
		public void CodeWithoutDefaultNote_MakesNoGroupNote() {
			Patient patient=NewPatient();
			CompleteOnAppointment(patient,"D0120");
			Assert.AreEqual(0,GetGroupNotes(patient.PatNum).Count);
		}

		[TestMethod]
		public void AutoNotePromptsRemoved_WhenThePracticeIsNotPrompted() {
			Prefs.UpdateBool(PrefName.ProcPromptForAutoNote,false);
			SetDefaultNotes("D0140","Exam. [[Findings]] Done.","");
			Patient patient=NewPatient();
			CompleteOnAppointment(patient,"D0140");
			Assert.AreEqual("Exam.  Done.",GetGroupNotes(patient.PatNum).Single().Note);
		}
	}
}
