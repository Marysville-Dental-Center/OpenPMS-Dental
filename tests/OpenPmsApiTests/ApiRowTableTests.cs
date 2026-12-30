// API-ROWS (docs/specs/api-rows.md, sections 2 and 5): every table of tools/api-client/rows.txt: the program's class and the specification agree column
// by column, and a row comes back the same through the JSON, full and empty. No server and no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiRowTableTests {
		private PrefsFilled _prefsFilled=null!;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
		}

		[TestCleanup]
		public void TestCleanup() {
			_prefsFilled.Dispose();
			PracticeClock.FuncGetPracticeTimeOverride=null;
		}

		#region The class and the description agree
		[TestMethod]
		public void EveryTable_ClassAndSpecification_Agree() {
			Assert.IsTrue(ApiRowTables.All.Count>=19,"rows.txt lost tables: "+ApiRowTables.All.Count);
			string problems=string.Join(Environment.NewLine,ApiRowTables.All.SelectMany(FindDisagreements));
			Assert.AreEqual("",problems,"The program's class and the specification differ. Correct the one that is wrong; a column the API leaves out on purpose is named in "
				+"tools/api-client/rows.txt with the reason.");
		}

		///<summary>Their own saves write them (rows.txt, "Class!save"): the adapter has none that could be used instead.</summary>
		[TestMethod]
		public void TheClaimsTables_AreOnlyRead() {
			foreach(Type type in new[] { typeof(B.Claim),typeof(B.ClaimProc),typeof(B.ClaimAttach),typeof(B.ClaimTracking),typeof(B.ClaimCondCodeLog),typeof(B.ClaimValCodeLog),typeof(B.ClaimPayment),typeof(B.EobAttach),
				typeof(B.InsBlueBookLog),typeof(B.Etrans),typeof(B.ProcNote) }) {
				ApiRowTable apiRowTable=ApiRowTables.Get(type);
				Assert.IsNotNull(apiRowTable.Get??apiRowTable.List,type.Name);
				Assert.IsTrue(new[] { apiRowTable.Create,apiRowTable.Update,apiRowTable.Delete,apiRowTable.ReplaceAll }.All(x => x==null),type.Name);
			}
			Assert.ThrowsExactly<InvalidOperationException>(() => ApiRows.Insert(new B.Claim { PatNum=5 }));
		}

		[TestMethod]
		public void EveryColumnKind_IsAmongTheTables() {
			CollectionAssert.AreEquivalent(Enum.GetValues(typeof(ApiRowKind)),ApiRowTables.All.Concat(ApiReferenceLists.All.Select(x => x.Table)).SelectMany(x => x.Columns).Select(x => x.Kind).Distinct().ToList());
		}

		///<summary>What differs between the table's class and its description, a line for each; public for a look at tables before they are listed.</summary>
		public static List<string> FindDisagreements(ApiRowTable apiRowTable) {
			List<string> listProblems=new List<string>();
			string name=apiRowTable.TypeRow.Name;
			B.CrudTableAttribute? crudTableAttribute=apiRowTable.TypeRow.GetCustomAttribute<B.CrudTableAttribute>();
			string tableName=string.IsNullOrEmpty(crudTableAttribute?.TableName) ? name.ToLowerInvariant() : crudTableAttribute!.TableName;
			if(tableName!=apiRowTable.TableName) {
				listProblems.Add(name+": the class is table "+tableName+", the specification's "+apiRowTable.TableName+".");
			}
			Dictionary<string,FieldInfo> dictFields=ApiRowTable.GetDbFields(apiRowTable.TypeRow).ToDictionary(x => x.Name,StringComparer.OrdinalIgnoreCase);//as the database: EhrLabResult.referenceRange
			foreach(string column in dictFields.Keys.Where(x => !apiRowTable.NotServed.ContainsKey(x) && !apiRowTable.Columns.Any(y => string.Equals(y.Name,x,StringComparison.OrdinalIgnoreCase)))) {
				listProblems.Add(name+"."+column+": a database column of the class ("+dictFields[column].FieldType.Name+") the specification does not have.");
			}
			foreach(string column in apiRowTable.NotServed.Keys.Where(x => !dictFields.ContainsKey(x))) {
				listProblems.Add(name+"."+column+": named as not served in rows.txt, but no database column of the class.");
			}
			foreach(ApiRowColumn apiRowColumn in apiRowTable.Columns) {
				if(!dictFields.TryGetValue(apiRowColumn.Name,out FieldInfo? fieldInfo)) {
					listProblems.Add(name+"."+apiRowColumn.Name+": the class does not have this column ("+apiRowColumn.Kind+").");
					continue;
				}
				if(!IsFit(apiRowColumn,fieldInfo)) {
					listProblems.Add(name+"."+apiRowColumn.Name+": the class has "+fieldInfo.FieldType.Name+GetSpecial(fieldInfo)+", the specification "+apiRowColumn.Kind+".");
				}
				else if(apiRowColumn.ApiRowEnum!=null) {
					string members=GetMembers(Enum.GetNames(fieldInfo.FieldType).Select(x => (x,Convert.ToInt64(Enum.Parse(fieldInfo.FieldType,x),CultureInfo.InvariantCulture))));
					string membersSpecification=GetMembers(apiRowColumn.ApiRowEnum.Members);
					if(members!=membersSpecification) {
						listProblems.Add(name+"."+apiRowColumn.Name+": the class's "+fieldInfo.FieldType.Name+" is "+members+", the specification's "+membersSpecification+".");
					}
				}
			}
			if(dictFields.TryGetValue(apiRowTable.Key,out FieldInfo? fieldInfoKey) && !(fieldInfoKey.GetCustomAttribute<B.CrudColumnAttribute>()?.IsPriKey??false)) {
				listProblems.Add(name+"."+apiRowTable.Key+": not the class's primary key.");
			}
			return listProblems;
		}

		private static string GetMembers(IEnumerable<(string name,long value)> enumerableMembers) {
			return string.Join(",",enumerableMembers.OrderBy(x => x.value).ThenBy(x => x.name,StringComparer.Ordinal).Select(x => x.name+"="+x.value.ToString(CultureInfo.InvariantCulture)));
		}

		private static B.CrudSpecialColType GetSpecialType(FieldInfo fieldInfo) {
			return fieldInfo.GetCustomAttribute<B.CrudColumnAttribute>()?.SpecialType??B.CrudSpecialColType.None;
		}

		private static string GetSpecial(FieldInfo fieldInfo) {
			return GetSpecialType(fieldInfo)==B.CrudSpecialColType.None ? "" : " ("+GetSpecialType(fieldInfo)+")";
		}

		private static bool IsFit(ApiRowColumn apiRowColumn,FieldInfo fieldInfo) {
			Type type=fieldInfo.FieldType;
			//A DateTime with one of these holds a time; without, the database column is a date.
			bool hasTime=(GetSpecialType(fieldInfo) & (B.CrudSpecialColType.DateT|B.CrudSpecialColType.TimeStamp|B.CrudSpecialColType.DateTEntry
				|B.CrudSpecialColType.DateTEntryEditable))!=0;
			switch(apiRowColumn.Kind) {
				case ApiRowKind.Key:
					return type==typeof(long);
				case ApiRowKind.Whole:
					return type==typeof(int) || type==typeof(long) || type==typeof(byte) || type==typeof(short) || type==typeof(sbyte);
				case ApiRowKind.Number:
				case ApiRowKind.Money:
					return type==typeof(double) || type==typeof(float) || type==typeof(decimal);
				case ApiRowKind.YesNo:
					return type==typeof(bool);
				case ApiRowKind.Text:
					return type==typeof(string);
				case ApiRowKind.Date:
					return type==typeof(DateTime) && !hasTime;
				case ApiRowKind.DateTime:
					return type==typeof(DateTime) && hasTime;
				case ApiRowKind.Time:
					return type==typeof(TimeSpan);
				case ApiRowKind.Enum:
					return type.IsEnum;
				case ApiRowKind.Flags:
					return type.IsEnum && type.GetCustomAttribute<FlagsAttribute>()!=null;
				case ApiRowKind.Colour:
					return type==typeof(Color);
				case ApiRowKind.Interval:
					return type==typeof(B.Interval);
				default:
					return false;
			}
		}
		#endregion The class and the description agree

		#region As the program's own read
		///<summary>API-READS (docs/specs/api-reads.md, section 3.2): what the database holds, read by the program's generated reader (Crud.TableToList) and through the API, is the same in every column of
		///every table: a row with a value in each, one that is NULL in each, and one with the empty values that are stored (the date 0001-01-01).</summary>
		[TestMethod]
		public void EveryTable_ARowOfTheDatabase_IsReadAsTheProgramsOwnReaderReadsIt() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);//no session here
			List<string> listProblems=new List<string>();
			int count=0;
			foreach(ApiRowTable apiRowTable in ApiRowTables.All) {
				Dictionary<string,FieldInfo> dictFields=ApiRowTable.GetDbFields(apiRowTable.TypeRow).ToDictionary(x => x.Name,StringComparer.Ordinal);
				B.TableBase rowFull=MakeFull(apiRowTable,2);
				foreach(string what in new[] { "full","NULL","empty" }) {
					DataTable table=new DataTable();
					foreach(string column in dictFields.Keys) {
						table.Columns.Add(column);
					}
					DataRow dataRow=table.NewRow();
					JsonObject jsonObject=what=="full" ? ApiRowValues.ToJson(apiRowTable,rowFull) : MakeEmptyAnswer(apiRowTable);
					foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => what!="NULL" || x.Column.Name==apiRowTable.Key)) {
						dataRow[apiRowField.Column.Name]=what=="full" || apiRowField.Column.Name==apiRowTable.Key ? ToDatabaseText(apiRowField,rowFull) : ToEmptyDatabaseText(apiRowField);
					}
					jsonObject[apiRowTable.Key]=(long)apiRowTable.FieldKey.GetValue(rowFull)!;
					table.Rows.Add(dataRow);
					B.TableBase rowOwn=ReadByTheProgram(apiRowTable.TypeRow,table);
					B.TableBase rowApi=ApiRowValues.FromRead(apiRowTable,JsonNode.Parse(jsonObject.ToJsonString())!.AsObject(),"getTest");
					foreach(ApiRowField apiRowField in apiRowTable.Fields) {
						count++;
						object? valueOwn=apiRowField.GetValue(rowOwn);
						object? valueApi=apiRowField.GetValue(rowApi);
						if(valueOwn is Color color) {
							valueOwn=color.ToArgb();
							valueApi=((Color)valueApi!).ToArgb();
						}
						if(!Equals(valueOwn,valueApi)) {
							listProblems.Add(apiRowTable.TypeRow.Name+"."+apiRowField.Column.Name+", "+what+": the program's own "+valueOwn+", through the API "+valueApi);
						}
					}
				}
			}
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
			Assert.IsTrue(count>3*1500,"Columns compared: "+count);
		}

		private static B.TableBase ReadByTheProgram(Type typeRow,DataTable table) {
			Type typeCrud=typeof(B.TableBase).Assembly.GetType("OpenPmsDentalBusiness.Crud."+typeRow.Name+"Crud",throwOnError:true)!;
			return (B.TableBase)((System.Collections.IList)typeCrud.GetMethod("TableToList",new[] { typeof(DataTable) })!.Invoke(null,new object[] { table })!)[0]!;
		}

		///<summary>The value as the program's connection gives it from the database.</summary>
		internal static string ToDatabaseText(ApiRowField apiRowField,B.TableBase row) {
			switch(apiRowField.GetValue(row)) {
				case null:
					return "";
				case bool isTrue:
					return isTrue ? "1" : "0";
				case Color color:
					return color.ToArgb().ToString(CultureInfo.CurrentCulture);
				case DateTime dateTime:
					return dateTime.ToString(CultureInfo.CurrentCulture);
				case TimeSpan timeSpan:
					return apiRowField.HasSpecialType(B.CrudSpecialColType.TimeSpanLong) ? timeSpan.Ticks.ToString(CultureInfo.CurrentCulture) : timeSpan.ToString();
				case B.Interval interval:
					return interval.ToInt().ToString(CultureInfo.CurrentCulture);
				case Enum valueEnum:
					return IsStoredByName(apiRowField) ? valueEnum.ToString() : Convert.ToInt64(valueEnum,CultureInfo.InvariantCulture).ToString(CultureInfo.CurrentCulture);
				case object value:
					return Convert.ToString(value,CultureInfo.CurrentCulture)!;
			}
		}

		private static bool IsStoredByName(ApiRowField apiRowField) {
#pragma warning disable CS0618 //the program's readers still have it
			return apiRowField.HasSpecialType(B.CrudSpecialColType.EnumAsString);
#pragma warning restore CS0618
		}

		private static string ToEmptyDatabaseText(ApiRowField apiRowField) {
			switch(apiRowField.Column.Kind) {
				case ApiRowKind.Text:
					return "";
				case ApiRowKind.Date:
				case ApiRowKind.DateTime:
					return DateTime.MinValue.ToString(CultureInfo.CurrentCulture);
				case ApiRowKind.Time:
					return apiRowField.HasSpecialType(B.CrudSpecialColType.TimeSpanLong) ? "0" : "00:00:00";
				case ApiRowKind.Enum:
					return IsStoredByName(apiRowField) ? "" : "0";
				default:
					return "0";
			}
		}

		///<summary>What the API answers for a row that is NULL or empty in every column (the contract's empty values).</summary>
		private static JsonObject MakeEmptyAnswer(ApiRowTable apiRowTable) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowColumn apiRowColumn in apiRowTable.Columns) {
				jsonObject[apiRowColumn.Name]=FakeRowsApi.EmptyValue(apiRowColumn);
			}
			return jsonObject;
		}
		#endregion As the program's own read

		#region Through the JSON and back
		[TestMethod]
		public void EveryTable_ARowWithAValueInEveryColumn_ComesBackEqual() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);//no session here
			foreach(ApiRowTable apiRowTable in ApiRowTables.All) {
				B.TableBase row=MakeFull(apiRowTable,1);
				AssertComesBack(apiRowTable,row);
				JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,row);
				foreach(ApiRowField apiRowField in apiRowTable.Fields) {
					JsonNode? jsonNode=jsonObject[apiRowField.Column.Name];
					Assert.IsNotNull(jsonNode,apiRowTable.TypeRow.Name+"."+apiRowField.Column.Name);
					if(apiRowField.Column!=apiRowTable.FieldKey.Column) {
						Assert.AreEqual(jsonNode.ToJsonString(),ApiRowValues.ToSend(apiRowTable,apiRowField,row)!.ToJsonString());
					}
				}
			}
		}

		[TestMethod]
		public void EveryTable_AnEmptyRow_ComesBackEqual_WithNoKeysNoDatesAndEmptyText() {
			foreach(ApiRowTable apiRowTable in ApiRowTables.All) {
				B.TableBase row=(B.TableBase)Activator.CreateInstance(apiRowTable.TypeRow)!;
				foreach(ApiRowField apiRowField in apiRowTable.Fields) {//nothing the class's constructor sets
					apiRowField.FieldInfo.SetValue(row,apiRowField.FieldInfo.FieldType.IsValueType ? Activator.CreateInstance(apiRowField.FieldInfo.FieldType) : null);
				}
				apiRowTable.FieldKey.FieldInfo.SetValue(row,7L);//a row that is stored always has its key
				JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,row);
				foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => x.Column.Name!=apiRowTable.Key)) {
					string what=apiRowTable.TypeRow.Name+"."+apiRowField.Column.Name;
					string? json=jsonObject[apiRowField.Column.Name]?.ToJsonString();
					switch(apiRowField.Column.Kind) {
						case ApiRowKind.Key:
						case ApiRowKind.Date:
						case ApiRowKind.DateTime:
							Assert.IsNull(json,what);
							break;
						case ApiRowKind.Text:
							Assert.AreEqual("\"\"",json,what);
							apiRowField.FieldInfo.SetValue(row,"");//null text is "" once read
							break;
						case ApiRowKind.Time:
							Assert.AreEqual("\"00:00:00\"",json,what);
							break;
						case ApiRowKind.Flags:
							Assert.AreEqual("[]",json,what);
							break;
					}
				}
				AssertComesBack(apiRowTable,row);
			}
		}

		private static void AssertComesBack(ApiRowTable apiRowTable,B.TableBase row) {
			JsonObject jsonObjectAnswer=JsonNode.Parse(ApiRowValues.ToJson(apiRowTable,row).ToJsonString())!.AsObject();
			B.TableBase rowBack=ApiRowValues.FromJson(apiRowTable,jsonObjectAnswer,"getTest");
			foreach(ApiRowField apiRowField in apiRowTable.Fields) {
				object? value=apiRowField.GetValue(row);
				object? valueBack=apiRowField.GetValue(rowBack);
				if(value is Color color) {
					value=color.ToArgb();//Color.Empty and black without opacity are the same number, which is all the database keeps
					valueBack=((Color)valueBack!).ToArgb();
				}
				Assert.AreEqual(value,valueBack,apiRowTable.TypeRow.Name+"."+apiRowField.Column.Name);
			}
		}

		///<summary>A row with a different value, none empty, in every column; another seed gives other values.</summary>
		public static B.TableBase MakeFull(ApiRowTable apiRowTable,int seed) {
			B.TableBase row=(B.TableBase)Activator.CreateInstance(apiRowTable.TypeRow)!;
			int i=seed*100;
			foreach(ApiRowField apiRowField in apiRowTable.Fields) {
				i++;
				object value=MakeValue(apiRowField,i);
				B.ColumnWidth? columnWidth=value is string ? B.ColumnWidths.Find(apiRowTable.TableName,apiRowField.Column.Name) : null;
				apiRowField.FieldInfo.SetValue(row,columnWidth==null ? value : B.TextFit.Start((string)value,columnWidth));//a longer one is refused
			}
			return row;
		}

		private static object MakeValue(ApiRowField apiRowField,int i) {
			Type type=apiRowField.FieldInfo.FieldType;
			DateTime dateTime=new DateTime(2026,1,5,13,14,15).AddDays(i);
			switch(apiRowField.Column.Kind) {
				case ApiRowKind.Key:
					return 4000000000L+i;
				case ApiRowKind.Whole:
					return Convert.ChangeType(i%100+1,type,CultureInfo.InvariantCulture);
				case ApiRowKind.Number:
				case ApiRowKind.Money:
					return Convert.ChangeType(i+0.25,type,CultureInfo.InvariantCulture);
				case ApiRowKind.YesNo:
					return true;
				case ApiRowKind.Text:
					return (char)('A'+i%26)+" synthetic \"text\" \\ <é> "+i.ToString(CultureInfo.InvariantCulture)+"\r\nsecond line";
				case ApiRowKind.Date:
					return dateTime.Date;
				case ApiRowKind.DateTime:
					return dateTime;
				case ApiRowKind.Time:
					return apiRowField.HasSpecialType(B.CrudSpecialColType.TimeSpanNeg) ? new TimeSpan(-(30+i%60),14,15) : new TimeSpan(9,i%60,15);
				case ApiRowKind.Enum:
					return Enum.ToObject(type,apiRowField.Column.ApiRowEnum!.Members[apiRowField.Column.ApiRowEnum.Members.Count-1].value);
				case ApiRowKind.Flags:
					return Enum.ToObject(type,apiRowField.Column.ApiRowEnum!.Members.Aggregate(0L,(bits,x) => bits|x.value));
				case ApiRowKind.Colour:
					return Color.FromArgb(255,i%255,20,30);
				case ApiRowKind.Interval:
					return new B.Interval(i%28+1,i%4+1,i%12+1,i%10+1);
				default:
					throw new InvalidOperationException("A kind without a value: "+apiRowField.Column.Kind);
			}
		}
		#endregion Through the JSON and back
	}
}
