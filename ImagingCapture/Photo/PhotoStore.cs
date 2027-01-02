// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using CodeBase;
using ImagingCapture.Save;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace ImagingCapture.Photo {
	///<summary>A photo mount of a patient as the camera session reads it: the mount and its photo slots.</summary>
	public sealed class PhotoMountState {
		public Mount Mount { get; set; }
		public List<PhotoSlot> ListSlots { get; set; }=new List<PhotoSlot>();
	}

	///<summary>The database seam of the camera session (IMG-P4b).</summary>
	public interface IPhotoStore {
		///<summary>The mount definitions whose slots take photos (a guide with an intraoral or extraoral kind), in the mount list's order.</summary>
		List<MountDef> GetPhotoMountDefs();
		///<summary>Mounts.CreateMountFromDef for the patient in categoryDefNum, with the "Mount Created" entry the module writes. Returns the mount.
		///</summary>
		Mount CreateMount(MountDef mountDef,long patNum,long categoryDefNum);
		///<summary>The mount and its photo slots (PhotoSessionModel.BuildSlots), or null when it is gone.</summary>
		PhotoMountState GetMountState(long mountNum);
		///<summary>ImageStore.Import of a photo (JPEG) into categoryDefNum for the patient. Throws on failure, leaving no document.</summary>
		Document ImportPhoto(Bitmap bitmap,long categoryDefNum,long patNum);
		///<summary>Documents.Update(document,documentOld).</summary>
		void UpdateDocument(Document document,Document documentOld);
		///<summary>The document, or null when it is gone.</summary>
		Document GetDocument(long docNum);
		///<summary>Retake (IMG-P4b-2), as the X-ray capture session's Retake (design 7.11): the photo moves to a new unmounted item of the mount,
		///described "Retake: slotLabel", with an ImageEdit entry; nothing is deleted. Throws on failure, changing nothing.</summary>
		void MoveToRetake(Document document,long mountNum,string slotLabel,long patNum);
		///<summary>ImageStore.DeleteDocuments for the patient's photo (the file, the row, its drawings; ImageDelete entry). Throws on failure.
		///</summary>
		void DeleteDocument(Document document,long patNum);
		///<summary>An ImageEdit entry for the patient's document.</summary>
		void LogEdit(long patNum,string logText,long docNum);
		///<summary>ImageStore.Import of a video file (a copy into the patient's images) into categoryDefNum. Throws on failure.</summary>
		Document ImportVideo(string pathVideo,long categoryDefNum,long patNum);
	}

	///<summary>What PhotoSaver.Save did.</summary>
	public sealed class PhotoSaveResult {
		///<summary>The saved photo, or null when nothing was saved.</summary>
		public Document Document { get; set; }
		///<summary>"" when saved as planned. Set when nothing was saved, when the photo was saved but could not be placed in its slot, and when it is in
		///its slot without the teeth or the rotation of the plan (MA-ROUTE-IMAGES).</summary>
		public string Error { get; set; }="";
		///<summary>True when the photo is in its slot (or is a quick photo, which has none).</summary>
		public bool IsPlaced { get; set; }
		///<summary>MA-ROUTE-IMAGES: not saved, because the OpenPMS API could not be reached: the caller keeps the photo, and it is saved by itself later (WaitingCaptures).
		///</summary>
		public bool IsWaiting { get; set; }
	}

	///<summary>Saves one photo of a camera session: the JPEG into the patient's images, then the slot, flip, rotation and teeth of the plan in one
	///update. The slot is chosen before the photo is taken, so a photo never waits on a message box unplaced (design 8.4's known limitation).
	///</summary>
	public static class PhotoSaver {
		public static PhotoSaveResult Save(IPhotoStore store,Bitmap bitmap,PhotoShotPlan plan,long patNum,long categoryDefNum) {
			if(store==null) {
				throw new ArgumentNullException(nameof(store));
			}
			PhotoSaveResult result=new PhotoSaveResult();
			if(bitmap==null || plan==null || patNum==0) {
				result.Error="No photo to save.";
				return result;
			}
			if(store is ICaptureFiler captureFiler && captureFiler.IsRouted) {
				return SaveRouted(store,captureFiler,bitmap,plan,patNum,categoryDefNum);
			}
			Document document;
			try {
				document=store.ImportPhoto(bitmap,categoryDefNum,patNum);
			}
			catch(Exception ex) {
				result.Error="The photo could not be saved: "+ex.Message;
				return result;
			}
			result.Document=document;
			if(plan.MountItemNum==0 && !plan.IsFlipped && plan.DegreesRotated==0 && (plan.ToothNumbers??"")=="" && plan.DateTimeTaken.Year<1880) {
				result.IsPlaced=true;//a quick photo with nothing to set
				return result;
			}
			Document documentOld=document.Copy();
			ApplyPlan(document,plan);
			try {
				store.UpdateDocument(document,documentOld);
				result.IsPlaced=true;
			}
			catch(Exception ex) {
				result.Error="The photo was saved but not placed in its slot: "+ex.Message;
			}
			return result;
		}

		///<summary>MA-ROUTE-IMAGES: the photo, its place, its teeth and its rotation in one save. A slot that was filled meanwhile keeps its image, and the photo is beside it,
		///unmounted.</summary>
		private static PhotoSaveResult SaveRouted(IPhotoStore store,ICaptureFiler captureFiler,Bitmap bitmap,PhotoShotPlan plan,long patNum,long categoryDefNum) {
			PhotoSaveResult result=new PhotoSaveResult();
			if(plan.CaptureKey==Guid.Empty) {
				plan.CaptureKey=Guid.NewGuid();
			}
			CaptureToFile captureToFile=new CaptureToFile { CaptureKey=plan.CaptureKey,PatNum=patNum,MountNum=plan.MountItemNum==0 ? 0 : plan.MountNum,MountItemNum=plan.MountItemNum,
				DateCreated=plan.DateTimeTaken.Year>1880 ? plan.DateTimeTaken : DateTime.Now,ImgType=ImageType.Photo,IsFlipped=plan.IsFlipped,ToothNumbers=plan.ToothNumbers??"",
				DegreesRotated=plan.DegreesRotated,IsOwnTeethAndRotation=true,IsByPerson=plan.IsByPerson,ViewOfDocNum=plan.ViewOfDocNum };
			try {
				captureToFile.ListImages.Add(new CaptureImage { File=ImageFile.Of(ToFile(bitmap,"image/jpeg")),Extension=".jpg",DocCategory=categoryDefNum });
				CaptureFiled captureFiled;
				try {
					captureFiled=captureFiler.FileCapture(captureToFile);
					result.IsPlaced=true;
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code=="slot_taken") {
					captureToFile.IsExtra=true;
					captureFiled=captureFiler.FileCapture(captureToFile);
					result.Error="The photo was saved but not placed in its slot, which has an image already: it is unmounted.";
				}
				result.Document=captureFiled.Document;
				result.Error=((result.Error??"")+" "+Recovery.CaptureRecoveryText.GetMergedText(patNum,captureFiled)).Trim();
				if(captureFiled.IsRepeated) {
					result.IsPlaced=true;
					return result;//as it is now, whatever was done to it since
				}
			}
			catch(Exception ex) {//whatever it is, the caller keeps the photo: it has no other copy
				result.Error="The photo could not be saved: "+ex.Message;
				result.IsWaiting=ex is ApiException apiException && CaptureSaves.IsToWait(apiException);
				return result;
			}
			try {//Only when the stored photo is not as it was planned: a rotation that is no quarter turn, or a server that gives a slot's photo what the slot has. It needs Image Edit.
				string toothNumbers=plan.ToothNumbers??"";
				if(result.Document.ToothNumbers!=toothNumbers) {
					Document documentOld=result.Document.Copy();
					result.Document.ToothNumbers=toothNumbers;
					store.UpdateDocument(result.Document,documentOld);
				}
				if(result.Document.DegreesRotated!=plan.DegreesRotated) {
					Document documentOld=result.Document.Copy();
					result.Document.DegreesRotated=plan.DegreesRotated;
					store.UpdateDocument(result.Document,documentOld);
				}
			}
			catch(Exception ex) {
				result.Error=("The photo was saved, but not its teeth or its rotation: "+ex.Message+" "+result.Error).Trim();
			}
			return result;
		}

		///<summary>The picture as ImageStore.Import stores it.</summary>
		public static byte[] ToFile(Bitmap bitmap,string mimeType) {
			ImageCodecInfo imageCodecInfo=ImageCodecInfo.GetImageEncoders().First(x => x.MimeType==mimeType);
			using(EncoderParameters encoderParameters=new EncoderParameters(1))
			using(MemoryStream memoryStream=new MemoryStream())
			using(Bitmap bitmapCopy=new Bitmap(bitmap)) {
				encoderParameters.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,100L);
				bitmapCopy.Save(memoryStream,imageCodecInfo,encoderParameters);
				return memoryStream.ToArray();
			}
		}

		///<summary>The plan's fields on the document: slot, flip (set, never cleared), rotation and teeth.</summary>
		public static void ApplyPlan(Document document,PhotoShotPlan plan) {
			document.MountItemNum=plan.MountItemNum;
			if(plan.IsFlipped) {
				document.IsFlipped=true;
			}
			document.DegreesRotated=plan.DegreesRotated;
			document.ToothNumbers=plan.ToothNumbers??"";
			if(plan.DateTimeTaken.Year>1880) {
				document.DateCreated=plan.DateTimeTaken;//the clinical time of the photo, not the time it was filed
			}
		}

		///<summary>The category every camera photo goes to (quick photos, photo mounts started from Camera, the Video window; owner,
		///2026-12-03, docs/specs/imaging-camera-photo-category.md): the camera photo category preference (VideoImageCategoryDefault) when it
		///names a category that exists and is not hidden. 0 when it is not set, or names a deleted or hidden category: then the Camera click asks
		///for it. Neither the category selected in the image list nor a photo mount definition's default category is used.</summary>
		public static long GetCameraCategory(long prefCameraCategory,ImagingCapture.UI.ImageCategoryRule imageCategoryRule) {
			if(prefCameraCategory<=0 || imageCategoryRule==null) {
				return 0;
			}
			ImagingCapture.UI.ImageCategoryItem item=imageCategoryRule.Find(prefCameraCategory);
			return item==null || item.IsHidden ? 0 : item.DefNum;
		}
	}

	///<summary>IPhotoStore through OpenPmsDentalBusiness.</summary>
	public sealed class OdPhotoStore:IPhotoStore,ICaptureFiler {
		public bool IsRouted => ImagesCalls.IsOn();
		///<summary>Takes a deleted document (its DocNum) off the statements it was the copy of. A test puts its own here.</summary>
		public Action<long> ActionDetachFromStatements { get; set; }=Statements.DetachDocFromStatements;

		public CaptureFiled FileCapture(CaptureToFile captureToFile) {
			return CaptureSaves.File(captureToFile);
		}

		public List<MountDef> GetPhotoMountDefs() {
			List<MountDef> listMountDefs=MountDefs.GetDeepCopy();
			if(listMountDefs.Count==0) {
				return listMountDefs;
			}
			List<MountItemDef> listMountItemDefs=MountItemDefs.GetAll();
			List<MountItemDefGuide> listGuides=MountItemDefGuides.GetForMountItemDefs(listMountItemDefs.Select(x => x.MountItemDefNum).ToList());
			HashSet<long> hashSetPhotoItemDefs=new HashSet<long>(listGuides.Where(x => x.SlotKind!=MountSlotKind.Radiograph).Select(x => x.MountItemDefNum));
			HashSet<long> hashSetPhotoDefs=new HashSet<long>(listMountItemDefs.Where(x => hashSetPhotoItemDefs.Contains(x.MountItemDefNum)).Select(x => x.MountDefNum));
			return listMountDefs.Where(x => hashSetPhotoDefs.Contains(x.MountDefNum)).ToList();
		}

		public Mount CreateMount(MountDef mountDef,long patNum,long categoryDefNum) {
			Mount mount=Mounts.CreateMountFromDef(mountDef,patNum,categoryDefNum);
			if(IsRouted) {//MA-ROUTE-IMAGES: logged by the API
				return mount;
			}
			string categoryName=Defs.GetDef(DefCat.ImageCats,mount.DocCategory)?.ItemName??"";
			SecurityLogs.MakeLogEntry(EnumPermType.ImageCreate,patNum,"Mount Created: "+mount.Description+" with category "+categoryName);
			return mount;
		}

		public PhotoMountState GetMountState(long mountNum) {
			if(ImageFiles.IsOn) {//READS-IMAGES: one question for all of it
				ImageViewData imageViewData=mountNum<=0 ? null : ImageViewReads.Get(0,mountNum,0);
				if(imageViewData==null) {
					return null;
				}
				List<MountItem> listItems=imageViewData.ListMountItems.ToList();
				return new PhotoMountState { Mount=imageViewData.Mount,ListSlots=PhotoSessionModel.BuildSlots(listItems,imageViewData.ListGuides.ToList(),imageViewData.GetDocumentsOfItems(listItems)) };
			}
			Mount mount=Mounts.GetByNum(mountNum);
			if(mount==null || mount.MountNum==0) {//GetByNum gives an empty mount when there is none
				return null;
			}
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mountNum);
			List<MountItemGuide> listGuides=MountItemGuides.GetForMountItems(listMountItems.Select(x => x.MountItemNum).ToList());
			Document[] arrayDocuments=Documents.GetDocumentsForMountItems(listMountItems);
			return new PhotoMountState { Mount=mount,ListSlots=PhotoSessionModel.BuildSlots(listMountItems,listGuides,arrayDocuments) };
		}

		public Document ImportPhoto(Bitmap bitmap,long categoryDefNum,long patNum) {
			Patient patient=Patients.GetPat(patNum);
			if(patient==null) {
				throw new ApplicationException("The patient was not found.");
			}
			return ImageStore.Import(bitmap,categoryDefNum,ImageType.Photo,patient);
		}

		public void UpdateDocument(Document document,Document documentOld) {
			if(IsRouted) {//MA-ROUTE-IMAGES: the session changes either the teeth or the rotation
				DocumentSaves.Change(document,documentOld,document.ToothNumbers!=documentOld.ToothNumbers ? DocumentGesture.Teeth : DocumentGesture.RotateRight,
					funcGetSize:() => ImageStore.GetImageSize(document));
				return;
			}
			Documents.Update(document,documentOld);
			MountRegroup.MoveAiDrawingsAfterTurn(documentOld,document);
		}

		public Document GetDocument(long docNum) {
			return Documents.GetByNum(docNum,doReturnNullIfNotFound:true);
		}

		public void MoveToRetake(Document document,long mountNum,string slotLabel,long patNum) {
			if(IsRouted) {//MA-ROUTE-IMAGES: one save, with its log
				CaptureSaves.Retake(document,mountNum,"Camera",Guid.Empty);
				return;
			}
			MountItem mountItemUnmounted=ImagingCapture.Save.MountPlacement.CreateUnmountedItem(mountNum,MountItems.GetOne(document.MountItemNum));
			MountItems.Insert(mountItemUnmounted);
			Document documentOld=document.Copy();
			document.MountItemNum=mountItemUnmounted.MountItemNum;
			document.Description=PhotoSessionTexts.GetRetakeDescription(slotLabel);
			try {
				Documents.Update(document,documentOld);
			}
			catch {
				document.MountItemNum=documentOld.MountItemNum;
				document.Description=documentOld.Description;
				try {
					MountItems.Delete(mountItemUnmounted);
				}
				catch(Exception exDelete) {
					exDelete.DoNothing();//an empty unmounted item stays; harmless
				}
				throw;
			}
			try {
				SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,patNum,"Camera session retake: "+RecordReferenceText.Of(RecordKind.Image,document.DocNum)+" moved from "+slotLabel
					+" to an unmounted item of "+RecordReferenceText.Of(RecordKind.Mount,mountNum),document.DocNum,DateTime.MinValue);
			}
			catch(Exception ex) {
				ex.DoNothing();//the photo has moved; a missing log entry must not report the retake as failed
			}
		}

		public void DeleteDocument(Document document,long patNum) {
			Patient patient=Patients.GetPat(patNum);
			if(patient==null) {
				throw new ApplicationException("The patient was not found.");
			}
			string patFolder=PrefC.AtoZfolderUsed==DataStorageType.InDatabase ? "" : ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
			List<long> listDocNumsOfStatements=Statements.GetDocNumsToDetach(new[] { document.DocNum });//SP-STMT: only a statement's document needs the OpenPMS API
			ImageStore.DeleteDocuments(new List<Document> { document },patFolder);
			try {
				Statements.DetachDeletedDocs(listDocNumsOfStatements,ActionDetachFromStatements);//after the delete: the API refuses it for a document that is still there
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//the photo is deleted, so this must not say that it could not be
				OpenPmsDentalBusiness.Api.ApiLog.Write("SP-STMT: document "+document.DocNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" is deleted, but its statement still refers to it: "+ex.Message);
			}
		}

		public void LogEdit(long patNum,string logText,long docNum) {
			if(IsRouted) {
				return;//MA-ROUTE-IMAGES: logged by the API with the change
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,patNum,logText,docNum,DateTime.MinValue);
		}

		public Document ImportVideo(string pathVideo,long categoryDefNum,long patNum) {
			Patient patient=Patients.GetPat(patNum);
			if(patient==null) {
				throw new ApplicationException("The patient was not found.");
			}
			return ImageStore.Import(pathVideo,categoryDefNum,patient);
		}
	}

	///<summary>Texts of the camera session that are stored or logged.</summary>
	public static class PhotoSessionTexts {
		///<summary>The description of a photo moved out of its slot by a retake: "Retake: Upper occlusal".</summary>
		public static string GetRetakeDescription(string slotLabel) {
			return "Retake: "+(slotLabel??"").Trim();
		}
	}
}
