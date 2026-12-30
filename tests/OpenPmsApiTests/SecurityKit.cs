// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, section 11): what the tests of users, user groups, permissions and own settings share: a session to the fake API with the area
// routed, a signed-in user, and made-up users and groups. No database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class SecurityKit:IDisposable {
		///<summary>The signed-in user, and the group they are in.</summary>
		public const long UserNumMe=7;
		public const long GroupMine=3;
		public const string PathWhole="/userods/20/Whole";
		public const string PathGrants="/grouppermissions";
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		private readonly B.Userod? _userodWas=B.Security.CurUser;
		///<summary>What SetPref changed, as it was before: put back at the end.</summary>
		private static readonly List<(B.PrefName prefName,string value)> _listPrefsWere=new List<(B.PrefName,string)>();
		public ApiTransport Transport { get; }
		public ApiSession Session { get; private set; }
		public FakeApiServer Server { get; }
		public FakeSetupListsApi Api { get; }=new FakeSetupListsApi();
		public List<string> ListLog { get; }=new List<string>();
		///<summary>How long until waiting settings are sent, each time the timer was set.</summary>
		public List<TimeSpan> ListPauses { get; }=new List<TimeSpan>();

		public SecurityKit(bool isRouted=true) {
			Server=ApiTestKit.StartServer();
			Server.SetupLists=Api;
			Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			Session=ApiSession.Open(Transport,TimeProvider.System,UserNumMe,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => Session;
			PasswordSaves.FuncOpenAgainOverride=apiAuthMethod => Session=ApiSession.Open(Transport,TimeProvider.System,UserNumMe,apiAuthMethod,"WORKSTATION-1",null);
			PasswordSaves.ActionRunInBackgroundOverride=action => action();
			UserSettings.ActionScheduleOverride=ListPauses.Add;
			ApiRouting.FuncIsRoutedOverride=x => isRouted && x==ApiArea.Security;
			SetEClinicalWorks(isOn:false);
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic> { new B.Clinic { ClinicNum=1,Abbr="A" },new B.Clinic { ClinicNum=2,Abbr="B" },
				new B.Clinic { ClinicNum=3,Abbr="C",IsHidden=true } }));
			B.UserGroups.FillCacheFromTable(B.Crud.UserGroupCrud.ListToTable(new List<B.UserGroup> { new B.UserGroup { UserGroupNum=GroupMine,Description="Admins" },
				new B.UserGroup { UserGroupNum=4,Description="Front desk" } },"UserGroup"));
			B.UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<B.UserGroupAttach> {
				new B.UserGroupAttach { UserGroupAttachNum=1,UserNum=UserNumMe,UserGroupNum=GroupMine } },"UserGroupAttach"));
			SetGrants(new B.GroupPermission { GroupPermNum=1,UserGroupNum=GroupMine,PermType=B.EnumPermType.SecurityAdmin });
			SetSettings();
			B.Security.CurUser=new B.Userod { UserNum=UserNumMe,UserName="Example" };
			B.Userods.FillCacheFromTable(B.Crud.UserodCrud.ListToTable(new List<B.Userod> { B.Security.CurUser },"Userod"));
			Server.ClearRequests();
		}

		public void Dispose() {
			UserSettings.EndSignIn();
			B.Security.CurUser=_userodWas;
			PasswordSaves.FuncOpenAgainOverride=null;
			PasswordSaves.ActionRunInBackgroundOverride=null;
			UserSettings.ActionScheduleOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			B.Programs.ClearCache();
			B.ProgramProperties.ClearCache();
			B.UserOdPrefs.ClearCache();
			foreach((B.PrefName prefName,string value) in Enumerable.Reverse(_listPrefsWere)) {//the list of preferences can be another test's, which goes on with it
				B.Prefs.UpdateValueForKey(new B.Pref { PrefName=prefName.ToString(),ValueString=value });
			}
			_listPrefsWere.Clear();
			_prefsFilled.Dispose();
			Transport.Dispose();
			Server.Dispose();
		}

		public static void SetEClinicalWorks(bool isOn) {
			B.Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(new List<B.Program> { new B.Program { ProgramNum=60,ProgName=nameof(B.ProgramName.eClinicalWorks),Enabled=isOn } },
				"Program"));
			B.ProgramProperties.FillCacheFromTable(B.Crud.ProgramPropertyCrud.ListToTable(new List<B.ProgramProperty> {
				new B.ProgramProperty { ProgramPropertyNum=1,ProgramNum=60,PropertyDesc="eClinicalWorksMode",PropertyValue="0" } },"ProgramProperty"));
		}

		public static void SetGrants(params B.GroupPermission[] arrayGroupPermissions) {
			B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(arrayGroupPermissions.ToList(),"GroupPermission"));
		}

		public static void SetSettings(params B.UserOdPref[] arrayUserOdPrefs) {
			B.UserOdPrefs.FillCacheFromTable(B.Crud.UserOdPrefCrud.ListToTable(arrayUserOdPrefs.ToList(),"UserOdPref"));
		}

		///<summary>Sets a preference for as long as the kit is used.</summary>
		public static void SetPref(B.PrefName prefName,string value) {
			_listPrefsWere.Add((prefName,B.PrefC.GetRawFilled(prefName.ToString(),"")));
			B.Prefs.UpdateValueForKey(new B.Pref { PrefName=prefName.ToString(),ValueString=value });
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

		public string GetLog() {
			lock(ListLog) {
				return string.Join("\n",ListLog);
			}
		}

		///<summary>User 20 as the API has them.</summary>
		public JsonObject StoreUser(string whole) {
			JsonObject jsonObject=JsonNode.Parse(whole.Replace('\'','"'))!.AsObject();
			Api.Documents[PathWhole]=jsonObject;
			return jsonObject;
		}

		///<summary>Serves saveUserod: a new user is number 21.</summary>
		public void ServeSave(params long[] arrayKeptClinicNums) {
			Api.Serve(ApiOperations.SaveUserod,call => new JsonObject { ["UserNum"]=call.Body["UserNum"]?.DeepClone()??21,
				["KeptClinicNums"]=new JsonArray(arrayKeptClinicNums.Select(x => (JsonNode?)x).ToArray()) },call => call.Body["UserNum"]==null ? "" : PathWhole);
		}

		///<summary>The grants of a group, "PermType" or "PermType:FKey", as listGroupPermissions answers them; setUserGroupPermissions answers with those funcAnswer gives.</summary>
		public void ServeGrants(long userGroupNum,string[] arrayGrants,Func<JsonObject,string[]>? funcAnswer=null) {
			Api.Documents[PathGrants]=MakeGrants(userGroupNum,arrayGrants,isPage:true);
			Api.Serve(ApiOperations.SetUserGroupPermissions,call => {
				string[] arrayNow=funcAnswer!(call.Body);
				Api.Documents[PathGrants]=MakeGrants(userGroupNum,arrayNow,isPage:true);
				return MakeGrants(userGroupNum,arrayNow,isPage:false);
			},call => PathGrants);
		}

		private static JsonObject MakeGrants(long userGroupNum,string[] arrayGrants,bool isPage) {
			JsonArray jsonArray=new JsonArray();
			for(int i=0;i<arrayGrants.Length;i++) {
				string[] arrayParts=arrayGrants[i].Split(':');
				jsonArray.Add(new JsonObject { ["GroupPermKey"]="grouppermission-"+(100+i),["NewerDate"]=null,["NewerDays"]=0,["UserGroupNum"]=userGroupNum,["PermType"]=arrayParts[0],
					["FKey"]=arrayParts.Length>1 ? long.Parse(arrayParts[1]) : 0 });
			}
			JsonObject jsonObject=new JsonObject { ["Items"]=jsonArray };
			if(isPage) {
				jsonObject["Next"]=null;
				jsonObject["ServerDateTime"]="2026-12-25T10:00:00Z";
			}
			return jsonObject;
		}
	}
}
