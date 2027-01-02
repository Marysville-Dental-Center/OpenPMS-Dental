// READS-APPT (docs/port-notes/READS-APPT.md, J and part 6): the calendar of the Schedule window and the day of Edit Day through the OpenPMS API. The answers have facts; the lines are written by the code that writes
// them from the database (Schedules.MakePeriodTable).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>What the calendar is asked for: the days, and whose hours and notes. It opens nothing of a patient.</summary>
	public sealed class ScheduleCalendarQuestion:ApiListQuestion {
		///<summary>The API refuses more.</summary>
		public const int DAYS_MAX=1100;
		public DateTime DateFrom { get; }
		public DateTime DateTo { get; }
		private readonly bool _isAnybody;

		///<param name="isInClinicOnly">Only what is in an operatory of the clinic (Show Clinic Schedules).</param>
		public ScheduleCalendarQuestion(DateTime dateFrom,DateTime dateTo,ScheduleScope scheduleScope,bool isInClinicOnly)
			:base(ApiOperations.GetScheduleMonth,MakeParameters(dateFrom,dateTo,scheduleScope,isInClinicOnly),dateFrom,dateTo)
		{
			DateFrom=dateFrom;
			DateTo=dateTo;
			_isAnybody=(scheduleScope.ProvNums.Count>0 || scheduleScope.EmployeeNums.Count>0 || scheduleScope.HasPracticeNotes || HasClinicNotes(scheduleScope))
				&& !(isInClinicOnly && scheduleScope.ClinicNum<0);
		}

		///<summary>With no clinic chosen (-1) there are none; the API takes a missing clinic for every one.</summary>
		private static bool HasClinicNotes(ScheduleScope scheduleScope) {
			return scheduleScope.HasClinicNotes && scheduleScope.ClinicNum>=0;
		}

		private static IEnumerable<(string,string?)> MakeParameters(DateTime dateFrom,DateTime dateTo,ScheduleScope scheduleScope,bool isInClinicOnly) {
			yield return ("DateFrom",AppointmentCalls.ToDate(dateFrom));
			yield return ("DateTo",AppointmentCalls.ToDate(dateTo));
			yield return ("ProvNums",string.Join(",",scheduleScope.ProvNums.Select(AppointmentCalls.ToText)));
			yield return ("EmployeeNums",string.Join(",",scheduleScope.EmployeeNums.Select(AppointmentCalls.ToText)));
			yield return ("WithPracticeNotes",scheduleScope.HasPracticeNotes ? "true" : "");
			yield return ("WithClinicNotes",HasClinicNotes(scheduleScope) ? "true" : "");
			yield return ("ClinicNum",AppointmentLists.ToNum(scheduleScope.ClinicNum));
			yield return ("InClinicOnly",isInClinicOnly && scheduleScope.ClinicNum>0 ? "true" : "");
		}

		///<summary>Whether the days are too many to ask for.</summary>
		public static bool IsTooLong(DateTime dateFrom,DateTime dateTo) {
			return (dateTo.Date-dateFrom.Date).Days>=DAYS_MAX;
		}

		///<summary>Nobody and no notes are chosen, or no day: the calendar is empty without a question.</summary>
		public bool IsEmpty => !_isAnybody || DateTo<DateFrom || DateTo.Year<1880;

		///<summary>The calendar without hours and notes.</summary>
		public ScheduleCalendar MakeEmpty() {
			return new ScheduleCalendar(this,new List<SchedulePeriodRow>());
		}
	}

	///<summary>What the Schedule window draws.</summary>
	public sealed class ScheduleCalendar {
		public ScheduleCalendarQuestion Question { get; }
		///<summary>As Schedules.GetPeriod: 7 columns, a row for each week.</summary>
		public DataTable Table { get; }
		///<summary>What the table is made of.</summary>
		public IReadOnlyList<SchedulePeriodRow> ListRows { get; }

		internal ScheduleCalendar(ScheduleCalendarQuestion scheduleCalendarQuestion,List<SchedulePeriodRow> listRows) {
			Question=scheduleCalendarQuestion;
			ListRows=listRows;
			Table=Schedules.MakePeriodTable(scheduleCalendarQuestion.DateFrom,scheduleCalendarQuestion.DateTo,listRows);
		}
	}

	///<summary>A day as Edit Day works with it: the blocks with their operatories, and the version of all of them.</summary>
	public sealed class ScheduleDayBlocks {
		public List<Schedule> ListSchedules { get; }
		public string ETag { get; }

		internal ScheduleDayBlocks(ApiOperation apiOperation,ApiResponse<JsonObject> apiResponse) {
			if(apiResponse.ETag=="" || !(apiResponse.Value!["Items"] is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag or Items");
			}
			ETag=apiResponse.ETag;
			ListSchedules=AppointmentPeriodTables.ReadRows<Schedule>(jsonArray,apiOperation.OperationId);
			for(int i=0;i<ListSchedules.Count;i++) {
				ListSchedules[i].Ops=AppointmentCalls.GetNums((JsonObject)jsonArray[i]!,"OperatoryNums",apiOperation.OperationId);
			}
		}
	}

	///<summary>The rows of the practice alone, its holidays and notes: neither the hours of providers and employees nor blockouts and ASAP slots. The generated filter leaves out SchedType, which no index of the
	///database serves; the list takes it too.</summary>
	public sealed class PracticeDaysFilter:ApiRowFilter<Schedule> {
		public DateTime DateStart { get; set; }
		public DateTime DateEnd { get; set; }

		public override void Fill(ApiRowQuery apiRowQuery) {
			new ScheduleFilter { DateStart=DateStart,DateEnd=DateEnd,ProvNum=0,EmployeeNum=0,BlockoutType=0 }.Fill(apiRowQuery);
			apiRowQuery.Add<ScheduleType>(nameof(Schedule.SchedType),ScheduleType.Practice,ApiRowTables._enumScheduleType);
		}
	}

	///<summary>Everything here throws ApiException for an answer that cannot be used, or for none.</summary>
	public static class ScheduleReads {
		public static ScheduleCalendar ReadCalendar(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.GetScheduleMonth;
			ScheduleCalendarQuestion scheduleCalendarQuestion=(ScheduleCalendarQuestion)apiListQuestion;
			ScheduleMonth scheduleMonth;
			try {
				scheduleMonth=jsonObject.Deserialize<ScheduleMonth>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"a row");//the reason could quote a value
			}
			List<SchedulePeriodRow> listRows=new List<SchedulePeriodRow>();
			foreach(ScheduleMonthRow scheduleMonthRow in scheduleMonth.Items) {
				DateTime dateSched=scheduleMonthRow.SchedDate.ToDateTime(TimeOnly.MinValue);
				if(dateSched<scheduleCalendarQuestion.DateFrom || dateSched>scheduleCalendarQuestion.DateTo) {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(ScheduleMonthRow.SchedDate));
				}
				long provNum=scheduleMonthRow.ProvNum??0;
				long employeeNum=scheduleMonthRow.EmployeeNum??0;
				listRows.Add(new SchedulePeriodRow {
					SchedDate=dateSched,
					SchedType=AppointmentLists.ReadEnum<ScheduleType>(scheduleMonthRow.SchedType,apiOperation,nameof(ScheduleMonthRow.SchedType)),
					Status=AppointmentLists.ReadEnum<SchedStatus>(scheduleMonthRow.Status,apiOperation,nameof(ScheduleMonthRow.Status)),
					ProvNum=provNum,
					ProvAbbr=provNum==0 ? "" : Providers.GetAbbr(provNum),
					EmployeeNum=employeeNum,
					EmployeeFName=(employeeNum==0 ? null : Employees.GetEmp(employeeNum))?.FName??"",
					ClinicNum=scheduleMonthRow.ClinicNum??0,
					TimeStart=ReadTime(scheduleMonthRow.StartTime,apiOperation,nameof(ScheduleMonthRow.StartTime)),
					TimeStop=ReadTime(scheduleMonthRow.StopTime,apiOperation,nameof(ScheduleMonthRow.StopTime)),
					Note=scheduleMonthRow.Note,
				});
			}
			return new ScheduleCalendar(scheduleCalendarQuestion,listRows);
		}

		///<summary>The rows of the days that a copy reads and fills, each once. The notes come whatever the boxes say: a holiday there has to be told. It waits for the answers, one for each 1,100 days.</summary>
		public static List<SchedulePeriodRow> ReadRows(IEnumerable<DateTime> enumerableDates,ScheduleScope scheduleScope) {
			List<DateTime> listDates=enumerableDates.Distinct().OrderBy(x => x).ToList();
			ScheduleScope scheduleScopeNotes=new ScheduleScope(scheduleScope.ProvNums,scheduleScope.EmployeeNums,scheduleScope.ClinicNum) { HasPracticeNotes=true,HasClinicNotes=true };
			List<SchedulePeriodRow> listRows=new List<SchedulePeriodRow>();
			for(int i=0;i<listDates.Count;) {
				DateTime dateFrom=listDates[i];
				int last=listDates.FindLastIndex(x => !ScheduleCalendarQuestion.IsTooLong(dateFrom,x));
				ScheduleCalendarQuestion scheduleCalendarQuestion=new ScheduleCalendarQuestion(dateFrom,listDates[last],scheduleScopeNotes,isInClinicOnly:false);
				listRows.AddRange(ReadCalendar(scheduleCalendarQuestion,AppointmentCalls.Send<JsonObject>(scheduleCalendarQuestion.MakeCall()).Value!).ListRows);
				i=last+1;
			}
			return listRows;
		}

		private static TimeSpan ReadTime(string text,ApiOperation apiOperation,string name) {
			return TimeSpan.TryParse(text,System.Globalization.CultureInfo.InvariantCulture,out TimeSpan timeSpan) ? timeSpan : throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,name);
		}

		///<summary>The hours and notes of the people, the practice's notes and holidays, and the clinic's (every clinic's for clinic 0). It waits for the answer.</summary>
		public static ScheduleDayBlocks ReadDay(DateTime dateSched,ScheduleScope scheduleScope) {
			ApiOperation apiOperation=ApiOperations.GetScheduleDay;
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
				new KeyValuePair<string,string>("SchedDate",AppointmentCalls.ToDate(dateSched)),
				new KeyValuePair<string,string>("ClinicNum",AppointmentCalls.ToText(scheduleScope.ClinicNum)),
			};
			if(scheduleScope.ProvNums.Count>0) {
				listQuery.Add(new KeyValuePair<string,string>("ProvNums",string.Join(",",scheduleScope.ProvNums.Select(AppointmentCalls.ToText))));
			}
			if(scheduleScope.EmployeeNums.Count>0) {
				listQuery.Add(new KeyValuePair<string,string>("EmployeeNums",string.Join(",",scheduleScope.EmployeeNums.Select(AppointmentCalls.ToText))));
			}
			return new ScheduleDayBlocks(apiOperation,AppointmentCalls.Send<JsonObject>(new ApiCall(apiOperation) { Query=listQuery }));
		}
	}
}
