// API-READS, L1 (docs/specs/api-reads.md, sections 3.3 and 15.2): the lists that the program keeps in memory, read by getReferenceData in one call from the stand-in (FakeReferenceDataApi): every cache
// that is filled from it has what the program's own reader makes of the same rows, column by column, and a column or a preference that a list comes without says so when it is read. The calls are counted.
// No database exists in this suite. Synthetic data only.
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
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PreferencesArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReferenceDataTests {
		private const BindingFlags STATIC=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>Lists whose caches need another cache as they are filled, and that one first.</summary>
		private static readonly string[] _arrayLast=new[] { "ClaimForms","Operatories" };
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _apiSession=null!;
		private ReferenceData _referenceData=null!;
		private CultureInfo _cultureInfo=null!;
		private FakeReferenceDataApi Fake => _server.ReferenceLists!;

		[TestInitialize]
		public void TestInitialize() {
			ListsStandIn.KeepCaches();
			_cultureInfo=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-GB");//a culture that has translations in memory
			_server=ApiTestKit.StartServer();
			_server.ReferenceLists=new FakeReferenceDataApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			_server.AsOf="series1.1";
			_referenceData=new ReferenceData(() => _apiSession);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			ApiLists.ListsOverride=new ListsInMemory(_referenceData,() => null);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time"),true);
			_server.ClearRequests();
			ClearCaches();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiLists.ListsOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ListsStandIn.RestoreCaches();
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_transport.Dispose();
			_server.Dispose();
			CultureInfo.CurrentCulture=_cultureInfo;
		}

		#region The caches
		///<summary>These lists, or all of them. With the preferences always those that only the jobs write.</summary>
		private ReferenceDataAnswer Read(params string[] arrayNames) {
			return _referenceData.Read((arrayNames.Length==0 ? ApiReferenceLists.All.Select(x => x.Name) : arrayNames).ToDictionary(x => x,x => ""),false,CancellationToken.None);
		}

		private void Fill(ReferenceDataAnswer referenceDataAnswer) {
			_referenceData.Fill(referenceDataAnswer.Lists.Where(x => x.Rows!=null).ToDictionary(x => x.Name,x => _referenceData.ToRows(x)));
		}

		private static IEnumerable<ApiReferenceList> ListsWithACache => ApiReferenceLists.All.Where(x => x.Name!="PrefsOfJobs");

		private static B.IRowsCache? GetCache(ApiReferenceList apiReferenceList) {
			Type type=typeof(B.Cache).Assembly.GetType("OpenPmsDentalBusiness."+apiReferenceList.Name,throwOnError:true)!;
			return type.GetFields(STATIC).Where(x => typeof(B.IRowsCache).IsAssignableFrom(x.FieldType)).Select(x => (B.IRowsCache)x.GetValue(null)!)
				.SingleOrDefault(x => x.TypeRow==apiReferenceList.Table.TypeRow);
		}

		private static List<B.TableBase>? GetRows(ApiReferenceList apiReferenceList) {
			return GetCache(apiReferenceList)!.GetRowsKept();
		}

		private static void ClearCaches() {
			foreach(ApiReferenceList apiReferenceList in ListsWithACache) {
				B.IRowsCache? iRowsCache=GetCache(apiReferenceList);
				iRowsCache?.GetType().GetMethod("ClearCache")!.Invoke(iRowsCache,null);
			}
		}

		private static void SetColumn(B.TableBase row,string column,object value) {
			B.TableColumns.GetField(row.GetType(),column)!.SetValue(row,value);
		}

		///<summary>Three rows of the list with a value in every column.</summary>
		private static List<B.TableBase> MakeRows(ApiReferenceList apiReferenceList) {
			List<B.TableBase> listRows=Enumerable.Range(1,3).Select(x => ApiRowTableTests.MakeFull(apiReferenceList.Table,x)).ToList();
			for(int i=0;i<listRows.Count;i++) {
				switch(listRows[i]) {
					case B.Pref pref:
						pref.PrefName=apiReferenceList.Name=="PrefsOfJobs" ? apiReferenceList.OnlyRows[i] : new[] { nameof(B.PrefName.EasyHideDentalSchools),nameof(B.PrefName.ClinicListIsAlphabetical),nameof(B.PrefName.PracticeTitle) }[i];
						pref.ValueString="0";
						break;
					case B.Userod userod:
						userod.UserNumCEMT=5;//as the API says
						break;
					case B.UserGroup userGroup:
						userGroup.UserGroupNumCEMT=5;
						break;
					case B.LanguageForeign languageForeign:
						languageForeign.Culture="en-GB";
						break;
					case B.ClaimFormItem claimFormItem:
						claimFormItem.ClaimFormNum=((B.ClaimForm)MakeRows(ApiReferenceLists.Get("ClaimForms"))[0]).ClaimFormNum;
						break;
				}
			}
			return listRows;
		}

		private static JsonArray ToJson(ApiReferenceList apiReferenceList,IEnumerable<B.TableBase> enumerableRows) {
			return new JsonArray(enumerableRows.Select(x => (JsonNode?)ApiRowValues.ToJson(apiReferenceList.Table,x)).ToArray());
		}

		private static DataTable ToDataTable(ApiReferenceList apiReferenceList,List<B.TableBase> listRows) {
			DataTable table=new DataTable();
			List<string> listNotServed=apiReferenceList.Table.FieldsNotServed.Select(x => x.Column.Name).ToList();
			foreach(string column in apiReferenceList.Table.Fields.Select(x => x.Column.Name).Concat(listNotServed)) {
				table.Columns.Add(column);
			}
			foreach(B.TableBase row in listRows) {
				DataRow dataRow=table.NewRow();
				foreach(ApiRowField apiRowField in apiReferenceList.Table.Fields) {
					dataRow[apiRowField.Column.Name]=ApiRowTableTests.ToDatabaseText(apiRowField,row);
				}
				foreach(ApiRowField apiRowField in apiReferenceList.Table.FieldsNotServed) {
					dataRow[apiRowField.Column.Name]=ApiRowTableTests.ToDatabaseText(apiRowField,row);
				}
				table.Rows.Add(dataRow);
			}
			return table;
		}

		private void SetAllRows() {
			foreach(ApiReferenceList apiReferenceList in ApiReferenceLists.All) {
				Fake.DictRows[apiReferenceList.Name]=ToJson(apiReferenceList,MakeRows(apiReferenceList));
			}
		}

		private static object? GetComparable(ApiRowField apiRowField,B.TableBase row) {
			object? value=apiRowField.GetValue(row);
			return value is Color color ? color.ToArgb() : value;
		}

		[TestMethod]
		public void EveryList_InOneCall_FillsItsCacheAsTheProgramsOwnReaderDoes() {
			SetAllRows();
			//The program's own way: the rows of a table through each cache's own reader.
			Dictionary<string,List<B.TableBase>> dictOwn=new Dictionary<string,List<B.TableBase>>();
			foreach(ApiReferenceList apiReferenceList in ListsWithACache.OrderBy(x => Array.IndexOf(_arrayLast,x.Name))) {
				List<B.TableBase> listRows=MakeRows(apiReferenceList);
				if(apiReferenceList.Name=="Prefs") {
					listRows.AddRange(MakeRows(ApiReferenceLists.Get("PrefsOfJobs")));
				}
				DataTable table=ToDataTable(apiReferenceList,listRows);
				B.IRowsCache? iRowsCache=GetCache(apiReferenceList);
				Assert.IsNotNull(iRowsCache,apiReferenceList.Name);
				if(apiReferenceList.Name=="Operatories") {//its cache asks the database for the links of online scheduling as well
					dictOwn[apiReferenceList.Name]=B.Crud.OperatoryCrud.TableToList(table).ToList<B.TableBase>();
				}
				else {
					iRowsCache.GetType().GetMethod("FillCacheFromTable")!.Invoke(iRowsCache,new object[] { table });
				}
			}
			foreach(ApiReferenceList apiReferenceList in ListsWithACache.Where(x => !dictOwn.ContainsKey(x.Name)).ToList()) {
				dictOwn[apiReferenceList.Name]=GetRows(apiReferenceList)!;
			}
			ClearCaches();
			ReferenceDataAnswer referenceDataAnswer=Read();
			string query=Uri.UnescapeDataString(_server.GetRequests().Single().PathAndQuery);
			Assert.AreEqual("/api/v1/referencedata?Lists="+string.Join(",",ApiReferenceLists.All.Select(x => x.Name)),query,"The specification has some more, which the program keeps in no cache.");
			Assert.IsNull(GetRows(ApiReferenceLists.Get("Providers")),"Reading changes no cache.");
			Fill(referenceDataAnswer);
			Assert.AreEqual(1,_server.GetRequests().Count);
			int count=0;
			List<string> listProblems=new List<string>();
			foreach(ApiReferenceList apiReferenceList in ListsWithACache) {
				List<B.TableBase> listOwn=dictOwn[apiReferenceList.Name];
				List<B.TableBase> listApi=GetRows(apiReferenceList)!.Where(x => !(x is B.Pref pref && ApiLeftOut.IsNotKnown(pref,"ValueString")) && !(x is B.ForkSetting forkSetting
					&& ApiLeftOut.IsNotKnown(forkSetting,"SettingValue"))).ToList();
				Assert.AreEqual(listOwn.Count,listApi.Count,apiReferenceList.Name);
				Assert.IsTrue(listOwn.Count>0,apiReferenceList.Name);
				List<B.TableBase> listMade=apiReferenceList.Name=="Prefs" ? new List<B.TableBase>() : MakeRows(apiReferenceList);//the preferences have no key of their own here
				ApiRowField? apiRowFieldKey=apiReferenceList.Table.Fields.FirstOrDefault(x => x.Column.Name==apiReferenceList.Table.Key);
				for(int i=0;i<listOwn.Count;i++) {
					foreach(ApiRowField apiRowField in apiReferenceList.Table.Fields) {
						count++;
						if(apiReferenceList.Name=="Prefs" && apiRowField.Column.Name=="Comments") {
							continue;//the program's reader leaves it out
						}
						object? valueOwn=GetComparable(apiRowField,listOwn[i]);
						object? valueApi=GetComparable(apiRowField,listApi[i]);
						if(!Equals(valueOwn,valueApi)) {
							listProblems.Add(apiReferenceList.Name+"."+apiRowField.Column.Name+", row "+i+": the program's own "+valueOwn+", through the API "+valueApi);
						}
						B.TableBase? rowMade=apiRowFieldKey==null ? null : listMade.SingleOrDefault(x => Equals(apiRowFieldKey.GetValue(x),apiRowFieldKey.GetValue(listApi[i])));
						if(rowMade!=null && !Equals(GetComparable(apiRowField,rowMade),valueApi)) {
							listProblems.Add(apiReferenceList.Name+"."+apiRowField.Column.Name+", row "+i+": sent "+GetComparable(apiRowField,rowMade)+", in memory "+valueApi);//a copy that forgets a column
						}
					}
				}
			}
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
			Assert.IsTrue(count>3*700,"Columns compared: "+count);
			Assert.AreEqual(3,B.ClaimForms.GetDeepCopy()[0].Items.Count,"A claim form has its items.");
		}

		[TestMethod]
		public void AListWithoutRows_IsEmpty_AndOneThatIsStillRight_StaysAsItIs() {
			ApiReferenceList apiReferenceList=ApiReferenceLists.Get("Sites");
			ApiReferenceList apiReferenceListEmpty=ApiReferenceLists.Get("ZipCodes");
			Dictionary<string,string> dictVersions=new Dictionary<string,string> { ["ZipCodes"]="",["Sites"]="" };
			Fake.DictRows["Sites"]=ToJson(apiReferenceList,MakeRows(apiReferenceList));
			ReferenceDataAnswer referenceDataAnswer=_referenceData.Read(dictVersions,true,CancellationToken.None);
			Assert.AreEqual("true",_server.GetRequests().Single().GetHeader("Openpms-Background"));
			CollectionAssert.AreEquivalent(new[] { "ZipCodes","Sites" },referenceDataAnswer.Lists.Select(x => x.Name).ToList());
			Fill(referenceDataAnswer);
			Assert.AreEqual(3,GetRows(apiReferenceList)!.Count);
			Assert.AreEqual(0,GetRows(apiReferenceListEmpty)!.Count);
			dictVersions=referenceDataAnswer.Lists.ToDictionary(x => x.Name,x => x.Version);
			_server.ClearRequests();
			referenceDataAnswer=_referenceData.Read(dictVersions,false,CancellationToken.None);
			Assert.AreEqual("/api/v1/referencedata?Lists=Sites,ZipCodes&Have=Sites:"+dictVersions["Sites"]+",ZipCodes:"+dictVersions["ZipCodes"],
				Uri.UnescapeDataString(_server.GetRequests().Single().PathAndQuery));
			Assert.IsTrue(referenceDataAnswer.Lists.All(x => x.Rows==null));
			Fill(referenceDataAnswer);
			Assert.AreEqual(3,GetRows(apiReferenceList)!.Count);
			Fake.DictRows["Sites"].RemoveAt(0);
			Fill(_referenceData.Read(dictVersions,false,CancellationToken.None));
			Assert.AreEqual(2,GetRows(apiReferenceList)!.Count);
			_server.ClearRequests();
			Assert.ThrowsExactly<ArgumentException>(() => _referenceData.Read(new Dictionary<string,string>(),false,CancellationToken.None));
			Assert.ThrowsExactly<ArgumentException>(() => Read("Sites","NoSuchList"));
			Assert.ThrowsExactly<ArgumentException>(() => Fill(Read("Prefs")),"The jobs' preferences belong to it.");
			Assert.AreEqual(1,_server.GetRequests().Count);
		}

		///<summary>What this list depends on, in the words of the specification.</summary>
		[TestMethod]
		public void WhatIsSaidOfEachList() {
			Assert.AreEqual(ApiReferenceLists.All.Count,_referenceData.Kinds.Count);
			Assert.IsTrue(_referenceData.Kinds.Values.All(x => x.Events.Count>0));
			Assert.IsTrue(_referenceData.Kinds["UserOdPrefs"].IsPerUser && !_referenceData.Kinds["Defs"].IsPerUser);
			CollectionAssert.IsSubsetOf(ApiReferenceLists.Get("PrefsOfJobs").OnlyRows.ToList(),_referenceData.Kinds["Prefs"].WithoutRows.ToList());
		}

		///<summary>As the program's start will read them: one call, and each class then finds its rows without another one.</summary>
		[TestMethod]
		public void TheStart_IsOneCall_AndEveryClassHasItsRows() {
			SetAllRows();
			ApiLists.GetIfOn()!.Load(ListsWithACache.Select(x => x.Name),isAgain:false,isBackground:false);
			Assert.AreEqual(1,_server.GetRequests().Count);
			foreach(ApiReferenceList apiReferenceList in ListsWithACache) {
				Type type=typeof(B.Cache).Assembly.GetType("OpenPmsDentalBusiness."+apiReferenceList.Name,throwOnError:true)!;
				for(int i=0;i<2;i++) {//also when it is there already
					type.GetMethod("GetTableFromCache",new[] { typeof(bool) })!.Invoke(null,new object[] { false });
					Assert.AreEqual(apiReferenceList.Name=="Prefs" ? 6 : 3,GetRows(apiReferenceList)!.Count(x => !(x is B.Pref && ApiLeftOut.IsNotKnown(x,"ValueString")) && !(x is B.ForkSetting && ApiLeftOut.IsNotKnown(x,"SettingValue"))),apiReferenceList.Name);
				}
			}
			Assert.AreEqual(1,_server.GetRequests().Count);
		}

		[TestMethod]
		public void TheProgramsOwnLists_HaveThisReader() {
			ApiLists.ListsOverride=null;
			B.Userod userodBefore=B.Security.CurUser;
			try {
				B.Security.CurUser=new B.Userod { UserNum=5,UserName="Example" };//READS-L5: the API has lists for a signed-in user only
				Assert.AreEqual(ApiReferenceLists.All.Count,ApiLists.GetIfOn()!.Kinds.Count);
			}
			finally {
				B.Security.CurUser=userodBefore;
			}
		}

		///<summary>A cache that holds something of another list has it anew when only that other one came.</summary>
		[TestMethod]
		public void WhatHoldsSomethingOfAnotherList_IsMadeAgainWithIt() {
			SetAllRows();
			Fill(Read());
			Fake.DictRows["ClaimFormItems"].RemoveAt(0);
			Fill(Read("ClaimFormItems"));
			Assert.AreEqual(2,B.ClaimForms.GetDeepCopy()[0].Items.Count);
			//The preferences: the order of the providers and clinics follows them, and the program's settings, which they clear, stay.
			List<long> listProvNums=B.Providers.GetDeepCopy().Select(x => x.ProvNum).ToList();
			foreach(JsonNode? jsonNode in Fake.DictRows["Prefs"]) {
				jsonNode!["ValueString"]="1";
			}
			JsonArray jsonArrayProviders=Fake.DictRows["Providers"];
			for(int i=0;i<3;i++) {
				jsonArrayProviders[i]!["ItemOrder"]=2-i;
			}
			Fill(Read("Providers"));
			CollectionAssert.AreEqual(listProvNums,B.Providers.GetDeepCopy().Select(x => x.ProvNum).ToList());
			Fill(Read("Prefs","PrefsOfJobs"));
			CollectionAssert.AreEqual(Enumerable.Reverse(listProvNums).ToList(),B.Providers.GetDeepCopy().Select(x => x.ProvNum).ToList());
			Assert.IsFalse(B.ForkSettings.DictIsNull());
			Assert.AreEqual(3+ApiReferenceLists.Get("ForkSettings").RowsLeftOut.Count,GetRows(ApiReferenceLists.Get("ForkSettings"))!.Count);
			//An operatory that a view of no clinic shows.
			B.Operatory operatory=(B.Operatory)MakeRows(ApiReferenceLists.Get("Operatories"))[1];
			B.ApptView apptView=(B.ApptView)MakeRows(ApiReferenceLists.Get("ApptViews"))[0];
			Assert.IsTrue(B.Operatories.GetDeepCopy().All(x => !x.IsInHQView));
			Fake.DictRows["ApptViews"][0]!["ClinicNum"]=null;
			Fake.DictRows["ApptViewItems"][0]!["ApptViewNum"]=apptView.ApptViewNum;
			Fake.DictRows["ApptViewItems"][0]!["OpNum"]=operatory.OperatoryNum;
			Fill(Read("ApptViews","ApptViewItems"));
			Assert.AreEqual(operatory.OperatoryNum,B.Operatories.GetDeepCopy().Single(x => x.IsInHQView).OperatoryNum);
			Assert.IsTrue(B.Operatories.GetDeepCopy().All(x => x.ListWSNPAOperatoryDefNums==null && x.ListWSEPOperatoryDefNums==null),"Not read, so a save leaves the links as they are.");
		}
		#endregion The caches

		#region An answer that cannot be used
		[TestMethod]
		public void AnAnswerThatIsNotRight_FillsNothing_AndAListOfANewerServerIsPassedOver() {
			SetAllRows();
			Dictionary<string,string> dictVersions=new Dictionary<string,string> { ["Sites"]="v1",["ZipCodes"]="" };
			foreach((string what,Action<JsonArray> action) in new (string,Action<JsonArray>)[] {
				("a list is missing",x => x.RemoveAt(1)),
				("a list twice",x => x.Add(x[0]!.DeepClone())),
				("no rows, and another version than the one held",x => x[0]!.AsObject().Remove("Rows")),
				("no rows, and none is held",x => x[1]!.AsObject().Remove("Rows")),
				("no version",x => x[0]!["Version"]=null),
				("a version that cannot be sent back",x => x[0]!["Version"]="a,b"),
				("rows that are none",x => x[0]!["Rows"]="x"),
				("a row that is none",x => x[0]!["Rows"]!.AsArray().Add(null)),
				("a column is missing",x => x[1]!["Rows"]![2]!.AsObject().Remove("City")),
				("a value of another kind",x => x[1]!["Rows"]![0]!["IsFrequent"]="yes"),
				("a list without a name",x => x.Add(new JsonObject())) })
			{
				Fake.ActionOnItems=action;
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => _referenceData.Read(dictVersions,false,CancellationToken.None).Lists.ToList().ForEach(x => _referenceData.ToRows(x)),what);
				Assert.AreEqual("invalid_answer",apiException.Code,what);
				Assert.IsFalse(apiException.Message.Contains("synthetic"),what+": no value in the message.");
			}
			Fake.ActionOnItems=x => x.Add(new JsonObject { ["Name"]="ListsOfTomorrow",["Version"]="v1",["Rows"]=new JsonArray(new JsonObject { ["X"]=1 }) });
			Assert.AreEqual(2,Read("Sites","ZipCodes").Lists.Count);
		}
		#endregion An answer that cannot be used

		#region What a list comes without
		///<summary>Every such column, of every list: a row from memory throws with its name when it is read, also in a copy; what is set afterwards is known.</summary>
		[TestMethod]
		public void AColumnThatAListComesWithout_ThrowsWithItsName_WhenItIsRead() {
			SetAllRows();
			Fill(Read());
			int count=0;
			foreach(ApiReferenceList apiReferenceList in ApiReferenceLists.All) {
				B.TableBase row=GetRows(apiReferenceList.Name=="PrefsOfJobs" ? ApiReferenceLists.Get("Prefs") : apiReferenceList)![0];
				foreach(ApiRowField apiRowField in apiReferenceList.Table.FieldsNotServed) {
					string what=row.GetType().Name+"."+apiRowField.Column.Name;
					PropertyInfo? propertyInfo=row.GetType().GetProperty(apiRowField.Column.Name);
					Assert.IsNotNull(propertyInfo,what+" is a plain field: its empty value would be taken for the practice's. Make it a property with TableBase.GetIfKnown and [ColumnField].");
					Exception? exception=Assert.ThrowsExactly<TargetInvocationException>(() => propertyInfo.GetValue(row),what).InnerException;
					Assert.IsInstanceOfType<B.ColumnNotKnownException>(exception,what);
					StringAssert.Contains(exception!.Message,what);
					object valueFull=apiRowField.FieldInfo.FieldType==typeof(string) ? "typed" : apiRowField.FieldInfo.FieldType==typeof(DateTime) ? new DateTime(2026,1,5)
						: apiRowField.FieldInfo.FieldType==typeof(bool) ? true : apiRowField.FieldInfo.FieldType.IsEnum ? Enum.ToObject(apiRowField.FieldInfo.FieldType,1)
						: Convert.ChangeType(3,apiRowField.FieldInfo.FieldType);
					propertyInfo.SetValue(row,valueFull);
					Assert.AreEqual(valueFull,propertyInfo.GetValue(row),what);
					//A row of the database has all of its columns, empty ones too.
					B.TableBase rowNew=(B.TableBase)Activator.CreateInstance(row.GetType())!;
					propertyInfo.GetValue(rowNew);
					count++;
				}
			}
			Assert.IsTrue(count>=79,"Columns: "+count);
		}

		///<summary>The columns that are properties are the class's columns like all others for whoever finds them by reflection, in their places.</summary>
		[TestMethod]
		public void AColumnThatIsAProperty_IsFoundAsAColumn() {
			List<string> listColumns=B.TableColumns.GetFields(typeof(B.Userod)).Select(x => x.Name).ToList();
			Assert.AreEqual(listColumns.Count,listColumns.Distinct().Count());
			Assert.AreEqual(listColumns.IndexOf("UserName")+1,listColumns.IndexOf("Password"));
			FieldInfo fieldInfo=B.TableColumns.GetField(typeof(B.ForkSetting),"ForkSettingNum")!;
			Assert.IsTrue(fieldInfo.GetCustomAttribute<B.CrudColumnAttribute>()!.IsPriKey);
			Assert.AreEqual(0,listColumns.IndexOf("UserNum"));
			CollectionAssert.AreEqual(typeof(B.Site).GetFields(),B.TableColumns.GetFields(typeof(B.Site)));
			Assert.IsNull(B.TableColumns.GetField(typeof(B.Site),"Gone"));
			B.Userod userod=new B.Userod();
			B.TableColumns.GetField(typeof(B.Userod),"BadgeId")!.SetValue(userod,"4711");
			Assert.AreEqual("4711",userod.BadgeId);
		}

		///<summary>A user's own password for a program link (Oryx) comes without its value. The whole list could not be used then, and with it the Chart, the Account and much else did not open for that user.</summary>
		[TestMethod]
		public void AUsersPasswordForALink_ComesWithoutItsValue_AndTheirOtherSettingsAreRead() {
			SetAllRows();
			JsonArray jsonArrayRows=Fake.DictRows["UserOdPrefs"];
			JsonObject jsonObjectPassword=jsonArrayRows[1]!.AsObject();
			jsonArrayRows[0]!["FkeyType"]=nameof(B.UserOdFkeyType.TaskCollapse);
			jsonArrayRows[2]!["FkeyType"]=nameof(B.UserOdFkeyType.ClinicLast);
			jsonObjectPassword["FkeyType"]=nameof(B.UserOdFkeyType.ProgramPassword);
			foreach(bool isNull in new[] { false,true }) {
				jsonObjectPassword.Remove("ValueString");
				if(isNull) {//as an older service said it
					jsonObjectPassword["ValueString"]=null;
				}
				Fill(Read("UserOdPrefs"));
				List<B.UserOdPref> listUserOdPrefs=B.UserOdPrefs.GetDeepCopy();
				Assert.AreEqual(3,listUserOdPrefs.Count);
				foreach(JsonObject jsonObject in jsonArrayRows.Select(x => x!.AsObject())) {
					B.UserOdPref userOdPref=listUserOdPrefs.Single(x => x.UserOdPrefNum==(long)jsonObject["UserOdPrefNum"]!);
					Assert.AreEqual((string?)jsonObject["ValueString"]??"",userOdPref.ValueString);
					Assert.AreEqual(jsonObject!=jsonObjectPassword,userOdPref.IsValueTold());
				}
			}
			//Any other setting without its value makes the answer unusable, as before.
			jsonObjectPassword["FkeyType"]=nameof(B.UserOdFkeyType.TaskCollapse);
			Assert.AreEqual("invalid_answer",Assert.Throws<ApiException>(() => Fill(Read("UserOdPrefs"))).Code);
		}

		[TestMethod]
		public void APreferenceThatIsLeftOut_SaysWhy_AndIsNeitherMissingNorEmpty() {
			SetAllRows();
			foreach(string prefName in new[] { "PracticeAddress","PracticeAddress2","PracticeCity","PracticeST","PracticeZip","PracticeBillingAddress","PracticeBillingAddress2","PracticeBillingCity",
				"PracticeBillingST","PracticeBillingZip","PracticePayToAddress","PracticePayToAddress2","PracticePayToCity","PracticePayToST","PracticePayToZip","PracticePhone","PracticeFax",
				"DefaultProcedurePlaceService","InsBillingProv","EmailDefaultAddressNum","PracticeDefaultProv","SmsContractDate","SmsMonthlyLimit","PracticeIsMedicalOnly" })
			{
				JsonArray jsonArrayPrefs=(JsonArray)Fake.DictRows["Prefs"];
				if(jsonArrayPrefs.Any(x => (string?)x!["PrefName"]==prefName)) {
					continue;
				}
				ApiRowTable apiRowTable=ApiReferenceLists.Get("Prefs").Table;
				B.Pref pref=(B.Pref)ApiRowTableTests.MakeFull(apiRowTable,100+jsonArrayPrefs.Count);
				pref.PrefName=prefName;
				pref.ValueString=prefName=="SmsContractDate" ? "" : "0";
				jsonArrayPrefs.Add(ApiRowValues.ToJson(apiRowTable,pref));
			}
			Fill(Read());
			ApiReferenceList apiReferenceList=ApiReferenceLists.Get("Prefs");
			Assert.IsTrue(apiReferenceList.RowsLeftOut.Contains(nameof(B.PrefName.PracticeBankNumber)));
			foreach(string prefName in apiReferenceList.RowsLeftOut) {
				if(ApiReferenceLists.Get("PrefsOfJobs").OnlyRows.Skip(3).Contains(prefName)) {
					Assert.IsFalse(B.Prefs.GetContainsKey(prefName),prefName+" was never written: it is missing, as in the database.");
					continue;
				}
				Assert.IsTrue(B.Prefs.GetContainsKey(prefName),prefName);
				if(ApiReferenceLists.Get("PrefsOfJobs").OnlyRows.Contains(prefName)) {
					Assert.IsTrue(B.Prefs.IsValueKnown(prefName),prefName);
					continue;
				}
				Assert.IsFalse(B.Prefs.IsValueKnown(prefName),prefName);
				StringAssert.Contains(Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.PrefC.GetRawOrDefault(prefName,"x")).Message,prefName);
				Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.PrefC.GetRawFilled(prefName,"x"),prefName);
			}
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.PrefC.GetString(B.PrefName.PracticeBankNumber));
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.PrefC.GetStringSilent(B.PrefName.PracticeBankNumber));
			Assert.AreEqual("0",B.PrefC.GetString(B.PrefName.PracticeTitle));
			//The practice as the clinic "Unassigned", which many windows list, is there without the number
			B.Clinic clinic=B.Clinics.GetPracticeAsClinicZero("Unassigned");
			Assert.AreEqual("Unassigned",clinic.Abbr);
			Assert.IsTrue(ApiLeftOut.IsNotKnown(clinic,nameof(B.Clinic.BankNumber)));
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => clinic.BankNumber);
			Assert.IsTrue(B.Prefs.IsValueKnown("NoSuchPreference"));
			Assert.AreEqual("x",B.PrefC.GetRawOrDefault("NoSuchPreference","x"));
			string settingKey=ApiReferenceLists.Get("ForkSettings").RowsLeftOut[0];
			StringAssert.Contains(Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.ForkSettings.GetCachedOrDefault(settingKey,"x")).Message,settingKey);
			Assert.AreEqual("x",B.ForkSettings.GetCachedOrDefault("NoSuchSetting","x"));
		}

		///<summary>A window that shows no value for such a preference and is saved leaves it alone; one that somebody typed is sent, without a word of what was there.</summary>
		[TestMethod]
		public void APreferenceThatIsLeftOut_IsNeverSavedAsEmpty() {
			SetAllRows();
			Fill(Read());
			List<JsonObject> listBodies=new List<JsonObject>();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Preferences;
			PreferenceSave.ActionReadAgainOverride=() => { };
			PreferenceSave.FuncAnswerOverride=x => {
				listBodies.Add(x);
				return new PreferencesSaved { Changed=new List<PreferencesSavedChangedItem>() };
			};
			try {
				const string prefName=nameof(B.PrefName.PracticeBankNumber);
				Assert.IsFalse(PreferenceSave.SetText(prefName,""));
				PrefsShown prefsShown=new PrefsShown();
				Assert.IsTrue(PreferenceSave.Run(prefsShown,new object(),() => {
					PreferenceSave.SetText(prefName,"");
					PreferenceSave.SetText(nameof(B.PrefName.PracticeTitle),"Example Dental");
					return true;
				},null));
				Assert.AreEqual("{\"Items\":[{\"PrefName\":\"PracticeTitle\",\"ValueString\":\"Example Dental\",\"ValueOld\":\"0\"}]}",listBodies.Single().ToJsonString());
				Assert.IsTrue(PreferenceSave.SetText(prefName,"000111"));
				Assert.AreEqual("{\"Items\":[{\"PrefName\":\"PracticeBankNumber\",\"ValueString\":\"000111\"}]}",listBodies.Last().ToJsonString());
				Assert.IsTrue(B.Prefs.IsValueKnown(prefName),"It was typed here.");
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
				PreferenceSave.ActionReadAgainOverride=null;
				PreferenceSave.FuncAnswerOverride=null;
			}
		}

		///<summary>READS-SETUP: the windows that show or save what the lists come without: whole rows and the bank number by a question of their own, once; what is not told at all is no error, and stays unless
		///somebody typed a new one or took it away.</summary>
		[TestMethod]
		public void WhatIsLeftOut_IsAskedByItsWindow_OrIsNotShown() {
			SetAllRows();
			Fill(Read());
			FakeSetupListsApi fakeSetupListsApi=new FakeSetupListsApi();
			_server.SetupLists=fakeSetupListsApi;
			ApiRows.FuncGetSessionOverride=() => _apiSession;
			List<JsonObject> listBodies=new List<JsonObject>();
			bool? isReplaced=null;
			PreferenceSave.ActionReadAgainOverride=() => { };
			PreferenceSave.FuncAnswerOverride=x => {
				listBodies.Add(x);
				return new PreferencesSaved { Changed=new List<PreferencesSavedChangedItem>(),StoredValueReplaced=isReplaced };
			};
			try {
				//An employee's payroll number: every row in the order of the list, in one question
				List<B.Employee> listEmployees=B.Employees.GetDeepCopy();
				Assert.IsTrue(listEmployees.Count>1);
				Assert.ThrowsExactly<B.ColumnNotKnownException>(() => listEmployees[0].PayrollID);
				fakeSetupListsApi.Serve(ApiRowTables.Get<B.Employee>().List!,call => new JsonObject { ["Items"]=new JsonArray(listEmployees.AsEnumerable().Reverse().Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<B.Employee>(),
					InsuranceKit.Filled(new B.Employee { EmployeeNum=x.EmployeeNum,FName=x.FName,PayrollID="P"+x.EmployeeNum,WirelessPhone="(555)555-0101",EmailPersonal="" }))).ToArray()) });
				_server.ClearRequests();
				CollectionAssert.AreEqual(listEmployees.Select(x => "P"+x.EmployeeNum).ToList(),B.Employees.GetWhole().Select(x => x.PayrollID).ToList());
				Assert.AreEqual(1,_server.GetRequests().Count);
				//The practice's bank number, which is no credential
				string? bankNumber=null;
				fakeSetupListsApi.Serve(ApiRowTables.Get<B.Pref>().List!,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["PrefNum"]=5,["PrefName"]=call.Query["PrefName"],["ValueString"]=bankNumber,["Comments"]="" }) });
				Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => PreferenceReads.Get(B.PrefName.PracticeBankNumber)).Code,"Without the value it is no empty one.");
				bankNumber="000111";
				Assert.AreEqual("000111",PreferenceReads.Get(B.PrefName.PracticeBankNumber));
				//A payer's connection and what it takes come with the list: Payer IDs, and the check of a claim to EDS
				Assert.IsTrue(B.ElectIDs.GetDeepCopy().Count>0);
				Assert.IsTrue(B.ElectIDs.GetDeepCopy().TrueForAll(x => Enum.IsDefined(x.CommBridge) && x.Attributes!=null));
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Preferences;
				Assert.IsFalse(PreferenceReads.Save(B.PrefName.PracticeBankNumber,"000111","000111"),"as it was shown");
				Assert.IsFalse(PreferenceReads.Save(B.PrefName.PracticeBankNumber,"",null),"it could not be shown");
				Assert.AreEqual(0,listBodies.Count);
				Assert.IsTrue(PreferenceReads.Save(B.PrefName.PracticeBankNumber,"","000111"),"somebody emptied the box");
				Assert.AreEqual("{\"Items\":[{\"PrefName\":\"PracticeBankNumber\",\"ValueString\":\"\",\"ValueOld\":\"000111\"}]}",listBodies.Single().ToJsonString());
				//A page of Preferences with a key that is not told: opened and saved, and nothing is sent; taken away, it goes
				B.PrefEdits prefEdits=new B.PrefEdits();
				prefEdits.StartRecording("Page");
				prefEdits.UpdateString(B.PrefName.CentralManagerSyncCode,"","Sync code");
				prefEdits.EndRecording();
				Assert.IsFalse(prefEdits.UpdateString(B.PrefName.CentralManagerSyncCode,"","Sync code"));
				Assert.IsNull(B.Prefs.GetIfKnown(B.PrefName.CentralManagerSyncCode));
				Assert.AreEqual(1,listBodies.Count);
				Assert.IsTrue(B.Prefs.ClearNotKnown(B.PrefName.CentralManagerSyncCode));
				Assert.AreEqual("",(string?)listBodies.Last()["Items"]![0]!["ValueString"]);
				//The report server's password, compared for the Audit Trail, and the two values of DentalXChange
				Assert.AreEqual("",B.ReportServerSettings.FromPrefCache().MySqlPassHash);
				Assert.IsFalse(B.VendorDirect.DentalXChange.DxcPartnerIdentity.IsKnown());
				//Of these only what was typed is sent, and without the value from before, which nobody was told: null would say that there was none
				//and the window says so when another one was there (a server that doesn't tell it yet: nothing is said)
				int countTold=0;
				foreach((bool? isReplacedNow,int countExpected) in new[] { ((bool?)null,0),(false,0),(true,1) }) {
					isReplaced=isReplacedNow;
					Fill(Read());
					Assert.IsTrue(PreferenceSave.Run(null,new object(),() => {
						PreferenceSave.AfterStoredValueReplaced(() => countTold++);
						typeof(PreferenceSave).GetMethod("CollectProgramSettings",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] {
							new List<B.ForkSetting> { new B.ForkSetting { SettingKey=B.VendorDirect.DentalXChange.DxcPartnerIdentity.KEY_SERVICE_ID,SettingValue="SAMPLE-0002" } },"" });
						return true;
					},null));
					Assert.AreEqual(countExpected,countTold);
				}
				PreferenceSave.AfterStoredValueReplaced(() => countTold++);
				Assert.AreEqual(1,countTold,"No save is collected.");
				Assert.AreEqual("[{\"SettingKey\":\""+B.VendorDirect.DentalXChange.DxcPartnerIdentity.KEY_SERVICE_ID+"\",\"SettingValue\":\"SAMPLE-0002\"}]",listBodies.Last()["ProgramSettings"]!.ToJsonString());
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRows.FuncGetSessionOverride=null;
				PreferenceSave.ActionReadAgainOverride=null;
				PreferenceSave.FuncAnswerOverride=null;
			}
		}

		///<summary>The Practice window with another bank number: what was shown goes along with it, or the API refuses the whole window. Changed back before Save, it is not sent.</summary>
		[TestMethod]
		public void TheBankNumber_IsSavedWithTheOneThatWasShown() {
			SetAllRows();
			Fill(Read());
			List<JsonObject> listBodies=new List<JsonObject>();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Preferences;
			PreferenceSave.ActionReadAgainOverride=() => { };
			PreferenceSave.FuncAnswerOverride=x => {
				listBodies.Add(x);
				return new PreferencesSaved { Changed=new List<PreferencesSavedChangedItem>() };
			};
			try {
				foreach((string bankNumberShown,string bankNumberNew) in new[] { ("000111","000222"),("","000222"),("000111","") }) {
					Fill(Read());//without the number again
					listBodies.Clear();
					Assert.IsTrue(PreferenceSave.Run(new PrefsShown(),new object(),() => {
						PreferenceSave.SetText(nameof(B.PrefName.PracticeTitle),"Example Dental");
						return PreferenceReads.Save(B.PrefName.PracticeBankNumber,bankNumberNew,bankNumberShown);
					},null));
					Assert.AreEqual("{\"PrefName\":\"PracticeBankNumber\",\"ValueString\":\""+bankNumberNew+"\",\"ValueOld\":\""+bankNumberShown+"\"}",listBodies.Single()["Items"]!.AsArray().Last()!.ToJsonString());
					Assert.AreEqual(2,listBodies.Single()["Items"]!.AsArray().Count);
				}
				Fill(Read());
				listBodies.Clear();
				Assert.IsTrue(PreferenceSave.Run(new PrefsShown(),new object(),() => {
					PreferenceSave.SetText(nameof(B.PrefName.PracticeTitle),"Example Dental Two");
					PreferenceReads.Save(B.PrefName.PracticeBankNumber,"000222","000111");
					return !PreferenceReads.Save(B.PrefName.PracticeBankNumber,"000111","000111");
				},null));
				Assert.AreEqual("PracticeTitle",(string?)listBodies.Single()["Items"]!.AsArray().Single()!["PrefName"]);
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
				PreferenceSave.ActionReadAgainOverride=null;
				PreferenceSave.FuncAnswerOverride=null;
			}
		}

		///<summary>A record that is only being added has the number 0: it has no links, and the API is not asked for them.</summary>
		[TestMethod]
		public void LinksOfARecordWithoutANumber_AreNotAskedFor() {
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			_server.ClearRequests();
			Assert.AreEqual(0,B.DefLinks.GetListByFKey(0,B.DefLinkType.RecallType).Count);
			Assert.AreEqual(0,_server.GetRequests().Count);
		}

		///<summary>A bridge's property that holds a credential comes without its value.</summary>
		[TestMethod]
		public void APropertyWithoutItsValue_SaysSo() {
			ApiReferenceList apiReferenceList=ApiReferenceLists.Get("ProgramProperties");
			Fake.DictRows["ProgramProperties"]=ToJson(apiReferenceList,MakeRows(apiReferenceList));
			Fake.DictRows["ProgramProperties"][1]!.AsObject().Remove("PropertyValue");
			Fake.DictRows["ProgramProperties"][1]!["IsMasked"]=true;
			Fill(Read(apiReferenceList.Name));
			List<B.ProgramProperty> listProgramProperties=GetRows(apiReferenceList)!.Cast<B.ProgramProperty>().ToList();
			Assert.AreNotEqual("",listProgramProperties[0].PropertyValue);
			StringAssert.Contains(Assert.ThrowsExactly<B.ColumnNotKnownException>(() => listProgramProperties[1].PropertyValue).Message,"ProgramProperty.PropertyValue");
			//Also through the reader that never throws otherwise.
			B.ProgramProperty programProperty=listProgramProperties[1];
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.ProgramProperties.GetValOrDefault(programProperty.ProgramNum,programProperty.PropertyDesc,programProperty.ClinicNum));
			Assert.AreEqual("",B.ProgramProperties.GetValOrDefault(programProperty.ProgramNum,"no such property",0));
		}

		///<summary>Code that catches every error hides this one too: the log says who read it, once, and no value.</summary>
		[TestMethod]
		public void WhoReadsWhatIsLeftOut_IsInTheLog_AlsoWhenTheErrorIsCaught() {
			SetAllRows();//the cache of providers reads a preference
			Fill(Read());
			List<string> listLines=new List<string>();
			B.ColumnNotKnownException.ActionLogOverride=listLines.Add;
			try {
				for(int i=0;i<3;i++) {
					CodeBase.ODException.SwallowAnyException(() => B.Providers.GetDeepCopy()[0].SSN.ToString());
				}
			}
			finally {
				B.ColumnNotKnownException.ActionLogOverride=null;
			}
			string line=listLines.Single();
			StringAssert.Contains(line,"Provider.SSN");
			StringAssert.Contains(line,nameof(WhoReadsWhatIsLeftOut_IsInTheLog_AlsoWhenTheErrorIsCaught));
		}

		///<summary>What the API says of a row in place of a column: whether the Central Manager keeps a user or a group, and a clearinghouse's connection. One that it does not know is not None, which would
		///be a clearinghouse whose files somebody sends by hand.</summary>
		[TestMethod]
		public void WhatIsSaidInPlaceOfAColumn_IsReadWithoutIt() {
			SetAllRows();
			Fake.DictRows["Userods"][1]!["IsFromCentralManager"]=false;
			Fake.DictRows["UserGroups"][1]!["IsFromCentralManager"]=false;
			Fake.DictRows["Clearinghouses"][0]!["CommBridge"]="EDS";
			Fake.DictRows["Clearinghouses"][1]!["CommBridge"]=null;
			Fill(Read());
			CollectionAssert.AreEqual(new[] { true,false,true },GetRows(ApiReferenceLists.Get("Userods"))!.Select(x => ((B.Userod)x).IsFromCentralManager).ToArray());
			CollectionAssert.AreEqual(new[] { true,false,true },GetRows(ApiReferenceLists.Get("UserGroups"))!.Select(x => ((B.UserGroup)x).IsFromCentralManager).ToArray());
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => ((B.Userod)GetRows(ApiReferenceLists.Get("Userods"))![0]).UserNumCEMT);
			List<B.Clearinghouse> listClearinghouses=GetRows(ApiReferenceLists.Get("Clearinghouses"))!.Cast<B.Clearinghouse>().ToList();
			Assert.AreEqual(B.EclaimsCommBridge.EDS,listClearinghouses[0].CommBridge);
			Assert.IsFalse(Enum.IsDefined(listClearinghouses[1].CommBridge));
			//A row of the database says it by its number.
			Assert.IsTrue(new B.Userod { UserNumCEMT=3 }.IsFromCentralManager);
			Assert.IsFalse(new B.Userod().IsFromCentralManager);
			Assert.IsTrue(new B.UserGroup { UserGroupNumCEMT=3 }.Copy().IsFromCentralManager);
		}

		///<summary>When a version came is found in the list in memory as in the database: the first that is as new, compared by its numbers. Who signed the license agreement is not known there.</summary>
		[TestMethod]
		public void TheVersionsInstalled_SayWhenOneCame() {
			Fake.DictRows["UpdateHistories"]=new JsonArray(
				new JsonObject { ["UpdateHistoryNum"]=1,["DateTimeUpdated"]="2015-03-04T08:00:00-08:00",["ProgramVersion"]="9.2.0.0" },
				new JsonObject { ["UpdateHistoryNum"]=2,["DateTimeUpdated"]="2017-05-06T08:00:00-07:00",["ProgramVersion"]="17.1.3.0" },
				new JsonObject { ["UpdateHistoryNum"]=3,["DateTimeUpdated"]="2020-07-08T08:00:00-07:00",["ProgramVersion"]="not a version" });
			Fill(Read("UpdateHistories"));
			List<B.UpdateHistory> listUpdateHistories=B.UpdateHistories.GetDeepCopy();
			Assert.AreEqual(3,listUpdateHistories.Count);
			Assert.AreEqual(new DateTime(2017,5,6,8,0,0),B.UpdateHistories.GetDateForVersion(new Version(17,1,0,0),listUpdateHistories));
			Assert.AreEqual(new DateTime(2015,3,4,8,0,0),B.UpdateHistories.GetDateForVersion(new Version(9,1,0,0),listUpdateHistories));
			Assert.AreEqual(new DateTime(1,1,1),B.UpdateHistories.GetDateForVersion(new Version(99,0,0,0),listUpdateHistories));
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => listUpdateHistories[0].Signature);
		}

		///<summary>What the caches' own code reads of their rows (which of them are hidden) comes with the list.</summary>
		[TestMethod]
		public void EveryCache_ItsShortList_NeedsNothingThatIsLeftOut() {
			SetAllRows();
			Fill(Read());
			int count=0;
			List<string> listProblems=new List<string>();
			foreach(ApiReferenceList apiReferenceList in ListsWithACache) {
				B.IRowsCache? iRowsCache=GetCache(apiReferenceList);
				MethodInfo? methodInfo=iRowsCache?.GetType().GetMethod("GetDeepCopy",new[] { typeof(bool) });
				if(methodInfo==null) {
					continue;
				}
				count++;
				try {
					methodInfo.Invoke(iRowsCache,new object[] { true });
				}
				catch(TargetInvocationException ex) when(ex.InnerException is B.ColumnNotKnownException) {
					listProblems.Add(apiReferenceList.Name+": "+ex.InnerException.Message.Split(' ')[0]);
				}
			}
			Assert.IsTrue(count>90,"Caches: "+count);
			Assert.AreEqual("",string.Join(", ",listProblems));
		}
		#endregion What a list comes without
	}
}
