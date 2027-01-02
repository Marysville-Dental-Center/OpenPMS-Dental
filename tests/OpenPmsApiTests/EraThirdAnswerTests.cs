// era_supplemental with a third answer (docs/specs/era-typed-before.md): "the same payment", an additional one, or Cancel, as buttons. What was chosen goes with the preview and with Save, and the payment window has only what
// is missing. In the program's own windows, with made-up answers. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EraThirdAnswerTests {
		private const string TEXT="200.00 was entered on this claim already, not from an ERA. With this payment it has 532.00; the payer's message says 332.00.\r\nWhich payment is this?";
		private const string MESSAGE="ISA*00*          *00*          *ZZ*810624427      *ZZ*113504607      *261120*1450*^*00501*000000001*0*P*:~GS*HP*810624427*113504607*20261120*1450*1*X*005010X221A1~"
			+"ST*835*0001~BPR*I*332*C*CHK************20261121~TRN*1*TRACE-7*1810624427~DTM*405*20261120~N1*PR*SAMPLE DENTAL PLAN*XV*77777~N3*1 EXAMPLE WAY~N4*SAMPLEVILLE*WA*98000~"
			+"N1*PE*SYNTHETIC DENTAL OFFICE*XX*1999999999~LX*1~CLP*55/1*1*700*332*368*12*PCN-1~NM1*QC*1*EXAMPLETON*PAT****MI*S-100~DTM*232*20261101~"
			+"SVC*AD:D0150*400*200**1~DTM*472*20261101~CAS*PR*2*200~SVC*AD:D2391*300*132**1~DTM*472*20261101~CAS*PR*2*168~SE*19*0001~GE*1*1~IEA*1*000000001~";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private FakeClaimsApi Fake => _server.Claims!;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_dbName);
			Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => apiSession;
			ApiRows.FuncGetSessionOverride=() => apiSession;//the rows of the claim, before the question and before Save
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_transport?.Dispose();
			_server?.Dispose();
		}

		private static ProblemQuestion MakeQuestion() {
			return new ProblemQuestion { Code="era_supplemental",Text=TEXT,Choices=new List<ProblemQuestionChoicesItem> {
				new ProblemQuestionChoicesItem { Label="Same payment: add what is missing",Value="SamePayment" },new ProblemQuestionChoicesItem { Label="Another payment: add all of it",Value="Yes" },
				new ProblemQuestionChoicesItem { Label="Cancel",Value="No" } },Payment=MakePayment() };
		}

		private static ProblemQuestionPayment MakePayment() {
			return new ProblemQuestionPayment { Paid=200,PaidWithoutEra=200,PaidFromEras=0,EraPays=332,PaidAfter=532,Missing=132,WhyNotTheSame=null };
		}

		private static EraClaimPreviewRowsItem MakeRow(long procNum,string code,decimal paid,decimal fee,decimal typedBefore=0) {
			return new EraClaimPreviewRowsItem { RowKey="supp-"+procNum,ClaimProcNum=0,ProcNum=procNum,Status="Supplemental",CodeSent=code,FeeBilled=0,InsPayAmt=paid,DedApplied=0,WriteOff=0,AllowedOverride=null,Remarks="",
				IsNew=true,ProvNum=1,Date=new DateOnly(2026,11,1),MayEditWriteOff=true,CodeNum=null,ToothNum="",ProcFee=fee,ClaimPaymentTracking=0,ClaimPaymentNum=0,
				TypedBefore=typedBefore==0 ? null : new EraClaimPreviewRowsItemTypedBefore { InsPayAmt=typedBefore,DedApplied=0,WriteOff=0 } };
		}

		private static string? GetAnswer(System.Text.Json.Nodes.JsonNode? jsonNode) {
			return (string?)jsonNode?["Answers"]?["era_supplemental"];
		}

		///<summary>The claim's own row of a procedure that was not typed, as a first payment fills it.</summary>
		private static EraClaimPreviewRowsItem MakeRowStored(long claimProcNum,long procNum,string code,decimal paid,decimal fee,string status) {
			EraClaimPreviewRowsItem row=MakeRow(procNum,code,paid,fee);
			row.RowKey="row-"+claimProcNum;
			row.ClaimProcNum=claimProcNum;
			row.Status=status;
			row.IsNew=false;
			row.FeeBilled=fee;
			row.Stored=new EraClaimPreviewRowsItemStored { InsPayAmt=0,InsPayEst=0,DedApplied=0,WriteOff=0,AllowedOverride=60 };
			return row;
		}

		///<summary>The rows that are on the claim now, as listClaimProcs answers them.</summary>
		private void ServeRows(params ClaimProc[] arrayClaimProcs) {
			Fake.AnswerJson("listClaimProcs",new System.Text.Json.Nodes.JsonObject { ["Items"]=new System.Text.Json.Nodes.JsonArray(arrayClaimProcs.Select(x =>
				(System.Text.Json.Nodes.JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<ClaimProc>(),x)).ToArray()),["Count"]=arrayClaimProcs.Length,["Offset"]=0,["Next"]=null });
		}

		private static ClaimProc MakeStored(long claimProcNum,long procNum,double paid,long etrans835AttachNum=0) {
			return new ClaimProc { ClaimProcNum=claimProcNum,ClaimNum=81,ProcNum=procNum,Status=ClaimProcStatus.Received,InsPayAmt=paid,Etrans835AttachNum=etrans835AttachNum };
		}

		///<summary>The API: asks, and then has the rows that the answer means. listRowsSame: those of the same payment, else what is missing of two typed ones.</summary>
		private void Serve(List<EraClaimPreviewRowsItem>? listRowsSame=null,ClaimProc[]? arrayStored=null) {
			ServeRows(arrayStored??new[] { MakeStored(701,501,120),MakeStored(703,502,80) });
			Fake.AnswerProblem("previewEraClaim",409,ApiClaims.CodeQuestion,"Question",MakeQuestion());
			Fake.Answer("previewEraClaim",call => GetAnswer(call.BodyJson)=="No" ? FakeClaimsApi.Problem(409,ClaimsEraRouted.CodeCancelled,"Cancelled.",null)
				: FakeClaimsApi.Json(200,new EraClaimPreview { IsSupplemental=true,InsPayPlanNum=null,HasAllowedFeeSched=false,CanLeaveOutWriteOffs=false,IncludeWriteOffs=true,EnteredAs=GetAnswer(call.BodyJson)=="SamePayment" ? "SamePayment" : "AdditionalPayment",
					Rows=GetAnswer(call.BodyJson)=="SamePayment" ? listRowsSame??new List<EraClaimPreviewRowsItem> { MakeRow(501,"D0150",80,400,120),MakeRow(502,"D2391",52,300,80) }
						: new List<EraClaimPreviewRowsItem> { MakeRow(501,"D0150",200,400),MakeRow(502,"D2391",132,300) } },""));
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",MakeQuestion());
			Fake.Answer("receiveEraClaim",call => new FakeAnswer { Status=204,Body="" });
		}

		///<summary>A window that is still open afterwards, as after an error or a Save that was refused, is closed: nobody would.</summary>
		private static void Do(Form form,List<string> listSaid,Action action) {
			try {
				action();
			}
			catch(Exception ex) {
				listSaid.Add("Error: "+ex);
			}
			if(form.Visible && form.DialogResult==DialogResult.None) {
				form.Close();
			}
		}

		///<summary>value: what is chosen; "" is Cancel. Returns what the windows said and showed.</summary>
		///<param name="actionInWindow">In place of Save.</param>
		private List<string> EnterPayment(string value,Action<Form>? actionInWindow=null) {
			X835 x835=EraRig.Read(MESSAGE).X835;
			Hx835_Claim hx835_Claim=x835.ListClaimsPaid.Single();
			hx835_Claim.StateOfApi=new EraClaimState();
			Claim claim=new Claim { ClaimNum=81,PatNum=7,PlanNum=71,ClinicNum=0,ClaimStatus="R",ClaimType="P",DateService=new DateTime(2026,11,1),ClaimFee=700 };
			List<string> listSaid=new List<string>();
			bool isAnsweredHere=ClaimsApiQuestionL.FuncShowOverride==null;
			if(isAnsweredHere) {
				ClaimsApiQuestionL.FuncShowOverride=(text,buttons,labels,buttonDefault) => {
					listSaid.Add("Asked: "+text+" | "+string.Join(", ",labels!)+" | "+buttons+" "+buttonDefault);
					return value=="SamePayment" ? DialogResult.Yes : value=="Yes" ? DialogResult.No : DialogResult.Cancel;
				};
			}
			using IDisposable? zoom=EraPictures.UseZoom();
			List<string> listMessages=WindowRig.Run(() => EtransL.ImportEraClaimData(x835,hx835_Claim,claim,new Patient { PatNum=7,LName="Exampleton",FName="Pat" },new List<ClaimProc>()),form => {
				if(form is FormEtrans835ClaimPay) {
					form.BeginInvoke(new Action(() => Do(form,listSaid,() => {
						GridOD gridPayments=WindowRig.Get<GridOD>(form,"gridPayments");
						EraPictures.Save(form,"payment-window-"+value+"-"+gridPayments.ListGridRows.Count+"-rows");
						Control? controlStrip=form.Controls.Find("labelLinesWithoutRow",true).FirstOrDefault();
						listSaid.Add("Strip: "+(controlStrip?.Text??""));
						listSaid.Add("Window: "+string.Join("; ",gridPayments.ListGridRows.Select(x => x.Cells[9].Text))+" | entered "+WindowRig.Get<Control>(form,"textInsPayAmt").Text+", ERA "
							+WindowRig.Get<Control>(form,"textEobInsPayAmt").Text);
						if(actionInWindow!=null) {
							actionInWindow(form);
							return;
						}
						WindowRig.CallWith(form,"butSave_Click",EventArgs.Empty);
						listSaid.Add("After Save: "+form.DialogResult);
					})));
					return true;
				}
				return false;
			});
			if(isAnsweredHere) {
				ClaimsApiQuestionL.FuncShowOverride=null;
			}
			listSaid.Add("Messages: "+string.Join(" | ",listMessages));
			listSaid.AddRange(Fake.Calls.Select(x => x.OperationId+" "+(GetAnswer(x.BodyJson)??GetAnswer(x.BodyJson?["Payment"])??"(no answer)")+(x.OperationId=="receiveEraClaim"
				? " "+string.Join(", ",x.BodyJson!["Payment"]!["Procedures"]!.AsArray().Select(y => ((string?)y!["RowKey"]??((long)y["ClaimProcNum"]!).ToString(System.Globalization.CultureInfo.InvariantCulture))+" "+(decimal)y["InsPayAmt"]!)) : "")));
			Console.WriteLine(string.Join("\r\n",listSaid));
			return listSaid;
		}

		///<summary>The window has the rows of the API, and Save sends what was chosen without asking again.</summary>
		[TestMethod]
		[DataRow("SamePayment","80.00; 52.00 | entered 132.00, ERA 332.00","supp-501 80, supp-502 52")]
		[DataRow("Yes","200.00; 132.00 | entered 332.00, ERA 332.00","supp-501 200, supp-502 132")]
		public void AThirdAnswer_IsAButton_AndGoesWithSave(string value,string window,string rows) {
			Serve();
			List<string> listSaid=EnterPayment(value);
			Assert.AreEqual("Asked: "+TEXT+" | Same payment: add what is missing, Another payment: add all of it, Cancel | YesNoCancel Button3",listSaid[0]);
			Assert.AreEqual("Strip: "+(value=="Yes" ? "" : "The same payment: below is only what is missing of it. On the claim already: D0150 120.00, D2391 80.00."),listSaid[1]);
			Assert.AreEqual("Window: "+window,listSaid[2]);
			Assert.AreEqual("After Save: OK",listSaid[3]);
			CollectionAssert.AreEqual(new[] { "previewEraClaim (no answer)","previewEraClaim "+value },listSaid.Where(x => x.StartsWith("previewEraClaim",StringComparison.Ordinal)).ToArray());
			CollectionAssert.AreEqual(new[] { "receiveEraClaim (no answer) "+rows,"receiveEraClaim "+value+" "+rows },listSaid.Where(x => x.StartsWith("receiveEraClaim",StringComparison.Ordinal)).ToArray());
		}

		///<summary>Of two procedures only the first was typed. The second one's own row is entered and shown, whichever status it comes with: with Received the window took it for a payment from before, and sent it unseen.</summary>
		[TestMethod]
		[DataRow("NotReceived","132.00 | entered 132.00, ERA 332.00")]
		[DataRow("Received","132.00 | entered 132.00, ERA 332.00")]
		public void TheSamePayment_WithAProcedureThatWaits(string status,string window) {
			Serve(new List<EraClaimPreviewRowsItem> { MakeRowStored(702,502,"D2391",132,300,status) });
			List<string> listSaid=EnterPayment("SamePayment");
			Assert.AreEqual("Window: "+window,listSaid[2]);
			Assert.AreEqual("After Save: OK",listSaid[3]);
			StringAssert.StartsWith(listSaid.Last(),"receiveEraClaim SamePayment ");
			StringAssert.EndsWith(listSaid.Last()," 702 132");
		}

		///<summary>All of it was typed: a window without a row. Save says that the typed payment is this ERA's.</summary>
		[TestMethod]
		public void TheSamePayment_WithNothingMissing_IsAWindowWithoutARow() {
			Serve(new List<EraClaimPreviewRowsItem>());
			List<string> listSaid=EnterPayment("SamePayment");
			Assert.AreEqual("Strip: The same payment, and nothing of it is missing. Save says that what stands on the claim is this ERA's payment.",listSaid[1]);
			Assert.AreEqual("Window:  | entered 0.00, ERA 332.00",listSaid[2]);
			Assert.AreEqual("After Save: OK",listSaid[3]);
			Assert.AreEqual("receiveEraClaim SamePayment ",listSaid.Last());
		}

		///<summary>A server that knows no third answer: the program says the sums itself, before the server's words. Read from the rows that name no ERA; when they can't be read, the question is as the server asks it.</summary>
		[TestMethod]
		[DataRow(true,"200.00 stands on this claim already, and Open PMS doesn't know from which ERA. With this payment it has 532.00; the payer's message says 332.00.\r\n")]
		[DataRow(false,"")]
		public void OfAServerThatAsksYesOrNo_TheProgramSaysTheSums(bool canRead,string sentence) {
			const string question="You are about to post supplemental payments to this claim.\r\nContinue?";
			Fake.AnswerProblem("previewEraClaim",409,ApiClaims.CodeQuestion,"Question",new ProblemQuestion { Code="era_supplemental",Text=question,Choices=new List<ProblemQuestionChoicesItem> {
				new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" },new ProblemQuestionChoicesItem { Label="No",Value="No" } } });
			Fake.AnswerProblem("previewEraClaim",409,ClaimsEraRouted.CodeCancelled,"Cancelled.");
			if(canRead) {
				ServeRows(MakeStored(701,501,120),MakeStored(702,502,80));
			}
			else {
				Fake.AnswerProblem("listClaimProcs",403,"forbidden","No.");
			}
			List<string> listAsked=new List<string>();
			ClaimsApiQuestionL.FuncShowOverride=(text,buttons,labels,buttonDefault) => {
				listAsked.Add(text+" "+buttons+" "+buttonDefault);
				return DialogResult.No;
			};
			try {
				EnterPayment("No");
			}
			finally {
				ClaimsApiQuestionL.FuncShowOverride=null;
			}
			Assert.AreEqual(sentence+question+" YesNo Button2",listAsked.Single());
			Assert.AreEqual("No",GetAnswer(Fake.Calls.Last().BodyJson));
		}

		///<summary>A server that knows what is on the claim says it in its own text, also to a program that it offers Yes and No alone: the program's sentence does not stand beside it.</summary>
		[TestMethod]
		public void OfAServerThatSaysTheSumsItself_NothingIsAdded() {
			const string question="Yes enters this ERA's payment of $332.00 in addition to the $200.00 on this claim: it would have $532.00 then.";
			Fake.AnswerProblem("previewEraClaim",409,ApiClaims.CodeQuestion,"Question",new ProblemQuestion { Code="era_supplemental",Text=question,Choices=new List<ProblemQuestionChoicesItem> {
				new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" },new ProblemQuestionChoicesItem { Label="No",Value="No" } },Payment=new ProblemQuestionPayment { Paid=200,PaidWithoutEra=200,PaidFromEras=0,EraPays=332,PaidAfter=532,
				Missing=132,WhyNotTheSame="TypedMore" } });
			Fake.AnswerProblem("previewEraClaim",409,ClaimsEraRouted.CodeCancelled,"Cancelled.");
			ServeRows(MakeStored(701,501,120),MakeStored(702,502,80));
			List<string> listAsked=new List<string>();
			ClaimsApiQuestionL.FuncShowOverride=(text,buttons,labels,buttonDefault) => {
				listAsked.Add(text+" "+buttons+" "+buttonDefault);
				return DialogResult.No;
			};
			try {
				EnterPayment("No");
			}
			finally {
				ClaimsApiQuestionL.FuncShowOverride=null;
			}
			Assert.AreEqual(question+" YesNo Button2",listAsked.Single());
		}

		///<summary>This ERA was entered on the claim already: what stands on it is said once, and nothing of another ERA.</summary>
		[TestMethod]
		public void OfAnEraThatWasEnteredAlready_OnlyWhatStandsOnTheClaimIsSaid() {
			ProblemQuestion MakeYesNo(string code,string text) => new ProblemQuestion { Code=code,Text=text,Choices=new List<ProblemQuestionChoicesItem> {
				new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" },new ProblemQuestionChoicesItem { Label="No",Value="No" } } };
			Fake.AnswerProblem("previewEraClaim",409,ApiClaims.CodeQuestion,"Question",MakeYesNo("era_claim_already_entered","Entered already."));
			Fake.AnswerProblem("previewEraClaim",409,ApiClaims.CodeQuestion,"Question",MakeYesNo("era_supplemental","Supplemental?"));
			Fake.AnswerProblem("previewEraClaim",409,ClaimsEraRouted.CodeCancelled,"Cancelled.");
			ServeRows(MakeStored(701,501,332,etrans835AttachNum:9));
			List<string> listAsked=new List<string>();
			ClaimsApiQuestionL.FuncShowOverride=(text,buttons,labels,buttonDefault) => {
				listAsked.Add(text);
				return listAsked.Count==1 ? DialogResult.Yes : DialogResult.No;
			};
			try {
				EnterPayment("No");
			}
			finally {
				ClaimsApiQuestionL.FuncShowOverride=null;
			}
			CollectionAssert.AreEqual(new[] { "332.00 stands on this claim already.\r\nEntered already.","Supplemental?" },listAsked);
		}

		///<summary>An API that lists the feature is told that this program knows the third answer, in each request; another one, which would refuse the member, is not.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void TheThirdAnswer_IsAskedForWhereItIsServed(bool isServed) {
			Serve();
			OpenPmsDentalBusiness.Api.ClaimsArea.TypedPayments.FuncIsServedOverride=() => isServed;
			try {
				EnterPayment("SamePayment");
			}
			finally {
				OpenPmsDentalBusiness.Api.ClaimsArea.TypedPayments.FuncIsServedOverride=null;
			}
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.FindAll(x => x.OperationId=="previewEraClaim" || x.OperationId=="receiveEraClaim");
			Assert.AreEqual(4,listCalls.Count);
			Assert.IsTrue(listCalls.All(x => x.BodyJson!.AsObject().ContainsKey("TakesSamePayment")==isServed),string.Join("\r\n",listCalls.Select(x => x.Body)));
		}

		///<summary>A procedure split off in the payment window from a claim that was received before counted as entered, and the ERA's money for it stood on no claim: with a payment or with 0.00, typed or from another ERA. It is refused, and
		///nothing is sent. A claim on which nothing is received yet, or only from this ERA, is split as before.</summary>
		[TestMethod]
		[DataRow("SamePayment",ClaimProcStatus.Received,120.0,0L,true,DisplayName="A typed payment, the same one")]
		[DataRow("Yes",ClaimProcStatus.Received,120.0,0L,true,DisplayName="A typed payment, another one")]
		[DataRow("Yes",ClaimProcStatus.Received,0.0,0L,true,DisplayName="Received with 0.00")]
		[DataRow("Yes",ClaimProcStatus.Supplemental,120.0,9L,true,DisplayName="A payment from another ERA")]
		[DataRow("Yes",ClaimProcStatus.Received,120.0,7L,true,DisplayName="A payment from an ERA that is gone")]
		[DataRow("Yes",ClaimProcStatus.NotReceived,0.0,0L,false,DisplayName="Not received yet")]
		[DataRow("Yes",ClaimProcStatus.Received,120.0,8L,false,DisplayName="Only from this ERA")]
		public void ASplit_OfAClaimThatWasReceivedBefore_IsRefused(string value,ClaimProcStatus claimProcStatus,double paid,long etrans835AttachNum,bool isRefused) {
			ClaimProc claimProcFirst=MakeStored(701,501,paid,etrans835AttachNum);
			claimProcFirst.Status=claimProcStatus;
			ClaimProc claimProcSecond=MakeStored(703,502,0);
			claimProcSecond.Status=ClaimProcStatus.NotReceived;
			Serve(arrayStored:new[] { claimProcFirst,claimProcSecond });
			Fake.Answer("getEtrans835Attach",call => call.Path.EndsWith("/7",StringComparison.Ordinal) ? FakeClaimsApi.Problem(404,"not_found","Not found.",null)
				: FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Etrans835Attach { Etrans835AttachNum=etrans835AttachNum,ClaimNum=81,EtransNum=etrans835AttachNum==8 ? 31 : 99 }));
			Fake.AnswerJson("splitEraClaim",new ClaimSplitResult { Claim=new OpenPmsDentalBusiness.Api.Claim { ClaimNum=81 },NewClaim=new OpenPmsDentalBusiness.Api.Claim { ClaimNum=82 } });
			int countRows=0;
			DialogResult dialogResult=DialogResult.None;
			List<string> listSaid=EnterPayment(value,form => {
				GridOD gridPayments=WindowRig.Get<GridOD>(form,"gridPayments");
				GridRow gridRow=gridPayments.ListGridRows[1];
				gridRow.Cells[WindowRig.Get<int>(form,"_idxInsPayEst")].Text="0";//as the split asks for
				gridRow.Cells[WindowRig.Get<int>(form,"_idxSplit")].Text="X";
				WindowRig.CallWith(form,"butSplitProcs_Click",EventArgs.Empty);
				countRows=gridPayments.ListGridRows.Count;
				dialogResult=form.DialogResult;
				if(dialogResult==DialogResult.Cancel) {
					WindowRig.CallWith(form,"butSave_Click",EventArgs.Empty);//the window is closing: it wrote the payment without the procedure
				}
			});
			string messages=listSaid.Single(x => x.StartsWith("Messages: ",StringComparison.Ordinal));
			Assert.AreEqual(isRefused ? 0 : 1,Fake.Calls.Count(x => x.OperationId=="splitEraClaim"),messages);
			Assert.AreEqual(isRefused,messages.Contains("This claim can't be split here, because something on it is received already that isn't from this ERA. What you typed here was not saved. Open the claim again and enter the ERA's payment on the whole claim."),messages);
			Assert.AreEqual(isRefused ? 2 : 1,countRows,messages);
			Assert.IsFalse(Fake.Calls.Any(x => x.OperationId=="receiveEraClaim"));
			Assert.AreEqual(isRefused ? DialogResult.Cancel : DialogResult.None,dialogResult,"Refused, the window closes: Save would leave the 0.00 that was typed for the split.");
		}

		///<summary>Whether the claim may be split isn't known while its rows can't be read: nothing is sent, and the window closes. It stayed open with the 0.00 that was typed for the split, and Save left the ERA's money on no claim.</summary>
		[TestMethod]
		public void ASplit_WhenTheClaimCannotBeRead_IsNotSent_AndTheWindowCloses() {
			Serve();
			DialogResult dialogResult=DialogResult.OK;
			List<string> listSaid=EnterPayment("Yes",form => {
				Fake.ForgetAnswers("listClaimProcs");
				Fake.AnswerProblem("listClaimProcs",403,"forbidden","No.");
				GridRow gridRow=WindowRig.Get<GridOD>(form,"gridPayments").ListGridRows[1];
				gridRow.Cells[WindowRig.Get<int>(form,"_idxInsPayEst")].Text="0";
				gridRow.Cells[WindowRig.Get<int>(form,"_idxSplit")].Text="X";
				WindowRig.CallWith(form,"butSplitProcs_Click",EventArgs.Empty);
				dialogResult=form.DialogResult;
			});
			Assert.AreEqual(DialogResult.Cancel,dialogResult,string.Join("\r\n",listSaid));
			StringAssert.Contains(string.Join("\r\n",listSaid),"The claim wasn't split, because it isn't known what stands on it now. What you typed here was not saved. Open the claim again.");
			Assert.IsFalse(Fake.Calls.Any(x => x.OperationId=="splitEraClaim" || x.OperationId=="receiveEraClaim"));
		}

		///<summary>The server refuses the split, and the procedure stands at 0.00 with its X. Save says so and sends nothing; without the X it saves what stands there.</summary>
		[TestMethod]
		public void ASplit_ThatTheServerRefuses_IsNotSavedWithThe0_00ThatWasTypedForIt() {
			ClaimProc claimProc=MakeStored(701,501,0);
			claimProc.Status=ClaimProcStatus.NotReceived;
			Serve(arrayStored:new[] { claimProc });
			Fake.AnswerProblem("splitEraClaim",422,"era_split_refused","Refused.",detail:"Sample refusal.");
			DialogResult dialogResult=DialogResult.OK;
			int countSaves=-1;
			List<string> listSaid=EnterPayment("Yes",form => {
				GridRow gridRow=WindowRig.Get<GridOD>(form,"gridPayments").ListGridRows[1];
				gridRow.Cells[WindowRig.Get<int>(form,"_idxInsPayEst")].Text="0";
				gridRow.Cells[WindowRig.Get<int>(form,"_idxSplit")].Text="X";
				WindowRig.CallWith(form,"butSplitProcs_Click",EventArgs.Empty);
				WindowRig.CallWith(form,"butSave_Click",EventArgs.Empty);
				dialogResult=form.DialogResult;
				countSaves=Fake.Calls.Count(x => x.OperationId=="receiveEraClaim");
				gridRow.Cells[WindowRig.Get<int>(form,"_idxSplit")].Text="";
				WindowRig.CallWith(form,"butSave_Click",EventArgs.Empty);
			});
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="splitEraClaim"));
			Assert.AreEqual((DialogResult.None,0),(dialogResult,countSaves),string.Join("\r\n",listSaid));
			StringAssert.Contains(string.Join("\r\n",listSaid),"A procedure is marked in the Split column, and it was not split off.");
			Assert.IsTrue(Fake.Calls.Any(x => x.OperationId=="receiveEraClaim"),string.Join("\r\n",listSaid));
		}

		///<summary>The box itself: a button for each answer with its words, and its X is Cancel.</summary>
		[TestMethod]
		public void TheThreeAnswers_AreTheButtonsOfTheBox() {
			string? answer="(none)";
			List<string> listButtons=new List<string>();
			ApiQuestion apiQuestion=new ApiQuestion("era_supplemental",TEXT,MakeQuestion().Choices.Select(x => (x.Label,x.Value)).ToList());
			using IDisposable? zoom=EraPictures.UseZoom();
			WindowRig.Run(() => answer=ClaimsApiQuestionL.Ask(apiQuestion),form => {
				form.BeginInvoke(new Action(() => {
					EraPictures.Save(form,"question");
					IEnumerable<Control> GetAll(Control control) => control.Controls.Cast<Control>().SelectMany(x => GetAll(x).Prepend(x));
					listButtons.AddRange(GetAll(form).Where(x => x is System.Windows.Forms.Button && x.Visible).OrderBy(x => x.Left).Select(x => x.Text));
					form.Close();
				}));
				return true;
			});
			Assert.AreEqual("Same payment: add what is missing | Another payment: add all of it | Cancel",string.Join(" | ",listButtons));
			Assert.IsNull(answer);
		}

		///<summary>Cancel: no window opens, and nothing is entered or sent.</summary>
		[TestMethod]
		public void Cancel_SendsNothing() {
			Serve();
			List<string> listSaid=EnterPayment("");
			Assert.IsFalse(listSaid.Any(x => x.StartsWith("Window: ",StringComparison.Ordinal) || x.StartsWith("receiveEraClaim",StringComparison.Ordinal)),string.Join("\r\n",listSaid));
			Assert.AreEqual(1,Fake.Calls.Count);
		}
	}
}
