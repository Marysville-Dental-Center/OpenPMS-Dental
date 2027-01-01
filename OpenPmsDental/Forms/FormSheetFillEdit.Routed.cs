// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 4.4 and 7): Fill Sheet's save through the OpenPMS API: the sheet, its fields and what was done in its signature boxes
// in one request. A refusal is shown and the window stays open with everything typed and signed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class FormSheetFillEdit {
		///<summary>Null while the area is off.</summary>
		private SheetWindowSave? _sheetWindowSave;
		///<summary>Who signed in with Change User, by box (GetSignerBox).</summary>
		private ApiSigners _apiSigners=new ApiSigners();
		///<summary>The PDF of a referral letter that is filed, while its sheet is not known to be saved, and what the letter was then.</summary>
		private Document? _documentLetter;
		private string _fingerprintLetter="";

		///<summary>What the save under way is for (TryToSaveData).</summary>
		private bool _isRequiredSkipped;
		private bool _isDeletedAsRead;
		private bool _isToKiosk;
		///<summary>It was stored and signed when the window opened, so only Unlock lets its answers be changed.</summary>
		private bool _isSignedAtOpen;
		///<summary>Somebody pressed Unlock in this window. That the panel is enabled says less: a window that did not open to its end is not locked either.</summary>
		private bool _isUnlockPressed;

		private void OpenRouted() {
			_sheetWindowSave=ImagesCalls.IsOn() && !IsStatement && SheetCur.SheetType!=SheetTypeEnum.PaymentPlan ? new SheetWindowSave(SheetCur) : null;
			_apiSigners=SignerL.Open(this);
			_isDeletedAsRead=SheetCur.IsDeleted;
			_isSignedAtOpen=!SheetCur.IsNew && IsSignedAsLoaded();
		}

		///<summary>The number under which the signer of a box is kept: its place among the boxes, from 1.</summary>
		private int GetSignerBox(SheetField sheetField) {
			return SheetCur.SheetFields.FindAll(SheetSignatureSigners.IsSigBox).IndexOf(sheetField)+1;
		}

		///<summary>Whether somebody else saved the sheet since it was loaded. Returns false, after the message, when that cannot be found out through the API.</summary>
		private bool TryGetIsChangedElsewhere(out bool isChangedElsewhere) {
			if(_sheetWindowSave==null) {
				isChangedElsewhere=Sheets.IsChangedSinceRead(SheetCur,_isDeletedAsRead);
				return true;
			}
			bool isChanged=false;
			bool isRead=SetupListsL.TrySave(() => isChanged=_sheetWindowSave.IsChangedElsewhere(SheetCur));
			isChangedElsewhere=isChanged;
			return isRead;
		}

		///<summary>As the one without arguments: a save to print, to send or for the kiosk, which may leave out what is required.</summary>
		private bool TryToSaveData(bool isRequiredSkipped,bool isToKiosk=false) {
			_isRequiredSkipped=isRequiredSkipped;
			_isToKiosk=isToKiosk;
			try {
				return TryToSaveData();
			}
			finally {
				_isRequiredSkipped=false;
				_isToKiosk=false;
			}
		}

		private bool TryToSaveRouted() {
			SheetSaveOptions sheetSaveOptions=new SheetSaveOptions { IsUnlocked=!IsLocked() && (!_isSignedAtOpen || _isUnlockPressed),IsLocked=IsLocked(),IsRequiredSkipped=_isRequiredSkipped,IsToKiosk=_isToKiosk,IsInKiosk=IsInTerminal };
			List<FormBoxSave> listFormBoxSaves=panelMain.Controls.OfType<SignatureBoxWrapper>().Where(x => x.Tag is SheetField).Select(GetBoxSave).ToList();
			List<SheetField> listSheetFieldsShown=SheetCur.SheetFields;
			try {
				if(IsNewReferralLetterWithProcsOrChart()) {
					return TryToSaveLetter(sheetSaveOptions);
				}
				if(!SetupListsL.TrySave(() => _sheetWindowSave!.Save(SheetCur,listFormBoxSaves,sheetSaveOptions))) {
					return false;
				}
			}
			catch(Helper32Exception ex) {//a Topaz signature was lost with its helper: nothing was sent
				MessageBox.Show(this,ex.Message);
				return false;
			}
			listSheetFieldsShown.ForEach(x => x.BitmapLoaded?.Dispose());//the sheet has new field objects now
			ShowSavedSheet();
			return true;
		}

		private FormBoxSave GetBoxSave(SignatureBoxWrapper signatureBoxWrapper) {
			FormBoxSave formBoxSave=new FormBoxSave(signatureBoxWrapper.Tag!,keyText => FormSignatures.ToSent(signatureBoxWrapper,keyText));
			formBoxSave.IsSignerChanged=signatureBoxWrapper.UserSig!=null;
			formBoxSave.Signer=_apiSigners.Get(GetSignerBox((SheetField)signatureBoxWrapper.Tag!));
			formBoxSave.IsSignerByDomain=_dictSigBoxDomainAuth.TryGetValue(signatureBoxWrapper,out bool isDomainAuth) && isDomainAuth;
			return formBoxSave;
		}

		///<summary>The window shows the sheet as it is stored now, with new field objects. The boxes too: an older note left in one would be this window's change at its next save.</summary>
		private void ShowSavedSheet() {
			_patNumOld=SheetCur.PatNum;
			DidChangeSheet=true;
			textDateTime.Text=SheetCur.DateTimeSheet.ToShortDateString()+" "+SheetCur.DateTimeSheet.ToShortTimeString();
			textDescription.Text=SheetCur.Description;
			textNote.Text=SheetCur.InternalNote;
			textShowInTerminal.Text=SheetCur.ShowInTerminal>0 ? SheetCur.ShowInTerminal.ToString() : "";
			if(textDateSubmitted!=null) {
				textDateSubmitted.Text=FormSubmittedDates.ToDisplay(SheetCur.DateTimeSubmitted);
			}
			LoadImages();
			LayoutFields();
		}

		///<summary>A referral letter with a chart or a table of procedures is kept as a PDF: it is filed first, then the sheet that names it, with its parameters alone.</summary>
		private bool TryToSaveLetter(SheetSaveOptions sheetSaveOptions) {
			//The PDF shows what was signed as the window seals it, under the key of the values it prints.
			string keyText=Sheets.GetSignatureKey(SheetCur);
			Dictionary<SheetField,(string fieldValue,DateTime dateTimeSig)> dictBefore=new Dictionary<SheetField,(string,DateTime)>();
			foreach(SignatureBoxWrapper signatureBoxWrapper in panelMain.Controls.OfType<SignatureBoxWrapper>().Where(x => x.Tag is SheetField && x.GetSigChanged())) {
				SheetField sheetField=(SheetField)signatureBoxWrapper.Tag!;
				dictBefore[sheetField]=(sheetField.FieldValue,sheetField.DateTimeSig);
				string signature=signatureBoxWrapper.GetSignature(keyText);
				sheetField.FieldValue=signature=="" ? "" : (signatureBoxWrapper.GetSigIsTopaz() ? "1" : "0")+signature;
				sheetField.DateTimeSig=signature!="" && signatureBoxWrapper.IsValid ? DateTime.Now : DateTime.MinValue;
			}
			bool isSaved=false;
			try {
				string fingerprint=SheetAutoSaveImages.GetFingerprint(SheetCur);
				if(_documentLetter!=null && fingerprint!=_fingerprintLetter) {
					DeleteLetterPdf();
				}
				if(_documentLetter==null && !TryFileLetterPdf()) {
					return false;
				}
				_fingerprintLetter=fingerprint;
				isSaved=SetupListsL.TrySave(() => {
					try {
						SheetCur.DocNum=_documentLetter!.DocNum;
						_sheetWindowSave!.SaveLetter(SheetCur,sheetSaveOptions);
						_documentLetter=null;
					}
					catch(ApiException ex) when(ex.Status>=400 && ex.Status<500 && !ex.IsSaveInDoubt && !ex.IsRecordBusy) {//refused for good: the PDF belongs to nothing
						DeleteLetterPdf();
						throw;
					}
				});
				return isSaved;
			}
			finally {
				if(!isSaved) {
					SheetCur.DocNum=0;
					foreach(KeyValuePair<SheetField,(string fieldValue,DateTime dateTimeSig)> keyValuePair in dictBefore) {
						keyValuePair.Key.FieldValue=keyValuePair.Value.fieldValue;
						keyValuePair.Key.DateTimeSig=keyValuePair.Value.dateTimeSig;
					}
				}
				else {
					DidChangeSheet=true;
					_patNumOld=SheetCur.PatNum;
				}
			}
		}

		private bool TryFileLetterPdf() {
			if(!string.IsNullOrEmpty(_tempPdfFile) && File.Exists(_tempPdfFile)) {
				try {
					File.Delete(_tempPdfFile);
				}
				catch(IOException ex) {//still open in a viewer
					ex.DoNothing();
				}
			}
			_tempPdfFile=PrefC.GetRandomTempFile(".pdf");
			SheetPrinting.CreatePdf(SheetCur,_tempPdfFile,StatementCur,MedLabCur);
			long defNum=Defs.GetByExactName(DefCat.ImageCats,"Letters",isShort:true);
			if(defNum==0) {
				Def? def=Defs.GetCatList((int)DefCat.ImageCats).FirstOrDefault(x => !x.IsHidden);
				defNum=def!.DefNum;//as the program assumes everywhere: one category is not hidden
				MessageBox.Show(this,Lan.g(this,"The Image Category Definition \"Letters\" could not be found.  Referral letter saved to:\r\n")+def.ItemName);
			}
			return SetupListsL.TrySave(() => _documentLetter=ImageStore.Import(_tempPdfFile,defNum,GetPatientOfSheet(),documentOrigin:DocumentOrigin.Sheet));
		}

		private void DeleteLetterPdf() {
			Document document=_documentLetter!;
			_documentLetter=null;
			try {
				DocumentSaves.Delete(new List<Document> { document },isCancelled:true);//made just now, for this letter: it needs no Image Delete
			}
			catch(Exception ex) {
				MessageBox.Show(this,ex.Message);
			}
		}
	}
}
