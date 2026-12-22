// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/specs/ui-organization.md #82): Visit Summary in Edit Appointment's column of
// buttons, for the appointment's day. It is written from what is saved: procedures set complete in this window count once the window is saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using OpenPmsDentalBusiness;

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
			_butVisitSummary=new UI.Button { Name="butVisitSummary",Text=Lan.g(this,"Visit Summary"),
				Bounds=new Rectangle(butDelete.Left,butDelete.Bottom+(butDelete.Top-butTask.Bottom),butDelete.Width,butDelete.Height),Anchor=butDelete.Anchor };
			_butVisitSummary.Click+=(sender,e) => FuncDocumentWindows()?.WriteVisitSummary(_appointment.PatNum,_appointment.AptDateTime,_appointment.AptNum);
			LayoutManager.Add(_butVisitSummary,butDelete.Parent);
		}
	}
}
