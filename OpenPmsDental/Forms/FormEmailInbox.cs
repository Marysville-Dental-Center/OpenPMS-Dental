using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Microsoft365;
using CodeBase;
using System.Linq;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class FormEmailInbox:FormODBase {
		///<summary>The pictures of the small button list by index (UI-9b-3, docs/port-notes/UI-9b.md, section 4): Compose, Refresh, Reply, Search, Reply All,
		///Forward, as icons in today's order. The six buttons take their icon as a 16 px Image in the designer (the button draws it at the window's
		///scale), as the other 16 px button pictures (UI-9a); the order is recorded here for plug-ins and a later list.</summary>
		public static readonly EnumIcons[] ArrayIconsImageListButtons=new EnumIcons[] {
			EnumIcons.Edit,EnumIcons.Sync,EnumIcons.Reply,EnumIcons.Search,EnumIcons.ReplyAll,EnumIcons.Forward
		};
		///<summary>The pictures of the mailboxes list by index (UI-9b-3): the Inbox and the Sent Messages mailbox, as icons, 32 px in the old list. No
		///code showed this list; it stays at its indexes (never cut an unused feature) for a later list or a plug-in. Build it with
		///IconLibrary.GetImageList(ArrayIconsImageListMailboxes,LayoutManager.Scale(32)).</summary>
		public static readonly EnumIcons[] ArrayIconsImageListMailboxes=new EnumIcons[] { EnumIcons.Inbox,EnumIcons.Send };
		///<summary>Do not access directly.  Instead use AddressInbox.</summary>
		private EmailAddress _emailAddress=null;
		///<summary>OS-EMAIL: the inbox refreshes when the OpenPMS API records received mail (its own checks at the Inbox Receive Interval, or a
		///download this window asked for that outlasted its wait). Null when the sign-in's event stream does not run.</summary>
		private OpenPmsDentalBusiness.Api.ApiEventSubscription _apiEventSubscriptionReceived;
		private bool _hasBeenScaledForZoom=false;
		///<summary>Should always match the combobox 1:1.</summary>
		///<summary>Unfiltered list of emails showing in the Inbox.</summary>
		private List<EmailMessage> _listEmailMessagesInbox;
		///<summary>Unfiltered list of emails showing in the Sent Messages box.</summary>
		private List<EmailMessage> _listEmailMessagesSent;
		///<summary>Gets refreshed as needed.</summary>
		private List<Patient> _listPatients=new List<Patient>();
		///<summary>Indicates whether or not the Sent Messages box needs to be refreshed.</summary>
		private bool _isRefreshSent=true;
		///<summary>Indicates whether or not the Inbox needs to be refreshed.</summary>
		private bool _isRefreshInbox=true;
		///<summary>The patnum of the patient chosen by the user by clicking the Patient Pick button when searching.</summary>
		private long _patNum;
		///<summary>True when the user is search mode.</summary>
		private bool _isSearching=false;
		///<summary>When _isSearching is true, the following list is used instead if _listInboxEmails.
		///At the point that _isSearching is true, it should always be filled.</summary>
		private List<EmailMessage> _listEmailMessagesInboxSearched;
		///<summary>When _isSearching is true, the following list is used instead of _listSentEmails. 
		///At the point that _isSearching is true, it should always be filled.</summary>
		private List<EmailMessage> _listEmailMessagesSentSearched;
		///<summary>True when the form has been closed.</summary>
		private bool _hasClosed;
		///<summary>List of all HideInFlags, except None.</summary>
		private List<HideInFlags> _listHideInFlags;
		///<summary>Used to set the inbox that will be shown once the form is loaded.
		///String matches the _listEmailAddresses.EmailUsername property</summary>
		private string _emailUsername="";
		///<summary>Gmail and Microsoft 365 addresses whose download failed while this window is open, so the failure is shown once.</summary>
		private HashSet<long> _hashSetEmailAddressNumsWarned=new HashSet<long>();

		/// <summary>Attempts to set the selected inbox based on email username.  Used to show a specific inbox when opening the form.</summary>
		public FormEmailInbox(string emailUsername) : this() {
			_emailUsername=emailUsername;
		}

		public FormEmailInbox() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormEmailInbox_Resize(object sender,EventArgs e) {
			if(_hasClosed) {
				return;
			}
			if(!comboEmailAddress.Items.GetAll<EmailAddress>().IsNullOrEmpty()) {//Since Resize() is called once before Load(), we must ensure FillComboEmail() has been called at least once.
				FillInboxOrSent();
			}
			if(!_hasBeenScaledForZoom) {
				if(WindowState==FormWindowState.Normal) {
					//Manually scale the hieight and width since we launch this form in maximized mode, the form's Restore.bounds property will not automatically scale to account for any potential zoom setting.
					Height=LayoutManager.Scale(735);//Maximum allowed height
					Width=LayoutManager.Scale(1246);//Maximum allowed width
					_hasBeenScaledForZoom=true;
				}
			}
		}

		private void FormEmailInbox_Load(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			//default dates to the last month
			textDateFrom.Text=DateTime.Now.AddDays(-31).ToShortDateString();
			textDateTo.Text=DateTime.Now.ToShortDateString();
			LayoutMenu();
			InitEmailHideInFlags();
			FillComboEmail();
			SetButtonsEnabled();
			if(comboEmailAddress.Items is null || comboEmailAddress.Items.Count==0) {
				MsgBox.Show(this,"No email addresses available for current user.  Edit email address info in the File menu or Setup menu.");
				this.Close();
				return;
			}
			//If a email username is passed in, we will try to set the form to that inbox.
			if(!string.IsNullOrWhiteSpace(_emailUsername)) {
				comboEmailAddress.SelectedItem=_emailUsername;
			}
			listManualMessageSource.Items.Clear();
			listManualMessageSource.Items.AddList(EmailMessage.GetMsgTypesForEmailClient(),x => Lan.g("enum"+typeof(EmailMessageSource).Name,x.GetDescription()));
			listManualMessageSource.SetAll(true);
			listAutomatedMessageSource.Items.Clear();
			listAutomatedMessageSource.Items.AddList(EmailMessage.GetMsgTypesForEmailClient(isAutomated:true),x => Lan.g("enum"+typeof(EmailMessageSource).Name,x.GetDescription()));
			groupSentMessageSource.Enabled=GetActiveMailbox()==MailboxType.Sent;
			if(OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn()) {
				Reads_TakeSearch();
			}
			Application.DoEvents();//Show the form contents before loading email into the grid.
			try {
				GetMessages();//If no new messages, then the user will know based on what shows in the inbox grid.
				FillGridSent();
			}
			catch (ODException ex) {
				if(ex.ErrorCodeAsEnum == ODException.ErrorCodes.FormClosed) {
					return;
				}
				throw ex;
			}
			StartEvents();
			Cursor=Cursors.Default;
		}

		///<summary>OS-EMAIL: subscribes to emailmessage.received while the window is open, when the sign-in's event stream runs; the Refresh button
		///stays either way.</summary>
		private void StartEvents() {
			OpenPmsDentalBusiness.Api.ApiEventStream apiEventStream=OpenPmsDentalBusiness.Api.ApiConnection.GetEvents();
			if(apiEventStream==null || OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn()) {//READS-TASKS B7: the box follows the events itself
				return;
			}
			_apiEventSubscriptionReceived=apiEventStream.Subscribe(OpenPmsDentalBusiness.Api.Email.EmailApiClient.EventReceived,x => RefreshForEvent(),
				() => RefreshForEvent(),x => BeginInvoke(x));
			FormClosed+=(sender,e) => {
				_apiEventSubscriptionReceived?.Dispose();
				_apiEventSubscriptionReceived=null;
			};
		}

		///<summary>On the UI thread: the inbox read again from the database, the selection kept.</summary>
		private void RefreshForEvent() {
			if(IsDisposed || GetSelectedAddress()==null) {
				return;
			}
			_isRefreshInbox=true;
			FillGridInbox();
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Setup",menuItemSetup_Click));
			menuMain.EndUpdate();
		}

		///<summary>This function is called on load and also when signals are received indicating a refresh is needed for email addresses.</summary>
		private void FillComboEmail() {
			//Emails to show:
			//Me
			//Default Practice
			//All email addresses for my clinics
			//All other email addresses not tied to a user or clinic
			long emailAddressNumPreviouslySelected=-1;
			if(GetSelectedAddress()!=null) {
				emailAddressNumPreviouslySelected=GetSelectedAddress().EmailAddressNum;
			}
			long curUserNum=Security.CurUser.UserNum;
			long defaultEmailAddressNum=PrefC.GetLong(PrefName.EmailDefaultAddressNum);
			//Get all addresses that are tied to either the current user or no user at all
			List<long> listEmailAddressNumsForUserClinics=new List<long>();
			List<long> listEmailAddressNumsAllClinics=new List<long>();
			if(PrefC.HasClinicsEnabled) {
				listEmailAddressNumsForUserClinics=Clinics.GetForUserod(Security.CurUser).Select(x=>x.EmailAddressNum).ToList();
				listEmailAddressNumsAllClinics=Clinics.GetDeepCopy().Select(x => x.EmailAddressNum).ToList();
			}
			List<EmailAddress> listEmailAddresses=EmailAddresses.GetDeepCopy().Where(x=>
				(x.UserNum==curUserNum || //associated with current user  
				x.EmailAddressNum==defaultEmailAddressNum || //or is the practice default
				(x.UserNum==0 && listEmailAddressNumsForUserClinics.Contains(x.EmailAddressNum)) ||//or has no user and is associated with any clinics this user has access to
				(x.UserNum==0 && !listEmailAddressNumsAllClinics.Contains(x.EmailAddressNum))) //or has no user and is not associated to any clinic
			)
				.OrderByDescending(x=>x.UserNum==curUserNum) //place user email first
				.ThenByDescending(x=>x.EmailAddressNum==defaultEmailAddressNum)//then practice default
				.ToList();
			comboEmailAddress.Items.Clear();//Clear out email addresses currently in combobox as to not duplicate them
			comboEmailAddress.Items.AddList(listEmailAddresses,x=>EmailAddresses.GetDisplayStringForComboBox(x,curUserNum,defaultEmailAddressNum));
			bool isPreviousAddressAvailable=listEmailAddresses.Any(x => x.EmailAddressNum==emailAddressNumPreviouslySelected);//Checks if previously selected email address still available in comboBox
			if(emailAddressNumPreviouslySelected<0 || !isPreviousAddressAvailable) {
				comboEmailAddress.SelectedIndex=0;//select the first one, will happen on load
			}
			else {
				comboEmailAddress.SetSelectedKey<EmailAddress>(emailAddressNumPreviouslySelected,x=>x.EmailAddressNum);
			}
		}

		private void menuItemSetup_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormEmailAddresses formEmailAddresses=new FormEmailAddresses();
			formEmailAddresses.ShowDialog();
			FillComboEmail();
		}

		///<summary>The currently showing mailbox.</summary>
		private MailboxType GetActiveMailbox() {
			switch(tabControl.SelectedIndex) {
				case 0:
					return MailboxType.Inbox;
				case 1:
					return MailboxType.Sent;
				default:
					throw new Exception("Unknown Mailbox");
			}
		}

		///<summary>The currently showing grid. Based off ActiveMailbox above.</summary>
		private GridOD GetActiveGrid() {
			switch(GetActiveMailbox()) {
				case MailboxType.Inbox:
					return gridInbox;
				case MailboxType.Sent:
					return gridSent;
				default:
					throw new Exception("Unknown Mailbox");
			}
		}

		///<summary>The currently selected email address.</summary>
		private EmailAddress GetSelectedAddress() {
			if(comboEmailAddress.GetSelected<EmailAddress>() is null) {
				_emailAddress=null;
			}
			else {
				_emailAddress=comboEmailAddress.GetSelected<EmailAddress>();
			}
			return _emailAddress;
		}

		///<summary>Gets messages from the db and fills the grid. Also, resends previously failed acknowledgements when the current email address is set up to receive email.S</summary>
		private void GetMessages() {
			//Addresses that receive mail (Gmail and Microsoft 365 ones that download it, and POP3 ones) are checked here, on open and on Refresh,
			//because nothing in this program polls them in the background. This runs before the POP3 check below.
			if(OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn()) {
				FillGridInbox();
				Reads_FetchNewMail(GetSelectedAddress());
				return;//READS-TASKS B7
			}
			ReceiveNewMail(GetSelectedAddress());
			_isRefreshInbox=true;
			FillGridInbox();
			if(GetSelectedAddress().EmailUsername=="" || GetSelectedAddress().Pop3ServerIncoming=="") {//Email address not setup.
				return;
			}
			Text="Email Client for "+GetSelectedAddress().EmailUsername+" - Resending any acknowledgments which previously failed...";
			EmailMessages.SendOldestUnsentAck(GetSelectedAddress());
			Text="Email Client for "+GetSelectedAddress().EmailUsername;
		}

		///<summary>True for a Gmail or Microsoft 365 address with Download incoming emails ticked, while its program link is enabled. Those are
		///downloaded by this window (ReceiveNewMail) rather than by a background service.</summary>
		private bool IsOAuthDownloadAddress(EmailAddress emailAddress) {
			if(emailAddress==null || !emailAddress.DownloadInbox || string.IsNullOrWhiteSpace(emailAddress.EmailUsername)) {
				return false;
			}
			if(emailAddress.AuthenticationType==OAuthType.Google) {
				return GoogleOAuthSettings.IsEnabled;
			}
			if(emailAddress.AuthenticationType==OAuthType.Microsoft) {
				return Microsoft365Program.IsEnabled();
			}
			return false;
		}

		///<summary>Downloads new mail for a Gmail or Microsoft 365 address that downloads mail, or for a POP3 address, on a background thread, under
		///a progress window with Cancel. Does nothing for other addresses. A failure (for example, the address has to be authorized again, or the
		///POP3 server refused the password) is shown once per address while this window is open, not on every refresh.</summary>
		private void ReceiveNewMail(EmailAddress emailAddress) {
			if(!IsOAuthDownloadAddress(emailAddress) && !EmailAddresses.IsPop3DownloadAddress(emailAddress)) {
				return;
			}
			Exception exception=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Receiving new email for")+" "+emailAddress.EmailUsername+"...";
			progressWin.ActionMain=() => {
				try {
					EmailMessages.ReceiveFromInbox(emailAddress);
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
				return;
			}
			TellDownloadFailed(emailAddress,exception);
		}

		///<summary>exception null: it worked, and a later failure is told again.</summary>
		private void TellDownloadFailed(EmailAddress emailAddress,Exception exception) {
			if(exception==null) {
				_hashSetEmailAddressNumsWarned.Remove(emailAddress.EmailAddressNum);
				return;
			}
			if(_hashSetEmailAddressNumsWarned.Contains(emailAddress.EmailAddressNum)) {
				return;
			}
			_hashSetEmailAddressNumsWarned.Add(emailAddress.EmailAddressNum);
			string message=(exception is ODException) ? exception.Message : Lan.g(this,"The email download failed.")+" "+exception.Message;
			MessageBox.Show(this,Lan.g(this,"New email could not be downloaded for")+" "+emailAddress.EmailUsername+".\r\n\r\n"+message);
		}

		///<summary>Gets new emails and also shows older emails from the database.</summary>
		private void FillGridInbox() {
			//Remember current email selections and sorting column.
			List<long> listEmailMessageNumsSelected=new List<long>();
			for(int i=0;i<gridInbox.SelectedIndices.Length;i++) {
				EmailMessage emailMessage=(EmailMessage)gridInbox.ListGridRows[gridInbox.SelectedIndices[i]].Tag;
				listEmailMessageNumsSelected.Add(emailMessage.EmailMessageNum);
			}
			int sortByColIdx=gridInbox.GetSortedByColumnIdx();
			bool isSortAsc=gridInbox.IsSortedAscending();
			if(sortByColIdx==-1) {
				//Default to sorting by Date Received descending.
				sortByColIdx=2;
				isSortAsc=false;
			}
			bool isApiRead=OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn();//READS-TASKS B7
			if(isApiRead) {
				Reads_Ask(isSent:false);
			}
			else if(_listEmailMessagesInbox==null || _isRefreshInbox) {
				RefreshInboxEmailList();
			}
			gridInbox.BeginUpdate();
			gridInbox.ListGridRows.Clear();
			gridInbox.Columns.Clear();
			int widthColDateReceived=140;
			int widthColMessageType=120;
			int widthColFrom=200;
			int widthColSig=40;
			int widthColPatient=140;
			gridInbox.Columns.Add(new UI.GridColumn(Lan.g(this,"From"),widthColFrom,HorizontalAlignment.Left));//0
			gridInbox.Columns[gridInbox.Columns.Count-1].SortingStrategy=UI.GridSortingStrategy.StringCompare;
			//Make the grid column dynamic so that it always adjusts the width correctly when using the Zoom feature.
			gridInbox.Columns.Add(new UI.GridColumn(Lan.g(this,"Subject"),50,HorizontalAlignment.Left){IsWidthDynamic=true});//1
			gridInbox.Columns[gridInbox.Columns.Count-1].SortingStrategy=UI.GridSortingStrategy.StringCompare;
			gridInbox.Columns.Add(new UI.GridColumn(Lan.g(this,"Date Received"),widthColDateReceived,HorizontalAlignment.Left));//2
			gridInbox.Columns[gridInbox.Columns.Count-1].SortingStrategy=UI.GridSortingStrategy.DateParse;
			gridInbox.Columns.Add(new UI.GridColumn(Lan.g(this,"MessageType"),widthColMessageType,HorizontalAlignment.Left));//3
			gridInbox.Columns[gridInbox.Columns.Count-1].SortingStrategy=UI.GridSortingStrategy.StringCompare;
			gridInbox.Columns.Add(new UI.GridColumn(Lan.g(this,"Sig"),widthColSig,HorizontalAlignment.Center));//4
			gridInbox.Columns[gridInbox.Columns.Count-1].SortingStrategy=UI.GridSortingStrategy.StringCompare;
			gridInbox.Columns.Add(new UI.GridColumn(Lan.g(this,"Patient"),widthColPatient,HorizontalAlignment.Left));//5
			gridInbox.Columns[gridInbox.Columns.Count-1].SortingStrategy=UI.GridSortingStrategy.StringCompare;
			string emailUsernameSelected=GetSelectedAddress().EmailUsername;
			//if searching, use the search list. Should already be filled.
			List<EmailMessage> listEmailMessagesFiltered=isApiRead ? _listEmailMessagesInbox : (_isSearching ? _listEmailMessagesInboxSearched : _listEmailMessagesInbox)
				.FindAll(x => EmailMessages.IsRecipientMailbox(x.RecipientAddress,emailUsernameSelected));
			//Refresh the local list of patient names with all of the patients in the filtered email list.
			if(!isApiRead && !listEmailMessagesFiltered.IsNullOrEmpty()) {
				List<long> listPatNums=listEmailMessagesFiltered.Select(x => x.PatNum).ToList();
				listPatNums.AddRange(listEmailMessagesFiltered.Select(x => x.PatNumSubj).ToList());
				RefreshPatientsList(listPatNums.Distinct().ToList());
			}
			bool canTellTrust=true;
			for(int i=0;i<listEmailMessagesFiltered.Count;i++) {
				EmailMessage emailMessage=listEmailMessagesFiltered[i];
				if(!checkShowHiddenEmails.Checked && emailMessage.HideIn.HasFlag(HideInFlags.EmailInbox)) {
					continue;
				}
				UI.GridRow row=new UI.GridRow();
				row.Tag=emailMessage;//Used to locate the correct email message if the user decides to sort the grid.
				if(EmailMessages.IsUnread(emailMessage.SentOrReceived)) {
					row.Bold=true;//unread
									  //row.ColorText=UI.ODPaintTools.ColorNotify;
				}
				row.Cells.Add(new UI.GridCell(emailMessage.FromAddress));//0 From
				row.Cells.Add(new UI.GridCell(emailMessage.Subject));//1 Subject
				row.Cells.Add(new UI.GridCell(emailMessage.MsgDateTime.ToString()));//2 ReceivedDate
				row.Cells.Add(new UI.GridCell(EmailMessages.GetEmailSentOrReceivedDescript(emailMessage.SentOrReceived)));//3 MessageType
				string sigTrust=isApiRead ? Reads_GetAnswer(isSent:false)?.GetSignature(emailMessage)??"" : "";//Blank for no signature, N for untrusted signature, Y for trusted signature.
				for(int j=0;j<emailMessage.Attachments.Count && !isApiRead;j++) {
					if(emailMessage.Attachments[j].DisplayedFileName.ToLower()!="smime.p7s") {
						continue;//Not a digital signature.
					}
					//A more accurate way to test for trust would be to read the subject name from the certificate, then check the trust for the subject name instead of the from address.
					//We use the more accurate way inside FormEmailDigitalSignature.  However, we cannot use the accurate way inside the inbox because it would cause the inbox to load very slowly.
					sigTrust=GetSigTrust(() => EmailMessages.GetReceiverUntrustedCount(emailMessage.FromAddress)==-1,ref canTellTrust);
					break;
				}
				row.Cells.Add(new UI.GridCell(sigTrust));//4 Sig
				long patNumRegardingPatient=emailMessage.PatNum;
				//Webmail messages should list the patient as the PatNumSubj, which means "the patient whom this message is regarding".
				if(EmailMessages.IsSecureWebMail(emailMessage.SentOrReceived)) {
					patNumRegardingPatient=emailMessage.PatNumSubj;
				}
				row.Cells.Add(isApiRead ? Reads_GetAnswer(isSent:false)?.GetPatientName(emailMessage)??"" : GetPatientName(patNumRegardingPatient));//5 Patient
				gridInbox.ListGridRows.Add(row);
			}
			gridInbox.EndUpdate();
			//sorting/reselcting previously selected rows
			gridInbox.SortForced(sortByColIdx,isSortAsc);
			//Selection must occur after EndUpdate().
			for(int i=0;i<gridInbox.ListGridRows.Count;i++) {
				EmailMessage emailMessage=(EmailMessage)gridInbox.ListGridRows[i].Tag;
				if(listEmailMessageNumsSelected.Contains(emailMessage.EmailMessageNum)) {
					gridInbox.SetSelected(i,true);
				}
			}
			//Do not show email preview panel until an email has been clicked on.
			if(gridInbox.SelectedIndices.Length!=1) { //collapse the panel if they don't have exactly one email selected.
				splitContainerInbox.Panel2Collapsed=true;
			}
			if(isApiRead) {
				Reads_ShowState(isSent:false);
			}
			RefreshShowIn();
		}

		///<summary>Fills the Sent grid with emails. 
		///Set _refreshSent to true to refresh the local list of emails from the db before calling this method.</summary>
		private void FillGridSent() {
			//remember emails selected
			List<long> listEmailMessageNumsSelected=new List<long>();
			for(int i=0;i<gridSent.SelectedIndices.Length;i++) {
				EmailMessage emailMessage=(EmailMessage)gridSent.ListGridRows[gridSent.SelectedIndices[i]].Tag;
				listEmailMessageNumsSelected.Add(emailMessage.EmailMessageNum);
			}
			//sorting
			int sortByColIdx=gridSent.GetSortedByColumnIdx();
			bool isSortAsc=gridSent.IsSortedAscending();
			if(sortByColIdx==-1) {
				//Default to sorting by Date Received descending.
				sortByColIdx=3;
				isSortAsc=false;
			}
			bool isApiRead=OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn();//READS-TASKS B7
			if(isApiRead) {
				Reads_Ask(isSent:true);
			}
			else if(_listEmailMessagesSent==null || _isRefreshSent==true) {
				RefreshSentEmailList();
			}
			//calculate column widths
			int widthColSent=180;
			int widthColDateSent=120;
			int widthColState=115;//"May have been sent"
			int widthColMsg=95;
			int widthColAutomatedSig=40;
			int widthColPatient=140;
			gridSent.BeginUpdate();
			gridSent.Columns.Clear();
			//add columns
			GridColumn col=new GridColumn("Sent From",widthColSent,HorizontalAlignment.Left);
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridSent.Columns.Add(col);
			col=new GridColumn("Sent To",widthColSent,HorizontalAlignment.Left);
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridSent.Columns.Add(col);
			//Make the grid column dynamic so that it always adjusts the width correctly when using the Zoom feature.
			col=new GridColumn("Subject",50,HorizontalAlignment.Left);
			col.IsWidthDynamic=true;
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridSent.Columns.Add(col);
			col=new GridColumn("Date Sent",widthColDateSent,HorizontalAlignment.Center);
			col.SortingStrategy=GridSortingStrategy.DateParse;
			gridSent.Columns.Add(col);
			col=new GridColumn("MsgType",widthColState,HorizontalAlignment.Left);
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridSent.Columns.Add(col);
			col=new GridColumn("MsgSource",widthColMsg,HorizontalAlignment.Left);
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridSent.Columns.Add(col);
			col=new GridColumn("IsAutomated",widthColAutomatedSig,HorizontalAlignment.Center);
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridSent.Columns.Add(col);
			col=new GridColumn("Sig",widthColAutomatedSig,HorizontalAlignment.Center);
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridSent.Columns.Add(col);
			col=new GridColumn("Patient",widthColPatient,HorizontalAlignment.Left);
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridSent.Columns.Add(col);
			if(checkShowFailedSent.Checked) {
				col=new GridColumn("FailReason",150,HorizontalAlignment.Left);
				col.SortingStrategy=GridSortingStrategy.StringCompare;
				gridSent.Columns.Add(col);
			}
			gridSent.ListGridRows.Clear();
			List<EmailMessage> listEmailsFiltered;
			EmailAddress emailAddressSelected=GetSelectedAddress();
			string[] arrayAddresses={ emailAddressSelected.EmailUsername.ToLower() };
			if(!string.IsNullOrEmpty(emailAddressSelected.SenderAddress)) {
				arrayAddresses=arrayAddresses.Append(emailAddressSelected.SenderAddress.ToLower()).ToArray();
			}
			if(isApiRead) {
				listEmailsFiltered=_listEmailMessagesSent;
			}
			else if(_isSearching) { //if searching, use the search list. Should be prefilled.
				listEmailsFiltered=_listEmailMessagesSentSearched.FindAll(x => EmailMessages.GetAddressSimple(x.FromAddress).ToLower().In(arrayAddresses));
			}
			else {
				listEmailsFiltered=_listEmailMessagesSent.FindAll(x => EmailMessages.GetAddressSimple(x.FromAddress).ToLower().In(arrayAddresses));
			}
			//Refresh the local list of patient names with all of the patients in the filtered email list.
			if(!isApiRead && !listEmailsFiltered.IsNullOrEmpty()) {
				List<long> listPatNums=listEmailsFiltered.Select(x => x.PatNum).ToList();
				listPatNums.AddRange(listEmailsFiltered.Select(x => x.PatNumSubj).ToList());
				RefreshPatientsList(listPatNums.Distinct().ToList());
			}
			//add rows
			bool canTellTrust=true;
			for(int i=0;i<listEmailsFiltered.Count;i++) {
				if(!checkShowHiddenEmails.Checked && listEmailsFiltered[i].HideIn.HasFlag(HideInFlags.EmailInbox)) {//We might need a separate HideInFlags.EmailSent option later.
					continue;
				}
				if(!listManualMessageSource.GetListSelected<EmailMessageSource>().Contains(listEmailsFiltered[i].MsgType)
					&& !listAutomatedMessageSource.GetListSelected<EmailMessageSource>().Contains(listEmailsFiltered[i].MsgType))
				{
					continue;
				}
				if(!checkShowFailedSent.Checked && listEmailsFiltered[i].SentOrReceived==EmailSentOrReceived.SendFailed) {
					//Only show failed messages when show failed sent checkbox is checked
					continue;
				}
				GridRow row=new GridRow();
				row.Cells.Add(listEmailsFiltered[i].FromAddress);
				row.Cells.Add(listEmailsFiltered[i].ToAddress);
				row.Cells.Add(listEmailsFiltered[i].Subject);
				row.Cells.Add(listEmailsFiltered[i].MsgDateTime.ToShortDateString()+" "+listEmailsFiltered[i].MsgDateTime.ToShortTimeString());
				row.Cells.Add(EmailMessages.GetStateText(listEmailsFiltered[i]));
				row.Cells.Add(listEmailsFiltered[i].MsgType.GetDescription());
				string strIsAutomated="";
				if(listEmailsFiltered[i].IsAutomated) {
					strIsAutomated="X";
				}
				row.Cells.Add(strIsAutomated);
				string sigTrust=isApiRead ? Reads_GetAnswer(isSent:true)?.GetSignature(listEmailsFiltered[i])??"" : "";
				for(int j=0;j<listEmailsFiltered[i].Attachments.Count && !isApiRead;j++) {
					if(listEmailsFiltered[i].Attachments[j].DisplayedFileName.ToLower()!="smime.p7s") {
						continue;//Not a digital signature.
					}
					//A more accurate way to test for trust would be to read the subject name from the certificate, then check the trust for the subject name instead of the from address.
					//We use the more accurate way inside FormEmailDigitalSignature.  However, we cannot use the accurate way inside the inbox because it would cause the inbox to load very slowly.
					string fromAddress=listEmailsFiltered[i].FromAddress;
					sigTrust=GetSigTrust(() => EmailMessages.IsSenderTrusted(fromAddress),ref canTellTrust);
					break;
				}
				row.Cells.Add(sigTrust);
				long patNum=listEmailsFiltered[i].PatNum;
				//Webmail messages should list the patient as the PatNumSubj, which means "the patient whom this message is regarding".
				if(EmailMessages.IsSecureWebMail(listEmailsFiltered[i].SentOrReceived)) {
					patNum=listEmailsFiltered[i].PatNumSubj;
				}
				row.Cells.Add(isApiRead ? Reads_GetAnswer(isSent:true)?.GetPatientName(listEmailsFiltered[i])??"" : GetPatientName(patNum));//5 Patient
				if(checkShowFailedSent.Checked) {
					row.Cells.Add(listEmailsFiltered[i].FailReason);
				}
				row.Tag=listEmailsFiltered[i];
				gridSent.ListGridRows.Add(row);
			}
			gridSent.EndUpdate();
			//sorting/reselecting previously selected rows
			if(sortByColIdx>=gridSent.Columns.Count) {//Prevents UE on grid refresh if the user hid the FailReason column by unchecking the "Show Failed Emails" checkbox
				//Default to sorting by Date Received descending.
				sortByColIdx=3;
				isSortAsc=false;
			}
			gridSent.SortForced(sortByColIdx,isSortAsc);
			//Select the previously selected emails
			for(int i=0;i<gridSent.ListGridRows.Count;i++) {
				EmailMessage emailMessage=(EmailMessage)gridSent.ListGridRows[i].Tag;
				if(listEmailMessageNumsSelected.Contains(emailMessage.EmailMessageNum)) {
					gridSent.SetSelected(i,true);
				}
			}
			//Do not show email preview panel until an email has been clicked on.
			if(gridSent.SelectedIndices.Length!=1) { //collapse the panel if they don't have exactly one email selected.
				splitContainerSent.Panel2Collapsed=true;
				LayoutManager.LayoutControlBoundsAndFonts(splitContainerSent);
			}
			if(isApiRead) {
				Reads_ShowState(isSent:true);
			}
			RefreshShowIn();
		}

		///<summary>The column Sig of a signed message: Y for a trusted sender, else N. "?" when the OpenPMS API does not tell; the other messages of this fill are not asked about then (canTellTrust).</summary>
		private static string GetSigTrust(Func<bool> funcIsTrusted,ref bool canTellTrust) {
			if(!canTellTrust) {
				return "?";
			}
			try {
				return funcIsTrusted() ? "Y" : "N";
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Email Inbox: whether senders are trusted is not known: "+ex.Code);
				canTellTrust=false;
				return "?";
			}
		}

		///<summary>Loads HideInFlags into listEmailHideInFlags and adds them listHideInFlags.</summary>
		private void InitEmailHideInFlags() {
			_listHideInFlags=Enum.GetValues(typeof(HideInFlags)).Cast<HideInFlags>().ToList();
			_listHideInFlags.Remove(HideInFlags.None);
			_listHideInFlags.Remove(HideInFlags.AccountProgNotes);
			for(int i=0;i<_listHideInFlags.Count;i++) {
				listShowIn.Items.Add(Lan.g("enumHideInFlags",(_listHideInFlags[i]).GetDescription()));
			}
		}

		///<summary>Updates listShowIn according to current selections in GridSent/GridInbox</summary>
		private void RefreshShowIn() {
			EmailMessage emailMessageCur=null;
			if(GetActiveGrid().SelectedGridRows.Count!=0) { //at least one selected email
				emailMessageCur=(EmailMessage)(GetActiveGrid().SelectedGridRows[0].Tag);
			}
			//set all listShowIn Items to match selected email, default to all items not selected if no email selected
			for(int i=0;i<_listHideInFlags.Count;i++) {
				listShowIn.Items.SetValue(i,Lan.g("enumHideInFlags",_listHideInFlags[i].GetDescription()));
				if(emailMessageCur==null) {
					listShowIn.SetSelected(i,false);//no selected email
				}
				else {
					bool isShowing=!emailMessageCur.HideIn.HasFlag(_listHideInFlags[i]);//HideInFlags logic inverted for "showing"
					listShowIn.SetSelected(i,isShowing);
				}
			}
			if(emailMessageCur==null) {
				listShowIn.Enabled=false;
				return;
			}
			//compare current email HideInFlags to other selected emails and modify listShowIn accordingly
			for(int r=0;r<GetActiveGrid().SelectedGridRows.Count;r++) {
				EmailMessage emailMessage=(EmailMessage)GetActiveGrid().SelectedGridRows[r].Tag;
				if(emailMessage.HideIn==emailMessageCur.HideIn) {
					continue;
				}
				//mismatched flags across multiple selected emails should display as "showing"+"Settings Vary"
				for(int i=0;i<_listHideInFlags.Count;i++) {
					if(emailMessage.HideIn.HasFlag(_listHideInFlags[i])!=emailMessageCur.HideIn.HasFlag(_listHideInFlags[i])) {
						listShowIn.Items.SetValue(i,Lan.g("enumHideInFlags",_listHideInFlags[i].GetDescription()+" *Settings Vary"));
						listShowIn.SetSelected(i);
					}
				}
			}
		}

		///<summary>Fills the two classwide search lists and calls the FillGrid methods to filter them.
		///By the time this is called, the _isSearching variable should already be set to true.</summary>
		private void FillSearch() {
			if(OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn()) {
				Reads_AskAnew();
				return;//READS-TASKS B7: every search is the API's
			}
			string searchBody=textSearchBody.Text;
			string searchEmail=textSearchEmail.Text;
			DateTime dateSearchFrom=PIn.Date(textDateFrom.Text); //returns MinVal if empty or invalid.
			DateTime dateSearchTo=PIn.Date(textDateTo.Text); //returns MinVal if empty or invalid.
			List<EmailMessage> listEmailMessagesInboxSearched=new List<EmailMessage>();
			List<EmailMessage> listEmailMessagesSentSearched=new List<EmailMessage>();
			if(searchBody!="") {
				//We have to run a query here to search the database, since our cache only includes the first 50 characters of the body text for preview.
				List<EmailMessage> listEmailMessagesSearched=EmailMessages.GetBySearch(_patNum,searchEmail,dateSearchFrom,dateSearchTo,searchBody,checkSearchAttach.Checked);
				//inbox emails
				listEmailMessagesInboxSearched=listEmailMessagesSearched.Where(x => EmailMessages.IsReceived(x.SentOrReceived)).ToList();
				//sent messages
				listEmailMessagesSentSearched=listEmailMessagesSearched.Where(x => EmailMessages.IsSent(x.SentOrReceived)).ToList();
			}
			else {
				//if not filtering by subject/body, then look through the messages of this address, read for the dates typed.
				RefreshLists();
				//Filter Inbox Emails
				for(int i=0;i<_listEmailMessagesInbox.Count;i++) {
					if(_patNum!=0) {
						if(_listEmailMessagesInbox[i].PatNum!=_patNum) {
							continue;
						}
					}
					if(!string.IsNullOrEmpty(searchEmail)) {
						if(!CheckForAddress(_listEmailMessagesInbox[i],searchEmail)) {
							continue;
						}
					}
					if(checkSearchAttach.Checked) {
						if(_listEmailMessagesInbox[i].Attachments.Count<1) {
							continue;
						}
					}
					if(dateSearchFrom!=DateTime.MinValue) {
						if(_listEmailMessagesInbox[i].MsgDateTime.Date<dateSearchFrom.Date) {
							continue;
						}
					}
					if(dateSearchTo!=DateTime.MinValue) {
						if(_listEmailMessagesInbox[i].MsgDateTime.Date>dateSearchTo.Date) {
							continue;
						}
					}
					listEmailMessagesInboxSearched.Add(_listEmailMessagesInbox[i]); //only happens if all the criteria are filled.
				}
				//Filter Sent Emails
				for(int i=0;i<_listEmailMessagesSent.Count;i++) {
					if(_patNum!=0) {
						if(_listEmailMessagesSent[i].PatNum!=_patNum) {
							continue;
						}
					}
					if(!string.IsNullOrEmpty(searchEmail)) {
						if(!CheckForAddress(_listEmailMessagesSent[i],searchEmail)) {
							continue;
						}
					}
					if(checkSearchAttach.Checked) {
						if(_listEmailMessagesSent[i].Attachments.Count<1) {
							continue;
						}
					}
					if(dateSearchFrom!=DateTime.MinValue) {
						if(_listEmailMessagesSent[i].MsgDateTime.Date<dateSearchFrom.Date) {
							continue;
						}
					}
					if(dateSearchTo!=DateTime.MinValue) {
						if(_listEmailMessagesSent[i].MsgDateTime.Date>dateSearchTo.Date) {
							continue;
						}
					}
					listEmailMessagesSentSearched.Add(_listEmailMessagesSent[i]); //only happens if all the criteria are filled.
				}
			}
			_listEmailMessagesInboxSearched=listEmailMessagesInboxSearched;
			_listEmailMessagesSentSearched=listEmailMessagesSentSearched;
			FillGridInbox();
			FillGridSent();
		}

		/// <summary>Searches for a given email address in the passed in message's From,To,Recipient,CC, and BCC addresses.
		/// The message addresses and the search term are both converted to lowercase for comparison.</summary>
		private bool CheckForAddress(EmailMessage emailMessage,string searchTerm) {
			string normalizedTerm=searchTerm.ToLower();
			if(!emailMessage.FromAddress.ToLower().Contains(normalizedTerm)
				&& !emailMessage.ToAddress.ToLower().Contains(normalizedTerm)
				&& !emailMessage.RecipientAddress.ToLower().Contains(normalizedTerm)
				&& !emailMessage.CcAddress.ToLower().Contains(normalizedTerm)
				&& !emailMessage.BccAddress.ToLower().Contains(normalizedTerm))
			{
				return false;
			}
			return true;
		}

		private void gridInboxSent_CellClick(object sender,UI.ODGridClickEventArgs e) {
			UI.SplitContainer splitContainerActive;
			if(GetActiveMailbox()==MailboxType.Inbox){
				splitContainerActive=splitContainerInbox;
			}
			else{
				splitContainerActive=splitContainerSent;
			}
			EmailPreviewControl emailPreviewControlActive=(GetActiveMailbox()==MailboxType.Inbox)?emailPreviewControlInbox:emailPreviewControlSent;
			SetButtonsEnabled();
			RefreshShowIn();
			if(GetActiveGrid().SelectedIndices.Length>=2) {
				splitContainerActive.Panel2Collapsed=true;//Do not show preview if there are more than one emails selected.
				return;
			}
			EmailMessage emailMessage=(EmailMessage)GetActiveGrid().ListGridRows[e.Row].Tag;
			if(EmailMessages.IsSecureWebMail(emailMessage.SentOrReceived)) {
				//We do not yet have a preview for secure web mail messages.
				splitContainerActive.Panel2Collapsed=true;
				return;
			}
			if(OpenPmsDentalBusiness.Api.Email.MessageReads.IsOn()) {
				Reads_ShowPreview(emailMessage,isSigClicked:e.Col==4);
				return;//READS-TASKS B8
			}
			Cursor=Cursors.WaitCursor;
			if(GetActiveMailbox()==MailboxType.Inbox) {
				using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=Reads_BeginSave();//READS-TASKS B7
				EmailSaveL.TrySave(this,() => emailMessage.SentOrReceived=EmailMessages.UpdateSentOrReceivedRead(emailMessage));//shown all the same
			}
			emailMessage=EmailMessages.GetOne(emailMessage.EmailMessageNum);//Refresh from the database to get the full body text.
			if(emailMessage==null) {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Email has been deleted.");
				FillInboxOrSent(true);
				return;
			}
			splitContainerActive.Panel2Collapsed=false;
			emailPreviewControlActive.EmailAddressPreview=GetSelectedAddress();
			emailPreviewControlActive.LoadEmailMessage(emailMessage);
			Cursor=Cursors.Default;
			//Handle Sig column clicks.
			if(e.Col!=4) {
				return;//Not the Sig column.
			}
			ShowSignature(emailMessage);
		}

		private void ShowSignature(EmailMessage emailMessage) {
			for(int i=0;i<emailMessage.Attachments.Count;i++) {
				if(emailMessage.Attachments[i].DisplayedFileName.ToLower()!="smime.p7s") {
					continue;
				}
				string smimeP7sFilePath=StoredFiles.TryGetAttachPath(emailMessage.Attachments[i]);
				if(smimeP7sFilePath==null) {
					MessageBox.Show(this,StoredFiles.TextNotUsed);
					return;
				}
				string localFile=PrefC.GetRandomTempFile(".p7s");
				FileAtoZ.Copy(smimeP7sFilePath,localFile,FileAtoZSourceDestination.AtoZToLocal);
				X509Certificate2 x509Certificate2=EmailMessages.GetEmailSignatureFromSmimeP7sFile(localFile);
				using FormEmailDigitalSignature formEmailDigitalSignature=new FormEmailDigitalSignature(x509Certificate2);
				formEmailDigitalSignature.EmailAttachNum=emailMessage.Attachments[i].EmailAttachNum;
				if(formEmailDigitalSignature.ShowDialog()==DialogResult.OK) {
					Cursor=Cursors.WaitCursor;
					//If the user just added trust, then refresh to pull the newly added certificate into the memory cache.
					EmailMessages.RefreshCertStoreExternal(GetSelectedAddress());
					//Refresh the entire inbox, because there may be multiple email messages from the same address that the user just added trust for.
					//The Sig column may need to be updated on multiple rows.
					try {
						GetMessages();
					}
					catch(ODException ex) {
						if(ex.ErrorCodeAsEnum == ODException.ErrorCodes.FormClosed) {
							return;
						}
						throw ex;
					}
					Cursor=Cursors.Default;
				}
				break;
			}
		}

		private void gridInboxSent_CellDoubleClick(object sender,UI.ODGridClickEventArgs e) {
			if(e.Row==-1) {
				return;
			}
			EmailMessage emailMessage=(EmailMessage)GetActiveGrid().ListGridRows[e.Row].Tag;
			if(OpenPmsDentalBusiness.Api.Email.MessageReads.IsOn()) {
				Reads_Open(emailMessage,OpenMessage);
				return;//READS-TASKS B8
			}
			//When an email is read from the database for display in the inbox, the BodyText is limited to 50 characters and the RawEmailIn is blank.
			emailMessage=EmailMessages.GetOne(emailMessage.EmailMessageNum);//Refresh the email from the database to include the full BodyText and RawEmailIn.
			OpenMessage(emailMessage);
		}

		///<summary>emailMessage: the whole one.</summary>
		private void OpenMessage(EmailMessage emailMessage) {
			EmailSaveL.TrySave(this,() => emailMessage.SentOrReceived=EmailMessages.UpdateSentOrReceivedRead(emailMessage)); //mark read
			FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,GetSelectedAddress(),false);
			formEmailMessageEdit.FormClosed+=FormEmailMessage_Closed; //takes care of updating email message grid (Inbox/Sent) when edit window closes
			formEmailMessageEdit.Show(); //any changes are taken care of in the edit window by signals.
		}

		private void butMarkUnread_Click(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=Reads_BeginSave();//READS-TASKS B7
			for(int i=0;i<gridInbox.SelectedIndices.Length;i++) {
				EmailMessage emailMessage=(EmailMessage)gridInbox.ListGridRows[gridInbox.SelectedIndices[i]].Tag;
				if(!EmailSaveL.TrySave(this,() => emailMessage.SentOrReceived=EmailMessages.UpdateSentOrReceivedUnread(emailMessage))) {
					break;
				}
			}
			FillGridInbox();
			Cursor=Cursors.Default;
		}

		private void butMarkRead_Click(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=Reads_BeginSave();//READS-TASKS B7
			for(int i=0;i<gridInbox.SelectedIndices.Length;i++) {
				EmailMessage emailMessage=(EmailMessage)gridInbox.ListGridRows[gridInbox.SelectedIndices[i]].Tag;
				if(!EmailSaveL.TrySave(this,() => emailMessage.SentOrReceived=EmailMessages.UpdateSentOrReceivedRead(emailMessage))) {
					break;
				}
			}
			FillGridInbox();
			Cursor=Cursors.Default;
		}

		private void butChangePat_Click(object sender,EventArgs e) {
			if(GetActiveGrid().SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an email message.");
				return;
			}
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=Reads_BeginSave();//READS-TASKS B7
			int countMsgsMoved=0;
			for(int i=0;i<GetActiveGrid().SelectedIndices.Length;i++) {
				EmailMessage emailMessage=(EmailMessage)GetActiveGrid().ListGridRows[GetActiveGrid().SelectedIndices[i]].Tag;
				long patNumOld=emailMessage.PatNum;
				emailMessage.PatNum=frmPatientSelect.PatNumSelected;
				if(!EmailSaveL.TrySave(this,() => EmailMessages.UpdatePatNum(emailMessage))) {
					emailMessage.PatNum=patNumOld;
					break;
				}
				countMsgsMoved++;
			}
			if(countMsgsMoved==0) {
				return;
			}
			FillInboxOrSent();
			Signalods.SetInvalid(InvalidType.EmailMessages); //will refresh for other users.
			Cursor=Cursors.Default;
			MessageBox.Show(Lan.g(this,"Email messages moved successfully")+": "+countMsgsMoved);
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			if(OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn()) {
				Reads_AskAnew();
				if(GetActiveMailbox()==MailboxType.Inbox) {
					Reads_FetchNewMail(GetSelectedAddress());
				}
				Cursor=Cursors.Default;
				return;//READS-TASKS B7
			}
			if(GetActiveMailbox()==MailboxType.Inbox) {
				try {
					//Every address that receives mail downloads it here, POP3 ones too: Open PMS ships no background service that would
					//(owner, 2026-12-12).
					GetMessages();
				}
				catch(ODException ex) {
					if(ex.ErrorCodeAsEnum == ODException.ErrorCodes.FormClosed) {
						return;
					}
					throw ex;
				}
			}
			else if(GetActiveMailbox()==MailboxType.Sent) {
				_isRefreshSent=true;
				FillGridSent();
			}
			Cursor=Cursors.Default;
		}

		///<summary>Refreshes the local list of inbox emails.</summary>
		private void RefreshInboxEmailList() {
			DateTime dateFrom=PIn.Date(textDateFrom.Text); //returns MinVal if empty or invalid.
			DateTime dateTo=PIn.Date(textDateTo.Text); //returns MinVal if empty or invalid.
			_listEmailMessagesInbox=EmailMessages.GetMailboxForAddress(GetSelectedAddress(),dateFrom,dateTo,MailboxType.Inbox);
			_isRefreshInbox=false;
		}

		///<summary>Refreshes the local list of sent emails.</summary>
		private void RefreshSentEmailList() {
			DateTime dateFrom=PIn.Date(textDateFrom.Text); //returns MinVal if empty or invalid.
			DateTime dateTo=PIn.Date(textDateTo.Text); //returns MinVal if empty or invalid.
			_listEmailMessagesSent=EmailMessages.GetMailboxForAddress(GetSelectedAddress(),dateFrom,dateTo,MailboxType.Sent);
			_isRefreshSent=false;
		}

		private void RefreshLists() {
			DateTime dateFrom=PIn.Date(textDateFrom.Text); //returns MinVal if empty or invalid.
			DateTime dateTo=PIn.Date(textDateTo.Text); //returns MinVal if empty or invalid.
			List<EmailMessage> listEmailsForSelection=EmailMessages.GetMailboxForAddress(GetSelectedAddress(),dateFrom,dateTo,MailboxType.Inbox,MailboxType.Sent);
			_listEmailMessagesInbox=listEmailsForSelection.Where(x => EmailMessages.IsReceived(x.SentOrReceived)).ToList();
			_listEmailMessagesSent=listEmailsForSelection.Where(x => !EmailMessages.IsReceived(x.SentOrReceived)).ToList();
			_isRefreshSent=false;
			_isRefreshInbox=false;
		}

		///<summary>Adds patients for the PatNums passed in that the list doesn't already contain.</summary>
		private void RefreshPatientsList(List<long> listPatNums) {
			List<long> listPatNumsNew=listPatNums.Except(_listPatients.Select(x=>x.PatNum)).ToList();//not already in list
			List<Patient> listPatientsRefresh=Patients.GetLimForPats(listPatNumsNew);
			for(int i=0;i<listPatientsRefresh.Count;i++) {
				_listPatients.Add(listPatientsRefresh[i]);
			}
		}

		///<summary>Gets the patient name from the local list.  Queries the database and adds to the list if not found.
		///Returns an empty string if the patient couldn't be found in list or in the database.</summary>
		private string GetPatientName(long patNum) {
			if(patNum==0) {
				return "";
			}
			Patient patient=_listPatients.Find(x=>x.PatNum==patNum);
			if(patient!=null) {
				return patient.GetNameLF();
			}
			List<long> listPatNumsNew=new List<long>();
			listPatNumsNew.Add(patNum);
			RefreshPatientsList(listPatNumsNew);
			patient=_listPatients.Find(x=>x.PatNum==patNum);
			if(patient is null) {
				return "";
			}
			return patient.GetNameLF();
		}

		///<summary>Sets the sidebar buttons enabled or disabled based on the currently selected Mailbox.</summary>
		private void SetButtonsEnabled() {
			if(GetActiveGrid().SelectedIndices.Length==0) {
				listShowIn.Enabled=false;
			}
			else {
				listShowIn.Enabled=true;
			}
			if(GetActiveMailbox()==MailboxType.Inbox) {
				if(gridInbox.SelectedIndices.Length>1) {
					butReply.Enabled=false;
					butReplyAll.Enabled=false;
					butForward.Enabled=false;
				}
				else {
					butReply.Enabled=true;
					butReplyAll.Enabled=true;
					butForward.Enabled=true;
				}
				butMarkRead.Enabled=true;
				butMarkUnread.Enabled=true;
			}
			else if(GetActiveMailbox()==MailboxType.Sent) {
				butReply.Enabled=false;
				butReplyAll.Enabled=false;
				butForward.Enabled=false;
				butMarkRead.Enabled=false;
				butMarkUnread.Enabled=false;
			}
		}

		///<summary>For searching.</summary>
		private void butPickPat_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogOK) {
				_patNum=frmPatientSelect.PatNumSelected;
				textSearchPat.Text=GetPatientName(frmPatientSelect.PatNumSelected);
			}
		}

		private void butSearch_Click(object sender,EventArgs e) {
			if(textSearchBody.Text=="" && textDateFrom.Text=="" && textDateTo.Text==""&& textSearchEmail.Text=="" && textSearchPat.Text=="" && !checkSearchAttach.Checked) {
				MsgBox.Show(this,"Please specify some search criteria before searching.");
				return;
			}
			Cursor=Cursors.WaitCursor;
			_isSearching=true;
			gridInbox.Title=Lan.g(this,"Currently Searching - Inbox");
			gridSent.Title=Lan.g(this,"Currently Searching - Sent Messages");
			butClear.Enabled=true;
			groupSearch.BackColor=Color.FromArgb(255,255,192); //same as the color of the Appointment Scheduler
																				//if the user typed something into the Subject/Body textbox, then we need to go to the database.
			FillSearch();
			FillInboxOrSent();
			Cursor=Cursors.Default;
		}

		///<summary>Clears search fields.</summary>
		private void butClear_Click(object sender,EventArgs e) {
			textSearchBody.Text="";
			textDateFrom.Text="";
			textDateTo.Text="";
			textSearchEmail.Text="";
			textSearchPat.Text="";
			checkSearchAttach.Checked=false;
			_patNum=0;
			_isSearching=false;
			butClear.Enabled=false;
			gridInbox.Title=Lan.g(this,"Inbox");
			gridSent.Title=Lan.g(this,"Sent Messages");
			groupSearch.BackColor=Color.Empty;//UI-11: back to the parent's colour (the window background token), was SystemColors.Control
			Cursor=Cursors.WaitCursor;
			if(OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn()) {
				Reads_TakeSearch();//READS-TASKS B7
			}
			FillInboxOrSent(isRefreshNeeded:true);//without dates there is no limit
			Cursor=Cursors.Default;
		}

		private void butCompose_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.EmailSend)){
				return;
			}
			EmailMessage emailMessage=new EmailMessage();
			emailMessage.FromAddress=GetSelectedAddress().GetFrom();
			emailMessage.MsgType=EmailMessageSource.Manual;
			FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,GetSelectedAddress(),true,null,_listEmailMessagesInbox,_listEmailMessagesSent);
			formEmailMessageEdit.IsNew=true;
			formEmailMessageEdit.FormClosed+=FormEmailMessage_Closed; //takes care of updating gridSent
			formEmailMessageEdit.Show();
		}

		private void butReply_Click(object sender,EventArgs e) {
			ReplyClickHelper();
		}

		private void butReplyAll_Click(object sender,EventArgs e) {
			ReplyClickHelper(true);
		}

		private void ReplyClickHelper(bool isReplyAll=false) {
			if(!Security.IsAuthorized(EnumPermType.EmailSend)) {
				return;
			}
			if(gridInbox.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"You must select an email before replying.");
				return;
			}
			EmailMessage emailMessageRow=(EmailMessage)gridInbox.ListGridRows[gridInbox.GetSelectedIndex()].Tag;
			if(OpenPmsDentalBusiness.Api.Email.MessageReads.IsOn()) {
				Reads_Open(emailMessageRow,x => OpenReply(x,isReplyAll));
				return;//READS-TASKS B8
			}
			OpenReply(EmailMessages.GetOne(emailMessageRow.EmailMessageNum),isReplyAll);//Refresh from the database to get the full body text.
		}

		private void OpenReply(EmailMessage emailMessageSelected,bool isReplyAll) {
			bool isSecureEmail=EmailMessages.IsSecureEmail(emailMessageSelected.SentOrReceived);
			isReplyAll|=isSecureEmail;//Secure Email is ALWAYS 'Reply All'
			FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(EmailMessages.CreateReply(emailMessageSelected,GetSelectedAddress(),isReplyAll)
				,GetSelectedAddress(),true,emailMessageSelected,_listEmailMessagesInbox,_listEmailMessagesSent);
			formEmailMessageEdit.IsNew=true;
			formEmailMessageEdit.FormClosed+=FormEmailMessage_Closed;//takes care of updating the SentMessages grid.
			formEmailMessageEdit.Show();
		}

		private void butForward_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.EmailSend)) {
				return;
			}
			if(gridInbox.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"You must select an email to forward.");
				return;
			}
			EmailMessage emailMessageRow=(EmailMessage)gridInbox.ListGridRows[gridInbox.GetSelectedIndex()].Tag;
			if(OpenPmsDentalBusiness.Api.Email.MessageReads.IsOn()) {
				Reads_Open(emailMessageRow,OpenForward);
				return;//READS-TASKS B8
			}
			OpenForward(EmailMessages.GetOne(emailMessageRow.EmailMessageNum));//Refresh from the database to get the full body text.
		}

		private void OpenForward(EmailMessage emailMessageSelected) {
			FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(EmailMessages.CreateForward(emailMessageSelected,GetSelectedAddress()),GetSelectedAddress(),true
				,null,_listEmailMessagesInbox,_listEmailMessagesSent);
			formEmailMessageEdit.IsNew=true;
			formEmailMessageEdit.FormClosed+=FormEmailMessage_Closed;//takes care of updating the SentMessages grid.
			formEmailMessageEdit.Show();
		}

		private void tabControl_SelectedIndexChanged(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			SetButtonsEnabled();
			FillInboxOrSent();
			groupSentMessageSource.Enabled=false;
			if(GetActiveMailbox()==MailboxType.Sent) {
				groupSentMessageSource.Enabled=true;
			}
			Cursor=Cursors.Default;
		}

		private void comboEmailAddress_SelectionChangeCommitted(object sender,EventArgs e) {
			Text="Email Client for "+GetSelectedAddress().EmailUsername;
			groupSentMessageSource.Enabled=GetActiveMailbox()==MailboxType.Sent;
			if(GetSelectedAddress().EmailUsername==""||GetSelectedAddress().Pop3ServerIncoming=="") {//Email address not setup.
				Text="Email Client - The currently selected email address is not setup to receive email.";
			}
			Cursor=Cursors.WaitCursor;
			if(OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn()) {
				Reads_TakeSearch();
			}
			else {
				RefreshLists();
			}
			if(GetActiveMailbox()==MailboxType.Inbox) {
				try {
					GetMessages();
				}
				catch(ODException ex) {
					if(ex.ErrorCodeAsEnum == ODException.ErrorCodes.FormClosed) {
						return;
					}
					throw ex;
				}
			}
			else {
				FillGridSent();
			}
			Cursor=Cursors.Default;
		}

		///<summary>If someone else is sending emails on another workstation, this will update this form to reflect that.</summary>
		public override void ProcessSignalODs(List<Signalod> listSignalods) {
			if(listSignalods.Exists(x => x.IType==InvalidType.Email)) {
				Cursor=Cursors.WaitCursor;
				//an address may have changed. refill the combobox
				FillComboEmail();
			}
			if(OpenPmsDentalBusiness.Api.Email.MailboxReads.IsOn()) {
				FillInboxOrSent();//another address, if the one that was chosen is gone
				Cursor=Cursors.Default;
				return;//READS-TASKS B7: messages follow the events
			}
			if(listSignalods.Exists(x => x.IType==InvalidType.EmailMessages && x.FKeyType==KeyType.EmailAddress && x.FKey==GetSelectedAddress().EmailAddressNum)) {
				Text="Email Client for "+GetSelectedAddress().EmailUsername;
				_isRefreshInbox=true;
				FillGridInbox();
			}
			if(listSignalods.Exists(x => x.IType==InvalidType.EmailMessages && x.FKeyType==KeyType.Undefined)) {
				Cursor=Cursors.WaitCursor;
				_isRefreshInbox=true;
				_isRefreshSent=true;
				FillGridInbox();
				FillGridSent();
			}
			Cursor=Cursors.Default;
		}

		///<summary>Refreshes Inbox or Sent depending on currently active mailbox. With isRefreshNeeded both are read from the db again, the other one when it is
		///chosen.</summary>
		private void FillInboxOrSent(bool isRefreshNeeded=false) {
			//Refresh mailbox with/without Hidden emails
			if(isRefreshNeeded) {
				_isRefreshInbox=true;
				_isRefreshSent=true;
			}
			if(GetActiveMailbox()==MailboxType.Inbox) {
				FillGridInbox();
			}
			else if(GetActiveMailbox()==MailboxType.Sent) {
				FillGridSent();
			}
		}

		///<summary>Builds a HideInFlags flag from listShowIn</summary>
		private HideInFlags GetHideInFlagsFromListBox() {
			HideInFlags hideInFlags=HideInFlags.None;
			for(int i=0;i<listShowIn.SelectedIndices.Count;i++) {
				hideInFlags|=_listHideInFlags[listShowIn.SelectedIndices[i]];
			}
			return (HideInFlags)((HideInFlags)_listHideInFlags.Sum(x => (uint)x)-hideInFlags); //UI and backend logic are flipped (show vs hide).
		}

		private void butAllManual_Click(object sender,EventArgs e) {
			SetSelectedMessageSource(isManualMessageSource:true,setAll:true);
		}

		private void butManualNone_Click(object sender,EventArgs e) {
			SetSelectedMessageSource(isManualMessageSource:true,setAll:false);
		}

		private void butAutomatedNone_Click(object sender,EventArgs e) {
			SetSelectedMessageSource(isManualMessageSource:false,setAll:false);
		}

		private void butAutomatedAll_Click(object sender,EventArgs e) {
			SetSelectedMessageSource(isManualMessageSource:false,setAll:true);
		}

		///<summary>Sets the message sources listbox selected items to all or none.</summary>
		private void SetSelectedMessageSource(bool isManualMessageSource,bool setAll) {
			if(isManualMessageSource) {
				listManualMessageSource.SetAll(setAll);
			}
			else {//automated source
				listAutomatedMessageSource.SetAll(setAll);
			}
			FillGridSent();
		}

		///<summary>Causes ActiveMailbox to refill based on checkShowHiddenEmails status.</summary>
		private void checkShowHiddenEmails_CheckedChanged(object sender,EventArgs e) {
			FillInboxOrSent();
		}

		private void checkShowFailedSent_CheckedChanged(object sender,EventArgs e) {
			FillGridSent();
		}

		private void listMessageSource_MouseCaptureChanged(object sender,EventArgs e) {
			FillGridSent();
		}

		private void listAutomatedMessageSource_MouseCaptureChanged(object sender,EventArgs e) {
			FillGridSent();
		}

		///<summary>Updates email objects,DB, and UI in response to HideInFlags setting selections.</summary>
		private void listHideInFlags_MouseClick(object sender,MouseEventArgs e) {
			bool isGridRefreshRequired=false;
			EmailMessage emailMessage;
			HideInFlags hideInFlags=GetHideInFlagsFromListBox();
			using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=Reads_BeginSave();//READS-TASKS B7
			for(int i=0;i<GetActiveGrid().SelectedGridRows.Count;i++) {
				emailMessage=(EmailMessage)GetActiveGrid().SelectedGridRows[i].Tag;
				if(emailMessage.HideIn==hideInFlags) {
					continue;
				}
				if(hideInFlags.HasFlag(HideInFlags.EmailInbox)) {
					isGridRefreshRequired=true;
				}
				EmailMessage emailMessageOld=emailMessage.Copy();
				emailMessage.HideIn=hideInFlags;
				if(!EmailSaveL.TrySave(this,() => EmailMessages.Update(emailMessage,emailMessageOld,isAttachmentSyncNeeded:false))) {
					emailMessage.HideIn=emailMessageOld.HideIn;
					break;
				}
			}
			Signalods.SetInvalid(InvalidType.EmailMessages);
			if(isGridRefreshRequired) {
				FillInboxOrSent();
			}
			else {
				RefreshShowIn();
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(GetActiveGrid().SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select email to delete or hide.");
				return;
			}
			//A message attached to a patient is only hidden below, which asks nothing.
			if(GetActiveGrid().SelectedIndices.Select(x => (EmailMessage)GetActiveGrid().ListGridRows[x].Tag)
				.Any(x => x.PatNum==0 && EmailMessages.IsDeletePermissionNeeded(x)) && !Security.IsAuthorized(EnumPermType.EmailMessageDelete))
			{
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Permanently delete or hide selected email(s)?")) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=Reads_BeginSave();//READS-TASKS B7
			for(int i=0;i<GetActiveGrid().SelectedIndices.Length;i++) {
				EmailMessage emailMessage=(EmailMessage)GetActiveGrid().ListGridRows[GetActiveGrid().SelectedIndices[i]].Tag;
				//If attached to a patient, simply hide the email message instead of deleting it so that it still shows in other parts of the program.
				if(emailMessage.PatNum!=0) {
					//Create a deep copy of the emailMessage object from the grid which is an altered version of the email message from the database (e.g. BodyText is only up to 50 chars).
					EmailMessage emailMessageOld=emailMessage.Copy();
					//Only manipulate the HideIn column and preserve everything else about the email so that it can be shown in other parts of the program if desired.
					emailMessage.HideIn=(HideInFlags)_listHideInFlags
							  .FindAll(x => !x.In(HideInFlags.AccountCommLog,HideInFlags.AccountProgNotes,HideInFlags.ChartProgNotes)).Sum(x => (int)x);
					if(!EmailSaveL.TrySave(this,() => EmailMessages.Update(emailMessage,emailMessageOld:emailMessageOld))) {
						emailMessage.HideIn=emailMessageOld.HideIn;
						break;
					}
					continue;
				}
				if(EmailMessages.IsSecureWebMail(emailMessage.SentOrReceived)) {
					if(!EmailSaveL.TrySave(this,() => EmailMessages.Delete(emailMessage))) {
						break;
					}
					//Numbers only: the Audit Trail holds no addresses and no words of a message.
					string logText=Lan.g(this,"Webmail deleted.")+" "+Lan.g(this,"Message")+" #"+emailMessage.EmailMessageNum;
					if(emailMessage.MsgDateTime!=DateTime.MinValue) {
						logText+=", "+emailMessage.MsgDateTime.ToShortDateString();
					}
					if(emailMessage.PatNumSubj>0) {
						logText+=", "+RecordReferenceText.Of(RecordKind.Patient,emailMessage.PatNumSubj);
					}
					if(!OpenPmsDentalBusiness.Api.ApiRouting.IsRouted(OpenPmsDentalBusiness.Api.ApiArea.Email)) {//else the delete has its line
						SecurityLogs.MakeLogEntry(EnumPermType.WebMailDelete,emailMessage.PatNum,logText+".",emailMessage.EmailMessageNum,DateTime.MinValue);
					}
				}
				else if(!EmailSaveL.TrySave(this,() => EmailMessages.Delete(emailMessage))) {//Not a web mail message.
					break;
				}
			}
			if(GetActiveMailbox()==MailboxType.Inbox) {
				_isRefreshInbox=true;
				FillGridInbox();
			}
			else {
				_isRefreshSent=true;
				FillGridSent();
			}
			Signalods.SetInvalid(InvalidType.EmailMessages);
			Cursor=Cursors.Default;
		}

		///<summary>Since FormEmailMessageEdit is now modeless, this registers for events that 
		///would cause changes to what the current form needs to display so they can be shows immediately.</summary>
		private void FormEmailMessage_Closed(object sender,EventArgs e) {
			if(sender.GetType()!=typeof(FormEmailMessageEdit)) {
				return; //this should never happen
			}
			if(!((FormEmailMessageEdit)sender).DidEmailChange) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			FillInboxOrSent(isRefreshNeeded:true);
			Cursor=Cursors.Default;
		}

		private void FormEmailInbox_FormClosing(object sender,FormClosingEventArgs e) {
			_hasClosed=true;
			Reads_Close();
		}

	}
}