// Domain (Active Directory) login in the change-user prompts (Open Dental 25.2, feature v25_2-security-domain-login-change-user).
// The directory is a fake; the Open Dental users live in a scratch database with synthetic rows.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace SignatureTests {
	///<summary>A directory that knows one account and password, and records every call.</summary>
	public class FakeDomainDirectory:IDomainDirectory {
		public string Account="jsmith";
		public string Password="Correct-Horse-7";
		public string Guid="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		public bool DoThrow;
		///<summary>What it says in place of right, when the password is right.</summary>
		public DirectoryAnswer AnswerWhenRight=DirectoryAnswer.Right;
		public DirectoryAccountState State=DirectoryAccountState.Active;
		public List<string> ListCalls=new List<string>();

		public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) {
			ListCalls.Add("validate:"+ldapPath+":"+accountName);
			if(DoThrow) {
				throw new InvalidOperationException("server down");
			}
			return new DirectoryReply(string.Equals(accountName,Account,StringComparison.OrdinalIgnoreCase) && password==Password ? AnswerWhenRight : DirectoryAnswer.Wrong);
		}

		public DirectoryAccountState GetAccountState(string ldapPath,string accountName) {
			ListCalls.Add("state:"+ldapPath+":"+accountName);
			if(DoThrow) {
				throw new InvalidOperationException("server down");
			}
			return State;
		}

		public List<DirectoryAccount> GetAccounts(string ldapPath) {
			return new List<DirectoryAccount> { new DirectoryAccount(Account,"",State) };
		}

		public string GetDistinguishedName(string ldapPath) {
			return "DC=example,DC=local";
		}

		public string GetDefaultNamingContext() {
			return "DC=example,DC=local";
		}

		public string GetDomainObjectGuid(string ldapPath) {
			ListCalls.Add("guid:"+ldapPath);
			if(DoThrow) {
				throw new InvalidOperationException("server down");
			}
			return Guid;
		}
	}

	[TestClass]
	public class DomainLoginParsingTests {
		[TestMethod]
		public void NormalizeAccountName_StripsDomainPrefixAndUpnSuffix() {
			Assert.AreEqual("jsmith",DomainLogin.NormalizeAccountName("jsmith"));
			Assert.AreEqual("jsmith",DomainLogin.NormalizeAccountName(@"EXAMPLE\jsmith"));
			Assert.AreEqual("jsmith",DomainLogin.NormalizeAccountName("jsmith@example.local"));
			Assert.AreEqual("jsmith",DomainLogin.NormalizeAccountName("  jsmith  "));
			Assert.AreEqual("",DomainLogin.NormalizeAccountName(null));
			Assert.AreEqual("",DomainLogin.NormalizeAccountName(@"EXAMPLE\"));
		}

		[TestMethod]
		public void BuildDomainUser_UsesTheFormatThatUserEditStores() {
			Assert.AreEqual(@"abc-123\jsmith",DomainLogin.BuildDomainUser("abc-123","jsmith"));
		}

		///<summary>"None" in the list of accounts stored the domain's identifier alone, and such rows stay.</summary>
		[TestMethod]
		public void AnIdentifierWithoutAName_IsNoLink() {
			Assert.AreEqual("",DomainLogin.BuildDomainUser("abc-123",""));
			Assert.IsTrue(DomainLogin.IsLinked(@"abc-123\jsmith"));
			Assert.IsTrue(DomainLogin.IsLinked("jsmith"),"Stored before the domain's identifier was.");
			foreach(string domainUser in new[] { null,"","  ",@"abc-123\",@"abc-123\ ",@"\" }) {
				Assert.IsFalse(DomainLogin.IsLinked(domainUser),domainUser);
			}
			Assert.AreEqual("jsmith",DomainLogin.GetAccountName(@"abc-123\jsmith"));
		}

		[TestMethod]
		public void TryGetPrincipalContextArgs_DcComponentsBecomeTheDomainName() {
			Assert.IsTrue(DomainLogin.TryGetPrincipalContextArgs("LDAP://DC=example,DC=local",out string name,out string container));
			Assert.AreEqual("example.local",name);
			Assert.AreEqual("DC=example,DC=local",container);
		}

		[TestMethod]
		public void TryGetPrincipalContextArgs_ServerAndContainer() {
			Assert.IsTrue(DomainLogin.TryGetPrincipalContextArgs("ldap://dc1.example.local/OU=Staff,DC=example,DC=local",out string name,out string container));
			Assert.AreEqual("dc1.example.local",name);
			Assert.AreEqual("OU=Staff,DC=example,DC=local",container);
		}

		[TestMethod]
		public void TryGetPrincipalContextArgs_ServerOnly() {
			Assert.IsTrue(DomainLogin.TryGetPrincipalContextArgs("LDAP://example.local",out string name,out string container));
			Assert.AreEqual("example.local",name);
			Assert.AreEqual("",container);
		}

		[TestMethod]
		public void TryGetPrincipalContextArgs_RefusesPathsWithoutADomain() {
			//Without a domain name the check could fall back to the local machine, which the spec forbids.
			Assert.IsFalse(DomainLogin.TryGetPrincipalContextArgs("",out _,out _));
			Assert.IsFalse(DomainLogin.TryGetPrincipalContextArgs(null,out _,out _));
			Assert.IsFalse(DomainLogin.TryGetPrincipalContextArgs("LDAP://",out _,out _));
			Assert.IsFalse(DomainLogin.TryGetPrincipalContextArgs("LDAP://OU=Staff",out _,out _));
			Assert.IsFalse(DomainLogin.TryGetPrincipalContextArgs("GC://DC=example,DC=local",out _,out _));
		}

		[TestMethod]
		public void SettingsUsable_NeedsEnabledAndAPath() {
			Assert.IsFalse(new DomainLoginSettings { IsEnabled=false,LdapPath="LDAP://DC=example,DC=local" }.IsUsable);
			Assert.IsFalse(new DomainLoginSettings { IsEnabled=true,LdapPath="  " }.IsUsable);
			Assert.IsTrue(new DomainLoginSettings { IsEnabled=true,LdapPath="LDAP://DC=example,DC=local" }.IsUsable);
		}

		[TestMethod]
		public void SwitchLogText_SaysWhenTheDomainCheckedTheCredentials() {
			Userod userodFrom=new Userod { UserName="assistant1" };
			Userod userodTo=new Userod { UserName="drjones" };
			string textDomain=DomainLogin.GetSwitchLogText("Procedure note",userodFrom,userodTo,true);
			StringAssert.Contains(textDomain,"assistant1");
			StringAssert.Contains(textDomain,"drjones");
			StringAssert.Contains(textDomain,"(domain authentication)");
			Assert.IsFalse(DomainLogin.GetSwitchLogText("Procedure note",userodFrom,userodTo,false).Contains("domain"));
		}
	}

	///<summary>SIGNIN-1: what the program makes of the domain's answers. No domain is asked.</summary>
	[TestClass]
	public class WindowsAccountCheckTests {
		private const string PATH="LDAP://DC=example,DC=local";

		[TestMethod]
		public void WindowsErrors_AreTheAnswersOfTheTable_AndAnUnknownOneIsNeverAWrongPassword() {
			foreach((int error,DirectoryAnswer directoryAnswer) in new[] { (1326,DirectoryAnswer.Wrong),(1317,DirectoryAnswer.Wrong),
				(1331,DirectoryAnswer.AccountOff),(1793,DirectoryAnswer.AccountOff),(1327,DirectoryAnswer.AccountOff),(1328,DirectoryAnswer.AccountOff),(1329,DirectoryAnswer.AccountOff),
				(1385,DirectoryAnswer.AccountOff),(1330,DirectoryAnswer.PasswordExpired),(1907,DirectoryAnswer.PasswordExpired),(1909,DirectoryAnswer.LockedOut),
				(1311,DirectoryAnswer.NoAnswer),(1355,DirectoryAnswer.NoAnswer),(1722,DirectoryAnswer.NoAnswer),(1789,DirectoryAnswer.NoAnswer),(5,DirectoryAnswer.NoAnswer) })
			{
				Assert.AreEqual(directoryAnswer,WindowsAccountCheck.FromWindowsError(error),error.ToString());
			}
		}

		[TestMethod]
		public void EveryAnswer_HasItsOwnText_ExceptRight() {
			List<string> listTexts=Enum.GetValues(typeof(DirectoryAnswer)).Cast<DirectoryAnswer>().Where(x => x!=DirectoryAnswer.Right)
				.Select(x => WindowsAccountCheck.GetText(new DirectoryReply(x))).ToList();
			Assert.IsFalse(listTexts.Contains(""));
			Assert.AreEqual(listTexts.Count,listTexts.Distinct().Count());
			Assert.AreEqual("",WindowsAccountCheck.GetText(new DirectoryReply(DirectoryAnswer.Right)));
		}

		[TestMethod]
		public void ABlankPasswordOrName_IsNeverSent() {
			FakeDomainDirectory directory=new FakeDomainDirectory { Password="" };//one that takes a blank password for anybody
			Assert.AreEqual(DirectoryAnswer.Wrong,WindowsAccountCheck.Check(directory,PATH,"jsmith","").Answer);
			Assert.AreEqual(DirectoryAnswer.Wrong,WindowsAccountCheck.Check(directory,PATH,"jsmith",null).Answer);
			Assert.AreEqual(DirectoryAnswer.Wrong,WindowsAccountCheck.Check(directory,PATH," ","x").Answer);
			Assert.AreEqual(DirectoryAccountState.Missing,WindowsAccountCheck.GetState(directory,PATH,""));
			Assert.AreEqual(0,directory.ListCalls.Count);
		}

		[TestMethod]
		public void ADirectoryThatIsAway_IsNoAnswer() {
			FakeDomainDirectory directory=new FakeDomainDirectory { DoThrow=true };
			DirectoryReply directoryReply=WindowsAccountCheck.Check(directory,PATH,"jsmith","x");
			Assert.AreEqual(DirectoryAnswer.NoAnswer,directoryReply.Answer);
			StringAssert.Contains(WindowsAccountCheck.GetText(directoryReply),"server down");
			Assert.AreEqual(DirectoryAccountState.NoAnswer,WindowsAccountCheck.GetState(directory,PATH,"jsmith"));
		}

		[TestMethod]
		public void AccountState_FromTheAccountsAttributes() {
			DateTime dateTimeNow=new DateTime(2030,1,15,12,0,0,DateTimeKind.Utc);
			Assert.AreEqual(DirectoryAccountState.Active,WindowsAccountCheck.GetState(512,0,0,dateTimeNow));
			Assert.AreEqual(DirectoryAccountState.Active,WindowsAccountCheck.GetState(66048,0,long.MaxValue,dateTimeNow));
			Assert.AreEqual(DirectoryAccountState.Active,WindowsAccountCheck.GetState(512,0x800000,0,dateTimeNow),"An expired password does not matter here.");
			Assert.AreEqual(DirectoryAccountState.Active,WindowsAccountCheck.GetState(512,0,dateTimeNow.AddMinutes(1).ToFileTimeUtc(),dateTimeNow));
			Assert.AreEqual(DirectoryAccountState.Off,WindowsAccountCheck.GetState(512,0,dateTimeNow.AddMinutes(-1).ToFileTimeUtc(),dateTimeNow));
			Assert.AreEqual(DirectoryAccountState.Off,WindowsAccountCheck.GetState(514,0,0,dateTimeNow));
			Assert.AreEqual(DirectoryAccountState.LockedOut,WindowsAccountCheck.GetState(512,0x10,0,dateTimeNow));
			Assert.AreEqual(DirectoryAccountState.NoAnswer,WindowsAccountCheck.GetState(null,0,0,dateTimeNow),"What cannot be read is never active.");
			Assert.AreEqual(DirectoryAccountState.NoAnswer,WindowsAccountCheck.GetState(512,null,0,dateTimeNow));
		}

		///<summary>A large number as the directory gives it: Windows' own object with two halves, each with a sign. No directory is asked.</summary>
		private static object ToLargeNumber(long number) {
			Type type=Type.GetTypeFromProgID("LargeInteger",true);
			object largeNumber=Activator.CreateInstance(type);
			type.InvokeMember("HighPart",System.Reflection.BindingFlags.SetProperty,null,largeNumber,new object[] { unchecked((int)(number>>32)) });
			type.InvokeMember("LowPart",System.Reflection.BindingFlags.SetProperty,null,largeNumber,new object[] { unchecked((int)number) });
			return largeNumber;
		}

		///<summary>SIGNIN-1: the lower half of "never", and of every other time, is below 0. The cast of it threw, the state was NoAnswer, and nobody whose account never expires was signed in without asking.</summary>
		[TestMethod]
		public void ALargeNumberOfTheDirectory_IsReadFromItsTwoHalves() {
			DateTime dateTimeNow=new DateTime(2030,1,15,12,0,0,DateTimeKind.Utc);
			long now=dateTimeNow.ToFileTimeUtc();
			long laterLowNegative=((now>>32)+1<<32) | 0x80000000L;//later than now, the lower half's highest bit set
			long laterLowPositive=((now>>32)+1<<32) | 0x7FFFFFFFL;
			foreach(long number in new[] { 0L,1L,long.MaxValue,laterLowNegative,laterLowPositive,laterLowNegative-(2L<<32),laterLowPositive-(2L<<32),0xFFFFFFFFL,0x80000000L,1L<<32,-1L,-(1L<<32),long.MinValue }) {
				Assert.AreEqual(number,ActiveDirectoryDomainDirectory.ToLong(ToLargeNumber(number)),number.ToString("X16"));
				Assert.AreEqual(number,ActiveDirectoryDomainDirectory.ToLong(number),"As the list of all accounts gets it: one number.");
			}
			Assert.AreEqual(0,ActiveDirectoryDomainDirectory.ToLong(null));
			DirectoryAccountState StateOf(long accountExpires) => WindowsAccountCheck.GetState(512,0,ActiveDirectoryDomainDirectory.ToLong(ToLargeNumber(accountExpires)),dateTimeNow);
			Assert.AreEqual(DirectoryAccountState.Active,StateOf(long.MaxValue),"never");
			Assert.AreEqual(DirectoryAccountState.Active,StateOf(0),"never, the other way it is written");
			Assert.AreEqual(DirectoryAccountState.Active,StateOf(laterLowNegative));
			Assert.AreEqual(DirectoryAccountState.Active,StateOf(laterLowPositive));
			Assert.AreEqual(DirectoryAccountState.Off,StateOf(laterLowNegative-(2L<<32)));
			Assert.AreEqual(DirectoryAccountState.Off,StateOf(laterLowPositive-(2L<<32)));
		}

		[TestMethod]
		public void ANameInAFilter_IsNoOperator() {
			Assert.AreEqual("jsmith",WindowsAccountCheck.EscapeForFilter("jsmith"));
			Assert.AreEqual(@"\2a\29\28cn=\5c\00",WindowsAccountCheck.EscapeForFilter("*)(cn=\\\0"));
		}
	}

	[TestClass]
	public class DomainLoginSwitchTests {
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private const string PATH="LDAP://DC=example,DC=local";
		private FakeDomainDirectory _directory;
		private DomainLoginSettings _settings;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.RequireDb();
			_directory=new FakeDomainDirectory();
			_settings=new DomainLoginSettings { IsEnabled=true,LdapPath=PATH,DomainObjectGuid=GUID };
		}

		private static string DomainUser(string account) {
			return GUID+"\\"+account;
		}

		[TestMethod]
		public void NotEnabled_NeverCallsTheDirectory() {
			ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"));
			_settings.IsEnabled=false;
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.NotEnabled,result.Status);
			Assert.AreEqual(0,_directory.ListCalls.Count);
		}

		[TestMethod]
		public void BlankPassword_IsRefusedWithoutAnAnonymousBind() {
			ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"));
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith","",_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.InvalidCredentials,result.Status);
			Assert.AreEqual(0,_directory.ListCalls.Count);
		}

		[TestMethod]
		public void GoodCredentials_OneLinkedUser() {
			long userNum=ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"));
			ScratchDb.InsertUser("other",domainUser:DomainUser("someoneelse"));
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch(@"EXAMPLE\JSmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.Success,result.Status,result.Message);
			Assert.AreEqual(1,result.ListUserods.Count);
			Assert.AreEqual(userNum,result.ListUserods[0].UserNum);
			Assert.AreEqual(DomainUser("JSmith"),result.DomainUser);
			CollectionAssert.Contains(_directory.ListCalls,"validate:"+PATH+":JSmith");
			Assert.AreEqual("",result.DomainObjectGuidDiscovered,"The guid preference was already set.");
		}

		[TestMethod]
		public void GoodCredentials_SeveralLinkedUsers_ForAPickList_HiddenUsersLeftOut() {
			ScratchDb.InsertUser("zeta",provNum:4,domainUser:DomainUser("jsmith"));
			ScratchDb.InsertUser("alpha",provNum:5,domainUser:DomainUser("jsmith"));
			ScratchDb.InsertUser("hiddenone",provNum:6,domainUser:DomainUser("jsmith"),isHidden:true);
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.Success,result.Status,result.Message);
			CollectionAssert.AreEqual(new[] { "alpha","zeta" },result.ListUserods.Select(x => x.UserName).ToArray());
		}

		[TestMethod]
		public void AnAccountLinkedToNobody_IsNotAskedAbout_AndTheTextIsThatOfAWrongPassword() {
			ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("someoneelse"));
			ScratchDb.InsertUser("hiddenone",provNum:3,domainUser:DomainUser("jsmith"),isHidden:true);
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.NoLinkedUser,result.Status);
			Assert.AreEqual(0,result.ListUserods.Count);
			Assert.AreEqual(0,_directory.ListCalls.Count);
			Assert.AreEqual(DomainLogin.AuthenticateForSwitch("someoneelse","wrong",_settings,_directory).Message,result.Message);
		}

		[TestMethod]
		public void OneTypedPassword_IsOneQuestion() {
			ScratchDb.InsertUser("zeta",provNum:4,domainUser:DomainUser("jsmith"));
			ScratchDb.InsertUser("alpha",provNum:5,domainUser:DomainUser("jsmith"));//two users of one account
			DomainLogin.AuthenticateForSwitch("jsmith","wrong",_settings,_directory);
			CollectionAssert.AreEqual(new[] { "validate:"+PATH+":jsmith" },_directory.ListCalls);
			DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(2,_directory.ListCalls.Count);
		}

		[TestMethod]
		public void WhatWindowsRefusesARightPasswordFor_SignsNobodyIn_AndIsNoWrongAttempt() {
			long userNum=ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"),failedAttempts:2,dateTFail:MiscData.GetNowDateTime().AddMinutes(-1));
			foreach(DirectoryAnswer directoryAnswer in new[] { DirectoryAnswer.AccountOff,DirectoryAnswer.PasswordExpired,DirectoryAnswer.LockedOut }) {
				_directory.AnswerWhenRight=directoryAnswer;
				DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
				Assert.AreEqual(DomainSwitchStatus.RefusedByWindows,result.Status);
				Assert.AreEqual(directoryAnswer,result.Answer);
				Assert.AreEqual(WindowsAccountCheck.GetText(new DirectoryReply(directoryAnswer)),result.Message);
				Assert.AreEqual(0,result.ListUserods.Count);
				Assert.AreEqual(2,Userods.GetUserNoCache(userNum).FailedAttempts,directoryAnswer.ToString());
			}
		}

		[TestMethod]
		public void LinkUsesTheDomainGuid_NotJustTheAccountName() {
			//Same account name under another domain's guid must not match.
			ScratchDb.InsertUser("drjones",provNum:3,domainUser:"99999999-0000-0000-0000-000000000000\\jsmith");
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.NoLinkedUser,result.Status);
		}

		[TestMethod]
		public void WrongPassword_CountsTowardTheLockout() {
			long userNum=ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"));
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith","wrong",_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.InvalidCredentials,result.Status);
			Userod userod=Userods.GetUserNoCache(userNum);
			Assert.AreEqual(1,userod.FailedAttempts);
			Assert.IsTrue(userod.DateTFail.Year>1880);
		}

		[TestMethod]
		public void FiveFailures_LockTheAccount_AndTheDirectoryIsNotAskedAgain() {
			long userNum=ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"));
			for(int i=0;i<5;i++) {
				Assert.AreEqual(DomainSwitchStatus.InvalidCredentials,DomainLogin.AuthenticateForSwitch("jsmith","wrong",_settings,_directory).Status);
			}
			Assert.AreEqual(5,Userods.GetUserNoCache(userNum).FailedAttempts);
			_directory.ListCalls.Clear();
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.LockedOut,result.Status);
			Assert.AreEqual(0,_directory.ListCalls.Count,"A locked account is refused before the domain is asked.");
		}

		[TestMethod]
		public void OldFailures_AreForgottenOnAGoodLogOn() {
			DateTime dateTimeNow=MiscData.GetNowDateTime();
			long userNum=ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"),failedAttempts:5,dateTFail:dateTimeNow.AddMinutes(-10));
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.Success,result.Status,result.Message);
			Userod userod=Userods.GetUserNoCache(userNum);
			Assert.AreEqual(0,userod.FailedAttempts);
			Assert.AreEqual(1,userod.DateTFail.Year);
		}

		[TestMethod]
		public void OnlyTheUnlockedUsersAreOffered() {
			DateTime dateTimeNow=MiscData.GetNowDateTime();
			ScratchDb.InsertUser("locked",provNum:3,domainUser:DomainUser("jsmith"),failedAttempts:5,dateTFail:dateTimeNow.AddMinutes(-1));
			long userNumOpen=ScratchDb.InsertUser("open",provNum:4,domainUser:DomainUser("jsmith"));
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.Success,result.Status,result.Message);
			CollectionAssert.AreEqual(new[] { userNumOpen },result.ListUserods.Select(x => x.UserNum).ToArray());
		}

		[TestMethod]
		public void MissingGuidPreference_IsReadFromTheDirectory_ForTheCallerToSave() {
			ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"));
			_settings.DomainObjectGuid="";
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.Success,result.Status,result.Message);
			Assert.AreEqual(GUID,result.DomainObjectGuidDiscovered);
			CollectionAssert.Contains(_directory.ListCalls,"guid:"+PATH);
		}

		[TestMethod]
		public void DirectoryDown_IsAnErrorNotALogOn() {
			long userNum=ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"));
			_directory.DoThrow=true;
			DomainSwitchResult result=DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			Assert.AreEqual(DomainSwitchStatus.DirectoryError,result.Status);
			Assert.AreEqual(0,result.ListUserods.Count);
			Assert.AreEqual(0,Userods.GetUserNoCache(userNum).FailedAttempts,"An unreachable domain is not a failed password.");
		}

		[TestMethod]
		public void ThePasswordIsNeverStored() {
			ScratchDb.InsertUser("drjones",provNum:3,domainUser:DomainUser("jsmith"));
			DomainLogin.AuthenticateForSwitch("jsmith",_directory.Password,_settings,_directory);
			DomainLogin.AuthenticateForSwitch("jsmith","Wrong-Secret-9",_settings,_directory);
			DataTable table=DataCore.GetTable("SELECT * FROM userod");
			foreach(DataRow row in table.Rows) {
				foreach(DataColumn column in table.Columns) {
					string value=row[column].ToString();
					Assert.IsFalse(value.Contains(_directory.Password),"userod."+column.ColumnName+" holds the domain password.");
					Assert.IsFalse(value.Contains("Wrong-Secret-9"),"userod."+column.ColumnName+" holds a typed password.");
				}
			}
		}
	}
}
