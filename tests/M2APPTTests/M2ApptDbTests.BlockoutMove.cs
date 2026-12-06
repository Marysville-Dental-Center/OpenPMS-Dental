// FB-2b-1 (docs/specs/fb2-blockouts-and-mounts.md, section 8): BlockoutMove on the scratch database of M2ApptDbTests: the row and its
// operatories updated, the audit entry, a signal for each place, the fresh-data refusal, the overlap read from the database and the
// appointments under a blocking blockout. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2APPTTests {
	public partial class M2ApptDbTests {
		[TestMethod]
		public void BlockoutMove_Apply_UpdatesRowAndOperatories_AuditsBothPlaces() {
			Schedule schedule=AddBlockout(_defNumUnflagged,_opNumA,12);
			Schedule scheduleDrawn=BlockoutMove.GetFromDb(schedule.ScheduleNum)!;
			BlockoutMovePlan plan=BlockoutMove.Plan(scheduleDrawn,_opNumA,_date.AddDays(1),TimeSpan.FromMinutes(12*60+32),_opNumB,BlockoutDragKind.Move,
				10,x => 0);
			Assert.IsNull(BlockoutMove.CheckFresh(scheduleDrawn,BlockoutMove.GetFromDb(schedule.ScheduleNum)));
			BlockoutMove.Apply(plan.ScheduleNew!,scheduleDrawn,BlockoutDragKind.Move);
			Schedule scheduleSaved=BlockoutMove.GetFromDb(schedule.ScheduleNum)!;
			Assert.AreEqual(_date.AddDays(1),scheduleSaved.SchedDate);
			Assert.AreEqual(TimeSpan.FromMinutes(12*60+30),scheduleSaved.StartTime);
			Assert.AreEqual(TimeSpan.FromMinutes(13*60+30),scheduleSaved.StopTime);
			CollectionAssert.AreEqual(new List<long> { _opNumB },scheduleSaved.Ops);
			Assert.AreEqual("Lunch@B",Remaining(_date.AddDays(1)));
			Assert.AreEqual("",Remaining(_date));
			CollectionAssert.AreEqual(new List<int> { (int)EnumPermType.Blockouts },LoggedPermTypes(),"one entry, Blockout Edit");
			string logText=DataCore.GetScalar("SELECT LogText FROM securitylog");
			StringAssert.Contains(logText,"Blockout of type M2Appt Lunch moved from 2032-05-04 12:00-13:00, operatory M2Appt A, to 2032-05-05 12:30-13:30, operatory M2Appt B");
		}

		[TestMethod]
		public void BlockoutMove_Flagged_AuditedUnderBlockoutsFlagged() {
			Schedule schedule=AddBlockout(_defNumNoSched,_opNumA,9);
			Schedule scheduleDrawn=BlockoutMove.GetFromDb(schedule.ScheduleNum)!;
			BlockoutMovePlan plan=BlockoutMove.Plan(scheduleDrawn,_opNumA,_date,TimeSpan.FromMinutes(10*60+30),_opNumA,BlockoutDragKind.Resize,10,x => 0);
			BlockoutMove.Apply(plan.ScheduleNew!,scheduleDrawn,BlockoutDragKind.Resize);
			Assert.AreEqual(TimeSpan.FromMinutes(10*60+30),BlockoutMove.GetFromDb(schedule.ScheduleNum)!.StopTime);
			CollectionAssert.AreEqual(new List<int> { (int)EnumPermType.BlockoutsFlagged },LoggedPermTypes());
			StringAssert.Contains(DataCore.GetScalar("SELECT LogText FROM securitylog")," resized from ");
		}

		[TestMethod]
		public void BlockoutMove_Today_SignalsTheOldAndTheNewOperatory() {
			DataCore.NonQ("DELETE scheduleop FROM scheduleop INNER JOIN schedule ON schedule.ScheduleNum=scheduleop.ScheduleNum WHERE schedule.SchedDate="
				+POut.Date(DateTime.Today));
			DataCore.NonQ("DELETE FROM schedule WHERE SchedDate="+POut.Date(DateTime.Today));
			DataCore.NonQ("DELETE FROM signalod");
			Schedule schedule=AddBlockout(_defNumUnflagged,_opNumA,6,DateTime.Today);
			Schedule scheduleDrawn=BlockoutMove.GetFromDb(schedule.ScheduleNum)!;
			BlockoutMovePlan plan=BlockoutMove.Plan(scheduleDrawn,_opNumA,DateTime.Today,TimeSpan.FromHours(6),_opNumB,BlockoutDragKind.Move,10,x => 0);
			try {
				BlockoutMove.Apply(plan.ScheduleNew!,scheduleDrawn,BlockoutDragKind.Move);
				List<long> listFKeys=DataCore.GetTable("SELECT FKey FROM signalod WHERE IType="+POut.Int((int)InvalidType.Schedules)+" AND FKeyType='"
					+POut.String(KeyType.Operatory.ToString())+"'").Select().Select(x => PIn.Long(x[0].ToString())).ToList();
				CollectionAssert.IsSubsetOf(new List<long> { _opNumA,_opNumB },listFKeys,"workstations showing either operatory refresh");
			}
			finally {
				Schedules.Delete(BlockoutMove.GetFromDb(schedule.ScheduleNum)!);
			}
		}

		[TestMethod]
		public void BlockoutMove_ChangedOnAnotherComputer_Refused() {
			Schedule schedule=AddBlockout(_defNumUnflagged,_opNumA,12);
			Schedule scheduleDrawn=BlockoutMove.GetFromDb(schedule.ScheduleNum)!;
			DataCore.NonQ("UPDATE schedule SET DateTStamp=DateTStamp+INTERVAL 1 SECOND WHERE ScheduleNum="+POut.Long(schedule.ScheduleNum));
			Assert.AreEqual(BlockoutMove.TEXT_CHANGED,BlockoutMove.CheckFresh(scheduleDrawn,BlockoutMove.GetFromDb(schedule.ScheduleNum)));
			DataCore.NonQ("DELETE FROM schedule WHERE ScheduleNum="+POut.Long(schedule.ScheduleNum));
			Assert.IsNull(BlockoutMove.GetFromDb(schedule.ScheduleNum));
			Assert.AreEqual(BlockoutMove.TEXT_CHANGED,BlockoutMove.CheckFresh(scheduleDrawn,null));
		}

		[TestMethod]
		public void BlockoutMove_OverlapReadFromTheDatabase() {
			Schedule schedule=AddBlockout(_defNumUnflagged,_opNumA,12);
			AddBlockout(_defNumUnflagged,_opNumB,14);
			Schedule scheduleDrawn=BlockoutMove.GetFromDb(schedule.ScheduleNum)!;
			BlockoutMovePlan plan=BlockoutMove.Plan(scheduleDrawn,_opNumA,_date,TimeSpan.FromMinutes(14*60+30),_opNumB,BlockoutDragKind.Move,10,x => 0);
			Assert.IsTrue(Schedules.Overlaps(plan.ScheduleNew!,out List<Schedule> listOverlap));
			Assert.AreEqual(1,listOverlap.Count);
			plan=BlockoutMove.Plan(scheduleDrawn,_opNumA,_date,TimeSpan.FromMinutes(14*60+30),_opNumA,BlockoutDragKind.Move,10,x => 0);
			Assert.IsFalse(Schedules.Overlaps(plan.ScheduleNew!),"the other one is in another operatory");
		}

		[TestMethod]
		public void BlockoutMove_BlockingBlockoutOverAppointments_AsksWithTimesOnly() {
			DataCore.NonQ("DELETE FROM appointment WHERE AptDateTime>="+POut.Date(_date));
			Schedule schedule=AddBlockout(_defNumNoSched,_opNumA,8);
			OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(new Appointment { PatNum=1,AptDateTime=_date.AddHours(10),Op=_opNumA,Pattern="XXXXXX",
				AptStatus=ApptStatus.Scheduled,ProcDescript="" });
			Schedule scheduleDrawn=BlockoutMove.GetFromDb(schedule.ScheduleNum)!;
			BlockoutMovePlan plan=BlockoutMove.Plan(scheduleDrawn,_opNumA,_date,TimeSpan.FromHours(10),_opNumA,BlockoutDragKind.Move,10,x => 0);
			string? question=BlockoutMove.GetAppointmentQuestion(scheduleDrawn,plan.ScheduleNew!,x => x);
			Assert.IsNotNull(question);
			StringAssert.Contains(question,"would cover 1 appointment(s): "+_date.AddHours(10).ToShortTimeString());
			plan=BlockoutMove.Plan(scheduleDrawn,_opNumA,_date,TimeSpan.FromHours(12),_opNumA,BlockoutDragKind.Move,10,x => 0);
			Assert.IsNull(BlockoutMove.GetAppointmentQuestion(scheduleDrawn,plan.ScheduleNew!,x => x),"not over it");
			Schedule scheduleLunch=AddBlockout(_defNumUnflagged,_opNumB,10);
			Schedule scheduleLunchDrawn=BlockoutMove.GetFromDb(scheduleLunch.ScheduleNum)!;
			plan=BlockoutMove.Plan(scheduleLunchDrawn,_opNumB,_date,TimeSpan.FromHours(10),_opNumA,BlockoutDragKind.Move,10,x => 0);
			Assert.IsNull(BlockoutMove.GetAppointmentQuestion(scheduleLunchDrawn,plan.ScheduleNew!,x => x),"an ordinary blockout over an appointment asks nothing");
		}
	}
}
