// Packages ADOPT-PORTAL-EMAIL and UNIQUE-EMAIL: adoption keeps the patient portal column patient._portal_active_email and its unique key
// (owner decision of 2026-11-25), fork step 2026120501 makes it every patient's e-mail address (owner, 2026-12-05), the schema verifier allows
// them with exactly the expected definitions, and the program loads, saves, merges and backs up patients with them there. A shared address on
// save is the rule's message; "same for family" copies phones only; a merge moves the address.
// A fresh development database (the seed dump and the 24.3 convert chain), the office's column and key added as a patient portal made them
// (active patients only), then adopted with every fork migration step. Synthetic rows only. Skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class PortalEmailKeptDbTests {
		private static readonly string DB_NAME=TestDb.ScratchName("portalkept");
		private static string _skipReason;
		private static AdoptionResult _adoptionResult;
		private static int _patCounter;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=TestDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			TestDb.DropStaleScratchDatabases();
			Security.CurUser=Security.CurUser??new Userod { UserNum=1,UserName="Synthetic" };
			TestDb.CreateFresh24_3(DB_NAME);
			//The office's own column and key, as a patient portal made them before step 2026120501 (active patients only).
			DataCore.NonQ("ALTER TABLE patient "+SchemaVerifier.PortalActiveEmailAddDdl.Replace(SchemaVerifier.PortalActiveEmailColumnDefinition,
				SchemaVerifier.PortalActiveEmailColumnDefinitionBeforeStep));
			//An Open Dental 24.3.63 database as adoption expects it: ProgramVersion equal to DataBaseVersion, no update running.
			ForkVersions.SetMarker("ProgramVersion",ForkVersions.GetMarker("DataBaseVersion"));
			ForkVersions.SetMarker("UpdateInProgressOnComputerName","");
			_adoptionResult=Adoption.Run();
			Cache.Refresh(InvalidType.Prefs);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				TestDb.Drop(DB_NAME);
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			TestDb.Connect(DB_NAME);
		}

		private static bool HasColumn() {
			return DataCore.GetScalar("SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='patient' "
				+"AND COLUMN_NAME='"+SchemaVerifier.PortalActiveEmailColumn+"'")=="1";
		}

		private static bool HasIndex() {
			return DataCore.GetScalar("SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='patient' "
				+"AND INDEX_NAME='"+SchemaVerifier.PortalActiveEmailIndex+"' AND NON_UNIQUE=0")=="1";
		}

		private static Patient NewPatient(string email,PatientStatus patientStatus=PatientStatus.Patient) {
			_patCounter++;
			Patient patient=new Patient {
				LName="Portalkept"+_patCounter.ToString("000"),
				FName="Synthetic",
				Email=email,
				PatStatus=patientStatus,
				Birthdate=new DateTime(1980,1,1),
			};
			Patients.Insert(patient,false);
			Patient patientOld=patient.Copy();
			patient.Guarantor=patient.PatNum;
			Patients.Update(patient,patientOld);
			return Patients.GetPat(patient.PatNum);
		}

		///<summary>Runs the save and returns MariaDB's error for it, or null when it saved.</summary>
		private static MySqlException SaveError(Action action) {
			try {
				action();
				return null;
			}
			catch(Exception ex) {
				Exception exception=ex;
				while(exception!=null && !(exception is MySqlException)) {
					exception=exception.InnerException;
				}
				Assert.IsNotNull(exception,"Not a MariaDB error: "+ex);
				return (MySqlException)exception;
			}
		}

		[TestMethod]
		public void Adoption_KeepsTheColumnAndKey_AndTheSchemaMatches() {
			Assert.IsTrue(_adoptionResult.IsPortalEmailColumnKept);
			Assert.IsTrue(_adoptionResult.IsPortalEmailIndexKept);
			Assert.AreEqual(0,_adoptionResult.ListIndexesDropped.Count);
			Assert.IsTrue(_adoptionResult.ListLog.Any(x => x.StartsWith("Kept column patient._portal_active_email and its unique key portal_active_email_uniq")),
				string.Join("\n",_adoptionResult.ListLog));
			Assert.IsTrue(HasColumn());
			Assert.IsTrue(HasIndex());
			SchemaTable tablePatient=SchemaTable.FromDatabase(DB_NAME,"patient");
			Assert.AreEqual(SchemaVerifier.PortalActiveEmailColumnDefinition,tablePatient.GetColumn(SchemaVerifier.PortalActiveEmailColumn).Definition);
			Assert.AreEqual(SchemaVerifier.PortalActiveEmailIndexDefinition,tablePatient.GetIndex(SchemaVerifier.PortalActiveEmailIndex).Definition);
			//Against Open Dental 26.2.0: the column and key are the one allowed difference on patient.
			SchemaVerifyResult result=SchemaVerifier.VerifyDatabase(DB_NAME);
			Assert.IsTrue(result.IsMatch,result.GetReport());
			CollectionAssert.AreEquivalent(new[] { "patient."+SchemaVerifier.PortalActiveEmailColumn,"patient."+SchemaVerifier.PortalActiveEmailIndex },
				result.ListDifferences.Where(x => x.Table=="patient").Select(x => x.Table+"."+x.Item).ToList(),result.GetReport());
			//The program's start: the fork migration runner wrote OdSchemaCompat 26.2.0, and the guard opens the database.
			Assert.AreEqual(SchemaVerifier.ReferenceVersion,ForkVersions.GetMarker(ForkVersions.PREF_OD_SCHEMA_COMPAT));
			ForkGuardResult forkGuardResult=ForkVersionGuard.Evaluate(ForkVersions.ReadState());
			Assert.AreEqual(ForkGuardAction.ProceedFork,forkGuardResult.Action,forkGuardResult.Message);
			Assert.IsFalse(forkGuardResult.HasPendingMigrations);
			//Every step again changes nothing and keeps the column.
			ForkMigrationResult resultAgain=ForkMigrationRunner.Run(new ForkMigrationOptions { RunAll=true });
			Assert.AreEqual(0,resultAgain.ListChanges.Count,string.Join("\n",resultAgain.ListChanges));
			Assert.IsTrue(HasColumn() && HasIndex());
		}

		[TestMethod]
		public void Patients_LoadAndSave_WithTheColumn() {
			Patient patient=NewPatient("kept.one@example.test");
			Assert.AreEqual("kept.one@example.test",patient.Email);
			Assert.AreEqual("kept.one@example.test",DataCore.GetScalar("SELECT _portal_active_email FROM patient WHERE PatNum="+POut.Long(patient.PatNum)));
			//Update through the business layer, and the CRUD's own selects.
			Patient patientOld=patient.Copy();
			patient.FName="Renamed";
			patient.Email="kept.two@example.test";
			Patients.Update(patient,patientOld);
			Patient patientRead=Patients.GetPat(patient.PatNum);
			Assert.AreEqual("Renamed",patientRead.FName);
			Assert.AreEqual("kept.two@example.test",DataCore.GetScalar("SELECT _portal_active_email FROM patient WHERE PatNum="+POut.Long(patient.PatNum)));
			List<Patient> listPatients=OpenPmsDentalBusiness.Crud.PatientCrud.SelectMany("SELECT * FROM patient WHERE PatNum="+POut.Long(patient.PatNum));
			Assert.AreEqual(1,listPatients.Count);
			Assert.AreEqual("kept.two@example.test",listPatients[0].Email);
			Assert.IsNotNull(Patients.GetFamily(patient.PatNum));
			//UNIQUE-EMAIL: inactive, the address is still the patient's (Inactive is covered; NonPatient, Archived and Deleted are exempt).
			patientOld=patientRead.Copy();
			patientRead.PatStatus=PatientStatus.Inactive;
			Patients.Update(patientRead,patientOld);
			Assert.AreEqual("kept.two@example.test",DataCore.GetScalar("SELECT _portal_active_email FROM patient WHERE PatNum="+POut.Long(patient.PatNum)));
			//Blank addresses never collide.
			NewPatient("");
			NewPatient("");
		}

		[TestMethod]
		public void Patients_DuplicateEmail_IsTheRulesMessage_ExceptForTheExemptStatuses() {
			Patient patient=NewPatient("kept.dup@example.test");
			string expected=PatientEmailRule.GetMessage(patient.LName,patient.FName,patient.PatNum);
			//Insert: a second patient with the address, active or not, and in another case.
			foreach(PatientStatus patientStatus in new[] { PatientStatus.Patient,PatientStatus.Inactive,PatientStatus.Prospective,PatientStatus.Deceased }) {
				Patient patientSecond=new Patient { LName="Portalkeptdup",FName="Synthetic",Email="Kept.Dup@example.test",PatStatus=patientStatus };
				ODException odException=Assert.ThrowsExactly<ODException>(() => Patients.Insert(patientSecond,false));
				Assert.AreEqual(expected,odException.Message);
				Assert.IsTrue(PatientEmailRule.IsDuplicateKeyError(odException.InnerException),odException.InnerException?.ToString());
			}
			//NonPatient, Archived and Deleted charts are exempt (owner, 2026-12-05): they may share it, and are never named as the other patient.
			foreach(PatientStatus patientStatus in PatientEmailRule.ArrayStatusesExempt) {
				Patient patientExempt=new Patient { LName="Portalkeptexempt",FName="Synthetic",Email="kept.dup@example.test",PatStatus=patientStatus };
				Patients.Insert(patientExempt,false);
				Assert.AreEqual("",PatientEmailRule.GetSaveProblem("kept.dup@example.test",patientExempt.PatNum,patientStatus));
			}
			Assert.AreEqual(patient.PatNum,PatientEmailRule.GetOtherWithEmail("kept.dup@example.test",0)?.PatNum);
			//Update: another patient taking the address is refused and keeps their own.
			Patient patientOther=NewPatient("kept.other@example.test",PatientStatus.Inactive);
			Patient patientOld=patientOther.Copy();
			patientOther.Email="kept.dup@example.test";
			ODException odExceptionUpdate=Assert.ThrowsExactly<ODException>(() => Patients.Update(patientOther,patientOld));
			Assert.AreEqual(expected,odExceptionUpdate.Message);
			Assert.AreEqual("kept.other@example.test",DataCore.GetScalar("SELECT Email FROM patient WHERE PatNum="+POut.Long(patientOther.PatNum)));
			//The check before a save names the same patient; the patient's own address is no problem.
			Assert.AreEqual(expected,PatientEmailRule.GetSaveProblem("kept.dup@example.test ",patientOther.PatNum,PatientStatus.Inactive));
			Assert.AreEqual("",PatientEmailRule.GetSaveProblem("kept.dup@example.test",patient.PatNum,PatientStatus.Patient));
			Assert.AreEqual("",PatientEmailRule.GetSaveProblem("",patient.PatNum,PatientStatus.Patient));
			Assert.AreEqual(patient.PatNum,PatientEmailRule.GetOtherWithEmail("KEPT.DUP@example.test",0)?.PatNum);
			//Edit Patient's validation stops on it, with the message in Msg2.
			Patient patientEdited=patientOther.Copy();
			patientEdited.Email="kept.dup@example.test";
			Result result=Patients.ValidatePatientEdit(patientEdited,new EhrPatient(),patientOld,false,"");
			Assert.IsTrue(result.IsFailure());
			Assert.AreEqual(expected,result.Msg2);
			Assert.AreEqual(0,PatientEmailRule.GetShared().Count,"The key keeps every address on one patient.");
		}

		[TestMethod]
		public void Family_SameForFamily_CopiesPhonesOnly() {
			Patient patientGuarantor=NewPatient("kept.fam1@example.test");
			Patient patientMember=NewPatient("kept.fam2@example.test");
			Patient patientOld=patientMember.Copy();
			patientMember.Guarantor=patientGuarantor.PatNum;
			Patients.Update(patientMember,patientOld);
			patientGuarantor.WirelessPhone="(555) 555-0142";
			Patients.UpdateEmailPhoneForFam(patientGuarantor,isAuthArchivedEdit:true);
			Patient patientMemberRead=Patients.GetPat(patientMember.PatNum);
			Assert.AreEqual("(555) 555-0142",patientMemberRead.WirelessPhone);
			Assert.AreEqual("kept.fam2@example.test",patientMemberRead.Email,"Each patient keeps their own address.");
			//The box is the phones': the same phones are "same for family" whatever the addresses.
			Family family=Patients.GetFamily(patientGuarantor.PatNum);
			PatientEditSameForFamily patientEditSameForFamily=new PatientEditSameForFamily(Patients.GetPat(patientGuarantor.PatNum),family);
			Assert.IsTrue(patientEditSameForFamily.EmailPhoneSameForFamily || PrefC.GetBool(PrefName.SameForFamilyCheckboxesUnchecked));
		}

		[TestMethod]
		public void Patients_Merge_MovesTheEmail() {
			//The patient merged into has none: it gets the address, and the patient merged from (archived) has none left.
			Patient patientTo=NewPatient("");
			Patient patientFrom=NewPatient("kept.merge@example.test");
			Assert.IsTrue(Patients.MergeTwoPatients(patientTo.PatNum,patientFrom.PatNum));
			Assert.AreEqual("kept.merge@example.test",Patients.GetPat(patientTo.PatNum).Email);
			Assert.AreEqual("",Patients.GetPat(patientFrom.PatNum).Email);
			Assert.AreEqual(1,PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM patient WHERE _portal_active_email='kept.merge@example.test'")));
			Assert.AreEqual(1,PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+POut.Long(patientTo.PatNum)
				+" AND LogText LIKE 'Patient merge: the e-mail address of PatNum "+POut.Long(patientFrom.PatNum)+" was cleared and given to%'")));
			//It has its own: it keeps it, and the other's is cleared.
			Patient patientTo2=NewPatient("kept.merge2@example.test");
			Patient patientFrom2=NewPatient("kept.merge3@example.test");
			Assert.IsTrue(Patients.MergeTwoPatients(patientTo2.PatNum,patientFrom2.PatNum));
			Assert.AreEqual("kept.merge2@example.test",Patients.GetPat(patientTo2.PatNum).Email);
			Assert.AreEqual("",Patients.GetPat(patientFrom2.PatNum).Email);
		}

		[TestMethod]
		public void Backup_CopiesPatientsWithTheColumn() {
			NewPatient("kept.backup@example.test");
			Assert.AreEqual("*",MiscData.GetBackupColumnList(new DataConnection(),DB_NAME,"definition"),"A table without a generated column is copied as before.");
			string columnsPatient=MiscData.GetBackupColumnList(new DataConnection(),DB_NAME,"patient");
			Assert.IsFalse(columnsPatient.Contains(SchemaVerifier.PortalActiveEmailColumn),columnsPatient);
			StringAssert.StartsWith(columnsPatient,"`PatNum`,");
			string databaseBackup=MiscData.MakeABackup(doVerify:true,isAutoBackup:false);
			try {
				Assert.AreEqual(DataCore.GetScalar("SELECT COUNT(*) FROM patient"),DataCore.GetScalar("SELECT COUNT(*) FROM `"+databaseBackup+"`.patient"));
				Assert.AreEqual(DataCore.GetScalar("SELECT COUNT(_portal_active_email) FROM patient"),
					DataCore.GetScalar("SELECT COUNT(_portal_active_email) FROM `"+databaseBackup+"`.patient"),"The backup computes the column again.");
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA='"+databaseBackup
					+"' AND TABLE_NAME='patient' AND INDEX_NAME='"+SchemaVerifier.PortalActiveEmailIndex+"' AND SEQ_IN_INDEX=1"));
			}
			finally {
				DataCore.NonQ("DROP DATABASE IF EXISTS `"+databaseBackup+"`");
			}
		}
	}
}
