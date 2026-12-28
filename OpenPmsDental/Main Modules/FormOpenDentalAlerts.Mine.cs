// READS-TASKS, piece B6 (docs/port-notes/READS-TASKS.md, section 5 and part 6): the user's alerts in the main window when they are read through the OpenPMS API (MyAlertReads), and the figure in the Reports
// menu. Off in this build, where CheckAlerts asks the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>From the sign-in's stream until it ends; null when the alerts are not read through the API.</summary>
		private ApiScreenRefresh<AlertLines>? _apiScreenRefreshAlerts;
		private long _clinicNumAlerts;
		///<summary>When the sign-in's stream was last tried, as Environment.TickCount64.</summary>
		private long _ticksApiEventsTried;
		private bool _isCountingUnfinalized;

		///<summary>On the UI thread, before the sign-in's stream starts, and for another clinic.</summary>
		private void StartMyAlerts(ApiEventStream apiEventStream,long userNum) {
			EndMyAlerts();
			_clinicNumAlerts=Clinics.ClinicNum;
			ApiScreenRefresh<AlertLines>? apiScreenRefresh=null;
			apiScreenRefresh=MyAlertReads.Create(_clinicNumAlerts,userNum,x => {
				if(_apiScreenRefreshAlerts==apiScreenRefresh) {//else another clinic was chosen, or the user logged off
					ShowAlerts(x);
				}
			},x => BeginInvoke(x),apiEventStream,TimeProvider.System);
			_apiScreenRefreshAlerts=apiScreenRefresh;
			apiScreenRefresh.Start();
		}

		///<summary>With the sign-in's subscriptions.</summary>
		private void EndMyAlerts() {
			_apiScreenRefreshAlerts?.Dispose();
			_apiScreenRefreshAlerts=null;
		}

		///<summary>For another clinic. A save brings the alerts with its answer, and the events the rest.</summary>
		private void CheckMyAlerts() {
			if(_apiScreenRefreshAlerts!=null && _apiEventStream!=null && Security.CurUser!=null && _clinicNumAlerts!=Clinics.ClinicNum) {
				StartMyAlerts(_apiEventStream,Security.CurUser.UserNum);
			}
		}

		///<summary>On the UI thread.</summary>
		private void ShowAlerts(AlertLines alertLines) {
			_alertLines=alertLines;
			AddAlertsToMenu();
			if(_formAlerts!=null && _formAlerts.Visible) {
				ShowAlertsInWindow();
			}
		}

		private void ShowAlertsInWindow() {
			_formAlerts.ListAlertItems=_alertLines.Items.ToList();
			_formAlerts.ListAlertReads=_alertLines.Reads.ToList();
			_formAlerts.FillGrid();
		}

		///<summary>With each pass of the signals' timer while the API was away when the user signed in: the stream, and with it the user's tasks and alerts, once it is back. Once a minute.</summary>
		private void TryApiEventsAgain() {
			if(_apiEventStream!=null || Environment.TickCount64-_ticksApiEventsTried<60000) {
				return;
			}
			_ticksApiEventsTried=Environment.TickCount64;
			BeginApiEventsThread();
		}

		///<summary>READS-TASKS E5: the number beside the report, asked for when its menu opens, for a user who may open it. Without an answer the name stands alone.</summary>
		private async void menuItemReports_DropDownOpening(object? sender,EventArgs e) {
			if(!TaskReads.IsOn() || _isCountingUnfinalized || Security.CurUser==null) {
				return;
			}
			DisplayReport? displayReport=DisplayReports.GetWhere(x => x.InternalName==DisplayReports.ReportNames.UnfinalizedInsPay).FirstOrDefault();
			if(displayReport==null || displayReport.IsHidden || !GroupPermissions.HasReportPermission(DisplayReports.ReportNames.UnfinalizedInsPay,Security.CurUser)) {
				return;
			}
			_isCountingUnfinalized=true;
			string text=Lan.g(this,"Unfinalized Payments");
			try {
				int count=await MyAlertReads.CountUnfinalizedAsync(CancellationToken.None);
				text+=": "+count;
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-TASKS: the unfinalized payments were not counted: "+ex.ToLogLine());
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//nobody waits for it
				ApiLog.Write("READS-TASKS: the unfinalized payments were not counted: "+ex.GetType().Name);
			}
			finally {
				_isCountingUnfinalized=false;
			}
			if(!IsDisposed) {
				_menuItemUnfinalizedPay.Text=text;
			}
		}
	}
}
