// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md, section 10): the raw reports through the OpenPMS API: asks for the columns that staff chose, and shows them in the query window without its box for a query.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	public static class RawReportL {
		///<summary>Where the specification has another name than the lists of the windows (and the database).</summary>
		private static readonly Dictionary<string,string> _dictKeys=new Dictionary<string,string>(StringComparer.Ordinal) {
			["Birthdate"]="PatientBirthdate",
			["Bal_0_30"]="Bal0To30",
			["Bal_31_60"]="Bal31To60",
			["Bal_61_90"]="Bal61To90",
			["First Complete Proc"]="FirstCompleteProc",
			["Last Complete Proc"]="LastCompleteProc",
		};
		///<summary>Where the query names a column otherwise than the list of the window.</summary>
		private static readonly Dictionary<string,string> _dictHeadings=new Dictionary<string,string>(StringComparer.Ordinal) {
			["RecallInterval"]="MonthInterval",
			["First Complete Proc"]="First Complete Proc Date",
			["Last Complete Proc"]="Last Complete Proc Date",
		};

		private static string GetKey(string field) {
			return _dictKeys.TryGetValue(field,out string? key) ? key : field;
		}

		private static string GetHeading(string field) {
			return _dictHeadings.TryGetValue(field,out string? heading) ? heading : field;
		}

		///<summary>What to ask for: PatNum is in every answer and no field of the question. A column of patients has their names in the readable form, so these are asked for with it.</summary>
		private static List<string> GetFieldsToAsk(List<string> listFields) {
			List<string> listKeys=listFields.Where(x => x!="PatNum").Select(x => GetKey(x)).ToList();
			foreach((string numKey,string nameKey) in RawReports.PatientNameKeys) {
				if(listFields.Contains(numKey)) {
					listKeys.Add(nameKey);
				}
			}
			return listKeys.Distinct().ToList();
		}

		///<summary>The rows of the recall or the confirmation list, by their numbers. False when there is nothing to show: the user was told why.</summary>
		public static bool ShowRows(string report,string optionNums,IEnumerable<long> nums,string keyTable,List<string> listFields) {
			List<long> listNums=nums.Distinct().ToList();
			DataTable? table=null;
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			for(int i=0;i<listNums.Count;i+=RawReports.NUMS_MAX) {
				ReportAnswer? reportAnswer=ReportRunL.Run(report,new ReportRunRequest {
					Options=ReportRunL.ToOptions((optionNums,listNums.Skip(i).Take(RawReports.NUMS_MAX).ToList()),("Fields",GetFieldsToAsk(listFields))) });
				if(reportAnswer==null) {
					return false;
				}
				try {
					ReportAnswerTable reportAnswerTable=reportAnswer.GetTable(keyTable);
					DataTable tablePart=RawReports.MakeTable(reportAnswerTable,listFields.Select(x => (GetHeading(x),GetKey(x))));
					foreach(KeyValuePair<long,string> pair in RawReports.GetPatientNames(reportAnswerTable)) {
						dictNames[pair.Key]=pair.Value;
					}
					if(table==null) {
						table=tablePart;
					}
					else {
						table.Merge(tablePart);
					}
				}
				catch(ApiException ex) {
					ReportRunL.Tell(report,ex);
					return false;
				}
			}
			if(table==null) {//no row was given
				return false;
			}
			Show(table,"",report,dictNames);
			return true;
		}

		private static void Show(DataTable table,string title,string report,Dictionary<long,string> dictNames) {
			using FormQuery formQuery=new FormQuery(table,dictNames);
			formQuery.textTitle.Text=title;
			formQuery.PrintedTitle=report;//for the Audit Trail's line: the report's own name, without the date
			formQuery.IsReport=false;
			formQuery.SubmitQuery();
			formQuery.ShowDialog();
		}

		///<summary>Asks, makes the table and shows it. False when it failed or the user cancelled.</summary>
		private static bool ShowReport(string report,ReportRunRequest reportRunRequest,string keyTable,string title,Func<ReportAnswerTable,DataTable> funcMakeTable) {
			ReportAnswer? reportAnswer=ReportRunL.Run(report,reportRunRequest);
			if(reportAnswer==null) {
				return false;
			}
			DataTable table;
			Dictionary<long,string> dictNames;
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer.GetTable(keyTable);
				table=funcMakeTable(reportAnswerTable);
				dictNames=RawReports.GetPatientNames(reportAnswerTable);
			}
			catch(ApiException ex) {
				ReportRunL.Tell(report,ex);
				return false;
			}
			Show(table,title,report,dictNames);
			return true;
		}

		public static bool ShowPopulation(DateTime dateFrom,DateTime dateTo,List<long> listAdjTypes) {
			ReportRunRequest reportRunRequest=new ReportRunRequest { DateFrom=DateOnly.FromDateTime(dateFrom),DateTo=DateOnly.FromDateTime(dateTo),
				Options=ReportRunL.ToOptions(("BrokenAdjTypes",listAdjTypes)) };
			return ShowReport("RawPopulationData",reportRunRequest,"Patients","RawPopulationData"+DateTime.Today.ToString("MMddyyyy"),reportAnswerTable => {
				DataTable table=RawReports.MakeTable(reportAnswerTable,new[] { ("PatNum","PatNum"),("ProcDate","Date"),("County","County"),("CountyCode","CountyCode"),("gradeschool","School"),
					("schoolCode","SchoolCode"),("GradeLevel","GradeLevel"),("Birthdate","PatientBirthdate"),("Gender","Gender"),("Urgency","Urgency"),("BillingType","BillingType"),
					("PlannedIsDone","PlannedIsDone"),("NumberBroken","BrokenCount") });
				table.Columns.Add("ProvName",typeof(string)).SetOrdinal(2);
				table.Columns.Add("Race",typeof(string)).SetOrdinal(9);
				for(int i=0;i<table.Rows.Count;i++) {
					ReportAnswerRow reportAnswerRow=reportAnswerTable.Rows[i];
					long provNum=reportAnswerRow.GetNum("ProvNum");
					Provider? provider=Providers.GetFirstOrDefault(x => x.ProvNum==provNum);
					table.Rows[i]["ProvName"]=provider==null ? "" : provider.LName+", "+provider.FName;
					if(reportAnswerRow.GetNum("BrokenCount")==0) {
						table.Rows[i]["NumberBroken"]=DBNull.Value;//empty, as in the query
					}
					table.Rows[i]["Race"]=string.Join(", ",GetRaces(reportAnswerRow).Distinct());
				}
				return table;
			});
		}

		///<summary>The words of this report for the three codes that are no race.</summary>
		private static IEnumerable<string> GetRaces(ReportAnswerRow reportAnswerRow) {
			List<string> listRaces=reportAnswerRow.GetTexts("Races");
			List<string> listCodes=reportAnswerRow.GetTexts("RaceCodes");
			for(int i=0;i<listRaces.Count;i++) {
				switch(i<listCodes.Count ? listCodes[i] : "") {
					case PatientRace.DECLINE_SPECIFY_RACE_CODE:
					case PatientRace.DECLINE_SPECIFY_ETHNICITY_CODE:
						yield return "DECLINED TO SPECIFY";
						break;
					case PatientRace.MULTI_RACE_CODE:
						yield return "MULTIRACIAL";
						break;
					default:
						yield return listRaces[i];
						break;
				}
			}
		}

		public static bool ShowScreening(DateTime dateFrom,DateTime dateTo,bool isMedical) {
			List<(string,string)> listColumns=new List<(string,string)> { ("SGDate","Date"),("ProvName","ProvName"),("County","County"),("CountyCode","CountyCode"),("schoolName","School"),
				("schoolCode","SchoolCode"),("PlaceService","PlaceService"),("GradeLevel","GradeLevel"),("Age","Age"),("Birthdate","PatientBirthdate"),("RaceOld","RaceOld"),("Gender","Gender"),("Urgency","Urgency") };
			if(!isMedical) {
				listColumns.AddRange(new[] { "HasCaries","EarlyChildCaries","CariesExperience","ExistingSealants","NeedsSealants","MissingAllTeeth" }.Select(x => (x,x)));
			}
			listColumns.Add(("Comments","Comments"));
			return ShowReport("RawScreeningData",new ReportRunRequest { DateFrom=DateOnly.FromDateTime(dateFrom),DateTo=DateOnly.FromDateTime(dateTo) },"Screenings",
				"RawScreeningData"+DateTime.Today.ToString("MMddyyyy"),x => RawReports.MakeTable(x,listColumns));
		}

		public static bool ShowPatientNotes(string text) {
			return ShowReport("PatientNotes",new ReportRunRequest { Text=text.Replace("\t","").Replace("\n","") },"Patients","",x => RawReports.MakeTable(x,new[] { ("LName","LName"),("FName","FName"),
				("Preferred","Preferred"),("PatStatus","PatStatus"),("Gender","Gender"),("Birthdate","PatientBirthdate"),("Address","Address"),("Address2","Address2"),("City","City"),("State","State"),
				("zip","Zip"),("HmPhone","HmPhone"),("Wkphone","WkPhone"),("WirelessPhone","WirelessPhone"),("Guarantor","Guarantor"),("PriProv","PriProv"),("AddrNote","AddrNote"),
				("FamFinUrgNote","FamFinUrgNote"),("MedUrgNote","MedUrgNote"),("ApptModNote","ApptModNote"),("DateFirstVisit","DateFirstVisit") }));
		}

		///<summary>The patients who meet the conditions. listReferralFields: as the window lists them; the query names their columns with _1.</summary>
		public static void ShowPatients(List<string> listFields,List<string> listReferralFields,List<string> listReferralTypes,RawReportWhere rawReportWhere) {
			List<string> listKeysReferral=listReferralFields.Select(x => GetReferralKey(x)).ToList();
			ReportAnswer? reportAnswer=ReportRunL.Run("PatientsRaw",new ReportRunRequest { Options=ReportRunL.ToOptions(("Fields",NullIfEmpty(GetFieldsToAsk(listFields))),
				("ReferralFields",NullIfEmpty(listKeysReferral)),("ReferralTypes",NullIfEmpty(listReferralTypes)),("Where",rawReportWhere.GetConditions())) });
			if(reportAnswer==null) {
				return;
			}
			DataTable table;
			Dictionary<long,string> dictNames;
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer.GetTable("Patients");
				table=RawReports.MakeTable(reportAnswerTable,listFields.Select(x => (GetHeading(x),GetKey(x))).Concat(listReferralFields.Select(x => (x+"_1",GetReferralKey(x)))));
				dictNames=RawReports.GetPatientNames(reportAnswerTable);
			}
			catch(ApiException ex) {
				ReportRunL.Tell("PatientsRaw",ex);
				return;
			}
			using FormUserQuery formUserQuery=new FormUserQuery(table,dictNames);
			formUserQuery.textTitle.Text="Patients Raw Report";
			formUserQuery.ShowDialog();
		}

		private static string GetReferralKey(string field) {
			return field=="ReferralNum" ? field : "Referral"+field;
		}

		private static List<string>? NullIfEmpty(List<string> list) {
			return list.Count==0 ? null : list;
		}

		public static void ShowReferrals(List<string> listFields,RawReportWhere rawReportWhere) {
			List<string> listKeys=listFields.Where(x => x!="ReferralNum").ToList();
			if(listKeys.Count==0) {//the number is in every answer, but the question needs a field
				listKeys.Add("LName");
			}
			ShowReport("ReferralsRaw",new ReportRunRequest { Options=ReportRunL.ToOptions(("Fields",listKeys),("Where",rawReportWhere.GetConditions())) },"Referrals","",
				x => RawReports.MakeTable(x,listFields.Select(y => (y,y))));
		}

		///<summary>For a comparison that the service does not have for the field.</summary>
		public static void TellComparison(object sender) {
			MsgBox.Show(sender,"This field cannot be compared in this way. Please choose another comparison.");
		}
	}
}
