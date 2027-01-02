// READS-RD6 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-RD6.md, part 1): the Account module itself, with a scratch database and the stand-in of the API: an account looks the same, cell by cell,
// read from either; no question goes to the database; while an account is on the way nothing can be done with the one before; what somebody is at stays where it is when a change arrives. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.PatientsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AccountModuleWindowTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static AccountDb _accountDb=null!;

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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsAccount").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			_accountDb=AccountDb.Fill();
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
		}
		#endregion The practice

		#region The rig
		///<summary>The module in a window far off the screen, with both ways to read.</summary>
		private sealed class ModuleRig:IDisposable {
			public readonly Form Window=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(1500,900) };
			private readonly bool _isApi;
			private readonly Dictionary<long,AccountFacts> _dictFacts=new Dictionary<long,AccountFacts>();
			private readonly ApiEventStream? _apiEventStream;
			public readonly ControlAccount Module=new ControlAccount { Dock=DockStyle.Fill };
			public readonly PatientsKit? Kit;
			public readonly AccountFactsPractice? Practice;
			///<summary>What the module told the main window, in order.</summary>
			public readonly List<string> ListTold=new List<string>();
			///<summary>What went wrong on any thread, for the message of a test that waits in vain.</summary>
			private readonly System.Collections.Concurrent.ConcurrentQueue<string> _queueProblems=new System.Collections.Concurrent.ConcurrentQueue<string>();

			private void NoteProblem(object? sender,System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e) {
				string trace=e.Exception.StackTrace??"";
				if(_queueProblems.Count<12 && trace.Contains("OpenPms",StringComparison.Ordinal)) {
					_queueProblems.Enqueue(e.Exception.GetType().Name+": "+e.Exception.Message+" "+trace.Split('\n')[0].Trim());
				}
			}

			public ModuleRig(bool isApi) {
				_isApi=isApi;
				ScratchDb.Connect(_dbName);
				if(isApi) {
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					foreach(B.Patient patient in new[] { _accountDb.Anna,_accountDb.Ben,_accountDb.Olga }) {
						_dictFacts[patient.PatNum]=AccountDb.GetFacts(patient);
					}
					Kit=new PatientsKit();
					Practice=new AccountFactsPractice(Kit.Server) { FuncGetFacts=x => _dictFacts.GetValueOrDefault(x) };
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Ledger;
				}
				AppDomain.CurrentDomain.FirstChanceException+=NoteProblem;
				ApiRouting.FuncIsRoutedOverride=x => false;
				B.Security.CurUser=null;//the kit's is not in the database
				B.Cache.Refresh(B.InvalidType.Security);
				B.Security.CurUser=B.Userods.GetFirstOrDefault(x => !x.IsHidden);
				B.GlobalFormOpenDental.EventPatientSelected+=PatientSelected;
				Module.ModuleRefreshed+=(sender,patNum) => ListTold.Add("refreshed "+GetName(patNum));
				Window.Controls.Add(Module);
				Window.Show();
				Module.InitializeOnStartup();
			}

			private static string GetName(long patNum) {
				return patNum==0 ? "nobody" : new[] { _accountDb.Anna,_accountDb.Ben,_accountDb.Olga }.First(x => x.PatNum==patNum).FName;
			}

			private void PatientSelected(object? sender,B.PatientSelectedEventArgs e) {
				ListTold.Add("selected "+GetName(e.Patient_.PatNum));
			}

			public AccountFacts FactsOf(B.Patient patient) => _dictFacts[patient.PatNum];

			public object? GetField(string field) => typeof(ControlAccount).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.GetValue(Module);

			public object? Call(string method,params object?[] arrayArguments) {
				return typeof(ControlAccount).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.Invoke(Module,arrayArguments);
			}

			public B.Patient? Shown => (B.Patient?)GetField("_patient");
			public ScreenNoticePanel? Notice => (ScreenNoticePanel?)GetField("_screenNoticePanel");
			public AccountModuleScreen? Screen => (AccountModuleScreen?)GetField("_apiScreenAccount");
			public GridOD Grid(string name) => (GridOD)GetField(name)!;
			public ODtextBox Note => (ODtextBox)GetField("textFinNote")!;

			public void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(15);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what+"\n"+Notice?.Text+"\n"+string.Join("\n",_queueProblems));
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
					WaitUntil(() => Screen?.State==ScreenLoadState.Shown && !(bool)GetField("_isAfterAsked")!,"the account");
				}
				Pump(50);
			}

			public void Show(B.Patient patient,bool isSelectingFamily=false) {
				typeof(ControlAccount).GetMethod("ModuleSelected",BindingFlags.Instance|BindingFlags.NonPublic,new[] { typeof(long),typeof(bool) })!.Invoke(Module,new object[] { patient.PatNum,isSelectingFamily });
				WaitShown();
			}

			///<summary>Somebody else enters an adjustment, and the event of it arrives.</summary>
			public void SomebodyAdds(B.Patient patient,decimal charge,int daysAgo) {
				AccountFacts accountFacts=FactsOf(patient);
				lock(accountFacts) {
					accountFacts.Entries.Add(new AccountEntry { Type="Adjustment",PatNum=patient.PatNum,ProvNum=_accountDb.ProvNum,Date=DateOnly.FromDateTime(DateTime.Today.AddDays(-daysAgo)),Charge=charge,
						Adjustment=new AccountEntryAdjustment { AdjNum=900000+accountFacts.Entries.Count,AdjType=_accountDb.AdjType } });
					accountFacts.Entries=accountFacts.Entries.OrderBy(x => x.Date).ToList();
				}
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice!.Change(),Type="adjustment.created",PatNum=patient.PatNum };
				if(_apiEventStream!.History.Add(apiEvent,out _)) {
					(Screen!.Saved as IApiEventFollower)?.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
				}
			}

			///<summary>Everything the module shows, line by line.</summary>
			public string GetText() {
				List<string> listLines=new List<string>();
				foreach(FieldInfo fieldInfo in typeof(ControlAccount).GetFields(BindingFlags.Instance|BindingFlags.NonPublic).OrderBy(x => x.Name,StringComparer.Ordinal)) {
					object? value=fieldInfo.GetValue(Module);
					if(value is GridOD gridOD) {
						listLines.Add("== "+fieldInfo.Name+" "+gridOD.Title+": "+string.Join(" | ",gridOD.Columns.Select(x => x.Heading)));
						listLines.AddRange(gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text+(y.Bold==B.YN.Yes ? " (bold)" : "")+(y.ColorText.IsEmpty ? "" : " ("+y.ColorText.ToArgb()+")")))));
						listLines.Add("selected: "+string.Join(",",gridOD.SelectedIndices));
					}
					else if(value is TextBoxBase || value is Label || value is System.Windows.Forms.GroupBox || value is OpenPmsDental.UI.GroupBox) {
						Control control=(Control)value;
						listLines.Add(fieldInfo.Name+(control.Enabled ? "" : " (off)")+": "+control.Text);
					}
				}
				listLines.Add("== toolbar: "+string.Join(" | ",((ToolBarOD)GetField("ToolBarMain")!).Buttons.Cast<ODToolBarButton>().Select(x => x.Text+(x.Enabled ? "" : " (off)"))));
				return string.Join("\n",listLines);
			}

			public Bitmap Draw() {
				Bitmap bitmap=new Bitmap(Module.Width,Module.Height);
				Module.DrawToBitmap(bitmap,new Rectangle(Point.Empty,Module.Size));
				return bitmap;
			}

			///<summary>What was asked for since the last time, with what each question has besides the parts.</summary>
			public List<string> TakeCalls() {
				List<string> listCalls=Kit!.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Split('?')[0].Substring("/api/v1".Length)).ToList();
				Kit.Server.ClearRequests();
				return listCalls;
			}

			public void Dispose() {
				AppDomain.CurrentDomain.FirstChanceException-=NoteProblem;
				B.GlobalFormOpenDental.EventPatientSelected-=PatientSelected;
				Window.Dispose();
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				Kit?.Dispose();
				ApiRouting.FuncIsRoutedOverride=null;
			}
		}

		///<summary>As when everything the account shows is saved through the API: a change is told by it.</summary>
		private static void SaveThroughApi() {
			ApiRouting.FuncIsRoutedOverride=x => true;
		}
		#endregion The rig

		#region Both ways
		[TestMethod]
		[Timeout(240000)]
		public void AnAccount_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				(B.Patient patient,bool isFamily)[] arrayAsked=new[] { (_accountDb.Anna,false),(_accountDb.Ben,false),(_accountDb.Anna,true),(_accountDb.Olga,false) };
				List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.Show(_accountDb.Olga);
					foreach((B.Patient patient,bool isFamily) in arrayAsked) {
						moduleRig.Show(patient,isFamily);
						arrayTexts[isApi ? 1 : 0].Add(moduleRig.GetText());
					}
				}
				for(int i=0;i<arrayAsked.Length;i++) {
					Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i],arrayAsked[i].patient.FName);
				}
				//That it is no comparison of nothing
				foreach(string text in new[] { "Synthetic adjustment","Courtesy","Sample payment note","Sample call","Sample family note","Sample urgent note","Entire Family" }) {
					StringAssert.Contains(arrayTexts[1][0],text);
				}
			});
		}

		///<summary>A colleague deletes an adjustment that the account still shows: Invoice and Payment stopped with an error. They say so, and the account is read again.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void AnAdjustmentDeletedElsewhere_InvoiceAndPaymentSaySo_AndTheAccountIsReadAgain() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				foreach(bool isInvoice in new[] { true,false }) {
					B.Adjustment adjustment=new B.Adjustment { PatNum=_accountDb.Anna.PatNum,ProvNum=_accountDb.ProvNum,AdjType=_accountDb.AdjType,AdjAmt=12.34,AdjDate=DateTime.Today,ProcDate=DateTime.Today,DateEntry=DateTime.Today,AdjNote="Gone soon" };
					adjustment.AdjNum=B.Crud.AdjustmentCrud.Insert(adjustment);
					moduleRig.Show(_accountDb.Anna);
					System.Data.DataTable table=((System.Data.DataSet)moduleRig.GetField("_dataSetMain")!).Tables["account"]!;
					int index=table.Rows.Cast<System.Data.DataRow>().ToList().FindIndex(x => x["AdjNum"].ToString()==adjustment.AdjNum.ToString());
					Assert.IsTrue(index>=0);
					B.Crud.AdjustmentCrud.Delete(adjustment.AdjNum);
					moduleRig.Grid("gridAccount").SetAll(false);
					moduleRig.Grid("gridAccount").SetSelected(index,true);
					if(isInvoice) {
						moduleRig.Call("menuItemInvoice_Click",null,EventArgs.Empty);
					}
					else {
						moduleRig.Call("toolBarButPay_Click",0d,false,false,false,false);
					}
					moduleRig.WaitShown();
					table=((System.Data.DataSet)moduleRig.GetField("_dataSetMain")!).Tables["account"]!;
					Assert.IsFalse(table.Rows.Cast<System.Data.DataRow>().Any(x => x["AdjNum"].ToString()==adjustment.AdjNum.ToString()),"read again");
				}
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages.All(x => x.Contains("was deleted meanwhile")),string.Join(" | ",listMessages));
		}

		///<summary>A payment plan's charge that is still in the account's list is deleted elsewhere: Edit Charge ended the program. It says so, and the account is read again.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APayPlanChargeDeletedElsewhere_EditSaysSo_AndTheAccountIsReadAgain() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_accountDb.Anna);
				System.Data.DataTable table=((System.Data.DataSet)moduleRig.GetField("_dataSetMain")!).Tables["account"]!;
				Assert.IsTrue(table.Rows.Count>0);
				table.Rows[0]["PayPlanChargeNum"]="987654";//no such charge
				moduleRig.Grid("gridAccount").SetAll(false);
				moduleRig.Grid("gridAccount").SetSelected(0,true);
				moduleRig.Call("menuItemEditPayPlanCharge_Click",null,EventArgs.Empty);
				moduleRig.WaitShown();
				table=((System.Data.DataSet)moduleRig.GetField("_dataSetMain")!).Tables["account"]!;
				Assert.IsFalse(table.Rows.Cast<System.Data.DataRow>().Any(x => x["PayPlanChargeNum"].ToString()=="987654"),"read again");
			});
			StringAssert.Contains(listMessages.Single(),"This payment plan charge no longer exists.");
		}

		///<summary>What Limited Statement Select chooses from: two families, one page after the other, with the notes that the practice's statements have.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void TheEntriesForALimitedStatement_AreTheSame_InOneQuestionForEachFamily() {
			string[] arrayColumns=new[] { "PatNum","patient","DateTime","description","ProcCode","charges","credits","prov","AbbrDesc","signed","ToothNum","colorText","ClinicNum","AdjNum","ProcNum","PayNum","ClaimNum",
				"ClaimPaymentNum","procsOnObj","adjustsOnObj","paymentsOnObj" };
			WindowRig.Run(() => {
				foreach(bool isWithNotes in new[] { false,true }) {
					List<string>[] arrayRows=new List<string>[2];
					foreach(bool isApi in new[] { false,true }) {
						using ModuleRig moduleRig=new ModuleRig(isApi);
						foreach(B.PrefName prefName in new[] { B.PrefName.StatementShowNotes,B.PrefName.StatementShowAdjNotes }) {
							B.Prefs.UpdateBoolNoCache(prefName,isWithNotes);
						}
						B.Cache.Refresh(B.InvalidType.Prefs);
						List<B.Patient> listPatients=new List<B.Patient> { _accountDb.Anna,_accountDb.Ben,_accountDb.Olga };
						System.Data.DataTable table;
						if(isApi) {
							moduleRig.Practice!.CountInPage=25;
							moduleRig.TakeCalls();
							table=AccountModuleReads.ReadEntriesForStatement(listPatients);
							Assert.AreEqual(4,moduleRig.TakeCalls().Count,"Olga's 60 entries are three pages.");
						}
						else {
							table=B.AccountModules.GetSuperFamAccount(new B.Statement { StatementType=B.StmtType.NotSet,IsNew=true,PatNum=_accountDb.Anna.PatNum,DateRangeTo=DateTime.Today,
								LimitedCustomFamily=B.EnumLimitedCustomFamily.Family },isComputeAging:false,doIncludePatLName:true,listPatients:listPatients).Tables["account"]!;
						}
						arrayRows[isApi ? 1 : 0]=table.Rows.Cast<System.Data.DataRow>().Select(x => string.Join("|",arrayColumns.Select(y => x[y]))).ToList();
					}
					CollectionAssert.AreEqual(arrayRows[0],arrayRows[1],"Database:\n"+string.Join("\n",arrayRows[0].Take(6))+"\nAPI:\n"+string.Join("\n",arrayRows[1].Take(6)));
					Assert.AreEqual(64,arrayRows[1].Count);
					Assert.AreEqual(isWithNotes,arrayRows[1].Exists(x => x.Contains("Sample payment note")));
					Assert.AreEqual(isWithNotes,arrayRows[1].Exists(x => x.Contains("Courtesy")));
				}
			});
		}

		///<summary>The module's answer has the ortho cases of the patient alone; what somebody else in the family owes says it of theirs.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AProcedureOfAnOrthoCase_IsKnownOfEverybodyInTheFamily() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				foreach((B.Patient patient,long procNum) in new[] { (_accountDb.Anna,701L),(_accountDb.Ben,702L),(_accountDb.Ben,703L) }) {
					moduleRig.FactsOf(_accountDb.Anna).Entries.Add(new AccountEntry { Type="Procedure",PatNum=patient.PatNum,ProvNum=_accountDb.ProvNum,Date=DateOnly.FromDateTime(DateTime.Today),Charge=10,
						Procedure=new AccountEntryProcedure { ProcNum=procNum,CodeNum=B.ProcedureCodes.GetListDeep()[0].CodeNum } });
				}
				List<long> listPatNumsAsked=new List<long>();
				moduleRig.Practice!.FuncGetCharges=patNum => {
					listPatNumsAsked.Add(patNum);
					return new AccountCharges { PatNum=patNum,Scope="Patient",Covers=new Covers { PatNums=new List<long> { patNum } },Charges=new[] { 701L,702L,703L }.Select(x => new AccountCharge { Type="Procedure",ProcNum=x,PatNum=patNum,
						Date=DateOnly.FromDateTime(DateTime.Today),Procedure=new AccountChargeProcedure { ProcStatus="C",IsOrthoLinked=x==703 } }).ToList() };
				};
				moduleRig.Show(_accountDb.Anna,isSelectingFamily:true);
				bool IsLinked(params long[] arrayProcNums) {
					object?[] arrayArguments={ arrayProcNums.ToList(),false };
					Assert.IsTrue((bool)moduleRig.Call("TryGetOrthoLinked",arrayArguments)!);
					return (bool)arrayArguments[1]!;
				}
				Assert.IsFalse(IsLinked(702));
				Assert.IsTrue(IsLinked(701,703));
				Assert.IsTrue(listPatNumsAsked.Contains(_accountDb.Ben.PatNum));
			});
		}

		///<summary>What the window's thread asks the database for one account.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAccountFromTheApi_AsksTheDatabaseNothing() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_accountDb.Olga);//what is read once per start is read
				moduleRig.Show(_accountDb.Ben);
				List<string> listCommands=new List<string>();
				QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
				queryMonitor.Fired+=e => {
					if(e.Tag is DbQueryObj dbQueryObj) {
						lock(listCommands) {
							listCommands.Add(dbQueryObj.Command);
						}
					}
				};
				QueryMonitor.Monitor=queryMonitor;
				try {
					moduleRig.Show(_accountDb.Anna);
				}
				finally {
					QueryMonitor.Monitor=null;//this thread's own
				}
				Assert.AreEqual("",string.Join("\n",listCommands));
			});
		}
		#endregion Both ways

		#region Asking and showing
		///<summary>The box for the inactive ones, ticked while the next patient is on the way, showed the ortho cases of the one before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void OrthoCases_OfThePatientBefore_AreNotShown_WhileTheNextOneIsOnTheWay() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_accountDb.Anna);
				void SetField(string name,object? value) => typeof(ControlAccount).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(moduleRig.Module,value);
				SetField("_listOrthoCases",new List<B.OrthoCase> { new B.OrthoCase { OrthoCaseNum=987654,PatNum=_accountDb.Anna.PatNum,IsActive=true } });
				SetField("_patient",null);
				moduleRig.Call("RefreshOrthoCasesGridRows");//as the box for the inactive ones does
				Assert.AreEqual(0,moduleRig.Grid("gridOrthoCases").ListGridRows.Count);
			});
		}

		///<summary>READS-HELD: the click that chose the patient, or a key right after it, can still end on what is drawn of the one before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACommandWhileAPatientIsOnTheWay_DoesNothing() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_accountDb.Anna);
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				moduleRig.Module.ModuleSelected(_accountDb.Olga.PatNum);
				Assert.IsTrue(moduleRig.Module.IsHoldingCommands);
				moduleRig.TakeCalls();
				Assert.IsTrue(HeldCommandsTests.Press(moduleRig.Module)>0);
				Assert.IsTrue(moduleRig.Module.IsHoldingCommands,"Nobody is shown yet, and nobody else was chosen.");
				Assert.AreEqual("",string.Join(", ",moduleRig.TakeCalls().Where(x => !x.Contains(_accountDb.Olga.PatNum.ToString(),StringComparison.Ordinal))));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Module.IsHoldingCommands);
				Assert.AreEqual(_accountDb.Olga.PatNum,moduleRig.Shown!.PatNum);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
		}

		///<summary>A statement or a payment waits for the family's aging. It was asked for one patient, and must not open for the next one.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACommandThatWaitedForTheAging_IsNotDoneForAnotherPatient() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_accountDb.Anna);
				int countDone=0;
				Action action=() => countDone++;
				System.Threading.Tasks.TaskCompletionSource<List<B.AccountAgingFigures>> taskCompletionSource=new System.Threading.Tasks.TaskCompletionSource<List<B.AccountAgingFigures>>();
				moduleRig.Call("RunAfterAgingAsync",taskCompletionSource.Task,-1L,action,_accountDb.Anna.PatNum);
				taskCompletionSource.SetResult(new List<B.AccountAgingFigures>());
				moduleRig.WaitUntil(() => countDone==1,"the command, for the same patient");
				taskCompletionSource=new System.Threading.Tasks.TaskCompletionSource<List<B.AccountAgingFigures>>();
				moduleRig.Call("RunAfterAgingAsync",taskCompletionSource.Task,-1L,action,_accountDb.Anna.PatNum);
				moduleRig.Show(_accountDb.Olga);
				taskCompletionSource.SetResult(new List<B.AccountAgingFigures>());
				moduleRig.Pump(300);
				Assert.AreEqual(1,countDone);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhileAnAccountIsOnTheWay_NothingWorksOnTheOneBefore_AndTheWindowDoesNotWait() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_accountDb.Anna);
				ModulePictures.Save(moduleRig.Window,"account-shown");
				moduleRig.ListTold.Clear();
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				moduleRig.Module.ModuleSelected(_accountDb.Olga.PatNum);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000,"It does not wait for the answer: "+stopwatch.ElapsedMilliseconds);
				Assert.IsNull(moduleRig.Shown,"No command has the patient before any more.");
				Assert.AreEqual(ScreenLoadNoticeKind.Waiting,moduleRig.Notice!.Kind);
				Assert.IsTrue(moduleRig.Notice.Visible);
				Assert.AreEqual(moduleRig.Module.ClientRectangle,moduleRig.Notice.Bounds,"Every click ends on it.");
				Assert.IsTrue(moduleRig.Grid("gridAccount").ListGridRows.Count>0,"The old content stays for the moment.");
				moduleRig.Pump(700);
				Assert.AreEqual(ScreenLoadNoticeKind.Loading,moduleRig.Notice.Kind);
				ModulePictures.Save(moduleRig.Window,"account-loading");
				Assert.AreEqual(0,moduleRig.Grid("gridAccount").ListGridRows.Count);
				Assert.IsFalse(moduleRig.GetText().Contains("Sample",StringComparison.Ordinal),moduleRig.GetText());
				Assert.AreEqual(0,moduleRig.ListTold.Count,string.Join(", ",moduleRig.ListTold));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Notice.Visible);
				Assert.AreEqual(_accountDb.Olga.PatNum,moduleRig.Shown!.PatNum);
				CollectionAssert.AreEqual(new[] { "refreshed Olga" },moduleRig.ListTold);
				//No answer at all
				moduleRig.Practice.HoldReads=null;
				moduleRig.Practice.IsDown=true;
				moduleRig.Module.ModuleSelected(_accountDb.Anna.PatNum);
				moduleRig.WaitUntil(() => moduleRig.Notice.Text.StartsWith("The account cannot be shown now.",StringComparison.Ordinal),"the reason");
				ModulePictures.Save(moduleRig.Window,"account-no-answer");
				Assert.AreEqual(0,moduleRig.Grid("gridAccount").ListGridRows.Count);
				moduleRig.Practice.IsDown=false;
				moduleRig.WaitShown();
				Assert.AreEqual(_accountDb.Anna.PatNum,moduleRig.Shown!.PatNum);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void SomebodyChosenInTheModule_IsLoadedFirst_AndThenToldToTheMainWindow() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_accountDb.Anna);
				moduleRig.TakeCalls();
				moduleRig.ListTold.Clear();
				GridOD gridOD=moduleRig.Grid("gridAcctPat");
				int row=gridOD.ListGridRows.FindIndex(x => x.Tag is B.Patient patient && patient.PatNum==_accountDb.Ben.PatNum);
				gridOD.SetAll(false);
				gridOD.SetSelected(row,true);
				moduleRig.Call("gridAcctPat_CellClick",gridOD,new ODGridClickEventArgs(0,row,MouseButtons.Left));
				Assert.AreEqual(0,moduleRig.ListTold.Count);
				moduleRig.WaitShown();
				CollectionAssert.AreEqual(new[] { "selected Ben","refreshed Ben" },moduleRig.ListTold);
				CollectionAssert.AreEqual(new[] { "GET /accountmodules/"+_accountDb.Ben.PatNum },moduleRig.TakeCalls());
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void RefreshingWhatIsShown_CostsNoCall_TheButtonAsks_AndLeavingAndComingBackIsAnOpening() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				Assert.IsTrue(moduleRig.Module.IsFollowingApi);
				moduleRig.Show(_accountDb.Anna);
				moduleRig.TakeCalls();
				moduleRig.Show(_accountDb.Anna);
				Assert.AreEqual(0,moduleRig.TakeCalls().Count);
				moduleRig.Call("butRefresh_Click",null,EventArgs.Empty);
				moduleRig.WaitShown();
				Assert.AreEqual(1,moduleRig.TakeCalls().Count);
				moduleRig.Module.ModuleUnselected();
				Assert.IsNull(moduleRig.Shown);
				Assert.AreEqual(0,moduleRig.Grid("gridAccount").ListGridRows.Count);
				moduleRig.Show(_accountDb.Anna);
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
				moduleRig.Show(_accountDb.Anna);
				moduleRig.ListTold.Clear();
				moduleRig.FactsOf(_accountDb.Ben).Members.First(x => x.PatNum==_accountDb.Ben.PatNum).PatStatus=B.PatientStatus.Deleted;
				moduleRig.Module.ModuleSelected(_accountDb.Ben.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsNull(moduleRig.Shown);
				Assert.IsFalse(moduleRig.Notice!.Visible);
				moduleRig.ListTold.Clear();
				moduleRig.Practice!.CodeRefusal="patient_archived";
				moduleRig.Module.ModuleSelected(_accountDb.Olga.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsFalse(moduleRig.Notice.Visible);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"has been deleted by another workstation");
		}

		[TestMethod]
		[Timeout(180000)]
		public void ThePopUps_ComeWithTheAccount() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Module.ModuleSelected(_accountDb.Anna.PatNum);
				Assert.IsTrue(moduleRig.Module.IsBringingPopups(_accountDb.Anna.PatNum));
				Assert.IsFalse(moduleRig.Module.IsBringingPopups(_accountDb.Ben.PatNum));
				List<string> listShown=new List<string>();
				moduleRig.Module.WhenPopupsHere(x => listShown.AddRange(x.Select(y => y.Description)));
				Assert.AreEqual(0,listShown.Count);
				moduleRig.WaitShown();
				CollectionAssert.AreEqual(new[] { "Sample pop-up" },listShown);
			});
		}
		#endregion Asking and showing

		#region While somebody is at work
		[TestMethod]
		[Timeout(180000)]
		public void AChangeMadeElsewhere_Arrives_AndTheTypedNote_TheSelection_AndThePlace_Stay() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				moduleRig.Show(_accountDb.Olga);
				GridOD gridOD=moduleRig.Grid("gridAccount");
				gridOD.SetAll(false);
				gridOD.SetSelected(20,true);
				gridOD.ScrollValue=gridOD.ListGridRows[18].State.YPos+3;
				string textSelected=string.Join("|",gridOD.ListGridRows[20].Cells.Select(x => x.Text));
				moduleRig.Note.Text="Half a sentence";
				moduleRig.SomebodyAdds(_accountDb.Olga,777,daysAgo:200);//before all the others
				moduleRig.WaitUntil(() => gridOD.ListGridRows.Count==61,"the change");
				CollectionAssert.AreEqual(new[] { 21 },gridOD.SelectedIndices);
				Assert.AreEqual(textSelected.Split('|')[0],gridOD.ListGridRows[21].Cells[0].Text);
				Assert.AreEqual(gridOD.ListGridRows[19].State.YPos+3,gridOD.ScrollValue);
				Assert.AreEqual("Half a sentence",moduleRig.Note.Text);
				Assert.IsTrue((bool)moduleRig.GetField("IsFinNoteChanged")!,"It is still to be saved.");
				//At the end, the newest stays in sight
				gridOD.ScrollToEnd();
				moduleRig.SomebodyAdds(_accountDb.Olga,888,daysAgo:0);
				moduleRig.WaitUntil(() => gridOD.ListGridRows.Count==62,"the second change");
				int scrollValue=gridOD.ScrollValue;
				gridOD.ScrollToEnd();
				Assert.AreEqual(gridOD.ScrollValue,scrollValue);
			});
		}

		///<summary>api-reads.md, section 6: the account that is open stays with what is typed in it, says until when it is right, and is current again by itself; the note that could not be saved is saved then.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhileTheApiIsAway_TheAccountAndATypedNoteStay_AndTheNoteIsSavedWhenItIsBack() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				B.PatientNote patientNote=moduleRig.FactsOf(_accountDb.Olga).PatientNote;
				System.Text.Json.Nodes.JsonObject stored=moduleRig.Kit!.AddDocument(OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<B.PatientNote>(),ApiOperations.UpdatePatientNote,patientNote);
				moduleRig.Kit.Lists.Serve(ApiOperations.SetPatientNoteFamilyFinancial,call => {
					stored["FamFinancial"]=call.Body["FamFinancial"]!.DeepClone();
					return stored.DeepClone();
				},call => "/patientnotes/"+patientNote.PatNum);
				bool isAway=false;
				Func<RecordedRequest,FakeRawAnswer?> funcRaw=moduleRig.Kit.Server.FuncRaw!;
				moduleRig.Kit.Server.FuncRaw=x => Volatile.Read(ref isAway) ? new FakeRawAnswer { Status=503,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") } : funcRaw(x);
				moduleRig.Show(_accountDb.Olga);
				GridOD gridOD=moduleRig.Grid("gridAccount");
				DateTimeOffset dateTimeRight=moduleRig.Module.ShownAsOf!.Value.DateTime;
				Volatile.Write(ref isAway,true);
				moduleRig.Note.Text="Half a sentence";
				moduleRig.SomebodyAdds(_accountDb.Olga,777,daysAgo:200);
				moduleRig.WaitUntil(() => moduleRig.Module.ShownAsOf!.Value.IsUnanswered,"asked in vain for a while");
				Assert.AreEqual(dateTimeRight,moduleRig.Module.ShownAsOf!.Value.DateTime);
				Assert.AreEqual(60,gridOD.ListGridRows.Count,"The account stays.");
				Assert.IsFalse(moduleRig.Notice!.Visible);
				moduleRig.Call("UpdateFinNote",EnumNoteSave.BoxLeft);//refused, with a message
				Assert.AreEqual("Half a sentence",moduleRig.Note.Text);
				Assert.IsTrue((bool)moduleRig.GetField("IsFinNoteChanged")!,"It is still to be saved.");
				//The API is back
				Volatile.Write(ref isAway,false);
				moduleRig.WaitUntil(() => gridOD.ListGridRows.Count==61,"the change, by itself");
				Assert.IsFalse(moduleRig.Module.ShownAsOf!.Value.IsUnanswered);
				Assert.IsTrue(moduleRig.Module.ShownAsOf.Value.DateTime>dateTimeRight);
				Assert.AreEqual("Half a sentence",moduleRig.Note.Text);
				moduleRig.Call("UpdateFinNote",EnumNoteSave.BoxLeft);
				Assert.AreEqual("Half a sentence",(string?)stored["FamFinancial"]);
				Assert.IsFalse((bool)moduleRig.GetField("IsFinNoteChanged")!);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>A date that is none took the override of the ortho placement date away, without a word.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMistypedOrthoPlacementDate_IsNotSaved() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_accountDb.Olga);
				B.PatientNote patientNote=(B.PatientNote)moduleRig.GetField("_patientNote")!;
				DateTime dateBefore=patientNote.DateOrthoPlacementOverride=new DateTime(2026,3,2);
				((Control)moduleRig.GetField("textDateAutoOrthoPlacement")!).Text="13/45/2026";
				moduleRig.Call("butEditAutoOrthoPlacement_Click",null,EventArgs.Empty);
				Assert.AreEqual(dateBefore,((B.PatientNote)moduleRig.GetField("_patientNote")!).DateOrthoPlacementOverride);
			});
			StringAssert.Contains(listMessages.Single(),"Invalid date.");
		}

		///<summary>The user's own save is no change of somebody else: what is typed after it begins from what it saved, also when the account is drawn anew in between.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteTypedOnAfterItsOwnSave_IsSavedWithoutAQuestion() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				B.PatientNote patientNote=moduleRig.FactsOf(_accountDb.Olga).PatientNote;
				System.Text.Json.Nodes.JsonObject stored=moduleRig.Kit!.AddDocument(OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<B.PatientNote>(),ApiOperations.UpdatePatientNote,patientNote);
				moduleRig.Kit.Lists.Serve(ApiOperations.SetPatientNoteFamilyFinancial,call => {
					stored["FamFinancial"]=call.Body["FamFinancial"]!.DeepClone();
					return stored.DeepClone();
				},call => "/patientnotes/"+patientNote.PatNum);
				moduleRig.Show(_accountDb.Olga);
				GridOD gridOD=moduleRig.Grid("gridAccount");
				int countRows=gridOD.ListGridRows.Count;
				moduleRig.Note.Text="First";
				moduleRig.Call("UpdateFinNote",EnumNoteSave.Unasked);//another program came to the front
				moduleRig.WaitUntil(() => !BackgroundSaves.Shared.IsBusy(),"the first save");
				Assert.AreEqual("First",(string?)stored["FamFinancial"]);
				moduleRig.Note.Text="First and second";
				moduleRig.SomebodyAdds(_accountDb.Olga,777,daysAgo:200);
				moduleRig.WaitUntil(() => gridOD.ListGridRows.Count==countRows+1,"somebody else's adjustment");
				Assert.AreEqual("First",((B.PatientNote)moduleRig.GetField("_patientNote")!).FamFinancial,"what it began from");
				moduleRig.Call("UpdateFinNote",EnumNoteSave.BoxLeft);
				Assert.AreEqual("First and second",(string?)stored["FamFinancial"]);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>The user empties the note and closes the program: before, the old text was there again the next day.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnEmptiedNote_IsSaved_WhenTheProgramCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				B.PatientNote patientNote=moduleRig.FactsOf(_accountDb.Anna).PatientNote;
				System.Text.Json.Nodes.JsonObject stored=moduleRig.Kit!.AddDocument(OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<B.PatientNote>(),ApiOperations.UpdatePatientNote,patientNote);
				moduleRig.Kit.Lists.Serve(ApiOperations.SetPatientNoteFamilyFinancial,call => {
					stored["FamFinancial"]=call.Body["FamFinancial"]!.DeepClone();
					return stored.DeepClone();
				},call => "/patientnotes/"+patientNote.PatNum);
				moduleRig.Show(_accountDb.Anna);
				Assert.AreNotEqual("",moduleRig.Note.Text);
				moduleRig.Module.ProgramCloses();
				Assert.AreNotEqual("",(string?)stored["FamFinancial"],"nothing typed, nothing saved");
				moduleRig.Note.Text="";
				moduleRig.Module.ProgramCloses();
				Assert.AreEqual("",(string?)stored["FamFinancial"]);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>TYPED-TEXT: nobody waits for a note that is saved in the background. Refused, it comes back into its box when the account was drawn anew meanwhile, and is shown when the box is another family's.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteRefusedInTheBackground_ComesBackToItsBox_OrIsShown() {
			List<string> listShown=new List<string>();
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
				BackgroundSaves backgroundSaves=BackgroundSaves.Shared;
				PatientNoteL.ActionShowOverride=listShown.Add;
				try {
					SaveThroughApi();
					Func<RecordedRequest,FakeRawAnswer?> funcRaw=moduleRig.Kit!.Server.FuncRaw!;
					moduleRig.Kit.Server.FuncRaw=x => x.PathAndQuery.Contains("/patientnotes",StringComparison.Ordinal) ? new FakeRawAnswer { Status=503,ContentType="application/problem+json",
						Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") } : funcRaw(x);
					moduleRig.Show(_accountDb.Olga);
					GridOD gridOD=moduleRig.Grid("gridAccount");
					int countRows=gridOD.ListGridRows.Count;
					string textStored=moduleRig.Note.Text;
					backgroundSaves.Run(() => manualResetEventSlim.Wait(TimeSpan.FromSeconds(60)));
					moduleRig.Note.Text="Half a sentence";
					moduleRig.Call("UpdateFinNote",EnumNoteSave.Unasked);
					moduleRig.SomebodyAdds(_accountDb.Olga,777,daysAgo:200);
					moduleRig.WaitUntil(() => gridOD.ListGridRows.Count==countRows+1,"somebody else's adjustment");
					Assert.AreEqual(textStored,moduleRig.Note.Text,"drawn anew, before the save");
					manualResetEventSlim.Set();
					moduleRig.WaitUntil(() => moduleRig.Note.Text=="Half a sentence","the note is back in its box");
					Assert.IsTrue((bool)moduleRig.GetField("IsFinNoteChanged")!,"It is still to be saved.");
					Assert.AreEqual(textStored,((B.PatientNote)moduleRig.GetField("_patientNote")!).FamFinancial,"what it began from");
					Assert.AreEqual(0,listShown.Count);
					//Another family has the box by the time of the answer
					manualResetEventSlim.Reset();
					moduleRig.WaitUntil(() => !backgroundSaves.IsBusy(),"the queue is empty");
					backgroundSaves.Run(() => manualResetEventSlim.Wait(TimeSpan.FromSeconds(60)));
					moduleRig.Call("UpdateFinNote",EnumNoteSave.Unasked);
					moduleRig.Show(_accountDb.Anna);
					string textAnna=moduleRig.Note.Text;
					manualResetEventSlim.Set();
					moduleRig.WaitUntil(() => listShown.Count>0,"the note is shown");
					StringAssert.Contains(listShown.Single(),"Half a sentence");
					StringAssert.Contains(listShown[0],"Sampleton, Olga","whose note it is");
					Assert.AreEqual(textAnna,moduleRig.Note.Text);
					Assert.IsFalse((bool)moduleRig.GetField("IsFinNoteChanged")!);
				}
				finally {
					manualResetEventSlim.Set();
					backgroundSaves.WaitForClosing(TimeSpan.FromSeconds(30));
					PatientNoteL.ActionShowOverride=null;
				}
			});
		}

		///<summary>A command takes the rows that were there when its window opened.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhileADialogIsOpen_TheRowsStay_AndTheChangeComesAfterIt() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				moduleRig.Show(_accountDb.Olga);
				GridOD gridOD=moduleRig.Grid("gridAccount");
				moduleRig.Window.Enabled=false;//what a dialog does to the window it is over
				moduleRig.TakeCalls();
				moduleRig.SomebodyAdds(_accountDb.Olga,777,daysAgo:1);
				moduleRig.WaitUntil(() => moduleRig.Kit!.Server.GetRequests().Any(),"the question");
				moduleRig.Pump(600);
				Assert.AreEqual(60,gridOD.ListGridRows.Count);
				moduleRig.Window.Enabled=true;
				moduleRig.WaitUntil(() => gridOD.ListGridRows.Count==61,"the change");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ALongAccount_ShowsItsNewestAtOnce_ThenTheOlder_AndWhatMeansAllOfItWaits() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				moduleRig.Practice!.CountInPage=25;
				using ManualResetEventSlim holdOlder=new ManualResetEventSlim();
				moduleRig.Practice.HoldOlder=holdOlder;
				moduleRig.Show(_accountDb.Olga);
				GridOD gridOD=moduleRig.Grid("gridAccount");
				Assert.AreEqual(25,gridOD.ListGridRows.Count);
				StringAssert.Contains(gridOD.Title,"older entries are being loaded");
				int countRun=0;
				Assert.IsTrue((bool)moduleRig.Call("RunAfterOlderEntries",(Action)(() => countRun++))!);
				gridOD.SetSelected(3,true);
				string text=gridOD.ListGridRows[3].Cells[0].Text;
				Assert.IsFalse((bool)moduleRig.Call("RunAfterOlderEntries",(Action)(() => countRun+=100))!,"Selected rows are here.");
				moduleRig.Pump(200);
				Assert.AreEqual(0,countRun);
				holdOlder.Set();
				moduleRig.WaitUntil(() => countRun>0,"what waited");
				Assert.AreEqual(1,countRun);
				Assert.AreEqual(60,gridOD.ListGridRows.Count);
				Assert.IsFalse(gridOD.Title.Contains("older",StringComparison.Ordinal),gridOD.Title);
				CollectionAssert.AreEqual(new[] { 38 },gridOD.SelectedIndices);
				Assert.AreEqual(text,gridOD.ListGridRows[38].Cells[0].Text);
			});
		}
		#endregion While somebody is at work

		#region Payment plans
		private static AccountPayPlan NewPlan(long payPlanNum,decimal due,DateOnly? overdueSince=null,decimal? paidAhead=null,decimal? toMove=null) {
			return new AccountPayPlan { PayPlanNum=payPlanNum,Type="Dynamic",Date=new DateOnly(2026,10,1),PatNum=_accountDb.Olga.PatNum,Guarantor=_accountDb.Olga.PatNum,Principal=1200,TotalCost=1200,Paid=300,PrincipalPaid=300,
				Balance=900,Due=due,AccumulatedDue=300,PlanCategory=0,OverdueSince=overdueSince,PaidAhead=paidAhead,ToMove=toMove };
		}

		///<summary>PLAN-RECKON: under each plan stands what the server says about it. One that hasn't the feature says nothing, and the list is as it was.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void PaymentPlans_SayHowTheyStand() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				AccountFacts accountFacts=moduleRig.FactsOf(_accountDb.Olga);
				string getNotes() {
					moduleRig.Show(_accountDb.Olga);
					return string.Join("|",moduleRig.Grid("gridPayPlan").ListGridRows.Select(x => x.Note));
				}
				accountFacts.PayPlans=new List<AccountPayPlan> { NewPlan(81,100),NewPlan(82,0) };
				Assert.AreEqual("|",getNotes(),"A server 1.0.0.");
				accountFacts.PayPlans=new List<AccountPayPlan> { NewPlan(81,100,new DateOnly(2026,11,1),0,0),NewPlan(82,0,null,150,80),NewPlan(83,0,null,0,0) };
				Assert.AreEqual("Overdue since "+new DateTime(2026,11,1).ToShortDateString()+"|Paid ahead: "+150m.ToString("c")+"\r\n"+80m.ToString("c")+" was entered for others than it belongs to.|",getNotes());
				Assert.AreEqual("100.00",moduleRig.Grid("gridPayPlan").ListGridRows[0].Cells[10].Text);
				B.Prefs.UpdateBoolNoCache(B.PrefName.PayPlanHideDueNow,true);
				B.Prefs.RefreshCache();
				try {
					StringAssert.StartsWith(getNotes(),"|Paid ahead");//no amount due is shown: nothing is called overdue
				}
				finally {
					B.Prefs.UpdateBoolNoCache(B.PrefName.PayPlanHideDueNow,false);
					B.Prefs.RefreshCache();
				}
			});
		}

		///<summary>Opt-in: OPMS_PLAN_LISTS_GALLERY names the folder. Only at 100%: this rig has the module without the main window, which scales it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Gallery_PaymentPlans() {
			string folder=Environment.GetEnvironmentVariable("OPMS_PLAN_LISTS_GALLERY")??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: OPMS_PLAN_LISTS_GALLERY names the folder.");
			}
			Directory.CreateDirectory(folder);
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				foreach(bool isServed in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.FactsOf(_accountDb.Olga).PayPlans=isServed
						? new List<AccountPayPlan> { NewPlan(81,100,new DateOnly(2026,11,1),0,0),NewPlan(82,0,null,150,80),NewPlan(83,0,null,0,0) }
						: new List<AccountPayPlan> { NewPlan(81,100),NewPlan(82,0),NewPlan(83,0) };
					moduleRig.Show(_accountDb.Olga);
					moduleRig.Pump(300);
					using Bitmap bitmap=moduleRig.Draw();
					using Bitmap bitmapLists=bitmap.Clone(new Rectangle(0,0,936,443),bitmap.PixelFormat);
					bitmapLists.Save(Path.Combine(folder,"account-plans-"+(isServed ? "after" : "before")+"-100.png"),System.Drawing.Imaging.ImageFormat.Png);
				}
			});
		}
		#endregion Payment plans

		#region The module's own faults
		///<summary>Showing the completed payment plans took the account from the family to its guarantor.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		[Timeout(180000)]
		public void ShowingCompletedPaymentPlans_LeavesTheEntireFamilySelected(bool isApi) {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi);
				moduleRig.Show(_accountDb.Anna,isSelectingFamily:true);
				Assert.IsTrue((bool)moduleRig.Call("IsFamilySelected")!);
				moduleRig.Call("checkShowCompletePayPlans_Click",null,EventArgs.Empty);
				Assert.IsTrue((bool)moduleRig.Call("IsFamilySelected")!);
			});
		}

		///<summary>With the super family's list turned off again the main window was told the head of the family, while the module went on showing the patient.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TurningTheSuperFamilysListOff_LeavesThePatient() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				B.DataCore.NonQ("UPDATE patient SET SuperFamily="+_accountDb.Anna.PatNum);
				B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeatureSuperfamilies,true);
				B.Prefs.RefreshCache();
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:false);
					moduleRig.Show(_accountDb.Ben);
					OpenPmsDental.UI.CheckBox checkBox=(OpenPmsDental.UI.CheckBox)moduleRig.GetField("checkUseSuperFam")!;
					checkBox.Checked=true;
					Assert.AreEqual("SuperFamily",moduleRig.Grid("gridAcctPat").Title);
					moduleRig.ListTold.Clear();
					checkBox.Checked=false;
					Assert.AreEqual("Patients",moduleRig.Grid("gridAcctPat").Title);
					Assert.AreEqual(_accountDb.Ben.PatNum,moduleRig.Shown!.PatNum);
					Assert.IsFalse(moduleRig.ListTold.Contains("selected Anna"),string.Join(", ",moduleRig.ListTold));
				}
				finally {
					ScratchDb.Connect(_dbName);
					B.DataCore.NonQ("UPDATE patient SET SuperFamily=0");
					B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeatureSuperfamilies,false);
					B.Prefs.RefreshCache();
				}
			});
		}

		///<summary>The entries of the account that is shown.</summary>
		private static System.Data.DataTable GetEntries(ModuleRig moduleRig) {
			return ((System.Data.DataSet)moduleRig.GetField("_dataSetMain")!).Tables["account"]!;
		}

		private static void SelectEntry(ModuleRig moduleRig,int index) {
			Assert.IsTrue(index>=0,"The entry is not in the account.");
			moduleRig.Grid("gridAccount").SetAll(false);
			moduleRig.Grid("gridAccount").SetSelected(index,true);
		}

		///<summary>With Entire Family, entries of one member who is not the one shown: the limited statement was made out to the patient shown.</summary>
		[TestMethod]
		[Timeout(240000)]
		[DataRow(false,DisplayName="The guarantor is shown, the child's entry is chosen")]
		[DataRow(true,DisplayName="The child is shown, the guarantor's entry is chosen")]
		public void Limited_IsMadeOutToTheMemberWhoseEntriesWereChosen(bool isChildShown) {
			B.Patient patientShown=isChildShown ? _accountDb.Ben : _accountDb.Anna;
			B.Patient patientChosen=isChildShown ? _accountDb.Anna : _accountDb.Ben;
			List<(long patNum,bool isSinglePatient)> listStatements=new List<(long,bool)>();
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(patientShown,isSelectingFamily:true);
				SelectEntry(moduleRig,GetEntries(moduleRig).Rows.Cast<System.Data.DataRow>().ToList().FindIndex(x => x["AdjNum"].ToString()!="0" && x["PatNum"].ToString()==patientChosen.PatNum.ToString()));
				moduleRig.Call("menuItemLimited_Click",null,EventArgs.Empty);
				moduleRig.WaitUntil(() => listStatements.Count>0,"the statement's window");//the family's aging can come first
			},form => {
				if(form is FormStatementOptions formStatementOptions) {
					listStatements.Add((formStatementOptions.StatementCur.PatNum,formStatementOptions.StatementCur.SinglePatient));
				}
				return false;
			});
			Assert.AreEqual((patientChosen.PatNum,true),listStatements.Single());
		}

		///<summary>A payment that is still in the account's list was deleted elsewhere: a right click on it ended in an error. The menu comes, without Refund.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APaymentDeletedElsewhere_TheMenuOfItsEntryOpens_WithoutRefund() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				bool IsRefundOn() {
					moduleRig.Call("contextMenuAcctGrid_Popup",null,new System.ComponentModel.CancelEventArgs());
					return ((ToolStripMenuItem)moduleRig.GetField("menuItemAddRefund")!).Enabled;
				}
				moduleRig.Show(_accountDb.Anna);
				SelectEntry(moduleRig,GetEntries(moduleRig).Rows.Cast<System.Data.DataRow>().ToList().FindIndex(x => x["PayNum"].ToString()!="0"));
				Assert.IsTrue(IsRefundOn(),"The payment is there.");
				foreach(System.Data.DataRow dataRow in GetEntries(moduleRig).Rows) {
					if(dataRow["PayNum"].ToString()!="0") {
						dataRow["PayNum"]="987654";//no such payment
					}
				}
				Assert.IsFalse(IsRefundOn());
			});
		}

		///<summary>Delete Charge of a payment plan is in the menu only of a user who may edit payment plans.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void DeleteCharge_IsNotInTheMenu_WithoutTheRight_WhoeverOpenedItBefore() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				bool IsInMenu() {
					moduleRig.Call("contextMenuAcctGrid_Popup",null,new System.ComponentModel.CancelEventArgs());
					return ((ToolStripMenuItem)moduleRig.GetField("menuItemDeletePayPlanCharge")!).Available;//Visible is false until the menu shows
				}
				moduleRig.Show(_accountDb.Anna);
				GetEntries(moduleRig).Rows[0]["PayPlanChargeNum"]="987654";
				SelectEntry(moduleRig,0);
				Assert.IsTrue(IsInMenu());
				B.Userod userodWas=B.Security.CurUser;
				B.Security.CurUser=new B.Userod { UserNum=987654,UserName="Example" };//in no group
				try {
					Assert.IsFalse(B.Security.IsAuthorized(B.EnumPermType.PayPlanEdit,suppressMessage:true));
					Assert.IsFalse(IsInMenu());
				}
				finally {
					B.Security.CurUser=userodWas;
				}
			});
		}

		///<summary>Runs with Show SuperFamily checked on Anna, the head of a super family with two more families: Olga's, and Aaron's, who was added after her.</summary>
		private static void RunWithSuperFamily(Action<ModuleRig> action) {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				B.Patient patient=new B.Patient { LName="Sampleton",FName="Aaron",Birthdate=new DateTime(1971,2,3),PatStatus=B.PatientStatus.Patient,PriProv=_accountDb.ProvNum };
				patient.PatNum=B.Crud.PatientCrud.Insert(patient);
				B.DataCore.NonQ("UPDATE patient SET Guarantor=PatNum WHERE PatNum="+patient.PatNum);
				B.DataCore.NonQ("UPDATE patient SET SuperFamily="+_accountDb.Anna.PatNum);
				B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeatureSuperfamilies,true);
				B.Prefs.RefreshCache();
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:false);
					moduleRig.Show(_accountDb.Anna);
					((OpenPmsDental.UI.CheckBox)moduleRig.GetField("checkUseSuperFam")!).Checked=true;
					Assert.AreEqual("SuperFamily",moduleRig.Grid("gridAcctPat").Title);
					action(moduleRig);
				}
				finally {
					ScratchDb.Connect(_dbName);
					B.DataCore.NonQ("UPDATE patient SET SuperFamily=0");
					B.DataCore.NonQ("DELETE FROM patient WHERE PatNum="+patient.PatNum);
					B.DataCore.NonQ("DELETE FROM patientnote WHERE PatNum="+patient.PatNum);
					B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeatureSuperfamilies,false);
					B.Prefs.RefreshCache();
				}
			});
		}

		///<summary>The order that the practice chose for super families was the Family module's alone; here it was always by name.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void TheSuperFamilyList_IsInTheOrderThePracticeChose() {
			RunWithSuperFamily(moduleRig => {
				string orderWas=B.PrefC.GetString(B.PrefName.SuperFamSortStrategy);
				try {
					foreach((B.SortStrategy sortStrategy,string names) in new[] { (B.SortStrategy.NameAsc,"Anna,Aaron,Olga"),(B.SortStrategy.NameDesc,"Anna,Olga,Aaron"),(B.SortStrategy.PatNumAsc,"Anna,Olga,Aaron"),
						(B.SortStrategy.PatNumDesc,"Anna,Aaron,Olga") })
					{
						B.Prefs.UpdateRaw(nameof(B.PrefName.SuperFamSortStrategy),((int)sortStrategy).ToString());
						B.Prefs.RefreshCache();
						moduleRig.Show(_accountDb.Anna,isSelectingFamily:true);
						Assert.AreEqual(names,string.Join(",",moduleRig.Grid("gridAcctPat").ListGridRows.Select(x => ((B.Patient)x.Tag).FName)),sortStrategy.ToString());
					}
				}
				finally {
					B.Prefs.UpdateRaw(nameof(B.PrefName.SuperFamSortStrategy),orderWas);
				}
			});
		}

		///<summary>Each refresh made two new fonts for the balances and disposed none.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void TheBalances_KeepTheirFonts_FromOneRefreshToTheNext() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				Font[] GetFonts() => new[] { "labelTotalAmt","labelBalanceAmt","labelUnearnedAmt" }.Select(x => ((Label)moduleRig.GetField(x)!).Font).ToArray();
				moduleRig.Show(_accountDb.Anna);
				Font[] arrayFonts=GetFonts();
				Assert.IsTrue(arrayFonts[0].Bold!=arrayFonts[1].Bold,"One of the two is the balance that counts.");
				moduleRig.Show(_accountDb.Ben);
				moduleRig.Show(_accountDb.Anna);
				Font[] arrayFontsNow=GetFonts();
				for(int i=0;i<arrayFonts.Length;i++) {
					Assert.AreSame(arrayFonts[i],arrayFontsNow[i],"Label "+i);
				}
			});
		}

		///<summary>An account can show a whole family's entries. When procedures of another member are chosen, no claim is asked for, and the message names the patient. All of the patient's own go on.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void NewClaim_WithAnotherMembersProcedures_SaysWhoseTheyMustBe() {
			const string REFUSED="These procedures are not all Anna Sampleton's. Choose only theirs, or choose the other patient first.";
			foreach((bool isOtherChosen,bool isOwnChosen) in new[] { (true,true),(true,false),(false,true) }) {
				List<string> listMessages=WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:false);
					moduleRig.Show(_accountDb.Anna,isSelectingFamily:true);
					System.Data.DataTable table=GetEntries(moduleRig);
					moduleRig.Grid("gridAccount").SetAll(false);
					for(int i=0;i<table.Rows.Count;i++) {
						bool isOwn=table.Rows[i]["PatNum"].ToString()==_accountDb.Anna.PatNum.ToString();
						if(table.Rows[i]["AdjNum"].ToString()=="0" || !(isOwn ? isOwnChosen : isOtherChosen)) {
							continue;
						}
						table.Rows[i]["ProcNum"]=(987000+i).ToString();//as if it were a procedure's
						moduleRig.Grid("gridAccount").SetSelected(i,true);
					}
					Assert.IsTrue(moduleRig.Grid("gridAccount").SelectedIndices.Length>0);
					moduleRig.WaitUntil(() => ((B.AccountAgingAfterShow)moduleRig.GetField("_accountAgingAfterShow")!).GetPendingAsync().IsCompleted,"the aging");
					ToolBarOD toolBarOD=(ToolBarOD)moduleRig.GetField("ToolBarMain")!;
					moduleRig.Call("ToolBarMain_ButtonClick",null,new ODToolBarButtonClickEventArgs(toolBarOD.Buttons["Insurance"]));
					foreach(string method in new[] { "menuInsPri_Click","menuInsSec_Click","menuInsMedical_Click","menuInsOther_Click" }) {
						moduleRig.Call(method,null,EventArgs.Empty);
					}
				});
				Assert.AreEqual(5,listMessages.Count,string.Join(" | ",listMessages));
				Assert.AreEqual(isOtherChosen ? 5 : 0,listMessages.Count(x => x.Contains(REFUSED)),string.Join(" | ",listMessages));
			}
		}
		#endregion The module's own faults
	}
}
