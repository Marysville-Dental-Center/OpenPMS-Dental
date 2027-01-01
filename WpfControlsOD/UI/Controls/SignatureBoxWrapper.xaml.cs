using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace WpfControls.UI {
/*
Jordan is the only one allowed to edit this file.

How to use the SignatureBoxWrapper control:
	-Size must always 362,79 or scaled proportionally and tested.
	-Read instructions at the top of OpenPmsDentalBusiness\UI\SignatureBoxWrapper.cs
	-You must have the following lines in your Frm Load event:
			float scale=(float)VisualTreeHelper.GetDpi(this).DpiScaleX;
			signatureBoxWrapper.SetScaleAndZoom(scale,GetZoom());
*/
	///<summary>Read instructions at the top of OpenPmsDentalBusiness\UI\SignatureBoxWrapper.cs</summary>
	public partial class SignatureBoxWrapper:UserControl,IContentLook {
		///<summary>The namespace on this field is misleading. This is the winforms wrapper that's over in OpenPmsDentalBusiness.</summary>
		public OpenPmsDental.UI.SignatureBoxWrapper signatureBoxWrapper;
		///<summary>What this_Loaded has subscribed to the box: the handlers of SignatureChanged then.</summary>
		private EventHandler _signatureChangedForwarded;
		//private Window window;

		///<summary>A WPF/Xaml wrapper for the Winforms signature box wrapper</summary>
		public SignatureBoxWrapper() {
			//System.Windows.Forms.Integration.WindowsFormsHost.EnableWindowsFormsInterop();
			InitializeComponent();
			signatureBoxWrapper=new OpenPmsDental.UI.SignatureBoxWrapper();
			windowsFormsHost.Child = signatureBoxWrapper;
			ApplyLook();
			Loaded+=this_Loaded;
			UiUnload.CleanUpWhenGone(this,CleanUp);
			//System.Windows.Forms.Integration.WindowsFormsHost.EnableWindowsFormsInterop();
			//window.Content=this;
			//ElementHost.EnableModelessKeyboardInterop(window);
		}

		public event EventHandler SignatureChanged = null;

		///<summary>Today's frame of the box: the WinForms wrapper's background, which shows as the 1 px line around its signature box.</summary>
		public static readonly System.Drawing.Color ColorFramePinned=System.Drawing.SystemColors.ControlDark;

		void IContentLook.ApplyLook() {
			ApplyLook();
		}

		///<summary>UI-4c-2 (section 2.1 of the UI refresh plan: the border only, the signature is content): the frame around the box is an input's
		///outline, StrokeStrong (it was ControlDark), and the area behind it SurfaceRaised. Office content (ContentLook.IsPinned, the eForm fill
		///surface) keeps today's ControlDark frame and white. The ink, the signature, its picture (GetSigImage leaves the frame out) and its
		///validity do not change.</summary>
		private void ApplyLook() {
			bool isPinned=ContentLook.GetIsPinned(this);
			signatureBoxWrapper.BackColor=isPinned ? ColorFramePinned : CodeBase.UiTheme.StrokeStrong;
			if(isPinned) {
				grid.Background=Brushes.White;
				return;
			}
			grid.Background=UiLook.Brush(CodeBase.EnumUiColor.SurfaceRaised);
		}

		private void this_Loaded(object sender,RoutedEventArgs e) {
			//Events need to be here since if they are in the constructor, the event subscription in the hosting form of this control will fire after this one does (therefore making this event null). EX: The subscription event here will fire, with the event being null, then the one in FrmCommItem will fire, which will result in this event still being null.
			signatureBoxWrapper.SignatureChanged-=_signatureChangedForwarded;//Loaded can come more than once
			_signatureChangedForwarded=SignatureChanged;
			signatureBoxWrapper.SignatureChanged+=_signatureChangedForwarded;
			///Have tried and failed:
			//ElementHost.EnableModelessKeyboardInterop();//No window to pass in
			//Window.GetWindow();//Returns null whether passing in this, signatureBoxWrapper, windowsFormsHost, and can't cast the windowsFormsHost either.
			//Window.GetWindow((Window)windowsFormsHost);
			//System.Windows.Forms.Integration.WindowsFormsHost.EnableWindowsFormsInterop();//Doesn't seem to work
			///Creating a window and setting its content to this, or to the windowsFormsHost, and it doesn't work either.
			//window.Content=this;
			//ElementHost.EnableModelessKeyboardInterop(window);
			///Key up/down events also don't work either.
			
		}

		///<summary>Only when its window is gone: this ends the signature box, and with it a signature that is not saved yet.</summary>
		private void CleanUp() {
			signatureBoxWrapper.Dispose();
			windowsFormsHost.Child=null;
			if(this.IsEnabled) {
				//Nullifying content while disabled can invalidate the WindowsFormsHost handle, leading to errors.
				//Skipping this only causes a memory leak in Visual Studio.
				this.Content=null;
			}
		}

		///<summary>keyData should not be hashed.</summary>
		public void FillSignature(bool sigIsTopaz,string keyData,string signature) {
			signatureBoxWrapper.FillSignature(sigIsTopaz, keyData, signature);
		}

		///<summary>Gets a bitmap representation of the entire control. Used in printing.</summary>
		public BitmapImage GetBitmapImage(){
			System.Drawing.Bitmap bitmap=signatureBoxWrapper.GetSigImage();
			using System.Drawing.Graphics g=System.Drawing.Graphics.FromImage(bitmap);
			g.DrawRectangle(System.Drawing.Pens.SlateGray,0,0,bitmap.Width-1,bitmap.Height-1);
			BitmapImage bitmapImage=OpenPmsDental.Drawing.Graphics.ConvertBitmapToWpf(bitmap);
			g?.Dispose();
			bitmap?.Dispose();
			return bitmapImage;
		}

		///<summary>This can be used to determine whether the signature has changed since the control was created.  Or you can use the SignatureChanged event to track changes.</summary>
		public bool GetSigChanged(){
			return signatureBoxWrapper.GetSigChanged();
		}

		///<summary>This should NOT be used unless GetSigChanged returns true. keyData should not be hashed. Passes through to the WinForms box: a Topaz
		///box that shows a stored signature (FillSignature) and has not changed since returns that stored signature for the same key data without
		///asking the 32-bit helper; a changed Topaz box whose helper failed throws a Helper32Exception (S3a-14f, S3a-14g).</summary>
		public string GetSignature(string keyData) {
			return signatureBoxWrapper.GetSignature(keyData);
		}

		///<summary>Call before the record is written, for a box whose signature changed: throws what GetSignature would throw for a Topaz box whose
		///32-bit helper failed (a signature the helper lost), and changes nothing (S3a-14f; the WinForms box's CheckTopazSignatureReachable).</summary>
		public void CheckTopazSignatureReachable() {
			signatureBoxWrapper.CheckTopazSignatureReachable();
		}

		///<summary>True when the box shows a Topaz signature whose control lives in the 32-bit helper (the fallback path); false for the program's own
		///box and for Topaz's own control in the program's process (native first, S3a-14n). The WinForms box's IsTopazInHelper.</summary>
		public bool IsTopazInHelper() {
			return signatureBoxWrapper.IsTopazInHelper();
		}

		///<summary>This should NOT be used unless GetSigChanged returns true.</summary>
		public bool GetSigIsTopaz() {
			return signatureBoxWrapper.GetSigIsTopaz();
		}

		///<summary>If this is called externally, then the event SignatureChanged will also fire.</summary>
		public void ClearSignature() {
			signatureBoxWrapper.ClearSignature();
		}

		///<summary>Set to 1 to activate it to start accepting signatures.  Set to 0 to no longer accept input.  Should be called with a state of '0' in FormClosing events.</summary>
		public void SetTabletState(int v) {
			signatureBoxWrapper.SetTabletState(v);
		}

		public void SetScaleAndZoom(float scaleMS,float zoomLocal){
			signatureBoxWrapper.SetScaleAndZoom(scaleMS,zoomLocal);
		}

		///<summary>The user who signs in this box when it is not Security.CurUser, after a Change User. The E button stamps this user's name.
		///Passes through to the wrapped WinForms control.</summary>
		public OpenPmsDentalBusiness.Userod UserSig {
			get {
				return signatureBoxWrapper.UserSig;
			}
			set {
				signatureBoxWrapper.UserSig=value;
			}
		}

	}
}