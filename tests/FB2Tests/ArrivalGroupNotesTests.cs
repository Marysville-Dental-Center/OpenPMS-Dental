// AUTONOTE-ARRIVE (docs/specs/autonote-on-arrival.md): the visit's group note made when the patient arrives, with the auto notes whose
// procedure code lists take the appointment's procedures, each once. The rules without a database; then on the scratch database (Fb2Db): an
// appointment marked arrived by its confirmation status, arrival again, Time Arrived filled in, the day's unsigned note added to, a signed one
// left, no auto note for the codes, a broken appointment, the Completed Procedures prompt filled at completion, an auto note deleted.
// Synthetic patients and notes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class ArrivalGroupNotesRulesTests {
		private static AutoNoteCodes Codes(long autoNoteNum,string name,string procCodes) {
			return new AutoNoteCodes { AutoNoteNum=autoNoteNum,AutoNoteName=name,ProcCodeRanges=ProcCodeRanges.Get(procCodes) };
		}

		[TestMethod]
		public void GetAutoNoteNums_InTheAppointmentsOrder_EachOnce() {
			List<AutoNoteCodes> listAutoNoteCodes=new List<AutoNoteCodes> {
				Codes(1,"Composite filling","D2330-D2394"),
				Codes(2,"Crown and build-up","D2710-D2799,D2950"),
				Codes(3,"Periodic exam","D0120"),
			};
			CollectionAssert.AreEqual(new List<long> { 1,2 },ArrivalGroupNotes.GetAutoNoteNums(
				new[] { "D2391","D2391","D2392","D2950","D2740","D1110" },listAutoNoteCodes),"three fillings once; the build-up and crown once; the prophy none");
			CollectionAssert.AreEqual(new List<long> { 2,1 },ArrivalGroupNotes.GetAutoNoteNums(new[] { "d2740","D2391" },listAutoNoteCodes),"case ignored");
			Assert.AreEqual(0,ArrivalGroupNotes.GetAutoNoteNums(new[] { "D1110","" },listAutoNoteCodes).Count);
		}

		[TestMethod]
		public void GetAutoNoteNums_TwoAutoNotesTakingOneCode_InTheOrderOfTheirNames() {
			List<AutoNoteCodes> listAutoNoteCodes=new List<AutoNoteCodes> { Codes(5,"Zeta","D0120"),Codes(6,"alpha","D0100-D0199") };
			CollectionAssert.AreEqual(new List<long> { 6,5 },ArrivalGroupNotes.GetAutoNoteNums(new[] { "D0120" },listAutoNoteCodes));
		}

		[TestMethod]
		public void IsArrival_AnArrivalTimeWhereThereWasNone() {
			DateTime date=new DateTime(2026,12,8);
			Appointment none=new Appointment { DateTimeArrived=date };
			Appointment at9=new Appointment { DateTimeArrived=date.AddHours(9) };
			Appointment at905=new Appointment { DateTimeArrived=date.AddHours(9).AddMinutes(5) };
			Assert.IsTrue(ArrivalGroupNotes.IsArrival(none,at9),"Time Arrived filled in");
			Assert.IsTrue(ArrivalGroupNotes.IsArrival(null,at9),"a new appointment already arrived");
			Assert.IsFalse(ArrivalGroupNotes.IsArrival(at9,at905),"the time corrected");
			Assert.IsFalse(ArrivalGroupNotes.IsArrival(none,none));
			Assert.IsFalse(ArrivalGroupNotes.IsArrival(at9,none),"the time cleared");
			Assert.IsFalse(ArrivalGroupNotes.HasArrivalTime(new Appointment { DateTimeArrived=DateTime.MinValue }));
		}

		[TestMethod]
		public void IsVisit_ScheduledOrComplete() {
			Assert.IsTrue(ArrivalGroupNotes.IsVisit(ApptStatus.Scheduled));
			Assert.IsTrue(ArrivalGroupNotes.IsVisit(ApptStatus.Complete));
			foreach(ApptStatus apptStatus in new[] { ApptStatus.Broken,ApptStatus.Planned,ApptStatus.UnschedList,ApptStatus.PtNote,ApptStatus.None }) {
				Assert.IsFalse(ArrivalGroupNotes.IsVisit(apptStatus),apptStatus.ToString());
			}
		}

		[TestMethod]
		public void Tidy_AsCodeGroupsTidyTheirs_ABackwardsRangeOrALongListRefused() {
			Assert.AreEqual("D2330-D2394,D2950",AutoNoteProcCodes.Tidy(" D2330 - D2394 , D2950,,d2950 ",out string error),error);
			Assert.AreEqual("",AutoNoteProcCodes.Tidy("  ",out error));
			Assert.IsNull(AutoNoteProcCodes.Tidy("D2394-D2330",out error));
			StringAssert.Contains(error,"D2394-D2330");
			Assert.IsNull(AutoNoteProcCodes.Tidy(string.Join(",",Enumerable.Range(1000,900).Select(x => "D"+x)),out error));
			StringAssert.Contains(error,"too long");
		}

		[TestMethod]
		public void GetText_EachAutoNoteOnItsOwnLines() {
			Assert.AreEqual("Composite.\r\nShade: [Prompt:\"Shade\"]\r\nCrown prep.",
				ArrivalGroupNotes.GetText(new[] { "Composite.\r\nShade: [Prompt:\"Shade\"]\r\n","","Crown prep." }));
		}
	}

	[TestClass]
	public class ArrivalGroupNotesDbTests {
		private static readonly DateTime _dateVisit=new DateTime(2026,12,8);
		private const string TEXT_FILLING="Composite. Shade: [Prompt:\"Shade\"]";
		private const string TEXT_CROWN="Crown prep. Impression: [Prompt:\"Impression\"]";
		private Userod _userod=null!;
		private long _defNumArrived;
		private long _defNumArrivedBefore;
		private readonly List<long> _listAutoNoteNums=new List<long>();

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_userod=Fb2Db.LogInWith(EnumPermType.Setup,EnumPermType.ProcComplCreate,EnumPermType.ProcCompleteEdit,EnumPermType.ProcedureNoteFull,
				EnumPermType.AppointmentEdit);
			Fb2Db.Execute("DELETE FROM autonoteproccode");
			_defNumArrivedBefore=PrefC.GetLong(PrefName.AppointmentTimeArrivedTrigger);
			_defNumArrived=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true).First().DefNum;
			Prefs.UpdateLong(PrefName.AppointmentTimeArrivedTrigger,_defNumArrived);
		}

		[TestCleanup]
		public void Cleanup() {
			Prefs.UpdateLong(PrefName.AppointmentTimeArrivedTrigger,_defNumArrivedBefore);
			foreach(long autoNoteNum in _listAutoNoteNums) {
				AutoNotes.Delete(autoNoteNum);
			}
			AutoNotes.RefreshCache();
		}

		private long AddAutoNote(string name,string text,string procCodes) {
			AutoNote autoNote=new AutoNote { AutoNoteName=name+" "+Guid.NewGuid().ToString("N").Substring(0,6),MainText=text };
			AutoNotes.Insert(autoNote);
			AutoNotes.RefreshCache();
			AutoNoteProcCodes.Save(autoNote.AutoNoteNum,AutoNoteProcCodes.Tidy(procCodes,out string _)!);
			_listAutoNoteNums.Add(autoNote.AutoNoteNum);
			return autoNote.AutoNoteNum;
		}

		private static Patient NewPatient() {
			return PatientT.CreatePatient(lName:"Sampleton",fName:"Arrive"+Guid.NewGuid().ToString("N").Substring(0,6));
		}

		///<summary>An appointment on the visit's date with the procedures given as (code, tooth, surface), all planned.</summary>
		private static (Appointment appointment,List<Procedure> listProcedures) PlanVisit(Patient patient,ApptStatus apptStatus,
			params (string code,string tooth,string surf)[] arrayProcs)
		{
			Operatory operatory=OperatoryT.CreateOperatory("ARR"+Guid.NewGuid().ToString("N").Substring(0,6));
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,_dateVisit.AddHours(9),operatory.OperatoryNum,patient.PriProv,aptStatus:apptStatus);
			List<Procedure> listProcedures=arrayProcs.Select(x => ProcedureT.CreateProcedure(patient,x.code,ProcStat.TP,x.tooth,100,_dateVisit,
				aptNum:appointment.AptNum,surf:x.surf)).ToList();
			return (appointment,listProcedures);
		}

		private static (Appointment appointment,List<Procedure> listProcedures) PlanFillingsAndCrown(Patient patient) {
			return PlanVisit(patient,ApptStatus.Scheduled,("D2391","3","O"),("D2391","4","O"),("D2391","5","O"),("D2740","30",""),("D2950","30",""),
				("D1110","",""));
		}

		private static List<Procedure> GetGroupNotes(long patNum) {
			long codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			return Procedures.Refresh(patNum).Where(x => x.CodeNum==codeNumGroup).OrderBy(x => x.ProcNum)
				.Select(x => Procedures.GetOneProc(x.ProcNum,true)).ToList();
		}

		private static List<long> GetAttached(long groupNum) {
			return ProcGroupItems.GetForGroup(groupNum).Select(x => x.ProcNum).OrderBy(x => x).ToList();
		}

		private static int CountOf(string text,string part) {
			return (text.Length-text.Replace(part,"").Length)/part.Length;
		}

		private void MarkArrived(Appointment appointment) {
			Appointments.SetConfirmed(appointment,_defNumArrived);
		}

		[TestMethod]
		public void MarkedArrived_OneGroupNote_EachAutoNoteOnce_TheProceduresAttached() {
			AddAutoNote("Composite filling",TEXT_FILLING,"D2330-D2394");
			AddAutoNote("Crown and build-up",TEXT_CROWN,"D2710-D2799, D2950");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> listProcedures)=PlanFillingsAndCrown(patient);
			MarkArrived(appointment);
			List<Procedure> listGroups=GetGroupNotes(patient.PatNum);
			Assert.AreEqual(1,listGroups.Count,"one group note for the visit");
			string note=listGroups[0].Note;
			Assert.AreEqual(1,CountOf(note,TEXT_FILLING),note);
			Assert.AreEqual(1,CountOf(note,TEXT_CROWN),note);
			Assert.AreEqual(ProcStat.EC,listGroups[0].ProcStatus);
			Assert.AreEqual(_dateVisit,listGroups[0].ProcDate.Date);
			Assert.AreEqual(appointment.ProvNum,listGroups[0].ProvNum,"the appointment's provider");
			Assert.AreEqual(_userod.UserNum,listGroups[0].UserNum,"written by the user who marked the patient arrived");
			CollectionAssert.AreEqual(listProcedures.Select(x => x.ProcNum).OrderBy(x => x).ToList(),GetAttached(listGroups[0].ProcNum));
			Assert.IsTrue(listProcedures.All(x => Procedures.GetOneProc(x.ProcNum,false).ProcStatus==ProcStat.TP),"the procedures stay planned");
		}

		[TestMethod]
		public void MarkedArrivedAgain_NothingChanges() {
			AddAutoNote("Composite filling",TEXT_FILLING,"D2330-D2394");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> _)=PlanFillingsAndCrown(patient);
			MarkArrived(appointment);
			string noteFirst=GetGroupNotes(patient.PatNum).Single().Note;
			MarkArrived(appointment);
			Assert.AreEqual(noteFirst,GetGroupNotes(patient.PatNum).Single().Note);
		}

		[TestMethod]
		public void TimeArrivedFilledIn_TheNoteIsMade_ACorrectedTimeMakesNone() {
			AddAutoNote("Composite filling",TEXT_FILLING,"D2330-D2394");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> _)=PlanFillingsAndCrown(patient);
			Appointment appointmentOld=appointment.Copy();
			appointment.DateTimeArrived=_dateVisit.AddHours(9).AddMinutes(2);
			Appointments.Update(appointment,appointmentOld);
			Appointment appointmentCorrected=appointment.Copy();
			appointmentCorrected.DateTimeArrived=_dateVisit.AddHours(9).AddMinutes(5);
			ArrivalGroupNotes.MakeIfArrived(appointment,appointmentCorrected,_userod.UserNum);
			Assert.AreEqual(0,GetGroupNotes(patient.PatNum).Count,"a corrected time is no arrival");
			ArrivalGroupNotes.MakeIfArrived(appointmentOld,appointment,_userod.UserNum);
			Assert.AreEqual(1,CountOf(GetGroupNotes(patient.PatNum).Single().Note,TEXT_FILLING));
		}

		[TestMethod]
		public void TheDaysUnsignedGroupNote_AddedTo() {
			AddAutoNote("Composite filling",TEXT_FILLING,"D2330-D2394");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> listProcedures)=PlanFillingsAndCrown(patient);
			Procedure procedureGroup=GroupNoteDefaultNotes.NewGroupNote(patient.PatNum,_dateVisit,0,patient.PriProv,_userod.UserNum,
				ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode));
			procedureGroup.Note="Patient early.";
			Procedures.Insert(procedureGroup);
			MarkArrived(appointment);
			Procedure procedureGroupNow=GetGroupNotes(patient.PatNum).Single();
			Assert.AreEqual(procedureGroup.ProcNum,procedureGroupNow.ProcNum);
			Assert.AreEqual("Patient early.\r\n"+TEXT_FILLING,procedureGroupNow.Note);
			Assert.AreEqual(listProcedures.Count,GetAttached(procedureGroup.ProcNum).Count);
		}

		[TestMethod]
		public void SignedGroupNoteOfTheDay_LeftAlone_ANewOneMade() {
			AddAutoNote("Composite filling",TEXT_FILLING,"D2330-D2394");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> _)=PlanFillingsAndCrown(patient);
			Procedure procedureGroup=GroupNoteDefaultNotes.NewGroupNote(patient.PatNum,_dateVisit,0,patient.PriProv,_userod.UserNum,
				ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode));
			procedureGroup.Note="Signed earlier.";
			Procedures.Insert(procedureGroup);
			Fb2Db.Execute("UPDATE procnote SET Signature='signed-by-test' WHERE ProcNum="+procedureGroup.ProcNum);
			MarkArrived(appointment);
			List<Procedure> listGroups=GetGroupNotes(patient.PatNum);
			Assert.AreEqual(2,listGroups.Count);
			Assert.AreEqual("Signed earlier.",listGroups[0].Note);
			Assert.AreEqual(TEXT_FILLING,listGroups[1].Note);
		}

		[TestMethod]
		public void NoAutoNoteForTheCodes_NoNote() {
			AddAutoNote("Periodic exam","Exam.","D0120");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> _)=PlanFillingsAndCrown(patient);
			MarkArrived(appointment);
			Assert.AreEqual(0,GetGroupNotes(patient.PatNum).Count);
		}

		[TestMethod]
		public void BrokenAppointment_NoNote() {
			AddAutoNote("Composite filling",TEXT_FILLING,"D2330-D2394");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> _)=PlanVisit(patient,ApptStatus.Broken,("D2391","3","O"));
			MarkArrived(appointment);
			Assert.AreEqual(0,GetGroupNotes(patient.PatNum).Count);
		}

		[TestMethod]
		public void CompletedProceduresPromptInTheAutoNote_FilledWhenTheyAreSetComplete() {
			AddAutoNote("Composite filling","Composite:\r\n"+AutoNoteProcedures.GetPromptText(),"D2330-D2394");
			Patient patient=NewPatient();
			(Appointment appointment,List<Procedure> _)=PlanVisit(patient,ApptStatus.Scheduled,("D2391","3","O"),("D2391","4","O"));
			MarkArrived(appointment);
			StringAssert.Contains(GetGroupNotes(patient.PatNum).Single().Note,AutoNoteProcedures.GetPromptText(),"waits while planned");
			Procedures.SetCompleteInAppt(Appointments.GetOneApt(appointment.AptNum),new List<InsPlan>(),new List<PatPlan>(),patient,new List<InsSub>(),false);
			string abbr=ProcedureCodes.GetProcCode("D2391").AbbrDesc;
			Assert.AreEqual("Composite:\r\n#3-O-"+abbr+"\r\n#4-O-"+abbr,GetGroupNotes(patient.PatNum).Single().Note);
		}

		[TestMethod]
		public void AutoNoteDeleted_ItsCodesGoWithIt() {
			long autoNoteNum=AddAutoNote("Composite filling",TEXT_FILLING,"D2330-D2394");
			Assert.AreEqual("D2330-D2394",AutoNoteProcCodes.GetForAutoNote(autoNoteNum));
			AutoNoteProcCodes.Save(autoNoteNum,"D2391");
			Assert.AreEqual("D2391",AutoNoteProcCodes.GetForAutoNote(autoNoteNum),"saved again: replaced");
			AutoNotes.Delete(autoNoteNum);
			Assert.AreEqual("",AutoNoteProcCodes.GetForAutoNote(autoNoteNum));
			AutoNoteProcCodes.Save(autoNoteNum+1000000,"");
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM autonoteproccode WHERE AutoNoteNum="+(autoNoteNum+1000000)),"an empty list keeps no row");
		}
	}
}
