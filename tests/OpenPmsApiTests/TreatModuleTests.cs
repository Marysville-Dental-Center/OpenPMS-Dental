// READS-TP (docs/port-notes/READS-TP.md, part 1): the Treatment Plan module itself, with a scratch database and the stand-in of the API: every plan looks the same, cell by cell and to the cent, read from
// either, with the boxes on and off, as of today and of another day; no question goes to the database; a click asks nothing; what the user has on the screen stays when the module is brought again.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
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
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using Patient=OpenPmsDentalBusiness.Patient;
using Procedure=OpenPmsDentalBusiness.Procedure;
using TreatPlan=OpenPmsDentalBusiness.TreatPlan;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class TreatModuleTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateLater=DateTime.Today.AddYears(4);//the limits of five years are over then
		private static string? _skipReason;
		private static string _folderTemp="";
		private static TreatDb _treatDb=null!;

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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsTreat").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_treatDb=TreatDb.Fill();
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
			private readonly Form _form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(1500,900) };
			private readonly bool _isApi;
			public readonly Dictionary<(long patNum,DateTime date),JsonObject> DictAnswers=new Dictionary<(long,DateTime),JsonObject>();
			public readonly ControlTreat Module=new ControlTreat { Dock=DockStyle.Fill };
			public readonly PatientsKit? Kit;
			public readonly TreatPractice? Practice;
			///<summary>What the module told the main window, in order.</summary>
			public readonly List<string> ListTold=new List<string>();
			///<summary>What went wrong with an answer: a screen that does not come says why.</summary>
			private readonly System.Collections.Concurrent.ConcurrentQueue<string> _concurrentQueueErrors=new System.Collections.Concurrent.ConcurrentQueue<string>();

			public ModuleRig(bool isApi) {
				_isApi=isApi;
				AppDomain.CurrentDomain.FirstChanceException+=NoteError;
				PredetL.FuncReadOverride=_ => null;//the kit has no predeterminations: the column stays blank, on both ways
				ScratchDb.Connect(_dbName);
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				if(isApi) {
					foreach(Patient patient in new[] { _treatDb.Tina,_treatDb.Dave,_treatDb.Nora }) {
						foreach(DateTime date in new[] { DateTime.Today,_dateLater }) {
							DictAnswers[(patient.PatNum,date)]=TreatDb.GetAnswer(patient.PatNum,date)!;//while the program still reads the database
						}
					}
					DictAnswers[(_treatDb.Gone.PatNum,DateTime.Today)]=TreatDb.GetAnswer(_treatDb.Gone.PatNum,DateTime.Today)!;
					Kit=new PatientsKit();
					ApiRouting.FuncIsRoutedOverride=x => false;
					Practice=new TreatPractice(Kit.Server,(x,y) => DictAnswers.GetValueOrDefault((x,y)));
					ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(apiEventStream);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TreatmentPlans;
				}
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				GlobalFormOpenDental.EventPatientSelected+=PatientSelected;
				Module.ModuleRefreshed+=(sender,patNum) => ListTold.Add("refreshed "+GetName(patNum));
				_form.Controls.Add(Module);
				_form.Show();
				Module.InitializeOnStartup();
			}

			private void NoteError(object? sender,System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e) {
				if(e.Exception is ApiException || e.Exception is System.Text.Json.JsonException || e.Exception is NullReferenceException || e.Exception is InvalidOperationException) {
					_concurrentQueueErrors.Enqueue(e.Exception.GetType().Name+": "+e.Exception.Message+" "+e.Exception.StackTrace?.Split('\n')[0].Trim());
				}
			}

			///<summary>As when everything is switched on: what is saved is told by the API.</summary>
			public void SwitchSavesOn() {
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.TreatmentPlans || x==ApiArea.Procedures || x==ApiArea.InsuranceSetup;
			}

			private static string GetName(long patNum) {
				return patNum==0 ? "nobody" : new[] { _treatDb.Tina,_treatDb.Dave,_treatDb.Nora,_treatDb.Gone }.First(x => x.PatNum==patNum).FName;
			}

			private void PatientSelected(object? sender,PatientSelectedEventArgs e) {
				ListTold.Add("selected "+GetName(e.Patient_.PatNum));
			}

			public object? GetField(string field) => typeof(ControlTreat).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(Module);

			public object? Call(string method,params object?[] arrayArguments) {
				return typeof(ControlTreat).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(Module,arrayArguments);
			}

			public Patient? Shown => Module.PatientCur;
			public ScreenNoticePanel? Notice => (ScreenNoticePanel?)GetField("_screenNoticePanel");
			public GridOD Grid(string name) => (GridOD)GetField(name)!;
			public OpenPmsDental.UI.CheckBox Box(string name) => (OpenPmsDental.UI.CheckBox)GetField(name)!;
			public System.Windows.Forms.TextBoxBase Note => (System.Windows.Forms.TextBoxBase)GetField("textNote")!;
			public List<TreatPlan> Plans => (List<TreatPlan>)GetField("_listTreatPlans")!;

			public void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what+"\n"+string.Join("\n",_concurrentQueueErrors.Distinct().TakeLast(8)));
					Application.DoEvents();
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
					WaitUntil(() => (((ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData>?)GetField("_apiScreenTreat"))?.State??ScreenLoadState.Loading)==ScreenLoadState.Shown && !(bool)GetField("_isAfterAsked")!,"the patient");
				}
				Pump(50);
			}

			public void Show(Patient patient,DateTime? date=null) {
				((DateTimePicker)GetField("dateTimeTP")!).Value=date??DateTime.Today;
				Module.ModuleSelected(patient.PatNum);
				WaitShown();
			}

			///<summary>As staff click it.</summary>
			public void ClickPlan(long treatPlanNum) {
				int row=Plans.FindIndex(x => x.TreatPlanNum==treatPlanNum);
				Assert.IsTrue(row>=0,"The plan is in the list.");
				Grid("gridPlans").SetAll(false);
				Grid("gridPlans").SetSelected(row,true);
				Call("gridPlans_CellClick",Module,new ODGridClickEventArgs(0,row,MouseButtons.Left));
			}

			public void ClickBox(string name) {
				Box(name).Checked=!Box(name).Checked;
				Call(name+"_Click",Module,EventArgs.Empty);
			}

			private static string GetToolTip(GridOD gridOD,GridRow gridRow,int index) {
				string toolTip=gridOD.FuncGetCellToolTip==null ? "" : gridOD.FuncGetCellToolTip(gridRow,index);
				return string.IsNullOrEmpty(toolTip) ? "" : " ["+toolTip+"]";
			}

			///<summary>Everything the module shows, line by line.</summary>
			public string GetText() {
				List<string> listLines=new List<string>();
				foreach(string grid in new[] { "gridPlans","gridMain","gridPreAuth" }) {
					GridOD gridOD=Grid(grid);
					listLines.Add("== "+grid+" "+gridOD.Title+": "+string.Join(" | ",gridOD.Columns.Select(x => x.Heading)));
					listLines.AddRange(gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select((y,index) => y.Text+(y.Bold==YN.Yes ? " (bold)" : "")+GetToolTip(gridOD,x,index)))
						+" ("+x.ColorText.Name+(x.Bold ? ", bold" : "")+")"));
					listLines.Add("selected: "+string.Join(",",gridOD.SelectedIndices));
				}
				listLines.Add("== note: "+Note.Text+(Note.ReadOnly ? " (read-only)" : ""));
				listLines.Add("== boxes: "+string.Join(" | ",new[] { "checkShowFees","checkShowIns","checkShowMaxDed","checkShowDiscount","checkShowSubtotals","checkShowTotals" }.Select(x => x+"="+Box(x).Checked+(Box(x).Visible ? "" : " (hidden)"))));
				foreach(string box in new[] { "userControlFamIns","userControlIndIns","userControlIndDis" }) {
					Control control=(Control)GetField(box)!;
					listLines.Add("== "+box+(control.Visible ? ": "+string.Join(" | ",GetTexts(control)) : " (hidden)"));
				}
				listLines.Add("== toolbar: "+string.Join(" | ",((ToolBarOD)GetField("ToolBarMain")!).Buttons.Cast<ODToolBarButton>().Select(x => x.Text+(x.Enabled ? "" : " (off)"))));
				return string.Join("\n",listLines);
			}

			private static IEnumerable<string> GetTexts(Control control) {
				return control.Controls.Cast<Control>().SelectMany(x => new[] { x.Text }.Concat(GetTexts(x)));
			}

			public Bitmap Draw() {
				Bitmap bitmap=new Bitmap(Module.Width,Module.Height);
				Module.DrawToBitmap(bitmap,new Rectangle(Point.Empty,Module.Size));
				return bitmap;
			}

			public List<string> TakeCalls() {
				List<string> listCalls=Kit!.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Split('?')[0].Substring("/api/v1".Length)).ToList();
				Kit.Server.ClearRequests();
				return listCalls;
			}

			public void Dispose() {
				AppDomain.CurrentDomain.FirstChanceException-=NoteError;
				PredetL.FuncReadOverride=null;
				GlobalFormOpenDental.EventPatientSelected-=PatientSelected;
				_form.Dispose();
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				Kit?.Dispose();
			}
		}

		///<summary>A box that is unchecked asks whether it shall stay so for the session. A question of Yes and No does not close without an answer.</summary>
		private static bool AnswerNo(Form form) {
			System.Windows.Forms.Button? button=form.Controls.OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text=="&No");
			button?.BeginInvoke(new Action(() => button.PerformClick()));
			return button!=null;
		}

		private static string Path_(Patient patient) {
			return "GET /treatplanmodules/"+patient.PatNum.ToString(CultureInfo.InvariantCulture);
		}
		#endregion The rig

		#region Both ways
		///<summary>Every plan of each patient, with every state of the boxes that changes an amount or a row; as of today and of a later day. The lists with their colors, the three boxes of the coverage, the note, the
		///toolbar; and the picture of the whole module.</summary>
		[TestMethod]
		[Timeout(400000)]
		public void EveryPlan_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			int[] arrayQuestions=new int[2];
			int wayNow=0;
			WindowRig.Run(() => {
				Dictionary<string,string>[] arrayTexts=new[] { new Dictionary<string,string>(),new Dictionary<string,string>() };
				Dictionary<string,Bitmap>[] arrayBitmaps=new[] { new Dictionary<string,Bitmap>(),new Dictionary<string,Bitmap>() };
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.Show(_treatDb.Dave);
					moduleRig.Draw().Dispose();//the first picture of a process can differ from its own second one
					int way=isApi ? 1 : 0;
					wayNow=way;
					void Take(string name,bool isDrawn=true) {
						arrayTexts[way].Add(name,moduleRig.GetText());
						if(isDrawn) {
							arrayBitmaps[way].Add(name,moduleRig.Draw());
						}
					}
					foreach((Patient patient,DateTime date) in new[] { (_treatDb.Tina,DateTime.Today),(_treatDb.Dave,DateTime.Today),(_treatDb.Nora,DateTime.Today),(_treatDb.Tina,_dateLater),(_treatDb.Dave,_dateLater) }) {
						moduleRig.Show(patient,date);
						string name=patient.FName+" "+(date==DateTime.Today ? "today" : "later");
						Take(name);
						foreach(TreatPlan treatPlan in moduleRig.Plans.ToList()) {
							moduleRig.ClickPlan(treatPlan.TreatPlanNum);
							Take(name+", "+treatPlan.Heading+" "+treatPlan.TreatPlanNum);
							foreach(string box in new[] { "checkShowMaxDed","checkShowSubtotals","checkShowTotals","checkShowIns","checkShowDiscount","checkShowFees" }) {
								moduleRig.ClickBox(box);
								Take(name+", "+treatPlan.Heading+" "+treatPlan.TreatPlanNum+", "+box,isDrawn:false);
								moduleRig.ClickBox(box);
							}
						}
					}
				}
				CollectionAssert.AreEqual(arrayTexts[0].Keys.ToList(),arrayTexts[1].Keys.ToList());
				foreach(string name in arrayTexts[0].Keys) {
					Assert.AreEqual(arrayTexts[0][name],arrayTexts[1][name],name);
				}
				foreach(string name in arrayBitmaps[0].Keys) {
					Assert.AreEqual("",Compare(arrayBitmaps[0][name],arrayBitmaps[1][name]),name);
				}
				arrayBitmaps.SelectMany(x => x.Values).ToList().ForEach(x => x.Dispose());
				Assert.IsTrue(arrayQuestions[0]>0);
				Assert.AreEqual(arrayQuestions[0],arrayQuestions[1],"The user is asked as often as before.");
				Console.WriteLine("States compared: "+arrayTexts[0].Count+"; questions: "+arrayQuestions[0]);
				Assert.IsTrue(arrayTexts[0].Count>40,"States compared: "+arrayTexts[0].Count);
				//That it is no comparison of nothing
				string all=string.Join("\n",arrayTexts[1].Values);
				Console.WriteLine(arrayTexts[1]["Tina today"]+"\n\n"+arrayTexts[1]["Dave today"]+"\n\n"+arrayTexts[1]["Tina later"]);
				foreach(string text in new[] { "Option B","Signed plan","Declined plan","Fictional Dental","Frequency Limitation","40.00","Estimated as of","Later","Subtotal","SC","Fair prognosis","Sampleton, Dave","Discount Plan" }) {
					StringAssert.Contains(all,text);
				}
			},form => {
				arrayQuestions[wayNow]++;
				return AnswerNo(form);
			});
		}

		private static string Compare(Bitmap bitmapA,Bitmap bitmapB) {
			int count=0;
			Rectangle rectangle=Rectangle.Empty;
			if(bitmapA.Size!=bitmapB.Size) {
				return "sizes differ";
			}
			System.Drawing.Imaging.BitmapData Lock(Bitmap bitmap) => bitmap.LockBits(new Rectangle(Point.Empty,bitmap.Size),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			System.Drawing.Imaging.BitmapData bitmapDataA=Lock(bitmapA);
			System.Drawing.Imaging.BitmapData bitmapDataB=Lock(bitmapB);
			int[] arrayA=new int[bitmapA.Width];
			int[] arrayB=new int[bitmapA.Width];
			for(int y=0;y<bitmapA.Height;y++) {
				System.Runtime.InteropServices.Marshal.Copy(bitmapDataA.Scan0+y*bitmapDataA.Stride,arrayA,0,arrayA.Length);
				System.Runtime.InteropServices.Marshal.Copy(bitmapDataB.Scan0+y*bitmapDataB.Stride,arrayB,0,arrayB.Length);
				for(int x=0;x<arrayA.Length;x++) {
					if(arrayA[x]!=arrayB[x]) {
						count++;
						rectangle=count==1 ? new Rectangle(x,y,1,1) : Rectangle.Union(rectangle,new Rectangle(x,y,1,1));
					}
				}
			}
			bitmapA.UnlockBits(bitmapDataA);
			bitmapB.UnlockBits(bitmapDataB);
			return count==0 ? "" : count+" pixels differ, within "+rectangle;
		}

		///<summary>By tooth, where the practice's own order is by priority: this computer's choice moves the rows, and no amount.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void SortedByTooth_TheRowsMove_AndTheAmountsStay_BothWays() {
			WindowRig.Run(() => {
				List<string> listTexts=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.Show(_treatDb.Tina);
					string textBefore=moduleRig.GetText();
					bool isSortByTooth=PrefC.IsTreatPlanSortByTooth;
					try {
						PrefC.IsTreatPlanSortByTooth=true;
						moduleRig.Call("FillMain");
						string text=moduleRig.GetText();
						Assert.AreNotEqual(textBefore,text,"The rows moved.");
						CollectionAssert.AreEqual(textBefore.Split('\n').OrderBy(x => x,StringComparer.Ordinal).ToList(),text.Split('\n').OrderBy(x => x,StringComparer.Ordinal).ToList());
						listTexts.Add(text);
					}
					finally {
						PrefC.IsTreatPlanSortByTooth=isSortByTooth;
					}
				}
				Assert.AreEqual(listTexts[0],listTexts[1]);
			});
		}

		///<summary>The point of the whole piece: one call, and the window asks the database nothing; then every plan and every box asks nobody anything.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThroughTheApi_OneCall_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				Assert.IsTrue(GetCommands(isApi:false).Count>20,"The monitor sees today's questions.");
				List<string> listCommands=GetCommands(isApi:true);
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
			});
		}

		private static List<string> GetCommands(bool isApi) {
			using ModuleRig moduleRig=new ModuleRig(isApi);
			if(isApi) {
				moduleRig.SwitchSavesOn();
			}
			moduleRig.Show(_treatDb.Nora);//what is read once per start is read
			moduleRig.Show(_treatDb.Dave);
			if(isApi) {
				moduleRig.TakeCalls();
			}
			UpdateHistories.GetDeepCopy();//a list in memory, which the API fills when the program starts
			List<string> listCommands=Watch(() => {
				moduleRig.Show(_treatDb.Tina);
				foreach(TreatPlan treatPlan in moduleRig.Plans.ToList()) {
					moduleRig.ClickPlan(treatPlan.TreatPlanNum);
					moduleRig.ClickBox("checkShowMaxDed");
					moduleRig.ClickBox("checkShowMaxDed");
				}
				moduleRig.Call("gridPreAuth_CellClick",moduleRig.Module,new ODGridClickEventArgs(0,0,MouseButtons.Left));
			});
			if(isApi) {
				CollectionAssert.AreEqual(new[] { Path_(_treatDb.Tina) },moduleRig.TakeCalls());
			}
			return listCommands;
		}

		///<summary>The procedures of a preauthorization are selected in the plan, from the claim or from the answer.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APreauthorizationThatIsClicked_SelectsItsProcedures_BothWays() {
			WindowRig.Run(() => {
				List<string> listTexts=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.Show(_treatDb.Tina);
					GridOD gridOD=moduleRig.Grid("gridPreAuth");
					int row=gridOD.ListGridRows.FindIndex(x => x.Cells[2].Text=="S");
					gridOD.SetSelected(row,true);
					moduleRig.Call("gridPreAuth_CellClick",moduleRig.Module,new ODGridClickEventArgs(0,row,MouseButtons.Left));
					Assert.AreEqual(_treatDb.ProcNumTyped,((ProcTP)moduleRig.Grid("gridMain").ListGridRows[moduleRig.Grid("gridMain").SelectedIndices.Single()].Tag).ProcNumOrig);
					listTexts.Add(moduleRig.GetText());
				}
				Assert.AreEqual(listTexts[0],listTexts[1]);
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
				moduleRig.Show(_treatDb.Tina);
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				moduleRig.Module.ModuleSelected(_treatDb.Dave.PatNum);
				Assert.IsTrue(moduleRig.Module.IsHoldingCommands);
				moduleRig.TakeCalls();
				Assert.IsTrue(HeldCommandsTests.Press(moduleRig.Module)>0);
				foreach(string button in new[] { "butNewTP_Click","butSaveTP_Click","butDeleteProcs_Click","butPlannedAppt_Click" }) {//no toolbar holds these
					moduleRig.Call(button,null,EventArgs.Empty);
				}
				Assert.IsTrue(moduleRig.Module.IsHoldingCommands,"Nobody is shown yet, and nobody else was chosen.");
				Assert.AreEqual("",string.Join(", ",moduleRig.TakeCalls().Where(x => !x.Contains(_treatDb.Dave.PatNum.ToString(),StringComparison.Ordinal))));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Module.IsHoldingCommands);
				Assert.AreEqual(_treatDb.Dave.PatNum,moduleRig.Shown!.PatNum);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhileAPatientIsOnTheWay_NothingWorksOnTheOneBefore_AndTheWindowDoesNotWait() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_treatDb.Tina);
				moduleRig.ListTold.Clear();
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				moduleRig.Module.ModuleSelected(_treatDb.Dave.PatNum);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000,"It does not wait for the answer: "+stopwatch.ElapsedMilliseconds);
				Assert.IsNull(moduleRig.Shown,"No command has the patient before any more.");
				Assert.AreEqual(ScreenLoadNoticeKind.Waiting,moduleRig.Notice!.Kind);
				Assert.IsTrue(moduleRig.Notice.Visible);
				Assert.IsTrue(moduleRig.Grid("gridMain").ListGridRows.Count>0,"The old content stays for the moment.");
				moduleRig.Pump(700);
				Assert.AreEqual(ScreenLoadNoticeKind.Loading,moduleRig.Notice.Kind);
				Assert.AreEqual("Loading...",moduleRig.Notice.Text);
				Assert.AreEqual(0,moduleRig.Grid("gridMain").ListGridRows.Count);
				Assert.AreEqual(0,moduleRig.Grid("gridPlans").ListGridRows.Count);
				Assert.AreEqual("",moduleRig.Note.Text);
				Assert.AreEqual(0,moduleRig.ListTold.Count,string.Join(", ",moduleRig.ListTold));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Notice.Visible);
				Assert.AreEqual(_treatDb.Dave.PatNum,moduleRig.Shown!.PatNum);
				CollectionAssert.AreEqual(new[] { "refreshed Dave" },moduleRig.ListTold);
				//No answer at all
				moduleRig.Practice.HoldReads=null;
				moduleRig.Practice.IsDown=true;
				moduleRig.Module.ModuleSelected(_treatDb.Tina.PatNum);
				moduleRig.WaitUntil(() => moduleRig.Notice.Text.StartsWith("The treatment plans cannot be shown now.",StringComparison.Ordinal),"the reason");
				Assert.AreEqual(0,moduleRig.Grid("gridMain").ListGridRows.Count);
				moduleRig.Practice.IsDown=false;
				moduleRig.WaitShown();
				Assert.AreEqual(_treatDb.Tina.PatNum,moduleRig.Shown!.PatNum);
			});
		}

		///<summary>Another day is another question about the same patient: only the first is an opening for the audit trail. The same day again asks nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnotherDay_IsAskedFor_AndIsNoSecondOpening() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				moduleRig.Show(_treatDb.Tina);
				Assert.AreEqual("",moduleRig.Kit!.Server.GetRequests().Single(x => x.Method=="GET").GetHeader("Openpms-Background"));
				moduleRig.TakeCalls();
				DateTimePicker dateTimePicker=(DateTimePicker)moduleRig.GetField("dateTimeTP")!;
				moduleRig.Call("dateTimeTP_OnLeave",moduleRig.Module,EventArgs.Empty);
				moduleRig.Pump(200);
				Assert.AreEqual(0,moduleRig.TakeCalls().Count);
				dateTimePicker.Value=_dateLater;
				moduleRig.Call("dateTimeTP_OnLeave",moduleRig.Module,EventArgs.Empty);
				moduleRig.WaitShown();
				RecordedRequest recordedRequest=moduleRig.Kit.Server.GetRequests().Single();
				StringAssert.Contains(recordedRequest.PathAndQuery,"AsOf="+_dateLater.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
				Assert.AreEqual("reread",recordedRequest.GetHeader("Openpms-Background"));
				//The button beside it asks in any case
				moduleRig.TakeCalls();
				moduleRig.Call("butRefresh_Click",moduleRig.Module,EventArgs.Empty);
				moduleRig.WaitUntil(() => moduleRig.Kit.Server.GetRequests().Count>0,"the call");
			});
		}

		///<summary>Many plans: the service leaves the rows of the old ones out, and the plan that is clicked is asked for by itself.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void RowsThatWereLeftOut_AreAskedFor_WhenThePlanIsClicked() {
			WindowRig.Run(() => {
				string textExpected;
				using(ModuleRig moduleRigWhole=new ModuleRig(isApi:true)) {
					moduleRigWhole.Show(_treatDb.Tina);
					moduleRigWhole.ClickPlan(_treatDb.TreatPlanNumDeclined);
					textExpected=moduleRigWhole.GetText();
				}
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				moduleRig.Practice!.HashSetLeftOut.Add(_treatDb.TreatPlanNumDeclined);
				moduleRig.Show(_treatDb.Tina);
				moduleRig.TakeCalls();
				moduleRig.ClickPlan(_treatDb.TreatPlanNumDeclined);
				moduleRig.WaitUntil(() => moduleRig.GetText()==textExpected,"the rows");
				RecordedRequest recordedRequest=moduleRig.Kit!.Server.GetRequests().Single();
				StringAssert.Contains(recordedRequest.PathAndQuery,"TreatPlanNum="+_treatDb.TreatPlanNumDeclined);
				Assert.AreEqual("reread",recordedRequest.GetHeader("Openpms-Background"));
			});
		}

		///<summary>The plan, the rows, the boxes and the note that is being typed stay, when somebody else changed something.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void BroughtAgain_WhatTheUserHasOnTheScreenStays() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				moduleRig.Show(_treatDb.Tina);
				moduleRig.ClickPlan(_treatDb.TreatPlanNumInactive);
				moduleRig.ClickBox("checkShowDiscount");
				bool isDiscountShown=moduleRig.Box("checkShowDiscount").Checked;
				moduleRig.Grid("gridMain").SetSelected(1,true);
				moduleRig.Note.Text="Half a sentence";
				moduleRig.Module.HasNoteChanged=true;
				int countTold=moduleRig.ListTold.Count;
				JsonNode jsonNodePlan=moduleRig.DictAnswers[(_treatDb.Tina.PatNum,DateTime.Today)]["TreatPlans"]!.AsArray().First(x => (long)x!["TreatPlanNum"]! ==_treatDb.TreatPlanNumInactive)!;
				jsonNodePlan["Heading"]="Option C";
				moduleRig.Practice!.Change();
				ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData> apiScreen=(ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData>)moduleRig.GetField("_apiScreenTreat")!;
				apiScreen.Ask(apiScreen.Question!,isAnew:true);//as an event has it: the user did not ask, so the boxes are not checked by rule as Refresh does
				moduleRig.WaitUntil(() => moduleRig.GetText().Contains("Option C",StringComparison.Ordinal),"the new name");
				moduleRig.WaitShown();
				Assert.AreEqual(_treatDb.TreatPlanNumInactive,moduleRig.Plans[moduleRig.Grid("gridPlans").SelectedIndices.Single()].TreatPlanNum);
				CollectionAssert.AreEqual(new[] { 1 },moduleRig.Grid("gridMain").SelectedIndices);
				Assert.AreEqual(isDiscountShown,moduleRig.Box("checkShowDiscount").Checked);
				Assert.AreEqual("Half a sentence",moduleRig.Note.Text);
				Assert.IsTrue(moduleRig.Module.HasNoteChanged);
				moduleRig.Module.HasNoteChanged=false;//it is not saved here
				Assert.IsTrue(moduleRig.ListTold.Count<=countTold+1,"The other modules are told once at most.");
			},AnswerNo);
		}

		///<summary>A saved plan that didn't go to eClinicalWorks could only be saved once more, which made a second plan: Save TP on a saved plan offers to send it. Without eClinicalWorks it says what it always said.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SaveTP_OnASavedPlan_OffersToSendIt() {
			string Press(bool isEcw) {
				List<string> listMessages=WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:false);
					DataCore.NonQ("UPDATE program SET Enabled="+POut.Bool(isEcw)+" WHERE ProgName='"+ProgramName.eClinicalWorks+"'");
					Programs.RefreshCache();
					OpenPmsDental.Bridges.ECW.AptNum=isEcw ? 1 : 0;
					try {
						moduleRig.Show(_treatDb.Tina);
						moduleRig.ClickPlan(_treatDb.TreatPlanNumDeclined);
						int countPlans=moduleRig.Plans.Count;
						//What was signed since is another PDF.
						TreatPlan treatPlan=moduleRig.Plans.Single(x => x.TreatPlanNum==_treatDb.TreatPlanNumDeclined);
						string content=(string)moduleRig.Call("GetContentOfPlan")!;
						Assert.AreEqual(content,(string)moduleRig.Call("GetContentOfPlan")!);
						treatPlan.Signature="c2FtcGxl";
						Assert.AreNotEqual(content,(string)moduleRig.Call("GetContentOfPlan")!);
						treatPlan.Signature="";
						moduleRig.Call("ToolBarMainCreate_Click");
						Assert.AreEqual(countPlans,moduleRig.Plans.Count);
					}
					finally {
						OpenPmsDental.Bridges.ECW.AptNum=0;
						DataCore.NonQ("UPDATE program SET Enabled=0 WHERE ProgName='"+ProgramName.eClinicalWorks+"'");
						Programs.RefreshCache();
					}
				});
				return string.Join(" | ",listMessages);
			}
			StringAssert.Contains(Press(isEcw:true),"Send it to the other program? If it was sent before, the other program then has it twice.");
			StringAssert.Contains(Press(isEcw:false),"An Active or Inactive TP must be selected before saving a TP.");
		}

		///<summary>TYPED-TEXT: a click on the toolbar does not take the focus from the note: before, the plan was saved without the words typed last.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SaveTP_WhileTheNoteCannotBeSaved_SavesNoPlanWithoutIt() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.SwitchSavesOn();
					moduleRig.Show(_treatDb.Tina);
					moduleRig.ClickPlan(_treatDb.TreatPlanNumInactive);
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=moduleRig.Kit!.Server.FuncRaw;
					moduleRig.Kit.Server.FuncRaw=x => !x.PathAndQuery.EndsWith("/treatplans/"+_treatDb.TreatPlanNumInactive,StringComparison.Ordinal) ? funcRaw?.Invoke(x) : new FakeRawAnswer { Status=503,
						ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
					moduleRig.Note.Text="Half a sentence";
					moduleRig.TakeCalls();
					moduleRig.Call("ToolBarMainCreate_Click");
					Assert.IsFalse(moduleRig.TakeCalls().Any(x => x.StartsWith("POST ",StringComparison.Ordinal)));
					Assert.AreEqual("Half a sentence",moduleRig.Note.Text);
					Assert.IsTrue(moduleRig.Module.HasNoteChanged);
					moduleRig.Module.HasNoteChanged=false;//it is not saved here
				},AnswerNo);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
			}
			StringAssert.Contains(listTold.Single(),"Half a sentence");
			StringAssert.Contains(listTold.Single(),_treatDb.Tina.GetNameLF());
		}

		///<summary>TYPED-TEXT: the program logs the user off, the server takes the note's save and its answer is lost: the note may be in the plan, and the user is told so.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteWhoseAnswerIsLost_AtTheLogOff_IsNotCalledNotSaved() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.SwitchSavesOn();
					moduleRig.Show(_treatDb.Tina);
					moduleRig.ClickPlan(_treatDb.TreatPlanNumInactive);
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=moduleRig.Kit!.Server.FuncRaw;
					moduleRig.Kit.Server.FuncRaw=x => !x.PathAndQuery.EndsWith("/treatplans/"+_treatDb.TreatPlanNumInactive,StringComparison.Ordinal) ? funcRaw?.Invoke(x)
						: new FakeRawAnswer { IsAnswerLost=true };
					moduleRig.Note.Text="Half a sentence";
					PatientNoteL.IsLogOffForced=true;
					moduleRig.Module.UpdateTPNoteIfNeeded();
					moduleRig.Module.HasNoteChanged=false;//it is not saved here
					Assert.AreEqual(0,listTold.Count);
					PatientNoteL.TellWaiting();
				},AnswerNo);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
			StringAssert.Contains(listTold.Single(),"Half a sentence");
			StringAssert.Contains(listTold[0],"The note may have been saved, or not.");
		}

		///<summary>TYPED-TEXT: the program logs the user off while the question stands on the screen: nobody has answered it, and the typed note waits for its user.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteWhoseQuestionALogOffCloses_WaitsForItsUser() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			ChangedElsewhereL.FuncAskOverride=x => {
				PatientNoteL.IsLogOffForced=true;
				return false;
			};
			try {
				WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.SwitchSavesOn();
					moduleRig.Show(_treatDb.Tina);
					moduleRig.ClickPlan(_treatDb.TreatPlanNumInactive);
					JsonObject jsonObjectStored=moduleRig.Kit!.AddDocument(ApiRowTables.Get<TreatPlan>(),ApiOperations.UpdateTreatPlan,
						moduleRig.Plans.First(x => x.TreatPlanNum==_treatDb.TreatPlanNumInactive));
					jsonObjectStored["Note"]="Saved by a colleague.";
					moduleRig.Note.Text="Half a sentence";
					moduleRig.Module.UpdateTPNoteIfNeeded();
					Assert.AreEqual("Saved by a colleague.",(string?)jsonObjectStored["Note"]);
					Assert.AreEqual(0,listTold.Count);
					PatientNoteL.TellWaiting();
				},AnswerNo);
			}
			finally {
				ChangedElsewhereL.FuncAskOverride=null;
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
			StringAssert.Contains(listTold.Single(),"Half a sentence");
			StringAssert.Contains(listTold.Single(),_treatDb.Tina.GetNameLF());
		}

		///<summary>TYPED-TEXT: a colleague's note of the plan comes while another one is typed: before, the save took it for the text that it began from, and wrote over it without the question.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(true)]
		[DataRow(false)]
		public void ANoteThatAColleagueSavedToo_IsAskedAbout_AlsoWhenItIsDrawnAlready(bool isReplaced) {
			List<string> listQuestions=new List<string>();
			ChangedElsewhereL.FuncAskOverride=x => {
				listQuestions.Add(x);
				return isReplaced;
			};
			try {
				WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.SwitchSavesOn();
					moduleRig.Show(_treatDb.Tina);
					moduleRig.ClickPlan(_treatDb.TreatPlanNumInactive);
					JsonObject jsonObjectStored=moduleRig.Kit!.AddDocument(ApiRowTables.Get<TreatPlan>(),ApiOperations.UpdateTreatPlan,
						moduleRig.Plans.First(x => x.TreatPlanNum==_treatDb.TreatPlanNumInactive));
					moduleRig.Note.Text="Half a sentence";
					moduleRig.Module.HasNoteChanged=true;
					jsonObjectStored["Note"]="Saved by a colleague.";
					JsonNode jsonNodePlan=moduleRig.DictAnswers[(_treatDb.Tina.PatNum,DateTime.Today)]["TreatPlans"]!.AsArray().First(x => (long)x!["TreatPlanNum"]! ==_treatDb.TreatPlanNumInactive)!;
					jsonNodePlan["Note"]="Saved by a colleague.";
					jsonNodePlan["Heading"]="Option C";
					moduleRig.Practice!.Change();
					ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData> apiScreen=(ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData>)moduleRig.GetField("_apiScreenTreat")!;
					apiScreen.Ask(apiScreen.Question!,isAnew:true);
					moduleRig.WaitUntil(() => moduleRig.GetText().Contains("Option C",StringComparison.Ordinal),"the colleague's save");
					moduleRig.WaitShown();
					Assert.AreEqual("Half a sentence",moduleRig.Note.Text);
					moduleRig.Module.UpdateTPNoteIfNeeded();
					Assert.AreEqual(isReplaced ? "Half a sentence" : "Saved by a colleague.",moduleRig.Note.Text);
					Assert.AreEqual(isReplaced ? "Half a sentence" : "Saved by a colleague.",(string?)jsonObjectStored["Note"]);
					Assert.IsFalse(moduleRig.Module.HasNoteChanged);
				},AnswerNo);
			}
			finally {
				ChangedElsewhereL.FuncAskOverride=null;
			}
			StringAssert.Contains(listQuestions.Single(),"Half a sentence");
			StringAssert.Contains(listQuestions.Single(),"Saved by a colleague.");
		}

		[TestMethod]
		[Timeout(180000)]
		public void ThePopUps_ComeWithThePatient() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Module.ModuleSelected(_treatDb.Dave.PatNum);
				Assert.IsTrue(moduleRig.Module.IsBringingPopups(_treatDb.Dave.PatNum));
				Assert.IsFalse(moduleRig.Module.IsBringingPopups(_treatDb.Tina.PatNum));
				List<string> listShown=new List<string>();
				moduleRig.Module.WhenPopupsHere(x => listShown.AddRange(x.Select(y => y.Description)));
				Assert.AreEqual(0,listShown.Count);
				moduleRig.WaitShown();
				CollectionAssert.AreEqual(new[] { "Sample pop-up" },listShown);
			});
		}

		///<summary>The answer says that the plans are behind the procedures: they are stored once, and the refresh after it does not try again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void PlansBehindTheirProcedures_AreBroughtInStep_Once() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				JsonObject jsonObject=moduleRig.DictAnswers[(_treatDb.Tina.PatNum,DateTime.Today)];
				jsonObject["IsInStep"]=false;
				moduleRig.Kit!.Lists.Serve(ApiOperations.SynchronizeTreatPlans,call => new JsonObject { ["Changed"]=false,["ActiveTreatPlanNum"]=_treatDb.TreatPlanNumActive,["UnassignedTreatPlanNum"]=null,
					["EstimatesProblem"]="the carrier is missing" });
				moduleRig.Show(_treatDb.Tina);
				moduleRig.WaitUntil(() => moduleRig.Kit.Server.GetRequests().Any(x => x.Method=="POST"),"the save");
				moduleRig.Pump(300);
				JsonObject body=moduleRig.Kit.GetBody();
				Assert.AreEqual(_treatDb.Tina.PatNum,(long)body["PatNum"]!);
				Assert.IsTrue((bool)body["StoreEstimates"]!);
				StringAssert.Contains(moduleRig.Grid("gridPlans").Title,"the carrier is missing");
				moduleRig.Module.RefreshTreatAnew();
				moduleRig.WaitShown();
				moduleRig.Pump(300);
				Assert.AreEqual(1,moduleRig.Kit.Server.GetRequests().Count(x => x.Method=="POST"),"Once, though it did not help.");
				//Of another day nothing is stored
				moduleRig.Show(_treatDb.Dave);
				moduleRig.TakeCalls();
				moduleRig.DictAnswers[(_treatDb.Tina.PatNum,_dateLater)]["IsInStep"]=false;
				moduleRig.Show(_treatDb.Tina,_dateLater);
				moduleRig.Pump(300);
				Assert.IsFalse(moduleRig.TakeCalls().Exists(x => x.StartsWith("POST",StringComparison.Ordinal)));
			});
		}

		///<summary>Delete works with the rows that the module has: the question and the versions come from the answer, and the database is not asked. One that was completed elsewhere is said, and the module
		///is shown as it is stored now.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void DeletingTheMarkedProcedures_TakesTheVersionsOfTheRows() {
			List<string> listTexts=new List<string>();
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				List<JsonObject> listRows=moduleRig.DictAnswers[(_treatDb.Tina.PatNum,DateTime.Today)]["TreatPlans"]!.AsArray().Select(x => x!.AsObject()).Where(x => x["Rows"]!=null)
					.SelectMany(x => x["Rows"]!.AsArray()).Select(x => x!.AsObject()).ToList();
				foreach(JsonObject jsonObjectRow in listRows) {
					jsonObjectRow["ETag"]="\"v"+((long)jsonObjectRow["ProcNum"]!).ToString(CultureInfo.InvariantCulture)+"\"";
				}
				moduleRig.Kit!.Lists.Serve(ApiOperations.DeleteProcedures,call => {
					moduleRig.Practice!.Change();
					return new JsonObject { ["Deleted"]=call.Body["ProcNums"]!.DeepClone(),["AptNumsDeleted"]=new JsonArray(),["Skipped"]=new JsonArray() };
				});
				ProcedureSaves.ActionRefreshMultiVisitsOverride=() => { };
				try {
					moduleRig.Show(_treatDb.Tina);
					moduleRig.ClickPlan(_treatDb.TreatPlanNumActive);
					List<long> listProcNums=moduleRig.Grid("gridMain").ListGridRows.Select(x => x.Tag).OfType<ProcTP>().Select(x => x.ProcNumOrig).Take(2).ToList();
					void Mark() {
						GridOD gridMain=moduleRig.Grid("gridMain");
						gridMain.SetAll(false);
						for(int i=0;i<gridMain.ListGridRows.Count;i++) {
							if(gridMain.ListGridRows[i].Tag is ProcTP procTP && listProcNums.Contains(procTP.ProcNumOrig)) {
								gridMain.SetSelected(i,true);
							}
						}
						Assert.AreEqual(2,gridMain.SelectedIndices.Length);
					}
					Mark();
					moduleRig.TakeCalls();
					int countDraws=(int)moduleRig.GetField("_countTreatDraws")!;
					Assert.AreEqual("",string.Join("\n",Watch(() => moduleRig.Call("DeleteSelectedProcs"))));
					Assert.AreEqual(1,listTexts.Count,string.Join("\n",listTexts));
					StringAssert.Contains(listTexts[0],"Delete 2 procedures from the treatment plan?");
					JsonObject body=moduleRig.Kit.GetBody();
					CollectionAssert.AreEquivalent(listProcNums,body["ProcNums"]!.AsArray().Select(x => (long)x!).ToList());
					CollectionAssert.AreEquivalent(listProcNums.Select(x => "\"v"+x.ToString(CultureInfo.InvariantCulture)+"\"").ToList(),body["ETags"]!.AsObject().Select(x => (string)x.Value!).ToList());
					moduleRig.WaitUntil(() => (int)moduleRig.GetField("_countTreatDraws")!>countDraws,"the module anew");
					moduleRig.WaitShown();
					List<string> listCalls=moduleRig.TakeCalls();
					Assert.AreEqual("POST /procedurelogs/Remove",string.Join("\n",listCalls.Where(x => x!=Path_(_treatDb.Tina))),"No procedure is read.");
					Assert.IsTrue(listCalls.Count<=2,"The module comes with the save, or once.");
					//Completed elsewhere meanwhile
					listTexts.Clear();
					Mark();
					moduleRig.Practice!.Change();
					foreach(Procedure procedure in Procedures.GetManyProc(listProcNums,false)) {
						procedure.ProcStatus=ProcStat.C;
						moduleRig.Kit.Lists.Documents[ProceduresApiKit.PathOf(procedure.ProcNum)]=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),procedure);
					}
					moduleRig.Kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(412,"changed","Procedures changed since you read them",x => x["ProcNums"]=new JsonArray(JsonValue.Create(listProcNums[0])));
					moduleRig.Call("DeleteSelectedProcs");
					moduleRig.WaitUntil(() => moduleRig.Kit.Server.GetRequests().Any(x => x.PathAndQuery.Contains("/treatplanmodules/",StringComparison.Ordinal)),"the module anew");
					moduleRig.WaitShown();
					Assert.AreEqual(2,listTexts.Count,string.Join("\n",listTexts));
					StringAssert.Contains(listTexts[1],"These procedures were changed on another computer. Nothing was saved. Look at them again:");
				}
				finally {
					ProcedureSaves.ActionRefreshMultiVisitsOverride=null;
				}
			},form => {
				listTexts.Add(string.Join(" ",form.Controls.Cast<Control>().Select(x => x.Text)));
				System.Windows.Forms.Button? button=form.Controls.OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text=="&Yes");
				button?.BeginInvoke(new Action(() => button.PerformClick()));
				return button!=null;//any other is closed
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void RefreshingWhatIsShown_CostsNoCall_AndLeavingAndComingBackIsAnOpening() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				moduleRig.Show(_treatDb.Dave);
				moduleRig.TakeCalls();
				moduleRig.Show(_treatDb.Dave);
				Assert.AreEqual(0,moduleRig.TakeCalls().Count);
				moduleRig.Module.ModuleUnselected();
				Assert.IsNull(moduleRig.Shown);
				Assert.AreEqual(0,moduleRig.Grid("gridMain").ListGridRows.Count);
				moduleRig.Show(_treatDb.Dave);
				Assert.AreEqual("",moduleRig.Kit!.Server.GetRequests().Single().GetHeader("Openpms-Background"));
				moduleRig.Module.ModuleSelected(0);
				moduleRig.Pump(300);
				Assert.IsNull(moduleRig.Shown);
				Assert.IsFalse(moduleRig.Notice!.Visible);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADeletedPatient_IsSaidAndNotShown_AndAnArchivedOneThatIsRefused_LeavesNobody() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_treatDb.Tina);
				moduleRig.ListTold.Clear();
				moduleRig.Module.ModuleSelected(_treatDb.Gone.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsNull(moduleRig.Shown);
				Assert.IsFalse(moduleRig.Notice!.Visible);
				moduleRig.ListTold.Clear();
				moduleRig.Practice!.CodeRefusal="patient_archived";
				moduleRig.Module.ModuleSelected(_treatDb.Dave.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsFalse(moduleRig.Notice.Visible);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"has been deleted by another workstation");
		}

		[DataTestMethod]
		[DataRow("Summary")]
		[DataRow("PreAuths")]
		[DataRow("PopUps")]
		[Timeout(180000)]
		public void APartThatIsMissing_IsNotShownAsEmpty(string part) {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_treatDb.Dave);
				moduleRig.Practice!.PartMissing=part;
				moduleRig.Module.ModuleSelected(_treatDb.Tina.PatNum);
				moduleRig.WaitUntil(() => moduleRig.Notice!.Text.StartsWith("The treatment plans cannot be shown now.",StringComparison.Ordinal),"the reason");
			});
		}
		#endregion Asking and showing
	}
}
