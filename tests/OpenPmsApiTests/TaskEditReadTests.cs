// READS-TASKS, piece B4 (docs/port-notes/READS-TASKS.md, 6.3): Edit Task over the stand-in API: one question for a task by its number alone, what is typed stays when the task changes elsewhere, a task
// that is gone, no answer, and the readers and the older versions when they are asked for. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class TaskEditReadTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private const long TASK=31;
		private const string PATH="/tasks/31/Edit";
		private const string OPENED="GET "+PATH;
		private static readonly DateTime _day=new DateTime(2026,9,1);
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private ApiEventStream _stream=null!;
		private int _status=200;
		private bool _isEventNew;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=x => _status==200 ? _api.Answer(x) : new FakeRawAnswer { Status=_status,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="No.",["status"]=_status,["code"]=_status==404 ? "not_found" : "unavailable" }.ToJsonString()) };
			TasksKit.FillDefs(new B.Def { DefNum=1,Category=B.DefCat.TaskPriorities,ItemName="Normal",ItemValue="D" });
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TasksCommlog;
			_stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,x => { });
			_stream.History.NotePosition(new ApiEventPosition("s1",100,DateTimeOffset.UnixEpoch),out _);
			TaskViewScreen.FuncGetEvents=() => _stream;
		}

		[TestCleanup]
		public void TestCleanup() {
			TaskViewScreen.FuncGetEvents=ApiConnection.GetEvents;
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_stream.Dispose();
			_kit.Dispose();
		}

		#region The stand-in
		///<summary>A task about a patient in a list, with a note that names that patient's claim.</summary>
		private JsonObject Serve(string descript="Synthetic",params string[] arrayNotes) {
			B.Task task=new B.Task { TaskNum=TASK,TaskListNum=12,Descript=descript,DescriptOverride="",UserNum=TasksKit.UserNumMe,DateTimeEntry=_day.AddHours(9),DateTimeOriginal=_day.AddHours(9),
				ObjectType=B.TaskObjectType.Patient,KeyNum=5,PriorityDefNum=1 };
			JsonObject jsonObject=FakeTasksApi.MakeEdit(task,new B.TaskList { TaskListNum=12,Descript="Front desk" },5,
				arrayNotes.Select((x,i) => new B.TaskNote { TaskNoteNum=60+i,TaskNum=TASK,UserNum=TasksKit.UserNumMe,DateTimeNote=_day.AddHours(10+i),Note=x }).ToArray());
			jsonObject["About"]=FakeTasksApi.MakeAboutPatient(5,"Sampleton","Alex");
			jsonObject["References"]=new JsonArray(new JsonObject { ["Kind"]="Claim",["Num"]=88,["Text"]="claim #88",["Name"]="the claim of Sampleton, Alex, 9/1/2026" });
			_api.DictAnswers[PATH]=jsonObject;
			return jsonObject;
		}

		private void Happens(FormTaskEdit formTaskEdit,string type,long key=TASK) {
			ApiEvent apiEvent=new ApiEvent { EventNum=++_api.Num,Type=type,Key=key };
			_stream.History.Add(apiEvent,out _);
			_isEventNew=true;
			object taskEditScreen=typeof(FormTaskEdit).GetField("_taskEditScreen",FLAGS)!.GetValue(formTaskEdit)!;
			((IApiEventFollower)typeof(TaskEditScreen).GetField("_apiScreenRefresh",FLAGS)!.GetValue(taskEditScreen)!).Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
		}

		private List<string> TakeAsked() {
			lock(_api.ListAsked) {
				List<string> listAsked=_api.ListAsked.Select(x => x.request).ToList();
				_api.ListAsked.Clear();
				return listAsked;
			}
		}

		///<summary>Until nothing is asked for a while: after an event so long that the question it leads to is on its way, a second after the one before at the earliest.</summary>
		private async Task SettleAsync() {
			int milliseconds=_isEventNew ? 1300 : 200;
			_isEventNew=false;
			int count=-1;
			while(count!=CountAsked) {
				count=CountAsked;
				await Task.Delay(milliseconds);
			}
		}

		private int CountAsked {
			get {
				lock(_api.ListAsked) {
					return _api.ListAsked.Count;
				}
			}
		}
		#endregion The stand-in

		#region The window
		private void Run(Func<FormTaskEdit,Task> func) {
			ApiSendAsyncTests.RunInWindow(async form => {
				FormTaskEdit formTaskEdit=FormTaskEdit.CreateFor(TASK)!;
				formTaskEdit.ShowInTaskbar=false;
				formTaskEdit.Opacity=0;
				formTaskEdit.Show(form);
				await SettleAsync();
				try {
					await func(formTaskEdit);
				}
				finally {
					typeof(FormTaskEdit).GetField("_isAbort",FLAGS)!.SetValue(formTaskEdit,true);//nothing is saved by the end of a test
					formTaskEdit.Dispose();
				}
			});
		}

		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		private static string GetText(Form form,string name) => Get<Control>(form,name).Text;

		private static string GetNotes(FormTaskEdit formTaskEdit) => string.Join("|",Get<GridOD>(formTaskEdit,"gridMain").ListGridRows.Select(x => x.Cells[2].Text));

		private static void Call(Form form,string method,params object?[] arrayArguments) {
			form.GetType().GetMethod(method,FLAGS)!.Invoke(form,arrayArguments);
		}
		#endregion The window

		[TestMethod]
		public void Opening_IsOneQuestion_AndTheAnswerFillsTheWindow() {
			Serve("Call about claim #88","First","See claim #88");
			Run(formTaskEdit => {
				Assert.AreEqual(OPENED,string.Join(", ",TakeAsked()));
				Assert.AreEqual("31|Front desk|Example",GetText(formTaskEdit,"textTaskNum")+"|"+GetText(formTaskEdit,"textTaskList")+"|"+GetText(formTaskEdit,"textUser"));
				StringAssert.StartsWith(GetText(formTaskEdit,"textObjectDesc"),"Sampleton, Alex");
				StringAssert.Contains(GetText(formTaskEdit,"textDescript"),"the claim of Sampleton, Alex, 9/1/2026");
				StringAssert.StartsWith(GetNotes(formTaskEdit),"First|See the claim of Sampleton, Alex");
				Assert.AreEqual("Call about claim #88",formTaskEdit.TaskCur.Descript);
				Assert.IsTrue(Get<Control>(formTaskEdit,"butSave").Enabled);
				Assert.IsFalse(Get<Control>(formTaskEdit,"butRefresh").Visible);
				return Task.CompletedTask;
			});
		}

		[TestMethod]
		public void ChangedElsewhere_WhatIsTypedStays_AndRefreshNeedsNoQuestion() {
			Serve("Synthetic","First");
			Run(async formTaskEdit => {
				TakeAsked();
				Get<Control>(formTaskEdit,"textDescript").Text="Typed here";
				Serve("Synthetic","First","Second");
				Happens(formTaskEdit,"task.updated",32);
				await SettleAsync();
				Assert.AreEqual("",string.Join(", ",TakeAsked()));//another task's
				Happens(formTaskEdit,"task.updated");
				await SettleAsync();
				Assert.AreEqual(OPENED,string.Join(", ",TakeAsked()));
				Assert.AreEqual("First|Second",GetNotes(formTaskEdit));
				Assert.IsFalse(Get<Control>(formTaskEdit,"butRefresh").Visible);//a note is no change of the task
				Serve("Another text","First","Second");
				Happens(formTaskEdit,"task.updated");
				await SettleAsync();
				Assert.IsTrue(Get<Control>(formTaskEdit,"butRefresh").Visible);
				Assert.AreEqual("Typed here",GetText(formTaskEdit,"textDescript"));
				TakeAsked();
				Call(formTaskEdit,"butRefresh_Click",null,EventArgs.Empty);
				await SettleAsync();
				Assert.AreEqual("",string.Join(", ",TakeAsked()));
				Assert.AreEqual("Another text",GetText(formTaskEdit,"textDescript"));
				Assert.IsFalse(Get<Control>(formTaskEdit,"butRefresh").Visible);
				Assert.AreEqual(Enum.GetValues<B.TaskDateType>().Length,Get<System.Windows.Forms.ComboBox>(formTaskEdit,"comboDateType").Items.Count);//Refresh added them all again
			});
		}

		[TestMethod]
		public void DeletedElsewhere_TheWindowCanOnlyBeRead() {
			Serve("Synthetic","First");
			Run(async formTaskEdit => {
				_status=404;
				Happens(formTaskEdit,"task.deleted");
				bool IsDeletedShown() => (bool)typeof(FormTaskEdit).GetField("_isTaskDeleted",FLAGS)!.GetValue(formTaskEdit)!;
				for(int i=0;i<200 && !IsDeletedShown();i++) {//a second at least, and longer on a busy computer
					await Task.Delay(50);
				}
				Assert.IsTrue(IsDeletedShown());
				Assert.IsFalse(Get<Control>(formTaskEdit,"butSave").Enabled);
				Assert.AreEqual("Synthetic|First",GetText(formTaskEdit,"textDescript")+"|"+GetNotes(formTaskEdit));
			});
		}

		[TestMethod]
		public void NoAnswer_IsSaid_NothingCanBeSaved_AndRefreshAsksAgain() {
			Serve();
			_status=503;
			Run(async formTaskEdit => {
				await Task.Delay(400);
				Assert.IsTrue(Get<Control>(formTaskEdit,"butRefresh").Visible);
				Assert.IsFalse(Get<Control>(formTaskEdit,"butSave").Enabled);
				string text=GetText(formTaskEdit,"labelTaskChanged");
				Assert.AreEqual("The task could not be read",text);
				_status=200;
				Call(formTaskEdit,"butRefresh_Click",null,EventArgs.Empty);
				await Task.Delay(1500);
				await SettleAsync();
				Assert.AreEqual("Synthetic",GetText(formTaskEdit,"textDescript"));
				Assert.IsTrue(Get<Control>(formTaskEdit,"butSave").Enabled);
				Assert.AreNotEqual(text,GetText(formTaskEdit,"labelTaskChanged"));
			});
		}

		[TestMethod]
		public void ReadersAndOlderVersions_AreAskedForWhenTheirWindowOpens() {
			JsonObject jsonObject=Serve("Now");
			jsonObject["Readers"]=new JsonArray(new JsonObject { ["UserNum"]=TasksKit.UserNumMe,["IsUnread"]=true });
			JsonObject jsonObjectHist=jsonObject["Task"]!.DeepClone().AsObject();
			jsonObjectHist["TaskHistNum"]=70;
			jsonObjectHist["UserNumHist"]=TasksKit.UserNumMe;
			jsonObjectHist["DateTStamp"]="2026-09-01T11:00:00-07:00";
			jsonObjectHist["IsNoteChange"]=false;
			jsonObjectHist["Descript"]="Before";
			jsonObjectHist["TaskListNum"]=30;
			jsonObject["History"]=new JsonArray(jsonObjectHist);
			ApiSendAsyncTests.RunInWindow(async form => {
				using FormTaskSubscribers formTaskSubscribers=new FormTaskSubscribers { TaskForSubscribers=new B.Task { TaskNum=TASK },Opacity=0,ShowInTaskbar=false };
				formTaskSubscribers.Show(form);
				await SettleAsync();
				Assert.AreEqual(OPENED+"?Parts=Readers",string.Join(", ",TakeAsked()));
				Assert.AreEqual("Example Unread",string.Join("|",Get<GridOD>(formTaskSubscribers,"gridODSubscribers").ListGridRows.Select(x => x.Cells[0].Text+" "+x.Cells[1].Text)));
				using FormTaskHist formTaskHist=new FormTaskHist { TaskNum=TASK,Opacity=0,ShowInTaskbar=false };
				formTaskHist.Show(form);
				await SettleAsync();
				Assert.AreEqual(OPENED+"?Parts=History",string.Join(", ",TakeAsked()));
				string changes=Get<GridOD>(formTaskHist,"gridTaskHist").ListGridRows.Single().Cells[3].Text;
				StringAssert.Contains(changes,"Task list changed from task list #30 to Front desk.");
				StringAssert.Contains(changes,"Task description changed.");
			});
		}
	}
}
