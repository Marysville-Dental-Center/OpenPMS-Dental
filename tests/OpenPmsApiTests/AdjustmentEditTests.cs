// READS-PAYMENTS, piece P1 (docs/port-notes/READS-PAYMENTS.md): Edit Adjustment and Select Adjustment, read once from a scratch database and once from the stand-in of the API: the same window; what each asks;
// what it shows before the answer and without one; a save with the version that the window read; and the search of Edit Multiple Repeating Charges. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Crud=OpenPmsDentalBusiness.Crud;
using PayPlan=OpenPmsDentalBusiness.PayPlan;

namespace OpenPmsApi.Tests {
	///<summary>The window's answer, made of the rows that the test holds.</summary>
	internal sealed class AdjustmentPractice:ScreenPractice {
		private const string PATH="/api/v1/adjustments/";
		///<summary>AdjNum (0 for a new one) and the filters.</summary>
		public Func<long,Dictionary<string,string>,JsonObject?> FuncMake=(adjNum,dictQuery) => null;

		public AdjustmentPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith(PATH) && (path.EndsWith("/Edit") || path==PATH+"NewEdit");
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			return FuncMake(path==PATH+"NewEdit" ? 0 : long.Parse(path.Substring(PATH.Length).Split('/')[0]),dictQuery);
		}
	}

	[TestClass]
	public class AdjustmentEditTests {
		private const string CODE="T0141";
		private const string ADJUSTMENTS="adjustments";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateProc=DateTime.Today.AddDays(-6);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNum;
		private static long _adjTypeNeg;
		private static Patient _patient=null!;
		private static Procedure _procedure=null!;
		private static Procedure _procedureOther=null!;
		private static PaySplit _paySplit=null!;
		private static long _payPlanNum;
		///<summary>On a procedure; paid by a split; on a payment plan; on nothing.</summary>
		private static readonly Dictionary<string,Adjustment> _dictAdjustments=new Dictionary<string,Adjustment>();

		#region The practice
		private static void AddAdjustment(string note,double amount,long procNum,int days) {
			Adjustment adjustment=new Adjustment { PatNum=_patient.PatNum,AdjType=amount<0 ? _adjTypeNeg : Defs.GetPositiveAdjTypes()[0].DefNum,AdjAmt=amount,AdjDate=DateTime.Today.AddDays(days),ProcNum=procNum,
				ProcDate=procNum==0 ? DateTime.Today.AddDays(days) : _dateProc,ProvNum=_provNum,AdjNote=note,DateEntry=DateTime.Today };
			_dictAdjustments[note]=Crud.AdjustmentCrud.SelectOne(Crud.AdjustmentCrud.Insert(adjustment));
		}

		private static Procedure AddProc(double fee,string toothNum) {
			return Crud.ProcedureCrud.SelectOne(Crud.ProcedureCrud.Insert(new Procedure { PatNum=_patient.PatNum,ProcStatus=ProcStat.C,CodeNum=ProcedureCodes.GetProcCode(CODE).CodeNum,ProcDate=_dateProc,ProvNum=_provNum,
				ProcFee=fee,UnitQty=1,ToothNum=toothNum,DiscountPlanAmt=-1 }));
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsAdjEdit").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Prefs.UpdateBoolNoCache(PrefName.EasyHideDentalSchools,true);
			Cache.Refresh(InvalidType.AllLocal);
			_provNum=Crud.ProviderCrud.Insert(new Provider { Abbr="DocA",LName="Sample",FName="Dana" });
			Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=CODE,Descript="Sample filling",AbbrDesc="Fill",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			Cache.Refresh(InvalidType.AllLocal);
			_adjTypeNeg=Defs.GetNegativeAdjTypes()[0].DefNum;
			_patient=new Patient { LName="Sampleton",FName="Dora",Preferred="Dee",PatStatus=PatientStatus.Patient,PriProv=_provNum,Birthdate=new DateTime(1985,6,7),BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
			_patient=Patients.GetPat(_patient.PatNum);
			_procedure=AddProc(100,"3");
			_procedureOther=AddProc(70,"5");
			//The first has 30 paid with 10 written off, 6 expected and 20 of the patient: 34 are left before its adjustments.
			foreach(ClaimProc claimProc in new[] { new ClaimProc { Status=ClaimProcStatus.Received,InsPayAmt=30,WriteOff=10 },new ClaimProc { Status=ClaimProcStatus.NotReceived,InsPayEst=6 } }) {
				claimProc.ProcNum=_procedure.ProcNum;
				claimProc.PatNum=_patient.PatNum;
				claimProc.ProvNum=_provNum;
				claimProc.ProcDate=claimProc.DateCP=_dateProc;
				claimProc.InsEstTotalOverride=claimProc.WriteOffEst=claimProc.WriteOffEstOverride=-1;
				Crud.ClaimProcCrud.Insert(claimProc);
			}
			AddAdjustment("On a procedure",-12.5,_procedure.ProcNum,-3);
			AddAdjustment("Another on it",-5,_procedure.ProcNum,-2);
			AddAdjustment("Paid",25,_procedureOther.ProcNum,-4);
			AddAdjustment("On a plan",15,_procedureOther.ProcNum,-5);
			AddAdjustment("Free, later",-8,0,-1);
			AddAdjustment("Free, earlier",-9,0,-9);
			long payNum=Crud.PaymentCrud.Insert(new Payment { PatNum=_patient.PatNum,PayDate=DateTime.Today.AddDays(-1),PayAmt=30,DateEntry=DateTime.Today });
			Crud.PaySplitCrud.Insert(new PaySplit { PayNum=payNum,PatNum=_patient.PatNum,ProcNum=_procedure.ProcNum,SplitAmt=20,DatePay=DateTime.Today.AddDays(-1),ProvNum=_provNum });
			_paySplit=new PaySplit { PayNum=payNum,PatNum=_patient.PatNum,AdjNum=_dictAdjustments["Paid"].AdjNum,SplitAmt=10,DatePay=DateTime.Today.AddDays(-1),ProvNum=_provNum };
			_paySplit.SplitNum=Crud.PaySplitCrud.Insert(_paySplit);
			_payPlanNum=Crud.PayPlanCrud.Insert(new PayPlan { PatNum=_patient.PatNum,Guarantor=_patient.PatNum,IsDynamic=true,PayPlanDate=DateTime.Today });
			Crud.PayPlanLinkCrud.Insert(new PayPlanLink { PayPlanNum=_payPlanNum,LinkType=PayPlanLinkType.Adjustment,FKey=_dictAdjustments["On a plan"].AdjNum });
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

		#region The answer
		///<summary>As the API works them out, in figures of its own: nothing here is read from the database.</summary>
		private static JsonObject? MakeProcedure(long procNum,long adjNum) {
			if(procNum==0) {
				return null;
			}
			bool isFirst=procNum==_procedure.ProcNum;
			decimal adjusted=_dictAdjustments.Values.Where(x => x.ProcNum==procNum && x.AdjNum!=adjNum).Sum(x => (decimal)x.AdjAmt);
			Procedure procedure=isFirst ? _procedure : _procedureOther;
			return ScreenPractice.ToNode(new AdjustedProcedure { ProcNum=procNum,ProcDate=DateOnly.FromDateTime(_dateProc),ProcStatus="C",ProvNum=_provNum,ClinicNum=null,CodeNum=procedure.CodeNum,ToothNum=procedure.ToothNum,Surf="",
				Fee=isFirst ? 100 : 70,WriteOff=isFirst ? 10 : 0,InsPaid=isFirst ? 30 : 0,InsEst=isFirst ? 6 : 0,PatientPaid=isFirst ? 20 : 0,Adjusted=adjusted,PatientPortion=(isFirst ? 34 : 70)+adjusted });
		}

		private static JsonObject? MakeWindow(LedgerApiKit ledgerApiKit,long adjNum,Dictionary<string,string> dictQuery) {
			Adjustment? adjustment=_dictAdjustments.Values.FirstOrDefault(x => x.AdjNum==adjNum);
			if(adjNum>0 && adjustment==null) {
				return null;
			}
			JsonObject jsonObject=ScreenPractice.ToNode(new AdjustmentEditWindow { PatNum=_patient.PatNum,Covers=new Covers { PatNums=new List<long> { _patient.PatNum } },
				Patients=new List<AccountPerson> { new AccountPerson { PatNum=_patient.PatNum,Guarantor=_patient.Guarantor,LName=_patient.LName,FName=_patient.FName,Preferred=_patient.Preferred,IsInFamily=true,PatStatus="Patient" } },
				PayPlanNums=adjustment==_dictAdjustments["On a plan"] ? new List<long> { _payPlanNum } : new List<long>(),
				Splits=adjustment!=_dictAdjustments["Paid"] ? new List<AccountChargeSplit>() : new List<AccountChargeSplit> { new AccountChargeSplit { SplitNum=_paySplit.SplitNum,PayNum=_paySplit.PayNum,
					DatePay=DateOnly.FromDateTime(_paySplit.DatePay),ProvNum=_paySplit.ProvNum,Amount=10 } } });
			if(adjustment!=null) {
				JsonObject jsonObjectStored=ledgerApiKit.GetStored(ADJUSTMENTS,adjNum);
				jsonObject["Adjustment"]=jsonObjectStored.DeepClone();
				jsonObject["RowETag"]=FakeSetupListsApi.ETagOf(jsonObjectStored);
			}
			jsonObject["Procedure"]=MakeProcedure(dictQuery.TryGetValue("ProcNum",out string? text) ? long.Parse(text) : adjustment?.ProcNum??0,adjNum);
			return jsonObject;
		}
		#endregion The answer

		#region The rig
		///<summary>The program with one of the two ways to read.</summary>
		private sealed class Rig:IDisposable {
			public readonly LedgerApiKit? Kit;
			public readonly AdjustmentPractice Practice=null!;
			private readonly ApiEventStream? _apiEventStream;

			public Rig(bool isApi) {
				ScratchDb.Connect(_dbName);
				Userod userod=Userods.GetFirstOrDefault(x => !x.IsHidden);
				if(isApi) {
					Kit=new LedgerApiKit(userod);
					foreach(Adjustment adjustment in _dictAdjustments.Values) {
						Kit.Store(ADJUSTMENTS,adjustment.AdjNum,adjustment);
					}
					Kit.ServeUpdate(ApiOperations.UpdateAdjustment,ADJUSTMENTS);
					Kit.ServeDelete(ApiOperations.DeleteAdjustment,ADJUSTMENTS);
					Practice=new AdjustmentPractice(Kit.Server) { FuncMake=(adjNum,dictQuery) => MakeWindow(Kit,adjNum,dictQuery) };
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Ledger;
				}
				Security.CurUser=userod;
			}

			///<summary>Method, operation's path and filters of what was sent, and forgets them.</summary>
			public string TakeAsked() {
				string asked=string.Join("\n",Kit!.Server.GetRequests().Select(x => (x.Method=="GET" ? "" : x.Method+" ")+Uri.UnescapeDataString(x.PathAndQuery).Substring("/api/v1".Length)));
				Kit.Server.ClearRequests();
				return asked;
			}

			public void Dispose() {
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				Kit?.Dispose();
			}
		}

		private static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static void Pump(int ms=300) {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static bool IsFilled(FormAdjust form) {
			return WindowRig.Get<bool>(form,"_isFilled");
		}

		///<summary>Opens the window without showing it. isFilledAwaited: until the answer is in it. Returns the message boxes that came.</summary>
		private static List<string> InWindow(Func<FormAdjust> funcMake,Action<FormAdjust> action,bool isFilledAwaited=true) {
			return WindowRig.Run(() => {
				using FormAdjust form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Get<LayoutManagerForms>(form,"LayoutManager").SetPanelClient(form);//as before the Load of a window that is shown
				WindowRig.Call(form,"FormAdjust_Load");
				if(isFilledAwaited && ApiRouting.IsReadInThisBuild(ApiArea.Ledger)) {
					WaitUntil(() => IsFilled(form),"the window");
				}
				action(form);
			});
		}

		private static Func<FormAdjust> Stored(string note) {
			return () => FormAdjust.CreateFor(_dictAdjustments[note].AdjNum)!;
		}

		private static FormAdjust MakeNew(long procNum) {
			return new FormAdjust(_patient,new Adjustment { PatNum=_patient.PatNum,AdjDate=DateTime.Today,ProcDate=procNum==0 ? DateTime.Today : _dateProc,ProvNum=_provNum,ProcNum=procNum,DateEntry=DateTime.Today }) { IsNew=true };
		}

		private static Control GetControl(Form form,string name) {
			return WindowRig.Get<Control>(form,name);
		}

		///<summary>Every control's text, whether it can be used, and the rows and the selection of every list and grid.</summary>
		internal static List<string> Describe(Form form) {
			List<string> listLines=new List<string> { "title="+form.Text };
			void Add(Control control) {
				if(control is ScreenNoticePanel) {
					return;
				}
				if(control.Name!="") {
					listLines.Add(control.Name+"="+control.Text+(control.Enabled ? "" : " (disabled)"));
				}
				if(control is GridOD grid) {
					listLines.AddRange(grid.ListGridRows.Select((x,i) => control.Name+"["+i+"]="+string.Join("|",x.Cells.Select(y => y.Text))));
				}
				if(control is OpenPmsDental.UI.ListBox listBox) {
					listLines.Add(control.Name+".SelectedIndex="+listBox.SelectedIndex+" of "+listBox.Items.Count);
				}
				if(control is OpenPmsDental.UI.ComboBox comboBox) {
					listLines.Add(control.Name+".SelectedIndex="+(comboBox.SelectionModeMulti ? string.Join(",",comboBox.SelectedIndices) : comboBox.SelectedIndex.ToString()));
				}
				foreach(Control controlChild in control.Controls) {
					Add(controlChild);
				}
			}
			foreach(Control control in form.Controls) {
				Add(control);
			}
			return listLines;
		}

		internal static void AssertSame(List<string>[] arrayLines) {
			List<string> listOnlyDb=arrayLines[0].Except(arrayLines[1]).ToList();
			List<string> listOnlyApi=arrayLines[1].Except(arrayLines[0]).ToList();
			Assert.AreEqual("",string.Join("\n",listOnlyDb.Select(x => "database: "+x).Concat(listOnlyApi.Select(x => "API: "+x))));
		}
		#endregion The rig

		#region Edit Adjustment, what can be done with it
		///<summary>A fault: the figures of the procedure enabled Detach again, so an adjustment that a payment is on was taken off its procedure.</summary>
		[TestMethod]
		public void WithAPaymentOrAPlanOnIt_ItCannotBeDetached() {
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				foreach(string note in _dictAdjustments.Keys) {
					InWindow(Stored(note),form => {
						bool isHeld=note=="Paid" || note=="On a plan";
						Assert.AreEqual(!isHeld,GetControl(form,"butDetachProc").Enabled,note);
						Assert.AreEqual(!isHeld,GetControl(form,"butAttachProc").Enabled,note);
						GetControl(form,"textAmount").Text="7";
						typeof(FormAdjust).GetMethod("FillProcedure",FLAGS)!.Invoke(form,null);
						Assert.AreEqual(!isHeld,GetControl(form,"butDetachProc").Enabled,note);
					});
				}
			}
		}
		#endregion Edit Adjustment, what can be done with it

		#region Edit Adjustment, before the answer and without one
		[TestMethod]
		public void UntilTheAnswerIsThere_NothingCanBeUsed() {
			using Rig rig=new Rig(isApi:true);
			using ManualResetEventSlim holdReads=new ManualResetEventSlim();
			rig.Practice.HoldReads=holdReads;
			InWindow(Stored("Paid"),form => {
				WaitUntil(() => rig.Practice.IsReading,"the question");
				Assert.IsFalse(IsFilled(form));
				Assert.IsFalse(GetControl(form,"butOK").Enabled);
				Assert.IsFalse(GetControl(form,"textAmount").Enabled);
				Assert.AreEqual("",GetControl(form,"textNote").Text);
				holdReads.Set();
				WaitUntil(() => IsFilled(form),"the window");
				Assert.IsTrue(GetControl(form,"butOK").Enabled);
				Assert.IsTrue(GetControl(form,"textAmount").Enabled);
			},isFilledAwaited:false);
		}

		[TestMethod]
		public void WithoutAnAnswer_TheWindowSaysWhy_AndFillsByItself() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.IsDown=true;
			InWindow(Stored("Paid"),form => {
				WaitUntil(() => GetControl(form,"butOK").Parent!.Controls.OfType<ScreenNoticePanel>().Single().Text.Contains("The adjustment cannot be shown now."),"the reason");
				Assert.IsFalse(GetControl(form,"butOK").Enabled);
				rig.Practice.IsDown=false;
				WaitUntil(() => IsFilled(form),"the window by itself");
				Assert.AreEqual("Paid",GetControl(form,"textNote").Text);
			},isFilledAwaited:false);
		}

		[TestMethod]
		public void AnAdjustmentThatIsGone_IsSaid_AndTheWindowCloses() {
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InWindow(() => FormAdjust.CreateFor(_dictAdjustments["Free, earlier"].AdjNum+1000)!,form => {
				WaitUntil(() => form.DialogResult==DialogResult.Cancel,"the end of the window");
				Assert.IsFalse(IsFilled(form));
			},isFilledAwaited:false);
			StringAssert.Contains(listMessages.Single(),"The adjustment does not exist any more.");
		}
		#endregion Edit Adjustment, before the answer and without one

		#region Edit Adjustment, at work
		///<summary>One request: the window has the version already.</summary>
		[TestMethod]
		public void Save_AndDelete_TakeTheVersionThatTheWindowRead() {
			using Rig rig=new Rig(isApi:true);
			string path="/adjustments/"+_dictAdjustments["Free, later"].AdjNum;
			InWindow(Stored("Free, later"),form => {
				rig.TakeAsked();
				GetControl(form,"textAmount").Text="7.25";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
				Pump();
				Assert.AreEqual("PUT "+path,rig.TakeAsked());
				Assert.AreEqual(-7.25,(double)rig.Kit!.GetStored(ADJUSTMENTS,_dictAdjustments["Free, later"].AdjNum)["AdjAmt"]!);
			});
			InWindow(Stored("Free, later"),form => {
				rig.TakeAsked();
				WindowRig.Call(form,"butDelete_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
				Pump();
				Assert.AreEqual("DELETE "+path,rig.TakeAsked());
				Assert.IsFalse(rig.Kit!.IsStored(ADJUSTMENTS,_dictAdjustments["Free, later"].AdjNum));
			});
		}

		[TestMethod]
		public void WhatSomebodyElseChanged_IsNotSavedOver() {
			using Rig rig=new Rig(isApi:true);
			long adjNum=_dictAdjustments["Free, later"].AdjNum;
			List<string> listMessages=InWindow(Stored("Free, later"),form => {
				rig.Kit!.GetStored(ADJUSTMENTS,adjNum)["AdjNote"]="Another note";
				GetControl(form,"textAmount").Text="7.25";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
				Assert.AreEqual(-8,(double)rig.Kit.GetStored(ADJUSTMENTS,adjNum)["AdjAmt"]!);
				Assert.AreEqual("7.25",GetControl(form,"textAmount").Text);
			});
			StringAssert.Contains(listMessages.Single(),"adjustment");
		}

		[TestMethod]
		public void WithAPaymentOrAPlanOnIt_ItCannotBeDeleted() {
			using Rig rig=new Rig(isApi:true);
			foreach((string note,string text) in new[] { ("Paid","payment split"),("On a plan","payment plan") }) {
				List<string> listMessages=InWindow(Stored(note),form => {
					rig.TakeAsked();
					WindowRig.Call(form,"butDelete_Click");
					Assert.AreEqual(DialogResult.None,form.DialogResult);
					Assert.AreEqual("",rig.TakeAsked());
				});
				StringAssert.Contains(listMessages.Single(),text);
			}
		}
		#endregion Edit Adjustment, at work

		#region Select Adjustment
		private static void InPicker(Action<FormAdjustmentPicker> action) {
			WindowRig.Run(() => {
				using FormAdjustmentPicker form=new FormAdjustmentPicker(_patient.PatNum,isUnattachedMode:true,clinicNum:0,provNum:_provNum,patient:_patient);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,"FormAdjustmentPicker_Load");
				action(form);
			});
		}

		///<summary>By number, as the API lists them.</summary>
		private static void ServeList(Rig rig) {
			rig.Kit!.Api.Documents["/adjustments"]=new JsonObject { ["Items"]=ScreenPractice.ToArray(_dictAdjustments.Where(x => x.Key!="Paid" && x.Key!="On a plan").OrderBy(x => x.Value.AdjNum)
				.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<Adjustment>(),x.Value))),["Next"]=null };
		}

		[TestMethod]
		public void SelectAdjustment_IsTheSameWindow_InOneCall() {
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					ServeList(rig);
				}
				InPicker(form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count>0,"the adjustments");
					Pump();
					CollectionAssert.AreEqual(new[] { "Free, earlier","Free, later" },grid.ListGridRows.Select(x => ((Adjustment)x.Tag).AdjNote).ToList());
					Assert.IsTrue(grid.ListGridRows.All(x => x.Cells[1].Text=="Dee"));
					arrayLines[i]=Describe(form);
					if(i==1) {
						string asked=rig.TakeAsked();
						StringAssert.StartsWith(asked,"/adjustments?");
						StringAssert.Contains(asked,"PatNum="+_patient.PatNum);
						StringAssert.Contains(asked,"Unattached=true");
						Assert.IsFalse(asked.Contains('\n'),asked);
					}
				});
			}
			AssertSame(arrayLines);
		}

		[TestMethod]
		public void SelectAdjustment_WithoutAnAnswer_SaysWhy() {
			using Rig rig=new Rig(isApi:true);
			rig.Kit!.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(403,"forbidden","Not now.");
			ServeList(rig);
			InPicker(form => {
				Control controlOK=GetControl(form,"butOK");
				Assert.IsFalse(controlOK.Enabled);
				WaitUntil(() => controlOK.Parent!.Controls.OfType<ScreenNoticePanel>().Single().Text.Contains("The adjustments cannot be shown now."),"the reason");
				Assert.IsFalse(controlOK.Enabled);
				Assert.AreEqual(0,WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count);
			});
		}
		#endregion Select Adjustment

		#region Edit Multiple Repeating Charges
		///<summary>The preview says which charges there are; without a Yes nothing more is sent.</summary>
		[TestMethod]
		public void ManyRepeatingCharges_AreLookedForByAPreview() {
			using Rig rig=new Rig(isApi:true);
			JsonArray jsonArray=new JsonArray();
			rig.Kit!.Api.Serve(ApiOperations.UpdateRepeatChargeAmounts,call => {
				Assert.IsTrue((bool)call.Body["PreviewOnly"]!);
				Assert.AreEqual("Both",(string?)call.Body["Which"]);
				return new JsonObject { ["Changed"]=jsonArray.DeepClone(),["LedgerSaveNum"]=0 };
			});
			List<string> Run() {
				return WindowRig.Run(() => {
					using FormRepeatChargeEditMulti form=new FormRepeatChargeEditMulti();
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					WindowRig.Call(form,"FormRepeatChargeEditMulti_Load");
					GetControl(form,"textProcCode").Text=CODE;
					GetControl(form,"textChargeAmount").Text="45";
					GetControl(form,"textChargeAmountNew").Text="50";
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboIsEnabled").SelectedIndex=2;
					WindowRig.Call(form,"butRun_Click");
					Assert.IsFalse(form.Enabled,"nothing can be changed meanwhile");
					WaitUntil(() => form.Enabled,"the answer");
					Pump();
				});
			}
			StringAssert.Contains(Run().Single(),"There are no repeat charges to update for given criteria.");
			jsonArray.Add(new JsonObject { ["RepeatChargeNum"]=61,["PatNum"]=_patient.PatNum,["IsEnabled"]=true,
				["PatientName"]=ScreenPractice.ToNode(new PatientNames { PatNum=_patient.PatNum,LName="Sampleton",FName="Dora" }) });
			rig.TakeAsked();
			string question=Run().Single();
			foreach(string part in new[] { "will be changed: 1.","$45.00 becomes $50.00","This cannot be undone." }) {
				StringAssert.Contains(question,part);
			}
			Assert.AreEqual("POST /repeatcharges/ChangeAmounts",rig.TakeAsked());
			rig.Kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"validation_failed","SuperFamilyHead is no patient.");
			Assert.AreEqual(1,Run().Count);
		}

		///<summary>A mistyped amount counted as 0: every charge of the code would have become free. A mistyped date counted as every date, and letters for the super family's head ended the program.</summary>
		[TestMethod]
		public void ManyRepeatingCharges_WithSomethingMistyped_AreNotLookedFor() {
			using Rig rig=new Rig(isApi:true);
			rig.Kit!.Api.Serve(ApiOperations.UpdateRepeatChargeAmounts,call => new JsonObject { ["Changed"]=new JsonArray(),["LedgerSaveNum"]=0 });
			foreach((string control,string text,string said) in new[] { ("textChargeAmount","45..0","Please fix data entry errors first."),("textChargeAmountNew","5O","Please fix data entry errors first."),
				("textDateStart","13/45/2026","Please fix data entry errors first."),("textPatNumSuperFamilyHead","12a","Please enter a valid PatNum.") })
			{
				rig.TakeAsked();
				List<string> listMessages=WindowRig.Run(() => {
					using FormRepeatChargeEditMulti form=new FormRepeatChargeEditMulti();
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					WindowRig.Call(form,"FormRepeatChargeEditMulti_Load");
					GetControl(form,"textProcCode").Text=CODE;
					GetControl(form,"textChargeAmount").Text="45";
					GetControl(form,"textChargeAmountNew").Text="50";
					GetControl(form,control).Text=text;
					WindowRig.Call(form,"butRun_Click");
					WaitUntil(() => form.Enabled,"the answer");
					Pump();
				});
				StringAssert.Contains(listMessages.Single(),said,control);
				Assert.AreEqual("",rig.TakeAsked(),control);
			}
		}
		#endregion Edit Multiple Repeating Charges
	}
}
