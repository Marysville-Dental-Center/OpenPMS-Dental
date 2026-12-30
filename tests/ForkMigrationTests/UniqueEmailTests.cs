// Package UNIQUE-EMAIL (docs/specs/unique-patient-email.md; owner, 2026-12-05): the schema step 2026120501 and its "-- check:" line, the
// verifier's two definitions of the patient portal column, the rule's comparisons and texts, and the Reports > Lists entry. The database
// tests use a scratch database with only the tables they need (test_..._uniqueemail_*); synthetic rows only. Skipped (inconclusive) when the
// local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class UniqueEmailTests {
		private const string STEP_FILE="2026120501_patient_email_unique.sql";
		private const string PATIENT_START="CREATE TABLE `patient` (\n  `PatNum` bigint(20) NOT NULL,\n  `PatStatus` tinyint(3) unsigned NOT NULL DEFAULT 0,\n"
			+"  `Email` varchar(100) DEFAULT '',\n";
		private const string PATIENT_END="  PRIMARY KEY (`PatNum`),\n  UNIQUE KEY `portal_active_email_uniq` (`_portal_active_email`)\n) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3;\n";

		private static SqlForkMigrationStep ReadStep() {
			string path=TestDb.FindRepoFile(Path.Combine("db","migrations",STEP_FILE));
			return new SqlForkMigrationStep(STEP_FILE,File.ReadAllText(path,new UTF8Encoding(false)));
		}

		[TestMethod]
		public void Step_IsThreeStatements_GuardedByItsCheck() {
			SqlForkMigrationStep step=ReadStep();
			Assert.AreEqual(SchemaVerifier.PortalActiveEmailStepLevel,step.Level);
			Assert.AreEqual(PatientEmailRule.STEP_LEVEL,step.Level.ToString());
			Assert.AreEqual(3,step.ListStatements.Count);
			Assert.IsTrue(step.ListStatements.All(x => x.Contains(SchemaVerifier.PortalActiveEmailColumn)));
			StringAssert.Contains(step.ListStatements[0],SchemaVerifier.PortalActiveEmailColumnDefinition);
			StringAssert.Contains(step.ListStatements[1],"MODIFY COLUMN `_portal_active_email` "+SchemaVerifier.PortalActiveEmailColumnDefinition);
			StringAssert.Contains(step.ListStatements[2],"ADD UNIQUE KEY IF NOT EXISTS `"+SchemaVerifier.PortalActiveEmailIndex+"`");
			Assert.IsTrue(step.ListLogFormats.All(x => x!=null));
			Assert.IsNotNull(step.CheckQuery);
			StringAssert.StartsWith(step.CheckQuery,"SELECT p.`PatNum` FROM `patient` p");
		}

		[TestMethod]
		public void CheckLine_IsReadAsTheRulesSay() {
			Assert.IsNull(SqlForkMigrationStep.GetCheckQuery("-- no check\nSELECT 1;\n"));
			Assert.AreEqual("SELECT a FROM b",SqlForkMigrationStep.GetCheckQuery("-- check: SELECT a FROM b \r\nSELECT 1;\n"));
			foreach(string text in new[] { "-- check: SELECT 1\n-- check: SELECT 2\n","SELECT 1;\n-- check: SELECT 2\n","-- check: DELETE FROM t\n",
				"-- check: SELECT 1; SELECT 2\n" })
			{
				Assert.ThrowsExactly<FormatException>(() => SqlForkMigrationStep.GetCheckQuery(text),text);
				Assert.ThrowsExactly<ApplicationException>(() => new SqlForkMigrationStep("2026120190_bad_check.sql",text),text);
			}
			Assert.IsNull(SqlForkMigrationStep.GetCheckProblem(new List<string>()));
			Assert.AreEqual("its check found 2 row(s) that must be corrected first, so nothing was changed: 5, 7.",
				SqlForkMigrationStep.GetCheckProblem(new List<string> { "5","7" }));
			StringAssert.EndsWith(SqlForkMigrationStep.GetCheckProblem(Enumerable.Range(0,60).Select(x => x.ToString()).ToList()),"48, 49, ....");
		}

		[TestMethod]
		public void Verifier_AllowsTheEarlierDefinition_OnlyBeforeTheStep() {
			SchemaSnapshot expected=SchemaSnapshot.Parse(PATIENT_START+"  PRIMARY KEY (`PatNum`)\n) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3;\n");
			SchemaSnapshot actualNew=SchemaSnapshot.Parse(PATIENT_START+"  `_portal_active_email` "+SchemaVerifier.PortalActiveEmailColumnDefinition+",\n"
				+PATIENT_END);
			SchemaSnapshot actualBefore=SchemaSnapshot.Parse(PATIENT_START+"  `_portal_active_email` "
				+SchemaVerifier.PortalActiveEmailColumnDefinitionBeforeStep+",\n"+PATIENT_END);
			//The constants are what SHOW CREATE TABLE prints.
			Assert.AreEqual(SchemaVerifier.PortalActiveEmailColumnDefinition,actualNew.GetTable("patient").GetColumn("_portal_active_email").Definition);
			Assert.AreEqual(SchemaVerifier.PortalActiveEmailColumnDefinitionBeforeStep,
				actualBefore.GetTable("patient").GetColumn("_portal_active_email").Definition);
			foreach(List<SchemaException> listExceptions in new[] { SchemaVerifier.DocumentedExceptions,SchemaVerifier.DocumentedExceptions26_1_70,
				SchemaVerifier.DocumentedExceptions25_3_48 })
			{
				Assert.IsTrue(SchemaVerifier.Compare(expected,actualNew,listExceptions).IsMatch);
				SchemaVerifyResult resultBefore=SchemaVerifier.Compare(expected,actualBefore,listExceptions);
				Assert.IsFalse(resultBefore.IsMatch,"After the step, only the current definition.");
				Assert.AreEqual(1,resultBefore.ListMismatches.Count,resultBefore.GetReport());
				Assert.IsTrue(SchemaVerifier.Compare(expected,actualBefore,SchemaVerifier.WithBeforeStep(listExceptions)).IsMatch);
				Assert.IsTrue(SchemaVerifier.Compare(expected,actualNew,SchemaVerifier.WithBeforeStep(listExceptions)).IsMatch);
			}
		}

		[TestMethod]
		public void Addresses_CompareAsTheKeyCompares() {
			Assert.IsTrue(PatientEmailRule.AreSame("a@example.com","A@Example.COM  "));
			Assert.IsFalse(PatientEmailRule.AreSame("a@example.com"," a@example.com"),"Leading spaces count, as in the key.");
			Assert.IsFalse(PatientEmailRule.AreSame("a@example.com","b@example.com"));
			Assert.IsNull(PatientEmailRule.FindSameAmong(new List<string> { "a@example.com","","","b@example.com","" }),"Blank never clashes.");
			Assert.AreEqual(Tuple.Create(1,3),PatientEmailRule.FindSameAmong(new List<string> { "a@example.com","c@example.com","","C@example.com" }));
		}

		///<summary>The exempt statuses (owner, 2026-12-05: "allow nonpatient, deleted and archived patient") are the same in the code, the step's
		///column, its check line and the program's own query.</summary>
		[TestMethod]
		public void ExemptStatuses_AreTheSameEverywhere() {
			CollectionAssert.AreEqual(new[] { 1,3,4 },PatientEmailRule.ArrayStatusesExempt.Select(x => (int)x).ToArray());
			foreach(PatientStatus patientStatus in Enum.GetValues(typeof(PatientStatus))) {
				Assert.AreEqual(PatientEmailRule.ArrayStatusesExempt.Contains(patientStatus),PatientEmailRule.IsExempt(patientStatus),patientStatus.ToString());
			}
			Assert.IsFalse(PatientEmailRule.IsExempt(PatientStatus.Prospective));
			StringAssert.Contains(SchemaVerifier.PortalActiveEmailColumnDefinition,"`PatStatus` not in (1,3,4)");
			SqlForkMigrationStep step=ReadStep();
			Assert.AreEqual(2,System.Text.RegularExpressions.Regex.Matches(step.CheckQuery,System.Text.RegularExpressions.Regex.Escape(
				PatientEmailRule.SQL_COVERED)).Count,"The check filters both sides.");
			Assert.AreEqual(2,System.Text.RegularExpressions.Regex.Matches(PatientEmailRule.SQL_SHARED,System.Text.RegularExpressions.Regex.Escape(
				PatientEmailRule.SQL_COVERED)).Count,"The program's list filters both sides.");
			Assert.AreEqual(2,step.ListStatements.Count(x => x.Contains(SchemaVerifier.PortalActiveEmailColumnDefinition)),"ADD and MODIFY.");
		}

		[TestMethod]
		public void Texts_SayWhatToDo() {
			StringAssert.Contains(PatientEmailRule.GetMessage("Doe","Jane",new DateTime(1980,1,2),isBirthdateHidden:false),"Doe, Jane, born "+new DateTime(1980,1,2).ToShortDateString()+". ");
			Assert.IsFalse(PatientEmailRule.GetMessage("Doe","Jane",DateTime.MinValue,isBirthdateHidden:false).Contains("born"),"NAMES: no birth date entered, the name alone");
			Assert.IsFalse(PatientEmailRule.GetMessage("Doe","Jane",new DateTime(1980,1,2),isBirthdateHidden:true).Contains("born"),"PII-MASK: without the right, the name alone");
			StringAssert.Contains(PatientEmailSharedText.GetIntroAdoption(2,5),"cannot be adopted yet: 5 patients share 2 e-mail address(es).");
			StringAssert.Contains(PatientEmailSharedText.GetIntroAdoption(2,5),"correct these patients in Open Dental");
			string intro=PatientEmailSharedText.GetIntro(isUpgrade:true,2,5);
			StringAssert.Contains(intro,"5 patients share 2 e-mail address(es).");
			StringAssert.Contains(intro,"Nothing was changed.");
			Assert.AreEqual("No two patients share an e-mail address.",PatientEmailSharedText.GetIntro(isUpgrade:false,0,0));
			StringAssert.Contains(PatientEmailSharedText.GetIntro(isUpgrade:false,1,2),"change them in Edit Patient");
			Assert.AreEqual(177,PatientEmailRule.EXIT_CODE_SHARED_EMAILS);
		}

		[TestMethod]
		public void ReportsLists_HoldTheProgramsEntries_InTheirAlphabeticalPlaces() {
			List<string> listOd=new List<string> { "Active Patients","Appointments","Procedures","Treatment Finder" };
			List<int> listOrder=ForkStandardReports.MergeOrder(listOd,ForkStandardReports.ListListsEntries.ToList());
			List<string> listShown=listOrder.Select(x => x<0 ? ForkStandardReports.ListListsEntries[~x] : listOd[x]).ToList();
			CollectionAssert.AreEqual(new[] { "Active Patients","Appointments",ForkStandardReports.PatientsSharingEmail,"Procedures",
				ForkStandardReports.SupplyUsage,"Treatment Finder" },listShown);
			//Both at the end, in name order; Open Dental's own keep their order.
			List<int> listEnd=ForkStandardReports.MergeOrder(new List<string> { "B","A" },ForkStandardReports.ListListsEntries.ToList());
			CollectionAssert.AreEqual(new[] { 0,1,~1,~0 },listEnd);
		}

		[TestMethod]
		public void Database_CheckRefusesBeforeTheStep_ThenTheStepRunsTwice() {
			string? skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string dbName=TestDb.ScratchName("uniqueemail");
			TestDb.Recreate(dbName);
			try {
				TestDb.Connect(dbName);
				DataCore.NonQ(PATIENT_START.Replace("`PatStatus` tinyint(3) unsigned NOT NULL DEFAULT 0,","`PatStatus` tinyint(3) unsigned NOT NULL DEFAULT 0,"
					+"\n  `LName` varchar(100) DEFAULT '',\n  `FName` varchar(100) DEFAULT '',\n  `ClinicNum` bigint NOT NULL DEFAULT 0,\n  `Birthdate` date NOT NULL DEFAULT '0001-01-01',")
					+"  `_portal_active_email` "+SchemaVerifier.PortalActiveEmailColumnDefinitionBeforeStep+",\n"+PATIENT_END);
				DataCore.NonQ("INSERT INTO patient (PatNum,PatStatus,LName,FName,Email) VALUES (1,0,'Testa','Ann','a@example.com'),"
					+"(2,2,'Testb','Ben','A@example.com '),(3,1,'Testc','Cy','b@example.com'),(4,0,'Testd','Di',''),(5,2,'Teste','Ed',''),"
					//Archived (3) and Deleted (4) are exempt, as NonPatient (1) is: they may share an address (owner, 2026-12-05).
					+"(6,3,'Testf','Fay','a@example.com'),(7,4,'Testg','Gus','b@example.com'),(8,1,'Testh','Hal','b@example.com')");
				SqlForkMigrationStep step=ReadStep();
				ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => step.CheckBeforeRun());
				StringAssert.EndsWith(applicationException.Message,"2 row(s) that must be corrected first, so nothing was changed: 1, 2.");
				Assert.IsFalse(applicationException.Message.Contains("example.com"),"Identifiers only.");
				//The list the program shows and the report.
				List<PatientEmailShared> listShared=PatientEmailRule.GetShared();
				CollectionAssert.AreEqual(new long[] { 1,2 },listShared.Select(x => x.PatNum).ToList());
				Assert.AreEqual(1,PatientEmailRule.Group(listShared).Count);
				Assert.AreEqual("A@example.com ",listShared[1].Email);
				//For a user who is limited to clinics: the patients of theirs, and those without one.
				DataCore.NonQ("UPDATE patient SET ClinicNum=5 WHERE PatNum=1");
				CollectionAssert.AreEqual(new long[] { 2 },PatientEmailRule.GetShared(new List<long> { 7,0 }).Select(x => x.PatNum).ToList());
				CollectionAssert.AreEqual(new long[] { 1,2 },PatientEmailRule.GetShared(new List<long> { 5,0 }).Select(x => x.PatNum).ToList());
				Assert.IsFalse(PatientEmailRule.IsKeyPresent()==false,"The portal's key is there before the step.");
				Assert.IsFalse(SchemaVerifier.IsPortalEmailStepApplied(dbName),"No preference table.");
				//Corrected: the step runs, and again.
				DataCore.NonQ("UPDATE patient SET Email='' WHERE PatNum=2");
				step.CheckBeforeRun();
				for(int i=0;i<2;i++) {
					foreach(string statement in step.ListStatements) {
						DataCore.NonQ(SqlForkMigrationStep.STATEMENT_PREFIX+statement);
					}
				}
				Assert.AreEqual(SchemaVerifier.PortalActiveEmailColumnDefinition,
					SchemaTable.FromDatabase(dbName,"patient").GetColumn(SchemaVerifier.PortalActiveEmailColumn).Definition);
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM patient WHERE _portal_active_email IS NOT NULL"),
					"Patient 1 only: NonPatient, Archived and Deleted charts are exempt (patient 2, Inactive, was corrected).");
				DataCore.NonQ("INSERT INTO patient (PatNum,PatStatus,LName,FName,Email) VALUES (9,3,'Testi','Ivy','a@example.com')");//exempt
				Assert.ThrowsExactly<MySqlConnector.MySqlException>(() => DataCore.NonQ(
					"INSERT INTO patient (PatNum,PatStatus,LName,FName,Email) VALUES (10,7,'Testj','Jo','a@example.com')"),"A Prospective chart is covered.");
				DataCore.NonQ("CREATE TABLE preference (PrefNum bigint(20) NOT NULL AUTO_INCREMENT PRIMARY KEY, PrefName varchar(255) NOT NULL DEFAULT '',"
					+" ValueString text NOT NULL) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3");
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES ('ForkMigrationsApplied','2026112451,2026120501')");
				Assert.IsTrue(SchemaVerifier.IsPortalEmailStepApplied(dbName));
			}
			finally {
				TestDb.Drop(dbName);
			}
		}
	}
}
