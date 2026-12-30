using Microsoft.CSharp;
//using Microsoft.Vsa;
using System.CodeDom.Compiler;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using CodeBase;
using System.Linq;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental{
	public delegate List<Document> SaveFileAsDocDelegate(bool isSigSave,Sheet sheetTP);

	///<summary></summary>
	public partial class FormTPsign : FormODBase {
		///<summary>The pictures of the window's toolbar ImageList by index (UI-9b-4, docs/port-notes/UI-9b.md, section 5): the purposes of today's ImageIndex pictures in their order, as icons (ToolBarOD.SetImageListIcons), so a plug-in's button set by ImageIndex still shows the same purpose.</summary>
		public static readonly EnumIcons[] ArrayIconsImageList=new EnumIcons[] { EnumIcons.Print,EnumIcons.ArrowLeft,EnumIcons.ArrowRight };
		///<summary></summary>
		public int TotalPages;
		///<summary></summary>
		public PrintDocument PrintDocumentCur;
		///<summary>The rows that are signed, as the caller read them with the plan. Null: read here.</summary>
		public List<ProcTP> ListProcTPsRead;

		///<summary>Read through the OpenPMS API they are always given.</summary>
		private List<ProcTP> GetRowsOfPlan() {
			return OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.TreatmentPlans) ? ListProcTPsRead : ListProcTPsRead??ProcTPs.RefreshForTP(TreatPlanCur.TreatPlanNum);
		}

		///<summary>Whether the stored copy of the plan has its file, as the caller read it. Null: looked up here.</summary>
		public bool? IsCopyThere;
		private bool _sigChanged;
		public TreatPlan TreatPlanCur;
		private TreatPlan _treatPlanOld;
		///<summary>Must be sorted by primary key.</summary>
		private List<ProcTP> _listProcTPs;
		//private bool allowTopaz;
		///<summary>Should be set to ContrTreat.SaveTPAsDocument(). Can save multiple copies if multiple TP image categories are defined.</summary>
		public SaveFileAsDocDelegate SaveFileAsDocDelegate_;
		public Sheet SheetTP;
		///<summary>True if printing with sheets, false if printing with classic view.</summary>
		public bool DoPrintUsingSheets;
		///<summary>True if sheetTP has a practice signature box.</summary>
		private bool _hasSigPractice;
		private bool _hasSigPracticeChanged;
		///<summary>Boxes whose signer was changed with Change User, and whether domain credentials were used. The signer is the box's UserSig.</summary>
		private Dictionary<SignatureBoxWrapper,bool> _dictSigBoxDomainAuth=new Dictionary<SignatureBoxWrapper,bool>();
		///<summary>The typed names as the text boxes showed them at first, so that filling them in does not count as signing.</summary>
		private string _typedSigShown="";
		private string _typedSigPracticeShown="";

		///<summary></summary>
		public FormTPsign(){
			InitializeComponent();//Required for Windows Form Designer support
			ToolBarMain.SetImageListIcons(ArrayIconsImageList);//UI-9b-4: the list of icons
			InitializeLayoutManager();
			_apiSigners=SignerL.Open(this);
		}

		private void FormTPsign_Load(object sender, System.EventArgs e) {
			_treatPlanOld=TreatPlanCur.Copy();
			//this window never comes up for new TP.  Always saved ahead of time.
			if(!Security.IsAuthorized(EnumPermType.TreatPlanSign,TreatPlanCur.DateTP)) {
				butSave.Enabled=false;
				signatureBoxWrapper.Enabled=false;
				signatureBoxWrapperPractice.Enabled=false;
				textTypeSig.Enabled=false;
				textTypeSigPractice.Enabled=false;
			}
			_hasSigPractice=false;
			if(SheetTP!=null) {
				_hasSigPractice=(SheetTP.SheetFields.Any(x => x.FieldType==SheetFieldType.SigBoxPractice) && DoPrintUsingSheets);
			}
			LayoutToolBar();
			ToolBarMain.Buttons["FullPage"].IsTogglePushed=true;
			LayoutPreview();
			if(PrintDocumentCur==null) {//Sheets
				//TODO:Implement ODprintout pattern - MigraDoc
				//Just signing the TP, there is no way to print a Treat' Plan from the Sign TP window, so suppress the printer dialogs.
				//Users will click the Print TP button from the Treat' Plan module when they want to print.
				PrinterL.PrintPreviewControlOverride=previewContr;//Sets the printdoc to previewContr.Document after validation. Otherwise shows error.
				SheetPrinting.Print(SheetTP,isPrintDocument:false,isPreviewMode:true);
				if(ODprintout.CurPrintout.SettingsErrorCode!=PrintoutErrorCode.Success) {
					DialogResult=DialogResult.Cancel;
					return;
				}
				PrintDocumentCur=ODprintout.CurPrintout.PrintDoc;
			}
			else {//MigraDoc
				if(PrintDocumentCur.DefaultPageSettings.PrintableArea.Height==0) {
					PrintDocumentCur.DefaultPageSettings.PaperSize=new PaperSize("default",850,1100);
				}
				previewContr.Document=PrintDocumentCur;
			}
			SetSize();
			ToolBarMain.Buttons["PageNum"].Text=(previewContr.StartPage+1).ToString()
				+" / "+TotalPages.ToString();
			_listProcTPs=GetRowsOfPlan();
			//Fill TP signature
			signatureBoxWrapper.SignatureMode=UI.SignatureBoxWrapper.SigMode.TreatPlan;
			TreatPlanSigning.FillSignature(signatureBoxWrapper,TreatPlanCur.SigIsTopaz,TreatPlanCur,_listProcTPs,TreatPlanCur.Signature);
			//There are two signature boxes and only one SigIsTopaz column.
			//The patient and the practice could have signed the treatment plan using different mediums so attempt to load both just in case.
			if(!signatureBoxWrapper.IsValid) {
				TreatPlanSigning.FillSignature(signatureBoxWrapper,!TreatPlanCur.SigIsTopaz,TreatPlanCur,_listProcTPs,TreatPlanCur.Signature);
			}
			SheetField sheetField;
			if(SheetTP!=null) {
				sheetField=SheetTP.SheetFields.FirstOrDefault(x => x.FieldType==SheetFieldType.SigBox);
				if(!string.IsNullOrEmpty(sheetField?.FieldName)) {
					labelSig.Text=$"{sheetField.FieldName} sign here --->";
				}
				SignatureBoxSheetCheck(sheetField,signatureBoxWrapper);
				sheetField=SheetTP.GetSheetFieldByName("SignatureText");
				if(sheetField!=null) {
					textTypeSig.Text=TreatPlanCur.SignatureText;
					_typedSigShown=textTypeSig.Text;
					labelTypeSig.Visible=true;
					textTypeSig.Visible=true;
				}
			}
			//Fill TP practice signature if printing using sheets
			signatureBoxWrapperPractice.SignatureMode=UI.SignatureBoxWrapper.SigMode.TreatPlan;
			if(!_hasSigPractice) {
				//The hidden box still holds a drawn practice signature, so it can follow a change of the patient's typed name (TreatPlanSigning).
				TreatPlanSigning.FillSignature(signatureBoxWrapperPractice,false,TreatPlanCur,_listProcTPs,TreatPlanCur.SignaturePractice);
				return;
			}
			signatureBoxWrapperPractice.Visible=true;
			labelSigPractice.Visible=true;
			TreatPlanSigning.FillSignature(signatureBoxWrapperPractice,TreatPlanCur.SigIsTopaz,TreatPlanCur,_listProcTPs,TreatPlanCur.SignaturePractice);
			//There are two signature boxes and only one SigIsTopaz column.
			//The patient and the practice could have signed the treatment plan using different mediums so attempt to load both just in case.
			if(!signatureBoxWrapperPractice.IsValid) {
				TreatPlanSigning.FillSignature(signatureBoxWrapperPractice,!TreatPlanCur.SigIsTopaz,TreatPlanCur,_listProcTPs,TreatPlanCur.SignaturePractice);
			}
			sheetField=SheetTP.SheetFields.FirstOrDefault(x => x.FieldType==SheetFieldType.SigBoxPractice);
			if(sheetField!=null && !string.IsNullOrEmpty(sheetField.FieldName)) {
				labelSigPractice.Text=$"{sheetField.FieldName} sign here --->";
			}
			SignatureBoxSheetCheck(sheetField,signatureBoxWrapperPractice);
			sheetField=SheetTP.GetSheetFieldByName("SignaturePracticeText");
			if(sheetField==null) {
				return;
			}
			textTypeSigPractice.Text=TreatPlanCur.SignaturePracticeText;
			_typedSigPracticeShown=textTypeSigPractice.Text;
			labelTypeSigPractice.Visible=true;//defaulted to be hidden
			textTypeSigPractice.Visible=true;
		}

		private void SetSize(){
			if(!ToolBarMain.Buttons["FullPage"].IsTogglePushed) {//100%
				previewContr.Zoom=1;
				return;
			}
			//if document fits within window, then don't zoom it bigger; leave it at 100%
			if(PrintDocumentCur.DefaultPageSettings.PaperSize.Height<previewContr.ClientSize.Height
				&& PrintDocumentCur.DefaultPageSettings.PaperSize.Width<previewContr.ClientSize.Width)
			{
				previewContr.Zoom=1;
				return;
			}
			//if document ratio is taller than screen ratio, shrink by height.
			if(PrintDocumentCur.DefaultPageSettings.PaperSize.Height
				/PrintDocumentCur.DefaultPageSettings.PaperSize.Width
				> previewContr.ClientSize.Height / previewContr.ClientSize.Width)
			{
				previewContr.Zoom=previewContr.ClientSize.Height
					/(double)PrintDocumentCur.DefaultPageSettings.PaperSize.Height;
				return;
			}
			//otherwise, shrink by width
			previewContr.Zoom=previewContr.ClientSize.Width
				/(double)PrintDocumentCur.DefaultPageSettings.PaperSize.Width;
		}

		///<summary>SignatureBoxes can be restricted to providers, and are allowed to be signed electronically if enabled within sheets.</summary>
		private void SignatureBoxSheetCheck(SheetField sheetField,SignatureBoxWrapper signatureBoxWrapper) {
			if(sheetField==null) {
				return;
			}
			if(sheetField.IsSigProvRestricted && (Security.CurUser==null || Security.CurUser.UserNum<1 || Security.CurUser.ProvNum<1)) {
				signatureBoxWrapper.Enabled=false;
			}
			if(Security.CurUser==null) {
				return;
			}
			if (Security.CurUser.UserNum>0 //Is currently a logged in user
				&& sheetField.CanElectronicallySign) //If the field allows for electronic signature
			{
				signatureBoxWrapper.SetAllowDigitalSig(true,true);
			}
			AddChangeUserButton(sheetField,signatureBoxWrapper);
		}

		///<summary>25.1: a Change User button under the box's label, so a provider can sign on someone else's workstation without logging off.
		///Only for boxes that allow electronic signing or are restricted to providers, and only when the user may sign treatment plans.</summary>
		private void AddChangeUserButton(SheetField sheetField,SignatureBoxWrapper signatureBoxWrapper) {
			if(!SheetSignatureSigners.IsChangeUserBox(sheetField) || !butSave.Enabled) {
				return;
			}
			//UI-12 slice 16: the button and the signer's name end UiGrid.LABEL_GAP before the box, as its caption does: the button under the
			//caption's two lines (41 px), the name UiGrid.CAPTION_GAP under the button.
			int xRight=signatureBoxWrapper.Location.X-LayoutManager.Scale(UiGrid.LABEL_GAP);
			OpenPmsDental.UI.Button butChangeUser=new OpenPmsDental.UI.Button();
			butChangeUser.Text=Lan.g(this,"Change User");
			butChangeUser.Size=new Size(LayoutManager.Scale(95),LayoutManager.Scale(24));
			butChangeUser.Location=new Point(xRight-butChangeUser.Width,signatureBoxWrapper.Location.Y+LayoutManager.Scale(41));
			Label labelSigner=new Label();
			labelSigner.Size=new Size(LayoutManager.Scale(150),LayoutManager.Scale(16));//ends where the typed-signature row starts (box + 4 px)
			labelSigner.Location=new Point(xRight-labelSigner.Width,butChangeUser.Bottom+LayoutManager.Scale(UiGrid.CAPTION_GAP));
			labelSigner.TextAlign=ContentAlignment.MiddleRight;
			butChangeUser.Click+=(sender,e) => ChangeSigBoxUser(sheetField,signatureBoxWrapper,labelSigner);
			LayoutManager.Add(butChangeUser,panelSig);
			LayoutManager.Add(labelSigner,panelSig);
		}

		///<summary>Switches the signer of one box. Security.CurUser does not change. Clears the box's signature.</summary>
		private void ChangeSigBoxUser(SheetField sheetField,SignatureBoxWrapper signatureBoxWrapper,Label labelSigner) {
			using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:true,isSigBox:true);
			formLogOn.ShowDialog();
			if(formLogOn.DialogResult!=DialogResult.OK || formLogOn.UserodSimpleSwitch==null) {
				return;
			}
			Userod userod=formLogOn.UserodSimpleSwitch;
			if(!SignerL.TryChange(this,_apiSigners,signatureBoxWrapper==signatureBoxWrapperPractice ? 2 : 1,signatureBoxWrapper.UserSig??Security.CurUser,userod,
				formLogOn.IsDomainAuthenticated,apiArea:OpenPmsDentalBusiness.Api.ApiArea.TreatmentPlans))
			{
				return;
			}
			signatureBoxWrapper.ClearSignature();
			signatureBoxWrapper.UserSig=userod;
			_dictSigBoxDomainAuth[signatureBoxWrapper]=formLogOn.IsDomainAuthenticated;
			signatureBoxWrapper.Enabled=SheetSignatureSigners.CanUserSign(sheetField,userod);
			signatureBoxWrapper.SetAllowDigitalSig(SheetSignatureSigners.CanUserESign(sheetField,userod,isInTerminal:false),true);
			labelSigner.Text=Lan.g(this,"Signer:")+" "+userod.UserName;
			if(!signatureBoxWrapper.Enabled) {
				MsgBox.Show(this,"This signature box is restricted to providers, and the selected user is not linked to a provider.");
			}
		}

		///<summary>Log text for a box signed after a change of user, or "" when the box's signer was not changed or it was not signed.</summary>
		private string GetSwitchedSignerLogText(SignatureBoxWrapper signatureBoxWrapper,bool isSigChanged,string signature) {
			if(!isSigChanged || signatureBoxWrapper.UserSig==null || string.IsNullOrEmpty(signature)) {
				return "";
			}
			_dictSigBoxDomainAuth.TryGetValue(signatureBoxWrapper,out bool isDomainAuth);
			string text=", "+Lan.g(this,"signed by")+" "+signatureBoxWrapper.UserSig.UserName+" "+Lan.g(this,"after a change of user");
			if(isDomainAuth) {
				text+=" "+Lan.g(this,"(domain authentication)");
			}
			return text;
		}

		///<summary>Causes the toolbar to be laid out again.</summary>
		public void LayoutToolBar(){
			ToolBarMain.Buttons.Clear();
			//ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Print"),EnumIcons.Print,"","Print"));
			//ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ToolBarMain.Buttons.Add(new ODToolBarButton("",EnumIcons.ArrowLeft,"Go Back One Page","Back"));
			ODToolBarButton toolBarButton=new ODToolBarButton("",-1,"","PageNum");
			toolBarButton.Style=ODToolBarButtonStyle.Label;
			ToolBarMain.Buttons.Add(toolBarButton);
			ToolBarMain.Buttons.Add(new ODToolBarButton("",EnumIcons.ArrowRight,"Go Forward One Page","Fwd"));
			toolBarButton=new ODToolBarButton(Lan.g(this,"FullPage"),-1,Lan.g(this,"FullPage"),"FullPage");
			toolBarButton.Style=ODToolBarButtonStyle.ToggleButton;
			ToolBarMain.Buttons.Add(toolBarButton);
			toolBarButton=new ODToolBarButton(Lan.g(this,"100%"),-1,Lan.g(this,"100%"),"100");
			toolBarButton.Style=ODToolBarButtonStyle.ToggleButton;
			ToolBarMain.Buttons.Add(toolBarButton);
			//ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			//ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Close"),-1,"Close This Window","Close"));
		}

		private void FormReport_Layout(object sender, System.Windows.Forms.LayoutEventArgs e) {
			if(LayoutManager==null) {
				return;//UI-2b: InitializeLayoutManager maps the designer fonts to Segoe UI, which lays the window out before LayoutManager is set
			}
			LayoutPreview();
		}

		///<summary>UI-12 slice 16: the preview between the toolbar and the signature panel with the grid's padding on every side (it stood edge to
		///edge); the treatment plan inside it is drawn by the preview as before.</summary>
		private void LayoutPreview() {
			int pad=LayoutManager.Scale(UiGrid.PAD);
			LayoutManager.Move(previewContr,new Rectangle(pad,ToolBarMain.Bottom+pad,ClientSize.Width-2*pad,ClientSize.Height-ToolBarMain.Bottom-panelSig.Height-2*pad));
		}

		/*//I don't think we need this:
		///<summary></summary>
		private void FillSignature() {
			textNote.Text="";
			sigBox.ClearTablet();
			if(!panelNote.Visible) {
				return;
			}
			DataRow obj=(DataRow)TreeDocuments.SelectedNode.Tag;
			textNote.Text=DocSelected.Note;
			sigBox.Visible=true;
			sigBox.SetTabletState(0);//never accepts input here
			labelInvalidSig.Visible=false;
			//Topaz box is not supported in Unix, since the required dll is Windows native.
			if(Environment.OSVersion.Platform!=PlatformID.Unix) {
				sigBoxTopaz.Location=sigBox.Location;//this puts both boxes in the same spot.
				sigBoxTopaz.Visible=false;
				((Topaz.SigPlusNET)sigBoxTopaz).SetTabletState(0);
			}
			//A machine running Unix will have DocSelected.SigIsTopaz set to false here, because the visibility of the panelNote
			//will be set to false in the case of Unix and SigIsTopaz. Therefore, the else part of this if-else clause is always
			//run on Unix systems.
			if(DocSelected.SigIsTopaz) {
				if(DocSelected.Signature!=null && DocSelected.Signature!="") {
					sigBox.Visible=false;
					sigBoxTopaz.Visible=true;
					((Topaz.SigPlusNET)sigBoxTopaz).ClearTablet();
					((Topaz.SigPlusNET)sigBoxTopaz).SetSigCompressionMode(0);
					((Topaz.SigPlusNET)sigBoxTopaz).SetEncryptionMode(0);
					((Topaz.SigPlusNET)sigBoxTopaz).SetKeyString(GetHashString(DocSelected));
					((Topaz.SigPlusNET)sigBoxTopaz).SetEncryptionMode(2);//high encryption
					((Topaz.SigPlusNET)sigBoxTopaz).SetSigCompressionMode(2);//high compression
					((Topaz.SigPlusNET)sigBoxTopaz).SetSigString(DocSelected.Signature);
					if(((Topaz.SigPlusNET)sigBoxTopaz).NumberOfTabletPoints() == 0) {
						labelInvalidSig.Visible=true;
					}
				}
			}
			else {
				sigBox.ClearTablet();
				if(DocSelected.Signature!=null && DocSelected.Signature!="") {
					sigBox.Visible=true;
					sigBoxTopaz.Visible=false;
					sigBox.SetKeyString(GetHashString(DocSelected));
					sigBox.SetSigString(DocSelected.Signature);
					if(sigBox.NumberOfTabletPoints()==0) {
						labelInvalidSig.Visible=true;
					}
					sigBox.SetTabletState(0);//not accepting input.
				}
			}
		}*/

		private void ToolBarMain_ButtonClick(object sender, OpenPmsDental.UI.ODToolBarButtonClickEventArgs e) {
			//MessageBox.Show(e.Button.Tag.ToString());
			switch(e.Button.Tag.ToString()){
				//case "Print":
				//	ToolBarPrint_Click();
				//	break;
				case "Back":
					OnBack_Click();
					break;
				case "Fwd":
					OnFwd_Click();
					break;
				case "FullPage":
					OnFullPage_Click();
					break;
				case "100":
					On100_Click();
					break;
				//case "Close":
				//	OnClose_Click();
				//	break;
			}
		}

		private void OnPrint_Click() {
			//TODO: Implement ODprintout pattern
			if(!PrinterL.SetPrinter(PrintDocumentCur,PrintSituation.TPPerio,PrintedItem.OfRecord(PrintedKind.SignedTreatPlan,TreatPlanCur.TreatPlanNum,TreatPlanCur.PatNum,TreatPlanCur.DateTP))){
				return;
			}
			if(PrintDocumentCur.OriginAtMargins){
				//In the sheets framework,we had to set margins to 20 because of a bug in their preview control.
				//We now need to set it back to 0 for the actual printing.
				//Hopefully, this doesn't break anything else.
				PrintDocumentCur.DefaultPageSettings.Margins=new Margins(0,0,0,0);
			}
			try{
				PrintDocumentCur.Print();
			}
			catch(Exception e){
				MessageBox.Show(Lan.g(this,"Error: ")+e.Message);
			}
			DialogResult=DialogResult.OK;
		}

		private void OnClose_Click() {
			this.Close();
		}

		private void OnBack_Click(){
			if(previewContr.StartPage==0) {
				return;
			}
			previewContr.StartPage--;
			ToolBarMain.Buttons["PageNum"].Text=(previewContr.StartPage+1).ToString()
				+" / "+TotalPages.ToString();
			ToolBarMain.Invalidate();
		}

		private void OnFwd_Click(){
			//if(printPreviewControl2.StartPage==totalPages-1) return;
			previewContr.StartPage++;
			ToolBarMain.Buttons["PageNum"].Text=(previewContr.StartPage+1).ToString()
				+" / "+TotalPages.ToString();
			ToolBarMain.Invalidate();
		}

		private void OnFullPage_Click(){
			ToolBarMain.Buttons["100"].IsTogglePushed=!ToolBarMain.Buttons["FullPage"].IsTogglePushed;
			ToolBarMain.Invalidate();
			SetSize();
		}

		private void On100_Click(){
			ToolBarMain.Buttons["FullPage"].IsTogglePushed=!ToolBarMain.Buttons["100"].IsTogglePushed;
			ToolBarMain.Invalidate();
			SetSize();
		}

		private void signatureBoxWrapper_SignatureChanged(object sender,EventArgs e) {
			_sigChanged=true;
		}

		private void signatureBoxWrapperPractice_SignatureChanged(object sender,EventArgs e) {
			_hasSigPracticeChanged=true;
		}

		///<summary>What the user did in one signature box and its typed name, for the rules of TreatPlanSigning.</summary>
		private TreatPlanSignBox GetSignBox(SignatureBoxWrapper signatureBoxWrapper,bool isBoxChanged,string typedName,string typedNameShown) {
			TreatPlanSignBox treatPlanSignBox=new TreatPlanSignBox();
			treatPlanSignBox.IsBoxChanged=isBoxChanged;
			treatPlanSignBox.IsNameChanged=typedName!=typedNameShown;
			treatPlanSignBox.TypedName=typedName;
			treatPlanSignBox.FuncIsReadable=() => signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank;
			treatPlanSignBox.FuncGetSignature=signatureBoxWrapper.GetSignature;
			treatPlanSignBox.FuncGetIsTopaz=signatureBoxWrapper.GetSigIsTopaz;
			treatPlanSignBox.FuncGetStrokes=() => {
				List<List<PointF>> listStrokes=signatureBoxWrapper.GetStrokes(out SizeF sizeBox);
				return (listStrokes,sizeBox);
			};
			treatPlanSignBox.FuncGetDateTimeDigital=() => signatureBoxWrapper.DateTimeDigital;
			treatPlanSignBox.IsSignerChanged=signatureBoxWrapper.UserSig!=null;
			treatPlanSignBox.Signer=_apiSigners.Get(signatureBoxWrapper==signatureBoxWrapperPractice ? 2 : 1);
			treatPlanSignBox.IsSignerByDomain=_dictSigBoxDomainAuth.TryGetValue(signatureBoxWrapper,out bool isDomainAuth) && isDomainAuth;
			return treatPlanSignBox;
		}

		private TreatPlanSignBox GetSignBoxPatient() {
			return GetSignBox(signatureBoxWrapper,_sigChanged,textTypeSig.Text,_typedSigShown);
		}

		private TreatPlanSignBox GetSignBoxPractice() {
			return GetSignBox(signatureBoxWrapperPractice,_hasSigPractice && _hasSigPracticeChanged,textTypeSigPractice.Text,_typedSigPracticeShown);
		}

		private void SaveSignature() {
			TreatPlan treatPlanSigned=TreatPlanSigning.GetSigned(_treatPlanOld,_listProcTPs,GetSignBoxPatient(),GetSignBoxPractice(),MiscData.GetNowDateTime);
			//Into the same object: the module's classic printing reads the plan it gave this window.
			TreatPlanCur.SignatureText=treatPlanSigned.SignatureText;
			TreatPlanCur.Signature=treatPlanSigned.Signature;
			TreatPlanCur.DateTSigned=treatPlanSigned.DateTSigned;
			TreatPlanCur.SignaturePracticeText=treatPlanSigned.SignaturePracticeText;
			TreatPlanCur.SignaturePractice=treatPlanSigned.SignaturePractice;
			TreatPlanCur.DateTPracticeSigned=treatPlanSigned.DateTPracticeSigned;
			TreatPlanCur.SigIsTopaz=treatPlanSigned.SigIsTopaz;
			SetSheetField("SignatureText",TreatPlanCur.SignatureText!=_treatPlanOld.SignatureText,TreatPlanCur.SignatureText);
			SetSheetField("DateTSigned",TreatPlanCur.DateTSigned!=_treatPlanOld.DateTSigned,GetDateText(TreatPlanCur.DateTSigned));
			SetSheetField("SignaturePracticeText",TreatPlanCur.SignaturePracticeText!=_treatPlanOld.SignaturePracticeText,TreatPlanCur.SignaturePracticeText);
			SetSheetField("DateTPracticeSigned",TreatPlanCur.DateTPracticeSigned!=_treatPlanOld.DateTPracticeSigned,GetDateText(TreatPlanCur.DateTPracticeSigned));
		}

		private static string GetDateText(DateTime dateTime) {
			return dateTime.Year>1880 ? dateTime.ToShortDateString() : "";
		}

		///<summary>Puts a value this window changed on the sheet the PDF is made from.</summary>
		private void SetSheetField(string fieldName,bool isChanged,string value) {
			SheetField sheetField=SheetTP?.GetSheetFieldByName(fieldName);
			if(sheetField!=null && isChanged) {
				sheetField.FieldValue=value;
			}
		}

		///<summary>False, after showing the message, when a changed Topaz signature box's 32-bit helper cannot be reached, for example it ended
		///after the patient signed and the signature went with it (S3a-14g). Checks the patient's box when isSigChanged and the practice's box
		///when isSigPracticeChanged.</summary>
		private bool AreTopazSignaturesReachable(bool isSigChanged,bool isSigPracticeChanged) {
			try {
				if(isSigChanged && signatureBoxWrapper.GetSigIsTopaz()) {
					signatureBoxWrapper.CheckTopazSignatureReachable();
				}
				if(isSigPracticeChanged && signatureBoxWrapperPractice.GetSigIsTopaz()) {
					signatureBoxWrapperPractice.CheckTopazSignatureReachable();
				}
			}
			catch(Helper32Exception ex) {
				MessageBox.Show(this,ex.Message);
				return false;
			}
			return true;
		}

		private void butSave_Click(object sender,EventArgs e) {
			//Captured before saving: the PDF step below can change these flags.
			TreatPlanSignBox treatPlanSignBoxPatient=GetSignBoxPatient();
			TreatPlanSignBox treatPlanSignBoxPractice=GetSignBoxPractice();
			bool isSigChanged=treatPlanSignBoxPatient.IsBoxChanged || treatPlanSignBoxPatient.IsNameChanged;
			bool isSigPracticeChanged=treatPlanSignBoxPractice.IsBoxChanged || treatPlanSignBoxPractice.IsNameChanged;
			//S3a-14g: a Topaz signature the 32-bit helper lost stops the save here, with the message, before the plan is written; the window stays
			//open, so the user can clear the box and sign again. Before, GetSignature's failure ended the program.
			if(!AreTopazSignaturesReachable(isSigChanged,isSigPracticeChanged)) {
				return;
			}
			string messageProblem;
			try {
				messageProblem=TreatPlanSigning.GetProblem(_treatPlanOld,treatPlanSignBoxPatient,treatPlanSignBoxPractice);
			}
			catch(Helper32Exception ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			if(messageProblem=="" && TreatPlanCalls.IsOn()) {//MA-ROUTE-TP: FormTPsign.Routed.cs; the API compares the plan with what this window read
				SaveRouted(treatPlanSignBoxPatient,treatPlanSignBoxPractice);
				return;
			}
			if(messageProblem=="" && !TreatPlanCalls.IsOn() && (isSigChanged || isSigPracticeChanged)) {
				messageProblem=TreatPlanSigning.GetChangedMessage(_treatPlanOld,_listProcTPs);
			}
			if(messageProblem!="") {
				MessageBox.Show(this,messageProblem);
				return;
			}
			try {
				SaveSignature();//"saves" signature to TPCur, does not save to DB.
			}
			catch(Helper32Exception ex) {
				MessageBox.Show(this,ex.Message);//the helper ended after the check: nothing is written yet
				return;
			}
			_sigChanged=isSigChanged;//for the PDF below; not before, since the window can stay open until here
			_hasSigPracticeChanged=isSigPracticeChanged;
			string logTextSigners=GetSwitchedSignerLogText(signatureBoxWrapper,isSigChanged,TreatPlanCur.Signature)
				+GetSwitchedSignerLogText(signatureBoxWrapperPractice,isSigPracticeChanged,TreatPlanCur.SignaturePractice);
			TreatPlans.Update(TreatPlanCur,_treatPlanOld);//save signature to DB.
			TreatPlanCur.ListProcTPs=GetRowsOfPlan();
			if(DoPrintUsingSheets) {
				SheetParameter.SetParameter(SheetTP,"TreatPlan",TreatPlanCur); //update TP on sheet to have new signature for generating pdfs
			}
			if(TreatPlanCur.SignaturePractice.Length>0 && TreatPlanCur.DocNum==0 && PrefC.GetBool(PrefName.TreatPlanSaveSignedToPdf)) {
				_hasSigPracticeChanged=true;
			}
			if(TreatPlanCur.Signature.Length>0 && TreatPlanCur.DocNum==0 && PrefC.GetBool(PrefName.TreatPlanSaveSignedToPdf)) {
				_sigChanged=true;
			}
			else if(TreatPlanCur.DocNum>0 && !Documents.DocExists(TreatPlanCur.DocNum) && PrefC.GetBool(PrefName.TreatPlanSaveSignedToPdf)) {
				//Setting SigChanged to True will resave document below.
				bool doResave=MsgBox.Show(this,MsgBoxButtons.YesNo,"Cannot find saved copy of signed PDF, would you like to resave the document?");
				_sigChanged=doResave;
				_hasSigPracticeChanged=doResave;
			}
			if(PrefC.GetBool(PrefName.TreatPlanSaveSignedToPdf) && SaveFileAsDocDelegate_!=null
				&& ((_sigChanged && TreatPlanCur.Signature.Length>0) || (_hasSigPracticeChanged && TreatPlanCur.SignaturePractice.Length>0)))
			{
				List<Document> docs=SaveFileAsDocDelegate_(true,SheetTP);
				if(docs.Count>0) {
					TreatPlan treatPlanBeforeDoc=TreatPlanCur.Copy();
					TreatPlanCur.DocNum=docs[0].DocNum;//attach first Doc to TP.
					TreatPlans.Update(TreatPlanCur,treatPlanBeforeDoc); //update docnum only. must be called after signature is updated.
				}
			}
			SecurityLogs.MakeLogEntry(EnumPermType.TreatPlanEdit,TreatPlanCur.PatNum,"Sign TP"+logTextSigners);
			DialogResult=DialogResult.OK;
		}

		private void FormTPsign_FormClosing(object sender,FormClosingEventArgs e) {
			signatureBoxWrapperPractice?.SetTabletState(0);
			signatureBoxWrapper?.SetTabletState(0);
		}

	}
}