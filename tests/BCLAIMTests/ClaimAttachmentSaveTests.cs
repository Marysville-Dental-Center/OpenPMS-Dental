// LEGACY-SEND, slice LS-5 (docs/specs/legacy-claims-sending.md, section 13, bug 45): the attachment windows' save on a scratch database, while the program owns the claims: what somebody else changed on the
// claim since the window opened stays. The save through the OpenPMS API: OpenPmsApiTests, LegacySendApiTests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BCLAIMTests {
	[TestClass]
	public class ClaimAttachmentSaveTests {
		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
		}

		private static ClaimAttach MakeAttach(string fileName,int imageReferenceId=7) {
			return new ClaimAttach { ActualFileName=fileName,DisplayedFileName="Picture "+fileName,ImageReferenceId=imageReferenceId };
		}

		private static Claim InsertClaim() {
			ClaimScenario scenario=ClaimScenario.Create();
			Claim claim=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"W",scenario.Procedure_.ProcDate);
			claim.AttachedFlags="Mail";
			claim.Attachments=new List<ClaimAttach> { MakeAttach("a.jpg") };
			Claims.Update(claim);
			return Claims.GetClaim(claim.ClaimNum);
		}

		private static string CountAttachRows() {
			return DataCore.GetTable("SELECT COUNT(*) FROM claimattach").Rows[0][0].ToString()!;
		}

		private static string GetFiles(Claim claim) {
			return string.Join(",",claim.Attachments.Select(x => x.ActualFileName).OrderBy(x => x,StringComparer.Ordinal));
		}

		///<summary>The Account lists the whole family's claims: the attachment windows get the claim's own patient, not the one the Account is open for.</summary>
		[TestMethod]
		public void ClaimOfAnotherFamilyMember_AttachmentWindowsGetItsPatient() {
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","ControlAccount.cs")));
			Assert.AreEqual(4,Regex.Matches(source,@"DXC\.Patient(Cur)?=ClaimL\.GetPatientOfClaim\(claim,_patient\);|formClaimAttachHistory\.PatientCur=ClaimL\.GetPatientOfClaim\(claim,_patient\);").Count,
				"Snip, Select Image, Paste and Sent Attachments of the Account.");
		}

		[TestMethod]
		public void WhatOthersChanged_Stays() {
			Claim claimWindow=InsertClaim();
			ClaimAttachmentSave claimAttachmentSave=new ClaimAttachmentSave(claimWindow);
			//Somebody else sends the claim, writes on it, sets a flag and attaches a file, while the window is open.
			Claim claimOther=Claims.GetClaim(claimWindow.ClaimNum);
			claimOther.ClaimStatus="S";
			claimOther.DateSent=new DateTime(2026,12,1);
			claimOther.ClaimNote="Somebody's note";
			claimOther.Narrative="Somebody's narrative";
			claimOther.AttachedFlags="Perio,Mail";
			claimOther.Attachments.Add(MakeAttach("b.jpg"));
			Claims.Update(claimOther);
			claimWindow.AttachedFlags="Misc,Submitted";
			claimWindow.AttachmentID="DXC-1";
			claimAttachmentSave.Save();
			claimWindow.Attachments.Add(MakeAttach("c.jpg",9));
			claimAttachmentSave.Save();
			claimAttachmentSave.Save();
			Claim claimSaved=Claims.GetClaim(claimWindow.ClaimNum);
			Assert.AreEqual(("S",new DateTime(2026,12,1),"Somebody's note","Somebody's narrative"),(claimSaved.ClaimStatus,claimSaved.DateSent.Date,claimSaved.ClaimNote,claimSaved.Narrative));
			Assert.AreEqual(("Perio,Misc,Submitted","DXC-1","a.jpg,b.jpg,c.jpg"),(claimSaved.AttachedFlags,claimSaved.AttachmentID,GetFiles(claimSaved)));
			Assert.AreEqual(9,claimSaved.Attachments.Single(x => x.ActualFileName=="c.jpg").ImageReferenceId);
			//Sent Attachments, Clear: the window's own go, and its narrative.
			claimWindow=claimSaved.Copy();
			claimAttachmentSave=new ClaimAttachmentSave(claimWindow);
			claimOther=claimSaved.Copy();
			claimOther.Attachments.Add(MakeAttach("d.jpg"));
			claimOther.ClaimNote="Another note";
			Claims.Update(claimOther);
			claimWindow.AttachedFlags="Mail";
			claimWindow.AttachmentID="";
			claimWindow.Narrative="";
			claimWindow.Attachments=new List<ClaimAttach>();
			claimAttachmentSave.Save();
			claimSaved=Claims.GetClaim(claimWindow.ClaimNum);
			Assert.AreEqual(("Mail","","","d.jpg","Another note"),(claimSaved.AttachedFlags,claimSaved.AttachmentID,claimSaved.Narrative,GetFiles(claimSaved),claimSaved.ClaimNote));
			//The claim is deleted meanwhile: said so, and no file is left without a claim.
			Claims.Delete(claimSaved);
			claimWindow.Attachments.Add(MakeAttach("e.jpg"));
			string count=CountAttachRows();
			StringAssert.EndsWith(Assert.ThrowsExactly<CodeBase.ODException>(() => claimAttachmentSave.Save()).Message,ClaimAttachmentSave.TextClaimGone);
			Assert.AreEqual(count,CountAttachRows());
		}

		///<summary>No attachment window writes the claim itself, and each remembers the claim before it changes it.</summary>
		[TestMethod]
		public void NoAttachmentWindow_WritesTheClaimItself() {
			foreach(string form in new[] { "FormClaimAttachment","FormClaimAttachPasteDXC","FormClaimAttachSnipDXC","FormImagePickerDXC","FormClaimAttachHistory" }) {
				string source=Regex.Replace(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDental\Forms\"+form+".cs")),@"^\s*//.*$","",RegexOptions.Multiline);
				Assert.IsFalse(source.Contains("Claims.Update(",StringComparison.Ordinal),form);
				StringAssert.Contains(source,"ClaimL.SaveAttachments(_claimAttachmentSave)",form);
				int indexLoad=Regex.Match(source,@"private void \w+_Load\(").Index;
				int indexMade=source.IndexOf("_claimAttachmentSave=new ClaimAttachmentSave(",StringComparison.Ordinal);
				Assert.IsTrue(indexLoad>0 && indexMade>indexLoad && indexMade-indexLoad<900,form);
			}
			//EDS: saved before the images go, and said so; every other window has sent them by then.
			string eds=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDental\Forms\FormClaimAttachment.cs"));
			int indexSave=eds.IndexOf("_claimAttachmentSave.Save(isAtClearinghouse:false);",StringComparison.Ordinal);
			Assert.IsTrue(indexSave>0 && indexSave<eds.IndexOf("EDS.SaveAttachments(attachmentIdResponse",StringComparison.Ordinal));
			string edit=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDental\Forms\FormClaimEdit.cs"));
			Assert.IsFalse(Regex.IsMatch(edit,@"AttachedFlags=[^;]+;\s*Claims\.Update\("));
		}
	}
}
