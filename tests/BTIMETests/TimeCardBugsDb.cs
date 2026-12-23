// The scratch database and the time cards of the tests of BUGS-TIME (docs/port-notes/BUGS-TIME.md): the current reference schema on the local
// MariaDB, dropped at the end, and synthetic employees only. The tests are skipped (inconclusive) when no server answers at 127.0.0.1:3306 as
// root with a blank password, or when BTIME_TEST_DB=skip.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace BTIMETests {
	///<summary>Time cards as a manager reads them: spans, breaks and adjustments put in, the calculation run, and the card written out as text.
	///The pay period is Monday 3/2/2026 to Sunday 3/15/2026; weeks start on Sunday.</summary>
	public static class TimeCardBugsDb {
		private const string SERVER="127.0.0.1";
		private const string CONNECTION="Server="+SERVER+";Port=3306;User ID=root;Password=;Connection Timeout=15";
		private static readonly string _dbName="btimeb_"+DateTime.UtcNow.ToString("yyMMddHHmmss",CultureInfo.InvariantCulture)+"_"
			+Environment.ProcessId+"_"+new Random().Next(1000,10000);
		private static bool _isTried;
		private static bool _isBuilt;
		private static string? _skipReason;
		public static readonly DateTime DateStart=new DateTime(2026,3,2);
		public static readonly DateTime DateStop=new DateTime(2026,3,15);

		///<summary>Call from [TestInitialize]: the database, empty but for the preferences the time cards read.</summary>
		public static void Begin() {
			if(!_isTried) {
				_isTried=true;
				Build();
			}
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			new DataConnection().SetDb(SERVER,_dbName,"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa(SERVER));
			Security.CurUser=new Userod { UserNum=1,UserName="Synthetic" };
			foreach(string table in new[] { "employee","clockevent","timeadjust","timecardrule","payperiod","securitylog","preference","dashboardar" }) {
				DataCore.NonQ("DELETE FROM "+table);
			}
			foreach(string pref in new[] { "RandomPrimaryKeys=0","LocalTimeOverridesServerTime=0","TimeCardsUseDecimalInsteadOfColon=0","TimeCardShowSeconds=0",
				"TimeCardOvertimeFirstDayOfWeek=0","TimeCardsMakesAdjustmentsForOverBreaks=1","EasyNoClinics=1","AgingProcLifo=0","PayPlansBillInAdvanceDays=0",
				"PayPlansVersion=1","PayPlanItemDateShowProc=0" })
			{
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES('"+pref.Replace("=","','")+"')");
			}
			Cache.Refresh(InvalidType.Prefs,InvalidType.Employees,InvalidType.TimeCardRules);
		}

		private static void Build() {
			if(Environment.GetEnvironmentVariable("BTIME_TEST_DB")=="skip") {
				_skipReason="BTIME_TEST_DB=skip";
				return;
			}
			try {
				using MySqlConnection connection=new MySqlConnection(DevDbTls.Apply(CONNECTION));
				connection.Open();
				Exec(connection,"CREATE DATABASE `"+_dbName+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
				_isBuilt=true;
			}
			catch(MySqlException ex) {
				_skipReason="No scratch MariaDB database: "+ex.GetBaseException().Message;
				return;
			}
			//The server answers, so from here on a failure is a real failure, not a reason to skip.
			using MySqlConnection connectionDb=new MySqlConnection(DevDbTls.Apply(CONNECTION+";Database="+_dbName));
			connectionDb.Open();
			foreach(SchemaTable table in SchemaVerifier.GetReference().Tables) {
				Exec(connectionDb,table.ToDdl());
			}
		}

		///<summary>Drops the scratch database. Called once, when the assembly's tests are done.</summary>
		public static void Drop() {
			if(!_isBuilt) {
				return;
			}
			try {
				using MySqlConnection connection=new MySqlConnection(DevDbTls.Apply(CONNECTION));
				connection.Open();
				Exec(connection,"DROP DATABASE IF EXISTS `"+_dbName+"`");
			}
			catch(MySqlException) {
				//The name is unique to this run: nothing else is touched by one left behind.
			}
		}

		private static void Exec(MySqlConnection connection,string command) {
			using MySqlCommand mySqlCommand=new MySqlCommand(command,connection);
			mySqlCommand.ExecuteNonQuery();
		}

		public static void SetPref(PrefName prefName,string valueString) {
			DataCore.NonQ("UPDATE preference SET ValueString='"+valueString+"' WHERE PrefName='"+prefName+"'");
			Prefs.RefreshCache();
		}

		public static Employee NewEmployee(string fName) {
			long employeeNum=Employees.Insert(new Employee { FName=fName,LName="Synthetic",ClockStatus="" });
			Employees.RefreshCache();
			return Employees.GetEmp(employeeNum);
		}

		///<summary>A time card rule: "before=6:00 after=17:00 over=8:00 weekend exempt", any part of it.</summary>
		public static long NewRule(long employeeNum,string rule) {
			TimeCardRule timeCardRule=new TimeCardRule { EmployeeNum=employeeNum };
			foreach(string part in rule.Split(' ')) {
				string[] arrayParts=part.Split('=');
				switch(arrayParts[0]) {
					case "before": timeCardRule.BeforeTimeOfDay=TimeSpan.Parse(arrayParts[1],CultureInfo.InvariantCulture); break;
					case "after": timeCardRule.AfterTimeOfDay=TimeSpan.Parse(arrayParts[1],CultureInfo.InvariantCulture); break;
					case "over": timeCardRule.OverHoursPerDay=TimeSpan.Parse(arrayParts[1],CultureInfo.InvariantCulture); break;
					case "weekend": timeCardRule.HasWeekendRate3=true; break;
					case "exempt": timeCardRule.IsOvertimeExempt=true; break;
					default: throw new ArgumentException(part);
				}
			}
			long timeCardRuleNum=TimeCardRules.Insert(timeCardRule);
			TimeCardRules.RefreshCache();
			return timeCardRuleNum;
		}

		private static DateTime At(int day,string time) {
			return new DateTime(2026,3,day)+TimeSpan.Parse(time,CultureInfo.InvariantCulture);
		}

		///<summary>A day's spans ("8:00-12:00 13:00-17:00") and its breaks ("b10:00-10:20"), as they are after Edit Clock Event.</summary>
		public static void Day(Employee employee,int day,string spans,long clinicNum=0) {
			foreach(string span in spans.Split(' ')) {
				bool isBreak=span.StartsWith("b",StringComparison.Ordinal);
				string[] arrayTimes=span.TrimStart('b').Split('-');
				DateTime dateTimeStop=arrayTimes[1]=="" ? DateTime.MinValue : At(day,arrayTimes[1]);
				AddEvent(employee,At(day,arrayTimes[0]),dateTimeStop,isBreak ? TimeClockStatus.Break : TimeClockStatus.Home,clinicNum);
			}
		}

		public static ClockEvent AddEvent(Employee employee,DateTime dateTimeIn,DateTime dateTimeOut,TimeClockStatus timeClockStatus,long clinicNum=0) {
			ClockEvent clockEvent=new ClockEvent { EmployeeNum=employee.EmployeeNum,ClockStatus=timeClockStatus,ClinicNum=clinicNum,Note="",
				TimeEntered1=dateTimeIn,TimeDisplayed1=dateTimeIn,TimeEntered2=dateTimeOut,TimeDisplayed2=dateTimeOut };
			clockEvent.ClockEventNum=ClockEvents.Insert(clockEvent);//stamps the first time with the server's
			clockEvent.TimeDisplayed1=dateTimeIn;
			ClockEvents.Update(clockEvent);
			return clockEvent;
		}

		///<summary>An adjustment entered by hand, with the hours as the Edit Time Adjustment window stores them.</summary>
		public static void Adjust(Employee employee,int day,string time,double hours,bool isOvertime=false,bool isLeave=false,long ptoDefNum=0,long clinicNum=0) {
			TimeSpan timeSpan=TimeSpan.FromHours(hours);
			TimeAdjust timeAdjust=new TimeAdjust { EmployeeNum=employee.EmployeeNum,TimeEntry=At(day,time),Note="",ClinicNum=clinicNum,
				IsUnpaidProtectedLeave=isLeave,PtoDefNum=ptoDefNum };
			if(isOvertime) {
				timeAdjust.RegHours=-timeSpan;
				timeAdjust.OTimeHours=timeSpan;
			}
			else if(ptoDefNum!=0) {
				timeAdjust.PtoHours=timeSpan;
			}
			else {
				timeAdjust.RegHours=timeSpan;
			}
			TimeAdjusts.Insert(timeAdjust);
		}

		public static void CalcDaily(Employee employee) {
			TimeCardRules.CalculateDailyOvertime(employee,DateStart,DateStop);
		}

		public static void CalcWeekly(Employee employee) {
			TimeCardRules.CalculateWeeklyOvertime(employee,DateStart,DateStop);
		}

		private static string T(TimeSpan timeSpan) {
			return (timeSpan<TimeSpan.Zero ? "-" : "")+(int)Math.Abs(timeSpan.TotalHours)+":"+Math.Abs(timeSpan.Minutes).ToString("00",CultureInfo.InvariantCulture)
				+(timeSpan.Seconds==0 ? "" : ":"+Math.Abs(timeSpan.Seconds).ToString("00",CultureInfo.InvariantCulture));
		}

		///<summary>The card, one line for each span, break and adjustment in order of time, with the automatic hours that are not zero.</summary>
		public static string Card(Employee employee) {
			List<(DateTime DateTime,string Text)> list=new List<(DateTime,string)>();
			foreach(ClockEvent clockEvent in ClockEvents.GetSimpleList(employee.EmployeeNum,DateStart,DateStop)) {
				string text=(clockEvent.ClockStatus==TimeClockStatus.Break ? "break " : "")+clockEvent.TimeDisplayed1.ToString("H:mm",CultureInfo.InvariantCulture)
					+"-"+clockEvent.TimeDisplayed2.ToString("H:mm",CultureInfo.InvariantCulture);
				foreach((string Name,TimeSpan Hours) part in new[] { ("adj",clockEvent.AdjustAuto),("ot",clockEvent.OTimeAuto),("r2",clockEvent.Rate2Auto),
					("r3",clockEvent.Rate3Auto) })
				{
					text+=part.Hours==TimeSpan.Zero ? "" : " "+part.Name+" "+T(part.Hours);
				}
				list.Add((clockEvent.TimeDisplayed1,text));
			}
			foreach(TimeAdjust timeAdjust in TimeAdjusts.Refresh(employee.EmployeeNum,DateStart,DateStop)) {
				list.Add((timeAdjust.TimeEntry,(timeAdjust.IsAuto ? "auto" : "by hand")+(timeAdjust.ClinicNum==0 ? "" : " clinic "+timeAdjust.ClinicNum)
					+" reg "+T(timeAdjust.RegHours)+" ot "+T(timeAdjust.OTimeHours)));
			}
			return string.Join("\n",list.OrderBy(x => x.DateTime).Select(x => x.DateTime.ToString("M/d",CultureInfo.InvariantCulture)+" "+x.Text));
		}

		///<summary>What the Time Card window totals: regular hours and overtime of the period.</summary>
		public static string Paid(Employee employee) {
			TimeCardPeriodTotals totals=TimeCardTotals.Calculate(ClockEvents.Refresh(employee.EmployeeNum,DateStart,DateStop,isBreaks:false),
				TimeAdjusts.Refresh(employee.EmployeeNum,DateStart,DateStop),isBreaks:false);
			return "regular "+T(totals.Regular)+", overtime "+T(totals.OT);
		}

		///<summary>What Manage Time Cards, and so the export files, have for the employee: each rate's regular hours and overtime.</summary>
		public static string Manage(Employee employee) {
			DataTable table=ClockEvents.GetTimeCardManage(DateStart,DateStop,0,isAll:true);
			DataRow dataRow=table.Rows.Cast<DataRow>().Single(x => PIn.Long(x["EmployeeNum"].ToString())==employee.EmployeeNum);
			string Hours(string column) {
				return T(TimeSpan.Parse(dataRow[column].ToString()!,CultureInfo.InvariantCulture));
			}
			return "total "+Hours("totalHours")+", rate 1 "+Hours("rate1Hours")+" + "+Hours("rate1OTHours")+", rate 2 "+Hours("rate2Hours")+" + "+Hours("rate2OTHours")
				+", rate 3 "+Hours("rate3Hours")+" + "+Hours("rate3OTHours");
		}
	}
}
