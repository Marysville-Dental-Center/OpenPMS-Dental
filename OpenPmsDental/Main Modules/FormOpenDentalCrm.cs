// CRM-1: the CRM in the main window (docs/specs/crm.md, 11.1, 11.2 and 11.5): the CRM module (ControlCrm) after Manage, the toolbar's Inbox with its
// count, Setup > CRM, and the patient's Communication window for the Family and Chart modules; all of it there only while CrmHost says the CRM is
// available for the signed-in user, and nothing of it otherwise. CrmHost starts at each sign-in and stops at log off and exit, before the API session
// ends.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private ControlCrm controlCrm;
		private CrmHost _crmHost;
		private ODToolBarButton _toolBarButtonCrmInbox;
		private MenuItemOD _menuItemSetupCrm;

		///<summary>Makes the CRM module's control and its host; nothing is shown or sent until a sign-in's check says the CRM is there.</summary>
		private void InitializeCrm() {
			controlCrm=new ControlCrm() { Visible=false };
			controlCrm.Dock=DockStyle.Fill;
			LayoutManager.Add(controlCrm,splitContainer.Panel1);
			_crmHost=new CrmHost(this,controlCrm,CrmSetAvailable,CrmSetBadge,CrmOpenPatient,CrmSelectPatient);
			controlFamily.ActionOpenCrmCommunication=OpenCrmCommunication;
			controlChart.ActionOpenCrmCommunication=OpenCrmCommunication;
		}

		///<summary>After a sign-in (start-up, log on again). Never waits for the API.</summary>
		private void StartCrm() {
			_crmHost?.Start();
		}

		///<summary>At log off and exit, before ApiConnection.EndSession.</summary>
		private void StopCrm() {
			_crmHost?.Stop();
		}

		///<summary>Shows or hides everything of the CRM (11.1): the module button (no slot while hidden), the toolbar's Inbox, Setup > CRM, and the
		///Family and Chart modules' Communication button. A user on the CRM module when it goes away is sent to the first module they may open.</summary>
		private void CrmSetAvailable(bool isAvailable) {
			moduleBar.SetVisible(EnumModuleType.Crm,isAvailable);
			if(_menuItemSetupCrm!=null) {
				_menuItemSetupCrm.Available=isAvailable;
			}
			if(!isAvailable && moduleBar.SelectedModule==EnumModuleType.Crm) {
				controlCrm.Visible=false;
				moduleBar.SelectedIndex=Security.GetModule(-1);
				SetModuleSelected();
			}
			LayoutToolBar();
			controlFamily.CrmCommunicationAvailable=isAvailable;
			controlChart.CrmCommunicationAvailable=isAvailable;
			if(controlFamily.Visible) {
				controlFamily.LayoutToolBar();
			}
			if(controlChart.Visible) {
				controlChart.LayoutToolBar();
			}
			moduleBar.Invalidate();
		}

		///<summary>The toolbar Inbox's count (the number of contacts in the follow-up inbox; nothing at 0) and its tool tip.</summary>
		private void CrmSetBadge(string text,string tip) {
			if(_toolBarButtonCrmInbox==null) {
				return;
			}
			bool isChanged=_toolBarButtonCrmInbox.NotificationText!=text;
			_toolBarButtonCrmInbox.NotificationText=text;
			if(tip!="") {
				_toolBarButtonCrmInbox.ToolTipText=tip;
			}
			if(isChanged) {
				ToolBarMain.Invalidate(_toolBarButtonCrmInbox.Bounds);
			}
		}

		///<summary>Adds the toolbar's Inbox while the CRM is there (LayoutToolBar).</summary>
		private void AddCrmInboxButton() {
			if(_crmHost==null || !_crmHost.IsAvailable) {
				return;
			}
			string notificationText=_toolBarButtonCrmInbox?.NotificationText??"";
			_toolBarButtonCrmInbox=new ODToolBarButton(Lan.g(this,"Inbox"),-1,Lan.g(this,"The CRM's follow-up inbox"),"CrmInbox");
			_toolBarButtonCrmInbox.NotificationText=notificationText;
			ToolBarMain.Buttons.Add(_toolBarButtonCrmInbox);
		}

		///<summary>The toolbar's Inbox: the CRM module on its Inbox tab.</summary>
		private void toolButCrmInbox_Click() {
			if(_crmHost==null || !_crmHost.IsAvailable || !Security.IsAuthorized(EnumPermType.CommContacts)) {
				return;
			}
			moduleBar.SelectedModule=EnumModuleType.Crm;
			UnselectActive();
			AllNeutral();
			SetModuleSelected(true);
			controlCrm.CtrlCrm.ShowInboxTab();
			controlCrm.CtrlCrm.RefreshShown();
			moduleBar.Invalidate();
		}

		///<summary>Setup > CRM (11.5): the refresh settings. Setup permission. The save writes the security-log entry, naming what changed
		///(ForkSettings.Save, package FORKSET).</summary>
		private void menuItemSetupCrm_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			FrmCrmSettings frmCrmSettings=new FrmCrmSettings();
			frmCrmSettings.ShowDialog();
		}

		///<summary>The patient's Communication window (11.2), from the Family and Chart modules.</summary>
		public void OpenCrmCommunication(long patNum) {
			if(_crmHost?.Ui==null || patNum==0 || !Security.IsAuthorized(EnumPermType.CommContacts)) {
				return;
			}
			Patient patient=Patients.GetPat(patNum);
			FrmCrmPatientComm frmCrmPatientComm=new FrmCrmPatientComm(_crmHost.Ui,patNum,patient?.GetNameFL()??"",wirelessPhone:patient?.WirelessPhone??"");
			frmCrmPatientComm.Show();
		}

		///<summary>CRM-2 (crm.md 14.18, answer 5): whether the CRM's texting is there for the signed-in user: the CRM available and the band served
		///with Text Message Send. Then the patient text window's entry points open the patient's Communication window with Send a text.</summary>
		private bool IsCrmTextingAvailable() {
			return _crmHost?.Ui!=null && _crmHost.IsAvailable && _crmHost.Ui.Session.Permissions.CanSendText;
		}

		///<summary>CRM-2: where Open Dental's own patient text window opened, the patient's Communication window opens with Send a text: the keyboard in
		///the box and the words given (a confirmation message). Modal, as the window it replaces, so its callers learn whether a text went (an
		///appointment's confirmation status). The API checks Text OK and opt-outs itself: the band says why a text cannot go.</summary>
		private bool OpenCrmPatientText(long patNum,string startingText) {
			if(patNum==0) {
				MsgBox.Show(this,"Choose a patient first, or text a number from the CRM module (Add a number).");
				return false;
			}
			if(!Security.IsAuthorized(EnumPermType.CommContacts)) {
				return false;
			}
			Patient patient=Patients.GetPat(patNum);
			FrmCrmPatientComm frmCrmPatientComm=new FrmCrmPatientComm(_crmHost.Ui,patNum,patient?.GetNameFL()??"",wirelessPhone:patient?.WirelessPhone??"",
				isForText:true,startingText:startingText??"");
			frmCrmPatientComm.ShowDialog();
			if(frmCrmPatientComm.WasTextSent) {
				RefreshCurrentModule();
			}
			return frmCrmPatientComm.WasTextSent;
		}

		///<summary>Goes to the patient in the main window, in the Family module (Open chart, after Make patient and Link).</summary>
		private void CrmOpenPatient(long patNum) {
			if(patNum==0) {
				return;
			}
			GotoModule_ModuleSelected(EnumModuleType.Family,patNum:patNum);
			Activate();
		}

		///<summary>The program's patient select window (Other patient...): the chosen patient, or 0.</summary>
		private long CrmSelectPatient() {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(!frmPatientSelect.IsDialogOK) {
				return 0;
			}
			return frmPatientSelect.PatNumSelected;
		}
	}
}
