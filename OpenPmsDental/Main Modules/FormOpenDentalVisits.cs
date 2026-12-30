// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): recorded visits in the main window: the dictation host's
// part for them with the program's own windows, red bars, database and API, the timer it is ticked by while a visit is under way, and what the program
// tells it: an appointment that changed, Windows locked or unlocked, and the computer going to sleep. A timer of its own, always on, looks for another copy of
// the program that records a visit on this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private VisitDesk? _visitDesk;

		///<summary>With the dictation host, before a sign-in.</summary>
		private void InitializeVisits(DictationHost dictationHost,IDictationRecords dictationRecords) {
			_visitDesk=new VisitDesk(this,dictationHost);
			dictationHost.AddVisits(_visitDesk,new VisitParts(
				() => new VisitOutbox(VisitOutbox.GetDefaultFolder(),ApiConnection.GetAddressText(),Security.CurUser.UserNum,TimeProvider.System),
				() => new MicrophoneRecorder(),x => VisitSettings.Read(x,ApiConnection.ETags),VisitRecords.ReadAppointment)
			{
				FuncGetWhere=VisitRecords.GetWhere,
				FuncGetNote=(patNum,aptNum,dateVisit) => VisitRecords.GetNote(dictationRecords,patNum,aptNum,dateVisit),
				FuncUserName=Userods.GetName,Computer=new VisitComputer(),
				FuncSubscribeConsents=x => ApiConnection.GetEvents()?.Subscribe(SpeechClient.EventConsent,listEvents => x(),null,DictationInvoke),
			});
			controlChart.StartVisits(dictationHost);
			Disposed+=(sender,e) => _visitDesk.Dispose();
		}

		///<summary>Windows says so on a thread of its own.</summary>
		private void Visits_SessionSwitch(SessionSwitchReason sessionSwitchReason) {
			if(sessionSwitchReason==SessionSwitchReason.SessionLock || sessionSwitchReason==SessionSwitchReason.SessionUnlock) {
				DictationInvoke(() => _dictationHost?.ComputerLocked(sessionSwitchReason==SessionSwitchReason.SessionLock));
			}
		}

		///<summary>Windows says so on a thread of its own. Where it did not say that it goes to sleep, waking up says it all the same.</summary>
		private void Visits_PowerModeChanged(object sender,PowerModeChangedEventArgs e) {
			if(e.Mode==PowerModes.Suspend) {
				DictationInvoke(() => _dictationHost?.ComputerAsleep(true));
			}
			else if(e.Mode==PowerModes.Resume) {
				OpenPmsDentalBusiness.Api.ServerNow.ComputerWoke();//READS-RD9
				_apiStreamWatch?.ComputerWoke();//READS-L5
				DictationInvoke(() => {
					_dictationHost?.ComputerAsleep(true);
					_dictationHost?.ComputerAsleep(false);
				});
			}
		}

		private sealed class VisitDesk:IVisitDesk,IDisposable {
			private readonly FormOpenDental _formOpenDental;
			private readonly Timer _timer=new Timer { Interval=100 };
			private readonly Timer _timerOtherCopy=new Timer { Interval=1000 };
			public IVisitBars Bars { get; }

			public VisitDesk(FormOpenDental formOpenDental,DictationHost dictationHost) {
				_formOpenDental=formOpenDental;
				Bars=new VisitBars(ApiLog.Write);
				_timer.Tick+=(sender,e) => dictationHost.TickVisit();
				_timerOtherCopy.Tick+=(sender,e) => dictationHost.LookForOtherCopy();
				_timerOtherCopy.Start();
			}

			public IVisitWindow OpenVisit(VisitWindowOptions visitWindowOptions) {
				visitWindowOptions.FormOwner=GetOwner(visitWindowOptions.FormOwner);
				visitWindowOptions.FormMain=_formOpenDental;
				FrmVisit frmVisit=new FrmVisit(visitWindowOptions);
				frmVisit.Show();
				return frmVisit;
			}

			public IVisitReviewWindow OpenReview(VisitReviewWindowOptions visitReviewWindowOptions) {
				visitReviewWindowOptions.FormOwner=_formOpenDental;
				FrmVisitReview frmVisitReview=new FrmVisitReview(visitReviewWindowOptions);
				frmVisitReview.Show();
				return frmVisitReview;
			}

			///<summary>The window it was asked for in; else the blocking window in front, which would lie over a window of the program's own.</summary>
			private Form GetOwner(Form? formOwner) {
				if(formOwner!=null && !formOwner.IsDisposed && formOwner.Visible) {
					return formOwner;
				}
				return Application.OpenForms.Cast<Form>().LastOrDefault(x => x.Modal && x.Visible && !x.IsDisposed)??_formOpenDental;
			}

			public void SetTicking(bool isOn) {
				_timer.Enabled=isOn;
			}

			public void Dispose() {
				_timer.Dispose();
				_timerOtherCopy.Dispose();
				Bars.Dispose();
			}
		}
	}
}
