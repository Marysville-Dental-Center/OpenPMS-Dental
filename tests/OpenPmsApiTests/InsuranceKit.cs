// MA-ROUTE-INS (docs/specs/api-insurance-setup.md): what the tests of insurance setup share: the fake API with the area's tables, routed, and a made-up user who has every
// permission the area asks for. In memory, fictional patients and carriers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class InsuranceKit:IDisposable {
		private readonly ApiTransport _transport;
		private readonly Userod? _userodWas=Security.CurUser;
		private readonly TimeSpan _intervalWas=InsuranceRuns.Interval;
		public FakeApiServer Server { get; }
		public FakeRowsApi Rows { get; }
		public FakeSetupListsApi Lists { get; }
		public List<string> ListLog { get; }=new List<string>();

		public InsuranceKit() {
			Server=ApiTestKit.StartServer();
			Rows=new FakeRowsApi(InsuranceOperations.Tables.Where(x => x.Create!=null || x.Update!=null || x.Delete!=null).ToArray());
			Lists=new FakeSetupListsApi();
			Server.Rows=Rows;
			Server.SetupLists=Lists;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.InsuranceSetup;
			UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<UserGroupAttach> {
				new UserGroupAttach { UserGroupAttachNum=1,UserNum=77,UserGroupNum=3 } },"UserGroupAttach"));
			GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new[] { EnumPermType.Setup,EnumPermType.FeeSchedEdit,EnumPermType.CarrierEdit,EnumPermType.CarrierCreate,
				EnumPermType.InsPlanEdit,EnumPermType.InsPlanMerge,EnumPermType.InsPlanChangeSubsc,EnumPermType.InsCarrierCombine,EnumPermType.InsuranceVerification,EnumPermType.EFormImport,
				EnumPermType.SecurityAdmin,EnumPermType.PatientEdit }
				.Select((x,i) => new GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));
			Security.CurUser=new Userod { UserNum=77,UserName="Synthetic" };
			InsuranceRuns.Interval=TimeSpan.FromMilliseconds(1);
			InsuranceCalls.IsCheckFirstSkipped=true;
			Server.ClearRequests();
		}

		public void Dispose() {
			InsuranceRuns.Interval=_intervalWas;
			InsuranceCalls.IsCheckFirstSkipped=false;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			Security.CurUser=_userodWas;
			_transport.Dispose();
			Server.Dispose();
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		public void AssertRequests(params string[] arrayRequests) {
			CollectionAssert.AreEqual(arrayRequests,TakeRequests());
		}

		///<summary>The body of the last request that had one, as it went.</summary>
		public string GetBody() {
			return Server.GetRequests().Last(x => x.Body!="").Body;
		}

		///<summary>An operation that answers what it is given, with the bodies it got.</summary>
		public List<JsonObject> Serve(ApiOperation apiOperation,string? answer=null) {
			List<JsonObject> listBodies=new List<JsonObject>();
			Lists.Serve(apiOperation,call => {
				listBodies.Add((JsonObject)call.Body.DeepClone());
				return answer==null ? null : JsonNode.Parse(answer);
			});
			return listBodies;
		}

		///<summary>Adds a stored row and returns it as the program reads it.</summary>
		public T Add<T>(T row) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			long key=Rows.Add(apiRowTable,ToJson(row));
			return Filled((T)ApiRowValues.FromJson(apiRowTable,Rows.Get(apiRowTable,key)!,"test"));
		}

		public JsonObject? Get<T>(long key) where T:TableBase {
			return Rows.Get(ApiRowTables.Get<T>(),key);
		}

		///<summary>What a window says goes there instead of into a box, for a suite that does not have SetupListsL itself; null puts the box back.</summary>
		public static void ShowTo(Action<string>? action) {
			OpenPmsDental.SetupListsL.ActionShowOverride=action;
			OpenPmsDental.InsuranceL.ActionShowOverride=action;
		}

		///<summary>A row as the database gives one: no text is null.</summary>
		public static T Filled<T>(T row) where T:TableBase {
			foreach(System.Reflection.FieldInfo fieldInfo in typeof(T).GetFields().Where(x => x.FieldType==typeof(string) && x.GetValue(row)==null)) {
				fieldInfo.SetValue(row,"");
			}
			return row;
		}

		public static JsonObject ToJson<T>(T row) where T:TableBase {
			return ApiRowValues.ToJson(ApiRowTables.Get<T>(),Filled(row));
		}

		///<summary>409 question, as the service asks it.</summary>
		public static FakeSetupListsApi.Refusal Question(string code,string text) {
			return new FakeSetupListsApi.Refusal(409,"question","A question to answer before going on",x => {
				x["question"]=new JsonObject { ["code"]=code,["text"]=text,["choices"]=new JsonArray(new JsonObject { ["value"]="Yes",["label"]="Yes" },
					new JsonObject { ["value"]="No",["label"]="No" }) };
			});
		}

		///<summary>A refusal with the program's words as its detail.</summary>
		public static FakeSetupListsApi.Refusal Refused(int status,string code,string words) {
			return new FakeSetupListsApi.Refusal(status,code,"Refused",x => x["detail"]=words);
		}

		///<summary>Of the records picked one is gone: the one that stays when field is empty, one that goes otherwise.</summary>
		public static FakeSetupListsApi.Refusal NotThere(string field="") {
			return field=="" ? new FakeSetupListsApi.Refusal(404,"not_found","Not found") : new FakeSetupListsApi.Refusal(422,"validation_failed","The request is not valid",
				x => x["errors"]=new JsonArray(new JsonObject { ["field"]=field,["code"]="not_found",["message"]="not there: 7" }));
		}

		public static void AssertGone(string records,Exception? ex) {
			Assert.IsNotNull(ex);
			Assert.AreEqual("Somebody else has just combined or deleted one of these "+records+". Nothing was changed. Choose them from the list again.",InsuranceCalls.GetUserText(ex));
		}

		///<summary>What staff read of the refusal: its title, then the program's words.</summary>
		public static void AssertSays(string words,Exception? ex) {
			Assert.IsNotNull(ex);
			Assert.AreEqual("Refused\r\n"+words,InsuranceCalls.GetUserText(ex));
		}

		///<summary>An object's members that are set, in the order of their names.</summary>
		public static string Sorted(string json) {
			return Sorted(JsonNode.Parse(json)!.AsObject());
		}

		public static string Sorted(JsonObject jsonObject) {
			return new JsonObject(jsonObject.Where(x => x.Value!=null).OrderBy(x => x.Key,StringComparer.Ordinal)
				.Select(x => new KeyValuePair<string,JsonNode?>(x.Key,x.Value!.DeepClone()))).ToJsonString();
		}

		///<summary>The program's own code runs: there is no database in this suite, so it fails on that.</summary>
		public static void AssertTouchesTheDatabase(Action action,string what="") {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is ApiException) && !(ex is AssertFailedException)) {
				return;
			}
			Assert.Fail("The direct code did not run. "+what);
		}
	}
}
