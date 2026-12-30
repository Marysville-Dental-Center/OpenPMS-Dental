// FB-2b-2, Group into Mount (docs/specs/fb2-blockouts-and-mounts.md, 5.3): the selected single images go into a new mount made from a mount
// definition or as a simple grid. The window chooses the layout, the order of the images in its slots, the category, description and date,
// and shows a preview; it writes nothing. ControlImages applies the result with MountRegroup.ApplyGroup.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FrmMountGroup:FrmODBase {
		///<summary>After OK: what to write. Null until then.</summary>
		public MountRegroup.GroupRequest? GroupRequestResult;

		private readonly long _patNum;
		private readonly List<Document> _listDocuments;
		private readonly Func<Document,System.Drawing.Bitmap?> _funcThumbnail;
		private readonly Func<Document,System.Drawing.Size> _funcSize;
		private readonly bool _hasDrawings;
		private List<MountDef> _listMountDefs=new List<MountDef>();
		private List<MountItemDef> _listMountItemDefsAll=new List<MountItemDef>();
		///<summary>The images per slot of the chosen layout (null for an empty slot), then those beyond the slots.</summary>
		private List<Document?> _listBySlot=new List<Document?>();
		private readonly Dictionary<long,BitmapSource?> _dictThumbnails=new Dictionary<long,BitmapSource?>();
		private bool _isLoading;

		///<summary>listDocuments: the selected single images, as read now. funcThumbnail: a small picture of each (null when none);
		///funcSize: each image's own size in pixels, not turned. hasDrawings: when any has drawings of its own, which stay on the image.</summary>
		public FrmMountGroup(long patNum,List<Document> listDocuments,Func<Document,System.Drawing.Bitmap?> funcThumbnail,
			Func<Document,System.Drawing.Size> funcSize,bool hasDrawings)
		{
			InitializeComponent();
			_patNum=patNum;
			_listDocuments=listDocuments;
			_funcThumbnail=funcThumbnail;
			_funcSize=funcSize;
			_hasDrawings=hasDrawings;
			Load+=FrmMountGroup_Load;
		}

		private void FrmMountGroup_Load(object sender,EventArgs e) {
			Lang.F(this);
			_isLoading=true;
			_listMountDefs=MountDefs.GetDeepCopy();
			if(!ImageSaveL.TryRead(() => _listMountItemDefsAll=MountItemDefs.GetAll())) {
				_listMountDefs.Clear();//the simple grid needs none
				_listMountItemDefsAll=new List<MountItemDef>();
			}
			listLayouts.Items.Add(Lans.g(this,"Simple grid"));
			for(int i=0;i<_listMountDefs.Count;i++) {
				int countSlots=_listMountItemDefsAll.Count(x => x.MountDefNum==_listMountDefs[i].MountDefNum && x.ItemOrder>0);
				listLayouts.Items.Add(_listMountDefs[i].Description+" ("+countSlots.ToString(CultureInfo.CurrentCulture)+" "+Lans.g(this,"slots")+")");
			}
			listLayouts.SelectedIndex=0;
			listLayouts.SelectionChangeCommitted+=(s,ev) => LayoutChanged();
			textColumns.Text=MountRegroup.GetGridColumnsDefault(_listDocuments.Count).ToString(CultureInfo.CurrentCulture);
			textColumns.TextChanged+=(s,ev) => { if(!_isLoading) { FillOrderAndPreview(); } };
			comboCategory.Items.AddDefs(Defs.GetDefsForCategory(DefCat.ImageCats,true));
			textDate.Value=MountRegroup.GetGroupDate(_listDocuments).Date;
			borderPreview.BorderBrush=UiTheme.GetBrushWpf(EnumUiColor.StrokeStrong);
			_isLoading=false;
			LayoutChanged();
		}

		///<summary>The chosen mount definition, or null for the simple grid.</summary>
		private MountDef? GetMountDef() {
			if(listLayouts.SelectedIndex<=0) {
				return null;
			}
			return _listMountDefs[listLayouts.SelectedIndex-1];
		}

		///<summary>The slots of the chosen layout, in mount coordinates.</summary>
		private List<MountItem> GetSlots(out System.Drawing.Size sizeMount) {
			MountDef? mountDef=GetMountDef();
			if(mountDef==null) {
				List<Document> listDocuments=_listBySlot.Count==_listDocuments.Count && _listBySlot.All(x => x!=null)
					? _listBySlot.Select(x => x!).ToList() : _listDocuments;
				List<System.Drawing.Size> listSizes=listDocuments.Select(x => MountRegroup.GetRotatedSize(_funcSize(x),x.DegreesRotated)).ToList();
				return MountRegroup.PlanGridItems(listSizes,GetColumns(),out sizeMount);
			}
			sizeMount=new System.Drawing.Size(mountDef.Width,mountDef.Height);
			return _listMountItemDefsAll.Where(x => x.MountDefNum==mountDef.MountDefNum && x.ItemOrder>0).OrderBy(x => x.ItemOrder)
				.Select(x => new MountItem { ItemOrder=x.ItemOrder,Xpos=x.Xpos,Ypos=x.Ypos,Width=x.Width,Height=x.Height,ToothNumbers=x.ToothNumbers }).ToList();
		}

		private int GetColumns() {
			if(int.TryParse(textColumns.Text,NumberStyles.Integer,CultureInfo.CurrentCulture,out int columns) && columns>=1) {
				return Math.Min(columns,Math.Max(1,_listDocuments.Count));
			}
			return MountRegroup.GetGridColumnsDefault(_listDocuments.Count);
		}

		private void LayoutChanged() {
			MountDef? mountDef=GetMountDef();
			textColumns.IsEnabled=mountDef==null;
			textDescription.Text=mountDef==null ? Lans.g(this,MountRegroup.GridDescription) : mountDef.Description;
			long defNumLayout=mountDef?.DefaultCat??0;
			if(Defs.GetHidden(DefCat.ImageCats,defNumLayout)) {
				defNumLayout=0;
			}
			long defNumGroup=MountRegroup.GetGroupCategory(_listDocuments,defNumLayout,Defs.GetDefsForCategory(DefCat.ImageCats,true).FirstOrDefault()?.DefNum??0);
			if(Defs.GetHidden(DefCat.ImageCats,defNumGroup)) {//the images' own was hidden since: the new mount goes where a new image would
				defNumGroup=defNumLayout!=0 ? defNumLayout : Defs.GetImageCategoryForNew(0);
			}
			comboCategory.SetSelectedDefNum(defNumGroup);
			_listBySlot=new List<Document?>();
			List<MountItem> listSlots=GetSlots(out _);
			_listBySlot=MountRegroup.GetOrderBySlot(_listDocuments,listSlots,MountRegroup.IsByTeethDefault(_listDocuments,listSlots));
			FillOrderAndPreview();
		}

		private void FillOrderAndPreview() {
			List<MountItem> listSlots=GetSlots(out System.Drawing.Size sizeMount);
			while(_listBySlot.Count<listSlots.Count) {
				_listBySlot.Add(null);
			}
			//Trailing empty entries past the slots are dropped (an image moved down past them).
			while(_listBySlot.Count>listSlots.Count && _listBySlot[_listBySlot.Count-1]==null) {
				_listBySlot.RemoveAt(_listBySlot.Count-1);
			}
			int idxSelected=listOrder.SelectedIndex;
			listOrder.Items.Clear();
			for(int i=0;i<_listBySlot.Count;i++) {
				string where=i<listSlots.Count ? Lans.g(this,"Slot")+" "+listSlots[i].ItemOrder.ToString(CultureInfo.CurrentCulture) : Lans.g(this,"Unmounted");
				Document? document=_listBySlot[i];
				string what=document==null ? Lans.g(this,"(empty)") : GetDocumentText(document);
				listOrder.Items.Add(where+": "+what,document);
			}
			if(idxSelected>-1 && idxSelected<listOrder.Items.Count) {
				listOrder.SelectedIndex=idxSelected;
			}
			List<string> listNotes=new List<string>();
			int countOverflow=_listBySlot.Skip(listSlots.Count).Count(x => x!=null);
			if(countOverflow>0) {
				listNotes.Add(countOverflow.ToString(CultureInfo.CurrentCulture)+" "+Lans.g(this,countOverflow==1 ? "image will go to the mount's unmounted area."
					: "images will go to the mount's unmounted area."));
			}
			if(_hasDrawings) {
				listNotes.Add(Lans.g(this,"Drawings made on a single image stay on that image; they show again when it is taken out of the mount."));
			}
			labelNote.Text=string.Join("\r\n",listNotes);
			DrawPreview(listSlots,sizeMount);
		}

		private string GetDocumentText(Document document) {
			string text=document.Description;
			if(string.IsNullOrWhiteSpace(text)) {
				text=document.FileName;
			}
			text+=", "+document.DateCreated.ToShortDateString();
			if(!string.IsNullOrWhiteSpace(document.ToothNumbers)) {
				text+=", #"+document.ToothNumbers;
			}
			return text;
		}

		///<summary>The mount scaled into the preview, each slot's outline and its image's picture.</summary>
		private void DrawPreview(List<MountItem> listSlots,System.Drawing.Size sizeMount) {
			canvasPreview.Children.Clear();
			double widthCanvas=borderPreview.Width-2;
			double heightCanvas=borderPreview.Height-2;
			if(sizeMount.Width<=0 || sizeMount.Height<=0) {
				return;
			}
			double scale=Math.Min(widthCanvas/sizeMount.Width,heightCanvas/sizeMount.Height);
			double left=(widthCanvas-sizeMount.Width*scale)/2;
			double top=(heightCanvas-sizeMount.Height*scale)/2;
			Rectangle rectangleMount=new Rectangle { Width=sizeMount.Width*scale,Height=sizeMount.Height*scale,
				Fill=UiTheme.GetBrushWpf(EnumUiColor.SurfaceSubtle) };
			Canvas.SetLeft(rectangleMount,left);
			Canvas.SetTop(rectangleMount,top);
			canvasPreview.Children.Add(rectangleMount);
			for(int i=0;i<listSlots.Count;i++) {
				double x=left+listSlots[i].Xpos*scale;
				double y=top+listSlots[i].Ypos*scale;
				double w=listSlots[i].Width*scale;
				double h=listSlots[i].Height*scale;
				Document? document=i<_listBySlot.Count ? _listBySlot[i] : null;
				BitmapSource? bitmapSource=document==null ? null : GetThumbnail(document);
				if(bitmapSource!=null) {
					Image image=new Image { Source=bitmapSource,Width=w,Height=h,Stretch=Stretch.Uniform };
					Canvas.SetLeft(image,x);
					Canvas.SetTop(image,y);
					canvasPreview.Children.Add(image);
				}
				Rectangle rectangleSlot=new Rectangle { Width=Math.Max(1,w),Height=Math.Max(1,h),Stroke=UiTheme.GetBrushWpf(EnumUiColor.StrokeStrong),
					StrokeThickness=1 };
				Canvas.SetLeft(rectangleSlot,x);
				Canvas.SetTop(rectangleSlot,y);
				canvasPreview.Children.Add(rectangleSlot);
				TextBlock textBlock=new TextBlock { Text=listSlots[i].ItemOrder.ToString(CultureInfo.CurrentCulture),
					Foreground=UiTheme.GetBrushWpf(EnumUiColor.TextSecondary),FontSize=10 };
				Canvas.SetLeft(textBlock,x+2);
				Canvas.SetTop(textBlock,y+1);
				canvasPreview.Children.Add(textBlock);
			}
		}

		private BitmapSource? GetThumbnail(Document document) {
			if(_dictThumbnails.TryGetValue(document.DocNum,out BitmapSource? bitmapSource)) {
				return bitmapSource;
			}
			bitmapSource=null;
			try {
				using System.Drawing.Bitmap? bitmap=_funcThumbnail(document);
				if(bitmap!=null) {
					bitmapSource=OpenPmsDental.Drawing.Graphics.ConvertBitmapToWpf(bitmap);
				}
			}
			catch(Exception ex) when(ex is System.IO.IOException || ex is ArgumentException || ex is InvalidOperationException) {
				Logger.WriteLine("FB-2b-2 Group into Mount: no preview picture for DocNum "+document.DocNum+": "+ex.GetType().Name,"MountGroup");//the slot shows its outline only
			}
			_dictThumbnails[document.DocNum]=bitmapSource;
			return bitmapSource;
		}

		private void Move(int delta) {
			int idx=listOrder.SelectedIndex;
			int idxNew=idx+delta;
			if(idx<0 || idxNew<0) {
				return;
			}
			while(idxNew>=_listBySlot.Count) {
				_listBySlot.Add(null);//down past the last entry: an empty slot or the unmounted area
			}
			Document? document=_listBySlot[idx];
			_listBySlot[idx]=_listBySlot[idxNew];
			_listBySlot[idxNew]=document;
			listOrder.SelectedIndex=-1;
			FillOrderAndPreview();
			if(idxNew<listOrder.Items.Count) {
				listOrder.SelectedIndex=idxNew;
			}
		}

		private void butUp_Click(object sender,EventArgs e) {
			Move(-1);
		}

		private void butDown_Click(object sender,EventArgs e) {
			Move(1);
		}

		private void butByTeeth_Click(object sender,EventArgs e) {
			_listBySlot=MountRegroup.GetOrderBySlot(_listDocuments,GetSlots(out _),isByTeeth:true);
			FillOrderAndPreview();
		}

		private void butByDate_Click(object sender,EventArgs e) {
			_listBySlot=MountRegroup.GetOrderBySlot(_listDocuments,GetSlots(out _),isByTeeth:false);
			FillOrderAndPreview();
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(!textDate.IsValid()) {
				MsgBox.Show(this,"Please fix the date first.");
				return;
			}
			long defNum=comboCategory.GetSelectedDefNum();
			if(defNum==0) {
				MsgBox.Show(this,"Please select a category.");
				return;
			}
			List<MountItem> listSlots=GetSlots(out _);
			MountRegroup.GroupRequest groupRequest=new MountRegroup.GroupRequest();
			groupRequest.PatNum=_patNum;
			groupRequest.MountDef=GetMountDef();
			groupRequest.GridColumns=GetColumns();
			groupRequest.DocCategory=defNum;
			groupRequest.Description=textDescription.Text.Trim();
			DateTime dateChosen=textDate.Value;
			DateTime dateImages=MountRegroup.GetGroupDate(_listDocuments);
			groupRequest.DateCreated=dateChosen.Date==dateImages.Date ? dateImages : dateChosen.Date;
			groupRequest.ListDocumentsBySlot=_listBySlot.Take(listSlots.Count).ToList();
			groupRequest.ListDocumentsOverflow=_listBySlot.Skip(listSlots.Count).Where(x => x!=null).Select(x => x!).ToList();
			groupRequest.FuncSizeBitmap=x => _funcSize(x);
			GroupRequestResult=groupRequest;
			IsDialogOK=true;
		}

		private void butCancel_Click(object sender,EventArgs e) {
			IsDialogCancel=true;
		}
	}
}
