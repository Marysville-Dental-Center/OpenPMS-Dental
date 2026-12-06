// API-1: New device in Front Desk Devices (docs/specs/openpms-api-mode.md, section 3.8): a one-time enroll code, with the new device's optional name,
// roles and clinic, shown once in the display font with its expiry. The tablet enrolls itself with it. Treated as a PIN is: not in a message box,
// not on the clipboard, not in a log, the window excluded from screen capture.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>New device (3.8). funcCreate asks the API for the code (on a background thread).</summary>
	public partial class FrmFrontDeskEnroll:FrmODBase {
		private readonly FrontDeskWindowData _frontDeskWindowData;
		private readonly ApiPracticeTime _apiPracticeTime;
		private readonly Func<string?,long?,List<string>,FrontDeskEnrollCode> _funcCreate;
		private bool _isBusy;
		private bool _isShown;

		public FrmFrontDeskEnroll(FrontDeskWindowData frontDeskWindowData,ApiPracticeTime apiPracticeTime,
			Func<string?,long?,List<string>,FrontDeskEnrollCode> funcCreate)
		{
			_frontDeskWindowData=frontDeskWindowData;
			_apiPracticeTime=apiPracticeTime;
			_funcCreate=funcCreate;
			InitializeComponent();
			Load+=FrmFrontDeskEnroll_Load;
			Shown+=(sender,e) => ScreenCapture.Exclude(_formFrame);
			FormClosing+=FrmFrontDeskEnroll_FormClosing;
			FormClosed+=(sender,e) => labelCode.Text="";
			PreviewKeyDown+=FrmFrontDeskEnroll_PreviewKeyDown;
		}

		private void FrmFrontDeskEnroll_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelCode.FontSize=UiTheme.FONT_SIZE_WPF_DISPLAY;
			labelCode.FontFamily=new System.Windows.Media.FontFamily(UiTheme.FONT_FAMILY_SEMIBOLD);
			labelCodeNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			checkStaffSessions.Checked=true;
			checkCheckIn.Checked=true;
			if(_frontDeskWindowData.HasClinics) {
				comboClinic.Items.Add("None",null);
				foreach(FrontDeskChoice frontDeskChoice in _frontDeskWindowData.ListClinics) {
					comboClinic.Items.Add(frontDeskChoice.Name,frontDeskChoice);
				}
				comboClinic.SelectedIndex=0;
			}
			else {
				//With clinics off there is no clinic row: the window ends under the roles.
				labelClinic.Visible=false;
				comboClinic.Visible=false;
				Height-=27;
			}
		}

		///<summary>Shows the code, once, in place of the inputs (the gallery shows the state this way).</summary>
		public void ShowCode(FrontDeskEnrollCode frontDeskEnrollCode) {
			_isShown=true;
			foreach(System.Windows.FrameworkElement frameworkElement in new System.Windows.FrameworkElement[] { labelIntro,labelName,textName,labelRoles,
				checkStaffSessions,checkCheckIn,labelClinic,comboClinic,butGetCode })
			{
				frameworkElement.Visibility=System.Windows.Visibility.Collapsed;
			}
			if(!_frontDeskWindowData.HasClinics) {
				//The window is a row shorter without clinics: the code and its lines move up by half a row each way.
				labelCode.Margin=new System.Windows.Thickness(8,8,0,0);
				labelExpiry.Margin=new System.Windows.Thickness(8,64,0,0);
				labelCodeNote.Margin=new System.Windows.Thickness(8,86,0,0);
			}
			labelCode.Text=frontDeskEnrollCode.Code;
			labelCode.Visible=true;
			labelExpiry.Text="Expires at "+_apiPracticeTime.FormatTime(frontDeskEnrollCode.ExpiresAt)+", "+frontDeskEnrollCode.GetLifetimeText()+".";
			labelExpiry.Visible=true;
			labelCodeNote.Text="Type this code on the tablet. It works once and will not be shown again.";
			labelCodeNote.Visible=true;
		}

		private async void butGetCode_Click(object? sender,EventArgs e) {
			if(_isBusy || _isShown) {
				return;
			}
			List<string> listRoles=new List<string>();
			if(checkStaffSessions.Checked==true) {
				listRoles.Add("StaffSessions");
			}
			if(checkCheckIn.Checked==true) {
				listRoles.Add("CheckIn");
			}
			if(listRoles.Count==0) {
				MsgBox.Show(this,"Choose at least one role for the new device.");
				return;
			}
			string? name=textName.Text.Trim()=="" ? null : textName.Text.Trim();
			long? clinicNum=null;
			if(_frontDeskWindowData.HasClinics && comboClinic.SelectedItem is FrontDeskChoice frontDeskChoice) {
				clinicNum=frontDeskChoice.Num;
			}
			try {
				SetBusy(true);
				FrontDeskEnrollCode frontDeskEnrollCode=await System.Threading.Tasks.Task.Run(() => _funcCreate(name,clinicNum,listRoles));
				SetBusy(false);
				ShowCode(frontDeskEnrollCode);
			}
			catch(ApiException ex) {
				SetBusy(false);
				MsgBox.Show(this,FrontDeskMessages.Get(ex,"device",_frontDeskWindowData.Address));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				SetBusy(false);
				ApiLog.Write("New device: the enroll code failed: "+ex.GetType().Name);
				MsgBox.Show(this,"No code was made: "+ex.Message);
			}
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			butGetCode.IsEnabled=!isBusy;
			butClose.IsEnabled=!isBusy;
		}

		private void FrmFrontDeskEnroll_FormClosing(object? sender,CancelEventArgs e) {
			if(_isBusy) {
				e.Cancel=true;
			}
		}

		private void FrmFrontDeskEnroll_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(_isShown && e.Key==Key.C && (Keyboard.Modifiers & ModifierKeys.Control)!=0) {
				e.Handled=true;
				return;
			}
			if(!_isShown && butGetCode.IsAltKey(Key.G,e)) {
				butGetCode_Click(this,new EventArgs());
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
}
