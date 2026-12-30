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
using DbClaimAttach=OpenPmsDentalBusiness.ClaimAttach;
using DbDocument=OpenPmsDentalBusiness.Document;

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

	///<summary>Each waits for the answer and throws ApiException.</summary>
	public static class ClaimAttachPictureReads {
		public static bool IsOn => ImageFiles.IsOn;

		private static ImageAccess MakeAccess(long patNum,long claimNum) {
			return new ImageAccess(ImageChosenFor.Claim,patNum,claimNum);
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

		///<summary>A copy of an image that was sent to the clearinghouse and kept with the patient's images, by the name in the attachment. Null when it is not there any more.</summary>
		public static string? MakeCopyOfSent(long patNum,long claimNum,DbClaimAttach claimAttach) {
			ClaimAttachPictureRow? claimAttachPictureRow=GetRows(patNum,claimNum).Find(x => x.Document.FileName!="" && x.Document.FileName==claimAttach.ActualFileName);
			using IDisposable access=UseAccess(patNum,claimNum);
			return claimAttachPictureRow==null ? null : ImageFiles.MakeCopy(claimAttachPictureRow.Document);
		}
	}
}
