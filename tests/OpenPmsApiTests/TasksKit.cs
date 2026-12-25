// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 11): what the tests of tasks, commlogs, alerts and staff messages share: a session to the fake API with the area
// routed, a signed-in user with the permissions the windows ask for, and stored rows with their ETags. No database exists in this suite, so a routed writer that touches
// one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class TasksKit:IDisposable {
		public const long UserNumMe=7;
		private readonly ApiTransport _transport;
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		private readonly B.Userod? _userodWas=B.Security.CurUser;
		private readonly bool _isUnitTestWas=CodeBase.ODBuild.IsUnitTest;
		public FakeApiServer Server { get; }
		public FakeSetupListsApi Api { get; }=new FakeSetupListsApi();
		public List<string> ListLog { get; }=new List<string>();
		///<summary>The texts of the refusals shown.</summary>
		public List<string> ListShown { get; }=new List<string>();
		public string FolderKept { get; }=Path.Combine(Path.GetTempPath(),"opms-commlogs-kept-"+Guid.NewGuid().ToString("N"));

		public TasksKit() {
			Server=ApiTestKit.StartServer();
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,UserNumMe,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.TasksCommlog;
			SetupListsL.ActionShowOverride=ListShown.Add;
			B.CommlogsKept.FolderOverride=FolderKept;
			//api-ledger.md, section 9, number 80: patient 5 has a plan, and a stored task is about patient 5.
			B.TypedNotes.FuncGetNumbersOverride=(patNum,isFamily) => patNum==5 ? new List<string> { OpenPmsDentalTests.TypedNoteCases.MemberId } : new List<string>();
			B.TypedNotes.FuncGetPatNumOfTaskOverride=taskNum => 5;
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic>()));
			B.UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<B.UserGroupAttach> {
				new B.UserGroupAttach { UserGroupAttachNum=1,UserNum=UserNumMe,UserGroupNum=3 } },"UserGroupAttach"));
			B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new[] { B.EnumPermType.CommlogCreate,B.EnumPermType.CommlogEdit,B.EnumPermType.TaskEdit,
				B.EnumPermType.TaskNoteEdit,B.EnumPermType.TaskDelete,B.EnumPermType.TaskListCreate }.Select((x,i) => new B.GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x })
				.ToList(),"GroupPermission"));
			B.Security.CurUser=new B.Userod { UserNum=UserNumMe,UserName="Example" };
			B.Userods.FillCacheFromTable(B.Crud.UserodCrud.ListToTable(new List<B.Userod> { B.Security.CurUser },"Userod"));
			Server.ClearRequests();
		}

		public void Dispose() {
			CodeBase.ODBuild.IsUnitTest=_isUnitTestWas;
			B.Security.CurUser=_userodWas;
			B.CommlogsKept.FolderOverride=null;
			B.TypedNotes.FuncGetNumbersOverride=null;
			B.TypedNotes.FuncGetPatNumOfTaskOverride=null;
			SetupListsL.ActionShowOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_prefsFilled.Dispose();
			_transport.Dispose();
			Server.Dispose();
			if(Directory.Exists(FolderKept)) {
				Directory.Delete(FolderKept,recursive:true);
			}
		}

		public static void FillDefs(params B.Def[] arrayDefs) {
			B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(arrayDefs.ToList(),"Def"));
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		public void AssertRequests(params string[] arrayRequests) {
			List<string> listRequests=TakeRequests();
			CollectionAssert.AreEqual(arrayRequests,listRequests,string.Join(" | ",listRequests));
		}

		///<summary>The body of the last request that had one, of the requests not taken yet.</summary>
		public JsonObject GetBody() {
			return JsonNode.Parse(Server.GetRequests().Last(x => x.Body!="").Body)!.AsObject();
		}

		///<summary>Expected in single quotes.</summary>
		public void AssertBody(string expected) {
			ClinicalKit.AssertJson(expected.Replace('\'','"'),GetBody());
		}

		///<summary>Stores the row as the API has it, under its path, with its own ETag; the plain read of that path answers it.</summary>
		public void Store<T>(T row) where T:B.TableBase {
			Api.Documents[PathOf(row)]=ToJson(row);
		}

		public T Stored<T>(long key) where T:B.TableBase {
			ApiRowTable apiRowTable=TaskTables.Get<T>();
			return (T)ApiRowValues.FromJson(apiRowTable,Api.Documents[apiRowTable.Collection+"/"+key],"test");
		}

		public static string PathOf<T>(T row) where T:B.TableBase {
			ApiRowTable apiRowTable=TaskTables.Get<T>();
			return apiRowTable.Collection+"/"+apiRowTable.FieldKey.GetValue(row);
		}

		public static JsonObject ToJson<T>(T row) where T:B.TableBase {
			return ApiRowValues.ToJson(TaskTables.Get<T>(),row);
		}

		///<summary>The columns of the body put into the row's JSON.</summary>
		public static void Take(JsonObject jsonObjectRow,JsonObject body) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in body.Where(x => jsonObjectRow.ContainsKey(x.Key))) {
				jsonObjectRow[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
		}

		///<summary>Serves an operation on a stored row: the columns sent are stored, what action does beside them, and the row is the answer.</summary>
		public void ServeRow<T>(ApiOperation apiOperation,Action<FakeSetupListsApi.Call,JsonObject>? action=null) where T:B.TableBase {
			string collection=TaskTables.Get<T>().Collection;
			Api.Serve(apiOperation,call => {
				JsonObject jsonObject=Api.Documents[collection+"/"+call.Values[0]].DeepClone().AsObject();
				Take(jsonObject,call.Body);
				action?.Invoke(call,jsonObject);
				Api.Documents[collection+"/"+call.Values[0]]=jsonObject;
				return jsonObject.DeepClone();
			},call => collection+"/"+call.Values[0]);
		}

		///<summary>Serves a create: a row with a new number, as the class makes an empty one, with the columns sent.</summary>
		public void ServeCreate<T>(ApiOperation apiOperation,Action<FakeSetupListsApi.Call,JsonObject>? action=null) where T:B.TableBase,new() {
			ApiRowTable apiRowTable=TaskTables.Get<T>();
			Api.Serve(apiOperation,call => {
				JsonObject jsonObject=ToJson(new T());
				Take(jsonObject,call.Body);
				long key=Api.NextKey();
				jsonObject[apiRowTable.Key]=key;
				action?.Invoke(call,jsonObject);
				Api.Documents[apiRowTable.Collection+"/"+key]=jsonObject;
				return jsonObject.DeepClone();
			});
		}

		public void ServeDelete<T>(ApiOperation apiOperation) where T:B.TableBase {
			string collection=TaskTables.Get<T>().Collection;
			Api.Serve(apiOperation,call => {
				Api.Documents.Remove(collection+"/"+call.Values[0]);
				return null;
			},call => collection+"/"+call.Values[0]);
		}
	}
}
