// BUGS-APPTS (docs/port-notes/BUGS-APPTS.md): the appointment bugs of docs/specs/api-appointments.md, section 9, on the scratch database of
// M2ApptDbTests: prepayments of a missed appointment, blockouts pasted or replaced, planned appointments, combined operatories, the appointment
// type automation and the appointment view maintenance check. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using HL7=OpenPmsDentalBusiness.HL7;

namespace M2APPTTests {
	public partial class M2ApptDbTests {
		#region Rows
		private static int _countRows;

		private static long AddProv(string abbr,bool isHidden=false) {
			long provNum=Providers.Insert(new Provider { Abbr=abbr+(++_countRows),LName="Example",FName=abbr,IsHidden=isHidden });
			Cache.Refresh(InvalidType.Providers);
			return provNum;
		}

		private static Patient AddPatient(long secProv=0) {
			Patient patient=new Patient { LName="Example"+(++_countRows),FName="Pat",PatStatus=PatientStatus.Patient,PriProv=AddProv("P"),SecProv=secProv };
			Patients.Insert(patient,false);
			patient.Guarantor=patient.PatNum;
			DataCore.NonQ("UPDATE patient SET Guarantor=PatNum WHERE PatNum="+POut.Long(patient.PatNum));
			return patient;
		}

		private static Appointment AddAppt(Patient patient,ApptStatus aptStatus,DateTime dateTime,long opNum=0,long nextAptNum=0) {
			Appointment appointment=new Appointment { PatNum=patient.PatNum,ProvNum=patient.PriProv,AptStatus=aptStatus,AptDateTime=dateTime,Op=opNum,
				Pattern="/XX/",NextAptNum=nextAptNum,Note="",ProcDescript="",ProcsColored="" };
			Appointments.Insert(appointment);
			return appointment;
		}

		private static Procedure AddProc(Patient patient,string procCode,ProcStat procStat=ProcStat.TP,long aptNum=0,long plannedAptNum=0) {
			Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=ProcedureCodes.GetCodeNum(procCode),ProcStatus=procStat,ProcFee=100,
				ProvNum=patient.PriProv,ProcDate=DateTime.Today,DateTP=DateTime.Today,AptNum=aptNum,PlannedAptNum=plannedAptNum };
			Procedures.Insert(procedure);
			return procedure;
		}
		#endregion Rows

		#region 23: a missed appointment's prepayments
		private static long _defNumTpUnearned;
		private static long _defNumUnearned;

		private static void AddPrepayment(Patient patient,Procedure procedure,double amt,long payPlanChargeNum=0,long? unearnedType=null) {
			if(_defNumTpUnearned==0) {
				_defNumTpUnearned=Defs.Insert(new Def { Category=DefCat.PaySplitUnearnedType,ItemName="M2Appt TP prepayment",ItemValue="X",ItemColor=Color.White });
				_defNumUnearned=Defs.Insert(new Def { Category=DefCat.PaySplitUnearnedType,ItemName="M2Appt Unallocated",ItemValue="",ItemColor=Color.White });
				Cache.Refresh(InvalidType.Defs);
				Prefs.UpdateLong(PrefName.PrepaymentUnearnedType,_defNumUnearned);
			}
			Payment payment=new Payment { PatNum=patient.PatNum,PayAmt=amt,PayDate=DateTime.Today.AddDays(-1),PayNote="" };
			Payments.Insert(payment);
			PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,SplitAmt=amt,ProcNum=procedure.ProcNum,ProvNum=patient.PriProv,
				DatePay=payment.PayDate,UnearnedType=unearnedType??_defNumTpUnearned,PayPlanChargeNum=payPlanChargeNum });
		}

		private static string Sum(string where) {
			return PIn.Double(DataCore.GetScalar("SELECT IFNULL(SUM(SplitAmt),0) FROM paysplit WHERE "+where)).ToString("0.##",CultureInfo.InvariantCulture);
		}

		///<summary>Breaks as missed with the amount staff saved, then where the patient's money is: on the missed procedure, on other procedures,
		///unallocated; what is left as treatment plan prepayment on no procedure (0 unless some was moved twice); and the total.</summary>
		private static string MissAndGetMoney(Patient patient,Appointment appointment,double amtBroken) {
			Procedure procedureBroken=AddProc(patient,"D0120",ProcStat.C);
			List<Procedure> listProcedures=Procedures.GetProcsForSingle(appointment.AptNum,false);
			BrokenApptPrepayments.Transfer(listProcedures,BrokenApptPrepayments.GetForProcs(listProcedures),procedureBroken,amtBroken);
			string patNum="PatNum="+POut.Long(patient.PatNum);
			return "missed "+Sum("ProcNum="+POut.Long(procedureBroken.ProcNum))
				+", others "+Sum(patNum+" AND ProcNum!=0 AND ProcNum!="+POut.Long(procedureBroken.ProcNum))
				+", unallocated "+Sum(patNum+" AND ProcNum=0 AND UnearnedType="+POut.Long(_defNumUnearned))
				+", stray "+Sum(patNum+" AND ProcNum=0 AND UnearnedType!="+POut.Long(_defNumUnearned))
				+", total "+Sum(patNum);
		}

		[TestMethod]
		public void MissedAppt_OnePrepayment_FeeSmallerEqualAndLarger() {
			foreach((double amtBroken,string expected) in new[] {
				(30d,"missed 30, others 0, unallocated 20, stray 0, total 50"),
				(50d,"missed 50, others 0, unallocated 0, stray 0, total 50"),
				(80d,"missed 50, others 0, unallocated 0, stray 0, total 50"),
				(0d,"missed 0, others 50, unallocated 0, stray 0, total 50") })
			{
				Patient patient=AddPatient();
				Appointment appointment=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(9));
				AddPrepayment(patient,AddProc(patient,"D1110",aptNum:appointment.AptNum),50);
				Assert.AreEqual(expected,MissAndGetMoney(patient,appointment,amtBroken),"fee "+amtBroken);
			}
		}

		[TestMethod]
		public void MissedAppt_SeveralPrepaymentsOfOneProcedure_NothingMovedTwice() {
			foreach((double amtBroken,string expected) in new[] {
				(100d,"missed 100, others 0, unallocated 0, stray 0, total 100"),
				(75d,"missed 75, others 0, unallocated 25, stray 0, total 100"),
				(50d,"missed 50, others 40, unallocated 10, stray 0, total 100"),
				(150d,"missed 100, others 0, unallocated 0, stray 0, total 100") })
			{
				Patient patient=AddPatient();
				Appointment appointment=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(9));
				Procedure procedure=AddProc(patient,"D1110",aptNum:appointment.AptNum);
				AddPrepayment(patient,procedure,60);
				AddPrepayment(patient,procedure,40);
				Assert.AreEqual(expected,MissAndGetMoney(patient,appointment,amtBroken),"fee "+amtBroken);
			}
		}

		[TestMethod]
		public void MissedAppt_SeveralProcedures_NothingMovedTwice() {
			foreach((double amtBroken,string expected) in new[] {
				(140d,"missed 140, others 0, unallocated 0, stray 0, total 140"),
				(200d,"missed 140, others 0, unallocated 0, stray 0, total 140"),
				(90d,"missed 90, others 40, unallocated 10, stray 0, total 140"),
				(20.5d,"missed 20.5, others 80, unallocated 39.5, stray 0, total 140") })
			{
				Patient patient=AddPatient();
				Appointment appointment=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(9));
				AddPrepayment(patient,AddProc(patient,"D1110",aptNum:appointment.AptNum),60);
				AddPrepayment(patient,AddProc(patient,"D0120",aptNum:appointment.AptNum),40);
				AddPrepayment(patient,AddProc(patient,"D0120",aptNum:appointment.AptNum),40);
				Assert.AreEqual(expected,MissAndGetMoney(patient,appointment,amtBroken),"fee "+amtBroken);
			}
		}

		[TestMethod]
		public void MissedAppt_MissedAgain_UsesOnlyWhatIsLeft() {
			Patient patient=AddPatient();
			Appointment appointment=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(9));
			Procedure procedure=AddProc(patient,"D1110",aptNum:appointment.AptNum);
			AddPrepayment(patient,procedure,60);
			AddPrepayment(patient,procedure,40);
			MissAndGetMoney(patient,appointment,50);
			Assert.AreEqual("missed 40, others 50, unallocated 10, stray 0, total 100",MissAndGetMoney(patient,appointment,50),
				"others: the first missed procedure's 50");
		}

		[TestMethod]
		public void MissedAppt_CompletedProcedurePaymentPlanAndRefund_AreNotPrepayments() {
			Patient patient=AddPatient();
			Appointment appointment=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(9));
			AddPrepayment(patient,AddProc(patient,"D0120",ProcStat.C,aptNum:appointment.AptNum),30,unearnedType:0);
			AddPrepayment(patient,AddProc(patient,"D0120",aptNum:appointment.AptNum),20,payPlanChargeNum:7);
			Procedure procedureRefunded=AddProc(patient,"D0120",aptNum:appointment.AptNum);
			AddPrepayment(patient,procedureRefunded,100);
			AddPrepayment(patient,procedureRefunded,-100);
			AddPrepayment(patient,AddProc(patient,"D1110",aptNum:appointment.AptNum),60);
			List<Procedure> listProcedures=Procedures.GetProcsForSingle(appointment.AptNum,false);
			Assert.AreEqual(60,BrokenApptPrepayments.GetTotal(listProcedures,BrokenApptPrepayments.GetForProcs(listProcedures)),"what the window offers");
			Assert.AreEqual("missed 60, others 50, unallocated 0, stray 0, total 110",MissAndGetMoney(patient,appointment,90));
		}

		private static List<Procedure> Procs(int count) {
			return Enumerable.Range(1,count).Select(x => new Procedure { ProcNum=x,ProcStatus=ProcStat.TP }).ToList();
		}

		///<summary>One split per pair: the procedure and the amount. SplitNum is the position, from 1.</summary>
		private static List<PaySplit> Splits(params (long procNum,double amt)[] arraySplits) {
			return arraySplits.Select((x,i) => new PaySplit { SplitNum=i+1,ProcNum=x.procNum,SplitAmt=x.amt }).ToList();
		}

		///<summary>"split: to the missed procedure / to unearned" of each prepayment used.</summary>
		private static string PlanText(int countProcs,double amtBroken,params (long procNum,double amt)[] arraySplits) {
			return string.Join("; ",BrokenApptPrepayments.Plan(Procs(countProcs),Splits(arraySplits),amtBroken).Select(x =>
				x.PaySplitPrepaid.SplitNum+": "+x.AmtToBroken.ToString(CultureInfo.InvariantCulture)+" / "+x.AmtToUnearned.ToString(CultureInfo.InvariantCulture)));
		}

		[TestMethod]
		public void Prepayments_EachSplitByItself() {
			Assert.AreEqual("1: 30 / 20",PlanText(1,30,(1,50)));
			Assert.AreEqual("1: 50 / 0",PlanText(1,80,(1,50)));
			Assert.AreEqual("1: 60 / 0; 2: 15 / 25",PlanText(1,75,(1,60),(1,40)));
			Assert.AreEqual("1: 60 / 0; 2: 40 / 0",PlanText(1,100,(1,60),(1,40)));
			Assert.AreEqual("1: 50 / 10",PlanText(1,50,(1,60),(1,40)),"the second prepayment is not needed, so it stays on its procedure");
			Assert.AreEqual("1: 60 / 0; 2: 20 / 20",PlanText(2,80,(1,60),(2,40)));
			Assert.AreEqual("",PlanText(1,0,(1,60)));
		}

		[TestMethod]
		public void Prepayments_CentsLeaveNoRemainder() {
			Assert.AreEqual("1: 60.05 / 0; 2: 40.05 / 0",PlanText(1,100.10,(1,60.05),(1,40.05)));
		}

		[TestMethod]
		public void Prepayments_MoneyGivenBackIsNotUsedAgain() {
			Assert.AreEqual("",PlanText(1,50,(1,100),(1,-100)),"a refunded prepayment pays for nothing");
			Assert.AreEqual("1: 60 / 0",PlanText(1,80,(1,100),(1,-40)));
			Assert.AreEqual("2: 30 / 20",PlanText(1,30,(1,100),(1,50),(1,-100)));
			Assert.AreEqual(60,BrokenApptPrepayments.GetTotal(Procs(1),Splits((1,100),(1,-40))));
			BrokenApptPrepaymentUse use=BrokenApptPrepayments.Plan(Procs(1),Splits((1,100),(1,50),(1,-100)),30).Single();
			CollectionAssert.AreEquivalent(new List<long> { 1,3 },use.ListPaySplitsCancelled.Select(x => x.SplitNum).ToList(),"both leave the procedure with it");
		}
		#endregion 23: a missed appointment's prepayments

		#region 12, 13: blockouts
		private static long AddApptView(string description,params ApptViewItem[] arrayApptViewItems) {
			long apptViewNum=ApptViews.Insert(new ApptView { Description=description });
			foreach(ApptViewItem apptViewItem in arrayApptViewItems) {
				apptViewItem.ApptViewNum=apptViewNum;
				ApptViewItems.Insert(apptViewItem);
			}
			Cache.Refresh(InvalidType.Views);
			return apptViewNum;
		}

		[TestMethod]
		public void CopyBlockouts_AnOverlap_PastesNothing() {
			long apptViewNum=AddApptView("M2Appt blockouts",new ApptViewItem { OpNum=_opNumA },new ApptViewItem { OpNum=_opNumB });
			AddBlockout(_defNumUnflagged,_opNumA,9);
			AddBlockout(_defNumUnflagged,_opNumA,11);
			AddBlockout(_defNumUnflagged,_opNumB,13);
			DateTime dateTo=_date.AddDays(1);
			AddBlockout(_defNumNoSched,_opNumB,13,dateTo);
			string error=Schedules.CopyBlockouts(apptViewNum,false,true,false,_date,_date,dateTo,dateTo,1);
			StringAssert.StartsWith(error,"A blockout overlaps with an existing blockout. Could not paste the blockout on");
			Assert.AreEqual("NS@B",Remaining(dateTo),"only the one that was there");
			Assert.AreEqual(0,LoggedPermTypes().Count);
			DateTime dateFree=_date.AddDays(2);
			Assert.AreEqual("",Schedules.CopyBlockouts(apptViewNum,false,true,false,_date,_date,dateFree,dateFree,1));
			Assert.AreEqual("Lunch@A,Lunch@A,Lunch@B",Remaining(dateFree));
		}

		[TestMethod]
		public void SaveBlockout_InvalidTimes_DeletesNothing() {
			Schedule scheduleThere=AddBlockout(_defNumUnflagged,_opNumA,9);
			Schedule schedule=AddBlockout(_defNumNoSched,_opNumA,12);
			schedule.StartTime=TimeSpan.FromHours(10);
			schedule.StopTime=TimeSpan.FromHours(9);
			Exception? exception=null;
			try {
				Schedules.SaveBlockout(schedule,new List<Schedule> { scheduleThere });
			}
			catch(Exception ex) {
				exception=ex;
			}
			Assert.AreEqual("Stop time must be later than start time.",exception?.Message);
			Assert.AreEqual("Lunch@A,NS@A",Remaining(_date));
			Assert.AreEqual(TimeSpan.FromHours(12),BlockoutMove.GetFromDb(schedule.ScheduleNum)!.StartTime,"nor was it saved");
			schedule.StartTime=TimeSpan.FromHours(9);
			schedule.StopTime=TimeSpan.FromHours(10);
			Schedules.SaveBlockout(schedule,new List<Schedule> { scheduleThere });
			Assert.AreEqual("NS@A",Remaining(_date));
			Schedule scheduleNew=new Schedule { SchedDate=_date,StartTime=TimeSpan.FromHours(14),StopTime=TimeSpan.FromHours(15),SchedType=ScheduleType.Blockout,
				BlockoutType=_defNumUnflagged,Note="",Ops=new List<long> { _opNumB } };
			Schedules.SaveBlockout(scheduleNew,new List<Schedule>());
			Assert.AreEqual("Lunch@B,NS@A",Remaining(_date));
		}
		#endregion 12, 13: blockouts

		#region 39: a blockout that is also in operatories the view does not show
		///<summary>A blockout from hour to hour+1 in the operatories.</summary>
		private static Schedule AddBlockoutInOps(int hour,DateTime date,params long[] arrayOpNums) {
			Schedule schedule=new Schedule { SchedDate=date,StartTime=TimeSpan.FromHours(hour),StopTime=TimeSpan.FromHours(hour+1),SchedType=ScheduleType.Blockout,
				BlockoutType=_defNumUnflagged,Note="",Ops=arrayOpNums.ToList() };
			Schedules.Insert(schedule,false,false);
			return schedule;
		}

		///<summary>What the schedule holds for a view with these operatories.</summary>
		private static List<Schedule> GetDrawn(params long[] arrayOpNums) {
			return Schedules.ConvertTableToList(Schedules.GetPeriodSchedule(_date,_date,arrayOpNums.ToList(),false));
		}

		private static void AssertIn(long scheduleNum,DateTime date,int hour,int hourStop,params long[] arrayOpNums) {
			Schedule schedule=BlockoutMove.GetFromDb(scheduleNum)!;
			Assert.AreEqual(date,schedule.SchedDate);
			Assert.AreEqual(TimeSpan.FromHours(hour),schedule.StartTime);
			Assert.AreEqual(TimeSpan.FromHours(hourStop),schedule.StopTime);
			CollectionAssert.AreEquivalent(arrayOpNums,schedule.Ops);
		}

		[TestMethod]
		public void Schedule_ABlockoutComesWithAllItsOperatories_HoursWithThoseShown() {
			Schedule scheduleBoth=AddBlockoutInOps(9,_date,_opNumA,_opNumB);
			AddBlockoutInOps(10,_date,_opNumB);
			Schedule scheduleHours=new Schedule { SchedDate=_date,StartTime=TimeSpan.FromHours(8),StopTime=TimeSpan.FromHours(17),SchedType=ScheduleType.Provider,ProvNum=1,Note="",
				Ops=new List<long> { _opNumA,_opNumB } };
			Schedules.Insert(scheduleHours,false,false);
			List<Schedule> listSchedules=GetDrawn(_opNumA);
			CollectionAssert.AreEqual(new List<long> { scheduleHours.ScheduleNum,scheduleBoth.ScheduleNum },listSchedules.Select(x => x.ScheduleNum).ToList(),
				"not the one that is only in the other operatory");
			CollectionAssert.AreEqual(new List<long> { _opNumA },listSchedules[0].Ops);
			CollectionAssert.AreEquivalent(new List<long> { _opNumA,_opNumB },listSchedules[1].Ops);
		}

		[TestMethod]
		public void BlockoutPartlyOutsideTheView_IsDraggedResizedAndDeletedWhole() {
			long opNumC=Operatories.Insert(new Operatory { OpName="M2Appt C",Abbrev="MAC",ItemOrder=92 });
			Cache.Refresh(InvalidType.Operatories);
			try {
				Schedule schedule=AddBlockoutInOps(9,_date,_opNumA,_opNumB);
				//The view shows A and C. B, not shown, is another clinic's.
				long GetClinicNum(long opNum) => opNum==_opNumB ? 2 : 1;
				void Drop(long opNumTo,DateTime dateTo,int hour,BlockoutDragKind kind) {
					Schedule scheduleDrawn=Schedules.ConvertTableToList(Schedules.GetPeriodSchedule(_date,_date.AddDays(1),new List<long> { _opNumA,opNumC },false)).Single();
					long opNumGrabbed=scheduleDrawn.Ops.First(x => x!=_opNumB);
					BlockoutMovePlan plan=BlockoutMove.Plan(scheduleDrawn,opNumGrabbed,dateTo,TimeSpan.FromHours(hour),opNumTo,kind,10,GetClinicNum);
					Schedule scheduleCurrent=BlockoutMove.GetFromDb(schedule.ScheduleNum)!;
					Assert.IsNull(BlockoutMove.CheckFresh(scheduleDrawn,scheduleCurrent),"nobody changed it");
					BlockoutMove.Apply(plan.ScheduleNew!,scheduleCurrent,kind);
				}
				Drop(_opNumA,_date.AddDays(1),11,BlockoutDragKind.Move);
				AssertIn(schedule.ScheduleNum,_date.AddDays(1),11,12,_opNumA,_opNumB);
				Drop(opNumC,_date,9,BlockoutDragKind.Move);
				AssertIn(schedule.ScheduleNum,_date,9,10,opNumC,_opNumB);
				Drop(opNumC,_date,12,BlockoutDragKind.Resize);
				AssertIn(schedule.ScheduleNum,_date,9,12,opNumC,_opNumB);
				//Delete and Cut: what the schedule holds, whole, and the Audit Trail names both operatories.
				DataCore.NonQ("DELETE FROM securitylog");
				Schedules.DeleteBlockout(GetDrawn(opNumC).Single(),BlockoutAction.Cut);
				Assert.IsNull(BlockoutMove.GetFromDb(schedule.ScheduleNum));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM scheduleop WHERE ScheduleNum="+POut.Long(schedule.ScheduleNum)));
				string logText=DataCore.GetScalar("SELECT LogText FROM securitylog");
				StringAssert.Contains(logText,"cut from");
				StringAssert.Contains(logText,"M2Appt B");
				StringAssert.Contains(logText,"M2Appt C");
			}
			finally {
				DataCore.NonQ("DELETE FROM operatory WHERE OperatoryNum="+POut.Long(opNumC));
				Cache.Refresh(InvalidType.Operatories);
			}
		}

		[TestMethod]
		public void BlockoutPartlyOutsideTheView_CopiedWithItsDayOrWeek_KeepsItsOperatories_AndMeetsWhatIsThere() {
			long apptViewNum=AddApptView("M2Appt only A",new ApptViewItem { OpNum=_opNumA });
			AddBlockoutInOps(9,_date,_opNumA,_opNumB);
			DateTime dateDay=_date.AddDays(1);
			Assert.AreEqual("",Schedules.CopyBlockouts(apptViewNum,false,true,false,_date,_date,dateDay,dateDay,1));
			Assert.AreEqual("Lunch@A,Lunch@B",Remaining(dateDay));
			//The week, from its Monday to its Friday (_date is a Tuesday), to the next.
			DateTime dateMonday=_date.AddDays(-1);
			Assert.AreEqual("",Schedules.CopyBlockouts(apptViewNum,true,false,false,dateMonday,dateMonday.AddDays(4),dateMonday.AddDays(7),dateMonday.AddDays(11),1));
			Assert.AreEqual("Lunch@A,Lunch@B",Remaining(_date.AddDays(7)));
			//One that is in its way only where the view does not show it.
			DateTime dateTaken=_date.AddDays(2);
			AddBlockout(_defNumNoSched,_opNumB,9,dateTaken);
			string error=Schedules.CopyBlockouts(apptViewNum,false,true,false,_date,_date,dateTaken,dateTaken,1);
			StringAssert.StartsWith(error,"A blockout overlaps with an existing blockout. Could not paste the blockout on");
			StringAssert.EndsWith(error,"Nothing was pasted. It is in an operatory that this view does not show: M2Appt B");
			Assert.AreEqual("NS@B",Remaining(dateTaken));
			AddBlockout(_defNumNoSched,_opNumA,9,dateTaken);
			StringAssert.EndsWith(Schedules.CopyBlockouts(apptViewNum,false,true,false,_date,_date,dateTaken,dateTaken,1),"Nothing was pasted.","the user sees this one");
		}

		///<summary>With Replace too: only the view's operatories are cleared, so one in the way outside of it stops the paste, before anything is deleted.</summary>
		[TestMethod]
		public void ADayPastedWithReplace_IsRefusedForABlockoutInTheWayOutsideTheView() {
			long apptViewNum=AddApptView("M2Appt only A",new ApptViewItem { OpNum=_opNumA });
			AddBlockoutInOps(9,_date,_opNumA,_opNumB);
			DateTime dateTaken=_date.AddDays(1);
			AddBlockout(_defNumNoSched,_opNumB,9,dateTaken);
			AddBlockout(_defNumNoSched,_opNumA,14,dateTaken);
			DataCore.NonQ("DELETE FROM securitylog");
			string error=Schedules.CopyBlockouts(apptViewNum,false,true,true,_date,_date,dateTaken,dateTaken,1);
			StringAssert.StartsWith(error,"A blockout overlaps with an existing blockout. Could not paste the blockout on "+dateTaken.ToShortDateString());
			StringAssert.EndsWith(error,"Nothing was pasted. It is in an operatory that this view does not show: M2Appt B. Replace only deletes blockouts in the operatories of this view.");
			Assert.AreEqual("NS@A,NS@B",Remaining(dateTaken),"nothing was deleted");
			Assert.AreEqual(0,LoggedPermTypes().Count);
			//One that is in both: the part outside the view stays, and is in the way.
			DateTime dateBoth=_date.AddDays(2);
			AddBlockoutInOps(9,dateBoth,_opNumA,_opNumB);
			StringAssert.Contains(Schedules.CopyBlockouts(apptViewNum,false,true,true,_date,_date,dateBoth,dateBoth,1),"does not show: M2Appt B.");
			Assert.AreEqual("Lunch@A,Lunch@B",Remaining(dateBoth));
			//At another time, or only in the view: replaced as before.
			DateTime dateFree=_date.AddDays(3);
			AddBlockout(_defNumNoSched,_opNumB,14,dateFree);
			AddBlockout(_defNumNoSched,_opNumA,9,dateFree);
			Assert.AreEqual("",Schedules.CopyBlockouts(apptViewNum,false,true,true,_date,_date,dateFree,dateFree,1));
			Assert.AreEqual("Lunch@A,Lunch@B,NS@B",Remaining(dateFree));
		}

		///<summary>Owner, 2026-12-27: Delete and Cut name the operatories outside the view, in the order of the schedule, and ask first.</summary>
		[TestMethod]
		public void TheOperatoriesOutsideTheView_AreNamed() {
			Schedule schedule=AddBlockoutInOps(9,_date,_opNumB,_opNumA);
			CollectionAssert.AreEqual(new[] { "M2Appt B" },BlockoutsOutsideView.GetOpNames(new[] { schedule },new List<long> { _opNumA }));
			CollectionAssert.AreEqual(new[] { "M2Appt A","M2Appt B" },BlockoutsOutsideView.GetOpNames(new[] { schedule,schedule },new List<long>()));
			Assert.AreEqual(0,BlockoutsOutsideView.GetOpNames(new[] { schedule },new List<long> { _opNumA,_opNumB }).Count);
			Assert.IsNull(BlockoutsOutsideView.GetDeleteQuestion(new List<string>(),false,x => x),"nothing to ask");
			Assert.AreEqual("This blockout is also in operatories that this view does not show: M2Appt A, M2Appt B.\r\nDelete takes it out of those too. Continue?",
				BlockoutsOutsideView.GetDeleteQuestion(new List<string> { "M2Appt A","M2Appt B" },false,x => x));
			StringAssert.EndsWith(BlockoutsOutsideView.GetDeleteQuestion(new List<string> { "M2Appt B" },true,x => x),"Cut takes it out of those too, and Paste puts it in one operatory only. Continue?");
			Assert.IsNull(BlockoutsOutsideView.GetPasteOneRefusal(new List<string>(),x => x));
			Assert.AreEqual("A blockout in the way is also in operatories that this view does not show: M2Appt B. Nothing was pasted.",
				BlockoutsOutsideView.GetPasteOneRefusal(new List<string> { "M2Appt B" },x => x));
			Assert.AreEqual("Replace?",BlockoutsOutsideView.GetReplaceQuestion("Replace?",new List<string>(),x => x));
			Assert.AreEqual("A blockout in the way is also in operatories that this view does not show: M2Appt B. It is deleted there too.\r\n\r\nReplace?",
				BlockoutsOutsideView.GetReplaceQuestion("Replace?",new List<string> { "M2Appt B" },x => x));
		}
		#endregion 39: a blockout that is also in operatories the view does not show

		#region 3, 7, 16: planned appointments
		[TestMethod]
		public void SetPlannedHygienist_KeepsTheProvidersOfTheWindow() {
			long provNumHyg=AddProv("H");
			long provNumChosen=AddProv("C");
			Patient patient=AddPatient(provNumHyg);
			Appointment appointment=AddAppt(patient,ApptStatus.Planned,DateTime.Today);
			AddProc(patient,"D1110",plannedAptNum:appointment.AptNum);
			DataCore.NonQ("UPDATE procedurecode SET IsHygiene=(ProcCode='D1110') WHERE ProcCode IN('D1110','D0120')");
			Cache.Refresh(InvalidType.ProcCodes);
			//The window saved another provider than the patient's.
			DataCore.NonQ("UPDATE appointment SET ProvNum="+POut.Long(provNumChosen)+" WHERE AptNum="+POut.Long(appointment.AptNum));
			Assert.IsTrue(Appointments.SetPlannedHygienist(appointment.AptNum,patient));
			Appointment appointmentSaved=Appointments.GetOneApt(appointment.AptNum);
			Assert.AreEqual(provNumChosen,appointmentSaved.ProvNum);
			Assert.AreEqual(provNumHyg,appointmentSaved.ProvHyg);
			//A hygienist chosen in the window stays.
			DataCore.NonQ("UPDATE appointment SET ProvHyg="+POut.Long(provNumChosen)+" WHERE AptNum="+POut.Long(appointment.AptNum));
			Assert.IsFalse(Appointments.SetPlannedHygienist(appointment.AptNum,patient));
			Assert.AreEqual(provNumChosen,Appointments.GetOneApt(appointment.AptNum).ProvHyg);
			//Not for an appointment with a dentist's procedure.
			DataCore.NonQ("UPDATE appointment SET ProvHyg=0 WHERE AptNum="+POut.Long(appointment.AptNum));
			AddProc(patient,"D0120",plannedAptNum:appointment.AptNum);
			Assert.IsFalse(Appointments.SetPlannedHygienist(appointment.AptNum,patient));
		}

		[TestMethod]
		public void DeleteList_PlannedAppointments_NoAppointmentNamesThemAnyMore() {
			Patient patient=AddPatient();
			Appointment appointmentPlanned=AddAppt(patient,ApptStatus.Planned,DateTime.Today);
			Appointment appointmentPlanned2=AddAppt(patient,ApptStatus.Planned,DateTime.Today);
			Appointment appointmentKept=AddAppt(patient,ApptStatus.Planned,DateTime.Today);
			Appointment appointmentOne=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(9),nextAptNum:appointmentPlanned.AptNum);
			Appointment appointmentTwo=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(10),nextAptNum:appointmentPlanned2.AptNum);
			Appointment appointmentThree=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(11),nextAptNum:appointmentKept.AptNum);
			Appointments.Delete(new List<long> { appointmentPlanned.AptNum });//planned only
			Assert.AreEqual(0,Appointments.GetOneApt(appointmentOne.AptNum).NextAptNum);
			Appointment appointmentUnsched=AddAppt(patient,ApptStatus.UnschedList,DateTime.MinValue);
			Appointments.Delete(new List<long> { appointmentPlanned2.AptNum,appointmentUnsched.AptNum });//mixed
			Assert.AreEqual(0,Appointments.GetOneApt(appointmentTwo.AptNum).NextAptNum);
			Assert.AreEqual(appointmentKept.AptNum,Appointments.GetOneApt(appointmentThree.AptNum).NextAptNum);
		}

		[TestMethod]
		public void RemovedProcedures_DeleteOnlyThePlannedAppointmentsLeftEmpty() {
			Patient patient=AddPatient();
			Appointment appointmentEmptied=AddAppt(patient,ApptStatus.Planned,DateTime.Today);
			Appointment appointmentWithMore=AddAppt(patient,ApptStatus.Planned,DateTime.Today);
			Appointment appointmentNotDeleted=AddAppt(patient,ApptStatus.Planned,DateTime.Today);
			Appointment appointmentEdited=AddAppt(patient,ApptStatus.Planned,DateTime.Today);
			Procedure procedureOnly=AddProc(patient,"D1110",plannedAptNum:appointmentEmptied.AptNum);
			Procedure procedureOneOfTwo=AddProc(patient,"D1110",plannedAptNum:appointmentWithMore.AptNum);
			AddProc(patient,"D0120",plannedAptNum:appointmentWithMore.AptNum);
			Procedure procedureRefused=AddProc(patient,"D1110",plannedAptNum:appointmentNotDeleted.AptNum);
			Procedure procedureEdited=AddProc(patient,"D1110",plannedAptNum:appointmentEdited.AptNum);
			DataCore.NonQ("UPDATE appointment SET ProcDescript='Pro' WHERE AptNum="+POut.Long(appointmentEmptied.AptNum));
			List<Appointment> listAppointments=Appointments.GetApptsGoingToBeEmpty(
				new List<Procedure> { procedureOnly,procedureOneOfTwo,procedureRefused,procedureEdited },isForPlanned:true);
			Assert.AreEqual(3,listAppointments.Count,"the one with another procedure is not among them");
			//The window deletes them one by one; one was refused (a permission, a claim).
			Procedures.Delete(procedureOnly.ProcNum);
			Procedures.Delete(procedureOneOfTwo.ProcNum);
			Procedures.Delete(procedureEdited.ProcNum);
			DataCore.NonQ("DELETE FROM securitylog");
			Appointments.DeletePlannedApptsLeftEmpty(listAppointments,appointmentEdited.AptNum,patient.PatNum);
			Assert.IsNull(Appointments.GetOneApt(appointmentEmptied.AptNum));
			Assert.IsNotNull(Appointments.GetOneApt(appointmentWithMore.AptNum));
			Assert.IsNotNull(Appointments.GetOneApt(appointmentNotDeleted.AptNum));
			Assert.IsNotNull(Appointments.GetOneApt(appointmentEdited.AptNum));
			Assert.AreEqual("All procedures (Pro) were moved off of a planned appointment, resulting in its deletion.",
				DataCore.GetScalar("SELECT GROUP_CONCAT(LogText) FROM securitylog"));
		}
		#endregion 3, 7, 16: planned appointments

		#region 11, 18, 20, 22
		[TestMethod]
		public void CombineOperatories_TakesCompletedPatientNotesAlong() {
			Patient patient=AddPatient();
			long opNumKept=Operatories.Insert(new Operatory { OpName="M2Appt Keep",Abbrev="MKP",ItemOrder=92 });
			long opNumMerged=Operatories.Insert(new Operatory { OpName="M2Appt Merge",Abbrev="MMG",ItemOrder=93 });
			Cache.Refresh(InvalidType.Operatories);
			Dictionary<ApptStatus,Appointment> dictAppts=new[] { ApptStatus.Scheduled,ApptStatus.PtNote,ApptStatus.PtNoteCompleted }
				.ToDictionary(x => x,x => AddAppt(patient,x,_date.AddHours(8+(int)x),opNumMerged));
			List<Appointment> listAppointments=Operatories.MergeApptCheck(opNumKept,new List<long> { opNumMerged });
			Operatories.MergeOperatoriesIntoMaster(opNumKept,new List<long> { opNumKept,opNumMerged },listAppointments);
			foreach(KeyValuePair<ApptStatus,Appointment> pair in dictAppts) {
				Assert.AreEqual(opNumKept,Appointments.GetOneApt(pair.Value.AptNum).Op,pair.Key.ToString());
			}
		}

		[TestMethod]
		public void GetClinicNumForOp_TheOperatorysElseThePatients() {
			Patient patient=new Patient { ClinicNum=3 };
			Assert.AreEqual(5,Appointments.GetClinicNumForOp(new Operatory { ClinicNum=5 },patient));
			Assert.AreEqual(3,Appointments.GetClinicNumForOp(new Operatory(),patient));
			Assert.AreEqual(3,Appointments.GetClinicNumForOp(null,patient));
		}

		[TestMethod]
		public void AutomationSetApptType_AddsOnlyTheProceduresMissing() {
			Patient patient=AddPatient();
			AppointmentType appointmentType=new AppointmentType { AppointmentTypeName="M2Appt Recall",CodeStr="D1110,D0120",AppointmentTypeColor=Color.Green,
				Pattern="/XXXX/" };
			appointmentType.AppointmentTypeNum=AppointmentTypes.Insert(appointmentType);
			Automation automation=new Automation { Description="M2Appt",Autotrigger=EnumAutomationTrigger.ApptCreate,AutoAction=AutomationAction.SetApptType,
				AppointmentTypeNum=appointmentType.AppointmentTypeNum,ProcCodes="",MessageContent="" };
			automation.AutomationNum=Automations.Insert(automation);
			Cache.Refresh(InvalidType.AppointmentTypes,InvalidType.Automation);
			try {
				Appointment appointment=AddAppt(patient,ApptStatus.Scheduled,_date.AddHours(9));
				Procedure procedure=AddProc(patient,"D1110",aptNum:appointment.AptNum);
				Automations.Trigger<object>(EnumAutomationTrigger.ApptCreate,null,patient.PatNum,new Dictionary<long,Dictionary<long,DateTime>>(),
					x => Assert.Fail(x),(x,y) => true,x => { },x => { },(x,y) => null,appointment.AptNum);
				List<Procedure> listProcedures=Procedures.GetProcsForSingle(appointment.AptNum,false);
				CollectionAssert.AreEquivalent(new List<string> { "D0120","D1110" },listProcedures.Select(x => ProcedureCodes.GetStringProcCode(x.CodeNum)).ToList());
				Assert.IsTrue(listProcedures.Exists(x => x.ProcNum==procedure.ProcNum),"the one it had stays");
				Appointment appointmentSaved=Appointments.GetOneApt(appointment.AptNum);
				Assert.AreEqual(appointmentType.AppointmentTypeNum,appointmentSaved.AppointmentTypeNum);
				Assert.AreEqual(2,appointmentSaved.ProcDescript.Split(',').Length,"the appointment names both: "+appointmentSaved.ProcDescript);
			}
			finally {
				Automations.Delete(automation);
				Cache.Refresh(InvalidType.Automation);
			}
		}

		///<summary>PARITY (docs/port-notes/MA-ROUTE-APPT.md): an appointment that starts under another one keeps its length; saving it in Edit Appointment cut it to five
		///minutes, still overlapping. One that only ends too late is shortened as before.</summary>
		[TestMethod]
		public void AnAppointmentWhoseStartIsTaken_KeepsItsLength() {
			Patient patient=AddPatient();
			long opNum=Operatories.Insert(new Operatory { OpName="M2Appt Taken",Abbrev="MTK",ItemOrder=94 });
			bool isOverlapAllowedOld=PrefC.GetBool(PrefName.ApptsAllowOverlap);
			Prefs.UpdateBool(PrefName.ApptsAllowOverlap,false);
			try {
				DateTime dateTime=_date.AddDays(3).AddHours(9);
				AddAppt(patient,ApptStatus.Scheduled,dateTime,opNum);//9:00 to 9:20
				Appointment appointment=AddAppt(patient,ApptStatus.Scheduled,dateTime.AddMinutes(10),opNum);
				Assert.IsTrue(Appointments.TryAdjustAppointment(appointment,null,false,true,true,true,out bool isPatternChanged),"It still overlaps.");
				Assert.IsFalse(isPatternChanged);
				Assert.AreEqual("/XX/",appointment.Pattern);
				Appointment appointmentLong=AddAppt(patient,ApptStatus.Scheduled,dateTime.AddMinutes(-15),opNum);//ends at 9:05
				Assert.IsFalse(Appointments.TryAdjustAppointment(appointmentLong,null,false,true,true,true,out isPatternChanged));
				Assert.IsTrue(isPatternChanged);
				Assert.AreEqual("/XX",appointmentLong.Pattern);
			}
			finally {
				Prefs.UpdateBool(PrefName.ApptsAllowOverlap,isOverlapAllowedOld);
			}
		}

		#region 31 to 33
		private static string Get(string column,string from) {
			return DataCore.GetScalar("SELECT "+column+" FROM "+from);
		}

		///<summary>Bug 31. Two planned appointments of one place are told apart; the order staff gave stays.</summary>
		[TestMethod]
		public void Maintenance_PlannedAppointments_KeepTheOrderStaffGaveThem() {
			Patient patient=AddPatient();
			List<Appointment> listAppointments=new List<Appointment>();
			foreach(int place in new[] { 3,2,2,1 }) {
				Appointment appointment=AddAppt(patient,ApptStatus.Planned,_date);
				DataCore.NonQ("UPDATE appointment SET ItemOrderPlanned="+POut.Int(place)+" WHERE AptNum="+POut.Long(appointment.AptNum));
				listAppointments.Add(appointment);
			}
			DatabaseMaintenances.AppointmentPlannedDuplicateItemOrderPlanned(false,DbmMode.Fix);
			CollectionAssert.AreEqual(new[] { "4","2","3","1" },listAppointments.Select(x => Get("ItemOrderPlanned","appointment WHERE AptNum="+POut.Long(x.AptNum))).ToArray());
		}

		///<summary>Bug 32. An appointment that a check deletes leaves nothing that names it.</summary>
		[TestMethod]
		public void Maintenance_ADeletedAppointment_LeavesNothingThatNamesIt() {
			Patient patient=AddPatient();
			Appointment appointmentNoPattern=AddAppt(patient,ApptStatus.Planned,_date);
			DataCore.NonQ("UPDATE appointment SET Pattern='' WHERE AptNum="+POut.Long(appointmentNoPattern.AptNum));
			Appointment appointmentMade=AddAppt(patient,ApptStatus.Scheduled,_date.AddDays(5).AddHours(9),nextAptNum:appointmentNoPattern.AptNum);
			Appointment appointmentNoDate=AddAppt(patient,ApptStatus.Scheduled,DateTime.MinValue);
			long labCaseNumPlanned=OpenPmsDentalBusiness.Crud.LabCaseCrud.Insert(new LabCase { PatNum=patient.PatNum,PlannedAptNum=appointmentNoPattern.AptNum,Instructions="" });
			long labCaseNum=OpenPmsDentalBusiness.Crud.LabCaseCrud.Insert(new LabCase { PatNum=patient.PatNum,AptNum=appointmentNoDate.AptNum,Instructions="" });
			foreach(Appointment appointment in new[] { appointmentNoPattern,appointmentNoDate }) {
				OpenPmsDentalBusiness.Crud.ApptFieldCrud.Insert(new ApptField { AptNum=appointment.AptNum,FieldName="M2Appt Ride",FieldValue="Bus" });
				OpenPmsDentalBusiness.Crud.AlertItemCrud.Insert(new AlertItem { Type=AlertType.CallbackRequested,FKey=appointment.AptNum,Description="Callback",ItemValue="" });
			}
			StringAssert.Contains(DatabaseMaintenances.AppointmentsNoPattern(false,DbmMode.Fix),"Appointments deleted with zero length: 1");
			StringAssert.Contains(DatabaseMaintenances.AppointmentsNoDateOrProcs(false,DbmMode.Fix),"Appointments deleted due to no date and no procs: 1");
			Assert.AreEqual("0",Get("PlannedAptNum","labcase WHERE LabCaseNum="+POut.Long(labCaseNumPlanned)));
			Assert.AreEqual("0",Get("AptNum","labcase WHERE LabCaseNum="+POut.Long(labCaseNum)));
			Assert.AreEqual("0",Get("NextAptNum","appointment WHERE AptNum="+POut.Long(appointmentMade.AptNum)));
			foreach(Appointment appointment in new[] { appointmentNoPattern,appointmentNoDate }) {
				string aptNum=POut.Long(appointment.AptNum);
				Assert.AreEqual("0",Get("COUNT(*)","appointment WHERE AptNum="+aptNum));
				Assert.AreEqual("0",Get("COUNT(*)","apptfield WHERE AptNum="+aptNum));
				Assert.AreEqual("0",Get("COUNT(*)","alertitem WHERE Type="+POut.Int((int)AlertType.CallbackRequested)+" AND FKey="+aptNum));
				string histApptNum=Get("HistApptNum","histappointment WHERE HistApptAction="+POut.Int((int)HistAppointmentAction.Deleted)+" AND AptNum="+aptNum);
				Assert.AreEqual("1",Get("COUNT(*)","dbmlog WHERE FKeyType="+POut.Int((int)DbmLogFKeyType.HistAppointment)+" AND FKey="+histApptNum),"its history, in the maintenance log");
			}
		}

		///<summary>An eClinicalWorks appointment message. timing: SCH.11.</summary>
		private static string MakeSiu(long patNum,long aptNum,string timing,string eventType="S12",string note="Checkup") {
			return "MSH|^~\\&|||||20261222100000||SIU^"+eventType+"||P|2.3\r\nSCH|"+aptNum+"|"+aptNum+"|||||"+note+"||||"+timing+"||||||||||||||\r\n"
				+"PID|1|"+patNum+"||A"+patNum+"|Example^Hal^L||19760210|Male||Hispanic|1 Main St^^Salem^OR^97330||5035550145|||Single|||||||Standard\r\n";
		}

		///<summary>Bug 33. A message whose appointment has no time, or one that is not a time, is refused before anything of it is stored; a short appointment gets the shortest
		///length there is; one that is there keeps its time when the message says none.</summary>
		[TestMethod]
		public void Hl7_AnAppointmentWithoutATimeOrALength_IsNeverStored() {
			Prefs.UpdateLong(PrefName.PracticeDefaultProv,AddProv("H"));
			long patNum=760001;
			long aptNum=770001;
			string GetPlace() {
				return Get("CONCAT(AptDateTime,' ',Pattern,' ',AptStatus)","appointment WHERE AptNum="+POut.Long(aptNum));
			}
			HL7Defs.EnableInternalForTests(HL7InternalType.eCWFull);
			HL7Defs.RefreshCache();
			try {
				foreach(string timing in new[] { "","^^1200^20261301100000^","^^1200^00010101000000^","^^1200^2026-12-28^","^^1200^20261228^","^^1200^20261228100000^20261228090000","^^1200^20261228100000^x",
					"^^1200^20261228100000^20270128100000" })
				{
					Exception exception=Assert.Throws<Exception>(() => HL7.MessageParser.Process(new HL7.MessageHL7(MakeSiu(patNum,aptNum,timing)),false),timing);
					StringAssert.StartsWith(exception.Message,"Could not process HL7 message.",timing);
					Assert.IsFalse(exception.Message.Contains("Example"),"IDs only");
					Assert.AreEqual("0",Get("COUNT(*)","patient WHERE PatNum="+POut.Long(patNum)),timing);
					Assert.AreEqual("0",Get("COUNT(*)","appointment WHERE AptNum="+POut.Long(aptNum)),timing);
					Assert.AreEqual(exception.Message,Get("Note","hl7msg ORDER BY HL7MsgNum DESC LIMIT 1"),"The reason is with the message.");
				}
				HL7.MessageParser.Process(new HL7.MessageHL7(MakeSiu(patNum,aptNum,"^^180^20261228100000^20261228100300")),false);
				Assert.AreEqual("2026-12-28 10:00:00 // 1",GetPlace());
				HL7.MessageParser.Process(new HL7.MessageHL7(MakeSiu(patNum,aptNum,"^^1800^20261229113000^")),false);
				Assert.AreEqual("2026-12-29 11:30:00 XXXXXX 1",GetPlace());
				HL7.MessageParser.Process(new HL7.MessageHL7(MakeSiu(patNum,aptNum,"","S15")),false);
				Assert.AreEqual("2026-12-29 11:30:00 XXXXXX 5",GetPlace(),"A cancellation without a time.");
				HL7.EcwSIU.ProcessMessage(new HL7.MessageHL7(MakeSiu(patNum,aptNum+1,"^^1200^20261230100000^")),false);
				aptNum++;
				Assert.AreEqual("2026-12-30 10:00:00 XXXX 1",GetPlace(),"The older reader, without a stop.");
			}
			finally {
				DataCore.NonQ("DELETE FROM hl7def");
				HL7Defs.RefreshCache();
			}
		}
		#endregion 31 to 33

		[TestMethod]
		public void Maintenance_HiddenProviderAloneOnAView_TheViewIsDeleted() {
			long provNumHidden=AddProv("Z",isHidden:true);
			long apptViewNumEmpty=AddApptView("M2Appt only hidden",new ApptViewItem { ProvNum=provNumHidden });
			long apptViewNumKept=AddApptView("M2Appt with an operatory",new ApptViewItem { ProvNum=provNumHidden },new ApptViewItem { OpNum=_opNumA });
			string log=DatabaseMaintenances.ProviderHiddenOnAppointmentView(false,DbmMode.Fix);
			StringAssert.Contains(log,"Appointment Views deleted for having no remaining items: ");
			StringAssert.Contains(log,"M2Appt only hidden");
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM apptview WHERE ApptViewNum="+POut.Long(apptViewNumEmpty)));
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM apptview WHERE ApptViewNum="+POut.Long(apptViewNumKept)));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM apptviewitem WHERE ProvNum="+POut.Long(provNumHidden)));
		}
		#endregion 11, 18, 20, 22
	}
}
