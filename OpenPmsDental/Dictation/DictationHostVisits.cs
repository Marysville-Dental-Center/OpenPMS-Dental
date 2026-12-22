// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): what the host works with for recorded visits, as seams: the
// windows and the red bars (IVisitDesk), and the API, the database, the disk and the hardware (VisitParts). The program's own are in FormOpenDentalVisits.cs;
// the tests give fakes, so the host's duties run without a window, a microphone or a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public interface IVisitDesk {
		IVisitBars Bars { get; }
		IVisitWindow OpenVisit(VisitWindowOptions visitWindowOptions);
		IVisitReviewWindow OpenReview(VisitReviewWindowOptions visitReviewWindowOptions);
		///<summary>TickVisit is called about ten times a second while on.</summary>
		void SetTicking(bool isOn);
	}

	///<summary>Which group note takes a visit's text, and the procedure it is made for where there is none yet.</summary>
	public sealed class VisitNotePlace {
		public DictationNoteChoice Choice { get; }
		///<summary>With Choice.IsToMake.</summary>
		public DictationProcedure? Procedure { get; }

		public VisitNotePlace(DictationNoteChoice dictationNoteChoice,DictationProcedure? dictationProcedure=null) {
			Choice=dictationNoteChoice;
			Procedure=dictationProcedure;
		}
	}

	public sealed class VisitParts {
		///<summary>The signed-in user's, made at each sign-in.</summary>
		public Func<VisitOutbox> FuncOutbox { get; }
		public Func<IDictationRecorder> FuncRecorder { get; }
		///<summary>VisitSettings.Read with the sign-in's session. In the background; throws ApiException.</summary>
		public Func<Func<ApiSession>,VisitSettings> FuncReadSettings { get; }
		///<summary>The appointment, read now, null when it is not there. In the background.</summary>
		public Func<long,VisitAppointment?> FuncReadAppointment { get; }
		///<summary>"Consultation, 12/21/2026 9:00 AM", of an appointment.</summary>
		public Func<long,string> FuncGetWhere { get; set; }=x => "";
		///<summary>The group note of a patient's visit: patNum, aptNum, the day it was recorded.</summary>
		public Func<long,long,DateTime,VisitNotePlace> FuncGetNote { get; set; }=(x,y,z) => new VisitNotePlace(DictationNoteChoice.Refused(VisitTexts.NoVisitNote));
		public Func<long,string> FuncUserName { get; set; }=x => "";
		///<summary>Calls the action, on the UI thread, when a patient's answer was recorded anywhere; null with no event stream.</summary>
		public Func<Action,IDisposable?> FuncSubscribeConsents { get; set; }=x => null;
		///<summary>Null for the disk's.</summary>
		public Func<long>? FuncBytesFree { get; set; }
		///<summary>Tells the other copies of the program on this computer of a recording, and this one of theirs; null for no others.</summary>
		public VisitComputer? Computer { get; set; }

		public VisitParts(Func<VisitOutbox> funcOutbox,Func<IDictationRecorder> funcRecorder,Func<Func<ApiSession>,VisitSettings> funcReadSettings,
			Func<long,VisitAppointment?> funcReadAppointment)
		{
			FuncOutbox=funcOutbox;
			FuncRecorder=funcRecorder;
			FuncReadSettings=funcReadSettings;
			FuncReadAppointment=funcReadAppointment;
		}
	}
}
