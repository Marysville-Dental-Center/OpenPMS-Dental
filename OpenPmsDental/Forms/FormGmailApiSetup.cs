// Vendor-direct integrations: Setup > Program Links > Gmail API, where the office enters its own Google OAuth client.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	///<summary>The Gmail API program link (docs/specs/vendor-direct/google.md, section 3.7): the office's own Google Cloud "Desktop app" OAuth client ID
	///and secret, and the Enabled box. OS-EMAIL: the secret is kept by the OpenPMS API, which talks to Google (setEmailOAuthClientSecret,
	///write-only: the window shows only whether one is stored), and only users with ManageHighSecurityProgProperties can change it. The client ID
	///and Enabled stay program link values. The window describes what the integration does and nothing more: no links or promotion. Nothing here
	///calls Google. Each email address is then authorized in Setup > Manage > E-mail.</summary>
	public partial class FormGmailApiSetup:FormODBase {
		private Program _program;
		///<summary>What the secret box showed on load (the mask when the API holds a secret, else ""), to tell whether the user changed it.</summary>
		private string _clientSecretLoaded="";
		private bool _canEditSecret;
		private const string SECRET_MASK="********";

		public FormGmailApiSetup() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormGmailApiSetup_Load(object sender,EventArgs e) {
			if(GoogleOAuthSettings.EnsureProgram()) {
				SetupListsL.SetInvalid(InvalidType.Programs);
			}
			_program=Programs.GetCur(ProgramName.GmailApi);
			if(_program==null) {
				MsgBox.Show(this,"The Gmail API program link could not be added to the database.");
				DialogResult=DialogResult.Cancel;
				Close();
				return;
			}
			checkEnabled.Checked=_program.Enabled;
			textClientId.Text=GoogleOAuthSettings.GetClientId();
			_canEditSecret=Security.IsAuthorized(EnumPermType.ManageHighSecurityProgProperties,suppressMessage:true);
			//OS-EMAIL: whether the OpenPMS API holds a secret; the secret itself never comes back.
			bool hasSecret;
			try {
				hasSecret=OpenPmsDentalBusiness.Api.Email.ApiEmail.GetClient().ListOAuthClients()
					.Exists(x => x.Provider=="Google" && x.HasSecret==true);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Gmail API setup: the client secret's state could not be read: "+ex.ToLogLine());
				textClientSecret.ReadOnly=true;
				_canEditSecret=false;
				labelSecretStatus.Text=Lan.g(this,"The OpenPMS API could not be asked whether a client secret is stored.");
				return;
			}
			_clientSecretLoaded=hasSecret ? SECRET_MASK : "";
			textClientSecret.Text=_clientSecretLoaded;//Shows that a secret is stored without putting it in the window.
			if(!_canEditSecret) {
				textClientSecret.ReadOnly=true;
			}
			if(!_canEditSecret) {
				labelSecretStatus.Text=Lan.g(this,"Changing the client secret needs the Manage High Security Program Properties permission.");
			}
			else {
				labelSecretStatus.Text="";
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			string clientId=textClientId.Text.Trim();
			if(checkEnabled.Checked && clientId=="") {
				MsgBox.Show(this,"Enter the client ID before enabling.");
				return;
			}
			if(clientId.IndexOfAny(new[] { ' ','\t','\r','\n' })>=0) {
				MsgBox.Show(this,"The client ID can't contain spaces.");
				return;
			}
			if(clientId!="" && !clientId.EndsWith(".apps.googleusercontent.com",StringComparison.OrdinalIgnoreCase)
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Google client IDs end in .apps.googleusercontent.com. Save this one anyway?"))
			{
				return;
			}
			string clientSecret=textClientSecret.Text.Trim();
			bool isSecretChanged=_canEditSecret && clientSecret!=_clientSecretLoaded;
			//The secret first, to the OpenPMS API, which keeps it sealed and logs the change: if it is refused, nothing is saved.
			if(isSecretChanged) {
				try {
					OpenPmsDentalBusiness.Api.Email.ApiEmail.GetClient().SetOAuthClientSecret("Google",clientSecret);
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					MessageBox.Show(this,ex.GetMessageAfter(Lan.g(this,"The client secret was not saved, so nothing was saved.")));
					return;
				}
			}
			bool isSaved=SetupListsL.TrySaveProgramLink(_program,() => {
				GoogleOAuthSettings.SetClientId(clientId);
				if(_program.Enabled!=checkEnabled.Checked) {
					Program programOld=_program.Copy();
					_program.Enabled=checkEnabled.Checked;
					Programs.Update(_program,programOld);
				}
			});
			if(!isSaved) {
				return;
			}
			SetupListsL.SetInvalid(InvalidType.Programs);
			DialogResult=DialogResult.OK;
		}
	}
}

namespace OpenPmsDental.VendorDirect {
	///<summary>Puts the Gmail API program link in Setup > Program Links (found by ProgramLinkSetupRegistry).</summary>
	public class GmailApiProgramLinkSetup:IProgramLinkSetup {
		public ProgramName ProgName {
			get {
				return ProgramName.GmailApi;
			}
		}

		public bool EnsureProgram() {
			return GoogleOAuthSettings.EnsureProgram();
		}

		public DialogResult OpenSetup(IWin32Window owner) {
			using(FormGmailApiSetup formGmailApiSetup=new FormGmailApiSetup()) {
				return formGmailApiSetup.ShowDialog(owner);
			}
		}
	}
}
