// READS-APPT (docs/port-notes/READS-APPT.md, part 6): the Schedule window's calendar and Edit Day, read once from a scratch database and once from the stand-in of the API: the same lines; what each asks; a save that
// brings the calendar; a day without an answer; and the faults of these windows that were fixed with it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;
using Schedule=OpenPmsDentalBusiness.Schedule;

namespace OpenPmsApi.Tests {
	///<summary>getScheduleMonth and getScheduleDay over the test's own blocks, by the specification's filters and order.</summary>
	internal sealed class SchedulePractice:ScreenPractice {
		public const string PERIOD="/api/v1/schedules/Period";
		public const string DAY="/api/v1/schedules/Day";
		public List<Schedule> ListSchedules { get; set; }=new List<Schedule>();

		public SchedulePractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return path==PERIOD || path==DAY;
		}

		protected override JsonObject Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			return path==DAY ? MakeDay(dictQuery) : MakePeriod(dictQuery);
		}

		private static List<long> GetNums(Dictionary<string,string> dictQuery,string name) {
			return dictQuery.TryGetValue(name,out string? text) ? text.Split(',').Select(long.Parse).ToList() : new List<long>();
		}

		private static bool IsPerson(Schedule schedule,Dictionary<string,string> dictQuery) {
			return (schedule.SchedType==ScheduleType.Provider && GetNums(dictQuery,"ProvNums").Contains(schedule.ProvNum))
				|| (schedule.SchedType==ScheduleType.Employee && GetNums(dictQuery,"EmployeeNums").Contains(schedule.EmployeeNum));
		}

		private JsonObject MakePeriod(Dictionary<string,string> dictQuery) {
			DateTime dateFrom=DateTime.Parse(dictQuery["DateFrom"]);
			DateTime dateTo=DateTime.Parse(dictQuery["DateTo"]);
			long clinicNum=long.Parse(dictQuery.GetValueOrDefault("ClinicNum","0"));
			bool IsInClinic(Schedule schedule) {
				if(clinicNum==0 || !dictQuery.ContainsKey("InClinicOnly")) {
					return true;
				}
				return Operatories.GetWhere(x => schedule.Ops.Count>0 ? schedule.Ops.Contains(x.OperatoryNum) : schedule.ProvNum>0 && (x.ProvDentist==schedule.ProvNum || x.ProvHygienist==schedule.ProvNum))
					.Any(x => x.ClinicNum==clinicNum);
			}
			bool IsNote(Schedule schedule) => schedule.SchedType==ScheduleType.Practice && (schedule.ClinicNum==0 ? dictQuery.ContainsKey("WithPracticeNotes")
				: dictQuery.ContainsKey("WithClinicNotes") && (clinicNum==0 || clinicNum==schedule.ClinicNum));
			return new JsonObject { ["Items"]=ToArray(ListSchedules.Where(x => x.SchedDate>=dateFrom && x.SchedDate<=dateTo && (IsPerson(x,dictQuery) || IsNote(x)) && IsInClinic(x))
				.OrderBy(x => x.SchedDate).ThenBy(x => x.EmployeeNum==0 ? "" : Employees.GetEmp(x.EmployeeNum).FName).ThenBy(x => x.ProvNum==0 ? -1 : Providers.GetProv(x.ProvNum).ItemOrder)
				.ThenBy(x => x.StartTime).ThenBy(x => x.ClinicNum).ThenBy(x => x.Status)
				.Select(x => ToNode(new ScheduleMonthRow { SchedDate=DateOnly.FromDateTime(x.SchedDate),SchedType=x.SchedType.ToString(),Status=x.Status.ToString(),ProvNum=x.ProvNum==0 ? (long?)null : x.ProvNum,
					EmployeeNum=x.EmployeeNum==0 ? (long?)null : x.EmployeeNum,ClinicNum=x.ClinicNum==0 ? (long?)null : x.ClinicNum,StartTime=AppointmentCalls.ToTime(x.StartTime),StopTime=AppointmentCalls.ToTime(x.StopTime),
					Note=x.Note }))),["ServerDateTime"]="2026-12-28T09:00:00Z" };
		}

		private JsonObject MakeDay(Dictionary<string,string> dictQuery) {
			return MakeDay(DateTime.Parse(dictQuery["SchedDate"]),GetNums(dictQuery,"ProvNums"),GetNums(dictQuery,"EmployeeNums"),long.Parse(dictQuery["ClinicNum"]));
		}

		///<summary>What getScheduleDay and saveScheduleDay give of the day.</summary>
		public List<Schedule> GetDay(DateTime dateSched,List<long> listProvNums,List<long> listEmployeeNums,long clinicNum) {
			return ListSchedules.Where(x => x.SchedDate==dateSched && ((x.SchedType==ScheduleType.Provider && listProvNums.Contains(x.ProvNum)) || (x.SchedType==ScheduleType.Employee && listEmployeeNums.Contains(x.EmployeeNum))
				|| (x.SchedType==ScheduleType.Practice && (clinicNum==0 || x.ClinicNum==0 || x.ClinicNum==clinicNum)))).OrderBy(x => x.StartTime).ThenBy(x => x.ScheduleNum).ToList();
		}

		public JsonObject MakeDay(DateTime dateSched,List<long> listProvNums,List<long> listEmployeeNums,long clinicNum) {
			return new JsonObject { ["SchedDate"]=AppointmentCalls.ToDate(dateSched),["Items"]=ToArray(GetDay(dateSched,listProvNums,listEmployeeNums,clinicNum).Select(x => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Schedule>(),x);
				jsonObject["OperatoryNums"]=AppointmentCalls.ToArray(x.Ops);
				return jsonObject;
			})) };
		}
	}

	[TestClass]
	public class ScheduleWindowTests {
		private static readonly string _dbName=ScratchDb.NewName();
		///<summary>A Monday; today is not in its week.</summary>
		private static readonly DateTime _monday=DateTime.Today.AddDays(14-((int)DateTime.Today.DayOfWeek+6)%7);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNumDentist;
		private static long _provNumHygienist;
		private static long _employeeNumFirst;
		private static long _employeeNumSecond;
		private static long _clinicNumNorth;
		private static long _clinicNumSouth;
		private static long _opNumNorth;
		private static long _opNumSouth;
		private static readonly List<Schedule> _listSchedules=new List<Schedule>();

		#region The practice
		private static void Add(int day,ScheduleType scheduleType,string start,string stop,Action<Schedule> action,params long[] arrayOpNums) {
			Schedule schedule=new Schedule { SchedDate=_monday.AddDays(day),SchedType=scheduleType,StartTime=TimeSpan.Parse(start),StopTime=TimeSpan.Parse(stop),Status=SchedStatus.Open,Note="" };
			action(schedule);
			schedule.ScheduleNum=Crud.ScheduleCrud.Insert(schedule);
			foreach(long opNum in arrayOpNums) {
				Crud.ScheduleOpCrud.Insert(new ScheduleOp { ScheduleNum=schedule.ScheduleNum,OperatoryNum=opNum });
			}
			schedule=Crud.ScheduleCrud.SelectOne(schedule.ScheduleNum);
			schedule.Ops=arrayOpNums.ToList();
			_listSchedules.Add(schedule);
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsSchedule").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,false);
			_clinicNumNorth=Crud.ClinicCrud.Insert(new Clinic { Description="North",Abbr="North",ItemOrder=0 });
			_clinicNumSouth=Crud.ClinicCrud.Insert(new Clinic { Description="South",Abbr="South",ItemOrder=1 });
			Cache.Refresh(InvalidType.AllLocal);
			int itemOrder=Providers.GetDeepCopy().Select(x => x.ItemOrder).DefaultIfEmpty(0).Max()+1;
			_provNumDentist=Crud.ProviderCrud.Insert(new Provider { Abbr="DocS",LName="Sample",FName="Dana",ItemOrder=itemOrder });
			_provNumHygienist=Crud.ProviderCrud.Insert(new Provider { Abbr="HygS",LName="Sample",FName="Harper",IsSecondary=true,ItemOrder=itemOrder });//the same place
			_employeeNumFirst=Crud.EmployeeCrud.Insert(new Employee { FName="Robin",LName="Example" });
			_employeeNumSecond=Crud.EmployeeCrud.Insert(new Employee { FName="Robin",LName="Sampleton" });
			Crud.DefCrud.Insert(new Def { Category=DefCat.BlockoutTypes,ItemName="Sample blockout",ItemValue="",ItemOrder=0 });
			_opNumNorth=Crud.OperatoryCrud.Insert(new Operatory { OpName="North 1",Abbrev="N1",ClinicNum=_clinicNumNorth });
			_opNumSouth=Crud.OperatoryCrud.Insert(new Operatory { OpName="South 1",Abbrev="S1",ClinicNum=_clinicNumSouth,ProvHygienist=_provNumHygienist });
			Cache.Refresh(InvalidType.AllLocal);
			Add(0,ScheduleType.Provider,"8:00","12:00",x => x.ProvNum=_provNumDentist,_opNumNorth,_opNumSouth);
			Add(0,ScheduleType.Provider,"13:00","17:00",x => { x.ProvNum=_provNumDentist;x.Note="Late"; },_opNumNorth);
			Add(0,ScheduleType.Provider,"9:00","15:00",x => x.ProvNum=_provNumHygienist);//by its provider's operatory
			Add(0,ScheduleType.Employee,"8:00","12:00",x => x.EmployeeNum=_employeeNumFirst);
			Add(0,ScheduleType.Employee,"13:00","17:00",x => x.EmployeeNum=_employeeNumFirst);
			Add(0,ScheduleType.Employee,"9:00","14:00",x => x.EmployeeNum=_employeeNumSecond);
			Add(0,ScheduleType.Practice,"0:00","0:00",x => x.Note="Staff meeting");
			Add(0,ScheduleType.Practice,"0:00","0:00",x => { x.Note="Inspection";x.ClinicNum=_clinicNumSouth; });
			Add(0,ScheduleType.Blockout,"10:00","11:00",x => { },_opNumNorth);
			Add(1,ScheduleType.Practice,"0:00","0:00",x => { x.Note="Founders' Day";x.Status=SchedStatus.Holiday; });
			Add(2,ScheduleType.Provider,"0:00","0:00",x => { x.ProvNum=_provNumDentist;x.Note="Course"; });
			Add(3,ScheduleType.Practice,"0:00","0:00",x => { x.Note="Founders of South";x.Status=SchedStatus.Holiday;x.ClinicNum=_clinicNumSouth; });
			Add(5,ScheduleType.Employee,"8:00","10:00",x => x.EmployeeNum=_employeeNumSecond);//a Saturday
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		#region The rig
		///<summary>The program with one of the two ways to read.</summary>
		private sealed class Rig:IDisposable {
			public readonly AppointmentsApiKit? Kit;
			public readonly SchedulePractice Practice=null!;
			private readonly ApiEventStream? _apiEventStream;

			public Rig(bool isApi) {
				ScratchDb.Connect(_dbName);
				Clinics.SetClinicNumT(0);
				if(isApi) {
					Kit=new AppointmentsApiKit();
					Practice=new SchedulePractice(Kit.Server) { ListSchedules=_listSchedules.Select(CopyWithOps).ToList() };
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
				}
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
			}

			///<summary>Method, operation's path and filters of what was sent, and forgets them.</summary>
			public string TakeAsked() {
				string asked=string.Join("\n",Kit!.Server.GetRequests().Select(x => (x.Method=="GET" ? "" : x.Method+" ")+Uri.UnescapeDataString(x.PathAndQuery).Substring("/api/v1".Length)));
				Kit.Server.ClearRequests();
				return asked;
			}

			///<summary>saveScheduleDay for notes: with the day's version, and answered with the day as it is then.</summary>
			public void ServeSaveDay() {
				const string PATH="/schedules/Day";
				(DateTime dateSched,List<long> listProvNums,List<long> listEmployeeNums,long clinicNum) GetScope(FakeSetupListsApi.Call call) {
					List<long> GetNums(string name) => call.Body[name]!.AsArray().Select(x => (long)x!).ToList();
					return (DateTime.Parse((string)call.Body["SchedDate"]!),GetNums("ProvNums"),GetNums("EmployeeNums"),(long)call.Body["ClinicNum"]!);
				}
				Kit!.Api.Serve(ApiOperations.SaveScheduleDay,call => {
					(DateTime dateSched,List<long> listProvNums,List<long> listEmployeeNums,long clinicNum)=GetScope(call);
					List<JsonObject> listItems=call.Body["Items"]!.AsArray().Select(x => x!.AsObject()).ToList();
					foreach(Schedule schedule in Practice.GetDay(dateSched,listProvNums,listEmployeeNums,clinicNum).Where(x => !listItems.Exists(y => (long?)y["ScheduleNum"]==x.ScheduleNum))) {
						Practice.ListSchedules.Remove(schedule);
					}
					foreach(JsonObject jsonObject in listItems) {
						long scheduleNum=(long?)jsonObject["ScheduleNum"]??0;
						Schedule? schedule=Practice.ListSchedules.Find(x => x.ScheduleNum==scheduleNum);
						if(schedule==null) {
							Assert.AreEqual("Practice",(string?)jsonObject["SchedType"]);
							schedule=new Schedule { ScheduleNum=Kit.Api.NextKey()+100000,SchedDate=dateSched,SchedType=ScheduleType.Practice,Note="" };
							Practice.ListSchedules.Add(schedule);
						}
						schedule.Note=(string?)jsonObject["Note"]??schedule.Note;
						schedule.ClinicNum=(long?)jsonObject["ClinicNum"]??schedule.ClinicNum;
					}
					Practice.Change();
					return Practice.MakeDay(dateSched,listProvNums,listEmployeeNums,clinicNum);
				},call => {
					(DateTime dateSched,List<long> listProvNums,List<long> listEmployeeNums,long clinicNum)=GetScope(call);
					Kit.Api.Documents[PATH]=Practice.MakeDay(dateSched,listProvNums,listEmployeeNums,clinicNum);
					return PATH;
				});
			}

			public void Dispose() {
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				Kit?.Dispose();
			}
		}

		private static Schedule CopyWithOps(Schedule schedule) {
			Schedule scheduleCopy=schedule.Copy();
			scheduleCopy.Ops=new List<long>(schedule.Ops);
			return scheduleCopy;
		}

		private static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static void Pump(int ms=100) {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static List<string> GetRows(GridOD grid) {
			return grid.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))).ToList();
		}

		private static void SetDays(FormSchedule formSchedule,DateTime dateFrom,DateTime dateTo) {
			WindowRig.Get<Control>(formSchedule,"textDateFrom").Text=dateFrom.ToShortDateString();
			WindowRig.Get<Control>(formSchedule,"textDateTo").Text=dateTo.ToShortDateString();
		}

		private static void ChooseEverybody(FormSchedule formSchedule) {
			Choose(formSchedule,new[] { _provNumDentist,_provNumHygienist },new[] { _employeeNumFirst,_employeeNumSecond });
		}

		private static void Choose(FormSchedule formSchedule,long[] arrayProvNums,long[] arrayEmployeeNums) {
			OpenPmsDental.UI.ListBox listBoxProvs=WindowRig.Get<OpenPmsDental.UI.ListBox>(formSchedule,"listBoxProvs");
			OpenPmsDental.UI.ListBox listBoxEmps=WindowRig.Get<OpenPmsDental.UI.ListBox>(formSchedule,"listBoxEmps");
			listBoxProvs.ClearSelected();
			listBoxEmps.ClearSelected();
			for(int i=0;i<listBoxProvs.Items.Count;i++) {
				listBoxProvs.SetSelected(i,arrayProvNums.Contains(((Provider)listBoxProvs.Items.GetObjectAt(i)).ProvNum) && i>0);
			}
			for(int i=0;i<listBoxEmps.Items.Count;i++) {
				listBoxEmps.SetSelected(i,arrayEmployeeNums.Contains(((Employee)listBoxEmps.Items.GetObjectAt(i)).EmployeeNum) && i>0);
			}
		}

		private static void Check(Form form,string name,bool isChecked) {
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,name).Checked=isChecked;
		}

		///<summary>Schedule with everybody, for the week, without being shown.</summary>
		private static List<string> InSchedule(Action<FormSchedule,GridOD> action,Func<Form,bool>? funcActOn=null) {
			return WindowRig.Run(() => {
				using FormSchedule formSchedule=new FormSchedule();
				Assert.AreNotEqual(IntPtr.Zero,formSchedule.Handle);
				WindowRig.Call(formSchedule,"FormSchedule_Load");
				GridOD grid=WindowRig.Get<GridOD>(formSchedule,"gridMain");
				action(formSchedule,grid);
			},funcActOn??(x => false));
		}

		private static void FillWeek(FormSchedule formSchedule,GridOD grid,Action? action=null) {
			SetDays(formSchedule,_monday.AddDays(-1),_monday.AddDays(5));
			ChooseEverybody(formSchedule);
			action?.Invoke();
			WindowRig.Call(formSchedule,"butRefresh_Click");
			WaitUntil(() => grid.ListGridRows.Count==1 && GetRows(grid)[0].Contains(_monday.AddDays(4).ToString("MMM d, yyyy")),"the week");
			WaitForAnswer(formSchedule);
		}

		private static void WaitForAnswer(FormSchedule formSchedule) {
			ApiListWindow<ScheduleCalendar>? apiListWindow=WindowRig.Get<ApiListWindow<ScheduleCalendar>?>(formSchedule,"_apiList");
			WaitUntil(() => apiListWindow==null || apiListWindow.State==ScreenLoadState.Shown,"the calendar");
			Pump(50);
		}

		private static void ChooseView(FormSchedule formSchedule,string name) {
			WindowRig.Get<System.Windows.Forms.RadioButton>(formSchedule,name).Checked=true;
		}

		///<summary>The Edit Day window without being shown.</summary>
		private static List<string> InDay(long clinicNum,Action<FormScheduleDayEdit,GridOD> action,Func<Form,bool>? funcActOn=null) {
			return WindowRig.Run(() => {
				using FormScheduleDayEdit formScheduleDayEdit=new FormScheduleDayEdit(_monday,clinicNum,isFromSchedule:true);
				Assert.AreNotEqual(IntPtr.Zero,formScheduleDayEdit.Handle);
				WindowRig.Call(formScheduleDayEdit,"FormScheduleDay_Load");
				action(formScheduleDayEdit,WindowRig.Get<GridOD>(formScheduleDayEdit,"gridMain"));
			},funcActOn??(x => false));
		}

		private static void WaitForDay(FormScheduleDayEdit formScheduleDayEdit) {
			WaitUntil(() => WindowRig.Get<List<Schedule>?>(formScheduleDayEdit,"_listSchedules")!=null,"the day");
		}

		///<summary>Edit Schedule, opened by a window: writes the note and presses Save.</summary>
		private static bool WriteNote(Form form,string note) {
			if(!(form is FormScheduleEdit)) {
				return false;
			}
			form.BeginInvoke(new Action(() => {
				WindowRig.Get<Control>(form,"textNote").Text=note;
				WindowRig.Call(form,"butSave_Click");
			}));
			return true;
		}

		private static void DoubleClickRow(FormScheduleDayEdit formScheduleDayEdit,GridOD grid,string text) {
			int row=GetRows(grid).FindIndex(x => x.Contains(text));
			Assert.IsTrue(row>=0,text+"\n"+string.Join("\n",GetRows(grid)));
			WindowRig.CallWith(formScheduleDayEdit,"gridMain_CellDoubleClick",new ODGridClickEventArgs(0,row,MouseButtons.Left));
		}
		#endregion The rig

		#region The calendar
		///<summary>The same in both ways to read. Two employees with one first name, and two providers with one place in the list, have a line each.</summary>
		[TestMethod]
		public void Calendar_IsTheSame() {
			Dictionary<string,Action<FormSchedule>> dictChoices=new Dictionary<string,Action<FormSchedule>> {
				["everybody"]=x => Check(x,"checkClinicNotes",true),
				["the clinic South"]=x => { WindowRig.Get<ComboBoxClinicPicker>(x,"comboClinic").ClinicNumSelected=_clinicNumSouth;Check(x,"checkClinicNotes",true); },
				["in South only"]=x => { WindowRig.Get<ComboBoxClinicPicker>(x,"comboClinic").ClinicNumSelected=_clinicNumSouth;Check(x,"checkClinicNotes",false);Check(x,"checkShowClinicSchedules",true);
					Choose(x,new[] { _provNumDentist,_provNumHygienist },new[] { _employeeNumFirst }); },
				["one provider, no notes"]=x => { Check(x,"checkPracticeNotes",false);Check(x,"checkClinicNotes",false);Choose(x,new[] { _provNumDentist },new long[0]); },
			};
			foreach(KeyValuePair<string,Action<FormSchedule>> choice in dictChoices) {
				List<string>[] arrayRows=new List<string>[2];
				for(int i=0;i<2;i++) {
					using Rig rig=new Rig(isApi:i==1);
					InSchedule((formSchedule,grid) => {
						ChooseView(formSchedule,"radioButtonFullWeek");
						FillWeek(formSchedule,grid,() => choice.Value(formSchedule));
						arrayRows[i]=GetRows(grid);
					});
				}
				CollectionAssert.AreEqual(arrayRows[0],arrayRows[1],choice.Key+"\nDatabase:\n"+string.Join("\n",arrayRows[0])+"\nAPI:\n"+string.Join("\n",arrayRows[1]));
				if(choice.Key=="everybody") {
					string[] arrayDays=arrayRows[1][0].Split('|');
					Assert.AreEqual(_monday.ToString("MMM d, yyyy")+"\r\nNote (Headquarters): Staff meeting\r\nNote (South): Inspection\r\nDocS 8:00-12:00, 1:00-5:00 Late\r\nHygS 9:00-3:00"
						+"\r\nRobin 8:00-12:00, 1:00-5:00\r\nRobin 9:00-2:00",arrayDays[1]);
					StringAssert.EndsWith(arrayDays[2],"\r\nHoliday (Headquarters): Founders' Day");
					StringAssert.EndsWith(arrayDays[3],"\r\nDocS Note: Course");
					StringAssert.EndsWith(arrayDays[6],"\r\nRobin 8:00-10:00");
				}
			}
		}

		[TestMethod]
		public void Calendar_IsAskedOnce_AndNotForTheDaysOfTheWeek_NorForNobody() {
			using Rig rig=new Rig(isApi:true);
			InSchedule((formSchedule,grid) => {
				WaitUntil(() => grid.ListGridRows.Count>1,"the calendar");
				Assert.AreEqual(new Point(-1,-1),grid.SelectedCell,"No day is chosen before somebody chooses one.");
				Pump(200);
				string asked=rig.TakeAsked();
				StringAssert.StartsWith(asked,"/schedules/Period?DateFrom=");
				Assert.IsFalse(asked.Contains('\n'),asked);
				FillWeek(formSchedule,grid);
				Assert.AreEqual("/schedules/Period?DateFrom="+_monday.AddDays(-1).ToString("yyyy-MM-dd")+"&DateTo="+_monday.AddDays(5).ToString("yyyy-MM-dd")+"&ProvNums="+_provNumDentist+","+_provNumHygienist
					+"&EmployeeNums="+_employeeNumFirst+","+_employeeNumSecond+"&WithPracticeNotes=true",rig.TakeAsked().Replace("&WithClinicNotes=true",""));
				Assert.AreEqual(5,grid.Columns.Count);
				ChooseView(formSchedule,"radioButtonWeekEnd");
				Pump(200);
				Assert.AreEqual(2,grid.Columns.Count);
				StringAssert.EndsWith(GetRows(grid)[0],"\r\nRobin 8:00-10:00");
				Assert.AreEqual("",rig.TakeAsked());
				Check(formSchedule,"checkPracticeNotes",false);
				Check(formSchedule,"checkClinicNotes",false);
				Choose(formSchedule,new long[0],new long[0]);
				WindowRig.Call(formSchedule,"butRefresh_Click");
				Pump(200);
				Assert.IsFalse(GetRows(grid)[0].Contains("Robin"));
				Assert.AreEqual("",rig.TakeAsked());
			});
		}

		[TestMethod]
		public void Calendar_MoreDaysThanTheApiGives_AreRefusedBeforeTheQuestion() {
			Assert.IsFalse(ScheduleCalendarQuestion.IsTooLong(_monday,_monday.AddDays(1099)));
			Assert.IsTrue(ScheduleCalendarQuestion.IsTooLong(_monday,_monday.AddDays(1100)));
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InSchedule((formSchedule,grid) => {
				FillWeek(formSchedule,grid);
				rig.TakeAsked();
				List<string> listRows=GetRows(grid);
				SetDays(formSchedule,_monday,_monday.AddDays(1100));
				WindowRig.Call(formSchedule,"butRefresh_Click");
				Pump(200);
				Assert.AreEqual("",rig.TakeAsked());
				CollectionAssert.AreEqual(listRows,GetRows(grid));
			});
			StringAssert.Contains(listMessages.Single(),"1,100 days at most");
		}

		///<summary>One call: the answer of the save has the calendar. The week that was chosen stays chosen.</summary>
		[TestMethod]
		public void ClearWeek_BringsTheCalendar() {
			using Rig rig=new Rig(isApi:true);
			rig.Kit!.Api.Serve(ApiOperations.ClearSchedules,call => {
				rig.Practice.ListSchedules.RemoveAll(x => x.EmployeeNum==_employeeNumFirst);
				rig.Practice.Change();
				return new JsonObject();
			});
			List<string> listMessages=InSchedule((formSchedule,grid) => {
				FillWeek(formSchedule,grid,() => {
					Choose(formSchedule,new long[0],new[] { _employeeNumFirst });
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSchedule,"checkPracticeNotes").Checked=false;
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSchedule,"checkClinicNotes").Checked=false;
				});
				StringAssert.Contains(GetRows(grid)[0],"\r\nRobin 8:00");
				grid.SetSelected(new Point(2,0));
				rig.TakeAsked();
				WindowRig.Call(formSchedule,"butClearWeek_Click");
				WaitUntil(() => !GetRows(grid)[0].Contains("Robin"),"the week without hours");
				Pump(200);
				Assert.AreEqual("POST "+Uri.UnescapeDataString(ApiOperations.ClearSchedules.PathTemplate),rig.TakeAsked());
				Assert.AreEqual(new Point(2,0),grid.SelectedCell);
			},SayYes);
			StringAssert.Contains(listMessages.Single(),"2 entries on 1 day will be deleted.");//an employee alone: nothing was asked before PARITY-WEB
		}

		private static bool SayYes(Form form) {
			System.Windows.Forms.Button? button=form.Controls.OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text.Replace("&","")=="Yes");
			button?.BeginInvoke(new Action(button.PerformClick));
			return button!=null;
		}

		///<summary>PARITY-WEB: No to the question clears nothing.</summary>
		[TestMethod]
		public void ClearWeek_AnsweredWithNo_SendsNothing() {
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InSchedule((formSchedule,grid) => {
				FillWeek(formSchedule,grid);
				grid.SetSelected(new Point(2,0));
				rig.TakeAsked();
				WindowRig.Call(formSchedule,"butClearWeek_Click");
				Pump(200);
				Assert.AreEqual("",rig.TakeAsked());
			});
			StringAssert.Contains(listMessages.Single(),"Clear schedules?");
		}

		///<summary>PARITY-WEB: one question with the numbers, and none of the server's about what it has said. Somebody with nothing in what is copied is named.</summary>
		[TestMethod]
		public void Paste_SaysHowManyEntriesComeAndGo_BeforeItIsSent() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.ListSchedules.Add(new Schedule { ScheduleNum=999001,SchedDate=_monday.AddDays(4),SchedType=ScheduleType.Provider,ProvNum=_provNumHygienist,StartTime=TimeSpan.FromHours(8),StopTime=TimeSpan.FromHours(9),
				Note="",Ops=new List<long>() });
			rig.Kit!.Api.Serve(ApiOperations.CopySchedules,call => {
				foreach(string code in new[] { ScheduleSaves.AnswerReplace,ScheduleSaves.AnswerReplaceMissing }) {
					if(call.Body["Answers"]?[code]==null) {
						throw ProceduresApiKit.Question(code,"The server's own question");
					}
				}
				return new JsonObject { ["CountHolidays"]=0 };
			});
			List<string> listMessages=InSchedule((formSchedule,grid) => {
				FillWeek(formSchedule,grid,() => Choose(formSchedule,new[] { _provNumDentist,_provNumHygienist },new long[0]));
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSchedule,"checkReplace").Checked=true;
				grid.SetSelected(new Point(2,0));//Wednesday in the work week: the dentist's course
				WindowRig.Call(formSchedule,"butCopyDay_Click");
				grid.SetSelected(new Point(4,0));
				rig.TakeAsked();
				WindowRig.Call(formSchedule,"butPaste_Click");
				StringAssert.Contains(rig.TakeAsked(),"POST "+Uri.UnescapeDataString(ApiOperations.CopySchedules.PathTemplate));
			},SayYes);
			string message=listMessages.Single();
			StringAssert.Contains(message,"1 entry on 1 day will be added.");
			StringAssert.Contains(message,"1 entry already there will be deleted first.");
			StringAssert.Contains(message,"but their entries will be deleted: HygS (1).");
		}

		///<summary>Both also when today is not in the week: only then did the day stay chosen before. What was copied is still there when the window gets another size.</summary>
		[TestMethod]
		public void Calendar_TheDayStaysChosen_AndWhatWasCopied() {
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				InSchedule((formSchedule,grid) => {
					if(!isApi) {
						Assert.AreEqual(new Point(-1,-1),grid.SelectedCell,"No day is chosen before somebody chooses one.");
					}
					FillWeek(formSchedule,grid);
					grid.SetSelected(new Point(3,0));
					WindowRig.Call(formSchedule,"butRefresh_Click");
					WaitForAnswer(formSchedule);
					Assert.AreEqual(new Point(3,0),grid.SelectedCell,"API: "+isApi);
					WindowRig.Call(formSchedule,"butCopyDay_Click");
					Control textClipboard=WindowRig.Get<Control>(formSchedule,"textClipboard");
					Assert.AreEqual(_monday.AddDays(3).ToShortDateString(),textClipboard.Text);
					formSchedule.Width+=40;
					WindowRig.Call(formSchedule,"FormSchedule_ResizeEnd");
					Assert.AreEqual(_monday.AddDays(3).ToShortDateString(),textClipboard.Text,"API: "+isApi);
					Assert.AreEqual(new Point(3,0),grid.SelectedCell,"API: "+isApi);
				});
			}
		}

		///<summary>With nobody chosen there is nothing to wait for: the calendar without anybody can be printed.</summary>
		[TestMethod]
		public void Calendar_WhileItLoads_IsNotPrinted_AndWithNobodyChosenItIsThere() {
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InSchedule((formSchedule,grid) => {
				FillWeek(formSchedule,grid);
				ApiListWindow<ScheduleCalendar> apiListWindow=WindowRig.Get<ApiListWindow<ScheduleCalendar>>(formSchedule,"_apiList");
				Assert.IsFalse(apiListWindow.SayIfLoading());
				using(ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim()) {
					rig.Practice.HoldReads=manualResetEventSlim;
					WindowRig.Call(formSchedule,"butRefresh_Click");
					Assert.AreNotEqual(ScreenLoadState.Shown,apiListWindow.State);
					WindowRig.Call(formSchedule,"butPrint_Click");
					rig.Practice.HoldReads=null;
					manualResetEventSlim.Set();
					WaitForAnswer(formSchedule);
				}
				Check(formSchedule,"checkPracticeNotes",false);
				Check(formSchedule,"checkClinicNotes",false);
				Choose(formSchedule,new long[0],new long[0]);
				WindowRig.Call(formSchedule,"butRefresh_Click");
				Pump(200);
				Assert.IsFalse(apiListWindow.SayIfLoading());
			});
			StringAssert.Contains(listMessages.Single(),"The list is still loading.");
		}

		[TestMethod]
		public void Calendar_WithoutAnAnswer_SaysSo_AndComesByItself() {
			using Rig rig=new Rig(isApi:true);
			InSchedule((formSchedule,grid) => {
				FillWeek(formSchedule,grid);
				grid.SetSelected(new Point(0,0));
				rig.Practice.IsDown=true;
				WindowRig.Call(formSchedule,"butRefresh_Click");
				ScreenNoticePanel screenNoticePanel=grid.Parent!.Controls.OfType<ScreenNoticePanel>().Single();
				WaitUntil(() => screenNoticePanel.Kind==ScreenLoadNoticeKind.Failed,"the reason");
				Assert.AreEqual(0,grid.ListGridRows.Count);
				Assert.AreEqual(-1,grid.SelectedCell.X,"No button works with a day that isn't there.");
				rig.Practice.IsDown=false;
				WaitUntil(() => grid.ListGridRows.Count==1,"the calendar by itself");
			});
		}
		#endregion The calendar

		#region Edit Day
		[TestMethod]
		public void EditDay_IsTheSame() {
			foreach(long clinicNum in new[] { 0,_clinicNumNorth,_clinicNumSouth }) {
				List<string>[] arrayRows=new List<string>[2];
				for(int i=0;i<2;i++) {
					using Rig rig=new Rig(isApi:i==1);
					InDay(clinicNum,(formScheduleDayEdit,grid) => {
						WaitForDay(formScheduleDayEdit);
						arrayRows[i]=GetRows(grid);
						if(i==1) {
							string asked=rig.TakeAsked();
							StringAssert.StartsWith(asked,"/schedules/Day?SchedDate="+_monday.ToString("yyyy-MM-dd")+"&ClinicNum="+clinicNum);
							Assert.IsFalse(asked.Contains('\n'),asked);
						}
					});
				}
				CollectionAssert.AreEqual(arrayRows[0],arrayRows[1],"Database:\n"+string.Join("\n",arrayRows[0])+"\nAPI:\n"+string.Join("\n",arrayRows[1]));
				Assert.AreEqual(clinicNum==0 ? 8 : clinicNum==_clinicNumNorth ? 4 : 5,arrayRows[1].Count,string.Join("\n",arrayRows[1]));
			}
		}

		///<summary>Until the day is there the window is covered, nothing can be added, and Save has nothing to save.</summary>
		[TestMethod]
		public void EditDay_WithoutAnAnswer_SaysSo_SavesNothing_AndComesByItself() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.IsDown=true;
			List<string> listMessages=InDay(0,(formScheduleDayEdit,grid) => {
				ScreenNoticePanel screenNoticePanel=WindowRig.Get<ScreenNoticePanel>(formScheduleDayEdit,"_screenNoticePanel");
				Assert.AreEqual(ScreenLoadNoticeKind.Loading,screenNoticePanel.Kind);
				WaitUntil(() => screenNoticePanel.Kind==ScreenLoadNoticeKind.Failed,"the reason");
				foreach(string button in new[] { "butNote","butHoliday","butProvNote","butAddTime","butDelete" }) {
					WindowRig.Call(formScheduleDayEdit,button+"_Click");
				}
				rig.TakeAsked();
				rig.Practice.IsDown=false;
				WaitForDay(formScheduleDayEdit);
				Pump(200);
				Assert.AreEqual(ScreenLoadNoticeKind.None,screenNoticePanel.Kind);
				Assert.AreEqual(8,grid.ListGridRows.Count);
				WindowRig.Call(formScheduleDayEdit,"butSave_Click");
				Assert.IsFalse(rig.TakeAsked().Contains("POST"));
				Assert.IsFalse(formScheduleDayEdit.IsAnySaved);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
		}

		///<summary>A note is written and the next day opened with it, and the window is closed there: the calendar has the note, in one call.</summary>
		[TestMethod]
		public void EditDay_SavedWithForward_AndClosed_IsInTheCalendar() {
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				if(isApi) {
					rig.ServeSaveDay();
				}
				Exception? exInDay=null;
				InSchedule((formSchedule,grid) => {
					FillWeek(formSchedule,grid);
					if(isApi) {
						rig.TakeAsked();
					}
					try {
						WindowRig.CallWith(formSchedule,"gridMain_CellDoubleClick",new ODGridClickEventArgs(0,0,MouseButtons.Left));
						Assert.IsNull(exInDay,exInDay?.ToString());
						WaitUntil(() => GetRows(grid)[0].Contains("Parking closed"),"the note, API: "+isApi);
						if(isApi) {
							Pump(200);
							string[] arrayAsked=rig.TakeAsked().Split('\n');
							Assert.AreEqual(3,arrayAsked.Length,string.Join("\n",arrayAsked));
							StringAssert.StartsWith(arrayAsked[0],"/schedules/Day?SchedDate="+_monday.ToString("yyyy-MM-dd"));
							Assert.AreEqual("POST /schedules/SaveDay",arrayAsked[1]);
							StringAssert.StartsWith(arrayAsked[2],"/schedules/Day?SchedDate="+_monday.AddDays(1).ToString("yyyy-MM-dd"));
						}
					}
					finally {
						foreach(Schedule schedule in Schedules.GetAllForDateAndType(_monday,ScheduleType.Practice).Where(x => x.Note=="Parking closed")) {
							Crud.ScheduleCrud.Delete(schedule.ScheduleNum);
						}
					}
				},form => {
					if(form is FormScheduleDayEdit formScheduleDayEdit) {
						form.BeginInvoke(new Action(() => {
							try {
								WaitForDay(formScheduleDayEdit);
								WindowRig.Call(formScheduleDayEdit,"butNote_Click");
								WindowRig.Call(formScheduleDayEdit,"butForward_Click");
								WaitForDay(formScheduleDayEdit);
							}
							catch(Exception ex) {
								exInDay=ex;
							}
							form.Close();
						}));
						return true;
					}
					return WriteNote(form,"Parking closed");
				});
			}
		}

		///<summary>A blockout whose type a colleague just added, before the lists of this computer have it: a move onto it stopped with an error, and so did a right click.</summary>
		[TestMethod]
		public void ABlockoutOfAnUnknownType_HasNoFlags() {
			ScratchDb.Connect(_dbName);
			Assert.IsTrue(Schedules.CanScheduleInBlockout(987654,new List<Def>()));
			Schedule schedule=new Schedule { SchedDate=_monday,SchedType=ScheduleType.Blockout,BlockoutType=987654,StartTime=TimeSpan.FromHours(9),StopTime=TimeSpan.FromHours(10) };
			Assert.AreEqual(0,Appointments.GetBlockoutsOverlappingNoSchedule(new Appointment { AptDateTime=_monday.AddHours(9),Pattern="XXXXXX" },new List<Schedule> { schedule }).Count);
		}

		///<summary>A schedule can outlive its employee or provider: Edit Day stopped with an error, and the program with it.</summary>
		[TestMethod]
		public void EditDay_SchedulesOfWhoIsGone_StandAtTheEnd() {
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InDay(0,(formScheduleDayEdit,grid) => {
				WaitForDay(formScheduleDayEdit);
				List<Schedule> listSchedules=WindowRig.Get<List<Schedule>>(formScheduleDayEdit,"_listSchedules");
				foreach(long numGone in new[] { 987655L,987654L }) {//two of each, so that they are compared with each other too
					listSchedules.Insert(0,new Schedule { ScheduleNum=numGone,SchedDate=_monday,SchedType=ScheduleType.Employee,EmployeeNum=numGone,StartTime=TimeSpan.FromHours(9),StopTime=TimeSpan.FromHours(10),Note="Gone" });
					listSchedules.Insert(0,new Schedule { ScheduleNum=numGone+10,SchedDate=_monday,SchedType=ScheduleType.Provider,ProvNum=numGone,StartTime=TimeSpan.FromHours(9),StopTime=TimeSpan.FromHours(10),Note="Gone" });
				}
				int count=grid.ListGridRows.Count;
				WindowRig.Call(formScheduleDayEdit,"FillGrid");
				Assert.AreEqual(count+4,grid.ListGridRows.Count);
				List<string> listRows=GetRows(grid);
				Assert.AreEqual(2,listRows.Count(x => x.Contains("(unknown employee)")),string.Join("\n",listRows));
				List<Schedule> listEmployees=listSchedules.FindAll(x => x.SchedType==ScheduleType.Employee);
				CollectionAssert.AreEqual(new[] { 987654L,987655L },listEmployees.TakeLast(2).Select(x => x.EmployeeNum).ToArray());
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
		}

		///<summary>The version the window was given goes with the save, and what the save answers is in the window: no call between two changes.</summary>
		[TestMethod]
		public void EditDay_ABlockChanged_IsOneCall_AndTheAnswerIsShown() {
			using Rig rig=new Rig(isApi:true);
			rig.ServeSaveDay();
			string note="Staff meeting at noon";
			List<string> listMessages=InDay(0,(formScheduleDayEdit,grid) => {
				WaitForDay(formScheduleDayEdit);
				rig.TakeAsked();
				DoubleClickRow(formScheduleDayEdit,grid,"Staff meeting");
				Assert.AreEqual("POST /schedules/SaveDay",rig.TakeAsked());
				StringAssert.Contains(string.Join("\n",GetRows(grid)),"Note (Headquarters): Staff meeting at noon");
				note="Staff meeting at two";
				DoubleClickRow(formScheduleDayEdit,grid,"Staff meeting");
				Assert.AreEqual("POST /schedules/SaveDay",rig.TakeAsked());
				Assert.AreEqual("Staff meeting at two",rig.Practice.ListSchedules.Single(x => x.Note.StartsWith("Staff")).Note);
				Assert.IsTrue(formScheduleDayEdit.IsAnySaved);
			},form => WriteNote(form,note));
			Assert.AreEqual(2,listMessages.Count,string.Join("\n",listMessages));//Edit Schedule, twice
		}

		///<summary>Someone else's change of the same day: the save is refused with the reason, and the window keeps what it shows.</summary>
		[TestMethod]
		public void EditDay_ChangedElsewhere_IsNotSaved() {
			using Rig rig=new Rig(isApi:true);
			rig.ServeSaveDay();
			List<string> listMessages=InDay(0,(formScheduleDayEdit,grid) => {
				WaitForDay(formScheduleDayEdit);
				rig.Practice.ListSchedules.Single(x => x.Note=="Inspection").Note="Inspection at ten";
				DoubleClickRow(formScheduleDayEdit,grid,"Staff meeting");
				Assert.AreEqual("Staff meeting",rig.Practice.ListSchedules.Single(x => x.Note.StartsWith("Staff")).Note);
				StringAssert.Contains(string.Join("\n",WindowRig.Get<List<Schedule>>(formScheduleDayEdit,"_listSchedules").Select(x => x.Note)),"Staff meeting at noon");
				StringAssert.Contains(string.Join("\n",GetRows(grid)),"Staff meeting at noon","The list went on showing it as it was, while the next Save sends what was typed.");
				Assert.IsFalse(formScheduleDayEdit.IsAnySaved);
			},form => WriteNote(form,"Staff meeting at noon"));
			Assert.AreEqual(2,listMessages.Count,string.Join("\n",listMessages));
		}

		///<summary>Another clinic is chosen and the day of the one before can't be saved: it stays in the window, so its clinic is in the box, the title and what is added next. All of them said the new one.</summary>
		[TestMethod]
		public void EditDay_NotSavedWhenAnotherClinicIsChosen_StaysWithItsClinic() {
			using Rig rig=new Rig(isApi:true);
			rig.ServeSaveDay();
			List<string> listMessages=InDay(_clinicNumNorth,(formScheduleDayEdit,grid) => {
				WaitForDay(formScheduleDayEdit);
				string title=formScheduleDayEdit.Text;
				StringAssert.Contains(title,"North");
				rig.Practice.ListSchedules.Single(x => x.Note=="Staff meeting").Note="Staff meeting at two";
				WindowRig.Get<List<Schedule>>(formScheduleDayEdit,"_listSchedules").Single(x => x.Note=="Staff meeting").Note="Staff meeting at noon";
				ComboBoxClinicPicker comboClinic=WindowRig.Get<ComboBoxClinicPicker>(formScheduleDayEdit,"comboClinic");
				comboClinic.ClinicNumSelected=_clinicNumSouth;
				WindowRig.Call(formScheduleDayEdit,"ComboClinic_SelectionChangeCommitted");
				Assert.AreEqual("Staff meeting at two",rig.Practice.ListSchedules.Single(x => x.Note.StartsWith("Staff")).Note);
				Assert.AreEqual(_clinicNumNorth,comboClinic.ClinicNumSelected);
				Assert.AreEqual(title,formScheduleDayEdit.Text);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
		}
		#endregion Edit Day

		#region Edit Schedule
		private static List<string> InEdit(Schedule schedule,long clinicNum,List<Schedule> listSchedules,Action<FormScheduleEdit> action) {
			return WindowRig.Run(() => {
				using FormScheduleEdit formScheduleEdit=new FormScheduleEdit { ScheduleCur=schedule,ClinicNum=clinicNum,ListSchedules=listSchedules,ListProvNums=new List<long>() };
				Assert.AreNotEqual(IntPtr.Zero,formScheduleEdit.Handle);
				WindowRig.Call(formScheduleEdit,"FormScheduleEdit_Load");
				action(formScheduleEdit);
			});
		}

		///<summary>Not the clinic chosen in the main window: with only its text corrected, the note went to that one.</summary>
		[TestMethod]
		public void EditSchedule_ANote_KeepsItsClinic() {
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				Schedule schedule=CopyWithOps(_listSchedules.Single(x => x.Note=="Inspection"));
				List<string> listMessages=InEdit(schedule,0,new List<Schedule>(),formScheduleEdit => {
					Assert.AreEqual(_clinicNumSouth,WindowRig.Get<ComboBoxClinicPicker>(formScheduleEdit,"comboClinic").ClinicNumSelected);
					WindowRig.Get<Control>(formScheduleEdit,"textNote").Text="Inspection at ten";
					WindowRig.Call(formScheduleEdit,"butSave_Click");
				});
				Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
				Assert.AreEqual("Inspection at ten",schedule.Note);
				Assert.AreEqual(_clinicNumSouth,schedule.ClinicNum);
			}
		}

		///<summary>No to the overlap, and then Cancel: the day in Edit Day keeps the schedule as it was; its OK saves the whole day.</summary>
		[TestMethod]
		public void EditSchedule_NoToTheOverlap_ChangesNothingInTheDay() {
			using Rig rig=new Rig(false);
			Schedule schedule=CopyWithOps(_listSchedules.First(x => x.SchedType==ScheduleType.Provider && x.Ops.Count>0 && x.StartTime!=TimeSpan.Zero));
			(TimeSpan start,TimeSpan stop,string ops)=(schedule.StartTime,schedule.StopTime,string.Join(",",schedule.Ops));
			List<string> listMessages=WindowRig.Run(() => {
				using FormScheduleEdit formScheduleEdit=new FormScheduleEdit { ScheduleCur=schedule,ListSchedules=new List<Schedule>(),ListProvNums=new List<long> { _provNumDentist,_provNumHygienist } };
				Assert.AreNotEqual(IntPtr.Zero,formScheduleEdit.Handle);
				WindowRig.Call(formScheduleEdit,"FormScheduleEdit_Load");
				WindowRig.Get<Control>(formScheduleEdit,"comboStart").Text="5:00 AM";
				WindowRig.Get<Control>(formScheduleEdit,"comboStop").Text="11:00 PM";
				WindowRig.Call(formScheduleEdit,"butSave_Click");
				Assert.AreNotEqual(DialogResult.OK,formScheduleEdit.DialogResult);
			},x => {
				if(!string.Join(" ",x.Controls.Cast<Control>().Select(y => y.Text)).Contains("Overlapping provider schedules")) {
					return false;
				}
				x.GetType().GetMethod("Answer",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)!.Invoke(x,new object[] { DialogResult.No });
				return true;
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
			Assert.AreEqual((start,stop,ops),(schedule.StartTime,schedule.StopTime,string.Join(",",schedule.Ops)));
		}

		///<summary>The day in the window is North's; the holiday goes to South, which has one. Only another clinic than the day's is asked for.</summary>
		[TestMethod]
		public void EditSchedule_ASecondHoliday_IsRefused_InAnotherClinicToo() {
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				Schedule schedule=new Schedule { SchedDate=_monday.AddDays(3),SchedType=ScheduleType.Practice,Status=SchedStatus.Holiday,ClinicNum=_clinicNumNorth,Note="" };
				List<string> listMessages=InEdit(schedule,_clinicNumNorth,new List<Schedule>(),formScheduleEdit => {
					WindowRig.Get<ComboBoxClinicPicker>(formScheduleEdit,"comboClinic").ClinicNumSelected=_clinicNumSouth;
					WindowRig.Call(formScheduleEdit,"butSave_Click");
					Assert.AreNotEqual(DialogResult.OK,formScheduleEdit.DialogResult);
					if(isApi) {
						Assert.AreEqual("/schedules/Day?SchedDate="+_monday.AddDays(3).ToString("yyyy-MM-dd")+"&ClinicNum=0",rig.TakeAsked());
					}
					WindowRig.Get<ComboBoxClinicPicker>(formScheduleEdit,"comboClinic").ClinicNumSelected=_clinicNumNorth;
					WindowRig.Call(formScheduleEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formScheduleEdit.DialogResult);
					if(isApi) {
						Assert.AreEqual("",rig.TakeAsked());
					}
				});
				StringAssert.Contains(listMessages.Single(),"already a Holiday");
			}
		}
		#endregion Edit Schedule

		#region Edit Blockout
		///<summary>READS-APPT, part 7 f: the operatories come with the schedule and the save looks for the blockouts in the way, so nothing is read from the database. The question is this window's: with
		///Cancel nothing is saved, with OK the blockout is, and it stays in the operatory that the window does not list.</summary>
		[TestMethod]
		public void EditBlockout_ThroughTheApi_ReadsNothingBefore_AndAsksInItsOwnWords() {
			using Rig rig=new Rig(isApi:true);
			Def def=Defs.GetDefsForCategory(DefCat.BlockoutTypes,true)[0];
			Schedule schedule=new Schedule { ScheduleNum=25,SchedDate=_monday,StartTime=TimeSpan.FromHours(10),StopTime=TimeSpan.FromHours(11),SchedType=ScheduleType.Blockout,BlockoutType=def.DefNum,Note="",
				Ops=new List<long> { _opNumNorth,_opNumSouth } };
			JsonObject jsonObjectStored=ApiRowValues.ToJson(ApiRowTables.Get<Schedule>(),schedule);
			jsonObjectStored["OperatoryNums"]=new JsonArray(_opNumNorth,_opNumSouth);
			rig.Kit!.Api.Documents["/schedules/25/Block"]=jsonObjectStored;
			rig.Kit.Api.Serve(ApiOperations.UpdateBlockout,call => call.Body["Answers"]?["BlockoutReplace"]==null ? throw ProceduresApiKit.Question("BlockoutReplace","Replace 1 blockout?")
				: new JsonObject { ["ScheduleNum"]=25 },call => "/schedules/25/Block");
			string buttonText="Cancel";
			List<string> listCommands=new List<string>();
			List<string> listMessages=WindowRig.Run(() => listCommands=ClaimWindowRig.Listen(() => {
				using FormScheduleBlockEdit formScheduleBlockEdit=new FormScheduleBlockEdit(schedule,0,new List<Def> { def }) { FuncIsOpOffered=x => x==_opNumNorth };
				Assert.AreNotEqual(IntPtr.Zero,formScheduleBlockEdit.Handle);
				WindowRig.Call(formScheduleBlockEdit,"FormScheduleBlockEdit_Load");
				Assert.AreEqual(1,WindowRig.Get<OpenPmsDental.UI.ListBox>(formScheduleBlockEdit,"listOp").SelectedIndices.Count);
				WindowRig.Get<Control>(formScheduleBlockEdit,"textNote").Text="Team meeting";
				WindowRig.Call(formScheduleBlockEdit,"butSave_Click");
				Assert.AreNotEqual(DialogResult.OK,formScheduleBlockEdit.DialogResult,"Cancel saves nothing");
				buttonText="OK";
				WindowRig.Call(formScheduleBlockEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formScheduleBlockEdit.DialogResult);
			}),form => {
				Control? control=form.Controls.Cast<Control>().FirstOrDefault(x => x is IButtonControl && x.Text.Replace("&","")==buttonText);
				if(control==null) {
					return false;
				}
				form.BeginInvoke(new Action(() => ((IButtonControl)control).PerformClick()));
				return true;
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			listMessages.ForEach(x => StringAssert.Contains(x,"Creating this blockout will cause blockouts to overlap"));
			ProceduresApiKit.AssertJson("{'Note':'Team meeting','Answers':{'BlockoutReplace':'Yes'}}",rig.Kit.GetBody());
			Assert.AreEqual("",string.Join("\n",listCommands.Where(x => x.Contains("FROM schedule",StringComparison.OrdinalIgnoreCase))));
		}
		#endregion Edit Blockout
	}
}
