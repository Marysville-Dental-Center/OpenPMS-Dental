using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	public class RpBirthday {

		///<summary>SQL: the patient has a birthday in the range, both days included. Whoever was born on February 29 has it on February 28 in a year without that day.</summary>
		public static string GetSqlHasBirthday(DateTime dateFrom,DateTime dateTo) {
			Meth.NoCheckMiddleTierRole();
			string sql="patient.Birthdate > '1880-01-01' ";
			if(dateTo.Date<dateFrom.Date) {
				return "("+sql+"AND FALSE)";
			}
			if(dateFrom.Date.AddYears(1)<=dateTo.Date) {//everybody's
				return "("+sql+")";
			}
			string from=dateFrom.ToString("MM-dd",CultureInfo.InvariantCulture);
			string to=dateTo.ToString("MM-dd",CultureInfo.InvariantCulture);
			bool hasLeapBirthday=Enumerable.Range(dateFrom.Year,dateTo.Year-dateFrom.Year+1)
				.Select(x => new DateTime(x,2,DateTime.DaysInMonth(x,2)))
				.Any(x => x>=dateFrom.Date && x<=dateTo.Date);
			return "("+sql+"AND CASE WHEN SUBSTRING(patient.Birthdate,6,5)='02-29' THEN "+(hasLeapBirthday ? "TRUE" : "FALSE")+" "
				+"ELSE SUBSTRING(patient.Birthdate,6,5) >= '"+from+"' "+(dateFrom.Year==dateTo.Year ? "AND" : "OR")+" SUBSTRING(patient.Birthdate,6,5) <= '"+to+"' END)";
		}

		///<summary>listClinicNums (Clinics.GetClinicNumsOfAll): only patients of these clinics. Empty means no limit.</summary>
		public static DataTable GetBirthdayTable(DateTime dateFrom,DateTime dateTo,List<long> listClinicNums=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateFrom,dateTo,listClinicNums);
			}
			string orderByClause="MONTH(Birthdate),DAY(Birthdate)";
			if(dateFrom.Year!=dateTo.Year) {//The date range spans more than 1 calendar year
				orderByClause="SUBSTRING(Birthdate,6,5) < '"+dateFrom.ToString("MM-dd")+"',"+orderByClause;
			}
			string command="SELECT LName,FName,Preferred,Address,Address2,City,State,Zip,Birthdate "
				+"FROM patient " 
				+"WHERE "+GetSqlHasBirthday(dateFrom,dateTo)+" "
				+"AND PatStatus=0 "+Clinics.GetAndInClinics("patient.ClinicNum",listClinicNums)
				+"ORDER BY "+orderByClause+",LName,FName,PatNum";
			DataTable table=ReportsComplex.RunFuncOnReportServer(() => ReportsComplex.GetTable(command));
			table.Columns.Add("Age");
			for(int i=0;i<table.Rows.Count;i++) {
				DateTime birthdate=PIn.Date(table.Rows[i]["Birthdate"].ToString());
				//Whoever was born on February 29 is a year older on February 28 of a year without that day.
				bool isLeapBirthday=birthdate.Month==2 && birthdate.Day==29 && dateTo.Month==2 && dateTo.Day==28;
				table.Rows[i]["Age"]=Patients.DateToAge(birthdate,isLeapBirthday && !DateTime.IsLeapYear(dateTo.Year) ? dateTo.AddDays(1) : dateTo).ToString();
			}
			return table;
		}

		public static DataTable GetBirthdayTable(DateTime dateFrom,DateTime dateTo,long clinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateFrom,dateTo,clinicNum);
			}
			string command=$@"SELECT patient.LName,patient.FName,patient.Birthdate,patient.PatNum,patient.ClinicNum,patient.Language,patient.Guarantor 
				FROM patient 
				WHERE {GetSqlHasBirthday(dateFrom,dateTo)} 
				AND patient.PatStatus=0	
				AND patient.ClinicNum = {POut.Long(clinicNum)} ";
			DataTable table=Db.GetTable(command);
			return table;
		}
	}
}

