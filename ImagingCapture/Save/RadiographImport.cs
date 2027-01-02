// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace ImagingCapture.Save {
	///<summary>The database and file calls RadiographImport makes, as a thin seam so that its decisions can be tested without a database.
	///OdRadiographStore is the real one; every member is one OpenPmsDentalBusiness call.</summary>
	public interface IRadiographStore {
		///<summary>Defs.GetDef(DefCat.ImageCats,defNum) is not null.</summary>
		bool IsCategoryValid(long defNum);
		///<summary>ImageStore.Import(bytes,...): inserts the document row and writes the file (it deletes its own row when the file write
		///fails, and logs ImageCreate). Throws on failure.</summary>
		Document Import(byte[] bytes,long docCategory,ImageType imageType,Patient patient,string mimeType,string fileExtension);
		///<summary>MountItems.Insert. Throws on failure.</summary>
		void InsertMountItem(MountItem mountItem);
		///<summary>Documents.Update(document,documentOld). Throws on failure.</summary>
		void UpdateDocument(Document document,Document documentOld);
		///<summary>Deletes the document row and its file (ImageStore.DeleteDocuments). Throws on failure.</summary>
		void DeleteDocument(Document document,Patient patient);
		///<summary>MountItems.Delete. Throws on failure.</summary>
		void DeleteMountItem(MountItem mountItem);
		///<summary>Mounts.Update. Throws on failure.</summary>
		void UpdateMount(Mount mount);
		///<summary>SecurityLogs.MakeLogEntry(permType,patNum,logText,fKey,DateTime.MinValue).</summary>
		void MakeLogEntry(EnumPermType permType,long patNum,string logText,long fKey);
		///<summary>The Pearl gate, exactly as ControlImages.PlaceAcquiredBitmapInUI calls it: only when the category is one the office set
		///for automatic upload (Pearl.DoAutoUploadForImageCategory), then Pearl.SetupPearlForSendingSingle and SendOnThread. fileBytes is the
		///saved file: a picture, or a DICOM that is sent as the picture it is shown as.</summary>
		void SendToPearlIfConfigured(Patient patient,Document document,byte[] fileBytes,MountItem mountItem);
		///<summary>IMG-DISP-2: DocumentPairs.Insert. Throws on failure.</summary>
		void InsertDocumentPair(DocumentPair documentPair);
	}

	///<summary>MA-ROUTE-IMAGES: a store that files images through the OpenPMS API, when that area is routed: each member is one save, which writes the security log too.
	///</summary>
	public interface ICaptureFiler {
		bool IsRouted { get; }
		///<summary>CaptureSaves.File.</summary>
		CaptureFiled FileCapture(CaptureToFile captureToFile);
	}

	///<summary>MA-ROUTE-IMAGES: what the X-ray session and the unassigned captures save besides.</summary>
	public interface ICaptureFilingStore:ICaptureFiler {
		///<summary>CaptureSaves.Retake: returns the new unmounted item.</summary>
		MountItem RetakeImage(Document document,long mountNum,Guid sessionGuid);
		///<summary>CaptureSaves.SetSlotRotation.</summary>
		void SetSlotRotation(long mountItemNum,long mountDefNum,int degreesRotated);
		///<summary>CaptureSaves.LogDiscarded.</summary>
		void LogDiscarded(long patNum,DateTime receivedAt,string text);
	}

	///<summary>What RadiographImport.Save did.</summary>
	public sealed class RadiographSaveResult {
		///<summary>The document row, the file and its placement were all written.</summary>
		public bool IsSaved { get; set; }
		///<summary>MA-ROUTE-IMAGES: not saved, because the OpenPMS API could not be reached: the caller keeps the image, and it is saved by itself later (WaitingCaptures).
		///</summary>
		public bool IsWaiting { get; set; }
		///<summary>MA-ROUTE-IMAGES: not saved, because the OpenPMS API refused it: somebody has to file it.</summary>
		public bool IsRefused { get; set; }
		///<summary>MA-ROUTE-IMAGES: the slot had an image by then: this one is a new unmounted item of the mount.</summary>
		public bool IsSlotTaken { get; set; }
		///<summary>MA-ROUTE-IMAGES: the OpenPMS API wrote every line in the security log, also a Recovery's.</summary>
		public bool IsLoggedByApi { get; set; }
		///<summary>Why not, for the red strip "Could not save: ..." (design 7.12). The caller then quarantines the image.</summary>
		public string Error { get; set; }="";
		public RadiographSavePlan Plan { get; set; }
		///<summary>The saved document, or null.</summary>
		public Document Document { get; set; }
		///<summary>The item the document went into: the target slot, or the new unmounted item. Null for a single document.</summary>
		public MountItem MountItem { get; set; }
		///<summary>A new unmounted item (ItemOrder -1) was inserted for it (no slot was free).</summary>
		public bool IsMountItemCreated { get; set; }
		///<summary>A document row was inserted and then deleted again, because a later step failed (design 7.12: MyISAM has no transaction,
		///"so the saver deletes the row when the update fails").</summary>
		public bool IsRowDeleted { get; set; }
		///<summary>Problems after the save that did not undo it (a security-log entry, the mount's provider, Pearl), and the plan's warnings.</summary>
		public List<string> ListWarnings { get; set; }=new List<string>();
		///<summary>MA-ROUTE-IMAGES: saved in another chart, into which the patient was merged meanwhile: where it is, by the patient's name. For the screen only, never logged or stored; "" otherwise.</summary>
		public string MergedText { get; set; }="";
		///<summary>IMG-DISP-2: a pair was stored: Document is the working image (in the target), DocumentOriginal the 16-bit original (in the category
		///for originals), DocumentPair the link row.</summary>
		public bool IsPair { get; set; }
		public Document DocumentOriginal { get; set; }
		public DocumentPair DocumentPair { get; set; }
	}

	///<summary>Stores one captured image for a patient through OpenPmsDentalBusiness public APIs only (design 7.8, 7.9, 7.10, 9.1, 10.8): an 8-bit
	///image as lossless PNG, a 16-bit image as DICOM when the caller allows it, with ImageStore.Import, then one Documents.Update for the
	///fields Import does not set (DateCreated, ProvNum, PrintHeading, WindowingMin/Max) and the placement of MountPlacement. The decisions
	///are RadiographSavePlanner's; this class only orders the calls and undoes a partial save. Runs on the UI thread, like every database
	///write of the session window.
	///
	///On failure nothing of the image stays in the patient's record: the document row (and its file) and a new unmounted item are deleted
	///again, and the caller quarantines the image. Images are never filed to another patient: Patient is the session's bound patient.</summary>
	public sealed class RadiographImport {
		private readonly IRadiographStore _radiographStore;
		private readonly Func<DateTime> _funcNow;

		///<summary>The real store (OpenPmsDentalBusiness).</summary>
		public RadiographImport() : this(new OdRadiographStore(),() => DateTime.Now) {
		}

		public RadiographImport(IRadiographStore radiographStore,Func<DateTime> funcNow) {
			_radiographStore=radiographStore??throw new ArgumentNullException(nameof(radiographStore));
			_funcNow=funcNow??throw new ArgumentNullException(nameof(funcNow));
		}

		///<summary>Saves request.Image. Never throws.</summary>
		public RadiographSaveResult Save(RadiographSaveRequest request) {
			RadiographSaveResult result=new RadiographSaveResult();
			if(request?.Patient==null || request.Patient.PatNum==0) {
				result.Error="The capture session has no patient.";
				return result;
			}
			if(request.Target==null) {
				result.Error="The image has no target.";
				return result;
			}
			//Design 10.6: every save uses the session's PatNum, and an image is never filed to another patient, also not through a stale mount.
			Mount mountTarget=request.Target.Mount;
			if(mountTarget!=null && mountTarget.PatNum!=request.Patient.PatNum) {
				result.Error="The target mount belongs to another patient (patient #"+mountTarget.PatNum+", not "+request.Patient.PatNum
					+"), so the image was not saved.";
				return result;
			}
			if(mountTarget!=null && request.Target.MountItem!=null && request.Target.MountItem.MountNum!=mountTarget.MountNum) {
				result.Error="The target slot belongs to another mount (mount #"+request.Target.MountItem.MountNum+", not "+mountTarget.MountNum
					+"), so the image was not saved.";
				return result;
			}
			bool isCategoryValid;
			try {
				isCategoryValid=request.DocCategory!=0 && _radiographStore.IsCategoryValid(request.DocCategory);
			}
			catch(Exception ex) {
				result.Error="The image category could not be checked: "+ex.Message;
				return result;
			}
			if(!isCategoryValid) {
				result.Error="Image category missing; choose a category.";//design 7.12 "Invalid category", before writing
				return result;
			}
			RadiographSavePlan plan=RadiographSavePlanner.Plan(request,_funcNow());
			result.Plan=plan;
			result.ListWarnings.AddRange(plan.ListWarnings);
			if(!plan.IsSavable) {
				result.Error=plan.Error;
				return result;
			}
			if(_radiographStore is ICaptureFilingStore captureFilingStore && captureFilingStore.IsRouted) {
				return SaveRouted(captureFilingStore,request,plan,result);
			}
			if(plan.IsPair) {
				return SavePair(request,plan,result);
			}
			Document document;
			try {
				document=_radiographStore.Import(plan.FileBytes,request.DocCategory,plan.ImgType,request.Patient,plan.MimeType,plan.FileExtension);
			}
			catch(Exception ex) {
				result.Error=ex.Message;
				return result;
			}
			if(document==null) {
				result.Error="The image was not saved.";
				return result;
			}
			Document documentOld=document.Copy();
			ApplyFields(document,request,plan);
			MountItem mountItem=null;
			RadiographTarget target=request.Target;
			try {
				if(target.Mount!=null) {
					mountItem=target.MountItem;
					if(mountItem==null) {
						mountItem=MountPlacement.CreateUnmountedItem(target.Mount.MountNum);
						_radiographStore.InsertMountItem(mountItem);
						result.IsMountItemCreated=true;
					}
					MountPlacement.ApplyToDocument(document,mountItem,target.Mount.FlipOnAcquire);
					if(result.IsMountItemCreated && target.SlotRecovered!=null) {
						//A recovered capture whose slot is taken keeps that slot's teeth and rotation (design 7.12), as a retake does (7.11).
						document.ToothNumbers=target.SlotRecovered.ToothNumbers??"";
						document.DegreesRotated=target.SlotRecovered.RotateOnAcquire;
					}
				}
				else {
					document.ToothNumbers=(target.ToothNumbers??"").Trim();
				}
				_radiographStore.UpdateDocument(document,documentOld);
			}
			catch(Exception ex) {
				result.Error=ex.Message;
				Undo(document,result.IsMountItemCreated ? mountItem : null,request.Patient,result);
				result.IsMountItemCreated=false;
				return result;
			}
			result.IsSaved=true;
			result.Document=document;
			result.MountItem=mountItem;
			AfterSave(request,plan,document,mountItem,result);
			return result;
		}

		///<summary>MA-ROUTE-IMAGES: the same image, place, pair, provider and lines in the security log, in one save, all of it or nothing. An image whose slot was filled
		///meanwhile goes beside it, unmounted.</summary>
		private RadiographSaveResult SaveRouted(ICaptureFilingStore captureFilingStore,RadiographSaveRequest request,RadiographSavePlan plan,RadiographSaveResult result) {
			CaptureToFile captureToFile=ToCapture(request,plan);
			CaptureFiled captureFiled;
			try {
				try {
					captureFiled=captureFilingStore.FileCapture(captureToFile);
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code=="slot_taken" && !captureToFile.IsExtra) {
					captureToFile.IsExtra=true;//with its slot, whose teeth and rotation it keeps
					if(captureToFile.Description!="") {//else the API names it by its slot itself
						captureToFile.Description=Recovery.CaptureRecoveryText.GetRecoveredLabel(request.Target.GetLabel())+" - "+captureToFile.Description;
					}
					captureFiled=captureFilingStore.FileCapture(captureToFile);
					result.IsSlotTaken=true;
				}
			}
			catch(Exception ex) {
				result.Error=ex.Message;
				result.IsWaiting=ex is ApiException apiException && CaptureSaves.IsToWait(apiException);
				result.IsRefused=!result.IsWaiting;
				return result;
			}
			result.IsSaved=true;
			result.IsLoggedByApi=true;
			result.Document=captureFiled.Document;
			result.MountItem=captureFiled.MountItem;
			result.IsMountItemCreated=captureFiled.MountItem!=null && captureFiled.MountItem.ItemOrder==MountPlacement.ItemOrderUnmounted;
			if(captureFiled.DocumentOriginal!=null) {
				result.IsPair=true;
				result.DocumentOriginal=captureFiled.DocumentOriginal;
				result.DocumentPair=new DocumentPair { DocNumOriginal=captureFiled.DocumentOriginal.DocNum,DocNumDisplay=captureFiled.Document.DocNum,CaptureId=captureToFile.CaptureId,
					Rendering=captureToFile.Rendering,Adjustments=captureToFile.Adjustments,ImagingDeviceNum=captureToFile.ImagingDeviceNum };
			}
			if(request.Target.Mount!=null && request.ProvNum!=0) {
				request.Target.Mount.ProvNum=request.ProvNum;//as it is stored now
			}
			result.MergedText=Recovery.CaptureRecoveryText.GetMergedText(request.Patient.PatNum,captureFiled);
			try {
				//Also when it was in the chart already: the answer to its save was lost, so it was not sent then. One that was sent is not sent again (PearlRequests.CanSendToPearl).
				_radiographStore.SendToPearlIfConfigured(request.Patient,result.Document,plan.IsPair ? plan.DisplayFileBytes : plan.FileBytes,result.MountItem);
			}
			catch(Exception ex) {
				result.ListWarnings.Add("The image could not be sent for analysis: "+ex.Message);
			}
			return result;
		}

		///<summary>What the plan says, as the OpenPMS API takes it.</summary>
		public static CaptureToFile ToCapture(RadiographSaveRequest request,RadiographSavePlan plan) {
			RadiographTarget target=request.Target;
			CaptureToFile captureToFile=new CaptureToFile { CaptureKey=request.CaptureKey,PatNum=request.Patient.PatNum,DateCreated=plan.DateCreated,ProvNum=request.ProvNum,
				ImgType=plan.ImgType,PrintHeading=plan.PrintHeading,Description=GetDescription(request,plan)??"",ImagingDeviceNum=request.ImagingDeviceNum,Recovery=request.Recovery,
				LogText=(plan.IsPair ? plan.DisplayCaptureLogText : plan.CaptureLogText)??"" };
			if(target.Mount==null) {
				captureToFile.ToothNumbers=(target.ToothNumbers??"").Trim();
			}
			else {
				captureToFile.MountNum=target.Mount.MountNum;
				captureToFile.IsExtra=target.MountItem==null;
				captureToFile.MountItemNum=target.MountItem?.MountItemNum??target.SlotRecovered?.MountItemNum??0;//0: its slot is no longer in the mount
				if(captureToFile.MountItemNum==0) {
					captureToFile.ToothNumbers=target.SlotRecovered?.ToothNumbers??"";
				}
			}
			if(!plan.IsPair) {
				captureToFile.ListImages.Add(new CaptureImage { File=ImageFile.Of(plan.FileBytes),Extension=plan.FileExtension,DocCategory=request.DocCategory,
					WindowingMin=plan.WindowingMin,WindowingMax=plan.WindowingMax });
				return captureToFile;
			}
			captureToFile.ListImages.Add(new CaptureImage { Role="Original",File=ImageFile.Of(plan.FileBytes),Extension=plan.FileExtension,DocCategory=plan.RawCategory,
				Description=plan.OriginalDescription??"",WindowingMin=plan.WindowingMin,WindowingMax=plan.WindowingMax });
			captureToFile.ListImages.Add(new CaptureImage { Role="Display",File=ImageFile.Of(plan.DisplayFileBytes),Extension=RadiographSavePlanner.ExtensionPng,
				DocCategory=request.DocCategory });
			captureToFile.CaptureId=plan.Metadata?.CaptureId??"";
			captureToFile.Rendering=plan.DisplayRendering??"";
			captureToFile.Adjustments=plan.DisplayAdjustments??"";
			return captureToFile;
		}

		///<summary>request.Description, with a word about an image whose rows did not all arrive. Of a pair, the original alone says it: the display image
		///is the sensor software's own.</summary>
		private static string GetDescription(RadiographSaveRequest request,RadiographSavePlan plan) {
			return plan.IsPair ? request.Description : RadiographSavePlanner.GetDescription(request.Description,request.Image);
		}

		///<summary>The fields Import does not set (design 9.1, 10.8). Description stays empty for a slot; the session sets "Retake: ..." when it
		///moves a retake (design 7.11), and the quarantine window passes "Recovered: ..." (request.Description). Note stays for users.</summary>
		public static void ApplyFields(Document document,RadiographSaveRequest request,RadiographSavePlan plan) {
			document.DateCreated=plan.DateCreated;
			document.ProvNum=request.ProvNum;
			document.PrintHeading=plan.PrintHeading;
			document.WindowingMin=plan.WindowingMin;
			document.WindowingMax=plan.WindowingMax;
			document.ImgType=plan.ImgType;
			string description=GetDescription(request,plan);
			if(description!=null) {
				document.Description=description;
			}
			if(document.Description==null) {
				document.Description="";
			}
		}

		private void AfterSave(RadiographSaveRequest request,RadiographSavePlan plan,Document document,MountItem mountItem,RadiographSaveResult result) {
			long patNum=request.Patient.PatNum;
			if(plan.CaptureLogText!=null) {
				try {
					_radiographStore.MakeLogEntry(EnumPermType.ImageCreate,patNum,plan.CaptureLogText,document.DocNum);
				}
				catch(Exception ex) {
					result.ListWarnings.Add("The capture details could not be written to the security log: "+ex.Message);
				}
			}
			Mount mount=request.Target.Mount;
			if(mount!=null && mount.ProvNum!=request.ProvNum) {//design 10.8: the provider applies to mount.ProvNum too
				long provNumOld=mount.ProvNum;
				try {
					mount.ProvNum=request.ProvNum;
					_radiographStore.UpdateMount(mount);
				}
				catch(Exception ex) {
					mount.ProvNum=provNumOld;
					result.ListWarnings.Add("The mount's provider could not be set: "+ex.Message);
				}
			}
			//Owner, 2026-12-23: every X-ray in a category set for it goes to the automatic image analysis, 16-bit ones too, as the picture they are
			//shown as (Pearl.CreateBitmapForSending); the 16-bit file never leaves the office. Until then only 8-bit X-rays went.
			try {
				_radiographStore.SendToPearlIfConfigured(request.Patient,document,plan.FileBytes,mountItem);
			}
			catch(Exception ex) {
				result.ListWarnings.Add("The image could not be sent for analysis: "+ex.Message);
			}
		}

		///<summary>IMG-DISP-2, design 4.6 "Order of writes" (MyISAM has no transactions): (2) the original into RawCategory with its fields and no mount
		///item, (3) the working image into the session's category with its fields and placement, (4) the link row, (5) the capture entry. A failure in
		///2 to 4 deletes what was written, in reverse order, and the caller quarantines the image with its rendering; an undo that fails names the
		///DocNums to delete by hand. A failure in 5 is a warning.</summary>
		private RadiographSaveResult SavePair(RadiographSaveRequest request,RadiographSavePlan plan,RadiographSaveResult result) {
			RadiographTarget target=request.Target;
			bool isRawCategoryValid;
			try {
				isRawCategoryValid=_radiographStore.IsCategoryValid(plan.RawCategory);
			}
			catch(Exception ex) {
				result.Error="The category for 16-bit originals could not be checked: "+ex.Message;
				return result;
			}
			if(!isRawCategoryValid) {
				result.Error="The category for 16-bit originals no longer exists; choose one in Capture settings.";
				return result;
			}
			//(2) The original: today's DICOM, its window and fields, the slot's tooth numbers and orientation, but no mount item.
			Document documentOriginal;
			try {
				documentOriginal=_radiographStore.Import(plan.FileBytes,plan.RawCategory,plan.ImgType,request.Patient,plan.MimeType,plan.FileExtension);
			}
			catch(Exception ex) {
				result.Error=ex.Message;
				return result;
			}
			if(documentOriginal==null) {
				result.Error="The 16-bit original was not saved.";
				return result;
			}
			try {
				Document documentOriginalOld=documentOriginal.Copy();
				ApplyFields(documentOriginal,request,plan);
				documentOriginal.Description=plan.OriginalDescription;
				ApplyOrientation(documentOriginal,target);
				documentOriginal.MountItemNum=0;
				_radiographStore.UpdateDocument(documentOriginal,documentOriginalOld);
			}
			catch(Exception ex) {
				result.Error=ex.Message;
				UndoPair(null,null,null,documentOriginal,request.Patient,result);
				return result;
			}
			//(3) The working image: the display image as the source made it, window 0/0, in the target exactly as today.
			Document document;
			try {
				document=_radiographStore.Import(plan.DisplayFileBytes,request.DocCategory,plan.ImgType,request.Patient,RadiographSavePlanner.MimePng,
					RadiographSavePlanner.ExtensionPng);
			}
			catch(Exception ex) {
				result.Error=ex.Message;
				UndoPair(null,null,null,documentOriginal,request.Patient,result);
				return result;
			}
			if(document==null) {
				result.Error="The working image was not saved.";
				UndoPair(null,null,null,documentOriginal,request.Patient,result);
				return result;
			}
			MountItem mountItem=null;
			bool isMountItemCreated=false;
			try {
				Document documentOld=document.Copy();
				ApplyFields(document,request,plan);
				document.WindowingMin=0;
				document.WindowingMax=0;
				if(target.Mount!=null) {
					mountItem=target.MountItem;
					if(mountItem==null) {
						mountItem=MountPlacement.CreateUnmountedItem(target.Mount.MountNum);
						_radiographStore.InsertMountItem(mountItem);
						isMountItemCreated=true;
					}
					MountPlacement.ApplyToDocument(document,mountItem,target.Mount.FlipOnAcquire);
					if(isMountItemCreated && target.SlotRecovered!=null) {
						document.ToothNumbers=target.SlotRecovered.ToothNumbers??"";
						document.DegreesRotated=target.SlotRecovered.RotateOnAcquire;
					}
				}
				else {
					document.ToothNumbers=(target.ToothNumbers??"").Trim();
				}
				_radiographStore.UpdateDocument(document,documentOld);
			}
			catch(Exception ex) {
				result.Error=ex.Message;
				UndoPair(null,document,isMountItemCreated ? mountItem : null,documentOriginal,request.Patient,result);
				return result;
			}
			//(4) The link.
			DocumentPair documentPair=new DocumentPair {
				DocNumOriginal=documentOriginal.DocNum,
				DocNumDisplay=document.DocNum,
				CaptureId=plan.Metadata?.CaptureId??"",
				Rendering=plan.DisplayRendering??"",
				Adjustments=plan.DisplayAdjustments??"",
				ImagingDeviceNum=request.ImagingDeviceNum,
				DateTCreated=_funcNow(),
			};
			try {
				_radiographStore.InsertDocumentPair(documentPair);
			}
			catch(Exception ex) {
				result.Error="The two images could not be linked: "+ex.Message;
				UndoPair(null,document,isMountItemCreated ? mountItem : null,documentOriginal,request.Patient,result);
				return result;
			}
			result.IsSaved=true;
			result.IsPair=true;
			result.Document=document;
			result.DocumentOriginal=documentOriginal;
			result.DocumentPair=documentPair;
			result.MountItem=mountItem;
			result.IsMountItemCreated=isMountItemCreated;
			//(5) The capture entry of the working image (as for an 8-bit capture), naming the original; the DICOM keeps its own in its header.
			try {
				_radiographStore.MakeLogEntry(EnumPermType.ImageCreate,request.Patient.PatNum,plan.DisplayCaptureLogText.TrimEnd('.')+", "
					+RadiographSavePlanner.DisplayImageText+" "+RecordReferenceText.Of(RecordKind.Image,documentOriginal.DocNum)+".",document.DocNum);
			}
			catch(Exception ex) {
				result.ListWarnings.Add("The capture details could not be written to the security log: "+ex.Message);
			}
			Mount mount=target.Mount;
			if(mount!=null && mount.ProvNum!=request.ProvNum) {
				long provNumOld=mount.ProvNum;
				try {
					mount.ProvNum=request.ProvNum;
					_radiographStore.UpdateMount(mount);
				}
				catch(Exception ex) {
					mount.ProvNum=provNumOld;
					result.ListWarnings.Add("The mount's provider could not be set: "+ex.Message);
				}
			}
			//Design 4.9, Q7: the working image goes to the automatic image analysis under its category's rule, as an 8-bit capture; the original never.
			try {
				_radiographStore.SendToPearlIfConfigured(request.Patient,document,plan.DisplayFileBytes,mountItem);
			}
			catch(Exception ex) {
				result.ListWarnings.Add("The image could not be sent for analysis: "+ex.Message);
			}
			return result;
		}

		///<summary>The slot's tooth numbers, rotation and flip on a document that is not in the mount (the pair's original, design 4.6): as
		///MountPlacement.ApplyToDocument sets them for a slot, or the banner's teeth for a single image.</summary>
		private static void ApplyOrientation(Document document,RadiographTarget target) {
			if(target.Mount!=null && target.MountItem!=null) {
				if(target.Mount.FlipOnAcquire) {
					document.IsFlipped=true;
				}
				document.DegreesRotated=target.MountItem.RotateOnAcquire;
				document.ToothNumbers=target.MountItem.ToothNumbers??"";
				return;
			}
			if(target.Mount!=null && target.SlotRecovered!=null) {
				document.DegreesRotated=target.SlotRecovered.RotateOnAcquire;
				document.ToothNumbers=target.SlotRecovered.ToothNumbers??"";
				return;
			}
			document.ToothNumbers=target.Mount==null ? (target.ToothNumbers??"").Trim() : "";
		}

		///<summary>Undoes a pair save in reverse order: the working image (row and file), a new unmounted item, then the original. The link row is
		///never written when this runs. An undo that fails names the DocNums to delete by hand.</summary>
		private void UndoPair(DocumentPair documentPair,Document document,MountItem mountItemCreated,Document documentOriginal,Patient patient,
			RadiographSaveResult result)
		{
			List<long> listLeft=new List<long>();
			if(document!=null) {
				try {
					_radiographStore.DeleteDocument(document,patient);
				}
				catch(Exception ex) {
					listLeft.Add(document.DocNum);
					result.Error+=" ("+ex.Message+")";
				}
			}
			if(mountItemCreated!=null && document!=null && !listLeft.Contains(document.DocNum)) {
				try {
					_radiographStore.DeleteMountItem(mountItemCreated);
				}
				catch(Exception ex) {
					result.ListWarnings.Add("An empty unmounted item was left in the mount: "+ex.Message);
				}
			}
			if(documentOriginal!=null) {
				try {
					_radiographStore.DeleteDocument(documentOriginal,patient);
				}
				catch(Exception ex) {
					listLeft.Add(documentOriginal.DocNum);
					result.Error+=" ("+ex.Message+")";
				}
			}
			result.IsRowDeleted=listLeft.Count==0;
			if(listLeft.Count>0) {
				result.Error+=" The new documents could not all be deleted again; delete image #"+string.Join(" and ",listLeft)+" by hand.";
			}
		}

		///<summary>Deletes what a failed save left: the document (row and file), then a new unmounted item. A delete that fails is reported in
		///Error, because the row then still exists.</summary>
		private void Undo(Document document,MountItem mountItemCreated,Patient patient,RadiographSaveResult result) {
			try {
				_radiographStore.DeleteDocument(document,patient);
				result.IsRowDeleted=true;
			}
			catch(Exception ex) {
				result.Error+=" The new document could not be deleted again ("+ex.Message+"); delete image #"+document.DocNum+" by hand.";
				return;//the item still holds the document
			}
			if(mountItemCreated==null) {
				return;
			}
			try {
				_radiographStore.DeleteMountItem(mountItemCreated);
			}
			catch(Exception ex) {
				result.ListWarnings.Add("An empty unmounted item was left in the mount: "+ex.Message);
			}
		}
	}

	///<summary>IRadiographStore through OpenPmsDentalBusiness. Not exercised by the unit tests, which have no database.</summary>
	public sealed class OdRadiographStore:IRadiographStore,ICaptureFilingStore {
		public bool IsRouted => ImagesCalls.IsOn();

		public CaptureFiled FileCapture(CaptureToFile captureToFile) {
			return CaptureSaves.File(captureToFile);
		}

		public MountItem RetakeImage(Document document,long mountNum,Guid sessionGuid) {
			return CaptureSaves.Retake(document,mountNum,"Xray",sessionGuid);
		}

		public void SetSlotRotation(long mountItemNum,long mountDefNum,int degreesRotated) {
			CaptureSaves.SetSlotRotation(mountItemNum,mountDefNum,degreesRotated);
		}

		public void LogDiscarded(long patNum,DateTime receivedAt,string text) {
			CaptureSaves.LogDiscarded(patNum,receivedAt,text);
		}

		public bool IsCategoryValid(long defNum) {
			return Defs.GetDef(DefCat.ImageCats,defNum)!=null;
		}

		public Document Import(byte[] bytes,long docCategory,ImageType imageType,Patient patient,string mimeType,string fileExtension) {
			return ImageStore.Import(bytes,docCategory,imageType,patient,mimeType,fileExtension);
		}

		public void InsertMountItem(MountItem mountItem) {
			MountItems.Insert(mountItem);
		}

		public void UpdateDocument(Document document,Document documentOld) {
			if(IsRouted) {//MA-ROUTE-IMAGES: the session's Rotate
				DocumentSaves.Change(document,documentOld,DocumentGesture.RotateRight,funcGetSize:() => ImageStore.GetImageSize(document));
				return;
			}
			Documents.Update(document,documentOld);
			MountRegroup.MoveAiDrawingsAfterTurn(documentOld,document);
		}

		public void DeleteDocument(Document document,Patient patient) {
			string patFolder="";
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ || CloudStorage.IsCloudStorage) {
				patFolder=ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
			}
			ImageStore.DeleteDocuments(new List<Document> { document },patFolder);
		}

		public void DeleteMountItem(MountItem mountItem) {
			MountItems.Delete(mountItem);
		}

		public void UpdateMount(Mount mount) {
			Mounts.Update(mount);
		}

		public void MakeLogEntry(EnumPermType permType,long patNum,string logText,long fKey) {
			SecurityLogs.MakeLogEntry(permType,patNum,logText,fKey,DateTime.MinValue);
		}

		public void SendToPearlIfConfigured(Patient patient,Document document,byte[] fileBytes,MountItem mountItem) {
			if(!OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
				return;
			}
			using(Bitmap bitmap=OpenPmsDentalBusiness.Bridges.Pearl.CreateBitmapForSending(document,fileBytes)) {
				if(bitmap==null) {
					return;
				}
				//SetupPearlForSendingSingle copies the bitmap, as it does for ControlImages.
				OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(patient,document,bitmap,mountItem:mountItem);
				pearl?.SendOnThread();
			}
		}

		public void InsertDocumentPair(DocumentPair documentPair) {
			DocumentPairs.Insert(documentPair);
		}
	}
}
