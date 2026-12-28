// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 4.1): a task pops up as soon as the OpenPMS API's event names it, and not only with the next refresh signal; the signal
// that says the same later does not pop it up again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private readonly TaskPopupOnce _taskPopupOnce=new TaskPopupOnce(TimeProvider.System);

		///<summary>On the UI thread, before the sign-in's stream starts.</summary>
		private void SubscribeTaskEvents(ApiEventStream apiEventStream,long userNum) {
			if(TaskReads.IsOn()) {//READS-TASKS B2: they follow the stream themselves
				StartMyTasks(apiEventStream,userNum);
				StartMyAlerts(apiEventStream,userNum);//B6
				return;
			}
			if(!TaskCalls.IsOn()) {
				return;
			}
			TaskEvents taskEvents=new TaskEvents(listTaskNums => TaskReads.GetMyTasks(Clinics.ClinicNum,listTaskNums),
				(listPopup,listMarked,listTasks) => BeginInvoke(() => ShowTaskEvents(userNum,listPopup,listMarked,listTasks)));
			_listApiEventSubscriptions.Add(apiEventStream.Subscribe(TaskEvents.TypePopup,taskEvents.Note));
			_listApiEventSubscriptions.Add(apiEventStream.Subscribe(TaskEvents.TypeUnread,taskEvents.Note));
		}

		private void ShowTaskEvents(long userNum,List<long> listPopup,List<long> listMarked,List<Task> listTasks) {
			if(Security.CurUser?.UserNum!=userNum || _listTasksReminders==null) {
				return;//logged off meanwhile, or the first signals are not read yet, which show everything
			}
			List<Signalod> listSignalods=TaskEvents.MakeSignals(listPopup.Where(x => _taskPopupOnce.IsFirst(x,isEvent:true)));
			HandleRefreshedTasks(listSignalods.Count==0 ? null : listSignalods,listPopup.Concat(listMarked).ToList(),listTasks,null,null);
		}

		///<summary>The refresh signals of tasks as they are to be acted on: one for a pop-up that an event showed already only refreshes.</summary>
		private List<Signalod> TakeTaskSignals(List<Signalod> listSignalodsTasks) {
			if(!TaskCalls.IsOn() || _apiEventStream==null) {
				return listSignalodsTasks;
			}
			return listSignalodsTasks.Select(x => {
				if(x.IType!=InvalidType.TaskPopup || x.FKeyType!=KeyType.Task || _taskPopupOnce.IsFirst(x.FKey,isEvent:false)) {
					return x;
				}
				return new Signalod { SignalNum=x.SignalNum,SigDateTime=x.SigDateTime,IType=InvalidType.Task,FKeyType=x.FKeyType,FKey=x.FKey };
			}).ToList();
		}
	}
}
