// docs/specs/api-class-defaults.tsv: what a new row starts with in the program. The OpenPMS API's creates give a column that is not sent the same value (docs/specs/api-trial.md, 4.10).
// Made from the table classes and the source, so that a new default is found when it is written.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClassDefaultsTests {
		///<summary>Set to 1 to write the list anew.</summary>
		private const string ENV_WRITE="OPMS_WRITE_CLASS_DEFAULTS";
		private const string BY_CLASS="class";
		private const string BY_CRUD="insert";
		private static readonly string[] _arrayHeader=new[] {
			"# What a new row starts with in the program, where that is not the empty value of the column's type (0, an empty text, 0001-01-01). Made by ClassDefaultsTests; write it anew with "+ENV_WRITE+"=1.",
			"# Tab-separated: table, column, set by, value.",
			"# Set by \"class\": the value the table class gives a new object, as it is stored. A create that is not sent the column stores this.",
			"# Set by \"insert\": the generated insert writes it whatever the object holds: \"now\", or \"database\" for a time stamp.",
			"# Set by a file and its method: the source text that gives the column another value there. An Insert of the business layer is listed for every column; another method, a window's for example, only",
			"# where it makes the object itself and the class gives the column a value.",
		};
		private static readonly Regex _regexSkip=new Regex(@"/(?:bin|obj|Crud|Generated|TableTypes)/|/ConvertDatabases\w*\.cs$|\.Designer\.cs$",RegexOptions.Compiled);

		private sealed class TableClass {
			public Type Type=typeof(object);
			public string Table="";
			///<summary>By column, without the key.</summary>
			public Dictionary<string,FieldInfo> DictFields=new Dictionary<string,FieldInfo>(StringComparer.Ordinal);
			///<summary>Columns to which the class gives a value.</summary>
			public Dictionary<string,string> DictDefaults=new Dictionary<string,string>(StringComparer.Ordinal);
		}

		[TestMethod]
		public void List_IsWhatTheClassesAndTheSourceSay() {
			string pathList=Path.Combine(FrontDeskTests.FindRoot(),"docs","specs","api-class-defaults.tsv");
			string[] arrayLines=_arrayHeader.Concat(MakeRows()).ToArray();
			if(Environment.GetEnvironmentVariable(ENV_WRITE)=="1") {
				File.WriteAllText(pathList,string.Join("\r\n",arrayLines)+"\r\n",new UTF8Encoding(false));
				Assert.Inconclusive("api-class-defaults.tsv written anew: "+arrayLines.Length+" lines.");
			}
			string[] arrayStored=File.ReadAllLines(pathList);
			Assert.AreEqual("",string.Join("\r\n",arrayStored.Except(arrayLines).Select(x => "no longer so: "+x).Concat(arrayLines.Except(arrayStored).Select(x => "not in the list: "+x))),
				"The OpenPMS API reads this list. Write it anew with "+ENV_WRITE+"=1, look at the difference, and tell the API's side when a row of a class or an insert changed.");
			CollectionAssert.AreEqual(arrayLines,arrayStored,"The order.");
		}

		///<summary>The rows that a wrong default made visible, and one of each kind.</summary>
		[TestMethod]
		public void List_HasTheOnesThatMatter() {
			List<string> listRows=MakeRows();
			foreach(string row in new[] { "patient\tBillingCycleDay\tclass\t1","patientnote\tOrthoMonthsTreatOverride\tclass\t-1","benefit\tPercent\tclass\t-1","benefit\tMonetaryAmt\tclass\t-1",
				"insplan\tHasPpoSubstWriteoffs\tclass\t1","procedurelog\tUnitQty\tclass\t1","procedurelog\tIcdVersion\tclass\tpreference DxIcdVersion","clockevent\tOTimeHours\tclass\t-01:00:00",
				"procedurecode\tProcTime\tclass\t/X/","patient\tSecDateEntry\tinsert\tnow","procedurelog\tDateTStamp\tinsert\tdatabase" }) {
				CollectionAssert.Contains(listRows,row);
			}
			Assert.IsTrue(listRows.Any(x => x.StartsWith("patient\tSecUserNumEntry\tOpenPmsDentalBusiness/Data Interface/Patients.cs Insert\t",StringComparison.Ordinal)),"What an Insert adds.");
		}

		#region The rows
		private static List<string> MakeRows() {
			string root=FrontDeskTests.FindRoot();
			List<TableClass> listTableClasses=GetTableClasses(root);
			List<string> listRows=new List<string>();
			foreach(TableClass tableClass in listTableClasses) {
				listRows.AddRange(tableClass.DictDefaults.Select(x => tableClass.Table+"\t"+x.Key+"\t"+BY_CLASS+"\t"+x.Value));
				foreach(KeyValuePair<string,FieldInfo> pair in tableClass.DictFields) {
					CrudSpecialColType crudSpecialColType=pair.Value.GetCustomAttribute<CrudColumnAttribute>()?.SpecialType??CrudSpecialColType.None;
					if(crudSpecialColType.HasFlag(CrudSpecialColType.TimeStamp)) {
						listRows.Add(tableClass.Table+"\t"+pair.Key+"\t"+BY_CRUD+"\tdatabase");
					}
					else if((crudSpecialColType & (CrudSpecialColType.DateEntry|CrudSpecialColType.DateEntryEditable|CrudSpecialColType.DateTEntry|CrudSpecialColType.DateTEntryEditable))!=0) {
						listRows.Add(tableClass.Table+"\t"+pair.Key+"\t"+BY_CRUD+"\tnow");
					}
				}
			}
			listRows.AddRange(GetSetInSource(root,listTableClasses));
			return listRows.Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		private static List<TableClass> GetTableClasses(string root) {
			List<TableClass> listTableClasses=new List<TableClass>();
			foreach(Type type in typeof(Patient).Assembly.GetTypes().Where(x => x.IsSubclassOf(typeof(TableBase)) && !x.IsAbstract).OrderBy(x => x.Name,StringComparer.Ordinal)) {
				CrudTableAttribute? crudTableAttribute=type.GetCustomAttribute<CrudTableAttribute>();
				if(crudTableAttribute?.IsMissingInGeneral==true) {
					continue;
				}
				TableClass tableClass=new TableClass { Type=type,Table=string.IsNullOrEmpty(crudTableAttribute?.TableName) ? type.Name.ToLowerInvariant() : crudTableAttribute!.TableName };
				foreach(FieldInfo fieldInfo in type.GetFields(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly)) {
					CrudColumnAttribute? crudColumnAttribute=fieldInfo.GetCustomAttribute<CrudColumnAttribute>();
					if(crudColumnAttribute==null || !crudColumnAttribute.IsNotDbColumn && !crudColumnAttribute.IsPriKey) {
						tableClass.DictFields[fieldInfo.Name]=fieldInfo;
					}
				}
				listTableClasses.Add(tableClass);
				string constructor=GetConstructor(root,type.Name);
				Dictionary<string,string> dictOfPrefs=Regex.Matches(constructor,@"\b(\w+)\s*=\s*PrefC\.Get\w+\(PrefName\.(\w+)\)").ToDictionary(x => x.Groups[1].Value,x => x.Groups[2].Value,StringComparer.Ordinal);
				object? instance=dictOfPrefs.Count==0 ? Activator.CreateInstance(type,true) : null;
				foreach(KeyValuePair<string,FieldInfo> pair in tableClass.DictFields) {
					string value=instance!=null ? ToStored(pair.Value,pair.Value.GetValue(instance)) : dictOfPrefs.TryGetValue(pair.Key,out string? prefName) ? "preference "+prefName
						: Regex.Match(constructor,@"\b"+pair.Key+@"\s*=\s*([^;]+);").Groups[1].Value;//The constructor needs the preferences: what it says itself
					if(value!="") {
						tableClass.DictDefaults[pair.Key]=value;
					}
				}
			}
			return listTableClasses;
		}

		private static string GetConstructor(string root,string name) {
			string path=Path.Combine(root,"OpenPmsDentalBusiness","TableTypes",name+".cs");
			return !File.Exists(path) ? "" : Regex.Match(File.ReadAllText(path).Replace("\r\n","\n"),@"\n\t\tpublic "+name+@"\(\)\s*\{(.*?)\n\t\t\}",RegexOptions.Singleline).Groups[1].Value;
		}

		///<summary>"" for the empty value of the type.</summary>
		private static string ToStored(FieldInfo fieldInfo,object? value) {
			CrudSpecialColType crudSpecialColType=fieldInfo.GetCustomAttribute<CrudColumnAttribute>()?.SpecialType??CrudSpecialColType.None;
			switch(value) {
				case null:
					return "";
				case string text:
					return text.Replace("\t"," ").Replace("\r"," ").Replace("\n"," ");
				case bool isTrue:
					return isTrue ? "1" : "";
				case DateTime dateTime:
					return dateTime.Year<1880 ? "" : dateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
				case TimeSpan timeSpan:
					return timeSpan==TimeSpan.Zero ? "" : timeSpan.ToString("c",CultureInfo.InvariantCulture);
				case Color color:
					return color.ToArgb()==0 ? "" : color.ToArgb().ToString(CultureInfo.InvariantCulture);
				case Interval interval:
					return interval.ToInt()==0 ? "" : interval.ToInt().ToString(CultureInfo.InvariantCulture);
				case Enum _:
#pragma warning disable CS0618//EnumAsString is only read here
					if(crudSpecialColType.HasFlag(CrudSpecialColType.EnumAsString)) {
						return value.ToString()!;
					}
#pragma warning restore CS0618
					long number=Convert.ToInt64(value,CultureInfo.InvariantCulture);
					return number==0 ? "" : number.ToString(CultureInfo.InvariantCulture);
				case IConvertible convertible:
					return convertible.ToDouble(CultureInfo.InvariantCulture)==0 ? "" : convertible.ToString(CultureInfo.InvariantCulture);
				default:
					throw new InvalidOperationException(fieldInfo.DeclaringType!.Name+"."+fieldInfo.Name+": a type this list does not know, "+fieldInfo.FieldType.Name);
			}
		}
		#endregion The rows

		#region In the source
		private static IEnumerable<string> GetSetInSource(string root,List<TableClass> listTableClasses) {
			Dictionary<string,TableClass> dictByName=listTableClasses.ToDictionary(x => x.Type.Name,StringComparer.Ordinal);
			foreach(string folder in new[] { "OpenPmsDentalBusiness","OpenPmsDental","WpfControlsOD" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					string relative=Path.GetRelativePath(root,path).Replace('\\','/');
					if(_regexSkip.IsMatch("/"+relative)) {
						continue;
					}
					string text=File.ReadAllText(path).Replace("\r\n","\n");
					text=Regex.Replace(text,@"/\*.*?\*/","",RegexOptions.Singleline);
					text=Regex.Replace(text,@"(?<=^|\s|;|\{|\}|\)|,)//[^\n]*","");
					foreach(string method in Regex.Split(text,@"\n(?=\t\t(?:public|private|internal|protected) )")) {
						Match matchName=Regex.Match(method,@"^\t\t(?:public|private|internal|protected) [^\n(=]*?\b(\w+)\s*\(([^{]*?)\)");
						if(!matchName.Success) {
							continue;
						}
						foreach(string row in GetOfMethod(method,matchName.Groups[1].Value,matchName.Groups[2].Value,relative.Contains("/Data Interface/"),dictByName)) {
							string[] arrayParts=row.Split('\t');
							yield return arrayParts[0]+"\t"+arrayParts[1]+"\t"+relative+" "+matchName.Groups[1].Value+"\t"+arrayParts[2];
						}
					}
				}
			}
		}

		///<summary>Table, column and what it is set to.</summary>
		private static IEnumerable<string> GetOfMethod(string method,string name,string parameters,bool isDataInterface,Dictionary<string,TableClass> dictByName) {
			if(isDataInterface && name.StartsWith("Insert",StringComparison.Ordinal)) {
				foreach(Match match in Regex.Matches(parameters,@"(?:^|,)\s*(?:List<)?(\w+)>?\s+(\w+)")) {
					if(!dictByName.TryGetValue(match.Groups[1].Value,out TableClass? tableClass)) {
						continue;
					}
					foreach((string column,string value) in GetAssigned(method,Regex.Escape(match.Groups[2].Value)+@"(?:\[\w+\])?").Where(x => tableClass.DictFields.ContainsKey(x.Column))) {
						yield return tableClass.Table+"\t"+column+"\t"+value;
					}
				}
			}
			foreach(Match match in Regex.Matches(method,@"(?:\b([\w.]+)\s*=\s*)?\bnew\s+(\w+)\s*(?:\(\s*\)\s*)?(\{[^{}]*\})?")) {
				if(!dictByName.TryGetValue(match.Groups[2].Value,out TableClass? tableClass) || tableClass.DictDefaults.Count==0) {
					continue;
				}
				IEnumerable<(string Column,string Value)> enumerable=Regex.Matches(match.Groups[3].Value,@"[{,]\s*(\w+)\s*=(?!=)\s*((?:[^,()}]|\((?:[^()]|\([^()]*\))*\))+)").Select(x => (x.Groups[1].Value,Clean(x.Groups[2].Value)));
				if(match.Groups[1].Success) {
					string rest=method.Substring(match.Index+match.Length);
					Match matchNext=Regex.Match(rest,@"\b"+Regex.Escape(match.Groups[1].Value)+@"\s*=\s*new\b");//The same name for the next object
					enumerable=enumerable.Concat(GetAssigned(matchNext.Success ? rest.Substring(0,matchNext.Index) : rest,Regex.Escape(match.Groups[1].Value)));
				}
				foreach((string column,string value) in enumerable.Where(x => tableClass.DictDefaults.ContainsKey(x.Column))) {
					yield return tableClass.Table+"\t"+column+"\t"+value;
				}
			}
		}

		private static IEnumerable<(string Column,string Value)> GetAssigned(string text,string patternObject) {
			return Regex.Matches(text,@"(?<![\w.])"+patternObject+@"\.(\w+)\s*=(?!=)\s*([^;]+);").Select(x => (x.Groups[1].Value,Clean(x.Groups[2].Value)))
				.Where(x => !Regex.IsMatch(x.Item2,@"\bCrud\.\w+\.Insert\("));//set after the row is stored
		}

		private static string Clean(string expression) {
			return Regex.Replace(expression,@"\s+"," ").Trim();
		}
		#endregion In the source
	}
}
