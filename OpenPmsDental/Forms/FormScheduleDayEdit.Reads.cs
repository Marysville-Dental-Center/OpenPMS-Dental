// READS-APPT (docs/port-notes/READS-APPT.md, part 6): the day of Edit Day through the OpenPMS API, asked for in the background. Until it is there the window has no day: nothing can be added, and nothing is saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormScheduleDayEdit {
		///<summary>How long until a day without an answer is asked for again.</summary>
		private static readonly TimeSpan _timeSpanAgain=TimeSpan.FromSeconds(5);
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>Whose day is in the window, and its version. Null and "" while the day is read from the database.</summary>
		private ScheduleScope? _scheduleScopeLoaded;
		private string _eTagLoaded="";
		///<summary>The last save had something to send.</summary>
		private bool _isDaySaved;
		///<summary>The day as the last save stored it.</summary>
		private ScheduleDayBlocks? _scheduleDayBlocksSaved;
		///<summary>The question on its way; another one, and closing the window, give it up.</summary>
		private CancellationTokenSource? _cancellationTokenSource;

		private void Reads_Open() {
			_=Handle;//BeginInvoke needs it
			Control controlParent=butSave.Parent!;
			_screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => controlParent.ClientRectangle) { Bounds=controlParent.ClientRectangle,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			LayoutManager.Add(_screenNoticePanel,controlParent);
			_screenNoticePanel.SetNotice(ScreenLoadNoticeKind.Loading,"");//an empty window, not one with an empty day
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => BeginInvoke(x),(screenLoadNoticeKind,text) => {
				if(_scheduleScopeLoaded!=null || screenLoadNoticeKind!=ScreenLoadNoticeKind.Waiting) {//the first day has nothing before it that could stay
					_screenNoticePanel.SetNotice(screenLoadNoticeKind,text);
				}
			},Lan.g(this,"Loading..."));
			Disposed+=(sender,e) => {
				_cancellationTokenSource?.Cancel();
				_screenLoadNotice.Dispose();
			};
		}

		private async void Reads_Load() {
			if(_screenLoadNotice==null) {
				Reads_Open();
			}
			_cancellationTokenSource?.Cancel();
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			_cancellationTokenSource=cancellationTokenSource;
			_listSchedules=null;
			_listSchedulesOld=null;
			DateTime dateSched=_dateSched;
			ScheduleScope scheduleScope=new ScheduleScope(_listProviders.Select(x => x.ProvNum),_listEmployees.Select(x => x.EmployeeNum),comboClinic.ClinicNumSelected);
			_screenLoadNotice!.Tell(ScreenLoadState.Loading);
			while(true) {
				try {
					ScheduleDayBlocks scheduleDayBlocks=await Task.Run(() => ScheduleReads.ReadDay(dateSched,scheduleScope));
					if(!cancellationTokenSource.IsCancellationRequested) {
						bool isFirst=_scheduleScopeLoaded==null;
						Reads_Take(scheduleDayBlocks,scheduleScope);
						_screenLoadNotice.Tell(ScreenLoadState.Shown);
						if(isFirst) {
							textSearch.Select();
						}
					}
					return;
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					if(cancellationTokenSource.IsCancellationRequested) {
						return;
					}
					ApiLog.Write("Edit Day: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
					_screenLoadNotice.Tell(ScreenLoadState.Failed,Lan.g(this,"The day cannot be shown now.")+"\r\n"+((ex as ApiException)?.Message??Lan.g(this,"The answer of the OpenPMS API cannot be used."))
						+"\r\n\r\n"+Lan.g(this,"Open PMS keeps trying. The day shows here as soon as there is an answer."));
				}
				try {
					await Task.Delay(_timeSpanAgain,cancellationTokenSource.Token);
				}
				catch(OperationCanceledException) {
					return;//closed, or another day was asked for
				}
			}
		}

		private void Reads_Take(ScheduleDayBlocks scheduleDayBlocks,ScheduleScope scheduleScope) {
			_scheduleScopeLoaded=scheduleScope;
			_eTagLoaded=scheduleDayBlocks.ETag;
			TakeDay(scheduleDayBlocks.ListSchedules,scheduleScope.ClinicNum);
		}

		///<summary>After a save, when the same day stays in the window: the save's answer has it. False when the day is to be read.</summary>
		private bool Reads_TakeSaved() {
			if(!ApiListWindow.IsReadThroughApi || _scheduleScopeLoaded==null || comboClinic.ClinicNumSelected!=_scheduleScopeLoaded.ClinicNum) {
				return false;
			}
			if(!_isDaySaved) {//nothing was changed
				FillGrid();
				return true;
			}
			if(_scheduleDayBlocksSaved==null) {
				return false;
			}
			Reads_Take(_scheduleDayBlocksSaved,_scheduleScopeLoaded);
			return true;
		}
	}
}
