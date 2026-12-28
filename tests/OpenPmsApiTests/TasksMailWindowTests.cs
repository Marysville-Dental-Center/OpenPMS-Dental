// READS-TASKS, pieces B3 and B7 (docs/port-notes/READS-TASKS.md, 6.3 and 6.4): the Tasks area and the Email Inbox as they are drawn, read from a scratch database and over the stand-in API with the same rows:
// both show the same, and what is only there with the API: Show More, "not up to date", the row for more tasks and the line for earlier notes. The pictures are opt-in. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class TasksMailWindowTests {
		private const string VARIABLE_FOLDER="OPMS_TASKSMAIL_GALLERY";
		private const string MAILBOX="frontdesk@example.com";
		private const int MESSAGES=230;
		private const int NOTES=23;
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static B.Patient _patient=null!;
		private static readonly List<B.EmailMessage> _listEmailMessages=new List<B.EmailMessage>();
		private static readonly List<B.TaskList> _listTaskLists=new List<B.TaskList>();
		private static readonly List<B.Task> _listTasks=new List<B.Task>();
		private static readonly List<B.TaskNote> _listTaskNotes=new List<B.TaskNote>();
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private TasksKit _kit=null!;
		private ApiEventStream _stream=null!;
		private bool _isAway;
		///<summary>The Sent list has a message of each state.</summary>
		private bool _isSentServed;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsTasksMail").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyNoClinics,true);
			B.Prefs.UpdateBoolNoCache(B.PrefName.TasksNewTrackedByUser,true);
			_patient=new B.Patient { LName="Sampleton",FName="Alex",PatStatus=B.PatientStatus.Patient,Birthdate=new DateTime(1980,3,4) };
			_patient.PatNum=B.Crud.PatientCrud.Insert(_patient);
			B.Crud.EmailAddressCrud.Insert(new B.EmailAddress { EmailUsername=MAILBOX,SenderAddress=MAILBOX,SMTPserver="",EmailPassword="",Pop3ServerIncoming="" });
			for(int i=0;i<MESSAGES;i++) {
				B.EmailMessage emailMessage=new B.EmailMessage { PatNum=i%4==0 ? _patient.PatNum : 0,FromAddress="sample"+i%9+"@example.com",ToAddress=MAILBOX,RecipientAddress=MAILBOX,CcAddress="",BccAddress="",
					Subject=new[] { "Question about my appointment","A new crown","Insurance card" }[i%3]+" ("+i+")",BodyText="Hello",RawEmailIn="",MsgDateTime=DateTime.Today.AddDays(-1).AddMinutes(-150*i),
					SentOrReceived=i<3 ? B.EmailSentOrReceived.Received : B.EmailSentOrReceived.Read,MsgType=B.EmailMessageSource.Manual };
				emailMessage.EmailMessageNum=B.Crud.EmailMessageCrud.Insert(emailMessage);
				_listEmailMessages.Add(emailMessage);
			}
			foreach(string descript in new[] { "Front desk","Lab" }) {
				B.TaskList taskList=new B.TaskList { Descript=descript };
				taskList.TaskListNum=B.Crud.TaskListCrud.Insert(taskList);
				_listTaskLists.Add(taskList);
			}
			foreach((string descript,long patNum) in new[] { ("Ask the lab about the crown for Monday",0L),("Wants to come in the morning",_patient.PatNum),("Order gloves, size M",0L) }) {
				B.Task task=new B.Task { Descript=descript,DescriptOverride="",UserNum=TasksKit.UserNumMe,DateTimeEntry=new DateTime(2026,9,1,9,_listTasks.Count,0),DateTimeOriginal=new DateTime(2026,9,1,9,0,0),
					ObjectType=patNum==0 ? B.TaskObjectType.None : B.TaskObjectType.Patient,KeyNum=patNum };
				task.TaskNum=B.Crud.TaskCrud.Insert(task);
				_listTasks.Add(task);
			}
			for(int i=0;i<NOTES;i++) {
				B.TaskNote taskNote=new B.TaskNote { TaskNum=_listTasks[1].TaskNum,UserNum=TasksKit.UserNumMe,DateTimeNote=new DateTime(2026,9,1,10,i,0),Note="Called, try "+(i+1) };
				taskNote.TaskNoteNum=B.Crud.TaskNoteCrud.Insert(taskNote);
				B.DataCore.NonQ("UPDATE tasknote SET DateTimeNote="+B.POut.DateT(taskNote.DateTimeNote)+" WHERE TaskNoteNum="+B.POut.Long(taskNote.TaskNoteNum));
				_listTaskNotes.Add(taskNote);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				B.LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			_kit=new TasksKit();
			_kit.Server.FuncRaw=Answer;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
			_stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,x => { });
			_stream.History.NotePosition(new ApiEventPosition("s1",_api.Num,DateTimeOffset.UnixEpoch),out _);
			TaskViewScreen.FuncGetEvents=() => _stream;
			MailboxReads.FuncGetEvents=() => _stream;
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_skipReason!=null) {
				return;
			}
			TaskViewScreen.FuncGetEvents=ApiConnection.GetEvents;
			MailboxReads.FuncGetEvents=ApiConnection.GetEvents;
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_stream.Dispose();
			_kit.Dispose();
		}
		#endregion The practice

		#region The stand-in
		private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			if(_isAway) {
				return new FakeRawAnswer { Status=503,ContentType="application/problem+json",
					Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="No.",["status"]=503,["code"]="unavailable" }.ToJsonString()) };
			}
			if(recordedRequest.PathAndQuery.EndsWith("/emailmessages/Search",StringComparison.Ordinal)) {
				JsonObject body=JsonNode.Parse(recordedRequest.Body)!.AsObject();
				int limit=(int)body["Limit"]!;
				bool isSent=(string?)body["Box"]=="Sent";
				_api.DictAnswers["/emailmessages/Search"]=new JsonObject { ["EmailAddressNum"]=(long)body["EmailAddressNum"]!,["EmailAddressNums"]=new JsonArray((long)body["EmailAddressNum"]!),
					["Items"]=isSent && _isSentServed ? MakeSentRows() : new JsonArray(_listEmailMessages.Where(x => !isSent).Take(limit).Select(x => (JsonNode?)ToRow(x)).ToArray()),["HasMore"]=!isSent && _listEmailMessages.Count>limit,
					["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patient.PatNum) },["ServerDateTime"]=ToText(DateTime.Now) };
			}
			return _api.Answer(recordedRequest);
		}

		private static string ToText(DateTime dateTime) => new DateTimeOffset(dateTime).ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture);

		private static JsonObject ToRow(B.EmailMessage emailMessage) {
			return new JsonObject { ["EmailMessageNum"]=emailMessage.EmailMessageNum,["PatNum"]=emailMessage.PatNum==0 ? (long?)null : emailMessage.PatNum,["PatNumSubj"]=null,["FromAddress"]=emailMessage.FromAddress,
				["ToAddress"]=emailMessage.ToAddress,["RecipientAddress"]=emailMessage.RecipientAddress,["Subject"]=emailMessage.Subject,["BodyStart"]=emailMessage.BodyText,["MsgDateTime"]=ToText(emailMessage.MsgDateTime),
				["SentOrReceived"]=emailMessage.SentOrReceived.ToString(),["HideIn"]=new JsonArray(),["MsgType"]="Manual",["FailReason"]="",["ETag"]="\"m1\"",["Signature"]="None",["Attachments"]=new JsonArray(),
				["PatientName"]=emailMessage.PatNum==0 ? null : new JsonObject { ["PatNum"]=_patient.PatNum,["LName"]=_patient.LName,["FName"]=_patient.FName,["Preferred"]="",["MiddleI"]="" } };
		}

		private static JsonArray MakeSentRows() {
			return new JsonArray(new[] { ("Sent",""),("SendFailed","The address was refused."),("SendFailed","The mail server did not answer.") }.Select((x,i) => {
				JsonObject jsonObject=ToRow(_listEmailMessages[i]);
				(jsonObject["FromAddress"],jsonObject["ToAddress"],jsonObject["RecipientAddress"])=(MAILBOX,"pat.example@example.com","");
				(jsonObject["SentOrReceived"],jsonObject["FailReason"],jsonObject["IsSendInDoubt"])=(x.Item1,x.Item2,i==2);
				return (JsonNode?)jsonObject;
			}).ToArray());
		}

		///<summary>countNotes: the newest ones, as many as the answer has of a task. taskCount: how many tasks there are, also those that the answer has not.</summary>
		private void ServeTasks(int countNotes,int taskCount) {
			JsonObject[] arrayTasks=_listTasks.Select(x => {
				B.TaskNote[] arrayTaskNotes=_listTaskNotes.Where(y => y.TaskNum==x.TaskNum).ToArray();
				JsonObject jsonObject=FakeTasksApi.MakeTask(x,x.KeyNum==0 ? null : FakeTasksApi.MakeAboutPatient(_patient.PatNum,_patient.LName,_patient.FName),arrayTaskNotes.TakeLast(countNotes).ToArray());
				jsonObject["NoteCount"]=arrayTaskNotes.Length;
				return jsonObject;
			}).ToArray();
			JsonObject jsonObjectView=FakeTasksApi.MakeView(arrayTasks,_listTaskLists.Select(x => FakeTasksApi.MakeList(x)),taskListNums:new long[] { 0 });
			jsonObjectView["TaskCount"]=taskCount;
			jsonObjectView["Next"]=taskCount>arrayTasks.Length ? "/api/v1/tasks/View?Tab=Main&Offset="+arrayTasks.Length.ToString(CultureInfo.InvariantCulture) : null;
			_api.DictAnswers["/tasks/View"]=jsonObjectView;
		}
		#endregion The stand-in

		#region The windows
		private static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static void Pump(int ms) {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>Opens far off the screen, at this zoom.</summary>
		private static void InWindow(int percent,Action action) {
			int zoomOld=B.ComputerPrefs.LocalComputer.Zoom;
			try {
				B.ComputerPrefs.LocalComputer.Zoom=percent==100 ? 0 : percent;
				List<string> listMessages=WindowRig.Run(action);
				Assert.AreEqual("",string.Join(" | ",listMessages));
			}
			finally {
				B.ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}

		private void InInbox(bool isApi,int percent,Action<FormEmailInbox> action) {
			ApiRouting.FuncIsReadRoutedOverride=x => isApi && x==ApiArea.Email;
			InWindow(percent,() => {
				//It opens maximized, and a window that was made so gets its panels at once: made smaller before it is shown, it would get them twice.
				using FormEmailInbox formEmailInbox=new FormEmailInbox { StartPosition=FormStartPosition.Manual,Location=new Point(-9000,0),ShowInTaskbar=false,Opacity=0 };
				formEmailInbox.Show();
				formEmailInbox.WindowState=FormWindowState.Normal;
				formEmailInbox.Location=new Point(-9000,0);
				WaitUntil(() => GetGrid(formEmailInbox).ListGridRows.Count>0,"the inbox");
				Pump(200);
				action(formEmailInbox);
				formEmailInbox.Close();
			});
		}

		private static GridOD GetGrid(FormEmailInbox formEmailInbox) => WindowRig.Get<GridOD>(formEmailInbox,"gridInbox");

		///<summary>The Main tab.</summary>
		private void InTasks(bool isApi,int percent,Action<UserControlTasks,GridOD> action) {
			ApiRouting.FuncIsReadRoutedOverride=x => isApi && x==ApiArea.TasksCommlog;
			InWindow(percent,() => {
				float scale=percent/100f;
				using FormTasks formTasks=new FormTasks { StartPosition=FormStartPosition.Manual,Location=new Point(-9000,0),ShowInTaskbar=false };//the area in a window of its own
				formTasks.Show();
				formTasks.Size=new Size((int)(900*scale),(int)(680*scale));
				UserControlTasks userControlTasks=WindowRig.Get<UserControlTasks>(formTasks,"userControlTasks1");
				userControlTasks.TaskTab=UserControlTasksTab.Main;
				GridOD gridOD=WindowRig.Get<GridOD>(userControlTasks,"gridMain");
				WaitUntil(() => gridOD.ListGridRows.Count>=_listTaskLists.Count+_listTasks.Count,"the tasks");
				Pump(200);
				action(userControlTasks,gridOD);
				formTasks.Close();
			});
		}

		private static string GetRows(GridOD gridOD) => string.Join("\n",gridOD.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))));
		#endregion The windows

		[TestMethod]
		[Timeout(300000)]
		public void TheInbox_ShowsTheSameRowsBothWays() {
			string rowsDirect="";
			InInbox(isApi:false,100,x => {
				Assert.AreEqual(MESSAGES,GetGrid(x).ListGridRows.Count);
				rowsDirect=string.Join("\n",GetRows(GetGrid(x)).Split('\n').Take(MailboxQuestion.CountPage));
				Assert.AreEqual(0,x.Controls.Find("butShowMore",true).Length);
			});
			InInbox(isApi:true,100,x => Assert.AreEqual(rowsDirect,GetRows(GetGrid(x))));
		}

		[TestMethod]
		[Timeout(300000)]
		[DataRow(100)]
		[DataRow(150)]
		public void ShowMore_IsThereWhileTheBoxHasMore_AndCoversNothing(int percent) {
			InInbox(isApi:true,percent,formEmailInbox => {
				Assert.AreEqual(MailboxQuestion.CountPage,GetGrid(formEmailInbox).ListGridRows.Count);
				StringAssert.EndsWith(GetGrid(formEmailInbox).Title,"(the newest 200)");
				Control butShowMore=formEmailInbox.Controls.Find("butShowMore",true).Single();
				Assert.IsTrue(butShowMore.Visible);
				Assert.IsTrue(butShowMore.Parent!.ClientRectangle.Contains(butShowMore.Bounds),butShowMore.Bounds+" in "+butShowMore.Parent.ClientRectangle);
				foreach(Control control in butShowMore.Parent.Controls.Cast<Control>().Where(x => x!=butShowMore && x.Visible)) {
					Assert.IsFalse(control.Bounds.IntersectsWith(butShowMore.Bounds),control.Name+" "+control.Bounds+" and Show More "+butShowMore.Bounds);
				}
				Assert.AreEqual(WindowRig.Get<Control>(formEmailInbox,"butDelete").Font.Size,butShowMore.Font.Size,"as large as the button beside it");
				Assert.IsTrue(TextRenderer.MeasureText(butShowMore.Text,butShowMore.Font).Width<=butShowMore.Width,"The words fit.");
				((OpenPmsDental.UI.Button)butShowMore).PerformClick();
				WaitUntil(() => GetGrid(formEmailInbox).ListGridRows.Count==MESSAGES,"the others");
				Assert.IsFalse(butShowMore.Visible);
				Assert.AreEqual("Inbox",GetGrid(formEmailInbox).Title);
			});
		}

		[TestMethod]
		[Timeout(300000)]
		public void TheTasksArea_ShowsTheSameRowsBothWays() {
			ServeTasks(NOTES,_listTasks.Count);
			string rowsDirect="";
			InTasks(isApi:false,100,(x,gridOD) => rowsDirect=GetRows(gridOD));
			StringAssert.Contains(rowsDirect,"Sampleton, Alex - ");
			InTasks(isApi:true,100,(x,gridOD) => Assert.AreEqual(rowsDirect,GetRows(gridOD)));
		}

		///<summary>before: as the database is read. after: the answer of the API, with what is only there then.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void Gallery() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			foreach(int percent in new[] { 100,150 }) {
				InInbox(isApi:false,percent,x => Save(x.PanelClient,Path.Combine(folder,"before"),"inbox-"+percent));
				InInbox(isApi:true,percent,x => Save(x.PanelClient,Path.Combine(folder,"after"),"inbox-"+percent));
				InTasks(isApi:false,percent,(x,gridOD) => Save(x,Path.Combine(folder,"before"),"tasks-"+percent));
				ServeTasks(20,40);
				InTasks(isApi:true,percent,(x,gridOD) => {
					Save(x,Path.Combine(folder,"after"),"tasks-"+percent);
					_isAway=true;
					object tasksScreen=typeof(UserControlTasks).GetField("_tasksScreen",FLAGS)!.GetValue(x)!;
					ApiEvent apiEvent=new ApiEvent { EventNum=++_api.Num,Type="task.updated",Key=_listTasks[0].TaskNum,TaskListNums=new long[] { 0 } };
					_stream.History.Add(apiEvent,out _);
					((IApiEventFollower)tasksScreen.GetType().GetField("Refresh",FLAGS)!.GetValue(tasksScreen)!).Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
					WaitUntil(() => gridOD.Title!="Tasks","the title");
					Save(x,Path.Combine(folder,"after"),"tasks-not-up-to-date-"+percent);
					_isAway=false;
				});
			}
			Assert.AreEqual(10,Directory.GetFiles(folder,"*.png",SearchOption.AllDirectories).Length);
		}

		private static void Save(Control control,string folder,string name) {
			Directory.CreateDirectory(folder);
			control.Refresh();
			Application.DoEvents();
			using Bitmap bitmap=new Bitmap(control.Width,control.Height);
			control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,control.Size));
			bitmap.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
		}
	}
}
