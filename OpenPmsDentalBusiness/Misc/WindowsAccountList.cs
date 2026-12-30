// SIGNIN-1 (docs/specs/windows-accounts-window.md): Security > Windows Accounts, without its window: every user with the Windows account they are linked to, what the domain says of it, when it was
// last used, what somebody should look at, and the saving of one link.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDentalBusiness {
	///<summary>An account of the practice's domain, as the directory has it.</summary>
	public sealed class DirectoryAccount {
		public string AccountName { get; }
		public string DisplayName { get; }
		public DirectoryAccountState State { get; }

		public DirectoryAccount(string accountName,string displayName,DirectoryAccountState directoryAccountState) {
			AccountName=accountName;
			DisplayName=displayName;
			State=directoryAccountState;
		}
	}

	///<summary>A user in the list.</summary>
	public sealed class WindowsAccountRow {
		public Userod Userod { get; }
		///<summary>Of the employee, else of the provider, first name first; "" for neither.</summary>
		public string Name { get; }
		public bool IsAdmin { get; }
		///<summary>"" for a user without a link.</summary>
		public string AccountName { get; }
		public bool IsLinked => AccountName!="";
		///<summary>Null without a link.</summary>
		public DirectoryAccountState? State { get; internal set; }
		public bool IsOfOtherDomain { get; internal set; }
		///<summary>DateTime.MinValue for never.</summary>
		public DateTime DateTimeLastUsed { get; internal set; }
		///<summary>Since when sign-ins have been seen, DateTime.MinValue when nobody says it.</summary>
		public DateTime DateTimeSeenSince { get; internal set; }
		///<summary>Whether an older sign-in may be unknown: then nobody says "never".</summary>
		public bool IsUseNotKnown { get; internal set; }
		///<summary>The other users of the same account.</summary>
		public List<string> ListUserNamesSame { get; }=new List<string>();
		///<summary>The one account with the same name, for a user without a link; null for none.</summary>
		public DirectoryAccount? Proposal { get; internal set; }

		internal WindowsAccountRow(Userod userod,string name,bool isAdmin) {
			Userod=userod;
			Name=name;
			IsAdmin=isAdmin;
			AccountName=DomainLogin.GetAccountName(userod.DomainUser);
		}

		///<summary>Whether somebody has to do something. A user without an account is no reason: some are no person who signs in.</summary>
		public bool IsMarked => IsLinked && (Userod.IsHidden || IsOfOtherDomain || ListUserNamesSame.Count>0
			|| State==DirectoryAccountState.Off || State==DirectoryAccountState.LockedOut || State==DirectoryAccountState.Missing);

		///<summary>As the list has it. A user is no person who signs in, or has none yet.</summary>
		public string GetAccountText() {
			return IsLinked ? AccountName : Lans.g("WindowsAccountList","No account");
		}

		public string GetStateText() {
			if(IsOfOtherDomain) {
				return "";
			}
			switch(State) {
				case DirectoryAccountState.Active:
					return Lans.g("WindowsAccountList","Active");
				case DirectoryAccountState.Off:
					return Lans.g("WindowsAccountList","Switched off");
				case DirectoryAccountState.LockedOut:
					return Lans.g("WindowsAccountList","Locked");
				case DirectoryAccountState.Missing:
					return Lans.g("WindowsAccountList","Not found");
				case DirectoryAccountState.NoAnswer:
					return Lans.g("WindowsAccountList","Not known");
				default:
					return "";
			}
		}

		public string GetLastUsedText() {
			if(DateTimeLastUsed.Year>1880) {
				return DateTimeLastUsed.ToShortDateString()+" "+DateTimeLastUsed.ToShortTimeString();
			}
			if(!IsLinked) {
				return "";
			}
			if(IsUseNotKnown) {
				return Lans.g("WindowsAccountList","Not known");
			}
			return DateTimeSeenSince.Year>1880 ? Lans.g("WindowsAccountList","None since")+" "+DateTimeSeenSince.ToShortDateString() : Lans.g("WindowsAccountList","Never yet");
		}

		///<summary>What there is to look at, the most important first.</summary>
		public string GetLookText() {
			if(!IsLinked) {
				return Proposal==null ? ""
					: Lans.g("WindowsAccountList","Same name in Windows:")+" "+Proposal.AccountName+(Proposal.DisplayName=="" ? "" : " ("+Proposal.DisplayName+")");
			}
			List<string> listTexts=new List<string>();
			if(Userod.IsHidden) {
				listTexts.Add(Lans.g("WindowsAccountList","This user is hidden, but still linked"));
			}
			if(IsOfOtherDomain) {
				listTexts.Add(Lans.g("WindowsAccountList","Linked to an account of another domain"));
			}
			if(ListUserNamesSame.Count>0) {
				listTexts.Add(Lans.g("WindowsAccountList","Also linked to")+" "+string.Join(", ",ListUserNamesSame));
			}
			if(!IsOfOtherDomain && State==DirectoryAccountState.Off) {
				listTexts.Add(Lans.g("WindowsAccountList","Switched off in Windows"));
			}
			else if(!IsOfOtherDomain && State==DirectoryAccountState.LockedOut) {
				listTexts.Add(Lans.g("WindowsAccountList","Locked in Windows"));
			}
			else if(!IsOfOtherDomain && State==DirectoryAccountState.Missing) {
				listTexts.Add(Lans.g("WindowsAccountList","The domain has no such account"));
			}
			return string.Join(". ",listTexts);
		}
	}

	///<summary>What only the domain and the Audit Trail know. Read in the background.</summary>
	public sealed class WindowsAccountFacts {
		///<summary>Null when the domain did not answer.</summary>
		public List<DirectoryAccount>? ListAccounts;
		///<summary>What Windows said when the domain did not answer; else "".</summary>
		public string Problem="";
		///<summary>By UserNum.</summary>
		public Dictionary<long,DateTime> DictLastUsed=new Dictionary<long,DateTime>();
		///<summary>Since when whoever answered has seen sign-ins: nobody can say "never" of the time before. DateTime.MinValue for the Audit Trail, which does not say it.</summary>
		public DateTime DateTimeSeenSince;
		///<summary>Whoever answered doesn't say since when, or the last sign-ins could not be read: of a user who is not in DictLastUsed nothing is known.</summary>
		public bool IsUseNotKnown;
	}

	public static class WindowsAccountList {
		///<summary>Those whose accounts are linked here. Those of the Central Manager are linked there.</summary>
		public static List<Userod> GetUserods() {
			Meth.NoCheckMiddleTierRole();
			List<Userod> listUserods=Userods.GetDeepCopy().FindAll(x => !x.IsFromCentralManager);
			if(ApiRouting.IsReadRouted(ApiArea.Security)) {//READS-SETUP: the list in memory is without the accounts
				Dictionary<long,Userod> dictUserods=Api.Rows.ApiRows.List<Userod>().ToDictionary(x => x.UserNum);
				listUserods.RemoveAll(x => !dictUserods.ContainsKey(x.UserNum));//deleted or made in this very moment
				foreach(Userod userod in listUserods) {
					userod.DomainUser=dictUserods[userod.UserNum].DomainUser;
					userod.SetColumnsKnown(nameof(Userod.DomainUser));
				}
			}
			return listUserods;
		}

		///<summary>Reads the facts. For a background thread. Never throws for a domain that is away.</summary>
		public static WindowsAccountFacts ReadFacts(IDomainDirectory domainDirectory,string ldapPath,List<Userod> listUserods) {
			Meth.NoCheckMiddleTierRole();
			WindowsAccountFacts windowsAccountFacts=new WindowsAccountFacts();
			if(ApiRouting.IsReadRouted(ApiArea.Security) && DomainLogin.IsWindowsAccountsOnly) {//every sign-in is one with the Windows account
				windowsAccountFacts.IsUseNotKnown=true;
				try {
					windowsAccountFacts.DictLastUsed=StaffSignIns.GetLast(listUserods.FindAll(x => DomainLogin.IsLinked(x.DomainUser)).ConvertAll(x => x.UserNum));
				}
				catch(ApiException ex) {//the accounts can be linked all the same
					ApiLog.Write("SIGNIN-1: the last sign-ins could not be read: "+ex.ToLogLine());
				}
			}
			else {
				windowsAccountFacts.DictLastUsed=SecurityLogs.GetLastWindowsSignIns();
			}
			try {
				List<DirectoryAccount> listDirectoryAccounts=domainDirectory.GetAccounts(ldapPath);
				List<string> listNamesLinked=listUserods.ConvertAll(x => DomainLogin.GetAccountName(x.DomainUser)).FindAll(x => x!="");
				windowsAccountFacts.ListAccounts=listDirectoryAccounts.ConvertAll(x => x.State==DirectoryAccountState.NoAnswer && listNamesLinked.Exists(y => IsSame(x.AccountName,y))
					? new DirectoryAccount(x.AccountName,x.DisplayName,WindowsAccountCheck.GetState(domainDirectory,ldapPath,x.AccountName)) : x);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the interfaces of Windows throw many kinds for a server that is away
				windowsAccountFacts.Problem=ex.Message;
			}
			return windowsAccountFacts;
		}

		///<summary>The rows, by user name: every shown user, and a hidden one only with a link. windowsAccountFacts: null while the domain is being asked. domainGuid: the practice's domain.</summary>
		public static List<WindowsAccountRow> Build(List<Userod> listUserods,WindowsAccountFacts? windowsAccountFacts,string domainGuid,Func<Userod,string> funcGetName,Func<Userod,bool> funcIsAdmin) {
			Meth.NoCheckMiddleTierRole();
			List<WindowsAccountRow> listRows=listUserods.FindAll(x => !x.IsHidden || DomainLogin.IsLinked(x.DomainUser)).OrderBy(x => x.UserName,StringComparer.CurrentCultureIgnoreCase)
				.Select(x => new WindowsAccountRow(x,funcGetName(x),funcIsAdmin(x))).ToList();
			List<DirectoryAccount>? listDirectoryAccounts=windowsAccountFacts?.ListAccounts;
			foreach(WindowsAccountRow row in listRows) {
				if(windowsAccountFacts!=null && windowsAccountFacts.DictLastUsed.TryGetValue(row.Userod.UserNum,out DateTime dateTime)) {
					row.DateTimeLastUsed=dateTime;
				}
				row.DateTimeSeenSince=windowsAccountFacts?.DateTimeSeenSince??DateTime.MinValue;
				row.IsUseNotKnown=windowsAccountFacts?.IsUseNotKnown??false;
				if(!row.IsLinked) {
					continue;
				}
				row.IsOfOtherDomain=domainGuid!="" && !IsSame(row.Userod.DomainUser,DomainLogin.BuildDomainUser(domainGuid,row.AccountName));
				row.ListUserNamesSame.AddRange(listRows.FindAll(x => x!=row && IsSame(x.Userod.DomainUser,row.Userod.DomainUser)).ConvertAll(x => x.Userod.UserName));
				if(windowsAccountFacts!=null) {
					row.State=listDirectoryAccounts==null ? DirectoryAccountState.NoAnswer
						: listDirectoryAccounts.Find(x => IsSame(x.AccountName,row.AccountName))?.State??DirectoryAccountState.Missing;
				}
			}
			if(listDirectoryAccounts!=null) {
				SetProposals(listRows,listDirectoryAccounts);
			}
			return listRows;
		}

		///<summary>Only where one active account that nobody has and one user fit each other and nobody else.</summary>
		private static void SetProposals(List<WindowsAccountRow> listRows,List<DirectoryAccount> listDirectoryAccounts) {
			List<DirectoryAccount> listFree=listDirectoryAccounts.FindAll(x => x.State==DirectoryAccountState.Active && !listRows.Exists(y => IsSame(y.AccountName,x.AccountName)));
			List<WindowsAccountRow> listRowsUnlinked=listRows.FindAll(x => !x.IsLinked);
			//The account's own name first: two people can have one display name, and "admin" may also be somebody's.
			foreach(Func<WindowsAccountRow,DirectoryAccount,bool> funcFits in new Func<WindowsAccountRow,DirectoryAccount,bool>[] { (x,y) => IsSame(x.Userod.UserName,y.AccountName),
				(x,y) => y.DisplayName!="" && (IsSame(x.Userod.UserName,y.DisplayName) || IsSame(x.Name,y.DisplayName)) })
			{
				List<(WindowsAccountRow row,DirectoryAccount account)> listPairs=listRowsUnlinked.FindAll(x => x.Proposal==null)
					.SelectMany(x => listFree.FindAll(y => !listRowsUnlinked.Exists(z => z.Proposal==y) && funcFits(x,y)).Select(y => (x,y))).ToList();
				foreach((WindowsAccountRow row,DirectoryAccount account) in listPairs) {
					if(listPairs.Count(x => x.row==row)==1 && listPairs.Count(x => x.account==account)==1) {
						row.Proposal=account;
					}
				}
			}
		}

		///<summary>The administrators who get in with Windows accounts only: shown, and linked to an account of the domain that Build was given. One that Windows is known not to let in does not count.</summary>
		private static List<WindowsAccountRow> GetAdminsWhoGetIn(List<WindowsAccountRow> listRows) {
			return listRows.FindAll(x => x.IsAdmin && x.IsLinked && !x.Userod.IsHidden && !x.IsOfOtherDomain && x.State!=DirectoryAccountState.Off && x.State!=DirectoryAccountState.Missing);
		}

		///<summary>Whether nobody but this user could let people in any more. False while passwords of the program sign in too.</summary>
		public static bool IsLastAdmin(List<WindowsAccountRow> listRows,long userNum) {
			Meth.NoCheckMiddleTierRole();
			if(!DomainLogin.IsWindowsAccountsOnly) {
				return false;
			}
			List<WindowsAccountRow> listAdmins=GetAdminsWhoGetIn(listRows);
			return listAdmins.Count==1 && listAdmins[0].Userod.UserNum==userNum;
		}

		///<summary>IsLastAdmin with the users as they are stored now. Throws ApiException.</summary>
		public static bool IsLastAdminNow(long userNum) {
			Meth.NoCheckMiddleTierRole();
			return DomainLogin.IsWindowsAccountsOnly && IsLastAdmin(Build(GetUserods(),null,DomainGuid.Get(),x => "",UserRules.IsAdmin),userNum);
		}

		///<summary>Whether no administrator who gets in would be left if this group lost Security Admin, while there is one now. Throws ApiException.</summary>
		public static bool IsGroupOfLastAdmins(long userGroupNum) {
			Meth.NoCheckMiddleTierRole();
			if(!DomainLogin.IsWindowsAccountsOnly) {
				return false;
			}
			List<Userod> listUserods=GetUserods();
			string domainGuid=DomainGuid.Get();
			return GetAdminsWhoGetIn(Build(listUserods,null,domainGuid,x => "",UserRules.IsAdmin)).Count>0
				&& GetAdminsWhoGetIn(Build(listUserods,null,domainGuid,x => "",x => x.GetGroups().Exists(y => y.UserGroupNum!=userGroupNum
					&& GroupPermissions.HasPermission(y.UserGroupNum,EnumPermType.SecurityAdmin,0)))).Count==0;
		}

		///<summary>Whether an administrator is linked to an account of this domain. Throws ApiException.</summary>
		public static bool HasAdminOfDomain(string domainGuid) {
			Meth.NoCheckMiddleTierRole();
			return GetAdminsWhoGetIn(Build(GetUserods(),null,domainGuid,x => "",UserRules.IsAdmin)).Count>0;
		}

		///<summary>The other users of an account of the practice's domain, for the question before one gets another user.</summary>
		public static List<string> GetUserNamesOf(List<WindowsAccountRow> listRows,WindowsAccountRow windowsAccountRow,string accountName) {
			Meth.NoCheckMiddleTierRole();
			return listRows.FindAll(x => x.Userod.UserNum!=windowsAccountRow.Userod.UserNum && !x.IsOfOtherDomain && IsSame(x.AccountName,accountName)).ConvertAll(x => x.Userod.UserName);
		}

		///<summary>The line above the list. windowsAccountFacts: null while the domain is being asked.</summary>
		public static string GetSummary(List<WindowsAccountRow> listRows,WindowsAccountFacts? windowsAccountFacts) {
			Meth.NoCheckMiddleTierRole();
			List<WindowsAccountRow> listShown=listRows.FindAll(x => !x.Userod.IsHidden);
			string text=string.Format(CultureInfo.CurrentCulture,Lans.g("WindowsAccountList","{0} of {1} users are linked to a Windows account."),listShown.Count(x => x.IsLinked),listShown.Count)+" ";
			if(windowsAccountFacts==null) {
				return text+Lans.g("WindowsAccountList","Asking the domain...");
			}
			if(windowsAccountFacts.ListAccounts==null) {
				return text+Lans.g("WindowsAccountList","The domain could not be asked:")+" "+windowsAccountFacts.Problem;
			}
			int count=listShown.Count(x => x.IsAdmin && !x.IsOfOtherDomain && x.State==DirectoryAccountState.Active && x.DateTimeLastUsed.Year>1880);
			text+=Lans.g("WindowsAccountList","Administrators with an active account who have signed in with it:")+" "+count.ToString(CultureInfo.CurrentCulture)+".";
			return count>1 ? text : text+" "+Lans.g("WindowsAccountList","Two are recommended: with one alone, nobody else can let people in.");
		}

		///<summary>Links the user to the account, or to none with "". Read again before, and only the link is saved. Throws ApplicationException, with a text for the user, when it was changed
		///meanwhile or is refused, and ApiException. saved: the window, by which a save that got no answer is sent again. Returns the user as they are now.</summary>
		public static Userod Save(object saved,Userod userodShown,string accountName) {
			Meth.NoCheckMiddleTierRole();
			//READS-SETUP: through the OpenPMS API the save itself compares with the user as they are now (UserEdit)
			Userod? userodOld=ApiLists.IsOn() && SecurityCalls.IsOnForPasswords() ? userodShown : Userods.GetUserNoCache(userodShown.UserNum);
			if(userodOld==null || (userodOld.DomainUser??"")!=(userodShown.DomainUser??"")) {
				throw new ApplicationException(Lans.g("WindowsAccountList","Somebody else has changed the Windows account of this user in the meantime:")+" "+userodShown.UserName);
			}
			string domainGuid=DomainGuid.Get();
			if(accountName!="" && domainGuid=="") {
				throw new ApplicationException(Lans.g("WindowsAccountList","The domain is not known yet. Save its path in Global Security Settings again."));
			}
			Userod userod=userodOld.Copy();
			userod.DomainUser=DomainLogin.BuildDomainUser(domainGuid,accountName);
			if(SecurityCalls.IsOnForPasswords()) {//MA-ROUTE-SECURITY: as Edit User; nothing but the link differs, so nothing else is sent
				UserEdit.Save(saved,userod,userodOld,new UserEditRows(),new UserEditRows(),null,x => true,new List<string>(),x => false);
				return userod;
			}
			using IDisposable? keptDirect=SecurityCalls.IsOn() ? SecurityCalls.KeepDirect(SecurityDirect.EClinicalWorks) : null;
			Userods.UpdateChanged(userod,userodOld);
			AccessLog.WindowsAccountChanged(userod.UserNum,userod.DomainUser,userodOld.DomainUser);
			return userod;
		}

		private static bool IsSame(string? text1,string? text2) {
			return !string.IsNullOrWhiteSpace(text1) && string.Equals(text1.Trim(),text2?.Trim(),StringComparison.OrdinalIgnoreCase);
		}
	}
}
