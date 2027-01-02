// READS-CHART (docs/specs/api-reads.md, section 15; docs/port-notes/READS-CHART.md): the Chart module itself, with a scratch database and the stand-in of the API: a patient looks the same, cell by cell,
// read from either, and so do the menus; one call and no question to the database; what somebody is in the middle of stays while others change the patient; older rows come behind the first ones.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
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
using OpenPmsDentalBusiness.Api.Clinical;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class ChartModuleTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;
		private static readonly string[] _arrayGrids=new[] { "gridProg","gridPtInfo","gridPlanned","gridTreatPlans","gridTpProcs","gridOrtho" };
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static ChartDb _chartDb=null!;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsChart").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_chartDb=ChartDb.Fill();
			string folder=Path.Combine(_folderTemp,"Images");
			foreach(char letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ") {
				Directory.CreateDirectory(Path.Combine(folder,letter.ToString()));
			}
			Prefs.UpdateString(PrefName.DocPath,folder);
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
		///<summary>The module in a window far off the screen, with both ways to read.</summary>
		private sealed class ModuleRig:IDisposable {
			private sealed class HostForm:FormODBase {
				public HostForm() {
					StartPosition=FormStartPosition.Manual;
					Location=new Point(-6000,0);
					ShowInTaskbar=false;
					ClientSize=new Size(1500,900);
					InitializeLayoutManager();
				}
			}

			private static readonly FieldInfo _fieldInfoMain=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)!;
			private readonly object? _formOpenDentalBefore=_fieldInfoMain.GetValue(null);
			public readonly FormODBase FormMain=new HostForm();
			private readonly bool _isApi;
			private readonly ApiEventStream? _apiEventStream;
			public readonly ControlChart Module=new ControlChart { Bounds=new Rectangle(0,0,1480,860) };
			public readonly PatientsKit? Kit;
			public readonly ChartPractice? Practice;
			///<summary>What the module told the main window, in order.</summary>
			public readonly List<string> ListTold=new List<string>();

			public ModuleRig(bool isApi) {
				_isApi=isApi;
				ScratchDb.Connect(_dbName);
				if(isApi) {
					Kit=new PatientsKit();
					ApiRouting.FuncIsRoutedOverride=x => false;
					Practice=new ChartPractice(Kit.Server);
					Practice.Read(_chartDb);//while the program still reads the database
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
				}
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				Module.Pd=new PatientData();
				GlobalFormOpenDental.EventPatientSelected+=PatientSelected;
				Module.ModuleRefreshed+=(sender,patNum) => ListTold.Add("refreshed "+GetName(patNum));
				object formOpenDental=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
				typeof(FormOpenDental).GetField("splitContainer",FLAGS)!.SetValue(formOpenDental,new OpenPmsDental.UI.SplitContainer { Panel2Collapsed=true });
				_fieldInfoMain.SetValue(null,formOpenDental);//the Chart asks the main window whether its dashboard is shown
				FormMain.Show();//which makes PanelClient
				FormMain.GetLayoutManager().Add(Module,FormMain.PanelClient);
				Module.InitializeOnStartup();
				Module.InitializeLocalData();
			}

			private static string GetName(long patNum) {
				return patNum==0 ? "nobody" : _chartDb.All.First(x => x.PatNum==patNum).FName;
			}

			private void PatientSelected(object? sender,PatientSelectedEventArgs e) {
				ListTold.Add("selected "+GetName(e.Patient_.PatNum));
			}

			///<summary>As when it is switched on: what is saved is told by the API.</summary>
			public void RouteSaves() {
				ApiRouting.FuncIsRoutedOverride=x => true;
			}

			public object? GetField(string field) => typeof(ControlChart).GetField(field,FLAGS)!.GetValue(Module);
			public T Get<T>(string field) => (T)GetField(field)!;
			public object? Call(string method,params object?[] arrayArgs) => typeof(ControlChart).GetMethods(FLAGS).Single(x => x.Name==method && x.GetParameters().Length==arrayArgs.Length).Invoke(Module,arrayArgs);
			public GridOD Grid(string name) => Get<GridOD>(name);
			public GridOld Prog => Get<GridOld>("gridProg");
			public ScreenNoticePanel? Notice => (ScreenNoticePanel?)GetField("_screenNoticePanel");
			public ApiScreen<ChartModuleQuestion,ChartModuleData>? Screen => (ApiScreen<ChartModuleQuestion,ChartModuleData>?)GetField("_apiScreenChart");

			public void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what+"; the notice: "+Notice?.Text);
					Application.DoEvents();
					Application.RaiseIdle(EventArgs.Empty);//DoEvents alone does not
					Thread.Sleep(5);
				}
			}

			public void Pump(int ms) {
				DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
				while(DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public void WaitShown() {
				if(_isApi) {
					WaitUntil(() => (Screen?.State??ScreenLoadState.Loading)==ScreenLoadState.Shown && !(bool)GetField("_isAfterAsked")!,"the patient");
				}
				Pump(100);
			}

			public void Show(Patient patient) {
				Module.ModuleSelected(patient.PatNum);
				WaitShown();
			}

			///<summary>Somebody else changes something of the patient, and the event of it comes.</summary>
			public void Happens(string type,Patient patient,Action<JsonObject> action) {
				Practice!.Edit(patient.PatNum,action);
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice.Num,Type=type,PatNum=patient.PatNum };
				if(_apiEventStream!.History.Add(apiEvent,out _)) {
					(Screen!.Saved as IApiEventFollower)?.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
				}
			}

			private string TextOf(string name) {
				return name=="gridProg" ? TextOf(Prog.Title,Prog.Columns,Prog.ListGridRows,Prog.SelectedIndices) : TextOf(Grid(name).Title,Enumerable.Range(0,Grid(name).Columns.Count).Select(x => Grid(name).Columns[x]),Grid(name).ListGridRows,Grid(name).SelectedIndices);
			}

			private static string TextOf(string title,IEnumerable<GridColumn> listGridColumns,List<GridRow> listGridRows,int[] arraySelected) {
				return title+"\n"+string.Join(" | ",listGridColumns.Select(x => x.Heading))+"\n"+string.Join("\n",listGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text+(y.Bold==YN.Yes ? " (bold)" : "")
					+(y.ColorText.IsEmpty ? "" : " ("+y.ColorText.Name+")")))+" / "+x.Note+" / "+x.ColorText.ToArgb().ToString("X")+" "+x.ColorBackG.ToArgb().ToString("X")))+"\nselected: "+string.Join(",",arraySelected);
			}

			///<summary>Everything the module shows, line by line.</summary>
			public string GetText() {
				List<string> listLines=_arrayGrids.Select(x => "== "+x+": "+TextOf(x)).ToList();
				listLines.Add("== toolbar: "+string.Join(" | ",((ToolBarOD)GetField("ToolBarMain")!).Buttons.Cast<ODToolBarButton>().Select(x => x.Text+(x.Enabled ? "" : " (off)"))));
				listLines.Add("== notes: "+Get<Control>("textTreatmentNotes").Text);
				listLines.Add("== teeth: "+string.Join(" | ",Module.Pd.ListToothInitials?.Select(x => x.ToothNum+x.InitialType+x.Movement)??new string[0]));
				listLines.Add("== hardware: "+string.Join(" | ",Module.Pd.ListOrthoHardwares?.Select(x => x.ToothRange+x.OrthoHardwareType)??new string[0]));
				listLines.Add("== pictures: "+string.Join(" | ",Get<ListView>("listViewImages").Items.Cast<ListViewItem>().Select(x => x.Text)));
				listLines.Add("== quick buttons: "+Get<Control>("panelQuickButtons").Enabled);
				return string.Join("\n",listLines);
			}

			public int RowOf(string text) {
				int index=Prog.ListGridRows.FindIndex(x => x.Cells.Any(y => y.Text.Contains(text,StringComparison.Ordinal)) || (x.Note??"").Contains(text,StringComparison.Ordinal));
				Assert.IsTrue(index>=0,text+" is not in\n"+TextOf("gridProg"));
				return index;
			}

			public string InfoOf(string label) {
				return Grid("gridPtInfo").ListGridRows.Single(x => x.Cells[0].Text==label).Cells[1].Text;
			}

			public List<string> TakeCalls() {
				List<string> listCalls=Kit!.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Split('?')[0].Substring("/api/v1".Length)+(x.PathAndQuery.Contains("NotesBefore") ? " older" : "")
					+(x.GetHeader("Openpms-Background")=="" ? "" : " again")).ToList();
				Kit.Server.ClearRequests();
				return listCalls;
			}

			public void TakeCallsIfAny() {
				Kit?.Server.ClearRequests();
			}

			///<summary>What the right-click menu of the progress notes offers for the selected rows.</summary>
			public string GetMenu() {
				Call("menuProgRight_Popup",null,new System.ComponentModel.CancelEventArgs());
				return string.Join(" | ",Get<ContextMenuStrip>("menuProgRight").Items.Cast<ToolStripItem>().Where(x => x.Available).Select(x => x.Text+(x.Enabled ? "" : " (off)")));
			}

			public void Dispose() {
				GlobalFormOpenDental.EventPatientSelected-=PatientSelected;
				FormMain.Dispose();
				_fieldInfoMain.SetValue(null,_formOpenDentalBefore);
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				Kit?.Dispose();
			}
		}

		///<summary>What this thread asks the database in the action.</summary>
		private static List<string> GetCommands(Action action) {
			List<string> listCommands=new List<string>();
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					lock(listCommands) {
						listCommands.Add(dbQueryObj.Command+" from "+string.Join(" < ",new System.Diagnostics.StackTrace().GetFrames().Select(x => x.GetMethod()).Where(x => x?.DeclaringType?.Namespace=="OpenPmsDental").Take(4).Select(x => x!.DeclaringType!.Name+"."+x.Name)));
					}
				}
			};
			QueryMonitor.Monitor=queryMonitor;
			try {
				action();
			}
			finally {
				QueryMonitor.Monitor=null;//this thread's own
			}
			return listCommands;
		}
		#endregion The rig

		#region Both ways
		///<summary>All lists with their colors, the toolbar, the teeth: with everything, a child, somebody with nothing, a clone. Then with the audit, the plans, the ortho chart and the pictures.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APatient_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
				foreach(bool isApi in new[] { false,true }) {
					List<string> listTexts=arrayTexts[isApi ? 1 : 0];
					using ModuleRig moduleRig=new ModuleRig(isApi);
					foreach(Patient patient in _chartDb.All) {
						moduleRig.Show(patient);
						listTexts.Add(patient.FName+"\n"+moduleRig.GetText());
					}
					moduleRig.Show(_chartDb.Anna);
					void Look(string what) {
						moduleRig.WaitShown();
						listTexts.Add(what+"\n"+moduleRig.GetText());
					}
					void Click(string checkBox) {
						OpenPmsDental.UI.CheckBox checkBoxClicked=moduleRig.Get<OpenPmsDental.UI.CheckBox>(checkBox);
						checkBoxClicked.Checked=!checkBoxClicked.Checked;
						moduleRig.Call(checkBox+"_Click",null,EventArgs.Empty);
						Look(checkBox);
					}
					Click("checkAudit");
					Click("checkSheets");
					Click("checkCommSuperFamily");
					Click("checkCommFamily");
					Click("checkShowC");
					moduleRig.Show(_chartDb.Anna);
					Assert.AreEqual("1",moduleRig.InfoOf("Broken Appts"),"D6: without the deleted one, though the audit is on and completed ones are hidden.");
					Look("again");
					Click("checkNotes");
					Click("checkTPChart");//the plans are offered only with it
					Click("checkTreatPlans");
					moduleRig.Call("tabControlImages_Selecting",null,0);//the tab "All" opens the pictures, and closes them
					Look("pictures");
					moduleRig.Call("tabControlImages_Selecting",null,0);
					Look("without pictures");
				}
				for(int i=0;i<arrayTexts[0].Count;i++) {
					Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i]);
				}
				//That it is no comparison of nothing
				foreach(string text in new[] { "Sample note of what was done.","Sample exam note.","Sample call of the mother","Sample call for the child","Samplicillin 500 mg","Example Lab","laboratory not found",
					"Sample task","Sample subject","Sample consent","Sample form of the clone","Sample history","Sample letter","Fictional Dental","Sample Mutual","Rash","MISSING ALLERGY","Sample condition","Samplolol",
					"Never smoked","Sample school","Referrer","4/5/2026","Sample treatment note","Sample second visit","L5" })
				{
					StringAssert.Contains(arrayTexts[1][0],text);
				}
				StringAssert.Contains(arrayTexts[1][4],"The first version.");
				StringAssert.Contains(arrayTexts[1][4],"Sample deleted form");
				StringAssert.Contains(string.Join("\n",arrayTexts[1]),"Active Treatment Plan");
				StringAssert.Matches(arrayTexts[1].Single(x => x.StartsWith("pictures\n",StringComparison.Ordinal)),new System.Text.RegularExpressions.Regex("== pictures: .*Sample letter"));
			});
		}

		///<summary>D8: the first patient after the start too.</summary>
		[DataTestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void TheFirstPatient_IsShownAsTheFirstChartViewSays(bool isApi) {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				ChartView chartView=new ChartView { Description="Sample audit view",IsAudit=true,ShowProcNotes=true,ProcStatuses=ChartViewProcStat.All,ObjectTypes=ChartViewObjs.All,DatesShowing=ChartViewDates.All };
				OpenPmsDentalBusiness.Crud.ChartViewCrud.Insert(chartView);
				ChartViews.RefreshCache();
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.TakeCallsIfAny();
					moduleRig.Show(_chartDb.Anna);
					Assert.AreEqual("Sample audit view",moduleRig.Prog.Title);
					StringAssert.Contains(moduleRig.GetText(),"The first version.");
					Assert.IsTrue(!isApi || moduleRig.TakeCalls().Count==1,"The view's boxes are in the question.");
				}
				finally {
					ScratchDb.Connect(_dbName);
					DataCore.NonQ("DELETE FROM chartview WHERE ChartViewNum="+chartView.ChartViewNum);
					ChartViews.RefreshCache();
				}
			});
		}

		///<summary>The first opening after the start, in a practice with a chart view, when the answer takes longer than the moment without a word: "Loading..." draws the module before there was a patient. It ended
		///the program.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheFirstPatient_WhoseAnswerIsSlow_IsShownToo_WithAChartView() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				ChartView chartView=new ChartView { Description="Sample view",ShowProcNotes=true,ProcStatuses=ChartViewProcStat.All,ObjectTypes=ChartViewObjs.All,DatesShowing=ChartViewDates.All };
				OpenPmsDentalBusiness.Crud.ChartViewCrud.Insert(chartView);
				ChartViews.RefreshCache();
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					using ManualResetEventSlim holdReads=new ManualResetEventSlim();
					moduleRig.Practice!.HoldReads=holdReads;
					moduleRig.Module.ModuleSelected(_chartDb.Anna.PatNum);
					moduleRig.WaitUntil(() => moduleRig.Notice?.Text=="Loading...","the word that it is loading");
					Assert.AreEqual(-1,moduleRig.Grid("gridChartViews").GetSelectedIndex());
					holdReads.Set();
					moduleRig.Practice.HoldReads=null;
					moduleRig.WaitShown();
					Assert.IsFalse(moduleRig.Notice!.Visible);
					Assert.AreEqual("Sample view",moduleRig.Prog.Title);
					Assert.AreEqual(0,moduleRig.Grid("gridChartViews").GetSelectedIndex(),"The view is marked.");
				}
				finally {
					ScratchDb.Connect(_dbName);
					DataCore.NonQ("DELETE FROM chartview WHERE ChartViewNum="+chartView.ChartViewNum);
					ChartViews.RefreshCache();
				}
			});
		}

		///<summary>The search begins half a second after the last letter: by then somebody can have chosen another patient, or left the module. It ended the program.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASearchThatIsTypedJustBeforeLeaving_SearchesNothing() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				void type(string text) {
					moduleRig.Get<Control>("textSearch").Text=text;
					moduleRig.Call("textSearch_TextChanged",null,EventArgs.Empty);//on a tab that nobody has opened the box raises nothing by itself
				}
				moduleRig.Show(_chartDb.Anna);
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				type("sample");
				moduleRig.Module.ModuleSelected(_chartDb.Dora.PatNum);//the answer is on its way, and nothing says so yet
				Assert.IsTrue(moduleRig.Get<bool>("_isSearchPending"));
				moduleRig.Call("_timerSearch_Tick",null,EventArgs.Empty);
				holdReads.Set();
				moduleRig.Practice.HoldReads=null;
				moduleRig.WaitShown();
				type("sample");
				moduleRig.Module.ModuleUnselected();
				Assert.IsTrue(moduleRig.Get<bool>("_isSearchPending"));
				moduleRig.Call("_timerSearch_Tick",null,EventArgs.Empty);
			});
		}

		///<summary>Also the columns that the list does not show: the commands work on them. Each kind of row alone too.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheProgressNotes_AreTheSame_ColumnByColumn() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				int count=0;
				foreach(Patient patient in _chartDb.All) {
					foreach(bool isAudit in new[] { false,true }) {
						ChartModuleData chartModuleData=new ChartModuleData(new ChartModuleQuestion(patient.PatNum,Enum.GetValues<ChartModuleParts>().Aggregate((x,y) => x|y),isAudit,isSuperFamilyCommlogs:true),
							moduleRig.Practice!.DictAnswers[(patient.PatNum,isAudit,true)].DeepClone().AsObject());
						List<ChartModuleFilters> listFilters=new List<ChartModuleFilters> { new ChartModuleFilters(true),new ChartModuleFilters(false) };
						foreach(FieldInfo fieldInfo in typeof(ChartModuleFilters).GetFields()) {
							foreach(bool isAlone in new[] { false,true }) {
								ChartModuleFilters chartModuleFilters=new ChartModuleFilters(!isAlone);
								fieldInfo.SetValue(chartModuleFilters,isAlone);
								listFilters.Add(chartModuleFilters);
							}
						}
						foreach(ChartModuleFilters chartModuleFilters in listFilters) {
							DataTable table=ChartModules.GetProgNotes(patient.PatNum,isAudit,chartModuleFilters);
							DataTable tableApi=chartModuleData.MakeProgNotes(chartModuleFilters);
							Assert.AreEqual(table.Rows.Count,tableApi.Rows.Count,patient.FName);
							for(int i=0;i<table.Rows.Count;i++) {
								foreach(DataColumn dataColumn in table.Columns) {
									Assert.AreEqual(table.Rows[i][dataColumn].ToString(),tableApi.Rows[i][dataColumn.ColumnName].ToString(),patient.FName+", row "+i+" "+table.Rows[i]["description"]+", "+dataColumn.ColumnName);
									count++;
								}
							}
						}
					}
				}
				Console.WriteLine("Values compared: "+count);
				Assert.IsTrue(count>20000,"Values compared: "+count);
			});
		}

		///<summary>The right-click menu for each row alone and for all together: it offers the same, and greying it asks the database nothing.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void TheMenu_OffersTheSame_AndAsksNothing() {
			WindowRig.Run(() => {
				List<string>[] arrayMenus=new[] { new List<string>(),new List<string>() };
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.Show(_chartDb.Anna);
					GridOld gridOD=moduleRig.Prog;
					List<string> listCommands=GetCommands(() => {
						for(int i=-1;i<gridOD.ListGridRows.Count;i++) {
							gridOD.SetAll(i==-1);
							if(i>=0) {
								gridOD.SetSelected(i,true);
							}
							arrayMenus[isApi ? 1 : 0].Add((i==-1 ? "All" : string.Join(" ",gridOD.ListGridRows[i].Cells.Select(x => x.Text)))+": "+moduleRig.GetMenu());
						}
					});
					if(isApi) {
						Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands.Distinct()));
					}
				}
				CollectionAssert.AreEqual(arrayMenus[0],arrayMenus[1],string.Join("\n",arrayMenus[0].Except(arrayMenus[1]).Concat(arrayMenus[1].Except(arrayMenus[0]))));
				Assert.IsTrue(arrayMenus[1].Distinct().Count()>5);
			});
		}

		///<summary>What a command of the Chart asks of the rows that are shown: the same as the database says, without a question.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void WhatACommandAsksOfTheRows_IsTheSame_AndAsksNothing() {
			long[] arrayProcNums={ _chartDb.ProcNumPlan,_chartDb.ProcNumDone,_chartDb.ProcNumLocked };
			WindowRig.Run(() => {
				string[] arrayTexts=new string[2];
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.Show(_chartDb.Anna);
					List<string> listLines=new List<string>();
					List<string> listCommands=GetCommands(() => {
						foreach(long procNum in arrayProcNums) {
							Procedure procedure=(Procedure)moduleRig.Call("GetProcedureShown",procNum)!;
							listLines.Add(procedure.ProcStatus+" "+procedure.ToothNum+" "+procedure.ProcNumLab
								+(Procedures.IsAttachedToClaim(procedure,(List<OpenPmsDentalBusiness.ClaimProc>)moduleRig.Call("GetClaimProcsOfRow",procNum)!) ? " on a claim" : "")
								+" clinic "+moduleRig.Call("GetClinicNumOfRow",procNum));
							foreach((long aptNum,bool isPlanned) in new[] { (procedure.AptNum,false),(procedure.PlannedAptNum,true) }.Where(x => x.Item1>0)) {
								listLines.Add((isPlanned ? "planned: " : "visit: ")+string.Join(",",((List<Procedure>)moduleRig.Call("GetProceduresOfAppointment",aptNum,isPlanned)!)
									.OrderBy(x => x.ProcNum).Select(x => x.ProcNum+" "+x.ProcStatus)));
							}
						}
						for(int i=1;i<=32;i++) {
							listLines.Add("tooth "+i+((bool)moduleRig.Call("WillBeMissing",i.ToString())! ? " will be missing" : ""));
						}
						listLines.Add("today: "+string.Join(",",((List<Appointment>)moduleRig.Call("GetAppointmentsToday",_chartDb.Anna.PatNum)!).Select(x => x.AptNum).Order()));
					});
					if(isApi) {
						Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands.Distinct()));
					}
					arrayTexts[isApi ? 1 : 0]=string.Join("\n",listLines);
				}
				Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
				StringAssert.Contains(arrayTexts[1],"planned: ");
				StringAssert.Contains(arrayTexts[1]," will be missing");
			});
		}

		///<summary>The point of the whole piece: one call, and the window asks the database nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APatientCostsOneCall_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				using(ModuleRig moduleRigDb=new ModuleRig(isApi:false)) {
					moduleRigDb.Show(_chartDb.Ben);
					Assert.IsTrue(GetCommands(() => moduleRigDb.Show(_chartDb.Anna)).Count>20,"The monitor sees today's questions.");
				}
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Ben);//what is read once per start is read
				moduleRig.Show(_chartDb.Dora);
				moduleRig.RouteSaves();
				moduleRig.TakeCalls();
				List<string> listCommands=GetCommands(() => moduleRig.Show(_chartDb.Anna));
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
				CollectionAssert.AreEqual(new[] { "GET /chartmodules/"+_chartDb.Anna.PatNum },moduleRig.TakeCalls());
				//What the module has already is not asked for again
				moduleRig.Show(_chartDb.Anna);
				foreach(string checkBox in new[] { "checkSheets","checkCommFamily","checkShowC","checkNotes","checkShowTP" }) {
					OpenPmsDental.UI.CheckBox checkBoxClicked=moduleRig.Get<OpenPmsDental.UI.CheckBox>(checkBox);
					checkBoxClicked.Checked=!checkBoxClicked.Checked;
					Assert.AreEqual(0,GetCommands(() => moduleRig.Call(checkBox+"_Click",null,EventArgs.Empty)).Count,checkBox);
				}
				moduleRig.Pump(200);
				Assert.AreEqual("",string.Join("\n",moduleRig.TakeCalls()),"Also without the super family, which goes with the family: those rows are here and left out.");
				moduleRig.Get<OpenPmsDental.UI.CheckBox>("checkNotes").Checked=true;
				moduleRig.Get<OpenPmsDental.UI.CheckBox>("checkShowC").Checked=true;
				//More of the same patient is no second opening of the record
				OpenPmsDental.UI.CheckBox checkAudit=moduleRig.Get<OpenPmsDental.UI.CheckBox>("checkAudit");
				checkAudit.Checked=true;
				moduleRig.Call("checkAudit_Click",null,EventArgs.Empty);
				moduleRig.WaitShown();
				CollectionAssert.AreEqual(new[] { "GET /chartmodules/"+_chartDb.Anna.PatNum+" again" },moduleRig.TakeCalls());
				StringAssert.Contains(moduleRig.GetText(),"The first version.");
			});
		}
		#endregion Both ways

		#region Asking and showing
		///<summary>READS-HELD: the click that chose the patient, or a key right after it, can still end on what is drawn of the one before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACommandWhileAPatientIsOnTheWay_DoesNothing() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				moduleRig.Module.ModuleSelected(_chartDb.Ben.PatNum);
				Assert.IsTrue(moduleRig.Module.IsHoldingCommands);
				moduleRig.TakeCalls();
				Assert.IsTrue(HeldCommandsTests.Press(moduleRig.Module)>0);
				moduleRig.Module.FunctionKeyPressContrChart(Keys.F1);
				moduleRig.Module.OpenPerioChart();
				moduleRig.Call("ModuleSelectedDoseSpot");//news of the prescriptions: it must not choose nobody
				Assert.IsTrue(moduleRig.Module.IsHoldingCommands,"Nobody is shown yet, and nobody else was chosen.");
				Assert.AreEqual("",string.Join(", ",moduleRig.TakeCalls().Where(x => !x.Contains(_chartDb.Ben.PatNum.ToString(),StringComparison.Ordinal))));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Module.IsHoldingCommands);
				Assert.AreEqual(_chartDb.Ben.PatNum,moduleRig.Module.Pd.PatNum);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
		}

		///<summary>F2 in the list opens the marked group note. The main window, which has the key first, changed to the second chart view with it as well.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void F2_OnAMarkedGroupNote_DoesNotChangeTheChartView() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				List<long> listChartViewNums=new[] { "Sample view 1","Sample view 2" }.Select((x,i) => OpenPmsDentalBusiness.Crud.ChartViewCrud.Insert(new ChartView { Description=x,ItemOrder=i,ShowProcNotes=true,
					ProcStatuses=ChartViewProcStat.All,ObjectTypes=ChartViewObjs.All })).ToList();
				ChartViews.RefreshCache();
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.Show(_chartDb.Anna);
					int GetView() => moduleRig.Grid("gridChartViews").GetSelectedIndex();
					Assert.AreEqual(0,GetView());
					moduleRig.FormMain.Activate();
					if(!moduleRig.Prog.Focus()) {
						Assert.Inconclusive("Nobody is signed in to this computer's screen, so no list gets the keyboard.");
					}
					moduleRig.Prog.SetAll(false);
					moduleRig.Prog.SetSelected(moduleRig.RowOf("Sample note of the visit."),true);
					moduleRig.Module.FunctionKeyPressContrChart(Keys.F2);
					Assert.AreEqual(0,GetView(),"The key is the list's.");
					moduleRig.Prog.SetAll(false);
					moduleRig.Module.FunctionKeyPressContrChart(Keys.F2);
					Assert.AreEqual(1,GetView(),"Without a group note it is the second view, as ever.");
				}
				finally {
					ScratchDb.Connect(_dbName);
					listChartViewNums.ForEach(x => DataCore.NonQ("DELETE FROM chartview WHERE ChartViewNum="+x));
					ChartViews.RefreshCache();
				}
			});
		}

		///<summary>The same patient is asked for again, after a save or a window that closed, and somebody types a code before the answer is there.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACodeThatIsBeingTyped_StaysWhenTheAnswerComes_AndAnotherPatientBeginsWithTheHint() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				TextBox textProcCode=moduleRig.Get<TextBox>("textProcCode");
				moduleRig.FormMain.Activate();
				if(!textProcCode.Focus()) {
					Assert.Inconclusive("Nobody is signed in to this computer's screen, so no box gets the keyboard.");
				}
				moduleRig.Module.ModuleSelected(_chartDb.Anna.PatNum);
				textProcCode.Text="D01";
				moduleRig.WaitShown();
				Assert.IsTrue(textProcCode.Focused);
				Assert.AreEqual("D01",textProcCode.Text);
				moduleRig.Show(_chartDb.Ben);
				Assert.AreNotEqual("D01",textProcCode.Text,"Not the code that was begun for the patient before.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhileAPatientIsOnTheWay_NothingWorksOnTheOneBefore_AndTheWindowDoesNotWait() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				ModulePictures.Save(moduleRig.FormMain,"chart-shown");
				moduleRig.ListTold.Clear();
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				moduleRig.Module.ModuleSelected(_chartDb.Ben.PatNum);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000,"It does not wait for the answer: "+stopwatch.ElapsedMilliseconds);
				Assert.IsNull(moduleRig.Module.Pd.Patient,"No command has the patient before any more.");
				Assert.AreEqual(ScreenLoadNoticeKind.Waiting,moduleRig.Notice!.Kind);
				Assert.AreEqual(moduleRig.Module.ClientRectangle,moduleRig.Notice.Bounds,"Every click ends on it.");
				Assert.IsTrue(moduleRig.Prog.ListGridRows.Count>0,"The old content stays for the moment.");
				moduleRig.Pump(700);
				Assert.AreEqual(ScreenLoadNoticeKind.Loading,moduleRig.Notice.Kind);
				Assert.AreEqual("Loading...",moduleRig.Notice.Text);
				ModulePictures.Save(moduleRig.FormMain,"chart-loading");
				Assert.IsFalse(moduleRig.GetText().Contains("Sample",StringComparison.Ordinal),moduleRig.GetText());
				Assert.AreEqual(0,moduleRig.ListTold.Count,string.Join(", ",moduleRig.ListTold));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Notice.Visible);
				Assert.AreEqual(_chartDb.Ben.PatNum,moduleRig.Module.Pd.PatNum);
				CollectionAssert.AreEqual(new[] { "refreshed Ben" },moduleRig.ListTold);
				//No answer at all
				moduleRig.Practice.HoldReads=null;
				moduleRig.Practice.IsDown=true;
				moduleRig.Module.ModuleSelected(_chartDb.Anna.PatNum);
				moduleRig.WaitUntil(() => moduleRig.Notice.Text.StartsWith("The chart cannot be shown now.",StringComparison.Ordinal),"the reason");
				ModulePictures.Save(moduleRig.FormMain,"chart-no-answer");
				Assert.IsNull(moduleRig.Module.Pd.Patient);
				moduleRig.Practice.IsDown=false;
				moduleRig.WaitShown();
				Assert.AreEqual(_chartDb.Anna.PatNum,moduleRig.Module.Pd.PatNum);
			});
		}

		///<summary>Somebody else writes a commlog while a note is typed, rows are selected and the slider was moved.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatOthersChange_Comes_AndDisturbsNothing() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				GridOld gridOD=moduleRig.Prog;
				Assert.IsFalse(moduleRig.GetText().Contains("Changed by somebody else",StringComparison.Ordinal));
				string done=gridOD.ListGridRows[moduleRig.RowOf("Sample note of what was done.")].Cells[1].Text;
				gridOD.SetSelected(moduleRig.RowOf("Sample note of what was done."),true);
				moduleRig.Grid("gridPlanned").SetSelected(1,true);
				Control textTreatmentNotes=moduleRig.Get<Control>("textTreatmentNotes");
				textTreatmentNotes.Text="Typed and not saved yet";
				moduleRig.TakeCalls();
				moduleRig.ListTold.Clear();
				moduleRig.Happens("commlog.updated",_chartDb.Anna,x => x["ProgressNotes"]!.AsArray().First(y => (string?)y!["ObjectType"]=="Commlog")!["Note"]="Changed by somebody else");
				moduleRig.WaitUntil(() => moduleRig.GetText().Contains("Changed by somebody else",StringComparison.Ordinal),"the change");
				Assert.AreEqual("Typed and not saved yet",textTreatmentNotes.Text);
				CollectionAssert.AreEqual(new[] { moduleRig.RowOf("Sample note of what was done.") },gridOD.SelectedIndices,done);
				CollectionAssert.AreEqual(new[] { 1 },moduleRig.Grid("gridPlanned").SelectedIndices);
				CollectionAssert.AreEqual(new[] { "GET /chartmodules/"+_chartDb.Anna.PatNum+" again" },moduleRig.TakeCalls());
				Assert.AreEqual(0,moduleRig.ListTold.Count,"Nobody chose a patient.");
			});
		}

		///<summary>api-reads.md, section 6: treatment notes that cannot be saved are shown to be copied when the module is left or another patient is chosen, as the notes of the Account.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(true)]
		[DataRow(false)]
		public void ATypedNoteThatCannotBeSaved_IsShownToBeCopied(bool isModuleLeft) {
			const string TYPED="Typed while the server was away";
			static string GetAllText(Control control) {
				return control.Text+" "+string.Join(" ",control.Controls.Cast<Control>().Select(GetAllText));
			}
			List<string> listTexts=new List<string>();
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;
				Func<RecordedRequest,FakeRawAnswer?> funcRaw=moduleRig.Kit!.Server.FuncRaw!;
				moduleRig.Kit.Server.FuncRaw=x => !x.PathAndQuery.Contains("/patientnotes/",StringComparison.Ordinal) ? funcRaw(x) : new FakeRawAnswer { Status=503,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
				moduleRig.Get<Control>("textTreatmentNotes").Text=TYPED;
				if(isModuleLeft) {
					moduleRig.Module.ModuleUnselected();
				}
				else {
					moduleRig.Show(_chartDb.Ben);
					Assert.IsFalse(moduleRig.Get<Control>("textTreatmentNotes").Text.Contains(TYPED,StringComparison.Ordinal),"never in another patient's box");
				}
			},form => {
				listTexts.Add(GetAllText(form));
				return false;
			});
			Assert.AreEqual(1,listTexts.Count(x => x.Contains(TYPED,StringComparison.Ordinal)),string.Join(" | ",listTexts));
		}

		///<summary>The count of broken appointments looks at the code of every procedure: one whose code is gone stopped the whole module.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AProcedureWhoseCodeIsGone_DoesNotStopTheChart() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				long procNum=OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(new Procedure { PatNum=_chartDb.Anna.PatNum,CodeNum=99999999,ProcStatus=ProcStat.C,ProcDate=new DateTime(2026,1,5),DateEntryC=new DateTime(2026,1,5),
					ProvNum=_chartDb.Anna.PriProv });
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:false);
					moduleRig.Show(_chartDb.Anna);
					Assert.AreEqual("1",moduleRig.InfoOf("Broken Appts"));
				}
				finally {
					ScratchDb.Connect(_dbName);
					DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+procNum);
				}
			});
		}

		///<summary>The pictures come when their tab is opened, by one question, which is no second opening of the patient. Closing it asks nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePicturesTab_IsOneQuestion_AndClosingItNone() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.RouteSaves();
				moduleRig.Show(_chartDb.Anna);
				moduleRig.TakeCalls();
				moduleRig.Call("tabControlImages_Selecting",null,0);
				moduleRig.WaitShown();
				Assert.AreEqual("GET /chartmodules/"+_chartDb.Anna.PatNum+" again",string.Join(", ",moduleRig.TakeCalls()));
				moduleRig.Call("tabControlImages_Selecting",null,0);
				moduleRig.WaitShown();
				Assert.AreEqual("",string.Join(", ",moduleRig.TakeCalls()));
			});
		}

		///<summary>With the menu and with the Delete key: one call with the ETags that the rows came with, and its answer has the module, so nothing is asked afterwards.</summary>
		[DataTestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void DeletingMarkedRows_IsOneCall_AndItsAnswerBringsTheModule(bool isByKey) {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.RouteSaves();
				moduleRig.Show(_chartDb.Anna);
				List<int> listIndexes=Enumerable.Range(0,moduleRig.Prog.ListGridRows.Count).Where(x => moduleRig.Prog.ListGridRows[x].Tag is DataRow dataRow && dataRow["ProcNum"].ToString()!="0"
					&& new[] { ((int)ProcStat.R).ToString(),((int)ProcStat.Cn).ToString() }.Contains(dataRow["ProcStatus"].ToString())).ToList();
				Assert.AreEqual(2,listIndexes.Count,"One that was referred out, and a condition.");
				List<long> listProcNums=listIndexes.Select(x => long.Parse(((DataRow)moduleRig.Prog.ListGridRows[x].Tag)["ProcNum"].ToString()!)).OrderBy(x => x).ToList();
				List<JsonObject> listBodies=new List<JsonObject>();
				moduleRig.Kit!.Lists.Serve(ApiOperations.DeleteProcedures,call => {
					listBodies.Add(call.Body.DeepClone().AsObject());
					moduleRig.Practice!.Edit(_chartDb.Anna.PatNum,x => {
						foreach(JsonNode? jsonNode in x["ProgressNotes"]!.AsArray().Where(y => (string?)y!["ObjectType"]=="Procedure" && listProcNums.Contains((long)y["ObjectNum"]!)).ToList()) {
							x["ProgressNotes"]!.AsArray().Remove(jsonNode);
						}
					});
					return new JsonObject { ["Deleted"]=call.Body["ProcNums"]!.DeepClone(),["AptNumsDeleted"]=new JsonArray(),["Skipped"]=new JsonArray() };
				});
				int countRows=moduleRig.Prog.ListGridRows.Count;
				listIndexes.ForEach(x => moduleRig.Prog.SetSelected(x,true));
				moduleRig.TakeCalls();
				if(isByKey) {
					moduleRig.Call("gridProg_KeyDown",null,new KeyEventArgs(Keys.Delete));
				}
				else {
					moduleRig.Call("menuItemDelete_Click",null,EventArgs.Empty);
				}
				moduleRig.WaitShown();
				Assert.AreEqual(1,listBodies.Count);
				CollectionAssert.AreEqual(listProcNums,listBodies[0]["ProcNums"]!.AsArray().Select(x => (long)x!).OrderBy(x => x).ToList());
				CollectionAssert.AreEquivalent(listProcNums.Select(x => "\"procedure"+x+"\"").ToList(),listBodies[0]["ETags"]!.AsObject().Select(x => (string)x.Value!).ToList());
				CollectionAssert.AreEqual(new[] { "POST /procedurelogs/Remove" },moduleRig.TakeCalls());
				Assert.AreEqual(countRows-2,moduleRig.Prog.ListGridRows.Count);
			},form => {
				System.Windows.Forms.Button? button=form.Controls.OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text=="&Yes");
				button?.BeginInvoke(new Action(() => button.PerformClick()));
				return button!=null;
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Delete the 2 selected items?");
		}

		///<summary>While a window is open over the program, the module behind it keeps what the window was opened with.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhileAWindowIsOpen_AnAnswerWaits() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
				bool isChangedBehind=true;
				form.Shown+=(sender,e) => {
					moduleRig.Happens("commlog.updated",_chartDb.Anna,x => x["ProgressNotes"]!.AsArray().First(y => (string?)y!["ObjectType"]=="Commlog")!["Note"]="Changed meanwhile");
					moduleRig.WaitUntil(() => moduleRig.GetField("_chartModuleDataHeld")!=null,"the answer");
					isChangedBehind=moduleRig.GetText().Contains("Changed meanwhile",StringComparison.Ordinal);
					form.Close();
				};
				form.ShowDialog(moduleRig.FormMain);
				Assert.IsFalse(isChangedBehind);
				moduleRig.WaitUntil(() => moduleRig.GetText().Contains("Changed meanwhile",StringComparison.Ordinal),"the change, once the window is closed");
			},form => true);
		}

		[TestMethod]
		[Timeout(180000)]
		public void OlderRows_ComeBehindTheFirst_AndTheTitleSaysSoMeanwhile() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				string textWhole=moduleRig.GetText();
				moduleRig.Show(_chartDb.Ben);
				moduleRig.Practice!.DateFirst=DateOnly.FromDateTime(ChartDb.DateDone);
				using ManualResetEventSlim holdOlder=new ManualResetEventSlim();
				moduleRig.Practice.HoldOlder=holdOlder;
				moduleRig.Show(_chartDb.Anna);
				string text=moduleRig.GetText();
				StringAssert.Contains(text,"Sample note of what was done.");
				Assert.IsFalse(text.Contains("laboratory not found",StringComparison.Ordinal),"It is older.");
				StringAssert.Contains(moduleRig.Prog.Title,"(older entries are being loaded)");
				Assert.IsFalse((bool)moduleRig.Call("IsChartComplete")!,"A printout without them only when the user says so.");
				holdOlder.Set();
				moduleRig.WaitUntil(() => moduleRig.GetText().Contains("laboratory not found",StringComparison.Ordinal),"the older rows");
				Assert.AreEqual(textWhole,moduleRig.GetText());
				Assert.IsTrue((bool)moduleRig.Call("IsChartComplete")!);
				//A small change later: the older rows are there at once
				moduleRig.TakeCalls();
				holdOlder.Reset();
				moduleRig.Happens("commlog.updated",_chartDb.Anna,x => x["ProgressNotes"]!.AsArray().Last(y => (string?)y!["ObjectType"]=="Commlog")!["Note"]="Changed later");
				moduleRig.WaitUntil(() => moduleRig.GetText().Contains("Changed later",StringComparison.Ordinal),"the change");
				StringAssert.Contains(moduleRig.GetText(),"laboratory not found");
				Assert.IsTrue((bool)moduleRig.Call("IsChartComplete")!);
				holdOlder.Set();
				moduleRig.Pump(200);
				CollectionAssert.AreEqual(new[] { "GET /chartmodules/"+_chartDb.Anna.PatNum+" again","GET /chartmodules/"+_chartDb.Anna.PatNum+" older again" },moduleRig.TakeCalls());
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void LeavingAndComingBack_IsAnOpening_AndNobodyIsShownMeanwhile() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.RouteSaves();
				moduleRig.Show(_chartDb.Anna);
				moduleRig.TakeCalls();
				moduleRig.Module.ModuleUnselected(isLoggingOff:true);
				Assert.IsNull(moduleRig.Module.Pd.Patient);
				Assert.IsFalse(moduleRig.GetText().Contains("Sample",StringComparison.Ordinal),moduleRig.GetText());
				moduleRig.Show(_chartDb.Anna);
				CollectionAssert.AreEqual(new[] { "GET /chartmodules/"+_chartDb.Anna.PatNum },moduleRig.TakeCalls());
				moduleRig.Module.ModuleSelected(0);
				moduleRig.Pump(300);
				Assert.IsNull(moduleRig.Module.Pd.Patient);
				Assert.IsFalse(moduleRig.Notice!.Visible);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADeletedPatient_IsSaidAndNotShown_AndAnArchivedOneThatIsRefused_LeavesNobody() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				moduleRig.ListTold.Clear();
				moduleRig.Practice!.Edit(_chartDb.Ben.PatNum,x => x["Family"]!["Members"]!.AsArray().First(y => (long)y!["PatNum"]! ==_chartDb.Ben.PatNum)!["PatStatus"]="Deleted");
				moduleRig.Module.ModuleSelected(_chartDb.Ben.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsNull(moduleRig.Module.Pd.Patient);
				Assert.IsFalse(moduleRig.Notice!.Visible);
				moduleRig.ListTold.Clear();
				moduleRig.Practice.CodeRefusal="patient_archived";
				moduleRig.Module.ModuleSelected(_chartDb.Dora.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsFalse(moduleRig.Notice.Visible);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"has been deleted by another workstation");
		}

		[TestMethod]
		[Timeout(180000)]
		public void ThePopUps_ComeWithThePatient() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Module.ModuleSelected(_chartDb.Anna.PatNum);
				Assert.IsTrue(moduleRig.Module.IsBringingPopups(_chartDb.Anna.PatNum));
				Assert.IsFalse(moduleRig.Module.IsBringingPopups(_chartDb.Ben.PatNum));
				List<string> listShown=new List<string>();
				moduleRig.Module.WhenPopupsHere(x => listShown.AddRange(x.Select(y => y.Description)));
				Assert.AreEqual(0,listShown.Count);
				moduleRig.WaitShown();
				CollectionAssert.AreEqual(new[] { "Sample pop-up" },listShown);
			});
		}

		///<summary>The API leaves the birth date out and masks the number: the module says the age all the same, and a window that edits the patient gets the stored row, never the mask.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMaskedBirthDateAndNumber_AreNeverGivenToAWindow() {
			WindowRig.Run(() => {
				Prefs.UpdateBool(PrefName.PatientSSNMasked,true);
				Prefs.UpdateBool(PrefName.PatientDOBMasked,true);
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.Practice!.Edit(_chartDb.Anna.PatNum,x => {
						JsonObject jsonObject=x["Family"]!["Members"]!.AsArray().First(y => (long)y!["PatNum"]! ==_chartDb.Anna.PatNum)!.AsObject();
						jsonObject.Remove("Birthdate");
						jsonObject["SSN"]="xxxxx6789";
					});
					moduleRig.Show(_chartDb.Anna);
					int years=DateTime.Today.Year-1984-(DateTime.Today<new DateTime(DateTime.Today.Year,10,12) ? 1 : 0);
					Assert.AreEqual(years.ToString(),moduleRig.InfoOf("Age"));
					Assert.IsFalse(moduleRig.GetText().Contains("1984",StringComparison.Ordinal));
					Patient patient=(Patient)moduleRig.Call("GetPatientWhole")!;
					Assert.AreEqual("123456789",patient.SSN);
					Assert.AreEqual(new DateTime(1984,10,12),patient.Birthdate);
					Assert.AreEqual("123456789",((Family)moduleRig.Call("GetFamilyWhole")!).GetPatient(patient.PatNum).SSN);
				}
				finally {
					ScratchDb.Connect(_dbName);
					Prefs.UpdateBool(PrefName.PatientSSNMasked,false);
					Prefs.UpdateBool(PrefName.PatientDOBMasked,false);
				}
			});
		}

		///<summary>Switched off, nothing of this is there.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ReadFromTheDatabase_TheModuleHasNoScreenOfTheApi() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_chartDb.Anna);
				Assert.IsNull(moduleRig.Screen);
				Assert.IsNull(moduleRig.Notice);
				Assert.IsFalse(moduleRig.Module.IsBringingPopups(_chartDb.Anna.PatNum));
				Assert.AreSame(moduleRig.Module.Pd.Patient,moduleRig.Call("GetPatientWhole"));
			});
		}
		#endregion Asking and showing

		#region An answer that is not whole
		[TestMethod]
		public void APartThatIsMissing_IsNotShownAsEmpty() {
			ScratchDb.Connect(_dbName);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
			try {
				CheckMissingParts();
			}
			finally {
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
		}

		///<summary>A server without the shared images refuses the whole question when it has this part.</summary>
		[TestMethod]
		public void BeforeAndAfter_IsAskedOnlyOfAServerThatHasIt() {
			ScratchDb.Connect(_dbName);
			Func<bool>? funcIsServed=OpenPmsDentalBusiness.Api.ImagesArea.ImageShareCalls.FuncIsServedOverride;
			try {
				foreach(bool isServed in new[] { true,false }) {
					OpenPmsDentalBusiness.Api.ImagesArea.ImageShareCalls.FuncIsServedOverride=() => isServed;
					Assert.AreEqual(isServed,ChartModuleQuestion.GetPartsShown(isTreatPlansShown:true,isOrthoChartShown:true,isImagesShown:true).HasFlag(ChartModuleParts.BeforeAndAfter));
				}
			}
			finally {
				OpenPmsDentalBusiness.Api.ImagesArea.ImageShareCalls.FuncIsServedOverride=funcIsServed;
			}
		}

		private static void CheckMissingParts() {
			JsonObject jsonObject=_chartDb.GetAnswer(_chartDb.Anna.PatNum,false,false);
			ChartModuleQuestion chartModuleQuestion=new ChartModuleQuestion(_chartDb.Anna.PatNum,ChartModuleParts.ProgressNotes|ChartModuleParts.PlannedAppts|ChartModuleParts.PatientNote);
			ChartModuleData chartModuleData=new ChartModuleData(chartModuleQuestion,jsonObject.DeepClone().AsObject());
			Assert.IsTrue(chartModuleData.ListRows.Count>20);
			//Only what can be deleted from the Chart has an ETag to delete it with.
			List<long> listProcNumsPlanned=chartModuleData.ListRows.Where(x => x.Row.Procedure?.ProcStatus=="TP" && x.Row.Procedure.IsLocked!=true).Select(x => x.Row.ObjectNum).ToList();
			Dictionary<long,string> dictETags=chartModuleData.GetProcedureETags();
			Assert.IsTrue(listProcNumsPlanned.Count>0);
			Assert.IsTrue(listProcNumsPlanned.All(x => dictETags[x]=="\"procedure"+x+"\""));
			Assert.IsFalse(chartModuleData.ListRows.Any(x => x.Row.Procedure?.ProcStatus=="C" && dictETags.ContainsKey(x.Row.ObjectNum)));
			foreach(string member in new[] { "ProgressNotes","NotesNext","PlannedAppts","PatientNote" }) {
				JsonObject jsonObjectLess=jsonObject.DeepClone().AsObject();
				jsonObjectLess.Remove(member);
				Assert.ThrowsExactly<ApiException>(() => new ChartModuleData(chartModuleQuestion,jsonObjectLess),member);
			}
		}
		#endregion An answer that is not whole
	}
}
