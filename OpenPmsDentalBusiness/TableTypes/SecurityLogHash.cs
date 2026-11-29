using System;
using System.Collections;

namespace OpenPmsDentalBusiness {
	///<summary>Open Dental's hashes of audit log entries. A table of Open Dental's schema, kept with its rows; this program neither writes nor
	///checks them (SECLOGHASH, docs/specs/remove-security-log-hash.md). User not allowed to edit.</summary>
	[Serializable]
	[CrudTable(HasBatchWriteMethods=true,IsLargeTable=true)]
	public class SecurityLogHash:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long SecurityLogHashNum;
		///<summary>FK to securityLog.SecurityLogNum.</summary>
		public long SecurityLogNum;
		///<summary>The SHA-256 hash of PermType, UserNum, LogDateTime, LogText, and PatNum, all concatenated together.  This hash has length of 32 bytes encoded as base64.  Open Dental's Audit Trail uses it to show an entry altered outside of Open Dental; this program does not.</summary>
		public string LogHash;


		///<summary></summary>
		public SecurityLogHash Clone() {
			return (SecurityLogHash)this.MemberwiseClone();
		}

	}
}