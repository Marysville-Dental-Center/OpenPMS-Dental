// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4) and READS-RD6 (docs/port-notes/READS-RD6.md, section 19): an image picker read through the OpenPMS API: the list for what the image is chosen for
// (getImagesToChoose), which needs no right to the Images module, and each picture when it is chosen. Both are read in the background. Used by the two windows that show the list beside a picture.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;
using Patient=OpenPmsDentalBusiness.Patient;
using PictureBox=System.Windows.Forms.PictureBox;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	///<summary>Of one window. On its thread.</summary>
	internal sealed class ImagePickerReads:IDisposable {
		private readonly Form _form;
		private readonly ImageSelector _imageSelector;
		private readonly Control _controlSelector;
		private readonly PictureBox _pictureBox;
		private readonly Patient _patient;
		private readonly ImageAccess _imageAccess;
		private readonly Action _actionExpand;
		private readonly Func<EnumImageNodeType,long,Bitmap?> _funcReadBitmap;
		private readonly ScreenLoadNotice _screenLoadNotice;
		///<summary>The notice is about the list, so it covers the picture too.</summary>
		private bool _isNoticeOfList;
		///<summary>Counts what was asked for: an answer to an earlier question is not shown.</summary>
		private int _countAsked;
		public ScreenNoticePanel NoticePanel { get; }
		///<summary>The list that is shown (ImagesTable). Null until the first answer.</summary>
		public DataTable? Table { get; private set; }

		///<summary>controlSelector: what the list is in. actionExpand: opens the folders of a new list. funcReadBitmap: on a background thread, with the access; null when there is no picture to show.</summary>
		public ImagePickerReads(Form form,LayoutManagerForms layoutManager,ImageSelector imageSelector,Control controlSelector,PictureBox pictureBox,Patient patient,ImageAccess imageAccess,Action actionExpand,
			Func<EnumImageNodeType,long,Bitmap?> funcReadBitmap)
		{
			_form=form;
			_imageSelector=imageSelector;
			_controlSelector=controlSelector;
			_pictureBox=pictureBox;
			_patient=patient;
			_imageAccess=imageAccess;
			_actionExpand=actionExpand;
			_funcReadBitmap=funcReadBitmap;
			_imageSelector.Access=imageAccess;
			NoticePanel=new ScreenNoticePanel(layoutManager,_ => GetNoticeBounds());
			layoutManager.Add(NoticePanel,form);
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => form.BeginInvoke(x),(kind,text) => NoticePanel.SetNotice(kind,text),Lan.g(form,"Loading..."));
			form.Disposed+=(sender,e) => Dispose();
			form.Resize+=(sender,e) => NoticePanel.Place();
		}

		public void Dispose() {
			_screenLoadNotice.Dispose();
		}

		///<summary>For the window's events: FillTree and FillImage go on behind them.</summary>
		public async void Run(Func<Task> func) {
			try {
				await func();
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(_form,"The images cannot be shown now."),ex);
			}
		}

		private Rectangle GetNoticeBounds() {
			return _isNoticeOfList ? Rectangle.Union(_controlSelector.Bounds,_pictureBox.Bounds) : _pictureBox.Bounds;
		}

		private void TellNotice(ScreenLoadState screenLoadState,bool isOfList,string text="") {
			_isNoticeOfList=isOfList;
			_screenLoadNotice.Tell(screenLoadState,text);
			NoticePanel.Place();//the notice before was about the other half
		}

		///<summary>key: what is chosen in the new list, 0 for nothing. isAfterNoPicture: its picture could not be had, so it is not asked for again; when the list has lost it, somebody deleted it.</summary>
		public async Task FillTree(EnumImageNodeType nodeType=EnumImageNodeType.None,long key=0,bool isAfterNoPicture=false) {
			int countAsked=++_countAsked;
			TellNotice(ScreenLoadState.Loading,isOfList:true);
			(DataTable? table,string textFailed)=await ImageSaveL.TryReadAsync(() => ImagesToChooseReads.GetTable(_imageAccess));
			if(_form.IsDisposed || countAsked!=_countAsked) {
				return;
			}
			if(table==null) {
				TellNotice(ScreenLoadState.Failed,isOfList:true,Lan.g(_form,"The images cannot be shown now.")+"\r\n"+textFailed+"\r\n\r\n"+Lan.g(_form,"Close this window and try again in a moment."));
				return;
			}
			Table=table;
			_imageSelector.SetCategories(Defs.GetDefsForCategory(DefCat.ImageCats,true));
			_imageSelector.SetData(_patient,table,keepSelection:false,"");
			_actionExpand();
			TellNotice(ScreenLoadState.Shown,isOfList:true);
			if(key==0) {
				return;
			}
			_imageSelector.SetSelected(nodeType,key);
			if(!isAfterNoPicture) {
				await FillImage();
				return;
			}
			if(_imageSelector.GetSelectedType()!=nodeType || _imageSelector.GetSelectedKey()!=key) {
				MsgBox.Show(_form,nodeType==EnumImageNodeType.Mount ? "Mount was previously deleted." : "Document was previously deleted.");
			}
		}

		///<summary>The picture of what is chosen in the list.</summary>
		public async Task FillImage() {
			EnumImageNodeType nodeType=_imageSelector.GetSelectedType();
			long key=_imageSelector.GetSelectedKey();
			if(nodeType!=EnumImageNodeType.Document && nodeType!=EnumImageNodeType.Mount) {
				return;
			}
			int countAsked=++_countAsked;
			TellNotice(ScreenLoadState.Loading,isOfList:false);
			(Bitmap? bitmap,string textFailed)=await ImageSaveL.TryReadAsync(() => ReadBitmap(nodeType,key));
			if(_form.IsDisposed || countAsked!=_countAsked) {
				bitmap?.Dispose();
				return;
			}
			_pictureBox.Image?.Dispose();
			_pictureBox.Image=bitmap;
			if(textFailed!="") {
				TellNotice(ScreenLoadState.Failed,isOfList:false,Lan.g(_form,"This image cannot be shown now.")+"\r\n"+textFailed+"\r\n\r\n"+Lan.g(_form,"Click it again to try again."));
				return;
			}
			TellNotice(ScreenLoadState.Shown,isOfList:false);
			if(bitmap==null) {//its file cannot be shown, or another computer deleted it: then the list no longer has it
				await FillTree(nodeType,key,isAfterNoPicture:true);
			}
		}

		///<summary>On a background thread.</summary>
		private Bitmap? ReadBitmap(EnumImageNodeType nodeType,long key) {
			using IDisposable access=ImageAccess.Use(_imageAccess);
			return _funcReadBitmap(nodeType,key);
		}
	}
}
