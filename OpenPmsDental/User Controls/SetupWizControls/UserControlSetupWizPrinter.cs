using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Drawing.Printing;
using CodeBase;

namespace OpenPmsDental.User_Controls.SetupWizard {
	public partial class UserControlSetupWizPrinter:SetupWizControl {
		///<summary>The pictures of the information labels' list by index (UI-9b-3, docs/port-notes/UI-9b.md, section 4): 0 an information label as icons, 16 px
		///as the old list; a label draws its picture at its own size.</summary>
		public static readonly OpenPmsDental.UI.EnumIcons[] ArrayIconsImageList=new OpenPmsDental.UI.EnumIcons[] { OpenPmsDental.UI.EnumIcons.Info };
		private ImageList _imageListInfo;


		public UserControlSetupWizPrinter() {
			InitializeComponent();
			_imageListInfo=OpenPmsDental.UI.IconLibrary.GetImageList(ArrayIconsImageList,16);//UI-9b-3
			foreach(Label label in new Label[] { labelInfoResolution,labelInfoDuplex,labelInfoCompression }) {
				label.ImageList=_imageListInfo;
			}
			Disposed+=(sender,e) => _imageListInfo?.Dispose();
			OnControlDone+=ControlDone;
			OnControlValidated+=ControlValidated;
		}

		private void UserControlSetupWizPrinter_Load(object sender,EventArgs e) {
			FillControls();
		}

		private void FillControls() {
			checkSimple.Checked=PrefC.GetBool(PrefName.EasyHidePrinters);
			IsDone=true;
			SetSimple();
			SetControls(groupPrinter);
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				labelTPandPerio.Text=Lan.g("FormSetupWizard","Treatment Plans");
			}
			checkScanDocSelectSource.Checked=ComputerPrefs.LocalComputer.ScanDocSelectSource;
			if(ComputerPrefs.LocalComputer.ScanDocShowOptions) {
				radioScanDocShowOptions.Checked=true;
				radioScanDocUseOptionsBelow.Checked=false;
				groupScanningOptions.Enabled=false;
			}
			else {
				radioScanDocShowOptions.Checked=false;
				radioScanDocUseOptionsBelow.Checked=true;
				groupScanningOptions.Enabled=true;
			}
			checkScanDocDuplex.Checked=ComputerPrefs.LocalComputer.ScanDocDuplex;
			checkScanDocGrayscale.Checked=ComputerPrefs.LocalComputer.ScanDocGrayscale;
			textScanDocResolution.Text=ComputerPrefs.LocalComputer.ScanDocResolution.ToString();
			textScanDocQuality.Text=ComputerPrefs.LocalComputer.ScanDocQuality.ToString();
		}

		///<summary>recursive</summary>
		private void SetControls(Control c) {
			foreach(Control control in c.Controls) {
				SetControls(control);
				if(control==checkSimple) {
					continue;
				}
				if(control.GetType()==typeof(ComboBox)) {
					FillCombo((ComboBox)control);
				}
				if(control.GetType()==typeof(UI.CheckBox)) {
					FillCheck((UI.CheckBox)control);
				}
			}
		}

		private void FillCombo(ComboBox combo) {
			PrintSituation sit = GetSit(combo);
			Printer printerForSit = Printers.GetForSit(sit);
			string printerName = "";
			if(printerForSit!=null) {
				printerName=printerForSit.PrinterName;
			}
			combo.Items.Clear();
			if(combo==comboDefault) {
				combo.Items.Add(Lan.g("FormSetupWizard","Windows default"));
			}
			else {
				combo.Items.Add(Lan.g("FormSetupWizard","default"));
			}
			for(int i = 0;i<PrinterSettings.InstalledPrinters.Count;i++) {
				combo.Items.Add(PrinterSettings.InstalledPrinters[i]);
				if(printerName==PrinterSettings.InstalledPrinters[i]) {
					combo.SelectedIndex=i+1;
				}
			}
			if(combo.SelectedIndex==-1) {
				combo.SelectedIndex=0;
			}
		}

		private void FillCheck(UI.CheckBox check) {
			PrintSituation sit = GetSit(check);
			Printer printerForSit = Printers.GetForSit(sit);
			if(printerForSit==null) {
				check.Checked=false;
				return;
			}
			check.Checked=printerForSit.DisplayPrompt;
		}

		private PrintSituation GetSit(Control contr) {
			PrintSituation sit = PrintSituation.Default;
			switch(contr.Name) {
				default:
					MessageBox.Show("error. "+contr.Name);
					break;
				case "comboDefault":
				case "checkDefault":
					sit=PrintSituation.Default;
					break;
				case "comboAppointments":
				case "checkAppointments":
					sit=PrintSituation.Appointments;
					break;
				case "comboClaim":
				case "checkClaim":
					sit=PrintSituation.Claim;
					break;
				case "comboLabelSheet":
				case "checkLabelSheet":
					sit=PrintSituation.LabelSheet;
					break;
				case "comboLabelSingle":
				case "checkLabelSingle":
					sit=PrintSituation.LabelSingle;
					break;
				case "comboPostcard":
				case "checkPostcard":
					sit=PrintSituation.Postcard;
					break;
				case "comboRx":
				case "checkRx":
					sit=PrintSituation.Rx;
					break;
				case "comboRxControlled":
				case "checkRxControlled":
					sit=PrintSituation.RxControlled;
					break;
				case "comboRxMulti":
				case "checkRxMulti":
					sit=PrintSituation.RxMulti;
					break;
				case "comboStatement":
				case "checkStatement":
					sit=PrintSituation.Statement;
					break;
				case "comboTPPerio":
				case "checkTPPerio":
					sit=PrintSituation.TPPerio;
					break;
				case "comboReceipt":
				case "checkReceipt":
					sit=PrintSituation.Receipt;
					break;
			}
			return sit;
		}

		///<summary>Sets the simple hide based on the status of the checkbox</summary>
		private void SetSimple() {
			panelSimple.Visible=!checkSimple.Checked;
		}

		private void checkSimple_Click(object sender,System.EventArgs e) {
			SetSimple();
		}

		private void labelInfoCompression_Click(object sender,EventArgs e) {
			MsgBox.Show("FormSetupWizard","Enter a percentage between 0 and 100. Enter 100 for no compression. A typical setting is 40%.");
		}

		private void labelInfoDuplex_Click(object sender,EventArgs e) {
			MsgBox.Show("FormSetupWizard","If this setting causes your scanner to malfunction, use the 'Show Scanner Options Window' instead.");
		}

		private void labelInfoResolution_Click(object sender,EventArgs e) {
			MsgBox.Show("FormSetupWizard","Enter a dpi value between 50 and 1000. A typical setting is 150 dpi.");
		}

		private void butSetScanner_Click(object sender,EventArgs e) {
			try {
				ImagingDeviceManager.Twain.ActivateEZTwain();
			}
			catch {
				MsgBox.Show(this,"EzTwain4.dll not found.  Please run the setup file in your images folder.");
				return;
			}
			ImagingDeviceManager.EZTwain.SelectImageSource(this.Handle);
		}

		private void radioScanDocShowOptions_CheckedChanged(object sender,EventArgs e) {
			if(radioScanDocShowOptions.Checked) {
				groupScanningOptions.Enabled=false;
			}
			else {
				groupScanningOptions.Enabled=true;
			}
		}

		private void butAdvanced_Click(object sender,EventArgs e) {
			using FormImagingSetup FormIS=new FormImagingSetup();
			FormIS.ShowDialog();
			FillControls();
		}

		private new bool ControlValidated(object sender,EventArgs e) {
			if(!textScanDocQuality.IsValid() || !textScanDocResolution.IsValid()) {
				MsgBox.Show("FormSetupWizard","Please fix data entry errors first.");
				return false;
			}
			if(textScanDocQuality.Text=="100"
				|| (radioScanDocUseOptionsBelow.Checked && PIn.Int(textScanDocResolution.Text)>300)) 
			{
				if(!MsgBox.Show("FormSetupWizard",MsgBoxButtons.YesNo,"With the provided scanner compression settings, the file created may be extremely large. "
					+" Would you like to continue?")) {
					return false;
				}
			}
			if(checkSimple.Checked && !PrefC.GetBool(PrefName.EasyHidePrinters)) {
				//if user clicked the simple option
				if(!MsgBox.Show("FormSetupWizard",MsgBoxButtons.YesNo,"Warning! You have selected the easy view option for printers.  This will clear all printing preferences for all computers.  Are you sure you wish to continue?")) {
					return false;
				}
			}
			return true;
		}

		///<summary>The simple interface on or off. Through the OpenPMS API (MA-ROUTE-1) with its preference, in one call; else ControlDone saves the preference.
		///</summary>
		private void SetSimple(bool isSimple,string compName,string printerName) {
			bool isDone=false;
			if(!SetupSaveL.TrySave(() => isDone=Printers.SetSimpleThroughApi(isSimple,compName,printerName))) {
				IsSaveRefused=true;
				return;
			}
			if(isDone) {
				Cache.Refresh(InvalidType.Prefs);
				return;
			}
			Printers.ClearAll();
			Printers.RefreshCache();
			Printers.PutForSit(PrintSituation.Default,compName,printerName,true);
		}

		private void ControlDone(object sender,EventArgs e) {
			string compName=ODEnvironment.MachineName;
			if(checkSimple.Checked && !PrefC.GetBool(PrefName.EasyHidePrinters)) {
				string printerName = "";
				if(comboDefault.SelectedIndex==0) {
					printerName="";
				}
				else {
					printerName=PrinterSettings.InstalledPrinters[comboDefault.SelectedIndex-1];
				}
				SetSimple(isSimple:true,compName,printerName);
			}
			else for(int i = 0;i<Enum.GetValues(typeof(PrintSituation)).Length;i++) {
				//loop through each printSituation
				string printerName = "";
				bool isChecked = false;
				//PrintSituation sit=PrintSituation.Default;
				//first: main Default, since not in panel Simple
				if(i==0) {//printSituation.Default
					if(comboDefault.SelectedIndex==0) {
						printerName="";
					}
					else {
						printerName=PrinterSettings.InstalledPrinters[comboDefault.SelectedIndex-1];
					}
				}
				foreach(Control control in panelSimple.Controls) {
					if(control.GetType()!=typeof(ComboBox)//skip anything but comboBoxes and CheckBoxes
						&& control.GetType()!=typeof(UI.CheckBox)) {
						continue;
					}
					//so only two controls out of all will be used in each Enum loop
					if(GetSit(control)!=(PrintSituation)i) {
						continue;
					}
					if(control.GetType()==typeof(ComboBox)) {
						if(((ComboBox)control).SelectedIndex==0) {
							printerName="";
						}
						else {
							printerName=PrinterSettings.InstalledPrinters[((ComboBox)control).SelectedIndex-1];
						}
					}
					else {//checkBox
						isChecked=((UI.CheckBox)control).Checked;
					}
				}
				if(!SetupSaveL.TrySave(() => Printers.PutForSit((PrintSituation)i,compName,printerName,isChecked))) {
					IsSaveRefused=true;
					break;//refused for one, refused for all: said once
				}
			}
			if(!IsSaveRefused && !checkSimple.Checked && PrefC.GetBool(PrefName.EasyHidePrinters) && !OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.IsDirect()) {
				SetSimple(isSimple:false,compName,"");
			}
			DataValid.SetInvalid(InvalidType.Computers);
			if(OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.IsDirect() && checkSimple.Checked!=PrefC.GetBool(PrefName.EasyHidePrinters)) {
				Prefs.UpdateBool(PrefName.EasyHidePrinters,checkSimple.Checked);
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			Printers.RefreshCache();//the other computers don't care
			ComputerPrefs.LocalComputer.ScanDocSelectSource=checkScanDocSelectSource.Checked;
			ComputerPrefs.LocalComputer.ScanDocShowOptions=radioScanDocShowOptions.Checked;
			ComputerPrefs.LocalComputer.ScanDocDuplex=checkScanDocDuplex.Checked;
			ComputerPrefs.LocalComputer.ScanDocGrayscale=checkScanDocGrayscale.Checked;
			ComputerPrefs.LocalComputer.ScanDocResolution=PIn.Int(textScanDocResolution.Text);
			ComputerPrefs.LocalComputer.ScanDocQuality=PIn.Byte(textScanDocQuality.Text);
			ComputerPrefs.Update(ComputerPrefs.LocalComputer);
			DataValid.SetInvalid(InvalidType.Prefs);
		}
	}
}
