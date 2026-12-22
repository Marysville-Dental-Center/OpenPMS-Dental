// SCRIBE-5b and SCRIBE-2b: the texts of the panels of charting by voice, which are read from the chair: each is measured before it is placed, a long one gets smaller,
// or more lines, and is never cut without a mark. The Perio Chart's panel (PerioVoicePanel) and the Chart's Dictation tab (ChartDictationControl) draw with it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBase;

namespace OpenPmsDental {
	///<summary>A text of the panel, as it was placed.</summary>
	public sealed class PerioVoiceText {
		public string Text="";
		public RectangleF Bounds;
		///<summary>In pixels of this screen.</summary>
		public float SizeFont;
		public bool IsBold;
		public EnumUiColor Color;
		public bool IsWrapped;
		///<summary>There was no room for all of it: it ends with "...".</summary>
		public bool IsCut;
	}

	public sealed class VoicePanelTexts {
		private readonly List<PerioVoiceText> _listTexts=new List<PerioVoiceText>();

		///<summary>What is drawn, and where.</summary>
		public List<PerioVoiceText> ListTexts {
			get {
				return _listTexts;
			}
		}

		///<summary>One line, smaller when it is too wide, never wider than its room.</summary>
		public void AddLine(Graphics g,string text,RectangleF bounds,float sizeFont,bool isBold,EnumUiColor enumUiColor) {
			SizeF size=Measure(g,text,sizeFont,isBold);
			float factor=Math.Min(1,Math.Min(bounds.Width/Math.Max(1,size.Width),bounds.Height/Math.Max(1,size.Height)));
			_listTexts.Add(new PerioVoiceText { Text=text,Bounds=bounds,SizeFont=sizeFont*factor,IsBold=isBold,Color=enumUiColor });
		}

		///<summary>As many lines as there is room for; the height it took.</summary>
		public float AddWrapped(Graphics g,string text,float left,float top,float width,float heightMax,float sizeFont,bool isBold,EnumUiColor enumUiColor) {
			float height=MeasureWrapped(g,text,width,sizeFont,isBold).Height;
			for(int i=0;i<4 && height>heightMax;i++) {
				sizeFont*=0.93f;//a little smaller before anything is left out
				height=MeasureWrapped(g,text,width,sizeFont,isBold).Height;
			}
			bool isCut=height>heightMax+1;
			height=Math.Min(height,heightMax);
			_listTexts.Add(new PerioVoiceText { Text=text,Bounds=new RectangleF(left,top,width,height),SizeFont=sizeFont,IsBold=isBold,Color=enumUiColor,IsWrapped=true,
				IsCut=isCut });
			return height;
		}

		private static Font CreateFont(float sizeFont,bool isBold) {
			return new Font(UiTheme.FontFamilyName,Math.Max(1,sizeFont),isBold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
		}

		private static StringFormat CreateFormat(bool isWrapped) {
			StringFormat stringFormat=new StringFormat(StringFormat.GenericTypographic) { LineAlignment=isWrapped ? StringAlignment.Near : StringAlignment.Center,
				Trimming=StringTrimming.EllipsisWord };
			stringFormat.FormatFlags=isWrapped ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap|StringFormatFlags.NoClip;
			return stringFormat;
		}

		public static SizeF Measure(Graphics g,string text,float sizeFont,bool isBold) {
			using Font font=CreateFont(sizeFont,isBold);
			using StringFormat stringFormat=CreateFormat(isWrapped:false);
			SizeF size=g.MeasureString(text,font,PointF.Empty,stringFormat);
			return new SizeF(size.Width+2,size.Height);
		}

		public static SizeF MeasureWrapped(Graphics g,string text,float width,float sizeFont,bool isBold) {
			using Font font=CreateFont(sizeFont,isBold);
			using StringFormat stringFormat=CreateFormat(isWrapped:true);
			SizeF size=g.MeasureString(text,font,new SizeF(width,10000),stringFormat);
			return new SizeF(size.Width,(float)Math.Ceiling(size.Height)+1);
		}

		public void Draw(Graphics g) {
			foreach(PerioVoiceText perioVoiceText in _listTexts.Where(x => x.Text!="")) {
				using Font font=CreateFont(perioVoiceText.SizeFont,perioVoiceText.IsBold);
				using StringFormat stringFormat=CreateFormat(perioVoiceText.IsWrapped);
				g.DrawString(perioVoiceText.Text,font,UiTheme.GetBrush(perioVoiceText.Color),perioVoiceText.Bounds,stringFormat);
			}
		}

		///<summary>The microphone's level, 0 to 1. The bar is its square root, as a quiet voice is far below full scale.</summary>
		public static void DrawLevel(Graphics g,RectangleF rectangleLevel,float level) {
			g.FillRectangle(UiTheme.GetBrush(EnumUiColor.SurfaceSubtle),rectangleLevel);
			g.FillRectangle(UiTheme.GetBrush(EnumUiColor.Success),rectangleLevel.X,rectangleLevel.Y,
				rectangleLevel.Width*(float)Math.Sqrt(Math.Max(0,Math.Min(1,level))),rectangleLevel.Height);
			g.DrawRectangle(UiTheme.GetPen(EnumUiColor.Stroke),rectangleLevel.X,rectangleLevel.Y,rectangleLevel.Width-1,rectangleLevel.Height-1);
		}
	}
}
