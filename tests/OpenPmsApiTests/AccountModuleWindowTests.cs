// READS-RD6 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-RD6.md, part 1): the Account module itself, with a scratch database and the stand-in of the API: an account looks the same, cell by cell,
// read from either; no question goes to the database; while an account is on the way nothing can be done with the one before; what somebody is at stays where it is when a change arrives. Synthetic data only.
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
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>What the API knows of one patient's account.</summary>
	internal sealed class AccountFacts {
		public List<B.Patient> Members=new List<B.Patient>();
		public B.PatientNote PatientNote=new B.PatientNote();
		///<summary>Of the whole family, oldest first.</summary>
		public List<AccountEntry> Entries=new List<AccountEntry>();
		public List<AccountCommRow> CommLog=new List<AccountCommRow>();
		public List<B.Popup> PopUps=new List<B.Popup>();
	}

	///<summary>getAccountModule. FuncGetFacts: null for a patient that does not exist.</summary>
	internal sealed class AccountFactsPractice:ScreenPractice {
		public Func<long,AccountFacts?> FuncGetFacts=_ => null;
		///<summary>Entries that one answer has.</summary>
		public int CountInPage=1000;
		///<summary>While set, the older pages wait for it.</summary>
		public volatile ManualResetEventSlim? HoldOlder;

		public AccountFactsPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith(AccountPractice.PATH,StringComparison.Ordinal);
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			long patNum=long.Parse(path=="" ? dictQuery["PatNum"] : path.Substring(AccountPractice.PATH.Length),CultureInfo.InvariantCulture);
			AccountFacts? accountFacts=FuncGetFacts(patNum);
			if(accountFacts==null) {
				return null;
			}
			bool isOlder=dictQuery.TryGetValue("EntriesBefore",out string? before);
			if(isOlder) {
				HoldOlder?.Wait(TimeSpan.FromSeconds(20));
			}
			DateOnly dateBefore=isOlder ? DateOnly.Parse(before!,CultureInfo.InvariantCulture) : DateOnly.MaxValue;
			bool isFamily=dictQuery.GetValueOrDefault("IsFamily")=="true";
			Dictionary<long,decimal> dictBalances=accountFacts.Members.ToDictionary(x => x.PatNum,x => 0m);
			List<AccountEntry> listEntries=new List<AccountEntry>();
			decimal balance=0;
			lock(accountFacts) {
				foreach(AccountEntry accountEntry in accountFacts.Entries) {
					decimal amount=(accountEntry.Charge??0)-(accountEntry.Credit??0);
					dictBalances[accountEntry.PatNum]+=amount;
					if(!isFamily && accountEntry.PatNum!=patNum) {
						continue;
					}
					balance+=amount;
					accountEntry.Balance=balance;
					listEntries.Add(accountEntry);
				}
			}
			List<AccountEntry> listOfPage=listEntries.Where(x => x.Date<dateBefore).TakeLast(CountInPage).ToList();
			B.Patient guarantor=accountFacts.Members[0];
			JsonObject jsonObject=new JsonObject {
				["PatNum"]=patNum,["IsFamily"]=isFamily,["ETags"]=new JsonArray(),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(accountFacts.Members.Select(x => (JsonNode)x.PatNum).ToArray()) },
				["Family"]=new JsonObject { ["Guarantor"]=guarantor.PatNum,["Members"]=ToArray(accountFacts.Members.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<B.Patient>(),x))) },
				["MemberFacts"]=ToArray(accountFacts.Members.Select(x => ToNode(new PatientMemberFacts { PatNum=x.PatNum }))),["OtherPatients"]=new JsonArray(),
				["PatientNote"]=ApiRowValues.ToJson(ApiRowTables.Get<B.PatientNote>(),accountFacts.PatientNote),
				["Aging"]=ToNode(new AccountModuleAging { PatNum=patNum,Guarantor=guarantor.PatNum,DateAsOf=DateOnly.FromDateTime(DateTime.Today),Bal0To30=(decimal)guarantor.Bal_0_30,Bal31To60=(decimal)guarantor.Bal_31_60,
					Bal61To90=(decimal)guarantor.Bal_61_90,BalOver90=(decimal)guarantor.BalOver90,BalTotal=(decimal)guarantor.BalTotal,EstBal=(decimal)guarantor.BalTotal,PatEstBal=dictBalances[patNum] }),
				["InsEstimates"]=new JsonArray(),["Unearned"]=new JsonArray(),["ProblemProcs"]=new JsonArray(),["PayPlans"]=new JsonArray(),["RepeatCharges"]=new JsonArray(),
				["Balances"]=ToArray(accountFacts.Members.Select(x => ToNode(new AccountModuleBalancesItem { PatNum=x.PatNum,Balance=dictBalances[x.PatNum] }))),
				["Entries"]=ToArray(listOfPage.Select(ToNode)),
			};
			if(listOfPage.Count>0 && listOfPage[0].Date>listEntries[0].Date) {
				jsonObject["EntriesNext"]=listOfPage[0].Date!.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}
			foreach(string part in (dictQuery.GetValueOrDefault("Parts")??"").Split(',')) {
				switch(part) {
					case "CommLog": jsonObject["CommLog"]=ToArray(accountFacts.CommLog.Select(ToNode)); break;
					case "PopUps": jsonObject["PopUps"]=ToArray(accountFacts.PopUps.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<B.Popup>(),x))); break;
					case "Insurance":
						jsonObject["Insurance"]=new JsonArray(new JsonObject { ["PatNum"]=patNum,["Items"]=new JsonArray() });
						jsonObject["BenefitsLeft"]=new JsonArray();
						break;
					case "HiddenSplits": jsonObject["HiddenSplits"]=new JsonArray(); break;
					case "PatFields": jsonObject["PatFields"]=new JsonArray(); break;
					case "SuperFamily": jsonObject["SuperFamilyMembers"]=new JsonArray(); break;
					case "Ortho": jsonObject["Ortho"]=new JsonObject { ["OrthoCases"]=new JsonArray() }; break;
					case "ServiceDateView": jsonObject["ServiceDateView"]=new JsonObject { ["Items"]=new JsonArray() }; break;
				}
			}
			return jsonObject;
		}
	}

	[TestClass]
	public class AccountModuleWindowTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNum;
		private static long _adjType;
		private static long _payType;
		private static B.Patient _anna=null!;
		private static B.Patient _ben=null!;
		private static B.Patient _olga=null!;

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
			ApiRouting.FuncIsRoutedOverride=x => false;
			try {
				Fill();
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
			}
		}

		private static B.Patient AddPatient(string fName,long guarantor) {
			B.Patient patient=new B.Patient { LName="Sampleton",FName=fName,Birthdate=new DateTime(1984,10,12),PatStatus=B.PatientStatus.Patient,PriProv=_provNum,Guarantor=guarantor };
			patient.PatNum=B.Crud.PatientCrud.Insert(patient);
			if(guarantor==0) {
				patient.Guarantor=patient.PatNum;
				B.Crud.PatientCrud.Update(patient);
			}
			return patient;
		}

		private static void AddAdjustment(B.Patient patient,double amount,int daysAgo,string note="") {
			DateTime date=DateTime.Today.AddDays(-daysAgo);
			B.Crud.AdjustmentCrud.Insert(new B.Adjustment { PatNum=patient.PatNum,AdjAmt=amount,AdjDate=date,ProcDate=date,DateEntry=date,AdjType=_adjType,ProvNum=_provNum,AdjNote=note });
		}

		private static void Fill() {
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyNoClinics,true);
			_provNum=B.Crud.ProviderCrud.Insert(new B.Provider { Abbr="DocS",LName="Sample",FName="Dana" });
			_adjType=B.Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.AdjTypes,ItemName="Synthetic adjustment",ItemValue="+" });
			B.Cache.Refresh(B.InvalidType.AllLocal);
			_payType=B.Defs.GetDefsForCategory(B.DefCat.PaymentTypes,true)[0].DefNum;
			_anna=AddPatient("Anna",0);
			_ben=AddPatient("Ben",_anna.PatNum);
			_olga=AddPatient("Olga",0);
			AddAdjustment(_anna,100,40);
			AddAdjustment(_ben,55,38);
			AddAdjustment(_anna,-15,35,"Courtesy");
			for(int i=0;i<60;i++) {
				AddAdjustment(_olga,i+1,100-i);
			}
			B.Payment payment=new B.Payment { PatNum=_anna.PatNum,PayType=_payType,PayAmt=30,PayDate=DateTime.Today.AddDays(-30),CheckNum="1001",PayNote="Sample payment note" };
			payment.PayNum=B.Crud.PaymentCrud.Insert(payment);
			B.Crud.PaySplitCrud.Insert(new B.PaySplit { PayNum=payment.PayNum,PatNum=_anna.PatNum,SplitAmt=30,DatePay=payment.PayDate,ProcDate=payment.PayDate,ProvNum=_provNum });
			B.Crud.CommlogCrud.Insert(new B.Commlog { PatNum=_anna.PatNum,CommDateTime=DateTime.Today.AddDays(-20).AddHours(9),Note="Sample call",CommType=B.Defs.GetDefsForCategory(B.DefCat.CommLogTypes,true)[0].DefNum,
				Mode_=B.CommItemMode.Phone,CommSource=B.CommItemSource.User });
			B.Crud.PopupCrud.Insert(new B.Popup { PatNum=_anna.PatNum,Description="Sample pop-up",PopupLevel=B.EnumPopupLevel.Family,DateTimeEntry=new DateTime(2026,1,2) });
			foreach(B.Patient patient in new[] { _anna,_ben,_olga }) {
				B.PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
			}
			B.DataCore.NonQ("UPDATE patientnote SET FamFinancial='Sample family note' WHERE PatNum="+_anna.PatNum);
			B.DataCore.NonQ("UPDATE patient SET FamFinUrgNote='Sample urgent note' WHERE PatNum="+_anna.PatNum);
			B.Ledgers.ComputeAging(_anna.PatNum,DateTime.Today);
			B.Ledgers.ComputeAging(_olga.PatNum,DateTime.Today);
		}

		///<summary>As the database has it.</summary>
		private static AccountFacts GetFacts(B.Patient patient) {
			AccountFacts accountFacts=new AccountFacts { Members=B.Patients.GetFamily(patient.PatNum).ListPats.ToList() };
			accountFacts.PatientNote=B.PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
			string patNums=string.Join(",",accountFacts.Members.Select(x => x.PatNum));
			foreach(B.Adjustment adjustment in B.Crud.AdjustmentCrud.SelectMany("SELECT * FROM adjustment WHERE PatNum IN("+patNums+") ORDER BY AdjDate,AdjNum")) {
				accountFacts.Entries.Add(new AccountEntry { Type="Adjustment",PatNum=adjustment.PatNum,ProvNum=adjustment.ProvNum,Date=DateOnly.FromDateTime(adjustment.AdjDate),
					Charge=adjustment.AdjAmt>0 ? (decimal)adjustment.AdjAmt : (decimal?)null,Credit=adjustment.AdjAmt<0 ? (decimal)-adjustment.AdjAmt : (decimal?)null,
					Adjustment=new AccountEntryAdjustment { AdjNum=adjustment.AdjNum,AdjType=adjustment.AdjType,AdjNote=adjustment.AdjNote=="" ? null : adjustment.AdjNote } });
			}
			foreach(B.PaySplit paySplit in B.Crud.PaySplitCrud.SelectMany("SELECT * FROM paysplit WHERE PatNum IN("+patNums+")")) {
				B.Payment payment=B.Payments.GetPayment(paySplit.PayNum);
				accountFacts.Entries.Add(new AccountEntry { Type="Payment",PatNum=paySplit.PatNum,ProvNum=paySplit.ProvNum,Date=DateOnly.FromDateTime(payment.PayDate),Credit=(decimal)paySplit.SplitAmt,
					Payment=new AccountEntryPayment { PayNum=payment.PayNum,PatNum=payment.PatNum,PayAmt=(decimal)payment.PayAmt,PayType=payment.PayType,CheckNum=payment.CheckNum,PayNote=payment.PayNote } });
			}
			accountFacts.Entries=accountFacts.Entries.OrderBy(x => x.Date).ToList();
			foreach(B.Commlog commlog in B.Crud.CommlogCrud.SelectMany("SELECT * FROM commlog WHERE PatNum IN("+patNums+")")) {
				accountFacts.CommLog.Add(new AccountCommRow { Type="Commlog",Number=commlog.CommlogNum,PatNum=commlog.PatNum,DateTime=PracticeClock.ToApi(commlog.CommDateTime),Note=commlog.Note,CommType=commlog.CommType,
					CommSource=commlog.CommSource.ToString(),Mode=commlog.Mode_.ToString() });
			}
			accountFacts.PopUps=B.Popups.GetForPatient(patient);
			return accountFacts;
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
					foreach(B.Patient patient in new[] { _anna,_ben,_olga }) {
						_dictFacts[patient.PatNum]=GetFacts(patient);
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
				return patNum==0 ? "nobody" : new[] { _anna,_ben,_olga }.First(x => x.PatNum==patNum).FName;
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
					accountFacts.Entries.Add(new AccountEntry { Type="Adjustment",PatNum=patient.PatNum,ProvNum=_provNum,Date=DateOnly.FromDateTime(DateTime.Today.AddDays(-daysAgo)),Charge=charge,
						Adjustment=new AccountEntryAdjustment { AdjNum=900000+accountFacts.Entries.Count,AdjType=_adjType } });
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
				(B.Patient patient,bool isFamily)[] arrayAsked=new[] { (_anna,false),(_ben,false),(_anna,true),(_olga,false) };
				List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.Show(_olga);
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

		///<summary>What the window's thread asks the database for one account.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAccountFromTheApi_AsksTheDatabaseNothing() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_olga);//what is read once per start is read
				moduleRig.Show(_ben);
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
					moduleRig.Show(_anna);
				}
				finally {
					QueryMonitor.Monitor=null;//this thread's own
				}
				Assert.AreEqual("",string.Join("\n",listCommands));
			});
		}
		#endregion Both ways

		#region Asking and showing
		[TestMethod]
		[Timeout(180000)]
		public void WhileAnAccountIsOnTheWay_NothingWorksOnTheOneBefore_AndTheWindowDoesNotWait() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_anna);
				moduleRig.ListTold.Clear();
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				moduleRig.Module.ModuleSelected(_olga.PatNum);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000,"It does not wait for the answer: "+stopwatch.ElapsedMilliseconds);
				Assert.IsNull(moduleRig.Shown,"No command has the patient before any more.");
				Assert.AreEqual(ScreenLoadNoticeKind.Waiting,moduleRig.Notice!.Kind);
				Assert.IsTrue(moduleRig.Notice.Visible);
				Assert.AreEqual(moduleRig.Module.ClientRectangle,moduleRig.Notice.Bounds,"Every click ends on it.");
				Assert.IsTrue(moduleRig.Grid("gridAccount").ListGridRows.Count>0,"The old content stays for the moment.");
				moduleRig.Pump(700);
				Assert.AreEqual(ScreenLoadNoticeKind.Loading,moduleRig.Notice.Kind);
				Assert.AreEqual(0,moduleRig.Grid("gridAccount").ListGridRows.Count);
				Assert.IsFalse(moduleRig.GetText().Contains("Sample",StringComparison.Ordinal),moduleRig.GetText());
				Assert.AreEqual(0,moduleRig.ListTold.Count,string.Join(", ",moduleRig.ListTold));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Notice.Visible);
				Assert.AreEqual(_olga.PatNum,moduleRig.Shown!.PatNum);
				CollectionAssert.AreEqual(new[] { "refreshed Olga" },moduleRig.ListTold);
				//No answer at all
				moduleRig.Practice.HoldReads=null;
				moduleRig.Practice.IsDown=true;
				moduleRig.Module.ModuleSelected(_anna.PatNum);
				moduleRig.WaitUntil(() => moduleRig.Notice.Text.StartsWith("The account cannot be shown now.",StringComparison.Ordinal),"the reason");
				Assert.AreEqual(0,moduleRig.Grid("gridAccount").ListGridRows.Count);
				moduleRig.Practice.IsDown=false;
				moduleRig.WaitShown();
				Assert.AreEqual(_anna.PatNum,moduleRig.Shown!.PatNum);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void SomebodyChosenInTheModule_IsLoadedFirst_AndThenToldToTheMainWindow() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_anna);
				moduleRig.TakeCalls();
				moduleRig.ListTold.Clear();
				GridOD gridOD=moduleRig.Grid("gridAcctPat");
				int row=gridOD.ListGridRows.FindIndex(x => x.Tag is B.Patient patient && patient.PatNum==_ben.PatNum);
				gridOD.SetAll(false);
				gridOD.SetSelected(row,true);
				moduleRig.Call("gridAcctPat_CellClick",gridOD,new ODGridClickEventArgs(0,row,MouseButtons.Left));
				Assert.AreEqual(0,moduleRig.ListTold.Count);
				moduleRig.WaitShown();
				CollectionAssert.AreEqual(new[] { "selected Ben","refreshed Ben" },moduleRig.ListTold);
				CollectionAssert.AreEqual(new[] { "GET /accountmodules/"+_ben.PatNum },moduleRig.TakeCalls());
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void RefreshingWhatIsShown_CostsNoCall_TheButtonAsks_AndLeavingAndComingBackIsAnOpening() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				Assert.IsTrue(moduleRig.Module.IsFollowingApi);
				moduleRig.Show(_anna);
				moduleRig.TakeCalls();
				moduleRig.Show(_anna);
				Assert.AreEqual(0,moduleRig.TakeCalls().Count);
				moduleRig.Call("butRefresh_Click",null,EventArgs.Empty);
				moduleRig.WaitShown();
				Assert.AreEqual(1,moduleRig.TakeCalls().Count);
				moduleRig.Module.ModuleUnselected();
				Assert.IsNull(moduleRig.Shown);
				Assert.AreEqual(0,moduleRig.Grid("gridAccount").ListGridRows.Count);
				moduleRig.Show(_anna);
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
				moduleRig.Show(_anna);
				moduleRig.ListTold.Clear();
				moduleRig.FactsOf(_ben).Members.First(x => x.PatNum==_ben.PatNum).PatStatus=B.PatientStatus.Deleted;
				moduleRig.Module.ModuleSelected(_ben.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsNull(moduleRig.Shown);
				Assert.IsFalse(moduleRig.Notice!.Visible);
				moduleRig.ListTold.Clear();
				moduleRig.Practice!.CodeRefusal="patient_archived";
				moduleRig.Module.ModuleSelected(_olga.PatNum);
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
				moduleRig.Module.ModuleSelected(_anna.PatNum);
				Assert.IsTrue(moduleRig.Module.IsBringingPopups(_anna.PatNum));
				Assert.IsFalse(moduleRig.Module.IsBringingPopups(_ben.PatNum));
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
				moduleRig.Show(_olga);
				GridOD gridOD=moduleRig.Grid("gridAccount");
				gridOD.SetAll(false);
				gridOD.SetSelected(20,true);
				gridOD.ScrollValue=gridOD.ListGridRows[18].State.YPos+3;
				string textSelected=string.Join("|",gridOD.ListGridRows[20].Cells.Select(x => x.Text));
				moduleRig.Note.Text="Half a sentence";
				moduleRig.SomebodyAdds(_olga,777,daysAgo:200);//before all the others
				moduleRig.WaitUntil(() => gridOD.ListGridRows.Count==61,"the change");
				CollectionAssert.AreEqual(new[] { 21 },gridOD.SelectedIndices);
				Assert.AreEqual(textSelected.Split('|')[0],gridOD.ListGridRows[21].Cells[0].Text);
				Assert.AreEqual(gridOD.ListGridRows[19].State.YPos+3,gridOD.ScrollValue);
				Assert.AreEqual("Half a sentence",moduleRig.Note.Text);
				Assert.IsTrue((bool)moduleRig.GetField("IsFinNoteChanged")!,"It is still to be saved.");
				//At the end, the newest stays in sight
				gridOD.ScrollToEnd();
				moduleRig.SomebodyAdds(_olga,888,daysAgo:0);
				moduleRig.WaitUntil(() => gridOD.ListGridRows.Count==62,"the second change");
				int scrollValue=gridOD.ScrollValue;
				gridOD.ScrollToEnd();
				Assert.AreEqual(gridOD.ScrollValue,scrollValue);
			});
		}

		///<summary>A command takes the rows that were there when its window opened.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhileADialogIsOpen_TheRowsStay_AndTheChangeComesAfterIt() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				SaveThroughApi();
				moduleRig.Show(_olga);
				GridOD gridOD=moduleRig.Grid("gridAccount");
				moduleRig.Window.Enabled=false;//what a dialog does to the window it is over
				moduleRig.TakeCalls();
				moduleRig.SomebodyAdds(_olga,777,daysAgo:1);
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
				moduleRig.Show(_olga);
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

		#region The module's own faults
		///<summary>Showing the completed payment plans took the account from the family to its guarantor.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		[Timeout(180000)]
		public void ShowingCompletedPaymentPlans_LeavesTheEntireFamilySelected(bool isApi) {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi);
				moduleRig.Show(_anna,isSelectingFamily:true);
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
				B.DataCore.NonQ("UPDATE patient SET SuperFamily="+_anna.PatNum);
				B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeatureSuperfamilies,true);
				B.Prefs.RefreshCache();
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:false);
					moduleRig.Show(_ben);
					CheckBox checkBox=(CheckBox)moduleRig.GetField("checkUseSuperFam")!;
					checkBox.Checked=true;
					Assert.AreEqual("SuperFamily",moduleRig.Grid("gridAcctPat").Title);
					moduleRig.ListTold.Clear();
					checkBox.Checked=false;
					Assert.AreEqual("Patients",moduleRig.Grid("gridAcctPat").Title);
					Assert.AreEqual(_ben.PatNum,moduleRig.Shown!.PatNum);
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
		#endregion The module's own faults
	}
}
