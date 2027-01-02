// API-ROWS (docs/specs/api-rows.md, section 2): the description of a table's rows, as the generated Generated/ApiRowTables.g.cs gives it: which
// class holds a row, where the API serves it, and each column's name and kind. Bound once to the class's fields.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>How a column's value is written in JSON (the values of the contract, OpenPMS-Dental-API-Service docs/core-writes.md, section 4).</summary>
	public enum ApiRowKind {
		///<summary>The row's own key or another row's: a whole number, null for none (0 in the program). Never negative.</summary>
		Key,
		///<summary>A whole number that is not a key: a count, an order, and a column where a negative number has a meaning.</summary>
		Whole,
		///<summary>A number that is not money.</summary>
		Number,
		///<summary>Dollars: the API answers it rounded to cents and rounds what it is sent.</summary>
		Money,
		YesNo,
		///<summary>Never null: "" for none.</summary>
		Text,
		///<summary>YYYY-MM-DD, null for the program's empty date.</summary>
		Date,
		///<summary>RFC 3339 with an offset, whole seconds, null for the program's empty date.</summary>
		DateTime,
		///<summary>A time of day or a length of time: [-]HH:MM:SS.</summary>
		Time,
		///<summary>The member's name.</summary>
		Enum,
		///<summary>A list of the names of the bits set.</summary>
		Flags,
		///<summary>The colour's ARGB number.</summary>
		Colour,
		///<summary>Years, months, weeks and days (the program's Interval).</summary>
		Interval,
	}

	///<summary>Which saves take a column. A column none of them takes is the API's own to write (the key, a time stamp, a count it keeps).</summary>
	[Flags]
	public enum ApiRowUse {
		None=0,
		Create=1,
		Update=2,
		///<summary>An item of the list replaced whole.</summary>
		Replace=4,
	}

	///<summary>An enum of the specification: its members' names and the numbers the program stores. Immutable.</summary>
	public sealed class ApiRowEnum {
		private readonly Dictionary<string,long> _dictValues=new Dictionary<string,long>(StringComparer.Ordinal);
		private readonly Dictionary<long,string> _dictNames=new Dictionary<long,string>();
		public string Name { get; }
		public IReadOnlyList<(string name,long value)> Members { get; }

		public ApiRowEnum(string name,params (string name,long value)[] arrayMembers) {
			Name=name;
			Members=arrayMembers;
			foreach((string nameMember,long value) in arrayMembers) {
				_dictValues.Add(nameMember,value);
				_dictNames.TryAdd(value,nameMember);//of two names for one number the first, as the API answers it
			}
		}

		///<summary>The member's name, or null for a number the specification does not have.</summary>
		public string? GetName(long value) {
			return _dictNames.TryGetValue(value,out string? name) ? name : null;
		}

		public long? GetValue(string name) {
			return _dictValues.TryGetValue(name,out long value) ? value : (long?)null;
		}
	}

	///<summary>One column of a described table. Immutable.</summary>
	public sealed class ApiRowColumn {
		///<summary>The JSON name, which is the class's field and the database's column.</summary>
		public string Name { get; }
		public ApiRowKind Kind { get; }
		public ApiRowUse Uses { get; }
		///<summary>Whether the JSON may be null (no key, no date).</summary>
		public bool IsNullable { get; }
		///<summary>The enum of an Enum or Flags column, else null.</summary>
		public ApiRowEnum? ApiRowEnum { get; }
		///<summary>Whether null means a stored number that the API does not know. In the program's row it is then UnknownNumber, as a row of the database has a number that the program does not know, and never
		///the enum's first member, which says something.</summary>
		public bool IsNullUnknown { get; }
		public const long UnknownNumber=-1;

		public ApiRowColumn(string name,ApiRowKind apiRowKind,ApiRowUse uses,bool isNullable=false,ApiRowEnum? apiRowEnum=null,bool isNullUnknown=false) {
			Name=name;
			Kind=apiRowKind;
			Uses=uses;
			IsNullable=isNullable;
			ApiRowEnum=apiRowEnum;
			IsNullUnknown=isNullUnknown;
		}

		public override string ToString() {
			return Name;
		}
	}

	///<summary>A table the adapter (ApiRowAdapter) can save: the class of its rows, its resource and operations (null: not in the specification) and
	///its columns. Immutable.</summary>
	public sealed class ApiRowTable {
		private readonly Lazy<IReadOnlyList<ApiRowField>> _lazyFields;
		private readonly Lazy<IReadOnlyList<ApiRowField>> _lazyFieldsNotServed;
		public Type TypeRow { get; }
		///<summary>The database table's name.</summary>
		public string TableName { get; }
		///<summary>The collection's path ("/zipcodes").</summary>
		public string Collection { get; }
		///<summary>The primary key's column.</summary>
		public string Key { get; }
		public IReadOnlyList<ApiRowColumn> Columns { get; }
		public ApiOperation? Get { get; }
		///<summary>GET /{collection}: the rows by the filters of the table's own ApiRowFilter class, in pages of at most RowsOfPage.</summary>
		public ApiOperation? List { get; }
		public int RowsOfPage { get; }
		///<summary>The filter of List that takes many keys of the table itself (AptNums), "" while the specification says of none that it does (x-filter).</summary>
		public string KeysFilter { get; }
		///<summary>How many keys KeysFilter takes at once.</summary>
		public int KeysMaximum { get; }
		public ApiOperation? Create { get; }
		public ApiOperation? Update { get; }
		public ApiOperation? Delete { get; }
		///<summary>GET /{collection}/All: the whole list, unpaged, with the list's ETag.</summary>
		public ApiOperation? GetAll { get; }
		///<summary>PUT /{collection}: the list replaced whole.</summary>
		public ApiOperation? ReplaceAll { get; }
		///<summary>What ReplaceAll takes beside Items (what the window saves with its list).</summary>
		public IReadOnlyList<string> ReplaceExtraFields { get; }
		///<summary>What an item of ReplaceAll takes beside the row's columns (something to do with the row, not stored in it).</summary>
		public IReadOnlyList<string> ReplaceItemExtraFields { get; }
		///<summary>The column an item's place in ReplaceAll sets, 0 to n (ItemOrder): never sent in an item, read from the answer. "" for none.</summary>
		public string PlaceColumn { get; }
		///<summary>Database columns of the class the API does not serve, each with the reason (rows.txt).</summary>
		public IReadOnlyDictionary<string,string> NotServed { get; }

		public ApiRowTable(Type typeRow,string tableName,string collection,string key,IReadOnlyList<ApiRowColumn> listColumns,ApiOperation? get=null,
			ApiOperation? create=null,ApiOperation? update=null,ApiOperation? delete=null,ApiOperation? getAll=null,ApiOperation? replaceAll=null,
			IReadOnlyList<string>? replaceExtraFields=null,IReadOnlyList<string>? replaceItemExtraFields=null,string placeColumn="",
			IReadOnlyDictionary<string,string>? notServed=null,ApiOperation? list=null,int rowsOfPage=0,string keysFilter="",int keysMaximum=int.MaxValue)
		{
			TypeRow=typeRow;
			TableName=tableName;
			Collection=collection;
			Key=key;
			Columns=listColumns;
			Get=get;
			List=list;
			RowsOfPage=rowsOfPage;
			KeysFilter=keysFilter;
			KeysMaximum=keysMaximum;
			Create=create;
			Update=update;
			Delete=delete;
			GetAll=getAll;
			ReplaceAll=replaceAll;
			ReplaceExtraFields=replaceExtraFields??Array.Empty<string>();
			ReplaceItemExtraFields=replaceItemExtraFields??Array.Empty<string>();
			PlaceColumn=placeColumn;
			NotServed=notServed??new Dictionary<string,string>();
			_lazyFields=new Lazy<IReadOnlyList<ApiRowField>>(() => Columns.Select(x => new ApiRowField(TypeRow,x)).ToArray());
			_lazyFieldsNotServed=new Lazy<IReadOnlyList<ApiRowField>>(() => NotServed.Keys
				.Select(x => new ApiRowField(TypeRow,new ApiRowColumn(x,ApiRowKind.Text,ApiRowUse.None))).ToArray());
		}

		///<summary>The columns with the class's fields, found by reflection once. Throws InvalidOperationException for a column the class does not have.
		///</summary>
		public IReadOnlyList<ApiRowField> Fields => _lazyFields.Value;

		///<summary>The fields of the columns the API does not serve: read only to see that a save would not lose one.</summary>
		public IReadOnlyList<ApiRowField> FieldsNotServed => _lazyFieldsNotServed.Value;

		public ApiRowField FieldKey => Fields.First(x => x.Column.Name==Key);

		///<summary>The operations of the table that a save uses. List is none of them: no save reads by filters.</summary>
		public IEnumerable<ApiOperation> GetOperations() {
			return new[] { Get,Create,Update,Delete,GetAll,ReplaceAll }.Where(x => x!=null).Select(x => x!);
		}

		///<summary>The database columns of a table class as the program's generated writers see them: its public instance fields but those marked
		///IsNotDbColumn. A property is never a column: it is the XML form of a field XML cannot write (a colour, a TimeSpan), which is marked
		///XmlIgnore and is the column.</summary>
		public static IReadOnlyList<FieldInfo> GetDbFields(Type typeRow) {
			return TableColumns.GetFields(typeRow)
				.Where(x => !x.IsStatic && !(x.GetCustomAttribute<CrudColumnAttribute>()?.IsNotDbColumn??false)).ToList();
		}
	}

	///<summary>A column with the class's field that holds it, and what the program's own writers do with it (CrudColumn's SpecialType).</summary>
	public sealed class ApiRowField {
		private readonly CrudSpecialColType _crudSpecialColType;
		public ApiRowColumn Column { get; }
		public FieldInfo FieldInfo { get; }
		///<summary>The decimal places a number is stored with (2 but where the class says otherwise).</summary>
		public int DecimalPlaces { get; }

		public ApiRowField(Type typeRow,ApiRowColumn apiRowColumn) {
			Column=apiRowColumn;
			FieldInfo=TableColumns.GetField(typeRow,apiRowColumn.Name)
				??TableColumns.GetFields(typeRow).SingleOrDefault(x => string.Equals(x.Name,apiRowColumn.Name,StringComparison.OrdinalIgnoreCase))//EhrLabResult.referenceRange: to the database it is one name too
				??throw new InvalidOperationException(typeRow.Name+" has no field "+apiRowColumn.Name+".");
			CrudColumnAttribute? crudColumnAttribute=FieldInfo.GetCustomAttribute<CrudColumnAttribute>();
			_crudSpecialColType=crudColumnAttribute?.SpecialType??CrudSpecialColType.None;
			DecimalPlaces=_crudSpecialColType.HasFlag(CrudSpecialColType.Double) ? crudColumnAttribute!.DecimalPlaces : 2;
		}

		///<summary>The database or the program sets it (the time stamp, the date a row was entered): the program's writers leave the row's value out of
		///an insert and an update, so it is never sent, never a change and never a conflict.</summary>
		public bool IsStamp => (_crudSpecialColType & (CrudSpecialColType.TimeStamp|CrudSpecialColType.DateEntry|CrudSpecialColType.DateTEntry))!=0;

		///<summary>An insert sets it to now whatever the row holds (an update may change it), so a create leaves it to the API.</summary>
		public bool IsStampOnInsert => (_crudSpecialColType & (CrudSpecialColType.DateEntryEditable|CrudSpecialColType.DateTEntryEditable))!=0;

		///<summary>The program's update leaves it alone (a routine of its own changes it).</summary>
		public bool IsExcludedFromUpdate => _crudSpecialColType.HasFlag(CrudSpecialColType.ExcludeFromUpdate);

		///<summary>A note: the program's writers drop its null characters and shorten long runs of blank space.</summary>
		public bool IsCleanText => _crudSpecialColType.HasFlag(CrudSpecialColType.CleanText);

		public bool HasSpecialType(CrudSpecialColType crudSpecialColType) {
			return (_crudSpecialColType & crudSpecialColType)!=0;
		}

		public object? GetValue(TableBase row) {
			object? value=FieldInfo.GetValue(row);
			if(value==null && Nullable.GetUnderlyingType(FieldInfo.FieldType)!=null) {//what the API says of a row and a row of the database says by its columns (a user's number in a Central Manager)
				return row.GetType().GetProperty(Column.Name)?.GetValue(row);
			}
			return value;
		}
	}

	public static partial class ApiRowTables {
		private static readonly Lazy<ApiRowTable[]> _lazyAll=new Lazy<ApiRowTable[]>(MakeAll);
		private static readonly Lazy<Dictionary<Type,ApiRowTable>> _lazyByType=new Lazy<Dictionary<Type,ApiRowTable>>(() => All.ToDictionary(x => x.TypeRow));

		public static IReadOnlyList<ApiRowTable> All => _lazyAll.Value;

		///<summary>Throws ArgumentException for a class rows.txt does not name.</summary>
		public static ApiRowTable Get(Type typeRow) {
			return _lazyByType.Value.TryGetValue(typeRow,out ApiRowTable? apiRowTable) ? apiRowTable
				: throw new ArgumentException(typeRow.Name+" is not described: add it to tools/api-client/rows.txt and regenerate.",nameof(typeRow));
		}

		public static ApiRowTable Get<T>() where T:TableBase {
			return Get(typeof(T));
		}
	}
}
