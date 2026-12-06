// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImagingCapture.Save;
using ImagingCapture.Templates;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests.Db {
	///<summary>IMG-DISP-2 (docs/specs/xray-display-rendering.md 4.6, 4.7, 4.9, 6.3) on the scratch database (CaptureDb) and its A to Z folder: a pair
	///stored through RadiographImport and OdRadiographStore, the documentpair row with parameters, its unique keys, the lookups from either side,
	///Documents.Delete removing the row, ImageStore.DeleteDocuments taking the partner, a broken link, and Move to Patient's copy of a pair.
	///Synthetic patients only.</summary>
	[TestClass]
	public class DocumentPairDbTests {
		private long _provNum;
		private Patient _patient;
		private Def _category;
		private Def _categoryRaw;
		private Mount _mount;
		private List<MountItem> _listSlots;

		[TestInitialize]
		public void Init() {
			CaptureDb.Begin();
			_provNum=CaptureDb.CreateProvider("pair");
			_patient=CaptureDb.CreatePatient("Pair",_provNum);
			_category=CaptureDb.CreateImageCategory("pair working");
			_categoryRaw=CaptureDb.CreateImageCategory("pair originals");
			MountDef mountDef=CaptureDb.CreateMountDefFromTemplate(StandardTemplateKind.FourBitewingsHorizontal,_category.DefNum,"pair");
			_mount=CaptureDb.CreateMountFromDef(mountDef,_patient,_category.DefNum);
			_listSlots=MountItems.GetItemsForMount(_mount.MountNum);
		}

		///<summary>Stores one pair into the first slot and returns the result.</summary>
		private RadiographSaveResult SavePair() {
			AcquiredImage image=TestImages.Image16(40,30,(x,y) => (ushort)(100+x*90+y*10),TestImages.Json16Bit12);
			image.DisplayDib=TestImages.Dib8Gray(40,30,(x,y) => (byte)(x*5+y));
			image.DisplayRenderingStatus=DisplayRenderingStatus.Received;
			image.DisplayRendering="vendor8-hd";
			image.DisplayAdjustments="sharpen=2";
			RadiographSaveRequest request=new RadiographSaveRequest {
				Image=image,Patient=_patient,DocCategory=_category.DefNum,ProvNum=_provNum,
				Target=new RadiographTarget { Mount=_mount,MountItem=_listSlots.First(x => MountPlacement.IsSlot(x)) },
				Is16BitAllowed=true,RawCategory=_categoryRaw.DefNum,SessionGuid=Guid.NewGuid(),DeviceDescription="Example sensor",ImagingDeviceNum=12,
			};
			RadiographSaveResult result=new RadiographImport(new OdRadiographStore(),() => new DateTime(2026,12,2,10,0,0)).Save(request);
			Assert.IsTrue(result.IsSaved,result.Error);
			Assert.IsTrue(result.IsPair);
			return result;
		}

		[TestMethod]
		public void Save_StoresBothDocuments_AndTheLinkRow() {
			RadiographSaveResult result=SavePair();
			Document original=Documents.GetByNum(result.DocumentOriginal.DocNum);
			Document working=Documents.GetByNum(result.Document.DocNum);
			Assert.AreEqual(_categoryRaw.DefNum,original.DocCategory);
			Assert.AreEqual(0,original.MountItemNum);
			Assert.AreEqual(".dcm",Path.GetExtension(original.FileName));
			Assert.IsTrue(File.Exists(CaptureDb.GetDocumentPath(original)));
			Assert.AreEqual(_category.DefNum,working.DocCategory);
			Assert.AreEqual(_listSlots.First(x => MountPlacement.IsSlot(x)).MountItemNum,working.MountItemNum);
			Assert.AreEqual(".png",Path.GetExtension(working.FileName));
			DocumentPair documentPair=DocumentPairs.GetForDoc(original.DocNum);
			Assert.IsNotNull(documentPair,"Found from the original.");
			Assert.AreEqual(documentPair.DocumentPairNum,DocumentPairs.GetForDoc(working.DocNum).DocumentPairNum,"And from the working image.");
			Assert.AreEqual(working.DocNum,documentPair.DocNumDisplay);
			Assert.AreEqual("c-16",documentPair.CaptureId);
			Assert.AreEqual("vendor8-hd",documentPair.Rendering);
			Assert.AreEqual("sharpen=2",documentPair.Adjustments);
			Assert.AreEqual(12,documentPair.ImagingDeviceNum);
			Assert.AreEqual(1,DocumentPairs.GetForDocs(new List<long> { original.DocNum,working.DocNum }).Count);
			DocumentPairLink link=DocumentPairs.GetLink(working);
			Assert.IsFalse(link.IsBroken);
			Assert.IsFalse(link.IsOriginal);
			Assert.AreEqual(original.DocNum,link.DocumentOther.DocNum);
			Assert.IsTrue(DocumentPairs.GetLink(original).IsOriginal);
		}

		[TestMethod]
		public void UniqueKeys_ADocumentIsInOnePairAtMost_AndTextIsAParameter() {
			RadiographSaveResult result=SavePair();
			Assert.Throws<Exception>(() => DocumentPairs.Insert(new DocumentPair { DocNumOriginal=result.DocumentOriginal.DocNum,
				DocNumDisplay=result.Document.DocNum+1000000 }));
			Assert.ThrowsExactly<ArgumentException>(() => DocumentPairs.Insert(new DocumentPair { DocNumOriginal=5,DocNumDisplay=5 }));
			//A value with a quote and a backslash goes in as a parameter, as written.
			DocumentPair documentPairOdd=new DocumentPair { DocNumOriginal=9000001,DocNumDisplay=9000002,CaptureId="c'1\\x",Rendering="vendor8",
				Adjustments="note=it's" };
			DocumentPairs.Insert(documentPairOdd);
			Assert.AreEqual("c'1\\x",DocumentPairs.GetForDoc(9000001).CaptureId);
			DocumentPairs.Delete(documentPairOdd.DocumentPairNum);
			Assert.IsNull(DocumentPairs.GetForDoc(9000002));
		}

		[TestMethod]
		public void DocumentsDelete_RemovesTheRow_AndDeleteDocuments_TakesThePartner() {
			RadiographSaveResult result=SavePair();
			string patFolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
			//Any path of the program: deleting the working image alone takes the original too (the safety net).
			ImageStore.DeleteDocuments(new List<Document> { Documents.GetByNum(result.Document.DocNum) },patFolder);
			Assert.IsNull(Documents.GetByNum(result.Document.DocNum,doReturnNullIfNotFound:true));
			Assert.IsNull(Documents.GetByNum(result.DocumentOriginal.DocNum,doReturnNullIfNotFound:true),"Deleting either image deletes both (owner).");
			Assert.IsNull(DocumentPairs.GetForDoc(result.DocumentOriginal.DocNum),"No link outlives a document.");
		}

		[TestMethod]
		public void Link_PartnerGone_IsBroken_AndTheRowIsDeleted() {
			RadiographSaveResult result=SavePair();
			//A tool outside the program deletes the original's row only.
			DataCore.NonQ("DELETE FROM document WHERE DocNum="+POut.Long(result.DocumentOriginal.DocNum));
			DocumentPairLink link=DocumentPairs.GetLink(Documents.GetByNum(result.Document.DocNum));
			Assert.IsTrue(link.IsBroken);
			Assert.IsNull(link.DocumentOther);
			Assert.IsNull(DocumentPairs.GetForDoc(result.Document.DocNum),"A row whose document is gone is deleted when found.");
			Assert.AreEqual("The linked image is missing or belongs to another patient.",DocumentPairs.TEXT_BROKEN);
		}

		[TestMethod]
		public void Link_PartnerOfAnotherPatient_IsBroken_AndKept() {
			RadiographSaveResult result=SavePair();
			Patient patientOther=CaptureDb.CreatePatient("PairOther",_provNum);
			DataCore.NonQ("UPDATE document SET PatNum="+POut.Long(patientOther.PatNum)+" WHERE DocNum="+POut.Long(result.DocumentOriginal.DocNum));
			DocumentPairLink link=DocumentPairs.GetLink(Documents.GetByNum(result.Document.DocNum));
			Assert.IsTrue(link.IsBroken);
			Assert.IsNotNull(DocumentPairs.GetForDoc(result.Document.DocNum),"Kept: Open Dental's own tools may move it back.");
			Assert.AreEqual(0,DocumentPairs.GetPartners(new List<Document> { Documents.GetByNum(result.Document.DocNum) }).Count,
				"A partner of another patient is never deleted or moved with it.");
		}

		[TestMethod]
		public void MoveToPatient_CopiesThePartner_AndLinksTheCopies() {
			RadiographSaveResult result=SavePair();
			Patient patientTo=CaptureDb.CreatePatient("PairTo",_provNum);
			//The program's move pastes the working image for the new patient (a copy), then deletes the old documents.
			Document working=Documents.GetByNum(result.Document.DocNum);
			string patFolderFrom=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
			Document workingCopy=ImageStore.Import(ImageStore.GetBytes(working,patFolderFrom),_category.DefNum,ImageType.Radiograph,patientTo,"image/png",".png");
			List<DocumentPair> listPairs=DocumentPairs.GetForDocs(new List<long> { working.DocNum });
			List<DocumentPair> listNew=DocumentPairs.CopyPairsToPatient(listPairs,new Dictionary<long,long> { { working.DocNum,workingCopy.DocNum } },_patient,
				patientTo);
			Assert.AreEqual(1,listNew.Count);
			Document originalCopy=Documents.GetByNum(listNew[0].DocNumOriginal);
			Assert.AreEqual(patientTo.PatNum,originalCopy.PatNum,"A pair is never split across patients.");
			Assert.AreEqual(_categoryRaw.DefNum,originalCopy.DocCategory);
			Assert.AreEqual(".dcm",Path.GetExtension(originalCopy.FileName));
			Assert.AreEqual(workingCopy.DocNum,listNew[0].DocNumDisplay);
			Assert.AreEqual("vendor8-hd",listNew[0].Rendering);
			ImageStore.DeleteDocuments(new List<Document> { working },patFolderFrom);
			Assert.IsNull(Documents.GetByNum(result.DocumentOriginal.DocNum,doReturnNullIfNotFound:true),"The old original goes with the old working image.");
			Assert.IsFalse(DocumentPairs.GetLink(Documents.GetByNum(workingCopy.DocNum)).IsBroken,"The copies are linked.");
		}
	}
}
