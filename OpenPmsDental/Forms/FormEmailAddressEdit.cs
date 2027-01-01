using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using CodeBase.VendorDirect;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Microsoft365;
using Newtonsoft.Json;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.SetupLists;
using ApiEmailAddress=OpenPmsDentalBusiness.Api.EmailAddress;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormEmailAddressEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private EmailAddress _emailAddress;
		///<summary>LOST-CHANGES: the address as it was read, or last saved here.</summary>
		private readonly EmailAddress _emailAddressOld;
		private bool _isNew;
		private OAuthType _authenticationType=OAuthType.None;
		///<summary>OS-EMAIL: the address as the OpenPMS API has it (its credential's state, who signed in, the last download's error); the API keeps
		///the password and the Gmail and Microsoft 365 sign-ins, never shown and never sent to this computer. Null for a new address, or when the API
		///could not be asked (_apiReadError says why).</summary>
		private ApiEmailAddress _emailAddressApi;
		private string _apiReadError="";
		///<summary>True when a sign-in in this window granted read access (Download incoming emails).</summary>
		private bool _isReadGrantedThisSession;
		///<summary>Whether the Gmail and Microsoft 365 choices show, as Load decides (Control.Visible reads false until the window shows).</summary>
		private bool _isRadioGmailShown;
		private bool _isRadioMicrosoftShown;
		///<summary>Something was stored, also when the window is closed without Save: a sign-in stores the address first.</summary>
		public bool IsStored { get; private set; }

		///<summary></summary>
		public FormEmailAddressEdit(EmailAddress emailAddress,bool isOpenedFromEmailSetup=false) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<EmailAddress>(textSMTPserver,nameof(EmailAddress.SMTPserver));
			_textLimits.Set<EmailAddress>(textUsername,nameof(EmailAddress.EmailUsername));
			_textLimits.Set<EmailAddress>(textSender,nameof(EmailAddress.SenderAddress));
			_textLimits.Set<EmailAddress>(textSMTPserverIncoming,nameof(EmailAddress.Pop3ServerIncoming));
			_textLimits.Set<EmailAddress>(textParams,nameof(EmailAddress.QueryString));
			Lan.F(this);
			_emailAddress=emailAddress.Clone();//what is typed and not saved stays out of the list behind
			_emailAddressOld=emailAddress.Clone();
			_authenticationType=emailAddress.AuthenticationType;
			List<long> listDefaultAddressNums=new List<long>();
			listDefaultAddressNums.Add(PrefC.GetLong(PrefName.EmailNotifyAddressNum));
			listDefaultAddressNums.Add(PrefC.GetLong(PrefName.EmailDefaultAddressNum));
			if(isOpenedFromEmailSetup && Security.IsAuthorized(EnumPermType.SecurityAdmin,suppressMessage:true)
				&& (_isNew || !listDefaultAddressNums.Contains(_emailAddress.EmailAddressNum)))
			{
				butPickUserod.Visible=true;
			}
		}

		public FormEmailAddressEdit(long userNum,bool isOpenedFromEmailSetup=false) : this(new EmailAddress() { UserNum=userNum },isOpenedFromEmailSetup) {
			_isNew=true;
		}

		private void FormEmailAddress_Load(object sender,System.EventArgs e) {
			//The Gmail API program link is inserted at runtime (Enabled=0) the first time it is needed. No Google call is made here.
			try {
				if(GoogleOAuthSettings.EnsureProgram()) {
					SetupListsL.SetInvalid(InvalidType.Programs);
				}
			}
			catch(Exception ex) {
				ex.DoNothing();//Without the row the Gmail option simply stays hidden.
			}
			bool enableEmailFields=true;
			if(_emailAddress!=null) {
				textSMTPserver.Text=_emailAddress.SMTPserver;
				textUsername.Text=_emailAddress.EmailUsername;
				textPassword.Text="";//OS-EMAIL: the password is kept by the OpenPMS API, write-only; the line beside the box says whether one is stored.
				textPort.Text=_emailAddress.ServerPort.ToString();
				checkSSL.Checked=_emailAddress.UseSSL;
				textSender.Text=_emailAddress.SenderAddress;
				textSMTPserverIncoming.Text=_emailAddress.Pop3ServerIncoming;
				textPortIncoming.Text=_emailAddress.ServerPortIncoming.ToString();
				//Both EmailNotifyAddressNum and EmailDefaultAddressNum could be 0 (unset), in which case we still may want to display the user.
				List<long> listDefaultAddressNums=new List<long>();
				listDefaultAddressNums.Add(PrefC.GetLong(PrefName.EmailNotifyAddressNum));
				listDefaultAddressNums.Add(PrefC.GetLong(PrefName.EmailDefaultAddressNum));
				if(_isNew || !listDefaultAddressNums.Contains(_emailAddress.EmailAddressNum)) {
					Userod userod=Userods.GetUser(_emailAddress.UserNum);
					textUserod.Tag=userod;
					textUserod.Text=userod?.UserName;
				}
				else {
					panelUserod.Visible=false;
				}
				if(_authenticationType==OAuthType.None) {
					radioPassword.Checked=true;
				}
				else if(_authenticationType==OAuthType.Google) {
					radioGmail.Checked=true;
					enableEmailFields=false;
					checkDownloadGmail.Checked=_emailAddress.DownloadInbox;
					textParams.Text=_emailAddress.QueryString;
					checkUnreadGmail.Checked=_emailAddress.QueryString.ToLower().Contains("is:unread");
				}
				else if(_authenticationType==OAuthType.Microsoft) {
					radioMicrosoft.Checked=true;
					enableEmailFields=false;
					checkDownloadMicrosoft.Checked=_emailAddress.DownloadInbox;
				}
			}
			//Ground rules 6 and 7: Gmail and Microsoft 365 sign-in are offered only once their program link is enabled in Setup > Program Links. An
			//address already set up for one of them still shows its state, so an office sees its own setting.
			bool isGmailEnabled=GoogleOAuthSettings.IsEnabled;
			radioGmail.Visible=isGmailEnabled || _authenticationType==OAuthType.Google;
			_isRadioGmailShown=isGmailEnabled || _authenticationType==OAuthType.Google;//Visible reads false until the window shows.
			butAuthGoogle.Enabled=isGmailEnabled;
			bool isMicrosoft365Enabled=Microsoft365Program.IsEnabled();
			radioMicrosoft.Visible=isMicrosoft365Enabled || _authenticationType==OAuthType.Microsoft;
			_isRadioMicrosoftShown=isMicrosoft365Enabled || _authenticationType==OAuthType.Microsoft;
			butAuthMicrosoft.Enabled=isMicrosoft365Enabled;
			ReadApiAddress();
			RefreshEmailTextFields(enableEmailFields);
		}

		///<summary>S0-F: sizes the Email Authentication box to what it shows, so no empty area is left (with the Gmail and Microsoft 365 program links
		///off, it held only Password in a box made for both sign-in boxes). The shown choices stack from the top; the password, or the chosen
		///sign-in's box, goes to their right, all three at one place since only one shows at a time; the box ends below the taller of the two. The
		///incoming and outgoing settings and the user below follow, and so does the window's height (the buttons are anchored to its bottom).
		///Called from RefreshEmailTextFields, so it runs on Load and whenever the choice changes. The designer keeps every box in its own place for
		///editing.</summary>
		private void LayoutAuthentication() {
			Control controlDetails=panelPassword;
			if(radioGmail.Checked) {
				controlDetails=groupGmail;
			}
			else if(radioMicrosoft.Checked) {
				controlDetails=groupMicrosoft;
			}
			Size sizeDetails96=new Size(LayoutManager.Unscale(controlDetails.Width),LayoutManager.Unscale(controlDetails.Height));
			EmailAuthenticationLayout emailAuthenticationLayout=CalculateAuthenticationLayout(_isRadioGmailShown,_isRadioMicrosoftShown,
				isPasswordDetails:controlDetails==panelPassword,LayoutManager.Unscale(radioPassword.Height),sizeDetails96);
			List<RadioButton> listRadioButtons=new List<RadioButton>() { radioPassword };
			if(_isRadioGmailShown) {
				listRadioButtons.Add(radioGmail);
			}
			if(_isRadioMicrosoftShown) {
				listRadioButtons.Add(radioMicrosoft);
			}
			for(int i=0;i<listRadioButtons.Count;i++) {
				LayoutManager.MoveLocation(listRadioButtons[i],new Point(listRadioButtons[i].Left,LayoutManager.Scale(emailAuthenticationLayout.ListYRadios[i])));
			}
			LayoutManager.MoveLocation(controlDetails,new Point(LayoutManager.Scale(emailAuthenticationLayout.PointDetails.X),
				LayoutManager.Scale(emailAuthenticationLayout.PointDetails.Y)));
			LayoutManager.MoveHeight(groupAuthentication,LayoutManager.Scale(emailAuthenticationLayout.HeightGroup));
			int shift=groupAuthentication.Bottom+LayoutManager.Scale(EmailAuthenticationLayout.GapBelow)-groupIncoming.Top;
			if(shift==0) {
				return;
			}
			LayoutManager.MoveLocation(groupIncoming,new Point(groupIncoming.Left,groupIncoming.Top+shift));
			LayoutManager.MoveLocation(groupOutgoing,new Point(groupOutgoing.Left,groupOutgoing.Top+shift));
			LayoutManager.MoveLocation(panelUserod,new Point(panelUserod.Left,panelUserod.Top+shift));
			if(HasShown) {
				Height+=shift;//The window grows or shrinks at its bottom, under the user's eyes.
				return;
			}
			//On Load: the window stays centered where FormODBase put it.
			Bounds=new Rectangle(Left,Top-shift/2,Width,Height+shift);
		}

		///<summary>S0-F: the layout of the Email Authentication box in 96 dpi pixels (LayoutAuthentication scales it). isGmailShown and
		///isMicrosoftShown: those choices show under Password. isPasswordDetails: the password shows beside the choices (Password is chosen),
		///otherwise the chosen sign-in's box of sizeDetails96. heightRadio96: the height of one choice.</summary>
		public static EmailAuthenticationLayout CalculateAuthenticationLayout(bool isGmailShown,bool isMicrosoftShown,bool isPasswordDetails,int heightRadio96,
			Size sizeDetails96)
		{
			EmailAuthenticationLayout emailAuthenticationLayout=new EmailAuthenticationLayout();
			int countRadios=1+(isGmailShown ? 1 : 0)+(isMicrosoftShown ? 1 : 0);
			for(int i=0;i<countRadios;i++) {
				emailAuthenticationLayout.ListYRadios.Add(EmailAuthenticationLayout.TopRadios+i*EmailAuthenticationLayout.StepRadios);
			}
			int bottomRadios=emailAuthenticationLayout.ListYRadios[countRadios-1]+heightRadio96;
			//The password's label lines up with the Password choice; a sign-in box starts just below the box's title.
			int topDetails=(isPasswordDetails ? EmailAuthenticationLayout.TopPassword : EmailAuthenticationLayout.TopSignInBox);
			emailAuthenticationLayout.PointDetails=new Point(EmailAuthenticationLayout.LeftDetails,topDetails);
			int bottomDetails=topDetails+sizeDetails96.Height;
			emailAuthenticationLayout.HeightGroup=Math.Max(bottomRadios,bottomDetails)+EmailAuthenticationLayout.MarginBottom;
			return emailAuthenticationLayout;
		}

		///<summary>Where the controls of the Email Authentication box go, in 96 dpi pixels inside the box.</summary>
		public class EmailAuthenticationLayout {
			///<summary>The top of the first choice (Password), as in the designer: the layout grid's content top in a group box (its 19 px
			///title band + UiGrid.TITLE_GAP, UI-12).</summary>
			public const int TopRadios=19+UiGrid.TITLE_GAP;
			///<summary>From one choice to the next, as in the designer: a choice's 20 px + UiGrid.LIST_GAP.</summary>
			public const int StepRadios=20+UiGrid.LIST_GAP;
			///<summary>Right of the choices: the widest, Gmail (OAuth), ends at 110; UiGrid.BAND_GAP after it.</summary>
			public const int LeftDetails=110+UiGrid.BAND_GAP;
			///<summary>The password panel's top: its label and box (the field height, the panel's height) on the Password choice's row.</summary>
			public const int TopPassword=TopRadios-(UiGrid.FIELD_HEIGHT-20)/2;
			///<summary>A sign-in box's top: the group's content top, as the Gmail box is in the designer.</summary>
			public const int TopSignInBox=TopRadios;
			///<summary>Below the lowest control: the grid's padding.</summary>
			public const int MarginBottom=UiGrid.PAD;
			///<summary>From the box to the incoming and outgoing settings below it: the grid's gap between containers.</summary>
			public const int GapBelow=UiGrid.SIBLING_GAP;
			///<summary>The top of each shown choice: Password, then Gmail (OAuth) and Microsoft 365 when they show.</summary>
			public List<int> ListYRadios=new List<int>();
			///<summary>The top left of the password panel or of the chosen sign-in's box.</summary>
			public Point PointDetails;
			public int HeightGroup;
		}

		private void RefreshEmailTextFields(bool isEnablingEmailFields=false) {
			//OAuth uses the API instead of ports so we can disable and autofill fields
			textPassword.Enabled=isEnablingEmailFields;
			textSMTPserver.ReadOnly=!isEnablingEmailFields;
			textPort.Enabled=isEnablingEmailFields;
			textSMTPserverIncoming.ReadOnly=!isEnablingEmailFields;
			textPortIncoming.Enabled=isEnablingEmailFields;
			panelPassword.Visible=radioPassword.Checked;
			groupMicrosoft.Visible=radioMicrosoft.Checked;
			groupGmail.Visible=radioGmail.Checked;
			textUsername.ReadOnly=false;
			if(radioGmail.Checked) {
				//The scopes asked for depend on Download incoming emails, so it can be ticked before authorizing.
				checkDownloadGmail.Enabled=true;
				if(!HasSignIn(OAuthType.Google)) { //Not authorized
					butClearTokensGmail.Enabled=false;
					textSMTPserver.Text="";
					textPort.Text="";
				}
				else {
					//The sign-in belongs to one mailbox. Sign out to change the address.
					textUsername.ReadOnly=true;
					butClearTokensGmail.Enabled=true;
					textSMTPserver.Text="smtp.gmail.com";
					textPort.Text="0";
				}
				if(checkDownloadGmail.Checked) {
					textPassword.Text="";
					textSMTPserverIncoming.Text="pop.gmail.com";
					textPortIncoming.Text="0";
					textParams.Enabled=true;
					checkUnreadGmail.Enabled=true;
				}
				else {
					textSMTPserverIncoming.Text="";
					textPortIncoming.Text="";
					textParams.Text="";
					textParams.Enabled=false;
					checkUnreadGmail.Checked=false;
					checkUnreadGmail.Enabled=false;
				}
			}
			else if(radioMicrosoft.Checked) {
				textPassword.Text="";
				textSMTPserverIncoming.Text="";
				textPortIncoming.Text="";
				textSMTPserver.Text="";
				textPort.Text="";
				//The sign-in asks for Mail.Read only when Download incoming emails is ticked, so it can be ticked before signing in.
				checkDownloadMicrosoft.Enabled=true;
				if(!HasSignIn(OAuthType.Microsoft)) { //Not signed in
					butClearTokensMicrosoft.Enabled=false;
				}
				else {
					textUsername.ReadOnly=true;
					butClearTokensMicrosoft.Enabled=true;
					textSMTPserver.Text="smtp.outlook.com";
					textPort.Text="0";
					if(checkDownloadMicrosoft.Checked) {
						textSMTPserverIncoming.Text="pop.outlook.com";
						textPortIncoming.Text="0";
					}
				}
			}
			RefreshStatusLabels();
			LayoutAuthentication();
		}

		///<summary>OS-EMAIL: reads the address's credential state from the OpenPMS API (getEmailAddress). A new address has none yet.</summary>
		private void ReadApiAddress() {
			_emailAddressApi=null;
			_apiReadError="";
			if(_emailAddress.EmailAddressNum==0) {
				return;
			}
			try {
				_emailAddressApi=ApiEmail.GetClient().GetAddress(_emailAddress.EmailAddressNum).Value;
			}
			catch(ApiException ex) {
				ApiLog.Write("Edit Email Address: the address's state could not be read: "+ex.ToLogLine());
				_apiReadError=ex.Message;
			}
		}

		///<summary>Shows the credential's state at the OpenPMS API: the password stored or not, or whom the address is signed in as. Passwords,
		///tokens and caches are never shown, nor sent to this computer.</summary>
		private void RefreshStatusLabels() {
			butAuthGoogle.Text=Lan.g(this,HasSignIn(OAuthType.Google) ? "Re-authorize..." : "Authorize...");
			butAuthMicrosoft.Text=Lan.g(this,"Sign in...");
			if(_apiReadError!="") {
				//The reason is in the API log; the box says only that the state is unknown.
				string textError=Lan.g(this,"Not known: the OpenPMS API could not be asked.");
				labelPasswordStatus.Text=Lan.g(this,"Not known.");//the password's state has a short line beside its box
				labelGmailStatus.Text=textError;
				labelMicrosoftStatus.Text=textError;
				return;
			}
			labelPasswordStatus.Text=EmailCredentialText.GetPasswordText(IsSavedAs(OAuthType.None) ? _emailAddressApi : null);
			labelGmailStatus.Text=EmailCredentialText.GetSignInText(IsSavedAs(OAuthType.Google) ? _emailAddressApi : null);
			labelMicrosoftStatus.Text=EmailCredentialText.GetSignInText(IsSavedAs(OAuthType.Microsoft) ? _emailAddressApi : null);
		}

		///<summary>True when the API holds the address with this kind of credential (the saved choice).</summary>
		private bool IsSavedAs(OAuthType oAuthType) {
			return _emailAddressApi!=null && _emailAddressApi.AuthenticationType==oAuthType.ToString();
		}

		///<summary>True if the API holds a sign-in of this kind for the address (it may need a new sign-in: CredentialState NeedsSignIn).</summary>
		private bool HasSignIn(OAuthType oAuthType) {
			return IsSavedAs(oAuthType) && _emailAddressApi.CredentialState!=EmailCredentialText.StateNone;
		}

		private void ClearGmailInfo() {
			checkDownloadGmail.Checked=false;
			textParams.Text="";
			checkUnreadGmail.Checked=false;
			textSMTPserver.Text="";
			textPort.Text="";
			groupGmail.Visible=false;
		}

		private void ClearMicrosoftInfo() {
			textUsername.ReadOnly=false;
			checkDownloadMicrosoft.Checked=false;
			textPassword.Text="";
			textSMTPserver.Text="";
			textPort.Text="";
			groupMicrosoft.Visible=false;
		}

		///<summary>Download incoming emails needs read access, which a sign-in asks for only when it is ticked: a sign-in made without it is made
		///again. Returns false if the box is to be unticked.</summary>
		private bool EnsureReadAccess(OAuthType oAuthType) {
			if(!HasSignIn(oAuthType) || _emailAddress.DownloadInbox || _isReadGrantedThisSession) {
				return true;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Downloading incoming emails needs read access, which this sign-in may not include. Sign in again now?")) {
				return true;//Kept ticked; the download reports a refused read in the Inbox.
			}
			return SignIn(oAuthType);
		}

		private void checkDownloadGmail_CheckedChanged(object sender,EventArgs e) {
			if(checkDownloadGmail.Checked && !EnsureReadAccess(OAuthType.Google)) {
				checkDownloadGmail.Checked=false;
			}
			SetGmailDownloadFields();
			RefreshStatusLabels();
		}

		private void SetGmailDownloadFields() {
			if(checkDownloadGmail.Checked) {
				textSMTPserverIncoming.Text="pop.gmail.com";
				textPortIncoming.Text="0";
				checkUnreadGmail.Enabled=true;
				textParams.Enabled=true;
				checkUnreadGmail.Checked=textParams.Text.ToLower().Contains("is:unread");
			}
			else {
				textSMTPserverIncoming.Text="";
				textPortIncoming.Text="";
				textParams.Text="";
				textParams.Enabled=false;
				checkUnreadGmail.Checked=false;
				checkUnreadGmail.Enabled=false;
			}
		}

		private void checkDownloadMicrosoft_CheckedChanged(object sender,EventArgs e) {
			if(checkDownloadMicrosoft.Checked && !EnsureReadAccess(OAuthType.Microsoft)) {
				checkDownloadMicrosoft.Checked=false;
			}
			if(checkDownloadMicrosoft.Checked && HasSignIn(OAuthType.Microsoft)) {
				textSMTPserverIncoming.Text="pop.outlook.com";
				textPortIncoming.Text="0";
			}
			else {
				textSMTPserverIncoming.Text="";
				textPortIncoming.Text="";
			}
		}
		private void checkUnreadGmail_CheckedChanged(object sender,EventArgs e) {
			string strIsUnread="is:unread";
			string queryString=textParams.Text;
			if(checkUnreadGmail.Checked) {
				//Add is:unread if it is not present within the current query params.
				if(!queryString.ToLower().Contains(strIsUnread)) {
					queryString=queryString.Trim()+" "+strIsUnread;
				}
			}
			else {
				int index=queryString.ToLower().IndexOf(strIsUnread);
				//Remove is:unread if it is present within the current query params.
				if(index>-1) {
					queryString=textParams.Text.Remove(index,strIsUnread.Length);
				}
			}
			textParams.Text=queryString;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(_isNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(_emailAddress.EmailAddressNum==PrefC.GetLong(PrefName.EmailDefaultAddressNum)) {
				MsgBox.Show(this,"Cannot delete the default email address.");
				return;
			}
			if(_emailAddress.EmailAddressNum==PrefC.GetLong(PrefName.EmailNotifyAddressNum)) {
				MsgBox.Show(this,"Cannot delete the notify email address.");
				return;
			}
			Clinic clinic=Clinics.GetFirstOrDefault(x => x.EmailAddressNum==_emailAddress.EmailAddressNum);
			if(clinic!=null) {
				MessageBox.Show(Lan.g(this,"Cannot delete the email address because it is used by clinic")+" "+clinic.Description);
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this email address?")) {
				return;
			}
			try {
				EmailAddresses.Delete(_emailAddress.EmailAddressNum);//OS-EMAIL: the API deletes the credentials too and revokes a Google grant.
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			DataValid.SetInvalid(InvalidType.Email);
			DialogResult=DialogResult.OK;//OK triggers a refresh for the grid.
		}

		///<summary>O-13: imports the address's Direct certificate from the Direct provider's file (and the provider's trust anchor). OS-EMAIL: into
		///the practice's key store at the OpenPMS API, for the saved address (a new one is saved first).</summary>
		private void butRegisterCertificate_Click(object sender,EventArgs e) {
			if(textUsername.Text.Trim()=="") {
				MsgBox.Show(this,"Enter the email address first.");
				return;
			}
			if(DirectCertificateImport.GetAddressError(textUsername.Text.Trim())!="") {
				//A plain SMTP login: the certificate window shows the address read-only, so it is fixed here.
				MsgBox.Show(this,"The Direct certificate is found by the user name. Enter the Direct address (name@domain) in Username or email address, then "
					+"click Certificate.");
				return;
			}
			if(_emailAddress.EmailAddressNum==0 && !SaveAddress()) {//OS-EMAIL: the practice's key store keeps the certificate for a saved address.
				return;
			}
			using FormEmailCertRegister formEmailCertRegister=new FormEmailCertRegister(textUsername.Text.Trim(),_emailAddress.EmailAddressNum);
			formEmailCertRegister.ShowDialog();
		}

		private void butPickUserod_Click(object sender,EventArgs e) {
			List<Clinic> listClinics=Clinics.GetDeepCopy();
 			if(listClinics.Any(x=>x.EmailAddressNum==_emailAddress.EmailAddressNum)) {
				MsgBox.Show(this,"Cannot associate a user to an email address that is linked to a clinic.");
				return;
			}
			FrmUserPick frmUserPick=new FrmUserPick();
			frmUserPick.UserNumSuggested=((Userod)textUserod.Tag)?.UserNum??0;//Preselect current selection.
			frmUserPick.ShowDialog();
			if(!frmUserPick.IsDialogOK) {
				return;
			}
			Userod userod=Userods.GetUser(frmUserPick.UserNumSelected);
			if(userod.UserNum==(((Userod)textUserod.Tag)?.UserNum??0)) {
				return;//No change.
			}
			//grabs from the database in case the cache hasn't refreshed
			EmailAddress emailAddress=EmailAddresses.GetForUserDb(userod.UserNum);
			if(emailAddress!=null) {
				MsgBox.Show(this,"User email already exists for "+userod.UserName);
				return;
			}
			textUserod.Tag=userod;
			textUserod.Text=userod.UserName;
		}

		///<summary>True if this address is the practice's default or notify address, or a clinic's address.</summary>
		private bool IsSharedAddress() {
			if(_isNew || _emailAddress.EmailAddressNum==0) {
				return false;
			}
			if(_emailAddress.EmailAddressNum==PrefC.GetLong(PrefName.EmailDefaultAddressNum)
				|| _emailAddress.EmailAddressNum==PrefC.GetLong(PrefName.EmailNotifyAddressNum))
			{
				return true;
			}
			return Clinics.GetFirstOrDefault(x => x.EmailAddressNum==_emailAddress.EmailAddressNum)!=null;
		}

		///<summary>Asks whether to sign out of providerName. For the practice, notify or a clinic address it also warns that email stops.</summary>
		private bool ConfirmSignOut(string providerName) {
			string message=Lan.g(this,"Do you want to sign out of")+" "+providerName+"?";
			if(IsSharedAddress()) {
				message+="\r\n\r\n"+Lan.g(this,"This is a default or clinic email address. Email from it stops until someone authorizes it again.");
			}
			return MessageBox.Show(this,message,Text,MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		///<summary>OS-EMAIL: signs the address out at the OpenPMS API (signOutEmailAddress): the API deletes the stored sign-in and revokes a Google
		///grant (unless another address uses the same mailbox). Returns false, with the reason shown, if the API refused.</summary>
		private bool SignOut() {
			if(_emailAddress.EmailAddressNum==0 || _emailAddressApi==null || _emailAddressApi.CredentialState==EmailCredentialText.StateNone) {
				return true;
			}
			try {
				_emailAddressApi=ApiEmail.GetClient().SignOut(_emailAddress.EmailAddressNum);
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return false;
			}
			_isReadGrantedThisSession=false;
			return true;
		}

		private void butClearTokensGmail_Click(object sender,EventArgs e) {
			if(!ConfirmSignOut("Gmail") || !SignOut()) {
				return;
			}
			_authenticationType=OAuthType.None;
			ClearGmailInfo();
			RefreshEmailTextFields(isEnablingEmailFields:true);
		}

		private void butClearTokensMicrosoft_Click(object sender,EventArgs e) {
			if(!ConfirmSignOut("Microsoft 365") || !SignOut()) {
				return;
			}
			_authenticationType=OAuthType.None;
			ClearMicrosoftInfo();
			RefreshEmailTextFields(isEnablingEmailFields:true);
		}

		///<summary>Authorizes this address to send (and, with Download incoming emails ticked, read) mail through the Gmail API with the office's own
		///OAuth client, held by the OpenPMS API (google.md): the system browser, a redirect to this computer's loopback listener, which forwards the
		///code to the API. The person authorizing must sign in to Google as this mailbox. The address is saved first.</summary>
		private void butAuthGoogle_Click(object sender,EventArgs e) {
			SignIn(OAuthType.Google);
			RefreshEmailTextFields();
		}

		///<summary>Signs this address in to Microsoft 365 with the office's own app registration, held by the OpenPMS API (microsoft-365.md): the
		///system browser and this computer's loopback listener, or the device code per the program link. The address is saved first.</summary>
		private void butAuthMicrosoft_Click(object sender,EventArgs e) {
			SignIn(OAuthType.Microsoft);
			RefreshEmailTextFields();
		}

		///<summary>OS-EMAIL: saves the address with this sign-in's kind, then runs the sign-in at the OpenPMS API (startEmailAddressSignIn, the
		///browser and the loopback listener, completeEmailAddressSignIn; or Microsoft's device code). No token reaches this computer. Returns true
		///if the address is signed in now.</summary>
		private bool SignIn(OAuthType oAuthType) {
			string providerName=oAuthType==OAuthType.Google ? "Gmail" : "Microsoft 365";
			if(oAuthType==OAuthType.Google && !GoogleOAuthSettings.IsEnabled) {
				MessageBox.Show(this,Lan.g(this,GoogleOAuthSettings.MessageNotEnabled));
				return false;
			}
			if(oAuthType==OAuthType.Microsoft && !Microsoft365Program.IsEnabled()) {
				MessageBox.Show(this,Lan.g(this,Microsoft365Errors.MessageTurnedOff));
				return false;
			}
			if(textUsername.Text.Trim()=="") {
				MessageBox.Show(this,Lan.g(this,"Enter the email address first, then sign in as that mailbox at")+" "+providerName+".");
				return false;
			}
			bool isDownloading=oAuthType==OAuthType.Google ? checkDownloadGmail.Checked : checkDownloadMicrosoft.Checked;
			_authenticationType=oAuthType;
			if(!SaveAddress(isBeforeSignIn:true)) {
				return false;
			}
			EmailSignInMethod emailSignInMethod=EmailSignInMethod.Browser;
			string redirectHost=EmailSignInFlow.GetRedirectHost(oAuthType,"");
			if(oAuthType==OAuthType.Microsoft) {
				Microsoft365Config microsoft365Config=Microsoft365Program.GetConfig();
				if(microsoft365Config.SignInMethod==Microsoft365SignInMethod.DeviceCode) {
					emailSignInMethod=EmailSignInMethod.DeviceCode;
				}
				redirectHost=EmailSignInFlow.GetRedirectHost(oAuthType,microsoft365Config.GetRedirectUriOrDefault());
			}
			long emailAddressNum=_emailAddress.EmailAddressNum;
			EmailSignInFlow emailSignInFlow=new EmailSignInFlow(ApiEmail.GetClient(),url => SystemBrowser.Open(url),ShowDeviceCode);
			EmailSignIn emailSignIn=null;
			Exception exception=null;
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Waiting for the sign-in in the browser")+"...";
			progressWin.ActionCancel=() => cancellationTokenSource.Cancel();
			progressWin.ActionMain=() => {
				try {
					emailSignIn=emailSignInFlow.RunAsync(emailAddressNum,emailSignInMethod,isDownloading,redirectHost,cancellationTokenSource.Token)
						.GetAwaiter().GetResult();//ProgressWin runs this off the UI thread.
				}
				catch(Exception ex) {
					exception=ex;//Kept here: ProgressWin would rethrow only an inner exception.
				}
			};
			try {
				progressWin.ShowDialog();
			}
			catch(Exception ex) {
				exception=ex;
			}
			if(progressWin.IsCancelled) {
				cancellationTokenSource.Cancel();
				ReadApiAddress();
				return false;
			}
			ReadApiAddress();
			if(exception is OperationCanceledException) {
				return false;
			}
			if(exception is TimeoutException) {
				MsgBox.Show(this,"The browser did not come back to this program. Try again.");
				return false;
			}
			if(exception is ApiException apiException) {
				MessageBox.Show(this,Lan.g(this,"The sign-in did not complete.")+"\r\n"+apiException.Message);
				return false;
			}
			if(exception!=null) {
				FriendlyException.Show(Lan.g(this,"The sign-in did not complete."),exception);
				return false;
			}
			if(emailSignIn==null || emailSignIn.Status!=EmailSignInFlow.StatusSignedIn) {
				if(emailSignIn!=null) {
					MessageBox.Show(this,EmailSignInFlow.GetFailureText(emailSignIn));
				}
				return false;
			}
			TakeSignedIn(oAuthType,isDownloading,emailSignIn);
			DataValid.SetInvalid(InvalidType.Email);
			return true;
		}

		///<summary>What a completed sign-in changes in the window.</summary>
		private void TakeSignedIn(OAuthType oAuthType,bool isDownloading,EmailSignIn emailSignIn) {
			if(isDownloading && emailSignIn.ReadAccessGranted==false) {
				//The OpenPMS API turned the download off, so ticking the box again is a change.
				_emailAddress.DownloadInbox=false;
				_emailAddressOld.DownloadInbox=false;
				MsgBox.Show(this,"Read access was not granted; this address can send but not download mail.");
				if(oAuthType==OAuthType.Google) {
					checkDownloadGmail.Checked=false;
					SetGmailDownloadFields();
				}
				else {
					checkDownloadMicrosoft.Checked=false;
				}
			}
			else if(isDownloading) {
				_isReadGrantedThisSession=true;
			}
			if(!string.IsNullOrWhiteSpace(emailSignIn.SignedInAs) && oAuthType==OAuthType.Microsoft) {
				textUsername.Text=emailSignIn.SignedInAs;
			}
		}

		///<summary>Microsoft's device code: opens the page and shows the code in a message on a thread of its own, so the progress window keeps waiting
		///for the sign-in.</summary>
		private static void ShowDeviceCode(string userCode,string verificationUri) {
			try {
				SystemBrowser.Open(verificationUri);
			}
			catch(Exception ex) {
				ex.DoNothing();//The message still names the page.
			}
			Thread thread=new Thread(() => {
				try {
					CodeBase.UiTheme.InitWinForms();
					MessageBox.Show(Lan.g("FormEmailAddressEdit","To sign in, open")+" "+verificationUri+" "+Lan.g("FormEmailAddressEdit","and enter the code")+" "
						+userCode+".\r\n\r\n"+Lan.g("FormEmailAddressEdit","Press Ctrl+C to copy this text."),"Microsoft 365");
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			});
			thread.IsBackground=true;
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
		}

		private void radioPassword_Click(object sender,EventArgs e) {
			if(_authenticationType==OAuthType.Google && HasSignIn(OAuthType.Google)) {
				if(!ConfirmSignOut("Gmail") || !SignOut()) {
					radioGmail.Checked=true;
					return;
				}
			}
			else if(_authenticationType==OAuthType.Microsoft && HasSignIn(OAuthType.Microsoft)) {
				if(!ConfirmSignOut("Microsoft 365") || !SignOut()) {
					radioMicrosoft.Checked=true;
					return;
				}
			}
			_authenticationType=OAuthType.None;
			ClearGmailInfo();
			ClearMicrosoftInfo();
			RefreshEmailTextFields(true);
		}

		private void radioGmail_Click(object sender,EventArgs e) {
			if(_authenticationType==OAuthType.Google) {
				return;
			}
			if(_authenticationType==OAuthType.Microsoft && HasSignIn(OAuthType.Microsoft)) {
				if(!ConfirmSignOut("Microsoft 365") || !SignOut()) {
					radioMicrosoft.Checked=true;
					return;
				}
			}
			_authenticationType=OAuthType.None;
			ClearMicrosoftInfo();
			RefreshEmailTextFields();
		}

		private void radioMicrosoft_Click(object sender,EventArgs e) {
			if(_authenticationType==OAuthType.Microsoft) {
				return;
			}
			if(_authenticationType==OAuthType.Google && HasSignIn(OAuthType.Google)) {
				if(!ConfirmSignOut("Gmail") || !SignOut()) {
					radioGmail.Checked=true;
					return;
				}
			}
			_authenticationType=OAuthType.None;
			ClearGmailInfo();
			RefreshEmailTextFields();
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!SaveAddress()) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		///<summary>What somebody else changed of the address, in words.</summary>
		private static string GetTextOfStored(string name,System.Text.Json.Nodes.JsonNode value) {
			switch(name) {
				case nameof(EmailAddress.ServerPort):
				case nameof(EmailAddress.ServerPortIncoming):
					return value?.ToString();
				case nameof(EmailAddress.UserNum):
					return value==null ? null : Userods.GetName((long)value);
				case nameof(EmailAddress.AuthenticationType):
					string authenticationType=value?.ToString();
					return authenticationType==nameof(OAuthType.Google) ? "Gmail" : authenticationType==nameof(OAuthType.Microsoft) ? "Microsoft 365" : Lan.g("FormEmailAddressEdit","Password");
				default:
					return null;
			}
		}

		///<summary>OS-EMAIL: checks and saves the address through the OpenPMS API (createEmailAddress or updateEmailAddress), then a typed password
		///(setEmailAddressPassword, write-only). The window stays open: Save closes it, a sign-in goes on. Returns false, with the reason shown, if
		///not all of it was saved. isBeforeSignIn: a download that is ticked now waits for the sign-in that grants the read access, which the OpenPMS API asks for; Save stores it.</summary>
		private bool SaveAddress(bool isBeforeSignIn=false) {
			if(_textLimits.IsTooLong()) {
				return false;
			}
			try {
				PIn.Int(textPort.Text);
			}
			catch {
				MsgBox.Show(this,"Invalid outgoing port number.");
				return false;
			}
			try {
				PIn.Int(textPortIncoming.Text);
			}
			catch {
				MsgBox.Show(this,"Invalid incoming port number.");
				return false;
			}
			if(string.IsNullOrWhiteSpace(textUsername.Text)) {
				MsgBox.Show(this,"Please enter a valid email address.");
				return false;
			}
			//Only checks against non-user email addresses.
			if(EmailAddresses.AddressExists(textUsername.Text,_emailAddress.EmailAddressNum)) {
				MsgBox.Show(this,"This email address already exists.");
				return false;
			}
			_emailAddress.SMTPserver=PIn.String(textSMTPserver.Text);
			_emailAddress.EmailUsername=PIn.String(textUsername.Text);
			_emailAddress.ServerPort=PIn.Int(textPort.Text);
			_emailAddress.UseSSL=checkSSL.Checked;
			_emailAddress.SenderAddress=PIn.String(textSender.Text);
			_emailAddress.Pop3ServerIncoming=PIn.String(textSMTPserverIncoming.Text);
			_emailAddress.ServerPortIncoming=PIn.Int(textPortIncoming.Text);
			_emailAddress.UserNum=((Userod)(textUserod.Tag))?.UserNum??0;
			_emailAddress.AuthenticationType=_authenticationType;
			if(_authenticationType==OAuthType.None) {
				_emailAddress.DownloadInbox=false;
				_emailAddress.QueryString="";
			}
			else if(_authenticationType==OAuthType.Google) {
				_emailAddress.DownloadInbox=checkDownloadGmail.Checked;
				_emailAddress.QueryString=textParams.Text;
			}
			else if(_authenticationType==OAuthType.Microsoft) {
				_emailAddress.DownloadInbox=checkDownloadMicrosoft.Checked;
				_emailAddress.QueryString=""; //This value is not used by Microsoft OAuth
			}
			if(isBeforeSignIn && _emailAddress.EmailAddressNum!=0 && !_emailAddressOld.DownloadInbox && _emailAddressOld.AuthenticationType==_authenticationType) {
				_emailAddress.DownloadInbox=false;
			}
			try {
				if(_isNew || _emailAddress.EmailAddressNum==0) {
					EmailAddresses.Insert(_emailAddress);
					_isNew=false;
				}
				else {
					ChangedElsewhereL.Save(this,() => EmailAddresses.Update(_emailAddress,_emailAddressOld,
						x => textPassword.Text!="" ? new List<string> { textPassword.Text } : SetupListsL.AskSecrets(x)),GetTextOfStored);//one typed here already isn't asked for
				}
				SetupListRefusal.CopyColumns(_emailAddress,_emailAddressOld);
			}
			catch(ApiConfirmDeclinedException) {//Cancel, where the password was asked for, or No to replacing what somebody else changed
				SetupListRefusal.CopyColumns(_emailAddressOld,_emailAddress);
				return false;
			}
			catch(ApiException ex) {
				SetupListRefusal.CopyColumns(_emailAddressOld,_emailAddress);
				MessageBox.Show(this,ex.GetMessageAfter(Lan.g(this,"The email address was not saved.")));
				return false;
			}
			IsStored=true;
			if(_authenticationType==OAuthType.None && textPassword.Text!="") {
				try {
					ApiEmail.GetClient().SetPassword(_emailAddress.EmailAddressNum,textPassword.Text);
				}
				catch(ApiException ex) {
					MessageBox.Show(this,ex.GetMessageAfter(Lan.g(this,"The email address was saved, but not its password.")));
					DataValid.SetInvalidAfterRefusal(InvalidType.Email);
					ReadApiAddress();
					return false;
				}
				textPassword.Text="";//Written once; never read back.
			}
			DataValid.SetInvalid(InvalidType.Email);
			ReadApiAddress();
			return true;
		}

	}
}