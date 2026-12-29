using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using CodeBase;

namespace OpenPmsDental{
	/// <summary>Only used for medication reconcile to pick the scanned image of the list of medications that the patient brought in.</summary>
	public partial class FormImageSelect : FormODBase{
		///<summary>Don't show pdfs.</summary>
		public bool OnlyShowImages;
		public long PatNum;
		private List<Document> _listDocuments;
		///<summary>If DialogResult==OK, then this will contain the new DocNum of the image we want.</summary>
		public long SelectedDocNum;

		///<summary></summary>
		public FormImageSelect()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormImageSelect_Load(object sender,EventArgs e) {
			if(ImageFiles.IsOn){
				FillGridRouted();
				return;
			}
			FillGrid(Documents.GetAllWithPat(PatNum).ToList());
		}

		///<summary>READS-IMAGES: the list comes with the answer; until then there is nothing to choose.</summary>
		private async void FillGridRouted(){
			ScreenNoticePanel screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => gridMain.Bounds);
			LayoutManager.Add(screenNoticePanel,this);
			screenNoticePanel.Anchor=gridMain.Anchor;
			using ScreenLoadNotice screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => BeginInvoke(x),(kind,text) => screenNoticePanel.SetNotice(kind,text),Lan.g(this,"Loading..."));
			screenLoadNotice.Tell(ScreenLoadState.Loading);
			long patNum=PatNum;
			(List<Document> listDocuments,string textFailed)=await ImageSaveL.TryReadAsync(() => ImagesToChooseReads.GetForMedications(patNum).Select(x => new Document {
				DocNum=x.DocNum??0,
				PatNum=patNum,
				DateCreated=x.DateCreated==null ? DateTime.MinValue : PracticeClock.FromApi(x.DateCreated.Value),
				DocCategory=x.DocCategory??0,
				Description=x.Description,
				FileName=x.FileName??"",
			}).ToList());
			if(IsDisposed){
				return;
			}
			if(listDocuments==null){
				screenLoadNotice.Tell(ScreenLoadState.Failed,Lan.g(this,"The images cannot be shown now.")+"\r\n"+textFailed+"\r\n\r\n"+Lan.g(this,"Close this window and try again in a moment."));
				return;
			}
			screenLoadNotice.Tell(ScreenLoadState.Shown);
			FillGrid(listDocuments);
		}

		private void FillGrid(List<Document> listDocumentsAll){
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g(this,"Date"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Category"),120);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Description"),300);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			_listDocuments=listDocumentsAll;
			if(OnlyShowImages){
				List<Document> listDocuments=new List<Document>();
				for(int i=0;i<_listDocuments.Count;i++) {
					if(ImageStore.HasImageExtension(_listDocuments[i].FileName)) {
						listDocuments.Add(_listDocuments[i]);
					}
				}
				_listDocuments=listDocuments;
			}
			for(int i=0;i<_listDocuments.Count;i++){
				row=new GridRow();
				row.Cells.Add(_listDocuments[i].DateCreated.ToString());
				row.Cells.Add(Defs.GetName(DefCat.ImageCats,_listDocuments[i].DocCategory));
			  row.Cells.Add(_listDocuments[i].Description);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			SelectedDocNum=_listDocuments[e.Row].DocNum;
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1){
				MsgBox.Show(this,"Please select an image first.");
				return;
			}
			SelectedDocNum=_listDocuments[gridMain.GetSelectedIndex()].DocNum;
			DialogResult=DialogResult.OK;
		}

	}
}