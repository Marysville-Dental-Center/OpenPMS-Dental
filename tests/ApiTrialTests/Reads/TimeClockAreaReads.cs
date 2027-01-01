// API-READS, RD-7 (docs/port-notes/READS-ACCT.md, section 9): an employee's time card, everybody's hours for the payroll, and where each employee stands with the time clock.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TimeClock;

namespace ApiTrialTests.Reads {
	public static class TimeClockAreaReads {
		private const string PREFIX=ReadResult.NAME+".";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Time Card") { Covers=new[] { "TimeClockReads.GetTimeCard" },Operations=new[] { ApiOperations.GetClockEventTimecard },
				Cases=x => GetEmployees(x).SelectMany(employeeNum => GetPeriods(x).SelectMany(period => new[] { false,true }.Select(isBreaks => new ReadCase(
					"EmployeeNum "+employeeNum+", "+period.start.ToString("yyyy-MM-dd")+(isBreaks ? ", the breaks" : ""),() => ShowCard(TimeClockReads.GetTimeCard(employeeNum,period.start,period.stop,isBreaks))) {
						Rules=GetRulesOfCard() }))) };
			yield return new ReadTrial("The note of a pay period, before it is saved") { Covers=new[] { "TimeClockReads.GetPayPeriodNote" },Operations=new[] { ApiOperations.GetClockEventTimecard },
				Cases=x => GetEmployees(x).SelectMany(employeeNum => GetPeriods(x).Select(period => new ReadCase("EmployeeNum "+employeeNum+", "+period.start.ToString("yyyy-MM-dd"),
					() => new { Note=TimeClockReads.GetPayPeriodNote(employeeNum,new PayPeriod { DateStart=period.start,DateStop=period.stop }) }))) };
			yield return new ReadTrial("What Calc Daily checks of a time card") { Covers=new[] { "TimeClockReads.GetWorkAndBreaks" },Operations=new[] { ApiOperations.GetClockEventTimecard },
				Cases=x => GetEmployees(x).SelectMany(employeeNum => GetPeriods(x).Append((start:x.Now.Date,stop:x.Now.Date.AddDays(-1))).Select(period => new ReadCase(
					"EmployeeNum "+employeeNum+", "+period.start.ToString("yyyy-MM-dd")+" to "+period.stop.ToString("yyyy-MM-dd"),() => TimeClockReads.GetWorkAndBreaks(employeeNum,period.start,period.stop)) {
						Rules=new ReadRules { OrderColumns={ [ReadResult.NAME]="ClockStatus,TimeDisplayed1" } } })) };
			yield return new ReadTrial("Manage Time Cards") { Covers=new[] { "ClockEvents.GetTimeCardManage" },Operations=new[] { ApiOperations.ListTimeCardsManaged },Rights=new[] { EnumPermType.TimecardsEditAll },
				Cases=x => GetPeriods(x).SelectMany(period => (x.User.ClinicIsRestricted ? x.GetClinicNums() : x.GetClinicNums().Append(-1)).Select(clinicNum => new ReadCase(
					period.start.ToString("yyyy-MM-dd")+(clinicNum==-1 ? ", everybody" : ", ClinicNum "+clinicNum),
					() => ShowManaged(ClockEvents.GetTimeCardManage(period.start,period.stop,Math.Max(clinicNum,0),isAll:clinicNum==-1))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="EmployeeNum" } } })) };
			yield return new ReadTrial("Where an employee stands with the time clock") { Covers=new[] { "TimeClockReads.GetStanding" },Operations=new[] { ApiOperations.ListClockStates },
				Cases=x => GetEmployees(x).Select(employeeNum => new ReadCase("EmployeeNum "+employeeNum,() => Show(TimeClockReads.GetStanding(employeeNum)))) };
		}

		///<summary>Also hidden ones, and one that is gone.</summary>
		private static List<long> GetEmployees(ReadData readData) {
			return readData.GetNums("SELECT EmployeeNum FROM employee ORDER BY (SELECT COUNT(*) FROM clockevent WHERE clockevent.EmployeeNum=employee.EmployeeNum) DESC,EmployeeNum LIMIT 8");
		}

		private static List<(DateTime start,DateTime stop)> GetPeriods(ReadData readData) {
			const string WITH_DATES=" FROM payperiod WHERE DateStart>'1880-01-01' AND DateStop>=DateStart ORDER BY DateStart,PayPeriodNum";//an old row without a date would shift the two lists against each other, and one that ends before it begins is no period
			return readData.GetDates("SELECT DateStart"+WITH_DATES).Zip(readData.GetDates("SELECT DateStop"+WITH_DATES),(start,stop) => (start,stop)).DistinctBy(x => x.start).ToList();
		}

		private static ReadRules GetRulesOfCard() {
			return new ReadRules { OrderColumns={ [PREFIX+"Work"]="TimeDisplayed1",[PREFIX+"Adjustments"]="TimeEntry" } };
		}

		private static object ShowCard(TimeCardToShow timeCardToShow) {
			return new { Work=timeCardToShow.ListClockEvents,Adjustments=timeCardToShow.ListTimeAdjusts,Note=timeCardToShow.Note.Note,NoteOf=timeCardToShow.Note.EmployeeNum,NoteDate=timeCardToShow.Note.TimeEntry,
				WeekBefore=timeCardToShow.WeekBefore.ToString() };
		}

		private static object Show(ClockStanding clockStanding) {
			return new { Status=clockStanding.Status?.ToString()??"",clockStanding.IsOpen,clockStanding.ClockedOut,clockStanding.IsOnBreak,IsClockedIn=clockStanding.IsClockedIn() };
		}

		///<summary>Rounded as the files for the payroll have them, in hundredths of an hour, and to the second as the window shows them.</summary>
		private static DataTable ShowManaged(DataTable table) {
			DataTable tableShown=table.Clone();
			foreach(DataRow dataRow in table.Rows) {
				DataRow dataRowShown=tableShown.NewRow();
				foreach(DataColumn dataColumn in table.Columns) {
					string text=dataRow[dataColumn].ToString()??"";
					if(dataColumn.ColumnName.EndsWith("Hours",StringComparison.Ordinal) && text!="") {
						TimeSpan timeSpan=PIn.TSpan(text);
						text=timeSpan.ToStringHmmss()+" "+timeSpan.TotalHours.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
					}
					dataRowShown[dataColumn.ColumnName]=text;
				}
				tableShown.Rows.Add(dataRowShown);
			}
			return tableShown;
		}
	}
}
