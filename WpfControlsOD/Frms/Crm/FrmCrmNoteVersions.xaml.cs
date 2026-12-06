// CRM-1b: Earlier versions... of a note (docs/specs/crm.md, 12.5.2): CRM-1's list of a note's earlier versions (listCommNoteRevisions), read only.
// CRM-1's note dialog is retired: a new note and an edit are made in place in the contact window (12.8). Notes are never deleted.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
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
	public partial class FrmCrmNoteVersions:FrmODBase {
		private readonly CrmUi _crmUi;
		private readonly long _noteNum;
		private readonly bool _isReadOnLoad;

		///<summary>isReadOnLoad false: the gallery, which shows the versions itself.</summary>
		public FrmCrmNoteVersions(CrmUi crmUi,long noteNum,bool isReadOnLoad=true) {
			_crmUi=crmUi;
			_noteNum=noteNum;
			_isReadOnLoad=isReadOnLoad;
			InitializeComponent();
			Load+=FrmCrmNoteVersions_Load;
			PreviewKeyDown+=FrmCrmNoteVersions_PreviewKeyDown;
		}

		private async void FrmCrmNoteVersions_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelAbout.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			FillHistory(new List<CommNoteRevision>());
			if(!_isReadOnLoad) {
				return;
			}
			try {
				List<CommNoteRevision> listRevisions=await CrmUi.RunAsync(this,() => _crmUi.Client.ListNoteRevisions(_noteNum));
				FillHistory(listRevisions);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		///<summary>The earlier versions, newest first (also called by the gallery with fictional ones).</summary>
		public void FillHistory(List<CommNoteRevision> listRevisions) {
			gridHistory.BeginUpdate();
			gridHistory.Columns.Clear();
			gridHistory.Columns.Add(new GridColumn("Replaced",130));
			gridHistory.Columns.Add(new GridColumn("By",90));
			gridHistory.Columns.Add(new GridColumn("Text",300) { IsWidthDynamic=true });
			gridHistory.WrapText=true;
			gridHistory.ListGridRows.Clear();
			foreach(CommNoteRevision commNoteRevision in listRevisions) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(CommFormat.DateTimeText(commNoteRevision.DateTimeReplaced,_crmUi.Session.TimeZone));
				gridRow.Cells.Add(_crmUi.FuncUserName(commNoteRevision.ReplacedByUserNum));
				gridRow.Cells.Add(CommTimelineRows.OneLine(commNoteRevision.Body));
				gridHistory.ListGridRows.Add(gridRow);
			}
			gridHistory.EndUpdate();
			gridHistory.Title=listRevisions.Count==0 && !_isReadOnLoad ? "No earlier versions" : "Earlier versions";
		}

		private void FrmCrmNoteVersions_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,EventArgs.Empty);
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
