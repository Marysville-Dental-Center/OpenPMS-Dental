// Routine maintenance, round 2 (docs/specs/routine-maintenance-2.md, section 4): reads the schedules and the Work days setting into a
// MaintWorkCalendar, and saves the setting.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using CodeBase;
using DataConnectionBase;
using MySqlConnector;

namespace OpenPmsDentalBusiness {
	///<summary>The work days of maintenance due dates: days with an open provider or employee schedule, practice holidays (clinic 0) and the Work
	///days setting (forksetting MaintWorkWeekdays, Monday to Friday until it is changed).</summary>
	public static class MaintWorkDays {
		///<summary>The forksetting key of the Work days setting: weekday bits as in maintitem.Weekdays, invariant integer.</summary>
		public const string KEY_WEEKDAYS="MaintWorkWeekdays";
		///<summary>How far back from today the schedules are read.</summary>
		public const int DAYS_READ_BACK=400;
		///<summary>How far ahead of today the schedules are read.</summary>
		public const int DAYS_READ_AHEAD=800;

		///<summary>The Work days setting, from the cache; the default (Monday to Friday) when it was never changed.</summary>
		public static int GetWeekdays() {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Maintenance)) {
				return Api.ApiMaintenance.GetWeekdays();
			}
			return MaintWorkCalendar.ParseWeekdays(ForkSettings.GetCachedOrDefault(KEY_WEEKDAYS,null));
		}

		///<summary>Saves the Work days setting under MaintenanceSetup with its audit entry (MaintAudit.GetTextWorkDaysChanged). Throws an
		///ApplicationException, saving nothing, for an empty mask or without the permission (ForkSettings.Save checks it).</summary>
		public static void SaveWeekdays(int weekdays) {
			Meth.NoCheckMiddleTierRole();
			if((weekdays & MaintSchedules.WEEKDAYS_ALL)==0 || (weekdays & ~MaintSchedules.WEEKDAYS_ALL)!=0) {
				throw new ApplicationException(Lans.g("MaintWorkDays","Please check at least one work day."));
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Maintenance)) {
				Api.ApiMaintenance.SaveWeekdays(weekdays);//The API writes the audit entry and signals the workstations.
				return;
			}
			int weekdaysOld=GetWeekdays();
			ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=KEY_WEEKDAYS,SettingValue=MaintWorkCalendar.FormatWeekdays(weekdays) } },
				EnumPermType.MaintenanceSetup,MaintAudit.GetTextWorkDaysChanged(weekdaysOld,weekdays));
		}

		///<summary>The work-day calendar around dateToday (the server's date): the schedules from DAYS_READ_BACK days before to DAYS_READ_AHEAD days
		///after, and the Work days setting. One query.</summary>
		public static MaintWorkCalendar GetCalendar(DateTime dateToday) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Maintenance)) {
				return Api.ApiMaintenance.GetCalendar(dateToday.Date.AddDays(-DAYS_READ_BACK),dateToday.Date.AddDays(DAYS_READ_AHEAD));
			}
			DataTable table=GetScheduleDays(dateToday.Date.AddDays(-DAYS_READ_BACK),dateToday.Date.AddDays(DAYS_READ_AHEAD));
			List<DateTime> listScheduled=new List<DateTime>();
			List<DateTime> listHolidays=new List<DateTime>();
			foreach(DataRow row in table.Rows) {
				//The date as yyyy-MM-dd text (DATE_FORMAT): the same however the driver or the Middle Tier hands dates over.
				if(!DateTime.TryParseExact(row["SchedDay"].ToString(),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
					System.Globalization.DateTimeStyles.None,out DateTime date))
				{
					continue;
				}
				if(PIn.Int(row["SchedType"].ToString())==(int)ScheduleType.Practice) {
					listHolidays.Add(date);
				}
				else {
					listScheduled.Add(date);
				}
			}
			return new MaintWorkCalendar(listScheduled,listHolidays,GetWeekdays());
		}

		///<summary>One row per day and kind in the range (SchedDay as yyyy-MM-dd): SchedType 1 or 3 for a day with an open provider or employee schedule, 0 for a practice
		///holiday (Practice schedule, Status Holiday, ClinicNum 0; a clinic's own holiday does not move maintenance, which belongs to the whole
		///practice).</summary>
		public static DataTable GetScheduleDays(DateTime dateFrom,DateTime dateTo) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateFrom,dateTo);
			}
			DataTable table=new DataTable();
			using(MySqlConnection mySqlConnection=DbConnectionSecurity.NewMySqlConnection(DataConnection.GetCurrentConnectionString())) {
				mySqlConnection.Open();
				//Value set by name: new MySqlParameter(name,0) would take the constant 0 as a MySqlDbType and send no value.
				using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT DATE_FORMAT(SchedDate,'%Y-%m-%d') AS SchedDay,SchedType FROM schedule "
					+"WHERE SchedDate BETWEEN @from AND @to "
					+"AND ((SchedType IN (@typeProv,@typeEmp) AND Status=@statusOpen) "
					+"OR (SchedType=@typePractice AND Status=@statusHoliday AND ClinicNum=0)) "
					+"GROUP BY SchedDate,SchedType",mySqlConnection))
				{
					mySqlCommand.Parameters.Add(new MySqlParameter { ParameterName="@from",Value=dateFrom.Date });
					mySqlCommand.Parameters.Add(new MySqlParameter { ParameterName="@to",Value=dateTo.Date });
					mySqlCommand.Parameters.Add(new MySqlParameter { ParameterName="@typeProv",Value=(int)ScheduleType.Provider });
					mySqlCommand.Parameters.Add(new MySqlParameter { ParameterName="@typeEmp",Value=(int)ScheduleType.Employee });
					mySqlCommand.Parameters.Add(new MySqlParameter { ParameterName="@typePractice",Value=(int)ScheduleType.Practice });
					mySqlCommand.Parameters.Add(new MySqlParameter { ParameterName="@statusOpen",Value=(int)SchedStatus.Open });
					mySqlCommand.Parameters.Add(new MySqlParameter { ParameterName="@statusHoliday",Value=(int)SchedStatus.Holiday });
					using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader()) {
						table.Load(mySqlDataReader);
					}
				}
			}
			return table;
		}
	}
}
