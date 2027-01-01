// API-ROWS (docs/specs/api-rows.md, sections 3 to 5): the adapter for plain tables against the fake API's plain resources (FakeRowsApi): what is sent
// and what is not, someone else's change, in use, a list saved whole, and a save sent again after a lost answer; and the zip codes, the first table
// routed. No database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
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
	public class ApiRowsTests {
		private static readonly ApiRowTable _tableZip=ApiRowTables.Get(typeof(B.ZipCode));
		private static readonly ApiRowTable _tableType=ApiRowTables.Get(typeof(B.AppointmentType));
		private static readonly ApiRowTable _tableEquipment=ApiRowTables.Get(typeof(B.Equipment));
		private FakeApiServer _server=null!;
		private PrefsFilled _prefsFilled=null!;
		private ApiTransport _transport=null!;
		private FakeRowsApi Fake => _server.Rows!;
		private readonly List<string> _listLog=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
			_server=ApiTestKit.StartServer();
			_server.Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			_transport=ApiTestKit.CreateTransport(_server.Address,_listLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		private List<string> TakeRequests() {
			List<string> listRequests=_server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			_server.ClearRequests();
			return listRequests;
		}

		private JsonObject GetBody(string method) {
			return JsonNode.Parse(_server.GetRequests().Last(x => x.Method==method).Body)!.AsObject();
		}

		private B.ZipCode AddZip() {
			long key=Fake.Add(_tableZip,new JsonObject { ["ZipCodeDigits"]="98270",["City"]="Exampleville",["State"]="WA",["IsFrequent"]=true });
			return new B.ZipCode { ZipCodeNum=key,ZipCodeDigits="98270",City="Exampleville",State="WA",IsFrequent=true };
		}

		///<summary>TEXT-LENGTHS: refused before anything is sent, with the field and the limit, as the API refuses it; the database cut it.</summary>
		[TestMethod]
		public void ATextLongerThanItsColumn_IsRefused_NotCut() {
			B.ZipCode zipCodeOld=AddZip();
			B.ZipCode zipCode=AddZip();
			zipCode.ZipCodeNum=zipCodeOld.ZipCodeNum;
			zipCode.ZipCodeDigits=new string('9',21);
			foreach(Action action in new Action[] { () => ApiRows.Update(zipCode,zipCodeOld),() => ApiRows.Insert(new B.ZipCode { ZipCodeDigits=new string('9',21),City="",State="" }) }) {
				TakeRequests();
				ApiException apiException=Assert.ThrowsExactly<ApiException>(action);
				Assert.AreEqual("400 ZipCodeDigits:too_long",apiException.Status+" "+apiException.FieldErrors.Single().Field+":"+apiException.FieldErrors.Single().Code);
				StringAssert.Contains(apiException.Message,"it can have 20 characters and has 21");
				Assert.IsFalse(apiException.Message.Contains("999")||apiException.ToLogLine().Contains("999"),"The text itself is in no message and no log.");
				Assert.IsFalse(TakeRequests().Any(x => !x.StartsWith("GET ")));
			}
			zipCode.ZipCodeDigits=new string('9',20);
			Assert.IsTrue(ApiRows.Update(zipCode,zipCodeOld));
		}

		#region Every table
		///<summary>Those that are only read (rows.txt, "Class!save") have nothing to walk: ApiRowTableTests.TheClaimsTables_AreOnlyRead.</summary>
		[TestMethod]
		public void EveryTable_InsertUpdateDelete_KeepsEveryColumnItWrites() {
			foreach(ApiRowTable apiRowTable in ApiRowTables.All.Where(x => x.Create!=null || x.Update!=null || x.Delete!=null || x.ReplaceAll!=null)) {
				try {
					typeof(ApiRowsTests).GetMethod(nameof(WalkTable),BindingFlags.NonPublic|BindingFlags.Instance)!
						.MakeGenericMethod(apiRowTable.TypeRow).Invoke(this,new object[] { apiRowTable });
				}
				catch(TargetInvocationException ex) {
					Assert.Fail(apiRowTable.TypeRow.Name+", after "+string.Join(", ",TakeRequests().TakeLast(3))+": "+ex.InnerException);
				}
			}
		}

		private void WalkTable<T>(ApiRowTable apiRowTable) where T:B.TableBase {
			string name=typeof(T).Name;
			T row=(T)ApiRowTableTests.MakeFull(apiRowTable,1);
			long key;
			if(apiRowTable.Create==null) {//made by another save: the row is there
				key=Fake.Add(apiRowTable,ApiRowValues.ToJson(apiRowTable,row));
				apiRowTable.FieldKey.FieldInfo.SetValue(row,key);
			}
			else {
				key=ApiRows.Insert(row);
			}
			Assert.AreEqual(key,apiRowTable.FieldKey.GetValue(row),name+": the new key is put into the row.");
			JsonObject jsonObjectStored=Fake.Get(apiRowTable,key)!;
			JsonObject jsonObjectRow=ApiRowValues.ToJson(apiRowTable,row);
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create) && !x.IsStamp && !x.IsStampOnInsert)) {
				Assert.AreEqual(jsonObjectRow[apiRowField.Column.Name]!.ToJsonString(),jsonObjectStored[apiRowField.Column.Name]!.ToJsonString(),
					name+"."+apiRowField.Column.Name);
			}
			//What only an update takes (a popup's archiving), and a time the insert stamps (a clock event's), is not stored by the create: the row has it empty, as it is stored.
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => apiRowTable.Create!=null && (x.Column.Uses==ApiRowUse.Update || x.IsStampOnInsert))) {
				apiRowField.FieldInfo.SetValue(row,apiRowField.FieldInfo.FieldType==typeof(string) ? "" : Activator.CreateInstance(apiRowField.FieldInfo.FieldType));
			}
			TakeRequests();
			//Each column by itself: changed, only that column is sent; the same again, nothing is.
			T rowOther=(T)ApiRowTableTests.MakeFull(apiRowTable,2);
			MethodInfo methodInfoClone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.NonPublic|BindingFlags.Instance)!;
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => apiRowTable.Update!=null && x.Column.Uses.HasFlag(ApiRowUse.Update) && !x.IsStamp && !x.IsExcludedFromUpdate)) {//else its window saves it (saved.txt)
				string what=name+"."+apiRowField.Column.Name;
				T rowOld=(T)methodInfoClone.Invoke(row,null)!;
				object? value=apiRowField.GetValue(rowOther);
				if(Equals(value,apiRowField.GetValue(row))) {//true, or the last member of an enum: the empty value is another one, or an enum's first member (not every one has a 0)
					value=apiRowField.Column.Kind==ApiRowKind.Enum ? Enum.ToObject(apiRowField.FieldInfo.FieldType,apiRowField.Column.ApiRowEnum!.Members[0].value)
						: Activator.CreateInstance(apiRowField.FieldInfo.FieldType);
				}
				apiRowField.FieldInfo.SetValue(row,value);
				Assert.IsTrue(ApiRows.Update(row,rowOld),what);
				CollectionAssert.AreEqual(new[] { apiRowField.Column.Name },GetBody("PUT").Select(x => x.Key).ToList(),what);
				CollectionAssert.AreEqual(new[] { "GET "+apiRowTable.Collection+"/"+key,"PUT "+apiRowTable.Collection+"/"+key },TakeRequests(),what);
				Assert.IsFalse(ApiRows.Update(row,row),what);
				Assert.AreEqual(0,TakeRequests().Count,what+": nothing changed, nothing is asked or sent.");
			}
			if(apiRowTable.Delete==null) {
				CollectionAssert.Contains(new[] { typeof(B.ComputerPref),typeof(B.ProcedureCode),typeof(B.EhrPatient),typeof(B.Question),typeof(B.Popup),typeof(B.PatientNote),
					typeof(B.Operatory),typeof(B.FeeSched),typeof(B.DiscountPlan),typeof(B.CovCat),typeof(B.ElectID),typeof(B.InsVerify),
					typeof(B.SupplyLot),typeof(B.PaySplit),typeof(B.CDSPermission),typeof(B.OIDInternal),typeof(B.Provider),
					typeof(B.PayPlanCharge),typeof(B.PayPlanLink),typeof(B.VaccineObs),typeof(B.GradingScaleItem),typeof(B.EvaluationCriterionDef),typeof(B.EvaluationCriterion),typeof(B.Clinic),typeof(B.PharmClinic) },typeof(T),
					"A table no one deletes from by itself.");
				return;
			}
			ApiRows.Delete(row);
			Assert.IsNull(Fake.Get(apiRowTable,key),name);
			TakeRequests();
		}

		[TestMethod]
		public void Values_AreWrittenByTheContract() {
			ApiRows.Insert(new B.Equipment { Description="Autoclave",DatePurchased=new DateTime(2026,3,10,8,0,0),PurchaseCost=1234.5,MarketValue=10.126 });
			JsonObject jsonObjectBody=GetBody("POST");
			Assert.AreEqual("\"2026-03-10\"",jsonObjectBody["DatePurchased"]!.ToJsonString());
			Assert.IsTrue(jsonObjectBody.ContainsKey("DateSold") && jsonObjectBody["DateSold"]==null,"An empty date is null, and is sent.");
			Assert.IsTrue(jsonObjectBody.ContainsKey("ProvNumCheckedOut") && jsonObjectBody["ProvNumCheckedOut"]==null,"No key is null.");
			Assert.AreEqual("\"\"",jsonObjectBody["Location"]!.ToJsonString(),"Null text is empty text.");
			Assert.AreEqual("1234.5",jsonObjectBody["PurchaseCost"]!.ToJsonString());
			Assert.AreEqual("10.126",jsonObjectBody["MarketValue"]!.ToJsonString(),"Money: the API rounds it to cents.");
			Assert.IsFalse(jsonObjectBody.ContainsKey("DateEntry"),"The API's own to write.");
			ApiRows.Insert(new B.TimeAdjust { EmployeeNum=3,TimeEntry=new DateTime(2026,7,1,9,30,15,500),RegHours=new TimeSpan(-26,-5,-6) });
			jsonObjectBody=GetBody("POST");
			DateTime dateTimeWall=new DateTime(2026,7,1,9,30,15);
			Assert.AreEqual(new DateTimeOffset(dateTimeWall,TimeZoneInfo.Local.GetUtcOffset(dateTimeWall)),
				DateTimeOffset.Parse((string)jsonObjectBody["TimeEntry"]!,System.Globalization.CultureInfo.InvariantCulture),"This computer's offset, whole seconds.");
			Assert.AreEqual("-26:05:06",(string)jsonObjectBody["RegHours"]!,"A length of time, negative and longer than a day.");
			ApiRows.Insert(new B.Account { Description="Checking",AcctType=B.AccountType.Income,AccountColor=Color.FromArgb(255,1,2,3) });
			jsonObjectBody=GetBody("POST");
			Assert.AreEqual("Income",(string)jsonObjectBody["AcctType"]!);
			Assert.AreEqual(Color.FromArgb(255,1,2,3).ToArgb(),(int)jsonObjectBody["AccountColor"]!);
			ApiRows.Insert(new B.ImageAdjustPreset { Description="Bitewing",Gamma=1.236 });
			Assert.AreEqual("1.24",GetBody("POST")["Gamma"]!.ToJsonString(),"A number that is not money, as the program's writers round it.");
			ApiRows.Insert(new B.HieClinic { SupportedCarrierFlags=B.HieCarrierFlags.Medicaid });
			CollectionAssert.AreEquivalent(new[] { "Medicaid" },GetBody("POST")["SupportedCarrierFlags"]!.AsArray().Select(x => (string)x!).ToList());
			//Refused before anything is sent, by the column's name and never its value.
			TakeRequests();
			ArgumentException ex=Assert.ThrowsExactly<ArgumentException>(() => ApiRows.Insert(new B.Equipment { ProvNumCheckedOut=-41 }));
			StringAssert.StartsWith(ex.Message,"Equipment.ProvNumCheckedOut cannot be sent to the OpenPMS API: a key is never negative");
			Assert.IsFalse(ex.Message.Contains("41"));
			Assert.ThrowsExactly<ArgumentException>(() => ApiRows.Insert(new B.Account { AcctType=(B.AccountType)99 }));
			Assert.ThrowsExactly<ArgumentException>(() => ApiRows.Insert(new B.Equipment { PurchaseCost=double.NaN }));
			Assert.ThrowsExactly<ArgumentException>(() => ApiRows.Insert(new B.TimeAdjust { RegHours=TimeSpan.FromHours(1000) }));
			Assert.AreEqual(0,TakeRequests().Count);
		}

		///<summary>What rows are not: requests of an area of its own, with a list of texts, a text inside another object, a file. One place cleans them all, whichever area sends them.</summary>
		[TestMethod]
		public void TheTextsOfAnyRequest_AreAsTheDatabaseKeepsThem() {
			string file=Convert.ToBase64String(new byte[] { 1,2,3 });
			ApiKeptSave apiKeptSave=new ApiKeptSave("","",new JsonObject { ["Note"]="Ready \uD83D\uDE00",["Names"]=new JsonArray("caf\u00E9","\u2714 \uD83E\uDEE0",null),["Inside"]=new JsonObject { ["Text"]="\uD83D\r\n" },
				["File"]=file,["Num"]=5,["None"]=null });
			Assert.IsTrue(JsonNode.DeepEquals(new JsonObject { ["Note"]="Ready \uFFFD",["Names"]=new JsonArray("caf\u00E9","\u2714 \uFFFD",null),["Inside"]=new JsonObject { ["Text"]="\uFFFD\r\n" },["File"]=file,
				["Num"]=5,["None"]=null },apiKeptSave.Body),apiKeptSave.Body.ToJsonString());
		}

		[TestMethod]
		public void Money_AFractionOfACent_IsNeitherAChangeNorAConflict() {
			long key=Fake.Add(_tableEquipment,new JsonObject { ["Description"]="Chair",["PurchaseCost"]=10.01 });//10.0149 in the database, served in cents
			B.Equipment equipmentOld=new B.Equipment { EquipmentNum=key,Description="Chair",PurchaseCost=10.0149 };
			B.Equipment equipment=new B.Equipment { EquipmentNum=key,Description="Chair",PurchaseCost=10.01 };
			Assert.IsFalse(ApiRows.Update(equipment,equipmentOld));
			equipment.Description="Chair 2";
			Assert.IsTrue(ApiRows.Update(equipment,equipmentOld));
			CollectionAssert.AreEqual(new[] { "Description" },GetBody("PUT").Select(x => x.Key).ToList());
		}

		[TestMethod]
		public void AnAnswerThatIsNotWhatItShouldBe_IsRefused() {
			B.ZipCode zipCodeOld=AddZip();
			B.ZipCode zipCode=zipCodeOld.Copy();
			zipCode.City="New Example";
			foreach(JsonNode? jsonNode in new JsonNode?[] { null,5,new JsonObject() }) {
				Fake.ChangeElsewhere(_tableZip,zipCode.ZipCodeNum,"State",jsonNode);
				ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiRows.Update(zipCode,zipCodeOld));
				Assert.AreEqual("invalid_answer",ex.Code);
				Assert.AreEqual("The OpenPMS API's answer to getZipCode cannot be used: State is missing or is not what it should be.",ex.Message);
			}
			Assert.AreEqual(0,Fake.CountWrites);
		}
		#endregion Every table

		#region Someone else's change
		[TestMethod]
		public void Update_ChangedElsewhereSinceTheWindowOpened_NothingSent() {
			B.ZipCode zipCodeOld=AddZip();
			B.ZipCode zipCode=zipCodeOld.Copy();
			zipCode.City="New Example";
			Fake.ChangeElsewhere(_tableZip,zipCode.ZipCodeNum,"IsFrequent",false);
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ApiRows.Update(zipCode,zipCodeOld));
			Assert.AreEqual("This item was changed on another computer. Close it and open it again to see the change.",ex.Message);
			CollectionAssert.AreEqual(new[] { "GET /zipcodes/"+zipCode.ZipCodeNum },TakeRequests());
			Assert.AreEqual("Exampleville",(string)Fake.Get(_tableZip,zipCode.ZipCodeNum)!["City"]!);
		}

		[TestMethod]
		public void UpdateAndDelete_ChangedElsewhereBetweenTheReadAndTheWrite_AreTheApis412() {
			B.ZipCode zipCodeOld=AddZip();
			B.ZipCode zipCode=zipCodeOld.Copy();
			zipCode.City="New Example";
			Fake.ActionBeforeWrite=() => Fake.ChangeElsewhere(_tableZip,zipCode.ZipCodeNum,"State","OR");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ApiRows.Update(zipCode,zipCodeOld));
			Fake.ActionBeforeWrite=() => Fake.ChangeElsewhere(_tableZip,zipCode.ZipCodeNum,"State","ID");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ApiRows.Delete(zipCode));
			Assert.AreEqual(0,Fake.CountWrites);
			Assert.IsNotNull(Fake.Get(_tableZip,zipCode.ZipCodeNum));
		}

		[TestMethod]
		public void Update_WithoutAnOldRow_SendsWhatDiffersFromTheApi() {
			B.ZipCode zipCode=AddZip();
			Assert.IsFalse(ApiRows.Update(zipCode));
			zipCode.State="OR";
			Fake.ChangeElsewhere(_tableZip,zipCode.ZipCodeNum,"City","Elsewhere");
			Assert.IsTrue(ApiRows.Update(zipCode),"It cannot tell the other computer's change, and overwrites it.");
			CollectionAssert.AreEquivalent(new[] { "City","State" },GetBody("PUT").Select(x => x.Key).ToList());
		}

		[TestMethod]
		public void UpdateAndDelete_OfARowGone_AreTheApis404() {
			B.ZipCode zipCodeOld=AddZip();
			B.ZipCode zipCode=zipCodeOld.Copy();
			zipCode.City="New Example";
			Fake.DeleteElsewhere(_tableZip,zipCode.ZipCodeNum);
			Assert.AreEqual(404,Assert.ThrowsExactly<ApiException>(() => ApiRows.Update(zipCode,zipCodeOld)).Status);
			Assert.AreEqual(404,Assert.ThrowsExactly<ApiException>(() => ApiRows.Delete(zipCode)).Status);
		}

		[TestMethod]
		public void AColumnTheApiAloneWrites_IsNoConflict_AndAChangeToIt_IsRefusedNotDropped() {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(B.ClockEvent));
			B.ClockEvent clockEventOld=new B.ClockEvent { EmployeeNum=5,Note="Late",OTimeAuto=new TimeSpan(0,30,0) };
			long key=Fake.Add(apiRowTable,ApiRowValues.ToJson(apiRowTable,clockEventOld));
			clockEventOld.ClockEventNum=key;
			B.ClockEvent clockEvent=clockEventOld.Copy();
			clockEvent.Note="Late bus";
			Fake.ChangeElsewhere(apiRowTable,key,"OTimeAuto","01:00:00");
			Assert.IsTrue(ApiRows.Update(clockEvent,clockEventOld));
			clockEventOld.Note=clockEvent.Note;
			clockEvent.OTimeAuto=new TimeSpan(2,0,0);
			InvalidOperationException ex=Assert.ThrowsExactly<InvalidOperationException>(() => ApiRows.Update(clockEvent,clockEventOld));
			Assert.AreEqual("ClockEvent: the OpenPMS API's Update does not take the changed OTimeAuto.",ex.Message);
			//written once, at the create
			Assert.ThrowsExactly<InvalidOperationException>(() => ApiRows.Update(new B.SupplyOrder { SupplyOrderNum=3,SupplierNum=6 },new B.SupplyOrder { SupplyOrderNum=3,SupplierNum=5 }));
			//A column the API does not serve at all (rows.txt).
			ex=Assert.ThrowsExactly<InvalidOperationException>(() => ApiRows.Insert(new B.Supplier { Name="Example Dental Supply",Password="synthetic" }));
			Assert.AreEqual("Supplier: the OpenPMS API does not serve the changed Password.",ex.Message);
		}
		#endregion Someone else's change

		#region In use
		[TestMethod]
		public void Delete_InUse_SaysWhatUsesIt() {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(B.Laboratory));
			long key=Fake.Add(apiRowTable,new JsonObject { ["Description"]="Example Lab" });
			Fake.DictInUse[key]=new JsonArray(
				new JsonObject { ["kind"]="Patient",["num"]=501,["text"]="patient 501",["name"]="Sampleton, Alex" },
				new JsonObject { ["kind"]="Patient",["num"]=502,["text"]="patient 502",["name"]="Not To Be Seen",["withheld"]=true },
				new JsonObject { ["kind"]="LabCase",["num"]=7,["text"]="lab case 7" },
				new JsonObject { ["kind"]="Bad kind!",["num"]=8,["text"]="x" });
			Fake.CountInUse=12;
			ApiInUseException ex=Assert.ThrowsExactly<ApiInUseException>(() => ApiRows.Delete(new B.Laboratory { LaboratoryNum=key,Description="Example Lab" }));
			Assert.AreEqual(409,ex.Status);
			Assert.AreEqual("Not allowed to delete an item that is in use.",ex.Message);
			Assert.AreEqual(12,ex.Count);
			CollectionAssert.AreEqual(new[] { "Patient 501 Sampleton, Alex","Patient 502 ","LabCase 7 " },ex.UsedBy.Select(x => x.Kind+" "+x.Num+" "+x.Name).ToList());
			Assert.IsTrue(_listLog.Any(x => x.Contains("code=in_use")));
			Assert.IsFalse(_listLog.Any(x => x.Contains("Sampleton") || x.Contains("Synthetic")),"No name and no detail in the log.");
			Assert.IsNotNull(Fake.Get(apiRowTable,key));
		}
		#endregion In use

		#region A list saved whole
		private B.AppointmentType AddType(string name,int itemOrder) {
			long key=Fake.Add(_tableType,new JsonObject { ["AppointmentTypeName"]=name,["ItemOrder"]=itemOrder,["AppointmentTypeColor"]=-1 });
			return new B.AppointmentType { AppointmentTypeNum=key,AppointmentTypeName=name,ItemOrder=itemOrder,AppointmentTypeColor=Color.FromArgb(-1) };
		}

		private static List<B.AppointmentType> Copy(List<B.AppointmentType> listTypes) {
			return listTypes.Select(x => x.Copy()).ToList();
		}

		private string GetStored() {
			return string.Join("; ",Fake.GetAll(_tableType).Select(x => (string)x["AppointmentTypeName"]!+" "+x["ItemOrder"]!.ToJsonString()));
		}

		[TestMethod]
		public void Sync_ANewAChangedAMovedAndARemovedRow_InOneRequest_NewKeysAndPlacesInTheRows() {
			List<B.AppointmentType> listOld=new List<B.AppointmentType> { AddType("Crown",0),AddType("Exam",1),AddType("Filling",2) };
			List<B.AppointmentType> listNew=Copy(listOld);
			listNew.RemoveAt(0);
			listNew[0].Pattern="//XX//";
			listNew.Insert(1,new B.AppointmentType { AppointmentTypeName="Implant" });
			listNew.Insert(0,new B.AppointmentType { AppointmentTypeName="Recall" });
			for(int i=0;i<listNew.Count;i++) {
				listNew[i].ItemOrder=i;
			}
			B.AppointmentType typeColored=listNew[1];
			Assert.IsTrue(ApiRows.Sync(listNew,listOld,new JsonObject { ["AppointmentTypeShowPrompt"]=true },
				x => x==typeColored ? new JsonObject { ["UpdateFutureAppointmentColor"]=true } : null));
			JsonObject jsonObjectBody=GetBody("PUT");
			CollectionAssert.AreEqual(new[] { "GET /appointmenttypes/All","PUT /appointmenttypes" },TakeRequests());
			JsonArray jsonArrayItems=jsonObjectBody["Items"]!.AsArray();
			Assert.IsTrue(jsonArrayItems.All(x => !x!.AsObject().ContainsKey("ItemOrder")),"An item's place is its order.");
			Assert.IsFalse(jsonArrayItems[0]!.AsObject().ContainsKey("AppointmentTypeNum"),"A new row has no key.");
			Assert.IsTrue((bool)jsonArrayItems[1]!["UpdateFutureAppointmentColor"]!);
			Assert.IsFalse(jsonArrayItems[2]!.AsObject().ContainsKey("UpdateFutureAppointmentColor"));
			Assert.IsTrue((bool)jsonObjectBody["AppointmentTypeShowPrompt"]!);
			Assert.IsFalse(jsonObjectBody.ContainsKey("AppointmentTypeShowWarning"),"Left out: unchanged.");
			Assert.AreEqual("Recall 0; Exam 1; Implant 2; Filling 3",GetStored());
			CollectionAssert.AreEqual(Fake.GetAll(_tableType).Select(x => x["AppointmentTypeNum"]!.ToJsonString()).ToList(),
				listNew.Select(x => x.AppointmentTypeNum.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList());
			CollectionAssert.AreEqual(new[] { 0,1,2,3 },listNew.Select(x => x.ItemOrder).ToList());
			//Nothing changed since: the list is read and nothing is sent.
			Assert.IsFalse(ApiRows.Sync(listNew,Copy(listNew)));
			CollectionAssert.AreEqual(new[] { "GET /appointmenttypes/All" },TakeRequests());
		}

		[TestMethod]
		public void Sync_OnlyTheOrderChanged_IsSaved_WhateverTheListsOwnOrder() {
			List<B.AppointmentType> listOld=new List<B.AppointmentType> { AddType("Crown",0),AddType("Exam",1),AddType("Filling",2) };
			List<B.AppointmentType> listNew=Copy(listOld);
			listNew[0].ItemOrder=2;//the list itself in key order, as the program's own save leaves it
			listNew[2].ItemOrder=0;
			Assert.IsTrue(ApiRows.Sync(listNew,listOld));
			Assert.AreEqual("Filling 0; Exam 1; Crown 2",GetStored());
			CollectionAssert.AreEqual(new[] { "Crown 2","Exam 1","Filling 0" },listNew.Select(x => x.AppointmentTypeName+" "+x.ItemOrder).ToList());
		}

		[TestMethod]
		public void Sync_ARowRemoved_AndTheListEmptied() {
			List<B.AppointmentType> listOld=new List<B.AppointmentType> { AddType("Crown",0),AddType("Exam",1) };
			Assert.IsTrue(ApiRows.Sync(listOld.Take(1).ToList(),listOld));
			Assert.AreEqual("Crown 0",GetStored());
			Assert.IsTrue(ApiRows.Sync(new List<B.AppointmentType>(),listOld.Take(1).ToList()));
			Assert.AreEqual("",GetStored());
		}

		[TestMethod]
		public void Sync_ChangedElsewhere_BeforeOrBetween_NothingSaved() {
			List<B.AppointmentType> listOld=new List<B.AppointmentType> { AddType("Crown",0),AddType("Exam",1) };
			List<B.AppointmentType> listNew=Copy(listOld);
			listNew[0].AppointmentTypeName="Crown prep";
			long keyExam=listOld[1].AppointmentTypeNum;
			B.AppointmentType? typeAdded=null;
			Action[] arrayChanges=new Action[] {
				() => Fake.ChangeElsewhere(_tableType,keyExam,"IsHidden",true),
				() => {//the order counts
					Fake.ChangeElsewhere(_tableType,keyExam,"IsHidden",false);
					Fake.ChangeElsewhere(_tableType,keyExam,"ItemOrder",5);
				},
				() => {
					Fake.ChangeElsewhere(_tableType,keyExam,"ItemOrder",1);
					typeAdded=AddType("Implant",2);
				},
			};
			foreach(Action action in arrayChanges) {
				action();
				ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ApiRows.Sync(listNew,listOld));
				Assert.AreEqual("This list was changed on another computer. Close it and open it again to see the change.",ex.Message);
				CollectionAssert.AreEqual(new[] { "GET /appointmenttypes/All" },TakeRequests());
			}
			listOld.Add(typeAdded!);
			listNew=Copy(listOld);
			listNew[0].AppointmentTypeName="Crown prep";
			Fake.ActionBeforeWrite=() => Fake.ChangeElsewhere(_tableType,keyExam,"Pattern","XX");
			ApiPreconditionFailedException exBetween=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ApiRows.Sync(listNew,listOld));
			StringAssert.StartsWith(exBetween.Message,"This list was changed");
			Assert.AreEqual(0,Fake.CountWrites);
		}

		[TestMethod]
		public void Sync_ARemovedRowInUse_NothingSaved() {
			List<B.AppointmentType> listOld=new List<B.AppointmentType> { AddType("Crown",0),AddType("Exam",1) };
			List<B.AppointmentType> listNew=Copy(listOld);
			listNew.RemoveAt(1);
			listNew[0].AppointmentTypeName="Crown prep";
			Fake.DictInUse[listOld[1].AppointmentTypeNum]=new JsonArray(new JsonObject { ["kind"]="Appointment",["num"]=301,["text"]="appointment 301" });
			Assert.AreEqual("Appointment",Assert.ThrowsExactly<ApiInUseException>(() => ApiRows.Sync(listNew,listOld)).UsedBy[0].Kind);
			Assert.AreEqual("Crown 0; Exam 1",GetStored());
		}

		[TestMethod]
		public void Sync_WhatTheListDoesNotTake_IsRefusedBeforeItIsSent() {
			List<B.AppointmentType> listOld=new List<B.AppointmentType> { AddType("Crown",0) };
			Assert.ThrowsExactly<ArgumentException>(() => ApiRows.Sync(Copy(listOld),listOld,new JsonObject { ["ShowPrompt"]=true }));
			Assert.ThrowsExactly<ArgumentException>(() => ApiRows.Sync(Copy(listOld),listOld,null,x => new JsonObject { ["Color"]=true }));
			InvalidOperationException ex=Assert.ThrowsExactly<InvalidOperationException>(() => ApiRows.Sync(new List<B.ZipCode>(),new List<B.ZipCode>()));
			Assert.AreEqual("The OpenPMS API has no operation to get all for ZipCode.",ex.Message);
			Assert.AreEqual(0,TakeRequests().Count);
		}
		#endregion A list saved whole

		#region Sent again after a lost answer
		///<summary>Runs a save whose every answer is lost, though the API does it.</summary>
		private void MakeUnanswered(Action action) {
			Fake.CountAnswersToLose=2;//the call and the transport's own second try
			try {
				Assert.ThrowsExactly<ApiUnavailableException>(action);
			}
			finally {
				Fake.CountAnswersToLose=0;
			}
		}

		[TestMethod]
		public void Insert_AnswerLost_SentAgainWithTheSameKey_OneRow() {
			B.ZipCode zipCode=new B.ZipCode { ZipCodeDigits="98270",City="Exampleville",State="WA" };
			MakeUnanswered(() => ApiRows.Insert(zipCode));
			Assert.AreEqual(0,zipCode.ZipCodeNum);
			long key=ApiRows.Insert(zipCode);//the user presses Save again
			Assert.AreEqual(1,Fake.GetAll(_tableZip).Count);
			Assert.IsNotNull(Fake.Get(_tableZip,key));
			Assert.AreEqual(3,_server.GetRequests().Count);
			Assert.AreEqual(1,_server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
			//The answer read, the key is spent: the same object added again is another row.
			ApiRows.Insert(zipCode);
			Assert.AreEqual(2,Fake.GetAll(_tableZip).Count);
		}

		[TestMethod]
		public void Insert_AnswerLost_TheRowChangedSince_IsNotAddedTwice() {
			B.ZipCode zipCode=new B.ZipCode { ZipCodeDigits="98270",City="Exampleville",State="WA" };
			MakeUnanswered(() => ApiRows.Insert(zipCode));
			zipCode.City="New Example";
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiRows.Insert(zipCode));
			Assert.AreEqual("idempotency_mismatch",ex.Code);
			Assert.AreEqual("This was saved before, but the OpenPMS API's answer did not arrive, and it was changed since. Close the window and open it again to see "
				+"what was saved.",ex.Message);
			Assert.AreEqual(1,Fake.GetAll(_tableZip).Count);
			Assert.AreEqual("idempotency_mismatch",Assert.ThrowsExactly<ApiException>(() => ApiRows.Insert(zipCode)).Code,"Save pressed once more in the same window.");
			Assert.AreEqual(1,Fake.GetAll(_tableZip).Count);
		}

		[TestMethod]
		public void Insert_Refused_TheNextTryHasANewKey() {
			B.Def def=new B.Def { ItemName="Example",Category=B.DefCat.BillingTypes };
			_server.Rows=new FakeRowsApi(new ApiRowTable(typeof(B.Def),"definition","/definitions","DefNum",
				new[] { new ApiRowColumn("DefNum",ApiRowKind.Key,ApiRowUse.None) }));//a service that takes no field
			Assert.AreEqual(400,Assert.ThrowsExactly<ApiException>(() => ApiRows.Insert(def)).Status);
			Assert.AreEqual(400,Assert.ThrowsExactly<ApiException>(() => ApiRows.Insert(def)).Status);
			Assert.AreEqual(2,_server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
		}

		[TestMethod]
		public void Update_AnswerLost_SavedAgain_IsSeenAsSaved() {
			long keyHie=Fake.Add(ApiRowTables.Get(typeof(B.HieClinic)),new JsonObject { ["PathExportCCD"]="A" });
			B.HieClinic hieClinicOld=new B.HieClinic { HieClinicNum=keyHie,PathExportCCD="A" };
			B.HieClinic hieClinic=new B.HieClinic { HieClinicNum=keyHie,PathExportCCD="B" };
			MakeUnanswered(() => ApiRows.Update(hieClinic,hieClinicOld));
			CollectionAssert.AreEqual(new[] { "GET /hieclinics/"+keyHie,"PUT /hieclinics/"+keyHie },TakeRequests(),"No key, no second try.");
			Assert.IsTrue(ApiRows.Update(hieClinic,hieClinicOld),"Not taken for someone else's change.");
			CollectionAssert.AreEqual(new[] { "GET /hieclinics/"+keyHie },TakeRequests());
			//An update that takes an Idempotency-Key is sent again by the transport itself.
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(B.Contact));
			long key=Fake.Add(apiRowTable,new JsonObject { ["LName"]="Sampleton" });
			Fake.CountAnswersToLose=1;
			Assert.IsTrue(ApiRows.Update(new B.Contact { ContactNum=key,LName="Sampleton",FName="Alex" },new B.Contact { ContactNum=key,LName="Sampleton" }));
			CollectionAssert.AreEqual(new[] { "GET /contacts/"+key,"PUT /contacts/"+key,"PUT /contacts/"+key },TakeRequests());
		}

		[TestMethod]
		public void Sync_AnswerLost_SentAgainWordForWord_NoRowTwice() {
			List<B.AppointmentType> listOld=new List<B.AppointmentType> { AddType("Crown",0) };
			List<B.AppointmentType> listNew=Copy(listOld);
			listNew.Add(new B.AppointmentType { AppointmentTypeName="Exam",ItemOrder=1 });
			MakeUnanswered(() => ApiRows.Sync(listNew,listOld));
			TakeRequests();
			Assert.IsTrue(ApiRows.Sync(listNew,listOld));
			CollectionAssert.AreEqual(new[] { "PUT /appointmenttypes" },TakeRequests(),"The list is not read: it would show this save's own row as someone else's.");
			Assert.AreEqual("Crown 0; Exam 1",GetStored());
			Assert.AreEqual(Fake.GetAll(_tableType)[1]["AppointmentTypeNum"]!.ToJsonString(),
				listNew[1].AppointmentTypeNum.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}

		[TestMethod]
		public void Sync_StoppedPartWay_TheRetryIsRefused_NoRowTwice() {
			List<B.AppointmentType> listOld=new List<B.AppointmentType> { AddType("Crown",0) };
			List<B.AppointmentType> listNew=Copy(listOld);
			listNew.Add(new B.AppointmentType { AppointmentTypeName="Exam",ItemOrder=1 });
			listNew.Add(new B.AppointmentType { AppointmentTypeName="Filling",ItemOrder=2 });
			Fake.IsNextReplaceStopped=true;
			Assert.AreEqual(500,Assert.ThrowsExactly<ApiException>(() => ApiRows.Sync(listNew,listOld)).Status);
			Assert.AreEqual("Crown 0; Exam 1",GetStored());
			for(int i=0;i<2;i++) {
				ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ApiRows.Sync(listNew,listOld));
				StringAssert.StartsWith(ex.Message,"This list was changed");
			}
			Assert.AreEqual("Crown 0; Exam 1",GetStored());
		}
		#endregion Sent again after a lost answer

		#region Zip codes, the first table routed
		[TestMethod]
		public void ZipCodes_Routed_EveryWriterThroughTheApi_WithNoDatabase() {
			B.ZipCode zipCode=new B.ZipCode { ZipCodeDigits="98270",City="Exampleville",State="WA" };
			long key=B.ZipCodes.Insert(zipCode);
			Assert.AreEqual(key,zipCode.ZipCodeNum);
			B.ZipCode zipCodeOld=zipCode.Copy();
			zipCode.IsFrequent=true;
			B.ZipCodes.Update(zipCode,zipCodeOld);
			Assert.IsTrue((bool)Fake.Get(_tableZip,key)!["IsFrequent"]!);
			B.ZipCodes.Delete(zipCode);
			Assert.IsNull(Fake.Get(_tableZip,key));
			CollectionAssert.AreEqual(new[] { "POST /zipcodes","GET /zipcodes/"+key,"PUT /zipcodes/"+key,"GET /zipcodes/"+key,"DELETE /zipcodes/"+key },TakeRequests());
		}

		[TestMethod]
		public void SetupLists_KnownToTheRouting_AndSwitchedOff() {
			ApiRouting.FuncIsRoutedOverride=null;
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.SetupLists);
			Assert.IsFalse(ApiRouting.IsRouted(ApiArea.SetupLists),"The program writes the setup lists itself, with or without an API.");
			Assert.AreEqual("setup lists",ApiRouting.GetAreaText(ApiArea.SetupLists));
			Assert.AreEqual("2026123001",ApiRouting.GetStepLevel(ApiArea.SetupLists),"The schema step of the release that switches it on.");
			Assert.AreEqual(("/definitions","SetupListsArea"),ApiRouting.GetFeature(ApiArea.SetupLists));
			CollectionAssert.IsSubsetOf(new[] { "getZipCode","createZipCode","updateZipCode","deleteZipCode" },ApiRouting.GetOperationIds(ApiArea.SetupLists).ToList());
		}
		#endregion Zip codes, the first table routed
	}
}
