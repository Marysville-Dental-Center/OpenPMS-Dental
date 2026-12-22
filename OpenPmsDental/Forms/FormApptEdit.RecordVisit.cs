// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/specs/ui-organization.md): Record Visit in Edit Appointment's column of buttons,
// under Visit Summary: today's scheduled appointment, as it is saved, at a type the practice records. An appointment saved here while it is recorded is
// read again at once: set complete, or moved, it ends the recording.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public partial class FormApptEdit {
		private UI.Button? _butRecordVisit;
		///<summary>The main window's; the tests give their own.</summary>
		public Func<DictationHost?> FuncDictationHost=DictationHost.Find;

		///<summary>At the end of Load.</summary>
		private void RecordVisit_Load() {
			DictationHost? dictationHost=FuncDictationHost();
			if(dictationHost==null || _appointment==null || IsNew) {
				return;
			}
			FormClosed+=(sender,e) => dictationHost.AppointmentChanged();
			if(!dictationHost.IsVisitOffered(VisitAppointment.From(_appointment),_appointment.PatNum)) {
				return;
			}
			int step=butTask.Top-butAudit.Top;
			Rectangle rectangleSummary=new Rectangle(butDelete.Left,butDelete.Bottom+(butDelete.Top-butTask.Bottom),butDelete.Width,butDelete.Height);//VisitSummary_Load
			_butRecordVisit=new UI.Button { Name="butRecordVisit",Text=Lan.g(this,"Record Visit"),
				Bounds=new Rectangle(rectangleSummary.Left,rectangleSummary.Top+step,rectangleSummary.Width,rectangleSummary.Height),Anchor=butDelete.Anchor };
			_butRecordVisit.Click+=(sender,e) => dictationHost.RecordVisit(_appointment.PatNum,_appointment.AptNum,this);
			LayoutManager.Add(_butRecordVisit,butDelete.Parent);
		}
	}
}
