// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, 4.1 and 4.3 to 4.5): the time clock through the OpenPMS API: a punch, the corrections of a time card, the
// calculations, employees, pay periods and time card rules.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TimeClock {
	///<summary>The area's calls. Each throws ApiException.</summary>
	public static class TimeClockCalls {
		public static AreaCalls Area { get; }=new AreaCalls(ApiArea.TimeClock,"time cards, employees and pay periods are");

		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return Area.IsRouted();
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API.</summary>
		public static bool IsOn() {
			return Area.IsOn();
		}

		public static void CheckDirect(string method) {
			Area.CheckDirect(method);
		}
	}

	public static class TimeClockSaves {
		///<summary>A calculation answers once every employee is done.</summary>
		private static readonly TimeSpan _timeoutCalculation=TimeSpan.FromMinutes(10);

		#region Corrections
		///<summary>Save of Edit Clock Event: what differs from clockEventOld, the row as the window loaded it; refused when someone else changed it since, a clock-out made meanwhile
		///too. The API sets the time the second time was entered, writes the log and the employee's status. isFutureConfirmed: the user agreed to a clock-out ahead of
		///time.</summary>
		public static void UpdateClockEvent(ClockEvent clockEvent,ClockEvent clockEventOld,bool isFutureConfirmed) {
			ApiRowTable apiRowTable=ApiRowTables.Get<ClockEvent>();
			JsonObject jsonObjectBody=new JsonObject();
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Update))) {
				if(!ApiRowValues.AreEqual(apiRowField,ApiRowValues.FromField(apiRowField,clockEvent),ApiRowValues.FromField(apiRowField,clockEventOld))) {
					jsonObjectBody[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,clockEvent);
				}
			}
			if(jsonObjectBody.Count==0) {
				return;
			}
			if(isFutureConfirmed) {
				jsonObjectBody["Answers"]=new JsonObject { ["future_clock_out"]="Yes" };
			}
			TimeClockCalls.Area.Save<JsonObject>(clockEvent,apiRowTable.Update!,jsonObjectBody,SetupListCalls.Path(apiRowTable.Key,clockEvent.ClockEventNum),
				() => TimeClockCalls.Area.ReadETag(clockEvent,clockEventOld,"clock event"),what:"clock event");
		}

		///<summary>The note of the pay period on an employee's time card. timeAdjust: its row, or a new one at the period's first day, with the note as the window showed it. Throws ApiFieldsChangedException when
		///somebody else wrote another one since.</summary>
		public static void SavePayPeriodNote(TimeAdjust timeAdjust,string note) {
			PayPeriod payPeriod=PayPeriods.GetFirstOrDefault(x => x.DateStart.Date==timeAdjust.TimeEntry.Date)
				??throw new ODException(Lans.g("FormTimeCard","The pay period was deleted on another computer. The note was not saved."));
			JsonObject ToBody(string? text) {
				return new JsonObject { [nameof(SetPayPeriodNoteRequest.EmployeeNum)]=timeAdjust.EmployeeNum,[nameof(SetPayPeriodNoteRequest.Note)]=text??"" };
			}
			ChangedWhole.Save(ApiOperations.SetPayPeriodNote,"note",ToBody(note),ToBody(timeAdjust.Note),() => ToBody(TimeClockReads.GetPayPeriodNote(timeAdjust.EmployeeNum,payPeriod)),body => {
				PayPeriodNote payPeriodNote=TimeClockCalls.Area.Save<PayPeriodNote>(timeAdjust,ApiOperations.SetPayPeriodNote,body,SetupListCalls.Path("PayPeriodNum",payPeriod.PayPeriodNum)).Value!;
				note=payPeriodNote.Note;
				timeAdjust.TimeAdjustNum=payPeriodNote.TimeAdjustNum??0;
			},(name,value) => timeAdjust.Note=(string?)value??"");
			timeAdjust.Note=note;
		}
		#endregion Corrections

		#region Calculations
		///<summary>Calc Daily (isWeekly false) or Calc Weekly for these employees, each on their own. Returns what has to be corrected before the others can be calculated, one
		///text for each employee, in the program's words.</summary>
		public static List<string> Calculate(List<long> listEmployeeNums,DateTime dateStart,DateTime dateStop,bool isWeekly) {
			List<string> listErrors=new List<string>();
			foreach(long[] arrayEmployeeNums in listEmployeeNums.Distinct().Chunk(1000)) {
				ClockEventTimecardList clockEventTimecardList=TimeClockCalls.Area.Save<ClockEventTimecardList>(new object(),ApiOperations.CalculateClockEventOvertime,
					new CalculateClockEventOvertimeRequest { DateStart=DateOnly.FromDateTime(dateStart),DateEnd=DateOnly.FromDateTime(dateStop),EmployeeNums=arrayEmployeeNums.ToList(),
						Parts=new List<string> { isWeekly ? "Weekly" : "Daily" } },timeout:_timeoutCalculation).Value!;
				listErrors.AddRange((clockEventTimecardList.Results??new List<ClockEventTimecardListResultsItem>()).Where(x => x.Result=="Errors").Select(x => x.Message??""));
			}
			return listErrors;
		}

		///<summary>Clear Auto or Clear Manual, with the log lines.</summary>
		public static void Clear(List<long> listEmployeeNums,DateTime dateStart,DateTime dateStop,bool isAuto) {
			foreach(long[] arrayEmployeeNums in listEmployeeNums.Distinct().Chunk(1000)) {
				TimeClockCalls.Area.Save<ClockEventsCleared>(new object(),ApiOperations.ClearClockEventCalculations,new ClearClockEventCalculationsRequest {
					DateStart=DateOnly.FromDateTime(dateStart),DateEnd=DateOnly.FromDateTime(dateStop),EmployeeNums=arrayEmployeeNums.ToList(),Which=isAuto ? "Auto" : "Manual" },
					timeout:_timeoutCalculation);
			}
		}
		#endregion Calculations

		#region Setup
		///<summary>As it is stored: the program reads employees from the database and so has no ETag of one. Throws ApiException, status 409, for one with clock events, time
		///adjustments or a user.</summary>
		public static void DeleteEmployee(long employeeNum) {
			TimeClockCalls.Area.Save<ApiEmpty>(new object(),ApiOperations.DeleteEmployee,null,SetupListCalls.Path("EmployeeNum",employeeNum),() => "*");
		}

		///<summary>Delete All: those that nothing uses; the others stay.</summary>
		public static void DeleteUnusedEmployees(List<long> listEmployeeNums) {
			foreach(long[] arrayEmployeeNums in listEmployeeNums.Chunk(1000)) {
				TimeClockCalls.Area.Save<EmployeesDeleted>(new object(),ApiOperations.DeleteUnusedEmployees,new DeleteUnusedEmployeesRequest { EmployeeNums=arrayEmployeeNums.ToList() },
					timeout:_timeoutCalculation);
			}
		}

		///<summary>Generate Many: the periods with the settings they were made with, all or none.</summary>
		public static void CreatePayPeriods(List<PayPeriod> listPayPeriods,PayPeriodSettings payPeriodSettings) {
			TimeClockCalls.Area.Save<PayPeriodsSaved>(listPayPeriods,ApiOperations.CreatePayPeriods,new CreatePayPeriodsRequest { Settings=payPeriodSettings,
				Items=listPayPeriods.Select(x => new PayPeriodCreate { DateStart=ToDate(x.DateStart),DateStop=ToDate(x.DateStop),DatePaycheck=ToDate(x.DatePaycheck) }).ToList() },
				isCreating:true);
		}

		private static DateOnly? ToDate(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		public static void DeletePayPeriods(List<long> listPayPeriodNums) {
			TimeClockCalls.Area.Save<ApiEmpty>(new object(),ApiOperations.DeletePayPeriods,new DeletePayPeriodsRequest { PayPeriodNums=listPayPeriodNums,
				ETags=Rows.ShownRecords.GetETags<OpenPmsDentalBusiness.PayPeriod>(ApiOperations.DeletePayPeriods,"pay period",listPayPeriodNums) });
		}

		///<summary>The same rule for each of these rows' employees; 0, which is alone, is everyone.</summary>
		public static void CreateTimeCardRules(List<TimeCardRule> listTimeCardRules) {
			ApiRowTable apiRowTable=ApiRowTables.Get<TimeCardRule>();
			JsonObject jsonObjectRule=new JsonObject();
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create) && x.Column.Name!=nameof(TimeCardRule.EmployeeNum))) {
				jsonObjectRule[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,listTimeCardRules[0]);
			}
			TimeClockCalls.Area.Save<TimeCardRulesSaved>(listTimeCardRules,ApiOperations.CreateTimeCardRules,new JsonObject { ["Rule"]=jsonObjectRule,
				["EmployeeNums"]=new JsonArray(listTimeCardRules.Where(x => x.EmployeeNum!=0).Select(x => (JsonNode?)JsonValue.Create(x.EmployeeNum)).ToArray()) },isCreating:true);
		}

		public static void DeleteTimeCardRules(List<long> listTimeCardRuleNums) {
			TimeClockCalls.Area.Save<ApiEmpty>(new object(),ApiOperations.DeleteTimeCardRules,new DeleteTimeCardRulesRequest { TimeCardRuleNums=listTimeCardRuleNums });
		}
		#endregion Setup
	}
}
