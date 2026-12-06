// API-1: a shared device's name, roles and clinic (docs/specs/openpms-api-mode.md, section 3.8). The window only collects the change; Front Desk
// Devices sends it (updateFrontdeskDevice, only the fields that changed, with the device's ETag). A role the API no longer offers (TimeClock) that the
// device has is kept.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>Edit Shared Device (3.8): name, roles, clinic (when clinics are on). Change is set when OK is clicked with something changed.</summary>
	public partial class FrmFrontDeskDeviceEdit:FrmODBase {
		private readonly FrontdeskDevice _frontdeskDevice;
		private readonly FrontDeskWindowData _frontDeskWindowData;
		public FrontDeskDeviceChange? Change { get; private set; }

		public FrmFrontDeskDeviceEdit(FrontdeskDevice frontdeskDevice,FrontDeskWindowData frontDeskWindowData) {
			_frontdeskDevice=frontdeskDevice;
			_frontDeskWindowData=frontDeskWindowData;
			InitializeComponent();
			Load+=FrmFrontDeskDeviceEdit_Load;
			PreviewKeyDown+=FrmFrontDeskDeviceEdit_PreviewKeyDown;
		}

		private void FrmFrontDeskDeviceEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			textName.Text=_frontdeskDevice.Name;
			checkStaffSessions.Checked=_frontdeskDevice.Roles.Contains("StaffSessions");
			checkCheckIn.Checked=_frontdeskDevice.Roles.Contains("CheckIn");
			if(_frontDeskWindowData.HasClinics) {
				comboClinic.Items.Add("None",null);
				comboClinic.SelectedIndex=0;
				foreach(FrontDeskChoice frontDeskChoice in _frontDeskWindowData.ListClinics) {
					int index=comboClinic.Items.Add(frontDeskChoice.Name,frontDeskChoice);
					if(frontDeskChoice.Num==_frontdeskDevice.ClinicNum) {
						comboClinic.SelectedIndex=index;
					}
				}
				if(_frontdeskDevice.ClinicNum>0 && !_frontDeskWindowData.ListClinics.Any(x => x.Num==_frontdeskDevice.ClinicNum)) {
					//A clinic this user does not see: listed by its number, so the device keeps it unless the user picks another.
					FrontDeskChoice frontDeskChoiceOther=new FrontDeskChoice(_frontdeskDevice.ClinicNum.Value,
						FrontDeskText.GetClinic(_frontdeskDevice.ClinicNum,_frontDeskWindowData.ListClinics));
					comboClinic.SelectedIndex=comboClinic.Items.Add(frontDeskChoiceOther.Name,frontDeskChoiceOther);
				}
			}
			else {
				labelClinic.Visible=false;
				comboClinic.Visible=false;
				Height-=27;
			}
		}

		private void FrmFrontDeskDeviceEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private void butOK_Click(object? sender,EventArgs e) {
			if(textName.Text.Trim()=="") {
				MsgBox.Show(this,"A device needs a name.");
				return;
			}
			long? clinicNum=comboClinic.SelectedItem is FrontDeskChoice frontDeskChoice ? (long?)frontDeskChoice.Num : null;
			FrontDeskDeviceChange frontDeskDeviceChange=FrontDeskDeviceChange.Get(_frontdeskDevice,textName.Text,checkStaffSessions.Checked==true,
				checkCheckIn.Checked==true,_frontDeskWindowData.HasClinics,clinicNum);
			Change=frontDeskDeviceChange.IsEmpty ? null : frontDeskDeviceChange;
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
