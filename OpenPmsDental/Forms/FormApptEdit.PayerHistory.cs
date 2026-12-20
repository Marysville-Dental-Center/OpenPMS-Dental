// PAYER-FREQ (docs/specs/payer-history-frequencies.md, section 1.3; docs/port-notes/PAYER-FREQ.md): Edit Appointment's Read Payer History button
// and its status line, beside the appointment's insurance (aligned with Ins Plan 1) in the empty column under Quick Add, left of the procedures and
// the communication log. Shown only when the OpenPMS API serves the feature PayerHistory; enabled with Insurance Verification on a saved, scheduled
// appointment. The line is read off the UI thread when the window opens and after each workflow.frequencycheck.updated event for the appointment,
// when the estimates the API recomputed are read again for the patient portion; nothing else in the window changes. The logic is in
// PayerHistoryClient. FormApptEdit.cs only gains the call marked PAYER-FREQ.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using Task=System.Threading.Tasks.Task;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Adjustment=OpenPmsDentalBusiness.Adjustment;

namespace OpenPmsDental {
	public partial class FormApptEdit {
		///<summary>What a read asks for: the appointment, and the procedures whose estimates are read again (null: the line only).</summary>
		private sealed class PayerHistoryAsk {
			public long AptNum { get; set; }
			public List<long>? ListProcNums { get; set; }
		}

		///<summary>What a read found: the line ("" for none), and the estimates read again when asked (null otherwise).</summary>
		private sealed class PayerHistoryShown {
			public string Line { get; set; }="";
			public List<ClaimProc>? ListClaimProcs { get; set; }
			public List<Adjustment>? ListAdjustments { get; set; }
		}

		#region Fields - payer history
		private UI.Button? _butPayerHistory;
		///<summary>The button's frame, its size: a disabled button gets no mouse, its parent does, so the tooltip saying why is on both.</summary>
		private Panel? _panelPayerHistory;
		private System.Windows.Forms.Label? _labelPayerHistory;
		private ToolTip? _toolTipPayerHistory;
		private PayerHistoryClient? _payerHistoryClient;
		private ApiEventRefresh<PayerHistoryAsk,PayerHistoryShown>? _apiEventRefreshPayerHistory;
		private ApiEventSubscription? _apiEventSubscriptionPayerHistory;
		#endregion Fields - payer history

		///<summary>At the end of Load: the button and its line when the API serves the payer's history (section 2), the line read off the UI thread for
		///a saved appointment, and the event subscription while the window is open.</summary>
		private void PayerHistory_Load() {
			if(_appointment==null || !PayerHistoryClient.IsServedKept()) {
				return;
			}
			PayerHistory_AddControls();
			PayerHistory_ApplyButton();
			if(!PayerHistory_IsSaved()) {
				return;
			}
			_payerHistoryClient=new PayerHistoryClient(ApiConnection.GetSession);
			PayerHistoryClient payerHistoryClient=_payerHistoryClient;
			_apiEventRefreshPayerHistory=new ApiEventRefresh<PayerHistoryAsk,PayerHistoryShown>("Edit Appointment's payer history",
				x => PayerHistory_Read(payerHistoryClient,x),(ask,shown) => PayerHistory_Show(shown),x => BeginInvoke(x));
			_apiEventRefreshPayerHistory.Request(new PayerHistoryAsk { AptNum=_appointment.AptNum });
			FormClosed+=(sender,e) => PayerHistory_End();
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			if(apiEventStream==null) {
				return;
			}
			_apiEventSubscriptionPayerHistory=apiEventStream.Subscribe(PayerHistoryClient.EventUpdated,
				listEvents => {
					if(listEvents.Any(x => PayerHistoryClient.IsEventFor(x,_appointment.AptNum))) {
						PayerHistory_RequestRead(isEstimatesRead:true);
					}
				},
				() => PayerHistory_RequestRead(isEstimatesRead:true),x => BeginInvoke(x));
		}

		///<summary>Saved: the appointment exists as the API knows it (not a new one this window may still cancel).</summary>
		private bool PayerHistory_IsSaved() {
			return !IsNew && !_isInsertRequired && _appointment.AptNum>0;
		}

		///<summary>On the UI thread: the button, aligned with Ins Plan 1, in the column of Quick Add (its left and width), and the line under it down to
		///the requirements' foot (where PREDET-3's note starts). Sizes from the window's own controls, so 150% keeps them.</summary>
		private void PayerHistory_AddControls() {
			if(_butPayerHistory!=null) {
				return;
			}
			int gap=LayoutManager.Scale(4);
			int left=listQuickAdd.Left;
			int width=listQuickAdd.Width;
			int top=panel1.Top+textInsPlan1.Top;
			int heightButton=butAddComm.Height;
			int topLine=top+heightButton+gap;
			int bottomLine=panel1.Top+textRequirement.Bottom;
			_toolTipPayerHistory=new ToolTip();
			_panelPayerHistory=new Panel { Name="panelPayerHistory",Bounds=new Rectangle(left,top,width,heightButton) };
			_butPayerHistory=new UI.Button { Name="butPayerHistory",Text=Lan.g(this,PayerHistoryClient.TextButton),
				Bounds=new Rectangle(0,0,width,heightButton),Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			_butPayerHistory.Click+=butPayerHistory_Click;
			_panelPayerHistory.Controls.Add(_butPayerHistory);
			_labelPayerHistory=new System.Windows.Forms.Label { Name="labelPayerHistory",ForeColor=UiTheme.Text,BackColor=Color.Transparent,
				Font=labelApptNote.Font,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.TopLeft,Visible=false,
				Bounds=new Rectangle(left,topLine,width,Math.Max(LayoutManager.Scale(17),bottomLine-topLine)) };
			LayoutManager.Add(_panelPayerHistory,this);
			LayoutManager.Add(_labelPayerHistory,this);
			_panelPayerHistory.BringToFront();
			_labelPayerHistory.BringToFront();
		}

		///<summary>On the UI thread: shown, enabled and its tooltip by GetButton (the permission, the appointment saved and scheduled).</summary>
		private void PayerHistory_ApplyButton() {
			if(_butPayerHistory==null) {
				return;
			}
			bool hasPermission=Security.IsAuthorized(EnumPermType.InsuranceVerification,suppressMessage:true);
			bool isScheduled=!_isPlanned && _appointment.AptStatus==ApptStatus.Scheduled;
			PayerHistoryButton payerHistoryButton=PayerHistoryClient.GetButton(true,hasPermission,PayerHistory_IsSaved(),isScheduled);
			PayerHistory_ApplyButton(payerHistoryButton);
		}

		///<summary>On the UI thread: the button as payerHistoryButton says (the gallery passes its states here).</summary>
		private void PayerHistory_ApplyButton(PayerHistoryButton payerHistoryButton) {
			if(_butPayerHistory==null) {
				return;
			}
			_panelPayerHistory!.Visible=payerHistoryButton.IsVisible;
			_butPayerHistory.Enabled=payerHistoryButton.IsEnabled;
			string tip=Lan.g(this,payerHistoryButton.ToolTip);
			_toolTipPayerHistory?.SetToolTip(_butPayerHistory,tip);
			_toolTipPayerHistory?.SetToolTip(_panelPayerHistory,tip);
		}

		private void PayerHistory_RequestRead(bool isEstimatesRead) {
			if(IsDisposed || _apiEventRefreshPayerHistory==null) {
				return;
			}
			List<long>? listProcNums=isEstimatesRead ? _listProceduresForAppointment?.Select(x => x.ProcNum).ToList() : null;
			_apiEventRefreshPayerHistory.Request(new PayerHistoryAsk { AptNum=_appointment.AptNum,ListProcNums=listProcNums });
		}

		///<summary>Off the UI thread: the line (none when it could not be read: logged with its code only), and the estimates when asked.</summary>
		private static PayerHistoryShown PayerHistory_Read(PayerHistoryClient payerHistoryClient,PayerHistoryAsk payerHistoryAsk) {
			PayerHistoryShown payerHistoryShown=new PayerHistoryShown();
			PayerHistoryRead? payerHistoryRead=payerHistoryClient.ReadLine(payerHistoryAsk.AptNum,CultureInfo.CurrentCulture,x => Lans.g("FormApptEdit",x));
			payerHistoryShown.Line=payerHistoryRead?.Line??"";
			if(payerHistoryAsk.ListProcNums!=null) {
				payerHistoryShown.ListClaimProcs=ClaimProcs.RefreshForProcs(payerHistoryAsk.ListProcNums);
				payerHistoryShown.ListAdjustments=Adjustments.GetForProcs(payerHistoryAsk.ListProcNums);
			}
			return payerHistoryShown;
		}

		///<summary>On the UI thread: the line, and the patient portion from the estimates read again; the window's unsaved edits stay.</summary>
		private void PayerHistory_Show(PayerHistoryShown payerHistoryShown) {
			if(IsDisposed) {
				return;
			}
			PayerHistory_ShowLine(payerHistoryShown.Line);
			if(payerHistoryShown.ListClaimProcs!=null && payerHistoryShown.ListAdjustments!=null) {
				_listClaimProcs=payerHistoryShown.ListClaimProcs;
				_listAdjustments=payerHistoryShown.ListAdjustments;
				CalcEstPatientPortion();
				gridPatient.Invalidate();
			}
		}

		///<summary>On the UI thread: the status line ("" hides it), its whole text in the tooltip (the gallery passes its lines here).</summary>
		private void PayerHistory_ShowLine(string line) {
			if(_labelPayerHistory==null) {
				return;
			}
			_labelPayerHistory.Text=line;
			_labelPayerHistory.Visible=line!="";
			_toolTipPayerHistory?.SetToolTip(_labelPayerHistory,line);
		}

		///<summary>Asks the payer again now (readWorkflowFrequencyCheck) off the UI thread: the line says it waits; a refusal in the API's words.</summary>
		private async void butPayerHistory_Click(object? sender,EventArgs e) {
			if(_butPayerHistory==null || !PayerHistory_IsSaved()) {
				return;
			}
			PayerHistoryClient payerHistoryClient=_payerHistoryClient??=new PayerHistoryClient(ApiConnection.GetSession);
			long aptNum=_appointment.AptNum;
			string idempotencyKey=PayerHistoryClient.MakeIdempotencyKey(aptNum,DateTimeOffset.UtcNow);
			_butPayerHistory.Enabled=false;
			try {
				PayerHistoryCallResult payerHistoryCallResult=await Task.Run(() => payerHistoryClient.ReadAgain(aptNum,idempotencyKey));
				if(IsDisposed) {
					return;
				}
				if(payerHistoryCallResult.IsDone) {
					PayerHistory_ShowLine(Lan.g(this,PayerHistoryClient.TextWaiting));
				}
				else {
					MessageBox.Show(this,payerHistoryCallResult.ErrorText);
				}
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				ApiLog.Write("PAYER-FREQ: Edit Appointment's read again could not finish: "+ex.GetType().Name);
			}
			finally {
				if(!IsDisposed) {
					PayerHistory_ApplyButton();
				}
			}
		}

		private void PayerHistory_End() {
			_apiEventSubscriptionPayerHistory?.Dispose();
			_apiEventSubscriptionPayerHistory=null;
			_apiEventRefreshPayerHistory?.Dispose();
			_apiEventRefreshPayerHistory=null;
			_toolTipPayerHistory?.Dispose();
			_toolTipPayerHistory=null;
		}
	}
}
