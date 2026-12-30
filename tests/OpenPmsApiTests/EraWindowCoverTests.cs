// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, section 10): the ERA's window and the report of the ERAs that were posted automatically, opened with the stand-in of the OpenPMS API. What waits for
// an answer is covered, says why when there is none, and can be used as soon as the answer is there. The screen draws first and tells its state afterwards, so only an open window shows whether the cover goes.
// Synthetic data only.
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
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EraWindowCoverTests {
		private const long ETRANS=31;
		private const long ETRANS_OTHER=32;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsEraCover").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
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

		#region The stand-in
		///<summary>getEraEdit and getEraAutoProcessedReport.</summary>
		private sealed class EraPractice:ScreenPractice {
			private const string REPORT="/api/v1/etrans835s/AutoProcessed";
			private readonly EraRig.B835 _b835=EraRig.Read(EraRig.MESSAGE);
			///<summary>While set, the answers for one ERA wait for it.</summary>
			public volatile ManualResetEventSlim? HoldEra;
			///<summary>The message has two payments, and the record does not say which it is.</summary>
			public volatile bool HasSeveral;
			///<summary>The answers for one ERA cannot be used.</summary>
			public volatile bool IsEraRefused;
			public volatile bool IsFirstEntered;

			public EraPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
			}

			protected override bool IsOfScreen(string path) {
				return path==REPORT || path.EndsWith("/Era",StringComparison.Ordinal);
			}

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				if(path==REPORT) {
					return new JsonObject { ["Items"]=new JsonArray(MakeItem(ETRANS),MakeItem(ETRANS_OTHER)),["ItemsNext"]=null };
				}
				HoldEra?.Wait(TimeSpan.FromSeconds(20));
				JsonObject jsonObject;
				lock(_b835) {
					jsonObject=EraRig.MakeAnswer(_b835);
				}
				jsonObject["Etrans"]!["EtransNum"]=long.Parse(path.Split('/')[4]);
				if(IsEraRefused) {
					jsonObject.Remove("People");
				}
				if(HasSeveral && !dictQuery.ContainsKey("TransactionSet")) {
					jsonObject["Message"]=null;
					jsonObject["Choices"]=new JsonArray(MakeChoice("0001"),MakeChoice("0002"));
					return jsonObject;
				}
				foreach(JsonNode? claim in jsonObject["Message"]!["Claims"]!.AsArray()) {
					claim!["Sums"]=MakeSums();
					claim["UnsentClaims"]=new JsonArray();
				}
				jsonObject["Message"]!["Claims"]![0]!["IsEntered"]=IsFirstEntered;
				return jsonObject;
			}

			private static JsonObject MakeSums() {
				return new JsonObject { ["InsPayEst"]=10,["InsPayAmt"]=8,["WriteOffEst"]=2,["WriteOff"]=1 };
			}

			private static JsonObject MakeChoice(string transactionSet) {
				return new JsonObject { ["TransactionSet"]=transactionSet,["PayerName"]="Sample",["PayeeName"]="",["Amount"]=5,["IsCredit"]=true,["TraceNumber"]="T",["Patients"]=new JsonArray(),
					["UnknownAmounts"]=new JsonArray() };
			}

			private static JsonObject MakeItem(long etransNum) {
				return new JsonObject { ["EtransNum"]=etransNum,["Etrans835Num"]=etransNum+100,["DateTimeTrans"]="2026-11-20T18:00:00Z",["Note"]="",["PatientName"]="Exampleton, Pat",["PayerName"]="Sample Dental Plan",
					["Status"]="Unprocessed",["InsPaid"]=12.5,["PaymentMethodCode"]="CHK",["ControlId"]="0001",["TransRefNum"]="T"+etransNum,["AutoProcessed"]="FullAutoComplete",["IsApproved"]=false,
					["ClinicNums"]=new JsonArray(),["UnknownAmounts"]=new JsonArray(),["Unreadable"]=null,["Sums"]=MakeSums() };
			}
		}

		private sealed class Rig:ClaimWindowRig {
			public EraPractice Practice=null!;
			private readonly string _fieldNotice;

			///<summary>fieldNotice: the window's field with its notice.</summary>
			public Rig(string fieldNotice):base(_dbName,isApi:true) {
				_fieldNotice=fieldNotice;
				Route(x => Practice=new EraPractice(x));
				SignIn();
			}

			public new ScreenNoticePanel Notice => WindowRig.Get<ScreenNoticePanel>(WindowRig.Get<object>(WindowShown!,_fieldNotice),"_screenNoticePanel");

			public void OpenEra() {
				ShowAway(new FormEtrans835Edit { EtransCur=new Etrans { EtransNum=ETRANS },TranSetId835="" });
			}

			///<summary>With its two ERAs, and none selected.</summary>
			public void OpenReport() {
				ShowAway(new FormRpEraAutoProcessed());
				GridOD gridEras=WindowRig.Get<GridOD>(WindowShown!,"gridEras");
				WaitUntil(() => gridEras.ListGridRows.Count==2,"the two ERAs");
			}

			///<summary>A click on the ERA's row.</summary>
			public void Select(int index) {
				GridOD gridEras=WindowRig.Get<GridOD>(WindowShown!,"gridEras");
				gridEras.SetAll(false);
				gridEras.SetSelected(index);
				WindowRig.CallWith(WindowShown!,"gridEras_MouseUp",new MouseEventArgs(MouseButtons.Left,1,1,1,0));
			}

			///<summary>What takes a click in the middle of the control. Null: nothing, as it is off.</summary>
			public Control? GetOnTop(string name) {
				Control control=WindowRig.Get<Control>(WindowShown!,name);
				Control? controlTop=control.Parent!.GetChildAtPoint(new Point(control.Left+control.Width/2,control.Top+control.Height/2),GetChildAtPointSkip.Invisible);
				return controlTop==control && !control.Enabled ? null : controlTop;
			}

			///<summary>Also after as long as a notice may take to come.</summary>
			public void AssertFree(string name,string what) {
				WaitUntil(() => !Notice.Visible,what+": nothing covers it");
				Pump(400);
				Assert.IsFalse(Notice.Visible,what+": \""+Notice.Text+"\"");
				Assert.AreEqual(name,GetOnTop(name)?.Name,what);
			}

			public void AssertCovered(string name,ScreenLoadNoticeKind screenLoadNoticeKind,string text,string what) {
				WaitUntil(() => Notice.Visible && Notice.Kind==screenLoadNoticeKind,what+": "+screenLoadNoticeKind);
				StringAssert.Contains(Notice.Text,text,what);
				Assert.AreEqual(Notice.Name,GetOnTop(name)?.Name,what);
			}
		}

		///<summary>For WindowRig.Run: takes the second payment when somebody is asked which. False for any other window, which is closed then.</summary>
		private static bool ChooseSecond(Form form) {
			if(!(form is FormEtrans835PickEob)) {
				return false;
			}
			form.BeginInvoke(new Action(() => {
				WindowRig.Get<GridOD>(form,"gridEobs").SetSelected(1);
				WindowRig.CallWith(form,"gridEobs_CellDoubleClick",new ODGridClickEventArgs(0,1,MouseButtons.Left));
			}));
			return true;
		}
		#endregion The stand-in

		#region The ERA
		[TestMethod]
		[Timeout(180000)]
		public void TheEra_IsCoveredUntilItIsThere_AndNotWhenItIsReadAgain() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				using ManualResetEventSlim hold=new ManualResetEventSlim();
				rig.Practice.HoldEra=hold;
				rig.OpenEra();
				rig.AssertCovered("gridClaimDetails",ScreenLoadNoticeKind.Loading,"Loading","before the answer");
				Assert.IsFalse(WindowRig.Get<Control>(rig.WindowShown!,"textNote").Enabled,"Nothing takes a key.");
				hold.Set();
				rig.AssertFree("gridClaimDetails","the ERA");
				Assert.AreEqual("textNote",rig.GetOnTop("textNote")?.Name);
				GridOD gridClaimDetails=WindowRig.Get<GridOD>(rig.WindowShown!,"gridClaimDetails");
				Assert.AreEqual(4,gridClaimDetails.ListGridRows.Count);
				Assert.AreEqual("Sample note",WindowRig.Get<Control>(rig.WindowShown!,"textNote").Text);
				//Read again: what is there stays, and is brought up to date
				using ManualResetEventSlim holdAgain=new ManualResetEventSlim();
				rig.Practice.HoldEra=holdAgain;
				rig.Practice.IsFirstEntered=true;
				rig.Practice.Change();
				WindowRig.Call(rig.WindowShown!,"Reads_AskAnew");
				rig.WaitUntil(() => rig.Practice.IsReading,"it is read again");
				rig.AssertFree("gridClaimDetails","while it is read again");
				holdAgain.Set();
				rig.WaitUntil(() => gridClaimDetails.ListGridRows[0].Cells.Any(x => x.Text=="X"),"the claim that was entered meanwhile");
				rig.AssertFree("gridClaimDetails","after it was read again");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheEra_WithoutAnAnswer_SaysWhy_AndComesLater() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				rig.Practice.IsDown=true;
				rig.OpenEra();
				rig.AssertCovered("gridClaimDetails",ScreenLoadNoticeKind.Failed,"The ERA cannot be shown now.","no answer");
				Assert.IsFalse(WindowRig.Get<Control>(rig.WindowShown!,"textNote").Enabled,"Nothing takes a key.");
				rig.Practice.IsDown=false;
				WindowRig.Call(rig.WindowShown!,"Reads_AskAnew");
				rig.AssertFree("gridClaimDetails","the ERA");
			});
		}

		///<summary>What was drawn halfway is covered with the words, takes no key and is not saved when the window closes; the next answer fills the window.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheEra_WhoseDrawingFails_IsCovered_AndDrawnAnew() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				using ManualResetEventSlim hold=new ManualResetEventSlim();
				rig.Practice.HoldEra=hold;
				rig.OpenEra();
				object contextMenu=WindowRig.Get<object>(rig.WindowShown!,"_contextMenuClaimDetails");
				WindowRig.Set(rig.WindowShown!,"_contextMenuClaimDetails",null!);//so that filling the window throws
				hold.Set();
				rig.AssertCovered("gridClaimDetails",ScreenLoadNoticeKind.Failed,"The ERA cannot be shown now.","a drawing that failed");
				Assert.IsFalse(WindowRig.Get<Control>(rig.WindowShown!,"textNote").Enabled,"Nothing takes a key.");
				Assert.IsNull(WindowRig.Get<X835?>(rig.WindowShown!,"_x835"));
				WindowRig.Set(rig.WindowShown!,"_contextMenuClaimDetails",contextMenu);
				rig.Practice.Change();
				WindowRig.Call(rig.WindowShown!,"Reads_AskAnew");
				rig.AssertFree("gridClaimDetails","the ERA");
			});
		}

		///<summary>Somebody sorted the claims: an answer that comes later leaves their order, so that a row that was chosen stays the same claim.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheClaimsOfTheEra_StayInTheirOrder_WhenItIsReadAgain() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				rig.OpenEra();
				rig.AssertFree("gridClaimDetails","the ERA");
				GridOD gridOD=WindowRig.Get<GridOD>(rig.WindowShown!,"gridClaimDetails");
				string GetOrder() => string.Join(" ",gridOD.ListGridRows.Select(x => ((Hx835_Claim)x.Tag).ClpSegmentIndex));
				string orderSent=GetOrder();
				for(int i=0;i<gridOD.Columns.Count*2 && GetOrder()==orderSent;i++) {
					gridOD.SortForced(i/2,i%2==1);
				}
				string orderSorted=GetOrder();
				Assert.AreNotEqual(orderSent,orderSorted);
				rig.Practice.IsFirstEntered=true;
				rig.Practice.Change();
				WindowRig.Call(rig.WindowShown!,"Reads_AskAnew");
				rig.WaitUntil(() => gridOD.ListGridRows.Any(x => x.Cells.Any(y => y.Text=="X")),"the claim that was entered meanwhile");
				Assert.AreEqual(orderSorted,GetOrder());
			});
		}

		///<summary>The note of the ERA is saved as the window closes. Refused, or without an answer, it stays open with what was typed, and Save tries again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteThatWasNotSaved_StaysInTheWindow() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerProblem("updateEtransNote",503,"","Not now.");
				fakeClaimsApi.AnswerJson("updateEtransNote",new OpenPmsDentalBusiness.Api.Etrans { EtransNum=ETRANS });
				OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<OpenPmsDentalBusiness.Api.ApiArea,bool>? funcIsRoutedBefore=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride;
				try {
					rig.OpenEra();
					rig.AssertFree("gridClaimDetails","the ERA");
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => x==OpenPmsDentalBusiness.Api.ApiArea.Claims;
					Control textNote=WindowRig.Get<Control>(rig.WindowShown!,"textNote");
					textNote.Text="Called the payer";
					WindowRig.CallWith(rig.WindowShown!,"butSave_Click",EventArgs.Empty);
					Assert.IsFalse(rig.WindowShown!.IsDisposed,"It stays open.");
					Assert.AreEqual("Called the payer",textNote.Text);
					WindowRig.CallWith(rig.WindowShown!,"butSave_Click",EventArgs.Empty);
					Assert.IsTrue(rig.WindowShown!.IsDisposed,"Saved, and closed.");
					List<FakeClaimsApi.Call> listCalls=fakeClaimsApi.Calls.FindAll(x => x.OperationId=="updateEtransNote");
					Assert.IsTrue(listCalls.Count>=2,listCalls.Count.ToString());
					StringAssert.Contains(listCalls[listCalls.Count-1].Body,"Called the payer");
				}
				finally {
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}

		///<summary>Batch: the payment is made, and none of the ERA's claims is known here to open it with. Nothing was said, and a second Batch was tried.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Batch_WhosePaymentCannotBeOpened_SaysThatItIsMade() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				long claimPaymentNum=OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.Insert(new ClaimPayment { CheckAmt=1234.5,CheckDate=DateTime.Today,CarrierName="Sample Dental Plan",IsPartial=true });
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerJson("finalizeEraPayment",new OpenPmsDentalBusiness.Api.FinalizeEraPaymentResponse { ClaimPaymentNum=claimPaymentNum });
				OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<OpenPmsDentalBusiness.Api.ApiArea,bool>? funcIsRoutedBefore=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride;
				try {
					rig.OpenEra();
					rig.AssertFree("gridClaimDetails","the ERA");
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => x==OpenPmsDentalBusiness.Api.ApiArea.Claims;
					WindowRig.Get<X835>(rig.WindowShown!,"_x835").ListClaimsPaid.ForEach(x => x.StateOfApi=null);
					WindowRig.CallWith(rig.WindowShown!,"butBatch_Click",EventArgs.Empty);
					Assert.IsFalse(rig.WindowShown!.IsDisposed);
					Assert.AreEqual(1,fakeClaimsApi.Calls.Count(x => x.OperationId=="finalizeEraPayment"));
				}
				finally {
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=null;
				}
			});
			StringAssert.Contains(listMessages.Single(),"The insurance payment of 1,234.50 was made");
			StringAssert.Contains(listMessages.Single(),"Batch Ins");
		}

		///<summary>The window is free for the question which payment it is, covered while that one is read, and free with it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnEraWithSeveralPayments_IsChosen_AndShown() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				rig.Practice.HasSeveral=true;
				rig.OpenEra();
				rig.WaitUntil(() => WindowRig.Get<Control>(rig.WindowShown!,"textNote").Text=="Sample note","the payment that was chosen");
				rig.AssertFree("gridClaimDetails","the ERA");
				Assert.AreEqual("0002",((FormEtrans835Edit)rig.WindowShown!).TranSetId835);
				CollectionAssert.AreEqual(new[] { "GET /etranss/31/Era","GET /etranss/31/Era?TransactionSet=0002" },rig.TakeCalls());
			},ChooseSecond);
			Assert.AreEqual(1,listMessages.Count,"Asked once: "+string.Join(" | ",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void AnEraWithSeveralPayments_OfWhichNoneIsChosen_Closes() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				rig.Practice.HasSeveral=true;
				rig.OpenEra();
				rig.WaitUntil(() => rig.WindowShown!.IsDisposed,"the window closes");//the question is closed as with its X
			});
		}
		#endregion The ERA

		#region The report
		[TestMethod]
		[Timeout(180000)]
		public void TheReportsClaims_AreCoveredUntilTheyAreThere_AndNotWhenNoEraIsSelectedAnyMore() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNoticeClaims");
				using ManualResetEventSlim hold=new ManualResetEventSlim();
				rig.OpenReport();
				GridOD gridClaims=WindowRig.Get<GridOD>(rig.WindowShown!,"gridClaims");
				rig.Practice.HoldEra=hold;
				rig.Select(0);
				rig.AssertCovered("gridClaims",ScreenLoadNoticeKind.Loading,"Loading","before the claims");
				WindowRig.Call(rig.WindowShown!,"butRefresh_Click");//the list is read again, and no ERA is selected
				rig.AssertFree("gridClaims","Refresh while the claims were loading");
				hold.Set();
				rig.Pump(300);
				Assert.AreEqual(0,gridClaims.ListGridRows.Count,"They came too late.");
				rig.Select(1);
				rig.WaitUntil(() => gridClaims.ListGridRows.Count==4,"the claims");
				rig.AssertFree("gridClaims","the claims");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheReportsClaims_WithoutAnAnswer_SayWhy_UntilNoEraIsSelectedAnyMore() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNoticeClaims");
				rig.OpenReport();
				rig.Practice.IsEraRefused=true;
				rig.Select(0);
				rig.AssertCovered("gridClaims",ScreenLoadNoticeKind.Failed,"The claims of the ERA cannot be shown now.","no answer");
				WindowRig.Call(rig.WindowShown!,"butRefresh_Click");
				rig.AssertFree("gridClaims","Refresh after no answer");
				rig.Practice.IsEraRefused=false;
				rig.Select(0);
				rig.WaitUntil(() => WindowRig.Get<GridOD>(rig.WindowShown!,"gridClaims").ListGridRows.Count==4,"the claims");
				rig.AssertFree("gridClaims","the claims");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheReportsClaims_OfAnEraWithSeveralPayments() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNoticeClaims");
				rig.OpenReport();
				rig.Practice.HasSeveral=true;
				rig.Select(0);
				rig.WaitUntil(() => WindowRig.Get<GridOD>(rig.WindowShown!,"gridClaims").ListGridRows.Count==4,"the claims of the payment that was chosen");
				rig.AssertFree("gridClaims","the claims");
				Assert.IsTrue(WindowRig.Get<Control>(rig.WindowShown!,"butSelectEob").Visible,"Another one can be chosen.");
			},ChooseSecond);
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNoticeClaims");
				rig.OpenReport();
				rig.Practice.HasSeveral=true;
				rig.Select(0);
				rig.WaitUntil(() => WindowRig.Get<object?>(rig.WindowShown!,"_eraRowDataSelected")==null,"no payment is chosen");//the question is closed as with its X
				rig.AssertFree("gridClaims","no payment was chosen");
			});
		}
		#endregion The report
	}
}
