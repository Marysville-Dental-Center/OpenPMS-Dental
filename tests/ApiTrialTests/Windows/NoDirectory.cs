// The complete run asks no real directory of Windows accounts (docs/specs/complete-run.md): this one stands in its place. It knows nobody, or the one made-up account of a run without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace ApiTrialTests.Windows {
	public sealed class NoDirectory:IDomainDirectory {
		public const string ACCOUNT="trial.run";
		///<summary>Of the made-up domain.</summary>
		public const string GUID="5f0c2a7e-1111-4c3b-9d2e-0000000000c1";
		public const string DISTINGUISHED_NAME="DC=example,DC=com";
		private readonly string _password;

		///<param name="password">Of ACCOUNT; "" when nobody is known.</param>
		public NoDirectory(string password="") {
			_password=password;
		}

		private bool IsKnown(string accountName) {
			return _password!="" && string.Equals(accountName,ACCOUNT,StringComparison.OrdinalIgnoreCase);
		}

		public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) => _password=="" ? new DirectoryReply(DirectoryAnswer.NoAnswer,"The complete run has no directory.")
			: new DirectoryReply(IsKnown(accountName) && password==_password ? DirectoryAnswer.Right : DirectoryAnswer.Wrong);
		public DirectoryAccountState GetAccountState(string ldapPath,string accountName) => IsKnown(accountName) ? DirectoryAccountState.Active
			: _password=="" ? DirectoryAccountState.NoAnswer : DirectoryAccountState.Missing;
		public List<DirectoryAccount> GetAccounts(string ldapPath) => new List<DirectoryAccount>();
		public string GetDomainObjectGuid(string ldapPath) => _password=="" ? "" : GUID;
		public string GetDistinguishedName(string ldapPath) => _password=="" ? "" : DISTINGUISHED_NAME;
		///<summary>Another domain than the made-up one: whoever runs the tests is never signed in by themselves.</summary>
		public string GetDefaultNamingContext() => "";
	}
}
