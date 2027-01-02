// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.11 and 4.12): hours and blockouts through the OpenPMS API: a day of the Schedule window saved whole, a week cleared,
// days and weeks copied, and one blockout made, changed, dragged, deleted or copied. The API deletes what a blockout replaces, signals the workstations that show
// either place, and writes the Audit Trail from what it really saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>The days of a week a copy goes by (the specification's ScheduleWeekView).</summary>
	public enum ScheduleWeekView {
		FullWeek,
		WorkWeek,
		Weekend,
	}

	///<summary>Whose hours a schedule window shows and acts on.</summary>
	public sealed class ScheduleScope {
		public List<long> ProvNums { get; }
		public List<long> EmployeeNums { get; }
		public long ClinicNum { get; }
		///<summary>The practice's notes, and the clinic's: for a clear and a copy. A day shows both.</summary>
		public bool HasPracticeNotes { get; set; }
		public bool HasClinicNotes { get; set; }

		public ScheduleScope(IEnumerable<long> enumerableProvNums,IEnumerable<long> enumerableEmployeeNums,long clinicNum) {
			ProvNums=enumerableProvNums.Where(x => x>0).Distinct().ToList();
			EmployeeNums=enumerableEmployeeNums.Where(x => x>0).Distinct().ToList();
			ClinicNum=clinicNum;
		}
	}

	///<summary>What a copy did.</summary>
	public sealed class ScheduleCopied {
		public int CountHolidays { get; internal set; }
	}

	public static class ScheduleSaves {
		///<summary>The questions of hours and blockouts, by the API's codes. A No to any of them saves nothing.</summary>
		public const string AnswerOverlap="ScheduleOverlap";
		///<summary>Whether the hours of the providers are replaced, and whether those go who have nothing in what is copied. The window tells both with its numbers, before the save.</summary>
		public const string AnswerReplace="ScheduleReplace";
		public const string AnswerReplaceMissing="ScheduleReplaceMissing";
		public const string AnswerBlockoutReplace="BlockoutReplace";
		public const string AnswerBlockoutAppointments="BlockoutAppointments";
		private static readonly string[] _arrayItemColumns=new[] { nameof(Schedule.SchedType),nameof(Schedule.ProvNum),nameof(Schedule.EmployeeNum),nameof(Schedule.StartTime),
			nameof(Schedule.StopTime),nameof(Schedule.Status),nameof(Schedule.Note),nameof(Schedule.ClinicNum) };

		#region Hours
		///<summary>Saves the day as Edit Day shows it: listSchedules as they are to be, against listSchedulesOld as the window loaded them. False when nothing differs, and
		///nothing is sent. The window asked about each overlap. Throws ApiPreconditionFailedException when someone else changed the day since it was loaded.</summary>
		public static bool SaveDay(DateTime dateSched,ScheduleScope scheduleScope,List<Schedule> listSchedules,List<Schedule> listSchedulesOld,
			Func<ApiQuestion,string?>? funcAsk)
		{
			return SaveDay(dateSched,scheduleScope,listSchedules,listSchedulesOld,funcAsk,"",out _);
		}

		///<summary>The same. eTagShown: the version of listSchedulesOld when the API gave them, otherwise "": with it nothing is read before the save. scheduleDayBlocks: the day as it is stored then; null when
		///nothing was sent, or when the answer cannot be used, which does not undo the save.</summary>
		public static bool SaveDay(DateTime dateSched,ScheduleScope scheduleScope,List<Schedule> listSchedules,List<Schedule> listSchedulesOld,
			Func<ApiQuestion,string?>? funcAsk,string eTagShown,out ScheduleDayBlocks? scheduleDayBlocks)
		{
			scheduleDayBlocks=null;
			JsonArray jsonArrayItems=new JsonArray();
			bool isChanged=listSchedulesOld.Exists(x => !listSchedules.Exists(y => y.ScheduleNum==x.ScheduleNum));
			foreach(Schedule schedule in listSchedules) {
				Schedule? scheduleOld=schedule.ScheduleNum==0 ? null : listSchedulesOld.Find(x => x.ScheduleNum==schedule.ScheduleNum);
				JsonObject jsonObjectItem=new JsonObject { ["ScheduleNum"]=AppointmentCalls.ToKey(scheduleOld?.ScheduleNum??0) };
				foreach(ApiRowField apiRowField in GetFields(_arrayItemColumns)) {
					if(scheduleOld==null || !ApiRowValues.AreEqual(apiRowField,ApiRowValues.FromField(apiRowField,schedule),ApiRowValues.FromField(apiRowField,scheduleOld))) {
						jsonObjectItem[apiRowField.Column.Name]=ApiRowValues.ToSend(ApiRowTables.Get<Schedule>(),apiRowField,schedule);
					}
				}
				if(scheduleOld==null || !AreOpsEqual(schedule.Ops,scheduleOld.Ops)) {
					jsonObjectItem["OperatoryNums"]=AppointmentCalls.ToArray(schedule.Ops.Distinct());
				}
				isChanged|=jsonObjectItem.Count>1;//more than its key
				jsonArrayItems.Add((JsonNode)jsonObjectItem);
			}
			if(!isChanged) {
				return false;
			}
			JsonObject body=new JsonObject {
				["SchedDate"]=AppointmentCalls.ToDate(dateSched),
				["ProvNums"]=AppointmentCalls.ToArray(scheduleScope.ProvNums),
				["EmployeeNums"]=AppointmentCalls.ToArray(scheduleScope.EmployeeNums),
				["ClinicNum"]=scheduleScope.ClinicNum,
				["Items"]=jsonArrayItems,
				["Answers"]=new JsonObject { [AnswerOverlap]=AppointmentAnswer.Yes },
			};
			ApiResponse<JsonObject> apiResponse=AppointmentCalls.Save<JsonObject>(listSchedules,ApiOperations.SaveScheduleDay,body,funcAsk,null,
				() => ReadDayETag(dateSched,scheduleScope,listSchedulesOld),what:"schedule",eTagShown:eTagShown);
			try {
				scheduleDayBlocks=new ScheduleDayBlocks(ApiOperations.SaveScheduleDay,apiResponse);
			}
			catch(ApiException ex) {
				ApiLog.Write("A day of the schedule is saved, but the answer cannot be used: "+ex.ToLogLine());
			}
			return true;
		}

		private static string ReadDayETag(DateTime dateSched,ScheduleScope scheduleScope,List<Schedule> listSchedulesOld) {
			ScheduleDayBlocks scheduleDayBlocks=ScheduleReads.ReadDay(dateSched,scheduleScope);
			List<Schedule> listStored=scheduleDayBlocks.ListSchedules;
			if(listStored.Count!=listSchedulesOld.Count || listSchedulesOld.Exists(x => !listStored.Exists(y => IsSame(x,y)))) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveScheduleDay,"schedule");
			}
			return scheduleDayBlocks.ETag;
		}

		///<summary>Deletes the hours and notes of the dates, on the days of the view, never a holiday nor a blockout.</summary>
		public static void Clear(DateTime dateStart,DateTime dateEnd,ScheduleScope scheduleScope,ScheduleWeekView scheduleWeekView=ScheduleWeekView.FullWeek) {
			JsonObject body=MakeScope(scheduleScope);
			body["DateStart"]=AppointmentCalls.ToDate(dateStart);
			body["DateEnd"]=AppointmentCalls.ToDate(dateEnd);
			body["View"]=scheduleWeekView.ToString();
			AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.ClearSchedules,body,what:"schedule");
		}

		///<summary>The Schedule window's Paste (repeat null) and Repeat: the day, or the week of the view, from dateStart to dateEnd, put on dateTo. The API asks whether hours
		///are replaced, and whether overlaps are meant.</summary>
		public static ScheduleCopied Copy(DateTime dateStart,DateTime dateEnd,DateTime dateTo,int? repeat,ScheduleWeekView scheduleWeekView,ScheduleScope scheduleScope,
			bool isReplacing,bool isWarningOverlap,Func<ApiQuestion,string?>? funcAsk)
		{
			JsonObject body=MakeScope(scheduleScope);
			body["DateStart"]=AppointmentCalls.ToDate(dateStart);
			body["DateEnd"]=AppointmentCalls.ToDate(dateEnd);
			body["DateTo"]=AppointmentCalls.ToDate(dateTo);
			if(repeat!=null) {
				body["Repeat"]=repeat.Value;
			}
			body["View"]=scheduleWeekView.ToString();
			body["ReplaceExisting"]=isReplacing;
			body["WarnOverlap"]=isWarningOverlap;
			JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.CopySchedules,body,funcAsk,what:"schedule").Value!;
			return new ScheduleCopied { CountHolidays=GetCount(jsonObject,"CountHolidays") };
		}

		private static JsonObject MakeScope(ScheduleScope scheduleScope) {
			return new JsonObject {
				["ProvNums"]=AppointmentCalls.ToArray(scheduleScope.ProvNums),
				["EmployeeNums"]=AppointmentCalls.ToArray(scheduleScope.EmployeeNums),
				["IncludePracticeNotes"]=scheduleScope.HasPracticeNotes,
				["IncludeClinicNotes"]=scheduleScope.HasClinicNotes,
				["ClinicNum"]=scheduleScope.ClinicNum,
			};
		}
		#endregion Hours

		#region One blockout
		///<summary>Adds a blockout; its number is put into it. isPasted: it was copied or cut before. isReplacing: the user agreed that it takes the place of those it
		///overlaps.</summary>
		public static void CreateBlockout(Schedule schedule,bool isPasted,bool isReplacing,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=new JsonObject {
				["SchedDate"]=AppointmentCalls.ToDate(schedule.SchedDate),
				["StartTime"]=AppointmentCalls.ToTime(schedule.StartTime),
				["StopTime"]=AppointmentCalls.ToTime(schedule.StopTime),
				["BlockoutType"]=schedule.BlockoutType,
				["OperatoryNums"]=AppointmentCalls.ToArray(schedule.Ops.Distinct()),
				["Note"]=SetupListCalls.ToText(schedule.Note),
				["Source"]=isPasted ? "Paste" : "Create",
			};
			AddReplacing(body,isReplacing);
			ApiOperation apiOperation=ApiOperations.CreateBlockout;
			JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(schedule,apiOperation,body,funcAsk,isCreating:true,what:"blockout").Value!;
			schedule.ScheduleNum=SetupListsApi.GetLong(jsonObject["ScheduleNum"]);
			if(schedule.ScheduleNum<=0) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"ScheduleNum");
			}
		}

		///<summary>Changes a blockout's times, type, note and operatories. scheduleOld: as the window loaded it; only what differs is sent.</summary>
		public static void UpdateBlockout(Schedule schedule,Schedule scheduleOld,bool isReplacing,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=new JsonObject();
			if(schedule.StartTime!=scheduleOld.StartTime) {
				body["StartTime"]=AppointmentCalls.ToTime(schedule.StartTime);
			}
			if(schedule.StopTime!=scheduleOld.StopTime) {
				body["StopTime"]=AppointmentCalls.ToTime(schedule.StopTime);
			}
			if(schedule.BlockoutType!=scheduleOld.BlockoutType) {
				body["BlockoutType"]=schedule.BlockoutType;
			}
			if(!AreOpsEqual(schedule.Ops,scheduleOld.Ops)) {
				body["OperatoryNums"]=AppointmentCalls.ToArray(schedule.Ops.Distinct());
			}
			if(SetupListCalls.ToText(schedule.Note)!=SetupListCalls.ToText(scheduleOld.Note)) {
				body["Note"]=SetupListCalls.ToText(schedule.Note);
			}
			if(body.Count==0) {
				return;
			}
			AddReplacing(body,isReplacing);
			ApiOperation apiOperation=ApiOperations.UpdateBlockout;
			AppointmentCalls.Save<JsonObject>(schedule,apiOperation,body,funcAsk,AppointmentCalls.Path("ScheduleNum",schedule.ScheduleNum),
				() => ReadBlockETag(scheduleOld,apiOperation),what:"blockout");
		}

		///<summary>A blockout dragged (from opNumFrom to opNumTo) or resized. scheduleOld: as it is stored. answers: the questions the schedule asked itself.</summary>
		public static void MoveBlockout(Schedule schedule,Schedule scheduleOld,bool isResize,long opNumFrom,long opNumTo,IReadOnlyDictionary<string,string> answers,
			Func<ApiQuestion,string?>? funcAsk)
		{
			JsonObject body=new JsonObject { ["Kind"]=isResize ? "Resize" : "Move" };
			if(isResize) {
				body["StopTime"]=AppointmentCalls.ToTime(schedule.StopTime);
			}
			else {
				body["SchedDate"]=AppointmentCalls.ToDate(schedule.SchedDate);
				body["StartTime"]=AppointmentCalls.ToTime(schedule.StartTime);
				if(opNumFrom!=opNumTo) {
					body["OperatoryNumFrom"]=opNumFrom;
					body["OperatoryNumTo"]=opNumTo;
				}
			}
			if(answers.Count>0) {
				body["Answers"]=AppointmentCalls.ToAnswers(answers);
			}
			ApiOperation apiOperation=ApiOperations.MoveBlockout;
			AppointmentCalls.Save<JsonObject>(schedule,apiOperation,body,funcAsk,AppointmentCalls.Path("ScheduleNum",scheduleOld.ScheduleNum),
				() => ReadBlockETag(scheduleOld,apiOperation),what:"blockout");
		}

		public static void DeleteBlockout(Schedule schedule,bool isCut) {
			ApiOperation apiOperation=ApiOperations.DeleteBlockout;
			AppointmentCalls.Save<ApiEmpty>(schedule,apiOperation,new JsonObject { ["Source"]=isCut ? "Cut" : "Delete" },null,
				AppointmentCalls.Path("ScheduleNum",schedule.ScheduleNum),() => ReadBlockETag(schedule,apiOperation),what:"blockout");
		}

		///<summary>A blockout copied to the clipboard: only its line in the Audit Trail.</summary>
		public static void LogBlockoutCopied(long scheduleNum) {
			AppointmentCalls.Save<ApiEmpty>(new object(),ApiOperations.LogBlockoutCopied,null,null,AppointmentCalls.Path("ScheduleNum",scheduleNum),what:"blockout");
		}

		private static void AddReplacing(JsonObject body,bool isReplacing) {
			if(isReplacing) {
				body["Answers"]=new JsonObject { [AnswerBlockoutReplace]=AppointmentAnswer.Yes };
			}
		}
		#endregion One blockout

		#region Many blockouts
		///<summary>Clears the day's blockouts: of one operatory (opNum above 0), of one clinic (clinicNum 0 or above), or all. Only the kinds the user may delete go. Returns how
		///many were left for that.</summary>
		public static int ClearBlockouts(DateTime dateClear,long opNum=0,long clinicNum=-1) {
			JsonObject body=new JsonObject { ["SchedDate"]=AppointmentCalls.ToDate(dateClear) };
			if(opNum>0) {
				body["OperatoryNum"]=opNum;
			}
			else if(clinicNum>=0) {
				body["ClinicNum"]=clinicNum;
			}
			return GetCount(AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.ClearBlockouts,body,what:"blockout").Value!,"CountSkipped");
		}

		///<summary>Pastes a day's or a week's blockouts of an appointment view (apptViewNum 0 for none, with the clinic shown), repeat times.</summary>
		public static void CopyBlockouts(long apptViewNum,long clinicNum,DateTime dateStart,DateTime dateEnd,DateTime dateTo,int repeat,bool isWeekendIncluded,bool isReplacing) {
			JsonObject body=new JsonObject {
				["ApptViewNum"]=AppointmentCalls.ToKey(Math.Max(apptViewNum,0)),
				["ClinicNum"]=clinicNum,
				["DateStart"]=AppointmentCalls.ToDate(dateStart),
				["DateEnd"]=AppointmentCalls.ToDate(dateEnd),
				["DateTo"]=AppointmentCalls.ToDate(dateTo),
				["Repeat"]=repeat,
				["IncludeWeekends"]=isWeekendIncluded,
				["ReplaceExisting"]=isReplacing,
			};
			AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.CopyBlockouts,body,what:"blockout");
		}
		#endregion Many blockouts

		#region Compare
		private static IEnumerable<ApiRowField> GetFields(string[] arrayColumns) {
			return ApiRowTables.Get<Schedule>().Fields.Where(x => arrayColumns.Contains(x.Column.Name));
		}

		private static bool AreOpsEqual(List<long> listOps,List<long> listOpsOther) {
			return listOps.Where(x => x>0).Distinct().OrderBy(x => x).SequenceEqual(listOpsOther.Where(x => x>0).Distinct().OrderBy(x => x));
		}

		///<summary>Whether the API has the block as the program loaded it.</summary>
		private static bool IsSame(Schedule schedule,JsonObject jsonObjectStored,string operationId) {
			return ApiRowTables.Get<Schedule>().Fields.Where(x => !x.IsStamp).All(x => ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,schedule),
					ApiRowValues.FromAnswer(x,jsonObjectStored,operationId)))
				&& AreOpsEqual(schedule.Ops,AppointmentCalls.GetNums(jsonObjectStored,"OperatoryNums",operationId));
		}

		private static bool IsSame(Schedule schedule,Schedule scheduleStored) {
			return ApiRowTables.Get<Schedule>().Fields.Where(x => !x.IsStamp).All(x => ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,schedule),ApiRowValues.FromField(x,scheduleStored)))
				&& AreOpsEqual(schedule.Ops,scheduleStored.Ops);
		}

		private static string ReadBlockETag(Schedule scheduleOld,ApiOperation apiOperationSave) {
			ApiOperation apiOperation=ApiOperations.GetScheduleBlock;
			ApiResponse<JsonObject> apiResponse=AppointmentCalls.Read(apiOperation,AppointmentCalls.Path("ScheduleNum",scheduleOld.ScheduleNum));
			return IsSame(scheduleOld,apiResponse.Value!,apiOperation.OperationId) ? apiResponse.ETag
				: throw SetupListCalls.MakeChangedElsewhere(apiOperationSave,"blockout");
		}

		private static int GetCount(JsonObject jsonObject,string name) {
			return checked((int)SetupListsApi.GetLong(jsonObject[name]));
		}
		#endregion Compare
	}
}
