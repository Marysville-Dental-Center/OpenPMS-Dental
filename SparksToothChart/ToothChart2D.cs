using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Data;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;

namespace SparksToothChart {
	public partial class ToothChart2D:UserControl {
		///<summary>This is a reference to the TcData object that's at the wrapper level.</summary>
		public ToothChartData TcData;
		///<summary>SCRIBE-2b: the chart with what was dictated and waits, mixed half and half with the chart on screen; null for none. Never in GetBitmap.</summary>
		public ToothChartData TcDataPending;
		private bool _isForImage;
		///<summary>Of the picture being made, 0 for the screen's.</summary>
		private float _dpiImage;
		private bool MouseIsDown;
		///<summary>Mouse move causes this variable to be updated with the current tooth that the mouse is hovering over.</summary>
		private string hotTooth;
		///<summary>The previous hotTooth.  If this is different than hotTooth, then mouse has just now moved to a new tooth.  Can be 0 to represent no previous.</summary>
		private string hotToothOld;
		///<summary></summary>
		[Category("Action"),Description("Occurs when the mouse goes up ending a drawing segment.")]
		public event ToothChartDrawEventHandler SegmentDrawn=null;
		///<summary></summary>
		[Category("Action"),Description("Occurs when the mouse goes up committing tooth selection.")]
		public event ToothChartSelectionEventHandler ToothSelectionsChanged=null;
		///<summary>GDI+ handle to this control. Used for line drawing and font measurement.</summary>
		private Graphics g=null;
		private List<string> _listSelectedTeethOld=new List<string>();

		public ToothChart2D() {
			InitializeComponent();
			PinFont();
		}

		///<summary>UI-2a-1 (docs/specs/ui-refresh-plan.md, section 5.2): the chart draws tooth numbers and "W" with this control's Font, which it took from the default font, so it pins today's family: Microsoft Sans Serif. In a wrapper it takes the wrapper's size and style (the wrapper pins Microsoft Sans Serif 8.25 too, and LayoutManager scales that by the program's zoom, as the inherited font was scaled before); on its own (an image drawn without a wrapper) 8.25 pt. Today this is the font it inherited, so nothing changes; from UI-2b on the default font's change cannot reach the chart.</summary>
		private void PinFont() {
			Font fontParent=Parent?.Font;
			float size=fontParent==null ? 8.25f : fontParent.SizeInPoints;
			FontStyle fontStyle=fontParent==null ? FontStyle.Regular : fontParent.Style;
			Font font=Font;
			if(font.Name=="Microsoft Sans Serif" && font.SizeInPoints==size && font.Style==fontStyle && font.Unit==GraphicsUnit.Point) {
				return;
			}
			Font=new Font("Microsoft Sans Serif",size,fontStyle,GraphicsUnit.Point);
		}

		protected override void OnParentChanged(EventArgs e) {
			base.OnParentChanged(e);
			PinFont();
		}

		protected override void OnParentFontChanged(EventArgs e) {
			base.OnParentFontChanged(e);
			PinFont();
		}

		public void InitializeGraphics() {
			g=this.CreateGraphics();
		}

		protected override void OnPaint(PaintEventArgs e) {
			base.OnPaint(e);
			if(DesignMode) {
				e.Graphics.DrawImage(pictBox.Image,new Rectangle(0,0,this.Width,this.Height));
				return;
			}
			using(Bitmap bitmap=DrawData()) {
				e.Graphics.DrawImage(bitmap,0,0,bitmap.Width,bitmap.Height);//pixel for pixel, whatever resolution the bitmap says (SCALED-SCREEN)
			}
			if(TcDataPending==null || _isForImage) {
				return;
			}
			ToothChartData toothChartData=TcData;
			TcData=TcDataPending;
			try {
				using(Bitmap bitmapPending=DrawData())
				using(System.Drawing.Imaging.ImageAttributes imageAttributes=new System.Drawing.Imaging.ImageAttributes()) {
					imageAttributes.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33=0.5f });
					e.Graphics.DrawImage(bitmapPending,new Rectangle(0,0,Width,Height),0,0,Width,Height,GraphicsUnit.Pixel,imageAttributes);
				}
			}
			finally {
				TcData=toothChartData;
			}
		}

		///<summary>As Font.Height, which is that on the screen, at the resolution of g.</summary>
		private float GetFontHeight(Graphics g) {
			return (float)Math.Ceiling(Font.GetHeight(g));
		}

		///<summary>TcData on a new bitmap.</summary>
		private Bitmap DrawData() {
			//our strategy here will be to draw on a new bitmap.
			Bitmap bitmap=new Bitmap(Width,Height);
			if(_isForImage && _dpiImage>0) {
				bitmap.SetResolution(_dpiImage,_dpiImage);
			}
			Graphics g=Graphics.FromImage(bitmap);
			g.Clear(TcData.ColorBackground);
			//draw a copy of the tooth chart background
			g.DrawImage(pictBox.Image,TcData.RectTarget);
			g.SmoothingMode=SmoothingMode.HighQuality;
			g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
			for(int t=0;t<TcData.ListToothGraphics.Count;t++) {//loop through each tooth
				if(TcData.ListToothGraphics[t].ToothID=="implant") {//this is not an actual tooth.
					continue;
				}
				DrawFacialView(TcData.ListToothGraphics[t],g);
				DrawOcclusalView(TcData.ListToothGraphics[t],g);
			}
			DrawWatches(g);
			DrawPaintTexts(g);
			DrawNumbers(g);
			DrawDrawingSegments(g);
			DrawFreeTexts(g);
			g.Dispose();
			return bitmap;
		}

		protected override void OnPaintBackground(PaintEventArgs e) {
			//base.OnPaintBackground(e);//don't draw background
		}

		///<summary></summary>
		private void DrawFacialView(ToothGraphic toothGraphic,Graphics g) {
			/*
			if(toothGraphic.Visible
				|| (toothGraphic.IsCrown && toothGraphic.IsImplant)
				|| toothGraphic.IsPontic) {
				//DrawTooth(toothGraphic,g);
			}
			float w=0;
			if(!Tooth.IsPrimary(toothGraphic.ToothID)) {
				w=ToothGraphic.GetWidth(toothGraphic.ToothID)/TcData.ScaleMmToPix;
					// /TcData.WidthProjection*(float)Width;
			}
			if(!Tooth.IsPrimary(toothGraphic.ToothID) && (!toothGraphic.Visible || toothGraphic.IsPontic)) {
				if(ToothGraphic.IsMaxillary(toothGraphic.ToothID)) {
					//g.FillRectangle(new SolidBrush(colorBackSimple),x-w/2f,0,w,Height/2f-20);
				}
				else {
					//g.FillRectangle(new SolidBrush(colorBackSimple),x-w/2f,Height/2f+20,w,Height/2f-20);
				}
			}*/
			if(toothGraphic.DrawBigX) {
				float x=TcData.GetTransXpix(toothGraphic.ToothID);
				float y=TcData.GetTransYfacialPix(toothGraphic.ToothID);
				float halfw=6f*TcData.PixelScaleRatio;
				float halfh=29f*TcData.PixelScaleRatio;//58;
				//float offsety=73;
				//toothGraphic.colorX
				//if(ToothGraphic.IsMaxillary(toothGraphic.ToothID)) {
					//g.DrawLine(new Pen(toothGraphic.colorX),x-halfxwidth,Height/2f-offsetofx-xheight,x+halfxwidth,Height/2f-offsetofx);
					//g.DrawLine(new Pen(toothGraphic.colorX),x+halfxwidth,Height/2f-offsetofx-xheight,x-halfxwidth,Height/2f-offsetofx);
					g.DrawLine(new Pen(toothGraphic.colorX,2f*TcData.PixelScaleRatio),x-halfw,y-halfh,x+halfw,y+halfh);
					g.DrawLine(new Pen(toothGraphic.colorX,2f*TcData.PixelScaleRatio),x+halfw,y-halfh,x-halfw,y+halfh);
				//}
				//else {//Mandible
					//g.DrawLine(new Pen(toothGraphic.colorX),x-halfxwidth,Height/2f+offsetofx+xheight,x+halfxwidth,Height/2f+offsetofx);
					//g.DrawLine(new Pen(toothGraphic.colorX),x+halfxwidth,Height/2f+offsetofx+xheight,x-halfxwidth,Height/2f+offsetofx);
				//	g.DrawLine(new Pen(toothGraphic.colorX),x-halfw,y+halfh,x+halfw,y);
				//	g.DrawLine(new Pen(toothGraphic.colorX),x+halfw,y+halfh,x-halfw,y);
				//}
			}
			//if(toothGraphic.Visible && toothGraphic.IsRCT) {//draw RCT
				//x=,y= etc
				//toothGraphic.colorRCT
				//?
			//}
			//if(toothGraphic.Visible && toothGraphic.IsBU) {//BU or Post
				//?
			//}
			//if(toothGraphic.IsImplant) {
				//?
			//}
		}

		private void DrawOcclusalView(ToothGraphic toothGraphic,Graphics g) {
			//now the occlusal surface. Absolute pixels instead of mm relative to center.
			float x,y;
			x=TcData.GetTransXpix(toothGraphic.ToothID);
			y=TcData.GetTransYocclusalPix(toothGraphic.ToothID);
			if(toothGraphic.Visible//might not be visible if an implant
				|| (toothGraphic.IsCrown && toothGraphic.IsImplant)//a crown on an implant will paint
			//pontics won't paint, because tooth is invisible
				//but, unlike the regular toothchart, we do want pontics to paint here
				|| toothGraphic.IsPontic) {
				DrawToothOcclusal(toothGraphic,g);
			}
			if(toothGraphic.Visible && 
				toothGraphic.IsSealant) {//draw sealant
				//?
			}
		}

		///<summary></summary>
		private void DrawToothOcclusal(ToothGraphic toothGraphic,Graphics g) {
			ToothGroup group;
			float x,y;
			Pen outline=new Pen(Color.Gray);
			for(int i=0;i<toothGraphic.Groups.Count;i++) {
				group=(ToothGroup)toothGraphic.Groups[i];
				if(!group.Visible) {
					continue;
				}
				x=TcData.GetTransXpix(toothGraphic.ToothID);
				y=TcData.GetTransYocclusalPix(toothGraphic.ToothID);
				float sqB=4 * TcData.PixelScaleRatio;//half the size of the central square. B for Big.
				float cirB=9.5f * TcData.PixelScaleRatio;//radius of outer circle
				float sqS=3 * TcData.PixelScaleRatio;//S for small
				float cirS=8f * TcData.PixelScaleRatio;
				GraphicsPath path;
				SolidBrush brush=new SolidBrush(group.PaintColor);
				string dir;
				switch(group.GroupType) {
					case ToothGroupType.O:
						g.FillRectangle(brush,x-sqB,y-sqB,2f*sqB,2f*sqB);
						g.DrawRectangle(outline,x-sqB,y-sqB,2f*sqB,2f*sqB);
						break;
					case ToothGroupType.I:
						g.FillRectangle(brush,x-sqS,y-sqS,2f*sqS,2f*sqS);
						g.DrawRectangle(outline,x-sqS,y-sqS,2f*sqS,2f*sqS);
						break;
					case ToothGroupType.B:
						if(ToothGraphic.IsMaxillary(toothGraphic.ToothID)) {
							path=GetPath("U",x,y,sqB,cirB);
						}
						else {
							path=GetPath("D",x,y,sqB,cirB);
						}
						g.FillPath(brush,path);
						g.DrawPath(outline,path);
						break;
					case ToothGroupType.F:
						if(ToothGraphic.IsMaxillary(toothGraphic.ToothID)) {
							path=GetPath("U",x,y,sqS,cirS);
						}
						else {
							path=GetPath("D",x,y,sqS,cirS);
						}
						g.FillPath(brush,path);
						g.DrawPath(outline,path);
						break;
					case ToothGroupType.L:
						if(ToothGraphic.IsMaxillary(toothGraphic.ToothID)) {
							dir="D";
						}
						else {
							dir="U";
						}
						if(ToothGraphic.IsAnterior(toothGraphic.ToothID)) {
							path=GetPath(dir,x,y,sqS,cirS);
						}
						else {
							path=GetPath(dir,x,y,sqB,cirB);
						}
						g.FillPath(brush,path);
						g.DrawPath(outline,path);
						break;
					case ToothGroupType.M:
						if(ToothGraphic.IsRight(toothGraphic.ToothID)) {
							dir="R";
						}
						else {
							dir="L";
						}
						if(ToothGraphic.IsAnterior(toothGraphic.ToothID)) {
							path=GetPath(dir,x,y,sqS,cirS);
						}
						else {
							path=GetPath(dir,x,y,sqB,cirB);
						}
						g.FillPath(brush,path);
						g.DrawPath(outline,path);
						break;
					case ToothGroupType.D:
						if(ToothGraphic.IsRight(toothGraphic.ToothID)) {
							dir="L";
						}
						else {
							dir="R";
						}
						if(ToothGraphic.IsAnterior(toothGraphic.ToothID)) {
							path=GetPath(dir,x,y,sqS,cirS);
						}
						else {
							path=GetPath(dir,x,y,sqB,cirB);
						}
						g.FillPath(brush,path);
						g.DrawPath(outline,path);
						break;
				}
				//group.PaintColor
				//Gl.glCallList(displayListOffset+toothGraphic.GetIndexForDisplayList(group));
			}
		}

		///<summary>Gets a path for the pie shape that represents a tooth surface.  sq and cir refer to the radius of those two elements.</summary>
		private GraphicsPath GetPath(string UDLR,float x,float y,float sq,float cir) {
			GraphicsPath path=new GraphicsPath();
			float pt=cir*0.7071f;//the x or y dist to the point where the circle is at 45 degrees.
			switch(UDLR) {
				case "U":
					path.AddLine(x-sq,y-sq,x+sq,y-sq);
					path.AddLine(x+sq,y-sq,x+pt,y-pt);
					path.AddArc(x-cir,y-cir,cir*2f,cir*2f,360-45,-90);
					path.AddLine(x-pt,y-pt,x-sq,y-sq);
					break;
				case "D":
					path.AddLine(x+sq,y+sq,x-sq,y+sq);
					path.AddLine(x-sq,y+sq,x-pt,y+pt);
					path.AddArc(x-cir,y-cir,cir*2f,cir*2f,90+45,-90);
					path.AddLine(x+pt,y+pt,x+sq,y+sq);
					break;
				case "L":
					path.AddLine(x-sq,y+sq,x-sq,y-sq);
					path.AddLine(x-sq,y-sq,x-pt,y-pt);
					path.AddArc(x-cir,y-cir,cir*2f,cir*2f,180+45,-90);
					path.AddLine(x-pt,y+pt,x-sq,y+sq);
					break;
				case "R":
					path.AddLine(x+sq,y-sq,x+sq,y+sq);
					path.AddLine(x+sq,y+sq,x+pt,y+pt);
					path.AddArc(x-cir,y-cir,cir*2f,cir*2f,45,-90);
					path.AddLine(x+pt,y-pt,x+sq,y-sq);
					break;
			}
			return path;
		}

		private void DrawWatches(Graphics g){
			//If a tooth is marked to be watched then it is always visible, even if the tooth is missing/hidden. S3b-5W: in tooth-number order, not in
			//a Hashtable's, whose order .NET randomises per process (ToothSceneBuilder.GetWatchTeeth).
			foreach(ToothGraphic toothGraphic in SparksToothChart.Wpf3D.ToothSceneBuilder.GetWatchTeeth(TcData)){
				RenderToothWatch(g,toothGraphic);
			}
		}

		private void RenderToothWatch(Graphics g,ToothGraphic toothGraphic){
			float toMm=1f/TcData.ScaleMmToPix;
			SolidBrush brush=new SolidBrush(toothGraphic.colorWatch);
			//Drawing a white silhouette around the colored watch W doesn't make sense here because unerupted teeth do not change color in this chart.
			if(ToothGraphic.IsRight(toothGraphic.ToothID)){
				if(ToothGraphic.IsMaxillary(toothGraphic.ToothID)){
					g.DrawString("W",Font,brush,new PointF(TcData.GetTransXpix(toothGraphic.ToothID)+toothGraphic.ShiftM-6f,0));
				}
				else{
					g.DrawString("W",Font,brush,new PointF(TcData.GetTransXpix(toothGraphic.ToothID)+toothGraphic.ShiftM-7f,Height-Font.Size-8f));
				}
			}
			else{
				if(ToothGraphic.IsMaxillary(toothGraphic.ToothID)){
					g.DrawString("W",Font,brush,new PointF(TcData.GetTransXpix(toothGraphic.ToothID)-toothGraphic.ShiftM-6f,0));
				}
				else{
					g.DrawString("W",Font,brush,new PointF(TcData.GetTransXpix(toothGraphic.ToothID)-toothGraphic.ShiftM-7f,Height-Font.Size-8f));
				}
			}
			brush.Dispose();
		}

		private void DrawNumbers(Graphics g) {
			if(DesignMode) {
				return;
			}
			string tooth_id;
			for(int i=1;i<=52;i++) {
				tooth_id=Tooth.FromOrdinal(i);
				if(TcData.SelectedTeeth.Contains(tooth_id)) {
					DrawNumber(tooth_id,true,true,g);
				}
				else {
					DrawNumber(tooth_id,false,true,g);
				}
			}
		}

		///<summary>Draws the number and the rectangle behind it.  Draws in the appropriate color</summary>
		private void DrawNumber(string tooth_id,bool isSelected,bool isFullRedraw,Graphics g) {
			if(DesignMode) {
				return;
			}
			if(TcData==null) {
				return;//trying to fix a designtime bug.
			}
			if(!Tooth.IsValidDB(tooth_id)) {
				return;
			}
			if(TcData.ListToothGraphics[tooth_id]==null) {
				//throw new Exception(tooth_id+" null");
				return;//for some reason, it's still getting to here in DesignMode
			}
			if(isFullRedraw) {//if redrawing all numbers
				if(TcData.ListToothGraphics[tooth_id].HideNumber) {//and this is a "hidden" number
					return;//skip
				}
				if(Tooth.IsPrimary(tooth_id)
					&& !TcData.ListToothGraphics[Tooth.PriToPerm(tooth_id)].ShowPrimaryLetter)//but not set to show primary letters
				{
					return;
				}
			}
			string displayNum=Tooth.DisplayGraphic(tooth_id,TcData.ToothNumberingNomenclature);
			float toMm=1f/TcData.ScaleMmToPix;
			float labelWidthMm=g.MeasureString(displayNum,Font).Width/TcData.ScaleMmToPix;
			float labelHeightMm=(GetFontHeight(g)-.5f)/TcData.ScaleMmToPix;
			SizeF labelSizeF=new SizeF(labelWidthMm,GetFontHeight(g)/TcData.ScaleMmToPix);
			Rectangle rec=TcData.GetNumberRecPix(tooth_id,labelSizeF);
			//Rectangle recPix=TcData.ConvertRecToPix(recMm);
			if(isSelected) {
				g.FillRectangle(new SolidBrush(TcData.ColorBackHighlight),rec);
			}
			else {
				g.FillRectangle(new SolidBrush(TcData.ColorBackground),rec);
			}
			if(TcData.ListToothGraphics[tooth_id].HideNumber) {//If number is hidden.
				//do not print string
			}
			else if(Tooth.IsPrimary(tooth_id)
				&& !TcData.ListToothGraphics[Tooth.PriToPerm(tooth_id)].ShowPrimaryLetter) {
				//do not print string
			}
			else if(isSelected) {
				g.DrawString(displayNum,Font,new SolidBrush(TcData.ColorTextHighlight),rec.X,rec.Y);
			}
			else {
				g.DrawString(displayNum,Font,new SolidBrush(TcData.ColorText),rec.X,rec.Y);
			}
		}

		private void DrawDrawingSegments(Graphics g) {
			string[] pointStr;
			List<PointF> points;
			PointF pointf;
			string[] xy;
			float x;
			float y;
			Pen pen;
			for(int s=0;s<TcData.DrawingSegmentList.Count;s++) {
				pen=new Pen(TcData.DrawingSegmentList[s].ColorDraw,2.2f*TcData.PixelScaleRatio);
				pointStr=TcData.DrawingSegmentList[s].DrawingSegment.Split(';');
				points=new List<PointF>();
				for(int p=0;p<pointStr.Length;p++) {
					xy=pointStr[p].Split(',');
					if(IsValidCoordinate(xy,out x,out y)) {
						x=TcData.RectTarget.X+x*TcData.PixelScaleRatio;
						y=TcData.RectTarget.Y+y*TcData.PixelScaleRatio;
						pointf=new PointF(x,y);
						points.Add(pointf);
					}
				}
				if(points.Count<2) {//Can't draw a line with less than 2 points.
					continue;//See ToothChartDirectX.DrawDrawingSegments() and ToothChartDirectX.DrawExtendedLineStrip().
				}
				g.DrawLines(pen,points.ToArray());
			}
		}

		#region Text of TC-5
		///<summary>The string format of the TC-5 text: GenericTypographic, which measures and draws without the padding GenericDefault adds on each
		///side, so a text is as wide here as in the WPF chart's measure and is centred alike. Measure and draw with the same
		///format so the centring stays right. A copy, which the caller disposes.</summary>
		public static StringFormat CreateTextFormat() {
			return (StringFormat)StringFormat.GenericTypographic.Clone();
		}

		///<summary>A point in the scene's mm (origin at the centre, y up) in pixels of this control, as the 3D charts project it.</summary>
		private PointF MmToPix(float xMm,float yMm) {
			return new PointF(Width/2f+xMm*TcData.ScaleMmToPix,Height/2f-yMm*TcData.ScaleMmToPix);
		}

		///<summary>The tooth's x in mm with its mesial shift, as the WPF chart places its watch marks and texts.</summary>
		private float GetShiftedTransX(ToothGraphic toothGraphic) {
			if(ToothGraphic.IsRight(toothGraphic.ToothID)) {
				return TcData.GetTransX(toothGraphic.ToothID)+toothGraphic.ShiftM;
			}
			return TcData.GetTransX(toothGraphic.ToothID)-toothGraphic.ShiftM;
		}

		///<summary>Paint type Text with text other than "W" (O-22, TC-5), as the WPF chart draws it: in the rows this chart draws its watch marks in
		///(RenderToothWatch), the top edge over a maxillary tooth and the bottom edge under a mandibular one, centred on the tooth, in the procedure's
		///colour, in the control's regular font. On a tooth whose place also has a watch mark the text goes one line nearer the tooth and the "W"
		///keeps the edge. Kept inside the picture across. A primary tooth's text only when the primary tooth is shown.</summary>
		private void DrawPaintTexts(Graphics g) {
			StringFormat format=CreateTextFormat();
			List<string> listWatchPositions=new List<string>();
			for(int t=0;t<TcData.ListToothGraphics.Count;t++) {
				ToothGraphic toothGraphic=TcData.ListToothGraphics[t];
				if(toothGraphic.ToothID=="implant" || !toothGraphic.Watch) {
					continue;
				}
				if(!Tooth.IsPrimary(toothGraphic.ToothID)) {
					listWatchPositions.Add(toothGraphic.ToothID);
				}
				else if(toothGraphic.Visible) {
					listWatchPositions.Add(Tooth.PriToPerm(toothGraphic.ToothID));
				}
			}
			for(int t=0;t<TcData.ListToothGraphics.Count;t++) {
				ToothGraphic toothGraphic=TcData.ListToothGraphics[t];
				if(toothGraphic.ToothID=="implant" || string.IsNullOrEmpty(toothGraphic.PaintText)) {
					continue;
				}
				bool isPrimary=Tooth.IsPrimary(toothGraphic.ToothID);
				if(isPrimary && !toothGraphic.Visible) {
					continue;
				}
				string toothIdPerm=isPrimary ? Tooth.PriToPerm(toothGraphic.ToothID) : toothGraphic.ToothID;
				SizeF sizeText=g.MeasureString(toothGraphic.PaintText,Font,PointF.Empty,format);
				float x=MmToPix(GetShiftedTransX(toothGraphic),0).X-sizeText.Width/2f;
				x=Math.Max(0,Math.Min(x,Width-sizeText.Width));
				bool hasWatch=listWatchPositions.Contains(toothIdPerm);
				float y;
				if(ToothGraphic.IsMaxillary(toothGraphic.ToothID)) {
					y=hasWatch ? GetFontHeight(g) : 0;
				}
				else {
					y=Height-Font.Size-8f-(hasWatch ? GetFontHeight(g) : 0);
				}
				using(SolidBrush brush=new SolidBrush(Color.FromArgb(255,toothGraphic.colorPaintText))) {
					g.DrawString(toothGraphic.PaintText,Font,brush,x,y,format);
				}
			}
			format.Dispose();
		}

		///<summary>The free-text labels (TC-5), last: each at its point in the 410x307 drawing space, scaled as the drawings are, kept inside the
		///picture, in its colour. This chart draws them; it does not move them (its mouse code stays its own).</summary>
		private void DrawFreeTexts(Graphics g) {
			StringFormat format=CreateTextFormat();
			for(int i=0;i<TcData.ListFreeTexts.Count;i++) {
				ToothChartFreeText freeText=TcData.ListFreeTexts[i];
				if(string.IsNullOrEmpty(freeText.Text)) {
					continue;
				}
				SizeF sizeText=g.MeasureString(freeText.Text,Font,PointF.Empty,format);
				float x=TcData.RectTarget.X+freeText.Location.X*TcData.PixelScaleRatio;
				float y=TcData.RectTarget.Y+freeText.Location.Y*TcData.PixelScaleRatio;
				x=Math.Max(0,Math.Min(x,Width-sizeText.Width));
				y=Math.Max(0,Math.Min(y,Height-sizeText.Height));
				using(SolidBrush brush=new SolidBrush(Color.FromArgb(255,freeText.ColorText))) {
					g.DrawString(freeText.Text,Font,brush,x,y,format);
				}
			}
			format.Dispose();
		}
		#endregion Text of TC-5

		private bool IsValidCoordinate(string[] coordinate,out float x,out float y) {
			x=0;
			y=0;
			return coordinate.Length==2 && float.TryParse(coordinate[0],out x) && float.TryParse(coordinate[1],out y);
		}

		///<summary>Returns a bitmap of what is showing in the control.  Used for printing.</summary>
		///<param name="dpi">The size of the numbers and texts, which are in points: 96 for a picture of a fixed number of pixels, which must be the same from every computer. 0: that of the screen, for a chart
		///that is as large as the screen's scale makes it.</param>
		public Bitmap GetBitmap(float dpi=0) {
			Bitmap bmp=new Bitmap(this.Width,this.Height);
			if(dpi>0) {
				bmp.SetResolution(dpi,dpi);
			}
			_dpiImage=dpi;
			Graphics gfx=Graphics.FromImage(bmp);
			PaintEventArgs e=new PaintEventArgs(gfx,new Rectangle(0,0,bmp.Width,bmp.Height));
			_isForImage=true;//what waits is never printed or saved (SCRIBE-2b)
			try {
				OnPaint(e);
			}
			finally {
				_isForImage=false;
			}
			return bmp;
		}

		#region Mouse And Selections

		protected override void OnMouseDown(MouseEventArgs e) {
			base.OnMouseDown(e);
			MouseIsDown=true;
			if(TcData.ListToothGraphics.Count==0){//still starting up?
				return;
			}
			if(TcData.CursorTool==CursorTool.Pointer){
				_listSelectedTeethOld=TcData.SelectedTeeth.FindAll(x => x!=null);//Make a copy of the list.  No elements should ever be null (copy all).
				string toothClicked=TcData.GetToothAtPoint(e.Location);
				if(TcData.SelectedTeeth.Contains(toothClicked)) {
					SetSelected(toothClicked,false);
				}
				else {
					SetSelected(toothClicked,true);
				}
			}
			else if(TcData.CursorTool==CursorTool.Pen) {
				TcData.PointList.Add(new PointF(e.X,e.Y));
			}
			else if(TcData.CursorTool==CursorTool.Eraser) {
				//do nothing
			}
			else if(TcData.CursorTool==CursorTool.ColorChanger) {
				//look for any lines near the "wand".
				//since the line segments are so short, it's sufficient to check end points.
				string[] xy;
				string[] pointStr;
				float x;
				float y;
				float dist;//the distance between the point being tested and the center of the eraser circle.
				float radius=2f;//by trial and error to achieve best feel.
				PointF pointMouseScaled=TcData.GetPointMouseScaled(e.X,e.Y,Size);
				//PointF eraserPt=new PointF(e.X+8.49f,e.Y+8.49f);
				for(int i=0;i<TcData.DrawingSegmentList.Count;i++) {
					pointStr=TcData.DrawingSegmentList[i].DrawingSegment.Split(';');
					for(int p=0;p<pointStr.Length;p++){
						xy=pointStr[p].Split(',');
						if(IsValidCoordinate(xy,out x,out y)) {
							dist=(float)Math.Sqrt(Math.Pow(Math.Abs(x-pointMouseScaled.X),2)+Math.Pow(Math.Abs(y-pointMouseScaled.Y),2));
							if(dist<=radius){//testing circle intersection here
								OnSegmentDrawn(TcData.DrawingSegmentList[i].DrawingSegment);
								TcData.DrawingSegmentList[i].ColorDraw=TcData.ColorDrawing;
								Invalidate();
								return;
							}
						}
					}
				}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e) {
			base.OnMouseMove(e);
			if(TcData.ListToothGraphics.Count==0) {
				return;
			}
			if(TcData.CursorTool==CursorTool.Pointer) {
				//if(drawMode==DrawingMode.Simple2D) {
				hotTooth=TcData.GetToothAtPoint(e.Location);
				if(hotTooth==hotToothOld) {//mouse has not moved to another tooth
					return;
				}
				hotToothOld=hotTooth;
				if(MouseIsDown) {//drag action
					if(TcData.SelectedTeeth.Contains(hotTooth)) {
						SetSelected(hotTooth,false);
					}
					else {
						SetSelected(hotTooth,true);
					}
				}
				//}
			}
			else if(TcData.CursorTool==CursorTool.Pen) {
				if(!MouseIsDown){
					return;
				}
				TcData.PointList.Add(new PointF(e.X,e.Y));
				//just add the last line segment instead of redrawing the whole thing.
				//Graphics g=this.CreateGraphics();
				g.SmoothingMode=SmoothingMode.HighQuality;
				Pen pen=new Pen(TcData.ColorDrawing,2.2f*TcData.PixelScaleRatio);
				int i=TcData.PointList.Count-1;
				g.DrawLine(pen,TcData.PointList[i-1].X,TcData.PointList[i-1].Y,TcData.PointList[i].X,TcData.PointList[i].Y);
				//g.Dispose();
				//Invalidate();
			}
			else if(TcData.CursorTool==CursorTool.Eraser) {
				if(!MouseIsDown){
					return;
				}
				//look for any lines that intersect the "eraser".
				//since the line segments are so short, it's sufficient to check end points.
				string[] xy;
				string[] pointStr;
				float x;
				float y;
				float dist;//the distance between the point being tested and the center of the eraser circle.
				float radius=8f;//by trial and error to achieve best feel.
				PointF eraserPt=TcData.GetPointMouseScaled(e.X+8.49f,e.Y+8.49f,Size);
				for(int i=0;i<TcData.DrawingSegmentList.Count;i++) {
					pointStr=TcData.DrawingSegmentList[i].DrawingSegment.Split(';');
					for(int p=0;p<pointStr.Length;p++){
						xy=pointStr[p].Split(',');
						if(IsValidCoordinate(xy,out x,out y)){
							dist=(float)Math.Sqrt(Math.Pow(Math.Abs(x-eraserPt.X),2)+Math.Pow(Math.Abs(y-eraserPt.Y),2));
							if(dist<=radius){//testing circle intersection here
								OnSegmentDrawn(TcData.DrawingSegmentList[i].DrawingSegment);//triggers a deletion from db.
								TcData.DrawingSegmentList.RemoveAt(i);
								Invalidate();
								return;
							}
						}
					}
				}
			}
			else if(TcData.CursorTool==CursorTool.ColorChanger) {
				//do nothing
			}
		}

		protected override void OnMouseUp(MouseEventArgs e) {
			base.OnMouseUp(e);
			MouseIsDown=false;
			if(TcData.CursorTool==CursorTool.Pointer) {
				if(TcData.HasSelectedTeethChanged(_listSelectedTeethOld)) {
					OnToothSelectionsChanged();
				}
			}
			else if(TcData.CursorTool==CursorTool.Pen) {
				string drawingSegment="";
				for(int i=0;i<TcData.PointList.Count;i++) {
					if(i>0) {
						drawingSegment+=";";
					}
					PointF pointMouseScaled=TcData.GetPointMouseScaled(TcData.PointList[i].X,TcData.PointList[i].Y,Size);
					//I could compensate to center point here:
					drawingSegment+=pointMouseScaled.X.ToStringNetFx()+","+pointMouseScaled.Y.ToStringNetFx();
				}
				OnSegmentDrawn(drawingSegment);
				TcData.PointList=new List<PointF>();
				//Invalidate();//?
			}
			else if(TcData.CursorTool==CursorTool.Eraser) {
				//do nothing
			}
			else if(TcData.CursorTool==CursorTool.ColorChanger) {
				//do nothing
			}
		}

		///<summary></summary>
		protected void OnSegmentDrawn(string drawingSegment) {
			ToothChartDrawEventArgs tArgs=new ToothChartDrawEventArgs(drawingSegment);
			if(SegmentDrawn!=null) {
				SegmentDrawn(this,tArgs);
			}
		}

		///<summary></summary>
		protected void OnToothSelectionsChanged() {
			if(ToothSelectionsChanged!=null) {
				ToothSelectionsChanged(this);
			}
		}

		///<summary>Used by mousedown and mouse move to set teeth selected or unselected.  A similar method is used externally in the wrapper to set teeth selected.  This private method might be faster since it only draws the changes.</summary>
		private void SetSelected(string tooth_id,bool setValue) {
			//Graphics g=this.CreateGraphics();
			if(setValue) {
				TcData.SelectedTeeth.Add(tooth_id);
				DrawNumber(tooth_id,true,false,g);
			}
			else {
				TcData.SelectedTeeth.Remove(tooth_id);
				DrawNumber(tooth_id,false,false,g);
			}
			//string displayNum=Tooth.GetToothLabelGraphic(tooth_id,TcData.ToothNumberingNomenclature);
			//float labelWidthMm=g.MeasureString(displayNum,Font).Width/TcData.ScaleMmToPix;
			//float labelHeightMm=(float)Font.Height/TcData.ScaleMmToPix;
			//SizeF labelSizeF=new SizeF(labelWidthMm,labelHeightMm);
			//RectangleF recF=TcData.GetNumberRecPix(tooth_id,labelSizeF);
			//Rectangle rec=new Rectangle((int)recF.X,(int)recF.Y,(int)recF.Width,(int)recF.Height);
			Invalidate();//rec);
			Application.DoEvents();
			/*
			if(TcData.ALSelectedTeeth.Count==0) {
				selectedTeeth=new string[0];
			}
			else {
				selectedTeeth=new string[ALSelectedTeeth.Count];
				for(int i=0;i<ALSelectedTeeth.Count;i++) {
					if(ToothGraphic.IsValidToothID(ToothGraphic.PermToPri(ALSelectedTeeth[i].ToString()))//pri is valid
					&& ListToothGraphics[ALSelectedTeeth[i].ToString()].ShowPrimary)//and set to show pri
				{
						selectedTeeth[i]=ToothGraphic.PermToPri(ALSelectedTeeth[i].ToString());
					}
					else {
						selectedTeeth[i]=((int)ALSelectedTeeth[i]).ToString();
					}
				}
			}*/
			//g.Dispose();
		}

		#endregion Mouse And Selections




	}
}
