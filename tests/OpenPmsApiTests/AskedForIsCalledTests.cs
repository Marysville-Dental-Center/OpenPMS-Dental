// ASK-ONLY-USED (docs/port-notes/ASK-ONLY-USED.md): every operation that the program asks the server for, before it uses an area or a feature, is one that it also calls. A name that nothing calls
// keeps the server from ever taking that operation away: without it the whole area counts as not served. The compiled program is read, not run.
// An operation is called where its description is used outside the lists themselves, where its name is given to a request, or where a row of its table is read or saved; what a helper for any row
// does counts for each row that is given to it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests.DatabasePaths;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AskedForIsCalledTests {
		private static readonly string[] _arrayUi=new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalGraph","ImagingCapture","RdlViewer" };
		private static readonly string[] _arrayOther=new[] { "RdlEngine","OpenPmsDentalBusiness","CodeBase","DataConnectionBase","OpenPmsDentalStorage","SparksToothChart" };
		private const string API="OpenPmsDentalBusiness.Api.";
		///<summary>Where a name alone is no call: the lists asked for, and the questions about an operation (its words, whether a save may be repeated). Class.Method, and the field that a list goes to.</summary>
		private static readonly Regex _regexNamesOnly=new Regex(@"OperationIds|_arrayOperation|_hashSetClaimSends|_dictOther|<Operations>|<Part|^AppointmentOperations\.\.cctor|^MoneySaves\.\.cctor>_hashSet"
			+@"|^ApiException\.|^ApiTransport\.HasOwnBusyText|^ProcedureCalls\.GetWhat|GetTextMaybeDone|^ApiRowTables\.|^ApiKeptSaves\.IsTakingAway");
		///<summary>Operations that have the name of a control as well: their names in the code say nothing.</summary>
		private static readonly string[] _arrayNamesOfControls=new[] { "listAccounts","listCarriers","listClinics","listLetters" };
		///<summary>What the ways to read and save rows call, by their names.</summary>
		private static readonly Dictionary<string,string[]> _dictWays=new Dictionary<string,string[]>(StringComparer.Ordinal) {
			["ApiRows.Insert"]=new[] { "Create" },["ApiRows.Update"]=new[] { "Update","Get" },["ApiRows.Delete"]=new[] { "Delete","Get" },["ApiRows.Sync"]=new[] { "GetAll","ReplaceAll" },
			["ApiRows.Get"]=new[] { "Get" },["ApiRows.GetMany"]=new[] { "Get","List" },["ApiRows.List"]=new[] { "List" },["ApiRows.ListWithFlags"]=new[] { "List" },
			["ApiRows.ListWithText"]=new[] { "List" },["ApiRows.Any"]=new[] { "List" },
			["ApiRowAdapter`1.Insert"]=new[] { "Create" },["ApiRowAdapter`1.Update"]=new[] { "Update","Get" },["ApiRowAdapter`1.Delete"]=new[] { "Delete","Get" },
			["ApiRowAdapter`1.Sync"]=new[] { "GetAll","ReplaceAll" },["ApiRowAdapter`1.Get"]=new[] { "Get" },["ApiRowAdapter`1.GetMany"]=new[] { "Get","List" },["ApiRowAdapter`1.Read"]=new[] { "Get" },
		};
		private static readonly string[] _arrayVerbs=new[] { "Get","List","Create","Update","Delete","GetAll","ReplaceAll" };

		///<summary>One call of a way with a type.</summary>
		private sealed class Use {
			///<summary>Class.Method that calls.</summary>
			public string Who="";
			///<summary>The same, with the field that the result goes to.</summary>
			public string Where="";
			public string Way="";
			///<summary>The types that the call gives.</summary>
			public IReadOnlyList<string> ListTypes=Array.Empty<string>();
		}

		[TestMethod]
		public void EveryOperationAskedFor_IsCalled() {
			Dictionary<string,HashSet<string>> dictAsked=GetAsked();
			Assert.IsTrue(dictAsked.Count>=900,"The operations asked for: "+dictAsked.Count);
			HashSet<string> hashSetCalled=GetCalled(out int countRowUses);
			Assert.IsTrue(countRowUses>=500,"The places that read or save a row: "+countRowUses);
			List<string> listProblems=dictAsked.Where(x => !hashSetCalled.Contains(x.Key)).OrderBy(x => x.Key,StringComparer.Ordinal)
				.Select(x => x.Key+": asked for in "+string.Join(", ",x.Value.Order(StringComparer.Ordinal))+", and nothing calls it").ToList();
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"Take the name out of the list, or call the operation.");
		}

		///<summary>So that the test above cannot be content with everything: these are in the client, and the program saves what they are for in another way. One that the program calls one day is taken out here.</summary>
		[TestMethod]
		public void OperationsThatNothingCalls_AreFound() {
			HashSet<string> hashSetCalled=GetCalled(out _);
			CollectionAssert.AreEqual(Array.Empty<string>(),new[] { "deleteDiseaseDef","replaceApptFieldDefs","updateMaintStep","getMaintRecordValue","getClearinghouseMailing","markStatementMailingMailed" }
				.Where(hashSetCalled.Contains).ToArray());
			CollectionAssert.IsSubsetOf(new[] { "updateDiseaseDef","updateApptFieldDef","saveMaintItemSetup","updatePatient" },hashSetCalled.ToList());
		}

		///<summary>An operation, and the lists it is in: those of the areas, and those that a feature asks for.</summary>
		private static Dictionary<string,HashSet<string>> GetAsked() {
			Dictionary<string,HashSet<string>> dictAsked=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
			void Add(string list,IEnumerable<string> enumerableIds) {
				foreach(string operationId in enumerableIds) {
					dictAsked.TryAdd(operationId,new HashSet<string>(StringComparer.Ordinal));
					dictAsked[operationId].Add(list);
				}
			}
			foreach(ApiArea apiArea in Enum.GetValues<ApiArea>()) {
				Add("GetOperationIds("+apiArea+")",ApiRouting.GetOperationIds(apiArea));
				Add("GetReadOperationIds("+apiArea+")",ApiRouting.GetReadOperationIds(apiArea));
			}
			foreach(Type type in typeof(ApiRouting).Assembly.GetTypes().Where(x => x.FullName!.StartsWith(API,StringComparison.Ordinal) && !x.ContainsGenericParameters)) {
				foreach(PropertyInfo propertyInfo in type.GetProperties(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)
					.Where(x => x.Name.Contains("OperationIds",StringComparison.Ordinal) && x.GetIndexParameters().Length==0))
				{
					if(propertyInfo.GetValue(null) is IEnumerable<string> enumerableIds) {
						Add(type.Name+"."+propertyInfo.Name,enumerableIds);
					}
				}
			}
			return dictAsked;
		}

		private static HashSet<string> GetCalled(out int countRowUses) {
			Dictionary<string,string> dictIds=typeof(ApiOperations).GetFields(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).Where(x => x.FieldType==typeof(ApiOperation))
				.ToDictionary(x => x.Name,x => ((ApiOperation)x.GetValue(null)!).OperationId,StringComparer.Ordinal);
			HashSet<string> hashSetIds=dictIds.Values.Concat(ApiRowTables.All.SelectMany(x => _arrayVerbs.Select(y => GetId(x,y)).OfType<string>())).ToHashSet(StringComparer.Ordinal);
			List<(string who,string helper)> listGiven=new List<(string who,string helper)>();//who gives a description to which helper
			ProgramCode programCode=ProgramCode.Read(AppContext.BaseDirectory,_arrayUi,_arrayOther);
			HashSet<string> hashSetCalled=new HashSet<string>(StringComparer.Ordinal);
			List<Use> listUses=new List<Use>();
			Dictionary<string,HashSet<string>> dictVerbsOfMethod=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);//a method that takes a description of a table, and what it takes of it
			foreach(CodeMethod method in programCode.ListMethods.Where(x => x.Il!=null && x.Type.Name!=API+"ApiOperations" && x.Type.Name!=API+"Rows.ApiReferenceLists")) {
				ReadMethod(method,dictIds,hashSetIds,hashSetCalled,listUses,dictVerbsOfMethod,listGiven);
			}
			for(bool isMore=true;isMore;) {//who gives a description to a helper takes of it what the helper takes
				isMore=false;
				foreach((string who,string helper) in listGiven.Where(x => dictVerbsOfMethod.ContainsKey(x.helper))) {
					dictVerbsOfMethod.TryAdd(who,new HashSet<string>(StringComparer.Ordinal));
					foreach(string verb in dictVerbsOfMethod[helper].ToList()) {
						isMore|=dictVerbsOfMethod[who].Add(verb);
					}
				}
			}
			Dictionary<string,HashSet<string>> dictWays=_dictWays.ToDictionary(x => x.Key,x => x.Value.ToHashSet(StringComparer.Ordinal),StringComparer.Ordinal);
			IEnumerable<string> GetVerbs(Use use) {
				if(use.Way=="ApiRowTables.Get") {
					return dictVerbsOfMethod.GetValueOrDefault(use.Who)??Enumerable.Empty<string>();
				}
				if(use.Way.StartsWith("ApiRowReader`",StringComparison.Ordinal)) {
					return use.Way.EndsWith(".Get",StringComparison.Ordinal) ? new[] { "Get" } : new[] { "List" };
				}
				return dictWays.GetValueOrDefault(use.Way)??Enumerable.Empty<string>();
			}
			for(bool isMore=true;isMore;) {//a helper for any row does what those do that it gives its row to
				isMore=false;
				foreach(Use use in listUses.Where(x => x.ListTypes.Any(y => y.StartsWith('!')) && !_dictWays.ContainsKey(x.Who))) {
					dictWays.TryAdd(use.Who,new HashSet<string>(StringComparer.Ordinal));
					foreach(string verb in GetVerbs(use).ToList()) {
						isMore|=dictWays[use.Who].Add(verb);
					}
				}
			}
			Dictionary<string,ApiRowTable> dictTables=ApiRowTables.All.ToDictionary(x => x.TypeRow.FullName!,StringComparer.Ordinal);
			countRowUses=0;
			foreach(Use use in listUses.Where(x => !_regexNamesOnly.IsMatch(x.Where))) {
				foreach(ApiRowTable apiRowTable in use.ListTypes.Where(dictTables.ContainsKey).Select(x => dictTables[x])) {
					countRowUses++;
					hashSetCalled.UnionWith(GetVerbs(use).Select(x => GetId(apiRowTable,x)).OfType<string>());
				}
			}
			return hashSetCalled;
		}

		private static string? GetId(ApiRowTable apiRowTable,string verb) {
			return ((ApiOperation?)typeof(ApiRowTable).GetProperty(verb)!.GetValue(apiRowTable))?.OperationId;
		}

		private static void ReadMethod(CodeMethod method,Dictionary<string,string> dictIds,HashSet<string> hashSetIds,HashSet<string> hashSetCalled,List<Use> listUses,
			Dictionary<string,HashSet<string>> dictVerbsOfMethod,List<(string who,string helper)> listGiven)
		{
			CodeAssembly assembly=method.Type.Assembly;
			byte[] il=method.Il!;
			string who=method.GetShortName();
			List<string> listWaiting=new List<string>();//what stands in front of the field that it goes to
			List<Use> listUsesWaiting=new List<Use>();
			void Finish(string field) {
				string where=field=="" ? who : who+">"+field;
				if(!_regexNamesOnly.IsMatch(where)) {
					hashSetCalled.UnionWith(listWaiting);
				}
				listUsesWaiting.ForEach(x => x.Where=where);
				listUses.AddRange(listUsesWaiting);
				listWaiting.Clear();
				listUsesWaiting.Clear();
			}
			for(int position=0;position<il.Length;) {
				OpCode opCode=Instructions.Read(il,ref position);
				int token=Instructions.GetSize(opCode,il,position)==4 ? BitConverter.ToInt32(il,position) : 0;
				position+=Instructions.GetSize(opCode,il,position);
				if(opCode==OpCodes.Ldsfld) {
					string field=assembly.GetFieldName(token);
					if(field.StartsWith(API+"ApiOperations::",StringComparison.Ordinal) && dictIds.TryGetValue(field.Substring(field.LastIndexOf(':')+1),out string? operationId)) {
						listWaiting.Add(operationId);
					}
				}
				else if(opCode==OpCodes.Ldstr) {
					string text=assembly.GetText(token);
					if(hashSetIds.Contains(text) && !_arrayNamesOfControls.Contains(text)) {
						listWaiting.Add(text);
					}
				}
				else if(opCode==OpCodes.Stsfld || opCode==OpCodes.Stfld) {
					if(method.Name==".cctor" || method.Name==".ctor") {
						string field=assembly.GetFieldName(token);
						Finish(field.Substring(field.LastIndexOf(':')+1));
					}
				}
				else if(opCode==OpCodes.Call || opCode==OpCodes.Callvirt || opCode==OpCodes.Newobj || opCode==OpCodes.Ldftn || opCode==OpCodes.Ldvirtftn) {
					MethodName methodName=assembly.GetMethodName(token);
					string way=methodName.TypeName.Substring(methodName.TypeName.LastIndexOfAny(new[] { '.','/' })+1)+"."+methodName.Name;
					if(methodName.TypeName==API+"Rows.ApiRowTable") {
						dictVerbsOfMethod.TryAdd(who,new HashSet<string>(StringComparer.Ordinal));
						if(methodName.Name.StartsWith("get_",StringComparison.Ordinal) && _arrayVerbs.Contains(methodName.Name.Substring(4))) {
							dictVerbsOfMethod[who].Add(methodName.Name.Substring(4));
						}
					}
					else if(methodName.Key.Contains(API+"Rows.ApiRowTable,",StringComparison.Ordinal) || methodName.Key.Contains(API+"Rows.ApiRowTable)",StringComparison.Ordinal)) {
						listGiven.Add((who,way));
					}
					IReadOnlyList<string> listTypes=assembly.GetTypeArguments(token);
					if(listTypes.Count>0 && methodName.TypeName.StartsWith("OpenPmsDental",StringComparison.Ordinal)) {
						listUsesWaiting.Add(new Use { Who=who,Way=way,ListTypes=listTypes });
					}
				}
			}
			Finish("");
		}
	}
}
