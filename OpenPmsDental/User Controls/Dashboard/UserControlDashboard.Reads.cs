// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 10): the patient dashboard read through the OpenPMS API, in one answer for each layout that is open. Off in this build, where the database is read.
// It follows every change by itself, whatever module stands beside it. Nothing is asked for or drawn from a file on the window's thread: the answer goes to the dashboard's refresh thread, as what is read
// from the database does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class UserControlDashboard {
		private sealed class WidgetRead {
			public ApiScreen<DashboardQuestion,DashboardFacts> Screen=null!;
			public ScreenLoadNotice Notice=null!;
		}

		private readonly Dictionary<UserControlDashboardWidget,WidgetRead> _dictWidgetReads=new Dictionary<UserControlDashboardWidget,WidgetRead>();

		///<summary>isAnew: somebody clicked Refresh. Else the same patient is asked for again only when something changed.</summary>
		private void Reads_Ask(bool isAnew) {
			this.InvokeIfRequired(() => {
				foreach(UserControlDashboardWidget widget in ListOpenWidgets) {
					if(widget.SheetDefWidget==null) {
						continue;
					}
					if(!_dictWidgetReads.TryGetValue(widget,out WidgetRead? widgetRead)) {
						_dictWidgetReads[widget]=widgetRead=Reads_Open(widget);
					}
					if(FormOpenDental.PatNumCur==0) {
						widgetRead.Screen.Leave();
						widgetRead.Notice.Tell(ScreenLoadState.Shown);
						Reads_Show(widget,DashboardFacts.MakeEmpty());
						continue;
					}
					widgetRead.Screen.Ask(new DashboardQuestion(FormOpenDental.PatNumCur,widget.SheetDefWidget.SheetDefNum,Clinics.ClinicNum),isAnew);
				}
			});
		}

		private WidgetRead Reads_Open(UserControlDashboardWidget widget) {
			void Invoke(Action action) => BeginInvoke(action);
			WidgetRead widgetRead=new WidgetRead();
			widgetRead.Notice=new ScreenLoadNotice(TimeProvider.System,Invoke,(screenLoadNoticeKind,text) => widget.ShowNotice(text),Lan.g(this,"Loading..."));
			widgetRead.Screen=new ApiScreen<DashboardQuestion,DashboardFacts>(new ApiScreenSurroundings { ActionInvoke=Invoke },"Patient dashboard",DashboardReads.Read,x => Reads_Show(widget,x),
				(screenLoadState,exception) => Reads_StateChanged(widget,widgetRead,screenLoadState,exception));
			return widgetRead;
		}

		private void Reads_Show(UserControlDashboardWidget widget,DashboardFacts dashboardFacts) {
			StartRefreshThread(x => x==widget && x.TryShowFacts(dashboardFacts),REFRESH_THREAD_NAME);
		}

		private void Reads_StateChanged(UserControlDashboardWidget widget,WidgetRead widgetRead,ScreenLoadState screenLoadState,Exception? exception) {
			if(IsDisposed || widget.IsDisposed) {
				return;
			}
			ApiException? apiException=screenLoadState==ScreenLoadState.Failed ? exception as ApiException : null;
			if(apiException?.Code=="not_granted" || apiException?.Code=="not_a_dashboard") {//as when the layout is gone
				BeginInvoke(new Action(widget.CloseWidget));
				return;
			}
			if(apiException?.Status==404 || apiException?.Code=="patient_archived") {//for this user there is no such patient; a layout that is gone closes the widget
				widgetRead.Notice.Tell(ScreenLoadState.Shown);
				Reads_Show(widget,DashboardFacts.MakeEmpty());
				return;
			}
			widgetRead.Notice.Tell(screenLoadState,screenLoadState!=ScreenLoadState.Failed ? "" : Lan.g(this,"The dashboard cannot be shown now.")+" "
				+(apiException?.Message??Lan.g("ReadsNotice","The answer of the OpenPMS API cannot be used.")));
		}

		private void Reads_Close(UserControlDashboardWidget widget) {
			if(_dictWidgetReads.Remove(widget,out WidgetRead? widgetRead)) {
				widgetRead.Screen.Dispose();
				widgetRead.Notice.Dispose();
			}
		}
	}
}
