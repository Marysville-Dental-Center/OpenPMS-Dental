// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4): the image picker read through the OpenPMS API: the list for what the image is chosen for (getImagesToChoose), which needs no right to the Images
// module, and each picture when it is chosen. Both are read in the background.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormImagePickerPatient {
		///<summary>What the image is chosen for. Set it before the window opens; it is used only while images are read through the OpenPMS API.</summary>
		public ImageAccess? Access;
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>The notice is about the list, so it covers the picture too.</summary>
		private bool _isNoticeOfList;
		///<summary>Counts what was asked for: an answer to an earlier question is not shown.</summary>
		private int _countAsked;

		private async void LoadRouted() {
			imageSelector.Access=Access??throw new InvalidOperationException("Set Access: what the image is chosen for.");
			_screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => GetNoticeBounds());
			LayoutManager.Add(_screenNoticePanel,this);
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => BeginInvoke(x),(kind,text) => _screenNoticePanel.SetNotice(kind,text),Lan.g(this,"Loading..."));
			Disposed+=(sender,e) => _screenLoadNotice.Dispose();
			Resize+=(sender,e) => {
				_screenNoticePanel.Place();
			};
			EnumImageNodeType nodeType=MountNumSelected!=0 ? EnumImageNodeType.Mount : EnumImageNodeType.Document;
			await RunRouted(() => FillTreeRouted(nodeType,nodeType==EnumImageNodeType.Mount ? MountNumSelected : DocNumSelected,isAfterNoPicture:false));
		}

		private async void SelectionChangedRouted() {
			await RunRouted(FillImageRouted);
		}

		private async Task RunRouted(Func<Task> func) {
			try {
				await func();
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"The images cannot be shown now."),ex);
			}
		}

		private Rectangle GetNoticeBounds() {
			return _isNoticeOfList ? Rectangle.Union(elementHostImageSelector.Bounds,pictureBox.Bounds) : pictureBox.Bounds;
		}

		private void TellNotice(ScreenLoadState screenLoadState,bool isOfList,string text="") {
			_isNoticeOfList=isOfList;
			_screenLoadNotice!.Tell(screenLoadState,text);
			_screenNoticePanel!.Place();//the notice before was about the other half
		}

		///<summary>key: what is chosen in the new list, 0 for nothing. isAfterNoPicture: its picture could not be had, so it is not asked for again; when the list has lost it, somebody deleted it.</summary>
		private async Task FillTreeRouted(EnumImageNodeType nodeType,long key,bool isAfterNoPicture) {
			int countAsked=++_countAsked;
			TellNotice(ScreenLoadState.Loading,isOfList:true);
			(DataTable? table,string textFailed)=await ImageSaveL.TryReadAsync(() => ImagesToChooseReads.GetTable(Access!));
			if(IsDisposed || countAsked!=_countAsked) {
				return;
			}
			if(table==null) {
				TellNotice(ScreenLoadState.Failed,isOfList:true,Lan.g(this,"The images cannot be shown now.")+"\r\n"+textFailed+"\r\n\r\n"+Lan.g(this,"Close this window and try again in a moment."));
				return;
			}
			imageSelector.SetCategories(Defs.GetDefsForCategory(DefCat.ImageCats,true));
			imageSelector.SetData(PatientCur,table,keepSelection:false,"");
			imageSelector.LoadExpandedPrefs();
			TellNotice(ScreenLoadState.Shown,isOfList:true);
			if(key==0) {
				return;
			}
			imageSelector.SetSelected(nodeType,key);
			if(!isAfterNoPicture) {
				await FillImageRouted();
				return;
			}
			if(imageSelector.GetSelectedType()!=nodeType || imageSelector.GetSelectedKey()!=key) {
				MsgBox.Show(this,nodeType==EnumImageNodeType.Mount ? "Mount was previously deleted." : "Document was previously deleted.");
			}
		}

		private async Task FillImageRouted() {
			EnumImageNodeType nodeType=imageSelector.GetSelectedType();
			long key=imageSelector.GetSelectedKey();
			if(nodeType!=EnumImageNodeType.Document && nodeType!=EnumImageNodeType.Mount) {
				return;
			}
			int countAsked=++_countAsked;
			TellNotice(ScreenLoadState.Loading,isOfList:false);
			(Bitmap? bitmap,string textFailed)=await ImageSaveL.TryReadAsync(() => ReadBitmap(nodeType,key));
			if(IsDisposed || countAsked!=_countAsked) {
				bitmap?.Dispose();
				return;
			}
			pictureBox.Image?.Dispose();
			pictureBox.Image=bitmap;
			if(textFailed!="") {
				TellNotice(ScreenLoadState.Failed,isOfList:false,Lan.g(this,"This image cannot be shown now.")+"\r\n"+textFailed+"\r\n\r\n"+Lan.g(this,"Click it again to try again."));
				return;
			}
			TellNotice(ScreenLoadState.Shown,isOfList:false);
			if(bitmap==null) {//its file cannot be shown, or another computer deleted it: then the list no longer has it
				await FillTreeRouted(nodeType,key,isAfterNoPicture:true);
			}
		}

		///<summary>On a background thread.</summary>
		private Bitmap? ReadBitmap(EnumImageNodeType nodeType,long key) {
			using IDisposable access=ImageAccess.Use(Access);
			return nodeType==EnumImageNodeType.Mount ? ImageFiles.GetBitmapOfMount(key,PatientCur) : ImageFiles.GetBitmapOfDocument(key,PatientCur.PatNum);
		}
	}
}
