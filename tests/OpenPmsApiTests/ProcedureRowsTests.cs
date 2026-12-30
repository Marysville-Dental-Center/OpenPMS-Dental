// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain readers of procedures, claim procedures and appointments through the OpenPMS API, against the fake API's rows, with the questions counted.
// That both ways give the same rows is the trial's (tests/ApiTrialTests/Reads/PlainReads.cs). No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Eclaims;
using Appointment=OpenPmsDentalBusiness.Appointment;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using EobAttach=OpenPmsDentalBusiness.EobAttach;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using ProcNote=OpenPmsDentalBusiness.ProcNote;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProcedureRowsTests {
		private const long PATIENT=21;
		private PlainRowsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.Procedures,ApiArea.Claims,ApiArea.Appointments,ApiArea.Patients,ApiArea.Images);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static JsonNode? ToKey(long num) {
			return num==0 ? null : JsonValue.Create(num);
		}

		private long AddProcedure(string procDate,string status="C",long aptNum=0) {
			return _kit.Add<Procedure>(new JsonObject { ["PatNum"]=PATIENT,["ProcDate"]=procDate,["ProcStatus"]=status,["AptNum"]=ToKey(aptNum) });
		}

		private void AddNote(long procNum,string time,string note,string signature="",string signature2="") {
			_kit.Add<ProcNote>(new JsonObject { ["PatNum"]=PATIENT,["ProcNum"]=procNum,["EntryDateTime"]="2026-12-01T"+time+":00-08:00",["Note"]=note,["UserNum"]=5,["Signature"]=signature,["SigIsTopaz"]=false,
				["UserNum2"]=6,["Signature2"]=signature2 });
		}

		#region Procedures
		///<summary>A screening looks for the sealant that is planned already: of this tooth, these surfaces in any case, and this status.</summary>
		[TestMethod]
		public void AProcedureByItsToothAndSurfaces() {
			long Add(string toothNum,string surf,string status,long patNum=PATIENT) => _kit.Add<Procedure>(new JsonObject { ["PatNum"]=patNum,["ProcStatus"]=status,["ToothNum"]=toothNum,["Surf"]=surf });
			Add("3","O","C");
			long procNum=Add("3","OL","TP");
			Add("3","OL","TP");
			Add("14","OL","TP",patNum:PATIENT+1);
			Assert.AreEqual(procNum,Procedures.GetProcForPatByToothSurfStat(PATIENT,3,"ol",ProcStat.TP).ProcNum);
			Assert.IsNull(Procedures.GetProcForPatByToothSurfStat(PATIENT,3,"O",ProcStat.TP));
			Assert.IsNull(Procedures.GetProcForPatByToothSurfStat(PATIENT,14,"OL",ProcStat.TP));
		}

		///<summary>The newest note; of two in the same second the one with the higher number. A procedure that is not there is an empty one and no null, as from the database.</summary>
		[TestMethod]
		public void OneProcedure_WithItsNewestNote() {
			long procNum=AddProcedure("2026-11-02");
			AddNote(procNum,"09:00","first");
			AddNote(procNum,"10:00","second");
			AddNote(procNum,"10:00","third",signature:"sig");
			_kit.TakeRequests();
			Assert.AreEqual("",Procedures.GetOneProc(procNum,includeNote:false).Note);
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Procedure procedure=Procedures.GetOneProc(procNum,includeNote:true);
			Assert.AreEqual("third sig 5",procedure.Note+" "+procedure.Signature+" "+procedure.UserNum);
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			Assert.AreEqual(0,Procedures.GetOneProc(999999,includeNote:true).ProcNum);
			_kit.TakeRequests();
			Assert.AreEqual(0,Procedures.GetOneProc(0,includeNote:true).ProcNum);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>The procedures in one question and all their notes in another, never one for each. Here the second signature comes along, too.</summary>
		[TestMethod]
		public void ManyProcedures_WithTheirNotes_AreTwoQuestions() {
			long procNumFirst=AddProcedure("2026-11-02");
			long procNumSecond=AddProcedure("2026-11-01");
			AddNote(procNumFirst,"09:00","one",signature:"a",signature2:"b");
			AddNote(procNumSecond,"09:00","");
			_kit.TakeRequests();
			List<Procedure> listProcedures=Procedures.GetManyProc(new List<long> { procNumSecond,procNumFirst,procNumFirst },includeNote:true);
			CollectionAssert.AreEqual(new[] { procNumFirst,procNumSecond },listProcedures.Select(x => x.ProcNum).ToList());
			Assert.AreEqual("one a b 6",listProcedures[0].Note+" "+listProcedures[0].Signature+" "+listProcedures[0].Signature2+" "+listProcedures[0].UserNum2);
			Assert.AreEqual(5,listProcedures[1].UserNum,"An empty note has its writer: it can be signed.");
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			Assert.AreEqual(0,Procedures.GetManyProc(new List<long>(),includeNote:true).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>A patient's by their dates and without deleted ones; an appointment's in the order in which they were entered.</summary>
		[TestMethod]
		public void OfAPatient_AndOfAnAppointment() {
			long procNumLate=AddProcedure("2026-11-20",aptNum:31);
			long procNumEarly=AddProcedure("2026-11-03","TP",aptNum:31);
			AddProcedure("2026-11-01","D");
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { procNumEarly,procNumLate },Procedures.Refresh(PATIENT).Select(x => x.ProcNum).ToList());
			CollectionAssert.AreEqual(new[] { procNumLate,procNumEarly },Procedures.GetProcsForSingle(31,isPlanned:false).Select(x => x.ProcNum).ToList());
			Assert.AreEqual(0,Procedures.GetProcsForSingle(31,isPlanned:true).Count);
			Assert.AreEqual(3,_kit.TakeRequests().Count);
		}

		///<summary>The completed ones of some days, both days with them, in one question for a patient and one for the notes; a group note only where it is asked for.</summary>
		[TestMethod]
		public void CompletedOfSomeDays() {
			long procNumFirst=AddProcedure("2026-11-02");
			long procNumGroup=AddProcedure("2026-11-04","EC");
			long procNumLast=AddProcedure("2026-11-06");
			AddProcedure("2026-11-04","TP");
			AddProcedure("2026-11-01");
			AddProcedure("2026-11-07");
			AddNote(procNumGroup,"09:00","the visit");
			_kit.TakeRequests();
			List<Procedure> listProcedures=Procedures.GetCompletedForDateRange(new DateTime(2026,11,2),new DateTime(2026,11,6),listPatNums:new List<long> { PATIENT },includeNote:true,includeGroupNote:true);
			CollectionAssert.AreEqual(new[] { procNumFirst,procNumGroup,procNumLast },listProcedures.Select(x => x.ProcNum).ToList());
			Assert.AreEqual("the visit",listProcedures[1].Note);
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			CollectionAssert.AreEqual(new[] { procNumFirst,procNumLast },Procedures.GetCompletedForDateRange(new DateTime(2026,11,2),new DateTime(2026,11,6)).Select(x => x.ProcNum).ToList());
			Assert.AreEqual(0,Procedures.GetCompletedForDateRange(new DateTime(2026,11,2),new DateTime(2026,11,6),new List<long> { 7 }).Count,"another code");
			_kit.TakeRequests();
			//A coverage without an end has no last day, and one that ended before it began has no days.
			Assert.AreEqual(4,Procedures.GetCompletedForDateRange(DateTime.MinValue,DateTime.MaxValue,listPatNums:new List<long> { PATIENT }).Count);
			Assert.AreEqual("GET /procedurelogs?PatNum="+PATIENT,string.Join("\n",_kit.TakeRequests()));
			Assert.AreEqual(0,Procedures.GetCompletedForDateRange(new DateTime(2026,11,6),new DateTime(2026,11,2)).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void NotesOfAProcedure() {
			long procNum=AddProcedure("2026-11-02");
			AddNote(procNum,"10:00","second",signature:"sig");
			AddNote(procNum,"09:00","first");
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { "second","first" },ProcNotes.GetProcNotesForProc(procNum).Select(x => x.Note).ToList());
			Assert.AreEqual("second",ProcNotes.GetNewestForProc(procNum).Note);
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			Assert.IsNull(ProcNotes.GetNewestForProc(0));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
		#endregion Procedures

		#region Claim procedures
		[TestMethod]
		public void ClaimProcedures_OfAPatient_OfProcedures_AndOfClaims() {
			long Add(long procNum,long claimNum,int lineNumber,string status) => _kit.Add<ClaimProc>(new JsonObject { ["PatNum"]=PATIENT,["ProcNum"]=procNum,["ClaimNum"]=ToKey(claimNum),["LineNumber"]=lineNumber,
				["Status"]=status });
			long second=Add(41,51,2,"Received");
			long first=Add(42,51,1,"NotReceived");
			long estimate=Add(42,0,0,"Estimate");
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { estimate,first,second },ClaimProcs.Refresh(PATIENT).Select(x => x.ClaimProcNum).ToList(),"by the claim's lines");
			CollectionAssert.AreEqual(new[] { first,estimate },ClaimProcs.GetForProcs(new List<long> { 42 }).Select(x => x.ClaimProcNum).ToList());
			CollectionAssert.AreEqual(new[] { second,first },ClaimProcs.RefreshForClaims(new List<long> { 51,51 }).Select(x => x.ClaimProcNum).ToList());
			Assert.AreEqual(3,_kit.TakeRequests().Count);
			Assert.AreEqual(0,ClaimProcs.RefreshForProcs(new List<long>()).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>What else was written off of a row's procedure on its claim (By Procedure, the payments typed into Edit Claim): received and supplemental rows alone, without those that are typed on; the
		///claim's rows are read once for all rows, and not at all when nothing is written off.</summary>
		[TestMethod]
		public void WriteOffsOfAClaim_AreReadOnce() {
			long Add(long procNum,string status,double writeOff) => _kit.Add<ClaimProc>(new JsonObject { ["PatNum"]=PATIENT,["ProcNum"]=procNum,["ClaimNum"]=51,["Status"]=status,["WriteOff"]=writeOff });
			Add(41,"Received",10.1);
			Add(41,"Supplemental",0.2);
			Add(41,"NotReceived",50);
			Add(42,"Received",7);
			long typed=Add(41,"Supplemental",-3);
			long typedOther=Add(42,"Supplemental",-1);
			_kit.TakeRequests();
			ClaimProc MakeRow(long claimProcNum,long procNum) => new ClaimProc { ClaimProcNum=claimProcNum,ClaimNum=51,ProcNum=procNum,Status=ClaimProcStatus.Supplemental,Remarks="" };
			ClaimProc[] arrayClaimProcs={ MakeRow(typed,41),MakeRow(typedOther,42) };
			Assert.AreEqual(10.3,ClaimProcs.GetClaimWriteOffTotal(51,41,arrayClaimProcs.ToList()));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			string GetError(string writeOff,string writeOffOther) => ClaimPayEntry.GetRowsError(arrayClaimProcs,new[] { writeOff,writeOffOther }
				.Zip(arrayClaimProcs,(x,y) => { ClaimPayEntryRow row=ClaimPayEntryRow.FromClaimProc(y,isPayTrackingShown:false);row.WriteOff=x;return row; }).ToArray());
			Assert.AreEqual("",GetError("-10.3","-7"));
			Assert.AreEqual("GET /claimprocs?ClaimNums=51",string.Join("\n",_kit.TakeRequests()));
			StringAssert.Contains(GetError("-10.4","0"),"1 ");
			StringAssert.Contains(GetError("0","-7.5"),"2 ");
			_kit.TakeRequests();
			Assert.AreEqual("",GetError("",""));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>For Attach Images of a secondary claim: the primary's payments with scans, and how many other patients each one pays.</summary>
		[TestMethod]
		public void ThePrimarysPayments_WithTheirScans() {
			long Add(string claimType,long patNum) => _kit.Add<Claim>(new JsonObject { ["PatNum"]=patNum,["ClaimType"]=claimType,["ClaimStatus"]="R" });
			long primary=Add("P",PATIENT);
			long secondary=Add("S",PATIENT);
			long ofAnother=Add("P",22);
			long payment=_kit.Add<ClaimPayment>(new JsonObject { ["CarrierName"]="Synthetic Dental",["CheckNum"]="1001" });
			long paymentNoScan=_kit.Add<ClaimPayment>(new JsonObject { ["CarrierName"]="Synthetic Dental" });
			_kit.Add<EobAttach>(new JsonObject { ["ClaimPaymentNum"]=payment,["FileName"]="synthetic.jpg" });
			void AddRow(long claimNum,long patNum,long procNum,long claimPaymentNum) => _kit.Add<ClaimProc>(new JsonObject { ["PatNum"]=patNum,["ProcNum"]=procNum,["ClaimNum"]=claimNum,["ClaimPaymentNum"]=ToKey(claimPaymentNum),
				["Status"]="Received" });
			AddRow(primary,PATIENT,41,payment);
			AddRow(primary,PATIENT,42,paymentNoScan);
			AddRow(secondary,PATIENT,41,0);
			AddRow(ofAnother,22,43,payment);
			PrimaryEobPayment primaryEobPayment=PrimaryEobs.GetPayments(new Claim { ClaimNum=secondary,ClaimType="S",PatNum=PATIENT }).Single();
			Assert.AreEqual((payment,"1001",1,1),(primaryEobPayment.ClaimPayment.ClaimPaymentNum,primaryEobPayment.ClaimPayment.CheckNum,primaryEobPayment.ListEobAttaches.Count,primaryEobPayment.CountOtherPatients));
		}

		[TestMethod]
		public void Claims_ByNumber_AndOfAPatient() {
			long Add(string? dateService) => _kit.Add<Claim>(new JsonObject { ["PatNum"]=PATIENT,["DateService"]=dateService });
			long late=Add("2026-11-20");
			long early=Add("2026-11-02");
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { late,early },Claims.GetClaimsFromClaimNums(new List<long> { early,late,0 }).Select(x => x.ClaimNum).ToList());
			CollectionAssert.AreEqual(new[] { early,late },Claims.Refresh(PATIENT).Select(x => x.ClaimNum).ToList());
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			Assert.AreEqual(0,Claims.GetClaimsFromClaimNums(new List<long> { 0 }).Count+Claims.Refresh(0).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
		#endregion Claim procedures

		#region Appointments
		///<summary>A patient's by their times; one on the unscheduled list that never had a time is not among them.</summary>
		[TestMethod]
		public void Appointments_One_AndAPatients() {
			long Add(string? dateTime,string status) => _kit.Add<Appointment>(new JsonObject { ["PatNum"]=PATIENT,["AptDateTime"]=dateTime,["AptStatus"]=status });
			long late=Add("2026-12-20T09:00:00-08:00","Scheduled");
			long early=Add("2026-12-02T09:00:00-08:00","Complete");
			long planned=Add(null,"Planned");
			Add(null,"UnschedList");
			_kit.TakeRequests();
			Assert.AreEqual(PATIENT,Appointments.GetOneApt(late).PatNum);
			CollectionAssert.AreEqual(new[] { planned,early,late },Appointments.GetForPat(PATIENT).Select(x => x.AptNum).ToList());
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			Assert.IsNull(Appointments.GetOneApt(999999));
			_kit.TakeRequests();
			Assert.IsNull(Appointments.GetOneApt(0));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			using(AppointmentCalls.KeepDirect()) {
				Assert.IsFalse(AppointmentCalls.IsPlainReadOn());
			}
		}

		///<summary>The next ones, today's, the unscheduled ones and those of procedures, each in one question.</summary>
		[TestMethod]
		public void Appointments_OfSomeKind() {
			DateTime dateTimeNow=DateTime.Now;
			long Add(DateTime? dateTime,string status,long nextAptNum=0) => _kit.Add<Appointment>(new JsonObject { ["PatNum"]=PATIENT,["AptStatus"]=status,["NextAptNum"]=ToKey(nextAptNum),
				["AptDateTime"]=dateTime==null ? null : new DateTimeOffset(dateTime.Value).ToString("yyyy-MM-ddTHH:mm:sszzz",System.Globalization.CultureInfo.InvariantCulture) });
			long past=Add(dateTimeNow.AddDays(-3),"Scheduled");
			long next=Add(dateTimeNow.AddDays(3),"Scheduled");
			long today=Add(dateTimeNow.Date.AddHours(1),"Complete");
			long unscheduled=Add(dateTimeNow.AddDays(-9),"UnschedList");
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { next },Appointments.GetFutureSchedApts(PATIENT).Select(x => x.AptNum).ToList());
			CollectionAssert.AreEqual(new[] { today },Appointments.GetTodaysApptsForPat(PATIENT).Select(x => x.AptNum).ToList());
			CollectionAssert.AreEqual(new[] { unscheduled },Appointments.GetUnschedApptsForPat(PATIENT).Select(x => x.AptNum).ToList());
			CollectionAssert.AreEqual(new[] { past,next },Appointments.GetAppointmentsForProcs(new List<Procedure> { new Procedure { AptNum=next,PlannedAptNum=past },new Procedure() }).Select(x => x.AptNum).ToList());
			CollectionAssert.AreEqual(new[] { unscheduled,past,today,next },Appointments.GetPatientData(PATIENT).Select(x => x.AptNum).ToList());
			CollectionAssert.AreEqual(new[] { unscheduled,past,today,next },Appointments.GetAppointmentsForPat(PATIENT).Select(x => x.AptNum).ToList());
			Assert.AreEqual(6,_kit.TakeRequests().Count);
		}

		///<summary>One that is broken, unscheduled or still to come; a planned one only while it is not on the schedule.</summary>
		[TestMethod]
		public void OutstandingAppointments() {
			long Add(string status,string dateTime,long nextAptNum=0) => _kit.Add<Appointment>(new JsonObject { ["PatNum"]=PATIENT,["AptStatus"]=status,["AptDateTime"]=dateTime,["NextAptNum"]=ToKey(nextAptNum) });
			Add("Complete","2026-01-05T09:00:00-08:00");
			Add("Scheduled","2026-01-06T09:00:00-08:00");
			Assert.IsFalse(Appointments.HasOutstandingAppts(PATIENT));
			long planned=_kit.Add<Appointment>(new JsonObject { ["PatNum"]=PATIENT,["AptStatus"]="Planned" });
			Assert.IsTrue(Appointments.HasOutstandingAppts(PATIENT));
			Assert.IsFalse(Appointments.HasOutstandingAppts(PATIENT,excludePlannedAppts:true));
			Add("Complete","2026-01-07T09:00:00-08:00",planned);
			Assert.IsFalse(Appointments.HasOutstandingAppts(PATIENT));
			Add("Broken","2026-01-08T09:00:00-08:00");
			Assert.IsTrue(Appointments.HasOutstandingAppts(PATIENT,excludePlannedAppts:true));
		}
		#endregion Appointments
	}
}
