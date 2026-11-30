// CRM-1: the patient's Communication window (docs/specs/crm.md, 11.2), from the Family and Chart modules: the contacts linked to the patient
// (listCommContacts with PatNum) and the selected one's timeline, read only, with Open contact. The patient's commlog is the program's own and stays
// as it is: this window shows the API's timeline beside it and copies nothing into it. An ordinary window.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmCrmPatientComm:FrmODBase {
		public const string MessageNoContact="No contact in the CRM is linked to this patient.";
		private readonly CrmUi _crmUi;
		private readonly long _patNum;
		private readonly string _patientName;
		private readonly List<CommContact>? _listContactsPreloaded;
		private readonly List<CommTimelineEntry>? _listTimelinePreloaded;

		///<summary>listContactsPreloaded and listTimelinePreloaded: the gallery's fictional data, shown without reading the API.</summary>
		public FrmCrmPatientComm(CrmUi crmUi,long patNum,string patientName,List<CommContact>? listContactsPreloaded=null,
			List<CommTimelineEntry>? listTimelinePreloaded=null)
		{
			_crmUi=crmUi;
			_patNum=patNum;
			_patientName=patientName;
			_listContactsPreloaded=listContactsPreloaded;
			_listTimelinePreloaded=listTimelinePreloaded;
			InitializeComponent();
			Load+=FrmCrmPatientComm_Load;
			PreviewKeyDown+=FrmCrmPatientComm_PreviewKeyDown;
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
			if(_listContactsPreloaded!=null) {
				FillContacts(_listContactsPreloaded);
				ShowTimeline(_listTimelinePreloaded??new List<CommTimelineEntry>());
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
		}

		private void FillContacts(List<CommContact> listContacts) {
			comboContact.Items.Clear();
			foreach(CommContact commContact in listContacts) {
				comboContact.Items.Add(CommFormat.ContactName(commContact)+", "+CommFormat.FormatPhone(commContact.Phone),commContact);
			}
			bool hasContact=listContacts.Count>0;
			comboContact.IsEnabled=listContacts.Count>1;
			butOpenContact.IsEnabled=hasContact;
			if(hasContact) {
				comboContact.SelectedIndex=0;
			}
			else {
				labelNote.Text=MessageNoContact;
			}
		}

		private void ShowTimeline(List<CommTimelineEntry> listEntries) {
			gridTimeline.BeginUpdate();
			gridTimeline.ListGridRows.Clear();
			foreach(CommTimelineRow commTimelineRow in CommTimelineRows.Build(listEntries,_crmUi.Session.TimeZone,_crmUi.FuncUserName)) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(commTimelineRow.What);
				gridRow.Cells.Add(commTimelineRow.IsNote ? "      "+commTimelineRow.Text+": "+commTimelineRow.NoteText : commTimelineRow.Text);
				gridRow.Cells.Add(commTimelineRow.When);
				if(commTimelineRow.IsNote) {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
				}
				gridTimeline.ListGridRows.Add(gridRow);
			}
			gridTimeline.EndUpdate();
		}

		private async System.Threading.Tasks.Task ReadTimelineAsync() {
			if(comboContact.SelectedIndex<0) {
				ShowTimeline(new List<CommTimelineEntry>());
				return;
			}
			long contactNum=comboContact.GetSelected<CommContact>().ContactNum;
			try {
				CommTimelineList commTimelineList=await CrmUi.RunAsync(this,() => _crmUi.Client.ListTimeline(contactNum));
				ShowTimeline(commTimelineList.Items);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		private async void comboContact_SelectionChangeCommitted(object? sender,EventArgs e) {
			await ReadTimelineAsync();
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
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
