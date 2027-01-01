// READS-INSPAY (docs/port-notes/READS-INSPAY.md): the list of insurance payments, an insurance payment with its claims, and Edit Insurance Payment read through the OpenPMS API, with a scratch database and the
// stand-in of the API: they look the same, read from either; the calls that each costs; what is attached, moved, detached and finished; and older pages, a payment that is gone and an answer that lacks something.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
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
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using ClaimPaySplit=OpenPmsDentalBusiness.ClaimPaySplit;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsurancePaymentReadTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static InsurancePaymentDb _db=null!;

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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsInsPay").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_db=InsurancePaymentDb.Fill();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			OpenPmsDentalBusiness.Api.PracticeClock.FuncGetPracticeTimeOverride=null;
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
			ClaimWindowRig.UsePracticeTime();
		}
		#endregion The practice

		#region The rig
		private sealed class Rig:ClaimWindowRig {
			public InsurancePaymentPractice? Practice;

			public Rig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					Route(x => {
						Practice=new InsurancePaymentPractice(x);
						InsurancePaymentDb.Give(Practice);//while the program still reads the database
						return Practice;
					});
				}
				SignIn();
			}

			public new ScreenNoticePanel Notice => WindowRig.Get<ScreenNoticePanel>(WindowRig.Get<object>(WindowShown is FormClaimPayList ? WindowRig.Get<object>(WindowShown,"_readsPagedGrid") : WindowShown!,"_readsNotice"),"_screenNoticePanel");
			public GridOD GridAttached => WindowRig.Get<GridOD>(WindowShown!,"gridAttached");
			public GridOD GridOut => WindowRig.Get<GridOD>(WindowShown!,"gridOut");
			public GridOD GridList => WindowRig.Get<GridOD>(WindowShown!,"gridMain");

			public void Open(Form form) {
				ShowAway(form);
			}

			///<summary>As its list opens it.</summary>
			public void OpenPayment(long claimPaymentNum) {
				Open(new FormClaimPayBatch(IsApi ? new ClaimPayment { ClaimPaymentNum=claimPaymentNum } : ClaimPayments.GetOne(claimPaymentNum)));
			}

			public void ShowPayment(long claimPaymentNum) {
				OpenPayment(claimPaymentNum);
				WaitPayment();
			}

			public void WaitPayment() {
				if(IsApi) {
					WaitUntil(() => WindowRig.Get<bool>(WindowShown!,"_isFilled"),"the payment");
					WaitUntil(() => WindowRig.Get<object?>(WindowShown!,"_apiPagedScreenOut")==null || WindowRig.Get<OutstandingClaimsData?>(WindowShown!,"_outstandingClaimsData")!=null,"the outstanding claims");
				}
				Pump(150);
			}

			///<summary>What the user does, whose saves go to the database here, so that the stand-in is told of them before it answers.</summary>
			public void Do(Action action,Func<bool> funcIsDone,string what,bool isMoreToCome=false) {
				if(!IsApi) {
					action();
					Assert.IsTrue(funcIsDone(),what);
					return;
				}
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				Practice!.HoldReads=holdReads;
				Practice.Change();
				action();
				InsurancePaymentDb.Give(Practice);
				Practice.HoldReads=null;
				holdReads.Set();
				WaitUntil(funcIsDone,what);
				if(isMoreToCome) {
					return;
				}
				WaitUntil(() => !Practice.IsReading,"nothing on its way");
				Pump(200);
			}

			public static List<long> ClaimsOf(GridOD gridOD) => gridOD.ListGridRows.Select(x => ((ClaimPaySplit)x.Tag).ClaimNum).ToList();

			public static void Select(GridOD gridOD,long claimNum) {
				gridOD.SetAll(false);
				gridOD.SetSelected(ClaimsOf(gridOD).IndexOf(claimNum));
			}

			public static List<long> SelectedOf(GridOD gridOD) => gridOD.SelectedTags<ClaimPaySplit>().Select(x => x.ClaimNum).ToList();
		}

		private static string CallOf(long claimPaymentNum,bool hasSecondaryClaims=false) {
			return "GET "+InsurancePaymentPractice.PathOf(claimPaymentNum).Substring("/api/v1".Length)+(hasSecondaryClaims ? "?Parts=SecondaryClaims" : "");
		}

		private static IEnumerable<Control> ListControls(Control control) {
			return control.Controls.Cast<Control>().SelectMany(ListControls).Concat(control.Controls.Cast<Control>());
		}

		///<summary>Answers the boxes that open with OK. Returns all that they said.</summary>
		private static List<string> Run(Action action) {
			List<string> listTexts=new List<string>();
			WindowRig.Run(action,form => {
				listTexts.Add(string.Join(" ",ListControls(form).Select(x => x.Text)));
				System.Windows.Forms.Button? button=ListControls(form).OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text.Replace("&","")=="OK");
				if(button==null) {
					return false;
				}
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			});
			return listTexts;
		}

		private static void AssertSame(string text,string textApi,Bitmap bitmap,Bitmap bitmapApi,string what) {
			Assert.AreEqual(text,textApi,what);
			Assert.AreEqual("",ClaimWindowRig.Compare(bitmap,bitmapApi),what);
			bitmap.Dispose();
			bitmapApi.Dispose();
		}
		#endregion The rig

		#region The list
		private static void ShowList(Rig rig,Action<FormClaimPayList>? action=null) {
			FormClaimPayList formClaimPayList=new FormClaimPayList();
			rig.Open(formClaimPayList);
			rig.Pump(rig.Practice!=null ? 300 : 0);
			rig.Kit?.Server.ClearRequests();
			WindowRig.Get<Control>(formClaimPayList,"textDateFrom").Text=InsurancePaymentDb.DATE.AddDays(-19).ToShortDateString();
			WindowRig.Get<Control>(formClaimPayList,"textDateTo").Text=InsurancePaymentDb.DATE.AddDays(9).ToShortDateString();
			action?.Invoke(formClaimPayList);
			AskList(rig);
		}

		private static void AskList(Rig rig) {
			WindowRig.Call(rig.WindowShown!,"butRefresh_Click");
			if(rig.Practice!=null) {
				rig.WaitUntil(() => !WindowRig.Get<bool>(WindowRig.Get<object>(rig.WindowShown!,"_readsPagedGrid"),"_isAskedFor"),"the list");
			}
			rig.Pump(100);
		}

		private static readonly Dictionary<string,Action<FormClaimPayList>?> _dictListQuestions=new Dictionary<string,Action<FormClaimPayList>?> {
			["all"]=null,
			["one clinic"]=x => WindowRig.Get<ComboBoxClinicPicker>(x,"comboClinic").ClinicNumSelected=_db.ClinicSouth.ClinicNum,
			["one group"]=x => WindowRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboPayGroup").SelectedIndex=WindowRig.Get<List<Def>>(x,"_listDefs").FindIndex(y => y.DefNum==_db.PayGroupOther)+1,
			["none"]=x => WindowRig.Get<Control>(x,"textDateTo").Text="",
		};

		[TestMethod]
		[Timeout(240000)]
		public void TheList_LooksTheSame_FromTheDatabase_AndFromTheApi_AndIsOneCall() {
			WindowRig.Run(() => {
				List<(string text,Bitmap bitmap)>[] arrayShown=new[] { new List<(string,Bitmap)>(),new List<(string,Bitmap)>() };
				List<int> listCounts=new List<int>();
				foreach(bool isApi in new[] { false,true }) {
					foreach(Action<FormClaimPayList>? action in _dictListQuestions.Values) {
						using Rig rig=new Rig(isApi);
						ShowList(rig,action);
						rig.Draw().Dispose();//the first picture of a process can differ from its own second one
						arrayShown[isApi ? 1 : 0].Add((rig.GetText(),rig.Draw()));
						if(isApi) {
							List<string> listCalls=rig.TakeCalls();
							Assert.AreEqual(1,listCalls.Count,string.Join(" ",listCalls));
							listCounts.Add(rig.GridList.ListGridRows.Count);
						}
					}
				}
				CollectionAssert.AreEqual(new[] { 4,1,1,0 },listCounts);
				for(int i=0;i<listCounts.Count;i++) {
					AssertSame(arrayShown[0][i].text,arrayShown[1][i].text,arrayShown[0][i].bitmap,arrayShown[1][i].bitmap,_dictListQuestions.Keys.ElementAt(i));
				}
				foreach(string text in new[] { "$200.00","Sample check note","Fictional Dental","North","Other group" }) {
					StringAssert.Contains(arrayShown[1][0].text,text);
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheList_OlderPagesComeAfterTheNewest_AndTheSelectionStays() {
			WindowRig.Run(() => {
				string text;
				using(Rig rig=new Rig(isApi:false)) {
					ShowList(rig);
					rig.GridList.SetSelected(3);
					text=rig.GetText();
				}
				using Rig rigApi=new Rig(isApi:true);
				using ManualResetEventSlim holdOlder=new ManualResetEventSlim();
				rigApi.Practice!.PageSize=1;
				rigApi.Practice.HoldOlder=holdOlder;
				ShowList(rigApi);
				Assert.AreEqual(1,rigApi.GridList.ListGridRows.Count);
				StringAssert.EndsWith(rigApi.GridList.Title,"the older ones are still loading");
				rigApi.GridList.SetSelected(0);
				holdOlder.Set();
				rigApi.WaitUntil(() => rigApi.GridList.ListGridRows.Count==4,"all");
				Assert.AreEqual("Insurance Payments (EOBs)",rigApi.GridList.Title);
				Assert.AreEqual(text,rigApi.GetText());
				Assert.AreEqual(3,rigApi.TakeCalls().Count,"One for each page.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheList_WithoutAnAnswer_SaysWhy_AndComesWhenThereIsOne() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Practice!.PartMissing="Items";
				rig.Open(new FormClaimPayList());
				rig.WaitUntil(() => rig.Notice.Text.StartsWith("The insurance payments cannot be shown now.",StringComparison.Ordinal),"the reason");
				rig.Practice.PartMissing="";
				rig.WaitUntil(() => !rig.Notice.Visible,"the list");
			});
		}
		#endregion The list

		#region A payment
		[TestMethod]
		[Timeout(240000)]
		public void APayment_LooksTheSame_FromTheApi_AndFromTheDatabase() {
			WindowRig.Run(() => {
				List<(string text,Bitmap bitmap)>[] arrayShown=new[] { new List<(string,Bitmap)>(),new List<(string,Bitmap)>() };
				foreach(bool isApi in new[] { true,false }) {
					foreach(long claimPaymentNum in new[] { _db.PaymentPartial,_db.PaymentDone }) {
						using Rig rig=new Rig(isApi);
						rig.ShowPayment(claimPaymentNum);
						rig.Draw().Dispose();
						arrayShown[isApi ? 1 : 0].Add((rig.GetText(),rig.Draw()));
					}
				}
				for(int i=0;i<2;i++) {
					AssertSame(arrayShown[0][i].text,arrayShown[1][i].text,arrayShown[0][i].bitmap,arrayShown[1][i].bitmap,"Payment "+i);
				}
				foreach(string text in new[] { "Sample check note","180.00","Sampleton, Ben","South clinic","130.00","20.00" }) {
					StringAssert.Contains(arrayShown[1][0].text,text);
				}
				StringAssert.Contains(arrayShown[1][1].text,"View EOB");
			});
		}

		///<summary>Before, looking at a payment closed the gaps in its rows' numbers.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Opening_IsOneCallForThePayment_AndOneForTheClaimsBelow_AndWritesNothing() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				DataCore.NonQ("UPDATE claimproc SET PaymentRow=2 WHERE ClaimNum="+_db.ClaimAttachedFirst);
				DataCore.NonQ("UPDATE claimproc SET PaymentRow=5 WHERE ClaimNum="+_db.ClaimAttachedSecond);
				string rows=InsurancePaymentDb.GetRows(_db.PaymentPartial);
				using(Rig rigFirst=new Rig(isApi:true)) {
					rigFirst.ShowPayment(_db.PaymentPartial);//what is read once per start is read
				}
				using(Rig rig=new Rig(isApi:true)) {
					rig.TakeCalls();
					List<string> listCommands=ClaimWindowRig.Listen(() => rig.ShowPayment(_db.PaymentPartial));
					Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
					CollectionAssert.AreEqual(new[] { CallOf(_db.PaymentPartial),"GET /claims/Outstanding?CarrierName=Fictional%20Dental" },rig.TakeCalls());
					Assert.AreEqual(rows,InsurancePaymentDb.GetRows(_db.PaymentPartial));
				}
				using(Rig rig=new Rig(isApi:true)) {
					rig.TakeCalls();
					List<string> listCommands=ClaimWindowRig.Listen(() => rig.ShowPayment(_db.PaymentDone));
					Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
					CollectionAssert.AreEqual(new[] { CallOf(_db.PaymentDone) },rig.TakeCalls());
				}
			});
		}

		[TestMethod]
		[Timeout(240000)]
		public void AttachMoveAndDetach_DoTheSame_EitherWay() {
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			foreach(bool isApi in new[] { false,true }) {
				List<string> listTexts=arrayTexts[isApi ? 1 : 0];
				listTexts.AddRange(Run(() => {
					using Rig rig=new Rig(isApi);
					rig.ShowPayment(_db.PaymentPartial);
					void Note(string what) => listTexts.Add(what+"\n"+rig.GetText()+"\n"+InsurancePaymentDb.GetRows(_db.PaymentPartial));
					Rig.Select(rig.GridOut,_db.ClaimWaiting);
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butAttach_Click"),() => Rig.ClaimsOf(rig.GridAttached).Count==3 && !Rig.ClaimsOf(rig.GridOut).Contains(_db.ClaimWaiting),"attached");
					Assert.AreEqual(_db.ClaimWaiting,Rig.ClaimsOf(rig.GridAttached)[2],"It stands last.");
					Note("attached");
					Rig.Select(rig.GridAttached,_db.ClaimWaiting);
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butUp_Click"),() => Rig.ClaimsOf(rig.GridAttached)[1]==_db.ClaimWaiting,"moved up");
					CollectionAssert.AreEqual(new[] { _db.ClaimWaiting },Rig.SelectedOf(rig.GridAttached));
					Note("up");
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butDown_Click"),() => Rig.ClaimsOf(rig.GridAttached)[2]==_db.ClaimWaiting,"moved down");
					CollectionAssert.AreEqual(new[] { _db.ClaimWaiting },Rig.SelectedOf(rig.GridAttached));
					Note("down");
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butDetach_Click"),() => Rig.ClaimsOf(rig.GridAttached).Count==2 && Rig.ClaimsOf(rig.GridOut).Contains(_db.ClaimWaiting),"detached");
					listTexts.Add("detached\n"+string.Join(" ",Rig.ClaimsOf(rig.GridOut).OrderBy(x => x))+"\n"+InsurancePaymentDb.GetRows(_db.PaymentPartial));
				}));
			}
			Assert.AreEqual(5,arrayTexts[0].Count);
			for(int i=0;i<arrayTexts[0].Count;i++) {
				Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i]);
			}
		}

		///<summary>Two claims that stand together are moved together. Before, they also changed places with each other, and two claims had the same number.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void TwoClaimsMovedTogether_KeepTheirOrder() {
			foreach(bool isApi in new[] { false,true }) {
				Run(() => {
					using Rig rig=new Rig(isApi);
					rig.ShowPayment(_db.PaymentPartial);
					Rig.Select(rig.GridOut,_db.ClaimWaiting);
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butAttach_Click"),() => Rig.ClaimsOf(rig.GridAttached).Count==3 && !Rig.ClaimsOf(rig.GridOut).Contains(_db.ClaimWaiting),"attached");
					List<long> listBefore=Rig.ClaimsOf(rig.GridAttached);
					rig.GridAttached.SetAll(false);
					rig.GridAttached.SetSelected(1,true);
					rig.GridAttached.SetSelected(2,true);
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butUp_Click"),() => Rig.ClaimsOf(rig.GridAttached)[2]==listBefore[0],"moved up");
					CollectionAssert.AreEqual(new[] { listBefore[1],listBefore[2],listBefore[0] },Rig.ClaimsOf(rig.GridAttached));
					CollectionAssert.AreEqual(new[] { 1,2,3 },rig.GridAttached.ListGridRows.Select(x => ((ClaimPaySplit)x.Tag).PaymentRow).ToList());
					CollectionAssert.AreEquivalent(new[] { listBefore[1],listBefore[2] },Rig.SelectedOf(rig.GridAttached));
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butDown_Click"),() => Rig.ClaimsOf(rig.GridAttached)[0]==listBefore[0],"moved down");
					CollectionAssert.AreEqual(listBefore,Rig.ClaimsOf(rig.GridAttached));
					Rig.Select(rig.GridAttached,_db.ClaimWaiting);
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butDetach_Click"),() => Rig.ClaimsOf(rig.GridAttached).Count==2,"detached");
				});
			}
		}

		///<summary>The order was not saved: it is said, and the claims stay where they are. Before, it was only in the log.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMoveThatIsRefused_IsSaid() {
			List<string> listTexts=Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.ShowPayment(_db.PaymentPartial);
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerProblem("setClaimPaymentRowOrder",409,"synthetic","The payment is on a deposit.",null,"The payment is on a deposit.");
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
				try {
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
					List<long> listBefore=Rig.ClaimsOf(rig.GridAttached);
					Rig.Select(rig.GridAttached,listBefore[1]);
					WindowRig.Call(rig.WindowShown!,"butUp_Click");
					rig.Pump(100);
					CollectionAssert.AreEqual(listBefore,Rig.ClaimsOf(rig.GridAttached));
					Assert.AreEqual(1,fakeClaimsApi.Calls.Count(x => x.OperationId=="setClaimPaymentRowOrder"),"The whole order is one call.");
					Assert.IsFalse(WindowRig.Get<bool>(rig.WindowShown!,"_isChanged"));
				}
				finally {
					ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					ApiClaims.FuncGetSessionOverride=null;
				}
			});
			Assert.IsTrue(listTexts.Any(x => x.Contains("The payment is on a deposit.",StringComparison.Ordinal)),string.Join(" | ",listTexts));
		}

		///<summary>Somebody else changed the payment while "Delete this insurance check?" stood: nothing is deleted, it is said, and the window stays.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADelete_OfAPaymentThatSomebodyElseChanged_IsRefused_AndTheWindowStays() {
			List<string> listTexts=Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.ShowPayment(_db.PaymentPartial);
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerJson("getClaimPayment",new OpenPmsDentalBusiness.Api.ClaimPayment { ClaimPaymentNum=_db.PaymentPartial,CheckAmt=9876 },"\"8\"");
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
				try {
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
					WindowRig.Call(rig.WindowShown!,"butDelete_Click");
					rig.Pump(200);
					Assert.IsFalse(rig.WindowShown!.IsDisposed);
					Assert.IsFalse(WindowRig.Get<bool>(rig.WindowShown!,"_isDeleting"));
					Assert.AreEqual(1,fakeClaimsApi.Calls.Count(x => x.OperationId=="getClaimPayment"));
					Assert.AreEqual(0,fakeClaimsApi.Calls.Count(x => x.OperationId=="deleteClaimPayment"));
				}
				finally {
					ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					ApiClaims.FuncGetSessionOverride=null;
				}
			});
			Assert.IsTrue(listTexts.Any(x => x.Contains("so it was not deleted.",StringComparison.Ordinal) && x.Contains("9876",StringComparison.Ordinal)),string.Join(" | ",listTexts));
		}

		///<summary>After Attach the payment and the list below are asked for at the same time.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void Attach_SelectsTheNextClaim_WhicheverAnswerComesFirst() {
			foreach(bool isPaymentFirst in new[] { false,true }) {
				Run(() => {
					using Rig rig=new Rig(isApi:true);
					rig.ShowPayment(_db.PaymentPartial);
					Rig.Select(rig.GridOut,_db.ClaimWaiting);
					int index=rig.GridOut.GetSelectedIndex();
					using ManualResetEventSlim hold=new ManualResetEventSlim();
					if(isPaymentFirst) {
						rig.Practice!.HoldOutstanding=hold;
					}
					else {
						rig.Practice!.HoldPayment=hold;
					}
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butAttach_Click"),() => isPaymentFirst ? Rig.ClaimsOf(rig.GridAttached).Count==3 : !Rig.ClaimsOf(rig.GridOut).Contains(_db.ClaimWaiting),
						"the first answer",isMoreToCome:true);
					Assert.AreEqual(isPaymentFirst ? 3 : 2,Rig.ClaimsOf(rig.GridAttached).Count);
					Assert.AreEqual(index,rig.GridOut.GetSelectedIndex(),"after the first answer");
					hold.Set();
					rig.WaitUntil(() => Rig.ClaimsOf(rig.GridAttached).Count==3 && !rig.Practice.IsReading,"both");
					rig.Pump(200);
					Assert.IsFalse(Rig.ClaimsOf(rig.GridOut).Contains(_db.ClaimWaiting));
					Assert.AreEqual(index,rig.GridOut.GetSelectedIndex(),"after both");
					Rig.Select(rig.GridAttached,_db.ClaimWaiting);
					rig.Do(() => WindowRig.Call(rig.WindowShown!,"butDetach_Click"),() => Rig.ClaimsOf(rig.GridAttached).Count==2,"detached");
				});
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheClaimsBelow_OlderPagesComeAfterTheNewest() {
			WindowRig.Run(() => {
				List<long> listClaimNums;
				using(Rig rig=new Rig(isApi:false)) {
					rig.ShowPayment(_db.PaymentPartial);
					listClaimNums=Rig.ClaimsOf(rig.GridOut);
				}
				Assert.AreEqual(2,listClaimNums.Count);
				using Rig rigApi=new Rig(isApi:true);
				using ManualResetEventSlim holdOlder=new ManualResetEventSlim();
				rigApi.Practice!.PageSize=1;
				rigApi.Practice.HoldOlder=holdOlder;
				rigApi.ShowPayment(_db.PaymentPartial);
				List<long> listClaimNumsNewest=Rig.ClaimsOf(rigApi.GridOut);
				Assert.AreEqual(1,listClaimNumsNewest.Count);
				StringAssert.EndsWith(rigApi.GridOut.Title,"the older ones are still loading");
				Rig.Select(rigApi.GridOut,listClaimNumsNewest[0]);
				holdOlder.Set();
				rigApi.WaitUntil(() => rigApi.GridOut.ListGridRows.Count==2,"all");
				Assert.AreEqual("All Outstanding Claims",rigApi.GridOut.Title);
				CollectionAssert.AreEqual(listClaimNums,Rig.ClaimsOf(rigApi.GridOut));
				CollectionAssert.AreEqual(listClaimNumsNewest,Rig.SelectedOf(rigApi.GridOut),"The selection is the claim's, not the row's.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ThePaymentIsGone_IsSaid_AndTheWindowCloses() {
			List<string> listTexts=Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.OpenPayment(987654321);
				rig.WaitUntil(() => !rig.WindowShown!.Visible,"closed");
			});
			Assert.AreEqual(1,listTexts.Count,string.Join(" | ",listTexts));
			StringAssert.Contains(listTexts[0],"Claim payment does not exist.");
		}

		///<summary>The payment has come, and the definitions that its filling needs do not. The window closes and finishes nothing. A new one from its claim, which its Cancel would delete, is not closed by itself.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void TheFillingGetsNoAnswer_TheWindowCloses_ButNotThatOfANewPayment(bool isNewFromClaim) {
			List<Exception> listSaid=new List<Exception>();
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				Application.ThreadException+=(sender,e) => listSaid.Add(e.Exception);//in place of the rig's: a thread has one
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				rig.Practice!.HoldReads=holdReads;
				FormClaimPayBatch formClaimPayBatch=new FormClaimPayBatch(new ClaimPayment { ClaimPaymentNum=_db.PaymentPartial }) { IsFromClaim=isNewFromClaim,IsNew=isNewFromClaim };
				rig.Open(formClaimPayBatch);
				using ListsAway listsAway=new ListsAway(InvalidType.Defs,nameof(Defs));
				holdReads.Set();
				for(int i=0;i<200 && listSaid.Count==0;i++) {
					rig.Pump(100);
				}
				rig.Pump(500);
				Assert.AreEqual(!isNewFromClaim,formClaimPayBatch.IsDisposed,"Closed.");
				Assert.AreEqual("",string.Join(", ",rig.TakeCalls().Where(x => !x.StartsWith("GET",StringComparison.Ordinal))));
			});
			Assert.AreEqual("",string.Join(" | ",listMessages),"Nobody is asked.");
			Assert.AreEqual(503,((ApiException)listSaid[0]).Status);
			Assert.IsTrue(Crud.ClaimPaymentCrud.SelectOne(_db.PaymentPartial).IsPartial);
		}

		[TestMethod]
		[Timeout(180000)]
		public void ThePayment_WithoutAnAnswer_NothingCanBeDone_AndClosingFinishesNothing() {
			List<string> listTexts=Run(() => {
				using(Rig rig=new Rig(isApi:true)) {
					rig.Practice!.PartMissing="Covers";
					rig.OpenPayment(_db.PaymentPartial);
					rig.WaitUntil(() => rig.Notice.Text.StartsWith("The insurance payment cannot be shown now.",StringComparison.Ordinal),"the reason");
					Assert.IsFalse(WindowRig.Get<Control>(rig.WindowShown!,"butDelete").Enabled);
					rig.Practice.PartMissing="";
					rig.WaitPayment();
					Assert.IsFalse(rig.Notice.Visible);
					Assert.IsTrue(WindowRig.Get<Control>(rig.WindowShown!,"butDelete").Enabled);
				}
				using(Rig rig=new Rig(isApi:true)) {
					using ManualResetEventSlim holdReads=new ManualResetEventSlim();
					rig.Practice!.HoldReads=holdReads;
					rig.OpenPayment(_db.PaymentPartial);
					rig.Pump(700);
					Assert.AreEqual("Loading...",rig.Notice.Text);
					rig.WindowShown!.Close();
					Assert.IsFalse(rig.WindowShown.Visible);
					holdReads.Set();
				}
			});
			Assert.AreEqual(0,listTexts.Count,string.Join(" | ",listTexts));
			Assert.IsTrue(Crud.ClaimPaymentCrud.SelectOne(_db.PaymentPartial).IsPartial);
		}
		#endregion A payment

		#region Closing
		private static long AddWhole(double amount) {
			ScratchDb.Connect(_dbName);
			DateTime date=InsurancePaymentDb.DATE.AddMonths(-2);
			long claimPaymentNum=_db.AddPayment(date,90,"Sample Mutual",x => x.IsPartial=true);
			_db.AddClaim(_db.Anna,"Sample Mutual",date,"R",_db.ClinicNorth.ClinicNum,new[] { amount },claimPaymentNum,1,procNum:_db.ProcNumTwice);
			return claimPaymentNum;
		}

		///<summary>What comes to its amount is finished, after a word about the claims to the second insurance; else it stays not finished.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void Closing_FinishesThePaymentThatComesToItsAmount_EitherWay() {
			foreach(bool isApi in new[] { false,true }) {
				foreach(double amount in new[] { 90d,80d }) {
					string what=isApi+" "+amount;
					long claimPaymentNum=AddWhole(amount);
					List<string> listTexts=Run(() => {
						using Rig rig=new Rig(isApi);
						rig.ShowPayment(claimPaymentNum);
						if(isApi) {
							rig.TakeCalls();
						}
						rig.WindowShown!.Close();
						if(isApi) {
							CollectionAssert.AreEqual(new[] { CallOf(claimPaymentNum,hasSecondaryClaims:true) },rig.TakeCalls());
						}
					});
					Assert.AreEqual(amount!=90,Crud.ClaimPaymentCrud.SelectOne(claimPaymentNum).IsPartial,what);
					Assert.AreEqual(amount==90 ? 1 : 0,listTexts.Count,what+" "+string.Join(" | ",listTexts));
					if(amount==90) {
						StringAssert.Contains(listTexts[0],InsurancePaymentDb.DATE.AddDays(-12).ToShortDateString()+" | "+_db.Anna.PatNum+" | Sampleton, Anna");
					}
				}
			}
		}

		///<summary>Finalized from Edit Claim: the claims below are not there and not asked for, and Save reads the payment once for its own check and for the closing.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void SavingANewPaymentFromItsClaim_ReadsItOnce_AndFinishesIt() {
			foreach(bool isApi in new[] { false,true }) {
				long claimPaymentNum=AddWhole(90);
				Run(() => {
					using Rig rig=new Rig(isApi);
					rig.Open(new FormClaimPayBatch(Crud.ClaimPaymentCrud.SelectOne(claimPaymentNum)) { IsFromClaim=true,IsNew=true });
					rig.WaitPayment();
					Assert.IsFalse(rig.GridOut.Visible);
					Assert.IsTrue(WindowRig.Get<Control>(rig.WindowShown!,"butSave").Visible);
					if(isApi) {
						CollectionAssert.AreEqual(new[] { CallOf(claimPaymentNum) },rig.TakeCalls());
					}
					WindowRig.Call(rig.WindowShown!,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,rig.WindowShown!.DialogResult);
					if(isApi) {
						CollectionAssert.AreEqual(new[] { CallOf(claimPaymentNum,hasSecondaryClaims:true) },rig.TakeCalls());
					}
				});
				Assert.IsFalse(Crud.ClaimPaymentCrud.SelectOne(claimPaymentNum).IsPartial,isApi.ToString());
			}
		}

		///<summary>The API is away while the window closes: the payment stays as it is, and that is said.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ClosingWithoutAnAnswer_LeavesThePayment() {
			long claimPaymentNum=AddWhole(90);
			List<string> listTexts=Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.ShowPayment(claimPaymentNum);
				rig.Practice!.CodeRefusal="forbidden";
				rig.WindowShown!.Close();
				Assert.IsFalse(rig.WindowShown.Visible);
			});
			Assert.AreEqual(1,listTexts.Count,string.Join(" | ",listTexts));
			StringAssert.Contains(listTexts[0],"so it stays as it is");
			Assert.IsTrue(Crud.ClaimPaymentCrud.SelectOne(claimPaymentNum).IsPartial);
		}
		#endregion Closing

		#region Edit Insurance Payment
		[TestMethod]
		[Timeout(240000)]
		public void EditInsurancePayment_LooksTheSame_AndAsksOnlyForADeposit() {
			WindowRig.Run(() => {
				foreach(long claimPaymentNum in new[] { _db.PaymentDone,_db.PaymentPartial }) {
					List<(string text,Bitmap bitmap)> listShown=new List<(string,Bitmap)>();
					foreach(bool isApi in new[] { false,true }) {
						using Rig rig=new Rig(isApi);
						rig.Open(new FormClaimPayEdit(Crud.ClaimPaymentCrud.SelectOne(claimPaymentNum)));
						rig.Draw().Dispose();
						listShown.Add((rig.GetText(),rig.Draw()));
						if(isApi) {
							CollectionAssert.AreEqual(claimPaymentNum==_db.PaymentDone ? new[] { CallOf(claimPaymentNum) } : new string[0],rig.TakeCalls());
						}
					}
					AssertSame(listShown[0].text,listShown[1].text,listShown[0].bitmap,listShown[1].bitmap,"Payment "+claimPaymentNum);
					if(claimPaymentNum==_db.PaymentDone) {
						StringAssert.Contains(listShown[1].text,"B7");
					}
				}
				using Rig rigGiven=new Rig(isApi:true);
				InsurancePaymentData insurancePaymentData=InsurancePaymentReads.Read(_db.PaymentDone)!;
				Assert.IsTrue(insurancePaymentData.HasAutoDeposit);
				Assert.AreEqual(90d,insurancePaymentData.TotalAttached);
				rigGiven.TakeCalls();
				rigGiven.Open(new FormClaimPayEdit(insurancePaymentData.CopyPayment()) { DataRead=insurancePaymentData });
				StringAssert.Contains(rigGiven.GetText(),"B7");
				Assert.AreEqual(0,rigGiven.TakeCalls().Count,"The window before has it.");
				Assert.IsNull(InsurancePaymentReads.Read(987654321));
			});
		}
		#endregion Edit Insurance Payment
	}
}
