// Click to call (CRM-3c, docs/specs/click-to-call.md, sections 3, 8 and 9): the call button inside a phone text box, at its right edge where a
// combo box has its drop button: a square as tall as the box's inside, the Call icon in it. The box keeps its place and size; its right margin
// (EM_SETMARGINS) keeps typed text from running under the button. Ctrl+Enter calls, the tool tip names the number and the key, the box's
// accessible description says so. Absent (no button, no margin, the box as it was) while the softphone is off; disabled with the reason
// while it is not registered or the box has no number that can be called. The state is followed while the window is open; the listener goes
// with the box.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental.UI {
	///<summary>One text box's call button (ClickToCall.AddToField).</summary>
	public sealed class ClickToCallField {
		private const int EM_SETMARGINS=0x00D3;
		private const int EM_GETMARGINS=0x00D4;
		private const int EC_RIGHTMARGIN=0x0002;
		private readonly TextBox _textBox;
		private readonly CallKind _kind;
		private readonly Func<long>? _funcGetPatNum;
		private readonly IClickToCallDialer _clickToCallDialer;
		private readonly string _accessibleDescriptionOriginal;
		private UiCallButton? _uiCallButton;
		private ToolTip? _toolTip;
		private bool _isDetached;

		internal ClickToCallField(TextBox textBox,CallKind kind,Func<long>? funcGetPatNum,IClickToCallDialer clickToCallDialer) {
			_textBox=textBox;
			_kind=kind;
			_funcGetPatNum=funcGetPatNum;
			_clickToCallDialer=clickToCallDialer;
			_accessibleDescriptionOriginal=textBox.AccessibleDescription??"";
			_clickToCallDialer.StateChanged+=Dialer_StateChanged;
			_textBox.TextChanged+=TextBox_TextChanged;
			_textBox.KeyDown+=TextBox_KeyDown;
			_textBox.SizeChanged+=TextBox_LayoutChanged;
			_textBox.HandleCreated+=TextBox_LayoutChanged;
			_textBox.FontChanged+=TextBox_LayoutChanged;
			_textBox.Disposed+=TextBox_Disposed;
			Update();
		}

		#region Properties
		public ClickToCallState State => _clickToCallDialer.State;
		///<summary>The button, while the softphone is on; null while it is off.</summary>
		public Control? Button => _uiCallButton;
		public bool IsButtonEnabled => _uiCallButton!=null && _uiCallButton.IsCallEnabled;
		public string ToolTipText { get; private set; }="";
		///<summary>True while it listens to the dialer (the tests check no listener is left after the window closes).</summary>
		public bool IsListening => !_isDetached;
		public CallTarget GetTarget() {
			return new CallTarget(_kind,_textBox.Text,_funcGetPatNum?.Invoke()??0);
		}
		#endregion Properties

		///<summary>Places the call (the button, Ctrl+Enter). False when nothing was placed.</summary>
		public bool Call() {
			if(_clickToCallDialer.State!=ClickToCallState.Ready) {
				return false;
			}
			CallTarget callTarget=GetTarget();
			if(!callTarget.IsValid) {
				return false;
			}
			return _clickToCallDialer.Dial(callTarget,ClickToCall.GetSourceWindow(_textBox));
		}

		///<summary>Shows, updates or removes the button for the dialer's state and the box's text.</summary>
		public void Update() {
			if(_isDetached || _textBox.IsDisposed) {
				return;
			}
			ClickToCallState state=_clickToCallDialer.State;
			if(state==ClickToCallState.Absent) {
				RemoveButton();
				return;
			}
			CallTarget callTarget=GetTarget();
			if(_uiCallButton==null) {
				_uiCallButton=new UiCallButton { Name="butClickToCall" };
				_uiCallButton.Click+=UiCallButton_Click;
				_textBox.Controls.Add(_uiCallButton);
				_toolTip=new ToolTip();
			}
			_uiCallButton.IsCallEnabled=state==ClickToCallState.Ready && callTarget.IsValid;
			ToolTipText=ClickToCallTexts.GetToolTip(state,callTarget,hasKey:true);
			_toolTip?.SetToolTip(_uiCallButton,ToolTipText);
			_uiCallButton.AccessibleName="Call";
			_uiCallButton.AccessibleDescription=ToolTipText;
			string description=state==ClickToCallState.Ready ? ClickToCallTexts.AccessibleField : ToolTipText;
			_textBox.AccessibleDescription=_accessibleDescriptionOriginal=="" ? description : _accessibleDescriptionOriginal+" "+description;
			LayOutButton();
		}

		///<summary>The button a square as tall as the box's inside at its right edge, and the box's right margin as wide.</summary>
		private void LayOutButton() {
			if(_uiCallButton==null) {
				return;
			}
			Size sizeClient=_textBox.ClientSize;
			int size=Math.Max(1,sizeClient.Height);
			_uiCallButton.Bounds=new Rectangle(Math.Max(0,sizeClient.Width-size),0,size,size);
			SetRightMargin(size+1);
		}

		private void RemoveButton() {
			if(_uiCallButton==null) {
				return;
			}
			_textBox.Controls.Remove(_uiCallButton);
			_uiCallButton.Click-=UiCallButton_Click;
			_uiCallButton.Dispose();
			_uiCallButton=null;
			_toolTip?.Dispose();
			_toolTip=null;
			ToolTipText="";
			_textBox.AccessibleDescription=_accessibleDescriptionOriginal=="" ? null : _accessibleDescriptionOriginal;
			SetRightMargin(0);
		}

		private void SetRightMargin(int widthPixels) {
			SetRightMargin(_textBox,widthPixels);
		}

		///<summary>Keeps this much of the box's right end free of text, for a button inside the box.</summary>
		public static void SetRightMargin(TextBox textBox,int widthPixels) {
			if(!textBox.IsHandleCreated) {
				return;
			}
			int margins=(int)SendMessage(textBox.Handle,EM_GETMARGINS,IntPtr.Zero,IntPtr.Zero);
			int right=(margins>>16)&0xFFFF;
			if(right==widthPixels) {
				return;
			}
			SendMessage(textBox.Handle,EM_SETMARGINS,new IntPtr(EC_RIGHTMARGIN),new IntPtr(widthPixels<<16));
			textBox.Invalidate();
		}

		#region Event handlers
		private void Dialer_StateChanged(object? sender,EventArgs e) {
			if(_textBox.IsDisposed) {
				return;
			}
			if(_textBox.InvokeRequired) {
				_textBox.BeginInvoke(new Action(Update));
				return;
			}
			Update();
		}

		private void TextBox_TextChanged(object? sender,EventArgs e) {
			if(_uiCallButton!=null) {
				Update();
			}
		}

		private void TextBox_LayoutChanged(object? sender,EventArgs e) {
			LayOutButton();
		}

		private void TextBox_KeyDown(object? sender,KeyEventArgs e) {
			//Ctrl+Enter calls; Enter alone keeps pressing the window's default button.
			if(e.KeyCode!=Keys.Enter || !e.Control || e.Alt || e.Shift || _uiCallButton==null) {
				return;
			}
			e.SuppressKeyPress=true;
			e.Handled=true;
			Call();
		}

		private void UiCallButton_Click(object? sender,EventArgs e) {
			Call();
		}

		private void TextBox_Disposed(object? sender,EventArgs e) {
			Detach();
		}
		#endregion Event handlers

		///<summary>Stops listening to the dialer (the box was disposed).</summary>
		public void Detach() {
			if(_isDetached) {
				return;
			}
			_isDetached=true;
			_clickToCallDialer.StateChanged-=Dialer_StateChanged;
			_textBox.TextChanged-=TextBox_TextChanged;
			_textBox.KeyDown-=TextBox_KeyDown;
			_textBox.SizeChanged-=TextBox_LayoutChanged;
			_textBox.HandleCreated-=TextBox_LayoutChanged;
			_textBox.FontChanged-=TextBox_LayoutChanged;
			_textBox.Disposed-=TextBox_Disposed;
			_toolTip?.Dispose();
		}

		[DllImport("user32.dll")]
		private static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);
	}

	///<summary>The call button drawn inside a text box: not a tab stop (as a combo box's drop button is not), the box's background, the Call icon
	///(ClickToCallLook), hover and pressed fills.</summary>
	public sealed class UiCallButton:Control {
		private bool _isHover;
		private bool _isPressed;
		private bool _isCallEnabled=true;

		public UiCallButton() {
			SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
			SetStyle(ControlStyles.Selectable,false);
			TabStop=false;
			Cursor=Cursors.Default;
		}

		///<summary>False shows the icon greyed and ignores clicks (the reason is in the tool tip), while the control itself stays enabled so the
		///tool tip shows.</summary>
		public bool IsCallEnabled {
			get {
				return _isCallEnabled;
			}
			set {
				if(_isCallEnabled==value) {
					return;
				}
				_isCallEnabled=value;
				Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e) {
			Color colorBack=Parent?.BackColor??SystemColors.Window;
			if(Parent!=null && !Parent.Enabled) {
				colorBack=SystemColors.Control;
			}
			using(SolidBrush brushBack=new SolidBrush(colorBack)) {
				e.Graphics.FillRectangle(brushBack,ClientRectangle);
			}
			bool isEnabled=_isCallEnabled && Enabled && (Parent?.Enabled??true);
			ClickToCallLook.DrawButton(e.Graphics,ClientRectangle,"EnumIcons","Call",isEnabled,_isHover,_isPressed);
		}

		protected override void OnMouseEnter(EventArgs e) {
			base.OnMouseEnter(e);
			_isHover=true;
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e) {
			base.OnMouseLeave(e);
			_isHover=false;
			_isPressed=false;
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e) {
			base.OnMouseDown(e);
			if(e.Button==MouseButtons.Left && _isCallEnabled) {
				_isPressed=true;
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e) {
			_isPressed=false;
			Invalidate();
			base.OnMouseUp(e);
		}

		protected override void OnClick(EventArgs e) {
			if(!_isCallEnabled) {
				return;
			}
			base.OnClick(e);
		}
	}
}
