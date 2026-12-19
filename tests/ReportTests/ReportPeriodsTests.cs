// RPT-PERIOD (docs/specs/report-periods.md): the report periods' ranges, the named period of a range, and stepping a range by its own length.
// Pure: no database. Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ReportTests {
	[TestClass]
	public class ReportPeriodsTests {
		///<summary>Friday 18 December 2026.</summary>
		private static readonly DateTime _today=new DateTime(2026,12,18);

		private static void AssertRange(EnumReportPeriod period,DayOfWeek dayOfWeekFirst,DateTime from,DateTime to) {
			(DateTime dateFrom,DateTime dateTo)=ReportPeriods.GetRange(period,_today.AddHours(15),dayOfWeekFirst);
			Assert.AreEqual(from,dateFrom,period+" from");
			Assert.AreEqual(to,dateTo,period+" to");
			Assert.AreEqual(period,ReportPeriods.GetPeriod(dateFrom,dateTo,_today,dayOfWeekFirst),"The range names its period back.");
		}

		[TestMethod]
		public void GetRange_EveryPeriod_WholeWeeksMonthsQuartersYears() {
			AssertRange(EnumReportPeriod.Today,DayOfWeek.Sunday,_today,_today);
			AssertRange(EnumReportPeriod.Yesterday,DayOfWeek.Sunday,new DateTime(2026,12,17),new DateTime(2026,12,17));
			AssertRange(EnumReportPeriod.ThisWeek,DayOfWeek.Sunday,new DateTime(2026,12,13),new DateTime(2026,12,19));
			AssertRange(EnumReportPeriod.LastWeek,DayOfWeek.Sunday,new DateTime(2026,12,6),new DateTime(2026,12,12));
			AssertRange(EnumReportPeriod.ThisWeek,DayOfWeek.Monday,new DateTime(2026,12,14),new DateTime(2026,12,20));
			AssertRange(EnumReportPeriod.LastWeek,DayOfWeek.Monday,new DateTime(2026,12,7),new DateTime(2026,12,13));
			AssertRange(EnumReportPeriod.ThisMonth,DayOfWeek.Sunday,new DateTime(2026,12,1),new DateTime(2026,12,31));
			AssertRange(EnumReportPeriod.LastMonth,DayOfWeek.Sunday,new DateTime(2026,11,1),new DateTime(2026,11,30));
			AssertRange(EnumReportPeriod.ThisQuarter,DayOfWeek.Sunday,new DateTime(2026,10,1),new DateTime(2026,12,31));
			AssertRange(EnumReportPeriod.LastQuarter,DayOfWeek.Sunday,new DateTime(2026,7,1),new DateTime(2026,9,30));
			AssertRange(EnumReportPeriod.ThisYear,DayOfWeek.Sunday,new DateTime(2026,1,1),new DateTime(2026,12,31));
			AssertRange(EnumReportPeriod.LastYear,DayOfWeek.Sunday,new DateTime(2025,1,1),new DateTime(2025,12,31));
		}

		[TestMethod]
		public void GetRange_TurnOfTheYear_AndTheFirstDayOfTheWeek() {
			DateTime today=new DateTime(2027,1,1);//a Friday
			Assert.AreEqual((new DateTime(2026,12,31),new DateTime(2026,12,31)),ReportPeriods.GetRange(EnumReportPeriod.Yesterday,today,DayOfWeek.Sunday));
			Assert.AreEqual((new DateTime(2026,12,1),new DateTime(2026,12,31)),ReportPeriods.GetRange(EnumReportPeriod.LastMonth,today,DayOfWeek.Sunday));
			Assert.AreEqual((new DateTime(2026,10,1),new DateTime(2026,12,31)),ReportPeriods.GetRange(EnumReportPeriod.LastQuarter,today,DayOfWeek.Sunday));
			Assert.AreEqual((new DateTime(2026,12,27),new DateTime(2027,1,2)),ReportPeriods.GetRange(EnumReportPeriod.ThisWeek,today,DayOfWeek.Sunday),
				"A week across the new year.");
			DateTime sunday=new DateTime(2026,12,20);
			Assert.AreEqual((sunday,sunday.AddDays(6)),ReportPeriods.GetRange(EnumReportPeriod.ThisWeek,sunday,DayOfWeek.Sunday),"Its first day starts it.");
			Assert.AreEqual((new DateTime(2026,12,14),sunday),ReportPeriods.GetRange(EnumReportPeriod.ThisWeek,sunday,DayOfWeek.Monday),"Its last day ends it.");
			Assert.AreEqual((new DateTime(2028,2,1),new DateTime(2028,2,29)),ReportPeriods.GetRange(EnumReportPeriod.ThisMonth,new DateTime(2028,2,10),DayOfWeek.Sunday),
				"A leap February.");
		}

		[TestMethod]
		public void GetPeriod_AnyOtherRange_IsCustom() {
			Assert.AreEqual(EnumReportPeriod.Custom,ReportPeriods.GetPeriod(new DateTime(2026,12,1),new DateTime(2026,12,18),_today,DayOfWeek.Sunday));
			Assert.AreEqual(EnumReportPeriod.Custom,ReportPeriods.GetPeriod(new DateTime(2026,10,1),new DateTime(2026,10,31),_today,DayOfWeek.Sunday),
				"A whole month that is neither this nor last.");
			Assert.AreEqual(EnumReportPeriod.Custom,ReportPeriods.GetPeriod(new DateTime(2026,12,14),new DateTime(2026,12,20),_today,DayOfWeek.Sunday),
				"A Monday-to-Sunday week where weeks start on Sunday.");
			Assert.AreEqual(EnumReportPeriod.Today,ReportPeriods.GetPeriod(_today.AddHours(9),_today.AddHours(17),_today,DayOfWeek.Sunday),"Times are ignored.");
		}

		[TestMethod]
		public void Step_ByTheRangesOwnLength() {
			DayOfWeek sunday=DayOfWeek.Sunday;
			Assert.AreEqual((new DateTime(2026,12,17),new DateTime(2026,12,17)),ReportPeriods.Step(_today,_today,-1,sunday),"Today back: yesterday.");
			Assert.AreEqual(EnumReportPeriod.Yesterday,ReportPeriods.GetPeriod(new DateTime(2026,12,17),new DateTime(2026,12,17),_today,sunday));
			Assert.AreEqual((new DateTime(2026,12,6),new DateTime(2026,12,12)),ReportPeriods.Step(new DateTime(2026,12,13),new DateTime(2026,12,19),-1,sunday),
				"This week back: last week.");
			Assert.AreEqual((new DateTime(2026,11,1),new DateTime(2026,11,30)),ReportPeriods.Step(new DateTime(2026,12,1),new DateTime(2026,12,31),-1,sunday),
				"A month back: the whole month before, whatever its length.");
			Assert.AreEqual((new DateTime(2027,2,1),new DateTime(2027,2,28)),ReportPeriods.Step(new DateTime(2027,1,1),new DateTime(2027,1,31),1,sunday));
			Assert.AreEqual((new DateTime(2026,7,1),new DateTime(2026,9,30)),ReportPeriods.Step(new DateTime(2026,10,1),new DateTime(2026,12,31),-1,sunday),
				"A quarter by a quarter.");
			Assert.AreEqual((new DateTime(2027,1,1),new DateTime(2027,12,31)),ReportPeriods.Step(new DateTime(2026,1,1),new DateTime(2026,12,31),1,sunday),
				"A year by a year.");
			Assert.AreEqual((new DateTime(2026,12,4),new DateTime(2026,12,13)),ReportPeriods.Step(new DateTime(2026,12,14),new DateTime(2026,12,23),-1,sunday),
				"Ten days by ten days.");
			Assert.AreEqual((new DateTime(2026,12,21),new DateTime(2026,12,27)),ReportPeriods.Step(new DateTime(2026,12,14),new DateTime(2026,12,20),1,sunday),
				"Seven days not starting a week: by seven days, the same.");
			Assert.AreEqual((new DateTime(2026,12,1),new DateTime(2027,1,31)),ReportPeriods.Step(new DateTime(2026,10,1),new DateTime(2026,11,30),1,sunday),
				"Two whole months: by two months.");
			Assert.AreEqual((new DateTime(2026,12,20),new DateTime(2026,12,10)),ReportPeriods.Step(new DateTime(2026,12,20),new DateTime(2026,12,10),1,sunday),
				"A backwards range is left as it is.");
		}

		[TestMethod]
		public void NamedPeriods_InTheBoxesOrder_WithTheirWords() {
			Assert.AreEqual(10,ReportPeriods.GetNamedPeriods().Count);
			Assert.AreEqual(EnumReportPeriod.Today,ReportPeriods.GetNamedPeriods()[0]);
			Assert.AreEqual("Last quarter",ReportPeriods.GetText(EnumReportPeriod.LastQuarter));
			Assert.AreEqual("Custom",ReportPeriods.GetText(EnumReportPeriod.Custom));
		}
	}
}
