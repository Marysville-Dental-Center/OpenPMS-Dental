using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using CodeBase.VendorDirect;
using Newtonsoft.Json;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Microsoft365;
using ApiConfirmDeclinedException=OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiEmail=OpenPmsDentalBusiness.Api.Email.ApiEmail;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ApiLog=OpenPmsDentalBusiness.Api.ApiLog;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using EmailApiClient=OpenPmsDentalBusiness.Api.Email.EmailApiClient;
using EmailSendInDoubtException=OpenPmsDentalBusiness.Api.Email.EmailSendInDoubtException;

namespace OpenPmsDental {
	public partial class FormEmailMessageEdit : FormODBase {
		public bool IsNew;
		private bool _didTemplatesChange;
		///<summary>A copy of the message passed into the constructor.</summary>
		private EmailMessage _emailMessage;
		///<summary>If currently replying to a received message, the EmailMessage to which we are replying</summary>
		private EmailMessage _emailMessageReplyingTo;
		private bool _isDeleteAllowed=true;
		public bool DidEmailChange;
		///<summary>List of email messages to be considered for auto complete email address popup. When null will run query.</summary>
		private List<EmailMessage> _listEmailMessages=null;
		private List<EmailTemplate> _listEmailTemplates;
		private bool _isRawHtml;
		///<summary>The body is plain text, not markup. When it becomes HTML it shows as it is (MarkupEdit.ToPlainMarkup): what was typed, the values of a template's fields
		///and the received message that a reply or forward quotes.</summary>
		private bool _isPlainText;
		///<summary>A test answers in place of the message box about the pictures, and in place of the Edit HTML window.</summary>
		public Func<string,MessageBoxButtons,DialogResult> FuncShowMessageOverride;
		public Func<FormEmailEdit,DialogResult> FuncShowEditHtmlOverride;
		///<summary>The text has the autograph already: it is the text of a message that may have been sent.</summary>
		public bool HasAutograph;
		///<summary>Sends the message again as it was sent from this window. Set once it may have been sent (EmailMessage.IsSendInDoubt); the window is closed for changes then.</summary>
		private Action _actionSendAgain;
		///<summary>Direct Messaging was tried with this text, here or in the window that opened this one. An ordinary Send asks first then, as it is not encrypted.</summary>
		private bool _isDirectTried;
		///<summary>A draft that could not be read from the OpenPMS API: to look at only, since nobody could say what somebody else changed meanwhile.</summary>
		private bool _isLookOnly;
		///<summary>The log-off or the close of the program asked for a save, and the draft could not be saved: the window has said why.</summary>
		public bool IsDraftNotSaved { get; private set; }
		private long _clinicNum;
		private Patient _patient;

		///<summary>isDeleteAllowed defines whether the email is able to be deleted when a patient is attached. 
		///emailAddress corresponds to the account in Email Setup that will be used to send the email.
		///Currently, emails that are "Deleted" from the inbox are actually just hidden if they have a patient attached.</summary>
		public FormEmailMessageEdit(EmailMessage emailMessage,EmailAddress emailAddress=null,bool isDeleteAllowed=true
			,EmailMessage emailMessageReplyingTo=null,params List<EmailMessage>[] listEmailMessagesAll)
		{
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			Lan.F(this);
			_isDeleteAllowed=isDeleteAllowed;
			_emailMessage=emailMessage.Copy();
			if(emailAddress==null) {
				_patient=EmailMessages.GetPatient(_emailMessage);
				emailPreview.LoadEmailAddresses(_patient.ClinicNum);
				FromAddressMatchResult formAddressMatchResult=emailPreview.TryGetFromEmailAddress(out emailAddress,_emailMessage.FromAddress);
				switch(formAddressMatchResult) {
					case FromAddressMatchResult.Failed:
						//emailAddress is still null. User will be prompted to make a valid emailAddress selection when trying to send email.
						break;
					case FromAddressMatchResult.Success:
						//emailAddress set succesfully
						break;
					case FromAddressMatchResult.Multi:
						//TryGetFromEmailAddress sets emailAddress to first match, but we don't want to lock this in until Sending the email, where we will 
						//confirm via user prompt. Form can still load with emailAddress set to null.
						emailAddress=null;
						break;
				}
			}
			emailPreview.EmailAddressPreview=emailAddress;
			//Jordan It looks like this array of lists is flattened in the second step. I think doing that in the first step would be more elegant.
			List<List<EmailMessage>> listListsEmailMessagesHistory=listEmailMessagesAll.ToList().FindAll(x => x!=null); //Get every non-null email list (Inbox, Sent, etc)
			if(listListsEmailMessagesHistory.Count>0) {
				_listEmailMessages=listListsEmailMessagesHistory.SelectMany(x => x).Where(x => x!=null).ToList(); //Use SelectMany to get every non-null email message from those lists
			}
			_clinicNum=Clinics.ClinicNum;
			_emailMessageReplyingTo=emailMessageReplyingTo;
		}

		///<summary>Configures and adds the 'Send Email' button and 'Close' button to the UI.</summary>
		private void ConfigureSendButtons() {
			toolBarSend.Buttons.Clear();
			ODToolBarButton odToolBarButton=null;
			ContextMenuStrip contextMenu=null;
			//Init the cancel button it will be part of the ODToolBarButton regardless.
			ToolStripMenuItem menuItemCancel=new ToolStripMenuItem();
			menuItemCancel.Text=Lan.g(this,"Cancel");
			menuItemCancel.Click+=new EventHandler(this.butCancel_Click);
			if(_emailMessage.IsSendInDoubt && !emailPreview.IsComposing) {//it may have been sent
				ToolStripMenuItem menuItemNewMessage=new ToolStripMenuItem();
				menuItemNewMessage.Text=Lan.g(this,"New Message");
				menuItemNewMessage.Click+=(sender,e) => OpenNewMessage();
				contextMenu=new ContextMenuStrip();
				contextMenu.Items.Add(menuItemNewMessage);
				if(_actionSendAgain!=null) {
					ToolStripMenuItem menuItemSendAgain=new ToolStripMenuItem();
					menuItemSendAgain.Text=Lan.g(this,"Send Again");
					menuItemSendAgain.Click+=(sender,e) => _actionSendAgain();
					contextMenu.Items.Add(menuItemSendAgain);
				}
				contextMenu.Items.Add(menuItemCancel);
				odToolBarButton=new ODToolBarButton(menuItemNewMessage.Text,EnumIcons.Email,"",menuItemNewMessage);
				odToolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
				odToolBarButton.ContextMenuStripDropDown=contextMenu;
			}
			//Add send buttons if we are composing
			else if(emailPreview.IsComposing) {
				contextMenu=GetSendMenu();
				contextMenu.Items.Add(menuItemCancel);
				//Setting the Tag to the first option in the list results in first option click event on click.
				ToolStripMenuItem menuItemSendDefault=(ToolStripMenuItem)contextMenu.Items[0];
				odToolBarButton=new ODToolBarButton(menuItemSendDefault.Text,EnumIcons.Email,menuItemSendDefault.Text,menuItemSendDefault);
				odToolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
				odToolBarButton.ContextMenuStripDropDown=contextMenu;
			}
			//Add reply button if this is a received email
			else if(EmailMessages.IsReceived(_emailMessage.SentOrReceived)) {
				ToolStripMenuItem menuItemReply=new ToolStripMenuItem();
				menuItemReply.Text=Lan.g(this,"Reply");
				menuItemReply.Click+=new EventHandler(this.butSend_Click);//Opens new FormEmailMessageEdit window pre-filled with a reply to this email.
				contextMenu=new ContextMenuStrip();
				contextMenu.Items.AddRange(new ToolStripItem[] { menuItemReply,menuItemCancel });
				odToolBarButton=new ODToolBarButton(menuItemReply.Text,EnumIcons.Email,"",menuItemReply);
				odToolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
				odToolBarButton.ContextMenuStripDropDown=contextMenu;
			}
			//Sent emails will only have Cancel
			else {
				odToolBarButton=new ODToolBarButton(menuItemCancel.Text,EnumIcons.None,"",menuItemCancel);
			}
			//ODToolBarButton does not have dimensions until after ToolBarOD's first OnPaint()...
			toolBarSend.Visible=true;
			toolBarSend.Paint+=ToolBarSend_Paint;
			toolBarSend.Buttons.Add(odToolBarButton);
			toolBarSend.Invalidate();
		}

		private void ToolBarSend_Paint(object sender,PaintEventArgs e) {
			//ODToolBarButton does not have dimensions until after ToolBarOD's first OnPaint()...
			int width=toolBarSend.Buttons[0]?.Bounds.Width??0;
			if(width!=0 && width!=toolBarSend.Width) {
				//Resize and relocate toolBarSend so it displays properly in the form.
				LayoutManager.MoveWidth(toolBarSend,width);
				LayoutManager.MoveLocation(toolBarSend,new Point(emailPreview.Location.X+emailPreview.Width-toolBarSend.Width,toolBarSend.Location.Y));
			}
			toolBarSend.Paint-=ToolBarSend_Paint;//Dimensions are set.  No need to keep doing this.
		}

		///<summary>Configures the dropdown/contextmenu for the 'Send Email' button.</summary>
		private ContextMenuStrip GetSendMenu() {
			if(!Enum.TryParse(ClinicPrefs.GetPrefValue(PrefName.EmailDefaultSendPlatform,_clinicNum),out EmailPlatform emailPlatform)
				|| emailPlatform==EmailPlatform.Secure//Open Dental's hosted Secure Email was removed.
				|| (emailPlatform==EmailPlatform.Direct && !IsDirectMessagingEnabled()))
			{
				//If pref is invalid, or set to a platform that is not available, default to Insecure email.
				emailPlatform=EmailPlatform.Unsecure;
			}
			ContextMenuStrip contextMenu=new ContextMenuStrip();
			ToolStripMenuItem menuItemSend=new ToolStripMenuItem();
			menuItemSend.Text=Lan.g(this,"Send");
			menuItemSend.Click+=new EventHandler(this.butSend_Click);
			ToolStripMenuItem menuItemSendDirect=new ToolStripMenuItem();
			menuItemSendDirect.Text=Lan.g(this,"Direct Messaging");//For EHR and very rare
			menuItemSendDirect.Click+=new EventHandler(this.butDirectMessage_Click);
			ToolStripMenuItem getDefaultMenuItem() {
				return emailPlatform switch {
					EmailPlatform.Direct => menuItemSendDirect,
					EmailPlatform.Unsecure => menuItemSend,
					_ => menuItemSend,//If the preference is invalid, just use Insecure as the default.
				};
			}
			List<ToolStripMenuItem> listMenuItems=new List<ToolStripMenuItem>() {
				menuItemSend,//always an option
			};
			if(IsDirectMessagingEnabled()) {
				//Only include Direct Messaging if enabled.
				listMenuItems.Add(menuItemSendDirect);
			}
			//Default first, then SendInsecure
			listMenuItems=listMenuItems.OrderByDescending(x => x==getDefaultMenuItem()).ThenByDescending(x => x==menuItemSend).ToList();
			contextMenu.Items.AddRange(listMenuItems.ToArray());//in this order
			return contextMenu;
		}

		private void toolBarSend_ButtonClick(object sender,ODToolBarButtonClickEventArgs e) {
			if(e.Button.Tag is ToolStripMenuItem menuItemSend) {
				menuItemSend.PerformClick();
			}
		}

		private bool IsDirectMessagingEnabled() {			
			return PrefC.GetBool(PrefName.ShowFeatureEhr);
		}

		private void FormEmailMessageEdit_Load(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup,suppressMessage:true)) {
				butAddTemplate.Enabled=false;
				butDeleteTemplate.Enabled=false;
			}
			if(_emailMessage.PatNum==0) {
				butSave.Enabled=false;
			}
			Cursor=Cursors.WaitCursor;
			bool isFailureTold=!IsNew && !EmailSaveL.TrySave(this,OpenThroughApi);
			if(isFailureTold) {
				_isLookOnly=true;
				butSave.Enabled=false;
				butDelete.Enabled=false;
				toolBarSend.Enabled=false;
			}
			_isRawHtml=_emailMessage.HtmlType==EmailType.RawHtml;
			_isPlainText=_emailMessage.HtmlType==EmailType.Regular;
			//Half filled, Save would store an empty message, or hide it in every list.
			if(!TaskSideWindows.TryRead(this,RefreshAll,isTold:isFailureTold)) {
				Cursor=Cursors.Default;
				_isLookOnly=true;
				butSave.Enabled=false;
				DialogResult=DialogResult.Cancel;
				if(!Modal) {
					OpeningWindow.CloseLater(this);//still loading
				}
				return;
			}
			SetDefaultAutograph();
			ODEvent.Fired+=EmailSaveEvent_Fired;
			Cursor=Cursors.Default;
			Plugins.HookAddCode(this,"FormEmailMessageEdit_Load_end",_emailMessage,emailPreview);
		}

		private void OpenThroughApi() {
			if(ApiRouting.IsRouted(ApiArea.Email)) {
				ApiEmail.Open(_emailMessage);
			}
		}

		///<summary>The window stays open after its own save or send.</summary>
		private void GoOnAfterOwnSave() {
			if(ApiRouting.IsRouted(ApiArea.Email)) {
				ApiEmail.OpenAgain(_emailMessage);
			}
		}

		private void EmailSaveEvent_Fired(ODEventArgs e) {
			if(e.EventType!=ODEventType.EmailSave || _isLookOnly) {
				return;
			}
			//save email
			if(e.Tag is bool isForced && isForced) {
				SaveForced();
				return;
			}
			IsDraftNotSaved=!TrySave(SaveMsg) && emailPreview.IsComposing;
			if(!IsDraftNotSaved) {
				GoOnAfterOwnSave();
			}
		}

		///<summary>TYPED-TEXT: the program logs off or closes by itself, and nobody may be there to read a message: a refusal goes to the log. At a log-off the draft waits for its user's next sign-in on this computer.</summary>
		private void SaveForced() {
			try {
				SaveMsg();
				GoOnAfterOwnSave();
			}
			catch(ApiException ex) {
				ApiLog.Write("EMAIL: an open e-mail was not saved when the program closed its windows: "+ex.ToLogLine());
				if(PatientNoteL.IsLogOffForced && emailPreview.IsComposing) {
					string heading=PatientNoteL.GetHeading(ex,Lan.g(this,"This e-mail was not saved:"),Lan.g(this,"This e-mail may have been saved, or not. Look for it before you write it again."));
					PatientNoteL.Tell((heading+" "+ex.Message).Trim()+"\r\n\r\n"+_emailMessage.ToAddress+"\r\n"+_emailMessage.Subject+"\r\n\r\n"+_emailMessage.BodyText);
				}
			}
		}

		private void RefreshAll() {
			_emailMessage.IsNew=IsNew;
			emailPreview.LoadEmailMessage(_emailMessage,_listEmailMessages,false);
			if(!emailPreview.IsComposing) {
				panelTemplates.Visible=false;
				panelAutographs.Visible=false;
				//When opening an email from FormEmailInbox, the email status will change to read automatically,
				//and changing the text on the cancel button helps convey that to the user.
				butEditText.Visible=false;
				butEditHtml.Visible=false;
			}
			FillTemplates();
			FillAutographs();
			butRefresh.Visible=false;
			//For all email received types, we disable most of the controls and put the form into a mostly read-only state.
			if(EmailMessages.IsReceived(_emailMessage.SentOrReceived)) {
				butRefresh.Visible=true;
				butRawMessage.Visible=true;
			}
			ConfigureSendButtons();
			labelDecrypt.Visible=false;
			butDecrypt.Visible=false;
			if(_emailMessage.SentOrReceived==EmailSentOrReceived.ReceivedEncrypted) {
				labelDecrypt.Visible=true;
				butDecrypt.Visible=true;
				butRefresh.Visible=false;
			}
		}

		#region Templates

		private void FillTemplates() {
			listTemplates.Items.Clear();
			_listEmailTemplates=EmailTemplates.GetDeepCopy();
			for(int i=0;i<_listEmailTemplates.Count;i++) {
				listTemplates.Items.Add(_listEmailTemplates[i].Description);
			}
		}

		private void listTemplates_DoubleClick(object sender, System.EventArgs e) {
			if(listTemplates.SelectedIndex==-1){
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormEmailTemplateEdit formEmailTemplateEdit=new FormEmailTemplateEdit();
			formEmailTemplateEdit.EmailTemplateCur=_listEmailTemplates[listTemplates.SelectedIndex];
			formEmailTemplateEdit.ShowDialog();
			if(formEmailTemplateEdit.DialogResult!=DialogResult.OK){
				return;
			}
			EmailTemplates.RefreshCache();
			_didTemplatesChange=true;
			FillTemplates();
		}

		private void butAddTemplate_Click(object sender, System.EventArgs e) {
			using FormEmailTemplateEdit formEmailTemplateEdit=new FormEmailTemplateEdit();
			formEmailTemplateEdit.IsNew=true;
			formEmailTemplateEdit.EmailTemplateCur=new EmailTemplate();
			formEmailTemplateEdit.ShowDialog();
			if(formEmailTemplateEdit.DialogResult!=DialogResult.OK){
				return;
			}
			EmailTemplates.RefreshCache();
			_didTemplatesChange=true;
			FillTemplates();
		}

		private void butDeleteTemplate_Click(object sender, System.EventArgs e) {
			if(listTemplates.SelectedIndex==-1){
				MessageBox.Show(Lan.g(this,"Please select an item first."));
				return;
			}
			if(MessageBox.Show(Lan.g(this,"Delete e-mail template?"),"",MessageBoxButtons.OKCancel)
				!=DialogResult.OK){
				return;
			}
			if(!EmailSaveL.TrySave(this,() => EmailTemplates.Delete(_listEmailTemplates[listTemplates.SelectedIndex]))) {
				return;
			}
			EmailTemplates.RefreshCache();
			_didTemplatesChange=true;
			FillTemplates();
		}

		private void butInsertTemplate_Click(object sender, System.EventArgs e) {
			if(listTemplates.SelectedIndex==-1){
				MessageBox.Show(Lan.g(this,"Please select an item first."));
				return;
			}
			if(emailPreview.BodyText!="" || emailPreview.Subject!="" || emailPreview.HasAttachments){
				if(MessageBox.Show(Lan.g(this,"Replace existing e-mail text with text from the template?  Existing attachments will not be deleted.")
					,"",MessageBoxButtons.OKCancel)!=DialogResult.OK){
					return;
				}
			}
			List<EmailTemplate> listEmailTemplates=_listEmailTemplates;
			List<EmailAttach> listEmailAttaches=EmailReadsL.GetAttachesOfTemplate(this,listEmailTemplates[listTemplates.SelectedIndex].EmailTemplateNum);
			if(listEmailAttaches==null) {
				return;//said; the message is as it was
			}
			ChangeViewToPlainText();//reset the view to plaintext, to show that body text was replaced.
			listEmailAttaches.ForEach(x => x.EmailTemplateNum=0); //Unattach the emailattachments from the email template.
			EmailTemplate emailTemplateSelected=listEmailTemplates[listTemplates.SelectedIndex];
			if(EmailMessages.IsHtmlEmail(emailTemplateSelected.TemplateType)) {
				bool isRawHtml=emailTemplateSelected.TemplateType==EmailType.RawHtml;
				if(!HasValidInlineAttachments(emailTemplateSelected.BodyText,isRawHtml)) { //Need to check inline images if they are valid
					return;
				}
				//this is an html template. Translate and then set the view to html.
				emailPreview.LoadTemplate(listEmailTemplates[listTemplates.SelectedIndex].Subject,emailTemplateSelected.BodyText,emailTemplateSelected.TemplateType,listEmailAttaches);
				emailPreview.HtmlText=emailPreview.BodyText;
				emailPreview.BodyText=emailPreview.BodyText;
				_isRawHtml=isRawHtml;
				_isPlainText=false;
				ChangeViewToHtml(_isRawHtml);
			}
			else {
				//regular template. 
				emailPreview.LoadTemplate(emailTemplateSelected.Subject,emailTemplateSelected.BodyText,EmailType.Regular,listEmailAttaches);
				_emailMessage.HtmlType=EmailType.Regular;//also when an HTML message was replaced
				_isRawHtml=false;
				_isPlainText=true;
			}
		}

		private void butEditTemplate_Click(object sender,EventArgs e) {
			if(listTemplates.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormEmailTemplateEdit formEmailTemplateEdit=new FormEmailTemplateEdit();
			formEmailTemplateEdit.EmailTemplateCur=_listEmailTemplates[listTemplates.SelectedIndex];
			formEmailTemplateEdit.ShowDialog();
			if(formEmailTemplateEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			EmailTemplates.RefreshCache();
			_didTemplatesChange=true;
			FillTemplates();
		}

		private void listTemplates_MouseMove(object sender,MouseEventArgs e) {
			int idxItem=listTemplates.IndexFromPoint(e.Location);
			if(idxItem==-1) {
				toolTipMessage.Hide(listTemplates);
				return;
			}
			string description=listTemplates.Items[idxItem].ToString();
			if(toolTipMessage.GetToolTip(listTemplates).Contains(description)) {
				return;
			}
			toolTipMessage.SetToolTip(listTemplates,description);
		}

		#endregion Templates

		#region Autographs
		/// <summary>Fills the autographs picklist.</summary>
		private void FillAutographs() {
			listAutographs.Items.Clear();
			listAutographs.Items.AddList(EmailAutographs.GetDeepCopy(),x => x.Description);
		}

		/// <summary>Searches the list of EmailAutographs and returns the first match, otherwise null</summary>
		private EmailAutograph FindDefaultEmailAutograph() {
			if(emailPreview.TryGetFromEmailAddress(out EmailAddress emailAddressOutgoing)==FromAddressMatchResult.Failed) {
				return null;
			}
			return EmailAutographs.GetForOutgoing(listAutographs.Items.GetAll<EmailAutograph>(),emailAddressOutgoing);
		}

		///<summary>Sets the default autograph that shows in the message body. 
		///The default autograph is determined to be the first autograph with an email that matches the email address of the sender.</summary>
		private void SetDefaultAutograph() {
			if(!emailPreview.IsComposing || !IsNew || HasAutograph) {
				return;
			}
			EmailAutograph emailAutograph=FindDefaultEmailAutograph();
			if(emailAutograph==null) {
				return;
			}
			if(EmailAutographs.IsAutographHTML(emailAutograph.AutographText)) {//HTML autographs will be appended automatically on send.
				return;
			}
			if(!emailPreview.IsHtml) {
				InsertAutograph(emailAutograph);
				return;
			}
			EmailMessage emailMessage=new EmailMessage();
			emailMessage.HtmlType=_emailMessage.HtmlType;
			emailMessage.BodyText=emailPreview.BodyText;
			emailMessage.HtmlText=emailPreview.HtmlText;
			BillingEmailHtml.TryInsertAutograph(emailMessage,emailAutograph);
			emailPreview.BodyText=emailMessage.BodyText;
			ChangeViewToHtml(_isRawHtml);
		}
		
		private void InsertAutograph(EmailAutograph emailAutograph) {
			emailPreview.BodyText=EmailMessages.InsertAutograph(emailPreview.BodyText,emailAutograph);
		}

		private void listAutographs_DoubleClick(object sender,EventArgs e) { //edit an autograph
			if(listAutographs.SelectedIndex==-1) {
				return;
			}
			using FormEmailAutographEdit formEmailAutographEdit=new FormEmailAutographEdit(listAutographs.GetSelected<EmailAutograph>());
			formEmailAutographEdit.ShowDialog();
			if(formEmailAutographEdit.DialogResult==DialogResult.OK) {
				DataValid.SetInvalid(InvalidType.Email);
				FillAutographs();
			}
		}

		private void butAddAutograph_Click(object sender,EventArgs e) { //add a new autograph
			EmailAutograph emailAutograph=new EmailAutograph();
			using FormEmailAutographEdit formEmailAutographEdit=new FormEmailAutographEdit(emailAutograph);
			formEmailAutographEdit.IsNew=true;
			formEmailAutographEdit.ShowDialog();
			if(formEmailAutographEdit.DialogResult==DialogResult.OK) {
				DataValid.SetInvalid(InvalidType.Email);
				FillAutographs();
			}
		}

		private void butInsertAutograph_Click(object sender,EventArgs e) {
			if(listAutographs.SelectedIndex==-1) {
				MessageBox.Show(Lan.g(this,"Please select an autograph before inserting."));
				return;
			}
			if(emailPreview.IsHtml || EmailAutographs.IsAutographHTML((listAutographs.GetSelected<EmailAutograph>().AutographText))) {
				if(MsgBox.Show(MsgBoxButtons.YesNo,"Adding an autograph to an email with images or HTML tags must be done from the Edit HTML window."
					+"\r\n\r\nWould you like to open the Edit HTML window?")) 
				{
					OpenEditHtmlWindow();
				}
				return;
			}
			ChangeViewToPlainText();//reset the view to the plain text so the autograph can be appended.
			InsertAutograph(listAutographs.GetSelected<EmailAutograph>());
		}
		
		private void butDeleteAutograph_Click(object sender,EventArgs e) {
			if(listAutographs.SelectedIndex==-1) {
				MessageBox.Show(Lan.g(this,"Please select an item first."));
				return;
			}
			if(MessageBox.Show(Lan.g(this,"Delete autograph?"),"",MessageBoxButtons.OKCancel) != DialogResult.OK) {
				return;
			}
			if(!EmailSaveL.TrySave(this,() => EmailAutographs.Delete(listAutographs.GetSelected<EmailAutograph>().EmailAutographNum))) {
				return;
			}
			DataValid.SetInvalid(InvalidType.Email);
			FillAutographs();
		}

		private void butEditAutograph_Click(object sender,EventArgs e) {
			if(listAutographs.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			using FormEmailAutographEdit formEmailAutographEdit=new FormEmailAutographEdit(listAutographs.GetSelected<EmailAutograph>());
			formEmailAutographEdit.ShowDialog();
			if(formEmailAutographEdit.DialogResult==DialogResult.OK) {
				DataValid.SetInvalid(InvalidType.Email);
				FillAutographs();
			}
		}

		#endregion

		private void butDecrypt_Click(object sender,EventArgs e) {
			int countUntrusted=0;
			if(!EmailSaveL.TrySave(this,() => countUntrusted=EmailMessages.GetReceiverUntrustedCount(_emailMessage.FromAddress))) {
				return;
			}
			if(countUntrusted >= 0) {//Not trusted yet.
				string msgTrust=Lan.g(this,"The sender address must be added to your trusted addresses before you can decrypt the email")
					+". "+Lan.g(this,"Add")+" "+_emailMessage.FromAddress+" "+Lan.g(this,"to trusted addresses")+"?";
				if(MessageBox.Show(msgTrust,"",MessageBoxButtons.OKCancel)==DialogResult.OK) {
					Cursor=Cursors.WaitCursor;
					bool isAnswered=EmailSaveL.TrySave(this,() => {
						EmailMessages.TryAddTrustDirect(_emailMessage.FromAddress);
						countUntrusted=EmailMessages.GetReceiverUntrustedCount(_emailMessage.FromAddress);
					});
					Cursor=Cursors.Default;
					if(!isAnswered) {
						return;
					}
					if(countUntrusted >= 0) {
						MsgBox.Show(this,"Failed to trust sender because a valid certificate could not be located.");
						return;
					}
				}
				else {
					MsgBox.Show(this,"Cannot decrypt message from untrusted sender.");
					return;
				}
			}
			Cursor=Cursors.WaitCursor;
			EmailAddress emailAddress=emailPreview.EmailAddressPreview;
			try {
				_emailMessage=EmailMessages.DecryptReceived(_emailMessage,emailAddress);//OS-EMAIL: decryptEmailMessage. Keeps the read status.
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Decryption failed.")+"\r\n"+ex.Message);
				//Error=InvalidEncryption: means that someone used the wrong certificate when sending the email to this inbox, and we tried to decrypt with a different certificate.
				//Error=NoTrustedRecipients: means the sender is not added to the trust anchors in mmc.
				Cursor=Cursors.Default;
				return;
			}
			RefreshAll();
			DidEmailChange=true;	
			Cursor=Cursors.Default;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew){
				DialogResult=DialogResult.Cancel;
				Close();
				//It will be deleted in the FormClosing() Event.
			}
			else{
				if(_emailMessage.PatNum!=0 && !_isDeleteAllowed) {
					if(MsgBox.Show(this, MsgBoxButtons.YesNo,"Hide this email from the inbox?")) {
						//Forward compatible if we add new HideInFlags.
						EmailMessage emailMessageOld=_emailMessage.Copy();
						_emailMessage.HideIn=(HideInFlags)Enum.GetValues(typeof(HideInFlags)).OfType<HideInFlags>()
							.Where(x => !x.In(HideInFlags.None,HideInFlags.AccountCommLog,HideInFlags.AccountProgNotes,HideInFlags.ChartProgNotes)).ToList()
							.Sum(x=>(int)x); 
						if(!EmailSaveL.TrySave(this,() => EmailMessages.Update(_emailMessage,emailMessageOld))) {
							_emailMessage.HideIn=emailMessageOld.HideIn;
							return;
						}
						DidEmailChange=true;
						DialogResult=DialogResult.OK;
						Close();
					}
				}
				else{
					if(EmailMessages.IsDeletePermissionNeeded(_emailMessage) && !Security.IsAuthorized(EnumPermType.EmailMessageDelete)) {
						return;
					}
					if(MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this email?")){
						if(!EmailSaveL.TrySave(this,() => EmailMessages.Delete(_emailMessage))) {
							return;
						}
						DidEmailChange=true;
						DialogResult=DialogResult.OK;
						Close();
					}
				}
			}
		}

		private void butRawMessage_Click(object sender,EventArgs e) {
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(_emailMessage.RawEmailIn);
			msgBoxCopyPaste.ShowDialog();
		}		

		private void butSave_Click(object sender,EventArgs e) {
			//Of a message that was sent or received, where it is hidden.
			if(!TrySave(SaveMsg)) {
				return;
			}
			DialogResult=DialogResult.OK;
			Close(); //this form can be opened modelessly.
		}

		private void SaveMsg(){
			//allowed to save message with invalid fields, so no validation here.  Only validate when sending.
			if(emailPreview.IsComposing) {
				_emailMessage.BodyText=emailPreview.BodyText;//markup text
				_emailMessage.HtmlText=emailPreview.HtmlText;
				if(emailPreview.IsHtml) {
					_emailMessage.HtmlType=EmailType.Html;
				}
				if(_isRawHtml) {
					_emailMessage.HtmlType=EmailType.RawHtml;
				}
			}
			emailPreview.SaveMsg(_emailMessage);
			if(IsNew) {
				EmailMessages.Insert(_emailMessage);
				IsNew=false;//As soon as the message is saved to the database, it is no longer new because it has a primary key.  Prevents new email from being duplicated if saved multiple times.
			}
			else {
				EmailMessages.Update(_emailMessage);
			}
			DidEmailChange=true;
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			if(string.IsNullOrEmpty(_emailMessage.RawEmailIn)) {
				MsgBox.Show(this,"Email message no longer contains original raw message.");
				Cursor=Cursors.Default;
				return;
			}
			Cursor=Cursors.WaitCursor;
			EmailAddress emailAddressReceived=EmailAddresses.GetFirstOrDefault(x => x.EmailUsername==_emailMessage.RecipientAddress);
			try {
				_emailMessage=EmailMessages.ReprocessReceived(_emailMessage,emailAddressReceived);//OS-EMAIL: reprocessEmailMessage. Keeps the read status.
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Refreshing failed.")+"\r\n"+ex.Message);
				Cursor=Cursors.Default;
				return;
			}
			Cursor=Cursors.Default;
			RefreshAll();
			DidEmailChange=true;
		}

		private void butEditHtml_Click(object sender,EventArgs e) {
			OpenEditHtmlWindow();
		}

		private void OpenEditHtmlWindow() {
			//get the most current version of the "plain" text from the emailPreview text box.
			using FormEmailEdit formEmailEdit=new FormEmailEdit();
			//todo, decide how images will be uploaded and written to the raw email for secure email
			formEmailEdit.MarkupText=GetBodyMarkup();//Copy existing text in case user decided to compose HTML after starting their email.
			formEmailEdit.IsRaw=_isRawHtml;
			DialogResult dialogResult=FuncShowEditHtmlOverride!=null ? FuncShowEditHtmlOverride(formEmailEdit) : formEmailEdit.ShowDialog();
			if(dialogResult!=DialogResult.OK) {
				return;
			}
			emailPreview.BodyText=formEmailEdit.MarkupText;
			_isPlainText=false;
			emailPreview.HtmlText=formEmailEdit.HtmlText;
			_emailMessage.AreImagesDownloaded=formEmailEdit.AreImagesDownloaded;
			_isRawHtml=formEmailEdit.IsRaw;
			ChangeViewToHtml(_isRawHtml);
		}

		private void butEditText_Click(object sender,EventArgs e) {
			string text=emailPreview.IsHtml && !_isRawHtml ? MarkupEdit.TryGetPlainText(emailPreview.BodyText) : null;
			ChangeViewToPlainText();
			if(text!=null) {//no marks were added in the Edit HTML window: the plain text again
				emailPreview.BodyText=text;
				_emailMessage.HtmlType=EmailType.Regular;
				_isPlainText=true;
			}
		}

		///<summary>The body as markup. Plain text shows as it is.</summary>
		private string GetBodyMarkup() {
			return _isPlainText ? MarkupEdit.ToPlainMarkup(emailPreview.BodyText) : emailPreview.BodyText;
		}

		private void ChangeViewToHtml(bool isRaw) {
			emailPreview.RefreshView(isHtml:true,isRaw);
		}

		private void ChangeViewToPlainText() {
			emailPreview.RefreshView(isHtml:false,isRawHtml:false);
		}

		///<summary>Gets the outgoing email account (EmailAddress object) from emailPreview. Prompts user when there are problems matching the textbox 
		///displaying the sending address with an account in Email Setup.
		///Returns null if failed to match, or if matched to multiple and user canceled out of selection window.</summary>
		private EmailAddress GetOutgoingEmailForSending() {
			EmailAddress emailAddress=null;
			FromAddressMatchResult result=emailPreview.TryGetFromEmailAddress(out emailAddress);
			switch(result) {
				case FromAddressMatchResult.Failed:
					MessageBox.Show(Lan.g(this,"No email account found in Email Setup for")+": "+emailPreview.FromAddress);
					break;
				case FromAddressMatchResult.Success:
					//emailAddress set succesfully
					break;
				case FromAddressMatchResult.Multi:
					if(MessageBox.Show(Lan.g(this,"Multiple email accounts matching")+" "+emailPreview.FromAddress+"\r\n"
						+Lan.g(this,"Send using")+":\r\n"
						+Lan.g(this,"Username")+": "+emailAddress.EmailUsername+"\r\n"
						+Lan.g(this,"Sending Address")+": "+emailAddress.GetFrom()+"?","Email Address",MessageBoxButtons.YesNo)
						==DialogResult.No)
					{
						emailAddress=emailPreview.PickEmailAccount();
					}
					else {
						//emailAddress set to first matched emailAddress in email setup (isChooseFirstOnDuplicate).
					}
					break;
			}
			return emailAddress;
		}

		private void butDirectMessage_Click(object sender,EventArgs e) {
			//this will not be available if already sent.
			if(emailPreview.FromAddress=="" || emailPreview.ToAddress=="") {
				MessageBox.Show("Addresses not allowed to be blank.");
				return;
			}
			string hiddenFieldProblem=GetHiddenFieldProblem();
			if(hiddenFieldProblem!="") {
				MessageBox.Show(this,hiddenFieldProblem);
				return;
			}
			EmailAddress emailAddressFrom=GetOutgoingEmailForSending();
			if(emailAddressFrom==null) {
				return;
			}
			if(emailPreview.FromAddress!=emailAddressFrom.EmailUsername) {
				//Without this block, encryption would fail with an obscure error message, because the from address would not match the digital signature of the sender.
				MessageBox.Show(Lan.g(this,"From address must match email address username in email setup.")+"\r\n"+Lan.g(this,"From address must be exactly")+" "+emailAddressFrom.EmailUsername);
				return;
			}
			if(emailAddressFrom.SMTPserver=="") {
				MsgBox.Show(this,"The email address in email setup must have an SMTP server.");
				return;
			}
			if(emailPreview.ToAddress.Contains(",")) {
				MsgBox.Show(this,"Multiple recipient addresses not allowed for direct messaging.");
				return;
			}
			if(!ArePicturesReady()) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			_isDirectTried=true;//from here on, also when the message can't even be saved now
			if(Security.IsAuthorized(EnumPermType.EmailSend,suppressMessage:true)) {//else the send is refused anyway, and the OpenPMS API saves only the text of a draft
				EmailMessages.NoteMeantAsDirect(_emailMessage);
			}
			bool isSaved=TrySave(() => {
				if(EmailMessages.GetReceiverUntrustedCount(emailPreview.ToAddress) >= 0) {//Not trusted yet.
					EmailMessages.TryAddTrustDirect(emailPreview.ToAddress);
				}
				SaveMsg();
			});
			if(!isSaved) {
				return;
			}
			EmailSentOrReceived emailMessageOld=_emailMessage.SentOrReceived;
			_emailMessage.SentOrReceived=EmailSentOrReceived.SentDirect;
			try {
				EmailMessages.SendEmail(_emailMessage,emailAddressFrom,EmailPurpose.Individual,useDirect:true,funcConfirmSendAgain:AskSendAgain);
			}
			catch(Exception ex) when(IsAboutSendInDoubt(ex)) {
				ShowSendInDoubt(ex,() => SendAgain(emailAddressFrom,isSigned:false,useDirect:true));
				return;
			}
			catch(Exception ex) {
				if(_emailMessage.SentOrReceived==EmailSentOrReceived.SentDirect) {
					_emailMessage.SentOrReceived=emailMessageOld;//Not recorded as sent (a refused request); a failed send is recorded SendFailed.
				}
				GoOnAfterOwnSave();
				Cursor=Cursors.Default;
				string errMsg=Lan.g(this,"Failed to send email.")+"\r\n"+Lan.g(this, "Click Details to see the error message from the Email Client.");
				FriendlyException.Show(errMsg, ex);
				return;
			}
			MsgBox.Show(this,"Sent");
			Cursor=Cursors.Default;
			DialogResult=DialogResult.OK;
			Close();//this form can be opened modelessly.
		}

		///<summary>Tells the sender about pictures that are not in the e-mail pictures. False when the message is not sent.</summary>
		private bool ArePicturesReady() {
			if(!emailPreview.IsHtml && EmailMessages.IsHtmlEmail(_emailMessage.HtmlType)) {
				ChangeViewToHtml(_isRawHtml);//An HTML message whose markup was changed with Edit Text: it is sent as it is written now.
			}
			EmailMessage emailMessage=new EmailMessage();
			emailMessage.BodyText=emailPreview.BodyText;
			emailMessage.HtmlText=emailPreview.HtmlText;
			emailMessage.HtmlType=_isRawHtml ? EmailType.RawHtml : emailPreview.IsHtml ? EmailType.Html : _emailMessage.HtmlType;//as SaveMsg sets it
			List<string> listNotFound;
			try {
				EmailPictures.Check(emailMessage);
				listNotFound=EmailPictures.GetNotFound(emailMessage);
			}
			catch(Exception ex) {
				ShowMessage(ex.Message,MessageBoxButtons.OK);
				return false;
			}
			return listNotFound.Count==0 || ShowMessage(Lan.g(this,"Not in the e-mail pictures, so the reader will not see it")+": "
				+string.Join(", ",listNotFound)+"\r\n\r\n"+Lan.g(this,"Send the message anyway?"),MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		private DialogResult ShowMessage(string text,MessageBoxButtons messageBoxButtons,MessageBoxDefaultButton messageBoxDefaultButton=MessageBoxDefaultButton.Button1) {
			return FuncShowMessageOverride!=null ? FuncShowMessageOverride(text,messageBoxButtons)
				: MessageBox.Show(this,text,"",messageBoxButtons,MessageBoxIcon.None,messageBoxDefaultButton);
		}

		#region A message that may have been sent
		///<summary>EmailSaveL.TrySave. The OpenPMS API refuses another text for a message that may have been sent (the program got no answer to an earlier Send), and any for a draft that
		///somebody else changed, sent or deleted since this window opened it: a new message with it is
		///offered then, and the window stays open with what was typed.</summary>
		private bool TrySave(Action actionSave) {
			bool isSendInDoubt=false;
			bool isChangedElsewhere=false;
			bool isSaved=EmailSaveL.TrySave(this,() => {
				try {
					actionSave();
				}
				catch(ApiException ex) when(ex.Code==EmailApiClient.CodeSendInDoubt) {
					isSendInDoubt=true;
				}
				catch(ApiException ex) when(emailPreview.IsComposing && ApiEmail.IsChangedElsewhere(ex)) {
					isChangedElsewhere=true;
				}
			});
			if(isChangedElsewhere) {
				Cursor=Cursors.Default;
				OfferNewMessage(ApiEmail.GetTextOfChange(_emailMessage.EmailMessageNum),MessageBoxDefaultButton.Button2);//so that Enter does not send it twice
				return false;
			}
			if(isSendInDoubt) {
				OfferNewMessage();
				return false;
			}
			return isSaved;
		}

		private static bool IsAboutSendInDoubt(Exception ex) {
			return ex is EmailSendInDoubtException || ex is ApiConfirmDeclinedException || (ex is ApiException apiException && apiException.Code==EmailApiClient.CodeSendInDoubt);
		}

		///<summary>After a Send that may have sent the message: says so, closes the text for changes, and offers a new message and, with a question, to send this one again. A No to that
		///question says nothing more.</summary>
		private void ShowSendInDoubt(Exception ex,Action actionSendAgain) {
			Cursor=Cursors.Default;
			toolBarSend.Enabled=true;
			_emailMessage.SentOrReceived=EmailSentOrReceived.SendFailed;
			if(ex is ApiException apiException && apiException.Code==EmailApiClient.CodeSendInDoubt) {
				OfferNewMessage();
				return;
			}
			_emailMessage.IsSendInDoubt=true;
			_actionSendAgain=actionSendAgain;
			DidEmailChange=true;
			RefreshAll();
			if(ex is EmailSendInDoubtException) {
				ShowMessage(ex.Message,MessageBoxButtons.OK);
			}
		}

		private bool AskSendAgain() {
			Cursor=Cursors.Default;
			return ShowMessage(new EmailSendInDoubtException().Message+"\r\n\r\n"+Lan.g(this,"Send it again now?"),MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		private void SendAgain(EmailAddress emailAddress,bool isSigned,bool useDirect) {
			toolBarSend.Enabled=false;
			Cursor=Cursors.WaitCursor;
			try {
				EmailMessages.SendEmail(_emailMessage,emailAddress,EmailPurpose.Individual,isSigned:isSigned,useDirect:useDirect,funcConfirmSendAgain:AskSendAgain);
			}
			catch(ApiConfirmDeclinedException) {
				return;
			}
			catch(EmailSendInDoubtException ex) {
				Cursor=Cursors.Default;
				ShowMessage(ex.Message,MessageBoxButtons.OK);
				return;
			}
			catch(Exception ex) {
				Cursor=Cursors.Default;
				FriendlyException.Show(Lan.g(this,"Failed to send email.")+"\r\n"+Lan.g(this,"Click Details to see the error message from the Email Client."),ex);
				return;
			}
			finally {
				Cursor=Cursors.Default;
				toolBarSend.Enabled=true;
			}
			DidEmailChange=true;
			MsgBox.Show(this,"Sent");
			DialogResult=DialogResult.OK;
			Close();//this form can be opened modelessly.
		}

		private void OfferNewMessage() {
			OfferNewMessage(Lan.g(this,"This message may have been sent, to some or all of its recipients, so it can't be changed any more."));
		}

		private void OfferNewMessage(string reason,MessageBoxDefaultButton messageBoxDefaultButton=MessageBoxDefaultButton.Button1) {
			if(ShowMessage(reason+"\r\n\r\n"
				+Lan.g(this,"Open a new message with your changes?"),MessageBoxButtons.YesNo,messageBoxDefaultButton)==DialogResult.Yes)
			{
				OpenNewMessage();
			}
		}

		///<summary>With the text, the addresses and the files of this one. This window closes once the new message is sent or saved.</summary>
		private void OpenNewMessage() {
			EmailMessage emailMessageNew=EmailMessages.CreateFromSendInDoubt(_emailMessage);
			if(IsMeantAsDirect) {
				EmailMessages.NoteMeantAsDirect(emailMessageNew);
			}
			using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessageNew,emailPreview.EmailAddressPreview);
			formEmailMessageEdit.IsNew=true;
			formEmailMessageEdit.HasAutograph=true;
			formEmailMessageEdit._isDirectTried=IsMeantAsDirect;
			formEmailMessageEdit.ShowDialog();
			if(formEmailMessageEdit.DialogResult==DialogResult.OK) {
				DidEmailChange=true;
				DialogResult=DialogResult.OK;
				Close();//this form can be opened modelessly.
			}
		}
		#endregion A message that may have been sent

		///<summary>Returns true if all of the inline images exist. Returns false otherwise. If the body text isRawHtml then will just return true and not check.</summary>
		private bool HasValidInlineAttachments(string bodyText,bool isRawHtml) {
			if(isRawHtml) {
				return true;//Ignore checking inline images
			}
			string imageOpeningTag="[[img:";
			string imageClosingTag="]]";
			string bodyTextRemaining=bodyText;
			while(bodyTextRemaining.Contains(imageOpeningTag)) {
				int index=bodyTextRemaining.IndexOf(imageOpeningTag);
				if(index==-1) {
					break;//No more inline images
				}
				if(!bodyTextRemaining.Contains(imageClosingTag)) {
					MessageBox.Show(Lan.g(this,"One or more image tags do not close within this template."));
					return false;
				}
				index+=imageOpeningTag.Length;
				bodyTextRemaining=bodyTextRemaining.Substring(index,bodyTextRemaining.Length-index);
				string imgName=bodyTextRemaining.Substring(0,bodyTextRemaining.IndexOf(imageClosingTag));
				bool isThere;
				try {
					isThere=MarkupPictures.IsThere(imgName,out _);
				}
				catch(Exception ex) {
					MessageBox.Show(Lan.g(this,ex.Message));
					return false;
				}
				if(!isThere) {
					MessageBox.Show(Lan.g(this,$"{imgName} could not be found."));
					return false;
				}
			}
			return true;
		}

		///<summary>Of a template that names a field which this user may not see: it is still written as [SSN] or [Birthdate], and the patient would get it so. "" when there is none.</summary>
		private string GetHiddenFieldProblem() {
			return Patients.GetHiddenFieldProblem(emailPreview.Subject+"\r\n"+emailPreview.BodyText);
		}

		///<summary>Checks to make sure there's a value in the From and To address text boxes. If isSecureEmail is true, will also check if there's a value in the Subject line</summary>
		private bool ValidateFieldsForSend(bool isSecureEmail=false) {
			StringBuilder error=new StringBuilder();
			if(emailPreview.FromAddress=="") {
				error.AppendLine(Lan.g(this,"Sender address is required."));
			}
			if(emailPreview.ToAddress=="" && emailPreview.CcAddress=="" && emailPreview.BccAddress=="") {
				error.AppendLine(Lan.g(this,"At least one recipient is required."));
			}
			if(isSecureEmail && string.IsNullOrWhiteSpace(emailPreview.Subject)) {
				error.AppendLine(Lan.g(this,"Subject line is required."));
			}
			string hiddenFieldProblem=GetHiddenFieldProblem();
			if(hiddenFieldProblem!="") {
				error.AppendLine(hiddenFieldProblem);
			}
			string errorMsg=error.ToString();
			if(!string.IsNullOrWhiteSpace(errorMsg)) {
				MessageBox.Show(this,Lan.g(this,"The following error(s) need to be addressed before you can send your email")+$":\n{errorMsg}");
				return false;
			}
			return true;
		}

		private bool IsMeantAsDirect => _isDirectTried || EmailMessages.IsFailedDirect(_emailMessage);

		///<summary>False when the message was meant to go encrypted and is not to go any other way.</summary>
		private bool IsUnencryptedAllowed() {
			if(!IsMeantAsDirect) {
				return true;
			}
			string text=Lan.g(this,"This message was to go as a Direct message, which is encrypted, and that failed. Send would send it as ordinary e-mail, which is not encrypted.");
			if(IsDirectMessagingEnabled()) {
				text+=" "+Lan.g(this,"To send it encrypted, use Direct Messaging.");
			}
			return ShowMessage(text+"\r\n\r\n"+Lan.g(this,"Send it unencrypted?"),MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>Becomes the reply button if the email was received.</summary>
		private void butSend_Click(object sender, System.EventArgs e) {
			toolBarSend.Enabled=false;
			if(EmailMessages.IsReceived(_emailMessage.SentOrReceived)) {
				if(!Security.IsAuthorized(EnumPermType.EmailSend)) {
					toolBarSend.Enabled=true;
					return;
				}
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(EmailMessages.CreateReply(_emailMessage,emailPreview.EmailAddressPreview)
					,emailPreview.EmailAddressPreview,isDeleteAllowed:true,emailMessageReplyingTo:_emailMessage);
				formEmailMessageEdit.IsNew=true;
				formEmailMessageEdit.ShowDialog();
				if(formEmailMessageEdit.DialogResult==DialogResult.OK) {
					DidEmailChange=true;
					if(!TrySave(SaveMsg)) {//the reply is sent; what was not saved is only this message
						toolBarSend.Enabled=true;
						return;
					}
					DialogResult=DialogResult.OK;
					Close();//this form can be opened modelessly.
				}
				toolBarSend.Enabled=true;
				return;
			}
			//this will not be available if already sent.
			if(!ValidateFieldsForSend()) {
				toolBarSend.Enabled=true;
				return;
			}
			if(EhrCCD.HasCcdEmailAttachment(_emailMessage)) {
				MsgBox.Show(this,"The email has a summary of care attachment which may contain sensitive patient data.  Use the Direct Message button instead.");
				toolBarSend.Enabled=true;
				return;
			}
			if(!IsUnencryptedAllowed()) {
				toolBarSend.Enabled=true;
				return;
			}
			EmailAddress emailAddress=GetOutgoingEmailForSending();
			if(emailAddress==null) {
				toolBarSend.Enabled=true;
				return;
			}
			if(emailAddress.SMTPserver==""){
				MsgBox.Show(this,"The email address in email setup must have an SMTP server.");
				toolBarSend.Enabled=true;
				return;
			}
			//OS-EMAIL: the OpenPMS API holds the address's password or Gmail and Microsoft 365 sign-in and sends; a send it cannot make for want of a
			//usable one (409 address_not_ready) is answered below with the address's sign-in.
			//If default autograph is HTML send the whole email as HTML.
			EmailAutograph emailAutograph=FindDefaultEmailAutograph();
			if(emailAutograph!=null && EmailAutographs.IsAutographHTML(emailAutograph.AutographText) && _emailMessage.HtmlType==EmailType.Regular) {
				bool hasValidHTML=false;
				try {
					string markupText=GetBodyMarkup()+"\r\n\r\n"+emailAutograph.AutographText;
					emailPreview.HtmlText=MarkupEdit.TranslateToXhtml(markupText);
					hasValidHTML=true;
				}
				catch(Exception ex) {
					ex.DoNothing();
					if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"There was a problem automatically appending the HTML autograph. Continue without an autograph?")) {
						toolBarSend.Enabled=true;
						return;//User wants to manually fix the HTML autograph and try again.
					}
				}
				if(hasValidHTML) {
					emailPreview.BodyText=GetBodyMarkup();
					_isPlainText=false;
					InsertAutograph(emailAutograph);
					ChangeViewToHtml(isRaw:false);//can't be raw HTML since EmailType is regular above
					_emailMessage.HtmlType=EmailType.Html;//The autograph is in it, also when the message is not sent now.
				}
			}
			if(!ArePicturesReady()) {
				toolBarSend.Enabled=true;
				return;
			}
			Cursor=Cursors.WaitCursor;
			if(!TrySave(SaveMsg)) {
				toolBarSend.Enabled=true;
				return;
			}
			bool isSigned=emailPreview.IsSigned;
			EmailSentOrReceived emailSentOrReceivedOld=_emailMessage.SentOrReceived;
			_emailMessage.SentOrReceived=EmailSentOrReceived.Sent;
			try{
				//By this point, we are confident we have selected the correct EmailAddress object. Signed with the address's own certificate, which
				//the OpenPMS API keeps (Sign).
				EmailMessages.SendEmail(_emailMessage,emailAddress,EmailPurpose.Individual,isSigned:isSigned,funcConfirmSendAgain:AskSendAgain);
			}
			catch(Exception ex) when(IsAboutSendInDoubt(ex)) {
				ShowSendInDoubt(ex,() => SendAgain(emailAddress,isSigned,useDirect:false));
				return;
			}
			catch(OpenPmsDentalBusiness.Api.Email.EmailSendRefusedException ex) when(ex.IsAddressNotReady) {
				//The mailbox has to sign in again (revoked, expired, password reset) or its password be typed again. Nothing was sent or recorded, so
				//sending again afterwards can't duplicate it.
				Cursor=Cursors.Default;
				_emailMessage.SentOrReceived=emailSentOrReceivedOld;
				GoOnAfterOwnSave();
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,ex.Message+"\r\n\r\n"+Lan.g(this,"Open the address's setup to sign in or type the password now?"))
					&& OpenAddressSetup(emailAddress))
				{
					MsgBox.Show(this,"Click Send to send the message.");
				}
				toolBarSend.Enabled=true;
				return;
			}
			catch(Exception ex){
				Cursor=Cursors.Default;
				if(_emailMessage.SentOrReceived==EmailSentOrReceived.Sent) {
					_emailMessage.SentOrReceived=emailSentOrReceivedOld;//Not recorded as sent (a refused request); a failed send is recorded SendFailed.
				}
				GoOnAfterOwnSave();
				string errMsg=Lan.g(this,"Failed to send email.")+"\r\n"+Lan.g(this, "Click Details to see the error message from the Email Client.");
				FriendlyException.Show(errMsg, ex);
				toolBarSend.Enabled=true;
				return;
			}
			Cursor=Cursors.Default;
			MsgBox.Show(this,"Sent");
			//MessageCur.MsgDateTime=DateTime.Now;
			DialogResult=DialogResult.OK;
			Close();//this form can be opened modelessly.
		}

		///<summary>OS-EMAIL: opens Edit Email Address for the sending address, where its password is typed or its Gmail or Microsoft 365 sign-in made
		///again at the OpenPMS API (the API keeps them). Returns true if the window was saved.</summary>
		private bool OpenAddressSetup(EmailAddress emailAddress) {
			if(emailAddress.UserNum!=Security.CurUser.UserNum && !Security.IsAuthorized(EnumPermType.Setup)) {//A user's own address, or Setup.
				return false;
			}
			EmailAddress emailAddressDb=EmailAddresses.GetOneFromDb(emailAddress.EmailAddressNum)??emailAddress;
			using FormEmailAddressEdit formEmailAddressEdit=new FormEmailAddressEdit(emailAddressDb);
			formEmailAddressEdit.ShowDialog();
			return formEmailAddressEdit.DialogResult==DialogResult.OK;
		}

		private void butCancel_Click(object sender, System.EventArgs e) {
			DialogResult=DialogResult.Cancel;
			Close();
		}

		private void FormEmailMessageEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(_didTemplatesChange){
				DataValid.SetInvalid(InvalidType.Email);
			}
			ODEvent.Fired-=EmailSaveEvent_Fired;
			if(DidEmailChange){
				Signalods.SetInvalid(InvalidType.EmailMessages);
				return;
			}
			if(IsNew){
				EmailMessages.Delete(_emailMessage);
			}
		}
	}
}