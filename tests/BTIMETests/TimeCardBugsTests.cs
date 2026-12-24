// BUGS-TIME (docs/specs/api-accounting-time-supplies.md, section 9): what Calc Daily, Calc Weekly and Manage Time Cards compute from a time card,
// on a scratch database. Beside each bug stand the cards that must come out as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using static BTIMETests.TimeCardBugsDb;

namespace BTIMETests {
	[TestClass]
	public class TimeCardBugsTests {
		[TestInitialize]
		public void TestInitialize() {
			Begin();
		}

		[AssemblyCleanup]
		public static void AssemblyCleanup() {
			Drop();
		}

		#region 1: Rate 2 on a day with three spans
		[TestMethod]
		public void Bug1_Rate2_ThreeSpansInADay_EachHasItsOwn() {
			Employee employee=NewEmployee("Ann");
			NewRule(employee.EmployeeNum,"after=17:00");
			Day(employee,2,"8:00-12:00 13:00-17:30 18:00-19:00");
			CalcDaily(employee);
			Assert.AreEqual("3/2 8:00-12:00\n3/2 13:00-17:30 r2 0:30\n3/2 18:00-19:00 r2 1:00",Card(employee));
		}

		[TestMethod]
		public void Bug1_Rate2_FourSpans_BeforeAndAfter() {
			Employee employee=NewEmployee("Ann");
			NewRule(employee.EmployeeNum,"before=7:00 after=17:00");
			Day(employee,2,"5:00-6:00 6:30-12:00 13:00-17:15 18:00-19:00");
			CalcDaily(employee);
			Assert.AreEqual("3/2 5:00-6:00 r2 1:00\n3/2 6:30-12:00 r2 0:30\n3/2 13:00-17:15 r2 0:15\n3/2 18:00-19:00 r2 1:00",Card(employee));
		}

		[TestMethod]
		public void Rate2_OneAndTwoSpansInADay_AsBefore() {
			Employee employee=NewEmployee("Ann");
			NewRule(employee.EmployeeNum,"before=6:00 after=17:00");
			Day(employee,2,"5:00-19:00");
			Day(employee,3,"4:30-12:00 13:00-18:15");
			Day(employee,4,"17:30-18:00 18:30-19:00");
			Day(employee,5,"4:00-5:30");
			Day(employee,6,"8:00-16:00");
			CalcDaily(employee);
			Assert.AreEqual("3/2 5:00-19:00 r2 3:00\n3/3 4:30-12:00 r2 1:30\n3/3 13:00-18:15 r2 1:15\n3/4 17:30-18:00 r2 0:30\n3/4 18:30-19:00 r2 0:30\n"
				+"3/5 4:00-5:30 r2 1:30\n3/6 8:00-16:00",Card(employee));
		}
		#endregion

		#region 2: a long break before the time of day
		[TestMethod]
		public void Bug2_Rate2BeforeATime_ALongBreakThenIsTakenOff() {
			Employee employee=NewEmployee("Bea");
			NewRule(employee.EmployeeNum,"before=6:00");
			Day(employee,2,"4:00-12:00 b5:00-5:50");
			CalcDaily(employee);
			Assert.AreEqual("3/2 4:00-12:00 adj -0:20 r2 1:40\n3/2 break 5:00-5:50 adj -0:20",Card(employee));
		}

		///<summary>The unpaid minutes are the break's last ones. Of 5:20 to 6:10 they are 5:50 to 6:10, and 10 of those 20 are before 6:00.</summary>
		[TestMethod]
		public void Bug2_Rate2BeforeATime_ABreakAcrossTheTime_TakesOffItsPartBeforeIt() {
			Employee employee=NewEmployee("Bea");
			NewRule(employee.EmployeeNum,"before=6:00");
			Day(employee,2,"4:00-12:00 b5:20-6:10");
			CalcDaily(employee);
			Assert.AreEqual("3/2 4:00-12:00 adj -0:20 r2 1:50\n3/2 break 5:20-6:10 adj -0:20",Card(employee));
		}

		///<summary>A long break in the second span is not taken off the first span's Rate 2.</summary>
		[TestMethod]
		public void Bug2_Rate2BeforeATime_ABreakOfAnotherSpan_IsNotTakenOffThisOne() {
			Employee employee=NewEmployee("Bea");
			NewRule(employee.EmployeeNum,"before=9:00");
			Day(employee,2,"4:00-5:00 6:00-12:00 b7:00-7:50");
			CalcDaily(employee);
			Assert.AreEqual("3/2 4:00-5:00 r2 1:00\n3/2 6:00-12:00 adj -0:20 r2 2:40\n3/2 break 7:00-7:50 adj -0:20",Card(employee));
		}

		[TestMethod]
		public void Rate2_ShortBreaks_LateBreaks_AndLongBreaksAfterATime_AsBefore() {
			Employee employee=NewEmployee("Bea");
			NewRule(employee.EmployeeNum,"before=6:00 after=17:00");
			Day(employee,2,"4:00-12:00 b5:00-5:20");
			Day(employee,3,"4:00-12:00 b9:00-9:50");
			Day(employee,4,"12:00-20:00 b18:00-18:50");
			Day(employee,5,"12:00-20:00 b16:20-17:05");
			Day(employee,6,"12:00-20:00 b15:00-15:20 b17:30-17:50");
			Day(employee,9,"12:00-20:00 b14:00-14:45");
			CalcDaily(employee);
			Assert.AreEqual("3/2 4:00-12:00 r2 2:00\n3/2 break 5:00-5:20\n3/3 4:00-12:00 adj -0:20 r2 2:00\n3/3 break 9:00-9:50 adj -0:20\n"
				+"3/4 12:00-20:00 adj -0:20 r2 2:40\n3/4 break 18:00-18:50 adj -0:20\n3/5 12:00-20:00 adj -0:15 r2 2:55\n3/5 break 16:20-17:05 adj -0:15\n"
				+"3/6 12:00-20:00 adj -0:10 r2 2:50\n3/6 break 15:00-15:20\n3/6 break 17:30-17:50 adj -0:10\n"
				+"3/9 12:00-20:00 adj -0:15 r2 3:00\n3/9 break 14:00-14:45 adj -0:15",Card(employee));
		}
		#endregion

		#region 3: long breaks while they are paid
		[TestMethod]
		public void Bug3_OverBreaksPaid_Rate2AndRate3KeepTheirHours() {
			SetPref(PrefName.TimeCardsMakesAdjustmentsForOverBreaks,"0");
			Employee employee=NewEmployee("Cal");
			NewRule(employee.EmployeeNum,"after=17:00 weekend");
			Day(employee,4,"12:00-20:00 b18:00-18:50");
			Day(employee,7,"8:00-16:00 b10:00-10:50");
			CalcDaily(employee);
			Assert.AreEqual("3/4 12:00-20:00 r2 3:00\n3/4 break 18:00-18:50\n3/7 8:00-16:00 r3 8:00\n3/7 break 10:00-10:50",Card(employee));
			Assert.AreEqual("total 16:00, rate 1 5:00 + 0:00, rate 2 3:00 + 0:00, rate 3 8:00 + 0:00",Manage(employee));
		}

		[TestMethod]
		public void Rate3_OverBreaksNotPaid_AsBefore() {
			Employee employee=NewEmployee("Cal");
			NewRule(employee.EmployeeNum,"after=12:00 weekend");
			Day(employee,7,"8:00-14:00 b10:00-10:40");
			Day(employee,8,"8:00-12:00 13:00-17:00 b10:00-10:20");
			CalcDaily(employee);
			Assert.AreEqual("3/7 8:00-14:00 adj -0:10 r3 5:50\n3/7 break 10:00-10:40 adj -0:10\n3/8 8:00-12:00 r3 4:00\n3/8 break 10:00-10:20\n3/8 13:00-17:00 r3 4:00",
				Card(employee));
		}

		///<summary>Two breaks of 20 minutes, one in each span of a Saturday: 10 minutes of the day are not paid, so they are not Rate 3 either.</summary>
		[TestMethod]
		public void Bug27_Rate3_BreaksInTwoSpans_AreCountedForTheDay() {
			Employee employee=NewEmployee("Cal");
			NewRule(employee.EmployeeNum,"weekend");
			Day(employee,7,"8:00-12:00 b10:00-10:20 13:00-17:00 b15:00-15:20");
			CalcDaily(employee);
			Assert.AreEqual("3/7 8:00-12:00 r3 4:00\n3/7 break 10:00-10:20\n3/7 13:00-17:00 adj -0:10 r3 3:50\n3/7 break 15:00-15:20 adj -0:10",Card(employee));
			Assert.AreEqual("total 7:50, rate 1 0:00 + 0:00, rate 2 0:00 + 0:00, rate 3 7:50 + 0:00",Manage(employee));
		}

		///<summary>Up to 31 minutes of breaks a day nothing is adjusted, so nothing is taken off the rates either.</summary>
		[TestMethod]
		public void Bug3_BreaksOfUpTo31Minutes_TakeNothingOffTheRates() {
			Employee employee=NewEmployee("Cal");
			NewRule(employee.EmployeeNum,"after=17:00 weekend");
			Day(employee,4,"12:00-20:00 b18:00-18:31");
			Day(employee,7,"8:00-16:00 b10:00-10:31");
			Day(employee,8,"8:00-16:00 b10:00-10:32");
			CalcDaily(employee);
			Assert.AreEqual("3/4 12:00-20:00 r2 3:00\n3/4 break 18:00-18:31\n3/7 8:00-16:00 r3 8:00\n3/7 break 10:00-10:31\n"
				+"3/8 8:00-16:00 adj -0:02 r3 7:58\n3/8 break 10:00-10:32 adj -0:02",Card(employee));
		}
		#endregion

		#region 4: overtime entered by hand, and Calc Weekly
		private static Employee NewWeekOf46Hours(string fName,long clinicNum=0) {
			Employee employee=NewEmployee(fName);
			for(int day=2;day<=6;day++) {
				Day(employee,day,"8:00-17:12",clinicNum);
			}
			return employee;
		}

		///<summary>46 hours, of which the manager has moved 5 to overtime. Before Calc Weekly the manager sees 41 and 5; the week is over by one more
		///hour, so Calc Weekly makes it 40 and 6.</summary>
		[TestMethod]
		public void Bug4_OvertimeByHand_CalcWeeklyAddsOnlyTheRest() {
			Employee employee=NewWeekOf46Hours("Dee");
			Adjust(employee,6,"18:00",5,isOvertime:true);
			Assert.AreEqual("regular 41:00, overtime 5:00",Paid(employee));
			CalcWeekly(employee);
			Assert.AreEqual("regular 40:00, overtime 6:00",Paid(employee));
			CalcWeekly(employee);
			Assert.AreEqual("regular 40:00, overtime 6:00",Paid(employee),"Pressed again.");
			StringAssert.EndsWith(Card(employee),"3/6 by hand reg -5:00 ot 5:00\n3/6 auto reg -1:00 ot 1:00");
		}

		///<summary>The same hours in every other form: the day it is entered on does not matter, nor another clinic than the hours worked.</summary>
		[TestMethod]
		public void Bug4_OvertimeByHand_OnAnotherDay_OrForAnotherClinic() {
			Employee employee=NewWeekOf46Hours("Dee");
			Adjust(employee,2,"18:00",5,isOvertime:true);
			CalcWeekly(employee);
			Assert.AreEqual("regular 40:00, overtime 6:00",Paid(employee),"Entered on Monday.");
			employee=NewWeekOf46Hours("Eve",clinicNum:1);
			Adjust(employee,6,"18:00",5,isOvertime:true);
			CalcWeekly(employee);
			Assert.AreEqual("regular 40:00, overtime 6:00",Paid(employee),"Entered without a clinic, the hours in clinic 1.");
			StringAssert.EndsWith(Card(employee),"auto clinic 1 reg -1:00 ot 1:00");
		}

		///<summary>What the program says of the same overtime when it is typed on the clock event itself, or when all of it is moved by hand. These were
		///right, and the adjustment by hand now agrees with them.</summary>
		[TestMethod]
		public void OvertimeOnTheClockEvent_OrAllOfItByHand_AsBefore() {
			Employee employee=NewWeekOf46Hours("Eli");
			ClockEvent clockEvent=ClockEvents.Refresh(employee.EmployeeNum,DateStart,DateStop,isBreaks:false).Last();
			clockEvent.OTimeHours=TimeSpan.FromHours(5);
			ClockEvents.Update(clockEvent);
			CalcWeekly(employee);
			Assert.AreEqual("regular 40:00, overtime 6:00",Paid(employee));
			employee=NewWeekOf46Hours("Fay");
			Adjust(employee,6,"18:00",6,isOvertime:true);
			CalcWeekly(employee);
			Assert.AreEqual("regular 40:00, overtime 6:00",Paid(employee));
			Assert.IsFalse(Card(employee).Contains("auto"));
		}

		///<summary>More hours taken off by hand in a clinic than were worked there: Calc Weekly stops, and the overtime it made before is still there. It had deleted it by then.</summary>
		[TestMethod]
		public void Bug37_CalcWeeklyThatStops_LeavesTheAutomaticOvertime() {
			Employee employee=NewWeekOf46Hours("Ira");
			CalcWeekly(employee);
			Adjust(employee,4,"12:00",-1,clinicNum:1);
			string card=Card(employee);
			StringAssert.Contains(card,"auto reg -6:00 ot 6:00");
			StringAssert.Contains(Assert.Throws<Exception>(() => CalcWeekly(employee)).Message,"negative number of hours for a clinic");
			Assert.AreEqual(card,Card(employee));
		}

		[TestMethod]
		public void CalcWeekly_NoAdjustment_OrOneOfHours_LeaveOrTimeOff_AsBefore() {
			Employee employee=NewWeekOf46Hours("Gus");
			CalcWeekly(employee);
			CalcWeekly(employee);
			Assert.AreEqual("regular 40:00, overtime 6:00",Paid(employee));
			employee=NewWeekOf46Hours("Hal");
			Adjust(employee,4,"12:00",-2);
			Adjust(employee,5,"12:00",8,ptoDefNum:3);
			Adjust(employee,5,"13:00",4,isLeave:true);
			CalcWeekly(employee);
			Assert.AreEqual("regular 40:00, overtime 4:00",Paid(employee));
			employee=NewEmployee("Ivy");
			Day(employee,2,"8:00-20:00",1);
			Day(employee,3,"8:00-20:00",1);
			Day(employee,4,"8:00-19:00",2);
			Day(employee,5,"8:00-19:00",2);
			Adjust(employee,6,"12:00",-3,clinicNum:1);
			CalcWeekly(employee);
			StringAssert.EndsWith(Card(employee),"3/6 by hand clinic 1 reg -3:00 ot 0:00\n3/6 auto clinic 2 reg -3:00 ot 3:00");
		}
		#endregion

		#region 5: the period's last day, when a week starts on it
		[TestMethod]
		public void Bug5_TheLastDayOfThePeriod_IsInItsOwnWeek() {
			Employee employee=NewEmployee("Jan");
			NewRule(employee.EmployeeNum,"weekend");
			for(int day=9;day<=13;day++) {
				Day(employee,day,"8:00-17:00");
			}
			Day(employee,15,"8:00-13:00");
			CalcDaily(employee);
			CalcWeekly(employee);
			Assert.AreEqual("regular 45:00, overtime 5:00",Paid(employee));
			Assert.AreEqual("total 50:00, rate 1 40:00 + 5:00, rate 2 0:00 + 0:00, rate 3 5:00 + 0:00",Manage(employee));
		}

		[TestMethod]
		public void RatesOfAWeekWithOvertime_AsBefore() {
			Employee employee=NewEmployee("Kit");
			NewRule(employee.EmployeeNum,"after=17:00 weekend");
			for(int day=9;day<=13;day++) {
				Day(employee,day,"8:00-18:00");
			}
			Day(employee,14,"8:00-18:00");
			CalcDaily(employee);
			CalcWeekly(employee);
			Assert.AreEqual("total 60:00, rate 1 30:00 + 15:00, rate 2 3:20 + 1:40, rate 3 6:40 + 3:20",Manage(employee));
		}
		#endregion

		#region 13: one sentence for each error
		[TestMethod]
		public void Bug13_ABreakNotEnded_IsOneLine() {
			Employee employee=NewEmployee("Lee");
			Day(employee,2,"8:00-17:00 b10:00-");
			Day(employee,3,"8:00-17:00");
			Exception ex=Assert.ThrowsExactly<Exception>(() => ClockEvents.GetValidList(employee.EmployeeNum,DateStart,DateStop,isBreaks:true));
			Assert.AreEqual("Break event errors :\r\n  3/2/2026 : the employee did not clock in from break.\r\n",ex.Message);
			Assert.AreEqual("Time card errors for employee : Lee  Synthetic\r\n  3/2/2026 : Employee not clocked in from break.\r\n",
				TimeCardRules.ValidatePayPeriod(employee,DateStart,DateStop));
		}

		[TestMethod]
		public void Bug13_ABreakOverMidnight_IsOneLine_AndASpansErrorsAreAsBefore() {
			Employee employee=NewEmployee("Lee");
			AddEvent(employee,new DateTime(2026,3,2,23,0,0),new DateTime(2026,3,3,1,0,0),TimeClockStatus.Break);
			AddEvent(employee,new DateTime(2026,3,2,20,0,0),new DateTime(2026,3,3,4,0,0),TimeClockStatus.Home);
			AddEvent(employee,new DateTime(2026,3,4,8,0,0),DateTime.MinValue,TimeClockStatus.Home);
			Exception ex=Assert.ThrowsExactly<Exception>(() => ClockEvents.GetValidList(employee.EmployeeNum,DateStart,DateStop,isBreaks:true));
			Assert.AreEqual("Break event errors :\r\n  3/2/2026 : break spans multiple days.\r\n",ex.Message);
			ex=Assert.ThrowsExactly<Exception>(() => ClockEvents.GetValidList(employee.EmployeeNum,DateStart,DateStop,isBreaks:false));
			Assert.AreEqual("Clock event errors :\r\n  3/2/2026 : entry spans multiple days.\r\n  3/4/2026 : the employee did not clock out.\r\n",ex.Message);
		}
		#endregion

		#region A whole period, no bug in it
		///<summary>Two employees over two weeks: overtime by day and week, two clinics, long and short breaks, both rates, adjustments of every kind but
		///those of the bugs above. The text is what the program computed before the fixes.</summary>
		[TestMethod]
		public void WholePeriod_WithoutAnyOfTheBugs_AsBefore() {
			Employee employeeHours=NewEmployee("Mia");
			NewRule(employeeHours.EmployeeNum,"over=8:00 weekend");
			Employee employeeTimes=NewEmployee("Ned");
			NewRule(employeeTimes.EmployeeNum,"before=6:00 after=18:00 weekend");
			foreach(Employee employee in new[] { employeeHours,employeeTimes }) {
				Day(employee,2,"7:30-12:00 b10:00-10:15 13:00-17:45",1);
				Day(employee,3,"5:15-14:30 b9:00-9:45",1);
				Day(employee,4,"8:00-12:00 13:00-19:20 b15:00-15:20 b18:30-18:55",2);
				Day(employee,5,"8:00-18:10",2);
				Day(employee,6,"8:00-16:30 b12:00-12:31",1);
				Day(employee,7,"9:00-13:00 b11:00-11:40",1);
				Day(employee,8,"10:00-12:00",2);
				Day(employee,9,"8:00-12:00 12:45-17:00",1);
				Day(employee,10,"8:00-20:00 b12:00-13:05",1);
				Day(employee,11,"5:30-13:30",1);
				Day(employee,12,"8:00-17:00",2);
				Adjust(employee,3,"16:00",0.5,clinicNum:1);
				Adjust(employee,6,"17:00",-1.25,clinicNum:1);
				Adjust(employee,11,"12:00",8,ptoDefNum:3,clinicNum:1);
				Adjust(employee,12,"12:00",6,isLeave:true,clinicNum:2);
				CalcDaily(employee);
				CalcWeekly(employee);
			}
			Assert.AreEqual("3/2 7:30-12:00\n3/2 break 10:00-10:15\n3/2 13:00-17:45 ot 1:15\n3/3 5:15-14:30 adj -0:15 ot 1:00\n"
				+"3/3 break 9:00-9:45 adj -0:15\n3/3 by hand clinic 1 reg 0:30 ot 0:00\n3/4 8:00-12:00\n3/4 13:00-19:20 adj -0:15 ot 2:05\n"
				+"3/4 break 15:00-15:20\n3/4 break 18:30-18:55 adj -0:15\n3/5 8:00-18:10 ot 2:10\n3/6 8:00-16:30 ot 0:30\n"
				+"3/6 break 12:00-12:31\n3/6 by hand clinic 1 reg -1:15 ot 0:00\n3/7 9:00-13:00 adj -0:10 r3 3:50\n"
				+"3/7 break 11:00-11:40 adj -0:10\n3/7 auto clinic 1 reg -3:05 ot 3:05\n3/8 10:00-12:00 r3 2:00\n3/9 8:00-12:00\n"
				+"3/9 12:45-17:00 ot 0:15\n3/10 8:00-20:00 adj -0:35 ot 3:25\n3/10 break 12:00-13:05 adj -0:35\n3/11 5:30-13:30\n"
				+"3/11 by hand clinic 1 reg 0:00 ot 0:00\n3/12 8:00-17:00 ot 1:00\n3/12 by hand clinic 2 reg 6:00 ot 0:00\n"
				+"regular 74:00, overtime 14:45\ntotal 88:45, rate 1 69:10:47 + 13:44:12, rate 2 0:00 + 0:00, rate 3 4:49:12 + 1:00:47\n--\n"
				+"3/2 7:30-12:00\n3/2 break 10:00-10:15\n3/2 13:00-17:45\n3/3 5:15-14:30 adj -0:15 r2 0:45\n3/3 break 9:00-9:45 adj -0:15\n"
				+"3/3 by hand clinic 1 reg 0:30 ot 0:00\n3/4 8:00-12:00\n3/4 13:00-19:20 adj -0:15 r2 1:05\n3/4 break 15:00-15:20\n"
				+"3/4 break 18:30-18:55 adj -0:15\n3/5 8:00-18:10 r2 0:10\n3/6 8:00-16:30\n3/6 break 12:00-12:31\n"
				+"3/6 by hand clinic 1 reg -1:15 ot 0:00\n3/7 9:00-13:00 adj -0:10 r3 3:50\n3/7 break 11:00-11:40 adj -0:10\n"
				+"3/7 auto clinic 1 reg -10:05 ot 10:05\n3/8 10:00-12:00 r3 2:00\n3/9 8:00-12:00\n3/9 12:45-17:00\n"
				+"3/10 8:00-20:00 adj -0:35 r2 2:00\n3/10 break 12:00-13:05 adj -0:35\n3/11 5:30-13:30 r2 0:30\n"
				+"3/11 by hand clinic 1 reg 0:00 ot 0:00\n3/12 8:00-17:00\n3/12 by hand clinic 2 reg 6:00 ot 0:00\n"
				+"regular 78:40, overtime 10:05\ntotal 88:45, rate 1 69:30:27 + 8:54:32, rate 2 4:05:50 + 0:24:09, rate 3 5:03:41 + 0:46:18",Card(employeeHours)+"\n"+Paid(employeeHours)+"\n"+Manage(employeeHours)+"\n--\n"
				+Card(employeeTimes)+"\n"+Paid(employeeTimes)+"\n"+Manage(employeeTimes));
		}
		#endregion

		#region 7: a rule whose employee is gone (Database Maintenance)
		[TestMethod]
		public void Bug7_ARuleOfADeletedEmployee_IsRemoved_AndNotGivenToEverybody() {
			Employee employee=NewEmployee("Oda");
			NewRule(employee.EmployeeNum,"over=8:00");
			NewRule(0,"weekend");
			NewRule(999999,"exempt");
			StringAssert.Contains(DatabaseMaintenances.TimeCardRuleEmployeeNumInvalid(false,DbmMode.Check),"invalid employee number: 1");
			DatabaseMaintenances.TimeCardRuleEmployeeNumInvalid(false,DbmMode.Fix);
			TimeCardRules.RefreshCache();
			List<TimeCardRule> listTimeCardRules=TimeCardRules.GetDeepCopy();
			Assert.AreEqual(0,listTimeCardRules.Count(x => x.IsOvertimeExempt),"Nobody is exempt from overtime by it.");
			CollectionAssert.AreEquivalent(new List<long> { 0,employee.EmployeeNum },listTimeCardRules.Select(x => x.EmployeeNum).ToList());
			Assert.AreEqual("",DatabaseMaintenances.TimeCardRuleEmployeeNumInvalid(false,DbmMode.Check));
		}
		#endregion

		#region 10: overlapping pay periods
		[TestMethod]
		public void Bug10_APayPeriodInsideAnother_Overlaps_EitherWayRound() {
			PayPeriod Period(int dayStart,int dayStop) {
				return new PayPeriod { DateStart=new DateTime(2026,3,dayStart),DateStop=new DateTime(2026,3,dayStop) };
			}
			bool IsOverlap(PayPeriod payPeriodA,PayPeriod payPeriodB) {
				bool isOverlap=PayPeriods.AreAnyOverlapping(new List<PayPeriod> { payPeriodA },new List<PayPeriod> { payPeriodB });
				Assert.AreEqual(isOverlap,PayPeriods.AreAnyOverlapping(new List<PayPeriod> { payPeriodB },new List<PayPeriod> { payPeriodA }));
				return isOverlap;
			}
			Assert.IsTrue(IsOverlap(Period(1,31),Period(8,21)));
			Assert.IsTrue(IsOverlap(Period(1,14),Period(14,27)),"One day in common.");
			Assert.IsTrue(IsOverlap(Period(1,14),Period(1,14)));
			Assert.IsFalse(IsOverlap(Period(1,14),Period(15,28)),"Next to each other.");
			PayPeriod payPeriod=Period(1,14);
			Assert.IsFalse(PayPeriods.AreAnyOverlapping(new List<PayPeriod> { payPeriod },new List<PayPeriod> { payPeriod.Copy() }),"The same one, edited.");
		}
		#endregion

		#region 9: hours typed as h:mm
		[TestMethod]
		public void Bug9_ParseHours_SixtyMinutesAndMoreAreRefused() {
			foreach(string text in new[] { "8:75","8:60","8:-5","1:00:60","1:00:-1" }) {
				Assert.ThrowsExactly<Exception>(() => ClockEvents.ParseHours(text),text);
			}
			Assert.AreEqual(new TimeSpan(8,59,0),ClockEvents.ParseHours("8:59"));
			Assert.AreEqual(new TimeSpan(0,-1,-30,-15),ClockEvents.ParseHours("-1:30:15"));
			Assert.AreEqual(TimeSpan.FromHours(45),ClockEvents.ParseHours("45"));
			Assert.AreEqual(TimeSpan.FromMinutes(5),ClockEvents.ParseHours("0:05"));
		}
		#endregion
	}
}
