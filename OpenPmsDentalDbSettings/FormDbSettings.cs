// The window of the connection settings tool.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalDbSettings {
	///<summary>Server, database, user, the office CA certificate, and the client certificate or the database password; the OpenPMS API's address with
	///this computer's certificate by its SHA-256 fingerprint and Test API (API-0b, docs/specs/openpms-api-mode.md section 3.9); Test connection, Save,
	///Cancel (docs/specs/db-connection-security.md section 4.1). Filled from FreeDentalConfig.xml and then from the switches the tool was started
	///with (the installer passes its page's values).</summary>
	public class FormDbSettings:Form {
		public const string TITLE="Open PMS - Dental connection settings";
		private readonly string _configPath;
		private readonly string _caCopyPath;
		private readonly DbSettingsRequest _dbSettingsRequestStart;
		private DbConnectionConfig _dbConnectionConfigCurrent=new DbConnectionConfig();
		private string _pfxPathPending;
		private string _pfxPasswordPending;
		private TextBox _textServer;
		private TextBox _textDatabase;
		private TextBox _textUser;
		private TextBox _textCaFile;
		private Label _labelCaCurrent;
		///<summary>CA-GPO: Use Group Policy, enabled when a CA file is set and Group Policy gives this computer a root certificate.</summary>
		private Button _butCaGroupPolicy;
		///<summary>CA-GPO: Use Group Policy was clicked: the save removes SslCa. Browse clears it.</summary>
		private bool _isCaGroupPolicyPending;
		private RadioButton _radioCertificate;
		private RadioButton _radioPassword;
		private Label _labelCertificateCurrent;
		private Label _labelPfxPending;
		private Button _butImportPfx;
		private TextBox _textPassword;
		private Label _labelStatus;
		private TextBox _textApiAddress;
		private TextBox _textApiCertificate;
		private Button _butTestApi;
		///<summary>The fingerprint of the .pfx waiting to be imported, as the API section shows it; null when none is waiting or it is not checked yet.
		///</summary>
		private string _apiCertificatePendingText;

		///<summary>Set when the settings were saved; null when the window closed without saving.</summary>
		public DbSettingsResult Result { get; private set; }

		public FormDbSettings(string configPath,string caCopyPath,DbSettingsRequest dbSettingsRequestStart) {
			_configPath=configPath;
			_caCopyPath=caCopyPath;
			_dbSettingsRequestStart=dbSettingsRequestStart??new DbSettingsRequest();
			BuildControls();
			UiPlainWindow.Attach(this);//UI-PLAIN: the look of the program's windows (docs/port-notes/UI-PLAIN.md)
			Load+=FormDbSettings_Load;
			Shown+=FormDbSettings_Shown;
		}

		private void BuildControls() {
			Text=TITLE;
			FormBorderStyle=FormBorderStyle.FixedDialog;
			MaximizeBox=false;
			StartPosition=FormStartPosition.CenterScreen;
			AutoScaleDimensions=new SizeF(96F,96F);
			AutoScaleMode=AutoScaleMode.Dpi;
			ClientSize=new Size(560,470);
			try {
				Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			//UI-12 slice 14: on the layout grid (UiGrid): label + field rows one pitch apart from the padding, the labels right-aligned a label gap
			//before one field column, the CA's current file under its row, the credential group's choices with what each choice sets under its
			//text (the stock radio button's 22 px text lead), the notes, the bar on the bottom padding a section gap under the status.
			_textServer=AddRow("&Server:",UiGrid.PAD);
			_textDatabase=AddRow("&Database:",UiGrid.PAD+UiGrid.PITCH);
			_textUser=AddRow("&User:",UiGrid.PAD+2*UiGrid.PITCH);
			_textServer.Leave+=(sender,e) => ShowRootWarning();
			_textUser.Leave+=(sender,e) => ShowRootWarning();
			int yCa=UiGrid.PAD+3*UiGrid.PITCH;
			Controls.Add(new Label() { Text="Office &CA certificate:",Location=new Point(UiGrid.PAD,yCa),Size=new Size(WIDTH_LABEL,UiGrid.FIELD_HEIGHT),
				TextAlign=ContentAlignment.MiddleRight });
			Button butBrowseCa=new Button() { Text="Browse...",Location=new Point(ClientSize.Width-UiGrid.PAD-76,yCa),Size=new Size(76,UiGrid.FIELD_HEIGHT) };
			//CA-GPO: Use Group Policy before Browse, so the file field keeps the rest of the row.
			_butCaGroupPolicy=new Button() { Text="Use &Group Policy",Location=new Point(butBrowseCa.Left-UiGrid.ITEM_GAP-120,yCa),
				Size=new Size(120,UiGrid.FIELD_HEIGHT) };
			_textCaFile=new TextBox() { AutoSize=false,Location=new Point(X_FIELD,yCa),Size=new Size(_butCaGroupPolicy.Left-UiGrid.ITEM_GAP-X_FIELD,UiGrid.FIELD_HEIGHT) };
			Controls.Add(_textCaFile);
			_butCaGroupPolicy.Click+=butCaGroupPolicy_Click;
			Controls.Add(_butCaGroupPolicy);
			butBrowseCa.Click+=butBrowseCa_Click;
			Controls.Add(butBrowseCa);
			_labelCaCurrent=new Label() { Location=new Point(X_FIELD,_textCaFile.Bottom+UiGrid.ROW_GAP),Size=new Size(ClientSize.Width-UiGrid.PAD-X_FIELD,34),
				ForeColor=SystemColors.GrayText };
			Controls.Add(_labelCaCurrent);
			int widthContent=ClientSize.Width-2*UiGrid.PAD;
			GroupBox groupCredential=new GroupBox() { Text="Client credential",Location=new Point(UiGrid.PAD,_labelCaCurrent.Bottom+UiGrid.SIBLING_GAP),
				Size=new Size(widthContent,100) };
			int widthGroupContent=widthContent-2*UiGrid.PAD;
			int xUnder=UiGrid.PAD+22;//under a choice's text
			int yGroup=18+UiGrid.TITLE_GAP;//under the title band
			_radioCertificate=new RadioButton() { Text="Client &certificate from the computer's certificate store (recommended)",Location=new Point(UiGrid.PAD,yGroup),
				Size=new Size(widthGroupContent,UiGrid.CHECK_HEIGHT) };
			_labelCertificateCurrent=new Label() { Location=new Point(xUnder,_radioCertificate.Bottom+UiGrid.ROW_GAP),Size=new Size(widthGroupContent-22,18),
				ForeColor=SystemColors.GrayText };
			_butImportPfx=new Button() { Text="&Import .pfx...",Location=new Point(xUnder,_labelCertificateCurrent.Bottom+UiGrid.ROW_GAP),
				Size=new Size(110,UiGrid.FIELD_HEIGHT) };
			_butImportPfx.Click+=butImportPfx_Click;
			_labelPfxPending=new Label() { Location=new Point(_butImportPfx.Right+UiGrid.ITEM_GAP,_butImportPfx.Top),
				Size=new Size(UiGrid.PAD+widthGroupContent-_butImportPfx.Right-UiGrid.ITEM_GAP,UiGrid.FIELD_HEIGHT),TextAlign=ContentAlignment.MiddleLeft };
			_radioPassword=new RadioButton() { Text="Database &password, stored on this computer (DPAPI, machine scope)",
				Location=new Point(UiGrid.PAD,_butImportPfx.Bottom+UiGrid.SECTION_GAP),Size=new Size(widthGroupContent,UiGrid.CHECK_HEIGHT) };
			_textPassword=new TextBox() { Location=new Point(xUnder,_radioPassword.Bottom+UiGrid.ROW_GAP),Size=new Size(250,UiGrid.FIELD_HEIGHT),
				UseSystemPasswordChar=true };
			Label labelPasswordHint=new Label() { Text="Blank keeps the stored password.",Location=new Point(_textPassword.Right+UiGrid.ITEM_GAP,_textPassword.Top),
				Size=new Size(UiGrid.PAD+widthGroupContent-_textPassword.Right-UiGrid.ITEM_GAP,UiGrid.FIELD_HEIGHT),ForeColor=SystemColors.GrayText,
				TextAlign=ContentAlignment.MiddleLeft };
			groupCredential.Height=_textPassword.Bottom+UiGrid.PAD;
			_radioCertificate.CheckedChanged+=(sender,e) => SetCredentialEnabled();
			_radioPassword.CheckedChanged+=(sender,e) => SetCredentialEnabled();
			groupCredential.Controls.AddRange(new Control[] { _radioCertificate,_labelCertificateCurrent,_butImportPfx,_labelPfxPending,_radioPassword,
				_textPassword,labelPasswordHint });
			Controls.Add(groupCredential);
			GroupBox groupApi=BuildApiGroup(new Point(UiGrid.PAD,groupCredential.Bottom+UiGrid.SIBLING_GAP),widthContent);
			Controls.Add(groupApi);
			ClientSize=new Size(ClientSize.Width,ClientSize.Height+groupApi.Height+UiGrid.SIBLING_GAP);//API-0b: the window grows by the section
			Label labelNote=new Label() { Text="A server on this computer (localhost, 127.0.0.1, ::1) needs no CA or certificate. Any other server is reached "
				+"only encrypted, and its certificate must come from the office CA and name the server.",
				Location=new Point(UiGrid.PAD,groupApi.Bottom+UiGrid.SIBLING_GAP),Size=new Size(widthContent,34) };
			Controls.Add(labelNote);
			int yBar=ClientSize.Height-UiGrid.PAD-26;
			_labelStatus=new Label() { Location=new Point(UiGrid.PAD,labelNote.Bottom+UiGrid.ROW_GAP),
				Size=new Size(widthContent,yBar-UiGrid.SECTION_GAP-labelNote.Bottom-UiGrid.ROW_GAP) };
			Controls.Add(_labelStatus);
			Button butTest=new Button() { Text="&Test connection",Location=new Point(UiGrid.PAD,yBar),Size=new Size(120,26) };
			butTest.Click+=butTest_Click;
			Button butCancel=new Button() { Text="Cancel",Location=new Point(ClientSize.Width-UiGrid.PAD-75,yBar),Size=new Size(75,26),DialogResult=DialogResult.Cancel };
			Button butSave=new Button() { Text="Save",Location=new Point(butCancel.Left-UiGrid.DIALOG_GAP-75,yBar),Size=new Size(75,26) };
			butSave.Click+=butSave_Click;
			Controls.AddRange(new Control[] { butTest,butSave,butCancel });
			CancelButton=butCancel;
		}

		///<summary>API-0b (docs/specs/openpms-api-mode.md, section 3.9): the OpenPMS API section, on the grid as the credential group is: the address row
		///with Test API at its end, the hint under the field, then this computer's certificate (the database's, which the API registers as the office's
		///workstation client) by its SHA-256 fingerprint, in a read-only box so it can be copied.</summary>
		private GroupBox BuildApiGroup(Point location,int widthContent) {
			GroupBox groupApi=new GroupBox() { Text="OpenPMS API",Location=location,Size=new Size(widthContent,100) };
			int widthGroupContent=widthContent-2*UiGrid.PAD;
			int yGroup=18+UiGrid.TITLE_GAP;//under the title band
			//Gallery audit: the address in the window's field column, its label right-aligned in the label column, as Server, Database and User are.
			int xField=X_FIELD-location.X;
			Label labelAddress=new Label() { Text="&Address:",Location=new Point(UiGrid.PAD,yGroup),Size=new Size(xField-UiGrid.LABEL_GAP-UiGrid.PAD,
				UiGrid.FIELD_HEIGHT),TextAlign=ContentAlignment.MiddleRight };
			_butTestApi=new Button() { Text="Test &API",Location=new Point(UiGrid.PAD+widthGroupContent-90,yGroup),Size=new Size(90,UiGrid.FIELD_HEIGHT) };
			_butTestApi.Click+=butTestApi_Click;
			_textApiAddress=new TextBox() { AutoSize=false,Location=new Point(xField,yGroup),Size=new Size(_butTestApi.Left-UiGrid.ITEM_GAP-xField,UiGrid.FIELD_HEIGHT) };
			Label labelHint=new Label() { Text="Optional: the server's name, or name:port. Empty turns the API off.",
				Location=new Point(xField,_textApiAddress.Bottom+UiGrid.ROW_GAP),Size=new Size(UiGrid.PAD+widthGroupContent-xField,UiGrid.CHECK_HEIGHT),
				ForeColor=UiTheme.TextSecondary };
			Label labelCertificate=new Label() { Text="The database's client certificate, which the API registers as the office's workstation client:",
				Location=new Point(UiGrid.PAD,labelHint.Bottom+UiGrid.SIBLING_GAP),Size=new Size(widthGroupContent,UiGrid.CHECK_HEIGHT) };
			_textApiCertificate=new TextBox() { ReadOnly=true,Multiline=true,TabStop=false,Location=new Point(UiGrid.PAD,labelCertificate.Bottom+UiGrid.ROW_GAP),
				Size=new Size(widthGroupContent,38) };
			groupApi.Height=_textApiCertificate.Bottom+UiGrid.PAD;
			groupApi.Controls.AddRange(new Control[] { labelAddress,_textApiAddress,_butTestApi,labelHint,labelCertificate,_textApiCertificate });
			return groupApi;
		}

		///<summary>UI-12 slice 14: the label column's width (Office CA certificate: on one line) and the field column after it.</summary>
		private const int WIDTH_LABEL=132;
		private const int X_FIELD=UiGrid.PAD+WIDTH_LABEL+UiGrid.LABEL_GAP;

		private TextBox AddRow(string caption,int y) {
			Controls.Add(new Label() { Text=caption,Location=new Point(UiGrid.PAD,y),Size=new Size(WIDTH_LABEL,UiGrid.FIELD_HEIGHT),TextAlign=ContentAlignment.MiddleRight });
			TextBox textBox=new TextBox() { Location=new Point(X_FIELD,y),Size=new Size(ClientSize.Width-UiGrid.PAD-X_FIELD,UiGrid.FIELD_HEIGHT) };
			Controls.Add(textBox);
			return textBox;
		}

		private void FormDbSettings_Load(object sender,EventArgs e) {
			try {
				_dbConnectionConfigCurrent=DbSettingsRunner.ReadCurrent(_configPath);
			}
			catch(DbSettingsException ex) {
				MessageBox.Show(ex.Message+"\r\n\r\nSaving writes a new connection into it.",TITLE);
			}
			_textServer.Text=_dbSettingsRequestStart.Server??_dbConnectionConfigCurrent.ServerName;
			_textDatabase.Text=_dbSettingsRequestStart.Database??_dbConnectionConfigCurrent.Database;
			_textUser.Text=_dbSettingsRequestStart.User??_dbConnectionConfigCurrent.User;
			_textCaFile.Text=_dbSettingsRequestStart.CaFile??"";
			_isCaGroupPolicyPending=_dbSettingsRequestStart.IsCaGroupPolicy && _dbSettingsRequestStart.CaFile==null;
			ShowCaSource();
			if(_dbSettingsRequestStart.PfxFile!=null) {
				_pfxPathPending=_dbSettingsRequestStart.PfxFile;
				_pfxPasswordPending=_dbSettingsRequestStart.PfxPassword;
				_labelPfxPending.Text="To import when you save: "+Path.GetFileName(_pfxPathPending);
			}
			if(_dbSettingsRequestStart.DbPassword!=null) {
				_textPassword.Text=_dbSettingsRequestStart.DbPassword;
			}
			ShowCurrentCertificate();
			bool isCertificate=DbSettingsRunner.ResolveAuth(_dbSettingsRequestStart,_dbConnectionConfigCurrent)==DbSettingsAuth.Certificate;
			_radioCertificate.Checked=isCertificate;
			_radioPassword.Checked=!isCertificate;
			_textApiAddress.Text=DbSettingsApi.GetAddressToShow(_dbSettingsRequestStart,_configPath,out string problemApi);
			SetCredentialEnabled();
			ShowRootWarning();
			if(problemApi!="") {
				_labelStatus.Text=problemApi;
			}
		}

		///<summary>API-0b: the certificate the API uses, by its SHA-256 fingerprint (DbSettingsApi.GetCertificateText): the .pfx waiting to be imported
		///once its password is checked, else the configured one; none in password mode.</summary>
		private void ShowApiCertificate() {
			if(_radioCertificate.Checked && _pfxPathPending!=null) {
				_textApiCertificate.Text=_apiCertificatePendingText??"The certificate in "+Path.GetFileName(_pfxPathPending)+", imported when you save.";
				return;
			}
			string thumbprint=_dbSettingsRequestStart.Thumbprint??_dbConnectionConfigCurrent.ClientCertThumbprint;
			_textApiCertificate.Text=DbSettingsApi.GetCertificateText(thumbprint,_radioCertificate.Checked,out _);
		}

		///<summary>API-0b: the text of the .pfx waiting to be imported, from the certificate its check loaded.</summary>
		private void SetApiCertificatePending(X509Certificate2 x509Certificate2) {
			_apiCertificatePendingText="SHA-256 "+ApiTls.GroupHex(ApiTls.GetSha256(x509Certificate2))+" (imported when you save)";
		}

		///<summary>Shows the warning about the user root for a server over the network in the status line (DbSettingsRunner.GetRootUserWarning),
		///or clears it when it no longer applies. Only a warning: Save still saves.</summary>
		private void ShowRootWarning() {
			string warning=DbSettingsRunner.GetRootUserWarning(_textServer.Text.Trim(),_textUser.Text.Trim());
			if(warning!="") {
				_labelStatus.Text=warning;
				_labelStatus.ForeColor=Color.DarkRed;
				return;
			}
			if(_labelStatus.ForeColor==Color.DarkRed) {
				_labelStatus.Text="";
				_labelStatus.ForeColor=SystemColors.ControlText;
			}
		}

		private void FormDbSettings_Shown(object sender,EventArgs e) {
			//Setup's page passes the .pfx with /pfx= and never its password: ask for it now, not only when Save fails.
			EnsurePfxPassword();
		}

		///<summary>Asks for the password of the .pfx that is to be imported when it has none yet (a .pfx from /pfx= without a secrets file, as
		///setup passes it), and checks it with the file without storing anything (ClientCertificateStore.LoadPfxForCheck). True when there is no
		///such .pfx or its password is now known; false when the user cancels or the check fails, and the .pfx then stays waiting for its
		///password.</summary>
		private bool EnsurePfxPassword() {
			if(_pfxPathPending==null || _pfxPasswordPending!=null) {
				return true;
			}
			string fileName=Path.GetFileName(_pfxPathPending);
			string password;
			try {
				password=FormSecretPrompt.Ask("The password of the client certificate file "+fileName+":");
			}
			catch(DbSettingsException) {
				_labelPfxPending.Text="To import when you save: "+fileName+" (its password is still needed)";
				return false;
			}
			try {
				using(X509Certificate2 x509Certificate2=ClientCertificateStore.LoadPfxForCheck(_pfxPathPending,password)) {
					_labelPfxPending.Text="To import when you save: "+ClientCertificateStore.Describe(x509Certificate2);
					SetApiCertificatePending(x509Certificate2);
				}
			}
			catch(DbSettingsException ex) {
				_labelPfxPending.Text="To import when you save: "+fileName+" (its password is still needed)";
				MessageBox.Show(ex.Message,TITLE,MessageBoxButtons.OK,MessageBoxIcon.Warning);
				return false;
			}
			_pfxPasswordPending=password;
			ShowApiCertificate();
			return true;
		}

		private void ShowCurrentCertificate() {
			string thumbprint=_dbSettingsRequestStart.Thumbprint??_dbConnectionConfigCurrent.ClientCertThumbprint;
			if(string.IsNullOrEmpty(thumbprint)) {
				_labelCertificateCurrent.Text="Now: none.";
				return;
			}
			X509Certificate2 x509Certificate2=null;
			try {
				x509Certificate2=ClientCertificateStore.FindInStore(thumbprint);
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			_labelCertificateCurrent.Text=x509Certificate2==null ? "Now: "+thumbprint+" (not in the computer's store)."
				: "Now: "+ClientCertificateStore.Describe(x509Certificate2)+".";
		}

		private void SetCredentialEnabled() {
			_butImportPfx.Enabled=_radioCertificate.Checked;
			_textPassword.Enabled=_radioPassword.Checked;
			ShowApiCertificate();
		}

		///<summary>CA-GPO: the line under the CA file says where the office CA comes from now (or on saving, after Use Group Policy), and Use Group
		///Policy is enabled when a file is set and Group Policy gives this computer a root certificate.</summary>
		private void ShowCaSource() {
			List<X509Certificate2> listRoots=OfficeCaGroupPolicy.ReadRoots(out string problem);
			try {
				string groupPolicy=OfficeCaGroupPolicy.Describe(listRoots);
				string sslCa=_dbConnectionConfigCurrent.SslCa;
				if(_isCaGroupPolicyPending) {
					_labelCaCurrent.Text="On saving: from Group Policy: "+groupPolicy+". The file is no longer used.";
				}
				else if(sslCa!="") {
					_labelCaCurrent.Text="Now: the file "+sslCa+(File.Exists(sslCa) ? "" : " (the file does not exist)")+". A file chosen here replaces it.";
				}
				else if(groupPolicy!="") {
					_labelCaCurrent.Text="Now: from Group Policy: "+groupPolicy+".";
				}
				else {
					_labelCaCurrent.Text="Now: none. Choose the office CA file, or have Group Policy add it to this computer's trusted roots."
						+(problem=="" ? "" : " ("+problem+")");
				}
				_butCaGroupPolicy.Enabled=sslCa!="" && groupPolicy!="" && !_isCaGroupPolicyPending;
			}
			finally {
				foreach(X509Certificate2 x509Certificate2 in listRoots) {
					x509Certificate2.Dispose();
				}
			}
		}

		private void butCaGroupPolicy_Click(object sender,EventArgs e) {
			_isCaGroupPolicyPending=true;
			_textCaFile.Text="";
			ShowCaSource();
		}

		private void butBrowseCa_Click(object sender,EventArgs e) {
			using(OpenFileDialog openFileDialog=new OpenFileDialog()) {
				openFileDialog.Title="The office CA certificate";
				openFileDialog.Filter="Certificates (*.pem;*.crt;*.cer)|*.pem;*.crt;*.cer|All files (*.*)|*.*";
				if(openFileDialog.ShowDialog(this)!=DialogResult.OK) {
					return;
				}
				try {
					_labelStatus.ForeColor=SystemColors.ControlText;
					_labelStatus.Text="CA: "+OfficeCaFile.Describe(OfficeCaFile.Load(openFileDialog.FileName));
					_textCaFile.Text=openFileDialog.FileName;
					if(_isCaGroupPolicyPending) {
						_isCaGroupPolicyPending=false;
						ShowCaSource();
					}
				}
				catch(DbSettingsException ex) {
					MessageBox.Show(ex.Message,TITLE);
				}
			}
		}

		private void butImportPfx_Click(object sender,EventArgs e) {
			using(OpenFileDialog openFileDialog=new OpenFileDialog()) {
				openFileDialog.Title="The client certificate";
				openFileDialog.Filter="Client certificate (*.pfx;*.p12)|*.pfx;*.p12|All files (*.*)|*.*";
				if(openFileDialog.ShowDialog(this)!=DialogResult.OK) {
					return;
				}
				string password;
				try {
					password=FormSecretPrompt.Ask("The password of "+Path.GetFileName(openFileDialog.FileName)+":");
				}
				catch(DbSettingsException) {
					return;
				}
				try {
					using(X509Certificate2 x509Certificate2=ClientCertificateStore.LoadPfxForCheck(openFileDialog.FileName,password)) {
						_labelPfxPending.Text="To import when you save: "+ClientCertificateStore.Describe(x509Certificate2);
						SetApiCertificatePending(x509Certificate2);
					}
					_pfxPathPending=openFileDialog.FileName;
					_pfxPasswordPending=password;
					ShowApiCertificate();
				}
				catch(DbSettingsException ex) {
					MessageBox.Show(ex.Message,TITLE);
				}
			}
		}

		private DbSettingsRequest RequestFromScreen() {
			DbSettingsRequest dbSettingsRequest=new DbSettingsRequest();
			dbSettingsRequest.IsWindow=true;
			dbSettingsRequest.Server=_textServer.Text.Trim();
			dbSettingsRequest.Database=_textDatabase.Text.Trim();
			dbSettingsRequest.User=_textUser.Text.Trim();
			dbSettingsRequest.CaFile=_textCaFile.Text.Trim()=="" ? null : _textCaFile.Text.Trim();
			dbSettingsRequest.IsCaGroupPolicy=_isCaGroupPolicyPending && dbSettingsRequest.CaFile==null;
			if(_radioCertificate.Checked) {
				dbSettingsRequest.Auth=DbSettingsAuth.Certificate;
				dbSettingsRequest.PfxFile=_pfxPathPending;
				dbSettingsRequest.PfxPassword=_pfxPasswordPending;
				if(_pfxPathPending==null) {
					dbSettingsRequest.Thumbprint=_dbSettingsRequestStart.Thumbprint;
				}
			}
			else {
				dbSettingsRequest.Auth=DbSettingsAuth.Password;
				dbSettingsRequest.DbPassword=_textPassword.Text=="" ? null : _textPassword.Text;
			}
			return dbSettingsRequest;
		}

		private void butTest_Click(object sender,EventArgs e) {
			DbSettingsRequest dbSettingsRequest=RequestFromScreen();
			if(dbSettingsRequest.PfxFile!=null) {
				MessageBox.Show("The client certificate is imported when you save. Save first, then test.",TITLE);
				return;
			}
			string sslCa=dbSettingsRequest.CaFile??(dbSettingsRequest.IsCaGroupPolicy ? "" : _dbConnectionConfigCurrent.SslCa);
			string thumbprint="";
			string password="";
			if(dbSettingsRequest.Auth==DbSettingsAuth.Certificate) {
				thumbprint=DbConnectionConfig.NormalizeThumbprint(dbSettingsRequest.Thumbprint??_dbConnectionConfigCurrent.ClientCertThumbprint);
			}
			else if(dbSettingsRequest.DbPassword!=null) {
				password=dbSettingsRequest.DbPassword;
			}
			else if(dbSettingsRequest.User==_dbConnectionConfigCurrent.User) {
				try {
					password=_dbConnectionConfigCurrent.GetPassword(dbSettingsRequest.Server);
				}
				catch(DbConnectionRefusedException ex) {
					MessageBox.Show(ex.Message,TITLE);
					return;
				}
			}
			Cursor=Cursors.WaitCursor;
			DbSettingsResult dbSettingsResult=DbSettingsRunner.TestConnection(dbSettingsRequest.Server,dbSettingsRequest.Database,dbSettingsRequest.User,
				password,sslCa,thumbprint);
			Cursor=Cursors.Default;
			_labelStatus.ForeColor=SystemColors.ControlText;
			_labelStatus.Text=dbSettingsResult.Message;
			MessageBox.Show(dbSettingsResult.Message,TITLE,MessageBoxButtons.OK,
				dbSettingsResult.ExitCode==DbSettingsRunner.EXIT_OK ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
		}

		///<summary>API-0b: Test API (DbSettingsApi.Test) on a background thread, the window responsive; the result in the status line and a message.
		///</summary>
		private async void butTestApi_Click(object sender,EventArgs e) {
			if(_radioCertificate.Checked && _pfxPathPending!=null) {
				MessageBox.Show("The client certificate is imported when you save. Save first, then test.",TITLE);
				return;
			}
			string address=_textApiAddress.Text.Trim();
			string thumbprint=_radioCertificate.Checked ? (_dbSettingsRequestStart.Thumbprint??_dbConnectionConfigCurrent.ClientCertThumbprint) : "";
			string officeCaPath=_textCaFile.Text.Trim()!="" ? _textCaFile.Text.Trim() : (_isCaGroupPolicyPending ? "" : _dbConnectionConfigCurrent.SslCa);
			_butTestApi.Enabled=false;
			UseWaitCursor=true;
			_labelStatus.ForeColor=UiTheme.Text;
			_labelStatus.Text="Testing the OpenPMS API...";
			ApiConnectionTestResult apiConnectionTestResult;
			try {
				apiConnectionTestResult=await Task.Run(() => DbSettingsApi.Test(address,thumbprint,officeCaPath));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				apiConnectionTestResult=new ApiConnectionTestResult();
				apiConnectionTestResult.ListLines.Add("The test could not run: "+ex.Message);
			}
			finally {
				UseWaitCursor=false;
				_butTestApi.Enabled=true;
			}
			ShowApiTestResult(apiConnectionTestResult);
			MessageBox.Show(apiConnectionTestResult.GetText(),TITLE,MessageBoxButtons.OK,
				apiConnectionTestResult.IsOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
		}

		///<summary>API-0b: a Test API result in the status line (the gallery shows the states this way).</summary>
		public void ShowApiTestResult(ApiConnectionTestResult apiConnectionTestResult) {
			_labelStatus.ForeColor=apiConnectionTestResult.IsOk ? UiTheme.Text : UiTheme.Danger;
			_labelStatus.Text="OpenPMS API: "+apiConnectionTestResult.GetText();
		}

		private void butSave_Click(object sender,EventArgs e) {
			string warningRoot=DbSettingsRunner.GetRootUserWarning(_textServer.Text.Trim(),_textUser.Text.Trim());
			if(warningRoot!="" && MessageBox.Show(warningRoot+"\r\n\r\nSave with the user root anyway?",TITLE,MessageBoxButtons.YesNo,
				MessageBoxIcon.Warning)!=DialogResult.Yes)
			{
				_textUser.Focus();
				return;//A warning only: the administrator may change the user, or save anyway.
			}
			if(_radioCertificate.Checked && !EnsurePfxPassword()) {
				return;//The .pfx still waits for its password; nothing is saved.
			}
			string problemApi=DbSettingsApi.GetAddressProblem(_textApiAddress.Text);
			if(problemApi!="") {
				MessageBox.Show("OpenPMS API address: "+problemApi,TITLE,MessageBoxButtons.OK,MessageBoxIcon.Warning);
				_textApiAddress.Focus();
				return;//Nothing is saved.
			}
			Cursor=Cursors.WaitCursor;
			DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(RequestFromScreen(),_configPath,_caCopyPath);
			if(dbSettingsResult.ExitCode==DbSettingsRunner.EXIT_OK) {
				//API-0b: the address after the database settings, in its own element of the same file; only when it changed.
				DbSettingsResult dbSettingsResultApi=DbSettingsApi.SaveAddress(_textApiAddress.Text,_configPath);
				if(dbSettingsResultApi!=null) {
					dbSettingsResult=new DbSettingsResult(dbSettingsResultApi.ExitCode,dbSettingsResult.Message+" "+dbSettingsResultApi.Message);
				}
			}
			Cursor=Cursors.Default;
			_labelStatus.ForeColor=SystemColors.ControlText;
			_labelStatus.Text=dbSettingsResult.Message;
			if(dbSettingsResult.ExitCode!=DbSettingsRunner.EXIT_OK) {
				MessageBox.Show(dbSettingsResult.Message,TITLE,MessageBoxButtons.OK,MessageBoxIcon.Warning);
				return;
			}
			Result=dbSettingsResult;
			_pfxPasswordPending=null;
			if(MessageBox.Show(dbSettingsResult.Message+"\r\n\r\nTest the connection now?",TITLE,MessageBoxButtons.YesNo)==DialogResult.Yes) {
				Cursor=Cursors.WaitCursor;
				DbSettingsResult dbSettingsResultTest=DbSettingsRunner.TestSaved(_configPath);
				Cursor=Cursors.Default;
				MessageBox.Show(dbSettingsResultTest.Message,TITLE,MessageBoxButtons.OK,
					dbSettingsResultTest.ExitCode==DbSettingsRunner.EXIT_OK ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
			}
			DialogResult=DialogResult.OK;
			Close();
		}
	}
}
