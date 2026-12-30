// API-READS (docs/specs/api-reads.md, sections 3.2 and 15.1, G5): ApiRows.Get, GetMany and List against the fake API's plain resources (FakeRowsApi): every
// table and column, the filters that the specification declares and no other, many keys in one call, and pages while the list changes. The calls are counted.
// No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiRowReadsTests {
		private static readonly ApiRowTable _tableZip=ApiRowTables.Get(typeof(B.ZipCode));
		private static readonly ApiRowTable _tableAppointment=ApiRowTables.Get(typeof(B.Appointment));
		///<summary>The zip codes with pages of 5 rows.</summary>
		private static readonly ApiRowTable _tableSmallPages=new ApiRowTable(typeof(B.ZipCode),_tableZip.TableName,_tableZip.Collection,_tableZip.Key,_tableZip.Columns,get:_tableZip.Get,list:_tableZip.List,
			rowsOfPage:5);
		///<summary>The appointments with a filter by many keys, as the generator describes one once the specification says what it compares.</summary>
		private static readonly ApiRowTable _tableWithKeys=new ApiRowTable(typeof(B.Appointment),_tableAppointment.TableName,_tableAppointment.Collection,_tableAppointment.Key,_tableAppointment.Columns,
			get:_tableAppointment.Get,list:_tableAppointment.List,rowsOfPage:1000,keysFilter:"AptNums",keysMaximum:1000);
		private FakeApiServer _server=null!;
		private PrefsFilled _prefsFilled=null!;
		private ApiTransport _transport=null!;
		private ApiSession _apiSession=null!;
		private FakeRowsApi Fake => _server.Rows!;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
			_server=ApiTestKit.StartServer();
			_server.Rows=new FakeRowsApi(ApiRowTables.All.Select(x => x==_tableAppointment ? _tableWithKeys : x).ToArray());
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => _apiSession;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time"),true);
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRows.FuncGetSessionOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			ApiLeftOut.FuncColumnsOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		private List<string> TakeRequests() {
			List<string> listRequests=_server.GetRequests().Select(x => x.Method+" "+Uri.UnescapeDataString(x.PathAndQuery.Substring("/api/v1".Length))).ToList();
			_server.ClearRequests();
			return listRequests;
		}

		private List<long> AddZips(int count) {
			return Enumerable.Range(1,count).Select(x => Fake.Add(_tableZip,new JsonObject { ["ZipCodeDigits"]=(10000+x).ToString(),["City"]="Exampleville" })).ToList();
		}

		#region Every table
		[TestMethod]
		public void EveryTable_ReadByItsKeyAndAsAList_HasEveryColumn() {
			foreach(ApiRowTable apiRowTable in ApiRowTables.All) {
				try {
					typeof(ApiRowReadsTests).GetMethod(nameof(ReadTable),BindingFlags.NonPublic|BindingFlags.Instance)!.MakeGenericMethod(apiRowTable.TypeRow).Invoke(this,new object[] { apiRowTable });
				}
				catch(TargetInvocationException ex) {
					Assert.Fail(apiRowTable.TypeRow.Name+", after "+string.Join(", ",TakeRequests().TakeLast(3))+": "+ex.InnerException);
				}
			}
		}

		private void ReadTable<T>(ApiRowTable apiRowTable) where T:B.TableBase {
			T rowFull=(T)ApiRowTableTests.MakeFull(apiRowTable,1);
			long keyFull=Fake.Add(apiRowTable,ApiRowValues.ToJson(apiRowTable,rowFull));
			long keyEmpty=Fake.Add(apiRowTable,new JsonObject());
			apiRowTable.FieldKey.FieldInfo.SetValue(rowFull,keyFull);
			TakeRequests();
			T? row=ApiRows.Get<T>(keyFull);
			T? rowEmpty=ApiRows.Get<T>(keyEmpty);
			Assert.AreEqual("GET "+apiRowTable.Collection+"/"+keyFull+", GET "+apiRowTable.Collection+"/"+keyEmpty,string.Join(", ",TakeRequests()));
			List<T> listRows=ApiRows.List<T>();
			Assert.AreEqual("GET "+apiRowTable.Collection+"?Limit=1000",TakeRequests().Single());
			Assert.AreEqual(2,listRows.Count);
			Assert.AreEqual(0,ApiRows.List(MakeFilter<T>()).Count(x => x.IsNew));
			foreach(ApiRowField apiRowField in apiRowTable.Fields) {
				string what=typeof(T).Name+"."+apiRowField.Column.Name;
				Assert.AreEqual(GetComparable(apiRowField,rowFull),GetComparable(apiRowField,row!),what);
				Assert.AreEqual(GetComparable(apiRowField,rowFull),GetComparable(apiRowField,listRows[0]),what);
				Assert.AreEqual(GetComparable(apiRowField,rowEmpty!),GetComparable(apiRowField,listRows[1]),what);
				Assert.IsNotNull(apiRowField.GetValue(rowEmpty!),what);
			}
			foreach(ApiRowField apiRowField in apiRowTable.FieldsNotServed) {
				string what=typeof(T).Name+"."+apiRowField.Column.Name;
				Assert.AreEqual(apiRowField.GetValue((T)Activator.CreateInstance(typeof(T))!)??"",apiRowField.GetValue(row!),what);
			}
			//Read, one of it saved as it is: nothing to save, whatever the read left as the database holds it.
			if(apiRowTable.Update!=null) {
				Assert.IsFalse(ApiRows.Update(row!),typeof(T).Name);
			}
			TakeRequests();
		}

		private static object? GetComparable(ApiRowField apiRowField,B.TableBase row) {
			object? value=apiRowField.GetValue(row);
			return value is Color color ? color.ToArgb() : value;
		}

		private static ApiRowFilter<T> MakeFilter<T>() where T:B.TableBase {
			return (ApiRowFilter<T>)Activator.CreateInstance(GetFilterType(typeof(T)))!;
		}

		private static Type GetFilterType(Type typeRow) {
			return typeof(ApiRows).Assembly.GetType("OpenPmsDentalBusiness.Api.Rows."+typeRow.Name+"Filter",throwOnError:true)!;
		}

		///<summary>A note with a long run of blanks, a line end of another system and a character that a save takes out, and a number with more places than the program stores: the read changes none, and the
		///save of another column sends that column alone.</summary>
		[TestMethod]
		public void WhatASaveWouldClean_IsReadAsItIsStored_AndNotSentBack() {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(B.Appointment));
			string note="A"+new string(' ',150)+"B\nC\rD";
			long key=Fake.Add(apiRowTable,new JsonObject { ["Note"]=note });
			B.Appointment appointment=ApiRows.Get<B.Appointment>(key)!;
			Assert.AreEqual(note,appointment.Note);
			Assert.AreEqual(note,ApiRows.List<B.Appointment>().Single().Note);
			appointment.IsHygiene=true;
			_server.ClearRequests();
			Assert.IsTrue(ApiRows.Update(appointment));
			Assert.AreEqual("{\"IsHygiene\":true}",_server.GetRequests().Last().Body);
			ApiRowField? apiRowFieldNumber=ApiRowTables.All.SelectMany(x => x.Fields).FirstOrDefault(x => x.Column.Kind==ApiRowKind.Number && x.FieldInfo.FieldType==typeof(double));
			Assert.IsNotNull(apiRowFieldNumber);
			ApiRowTable apiRowTableNumber=ApiRowTables.Get(apiRowFieldNumber.FieldInfo.DeclaringType!);
			JsonObject jsonObject=ApiRowValues.ToJson(apiRowTableNumber,ApiRowTableTests.MakeFull(apiRowTableNumber,1));
			jsonObject[apiRowFieldNumber.Column.Name]=33.3333333;
			Assert.AreEqual(33.3333333,apiRowFieldNumber.GetValue(ApiRowValues.FromRead(apiRowTableNumber,jsonObject,"getTest")));
		}

		[TestMethod]
		public void AColumnThatIsLeftOut_IsEmptyAndNotKnown() {
			long key=Fake.Add(_tableZip,new JsonObject { ["ZipCodeDigits"]="98270",["City"]="Exampleville" });
			ApiLeftOut.FuncColumnsOverride=x => new[] { "City" };
			Fake.ColumnsLeftOut=new HashSet<string> { "City" };
			foreach(B.ZipCode zipCode in new[] { ApiRows.Get<B.ZipCode>(key)!,ApiRows.List<B.ZipCode>().Single() }) {
				Assert.AreEqual("",zipCode.City);
				Assert.IsTrue(ApiLeftOut.IsNotKnown(_tableZip.Fields.First(x => x.Column.Name=="City"),zipCode));
			}
			ApiLeftOut.FuncColumnsOverride=x => Array.Empty<string>();
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => ApiRows.List<B.ZipCode>()).Code);
		}
		#endregion Every table

		#region By key
		[TestMethod]
		public void Get_OfAKeyWithoutARow_IsNull_AsTheProgramsOwnRead() {
			Assert.IsNull(ApiRows.Get<B.ZipCode>(4711));
			Assert.AreEqual(1,TakeRequests().Count);
			Assert.IsNull(ApiRows.Get<B.ZipCode>(0));
			Assert.IsNull(ApiRows.Get<B.ZipCode>(-1));
			Assert.AreEqual(0,TakeRequests().Count);
		}

		[TestMethod]
		public void Get_OfAnotherRowThanAsked_IsRefused() {
			long key=AddZips(2)[0];
			Fake.ReadAnswerOverride=Fake.Get(_tableZip,key+1);
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => ApiRows.Get<B.ZipCode>(key)).Code);
		}

		private List<B.Appointment> GetManyAppointments(IEnumerable<long> keys) {
			return new ApiRowReader<B.Appointment>(_tableWithKeys,() => _apiSession).GetMany(keys);
		}

		[TestMethod]
		public void TwoHundredKeys_AreOneCall() {
			List<long> listKeys=Enumerable.Range(1,300).Select(x => Fake.Add(_tableAppointment,new JsonObject { ["Note"]="Synthetic "+x })).ToList();
			List<long> listAsked=listKeys.Take(198).Reverse().Concat(new[] { 900000L,listKeys[0],0,listKeys[250] }).ToList();
			List<B.Appointment> listAppointments=GetManyAppointments(listAsked);
			Assert.AreEqual(1,TakeRequests().Count);
			CollectionAssert.AreEqual(listKeys.Take(198).Append(listKeys[250]).ToList(),listAppointments.Select(x => x.AptNum).ToList(),"Each once, in the order of the keys, without the one that is gone.");
			Assert.AreEqual(0,GetManyAppointments(new long[] { 0 }).Count);
			Assert.AreEqual(0,GetManyAppointments(new long[0]).Count);
			Assert.AreEqual(0,TakeRequests().Count);
		}

		[TestMethod]
		public void MoreKeysThanOneCallTakes_AreAsFewCallsAsCanBe() {
			List<long> listKeys=Enumerable.Range(1,1500).Select(x => Fake.Add(_tableAppointment,new JsonObject())).ToList();
			CollectionAssert.AreEqual(listKeys,GetManyAppointments(listKeys).Select(x => x.AptNum).ToList());
			Assert.AreEqual(3,TakeRequests().Count);
		}

		///<summary>As the program's keys are when they are drawn at random: 19 digits.</summary>
		private static List<long> MakeLongKeys(int count) => Enumerable.Range(0,count).Select(x => 9000000000000000000L+x*7L).ToList();

		///<summary>The name stands once in the address, with one value that has the commas as they are; a name for each value would be another form. The service's server takes 16 KB for the address and all headers.</summary>
		[TestMethod]
		public void ManyValues_GoOutAsOneValueWithCommas_500ACall() {
			List<long> listPatNums=MakeLongKeys(1250);
			List<long> listKeys=new[] { 0,499,500,1249 }.Select(x => Fake.Add(_tableAppointment,new JsonObject { ["PatNum"]=listPatNums[x] })).ToList();
			Fake.Add(_tableAppointment,new JsonObject { ["PatNum"]=5 });
			CollectionAssert.AreEqual(listKeys,ApiRows.List(new AppointmentFilter { PatNums=listPatNums }).Select(x => x.AptNum).ToList());
			List<string[]> listValues=_server.GetRequests().Select(x => x.PathAndQuery.Split('?')[1].Split('&').Where(y => y.StartsWith("PatNums=",StringComparison.Ordinal)).ToArray())
				.Select(x => x.Single().Substring("PatNums=".Length).Split(',')).ToList();
			Assert.IsTrue(_server.GetRequests().All(x => x.PathAndQuery.Length<11*1024));
			CollectionAssert.AreEqual(new[] { 500,500,250 },listValues.Select(x => x.Length).ToArray());
			CollectionAssert.AreEqual(listPatNums.Select(x => x.ToString()).ToList(),listValues.SelectMany(x => x).ToList());
		}

		///<summary>A procedure planned on an appointment of the first portion and scheduled on one of the second.</summary>
		[TestMethod]
		public void ARowOfTwoPortions_ComesOnce() {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(B.Procedure));
			List<long> listAptNums=MakeLongKeys(501);
			long procNum=Fake.Add(apiRowTable,new JsonObject { ["PlannedAptNum"]=listAptNums[0],["AptNum"]=listAptNums[500] });
			long procNumNext=Fake.Add(apiRowTable,new JsonObject { ["AptNum"]=listAptNums[500] });
			Fake.Add(apiRowTable,new JsonObject { ["AptNum"]=5 });
			CollectionAssert.AreEqual(new[] { procNum,procNumNext },ApiRows.List(new ProcedureFilter { AptNums=listAptNums }).Select(x => x.ProcNum).ToList());
			Assert.AreEqual(2,TakeRequests().Count);
		}

		///<summary>READS-SETUP: a window that shows no more than so many rows does not read the rest; and whether there is any row is one row's answer.</summary>
		[TestMethod]
		public void TheFirstRows_AreReadNoFurther() {
			List<long> listKeys=Enumerable.Range(1,20).Select(x => Fake.Add(_tableSmallPages,new JsonObject { ["City"]="Sampleville" })).ToList();
			ApiRowReader<B.ZipCode> apiRowReader=new ApiRowReader<B.ZipCode>(_tableSmallPages,() => _apiSession);
			TakeRequests();
			CollectionAssert.AreEqual(listKeys.Take(_tableSmallPages.RowsOfPage).ToList(),apiRowReader.List(null,_tableSmallPages.RowsOfPage).Select(x => x.ZipCodeNum).ToList());
			Assert.AreEqual(1,TakeRequests().Count);
			CollectionAssert.AreEqual(listKeys.Take(1).ToList(),apiRowReader.List(null,1).Select(x => x.ZipCodeNum).ToList());
			CollectionAssert.AreEqual(listKeys,apiRowReader.List(null,100).Select(x => x.ZipCodeNum).ToList());
			TakeRequests();
			Assert.IsTrue(apiRowReader.Any(new ZipCodeFilter()));
			Assert.AreEqual(1,TakeRequests().Count);
		}

		///<summary>Until the specification says of a table's filter that it takes many of its keys, nothing is asked: neither a call for each key nor the whole table.</summary>
		[TestMethod]
		public void ManyKeysOfATableWithoutThatFilter_AreRefusedBeforeACall() {
			InvalidOperationException invalidOperationException=Assert.ThrowsExactly<InvalidOperationException>(
				() => new ApiRowReader<B.ZipCode>(_tableSmallPages,() => _apiSession).GetMany(new[] { 101L,102L }));
			StringAssert.Contains(invalidOperationException.Message,"ZipCodeNum");
			Assert.AreEqual(0,TakeRequests().Count);
			foreach(ApiRowTable apiRowTable in ApiRowTables.All.Where(x => x.KeysFilter!="")) {
				Assert.AreEqual(typeof(IReadOnlyCollection<long>),GetFilterType(apiRowTable.TypeRow).GetProperty(apiRowTable.KeysFilter)?.PropertyType,apiRowTable.TypeRow.Name);
			}
		}
		#endregion By key

		#region Pages
		[TestMethod]
		public void AListOfThreePages_IsThreeCalls() {
			List<long> listKeys=AddZips(2500);
			CollectionAssert.AreEqual(listKeys,ApiRows.List<B.ZipCode>().Select(x => x.ZipCodeNum).ToList());
			CollectionAssert.AreEqual(new[] { "GET /zipcodes?Limit=1000","GET /zipcodes?Limit=1000&Offset=999","GET /zipcodes?Limit=1000&Offset=1998" },TakeRequests());
		}

		[TestMethod]
		public void AListWithoutNext_IsReadToItsEnd() {
			Fake.IsNextLeftOut=true;
			foreach(int count in new[] { 0,4,1,8,40 }) {
				AddZips(count);
				Assert.AreEqual(Fake.GetAll(_tableZip).Count,ReadSmallPages().Count);
			}
		}

		private List<B.ZipCode> ReadSmallPages() {
			return new ApiRowReader<B.ZipCode>(_tableSmallPages,() => _apiSession).List(null);
		}

		///<summary>Rows are added and deleted at any place between the pages: every row that is there the whole time comes once, whatever the changes and in both orders of the list.</summary>
		[TestMethod]
		public void RowsAddedAndDeletedBetweenThePages_LoseAndDoubleNone() {
			for(int seed=1;seed<=60;seed++) {
				Random random=new Random(seed);
				Fake.GetAll(_tableZip).ForEach(x => Fake.DeleteElsewhere(_tableZip,x["ZipCodeNum"]!.GetValue<long>()));
				List<long> listKeys=AddZips(random.Next(1,60));
				HashSet<long> hashSetDeleted=new HashSet<long>();
				Fake.IsNewestFirst=seed%2==0;
				int changesLeft=random.Next(1,12);
				Fake.ActionBeforeList=x => {
					if(changesLeft--<=0) {
						return;
					}
					if(random.Next(3)==0) {
						AddZips(random.Next(1,9));
					}
					foreach(long key in listKeys.Where(y => random.Next(6)==0).ToList()) {
						Fake.DeleteElsewhere(_tableZip,key);
						hashSetDeleted.Add(key);
					}
				};
				List<long> listRead=ReadSmallPages().Select(x => x.ZipCodeNum).ToList();
				Fake.ActionBeforeList=null;
				Assert.AreEqual(listRead.Count,listRead.Distinct().Count(),"Seed "+seed+": a row came twice.");
				List<long> listLost=listKeys.Except(hashSetDeleted).Except(listRead).ToList();
				Assert.AreEqual(0,listLost.Count,"Seed "+seed+": rows were lost.");
			}
		}

		///<summary>So many rows before the place are deleted that the next page is past the end: the reading goes back and finds the rest.</summary>
		[TestMethod]
		public void MoreRowsDeletedThanThePagesRead_LoseNone() {
			List<long> listKeys=AddZips(2300);
			Fake.ActionBeforeList=offset => {
				if(offset==1998) {
					listKeys.Take(1999).ToList().ForEach(x => Fake.DeleteElsewhere(_tableZip,x));
				}
			};
			CollectionAssert.IsSubsetOf(listKeys.Skip(1999).ToList(),ApiRows.List<B.ZipCode>().Select(x => x.ZipCodeNum).ToList());
			Assert.IsTrue(TakeRequests().Count<=8);
		}

		///<summary>A row that is met on two pages is there once, as it was when it was read last.</summary>
		[TestMethod]
		public void ARowOnTwoPages_IsTheLaterOne() {
			List<long> listKeys=AddZips(8);
			Fake.ActionBeforeList=offset => {
				if(offset==4) {
					Fake.ChangeElsewhere(_tableZip,listKeys[4],"City","Changedville");
				}
			};
			List<B.ZipCode> listZipCodes=ReadSmallPages();
			Assert.AreEqual(8,listZipCodes.Count);
			Assert.AreEqual("Changedville",listZipCodes[4].City);
		}

		///<summary>The place where the reading stopped is gone at every page: it ends with an error and not with half of the list, nor never.</summary>
		[TestMethod]
		public void AListThatNeverHoldsStill_EndsWithAnError() {
			AddZips(30);
			Fake.ActionBeforeList=offset => {
				Fake.GetAll(_tableZip).ForEach(x => Fake.DeleteElsewhere(_tableZip,x["ZipCodeNum"]!.GetValue<long>()));
				AddZips(offset==0 ? 30 : 3);
			};
			//Each time the list is read from its start again it has other rows, which are new ones: they don't keep the reading going for ever.
			Assert.AreEqual("changed_while_read",Assert.ThrowsExactly<ApiException>(() => ReadSmallPages()).Code);
			Fake.ActionBeforeList=null;
			Fake.ReadAnswerOverride=new JsonObject { ["Items"]=new JsonArray(Fake.GetAll(_tableZip).Take(2).Select(x => (JsonNode?)x).ToArray()),["Next"]="/api/v1/zipcodes?Offset=1000" };
			TakeRequests();
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => ApiRows.List<B.ZipCode>());
			Assert.AreEqual("changed_while_read",apiException.Code);
			Assert.IsFalse(apiException.IsMaybeDone,"Nothing was saved.");
			Assert.AreEqual(21,TakeRequests().Count);
		}

		[TestMethod]
		public void AnAnswerThatIsNoPage_IsRefused() {
			JsonObject jsonObjectRow=Fake.Get(_tableZip,AddZips(1)[0])!;
			JsonObject jsonObjectWithoutKey=jsonObjectRow.DeepClone().AsObject();
			jsonObjectWithoutKey["ZipCodeNum"]=null;
			foreach(JsonObject jsonObject in new[] {
				new JsonObject(),new JsonObject { ["Items"]="x" },new JsonObject { ["Items"]=new JsonArray((JsonNode?)null) },
				new JsonObject { ["Items"]=new JsonArray(jsonObjectWithoutKey) },new JsonObject { ["Items"]=new JsonArray(),["Next"]=5 },
				new JsonObject { ["Items"]=new JsonArray(jsonObjectRow),["Next"]="/api/v1/zipcodes?Offset=1" } })
			{
				Fake.ReadAnswerOverride=jsonObject;
				Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => ApiRows.List<B.ZipCode>()).Code,jsonObject.ToJsonString());
			}
		}
		#endregion Pages

		#region Filters
		private static List<KeyValuePair<string,string>> GetQuery<T>(ApiRowFilter<T> apiRowFilter) where T:B.TableBase {
			ApiRowQuery apiRowQuery=new ApiRowQuery("listTest");
			apiRowFilter.Fill(apiRowQuery);
			return apiRowQuery.GetQueries().Single();
		}

		private static string GetQueryText<T>(ApiRowFilter<T> apiRowFilter) where T:B.TableBase {
			return string.Join("&",GetQuery(apiRowFilter).Select(x => x.Key+"="+x.Value));
		}

		[TestMethod]
		public void AFilter_ChoosesTheRows() {
			long key1=Fake.Add(_tableAppointment,new JsonObject { ["PatNum"]=71,["AptStatus"]="Complete",["DateTStamp"]="2026-11-02T10:00:00-08:00" });
			long key2=Fake.Add(_tableAppointment,new JsonObject { ["PatNum"]=71,["AptStatus"]="Scheduled",["DateTStamp"]="2026-11-05T10:00:00-08:00" });
			Fake.Add(_tableAppointment,new JsonObject { ["PatNum"]=72,["AptStatus"]="Complete" });
			Assert.AreEqual(key1,ApiRows.List(new AppointmentFilter { PatNum=71,AptStatus=B.ApptStatus.Complete }).Single().AptNum);
			Assert.AreEqual("GET /appointments?PatNum=71&AptStatus=Complete&Limit=1000",TakeRequests().Single());
			Assert.AreEqual(key2,ApiRows.List(new AppointmentFilter { DateTStamp=new DateTime(2026,11,4) }).Single().AptNum);
		}

		[TestMethod]
		public void EachKindOfValue_IsWrittenAsTheApiReadsIt() {
			Assert.AreEqual("",GetQueryText(new AppointmentFilter()));
			Assert.AreEqual("DateTStamp=2026-12-01T08:30:15-08:00&ClinicNum=0&AptStatuses=Scheduled,Complete&PatNums=71,72",GetQueryText(new AppointmentFilter {
				DateTStamp=new DateTime(2026,12,1,8,30,15),ClinicNum=0,AptStatuses=new[] { B.ApptStatus.Scheduled,B.ApptStatus.Complete },PatNums=new long[] { 71,72 } }));
			Assert.AreEqual("IsFrequent=false",GetQueryText(new ZipCodeFilter { IsFrequent=false }));
			Assert.AreEqual("ProcDate=2026-12-05",GetQueryText(new ProcedureFilter { ProcDate=new DateTime(2026,12,5,9,0,0) }));
			Assert.AreEqual("ProcCode=D0120&TreatArea=Mouth",GetQueryText(new ProcedureCodeFilter { ProcCode="D0120",TreatArea=B.TreatmentArea.Mouth }));
			Assert.AreEqual("ZipCodeDigits=",GetQueryText(new ZipCodeFilter { ZipCodeDigits="" }),"An empty text is a value to look for.");
		}

		[TestMethod]
		public void AValueThatTheFilterDoesNotTake_IsRefusedBeforeACall_AndNotQuoted() {
			foreach((string name,Action action) in new (string,Action)[] {
				("PatNum",() => ApiRows.List(new AppointmentFilter { PatNum=0 })),
				("ClinicNum",() => ApiRows.List(new AppointmentFilter { ClinicNum=-1 })),
				("AptStatus",() => ApiRows.List(new AppointmentFilter { AptStatus=(B.ApptStatus)4711 })),
				("DateTStamp",() => ApiRows.List(new AppointmentFilter { DateTStamp=DateTime.MinValue })),
				("ZipCodeDigits",() => ApiRows.List(new ZipCodeFilter { ZipCodeDigits=" 4711" })) })
			{
				ArgumentException argumentException=Assert.ThrowsExactly<ArgumentException>(action,name);
				Assert.IsFalse(argumentException.Message.Contains("4711"),argumentException.Message);
				StringAssert.Contains(argumentException.Message,name);
			}
			Assert.AreEqual(0,TakeRequests().Count);
		}

		///<summary>Calls the ApiRowQuery.Add that a generated class calls for this type of values, every other argument by its name.</summary>
		private static void Add<TValues>(ApiRowQuery apiRowQuery,string name,TValues values,params (string name,object value)[] arrayArguments) {
			foreach(MethodInfo methodInfo in typeof(ApiRowQuery).GetMethods(BindingFlags.NonPublic|BindingFlags.Instance).Where(x => x.Name=="Add")) {
				Type typeValues=typeof(TValues);
				MethodInfo methodInfoAdd=methodInfo.IsGenericMethodDefinition && typeValues.IsGenericType && typeValues.GetGenericArguments()[0].IsEnum
					? methodInfo.MakeGenericMethod(typeValues.GetGenericArguments()[0]) : methodInfo;
				ParameterInfo[] arrayParameters=methodInfoAdd.GetParameters();
				if(arrayParameters[1].ParameterType!=typeValues) {
					continue;
				}
				object?[] arrayValues=arrayParameters.Select(x => arrayArguments.Any(y => y.name==x.Name) ? arrayArguments.First(y => y.name==x.Name).value : x.HasDefaultValue ? x.DefaultValue : null).ToArray();
				arrayValues[0]=name;
				arrayValues[1]=values;
				try {
					methodInfoAdd.Invoke(apiRowQuery,arrayValues);
				}
				catch(TargetInvocationException ex) {
					System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException!).Throw();
				}
				return;
			}
			Assert.Fail("No Add for "+typeof(TValues));
		}

		private static string GetText(ApiRowQuery apiRowQuery) {
			return string.Join(" | ",apiRowQuery.GetQueries().Select(x => string.Join("&",x.Select(y => y.Key+"="+y.Value))));
		}

		///<summary>The filters with several values, which come once the specification says what they compare: parted by commas, each value once, in several lists when there are more than one call takes.</summary>
		[TestMethod]
		public void AFilterWithSeveralValues_IsWrittenAsTheApiReadsIt() {
			ApiRowEnum apiRowEnum=_tableAppointment.Columns.First(x => x.Name=="AptStatus").ApiRowEnum!;
			ApiRowQuery apiRowQuery=new ApiRowQuery("listTest");
			Add<IReadOnlyCollection<long>?>(apiRowQuery,"Ops",new long[] { 3,4,3 },("minimum",1L));
			Add<IReadOnlyCollection<B.ApptStatus>?>(apiRowQuery,"AptStatuses",new[] { B.ApptStatus.Scheduled,B.ApptStatus.Complete },("apiRowEnum",apiRowEnum));
			Add<IReadOnlyCollection<string>?>(apiRowQuery,"Codes",new[] { "D0120","D1110" });
			Add<IReadOnlyCollection<long>?>(apiRowQuery,"ProvNums",null);
			Assert.AreEqual("Ops=3,4&AptStatuses=Scheduled,Complete&Codes=D0120,D1110",GetText(apiRowQuery));
			Add<IReadOnlyCollection<long>?>(apiRowQuery,"PatNums",new long[] { 1,2,3,4,5 },("maxItems",2));
			string start="Ops=3,4&AptStatuses=Scheduled,Complete&Codes=D0120,D1110&PatNums=";
			Assert.AreEqual(start+"1,2 | "+start+"3,4 | "+start+"5",GetText(apiRowQuery));
			Assert.ThrowsExactly<ArgumentException>(() => Add<IReadOnlyCollection<long>?>(apiRowQuery,"AptNums",new long[] { 1,2,3 },("maxItems",2)),"Two of them would be every pair.");
			Assert.ThrowsExactly<ArgumentException>(() => Add<IReadOnlyCollection<long>?>(apiRowQuery,"Ops",new long[] { 3,0 },("minimum",1L)));
			Assert.ThrowsExactly<ArgumentException>(() => Add<IReadOnlyCollection<string>?>(apiRowQuery,"Codes",new[] { "D0120,D1110" }));
			Assert.ThrowsExactly<ArgumentException>(() => Add<IReadOnlyCollection<string>?>(apiRowQuery,"Codes",new[] { "" }));
			Assert.ThrowsExactly<ArgumentException>(() => Add<string?>(apiRowQuery,"State","Gone",("arrayNames",new[] { "Open","Closed" }),("maxLength",9)));
			Assert.ThrowsExactly<ArgumentException>(() => Add<long?>(apiRowQuery,"PatNum",null,("isRequired",true)));
			Assert.IsFalse(apiRowQuery.IsNothingAsked);
			Add<IReadOnlyCollection<long>?>(apiRowQuery,"ProvNums",new long[0]);
			Assert.IsTrue(apiRowQuery.IsNothingAsked);
			Assert.AreEqual("",GetText(apiRowQuery),"No values are no rows, not all of them, and no call.");
		}

		///<summary>Every table has its class of filters, each filter goes out under its own name and alone, and none is called as the paging is.</summary>
		[TestMethod]
		public void EveryFilterOfEveryTable_GoesOutUnderItsName() {
			int count=0;
			foreach(ApiRowTable apiRowTable in ApiRowTables.All) {
				Assert.IsNotNull(apiRowTable.List,apiRowTable.TypeRow.Name);
				Assert.AreEqual(1000,apiRowTable.RowsOfPage,apiRowTable.TypeRow.Name);
				foreach(PropertyInfo propertyInfo in GetFilterType(apiRowTable.TypeRow).GetProperties()) {
					string what=apiRowTable.TypeRow.Name+"."+propertyInfo.Name;
					List<KeyValuePair<string,string>> listQuery=(List<KeyValuePair<string,string>>)typeof(ApiRowReadsTests).GetMethod(nameof(GetQueryOfOne),BindingFlags.NonPublic|BindingFlags.Static)!
						.MakeGenericMethod(apiRowTable.TypeRow).Invoke(null,new object[] { propertyInfo })!;
					Assert.AreEqual(propertyInfo.Name,listQuery.Single().Key,what);
					Assert.AreNotEqual("",listQuery.Single().Value,what);
					Assert.IsFalse(propertyInfo.Name=="Limit" || propertyInfo.Name=="Offset",what);
					count++;
				}
			}
			Assert.IsTrue(count>=333,"Filters were lost: "+count);
		}

		private static List<KeyValuePair<string,string>> GetQueryOfOne<T>(PropertyInfo propertyInfo) where T:B.TableBase {
			ApiRowFilter<T> apiRowFilter=MakeFilter<T>();
			Type type=Nullable.GetUnderlyingType(propertyInfo.PropertyType)??propertyInfo.PropertyType;
			propertyInfo.SetValue(apiRowFilter,type.IsGenericType ? MakeValues(type.GetGenericArguments()[0],propertyInfo.Name) : MakeValue(type,propertyInfo.Name));
			return GetQuery(apiRowFilter);
		}

		private static Array MakeValues(Type type,string name) {
			Array array=Array.CreateInstance(type,1);
			array.SetValue(MakeValue(type,name),0);
			return array;
		}

		///<summary>A few filters take only the words that the specification names.</summary>
		private static object MakeValue(Type type,string name) {
			if(type.IsEnum) {
				return Enum.GetValues(type).GetValue(Enum.GetValues(type).Length-1)!;
			}
			return type==typeof(long) ? 7L : type==typeof(bool) ? true : type==typeof(DateTime) ? new DateTime(2026,12,1) : (object)(name=="ClaimStatuses" ? "W" : name=="SearchBy" ? "Words" : "D0120");
		}

		///<summary>CLAUDE.md: patient data never goes into an address. A filter that takes something personal (x-personal: a name, a phone number, a birth date, words of a note) is not made.</summary>
		[TestMethod]
		public void NoFilter_TakesSomethingPersonal() {
			foreach((Type type,string name) in new[] { (typeof(PatientFilter),"LName"),(typeof(PatientFilter),"FName"),(typeof(PatientFilter),"Birthdate"),(typeof(PatientFilter),"Phone"),
				(typeof(PatientFilter),"Email"),(typeof(PatientFilter),"SSN"),(typeof(ReferralFilter),"LName"),(typeof(ContactFilter),"LName"),(typeof(AppointmentFilter),"NoteContains"),(typeof(InsSubFilter),"SubscriberID") })
			{
				Assert.IsNull(type.GetProperty(name),type.Name+"."+name);
			}
			Assert.IsNotNull(typeof(PatientFilter).GetProperty("PatStatus"));
			Assert.IsNotNull(typeof(CarrierFilter).GetProperty("CarrierName"),"Nobody's own data.");
		}

		///<summary>The search for patients is a read, though its text stands in the body of a POST: nothing is saved, and it may be sent again.</summary>
		[TestMethod]
		public void ASearchByPost_IsARead() {
			Assert.AreEqual("POST",ApiOperations.SearchPatients.Method);
			Assert.IsTrue(ApiOperations.SearchPatients.IsReadsOnly);
			Assert.IsFalse(ApiOperations.SearchPatients.TakesIdempotencyKey);
			Assert.IsTrue(ApiRowTables.All.SelectMany(x => new[] { x.Get,x.List,x.Create,x.Update }).All(x => x==null || !x.IsReadsOnly));
		}

		///<summary>What the specification says of a list's own keys: these tables' rows are read by many keys, and each filter is there.</summary>
		[TestMethod]
		public void TablesReadByManyKeys() {
			CollectionAssert.IsSubsetOf(new[] { "Appointment","Patient","PatientNote" },ApiRowTables.All.Where(x => x.KeysFilter!="").Select(x => x.TypeRow.Name).ToList());
		}

		///<summary>Every place of the program that asks for rows by many keys (ApiRows.GetMany) names a table whose list takes them: for another one it throws when the place is first reached.</summary>
		[TestMethod]
		public void EveryTableAskedByManyKeys_HasTheFilter() {
			string root=ApiAreaTests.FindRepoRoot();
			List<string> listProblems=new List<string>();
			int count=0;
			foreach(string folder in new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD" }) {
				foreach(string file in System.IO.Directory.EnumerateFiles(System.IO.Path.Combine(root,folder),"*.cs",System.IO.SearchOption.AllDirectories)) {
					string text=System.IO.File.ReadAllText(file);
					foreach(System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(text,@"ApiRows\.GetMany<([\w.:]+)>")) {
						string name=match.Groups[1].Value;
						System.Text.RegularExpressions.Match matchAlias=System.Text.RegularExpressions.Regex.Match(text,@"(?m)^\s*using "+System.Text.RegularExpressions.Regex.Escape(name)+@"\s*=\s*([\w.:]+);");
						name=(matchAlias.Success ? matchAlias.Groups[1].Value : name).Split('.').Last();
						Type? type=typeof(B.Patient).Assembly.GetType("OpenPmsDentalBusiness."+name);
						count++;
						if(type==null || ApiRowTables.Get(type).KeysFilter=="") {
							listProblems.Add(System.IO.Path.GetFileName(file)+": "+name);
						}
					}
				}
			}
			Assert.IsTrue(count>20,"Only "+count+" places were found.");
			Assert.AreEqual("",string.Join(", ",listProblems));
		}
		#endregion Filters
	}
}
