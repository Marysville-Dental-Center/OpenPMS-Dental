// THREE-SETTINGS (docs/specs/settings-made-to-work.md, section 1; owner, 2026-12-24: "Yes, tick it for them"): fork migration step 2026122410 ticks Show Site once where Public
// Health is on and a patient who is not deleted has a site, and nowhere else; a practice that takes the tick away keeps it so. The scratch databases are named titsite_<run> and
// dropped afterwards. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class TitleBarShowSiteStepTests {
		private const long LEVEL=2026122410;

		[TestMethod]
		public void Step_IsTheSqlFile_AndTheReadmeNamesIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122410_title_bar_show_site.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			Assert.AreEqual(1,step.ListStatements.Count);
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| 2026122410 | `db/migrations/"+step.FileName+"`");
			Assert.AreEqual(4,(int)PatientStatus.Deleted,"The step's number.");
		}

		[TestMethod]
		public void ANewDatabase_HasTheBoxOff() {
			string initSql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")));
			StringAssert.Contains(initSql,"('TitleBarShowSite','0',");
			StringAssert.Contains(initSql,"2026122401,2026122410'","regenerate db/init/new-database.sql");
		}

		///<summary>What the step makes of the box: hidden, PatStatus, site of the patient, description, the value before.</summary>
		[TestMethod]
		public void Step_TicksTheBox_OnlyWhereSitesAreUsed() {
			WithDatabase(() => {
				foreach((string hidden,int patStatus,long siteNum,string description,string before,string after) in new[] {
					("0",0,1L,"Example School","0","1"),("0",3,1L,"Example School","0","1"),("",2,1L,"Example School","0","1"),//archived; blank reads as off
					("1",0,1L,"Example School","0","0"),//Public Health is off
					("0",4,1L,"Example School","0","0"),//deleted
					("0",0,0L,"Example School","0","0"),//no patient has a site
					("0",0,2L,"Example School","0","0"),//the site is gone
					("0",0,1L,"","0","0"),//nothing was shown
					("0",0,1L,"Example School","1","1"),
				}) {
					string row=hidden+"|"+patStatus+"|"+siteNum+"|"+description+"|"+before;
					Fill(hidden,patStatus,siteNum,description,before);
					ForkMigrationContext context=Apply();
					Assert.AreEqual(after,Box(),row);
					Assert.AreEqual(before==after ? 0 : 1,context.ListChanges.Count,row);
					Assert.AreEqual(hidden,DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='EasyHidePublicHealth'"),row);
				}
			});
		}

		[TestMethod]
		public void APracticeThatTakesTheTickAway_KeepsItSo() {
			WithDatabase(() => {
				Fill("0",0,1,"Example School","0");
				Assert.AreEqual(1,Apply().ListChanges.Count);
				Assert.AreEqual(0,Apply().ListChanges.Count,"Cut off before its level was recorded, and run again.");
				DataCore.NonQ("UPDATE preference SET ValueString='2026122401,2026122410' WHERE PrefName='ForkMigrationsApplied'");//as the runner records it
				DataCore.NonQ("UPDATE preference SET ValueString='0' WHERE PrefName='TitleBarShowSite'");
				Assert.AreEqual(0,Apply().ListChanges.Count,"Run again by hand.");
				Assert.AreEqual("0",Box());
			});
		}

		private static void WithDatabase(Action action) {
			string? skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database="titsite_"+DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+Environment.ProcessId+"_"+Guid.NewGuid().ToString("N").Substring(0,6);
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"CREATE DATABASE `"+database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			}
			try {
				TestDb.Connect(database);
				DataCore.NonQ("CREATE TABLE preference (PrefName varchar(255) NOT NULL,ValueString text NOT NULL,PrefNum bigint(20) NOT NULL AUTO_INCREMENT,"
					+"Comments text,PRIMARY KEY (PrefNum)) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3");
				DataCore.NonQ("CREATE TABLE patient (PatNum bigint(20) NOT NULL AUTO_INCREMENT,PatStatus tinyint(3) unsigned NOT NULL,SiteNum bigint(20) NOT NULL,PRIMARY KEY (PatNum)) ENGINE=MyISAM");
				DataCore.NonQ("CREATE TABLE site (SiteNum bigint(20) NOT NULL,Description varchar(100) NOT NULL,PRIMARY KEY (SiteNum)) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3");
				action();
			}
			finally {
				using(MySqlConnection connection=TestDb.OpenServer()) {
					TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+database+"`");
				}
			}
		}

		private static void Fill(string hidden,int patStatus,long siteNum,string description,string before) {
			foreach(string table in new[] { "preference","patient","site" }) {
				DataCore.NonQ("DELETE FROM "+table);
			}
			DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES ('TitleBarShowSite','"+before+"'),('EasyHidePublicHealth','"+hidden+"'),('TitleBarShowSpecialty','0'),"
				+"('ForkMigrationsApplied','2026122401')");
			DataCore.NonQ("INSERT INTO patient (PatStatus,SiteNum) VALUES ("+patStatus+","+siteNum+"),(0,0)");
			DataCore.NonQ("INSERT INTO site (SiteNum,Description) VALUES (1,'"+description+"')");
		}

		private static ForkMigrationContext Apply() {
			ForkMigrationContext context=new ForkMigrationContext(DataCore.GetScalar("SELECT DATABASE()"));
			GetStep().Apply(context);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='TitleBarShowSpecialty'"));
			return context;
		}

		private static string Box() {
			return DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='TitleBarShowSite'");
		}

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}
	}
}
