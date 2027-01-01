using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CodeBase;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace OpenPmsDental {
///<summary></summary>
	public partial class FrmDocSign:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		//<summary></summary>
		//public bool IsNew;
		//private Patient PatCur;
		private Document _document;
		///<summary>The note and signature as they were when the window opened, for the 24.4 signature security log.</summary>
		private Document _documentOld;
		///<summary>This keeps the noteChanged event from erasing the signature when first loading.</summary>
		private bool _isStartingUp;
		private bool _isSignatureChanged;
		private Patient _patient;
		private string _patFolderName;
		///<summary>In screeen coords. LL because it's 'anchored' LL and it will grow up and right.</summary>
		public System.Drawing.Point PointLLStart;
		
		///<summary></summary>
		public FrmDocSign(Document document,Patient patient) {
			InitializeComponent();
			_textLimits.Set<Document>(textNote,nameof(Document.Note));
			_document=document;
			_documentOld=document.Copy();
			_patient=patient;
			Load+=FrmDocSign_Load;
			textNote.TextChanged+=textNote_TextChanged;
			signatureBoxWrapper.SignatureChanged+=signatureBoxWrapper_SignatureChanged;
			PreviewKeyDown+=FrmDocSign_PreviewKeyDown;
		}

		///<summary></summary>
		public void FrmDocSign_Load(object sender, EventArgs e){
			_formFrame.Location=new System.Drawing.Point(PointLLStart.X,PointLLStart.Y-_formFrame.Height+4);
			Lang.F(this);
			//24.4: ImageSignatureCreate for an unsigned image, SignedImageEdit for a signed one. The callers check first; this is the backstop.
			if(!ImageSignaturePermissions.IsAuthorizedToSign(_document)) {
				IsDialogCancel=true;
				Close();
				return;
			}
			//Without the file the signature that is there cannot be shown, and a changed note would leave it standing.
			if(!SetupListsL.TrySave(FillWindow)) {
				IsDialogCancel=true;
				Close();
			}
		}

		private void FillWindow() {
			_patFolderName=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
			_isStartingUp=true;
			textNote.Text=_document.Note;
			signatureBoxWrapper.SignatureMode=UI.SignatureBoxWrapper.SigMode.Document;
			string keyData=ImageStore.GetHashString(_document,_patFolderName);
			signatureBoxWrapper.FillSignature(_document.SigIsTopaz,keyData,_document.Signature);
			//If sig is not showing, then try using hash without raw file data included.
			if(signatureBoxWrapper.GetNumberOfTabletPoints(_document.SigIsTopaz)==0) {
				keyData=ImageStore.GetHashString(_document,_patFolderName,includeFileInHash:false);
				signatureBoxWrapper.FillSignature(_document.SigIsTopaz,keyData,_document.Signature);
			}
			_isStartingUp=false;
		}

		private void textNote_TextChanged(object sender,EventArgs e) {
			if(!_isStartingUp//so this happens only if user changes the note
				&& !_isSignatureChanged)//and the original signature is still showing.
			{
				signatureBoxWrapper.ClearSignature();
				//this will call OnSignatureChanged to set UserNum, textUser, and SigChanged
			}
		}

		private void SaveSignature() {
			if(_isSignatureChanged) {
				string keyData=ImageStore.GetHashString(_document,_patFolderName);
				_document.Signature=signatureBoxWrapper.GetSignature(keyData);
				_document.SigIsTopaz=signatureBoxWrapper.GetSigIsTopaz();
			}
		}

		///<summary>False when it was refused: the window stays open with the note and the signature. True too for an image that is gone: there is nothing to sign.</summary>
		private bool SaveRouted() {
			System.Text.Json.Nodes.JsonObject signature=null;
			if(_isSignatureChanged) {
				if(!signatureBoxWrapper.SigIsBlank) {
					System.Collections.Generic.List<System.Collections.Generic.List<System.Drawing.PointF>> listStrokes=signatureBoxWrapper.GetStrokes(out System.Drawing.SizeF sizeBox);
					signature=OpenPmsDentalBusiness.Api.ImagesArea.DocumentSaves.ToSent(false,signatureBoxWrapper.GetSigIsTopaz(),signatureBoxWrapper.GetSignature,listStrokes,sizeBox,
						ImageStore.GetHashString(_document,_patFolderName));
				}
				else if((_documentOld.Signature??"")!="") {
					signature=OpenPmsDentalBusiness.Api.ImagesArea.FormSignatures.MakeCleared();
				}
			}
			EnumImageSaved imageSaved=ImageSaveL.Save(() => OpenPmsDentalBusiness.Api.ImagesArea.DocumentSaves.Sign(_document,_documentOld,signature));
			if(imageSaved!=EnumImageSaved.Saved) {//the module shows this document: after Cancel it must not have a note and a signature that are not stored. The window keeps what was typed and signed.
				OpenPmsDentalBusiness.Api.ImagesArea.DocumentSaves.PutBack(_document,_documentOld);
			}
			return imageSaved!=EnumImageSaved.Refused;
		}

		private void signatureBoxWrapper_SignatureChanged(object sender,EventArgs e) {
			_isSignatureChanged=true;
		}

		private void FrmDocSign_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e){
			if(_textLimits.IsTooLong()) {
				return;
			}
			//S3a-14g: a Topaz signature the 32-bit helper lost stops the save here, with the message, before the document is written; the window
			//stays open, so the user can clear the box and sign again. Before, GetSignature's failure ended the program.
			string noteOld=_document.Note;
			_document.Note=SignedTexts.Value(textNote.Text);//the signature's key data includes the note
			try {
				if(_isSignatureChanged && signatureBoxWrapper.GetSigIsTopaz()) {
					signatureBoxWrapper.CheckTopazSignatureReachable();
				}
				SaveSignature();
			}
			catch(Helper32Exception ex) {
				_document.Note=noteOld;
				MsgBox.Show(ex.Message);
				return;
			}
			if(OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: the API seals the signature over the file it reads itself
				if(SaveRouted()) {
					IsDialogOK=true;
				}
				return;
			}
			Documents.Update(_document);
			ImageSignaturePermissions.LogSignatureChange(_documentOld,_document);
			IsDialogOK=true;
		}

	}
}