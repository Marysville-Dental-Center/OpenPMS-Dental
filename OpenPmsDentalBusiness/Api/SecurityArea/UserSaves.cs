// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.4, S2, S4 to S6 and S15): a user copied and unlocked, their badge number, the task inboxes, and the users of providers, through
// the OpenPMS API. Edit User's Save is UserEdit.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	public static class UserSaves {
		public const string CODE_NAME_IN_USE="user_name_in_use";
		///<summary>As UserCopy.Run, for a caller that does not try again.</summary>
		public static Userod? Copy(Userod userod,PasswordContainer passwordContainer,bool isPasswordStrong,string userName,bool isPasswordResetRequired) {
			return new UserCopy(userod,passwordContainer,isPasswordStrong,userName,isPasswordResetRequired).Run();
		}

		///<summary>Forgets the user's failed log on attempts, and nothing else.</summary>
		public static void Unlock(long userNum) {
			SecurityCalls.Save<ApiUserod>(new object(),ApiOperations.UnlockUserod,new JsonObject(),SetupListCalls.Path("UserNum",userNum));
		}

		public static void SetBadgeId(long userNum,string? badgeId) {
			SecurityCalls.Save<ApiUserod>(new object(),ApiOperations.SetUserodBadgeId,new JsonObject {
				[nameof(SetUserodBadgeIdRequest.BadgeId)]=string.IsNullOrWhiteSpace(badgeId) ? null : badgeId },SetupListCalls.Path("UserNum",userNum));
		}

		///<summary>The inboxes that differ between the lists, which have the same users in the same order; nothing when none does. Refused, nothing is stored.</summary>
		public static bool SetInboxes(object saved,List<Userod> listUserods,List<Userod> listUserodsOld) {
			JsonArray jsonArray=new JsonArray();
			for(int i=0;i<listUserods.Count;i++) {
				if(listUserods[i].TaskListInBox!=listUserodsOld[i].TaskListInBox) {
					jsonArray.Add(new JsonObject { [nameof(SetUserodInboxesRequestItemsItem.UserNum)]=listUserods[i].UserNum,
						[nameof(SetUserodInboxesRequestItemsItem.TaskListInBox)]=SetupListCalls.ToKey(listUserods[i].TaskListInBox),
						[nameof(SetUserodInboxesRequestItemsItem.TaskListInBoxOld)]=SetupListCalls.ToKey(listUserodsOld[i].TaskListInBox) });
				}
			}
			if(jsonArray.Count==0) {
				return false;
			}
			SecurityCalls.Save<ApiEmpty>(saved,ApiOperations.SetUserodInboxes,new JsonObject { [nameof(SetUserodInboxesRequest.Items)]=jsonArray });
			return true;
		}
	}

	///<summary>A new user with the groups, clinics, default clinic and alert subscriptions of another. Kept by the window until an answer came: Run again is then the same request, which makes
	///no second user, and the password is the one the user was made with.</summary>
	public sealed class UserCopy {
		private const int _countNamesMax=100;
		private readonly Userod _userod;
		///<summary>Null: none, once people sign in with Windows accounts only.</summary>
		private readonly PasswordContainer? _passwordContainer;
		private readonly bool _isPasswordStrong;
		private readonly string _userName;
		private readonly bool _isPasswordResetRequired;
		///<summary>Which name is tried: "name", "name(2)" and so on.</summary>
		private int _numName=1;

		public UserCopy(Userod userod,PasswordContainer? passwordContainer,bool isPasswordStrong,string userName,bool isPasswordResetRequired) {
			_userod=userod.Copy();
			_passwordContainer=passwordContainer;
			_isPasswordStrong=isPasswordStrong;
			_userName=userName;
			_isPasswordResetRequired=isPasswordResetRequired;
		}

		public bool IsOf(Userod userod) {
			return _userod.UserNum==userod.UserNum;
		}

		///<summary>Makes them, with the name or the next one that is free. Null when none is. Throws ApiException.</summary>
		public Userod? Run() {
			Userod userodCopy=new Userod { PasswordIsStrong=_isPasswordStrong,IsPasswordResetRequired=_isPasswordResetRequired,ClinicIsRestricted=_userod.ClinicIsRestricted,
				ClinicNum=_userod.ClinicNum };
			if(_passwordContainer!=null) {
				userodCopy.SetPassword(_passwordContainer.Value);
			}
			for(;_numName<=_countNamesMax;_numName++) {
				userodCopy.UserName=_numName==1 ? _userName : _userName+"("+_numName+")";
				try {
					userodCopy.UserNum=SecurityCalls.Save<UserodSaved>(this,ApiOperations.CopyUserod,MakeBody(userodCopy.UserName),
						SetupListCalls.Path("UserNum",_userod.UserNum)).Value!.UserNum;
					return userodCopy;
				}
				catch(ApiException ex) when(ex.Code==UserSaves.CODE_NAME_IN_USE) {
					//another computer took it since it was looked up: the next one
				}
			}
			return null;
		}

		private JsonObject MakeBody(string userName) {
			JsonObject jsonObject=new JsonObject { [nameof(CopyUserodRequest.UserName)]=userName };
			if(_passwordContainer!=null) {
				jsonObject[nameof(CopyUserodRequest.PasswordHash)]=_passwordContainer.Value.ToString();
				jsonObject[nameof(CopyUserodRequest.IsStrong)]=_isPasswordStrong;
				jsonObject[nameof(CopyUserodRequest.IsPasswordResetRequired)]=_isPasswordResetRequired;
			}
			return jsonObject;
		}
	}

	///<summary>Users made for providers (Provider Setup, Create Users), each with a start password. Kept by the window until an answer came: the same request sent again answers those it made and
	///makes the rest, and only with the same hashes do the passwords shown belong to the users. Once people sign in with Windows accounts only there are no passwords: then the API refuses a provider whose user it made
	///before the answer was lost, and the rest is sent without them.</summary>
	public sealed class ProviderUsersCreate {
		///<summary>The most providers of one request.</summary>
		private const int _countMax=200;
		private const string CODE_HAS_USER="provider_has_user";
		private readonly bool _isWithoutPasswords=DomainLogin.IsWindowsAccountsOnly;
		private readonly List<long> _listProvNums;
		private readonly List<long> _listUserGroupNums;
		private readonly Dictionary<long,string> _dictPasswords;
		private readonly List<Request> _listRequests=new List<Request>();

		private sealed class Request {
			///<summary>What the Idempotency-Key is kept with.</summary>
			public object Saved=new object();
			public List<long> ListProvNums=new List<long>();
			public JsonObject Body=new JsonObject();
			///<summary>No answer came: some or all can have been made.</summary>
			public bool IsCutOff;
			public bool IsDone;
		}

		public ProviderUsersCreate(List<long> listProvNums,List<long> listUserGroupNums) {
			_listProvNums=listProvNums.ToList();
			_listUserGroupNums=listUserGroupNums.ToList();
			_dictPasswords=_listProvNums.ToDictionary(x => x,x => StartPasswords.Create());
			foreach(long[] arrayProvNums in _listProvNums.Chunk(_countMax)) {
				_listRequests.Add(new Request { ListProvNums=arrayProvNums.ToList(),Body=MakeBody(arrayProvNums) });
			}
		}

		private JsonObject MakeBody(IEnumerable<long> enumerableProvNums) {
			JsonArray jsonArray=new JsonArray();
			foreach(long provNum in enumerableProvNums) {
				JsonObject jsonObject=new JsonObject { [nameof(CreateProviderUsersRequestItemsItem.ProvNum)]=provNum };
				if(!_isWithoutPasswords) {
					jsonObject[nameof(CreateProviderUsersRequestItemsItem.PasswordHash)]=StartPasswords.GetContainer(_dictPasswords[provNum]).ToString();
					jsonObject[nameof(CreateProviderUsersRequestItemsItem.IsStrong)]=true;
				}
				jsonArray.Add(jsonObject);
			}
			return new JsonObject { [nameof(CreateProviderUsersRequest.UserGroupNums)]=new JsonArray(_listUserGroupNums.Select(x => (JsonNode?)x).ToArray()),[nameof(CreateProviderUsersRequest.Items)]=jsonArray };
		}

		public bool IsSame(List<long> listProvNums,List<long> listUserGroupNums) {
			return _listProvNums.SequenceEqual(listProvNums) && new HashSet<long>(_listUserGroupNums).SetEquals(listUserGroupNums);
		}

		///<summary>Makes them. listPasswords gets each user's name and start password as soon as they are made, also when a later request is refused, which throws. Without passwords it gets nothing.</summary>
		public void Run(List<(string userName,string password)> listPasswords) {
			foreach(Request request in _listRequests) {
				if(_isWithoutPasswords) {
					RunWithoutPasswords(request);
					continue;
				}
				ProviderUsersCreated providerUsersCreated=Send(request);
				listPasswords.AddRange(providerUsersCreated.Items.Where(x => _dictPasswords.ContainsKey(x.ProvNum)).Select(x => (x.UserName,_dictPasswords[x.ProvNum])));
			}
		}

		private static ProviderUsersCreated Send(Request request) {
			return SecurityCalls.Save<ProviderUsersCreated>(request.Saved,ApiOperations.CreateProviderUsers,request.Body.DeepClone().AsObject(),isCreating:true).Value!;
		}

		private void RunWithoutPasswords(Request request) {
			while(!request.IsDone && request.ListProvNums.Count>0) {
				try {
					Send(request);
					request.IsDone=true;
				}
				catch(ApiException ex) when(!SecurityCalls.IsRefusedForGood(ex)) {
					request.IsCutOff=true;
					throw;
				}
				catch(ApiException ex) when(request.IsCutOff && ex.Code==CODE_HAS_USER && ex.References.Any(x => x.Kind==RecordKind.Provider && request.ListProvNums.Contains(x.Num))) {
					request.ListProvNums.RemoveAll(x => ex.References.Any(y => y.Kind==RecordKind.Provider && y.Num==x));
					request.Body=MakeBody(request.ListProvNums);
					request.Saved=new object();//another request, with a key of its own
				}
			}
		}
	}
}
