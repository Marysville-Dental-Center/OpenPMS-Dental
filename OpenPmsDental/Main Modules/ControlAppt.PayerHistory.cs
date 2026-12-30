// PAYER-FREQ (docs/specs/payer-history-frequencies.md, section 1.6): the Appointments module reads the payer's history of the view's visits once
// per view (listWorkflowFrequencyChecks with DateFrom and DateTo, off the UI thread, PayerHistoryMarks), again on the module's refresh and on the
// event workflow.frequencycheck.updated, and gives the checks to the appointment panel, which draws the marks. A double-click on a "$" mark opens
// the Treatment Plan module on the patient. Only while the API lists the operation and the user has TPModule and AppointmentsModule.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public partial class ControlAppt {
		///<summary>The view's days asked for.</summary>
		private sealed class PayerHistoryViewAsk {
			public DateTime DateStart;
			public DateTime DateEnd;
		}

		private ApiEventRefresh<PayerHistoryViewAsk,PayerHistoryView>? _apiEventRefreshPayerHistory;
		private ApiEventSubscription? _apiEventSubscriptionPayerHistory;
		private PayerHistoryViewAsk? _payerHistoryViewAskLast;
		private bool _isPayerHistoryShown;

		///<summary>Once, in the constructor.</summary>
		private void PayerHistoryInitialize() {
			contrApptPanel.PayerHistoryMarkDoubleClicked+=contrApptPanel_PayerHistoryMarkDoubleClicked;
			Disposed+=(sender,e) => PayerHistoryEnd();
		}

		///<summary>RefreshAppointmentsIfNeeded, after it read the view's appointments: the view's checks read again, or the marks taken away when the
		///API does not list the operation or the user lacks its permissions.</summary>
		private void PayerHistoryRequestView(DateTime dateStart,DateTime dateEnd) {
			bool isShown=PayerHistoryMarks.IsShown(PayerHistoryMarks.IsServedKept(),Security.IsAuthorized(EnumPermType.TPModule,true),
				Security.IsAuthorized(EnumPermType.AppointmentsModule,true));
			if(!isShown || !IsHandleCreated) {
				if(_isPayerHistoryShown) {
					contrApptPanel.SetPayerHistoryView(PayerHistoryView.Empty,false);
				}
				_isPayerHistoryShown=false;
				_payerHistoryViewAskLast=null;
				return;
			}
			if(_apiEventRefreshPayerHistory==null) {
				PayerHistoryMarks payerHistoryMarks=new PayerHistoryMarks(ApiConnection.GetSession);
				_apiEventRefreshPayerHistory=new ApiEventRefresh<PayerHistoryViewAsk,PayerHistoryView>("Appointments module's payer history",
					x => payerHistoryMarks.ReadView(x.DateStart,x.DateEnd),PayerHistoryApply,x => BeginInvoke(x));
				ApiEventStream? apiEventStream=ApiConnection.GetEvents();
				if(apiEventStream!=null) {
					_apiEventSubscriptionPayerHistory=apiEventStream.Subscribe(PayerHistoryClient.EventUpdated,listEvents => PayerHistoryRequestAgain(),
						() => PayerHistoryRequestAgain(),x => BeginInvoke(x));
				}
			}
			_payerHistoryViewAskLast=new PayerHistoryViewAsk { DateStart=dateStart.Date,DateEnd=dateEnd.Date };
			_apiEventRefreshPayerHistory.Request(_payerHistoryViewAskLast);
		}

		///<summary>The event (or a reset of the stream): the view's checks read again.</summary>
		private void PayerHistoryRequestAgain() {
			if(_payerHistoryViewAskLast!=null) {
				_apiEventRefreshPayerHistory?.Request(_payerHistoryViewAskLast);
			}
		}

		///<summary>On the UI thread: the latest view's checks to the panel; an older view's read is dropped.</summary>
		private void PayerHistoryApply(PayerHistoryViewAsk payerHistoryViewAsk,PayerHistoryView payerHistoryView) {
			if(IsDisposed || !ReferenceEquals(payerHistoryViewAsk,_payerHistoryViewAskLast)) {
				return;
			}
			_isPayerHistoryShown=true;
			contrApptPanel.SetPayerHistoryView(payerHistoryView,true);
		}

		private void contrApptPanel_PayerHistoryMarkDoubleClicked(object? sender,UI.PayerHistoryMarkEventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.TPModule)) {
				return;
			}
			if(Patients.GetLim(e.PatNum).PatNum==0) {
				MsgBox.Show(this,"This patient was not found. It may have been deleted or merged.");
				return;
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.TreatPlan,patNum:e.PatNum);
		}

		private void PayerHistoryEnd() {
			_apiEventSubscriptionPayerHistory?.Dispose();
			_apiEventSubscriptionPayerHistory=null;
			_apiEventRefreshPayerHistory?.Dispose();
			_apiEventRefreshPayerHistory=null;
		}
	}
}
