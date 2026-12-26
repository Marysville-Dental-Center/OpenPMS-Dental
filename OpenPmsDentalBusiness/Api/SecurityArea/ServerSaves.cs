// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 3.7, 3.8 and 4.9): the host keys of SSH servers, the replication servers, the Audit Trail's old entries and Database Maintenance's
// checks of users, permissions, clinics and providers, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalStorage;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	public static class SshHostKeySaves {
		public const string OUTCOME_REFUSED="Refused";

		///<summary>Records the key a server presented, compared with the stored one under a lock: the row as it is stored now, whose key is another one when it was refused. Throws ApiException:
		///then the key is not recorded, and an unknown server is not to be trusted.</summary>
		public static SshHostKey Record(string host,int port,string keyType,string fingerprintSha256) {
			ApiSshHostKey apiSshHostKey=SecurityCalls.Save<SshHostKeyRecorded>(new object(),ApiOperations.RecordSshHostKey,new JsonObject { [nameof(RecordSshHostKeyRequest.Host)]=host,
				[nameof(RecordSshHostKeyRequest.Port)]=port,[nameof(RecordSshHostKeyRequest.KeyType)]=keyType,[nameof(RecordSshHostKeyRequest.FingerprintSha256)]=fingerprintSha256 })
				.Value!.SshHostKey;
			return new SshHostKey { SshHostKeyNum=apiSshHostKey.SshHostKeyNum??0,Host=apiSshHostKey.Host??"",Port=apiSshHostKey.Port??0,KeyType=apiSshHostKey.KeyType??"",
				FingerprintSha256=apiSshHostKey.FingerprintSha256??"",IsAccepted=apiSshHostKey.IsAccepted??false,RefusedKeyType=apiSshHostKey.RefusedKeyType??"",
				RefusedFingerprintSha256=apiSshHostKey.RefusedFingerprintSha256??"" };
		}

		///<summary>The refused key that the user saw becomes the stored one.</summary>
		public static void Accept(long sshHostKeyNum,string refusedKeyType,string refusedFingerprintSha256) {
			SecurityCalls.Save<ApiSshHostKey>(new object(),ApiOperations.AcceptSshHostKey,new JsonObject { [nameof(AcceptSshHostKeyRequest.RefusedKeyType)]=refusedKeyType,
				[nameof(AcceptSshHostKeyRequest.RefusedFingerprintSha256)]=refusedFingerprintSha256 },SetupListCalls.Path("SshHostKeyNum",sshHostKeyNum));
		}

		public static void Delete(long sshHostKeyNum) {
			Dictionary<string,long> dictPath=SetupListCalls.Path("SshHostKeyNum",sshHostKeyNum);
			SecurityCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteSshHostKey,null,dictPath,
				() => SecurityCalls.Read<ApiSshHostKey>(ApiOperations.GetSshHostKey,dictPath).ETag,what:"SSH host key");
		}
	}

	public static class ReplicationSaves {
		private const string WHAT="replication server";

		///<summary>Saves a server as its window has it, with whether user queries may run on it (the preference ReplicationUserQueryServer). saved: the window. replicationServer gets its number.
		///False when nothing was changed.</summary>
		public static bool Save(object saved,ReplicationServer replicationServer,ReplicationServer replicationServerOld,bool isUserQueryServer,bool isUserQueryServerOld) {
			bool isNew=replicationServer.ReplicationServerNum==0;
			JsonObject jsonObjectBody=RowEdits.MakeBody(replicationServer,replicationServerOld,isNew);
			if(isUserQueryServer!=isUserQueryServerOld) {
				jsonObjectBody[nameof(ReplicationServerCreate.IsUserQueryServer)]=isUserQueryServer;
			}
			if(isNew) {
				replicationServer.ReplicationServerNum=SecurityCalls.Save<ApiReplicationServer>(saved,ApiOperations.CreateReplicationServer,jsonObjectBody,isCreating:true).Value!.ReplicationServerNum
					??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CreateReplicationServer.OperationId,nameof(ApiReplicationServer.ReplicationServerNum));
				return true;
			}
			if(jsonObjectBody.Count==0) {
				return false;
			}
			Dictionary<string,long> dictPath=SetupListCalls.Path("ReplicationServerNum",replicationServer.ReplicationServerNum);
			SecurityCalls.Save<ApiReplicationServer>(saved,ApiOperations.UpdateReplicationServer,jsonObjectBody,dictPath,() => {
				ApiResponse<JsonObject> apiResponse=SecurityCalls.Read<JsonObject>(ApiOperations.GetReplicationServer,dictPath);
				if(RowEdits.FindChangedElsewhere(replicationServer,replicationServerOld,jsonObjectBody,apiResponse.Value!,ApiOperations.GetReplicationServer.OperationId)!=null) {
					throw SetupListCalls.MakeChangedElsewhere(ApiOperations.UpdateReplicationServer,WHAT);
				}
				return apiResponse.ETag;
			},what:WHAT);
			return true;
		}

		public static void Delete(long replicationServerNum) {
			Dictionary<string,long> dictPath=SetupListCalls.Path("ReplicationServerNum",replicationServerNum);
			SecurityCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteReplicationServer,null,dictPath,
				() => SecurityCalls.Read<JsonObject>(ApiOperations.GetReplicationServer,dictPath).ETag,what:WHAT);
		}

		///<summary>Divides the primary keys evenly between the servers, in the order of the list.</summary>
		public static void SetRanges() {
			SecurityCalls.Save<ApiEmpty>(new object(),ApiOperations.SetReplicationRanges,null);
		}
	}

	public static class OldSecurityLogs {
		///<summary>Deletes the Audit Trail's entries up to and with this date, a part with each request, until none is left. Between two requests it can be cancelled (ODCancellation): what is deleted
		///stays deleted. actionProgress gets how many went so far. The API writes the lines. Returns how many went. Throws ApiException.</summary>
		public static long DeleteUpTo(DateTime date,Action<long> actionProgress) {
			long countDeleted=0;
			while(true) {
				actionProgress(countDeleted);
				ODCancellation.ThrowIfCancellationRequested();
				OldSecurityLogsDeleted oldSecurityLogsDeleted=SecurityCalls.Save<OldSecurityLogsDeleted>(new object(),ApiOperations.DeleteOldSecurityLogs,new JsonObject {
					[nameof(DeleteOldSecurityLogsRequest.DateTo)]=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) },timeout:_timeout).Value!;
				countDeleted+=oldSecurityLogsDeleted.DeletedCount;
				if(oldSecurityLogsDeleted.IsDone) {
					actionProgress(countDeleted);
					return countDeleted;
				}
				if(oldSecurityLogsDeleted.DeletedCount<=0) {//it would never end
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.DeleteOldSecurityLogs.OperationId,nameof(OldSecurityLogsDeleted.DeletedCount));
				}
			}
		}

		///<summary>One request deletes for about 20 seconds.</summary>
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(2);
	}

	///<summary>Database Maintenance's checks whose fixes write users, permissions, clinics, providers and the practice's two default providers.</summary>
	public static class SecurityMaintenance {
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(5);

		///<summary>Whether a check goes to the API: its Fix. Check and Breakdown only read, and stay the program's.</summary>
		public static bool IsRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && SecurityCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words.</summary>
		public static string Run(string checkName,bool verbose) {
			try {
				JsonObject jsonObject=new JsonObject { [nameof(RunSecurityMaintenanceCheckRequest.Check)]=checkName,[nameof(RunSecurityMaintenanceCheckRequest.Mode)]=nameof(DbmMode.Fix) };
				if(verbose) {
					jsonObject[nameof(RunSecurityMaintenanceCheckRequest.Verbose)]=true;
				}
				return SecurityCalls.Save<SecurityMaintenanceCheckResult>(new object(),ApiOperations.RunSecurityMaintenanceCheck,jsonObject,timeout:_timeout).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-SECURITY: runSecurityMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+(ex.UserDetail!="" ? ex.UserDetail : ex.Message)+"\r\n";
			}
		}
	}
}
