// READS-ACCOUNTPAY (docs/port-notes/READS-ACCOUNTPAY.md): Edit Adjustment, read from a scratch database and from the stand-in of the OpenPMS API over the same rows: the same texts and the same picture, one call,
// and no question to the database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AdjustmentReadTests {
		private static readonly DateTime _date=new DateTime(2026,11,20);
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static B.Patient _patient=null!;
		private static long _defNumPos;
		private static long _defNumNeg;
		private static long _defNumDiscountPlan;
		private static long _procNum;
		private static long _procNumOther;
		private static long _provNumOther;
		///<summary>On a procedure.</summary>
		private static long _adjNumProc;
		///<summary>With a payment split on it.</summary>
		private static long _adjNumPaid;
		private static long _adjNumPayPlan;
		private static long _adjNumDiscountPlan;
		private static long _adjNumAlone;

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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsAdjustments").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			Fill();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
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
			ClaimWindowRig.UsePracticeTime();
		}

		private static B.Patient AddPatient(string fName,long guarantor,long clinicNum) {
			B.Patient patient=new B.Patient { LName="Sampleton",FName=fName,PatStatus=B.PatientStatus.Patient,PriProv=B.Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,ClinicNum=clinicNum,
				BillingType=B.Defs.GetDefsForCategory(B.DefCat.BillingTypes,true)[0].DefNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=guarantor==0 ? patient.PatNum : guarantor;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private static long AddType(string name,string sign,int order) {
			return Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.AdjTypes,ItemName=name,ItemValue=sign,ItemOrder=order });
		}

		private static long AddProcedure(double fee,string toothNum,int units) {
			return Crud.ProcedureCrud.Insert(new B.Procedure { PatNum=_patient.PatNum,ProcDate=_date.AddDays(-10),ProcStatus=B.ProcStat.C,ProcFee=fee,UnitQty=units,ToothNum=toothNum,ProvNum=_patient.PriProv,
				CodeNum=B.ProcedureCodes.GetWhere(x => x.Descript!="").First().CodeNum });
		}

		private static long AddAdjustment(long adjType,double amount,long procNum,string note) {
			return Crud.AdjustmentCrud.Insert(new B.Adjustment { PatNum=_patient.PatNum,AdjDate=_date,AdjType=adjType,AdjAmt=amount,ProcNum=procNum,ProcDate=procNum==0 ? DateTime.MinValue : _date.AddDays(-10),
				ProvNum=_patient.PriProv,AdjNote=note });
		}

		private static void AddClaimProc(B.ClaimProcStatus claimProcStatus,double insPayAmt,double insPayEst,double writeOff) {
			Crud.ClaimProcCrud.Insert(new B.ClaimProc { PatNum=_patient.PatNum,ProcNum=_procNum,ProcDate=_date.AddDays(-10),Status=claimProcStatus,InsPayAmt=insPayAmt,InsPayEst=insPayEst,WriteOff=writeOff,WriteOffEst=-1,
				WriteOffEstOverride=-1 });
		}

		private static void Fill() {
			_provNumOther=Crud.ProviderCrud.Insert(new B.Provider { Abbr="Sample2",LName="Samplewell",FName="Ada",FeeSched=B.FeeScheds.GetFirst().FeeSchedNum });
			_defNumPos=AddType("Sample addition","+",80);
			_defNumNeg=AddType("Sample courtesy","-",81);
			_defNumDiscountPlan=AddType("Sample discount plan","dp",82);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			_patient=AddPatient("Ben",AddPatient("Anna",0,0).PatNum,0);
			_procNum=AddProcedure(100,"8",2);
			_procNumOther=AddProcedure(75,"9",1);
			AddClaimProc(B.ClaimProcStatus.Received,50,45,10);
			AddClaimProc(B.ClaimProcStatus.NotReceived,0,20,5);
			AddClaimProc(B.ClaimProcStatus.Preauth,0,99,0);
			_adjNumProc=AddAdjustment(_defNumNeg,-15,_procNum,"Sample note");
			AddAdjustment(_defNumPos,4.5,_procNum,"");
			_adjNumPaid=AddAdjustment(_defNumPos,30,0,"");
			_adjNumPayPlan=AddAdjustment(_defNumPos,40,0,"");
			_adjNumDiscountPlan=AddAdjustment(_defNumDiscountPlan,-12,_procNumOther,"");
			_adjNumAlone=AddAdjustment(_defNumNeg,-7.25,0,"");
			long payNum=Crud.PaymentCrud.Insert(new B.Payment { PatNum=_patient.PatNum,PayDate=_date,PayAmt=55,DateEntry=_date });
			Crud.PaySplitCrud.Insert(new B.PaySplit { PatNum=_patient.PatNum,PayNum=payNum,SplitAmt=25,ProcNum=_procNum,DatePay=_date,ProvNum=_patient.PriProv });
			Crud.PaySplitCrud.Insert(new B.PaySplit { PatNum=_patient.PatNum,PayNum=payNum,SplitAmt=30,AdjNum=_adjNumPaid,DatePay=_date,ProvNum=_patient.PriProv });
			long payPlanNum=Crud.PayPlanCrud.Insert(new B.PayPlan { PatNum=_patient.PatNum,Guarantor=_patient.Guarantor,PayPlanDate=_date,IsDynamic=true });
			Crud.PayPlanLinkCrud.Insert(new B.PayPlanLink { PayPlanNum=payPlanNum,LinkType=B.PayPlanLinkType.Adjustment,FKey=_adjNumPayPlan });
			B.Cache.Refresh(B.InvalidType.AllLocal);
		}
		#endregion The practice

		#region The stand-in
		///<summary>getAdjustmentEdit and getNewAdjustmentEdit over the rows that the database had when it was told last.</summary>
		private sealed class AdjustmentPractice:ScreenPractice {
			private readonly object _lockFacts=new object();
			private List<B.Adjustment> _listAdjustments=new List<B.Adjustment>();
			private List<B.Procedure> _listProcedures=new List<B.Procedure>();
			private List<B.ClaimProc> _listClaimProcs=new List<B.ClaimProc>();
			private List<B.PaySplit> _listPaySplits=new List<B.PaySplit>();
			private List<B.PayPlanLink> _listPayPlanLinks=new List<B.PayPlanLink>();
			private List<B.Patient> _listPatients=new List<B.Patient>();
			public volatile string PartMissing="";

			public AdjustmentPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
				_listAdjustments=Crud.AdjustmentCrud.SelectMany("SELECT * FROM adjustment ORDER BY AdjNum");
				_listProcedures=Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog ORDER BY ProcNum");
				_listClaimProcs=Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc ORDER BY ClaimProcNum");
				_listPaySplits=Crud.PaySplitCrud.SelectMany("SELECT * FROM paysplit ORDER BY SplitNum");
				_listPayPlanLinks=Crud.PayPlanLinkCrud.SelectMany("SELECT * FROM payplanlink");
				_listPatients=Crud.PatientCrud.SelectMany("SELECT * FROM patient ORDER BY PatNum");
			}

			protected override bool IsOfScreen(string path) {
				return path.StartsWith("/api/v1/adjustments/",StringComparison.Ordinal) && path.EndsWith("Edit",StringComparison.Ordinal);
			}

			///<summary>Somebody takes a payment on another computer. In the stand-in only: the database stays as it is.</summary>
			public void Pay(long procNum,long adjNum,double amount) {
				lock(_lockFacts) {
					_listPaySplits.Add(new B.PaySplit { SplitNum=990000+_listPaySplits.Count,PayNum=990000,PatNum=_patient.PatNum,ProcNum=procNum,AdjNum=adjNum,SplitAmt=amount,DatePay=_date,ProvNum=_patient.PriProv });
				}
				Change();
			}

			public void ChangeAdjustment(long adjNum,Action<B.Adjustment> action) {
				lock(_lockFacts) {
					action(_listAdjustments.Find(x => x.AdjNum==adjNum)!);
				}
				Change();
			}

			public void Delete(long adjNum) {
				lock(_lockFacts) {
					_listAdjustments.RemoveAll(x => x.AdjNum==adjNum);
				}
				Change();
			}

			///<summary>getAdjustment and updateAdjustment over the same rows. Returns the bodies that came.</summary>
			public List<JsonObject> ServeSaves(FakeSetupListsApi fakeSetupListsApi,long adjNum) {
				List<JsonObject> listBodies=new List<JsonObject>();
				string path="/adjustments/"+adjNum;
				fakeSetupListsApi.Documents[path]=MakeRow(adjNum);
				fakeSetupListsApi.Serve(ApiOperations.UpdateAdjustment,call => {
					listBodies.Add(call.Body);
					JsonObject jsonObject=MakeRow(adjNum);
					foreach((string name,JsonNode? jsonNode) in call.Body.Where(x => jsonObject.ContainsKey(x.Key))) {
						jsonObject[name]=jsonNode?.DeepClone();
					}
					return jsonObject;
				},_ => path);
				return listBodies;
			}

			private JsonObject MakeRow(long adjNum) {
				return ApiRowValues.ToJson(ApiRowTables.Get<B.Adjustment>(),_listAdjustments.Find(x => x.AdjNum==adjNum)!);
			}

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				long GetNum(string name) => dictQuery.TryGetValue(name,out string? value) ? long.Parse(value,CultureInfo.InvariantCulture) : 0;
				JsonObject jsonObject;
				lock(_lockFacts) {
					B.Adjustment? adjustment=null;
					if(!path.EndsWith("/NewEdit",StringComparison.Ordinal)) {
						long adjNum=long.Parse(path.Split('/')[4],CultureInfo.InvariantCulture);
						adjustment=_listAdjustments.Find(x => x.AdjNum==adjNum);
						if(adjustment==null) {
							return null;
						}
					}
					long patNum=adjustment?.PatNum??GetNum("PatNum");
					long procNum=GetNum("ProcNum")==0 ? adjustment?.ProcNum??0 : GetNum("ProcNum");
					long guarantor=_listPatients.Find(x => x.PatNum==patNum)!.Guarantor;
					List<B.PaySplit> listPaySplits=adjustment==null ? new List<B.PaySplit>() : _listPaySplits.FindAll(x => x.AdjNum==adjustment.AdjNum);
					jsonObject=new JsonObject { ["PatNum"]=patNum,["Adjustment"]=adjustment==null ? null : ApiRowValues.ToJson(ApiRowTables.Get<B.Adjustment>(),adjustment),
						["RowETag"]=adjustment==null ? null : "\"sample\"",["Procedure"]=procNum==0 ? null : MakeProcedure(procNum,adjustment?.AdjNum??0),
						["Splits"]=ToArray(listPaySplits.Select(x => new JsonObject { ["SplitNum"]=x.SplitNum,["PayNum"]=x.PayNum,["DatePay"]=ToDate(x.DatePay),["ProvNum"]=x.ProvNum,["Amount"]=(decimal)x.SplitAmt })),
						["PayPlanNums"]=new JsonArray(_listPayPlanLinks.Where(x => x.LinkType==B.PayPlanLinkType.Adjustment && x.FKey==adjustment?.AdjNum).Select(x => (JsonNode)x.PayPlanNum).ToArray()),
						["IsGuarantorInCollections"]=false,
						["Patients"]=ToArray(_listPatients.Where(x => x.PatNum==patNum || x.PatNum==guarantor).Select(x => new JsonObject { ["PatNum"]=x.PatNum,["LName"]=x.LName,["FName"]=x.FName,["MiddleI"]=x.MiddleI,
							["Preferred"]=x.Preferred,["Guarantor"]=x.Guarantor,["PriProv"]=x.PriProv,["ClinicNum"]=null,["PatStatus"]=x.PatStatus.ToString(),["IsInFamily"]=true,["IsInSuperFamily"]=false,["IsMerged"]=false })),
						["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) } };
				}
				if(PartMissing!="") {
					jsonObject.Remove(PartMissing);
				}
				return jsonObject;
			}

			private JsonObject MakeProcedure(long procNum,long adjNum) {
				B.Procedure procedure=_listProcedures.Find(x => x.ProcNum==procNum)!;
				List<B.ClaimProc> listReceived=_listClaimProcs.FindAll(x => x.ProcNum==procNum && x.Status==B.ClaimProcStatus.Received);
				List<B.ClaimProc> listSent=_listClaimProcs.FindAll(x => x.ProcNum==procNum && x.Status==B.ClaimProcStatus.NotReceived);
				decimal fee=(decimal)procedure.ProcFee*procedure.UnitQty;
				decimal insPaid=listReceived.Sum(x => (decimal)x.InsPayAmt);
				decimal insEst=listSent.Sum(x => (decimal)x.InsPayEst);
				decimal adjusted=_listAdjustments.Where(x => x.ProcNum==procNum && x.AdjNum!=adjNum).Sum(x => (decimal)x.AdjAmt);
				decimal paid=_listPaySplits.Where(x => x.ProcNum==procNum).Sum(x => (decimal)x.SplitAmt);
				return new JsonObject { ["ProcNum"]=procNum,["ProcDate"]=ToDate(procedure.ProcDate),["ProcStatus"]="C",["ProvNum"]=procedure.ProvNum,["ClinicNum"]=null,["CodeNum"]=procedure.CodeNum,
					["ToothNum"]=procedure.ToothNum,["Surf"]=procedure.Surf,["Fee"]=fee,["WriteOff"]=listReceived.Concat(listSent).Sum(x => (decimal)x.WriteOff),["InsPaid"]=insPaid,["InsEst"]=insEst,
					["Adjusted"]=adjusted,["PatientPaid"]=paid,["PatientPortion"]=fee-insPaid-listReceived.Sum(x => (decimal)x.WriteOff)-insEst+adjusted-paid };
			}

			private static string? ToDate(DateTime dateTime) {
				return dateTime.Year<1880 ? null : dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}
		}

		private sealed class Rig:ClaimWindowRig {
			public AdjustmentPractice? Practice;

			public Rig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					Route(x => Practice=new AdjustmentPractice(x));
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Ledger;
				}
				SignIn();
			}

			public new ScreenNoticePanel Notice => WindowRig.Get<ScreenNoticePanel>(WindowRig.Get<object>(WindowShown!,"_readsNotice"),"_screenNoticePanel");

			public T Get<T>(string name) where T:Control {
				return WindowRig.Get<T>(WindowShown!,name);
			}

			public void Show(long adjNum) {
				ShowAway(new FormAdjust(_patient,IsApi ? new B.Adjustment { AdjNum=adjNum,PatNum=_patient.PatNum } : B.Adjustments.GetOne(adjNum)));
				WaitFilled();
			}

			public void ShowNew(long procNum) {
				ShowAway(new FormAdjust(_patient,new B.Adjustment { PatNum=_patient.PatNum,AdjDate=_date,DateEntry=_date,ProcDate=_date,ProvNum=_patient.PriProv,ProcNum=procNum }) { IsNew=true });
				WaitFilled();
			}

			public void WaitFilled() {
				if(IsApi) {
					WaitUntil(() => WindowRig.Get<bool>(WindowShown!,"_isFilled") && !WindowRig.Get<bool>(WindowShown!,"_isAskedFor"),"the adjustment");
				}
				Pump(100);
			}

			public void AskAgain() {
				ApiScreen<AdjustmentQuestion,AdjustmentData> apiScreen=WindowRig.Get<ApiScreen<AdjustmentQuestion,AdjustmentData>>(WindowShown!,"_apiScreen");
				apiScreen.Ask(apiScreen.Question!,isAnew:true);
			}

			///<summary>As Attach does with the procedure that was chosen.</summary>
			public void Attach(long procNum) {
				WindowRig.Get<B.Adjustment>(WindowShown!,"_adjustment").ProcNum=procNum;
				WindowRig.Call(WindowShown!,"FillProcedure");
				WaitFilled();
			}
		}
		#endregion The stand-in

		private static void AssertSame(Action<Rig> action,string what,params string[] arrayTexts) {
			List<(string text,Bitmap bitmap)> listShown=new List<(string,Bitmap)>();
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				action(rig);
				rig.Draw().Dispose();//the first picture of a process can differ from its own second one
				listShown.Add((rig.GetText(),rig.Draw()));
			}
			Assert.AreEqual(listShown[0].text,listShown[1].text,what);
			Assert.AreEqual("",ClaimWindowRig.Compare(listShown[0].bitmap,listShown[1].bitmap),what);
			foreach(string text in arrayTexts) {
				StringAssert.Contains(listShown[1].text,text,what);
			}
			listShown.ForEach(x => x.bitmap.Dispose());
		}

		[TestMethod]
		[Timeout(300000)]
		public void EachKindOfAdjustment_LooksTheSame() {
			WindowRig.Run(() => {
				AssertSame(x => x.Show(_adjNumProc),"on a procedure","textProcFee: 200.00","textProcWriteoff: -15.00","textProcInsPaid: -50.00","textProcInsEst: -20.00","textProcAdj: 4.50","textProcPatPaid: -25.00",
					"textProcAdjCur: -15.00","labelProcRemain: "+84.5m.ToString("c"),"Sample note");
				AssertSame(x => x.Show(_adjNumPaid),"with a payment split","butAttachProc: Attach  "," (off)");
				AssertSame(x => x.Show(_adjNumPayPlan),"on a payment plan"," (off)");
				AssertSame(x => x.Show(_adjNumDiscountPlan),"of a discount plan","Sample discount plan");
				AssertSame(x => x.Show(_adjNumAlone),"without a procedure","textAmount: 7.25");
				AssertSame(x => x.ShowNew(0),"a new one");
				AssertSame(x => x.ShowNew(_procNum),"a new one on a procedure","textProcAdj: -10.50");
			});
		}

		///<summary>What is typed and chosen counts with the figures that are there; only another procedure is another question.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void WhatIsChosen_LooksTheSame() {
			WindowRig.Run(() => {
				void Type(Rig rig) {
					rig.ShowNew(_procNum);
					rig.Get<OpenPmsDental.UI.ListBox>("listTypeNeg").SelectedIndex=rig.Get<OpenPmsDental.UI.ListBox>("listTypeNeg").Items.Count-1;
					rig.Get<Control>("textAmount").Text="200";
					WindowRig.CallWith(rig.WindowShown!,"textAmount_Validating",new System.ComponentModel.CancelEventArgs());
				}
				AssertSame(Type,"more than is left","textProcAdjCur: -200.00","labelProcRemain: "+(-115.5m).ToString("c"));
				AssertSame(x => { Type(x); x.Attach(_procNumOther); },"another procedure","textProcFee: 75.00","textProcAdj: -12.00","labelProcRemain: "+(-137m).ToString("c"));
				AssertSame(x => { Type(x); WindowRig.Call(x.WindowShown!,"butDetachProc_Click"); },"detached","labelProcRemain:  ");
				AssertSame(x => { x.Show(_adjNumProc); x.Get<System.Windows.Forms.RadioButton>("radioPercentOfFee").Checked=true; x.Get<Control>("textAmount").Text="10"; },"a percentage of the fee",20m.ToString("c"));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AnAdjustment_IsOneCall_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				List<string> listCommands=ClaimWindowRig.Listen(() => rig.Show(_adjNumProc));
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
				CollectionAssert.AreEqual(new[] { "GET /adjustments/"+_adjNumProc+"/Edit" },rig.TakeCalls());
				listCommands=ClaimWindowRig.Listen(() => {
					rig.Get<OpenPmsDental.UI.ListBox>("listTypePos").SelectedIndex=0;
					rig.Get<Control>("textAmount").Text="1";
					WindowRig.CallWith(rig.WindowShown!,"textAmount_Validating",new System.ComponentModel.CancelEventArgs());
				});
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
				Assert.AreEqual(0,rig.TakeCalls().Count,"Today each change reads the procedure again.");
				rig.Attach(_procNumOther);
				CollectionAssert.AreEqual(new[] { "GET /adjustments/"+_adjNumProc+"/Edit?ProcNum="+_procNumOther },rig.TakeCalls());
				rig.ShowNew(_procNum);
				CollectionAssert.AreEqual(new[] { "GET /adjustments/NewEdit?PatNum="+_patient.PatNum+"&ProcNum="+_procNum },rig.TakeCalls());
			});
		}

		///<summary>What the patient paid meanwhile counts for what is left, and a split that somebody put on the adjustment keeps it on its procedure. What was typed stays.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AChangeElsewhere_ShowsInTheFigures_AndLeavesWhatWasTyped() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Show(_adjNumProc);
				rig.Get<Control>("textAmount").Text="16";
				rig.Get<Control>("textNote").Text="Typed here";
				rig.Practice!.Pay(_procNum,0,9.5);
				rig.AskAgain();
				rig.WaitUntil(() => rig.Get<Control>("textProcPatPaid").Text=="-34.50","the payment");
				Assert.AreEqual(74m.ToString("c"),rig.Get<Control>("labelProcRemain").Text);
				Assert.AreEqual("16",rig.Get<Control>("textAmount").Text);
				Assert.AreEqual("Typed here",rig.Get<Control>("textNote").Text);
				Assert.IsTrue(rig.Get<Control>("butDetachProc").Enabled);
				rig.Practice.Pay(0,_adjNumProc,1);
				rig.AskAgain();
				rig.WaitUntil(() => !rig.Get<Control>("butDetachProc").Enabled,"the split");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADeletedOne_IsSaid_AndClosesTheWindow() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Practice!.Delete(_adjNumAlone);
				Form form=new FormAdjust(null,new B.Adjustment { AdjNum=_adjNumAlone });
				rig.WindowShown=form;
				form.StartPosition=FormStartPosition.Manual;
				form.Location=new Point(-6000,0);
				form.Show();
				rig.WaitUntil(() => form.IsDisposed || !form.Visible,"closed");
			});
			Assert.HasCount(1,listMessages);
			StringAssert.StartsWith(listMessages[0].Trim(),"The adjustment does not exist any more.");
		}

		///<summary>Without an answer nothing can be typed or saved, and the reason is on the window. With one it fills by itself.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WithoutAnAnswer_TheWindowSaysSo_AndAPartThatIsMissingIsNotEmpty() {
			WindowRig.Run(() => {
				foreach(string part in new[] { "Splits","PayPlanNums","Procedure","Patients","IsGuarantorInCollections" }) {
					using Rig rig=new Rig(isApi:true);
					rig.Practice!.PartMissing=part;
					FormAdjust formAdjust=new FormAdjust(_patient,new B.Adjustment { AdjNum=_adjNumPaid,PatNum=_patient.PatNum });
					rig.WindowShown=formAdjust;
					formAdjust.StartPosition=FormStartPosition.Manual;
					formAdjust.Location=new Point(-6000,0);
					formAdjust.Show();
					rig.WaitUntil(() => rig.Notice.Visible && rig.Notice.Text.Contains("The adjustment cannot be shown now."),part);
					Assert.IsFalse(rig.Get<Control>("butOK").Enabled,part);
					Assert.AreEqual("",rig.Get<Control>("textAmount").Text,part);
				}
			});
		}

		///<summary>Another provider: whether the splits on it may be changed goes by the days that the answer has.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAdjustment_IsSaved_WithoutAQuestionToTheDatabase_AndNotOverAnotherChange() {
			List<string> listMessages=WindowRig.Run(() => {
				foreach(bool isChangedElsewhere in new[] { false,true }) {
					using Rig rig=new Rig(isApi:true);
					rig.Show(_adjNumPaid);
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger;
					if(isChangedElsewhere) {
						rig.Practice!.ChangeAdjustment(_adjNumPaid,x => x.AdjNote="Elsewhere");
					}
					List<JsonObject> listBodies=rig.Practice!.ServeSaves(rig.Kit!.Lists,_adjNumPaid);
					rig.TakeCalls();
					rig.Get<OpenPmsDental.UI.ComboBox>("comboProv").SetSelectedProvNum(_provNumOther);
					rig.Get<Control>("textNote").Text="Typed here";
					rig.WindowShown!.DialogResult=DialogResult.None;
					List<string> listCommands=ClaimWindowRig.Listen(() => WindowRig.Call(rig.WindowShown,"butSave_Click"));
					Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
					Assert.AreEqual(isChangedElsewhere ? DialogResult.None : DialogResult.OK,rig.WindowShown.DialogResult);
					Assert.AreEqual(isChangedElsewhere ? 0 : 1,listBodies.Count);
					if(!isChangedElsewhere) {
						Assert.AreEqual(_provNumOther,(long)listBodies[0]["ProvNum"]!);
						Assert.AreEqual("Typed here",(string?)listBodies[0]["AdjNote"]);
						Assert.IsFalse(listBodies[0].ContainsKey("AdjAmt"),"Only what was changed.");
					}
				}
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"changed on another computer");
		}
	}
}
