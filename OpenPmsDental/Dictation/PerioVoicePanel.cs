// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3; docs/port-notes/SCRIBE-5b.md): draws the Perio Chart's voice panel (PerioVoiceView) into its
// place at the lower left of the window and puts its buttons under what they belong to. It is read from the chair, so the taller the window the larger
// its text. Every text is measured before it is placed: a long one gets smaller, or more lines, and is never cut without a mark.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental {
	public sealed class PerioVoicePanel {
		///<summary>The panel's height in the smallest window, at 96 dpi: the size everything is designed at.</summary>
		private const float HeightDesigned=223;
		private const float FactorMax=1.8f;
		private const float FactorTextMax=1.5f;
		private const int Margin=8;
		private readonly UI.PanelOD _panel;
		private readonly UI.Button[] _arrayButtons;
		private readonly UI.Button _butFirst;
		private readonly UI.Button _butSecond;
		private readonly Func<LayoutManagerForms> _funcLayoutManager;
		private readonly VoicePanelTexts _voicePanelTexts=new VoicePanelTexts();
		private PerioVoiceView? _view;
		private RectangleF _rectangleLarge;
		private RectangleF _rectangleDot;
		private RectangleF _rectangleLevel;
		private float _level;
		private bool _isArranging;

		///<summary>arrayButtons: the row of buttons, left to right, which keep their places in it. butFirst and butSecond: the answers to what is asked.</summary>
		public PerioVoicePanel(UI.PanelOD panel,UI.Button[] arrayButtons,UI.Button butFirst,UI.Button butSecond,Func<LayoutManagerForms> funcLayoutManager) {
			_panel=panel;
			_arrayButtons=arrayButtons;
			_butFirst=butFirst;
			_butSecond=butSecond;
			_funcLayoutManager=funcLayoutManager;
			_panel.BackColor=UiTheme.GetColor(EnumUiColor.Surface);
			_panel.Paint+=panel_Paint;
			_panel.Resize+=(sender,e) => Arrange();
		}

		public PerioVoiceAnswer AnswerFirst { get; private set; }
		public PerioVoiceAnswer AnswerSecond { get; private set; }

		///<summary>For the tests: what is drawn, and where.</summary>
		public IReadOnlyList<PerioVoiceText> Texts {
			get {
				return _voicePanelTexts.ListTexts;
			}
		}

		public void Show(PerioVoiceView view) {
			_view=view;
			Arrange();
			_panel.Invalidate();
		}

		///<summary>The level, 0 to 1, about ten times a second.</summary>
		public void ShowLevel(float level) {
			if(Math.Abs(level-_level)<0.01f) {
				return;
			}
			_level=level;
			_panel.Invalidate(Rectangle.Ceiling(_rectangleLevel));
		}

		#region Arrange
		private void Arrange() {
			if(_view==null || _isArranging || _panel.ClientSize.Width<Margin*4 || _panel.ClientSize.Height<Margin*4) {
				return;
			}
			_isArranging=true;
			try {
				using Bitmap bitmap=new Bitmap(1,1);
				using Graphics g=Graphics.FromImage(bitmap);
				Arrange(g,_view);
			}
			finally {
				_isArranging=false;
			}
		}

		private void Arrange(Graphics g,PerioVoiceView view) {
			LayoutManagerForms layoutManager=_funcLayoutManager();
			float scale=layoutManager.ScaleF(1);
			float width=_panel.ClientSize.Width-Margin*2*scale;
			float left=Margin*scale;
			float bottom=_panel.ClientSize.Height-4*scale;
			float factor=Math.Max(1,Math.Min(FactorMax,_panel.ClientSize.Height/(HeightDesigned*scale)));
			float factorText=Math.Min(FactorTextMax,factor);
			_voicePanelTexts.ListTexts.Clear();
			//Listening or not, the level, and how far behind.
			float y=4*scale;
			float heightState=20*scale*factorText;
			float dot=12*scale*factorText;
			_rectangleDot=new RectangleF(left,y+(heightState-dot)/2,dot,dot);
			float widthLevel=view.IsListening ? 56*scale : 0;
			_rectangleLevel=new RectangleF(left+width-widthLevel,y+(heightState-8*scale)/2,widthLevel,8*scale);
			float rightState=view.IsListening ? _rectangleLevel.Left-6*scale : left+width;
			if(view.Slow!="") {
				float widthSlow=VoicePanelTexts.Measure(g,view.Slow,13*scale*factorText,true).Width+2*scale;
				_voicePanelTexts.AddLine(g,view.Slow,new RectangleF(rightState-widthSlow,y,widthSlow,heightState),13*scale*factorText,true,EnumUiColor.Danger);
				rightState-=widthSlow+6*scale;
			}
			float leftState=left+dot+6*scale;
			_voicePanelTexts.AddLine(g,view.State,new RectangleF(leftState,y,rightState-leftState,heightState),13*scale*factorText,true,EnumUiColor.Text);
			y+=heightState+2*scale;
			//Where the readings go, or what must be said.
			float leftLarge=left+Margin*scale;
			float widthLarge=width-Margin*2*scale;
			bool hasMore=view.LargeMore!="";
			//What must be said is as large as the tooth would be: over two lines where the window has the height.
			bool isTwoLines=view.IsAlarm && VoicePanelTexts.Measure(g,view.Large,25*scale*factor,true).Width>widthLarge && factor>1.4f;
			float heightLarge=(isTwoLines ? 66 : hasMore ? 31 : 48)*scale*factor;
			if(isTwoLines) {
				_voicePanelTexts.AddWrapped(g,view.Large,leftLarge,y+2*scale*factor,widthLarge,heightLarge,25*scale*factor,true,EnumUiColor.Danger);
			}
			else {
				_voicePanelTexts.AddLine(g,view.Large,new RectangleF(leftLarge,y+scale*factor,widthLarge,heightLarge),25*scale*factor,true,
					view.IsAlarm ? EnumUiColor.Danger : EnumUiColor.Text);
			}
			if(hasMore) {
				_voicePanelTexts.AddLine(g,view.LargeMore,new RectangleF(leftLarge,y+heightLarge,widthLarge,17*scale*factor),12.5f*scale*factor,false,EnumUiColor.Text);
			}
			_rectangleLarge=new RectangleF(left,y,width,heightLarge+(hasMore ? 19 : 2)*scale*factor);
			y=_rectangleLarge.Bottom+6*scale;
			//The buttons, as wide as they are, side by side.
			int heightButton=layoutManager.Scale(24);
			float x=left;
			foreach(UI.Button button in _arrayButtons) {
				Move(layoutManager,button,(int)x,(int)y,layoutManager.Scale(GetWidth96(button)),heightButton);
				x+=button.Width+6*scale;
			}
			y+=heightButton+4*scale;
			if(view.Heard!="") {
				EnumUiColor enumUiColorHeard=view.IsHeardEntered ? EnumUiColor.Text : EnumUiColor.TextSecondary;
				y+=_voicePanelTexts.AddWrapped(g,"Heard: "+view.Heard,left,y,width,Math.Min(bottom-y,40*scale*factor),16*scale*factor,view.IsHeardEntered,enumUiColorHeard)+2*scale;
			}
			AnswerFirst=view.Line?.AnswerFirst??PerioVoiceAnswer.None;
			AnswerSecond=view.Line?.AnswerSecond??PerioVoiceAnswer.None;
			float heightLine=view.Line==null ? 0 : VoicePanelTexts.MeasureWrapped(g,view.Line.Text,width,13*scale*factorText,true).Height+heightButton+6*scale;
			string notice=view.Notice!="" ? view.Notice : view.ExamText;
			if(notice!="") {
				float heightNotice=Math.Max(17*scale*factorText,bottom-y-heightLine);
				y+=_voicePanelTexts.AddWrapped(g,notice,left,y,width,heightNotice,13*scale*factorText,true,view.Notice!="" ? EnumUiColor.Danger : EnumUiColor.Text)+3*scale;
			}
			if(view.Line!=null) {
				y+=_voicePanelTexts.AddWrapped(g,view.Line.Text,left,y,width,Math.Max(17*scale,bottom-y-heightButton-4*scale),13*scale*factorText,true,EnumUiColor.Text)+4*scale;
			}
			PlaceAnswer(g,layoutManager,_butFirst,AnswerFirst,ref left,y,heightButton,scale);
			PlaceAnswer(g,layoutManager,_butSecond,AnswerSecond,ref left,y,heightButton,scale);
		}

		private static void PlaceAnswer(Graphics g,LayoutManagerForms layoutManager,UI.Button button,PerioVoiceAnswer perioVoiceAnswer,ref float left,float top,
			int height,float scale)
		{
			bool isShown=perioVoiceAnswer!=PerioVoiceAnswer.None;
			button.Visible=isShown;
			if(!isShown) {
				return;
			}
			button.Text=PerioVoiceLine.GetButtonText(perioVoiceAnswer);
			int width=(int)Math.Ceiling(VoicePanelTexts.Measure(g,button.Text,UiTheme.FontBody.SizeInPoints*96/72*scale,false).Width+20*scale);
			Move(layoutManager,button,(int)left,(int)top,width,height);
			left+=width+6*scale;
		}

		private static void Move(LayoutManagerForms layoutManager,Control control,int left,int top,int width,int height) {
			Rectangle rectangle=new Rectangle(left,top,width,height);
			if(control.Bounds!=rectangle) {
				layoutManager.Move(control,rectangle);
			}
		}

		private static float GetWidth96(UI.Button button) {
			switch(button.Text) {
				case "Undo":
				case "Back":
					return 52;
				case "Repeat":
					return 60;
				case "Next Tooth":
					return 82;
				default://Pause, Resume
					return 64;
			}
		}
		#endregion Arrange

		private void panel_Paint(object? sender,PaintEventArgs e) {
			PerioVoiceView? view=_view;
			if(view==null) {
				return;
			}
			Graphics g=e.Graphics;
			TextRenderingHint textRenderingHintBefore=g.TextRenderingHint;
			g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
			if(view.IsAlarm) {
				g.FillRectangle(UiTheme.GetBrush(EnumUiColor.DangerSubtle),_rectangleLarge);
				g.FillRectangle(UiTheme.GetBrush(EnumUiColor.Danger),_rectangleLarge.X,_rectangleLarge.Y,Margin/2f*_funcLayoutManager().ScaleF(1),_rectangleLarge.Height);
			}
			else {
				g.FillRectangle(UiTheme.GetBrush(EnumUiColor.SurfaceSubtle),_rectangleLarge);
			}
			System.Drawing.Drawing2D.SmoothingMode smoothingModeBefore=g.SmoothingMode;
			g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
			g.FillEllipse(UiTheme.GetBrush(view.IsListening ? EnumUiColor.Success : EnumUiColor.StrokeStrong),_rectangleDot);
			g.SmoothingMode=smoothingModeBefore;
			if(view.IsListening) {
				VoicePanelTexts.DrawLevel(g,_rectangleLevel,_level);
			}
			_voicePanelTexts.Draw(g);
			g.TextRenderingHint=textRenderingHintBefore;
		}
	}
}
