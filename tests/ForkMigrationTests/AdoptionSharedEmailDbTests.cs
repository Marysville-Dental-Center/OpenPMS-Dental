// UNIQUE-EMAIL (docs/specs/unique-patient-email.md): adoption does not begin while two patients share an e-mail address. It stopped half-way at fork step 2026120501, when Open Dental could no
// longer use the copy. A fresh development database at 24.3.63, not adopted. Synthetic rows only. Skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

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
				//Any other check of a step stops it too, before the copy is changed (ForkMigrationRunner.GetCheckProblem): here a computer with the program open.
				DataCore.NonQ("INSERT INTO computer (ComputerNum,CompName,LastHeartBeat) VALUES (990004,'OPEN-1',NOW())");
				adoptionPreflight=Adoption.Preflight();
				Assert.IsFalse(adoptionPreflight.CanAdopt);
				StringAssert.Contains(adoptionPreflight.Message,"2026123001_areas_through_the_api.sql: its check found 1 row(s)");
				StringAssert.EndsWith(adoptionPreflight.Message,": 990004.");
				Assert.AreEqual(version,ForkVersions.GetMarker("DataBaseVersion"),"Open Dental can still use the copy.");
				DataCore.NonQ("DELETE FROM computer WHERE ComputerNum=990004");
				Assert.IsTrue(Adoption.Preflight().CanAdopt,Adoption.Preflight().Message);
			}
			finally {
				TestDb.Drop(DB_NAME);
			}
		}

		///<summary>HL7-GUARD: a practice whose messages this version can't exchange is told so before its copy is changed, not at the first start after the evening's work. This suite has no OpenPMS API, so it can't be asked.
		///</summary>
		[TestMethod]
		public void Hl7Messages_StopTheAdoptionBeforeItBegins() {
			string skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database=TestDb.ScratchName("adopthl7");
			TestDb.CreateFresh24_3(database);
			try {
				ForkVersions.SetMarker("ProgramVersion",ForkVersions.GetMarker("DataBaseVersion"));
				ForkVersions.SetMarker("UpdateInProgressOnComputerName","");
				string version=ForkVersions.GetMarker("DataBaseVersion");
				DataCore.NonQ("UPDATE patient SET Email=''");
				DataCore.NonQ("INSERT INTO hl7def (HL7DefNum,Description,InternalType,IsEnabled,Note) VALUES (990004,'Another program','HL7v2_6',0,''),(990005,'A laboratory','MedLabv2_3',0,'')");
				string[] arrayOn=new[] { "UPDATE hl7def SET IsEnabled=1 WHERE HL7DefNum=990004","UPDATE hl7def SET IsEnabled=1 WHERE HL7DefNum=990005","UPDATE program SET Enabled=1 WHERE ProgName='"+ProgramName.eClinicalWorks+"'" };
				foreach(string on in arrayOn) {
					DataCore.NonQ(on);
					ApiRouting.FuncIsRoutedOverride=x => false;
					Assert.IsTrue(Adoption.Preflight().CanAdopt,"No area that the messages write is saved through the API: "+Adoption.Preflight().Message);
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.Images;
					AdoptionPreflight adoptionPreflight=Adoption.Preflight();
					Assert.IsFalse(adoptionPreflight.CanAdopt,on);
					StringAssert.StartsWith(adoptionPreflight.Message,"This copy can't be adopted yet, and nothing was changed. This practice exchanges messages with another program (HL7)");
					Assert.ThrowsExactly<ApplicationException>(() => Adoption.Run(),on);
					Assert.AreEqual(version,ForkVersions.GetMarker("DataBaseVersion"),"Open Dental can still use the copy.");
					Assert.IsNull(ForkVersions.ReadState().ForkAdoptedFrom);
					DataCore.NonQ("UPDATE hl7def SET IsEnabled=0");
					DataCore.NonQ("UPDATE program SET Enabled=0 WHERE ProgName='"+ProgramName.eClinicalWorks+"'");
				}
				Assert.IsTrue(Adoption.Preflight().CanAdopt,Adoption.Preflight().Message);
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
				TestDb.Drop(database);
			}
		}

		///<summary>LEGACY-SEND: the OpenPMS API does not know Canada's rules for claims yet, so a Canadian practice stays with Open Dental, and its copy is not changed.</summary>
		[TestMethod]
		public void Canada_StopsTheAdoptionBeforeItBegins() {
			string skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database=TestDb.ScratchName("adoptcanada");
			TestDb.CreateFresh24_3(database);
			var listAreasOld=ApiRouting.AreasInThisBuildOverride;
			CultureInfo cultureInfoOld=Thread.CurrentThread.CurrentCulture;
			try {
				ForkVersions.SetMarker("ProgramVersion",ForkVersions.GetMarker("DataBaseVersion"));
				ForkVersions.SetMarker("UpdateInProgressOnComputerName","");
				string version=ForkVersions.GetMarker("DataBaseVersion");
				DataCore.NonQ("UPDATE patient SET Email=''");
				ApiRouting.FuncIsRoutedOverride=x => false;//no question about HL7 messages
				foreach((string cultureName,string region,bool isCanada) in new[] { ("en-US","en-US",false),("fr-CA","",true),("en-US","en-CA",true) }) {
					Thread.CurrentThread.CurrentCulture=new CultureInfo(cultureName);
					ForkVersions.SetMarker("LanguageAndRegion",region);
					ApiRouting.AreasInThisBuildOverride=Array.Empty<ApiArea>();
					Assert.IsTrue(Adoption.Preflight().CanAdopt,"As today: "+Adoption.Preflight().Message);
					ApiRouting.AreasInThisBuildOverride=new[] { ApiArea.Procedures };
					AdoptionPreflight adoptionPreflight=Adoption.Preflight();
					Assert.AreEqual(!isCanada,adoptionPreflight.CanAdopt,cultureName+" "+region);
					if(isCanada) {
						Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotAdopted,adoptionPreflight.Message);
						Assert.ThrowsExactly<ApplicationException>(() => Adoption.Run());
						Assert.AreEqual(version,ForkVersions.GetMarker("DataBaseVersion"),"Open Dental can still use the copy.");
						Assert.IsNull(ForkVersions.ReadState().ForkAdoptedFrom);
					}
				}
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfoOld;
				ApiRouting.AreasInThisBuildOverride=listAreasOld;
				ApiRouting.FuncIsRoutedOverride=null;
				TestDb.Drop(database);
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
