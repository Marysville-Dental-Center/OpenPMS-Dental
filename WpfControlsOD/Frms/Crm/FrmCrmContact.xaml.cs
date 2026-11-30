// CRM-1: the contact window (docs/specs/crm.md, 11.2): the card on the left and the timeline on the right, one window per contact, an ordinary
// window that can be minimised, maximised and resized. Save sends only what changed with the ETag of what the window shows; Sort as, Merge, Make
// patient, Link and Unlink, notes and their history, Put in inbox, a recording or voicemail played from memory, and the timeline refreshed at the
// CRM's interval while the window is active. Writes are disabled while the API is not answering or the session ended (11.1); the contact for
// callers with no caller ID is read only. Every call runs off the UI thread. The logic is in OpenPmsDentalBusiness.Api.Comm.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmCrmContact:FrmODBase {
		public const string MessageChangedElsewhere="This contact was changed elsewhere; Save will be refused. Close and reopen it to see the change.";
		private static readonly string[] _arrayStagesNoCallerId={ "New","Spam","Business" };
		private readonly CrmUi _crmUi;
		private readonly long _contactNum;
		private readonly CommVersioned<CommContact>? _commVersionedPreloaded;
		private readonly List<CommTimelineEntry>? _listTimelinePreloaded;
		private CommContact _commContact=new CommContact();
		private string _eTag="";
		private List<CommTimelineEntry> _listEntries=new List<CommTimelineEntry>();
		private DispatcherTimer? _dispatcherTimer;
		private CommSoundPlayer? _commSoundPlayer;
		private bool _isRefreshing;
		private bool _isClosingMerged;

		///<summary>commVersionedPreloaded and listTimelinePreloaded: the gallery's fictional contact and timeline, shown without reading the API.</summary>
		public FrmCrmContact(CrmUi crmUi,long contactNum,CommVersioned<CommContact>? commVersionedPreloaded=null,
			List<CommTimelineEntry>? listTimelinePreloaded=null)
		{
			_crmUi=crmUi;
			_contactNum=contactNum;
			_commVersionedPreloaded=commVersionedPreloaded;
			_listTimelinePreloaded=listTimelinePreloaded;
			InitializeComponent();
			Load+=FrmCrmContact_Load;
			FormClosing+=FrmCrmContact_FormClosing;
			PreviewKeyDown+=FrmCrmContact_PreviewKeyDown;
			gridTimeline.CellDoubleClick+=(sender,e) => butEditNote_Click(this,new EventArgs());
		}

		private async void FrmCrmContact_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelBanner.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelStatusValue.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			comboGender.Items.Add("(none)","");
			comboGender.Items.Add("Female","Female");
			comboGender.Items.Add("Male","Male");
			comboGender.Items.Add("Unknown","Unknown");
			comboAssigned.Items.Add("(nobody)",(CrmUser?)null);
			foreach(CrmUser crmUser in _crmUi.ListUsers) {
				comboAssigned.Items.Add(crmUser.Name,crmUser);
			}
			butCall.IsEnabled=_crmUi.FuncCall!=null;
			butCall.ToolTipText=_crmUi.FuncCall==null ? "Calling comes with the softphone." : "Call this number.";
			FillTimelineColumns();
			if(_commVersionedPreloaded!=null && _listTimelinePreloaded!=null) {
				ShowContact(_commVersionedPreloaded);//the gallery: nothing is read
				ShowTimeline(_listTimelinePreloaded);
				return;
			}
			try {
				if(_commVersionedPreloaded!=null) {
					ShowContact(_commVersionedPreloaded);//a list item with its own ETag (crm.md 11.8): no second read
				}
				else {
					CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.GetContact(_contactNum));
					ShowContact(commVersioned);
				}
				CommTimelineList commTimelineList=await CrmUi.RunAsync(this,() => _crmUi.Client.ListTimeline(_contactNum));
				ShowTimeline(commTimelineList.Items);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				Close();
				return;
			}
			StartRefresh();
		}

		#region The card
		///<summary>Shows the contact as read with its ETag (the one the window's next update sends).</summary>
		public void ShowContact(CommVersioned<CommContact> commVersioned) {
			_commContact=commVersioned.Value;
			_eTag=commVersioned.ETag;
			CommContact commContact=_commContact;
			Text="Contact - "+CommFormat.ContactName(commContact);
			labelPhoneValue.Text=CommFormat.FormatPhone(commContact.Phone);
			labelOtherPhonesValue.Text=string.Join(", ",(commContact.OtherPhones??new List<string>()).Select(CommFormat.FormatPhone));
			CommContactEdit commContactEdit=CommContactEdit.From(commContact);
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
			int indexAssigned=0;
			if(commContactEdit.AssignedUserNum!=null) {
				int indexUser=_crmUi.ListUsers.FindIndex(x => x.UserNum==commContactEdit.AssignedUserNum.Value);
				if(indexUser<0) {
					//A user the list does not have (hidden since): shown by name so a save does not unassign by accident.
					_crmUi.ListUsers.Add(new CrmUser(commContactEdit.AssignedUserNum.Value,_crmUi.FuncUserName(commContactEdit.AssignedUserNum.Value)));
					comboAssigned.Items.Add(_crmUi.ListUsers[_crmUi.ListUsers.Count-1].Name,_crmUi.ListUsers[_crmUi.ListUsers.Count-1]);
					indexUser=_crmUi.ListUsers.Count-1;
				}
				indexAssigned=indexUser+1;
			}
			comboAssigned.SelectedIndex=indexAssigned;
			if(commContactEdit.FollowUpAt==null) {
				textFollowUpDate.Text="";
				textFollowUpTime.Text="";
			}
			else {
				DateTime dateTimeFollowUp=CommFormat.ToPractice(commContactEdit.FollowUpAt.Value,_crmUi.Session.TimeZone);
				textFollowUpDate.Value=dateTimeFollowUp.Date;
				textFollowUpTime.Text=dateTimeFollowUp.ToString("t",CultureInfo.CurrentCulture);
			}
			string stage=CommFormat.StageText(commContact.Stage);
			if(commContact.Stage=="Lost" && !string.IsNullOrEmpty(commContact.LostReason)) {
				stage+=": "+CommFormat.LostReasonText(commContact.LostReason);
			}
			labelStageValue.Text=stage;
			comboSortAs.Items.Clear();
			foreach(string stageSortAs in commContact.IsNoCallerId ? _arrayStagesNoCallerId : CommFormat.StagesToSortAs.ToArray()) {
				comboSortAs.Items.Add(CommFormat.StageText(stageSortAs),stageSortAs);
			}
			comboSortAs.SelectedIndex=-1;
			checkCorrection.Checked=false;
			if(commContact.PatNum>0) {
				string name=commContact.PatientName??_crmUi.FuncPatientName(commContact.PatNum!.Value);
				labelPatientValue.Text=(name=="" ? "#"+commContact.PatNum.Value.ToString(CultureInfo.CurrentCulture) : name)
					+(string.IsNullOrEmpty(commContact.LinkedHow) ? "" : " ("+LinkedHowText(commContact.LinkedHow)+")");
			}
			else {
				labelPatientValue.Text="None";
			}
			List<string> listStatus=new List<string>();
			listStatus.Add(commContact.IsOptedOut==null ? "Texts: unknown (the opt-out list could not be read)"
				: (commContact.IsOptedOut==true ? "Texts: opted out (replied STOP)" : "Texts: not opted out"));
			if(commContact.OpenInboxReasons!=null && commContact.OpenInboxReasons.Count>0) {
				listStatus.Add("In the inbox: "+string.Join(", ",commContact.OpenInboxReasons.Select(CommFormat.InboxReasonText)));
			}
			labelStatusValue.Text=string.Join(". ",listStatus)+".";
			SetControlsEnabled();
		}

		private static string LinkedHowText(string linkedHow) {
			switch(linkedHow) {
				case "Created": return "made from this contact";
				case "Linked": return "linked by staff";
				case "AutoMatched": return "matched by the number";
				case "AutoBooked": return "matched by a booked visit";
				default: return linkedHow;
			}
		}

		///<summary>What can be done now: the permissions, the API answering, the no-caller-ID contact (11.1, 11.2).</summary>
		private void SetControlsEnabled() {
			CrmPermissions crmPermissions=_crmUi.Session.Permissions;
			bool canWrite=_crmUi.Session.CanWrite;
			bool isNoCallerId=_commContact.IsNoCallerId;
			bool canEditCard=canWrite && !isNoCallerId;
			foreach(System.Windows.UIElement uIElement in new System.Windows.UIElement[] { textFName,textLName,textPreferred,textEmail,textBirthdate,
				comboGender,textAddress,textAddress2,textCity,textState,textZip,textReferral,comboAssigned,textFollowUpDate,textFollowUpTime })
			{
				uIElement.IsEnabled=canEditCard;
			}
			butSave.IsEnabled=canEditCard;
			comboSortAs.Visible=crmPermissions.CanClassify;
			butSort.Visible=crmPermissions.CanClassify;
			checkCorrection.Visible=crmPermissions.CanClassify;
			labelSortAs.Visible=crmPermissions.CanClassify;
			butSort.IsEnabled=canWrite;
			butMerge.Visible=crmPermissions.CanMerge && !isNoCallerId;
			butMerge.IsEnabled=canWrite;
			butInbox.Visible=crmPermissions.CanPutInInbox && !isNoCallerId && _commContact.Stage!="Spam";
			butInbox.IsEnabled=canWrite;
			bool isLinked=_commContact.PatNum>0;
			butMakePatient.Visible=crmPermissions.CanCreatePatient && !isNoCallerId && !isLinked;
			butLink.Visible=crmPermissions.CanLinkPatient && !isNoCallerId && !isLinked;
			butUnlink.Visible=crmPermissions.CanUnlinkPatient && isLinked;
			butOpenChart.Visible=isLinked;
			butMakePatient.IsEnabled=canWrite;
			butLink.IsEnabled=canWrite;
			butUnlink.IsEnabled=canWrite;
			butAddNote.IsEnabled=canWrite;
			butEditNote.IsEnabled=canWrite;
			butPlay.Visible=crmPermissions.CanPlayRecording || crmPermissions.CanPlayVoicemail;
			butStop.Visible=butPlay.Visible;
			LayOutPatientButtons();
			if(!_crmUi.Session.IsApiAnswering || _crmUi.Session.State==CrmState.Ended) {
				labelBanner.Text=_crmUi.Session.State==CrmState.Ended ? ApiSession.MessageEnded
					: "The OpenPMS API is not answering; changes cannot be saved until it is back.";
			}
		}

		///<summary>The patient buttons of the bottom row start at the left with no gap where a hidden one would be.</summary>
		private void LayOutPatientButtons() {
			double x=8;
			foreach(Button button in new[] { butMakePatient,butLink,butUnlink,butOpenChart }) {
				if(!button.Visible) {
					continue;
				}
				button.Margin=new System.Windows.Thickness(x,0,0,8);
				x+=button.Width+8;
			}
			x=8;
			foreach(Button button in new[] { butSave,butMerge,butInbox }) {
				if(!button.Visible) {
					continue;
				}
				button.Margin=new System.Windows.Thickness(x,0,0,40);
				x+=button.Width+8;
			}
		}

		///<summary>The card's values as typed; null with the problem when a date or time cannot be read.</summary>
		private CommContactEdit? ReadCard(out string problem) {
			problem="";
			if(!textBirthdate.IsValid() || !textFollowUpDate.IsValid() || !textFollowUpTime.IsValid()) {
				problem="Fix the date or time that is not valid.";
				return null;
			}
			CommContactEdit commContactEdit=new CommContactEdit {
				FName=textFName.Text,
				LName=textLName.Text,
				Preferred=textPreferred.Text,
				Email=textEmail.Text,
				Birthdate=textBirthdate.Value==DateTime.MinValue ? (DateOnly?)null : DateOnly.FromDateTime(textBirthdate.Value),
				Gender=comboGender.SelectedIndex<0 ? "" : comboGender.GetSelected<string>(),
				Address=textAddress.Text,
				Address2=textAddress2.Text,
				City=textCity.Text,
				State=textState.Text,
				Zip=textZip.Text,
				ReferralSource=textReferral.Text,
				AssignedUserNum=comboAssigned.SelectedIndex<=0 ? (long?)null : comboAssigned.GetSelected<CrmUser>().UserNum,
			};
			if(textFollowUpDate.Value==DateTime.MinValue) {
				if(textFollowUpTime.Text.Trim()!="") {
					problem="Enter the follow-up's date, or clear its time.";
					return null;
				}
				commContactEdit.FollowUpAt=null;
			}
			else {
				TimeSpan timeSpan=TimeSpan.FromHours(9);//a follow-up without a time: 9:00 AM in the practice
				if(textFollowUpTime.Text.Trim()!="") {
					if(!DateTime.TryParse(textFollowUpTime.Text.Trim(),CultureInfo.CurrentCulture,DateTimeStyles.None,out DateTime dateTimeTime)) {
						problem="The follow-up's time cannot be read.";
						return null;
					}
					timeSpan=dateTimeTime.TimeOfDay;
				}
				DateTimeOffset dateTimeOffset=CommFormat.FromPractice(textFollowUpDate.Value.Date+timeSpan,_crmUi.Session.TimeZone);
				//An unchanged follow-up keeps its moment exactly (the card shows it to the minute).
				bool isUnchanged=_commContact.FollowUpAt!=null
					&& Math.Abs((_commContact.FollowUpAt.Value-dateTimeOffset).TotalMinutes)<1;
				commContactEdit.FollowUpAt=isUnchanged ? _commContact.FollowUpAt : dateTimeOffset;
			}
			return commContactEdit;
		}

		///<summary>Whether the card has edits not saved.</summary>
		private bool HasUnsavedEdits() {
			CommContactEdit? commContactEdit=ReadCard(out _);
			return commContactEdit==null || commContactEdit.BuildUpdate(_commContact).CountFieldsSent()>0;
		}

		private async void butSave_Click(object? sender,EventArgs e) {
			CommContactEdit? commContactEdit=ReadCard(out string problem);
			if(commContactEdit==null) {
				MsgBox.Show(problem);
				return;
			}
			DateTimeOffset now=_crmUi.FuncNow();
			DateOnly today=DateOnly.FromDateTime(CommFormat.ToPractice(now,_crmUi.Session.TimeZone));
			List<string> listProblems=commContactEdit.GetProblems(_commContact,now,today);
			if(listProblems.Count>0) {
				MsgBox.Show(string.Join("\r\n",listProblems));
				return;
			}
			CommContactUpdate commContactUpdate=commContactEdit.BuildUpdate(_commContact);
			if(commContactUpdate.CountFieldsSent()==0) {
				MsgBox.Show("Nothing was changed.");
				return;
			}
			try {
				string eTag=_eTag;
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.UpdateContact(_contactNum,commContactUpdate,eTag));
				ShowContact(commVersioned);
				labelBanner.Text="";
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				return;
			}
			_crmUi.RaiseContactChanged();
		}
		#endregion The card

		#region Sort, merge, patients
		private async void butSort_Click(object? sender,EventArgs e) {
			if(comboSortAs.SelectedIndex<0) {
				MsgBox.Show("Choose what to sort the contact as.");
				return;
			}
			string stage=comboSortAs.GetSelected<string>();
			if(stage=="Lost") {
				//Lost needs the reason: Not a fit is Classify with Stage Lost and the reason, with an optional note (markCommContactNotAFit).
				FrmCrmInboxAction frmCrmInboxAction=new FrmCrmInboxAction(_crmUi,CrmInboxActionKind.NotAFit,_contactNum,CommFormat.ContactName(_commContact));
				frmCrmInboxAction.ShowDialog();
				if(frmCrmInboxAction.IsDialogOK) {
					await ReadContactAgainAsync();//its answer carries no ETag
				}
				return;
			}
			bool isCorrection=checkCorrection.Checked==true;
			try {
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.Classify(_contactNum,stage,null,isCorrection));
				if(commVersioned.ETag=="") {
					await ReadContactAgainAsync();
				}
				else {
					ShowContact(commVersioned);
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				return;
			}
			_crmUi.RaiseContactChanged();
			await RefreshTimelineAsync();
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
			await RefreshTimelineAsync();
		}

		private void butMakePatient_Click(object? sender,EventArgs e) {
			OpenPatientMatch(isMakeFirst:true);
		}

		private void butLink_Click(object? sender,EventArgs e) {
			OpenPatientMatch(isMakeFirst:false);
		}

		private async void OpenPatientMatch(bool isMakeFirst) {
			FrmCrmPatientMatch frmCrmPatientMatch=new FrmCrmPatientMatch(_crmUi,_commContact,_eTag,isMakeFirst);
			frmCrmPatientMatch.ShowDialog();
			if(!frmCrmPatientMatch.IsDialogOK) {
				return;
			}
			await ReadContactAgainAsync();
			_crmUi.RaiseContactChanged();
			if(frmCrmPatientMatch.IsEmailLeftOut) {
				MsgBox.Show("The patient was made. The e-mail was left off the new chart because another patient's chart has it.");
			}
			_crmUi.ActionOpenPatient(frmCrmPatientMatch.PatNumResult);
		}

		private async void butUnlink_Click(object? sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Unlink this contact from its patient? The patient will not be matched to it again automatically.")) {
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

		private void butOpenChart_Click(object? sender,EventArgs e) {
			if(_commContact.PatNum>0) {
				_crmUi.ActionOpenPatient(_commContact.PatNum!.Value);
			}
		}

		private void butCall_Click(object? sender,EventArgs e) {
			//The seam of 11.2: CRM-3c passes FuncCall; until then the button is disabled.
			if(_crmUi.FuncCall!=null && !string.IsNullOrEmpty(_commContact.Phone)) {
				_crmUi.FuncCall(_commContact.Phone!);
			}
		}

		private void butInbox_Click(object? sender,EventArgs e) {
			FrmCrmInboxAction frmCrmInboxAction=new FrmCrmInboxAction(_crmUi,CrmInboxActionKind.PutInInbox,_contactNum,CommFormat.ContactName(_commContact));
			frmCrmInboxAction.ShowDialog();
		}

		///<summary>Reads the contact again (after an action whose answer has no ETag), unless the card has unsaved edits.</summary>
		private async System.Threading.Tasks.Task ReadContactAgainAsync() {
			try {
				CommVersioned<CommContact> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.GetContact(_contactNum));
				ShowContact(commVersioned);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}
		#endregion Sort, merge, patients

		#region The timeline
		private void FillTimelineColumns() {
			gridTimeline.BeginUpdate();
			gridTimeline.Columns.Clear();
			gridTimeline.Columns.Add(new GridColumn("When",130));
			gridTimeline.Columns.Add(new GridColumn("What",80));
			gridTimeline.Columns.Add(new GridColumn("In/Out",50));
			gridTimeline.Columns.Add(new GridColumn("",300) { IsWidthDynamic=true });
			gridTimeline.Columns.Add(new GridColumn("By",80));
			gridTimeline.EndUpdate();
		}

		///<summary>Shows the entries, newest first, with notes under their call or text.</summary>
		public void ShowTimeline(List<CommTimelineEntry> listEntries) {
			_listEntries=listEntries;
			int indexSelected=gridTimeline.GetSelectedIndex();
			gridTimeline.BeginUpdate();
			gridTimeline.ListGridRows.Clear();
			foreach(CommTimelineRow commTimelineRow in CommTimelineRows.Build(listEntries,_crmUi.Session.TimeZone,_crmUi.FuncUserName)) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(commTimelineRow.IsNote ? "" : commTimelineRow.When);
				gridRow.Cells.Add(commTimelineRow.What);
				gridRow.Cells.Add(commTimelineRow.InOut);
				gridRow.Cells.Add(commTimelineRow.IsNote ? "    "+commTimelineRow.Text : commTimelineRow.Text);
				gridRow.Cells.Add(commTimelineRow.By);
				gridRow.Tag=commTimelineRow;
				gridTimeline.ListGridRows.Add(gridRow);
			}
			gridTimeline.EndUpdate();
			if(indexSelected>=0 && indexSelected<gridTimeline.ListGridRows.Count) {
				gridTimeline.SetSelected(indexSelected);
			}
			gridTimeline.Title=listEntries.Count==0 ? "Timeline: nothing yet" : "Timeline";
		}

		private void StartRefresh() {
			_dispatcherTimer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(_crmUi.RefreshSeconds) };
			_dispatcherTimer.Tick+=DispatcherTimer_Tick;
			_dispatcherTimer.Start();
		}

		private async void DispatcherTimer_Tick(object? sender,EventArgs e) {
			//11.5: only while this window is the active one, the user is active, the API answering, and no note being edited (a modal window is then
			//active, not this one).
			if(_isRefreshing || !IsKeyboardFocusWithin || !_crmUi.FuncIsPollAllowed() || !_crmUi.Session.CanWrite) {
				return;
			}
			try {
				await RefreshTimelineAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The CRM's contact window could not refresh its timeline: "+ex.GetType().Name);
			}
		}

		///<summary>Reads the first page again and merges it (11.5): entries replaced by their key, new ones on top; a new Change reads the card again
		///unless it has unsaved edits, which the banner then warns about.</summary>
		private async System.Threading.Tasks.Task RefreshTimelineAsync() {
			_isRefreshing=true;
			try {
				CommTimelineList commTimelineList=await System.Threading.Tasks.Task.Run(() => _crmUi.Client.ListTimeline(_contactNum));
				List<CommTimelineEntry> listMerged=CommTimelineMerge.MergeFirstPage(_listEntries,commTimelineList.Items,out bool hasNewChange);
				ShowTimeline(listMerged);
				if(hasNewChange) {
					if(HasUnsavedEdits()) {
						labelBanner.Text=MessageChangedElsewhere;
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

		private async void butMore_Click(object? sender,EventArgs e) {
			int offset=_listEntries.Count;
			try {
				CommTimelineList commTimelineList=await CrmUi.RunAsync(this,() => _crmUi.Client.ListTimeline(_contactNum,offset));
				if(commTimelineList.Items.Count==0) {
					MsgBox.Show("That is the whole timeline.");
					return;
				}
				ShowTimeline(CommTimelineMerge.AppendOlder(_listEntries,commTimelineList.Items));
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		private CommTimelineRow? GetSelectedRow() {
			if(gridTimeline.GetSelectedIndex()<0) {
				return null;
			}
			return gridTimeline.SelectedTag<CommTimelineRow>();
		}

		private void butAddNote_Click(object? sender,EventArgs e) {
			CommTimelineRow? commTimelineRow=GetSelectedRow();
			long? callNum=null;
			if(commTimelineRow!=null && !commTimelineRow.IsNote && commTimelineRow.Entry?.Kind=="Call" && commTimelineRow.Entry.Key>0
				&& MsgBox.Show(this,MsgBoxButtons.YesNo,"Add the note to the selected call? No: a note on the contact."))
			{
				callNum=commTimelineRow.Entry.Key;
			}
			FrmCrmNoteEdit frmCrmNoteEdit=new FrmCrmNoteEdit(_crmUi,_contactNum,0,callNum);
			frmCrmNoteEdit.ShowDialog();
			if(frmCrmNoteEdit.IsDialogOK) {
				_ = RefreshTimelineAsync();
			}
		}

		private void butEditNote_Click(object? sender,EventArgs e) {
			CommTimelineRow? commTimelineRow=GetSelectedRow();
			long noteNum=0;
			long authorUserNum=0;
			if(commTimelineRow?.Note!=null) {
				noteNum=commTimelineRow.Note.NoteNum;
				authorUserNum=commTimelineRow.Note.AuthorUserNum;
			}
			else if(commTimelineRow?.Entry?.Kind=="Note" && commTimelineRow.Entry.Key>0) {
				noteNum=commTimelineRow.Entry.Key.Value;
				authorUserNum=commTimelineRow.Entry.UserNum??0;
			}
			if(noteNum==0) {
				if(sender!=this) {
					MsgBox.Show("Choose a note in the timeline.");
				}
				return;
			}
			if(!_crmUi.Session.Permissions.CanEditNote(authorUserNum,_crmUi.Session.UserNum)) {
				MsgBox.Show(CommClient.MessageNoteEditForbidden);
				return;
			}
			FrmCrmNoteEdit frmCrmNoteEdit=new FrmCrmNoteEdit(_crmUi,_contactNum,noteNum);
			frmCrmNoteEdit.ShowDialog();
			if(frmCrmNoteEdit.IsDialogOK) {
				_ = RefreshTimelineAsync();
			}
		}

		private async void butPlay_Click(object? sender,EventArgs e) {
			CommTimelineRow? commTimelineRow=GetSelectedRow();
			CommTimelineEntry? commTimelineEntry=commTimelineRow?.Entry;
			if(commTimelineEntry==null || commTimelineEntry.Key==null || (commTimelineEntry.Kind!="Call" && commTimelineEntry.Kind!="Voicemail")) {
				MsgBox.Show("Choose a call or a voicemail in the timeline.");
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
				_commSoundPlayer??=new CommSoundPlayer(_crmUi.FuncCreateSoundOutput());
				string problem=_commSoundPlayer.Play(apiMedia);
				if(problem!="") {
					MsgBox.Show(problem);
				}
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		private void butStop_Click(object? sender,EventArgs e) {
			_commSoundPlayer?.Stop();
		}
		#endregion The timeline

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
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void FrmCrmContact_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			if(!_isClosingMerged && _listTimelinePreloaded==null && butSave.IsEnabled && HasUnsavedEdits()
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"The contact has changes that are not saved. Close anyway?"))
			{
				e.Cancel=true;
				return;
			}
			_dispatcherTimer?.Stop();
			_commSoundPlayer?.Dispose();//the recording's bytes are freed (section 6: never kept on the workstation)
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
