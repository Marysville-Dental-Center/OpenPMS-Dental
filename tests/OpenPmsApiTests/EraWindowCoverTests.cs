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
			///<summary>For the match of one claim of the ERA, by its place: "Attached" (as all are without it), or "Found" while it has only been found by its number.</summary>
			public volatile Func<int,string>? FuncGetMatchKind;
			///<summary>The claim that the payer has answered in parts: with FuncGetMatchKind each part is matched with it, as in a practice.</summary>
			private const long CLAIM_IN_PARTS=81;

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
				JsonArray jsonArrayClaims=jsonObject["Message"]!["Claims"]!.AsArray();
				for(int i=0;i<jsonArrayClaims.Count;i++) {
					jsonArrayClaims[i]!["Sums"]=MakeSums();
					jsonArrayClaims[i]!["UnsentClaims"]=new JsonArray();
					jsonArrayClaims[i]!["MatchKind"]=FuncGetMatchKind?.Invoke(i)??"Attached";
					if(FuncGetMatchKind!=null && jsonArrayClaims[i]!["SplitWith"]!.AsArray().Count>0) {
						jsonArrayClaims[i]!["Claim"]!["ClaimNum"]=CLAIM_IN_PARTS;
					}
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
				fakeClaimsApi.AnswerJson("getEtrans",new OpenPmsDentalBusiness.Api.Etrans { EtransNum=ETRANS,Note="Sample note" },"\"3\"");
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

		///<summary>A claim that is matched with the ERA is not matched again, by a double click or by its tracking status: a claim that was split off from it would lose its place on the ERA, and its payment would be
		///shown as the first one's. One that the API has only found is matched, once. Somebody who may not enter payments can open a matched claim: nothing is asked of the API.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AClaimThatIsMatched_IsNotMatchedAgain_AndOneThatWasFoundOnce() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerJson("attachEraClaim",new { });
				List<FakeClaimsApi.Call> GetMatches() => fakeClaimsApi.Calls.FindAll(x => x.OperationId=="attachEraClaim");
				int indexFound=-1;
				rig.Practice.FuncGetMatchKind=x => x==indexFound && GetMatches().Count==0 ? "Found" : "Attached";
				OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<OpenPmsDentalBusiness.Api.ApiArea,bool>? funcIsRoutedBefore=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride;
				try {
					rig.OpenEra();
					rig.AssertFree("gridClaimDetails","the ERA");
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => x==OpenPmsDentalBusiness.Api.ApiArea.Claims;
					Security.CurUser=new Userod { UserNum=987654,UserName="Without rights" };//the match comes before the payment or the claim, which this test does not need
					Form form=rig.WindowShown!;
					GridOD gridClaimDetails=WindowRig.Get<GridOD>(form,"gridClaimDetails");
					ContextMenuStrip contextMenuStrip=WindowRig.Get<ContextMenuStrip>(form,"_contextMenuClaimDetails");
					void DoubleClick(int row) => WindowRig.CallWith(form,"gridClaimDetails_CellDoubleClick",new ODGridClickEventArgs(0,row,MouseButtons.Left));
					void AddTracking(int row) {
						gridClaimDetails.SetAll(false);
						gridClaimDetails.SetSelected(row);
						WindowRig.CallThis(form,"gridClaimDetails_RightClickHelper",contextMenuStrip.Items[1],EventArgs.Empty);
					}
					Assert.IsTrue(gridClaimDetails.ListGridRows.Exists(x => ((Hx835_Claim)x.Tag).IsSplitClaim),"One claim is in parts, and the others of its parts are asked about with it.");
					for(int i=0;i<gridClaimDetails.ListGridRows.Count;i++) {
						Assert.IsTrue(((Hx835_Claim)gridClaimDetails.ListGridRows[i].Tag).IsAttachedToClaim);
						DoubleClick(i);
						AddTracking(i);
						Assert.AreEqual(0,GetMatches().Count,"the claim "+i);
					}
					indexFound=gridClaimDetails.ListGridRows.FindIndex(x => !((Hx835_Claim)x.Tag).IsSplitClaim);
					rig.Practice.Change();
					WindowRig.Call(form,"Reads_AskAnew");
					rig.WaitUntil(() => !((Hx835_Claim)gridClaimDetails.ListGridRows[indexFound].Tag).IsAttachedToClaim,"the claim that is only found");
					DoubleClick(indexFound);
					DoubleClick(indexFound);
					AddTracking(indexFound);
					FakeClaimsApi.Call call=GetMatches().Single();
					Assert.AreEqual(((Hx835_Claim)gridClaimDetails.ListGridRows[indexFound].Tag).ClaimNum,(long)call.BodyJson!["ClaimNum"]!);
				}
				finally {
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}

		///<summary>The payer answered a claim in two parts. One is matched with the claim already, the other is only found by its number: opening that one matches it alone. Matched again too, the first one would take the
		///claims that were split off from it off the ERA.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APartThatIsMatchedWithTheClaim_IsNotMatchedAgain_WithTheOtherPart() {
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerJson("attachEraClaim",new { });
				List<FakeClaimsApi.Call> GetMatches() => fakeClaimsApi.Calls.FindAll(x => x.OperationId=="attachEraClaim");
				rig.Practice.FuncGetMatchKind=x => x==0 && GetMatches().Count==0 ? "Found" : "Attached";
				OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<OpenPmsDentalBusiness.Api.ApiArea,bool>? funcIsRoutedBefore=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride;
				try {
					rig.OpenEra();
					rig.AssertFree("gridClaimDetails","the ERA");
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => x==OpenPmsDentalBusiness.Api.ApiArea.Claims;
					Security.CurUser=new Userod { UserNum=987654,UserName="Without rights" };//the match comes before the payment, which this test does not need
					Form form=rig.WindowShown!;
					GridOD gridClaimDetails=WindowRig.Get<GridOD>(form,"gridClaimDetails");
					Hx835_Claim GetPart(int i) => (Hx835_Claim)gridClaimDetails.ListGridRows[i].Tag;
					Assert.IsTrue(GetPart(0).IsSplitClaim && GetPart(1).IsSplitClaim);
					Assert.AreEqual(GetPart(0).ClaimNum,GetPart(1).ClaimNum);
					Assert.IsTrue(!GetPart(0).IsAttachedToClaim && GetPart(1).IsAttachedToClaim);
					int clpSegmentIndex=GetPart(0).ClpSegmentIndex;
					WindowRig.CallWith(form,"gridClaimDetails_CellDoubleClick",new ODGridClickEventArgs(0,0,MouseButtons.Left));
					Assert.AreEqual(clpSegmentIndex,(int)GetMatches().Single().BodyJson!["ClpSegmentIndex"]!);
				}
				finally {
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}

		///<summary>A double click right after Detach Claim, before the ERA is read again, asks which claim it is. It matched the claim again that had just been detached.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AClaimThatWasDetachedAMomentAgo_IsAskedFor() {
			List<string> listWindows=new List<string>();
			WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				using ManualResetEventSlim hold=new ManualResetEventSlim();
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerJson("attachEraClaim",new { });
				fakeClaimsApi.AnswerJson("detachEraClaim",new { });
				OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<OpenPmsDentalBusiness.Api.ApiArea,bool>? funcIsRoutedBefore=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride;
				try {
					rig.OpenEra();
					rig.AssertFree("gridClaimDetails","the ERA");
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => x==OpenPmsDentalBusiness.Api.ApiArea.Claims;
					Form form=rig.WindowShown!;
					rig.Practice.HoldEra=hold;
					WindowRig.CallThis(form,"DetachClaimHelper",new List<int> { 3 });
					Assert.AreEqual(1,fakeClaimsApi.Calls.Count(x => x.OperationId=="detachEraClaim"));
					Hx835_Claim hx835_Claim=(Hx835_Claim)WindowRig.Get<GridOD>(form,"gridClaimDetails").ListGridRows[3].Tag;
					Assert.IsTrue(hx835_Claim.ClaimNum==0 && hx835_Claim.StateOfApi.Claim!=null,"The ERA is not read again yet.");
					listWindows.Clear();
					WindowRig.CallWith(form,"gridClaimDetails_CellDoubleClick",new ODGridClickEventArgs(0,3,MouseButtons.Left));
					Assert.AreEqual(nameof(FormEtrans835ClaimSelect),listWindows.FirstOrDefault());
					Assert.AreEqual(0,fakeClaimsApi.Calls.Count(x => x.OperationId=="attachEraClaim"));
					Assert.AreEqual(0L,hx835_Claim.ClaimNum);
				}
				finally {
					hold.Set();
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=null;
				}
			},form => {
				listWindows.Add(form.GetType().Name);
				return false;
			});
		}

		///<summary>A colleague wrote a note while the ERA was open here. Closed without Save, the window sent the old note back over it. Save asks first; No leaves both as they are.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteThatAColleagueWroteMeanwhile_IsNotWrittenOver() {
			List<string> listAsked=new List<string>();
			bool isYes=false;
			ChangedElsewhereL.FuncAskOverride=x => {
				listAsked.Add(x);
				return isYes;
			};
			Func<OpenPmsDentalBusiness.Api.ApiArea,bool>? funcIsRoutedBefore=null;
			bool isRouted=false;
			try {
				WindowRig.Run(() => {
					foreach(bool isSaved in new[] { false,true }) {
						using Rig rig=new Rig("_readsNotice");
						FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
						fakeClaimsApi.AnswerJson("getEtrans",new OpenPmsDentalBusiness.Api.Etrans { EtransNum=ETRANS,Note="Of a colleague" },"\"4\"");
						fakeClaimsApi.AnswerJson("updateEtransNote",new OpenPmsDentalBusiness.Api.Etrans { EtransNum=ETRANS });
						OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
						rig.OpenEra();
						rig.AssertFree("gridClaimDetails","the ERA");
						funcIsRoutedBefore=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride;
						isRouted=true;
						OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => x==OpenPmsDentalBusiness.Api.ApiArea.Claims;
						List<FakeClaimsApi.Call> GetSaves() => fakeClaimsApi.Calls.FindAll(x => x.OperationId=="updateEtransNote");
						if(isSaved) {
							Control textNote=WindowRig.Get<Control>(rig.WindowShown!,"textNote");
							textNote.Text="Called the payer";
							WindowRig.CallWith(rig.WindowShown!,"butSave_Click",EventArgs.Empty);
							Assert.AreEqual(1,listAsked.Count);
							StringAssert.Contains(listAsked[0],"Of a colleague");
							StringAssert.Contains(listAsked[0],"Called the payer");
							Assert.AreEqual(0,GetSaves().Count,"No.");
							Assert.IsFalse(rig.WindowShown!.IsDisposed,"It stays open.");
							Assert.AreEqual("Called the payer",textNote.Text);
							isYes=true;
							WindowRig.CallWith(rig.WindowShown!,"butSave_Click",EventArgs.Empty);
							StringAssert.Contains(GetSaves().Single().Body,"Called the payer");
						}
						else {
							rig.WindowShown!.Close();
							Assert.AreEqual("Of a colleague",(string)GetSaves().Single().BodyJson!["Note"]!,"As it is stored.");
							Assert.AreEqual(0,listAsked.Count);
						}
						Assert.IsTrue(rig.WindowShown!.IsDisposed);
						OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
						isRouted=false;
					}
				});
			}
			finally {
				ChangedElsewhereL.FuncAskOverride=null;
				OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=null;
				if(isRouted) {
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
				}
			}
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
