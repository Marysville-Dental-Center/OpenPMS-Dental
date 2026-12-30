// UNIQUE-EMAIL (docs/specs/unique-patient-email.md): adoption does not begin while two patients share an e-mail address. It stopped half-way at fork step 2026120501, when Open Dental could no
// longer use the copy. A fresh development database at 24.3.63, not adopted. Synthetic rows only. Skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ForkMigrationTests {
	[TestClass]
	public class AdoptionSharedEmailDbTests {
		private static readonly string DB_NAME=TestDb.ScratchName("adoptemail");

		[TestMethod]
		public void PatientsWhoShareAnAddress_StopTheAdoptionBeforeItBegins() {
			string skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			TestDb.DropStaleScratchDatabases();
			Security.CurUser=Security.CurUser??new Userod { UserNum=1,UserName="Synthetic" };
			TestDb.CreateFresh24_3(DB_NAME);
			try {
				ForkVersions.SetMarker("ProgramVersion",ForkVersions.GetMarker("DataBaseVersion"));
				ForkVersions.SetMarker("UpdateInProgressOnComputerName","");
				string version=ForkVersions.GetMarker("DataBaseVersion");
				DataCore.NonQ("UPDATE patient SET Email=''");
				Assert.IsTrue(Adoption.Preflight().CanAdopt,Adoption.Preflight().Message);
				DataCore.NonQ("INSERT INTO patient (PatNum,LName,FName,Email,PatStatus,Guarantor) VALUES (990001,'Shared','Avery','family@example.com',0,990001),(990002,'Shared','Riley','Family@example.com',0,990001),"
					+"(990003,'Shared','Jordan','family@example.com',3,990001)");
				AdoptionPreflight adoptionPreflight=Adoption.Preflight();
				Assert.IsFalse(adoptionPreflight.CanAdopt);
				CollectionAssert.AreEqual(new long[] { 990001,990002 },adoptionPreflight.ListEmailsShared.Select(x => x.PatNum).ToArray(),"An archived chart may have the address.");
				StringAssert.StartsWith(adoptionPreflight.Message,"2 patients have an e-mail address that another patient has too.");
				Exception exception=null;
				try {
					Adoption.Run();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception);
				StringAssert.Contains(exception.Message,"2 patients have an e-mail address");
				Assert.AreEqual(version,ForkVersions.GetMarker("DataBaseVersion"),"Open Dental can still use the copy.");
				Assert.IsNull(ForkVersions.ReadState().ForkAdoptedFrom);
				DataCore.NonQ("UPDATE patient SET Email='' WHERE PatNum=990002");
				adoptionPreflight=Adoption.Preflight();
				Assert.IsTrue(adoptionPreflight.CanAdopt,adoptionPreflight.Message);
				Assert.AreEqual(0,adoptionPreflight.ListEmailsShared.Count);
			}
			finally {
				TestDb.Drop(DB_NAME);
			}
		}

		///<summary>The window shows who they are.</summary>
		[TestMethod]
		public void AdoptDatabase_ShowsTheList() {
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormAdoptDatabase.cs")));
			StringAssert.Contains(source,"new FormPatientEmailShared(_adoptionPreflight.ListEmailsShared,isUpgrade:false,isAdoption:true)");
		}
	}
}
