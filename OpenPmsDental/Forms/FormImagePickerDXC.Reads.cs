// READS-RD6 (docs/port-notes/READS-RD6.md, section 19): the image picker for DentalXChange read through the OpenPMS API: the patient's images and mounts for this claim, and each picture when it is chosen
// (ImagePickerReads) and when it is sent. Off in this build, where the database and the patient's images folder are used.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FormImagePickerDXC {
		private ImagePickerReads? _imagePickerReads;

		private void Reads_FillTree() {
			_imagePickerReads??=new ImagePickerReads(this,LayoutManager,_imageSelector,elementHostImageSelector,pictureBox,PatientCur,new ImageAccess(ImageChosenFor.Claim,PatientCur.PatNum,ClaimCur.ClaimNum),
				ExpandCategories,(nodeType,key) => ClaimAttachPictureReads.ReadPreviewToSend(PatientCur,ClaimCur.ClaimNum,nodeType==EnumImageNodeType.Mount ? 0 : key,nodeType==EnumImageNodeType.Mount ? key : 0));
			_imagePickerReads.Run(() => _imagePickerReads.FillTree());
		}

		private void Reads_ShowChosen() {
			ImagePickerReads imagePickerReads=_imagePickerReads!;
			EnumImageNodeType nodeType=_imageSelector.GetSelectedType();
			if(nodeType!=EnumImageNodeType.Document && nodeType!=EnumImageNodeType.Mount) {
				return;
			}
			bool isMount=nodeType==EnumImageNodeType.Mount;
			string description=GetColumn(isMount ? "MountNum" : "DocNum",_imageSelector.GetSelectedKey(),"description");
			textFileName.Text=description!="" ? description : isMount ? "Mount" : "Attachment";
			imagePickerReads.Run(async () => {
				await imagePickerReads.FillImage();
				if(!IsDisposed && _imageSelector.GetSelectedType()==EnumImageNodeType.None) {//it was gone, and the new list does not have it
					textFileName.Text="";
				}
			});
		}

		private string GetColumn(string columnKey,long key,string column) {
			return _imagePickerReads?.Table?.Rows.Cast<DataRow>().FirstOrDefault(x => x[columnKey].ToString()==key.ToString())?[column].ToString()??"";
		}

		///<summary>What was chosen in the list, as DentalXChange gets it. False when there is nothing to send, after saying why.</summary>
		private bool Reads_TryGetToSend(out string fileName,out byte[]? arrayBytesPdf,out Bitmap? bitmap,out bool isDicomDocument) {
			fileName="";
			arrayBytesPdf=null;
			bitmap=null;
			isDicomDocument=false;
			ClaimSendPicture? claimSendPicture=null;
			ProgressWin progressWin=new ProgressWin { StartingMessage=Lan.g(this,"Reading the image...") };
			progressWin.ActionMain=() => claimSendPicture=ClaimAttachPictureReads.ReadToSend(PatientCur,ClaimCur.ClaimNum,_docNumSelected,_mountNumSelected);
			try {
				progressWin.ShowDialog();
			}
			catch(Exception ex) when(ex is ApiException || ex is ODException || ex is InvalidOperationException || ImageSaveL.IsOfFile(ex)) {
				ApiLog.Write("Images for DentalXChange: document "+_docNumSelected+", mount "+_mountNumSelected+" was not sent: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
				MessageBox.Show(this,ex is ApiException apiExceptionToTell ? SetupListsL.GetText(apiExceptionToTell) : ex.Message);
				return false;
			}
			if(progressWin.IsCancelled || claimSendPicture==null) {
				return false;
			}
			if(claimSendPicture.ListUnreadable.Count>0) {
				claimSendPicture.Bitmap?.Dispose();
				MessageBox.Show(this,ClaimAttachDicomL.GetMountUnreadableMessage(claimSendPicture.ListUnreadable));
				return false;
			}
			fileName=claimSendPicture.FileName;
			arrayBytesPdf=claimSendPicture.PdfBytes;
			bitmap=claimSendPicture.Bitmap;
			isDicomDocument=claimSendPicture.IsDicom;
			return true;
		}
	}
}
