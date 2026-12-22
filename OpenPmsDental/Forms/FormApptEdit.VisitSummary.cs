// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/specs/ui-organization.md #82): Visit Summary in Edit Appointment's column of
// buttons, for the appointment's day. It is written from what is saved: procedures set complete in this window count once the window is saved. With an
// OpenPMS API that cannot write one safely the button is grey, with the reason under it for those who may read the chart's notes, which it is written from.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public partial class FormApptEdit {
		private UI.Button? _butVisitSummary;
		///<summary>The main window's; the tests give their own.</summary>
		public Func<DocumentWindows?> FuncDocumentWindows=DocumentWindows.Find;

		///<summary>At the end of Load. Not for an appointment with no day (planned, unscheduled) or not saved yet.</summary>
		private void VisitSummary_Load() {
			DocumentWindows? documentWindows=FuncDocumentWindows();
			if(documentWindows==null || !documentWindows.IsShown || _appointment==null || IsNew || _isPlanned
				|| (_appointment.AptStatus!=ApptStatus.Scheduled && _appointment.AptStatus!=ApptStatus.Complete))
			{
				return;
			}
			bool isWritable=documentWindows.VisitSummaryProblem=="";
			if(!isWritable && !Security.IsAuthorized(EnumPermType.ChartModule,suppressMessage:true)) {
				return;
			}
			_butVisitSummary=new UI.Button { Name="butVisitSummary",Text=Lan.g(this,"Visit Summary"),
				Bounds=new Rectangle(butDelete.Left,butDelete.Bottom+(butDelete.Top-butTask.Bottom),butDelete.Width,butDelete.Height),Anchor=butDelete.Anchor,Enabled=isWritable };
			_butVisitSummary.Click+=(sender,e) => FuncDocumentWindows()?.WriteVisitSummary(_appointment.PatNum,_appointment.AptDateTime,_appointment.AptNum);
			LayoutManager.Add(_butVisitSummary,butDelete.Parent);
			if(isWritable) {
				return;
			}
			Label labelVisitSummary=new Label { Name="labelVisitSummary",Text=Lan.g(this,DocumentDraftTexts.SummaryNeedsNewerApiShort),ForeColor=UiTheme.GetColor(EnumUiColor.TextSecondary),
				Bounds=new Rectangle(_butVisitSummary.Left,_butVisitSummary.Bottom+LayoutManager.Scale(2),_butVisitSummary.Width,LayoutManager.Scale(34)),Anchor=butDelete.Anchor };
			LayoutManager.Add(labelVisitSummary,butDelete.Parent);
		}
	}
}
