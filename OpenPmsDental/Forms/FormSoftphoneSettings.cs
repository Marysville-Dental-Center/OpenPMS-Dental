// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	///<summary>Setup > Manage > Softphone (CRM-3a, docs/specs/crm.md section 4.1.4): this workstation's softphone, on or off, and its own third-party SIP
	///device in the phone system (owner, 2026-11-29: one device per workstation, in a ring group), saved in softphone.xml beside FreeDentalConfig.xml with the password protected for this computer. Test registers with what is
	///typed. Controls are built in code (no designer file).</summary>
	public class FormSoftphoneSettings:FormODBase {
		#region Fields
		private readonly SoftphoneService _softphoneService;
		private readonly SoftphoneSettings _settings;
		private bool _isRestartNeeded;
		private bool _isTesting;
		private UI.CheckBox checkEnabled;
		private TextBox textServer;
		private ValidNum textPort;
		private UI.ComboBox comboTransport;
		private TextBox textUser;
		private TextBox textPassword;
		private Label labelPasswordNote;
		private UI.CheckBox checkVerify;
		private UI.ComboBox comboSrtp;
		///<summary>CRM-3c: the dial prefix, read from and saved to the OpenPMS API's softphone record of this workstation (owner, 2026-11-30: its one
		///home); enabled only once the record has been read.</summary>
		private TextBox textDialPrefix;
		private Label labelDialPrefixNote;
		///<summary>The prefix as read from the API (state, value and ETag), or null while it is being read.</summary>
		private SoftphoneDialPrefix _dialPrefixRead;
		private bool _isSaving;
		private UI.Button butTest;
		private Label labelTestResult;
		private UI.Button butOK;
		private UI.Button butCancel;
		#endregion Fields

		public FormSoftphoneSettings(SoftphoneService softphoneService) {
			_softphoneService=softphoneService;
			_settings=softphoneService.Settings;
			BuildControls();
			Fill();
			InitializeLayoutManager();
			Lan.F(this);
			FormClosed+=FormSoftphoneSettings_FormClosed;
			Shown+=FormSoftphoneSettings_Shown;
		}

		#region Methods - Build
		private void BuildControls() {
			SuspendLayout();
			//On the layout grid (UiGrid): label + field rows one pitch apart, check box rows the check box height, each section a section gap under
			//the one before with its heading a row gap over its rows, the bar a section gap under the last row.
			int xLabel=UiGrid.PAD;
			int widthLabel=150;
			int xField=xLabel+widthLabel+UiGrid.LABEL_GAP;
			int widthField=300;
			int y=UiGrid.PAD;
			int heightHeading=20;
			int tabIndex=0;
			Label AddLabel(string name,string text,int yRow) {
				Label label=new Label { Name=name,Text=text,Location=new Point(xLabel,yRow),Size=new Size(widthLabel,UiGrid.FIELD_HEIGHT),TextAlign=ContentAlignment.MiddleRight };
				Controls.Add(label);
				return label;
			}
			Label AddNote(string name,string text,int yRow,int lines) {
				Label label=new Label { Name=name,Text=text,Location=new Point(xField,yRow),Size=new Size(widthField,UiGrid.CHECK_HEIGHT*lines),ForeColor=UiTheme.TextSecondary,
					TextAlign=ContentAlignment.TopLeft };
				Controls.Add(label);
				return label;
			}
			void AddHeading(string name,string text,int yRow) {
				Controls.Add(new Label { Name=name,Text=text,Location=new Point(xLabel,yRow),Size=new Size(widthLabel+UiGrid.LABEL_GAP+widthField,heightHeading),
					TextAlign=ContentAlignment.BottomLeft,Font=UiTheme.FontTitle });
			}
			AddHeading("labelHeadingWorkstation","This workstation",y);
			y+=heightHeading+UiGrid.ROW_GAP;
			checkEnabled=new UI.CheckBox { Name="checkEnabled",Text="Softphone on",Location=new Point(xField,y),Size=new Size(widthField,UiGrid.CHECK_HEIGHT),
				CheckAlign=ContentAlignment.MiddleLeft,TabIndex=tabIndex++ };
			Controls.Add(checkEnabled);
			y+=UiGrid.CHECK_HEIGHT+UiGrid.ROW_GAP;
			AddNote("labelEnabledNote","Off by default. The phone system's ring group rings every workstation's softphone together.",y,2);
			y+=UiGrid.CHECK_HEIGHT*2+UiGrid.SECTION_GAP;
			AddHeading("labelHeadingAccount","This workstation's SIP device in the phone system",y);
			y+=heightHeading+UiGrid.ROW_GAP;
			AddLabel("labelServer","SIP server",y);
			textServer=new TextBox { Name="textServer",Location=new Point(xField,y),Size=new Size(widthField,UiGrid.FIELD_HEIGHT),MaxLength=SoftphoneSettings.MaxServerLength,
				TabIndex=tabIndex++ };
			Controls.Add(textServer);
			y+=UiGrid.PITCH;
			AddLabel("labelTransport","Transport",y);
			comboTransport=new UI.ComboBox { Name="comboTransport",Location=new Point(xField,y),Size=new Size(widthField,UiGrid.FIELD_HEIGHT),TabIndex=tabIndex++ };
			comboTransport.SelectionChangeCommitted+=ComboTransport_SelectionChangeCommitted;
			Controls.Add(comboTransport);
			y+=UiGrid.PITCH;
			AddLabel("labelPort","Port",y);
			textPort=new ValidNum { Name="textPort",Location=new Point(xField,y),Size=new Size(70,UiGrid.FIELD_HEIGHT),MinVal=1,MaxVal=65535,TabIndex=tabIndex++ };
			Controls.Add(textPort);
			y+=UiGrid.PITCH;
			AddLabel("labelUser","User name",y);
			textUser=new TextBox { Name="textUser",Location=new Point(xField,y),Size=new Size(widthField,UiGrid.FIELD_HEIGHT),MaxLength=SoftphoneSettings.MaxUserLength,
				TabIndex=tabIndex++ };
			Controls.Add(textUser);
			y+=UiGrid.PITCH;
			AddLabel("labelPassword","Password",y);
			textPassword=new TextBox { Name="textPassword",Location=new Point(xField,y),Size=new Size(widthField,UiGrid.FIELD_HEIGHT),
				MaxLength=SoftphoneSettings.MaxPasswordLength,UseSystemPasswordChar=true,TabIndex=tabIndex++ };
			Controls.Add(textPassword);
			y+=UiGrid.PITCH;
			labelPasswordNote=AddNote("labelPasswordNote","",y,2);
			y+=UiGrid.CHECK_HEIGHT*2+UiGrid.ROW_GAP;
			checkVerify=new UI.CheckBox { Name="checkVerify",Text="Check the phone system's certificate (TLS)",Location=new Point(xField,y),
				Size=new Size(widthField,UiGrid.CHECK_HEIGHT),CheckAlign=ContentAlignment.MiddleLeft,TabIndex=tabIndex++ };
			Controls.Add(checkVerify);
			y+=UiGrid.CHECK_HEIGHT+UiGrid.ROW_GAP;
			AddLabel("labelSrtp","Encrypted calls (SRTP)",y);
			comboSrtp=new UI.ComboBox { Name="comboSrtp",Location=new Point(xField,y),Size=new Size(widthField,UiGrid.FIELD_HEIGHT),TabIndex=tabIndex++ };
			Controls.Add(comboSrtp);
			y+=UiGrid.PITCH;
			//CRM-3c (docs/specs/click-to-call.md, section 10): the dial prefix of click to call, kept in the OpenPMS API.
			AddLabel("labelDialPrefix","Dial prefix",y);
			textDialPrefix=new TextBox { Name="textDialPrefix",Location=new Point(xField,y),Size=new Size(70,UiGrid.FIELD_HEIGHT),MaxLength=CallNumber.MaxPrefixLength,
				TabIndex=tabIndex++,Enabled=false };
			Controls.Add(textDialPrefix);
			y+=UiGrid.PITCH;
			labelDialPrefixNote=AddNote("labelDialPrefixNote","",y,3);
			y+=UiGrid.CHECK_HEIGHT*3+UiGrid.SECTION_GAP;
			AddHeading("labelHeadingTest","Test",y);
			y+=heightHeading+UiGrid.ROW_GAP;
			butTest=new UI.Button { Name="butTest",Text="Test",Location=new Point(xField,y),Size=new Size(75,26),TabIndex=tabIndex++ };
			butTest.Click+=ButTest_Click;
			Controls.Add(butTest);
			y+=26+UiGrid.ROW_GAP;
			labelTestResult=AddNote("labelTestResult","Registers with the phone system using what is typed above. The softphone of this workstation stops for the test.",y,3);
			y+=UiGrid.CHECK_HEIGHT*3+UiGrid.SECTION_GAP;
			int xRight=xField+widthField;
			butCancel=new UI.Button { Name="butCancel",Text="Cancel",Location=new Point(xRight-75,y),Size=new Size(75,26),TabIndex=21 };
			butCancel.Click+=(sender,e) => { DialogResult=DialogResult.Cancel; };
			Controls.Add(butCancel);
			butOK=new UI.Button { Name="butOK",Text="OK",Location=new Point(xRight-75-UiGrid.DIALOG_GAP-75,y),Size=new Size(75,26),TabIndex=20 };
			butOK.Click+=ButOK_Click;
			Controls.Add(butOK);
			ClientSize=new Size(xRight+UiGrid.PAD,y+26+UiGrid.PAD);
			Name="FormSoftphoneSettings";
			Text="Softphone Settings";
			StartPosition=FormStartPosition.CenterParent;
			ResumeLayout(false);
		}

		private void Fill() {
			checkEnabled.Checked=_settings.IsEnabled;
			textServer.Text=_settings.Server;
			comboTransport.Items.Add(Lan.g(this,"TLS (encrypted, preferred)"));
			comboTransport.Items.Add(Lan.g(this,"TCP"));
			comboTransport.Items.Add(Lan.g(this,"UDP"));
			comboTransport.SelectedIndex=TransportToIndex(_settings.Transport);
			textPort.Value=_settings.Port;
			textUser.Text=_settings.UserName;
			labelPasswordNote.Text=_settings.HasPassword ? Lan.g(this,"A password is saved (protected for this computer). Type one only to change it.")
				: Lan.g(this,"The password of the phone system's third-party SIP device.");
			checkVerify.Checked=_settings.VerifyServerCertificate;
			//Optional first: a softphone that requires SRTP gets 488 Not Acceptable Here from a phone system that offers plain RTP.
			comboSrtp.Items.Add(Lan.g(this,"Optional (preferred)"));
			comboSrtp.Items.Add(Lan.g(this,"Off"));
			comboSrtp.Items.Add(Lan.g(this,"Required"));
			comboSrtp.SelectedIndex=_settings.SrtpMode==SipSrtpMode.Off ? 1 : _settings.SrtpMode==SipSrtpMode.Mandatory ? 2 : 0;
			labelDialPrefixNote.Text=Lan.g(this,"Reading the dial prefix from the OpenPMS API...");
			if(!_softphoneService.IsInstalled) {
				labelTestResult.Text=Lan.g(this,"The softphone is not installed on this workstation (opms_sip.dll is missing).");
				butTest.Enabled=false;
			}
			else if(_softphoneService.SettingsProblem!="") {
				labelTestResult.Text=Lan.g(this,"The saved settings were refused: ")+_softphoneService.SettingsProblem;
			}
		}
		#endregion Methods - Build

		///<summary>CRM-3c: reads this workstation's dial prefix from the OpenPMS API (its one home); the field is enabled only when it was read.</summary>
		private async void FormSoftphoneSettings_Shown(object sender,EventArgs e) {
			await ReadDialPrefixAsync();
		}

		///<summary>Reads the dial prefix and shows it. Public for the tests and the gallery, which run the window without showing it.</summary>
		public async System.Threading.Tasks.Task ReadDialPrefixAsync() {
			try {
				SoftphoneDialPrefix softphoneDialPrefix=await _softphoneService.DialPrefixStore.ReadAsync(System.Threading.CancellationToken.None);
				if(IsDisposed) {
					return;
				}
				ShowDialPrefix(softphoneDialPrefix);
			}
			catch(InvalidOperationException ex) {
				Logger.WriteLine("Softphone: the dial prefix could not be read: "+ex.Message,"Softphone");
				if(!IsDisposed) {
					ShowDialPrefix(new SoftphoneDialPrefix(SoftphoneDialPrefixState.Unreachable,problem:Lan.g(this,"The dial prefix could not be read.")));
				}
			}
		}

		private void ShowDialPrefix(SoftphoneDialPrefix softphoneDialPrefix) {
			_dialPrefixRead=softphoneDialPrefix;
			bool isRead=softphoneDialPrefix.State==SoftphoneDialPrefixState.Read;
			//No record (404): a user who may change it types the prefix, and OK creates the record with it.
			bool isNoRecord=softphoneDialPrefix.State==SoftphoneDialPrefixState.NoRecord;
			textDialPrefix.Text=softphoneDialPrefix.Prefix;
			textDialPrefix.Enabled=isRead || isNoRecord && FuncCanEditDialPrefix();
			//The API changes it only for a user with Setup or Phone Extension (updateCommSoftphone); anyone else sees it read-only, with the reason.
			textDialPrefix.ReadOnly=!FuncCanEditDialPrefix();
			labelDialPrefixNote.ForeColor=UiTheme.TextSecondary;
			if(isNoRecord && !textDialPrefix.ReadOnly) {
				labelDialPrefixNote.Text=Lan.g(this,"The OpenPMS API has no softphone record for this workstation yet: a prefix typed here creates it. Usually empty.");
			}
			else if(softphoneDialPrefix.Problem!="") {
				labelDialPrefixNote.Text=Lan.g(this,softphoneDialPrefix.Problem);
			}
			else if(textDialPrefix.ReadOnly) {
				labelDialPrefixNote.Text=Lan.g(this,"Kept for this workstation in the OpenPMS API. Changing it needs the Setup or Phone Extension permission.");
			}
			else {
				labelDialPrefixNote.Text=Lan.g(this,"Digits the phone system needs before an outside number, such as 9. Usually empty. Kept for this workstation in the OpenPMS API.");
			}
		}

		///<summary>Whether this user may change the dial prefix; the gallery and the tests set it (no user is signed in there).</summary>
		public Func<bool> FuncCanEditDialPrefix { get; set; }=CanEditDialPrefix;

		///<summary>The permission updateCommSoftphone needs: Setup or Phone Extension.</summary>
		private static bool CanEditDialPrefix() {
			return Security.IsAuthorized(EnumPermType.Setup,true) || Security.IsAuthorized(EnumPermType.PhoneExtension,true);
		}

		///<summary>CRM-3c: saves a changed dial prefix to the OpenPMS API with the ETag read (with no record, without one: the API creates the record).
		///False (with the reason shown) when it was refused.</summary>
		private async System.Threading.Tasks.Task<bool> SaveDialPrefixAsync() {
			if(_dialPrefixRead==null || _dialPrefixRead.State!=SoftphoneDialPrefixState.Read && _dialPrefixRead.State!=SoftphoneDialPrefixState.NoRecord) {
				return true;//nothing read, so nothing can have changed
			}
			string prefix=textDialPrefix.Text.Trim();
			if(prefix==_dialPrefixRead.Prefix || textDialPrefix.ReadOnly) {
				return true;
			}
			if(!CallNumber.IsValidPrefix(prefix)) {
				MsgBox.Show(this,"The dial prefix may have at most 8 characters, only digits, * and #.");
				return false;
			}
			try {
				ShowDialPrefix(await _softphoneService.DialPrefixStore.SaveAsync(prefix,_dialPrefixRead.ETag,System.Threading.CancellationToken.None));
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Softphone dial prefix of this workstation changed in the OpenPMS API."));
				return true;
			}
			catch(OpenPmsDentalBusiness.Api.ApiPreconditionFailedException) {
				//412: someone else changed the record since it was read. It is read again, and the user checks the prefix and saves again.
				await ReadDialPrefixAsync();
				MessageBox.Show(this,Lan.g(this,"Someone else changed this workstation's softphone settings in the OpenPMS API after this window read them. The dial prefix was read again: check it and press OK again."));
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,Lan.g(this,"The dial prefix could not be saved in the OpenPMS API: ")+ex.Message);
			}
			catch(Exception ex) when(ex is ArgumentException || ex is InvalidOperationException) {
				MessageBox.Show(this,Lan.g(this,"The dial prefix could not be saved: ")+ex.Message);
			}
			return false;
		}

		private static int TransportToIndex(SipTransportKind transport) {
			return transport==SipTransportKind.Tcp ? 1 : transport==SipTransportKind.Udp ? 2 : 0;
		}

		private SipTransportKind IndexToTransport() {
			return comboTransport.SelectedIndex==1 ? SipTransportKind.Tcp : comboTransport.SelectedIndex==2 ? SipTransportKind.Udp : SipTransportKind.Tls;
		}

		private void ComboTransport_SelectionChangeCommitted(object sender,EventArgs e) {
			//The usual port of the transport, unless another one was typed.
			if(textPort.Value==SoftphoneSettings.DefaultPortTls || textPort.Value==SoftphoneSettings.DefaultPortPlain) {
				textPort.Value=SoftphoneSettings.GetDefaultPort(IndexToTransport());
			}
			checkVerify.Enabled=IndexToTransport()==SipTransportKind.Tls;
		}

		///<summary>The settings as typed, or null with the problems shown.</summary>
		private SoftphoneSettings GetSettingsTyped(out string password) {
			password=textPassword.Text;
			if(!textPort.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return null;
			}
			SoftphoneSettings settings=_settings.Copy();
			settings.IsEnabled=checkEnabled.Checked;
			settings.Server=textServer.Text.Trim();
			settings.Transport=IndexToTransport();
			settings.Port=textPort.Value;
			settings.UserName=textUser.Text.Trim();
			settings.VerifyServerCertificate=checkVerify.Checked;
			settings.SrtpMode=comboSrtp.SelectedIndex==1 ? SipSrtpMode.Off : comboSrtp.SelectedIndex==2 ? SipSrtpMode.Mandatory : SipSrtpMode.Optional;
			List<string> listProblems=settings.GetProblems();
			if(password!="" && !SoftphoneSettings.IsValidPassword(password)) {
				listProblems.Add(Lan.g(this,"The password is too long or has control characters."));
			}
			if(settings.IsEnabled && listProblems.Count>0 || !settings.IsEnabled && (settings.Server!="" && !SoftphoneSettings.IsValidServer(settings.Server)
				|| settings.UserName!="" && !SoftphoneSettings.IsValidUser(settings.UserName)))
			{
				MessageBox.Show(this,string.Join("\r\n",listProblems));
				return null;
			}
			if(password=="" && !_settings.TryGetPassword(out password)) {
				password="";//saved on another computer: it has to be typed again
			}
			return settings;
		}

		private async void ButTest_Click(object sender,EventArgs e) {
			if(_isTesting) {
				return;
			}
			try {
				SoftphoneSettings settings=GetSettingsTyped(out string password);
				if(settings==null) {
					return;
				}
				if(!SoftphoneSettings.IsValidServer(settings.Server) || !SoftphoneSettings.IsValidUser(settings.UserName)) {
					MsgBox.Show(this,"Type the SIP server and the user name first.");
					return;
				}
				_isTesting=true;
				_isRestartNeeded=true;
				butTest.Enabled=false;
				butOK.Enabled=false;
				labelTestResult.ForeColor=UiTheme.TextSecondary;
				labelTestResult.Text=Lan.g(this,"Registering...");
				SoftphoneRegistration registration=await _softphoneService.TestAsync(settings,password,TimeSpan.FromSeconds(40));
				bool isRegistered=registration.State==SoftphoneRegistrationState.Registered;
				labelTestResult.ForeColor=isRegistered ? UiTheme.Success : UiTheme.Danger;
				labelTestResult.Text=isRegistered ? Lan.g(this,"Registered: the phone system accepted the account.") : registration.GetText(settings.Transport);
			}
			catch(SoftphoneException ex) {
				labelTestResult.ForeColor=UiTheme.Danger;
				labelTestResult.Text=ex.Message;
			}
			catch(Exception ex) when(ex is System.IO.FileNotFoundException || ex is DllNotFoundException || ex is EntryPointNotFoundException
				|| ex is InvalidOperationException)
			{
				labelTestResult.ForeColor=UiTheme.Danger;
				labelTestResult.Text=Lan.g(this,"The softphone could not start: ")+ex.Message;
			}
			finally {
				_isTesting=false;
				if(!IsDisposed) {
					butTest.Enabled=true;
					butOK.Enabled=true;
				}
			}
		}

		private async void ButOK_Click(object sender,EventArgs e) {
			if(_isSaving || !Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			SoftphoneSettings settings=GetSettingsTyped(out string password);
			if(settings==null) {
				return;
			}
			//CRM-3c: the dial prefix goes to the OpenPMS API first; when it is refused the window stays open and nothing is written.
			_isSaving=true;
			butOK.Enabled=false;
			try {
				if(!await SaveDialPrefixAsync()) {
					return;
				}
			}
			finally {
				_isSaving=false;
				if(!IsDisposed) {
					butOK.Enabled=true;
				}
			}
			if(textPassword.Text!="") {
				settings.SetPassword(textPassword.Text);
			}
			if(settings.IsEnabled && !settings.HasPassword && !MsgBox.Show(this,MsgBoxButtons.YesNo,"No password is saved. Save without one?")) {
				return;
			}
			try {
				SoftphoneSettingsFile.Write(_softphoneService.SettingsPath,settings);
			}
			catch(UnauthorizedAccessException) {
				MessageBox.Show(this,Lan.g(this,"Windows did not let the program save the softphone settings: the program folder is for administrators only. "
					+"Start Open PMS - Dental as an administrator to change them."));
				return;
			}
			catch(Exception ex) when(ex is System.IO.IOException || ex is ArgumentException || ex is System.Security.Cryptography.CryptographicException) {
				MessageBox.Show(this,Lan.g(this,"The softphone settings could not be saved: ")+ex.Message);
				return;
			}
			OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="SoftphoneSettingsChanged",IsOn=settings.IsEnabled },
				() => SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Softphone settings of this workstation changed (softphone "+(settings.IsEnabled ? "on" : "off")+")."));
			_isRestartNeeded=true;
			DialogResult=DialogResult.OK;
		}

		///<summary>After a save or a test: the softphone starts again with the saved settings (or stays off).</summary>
		private async void FormSoftphoneSettings_FormClosed(object sender,FormClosedEventArgs e) {
			if(!_isRestartNeeded) {
				return;
			}
			try {
				await _softphoneService.RestartAsync();
			}
			catch(Exception ex) when(ex is SoftphoneException || ex is System.IO.FileNotFoundException || ex is DllNotFoundException
				|| ex is EntryPointNotFoundException || ex is InvalidOperationException)
			{
				Logger.WriteLine("Softphone: could not start after the settings changed: "+ex.Message,"Softphone");
			}
		}
	}
}
