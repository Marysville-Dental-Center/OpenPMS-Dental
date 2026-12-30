// The complete run (docs/specs/complete-run.md): windows that nothing opened in a run, made and shown directly, with the kit's made-up rows for what they need.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using MySqlConnector;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ApiTrialTests.Windows {
	public sealed class DirectOrder {
		public List<string> Windows { get; set; }=new List<string>();
		///<summary>By the name of the row's class: some rows, first those of the run's patient, each column as the database's text.</summary>
		public Dictionary<string,List<Dictionary<string,string>>> Rows { get; set; }=new Dictionary<string,List<Dictionary<string,string>>>();
	}

	///<summary>A window gets what its constructor and its public members ask for by their types and names: a row of that kind, a list of them, a number of theirs. What it needs beyond that is said, and not
	///made up. Nothing is saved in such a window: what it holds may not belong together.</summary>
	public static class DirectOpen {
		///<summary>Stands in the journal as the window that they were opened from.</summary>
		public const string WINDOW="(directly)";
		private const int ROWS=3;
		///<summary>Of these windows, by the name of the row's class: which rows are of use to it. Others may be of another kind.</summary>
		private static readonly Dictionary<string,(string row,string where)> _dictRowsOfWindow=new Dictionary<string,(string row,string where)> {
			["FormEtrans835Edit"]=("Etrans","EtransMessageTextNum IN(SELECT EtransMessageTextNum FROM etransmessagetext WHERE MessageText LIKE 'ISA%ST*835%')"),
		};

		private static List<Type> GetTableTypes() {
			return typeof(TableBase).Assembly.GetTypes().Where(x => x.IsSubclassOf(typeof(TableBase)) && !x.IsAbstract && x.GetConstructor(Type.EmptyTypes)!=null).ToList();
		}

		private static Type? FindWindow(string name) {
			return new[] { typeof(FormOpenDental).Assembly,typeof(FrmODBase).Assembly }.SelectMany(x => x.GetTypes()).FirstOrDefault(x => x.Name==name && !x.IsAbstract);
		}

		private static IEnumerable<ConstructorInfo> GetConstructors(Type type) {
			return type.GetConstructors().OrderBy(x => x.GetParameters().Length);
		}

		///<summary>Public ones of its own that can be set.</summary>
		private static List<(string name,Type type,Func<object,object?> get,Action<object,object?> set)> GetMembers(Type type) {
			BindingFlags bindingFlags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly;
			return type.GetFields(bindingFlags).Where(x => !x.IsInitOnly).Select(x => (x.Name,x.FieldType,(Func<object,object?>)x.GetValue,(Action<object,object?>)x.SetValue))
				.Concat(type.GetProperties(bindingFlags).Where(x => x.GetSetMethod()!=null && x.GetGetMethod()!=null && x.GetIndexParameters().Length==0)
					.Select(x => (x.Name,x.PropertyType,(Func<object,object?>)(y => x.GetValue(y)),(Action<object,object?>)((y,z) => x.SetValue(y,z))))).ToList();
		}

		///<summary>Of a list or an array of rows: their class.</summary>
		private static Type? GetRowType(Type type) {
			Type? typeItem=type.IsArray ? type.GetElementType() : type.IsGenericType && type.GetGenericArguments().Length==1 ? type.GetGenericArguments()[0] : type;
			return typeItem!=null && typeItem.IsSubclassOf(typeof(TableBase)) ? typeItem : null;
		}

		private static string GetKey(Type type) {
			return type.GetFields().FirstOrDefault(x => x.GetCustomAttribute<CrudColumnAttribute>()?.IsPriKey==true)?.Name??"";
		}

		#region Before the program starts
		///<summary>names: a file with one window in each line.</summary>
		public static DirectOrder Read(TrialDatabaseAddress trialDatabaseAddress,string path,long patNum) {
			DirectOrder directOrder=new DirectOrder { Windows=File.ReadAllLines(path).Select(x => x.Trim()).Where(x => x!="" && !x.StartsWith("#",StringComparison.Ordinal)).ToList() };
			List<Type> listTypes=GetTableTypes();
			HashSet<Type> hashSetTypes=new HashSet<Type>();
			foreach(Type type in directOrder.Windows.Select(FindWindow).Where(x => x!=null).Select(x => x!)) {
				foreach((string name,Type typeNeeded) in GetConstructors(type).SelectMany(x => x.GetParameters()).Select(x => (x.Name??"",x.ParameterType)).Concat(GetMembers(type).Select(x => (x.name,x.type)))) {
					Type? typeRow=GetRowType(typeNeeded)??(typeNeeded==typeof(long) ? listTypes.FirstOrDefault(x => string.Equals(GetKey(x),name,StringComparison.OrdinalIgnoreCase)) : null);
					if(typeRow!=null) {
						hashSetTypes.Add(typeRow);
					}
				}
			}
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			foreach(Type type in hashSetTypes) {
				directOrder.Rows[type.Name]=ReadRows(mySqlConnection,type,"",patNum);
			}
			foreach((string window,(string row,string where)) in _dictRowsOfWindow.Where(x => directOrder.Windows.Contains(x.Key))) {
				directOrder.Rows[window+"/"+row]=ReadRows(mySqlConnection,listTypes.First(x => x.Name==row),where,patNum);
			}
			return directOrder;
		}

		private static List<Dictionary<string,string>> ReadRows(MySqlConnection mySqlConnection,Type type,string where,long patNum) {
			string table=type.GetCustomAttribute<CrudTableAttribute>()?.TableName??"";
			table=string.IsNullOrEmpty(table) ? type.Name.ToLowerInvariant() : table;
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM `"+table+"` "+(where=="" ? "" : "WHERE "+where+" ")+(type.GetField("PatNum")==null ? "" : "ORDER BY PatNum=@patNum DESC ")+"LIMIT "+ROWS,mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@patNum",patNum);
			List<Dictionary<string,string>> listRows=new List<Dictionary<string,string>>();
			try {
				using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
				while(mySqlDataReader.Read()) {
					listRows.Add(Enumerable.Range(0,mySqlDataReader.FieldCount).ToDictionary(mySqlDataReader.GetName,x => ReadText(mySqlDataReader,x),StringComparer.OrdinalIgnoreCase));
				}
			}
			catch(MySqlException ex) when(ex.ErrorCode==MySqlErrorCode.NoSuchTable) {
			}
			return listRows;
		}

		private static string ReadText(MySqlDataReader mySqlDataReader,int column) {
			try {
				return ToText(mySqlDataReader.GetValue(column));
			}
			catch(InvalidCastException) {//a zero date of an old row, as the program reads it
				return ToText(DateTime.MinValue);
			}
		}

		private static string ToText(object value) {
			switch(value) {
				case bool isTrue:
					return isTrue ? "1" : "0";
				case DateTime dateTime:
					return dateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
				case byte[] arrayBytes:
					return Encoding.UTF8.GetString(arrayBytes);
				default:
					return Convert.ToString(value,CultureInfo.InvariantCulture)??"";
			}
		}
		#endregion Before the program starts

		#region In the program
		///<summary>One for each window. Text says why it cannot be made; "" when it can.</summary>
		public static List<Clickable> Find(DirectOrder directOrder,long patNum) {
			List<Clickable> listClickables=new List<Clickable>();
			foreach(string name in directOrder.Windows) {
				Type? type=FindWindow(name);
				Clickable clickable=new Clickable { Key=name,Kind=ClickKind.Button };
				listClickables.Add(clickable);
				if(type==null) {
					clickable.Text="there is no such window";
					continue;
				}
				List<string> listMissing=new List<string>();
				ConstructorInfo? constructorInfo=GetConstructors(type).FirstOrDefault(x => {
					List<string> listUnknown=x.GetParameters().Where(y => !y.HasDefaultValue && !CanMake(y.ParameterType)).Select(y => y.ParameterType.Name).ToList();
					listMissing.AddRange(listUnknown);
					return listUnknown.Count==0;
				});
				if(constructorInfo==null) {
					clickable.Text="it needs "+string.Join(", ",listMissing.Distinct());
					continue;
				}
				clickable.Press=() => Show(type,constructorInfo,directOrder,patNum);
			}
			return listClickables;
		}

		private static void Show(Type type,ConstructorInfo constructorInfo,DirectOrder directOrder,long patNum) {
			if(_dictRowsOfWindow.TryGetValue(type.Name,out (string row,string where) rowsOfWindow) && directOrder.Rows.TryGetValue(type.Name+"/"+rowsOfWindow.row,out List<Dictionary<string,string>>? listRows)) {
				directOrder=new DirectOrder { Windows=directOrder.Windows,Rows=new Dictionary<string,List<Dictionary<string,string>>>(directOrder.Rows) { [rowsOfWindow.row]=listRows } };
			}
			object window=constructorInfo.Invoke(constructorInfo.GetParameters().Select(x => x.HasDefaultValue ? x.DefaultValue : Make(x.ParameterType,x.Name??"",directOrder,patNum)).ToArray());
			foreach((string name,Type typeMember,Func<object,object?> get,Action<object,object?> set) in GetMembers(type)) {
				object? value=get(window);
				if((value==null && (GetRowType(typeMember)!=null || typeMember==typeof(Family))) || (value is long number && number==0 && name.EndsWith("Num",StringComparison.Ordinal))) {
					set(window,Make(typeMember,name,directOrder,patNum));
				}
			}
			if(window is Form form) {
				using(form) {
					form.ShowDialog();
				}
				return;
			}
			((FrmODBase)window).ShowDialog();
		}

		private static bool CanMake(Type type) {
			return type.IsPrimitive || type.IsEnum || GetRowType(type)!=null || new[] { typeof(string),typeof(decimal),typeof(DateTime),typeof(TimeSpan),typeof(Family),typeof(DataTable),typeof(System.Drawing.Image) }
				.Contains(type) || Nullable.GetUnderlyingType(type)!=null || type.IsArray || (type.IsGenericType && type.GetGenericTypeDefinition()==typeof(List<>));
		}

		private static object? Make(Type type,string name,DirectOrder directOrder,long patNum) {
			Type? typeRow=GetRowType(type);
			if(typeRow!=null) {
				List<object> listRows=GetRows(typeRow,directOrder);
				if(typeRow==type) {
					return listRows.FirstOrDefault()??Activator.CreateInstance(type);
				}
				Array array=Array.CreateInstance(typeRow,listRows.Count);
				listRows.ToArray().CopyTo(array,0);
				return type.IsArray ? array : Activator.CreateInstance(typeof(List<>).MakeGenericType(typeRow),array);
			}
			if(type==typeof(long)) {
				if(name.StartsWith("PatNum",StringComparison.OrdinalIgnoreCase)) {
					return patNum;
				}
				string number=directOrder.Rows.Values.Where(x => x.Count>0).Select(x => x[0]).Where(x => string.Equals(x.Keys.First(),name,StringComparison.OrdinalIgnoreCase)).Select(x => x.Values.First()).FirstOrDefault()??"0";
				return long.Parse(number,CultureInfo.InvariantCulture);
			}
			if(type==typeof(string)) {
				return "";
			}
			if(type==typeof(DateTime)) {
				return DateTime.Today;
			}
			if(type==typeof(Family)) {
				return Patients.GetFamily(patNum);
			}
			if(type==typeof(System.Drawing.Image)) {
				return new System.Drawing.Bitmap(40,30);
			}
			if(type==typeof(DataTable)) {
				return new DataTable();
			}
			if(Nullable.GetUnderlyingType(type)!=null) {
				return null;
			}
			return type.IsArray ? Array.CreateInstance(type.GetElementType()!,0) : Activator.CreateInstance(type);
		}

		private static List<object> GetRows(Type type,DirectOrder directOrder) {
			if(!directOrder.Rows.TryGetValue(type.Name,out List<Dictionary<string,string>>? listRows) || listRows.Count==0) {
				return new List<object>();
			}
			DataTable table=new DataTable();
			foreach(string column in listRows[0].Keys) {
				table.Columns.Add(column);
			}
			foreach(Dictionary<string,string> dictionary in listRows) {
				table.Rows.Add(dictionary.Values.ToArray<object>());
			}
			MethodInfo methodInfo=typeof(TableBase).Assembly.GetType("OpenPmsDentalBusiness.Crud."+type.Name+"Crud")?.GetMethod("TableToList",new[] { typeof(DataTable) })
				??throw new InvalidOperationException(type.Name+" has no rows of a table.");
			return ((System.Collections.IEnumerable)methodInfo.Invoke(null,new object[] { table })!).Cast<object>().ToList();
		}
		#endregion In the program
	}
}
