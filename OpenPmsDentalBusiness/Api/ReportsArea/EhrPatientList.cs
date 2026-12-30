// READS-EHR, part 7 (docs/port-notes/READS-EHR.md): the patient list of the EHR windows, from the database or as the report EhrPatientList of the OpenPMS API: its conditions as the service asks for them,
// and its answer as the table that the query gives, so that the window that shows and prints it stays as it is.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using EhrLaboratories;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ReportsArea {
	///<summary>One condition (ReportCondition of the specification), with the days and the lab value that only this report takes. What is null is not sent.</summary>
	public sealed class EhrPatientListCondition {
		public string Field { get; set; }="";
		public string Compare { get; set; }="Equals";
		public List<object> Values { get; set; }=new List<object>();
		[JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
		public string? DateFrom { get; set; }
		[JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
		public string? DateTo { get; set; }
		[JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
		public string? ValueKind { get; set; }
		[JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
		public object? Value { get; set; }
	}

	public sealed class EhrPatientList {
		public const string REPORT="EhrPatientList";
		///<summary>As many as one run takes.</summary>
		public const int CONDITIONS_MAX=20;

		///<summary>PatNum, LName, FName, then the columns of each condition in the order of the conditions: two for an age (birth date, age) and for a lab result (value, time), one for every other.</summary>
		public DataTable Table { get; }
		///<summary>The API left the birth dates out for this user.</summary>
		public bool IsBirthdateLeftOut { get; private set; }

		private EhrPatientList(DataTable table) {
			Table=table;
		}

		public static EhrPatientList FromDatabase(List<EhrPatListElement2014> listEhrPatListElement2014s) {
			return new EhrPatientList(EhrPatListElements.GetListOrderBy2014(listEhrPatListElement2014s,Clinics.GetClinicNumsOfAll(Security.CurUser)));
		}

		///<summary>A period whose last day is before its first: no patient is in it, from the database either, and the service takes none like it.</summary>
		public static bool IsPeriodEmpty(List<EhrPatListElement2014> listEhrPatListElement2014s) {
			return listEhrPatListElement2014s.Exists(x => TakesDates(x.Restriction) && x.StartDate.Year>1880 && x.EndDate.Year>1880 && x.EndDate.Date<x.StartDate.Date);
		}

		public static EhrPatientList MakeEmpty() {
			return new EhrPatientList(new DataTable());
		}

		private static bool TakesDates(EhrRestrictionType ehrRestrictionType) {
			return ehrRestrictionType==EhrRestrictionType.Problem || ehrRestrictionType==EhrRestrictionType.Medication || ehrRestrictionType==EhrRestrictionType.Allergy
				|| ehrRestrictionType==EhrRestrictionType.LabResult;
		}

		#region The question
		///<summary>What the service can't be asked, in words for the user; "" when it can be asked for all of it. Nothing is left out in silence.</summary>
		public static string GetProblem(List<EhrPatListElement2014> listEhrPatListElement2014s) {
			if(listEhrPatListElement2014s.Count>CONDITIONS_MAX) {
				return Lans.g("EhrPatientList","A patient list can have this many data elements at most:")+" "+CONDITIONS_MAX;
			}
			foreach(EhrPatListElement2014 ehrPatListElement2014 in listEhrPatListElement2014s.Where(x => x.Restriction==EhrRestrictionType.LabResult)) {
				string example=ehrPatListElement2014.LabValueType switch {
					HL70125.DT => TryGetDay(ehrPatListElement2014.LabValue,out _) ? "" : Lans.g("EhrPatientList","a date, for example")+" "+new DateTime(2026,12,31).ToShortDateString(),
					HL70125.TM => TryGetTime(ehrPatListElement2014.LabValue,out _) ? "" : Lans.g("EhrPatientList","a time of day, for example")+" 14:30",
					HL70125.NM => TryGetNumber(ehrPatListElement2014.LabValue,out _) ? "" : Lans.g("EhrPatientList","a number"),
					_ => "",
				};
				if(example!="") {
					return Lans.g("EhrPatientList","The lab value for")+" "+ehrPatListElement2014.CompareString+" "+Lans.g("EhrPatientList","must be")+" "+example+".";
				}
			}
			return "";
		}

		///<summary>For a list without a problem (GetProblem).</summary>
		public static ReportRunRequest MakeRequest(List<EhrPatListElement2014> listEhrPatListElement2014s) {
			return new ReportRunRequest { Options=JsonSerializer.SerializeToElement(new Dictionary<string,object> { ["Where"]=listEhrPatListElement2014s.ConvertAll(MakeCondition) }) };
		}

		private static EhrPatientListCondition MakeCondition(EhrPatListElement2014 ehrPatListElement2014) {
			EhrPatientListCondition ehrPatientListCondition=new EhrPatientListCondition { Field=ehrPatListElement2014.Restriction.ToString() };
			string text=ehrPatListElement2014.CompareString??"";
			switch(ehrPatListElement2014.Restriction) {
				case EhrRestrictionType.Birthdate:
					ehrPatientListCondition.Compare=GetCompare(ehrPatListElement2014.Operand);
					ehrPatientListCondition.Values.Add(PIn.Int(text));
					break;
				case EhrRestrictionType.Gender://leaves nobody out: it adds the column
					ehrPatientListCondition.Values.AddRange(Enum.GetNames<PatientGender>());
					break;
				case EhrRestrictionType.Medication:
					ehrPatientListCondition.Compare="Contains";
					ehrPatientListCondition.Values.Add(text);
					break;
				default://CommPref, Problem, Allergy, LabResult
					ehrPatientListCondition.Values.Add(text);
					break;
			}
			if(TakesDates(ehrPatListElement2014.Restriction)) {
				ehrPatientListCondition.DateFrom=ToText(ehrPatListElement2014.StartDate);
				ehrPatientListCondition.DateTo=ToText(ehrPatListElement2014.EndDate);
			}
			if(ehrPatListElement2014.Restriction==EhrRestrictionType.LabResult) {
				AddLabValue(ehrPatientListCondition,ehrPatListElement2014);
			}
			return ehrPatientListCondition;
		}

		///<summary>As the query has it: a code is always looked for as it is, and a structured number or a text whatever it is.</summary>
		private static void AddLabValue(EhrPatientListCondition ehrPatientListCondition,EhrPatListElement2014 ehrPatListElement2014) {
			ehrPatientListCondition.ValueKind=ehrPatListElement2014.LabValueType.ToString();
			string labValue=ehrPatListElement2014.LabValue??"";
			switch(ehrPatListElement2014.LabValueType) {
				case HL70125.CE:
				case HL70125.CWE:
					ehrPatientListCondition.Value=labValue;
					return;
				case HL70125.DT:
					TryGetDay(labValue,out DateTime day);
					ehrPatientListCondition.Value=ToText(day);
					break;
				case HL70125.TS:
					ehrPatientListCondition.Value=labValue;
					break;
				case HL70125.TM:
					TryGetTime(labValue,out TimeSpan time);
					ehrPatientListCondition.Value=time.ToString("hh\\:mm\\:ss",CultureInfo.InvariantCulture);
					break;
				case HL70125.NM:
					TryGetNumber(labValue,out double number);
					ehrPatientListCondition.Value=number;
					break;
				default://SN, FT, ST, TX
					return;
			}
			ehrPatientListCondition.Compare=GetCompare(ehrPatListElement2014.Operand);
		}

		private static string GetCompare(EhrOperand ehrOperand) {
			return ehrOperand switch { EhrOperand.GreaterThan => "After",EhrOperand.LessThan => "Before",_ => "Equals" };
		}

		///<summary>Null for no day.</summary>
		private static string? ToText(DateTime date) {
			return date.Year<=1880 ? null : date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		///<summary>As the database takes it (2026-12-31, 20261231), and as staff write it.</summary>
		private static bool TryGetDay(string? text,out DateTime day) {
			text=(text??"").Trim();
			return (DateTime.TryParseExact(text,new[] { "yyyy-MM-dd","yyyyMMdd" },CultureInfo.InvariantCulture,DateTimeStyles.None,out day) || DateTime.TryParse(text,CultureInfo.CurrentCulture,DateTimeStyles.None,out day))
				&& day.Year>1880;
		}

		///<summary>Nothing is midnight, as PIn.TSpan has it.</summary>
		private static bool TryGetTime(string? text,out TimeSpan time) {
			time=TimeSpan.Zero;
			return string.IsNullOrWhiteSpace(text) || (TimeSpan.TryParse(text.Trim(),CultureInfo.CurrentCulture,out time) && time>=TimeSpan.Zero && time<TimeSpan.FromDays(1));
		}

		///<summary>Nothing is 0, as PIn.Double has it.</summary>
		private static bool TryGetNumber(string? text,out double number) {
			number=0;
			return string.IsNullOrWhiteSpace(text) || (double.TryParse(text.Trim(),NumberStyles.Float|NumberStyles.AllowThousands,CultureInfo.CurrentCulture,out number) && double.IsFinite(number));
		}
		#endregion The question

		#region The answer
		///<summary>Throws ApiException when it lacks something of a condition.</summary>
		public static EhrPatientList FromAnswer(ReportAnswer reportAnswer,List<EhrPatListElement2014> listEhrPatListElement2014s) {
			ReportAnswerTable reportAnswerTable=reportAnswer.GetTable("Patients");
			DataTable table=new DataTable();
			EhrPatientList ehrPatientList=new EhrPatientList(table);
			List<Func<ReportAnswerRow,object>> listGets=new List<Func<ReportAnswerRow,object>>();
			void Add(string key,Func<ReportAnswerRow,string,object> funcGet) {
				reportAnswerTable.GetColumn(key);//one that is missing is said without a row too
				table.Columns.Add(key,typeof(object));
				listGets.Add(x => funcGet(x,key));
			}
			Add("PatNum",(x,key) => x.GetNum(key));
			Add("LName",(x,key) => x.GetText(key));
			Add("FName",(x,key) => x.GetText(key));
			for(int i=0;i<listEhrPatListElement2014s.Count;i++) {
				string place="_"+i.ToString(CultureInfo.InvariantCulture);//of the condition
				switch(listEhrPatListElement2014s[i].Restriction) {
					case EhrRestrictionType.Birthdate:
						Add("Birthdate"+place,(x,key) => x.GetDate(key));
						ehrPatientList.IsBirthdateLeftOut|=reportAnswerTable.GetColumn("Birthdate"+place).IsMasked;
						Add("Age"+place,(x,key) => x.IsNull(key) ? "" : (object)x.GetNum(key));
						break;
					case EhrRestrictionType.Gender:
						Add("Gender"+place,(x,key) => ToNumber<PatientGender>(x.GetText(key),key));
						break;
					case EhrRestrictionType.CommPref:
						Add("CommPref"+place,(x,key) => ToNumber<ContactMethod>(x.GetText(key),key));
						break;
					case EhrRestrictionType.LabResult:
						Add("LabValue"+place,(x,key) => x.GetText(key));
						Add("LabDate"+place,(x,key) => x.GetText(key));
						break;
					default:
						Add(listEhrPatListElement2014s[i].Restriction+"Date"+place,(x,key) => x.GetDate(key));
						break;
				}
			}
			foreach(ReportAnswerRow reportAnswerRow in reportAnswerTable.Rows) {
				table.Rows.Add(listGets.Select(x => x(reportAnswerRow)).ToArray());
			}
			return ehrPatientList;
		}

		///<summary>As the database stores it.</summary>
		private static object ToNumber<T>(string name,string key) where T:struct,Enum {
			return Convert.ToInt64(SetupListCalls.ToEnum<T>(name,ApiOperations.RunReport.OperationId,key),CultureInfo.InvariantCulture);
		}
		#endregion The answer
	}
}
