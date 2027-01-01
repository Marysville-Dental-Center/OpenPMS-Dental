// CRM-1: the patient's Communication window (docs/specs/crm.md, 11.2), from the Family and Chart modules: the contacts linked to the patient
// (listCommContacts with PatNum) and the selected one's timeline, read only, with Open contact. The patient's commlog is the program's own and stays
// as it is: this window shows the API's timeline beside it and copies nothing into it. An ordinary window.
// CRM-2 (crm.md 14.7): the Send a text band above the timeline, and the texts as conversations: for the selected linked contact by its ContactNum; for
// a patient with no linked contact by PatNum (the API texts the chart's wireless phone and files the text under the number's contact, made when there
// is none; that contact's texts carry no PatNum until it is linked, so the window keeps reading the contacts it sent to by their ContactNum and the
// text just sent still shows). It also opens with the keyboard in the box, and the words given, where Open Dental's own patient text window opened
// (14.18, answer 5): WasTextSent tells that caller whether a text went.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	public partial class FrmCrmPatientComm:FrmODBase {
		public const string MessageNoContact="No contact in the CRM is linked to this patient.";
		private const double Pad=8;
		private const double FieldHeight=23;
		private const double ButtonHeight=24;
		private readonly CrmUi _crmUi;
		private readonly long _patNum;
		private readonly string _patientName;
		private readonly string _wirelessPhone;
		private readonly bool _isForText;
		private readonly string _startingText;
		private readonly List<CommContact>? _listContactsPreloaded;
		private readonly List<CommTimelineEntry>? _listTimelinePreloaded;
		private List<CommTimelineEntry> _listEntries=new List<CommTimelineEntry>();
		private List<CommText> _listTexts=new List<CommText>();
		///<summary>The contacts this window texted by PatNum (the API filed the text under the number's contact, 14.12): read by ContactNum too.</summary>
		private readonly HashSet<long> _hashSetContactsSentTo=new HashSet<long>();
		private TimeSpan _timeSpanServerAhead=TimeSpan.Zero;
		///<summary>The refresh (14.9): every 10 seconds it looks whether a read is due: the CRM's interval since the last read, or the fast read for two
		///minutes after a send while a text is pending; only while the window is active and the user is active.</summary>
		private System.Windows.Threading.DispatcherTimer? _dispatcherTimer;
		private DateTimeOffset _dateTimeLastRead;
		private DateTimeOffset? _dateTimeLastSend;
		private bool _isReading;

		///<summary>Whether a text went from this window (the callers of the replaced patient text window act on it, e.g. a confirmation's status).</summary>
		public bool WasTextSent { get; private set; }

		///<summary>listContactsPreloaded and listTimelinePreloaded: the gallery's fictional data, shown without reading the API. wirelessPhone: the chart's
		///wireless phone (the band's "To" for a patient with no linked contact). isForText and startingText: opened to send a text (the keyboard in the
		///box, these words in it).</summary>
		public FrmCrmPatientComm(CrmUi crmUi,long patNum,string patientName,List<CommContact>? listContactsPreloaded=null,
			List<CommTimelineEntry>? listTimelinePreloaded=null,string wirelessPhone="",bool isForText=false,string startingText="")
		{
			_crmUi=crmUi;
			_patNum=patNum;
			_patientName=patientName;
			_listContactsPreloaded=listContactsPreloaded;
			_listTimelinePreloaded=listTimelinePreloaded;
			_wirelessPhone=wirelessPhone;
			_isForText=isForText;
			_startingText=startingText;
			InitializeComponent();
			Load+=FrmCrmPatientComm_Load;
			//CRM-3c (docs/specs/click-to-call.md): a right click on the contact picker calls the chosen contact (for the patient's chart).
			ClickToCallWpf.AddToElement(comboContact,() => comboContact.SelectedIndex<0 ? null
				: CallTargets.ForNumber(CallKind.Contact,comboContact.GetSelected<CommContact>().Phone,comboContact.GetSelected<CommContact>().PatNum??0),
				_crmUi.ClickToCallDialer);
			PreviewKeyDown+=FrmCrmPatientComm_PreviewKeyDown;
			FormClosing+=FrmCrmPatientComm_FormClosing;
			gridTimeline.SelectionCommitted+=(sender,e) => SetPictureEnabled();
			gridTimeline.CellDoubleClick+=(sender,e) => butTextPicture_Click(this,EventArgs.Empty);
			ctrlTextBox.TextSent+=CtrlTextBox_TextSent;
			ctrlTextBox.HeightChanged+=(sender,e) => {
				EscClosesWindow=!ctrlTextBox.IsOptOutOpen;
				LayOut();
			};
		}

		private async void FrmCrmPatientComm_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text="Communication - "+_patientName;
			labelNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelNote.Text="Calls, texts, voicemail and notes from the OpenPMS API. The patient's commlog is separate and unchanged.";
			gridTimeline.BeginUpdate();
			gridTimeline.Columns.Clear();
			//CRM-1b: the History's columns (crm.md 12.5.2): What, the line, When.
			gridTimeline.Columns.Add(new GridColumn("What",80));
			gridTimeline.Columns.Add(new GridColumn("",300) { IsWidthDynamic=true });
			gridTimeline.Columns.Add(new GridColumn("When",130));
			gridTimeline.WrapText=true;
			gridTimeline.EndUpdate();
			butTextPicture.Visible=_crmUi.Session.Permissions.CanSeeTextPictures;
			ctrlTextBox.Initialize(_crmUi,TargetPatient());
			if(_listContactsPreloaded!=null) {
				FillContacts(_listContactsPreloaded);
				ShowTimeline(_listTimelinePreloaded??new List<CommTimelineEntry>());
				ctrlTextBox.SetStartingWords(_startingText);
				LayOut();
				return;
			}
			try {
				CommContactList commContactList=await CrmUi.RunAsync(this,() => _crmUi.Client.ListContacts(new CommContactQuery { PatNum=_patNum }));
				FillContacts(commContactList.Items);
				await ReadTimelineAsync();
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
			if(_startingText!="") {
				ctrlTextBox.SetStartingWords(_startingText);
			}
			LayOut();
			if(_isForText) {
				ctrlTextBox.FocusBox();
			}
			await ctrlTextBox.RefreshAsync();
			_dispatcherTimer=new System.Windows.Threading.DispatcherTimer { Interval=CrmTextMerge.FastReadEvery };
			_dispatcherTimer.Tick+=DispatcherTimer_Tick;
			_dispatcherTimer.Start();
		}

		private async void DispatcherTimer_Tick(object? sender,EventArgs e) {
			DateTimeOffset now=_crmUi.TimeProvider.GetUtcNow();
			bool hasPending=_listTexts.Any(x => x.Direction=="Outbound" && (x.State=="Sending" || x.State=="Unknown"));
			bool isDue=now-_dateTimeLastRead>=TimeSpan.FromSeconds(_crmUi.RefreshSeconds) || CrmTextMerge.IsFastReadDue(_dateTimeLastSend,now,hasPending);
			if(!isDue || _isReading || !IsKeyboardFocusWithin || !_crmUi.FuncIsPollAllowed() || !_crmUi.Session.CanWrite) {
				return;
			}
			_isReading=true;
			try {
				await ReadTimelineAsync(isQuiet:true);
				await ctrlTextBox.RefreshAsync();
			}
			finally {
				_isReading=false;
			}
		}

		///<summary>The band's target with no linked contact: the patient, at the chart's wireless phone (sendCommText with PatNum).</summary>
		private CrmTextTarget TargetPatient() {
			return new CrmTextTarget { PatNum=_patNum,Phone=_wirelessPhone,ChartPatNum=_patNum };
		}

		private static CrmTextTarget TargetContact(CommContact commContact) {
			return new CrmTextTarget { ContactNum=commContact.ContactNum,Phone=commContact.Phone,ChartPatNum=commContact.PatNum>0 ? commContact.PatNum : null,
				IsNoCallerId=commContact.IsNoCallerId,IsOptedOut=commContact.IsOptedOut==true };
		}

		///<summary>The Send a text band (the gallery sets its states through it).</summary>
		public CtrlCrmTextBox TextBand {
			get {
				return ctrlTextBox;
			}
		}

		private void FillContacts(List<CommContact> listContacts) {
			long contactNumSelected=comboContact.SelectedIndex<0 ? 0 : comboContact.GetSelected<CommContact>().ContactNum;
			comboContact.Items.Clear();
			foreach(CommContact commContact in listContacts) {
				comboContact.Items.Add(CommFormat.ContactName(commContact)+", "+CommFormat.FormatPhone(commContact.Phone),commContact);
			}
			bool hasContact=listContacts.Count>0;
			comboContact.IsEnabled=listContacts.Count>1;
			butOpenContact.IsEnabled=hasContact;
			if(hasContact) {
				comboContact.SelectedIndex=Math.Max(0,listContacts.FindIndex(x => x.ContactNum==contactNumSelected));
				ctrlTextBox.SetTarget(TargetContact(comboContact.GetSelected<CommContact>()));
			}
			else {
				labelNote.Text=MessageNoContact;
				ctrlTextBox.SetTarget(TargetPatient());
			}
		}

		private void ShowTimeline(List<CommTimelineEntry> listEntries) {
			_listEntries=listEntries;
			gridTimeline.BeginUpdate();
			gridTimeline.ListGridRows.Clear();
			DateTimeOffset serverNow=_crmUi.TimeProvider.GetUtcNow()+_timeSpanServerAhead;
			foreach(CommTimelineRow commTimelineRow in CrmTextRows.Build(listEntries,_listTexts,_crmUi.Session.TimeZone,_crmUi.FuncUserName,serverNow)) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(commTimelineRow.What);
				gridRow.Cells.Add(commTimelineRow.IsNote ? "      "+commTimelineRow.Text+": "+commTimelineRow.NoteText : commTimelineRow.Text);
				gridRow.Cells.Add(commTimelineRow.When);
				if(commTimelineRow.IsNote) {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
				}
				if(commTimelineRow.IsDanger) {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
				}
				gridRow.Tag=commTimelineRow;
				gridTimeline.ListGridRows.Add(gridRow);
			}
			gridTimeline.EndUpdate();
			SetPictureEnabled();
		}

		///<summary>For the gallery: the texts, as read.</summary>
		public void ShowTexts(List<CommText> listTexts) {
			_listTexts=CrmTextMerge.Merge(new CommText[0],listTexts);
			ShowTimeline(_listEntries);
		}

		///<summary>The selected contact's timeline and texts; with no linked contact, the patient's texts (by PatNum, and by the ContactNum of each
		///contact this window texted).</summary>
		private async System.Threading.Tasks.Task ReadTimelineAsync(bool isQuiet=false) {
			CrmUi crmUi=_crmUi;
			bool canSeeTexts=crmUi.Session.Permissions.CanSeeTexts;
			long? contactNum=comboContact.SelectedIndex<0 ? (long?)null : comboContact.GetSelected<CommContact>().ContactNum;
			long patNum=_patNum;
			List<long> listContactsSentTo=_hashSetContactsSentTo.ToList();
			try {
				(List<CommTimelineEntry> listEntries,List<CommText> listTexts,DateTimeOffset? dateTimeServer)=await CrmUi.RunAsync(gridTimeline,() => {
					List<CommTimelineEntry> listEntriesRead=contactNum==null ? new List<CommTimelineEntry>() : crmUi.Client.ListTimeline(contactNum.Value).Items;
					List<CommText> listTextsRead=new List<CommText>();
					DateTimeOffset? dateTimeServerRead=null;
					if(canSeeTexts) {
						CommTextList commTextList=contactNum==null ? crmUi.Client.ListTexts(null,patNum) : crmUi.Client.ListTexts(contactNum,null);
						listTextsRead.AddRange(commTextList.Items);
						dateTimeServerRead=commTextList.ServerDateTime;
						if(contactNum==null) {
							foreach(long contactNumSentTo in listContactsSentTo) {
								listTextsRead.AddRange(crmUi.Client.ListTexts(contactNumSentTo,null).Items);
							}
						}
					}
					return (listEntriesRead,listTextsRead,dateTimeServerRead);
				});
				if(dateTimeServer!=null) {
					_timeSpanServerAhead=dateTimeServer.Value-_crmUi.TimeProvider.GetUtcNow();
				}
				_listTexts=CrmTextMerge.Merge(new CommText[0],listTexts);
				_dateTimeLastRead=_crmUi.TimeProvider.GetUtcNow();
				ShowTimeline(listEntries);
			}
			catch(ApiException ex) {
				if(isQuiet) {
					ApiLog.Write("The CRM's Communication window could not refresh: "+ex.GetType().Name+" "+ex.Status);
					return;
				}
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		///<summary>A text went (14.7): shown at once; the linked contacts are read again, in case the API filed it under a contact linked to the chart;
		///with none linked, the contact it was filed under is read by its ContactNum from now on.</summary>
		private async void CtrlTextBox_TextSent(object? sender,CommText commText) {
			WasTextSent=true;
			_dateTimeLastSend=_crmUi.TimeProvider.GetUtcNow();
			_listTexts=CrmTextMerge.Merge(_listTexts,new[] { commText });
			ShowTimeline(_listEntries);
			_crmUi.RaiseContactChanged();
			if(comboContact.Items.Count>0 || commText.ContactNum==null) {
				return;
			}
			_hashSetContactsSentTo.Add(commText.ContactNum.Value);
			try {
				CommContactList commContactList=await System.Threading.Tasks.Task.Run(() => _crmUi.Client.ListContacts(new CommContactQuery { PatNum=_patNum }));
				if(commContactList.Items.Count>0) {
					labelNote.Text="Calls, texts, voicemail and notes from the OpenPMS API. The patient's commlog is separate and unchanged.";
					FillContacts(commContactList.Items);
					await ReadTimelineAsync();
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM's Communication window could not read the linked contacts again: "+ex.GetType().Name+" "+ex.Status);
			}
		}

		private void SetPictureEnabled() {
			CommTimelineRow? commTimelineRow=gridTimeline.GetSelectedIndex()<0 ? null : gridTimeline.SelectedTag<CommTimelineRow>();
			butTextPicture.IsEnabled=commTimelineRow?.TextMessage?.Media?.Count>0 && !commTimelineRow.IsNote;
		}

		private void butTextPicture_Click(object? sender,EventArgs e) {
			CommTimelineRow? commTimelineRow=gridTimeline.GetSelectedIndex()<0 ? null : gridTimeline.SelectedTag<CommTimelineRow>();
			CommText? commText=commTimelineRow?.TextMessage;
			if(commText?.Media==null || commText.Media.Count==0 || commTimelineRow!.IsNote || !_crmUi.Session.Permissions.CanSeeTextPictures) {
				return;
			}
			FrmCrmTextPicture frmCrmTextPicture=new FrmCrmTextPicture(_crmUi,commText,_patNum);
			frmCrmTextPicture.Show();
		}

		///<summary>The contact row, the note, the band (its height the same in every state), the timeline taking the rest, Picture and Close.</summary>
		private void LayOut() {
			double width=gridRoot.ActualWidth>0 ? gridRoot.ActualWidth : Width;
			double height=gridRoot.ActualHeight>0 ? gridRoot.ActualHeight : Height;
			if(double.IsNaN(width) || double.IsNaN(height) || width<=0 || height<=0) {
				return;
			}
			double y=Pad+27*2;
			double heightBand=ctrlTextBox.GetBandHeight(height-y-4-Pad-ButtonHeight-Pad);//what the band and the timeline share
			Place(ctrlTextBox,0,y,width,heightBand);
			if(heightBand>0) {
				y+=heightBand+4;
			}
			Place(gridTimeline,Pad,y,width-Pad*2,Math.Max(FieldHeight*3,height-y-Pad-ButtonHeight-Pad));
			Place(butTextPicture,Pad,height-Pad-ButtonHeight,butTextPicture.Width,ButtonHeight);
		}

		private static void Place(FrameworkElement frameworkElement,double x,double y,double width,double height) {
			frameworkElement.HorizontalAlignment=HorizontalAlignment.Left;
			frameworkElement.VerticalAlignment=VerticalAlignment.Top;
			frameworkElement.Margin=new Thickness(x,y,0,0);
			frameworkElement.Width=Math.Max(0,width);
			frameworkElement.Height=Math.Max(0,height);
		}

		private void gridRoot_SizeChanged(object sender,SizeChangedEventArgs e) {
			LayOut();
		}

		private async void comboContact_SelectionChangeCommitted(object? sender,EventArgs e) {
			if(comboContact.SelectedIndex>=0) {
				ctrlTextBox.SetTarget(TargetContact(comboContact.GetSelected<CommContact>()));
			}
			await ReadTimelineAsync();
			await ctrlTextBox.RefreshAsync();
		}

		private void butOpenContact_Click(object? sender,EventArgs e) {
			if(comboContact.SelectedIndex<0) {
				return;
			}
			_crmUi.OpenContact(comboContact.GetSelected<CommContact>().ContactNum);
		}

		private void FrmCrmPatientComm_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOpenContact.IsAltKey(Key.O,e)) {
				butOpenContact_Click(this,new EventArgs());
			}
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,new EventArgs());
			}
			if(!e.Handled && ctrlTextBox.IsShown && ctrlTextBox.HandleAltKey(e)) {
				e.Handled=true;
			}
		}

		private void FrmCrmPatientComm_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			//CRM-2 (14.3): the text being written is not dropped silently.
			if(_listContactsPreloaded==null && ctrlTextBox.IsShown && ctrlTextBox.HasDraft
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Close and drop the text you were writing?"))
			{
				e.Cancel=true;
				return;
			}
			_dispatcherTimer?.Stop();
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
