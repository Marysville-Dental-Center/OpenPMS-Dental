// CRM-1: the CRM in the main window (docs/specs/crm.md, 11.1, 11.2 and 11.5): the CRM module (ControlCrm) after Manage, the toolbar's Inbox with its
// count, Setup > CRM, and the patient's Communication window for the Family and Chart modules. CrmHost starts at each sign-in and stops at log off
// and exit, before the API session ends.
// UI-ORG-1 (docs/specs/ui-organization.md, 4.3; owner, 2026-12-02, answers 2, 3 and 4): all of these are shown from sign-in whenever this computer has
// an OpenPMS API address (CrmEntry), never after the background check; until the CRM is there for the user the module says why (its empty state) and
// the Communication button says so; a user without Communication Contacts is refused with the permission's name, as Open Dental's modules do. The
// toolbar's Inbox sits with the program's other counts after the program links' buttons; Setup > CRM also holds the Communication settings the
// OpenPMS API keeps (moved from Setup > OpenPMS API > Practice settings), each value saved to its owner.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private ControlCrm controlCrm;
		private CrmHost _crmHost;
		private ODToolBarButton _toolBarButtonCrmInbox;
		///<summary>The contacts waiting, as the toolbar's Inbox shows them ("3", "99+"), "" for none; and its tool tip. Kept for when the toolbar is laid
		///out again.</summary>
		private string _textCrmInboxCount="";
		private string _tipCrmInbox="";
		private MenuItemOD _menuItemSetupCrm;
		///<summary>UI-ORG-1: whether the CRM's entries are shown for this sign-in (this computer has an API address), set at sign-in.</summary>
		private bool _isCrmShown;

		///<summary>Makes the CRM module's control and its host; nothing is sent until a sign-in.</summary>
		private void InitializeCrm() {
			controlCrm=new ControlCrm() { Visible=false };
			controlCrm.Dock=DockStyle.Fill;
			LayoutManager.Add(controlCrm,splitContainer.Panel1);
			_crmHost=new CrmHost(this,controlCrm,CrmSetAvailable,CrmSetBadge,CrmOpenPatient,CrmSelectPatient);
			controlCrm.ActionRecheck=() => _crmHost?.Recheck();
			controlFamily.ActionOpenCrmCommunication=OpenCrmCommunication;
			controlChart.ActionOpenCrmCommunication=OpenCrmCommunication;
		}

		///<summary>After a sign-in (start-up, log on again): the CRM's entries from the address alone (U8), then the check on a background thread. Never
		///waits for the API.</summary>
		private void StartCrm() {
			bool hasAddress=false;
			ODException.SwallowAnyException(() => hasAddress=OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()!=null);
			CrmShowEntries(Security.CurUser!=null && CrmEntry.IsShown(hasAddress));
			_crmHost?.Start();
			CrmShowState();
		}

		///<summary>At log off and exit, before ApiConnection.EndSession.</summary>
		private void StopCrm() {
			_crmHost?.Stop();
		}

		///<summary>UI-ORG-1: shows or hides the CRM's entries for the sign-in (11.1, U8): the module button (no slot while hidden), the toolbar's Inbox,
		///Setup > CRM, and the Family and Chart modules' Communication button. A user on the CRM module when it goes away is sent to the first module
		///they may open.</summary>
		private void CrmShowEntries(bool isShown) {
			_isCrmShown=isShown;
			moduleBar.SetVisible(EnumModuleType.Crm,isShown);
			if(_menuItemSetupCrm!=null) {
				_menuItemSetupCrm.Available=isShown;
			}
			if(!isShown && moduleBar.SelectedModule==EnumModuleType.Crm) {
				controlCrm.Visible=false;
				moduleBar.SelectedIndex=Security.GetModule(-1);
				SetModuleSelected();
			}
			LayoutToolBar();
			controlFamily.CrmCommunicationAvailable=isShown;
			controlChart.CrmCommunicationAvailable=isShown;
			if(controlFamily.Visible) {
				controlFamily.LayoutToolBar();
			}
			if(controlChart.Visible) {
				controlChart.LayoutToolBar();
			}
			moduleBar.Invalidate();
		}

		///<summary>The host's answer (on the UI thread): the module shows its tabs once the CRM is there for the user, else why it is not (UI-ORG-1).
		///</summary>
		private void CrmSetAvailable(bool isAvailable) {
			CrmShowState();
		}

		///<summary>The module's tabs, or its empty state with the reason now.</summary>
		private void CrmShowState() {
			if(_crmHost==null) {
				return;
			}
			controlCrm.ShowUnavailable(_isCrmShown ? _crmHost.GetUnavailableText() : "");
		}

		///<summary>The toolbar Inbox's count (the number of contacts in the follow-up inbox; nothing at 0) and its tool tip.</summary>
		private void CrmSetBadge(string text,string tip) {
			bool isChanged=_textCrmInboxCount!=text;
			_textCrmInboxCount=text;
			if(tip!="" || text=="") {
				_tipCrmInbox=tip;//both empty: the CRM stopped (log off)
			}
			if(_toolBarButtonCrmInbox==null) {
				return;
			}
			if(isChanged) {
				LayoutToolBar();//the button's width follows its text
				return;
			}
			if(tip!="") {
				_toolBarButtonCrmInbox.ToolTipText=tip;
			}
		}

		///<summary>"Inbox (3)", "Inbox" with none waiting. The count is in the button's text: the toolbar draws a button's NotificationText for drop-downs
		///alone, so it was never seen there.</summary>
		public static ODToolBarButton MakeCrmInboxButton(string textCount,string tip) {
			string text=Lan.g(nameof(FormOpenDental),"Inbox")+(textCount=="" ? "" : " ("+textCount+")");
			return new ODToolBarButton(text,-1,tip=="" ? Lan.g(nameof(FormOpenDental),"The CRM's follow-up inbox") : tip,"CrmInbox");
		}

		///<summary>Adds the toolbar's Inbox, with the program's other counts after the program links' buttons (U4; LayoutToolBar), from sign-in whenever
		///this computer has an API address.</summary>
		private void AddCrmInboxButton() {
			if(_crmHost==null || !_isCrmShown) {
				return;
			}
			_toolBarButtonCrmInbox=MakeCrmInboxButton(_textCrmInboxCount,_tipCrmInbox);
			ToolBarMain.Buttons.Add(_toolBarButtonCrmInbox);
		}

		///<summary>The toolbar's Inbox: the CRM module on its Inbox tab; without Communication Contacts the click says so; while the CRM is not there the
		///module says why.</summary>
		private void toolButCrmInbox_Click() {
			if(_crmHost==null || !_isCrmShown || !Security.IsAuthorized(EnumPermType.CommContacts)) {
				return;
			}
			moduleBar.SelectedModule=EnumModuleType.Crm;
			UnselectActive();
			AllNeutral();
			SetModuleSelected(true);
			if(_crmHost.IsAvailable) {
				controlCrm.ShowInboxTab();
				controlCrm.RefreshShown();
			}
			moduleBar.Invalidate();
		}

		///<summary>Setup > CRM (11.5): the refresh settings, kept by the program, and (UI-ORG-1, answer 3) the Communication settings the OpenPMS API keeps,
		///each saved to its owner. Setup permission. The refresh settings' save writes the security-log entry, naming what changed (ForkSettings.Save,
		///package FORKSET); the API logs its own.</summary>
		private void menuItemSetupCrm_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			FrmCrmSettings frmCrmSettings=new FrmCrmSettings(ApiSettingsWindowData.ForThisComputer());
			frmCrmSettings.ShowDialog();
		}

		///<summary>The patient's Communication window (11.2), from the Family and Chart modules. Without Communication Contacts the click says so; while
		///the CRM is not there it says why (UI-ORG-1, U8).</summary>
		public void OpenCrmCommunication(long patNum) {
			if(_crmHost==null || patNum==0 || !Security.IsAuthorized(EnumPermType.CommContacts)) {
				return;
			}
			if(_crmHost.Ui==null) {
				MsgBox.Show(this,_crmHost.GetUnavailableText());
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
