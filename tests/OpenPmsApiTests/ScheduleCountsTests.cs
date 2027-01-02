// PARITY-WEB (docs/specs/parity-web.md, section 2): how many entries a clear or a copy of the Schedule window makes, deletes and leaves. No window, no server and no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ScheduleCountsTests {
		private static readonly DateTime _monday=new DateTime(2027,1,4);
		private CultureInfo _cultureInfo=null!;

		[TestInitialize]
		public void TestInitialize() {
			_cultureInfo=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");//Lans.g looks for no translation
		}

		[TestCleanup]
		public void TestCleanup() {
			Thread.CurrentThread.CurrentCulture=_cultureInfo;
		}

		private static SchedulePeriodRow Prov(int day,long provNum) => new SchedulePeriodRow { SchedDate=_monday.AddDays(day),SchedType=ScheduleType.Provider,ProvNum=provNum,ProvAbbr="Doc"+provNum };
		private static SchedulePeriodRow Emp(int day,long employeeNum) => new SchedulePeriodRow { SchedDate=_monday.AddDays(day),SchedType=ScheduleType.Employee,EmployeeNum=employeeNum,EmployeeFName="Emp"+employeeNum };
		private static SchedulePeriodRow Note(int day,long clinicNum=0) => new SchedulePeriodRow { SchedDate=_monday.AddDays(day),SchedType=ScheduleType.Practice,ClinicNum=clinicNum,Note="Meeting" };
		private static SchedulePeriodRow Holiday(int day,long clinicNum=0) => new SchedulePeriodRow { SchedDate=_monday.AddDays(day),SchedType=ScheduleType.Practice,Status=SchedStatus.Holiday,ClinicNum=clinicNum };
		private static ScheduleScope Scope(long[] provNums,long[] employeeNums,bool isNotes=true,long clinicNum=0) => new ScheduleScope(provNums,employeeNums,clinicNum) { HasPracticeNotes=isNotes,HasClinicNotes=isNotes };

		[TestMethod]
		public void Clear_CountsWhatIsChosen_OnTheDaysOfTheView_NeverAHoliday() {
			//of the notes the practice's goes; clinic 7's stays, as clinic 3 is chosen
			List<SchedulePeriodRow> listRows=new List<SchedulePeriodRow> { Prov(0,1),Prov(0,1),Prov(0,2),Emp(0,5),Note(1),Note(1,7),Holiday(2),Prov(2,1),Prov(5,1),Prov(7,1) };
			ScheduleCounts scheduleCounts=ScheduleCounts.OfClear(listRows,_monday,_monday.AddDays(4),ScheduleWeekView.WorkWeek,Scope(new[] { 1L },new long[0],clinicNum:3));
			Assert.AreEqual("4 3 1",scheduleCounts.CountDeleted+" "+scheduleCounts.CountDays+" "+scheduleCounts.CountHolidays);
			Assert.AreEqual("Clear schedules?\r\n\r\n4 entries on 3 days will be deleted.\r\n1 holiday will stay.",scheduleCounts.GetClearText());
			//the weekend's view: Saturday and Sunday of the week alone
			Assert.AreEqual(1,ScheduleCounts.OfClear(listRows,_monday.AddDays(-1),_monday.AddDays(5),ScheduleWeekView.Weekend,Scope(new[] { 1L },new long[0])).CountDeleted);
			//only an employee: it was not asked about at all
			Assert.AreEqual("Clear schedules?\r\n\r\n1 entry on 1 day will be deleted.",
				ScheduleCounts.OfClear(listRows,_monday,_monday.AddDays(4),ScheduleWeekView.WorkWeek,Scope(new long[0],new[] { 5L },isNotes:false)).GetClearText());
			scheduleCounts=ScheduleCounts.OfClear(listRows,_monday,_monday.AddDays(4),ScheduleWeekView.WorkWeek,Scope(new[] { 9L },new long[0],isNotes:false));
			Assert.IsTrue(scheduleCounts.IsNothing);
			Assert.AreEqual("There is nothing to clear in these days.",scheduleCounts.GetClearText());
		}

		///<summary>As Paste and Repeat of the window put them.</summary>
		[TestMethod]
		public void Days_OfAWeekGoToWeeks_AndADayGoesToTheDaysOfTheView() {
			string Days(int start,int end,int to,int? repeat,ScheduleWeekView scheduleWeekView) => string.Join(" ",ScheduleCounts.GetDays(_monday.AddDays(start),_monday.AddDays(end),_monday.AddDays(to),repeat,scheduleWeekView)
				.Select(x => (x.dateFrom-_monday).Days+">"+(x.dateTo-_monday).Days));
			Assert.AreEqual("0>7 1>8 2>9 3>10 4>11",Days(0,4,7,null,ScheduleWeekView.WorkWeek));
			Assert.AreEqual("-1>6 5>12 -1>13 5>19",Days(-1,5,6,2,ScheduleWeekView.Weekend));
			Assert.AreEqual("0>-7 1>-6 2>-5 3>-4 4>-3",Days(0,4,-7,1,ScheduleWeekView.WorkWeek));
			Assert.AreEqual("0>3 0>4 0>7",Days(0,0,3,3,ScheduleWeekView.WorkWeek));
			Assert.AreEqual("0>5 0>6 0>12",Days(0,0,5,3,ScheduleWeekView.Weekend));
			Assert.AreEqual("0>1",Days(0,0,1,null,ScheduleWeekView.FullWeek));
		}

		[TestMethod]
		public void Copy_CountsWhatComes_WhatGoes_AndWhoOnlyLoses() {
			List<SchedulePeriodRow> listRows=new List<SchedulePeriodRow> { Prov(0,1),Prov(0,1),Emp(0,5),Holiday(1),Prov(1,1),Prov(2,1),//the week copied: its Tuesday is a holiday, and isn't copied
				Prov(7,1),Prov(7,2),Prov(8,2),Emp(9,6),Holiday(9),Prov(10,3) };//the week it goes to: its Wednesday is a holiday, and stays; nobody chose provider 3
			List<(DateTime,DateTime)> listDays=ScheduleCounts.GetDays(_monday,_monday.AddDays(4),_monday.AddDays(7),null,ScheduleWeekView.WorkWeek);
			ScheduleScope scheduleScope=Scope(new[] { 1L,2L },new[] { 5L,6L });
			ScheduleCounts scheduleCounts=ScheduleCounts.OfCopy(listRows,listDays,scheduleScope,isReplacing:true);
			Assert.AreEqual("3 3 0 2 1 0",Show(scheduleCounts));
			Assert.AreEqual("Copy the schedule of 1/4/2027 - 1/8/2027 to 1/11/2027?\r\n\r\n3 entries on 1 day will be added.\r\n3 entries already there will be deleted first.\r\n"
				+"Nothing will be copied for these, but their entries will be deleted: Doc2 (2).\r\n"
				+"1 person chosen has no hours in what is copied, and none there that would be deleted.\r\n1 holiday will stay.",scheduleCounts.GetCopyText("1/4/2027 - 1/8/2027",_monday.AddDays(7),null));
			scheduleCounts=ScheduleCounts.OfCopy(listRows,listDays,scheduleScope,isReplacing:false);
			Assert.AreEqual("3 0 3 1 1 0",Show(scheduleCounts));
			StringAssert.Contains(scheduleCounts.GetCopyText("x",_monday.AddDays(7),3),"3 entries already there will stay beside the new ones.");
			StringAssert.StartsWith(scheduleCounts.GetCopyText("x",_monday.AddDays(7),3),"Copy the schedule of x to the days from 1/11/2027, 3 times?");
			//without the notes the holidays don't go along, as the server has it
			scheduleCounts=ScheduleCounts.OfCopy(listRows,listDays,Scope(new[] { 1L,2L },new[] { 5L,6L },isNotes:false),isReplacing:true);
			Assert.AreEqual("5 4 0 3 0 1",Show(scheduleCounts));
			StringAssert.Contains(scheduleCounts.GetCopyText("x",_monday.AddDays(7),3),"1 day is a holiday and will get hours all the same, because the notes aren't copied.");
			//nothing at all
			scheduleCounts=ScheduleCounts.OfCopy(listRows,listDays,Scope(new[] { 9L },new long[0],isNotes:false),isReplacing:true);
			Assert.AreEqual("There is nothing to copy, and nothing that would be replaced.",scheduleCounts.GetCopyText("x",_monday.AddDays(7),3));
		}

		///<summary>Made, deleted, kept, days, holidays, holidays ignored.</summary>
		private static string Show(ScheduleCounts x) => x.CountMade+" "+x.CountDeleted+" "+x.CountKept+" "+x.CountDays+" "+x.CountHolidays+" "+x.CountHolidaysIgnored;
	}
}
