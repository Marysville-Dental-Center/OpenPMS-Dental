// Three ways to a setting of the practice that did not ask for Setup (docs/specs/api-preferences.md, section 6, bugs 27 to 29). On this run's scratch database (ScratchDb); made-up values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Microsoft365;

namespace ODOPTSTests {
	[TestClass]
	public class SettingsWithoutSetupTests {
		private string _serverBefore="";
		private string _folderBefore="";

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_serverBefore=ScratchDb.GetPrefRaw(nameof(PrefName.NistTimeServerUrl))??"";
			_folderBefore=ScratchDb.GetPrefRaw(nameof(PrefName.AutoImportFolder))??"";
		}

		[TestCleanup]
		public void TestCleanup() {
			ScratchDb.SetPrefRaw(nameof(PrefName.NistTimeServerUrl),_serverBefore);
			ScratchDb.SetPrefRaw(nameof(PrefName.AutoImportFolder),_folderBefore);
			Prefs.RefreshCache();
		}

		private static void SignIn(params EnumPermType[] arrayPermTypes) {
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(arrayPermTypes));
		}

		#region 27, Time Synchronization
		///<summary>The window after a valid measurement of another server. Returns the messages.</summary>
		private static List<string> Measure() {
			ScratchDb.SetPrefRaw(nameof(PrefName.NistTimeServerUrl),"time.example.com");
			Prefs.RefreshCache();
			return AccessRig.Run(() => {
				using FormEhrTimeSynch formEhrTimeSynch=new FormEhrTimeSynch();
				AccessRig.Get<Control>(formEhrTimeSynch,"textNistUrl").Text="other.example.com";
				AccessRig.Call(formEhrTimeSynch,"ShowMeasurement",new TimeSyncMeasurement { NtpResult=new NtpResult { Status=EnumNtpResult.Valid,Server="other.example.com" },
					DateTimeLocal=new DateTime(2026,1,5,9,0,0),DateTimeServer=new DateTime(2026,1,5,9,0,0),DateTimeNtp=new DateTime(2026,1,5,9,0,1) });
				Assert.AreEqual("09:00:01.000 AM",AccessRig.Get<Control>(formEhrTimeSynch,"textNistTime").Text,"It shows what it measured.");
			});
		}

		[TestMethod]
		public void TimeSynchronization_WithoutSetup_MeasuresAndSavesNothing() {
			SignIn(EnumPermType.AppointmentsModule);
			CollectionAssert.AreEqual(new List<string>(),Measure());
			Assert.AreEqual("time.example.com",ScratchDb.GetPrefRaw(nameof(PrefName.NistTimeServerUrl)));
		}

		[TestMethod]
		public void TimeSynchronization_WithSetup_KeepsTheServerThatAnswered() {
			SignIn(EnumPermType.Setup);
			CollectionAssert.AreEqual(new List<string>(),Measure());
			Assert.AreEqual("other.example.com",ScratchDb.GetPrefRaw(nameof(PrefName.NistTimeServerUrl)));
		}
		#endregion 27, Time Synchronization

		#region 28, the alert of a mailbox
		[TestMethod]
		public void MailboxAlert_AsksSetup_ButForTheUsersOwnAddress() {
			string source=ScratchDb.ReadRepoFile("OpenPmsDental","Main Modules","FormOpenDental.cs").Replace("\r\n","\n");
			int index=source.IndexOf("case FormType.FormEmailAddresses:",StringComparison.Ordinal);
			string sourceCase=source.Substring(index,source.IndexOf("break;",index,StringComparison.Ordinal)-index);
			int indexOwn=sourceCase.IndexOf("Microsoft365Session.IsSignInAlertFor(alertItem,EmailAddresses.GetForUserDb(Security.CurUser.UserNum))",StringComparison.Ordinal);
			int indexSetup=sourceCase.IndexOf("if(!Security.IsAuthorized(EnumPermType.Setup)) {\n\t\t\t\t\t\treturn;",StringComparison.Ordinal);
			int indexWindow=sourceCase.IndexOf("new FormEmailAddresses()",StringComparison.Ordinal);
			Assert.IsTrue(0<=indexOwn && indexOwn<indexSetup && indexSetup<indexWindow,"The user's own address, then Setup, then the window: "+sourceCase);
		}

		[TestMethod]
		public void MailboxAlert_IsOfOneAddress() {
			AlertItem alertItem=new AlertItem { Description="The following email address needs to sign in to Microsoft 365 again: front@example.com" };
			Assert.IsTrue(Microsoft365Session.IsSignInAlertFor(alertItem,new EmailAddress { EmailUsername="Front@example.com" }));
			Assert.IsFalse(Microsoft365Session.IsSignInAlertFor(alertItem,new EmailAddress { EmailUsername="nt@example.com" }));
			Assert.IsFalse(Microsoft365Session.IsSignInAlertFor(alertItem,new EmailAddress { EmailUsername="" }));
			Assert.IsFalse(Microsoft365Session.IsSignInAlertFor(alertItem,null));
		}
		#endregion 28, the alert of a mailbox

		#region 29, the folder of automatic import
		[TestMethod]
		[DataRow("",false,true,DisplayName="No default: anybody")]
		[DataRow(@"C:\Import",false,false,DisplayName="A default is there: not without Setup")]
		[DataRow(@"C:\Import",true,true,DisplayName="A default is there: with Setup")]
		public void ImportFolder_ADefaultThatIsThere_IsReplacedWithSetupOnly(string folder,bool hasSetup,bool isOffered) {
			SignIn(hasSetup ? EnumPermType.Setup : EnumPermType.ImagingModule);
			ScratchDb.SetPrefRaw(nameof(PrefName.AutoImportFolder),folder);
			Prefs.RefreshCache();
			Assert.AreEqual(isOffered,ControlImages.CanSetImportDefault());
		}

		[TestMethod]
		public void ImportFolder_TheQuestionFollowsTheRule() {
			string source=ScratchDb.ReadRepoFile("OpenPmsDental","Main Modules","ControlImages.cs").Replace("\r\n","\n");
			StringAssert.Contains(source,"if(textImportAuto.Text==\"\" && CanSetImportDefault()){\n\t\t\t\tif(MsgBox.Show(this,MsgBoxButtons.YesNo,\"Set as default?\")){");
		}
		#endregion 29, the folder of automatic import
	}
}
