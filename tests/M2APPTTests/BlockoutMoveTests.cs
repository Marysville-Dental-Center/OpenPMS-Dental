// FB-2b-1 (docs/specs/fb2-blockouts-and-mounts.md, sections 3 and 8): BlockoutMove's plan of a dragged blockout, its zones and its texts,
// without a database or a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2APPTTests {
	[TestClass]
	public class BlockoutMoveTests {
		private static readonly DateTime _date=new DateTime(2032,5,4);

		private static Schedule Blockout(int startMinutes,int stopMinutes,params long[] arrayOpNums) {
			return new Schedule { ScheduleNum=7,SchedDate=_date,StartTime=TimeSpan.FromMinutes(startMinutes),StopTime=TimeSpan.FromMinutes(stopMinutes),
				SchedType=ScheduleType.Blockout,BlockoutType=11,Ops=arrayOpNums.ToList(),DateTStamp=new DateTime(2032,5,1,8,0,0) };
		}

		private static BlockoutMovePlan Move(Schedule schedule,long opGrabbed,TimeSpan time,long opNew,double minPerIncr=10,DateTime? date=null,
			Func<long,long>? getClinicNum=null)
		{
			return BlockoutMove.Plan(schedule,opGrabbed,date??_date,time,opNew,BlockoutDragKind.Move,minPerIncr,getClinicNum??(x => 0));
		}

		[TestMethod]
		public void Snap_RoundsToTheNearestIncrement() {
			Assert.AreEqual(TimeSpan.FromMinutes(9*60+5),BlockoutMove.Snap(TimeSpan.FromMinutes(9*60+6),5));
			Assert.AreEqual(TimeSpan.FromMinutes(9*60+10),BlockoutMove.Snap(TimeSpan.FromMinutes(9*60+8),5));
			Assert.AreEqual(TimeSpan.FromMinutes(9*60+10),BlockoutMove.Snap(TimeSpan.FromMinutes(9*60+14),10));
			Assert.AreEqual(TimeSpan.FromMinutes(9*60+20),BlockoutMove.Snap(TimeSpan.FromMinutes(9*60+16),10));
			Assert.AreEqual(TimeSpan.FromMinutes(9*60+15),BlockoutMove.Snap(TimeSpan.FromMinutes(9*60+22),15));
			Assert.AreEqual(TimeSpan.FromMinutes(9*60+30),BlockoutMove.Snap(TimeSpan.FromMinutes(9*60+23),15));
		}

		[TestMethod]
		public void Move_KeepsTheLength_SnapsTheStart() {
			Schedule schedule=Blockout(12*60,13*60,1);
			BlockoutMovePlan plan=Move(schedule,1,TimeSpan.FromMinutes(14*60+27),1,15);
			Assert.IsNull(plan.Refusal);
			Assert.AreEqual(TimeSpan.FromMinutes(14*60+30),plan.ScheduleNew!.StartTime);
			Assert.AreEqual(TimeSpan.FromMinutes(15*60+30),plan.ScheduleNew.StopTime);
			Assert.AreEqual(12*60,(int)schedule.StartTime.TotalMinutes,"the drawn row is not changed");
		}

		[TestMethod]
		public void Move_ToTheSamePlace_IsUnchanged() {
			BlockoutMovePlan plan=Move(Blockout(12*60,13*60,1),1,TimeSpan.FromMinutes(12*60+3),1,10);
			Assert.IsTrue(plan.IsUnchanged);
			Assert.IsNull(plan.ScheduleNew);
			Assert.IsNull(plan.Refusal);
		}

		[TestMethod]
		public void Move_PastMidnight_Refused() {
			Assert.AreEqual(BlockoutMove.TEXT_PAST_MIDNIGHT,Move(Blockout(22*60,23*60,1),1,TimeSpan.FromMinutes(23*60+10),1).Refusal);
			Assert.AreEqual(BlockoutMove.TEXT_PAST_MIDNIGHT,Move(Blockout(22*60,24*60-10,1),1,TimeSpan.FromMinutes(22*60+10),1).Refusal,
				"ending at midnight is refused, as Paste refuses it");
			Assert.AreEqual(BlockoutMove.TEXT_PAST_MIDNIGHT,Move(Blockout(0,60,1),1,TimeSpan.FromMinutes(-20),1).Refusal,"before midnight");
		}

		[TestMethod]
		public void Move_WeekView_ChangesTheDay() {
			BlockoutMovePlan plan=Move(Blockout(12*60,13*60,1),1,TimeSpan.FromMinutes(12*60),1,date:_date.AddDays(2).AddHours(5));
			Assert.AreEqual(_date.AddDays(2),plan.ScheduleNew!.SchedDate,"the date only");
			Assert.AreEqual(TimeSpan.FromHours(12),plan.ScheduleNew.StartTime);
		}

		[TestMethod]
		public void Move_SeveralOperatories_TimeForAll_OnlyTheGrabbedOperatoryMoves() {
			Schedule schedule=Blockout(12*60,13*60,1,2,3);
			BlockoutMovePlan plan=Move(schedule,2,TimeSpan.FromMinutes(13*60),5);
			CollectionAssert.AreEqual(new List<long> { 1,5,3 },plan.ScheduleNew!.Ops);
			Assert.AreEqual(TimeSpan.FromHours(13),plan.ScheduleNew.StartTime);
			Assert.AreEqual(BlockoutMove.TEXT_OP_COVERED,Move(schedule,2,TimeSpan.FromMinutes(13*60),3).Refusal,"already covers the target");
			Assert.AreEqual(BlockoutMove.TEXT_OTHER_CLINIC,Move(schedule,2,TimeSpan.FromMinutes(13*60),9,getClinicNum:x => x==9 ? 4 : 1).Refusal);
		}

		[TestMethod]
		public void Resize_ChangesTheStop_NeverBelowOneIncrement() {
			Schedule schedule=Blockout(12*60,13*60,1);
			BlockoutMovePlan plan=BlockoutMove.Plan(schedule,1,_date,TimeSpan.FromMinutes(13*60+44),1,BlockoutDragKind.Resize,15,x => 0);
			Assert.AreEqual(TimeSpan.FromHours(12),plan.ScheduleNew!.StartTime);
			Assert.AreEqual(TimeSpan.FromMinutes(13*60+45),plan.ScheduleNew.StopTime);
			plan=BlockoutMove.Plan(schedule,1,_date,TimeSpan.FromMinutes(11*60),1,BlockoutDragKind.Resize,15,x => 0);
			Assert.AreEqual(TimeSpan.FromMinutes(12*60+15),plan.ScheduleNew!.StopTime,"one increment");
			plan=BlockoutMove.Plan(schedule,1,_date.AddDays(1),TimeSpan.FromMinutes(14*60),7,BlockoutDragKind.Resize,15,x => 0);
			Assert.AreEqual(_date,plan.ScheduleNew!.SchedDate,"a resize keeps the day");
			CollectionAssert.AreEqual(new List<long> { 1 },plan.ScheduleNew.Ops,"and the operatories");
			Assert.AreEqual(BlockoutMove.TEXT_PAST_MIDNIGHT,
				BlockoutMove.Plan(schedule,1,_date,TimeSpan.FromMinutes(24*60+5),1,BlockoutDragKind.Resize,10,x => 0).Refusal);
		}

		[TestMethod]
		public void CheckFresh_RefusesAnyChangeOrDeletion() {
			Schedule schedule=Blockout(12*60,13*60,1,2);
			Assert.IsNull(BlockoutMove.CheckFresh(schedule,schedule.Copy()));
			Schedule scheduleOpsReordered=schedule.Copy();
			scheduleOpsReordered.Ops=new List<long> { 2,1 };
			Assert.IsNull(BlockoutMove.CheckFresh(schedule,scheduleOpsReordered),"the order of operatories does not matter");
			Assert.AreEqual(BlockoutMove.TEXT_CHANGED,BlockoutMove.CheckFresh(schedule,null),"deleted");
			Schedule scheduleChanged=schedule.Copy();
			scheduleChanged.DateTStamp=scheduleChanged.DateTStamp.AddSeconds(1);
			Assert.AreEqual(BlockoutMove.TEXT_CHANGED,BlockoutMove.CheckFresh(schedule,scheduleChanged),"stamp");
			scheduleChanged=schedule.Copy();
			scheduleChanged.BlockoutType=12;
			Assert.AreEqual(BlockoutMove.TEXT_CHANGED,BlockoutMove.CheckFresh(schedule,scheduleChanged),"type");
			scheduleChanged=schedule.Copy();
			scheduleChanged.Ops.Add(3);
			Assert.AreEqual(BlockoutMove.TEXT_CHANGED,BlockoutMove.CheckFresh(schedule,scheduleChanged),"operatories");
		}

		[TestMethod]
		public void Zones_LabelBand_Body_BottomEdge() {
			RectangleF rectangle=new RectangleF(100,200,80,96);//an hour at 8 rows of 12
			Assert.AreEqual(BlockoutZone.None,BlockoutMove.GetZone(rectangle,new PointF(99,210),24,8));
			Assert.AreEqual(BlockoutZone.Label,BlockoutMove.GetZone(rectangle,new PointF(120,200),24,8));
			Assert.AreEqual(BlockoutZone.Label,BlockoutMove.GetZone(rectangle,new PointF(120,223.5f),24,8));
			Assert.AreEqual(BlockoutZone.Body,BlockoutMove.GetZone(rectangle,new PointF(120,224),24,8));
			Assert.AreEqual(BlockoutZone.Body,BlockoutMove.GetZone(rectangle,new PointF(120,288),24,8));
			Assert.AreEqual(BlockoutZone.Bottom,BlockoutMove.GetZone(rectangle,new PointF(120,289),24,8));
			Assert.AreEqual(BlockoutZone.Bottom,BlockoutMove.GetZone(new RectangleF(100,200,80,20),new PointF(120,215),24,6),
				"a short blockout: the bottom edge wins over the label band");
		}

		[TestMethod]
		public void BottomBand_AsForAppointments_ScaledWithTheScreen() {
			Assert.AreEqual(4f,BlockoutMove.GetHeightBottomBand(12,1));
			Assert.AreEqual(6f,BlockoutMove.GetHeightBottomBand(20,1));
			Assert.AreEqual(8f,BlockoutMove.GetHeightBottomBand(96,1));
			Assert.AreEqual(12f,BlockoutMove.GetHeightBottomBand(96,1.5f));
			Assert.AreEqual(6f,BlockoutMove.GetHeightBottomBand(20,1.5f),"20 pixels at 150% is a short blockout");
		}

		private static Appointment Appt(int minutes,long op,int length=30,ApptStatus status=ApptStatus.Scheduled,long appointmentTypeNum=0) {
			return new Appointment { AptNum=minutes,AptDateTime=_date.AddMinutes(minutes),Op=op,Pattern=new string('X',length/5),AptStatus=status,
				AppointmentTypeNum=appointmentTypeNum };
		}

		[TestMethod]
		public void Appointments_NewlyCoveredAndLeftOutside() {
			Schedule scheduleOld=Blockout(12*60,13*60,1);
			Schedule scheduleNew=Blockout(14*60,15*60,1);
			List<Appointment> listAppointments=new List<Appointment> {
				Appt(12*60,1,appointmentTypeNum:5),//in the old place, a type that belongs in this blockout type
				Appt(12*60+30,1,appointmentTypeNum:6),//in the old place, another type
				Appt(13*60+50,1),//ends inside the new place
				Appt(14*60+30,2),//another operatory
				Appt(14*60+40,1,status:ApptStatus.Broken),//broken: not counted
				Appt(15*60,1),//starts when the new place ends
			};
			CollectionAssert.AreEqual(new List<long> { 13*60+50 },BlockoutMove.GetNewlyCovered(listAppointments,scheduleOld,scheduleNew).Select(x => x.AptNum).ToList());
			Func<long,AppointmentType?> getType=x => x==5 ? new AppointmentType { BlockoutTypes="3, 11" } : new AppointmentType { BlockoutTypes="" };
			CollectionAssert.AreEqual(new List<long> { 12*60 },BlockoutMove.GetLeftOutside(listAppointments,scheduleOld,scheduleNew,getType).Select(x => x.AptNum).ToList());
		}

		[TestMethod]
		public void AppointmentQuestion_CountsAndTimes_NoNames() {
			Assert.IsNull(BlockoutMove.GetAppointmentQuestion(new List<Appointment>(),new List<Appointment>(),x => x));
			string question=BlockoutMove.GetAppointmentQuestion(new List<Appointment> { Appt(14*60+30,1),Appt(14*60,1) },new List<Appointment>(),x => x)!;
			StringAssert.Contains(question,"would cover 2 appointment(s): "+_date.AddHours(14).ToShortTimeString()+", "+_date.AddMinutes(14*60+30).ToShortTimeString());
			StringAssert.EndsWith(question,"Move the blockout anyway?");
			question=BlockoutMove.GetAppointmentQuestion(new List<Appointment>(),new List<Appointment> { Appt(12*60,1) },x => x)!;
			StringAssert.StartsWith(question,"1 appointment(s) of a type that belongs in this blockout would be left outside it");
		}

		[TestMethod]
		public void LogText_NamesBothPlaces() {
			Schedule scheduleOld=Blockout(12*60,13*60,2);
			Schedule scheduleNew=Blockout(12*60+30,13*60+30,3);
			scheduleNew.SchedDate=_date.AddDays(1);
			string text=BlockoutMove.GetLogText(scheduleOld,scheduleNew,BlockoutDragKind.Move,x => "Lunch",x => "OP "+x);
			Assert.AreEqual("Blockout of type Lunch moved from 2032-05-04 12:00-13:00, operatory OP 2, to 2032-05-05 12:30-13:30, operatory OP 3",text);
			StringAssert.Contains(BlockoutMove.GetLogText(scheduleOld,Blockout(12*60,14*60,2,4),BlockoutDragKind.Resize,x => "Lunch",x => "OP "+x),
				"resized from 2032-05-04 12:00-13:00, operatory OP 2, to 2032-05-04 12:00-14:00, operatories OP 2, OP 4");
		}
	}
}
