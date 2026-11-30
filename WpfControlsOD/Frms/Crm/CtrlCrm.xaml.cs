// CRM-1: the CRM module (docs/specs/crm.md, 11.2), in the main window like the other modules (its WinForms host is ControlCrm): a toolbar (Add
// contact, Refresh), the banner (a stale source, the API not answering, an ended session), and four tabs: Contacts (search, stage, assignee,
// follow-up due, sort; More pages without repeating a contact), the follow-up Inbox (open or closed, Handled with the server's SeenAt, Not a fit,
// Reopen), and Calls and Voicemail as read views with Play for who may. Every call runs off the UI thread; the logic is in
// OpenPmsDentalBusiness.Api.Comm.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class CtrlCrm:UserControl {
		private CrmUi? _crmUi;
		private readonly List<CommContact> _listContacts=new List<CommContact>();
		private readonly List<CommCall> _listCalls=new List<CommCall>();
		private readonly List<CommVoicemail> _listVoicemails=new List<CommVoicemail>();
		private List<CommInboxGridRow> _listInboxRows=new List<CommInboxGridRow>();
		private CommSoundPlayer? _commSoundPlayer;
		private bool _isLoadingInbox;

		public CtrlCrm() {
			InitializeComponent();
			gridRoot.Background=UiTheme.GetBrushWpf(EnumUiColor.Surface);
			gridContacts.CellDoubleClick+=(sender,e) => butOpen_Click(this,new EventArgs());
			gridInbox.CellDoubleClick+=(sender,e) => butInboxOpen_Click(this,new EventArgs());
		}

		///<summary>Sets the sign-in's CRM (a new one at every sign-in): the filters, the columns, the permissions. Reads nothing.</summary>
		public void Initialize(CrmUi crmUi) {
			if(_crmUi!=null) {
				_crmUi.ContactChanged-=CrmUi_ContactChanged;
			}
			_crmUi=crmUi;
			_crmUi.ContactChanged+=CrmUi_ContactChanged;
			labelBanner.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			comboStage.Items.Clear();
			comboStage.Items.Add("All","");
			foreach(string stage in CommFormat.Stages) {
				comboStage.Items.Add(CommFormat.StageText(stage),stage);
			}
			comboStage.SelectedIndex=0;
			FillAssignedCombo(comboAssigned);
			FillAssignedCombo(comboInboxAssigned);
			comboSort.Items.Clear();
			comboSort.Items.Add("Last heard","Heard");
			comboSort.Items.Add("Name","Name");
			comboSort.Items.Add("Added","Added");
			comboSort.Items.Add("Follow-up","FollowUp");
			comboSort.Items.Add("Status","Status");
			comboSort.SelectedIndex=0;
			comboInboxState.Items.Clear();
			comboInboxState.Items.Add("Open",0);
			comboInboxState.Items.Add("Closed in the last day",1);
			comboInboxState.Items.Add("Closed in the last 4 days",4);
			comboInboxState.Items.Add("Closed in the last 7 days",7);
			comboInboxState.Items.Add("Closed in the last 30 days",30);
			comboInboxState.SelectedIndex=0;
			comboReason.Items.Clear();
			comboReason.Items.Add("Any","");
			foreach(string reason in CommFormat.InboxReasons) {
				comboReason.Items.Add(CommFormat.InboxReasonText(reason),reason);
			}
			comboReason.SelectedIndex=0;
			comboInboxSort.Items.Clear();
			comboInboxSort.Items.Add("Newest first","Newest");
			comboInboxSort.Items.Add("Waiting longest","Waiting");
			comboInboxSort.SelectedIndex=0;
			comboDirection.Items.Clear();
			comboDirection.Items.Add("Both","");
			comboDirection.Items.Add("In","Inbound");
			comboDirection.Items.Add("Out","Outbound");
			comboDirection.SelectedIndex=0;
			comboSource.Items.Clear();
			comboSource.Items.Add("Any","");
			comboSource.SelectedIndex=0;
			ShowSourceFilter(false);
			FillColumns();
			SetPermissions();
		}

		///<summary>The Source filter appears when the server offers it (its contacts say whether their source is on the practice's list, crm.md 11.8,
		///openpms-api-mode.md 3.12); Search follows the last filter.</summary>
		private void ShowSourceFilter(bool isShown) {
			labelSource.Visible=isShown;
			comboSource.Visible=isShown;
			butSearch.Margin=new System.Windows.Thickness(isShown ? 830 : 652,35,0,0);
		}

		///<summary>Adds the sources the contacts shown carry to the filter, keeping the one chosen.</summary>
		private void UpdateSourceFilter(IEnumerable<CommContact> listContacts) {
			List<string> listSources=listContacts.Select(CommExtras.GetFilterSource).Where(x => x!="").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			if(listSources.Count==0 && !comboSource.Visible) {
				return;
			}
			List<string> listKnown=comboSource.Items.GetAll<string>();
			foreach(string source in listSources.Where(x => !listKnown.Contains(x,StringComparer.OrdinalIgnoreCase)).OrderBy(x => x,StringComparer.OrdinalIgnoreCase)) {
				comboSource.Items.Add(source,source);
			}
			ShowSourceFilter(true);
		}

		private void FillAssignedCombo(WpfControls.UI.ComboBox comboBox) {
			comboBox.Items.Clear();
			comboBox.Items.Add("Anyone",(long?)null);
			comboBox.Items.Add("Me",(long?)_crmUi!.Session.UserNum);
			comboBox.Items.Add("Nobody",(long?)0);
			foreach(CrmUser crmUser in _crmUi.ListUsers.Where(x => x.UserNum!=_crmUi.Session.UserNum)) {
				comboBox.Items.Add(crmUser.Name,(long?)crmUser.UserNum);
			}
			comboBox.SelectedIndex=0;
		}

		private void SetPermissions() {
			CrmPermissions crmPermissions=_crmUi!.Session.Permissions;
			butAddContact.Visible=crmPermissions.CanAddContact;
			butHandled.Visible=crmPermissions.CanHandle;
			butNotAFit.Visible=crmPermissions.CanNotAFit;
			butReopen.Visible=crmPermissions.CanReopen;
			tabCalls.Visibility=crmPermissions.CanSeeCalls ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
			tabVoicemail.Visibility=crmPermissions.CanSeeVoicemail ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
			butCallPlay.Visible=crmPermissions.CanPlayRecording;
			butCallStop.Visible=crmPermissions.CanPlayRecording;
			butVmPlay.Visible=crmPermissions.CanPlayVoicemail;
			butVmStop.Visible=crmPermissions.CanPlayVoicemail;
			SetInboxButtons();
			SetWriteEnabled();
		}

		///<summary>Writes are disabled while the API is not answering or the session ended (11.1); the module stays.</summary>
		public void SetWriteEnabled() {
			if(_crmUi==null) {
				return;
			}
			bool canWrite=_crmUi.Session.CanWrite;
			butAddContact.IsEnabled=canWrite;
			butHandled.IsEnabled=canWrite;
			butNotAFit.IsEnabled=canWrite;
			butReopen.IsEnabled=canWrite;
		}

		///<summary>Handled and Not a fit act on open items, Reopen on a closed one: the buttons of the view shown.</summary>
		private void SetInboxButtons() {
			if(_crmUi==null) {
				return;
			}
			bool isClosed=comboInboxState.SelectedIndex>0;
			CrmPermissions crmPermissions=_crmUi.Session.Permissions;
			butHandled.Visible=crmPermissions.CanHandle && !isClosed;
			butNotAFit.Visible=crmPermissions.CanNotAFit && !isClosed;
			butReopen.Visible=crmPermissions.CanReopen && isClosed;
			butReopen.Margin=new System.Windows.Thickness(120,0,0,8);
			if(!isClosed) {
				butReopen.Margin=new System.Windows.Thickness(316,0,0,8);
			}
		}

		///<summary>The banner: what is wrong with the CRM now, "" for nothing.</summary>
		public void ShowBanner(string text) {
			labelBanner.Text=text;
		}

		public void ShowInboxTab() {
			tabControl.SelectedItem=tabInbox;
		}

		///<summary>For the gallery: shows a tab without reading anything (0 Contacts, 1 Inbox, 2 Calls, 3 Voicemail).</summary>
		public void SelectTab(int index) {
			tabControl.SelectedIndex=index;
		}

		///<summary>Whether the Inbox tab is the one on screen (the refresh reads it again at every interval, 11.5).</summary>
		public bool IsInboxShown {
			get {
				return IsVisible && tabControl.SelectedItem==tabInbox;
			}
		}

		private void CrmUi_ContactChanged(object? sender,EventArgs e) {
			RefreshShown();
		}

		///<summary>Reads the tab on screen again (Refresh, a contact changed in a window, the refresh's interval for the inbox).</summary>
		public async void RefreshShown() {
			try {
				if(tabControl.SelectedItem==tabInbox) {
					await ReadInboxAsync();
				}
				else if(tabControl.SelectedItem==tabCalls) {
					await ReadCallsAsync(isMore:false);
				}
				else if(tabControl.SelectedItem==tabVoicemail) {
					await ReadVoicemailsAsync(isMore:false);
				}
				else {
					await ReadContactsAsync(isMore:false);
				}
			}
			catch(ApiException ex) {
				ShowBanner(CrmUi.GetMessage(ex));
			}
		}

		#region Columns and rows
		private void FillColumns() {
			gridContacts.BeginUpdate();
			gridContacts.Columns.Clear();
			gridContacts.Columns.Add(new GridColumn("Name",180));
			gridContacts.Columns.Add(new GridColumn("Phone",115));
			gridContacts.Columns.Add(new GridColumn("Stage",110));
			gridContacts.Columns.Add(new GridColumn("Source",120));
			gridContacts.Columns.Add(new GridColumn("Assigned to",110));
			gridContacts.Columns.Add(new GridColumn("Follow-up",130));
			gridContacts.Columns.Add(new GridColumn("Last heard",130));
			gridContacts.Columns.Add(new GridColumn("Open items",150) { IsWidthDynamic=true });
			gridContacts.EndUpdate();
			gridInbox.BeginUpdate();
			gridInbox.Columns.Clear();
			gridInbox.Columns.Add(new GridColumn("Name",180));
			gridInbox.Columns.Add(new GridColumn("Phone",115));
			gridInbox.Columns.Add(new GridColumn("Why",220));
			gridInbox.Columns.Add(new GridColumn("Waiting since",130));
			gridInbox.Columns.Add(new GridColumn("Latest",200) { IsWidthDynamic=true });
			gridInbox.Columns.Add(new GridColumn("On a call",70));
			gridInbox.EndUpdate();
			gridCalls.BeginUpdate();
			gridCalls.Columns.Clear();
			gridCalls.Columns.Add(new GridColumn("Started",130));
			gridCalls.Columns.Add(new GridColumn("In/Out",50));
			gridCalls.Columns.Add(new GridColumn("Number",115));
			gridCalls.Columns.Add(new GridColumn("Caller",200) { IsWidthDynamic=true });
			gridCalls.Columns.Add(new GridColumn("Outcome",170));
			gridCalls.Columns.Add(new GridColumn("Duration",65));
			gridCalls.Columns.Add(new GridColumn("Answered by",100));
			gridCalls.Columns.Add(new GridColumn("Recording",70));
			gridCalls.EndUpdate();
			gridVoicemail.BeginUpdate();
			gridVoicemail.Columns.Clear();
			gridVoicemail.Columns.Add(new GridColumn("Left",130));
			gridVoicemail.Columns.Add(new GridColumn("Number",115));
			gridVoicemail.Columns.Add(new GridColumn("Caller",160));
			gridVoicemail.Columns.Add(new GridColumn("Mailbox",100));
			gridVoicemail.Columns.Add(new GridColumn("Duration",65));
			gridVoicemail.Columns.Add(new GridColumn("Heard",50));
			gridVoicemail.Columns.Add(new GridColumn("Transcript",250) { IsWidthDynamic=true });
			gridVoicemail.EndUpdate();
		}

		///<summary>Shows contacts (also called by the gallery). isAppend: More's page, without a contact already shown (11.5).</summary>
		public void ShowContacts(List<CommContact> listContacts,bool isAppend) {
			if(!isAppend) {
				_listContacts.Clear();
			}
			HashSet<long> hashSetShown=new HashSet<long>(_listContacts.Select(x => x.ContactNum));
			_listContacts.AddRange(listContacts.Where(x => hashSetShown.Add(x.ContactNum)));
			TimeZoneInfo timeZoneInfo=_crmUi!.Session.TimeZone;
			UpdateSourceFilter(_listContacts);
			//The derived facts the API is adding (crm.md 11.8): their columns appear when the server's contacts carry them.
			bool hasContacted=_listContacts.Any(x => CommExtras.GetContacted(x)!=null);
			bool hasBooking=_listContacts.Any(x => CommExtras.GetBooking(x)!=null);
			gridContacts.BeginUpdate();
			gridContacts.Columns.Clear();
			gridContacts.Columns.Add(new GridColumn("Name",180));
			gridContacts.Columns.Add(new GridColumn("Phone",115));
			gridContacts.Columns.Add(new GridColumn("Stage",110));
			if(hasContacted) {
				gridContacts.Columns.Add(new GridColumn("Contacted",180));
			}
			if(hasBooking) {
				gridContacts.Columns.Add(new GridColumn("Booking",210));
			}
			gridContacts.Columns.Add(new GridColumn("Source",120));
			gridContacts.Columns.Add(new GridColumn("Assigned to",110));
			gridContacts.Columns.Add(new GridColumn("Follow-up",130));
			gridContacts.Columns.Add(new GridColumn("Last heard",130));
			//With the derived facts the columns are wider than a narrow module: fixed widths and a horizontal scroll bar then, never a squeezed column
			//(the gallery's audit); without them the last column takes the room left.
			gridContacts.Columns.Add(new GridColumn("Open items",150) { IsWidthDynamic=!(hasContacted || hasBooking) });
			gridContacts.HScrollVisible=hasContacted || hasBooking;
			gridContacts.ListGridRows.Clear();
			foreach(CommContact commContact in _listContacts) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(CommFormat.ContactName(commContact));
				gridRow.Cells.Add(CommFormat.FormatPhone(commContact.Phone));
				gridRow.Cells.Add(CommFormat.StageText(commContact.Stage));
				if(hasContacted) {
					gridRow.Cells.Add(CommExtras.ContactedText(CommExtras.GetContacted(commContact),timeZoneInfo));
				}
				if(hasBooking) {
					gridRow.Cells.Add(CommExtras.BookingText(CommExtras.GetBooking(commContact),timeZoneInfo));
				}
				gridRow.Cells.Add(CommFormat.SourceText(commContact));
				gridRow.Cells.Add(commContact.AssignedUserNum>0 ? _crmUi.FuncUserName(commContact.AssignedUserNum!.Value) : "");
				gridRow.Cells.Add(CommFormat.DateTimeText(commContact.FollowUpAt,timeZoneInfo));
				gridRow.Cells.Add(CommFormat.DateTimeText(commContact.DateTimeLastInbound,timeZoneInfo));
				gridRow.Cells.Add(string.Join(", ",(commContact.OpenInboxReasons??new List<string>()).Select(CommFormat.InboxReasonText)));
				gridRow.Tag=commContact;
				gridContacts.ListGridRows.Add(gridRow);
			}
			gridContacts.EndUpdate();
			gridContacts.Title=_listContacts.Count==0 ? "Contacts: none found" : "Contacts";
		}

		///<summary>Shows inbox rows with the server's time of the answer that showed them (also called by the gallery).</summary>
		public void ShowInbox(List<CommInboxRow> listRows,DateTimeOffset serverDateTime) {
			long contactNumSelected=gridInbox.GetSelectedIndex()<0 ? 0 : gridInbox.SelectedTag<CommInboxGridRow>().Row.Contact.ContactNum;
			_listInboxRows=CommInboxRows.Build(listRows,_crmUi!.Session.TimeZone,serverDateTime);
			gridInbox.BeginUpdate();
			gridInbox.ListGridRows.Clear();
			foreach(CommInboxGridRow commInboxGridRow in _listInboxRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(commInboxGridRow.Name);
				gridRow.Cells.Add(commInboxGridRow.Phone);
				gridRow.Cells.Add(commInboxGridRow.Why);
				gridRow.Cells.Add(commInboxGridRow.WaitingSince);
				gridRow.Cells.Add(commInboxGridRow.Latest);
				gridRow.Cells.Add(commInboxGridRow.IsOnCallNow ? "Yes" : "");
				gridRow.Tag=commInboxGridRow;
				gridInbox.ListGridRows.Add(gridRow);
			}
			gridInbox.EndUpdate();
			int indexSelected=_listInboxRows.FindIndex(x => x.Row.Contact.ContactNum==contactNumSelected);
			if(indexSelected>=0) {
				gridInbox.SetSelected(indexSelected);//the selection is kept across a refresh
			}
			gridInbox.Title=_listInboxRows.Count==0 ? "Follow-up inbox: nothing waiting" : "Follow-up inbox";
		}

		///<summary>Shows calls (also called by the gallery). The Caller column: the caller ID name and the program's patient when linked (11.2).</summary>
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
				gridRow.Cells.Add(CallerText(CommExtras.GetContactName(commCall),commCall.CallerName,commCall.PatNum));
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
				gridRow.Cells.Add(CallerText(CommExtras.GetContactName(commVoicemail),null,commVoicemail.PatNum));
				gridRow.Cells.Add(commVoicemail.Mailbox??"");
				gridRow.Cells.Add(CommFormat.DurationText(commVoicemail.Duration));
				gridRow.Cells.Add((commVoicemail.HeardByUserNums??new List<long>()).Contains(_crmUi.Session.UserNum) ? "Yes" : "");
				gridRow.Cells.Add(commVoicemail.IsAvailable==false ? "No longer on the phone system" : CommTimelineRows.OneLine(commVoicemail.Transcript));
				gridRow.Tag=commVoicemail;
				gridVoicemail.ListGridRows.Add(gridRow);
			}
			gridVoicemail.EndUpdate();
		}

		///<summary>The Caller column: the call's contact name when the server gives one (crm.md 11.8), else the program's patient and the caller ID
		///name.</summary>
		private string CallerText(string contactName,string? callerName,long? patNum) {
			if(contactName!="") {
				return contactName;
			}
			string patient=patNum>0 ? _crmUi!.FuncPatientName(patNum!.Value) : "";
			string caller=string.IsNullOrWhiteSpace(callerName) ? "" : callerName!.Trim();
			if(patient!="" && caller!="") {
				return patient+" ("+caller+")";
			}
			return patient!="" ? patient : caller;
		}
		#endregion Columns and rows

		#region Reading
		private CommContactQuery GetContactQuery(int offset) {
			return new CommContactQuery {
				Q=textSearch.Text.Trim(),
				Stage=comboStage.GetSelected<string>(),
				AssignedUserNum=comboAssigned.GetSelected<long?>(),
				IsFollowUpDue=checkFollowUpDue.Checked==true,
				Sort=comboSort.GetSelected<string>(),
				ReferralSource=comboSource.Visible && comboSource.GetSelected<string>()!="" ? comboSource.GetSelected<string>() : null,
				Offset=offset,
			};
		}

		private async System.Threading.Tasks.Task ReadContactsAsync(bool isMore) {
			string q=textSearch.Text.Trim();
			if(q!="" && q.All(char.IsDigit) && q.Length<3) {
				MsgBox.Show("Search a number with at least three digits.");
				return;
			}
			CommContactQuery commContactQuery=GetContactQuery(isMore ? _listContacts.Count : 0);
			CommContactList commContactList=await CrmUi.RunAsync(this,() => _crmUi!.Client.ListContacts(commContactQuery));
			ShowContacts(commContactList.Items,isMore);
		}

		private async System.Threading.Tasks.Task ReadInboxAsync() {
			if(_isLoadingInbox) {
				return;
			}
			_isLoadingInbox=true;
			try {
				int closedDays=comboInboxState.GetSelected<int>();
				CommInboxQuery commInboxQuery=new CommInboxQuery {
					IsClosed=closedDays>0,
					ClosedDays=Math.Max(1,closedDays),
					Reason=comboReason.GetSelected<string>(),
					AssignedUserNum=comboInboxAssigned.GetSelected<long?>(),
					Sort=comboInboxSort.GetSelected<string>(),
				};
				CommInboxList commInboxList=await CrmUi.RunAsync(this,() => _crmUi!.Client.ListInbox(commInboxQuery));
				ShowInbox(commInboxList.Items,commInboxList.ServerDateTime);
			}
			finally {
				_isLoadingInbox=false;
			}
		}

		private CommCallQuery? GetCallQuery(TextVDate textFrom,TextVDate textTo,int offset) {
			if(!textFrom.IsValid() || !textTo.IsValid()) {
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
			CommCallQuery? commCallQuery=GetCallQuery(textCallsFrom,textCallsTo,isMore ? _listCalls.Count : 0);
			if(commCallQuery==null) {
				return;
			}
			commCallQuery.Direction=comboDirection.GetSelected<string>();
			CommCallList commCallList=await CrmUi.RunAsync(this,() => _crmUi!.Client.ListCalls(commCallQuery));
			ShowCalls(commCallList.Items,isMore);
		}

		private async System.Threading.Tasks.Task ReadVoicemailsAsync(bool isMore) {
			CommCallQuery? commCallQuery=GetCallQuery(textVmFrom,textVmTo,isMore ? _listVoicemails.Count : 0);
			if(commCallQuery==null) {
				return;
			}
			CommVoicemailList commVoicemailList=await CrmUi.RunAsync(this,() => _crmUi!.Client.ListVoicemails(commCallQuery));
			ShowVoicemails(commVoicemailList.Items,isMore);
		}
		#endregion Reading

		#region Buttons
		private async void Run(Func<System.Threading.Tasks.Task> func) {
			try {
				await func();
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		private void butAddContact_Click(object? sender,EventArgs e) {
			FrmCrmAddContact frmCrmAddContact=new FrmCrmAddContact(_crmUi!);
			frmCrmAddContact.ShowDialog();
			if(frmCrmAddContact.IsDialogOK) {
				_crmUi!.OpenContact(frmCrmAddContact.ContactNumResult);
				RefreshShown();
			}
		}

		private void butRefresh_Click(object? sender,EventArgs e) {
			RefreshShown();
		}

		private void butSearch_Click(object? sender,EventArgs e) {
			Run(() => ReadContactsAsync(isMore:false));
		}

		private void butMoreContacts_Click(object? sender,EventArgs e) {
			Run(() => ReadContactsAsync(isMore:true));
		}

		private void butOpen_Click(object? sender,EventArgs e) {
			if(gridContacts.GetSelectedIndex()<0) {
				MsgBox.Show("Choose a contact.");
				return;
			}
			_crmUi!.OpenContact(gridContacts.SelectedTag<CommContact>());
		}

		private void comboInboxState_SelectionChangeCommitted(object? sender,EventArgs e) {
			SetInboxButtons();
			Run(ReadInboxAsync);
		}

		private void butInboxShow_Click(object? sender,EventArgs e) {
			Run(ReadInboxAsync);
		}

		private CommInboxGridRow? GetInboxRow() {
			if(gridInbox.GetSelectedIndex()<0) {
				MsgBox.Show("Choose a contact in the inbox.");
				return null;
			}
			return gridInbox.SelectedTag<CommInboxGridRow>();
		}

		private void butInboxOpen_Click(object? sender,EventArgs e) {
			CommInboxGridRow? commInboxGridRow=GetInboxRow();
			if(commInboxGridRow!=null) {
				_crmUi!.OpenContact(commInboxGridRow.Row.Contact.ContactNum);
			}
		}

		private void butHandled_Click(object? sender,EventArgs e) {
			CommInboxGridRow? commInboxGridRow=GetInboxRow();
			if(commInboxGridRow==null) {
				return;
			}
			if(commInboxGridRow.ListOpenItemNums.Count==0) {
				MsgBox.Show("This contact has nothing open in the inbox.");
				return;
			}
			//The items the person saw, and when by the server's clock (SeenAt, review finding 4).
			FrmCrmInboxAction frmCrmInboxAction=new FrmCrmInboxAction(_crmUi!,CrmInboxActionKind.Handled,commInboxGridRow.Row.Contact.ContactNum,
				commInboxGridRow.Name,commInboxGridRow.ListOpenItemNums,commInboxGridRow.SeenAt);
			frmCrmInboxAction.ShowDialog();
			if(frmCrmInboxAction.IsDialogOK) {
				Run(ReadInboxAsync);
			}
		}

		private void butNotAFit_Click(object? sender,EventArgs e) {
			CommInboxGridRow? commInboxGridRow=GetInboxRow();
			if(commInboxGridRow==null) {
				return;
			}
			FrmCrmInboxAction frmCrmInboxAction=new FrmCrmInboxAction(_crmUi!,CrmInboxActionKind.NotAFit,commInboxGridRow.Row.Contact.ContactNum,
				commInboxGridRow.Name);
			frmCrmInboxAction.ShowDialog();
			if(frmCrmInboxAction.IsDialogOK) {
				Run(ReadInboxAsync);
			}
		}

		private void butReopen_Click(object? sender,EventArgs e) {
			CommInboxGridRow? commInboxGridRow=GetInboxRow();
			if(commInboxGridRow==null) {
				return;
			}
			if(commInboxGridRow.InboxItemNumLastClosed==null) {
				MsgBox.Show("This contact has no closed item to reopen.");
				return;
			}
			long inboxItemNum=commInboxGridRow.InboxItemNumLastClosed.Value;
			Run(async () => {
				await CrmUi.RunAsync(this,() => _crmUi!.Client.ReopenItem(inboxItemNum));
				await ReadInboxAsync();
			});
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
			_commSoundPlayer??=new CommSoundPlayer(_crmUi!.FuncCreateSoundOutput());
			string problem=_commSoundPlayer.Play(apiMedia);
			if(problem!="") {
				MsgBox.Show(problem);
			}
		}

		private void butStop_Click(object? sender,EventArgs e) {
			_commSoundPlayer?.Stop();
		}

		///<summary>At log off: stops what plays and frees its bytes, and forgets the sign-in's CRM.</summary>
		public void Clear() {
			_commSoundPlayer?.Dispose();
			_commSoundPlayer=null;
			if(_crmUi!=null) {
				_crmUi.ContactChanged-=CrmUi_ContactChanged;
				_crmUi=null;
			}
			_listContacts.Clear();
			_listCalls.Clear();
			_listVoicemails.Clear();
			_listInboxRows.Clear();
			gridContacts.ListGridRows.Clear();
			gridInbox.ListGridRows.Clear();
			gridCalls.ListGridRows.Clear();
			gridVoicemail.ListGridRows.Clear();
			labelBanner.Text="";
		}
		#endregion Buttons
	}
}
