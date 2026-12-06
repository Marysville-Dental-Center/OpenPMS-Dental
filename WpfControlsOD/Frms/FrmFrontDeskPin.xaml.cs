// API-1: a new PIN for the shared devices, shown once (docs/specs/openpms-api-mode.md, section 3.8): for the signed-in user from File > Get a new PIN
// for the shared devices, or (Security Admin) for another user from Front Desk Devices, PINs. The API makes the PIN; this window shows it until it
// closes and keeps it nowhere else: not in a message box, not on the clipboard, not in a log, and the window is excluded from screen capture.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What the PIN window knows before it asks for a PIN: whether the server offers it (NotServedMessage "" when it does), whether the person has a
	///PIN and since when, and the practice's time.</summary>
	public sealed class FrontDeskPinState {
		public string NotServedMessage { get; set; }="";
		public bool HasPin { get; set; }
		public DateTimeOffset? DateTimeSet { get; set; }
		public ApiPracticeTime PracticeTime { get; set; }=new ApiPracticeTime(TimeZoneInfo.Local,true);
	}

	///<summary>The PIN window's person and actions. IsSelf: the signed-in user's own PIN; otherwise an administrator's for Name. FuncPrepare (run on a
	///background thread when the window is shown; null: State is already known) reads the state; FuncAssign asks the API for the PIN.</summary>
	public sealed class FrontDeskPinWindowData {
		public bool IsSelf { get; set; }
		public string Name { get; set; }="";
		public string Address { get; set; }="";
		public FrontDeskPinState State { get; set; }=new FrontDeskPinState();
		public Func<FrontDeskPinState>? FuncPrepare { get; set; }
		public Func<FrontDeskNewPin>? FuncAssign { get; set; }

		///<summary>The signed-in user's own PIN window (File > Get a new PIN for the shared devices).</summary>
		public static FrontDeskPinWindowData ForSignedInUser() {
			FrontDeskPinWindowData frontDeskPinWindowData=new FrontDeskPinWindowData();
			frontDeskPinWindowData.IsSelf=true;
			frontDeskPinWindowData.Name=Security.CurUser?.UserName??"";
			frontDeskPinWindowData.Address=ApiConnection.GetAddress()?.ToString()??"";
			ApiFrontDesk apiFrontDesk=new ApiFrontDesk(ApiConnection.GetSession,ApiConnection.ETags);
			string address=frontDeskPinWindowData.Address;
			frontDeskPinWindowData.FuncPrepare=() => {
				FrontDeskPinState frontDeskPinState=new FrontDeskPinState();
				SystemCapabilities systemCapabilities=apiFrontDesk.GetCapabilities();
				frontDeskPinState.PracticeTime=ApiPracticeTime.FromName(systemCapabilities.TimeZone);
				if(!ApiRouting.IsServed(systemCapabilities,FrontDeskOperations.PinMeOperationIds)) {
					frontDeskPinState.NotServedMessage="The OpenPMS API at "+address+" does not offer PINs for the shared devices.";
					return frontDeskPinState;
				}
				GetFrontdeskPinMeResponse getFrontdeskPinMeResponse=apiFrontDesk.GetPinMe();
				frontDeskPinState.HasPin=getFrontdeskPinMeResponse.HasPin;
				frontDeskPinState.DateTimeSet=getFrontdeskPinMeResponse.DateTimeSet;
				return frontDeskPinState;
			};
			frontDeskPinWindowData.FuncAssign=apiFrontDesk.AssignPinMe;
			return frontDeskPinWindowData;
		}
	}

	///<summary>The PIN window (3.8): what the API says about the person's PIN, what a new one does, Get a new PIN, and the new PIN shown once in the
	///display font. While the call is in flight nothing can close the window or ask again.</summary>
	public partial class FrmFrontDeskPin:FrmODBase {
		private readonly FrontDeskPinWindowData _frontDeskPinWindowData;
		///<summary>The PIN while the window shows it; dropped when it closes.</summary>
		private FrontDeskNewPin? _frontDeskNewPin;
		private bool _isBusy;
		private bool _isReady;

		public FrmFrontDeskPin(FrontDeskPinWindowData frontDeskPinWindowData) {
			_frontDeskPinWindowData=frontDeskPinWindowData;
			InitializeComponent();
			Load+=FrmFrontDeskPin_Load;
			Shown+=FrmFrontDeskPin_Shown;
			FormClosing+=FrmFrontDeskPin_FormClosing;
			FormClosed+=FrmFrontDeskPin_FormClosed;
			PreviewKeyDown+=FrmFrontDeskPin_PreviewKeyDown;
		}

		private void FrmFrontDeskPin_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelPin.FontSize=UiTheme.FONT_SIZE_WPF_DISPLAY;
			labelPin.FontFamily=new System.Windows.Media.FontFamily(UiTheme.FONT_FAMILY_SEMIBOLD);
			if(_frontDeskPinWindowData.IsSelf) {
				labelExplain.Text="The OpenPMS API makes the PIN; nobody chooses it. It works on every shared device of the practice. A new PIN replaces "
					+"your old one at once, and your sessions on the shared devices end.";
			}
			else {
				Text="PIN for the Shared Devices: "+_frontDeskPinWindowData.Name;
				labelExplain.Text="The OpenPMS API makes the PIN; nobody chooses it. A new PIN replaces "+_frontDeskPinWindowData.Name+"'s old one at "
					+"once, and their sessions on the shared devices end. Give it to them in person.";
			}
			if(_frontDeskPinWindowData.FuncPrepare==null) {
				ShowState(_frontDeskPinWindowData.State);
			}
			else {
				labelState.Text="Asking the OpenPMS API...";
				labelState.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
				butGetPin.IsEnabled=false;
			}
		}

		private async void FrmFrontDeskPin_Shown(object? sender,EventArgs e) {
			try {
				ScreenCapture.Exclude(_formFrame);
				if(_frontDeskPinWindowData.FuncPrepare==null) {
					return;
				}
				Func<FrontDeskPinState> funcPrepare=_frontDeskPinWindowData.FuncPrepare;
				_isBusy=true;
				FrontDeskPinState frontDeskPinState=await System.Threading.Tasks.Task.Run(funcPrepare);
				_isBusy=false;
				ShowState(frontDeskPinState);
			}
			catch(ApiException ex) {
				_isBusy=false;
				ShowProblem(FrontDeskMessages.Get(ex,"PIN",_frontDeskPinWindowData.Address));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_isBusy=false;
				ApiLog.Write("The PIN window could not ask the OpenPMS API: "+ex.GetType().Name);
				ShowProblem("The OpenPMS API could not be asked: "+ex.Message);
			}
		}

		///<summary>The state before a PIN is made (the gallery shows the states this way).</summary>
		public void ShowState(FrontDeskPinState frontDeskPinState) {
			_frontDeskPinWindowData.State=frontDeskPinState;
			if(frontDeskPinState.NotServedMessage!="") {
				ShowProblem(frontDeskPinState.NotServedMessage);
				return;
			}
			labelState.Text=FrontDeskText.GetPinState(_frontDeskPinWindowData.IsSelf,_frontDeskPinWindowData.Name,frontDeskPinState.HasPin,
				frontDeskPinState.DateTimeSet,frontDeskPinState.PracticeTime);
			labelState.ColorText=UiTheme.GetColorWpf(EnumUiColor.Text);
			butGetPin.IsEnabled=true;
			_isReady=true;
		}

		private void ShowProblem(string message) {
			labelState.Text=message;
			labelState.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			butGetPin.IsEnabled=false;
			_isReady=false;
		}

		///<summary>Shows the new PIN, once, in place of the explanation and the button.</summary>
		public void ShowPin(FrontDeskNewPin frontDeskNewPin) {
			_frontDeskNewPin=frontDeskNewPin;
			labelExplain.Visible=false;
			butGetPin.Visible=false;
			labelState.Text=_frontDeskPinWindowData.IsSelf ? "Your new PIN for the shared devices:" : _frontDeskPinWindowData.Name+"'s new PIN for the shared devices:";
			labelState.ColorText=UiTheme.GetColorWpf(EnumUiColor.Text);
			labelPin.Text=frontDeskNewPin.GetPinGrouped();
			labelPin.Visible=true;
			labelPinNote.Text=_frontDeskPinWindowData.IsSelf ? "Memorise this PIN now. It will not be shown again, and Open PMS does not keep it."
				: "Give it to "+_frontDeskPinWindowData.Name+" in person. It will not be shown again, and Open PMS does not keep it.";
			labelPinNote.Visible=true;
		}

		private async void butGetPin_Click(object? sender,EventArgs e) {
			if(_isBusy || !_isReady || _frontDeskNewPin!=null || _frontDeskPinWindowData.FuncAssign==null) {
				return;
			}
			if(_frontDeskPinWindowData.State.HasPin) {
				string question=_frontDeskPinWindowData.IsSelf ? "Get a new PIN? Your current PIN stops working at once, and your sessions on the shared devices end."
					: "Get a new PIN for "+_frontDeskPinWindowData.Name+"? Their current PIN stops working at once, and their sessions on the shared devices end.";
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,question)) {
					return;
				}
			}
			Func<FrontDeskNewPin> funcAssign=_frontDeskPinWindowData.FuncAssign;
			try {
				SetBusy(true);
				FrontDeskNewPin frontDeskNewPin=await System.Threading.Tasks.Task.Run(funcAssign);
				SetBusy(false);
				ShowPin(frontDeskNewPin);
			}
			catch(ApiException ex) {
				SetBusy(false);
				MsgBox.Show(this,FrontDeskMessages.GetForNewPin(ex,_frontDeskPinWindowData.Address));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				SetBusy(false);
				ApiLog.Write("Get a new PIN failed: "+ex.GetType().Name);
				MsgBox.Show(this,"No new PIN was shown: "+ex.Message);
			}
		}

		///<summary>While the call is in flight: no second call, no closing (a PIN nobody sees would replace the old one).</summary>
		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			butGetPin.IsEnabled=!isBusy;
			butClose.IsEnabled=!isBusy;
			labelState.Text=isBusy ? "Asking the OpenPMS API for a new PIN..." : labelState.Text;
		}

		private void FrmFrontDeskPin_FormClosing(object? sender,CancelEventArgs e) {
			if(_isBusy) {
				e.Cancel=true;
			}
		}

		private void FrmFrontDeskPin_FormClosed(object? sender,EventArgs e) {
			labelPin.Text="";
			_frontDeskNewPin=null;
		}

		private void FrmFrontDeskPin_PreviewKeyDown(object sender,KeyEventArgs e) {
			//No copy command: the PIN is never put on the clipboard by the program.
			if(e.Key==Key.C && (Keyboard.Modifiers & ModifierKeys.Control)!=0) {
				e.Handled=true;
				return;
			}
			if(butGetPin.Visible && butGetPin.IsAltKey(Key.G,e)) {
				butGetPin_Click(this,new EventArgs());
			}
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,new EventArgs());
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			if(_isBusy) {
				return;
			}
			Close();
		}
	}

	///<summary>Keeps a window that shows a secret once (a new PIN, an enroll code) out of screenshots, screen sharing and recorded screens
	///(SetWindowDisplayAffinity, WDA_EXCLUDEFROMCAPTURE, Windows 10 2004 and later). The gallery draws off screen and is not affected.</summary>
	public static class ScreenCapture {
		private const uint WDA_EXCLUDEFROMCAPTURE=0x11;

		public static void Exclude(System.Windows.Forms.Form? form) {
			if(form==null) {
				return;
			}
			try {
				if(!NativeMethods.SetWindowDisplayAffinity(form.Handle,WDA_EXCLUDEFROMCAPTURE)) {
					ApiLog.Write("The window could not be excluded from screen capture (error "+System.Runtime.InteropServices.Marshal.GetLastWin32Error()+").");
				}
			}
			catch(Exception ex) when(ex is EntryPointNotFoundException || ex is DllNotFoundException) {
				ApiLog.Write("The window could not be excluded from screen capture: "+ex.GetType().Name);
			}
		}

		private static class NativeMethods {
			[System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)]
			[System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
			[return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
			internal static extern bool SetWindowDisplayAffinity(IntPtr hWnd,uint dwAffinity);
		}
	}
}
