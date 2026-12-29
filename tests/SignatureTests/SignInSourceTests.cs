// RD-9 (docs/port-notes/READS-RD9.md, section 2): who it is before anybody is signed in is asked of one source. With another source than the database, the domain
// login, program start and a badge find their users there and record the attempts there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace SignatureTests {
	///<summary>Users who stand in no database.</summary>
	public class FakeSignInSource:ISignInSource {
		public const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		public List<Userod> ListUserods=new List<Userod>();
		public HashSet<long> SetLockedOut=new HashSet<long>();
		public List<string> ListAttempts=new List<string>();
		public List<SignInPlugIn> ListPlugIns=new List<SignInPlugIn>();
		public bool IsNameTyped { get; set; }
		public bool IsBadgeAlone { get; set; }=true;

		public List<SignInPlugIn> GetPlugIns() {
			return ListPlugIns;
		}

		public void Open() {
		}

		public bool HasUsersOfCentralManager() {
			return false;
		}

		public List<string> GetUserNames(bool isOfCentralManager) {
			return ListUserods.Select(x => x.UserName).ToList();
		}

		public string GetUserName(long userNum) {
			return ListUserods.Find(x => x.UserNum==userNum)?.UserName??"";
		}

		public long GetUserNum(string userName) {
			return ListUserods.Find(x => x.UserName==userName)?.UserNum??0;
		}

		public DomainLoginSettings GetDomainSettings() {
			return new DomainLoginSettings { IsEnabled=true,LdapPath="LDAP://DC=example,DC=local",DomainObjectGuid=GUID };
		}

		public List<Userod> GetUsersOfAccount(string domainUser) {
			return ListUserods.FindAll(x => string.Equals(x.DomainUser,domainUser,StringComparison.OrdinalIgnoreCase));
		}

		public string GetAccountOfUser(long userNum) {
			return DomainLogin.GetAccountName(ListUserods.Find(x => x.UserNum==userNum)?.DomainUser);
		}

		public SignInBadge FindBadge(string badgeNumber) {
			Userod userod=ListUserods.Find(x => x.BadgeId==badgeNumber);
			return new SignInBadge { Outcome=userod==null ? SignInBadgeOutcome.NotFound : SignInBadgeOutcome.Found,Userod=userod };
		}

		public string TakeDomainGuid(string guidDirectory) {
			return GUID;
		}

		public bool IsLockedOut(Userod userod) {
			return SetLockedOut.Contains(userod.UserNum);
		}

		public List<Userod> RecordAttempt(List<Userod> listUserods,bool isSuccess) {
			ListAttempts.AddRange(listUserods.Select(x => x.UserNum+":"+isSuccess));
			return listUserods;
		}
	}

	[TestClass]
	public class SignInSourceTests {
		private FakeDomainDirectory _directory;
		private FakeSignInSource _source;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.RequireDb();//its users table is empty: nobody below is found there
			_directory=new FakeDomainDirectory();
			_source=new FakeSignInSource();
			_source.ListUserods.Add(new Userod { UserNum=900001,UserName="zeta",DomainUser=FakeSignInSource.GUID+"\\jsmith",BadgeId="00004711" });
			_source.ListUserods.Add(new Userod { UserNum=900002,UserName="alpha",DomainUser=FakeSignInSource.GUID+"\\jsmith" });
			SignInSource.FuncSourceOverride=() => _source;
			DomainLogin.Directory=_directory;
		}

		[TestCleanup]
		public void TestCleanup() {
			SignInSource.FuncSourceOverride=null;
			DomainLogin.Directory=null;
		}

		[TestMethod]
		public void ADomainLogin_TakesItsUsersAndItsAttemptsFromTheSource() {
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password);
			Assert.AreEqual(DomainSwitchStatus.Success,result.Status,result.Message);
			CollectionAssert.AreEqual(new[] { "alpha","zeta" },result.ListUserods.Select(x => x.UserName).ToArray());
			_source.SetLockedOut.Add(900001);
			DomainLogin.AuthenticateForSwitch("jsmith","wrong");
			CollectionAssert.AreEqual(new[] { "900001:True","900002:True","900002:False" },_source.ListAttempts,"Nothing is recorded on who is locked.");
			_source.SetLockedOut.Add(900002);
			int countCalls=_directory.ListCalls.Count;
			Assert.AreEqual(DomainSwitchStatus.LockedOut,DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password).Status);
			Assert.AreEqual(countCalls,_directory.ListCalls.Count,"The domain is not asked about somebody who is locked.");
		}

		[TestMethod]
		public void ABadge_FindsItsUserInTheSource_AndTheDomainIsAskedAtEachSwipe() {
			for(int i=1;i<=2;i++) {
				BadgeLogOnResult badgeLogOnResult=UserLogOn.CheckBadgeAsync("00004711").GetAwaiter().GetResult();
				Assert.AreEqual(BadgeLogOnStatus.Found,badgeLogOnResult.Status,badgeLogOnResult.Message);
				Assert.AreEqual(900001,badgeLogOnResult.Userod.UserNum);
				Assert.AreEqual(i,_directory.ListCalls.Count(x => x.StartsWith("state:")));
			}
			_directory.State=DirectoryAccountState.Off;
			Assert.AreEqual(BadgeLogOnStatus.WindowsAccountNotActive,UserLogOn.CheckBadgeAsync("00004711").GetAwaiter().GetResult().Status);
			_source.SetLockedOut.Add(900001);
			Assert.AreEqual(BadgeLogOnStatus.LockedOut,UserLogOn.CheckBadge("00004711").Status);
			Assert.AreEqual(BadgeLogOnStatus.NotFound,UserLogOn.CheckBadge("00000815").Status);
		}

		///<summary>What the log-on window asks before anybody is signed in goes through the source; what is left names a password of the program, which ends.</summary>
		[TestMethod]
		public void TheLogOnWindow_AsksTheDatabaseOnlyAboutPasswords() {
			string source=File.ReadAllText(TestPaths.GetRepoFile("OpenPmsDental","Forms","FormLogOn.cs"));
			List<string> listLeft=System.Text.RegularExpressions.Regex.Matches(source,@"(?<!\w)(Userods\.\w+|PrefName\.\w+)(?=\(|\))").Select(x => x.Value).Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
			CollectionAssert.AreEqual(new[] { "PrefName.PasswordsMustBeStrong","PrefName.PasswordsWeakChangeToStrong","Userods.CheckUserAndPassword","Userods.GetAdminWithoutPassword",
				"Userods.IsPasswordStrong" },listLeft,string.Join(", ",listLeft));
		}
	}
}
