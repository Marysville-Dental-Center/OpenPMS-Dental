// CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9; docs/port-notes/CH-ATTACH.md): the 837's PWK for a claim sent through the OpenPMS
// API. The fixture claim, with images attached in Edit Claim, counts or boxes, gets PWK*..*EL|BM***AC*OPMS<claim number> for the API connection
// (the API sends its images with it), and none without anything attached whatever its stored attachment ID; Send Claims' checks (X837_5010.Validate)
// warn about a file the API cannot print and never ask for an attachment ID. The same claims to another 5010 clearinghouse are written as before.
// Each test puts the fixture claim back. Fictional file names only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace GoldenOutputTests {
	[TestClass]
	public class X837AttachGoldenTests {
		private const int BATCH_NUM=7;
		private Claim _claimOriginal=null!;

		[TestInitialize]
		public void TestInitialize() {
			GoldenDb.Begin();
			_claimOriginal=Claims.GetClaim(GoldenData.ClaimNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_claimOriginal!=null) {
				Claims.Update(_claimOriginal);//the fixture claim as it was, attachments too (the other golden tests read it)
			}
		}

		private static Clearinghouse GetClearinghouse(bool isApi) {
			Clearinghouse clearinghouse=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(GoldenData.ClearinghouseNum5010),0).Copy();
			if(isApi) {
				clearinghouse.CommBridge=EclaimsCommBridge.OpenPmsApi;
			}
			return clearinghouse;
		}

		private void SetClaim(string attachedFlags,string attachmentID,byte radiographs,params string[] arrayFileNames) {
			Claim claim=_claimOriginal.Copy();
			claim.AttachedFlags=attachedFlags;
			claim.AttachmentID=attachmentID;
			claim.Radiographs=radiographs;
			claim.AttachedImages=0;
			claim.AttachedModels=0;
			claim.Attachments=arrayFileNames.Select((x,i) => new ClaimAttach { DisplayedFileName=x,ActualFileName=(100+i)+"_"+x }).ToList();
			Claims.Update(claim);
		}

		private static string GenerateBatch(bool isApi) {
			List<ClaimSendQueueItem> listQueueItems=Claims.GetQueueList(GoldenData.ClaimNum,0,0).ToList();
			return x837Controller.GenerateBatch(GetClearinghouse(isApi),listQueueItems,BATCH_NUM,EnumClaimMedType.Dental);
		}

		private static ClaimSendQueueItem Validate(bool isApi) {
			ClaimSendQueueItem queueItem=Claims.GetQueueList(GoldenData.ClaimNum,0,0).Single();
			X837_5010.Validate(GetClearinghouse(isApi),queueItem);
			return queueItem;
		}

		private static List<string> GetSegments(string batch,string id) {
			return batch.Split(new[] { "\r\n" },StringSplitOptions.RemoveEmptyEntries).Where(x => x.StartsWith(id+"*",StringComparison.Ordinal)).ToList();
		}

		private static string Id => OpenPmsApiClaimAttachments.GetAttachmentId(GoldenData.ClaimNum);

		///<summary>Images only, nothing else ticked and no attachment ID: the API connection writes the PWK with the program's ID, sent with the
		///claim (EL); another 5010 clearinghouse writes none, as before.</summary>
		[TestMethod]
		public void Images_Api_PwkWithTheProgramsId_OtherConnection_None() {
			SetClaim("Elect","",0,"bitewing-right.jpg","periapical-30.png");
			CollectionAssert.AreEqual(new[] { "PWK*OZ*EL***AC*"+Id+"~" },GetSegments(GenerateBatch(isApi:true),"PWK"));
			Assert.AreEqual(0,GetSegments(GenerateBatch(isApi:false),"PWK").Count);
		}

		///<summary>CLAIM-ENCLOSURES-2: an image attached from a radiograph (its type kept in claimattachkind) says radiographs (RB) to the API without a
		///count; a photo stays support data (OZ); models still win (DA). Another 5010 clearinghouse is unchanged: images alone write no PWK.</summary>
		[TestMethod]
		public void AttachedRadiograph_Api_Rb_Photo_Oz_OtherConnection_Unchanged() {
			ClaimAttachKinds.Upsert("100_bitewing-right.jpg",ImageType.Radiograph);
			ClaimAttachKinds.Upsert("100_smile.jpg",ImageType.Photo);
			try {
				SetClaim("Elect","",0,"bitewing-right.jpg");
				CollectionAssert.AreEqual(new[] { "PWK*RB*EL***AC*"+Id+"~" },GetSegments(GenerateBatch(isApi:true),"PWK"));
				Assert.AreEqual(0,GetSegments(GenerateBatch(isApi:false),"PWK").Count);
				SetClaim("Elect","",0,"smile.jpg");
				CollectionAssert.AreEqual(new[] { "PWK*OZ*EL***AC*"+Id+"~" },GetSegments(GenerateBatch(isApi:true),"PWK"));
				Claim claim=Claims.GetClaim(GoldenData.ClaimNum);
				claim.AttachedModels=1;
				claim.Attachments=new List<ClaimAttach> { new ClaimAttach { DisplayedFileName="bitewing-right.jpg",ActualFileName="100_bitewing-right.jpg" } };
				Claims.Update(claim);
				CollectionAssert.AreEqual(new[] { "PWK*DA*EL***AC*"+Id+"~" },GetSegments(GenerateBatch(isApi:true),"PWK"));
			}
			finally {
				DataCore.NonQ("DELETE FROM claimattachkind WHERE ActualFileName IN ('100_bitewing-right.jpg','100_smile.jpg')");
			}
		}

		///<summary>Radiographs counted and By Mail: the report type and transmission are Open Dental's (RB, BM); the ID is the program's, never "00".</summary>
		[TestMethod]
		public void RadiographsByMail_Api_RbBmWithTheProgramsId_OtherConnection_Unchanged() {
			SetClaim("Mail","",2);
			CollectionAssert.AreEqual(new[] { "PWK*RB*BM***AC*"+Id+"~" },GetSegments(GenerateBatch(isApi:true),"PWK"));
			CollectionAssert.AreEqual(new[] { "PWK*RB*BM***AC*00~" },GetSegments(GenerateBatch(isApi:false),"PWK"));
		}

		///<summary>Nothing attached: no PWK for the API connection even with an attachment ID saved (the ID alone is no attachment), and the claim
		///note does not start with it. Another 5010 clearinghouse still writes its PWK OZ for a typed ID.</summary>
		[TestMethod]
		public void NothingAttached_Api_NoPwk_EvenWithAStoredId() {
			SetClaim("",Id,0);//no box, no count, no image
			string batchApi=GenerateBatch(isApi:true);
			Assert.AreEqual(0,GetSegments(batchApi,"PWK").Count);
			Assert.IsFalse(GetSegments(batchApi,"NTE").Any(x => x.Contains(Id)),"the API's ID is not put in the claim note");
			SetClaim("Elect","NEA#1234567",0);
			CollectionAssert.AreEqual(new[] { "PWK*OZ*EL***AC*NEA#1234567~" },GetSegments(GenerateBatch(isApi:false),"PWK"));
		}

		///<summary>Send Claims' checks: for the API connection, a file it cannot print is a warning naming its kind (not the file), the ID is
		///never missing and a stored ID without attachments is no error. Another 5010 clearinghouse checks as before.</summary>
		[TestMethod]
		public void Validate_Api_WarnsOfUnprintableFiles_NeverAsksForAnId() {
			SetClaim("Elect","",0,"bitewing-right.jpg","Goldtest narrative.pdf");
			ClaimSendQueueItem queueItemApi=Validate(isApi:true);
			StringAssert.Contains(queueItemApi.Warnings,"Attached file the OpenPMS API cannot print (.pdf)");
			Assert.IsFalse(queueItemApi.Warnings.Contains("Attachment ID missing"));
			Assert.IsFalse(queueItemApi.Warnings.Contains("Goldtest"));
			SetClaim("Elect","",2);
			Assert.IsFalse(Validate(isApi:true).Warnings.Contains("Attachment ID missing"));
			StringAssert.Contains(Validate(isApi:false).Warnings,"Attachment ID missing");
			SetClaim("Mail",Id,0);//no box, no count, no image (blank and "Elect" count as paperwork in Open Dental's check, "Mail" alone does not)
			Assert.IsFalse(Validate(isApi:true).MissingData.Contains("Attachment type missing"));
			StringAssert.Contains(Validate(isApi:false).MissingData,"Attachment type missing");
		}

		///<summary>PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 2): on a secondary claim the API sends the primary's EOB, so Send Claims says
		///nothing about a PDF EOB; a TIFF EOB is named as one the API cannot send; a PDF that is not the EOB, and any PDF on a primary claim, are
		///still named as files it cannot print.</summary>
		[TestMethod]
		public void Validate_Api_SecondarysEob_NotWarned_TiffEobNamed_PrimaryUnchanged() {
			SetClaim("Elect","",0,"PrimaryEOB_2026-12-10_2p.pdf");
			SetClaimType("S");
			Assert.IsFalse(Validate(isApi:true).Warnings.Contains("OpenPMS API cannot"),"a secondary's PDF EOB is sent by the API");
			SetClaim("Elect","",0,"PrimaryEOB_2026-12-10_1p.tif");
			SetClaimType("S");
			StringAssert.Contains(Validate(isApi:true).Warnings,"Attached EOB the OpenPMS API cannot send (.tif)");
			SetClaim("Elect","",0,"PrimaryEOB_2026-12-10_2p.pdf","Goldtest narrative.pdf");
			SetClaimType("S");
			string warnings=Validate(isApi:true).Warnings;
			StringAssert.Contains(warnings,"Attached file the OpenPMS API cannot print (.pdf)");
			Assert.IsFalse(warnings.Contains("EOB"),"the EOB is not named: "+warnings);
			SetClaim("Elect","",0,"PrimaryEOB_2026-12-10_2p.pdf");
			SetClaimType("P");
			StringAssert.Contains(Validate(isApi:true).Warnings,"Attached file the OpenPMS API cannot print (.pdf)");
		}

		private static void SetClaimType(string claimType) {
			Claim claim=Claims.GetClaim(GoldenData.ClaimNum);
			claim.ClaimType=claimType;
			Claims.Update(claim);
		}
	}
}
