using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness;
using System.Windows.Forms;
using CodeBase;
using System.Threading;
using OpenPmsDental.UI;


namespace CentralManager {
	public static class CentralSyncHelper {
		//Each field represents one thing needed to sync settings to remote databases.
		private static List<Userod> _listCEMTUsers;
		private static string _securityLockDate;
		private static int _securityLockDays;
		private static bool _securityLockAdmin;
		private static bool _securityCentralLock;
		private static string _syncCode;
		private static List<DisplayReport> _listDisplayReports;
		///<summary>Whether this tool's Edit User has the domain user, which is then pushed; else it is the practice's own.</summary>
		private static bool _isDomainUserSet;

		///<summary>Why a remote database is not synced (FORK-ROWS, docs/specs/fork-rows.md, section 2.3), or "" when it is at this database's fork
		///schema level. ProgramVersion is the same sentinel on every adopted database, so it cannot tell two releases apart; the level can. A
		///database at another level may keep the program's grants in another table than this release does, so it is updated first.</summary>
		public static string GetSchemaLevelRefusal(string schemaLevelCentral,string schemaLevelRemote) {
			string levelCentral=(schemaLevelCentral??"").Trim();
			string levelRemote=(schemaLevelRemote??"").Trim();
			if(string.Equals(levelCentral,levelRemote,StringComparison.Ordinal)) {
				return "";
			}
			return "schema level "+(levelRemote=="" ? "none" : levelRemote)+", this database's "+(levelCentral=="" ? "none" : levelCentral)
				+"; update this database first";
		}

		///<summary>Called from the interface to sync all settings.</summary>
		public static string PushBoth(List<CentralConnection> listConns) {
			return PushSecurity(listConns,false,false);
		}

		///<summary>Called from the interface to sync just users, usergroups and permissions.</summary>
		public static string PushUsers(List<CentralConnection> listConns) {
			return PushSecurity(listConns,true,false);
		}

		///<summary>Called from the interface to sync just security lock settings.</summary>
		public static string PushLocks(List<CentralConnection> listConns) {
			return PushSecurity(listConns,false,true);
		}

		///<summary>Gets all of the usergroupattaches from the passed-in list and syncs it with the remote server's CEMT usergroupattaches.</summary>
		private static void SyncUserGroupAttaches(List<CentralUserData> listCentralUserData) {
			//Sync usergroup attaches
			//Get all ListUserGroupAttaches in listCentralUserData and flatten it into one list. 
			List<UserGroupAttach> listUserGroupAttachCEMT = listCentralUserData.SelectMany(x => x.ListUserGroupAttaches).Select(x => x.Copy()).ToList();
			listUserGroupAttachCEMT = UserGroupAttaches.TranslateCEMTToLocal(listUserGroupAttachCEMT);
			List<UserGroupAttach> listUserGroupAttachRemote = UserGroupAttaches.GetForCEMTUsersAndUserGroups();
			UserGroupAttaches.SyncCEMT(listUserGroupAttachCEMT,listUserGroupAttachRemote);
		}

		///<summary>Generic function that launches different thread methods depending on how isSyncUsers and isSyncLocks are set.  Set only one or the other to true.</summary>
		private static string PushSecurity(List<CentralConnection> listConns,bool isUsers,bool isLocks) {
			//Get CEMT users, groups, and associated permissions
			List<string> listSyncErrors=new List<string>();
			_listCEMTUsers=Userods.GetUsersForCEMT();
			_securityLockDate=POut.Date(PrefC.GetDate(PrefName.SecurityLockDate),false);//as the program stores it, whatever this computer's date format
			_securityLockDays=PrefC.GetInt(PrefName.SecurityLockDays);
			_securityLockAdmin=PrefC.GetBool(PrefName.SecurityLockIncludesAdmin);
			_securityCentralLock=PrefC.GetBool(PrefName.CentralManagerSecurityLock);
			_syncCode=PrefC.GetString(PrefName.CentralManagerSyncCode);
			_isDomainUserSet=PrefC.GetBool(PrefName.DomainLoginEnabled);
			_listDisplayReports=DisplayReports.GetAll(true);
			List<CentralUserData> listCentralUserData=new List<CentralUserData>();
			List<UserGroup> listUserGroups = UserGroups.GetCEMTGroups();
			foreach(UserGroup userGroup in listUserGroups) {//for each CEMT user group
				//get all usergroupattaches, userods, and grouppermissions.
				List<UserGroupAttach> listUserGroupAttaches = UserGroupAttaches.GetForUserGroup(userGroup.UserGroupNum); 
				List<Userod> listUserOds = Userods.GetForGroup(userGroup.UserGroupNum);
				List<GroupPermission> listGroupPermissions = GroupPermissions.GetPerms(userGroup.UserGroupNum);
				//then create a new CentralUserData and add it to the list.
				listCentralUserData.Add(new CentralUserData(userGroup,listUserOds,listGroupPermissions,listUserGroupAttaches));
			}
			string failedConns="";
			string nameConflicts="";
			string failedSyncCodes="";
			string otherLevels="";
			string usersInNoGroup="";
			//FORK-ROWS: a database at another fork schema level is not synced (its permission tables may differ from this one's).
			string schemaLevel=ForkVersions.GetMarker(ForkVersions.PREF_FORK_SCHEMA_LEVEL)??"";
			for(int i=0;i<listConns.Count;i++) {
				List<CentralUserData> listCentralDataForThreads=new List<CentralUserData>();
				for(int j=0;j<listCentralUserData.Count;j++) {
					listCentralDataForThreads.Add(listCentralUserData[j].Copy());
				}
				ODThread odThread=null;
				if(isUsers) {
					odThread=new ODThread(ConnectAndSyncUsers,new object[] { listConns[i],listCentralDataForThreads,schemaLevel });
					odThread.AddExceptionHandler((e) => {
						string error=$"Connection '{GetServerNameDisplay((CentralConnection)odThread.Parameters[0])}' failed to sync users:\r\n{e}";
						lock(listSyncErrors) {
							listSyncErrors.Add(error);
						}
					});
				}
				else if(isLocks) {
					odThread=new ODThread(ConnectAndSyncLocks,new object[] { listConns[i],schemaLevel });
					odThread.AddExceptionHandler((e) => {
						string error=$"Connection '{GetServerNameDisplay((CentralConnection)odThread.Parameters[0])}' failed to sync locks:\r\n{e}";
						lock(listSyncErrors) {
							listSyncErrors.Add(error);
						}
					});
				}
				else {
					odThread=new ODThread(ConnectAndSyncAll,new object[] { listConns[i],listCentralDataForThreads,schemaLevel });
					odThread.AddExceptionHandler((e) => {
						string error=$"Connection '{GetServerNameDisplay((CentralConnection)odThread.Parameters[0])}' failed to sync all:\r\n{e}";
						lock(listSyncErrors) {
							listSyncErrors.Add(error);
						}
					});
				}
				odThread.GroupName="Sync";
				odThread.Start(false);
			}
			ODThread.JoinThreadsByGroupName(Timeout.Infinite,"Sync");
			List<ODThread> listComplThreads=ODThread.GetThreadsByGroupName("Sync");
			for(int i=0;i<listComplThreads.Count;i++) {
				if(listComplThreads[i].Tag==null) {
					continue;//Failed due to lacking credentials
				}
				failedConns+=((List<string>)listComplThreads[i].Tag)[0];
				nameConflicts+=((List<string>)listComplThreads[i].Tag)[1];
				failedSyncCodes+=((List<string>)listComplThreads[i].Tag)[2];
				if(((List<string>)listComplThreads[i].Tag).Count>3) {
					otherLevels+=((List<string>)listComplThreads[i].Tag)[3];
				}
				if(((List<string>)listComplThreads[i].Tag).Count>4) {
					usersInNoGroup+=((List<string>)listComplThreads[i].Tag)[4];
				}
				listComplThreads[i].QuitAsync();
			}
			string errorText="";
			if(listSyncErrors.Count > 0) {
				errorText+="Critical Errors:\r\n\r\n"+string.Join("\r\n\r\n",listSyncErrors.Select(x => x.ToString()))+"\r\n\r\n";
			}
			if(failedConns!="") {
				errorText+="Failed Connections:\r\n"+failedConns+"Please try these connections again.\r\n";
			}
			if(nameConflicts!="") {
				errorText+="Name Conflicts:\r\n"+nameConflicts+"Please rename users and try again.\r\n";
			}
			if(failedSyncCodes!="") {
				errorText+="Incorrect Sync Codes:\r\n"+failedSyncCodes+"\r\n";
			}
			if(otherLevels!="") {
				errorText+="Databases at another schema level, not synced:\r\n"+otherLevels+"Update these databases first.\r\n";
			}
			if(usersInNoGroup!="") {
				errorText+="Synced, but these users of the practice were only in a user group that no longer exists, and are now in none:\r\n"+usersInNoGroup
					+"Give them a user group there, in Setup, Users and Security, Security.\r\n";
			}
			if(string.IsNullOrWhiteSpace(errorText)) {
				errorText="Done";
			}
			return errorText;
		}

		public static List<GroupPermission> SyncDisplayReportFKeysCEMT(List<GroupPermission> listGroupPermissions,List<DisplayReport> listDisplayReportsRemote,List<DisplayReport> listDisplayReportsCEMT) {
			List<GroupPermission> listGroupPermReportsCEMT=listGroupPermissions.FindAll(x => x.PermType==EnumPermType.Reports);
			if(listGroupPermReportsCEMT.Any(x => x.FKey==0)) {//Has permission to all reports.
				//Remove all non-zero group permissions of PermType Reports so that a single group permission is synchronized to grant permission to all reports.
				listGroupPermissions.RemoveAll(x => x.PermType==EnumPermType.Reports && x.FKey!=0);
				return listGroupPermissions;
			}
			for(int j=0;j < listGroupPermReportsCEMT.Count;j++) {
				DisplayReport displayReportCEMT=listDisplayReportsCEMT.FirstOrDefault(x => x.DisplayReportNum==listGroupPermReportsCEMT[j].FKey);//Should only be one match.
				//Remove group permissions from the list of CEMT permissions that are linked to an unknown or custom report (non-internal).
				if(displayReportCEMT==null || string.IsNullOrWhiteSpace(displayReportCEMT.InternalName)) {
					//Remove report permissions when we cannot determine the specific display report that it is for.
					listGroupPermissions.Remove(listGroupPermReportsCEMT[j]);
					continue;
				}
				DisplayReport displayReportRemote=listDisplayReportsRemote.Find(x => x.InternalName==displayReportCEMT.InternalName);
				//The remote database doesn't know about this particular internal report (corruption, older version, etc).
				if(displayReportRemote==null) {
					//Remove report permissions when we cannot determine the specific display report that it is for.
					listGroupPermissions.Remove(listGroupPermReportsCEMT[j]);
					continue;
				}
				//Manipulate the shallow copy of the CEMT display report from listGroupPermissions with the FKey from the remote database.
				listGroupPermReportsCEMT[j].FKey=displayReportRemote.DisplayReportNum;
			}
			return listGroupPermissions;
		}

		///<summary>Returns a list of group permissions where all of the non-zero FKey objects have been removed for the permission passed in. Useful when performing an all-or-nothing synchronization because there is no concrete way to cross-reference the remote database and correct the right CEMT FKey value. If there is, there needs to be a special method implemented to do this - see SyncDisplayReportsCEMT().</summary>
		public static List<GroupPermission> RemoveFKeysForPermissions(List<GroupPermission> listGroupPermissions,EnumPermType permission) {
			//This method was invoked because it's not safe to leave FKey specific group permissions around for the permission provided.
			//Only allow group permissions with no FKey set which typically mean that the user group has full access (or no access). AKA all-or-nothing.
			listGroupPermissions.RemoveAll(x => x.PermType==permission && x.FKey!=0);
			return listGroupPermissions;
		}

		///<summary>Returns an updated CentralUserData. Correct and synchronize all necessary CEMT user data FKeys to correspond to their remote database counterparts.</summary>
		public static List<CentralUserData> SyncCentralUserData(List<CentralUserData> listCentralUserData,List<Userod> listRemoteUsers,List<UserGroup> listRemoteCEMTUserGroups,List<DisplayReport> listDisplayReportsRemote) {
			for(int i=0;i<listCentralUserData.Count;i++) {
				CentralUserData centralUserData=listCentralUserData[i];
				#region Synchronize FKey for PermType
				//=====================================================================================================================================
				//This region is where any group permission that utilizes the FKey columns needs to come up with a manual way to synchronize it.
				//=====================================================================================================================================
				//Display Reports will only synchronize permissions that are related to internal reports (have a valid InternalName set).
				//The CEMT database knows that the user wants to grant permissions in a specific way (aka ONLY the ProdInc reports).
				//Figure out what the FKey values for each report are from the remote database values and correct the CEMT values here.
				centralUserData.ListGroupPermissions=SyncDisplayReportFKeysCEMT(centralUserData.ListGroupPermissions,listDisplayReportsRemote,_listDisplayReports);
				//AdjustmentTypeDeny is another permission that utilizes the FKey column.
				//This permission does not have a paradigm that allows the CEMT to know what exactly each FKey from the remote db represents.
				//Therefore, we will only allow the CEMT to grant all or deny all adjustment types (aka ignore group permissions FKey column for values other than 0).
				centralUserData.ListGroupPermissions=RemoveFKeysForPermissions(centralUserData.ListGroupPermissions,EnumPermType.AdjustmentTypeDeny);
				#endregion
				CentralUserods.Sync(centralUserData.ListUsers,ref listRemoteUsers,_isDomainUserSet);
				for(int j=0;j<listRemoteCEMTUserGroups.Count;j++) {
					if(centralUserData.UserGroup.UserGroupNumCEMT==listRemoteCEMTUserGroups[j].UserGroupNumCEMT) {
						for(int k=0;k<centralUserData.ListGroupPermissions.Count;k++) {
							centralUserData.ListGroupPermissions[k].UserGroupNum=listRemoteCEMTUserGroups[j].UserGroupNum;
						}
						//Only for a group found there: until then the grants have the number of this database's group.
						CentralGroupPermissions.Sync(centralUserData.ListGroupPermissions,GroupPermissions.GetPermsNoCache(listRemoteCEMTUserGroups[j].UserGroupNum));
						break;
					}
				}
			}
			//Sync usergroup attaches
			SyncUserGroupAttaches(listCentralUserData);
			return listCentralUserData;
		}

		///<summary>Deletes the groups that this database no longer has, with their memberships. Returns a line naming the practice's own users who are in no group now, or "". No group is made up for
		///them: who gives them rights is the practice.</summary>
		private static string DeleteUserGroups(List<UserGroup> listUserGroups,string serverName) {
			List<long> listUserNums=UserGroupAttaches.GetPracticeUserNumsNoCache(listUserGroups.Select(x => x.UserGroupNum).ToList());
			for(int i=0;i<listUserGroups.Count;i++) {
				UserGroups.DeleteNoCache(listUserGroups[i]);
			}
			List<string> listNames=Userods.GetNamesInNoGroupNoCache(listUserNums);
			return listNames.Count==0 ? "" : serverName+": "+string.Join(", ",listNames)+"\r\n";
		}

		///<summary>Function used by threads to connect to remote databases and sync all settings.</summary>
		private static void ConnectAndSyncAll(ODThread odThread) {
			CentralConnection connection=(CentralConnection)odThread.Parameters[0];
			List<CentralUserData> listCentralUserData=(List<CentralUserData>)odThread.Parameters[1];
			string serverName=GetServerNameDisplay(connection);
			if(!CentralConnectionHelper.SetCentralConnection(connection,false)) {//No updating the cache since we're going to be connecting to multiple remote servers at the same time.
				odThread.Tag=new List<string>() { serverName+"\r\n","","" };
				connection.ConnectionStatus="OFFLINE";
				return;
			}
			string remoteSyncCode=PrefC.GetStringNoCache(PrefName.CentralManagerSyncCode);
			if(remoteSyncCode!=_syncCode) {
				if(remoteSyncCode=="") {
					Prefs.UpdateStringNoCache(PrefName.CentralManagerSyncCode,_syncCode);//Lock in the sync code for the remote server.
				}
				else {
					odThread.Tag=new List<string>() { serverName+"\r\n","",remoteSyncCode };
					return;
				}
			}
			string refusalLevel=GetSchemaLevelRefusal((string)odThread.Parameters[2],ForkVersions.GetMarker(ForkVersions.PREF_FORK_SCHEMA_LEVEL));
			if(refusalLevel!="") {
				odThread.Tag=new List<string>() { "","","",serverName+": "+refusalLevel+"\r\n" };
				return;
			}
			//Push the preferences to the server.
			Prefs.UpdateStringNoCache(PrefName.SecurityLockDate,_securityLockDate);
			Prefs.UpdateIntNoCache(PrefName.SecurityLockDays,_securityLockDays);
			Prefs.UpdateBoolNoCache(PrefName.SecurityLockIncludesAdmin,_securityLockAdmin);
			Prefs.UpdateBoolNoCache(PrefName.CentralManagerSecurityLock,_securityCentralLock);
			Signalods.SetInvalidNoCache(InvalidType.Prefs);
			SecurityLogs.MakeLogEntryNoCache(EnumPermType.SecurityAdmin,0,"Enterprise Management Tool updated security settings");
			//Get remote users, usergroups and associated permissions
			List<Userod> listRemoteUsers=Userods.GetUsersNoCache();
			#region Detect Conflicts
			//User conflicts
			bool nameConflict=false;
			string nameConflicts="";
			for(int i=0;i<_listCEMTUsers.Count;i++) {
				for(int j=0;j<listRemoteUsers.Count;j++) {
					if(string.Equals(listRemoteUsers[j].UserName,_listCEMTUsers[i].UserName,StringComparison.OrdinalIgnoreCase)//as Userods.Validate compares names
						&& listRemoteUsers[j].UserNumCEMT==0)//User doesn't belong to CEMT
					{
						nameConflicts+=listRemoteUsers[j].UserName+" already exists in "+serverName+"\r\n";
						nameConflict=true;
						break;
					}
				}
			}
			if(nameConflict) {
				odThread.Tag=new List<string>() { serverName+"\r\n",nameConflicts,"" };
				return;//Skip on to the next connection.
			}
			#endregion Detect Conflicts
			List<UserGroup> listRemoteCEMTUserGroups=UserGroups.GetCEMTGroupsNoCache();
			List<UserGroup> listCEMTUserGroups=new List<UserGroup>();
			for(int i=0;i<listCentralUserData.Count;i++) {
				listCEMTUserGroups.Add(listCentralUserData[i].UserGroup.Copy());
			}
			//SyncUserGroups returns the list of UserGroups for deletion so it can be used after syncing Users and GroupPermissions.
			List<UserGroup> listRemoteCEMTUserGroupsForDeletion=CentralUserGroups.Sync(listCEMTUserGroups,listRemoteCEMTUserGroups);
			listRemoteCEMTUserGroups=UserGroups.GetCEMTGroupsNoCache();
			//Using a NoCache call to get all display reports (with an internal name set) from the remote database.
			List<DisplayReport> listDisplayReportsRemote=DisplayReports.GetDisplayReportsNoCache();
			SyncCentralUserData(listCentralUserData,listRemoteUsers,listRemoteCEMTUserGroups,listDisplayReportsRemote);
			string usersInNoGroup=DeleteUserGroups(listRemoteCEMTUserGroupsForDeletion,serverName);
			//Alert subscriptions are each practice's own (Edit User, Alert Subs): the sync neither reads nor writes them.
			//Refresh server's cache of userods
			Signalods.SetInvalidNoCache(InvalidType.Security);
			SecurityLogs.MakeLogEntryNoCache(EnumPermType.SecurityAdmin,0,"Enterprise Management Tool synced users.");
			odThread.Tag=new List<string>() { "","","","",usersInNoGroup };//No errors.
		}

		///<summary>Function used by threads to connect to remote databases and sync user settings.</summary>
		private static void ConnectAndSyncUsers(ODThread odThread) {
			CentralConnection connection=(CentralConnection)odThread.Parameters[0];
			List<CentralUserData> listCentralUserData=(List<CentralUserData>)odThread.Parameters[1];
			string serverName=GetServerNameDisplay(connection);
			if(!CentralConnectionHelper.SetCentralConnection(connection,false)) {//No updating the cache since we're going to be connecting to multiple remote servers at the same time.
				odThread.Tag=new List<string>() { serverName+"\r\n","","" };
				connection.ConnectionStatus="OFFLINE";
				return;
			}
			string remoteSyncCode=PrefC.GetStringNoCache(PrefName.CentralManagerSyncCode);
			if(remoteSyncCode!=_syncCode) {
				if(remoteSyncCode=="") {
					Prefs.UpdateStringNoCache(PrefName.CentralManagerSyncCode,_syncCode);//Lock in the sync code for the remote server.
				}
				else {
					odThread.Tag=new List<string>() { serverName+"\r\n","",remoteSyncCode };
					return;
				}
			}
			string refusalLevel=GetSchemaLevelRefusal((string)odThread.Parameters[2],ForkVersions.GetMarker(ForkVersions.PREF_FORK_SCHEMA_LEVEL));
			if(refusalLevel!="") {
				odThread.Tag=new List<string>() { "","","",serverName+": "+refusalLevel+"\r\n" };
				return;
			}
			//Get remote users, usergroups and associated permissions
			List<Userod> listRemoteUsers=Userods.GetUsersNoCache();
			#region Detect Conflicts
			//User conflicts
			bool nameConflict=false;
			string nameConflicts="";
			for(int i=0;i<_listCEMTUsers.Count;i++) {
				for(int j=0;j<listRemoteUsers.Count;j++) {
					if(string.Equals(listRemoteUsers[j].UserName,_listCEMTUsers[i].UserName,StringComparison.OrdinalIgnoreCase)//as Userods.Validate compares names
						&& listRemoteUsers[j].UserNumCEMT==0)//User doesn't belong to CEMT
					{
						nameConflicts+=listRemoteUsers[j].UserName+" already exists in "+serverName+"\r\n";
						nameConflict=true;
						break;
					}
				}
			}
			if(nameConflict) {
				odThread.Tag=new List<string>() { serverName+"\r\n",nameConflicts,"" };
				return;//Skip on to the next connection.
			}
			#endregion Detect Conflicts
			List<UserGroup> listRemoteCEMTUserGroups=UserGroups.GetCEMTGroupsNoCache();
			List<UserGroup> listCEMTUserGroups=new List<UserGroup>();
			for(int i=0;i<listCentralUserData.Count;i++) {
				listCEMTUserGroups.Add(listCentralUserData[i].UserGroup.Copy());
			}
			//SyncUserGroups returns the list of UserGroups for deletion so it can be used after syncing Users and GroupPermissions.
			List<UserGroup> listRemoteCEMTUserGroupsForDeletion=CentralUserGroups.Sync(listCEMTUserGroups,listRemoteCEMTUserGroups);
			listRemoteCEMTUserGroups=UserGroups.GetCEMTGroupsNoCache();
			//Using a NoCache call to get all display reports (with an internal name set) from the remote database.
			List<DisplayReport> listDisplayReportsRemote=DisplayReports.GetDisplayReportsNoCache();
			SyncCentralUserData(listCentralUserData,listRemoteUsers,listRemoteCEMTUserGroups,listDisplayReportsRemote);
			string usersInNoGroup=DeleteUserGroups(listRemoteCEMTUserGroupsForDeletion,serverName);
			//Alert subscriptions are each practice's own (Edit User, Alert Subs): the sync neither reads nor writes them.
			//Refresh server's cache of userods
			Signalods.SetInvalidNoCache(InvalidType.Security);
			SecurityLogs.MakeLogEntryNoCache(EnumPermType.SecurityAdmin,0,"Enterprise Management Tool synced users.");
			odThread.Tag=new List<string>() { "","","","",usersInNoGroup };//No errors.
		}

		///<summary>Function used by threads to connect to remote databases and sync security lock settings.</summary>
		private static void ConnectAndSyncLocks(ODThread odThread) {
			CentralConnection connection=(CentralConnection)odThread.Parameters[0];
			string serverName=GetServerNameDisplay(connection);
			if(!CentralConnectionHelper.SetCentralConnection(connection,false)) {//No updating the cache since we're going to be connecting to multiple remote servers at the same time.				
				odThread.Tag=new List<string>() { serverName+"\r\n","","" };
				connection.ConnectionStatus="OFFLINE";
				return;
			}
			string remoteSyncCode=PrefC.GetStringNoCache(PrefName.CentralManagerSyncCode);
			if(remoteSyncCode!=_syncCode) {
				if(remoteSyncCode=="") {
					Prefs.UpdateStringNoCache(PrefName.CentralManagerSyncCode,_syncCode);//Lock in the sync code for the remote server.
				}
				else {
					odThread.Tag=new List<string>() { serverName+"\r\n","",remoteSyncCode };
					return;
				}
			}
			string refusalLevel=GetSchemaLevelRefusal((string)odThread.Parameters[1],ForkVersions.GetMarker(ForkVersions.PREF_FORK_SCHEMA_LEVEL));
			if(refusalLevel!="") {
				odThread.Tag=new List<string>() { "","","",serverName+": "+refusalLevel+"\r\n" };
				return;
			}
			//Push the preferences to the server.
			Prefs.UpdateStringNoCache(PrefName.SecurityLockDate,_securityLockDate);
			Prefs.UpdateIntNoCache(PrefName.SecurityLockDays,_securityLockDays);
			Prefs.UpdateBoolNoCache(PrefName.SecurityLockIncludesAdmin,_securityLockAdmin);
			Prefs.UpdateBoolNoCache(PrefName.CentralManagerSecurityLock,_securityCentralLock);
			Signalods.SetInvalidNoCache(InvalidType.Prefs);
			SecurityLogs.MakeLogEntryNoCache(EnumPermType.SecurityAdmin,0,"Enterprise Management Tool updated security settings");
			odThread.Tag=new List<string>() { "","","" };//No errors.
		}

		private static string GetServerNameDisplay(CentralConnection connection) {
			if(connection==null) {
				return "";
			}
			if(string.IsNullOrEmpty(connection.ServiceURI)) {
				return connection.ServerName+", "+connection.DatabaseName;
			}
			else {
				return connection.ServiceURI;
			}
		}

		///<summary>Custom data structure for containing a UserGroup and its associated list of GroupPermissions and users.</summary>
		public struct CentralUserData {
			public UserGroup UserGroup;
			public List<Userod> ListUsers;
			public List<GroupPermission> ListGroupPermissions;
			public List<UserGroupAttach> ListUserGroupAttaches;

			public CentralUserData(UserGroup userGroup,List<Userod> listUsers,List<GroupPermission> listGroupPermissions, List<UserGroupAttach> listUserGroupAttaches) {
				UserGroup=userGroup;
				ListUsers=listUsers;
				ListGroupPermissions=listGroupPermissions;
				ListUserGroupAttaches=listUserGroupAttaches;
			}

			public CentralUserData Copy() {
				List<Userod> listUsers=new List<Userod>();
				for(int i=0;i<ListUsers.Count;i++){
					listUsers.Add(ListUsers[i].Copy());
				}
				List<GroupPermission> listGroupPermissions=new List<GroupPermission>();
				for(int i=0;i<ListGroupPermissions.Count;i++){
					listGroupPermissions.Add(ListGroupPermissions[i].Copy());
				}
				List<UserGroupAttach> listUserGroupAttaches = new List<UserGroupAttach>();
				for(int i = 0;i<ListUserGroupAttaches.Count;i++) {
					listUserGroupAttaches.Add(ListUserGroupAttaches[i].Copy());
				}
				return new CentralUserData(UserGroup.Copy(),listUsers,listGroupPermissions,listUserGroupAttaches);//DEEP COPY OVERKILL BUT WE LIKE IT THAT WAY
			}
		}

	}
}
