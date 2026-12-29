// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): what the windows of several reports do in the same way with an answer of the OpenPMS API: the words for a clinic and a provider, and a column or a
// sum that comes from the database or from the answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDental {
	internal static class ReportAnswerL {
		///<summary>The clinics to ask for: those that are chosen, or null for all that the user may see ("All", nothing chosen, or a practice without clinics).</summary>
		public static List<long>? GetClinicNums(ComboBoxClinicPicker comboBoxClinicPicker) {
			return !PrefC.HasClinicsEnabled || comboBoxClinicPicker.IsAllSelected || comboBoxClinicPicker.ListClinicNumsSelected.Count==0 ? null : comboBoxClinicPicker.ListClinicNumsToShow;
		}

		///<summary>The clinics for the program's own query: those that are chosen. For "All" what the user may see: for one who isn't limited to clinics an empty list, no limit, so that what was done in a
		///clinic that is gone is there too.</summary>
		public static List<long> GetClinicNumsOfQuery(ComboBoxClinicPicker comboBoxClinicPicker) {
			return comboBoxClinicPicker.IsAllSelected ? Clinics.GetClinicNumsOfAll(Security.CurUser) : comboBoxClinicPicker.ListClinicNumsToShow;
		}

		///<summary>A row's clinic by its abbreviation, or "Unassigned". textHidden stands after that of a hidden one.</summary>
		public static string GetClinicAbbr(long clinicNum,string textHidden) {
			Clinic? clinic=clinicNum==0 ? null : Clinics.GetClinic(clinicNum);
			string abbr=clinic==null ? "" : clinic.Abbr+(clinic.IsHidden ? textHidden : "");
			return abbr=="" ? Lans.g("FormReportsMore","Unassigned") : abbr;
		}

		///<summary>A row's provider by their abbreviation, or "Unassigned".</summary>
		public static string GetProviderAbbrOrUnassigned(long provNum) {
			string abbr=provNum==0 ? "" : Providers.GetAbbr(provNum);
			return string.IsNullOrEmpty(abbr) ? Lans.g("FormReportsMore","Unassigned") : abbr;
		}

		///<summary>A column with a list of names in each row, in the order of the alphabet: "Example Mutual, Sample Dental".</summary>
		public static string JoinTexts(ReportAnswerRow row,string keyColumn) {
			return row.GetValue(keyColumn) is IEnumerable<object> texts ? string.Join(", ",texts.Select(x => x.ToString()).OrderBy(x => x,StringComparer.CurrentCultureIgnoreCase)) : "";
		}

		///<summary>The same in the order in which the answer has them.</summary>
		public static string JoinTextsAsAnswered(ReportAnswerRow row,string keyColumn) {
			return row.GetValue(keyColumn) is IEnumerable<object> texts ? string.Join(", ",texts) : "";
		}

		///<summary>A column with a list of providers in each row: their abbreviations, each once, in the order of the alphabet.</summary>
		public static string JoinProviderAbbrs(ReportAnswerRow row,string keyColumn,string separator=", ") {
			return string.Join(separator,row.GetNums(keyColumn).Select(x => Providers.GetAbbr(x)).Where(x => x!="").Distinct().OrderBy(x => x,StringComparer.CurrentCultureIgnoreCase));
		}

		///<summary>"5-" before a patient's name when the setting Show PatNum in reports is on. separator: as the report has it.</summary>
		public static string GetPatNumText(ReportAnswerRow row,string separator) {
			return PrefC.GetBool(PrefName.ReportsShowPatNum) ? row.GetNum("PatNum")+separator : "";
		}

		///<summary>For a window that shows the rows in a grid and prints them later: the same table that its query gives, each column written from a row of the answer.</summary>
		public static DataTable ToDataTable(IEnumerable<ReportAnswerRow> rows,params (string name,Func<ReportAnswerRow,object> funcGet)[] arrayColumns) {
			return ToTable(rows,typeof(object),arrayColumns);
		}

		///<summary>The same from the rows of a list. typeColumn: the type of every column.</summary>
		public static DataTable ToTable<T>(IEnumerable<T> rows,Type typeColumn,(string name,Func<T,object> funcGet)[] arrayColumns) {
			DataTable table=new DataTable();
			foreach((string name,Func<T,object> funcGet) in arrayColumns) {
				table.Columns.Add(name,typeColumn);
			}
			foreach(T row in rows) {
				table.Rows.Add(arrayColumns.Select(x => x.funcGet(row)).ToArray());
			}
			return table;
		}

		///<summary>The titles of the tables that are cut by clinic, by the clinic's number, as the queries name them. textHidden stands after the name of a hidden one. A clinic of reportAnswerTable or
		///of the query's table (its column ClinicNum) that is gone has the title of what has none.</summary>
		public static Dictionary<long,string> GetClinicNames(string textHidden,ReportAnswerTable? reportAnswerTable=null,DataTable? table=null) {
			Dictionary<long,string> dictNames=Clinics.GetDeepCopy().ToDictionary(x => x.ClinicNum,x => GetClinicName(x.Description+(x.IsHidden ? textHidden : "")));
			dictNames[0]=GetClinicName("");
			if(reportAnswerTable!=null && reportAnswerTable.HasColumn("ClinicNum")) {
				foreach(ReportAnswerRow reportAnswerRow in reportAnswerTable.Rows) {
					dictNames.TryAdd(reportAnswerRow.GetNum("ClinicNum"),GetClinicName(""));
				}
			}
			if(table!=null && table.Columns.Contains("ClinicNum")) {
				foreach(DataRow row in table.Rows) {
					dictNames.TryAdd(PIn.Long(row["ClinicNum"].ToString()),GetClinicName(""));
				}
			}
			return dictNames;
		}

		private static string GetClinicName(string name) {
			return name=="" ? Lans.g("FormRpProdInc","Unassigned") : name;
		}

		///<summary>"No Provider" for none.</summary>
		public static string GetProviderAbbr(long provNum) {
			return provNum==0 ? Providers.GetUnearnedProv().Abbr : Providers.GetAbbr(provNum);
		}

		///<summary>reportAnswerTable: null when the query's table is from the database, whose columns stand in the order in which they are added; else keyColumn is the answer's.</summary>
		public static void AddColumn(QueryObject queryObject,ReportAnswerTable? reportAnswerTable,string heading,int width,string keyColumn,FieldValueType fieldValueType,Font? font=null) {
			if(reportAnswerTable==null) {
				queryObject.AddColumn(heading,width,fieldValueType,font);
			}
			else {
				queryObject.AddColumn(heading,width,keyColumn,fieldValueType,font);
			}
		}

		///<summary>A column of words, which funcGetText writes from a row of the answer.</summary>
		public static void AddColumn(QueryObject queryObject,ReportAnswerTable? reportAnswerTable,string heading,int width,Func<ReportAnswerRow,string> funcGetText,Font? font=null) {
			if(reportAnswerTable==null) {
				queryObject.AddColumn(heading,width,FieldValueType.String,font);
			}
			else {
				queryObject.AddColumn(heading,width,funcGetText,font);
			}
		}

		///<summary>The line under the tables: the sum of column in the tables of queryGroup, or that of the answer's table, which is all of them.</summary>
		public static void AddSum(QueryObject queryObject,ReportAnswerTable? reportAnswerTable,string text,string columnAlign,string column,string keyColumn,int queryGroup,Font font,int offSetX,int offSetY) {
			if(reportAnswerTable==null) {
				queryObject.AddGroupSummaryField(text,columnAlign,column,SummaryOperation.Sum,new List<int> { queryGroup },Color.Black,font,offSetX,offSetY);
			}
			else {
				queryObject.AddGroupSummaryField(text,columnAlign,reportAnswerTable.GetSum(keyColumn),Color.Black,font,offSetX,offSetY);
			}
		}
	}
}
