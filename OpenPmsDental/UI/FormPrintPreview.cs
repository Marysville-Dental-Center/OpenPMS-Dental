using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI{
	///<summary></summary>
	public partial class FormPrintPreview:FormODBase {
		///<summary>The pictures of the window's toolbar ImageList by index (UI-9b-4, docs/port-notes/UI-9b.md, section 5): the purposes of today's ImageIndex pictures in their order, as icons (ToolBarOD.SetImageListIcons), so a plug-in's button set by ImageIndex still shows the same purpose.</summary>
		public static readonly EnumIcons[] ArrayIconsImageList=new EnumIcons[] { EnumIcons.Print,EnumIcons.ArrowLeft,EnumIcons.ArrowRight };
		private ODprintout _printout;
		///<summary>The printer is being asked (PrinterL.AskForPreview); the document is not to be touched until it answered.</summary>
		private bool _isAskingPrinter;
		///<summary>Print was pressed while the printer was asked: done when it answered.</summary>
		private bool _isPrintPressed;

		///<summary>Uses the following ODprintout fields: Situation, TotalPages, PrintedItem.</summary>
		public FormPrintPreview(ODprintout printout) {
			InitializeComponent();// Required for Windows Form Designer support
			ToolBarMain.SetImageListIcons(ArrayIconsImageList);//UI-9b-4: the list of icons
			InitializeLayoutManager();
			_printout=printout;
			_printout.PrintDoc.EndPrint+=(sender,e)=>SetPageNumText();
		}

		private async void FormPrintPreview_Load(object sender, System.EventArgs e) {
			LayoutToolBar();
			if(_printout.SettingsErrorCode!=PrintoutErrorCode.Success) {
				PrinterL.ShowError(_printout);
				DialogResult=DialogResult.Cancel;
				return;
			}
			//The window shows first: a printer takes a second to answer, one of the network longer
			_isAskingPrinter=true;
			printPreviewControl2.IsWaiting=true;
			PrinterL.PreviewPrinter previewPrinter;
			try {
				previewPrinter=await Task.Run(() => PrinterL.AskForPreview(_printout));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Logger.WriteLine("The printer could not be asked for a preview: "+ex.GetType().Name,"Printing");
				previewPrinter=new PrinterL.PreviewPrinter { Refusal=PrinterL.GetNoPrinterDrawsText("",ex.GetType().Name) };
			}
			if(IsDisposed) {//closed meanwhile
				return;
			}
			if(previewPrinter.Refusal!="") {
				MessageBox.Show(this,previewPrinter.Refusal);
				DialogResult=DialogResult.Cancel;
				return;
			}
			_isAskingPrinter=false;
			try {
				if(previewPrinter.Note!="") {
					Text+=" - "+previewPrinter.Note;
				}
				LoadPrintDocument(_printout.PrintDoc,previewPrinter.SizePaper);
				if(_isPrintPressed) {
					OnPrint_Click();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//nothing leaves an async void
				FriendlyException.Show(Lan.g(this,"The preview can't be shown."),ex);
				DialogResult=DialogResult.Cancel;
			}
		}

		///<summary>sizePaper: that of the document. Asking the document for it asks the printer each time.</summary>
		private void LoadPrintDocument(PrintDocument printdoc,Size sizePaper) {
			//if document fits within window, then don't zoom it bigger; leave it at 100%
			if(sizePaper.Height<printPreviewControl2.ClientSize.Height && sizePaper.Width<printPreviewControl2.ClientSize.Width) {
				printPreviewControl2.Zoom=1;
			}
			//if document ratio is taller than screen ratio, shrink by height.
			else if(sizePaper.Height/sizePaper.Width > printPreviewControl2.ClientSize.Height/printPreviewControl2.ClientSize.Width) {
				printPreviewControl2.Zoom=(double)printPreviewControl2.ClientSize.Height/sizePaper.Height;
			}
			//otherwise, shrink by width
			else{
				printPreviewControl2.Zoom=(double)printPreviewControl2.ClientSize.Width/sizePaper.Width;
			}
			printPreviewControl2.Document=printdoc;
			printPreviewControl2.IsWaiting=false;
		}

		///<summary>Causes the toolbar to be laid out again.</summary>
		public void LayoutToolBar(){
			ToolBarMain.Buttons.Clear();
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Print"),EnumIcons.Print,"","Print"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ToolBarMain.Buttons.Add(new ODToolBarButton("",EnumIcons.ArrowLeft,"Go Back One Page","Back"));
			ODToolBarButton button=new ODToolBarButton("",-1,"","PageNum");
			button.Style=ODToolBarButtonStyle.Label;
			ToolBarMain.Buttons.Add(button);
			ToolBarMain.Buttons.Add(new ODToolBarButton("",EnumIcons.ArrowRight,"Go Forward One Page","Fwd"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Close"),-1,"Close This Window","Close"));
		}

		private delegate void PrintClick();

		private void ToolBarMain_ButtonClick(object sender, OpenPmsDental.UI.ODToolBarButtonClickEventArgs e) {
			//MessageBox.Show(e.Button.Tag.ToString());
			switch(e.Button.Tag.ToString()){
				case "Print":
					//The reason we are using a delegate and BeginInvoke() is because of a Microsoft bug that causes the Print Dialog window to not be in focus			
					//when it comes from a toolbar click.
					//https://social.msdn.microsoft.com/Forums/windows/en-US/681a50b4-4ae3-407a-a747-87fb3eb427fd/first-mouse-click-after-showdialog-hits-the-parent-form?forum=winforms
					PrintClick printClick=OnPrint_Click;
					this.BeginInvoke(printClick);
					break;
				case "Back":
					OnBack_Click();
					break;
				case "Fwd":
					OnFwd_Click();
					break;
				case "Close":
					OnClose_Click();
					break;
			}
		}

		private void OnPrint_Click() {
			if(_isAskingPrinter) {
				_isPrintPressed=true;
				return;
			}
			if(_printout.PrintDoc.OriginAtMargins) {
				//In the sheets framework,we had to set margins to 20 because of a bug in their preview control.
				//We now need to set it back to 0 for the actual printing.
				//Hopefully, this doesn't break anything else.
				_printout.PrintDoc.DefaultPageSettings.Margins=new Margins(0,0,0,0);
			}
			if(!PrinterL.TryPrint(_printout,isPromptForced:true)) {//25.3: the Print Options window lets the user pick printer, copies and pages.
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void OnClose_Click() {
			this.Close();
		}

		private void OnBack_Click(){
			if(_isAskingPrinter || printPreviewControl2.StartPage==0) return;
			printPreviewControl2.StartPage--;
			SetPageNumText();
			ToolBarMain.Invalidate();
		}

		private void OnFwd_Click(){
			//if(printPreviewControl2.StartPage==totalPages-1) return;
			if(_isAskingPrinter) return;
			printPreviewControl2.StartPage++;
			SetPageNumText();
			ToolBarMain.Invalidate();
		}

		///<summary>Sets the toolbar's pagenum text based on the total pages. If 0 total pages, only shows the current pagenum.</summary>
		private void SetPageNumText() {
			if(_printout.TotalPages==0) {
				ToolBarMain.Buttons["PageNum"].Text=(printPreviewControl2.StartPage+1).ToString();
			}
			else {
				ToolBarMain.Buttons["PageNum"].Text=(printPreviewControl2.StartPage+1).ToString()
								+" / "+_printout.TotalPages.ToString();
			}
		}
	
	

		

		

		

		


	}
}
