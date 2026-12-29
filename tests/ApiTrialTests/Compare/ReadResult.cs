// READS-G10 (docs/port-notes/READS-G10.md): what a reading method gave, whatever its type, as tables of texts: a DataTable as it is, an object as a table of one row, a list as one row for each element, a
// list within a row as a table of its own. ReadComparer compares two of them. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests {
	public sealed class ReadColumn {
		public string Name { get; }
		///<summary>As the program declares it, "DateTime?" too; "" when nothing tells it (every value is null).</summary>
		public string Type { get; set; }
		///<summary>Of an enum: the member of number 0. "" for any other type.</summary>
		public string NameOfZero { get; set; }="";

		public ReadColumn(string name,string type) {
			Name=name;
			Type=type;
		}
	}

	///<summary>One table of a result. A cell: null is null, "" an empty text, NOT_KNOWN a value that the program refuses to give because the answer came without it.</summary>
	public sealed class ReadTable {
		public const string NOT_KNOWN="\u0001(not known)";
		///<summary>In the table of a list within a row: the key or the place of that row.</summary>
		public const string COLUMN_OF="(of)";
		public const string COLUMN_VALUE="(value)";
		public const string COLUMN_KEY="(key)";
		///<summary>In a DataTable's ExtendedProperties: IsBeside.</summary>
		public const string BESIDE="ReadTableBeside";
		public string Name { get; }
		///<summary>What stands around the rows that were read, such as a report's titles: compared, and not counted as data.</summary>
		public bool IsBeside { get; set; }
		public List<ReadColumn> Columns { get; }=new List<ReadColumn>();
		public List<string?[]> Rows { get; private set; }=new List<string?[]>();
		///<summary>The method gave null: neither an empty list nor an empty object.</summary>
		public bool IsNull { get; set; }
		///<summary>Of a table's class: its primary key. Else "".</summary>
		public string KeyColumn { get; set; }="";

		public ReadTable(string name) {
			Name=name;
		}

		///<summary>-1 when there is none.</summary>
		public int GetPosition(string column) {
			return Columns.FindIndex(x => x.Name==column);
		}

		public string? Get(string?[] row,string column) {
			int position=GetPosition(column);
			return position<0 ? throw new ArgumentException(Name+" has no column "+column+".") : row[position];
		}

		public void RemoveColumn(string column) {
			int position=GetPosition(column);
			if(position<0) {
				return;
			}
			Columns.RemoveAt(position);
			Rows=Rows.Select(x => x.Where((y,i) => i!=position).ToArray()).ToList();
		}

		public void RemoveWhere(Func<string?[],bool> func) {
			Rows.RemoveAll(x => func(x));
		}

		///<summary>By a column of numbers, as a window sorts that shows them.</summary>
		public void SortByNumber(string column) {
			Rows=Rows.OrderBy(x => long.Parse(Get(x,column)??"0",CultureInfo.InvariantCulture)).ToList();
		}

		public void Change(string column,Func<string?,string?> func) {
			int position=GetPosition(column);
			if(position<0) {
				throw new ArgumentException(Name+" has no column "+column+".");
			}
			Rows.ForEach(x => x[position]=func(x[position]));
		}
	}

	public sealed class ReadResult {
		private const int DEPTH_MAX=8;
		///<summary>The tables' first name when the result has none of its own.</summary>
		public const string NAME="result";
		///<summary>In the order in which they were met.</summary>
		public List<ReadTable> Tables { get; }=new List<ReadTable>();

		///<summary>Null when there is none of that name.</summary>
		public ReadTable? Find(string name) {
			return Tables.Find(x => x.Name==name);
		}

		///<summary>For a rule that would else quietly do nothing.</summary>
		public ReadTable Get(string name) {
			return Find(name)??throw new ArgumentException("The result has no table "+name+", only "+string.Join(", ",Tables.Select(x => x.Name))+".");
		}

		///<summary>The rows of its first table, for the report; of the tables within it when it is only their frame (a DataSet).</summary>
		public int CountRows => Tables.Count==0 ? 0 : Tables[0].Columns.Count==0 ? Tables.Where(x => !x.IsBeside).Sum(x => x.Rows.Count) : Tables[0].Rows.Count;

		public static ReadResult Make(object? value) {
			ReadResult readResult=new ReadResult();
			readResult.Add(NAME,value,"",0);
			return readResult;
		}

		#region What it is made of
		private ReadTable GetOrAdd(string name) {
			ReadTable? readTable=Find(name);
			if(readTable==null) {
				readTable=new ReadTable(name);
				Tables.Add(readTable);
			}
			return readTable;
		}

		///<summary>keyOf: of the row that the value is in; "" for the result itself.</summary>
		private void Add(string name,object? value,string keyOf,int depth) {
			if(depth>DEPTH_MAX) {
				throw new InvalidOperationException(name+": "+DEPTH_MAX+" objects within each other are too many to compare. Give the read a smaller result.");
			}
			ReadTable readTable=GetOrAdd(name);
			switch(value) {
				case null:
					readTable.IsNull=true;
					break;
				case DataSet dataSet:
					foreach(DataTable dataTable in dataSet.Tables) {
						Add(name+"."+dataTable.TableName,dataTable,keyOf,depth+1);
					}
					break;
				case DataTable dataTable:
					AddDataTable(readTable,dataTable,keyOf);
					break;
				case IDictionary dictionary:
					//It has no order of its own.
					AddElements(readTable,GetValueType(value.GetType()),dictionary.Keys.Cast<object>().Select(x => (key:ToText(x),value:dictionary[x])).OrderBy(x => x.key,StringComparer.Ordinal).ToList(),keyOf,depth);
					break;
				case IEnumerable enumerable when !IsScalar(value.GetType()):
					AddElements(readTable,GetElementType(value.GetType()),enumerable.Cast<object?>().Select(x => ((string?)null,x)).ToList(),keyOf,depth);
					break;
				default:
					AddElements(readTable,value.GetType(),new List<(string?,object?)> { (null,value) },keyOf,depth);
					break;
			}
		}

		private static void AddDataTable(ReadTable readTable,DataTable dataTable,string keyOf) {
			readTable.IsBeside=dataTable.ExtendedProperties.ContainsKey(ReadTable.BESIDE);
			if(keyOf!="") {
				AddColumn(readTable,ReadTable.COLUMN_OF,"String");
			}
			foreach(DataColumn dataColumn in dataTable.Columns) {
				AddColumn(readTable,dataColumn.ColumnName,Describe(dataColumn.DataType));
			}
			foreach(DataRow dataRow in dataTable.Rows) {
				string?[] arrayRow=new string?[readTable.Columns.Count];
				if(keyOf!="") {
					arrayRow[readTable.GetPosition(ReadTable.COLUMN_OF)]=keyOf;
				}
				foreach(DataColumn dataColumn in dataTable.Columns) {
					arrayRow[readTable.GetPosition(dataColumn.ColumnName)]=ToText(dataRow[dataColumn]);
				}
				readTable.Rows.Add(arrayRow);
			}
		}

		private static int AddColumn(ReadTable readTable,string name,string type) {
			int position=readTable.GetPosition(name);
			if(position<0) {
				readTable.Columns.Add(new ReadColumn(name,type));
				return readTable.Columns.Count-1;
			}
			if(readTable.Columns[position].Type=="") {
				readTable.Columns[position].Type=type;
			}
			return position;
		}

		///<summary>type: of the elements, which gives the columns also to a list that has none.</summary>
		private void AddElements(ReadTable readTable,Type type,List<(string? key,object? value)> listElements,string keyOf,int depth) {
			Type typeOfAll=listElements.Select(x => x.value?.GetType()).Where(x => x!=null).Distinct().ToList() is List<Type?> { Count:1 } listTypes ? listTypes[0]! : type;
			bool isScalar=IsScalar(typeOfAll);
			List<Member> listMembers=isScalar ? new List<Member>() : GetMembers(typeOfAll);
			if(keyOf!="") {
				AddColumn(readTable,ReadTable.COLUMN_OF,"String");
			}
			if(listElements.Any(x => x.key!=null)) {
				AddColumn(readTable,ReadTable.COLUMN_KEY,"String");
			}
			if(isScalar) {
				AddColumn(readTable,ReadTable.COLUMN_VALUE,typeOfAll==typeof(object) ? "" : Describe(typeOfAll));
			}
			foreach(Member member in listMembers.Where(x => !IsTable(x.Type))) {
				int position=AddColumn(readTable,member.Name,member.Type==typeof(object) ? "" : Describe(member.Type));
				if(member.Type.IsEnum) {
					readTable.Columns[position].NameOfZero=Enum.ToObject(member.Type,0).ToString()!;
				}
			}
			string columnKey=readTable.KeyColumn=GetKeyColumn(typeOfAll);
			for(int i=0;i<listElements.Count;i++) {
				Dictionary<string,string?> dictValues=new Dictionary<string,string?>(StringComparer.Ordinal);
				List<(string name,object? value)> listTables=new List<(string name,object? value)>();
				(string? key,object? value)=listElements[i];
				if(value!=null && !isScalar) {
					foreach(Member member in value.GetType()==typeOfAll ? listMembers : GetMembers(value.GetType())) {
						(object? valueMember,bool isKnown)=member.Read(value);
						if(isKnown && IsTable(member.Type==typeof(object) && valueMember!=null ? valueMember.GetType() : member.Type)) {
							listTables.Add((member.Name,valueMember));
						}
						else {
							dictValues[member.Name]=isKnown ? ToText(valueMember) : ReadTable.NOT_KNOWN;
							AddColumn(readTable,member.Name,valueMember!=null ? Describe(valueMember.GetType()) : "");
						}
					}
				}
				else if(!isScalar) {
					AddColumn(readTable,ReadTable.COLUMN_VALUE,"");//an element that is null: every other column is null too, and this one says so
					dictValues[ReadTable.COLUMN_VALUE]="(null)";
				}
				else {
					dictValues[ReadTable.COLUMN_VALUE]=ToText(value);
				}
				string keyRow=dictValues.TryGetValue(columnKey,out string? keyOfRow) && !string.IsNullOrEmpty(keyOfRow) ? keyOfRow! : key??i.ToString(CultureInfo.InvariantCulture);
				if(keyOf!="") {
					dictValues[ReadTable.COLUMN_OF]=keyOf;
				}
				if(key!=null) {
					dictValues[ReadTable.COLUMN_KEY]=key;
				}
				readTable.Rows.Add(readTable.Columns.Select(x => dictValues.TryGetValue(x.Name,out string? text) ? text : null).ToArray());
				foreach((string name,object? valueTable) in listTables) {
					string nameTable=readTable.Name+"."+name;
					if(valueTable==null) {//of one row among many: told there, as the table stands for all of them
						SetLast(readTable,AddColumn(readTable,name,""),"(null)");
						continue;
					}
					Add(nameTable,valueTable,keyOf=="" ? keyRow : keyOf+"/"+keyRow,depth+1);
				}
			}
			//Rows from before a column was met
			for(int i=0;i<readTable.Rows.Count;i++) {
				if(readTable.Rows[i].Length<readTable.Columns.Count) {
					string?[] arrayRow=readTable.Rows[i];
					Array.Resize(ref arrayRow,readTable.Columns.Count);
					readTable.Rows[i]=arrayRow;
				}
			}
		}

		private static void SetLast(ReadTable readTable,int position,string text) {
			string?[] arrayRow=readTable.Rows[readTable.Rows.Count-1];
			if(arrayRow.Length<=position) {
				Array.Resize(ref arrayRow,position+1);
			}
			arrayRow[position]=text;
			readTable.Rows[readTable.Rows.Count-1]=arrayRow;
		}
		#endregion What it is made of

		#region The members of a class
		private sealed class Member {
			public string Name="";
			public Type Type=typeof(object);
			public Func<object,(object? value,bool isKnown)> Read=x => (null,true);
		}

		///<summary>A row of a table by its fields, also those that no column holds (Schedule.Ops), a column that is a property included (TableColumns). Any other class by its public fields and properties.</summary>
		private static List<Member> GetMembers(Type type) {
			if(typeof(TableBase).IsAssignableFrom(type)) {
				return TableColumns.GetFields(type).Where(x => !x.IsStatic).Select(x => new Member { Name=x.Name,Type=x.FieldType,
					Read=y => ApiLeftOut.IsNotKnown((TableBase)y,x.Name) ? (null,false) : (ReadField(x,y),true) }).ToList();
			}
			return type.GetFields(BindingFlags.Instance|BindingFlags.Public).Select(x => new Member { Name=x.Name,Type=x.FieldType,Read=y => (x.GetValue(y),true) })
				.Concat(type.GetProperties(BindingFlags.Instance|BindingFlags.Public).Where(x => x.CanRead && x.GetIndexParameters().Length==0)
					.Select(x => new Member { Name=x.Name,Type=x.PropertyType,Read=y => ReadProperty(x,y) })).ToList();
		}

		///<summary>What the API says of a row, a row of the database says by its other columns (Userod.IsFromCentralManager): the property gives it for both.</summary>
		private static object? ReadField(FieldInfo fieldInfo,object row) {
			object? value=fieldInfo.GetValue(row);
			return value==null && Nullable.GetUnderlyingType(fieldInfo.FieldType)!=null ? row.GetType().GetProperty(fieldInfo.Name)?.GetValue(row) : value;
		}

		///<summary>An amount that the answer says it cannot give throws (UnknownAmount), and so does a column that it came without.</summary>
		private static (object? value,bool isKnown) ReadProperty(PropertyInfo propertyInfo,object value) {
			try {
				return (propertyInfo.GetValue(value),true);
			}
			catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException) {
				return (null,false);
			}
		}

		///<summary>The primary key of a table's class; "" for any other.</summary>
		public static string GetKeyColumn(Type type) {
			return !typeof(TableBase).IsAssignableFrom(type) ? "" : TableColumns.GetFields(type).FirstOrDefault(x => x.GetCustomAttribute<CrudColumnAttribute>()?.IsPriKey??false)?.Name??"";
		}

		private static bool IsScalar(Type type) {
			type=Nullable.GetUnderlyingType(type)??type;
			return type.IsPrimitive || type.IsEnum || type==typeof(string) || type==typeof(decimal) || type==typeof(DateTime) || type==typeof(DateTimeOffset) || type==typeof(DateOnly) || type==typeof(TimeOnly)
				|| type==typeof(TimeSpan) || type==typeof(Guid) || type==typeof(Color) || type==typeof(byte[]) || type==typeof(object) || type==typeof(DBNull) || typeof(Type).IsAssignableFrom(type);
		}

		///<summary>What is not one cell. A list of plain values is one.</summary>
		private static bool IsTable(Type type) {
			return !IsScalar(type) && !IsListOfScalars(type);
		}

		private static bool IsListOfScalars(Type type) {
			return typeof(IEnumerable).IsAssignableFrom(type) && !typeof(IDictionary).IsAssignableFrom(type) && !IsScalar(type) && GetElementType(type)!=typeof(object) && IsScalar(GetElementType(type));
		}

		private static Type GetElementType(Type type) {
			return type.IsArray ? type.GetElementType()! : GetGeneric(type,typeof(IEnumerable<>))?.GetGenericArguments()[0]??typeof(object);
		}

		private static Type GetValueType(Type type) {
			return GetGeneric(type,typeof(IDictionary<,>))?.GetGenericArguments()[1]??typeof(object);
		}

		private static Type? GetGeneric(Type type,Type typeGeneric) {
			return new[] { type }.Concat(type.GetInterfaces()).FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition()==typeGeneric);
		}

		private static string Describe(Type type) {
			Type? typeUnderlying=Nullable.GetUnderlyingType(type);
			if(typeUnderlying!=null) {
				return Describe(typeUnderlying)+"?";
			}
			return IsListOfScalars(type) ? "list of "+Describe(GetElementType(type)) : type.Name;
		}
		#endregion The members of a class

		#region One cell
		///<summary>The same text for the same value and for no other. Amounts keep all their digits, so one cent is seen; how many zeros stand at their end does not count.</summary>
		public static string? ToText(object? value) {
			switch(value) {
				case null:
				case DBNull _:
					return null;
				case string text:
					return text;
				case bool isTrue:
					return isTrue ? "true" : "false";
				case decimal number:
					return ToText(number);
				case double number:
					return Math.Abs(number)<1e15 && (double)(decimal)number==number ? ToText((decimal)number) : number.ToString("R",CultureInfo.InvariantCulture);
				case float number:
					return number.ToString("R",CultureInfo.InvariantCulture);
				case DateTime dateTime:
					return dateTime.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF",CultureInfo.InvariantCulture);
				case DateTimeOffset dateTimeOffset:
					return dateTimeOffset.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF'Z'",CultureInfo.InvariantCulture);
				case TimeSpan timeSpan:
					return timeSpan.ToString("c",CultureInfo.InvariantCulture);
				case Color color:
					return color.ToArgb().ToString("X8",CultureInfo.InvariantCulture);
				case byte[] arrayBytes:
					return arrayBytes.Length.ToString(CultureInfo.InvariantCulture)+" bytes "+Convert.ToHexString(SHA256.HashData(arrayBytes)).Substring(0,16);
				case Enum enumValue:
					return enumValue.ToString();
				case Type type:
					return type.FullName;
				case IFormattable formattable:
					return formattable.ToString(value is DateOnly || value is TimeOnly ? "O" : null,CultureInfo.InvariantCulture);
				case IEnumerable enumerable:
					return ToText(enumerable);
				default:
					return value.ToString();
			}
		}

		private static string ToText(decimal number) {
			return (number/1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture);
		}

		///<summary>In its order; a set, which has none, sorted.</summary>
		private static string ToText(IEnumerable enumerable) {
			List<string> listTexts=enumerable.Cast<object?>().Select(x => ToText(x)??"null").ToList();
			if(GetGeneric(enumerable.GetType(),typeof(ISet<>))!=null) {
				listTexts.Sort(StringComparer.Ordinal);
			}
			StringBuilder stringBuilder=new StringBuilder("[");
			return stringBuilder.AppendJoin(", ",listTexts).Append(']').ToString();
		}
		#endregion One cell
	}
}
