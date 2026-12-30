using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using CodeBase;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormEtransEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Etrans EtransCur;
		private Etrans _etransAck;
		//private bool headingPrinted;
		private int _linesPrinted;
		///<summary>What is being printed, when it was read for the print. Null: the message that the window has.</summary>
		private string _textPrint;
		private string _msgText;
		private string _msgTextAck="";

		///<summary></summary>
		public FormEtransEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Etrans>(textNote,nameof(Etrans.Note));
			_textLimits.Set<Etrans>(textAckCode,nameof(Etrans.AckCode));
			_textLimits.Set<Etrans>(textAckNote,nameof(Etrans.Note));
			Lan.F(this);
		}

		private void FormEtransEdit_Load(object sender,EventArgs e) {
			if(ClaimReads.IsOn()) {//READS-RD6
				Reads_Open();
				return;
			}
			_msgText=EtransMessageTexts.GetMessageText(EtransCur.EtransMessageTextNum);
			_=ShowErasNotListedAsync(EtransCur.Copy(),_msgText);
			if(EtransCur.AckEtransNum>0) {
				_etransAck=Etranss.GetEtrans(EtransCur.AckEtransNum);
				if(_etransAck!=null) {
					_msgTextAck=EtransMessageTexts.GetMessageText(_etransAck.EtransMessageTextNum);
				}
			}
			//NAMES-2 (record-names-2.md, section 6.1): the claim by its date of service and carrier, its number kept.
			FillWindow(EtransCur.ClaimNum==0 ? "" : RecordNameReader.ReadClaimWhat(EtransCur.ClaimNum)??EtransCur.ClaimNum.ToString());
		}

		private void FillWindow(string textClaim) {
			new MessageShown(_msgText,EtransCur,isAsItCame:_noteStored!=null).Fill(textMessageText);
			textDateTimeTrans.Text=EtransCur.DateTimeTrans.ToString();
			textClaimNum.Text=textClaim;
			textBatchNumber.Text=EtransCur.BatchNumber.ToString();
			textTransSetNum.Text=EtransCur.TransSetNum.ToString();
			textAckCode.Text=EtransCur.AckCode;
			textNote.Text=EtransCur.Note;
			if(EtransCur.Etype==EtransType.ClaimSent){
				if(X12object.IsX12(_msgText)) {
					X12object x12object=new X12object(_msgText);
					if(x12object.IsFormat4010()) {
						X837_4010 x837_4010=new X837_4010(_msgText);
						checkAttachments.Checked=x837_4010.AttachmentsWereSent(EtransCur.ClaimNum);//This function does not currently work, so the corresponding checkbox is hidden on the form as well.
					}
					else if(x12object.IsFormat5010()) {
						X837_5010 x837_5010=new X837_5010(_msgText);
						checkAttachments.Checked=x837_5010.AttachmentsWereSent(EtransCur.ClaimNum);//This function does not currently work, so the corresponding checkbox is hidden on the form as well.
					}
				}
			}
			if(EtransCur.AckEtransNum>0){
				if(_etransAck!=null){
					new MessageShown(_msgTextAck,EtransCur,isAsItCame:_noteStored!=null).Fill(textAckMessage);
					textAckDateTime.Text=_etransAck.DateTimeTrans.ToString();
					textAckNote.Text=_etransAck.Note;
				}
			}
			else{
				_etransAck=null;
				groupAck.Visible=false;
			}
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Not Canadian.
				butPrintAck.Visible=false;
			}
		}

		///<summary>The message itself, for paper: whole but the sign-in for the clearinghouse.</summary>
		private string[] GetLinesPrint() {
			string text=_textPrint??MessageTextShown.HideSignIn(_msgText);
			return text=="" ? new string[0] : text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
		}

		///<summary>The strip over the message, when it is a report with payments that are not among the ERAs. Read off the window's thread; without an answer the window is as it was.</summary>
		private async System.Threading.Tasks.Task ShowErasNotListedAsync(Etrans etrans,string msgText) {
			try {
				bool hasErasNotListed=await System.Threading.Tasks.Task.Run(() => Etranss.HasErasNotListed(etrans,msgText));
				if(hasErasNotListed && !IsDisposed) {
					ShowErasNotListed();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Logger.WriteLine("Whether the report "+etrans.EtransNum+" holds payments could not be read: "+ex.GetType().Name,"FormEtransEdit");
			}
		}

		private void ShowErasNotListed() {
			UI.NoticeStrip.Show(LayoutManager,textMessageText,"labelErasNotListed",Lan.g(this,"This file holds insurance payments (ERAs) that were not listed."));
		}

		private void butPrint_Click(object sender,EventArgs e) {
			_linesPrinted=0;
			PrintedItem printedItem=PrintedItem.OfRecord(PrintedKind.EtransMessage,EtransCur.EtransNum,EtransCur.PatNum,EtransCur.DateTimeTrans);
			if(_noteStored!=null) {//READS-RD6: read for the print, which the OpenPMS API enters in the Audit Trail
				long etransNum=EtransCur.EtransNum;
				_textPrint=MessageShown.ReadForPrint(() => OpenPmsDentalBusiness.Api.ClaimsArea.EtransEditReads.ReadForPrint(etransNum).Etrans.MessageText);
				if(_textPrint==null) {
					return;
				}
				printedItem=null;
			}
			bool isPrinted;
			try {
				isPrinted=PrinterL.TryPrintOrDebugRpPreview(pd2_PrintPage,printedItem,margins:new Margins(75,75,50,100));
			}
			finally {
				_textPrint=null;
			}
			if(!isPrinted){
				return;
			}
			EtransCur.Note=Lan.g(this,"Printed")+textNote.Text;
			if(!SaveNoteRouted(EtransCur,null,out bool isSavedByApi)) {
				Etranss.Update(EtransCur);
			}
			else if(!isSavedByApi) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void pd2_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangleBounds=e.MarginBounds;
			Graphics g=e.Graphics;
			string text;
			float yPos=rectangleBounds.Top;
			SolidBrush solidBrush=new SolidBrush(Color.Black);
			using Font font=new Font(FontFamily.GenericMonospace,9);
			float heightTxt;
			RectangleF rectangleF;
			string[] arrayLines=GetLinesPrint();
			while(yPos<rectangleBounds.Bottom && _linesPrinted<arrayLines.Length){
				text=arrayLines[_linesPrinted];
				heightTxt=g.MeasureString(text,font,rectangleBounds.Width).Height;
				rectangleF=new RectangleF(rectangleBounds.X,yPos,rectangleBounds.Width,heightTxt);
				g.DrawString(text,font,solidBrush,rectangleF);
				yPos+=rectangleF.Height;
				_linesPrinted++;
				if(arrayLines[_linesPrinted-1].EndsWith("\f")) {//Page break.
					break;
				}
			}
			if(_linesPrinted<arrayLines.Length) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
			g.Dispose();
		}

		///<summary>only visible if Canadian</summary>
		private void butPrintAck_Click(object sender,EventArgs e) {
			try {
				new FormCCDPrint(_etransAck,_msgTextAck,isPAutoPrint:false);//Show the form on screen and make the user print manually if they desire to print.
			}
			catch(Exception ex) {
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(Lan.g(this,"Failed to preview acknowledgment.")+"\r\n"+ex.Message);
				msgBoxCopyPaste.ShowDialog();
			}
		}

		//private void butDelete_Click(object sender,EventArgs e) {
			//if(!MsgBox.Show(this,true,"Permanently delete the data for this transaction?  This does not alter actual claims.")){
			//	return;
			//}
			//Etranss.Delete(
		//}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			//EtransCur.AckCode=textAckCode.Text;
			EtransCur.Note=textNote.Text;
			if(_etransAck!=null){
				_etransAck.Note=textAckNote.Text;
			}
			if(SaveNoteRouted(EtransCur,_etransAck,out bool isSavedByApi)) {
				if(isSavedByApi) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			Etranss.Update(EtransCur);
			if(_etransAck!=null){
				Etranss.Update(_etransAck);
			}
			DialogResult=DialogResult.OK;
		}

	}
}