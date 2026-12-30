// READS-RD6 (docs/port-notes/READS-RD6.md, section 19): the images that Attach Images offers, read through the OpenPMS API (getImagesToChoose for a claim), and one of them as the claim gets it: as the Images
// module shows it, a DICOM file as its 8-bit copy. It needs the permission to see the claim, not the Images module. Used while images are read through the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;
using DbClaimAttach=OpenPmsDentalBusiness.ClaimAttach;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>An image of the list. Immutable.</summary>
	public sealed class ClaimAttachPictureRow {
		///<summary>What the list says of it, not the whole row: no crop, no rotation.</summary>
		public DbDocument Document { get; }
		private readonly ImagesModuleRow _imagesModuleRow;

		internal ClaimAttachPictureRow(ImagesModuleRow imagesModuleRow,long patNum) {
			_imagesModuleRow=imagesModuleRow;
			Document=new DbDocument { DocNum=imagesModuleRow.DocNum??0,PatNum=patNum,DocCategory=imagesModuleRow.DocCategory??0,Description=imagesModuleRow.Description??"",FileName=imagesModuleRow.FileName??"",
				DateCreated=imagesModuleRow.DateCreated==null ? DateTime.MinValue : PracticeClock.FromApi(imagesModuleRow.DateCreated.Value),ToothNumbers=imagesModuleRow.ToothNumbers??"",
				MountItemNum=imagesModuleRow.MountItemNum??0,ImgType=Enum.TryParse(imagesModuleRow.ImgType,out ImageType imageType) ? imageType : ImageType.Document };
		}

		///<summary>A new bitmap, 100 by 100; for a background thread.</summary>
		public Bitmap GetSmallPicture() {
			return ImageFiles.GetSmallPicture(Document.DocNum,0,Document.PatNum,Document.FileName,_imagesModuleRow.HasSmallPicture==null ? "" : _imagesModuleRow.HasSmallPicture.Value ? "1" : "0",
				_imagesModuleRow.SmallPictureVersion??"");
		}
	}

	///<summary>An image as the claim gets it, or why it does not. Immutable.</summary>
	public sealed class ClaimAttachPictureFile {
		///<summary>Null when it cannot be attached.</summary>
		public byte[]? FileBytes { get; }
		///<summary>The file's, which is not always that of the name.</summary>
		public string Extension { get; }="";
		public string DisplayedFileName { get; }="";
		///<summary>For staff.</summary>
		public string Refusal { get; }="";

		public ClaimAttachPictureFile(byte[] fileBytes,string extension,string displayedFileName) {
			FileBytes=fileBytes;
			Extension=extension;
			DisplayedFileName=displayedFileName;
		}

		public ClaimAttachPictureFile(string refusal) {
			Refusal=refusal;
		}
	}

	///<summary>An image or mount as DentalXChange gets it. Whoever asked for it disposes the picture.</summary>
	public sealed class ClaimSendPicture {
		///<summary>As it is stored. "" for a mount.</summary>
		public string FileName { get; }
		///<summary>Only of a PDF, which is sent as it is.</summary>
		public byte[]? PdfBytes { get; }
		///<summary>Null for a PDF.</summary>
		public Bitmap? Bitmap { get; }
		///<summary>The picture is the 8-bit copy of a DICOM document.</summary>
		public bool IsDicom { get; }
		///<summary>The DICOM images of a mount that cannot be read: it is not sent without them.</summary>
		public List<DbDocument> ListUnreadable { get; }

		internal ClaimSendPicture(string fileName,byte[]? pdfBytes,Bitmap? bitmap,bool isDicom=false,List<DbDocument>? listUnreadable=null) {
			FileName=fileName;
			PdfBytes=pdfBytes;
			Bitmap=bitmap;
			IsDicom=isDicom;
			ListUnreadable=listUnreadable??new List<DbDocument>();
		}
	}

	///<summary>Each waits for the answer and throws ApiException.</summary>
	public static class ClaimAttachPictureReads {
		private static readonly string[] _arrayExtensionsToSend={ ".bmp",".gif",".jpeg",".png",".tiff",".jpg",".tif" };
		public static bool IsOn => ImageFiles.IsOn;

		///<summary>Tests only: answers IsForProcedureServed instead of the server's features.</summary>
		public static Func<bool>? FuncIsForProcedureServedOverride { get; set; }

		///<summary>An earlier server refuses the word. Sends nothing.</summary>
		private static bool IsForProcedureServed() {
			return FuncIsForProcedureServedOverride?.Invoke()??(ApiConnection.GetCapabilities() is SystemCapabilities systemCapabilities && ApiRouting.IsFeatureServed(systemCapabilities,"/patients","ProcedureImages"));
		}

		///<summary>claimNum 0: for a procedure, whose claim there is not yet. The rows are the same, and the Chart's right is enough, which a provider has who may not see claims.</summary>
		private static ImageAccess MakeAccess(long patNum,long claimNum) {
			return claimNum==0 && IsForProcedureServed() ? new ImageAccess(ImageChosenFor.Procedure,patNum) : new ImageAccess(ImageChosenFor.Claim,patNum,claimNum);
		}

		///<summary>Until it is disposed, the small pictures are asked for as somebody who chooses for this claim.</summary>
		public static IDisposable UseAccess(long patNum,long claimNum) {
			return ImageAccess.Use(MakeAccess(patNum,claimNum));
		}

		///<summary>The patient's documents, each by itself also when it is in a mount.</summary>
		public static List<ClaimAttachPictureRow> GetRows(long patNum,long claimNum) {
			return ImagesToChooseReads.GetForClaim(MakeAccess(patNum,claimNum)).Select(x => new ClaimAttachPictureRow(x,patNum)).ToList();
		}

		///<summary>ODException, IOException, ArgumentException and the like when the file cannot be read as what it says it is.</summary>
		public static ClaimAttachPictureFile Read(long patNum,long claimNum,long docNum) {
			using IDisposable access=UseAccess(patNum,claimNum);
			ImageViewData? imageViewData=ImageViewReads.Get(docNum,0,patNum);
			if(imageViewData?.Document==null) {
				return new ClaimAttachPictureFile(Lans.g("ClaimAttachPictureReads","This image was deleted on another computer."));
			}
			DbDocument document=imageViewData.Document;
			ImageAdjustSettings imageAdjustSettings=imageViewData.GetAdjust(docNum)?.ToSettings()!;
			byte[] arrayFile=ImageFiles.GetBytes(document);
			if(arrayFile.Length==0) {
				return new ClaimAttachPictureFile(Lans.g("ClaimAttachPictureReads","The file of this image cannot be found."));
			}
			if(ClaimAttachDicom.IsDicomFileName(document.FileName)) {
				ClaimAttachDicomFile claimAttachDicomFile=ClaimAttachDicom.BuildClaimAttachFile(document,"",imageAdjustSettings);
				return new ClaimAttachPictureFile(claimAttachDicomFile.FileBytes,ClaimAttachDicom.JpegExtension,claimAttachDicomFile.DisplayedFileName);
			}
			string extension=ClaimAttachImage.GetAttachExtension(document,imageAdjustSettings);
			if(!ClaimAttachImage.HasImageSettings(document,imageAdjustSettings) || !ImageHelper.HasImageExtension(document.FileName)) {
				return new ClaimAttachPictureFile(arrayFile,extension,document.FileName);
			}
			using Bitmap? bitmap=ImageFiles.GetBitmapOfDocument(docNum,patNum,isWithDrawings:false);
			if(bitmap==null) {
				return new ClaimAttachPictureFile(Lans.g("ClaimAttachPictureReads","This image cannot be read."));
			}
			return new ClaimAttachPictureFile(ClaimAttachImage.Encode(bitmap,ClaimAttachImage.GetImageFormat(document.FileName)),extension,document.FileName);
		}

		private static Bitmap RenderDicom(DbDocument document,ImageViewData imageViewData,List<OpenPmsDentalBusiness.ImageDraw>? listImageDraws=null) {
			BitmapDicom bitmapDicom=ClaimAttachDicom.ReadDocument(document,"");
			return ClaimAttachDicom.Render(document,bitmapDicom,listImageDraws??imageViewData.ListImageDraws.ToList(),imageViewData.GetAdjust(document.DocNum)?.ToSettings()!);
		}

		///<summary>The picture beside the list of what can be sent to DentalXChange, for the image or for the mount: what would be sent, a page's sign for a PDF. Null when it is gone or is no picture.</summary>
		public static Bitmap? ReadPreviewToSend(DbPatient patient,long claimNum,long docNum,long mountNum) {
			using IDisposable access=UseAccess(patient.PatNum,claimNum);
			if(mountNum>0) {
				return ImageFiles.GetBitmapOfMount(mountNum,patient,new List<DbDocument>(),isForScreen:true);//one that cannot be read leaves its place empty here
			}
			ImageViewData? imageViewData=ImageViewReads.Get(docNum,0,patient.PatNum);
			if(imageViewData?.Document==null) {
				return null;
			}
			DbDocument document=imageViewData.Document;
			if(DxcPdfAttachment.IsPdfFileName(document.FileName)) {
				return DxcPdfAttachment.CreatePreviewBitmap(400,520,document.Description);
			}
			if(!ClaimAttachDicom.IsDicomFileName(document.FileName)) {
				return ImageFiles.GetBitmapOfDocument(docNum,patient.PatNum,isForScreen:true);
			}
			ImageFiles.GetBytes(document);
			try {
				return RenderDicom(document,imageViewData,ImageHelper.GetShown(patient,patient.PatNum,imageViewData.ListImageDraws.ToList()));
			}
			catch(ODException) {//Send says why
				return null;
			}
		}

		///<summary>The image, or the mount, for DentalXChange, with its drawings. ODException with the text for staff when it cannot be sent.</summary>
		public static ClaimSendPicture ReadToSend(DbPatient patient,long claimNum,long docNum,long mountNum) {
			using IDisposable access=UseAccess(patient.PatNum,claimNum);
			if(docNum<=0) {
				List<DbDocument> listUnreadable=new List<DbDocument>();
				Bitmap bitmapMount=ImageFiles.GetBitmapOfMount(mountNum,patient,listUnreadable)??throw new ODException(Lans.g("FormImagePickerDXC","Mount was previously deleted."));
				return new ClaimSendPicture("",null,bitmapMount,listUnreadable:listUnreadable);
			}
			ImageViewData? imageViewData=ImageViewReads.Get(docNum,0,patient.PatNum);
			if(imageViewData?.Document==null) {
				throw new ODException(Lans.g("ClaimAttachPictureReads","This image was deleted on another computer."));
			}
			DbDocument document=imageViewData.Document;
			bool isPdf=DxcPdfAttachment.IsPdfFileName(document.FileName);
			bool isDicom=ClaimAttachDicom.IsDicomFileName(document.FileName);
			if(!isPdf && !isDicom && !_arrayExtensionsToSend.Contains(Path.GetExtension(document.FileName).ToLowerInvariant())) {
				throw new ODException(Lans.g("FormImagePickerDXC","The selected file type is invalid. Valid file types include PDF, BMP, GIF, JPEG, PNG, TIFF, TIF, and JPG."));
			}
			if(ImageFiles.GetBytes(document).Length==0) {
				throw new ODException(Lans.g("ClaimAttachPictureReads","The file of this image cannot be found."));
			}
			if(isPdf) {
				return new ClaimSendPicture(document.FileName,DxcPdfAttachment.ReadPdfDocument(document,""),null);
			}
			Bitmap bitmap=(isDicom ? RenderDicom(document,imageViewData) : ImageFiles.GetBitmapOfDocument(docNum,patient.PatNum))
				??throw new ODException(Lans.g("ClaimAttachPictureReads","This image cannot be read."));
			return new ClaimSendPicture(document.FileName,null,bitmap,isDicom);
		}

		///<summary>The patient's document that a file was chosen or pasted of, by its name, with how it is shown. Null for any other file.</summary>
		public static (DbDocument? document,ImageAdjustSettings? imageAdjustSettings) FindDocumentOfFile(long patNum,long claimNum,string path) {
			string fileName=Path.GetFileName(path.Trim());
			ClaimAttachPictureRow? claimAttachPictureRow=GetRows(patNum,claimNum).Find(x => string.Equals(x.Document.FileName,fileName,StringComparison.OrdinalIgnoreCase));
			if(claimAttachPictureRow==null) {
				return (null,null);
			}
			using IDisposable access=UseAccess(patNum,claimNum);
			ImageViewData? imageViewData=ImageViewReads.Get(claimAttachPictureRow.Document.DocNum,0,patNum);
			return (imageViewData?.Document,imageViewData?.GetAdjust(claimAttachPictureRow.Document.DocNum)?.ToSettings());
		}

		///<summary>A copy of an image that was sent to the clearinghouse and kept with the patient's images, by the name in the attachment. Null when it is not there any more.</summary>
		public static string? MakeCopyOfSent(long patNum,long claimNum,DbClaimAttach claimAttach) {
			ClaimAttachPictureRow? claimAttachPictureRow=GetRows(patNum,claimNum).Find(x => x.Document.FileName!="" && x.Document.FileName==claimAttach.ActualFileName);
			using IDisposable access=UseAccess(patNum,claimNum);
			return claimAttachPictureRow==null ? null : ImageFiles.MakeCopy(claimAttachPictureRow.Document);
		}
	}
}
