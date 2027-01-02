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
	///<summary>How this computer reaches the practice's OpenPMS API (docs/specs/connection-settings-without-database.md): the address with Test API, the office CA certificate, and this computer's client
	///certificate with its SHA-256 fingerprint; Save, Cancel. Filled from FreeDentalConfig.xml and then from the switches the tool was started
	///with (the installer passes its pages' values). Save takes the database connection of a version before out of the file.</summary>
	public class FormDbSettings:Form {
		public const string TITLE="Open PMS - Dental connection settings";
		///<summary>What the window says of a file that still has a database connection; the gallery shows it.</summary>
		public const string TEXT_DATABASE="The settings of this computer still have a connection to the database, from a version before. The program does not use it any more. Save removes it, with its password.";
		private readonly string _configPath;
		private readonly string _caCopyPath;
		private readonly DbSettingsRequest _dbSettingsRequestStart;
		private DbConnectionConfig _dbConnectionConfigCurrent=new DbConnectionConfig();
		private string _pfxPathPending;
		private string _pfxPasswordPending;
		private TextBox _textCaFile;
		private Label _labelCaCurrent;
		///<summary>CA-GPO: Use Group Policy, enabled when a CA file is set and Group Policy gives this computer a root certificate.</summary>
		private Button _butCaGroupPolicy;
		///<summary>CA-GPO: Use Group Policy was clicked: the save removes SslCa. Browse clears it.</summary>
		private bool _isCaGroupPolicyPending;
		private Label _labelCertificateCurrent;
		private Label _labelPfxPending;
		private Button _butImportPfx;
		///<summary>That the file still has the database connection of a version before; blank when it has none.</summary>
		private Label _labelDatabase;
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
			ClientSize=new Size(560,360);
			try {
				Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			//On the layout grid (UiGrid): the API's group first, the label + field row of the office CA with where it comes from now under it, the certificate's group, the notes, and the bar on the
			//bottom padding a section gap under the status.
			int widthContent=ClientSize.Width-2*UiGrid.PAD;
			GroupBox groupApi=BuildApiGroup(new Point(UiGrid.PAD,UiGrid.PAD),widthContent);
			Controls.Add(groupApi);
			int yCa=groupApi.Bottom+UiGrid.SIBLING_GAP;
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
				ForeColor=UiTheme.TextSecondary };
			Controls.Add(_labelCaCurrent);
			GroupBox groupCertificate=BuildCertificateGroup(new Point(UiGrid.PAD,_labelCaCurrent.Bottom+UiGrid.SIBLING_GAP),widthContent);
			Controls.Add(groupCertificate);
			_labelDatabase=new Label() { Location=new Point(UiGrid.PAD,groupCertificate.Bottom+UiGrid.SIBLING_GAP),Size=new Size(widthContent,34) };
			Controls.Add(_labelDatabase);
			_labelStatus=new Label() { Location=new Point(UiGrid.PAD,_labelDatabase.Bottom+UiGrid.ROW_GAP),Size=new Size(widthContent,68) };//four lines: a test's answer
			Controls.Add(_labelStatus);
			ClientSize=new Size(ClientSize.Width,_labelStatus.Bottom+UiGrid.SECTION_GAP+26+UiGrid.PAD);
			int yBar=ClientSize.Height-UiGrid.PAD-26;
			Button butCancel=new Button() { Text="Cancel",Location=new Point(ClientSize.Width-UiGrid.PAD-75,yBar),Size=new Size(75,26),DialogResult=DialogResult.Cancel };
			Button butSave=new Button() { Text="Save",Location=new Point(butCancel.Left-UiGrid.DIALOG_GAP-75,yBar),Size=new Size(75,26) };
			butSave.Click+=butSave_Click;
			Controls.AddRange(new Control[] { butSave,butCancel });
			CancelButton=butCancel;
		}

		///<summary>API-0b (docs/specs/openpms-api-mode.md, section 3.9): the address row with Test API at its end, and the hint under the field.</summary>
		private GroupBox BuildApiGroup(Point location,int widthContent) {
			GroupBox groupApi=new GroupBox() { Text="OpenPMS API",Location=location,Size=new Size(widthContent,100) };
			int widthGroupContent=widthContent-2*UiGrid.PAD;
			int yGroup=18+UiGrid.TITLE_GAP;//under the title band
			//Gallery audit: the address in the window's field column, its label right-aligned in the label column, as the office CA's is.
			int xField=X_FIELD-location.X;
			Label labelAddress=new Label() { Text="&Address:",Location=new Point(UiGrid.PAD,yGroup),Size=new Size(xField-UiGrid.LABEL_GAP-UiGrid.PAD,
				UiGrid.FIELD_HEIGHT),TextAlign=ContentAlignment.MiddleRight };
			_butTestApi=new Button() { Text="Test &API",Location=new Point(UiGrid.PAD+widthGroupContent-90,yGroup),Size=new Size(90,UiGrid.FIELD_HEIGHT) };
			_butTestApi.Click+=butTestApi_Click;
			_textApiAddress=new TextBox() { AutoSize=false,Location=new Point(xField,yGroup),Size=new Size(_butTestApi.Left-UiGrid.ITEM_GAP-xField,UiGrid.FIELD_HEIGHT) };
			Label labelHint=new Label() { Text="The server's name, or name:port. The program works only with it.",
				Location=new Point(xField,_textApiAddress.Bottom+UiGrid.ROW_GAP),Size=new Size(UiGrid.PAD+widthGroupContent-xField,UiGrid.CHECK_HEIGHT),
				ForeColor=UiTheme.TextSecondary };
			groupApi.Height=labelHint.Bottom+UiGrid.PAD;
			groupApi.Controls.AddRange(new Control[] { labelAddress,_textApiAddress,_butTestApi,labelHint });
			return groupApi;
		}

		///<summary>The certificate that this computer shows to the OpenPMS API: which one it is now, Import .pfx, and its SHA-256 fingerprint, in a read-only box so it can be copied for whoever registers it
		///there.</summary>
		private GroupBox BuildCertificateGroup(Point location,int widthContent) {
			GroupBox groupCertificate=new GroupBox() { Text="This computer's certificate",Location=location,Size=new Size(widthContent,100) };
			int widthGroupContent=widthContent-2*UiGrid.PAD;
			_labelCertificateCurrent=new Label() { Location=new Point(UiGrid.PAD,18+UiGrid.TITLE_GAP),Size=new Size(widthGroupContent,18),ForeColor=UiTheme.TextSecondary };//under the title band
			_butImportPfx=new Button() { Text="&Import .pfx...",Location=new Point(UiGrid.PAD,_labelCertificateCurrent.Bottom+UiGrid.ROW_GAP),Size=new Size(110,UiGrid.FIELD_HEIGHT) };
			_butImportPfx.Click+=butImportPfx_Click;
			_labelPfxPending=new Label() { Location=new Point(_butImportPfx.Right+UiGrid.ITEM_GAP,_butImportPfx.Top),
				Size=new Size(UiGrid.PAD+widthGroupContent-_butImportPfx.Right-UiGrid.ITEM_GAP,UiGrid.FIELD_HEIGHT),TextAlign=ContentAlignment.MiddleLeft };
			Label labelFingerprint=new Label() { Text="Its fingerprint, by which the OpenPMS API's administrator registers this computer:",
				Location=new Point(UiGrid.PAD,_butImportPfx.Bottom+UiGrid.SIBLING_GAP),Size=new Size(widthGroupContent,UiGrid.CHECK_HEIGHT) };
			_textApiCertificate=new TextBox() { ReadOnly=true,Multiline=true,TabStop=false,Location=new Point(UiGrid.PAD,labelFingerprint.Bottom+UiGrid.ROW_GAP),Size=new Size(widthGroupContent,38) };
			groupCertificate.Height=_textApiCertificate.Bottom+UiGrid.PAD;
			groupCertificate.Controls.AddRange(new Control[] { _labelCertificateCurrent,_butImportPfx,_labelPfxPending,labelFingerprint,_textApiCertificate });
			return groupCertificate;
		}

		///<summary>UI-12 slice 14: the label column's width (Office CA certificate: on one line) and the field column after it.</summary>
		private const int WIDTH_LABEL=132;
		private const int X_FIELD=UiGrid.PAD+WIDTH_LABEL+UiGrid.LABEL_GAP;

		private void FormDbSettings_Load(object sender,EventArgs e) {
			try {
				_dbConnectionConfigCurrent=DbSettingsRunner.ReadCurrent(_configPath);
			}
			catch(DbSettingsException ex) {
				MessageBox.Show(ex.Message+"\r\n\r\nSaving writes new settings into it.",TITLE);
			}
			_textCaFile.Text=_dbSettingsRequestStart.CaFile??"";
			_isCaGroupPolicyPending=_dbSettingsRequestStart.IsCaGroupPolicy && _dbSettingsRequestStart.CaFile==null;
			ShowCaSource();
			if(_dbSettingsRequestStart.PfxFile!=null) {
				_pfxPathPending=_dbSettingsRequestStart.PfxFile;
				_pfxPasswordPending=_dbSettingsRequestStart.PfxPassword;
				_labelPfxPending.Text="To import when you save: "+Path.GetFileName(_pfxPathPending);
			}
			ShowCurrentCertificate();
			_labelDatabase.Text=DbSettingsRunner.HasDatabase(_configPath) ? TEXT_DATABASE : "";
			_textApiAddress.Text=DbSettingsApi.GetAddressToShow(_dbSettingsRequestStart,_configPath,out string problemApi);
			ShowApiCertificate();
			if(problemApi!="") {
				_labelStatus.Text=problemApi;
			}
		}

		///<summary>API-0b: the certificate the API uses, by its SHA-256 fingerprint (DbSettingsApi.GetCertificateText): the .pfx waiting to be imported
		///once its password is checked, else the configured one.</summary>
		private void ShowApiCertificate() {
			if(_pfxPathPending!=null) {
				_textApiCertificate.Text=_apiCertificatePendingText??"The certificate in "+Path.GetFileName(_pfxPathPending)+", imported when you save.";
				return;
			}
			string thumbprint=_dbSettingsRequestStart.Thumbprint??_dbConnectionConfigCurrent.ClientCertThumbprint;
			_textApiCertificate.Text=DbSettingsApi.GetCertificateText(thumbprint,isCertificateMode:true,out _);
		}

		///<summary>API-0b: the text of the .pfx waiting to be imported, from the certificate its check loaded.</summary>
		private void SetApiCertificatePending(X509Certificate2 x509Certificate2) {
			_apiCertificatePendingText="SHA-256 "+ApiTls.GroupHex(ApiTls.GetSha256(x509Certificate2))+" (imported when you save)";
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
				_labelCertificateCurrent.Text="Now: none. The OpenPMS API needs one.";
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
					_labelStatus.ForeColor=UiTheme.Text;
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
			dbSettingsRequest.IsOldKept=_dbSettingsRequestStart.IsOldKept;
			dbSettingsRequest.IsWindow=true;
			dbSettingsRequest.IsDatabaseRemoved=true;
			dbSettingsRequest.CaFile=_textCaFile.Text.Trim()=="" ? null : _textCaFile.Text.Trim();
			dbSettingsRequest.IsCaGroupPolicy=_isCaGroupPolicyPending && dbSettingsRequest.CaFile==null;
			dbSettingsRequest.PfxFile=_pfxPathPending;
			dbSettingsRequest.PfxPassword=_pfxPasswordPending;
			if(_pfxPathPending==null) {
				dbSettingsRequest.Thumbprint=_dbSettingsRequestStart.Thumbprint;
			}
			return dbSettingsRequest;
		}

		///<summary>API-0b: Test API (DbSettingsApi.Test) on a background thread, the window responsive; the result in the status line and a message.
		///</summary>
		private async void butTestApi_Click(object sender,EventArgs e) {
			if(_pfxPathPending!=null) {
				MessageBox.Show("The client certificate is imported when you save. Save first, then test.",TITLE);
				return;
			}
			string address=_textApiAddress.Text.Trim();
			string thumbprint=_dbSettingsRequestStart.Thumbprint??_dbConnectionConfigCurrent.ClientCertThumbprint;
			string officeCaPath=_textCaFile.Text.Trim()!="" ? _textCaFile.Text.Trim() : (_isCaGroupPolicyPending ? "" : _dbConnectionConfigCurrent.SslCa);
			ApiConnectionTestResult apiConnectionTestResult=await RunTestAsync(address,thumbprint,officeCaPath);
			ShowApiTestResult(apiConnectionTestResult);
			MessageBox.Show(apiConnectionTestResult.GetText(),TITLE,MessageBoxButtons.OK,
				apiConnectionTestResult.IsOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
		}

		///<summary>The test on a background thread, the window responsive. Never throws.</summary>
		private async Task<ApiConnectionTestResult> RunTestAsync(string address,string thumbprint,string officeCaPath) {
			_butTestApi.Enabled=false;
			UseWaitCursor=true;
			_labelStatus.ForeColor=UiTheme.Text;
			_labelStatus.Text="Testing the OpenPMS API...";
			try {
				return await Task.Run(() => DbSettingsApi.Test(address,thumbprint,officeCaPath));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiConnectionTestResult apiConnectionTestResult=new ApiConnectionTestResult();
				apiConnectionTestResult.ListLines.Add("The test could not run: "+ex.Message);
				return apiConnectionTestResult;
			}
			finally {
				UseWaitCursor=false;
				_butTestApi.Enabled=true;
			}
		}

		///<summary>API-0b: a Test API result in the status line (the gallery shows the states this way).</summary>
		public void ShowApiTestResult(ApiConnectionTestResult apiConnectionTestResult) {
			_labelStatus.ForeColor=apiConnectionTestResult.IsOk ? UiTheme.Text : UiTheme.Danger;
			_labelStatus.Text="OpenPMS API: "+apiConnectionTestResult.GetText();
		}

		private async void butSave_Click(object sender,EventArgs e) {
			if(!EnsurePfxPassword()) {
				return;//The .pfx still waits for its password; nothing is saved.
			}
			string problemApi=_textApiAddress.Text.Trim()=="" ? "type the server's name. The program works only with the OpenPMS API." : DbSettingsApi.GetAddressProblem(_textApiAddress.Text);
			if(problemApi!="") {
				MessageBox.Show("OpenPMS API address: "+problemApi,TITLE,MessageBoxButtons.OK,MessageBoxIcon.Warning);
				_textApiAddress.Focus();
				return;//Nothing is saved.
			}
			Cursor=Cursors.WaitCursor;
			DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(RequestFromScreen(),_configPath,_caCopyPath);
			if(dbSettingsResult.ExitCode==DbSettingsRunner.EXIT_OK) {
				//API-0b: the address after the certificates, in its own element of the same file; only when it changed.
				DbSettingsResult dbSettingsResultApi=DbSettingsApi.SaveAddress(_textApiAddress.Text,_configPath);
				if(dbSettingsResultApi!=null) {
					dbSettingsResult=new DbSettingsResult(dbSettingsResultApi.ExitCode,dbSettingsResult.Message+" "+dbSettingsResultApi.Message);
				}
			}
			Cursor=Cursors.Default;
			_labelStatus.ForeColor=UiTheme.Text;
			_labelStatus.Text=dbSettingsResult.Message;
			if(dbSettingsResult.ExitCode!=DbSettingsRunner.EXIT_OK) {
				MessageBox.Show(dbSettingsResult.Message,TITLE,MessageBoxButtons.OK,MessageBoxIcon.Warning);
				return;
			}
			Result=dbSettingsResult;
			_pfxPathPending=null;//imported
			_pfxPasswordPending=null;
			if(MessageBox.Show(dbSettingsResult.Message+"\r\n\r\nTest the OpenPMS API now?",TITLE,MessageBoxButtons.YesNo)==DialogResult.Yes) {
				Enabled=false;//saved already: nothing is changed while the test runs
				ApiConnectionTestResult apiConnectionTestResult;
				try {
					DbConnectionConfig dbConnectionConfigSaved=DbSettingsRunner.ReadCurrent(_configPath);
					apiConnectionTestResult=await RunTestAsync(_textApiAddress.Text.Trim(),dbConnectionConfigSaved.ClientCertThumbprint,dbConnectionConfigSaved.SslCa);
				}
				catch(DbSettingsException ex) {
					apiConnectionTestResult=new ApiConnectionTestResult();
					apiConnectionTestResult.ListLines.Add(ex.Message);
				}
				finally {
					Enabled=true;
				}
				MessageBox.Show(apiConnectionTestResult.GetText(),TITLE,MessageBoxButtons.OK,apiConnectionTestResult.IsOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
			}
			DialogResult=DialogResult.OK;
			Close();
		}
	}
}
