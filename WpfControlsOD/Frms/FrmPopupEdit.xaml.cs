using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using CodeBase;
using WpfControls.UI;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FrmPopupEdit : FrmODBase{
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS

		public Popup PopupCur;
		public Popup PopupAudit;
		///<summary>The last edit date of the current popup.  Should be set before this form loads.</summary>
		public DateTime DateLastEdit;
		private Patient _patient;
		private bool _isClosed;

		///<summary></summary>
		public FrmPopupEdit()
		{
			InitializeComponent();
			_textLimits.Set<Popup>(textDescription,nameof(Popup.Description));
			Load+=FrmPopupEdit_Load;
			FormClosed+=(sender,e) => _isClosed=true;
			PreviewKeyDown+=FrmPopupEdit_PreviewKeyDown;
		}

		private void FrmPopupEdit_Load(object sender,EventArgs e) {
			//Half filled, it has no level, and what follows was not done.
			if(!SetupListsL.TrySave(() => _patient=FamilyPopupList.GetPatient(PopupCur.PatNum)??new Patient { PatNum=PopupCur.PatNum })) {
				Close();
				return;
			}
			textPatient.Text=_patient.GetNameLF();
			if(PopupCur.IsNew) {//If popup is new User is the logged-in user and create date is now.
				butAudit.Visible=false;
				textUser.Text=Security.CurUser.UserName;
				textCreateDate.Text=DateTime.Now.ToShortDateString()+" "+DateTime.Now.ToShortTimeString();
				if(!String.IsNullOrWhiteSpace(PrefC.GetString(PrefName.PopupsDisableTimeSpan))) { 
					textDateTimeDisabled.Text=DateTime.Now.Add(TimeSpan.Parse(PrefC.GetString(PrefName.PopupsDisableTimeSpan),CultureInfo.InvariantCulture)).ToString("MM/dd/yyyy HH:mm:ss");
				}
			}
			else {
				if(PopupCur.UserNum!=0) {//This check is so that any old popups without a user will still display correctly.
					//Display last user to edit PopupCur, or "Unknown(5)" if user not found.
					textUser.Text=Userods.GetUser(PopupCur.UserNum)?.UserName??(Lans.g(this,"Unknown")+$"({POut.Long(PopupCur.UserNum)})");
				}
				if(PopupAudit!=null) {//This checks if this window opened from FormPopupAudit
					textCreateDate.Text="";
					if(PopupAudit.DateTimeEntry.Year > 1880) {
						textCreateDate.Text=PopupAudit.DateTimeEntry.ToShortDateString()+" "+PopupAudit.DateTimeEntry.ToShortTimeString();//Sets the original creation date.
					}
					textEditDate.Text="";
					if(DateLastEdit.Year > 1880) {
						textEditDate.Text=DateLastEdit.ToShortDateString()+" "+DateLastEdit.ToShortTimeString();
					}
				}
				else {
					textCreateDate.Text="";
					if(PopupCur.DateTimeEntry.Year > 1880) {
						textCreateDate.Text=PopupCur.DateTimeEntry.ToShortDateString()+" "+PopupCur.DateTimeEntry.ToShortTimeString();//Sets the original creation date.
					}
					textEditDate.Text="";
					ShowLastEdit();
					DateTime dateT=PopupCur.DateTimeDisabled;
					textDateTimeDisabled.Text="";
					if(dateT.Year > 1880) {
						textDateTimeDisabled.Text=dateT.ToString("MM/dd/yyyy HH:mm:ss"); 
					}
				}
			}
			comboPopupLevel.Items.Add(Lans.g("enumEnumPopupFamily",Enum.GetNames(typeof(EnumPopupLevel))[0]));//Patient
			comboPopupLevel.Items.Add(Lans.g("enumEnumPopupFamily",Enum.GetNames(typeof(EnumPopupLevel))[1]));//Family
			if(_patient.SuperFamily!=0 || PopupCur.PopupLevel==EnumPopupLevel.SuperFamily) {
				//Previously if a superfamily head was moved out to their own family the associated superfamily popups were incorrectly copied.
				//This would cause the comboPopupLevel selection logic below to error.
				comboPopupLevel.Items.Add(Lans.g("enumEnumPopupFamily",Enum.GetNames(typeof(EnumPopupLevel))[2]));//SuperFamily
			}
			comboPopupLevel.SelectedIndex=(int)PopupCur.PopupLevel;
			if(PopupCur.IsNew) {//Set default selected level to Patient for popups.
				//If no index is found nothing is set, this shouldn't happen.
				comboPopupLevel.SelectedIndex=comboPopupLevel.Items.GetAll<string>().IndexOf(Enum.GetNames(typeof(EnumPopupLevel))[0]);//Patient - E37468
			}
			//checkIsDisabled.Checked=PopupCur.IsDisabled;
			textDescription.Text=PopupCur.Description;
			labelNoPerms.Visible=false;
			bool hasPopupEditPermission=PopupCur.IsNew || PopupCur.UserNum==Security.CurUser.UserNum || Security.IsAuthorized(EnumPermType.PopupEdit,true);
			if(!hasPopupEditPermission || PopupCur.IsArchived) 
			{
				textPatient.ReadOnly=true;
				comboPopupLevel.IsEnabled=false;
				textDateTimeDisabled.IsEnabled=false;
				butNow.IsEnabled=false;
				textDescription.ReadOnly=true;
				labelNoPerms.Visible=!hasPopupEditPermission && !PopupCur.IsArchived;
				butDelete.IsEnabled=false;
				butOK.IsEnabled=false;
			}
			if(PopupCur.PopupNumArchive!=0) {
				butAudit.Visible=false;
			}
			if(ODBuild.IsDebug() && Environment.MachineName.ToLower()=="jordanhome") {
				textDescription.RightClickLinks=true;
			}
		}

		///<summary>The entry date of the last change that was archived for this popup. Through the OpenPMS API it is asked for behind the window and filled in on its thread as soon as it is there, while the window is
		///still open; without an answer it stays blank. Whatever goes wrong is logged and ends there.</summary>
		private void ShowLastEdit() {
			long popupNum=PopupCur.PopupNum;
			if(!FamilyPopupList.IsOn) {
				ShowEditDate(Popups.GetLastEditDateTimeForPopup(popupNum));
				return;
			}
			System.Threading.Tasks.Task.Run(() => {
				try {
					DateTime dateT=Popups.GetLastEditDateTimeForPopup(popupNum);
					Dispatcher.BeginInvoke(new Action(() => {
						if(!_isClosed) {
							ShowEditDate(dateT);
						}
					}));
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {//no answer, or the window closed meanwhile
					OpenPmsDentalBusiness.Api.ApiLog.Write("Popup: when it was changed last was not shown: "+((ex as OpenPmsDentalBusiness.Api.ApiException)?.ToLogLine()??ex.GetType().Name));
				}
			});
		}

		private void ShowEditDate(DateTime dateT) {
			if(dateT.Year > 1880) {
				textEditDate.Text=dateT.ToShortDateString()+" "+dateT.ToShortTimeString();
			}
		}

		private void butAudit_Click(object sender,EventArgs e) {
			FrmPopupAudit frmPopupAudit=new FrmPopupAudit();
			frmPopupAudit.PopupCur=PopupCur;
			frmPopupAudit.PatientCur=_patient;
			frmPopupAudit.ShowDialog();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(PopupCur.IsNew){
				IsDialogOK=false;
				return;
			}
			//don't ask user to make it go faster.
			Popup popupLoaded=PopupCur.Copy();
			PopupCur.IsArchived=true;
			PopupCur.PopupNumArchive=0;
			//Runs an update to "archive" the popup, but allows it to be shown under the deleted section.
			if(!SetupListsL.TrySave(() => Popups.SaveChanges(PopupCur,popupLoaded),PopupCur,popupLoaded)) {
				return;
			}
			IsDialogOK=true;
		}

		private void FrmPopupEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text==""){
				MsgBox.Show(this,"Please enter text first");
				return;
			}
			Popup popupOld=PopupCur.Copy();
			//If DateDisabled is populated and a valid date
			if(String.IsNullOrWhiteSpace(textDateTimeDisabled.Text)) {
				PopupCur.DateTimeDisabled=DateTime.MinValue;
			}
			else { 
				try {
					PopupCur.DateTimeDisabled=DateTime.Parse(textDateTimeDisabled.Text,CultureInfo.InvariantCulture);
				}
				catch {
					MsgBox.Show(this,"Date Time Disabled is invalid.");
					return;
				}
			}
			//PatNum cannot be set
			if(PopupCur.IsNew) {
				//PopCur date got set on load
				PopupCur.PopupLevel=(EnumPopupLevel)comboPopupLevel.SelectedIndex;
				//PopupCur.IsDisabled=checkIsDisabled.Checked;
				PopupCur.Description=textDescription.Text;
				PopupCur.UserNum=Security.CurUser.UserNum;
				if(!SetupListsL.TrySave(() => Popups.Insert(PopupCur),PopupCur,popupOld)) {
					return;
				}
			}
			else {
				PopupCur.Description=textDescription.Text;
				PopupCur.PopupLevel=(EnumPopupLevel)comboPopupLevel.SelectedIndex;
				//PopupCur.IsDisabled=checkIsDisabled.Checked;
				if(!SetupListsL.TrySave(() => Popups.SaveChanges(PopupCur,popupOld),PopupCur,popupOld)) {//with an archived copy when the description changed
					return;
				}
			}
			IsDialogOK=true;
		}

		private void butNow_Click(object sender,EventArgs e) {
			textDateTimeDisabled.Text=DateTime.Now.ToString("MM/dd/yyyy HH:mm:ss");
		}

	}
}