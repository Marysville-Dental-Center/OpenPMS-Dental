// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/port-notes/SCRIBE-7.md): opens the window of a claim narrative, a referral letter
// or a visit summary, one for each claim, referral or visit, and does what its buttons ask: a letter opens as the practice's own letter
// (FormSheetFillEdit, which prints, e-mails and saves it), a summary is printed, put into the program's e-mail window unsent, or filed in Images. Each
// asks the permission that action has anywhere in the program. Reading clinical notes takes the Chart's own permission. It is found from the windows a
// document starts in through the main window (Find). A PDF is made in memory: no text goes into a temporary file.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using PdfSharp.Pdf;
using Claim=OpenPmsDentalBusiness.Claim;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace OpenPmsDental {
	///<summary>The main window, for the windows a document starts in to find DocumentWindows by.</summary>
	public interface IDocumentWindowsHost {
		DocumentWindows? DocumentWindows { get; }
	}

	///<summary>What Edit Claim gives for a narrative.</summary>
	public sealed class DocumentNarrative {
		public Claim Claim { get; }
		public string PatientName { get; set; }="";
		public string CarrierName { get; set; }="";
		public ClaimNoteRoom Room { get; set; }
		public Form FormOwner { get; }
		public Func<string> FuncGetNote { get; set; }=() => "";
		///<summary>Puts the text into the claim's note on the screen; "" when it did, else why not.</summary>
		public Func<string,string> FuncSetNote { get; set; }=x => "";
		///<summary>Attaches the text to the claim on the screen as a file; null when its attachments are made in another window, which the text is then
		///copied for.</summary>
		public Func<string,DocumentUseResult>? FuncAttach { get; set; }

		public DocumentNarrative(Claim claim,ClaimNoteRoom claimNoteRoom,Form formOwner) {
			Claim=claim;
			Room=claimNoteRoom;
			FormOwner=formOwner;
		}
	}

	public sealed class DocumentWindows {
		private readonly DictationHost _dictationHost;
		private readonly Form _formMain;

		public DocumentWindows(DictationHost dictationHost,Form formMain) {
			_dictationHost=dictationHost;
			_formMain=formMain;
			_dictationHost.Changed+=() => Changed?.Invoke();
		}

		///<summary>IsShown may have changed.</summary>
		public event Action? Changed;

		public bool IsShown {
			get {
				return _dictationHost.AreDocumentsShown;
			}
		}

		///<summary>What stands where Visit Summary would be, "" when it can be written.</summary>
		public string VisitSummaryProblem {
			get {
				return _dictationHost.VisitSummaryProblem;
			}
		}

		///<summary>The main window's, found among the open windows; null before it has loaded, and in the tests of one window.</summary>
		public static DocumentWindows? Find() {
			return Application.OpenForms.OfType<IDocumentWindowsHost>().Select(x => x.DocumentWindows).FirstOrDefault(x => x!=null);
		}

		#region The three documents
		private static string GetKeyClaim(long claimNum) {
			return "claim "+claimNum.ToString(CultureInfo.InvariantCulture);
		}

		public void WriteNarrative(DocumentNarrative documentNarrative) {
			Claim claim=documentNarrative.Claim;
			Open(GetKeyClaim(claim.ClaimNum),DocumentKind.ClaimNarrative,claim.PatNum,documentDraftOptions => {
				documentDraftOptions.Place=MakePlace("FormClaimEdit","ClaimNote","ClaimNum",claim.ClaimNum);
				documentDraftOptions.FuncReadSources=x => DocumentSourceReader.ReadForClaim(claim);
			},documentWindowOptions => {
				documentWindowOptions.PatientName=documentNarrative.PatientName;
				documentWindowOptions.Where=(claim.ClaimType=="PreAuth" ? "Preauthorization" : "Claim of "+claim.DateService.ToString("d",CultureInfo.CurrentCulture))
					+(documentNarrative.CarrierName=="" ? "" : " to "+documentNarrative.CarrierName);
				documentWindowOptions.FormOwner=documentNarrative.FormOwner;
				documentWindowOptions.ClaimNote=new DocumentClaimNote(documentNarrative.Room,documentNarrative.FuncGetNote,documentNarrative.FuncSetNote);
				documentWindowOptions.ListUses.Add(documentNarrative.FuncAttach!=null ? new DocumentUse("Attach as File",(text,form) => documentNarrative.FuncAttach(text))
					: new DocumentUse("Copy Text",(text,form) => CopyText(text)));
			});
		}

		///<summary>The claim's narrative while its window is open, null otherwise.</summary>
		public FrmDocumentDraft? FindNarrative(long claimNum) {
			return _dictationHost.FindDocument(GetKeyClaim(claimNum));
		}

		public void WriteLetter(RefAttach refAttach) {
			RefAttach refAttachCopy=refAttach.Copy();
			string nameReferral=Referrals.GetNameFL(refAttach.ReferralNum);
			Open("referral "+refAttach.RefAttachNum.ToString(CultureInfo.InvariantCulture),DocumentKind.ReferralLetter,refAttach.PatNum,documentDraftOptions => {
				documentDraftOptions.Place=MakePlace("FrmReferralsPatient","Letter","RefAttachNum",refAttach.RefAttachNum);
				documentDraftOptions.FuncReadSources=x => DocumentSourceReader.ReadForReferral(refAttachCopy);
			},documentWindowOptions => {
				documentWindowOptions.PatientName=Patients.GetLim(refAttach.PatNum).GetNameFL();
				documentWindowOptions.Where="Letter to "+nameReferral+(refAttach.RefDate.Year<1880 ? "" : ", referred "+refAttach.RefDate.ToString("d",CultureInfo.CurrentCulture));
				documentWindowOptions.ListUses.Add(new DocumentUse("Open Letter",(text,form) => Filled(() => OpenLetter(refAttachCopy,text,form))));
				documentWindowOptions.ListUses.Add(new DocumentUse("Save to Images",(text,form) => Filled(() => SaveToImages(MakeLetter(refAttachCopy,text),refAttachCopy.PatNum,
					"Referral letter, "+nameReferral,form))));
			});
		}

		///<summary>dateVisit: the day of the visit, default for the last one with something completed.</summary>
		public void WriteVisitSummary(long patNum,DateTime dateVisit=default,long aptNum=0) {
			if(VisitSummaryProblem!="") {
				MsgBox.Show(_formMain,VisitSummaryProblem);
				return;
			}
			FrmDocumentDraft? frmDocumentDraft=_dictationHost.FindVisitSummary(patNum,dateVisit.Date);
			if(frmDocumentDraft!=null) {
				frmDocumentDraft.BringForward();
				return;
			}
			DocumentDraft? documentDraft=null;
			//A key of its own for each window: the day a window is about can be changed in it, and FindVisitSummary looks at that.
			Open("visit "+patNum.ToString(CultureInfo.InvariantCulture)+" "+Guid.NewGuid().ToString("N"),DocumentKind.VisitSummary,patNum,documentDraftOptions => {
				documentDraftOptions.AptNum=aptNum;
				documentDraftOptions.DateVisit=dateVisit.Date;
				documentDraftOptions.Place=MakePlace("VisitSummary","Text","PatNum",patNum);
				documentDraftOptions.FuncReadVisits=() => DocumentSourceReader.GetVisitDates(patNum);
				documentDraftOptions.FuncReadSources=x => x==default ? new DocumentSources() : DocumentSourceReader.ReadForVisit(patNum,x);
				documentDraftOptions.ActionKeepAftercare=AftercareTexts.Save;
				documentDraftOptions.ActionForgetAftercare=AftercareTexts.Remove;
			},documentWindowOptions => {
				documentDraft=documentWindowOptions.Draft;
				documentWindowOptions.PatientName=Patients.GetLim(patNum).GetNameFL();
				documentWindowOptions.Where="What was done, what comes next and how to look after it, for the patient to take home";
				documentWindowOptions.FuncMayKeepAftercare=() => Security.IsAuthorized(EnumPermType.Setup);
				documentWindowOptions.ListUses.Add(new DocumentUse("Print",(text,form) => Filled(() => Print(MakeSummary(patNum,GetSummary(documentDraft!,text))))));
				documentWindowOptions.ListUses.Add(new DocumentUse("E-mail",(text,form) => Email(patNum,GetSummary(documentDraft!,text),documentDraft!.DateVisit,form)));
				documentWindowOptions.ListUses.Add(new DocumentUse("Save to Images",(text,form) => Filled(() => SaveToImages(MakeSummary(patNum,GetSummary(documentDraft!,text)),patNum,
					"Visit summary, "+documentDraft!.DateVisit.ToString("d",CultureInfo.CurrentCulture),form))));
			});
		}

		private static string GetSummary(DocumentDraft documentDraft,string text) {
			return "Your visit on "+documentDraft.DateVisit.ToString("D",CultureInfo.CurrentCulture)+DocumentDraftReader.BetweenParagraphs+text;
		}

		private static SpeechPlace MakePlace(string window,string field,string nameKey,long key) {
			return new SpeechPlace { Window=window,Field=field,
				Keys=System.Text.Json.JsonSerializer.SerializeToElement(new Dictionary<string,long> { { nameKey,key } }) };
		}

		///<summary>Opens the window, or brings the one open about this forward.</summary>
		private void Open(string key,DocumentKind documentKind,long patNum,Action<DocumentDraftOptions> actionDraft,Action<DocumentWindowOptions> actionWindow) {
			FrmDocumentDraft? frmDocumentDraft=_dictationHost.FindDocument(key);
			if(frmDocumentDraft!=null) {
				frmDocumentDraft.BringForward();
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ChartModule)) {//it shows the chart's notes
				return;
			}
			DocumentDraftOptions? documentDraftOptions=_dictationHost.MakeDocumentOptions(documentKind,patNum);
			if(documentDraftOptions==null) {
				MsgBox.Show(_formMain,SpeechEntry.TextNotAnswering);
				return;
			}
			actionDraft(documentDraftOptions);
			DocumentWindowOptions documentWindowOptions=new DocumentWindowOptions(new DocumentDraft(documentDraftOptions)) { FormOwner=_formMain };
			actionWindow(documentWindowOptions);
			frmDocumentDraft=new FrmDocumentDraft(documentWindowOptions);
			_dictationHost.AddDocument(key,frmDocumentDraft);
			frmDocumentDraft.Show();
		}
		#endregion The three documents

		#region The practice's letters
		///<summary>The text of the program's own referral and patient letters where the letter's words go.</summary>
		private const string _bodyOfLetter="letter text";

		///<summary>The practice's default letter of the type when it has a static text that says "letter text", as the program's own has; else the program's
		///own.</summary>
		private static SheetDef GetLetterDef(SheetTypeEnum sheetType) {
			SheetDef? sheetDef=SheetDefs.GetSheetsDefault(sheetType,Clinics.ClinicNum);
			if(sheetDef!=null && sheetDef.SheetFieldDefs.Any(x => IsBody(x.FieldType,x.FieldValue))) {
				return sheetDef;
			}
			return SheetsInternal.GetSheetDef(sheetType);
		}

		private static bool IsBody(SheetFieldType sheetFieldType,string fieldValue) {
			return sheetFieldType==SheetFieldType.StaticText && string.Equals((fieldValue??"").Trim(),_bodyOfLetter,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>The letter could not be filled from the records.</summary>
		private sealed class LetterNotFilledException:ApplicationException {
			public LetterNotFilledException(string message):base(message) {
			}
		}

		///<summary>For a button that makes a letter: the draft's window says why there is none, and still has the text.</summary>
		private static DocumentUseResult Filled(Func<DocumentUseResult> func) {
			try {
				return func();
			}
			catch(LetterNotFilledException ex) {
				return DocumentUseResult.NotUsed(ex.Message);
			}
		}

		private static void Fill(Sheet sheet,long provNum=0) {
			FormsLeftOut formsLeftOut=new FormsLeftOut();
			if(!FormOpenL.TryFill(sheet,refAttachProvNum:provNum,formsLeftOut:formsLeftOut)) {
				throw new LetterNotFilledException("The letter cannot be filled now. "+formsLeftOut.Reasons);
			}
		}

		///<summary>Filled as every letter is; the text goes in last, so nothing in it is read as a field.</summary>
		private static Sheet MakeSheet(SheetTypeEnum sheetType,long patNum,string text,Action<Sheet> actionFill) {
			Sheet sheet=SheetUtil.CreateSheet(GetLetterDef(sheetType),patNum);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			actionFill(sheet);
			sheet.SheetFields.First(x => IsBody(x.FieldType,x.FieldValue)).FieldValue=text;//looked for now: filled through the API the sheet has new fields
			SheetUtil.CalculateHeights(sheet);
			return sheet;
		}

		public static Sheet MakeLetter(RefAttach refAttach,string text) {
			return MakeSheet(SheetTypeEnum.ReferralLetter,refAttach.PatNum,text,sheet => {
				SheetParameter.SetParameter(sheet,"ReferralNum",refAttach.ReferralNum);
				Fill(sheet,refAttach.ProvNum);
			});
		}

		public static Sheet MakeSummary(long patNum,string text) {
			Sheet sheet=MakeSheet(SheetTypeEnum.PatientLetter,patNum,text,x => Fill(x));
			sheet.Description="Visit Summary";
			return sheet;
		}
		#endregion The practice's letters

		#region What the buttons do
		private static DocumentUseResult CopyText(string text) {
			try {
				ODClipboard.SetClipboard(text);
			}
			catch(System.Runtime.InteropServices.ExternalException) {//another program holds the clipboard
				return DocumentUseResult.NotUsed("The text could not be copied. Try again.");
			}
			return DocumentUseResult.Used("Copied. Paste it into Narrative where this claim's attachments are sent.");
		}

		///<summary>The letter's own window, which saves, prints and e-mails it. Cancelled, the draft's window still has the text.</summary>
		private static DocumentUseResult OpenLetter(RefAttach refAttach,string text,Form? formOwner) {
			using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
			formSheetFillEdit.SheetCur=MakeLetter(refAttach,text);
			return formSheetFillEdit.ShowDialog(formOwner)==DialogResult.OK ? DocumentUseResult.Used("",isClosing:true) : DocumentUseResult.NotUsed();
		}

		private static DocumentUseResult Print(Sheet sheet) {
			if(!SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false)) {
				return DocumentUseResult.NotUsed();
			}
			SheetPrinting.Print(sheet,isTextCutKnown:true);
			return DocumentUseResult.Used("Sent to the printer, unless you cancelled it there.");
		}

		///<summary>The program's e-mail window with the text and the patient's address, not sent.</summary>
		private static DocumentUseResult Email(long patNum,string text,DateTime dateVisit,Form? formOwner) {
			if(!Security.IsAuthorized(EnumPermType.EmailSend)) {
				return DocumentUseResult.NotUsed();
			}
			Patient patient=Patients.GetPat(patNum);
			EmailAddress emailAddress=EmailAddresses.GetNewEmailDefault(Security.CurUser.UserNum,patient.ClinicNum);
			using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(MakeEmail(patient,text,dateVisit,emailAddress),emailAddress);
			formEmailMessageEdit.IsNew=true;
			return formEmailMessageEdit.ShowDialog(formOwner)==DialogResult.OK ? DocumentUseResult.Used("The e-mail window has it: sent, or saved there as you chose.")
				: DocumentUseResult.NotUsed();
		}

		public static EmailMessage MakeEmail(Patient patient,string text,DateTime dateVisit,EmailAddress emailAddress) {
			return new EmailMessage { PatNum=patient.PatNum,ToAddress=patient.Email,FromAddress=emailAddress.GetFrom(),
				Subject="Your visit on "+dateVisit.ToString("d",CultureInfo.CurrentCulture),BodyText=text,MsgType=EmailMessageSource.Manual };
		}

		///<summary>As a PDF in the category the user picks.</summary>
		private static DocumentUseResult SaveToImages(Sheet sheet,long patNum,string description,Form? formOwner) {
			if(!Security.IsAuthorized(EnumPermType.ImageCreate) || !SheetTextCutL.MayGoOn(sheet,isPaper:false,isPdf:true)) {
				return DocumentUseResult.NotUsed();
			}
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ImageCats);
			formDefinitionPicker.Text="Choose the Images category";
			if(formDefinitionPicker.ShowDialog(formOwner)!=DialogResult.OK || formDefinitionPicker.ListDefsSelected.Count==0) {
				return DocumentUseResult.NotUsed();
			}
			try {
				File(sheet,patNum,description,formDefinitionPicker.ListDefsSelected[0].DefNum);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the images folder, the cloud storage or the database
				ApiLog.Write("Document: it could not be filed in Images: "+ex.GetType().Name);
				return DocumentUseResult.NotUsed("It could not be filed in Images. Check that the images folder can be reached, and try again.");
			}
			return DocumentUseResult.Used("Filed in Images, "+formDefinitionPicker.ListDefsSelected[0].ItemName+".");
		}

		public static Document File(Sheet sheet,long patNum,string description,long defNumCategory) {
			return ImageStore.Import(MakePdf(sheet),defNumCategory,ImageType.Document,Patients.GetPat(patNum),fileExtension:".pdf",actionFields:x => x.Description=description);
		}

		public static byte[] MakePdf(Sheet sheet) {
			using PdfDocument pdfDocument=SheetPrinting.CreatePdf(sheet,doSave:false);
			using MemoryStream memoryStream=new MemoryStream();
			pdfDocument.Save(memoryStream,false);
			return memoryStream.ToArray();
		}
		#endregion What the buttons do
	}
}
