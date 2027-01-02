// The window Share with Patient (docs/specs/share-images.md, section 6): each image as the patient will get it, words for it, who will see it, and one button with their name.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.ImageShares {
	///<summary>Controls are made in code (no designer file). DialogResult is OK once it is shared.</summary>
	public sealed class FormShareWithPatient:FormODBase {
		private const int WIDTH=560;
		private const int HEIGHT_ITEM=156;
		private readonly SharePatientModel _sharePatientModel;
		private readonly IImageSharing _imageSharing;
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private readonly List<ItemControls> _listItemControls=new List<ItemControls>();
		private UI.CheckBox checkTell=null!;
		private UI.Button butShare=null!;
		private UI.Button butCancel=null!;
		private Label labelStatus=null!;

		private sealed class ItemControls {
			public SharePatientModel.Item Item=null!;
			public PictureBox PictureBox=null!;
			public Label LabelNote=null!;
			public TextBox TextCaption=null!;
			public UI.Button ButStop=null!;
		}

		public SharesSaved? SharesSaved { get; private set; }

		public FormShareWithPatient(SharePatientModel sharePatientModel,IImageSharing imageSharing) {
			_sharePatientModel=sharePatientModel;
			_imageSharing=imageSharing;
			BuildControls();
			InitializeLayoutManager();
			Lan.F(this);
			butShare.Text=ShareTexts.GetShareButton(sharePatientModel.Patient,sharePatientModel.Readers,sharePatientModel.Items.Count);
			FillButtons();
			Shown+=(sender,e) => LoadPictures();
		}

		#region Pictures
		///<summary>One after the other, those that are not there. Also after an image was changed elsewhere.</summary>
		public async void LoadPictures() {
			foreach(ItemControls itemControls in _listItemControls) {
				if(itemControls.Item.SourceVersion!="") {
					continue;
				}
				itemControls.LabelNote.Text=Lan.g(this,"Loading the picture...");
				try {
					(Image image,string sourceVersion)=await _imageSharing.GetForPatientAsync(itemControls.Item.ImageToShare,_cancellationTokenSource.Token);
					if(IsDisposed || Disposing || _cancellationTokenSource.IsCancellationRequested) {
						image.Dispose();
						return;
					}
					Image imageOld=itemControls.PictureBox.Image;
					itemControls.PictureBox.Image=image;
					imageOld?.Dispose();
					_sharePatientModel.TakePicture(itemControls.Item,sourceVersion);
					itemControls.LabelNote.Text=GetNote(itemControls.Item);
				}
				catch(OperationCanceledException) {
					return;//the window was closed
				}
				catch(Exception ex) {
					ShareLog.Write("The picture of an image to share was not shown",ex,Math.Max(itemControls.Item.ImageToShare.DocNum,itemControls.Item.ImageToShare.MountNum));
					if(IsDisposed || Disposing) {
						return;
					}
					_sharePatientModel.TakeRefusal(itemControls.Item,ex.Message);
					itemControls.LabelNote.Text=ex.Message;
				}
				FillButtons();
			}
		}

		private static string GetNote(SharePatientModel.Item item) {
			return item.Shared==null ? "" : ShareTexts.GetSince(item.Shared);
		}

		private async void StopSharing(ItemControls itemControls) {
			try {
				System.Threading.Tasks.Task<bool> taskStop=_sharePatientModel.StopAsync(itemControls.Item,_cancellationTokenSource.Token);
				FillButtons();
				await taskStop;
			}
			catch(OperationCanceledException) {
				return;//the window was closed
			}
			catch(Exception ex) {
				ShareLog.Write("The sharing of an image was not ended",ex,itemControls.Item.Shared?.ShareNum??0);
				if(IsDisposed || Disposing) {
					return;
				}
				MsgBox.Show(ex.Message);
			}
			if(!IsDisposed && !Disposing) {
				itemControls.LabelNote.Text=GetNote(itemControls.Item);
				FillButtons();
			}
		}

		private void FillButtons() {
			foreach(ItemControls itemControls in _listItemControls) {
				itemControls.ButStop.Visible=itemControls.Item.Shared!=null;
				itemControls.ButStop.Enabled=!_sharePatientModel.IsBusy && _sharePatientModel.Rights.CanStop;
			}
			butShare.Enabled=_sharePatientModel.CanShare;
			checkTell.Enabled=!_sharePatientModel.IsBusy;
			if(_sharePatientModel.IsBusy) {
				labelStatus.Text=Lan.g(this,"One moment...");
				return;
			}
			if(!_sharePatientModel.Rights.CanShare) {
				labelStatus.Text=Lan.g(this,"Sharing needs the permission")+" "+EnumPermType.ImageShare.GetDescription()+".";
				return;
			}
			labelStatus.Text=_sharePatientModel.Items.Any(x => x.Refusal!="") ? Lan.g(this,"Not every image can be shared.") : _sharePatientModel.GetDrawingsNote();
		}

		///<summary>The picture as large as the screen has room, in a window of its own.</summary>
		private void ShowLarge(ItemControls itemControls) {
			if(itemControls.PictureBox.Image==null) {
				return;
			}
			using FormSharedPicture formSharedPicture=new FormSharedPicture(itemControls.PictureBox.Image,itemControls.Item.ImageToShare.Description);
			formSharedPicture.ShowDialog(this);
		}
		#endregion

		#region Events
		private async void butShare_Click(object? sender,EventArgs e) {
			_listItemControls.ForEach(x => x.Item.Caption=x.TextCaption.Text);
			try {
				System.Threading.Tasks.Task<SharesSaved?> taskShare=_sharePatientModel.ShareAsync(checkTell.Visible && checkTell.Checked,_cancellationTokenSource.Token);
				FillButtons();
				SharesSaved=await taskShare;
				if(SharesSaved!=null && !IsDisposed && !Disposing) {
					if(_isCloseWanted) {
						Say(ShareTexts.SharedAlready);
					}
					DialogResult=DialogResult.OK;
					Close();
				}
			}
			catch(OperationCanceledException) {
				return;//the window was closed
			}
			catch(SourceChangedException ex) {
				ShareLog.Write("An image to share had changed",ex,_sharePatientModel.Patient.PatNum);
				if(IsDisposed || Disposing) {
					return;
				}
				MsgBox.Show(this,"An image was changed meanwhile, so nothing was shared. Please look at the new picture and share it again.");
				LoadPictures();
			}
			catch(Exception ex) {
				ShareLog.Write("Images were not shared",ex,_sharePatientModel.Patient.PatNum);
				if(IsDisposed || Disposing) {
					return;
				}
				MsgBox.Show(ex.Message);
			}
			_isCloseWanted=false;//it was not shared, and that was said
			FillButtons();
		}

		///<summary>For tests: what is said to the person, in place of a box.</summary>
		public Action<string>? ActionSay { get; set; }

		private void Say(string text) {
			if(ActionSay!=null) {
				ActionSay(text);
				return;
			}
			MsgBox.Show(text);
		}

		///<summary>Somebody pressed Cancel or closed the window while it was on its way.</summary>
		private bool _isCloseWanted;

		protected override void OnFormClosing(FormClosingEventArgs e) {
			if(_sharePatientModel!=null && _sharePatientModel.IsBusy && e.CloseReason!=CloseReason.WindowsShutDown && e.CloseReason!=CloseReason.TaskManagerClosing && e.CloseReason!=CloseReason.ApplicationExitCall) {
				_isCloseWanted=true;//nobody closes it in the belief that nothing was shared: it stays until the answer is here
				DialogResult=DialogResult.None;
				e.Cancel=true;
			}
			base.OnFormClosing(e);
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			if(_sharePatientModel.IsBusy) {
				_isCloseWanted=true;
				return;
			}
			DialogResult=DialogResult.Cancel;
			Close();
		}

		protected override bool ProcessDialogKey(Keys keyData) {
			return ShareKeys.IsEnterBesideAButton(this,keyData) || base.ProcessDialogKey(keyData);
		}

		protected override void Dispose(bool disposing) {
			if(disposing && !IsDisposed && _cancellationTokenSource!=null) {//null: the tests' scan makes windows without their constructor
				_cancellationTokenSource.Cancel();
				_cancellationTokenSource.Dispose();
				foreach(ItemControls itemControls in _listItemControls) {
					Image image=itemControls.PictureBox.Image;
					itemControls.PictureBox.Image=null;
					image?.Dispose();
				}
			}
			base.Dispose(disposing);
		}
		#endregion

		#region Controls
		private void BuildControls() {
			SuspendLayout();
			const int pad=UiGrid.PAD;
			const int inner=WIDTH-2*pad;
			const AnchorStyles wide=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
			int y=pad;
			Label labelPatient=new Label { Name="labelPatient",Text=ShareTexts.GetPatientLine(_sharePatientModel.Patient),Bounds=new Rectangle(pad,y,inner,20),Anchor=wide,UseMnemonic=false,Font=UiTheme.FontTitle };
			Controls.Add(labelPatient);
			y+=24;
			Label labelWho=new Label { Name="labelWho",Text=ShareTexts.GetWhoSees(_sharePatientModel.Patient,_sharePatientModel.Readers),Bounds=new Rectangle(pad,y,inner,34),Anchor=wide,UseMnemonic=false };
			Controls.Add(labelWho);
			y+=34+UiGrid.SIBLING_GAP;
			Panel panelItems=new Panel { Name="panelItems",AutoScroll=true,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			int heightItems=Math.Min(3,_sharePatientModel.Items.Count)*HEIGHT_ITEM;
			panelItems.Bounds=new Rectangle(0,y,WIDTH,heightItems);
			bool isScrolling=_sharePatientModel.Items.Count>3;
			for(int i=0;i<_sharePatientModel.Items.Count;i++) {
				BuildItem(panelItems,_sharePatientModel.Items[i],i,inner-(isScrolling ? UiGrid.SCROLL_BAR : 0));
			}
			Controls.Add(panelItems);
			y+=heightItems+UiGrid.SIBLING_GAP;
			const AnchorStyles low=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
			string textTell=ShareTexts.GetTell(_sharePatientModel.Patient,_sharePatientModel.Readers,out string whyNot);
			checkTell=new UI.CheckBox { Name="checkTell",Text=textTell,Checked=textTell!="",Visible=textTell!="",Bounds=new Rectangle(pad,y,inner,UiGrid.CHECK_HEIGHT),Anchor=low };
			Controls.Add(checkTell);
			Label labelWhyNot=new Label { Name="labelWhyNot",Text=whyNot,Visible=whyNot!="",Bounds=new Rectangle(pad,y,inner,UiGrid.CHECK_HEIGHT),Anchor=low,UseMnemonic=false,ForeColor=UiTheme.TextSecondary };
			Controls.Add(labelWhyNot);
			y+=UiGrid.CHECK_HEIGHT+UiGrid.ROW_GAP;
			labelStatus=new Label { Name="labelStatus",Bounds=new Rectangle(pad,y,inner,34),Anchor=low,UseMnemonic=false,ForeColor=UiTheme.TextSecondary };
			Controls.Add(labelStatus);
			y+=34+UiGrid.ROW_GAP;
			butCancel=new UI.Button { Name="butCancel",Text="Cancel",Bounds=new Rectangle(WIDTH-pad-75,y,75,26),Anchor=AnchorStyles.Bottom|AnchorStyles.Right };
			butCancel.Click+=butCancel_Click;
			butShare=new UI.Button { Name="butShare",Text="Share",Bounds=new Rectangle(butCancel.Left-UiGrid.DIALOG_GAP-280,y,280,26),Anchor=AnchorStyles.Bottom|AnchorStyles.Right,UseMnemonic=false };
			butShare.Click+=butShare_Click;
			Controls.Add(butShare);
			Controls.Add(butCancel);
			AcceptButton=butShare;
			CancelButton=butCancel;
			ClientSize=new Size(WIDTH,y+26+pad);
			Name="FormShareWithPatient";
			Text="Share with Patient";
			StartPosition=FormStartPosition.CenterScreen;
			ResumeLayout(false);
		}

		private void BuildItem(Panel panelItems,SharePatientModel.Item item,int idx,int width) {
			const int widthPicture=188;
			const int heightPicture=HEIGHT_ITEM-UiGrid.SECTION_GAP;
			string number=idx.ToString(System.Globalization.CultureInfo.InvariantCulture);
			int y=idx*HEIGHT_ITEM;
			int x=UiGrid.PAD+widthPicture+UiGrid.SECTION_GAP;
			const AnchorStyles wide=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
			ItemControls itemControls=new ItemControls { Item=item };
			itemControls.PictureBox=new PictureBox { Name="pictureItem"+number,SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(UiGrid.PAD,y,widthPicture,heightPicture),BackColor=UiTheme.SurfaceSubtle,Cursor=Cursors.Hand,
				AccessibleName=item.ImageToShare.Description };
			itemControls.PictureBox.Click+=(sender,e) => ShowLarge(itemControls);
			panelItems.Controls.Add(itemControls.PictureBox);
			int widthText=UiGrid.PAD+width-x;
			panelItems.Controls.Add(new Label { Name="labelItem"+number,Text=item.ImageToShare.Description,Bounds=new Rectangle(x,y,widthText-106,18),Anchor=wide,UseMnemonic=false,AutoEllipsis=true });
			itemControls.ButStop=new UI.Button { Name="butStop"+number,Text="Stop Sharing",Visible=item.Shared!=null,Bounds=new Rectangle(x+widthText-100,y,100,24),Anchor=AnchorStyles.Top|AnchorStyles.Right };
			itemControls.ButStop.Click+=(sender,e) => StopSharing(itemControls);
			panelItems.Controls.Add(itemControls.ButStop);
			itemControls.LabelNote=new Label { Name="labelNote"+number,Bounds=new Rectangle(x,y+25,widthText,30),Anchor=wide,UseMnemonic=false,ForeColor=UiTheme.TextSecondary };
			panelItems.Controls.Add(itemControls.LabelNote);
			panelItems.Controls.Add(new Label { Name="labelWords"+number,Text="Words for the patient (optional)",Bounds=new Rectangle(x,y+54,widthText,18),Anchor=wide });
			itemControls.TextCaption=new TextBox { Name="textCaption"+number,Text=item.Caption,Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true,MaxLength=ShareTexts.CaptionMax,Bounds=new Rectangle(x,y+72,widthText,heightPicture-72),Anchor=wide };
			panelItems.Controls.Add(itemControls.TextCaption);
			_listItemControls.Add(itemControls);
		}
		#endregion
	}

	///<summary>One picture as the patient gets it, as large as the window.</summary>
	internal sealed class FormSharedPicture:FormODBase {
		///<summary>The picture stays its owner's.</summary>
		public FormSharedPicture(Image image,string description) {
			SuspendLayout();
			PictureBox pictureBox=new PictureBox { Name="pictureBox",SizeMode=PictureBoxSizeMode.Zoom,Image=image,Bounds=new Rectangle(0,0,1000,720),
				Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right,AccessibleName=description };
			Controls.Add(pictureBox);
			ClientSize=new Size(1000,720);
			Name="FormSharedPicture";
			StartPosition=FormStartPosition.CenterParent;
			ResumeLayout(false);
			InitializeLayoutManager();
			Lan.F(this);
			Text=description;
		}
	}
}
