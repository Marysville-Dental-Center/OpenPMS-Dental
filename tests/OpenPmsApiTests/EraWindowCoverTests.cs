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
			private const string LIST="/api/v1/etrans835s/List";
			private readonly EraRig.B835 _b835=EraRig.Read(EraRig.MESSAGE);
			///<summary>While set, the answers for one ERA wait for it.</summary>
			public volatile ManualResetEventSlim? HoldEra;
			///<summary>The message has two payments, and the record does not say which it is.</summary>
			public volatile bool HasSeveral;
			///<summary>The answers for one ERA cannot be used.</summary>
			public volatile bool IsEraRefused;
			public volatile bool IsFirstEntered;
			///<summary>The answer for the ERA, before it is sent.</summary>
			public volatile Action<JsonObject>? ActionChange;
			///<summary>For the match of one claim of the ERA, by its place: "Attached" (as all are without it), or "Found" while it has only been found by its number.</summary>
			public volatile Func<int,string>? FuncGetMatchKind;
			///<summary>The answer for the list of ERAs, for these parameters.</summary>
			public volatile Func<Dictionary<string,string>,JsonObject>? FuncList;
			///<summary>The claim that the payer has answered in parts: with FuncGetMatchKind each part is matched with it, as in a practice.</summary>
			private const long CLAIM_IN_PARTS=81;

			public EraPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
			}

			protected override bool IsOfScreen(string path) {
				return path==REPORT || path==LIST || path.EndsWith("/Era",StringComparison.Ordinal);
			}

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				if(path==REPORT) {
					return new JsonObject { ["Items"]=new JsonArray(MakeItem(ETRANS),MakeItem(ETRANS_OTHER)),["ItemsNext"]=null };
				}
				if(path==LIST || (path=="" && dictQuery.ContainsKey("DateFrom"))) {
					return FuncList!(dictQuery);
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
				ActionChange?.Invoke(jsonObject);
				return jsonObject;
			}

			private static JsonObject MakeSums() {
				return new JsonObject { ["InsPayEst"]=10,["InsPayAmt"]=8,["WriteOffEst"]=2,["WriteOff"]=1 };
			}

			private static JsonObject MakeChoice(string transactionSet) {
				return new JsonObject { ["TransactionSet"]=transactionSet,["PayerName"]="Sample",["PayeeName"]="",["Amount"]=5,["IsCredit"]=true,["TraceNumber"]="T",["Patients"]=new JsonArray(),
					["UnknownAmounts"]=new JsonArray() };
			}

			public static JsonObject MakeItem(long etransNum) {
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

			public void ShowList() {
				ShowAway(new FormEtrans835s());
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

		///<summary>An OpenPMS API that tells what stood on a claim before (feature TypedPayments): its words are under the claim and above the claims, Finalize Payment is closed by its refusal, and staff may call the ERA finished.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(100)]
		[DataRow(150)]
		public void MoneyOnNoClaim_IsSaid_AndTheEraIsCalledFinished(int percent) {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				using IDisposable? zoom=EraPictures.UseZoom(percent);
				void Answer(double notEntered,double paidBefore,bool mayBeFinished,bool isFinished,string batchRefusal) {
					rig.Practice.ActionChange=x => {
						x["MayBeFinished"]=mayBeFinished;
						x["Finished"]=isFinished ? new JsonObject { ["UserNum"]=Security.CurUser.UserNum,["DateTime"]="2026-12-30T18:00:00Z",["NotEnteredPaid"]=33.6 } : null;
						x["BatchRefusal"]=batchRefusal;
						JsonNode jsonNodeClaim=x["Message"]!["Claims"]![0]!;
						jsonNodeClaim["NotEnteredPaid"]=notEntered;
						jsonNodeClaim["PaymentBefore"]=paidBefore==0 ? null : new JsonObject { ["Paid"]=paidBefore,["PaidWithoutEra"]=paidBefore,["PaidFromEras"]=0,["EraPays"]=113.6,["PaidAfter"]=paidBefore+113.6,
							["Missing"]=113.6-paidBefore,["WhyNotTheSame"]=null,["TypedMore"]=new JsonArray() };
					};
				}
				Answer(33.6,0,mayBeFinished:true,isFinished:false,"AllOnPayments");
				rig.OpenEra();
				rig.AssertFree("gridClaimDetails","the ERA");
				Form form=rig.WindowShown!;
				GridOD gridOD=WindowRig.Get<GridOD>(form,"gridClaimDetails");
				Assert.AreEqual("33.60 not on this claim.",gridOD.ListGridRows[0].Note);
				EraPictures.Save(form,"era-window-money-on-no-claim");
				Control GetStrip() => form.Controls.Find("labelFinished",true).Single();
				Assert.AreEqual("33.60 of this ERA is on no claim. It stays open until that is entered, or until somebody clicks Mark as Finished.",GetStrip().Text);
				Assert.IsTrue(GetStrip().Bottom<=gridOD.Top);
				int top=gridOD.Top;
				Control butFinished=form.Controls.Find("butFinished",true).Single();
				Assert.AreEqual("Mark as Finished",butFinished.Text);
				Assert.AreEqual(WindowRig.Get<Control>(form,"butDelete").Font.Size,butFinished.Font.Size,"The button follows the zoom.");
				Assert.AreEqual(WindowRig.Get<Control>(form,"butDelete").Font.Size,form.Controls.Find("labelNothingToFinalize",true).Single().Font.Size,"The reason follows the zoom.");
				Assert.IsFalse(butFinished.Parent!.Controls.Cast<Control>().Any(x => x!=butFinished && x.Visible && x.Bounds.IntersectsWith(butFinished.Bounds)),"Something is where the button stands.");
				Assert.IsFalse(WindowRig.Get<Control>(form,"butBatch").Enabled);
				WindowRig.CallWith(form,"butFinished_Click",EventArgs.Empty);//closed, which is No: nothing is sent
				void ShowNext(Func<bool> funcIsThere,string what) {
					rig.Practice.Change();
					WindowRig.Call(form,"Reads_AskAnew");
					rig.WaitUntil(funcIsThere,what);
				}
				Answer(0,0,mayBeFinished:false,isFinished:true,"AllOnPayments");
				ShowNext(() => butFinished.Text=="Not Finished","who called it finished");
				EraPictures.Save(form,"era-window-finished");
				StringAssert.Contains(GetStrip().Text,Security.CurUser.UserName+" marked this ERA as finished on 12/30/2026, with 33.60 on no claim.");
				Assert.AreEqual(top,gridOD.Top);
				Assert.AreEqual("",gridOD.ListGridRows[0].Note??"");
				Answer(0,80,mayBeFinished:false,isFinished:false,"ClaimsNotReceived");
				ShowNext(() => !butFinished.Visible,"nothing is on no claim");
				EraPictures.Save(form,"era-window-paid-before");
				Assert.AreEqual(0,form.Controls.Find("labelFinished",true).Length);
				Assert.IsTrue(gridOD.Top<top,"The claims are where they were without the strip.");
				Assert.AreEqual("80.00 was entered on this claim already, this payment isn't.",gridOD.ListGridRows[0].Note);
				Assert.IsTrue(WindowRig.Get<Control>(form,"butBatch").Enabled,"Batch says itself what it refuses.");
			});
			StringAssert.Contains(listMessages.Single(),"33.60 of this ERA is on no claim. Mark the ERA as finished without it?");
		}

		///<summary>Batch: the payment is made, and none of the ERA's claims is known here to open it with. Nothing was said, and a second Batch was tried.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Batch_WhosePaymentCannotBeOpened_SaysThatItIsMade() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				long claimPaymentNum=OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.Insert(new ClaimPayment { CheckAmt=1234.5,CheckDate=DateTime.Today,CarrierName="Sample Dental Plan",IsPartial=true });
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerJson("listClaimProcs",new JsonObject { ["Items"]=new JsonArray(),["Count"]=0,["Offset"]=0,["Next"]=null });//whether something is left for the payment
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
				CollectionAssert.AreEqual(new[] { "GET /etranss/31/Era","GET /etranss/31/Era?TransactionSet=0002" },rig.TakeCalls().Where(x => x.Contains("/Era")).ToArray());//the rows of its claims are read beside it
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

		#region The list
		///<summary>An OpenPMS API that lists the finalized ERAs with money on no claim: a choice of its own, a row for each claim, and staff may call one right as it is. Without the feature nothing of it is there.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(100)]
		[DataRow(150)]
		public void FinalizedWithMoneyOnNoClaim_IsAChoiceOfItsOwn(int percent) {
			bool isYes=false;
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig("_readsNotice");
				using IDisposable? zoom=EraPictures.UseZoom(percent);
				bool isSettled=false;
				rig.Practice.FuncList=x => {
					JsonObject jsonObjectItem=EraPractice.MakeItem(ETRANS);
					jsonObjectItem["NotEnteredPaid"]=33.6;
					JsonObject jsonObject=new JsonObject { ["Items"]=new JsonArray(jsonObjectItem),["ItemsNext"]=null };
					if(x.ContainsKey("EnteredShortOnly")) {
						jsonObjectItem["EnteredShort"]=new JsonArray(new JsonObject { ["ClaimNum"]=81,["ClaimNums"]=new JsonArray(81),["PatNum"]=7,["PatName"]="Exampleton, Pat",["DateService"]="2026-11-01",["ErasPay"]=113.6,
							["Entered"]=80,["Missing"]=33.6,["Kind"]="NotLinked",["EtransNums"]=new JsonArray(ETRANS),
							["Settled"]=isSettled ? new JsonObject { ["UserNum"]=Security.CurUser.UserNum,["DateTime"]="2026-12-30T18:00:00Z",["Missing"]=33.6 } : null });
						jsonObject["EnteredShort"]=new JsonObject { ["Claims"]=isSettled ? 0 : 1,["Missing"]=isSettled ? 0 : 33.6,["SettledClaims"]=isSettled ? 1 : 0,["TakenBackClaims"]=0,["UnreadableClaims"]=0 };
					}
					return jsonObject;
				};
				FakeClaimsApi fakeClaimsApi=rig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.Answer("updateEtransNote",x => {
					isSettled=true;
					rig.Practice.Change();
					return FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Etrans { EtransNum=ETRANS });
				});
				OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				try {
					rig.ShowList();
					Assert.AreEqual(0,rig.WindowShown!.Controls.Find("checkShort",true).Length,"An API without the feature.");
					int topBefore=WindowRig.Get<GridOD>(rig.WindowShown!,"gridMain").Top;
					WindowRig.Call(rig.WindowShown!,"FilterAndFillGrid");
					GridOD gridBefore=WindowRig.Get<GridOD>(rig.WindowShown!,"gridMain");
					rig.WaitUntil(() => gridBefore.ListGridRows.Count==1,"the ERAs of an API without the feature");
					Assert.IsFalse(gridBefore.Columns.Select(x => x.Heading).Contains("On No Claim"));
					EraPictures.Save(rig.WindowShown!,"eras-before");
					rig.WindowShown!.Close();
					OpenPmsDentalBusiness.Api.ClaimsArea.EnteredShort.FuncIsServedOverride=() => true;
					OpenPmsDentalBusiness.Api.ClaimsArea.TypedPayments.FuncIsServedOverride=() => true;
					rig.ShowList();
					Form form=rig.WindowShown!;
					GridOD gridOD=WindowRig.Get<GridOD>(form,"gridMain");
					OpenPmsDental.UI.CheckBox checkShort=(OpenPmsDental.UI.CheckBox)form.Controls.Find("checkShort",true).Single();
					Assert.IsFalse(checkShort.Parent!.Controls.Cast<Control>().Any(x => x!=checkShort && x.Visible && x.Bounds.IntersectsWith(checkShort.Bounds)),"Something is where the choice stands.");
					Control butSettle=form.Controls.Find("butShortSettle",true).Single();
					Assert.IsFalse(butSettle.Visible);
					Assert.AreEqual(WindowRig.Get<Control>(form,"butDeletedEras").Font.Size,butSettle.Font.Size,"The button follows the zoom.");
					Assert.AreEqual(WindowRig.Get<Control>(form,"checkAutomatableCarriersOnly").Font.Size,checkShort.Font.Size,"The choice follows the zoom.");
					int top=gridOD.Top;
					Assert.IsTrue(top>topBefore);
					WindowRig.Call(form,"FilterAndFillGrid");
					rig.WaitUntil(() => gridOD.ListGridRows.Count==1,"the ERAs");
					string[] arrayHeadings=gridOD.Columns.Select(x => x.Heading).ToArray();
					Assert.AreEqual("33.60",gridOD.ListGridRows[0].Cells[Array.IndexOf(arrayHeadings,"On No Claim")].Text);
					Assert.AreEqual("11/20/2026",gridOD.ListGridRows[0].Cells[Array.IndexOf(arrayHeadings,"Date")].Text);
					EraPictures.Save(form,"eras");
					rig.TakeCalls();
					checkShort.Checked=true;
					Control? GetStrip() => form.Controls.Find("labelShort",true).SingleOrDefault();
					rig.WaitUntil(() => GetStrip()!=null,"the claims");
					string asked=rig.TakeCalls().Single(x => x.Contains("/List"));
					StringAssert.Contains(asked,"DateFrom="+DateTime.Today.AddMonths(-24).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
					StringAssert.Contains(asked,"EnteredShortOnly=true");
					Assert.IsFalse(asked.Contains("Status="),asked);
					EraPictures.Save(form,"eras-finalized-with-money-on-no-claim");
					StringAssert.StartsWith(GetStrip()!.Text,"1 claim has 33.60 less than its ERAs pay. Money that the payer took back on paper");
					Assert.IsTrue(GetStrip()!.Bottom<=gridOD.Top);
					CollectionAssert.AreEqual(new[] { "113.60","80.00","33.60","Typed by hand, not entered from the ERA" },gridOD.ListGridRows[0].Cells.Skip(4).Select(x => x.Text).ToArray());
					Assert.IsTrue(butSettle.Visible && butSettle.Text=="Right as It Is");
					Assert.IsFalse(butSettle.Parent!.Controls.Cast<Control>().Any(x => x!=butSettle && x.Visible && x.Bounds.IntersectsWith(butSettle.Bounds)),"Something is where the button stands.");
					gridOD.SetSelected(0);
					WindowRig.Call(form,"Short_Settle");//No: nothing is sent
					Assert.AreEqual(0,fakeClaimsApi.Calls.Count);
					isYes=true;
					WindowRig.Call(form,"Short_Settle");
					Assert.AreEqual("{\"ClaimsSettled\":[{\"ClaimNum\":81,\"Missing\":33.6}]}",fakeClaimsApi.Calls.Single().Body);
					rig.WaitUntil(() => gridOD.ListGridRows.Count==1 && gridOD.ListGridRows[0].Cells.Last().Text.StartsWith("Right as it is: "+Security.CurUser.UserName),"who called it right");
					StringAssert.StartsWith(GetStrip()!.Text,"No claim is left to look at. Not counted: 1 ");
					gridOD.SetAll(false);
					gridOD.SetSelected(0);
					WindowRig.Call(form,"Short_ShowButtons");
					Assert.AreEqual("Count Again",butSettle.Text);
					EraPictures.Save(form,"eras-right-as-it-is");
					checkShort.Checked=false;
					rig.WaitUntil(() => GetStrip()==null,"the other ERAs again");
					CollectionAssert.AreEqual(arrayHeadings,gridOD.Columns.Select(x => x.Heading).ToArray());
					Assert.AreEqual(top,gridOD.Top);
					Assert.IsFalse(butSettle.Visible);
					StringAssert.Contains(rig.TakeCalls().Last(x => x.Contains("/List")),"DateFrom="+DateTime.Today.AddDays(-7).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
				}
				finally {
					OpenPmsDentalBusiness.Api.ClaimsArea.EnteredShort.FuncIsServedOverride=null;
					OpenPmsDentalBusiness.Api.ClaimsArea.TypedPayments.FuncIsServedOverride=null;
					OpenPmsDentalBusiness.Api.ApiClaims.FuncGetSessionOverride=null;
				}
			},form => {
				IEnumerable<Control> GetAll(Control control) => control.Controls.Cast<Control>().SelectMany(x => GetAll(x).Prepend(x));
				System.Windows.Forms.Button? butYes=isYes ? GetAll(form).OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text=="&Yes") : null;
				if(butYes==null) {
					return false;
				}
				form.BeginInvoke(new Action(butYes.PerformClick));
				return true;
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Exampleton, Pat has 33.60 less on this claim than its ERAs pay. Is that right, and nothing more to be entered?");
		}
		#endregion The list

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
