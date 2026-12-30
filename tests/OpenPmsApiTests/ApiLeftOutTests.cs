// API-ROWS (docs/specs/api-rows.md, section 3, "A field that is left out"): an answer without a column that may be left out: the row says it does not know it, a save of another change has nothing
// of it, and one that the person typed goes. Against the fake API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiLeftOutTests {
		private FakeApiServer _server=null!;
		private PrefsFilled _prefsFilled=null!;
		private ApiTransport _transport=null!;
		private FakeRowsApi Fake => _server.Rows!;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
			_server=ApiTestKit.StartServer();
			_server.Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);//the session is not the sign-in's
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiLeftOut.FuncColumnsOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		///<summary>The bodies of the writes since the last call, and forgets all requests.</summary>
		private List<string> TakeWrites() {
			List<string> listBodies=_server.GetRequests().Where(x => x.Method!="GET").Select(x => x.Body).ToList();
			_server.ClearRequests();
			return listBodies;
		}

		private static List<string> GetNames(string body) {
			return JsonNode.Parse(body)!.AsObject().Select(x => x.Key).ToList();
		}

		private static JsonObject LeaveOut(JsonObject jsonObject,string[] arrayColumns) {
			JsonObject jsonObjectLeft=jsonObject.DeepClone().AsObject();
			arrayColumns.ToList().ForEach(x => jsonObjectLeft.Remove(x));
			return jsonObjectLeft;
		}

		[TestMethod]
		public void EveryNamedColumn_IsAColumnOfItsClass() {
			foreach(Type type in ApiLeftOut.Types) {
				CollectionAssert.IsSubsetOf(ApiLeftOut.GetColumns(type).ToList(),ApiRowTable.GetDbFields(type).Select(x => x.Name).ToList(),type.Name);
			}
		}

		#region Every table of the row adapter
		[TestMethod]
		public void EveryTable_WithItsColumnsLeftOut_IsRead_AndSavedWithoutThem() {
			List<ApiRowTable> listApiRowTables=ApiRowTables.All.Where(x => ApiLeftOut.GetColumns(x.TypeRow).Count>0).ToList();
			CollectionAssert.IsSubsetOf(new[] { typeof(B.Account),typeof(B.Clinic),typeof(B.EhrProvKey),typeof(B.Employee),typeof(B.Patient),typeof(B.Provider),typeof(B.Referral) },
				listApiRowTables.Select(x => x.TypeRow).ToArray());
			foreach(ApiRowTable apiRowTable in listApiRowTables) {
				try {
					typeof(ApiLeftOutTests).GetMethod(nameof(WalkTable),BindingFlags.NonPublic|BindingFlags.Instance)!.MakeGenericMethod(apiRowTable.TypeRow).Invoke(this,new object[] { apiRowTable });
				}
				catch(TargetInvocationException ex) {
					Assert.Fail(apiRowTable.TypeRow.Name+": "+ex.InnerException);
				}
			}
		}

		private void WalkTable<T>(ApiRowTable apiRowTable) where T:B.TableBase {
			MethodInfo methodInfoClone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.NonPublic|BindingFlags.Instance)!;
			T Copy(T row) => (T)methodInfoClone.Invoke(row,null)!;
			string name=typeof(T).Name;
			string[] arrayColumns=ApiLeftOut.GetColumns(typeof(T)).ToArray();
			T rowDb=(T)ApiRowTableTests.MakeFull(apiRowTable,1);
			long key=Fake.Add(apiRowTable,ApiRowValues.ToJson(apiRowTable,rowDb));
			apiRowTable.FieldKey.FieldInfo.SetValue(rowDb,key);
			JsonObject stored=Fake.Get(apiRowTable,key)!;
			Fake.ColumnsLeftOut=arrayColumns.ToHashSet();
			ApiRowField apiRowFieldOther=apiRowTable.Fields.First(x => x.Column.Kind==ApiRowKind.Text && (apiRowTable.Update==null || x.Column.Uses.HasFlag(ApiRowUse.Update)) && !arrayColumns.Contains(x.Column.Name));
			string other=apiRowFieldOther.Column.Name;
			//Read: the row says which columns it does not know, and a copy says the same; any other column that is missing makes the answer unusable.
			JsonObject answer=LeaveOut(stored,arrayColumns);
			T rowApi=(T)ApiRowValues.FromJson(apiRowTable,answer,"getExample");
			foreach(ApiRowField apiRowField in apiRowTable.Fields) {
				Assert.AreEqual(arrayColumns.Contains(apiRowField.Column.Name),ApiLeftOut.IsNotKnown(apiRowField,Copy(rowApi)),name+"."+apiRowField.Column.Name);
			}
			answer.Remove(other);
			Assert.AreEqual("invalid_answer",Assert.Throws<ApiException>(() => ApiRowValues.FromJson(apiRowTable,answer,"getExample")).Code,name);
			if(apiRowTable.Update==null) {
				return;//only read (rows.txt, "!save")
			}
			//Another change, of the row as the database has it and of the row as the API answered it: that change alone is sent.
			foreach(T row in new[] { rowDb,rowApi }) {
				T rowNew=Copy(row);
				apiRowFieldOther.FieldInfo.SetValue(rowNew,"Changed");
				Assert.IsTrue(ApiRows.Update(rowNew,row),name);
				Assert.AreEqual(new JsonObject { [other]="Changed" }.ToJsonString(),TakeWrites().Single(),name);
				//The same without an old row, back to what it was
				Assert.IsTrue(ApiRows.Update(Copy(row)),name);
				CollectionAssert.AreEqual(new[] { other },GetNames(TakeWrites().Single()),name);
				Assert.IsFalse(ApiRows.Update(Copy(row)),name);
			}
			Assert.AreEqual(stored.ToJsonString(),Fake.Get(apiRowTable,key)!.ToJsonString(),name+": what is left out is as it was.");
			//Somebody else's change of a column that the answer has is still a conflict.
			Fake.ChangeElsewhere(apiRowTable,key,other,"Changed elsewhere");
			T rowRefused=Copy(rowDb);
			apiRowFieldOther.FieldInfo.SetValue(rowRefused,"Mine");
			Assert.Throws<ApiPreconditionFailedException>(() => ApiRows.Update(rowRefused,rowDb));
			Assert.AreEqual(0,TakeWrites().Count,name);
			Fake.ChangeElsewhere(apiRowTable,key,other,stored[other]!.DeepClone());
			//What the person typed is sent, and the API decides: into a row of the database, and into one that came without it.
			T rowTyped=(T)ApiRowTableTests.MakeFull(apiRowTable,2);
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => arrayColumns.Contains(x.Column.Name) && x.Column.Uses.HasFlag(ApiRowUse.Update))) {
				foreach(T row in new[] { rowDb,rowApi }) {
					T rowNew=Copy(row);
					apiRowField.FieldInfo.SetValue(rowNew,apiRowField.GetValue(rowTyped));
					Assert.IsTrue(ApiRows.Update(rowNew,row),name);
					CollectionAssert.AreEqual(new[] { apiRowField.Column.Name },GetNames(TakeWrites().Single()),name);
				}
			}
			Fake.ColumnsLeftOut=new HashSet<string>();
		}

		///<summary>A list saved whole names no column that its items came without.</summary>
		[TestMethod]
		public void AListSavedWhole_HasNothingOfWhatIsLeftOut() {
			ApiRowTable apiRowTable=ApiRowTables.Get<B.AppointmentType>();
			ApiLeftOut.FuncColumnsOverride=x => x==typeof(B.AppointmentType) ? new[] { nameof(B.AppointmentType.Pattern) } : Array.Empty<string>();
			B.AppointmentType appointmentType=(B.AppointmentType)ApiRowTableTests.MakeFull(apiRowTable,1);
			appointmentType.AppointmentTypeNum=Fake.Add(apiRowTable,ApiRowValues.ToJson(apiRowTable,appointmentType));
			Fake.ColumnsLeftOut=new HashSet<string> { nameof(B.AppointmentType.Pattern) };
			B.AppointmentType appointmentTypeNew=appointmentType.Copy();
			appointmentTypeNew.AppointmentTypeName="Changed";
			Assert.IsFalse(ApiRows.Sync(new List<B.AppointmentType> { appointmentType.Copy() },new List<B.AppointmentType> { appointmentType }));
			Assert.IsTrue(ApiRows.Sync(new List<B.AppointmentType> { appointmentTypeNew },new List<B.AppointmentType> { appointmentType }));
			JsonObject jsonObjectItem=JsonNode.Parse(TakeWrites().Single())!["Items"]![0]!.AsObject();
			Assert.IsFalse(jsonObjectItem.ContainsKey(nameof(B.AppointmentType.Pattern)));
			Assert.AreEqual("Changed",(string?)jsonObjectItem[nameof(B.AppointmentType.AppointmentTypeName)]);
			Assert.AreEqual(ApiRowValues.ToJson(apiRowTable,appointmentType)["Pattern"]!.ToJsonString(),Fake.Get(apiRowTable,appointmentType.AppointmentTypeNum)!["Pattern"]!.ToJsonString());
		}

		///<summary>A new row made from one that came without a column does not say that it is empty.</summary>
		[TestMethod]
		public void ANewRowFromOneThatCameWithout_DoesNotNameTheColumn() {
			ApiRowTable apiRowTable=ApiRowTables.Get<B.Employee>();
			JsonObject answer=LeaveOut(ApiRowValues.ToJson(apiRowTable,ApiRowTableTests.MakeFull(apiRowTable,1)),new[] { "PayrollID" });
			ApiRows.Insert((B.Employee)ApiRowValues.FromJson(apiRowTable,answer,"getEmployee"));
			List<string> listNames=GetNames(TakeWrites().Single());
			CollectionAssert.DoesNotContain(listNames,"PayrollID");
			CollectionAssert.Contains(listNames,"EmailPersonal");
		}
		#endregion Every table of the row adapter

		///<summary>A preference comes with its name and without its value: read, it says that the value is not known, a save of the row as it came or with another change sends no empty value, and one that
		///was typed goes. A preference whose value is empty is another thing: that value is known.</summary>
		[TestMethod]
		public void APreferenceWithoutItsValue_SaysSo_AndIsNotSavedAsEmpty() {
			ApiOperation MakeOperation(string operationId,string method,bool requiresIfMatch) => new ApiOperation(operationId,method,"/preferences/{PrefNum}","0.1",needsToken:true,takesIdempotencyKey:false,
				requiresIfMatch:requiresIfMatch,permission:"",typeRequest:method=="PUT" ? typeof(JsonObject) : null,typeResponse:typeof(JsonObject));
			ApiRowTable apiRowTable=new ApiRowTable(typeof(B.Pref),"preference","/preferences","PrefNum",new[] {
				new ApiRowColumn("PrefNum",ApiRowKind.Key,ApiRowUse.None),new ApiRowColumn("PrefName",ApiRowKind.Text,ApiRowUse.None),
				new ApiRowColumn("ValueString",ApiRowKind.Text,ApiRowUse.Update),new ApiRowColumn("Comments",ApiRowKind.Text,ApiRowUse.Update) },
				get:MakeOperation("getPreference","GET",false),update:MakeOperation("updatePreference","PUT",true));
			_server.Rows=new FakeRowsApi(apiRowTable);
			long key=Fake.Add(apiRowTable,new JsonObject { ["PrefName"]="ExampleSetting",["ValueString"]="Synthetic 1" });
			Fake.ColumnsLeftOut=new HashSet<string> { "ValueString" };
			ApiSession apiSession=ApiRows.FuncGetSessionOverride!();
			B.Pref pref=new ApiRowReader<B.Pref>(apiRowTable,() => apiSession).Get(key)!;
			ApiRowField apiRowFieldValue=apiRowTable.Fields.First(x => x.Column.Name=="ValueString");
			Assert.AreEqual("ExampleSetting",pref.PrefName);
			Assert.IsTrue(ApiLeftOut.IsNotKnown(apiRowFieldValue,pref));
			Assert.IsTrue(ApiLeftOut.IsNotKnown(apiRowFieldValue,pref.Copy()));
			ApiRowAdapter<B.Pref> apiRowAdapter=new ApiRowAdapter<B.Pref>(apiRowTable,() => apiSession);
			Assert.IsFalse(apiRowAdapter.Update(pref.Copy()));
			B.Pref prefNew=pref.Copy();
			prefNew.Comments="Changed";
			Assert.IsTrue(apiRowAdapter.Update(prefNew,pref));
			Assert.AreEqual("{\"Comments\":\"Changed\"}",TakeWrites().Single());
			Assert.AreEqual("Synthetic 1",(string?)Fake.Get(apiRowTable,key)!["ValueString"]);
			prefNew=pref.Copy();
			prefNew.Comments="Changed";
			prefNew.ValueString="Synthetic 2";
			Assert.IsTrue(apiRowAdapter.Update(prefNew));
			Assert.AreEqual("{\"ValueString\":\"Synthetic 2\"}",TakeWrites().Single());
			Fake.ColumnsLeftOut=new HashSet<string>();
			Fake.ChangeElsewhere(apiRowTable,key,"ValueString","");
			Assert.IsFalse(ApiLeftOut.IsNotKnown(apiRowFieldValue,new ApiRowReader<B.Pref>(apiRowTable,() => apiSession).Get(key)!));
		}

		#region A patient
		[TestMethod]
		public void APatientWithoutABirthDate_SaysSo_AndATypedOneIsAChange() {
			ApiRowTable apiRowTable=ApiRowTables.Get<B.Patient>();
			B.Patient patient=PatientSaves.ToPatient(LeaveOut(ApiRowValues.ToJson(apiRowTable,ApiRowTableTests.MakeFull(apiRowTable,1)),new[] { "Birthdate" }),"createPatient");
			Assert.IsFalse(patient.IsBirthdateTold);
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => patient.Birthdate,"it is never read as no birth date");
			B.Patient patientNew=patient.Copy();
			Assert.AreEqual(0,PatientCalls.GetChanged(apiRowTable,patientNew,patient).Count);
			patientNew.Birthdate=new DateTime(2015,5,6);
			Assert.AreEqual("Birthdate",PatientCalls.GetChanged(apiRowTable,patientNew,patient).Single().Column.Name);
		}
		#endregion A patient
	}
}
