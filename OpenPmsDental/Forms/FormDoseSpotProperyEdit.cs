using System;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.VendorDirect;
using CodeBase;
using System.Linq;
using System.Collections.Generic;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;

namespace OpenPmsDental {
	///<summary>Edits one clinic's DoseSpot clinic ID and clinic key. The key is a secret: it is shown masked, passed in and out as plain text in
	///memory only, and eRx Setup encrypts it before saving.</summary>
	public partial class FormDoseSpotPropertyEdit:FormODBase {

		public string ClinicIdVal;
		///<summary>The plain clinic key. eRx Setup encrypts it on save. Null: one that the OpenPMS API doesn't tell (READS-SETUP); after Save, that it stays.</summary>
		public string ClinicKeyVal;
		///<summary>eRx Setup's rows, as stored (clinic keys are osd1$ values).</summary>
		public List<ProgramProperty> ListProgramProperties;
		private Clinic _clinic;
		private readonly NotShownBox _notShownBoxClinicKey;

		public FormDoseSpotPropertyEdit(Clinic clinic,string strClinicIdPropertyVal,string strClinicKeyVal,List<ProgramProperty> listProgramProperties) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_notShownBoxClinicKey=new NotShownBox(textClinicKey);
			_clinic=clinic;
			ClinicIdVal=strClinicIdPropertyVal;
			ClinicKeyVal=strClinicKeyVal;
			ListProgramProperties=listProgramProperties;
		}

		private void FormDoseSpotPropertyEdit_Load(object sender,EventArgs e) {
			LayoutMenu();
			textClinicAbbr.Text=_clinic.Abbr;
			textClinicID.Text=ClinicIdVal;
			_notShownBoxClinicKey.Fill(ClinicKeyVal);
			if(ClinicIdVal.Trim()!="" && ClinicKeyVal?.Trim()!="") {//The clinic has values for the clinicID/clinicKey, so they are effectively registered.
				butRegisterClinic.Enabled=false;
			}
			if(_clinic.ClinicNum==0) {//Clinics disabled or is HQ.
				menuMain.Enabled=false;//There is no clinic record to edit.
			}
			if(!TryGetRegisteredClinic(out _,out _)) {
				//No other clinic has a working ID and key. This would be the first clinic: DoseSpot (or the contract holder) creates it.
				butRegisterClinic.Enabled=false;
			}
		}

		///<summary>Finds another clinic with a DoseSpot clinic ID and a key that decrypts, to register this one from. False if none.</summary>
		private bool TryGetRegisteredClinic(out string clinicId,out string clinicKey) {
			clinicId="";
			clinicKey="";
			List<ProgramProperty> listProgramPropertiesIds=ListProgramProperties
				.FindAll(x => x.ClinicNum!=_clinic.ClinicNum && x.PropertyDesc==Erx.PropertyDescs.ClinicID && !string.IsNullOrWhiteSpace(x.PropertyValue));
			for(int i=0;i<listProgramPropertiesIds.Count;i++) {
				ProgramProperty programPropertyKey=ListProgramProperties
					.FirstOrDefault(x => x.ClinicNum==listProgramPropertiesIds[i].ClinicNum && x.PropertyDesc==Erx.PropertyDescs.ClinicKey);
				SecretReadResult secretReadResult=DoseSpotConfig.ReadClinicKey(programPropertyKey);
				if(secretReadResult.Status==SecretReadStatus.NotTold) {//the server registers, with its own
					clinicId=listProgramPropertiesIds[i].PropertyValue.Trim();
					return true;
				}
				if(secretReadResult.HasValue) {
					clinicId=listProgramPropertiesIds[i].PropertyValue.Trim();
					clinicKey=secretReadResult.PlainText.Trim();
					return true;
				}
			}
			return false;
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Setup",menuItemSetup_Click));
			menuMain.EndUpdate();
		}

		private void menuItemSetup_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ClinicEdit)) {
				return;
			}
			using FormClinicEdit formClinicEdit=new FormClinicEdit(_clinic.Copy());
			formClinicEdit.ShowDialog();
			if(formClinicEdit.DialogResult==DialogResult.OK) {
				if(!formClinicEdit.IsSavedByApi) {//MA-ROUTE-SECURITY
					Clinics.Update(formClinicEdit.ClinicCur,_clinic);
					formClinicEdit.SaveSpecialtiesAndPrefs(_clinic.ClinicNum);
				}
				SecurityAreaL.SetInvalid(InvalidType.Providers);
				_clinic=formClinicEdit.ClinicCur.Copy();
			}
		}

		private void checkShowKey_CheckedChanged(object sender,EventArgs e) {
			textClinicKey.UseSystemPasswordChar=!checkShowKey.Checked;
		}

		private void butClear_Click(object sender,EventArgs e) {
			textClinicID.Text="";
			_notShownBoxClinicKey.Clear();
		}

		private void butRegisterClinic_Click(object sender,EventArgs e) {
			if(!TryGetRegisteredClinic(out string clinicIdRegistered,out string clinicKeyRegistered)) {
				//Should never happen since we disable this button if we can't find a valid clinicID/clinicKey combo ahead of time
				MsgBox.Show(this,"No registered clinics found.  There must be at least one registered clinic before adding additional clinics.");
				return;
			}
			Cursor=Cursors.WaitCursor;
			string clinicID="";
			string clinicKey="";
			try {
				if(ClinicalCalls.IsOn()) {//the server asks DoseSpot, whatever the setting says, and stores what it gave
					ErxServer.RegisterClinic(_clinic.ClinicNum);
					Cache.Refresh(InvalidType.Programs);
				}
				else {
					string userID=DoseSpot.GetUserID(Security.CurUser,_clinic.ClinicNum);
					DoseSpot.RegisterClinic(_clinic.ClinicNum,clinicIdRegistered,clinicKeyRegistered,userID,out clinicID,out clinicKey);
				}
				DoseSpotConfig.TakeStored(ListProgramProperties,_clinic.ClinicNum);//they are stored, also when this window is cancelled
				if(ClinicalCalls.IsOn()) {
					clinicID=GetValue(Erx.PropertyDescs.ClinicID).Trim();
					SecretReadResult secretReadResult=DoseSpotConfig.ReadClinicKey(ListProgramProperties.FirstOrDefault(x => x.ClinicNum==_clinic.ClinicNum && x.PropertyDesc==Erx.PropertyDescs.ClinicKey));
					clinicKey=secretReadResult.Status==SecretReadStatus.NotTold ? null : secretReadResult.PlainText.Trim();
				}
			}
			catch(ApiException ex) {
				MessageBox.Show(Lan.g(this,"Error: ")+ErxServer.GetText(ex));
				return;
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error: ")+ex.Message);
				return;
			}
			finally {
				Cursor=Cursors.Default;
			}
			textClinicID.Text=clinicID;
			_notShownBoxClinicKey.Fill(clinicKey);
			MsgBox.Show(this,"DoseSpot registered this clinic, and its ID and key were saved.\r\n"
				+"If patients in this clinic are shared with other clinics, ask DoseSpot to link the clinics before using it.");
		}

		///<summary>The clinic's value in eRx Setup's rows, as it is stored.</summary>
		private string GetValue(string desc) {
			return ListProgramProperties.FirstOrDefault(x => x.ClinicNum==_clinic.ClinicNum && x.PropertyDesc==desc)?.PropertyValue??"";
		}

		private void butSave_Click(object sender,EventArgs e) {
			ClinicIdVal=textClinicID.Text.Trim();
			ClinicKeyVal=_notShownBoxClinicKey.IsKept ? null : textClinicKey.Text.Trim();
			DialogResult=DialogResult.OK;
		}

	}
}
