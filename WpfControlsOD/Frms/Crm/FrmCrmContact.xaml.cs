// CRM-1b: the contact window (docs/specs/crm.md, 12.5), laid out after the practice's CRM website's contact page: the header across the top (who, the
// message line, the Status buttons that sort at once, the patient line with its corrections, Assigned to and Follow up each saved on its own, the
// chart), History on the left taking the extra width (the call bar, Add a note with Save note and Put in inbox, the entries with their strip and the
// box in place) and Details on the right (Save details sends only what changed). One window per contact, an ordinary window that can be minimised,
// maximised and resized. Writes are disabled while the API is not answering or the session ended (11.1); the contact for callers with no caller ID
// offers New, Spam and Business only and has no details. Every call runs off the UI thread; the logic is in OpenPmsDentalBusiness.Api.Comm.
// CRM-2 (crm.md 14): the Send a text band at the top of History (CtrlCrmTextBox), the texts drawn as conversations in the History (CrmTextRows), read
// with the timeline and changed ones at each refresh (DateTStamp), every 10 seconds for two minutes after a send; their pictures in the Picture window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	///<summary>The box in place under the History's strip (12.5.2, item 5).</summary>
	public enum CrmHistoryBox {
		None,
		///<summary>A note on the selected call or text.</summary>
		AddNote,
		///<summary>The selected note's text, saved as a new version.</summary>
		EditNote,
		///<summary>A number for a call of the contact for callers with no caller ID.</summary>
		GotNumber,
	}

	public partial class FrmCrmContact:FrmODBase {
		public const string MessageChangedElsewhere="This contact was changed elsewhere; Save will be refused. Close and reopen it to see the change.";
		public const int MaxNote=5000;
		private const double Pad=8;
		private const double FieldHeight=23;
		private const double Pitch=27;
		private const double ButtonHeight=24;
		private const double WidthDetails=430;
		private readonly CrmUi _crmUi;
		private readonly long _contactNum;
		private readonly CommVersioned<CommContact>? _commVersionedPreloaded;
		private readonly List<CommTimelineEntry>? _listTimelinePreloaded;
		private CommContact _commContact=new CommContact();
		private string _eTag="";
		private List<CommTimelineEntry> _listEntries=new List<CommTimelineEntry>();
		private readonly CrmPager _crmPagerHistory=new CrmPager();
		private DispatcherTimer? _dispatcherTimer;
		private DispatcherTimer? _dispatcherTimerLive;
		private CommLiveCallList? _commLiveCallList;
		private CommSoundPlayer? _commSoundPlayer;
		private bool _isRefreshing;
		private bool _isReadingLive;
		private bool _isClosingMerged;
		///<summary>The lost reason picked in Why not going ahead..., before Not going ahead is pressed.</summary>
		private string? _lostReasonPicked;
		private readonly Dictionary<CrmStatusButton,ToolBarButton> _dictStatusButtons=new Dictionary<CrmStatusButton,ToolBarButton>();
		private readonly List<CrmCorrection> _listCorrections=new List<CrmCorrection>();
		private CrmHistoryBox _crmHistoryBox=CrmHistoryBox.None;
		private CommTimelineEntry? _commTimelineEntryBox;
		private long _noteNumBox;
		private string _eTagNoteBox="";
		///<summary>The note as it was opened to be edited.</summary>
		private string _textNoteBox="";
		///<summary>CRM-2: the contact's texts read (newest first), the server's time of the last read (the next read asks for those changed since), how
		///far the server's clock was ahead of the workstation's then, and when this window last sent a text (the fast read, 14.9).</summary>
		private List<CommText> _listTexts=new List<CommText>();
		private DateTimeOffset? _dateTimeTextsServer;
		private TimeSpan _timeSpanServerAhead=TimeSpan.Zero;
		private DateTimeOffset? _dateTimeLastSend;
		private DispatcherTimer? _dispatcherTimerFast;
		private bool _isReadingTexts;
		///<summary>Opened for an inbox row that is there for a text: the keyboard goes to the box (14.7).</summary>
		private bool _isForText;
		///<summary>When the contact replied STOP (getCommOptOutStatus, 14.8), for the STOP label's tool tip; null until read.</summary>
		private DateTimeOffset? _dateTimeStopSince;

		///<summary>commVersionedPreloaded and listTimelinePreloaded: the gallery's fictional contact and timeline, shown without reading the API. isForText:
		///opened from an inbox row with an open text item, the keyboard goes to the Send a text box (14.7).</summary>
		public FrmCrmContact(CrmUi crmUi,long contactNum,CommVersioned<CommContact>? commVersionedPreloaded=null,
			List<CommTimelineEntry>? listTimelinePreloaded=null,bool isForText=false)
		{
			_crmUi=crmUi;
			_contactNum=contactNum;
			_commVersionedPreloaded=commVersionedPreloaded;
			_listTimelinePreloaded=listTimelinePreloaded;
			_isForText=isForText;
			InitializeComponent();
			Load+=FrmCrmContact_Load;
			//CRM-3c (docs/specs/click-to-call.md): the Call button follows this workstation's softphone; the numbers shown offer Call items.
			if(_crmUi.ClickToCallDialer!=null) {
				_crmUi.ClickToCallDialer.StateChanged+=ClickToCallDialer_StateChanged;
				Unloaded+=(sender,e) => _crmUi.ClickToCallDialer.StateChanged-=ClickToCallDialer_StateChanged;//no listener left after the window
			}
			ClickToCallWpf.AddToElement(labelPhoneValue,() => CallTargets.ForNumber(CallKind.Contact,_commContact.Phone,_commContact.PatNum??0),
				_crmUi.ClickToCallDialer);
			ClickToCallWpf.AddToElement(labelNameFrom,() => (_commContact.OtherPhones??new List<string>())
				.SelectMany(x => CallTargets.ForNumber(CallKind.Contact,x,_commContact.PatNum??0)).ToList(),_crmUi.ClickToCallDialer);
			FormClosing+=FrmCrmContact_FormClosing;
			PreviewKeyDown+=FrmCrmContact_PreviewKeyDown;
			gridEntries.CellDoubleClick+=(sender,e) => GridEntries_CellDoubleClick();
			gridEntries.SelectionCommitted+=(sender,e) => SetStripEnabled();
			textBox.PreviewKeyDown+=TextBox_PreviewKeyDown;
			ctrlTextBox.TextSent+=CtrlTextBox_TextSent;
			ctrlTextBox.OptOutRecorded+=async (sender,e) => await ReadContactAgainQuietlyAsync();
			ctrlTextBox.HeightChanged+=(sender,e) => {
				EscClosesWindow=!ctrlTextBox.IsOptOutOpen && _crmHistoryBox==CrmHistoryBox.None;//Esc closes the opt-out box first
				LayOut();
			};
		}

		private async void FrmCrmContact_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelName.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			labelName.IsBold=true;
			labelHistory.IsBold=true;
			labelDetails.IsBold=true;
			labelMessage.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelBoxProblem.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelDetailsProblems.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelNoCallerIdFollowUp.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelNoCallerIdDetails.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelNameFrom.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelInInbox.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelDue.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelCallBar.ColorBack=UiTheme.GetColorWpf(EnumUiColor.AccentSubtle);
			foreach(WpfControls.UI.LinkLabel linkLabel in new[] { linkCorrection1,linkCorrection2,linkChart }) {
				linkLabel.ColorBack=UiTheme.GetColorWpf(EnumUiColor.Surface);
			}
			labelNoCallerIdFollowUp.Text=CrmStatusRow.LineNoCallerIdFollowUp;
			labelNoCallerIdDetails.Text=CrmStatusRow.LineNoCallerIdDetails;
			comboGender.Items.Add("","");
			comboGender.Items.Add("Female","Female");
			comboGender.Items.Add("Male","Male");
			comboGender.Items.Add("Unknown","Unknown");
			comboAssigned.Items.Add("Nobody",(CrmUser?)null);
			foreach(CrmUser crmUser in _crmUi.ListUsers) {
				comboAssigned.Items.Add(crmUser.Name,crmUser);
			}
			ShowCallButton();
			BuildStatusToolBar();
			FillEntryColumns();
			labelTextsHidden.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelTextsHidden.Text=_crmUi.Session.Permissions.CanSeeTexts ? "" : CrmTextRows.MessageHidden;
			ctrlTextBox.Initialize(_crmUi,TextTarget(_commVersionedPreloaded?.Value??new CommContact { ContactNum=_contactNum }));
			if(_commVersionedPreloaded!=null && _listTimelinePreloaded!=null) {
				ShowContact(_commVersionedPreloaded);//the gallery: nothing is read
				ShowHistory(_listTimelinePreloaded,0);
				SetFirstFocus();
				return;
			}
			try {
				CrmUi crmUi=_crmUi;
				long contactNum=_contactNum;
				CommVersioned<CommContact>? commVersionedList=_commVersionedPreloaded;
				bool canSeeTexts=crmUi.Session.Permissions.CanSeeTexts;
				(CommVersioned<CommContact> commVersioned,CommTimelineList commTimelineList,CommLiveCallList? commLiveCallList,CommTextList? commTextList)
					=await CrmUi.RunAsync(this,() => {
					//A list item with its own ETag (crm.md 11.8) is shown as it is: no second read.
					CommVersioned<CommContact> commVersionedRead=commVersionedList??crmUi.Client.GetContact(contactNum);
					CommTimelineList commTimelineListRead=crmUi.Client.ListTimeline(contactNum);
					crmUi.GetSettingsCached();//the practice's lead sources for How they heard of us
					CommLiveCallList? commLiveCallListRead=null;
					try {
						commLiveCallListRead=crmUi.Session.Permissions.CanSeeLiveCalls ? crmUi.GetLiveCallsCached() : null;
					}
					catch(ApiException ex) {
						ApiLog.Write("The CRM could not read the calls going on now: "+ex.GetType().Name+" "+ex.Status);
					}
					//CRM-2: the contact's texts, drawn with the timeline (14.6).
					CommTextList? commTextListRead=canSeeTexts ? crmUi.Client.ListTexts(contactNum,null) : null;
					return (commVersionedRead,commTimelineListRead,commLiveCallListRead,commTextListRead);
				});
				_commLiveCallList=commLiveCallList;
				if(commTextList!=null) {
					ApplyTexts(commTextList,isMerge:false);
				}
				ShowContact(commVersioned);
				_crmPagerHistory.Read(0,commTimelineList.Items.Count,commTimelineList.Next);
				ShowHistory(commTimelineList.Items,0);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				Close();
				return;
			}
			StartRefresh();
			SetFirstFocus();
			await ctrlTextBox.RefreshAsync();
			await ReadStopSinceAsync();
		}

		///<summary>The band's target: this contact, its number, its clinic and linked chart, whether it replied STOP.</summary>
		private static CrmTextTarget TextTarget(CommContact commContact) {
			//A contact has no clinic of its own in the specification: the practice's default texting line and quiet hours apply.
			return new CrmTextTarget { ContactNum=commContact.ContactNum,Phone=commContact.Phone,
				ChartPatNum=commContact.PatNum>0 ? commContact.PatNum : null,IsNoCallerId=commContact.IsNoCallerId,IsOptedOut=commContact.IsOptedOut==true };
		}

		///<summary>The Send a text band (the gallery sets its states through it).</summary>
		public CtrlCrmTextBox TextBand {
			get {
				return ctrlTextBox;
			}
		}

		///<summary>When the window opens, the keyboard goes to the Send a text box when it was opened for a text (14.7), to Add a note when the contact is
		///on a call or a call waits for its note, else to the entries (12.5.3, Keyboard); a call waiting for its note has its box opened by itself.</summary>
		private void SetFirstFocus() {
			if(_isForText && ctrlTextBox.IsShown) {
				ctrlTextBox.FocusBox();
				return;
			}
			CommTimelineEntry? commTimelineEntryWaiting=CrmLiveCalls.GetCallWaitingForNote(_commContact,_listEntries);
			if(commTimelineEntryWaiting!=null) {
				SelectEntry(commTimelineEntryWaiting);
				OpenBox(CrmHistoryBox.AddNote,commTimelineEntryWaiting);
			}
			if(commTimelineEntryWaiting!=null || CrmLiveCalls.IsOnCall(_commContact,_commLiveCallList)) {
				textNote.Focus();
				return;
			}
			gridEntries.Focus();
		}

		#region The header (12.5.1)
		private void BuildStatusToolBar() {
			toolBarStatus.Clear();
			_dictStatusButtons.Clear();
			foreach(CrmStatusButton crmStatusButton in new[] { CrmStatusButton.New,CrmStatusButton.Lead,CrmStatusButton.Patient,CrmStatusButton.WhyNotGoingAhead,
				CrmStatusButton.NotGoingAhead,CrmStatusButton.Spam,CrmStatusButton.Business })
			{
				ToolBarButton toolBarButton;
				if(crmStatusButton==CrmStatusButton.WhyNotGoingAhead) {
					WpfControls.UI.ContextMenu contextMenu=new WpfControls.UI.ContextMenu(this);
					AddReasonGroup(contextMenu,CommFormat.LostGroupNotAFit,CommFormat.LostReasonsNotAFit);
					AddReasonGroup(contextMenu,CommFormat.LostGroupTheirChoice,CommFormat.LostReasonsTheirChoice);
					toolBarButton=new ToolBarButton(CrmStatusRow.ButtonText(crmStatusButton,null),(sender,e) => ShowReasons(),
						toolBarButtonStyle:ToolBarButtonStyle.DropDownButton,toolTipText:CrmStatusRow.ButtonTip(crmStatusButton),contextMenuDropDown:contextMenu,
						tag:crmStatusButton);
				}
				else {
					toolBarButton=new ToolBarButton(CrmStatusRow.ButtonText(crmStatusButton,null),ToolBarButtonStatus_Click,
						toolBarButtonStyle:ToolBarButtonStyle.ToggleButton,toolTipText:CrmStatusRow.ButtonTip(crmStatusButton),tag:crmStatusButton);
				}
				_dictStatusButtons[crmStatusButton]=toolBarButton;
				toolBarStatus.Add(toolBarButton);
			}
		}

		private void AddReasonGroup(WpfControls.UI.ContextMenu contextMenu,string title,IEnumerable<string> listReasons) {
			WpfControls.UI.MenuItem menuItemTitle=new WpfControls.UI.MenuItem(title+":");
			menuItemTitle.IsEnabled=false;
			contextMenu.Add(menuItemTitle);
			foreach(string reason in listReasons) {
				contextMenu.Add(new WpfControls.UI.MenuItem("    "+CommFormat.LostReasonText(reason),MenuItemReason_Click,tag:reason));
			}
		}

		private void ShowReasons() {
			_dictStatusButtons[CrmStatusButton.WhyNotGoingAhead].ShowDropDown();
		}

		///<summary>Shows the contact as read with its ETag (the one the window's next update sends).</summary>
		public void ShowContact(CommVersioned<CommContact> commVersioned) {
			_commContact=commVersioned.Value;
			_eTag=commVersioned.ETag;
			CommContact commContact=_commContact;
			TimeZoneInfo timeZoneInfo=_crmUi.Session.TimeZone;
			bool hasName=CrmInboxRows.HasName(commContact);
			string number=CommFormat.FormatPhone(commContact.Phone);
			Text="Contact - "+(hasName ? CommFormat.ContactName(commContact) : number);
			labelName.Text=hasName ? CommFormat.Clean(commContact.DisplayName,200).Trim() : number;
			labelPhoneValue.Text=hasName ? number : "";
			List<string> listFrom=new List<string>();
			if(string.IsNullOrWhiteSpace(commContact.FName) && string.IsNullOrWhiteSpace(commContact.LName) && commContact.PatNum>0
				&& !string.IsNullOrWhiteSpace(commContact.PatientName))
			{
				listFrom.Add("Name from Patient #"+commContact.PatNum!.Value.ToString(CultureInfo.InvariantCulture)+"'s chart");
			}
			if(!hasName && !string.IsNullOrWhiteSpace(commContact.CallerName)) {
				listFrom.Add("Caller ID: "+CommFormat.Clean(commContact.CallerName,100).Trim());
			}
			if(commContact.OtherPhones!=null && commContact.OtherPhones.Count>0) {
				listFrom.Add("Also: "+string.Join(", ",commContact.OtherPhones.Select(CommFormat.FormatPhone)));
			}
			labelNameFrom.Text=string.Join("    ",listFrom);
			ShowCallButton();
			ShowBadges();
			ctrlTextBox.SetTarget(TextTarget(commContact));
			labelInInbox.Text=commContact.OpenInboxReasons==null || commContact.OpenInboxReasons.Count==0 ? ""
				: "In the inbox: "+string.Join(", ",commContact.OpenInboxReasons.Select(CommFormat.InboxReasonText));
			ShowStatusButtons();
			//The patient line and its corrections.
			labelPatientLine.Text=CrmStatusRow.PatientLine(commContact);
			_listCorrections.Clear();
			_listCorrections.AddRange(CrmStatusRow.Corrections(commContact));
			ShowLink(linkCorrection1,_listCorrections.Count>0 ? _listCorrections[0].Text : "");
			ShowLink(linkCorrection2,_listCorrections.Count>1 ? _listCorrections[1].Text : "");
			//Assigned to and Follow up.
			int indexAssigned=0;
			if(commContact.AssignedUserNum>0) {
				int indexUser=_crmUi.ListUsers.FindIndex(x => x.UserNum==commContact.AssignedUserNum!.Value);
				if(indexUser<0) {
					//A user the list does not have (hidden since): shown by name so a save does not unassign by accident.
					_crmUi.ListUsers.Add(new CrmUser(commContact.AssignedUserNum!.Value,_crmUi.FuncUserName(commContact.AssignedUserNum.Value)));
					comboAssigned.Items.Add(_crmUi.ListUsers[_crmUi.ListUsers.Count-1].Name,_crmUi.ListUsers[_crmUi.ListUsers.Count-1]);
					indexUser=_crmUi.ListUsers.Count-1;
				}
				indexAssigned=indexUser+1;
			}
			comboAssigned.SelectedIndex=indexAssigned;
			if(commContact.FollowUpAt==null) {
				textFollowUpDate.Text="";
				textFollowUpTime.Text="";
			}
			else {
				DateTime dateTimeFollowUp=CommFormat.ToPractice(commContact.FollowUpAt.Value,timeZoneInfo);
				textFollowUpDate.Value=dateTimeFollowUp.Date;
				textFollowUpTime.Text=dateTimeFollowUp.ToString("t",CultureInfo.CurrentCulture);
			}
			//The chart.
			linkChart.Text=CrmStatusRow.ChartLine(commContact);
			linkChart.LinkStart=0;
			linkChart.LinkLength=linkChart.Text.Length;
			ShowDetails();
			SetControlsEnabled();
			LayOut();
		}

		private static void ShowLink(WpfControls.UI.LinkLabel linkLabel,string text) {
			linkLabel.Text=text;
			linkLabel.LinkStart=0;
			linkLabel.LinkLength=text.Length;
			linkLabel.Visible=text!="";
		}

		///<summary>Status, Reached, Booked and STOP at the header's right, each a label in token colours with what it means as its tool tip (12.11).</summary>
		private void ShowBadges() {
			CommContact commContact=_commContact;
			TimeZoneInfo timeZoneInfo=_crmUi.Session.TimeZone;
			labelStatusBadge.Text=CommFormat.StatusText(commContact);
			labelStatusBadge.ToolTip=CommFormat.StatusMeaning(commContact.Stage);
			EnumUiColor enumUiColorBack=EnumUiColor.Surface;
			EnumUiColor enumUiColorText=EnumUiColor.Text;
			switch(commContact.Stage) {
				case "New":
				case "Lead":
					enumUiColorBack=EnumUiColor.AccentSubtle;
					enumUiColorText=EnumUiColor.Accent;
					break;
				case "NewPatient":
				case "ExistingPatient":
					enumUiColorText=EnumUiColor.Success;
					break;
				case "Lost":
					enumUiColorBack=EnumUiColor.SurfaceSubtle;
					enumUiColorText=EnumUiColor.TextSecondary;
					break;
				case "Spam":
					enumUiColorBack=EnumUiColor.DangerSubtle;
					break;
			}
			labelStatusBadge.ColorBack=UiTheme.GetColorWpf(enumUiColorBack);
			labelStatusBadge.ColorText=UiTheme.GetColorWpf(enumUiColorText);
			labelReachedBadge.Text=CommFormat.ReachedText(commContact,timeZoneInfo);
			labelReachedBadge.ToolTip="Whether the office has reached them, from its own calls and texts.";
			labelBookedBadge.Text=CommFormat.BookedText(commContact,timeZoneInfo);
			labelBookedBadge.ToolTip="Their visit in Open PMS, from the linked chart.";
			labelStopBadge.Text=commContact.IsNoCallerId ? "" : (commContact.IsOptedOut==null ? "STOP status unknown"
				: (commContact.IsOptedOut==true ? "Replied STOP" : ""));
			labelStopBadge.ToolTip=commContact.IsOptedOut==null ? "The opt-out list could not be read: whether they replied STOP is not known."
				: CommFormat.TextStopTip(_dateTimeStopSince,timeZoneInfo);//CRM-2 (14.8): since when, once read
			labelStopBadge.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			foreach(WpfControls.UI.Label label in new[] { labelReachedBadge,labelBookedBadge,labelStopBadge }) {
				label.ColorBack=UiTheme.GetColorWpf(EnumUiColor.SurfaceSubtle);
			}
		}

		///<summary>The Status buttons the contact offers, the current one pushed, Why showing the reason (12.5.1, item 3).</summary>
		private void ShowStatusButtons() {
			IReadOnlyList<CrmStatusButton> listButtons=CrmStatusRow.Buttons(_commContact);
			CrmStatusButton? crmStatusButtonPushed=CrmStatusRow.Pushed(_commContact.Stage);
			bool canClassify=_crmUi.Session.Permissions.CanClassify;
			foreach(KeyValuePair<CrmStatusButton,ToolBarButton> keyValuePair in _dictStatusButtons) {
				keyValuePair.Value.Visibility=listButtons.Contains(keyValuePair.Key) ? Visibility.Visible : Visibility.Collapsed;
				if(keyValuePair.Key==CrmStatusButton.WhyNotGoingAhead) {
					keyValuePair.Value.Text=CrmStatusRow.ButtonText(keyValuePair.Key,_lostReasonPicked??_commContact.LostReason);
					continue;
				}
				keyValuePair.Value.SetTogglePushed(keyValuePair.Key==crmStatusButtonPushed);
			}
			toolBarStatus.Visibility=canClassify ? Visibility.Visible : Visibility.Collapsed;
		}

		///<summary>The Details column from the contact (12.5.3); How they heard of us is the practice's list when the server serves it.</summary>
		private void ShowDetails() {
			CommContactEdit commContactEdit=CommContactEdit.From(_commContact);
			textFName.Text=commContactEdit.FName;
			textLName.Text=commContactEdit.LName;
			textPreferred.Text=commContactEdit.Preferred;
			textEmail.Text=commContactEdit.Email;
			textBirthdate.Value=commContactEdit.Birthdate==null ? DateTime.MinValue : commContactEdit.Birthdate.Value.ToDateTime(TimeOnly.MinValue);
			comboGender.SelectedIndex=Math.Max(0,comboGender.Items.GetAll<string>().IndexOf(commContactEdit.Gender));
			textAddress.Text=commContactEdit.Address;
			textAddress2.Text=commContactEdit.Address2;
			textCity.Text=commContactEdit.City;
			textState.Text=commContactEdit.State;
			textZip.Text=commContactEdit.Zip;
			textReferral.Text=commContactEdit.ReferralSource;
			CommPracticeSettings? commSettings=_crmUi.SettingsLastRead;
			bool isList=commSettings?.LeadSources!=null;
			comboReferral.Visible=isList;
			textReferral.Visible=!isList;
			if(isList) {
				comboReferral.Items.Clear();
				comboReferral.Items.Add("","");
				foreach(string source in commSettings!.LeadSources!.Select(x => CommFormat.Clean(x,100).Trim()).Where(x => x!="")) {
					comboReferral.Items.Add(source,source);
				}
				string current=commContactEdit.ReferralSource.Trim();
				int index=comboReferral.Items.GetAll<string>().FindIndex(x => string.Equals(x,current,StringComparison.OrdinalIgnoreCase));
				if(index<0 && current!="") {
					//A value not on the list is offered as itself (the API keeps a contact's own value).
					index=comboReferral.Items.Add(current+" (not on the practice's list)",current);
				}
				comboReferral.SelectedIndex=Math.Max(0,index);
			}
			ShowFieldProblems(new List<KeyValuePair<string,string>>(),"");
		}

		///<summary>What can be done now: the permissions, the API answering, the contact for callers with no caller ID (11.1, 12.5).</summary>
		private void SetControlsEnabled() {
			CrmPermissions crmPermissions=_crmUi.Session.Permissions;
			bool canWrite=_crmUi.Session.CanWrite;
			bool isNoCallerId=_commContact.IsNoCallerId;
			bool canEditDetails=canWrite && !isNoCallerId;
			foreach(UIElement uIElement in new UIElement[] { textFName,textLName,textPreferred,textEmail,textBirthdate,comboGender,textAddress,textAddress2,
				textCity,textState,textZip,textReferral,comboReferral })
			{
				uIElement.IsEnabled=canEditDetails;
			}
			butSaveDetails.IsEnabled=canEditDetails;
			foreach(ToolBarButton toolBarButton in _dictStatusButtons.Values) {
				toolBarButton.IsEnabled=canWrite;
			}
			linkCorrection1.IsEnabled=canWrite && crmPermissions.CanClassify;
			linkCorrection2.IsEnabled=canWrite && crmPermissions.CanClassify;
			comboAssigned.IsEnabled=canWrite;
			butSaveAssigned.IsEnabled=canWrite;
			textFollowUpDate.IsEnabled=canWrite;
			textFollowUpTime.IsEnabled=canWrite;
			butSetFollowUp.IsEnabled=canWrite;
			butClearFollowUp.IsEnabled=canWrite;
			butMerge.Visible=crmPermissions.CanMerge && !isNoCallerId;
			butMerge.IsEnabled=canWrite;
			bool isLinked=_commContact.PatNum>0;
			butUnlink.Visible=crmPermissions.CanUnlinkPatient && isLinked;
			butUnlink.IsEnabled=canWrite;
			butAddToOpms.Visible=!isLinked && !isNoCallerId && (crmPermissions.CanLinkPatient || crmPermissions.CanCreatePatient);
			bool canAdd=CrmStatusRow.CanAddToOpenPms(_commContact);
			butAddToOpms.IsEnabled=canWrite && canAdd;
			butAddToOpms.ToolTipText=canAdd ? "Make a chart for them, or link the chart they already have." : CrmStatusRow.TipAddOnlyNewAndLead;
			butSaveNote.IsEnabled=canWrite;
			butPutInInbox.Visible=crmPermissions.CanPutInInbox && !isNoCallerId && _commContact.Stage!="Spam";
			butPutInInbox.IsEnabled=canWrite;
			butPlay.Visible=crmPermissions.CanPlayRecording || crmPermissions.CanPlayVoicemail;
			butStop.Visible=butPlay.Visible;
			butStop.IsEnabled=_commSoundPlayer?.IsPlaying==true;//Stop only while something plays
			butVersions.Visible=crmPermissions.CanSeeNoteHistory;
			butGotNumber.Visible=isNoCallerId && crmPermissions.CanAssignCallNumber;
			butTextPicture.Visible=!isNoCallerId && crmPermissions.CanSeeTextPictures;
			butBoxSave.IsEnabled=canWrite;
			SetStripEnabled();
			if(!_crmUi.Session.IsApiAnswering || _crmUi.Session.State==CrmState.Ended) {
				ShowMessage(_crmUi.Session.State==CrmState.Ended ? _crmUi.Session.MessageEnded
					: "The OpenPMS API is not answering; changes cannot be saved until it is back.",isProblem:true);
			}
		}

		///<summary>The message line (12.5.1, item 2): a problem in Danger, "Saved" in Success; "" for nothing.</summary>
		private void ShowMessage(string text,bool isProblem) {
			labelMessage.Text=text;
			labelMessage.ColorText=UiTheme.GetColorWpf(isProblem ? EnumUiColor.Danger : EnumUiColor.Success);
		}

		///<summary>The header's rows top to bottom, each only when it applies; History and Details under it, History taking the extra width.</summary>
		private void LayOut() {
			double width=gridRoot.ActualWidth>0 ? gridRoot.ActualWidth : Width;
			double height=gridRoot.ActualHeight>0 ? gridRoot.ActualHeight : Height;
			if(double.IsNaN(width) || double.IsNaN(height) || width<=0 || height<=0) {
				return;
			}
			bool isNoCallerId=_commContact.IsNoCallerId;
			//Row 1: who, and the labels at the right.
			labelPhoneValue.Visible=labelPhoneValue.Text!="";
			double xBadge=width-Pad;
			foreach(WpfControls.UI.Label label in new[] { labelStopBadge,labelBookedBadge,labelReachedBadge,labelStatusBadge }) {
				label.Visible=label.Text!="";
				if(!label.Visible) {
					continue;
				}
				label.Width=Math.Ceiling(MeasureText(label.Text,label))+12;
				xBadge-=label.Width;
				Place(label,xBadge,Pad+2,label.Width,FieldHeight);
				xBadge-=Pad;
			}
			double widthName=Math.Min(Math.Ceiling(MeasureText(labelName.Text,labelName))+12,360);
			Place(labelName,Pad,Pad,widthName,Pitch);
			double x=Pad+widthName+Pad;
			if(labelPhoneValue.Visible) {
				labelPhoneValue.Width=Math.Ceiling(MeasureText(labelPhoneValue.Text,labelPhoneValue))+12;
				Place(labelPhoneValue,x,Pad,labelPhoneValue.Width,Pitch);
				x+=labelPhoneValue.Width+Pad;
			}
			butCall.Visible=!isNoCallerId;
			Place(butCall,x,Pad+1.5,butCall.Width,ButtonHeight);
			double y=Pad+Pitch+4;
			//Row 2: where the name came from, other numbers; the open inbox reasons at the right.
			labelNameFrom.Visible=labelNameFrom.Text!="";
			labelInInbox.Visible=labelInInbox.Text!="";
			if(labelNameFrom.Visible || labelInInbox.Visible) {
				double widthInbox=labelInInbox.Visible ? Math.Min(Math.Ceiling(MeasureText(labelInInbox.Text,labelInInbox))+12,width/2) : 0;
				Place(labelInInbox,width-Pad-widthInbox,y,widthInbox,FieldHeight);
				Place(labelNameFrom,Pad,y,Math.Max(0,width-Pad*3-widthInbox),FieldHeight);
				y+=Pitch;
			}
			//Row 3: the message line.
			labelMessage.Visible=labelMessage.Text!="";
			if(labelMessage.Visible) {
				Place(labelMessage,Pad,y,width-Pad*2,FieldHeight);
				y+=Pitch;
			}
			//Row 4: the Status buttons.
			if(toolBarStatus.Visibility==Visibility.Visible) {
				Place(toolBarStatus,Pad,y,Math.Min(width-Pad*2,ToolBarWidth()),25);
				y+=Pitch+2;
			}
			//Row 5: the patient line and its corrections.
			labelPatientLine.Visible=labelPatientLine.Text!="";
			if(labelPatientLine.Visible) {
				double widthLine=Math.Ceiling(MeasureText(labelPatientLine.Text,labelPatientLine))+12;
				Place(labelPatientLine,Pad,y,widthLine,FieldHeight);
				double xLink=Pad+widthLine+Pad;
				foreach(WpfControls.UI.LinkLabel linkLabel in new[] { linkCorrection1,linkCorrection2 }) {
					if(!linkLabel.Visible) {
						continue;
					}
					double widthLink=Math.Ceiling(MeasureTextLink(linkLabel.Text))+12;
					Place(linkLabel,xLink,y,widthLink,FieldHeight);
					xLink+=widthLink+Pad;
				}
				y+=Pitch;
			}
			else {
				linkCorrection1.Visible=false;
				linkCorrection2.Visible=false;
			}
			//Row 6: Assigned to and Follow up, or the no-caller-ID line.
			bool isFollowUpRow=!isNoCallerId;
			foreach(FrameworkElement frameworkElement in new FrameworkElement[] { labelAssigned,comboAssigned,butSaveAssigned,labelFollowUp,textFollowUpDate,
				textFollowUpTime,butSetFollowUp,butClearFollowUp })
			{
				frameworkElement.Visibility=isFollowUpRow ? Visibility.Visible : Visibility.Collapsed;
			}
			labelNoCallerIdFollowUp.Visible=isNoCallerId;
			butClearFollowUp.Visible=isFollowUpRow && _commContact.FollowUpAt!=null;
			labelDue.Visible=isFollowUpRow && _commContact.FollowUpAt!=null && _commContact.FollowUpAt.Value<=_crmUi.FuncNow();
			double xRowEnd=Pad;
			if(isNoCallerId) {
				Place(labelNoCallerIdFollowUp,Pad,y,width-Pad*2,FieldHeight);
				xRowEnd=width;
			}
			else {
				x=Pad;
				foreach(FrameworkElement frameworkElement in new FrameworkElement[] { labelAssigned,comboAssigned,butSaveAssigned,labelFollowUp,textFollowUpDate,
					textFollowUpTime,butSetFollowUp,butClearFollowUp,labelDue })
				{
					if(frameworkElement.Visibility!=Visibility.Visible) {
						continue;
					}
					bool isButton=frameworkElement is WpfControls.UI.Button;
					if(frameworkElement==labelFollowUp) {
						x+=Pad*2;
					}
					Place(frameworkElement,x,isButton ? y-0.5 : y,frameworkElement.Width,isButton ? ButtonHeight : FieldHeight);
					x+=frameworkElement.Width+(frameworkElement is WpfControls.UI.Label ? 6 : Pad);
					xRowEnd=x;
				}
			}
			linkChart.Visible=linkChart.Text!="";
			//TOOLBAR-ROWS (docs/specs/toolbar-rows.md; owner, 2026-12-20: no button alone on a row): without a chart, Add to Open PMS stands at the right
			//end of this row, under the labels at the right of the rows above, where it fits; its own row only where it does not.
			double xAddToOpms=width-Pad-butAddToOpms.Width;
			bool isAddToOpmsInRow=!linkChart.Visible && butAddToOpms.Visible && xAddToOpms>=xRowEnd+Pad*2;
			if(isAddToOpmsInRow) {
				Place(butAddToOpms,xAddToOpms,y-0.5,butAddToOpms.Width,ButtonHeight);
			}
			y+=Pitch;
			//Row 7: the chart.
			bool isChartRow=linkChart.Visible || (butAddToOpms.Visible && !isAddToOpmsInRow);
			if(isChartRow) {
				if(linkChart.Visible) {
					double widthChart=Math.Ceiling(MeasureTextLink(linkChart.Text))+12;
					Place(linkChart,Pad,y,widthChart,FieldHeight);
					Place(butUnlink,Pad+widthChart+Pad,y-0.5,butUnlink.Width,ButtonHeight);
				}
				else {
					Place(butAddToOpms,Pad,y-0.5,butAddToOpms.Width,ButtonHeight);
				}
				y+=Pitch;
			}
			gridHeader.Height=y+4;
			//History on the left, taking the extra width; Details on the right, a fixed column; Close bottom right.
			double yBody=y+4;
			double heightBody=Math.Max(Pitch*6,height-yBody-Pad-ButtonHeight-Pad);
			double widthHistory=Math.Max(300,width-WidthDetails);
			Place(gridHistory,0,yBody,widthHistory,heightBody);
			Place(gridDetails,widthHistory,yBody,WidthDetails,heightBody);
			LayOutHistory(widthHistory,heightBody);
			LayOutDetails();
		}

		private static void Place(FrameworkElement frameworkElement,double x,double y,double width,double height) {
			frameworkElement.HorizontalAlignment=HorizontalAlignment.Left;
			frameworkElement.VerticalAlignment=VerticalAlignment.Top;
			frameworkElement.Margin=new Thickness(x,y,0,0);
			frameworkElement.Width=Math.Max(0,width);
			frameworkElement.Height=Math.Max(0,height);
		}

		///<summary>A label's text width in its own font (so the header's labels and links are as wide as their words).</summary>
		private static double MeasureText(string text,FrameworkElement frameworkElement) {
			System.Windows.Controls.TextBlock textBlock=new System.Windows.Controls.TextBlock { Text=text };
			if(frameworkElement is WpfControls.UI.Label label) {
				textBlock.FontSize=label.FontSize;
				textBlock.FontFamily=label.FontFamily;
				textBlock.FontWeight=label.IsBold ? FontWeights.Bold : FontWeights.Normal;
			}
			textBlock.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
			return textBlock.DesiredSize.Width;
		}

		private double MeasureTextLink(string text) {
			return MeasureText(text,labelPatientLine);
		}

		private double ToolBarWidth() {
			double width=0;
			foreach(UIElement uIElement in toolBarStatus.stackPanel.Children) {
				if(uIElement.Visibility!=Visibility.Visible) {
					continue;
				}
				uIElement.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
				width+=uIElement.DesiredSize.Width;
			}
			return width+4;
		}

		private void gridRoot_SizeChanged(object sender,SizeChangedEventArgs e) {
			LayOut();
		}
		#endregion The header

		#region Status, assigned, follow up, the chart
		private void ToolBarButtonStatus_Click(object? sender,EventArgs e) {
			if(!(sender is ToolBarButton toolBarButton)) {
				return;
			}
			CrmStatusButton crmStatusButton=(CrmStatusButton)toolBarButton.Tag;
			CrmStatusPress crmStatusPress=CrmStatusRow.Press(crmStatusButton,_commContact,_lostReasonPicked);
			if(crmStatusPress.Problem!="") {
				ShowStatusButtons();//the toggle it flipped goes back
				ShowMessage(crmStatusPress.Problem,isProblem:true);
				LayOut();
				if(crmStatusPress.Problem==CrmStatusRow.MessagePickWhy) {
					ShowReasons();
				}
				return;
			}
			Classify(crmStatusPress,toolBarButton);
		}

		private void MenuItemReason_Click(object sender,RoutedEventArgs e) {
			if(!(sender is WpfControls.UI.MenuItem menuItem) || !(menuItem.Tag is string reason)) {
				return;
			}
			_lostReasonPicked=reason;
			ShowStatusButtons();
			LayOut();
			//A new reason picked while Not going ahead is pushed is applied (12.5.1).
			CrmStatusPress? crmStatusPress=CrmStatusRow.PickReason(_commContact,reason);
			if(crmStatusPress!=null) {
				Classify(crmStatusPress,_dictStatusButtons[CrmStatusButton.NotGoingAhead]);
			}
			else if(labelMessage.Text==CrmStatusRow.MessagePickWhy) {
				ShowMessage("",isProblem:false);
				LayOut();
			}
		}

		private void linkCorrection_LinkClicked(object? sender,EventArgs e) {
			int index=ReferenceEquals(sender,linkCorrection1) ? 0 : 1;
			if(index>=_listCorrections.Count || !_crmUi.Session.CanWrite) {
				return;
			}
			Classify(CrmStatusRow.Correct(_listCorrections[index]),null);
		}

		///<summary>Sorts the contact at once (classifyCommContact); the keyboard stays on the pushed button.</summary>
		private async void Classify(CrmStatusPress crmStatusPress,ToolBarButton? toolBarButtonFocus) {
			try {
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,
					() => _crmUi.Client.Classify(_contactNum,crmStatusPress.Stage,crmStatusPress.LostReason,crmStatusPress.IsCorrection));
				if(commVersioned.ETag=="") {
					await ReadContactAgainAsync();
				}
				else {
					ShowContact(commVersioned);
				}
				_lostReasonPicked=null;
				ShowStatusButtons();
				ShowMessage("",isProblem:false);
				LayOut();
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				ShowStatusButtons();
				ShowMessage(CrmUi.GetMessage(ex),isProblem:true);
				LayOut();
				return;
			}
			toolBarButtonFocus?.Focus();
			_crmUi.RaiseContactChanged();
			await RefreshHistoryAsync();
		}

		private void butSaveAssigned_Click(object? sender,EventArgs e) {
			long? assigned=comboAssigned.SelectedIndex<=0 ? (long?)null : comboAssigned.GetSelected<CrmUser>().UserNum;
			CommContactUpdate? commContactUpdate=CrmContactUpdates.Assigned(_commContact,assigned);
			if(commContactUpdate==null) {
				ShowMessage("Nothing was changed.",isProblem:false);
				LayOut();
				return;
			}
			SaveOneField(commContactUpdate);
		}

		private void butSetFollowUp_Click(object? sender,EventArgs e) {
			DateTimeOffset? dateTimeOffset=ReadFollowUp(out string problem);
			if(problem!="") {
				ShowMessage(problem,isProblem:true);
				LayOut();
				return;
			}
			if(dateTimeOffset==null) {
				ShowMessage("Enter the follow-up's date.",isProblem:true);
				LayOut();
				return;
			}
			CommContactUpdate? commContactUpdate=CrmContactUpdates.FollowUp(dateTimeOffset,_crmUi.FuncNow(),out string problemRange);
			if(commContactUpdate==null) {
				ShowMessage(problemRange,isProblem:true);
				LayOut();
				return;
			}
			SaveOneField(commContactUpdate);
		}

		private void butClearFollowUp_Click(object? sender,EventArgs e) {
			SaveOneField(CrmContactUpdates.FollowUp(null,_crmUi.FuncNow(),out _)!);
		}

		///<summary>The follow-up typed, in the practice's time zone (9:00 AM without a time); null for none.</summary>
		private DateTimeOffset? ReadFollowUp(out string problem) {
			problem="";
			if(!textFollowUpDate.IsValid() || !textFollowUpTime.IsValid()) {
				problem="Fix the date or time that is not valid.";
				return null;
			}
			if(textFollowUpDate.Value==DateTime.MinValue) {
				return null;
			}
			TimeSpan timeSpan=TimeSpan.FromHours(9);
			if(textFollowUpTime.Text.Trim()!="") {
				if(!DateTime.TryParse(textFollowUpTime.Text.Trim(),CultureInfo.CurrentCulture,DateTimeStyles.None,out DateTime dateTimeTime)) {
					problem="The follow-up's time cannot be read.";
					return null;
				}
				timeSpan=dateTimeTime.TimeOfDay;
			}
			return CommFormat.FromPractice(textFollowUpDate.Value.Date+timeSpan,_crmUi.Session.TimeZone);
		}

		///<summary>Assigned to and Follow up each save at once on their own (updateCommContact with that field only and the window's ETag), not with the
		///details: the website saves them apart (12.5.1, item 5).</summary>
		private async void SaveOneField(CommContactUpdate commContactUpdate) {
			try {
				string eTag=_eTag;
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.UpdateContact(_contactNum,commContactUpdate,eTag));
				//The details typed and not saved stay as typed.
				CommContactEdit? commContactEditTyped=ReadDetails();
				ShowContact(commVersioned);
				if(commContactEditTyped!=null) {
					SetDetails(commContactEditTyped);
				}
				ShowMessage("Saved",isProblem:false);
				LayOut();
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				ShowMessage(CrmUi.GetMessage(ex),isProblem:true);
				LayOut();
				return;
			}
			_crmUi.RaiseContactChanged();
		}

		private void linkChart_LinkClicked(object? sender,EventArgs e) {
			if(_commContact.PatNum>0) {
				_crmUi.ActionOpenPatient(_commContact.PatNum!.Value);
			}
		}

		private async void butUnlink_Click(object? sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Unlink this contact from its chart? The chart will not be matched to it again automatically.")) {
				return;
			}
			try {
				string eTag=_eTag;
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.UnlinkPatient(_contactNum,eTag));
				ShowContact(commVersioned);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				return;
			}
			_crmUi.RaiseContactChanged();
		}

		///<summary>Add to Open PMS... (12.6): one window with the new chart, the charts that may be them, and Create a new chart.</summary>
		private async void butAddToOpms_Click(object? sender,EventArgs e) {
			FrmCrmPatientMatch frmCrmPatientMatch=new FrmCrmPatientMatch(_crmUi,_commContact,_eTag);
			frmCrmPatientMatch.ShowDialog();
			if(!frmCrmPatientMatch.IsDialogOK) {
				return;
			}
			await ReadContactAgainAsync();
			_crmUi.RaiseContactChanged();
			if(frmCrmPatientMatch.IsEmailLeftOut) {
				MsgBox.Show("The chart was made. The email was left off the new chart because another patient's chart has it.");
			}
			_crmUi.ActionOpenPatient(frmCrmPatientMatch.PatNumResult);
		}

		private void butCall_Click(object? sender,EventArgs e) {
			//CRM-3c: the softphone dials the contact's number (the chart's patient with it, when linked).
			IClickToCallDialer? clickToCallDialer=_crmUi.ClickToCallDialer;
			if(clickToCallDialer!=null && clickToCallDialer.State!=ClickToCallState.Absent) {
				clickToCallDialer.Dial(GetCallTarget(),nameof(FrmCrmContact));
				return;
			}
			//The seam of 11.2 (FuncCall), for a host without click to call.
			if(_crmUi.FuncCall!=null && !string.IsNullOrEmpty(_commContact.Phone)) {
				_crmUi.FuncCall(_commContact.Phone!);
			}
		}

		private CallTarget GetCallTarget() {
			return new CallTarget(CallKind.Contact,_commContact.Phone,_commContact.PatNum??0);
		}

		///<summary>CRM-3c (docs/specs/click-to-call.md, section 3): the Call button as CRM-1 left it while this workstation's softphone is off;
		///disabled with the reason while it is not registered or the contact has no number that can be called; enabled when ready.</summary>
		private void ShowCallButton() {
			IClickToCallDialer? clickToCallDialer=_crmUi.ClickToCallDialer;
			if(clickToCallDialer==null || clickToCallDialer.State==ClickToCallState.Absent) {
				butCall.IsEnabled=_crmUi.FuncCall!=null;
				butCall.ToolTipText=_crmUi.FuncCall==null ? "Calling comes with the softphone." : "Call this number.";
				return;
			}
			CallTarget callTarget=GetCallTarget();
			butCall.IsEnabled=clickToCallDialer.State==ClickToCallState.Ready && callTarget.IsValid;
			butCall.ToolTipText=ClickToCallTexts.GetToolTip(clickToCallDialer.State,callTarget,hasKey:false);
		}

		private void ClickToCallDialer_StateChanged(object? sender,EventArgs e) {
			if(!Dispatcher.CheckAccess()) {
				Dispatcher.InvokeAsync(ShowCallButton);
				return;
			}
			ShowCallButton();
		}

		///<summary>Reads the contact again (after an action whose answer has no ETag).</summary>
		private async System.Threading.Tasks.Task ReadContactAgainAsync() {
			try {
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.GetContact(_contactNum));
				ShowContact(commVersioned);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}
		#endregion Status, assigned, follow up, the chart

		#region Details (12.5.3)
		///<summary>The Details column's fields as typed, over the contact as read (Assigned to and Follow up are saved apart and not sent with them); null
		///when the date of birth cannot be read.</summary>
		private CommContactEdit? ReadDetails() {
			if(!textBirthdate.IsValid()) {
				return null;
			}
			CommContactEdit commContactEdit=CommContactEdit.From(_commContact);
			commContactEdit.FName=textFName.Text;
			commContactEdit.LName=textLName.Text;
			commContactEdit.Preferred=textPreferred.Text;
			commContactEdit.Email=textEmail.Text;
			commContactEdit.Birthdate=textBirthdate.Value==DateTime.MinValue ? (DateOnly?)null : DateOnly.FromDateTime(textBirthdate.Value);
			commContactEdit.Gender=comboGender.SelectedIndex<0 ? "" : comboGender.GetSelected<string>();
			commContactEdit.Address=textAddress.Text;
			commContactEdit.Address2=textAddress2.Text;
			commContactEdit.City=textCity.Text;
			commContactEdit.State=textState.Text;
			commContactEdit.Zip=textZip.Text;
			commContactEdit.ReferralSource=comboReferral.Visible ? (comboReferral.SelectedIndex<0 ? "" : comboReferral.GetSelected<string>()) : textReferral.Text;
			return commContactEdit;
		}

		private void SetDetails(CommContactEdit commContactEdit) {
			textFName.Text=commContactEdit.FName;
			textLName.Text=commContactEdit.LName;
			textPreferred.Text=commContactEdit.Preferred;
			textEmail.Text=commContactEdit.Email;
			textBirthdate.Value=commContactEdit.Birthdate==null ? DateTime.MinValue : commContactEdit.Birthdate.Value.ToDateTime(TimeOnly.MinValue);
			comboGender.SelectedIndex=Math.Max(0,comboGender.Items.GetAll<string>().IndexOf(commContactEdit.Gender));
			textAddress.Text=commContactEdit.Address;
			textAddress2.Text=commContactEdit.Address2;
			textCity.Text=commContactEdit.City;
			textState.Text=commContactEdit.State;
			textZip.Text=commContactEdit.Zip;
			textReferral.Text=commContactEdit.ReferralSource;
			if(comboReferral.Visible) {
				int index=comboReferral.Items.GetAll<string>().FindIndex(x => string.Equals(x,commContactEdit.ReferralSource.Trim(),StringComparison.OrdinalIgnoreCase));
				comboReferral.SelectedIndex=Math.Max(0,index);
			}
		}

		///<summary>A note typed in the note box, or in the box under the History: a new one, or one that was changed.</summary>
		public bool HasUnsavedNote() {
			return textNote.Text.Trim()!=""
				|| ((_crmHistoryBox==CrmHistoryBox.AddNote || _crmHistoryBox==CrmHistoryBox.EditNote) && textBox.Text.Trim()!=_textNoteBox.Trim());
		}

		///<summary>Whether the details have edits not saved.</summary>
		private bool HasUnsavedEdits() {
			if(_commContact.IsNoCallerId) {
				return false;
			}
			CommContactEdit? commContactEdit=ReadDetails();
			return commContactEdit==null || commContactEdit.BuildUpdate(_commContact).CountFieldsSent()>0;
		}

		private static readonly Dictionary<string,string> _dictFieldLabels=new Dictionary<string,string> {
			{ "FName","labelFName" },{ "LName","labelLName" },{ "Preferred","labelPreferred" },{ "Email","labelEmail" },{ "Birthdate","labelBirthdate" },
			{ "Gender","labelGender" },{ "Address","labelAddress" },{ "Address2","labelAddress2" },{ "City","labelCity" },{ "State","labelState" },
			{ "Zip","labelZip" },{ "ReferralSource","labelReferral" } };

		///<summary>"Fix the fields marked above." with each refused field's reason, and its label marked in Danger; "" and none to clear them.</summary>
		private void ShowFieldProblems(List<KeyValuePair<string,string>> listProblems,string otherProblem) {
			foreach(KeyValuePair<string,string> keyValuePair in _dictFieldLabels) {
				if(FindName(keyValuePair.Value) is WpfControls.UI.Label label) {
					label.ColorText=UiTheme.GetColorWpf(listProblems.Any(x => x.Key==keyValuePair.Key) ? EnumUiColor.Danger : EnumUiColor.Text);
				}
			}
			List<string> listLines=new List<string>();
			if(listProblems.Count>0) {
				listLines.Add("Fix the fields marked above.");
				listLines.AddRange(listProblems.Select(x => x.Value));
			}
			if(otherProblem!="") {
				listLines.Add(otherProblem);
			}
			labelDetailsProblems.Text=string.Join("\r\n",listLines);
			labelDetailsProblems.Visible=listLines.Count>0;
		}

		private async void butSaveDetails_Click(object? sender,EventArgs e) {
			labelSaved.Text="";
			CommContactEdit? commContactEdit=ReadDetails();
			if(commContactEdit==null) {
				ShowFieldProblems(new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("Birthdate","The date of birth cannot be read.") },"");
				return;
			}
			DateTimeOffset now=_crmUi.FuncNow();
			DateOnly today=DateOnly.FromDateTime(CommFormat.ToPractice(now,_crmUi.Session.TimeZone));
			List<KeyValuePair<string,string>> listProblems=commContactEdit.GetFieldProblems(_commContact,now,today);
			if(listProblems.Count>0) {
				ShowFieldProblems(listProblems,"");
				return;
			}
			CommContactUpdate commContactUpdate=commContactEdit.BuildUpdate(_commContact);
			if(commContactUpdate.CountFieldsSent()==0) {
				ShowFieldProblems(new List<KeyValuePair<string,string>>(),"");
				labelSaved.Text="Nothing was changed.";
				return;
			}
			try {
				string eTag=_eTag;
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.UpdateContact(_contactNum,commContactUpdate,eTag));
				ShowContact(commVersioned);
				labelSaved.Text="Saved";
				labelSaved.ColorText=UiTheme.GetColorWpf(EnumUiColor.Success);
			}
			catch(ApiException ex) when(ex.FieldErrors.Count>0) {
				//The API's own reasons, under the fields it refused (11.6).
				ShowFieldProblems(ex.FieldErrors.Select(x => new KeyValuePair<string,string>(x.Field??"",
					CommFormat.Clean(x.Message,200))).ToList(),"");
				return;
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				ShowFieldProblems(new List<KeyValuePair<string,string>>(),CrmUi.GetMessage(ex));
				return;
			}
			_crmUi.RaiseContactChanged();
		}

		private async void butMerge_Click(object? sender,EventArgs e) {
			FrmCrmContactPick frmCrmContactPick=new FrmCrmContactPick(_crmUi,_commContact);
			frmCrmContactPick.ShowDialog();
			if(!frmCrmContactPick.IsDialogOK || frmCrmContactPick.ContactPicked==null) {
				return;
			}
			CommContact commContactFrom=frmCrmContactPick.ContactPicked;
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Merge "+CommFormat.ContactName(commContactFrom)+" ("+CommFormat.FormatPhone(commContactFrom.Phone)
				+") into "+CommFormat.ContactName(_commContact)+"? The other contact is removed; its history moves here.")) {
				return;
			}
			try {
				string eTag=_eTag;
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.Merge(_contactNum,commContactFrom.ContactNum,eTag));
				ShowContact(commVersioned);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				return;
			}
			_crmUi.CloseMerged(commContactFrom.ContactNum);
			_crmUi.RaiseContactChanged();
			await RefreshHistoryAsync();
		}

		///<summary>The Details column: the fields, or the line for the contact for callers with no caller ID.</summary>
		private void LayOutDetails() {
			bool isNoCallerId=_commContact.IsNoCallerId;
			foreach(UIElement uIElement in gridDetails.Children) {
				if(uIElement==labelDetails || uIElement==labelNoCallerIdDetails) {
					continue;
				}
				if(isNoCallerId) {
					uIElement.Visibility=Visibility.Collapsed;
				}
				else if(uIElement==labelDetailsProblems) {
					uIElement.Visibility=labelDetailsProblems.Text=="" ? Visibility.Collapsed : Visibility.Visible;
				}
				else if(uIElement==comboReferral) {
					uIElement.Visibility=_crmUi.SettingsLastRead?.LeadSources!=null ? Visibility.Visible : Visibility.Collapsed;
				}
				else if(uIElement==textReferral) {
					uIElement.Visibility=_crmUi.SettingsLastRead?.LeadSources!=null ? Visibility.Collapsed : Visibility.Visible;
				}
				else if(uIElement==butMerge) {
					uIElement.Visibility=_crmUi.Session.Permissions.CanMerge ? Visibility.Visible : Visibility.Collapsed;
				}
				else {
					uIElement.Visibility=Visibility.Visible;
				}
			}
			labelNoCallerIdDetails.Visible=isNoCallerId;
			labelDetailsProblems.Height=Math.Max(FieldHeight,gridDetails.Height-labelDetailsProblems.Margin.Top-Pad);
		}
		#endregion Details

		#region History (12.5.2)
		private void FillEntryColumns() {
			gridEntries.BeginUpdate();
			gridEntries.Columns.Clear();
			gridEntries.Columns.Add(new GridColumn("What",80));
			gridEntries.Columns.Add(new GridColumn("",300) { IsWidthDynamic=true });
			gridEntries.Columns.Add(new GridColumn("When",130));
			gridEntries.WrapText=true;
			gridEntries.EndUpdate();
		}

		///<summary>Shows a page of entries, newest first, with notes under their call or text (also called by the gallery).</summary>
		public void ShowHistory(List<CommTimelineEntry> listEntries,int offset) {
			_listEntries=listEntries;
			object? tagSelected=gridEntries.GetSelectedIndex()<0 ? null : gridEntries.SelectedTag<CommTimelineRow>();
			string keySelected=tagSelected is CommTimelineRow commTimelineRowSelected && commTimelineRowSelected.Entry!=null
				? CommTimelineRow.KeyOf(commTimelineRowSelected.Entry)+"|"+(commTimelineRowSelected.Note?.NoteNum??0) : "";
			CommTimelineEntry? commTimelineEntryWaiting=CrmLiveCalls.GetCallWaitingForNote(_commContact,listEntries);
			gridEntries.BeginUpdate();
			gridEntries.ListGridRows.Clear();
			//CRM-2 (14.6): the texts read drawn with the entries, as conversations.
			foreach(CommTimelineRow commTimelineRow in CrmTextRows.Build(listEntries,_listTexts,_crmUi.Session.TimeZone,_crmUi.FuncUserName,ServerNow(),
				offset==0,commTimelineEntryWaiting))
			{
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(commTimelineRow.What);
				//The WPF grid draws no note rows: a note's header and its text are the line, indented under its call or text.
				gridRow.Cells.Add(commTimelineRow.IsNote ? "      "+commTimelineRow.Text+": "+commTimelineRow.NoteText : commTimelineRow.Text);
				gridRow.Cells.Add(commTimelineRow.When);
				if(commTimelineRow.IsNote) {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
				}
				if(commTimelineRow.IsDanger) {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
				}
				gridRow.Tag=commTimelineRow;
				gridEntries.ListGridRows.Add(gridRow);
			}
			gridEntries.EndUpdate();
			int indexSelected=gridEntries.ListGridRows.FindIndex(x => x.Tag is CommTimelineRow commTimelineRow && commTimelineRow.Entry!=null
				&& CommTimelineRow.KeyOf(commTimelineRow.Entry)+"|"+(commTimelineRow.Note?.NoteNum??0)==keySelected);
			if(indexSelected>=0) {
				gridEntries.SetSelected(indexSelected);
			}
			CrmEmpty crmEmpty=CrmEmptyState.History();
			bool isEmpty=listEntries.Count==0 && offset==0 && gridEntries.ListGridRows.Count==0;
			gridEntries.Visible=!isEmpty;
			labelHistoryEmpty.Visible=isEmpty;
			labelHistoryEmpty.Text=crmEmpty.Title;
			labelHistoryPage.Text=_crmPagerHistory.RangeText(listEntries.Count);
			butHistoryPrevious.IsEnabled=_crmPagerHistory.HasPrevious;
			butHistoryNext.IsEnabled=_crmPagerHistory.HasNext;
			ShowCallBar();
			SetStripEnabled();
		}

		///<summary>The call bar (12.5.2, item 2), only when it applies.</summary>
		private void ShowCallBar() {
			labelCallBar.Text=CrmLiveCalls.CallBar(_commContact,_commLiveCallList,_listEntries,_crmUi.Session.TimeZone);
			labelCallBar.Visible=labelCallBar.Text!="";
			LayOut();
		}

		///<summary>For the gallery: the calls going on now, as read.</summary>
		public void ShowLive(CommLiveCallList? commLiveCallList) {
			_commLiveCallList=commLiveCallList;
			ShowCallBar();
		}

		///<summary>For the gallery: selects a row of the entries, as a click does.</summary>
		public void SelectHistoryRow(int index) {
			if(index>=0 && index<gridEntries.ListGridRows.Count) {
				gridEntries.SetSelected(index);
				SetStripEnabled();
			}
		}

		private void SelectEntry(CommTimelineEntry commTimelineEntry) {
			int index=gridEntries.ListGridRows.FindIndex(x => x.Tag is CommTimelineRow commTimelineRow && ReferenceEquals(commTimelineRow.Entry,commTimelineEntry)
				&& !commTimelineRow.IsNote);
			if(index>=0) {
				gridEntries.SetSelected(index);
				SetStripEnabled();
			}
		}

		private CommTimelineRow? GetSelectedRow() {
			return gridEntries.GetSelectedIndex()<0 ? null : gridEntries.SelectedTag<CommTimelineRow>();
		}

		///<summary>The note a row is: a note under a call or text, or a Note entry; 0 for none.</summary>
		private static long NoteNumOf(CommTimelineRow? commTimelineRow,out long authorUserNum,out bool isEdited) {
			authorUserNum=0;
			isEdited=false;
			if(commTimelineRow?.Note!=null) {
				authorUserNum=commTimelineRow.Note.AuthorUserNum;
				isEdited=commTimelineRow.Note.RevisionCount>0 || commTimelineRow.Note.DateTimeModified!=null;
				return commTimelineRow.Note.NoteNum;
			}
			if(commTimelineRow?.Entry?.Kind=="Note" && commTimelineRow.Entry.Key>0) {
				authorUserNum=commTimelineRow.Entry.UserNum??0;
				isEdited=true;//the entry does not say: Earlier versions reads them and says when there are none
				return commTimelineRow.Entry.Key.Value;
			}
			return 0;
		}

		///<summary>The strip's buttons for the selected entry (12.5.2, item 5).</summary>
		private void SetStripEnabled() {
			CommTimelineRow? commTimelineRow=GetSelectedRow();
			CommTimelineEntry? commTimelineEntry=commTimelineRow?.Entry;
			bool canWrite=_crmUi.Session.CanWrite;
			bool isCallOrText=commTimelineEntry!=null && (commTimelineEntry.Kind=="Call" || commTimelineEntry.Kind=="Text") && commTimelineEntry.Key>0;
			butAddCallNote.IsEnabled=canWrite && isCallOrText;
			long noteNum=NoteNumOf(commTimelineRow,out long authorUserNum,out bool isEdited);
			butEdit.IsEnabled=canWrite && noteNum>0 && _crmUi.Session.Permissions.CanEditNote(authorUserNum,_crmUi.Session.UserNum);
			butVersions.IsEnabled=noteNum>0 && isEdited;
			bool isPlayable=commTimelineEntry!=null && (commTimelineEntry.Kind=="Call" || commTimelineEntry.Kind=="Voicemail") && commTimelineEntry.Key>0;
			butPlay.IsEnabled=isPlayable;
			butGotNumber.IsEnabled=canWrite && commTimelineEntry?.Kind=="Call" && commTimelineEntry.Key>0 && _commContact.IsNoCallerId;
			//CRM-2: a text's pictures (14.6).
			butTextPicture.IsEnabled=commTimelineRow?.TextMessage?.Media?.Count>0 && !commTimelineRow.IsNote;
		}

		private void GridEntries_CellDoubleClick() {
			//A double-click on a text with pictures shows them (14.6); on a note, Edit.
			CommTimelineRow? commTimelineRow=GetSelectedRow();
			if(commTimelineRow?.TextMessage?.Media?.Count>0 && !commTimelineRow.IsNote) {
				butTextPicture_Click(this,EventArgs.Empty);
				return;
			}
			butEdit_Click(this,EventArgs.Empty);
		}

		private void butTextPicture_Click(object? sender,EventArgs e) {
			CommText? commText=GetSelectedRow()?.TextMessage;
			if(commText?.Media==null || commText.Media.Count==0 || !_crmUi.Session.Permissions.CanSeeTextPictures) {
				return;
			}
			FrmCrmTextPicture frmCrmTextPicture=new FrmCrmTextPicture(_crmUi,commText,_commContact.PatNum>0 ? _commContact.PatNum : null);
			frmCrmTextPicture.Show();
		}

		///<summary>History's parts top to bottom (12.5.2): the title, the call bar, Add a note and its buttons, the entries, the strip with Previous and
		///Next at its right, and the box's band (kept under the strip, so opening the box moves nothing).</summary>
		private void LayOutHistory(double width,double height) {
			double widthInner=width-Pad*2;
			double y=0;
			//CRM-2 (14.3): the Send a text band above the title History; its height is the same in every state,
			//and grows with the window. It shares the column with the entries: not the title, Add a note and the strip.
			double heightBars=(labelCallBar.Visible ? Pitch : 0)+(labelTextsHidden.Text!="" ? Pitch : 0);
			double heightBand=ctrlTextBox.GetBandHeight(height-4-Pitch-heightBars-40-Pad-Pad-ButtonHeight);
			Place(ctrlTextBox,0,y,width,heightBand);
			if(heightBand>0) {
				y+=heightBand+4;
			}
			Place(labelHistory,Pad,y,200,FieldHeight);
			Place(ctrlSoundPlace,Math.Max(Pad+200,width-Pad-ctrlSoundPlace.Width),y,ctrlSoundPlace.Width,ButtonHeight);
			y+=Pitch;
			if(labelCallBar.Visible) {
				Place(labelCallBar,Pad,y,widthInner,FieldHeight);
				y+=Pitch;
			}
			labelTextsHidden.Visible=labelTextsHidden.Text!="";
			if(labelTextsHidden.Visible) {
				Place(labelTextsHidden,Pad,y,widthInner,FieldHeight);
				y+=Pitch;
			}
			if(heightBand>0) {
				//With the band, Add a note is two lines high (it scrolls past them) with Save note and Put in inbox beside it, so the entries keep their
				//rows at the window's smallest size (14.14).
				double widthButtons=butSaveNote.Width+(butPutInInbox.Visible ? Pad+butPutInInbox.Width : 0);
				Place(textNote,Pad,y,Math.Max(80,widthInner-widthButtons-Pad),40);
				double xButton=width-Pad-widthButtons;
				Place(butSaveNote,xButton,y,butSaveNote.Width,ButtonHeight);
				Place(butPutInInbox,xButton+butSaveNote.Width+Pad,y,butPutInInbox.Width,ButtonHeight);
				y+=40+Pad;
			}
			else {
				//TOOLBAR-ROWS: Save note and Put in inbox beside the note, as with the band, not on a row of their own under it.
				double widthButtons=butSaveNote.Width+(butPutInInbox.Visible ? Pad+butPutInInbox.Width : 0);
				Place(textNote,Pad,y,Math.Max(80,widthInner-widthButtons-Pad),57);
				double xButton=width-Pad-widthButtons;
				Place(butSaveNote,xButton,y,butSaveNote.Width,ButtonHeight);
				Place(butPutInInbox,xButton+butSaveNote.Width+Pad,y,butPutInInbox.Width,ButtonHeight);
				y+=57+Pad;
			}
			//CRM-2 review: the entries are History's fill row and the strip sits at the column's foot, one grid gap above Close. The box in place
			//opens between the entries and the strip, taking its height from the entries, so the strip's buttons never move under the pointer.
			double heightBox=Pitch+18;
			double yStrip=height-ButtonHeight;
			bool isBoxOpen=_crmHistoryBox!=CrmHistoryBox.None;
			double yBox=yStrip-Pad-heightBox;
			double yEntriesEnd=isBoxOpen ? yBox-Pad : yStrip-Pad;
			Place(gridEntries,Pad,y,widthInner,Math.Max(FieldHeight*3,yEntriesEnd-y));
			Place(labelHistoryEmpty,Pad,y,widthInner,FieldHeight);
			double x=Pad;
			foreach(WpfControls.UI.Button button in new[] { butAddCallNote,butEdit,butVersions,butPlay,butStop,butTextPicture,butGotNumber }) {
				if(!button.Visible) {
					continue;
				}
				Place(button,x,yStrip,button.Width,ButtonHeight);
				x+=button.Width+Pad;
			}
			//Previous and Next at the right; the page's range between them only where there is room (CRM-2 added Picture to the strip).
			double widthPagingFull=butHistoryPrevious.Width+6+labelHistoryPage.Width+6+butHistoryNext.Width;
			bool isRangeShown=width-Pad-widthPagingFull>=x;
			double xPaging=width-Pad-butHistoryNext.Width;
			Place(butHistoryNext,xPaging,yStrip,butHistoryNext.Width,ButtonHeight);
			if(isRangeShown) {
				xPaging-=labelHistoryPage.Width+6;
				Place(labelHistoryPage,xPaging,yStrip,labelHistoryPage.Width,ButtonHeight);
			}
			xPaging-=butHistoryPrevious.Width+6;
			Place(butHistoryPrevious,xPaging,yStrip,butHistoryPrevious.Width,ButtonHeight);
			bool isPagingShown=xPaging>=x;
			butHistoryPrevious.Visible=isPagingShown;
			labelHistoryPage.Visible=isPagingShown && isRangeShown;
			butHistoryNext.Visible=isPagingShown;
			bool isOpen=_crmHistoryBox!=CrmHistoryBox.None;
			labelBox.Visible=isOpen;
			textBox.Visible=isOpen;
			butBoxSave.Visible=isOpen;
			labelBoxProblem.Visible=isOpen && labelBoxProblem.Text!="";
			double widthLabel=Math.Min(220,Math.Ceiling(MeasureText(labelBox.Text,labelBox))+12);
			Place(labelBox,Pad,yBox,widthLabel,FieldHeight);
			double widthButton=Math.Ceiling(MeasureText(butBoxSave.Text,labelBox))+24;
			butBoxSave.Width=Math.Max(80,widthButton);
			double widthText=Math.Max(80,width-Pad*2-widthLabel-6-Pad-butBoxSave.Width);
			Place(textBox,Pad+widthLabel+6,yBox,widthText,FieldHeight);
			Place(butBoxSave,Pad+widthLabel+6+widthText+Pad,yBox-0.5,butBoxSave.Width,ButtonHeight);
			Place(labelBoxProblem,Pad+widthLabel+6,yBox+Pitch,Math.Max(0,width-Pad*2-widthLabel-6),18);
		}

		///<summary>Save note: on the call going on now, else on the answered call waiting for its note, else on the contact (12.5.2, item 3).</summary>
		private void butSaveNote_Click(object? sender,EventArgs e) {
			long? callNum=_commLiveCallList?.Items.FirstOrDefault(x => x.ContactNum==_contactNum)?.CallNum;
			callNum??=CrmLiveCalls.GetCallWaitingForNote(_commContact,_listEntries)?.Key;
			SaveNewNote(textNote.Text,callNum,null,isPutInInbox:false,isFromNoteBox:true);
		}

		private void butPutInInbox_Click(object? sender,EventArgs e) {
			SaveNewNote(textNote.Text,null,null,isPutInInbox:true,isFromNoteBox:true);
		}

		private async void SaveNewNote(string text,long? callNum,long? textNum,bool isPutInInbox,bool isFromNoteBox) {
			string body=text.Trim();
			if(body=="") {
				ShowNoteProblem("Write the note first.",isFromNoteBox);
				return;
			}
			if(body.Length>MaxNote) {
				ShowNoteProblem("A note is at most "+MaxNote.ToString(CultureInfo.CurrentCulture)+" characters.",isFromNoteBox);
				return;
			}
			CommNote commNote;
			long patNum=_commContact.PatNum??0;
			try {
				commNote=await CrmUi.RunAsync(this,() => _crmUi.Client.CreateNote(_contactNum,body,isPutInInbox,callNum,textNum,patNum));
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				ShowNoteProblem(CrmUi.GetMessage(ex),isFromNoteBox);
				return;
			}
			if(isFromNoteBox) {
				textNote.Text="";
				ShowMessage(isPutInInbox ? "Saved and put in the inbox" : "Saved",isProblem:false);
			}
			else {
				CloseBox();
			}
			_crmUi.RaiseContactChanged();
			await RefreshHistoryAsync();
			if(isPutInInbox || callNum!=null) {
				await ReadContactAgainQuietlyAsync();//its open inbox reasons changed
			}
			//The keyboard goes to the note saved.
			int index=gridEntries.ListGridRows.FindIndex(x => x.Tag is CommTimelineRow commTimelineRow
				&& (commTimelineRow.Note?.NoteNum==commNote.NoteNum || (commTimelineRow.Entry?.Kind=="Note" && commTimelineRow.Entry.Key==commNote.NoteNum)));
			if(index>=0) {
				gridEntries.SetSelected(index);
				gridEntries.Focus();
			}
		}

		private void ShowNoteProblem(string problem,bool isFromNoteBox) {
			if(isFromNoteBox) {
				ShowMessage(problem,isProblem:true);
				LayOut();
				return;
			}
			labelBoxProblem.Text=problem;
			LayOut();
		}

		private async System.Threading.Tasks.Task ReadContactAgainQuietlyAsync() {
			if(HasUnsavedEdits()) {
				return;
			}
			try {
				CommVersioned<CommContact> commVersioned=await System.Threading.Tasks.Task.Run(() => _crmUi.Client.GetContact(_contactNum));
				ShowContact(commVersioned);
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM's contact window could not read the contact again: "+ex.GetType().Name);
			}
		}

		private void butAddCallNote_Click(object? sender,EventArgs e) {
			CommTimelineEntry? commTimelineEntry=GetSelectedRow()?.Entry;
			if(commTimelineEntry==null || !(commTimelineEntry.Kind=="Call" || commTimelineEntry.Kind=="Text") || !(commTimelineEntry.Key>0)) {
				return;
			}
			if(_crmHistoryBox==CrmHistoryBox.AddNote && ReferenceEquals(_commTimelineEntryBox,commTimelineEntry)) {
				CloseBox();
				return;
			}
			OpenBox(CrmHistoryBox.AddNote,commTimelineEntry);
		}

		private async void butEdit_Click(object? sender,EventArgs e) {
			CommTimelineRow? commTimelineRow=GetSelectedRow();
			long noteNum=NoteNumOf(commTimelineRow,out long authorUserNum,out _);
			if(noteNum==0 || !_crmUi.Session.CanWrite) {
				return;
			}
			if(!_crmUi.Session.Permissions.CanEditNote(authorUserNum,_crmUi.Session.UserNum)) {
				ShowMessage(CommClient.MessageNoteEditForbidden,isProblem:true);
				LayOut();
				return;
			}
			try {
				//The note alone, for its ETag (CRM-1, 11.2): saved with If-Match.
				CommVersioned<CommNote> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.GetNote(noteNum));
				OpenBox(CrmHistoryBox.EditNote,commTimelineRow!.Entry,noteNum,commVersioned.ETag,commVersioned.Value.Body);
			}
			catch(ApiException ex) {
				ShowMessage(CrmUi.GetMessage(ex),isProblem:true);
				LayOut();
			}
		}

		private void butVersions_Click(object? sender,EventArgs e) {
			long noteNum=NoteNumOf(GetSelectedRow(),out _,out _);
			if(noteNum==0) {
				return;
			}
			FrmCrmNoteVersions frmCrmNoteVersions=new FrmCrmNoteVersions(_crmUi,noteNum);
			frmCrmNoteVersions.ShowDialog();
		}

		private void butGotNumber_Click(object? sender,EventArgs e) {
			CommTimelineEntry? commTimelineEntry=GetSelectedRow()?.Entry;
			if(commTimelineEntry?.Kind!="Call" || !(commTimelineEntry.Key>0) || !_commContact.IsNoCallerId) {
				return;
			}
			if(_crmHistoryBox==CrmHistoryBox.GotNumber) {
				CloseBox();
				return;
			}
			OpenBox(CrmHistoryBox.GotNumber,commTimelineEntry);
		}

		///<summary>Opens the box in place under the strip (one at a time; also called by the gallery with text typed).</summary>
		public void OpenBox(CrmHistoryBox crmHistoryBox,CommTimelineEntry? commTimelineEntry,long noteNum=0,string eTagNote="",string text="") {
			_crmHistoryBox=crmHistoryBox;
			_commTimelineEntryBox=commTimelineEntry;
			_noteNumBox=noteNum;
			_eTagNoteBox=eTagNote;
			_textNoteBox=text;
			labelBoxProblem.Text="";
			textBox.Text=text;
			switch(crmHistoryBox) {
				case CrmHistoryBox.AddNote:
					labelBox.Text=commTimelineEntry?.Kind=="Text" ? "Note on this text" : "Note on this call";
					butBoxSave.Text="Save note";
					textBox.MaxLength=MaxNote;
					break;
				case CrmHistoryBox.EditNote:
					labelBox.Text="The note";
					butBoxSave.Text="Save";
					textBox.MaxLength=MaxNote;
					break;
				case CrmHistoryBox.GotNumber:
					labelBox.Text="Their number";
					butBoxSave.Text="Move this call to that number";
					textBox.MaxLength=30;
					break;
			}
			EscClosesWindow=false;//Esc closes the box first
			LayOut();
			if(!_crmUi.IsPreview) {
				textBox.Focus();
			}
		}

		private void CloseBox() {
			_crmHistoryBox=CrmHistoryBox.None;
			_commTimelineEntryBox=null;
			_noteNumBox=0;
			_eTagNoteBox="";
			textBox.Text="";
			labelBoxProblem.Text="";
			EscClosesWindow=!ctrlTextBox.IsOptOutOpen;
			LayOut();
		}

		private void TextBox_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Enter) {
				e.Handled=true;
				butBoxSave_Click(this,EventArgs.Empty);
			}
			else if(e.Key==Key.Escape) {
				e.Handled=true;
				CloseBox();
				gridEntries.Focus();
			}
		}

		private async void butBoxSave_Click(object? sender,EventArgs e) {
			CommTimelineEntry? commTimelineEntry=_commTimelineEntryBox;
			switch(_crmHistoryBox) {
				case CrmHistoryBox.AddNote:
					if(commTimelineEntry?.Key==null) {
						return;
					}
					SaveNewNote(textBox.Text,commTimelineEntry.Kind=="Call" ? commTimelineEntry.Key : null,commTimelineEntry.Kind=="Text" ? commTimelineEntry.Key : null,
						isPutInInbox:false,isFromNoteBox:false);
					return;
				case CrmHistoryBox.EditNote: {
					string body=textBox.Text.Trim();
					if(body=="") {
						ShowNoteProblem("A note cannot be empty; notes are never deleted.",false);
						return;
					}
					long noteNum=_noteNumBox;
					string eTag=_eTagNoteBox;
					string bodyOld=_textNoteBox;
					long patNum=_commContact.PatNum??0;
					try {
						await CrmUi.RunAsync(this,() => _crmUi.Client.UpdateNote(noteNum,body,eTag,bodyOld,patNum));
					}
					catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
						ShowNoteProblem(CrmUi.GetMessage(ex),false);
						return;
					}
					CloseBox();
					_crmUi.RaiseContactChanged();
					await RefreshHistoryAsync();
					return;
				}
				case CrmHistoryBox.GotNumber: {
					string phone=textBox.Text.Trim();
					if(phone=="" || commTimelineEntry?.Key==null) {
						ShowNoteProblem("Type their number.",false);
						return;
					}
					long callNum=commTimelineEntry.Key.Value;
					CommCall commCall;
					try {
						commCall=await CrmUi.RunAsync(this,() => _crmUi.Client.AssignCallNumber(callNum,phone));
					}
					catch(ApiException ex) when(ex.FieldErrors.Count>0) {
						ShowNoteProblem(string.Join(" ",ex.FieldErrors.Select(x => CommFormat.Clean(x.Message,200))),false);
						return;
					}
					catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
						ShowNoteProblem(CrmUi.GetMessage(ex),false);
						return;
					}
					CloseBox();
					_crmUi.RaiseContactChanged();
					await RefreshHistoryAsync();
					if(commCall.ContactNum>0) {
						_crmUi.OpenContact(commCall.ContactNum.Value);//the number's contact then opens
					}
					return;
				}
			}
		}

		private async void butPlay_Click(object? sender,EventArgs e) {
			CommTimelineEntry? commTimelineEntry=GetSelectedRow()?.Entry;
			if(commTimelineEntry==null || commTimelineEntry.Key==null || (commTimelineEntry.Kind!="Call" && commTimelineEntry.Kind!="Voicemail")) {
				MsgBox.Show("Choose a call or a voicemail.");
				return;
			}
			long key=commTimelineEntry.Key.Value;
			try {
				ApiMedia apiMedia;
				if(commTimelineEntry.Kind=="Voicemail") {
					if(!_crmUi.Session.Permissions.CanPlayVoicemail) {
						return;
					}
					apiMedia=await CrmUi.RunAsync(this,() => _crmUi.Client.GetVoicemailAudio(key));
				}
				else {
					if(!_crmUi.Session.Permissions.CanPlayRecording) {
						MsgBox.Show("Playing a call's recording needs Listen to Call Recordings.");
						return;
					}
					CommCall commCall=await CrmUi.RunAsync(this,() => _crmUi.Client.GetCall(key));
					if(commCall.HasRecording!=true) {
						MsgBox.Show("This call has no recording.");
						return;
					}
					apiMedia=await CrmUi.RunAsync(this,() => _crmUi.Client.GetCallRecording(key));
				}
				string problem=GetSoundPlayer().Play(apiMedia);
				if(problem!="") {
					MsgBox.Show(problem);
				}
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		///<summary>The window's player, made at the first Play; Stop follows whether it plays (the natural end comes on the output's thread).</summary>
		private CommSoundPlayer GetSoundPlayer() {
			if(_commSoundPlayer==null) {
				_commSoundPlayer=new CommSoundPlayer(_crmUi.FuncCreateSoundOutput());
				_commSoundPlayer.PlayingChanged+=(sender,e) => Dispatcher.BeginInvoke(new Action(() => {
					butStop.IsEnabled=_commSoundPlayer?.IsPlaying==true;
					ctrlSoundPlace.Follow(_commSoundPlayer);
				}));
			}
			return _commSoundPlayer;
		}

		private void butStop_Click(object? sender,EventArgs e) {
			_commSoundPlayer?.Stop();
		}

		private void butHistoryPrevious_Click(object? sender,EventArgs e) {
			ReadHistoryPage(_crmPagerHistory.PreviousOffset);
		}

		private void butHistoryNext_Click(object? sender,EventArgs e) {
			ReadHistoryPage(_crmPagerHistory.NextOffset);
		}

		///<summary>Previous and Next (12.15, answer 3): one page at a time by Offset (Before would skip entries that share a time, 11.5).</summary>
		private async void ReadHistoryPage(int offset) {
			try {
				CommTimelineList commTimelineList=await CrmUi.RunAsync(this,() => _crmUi.Client.ListTimeline(_contactNum,offset));
				if(commTimelineList.Items.Count==0 && offset>0) {
					_crmPagerHistory.Read(offset,0,"");
					butHistoryNext.IsEnabled=false;
					return;
				}
				_crmPagerHistory.Read(offset,commTimelineList.Items.Count,commTimelineList.Next);
				ShowHistory(commTimelineList.Items,offset);
			}
			catch(ApiException ex) {
				ShowMessage(CrmUi.GetMessage(ex),isProblem:true);
				LayOut();
			}
		}

		private void StartRefresh() {
			_dispatcherTimer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(_crmUi.RefreshSeconds) };
			_dispatcherTimer.Tick+=DispatcherTimer_Tick;
			_dispatcherTimer.Start();
			if(_crmUi.Session.Permissions.CanSeeLiveCalls) {
				_dispatcherTimerLive=new DispatcherTimer { Interval=TimeSpan.FromSeconds(CrmLiveCalls.PollSeconds) };
				_dispatcherTimerLive.Tick+=DispatcherTimerLive_Tick;
				_dispatcherTimerLive.Start();
			}
		}

		private async void DispatcherTimer_Tick(object? sender,EventArgs e) {
			//11.5: only while this window is the active one, the user is active, the API answering, the first page shown, and no note being edited.
			if(_isRefreshing || !IsKeyboardFocusWithin || !_crmUi.FuncIsPollAllowed() || !_crmUi.Session.CanWrite || _crmPagerHistory.Offset>0
				|| _crmHistoryBox==CrmHistoryBox.EditNote)
			{
				return;
			}
			try {
				await RefreshHistoryAsync();
				await ctrlTextBox.RefreshAsync();//the check, at each refresh while the window is active (14.4)
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The CRM's contact window could not refresh its history: "+ex.GetType().Name);
			}
		}

		///<summary>The call bar's calls going on now, every 10 seconds while the window is active and the user is active (12.15, answer 4).</summary>
		private async void DispatcherTimerLive_Tick(object? sender,EventArgs e) {
			if(_isReadingLive || !IsKeyboardFocusWithin || !_crmUi.IsLivePollAllowed()) {
				return;
			}
			_isReadingLive=true;
			try {
				CommLiveCallList? commLiveCallList=await System.Threading.Tasks.Task.Run(() => _crmUi.GetLiveCallsCached());
				ShowLive(commLiveCallList);
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM could not read the calls going on now: "+ex.GetType().Name+" "+ex.Status);
			}
			finally {
				_isReadingLive=false;
			}
		}

		///<summary>Reads the first page again and merges it (11.5): entries replaced by their key, new ones on top; a new Change reads the contact again
		///unless the details have unsaved edits, which the message line then warns about. On a later page, the page shown is read again.</summary>
		private async System.Threading.Tasks.Task RefreshHistoryAsync() {
			_isRefreshing=true;
			try {
				int offset=_crmPagerHistory.Offset;
				CommTimelineList commTimelineList=await System.Threading.Tasks.Task.Run(() => _crmUi.Client.ListTimeline(_contactNum,offset));
				await ReadTextsChangedAsync();
				if(offset>0) {
					ShowHistory(commTimelineList.Items,offset);
					return;
				}
				List<CommTimelineEntry> listMerged=CommTimelineMerge.MergeFirstPage(_listEntries,commTimelineList.Items,out bool hasNewChange);
				ShowHistory(listMerged,0);
				if(hasNewChange) {
					if(HasUnsavedEdits()) {
						ShowMessage(MessageChangedElsewhere,isProblem:true);
						LayOut();
					}
					else {
						CommVersioned<CommContact> commVersioned=await System.Threading.Tasks.Task.Run(() => _crmUi.Client.GetContact(_contactNum));
						ShowContact(commVersioned);
					}
				}
			}
			catch(ApiException ex) {
				if(ex.Status==404 && ex.Message==CommClient.MessageMerged) {
					CloseMerged();
				}
			}
			finally {
				_isRefreshing=false;
			}
		}
		#endregion History

		#region Texts (CRM-2, crm.md 14.6 and 14.9)
		///<summary>The server's clock now, as far as the workstation can tell (the texts' states and their time edges, as CrmInboxAge).</summary>
		private DateTimeOffset ServerNow() {
			return _crmUi.TimeProvider.GetUtcNow()+_timeSpanServerAhead;
		}

		///<summary>Keeps a read of the texts: all of them, or merged by TextNum (a refresh's changed texts); its ServerDateTime for the next read.</summary>
		private void ApplyTexts(CommTextList commTextList,bool isMerge) {
			_listTexts=isMerge ? CrmTextMerge.Merge(_listTexts,commTextList.Items) : CrmTextMerge.Merge(new CommText[0],commTextList.Items);
			_dateTimeTextsServer=commTextList.ServerDateTime;
			_timeSpanServerAhead=commTextList.ServerDateTime-_crmUi.TimeProvider.GetUtcNow();
		}

		///<summary>For the gallery: the contact's texts, as read.</summary>
		public void ShowTexts(List<CommText> listTexts) {
			_listTexts=CrmTextMerge.Merge(new CommText[0],listTexts);
			ShowHistory(_listEntries,_crmPagerHistory.Offset);
		}

		///<summary>The texts changed since the last read (listCommTexts with DateTStamp, 14.9): new texts in and the states of texts out.</summary>
		private async System.Threading.Tasks.Task ReadTextsChangedAsync() {
			if(!_crmUi.Session.Permissions.CanSeeTexts || _isReadingTexts) {
				return;
			}
			_isReadingTexts=true;
			try {
				DateTimeOffset? dateTimeSince=_dateTimeTextsServer;
				long contactNum=_contactNum;
				CommTextList commTextList=await System.Threading.Tasks.Task.Run(() => _crmUi.Client.ListTexts(contactNum,null,dateTimeSince));
				ApplyTexts(commTextList,isMerge:dateTimeSince!=null);
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM's contact window could not read the texts: "+ex.GetType().Name+" "+ex.Status);
			}
			finally {
				_isReadingTexts=false;
			}
		}

		///<summary>A text was sent from the band: it is shown at once (14.6) and the texts are read every 10 seconds for two minutes (14.9).</summary>
		private void CtrlTextBox_TextSent(object? sender,CommText commText) {
			_listTexts=CrmTextMerge.Merge(_listTexts,new[] { commText });
			_dateTimeLastSend=_crmUi.TimeProvider.GetUtcNow();
			if(_crmPagerHistory.Offset==0) {
				ShowHistory(_listEntries,0);
			}
			_crmUi.RaiseContactChanged();//its inbox items closed (Responded)
			if(_dispatcherTimerFast==null) {
				_dispatcherTimerFast=new DispatcherTimer { Interval=CrmTextMerge.FastReadEvery };
				_dispatcherTimerFast.Tick+=DispatcherTimerFast_Tick;
			}
			_dispatcherTimerFast.Start();
		}

		///<summary>The fast read after a send, while a text of the window is Sending, Unknown, or sent but not yet on the timeline, for at most two minutes.
		///</summary>
		private async void DispatcherTimerFast_Tick(object? sender,EventArgs e) {
			HashSet<long> hashSetOnTimeline=new HashSet<long>(_listEntries.Where(x => x.Kind=="Text" && x.Key>0).Select(x => x.Key!.Value));
			bool hasPending=_listTexts.Any(x => x.Direction=="Outbound" && CrmTextRows.IsPending(x,hashSetOnTimeline));
			if(!CrmTextMerge.IsFastReadDue(_dateTimeLastSend,_crmUi.TimeProvider.GetUtcNow(),hasPending)) {
				_dispatcherTimerFast?.Stop();
				return;
			}
			if(_isRefreshing || !_crmUi.FuncIsPollAllowed() || !_crmUi.Session.CanWrite || _crmHistoryBox==CrmHistoryBox.EditNote) {
				return;
			}
			try {
				await RefreshHistoryAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The CRM's contact window could not read its texts again: "+ex.GetType().Name);
			}
		}

		///<summary>Since when the contact replied STOP (getCommOptOutStatus, 14.8), for the STOP label's tool tip.</summary>
		private async System.Threading.Tasks.Task ReadStopSinceAsync() {
			if(_commContact.IsOptedOut!=true || string.IsNullOrEmpty(_commContact.Phone) || !_crmUi.Session.Permissions.CanSeeOptOutStatus) {
				return;
			}
			string phone=_commContact.Phone!;
			try {
				CommOptOutStatus commOptOutStatus=await System.Threading.Tasks.Task.Run(() => _crmUi.Client.GetOptOutStatus(phone));
				_dateTimeStopSince=commOptOutStatus.State=="OptedOut" ? commOptOutStatus.DateTimeChanged : null;
				ShowBadges();
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM could not read since when a number replied STOP: "+ex.GetType().Name+" "+ex.Status);
			}
		}

		///<summary>For the gallery: since when the contact replied STOP.</summary>
		public void ShowStopSince(DateTimeOffset? dateTimeStopSince) {
			_dateTimeStopSince=dateTimeStopSince;
			ShowBadges();
		}

		///<summary>The keyboard to the Send a text box (a reply from the inbox to a window already open, 14.7).</summary>
		public void FocusTextBox() {
			ctrlTextBox.FocusBox();
		}
		#endregion Texts

		///<summary>Closes the window of a contact merged into another one (review finding 12).</summary>
		public void CloseMerged() {
			if(_isClosingMerged) {
				return;
			}
			_isClosingMerged=true;
			MsgBox.Show(CommClient.MessageMerged);
			Close();
		}

		private void FrmCrmContact_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSaveDetails.IsAltKey(Key.D,e)) {
				butSaveDetails_Click(this,EventArgs.Empty);
			}
			if(butSaveNote.IsAltKey(Key.S,e)) {
				butSaveNote_Click(this,EventArgs.Empty);
			}
			if(!e.Handled && ctrlTextBox.IsShown && ctrlTextBox.HandleAltKey(e)) {
				e.Handled=true;
			}
		}

		private void FrmCrmContact_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			if(!_isClosingMerged && _listTimelinePreloaded==null && butSaveDetails.IsEnabled && HasUnsavedEdits()
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"The details have changes that are not saved. Close anyway?"))
			{
				e.Cancel=true;
				return;
			}
			if(!_isClosingMerged && _listTimelinePreloaded==null && HasUnsavedNote() && !MsgBox.Show(this,MsgBoxButtons.YesNo,"The note you typed is not saved. Close anyway?")) {
				e.Cancel=true;
				return;
			}
			//CRM-2 (14.3): the text being written is not dropped silently.
			if(!_isClosingMerged && _listTimelinePreloaded==null && ctrlTextBox.IsShown && ctrlTextBox.HasDraft
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Close and drop the text you were writing?"))
			{
				e.Cancel=true;
				return;
			}
			_dispatcherTimer?.Stop();
			_dispatcherTimerLive?.Stop();
			_dispatcherTimerFast?.Stop();
			_commSoundPlayer?.Dispose();//the recording's bytes are freed (section 6: never kept on the workstation)
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
