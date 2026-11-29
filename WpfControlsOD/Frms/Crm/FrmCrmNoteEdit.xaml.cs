// CRM-1: a note on a contact (docs/specs/crm.md, 11.2): a new note (createCommNote, with "Also put the contact in the inbox" for a general note), or
// an edit of one (the note read alone first, getCommNote, for its ETag; saved with If-Match, updateCommNote) with its earlier versions
// (listCommNoteRevisions). Notes are never deleted. The calls run off the UI thread.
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
	public partial class FrmCrmNoteEdit:FrmODBase {
		public const int MaxBody=5000;
		private readonly CrmUi _crmUi;
		private readonly long _contactNum;
		private readonly long _noteNum;
		private readonly long? _callNum;
		private readonly bool _isReadOnLoad;
		private string _eTag="";

		///<summary>noteNum 0: a new note on the contact (on one of its calls when callNum is given); otherwise the note to edit. isReadOnLoad false: the
		///gallery, which shows the note and its history itself.</summary>
		public FrmCrmNoteEdit(CrmUi crmUi,long contactNum,long noteNum,long? callNum=null,bool isReadOnLoad=true) {
			_crmUi=crmUi;
			_contactNum=contactNum;
			_noteNum=noteNum;
			_callNum=callNum;
			_isReadOnLoad=isReadOnLoad;
			InitializeComponent();
			Load+=FrmCrmNoteEdit_Load;
			PreviewKeyDown+=FrmCrmNoteEdit_PreviewKeyDown;
		}

		private async void FrmCrmNoteEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			bool isNew=_noteNum==0;
			checkPutInInbox.Visible=isNew && _callNum==null && _crmUi.Session.Permissions.CanPutInInbox;
			gridHistory.Visible=!isNew && _crmUi.Session.Permissions.CanSeeNoteHistory;
			//The window is no taller than what is under the note needs: the history, the check box alone, or nothing.
			if(!gridHistory.Visible) {
				Height-=checkPutInInbox.Visible ? gridHistory.Height-checkPutInInbox.Height : gridHistory.Height+8;
			}
			if(isNew) {
				Text="New Note";
				labelAbout.Text=_callNum==null ? "A note on the contact." : "A note on this call.";
				return;
			}
			Text="Edit Note";
			labelAbout.Text="Your change is saved as a new version; the earlier text is kept.";
			if(!_isReadOnLoad) {
				return;
			}
			try {
				CommVersioned<CommNote> commVersioned=await CrmUi.RunAsync(this,() => _crmUi.Client.GetNote(_noteNum));
				_eTag=commVersioned.ETag;
				textBody.Text=commVersioned.Value.Body;
				if(gridHistory.Visible) {
					List<CommNoteRevision> listRevisions=await CrmUi.RunAsync(this,() => _crmUi.Client.ListNoteRevisions(_noteNum));
					FillHistory(listRevisions);
				}
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				IsDialogOK=false;
			}
		}

		///<summary>The earlier versions, newest first (also called by the gallery with fictional ones).</summary>
		public void FillHistory(List<CommNoteRevision> listRevisions) {
			gridHistory.BeginUpdate();
			gridHistory.Columns.Clear();
			gridHistory.Columns.Add(new GridColumn("Replaced",130));
			gridHistory.Columns.Add(new GridColumn("By",90));
			gridHistory.Columns.Add(new GridColumn("Text",280));
			gridHistory.ListGridRows.Clear();
			foreach(CommNoteRevision commNoteRevision in listRevisions) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(CommFormat.DateTimeText(commNoteRevision.DateTimeReplaced,_crmUi.Session.TimeZone));
				gridRow.Cells.Add(_crmUi.FuncUserName(commNoteRevision.ReplacedByUserNum));
				gridRow.Cells.Add(CommTimelineRows.OneLine(commNoteRevision.Body));
				gridHistory.ListGridRows.Add(gridRow);
			}
			gridHistory.EndUpdate();
		}

		///<summary>Shows a note's text without reading it (the gallery).</summary>
		public void ShowBody(string body) {
			textBody.Text=body;
		}

		private void FrmCrmNoteEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private async void butSave_Click(object? sender,EventArgs e) {
			string body=textBody.Text.Trim();
			if(body=="") {
				MsgBox.Show("Enter the note.");
				return;
			}
			if(body.Length>MaxBody) {
				MsgBox.Show("The note is at most "+MaxBody+" characters.");
				return;
			}
			bool isPutInInbox=checkPutInInbox.Visible && checkPutInInbox.Checked==true;
			try {
				if(_noteNum==0) {
					await CrmUi.RunAsync(this,() => _crmUi.Client.CreateNote(_contactNum,body,isPutInInbox,_callNum));
				}
				else {
					string eTag=_eTag;
					await CrmUi.RunAsync(this,() => _crmUi.Client.UpdateNote(_noteNum,body,eTag));
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				return;
			}
			_crmUi.RaiseContactChanged();
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
