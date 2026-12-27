// ANS-ACCESS: the rules behind AccessAnswersTests: what a start password looks like, a swiped card told from typed digits, the last date whose Audit Trail
// entries can be deleted, central users, and the way back in when no administrator can log on (docs/admin/installing.md). Made-up users on ScratchDb.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	///<summary>A clock a test sets.</summary>
	internal sealed class SetTime:TimeProvider {
		internal DateTimeOffset Now;

		public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
		public override DateTimeOffset GetUtcNow() => Now;
		public override long TimestampFrequency => TimeSpan.TicksPerSecond;
		public override long GetTimestamp() => Now.UtcTicks;
	}

	[TestClass]
	public class AccessAnswersRulesTests {
		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
		}

		#region Start passwords (1)
		[TestMethod]
		public void StartPassword_IsStrong_EasyToRead_AndNeverTheSame() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.PasswordsStrongIncludeSpecial,"1"));
			HashSet<string> hashSetPasswords=new HashSet<string>();
			for(int i=0;i<1000;i++) {
				string password=StartPasswords.Create();
				StringAssert.Matches(password,new Regex("^[CDFHJKNPRTWX][cdfhjknprtwx]{2}[2-9](-[CDFHJKNPRTWX][cdfhjknprtwx]{2}[2-9]){2}$"));
				Assert.AreEqual("",Userods.IsPasswordStrong(password));
				Assert.IsTrue(hashSetPasswords.Add(password));
			}
		}
		#endregion Start passwords (1)

		#region Blank passwords (2)
		[TestMethod]
		public void UpdatePassword_StoresNoBlankOne() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			Assert.ThrowsExactly<ApplicationException>(() => Userods.UpdatePassword(userod,Authentication.GenerateLoginDetailsSHA512(""),false));
			Assert.IsTrue(Authentication.CheckPassword(Userods.GetUserNoCache(userod.UserNum),"Synthetic-1"));
		}

		[TestMethod]
		public void InstallingMd_NoAdministratorCanLogOn_TheStatementGivesOneAPassword() {
			string text=ScratchDb.ReadRepoFile("docs","admin","installing.md").Replace("\r\n","\n");
			Match match=Regex.Match(text,@"UPDATE userod SET Password=.*?;",RegexOptions.Singleline);
			Assert.IsTrue(match.Success);
			Userod userod=AccessRig.NewUser("",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			DataCore.NonQ("UPDATE userod SET FailedAttempts=5,DateTFail=NOW() WHERE UserNum="+POut.Long(userod.UserNum));
			string command=match.Value.TrimEnd(';').Replace("'Admin'","'"+POut.String(userod.UserName)+"'").Replace("write a password here","Synthetic-4");
			DataCore.NonQ(command);
			Assert.IsNotNull(Userods.CheckUserAndPassword(userod.UserName,"Synthetic-4",isEcw:false));
			Assert.IsTrue(Userods.GetUserNoCache(userod.UserNum).IsPasswordResetRequired);
			StringAssert.StartsWith(AccessRig.UserValue("Password",userod.UserNum),"SHA3_512$");
		}
		#endregion Blank passwords (2)

		#region An administrator without a password, when no administrator has a way to log on
		private static Userod NewAdmin(string password="",Action<Userod>? actionFill=null) {
			return AccessRig.NewUser(password,actionFill,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
		}

		private static bool IsLetIn(Userod userod,bool isCentralManager=false) {
			return Userods.GetAdminWithoutPassword(userod.UserName.ToUpperInvariant(),isCentralManager)?.UserNum==userod.UserNum;
		}

		private static void Set(Userod userod,string assignment) {
			DataCore.NonQ("UPDATE userod SET "+assignment+" WHERE UserNum="+POut.Long(userod.UserNum));
		}

		[TestMethod]
		public void AdminWithoutPassword_IsLetIn_OnlyWhileNoAdministratorHasAWayIn() {
			Userod userodBlank=NewAdmin();
			Userod userodOther=NewAdmin();
			Userod userodCentral=NewAdmin(actionFill:x => x.UserNumCEMT=700001);
			Userod userodStaff=AccessRig.NewUser("Synthetic-1");
			Userod userodStaffBlank=AccessRig.NewUser("");
			string hash=Authentication.GenerateLoginDetailsSHA512("Synthetic-1").ToString();
			using PrefsFor prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"0"),(PrefName.DomainLoginPath,"LDAP://DC=example,DC=local"));
			AccessAnswersTests.WithPasswords(() => {
				Assert.IsTrue(IsLetIn(userodBlank));
				Set(userodBlank,"Password='None$$'");
				Assert.IsTrue(IsLetIn(userodBlank));
				Assert.IsFalse(IsLetIn(userodStaffBlank),"No administrator.");
				Assert.IsFalse(IsLetIn(userodStaff));
				Assert.IsFalse(IsLetIn(userodCentral),"A central user, in a practice.");
				Assert.IsTrue(IsLetIn(userodCentral,isCentralManager:true),"The same in the Central Manager.");
				Set(userodBlank,"IsHidden=1");
				Assert.IsFalse(IsLetIn(userodBlank),"Hidden.");
				Set(userodBlank,"IsHidden=0,FailedAttempts=5,DateTFail=NOW()");
				Assert.IsFalse(IsLetIn(userodBlank),"Locked.");
				Set(userodBlank,"FailedAttempts=0,DateTFail='0001-01-01'");
				RemotingClient.MiddleTierRole=MiddleTierRole.ServerMT;
				try {
					Assert.IsNull(Userods.GetAdminWithoutPassword(userodBlank.UserName),"The Middle Tier's server.");
				}
				finally {
					RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
				}
				//Another administrator with a password this program reads.
				Set(userodOther,"Password='"+POut.String(hash)+"'");
				Assert.IsFalse(IsLetIn(userodBlank));
				Set(userodOther,"FailedAttempts=5,DateTFail=NOW()");
				Assert.IsFalse(IsLetIn(userodBlank),"Locked for five minutes, they still have a password.");
				Set(userodOther,"IsHidden=1");
				Assert.IsTrue(IsLetIn(userodBlank),"A hidden one has no way in.");
				Set(userodOther,"IsHidden=0,Password='text'");
				Assert.IsTrue(IsLetIn(userodBlank),"Nor one whose password cannot be read.");
				Set(userodOther,"Password='',DomainUser='guid\\\\jsmith'");
				Assert.IsTrue(IsLetIn(userodBlank),"Nor one with a Windows account, while domain login is off.");
				ScratchDb.SetPrefRaw("DomainLoginEnabled","1");
				Assert.IsFalse(IsLetIn(userodBlank),"Domain login is on.");
				Set(userodOther,"DomainUser='guid\\\\'");
				Assert.IsTrue(IsLetIn(userodBlank),"The domain's identifier without a name is no Windows account.");
				StringAssert.Contains(DatabaseMaintenances.UserodWithoutPassword(false,DbmMode.Check),userodOther.UserName);
				Set(userodOther,"DomainUser=''");
				Set(userodCentral,"Password='"+POut.String(hash)+"'");
				Assert.IsTrue(IsLetIn(userodBlank),"A central user does not count in a practice.");
				Assert.IsFalse(IsLetIn(userodBlank,isCentralManager:true));
			},userodStaff);
			Set(userodBlank,"FailedAttempts=0,DateTFail='0001-01-01',DomainUser=''");
		}

		[TestMethod]
		public void AdminWithoutPassword_MustChooseOne_AndThenTheDoorIsClosed() {
			Userod userodBlank=NewAdmin();
			Userod userodOther=NewAdmin();
			Userod userodStaff=AccessRig.NewUser("Synthetic-1");
			string hash=Authentication.GenerateLoginDetailsSHA512("Synthetic-5").ToString();
			AccessAnswersTests.WithPasswords(() => {
				PasswordResetStatus Choose(Userod userod,NewPassword? newPassword) {
					Security.CurUser=userod;
					return UserLogOn.ResetPasswordIfRequired(userod,() => newPassword,out _,isAdminWithoutPassword:true);
				}
				long securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
				Userod userod=Userods.GetAdminWithoutPassword(userodBlank.UserName);
				Assert.IsFalse(userod.IsPasswordResetRequired,"Nobody asked for a change.");
				Assert.AreEqual(PasswordResetStatus.Cancelled,Choose(userod,null));
				Assert.AreEqual(PasswordResetStatus.NotSaved,Choose(userod,new NewPassword { Container=Authentication.GenerateLoginDetailsSHA512("") }),"A blank one.");
				Assert.AreEqual("",AccessRig.UserValue("Password",userod.UserNum));
				Assert.AreEqual(0,AccessRig.LogTexts(securityLogNum).Count);
				Assert.IsTrue(IsLetIn(userodBlank),"Nothing has changed.");
				RemotingClient.MiddleTierRole=MiddleTierRole.ServerMT;
				try {
					Assert.ThrowsExactly<ApplicationException>(() => Userods.SetPasswordOfAdminWithoutPassword(userod,Typed("Synthetic-5").Container,true),"Over the Middle Tier.");
				}
				finally {
					RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
				}
				Assert.AreEqual("",AccessRig.UserValue("Password",userod.UserNum));
				//Two at the same moment: both are asked, the first saves.
				Userod userodSecond=Userods.GetAdminWithoutPassword(userodOther.UserName);
				Assert.IsNotNull(userodSecond);
				Assert.AreEqual(PasswordResetStatus.Changed,Choose(userod,Typed("Synthetic-5")));
				Assert.AreEqual(PasswordResetStatus.NotSaved,Choose(userodSecond,Typed("Synthetic-6")));
				Assert.AreEqual("",AccessRig.UserValue("Password",userodSecond.UserNum));
				Assert.IsFalse(IsLetIn(userodOther));
				Assert.IsFalse(IsLetIn(userodBlank));
				Assert.IsNotNull(Userods.CheckUserAndPassword(userodBlank.UserName,"Synthetic-5",isEcw:false));
				CollectionAssert.AreEqual(new[] { "User '"+userodBlank.UserName+"' logged on without a password, because no administrator had one, and has now set one" },
					AccessRig.LogTexts(securityLogNum));
			},userodStaff);
		}

		[TestMethod]
		public void NobodyHasAPassword_OnlyInANewDatabaseTheFirstAdministratorLogsOnAsTheyAre() {
			Userod userodFirst=AccessAnswersTests.NewFirstAdmin();
			Userod userodOther=NewAdmin();
			Userod userodStaff=AccessRig.NewUser("");
			AccessAnswersTests.InANewDatabase(() => {
				void AssertIsNew(bool isNew,string reason) {
					Assert.AreEqual(isNew ? userodFirst.UserNum : 0,Userods.GetFirstSecurityAdminUserNumNoPasswordNoCache(),reason);
					Assert.AreEqual(isNew,Userods.CheckUserAndPassword(userodFirst.UserName,"",isEcw:false,hasExceptions:false)!=null,reason);
					Assert.AreEqual(!isNew,IsLetIn(userodFirst),reason);
					Assert.IsTrue(IsLetIn(userodFirst,isCentralManager:true),"The Central Manager always asks for a password. "+reason);
					Assert.IsTrue(IsLetIn(userodOther),reason);
					string listed=DatabaseMaintenances.UserodWithoutPassword(false,DbmMode.Check);
					Assert.AreEqual(!isNew,listed.Contains(userodFirst.UserName),reason);
					StringAssert.Contains(listed,userodOther.UserName);
				}
				AssertIsNew(true,"New.");
				Set(userodStaff,"DomainUser='guid\\\\jsmith'");
				AssertIsNew(false,"A user has a Windows account.");
				Set(userodStaff,"DomainUser='guid\\\\'");
				AssertIsNew(true,"The domain's identifier without a name is no Windows account.");
				Set(userodStaff,"DomainUser='guid\\\\jsmith',IsHidden=1");
				AssertIsNew(true,"A hidden user does not count.");
				ScratchDb.SetPrefRaw("DomainLoginEnabled","1");
				AssertIsNew(false,"Domain login is on, also before its path is entered.");
				ScratchDb.SetPrefRaw("DomainLoginEnabled","0");
				AssertIsNew(true,"Domain login is off again.");
				AccessAnswersTests.AddPatient();
				AssertIsNew(false,"There is a patient.");
			});
			DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE UserNum="+POut.Long(userodFirst.UserNum));
		}
		#endregion An administrator without a password, when no administrator has a way to log on

		#region Badges (3)
		private static List<string?> Send(BadgeSwipe badgeSwipe,SetTime setTime,string characters,int millisecondsBetween) {
			List<string?> listNumbers=new List<string?>();
			foreach(char character in characters) {
				setTime.Now=setTime.Now.AddMilliseconds(millisecondsBetween);
				listNumbers.Add(badgeSwipe.Add(character));
			}
			return listNumbers;
		}

		[TestMethod]
		public void Swipe_IsEightDigitsAsFastAsTheReader() {
			SetTime setTime=new SetTime { Now=new DateTimeOffset(2026,12,23,8,0,0,TimeSpan.Zero) };
			BadgeSwipe badgeSwipe=new BadgeSwipe(setTime);
			CollectionAssert.AreEqual(new string?[] { null,null,null,null,null,null,null,"00012345" },Send(badgeSwipe,setTime,"00012345",15));
			setTime.Now=setTime.Now.AddSeconds(2);
			Assert.AreEqual("00067890",Send(badgeSwipe,setTime,"00067890",15).Last(),"The next card.");
			setTime.Now=setTime.Now.AddSeconds(2);
			Assert.IsTrue(Send(badgeSwipe,setTime,"0001234567",200).TrueForAll(x => x==null),"Typed by hand.");
			setTime.Now=setTime.Now.AddSeconds(2);
			Assert.IsTrue(Send(badgeSwipe,setTime,"0001x2345",15).TrueForAll(x => x==null),"Not a card.");
		}

		[TestMethod]
		public void EditUser_ACardSwipedInTheBadgeBox_ReplacesWhatWasThere() {
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.BadgeId="345");
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(userod);
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				Control textBadgeId=AccessRig.Get<Control>(formUserEdit,"textBadgeId");
				foreach(char character in "00012345") {
					KeyPressEventArgs keyPressEventArgs=new KeyPressEventArgs(character);
					AccessRig.Call(formUserEdit,"textBadgeId_KeyPress",textBadgeId,keyPressEventArgs);
					if(!keyPressEventArgs.Handled) {
						textBadgeId.Text+=character;//as the box does
					}
				}
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			Assert.AreEqual("00012345",AccessRig.UserValue("BadgeId",userod.UserNum));
		}
		#endregion Badges (3)

		#region Old Audit Trail entries (4)
		[TestMethod]
		public void LastDateDeletable_IsBeforeTheLastTwelveMonths() {
			SetTime setTime=new SetTime();
			foreach((string now,string expected) in new[] { ("2026-12-23 00:00","2025-12-22"),("2026-12-23 23:59","2025-12-22"),("2028-02-29 12:00","2027-02-27"),
				("2027-01-01 08:00","2025-12-31") })
			{
				setTime.Now=DateTimeOffset.Parse(now+" +00:00",System.Globalization.CultureInfo.InvariantCulture);
				Assert.AreEqual(expected,SecurityLogs.GetLastDateDeletable(setTime).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),now);
			}
		}

		[TestMethod]
		public void DatabaseTime_IsTheServersClock() {
			TimeSpan timeSpan=DatabaseTime.Instance.GetLocalNow().DateTime-PIn.DateT(DataCore.GetScalar("SELECT NOW()"));
			Assert.IsTrue(Math.Abs(timeSpan.TotalSeconds)<5,timeSpan.ToString());
		}
		#endregion Old Audit Trail entries (4)

		#region Central users (1)
		private static NewPassword Typed(string password) {
			return new NewPassword { Container=Authentication.GenerateLoginDetailsSHA512(password),IsStrong=true,Typed=password };
		}

		[TestMethod]
		public void CentralUser_ChangesAStartPasswordInTheCentralManager() {
			Userod userod=AccessRig.NewUser("Synthetic-1",x => { x.UserNumCEMT=1; x.IsPasswordResetRequired=true; });
			Assert.AreEqual(PasswordResetStatus.ChangeInCentralManager,
				UserLogOn.ResetPasswordIfRequired(userod,() => throw new AssertFailedException("Asked."),out string message));
			StringAssert.Contains(message,"Central Manager");
			Assert.AreEqual(PasswordResetStatus.Changed,UserLogOn.ResetPasswordIfRequired(userod,() => Typed("Synthetic-2"),out message,isCentralManager:true),message);
			Userod userodDb=Userods.GetUserNoCache(userod.UserNum);
			Assert.IsTrue(Authentication.CheckPassword(userodDb,"Synthetic-2"));
			Assert.IsFalse(userodDb.IsPasswordResetRequired);
		}

		[TestMethod]
		public void CentralUsersSync_BringsThePasswordAndWhetherItMustBeChanged() {
			long userNumCemt=900000+AccessRig.MaxNum("userod","UserNum");
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.UserNumCEMT=userNumCemt);
			Userod userodCentral=Userods.GetUserNoCache(userod.UserNum);
			foreach(bool isResetRequired in new[] { true,false }) {
				userodCentral.SetPassword(Authentication.GenerateLoginDetailsSHA512("Synthetic-"+isResetRequired));
				userodCentral.IsPasswordResetRequired=isResetRequired;
				Userods.UpdateCEMT(userodCentral);
				Userod userodDb=Userods.GetUserNoCache(userod.UserNum);
				Assert.IsTrue(Authentication.CheckPassword(userodDb,"Synthetic-"+isResetRequired));
				Assert.AreEqual(isResetRequired,userodDb.IsPasswordResetRequired);
			}
		}
		#endregion Central users (1)
	}
}
