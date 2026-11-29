using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Reflection;

namespace OpenPmsDentalBusiness{
	///<summary>The rows of securityloghash, which Open Dental writes for each security log entry. This program neither writes nor checks them
	///(SECLOGHASH); they stay as they are, and Remove old data deletes those of the entries it deletes.</summary>
	public class SecurityLogHashes{
		#region Get Methods
		public static SecurityLogHash GetOne(long securityLogHashNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SecurityLogHash>(MethodBase.GetCurrentMethod(),securityLogHashNum);
			}
			return Crud.SecurityLogHashCrud.SelectOne(securityLogHashNum);
		}
		#endregion
		
		#region Delete
		public static void DeleteWithMaxPriKey(long securityLogHashNumMax) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),securityLogHashNumMax);
				return;
			}
			if(securityLogHashNumMax==0) {
				return;
			}
			string command="DELETE FROM securityloghash WHERE SecurityLogHashNum <= "+POut.Long(securityLogHashNumMax);
			Db.NonQ(command);
		}

		public static void DeleteForSecurityLogEntries(List<long> listSecurityLogNums) {
			if(listSecurityLogNums.Count<1) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listSecurityLogNums);
				return;
			}
			string command=$"DELETE FROM securityloghash WHERE SecurityLogNum IN ({string.Join(",",listSecurityLogNums)})";
			Db.NonQ(command);
		}

		#endregion

		///<summary>Inserts securityloghash into Db.</summary>
		public static long Insert(SecurityLogHash securityLogHash) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				securityLogHash.SecurityLogHashNum=Meth.GetLong(MethodBase.GetCurrentMethod(),securityLogHash);
				return securityLogHash.SecurityLogHashNum;
			}
			return Crud.SecurityLogHashCrud.Insert(securityLogHash);
		}

		///<summary>Insertion logic that doesn't use the cache. Has special cases for generating random PK's and handling Oracle insertions.</summary>
		public static long InsertNoCache(SecurityLogHash securityLogHash) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetLong(MethodBase.GetCurrentMethod(),securityLogHash);
			}
			return Crud.SecurityLogHashCrud.InsertNoCache(securityLogHash);
		}

		///<summary></summary>
		public static void InsertMany(List<SecurityLogHash> listSecurityLogHashes) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listSecurityLogHashes);
				return;
			}
			Crud.SecurityLogHashCrud.InsertMany(listSecurityLogHashes);
		}

		//SECLOGHASH (docs/specs/remove-security-log-hash.md): the program no longer writes or checks the security log's hash. The unkeyed
		//SHA-256 (GetHashString) and the methods that wrote a row for each new entry (InsertSecurityLogHash, InsertSecurityLogHashNoCache) are
		//removed; the securityloghash table, its rows and the methods above that only move rows stay, as Open Dental's schema.

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<SecurityLogHash> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SecurityLogHash>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM securityloghash WHERE PatNum = "+POut.Long(patNum);
			return Crud.SecurityLogHashCrud.SelectMany(command);
		}

		///<summary>Gets one SecurityLogHash from the db.</summary>
		public static SecurityLogHash GetOne(long securityLogHashNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<SecurityLogHash>(MethodBase.GetCurrentMethod(),securityLogHashNum);
			}
			return Crud.SecurityLogHashCrud.SelectOne(securityLogHashNum);
		}

		///<summary></summary>
		public static void Update(SecurityLogHash securityLogHash){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),securityLogHash);
				return;
			}
			Crud.SecurityLogHashCrud.Update(securityLogHash);
		}

		///<summary></summary>
		public static void Delete(long securityLogHashNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),securityLogHashNum);
				return;
			}
			string command= "DELETE FROM securityloghash WHERE SecurityLogHashNum = "+POut.Long(securityLogHashNum);
			Db.NonQ(command);
		}
		*/
	}

}