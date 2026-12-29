// RD-9 (docs/port-notes/READS-RD9.md, section 2): who somebody is before they are signed in, asked of the OpenPMS API with this computer's certificate alone (getSignInScreen, getAuthDirectory,
// findAuthDirectoryUsers, recordAuthDirectoryAttempt). Used once this build reads through the API and people sign in with Windows accounts only (SignInSource.Get); both are off.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The users it gives have a number, a name and their link, and nothing else: the whole row comes with the session. What the service says is kept in memory only: the names until the
	///next window opens, whose account it is not at all. Any thread. Every method throws ApiException when the service does not answer or refuses (GetText).</summary>
	public sealed class SignInFromApi:ISignInSource {
		public const string CODE_RATE_LIMITED="rate_limited";
		public const string CODE_NAMES_NOT_SHOWN="names_not_shown";
		public const string CODE_SIGN_IN_OFF="directory_sign_in_off";
		private readonly Func<ApiTransport> _funcGetTransport;
		private readonly object _lock=new object();
		private AuthSignInScreen? _screen;
		private string _eTagScreen="";
		private DomainLoginSettings? _domainLoginSettings;
		///<summary>Who the last answers called locked. Only what the service says counts, and it says it anew with each question.</summary>
		private readonly HashSet<long> _hashSetLockedOut=new HashSet<long>();

		public SignInFromApi(Func<ApiTransport> funcGetTransport) {
			_funcGetTransport=funcGetTransport;
		}

		///<summary>What to tell somebody when the service refuses a question or does not answer. Too many tries: how long to wait, and the way that always works.</summary>
		public static string GetText(ApiException apiException) {
			switch(apiException.Code) {
				case CODE_RATE_LIMITED:
					int seconds=Math.Max(1,apiException.RetryAfterSeconds??60);
					return string.Format(CultureInfo.CurrentCulture,Lans.g("FormLogOn","There were too many tries. Wait {0} seconds, or type your Windows account and its password: that works now."),seconds);
				case CODE_NAMES_NOT_SHOWN:
					return Lans.g("FormLogOn","Names are not picked from a list any more in this practice. Type your Windows account.");
				case CODE_SIGN_IN_OFF:
					return Lans.g("DomainLogin","Domain login is not turned on.");
				default:
					return apiException.Message;
			}
		}

		#region The window
		public void Open() {
			ApiCall apiCall=new ApiCall(ApiOperations.GetSignInScreen);
			lock(_lock) {
				_domainLoginSettings=null;
				if(_screen!=null && _eTagScreen!="") {
					apiCall.IfNoneMatch=_eTagScreen;
				}
			}
			ApiResponse<AuthSignInScreen> apiResponse=_funcGetTransport().Send<AuthSignInScreen>(apiCall);
			if(apiResponse.Value==null) {
				return;//as before
			}
			lock(_lock) {
				_screen=apiResponse.Value;
				_eTagScreen=apiResponse.ETag;
			}
		}

		private AuthSignInScreen GetScreen() {
			lock(_lock) {
				if(_screen!=null) {
					return _screen;
				}
			}
			Open();
			lock(_lock) {
				return _screen!;
			}
		}

		public List<SignInPlugIn> GetPlugIns() {
			return GetScreen().PlugIns.Where(x => !string.IsNullOrEmpty(x.PluginDllName)).Select(x => new SignInPlugIn { ProgramNum=x.ProgramNum,PluginDllName=x.PluginDllName }).ToList();
		}

		public bool IsNameTyped {
			get { return GetScreen().IsNameTyped; }
		}

		public bool IsBadgeAlone {
			get { return GetScreen().IsBadgeAlone; }
		}

		///<summary>The service leaves them out: their Windows account can always be typed.</summary>
		public bool HasUsersOfCentralManager() {
			return false;
		}

		public List<string> GetUserNames(bool isOfCentralManager) {
			return isOfCentralManager ? new List<string>() : GetScreen().Users.Select(x => x.UserName).ToList();
		}

		public string GetUserName(long userNum) {
			return GetScreen().Users.Find(x => x.UserNum==userNum)?.UserName??"";
		}

		public long GetUserNum(string userName) {
			return GetScreen().Users.Find(x => x.UserName==userName)?.UserNum??0;
		}
		#endregion The window

		#region Who it is
		public DomainLoginSettings GetDomainSettings() {
			lock(_lock) {
				if(_domainLoginSettings!=null) {
					return _domainLoginSettings;
				}
			}
			AuthDirectory authDirectory=_funcGetTransport().Send<AuthDirectory>(new ApiCall(ApiOperations.GetAuthDirectory)).Value!;
			DomainLoginSettings domainLoginSettings=new DomainLoginSettings { IsEnabled=authDirectory.Enabled,LdapPath=authDirectory.Path,DomainObjectGuid=authDirectory.DomainObjectGuid };
			lock(_lock) {
				_domainLoginSettings=domainLoginSettings;
			}
			return domainLoginSettings;
		}

		public string TakeDomainGuid(string guidDirectory) {
			return GetDomainSettings().DomainObjectGuid;//while the practice has none stored, nobody is found by an account (IsUsable of getAuthDirectory)
		}

		public List<Userod> GetUsersOfAccount(string domainUser) {
			string account=DomainLogin.GetAccountName(domainUser);
			return account=="" ? new List<Userod>() : ToUserods(Find(new AuthDirectorySearch { Account=account }).Items,account);
		}

		public string GetAccountOfUser(long userNum) {
			return Find(new AuthDirectorySearch { UserNum=userNum }).Account;
		}

		public SignInBadge FindBadge(string badgeNumber) {
			AuthDirectoryUsers authDirectoryUsers=Find(new AuthDirectorySearch { BadgeNumber=badgeNumber });
			switch(authDirectoryUsers.Outcome) {
				case "Found" when authDirectoryUsers.Items.Count==1:
					return new SignInBadge { Outcome=SignInBadgeOutcome.Found,Userod=ToUserods(authDirectoryUsers.Items,authDirectoryUsers.Account)[0] };
				case "Several":
					return new SignInBadge { Outcome=SignInBadgeOutcome.Several };
				case "EndOnly":
					return new SignInBadge { Outcome=SignInBadgeOutcome.EndOnly };
				default://a word of a newer service signs nobody in
					return new SignInBadge { Outcome=SignInBadgeOutcome.NotFound };
			}
		}

		private AuthDirectoryUsers Find(AuthDirectorySearch authDirectorySearch) {
			return _funcGetTransport().Send<AuthDirectoryUsers>(new ApiCall(ApiOperations.FindAuthDirectoryUsers) { Body=authDirectorySearch }).Value!;
		}

		///<summary>account "": linked to none, or locked.</summary>
		private List<Userod> ToUserods(List<AuthDirectoryUser> listUsers,string account) {
			string domainUser=account=="" ? "" : DomainLogin.BuildDomainUser(GetDomainSettings().DomainObjectGuid,account);
			lock(_lock) {
				foreach(AuthDirectoryUser authDirectoryUser in listUsers) {
					if(authDirectoryUser.IsLockedOut) {
						_hashSetLockedOut.Add(authDirectoryUser.UserNum);
					}
					else {
						_hashSetLockedOut.Remove(authDirectoryUser.UserNum);
					}
				}
			}
			return listUsers.Select(x => new Userod { UserNum=x.UserNum,UserName=x.UserName,DomainUser=domainUser,FailedAttempts=(byte)Math.Min(255,x.FailedAttempts) }).ToList();
		}

		public bool IsLockedOut(Userod userod) {
			lock(_lock) {
				return _hashSetLockedOut.Contains(userod.UserNum);
			}
		}

		///<summary>One attempt for one account, whoever of its users it is recorded on.</summary>
		public List<Userod> RecordAttempt(List<Userod> listUserods,bool isSuccess) {
			if(listUserods.Count==0) {
				return new List<Userod>();
			}
			string account=DomainLogin.GetAccountName(listUserods[0].DomainUser);
			AuthDirectoryAttempt authDirectoryAttempt=_funcGetTransport().Send<AuthDirectoryAttempt>(new ApiCall(ApiOperations.RecordAuthDirectoryAttempt) {
				Body=new RecordAuthDirectoryAttemptRequest { Account=account,Succeeded=isSuccess,UserNums=listUserods.Select(x => x.UserNum).ToList() } }).Value!;
			return ToUserods(authDirectoryAttempt.Items,account);
		}
		#endregion Who it is
	}
}
