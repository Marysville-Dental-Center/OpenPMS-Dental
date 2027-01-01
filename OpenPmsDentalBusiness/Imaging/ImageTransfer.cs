// BUGS-IMAGES 1 and 2 (docs/specs/api-images-forms.md, section 9): an image, or a mount with its images, moved to another patient, and copied by
// paste. A move keeps the rows: the image's number, teeth, provider, note, signature, filters, drawings and its pair stay as they are, and only the
// patient, the file and its name change. A copy is a new image with everything of the original but its signature. Both used to be one paste that
// kept only the crop, rotation, flip, description and window, and the move then deleted the original.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CodeBase;
using OpenPmsDentalBusiness.FileIO;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness {
	///<summary>One image of a move, for Documents.MoveToPatient: what the row must still hold, and what it holds afterwards.</summary>
	public class DocumentMove {
		public long DocNum;
		public string FileNameOld="";
		public string FileNameNew="";
		public long MountItemNumOld;
		public long MountItemNumNew;
		public string DescriptionNew="";
		public string ToothNumbersNew="";
		public long DocCategoryNew;
	}

	///<summary>Move to Patient and Paste (inside the program), without their windows. Client side, like ImageStore: files are copied here.</summary>
	public static class ImageTransfer {
		#region Move
		///<summary>What a move did: Error "" when it was moved, else why nothing was changed. Warning: moved, but something is left to do.</summary>
		public class MoveResult {
			public string Error="";
			public string Warning="";
			///<summary>The images that moved, the other images of X-ray pairs included.</summary>
			public List<long> ListDocNums=new List<long>();
		}

		///<summary>Why these images, and the mount when mountNum is not 0, may not leave their patient, or "": Delete's checks (a task, a lab order, a
		///sheet that shows it), and a statement or a signed treatment plan whose document it is, which belong to this patient's account.</summary>
		public static string GetMoveRefusal(List<Document> listDocuments,long mountNum) {
			foreach(Document document in listDocuments) {
				string what=Lans.g("ContrImages","The image")+" ("+Defs.GetName(DefCat.ImageCats,document.DocCategory)+", "
					+document.DateCreated.ToShortDateString()+") ";
				TaskAttachment? taskAttachment=TaskAttachments.GetOneByDocNum(document.DocNum);
				if(taskAttachment!=null) {
					return what+Lans.g("ContrImages","is attached to")+" "+new StoredTextNamer().GetShownOne(RecordKind.Task,taskAttachment.TaskNum,isShort:false)
						+". "+Lans.g("ContrImages","Detach it first; nothing was moved.");
				}
				if(EhrLabImages.GetFirstLabForDocNum(document.DocNum)!=null) {
					return what+Lans.g("ContrImages","is attached to a lab order. Detach it first; nothing was moved.");
				}
				List<Sheet> listSheets=Sheets.GetForDocument(document.DocNum);
				if(listSheets.Count>0) {
					return what+Lans.g("ContrImages","is shown on sheets with the following dates; nothing was moved:")+GetDates(listSheets);
				}
				if(Statements.HasStatementForDoc(document.DocNum)) {
					return what+Lans.g("ContrImages","is a statement of this patient's account; nothing was moved.");
				}
				if(TreatPlans.HasTreatPlanForDoc(document.DocNum)) {
					return what+Lans.g("ContrImages","is a signed treatment plan of this patient; nothing was moved.");
				}
			}
			if(mountNum!=0) {
				List<Sheet> listSheets=Sheets.GetForMount(mountNum);
				if(listSheets.Count>0) {
					return Lans.g("ContrImages","The mount is shown on sheets with the following dates; nothing was moved:")+GetDates(listSheets);
				}
			}
			return "";
		}

		private static string GetDates(List<Sheet> listSheets) {
			return "\r\n"+string.Join("\r\n",listSheets.Select(x => x.DateTimeSheet.ToShortDateString()));
		}

		///<summary>Moves images to another patient: the single images of listDocumentsSeen, or, with mountSeen, the mount and the images in it as the
		///window saw them. The other image of an X-ray pair goes along. Everything is checked first; then every file is copied into the other
		///patient's folder and compared with the original; then the rows change, all or none; then the old files go. So a failure or a stop leaves the
		///images where they were, or at worst a file too many, never an image less. The caller has checked the permissions. funcGetRefusal: why these may not leave their patient
		///now, asked for only when the OpenPMS API refused; null reads it from the database.</summary>
		public static MoveResult Move(List<Document> listDocumentsSeen,Mount? mountSeen,Patient patientFrom,Patient patientTo,Func<string>? funcGetRefusal=null) {
			MoveResult moveResult=new MoveResult();
			if(patientFrom.PatNum==patientTo.PatNum) {
				moveResult.Error=Lans.g("ContrImages","This is the same patient; nothing was moved.");
				return moveResult;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				try {
					moveResult.ListDocNums=MountSaves.Move(listDocumentsSeen,mountSeen,patientTo.PatNum,x => ImageStore.GetImageSize(x),out int _);//the API removes files that are left
				}
				catch(Api.ApiException ex) when(ex is Api.ApiPreconditionFailedException || ex is Api.ApiDeletedElsewhereException) {
					moveResult.Error=MountRegroup.TextChangedElsewhere;
				}
				catch(Api.ApiException ex) {
					//Something was attached since the caller asked. The API does not say to what, and the program names it, with the dates of the sheets.
					string refusal=ex.Status!=409 ? "" : funcGetRefusal!=null ? funcGetRefusal() : ImageFiles.IsOn ? ""
						: GetMoveRefusal(listDocumentsSeen.Concat(DocumentPairs.GetPartners(listDocumentsSeen)).ToList(),mountSeen?.MountNum??0);
					moveResult.Error=refusal!="" ? refusal : Lans.g("ContrImages","The images could not be moved:")+" "+ex.Message+(ex.NameOnASheet=="" ? "" : ": "+ex.NameOnASheet);
				}
				if(moveResult.Error=="") {//this program made these pictures
					string folderOld=ImageFiles.IsOn ? "" : ImageStore.GetPatientFolder(patientFrom,ImageStore.GetPreferredAtoZpath());
					listDocumentsSeen.ForEach(x => ImageStore.DeleteThumbnailOfDeletedDocument(x,folderOld));
					if(mountSeen!=null) {
						ImageStore.DeleteThumbnailOfDeletedMount(mountSeen,folderOld);
					}
				}
				return moveResult;
			}
			List<Document> listDocuments=Documents.GetByNums(listDocumentsSeen.Select(x => x.DocNum).ToList());
			if(listDocuments.Count!=listDocumentsSeen.Count || listDocuments.Any(x => x.PatNum!=patientFrom.PatNum)
				|| listDocumentsSeen.Any(x => !MountRegroup.IsUnchanged(listDocuments.Find(y => y.DocNum==x.DocNum),x)))
			{
				moveResult.Error=MountRegroup.TextChangedElsewhere;
				return moveResult;
			}
			HashSet<long> hashSetMountItemNums=new HashSet<long>();
			if(mountSeen!=null) {
				if(Mounts.GetByNum(mountSeen.MountNum).PatNum!=patientFrom.PatNum) {
					moveResult.Error=MountRegroup.TextChangedElsewhere;
					return moveResult;
				}
				List<MountItem> listMountItems=MountItems.GetItemsForMount(mountSeen.MountNum);
				hashSetMountItemNums=listMountItems.Select(x => x.MountItemNum).ToHashSet();
				if(Documents.GetDocumentsForMountItems(listMountItems).Any(x => x!=null && listDocuments.All(y => y.DocNum!=x.DocNum))) {
					moveResult.Error=MountRegroup.TextChangedElsewhere;//an image was put into the mount meanwhile
					return moveResult;
				}
			}
			listDocuments.AddRange(DocumentPairs.GetPartners(listDocuments));
			moveResult.Error=GetMoveRefusal(listDocuments,mountSeen?.MountNum??0);
			if(moveResult.Error!="") {
				return moveResult;
			}
			string folderFrom=ImageStore.GetPatientFolder(patientFrom,ImageStore.GetPreferredAtoZpath());
			string folderTo=ImageStore.GetPatientFolder(patientTo,ImageStore.GetPreferredAtoZpath());
			bool hasFiles=PrefC.AtoZfolderUsed!=DataStorageType.InDatabase;
			List<DocumentMove> listMoves=new List<DocumentMove>();
			List<MountRegroup.SinglePlan> listSinglePlans=new List<MountRegroup.SinglePlan>();
			List<string> listFilesCopied=new List<string>();
			try {
				foreach(Document document in listDocuments) {
					Document documentNew=document;
					if(document.MountItemNum!=0 && !hashSetMountItemNums.Contains(document.MountItemNum)) {
						//The other image of the pair is in a mount that stays: it leaves it as Save as Single Image does, with its AI drawings.
						MountRegroup.SinglePlan? singlePlan=PlanOutOfMount(document,folderFrom);
						documentNew=singlePlan?.Document??document.Copy();
						documentNew.MountItemNum=0;
						if(singlePlan!=null) {
							listSinglePlans.Add(singlePlan);
						}
					}
					string fileNameNew=GetFileNameNew(document,patientTo,hasFiles ? folderTo : "");
					listMoves.Add(new DocumentMove { DocNum=document.DocNum,FileNameOld=document.FileName,FileNameNew=fileNameNew,
						MountItemNumOld=document.MountItemNum,MountItemNumNew=documentNew.MountItemNum,DescriptionNew=documentNew.Description,
						ToothNumbersNew=documentNew.ToothNumbers,DocCategoryNew=documentNew.DocCategory });
					if(!hasFiles) {
						continue;
					}
					string pathFrom=StoredFiles.GetPath(folderFrom,document);
					string pathTo=FileAtoZ.CombinePaths(folderTo,fileNameNew);
					CopyFileChecked(pathFrom,pathTo);
					listFilesCopied.Add(pathTo);
				}
			}
			catch(Exception ex) {
				DeleteFiles(listFilesCopied);
				moveResult.Error=Lans.g("ContrImages","The images could not be copied to the other patient, so nothing was moved:")+" "+ex.Message;
				return moveResult;
			}
			string error="";
			try {
				if(!Documents.MoveToPatient(listMoves,mountSeen?.MountNum??0,patientFrom.PatNum,patientTo.PatNum)) {
					error=MountRegroup.TextChangedElsewhere;
				}
			}
			catch(Exception ex) {
				error=Lans.g("ContrImages","The images could not be moved:")+" "+ex.Message;//perhaps after the rows had changed: look
			}
			//Which file of the two goes is decided by the row as it is now, image by image, so no image is ever left without its file, whatever
			//happened above. When the rows cannot be read, both files stay.
			List<Document> listDocumentsNow;
			try {
				listDocumentsNow=Documents.GetByNums(listMoves.Select(x => x.DocNum).ToList());
			}
			catch(Exception ex) {
				moveResult.Error=error!="" ? error : Lans.g("ContrImages","The images could not be moved:")+" "+ex.Message;
				return moveResult;
			}
			List<DocumentMove> listMovesNotDone=listMoves.FindAll(x => !listDocumentsNow.Any(y => y.DocNum==x.DocNum && y.PatNum==patientTo.PatNum
				&& y.FileName==x.FileNameNew));
			if(hasFiles) {
				DeleteFiles(listMovesNotDone.Select(x => FileAtoZ.CombinePaths(folderTo,x.FileNameNew)).ToList());
			}
			listMoves=listMoves.Except(listMovesNotDone).ToList();
			if(listMoves.Count==0) {
				moveResult.Error=error;
				return moveResult;
			}
			if(listMovesNotDone.Count>0) {
				moveResult.Warning=error;
			}
			listDocuments=listDocuments.FindAll(x => listMoves.Any(y => y.DocNum==x.DocNum));
			//Moved from here on: what is left is the old files, the drawings of an image that left its mount, and the Audit Trail.
			moveResult.ListDocNums=listMoves.Select(x => x.DocNum).ToList();
			foreach(MountRegroup.SinglePlan singlePlan in listSinglePlans.Where(x => moveResult.ListDocNums.Contains(x.Document.DocNum))) {
				singlePlan.ListImageDraws.ForEach(x => ImageDraws.Update(x));
				if(singlePlan.MountItemToDelete!=null) {
					MountItems.Delete(singlePlan.MountItemToDelete);
				}
			}
			WriteMoveLogs(listDocuments,listMoves,mountSeen,patientFrom.PatNum,patientTo.PatNum);
			List<string> listFilesLeft=new List<string>();
			foreach(Document document in listDocuments) {
				if(hasFiles && !DeleteFile(StoredFiles.GetPath(folderFrom,document))) {
					listFilesLeft.Add(document.FileName);
				}
				ImageStore.DeleteThumbnailOfDeletedDocument(document,folderFrom);
			}
			if(mountSeen!=null) {
				ImageStore.DeleteThumbnailOfDeletedMount(mountSeen,folderFrom);
			}
			if(listFilesLeft.Count>0) {
				moveResult.Warning=Lans.g("ContrImages","The images were moved, but these files could not be deleted from the first patient's folder:")
					+"\r\n"+string.Join("\r\n",listFilesLeft);
			}
			return moveResult;
		}

		///<summary>Save as Single Image's plan for an image whose mount stays with the old patient, or null when its mount or slot is gone.</summary>
		private static MountRegroup.SinglePlan? PlanOutOfMount(Document document,string patFolder) {
			MountItem? mountItem=MountItems.GetOne(document.MountItemNum);
			Mount? mount=mountItem==null ? null : Mounts.GetByNum(mountItem.MountNum);
			if(mountItem==null || mount==null || mount.MountNum==0) {
				return null;
			}
			List<ImageDraw> listImageDraws=ImageDraws.RefreshForDoc(document.DocNum);
			Size size=listImageDraws.Any(x => MountRegroup.IsImageDrawInMount(x,document.DocNum,mount.MountNum))
				? ImageStore.GetImageSize(document,patFolder) : Size.Empty;
			string teeth=string.IsNullOrWhiteSpace(mountItem.ToothNumbers) ? "" : Tooth.DisplayRange(mountItem.ToothNumbers);
			string slotLabel=MountRegroup.GetSlotLabel(MountItemGuides.GetForMountItem(mountItem.MountItemNum)?.GuideLabel,teeth,mountItem.ItemOrder);
			return MountRegroup.PlanSingle(mount,mountItem,document,slotLabel,listImageDraws,size);
		}

		///<summary>The name the image gets in the other patient's folder, as a new image of that patient is named: one no row and no file there has.
		///</summary>
		private static string GetFileNameNew(Document document,Patient patientTo,string folderTo) {
			string fileName=Documents.GetUniqueFileNameForPatient(patientTo,document.DocNum,Path.GetExtension(document.FileName));
			while(folderTo!="" && FileAtoZ.Exists(FileAtoZ.CombinePaths(folderTo,fileName))) {
				fileName="x"+fileName;
			}
			return fileName;
		}

		///<summary>Copies one file and compares the copy with the original; throws, and leaves nothing behind, when that fails or when the original could
		///not be deleted afterwards (in use, read-only). While it is written the copy has a name Images passes over, so no other computer takes it
		///for a new image.</summary>
		private static void CopyFileChecked(string pathFrom,string pathTo) {
			if(!FileAtoZ.Exists(pathFrom)) {
				throw new FileNotFoundException(Lans.g("ContrImages","This image's file is missing:")+" "+Path.GetFileName(pathFrom));
			}
			if(CloudStorage.IsCloudStorage) {
				FileAtoZ.Copy(pathFrom,pathTo,FileAtoZSourceDestination.AtoZToAtoZ);
				if(!FileAtoZ.Exists(pathTo)) {
					throw new IOException(Lans.g("ContrImages","The copy was not found:")+" "+Path.GetFileName(pathTo));
				}
				return;
			}
			using(new FileStream(pathFrom,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {
				//opened only to know that nobody has it open and that it may be deleted
			}
			string pathPart=Path.Combine(Path.GetDirectoryName(pathTo)??"","."+Path.GetFileName(pathTo)+".part");
			try {
				FileAtoZ.Copy(pathFrom,pathPart,FileAtoZSourceDestination.AtoZToAtoZ,doOverwrite:true);
				if(!GetHash(pathFrom).AsSpan().SequenceEqual(GetHash(pathPart))) {
					throw new IOException(Lans.g("ContrImages","The copy differs from the original:")+" "+Path.GetFileName(pathFrom));
				}
				FileAtoZ.Move(pathPart,pathTo);
			}
			catch(Exception) {
				DeleteFile(pathPart);
				throw;
			}
		}

		private static byte[] GetHash(string path) {
			using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
			return SHA256.HashData(fileStream);
		}

		private static void DeleteFiles(List<string> listPaths) {
			listPaths.ForEach(x => DeleteFile(x));
		}

		///<summary>True when the file is gone.</summary>
		private static bool DeleteFile(string path) {
			try {
				if(FileAtoZ.Exists(path)) {
					FileAtoZ.Delete(path);
				}
				return true;
			}
			catch(Exception ex) {
				Logger.WriteLine("Move to Patient: a file could not be deleted: "+ex.GetType().Name,"ImageTransfer");
				return false;
			}
		}

		///<summary>One line in each patient's Audit Trail for each image, and for the mount: Image Delete where it left, Image Create where it went.
		///</summary>
		private static void WriteMoveLogs(List<Document> listDocuments,List<DocumentMove> listMoves,Mount? mount,long patNumFrom,long patNumTo) {
			string textTo=Lans.g("ContrImages","moved to")+" "+RecordReferenceText.Of(RecordKind.Patient,patNumTo)+": ";
			string textFrom=Lans.g("ContrImages","moved from")+" "+RecordReferenceText.Of(RecordKind.Patient,patNumFrom)+": ";
			if(mount!=null) {
				string textMount=mount.Description+" "+Lans.g("ContrImages","with category")+" "+Defs.GetName(DefCat.ImageCats,mount.DocCategory);
				SecurityLogs.MakeLogEntry(EnumPermType.ImageDelete,patNumFrom,"Mount "+textTo+textMount);
				SecurityLogs.MakeLogEntry(EnumPermType.ImageCreate,patNumTo,"Mount "+textFrom+textMount);
			}
			foreach(Document document in listDocuments) {
				DocumentMove documentMove=listMoves.Find(x => x.DocNum==document.DocNum)!;
				Document documentMoved=document.Copy();
				documentMoved.PatNum=patNumTo;
				documentMoved.FileName=documentMove.FileNameNew;
				ImageStore.LogDocument("Document "+textTo,EnumPermType.ImageDelete,document,document.DateTStamp);
				ImageStore.LogDocument("Document "+textFrom,EnumPermType.ImageCreate,documentMoved,document.DateTStamp);
				ImageSignaturePermissions.LogSignedImageEdited(document,"moved to another patient");
			}
		}
		#endregion Move

		#region Copy
		///<summary>Everything a copy of an image takes from the original but its file, its place (patient, category, mount) and its signature: teeth,
		///provider, date, type, heading, note, crop, rotation, flip and window.</summary>
		public static void CopyFields(Document documentFrom,Document documentTo) {
			documentTo.Description=documentFrom.Description;
			documentTo.DateCreated=documentFrom.DateCreated;
			documentTo.ImgType=documentFrom.ImgType;
			documentTo.IsFlipped=documentFrom.IsFlipped;
			documentTo.DegreesRotated=documentFrom.DegreesRotated;
			documentTo.ToothNumbers=documentFrom.ToothNumbers;
			documentTo.Note=documentFrom.Note;
			documentTo.CropX=documentFrom.CropX;
			documentTo.CropY=documentFrom.CropY;
			documentTo.CropW=documentFrom.CropW;
			documentTo.CropH=documentFrom.CropH;
			documentTo.IsCropOld=documentFrom.IsCropOld;//the crop's numbers mean something else in an image from before version 21.4
			documentTo.WindowingMin=documentFrom.WindowingMin;
			documentTo.WindowingMax=documentFrom.WindowingMax;
			documentTo.ProvNum=documentFrom.ProvNum;
			documentTo.PrintHeading=documentFrom.PrintHeading;
			documentTo.OcrResponseData=documentFrom.OcrResponseData;
			documentTo.ImageCaptureType=documentFrom.ImageCaptureType;
		}

		///<summary>Pastes a copy of an image into a patient's images: a single image, or into the empty slot mountItemTo. With doCopyDrawings its
		///drawings too; the measuring scale always. Throws when it cannot be copied, and then leaves nothing behind. actionWarn: gets a sentence for the user when the copy is made
		///without something.</summary>
		public static Document CopyDocument(Document documentFrom,Patient patientFrom,Patient patientTo,long docCategory,MountItem? mountItemTo,
			bool doCopyDrawings,Action<string>? actionWarn=null)
		{
			string folderFrom=ImageFiles.IsOn ? "" : ImageStore.GetPatientFolder(patientFrom,ImageStore.GetPreferredAtoZpath());
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				List<long> listDocNums=MountSaves.Copy(documentFrom.DocNum,0,patientTo.PatNum,docCategory,mountItemTo?.MountItemNum??0,doCopyDrawings,
					doCopyDrawings ? ImageStore.GetImageSize(documentFrom,folderFrom) : Size.Empty,out long _,out int countWithoutFindings);
				WarnWithoutFindings(countWithoutFindings,actionWarn);
				return ImageRecords.GetDocument(listDocNums[0],patientTo.PatNum)??new Document();
			}
			Document document=ImportCopy(documentFrom,folderFrom,patientTo,docCategory);
			try {
				Document documentOld=document.Copy();
				CopyFields(documentFrom,document);
				if(mountItemTo!=null) {
					document.MountItemNum=mountItemTo.MountItemNum;
					if(string.IsNullOrWhiteSpace(document.ToothNumbers)) {
						document.ToothNumbers=mountItemTo.ToothNumbers;
					}
				}
				Documents.Update(document,documentOld);
				CopyAdjustments(documentFrom.DocNum,document.DocNum);
				CopyDrawings(documentFrom,document.DocNum,folderFrom,mountItemTo,doCopyDrawings);
			}
			catch(Exception) {
				DeleteCopies(new List<Document> { document },patientTo);
				throw;
			}
			return document;
		}

		private static void WarnWithoutFindings(int count,Action<string>? actionWarn) {
			if(count>0) {
				actionWarn?.Invoke(Lans.g("ContrImages","The findings of the image analysis were not copied for this many images, because their size could not be read:")+" "+count+"\r\n"
					+Lans.g("ContrImages","The originals still have them. The copies can be analysed again."));
			}
		}

		///<summary>Pastes a copy of a mount with its slots, their camera guides, its images and its scale, and with doCopyDrawings its drawings.
		///Throws when an image cannot be copied, and then leaves nothing behind.</summary>
		public static Mount CopyMount(Mount mountFrom,Patient patientTo,long docCategory,bool doCopyDrawings,Action<string>? actionWarn=null) {
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				MountSaves.Copy(0,mountFrom.MountNum,patientTo.PatNum,docCategory,0,doCopyDrawings,Size.Empty,out long mountNumCopy,out int countWithoutFindings);
				WarnWithoutFindings(countWithoutFindings,actionWarn);
				return ImageRecords.GetMount(mountNumCopy,patientTo.PatNum)??new Mount();
			}
			Patient patientFrom=Patients.GetPat(mountFrom.PatNum);
			string folderFrom=ImageStore.GetPatientFolder(patientFrom,ImageStore.GetPreferredAtoZpath());
			Mount mount=mountFrom.Copy();
			mount.PatNum=patientTo.PatNum;
			mount.DocCategory=docCategory;
			mount.MountNum=Mounts.Insert(mount);
			List<Document> listDocumentsCopied=new List<Document>();
			Dictionary<long,long> dictDocNums=new Dictionary<long,long>();//original to copy
			try {
				foreach(MountItem mountItemFrom in MountItems.GetItemsForMount(mountFrom.MountNum)) {
					MountItem mountItem=mountItemFrom.Copy();
					mountItem.MountNum=mount.MountNum;
					mountItem.MountItemNum=MountItems.Insert(mountItem);
					MountItemGuides.CopyForMountItem(mountItemFrom.MountItemNum,mountItem.MountItemNum);//IMG-P4a: the slot's camera guide
					Document? documentFrom=Documents.GetDocumentForMountItem(mountItemFrom.MountItemNum);
					if(documentFrom==null) {
						continue;//some mount items may be empty
					}
					Document document=ImportCopy(documentFrom,folderFrom,patientTo,docCategory);
					listDocumentsCopied.Add(document);
					dictDocNums[documentFrom.DocNum]=document.DocNum;
					Document documentOld=document.Copy();
					CopyFields(documentFrom,document);
					document.MountItemNum=mountItem.MountItemNum;
					Documents.Update(document,documentOld);
					CopyAdjustments(documentFrom.DocNum,document.DocNum);
					foreach(ImageDraw imageDraw in ImageDraws.RefreshForDoc(documentFrom.DocNum).Where(x => x.MountNum==0)) {
						InsertDrawing(imageDraw,document.DocNum,0,doCopyDrawings);
					}
				}
				foreach(ImageDraw imageDraw in ImageDraws.RefreshForMount(mountFrom.MountNum)) {
					long docNum=0;
					if(imageDraw.DocNum!=0 && !dictDocNums.TryGetValue(imageDraw.DocNum,out docNum)) {
						continue;//of an image that is no longer in the mount
					}
					InsertDrawing(imageDraw,docNum,mount.MountNum,doCopyDrawings);
				}
			}
			catch(Exception) {
				DeleteCopies(listDocumentsCopied,patientTo);
				ODException.SwallowAnyException(() => ImageDraws.RefreshForMount(mount.MountNum).ForEach(x => ImageDraws.Delete(x.ImageDrawNum)));
				ODException.SwallowAnyException(() => Mounts.Delete(mount));
				throw;
			}
			return mount;
		}

		///<summary>The file of an image imported for another image, wherever images are stored.</summary>
		private static Document ImportCopy(Document documentFrom,string folderFrom,Patient patientTo,long docCategory) {
			string textMissing=Lans.g("ContrImages","This image's file is missing:")+" "+documentFrom.FileName;
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				string pathFrom=StoredFiles.GetPath(folderFrom,documentFrom);
				if(!FileAtoZ.Exists(pathFrom)) {
					throw new FileNotFoundException(textMissing);
				}
				return ImageStore.Import(pathFrom,docCategory,patientTo);
			}
			byte[] byteArray=ImageStore.GetDocumentFileBytes(documentFrom,folderFrom);
			if(byteArray.Length==0) {
				throw new FileNotFoundException(textMissing);
			}
			return ImageStore.Import(byteArray,docCategory,documentFrom.ImgType,patientTo,fileExtension:Path.GetExtension(documentFrom.FileName));
		}

		///<summary>The display filters, and a video's trim.</summary>
		private static void CopyAdjustments(long docNumFrom,long docNumTo) {
			DocumentAdjust? documentAdjust=DocumentAdjusts.GetForDoc(docNumFrom);
			if(documentAdjust==null) {
				return;
			}
			documentAdjust.DocumentAdjustNum=0;
			documentAdjust.DocNum=docNumTo;
			DocumentAdjusts.Upsert(documentAdjust);
		}

		///<summary>An image's drawings on its copy. An AI vendor's drawing in a mount is in the mount's coordinates: it goes to the copy's place, or to the
		///image's own pixels when the copy is a single image, as when an image is taken out of a mount or dropped into one (TryGetPlaceChange). One
		///whose place cannot be told, because the image's size cannot be read, is not copied, or stays in the image's own pixels.</summary>
		private static void CopyDrawings(Document documentFrom,long docNumTo,string folderFrom,MountItem? mountItemTo,bool doCopyDrawings) {
			MountItem? mountItemFrom=documentFrom.MountItemNum==0 ? null : MountItems.GetOne(documentFrom.MountItemNum);
			Lazy<Size> lazySize=new Lazy<Size>(() => ImageStore.GetImageSize(documentFrom,folderFrom));
			foreach(ImageDraw imageDraw in ImageDraws.RefreshForDoc(documentFrom.DocNum)) {
				bool isInMount=imageDraw.MountNum!=0;
				if(isInMount && (mountItemFrom==null || mountItemFrom.MountNum!=imageDraw.MountNum)) {
					continue;//no place to translate it from
				}
				MountItem? mountItemPlace=MountRegroup.IsAiDrawing(imageDraw) ? mountItemTo : null;//the copy has the original's crop, rotation and flip
				if(!MountRegroup.TryGetPlaceChange(documentFrom,isInMount ? mountItemFrom : null,documentFrom,mountItemPlace,() => lazySize.Value,
					out Func<PointF,PointF> funcPoint))
				{
					Logger.WriteLine("An AI finding of DocNum "+documentFrom.DocNum+" could not be placed on the copy: the image's size could not be read.","ImageTransfer");
					if(isInMount) {
						continue;
					}
					mountItemPlace=null;
				}
				MountRegroup.TranslateDrawing(imageDraw,funcPoint);
				InsertDrawing(imageDraw,docNumTo,mountItemPlace?.MountNum??0,doCopyDrawings);
			}
		}

		private static void InsertDrawing(ImageDraw imageDrawFrom,long docNum,long mountNum,bool doCopyDrawings) {
			if(!doCopyDrawings && imageDrawFrom.DrawType!=ImageDrawType.ScaleValue) {
				return;
			}
			ImageDraw imageDraw=imageDrawFrom.Copy();
			imageDraw.ImageDrawNum=0;
			imageDraw.DocNum=docNum;
			imageDraw.MountNum=mountNum;
			ImageDraws.Insert(imageDraw);
		}

		///<summary>Takes back the copies of a paste that failed.</summary>
		private static void DeleteCopies(List<Document> listDocuments,Patient patientTo) {
			ODException.SwallowAnyException(() => ImageStore.DeleteDocuments(listDocuments,
				ImageStore.GetPatientFolder(patientTo,ImageStore.GetPreferredAtoZpath())));
		}
		#endregion Copy
	}
}
