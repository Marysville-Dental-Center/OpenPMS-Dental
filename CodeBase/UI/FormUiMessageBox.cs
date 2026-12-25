// THEMED-MSGBOX (docs/specs/themed-message-box.md, section 2; docs/port-notes/THEMED-MSGBOX.md): the window of the program's themed message box,
// a plain window (UiPlainWindow: the window background token, the program's title bar and frame, the stock buttons in the shared look, the
// AcceptButton filled with the accent), built in code. The rules are UiMessageBoxLayout's; this class makes the controls, lays them out at the
// window's scale (its monitor's dpi; the owner, 2026-12-16: the program's zoom does not apply) and answers as Windows' box does: the buttons,
// Enter, Esc, the access keys, the close box, Windows' WM_COMMAND ids and Ctrl+C. Shown by UiMessageBox.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CodeBase {
	///<summary>What a themed message box shows: the text, the caption, the buttons, the icon and the default button.</summary>
	public sealed class UiMessageBoxRequest {
		public string Text { get; }
		public string Caption { get; }
		public MessageBoxButtons Buttons { get; }
		public MessageBoxIcon Icon { get; }
		public MessageBoxDefaultButton DefaultButton { get; }
		///<summary>The buttons' own words, left to right, for a question whose Yes and No say more than that; null: Windows' words.</summary>
		public string[]? Labels { get; }

		public UiMessageBoxRequest(string? text,string? caption,MessageBoxButtons messageBoxButtons,MessageBoxIcon messageBoxIcon,
			MessageBoxDefaultButton messageBoxDefaultButton,string[]? arrayLabels=null)
		{
			if(arrayLabels!=null && arrayLabels.Length!=UiMessageBoxLayout.GetButtonResults(messageBoxButtons).Length) {
				throw new ArgumentException("One label for each button.",nameof(arrayLabels));
			}
			Labels=arrayLabels;
			Text=text??"";
			Caption=caption??"";
			Buttons=messageBoxButtons;
			Icon=messageBoxIcon;
			DefaultButton=messageBoxDefaultButton;
		}
	}

	///<summary>The themed message box's window. Use UiMessageBox.Show; tests make one to lay it out and draw it.</summary>
	public sealed class FormUiMessageBox:Form {
		///<summary>The window property that marks a themed message box (a value of 1), for tests and automation that look for message boxes
		///(Windows' own have the dialog class #32770). Nothing relies on it for security.</summary>
		public const string PROPERTY_MARKER="OpenPmsDental.MessageBox";
		private const int WM_COMMAND=0x0111;
		private readonly UiMessageBoxRequest _request;
		private readonly DialogResult[] _arrayResults;
		private readonly Button[] _arrayButtons;
		private readonly int _indexDefault;
		private readonly MessageTextLabel _labelText;
		private readonly TextBox _textBoxScroll;
		private readonly MessageIconBox _iconBox;
		///<summary>The window's own font: the body token at the window's scale (disposed with the window; the theme's font is never disposed).</summary>
		private Font? _font;
		private bool _isAnswered;

		public FormUiMessageBox(UiMessageBoxRequest request) {
			_request=request;
			_arrayResults=UiMessageBoxLayout.GetButtonResults(request.Buttons);
			_indexDefault=UiMessageBoxLayout.GetDefaultIndex(request.Buttons,request.DefaultButton);
			SuspendLayout();
			AutoScaleMode=AutoScaleMode.None;
			FormBorderStyle=FormBorderStyle.FixedDialog;
			StartPosition=FormStartPosition.Manual;
			MinimizeBox=false;
			MaximizeBox=false;
			ControlBox=UiMessageBoxLayout.HasCloseBox(request.Buttons);
			ShowInTaskbar=false;
			Text=request.Caption;
			AccessibleRole=AccessibleRole.Dialog;
			AccessibleName=request.Caption;
			AccessibleDescription=request.Text;
			_iconBox=new MessageIconBox(UiMessageBoxLayout.GetIconGlyph(request.Icon),UiMessageBoxLayout.GetIconToken(request.Icon));
			_iconBox.AccessibleName=UiMessageBoxLayout.GetIconName(request.Icon);
			_iconBox.Visible=_iconBox.Glyph!=UiGlyph.None;
			Controls.Add(_iconBox);
			_labelText=new MessageTextLabel();
			_labelText.Text=request.Text;
			_labelText.AccessibleName=request.Text;
			Controls.Add(_labelText);
			_textBoxScroll=new TextBox();
			_textBoxScroll.Multiline=true;
			_textBoxScroll.ReadOnly=true;
			_textBoxScroll.BackColor=UiTheme.GetColor(EnumUiColor.Surface);//the text on the window's colour, as the label (read-only would grey it)
			_textBoxScroll.ScrollBars=ScrollBars.Vertical;
			_textBoxScroll.WordWrap=true;
			_textBoxScroll.Text=UiMessageBoxLayout.NormalizeLineBreaks(request.Text);
			_textBoxScroll.AccessibleName=request.Text;
			_textBoxScroll.Visible=false;
			_textBoxScroll.TabStop=false;
			Controls.Add(_textBoxScroll);
			_arrayButtons=new Button[_arrayResults.Length];
			for(int i=0;i<_arrayResults.Length;i++) {
				DialogResult dialogResult=_arrayResults[i];
				Button button=new Button();
				button.Text=request.Labels==null ? UiMessageBoxLayout.GetButtonText(dialogResult) : request.Labels[i].Replace("&","&&");
				button.Name="but"+dialogResult;
				button.UseVisualStyleBackColor=true;
				button.TabIndex=i;
				button.AccessibleRole=AccessibleRole.PushButton;
				button.Click+=(sender,e) => Answer(dialogResult);
				_arrayButtons[i]=button;
				Controls.Add(button);
			}
			AcceptButton=_arrayButtons[_indexDefault];
			DialogResult dialogResultEscape=UiMessageBoxLayout.GetEscapeResult(request.Buttons);
			int indexEscape=Array.IndexOf(_arrayResults,dialogResultEscape);
			if(indexEscape>=0) {
				CancelButton=_arrayButtons[indexEscape];
			}
			ResumeLayout(false);
			UiPlainWindow.Attach(this);//the window background token, the looks of its controls, the program's title bar and frame
		}

		#region Properties
		///<summary>What the box shows.</summary>
		public UiMessageBoxRequest Request => _request;
		///<summary>True once the window was shown (its Shown event): an exception after it is the caller's, not a reason for Windows' box.</summary>
		public bool WasShown { get; private set; }
		///<summary>The last layout (LayOut), for tests.</summary>
		public UiMessageBoxLayoutResult? LayoutResult { get; private set; }
		///<summary>The buttons, left to right.</summary>
		public Button[] Buttons => _arrayButtons;
		///<summary>The default button: the AcceptButton, focused when the box opens.</summary>
		public Button ButtonDefault => _arrayButtons[_indexDefault];
		///<summary>The control that shows the text: the label, or the scrolling text field when the text is too tall.</summary>
		public Control ControlText => LayoutResult!=null && LayoutResult.IsScrolling ? (Control)_textBoxScroll : _labelText;
		///<summary>The icon's control (hidden when the box has no icon).</summary>
		public Control ControlIcon => _iconBox;
		#endregion Properties

		#region Layout
		///<summary>Lays the box out at the window's scale (UiPlainFrame.GetScale: its dpi, or the gallery harness's scale) in its monitor's
		///working area: the font, the icon, the text, the buttons and the client size (without the title band, which UiPlainFrame adds at Load).</summary>
		public UiMessageBoxLayoutResult LayOut() {
			float scale=UiPlainFrame.GetScale(this);
			Font? fontOld=_font;
			_font=new Font(UiTheme.FontBody.Name,UiTheme.FontBody.SizeInPoints*GetFontScale(scale),UiTheme.FontBody.Style);
			Font=_font;
			fontOld?.Dispose();
			Font font=_font;
			string text=_request.Text.Length==0 ? " " : _request.Text;
			Func<int,Size> measureText=width => TextRenderer.MeasureText(text,font,new Size(width,int.MaxValue),UiMessageBoxLayout.FLAGS_TEXT);
			int heightLine=TextRenderer.MeasureText("Ag",font,new Size(int.MaxValue,int.MaxValue),UiMessageBoxLayout.FLAGS_TEXT).Height;
			int[] arrayWidths=new int[_arrayButtons.Length];
			for(int i=0;i<_arrayButtons.Length;i++) {
				arrayWidths[i]=TextRenderer.MeasureText(_arrayButtons[i].Text,font).Width;
			}
			int widthCaption;
			using(Font fontTitle=new Font(UiTheme.FontBody.Name,8.25f*GetFontScale(scale))) {
				widthCaption=_request.Caption.Length==0 ? 0 : TextRenderer.MeasureText(_request.Caption,fontTitle).Width;
			}
			int widthScrollBar=(int)Math.Round((UiGrid.SCROLL_BAR+UiTheme.SPACE_8)*scale);
			UiMessageBoxLayoutResult result=UiMessageBoxLayout.Compute(scale,_iconBox.Glyph!=UiGlyph.None,measureText,heightLine,arrayWidths,
				widthCaption,GetWorkingArea().Size,widthScrollBar);
			SuspendLayout();
			_iconBox.Bounds=result.RectangleIcon;
			_labelText.Visible=!result.IsScrolling;
			_textBoxScroll.Visible=result.IsScrolling;
			_textBoxScroll.TabStop=result.IsScrolling;
			if(result.IsScrolling) {
				_textBoxScroll.Bounds=result.RectangleText;
				_labelText.Bounds=Rectangle.Empty;
			}
			else {
				_labelText.Bounds=result.RectangleText;
			}
			for(int i=0;i<_arrayButtons.Length;i++) {
				_arrayButtons[i].Bounds=result.ArrayRectangleButtons[i];
				_arrayButtons[i].TabIndex=i+1;
			}
			_textBoxScroll.TabIndex=0;
			ClientSize=result.SizeClient;
			ResumeLayout(false);
			LayoutResult=result;
			return result;
		}

		///<summary>The factor of the body token's point size: the scale itself in the gallery harness (a 96 dpi process), else the window's dpi
		///over the screen's (Windows draws a point size at the screen's dpi; a window on another monitor needs its own), as UiPlainFrame's title.</summary>
		private float GetFontScale(float scale) {
			if(UiPlainFrame.FuncGetScaleForTest!=null) {
				return scale;
			}
			float dpiScreen;
			using(Graphics g=Graphics.FromHwnd(IntPtr.Zero)) {
				dpiScreen=g.DpiY;
			}
			if(dpiScreen<=0) {
				return 1f;
			}
			return DeviceDpi/dpiScreen;
		}

		///<summary>The working area of the window's monitor (its handle's, else the primary's).</summary>
		private Rectangle GetWorkingArea() {
			Screen screen=IsHandleCreated ? Screen.FromHandle(Handle) : Screen.FromPoint(Location);
			return screen.WorkingArea;
		}

		///<summary>Centres the window in its monitor's working area, kept inside it.</summary>
		private void CentreInWorkingArea() {
			Rectangle rectangleArea=GetWorkingArea();
			int x=rectangleArea.X+(rectangleArea.Width-Width)/2;
			int y=rectangleArea.Y+(rectangleArea.Height-Height)/2;
			x=Math.Max(rectangleArea.X,Math.Min(x,rectangleArea.Right-Width));
			y=Math.Max(rectangleArea.Y,Math.Min(y,rectangleArea.Bottom-Height));
			Location=new Point(x,y);
		}
		#endregion Layout

		#region Answering
		///<summary>Closes the box with the answer.</summary>
		private void Answer(DialogResult dialogResult) {
			_isAnswered=true;
			DialogResult=dialogResult;
		}

		///<summary>Puts the box on the clipboard in Windows' format.</summary>
		private void CopyToClipboard() {
			try {
				Clipboard.SetText(UiMessageBoxLayout.GetCopyText(_request.Caption,_request.Text,_request.Buttons,_request.Labels));
			}
			catch(ExternalException ex) {
				Logger.WriteException(ex,"MessageBox");//the clipboard is busy: nothing is copied, as Windows' box
			}
		}
		#endregion Answering

		#region Overrides
		protected override void OnHandleCreated(EventArgs e) {
			base.OnHandleCreated(e);
			SetProp(Handle,PROPERTY_MARKER,new IntPtr(1));
		}

		protected override void OnHandleDestroyed(EventArgs e) {
			RemoveProp(Handle,PROPERTY_MARKER);
			base.OnHandleDestroyed(e);
		}

		protected override void OnLoad(EventArgs e) {
			LayOut();
			ActiveControl=ButtonDefault;
			base.OnLoad(e);//UiPlainFrame takes the window here: the title band goes on top
			CentreInWorkingArea();
		}

		protected override void OnShown(EventArgs e) {
			WasShown=true;
			base.OnShown(e);
			MessageBeep(UiMessageBoxLayout.GetBeepType(_request.Icon));//the sound Windows' box plays for its icon
		}

		protected override void OnDpiChanged(DpiChangedEventArgs e) {
			base.OnDpiChanged(e);
			e.Cancel=true;//the box lays itself out at the new dpi (AutoScaleMode None)
			UiMessageBoxLayoutResult result=LayOut();
			Location=e.SuggestedRectangle.Location;
			ClientSize=new Size(result.SizeClient.Width,result.SizeClient.Height+(UiPlainFrame.IsOn(this) ? UiPlainFrame.GetHeightTitleBar(this) : 0));
		}

		protected override void OnFormClosing(FormClosingEventArgs e) {
			if(!_isAnswered) {
				DialogResult dialogResultEscape=UiMessageBoxLayout.GetEscapeResult(_request.Buttons);
				//A WM_CLOSE posted to the window (Windows Forms names it TaskManagerClosing) is a close request, as the close box and Alt+F4: Windows'
				//box answers it as IDCANCEL, so a Yes/No box stays up.
				if(e.CloseReason==CloseReason.UserClosing || e.CloseReason==CloseReason.None || e.CloseReason==CloseReason.TaskManagerClosing) {
					if(dialogResultEscape==DialogResult.None) {
						e.Cancel=true;//Yes/No and Abort/Retry/Ignore: the close box is off and Alt+F4 does nothing, as Windows' box
						return;
					}
					DialogResult=dialogResultEscape;
				}
				else {
					//Windows is ending the session or the task is closed: never block it; the answer Esc gives, else the default button's
					DialogResult=dialogResultEscape!=DialogResult.None ? dialogResultEscape : _arrayResults[_indexDefault];
				}
			}
			base.OnFormClosing(e);
		}

		protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
			if(keyData==(Keys.Control|Keys.C) || keyData==(Keys.Control|Keys.Insert)) {
				if(!(ActiveControl==_textBoxScroll && _textBoxScroll.SelectionLength>0)) {//a selection in the text field copies itself
					CopyToClipboard();
					return true;
				}
			}
			return base.ProcessCmdKey(ref msg,keyData);
		}

		protected override void WndProc(ref Message m) {
			//Windows' ids, as automation and the galleries post them to Windows' box (a button's own WM_COMMAND carries its handle in lParam)
			if(m.Msg==WM_COMMAND && m.LParam==IntPtr.Zero) {
				int id=(int)((long)m.WParam & 0xFFFF);
				DialogResult dialogResult=UiMessageBoxLayout.GetResultForCommandId(_request.Buttons,id);
				if(dialogResult!=DialogResult.None) {
					Answer(dialogResult);
					return;
				}
			}
			base.WndProc(ref m);
		}

		protected override void Dispose(bool disposing) {
			base.Dispose(disposing);
			if(disposing) {
				_font?.Dispose();
				_font=null;
			}
		}
		#endregion Overrides

		#region Win32
		[DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
		private static extern bool SetProp(IntPtr hWnd,string lpString,IntPtr hData);
		[DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
		private static extern IntPtr RemoveProp(IntPtr hWnd,string lpString);
		[DllImport("user32.dll")]
		private static extern bool MessageBeep(uint uType);
		#endregion Win32

		#region Parts
		///<summary>The text: a label (a STATIC window, whose window text is the message) drawn with the box's flags, so it wraps as it was measured.</summary>
		private sealed class MessageTextLabel:Label {
			public MessageTextLabel() {
				UseMnemonic=false;
				AutoSize=false;
				AccessibleRole=AccessibleRole.StaticText;
				ForeColor=UiTheme.GetColor(EnumUiColor.Text);
			}

			protected override void OnPaint(PaintEventArgs e) {
				TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,UiTheme.GetColor(EnumUiColor.Text),UiMessageBoxLayout.FLAGS_TEXT);
			}
		}

		///<summary>The icon: the glyph's nearest design scaled to the box, in its token.</summary>
		private sealed class MessageIconBox:Control {
			public UiGlyph Glyph { get; }
			private readonly EnumUiColor _uiColor;

			public MessageIconBox(UiGlyph uiGlyph,EnumUiColor uiColor) {
				Glyph=uiGlyph;
				_uiColor=uiColor;
				//The background is the window's (a control's BackColor is its parent's until it is set): the Surface token.
				SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
				SetStyle(ControlStyles.Selectable,false);
				TabStop=false;
				AccessibleRole=AccessibleRole.Graphic;
			}

			protected override void OnPaint(PaintEventArgs e) {
				base.OnPaint(e);
				int sizeBox=Math.Min(Width,Height);
				IconDesign? iconDesign=GetNearestDesign(Glyph,sizeBox);
				if(iconDesign==null || sizeBox<=0) {
					return;
				}
				GraphicsState graphicsState=e.Graphics.Save();
				try {
					float scale=(float)sizeBox/iconDesign.Size;
					e.Graphics.TranslateTransform((Width-sizeBox)/2f,(Height-sizeBox)/2f);
					e.Graphics.ScaleTransform(scale,scale);
					UiIcons.Draw(e.Graphics,iconDesign,new Rectangle(0,0,iconDesign.Size,iconDesign.Size),UiTheme.GetColor(_uiColor));
				}
				finally {
					e.Graphics.Restore(graphicsState);
				}
			}
		}

		///<summary>The glyph's design nearest in size to the box (by ratio; a tie takes the larger), which is drawn scaled to it.</summary>
		public static IconDesign? GetNearestDesign(UiGlyph uiGlyph,int sizeBox) {
			IconDesign[]? arrayDesigns=UiIcons.GetDesigns(uiGlyph);
			if(arrayDesigns==null || arrayDesigns.Length==0 || sizeBox<=0) {
				return null;
			}
			IconDesign iconDesignBest=arrayDesigns[0];
			double ratioBest=double.MaxValue;
			foreach(IconDesign iconDesign in arrayDesigns) {
				double ratio=Math.Abs(Math.Log((double)iconDesign.Size/sizeBox));
				if(ratio<=ratioBest+1e-9) {
					ratioBest=ratio;
					iconDesignBest=iconDesign;
				}
			}
			return iconDesignBest;
		}
		#endregion Parts
	}
}
