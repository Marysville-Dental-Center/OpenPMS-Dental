// CRM-1b: the CRM module (docs/specs/crm.md, section 12), its flow and navigation after the practice's CRM website, in the main window like the
// other modules (its WinForms host is ControlCrm). Refresh and the banner (with Sync status) above the tabs, in the website's order: Inbox (its count),
// Lead, Patient, Not going ahead, Spam, Business, All, then CRM-1's Calls and Voicemail, then Sync. The Inbox tab: On a call now (read every 10 seconds
// while on screen and the user is active), Needs attention and Recently closed with the order and CRM-1's Why and Assigned to filters, the wait's
// colours from the OpenPMS API's practice setting, the action strip and the boxes in place. The contact tabs: one list with the website's filters,
// columns and sort words, Previous and Next, and Add a number. Every call runs off the UI thread; the logic is in OpenPmsDentalBusiness.Api.Comm
// (CrmFlow, CommFormat). CRM-1c (crm.md 12.16; owner, 2026-12-02): each list's action strip sits directly above it, a box in place opens in the
// strip's own row in its place, and the paging stays under the list.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>The box in place, in the inbox's action strip's row instead of the strip (12.3, item 5; 12.16).</summary>
	public enum CrmInboxBox {
		None,
		MarkHandled,
		AddNote,
		NotAFit,
	}

	public partial class CtrlCrm:UserControl {
		///<summary>The layout grid's numbers (UI-12): padding, a field's height and its row pitch, a label's gap before its field, a button's height.</summary>
		private const double Pad=8;
		private const double WIDTH_WIDE=1300;
		private const double FieldHeight=23;
		private const double Pitch=27;
		private const double LabelGap=6;
		private const double ButtonHeight=24;
		///<summary>A strip's toolbar height (the program's ToolBar), and the narrowest note of Not a fit's box.</summary>
		private const double StripHeight=25;
		///<summary>The tab strip's height with one row of headers (the stock header: 2 px above, the text and its padding), until it is measured.</summary>
		private const double StripHeightTabsDefault=22;
		///<summary>Refresh's gap from the tab control's right edge, inside the strip.</summary>
		private const double RefreshInsetRight=4;
		private const double WidthNoteLeast=80;
		private CrmUi? _crmUi;
		private CommSoundPlayer? _commSoundPlayer;
		private DispatcherTimer? _dispatcherTimerLive;
		#region Inbox state
		private bool _isClosedView;
		private readonly CrmPager _crmPagerInbox=new CrmPager();
		private readonly CrmPager _crmPagerClosed=new CrmPager();
		private List<CommInboxGridRow> _listInboxRows=new List<CommInboxGridRow>();
		private List<CrmClosedRow> _listClosedRows=new List<CrmClosedRow>();
		private readonly Dictionary<long,CommCall> _dictClosingCalls=new Dictionary<long,CommCall>();
		///<summary>CRM-2: the texts that closed items on their own (Recently closed's "texted them at"), read once each.</summary>
		private readonly Dictionary<long,CommText> _dictClosingTexts=new Dictionary<long,CommText>();
		private CommLiveCallList? _commLiveCallList;
		///<summary>How far the server's clock was ahead of the workstation's at the last read (the wait is the server's).</summary>
		private TimeSpan _timeSpanServerAhead;
		private DateTimeOffset? _dateTimeInboxRead;
		private bool _isLoadingInbox;
		private CrmInboxBox _crmInboxBox=CrmInboxBox.None;
		///<summary>The row the box was opened on: its items and the SeenAt it was read with stay while the list is read again.</summary>
		private CommInboxGridRow? _commInboxGridRowBox;
		private DateTimeOffset _dateTimeBoxOpened;
		private bool _isRefreshWaiting;
		private ToolBarButton? _toolBarButtonNeeds;
		private ToolBarButton? _toolBarButtonClosed;
		private ToolBarButton? _toolBarButtonLead;
		private ToolBarButton? _toolBarButtonPatient;
		private ToolBarButton? _toolBarButtonSpam;
		private ToolBarButton? _toolBarButtonBusiness;
		private ToolBarButton? _toolBarButtonOpen;
		private ToolBarButton? _toolBarButtonHandle;
		private ToolBarButton? _toolBarButtonNotAFit;
		private ToolBarButton? _toolBarButtonReopen;
		private ToolBarButton? _toolBarButtonOpenClosed;
		#endregion Inbox state
		#region Contacts state
		private CrmContactTab _crmContactTab=CrmContactTab.Lead;
		private readonly CrmContactFilters _crmContactFilters=new CrmContactFilters();
		private readonly CrmPager _crmPagerContacts=new CrmPager();
		private readonly List<CommContact> _listContacts=new List<CommContact>();
		///<summary>Whether the server's contacts carry Contacted and Booking (the Reached and Booked filters and columns), as last seen.</summary>
		private bool _isFactsServed;
		#endregion Contacts state
		private readonly List<CommCall> _listCalls=new List<CommCall>();
		private readonly CrmGridFit _crmGridFitInbox;
		private readonly CrmGridFit _crmGridFitClosed;
		private readonly CrmGridFit _crmGridFitContacts;
		private readonly List<CommVoicemail> _listVoicemails=new List<CommVoicemail>();
		private readonly ScreenLoadNotice _screenLoadNotice;

		public CtrlCrm() {
			InitializeComponent();
			gridRoot.Background=UiTheme.GetBrushWpf(EnumUiColor.Surface);
			_crmGridFitInbox=new CrmGridFit(gridInbox);
			_crmGridFitClosed=new CrmGridFit(gridClosed);
			_crmGridFitContacts=new CrmGridFit(gridContacts);
			linkSyncStatus.ColorBack=UiTheme.GetColorWpf(EnumUiColor.Surface);
			gridContacts.CellDoubleClick+=(sender,e) => butOpen_Click(this,EventArgs.Empty);
			gridInbox.CellDoubleClick+=(sender,e) => OpenInboxContact();
			gridClosed.CellDoubleClick+=(sender,e) => OpenClosedContact();
			gridLive.CellDoubleClick+=(sender,e) => butLiveOpen_Click(this,EventArgs.Empty);
			gridInbox.SelectionCommitted+=(sender,e) => SetStrip();
			gridClosed.SelectionCommitted+=(sender,e) => SetStrip();
			gridLive.SelectionCommitted+=(sender,e) => SetLiveButton();
			gridInbox.PreviewKeyDown+=GridInbox_PreviewKeyDown;
			gridClosed.PreviewKeyDown+=GridInbox_PreviewKeyDown;
			gridContacts.PreviewKeyDown+=GridContacts_PreviewKeyDown;
			textSearch.PreviewKeyDown+=TextSearch_PreviewKeyDown;
			textBox.PreviewKeyDown+=Box_PreviewKeyDown;
			textBoxNote.PreviewKeyDown+=Box_PreviewKeyDown;
			comboBoxWhy.PreviewKeyDown+=Box_PreviewKeyDown;
			IsVisibleChanged+=(sender,e) => StartOrStopLivePoll();
			SizeChanged+=(sender,e) => SetWidthsBySize(e.PreviousSize.Width>=WIDTH_WIDE);
			textNotice.Foreground=UiTheme.GetBrushWpf(EnumUiColor.Text);
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => Dispatcher.BeginInvoke(x),ShowNotice);
		}

		///<summary>Sets the sign-in's CRM (a new one at every sign-in): the filters, the columns, the strips, the permissions. Reads nothing.</summary>
		public void Initialize(CrmUi crmUi) {
			if(_crmUi!=null) {
				_crmUi.ContactChanged-=CrmUi_ContactChanged;
			}
			_crmUi=crmUi;
			_crmUi.ContactChanged+=CrmUi_ContactChanged;
			labelBanner.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelBoxProblem.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelUpdated.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelInboxEmptyDetail.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelContactsEmptyDetail.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelSyncNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelInboxEmpty.IsBold=true;
			labelContactsEmpty.IsBold=true;
			labelSyncNote.Text=CrmSyncRows.Note;
			linkSyncStatus.Visible=false;
			//The inbox's view row and filters.
			radioNewest.Checked=true;
			comboWhy.Items.Clear();
			comboWhy.Items.Add("Any","");
			foreach(string reason in CommFormat.InboxReasons) {
				comboWhy.Items.Add(CommFormat.InboxReasonText(reason),reason);
			}
			comboWhy.SelectedIndex=0;
			FillAssignedCombo(comboInboxAssigned,"Anyone","Me","Nobody");
			comboClosedDays.Items.Clear();
			foreach(int days in new[] { 1,4,7,30 }) {
				comboClosedDays.Items.Add(days.ToString(System.Globalization.CultureInfo.CurrentCulture),days);
			}
			comboClosedDays.SelectedIndex=1;//4 days, the API's default
			comboBoxWhy.Items.Clear();
			FillLostReasons(comboBoxWhy);
			//The contact tabs' filters.
			FillChoices(comboStatus,CrmContactQuery.StatusChoices);
			FillAssignedCombo(comboAssigned,"Anyone","Assigned to me","Nobody");
			FillChoices(comboReached,CrmContactQuery.ReachedChoices);
			FillChoices(comboBooked,CrmContactQuery.BookedChoices);
			FillSourceCombo(null);
			FillSortCombo();
			comboDirection.Items.Clear();
			comboDirection.Items.Add("Both","");
			comboDirection.Items.Add("In","Inbound");
			comboDirection.Items.Add("Out","Outbound");
			comboDirection.SelectedIndex=0;
			BuildToolBars();
			FillColumns();
			_isClosedView=false;
			CloseBox(isRefreshing:false);
			ShowLive(null);
			ShowContactTabControls();
			SetPermissions();
			LayOutInbox();
			LayOutContacts();
			StartOrStopLivePoll();//the module can be on the screen already, waiting for this
		}

		#region Fill
		private void FillAssignedCombo(WpfControls.UI.ComboBox comboBox,string anyone,string me,string nobody) {
			comboBox.Items.Clear();
			comboBox.Items.Add(anyone,(long?)null);
			comboBox.Items.Add(me,(long?)_crmUi!.Session.UserNum);
			comboBox.Items.Add(nobody,(long?)0);
			foreach(CrmUser crmUser in _crmUi.ListUsers.Where(x => x.UserNum!=_crmUi.Session.UserNum)) {
				comboBox.Items.Add(crmUser.Name,(long?)crmUser.UserNum);
			}
			comboBox.SelectedIndex=0;
		}

		///<summary>The index of an item's value. The ui ComboBox keeps an item's text as its value when the value is null, so a null value is found at
		///indexOfNull (where the list puts it), never by its text.</summary>
		public static int IndexOfValue(WpfControls.UI.ComboBox comboBox,object? value,int indexOfNull) {
			if(value==null) {
				return indexOfNull;
			}
			for(int i=0;i<comboBox.Items.Count;i++) {
				if(Equals(comboBox.Items.GetObjectAt(i),value)) {
					return i;
				}
			}
			return -1;
		}

		///<summary>The lost reason picked in a list of FillLostReasons, or null (nothing, or a group's title).</summary>
		public static string? GetLostReason(WpfControls.UI.ComboBox comboBox) {
			if(comboBox.SelectedIndex<0) {
				return null;
			}
			string reason=comboBox.GetSelected<string>()??"";
			return CommFormat.LostReasons.Contains(reason) ? reason : null;
		}

		private static void FillChoices(WpfControls.UI.ComboBox comboBox,IEnumerable<CrmChoice> listChoices) {
			comboBox.Items.Clear();
			foreach(CrmChoice crmChoice in listChoices) {
				comboBox.Items.Add(crmChoice.Text,crmChoice.Value);
			}
			comboBox.SelectedIndex=0;
		}

		///<summary>The lost reasons in their two groups (12.10): each group's title is a choice that picks nothing.</summary>
		public static void FillLostReasons(WpfControls.UI.ComboBox comboBox) {
			comboBox.Items.Clear();
			comboBox.Items.Add(CommFormat.LostGroupNotAFit+":",(string?)null);
			foreach(string reason in CommFormat.LostReasonsNotAFit) {
				comboBox.Items.Add("    "+CommFormat.LostReasonText(reason),reason);
			}
			comboBox.Items.Add(CommFormat.LostGroupTheirChoice+":",(string?)null);
			foreach(string reason in CommFormat.LostReasonsTheirChoice) {
				comboBox.Items.Add("    "+CommFormat.LostReasonText(reason),reason);
			}
			comboBox.SelectedIndex=-1;
		}

		///<summary>How they heard of us: any, the practice's list (the OpenPMS API's setting, when served), the sources the list shows that are not on
		///it, and Not known.</summary>
		private void FillSourceCombo(CommPracticeSettings? commSettings) {
			string? sourceSelected=_crmContactFilters.Source;
			comboSource.Items.Clear();
			comboSource.Items.Add(CrmContactQuery.SourceAny,(string?)null);
			List<string> listSources=(commSettings?.LeadSources??new List<string>()).Select(x => CommFormat.Clean(x,100).Trim()).Where(x => x!="").ToList();
			foreach(string source in _listContacts.Select(CommExtras.GetFilterSource).Where(x => x!="")) {
				if(!listSources.Contains(source,StringComparer.OrdinalIgnoreCase)) {
					listSources.Add(source);
				}
			}
			foreach(string source in listSources) {
				comboSource.Items.Add(source,(string?)source);
			}
			comboSource.Items.Add(CrmContactQuery.SourceNotKnown,(string?)"");
			int index=IndexOfValue(comboSource,sourceSelected,0);
			comboSource.SelectedIndex=Math.Max(0,index);
		}

		private void FillSortCombo() {
			string sortSelected=_crmContactFilters.Sort;
			FillChoices(comboSort,CrmContactQuery.SortChoices(IsSourceServed));
			int index=comboSort.Items.GetAll<string>().IndexOf(sortSelected);
			comboSort.SelectedIndex=Math.Max(0,index);
		}

		///<summary>The server filters and sorts by lead source: it serves the practice's list (getCommSettings) and its contacts say whether theirs is on
		///it.</summary>
		private bool IsSourceServed {
			get {
				return _crmUi!=null && _crmUi.Session.Permissions.CanReadSettings;
			}
		}

		///<summary>The inbox's two strips: the view row's two toggle buttons and the action strip (12.3).</summary>
		private void BuildToolBars() {
			toolBarView.Clear();
			_toolBarButtonNeeds=new ToolBarButton("Needs attention",ToolBarButtonView_Click,toolBarButtonStyle:ToolBarButtonStyle.ToggleButton);
			_toolBarButtonClosed=new ToolBarButton("Recently closed",ToolBarButtonView_Click,toolBarButtonStyle:ToolBarButtonStyle.ToggleButton);
			toolBarView.Add(_toolBarButtonNeeds);
			toolBarView.Add(_toolBarButtonClosed);
			_toolBarButtonLead=StatusToggle("Lead");
			_toolBarButtonPatient=StatusToggle("Patient");
			_toolBarButtonSpam=StatusToggle("Spam");
			_toolBarButtonBusiness=StatusToggle("Business");
			_toolBarButtonOpen=new ToolBarButton("Open",(sender,e) => OpenInboxContact(),toolTipText:"Open the contact (Enter or a double-click too).");
			_toolBarButtonHandle=new ToolBarButton(CrmInboxStrip.TextMarkHandled,ToolBarButtonHandle_Click,toolBarButtonStyle:ToolBarButtonStyle.ToggleButton,
				toolTipText:"Close what waits for this contact, with a note of what was done.");
			_toolBarButtonNotAFit=new ToolBarButton("Not a fit",ToolBarButtonNotAFit_Click,toolBarButtonStyle:ToolBarButtonStyle.ToggleButton,
				toolTipText:"Not going ahead: pick why; nothing of theirs comes to the inbox until they call or text again.");
			_toolBarButtonReopen=new ToolBarButton("Reopen",ToolBarButtonReopen_Click,toolTipText:"Put the selected item back in Needs attention.");
			_toolBarButtonOpenClosed=new ToolBarButton("Open",(sender,e) => OpenClosedContact(),toolTipText:"Open the contact.");
			FillStrip();
		}

		private ToolBarButton StatusToggle(string stage) {
			return new ToolBarButton(stage,ToolBarButtonStatus_Click,toolBarButtonStyle:ToolBarButtonStyle.ToggleButton,toolTipText:CommFormat.StatusMeaning(stage),
				tag:stage);
		}

		///<summary>The strip of the view shown: Needs attention's (Lead, Patient, Spam, Business, Open, Mark handled, Not a fit) or Recently closed's
		///(Reopen, Open).</summary>
		private void FillStrip() {
			toolBarStrip.Clear();
			if(_isClosedView) {
				toolBarStrip.Add(_toolBarButtonReopen!);
				toolBarStrip.Add(_toolBarButtonOpenClosed!);
			}
			else {
				toolBarStrip.Add(_toolBarButtonLead!);
				toolBarStrip.Add(_toolBarButtonPatient!);
				toolBarStrip.Add(_toolBarButtonSpam!);
				toolBarStrip.Add(_toolBarButtonBusiness!);
				toolBarStrip.AddSeparator();
				toolBarStrip.Add(_toolBarButtonOpen!);
				toolBarStrip.AddSeparator();
				toolBarStrip.Add(_toolBarButtonHandle!);
				toolBarStrip.Add(_toolBarButtonNotAFit!);
			}
			_toolBarButtonNeeds!.SetTogglePushed(!_isClosedView);
			_toolBarButtonClosed!.SetTogglePushed(_isClosedView);
		}

		private void SetPermissions() {
			CrmPermissions crmPermissions=_crmUi!.Session.Permissions;
			butAddNumber.Visible=crmPermissions.CanAddContact;
			tabCalls.Visibility=crmPermissions.CanSeeCalls ? Visibility.Visible : Visibility.Collapsed;
			tabVoicemail.Visibility=crmPermissions.CanSeeVoicemail ? Visibility.Visible : Visibility.Collapsed;
			tabSync.Visibility=crmPermissions.CanSeeStatus ? Visibility.Visible : Visibility.Collapsed;
			butCallPlay.Visible=crmPermissions.CanPlayRecording;
			butCallStop.Visible=crmPermissions.CanPlayRecording;
			butVmPlay.Visible=crmPermissions.CanPlayVoicemail;
			butVmStop.Visible=crmPermissions.CanPlayVoicemail;
			SetStopEnabled();
			_toolBarButtonReopen!.Visibility=crmPermissions.CanReopen ? Visibility.Visible : Visibility.Collapsed;
			SetWriteEnabled();
		}

		///<summary>Writes are disabled while the API is not answering or the session ended (11.1); the module stays.</summary>
		public void SetWriteEnabled() {
			if(_crmUi==null) {
				return;
			}
			bool canWrite=_crmUi.Session.CanWrite;
			butAddNumber.IsEnabled=canWrite;
			butAddFound.IsEnabled=canWrite;
			butBoxDone.IsEnabled=canWrite;
			butLiveOpen.IsEnabled=canWrite || (_commLiveCallList!=null && GetLiveSelected()?.IsKnownContact==true);
			SetStrip();
		}
		#endregion Fill

		#region Banner and tabs
		///<summary>The banner: what is wrong with the CRM now, "" for nothing. isSyncProblem: a source the API reads is behind or down, and Sync status
		///opens the Sync tab (12.4.2).</summary>
		public void ShowBanner(string text,bool isSyncProblem=false) {
			labelBanner.Text=text;
			linkSyncStatus.Visible=text!="" && isSyncProblem && _crmUi!=null && _crmUi.Session.Permissions.CanSeeStatus;
			LayOutTop();
		}

		///<summary>TOOLBAR-ROWS (docs/specs/toolbar-rows.md; owner, 2026-12-20: no button alone on a row): the banner takes a row above the tabs only while
		///it says something; otherwise the tab strip is the first row. Refresh stands at the strip's right end, as tall as the strip lets it be, and the
		///tab headers keep clear of it (they wrap before it, as the strip wraps at its edge).</summary>
		private void LayOutTop() {
			bool isBanner=labelBanner.Text!="";
			labelBanner.Visible=isBanner;
			double yTabs=isBanner ? Pad+ButtonHeight+Pad : Pad;
			tabControl.Margin=new Thickness(Pad,yTabs,Pad,Pad);
			tabControl.ApplyTemplate();
			FrameworkElement? headerPanel=tabControl.Template?.FindName("headerPanel",tabControl) as FrameworkElement;
			double heightStrip=StripHeightTabsDefault;
			if(headerPanel!=null) {
				//The headers end before Refresh: the strip's own 2 px, Refresh, and a gap before it.
				headerPanel.Margin=new Thickness(2,2,2+butRefresh.Width+RefreshInsetRight+Pad,0);
				if(headerPanel.ActualHeight>0) {
					heightStrip=headerPanel.ActualHeight+headerPanel.Margin.Top+headerPanel.Margin.Bottom;
				}
			}
			//On the first row of headers (the strip's top row when the headers wrap), 1 px inside the strip at the top and bottom.
			double heightRow=heightStrip>StripHeightTabsDefault*1.5 ? StripHeightTabsDefault : heightStrip;
			double heightButton=Math.Min(ButtonHeight,Math.Max(18,heightRow-2));
			butRefresh.Height=heightButton;
			butRefresh.Margin=new Thickness(0,yTabs+Math.Floor((heightRow-heightButton)/2),Pad+RefreshInsetRight,0);
			borderNotice.Margin=new Thickness(0,_isContentGone ? yTabs+heightStrip : 0,0,0);
		}

		private void tabControl_SizeChanged(object sender,SizeChangedEventArgs e) {
			LayOutTop();
		}

		///<summary>The Inbox tab's count, "Inbox (3)" (the toolbar's badge, 12.2).</summary>
		public void SetInboxCount(string badgeText) {
			tabInbox.Header=badgeText=="" ? "Inbox" : "Inbox ("+badgeText+")";
		}

		public void ShowInboxTab() {
			tabControl.SelectedItem=tabInbox;
		}

		///<summary>For the gallery: shows a tab without reading anything (0 Inbox, 1 Lead, 2 Patient, 3 Not going ahead, 4 Spam, 5 Business, 6 All, 7
		///Calls, 8 Voicemail, 9 Sync).</summary>
		public void SelectTab(int index) {
			tabControl.SelectedIndex=index;
		}

		///<summary>Whether the Inbox tab is the one on screen (the refresh reads it again at every interval, 11.5).</summary>
		public bool IsInboxShown {
			get {
				return IsVisible && tabControl.SelectedItem==tabInbox;
			}
		}

		private void linkSyncStatus_LinkClicked(object? sender,EventArgs e) {
			tabControl.SelectedItem=tabSync;
		}

		private static readonly Dictionary<string,CrmContactTab> _dictTabs=new Dictionary<string,CrmContactTab> {
			{ "tabLead",CrmContactTab.Lead },{ "tabPatient",CrmContactTab.Patient },{ "tabLost",CrmContactTab.Lost },{ "tabSpam",CrmContactTab.Spam },
			{ "tabBusiness",CrmContactTab.Business },{ "tabAll",CrmContactTab.All } };

		private void tabControl_SelectionChanged(object sender,SelectionChangedEventArgs e) {
			if(!ReferenceEquals(e.OriginalSource,tabControl) || _crmUi==null) {
				return;
			}
			if(tabControl.SelectedItem is TabPage tabPage && _dictTabs.TryGetValue(tabPage.Name,out CrmContactTab crmContactTab)) {
				//One list for the six contact tabs: it moves into the tab chosen, with the filters cleared, as the website's tabs do (12.4).
				MoveContactsPanel(tabPage);
				if(crmContactTab!=_crmContactTab) {
					_crmContactTab=crmContactTab;
					_crmContactFilters.Clear();
					SetFiltersFromState();
					_listContacts.Clear();
					_crmPagerContacts.First();
					ShowContacts(new List<CommContact>(),0);
				}
				ShowContactTabControls();
			}
			StartOrStopLivePoll();
			if(!_crmUi.IsPreview) {
				RefreshShown();
			}
		}

		private void MoveContactsPanel(TabPage tabPage) {
			if(ReferenceEquals(gridContactsPanel.Parent,tabPage)) {
				return;
			}
			if(gridContactsPanel.Parent is TabPage tabPageOld) {
				tabPageOld.Content=null;
			}
			tabPage.Content=gridContactsPanel;
		}

		///<summary>For the gallery: the contact tab, its filters and its contacts, without reading anything.</summary>
		public void ShowContactTab(CrmContactTab crmContactTab,CrmContactFilters? crmContactFilters,List<CommContact> listContacts) {
			_crmContactTab=crmContactTab;
			TabPage tabPage=new TabPage[] { tabLead,tabPatient,tabLost,tabSpam,tabBusiness,tabAll }[CrmContactQuery.Tabs.ToList().IndexOf(crmContactTab)];
			MoveContactsPanel(tabPage);
			_crmContactFilters.Clear();
			if(crmContactFilters!=null) {
				_crmContactFilters.Search=crmContactFilters.Search;
				_crmContactFilters.Status=crmContactFilters.Status;
				_crmContactFilters.AssignedUserNum=crmContactFilters.AssignedUserNum;
				_crmContactFilters.Reached=crmContactFilters.Reached;
				_crmContactFilters.Booked=crmContactFilters.Booked;
				_crmContactFilters.Source=crmContactFilters.Source;
				_crmContactFilters.IsFollowUpDue=crmContactFilters.IsFollowUpDue;
				_crmContactFilters.Sort=crmContactFilters.Sort;
			}
			tabControl.SelectedItem=tabPage;
			_crmPagerContacts.Read(0,listContacts.Count);
			ShowContacts(listContacts,0);
			FillSourceCombo(_crmUi!.SettingsLastRead);
			FillSortCombo();
			SetFiltersFromState();
			ShowContactTabControls();
		}

		private void CrmUi_ContactChanged(object? sender,EventArgs e) {
			RefreshShown();
		}

		///<summary>Reads the tab on screen again (Refresh, a contact changed in a window, the refresh's interval for the inbox).</summary>
		public async void RefreshShown() {
			if(_crmUi==null || _crmUi.IsPreview) {
				return;
			}
			CrmUi crmUi=_crmUi;
			object tabRead=tabControl.SelectedItem;
			if(IsNothingRead) {
				if(_crmUiReadingFirst==crmUi) {
					return;//one is on its way; when another tab was chosen meanwhile, that one is read after it
				}
				_crmUiReadingFirst=crmUi;
				_screenLoadNotice.Tell(ScreenLoadState.Loading);
			}
			try {
				if(tabControl.SelectedItem==tabInbox) {
					await ReadInboxAsync(isFromTimer:false,offset:null);
				}
				else if(tabControl.SelectedItem==tabCalls) {
					await ReadCallsAsync(isMore:false);
				}
				else if(tabControl.SelectedItem==tabVoicemail) {
					await ReadVoicemailsAsync(isMore:false);
				}
				else if(tabControl.SelectedItem==tabSync) {
					await ReadSyncAsync();
				}
				else {
					await ReadContactsAsync(_crmPagerContacts.Offset);
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				if(crmUi!=_crmUi) {//somebody else signed in meanwhile
					return;
				}
				if(IsNothingRead) {
					if(tabControl.SelectedItem==tabRead) {
						_screenLoadNotice.Tell(ScreenLoadState.Failed,CrmEntry.GetNoAnswerText(ex));
						ActionFirstListFailed?.Invoke();
					}
					return;
				}
				ShowBanner(CrmUi.GetMessage(ex));
			}
			finally {
				if(_crmUiReadingFirst==crmUi) {
					_crmUiReadingFirst=null;
					if(crmUi==_crmUi && IsNothingRead && tabControl.SelectedItem!=tabRead) {
						RefreshShown();
					}
				}
			}
		}

		///<summary>The first list got no answer: it is asked for again soon, not at the CRM's usual interval. Set by the main window's CRM.</summary>
		public Action? ActionFirstListFailed { get; set; }

		///<summary>The sign-in whose first list is on its way.</summary>
		private CrmUi? _crmUiReadingFirst;

		///<summary>No list of this sign-in's CRM is there yet: the notice stands in its place.</summary>
		public bool IsNothingRead { get; private set; }=true;

		///<summary>tabRead: of which tab. When another one was chosen while the first list was on its way, that one has nothing yet.</summary>
		private void ListIsRead(object tabRead) {
			if(IsNothingRead && tabControl.SelectedItem!=tabRead) {
				return;
			}
			IsNothingRead=false;
			_screenLoadNotice.Tell(ScreenLoadState.Shown);
		}

		///<summary>The refresh at the CRM's interval, while the module is on the screen: the first list again when there was no answer, else the inbox.</summary>
		public void RefreshFromTimer() {
			if(IsNothingRead) {
				RefreshShown();
				return;
			}
			if(IsInboxShown) {
				RefreshInboxFromTimer();
			}
		}

		///<summary>The refresh at the CRM's interval (CrmHost, 11.5): the Inbox tab on screen reads its list again, except while a box is open, when it
		///waits, at most two minutes (12.3).</summary>
		public void RefreshInboxFromTimer() {
			if(_crmUi==null || _crmUi.IsPreview || !IsInboxShown) {
				return;
			}
			RunQuietly(() => ReadInboxAsync(isFromTimer:true,offset:null));
		}
		#endregion Banner and tabs

		#region Columns and rows
		private void FillColumns() {
			gridLive.BeginUpdate();
			gridLive.Columns.Clear();
			gridLive.Columns.Add(new GridColumn("Caller",200));
			gridLive.Columns.Add(new GridColumn("Caller ID",150));
			gridLive.Columns.Add(new GridColumn("State",120));
			gridLive.Columns.Add(new GridColumn("Time",70));
			gridLive.EndUpdate();
			gridClosed.BeginUpdate();
			gridClosed.Columns.Clear();
			//Every column shows at the module's default size (1100 wide at 100%): How is the fill column (CrmGridFit).
			gridClosed.Columns.Add(new GridColumn("Contact",150));
			gridClosed.Columns.Add(new GridColumn("Caller ID",120));
			gridClosed.Columns.Add(new GridColumn("Was",140));
			gridClosed.Columns.Add(new GridColumn("Closed",100));
			gridClosed.Columns.Add(new GridColumn("How",200) { IsWidthDynamic=true });
			gridClosed.Columns.Add(new GridColumn("By",70));
			gridClosed.Columns.Add(new GridColumn("Note",170));
			gridClosed.EndUpdate();
			FillInboxColumns(false);
			FillContactColumns(false);
			gridCalls.BeginUpdate();
			gridCalls.Columns.Clear();
			gridCalls.Columns.Add(new GridColumn("Started",130));
			gridCalls.Columns.Add(new GridColumn("In/Out",50));
			gridCalls.Columns.Add(new GridColumn("Number",115) { IsPhoneNumber=true });//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the row's menu when the softphone is on
			gridCalls.Columns.Add(new GridColumn("Caller",150) { IsWidthDynamic=true });
			gridCalls.Columns.Add(new GridColumn("Caller ID",130));
			gridCalls.Columns.Add(new GridColumn("Outcome",170));
			gridCalls.Columns.Add(new GridColumn("Duration",65));
			gridCalls.Columns.Add(new GridColumn("Answered by",100));
			gridCalls.Columns.Add(new GridColumn("Recording",70));
			gridCalls.EndUpdate();
			gridVoicemail.BeginUpdate();
			gridVoicemail.Columns.Clear();
			gridVoicemail.Columns.Add(new GridColumn("Left",130));
			gridVoicemail.Columns.Add(new GridColumn("Number",115) { IsPhoneNumber=true });//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the row's menu when the softphone is on
			gridVoicemail.Columns.Add(new GridColumn("Caller",160));
			gridVoicemail.Columns.Add(new GridColumn("Mailbox",100));
			gridVoicemail.Columns.Add(new GridColumn("Duration",65));
			gridVoicemail.Columns.Add(new GridColumn("Heard",50));
			gridVoicemail.Columns.Add(new GridColumn("Transcript",250) { IsWidthDynamic=true });
			gridVoicemail.EndUpdate();
			gridSync.BeginUpdate();
			gridSync.Columns.Clear();
			gridSync.Columns.Add(new GridColumn("Source",140));
			gridSync.Columns.Add(new GridColumn("State",70));
			gridSync.Columns.Add(new GridColumn("Last good read",140));
			gridSync.Columns.Add(new GridColumn("Problem",300) { IsWidthDynamic=true });
			gridSync.Columns.Add(new GridColumn("Stored",80));
			gridSync.Columns.Add(new GridColumn("Unusable records",120));
			gridSync.EndUpdate();
		}

		///<summary>The module has the room for columns that hold their usual texts whole; at its usual size (1100 wide) some are cut, so that every column shows.</summary>
		private bool IsWide() {
			return (ActualWidth>0 ? ActualWidth : Width)>=WIDTH_WIDE;
		}

		///<summary>By the column's heading: at the module's usual size, and from WIDTH_WIDE on.</summary>
		private static readonly Dictionary<string,(int usual,int wide)> _dictWidthsInbox=new Dictionary<string,(int,int)> {
			{ "Contact",(104,150) },{ "Phone",(86,92) },{ "Caller ID",(106,120) },{ "Status",(126,160) },{ "Reached",(135,136) },
			{ "Booked",(88,96) },{ "Why",(118,136) },{ "Waiting",(112,114) },{ "Since",(94,102) } };
		private static readonly Dictionary<string,(int usual,int wide)> _dictWidthsContacts=new Dictionary<string,(int,int)> {
			{ "Contact",(100,150) },{ "Phone",(86,92) },{ "Caller ID",(100,120) },{ "Status",(126,160) },{ "Reached",(130,136) },
			{ "Booked",(90,96) },{ "Assigned",(58,64) },{ "Follow-up",(112,122) },{ "Last heard from",(94,102) },{ "In the inbox",(80,110) } };

		private IReadOnlyDictionary<string,int> GetWidths(Dictionary<string,(int usual,int wide)> dictWidths) {
			bool isWide=IsWide();
			return dictWidths.ToDictionary(x => x.Key,x => isWide ? x.Value.wide : x.Value.usual);
		}

		///<summary>The window was made wider or narrower: only the widths change, nothing is read.</summary>
		private void SetWidthsBySize(bool wasWide) {
			if(IsWide()==wasWide) {
				return;
			}
			_crmGridFitInbox.SetWidths(GetWidths(_dictWidthsInbox));
			_crmGridFitContacts.SetWidths(GetWidths(_dictWidthsContacts));
		}

		///<summary>Needs attention's columns in the website's order (12.3); Reached and Booked when the server sends them. Wider than a narrow module:
		///fixed widths and a horizontal scroll bar, never a squeezed column.</summary>
		private void FillInboxColumns(bool hasFacts) {
			IReadOnlyDictionary<string,int> dictWidths=GetWidths(_dictWidthsInbox);
			int GetWidth(string heading) => dictWidths[heading];
			gridInbox.BeginUpdate();
			gridInbox.Columns.Clear();
			//Every column shows at the module's default size (1100 wide at 100%), Waiting and Since above all: the fixed columns are as wide as their
			//usual content and Latest is the fill column, a longer text cut with an ellipsis and whole in its tool tip (CrmGridFit).
			gridInbox.Columns.Add(new GridColumn("Contact",GetWidth("Contact")));
			gridInbox.Columns.Add(new GridColumn("Phone",GetWidth("Phone")) { IsPhoneNumber=true });//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the row's menu when the softphone is on
			gridInbox.Columns.Add(new GridColumn("Caller ID",GetWidth("Caller ID")));
			gridInbox.Columns.Add(new GridColumn("Status",GetWidth("Status")));
			if(hasFacts) {
				gridInbox.Columns.Add(new GridColumn("Reached",GetWidth("Reached")));
				gridInbox.Columns.Add(new GridColumn("Booked",GetWidth("Booked")));
			}
			gridInbox.Columns.Add(new GridColumn("Why",GetWidth("Why")));
			gridInbox.Columns.Add(new GridColumn("Latest",80) { IsWidthDynamic=true });
			gridInbox.Columns.Add(new GridColumn("Waiting",GetWidth("Waiting")));
			gridInbox.Columns.Add(new GridColumn("Since",GetWidth("Since")));
			gridInbox.EndUpdate();
		}

		///<summary>The contact tabs' columns in the website's order (12.4); Reached and Booked when the server sends them; In the inbox (CRM-1's Open
		///items) last.</summary>
		private void FillContactColumns(bool hasFacts) {
			IReadOnlyDictionary<string,int> dictWidths=GetWidths(_dictWidthsContacts);
			int GetWidth(string heading) => dictWidths[heading];
			gridContacts.BeginUpdate();
			gridContacts.Columns.Clear();
			//Every column shows at the module's default size: Heard of us is the fill column (CrmGridFit).
			gridContacts.Columns.Add(new GridColumn("Contact",GetWidth("Contact")));
			gridContacts.Columns.Add(new GridColumn("Phone",GetWidth("Phone")) { IsPhoneNumber=true });//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the row's menu when the softphone is on
			gridContacts.Columns.Add(new GridColumn("Caller ID",GetWidth("Caller ID")));
			gridContacts.Columns.Add(new GridColumn("Heard of us",80) { IsWidthDynamic=true });
			gridContacts.Columns.Add(new GridColumn("Status",GetWidth("Status")));
			if(hasFacts) {
				gridContacts.Columns.Add(new GridColumn("Reached",GetWidth("Reached")));
				gridContacts.Columns.Add(new GridColumn("Booked",GetWidth("Booked")));
			}
			gridContacts.Columns.Add(new GridColumn("Assigned",GetWidth("Assigned")));
			gridContacts.Columns.Add(new GridColumn("Follow-up",GetWidth("Follow-up")));
			gridContacts.Columns.Add(new GridColumn("Last heard from",GetWidth("Last heard from")));
			gridContacts.Columns.Add(new GridColumn("In the inbox",GetWidth("In the inbox")));
			gridContacts.EndUpdate();
		}

		///<summary>Shows a page of contacts at offset (also called by the gallery).</summary>
		public void ShowContacts(List<CommContact> listContacts,int offset) {
			_listContacts.Clear();
			_listContacts.AddRange(listContacts);
			TimeZoneInfo timeZoneInfo=_crmUi!.Session.TimeZone;
			_isFactsServed|=listContacts.Any(x => x.Contacted!=null || x.Booking!=null);
			FillContactColumns(_isFactsServed);
			DateTimeOffset now=_crmUi.TimeProvider.GetUtcNow();
			System.Windows.Media.Color colorDanger=UiTheme.GetColorWpf(EnumUiColor.Danger);
			gridContacts.BeginUpdate();
			gridContacts.ListGridRows.Clear();
			foreach(CommContact commContact in _listContacts) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(CrmInboxRows.ContactText(commContact));
				gridRow.Cells.Add(CrmInboxRows.PhoneText(commContact));
				gridRow.Cells.Add(CrmInboxRows.CallerIdText(commContact));
				string source=CommFormat.Clean(commContact.ReferralSource,100).Trim();
				gridRow.Cells.Add(source!="" && commContact.IsReferralSourceListed==false ? source+" (not on the practice's list)" : source);
				gridRow.Cells.Add(CommFormat.StatusText(commContact));
				if(_isFactsServed) {
					gridRow.Cells.Add(CommFormat.ReachedText(commContact,timeZoneInfo));
					gridRow.Cells.Add(CommFormat.BookedText(commContact,timeZoneInfo));
				}
				gridRow.Cells.Add(commContact.AssignedUserNum>0 ? _crmUi.FuncUserName(commContact.AssignedUserNum!.Value) : "");
				GridCell gridCellFollowUp=new GridCell(CommFormat.CompactDateTimeText(commContact.FollowUpAt,timeZoneInfo,now));
				if(commContact.FollowUpAt!=null && commContact.FollowUpAt.Value<=now) {
					gridCellFollowUp.Text+=", Due";
					gridCellFollowUp.ColorText=colorDanger;
				}
				gridRow.Cells.Add(gridCellFollowUp);
				gridRow.Cells.Add(commContact.DateTimeLastInbound==null ? "-" : CommFormat.CompactDateTimeText(commContact.DateTimeLastInbound,timeZoneInfo,now));
				gridRow.Cells.Add(string.Join(", ",(commContact.OpenInboxReasons??new List<string>()).Select(CommFormat.InboxReasonText)));
				gridRow.Tag=commContact;
				gridContacts.ListGridRows.Add(gridRow);
			}
			gridContacts.EndUpdate();
			_crmGridFitContacts.Capture();
			gridContacts.Title=CrmContactQuery.TabText(_crmContactTab);
			labelContactsPage.Text=_crmPagerContacts.RangeText(_listContacts.Count);
			butContactsPrevious.IsEnabled=_crmPagerContacts.HasPrevious;
			butContactsNext.IsEnabled=_crmPagerContacts.HasNext;
			ShowContactsEmpty();
			ShowContactTabControls();
		}

		///<summary>The empty list's words in the list's place (12.4).</summary>
		private void ShowContactsEmpty() {
			bool isEmpty=_listContacts.Count==0 && !_crmPagerContacts.HasPrevious;
			CrmEmpty crmEmpty=CrmEmptyState.ForContacts(_crmContactTab,_crmContactFilters);
			gridContacts.Visible=!isEmpty;
			labelContactsEmpty.Visible=isEmpty;
			labelContactsEmptyDetail.Visible=isEmpty && crmEmpty.Detail!="";
			labelContactsEmpty.Text=crmEmpty.Title;
			labelContactsEmptyDetail.Text=crmEmpty.Detail;
			butSearchAll.Visible=isEmpty && crmEmpty.IsSearchAllShown;
			butAddFound.Visible=isEmpty && crmEmpty.AddNumberPhone!="" && _crmUi!.Session.Permissions.CanAddContact;
			butAddFound.Text=crmEmpty.AddNumberText;
			butAddFound.Tag=crmEmpty.AddNumberPhone;
			butOpen.IsEnabled=!isEmpty;
			LayOutContacts();
		}

		///<summary>The filters the tab and the server offer: Status on All only; Reached, Booked, the source filter and sort when served (12.4).</summary>
		private void ShowContactTabControls() {
			if(_crmUi==null) {
				return;
			}
			bool isAll=_crmContactTab==CrmContactTab.All;
			labelStatus.Visible=isAll;
			comboStatus.Visible=isAll;
			labelReached.Visible=_isFactsServed;
			comboReached.Visible=_isFactsServed;
			labelBooked.Visible=_isFactsServed;
			comboBooked.Visible=_isFactsServed;
			labelSource.Visible=IsSourceServed;
			comboSource.Visible=IsSourceServed;
			butClear.Visible=_crmContactFilters.IsFiltered;
			LayOutContacts();
		}

		///<summary>Shows Needs attention's rows with the server's time of the answer that showed them (also called by the gallery). The selection is kept
		///by contact; after an action took the selected row out, the row now in its place is selected (12.3).</summary>
		public void ShowInbox(List<CommInboxRow> listRows,DateTimeOffset serverDateTime,int indexAfterAction=-1) {
			long contactNumSelected=gridInbox.GetSelectedIndex()<0 ? 0 : gridInbox.SelectedTag<CommInboxGridRow>().Row.Contact.ContactNum;
			_timeSpanServerAhead=serverDateTime-_crmUi!.TimeProvider.GetUtcNow();
			_dateTimeInboxRead=serverDateTime;
			_listInboxRows=CommInboxRows.Build(listRows,_crmUi.Session.TimeZone,serverDateTime,_crmUi.FuncUserName);
			bool hasFacts=listRows.Any(x => x.Contact.Contacted!=null || x.Contact.Booking!=null);
			FillInboxColumns(hasFacts);
			CommPracticeSettings? commSettings=_crmUi.SettingsLastRead;
			CrmInboxAge crmInboxAge=new CrmInboxAge(_crmUi.TimeProvider,_timeSpanServerAhead,commSettings?.InboxAmberMinutes,commSettings?.InboxRedMinutes);
			System.Windows.Media.Color colorDanger=UiTheme.GetColorWpf(EnumUiColor.Danger);
			gridInbox.BeginUpdate();
			gridInbox.ListGridRows.Clear();
			foreach(CommInboxGridRow commInboxGridRow in _listInboxRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(commInboxGridRow.Name);
				gridRow.Cells.Add(commInboxGridRow.Phone);
				gridRow.Cells.Add(commInboxGridRow.CallerId);
				gridRow.Cells.Add(commInboxGridRow.Status);
				if(hasFacts) {
					gridRow.Cells.Add(commInboxGridRow.Reached);
					gridRow.Cells.Add(commInboxGridRow.Booked);
				}
				gridRow.Cells.Add(commInboxGridRow.Why);
				gridRow.Cells.Add(commInboxGridRow.Latest);
				CrmWaitLevel crmWaitLevel=crmInboxAge.Level(commInboxGridRow.Row.DateTimeWaitingSince);
				GridCell gridCellWaiting=new GridCell(crmInboxAge.WaitingText(commInboxGridRow.Row.DateTimeWaitingSince));
				if(crmWaitLevel==CrmWaitLevel.Red) {
					gridCellWaiting.ColorText=colorDanger;
				}
				gridRow.Cells.Add(gridCellWaiting);
				gridRow.Cells.Add(CommFormat.CompactDateTimeText(commInboxGridRow.Row.DateTimeWaitingSince,_crmUi.Session.TimeZone,crmInboxAge.Now));
				if(crmWaitLevel==CrmWaitLevel.Amber) {
					gridRow.ColorBackG=UiTheme.GetColorWpf(EnumUiColor.WarningSubtle);
				}
				else if(crmWaitLevel==CrmWaitLevel.Red) {
					gridRow.ColorBackG=UiTheme.GetColorWpf(EnumUiColor.DangerSubtle);
				}
				gridRow.Tag=commInboxGridRow;
				gridInbox.ListGridRows.Add(gridRow);
			}
			gridInbox.EndUpdate();
			_crmGridFitInbox.Capture();
			int indexSelected=_listInboxRows.FindIndex(x => x.Row.Contact.ContactNum==contactNumSelected);
			if(indexSelected<0 && indexAfterAction>=0 && _listInboxRows.Count>0) {
				indexSelected=Math.Min(indexAfterAction,_listInboxRows.Count-1);
			}
			if(indexSelected>=0) {
				gridInbox.SetSelected(indexSelected);
			}
			labelUpdated.Text="Updated "+CommFormat.TimeText(serverDateTime,_crmUi.Session.TimeZone);
			labelInboxPage.Text=_crmPagerInbox.RangeText(_listInboxRows.Count);
			ShowInboxEmpty();
			SetStrip();
		}

		///<summary>Shows Recently closed: one row per closed item, newest first (also called by the gallery).</summary>
		public void ShowClosed(List<CommInboxRow> listRows,DateTimeOffset serverDateTime,IReadOnlyDictionary<long,CommCall>? dictCalls=null,
			IReadOnlyDictionary<long,CommText>? dictTexts=null)
		{
			foreach(KeyValuePair<long,CommCall> keyValuePair in dictCalls??new Dictionary<long,CommCall>()) {
				_dictClosingCalls[keyValuePair.Key]=keyValuePair.Value;//the gallery's calls
			}
			foreach(KeyValuePair<long,CommText> keyValuePair in dictTexts??new Dictionary<long,CommText>()) {
				_dictClosingTexts[keyValuePair.Key]=keyValuePair.Value;//the gallery's texts
			}
			long inboxItemNumSelected=gridClosed.GetSelectedIndex()<0 ? 0 : gridClosed.SelectedTag<CrmClosedRow>().Item.InboxItemNum;
			_dateTimeInboxRead=serverDateTime;
			_listClosedRows=CrmClosedWords.Build(listRows,_crmUi!.Session.TimeZone,_crmUi.FuncUserName,_dictClosingCalls,_dictClosingTexts);
			gridClosed.BeginUpdate();
			gridClosed.ListGridRows.Clear();
			foreach(CrmClosedRow crmClosedRow in _listClosedRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(crmClosedRow.Contact);
				gridRow.Cells.Add(crmClosedRow.CallerId);
				gridRow.Cells.Add(crmClosedRow.Was);
				gridRow.Cells.Add(CommFormat.CompactDateTimeText(crmClosedRow.Item.DateTimeResolved??crmClosedRow.Item.DateTimeLastEvent,_crmUi.Session.TimeZone,
					_crmUi.TimeProvider.GetUtcNow()));
				gridRow.Cells.Add(crmClosedRow.How);
				gridRow.Cells.Add(crmClosedRow.By);
				gridRow.Cells.Add(crmClosedRow.Note);
				gridRow.Tag=crmClosedRow;
				gridClosed.ListGridRows.Add(gridRow);
			}
			gridClosed.EndUpdate();
			_crmGridFitClosed.Capture();
			int indexSelected=_listClosedRows.FindIndex(x => x.Item.InboxItemNum==inboxItemNumSelected);
			if(indexSelected>=0) {
				gridClosed.SetSelected(indexSelected);
			}
			labelUpdated.Text="Updated "+CommFormat.TimeText(serverDateTime,_crmUi.Session.TimeZone);
			labelInboxPage.Text=_crmPagerClosed.RangeText(listRows.Count);//a page is of contacts, as the API pages
			ShowInboxEmpty();
			SetStrip();
		}

		///<summary>For the gallery: Recently closed as the view, without reading anything.</summary>
		public void ShowClosedView() {
			_isClosedView=true;
			CloseBox(isRefreshing:false);
			FillStrip();
			ShowInboxEmpty();
		}

		///<summary>For the gallery: selects a row of Needs attention, as a click does.</summary>
		public void SelectInboxRow(int index) {
			if(index>=0 && index<gridInbox.ListGridRows.Count) {
				gridInbox.SetSelected(index);
				SetStrip();
			}
		}

		///<summary>For the gallery: selects a row of Recently closed, as a click does.</summary>
		public void SelectClosedRow(int index) {
			if(index>=0 && index<gridClosed.ListGridRows.Count) {
				gridClosed.SetSelected(index);
				SetStrip();
			}
		}

		private void ShowInboxEmpty() {
			CrmEmpty crmEmpty=_isClosedView ? CrmEmptyState.RecentlyClosed(comboClosedDays.GetSelected<int>()) : CrmEmptyState.NeedsAttention();
			CrmPager crmPager=_isClosedView ? _crmPagerClosed : _crmPagerInbox;
			bool isEmpty=(_isClosedView ? _listClosedRows.Count : _listInboxRows.Count)==0 && !crmPager.HasPrevious;
			gridInbox.Visible=!_isClosedView && !isEmpty;
			gridClosed.Visible=_isClosedView && !isEmpty;
			labelInboxEmpty.Visible=isEmpty;
			labelInboxEmptyDetail.Visible=isEmpty && crmEmpty.Detail!="";
			labelInboxEmpty.Text=crmEmpty.Title;
			labelInboxEmptyDetail.Text=crmEmpty.Detail;
			butInboxPrevious.IsEnabled=crmPager.HasPrevious;
			butInboxNext.IsEnabled=crmPager.HasNext;
			LayOutInbox();
		}

		///<summary>On a call now (12.3, item 1): a grid at most three rows high while a call is going on, one line when they cannot be seen, nothing when
		///live calls are off or none is going on (also called by the gallery).</summary>
		public void ShowLive(CommLiveCallList? commLiveCallList) {
			_commLiveCallList=commLiveCallList;
			CrmLiveBandMode crmLiveBandMode=_crmUi==null || !_crmUi.Session.Permissions.CanSeeLiveCalls ? CrmLiveBandMode.Hidden
				: CrmLiveCalls.Mode(commLiveCallList);
			long callNumSelected=gridLive.GetSelectedIndex()<0 ? 0 : gridLive.SelectedTag<CrmLiveRow>().Call.CallNum;
			gridLive.BeginUpdate();
			gridLive.ListGridRows.Clear();
			if(crmLiveBandMode==CrmLiveBandMode.Rows) {
				foreach(CrmLiveRow crmLiveRow in CrmLiveCalls.Rows(commLiveCallList!)) {
					GridRow gridRow=new GridRow();
					gridRow.Cells.Add(crmLiveRow.Caller);
					gridRow.Cells.Add(crmLiveRow.CallerId);
					gridRow.Cells.Add(crmLiveRow.State);
					gridRow.Cells.Add(crmLiveRow.Time);
					gridRow.Tag=crmLiveRow;
					gridLive.ListGridRows.Add(gridRow);
				}
			}
			gridLive.EndUpdate();
			int indexSelected=gridLive.ListGridRows.FindIndex(x => ((CrmLiveRow)x.Tag).Call.CallNum==callNumSelected);
			if(gridLive.ListGridRows.Count>0) {
				gridLive.SetSelected(Math.Max(0,indexSelected));
			}
			gridLive.Visible=crmLiveBandMode==CrmLiveBandMode.Rows;
			butLiveOpen.Visible=crmLiveBandMode==CrmLiveBandMode.Rows;
			labelLiveStale.Visible=crmLiveBandMode==CrmLiveBandMode.Stale;
			labelLiveStale.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			SetLiveButton();
			LayOutInbox();
		}

		private CrmLiveRow? GetLiveSelected() {
			return gridLive.GetSelectedIndex()<0 ? null : gridLive.SelectedTag<CrmLiveRow>();
		}

		private void SetLiveButton() {
			CrmLiveRow? crmLiveRow=GetLiveSelected();
			butLiveOpen.Text=crmLiveRow==null || crmLiveRow.IsKnownContact ? CrmLiveCalls.TextOpen : CrmLiveCalls.TextAddAndOpen;
			butLiveOpen.IsEnabled=crmLiveRow!=null && (crmLiveRow.IsKnownContact || (_crmUi!=null && _crmUi.Session.CanWrite
				&& _crmUi.Session.Permissions.CanAddContact));
		}

		///<summary>The strip's buttons for the selected row (CrmInboxStrip): always there in the same order, enabled for the row.</summary>
		private void SetStrip() {
			if(_crmUi==null || _toolBarButtonLead==null) {
				return;
			}
			if(_isClosedView) {
				bool isSelected=gridClosed.GetSelectedIndex()>=0;
				_toolBarButtonReopen!.IsEnabled=isSelected && _crmUi.Session.CanWrite;
				_toolBarButtonOpenClosed!.IsEnabled=isSelected;
				return;
			}
			CommInboxGridRow? commInboxGridRow=gridInbox.GetSelectedIndex()<0 ? null : gridInbox.SelectedTag<CommInboxGridRow>();
			CrmInboxStrip crmInboxStrip=CrmInboxStrip.For(commInboxGridRow?.Row,_crmUi.Session.Permissions,_crmUi.Session.CanWrite);
			foreach(ToolBarButton toolBarButton in new[] { _toolBarButtonLead,_toolBarButtonPatient!,_toolBarButtonSpam!,_toolBarButtonBusiness! }) {
				toolBarButton.Visibility=crmInboxStrip.IsStatusShown ? Visibility.Visible : Visibility.Collapsed;
				toolBarButton.SetTogglePushed(crmInboxStrip.Pushed==(string)toolBarButton.Tag);
			}
			_toolBarButtonLead.IsEnabled=crmInboxStrip.IsLeadEnabled;
			_toolBarButtonPatient!.IsEnabled=crmInboxStrip.IsPatientEnabled;
			_toolBarButtonSpam!.IsEnabled=crmInboxStrip.IsSpamEnabled;
			_toolBarButtonBusiness!.IsEnabled=crmInboxStrip.IsBusinessEnabled;
			_toolBarButtonOpen!.IsEnabled=crmInboxStrip.IsOpenEnabled;
			_toolBarButtonHandle!.Visibility=crmInboxStrip.IsHandleShown ? Visibility.Visible : Visibility.Collapsed;
			_toolBarButtonHandle.IsEnabled=crmInboxStrip.IsHandleEnabled;
			if(_crmInboxBox!=CrmInboxBox.MarkHandled && _crmInboxBox!=CrmInboxBox.AddNote) {
				_toolBarButtonHandle.Text=crmInboxStrip.HandleText;
			}
			_toolBarButtonHandle.SetTogglePushed(_crmInboxBox==CrmInboxBox.MarkHandled || _crmInboxBox==CrmInboxBox.AddNote);
			_toolBarButtonNotAFit!.Visibility=crmInboxStrip.IsNotAFitShown ? Visibility.Visible : Visibility.Collapsed;
			_toolBarButtonNotAFit.IsEnabled=crmInboxStrip.IsNotAFitEnabled;
			_toolBarButtonNotAFit.SetTogglePushed(_crmInboxBox==CrmInboxBox.NotAFit);
		}

		///<summary>Shows calls (also called by the gallery). Caller says who it is, Caller ID what the phone company sends (docs/specs/no-api-question.md, section 3).</summary>
		public void ShowCalls(List<CommCall> listCalls,bool isAppend) {
			if(!isAppend) {
				_listCalls.Clear();
			}
			HashSet<long> hashSetShown=new HashSet<long>(_listCalls.Select(x => x.CallNum));
			_listCalls.AddRange(listCalls.Where(x => hashSetShown.Add(x.CallNum)));
			gridCalls.BeginUpdate();
			gridCalls.ListGridRows.Clear();
			foreach(CommCall commCall in _listCalls) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(CommFormat.DateTimeText(commCall.DateTimeStart,_crmUi!.Session.TimeZone));
				gridRow.Cells.Add(CommFormat.DirectionText(commCall.Direction));
				gridRow.Cells.Add(CommFormat.FormatPhone(commCall.Phone));
				gridRow.Cells.Add(CallerText(CommExtras.GetContactName(commCall),commCall.PatNum));
				gridRow.Cells.Add(CrmInboxRows.CallerIdText(commCall.CallerName));
				gridRow.Cells.Add(commCall.State=="Ended" ? CommFormat.OutcomeText(commCall.Outcome) : commCall.State);
				gridRow.Cells.Add(CommFormat.DurationText(commCall.Duration));
				gridRow.Cells.Add(commCall.AnsweredByUserNum>0 ? _crmUi.FuncUserName(commCall.AnsweredByUserNum!.Value) : "");
				gridRow.Cells.Add(commCall.HasRecording==true ? "Yes" : "");
				gridRow.Tag=commCall;
				gridCalls.ListGridRows.Add(gridRow);
			}
			gridCalls.EndUpdate();
		}

		public void ShowVoicemails(List<CommVoicemail> listVoicemails,bool isAppend) {
			if(!isAppend) {
				_listVoicemails.Clear();
			}
			HashSet<long> hashSetShown=new HashSet<long>(_listVoicemails.Select(x => x.VoicemailNum));
			_listVoicemails.AddRange(listVoicemails.Where(x => hashSetShown.Add(x.VoicemailNum)));
			gridVoicemail.BeginUpdate();
			gridVoicemail.ListGridRows.Clear();
			foreach(CommVoicemail commVoicemail in _listVoicemails) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(CommFormat.DateTimeText(commVoicemail.DateTimeLeft,_crmUi!.Session.TimeZone));
				gridRow.Cells.Add(CommFormat.FormatPhone(commVoicemail.Phone));
				gridRow.Cells.Add(CallerText(CommExtras.GetContactName(commVoicemail),commVoicemail.PatNum));
				gridRow.Cells.Add(commVoicemail.Mailbox??"");
				gridRow.Cells.Add(CommFormat.DurationText(commVoicemail.Duration));
				gridRow.Cells.Add((commVoicemail.HeardByUserNums??new List<long>()).Contains(_crmUi.Session.UserNum) ? "Yes" : "");
				gridRow.Cells.Add(commVoicemail.IsAvailable==false ? "No longer on the phone system" : CommTimelineRows.OneLine(commVoicemail.Transcript));
				gridRow.Tag=commVoicemail;
				gridVoicemail.ListGridRows.Add(gridRow);
			}
			gridVoicemail.EndUpdate();
		}

		///<summary>The Sync tab (12.4.2), one row per source the API reads (also called by the gallery).</summary>
		public void ShowSync(GetCommStatusResponse getCommStatusResponse) {
			List<CrmSyncRow> listRows=CrmSyncRows.Build(getCommStatusResponse,_crmUi!.Session.TimeZone);
			gridSync.BeginUpdate();
			gridSync.ListGridRows.Clear();
			foreach(CrmSyncRow crmSyncRow in listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(crmSyncRow.Source);
				gridRow.Cells.Add(crmSyncRow.State);
				gridRow.Cells.Add(crmSyncRow.LastGoodRead);
				gridRow.Cells.Add(crmSyncRow.Problem);
				gridRow.Cells.Add(crmSyncRow.Stored);
				gridRow.Cells.Add(crmSyncRow.Unusable);
				if(crmSyncRow.IsProblem) {
					gridRow.ColorBackG=UiTheme.GetColorWpf(EnumUiColor.DangerSubtle);
				}
				gridSync.ListGridRows.Add(gridRow);
			}
			gridSync.EndUpdate();
			gridSync.Visible=listRows.Count>0;
			labelSyncEmpty.Visible=listRows.Count==0;
			labelSyncEmpty.Text=CrmSyncRows.Empty;
		}

		///<summary>The Caller column: the call's contact name when the server gives one (crm.md 11.8), else the program's patient; "" for neither, the number has a column of its own.</summary>
		private string CallerText(string contactName,long? patNum) {
			if(contactName!="") {
				return contactName;
			}
			return patNum>0 ? _crmUi!.FuncPatientName(patNum.Value) : "";
		}
		#endregion Columns and rows

		#region Layout
		///<summary>Lays out label-and-field pairs left to right on the grid's pitch, wrapping to the next row where the width ends (the module's narrowest
		///width at 150%: a third row rather than a cut, 12.11). A null in the list starts a new row. Returns the y below the last row.</summary>
		private static double LayOutFlow(List<FrameworkElement[]?> listGroups,double widthAvailable,double yStart) {
			double x=Pad;
			double y=yStart;
			bool isRowEmpty=true;
			foreach(FrameworkElement[]? arrayElements in listGroups) {
				if(arrayElements==null) {
					if(!isRowEmpty) {
						x=Pad;
						y+=Pitch;
						isRowEmpty=true;
					}
					continue;
				}
				List<FrameworkElement> listShown=arrayElements.Where(e => e.Visibility==Visibility.Visible).ToList();
				if(listShown.Count==0) {
					continue;
				}
				double width=listShown.Sum(e => e.Width)+LabelGap*(listShown.Count-1);
				if(!isRowEmpty && x+width>widthAvailable-Pad) {
					x=Pad;
					y+=Pitch;
				}
				foreach(FrameworkElement frameworkElement in listShown) {
					frameworkElement.HorizontalAlignment=HorizontalAlignment.Left;
					frameworkElement.VerticalAlignment=VerticalAlignment.Top;
					frameworkElement.Margin=new Thickness(x,y,0,0);
					x+=frameworkElement.Width+LabelGap;
				}
				x+=Pad*2-LabelGap;
				isRowEmpty=false;
			}
			return isRowEmpty ? y : y+Pitch;
		}

		private static void Place(FrameworkElement frameworkElement,double x,double y,double width,double height) {
			frameworkElement.HorizontalAlignment=HorizontalAlignment.Left;
			frameworkElement.VerticalAlignment=VerticalAlignment.Top;
			frameworkElement.Margin=new Thickness(x,y,0,0);
			frameworkElement.Width=Math.Max(0,width);
			frameworkElement.Height=Math.Max(0,height);
		}

		private void gridInboxPanel_SizeChanged(object sender,SizeChangedEventArgs e) {
			LayOutInbox();
		}

		private void gridContactsPanel_SizeChanged(object sender,SizeChangedEventArgs e) {
			LayOutContacts();
		}

		///<summary>The Inbox tab top to bottom (12.3, 12.16): the band, the view row, the action strip (or, in its row, the box open in its place), the
		///list, Previous and Next under it.</summary>
		private void LayOutInbox() {
			double width=gridInboxPanel.ActualWidth>0 ? gridInboxPanel.ActualWidth : (double.IsNaN(gridInboxPanel.Width) ? 0 : gridInboxPanel.Width);
			double height=gridInboxPanel.ActualHeight>0 ? gridInboxPanel.ActualHeight : (double.IsNaN(gridInboxPanel.Height) ? 0 : gridInboxPanel.Height);
			if(width<=0 || height<=0) {
				return;
			}
			double y=Pad;
			if(gridLive.Visible) {
				double heightLive=FieldHeight*4+4;//the title, the header and three rows
				Place(gridLive,Pad,y,Math.Min(gridLive.Columns.WidthAll()+20,width-Pad*3-butLiveOpen.Width),heightLive);
				Place(butLiveOpen,gridLive.Margin.Left+gridLive.Width+Pad,y,butLiveOpen.Width,ButtonHeight);
				y+=heightLive+Pad;
			}
			else if(labelLiveStale.Visible) {
				Place(labelLiveStale,Pad,y,width-Pad*2,FieldHeight);
				y+=Pitch;
			}
			bool isClosed=_isClosedView;
			labelOrder.Visible=!isClosed;
			radioNewest.Visible=!isClosed;
			radioWaiting.Visible=!isClosed;
			labelWhy.Visible=!isClosed;
			comboWhy.Visible=!isClosed;
			labelInboxAssigned.Visible=!isClosed;
			comboInboxAssigned.Visible=!isClosed;
			labelInLast.Visible=isClosed;
			comboClosedDays.Visible=isClosed;
			labelDays.Visible=isClosed;
			labelUpdated.Visible=_dateTimeInboxRead!=null;
			toolBarView.Width=Math.Ceiling(ToolBarWidth(toolBarView));
			List<FrameworkElement[]?> listGroups=new List<FrameworkElement[]?> {
				new FrameworkElement[] { toolBarView },
				new FrameworkElement[] { labelOrder,radioNewest,radioWaiting },
				new FrameworkElement[] { labelInLast,comboClosedDays,labelDays },
				new FrameworkElement[] { labelWhy,comboWhy },
				new FrameworkElement[] { labelInboxAssigned,comboInboxAssigned },
			};
			double yAfter=LayOutFlow(listGroups,width-labelUpdated.Width-Pad,y);
			Place(labelUpdated,width-Pad-labelUpdated.Width,y,labelUpdated.Width,FieldHeight);
			y=yAfter+Pad-(Pitch-FieldHeight);
			//The action strip directly above the list, the first thing over the rows (owner, 2026-12-02; 12.16). While a box is open it takes the
			//strip's own row, the same height, so nothing below moves.
			toolBarStrip.Visibility=_crmInboxBox==CrmInboxBox.None ? Visibility.Visible : Visibility.Collapsed;
			Place(toolBarStrip,Pad,y,Math.Max(0,Math.Min(Math.Ceiling(ToolBarWidth(toolBarStrip)),width-Pad*2)),StripHeight);
			LayOutBox(y,width);
			y+=StripHeight+Pad;
			//The list down to the paging row, which stays under the list (12.15, answer 3).
			double yPaging=height-Pad-ButtonHeight;
			double heightList=Math.Max(FieldHeight*3,yPaging-Pad-y);
			foreach(FrameworkElement frameworkElement in new FrameworkElement[] { gridInbox,gridClosed }) {
				Place(frameworkElement,Pad,y,width-Pad*2,heightList);
			}
			Place(labelInboxEmpty,Pad,y,width-Pad*2,FieldHeight);
			Place(labelInboxEmptyDetail,Pad,y+Pitch,width-Pad*2,FieldHeight);
			double xPaging=width-Pad-butInboxNext.Width;
			Place(butInboxNext,xPaging,yPaging,butInboxNext.Width,ButtonHeight);
			xPaging-=labelInboxPage.Width+LabelGap;
			Place(labelInboxPage,xPaging,yPaging,labelInboxPage.Width,ButtonHeight);
			xPaging-=butInboxPrevious.Width+LabelGap;
			Place(butInboxPrevious,xPaging,yPaging,butInboxPrevious.Width,ButtonHeight);
		}

		///<summary>The width a label's text needs in the label's own font.</summary>
		private static double TextWidth(WpfControls.UI.Label label) {
			System.Windows.Controls.TextBlock textBlock=new System.Windows.Controls.TextBlock {
				Text=label.Text,
				FontFamily=label.textBlock.FontFamily,
				FontSize=label.textBlock.FontSize,
				FontWeight=label.textBlock.FontWeight,
			};
			textBlock.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
			Thickness thicknessMargin=label.textBlock.Margin;
			Thickness thicknessPadding=label.textBlock.Padding;
			//A label's slack, as the layout grid's fit allows for a font drawn a little wider on screen (right-aligned: the slack is before the text).
			return Math.Ceiling(textBlock.DesiredSize.Width+thicknessMargin.Left+thicknessMargin.Right+thicknessPadding.Left+thicknessPadding.Right)+LabelGap*2;
		}

		///<summary>The toolbar's width for its buttons shown.</summary>
		private static double ToolBarWidth(WpfControls.UI.ToolBar toolBar) {
			double width=0;
			//The buttons and the separators (a Grid each, ToolBar.AddSeparator).
			foreach(UIElement uIElement in FindChildren<UIElement>(toolBar).Where(x => x is ToolBarButton || x is System.Windows.Controls.Grid)) {
				if(uIElement.Visibility!=Visibility.Visible) {
					continue;
				}
				uIElement.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
				width+=uIElement.DesiredSize.Width;
			}
			return Math.Max(40,width+4);
		}

		private static IEnumerable<T> FindChildren<T>(DependencyObject dependencyObject) where T:DependencyObject {
			if(dependencyObject is WpfControls.UI.ToolBar toolBar) {
				foreach(object child in toolBar.stackPanel.Children) {
					if(child is T t) {
						yield return t;
					}
				}
			}
		}

		///<summary>The box in place, in the strip's own row while it is open (12.16): its label, its field, Done and Cancel, and a refusal's message after
		///them to the row's end (whole in its tool tip). The row is the strip's height, so opening the box moves nothing.</summary>
		private void LayOutBox(double y,double width) {
			bool isOpen=_crmInboxBox!=CrmInboxBox.None;
			bool isNotAFit=_crmInboxBox==CrmInboxBox.NotAFit;
			labelBox.Visible=isOpen;
			textBox.Visible=isOpen && !isNotAFit;
			comboBoxWhy.Visible=isNotAFit;
			labelBoxNote.Visible=isNotAFit;
			textBoxNote.Visible=isNotAFit;
			butBoxDone.Visible=isOpen;
			butBoxCancel.Visible=isOpen;
			labelBoxProblem.Visible=isOpen && labelBoxProblem.Text!="";
			labelBoxProblem.ToolTip=labelBoxProblem.Text=="" ? null : labelBoxProblem.Text;
			double yField=y+(StripHeight-FieldHeight)/2;
			double yButton=y+(StripHeight-ButtonHeight)/2;
			double widthButtons=Pad+butBoxDone.Width+Pad+butBoxCancel.Width;
			double x=Pad;
			double widthLabel=isOpen ? TextWidth(labelBox) : labelBox.Width;
			Place(labelBox,x,yField,widthLabel,FieldHeight);
			x+=widthLabel+LabelGap;
			if(isNotAFit) {
				Place(comboBoxWhy,x,yField,comboBoxWhy.Width,FieldHeight);
				x+=comboBoxWhy.Width+Pad;
				Place(labelBoxNote,x,yField,labelBoxNote.Width,FieldHeight);
				x+=labelBoxNote.Width+LabelGap;
				double widthNote=Math.Max(WidthNoteLeast,Math.Min(400,width-Pad-x-widthButtons));
				Place(textBoxNote,x,yField,widthNote,FieldHeight);
				x+=widthNote;
			}
			else {
				double widthText=Math.Max(120,Math.Min(500,width-Pad-x-widthButtons));
				Place(textBox,x,yField,widthText,FieldHeight);
				x+=widthText;
			}
			x+=Pad;
			Place(butBoxDone,x,yButton,butBoxDone.Width,ButtonHeight);
			x+=butBoxDone.Width+Pad;
			Place(butBoxCancel,x,yButton,butBoxCancel.Width,ButtonHeight);
			x+=butBoxCancel.Width+Pad;
			Place(labelBoxProblem,x,yField,Math.Max(0,width-Pad-x),FieldHeight);
		}

		///<summary>The contact tabs (12.4, 12.16): the two filter rows (wrapping where too narrow), Open, the list, Previous and Next.</summary>
		private void LayOutContacts() {
			double width=gridContactsPanel.ActualWidth>0 ? gridContactsPanel.ActualWidth : (double.IsNaN(gridContactsPanel.Width) ? 0 : gridContactsPanel.Width);
			double height=gridContactsPanel.ActualHeight>0 ? gridContactsPanel.ActualHeight
				: (double.IsNaN(gridContactsPanel.Height) ? 0 : gridContactsPanel.Height);
			if(width<=0 || height<=0) {
				return;
			}
			List<FrameworkElement[]?> listGroups=new List<FrameworkElement[]?> {
				new FrameworkElement[] { labelSearch,textSearch },
				new FrameworkElement[] { labelStatus,comboStatus },
				new FrameworkElement[] { labelAssigned,comboAssigned },
				new FrameworkElement[] { labelReached,comboReached },
				new FrameworkElement[] { labelBooked,comboBooked },
				null,
				new FrameworkElement[] { labelSource,comboSource },
				new FrameworkElement[] { checkFollowUpDue },
				new FrameworkElement[] { labelSort,comboSort },
				new FrameworkElement[] { butFilter,butClear },
			};
			double widthAddNumber=butAddNumber.Visible ? butAddNumber.Width+Pad : 0;
			//TOOLBAR-ROWS (owner, 2026-12-20: no button alone on a row): Open is in the last filter row, the row directly above the list (owner,
			//2026-12-02; 12.16), at its right end before Add a number; the filters end before them.
			double y=LayOutFlow(listGroups,width-widthAddNumber-butOpen.Width-Pad,Pad);
			double xRight=width-Pad-butAddNumber.Width;
			Place(butAddNumber,xRight,y-Pitch-0.5,butAddNumber.Width,ButtonHeight);
			if(butAddNumber.Visible) {
				xRight-=Pad;
			}
			else {
				xRight=width-Pad;
			}
			Place(butOpen,xRight-butOpen.Width,y-Pitch-0.5,butOpen.Width,ButtonHeight);
			foreach(FrameworkElement frameworkElement in new FrameworkElement[] { butFilter,butClear }) {
				frameworkElement.Height=ButtonHeight;
				frameworkElement.Margin=new Thickness(frameworkElement.Margin.Left,frameworkElement.Margin.Top-0.5,0,0);
			}
			y+=Pad-(Pitch-FieldHeight);
			//The paging stays under the list (12.15, answer 3).
			double yBottom=height-Pad-ButtonHeight;
			Place(gridContacts,Pad,y,width-Pad*2,Math.Max(FieldHeight*3,yBottom-Pad-y));
			Place(labelContactsEmpty,Pad,y,width-Pad*2,FieldHeight);
			Place(labelContactsEmptyDetail,Pad,y+Pitch,width-Pad*2,FieldHeight);
			double yEmptyButtons=labelContactsEmptyDetail.Visible ? y+Pitch*2 : y+Pitch;
			Place(butSearchAll,Pad,yEmptyButtons,butSearchAll.Width,ButtonHeight);
			Place(butAddFound,butSearchAll.Visible ? Pad*2+butSearchAll.Width : Pad,yEmptyButtons,butAddFound.Width,ButtonHeight);
			double x=Pad;
			Place(butContactsPrevious,x,yBottom,butContactsPrevious.Width,ButtonHeight);
			x+=butContactsPrevious.Width+LabelGap;
			Place(labelContactsPage,x,yBottom,labelContactsPage.Width,ButtonHeight);
			x+=labelContactsPage.Width+LabelGap;
			Place(butContactsNext,x,yBottom,butContactsNext.Width,ButtonHeight);
		}
		#endregion Layout

		#region Reading
		private CrmContactFilters ReadFilters() {
			_crmContactFilters.Search=textSearch.Text;
			_crmContactFilters.Status=comboStatus.Visible ? comboStatus.GetSelected<string>() : "";
			_crmContactFilters.AssignedUserNum=comboAssigned.GetSelected<long?>();
			_crmContactFilters.Reached=comboReached.Visible ? comboReached.GetSelected<string>() : "";
			_crmContactFilters.Booked=comboBooked.Visible ? comboBooked.GetSelected<string>() : "";
			_crmContactFilters.Source=comboSource.Visible && comboSource.SelectedIndex>0 ? comboSource.GetSelected<string>() : null;
			_crmContactFilters.IsFollowUpDue=checkFollowUpDue.Checked==true;
			_crmContactFilters.Sort=comboSort.GetSelected<string>();
			return _crmContactFilters;
		}

		///<summary>The filter controls from the filters (a tab chosen clears them; the gallery sets them).</summary>
		private void SetFiltersFromState() {
			textSearch.Text=_crmContactFilters.Search;
			comboStatus.SelectedIndex=Math.Max(0,comboStatus.Items.GetAll<string>().IndexOf(_crmContactFilters.Status));
			comboAssigned.SelectedIndex=Math.Max(0,IndexOfValue(comboAssigned,_crmContactFilters.AssignedUserNum,0));
			comboReached.SelectedIndex=Math.Max(0,comboReached.Items.GetAll<string>().IndexOf(_crmContactFilters.Reached));
			comboBooked.SelectedIndex=Math.Max(0,comboBooked.Items.GetAll<string>().IndexOf(_crmContactFilters.Booked));
			comboSource.SelectedIndex=Math.Max(0,IndexOfValue(comboSource,_crmContactFilters.Source,0));
			checkFollowUpDue.Checked=_crmContactFilters.IsFollowUpDue;
			comboSort.SelectedIndex=Math.Max(0,comboSort.Items.GetAll<string>().IndexOf(_crmContactFilters.Sort));
		}

		private async System.Threading.Tasks.Task ReadContactsAsync(int offset) {
			object tabRead=tabControl.SelectedItem;
			CrmContactFilters crmContactFilters=ReadFilters();
			string problem=CrmContactQuery.GetProblem(crmContactFilters);
			if(problem!="") {
				ListIsRead(tabRead);
				MsgBox.Show(problem);
				return;
			}
			CommContactQuery commContactQuery=CrmContactQuery.Build(_crmContactTab,crmContactFilters,offset,_isFactsServed,IsSourceServed);
			CrmUi crmUi=_crmUi!;
			(CommContactList commContactList,CommPracticeSettings? commSettings)=await CrmUi.RunAsync(this,() => (crmUi.Client.ListContacts(commContactQuery),
				crmUi.GetSettingsCached()));
			if(crmUi!=_crmUi) {//somebody else signed in meanwhile
				return;
			}
			if(commContactList.Items.Count==0 && offset>0) {
				_crmPagerContacts.Read(offset,0,"");
				ListIsRead(tabRead);
				MsgBox.Show("There are no more contacts.");
				butContactsNext.IsEnabled=false;
				return;
			}
			_crmPagerContacts.Read(offset,commContactList.Items.Count,commContactList.Next);
			ShowContacts(commContactList.Items,offset);
			FillSourceCombo(commSettings);
			FillSortCombo();
			ListIsRead(tabRead);
		}

		///<summary>Reads the inbox view shown (and the settings with its colours, and On a call now). isFromTimer: the refresh's interval, which waits
		///while a box is open, at most two minutes. offset: a page (Previous, Next), else the page shown.</summary>
		private async System.Threading.Tasks.Task ReadInboxAsync(bool isFromTimer,int? offset,int indexAfterAction=-1) {
			if(_isLoadingInbox) {
				return;
			}
			if(isFromTimer && CrmInboxBoxWait.IsWaiting(_crmInboxBox==CrmInboxBox.None ? (DateTimeOffset?)null : _dateTimeBoxOpened,_crmUi!.TimeProvider.GetUtcNow())) {
				_isRefreshWaiting=true;
				return;
			}
			_isRefreshWaiting=false;
			_isLoadingInbox=true;
			object tabRead=tabControl.SelectedItem;
			CrmUi crmUi=_crmUi!;
			try {
				bool isClosed=_isClosedView;
				CrmPager crmPager=isClosed ? _crmPagerClosed : _crmPagerInbox;
				int offsetRead=offset??crmPager.Offset;
				CommInboxQuery commInboxQuery=new CommInboxQuery {
					IsClosed=isClosed,
					ClosedDays=comboClosedDays.GetSelected<int>(),
					Reason=isClosed ? null : comboWhy.GetSelected<string>(),
					AssignedUserNum=isClosed ? null : comboInboxAssigned.GetSelected<long?>(),
					Sort=radioWaiting.Checked ? "Waiting" : "Newest",
					Offset=offsetRead,
				};
				Dictionary<long,CommCall> dictCallsKnown=new Dictionary<long,CommCall>(_dictClosingCalls);
				Dictionary<long,CommText> dictTextsKnown=new Dictionary<long,CommText>(_dictClosingTexts);
				bool canReadText=crmUi.Session.Permissions.CanReadText;
				bool canSeeLive=crmUi.Session.Permissions.CanSeeLiveCalls && !isClosed;
				//While the box is open its list is read again in the background: the box is kept with what was typed (12.3).
				UIElement uIElementBusy=_crmInboxBox==CrmInboxBox.None ? (UIElement)gridInboxPanel : gridInbox;
				InboxRead inboxRead=await CrmUi.RunAsync(uIElementBusy,() => {
					InboxRead inboxReadNew=new InboxRead(crmUi.Client.ListInbox(commInboxQuery),crmUi.GetSettingsCached());
					if(canSeeLive) {
						try {
							inboxReadNew.LiveCalls=crmUi.GetLiveCallsCached();
						}
						catch(ApiException ex) {
							ApiLog.Write("The CRM could not read the calls going on now: "+ex.GetType().Name+" "+ex.Status);
						}
					}
					if(isClosed) {
						//The call that closed an item on its own: one getCommCall per row shown (12.9), each read once.
						foreach(long callNum in inboxReadNew.List.Items.SelectMany(x => x.Items).Where(x => !x.IsOpen)
							.Select(CrmClosedWords.GetClosingCallNum).Where(x => x!=null).Select(x => x!.Value).Distinct()
							.Where(x => !dictCallsKnown.ContainsKey(x)).Take(CommClient.PageSize))
						{
							try {
								inboxReadNew.Calls[callNum]=crmUi.Client.GetCall(callNum);
							}
							catch(ApiException ex) when(ex.Status==404 || ex is ApiForbiddenException) {
								//Gone or not allowed: the row says "staff called back" without the call's details.
							}
						}
						//CRM-2 (14.7): the text that closed an item on its own, one getCommText per row shown, each once (Text Message View).
						if(canReadText) {
							foreach(long textNum in inboxReadNew.List.Items.SelectMany(x => x.Items).Where(x => !x.IsOpen)
								.Select(CrmClosedWords.GetClosingTextNum).Where(x => x!=null).Select(x => x!.Value).Distinct()
								.Where(x => !dictTextsKnown.ContainsKey(x)).Take(CommClient.PageSize))
							{
								try {
									inboxReadNew.Texts[textNum]=crmUi.Client.GetText(textNum);
								}
								catch(ApiException ex) when(ex.Status==404 || ex is ApiForbiddenException) {
									//Gone or not allowed: the row says "staff texted them" at the item's close time.
								}
							}
						}
					}
					return inboxReadNew;
				});
				foreach(KeyValuePair<long,CommCall> keyValuePair in inboxRead.Calls) {
					_dictClosingCalls[keyValuePair.Key]=keyValuePair.Value;
				}
				foreach(KeyValuePair<long,CommText> keyValuePair in inboxRead.Texts) {
					_dictClosingTexts[keyValuePair.Key]=keyValuePair.Value;
				}
				crmPager.Read(offsetRead,inboxRead.List.Items.Count,inboxRead.List.Next);
				if(crmUi!=_crmUi) {
					return;//somebody else signed in while reading
				}
				if(isClosed!=_isClosedView) {
					return;//the view changed while reading
				}
				if(canSeeLive) {
					ShowLive(inboxRead.LiveCalls);
				}
				if(isClosed) {
					ShowClosed(inboxRead.List.Items,inboxRead.List.ServerDateTime);
				}
				else {
					ShowInbox(inboxRead.List.Items,inboxRead.List.ServerDateTime,indexAfterAction);
				}
				ListIsRead(tabRead);
			}
			finally {
				_isLoadingInbox=false;
				if(IsNothingRead && _crmUi!=null && crmUi!=_crmUi && IsInboxShown) {
					RefreshShown();//what the one who signed in meanwhile asked for did not go out while this was read
				}
			}
		}

		///<summary>One read of the inbox tab, on the background thread.</summary>
		private sealed class InboxRead {
			public CommInboxList List { get; }
			public CommPracticeSettings? Settings { get; }
			public CommLiveCallList? LiveCalls { get; set; }
			public Dictionary<long,CommCall> Calls { get; }=new Dictionary<long,CommCall>();
			public Dictionary<long,CommText> Texts { get; }=new Dictionary<long,CommText>();

			public InboxRead(CommInboxList commInboxList,CommPracticeSettings? commSettings) {
				List=commInboxList;
				Settings=commSettings;
			}
		}

		private async System.Threading.Tasks.Task ReadSyncAsync() {
			object tabRead=tabControl.SelectedItem;
			CrmUi crmUi=_crmUi!;
			GetCommStatusResponse getCommStatusResponse=await CrmUi.RunAsync(this,() => crmUi.Client.GetStatus());
			if(crmUi!=_crmUi) {//somebody else signed in meanwhile
				return;
			}
			ShowSync(getCommStatusResponse);
			ListIsRead(tabRead);
		}

		private CommCallQuery? GetCallQuery(TextVDate textFrom,TextVDate textTo,int offset) {
			if(!textFrom.IsValid() || !textTo.IsValid()) {
				ListIsRead(tabControl.SelectedItem);
				MsgBox.Show("Fix the date that is not valid.");
				return null;
			}
			TimeZoneInfo timeZoneInfo=_crmUi!.Session.TimeZone;
			return new CommCallQuery {
				From=textFrom.Value==DateTime.MinValue ? (DateTimeOffset?)null : CommFormat.FromPractice(textFrom.Value.Date,timeZoneInfo),
				To=textTo.Value==DateTime.MinValue ? (DateTimeOffset?)null : CommFormat.FromPractice(textTo.Value.Date.AddDays(1),timeZoneInfo),
				Offset=offset,
			};
		}

		private async System.Threading.Tasks.Task ReadCallsAsync(bool isMore) {
			object tabRead=tabControl.SelectedItem;
			CommCallQuery? commCallQuery=GetCallQuery(textCallsFrom,textCallsTo,isMore ? _listCalls.Count : 0);
			if(commCallQuery==null) {
				return;
			}
			commCallQuery.Direction=comboDirection.GetSelected<string>();
			CrmUi crmUi=_crmUi!;
			CommCallList commCallList=await CrmUi.RunAsync(this,() => crmUi.Client.ListCalls(commCallQuery));
			if(crmUi!=_crmUi) {//somebody else signed in meanwhile
				return;
			}
			ShowCalls(commCallList.Items,isMore);
			ListIsRead(tabRead);
		}

		private async System.Threading.Tasks.Task ReadVoicemailsAsync(bool isMore) {
			object tabRead=tabControl.SelectedItem;
			CommCallQuery? commCallQuery=GetCallQuery(textVmFrom,textVmTo,isMore ? _listVoicemails.Count : 0);
			if(commCallQuery==null) {
				return;
			}
			CrmUi crmUi=_crmUi!;
			CommVoicemailList commVoicemailList=await CrmUi.RunAsync(this,() => crmUi.Client.ListVoicemails(commCallQuery));
			if(crmUi!=_crmUi) {//somebody else signed in meanwhile
				return;
			}
			ShowVoicemails(commVoicemailList.Items,isMore);
			ListIsRead(tabRead);
		}
		#endregion Reading

		#region On a call now: read every 10 seconds while on screen (12.15, answer 4)
		private void StartOrStopLivePoll() {
			bool isOn=_crmUi!=null && !_crmUi.IsPreview && IsInboxShown && _crmUi.Session.Permissions.CanSeeLiveCalls;
			if(!isOn) {
				_dispatcherTimerLive?.Stop();
				return;
			}
			if(_dispatcherTimerLive==null) {
				_dispatcherTimerLive=new DispatcherTimer { Interval=TimeSpan.FromSeconds(CrmLiveCalls.PollSeconds) };
				_dispatcherTimerLive.Tick+=DispatcherTimerLive_Tick;
			}
			_dispatcherTimerLive.Start();
		}

		private bool _isReadingLive;

		private async void DispatcherTimerLive_Tick(object? sender,EventArgs e) {
			if(_crmUi==null || _isReadingLive || !IsInboxShown || _isClosedView || !_crmUi.IsLivePollAllowed()) {
				return;
			}
			_isReadingLive=true;
			CrmUi crmUi=_crmUi;
			try {
				CommLiveCallList? commLiveCallList=await System.Threading.Tasks.Task.Run(() => crmUi.GetLiveCallsCached());
				if(ReferenceEquals(crmUi,_crmUi)) {
					ShowLive(commLiveCallList);
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM could not read the calls going on now: "+ex.GetType().Name+" "+ex.Status);
			}
			finally {
				_isReadingLive=false;
			}
		}
		#endregion On a call now

		#region Buttons
		private async void Run(Func<System.Threading.Tasks.Task> func) {
			try {
				await func();
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		///<summary>A refresh nobody asked for: a failure is logged, not shown (the banner says when the API is down).</summary>
		private async void RunQuietly(Func<System.Threading.Tasks.Task> func) {
			try {
				await func();
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				ApiLog.Write("The CRM's inbox could not be read again: "+ex.GetType().Name);
			}
		}

		private void butRefresh_Click(object? sender,EventArgs e) {
			if(_crmUi==null) {
				ActionRecheck?.Invoke();
				return;
			}
			RefreshShown();
		}

		///<summary>UI-ORG-1 (ui-organization.md #9, U8): asks again while the module shows why the CRM is not there; set by the main window.</summary>
		public Action? ActionRecheck { get; set; }

		///<summary>What stands over the content now (also for the tests).</summary>
		public ScreenLoadNoticeKind NoticeKind {
			get {
				return _screenLoadNotice.Kind;
			}
		}

		///<summary>NO-API-QUESTION (docs/specs/no-api-question.md, section 2): what the check after the sign-in says (CrmEntry): loading, why the CRM cannot be shown, or it is there. The same notice as in the other
		///modules. The notice goes when the first list is there.</summary>
		public void ShowLoadState(ScreenLoadState screenLoadState,string textFailed="") {
			if(screenLoadState==ScreenLoadState.Shown) {
				if(_crmUi==null || _crmUi.IsPreview || !IsNothingRead) {
					_screenLoadNotice.Tell(ScreenLoadState.Shown);
					return;
				}
				if(IsVisible) {
					RefreshShown();
				}
				return;
			}
			labelBanner.Text="";
			linkSyncStatus.Visible=false;
			LayOutTop();
			_screenLoadNotice.Tell(screenLoadState,textFailed);
		}

		///<summary>The notice stands in the place of the content, under the tabs; else over everything, to take the clicks.</summary>
		private bool _isContentGone;

		private void ShowNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			//Waiting: the content stays, and the notice over it takes the clicks. Before the sign-in's CRM is there, there is nothing that could stay.
			bool isContentGone=screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed
				|| (screenLoadNoticeKind==ScreenLoadNoticeKind.Waiting && IsNothingRead);
			//The tabs stand there, and none can be chosen, as the other modules' toolbars; but when one list got no answer, another may.
			tabControl.IsEnabled=!isContentGone || (screenLoadNoticeKind==ScreenLoadNoticeKind.Failed && _crmUi!=null);
			foreach(TabPage tabPage in tabControl.Items.OfType<TabPage>()) {
				if(tabPage.Content is UIElement uIElement) {
					uIElement.Visibility=isContentGone ? Visibility.Collapsed : Visibility.Visible;
				}
			}
			_isContentGone=isContentGone;
			LayOutTop();
			textNotice.Text=text;
			borderNotice.Visibility=screenLoadNoticeKind==ScreenLoadNoticeKind.None ? Visibility.Collapsed : Visibility.Visible;
		}

		private void butAddNumber_Click(object? sender,EventArgs e) {
			FrmCrmAddContact frmCrmAddContact=new FrmCrmAddContact(_crmUi!);
			frmCrmAddContact.ShowDialog();
			if(frmCrmAddContact.IsDialogOK) {
				_crmUi!.OpenContact(frmCrmAddContact.ContactNumResult);
				_crmUi.RaiseContactChanged();//the list on screen and the inbox count are read again (12.16)
			}
		}

		private async void butAddFound_Click(object? sender,EventArgs e) {
			string phone=butAddFound.Tag as string??"";
			if(phone=="") {
				return;
			}
			string problem=await _crmUi!.AddAndOpenAsync(this,phone);
			if(problem!="") {
				MsgBox.Show(problem);
			}
		}

		private void butFilter_Click(object? sender,EventArgs e) {
			_crmPagerContacts.First();
			Run(() => ReadContactsAsync(0));
		}

		private void butClear_Click(object? sender,EventArgs e) {
			_crmContactFilters.Clear();
			SetFiltersFromState();
			_crmPagerContacts.First();
			Run(() => ReadContactsAsync(0));
		}

		private void butSearchAll_Click(object? sender,EventArgs e) {
			//The same search on All (12.4): the tab changes, the search stays.
			string search=textSearch.Text;
			tabControl.SelectedItem=tabAll;
			textSearch.Text=search;
			_crmPagerContacts.First();
			Run(() => ReadContactsAsync(0));
		}

		private void butContactsPrevious_Click(object? sender,EventArgs e) {
			Run(() => ReadContactsAsync(_crmPagerContacts.PreviousOffset));
		}

		private void butContactsNext_Click(object? sender,EventArgs e) {
			Run(() => ReadContactsAsync(_crmPagerContacts.NextOffset));
		}

		private void TextSearch_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Enter) {
				e.Handled=true;
				butFilter_Click(this,EventArgs.Empty);
			}
		}

		private void GridContacts_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Enter) {
				e.Handled=true;
				butOpen_Click(this,EventArgs.Empty);
			}
		}

		private void butOpen_Click(object? sender,EventArgs e) {
			if(gridContacts.GetSelectedIndex()<0) {
				MsgBox.Show("Choose a contact.");
				return;
			}
			_crmUi!.OpenContact(gridContacts.SelectedTag<CommContact>());
		}

		private void ToolBarButtonView_Click(object? sender,EventArgs e) {
			bool isClosed=ReferenceEquals(sender,_toolBarButtonClosed);
			if(isClosed==_isClosedView) {
				FillStrip();//the pushed one pressed again stays pushed
				return;
			}
			_isClosedView=isClosed;
			CloseBox(isRefreshing:false);
			FillStrip();
			ShowInboxEmpty();
			if(!_crmUi!.IsPreview) {
				Run(() => ReadInboxAsync(isFromTimer:false,offset:0));
			}
		}

		private void radioOrder_Click(object? sender,EventArgs e) {
			Run(() => ReadInboxAsync(isFromTimer:false,offset:0));
		}

		private void comboInboxFilter_SelectionChangeCommitted(object? sender,EventArgs e) {
			Run(() => ReadInboxAsync(isFromTimer:false,offset:0));
		}

		private void butInboxPrevious_Click(object? sender,EventArgs e) {
			CrmPager crmPager=_isClosedView ? _crmPagerClosed : _crmPagerInbox;
			Run(() => ReadInboxAsync(isFromTimer:false,offset:crmPager.PreviousOffset));
		}

		private void butInboxNext_Click(object? sender,EventArgs e) {
			CrmPager crmPager=_isClosedView ? _crmPagerClosed : _crmPagerInbox;
			Run(() => ReadInboxAsync(isFromTimer:false,offset:crmPager.NextOffset));
		}

		private void GridInbox_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key!=Key.Enter) {
				return;
			}
			e.Handled=true;
			if(_isClosedView) {
				OpenClosedContact();
			}
			else {
				OpenInboxContact();
			}
		}

		private CommInboxGridRow? GetInboxRow() {
			return gridInbox.GetSelectedIndex()<0 ? null : gridInbox.SelectedTag<CommInboxGridRow>();
		}

		private void OpenInboxContact() {
			CommInboxGridRow? commInboxGridRow=GetInboxRow();
			if(commInboxGridRow!=null) {
				//CRM-2 (crm.md 14.7): a row there for a text opens with the keyboard in the Send a text box.
				bool isForText=commInboxGridRow.Row.Items.Any(x => x.IsOpen && x.Reason=="InboundText");
				_crmUi!.OpenContact(commInboxGridRow.Row.Contact.ContactNum,null,isForText);
			}
		}

		private void OpenClosedContact() {
			if(gridClosed.GetSelectedIndex()>=0) {
				_crmUi!.OpenContact(gridClosed.SelectedTag<CrmClosedRow>().Item.ContactNum);
			}
		}

		private async void butLiveOpen_Click(object? sender,EventArgs e) {
			CrmLiveRow? crmLiveRow=GetLiveSelected();
			if(crmLiveRow==null) {
				return;
			}
			if(crmLiveRow.IsKnownContact) {
				_crmUi!.OpenContact(crmLiveRow.Call.ContactNum!.Value);
				return;
			}
			if(string.IsNullOrWhiteSpace(crmLiveRow.Call.Phone)) {
				MsgBox.Show("This caller hid their number.");
				return;
			}
			//Add and open: a new number becomes a contact, which then opens (12.3).
			string problem=await _crmUi!.AddAndOpenAsync(this,crmLiveRow.Call.Phone!);
			if(problem!="") {
				MsgBox.Show(problem);
			}
		}

		///<summary>Lead, Patient, Spam or Business on the selected row: sorts the contact at once (classifyCommContact); pressing the pushed one again
		///closes what was reopened since, as the API does (12.3).</summary>
		private void ToolBarButtonStatus_Click(object? sender,EventArgs e) {
			CommInboxGridRow? commInboxGridRow=GetInboxRow();
			if(!(sender is ToolBarButton toolBarButton) || commInboxGridRow==null) {
				SetStrip();
				return;
			}
			string stage=(string)toolBarButton.Tag;
			long contactNum=commInboxGridRow.Row.Contact.ContactNum;
			int index=gridInbox.GetSelectedIndex();
			Run(async () => {
				try {
					await CrmUi.RunAsync(gridInboxPanel,() => _crmUi!.Client.Classify(contactNum,stage,null,false));
				}
				finally {
					SetStrip();
				}
				_crmUi!.RaiseContactChanged();
				await ReadInboxAsync(isFromTimer:false,offset:null,indexAfterAction:index);
				gridInbox.Focus();
			});
		}

		private void ToolBarButtonHandle_Click(object? sender,EventArgs e) {
			CommInboxGridRow? commInboxGridRow=GetInboxRow();
			if(commInboxGridRow==null || commInboxGridRow.ListOpenItemNums.Count==0) {
				SetStrip();
				return;
			}
			bool isCallNoteOnly=commInboxGridRow.Row.Items.Where(x => x.IsOpen).All(x => x.Reason=="CallNote");
			CrmInboxBox crmInboxBox=isCallNoteOnly ? CrmInboxBox.AddNote : CrmInboxBox.MarkHandled;
			if(_crmInboxBox==crmInboxBox) {
				CloseBox(isRefreshing:true);//its button pressed again closes it
				return;
			}
			OpenBox(crmInboxBox,commInboxGridRow);
		}

		private void ToolBarButtonNotAFit_Click(object? sender,EventArgs e) {
			CommInboxGridRow? commInboxGridRow=GetInboxRow();
			if(commInboxGridRow==null) {
				SetStrip();
				return;
			}
			if(_crmInboxBox==CrmInboxBox.NotAFit) {
				CloseBox(isRefreshing:true);
				return;
			}
			OpenBox(CrmInboxBox.NotAFit,commInboxGridRow);
		}

		private void ToolBarButtonReopen_Click(object? sender,EventArgs e) {
			if(gridClosed.GetSelectedIndex()<0) {
				return;
			}
			CrmClosedRow crmClosedRow=gridClosed.SelectedTag<CrmClosedRow>();
			long inboxItemNum=crmClosedRow.Item.InboxItemNum;
			int index=gridClosed.GetSelectedIndex();
			Run(async () => {
				await CrmUi.RunAsync(gridInboxPanel,() => _crmUi!.Client.ReopenItem(inboxItemNum));
				_crmUi!.RaiseContactChanged();
				await ReadInboxAsync(isFromTimer:false,offset:null);
				if(_listClosedRows.Count>0) {
					gridClosed.SetSelected(Math.Min(index,_listClosedRows.Count-1));
				}
			});
		}

		///<summary>Opens the box in place for the row (one at a time; its button stays pushed while it is open), with the row's items and the SeenAt it was
		///read with (also called by the gallery, with text typed).</summary>
		public void OpenBox(CrmInboxBox crmInboxBox,CommInboxGridRow? commInboxGridRow=null,string textTyped="",string? lostReason=null) {
			commInboxGridRow??=GetInboxRow();
			if(commInboxGridRow==null) {
				return;
			}
			_crmInboxBox=crmInboxBox;
			_commInboxGridRowBox=commInboxGridRow;
			_dateTimeBoxOpened=_crmUi!.TimeProvider.GetUtcNow();
			labelBoxProblem.Text="";
			textBox.Text=crmInboxBox==CrmInboxBox.NotAFit ? "" : textTyped;
			textBoxNote.Text=crmInboxBox==CrmInboxBox.NotAFit ? textTyped : "";
			comboBoxWhy.SelectedIndex=IndexOfValue(comboBoxWhy,lostReason,-1);
			switch(crmInboxBox) {
				case CrmInboxBox.MarkHandled:
					labelBox.Text="What was done, e.g. left VM";
					butBoxDone.Text="Done";
					break;
				case CrmInboxBox.AddNote:
					labelBox.Text="What the call was about";
					butBoxDone.Text="Done";
					break;
				case CrmInboxBox.NotAFit:
					labelBox.Text="Why...";
					butBoxDone.Text="Save";
					break;
			}
			SetStrip();
			LayOutInbox();
			if(crmInboxBox==CrmInboxBox.NotAFit) {
				comboBoxWhy.Focus();
			}
			else {
				textBox.Focus();
			}
		}

		///<summary>Closes the box and drops what was typed; a refresh that waited for it reads the list now.</summary>
		private void CloseBox(bool isRefreshing) {
			_crmInboxBox=CrmInboxBox.None;
			_commInboxGridRowBox=null;
			labelBoxProblem.Text="";
			textBox.Text="";
			textBoxNote.Text="";
			SetStrip();
			LayOutInbox();
			if(isRefreshing && _isRefreshWaiting && _crmUi!=null && !_crmUi.IsPreview) {
				RunQuietly(() => ReadInboxAsync(isFromTimer:false,offset:null));
			}
		}

		///<summary>Cancel (or Esc): the box closes, what was typed is dropped and the strip is back in its row (12.16).</summary>
		private void butBoxCancel_Click(object? sender,EventArgs e) {
			CloseBox(isRefreshing:true);
			gridInbox.Focus();
		}

		private void Box_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Enter) {
				e.Handled=true;
				butBoxDone_Click(this,EventArgs.Empty);
			}
			else if(e.Key==Key.Escape) {
				e.Handled=true;
				CloseBox(isRefreshing:true);
				gridInbox.Focus();
			}
		}

		///<summary>Done or Save: Mark handled and Add note close the row's items with the note and the SeenAt the row was read with
		///(handleCommInboxContact); Not a fit sorts the contact as not going ahead with its reason and the optional note (markCommContactNotAFit). A
		///refusal shows its message in the box, which stays open; the list is read again, and the next Done closes what is now shown (12.3).</summary>
		private void butBoxDone_Click(object? sender,EventArgs e) {
			CommInboxGridRow? commInboxGridRow=_commInboxGridRowBox;
			if(_crmInboxBox==CrmInboxBox.None || commInboxGridRow==null) {
				return;
			}
			long contactNum=commInboxGridRow.Row.Contact.ContactNum;
			int index=_listInboxRows.FindIndex(x => x.Row.Contact.ContactNum==contactNum);
			if(_crmInboxBox==CrmInboxBox.NotAFit) {
				string? lostReason=GetLostReason(comboBoxWhy);
				if(string.IsNullOrEmpty(lostReason)) {
					labelBoxProblem.Text="Pick why they are not going ahead.";
					LayOutInbox();
					return;
				}
				string note=textBoxNote.Text.Trim();
				Run(async () => {
					try {
						await CrmUi.RunAsync(gridInboxPanel,() => _crmUi!.Client.NotAFit(contactNum,lostReason,note));
					}
					catch(ApiException ex) {
						labelBoxProblem.Text=CrmUi.GetMessage(ex);
						LayOutInbox();
						return;
					}
					CloseBox(isRefreshing:false);
					_crmUi!.RaiseContactChanged();
					await ReadInboxAsync(isFromTimer:false,offset:null,indexAfterAction:index);
					FocusAfterAction();
				});
				return;
			}
			string text=textBox.Text.Trim();
			if(text=="") {
				labelBoxProblem.Text=_crmInboxBox==CrmInboxBox.AddNote ? "Write what the call was about." : "Write what was done.";
				LayOutInbox();
				return;
			}
			List<long> listItemNums=commInboxGridRow.ListOpenItemNums.ToList();
			DateTimeOffset dateTimeSeen=commInboxGridRow.SeenAt;
			Run(async () => {
				try {
					await CrmUi.RunAsync(gridInboxPanel,() => _crmUi!.Client.Handle(contactNum,listItemNums,text,dateTimeSeen));
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code=="changed_since_read") {
					//Something new arrived: the box stays with what was typed; the list is read again and the next Done closes what is now shown.
					labelBoxProblem.Text=CrmUi.GetMessage(ex);
					await ReadInboxAsync(isFromTimer:false,offset:null);
					_commInboxGridRowBox=_listInboxRows.FirstOrDefault(x => x.Row.Contact.ContactNum==contactNum)??_commInboxGridRowBox;
					LayOutInbox();
					return;
				}
				catch(ApiException ex) {
					labelBoxProblem.Text=CrmUi.GetMessage(ex);
					LayOutInbox();
					return;
				}
				CloseBox(isRefreshing:false);
				_crmUi!.RaiseContactChanged();
				await ReadInboxAsync(isFromTimer:false,offset:null,indexAfterAction:index);
				FocusAfterAction();
			});
		}

		///<summary>After an action took a row out: the keyboard stays in the list, or goes to the view row when no row is left (12.3).</summary>
		private void FocusAfterAction() {
			if(_listInboxRows.Count>0) {
				gridInbox.Focus();
			}
			else {
				_toolBarButtonNeeds?.Focus();
			}
		}

		private void butCallsShow_Click(object? sender,EventArgs e) {
			Run(() => ReadCallsAsync(isMore:false));
		}

		private void butMoreCalls_Click(object? sender,EventArgs e) {
			Run(() => ReadCallsAsync(isMore:true));
		}

		private void butCallOpen_Click(object? sender,EventArgs e) {
			if(gridCalls.GetSelectedIndex()<0 || !(gridCalls.SelectedTag<CommCall>().ContactNum>0)) {
				MsgBox.Show("Choose a call with a contact.");
				return;
			}
			_crmUi!.OpenContact(gridCalls.SelectedTag<CommCall>().ContactNum!.Value);
		}

		private void butCallPlay_Click(object? sender,EventArgs e) {
			if(gridCalls.GetSelectedIndex()<0 || gridCalls.SelectedTag<CommCall>().HasRecording!=true) {
				MsgBox.Show("Choose a call with a recording.");
				return;
			}
			long callNum=gridCalls.SelectedTag<CommCall>().CallNum;
			Run(async () => Play(await CrmUi.RunAsync(this,() => _crmUi!.Client.GetCallRecording(callNum))));
		}

		private void butVmShow_Click(object? sender,EventArgs e) {
			Run(() => ReadVoicemailsAsync(isMore:false));
		}

		private void butMoreVm_Click(object? sender,EventArgs e) {
			Run(() => ReadVoicemailsAsync(isMore:true));
		}

		private void butVmOpen_Click(object? sender,EventArgs e) {
			if(gridVoicemail.GetSelectedIndex()<0 || !(gridVoicemail.SelectedTag<CommVoicemail>().ContactNum>0)) {
				MsgBox.Show("Choose a voicemail with a contact.");
				return;
			}
			_crmUi!.OpenContact(gridVoicemail.SelectedTag<CommVoicemail>().ContactNum!.Value);
		}

		private void butVmPlay_Click(object? sender,EventArgs e) {
			if(gridVoicemail.GetSelectedIndex()<0) {
				MsgBox.Show("Choose a voicemail.");
				return;
			}
			CommVoicemail commVoicemail=gridVoicemail.SelectedTag<CommVoicemail>();
			if(commVoicemail.IsAvailable==false) {
				MsgBox.Show(CommAudio.MessageGone);
				return;
			}
			long voicemailNum=commVoicemail.VoicemailNum;
			Run(async () => Play(await CrmUi.RunAsync(this,() => _crmUi!.Client.GetVoicemailAudio(voicemailNum))));
		}

		private void Play(ApiMedia apiMedia) {
			if(_commSoundPlayer==null) {
				_commSoundPlayer=new CommSoundPlayer(_crmUi!.FuncCreateSoundOutput());
				//The natural end comes on the output's thread.
				_commSoundPlayer.PlayingChanged+=(sender,e) => Dispatcher.BeginInvoke(new Action(SetStopEnabled));
			}
			string problem=_commSoundPlayer.Play(apiMedia);
			if(problem!="") {
				MsgBox.Show(problem);
			}
		}

		///<summary>Calls' and Voicemail's Stop: enabled only while a recording or voicemail plays.</summary>
		private void SetStopEnabled() {
			bool isPlaying=_commSoundPlayer?.IsPlaying==true;
			butCallStop.IsEnabled=isPlaying;
			butVmStop.IsEnabled=isPlaying;
			ctrlSoundPlaceCall.Follow(_commSoundPlayer);
			ctrlSoundPlaceVm.Follow(_commSoundPlayer);
		}

		private void butStop_Click(object? sender,EventArgs e) {
			_commSoundPlayer?.Stop();
		}

		///<summary>At log off: stops what plays and frees its bytes, stops reading the calls going on now, and forgets the sign-in's CRM.</summary>
		public void Clear() {
			_commSoundPlayer?.Dispose();
			_commSoundPlayer=null;
			_dispatcherTimerLive?.Stop();
			if(_crmUi!=null) {
				_crmUi.ContactChanged-=CrmUi_ContactChanged;
				_crmUi=null;
			}
			_listContacts.Clear();
			_listCalls.Clear();
			_listVoicemails.Clear();
			_listInboxRows.Clear();
			_listClosedRows.Clear();
			_dictClosingCalls.Clear();
			IsNothingRead=true;
			_commLiveCallList=null;
			_commInboxGridRowBox=null;
			_crmInboxBox=CrmInboxBox.None;
			_isFactsServed=false;
			_dateTimeInboxRead=null;
			gridContacts.ListGridRows.Clear();
			gridInbox.ListGridRows.Clear();
			gridClosed.ListGridRows.Clear();
			gridLive.ListGridRows.Clear();
			gridCalls.ListGridRows.Clear();
			gridVoicemail.ListGridRows.Clear();
			gridSync.ListGridRows.Clear();
			labelBanner.Text="";
			LayOutTop();
			tabInbox.Header="Inbox";
			//The next user begins on the Inbox, with nothing of the user before: no search, no words of an empty list. _crmUi is null, so nothing is read.
			tabControl.SelectedItem=tabInbox;
			_crmContactFilters.Clear();
			textSearch.Text="";
			checkFollowUpDue.Checked=false;
			foreach(WpfControls.UI.Label label in new[] { labelInboxEmpty,labelInboxEmptyDetail,labelContactsEmpty,labelContactsEmptyDetail }) {
				label.Text="";
			}
		}
		#endregion Buttons
	}
}
