using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormClearinghouseEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		///<summary></summary>
		public bool IsNew;
		private Clearinghouse _clearinghouseClin;
		///<summary>This must be set externally before opening the form.  The HQ version of the clearinghouse.  
		///This may not be null.  Assign a new clearinghouse object to this if creating a new clearinghouse.</summary>
		public Clearinghouse ClearinghouseHq;
		///<summary>This is never edited from within this form.  Set externally for reference to use in the Sync() method.</summary>		
		///This may not be null.  Assign a new clearinghouse object to this if creating a new clearinghouse.</summary>
		public Clearinghouse ClearinghouseHqOld;
		///<summary>This must be set externally before opening the form.  This is the clearinghouse used to display, with properly overridden fields.
		///This may not be null.  Assign a new clearinghouse object to this if creating a new clearinghouse.</summary>
		public Clearinghouse ClearinghouseCur;
		///<summary>Set this outside of the form.  0 for HQ.</summary>
		public long ClinicNum;
		/// <summary>List of all available clinics.  Cannot be null.</summary>
		public List<Clinic> ListClinics;
		///<summary>List of all clinic-level clearinghouses for the current clearinghousenum.  
		///May not be null.  Assign a new list of clearinghouse objects to this if creating a new clearinghouse.</summary>
		public List<Clearinghouse> ListClearinghousesClin;
		///<summary>This is never edited from within this form.  Set externally for reference to use in the Sync() method.
		///May not be null.  Assign a new list of clearinghouse objects to this if creating a new clearinghouse.</summary>
		public List<Clearinghouse> ListClearinghousesClinOld;
		private long _clinicNumLastSelected=-1;
		///<summary>True once the DentalXChange partner identity boxes have been filled from the database. They hold one office-wide value, so
		///switching clinics does not refill them.</summary>
		private bool _isPartnerIdentityLoaded;
		private NotShownBox _notShownBoxPartnerClient;
		private NotShownBox _notShownBoxPartnerServiceID;
		///<summary>CH-API: the line naming this computer's OpenPMS API connection, made on load.</summary>
		private Label _labelApiConnection;

		///<summary>READS-SETUP: beside the password box when the rows were read through the OpenPMS API, which never tells a password: what is stored, and Clear, as a box left blank keeps it.
		///Null else.</summary>
		private Label _labelPasswordStored;
		private OpenPmsDental.UI.Button _butClearPassword;
		private bool _isPasswordCleared;
		///<summary>READS-SETUP: the boxes of what the OpenPMS API can say only that it is stored (FormClearinghouseEdit.NotTold.cs).</summary>
		private NotToldBox _boxISA02;
		private NotToldBox _boxISA04;
		private NotToldBox _boxLocationID;

		///<summary></summary>
		public FormClearinghouseEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Clearinghouse>(textDescription,nameof(Clearinghouse.Description));
			_textLimits.Set<Clearinghouse>(textISA02,nameof(Clearinghouse.ISA02));
			_textLimits.Set<Clearinghouse>(textISA04,nameof(Clearinghouse.ISA04));
			_textLimits.Set<Clearinghouse>(textISA05,nameof(Clearinghouse.ISA05));
			_textLimits.Set<Clearinghouse>(textSenderTIN,nameof(Clearinghouse.SenderTIN));
			_textLimits.Set<Clearinghouse>(textSenderName,nameof(Clearinghouse.SenderName));
			_textLimits.Set<Clearinghouse>(textSenderTelephone,nameof(Clearinghouse.SenderTelephone));
			_textLimits.Set<Clearinghouse>(textISA07,nameof(Clearinghouse.ISA07));
			_textLimits.Set<Clearinghouse>(textISA08,nameof(Clearinghouse.ISA08));
			_textLimits.Set<Clearinghouse>(textISA15,nameof(Clearinghouse.ISA15));
			_textLimits.Set<Clearinghouse>(textGS03,nameof(Clearinghouse.GS03));
			_textLimits.Set<Clearinghouse>(textSeparatorData,nameof(Clearinghouse.SeparatorData));
			_textLimits.Set<Clearinghouse>(textISA16,nameof(Clearinghouse.ISA16));
			_textLimits.Set<Clearinghouse>(textSeparatorSegment,nameof(Clearinghouse.SeparatorSegment));
			_textLimits.Set<Clearinghouse>(textLoginID,nameof(Clearinghouse.LoginID));
			_textLimits.Set<Clearinghouse>(textPassword,nameof(Clearinghouse.Password));
			_textLimits.Set<Clearinghouse>(textExportPath,nameof(Clearinghouse.ExportPath));
			_textLimits.Set<Clearinghouse>(textResponsePath,nameof(Clearinghouse.ResponsePath));
			_textLimits.Set<Clearinghouse>(textClientProgram,nameof(Clearinghouse.ClientProgram));
			_textLimits.Set<Clearinghouse>(textPayors,nameof(Clearinghouse.Payors));
			_textLimits.Set<Clearinghouse>(textLocationID,nameof(Clearinghouse.LocationID));
			Lan.F(this);
			Lan.C(this, new System.Windows.Forms.Control[]
			{
				this.textBox2
			});
		}

		private void FormClearinghouseEdit_Load(object sender,System.EventArgs e) {
			comboFormat.Items.AddListEnum(Enum.GetValues(typeof(ElectronicClaimFormat)).Cast<ElectronicClaimFormat>().Where(x => x!=ElectronicClaimFormat.x837D_4010));
			//CH-API: by value, because the values are not contiguous (OpenPmsApi is 111); the list keeps every name, OpenPMS API first.
			foreach(EclaimsCommBridge commBridge in OpenPmsApiClearinghouse.GetCommBridgeOrder()) {
				string translatedCommBridgeName=commBridge==EclaimsCommBridge.OpenPmsApi ? "OpenPMS API" : Lan.g("enumEclaimsCommBridge",commBridge.ToString());
				comboCommBridge.Items.Add(translatedCommBridgeName,commBridge);
			}
			MakeLabelApiConnection();
			MakeCanadaControls();
			MakeNotToldBoxes();
			if(ClearinghouseCalls.IsReadOn() && !IsNew) {
				MakePasswordStored();
			}
			comboClinic.ClinicNumSelected=ClinicNum;
			_clinicNumLastSelected=ClinicNum;
			FillFields();
		}

		///<summary>READS-SETUP: reads the practice's row and those of its clinics through the OpenPMS API, in place of the caller's, which lack most of it. Today's way changes nothing. False when it did
		///not answer, which was shown.</summary>
		public bool TryReadRows() {
			if(!ClearinghouseCalls.IsReadOn()) {
				return true;
			}
			return InsuranceL.TrySave(() => {
				(Clearinghouse clearinghouseHq,List<Clearinghouse> listClinics)=ClearinghouseCalls.GetEdit(ClearinghouseHq.ClearinghouseNum);
				ClearinghouseHq=clearinghouseHq;
				ClearinghouseHqOld=clearinghouseHq.Copy();
				ListClearinghousesClin=listClinics;
				ListClearinghousesClinOld=listClinics.ConvertAll(x => x.Copy());
			});
		}

		///<summary>The stored row of whom the window shows: the practice's, or the clinic's own. Null for a clinic without one.</summary>
		private Clearinghouse GetRowOld() {
			return ClinicNum==0 ? ClearinghouseHqOld : ListClearinghousesClinOld.Find(x => x.ClinicNum==ClinicNum);
		}

		///<summary>The same row with what was changed so far.</summary>
		private Clearinghouse GetRowShown() {
			return ClinicNum==0 ? ClearinghouseHq : ListClearinghousesClin.Find(x => x.ClinicNum==ClinicNum);
		}

		private void MakePasswordStored() {
			_butClearPassword=new OpenPmsDental.UI.Button();
			_butClearPassword.Name="butClearPassword";
			_butClearPassword.Text=Lan.g(this,"Clear");
			_butClearPassword.Bounds=new Rectangle(textPassword.Right+LayoutManager.Scale(6),textPassword.Top,LayoutManager.Scale(60),textPassword.Height);
			_butClearPassword.Click+=(sender,e) => {
				textPassword.Text="";
				_isPasswordCleared=true;
				FillPasswordStored();
			};
			LayoutManager.Add(_butClearPassword,this);
			_labelPasswordStored=new Label();
			_labelPasswordStored.Name="labelPasswordStored";
			_labelPasswordStored.TextAlign=ContentAlignment.MiddleLeft;
			_labelPasswordStored.Bounds=new Rectangle(_butClearPassword.Right+LayoutManager.Scale(4),textPassword.Top,label2.Left-_butClearPassword.Right-LayoutManager.Scale(8),textPassword.Height);
			LayoutManager.Add(_labelPasswordStored,this);
		}

		private void FillPasswordStored() {
			if(_labelPasswordStored==null) {
				return;
			}
			bool isStored=GetRowOld()?.Password==ClearinghouseCalls.PasswordNotTold;
			_butClearPassword.Enabled=isStored && !_isPasswordCleared;
			_labelPasswordStored.Text="";
			if(_isPasswordCleared) {
				_labelPasswordStored.Text=Lan.g(this,"Cleared when you save.");
			}
			else if(isStored) {
				_labelPasswordStored.Text=Lan.g(this,"Saved. Blank keeps it.");
			}
			else if(ClinicNum!=0 && string.IsNullOrEmpty(GetRowShown()?.Password) && ClearinghouseHq.Password!="") {
				_labelPasswordStored.Text=Lan.g(this,"The practice's is used.");
			}
		}

		private void FillFields() {
			_clearinghouseClin=null;//Default to null so that if no clinic is found below we will use the defualt HQ options.
			for(int i=0;i<ListClearinghousesClin.Count;i++) {
				if(ListClearinghousesClin[i].ClinicNum==ClinicNum)	{
					_clearinghouseClin=ListClearinghousesClin[i];
				}
			}
			ClearinghouseCur=Clearinghouses.OverrideFields(ClearinghouseHq,_clearinghouseClin);
			textDescription.Text=ClearinghouseCur.Description;
			_boxISA02.Fill(ClearinghouseCur.ISA02,ClearinghouseHqOld.ISA02,ClearinghouseHq.ISA02);
			_boxISA04.Fill(ClearinghouseCur.ISA04,ClearinghouseHqOld.ISA04,ClearinghouseHq.ISA04);
			textISA05.Text=ClearinghouseCur.ISA05;
			textISA07.Text=ClearinghouseCur.ISA07;
			textISA08.Text=ClearinghouseCur.ISA08;
			textISA15.Text=ClearinghouseCur.ISA15;
			textGS03.Text=ClearinghouseCur.GS03;
			textSeparatorData.Text=ClearinghouseCur.SeparatorData;
			textISA16.Text=ClearinghouseCur.ISA16;
			textSeparatorSegment.Text=ClearinghouseCur.SeparatorSegment;
			_boxLocationID.Fill(ClearinghouseCur.LocationID,GetRowOld()?.LocationID,GetRowShown()?.LocationID,practice:ClinicNum==0 ? null : ClearinghouseHq.LocationID);
			textLoginID.Text=ClearinghouseCur.LoginID;
			textPassword.Text=ClearinghouseCalls.GetPasswordShown(ClearinghouseCur.Password);
			_isPasswordCleared=GetRowOld()?.Password==ClearinghouseCalls.PasswordNotTold && GetRowShown()?.Password=="";
			FillPasswordStored();
			textExportPath.Text=ClearinghouseCur.ExportPath;
			textResponsePath.Text=ClearinghouseCur.ResponsePath;
			ODException.SwallowAnyException(() => { SetFormat(ClearinghouseCur.Eformat); });
			ODException.SwallowAnyException(() => { comboCommBridge.SetSelectedEnum(ClearinghouseCur.CommBridge); });
			if(ClearinghouseCur.SenderTIN==""){
				radioSenderOD.Checked=true;
				radioSenderBelow.Checked=false;
				textSenderTIN.Text="";
				textSenderName.Text="";
				textSenderTelephone.Text="";
			}
			else{
				radioSenderOD.Checked=false;
				radioSenderBelow.Checked=true;
				textSenderTIN.Text=ClearinghouseCur.SenderTIN;
				textSenderName.Text=ClearinghouseCur.SenderName;
				textSenderTelephone.Text=ClearinghouseCur.SenderTelephone;
			}
			textModemPort.Text=ClearinghouseCur.ModemPort.ToString();
			textClientProgram.Text=ClearinghouseCur.ClientProgram;
			//checkIsDefault.Checked=ClearinghouseCur.IsDefault;
			textPayors.Text=ClearinghouseCur.Payors;
			if(PrefC.HasClinicsEnabled) {
				labelInfo.Visible=true;
				labelTIN.Font=new System.Drawing.Font(labelTIN.Font,FontStyle.Bold);
				labelSenderName.Font=new System.Drawing.Font(labelSenderName.Font,FontStyle.Bold);
				labelSenderTelephone.Font=new System.Drawing.Font(labelSenderTelephone.Font,FontStyle.Bold);
				labelLoginID.Font=new System.Drawing.Font(labelLoginID.Font,FontStyle.Bold);
				labelPassword.Font=new System.Drawing.Font(labelPassword.Font,FontStyle.Bold);
				labelExportPath.Font=new System.Drawing.Font(labelExportPath.Font,FontStyle.Bold);
				labelReportPath.Font=new System.Drawing.Font(labelReportPath.Font,FontStyle.Bold);
				labelClientProgram.Font=new System.Drawing.Font(labelClientProgram.Font,FontStyle.Bold);
				label2.Font=new System.Drawing.Font(label2.Font,FontStyle.Bold);
			}
			if(ClinicNum!=0) {
				textDescription.ReadOnly=true;
				textISA02.ReadOnly=true;
				textISA04.ReadOnly=true;
				textISA05.ReadOnly=true;
				textSeparatorData.ReadOnly=true;
				textISA16.ReadOnly=true; ;
				textSeparatorSegment.ReadOnly=true;
				textISA07.ReadOnly=true;
				textISA08.ReadOnly=true;
				textGS03.ReadOnly=true;
				textISA15.ReadOnly=true;
				comboFormat.Enabled=false;
				comboCommBridge.Enabled=false;
				textModemPort.ReadOnly=true;
				textPayors.ReadOnly=true;
				butDelete.Enabled=false;
			}
			else {
				textDescription.ReadOnly=false;
				textISA02.ReadOnly=false;
				textISA04.ReadOnly=false;
				textISA05.ReadOnly=false;
				textSeparatorData.ReadOnly=false;
				textISA16.ReadOnly=false;
				textSeparatorSegment.ReadOnly=false;
				textISA07.ReadOnly=false;
				textISA08.ReadOnly=false;
				textGS03.ReadOnly=false;
				textISA15.ReadOnly=false;
				comboFormat.Enabled=true;
				comboCommBridge.Enabled=true;
				textModemPort.ReadOnly=false;
				textPayors.ReadOnly=false;
				butDelete.Enabled=true;
			}
			FillListBoxEraBehavior();
			listBoxEraBehavior.Enabled=true;
			if(ClearinghouseCur.CommBridge.In(EclaimsCommBridge.ClaimConnect,EclaimsCommBridge.EDS,EclaimsCommBridge.Claimstream,
				EclaimsCommBridge.ITRANS,EclaimsCommBridge.ITRANS2,EclaimsCommBridge.EmdeonMedical,EclaimsCommBridge.EdsMedical))
			{
				listBoxEraBehavior.Enabled=true;
				checkIsClaimExportAllowed.Enabled=true;
				checkIsClaimExportAllowed.Checked=ClearinghouseCur.IsClaimExportAllowed;
			}
			if(ClearinghouseCur.CommBridge.In(EclaimsCommBridge.EDS,EclaimsCommBridge.ClaimConnect)) {
				checkAllowAttachSend.Enabled=true;
				checkAllowAttachSend.Checked=ClearinghouseCur.IsAttachmentSendAllowed;
				if(ClearinghouseCur.CommBridge==EclaimsCommBridge.ClaimConnect) {
					checkSaveAttachments.Checked=PrefC.GetBool(PrefName.SaveDXCAttachments);
					checkSaveDXCSoap.Visible=true;
					checkSaveDXCSoap.Checked=PrefC.GetBool(PrefName.SaveDXCSOAPAsXML);
				}
				else {//EDS
					checkSaveAttachments.Checked=PrefC.GetBool(PrefName.SaveEDSAttachments);
					checkSaveDXCSoap.Visible=false;
				}
			}
			else {
				checkAllowAttachSend.Checked=false;
				checkAllowAttachSend.Enabled=false;
				//Uncheck and disable if not ClaimConnect as this checkbox only applies to ClaimConnect.
				checkSaveDXCSoap.Checked=false;
				checkSaveDXCSoap.Visible=false;
			}
			//Invisible by default, so only need to check if we should make visible on load, rest of checks are handled by CheckChanged event.
			if(checkAllowAttachSend.Checked) {
				if(ClearinghouseCur.CommBridge.In(EclaimsCommBridge.EDS,EclaimsCommBridge.ClaimConnect)) {
					checkSaveAttachments.Visible=true;
				}
			}
			FillDentalXChange();
			UpdateClientProgramLabel();
			FillOpenPmsApi();
			Plugins.HookAddCode(this,"FormClearingHouseEdit.FillFields_end",ClearinghouseCur);
		}

		///<summary>The DentalXChange box, shown only for ClaimConnect: the XConnect switch (per clinic, Open Dental 25.2) and the office's partner
		///identity (one value for the whole office, edited from Unassigned/Default). For ClaimConnect the Location ID box is the XConnect API key.</summary>
		private void FillDentalXChange() {
			bool isClaimConnect=ClearinghouseCur.CommBridge==EclaimsCommBridge.ClaimConnect;
			groupDentalXChange.Visible=isClaimConnect;
			label2.Text=isClaimConnect ? Lan.g(this,"API Key") : Lan.g(this,"Location ID");
			checkEnableXConnect.Checked=ClearinghouseCur.EnableXConnect;
			if(!_isPartnerIdentityLoaded) {
				DxcPartnerIdentity dxcPartnerIdentity=DxcPartnerIdentity.IsKnown() ? DxcPartnerIdentity.GetCur() : null;//READS-SETUP: the OpenPMS API doesn't tell them
				_notShownBoxPartnerClient=new NotShownBox(textPartnerClient);
				_notShownBoxPartnerClient.Fill(dxcPartnerIdentity?.Client);
				_notShownBoxPartnerServiceID=new NotShownBox(textPartnerServiceID);
				_notShownBoxPartnerServiceID.Fill(dxcPartnerIdentity?.ServiceID);
				_isPartnerIdentityLoaded=true;
			}
			textPartnerClient.ReadOnly=ClinicNum!=0;
			textPartnerServiceID.ReadOnly=ClinicNum!=0;
		}

		///<summary>CH-API (docs/specs/clearinghouse-openpms-api.md, 6): with the OpenPMS API chosen there is no login, password, folder or program; a
		///line names this computer's API connection instead.</summary>
		private void FillOpenPmsApi() {
			bool isOpenPmsApi=comboCommBridge.GetSelected<EclaimsCommBridge>()==EclaimsCommBridge.OpenPmsApi;
			ShowOpenPmsApi(isOpenPmsApi,isOpenPmsApi ? OpenPmsApiClearinghouse.GetConnectionText(ApiConnection.GetAddressText()) : "");
			ShowCanada(IsCanadianConnection());
		}

		///<summary>CH-API: the line naming this computer's API connection, in the place of the line about values (shown for the OpenPMS API only).
		///</summary>
		private void MakeLabelApiConnection() {
			_labelApiConnection=new Label();
			_labelApiConnection.Name="labelApiConnection";
			_labelApiConnection.TextAlign=ContentAlignment.MiddleLeft;
			_labelApiConnection.AutoEllipsis=true;
			_labelApiConnection.Visible=false;
			_labelApiConnection.Bounds=new Rectangle(label12.Left,label12.Top,groupBox1.Right-label12.Left,label12.Height);
			LayoutManager.Add(_labelApiConnection,this);
		}

		///<summary>CH-API: shows or hides what the OpenPMS API has no use for, and the connection line (the gallery's API state calls it too). CH-AUTO
		///(docs/specs/clearinghouse-automation-program.md, part B): also ISA02, ISA04, the delimiters with ISA16, Modem Port, Payors and the ERA list
		///hidden, and the values the connection fixes (ISA07, ISA08, GS03, ISA15, the format) read-only; a clinic's edit of the connection is read-only
		///as a whole, since one connection serves every clinic. Other clearinghouses as before.</summary>
		private void ShowOpenPmsApi(bool isOpenPmsApi,string connectionText) {
			List<Control> listControlsHidden=new List<Control>{labelLoginID,textLoginID,labelPassword,textPassword,labelExportPath,textExportPath,
				labelReportPath,textResponsePath,labelClientProgram,textClientProgram,label2,textLocationID,checkIsClaimExportAllowed,
				label32,label31,textISA02,label28,label3,textISA04,groupBox3,label13,label14,textModemPort,label1,textPayors,textBox2,listBoxEraBehavior};
			for(int i=0;i<listControlsHidden.Count;i++) {
				listControlsHidden[i].Visible=!isOpenPmsApi;
			}
			bool isClinic=ClinicNum!=0;
			List<TextBox> listTextBoxesFixed=new List<TextBox>{textISA07,textISA08,textGS03,textISA15};
			for(int i=0;i<listTextBoxesFixed.Count;i++) {
				listTextBoxesFixed[i].ReadOnly=isOpenPmsApi || isClinic;
			}
			comboFormat.Enabled=!isOpenPmsApi && !isClinic;
			bool isClinicOfApi=isOpenPmsApi && isClinic;
			groupBox2.Enabled=!isClinicOfApi;//the sender: the practice's, one for every clinic
			butSave.Enabled=!isClinicOfApi;
			label12.Visible=!isOpenPmsApi;
			if(_labelPasswordStored!=null) {
				_labelPasswordStored.Visible=!isOpenPmsApi;
				_butClearPassword.Visible=!isOpenPmsApi;
			}
			_labelApiConnection.Visible=isOpenPmsApi;
			if(isOpenPmsApi) {
				_labelApiConnection.Text=Lan.g(this,connectionText)
					+(isClinicOfApi ? " "+Lan.g(this,OpenPmsApiClearinghouse.MessageOneConnectionForClinics) : "");
			}
		}

		private void UpdateClientProgramLabel() {
			if(comboCommBridge.GetSelected<EclaimsCommBridge>()==EclaimsCommBridge.DentiCal) {
				labelClientProgram.Text="SFTP Host Name";
			}
			else {
				labelClientProgram.Text="Launch Client Program";
			}
		}

		private void FillListBoxEraBehavior() {
			bool isCanadaEraClearinghouse= comboCommBridge.GetSelected<EclaimsCommBridge>()
				.In(EclaimsCommBridge.Claimstream,EclaimsCommBridge.ITRANS,EclaimsCommBridge.ITRANS2);
			if(!isCanadaEraClearinghouse) {//If US
				LayoutManager.MoveHeight(listBoxEraBehavior,LayoutManager.Scale(30));
			}
			else {
				LayoutManager.MoveHeight(listBoxEraBehavior,LayoutManager.Scale(43));
			}
			listBoxEraBehavior.Items.Clear();
			List<EraBehaviors> listEraBehaviors=new List<EraBehaviors>((EraBehaviors[])Enum.GetValues(typeof(EraBehaviors)));
			if(!isCanadaEraClearinghouse) {//If US
				listEraBehaviors.RemoveAt((int)EraBehaviors.DownloadDoNotReceive);//Do not include DownloadDoNotReceive in non-Canada.
			}
			for(int i=0;i<listEraBehaviors.Count;i++) {
				EraBehaviors eraBehaviors=listEraBehaviors[i];
				string description=eraBehaviors.GetDescription();
				//use comboCommBridge selection to determine if ERA->EOB "translation" necessary
				if(isCanadaEraClearinghouse) {
					description=Regex.Replace(description,"ERA","EOB");
				}
				else if(eraBehaviors==EraBehaviors.DownloadAndReceive) {//This is the only download option available in US.
					description="Download ERAs";
				}
				description=Lan.g("enumEraBehavior",description); //make sure the ERA->EOB replace gets run through translation
				//ODBoxItem<EraBehaviors> listBoxItem=new ODBoxItem<EraBehaviors>(description,behavior);
				listBoxEraBehavior.Items.Add(description,eraBehaviors);
				if(eraBehaviors==ClearinghouseCur.IsEraDownloadAllowed) {
					listBoxEraBehavior.SelectedIndex=i;
				}
			}
			if(listBoxEraBehavior.GetListSelected<EraBehaviors>().Count==0//No selection made above
				&& !isCanadaEraClearinghouse //If US
				&& ClearinghouseCur.IsEraDownloadAllowed!=EraBehaviors.None) //May have been incorrectly set to DownloadDoNotReceive for US in past.
			{
				listBoxEraBehavior.SelectedIndex=listEraBehaviors.IndexOf(EraBehaviors.DownloadAndReceive);//Only valid option besides None.
			}
		}

		///<summary>Pass in a clearinghouse with an unconcealed password. Will do nothing if the password is blank.</summary>
		private void ConcealClearinghousePass(Clearinghouse clearinghouse) {
			string concealedPassword="";
			if(string.IsNullOrEmpty(clearinghouse.Password)) {
				return;
			}
			if(Secrets.ConcealClearinghouse(clearinghouse.Password,out concealedPassword)) {
				clearinghouse.Password=concealedPassword;
			}
		}

		///<summary>Pass in a clearinghouse with a concealed password. Will do nothing if the password is blank.</summary>
		private void RevealClearinghousePass(Clearinghouse clearinghouse) {
			string revealedClearinghousePass=Clearinghouses.GetRevealPassword(clearinghouse.Password);
			if(revealedClearinghousePass!="") {
				clearinghouse.Password=revealedClearinghousePass;
			}
		}

		///<summary>All cached clearinghouses' passwords are NOT hashed. 
		///Hashing in this form only happens when transferring data between the database and the program.</summary>
		private bool SaveToCache() {
			if(_textLimits.IsTooLong()) {
				return false;
			}
			if(!ValidateFields()) {
				return false;
			}
			if(comboCommBridge.GetSelected<EclaimsCommBridge>()==EclaimsCommBridge.OpenPmsApi) {
				//CH-API: 5010 claims only; and the hidden login, password, folders and program are kept empty (no credentials for the API here).
				if(!OpenPmsApiClearinghouse.IsFormatAllowed(GetFormat())) {
					MessageBox.Show(Lan.g(this,OpenPmsApiClearinghouse.MessageFormat));
					return false;
				}
				textLoginID.Text="";
				textPassword.Text="";
				_isPasswordCleared=_labelPasswordStored!=null;
				textExportPath.Text="";
				textResponsePath.Text="";
				textClientProgram.Text="";
				textLocationID.Text="";
				_boxLocationID.IsCleared=true;
				checkIsClaimExportAllowed.Checked=false;
			}
			if(ClinicNum==0) {
				#region HQ Clearinghouse
				ClearinghouseHq.Description=textDescription.Text;
				ClearinghouseHq.ISA02=_boxISA02.GetEntered(ClearinghouseHqOld.ISA02);
				ClearinghouseHq.ISA04=_boxISA04.GetEntered(ClearinghouseHqOld.ISA04);
				ClearinghouseHq.ISA05=textISA05.Text;
				ClearinghouseHq.SenderTIN=textSenderTIN.Text;
				ClearinghouseHq.SenderName=textSenderName.Text;
				ClearinghouseHq.SenderTelephone=textSenderTelephone.Text;
				ClearinghouseHq.ISA07=textISA07.Text;
				ClearinghouseHq.ISA08=textISA08.Text;
				ClearinghouseHq.ISA15=textISA15.Text;
				ClearinghouseHq.GS03=textGS03.Text;
				ClearinghouseHq.SeparatorData=textSeparatorData.Text;
				ClearinghouseHq.ISA16=textISA16.Text;
				ClearinghouseHq.SeparatorSegment=textSeparatorSegment.Text;
				ClearinghouseHq.LoginID=textLoginID.Text;
				ClearinghouseHq.Password=ClearinghouseCalls.GetPasswordEntered(textPassword.Text,ClearinghouseHqOld.Password,null,isClinic:false,_isPasswordCleared);
				ClearinghouseHq.ExportPath=textExportPath.Text;
				ClearinghouseHq.ResponsePath=textResponsePath.Text;
				ClearinghouseHq.Eformat=GetFormat();
				ClearinghouseHq.CommBridge=comboCommBridge.GetSelected<EclaimsCommBridge>();
				ClearinghouseHq.ModemPort=PIn.Byte(textModemPort.Text);
				ClearinghouseHq.ClientProgram=textClientProgram.Text;
				//ClearinghouseHq.IsDefault=checkIsDefault.Checked;
				ClearinghouseHq.Payors=textPayors.Text;
				ClearinghouseHq.IsClaimExportAllowed=checkIsClaimExportAllowed.Checked;
				ClearinghouseHq.IsEraDownloadAllowed=listBoxEraBehavior.GetSelected<EraBehaviors>();
				ClearinghouseHq.IsAttachmentSendAllowed=checkAllowAttachSend.Checked;
				ClearinghouseHq.LocationID=_boxLocationID.GetEntered(ClearinghouseHqOld.LocationID);
				ClearinghouseHq.EnableXConnect=checkEnableXConnect.Checked;
				#endregion
			}
			else { 
				#region Clinic Specific Clearinghouse
				if(_clearinghouseClin==null) {
					_clearinghouseClin=new Clearinghouse();
				}
				//Save Clin Values to ClearinghouseClin, then update ListClinicClearinghousesCur.
				_clearinghouseClin.HqClearinghouseNum=ClearinghouseHq.ClearinghouseNum;
				_clearinghouseClin.ClinicNum=ClinicNum;
				_clearinghouseClin.IsClaimExportAllowed=checkIsClaimExportAllowed.Checked;
				_clearinghouseClin.IsEraDownloadAllowed=listBoxEraBehavior.GetSelected<EraBehaviors>();
				_clearinghouseClin.IsAttachmentSendAllowed=checkAllowAttachSend.Checked;
				_clearinghouseClin.EnableXConnect=checkEnableXConnect.Checked;
				if(textExportPath.Text==ClearinghouseHq.ExportPath) {
					_clearinghouseClin.ExportPath="";//The value is the same as the default.  Save blank so that default can be updated dynamically.
				}
				else {
					_clearinghouseClin.ExportPath=textExportPath.Text;
				}
				if(textSenderTIN.Text==ClearinghouseHq.SenderTIN) {
					_clearinghouseClin.SenderTIN="";//The value is the same as the default.  Save blank so that default can be updated dynamically.
				}
				else {
					_clearinghouseClin.SenderTIN=textSenderTIN.Text;
				}
				_clearinghouseClin.Password=ClearinghouseCalls.GetPasswordEntered(textPassword.Text,GetRowOld()?.Password,ClearinghouseHq.Password,isClinic:true,_isPasswordCleared);
				if(textResponsePath.Text==ClearinghouseHq.ResponsePath) {
					_clearinghouseClin.ResponsePath="";//The value is the same as the default.  Save blank so that default can be updated dynamically.
				}
				else {
					_clearinghouseClin.ResponsePath=textResponsePath.Text;
				}
				if(textClientProgram.Text==ClearinghouseHq.ClientProgram) {
					_clearinghouseClin.ClientProgram="";//The value is the same as the default.  Save blank so that default can be updated dynamically.
				}
				else {
					_clearinghouseClin.ClientProgram=textClientProgram.Text;
				}
				if(textLoginID.Text==ClearinghouseHq.LoginID) {
					_clearinghouseClin.LoginID="";//The value is the same as the default.  Save blank so that default can be updated dynamically.
				}
				else {
					_clearinghouseClin.LoginID=textLoginID.Text;
				}
				//The same as the default is saved blank, so that the default can be updated dynamically
				_clearinghouseClin.LocationID=_boxLocationID.GetEntered(GetRowOld()?.LocationID,ClearinghouseHq.LocationID,isClinic:true);
				if(textSenderName.Text==ClearinghouseHq.SenderName) {
					_clearinghouseClin.SenderName="";//The value is the same as the default.  Save blank so that default can be updated dynamically.
				}
				else {
					_clearinghouseClin.SenderName=textSenderName.Text;
				}
				if(textSenderTelephone.Text==ClearinghouseHq.SenderTelephone) {
					_clearinghouseClin.SenderTelephone="";//The value is the same as the default.  Save blank so that default can be updated dynamically.
				}
				else {
					_clearinghouseClin.SenderTelephone=textSenderTelephone.Text;
				}
				if(ListClearinghousesClin.Exists(x => x.ClinicNum==ClinicNum)) {
					//Update the corresponding clinic entry within the current list of clearinghouses.
					//The clearinghouse overrides feature operates under the assumption that there exists only 1
					//clearinghouse override per clinic. The method UpdateOverridesForClinic() was introduced to simply update all duplicate rows
					//so that if a customer does have 1,000,000 override rows for one clinic, they all will be updated so regardless of which one
					//MySQL hands to the program, it will always be correct. See jobnum 11387 for more details.
					Clearinghouses.SyncOverridesForClinic(ref ListClearinghousesClin,_clearinghouseClin);
				}
				else {//Add the clinic specific clearinghouse if not found in current list of clearinghouses.
					ListClearinghousesClin.Add(_clearinghouseClin);
				}
				#endregion
			}
			if(ClearinghouseCur.CommBridge==EclaimsCommBridge.ClaimConnect && (ClearinghouseCur.LoginID!=textLoginID.Text || ClearinghouseCalls.GetPasswordShown(ClearinghouseCur.Password)!=textPassword.Text
				|| _isPasswordCleared)) {

				Program progamPayConnect=Programs.GetCur(ProgramName.PayConnect);
				if(progamPayConnect.Enabled || PrefC.GetEnum<BillingUseElectronicEnum>(PrefName.BillingUseElectronic)==BillingUseElectronicEnum.EHG) {
					MsgBox.Show(this,"ClaimConnect, PayConnect, and Electronic Billing credentials are usually all changed at the same time when using DentalXChange.");
				}
			}
			return true;
		}

		///<summary>By its value, not by its place: 4010 is not in the list.</summary>
		private ElectronicClaimFormat GetFormat() {
			return comboFormat.SelectedIndex<0 ? ElectronicClaimFormat.None : comboFormat.GetSelected<ElectronicClaimFormat>();
		}

		///<summary>One that is still set to 4010 shows it, and nothing of the list is chosen: it is saved only with another format.</summary>
		private void SetFormat(ElectronicClaimFormat electronicClaimFormat) {
			comboFormat.SetSelectedKey<ElectronicClaimFormat>((long)electronicClaimFormat,x => (long)x,
				x => x==(long)ElectronicClaimFormat.x837D_4010 ? Lan.g(this,ClaimFormat4010.TextShown) : x.ToString());
		}

		private bool ValidateFields() {
			if(comboFormat.SelectedIndex==-1 && ClaimFormat4010.IsUsedBy(ClearinghouseCur)) {
				if(ClinicNum==0) {//for a clinic the format can't be changed: it is the practice's
					MsgBox.Show(this,ClaimFormat4010.TextChooseAnother);
					return false;
				}
			}
			else if(comboFormat.SelectedIndex==-1) {
				MsgBox.Show(this,"Invalid Format.");
				return false;
			}
			if(comboCommBridge.SelectedIndex==-1) {
				MsgBox.Show(this,"Invalid Comm Bridge.");
				return false;
			}
			if(ClinicNum==0) {//HQ
				if(textDescription.Text=="") {
					MsgBox.Show(this,"Description cannot be blank.");//HQ
					return false;
				}
				if(!IsSoftwareNumberValid()) {
					return false;
				}
				if(GetFormat().In(ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst)) {//HQ
					if(textISA02.Text.Length>10) {
						MsgBox.Show(this,"ISA02 must be 10 characters or less.");
						return false;
					}
					if(textISA04.Text.Length>10) {
						MsgBox.Show(this,"ISA04 must be 10 characters or less.");
						return false;
					}
					if(textISA05.Text=="") {
						MsgBox.Show(this,"ISA05 is required.");
						return false;
					}
					if(textISA05.Text!="01" && textISA05.Text!="14" && textISA05.Text!="20" && textISA05.Text!="27" && textISA05.Text!="28"//HQ
					&& textISA05.Text!="29" && textISA05.Text!="30" && textISA05.Text!="33" && textISA05.Text!="ZZ") {
						MsgBox.Show(this,"ISA05 is not valid.");
						return false;
					}
					if(textISA07.Text=="") {//HQ
						MsgBox.Show(this,"ISA07 is required.");
						return false;
					}
					if(textISA07.Text!="01" && textISA07.Text!="14" && textISA07.Text!="20" && textISA07.Text!="27" && textISA07.Text!="28"//HQ
					&& textISA07.Text!="29" && textISA07.Text!="30" && textISA07.Text!="33" && textISA07.Text!="ZZ") {
						MsgBox.Show(this,"ISA07 not valid.");
						return false;
					}
					if(textISA08.Text.Length<2) {//HQ
						MsgBox.Show(this,"ISA08 not valid.");
						return false;
					}
					if(textISA15.Text!="T" && textISA15.Text!="P") {//HQ
						MsgBox.Show(this,"ISA15 not valid.");
						return false;
					}
					if(textGS03.Text.Length<2) {//HQ
						MsgBox.Show(this,"GS03 is required.");
						return false;
					}
					if(textSeparatorData.Text!="" && !Regex.IsMatch(textSeparatorData.Text,"^[0-9A-F]{2}$",RegexOptions.IgnoreCase)) {//HQ
						MsgBox.Show(this,"Data element separator must be a valid 2 digit hexadecimal number or blank.");
						return false;
					}
					if(textISA16.Text!="" && !Regex.IsMatch(textISA16.Text,"^[0-9A-F]{2}$",RegexOptions.IgnoreCase)) {//HQ
						MsgBox.Show(this,"Component element separator must be a valid 2 digit hexadecimal number or blank.");
						return false;
					}
					if(textSeparatorSegment.Text!="" && !Regex.IsMatch(textSeparatorSegment.Text,"^[0-9A-F]{2}$",RegexOptions.IgnoreCase)) {//HQ
						MsgBox.Show(this,"Segment terminator must be a valid 2 digit hexadecimal number or blank.");
						return false;
					}
					if(GetFormat()==ElectronicClaimFormat.None) {//HQ
						if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Format not selected. Claims will not send. Continue anyway?")) {
							return false;
						}
					}
				}
			}//end HQ
			//X12-SENDER (lead fix at the merge): upstream refused a Sender TIN for Emdeon (ISA08 0135WCH00), because Emdeon took Open Dental Inc
			//as the submitter. The practice is always the sender now, either through its billing provider (blank Sender TIN) or through the
			//submitter ID Emdeon gives it (entered below), so both are allowed. Emdeon may need the practice registered as its submitter first.
			if(GetFormat().In(ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst)) {//Clinic
				if(radioSenderBelow.Checked) {
					if(textSenderTIN.Text.Length<2) {
						MsgBox.Show(this,"Sender TIN is required.");
						return false;
					}
					if(textSenderName.Text=="") {
						MsgBox.Show(this,"Sender Name is required.");
						return false;
					}
					if(!Regex.IsMatch(textSenderTelephone.Text,@"^\d{10}$")) {
						MsgBox.Show(this,"Sender telephone must be 10 digits with no punctuation.");
						return false;
					}
				}	
			}
			
			//todo: Check all parts of program to allow either trailing slash or not
			if((checkIsClaimExportAllowed.Checked || IsCanadianConnection()) && textExportPath.Text!="") {
				bool hasResult=CheckOrCreateDirectory(textExportPath.Text,pathName:"Export");
				if(!hasResult) {
					return false;
				}
			}
			if(textResponsePath.Text!="") {//Clinic
				bool hasResult=CheckOrCreateDirectory(textResponsePath.Text,pathName:"Report");
				if(!hasResult) {
					return false;
				}
			}
			/*if(comboFormat.SelectedIndex==(int)ElectronicClaimFormat.X12){
				if(textISA08.Text!="BCBSGA"
					&& textISA08.Text!="100000"//Medicaid of GA
					&& textISA08.Text!="0135WCH00"//WebMD
					&& textISA08.Text!="330989922"//WebClaim
					&& textISA08.Text!="RECS"
					&& textISA08.Text!="AOS"
					&& textISA08.Text!="PostnTrack"
					)
				{
					if(!MsgBox.Show(this,true,"Clearinghouse ID not recognized. Continue anyway?")){
						return;
					}
				}
			}*/
			return true;
		}

		private bool CheckOrCreateDirectory(string directoryName,string pathName) {
			bool didDirectoryExist=false;
			didDirectoryExist=Directory.Exists(directoryName);
			if(didDirectoryExist || !MsgBox.Show(this,MsgBoxButtons.YesNo,pathName+" path does not exist. Attempt to create?")) {
				return true;//Nothing to create.
			}
			try {
				Directory.CreateDirectory(directoryName);
				MsgBox.Show(this,"Folder created.");
			}
			catch {
				string message = "Not able to create folder "+directoryName+".  Continue anyway?";
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,message)) {
					return false;//Could not create directory.
				}
			}
			return true;//Directory was created or exiting without creating.
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			if(_clinicNumLastSelected==comboClinic.ClinicNumSelected) {
				return;//Selection did not change.
			}
			if(!SaveToCache()) {//Validation failed.
				comboClinic.ClinicNumSelected=_clinicNumLastSelected;//Revert selection.
				return;
			}
			_clinicNumLastSelected=comboClinic.ClinicNumSelected;
			ClinicNum=_clinicNumLastSelected;
			FillFields();
		}
		
		private void comboCommBridge_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboCommBridge.GetSelected<EclaimsCommBridge>()==EclaimsCommBridge.BCBSGA) {
				//Still listed, so that the list keeps the stored numbers and a stored row shows its value, but the dial-up terminal was removed (BCBSGA-CUT).
				MessageBox.Show(Lan.g("Eclaims",OpenPmsDentalBusiness.Eclaims.Eclaims.BCBSGA_NOT_AVAILABLE_MESSAGE));
			}
			FillListBoxEraBehavior();//Update ERA/EOB list box, specifically for if we print ERA vs EOB.
			bool hasEclaimsEnabled= comboCommBridge.GetSelected<EclaimsCommBridge>().In(
				EclaimsCommBridge.ClaimConnect,EclaimsCommBridge.EDS,EclaimsCommBridge.Claimstream,
				EclaimsCommBridge.ITRANS,EclaimsCommBridge.ITRANS2,
				EclaimsCommBridge.EmdeonMedical,EclaimsCommBridge.EdsMedical);
			listBoxEraBehavior.Enabled=hasEclaimsEnabled;
			checkIsClaimExportAllowed.Enabled=hasEclaimsEnabled;
			UpdateClientProgramLabel();
			if(comboCommBridge.GetSelected<EclaimsCommBridge>()==EclaimsCommBridge.OpenPmsApi) {
				ApplyOpenPmsApiSetup();
			}
			FillOpenPmsApi();
		}

		///<summary>CH-API (design section 6; owner, 2026-12-14): choosing OpenPMS API sets what it needs over the values there (the receiver
		///ZZ / OPENPMSAPI, ISA15 P, a 5010 format) and makes the practice the sender when no sender is set (OpenPmsApiClearinghouse.ApplySetup).
		///</summary>
		private void ApplyOpenPmsApiSetup() {
			Clearinghouse clearinghouse=new Clearinghouse();
			clearinghouse.Eformat=GetFormat();
			clearinghouse.ISA05=textISA05.Text;
			clearinghouse.SenderTIN=radioSenderOD.Checked ? "" : textSenderTIN.Text;
			clearinghouse.SenderName=textSenderName.Text;
			clearinghouse.SenderTelephone=textSenderTelephone.Text;
			OpenPmsApiClearinghouse.ApplySetup(clearinghouse);
			textISA05.Text=clearinghouse.ISA05;
			textISA07.Text=clearinghouse.ISA07;
			textISA08.Text=clearinghouse.ISA08;
			textGS03.Text=clearinghouse.GS03;
			textISA15.Text=clearinghouse.ISA15;
			SetFormat(clearinghouse.Eformat);
			if(clearinghouse.SenderTIN=="") {
				radioSenderOD.Checked=true;
				radioSenderBelow.Checked=false;
				textSenderTIN.Text="";
				textSenderName.Text="";
				textSenderTelephone.Text="";
			}
		}

		private void comboFormat_SelectedIndexChanged(object sender,EventArgs e) {
			//Phone number cannot include punctuation when one of these formats is selected.
			if(GetFormat().In(ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst)) {
				textSenderTelephone.IsFormattingEnabled=false;
			}
			else {
				textSenderTelephone.IsFormattingEnabled=true;
			}
			ShowSoftwareNumber();
		}

		private void radio_Click(object sender,EventArgs e) {
			if(radioSenderOD.Checked) {
				textSenderTIN.Text="";
				textSenderName.Text="";
				textSenderTelephone.Text="";
			}
			else {
				textSenderTIN.Text=ClearinghouseCur.SenderTIN;
				textSenderName.Text=ClearinghouseCur.SenderName;
				textSenderTelephone.Text=ClearinghouseCur.SenderTelephone;
			}
		}

		private void checkAllowAttachSend_CheckedChanged(object sender,EventArgs e) {
			if(ClearinghouseCur.CommBridge.In(EclaimsCommBridge.EDS,EclaimsCommBridge.ClaimConnect)) {
				checkSaveAttachments.Visible=checkAllowAttachSend.Checked;
			}
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"This clearinghouse will be deleted for all clinics.  Continue?")){
				return;
			}
			if(!InsuranceL.TrySave(() => Clearinghouses.Delete(ClearinghouseHq))) {
				return;
			}
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS: the API took it out of the practice's defaults
				DataValid.SetInvalidNoSignal(InvalidType.Prefs);
				ClearinghouseCur=null;
				DialogResult=DialogResult.OK;
				return;
			}
			PrefsL.TrySave(() => {
				if(Clearinghouses.ClearDefaults(ClearinghouseHq.ClearinghouseNum)) {
					DataValid.SetInvalid(InvalidType.Prefs);
				}
			});
			ClearinghouseCur=null;
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(!SaveToCache()) {//Validation failed.
				return;//Block user from leaving.
			}
			CanadaL.TellWhenSwitchedOn(this,ClearinghouseHq,wasOn:!IsNew && Canadian.IsConnection(ClearinghouseHqOld.CommBridge));
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				if(SaveRouted()) {
					SavePreferences();
					DialogResult=DialogResult.OK;
				}
				return;
			}
			//When saving, hash all passwords.
			ConcealClearinghousePass(ClearinghouseHq);
			ListClearinghousesClin.ForEach(x => {
				ConcealClearinghousePass(x);
			});
			ConcealClearinghousePass(ClearinghouseHqOld);
			ListClearinghousesClinOld.ForEach(x => {
				ConcealClearinghousePass(x);
			});
			if(IsNew) {
				long clearinghouseNumNew=Clearinghouses.Insert(ClearinghouseHq);
				for(int i=0;i<ListClearinghousesClin.Count;i++) {
					ListClearinghousesClin[i].HqClearinghouseNum=clearinghouseNumNew;
				}
			}
			else {
				Clearinghouses.Update(ClearinghouseHq,ClearinghouseHqOld);
			}
			Clearinghouses.Sync(ListClearinghousesClin,ListClearinghousesClinOld);
			List<string> listXConnectLogLines=Clearinghouses.GetXConnectChangeLogLines(ClearinghouseHqOld,ClearinghouseHq,ListClearinghousesClinOld,
				ListClearinghousesClin,clinicNum => Clinics.GetAbbr(clinicNum));
			for(int i=0;i<listXConnectLogLines.Count;i++) {
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,listXConnectLogLines[i]);
			}
			//After saving, reveal all passwords.
			RevealClearinghousePass(ClearinghouseHq);
			for(int i=0;i<ListClearinghousesClin.Count;i++) {
				RevealClearinghousePass(ListClearinghousesClin[i]);
			}
			//Reveal the "olds" just in case someone uses them outside this form.
			RevealClearinghousePass(ClearinghouseHqOld);
			for(int i=0;i<ListClearinghousesClinOld.Count;i++) {
				RevealClearinghousePass(ListClearinghousesClinOld[i]);
			}
			SavePreferences();
			DialogResult=DialogResult.OK;
		}

		///<summary>MA-ROUTE-INS: the practice's row and the clinics' in one request, with the passwords that were typed. The API stores them concealed and writes the lines
		///about XConnect. False when it was refused, which was shown.</summary>
		private bool SaveRouted() {
			string textNeededAgain="";
			bool isSaved=InsuranceL.TrySave(() => {
				try {
					ClearinghouseCalls.Save(ClearinghouseHq,ClearinghouseHqOld,ListClearinghousesClin,ListClearinghousesClinOld,IsNew);
				}
				catch(ApiException ex) when(ex.Code==ClearinghouseCalls.CodeNeededAgain) {
					textNeededAgain=ClearinghouseCalls.GetTextNeededAgain(ex,label2.Text,x => ListClinics.Exists(y => y.ClinicNum==x),x => Clinics.GetAbbr(x));
					if(textNeededAgain=="") {
						throw;//it names no value: the API's own words are shown
					}
				}
			});
			if(textNeededAgain!="") {
				MsgBox.Show(textNeededAgain);
				return false;
			}
			return isSaved;
		}

		///<summary>The window's settings that are no part of the clearinghouse.</summary>
		private void SavePreferences() {
			//If the DXC attachment saving preferences changed send a signal to have all clients update their preference cache.
			bool isSaved=PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				bool hasPrefChanged=Prefs.UpdateBool(PrefName.SaveDXCSOAPAsXML,checkSaveDXCSoap.Checked);//Can't do this in the if check or we risk not running the right side of the OR.
				//The partner identity is a setting of the program's own: ForkSettings.Save writes its security-log entry (no values) and the signal.
				if(_isPartnerIdentityLoaded) {
					if(_notShownBoxPartnerClient.IsNotShown) {
						if(textPartnerClient.Text.Trim()!="" || textPartnerServiceID.Text.Trim()!="") {//emptied on purpose: nothing to tell
							PreferenceSave.AfterStoredValueReplaced(() => MsgBox.Show(this,"DentalXChange: another Client or Service ID was stored before. It was replaced by what you typed."));
						}
						DxcPartnerIdentity.SaveTyped(_notShownBoxPartnerClient.IsKept ? null : textPartnerClient.Text,_notShownBoxPartnerServiceID.IsKept ? null : textPartnerServiceID.Text);
					}
					else {
						DxcPartnerIdentity.Save(textPartnerClient.Text,textPartnerServiceID.Text);
					}
				}
				if(ClearinghouseCur.CommBridge==EclaimsCommBridge.ClaimConnect) {
					hasPrefChanged|=Prefs.UpdateBool(PrefName.SaveDXCAttachments,checkSaveAttachments.Checked);
				}
				else if(ClearinghouseCur.CommBridge==EclaimsCommBridge.EDS) {
					hasPrefChanged|=Prefs.UpdateBool(PrefName.SaveEDSAttachments,checkSaveAttachments.Checked);
				}
	  		if(hasPrefChanged) {
					DataValid.SetInvalid(InvalidType.Prefs);
				}
			});
			if(!isSaved) {//the window closes, for the clearinghouse is saved
				MsgBox.Show(this,"The clearinghouse was saved, but these settings were not: the DentalXChange partner's Client and Service ID, Save Attachments to Imaging Module, and Save DXC Transmissions. "
					+"Open the clearinghouse again to change them.");
			}
		}

	}
}