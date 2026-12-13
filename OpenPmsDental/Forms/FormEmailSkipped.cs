// OS-EMAIL (docs/specs/od-service-jobs-api.md, section 6): Patients Not E-mailed, the patients the OpenPMS API skips for a recall, reactivation or
// confirmation e-mail, with the reason and the list they were selected in. The Recall List and the Confirmation List show it before sending
// (checkEmailRecipients) and after, for a patient refused while sending. Copy puts the rows on the clipboard.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Email;

namespace OpenPmsDental {
	///<summary>The skipped patients, read only. listName: the list they were selected in ("Recall", "Reactivation", "Confirmation").</summary>
	public partial class FormEmailSkipped:FormODBase {
		private readonly List<EmailRecipientSkipped> _listSkipped;
		private readonly string _listName;
		private readonly EmailSkippedWhen _emailSkippedWhen;

		public FormEmailSkipped(List<EmailRecipientSkipped> listSkipped,string listName,EmailSkippedWhen emailSkippedWhen) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_listSkipped=listSkipped;
			_listName=listName;
			_emailSkippedWhen=emailSkippedWhen;
		}

		private void FormEmailSkipped_Load(object sender,EventArgs e) {
			labelIntro.Text=EmailRecipients.GetSkippedIntro(_emailSkippedWhen,_listSkipped.Count);
			FillGrid();
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Patient"),170));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Reason"),290){ IsWidthDynamic=true });
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"List"),100));
			gridMain.ListGridRows.Clear();
			foreach(EmailRecipientSkipped skipped in _listSkipped) {
				GridRow gridRow=new GridRow(EmailRecipients.GetSkippedCells(skipped,_listName));
				gridRow.Tag=skipped;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private void butCopy_Click(object sender,EventArgs e) {
			try {
				ODClipboard.SetClipboard(EmailRecipients.GetSkippedCopyText(_listSkipped,_listName));
			}
			catch(Exception ex) when(ex is System.Runtime.InteropServices.ExternalException || ex is System.Threading.ThreadStateException) {
				MsgBox.Show(this,"The list could not be copied: another program is using the clipboard. Try again.");
			}
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}
