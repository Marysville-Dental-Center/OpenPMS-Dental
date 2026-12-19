// RPT-PERIOD (docs/specs/report-periods.md): the periods every report with a date range offers (Today, Yesterday, this or last week, month,
// quarter or year, or a custom range), the range each one is on a given day, the named period a range is, and stepping a range back or forward
// by its own length. Pure: today and the first day of the week are passed in (the week starts as Windows' regional settings start it).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>A report's period, in the order the Period box lists them.</summary>
	public enum EnumReportPeriod {
		Today,
		Yesterday,
		ThisWeek,
		LastWeek,
		ThisMonth,
		LastMonth,
		ThisQuarter,
		LastQuarter,
		ThisYear,
		LastYear,
		///<summary>Any other range: the dates typed or picked.</summary>
		Custom,
	}

	///<summary>The ranges of the report periods and the step of a range (RPT-PERIOD).</summary>
	public static class ReportPeriods {
		///<summary>The words the Period box shows.</summary>
		public static string GetText(EnumReportPeriod period) {
			switch(period) {
				case EnumReportPeriod.Today: return "Today";
				case EnumReportPeriod.Yesterday: return "Yesterday";
				case EnumReportPeriod.ThisWeek: return "This week";
				case EnumReportPeriod.LastWeek: return "Last week";
				case EnumReportPeriod.ThisMonth: return "This month";
				case EnumReportPeriod.LastMonth: return "Last month";
				case EnumReportPeriod.ThisQuarter: return "This quarter";
				case EnumReportPeriod.LastQuarter: return "Last quarter";
				case EnumReportPeriod.ThisYear: return "This year";
				case EnumReportPeriod.LastYear: return "Last year";
				default: return "Custom";
			}
		}

		///<summary>The first and last day of the period on the day today (whole weeks, months, quarters and years, as Open Dental's This Month
		///is the whole month). Custom has no range of its own: today to today.</summary>
		public static (DateTime DateFrom,DateTime DateTo) GetRange(EnumReportPeriod period,DateTime today,DayOfWeek dayOfWeekFirst) {
			today=today.Date;
			switch(period) {
				case EnumReportPeriod.Yesterday:
					return (today.AddDays(-1),today.AddDays(-1));
				case EnumReportPeriod.ThisWeek:
					return Week(StartOfWeek(today,dayOfWeekFirst));
				case EnumReportPeriod.LastWeek:
					return Week(StartOfWeek(today,dayOfWeekFirst).AddDays(-7));
				case EnumReportPeriod.ThisMonth:
					return Months(new DateTime(today.Year,today.Month,1),1);
				case EnumReportPeriod.LastMonth:
					return Months(new DateTime(today.Year,today.Month,1).AddMonths(-1),1);
				case EnumReportPeriod.ThisQuarter:
					return Months(StartOfQuarter(today),3);
				case EnumReportPeriod.LastQuarter:
					return Months(StartOfQuarter(today).AddMonths(-3),3);
				case EnumReportPeriod.ThisYear:
					return Months(new DateTime(today.Year,1,1),12);
				case EnumReportPeriod.LastYear:
					return Months(new DateTime(today.Year-1,1,1),12);
				default:
					return (today,today);
			}
		}

		///<summary>The named period whose range on the day today is exactly dateFrom to dateTo, else Custom. When two names give the same range
		///(never with whole weeks, months, quarters and years apart from Today), the first in the list wins.</summary>
		public static EnumReportPeriod GetPeriod(DateTime dateFrom,DateTime dateTo,DateTime today,DayOfWeek dayOfWeekFirst) {
			foreach(EnumReportPeriod period in GetNamedPeriods()) {
				(DateTime from,DateTime to)=GetRange(period,today,dayOfWeekFirst);
				if(from==dateFrom.Date && to==dateTo.Date) {
					return period;
				}
			}
			return EnumReportPeriod.Custom;
		}

		///<summary>Every period but Custom, in the Period box's order.</summary>
		public static List<EnumReportPeriod> GetNamedPeriods() {
			List<EnumReportPeriod> listPeriods=new List<EnumReportPeriod>();
			foreach(EnumReportPeriod period in Enum.GetValues(typeof(EnumReportPeriod))) {
				if(period!=EnumReportPeriod.Custom) {
					listPeriods.Add(period);
				}
			}
			return listPeriods;
		}

		///<summary>The range moved back (direction -1) or forward (+1) by its own length, read from the range itself: whole calendar months by as
		///many months (a month, a quarter, a year), a whole week (from the first day of the week) by a week, anything else by its number of days
		///(a day for a single day). A range that ends before it starts is returned as it is.</summary>
		public static (DateTime DateFrom,DateTime DateTo) Step(DateTime dateFrom,DateTime dateTo,int direction,DayOfWeek dayOfWeekFirst) {
			dateFrom=dateFrom.Date;
			dateTo=dateTo.Date;
			if(dateTo<dateFrom || direction==0) {
				return (dateFrom,dateTo);
			}
			int sign=Math.Sign(direction);
			int months=GetWholeMonths(dateFrom,dateTo);
			if(months>0) {
				return Months(dateFrom.AddMonths(sign*months),months);
			}
			int days=(dateTo-dateFrom).Days+1;
			if(days==7 && dateFrom.DayOfWeek==dayOfWeekFirst) {
				return Week(dateFrom.AddDays(sign*7));
			}
			return (dateFrom.AddDays(sign*days),dateTo.AddDays(sign*days));
		}

		///<summary>The number of whole calendar months the range is (it starts on the first of a month and ends on the last day of a month),
		///else 0.</summary>
		private static int GetWholeMonths(DateTime dateFrom,DateTime dateTo) {
			if(dateFrom.Day!=1 || dateTo.AddDays(1).Day!=1) {
				return 0;
			}
			return (dateTo.Year-dateFrom.Year)*12+dateTo.Month-dateFrom.Month+1;
		}

		private static DateTime StartOfWeek(DateTime date,DayOfWeek dayOfWeekFirst) {
			int daysBack=((int)date.DayOfWeek-(int)dayOfWeekFirst+7)%7;
			return date.AddDays(-daysBack);
		}

		private static DateTime StartOfQuarter(DateTime date) {
			return new DateTime(date.Year,(date.Month-1)/3*3+1,1);
		}

		private static (DateTime,DateTime) Week(DateTime dateStart) {
			return (dateStart,dateStart.AddDays(6));
		}

		private static (DateTime,DateTime) Months(DateTime dateStart,int months) {
			return (dateStart,dateStart.AddMonths(months).AddDays(-1));
		}
	}
}
