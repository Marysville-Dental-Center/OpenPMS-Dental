using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using CodeBase;
using ImagingDeviceManager;

namespace OpenDentalImaging {
	public partial class FormImagingDeviceEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public ImagingDevice ImagingDeviceCur;

		public FormImagingDeviceEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ImagingDevice>(textDescription,nameof(ImagingDevice.Description));
			_textLimits.Set<ImagingDevice>(textComputerName,nameof(ImagingDevice.ComputerName));
			Lan.F(this);
		}

		private void FormImagingDeviceEdit_Load(object sender, EventArgs e){
			textDescription.Text=ImagingDeviceCur.Description;
			textComputerName.Text=ImagingDeviceCur.ComputerName;
			if(ImagingDeviceCur.DeviceType.In(EnumImgDeviceType.TwainRadiograph,EnumImgDeviceType.XDR)){
				radioTwain.Checked=true;
			}
			if(ImagingDeviceCur.DeviceType==EnumImgDeviceType.TwainMulti){
				radioTwainMulti.Checked=true;
			}
			comboTwainName.Text=ImagingDeviceCur.TwainName;
			checkShowTwainUI.Checked=ImagingDeviceCur.ShowTwainUI;
		}

		private void butThis_Click(object sender,EventArgs e) {
			textComputerName.Text=ODEnvironment.MachineName;
		}

		private void comboTwainName_DropDown(object sender,EventArgs e) {
			try {
				Twain.ActivateEZTwain();
			}
			catch {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"EzTwain4.dll not found.  Please run the setup file in your images folder.");
				return;
			}
			comboTwainName.Items.Clear();
			//Native first (S3b-8, decision 23): the sources of this program's own TWAIN data source manager, then those only the 32-bit one lists,
			//which run in the 32-bit helper and are stored with the marker " (32-bit TWAIN)" (TwainSourceChoice), so the choice records its DSM.
			string errorText;
			Cursor=Cursors.WaitCursor;
			List<ImagingDeviceManager.Helper32.TwainSourceEntry> listSources=ImagingCapture.Session.TwainCaptureSessions.ListSources(out errorText);
			Cursor=Cursors.Default;
			foreach(ImagingDeviceManager.Helper32.TwainSourceEntry twainSourceEntry in listSources) {
				comboTwainName.Items.Add(twainSourceEntry.StoredText);
			}
		}

		///<summary>Test capture (ImagingCapture): a test image of a phantom for this device, its measurements and the verification record. It
		///runs for the saved row, because the record is tied to the ImagingDeviceNum and the TWAIN source.</summary>
		private void butTestCapture_Click(object sender,EventArgs e) {
			if(ImagingDeviceCur.IsNew || comboTwainName.Text!=ImagingDeviceCur.TwainName) {
				MsgBox.Show(this,"Save the device first, so that the test uses its saved TWAIN source.");
				return;
			}
			ImagingCapture.UI.FrmTestCapture frmTestCapture=new ImagingCapture.UI.FrmTestCapture(ImagingDeviceCur);
			frmTestCapture.ShowDialog();
		}

		///<summary>Capture settings (ImagingCapture): this computer's capture.ini for this device, with the gated keys that change only there (Setup
		///permission, logged with the settings hash). It runs for the saved row, because capture.ini's [Device.N] is keyed by ImagingDeviceNum.</summary>
		private void butCaptureSettings_Click(object sender,EventArgs e) {
			if(ImagingDeviceCur.IsNew) {
				MsgBox.Show(this,"Save the device first.");
				return;
			}
			ImagingCapture.UI.FrmCaptureSettings.ShowForDevice(ImagingDeviceCur);
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(ImagingDeviceCur.IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")){
				return;
			}
			if(!SetupListsL.TrySave(() => ImagingDevices.Delete(ImagingDeviceCur.ImagingDeviceNum))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text==""){
				MsgBox.Show(this,"Please enter a description.");
				return;
			}
			ImagingDevice imagingDeviceOld=SetupListsL.Copy(ImagingDeviceCur);//Nothing else in this window changes it.
			ImagingDeviceCur.Description=textDescription.Text;
			ImagingDeviceCur.ComputerName=textComputerName.Text;
			ImagingDeviceCur.DeviceType=EnumImgDeviceType.TwainRadiograph;
			if(radioTwainMulti.Checked){
				ImagingDeviceCur.DeviceType=EnumImgDeviceType.TwainMulti;
			}
			ImagingDeviceCur.TwainName=comboTwainName.Text;
			ImagingDeviceCur.ShowTwainUI=checkShowTwainUI.Checked;
			bool isSaved=SetupListsL.TrySave(() => {
				if(ImagingDeviceCur.IsNew){
					ImagingDevices.Insert(ImagingDeviceCur);
				}
				else{
					ImagingDevices.Update(ImagingDeviceCur,imagingDeviceOld);
				}
			},ImagingDeviceCur,imagingDeviceOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}