// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): a new claim carries its procedures' completed attachments
// (ProcedureAttachmentsClaim.ApplyToClaim with MakeClaimFile, the API's reads given by the test): the image written into the claim attachment
// folder as Attach Images writes it, its claimattach row and kind, the narratives joined in the claim's order; a draft carries nothing; an image
// of another patient is refused and counted. Synthetic patients and pictures only; the scratch database and folder are the suite's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalTests;
using UnitTestsCore;
using ProcedureAttachments=OpenPmsDentalBusiness.Api.ProcedureAttachments;
using ProcedureAttachmentsClient=OpenPmsDentalBusiness.Api.Clearinghouse.ProcedureAttachmentsClient;

namespace BCLAIMTests {
	[TestClass]
	public class ProcedureAttachmentsClaimDbTests {
		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
		}

		///<summary>A small synthetic radiograph of the patient in its images folder.</summary>
		private static Document CreatePicture(Patient patient) {
			string folder=ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
			Directory.CreateDirectory(folder);
			string fileName="film_"+BClaimDb.NewSuffix()+".png";
			using(Bitmap bitmap=new Bitmap(8,8)) {
				bitmap.Save(Path.Combine(folder,fileName),ImageFormat.Png);
			}
			Document document=new Document { PatNum=patient.PatNum,FileName=fileName,ImgType=ImageType.Radiograph,DateCreated=DateTime.Today,
				Description="Synthetic film" };
			Documents.Insert(document);
			return document;
		}

		[TestMethod]
		public void ApplyToClaim_CarriesTheCompletedImagesAndNarratives() {
			BClaimDb.SetStorage(DataStorageType.LocalAtoZ);
			ClaimScenario scenario=ClaimScenario.Create("Z9781");
			Procedure procedureSecond=ProcedureT.CreateProcedure(scenario.Patient_,"Z9782",ProcStat.C,"4",80,scenario.Procedure_.ProcDate);
			Procedure procedureDraft=ProcedureT.CreateProcedure(scenario.Patient_,"Z9783",ProcStat.C,"5",60,scenario.Procedure_.ProcDate);
			Claim claim=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"W",
				scenario.Procedure_.ProcDate);
			Document document=CreatePicture(scenario.Patient_);
			Document documentDraft=CreatePicture(scenario.Patient_);
			Patient patientOther=PatientT.CreatePatient(BClaimDb.NewSuffix(),lName:"Bclaim",fName:"Other");
			Document documentOther=CreatePicture(patientOther);
			Dictionary<long,ProcedureAttachments> dictRead=new Dictionary<long,ProcedureAttachments> {
				[scenario.Procedure_.ProcNum]=new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,
					DocNums=new List<long> { document.DocNum,documentOther.DocNum },Narrative="Synthetic narrative one." },
				[procedureSecond.ProcNum]=new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,
					DocNums=new List<long> { document.DocNum },Narrative="Synthetic narrative two." },
				[procedureDraft.ProcNum]=new ProcedureAttachments { State=ProcedureAttachmentsClient.StateDraft,
					DocNums=new List<long> { documentDraft.DocNum },Narrative="A draft is not carried." },
			};
			string message=ProcedureAttachmentsClaim.ApplyToClaim(claim,
				new List<long> { scenario.Procedure_.ProcNum,procedureSecond.ProcNum,procedureDraft.ProcNum },
				x => dictRead.TryGetValue(x,out ProcedureAttachments? value) ? value : null,ProcedureAttachmentsClaim.MakeClaimFile);
			StringAssert.Contains(message,"(1)","The other patient's picture is refused and counted.");
			Claim claimSaved=Claims.GetClaim(claim.ClaimNum);
			Assert.AreEqual(1,claimSaved.Attachments.Count,"The shared picture once; the draft's not at all.");
			ClaimAttach claimAttach=claimSaved.Attachments[0];
			Assert.AreEqual(document.FileName,claimAttach.DisplayedFileName);
			Assert.IsTrue(File.Exists(Path.Combine(EmailAttaches.GetAttachPath(),claimAttach.ActualFileName)),"Written where Attach Images writes.");
			Assert.AreEqual("Synthetic narrative one.\r\nSynthetic narrative two.",claimSaved.Narrative);
			Assert.AreEqual(1,ClaimAttachKinds.GetRadiographFileNames(new List<string> { claimAttach.ActualFileName }).Count,"Recorded as a radiograph.");
		}

		///<summary>The copy of a DICOM image on a claim shows it as the Imaging module does, its saved filters included (it left them out).</summary>
		[TestMethod]
		public void MakeClaimFile_ADicomImage_HasItsSavedFilters() {
			BClaimDb.SetStorage(DataStorageType.LocalAtoZ);
			ClaimScenario scenario=ClaimScenario.Create("Z9788");
			Document document=CreatePicture(scenario.Patient_);
			Document documentOld=document.Copy();
			document.FileName=Path.ChangeExtension(document.FileName,".dcm");
			Documents.Update(document,documentOld);
			File.WriteAllBytes(Path.Combine(ImageStore.GetPatientFolder(scenario.Patient_,ImageStore.GetPreferredAtoZpath()),document.FileName),SmallDicom.Create(32,32));
			int GetGrey() {
				ProcedureAttachmentsClaimFile? claimFile=ProcedureAttachmentsClaim.MakeClaimFile(Documents.GetByNum(document.DocNum));
				Assert.IsNotNull(claimFile);
				using Bitmap bitmap=new Bitmap(Path.Combine(EmailAttaches.GetAttachPath(),claimFile!.ClaimAttach.ActualFileName));
				return bitmap.GetPixel(16,16).R;
			}
			Assert.AreEqual(64,GetGrey(),2,"No filters.");
			DocumentAdjusts.Upsert(new DocumentAdjust { DocNum=document.DocNum,Gamma=1,IsInverted=true });
			Assert.AreEqual(191,GetGrey(),2,"Inverted, as the module shows it.");
		}

		///<summary>PROC-ATTACH-UX: a crown and its build-up completed with one shared choice: the shared picture and the shared narrative are on the claim
		///once (each narrative trimmed, an exact duplicate dropped, as the API makes its claims).</summary>
		[TestMethod]
		public void ApplyToClaim_ASharedChoice_IsOnTheClaimOnce() {
			BClaimDb.SetStorage(DataStorageType.LocalAtoZ);
			ClaimScenario scenario=ClaimScenario.Create("Z9785");
			Procedure procedureBuildUp=ProcedureT.CreateProcedure(scenario.Patient_,"Z9786",ProcStat.C,"3",90,scenario.Procedure_.ProcDate);
			Claim claim=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"W",
				scenario.Procedure_.ProcDate);
			Document document=CreatePicture(scenario.Patient_);
			Dictionary<long,ProcedureAttachments> dictRead=new Dictionary<long,ProcedureAttachments> {
				[scenario.Procedure_.ProcNum]=new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,
					DocNums=new List<long> { document.DocNum },Narrative="Synthetic shared narrative.\r\nIts second line." },
				[procedureBuildUp.ProcNum]=new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,
					DocNums=new List<long> { document.DocNum },Narrative=" Synthetic shared narrative.\r\nIts second line.\r\n" },
			};
			string message=ProcedureAttachmentsClaim.ApplyToClaim(claim,new List<long> { scenario.Procedure_.ProcNum,procedureBuildUp.ProcNum },
				x => dictRead.TryGetValue(x,out ProcedureAttachments? value) ? value : null,ProcedureAttachmentsClaim.MakeClaimFile);
			Assert.AreEqual("",message);
			Claim claimSaved=Claims.GetClaim(claim.ClaimNum);
			Assert.AreEqual(1,claimSaved.Attachments.Count,"The shared picture once.");
			Assert.AreEqual("Synthetic shared narrative.\r\nIts second line.",claimSaved.Narrative,"The shared narrative once.");
		}

		[TestMethod]
		public void ApplyToClaim_NothingCompleted_LeavesTheClaimAsMade() {
			ClaimScenario scenario=ClaimScenario.Create("Z9784");
			Claim claim=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"W",
				scenario.Procedure_.ProcDate);
			int countFiles=0;
			string message=ProcedureAttachmentsClaim.ApplyToClaim(claim,new List<long> { scenario.Procedure_.ProcNum },
				x => new ProcedureAttachments { State=ProcedureAttachmentsClient.StateNeeded,SuggestedDocNums=new List<long> { 1 } },
				x => { countFiles++; return null; });
			Assert.AreEqual("",message);
			Assert.AreEqual(0,countFiles);
			Claim claimSaved=Claims.GetClaim(claim.ClaimNum);
			Assert.AreEqual(0,claimSaved.Attachments.Count);
			Assert.AreEqual("",claimSaved.Narrative??"");
		}
	}
}
