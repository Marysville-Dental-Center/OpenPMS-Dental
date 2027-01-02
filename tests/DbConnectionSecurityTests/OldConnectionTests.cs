// MOVE-PRACTICE (docs/specs/move-an-existing-practice.md, section 4.3): the connection of a version before 1.0 is kept for the way back, for administrators only, and goes in time. Throwaway certificates in a store of the
// test's own; nothing of this computer's settings is touched.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class OldConnectionTests {
		private sealed class Clock:TimeProvider {
			public DateTimeOffset Now=new DateTimeOffset(2027,1,8,18,0,0,TimeSpan.Zero);
			public override DateTimeOffset GetUtcNow() {
				return Now;
			}
		}

		private string _folder;
		private string _config;
		private string _caCopy;
		private string _caOld;
		private Clock _clock;
		private ClientCertificateTestStore _store;
		private string _thumbprintOld;
		private string _thumbprintNew;
		private string _pfxNew;

		///<summary>A computer with a version before 1.0: a database, a password in the file, an office CA, and a certificate that the tool imported.</summary>
		[TestInitialize]
		public void SetUp() {
			_folder=TestHelpers.NewTempFolder();
			_caCopy=DbConnectionConfig.GetOfficeCaCopyPath(Path.Combine(_folder,"program"));
			_config=TestHelpers.WriteConfig(_folder,"ComputerName",TestHelpers.NETWORK_HOST,"Database","opendental","User","opmsd");
			_clock=new Clock();
			OldConnection.TimeProviderForTests=_clock;
			OldConnection.FuncGetReleaseForTests=() => "1.0.5";
			_store=new ClientCertificateTestStore();
			ClientCertificateStore.ActionAfterKeysStoredForTests=x => _store.TrackKeys(x);
			ClientCertificateStore.StoreNameForTests=_store.Name;
			string pfxOld=_store.WritePfx(_folder,TestKeyKind.CngRsa,out _thumbprintOld);
			DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(new DbSettingsRequest() { Auth=DbSettingsAuth.Certificate,CaFile=TestHelpers.WriteCaPem(_folder,"old-ca.pem"),PfxFile=pfxOld,PfxPassword=_store.Password },_config,_caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			_caOld=File.ReadAllText(_caCopy);
			//A password beside it, as an older file can have one: it must never be seen again.
			string text=System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(_config),"<Password>[^<]*</Password>|<Password ?/>","");
			File.WriteAllText(_config,text.Replace("</DatabaseConnection>","<Password>"+TestHelpers.SECRET+"</Password></DatabaseConnection>"));
			_pfxNew=_store.WritePfx(Directory.CreateDirectory(Path.Combine(_folder,"new")).FullName,TestKeyKind.CngRsa,out _thumbprintNew);
		}

		[TestCleanup]
		public void CleanUp() {
			OldConnection.TimeProviderForTests=null;
			OldConnection.FuncGetReleaseForTests=null;
			ClientCertificateStore.ActionAfterKeysStoredForTests=null;
			ClientCertificateStore.StoreNameForTests=null;
			_store.Dispose();
			TestHelpers.DeleteFolder(_folder);
			ClientCertificateTestStore.AssertCleanedUp();
		}

		private DbSettingsResult Save(bool isOldKept,string password=null) {
			return DbSettingsRunner.Apply(new DbSettingsRequest() { IsDatabaseRemoved=true,IsOldKept=isOldKept,CaFile=TestHelpers.WriteCaPem(_folder,"new-ca.pem"),PfxFile=_pfxNew,PfxPassword=password??_store.Password },_config,_caCopy);
		}

		private string FolderKept => OldConnection.GetFolder(_caCopy);

		[TestMethod]
		public void Save_KeepsTheOldConnection_AndItsCertificate_ForAdministratorsOnly() {
			byte[] arrayBefore=File.ReadAllBytes(_config);
			DbSettingsResult dbSettingsResult=Save(isOldKept:true);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			StringAssert.Contains(dbSettingsResult.Message,"It was kept for going back (connect.cmd /back), readable by administrators only, until 2027-02-0");
			Assert.IsFalse(dbSettingsResult.Message.Contains(TestHelpers.SECRET));
			Assert.IsFalse(File.ReadAllText(_config).Contains(TestHelpers.SECRET));
			CollectionAssert.AreEqual(arrayBefore,File.ReadAllBytes(Path.Combine(FolderKept,"FreeDentalConfig.xml")));
			Assert.AreEqual(_caOld,File.ReadAllText(Path.Combine(FolderKept,"office-ca.pem")));
			CollectionAssert.AreEquivalent(new[] { _thumbprintOld,_thumbprintNew },_store.GetThumbprints(),"The version before needs its certificate.");
			//Nobody but SYSTEM and Administrators, and the account of this test where it isn't one of them.
			SecurityIdentifier securityIdentifierUser=WindowsIdentity.GetCurrent().User;
			foreach(FileSystemSecurity fileSystemSecurity in Directory.GetFiles(FolderKept).Select(x => (FileSystemSecurity)new FileInfo(x).GetAccessControl()).Append(new DirectoryInfo(FolderKept).GetAccessControl())) {
				Assert.IsTrue(fileSystemSecurity.AreAccessRulesProtected);
				foreach(FileSystemAccessRule fileSystemAccessRule in fileSystemSecurity.GetAccessRules(true,true,typeof(SecurityIdentifier))) {
					SecurityIdentifier securityIdentifier=(SecurityIdentifier)fileSystemAccessRule.IdentityReference;
					Assert.IsTrue(securityIdentifier.IsWellKnown(WellKnownSidType.LocalSystemSid) || securityIdentifier.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)
						|| (!OfficeCaFile.IsElevated() && securityIdentifier.Equals(securityIdentifierUser)),securityIdentifier.Value);
				}
			}
			//connect.cmd saves once more after the setup: there is no old connection any more, and what is kept stays.
			dbSettingsResult=Save(isOldKept:true);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			CollectionAssert.AreEqual(arrayBefore,File.ReadAllBytes(Path.Combine(FolderKept,"FreeDentalConfig.xml")));
		}

		///<summary>Without the switch, as in the window and by /removedatabase alone, nothing is kept, and the certificate goes as before.</summary>
		[TestMethod]
		public void WithoutTheSwitch_NothingIsKept() {
			DbSettingsResult dbSettingsResult=Save(isOldKept:false);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.IsFalse(Directory.Exists(FolderKept));
			CollectionAssert.AreEqual(new[] { _thumbprintNew },_store.GetThumbprints());
		}

		[TestMethod]
		public void ASaveThatFails_LeavesNoCopy_AndTheOldSettings() {
			byte[] arrayBefore=File.ReadAllBytes(_config);
			DbSettingsResult dbSettingsResult=Save(isOldKept:true,password:"wrong");
			Assert.AreNotEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode);
			Assert.IsFalse(Directory.Exists(FolderKept));
			CollectionAssert.AreEqual(arrayBefore,File.ReadAllBytes(_config));
			CollectionAssert.AreEqual(new[] { _thumbprintOld },_store.GetThumbprints());
		}

		///<summary>30 days or the next release, whichever is first; then the certificate goes too, and no message has anything of the content.</summary>
		[TestMethod]
		public void WhatIsKept_GoesInTime() {
			foreach(string way in new[] { "days","release","note","clock" }) {
				if(way!="days") {
					//Back to the old settings, as if it began anew.
					TestHelpers.DeleteFolder(_folder);
					_store.Dispose();
					SetUp();
				}
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,Save(isOldKept:true).ExitCode);
				_clock.Now=_clock.Now.AddDays(29.9);
				DbSettingsResult dbSettingsResult=OldConnection.ForgetWhenDue(_config,_caCopy);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
				Assert.IsTrue(OldConnection.IsKept(_caCopy),way+dbSettingsResult.Message);
				switch(way) {
					case "days": _clock.Now=_clock.Now.AddDays(0.2); break;
					case "release": OldConnection.FuncGetReleaseForTests=() => "1.0.6"; break;
					case "note": File.Delete(Path.Combine(FolderKept,OldConnection.NOTE_FILE_NAME)); break;
					default: _clock.Now=_clock.Now.AddDays(-400); break;
				}
				dbSettingsResult=OldConnection.ForgetWhenDue(_config,_caCopy);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
				StringAssert.StartsWith(dbSettingsResult.Message,"The old connection was deleted: ");
				Assert.IsFalse(Directory.Exists(FolderKept),way);
				CollectionAssert.AreEqual(new[] { _thumbprintNew },_store.GetThumbprints(),way);
				Assert.AreEqual("No old connection is kept here.",OldConnection.ForgetWhenDue(_config,_caCopy).Message);
			}
		}

		///<summary>The first step back: the certificate of the new server goes, the old one stays, and so does the copy, which the script puts back after the version before is installed.</summary>
		[TestMethod]
		public void GoingBack_TakesTheNewCertificateOut_AndCanBeRepeated() {
			Assert.AreEqual(DbSettingsRunner.EXIT_REFUSED,OldConnection.BeginGoingBack(_caCopy).ExitCode,"Nothing is kept yet.");
			CollectionAssert.AreEqual(new[] { _thumbprintOld },_store.GetThumbprints());
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,Save(isOldKept:true).ExitCode);
			for(int i=0;i<2;i++) {
				DbSettingsResult dbSettingsResult=OldConnection.BeginGoingBack(_caCopy);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
				CollectionAssert.AreEqual(new[] { _thumbprintOld },_store.GetThumbprints());
				Assert.IsTrue(OldConnection.IsKept(_caCopy));
			}
			//What the copy has is a whole set of settings of the version before: put back, they are as they were.
			foreach(string name in new[] { "office-ca.pem","imported-client-certificate.txt" }) {
				File.Copy(Path.Combine(FolderKept,name),Path.Combine(Path.GetDirectoryName(_caCopy),name),true);
			}
			File.Copy(Path.Combine(FolderKept,"FreeDentalConfig.xml"),_config,true);
			Assert.IsTrue(DbSettingsRunner.HasDatabase(_config));
			Assert.AreEqual(_thumbprintOld,DbConnectionConfig.ReadFile(_config).ClientCertThumbprint);
			Assert.AreEqual(_thumbprintOld,ImportedCertificateRecord.Read(ImportedCertificateRecord.GetPath(_caCopy)));
		}

		[TestMethod]
		public void TheSwitches_GoOnlyWhereTheyBelong() {
			Assert.IsTrue(DbSettingsArgs.Parse(new[] { "/silent","/removedatabase","/keepold" }).IsOldKept);
			Assert.IsTrue(DbSettingsArgs.Parse(new[] { "/silent","/forgetold","/log=C:\\x.log" }).IsOldForgotten);
			Assert.IsTrue(DbSettingsArgs.Parse(new[] { "/silent","/goback" }).IsGoingBack);
			Assert.IsTrue(DbSettingsArgs.Parse(new[] { "/silent","/connect","/keepold","/apiaddress=pms.example.com","/ca=a.pem","/pfx=b.pfx","/secretsfile=c.txt" }).IsOldKept);
			foreach(string switches in new[] { "/forgetold","/goback","/silent /forgetold /goback","/silent /goback /removedatabase","/silent /forgetold /apioff","/check /keepold","/silent /goback /keepold" }) {
				Assert.AreEqual(DbSettingsRunner.EXIT_BAD_ARGS,Assert.ThrowsExactly<DbSettingsException>(() => DbSettingsArgs.Parse(switches.Split(' ')),switches).ExitCode);
			}
		}
	}
}
