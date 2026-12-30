// READS-RD6 (docs/port-notes/READS-RD6.md, section 19): Attach Images read through the OpenPMS API: the list, its small pictures, and each image when it is previewed or attached. Off in this build, where
// the patient's images folder is used.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using Document=OpenPmsDentalBusiness.Document;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormImageSelectClaimAttach {
		///<summary>The claim that the images are for. The OpenPMS API lets whoever sees it choose, and keeps the files for it.</summary>
		public long ClaimNum;
		///<summary>By DocNum. Null until the answer is there, and while the database is read.</summary>
		private Dictionary<long,ClaimAttachPictureRow>? _dictPictureRows;

		private async Task Reads_FillAsync() {
			string textEmpty=thumbnailPicker.TextEmpty;
			thumbnailPicker.TextEmpty=Lan.g(this,"Loading...");
			thumbnailPicker.Invalidate();
			long patNum=PatNum;
			long claimNum=ClaimNum;
			(List<ClaimAttachPictureRow>? listRows,string textFailed)=await ImageSaveL.TryReadAsync(() => ClaimAttachPictureReads.GetRows(patNum,claimNum));
			if(IsDisposed || _cancellationTokenSource.IsCancellationRequested) {
				return;
			}
			if(listRows==null) {
				thumbnailPicker.TextEmpty=Lan.g(this,"The images cannot be shown now.")+"\r\n"+textFailed+"\r\n\r\n"+Lan.g(this,"Close this window and try again in a moment.");
				thumbnailPicker.Invalidate();
				return;
			}
			_dictPictureRows=listRows.ToDictionary(x => x.Document.DocNum);
			thumbnailPicker.TextEmpty=textEmpty;
			if(ListPrimaryEobPayments.Count>0) {
				await FillPicturesWithEobAsync();
				return;
			}
			FillPictures();
		}

		///<summary>On a background thread.</summary>
		internal static Bitmap Reads_MakeThumbnail(ClaimAttachPictureRow claimAttachPictureRow,long claimNum,int sizePicture,Color colorBack) {
			using IDisposable access=ClaimAttachPictureReads.UseAccess(claimAttachPictureRow.Document.PatNum,claimNum);
			using Bitmap bitmap=claimAttachPictureRow.GetSmallPicture();
			return FitInSquare(bitmap,sizePicture,colorBack);
		}

		///<summary>As the claim would get it. On a background thread. Null when it cannot be read or is no picture.</summary>
		internal static Bitmap? Reads_MakePreview(long patNum,long claimNum,long docNum) {
			try {
				ClaimAttachPictureFile claimAttachPictureFile=ClaimAttachPictureReads.Read(patNum,claimNum,docNum);
				if(claimAttachPictureFile.FileBytes==null || !ImageHelper.HasImageExtension("file"+claimAttachPictureFile.Extension)) {
					return null;
				}
				using MemoryStream memoryStream=new MemoryStream(claimAttachPictureFile.FileBytes);
				using Image image=Image.FromStream(memoryStream);
				return new Bitmap(image);
			}
			catch(Exception ex) when(ex is ApiException || ex is ODException || ex is InvalidOperationException || ImageSaveL.IsOfFile(ex)) {
				ApiLog.Write("Attach Images: no preview for document "+docNum+": "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
				return null;
			}
		}

		///<summary>WriteAttachment, with the file given to the OpenPMS API.</summary>
		private bool Reads_WriteAttachment(byte[] arrayFile,string extension,string displayedFileName,ImageType imageType,bool isPrimaryEob) {
			if(!ClaimAttachL.TryGive(this,ClaimNum,displayedFileName,extension,arrayFile,out string actualFileName)) {
				return false;
			}
			ClaimAttachNew=new OpenPmsDentalBusiness.ClaimAttach { DisplayedFileName=displayedFileName,ActualFileName=actualFileName };
			ListAttached.Add(new AttachedPicture { ClaimAttach=ClaimAttachNew,ImgType=imageType,IsPrimaryEob=isPrimaryEob,FileBytes=arrayFile });
			return true;
		}

		///<summary>SaveAttachment, with the image read from the API.</summary>
		private void Reads_SaveAttachment(Document document) {
			ClaimAttachPictureFile? claimAttachPictureFile=null;
			ProgressWin progressWin=new ProgressWin { StartingMessage=Lan.g(this,"Reading the image...") };
			long patNum=PatNum;
			long claimNum=ClaimNum;
			progressWin.ActionMain=() => claimAttachPictureFile=ClaimAttachPictureReads.Read(patNum,claimNum,document.DocNum);
			try {
				progressWin.ShowDialog();
			}
			catch(Exception ex) when(ex is ApiException || ex is ODException || ex is InvalidOperationException || ImageSaveL.IsOfFile(ex)) {
				ApiLog.Write("Attach Images: document "+document.DocNum+" was not attached: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
				MessageBox.Show(this,Lan.g(this,"The image could not be prepared for the claim, so it was not attached.")+"\r\n"+ex.Message);
				return;
			}
			if(progressWin.IsCancelled || claimAttachPictureFile==null) {
				return;
			}
			if(claimAttachPictureFile.FileBytes==null) {
				MessageBox.Show(this,claimAttachPictureFile.Refusal);
				return;
			}
			AttachFile(document,claimAttachPictureFile.FileBytes,claimAttachPictureFile.Extension,claimAttachPictureFile.DisplayedFileName);
		}
	}
}
