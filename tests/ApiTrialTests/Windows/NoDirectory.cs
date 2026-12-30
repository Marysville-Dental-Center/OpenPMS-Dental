// The complete run asks no real directory of Windows accounts (docs/specs/complete-run.md): this one stands in its place and knows nobody.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace ApiTrialTests.Windows {
	public sealed class NoDirectory:IDomainDirectory {
		public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) => new DirectoryReply(DirectoryAnswer.NoAnswer,"The complete run has no directory.");
		public DirectoryAccountState GetAccountState(string ldapPath,string accountName) => DirectoryAccountState.NoAnswer;
		public List<DirectoryAccount> GetAccounts(string ldapPath) => new List<DirectoryAccount>();
		public string GetDomainObjectGuid(string ldapPath) => "";
		public string GetDistinguishedName(string ldapPath) => "";
		public string GetDefaultNamingContext() => "";
	}
}
