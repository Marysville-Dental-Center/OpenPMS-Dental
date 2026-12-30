using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using CodeBase;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormComputers : FormODBase {
		//private Programs Programs=new Programs();
		private bool _changed;

		///<summary></summary>
		public FormComputers(){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormComputers_Load(object sender, System.EventArgs e) {
			FillList();
			if(!Security.IsAuthorized(EnumPermType.GraphicsEdit,suppressMessage:true)) {
				butSetSimpleGraphics.Enabled=false;
			}
		}

		private void FillList(){
			Computers.RefreshCache();
			listComputer.Items.Clear();
			//Database Server----------------------------------------------------------		
			List<string> listServiceInfos=Computers.GetServiceInfo();
			textName.Text=OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.SetupLists) ? listServiceInfos[2] : MiscData.GetODServer();//server name
			textService.Text=(listServiceInfos[0].ToString());//service name
			textVersion.Text=(listServiceInfos[3].ToString());//service version
			textServComment.Text=(listServiceInfos[1].ToString());//service comment
			//workstation--------------------------------------------------------------
			textCurComp.Text=ODEnvironment.MachineName.ToUpper();//current computer name
			listComputer.Items.AddList(Computers.GetDeepCopy(),x => x.CompName); //+" ("+x.PrinterName+")";
		}

		private void listComputer_MouseDoubleClick(object sender,MouseEventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.GraphicsEdit)) {
				return;
			}
			string computerName=listComputer.GetSelected<Computer>().CompName;
			ComputerPref computerPref=null;
			if(!OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.SetupLists)) {
				computerPref=ComputerPrefs.GetForComputer(computerName);
			}
			else if(!OpenPmsDental.UI.ApiListWindow.TryRead(this,() => computerPref=ComputerPrefs.GetForComputer(computerName))) {//RD-9
				return;
			}
			using FormGraphics formGraphics=new FormGraphics();
			formGraphics.ComputerPrefCur=computerPref;
			formGraphics.ShowDialog();
		}

		///<summary>Set graphics for selected computer to simple.  Makes audit log entry.</summary>
		private void butSetSimpleGraphics_Click(object sender,EventArgs e) {
			if(listComputer.SelectedIndex==-1) {
				MsgBox.Show(this,"You must select a computer name first.");
				return;
			}
			if(!SetupSaveL.TrySave(() => ComputerPrefs.SetToSimpleGraphics(listComputer.GetSelected<Computer>().CompName))) {
				return;
			}
			MsgBox.Show(this,"Done.");
			if(!OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.IsDirect()) {
				return;//logged by the OpenPMS API
			}
			SecurityLogs.MakeLogEntry(EnumPermType.GraphicsEdit,0,"Set the graphics for computer "+listComputer.GetSelected<Computer>().CompName+" to simple");
		}

		///<summary>Reset zoom for selected computer. Makes audit log entry.</summary>
		private void butResetZoom_Click(object sender,EventArgs e) {
			if(listComputer.SelectedIndex==-1) {
				MsgBox.Show(this,"You must select a computer name first.");
				return;
			}
			if(!SetupSaveL.TrySave(() => ComputerPrefs.ResetZoom(listComputer.GetSelected<Computer>().CompName))) {
				return;
			}
			MsgBox.Show(this,"Done.");
			if(!OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.IsDirect()) {
				return;//logged by the OpenPMS API
			}
			SecurityLogs.MakeLogEntry(EnumPermType.GraphicsEdit,0,"Reset zoom for computer "+listComputer.GetSelected<Computer>().CompName+" to 0.");
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(listComputer.SelectedIndex==-1) {
				return;
			}
			if(!SetupSaveL.TrySave(() => Computers.Delete(listComputer.GetSelected<Computer>()))) {
				return;
			}
			_changed=true;
			FillList();
		}

		private void FormComputers_Closing(object sender, System.ComponentModel.CancelEventArgs e) {
			if(_changed){
				DataValid.SetInvalid(InvalidType.Computers);
			}
		}

	}
}
