// API-ROWS (docs/specs/api-rows.md, section 3): a table class's row as the API's JSON object and back, by the table's description. The values are
// those of the contract (OpenPMS-Dental-API-Service docs/core-writes.md, section 4), after what the program's own writers do to a value before
// they store it (a note cleaned, a number rounded to its decimal places, a date's seconds whole).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CodeBase;
using DataConnectionBase;
using DbInterval=OpenPmsDentalBusiness.Interval;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>The mapping between a row's field and its JSON. In between a value has one normal form per kind, which is what two values are compared
	///by: long? (Key), long (Whole, Colour, Interval as the one number that the program stores, and Flags as the bits the specification names), double (Number, Money), bool, string (Text; Enum by
	///name, null for a number the specification does not have), DateTime? (Date, DateTime) and TimeSpan. Stateless.</summary>
	public static class ApiRowValues {
		private static readonly Regex _regexTime=new Regex(@"^(-?)([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])$",RegexOptions.Compiled|RegexOptions.CultureInvariant);
		///<summary>The schema's "no date" is any date before this year, as the program and the API treat it.</summary>
		private const int YEAR_MIN=1880;

		#region The program's side
		///<summary>The field's value in its normal form.</summary>
		public static object? FromField(ApiRowField apiRowField,TableBase row) {
			object? value=apiRowField.GetValue(row);
			switch(apiRowField.Column.Kind) {
				case ApiRowKind.Key:
					long key=ToLong(value);
					return key==0 ? (object?)null : key;
				case ApiRowKind.Whole:
					return ToLong(value);
				case ApiRowKind.Colour:
					return (long)((Color)value!).ToArgb();
				case ApiRowKind.Interval:
					return (long)((DbInterval)value!).ToInt();
				case ApiRowKind.Flags:
					return ToLong(value) & GetBitsKnown(apiRowField);
				case ApiRowKind.Enum:
					return apiRowField.Column.ApiRowEnum!.GetName(ToLong(value));
				case ApiRowKind.Number:
				case ApiRowKind.Money:
					return ToStoredNumber(apiRowField,value);
				case ApiRowKind.YesNo:
					return (bool)value!;
				case ApiRowKind.Text:
					return CleanText(apiRowField,(string?)value);
				case ApiRowKind.Date:
				case ApiRowKind.DateTime:
					return ToStoredDate(apiRowField,(DateTime)value!);
				case ApiRowKind.Time:
					return ToWholeSeconds((TimeSpan)value!);
				default:
					throw new InvalidOperationException("A column kind without its mapping: "+apiRowField.Column.Kind);
			}
		}

		///<summary>Whether two normal forms of the column are the same value: money after rounding to cents as the API does, so a fraction of a cent the
		///database holds is neither a change nor a conflict.</summary>
		public static bool AreEqual(ApiRowField apiRowField,object? value1,object? value2) {
			if(apiRowField.Column.Kind==ApiRowKind.Money && value1 is double money1 && value2 is double money2) {
				return ToCents(money1)==ToCents(money2);
			}
			return Equals(value1,value2);
		}

		///<summary>Whether the row's value is another than rowOld's. A column that the row came without (ApiLeftOut) is no change until somebody types one.</summary>
		public static bool IsChanged(ApiRowField apiRowField,TableBase row,TableBase rowOld) {
			return !ApiLeftOut.IsNotKnown(apiRowField,row) && !AreEqual(apiRowField,FromField(apiRowField,row),FromField(apiRowField,rowOld));
		}

		///<summary>Whether the API has the row's value, as far as its answer says: a column that is left out of it is not compared, and the clinic of an old row may
		///be below 0, which is answered as none. Any other number below 0 means something (a clinic's InsBillingProv) and is compared as it is. Throws as FromAnswer.</summary>
		public static bool IsAsStored(ApiRowField apiRowField,TableBase row,JsonObject jsonObjectStored,string operationId) {
			if(ApiLeftOut.IsLeftOut(apiRowField,jsonObjectStored)) {
				return true;
			}
			object? value=FromField(apiRowField,row);
			object? valueStored=FromAnswer(apiRowField,jsonObjectStored,operationId);
			if(valueStored==null && apiRowField.Column.Kind==ApiRowKind.Key && apiRowField.Column.Name==nameof(Clinic.ClinicNum) && value is long clinicNum && clinicNum<0) {
				return true;
			}
			return AreEqual(apiRowField,value,valueStored);
		}

		///<summary>The field's value as it is sent. Throws ArgumentException, with the column's name and never its value, for a value the contract cannot
		///say: a negative number in a key, an enum number or flag the specification does not have, a number that is not finite, a time longer than
		///999 hours.</summary>
		public static JsonNode? ToSend(ApiRowTable apiRowTable,ApiRowField apiRowField,TableBase row) {
			object? value=FromField(apiRowField,row);
			string reason="";
			switch(apiRowField.Column.Kind) {
				case ApiRowKind.Key:
					reason=value is long key && key<0 ? "a key is never negative (a negative number with a meaning is described as a number, not as a key)" : "";
					break;
				case ApiRowKind.Enum:
					reason=value==null ? "its number has no name in the specification" : "";
					break;
				case ApiRowKind.Flags:
					reason=(ToLong(apiRowField.GetValue(row)) & ~GetBitsKnown(apiRowField))!=0 ? "a flag of it has no name in the specification" : "";
					break;
				case ApiRowKind.Number:
				case ApiRowKind.Money:
					reason=double.IsFinite((double)value!) ? "" : "it is not a finite number";
					break;
				case ApiRowKind.Time:
					reason=Math.Abs(((TimeSpan)value!).TotalHours)<1000 ? "" : "it is longer than 999 hours";
					break;
			}
			if(reason!="") {
				throw new ArgumentException(apiRowTable.TypeRow.Name+"."+apiRowField.Column.Name+" cannot be sent to the OpenPMS API: "+reason+".",nameof(row));
			}
			return ToNode(apiRowField,value);
		}

		///<summary>The whole row as the API would answer it, every described column in the description's order.</summary>
		public static JsonObject ToJson(ApiRowTable apiRowTable,TableBase row) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in apiRowTable.Fields) {
				jsonObject[apiRowField.Column.Name]=ToNode(apiRowField,FromField(apiRowField,row));
			}
			return jsonObject;
		}

		private static long ToLong(object? value) {
			return Convert.ToInt64(value,CultureInfo.InvariantCulture);
		}

		private static long GetBitsKnown(ApiRowField apiRowField) {
			return apiRowField.Column.ApiRowEnum!.Members.Aggregate(0L,(bits,x) => bits|x.value);
		}

		///<summary>A number as the program's writers store it: a float by its seven digits, any other rounded to the column's decimal places. Money is
		///left as it is: the API rounds it.</summary>
		private static double ToStoredNumber(ApiRowField apiRowField,object? value) {
			if(value is float single) {
				return double.Parse(ODNumberText.ToStringG7(single,CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);
			}
			double number=Convert.ToDouble(value,CultureInfo.InvariantCulture);
			if(apiRowField.Column.Kind==ApiRowKind.Money || !double.IsFinite(number)) {
				return number==0 ? 0 : number;//no negative zero
			}
			return double.Parse(SOut.Double(number,apiRowField.DecimalPlaces),CultureInfo.InvariantCulture);
		}

		///<summary>Rounded to cents exactly as the service rounds (core-writes.md; crates/core table.rs): half a cent away from zero.</summary>
		private static double ToCents(double money) {
			return Math.Round(money*100,MidpointRounding.AwayFromZero)/100;
		}

		private static string CleanText(ApiRowField apiRowField,string? text) {
			return apiRowField.IsCleanText ? SOut.StringNote(text) : SOut.StringParam(text);
		}

		private static object? ToStoredDate(ApiRowField apiRowField,DateTime dateTime) {
			if(dateTime.Year<YEAR_MIN) {
				return null;
			}
			DateTime dateTimeWall=apiRowField.Column.Kind==ApiRowKind.Date ? dateTime.Date : dateTime.AddTicks(-(dateTime.Ticks%TimeSpan.TicksPerSecond));
			return DateTime.SpecifyKind(dateTimeWall,DateTimeKind.Unspecified);
		}

		private static TimeSpan ToWholeSeconds(TimeSpan timeSpan) {
			return new TimeSpan(timeSpan.Ticks-timeSpan.Ticks%TimeSpan.TicksPerSecond);
		}
		#endregion The program's side

		#region The API's side
		internal static JsonNode? ToNode(ApiRowField apiRowField,object? value) {
			switch(apiRowField.Column.Kind) {
				case ApiRowKind.Key:
				case ApiRowKind.Whole:
				case ApiRowKind.Colour:
					return value==null ? null : JsonValue.Create((long)value);
				case ApiRowKind.Number:
				case ApiRowKind.Money:
					//Not finite: no JSON number says it (ToSend refuses it).
					return double.IsFinite((double)value!) ? JsonValue.Create((double)value) : null;
				case ApiRowKind.Interval:
					DbInterval interval=new DbInterval(checked((int)(long)value!));
					return new JsonObject { [nameof(DbInterval.Years)]=interval.Years,[nameof(DbInterval.Months)]=interval.Months,[nameof(DbInterval.Weeks)]=interval.Weeks,[nameof(DbInterval.Days)]=interval.Days };
				case ApiRowKind.YesNo:
					return JsonValue.Create((bool)value!);
				case ApiRowKind.Text:
				case ApiRowKind.Enum:
					return value==null ? null : JsonValue.Create((string)value);
				case ApiRowKind.Flags:
					//Every named value whose bits are all set, as the API answers it.
					return new JsonArray(apiRowField.Column.ApiRowEnum!.Members.Where(x => x.value!=0 && ((long)value! & x.value)==x.value)
						.Select(x => (JsonNode?)JsonValue.Create(x.name)).ToArray());
				case ApiRowKind.Date:
					return value==null ? null : JsonValue.Create(((DateTime)value).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
				case ApiRowKind.DateTime:
					return value==null ? null : JsonValue.Create(PracticeClock.ToApiText((DateTime)value));
				case ApiRowKind.Time:
					TimeSpan timeSpan=((TimeSpan)value!).Duration();
					return JsonValue.Create(((TimeSpan)value<TimeSpan.Zero ? "-" : "")+((long)timeSpan.TotalHours).ToString("00",CultureInfo.InvariantCulture)
						+timeSpan.ToString("':'mm':'ss",CultureInfo.InvariantCulture));
				default:
					throw new InvalidOperationException("A column kind without its mapping: "+apiRowField.Column.Kind);
			}
		}

		///<summary>The column of an answer in its normal form. Throws ApiException (invalid_answer) when it is missing or is not of the column's kind; the
		///answer is input like any other. A name of an enum or a flag this build does not know is null or left out: the program then has no word for
		///it either, and it is the same unknown value on both sides of a comparison.</summary>
		public static object? FromAnswer(ApiRowField apiRowField,JsonObject jsonObject,string operationId) {
			if(!jsonObject.TryGetPropertyValue(apiRowField.Column.Name,out JsonNode? jsonNode)) {
				if(ApiLeftOut.IsNoNameWhenMissing(apiRowField)) {
					return null;
				}
				throw MakeInvalidAnswer(operationId,apiRowField.Column.Name);
			}
			try {
				return FromNode(apiRowField,jsonNode);
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is FormatException || ex is OverflowException || ex is ArgumentException
				|| ex is JsonException)
			{
				throw MakeInvalidAnswer(operationId,apiRowField.Column.Name);//the reason could quote the value
			}
		}

		///<summary>what: the member, never its value. Each leaves a line in the log: some windows only leave a button or a part out when they get this.</summary>
		public static ApiException MakeInvalidAnswer(string operationId,string what) {
			ApiLog.Write(operationId+": the answer cannot be used, for this member: "+what);
			return ApiException.MakeUnread(operationId,200,"The OpenPMS API's answer to "+operationId+" cannot be used: "+what+" is missing or is not what it should be.");
		}

		private static object? FromNode(ApiRowField apiRowField,JsonNode? jsonNode) {
			ApiRowKind apiRowKind=apiRowField.Column.Kind;
			if(jsonNode==null) {
				//An enum's null is a number the API has no name for.
				if(apiRowField.Column.IsNullable || apiRowKind==ApiRowKind.Enum) {
					return null;
				}
				throw new FormatException("null");
			}
			switch(apiRowKind) {
				case ApiRowKind.Key:
					long key=jsonNode.GetValue<long>();
					return key==0 ? (object?)null : key;
				case ApiRowKind.Whole:
				case ApiRowKind.Colour:
					return jsonNode.GetValue<long>();
				case ApiRowKind.Number:
				case ApiRowKind.Money:
					double number=jsonNode.GetValue<double>();
					return ToStoredNumber(apiRowField,apiRowField.FieldInfo.FieldType==typeof(float) ? (object)(float)number : number);
				case ApiRowKind.Interval:
					int[] arrayParts=new[] { nameof(DbInterval.Days),nameof(DbInterval.Weeks),nameof(DbInterval.Months),nameof(DbInterval.Years) }.Select(x => jsonNode.AsObject()[x]?.GetValue<int>()??0).ToArray();
					if(arrayParts.Any(x => x<0 || x>255) || arrayParts[3]>127) {
						throw new OverflowException("interval");//more than the program's number holds
					}
					return (long)new DbInterval(arrayParts[0],arrayParts[1],arrayParts[2],arrayParts[3]).ToInt();
				case ApiRowKind.YesNo:
					return jsonNode.GetValue<bool>();
				case ApiRowKind.Text:
					return CleanText(apiRowField,jsonNode.GetValue<string>());
				case ApiRowKind.Enum:
					string name=jsonNode.GetValue<string>();
					return apiRowField.Column.ApiRowEnum!.GetValue(name)==null ? null : name;
				case ApiRowKind.Flags:
					return jsonNode.AsArray().Aggregate(0L,(bits,x) => bits
						|(apiRowField.Column.ApiRowEnum!.GetValue((x??throw new FormatException("null")).GetValue<string>())??0));
				case ApiRowKind.Date:
					return ToStoredDate(apiRowField,DateTime.ParseExact(jsonNode.GetValue<string>(),"yyyy-MM-dd",CultureInfo.InvariantCulture));
				case ApiRowKind.DateTime:
					return ToStoredDate(apiRowField,PracticeClock.FromApi(jsonNode.Deserialize<DateTimeOffset>()));
				case ApiRowKind.Time:
					return ToTimeSpan(jsonNode.GetValue<string>());
				default:
					throw new InvalidOperationException("A column kind without its mapping: "+apiRowKind);
			}
		}

		///<summary>Hours of an answer (-1:30:00). Throws FormatException.</summary>
		internal static TimeSpan ToTimeSpan(string text) {
			Match match=_regexTime.Match(text);
			if(!match.Success) {
				throw new FormatException("time");
			}
			TimeSpan timeSpan=new TimeSpan(int.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture),
				int.Parse(match.Groups[3].Value,CultureInfo.InvariantCulture),int.Parse(match.Groups[4].Value,CultureInfo.InvariantCulture));
			return match.Groups[1].Value=="-" ? timeSpan.Negate() : timeSpan;
		}

		///<summary>A row of the table's class from an answer, every described column set; the columns the API does not serve stay as the class makes
		///them. An enum name this build does not know becomes the member of number 0. A column that is left out of the answer (ApiLeftOut) stays empty, and the row says that it is not known.
		///Throws ApiException (invalid_answer).</summary>
		public static TableBase FromJson(ApiRowTable apiRowTable,JsonObject jsonObject,string operationId) {
			TableBase row=(TableBase)Activator.CreateInstance(apiRowTable.TypeRow)!;
			row.SetColumnsNotKnown(apiRowTable.Fields.Where(x => ApiLeftOut.IsLeftOut(x,jsonObject)).Select(x => x.Column.Name).ToArray());
			foreach(ApiRowField apiRowField in apiRowTable.Fields) {
				if(row.IsColumnNotKnown(apiRowField.Column.Name)) {
					if(apiRowField.Column.Kind==ApiRowKind.Text) {
						apiRowField.FieldInfo.SetValue(row,"");//the program's rows have no null text
					}
					continue;
				}
				object? value=FromAnswer(apiRowField,jsonObject,operationId);
				try {
					apiRowField.FieldInfo.SetValue(row,ToFieldValue(apiRowField,value));
				}
				catch(OverflowException) {//a number too large for the class's field
					throw MakeInvalidAnswer(operationId,apiRowField.Column.Name);
				}
			}
			return row;
		}

		///<summary>A row that was read to be used (ApiRowReads), as the database holds it: as FromJson, but a text and a number are the answer's own. FromJson makes of them what a save would store (a note
		///without its long blank runs, a number with the column's decimal places), and the program's own read does not. The columns that the API does not serve are as in a new row (0 can mean something: a grade), and not known, as those left out.
		///Throws ApiException (invalid_answer).</summary>
		public static TableBase FromRead(ApiRowTable apiRowTable,JsonObject jsonObject,string operationId) {
			TableBase row=FromJson(apiRowTable,jsonObject,operationId);
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => !row.IsColumnNotKnown(x.Column.Name))) {
				JsonNode? jsonNode=jsonObject[apiRowField.Column.Name];
				if(apiRowField.Column.Kind==ApiRowKind.Text) {
					apiRowField.FieldInfo.SetValue(row,jsonNode?.GetValue<string>()??"");
				}
				else if(apiRowField.Column.Kind==ApiRowKind.Number && apiRowField.FieldInfo.FieldType!=typeof(float)) {
					apiRowField.FieldInfo.SetValue(row,Convert.ChangeType(jsonNode!.GetValue<double>(),apiRowField.FieldInfo.FieldType,CultureInfo.InvariantCulture));
				}
			}
			foreach(ApiRowField apiRowField in apiRowTable.FieldsNotServed.Where(x => x.FieldInfo.FieldType==typeof(string))) {
				apiRowField.FieldInfo.SetValue(row,"");//the program's rows have no null text
			}
			row.SetColumnsNotKnown(apiRowTable.Fields.Select(x => x.Column.Name).Where(x => row.IsColumnNotKnown(x)).Concat(apiRowTable.NotServed.Keys).ToArray());
			if(row is Benefit benefit) {
				benefit.YearlyMaximum=ToYearlyMaximum(jsonObject);
			}
			if(row is DbProcedure procedure) {//READS-TP: beside the columns
				procedure.IsLingualClassV=jsonObject[nameof(DbProcedure.IsLingualClassV)]?.GetValue<bool>();
			}
			if(row is ProgramProperty programProperty && !programProperty.IsValueTold() && jsonObject[nameof(ApiProgramProperty.IsSet)]?.GetValue<bool>()==false) {
				programProperty.SetValueTyped("");//READS-SETUP: nothing is stored, and that is no secret: who asks whether a credential is entered knows it
			}
			NoteMaskedSsn(row);
			if(row is Patient patient && jsonObject.TryGetPropertyValue("AgeYears",out JsonNode? jsonNodeAge)) {//PLAIN-READS: beside the columns, so that an age is known where the birth date is not
				PatientsArea.PatientEditReads.TakeAge(patient,jsonNodeAge?.GetValue<int>());
			}
			return row;
		}

		///<summary>READS-EDITPAT: puts the named columns of a part of an answer into a row of which the answer has no more. Texts and numbers are the answer's own, as in FromRead.
		///Throws ApiException (invalid_answer) for one that is missing.</summary>
		public static void Fill(TableBase row,JsonObject jsonObject,string operationId,params string[] arrayColumns) {
			ApiRowTable apiRowTable=ApiRowTables.Get(row.GetType());
			foreach(string column in arrayColumns) {
				ApiRowField apiRowField=apiRowTable.Fields.First(x => x.Column.Name==column);
				object? value=FromAnswer(apiRowField,jsonObject,operationId);
				apiRowField.FieldInfo.SetValue(row,apiRowField.Column.Kind==ApiRowKind.Text ? jsonObject[column]?.GetValue<string>()??"" : ToFieldValue(apiRowField,value));
			}
			NoteMaskedSsn(row);
		}

		///<summary>PLAIN-READS: a Social Security number that came as the API's mask is one that is not known here (Patient.IsSsnMasked).</summary>
		private static void NoteMaskedSsn(TableBase row) {
			if(row is Patient patient && PatientsArea.PatientCalls.IsSsnMask(patient.SsnShown)) {
				patient.AddColumnNotKnown(nameof(Patient.SSN));
			}
		}

		///<summary>What staff decided about a limit and the yearly maximum: a member of every benefit that the API answers with, and no column of the table (docs/specs/yearly-maximum-mark.md, section 7). Undecided when
		///the API leaves it out.</summary>
		public static EnumYearlyMaximum ToYearlyMaximum(JsonObject jsonObjectBenefit) {
			return Enum.TryParse((string?)jsonObjectBenefit[nameof(Benefit.YearlyMaximum)],out EnumYearlyMaximum yearlyMaximum) && Enum.IsDefined(yearlyMaximum) ? yearlyMaximum : EnumYearlyMaximum.Undecided;
		}

		private static object ToFieldValue(ApiRowField apiRowField,object? value) {
			Type type=apiRowField.FieldInfo.FieldType;
			switch(apiRowField.Column.Kind) {
				case ApiRowKind.Colour:
					return Color.FromArgb(checked((int)(long)value!));
				case ApiRowKind.Interval:
					return new DbInterval(checked((int)(long)value!));
				case ApiRowKind.Enum:
					return Enum.ToObject(type,value==null ? (apiRowField.Column.IsNullUnknown ? ApiRowColumn.UnknownNumber : 0L) : apiRowField.Column.ApiRowEnum!.GetValue((string)value)!.Value);
				case ApiRowKind.Flags:
					return Enum.ToObject(type,(long)value!);
				case ApiRowKind.Date:
				case ApiRowKind.DateTime:
					return value??DateTime.MinValue;
				case ApiRowKind.Key:
					return Convert.ChangeType(value??0L,type,CultureInfo.InvariantCulture);
				case ApiRowKind.Whole:
				case ApiRowKind.Number:
				case ApiRowKind.Money:
					return Convert.ChangeType(value!,type,CultureInfo.InvariantCulture);
				default:
					return value!;
			}
		}
		#endregion The API's side
	}
}
