// Tasks and commlogs: the alerts with their categories and subscriptions, the messages and lights between the rooms, and the checks of Database Maintenance that this area's service runs. The
// checks come last, because they put right what the other actions need wrong.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TasksArea;
using UnitTestsCore;
using static ApiTrialTests.Actions.TasksCommlogRows;
using static ApiTrialTests.Actions.TasksCommlogWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class TasksCommlogAlertsActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Alerts
			new TrialAction("An alert is raised",Start,x => x.SayKey("The alert","alertitem",AlertItems.Insert(new AlertItem { ClinicNum=Rows.CLINIC,Description="The backup is a week old",
				Type=AlertType.Generic,Severity=SeverityType.Medium,Actions=ActionType.MarkAsRead|ActionType.Delete|ActionType.ShowItemValue,ItemValue="Last backup: a week ago" }))),
			new TrialAction("An alert is deleted",ArrangeAlerts,x => AlertItems.Delete(new List<long> { x.Keys["alert"] })),
			new TrialAction("An alert is marked as read",ArrangeAlerts,x => MarkRead(new List<long> { x.Keys["alert"],x.Keys["second alert"] })),
			new TrialAction("The alerts of two records are over",ArrangeAlerts,x => AlertItems.DeleteFor(AlertType.CallbackRequested,new List<long> { x.Keys["patient"] })),
			new TrialAction("An old alert is acknowledged",Start,x => {//as the button of the Alerts window: one that has no Delete is marked as read
				if(AlertItems.GetOne(x.Keys["alertitem"]).Actions.HasFlag(ActionType.Delete)) {
					AlertItems.Delete(new List<long> { x.Keys["alertitem"] });
					return;
				}
				MarkRead(new List<long> { x.Keys["alertitem"] });
			}) { KindsOf="alertitem" },
			#endregion Alerts

			#region Alert categories and subscriptions
			new TrialAction("The alert categories are looked at",ArrangeCategory,x => InCategories(x,form => x.Say("Custom",Get<GridOD>(form,"gridCustom").ListGridRows.Count>0))) {
				User=TrialUser.Administrator,
			},
			new TrialAction("An internal alert category is copied",ArrangeCategory,x => InCategories(x,form => {
				Get<GridOD>(form,"gridInternal").SetSelected(0,true);
				Press(form,"butCopy_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A custom alert category is duplicated",ArrangeCategory,x => InCategories(x,form => {
				SelectCategory(form,x.Keys["category"]);
				Press(form,"butDuplicate_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("An alert category gets another name and other types",ArrangeCategory,x => EditCategory(x,form => {
				Type(form,"textDesc","Front desk, evening");
				List<AlertType> listAlertTypes=Get<List<AlertType>>(form,"_listAlertTypesShown");
				WpfControls.UI.ListBox listBox=Get<WpfControls.UI.ListBox>(form,"listBoxAlertTypes");
				listBox.SetSelected(listAlertTypes.IndexOf(AlertType.Generic),false);
				listBox.SetSelected(listAlertTypes.IndexOf(AlertType.RadiologyProcedures),true);
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("An alert category with subscriptions is deleted",x => {
				ArrangeCategory(x);
				//Not the user of the next actions: the program leaves the subscription (TASKS 11), and they start by deleting that user's.
				AlertSubs.Insert(new AlertSub(Security.CurUser.UserNum,Rows.CLINIC,x.Keys["category"]));
			},x => EditCategory(x,form => Press(form,"butDelete_Click"))) { User=TrialUser.Administrator },
			new TrialAction("A user subscribes to alerts",ArrangeUser,x => EditUser(x,form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listAlertSubMulti").SetSelected(IndexOfCategory(form,x.Keys["category"]));
				Get<OpenPmsDental.UI.ListBox>(form,"listAlertSubsClinicsMulti").SetSelected(1);//Headquarters
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A user ends the subscription to alerts",ArrangeSubscribedUser,x => EditUser(x,form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listAlertSubMulti").SetSelected(IndexOfCategory(form,x.Keys["category"]),false);
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("The alert subscriptions somebody else changed meanwhile are saved",ArrangeSubscribedUser,x => InWindow(x,(FormUserEdit)x.Kept["window"],form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listAlertSubMulti").SetSelected(IndexOfCategory(form,x.Keys["category"]),false);
				Press(form,"butSave_Click");
			})) {
				User=TrialUser.Administrator,
				Read=x => {
					FormUserEdit formUserEdit=new FormUserEdit(Userods.GetUser(x.Keys["user"]).Copy());
					formUserEdit.Show();
					x.Kept["window"]=formUserEdit;
				},
				Between=x => AlertSubs.Insert(new AlertSub(x.Keys["user"],0,x.Keys["second category"])),
			},
			#endregion Alert categories and subscriptions

			#region Messages and lights
			new TrialAction("A message is sent to a room",Start,x => InMessages(x,controlManage => {
				Get<System.Windows.Forms.TextBox>(controlManage,"textMessage").Text="The patient of ten o'clock is here";
				Get<OpenPmsDental.UI.ListBox>(controlManage,"listBoxTo").SelectedIndex=1;
				Get<OpenPmsDental.UI.ListBox>(controlManage,"listBoxFrom").SelectedIndex=2;
				Press(controlManage,"butSend_Click");
			})),
			new TrialAction("Two messages are acknowledged",x => {
				Start(x);
				x.Keys["message"]=AddMessage("The patient of ten o'clock is here",1);
				x.Keys["second message"]=AddMessage("The laboratory called",3);
			},x => InMessages(x,controlManage => {
				GridOD gridOD=Get<GridOD>(controlManage,"gridMessages");
				for(int i=0;i<gridOD.ListGridRows.Count;i++) {
					gridOD.SetSelected(i,((SigMessage)gridOD.ListGridRows[i].Tag).SigMessageNum==x.Keys["message"] || ((SigMessage)gridOD.ListGridRows[i].Tag).SigMessageNum==x.Keys["second message"]);
				}
				Press(controlManage,"butAck_Click");
			})),
			new TrialAction("A light is switched on",Start,x => {//as the light buttons of the main window
				SigElementDef sigElementDef=SigElementDefs.GetElementDef(4);
				SigMessage sigMessage=new SigMessage { SigElementDefNumUser=sigElementDef.SigElementDefNum,ToUser=sigElementDef.SigText };
				SigMessages.Insert(sigMessage);
				if(!TaskCalls.IsOn()) {
					Signalods.Insert(new Signalod { IType=InvalidType.SigMessages,FKeyType=KeyType.SigMessage,FKey=sigMessage.SigMessageNum });
				}
			}),
			new TrialAction("A light is switched off",x => {
				Start(x);
				DataCore.NonQ("UPDATE sigelementdef SET LightRow=7 WHERE SigElementDefNum=4");
				x.Keys["message"]=AddMessage("",4);
				DataCore.NonQ("UPDATE sigmessage SET MessageDateTime=NOW()-INTERVAL 10 MINUTE WHERE SigMessageNum="+POut.Long(x.Keys["message"]));
			},x => SigMessages.AckButton(7,DateTime.Now.AddMinutes(-1))),
			new TrialAction("An old message is acknowledged",Start,x => {
				SigMessage sigMessage=SigMessages.GetSigMessages(new List<long> { x.Keys["sigmessage"] }).First();
				if(sigMessage.AckDateTime.Year>1880) {
					x.Say("Acknowledged before",true);//the button passes over it
					return;
				}
				if(TaskCalls.IsOn()) {
					AlertSaves.Ack(new List<SigMessage> { sigMessage });
					return;
				}
				SigMessages.AckSigMessage(sigMessage);
				Signalods.SetInvalid(InvalidType.SigMessages,KeyType.SigMessage,sigMessage.SigMessageNum);
			}) { KindsOf="sigmessage",ChangesNothing="it was acknowledged before, and the button passes over it" },
			#endregion Messages and lights

			#region Database Maintenance
			Fix(nameof(DatabaseMaintenances.SignalInFuture),"INSERT INTO signalod (DateViewing,SigDateTime,FKey,FKeyType,IType) VALUES ('0001-01-01',NOW()+INTERVAL 3 DAY,0,'',0)"),
			Fix(nameof(DatabaseMaintenances.SigMessageInFuture),"UPDATE sigmessage SET MessageDateTime=NOW()+INTERVAL 3 DAY WHERE SigMessageNum={message}"),
			Fix(nameof(DatabaseMaintenances.TaskListsAbandonedRepeating),"UPDATE tasklist SET FromNum=6999999 WHERE TaskListNum={second}"),
			Fix(nameof(DatabaseMaintenances.TaskListsWithCircularParentChild),"UPDATE tasklist SET Parent={list} WHERE TaskListNum={upper}"),
			Fix(nameof(DatabaseMaintenances.TasksCompletedWithInvalidFinishDateTime),"UPDATE task SET TaskStatus=2,DateTimeFinished='0001-01-01' WHERE TaskNum={task}"),
			Fix(nameof(DatabaseMaintenances.TaskSubscriptionsInvalid),"INSERT INTO tasksubscription (UserNum,TaskListNum,TaskNum) VALUES ({other user},6999999,0)"),
			Fix(nameof(DatabaseMaintenances.TaskUnreadsWithoutTasksAttached),"INSERT INTO taskunread (TaskNum,UserNum) VALUES (6999999,{other user})"),
			new TrialAction("Database Maintenance removes blanks from the notes",x => {
				ArrangeTask(x);
				x.Keys["commlog"]=CommlogT.CreateCommlog(x.Keys["patient"],"Asked about"+new string('\t',40)+"the bill",DateTime.Today.AddDays(-1).AddHours(9),userNum:Security.CurUser.UserNum).CommlogNum;
			},x => {
				x.Say("The window's text",DatabaseMaintenances.NotesWithTooMuchWhiteSpace(true,DbmMode.Fix));
				DatabaseMaintenances.UpdateDateLastRun(nameof(DatabaseMaintenances.NotesWithTooMuchWhiteSpace));//as the window does
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("Database Maintenance removes invalid characters from the commlogs",x => {
				ArrangeTask(x);
				x.Keys["commlog"]=CommlogT.CreateCommlog(x.Keys["patient"],"Asked about \u0007the bill",DateTime.Today.AddDays(-1).AddHours(9),userNum:Security.CurUser.UserNum).CommlogNum;
			},x => {
				DbmInvalidCharResult dbmInvalidCharResult=DatabaseMaintenances.InvalidCharsGdiFix(new List<string> { "commlog.Note" }).Single();
				x.Say("Rows",dbmInvalidCharResult.CountRows);
				x.Say("Characters",dbmInvalidCharResult.CountChars);
				x.Say("Signed",dbmInvalidCharResult.CountRowsSigned);
				x.Say("Fixed",dbmInvalidCharResult.CountRowsFixed);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Database Maintenance
		};

		#region Rows
		///<summary>As the Alerts menu, which marks all alerts of one text at once.</summary>
		private static void MarkRead(List<long> listAlertItemNums) {
			if(TaskCalls.IsOn()) {
				AlertSaves.MarkRead(listAlertItemNums);
				return;
			}
			listAlertItemNums.ForEach(x => AlertReads.Insert(new AlertRead(x,Security.CurUser.UserNum)));
		}

		///<summary>Two alerts about one patient, and one about nothing.</summary>
		private static void ArrangeAlerts(TrialContext trialContext) {
			Start(trialContext);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
			trialContext.Keys["alert"]=AddAlert(trialContext.Keys["patient"],Rows.CLINIC);
			trialContext.Keys["second alert"]=AddAlert(trialContext.Keys["patient"],0);
			AlertReads.Insert(new AlertRead(trialContext.Keys["alert"],trialContext.Keys["other user"]));
		}

		private static long AddAlert(long patNum,long clinicNum) {
			return AlertItems.Insert(new AlertItem { ClinicNum=clinicNum,Description="A patient asks to be called back",Type=AlertType.CallbackRequested,Severity=SeverityType.Normal,
				Actions=ActionType.MarkAsRead|ActionType.Delete,FKey=patNum });
		}

		private static void ArrangeCategory(TrialContext trialContext) {
			Start(trialContext);
			trialContext.Keys["category"]=AlertCategoryT.CreateAlertCategory(new List<AlertType> { AlertType.Generic,AlertType.CallbackRequested },"Front desk",false,"FrontDesk").AlertCategoryNum;
			trialContext.Keys["second category"]=AlertCategoryT.CreateAlertCategory(new List<AlertType> { AlertType.EConnectorDown },"Back office",false,"BackOffice").AlertCategoryNum;
			AlertCategoryT.RefreshCache();
			Cache.Refresh(InvalidType.AlertCategoryLinks);
		}

		private static void ArrangeUser(TrialContext trialContext) {
			ArrangeCategory(trialContext);
			trialContext.Keys["user"]=trialContext.Keys["other user"];
			DataCore.NonQ("DELETE FROM alertsub WHERE UserNum="+POut.Long(trialContext.Keys["user"]));
		}

		private static void ArrangeSubscribedUser(TrialContext trialContext) {
			ArrangeUser(trialContext);
			AlertSubs.Insert(new AlertSub(trialContext.Keys["user"],0,trialContext.Keys["category"]));
		}

		private static long AddMessage(string text,long sigElementDefNumUser) {
			SigMessage sigMessage=new SigMessage { SigText=text,ToUser=SigElementDefs.GetElementDef(sigElementDefNumUser).SigText,SigElementDefNumUser=sigElementDefNumUser };
			SigMessages.Insert(sigMessage);
			return sigMessage.SigMessageNum;
		}
		#endregion Rows

		#region Clicks
		///<summary>The window, as Setup opens it.</summary>
		private static void InCategories(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormAlertCategorySetup)]=action;
			using FormAlertCategorySetup formAlertCategorySetup=new FormAlertCategorySetup();
			trialContext.Say("Closed with",formAlertCategorySetup.ShowDialog());
			if(!TaskCalls.IsOn()) {
				SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"Alert Categories");
			}
		}

		private static int SelectCategory(object window,long alertCategoryNum) {
			GridOD gridOD=Get<GridOD>(window,"gridCustom");
			int index=gridOD.ListGridRows.ToList().FindIndex(x => (long)x.Tag==alertCategoryNum);
			gridOD.SetSelected(index,true);
			return index;
		}

		private static void EditCategory(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FrmAlertCategoryEdit)]=action;
			InCategories(trialContext,form => {
				int index=SelectCategory(form,trialContext.Keys["category"]);
				Press(form,"gridCustom_CellDoubleClick",form,new ODGridClickEventArgs(0,index,MouseButtons.Left));
			});
		}

		private static void EditUser(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormUserEdit)]=action;
			using FormUserEdit formUserEdit=new FormUserEdit(Userods.GetUser(trialContext.Keys["user"]).Copy());
			trialContext.Say("Closed with",formUserEdit.ShowDialog());
		}

		private static int IndexOfCategory(object window,long alertCategoryNum) {
			return Get<List<AlertCategory>>(window,"_listAlertCategories").FindIndex(x => x.AlertCategoryNum==alertCategoryNum);
		}

		///<summary>The messages in the Manage module.</summary>
		private static void InMessages(TrialContext trialContext,Action<ControlManage> action) {
			using Form form=new Form { Width=1000,Height=700,ShowInTaskbar=false };
			ControlManage controlManage=new ControlManage { Dock=DockStyle.Fill };
			form.Controls.Add(controlManage);
			form.Show();
			Press(controlManage,"FillMessageDefs");
			Press(controlManage,"RefreshFullMessages");
			action(controlManage);
			Settle();
			trialContext.Say("Messages left",Get<GridOD>(controlManage,"gridMessages").ListGridRows.Count);
			form.Close();
		}

		///<summary>arrayCommands: what makes the wrong row; {task} is the key of that row.</summary>
		private static TrialAction Fix(string check,params string[] arrayCommands) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				ArrangeTask(x);
				x.Keys["message"]=AddMessage("The laboratory called",3);
				foreach(string command in arrayCommands) {
					DataCore.NonQ(x.Keys.Aggregate(command,(y,key) => y.Replace("{"+key.Key+"}",POut.Long(key.Value))));
				}
			},x => {
				try {
					x.Say("The window's text",typeof(DatabaseMaintenances).GetMethod(check)!.Invoke(null,new object[] { true,DbmMode.Fix }));
					DatabaseMaintenances.UpdateDateLastRun(check);//as the window does
				}
				catch(TargetInvocationException ex) when(ex.InnerException!=null) {
					ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}
		#endregion Clicks
	}
}
