// CLAIMS-MOVE (docs/specs/claims-move-program.md, section 8): the insurance payment windows with the claims area served by the OpenPMS API.
// G18: the ERA claim payment window's rows from previewEraClaim (its questions first, a No makes nothing), its Save through receiveEraClaim
// (rows the preview made named by their key) and its Split Procs through splitEraClaim; the program's code with the area not served. On the fake
// API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsPaymentApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private readonly Dictionary<long,B.Claim> _dictClaimsDb=new Dictionary<long,B.Claim>();
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			_isServed=true;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isServed;
			B.ClaimsAreaRouted.FuncReadClaimOverride=claimNum => _dictClaimsDb.TryGetValue(claimNum,out B.Claim? claim) ? claim : null;
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsNextInsurance.ActionPrintProgram=null;
			B.ClaimsAreaRouted.FuncReadClaimOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static ProblemQuestion YesNoQuestion(string code,string text) {
			return new ProblemQuestion { Code=code,Text=text,Choices=new List<ProblemQuestionChoicesItem> {
				new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" },new ProblemQuestionChoicesItem { Label="No",Value="No" } } };
		}

		private static B.Claim MakeClaim() {
			return new B.Claim { ClaimNum=81,PatNum=5,PlanNum=11,InsSubNum=12,ProvTreat=3,ClinicNum=2,ClaimStatus="R",
				DateService=new DateTime(2026,11,2) };
		}

		private static List<B.ClaimProc> MakeClaimProcs() {
			return new List<B.ClaimProc> {
				new B.ClaimProc { ClaimProcNum=701,ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Received,ProvNum=4,PlanNum=11,FeeBilled=120,
					InsPayAmt=60,ClaimPaymentNum=90,ProcDate=new DateTime(2026,11,2) },
				new B.ClaimProc { ClaimProcNum=702,ClaimNum=81,ProcNum=502,Status=B.ClaimProcStatus.NotReceived,ProvNum=4,PlanNum=11,FeeBilled=80 },
			};
		}

		private static EraClaimPreview MakePreview() {
			return new EraClaimPreview { IsSupplemental=true,InsPayPlanNum=33,Rows=new List<EraClaimPreviewRowsItem> {
				new EraClaimPreviewRowsItem { RowKey="total",ClaimProcNum=0,ProcNum=0,Status="Supplemental",InsPayAmt=5,DedApplied=0,WriteOff=0,
					AllowedOverride=null,Remarks="Total remark",IsNew=true },
				new EraClaimPreviewRowsItem { RowKey="supp-501",ClaimProcNum=0,ProcNum=501,Status="Supplemental",FeeBilled=0,InsPayAmt=12.5m,
					DedApplied=2,WriteOff=1,AllowedOverride=70,Remarks="N130",ClaimAdjReasonCodes="45,253",IsNew=true },
				new EraClaimPreviewRowsItem { RowKey="row-702",ClaimProcNum=702,ProcNum=502,Status="NotReceived",InsPayAmt=40,IsNew=false },
			} };
		}

		#region G18: the ERA claim payment window
		[TestMethod]
		public void PreviewEraClaimIfServed_NotServed_FalseNothingSent() {
			_isServed=false;
			Assert.IsFalse(B.ClaimsPaymentRouted.PreviewEraClaimIfServed(41,7,MakeClaim(),MakeClaimProcs(),x => "Yes",
				out B.EraClaimPayRouted? eraClaimPayRouted,out string errorText));
			Assert.IsNull(eraClaimPayRouted);
			Assert.AreEqual("",errorText);
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void PreviewEraClaim_QuestionsFirst_ThenTheRowsAsTheProgramsClaimProcs() {
			Fake.AnswerProblem("previewEraClaim",409,ApiClaims.CodeQuestion,"Question",
				YesNoQuestion("era_supplemental","You are about to post supplemental payments to this claim.\r\nContinue?"));
			Fake.AnswerJson("previewEraClaim",MakePreview());
			List<string> listAsked=new List<string>();
			List<string> listTexts=new List<string>();
			Assert.IsTrue(B.ClaimsPaymentRouted.PreviewEraClaimIfServed(41,7,MakeClaim(),MakeClaimProcs(),x => { listAsked.Add(x.Code); listTexts.Add(x.Text); return "Yes"; },
				out B.EraClaimPayRouted? eraClaimPayRouted,out string errorText));
			Assert.AreEqual("",errorText);
			CollectionAssert.AreEqual(new[] { "era_supplemental" },listAsked);
			CollectionAssert.AreEqual(new[] { "You are about to post supplemental payments to this claim.\r\nContinue?" },listTexts);//its lines stay lines
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			Assert.AreEqual("/etranss/41/PreviewClaim",listCalls[0].Path);
			Assert.AreEqual(7,(int)listCalls[0].BodyJson!["ClpSegmentIndex"]!);
			Assert.AreEqual(81L,(long)listCalls[0].BodyJson!["ClaimNum"]!);
			Assert.AreEqual("Yes",(string)listCalls[1].BodyJson!["Answers"]!["era_supplemental"]!);
			Assert.IsNotNull(eraClaimPayRouted);
			Assert.IsTrue(eraClaimPayRouted.IsSupplemental);
			Assert.AreEqual(33L,eraClaimPayRouted.InsPayPlanNum);
			List<B.ClaimProc> listClaimProcs=eraClaimPayRouted.ListClaimProcs;
			Assert.AreEqual(3,listClaimProcs.Count,"The preview's rows, in its order.");
			B.ClaimProc claimProcTotal=listClaimProcs[0];
			Assert.AreEqual(0L,claimProcTotal.ClaimProcNum);
			Assert.AreEqual(0L,claimProcTotal.ProcNum);
			Assert.AreEqual(B.ClaimProcStatus.Supplemental,claimProcTotal.Status);
			Assert.AreEqual(3L,claimProcTotal.ProvNum,"The total row is the claim's, as TryImportEraClaimData makes it.");
			Assert.AreEqual(33L,claimProcTotal.PayPlanNum);
			Assert.AreEqual(-1d,claimProcTotal.AllowedOverride,"A blank allowed amount is the program's -1.");
			Assert.AreEqual("total",B.ClaimsPaymentRouted.GetRowKey(claimProcTotal));
			Assert.IsTrue(claimProcTotal.IsNew);
			B.ClaimProc claimProcSupp=listClaimProcs[1];
			Assert.AreEqual(0L,claimProcSupp.ClaimProcNum);
			Assert.AreEqual(501L,claimProcSupp.ProcNum);
			Assert.AreEqual(4L,claimProcSupp.ProvNum,"A supplemental row copies the received row, as CreateSuppClaimProcs does.");
			Assert.AreEqual(0L,claimProcSupp.ClaimPaymentNum);
			Assert.AreEqual(12.5,claimProcSupp.InsPayAmt);
			Assert.AreEqual(70d,claimProcSupp.AllowedOverride);
			Assert.AreEqual("45,253",claimProcSupp.ClaimAdjReasonCodes);
			Assert.AreEqual("supp-501",B.ClaimsPaymentRouted.GetRowKey(claimProcSupp));
			Assert.AreEqual("supp-501",B.ClaimsPaymentRouted.GetRowKey(claimProcSupp.Copy()),"The window's copies keep the key.");
			B.ClaimProc claimProcStored=listClaimProcs[2];
			Assert.AreEqual(702L,claimProcStored.ClaimProcNum);
			Assert.AreEqual(40d,claimProcStored.InsPayAmt);
			Assert.AreEqual("",B.ClaimsPaymentRouted.GetRowKey(claimProcStored),"A stored row is named by its number.");
			Assert.IsFalse(claimProcStored.IsNew);
		}

		///<summary>READS-DEPOSITS, section 7: the window opens on the preview alone, without a row of the claim; and what is sent of its rows is the same as when they were read from the database.</summary>
		[TestMethod]
		public void PreviewEraClaim_IsEnoughForTheWindow() {
			using PrefsFilled prefsFilled=new PrefsFilled();
			EraClaimPreview MakePreviewWhole() {
				EraClaimPreview eraClaimPreview=MakePreview();
				eraClaimPreview.HasAllowedFeeSched=true;
				eraClaimPreview.CanLeaveOutWriteOffs=true;
				eraClaimPreview.IncludeWriteOffs=false;
				foreach(EraClaimPreviewRowsItem row in eraClaimPreview.Rows) {
					row.ProvNum=row.ProcNum==0 ? 3 : 4;
					row.Date=new DateOnly(2026,11,2);
					row.MayEditWriteOff=row.ProcNum!=502;
					row.CodeNum=row.ProcNum==0 ? (long?)null : row.ProcNum+1000;
					row.ToothNum="3";
					row.ProcFee=row.ProcNum==0 ? (decimal?)null : 120;
					row.ClaimPaymentTracking=0;
					row.ClaimPaymentNum=0;
				}
				eraClaimPreview.Rows[2].Stored=new EraClaimPreviewRowsItemStored { InsPayAmt=7,AllowedOverride=-1 };
				eraClaimPreview.Rows[2].CodeSent="Z0220";
				eraClaimPreview.Rows[2].FeeBilled=80;
				return eraClaimPreview;
			}
			Fake.AnswerJson("previewEraClaim",MakePreviewWhole());
			B.EraClaimPayRouted eraClaimPayRoutedDb=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
			Assert.IsNull(eraClaimPayRoutedDb.Facts,"Off, the window reads what it needs beside the rows.");
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			B.Claim claimMatched=new B.Claim { ClaimNum=81,PatNum=5,PlanNum=11,ClinicNum=2,ClaimStatus="R",DateService=new DateTime(2026,11,2) };//as getEraEdit has it
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,claimMatched,new List<B.ClaimProc>(),x => null,out _)!;
			B.EraClaimPayFacts eraClaimPayFacts=eraClaimPayRouted.Facts!;
			Assert.AreEqual((false,true,true,false),(eraClaimPayFacts.IsWriteOffEditable,eraClaimPayFacts.HasAllowedFeeSched,eraClaimPayFacts.CanLeaveOutWriteOffs,eraClaimPayFacts.IncludeWriteOffs));
			CollectionAssert.AreEqual(new[] { (501L,1501L,"3",120d),(502L,1502L,"3",120d) },eraClaimPayFacts.ListProcedures.Select(x => (x.ProcNum,x.CodeNum,x.ToothNum,x.ProcFee)).ToList());
			Assert.AreEqual((702L,7d),(eraClaimPayFacts.GetStored().Single().ClaimProcNum,eraClaimPayFacts.GetStored()[0].InsPayAmt));
			string Show(B.ClaimProc x) => string.Join("|",x.ClaimProcNum,x.ProcNum,x.ClaimNum,x.PatNum,x.PlanNum,x.ClinicNum,x.ProvNum,x.Status,x.CodeSent,x.FeeBilled,x.DedApplied,x.AllowedOverride,x.InsPayAmt,x.WriteOff,x.Remarks,
				x.ClaimPaymentNum,x.ClaimPaymentTracking,x.IsNew,B.ClaimsPaymentRouted.GetRowKey(x));
			Assert.AreEqual("702|502|81|5|11|2|4|NotReceived|Z0220|80|0|-1|40|0||0|0|False|",Show(eraClaimPayRouted.ListClaimProcs[2]));
			string Send(B.EraClaimPayRouted x) => JsonSerializer.Serialize(B.ClaimsPaymentRouted.MakeEraPaymentEntry(x,x.ListClaimProcs,x.ListClaimProcs.Select(y => y.Copy()).ToList()),ApiJson.Options);
			Assert.AreEqual(Send(eraClaimPayRoutedDb),Send(eraClaimPayRouted));
			//Before a row is opened: the rest of it, as if the claim had been read from the start. What was typed stays.
			List<B.ClaimProc> listClaimProcsOld=eraClaimPayRouted.ListClaimProcs.Select(x => x.Copy()).ToList();
			eraClaimPayRouted.ListClaimProcs[1].InsPayAmt=15;
			eraClaimPayFacts.Complete(MakeClaim(),MakeClaimProcs(),33,eraClaimPayRouted.ListClaimProcs.Concat(listClaimProcsOld));
			eraClaimPayRoutedDb.ListClaimProcs[1].InsPayAmt=15;
			for(int i=0;i<3;i++) {
				foreach(System.Reflection.FieldInfo fieldInfo in typeof(B.ClaimProc).GetFields().Where(x => !x.IsStatic && !typeof(DateTime).IsAssignableFrom(x.FieldType))) {//new rows have the time at which they were made
					Assert.AreEqual(fieldInfo.GetValue(eraClaimPayRoutedDb.ListClaimProcs[i]),fieldInfo.GetValue(eraClaimPayRouted.ListClaimProcs[i]),i+" "+fieldInfo.Name);
				}
			}
			Assert.AreEqual((12.5,12L),(listClaimProcsOld[1].InsPayAmt,listClaimProcsOld[0].InsSubNum),"What the rows are compared with is whole too, and not what was typed.");
		}

		///<summary>The preview has the payer's texts whole. Nobody typed them, so they are made to fit, as when the program reads the message itself, and Save does not refuse them.</summary>
		[TestMethod]
		public void PreviewEraClaim_ThePayersLongTexts_AreMadeToFit() {
			using PrefsFilled prefsFilled=new PrefsFilled();
			string words=string.Concat(Enumerable.Repeat("Synthetic remark. ",17)).Substring(0,298);
			string codes=string.Join(",",Enumerable.Range(100,80));
			Assert.AreEqual((298,319),(words.Length,codes.Length));
			foreach(bool isRead in new[] { false,true }) {
				ApiRouting.FuncIsReadRoutedOverride=x => isRead && x==ApiArea.Claims;
				foreach((string remarks,string expected) in new[] { (words,words.Substring(0,251)+"..."),(words.Substring(0,255),words.Substring(0,255)),(new string('x',298),new string('x',252)+"...") }) {
					EraClaimPreview eraClaimPreview=MakePreview();
					eraClaimPreview.HasAllowedFeeSched=true;
					eraClaimPreview.CanLeaveOutWriteOffs=true;
					eraClaimPreview.IncludeWriteOffs=false;
					foreach(EraClaimPreviewRowsItem row in eraClaimPreview.Rows) {//the total row, a supplemental one and a stored one
						row.Remarks=remarks;
						row.ClaimAdjReasonCodes=codes;
						row.MayEditWriteOff=true;
					}
					_server.Claims=new FakeClaimsApi();//else it gives the answers of the round before first
					Fake.AnswerJson("previewEraClaim",eraClaimPreview);
					B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
					Assert.AreEqual(isRead,eraClaimPayRouted.Facts!=null);
					eraClaimPayRouted.Facts?.Complete(MakeClaim(),MakeClaimProcs(),33,eraClaimPayRouted.ListClaimProcs);
					foreach(B.ClaimProc claimProc in eraClaimPayRouted.ListClaimProcs) {
						Assert.AreEqual(expected,claimProc.Remarks,isRead+" "+claimProc.ProcNum);
						Assert.AreEqual(codes.Substring(0,255),claimProc.ClaimAdjReasonCodes,"Whole codes: 64 of three digits.");
					}
					Assert.IsTrue(B.ClaimsPaymentRouted.MakeEraPaymentEntry(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs).Procedures!.All(x => x.Remarks==expected));
				}
			}
		}

		[TestMethod]
		public void PreviewEraClaim_NoIsCancelled_NothingShown_ARefusalInTheApisWords() {
			Fake.AnswerProblem("previewEraClaim",409,B.ClaimsEraRouted.CodeCancelled,"Cancelled.");
			Assert.IsNull(B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => "No",out string errorText));
			Assert.AreEqual("",errorText);
			_server.Claims=new FakeClaimsApi();
			Fake.AnswerProblem("previewEraClaim",422,"unprocessable","The claim is not matched to this ERA claim.");
			Assert.IsNull(B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out errorText));
			Assert.AreEqual("The claim is not matched to this ERA claim.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
		}

		///<summary>The API answers 0 for an amount of the ERA that nobody can read, and names it.</summary>
		[TestMethod]
		public void PreviewEraClaim_AnAmountNobodyCanRead_IsNoAllowedAmountOf0_AndCantBeReadByMistake() {
			EraClaimPreviewRowsItem row=new EraClaimPreviewRowsItem { RowKey="row-702",ClaimProcNum=702,ProcNum=502,Status="NotReceived",InsPayAmt=40,AllowedOverride=0,FeeBilled=0,WriteOff=3,
				UnknownAmounts=new List<string> { "AllowedOverride","FeeBilled" } };
			Fake.AnswerJson("previewEraClaim",new EraClaimPreview { Rows=new List<EraClaimPreviewRowsItem> { row },Unreadable=new List<EraUnreadable> {
				new EraUnreadable { Kind="Amount",Place="Service",SegmentIndex=31,ClpSegmentIndex=7,SvcSegmentIndex=30,Text="7O.00",Leaves="Claim",Words="The allowed amount of D1110 can't be read." },
				new EraUnreadable { Kind="Code",Place="Service",SegmentIndex=30,ClpSegmentIndex=7,SvcSegmentIndex=30,Text="D1110",Leaves="Nothing",Words="A code has no type." } } });
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
			Assert.AreEqual("The allowed amount of D1110 can't be read.",eraClaimPayRouted.EraRowsNotRead.GetTexts(),"The window says what a person has to look up.");
			B.ClaimProc claimProc=eraClaimPayRouted.ListClaimProcs.Single();
			Assert.AreEqual("",eraClaimPayRouted.EraRowsNotRead.GetAmountText(claimProc,"FeeBilled",0));
			Assert.AreEqual("12.50",eraClaimPayRouted.EraRowsNotRead.GetAmountText(claimProc,"FeeBilled",12.5),"What was entered since.");
			Assert.AreEqual("0.00",eraClaimPayRouted.EraRowsNotRead.GetAmountText(claimProc,"DedApplied",0),"A 0 that the ERA has.");
			Assert.AreEqual("0.00",new B.EraRowsNotRead().GetAmountText(claimProc,"FeeBilled",0));
			Assert.AreEqual(-1d,claimProc.AllowedOverride,"Blank, not 0.");
			Assert.AreEqual(80d,claimProc.FeeBilled,"What the row has.");
			Assert.AreEqual(40d,claimProc.InsPayAmt);
			Assert.AreEqual(3d,claimProc.WriteOff);
			Assert.AreEqual(40m,row.InsPayAmt);
			Assert.IsNull(row.AllowedOverrideIfKnown);
			StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => row.AllowedOverride).Message,"AllowedOverride");
			EraClaimAdjudicationItem item=JsonSerializer.Deserialize<EraClaimAdjudicationItem>("{\"Name\":\"Synthetic\",\"Value\":\"\",\"IsRemark\":false,\"UnknownAmounts\":[\"Value\"]}",ApiJson.Options)!;
			Assert.IsNull(item.ValueIfKnown);
			Assert.ThrowsExactly<InvalidOperationException>(() => item.Value);
			JsonObject jsonObject=JsonSerializer.SerializeToNode(row,ApiJson.Options)!.AsObject();
			Assert.AreEqual(40m,(decimal)jsonObject["InsPayAmt"]!);
			Assert.IsFalse(jsonObject.Any(x => x.Key.EndsWith("IfKnown",StringComparison.Ordinal) || x.Key.EndsWith("AsAnswered",StringComparison.Ordinal)),"The JSON is the specification's.");
		}

		///<summary>The strip above the window's rows names them. The line is the one of the program's own reading, which the window marks in its list.</summary>
		[TestMethod]
		public void PreviewEraClaim_NamesTheLinesWithoutARow() {
			Fake.AnswerJson("previewEraClaim",new EraClaimPreview { WithoutRow=new List<EraLineWithoutRow> {
				new EraLineWithoutRow { ClpSegmentIndex=7,SegmentIndex=30,CodeBilled="Z0120",Fee=60,Paid=48,Reason="OnSplitOffClaim" },
				new EraLineWithoutRow { ClpSegmentIndex=7,SegmentIndex=99,CodeBilled="Z0220",Fee=0,Paid=0,Reason="SomethingNewer",UnknownAmounts=new List<string> { "Fee","Paid" } } } });
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
			B.Hx835_Proc MakeProc(int segmentIndex) => new B.Hx835_Proc { SvcSegmentIndex=segmentIndex,ProcCodeAdjudicated="Z0120",ProcCodeBilled="Z0120",ProcFee=60,InsPaid=48 };
			B.Hx835_Claim hx835_Claim=new B.Hx835_Claim { ClpSegmentIndex=7,ListProcs=new List<B.Hx835_Proc> { MakeProc(20),MakeProc(30) } };
			List<B.EraLineWithoutRow> listLines=eraClaimPayRouted.GetLinesWithoutRow(hx835_Claim);
			Assert.AreSame(hx835_Claim.ListProcs[1],listLines[0].Hx835_Proc);
			Assert.IsNull(listLines[1].Hx835_Proc);
			Assert.AreEqual("Not in a procedure's row: Z0120, fee 60.00, paid 48.00. Reason: its procedure is on a claim that was split off.\r\n"
				+"Not in a procedure's row: Z0220, paid \"?\".",string.Join("\r\n",listLines.Select(x => x.GetText())));
			_server.Claims=new FakeClaimsApi();
			Fake.AnswerJson("previewEraClaim",new EraClaimPreview());
			Assert.AreEqual(0,B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!.GetLinesWithoutRow(hx835_Claim).Count);
		}

		[TestMethod]
		public void ReceiveEraClaim_TheWindowsRows_NewOnesByKey_TheQuestionsAnsweredInThePayment() {
			Fake.AnswerJson("previewEraClaim",MakePreview());
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
			eraClaimPayRouted.ListClaimProcs[1].InsPayAmt=15;//Typed in the window.
			eraClaimPayRouted.ListClaimProcs[1].ClaimPaymentTracking=61;
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",
				YesNoQuestion("save_allowed_fees","Save the allowed amounts to the allowed fee schedule?"));
			Fake.Answer("receiveEraClaim",call => new FakeAnswer { Status=204,Body="" });
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,false,x => "No",out string errorText));
			Assert.AreEqual("",errorText);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Where(x => x.OperationId=="receiveEraClaim").ToList();
			Assert.AreEqual(2,listCalls.Count);
			JsonNode body=listCalls[1].BodyJson!;
			Assert.AreEqual("/etranss/41/ReceiveClaim",listCalls[1].Path);
			Assert.AreEqual(7,(int)body["ClpSegmentIndex"]!);
			Assert.AreEqual(81L,(long)body["ClaimNum"]!);
			Assert.AreEqual(33L,(long)body["InsPayPlanNum"]!);
			Assert.IsFalse((bool)body["IncludeWriteOffPercCoPay"]!);
			Assert.AreEqual("Supplemental",(string)body["Payment"]!["Mode"]!);
			Assert.AreEqual("No",(string)body["Payment"]!["Answers"]!["save_allowed_fees"]!);
			JsonArray jsonArrayRows=body["Payment"]!["Procedures"]!.AsArray();
			Assert.AreEqual(3,jsonArrayRows.Count);
			Assert.AreEqual("total",(string)jsonArrayRows[0]!["RowKey"]!);
			Assert.AreEqual(-1m,(decimal)jsonArrayRows[0]!["AllowedOverride"]!,"None, as the program stores it.");
			Assert.AreEqual(0L,(long)jsonArrayRows[1]!["ClaimProcNum"]!);
			Assert.AreEqual("supp-501",(string)jsonArrayRows[1]!["RowKey"]!);
			Assert.AreEqual(15m,(decimal)jsonArrayRows[1]!["InsPayAmt"]!);
			Assert.AreEqual(61L,(long)jsonArrayRows[1]!["ClaimPaymentTracking"]!);
			Assert.IsNull(jsonArrayRows[1]!["Status"],"CLAIMS-MOVE-13: receiveEraClaim refuses a row's Status (400); the preview set it.");
			Assert.AreEqual(702L,(long)jsonArrayRows[2]!["ClaimProcNum"]!);
			Assert.IsNull(jsonArrayRows[2]!["RowKey"]);
			Assert.IsNull(jsonArrayRows[2]!["Status"],"NotReceived is left to the mode.");
		}

		[TestMethod]
		public void ReceiveEraClaim_Refused_TheApisWords_NotSupplemental_ByProcedure() {
			Fake.AnswerJson("previewEraClaim",new EraClaimPreview { IsSupplemental=false,Rows=new List<EraClaimPreviewRowsItem> {
				new EraClaimPreviewRowsItem { RowKey="row-702",ClaimProcNum=702,ProcNum=502,Status="NotReceived",InsPayAmt=40 } } });
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
			Fake.AnswerProblem("receiveEraClaim",422,"unprocessable",
				"Please allocate all InsPay, Deductible, and Writeoff amounts from Total Payment rows to a procedure before continuing.");
			Assert.IsFalse(B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,true,x => null,out string errorText));
			Assert.AreEqual("Please allocate all InsPay, Deductible, and Writeoff amounts from Total Payment rows to a procedure before continuing.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
			JsonNode body=Fake.Calls.Last().BodyJson!;
			Assert.AreEqual("ByProcedure",(string)body["Payment"]!["Mode"]!);
			Assert.IsNull(body["InsPayPlanNum"],"No plan: left out.");
		}

		///<summary>Staff who had said Yes to the supplemental payment before the window were asked the same again when they pressed Save.</summary>
		[TestMethod]
		public void AQuestionAnsweredBeforeTheWindow_IsNotAskedAgain_AtItsSaveOrSplit() {
			const string TEXT="You are about to post supplemental payments to this claim.\r\nContinue?";
			Fake.AnswerProblem("previewEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("era_supplemental",TEXT));
			Fake.AnswerJson("previewEraClaim",MakePreview());
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => "Yes",out _)!;
			List<string> listAsked=new List<string>();
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("era_supplemental",TEXT));
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("save_allowed_fees","Save the allowed amounts to the allowed fee schedule?"));
			Fake.Answer("receiveEraClaim",call => new FakeAnswer { Status=204,Body="" });
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,false,x => { listAsked.Add(x.Code); return "No"; },out _));
			CollectionAssert.AreEqual(new[] { "save_allowed_fees" },listAsked);
			Assert.AreEqual("Yes",(string)Fake.Calls.Last().BodyJson!["Payment"]!["Answers"]!["era_supplemental"]!);
			listAsked.Clear();
			Fake.AnswerProblem("splitEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("era_supplemental","This claim was paid meanwhile.\r\nContinue?"));
			Fake.AnswerJson("splitEraClaim",new ClaimSplitResult { Claim=new Claim { ClaimNum=81 },NewClaim=new Claim { ClaimNum=82 } });
			B.ClaimsPaymentRouted.SplitEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,new List<B.ClaimProc> { eraClaimPayRouted.ListClaimProcs[1] },
				x => { listAsked.Add(x.Code); return "Yes"; },out _,out _);
			CollectionAssert.AreEqual(new[] { "era_supplemental" },listAsked,"In other words it is another question.");
		}

		[TestMethod]
		public void SplitEraClaim_TheRowsCheckedByNumberOrKey_TheOverpaidQuestion_TheNewClaim() {
			Fake.AnswerJson("previewEraClaim",MakePreview());
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
			Fake.AnswerProblem("splitEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("overpaid_procedures",
				"Remaining amount is negative.\r\nContinue?"));
			Fake.AnswerJson("splitEraClaim",new ClaimSplitResult { Claim=new Claim { ClaimNum=81 },NewClaim=new Claim { ClaimNum=82 } });
			List<B.ClaimProc> listSplit=new List<B.ClaimProc> { eraClaimPayRouted.ListClaimProcs[1],eraClaimPayRouted.ListClaimProcs[2] };
			long claimNumNew=B.ClaimsPaymentRouted.SplitEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,listSplit,x => "Yes",
				out string errorText,out bool isClaimProcsChanged);
			Assert.AreEqual(82L,claimNumNew);
			Assert.AreEqual("",errorText);
			Assert.IsFalse(isClaimProcsChanged);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("/etranss/41/SplitClaim",call.Path);
			JsonArray jsonArraySplit=call.BodyJson!["Split"]!.AsArray();
			Assert.AreEqual(0L,(long)jsonArraySplit[0]!["ClaimProcNum"]!);
			Assert.AreEqual("supp-501",(string)jsonArraySplit[0]!["RowKey"]!);
			Assert.AreEqual(702L,(long)jsonArraySplit[1]!["ClaimProcNum"]!);
			Assert.IsNull(jsonArraySplit[1]!["RowKey"]);
			Assert.AreEqual(3,call.BodyJson!["Payment"]!["Procedures"]!.AsArray().Count,"The window's rows as they are.");
			Assert.AreEqual("Yes",(string)call.BodyJson!["Answers"]!["overpaid_procedures"]!);
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimFee=80,InsPayAmt=40 };
			B.Claim claim=MakeClaim();
			B.ClaimsPaymentRouted.ReadSplitTotals(claim);
			Assert.AreEqual(80d,claim.ClaimFee,"The claim's totals as InsertSplitClaim leaves them.");
		}

		///<summary>After Split Procs the window's Save names every row that is left in the window, the total row and those with zeros too, and no other: the API's rule that a row its own preview would
		///make now, and the request does not name, is not written rests on it.</summary>
		[TestMethod]
		public void ReceiveEraClaim_AfterASplit_EveryRowOfTheWindow_AndNoOther() {
			Fake.AnswerJson("previewEraClaim",MakePreview());
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
			eraClaimPayRouted.ListClaimProcs[0].InsPayAmt=0;//the total row, set to 0 by staff
			eraClaimPayRouted.ListClaimProcs[2].InsPayAmt=0;//typed, so that the procedure may be split off
			Fake.AnswerJson("splitEraClaim",new ClaimSplitResult { Claim=new Claim { ClaimNum=81 },NewClaim=new Claim { ClaimNum=82 } });
			List<B.ClaimProc> listClaimProcsSplit=new List<B.ClaimProc> { eraClaimPayRouted.ListClaimProcs[2] };
			Assert.AreEqual(82L,B.ClaimsPaymentRouted.SplitEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,listClaimProcsSplit,x => null,out _,out _));
			eraClaimPayRouted.ListClaimProcs.RemoveAll(x => listClaimProcsSplit.Contains(x));//as the window does
			Fake.Answer("receiveEraClaim",call => new FakeAnswer { Status=204,Body="" });
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,false,x => null,out string errorText),errorText);
			JsonNode body=Fake.Calls.Last().BodyJson!;
			Assert.AreEqual(81L,(long)body["ClaimNum"]!);
			JsonArray jsonArrayRows=body["Payment"]!["Procedures"]!.AsArray();
			CollectionAssert.AreEqual(new[] { "0 total","0 supp-501" },jsonArrayRows.Select(x => (long)x!["ClaimProcNum"]!+" "+(string?)x["RowKey"]).ToList(),"The split row is not named.");
			Assert.AreEqual(0m,(decimal)jsonArrayRows[0]!["InsPayAmt"]!,"A row of zeros is named with its zeros.");
			Assert.AreEqual(0m,(decimal)jsonArrayRows[0]!["WriteOff"]!);
			Assert.AreEqual(0m,(decimal)jsonArrayRows[0]!["DedApplied"]!);
		}

		[TestMethod]
		public void SplitEraClaim_Preauth_ClaimProcsChanged_NothingSplit() {
			Fake.AnswerJson("previewEraClaim",MakePreview());
			B.EraClaimPayRouted eraClaimPayRouted=B.ClaimsPaymentRouted.PreviewEraClaim(41,7,MakeClaim(),MakeClaimProcs(),x => null,out _)!;
			Fake.AnswerProblem("splitEraClaim",409,B.ClaimsPaymentRouted.CodeClaimProcsChanged,
				"Status of procedures was changed back to preauth to match status of claim.");
			Assert.AreEqual(0L,B.ClaimsPaymentRouted.SplitEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,
				new List<B.ClaimProc> { eraClaimPayRouted.ListClaimProcs[2] },x => null,out string errorText,out bool isClaimProcsChanged));
			Assert.IsTrue(isClaimProcsChanged);
			Assert.AreEqual("Status of procedures was changed back to preauth to match status of claim.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
		}

		[TestMethod]
		public void InsurancePaymentPlanQuestion_ThePlansOffered_CancelIsNone() {
			ApiQuestion apiQuestion=new ApiQuestion(B.ClaimsPaymentRouted.CodeInsurancePaymentPlan,"Choose a payment plan.",
				new List<(string,string)> { ("Plan from 2026-01-05","33"),("Plan from 2026-03-02","34"),("None","0") });
			CollectionAssert.AreEqual(new List<long> { 33,34 },B.ClaimsPaymentRouted.GetPayPlanNums(apiQuestion));
			Assert.AreEqual("34",B.ClaimsPaymentRouted.GetPayPlanAnswer(apiQuestion,34));
			Assert.AreEqual("0",B.ClaimsPaymentRouted.GetPayPlanAnswer(apiQuestion,0),"The program's Cancel goes on with none.");
		}
		#endregion G18: the ERA claim payment window

		#region G22: Finalize Payment and Create Check
		[TestMethod]
		public void CreateFinalizePayment_ThisClaimOnly_TheProgramsSelection_ThePaymentReadBackWithItsAmount() {
			Fake.AnswerJson("createClaimPaymentBatch",new ClaimPayment { ClaimPaymentNum=95,CheckAmt=142.5m,IsPartial=true });
			B.ClaimPayment? claimPayment=B.ClaimsPaymentRouted.CreateFinalizePayment(81,true,null,
				x => new B.ClaimPayment { ClaimPaymentNum=x,IsPartial=true },out string errorText);
			Assert.AreEqual("",errorText);
			Assert.IsNotNull(claimPayment);
			Assert.AreEqual(95L,claimPayment.ClaimPaymentNum);
			Assert.AreEqual(142.5,claimPayment.CheckAmt,"CheckAmt is the attached rows' paid total, as the program sets it.");
			FakeClaimsApi.Call call=Fake.Calls.Single(x => x.OperationId=="createClaimPaymentBatch");
			Assert.AreEqual("/claimpayments/Batch",call.Path);
			Assert.AreEqual(81L,(long)call.BodyJson!["FinalizeClaimNum"]!);
			Assert.IsTrue((bool)call.BodyJson!["ThisClaimOnly"]!);
			Assert.IsNull(call.BodyJson!["ClaimNums"],"The program's selection: no claim list.");
			Assert.IsNull(call.BodyJson!["CheckAmt"],"The API answers the amount.");
			Assert.IsNull(call.BodyJson!["ClinicNum"],"Edit Claim: the claim's clinic.");
		}

		[TestMethod]
		public void CreateFinalizePayment_CreateCheck_EveryOutstandingRow_TheRowsClinic() {
			Fake.AnswerJson("createClaimPaymentBatch",new ClaimPayment { ClaimPaymentNum=96,CheckAmt=20m });
			Assert.IsNotNull(B.ClaimsPaymentRouted.CreateFinalizePayment(81,false,4,x => new B.ClaimPayment { ClaimPaymentNum=x },out _));
			FakeClaimsApi.Call call=Fake.Calls.Single(x => x.OperationId=="createClaimPaymentBatch");
			Assert.IsNull(call.BodyJson!["ThisClaimOnly"],"Batch and Create Check: every outstanding row.");
			Assert.AreEqual(4L,(long)call.BodyJson!["ClinicNum"]!);
		}

		[TestMethod]
		public void CreateFinalizePayment_NothingToAttach_TheApisWords_NothingRead() {
			Fake.AnswerProblem("createClaimPaymentBatch",409,"nothing_to_attach","There are no insurance payments to attach. Older insurance payments may "
				+"be filtered out due to the Preference 'Show $0 claim payments in batch ins for number days'.");
			int countRead=0;
			Assert.IsNull(B.ClaimsPaymentRouted.CreateFinalizePayment(81,false,null,x => { countRead++; return null; },out string errorText));
			StringAssert.StartsWith(errorText,"There are no insurance payments to attach.");
			Assert.AreEqual(0,countRead);
		}
		#endregion G22: Finalize Payment and Create Check

		#region G23: payment entry
		[TestMethod]
		public void MakeSuppClaimProcs_TheReceivedRows_AsTheProgramCopiesThem_KeyedByTheRowTheyFollow() {
			List<B.ClaimProc> listClaimProcs=MakeClaimProcs();
			listClaimProcs[0].PayPlanNum=33;
			listClaimProcs[0].DedApplied=5;
			listClaimProcs[0].Remarks="Paid";
			listClaimProcs.Add(new B.ClaimProc { ClaimProcNum=703,ClaimNum=81,ProcNum=0,Status=B.ClaimProcStatus.Received,InsPayAmt=10 });
			List<B.ClaimProc> listSupp=B.ClaimsPaymentRouted.MakeSuppClaimProcs(listClaimProcs,payPlanNum => payPlanNum==33);
			Assert.AreEqual(1,listSupp.Count,"Received procedure rows only; not a total row or a row not received.");
			B.ClaimProc claimProc=listSupp[0];
			Assert.AreEqual(0L,claimProc.ClaimProcNum);
			Assert.AreEqual(501L,claimProc.ProcNum);
			Assert.AreEqual(B.ClaimProcStatus.Supplemental,claimProc.Status);
			Assert.AreEqual(0d,claimProc.InsPayAmt+claimProc.DedApplied+claimProc.FeeBilled+claimProc.WriteOff);
			Assert.AreEqual(0L,claimProc.ClaimPaymentNum);
			Assert.AreEqual(0L,claimProc.PayPlanNum,"A closed payment plan is not carried, as the program's copy.");
			Assert.AreEqual("",claimProc.Remarks);
			Assert.AreEqual(DateTime.Today,claimProc.DateCP);
			Assert.AreEqual("supp-701",B.ClaimsPaymentRouted.GetRowKey(claimProc));
			Assert.AreEqual(60d,listClaimProcs[0].InsPayAmt,"The received row is left as it is.");
		}

		[TestMethod]
		public void ReceiveClaimPayment_ByTotal_TheTotalRowByKey_TheClaimsETag_TheNextInsuranceQuestionAnswered() {
			Fake.Answer("getClaim",call => FakeClaimsApi.Json(200,new Claim { ClaimNum=81 },"\"7\""));
			Fake.AnswerProblem("receiveClaimPayment",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("insurance_payment_plan_none","Go on?"));
			Fake.AnswerJson("receiveClaimPayment",new Claim { ClaimNum=81,ClaimStatus="R" });
			B.ClaimProc claimProcTotal=B.ClaimsPaymentRouted.TagNewRow(new B.ClaimProc { ClaimNum=81,Status=B.ClaimProcStatus.Received,InsPayAmt=90,
				DedApplied=10,PayPlanNum=33,Remarks="EOB 1" },"total",B.ClaimsPaymentRouted.NewRowTotal);
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByTotal,
				new List<B.ClaimProc> { claimProcTotal }),x => "Yes",out string errorText));
			Assert.AreEqual("",errorText);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Where(x => x.OperationId=="receiveClaimPayment").ToList();
			Assert.AreEqual(2,listCalls.Count,"Asked, then written.");
			Assert.AreEqual("/claims/81/ReceivePayment",listCalls[1].Path);
			StringAssert.Contains(listCalls[1].IfMatch,"7","The ETag of the claim read with getClaim.");
			JsonNode body=listCalls[1].BodyJson!;
			Assert.AreEqual("ByTotal",(string)body["Mode"]!);
			Assert.AreEqual(90m,(decimal)body["InsPayAmt"]!);
			Assert.AreEqual(10m,(decimal)body["DedApplied"]!);
			Assert.AreEqual("Yes",(string)body["Answers"]!["insurance_payment_plan_none"]!);
			JsonNode row=body["Procedures"]!.AsArray().Single()!;
			Assert.AreEqual(0L,(long)row["ClaimProcNum"]!);
			Assert.AreEqual("total",(string)row["RowKey"]!);
			Assert.AreEqual("Total",(string)row["NewRow"]!);
			Assert.AreEqual(33L,(long)row["PayPlanNum"]!);
			Assert.AreEqual("EOB 1",(string)row["Remarks"]!);
		}

		[TestMethod]
		public void ReceiveClaimPayment_Supplemental_TheNewRowsWithTheRowTheyFollow_ByProcedure_StoredRowsByNumber() {
			Fake.AnswerJson("receiveClaimPayment",new Claim { ClaimNum=81 });
			List<B.ClaimProc> listSupp=B.ClaimsPaymentRouted.MakeSuppClaimProcs(MakeClaimProcs(),payPlanNum => false);
			listSupp[0].InsPayAmt=7.5;
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeSupplemental,
				listSupp),x => null,out _));
			JsonNode body=Fake.Calls.Last(x => x.OperationId=="receiveClaimPayment").BodyJson!;
			Assert.AreEqual("Supplemental",(string)body["Mode"]!);
			Assert.IsNull(body["InsPayAmt"],"The entry's amounts are By Total's.");
			JsonNode row=body["Procedures"]!.AsArray().Single()!;
			Assert.AreEqual("supp-701",(string)row["RowKey"]!);
			Assert.AreEqual("Supplemental",(string)row["NewRow"]!);
			Assert.AreEqual(701L,(long)row["FromClaimProcNum"]!);
			Assert.AreEqual(7.5m,(decimal)row["InsPayAmt"]!);
			List<B.ClaimProc> listClaimProcs=MakeClaimProcs();
			listClaimProcs[1].InsPayAmt=40;
			listClaimProcs[1].Status=B.ClaimProcStatus.Received;
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByProcedure,
				new List<B.ClaimProc> { listClaimProcs[1] }),x => null,out _));
			row=Fake.Calls.Last(x => x.OperationId=="receiveClaimPayment").BodyJson!["Procedures"]!.AsArray().Single()!;
			Assert.AreEqual(702L,(long)row["ClaimProcNum"]!);
			Assert.IsNull(row["RowKey"]);
			Assert.IsNull(row["NewRow"]);
			Assert.AreEqual("Received",(string)row["Status"]!);
		}

		///<summary>The allowed amount is in the JSON itself, also when its cell is blank: left out, the row would keep the one it had.</summary>
		[TestMethod]
		public void ReceiveClaimPayment_TheAllowedAmount_IsAlwaysSaid() {
			Fake.AnswerJson("receiveClaimPayment",new Claim { ClaimNum=81 });
			B.ClaimProc claimProcOld=new B.ClaimProc { ClaimProcNum=702,ClaimNum=81,ProcNum=502,Status=B.ClaimProcStatus.Received,AllowedOverride=70 };
			foreach(double allowed in new double[] { -1,0,70 }) {
				B.ClaimProc claimProc=claimProcOld.Copy();
				claimProc.AllowedOverride=allowed;
				Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByProcedure,new List<B.ClaimProc> { claimProc },
					listClaimProcsOld:new List<B.ClaimProc> { claimProcOld }),x => null,out _));
				JsonNode row=Fake.Calls.Last(x => x.OperationId=="receiveClaimPayment").BodyJson!["Procedures"]!.AsArray().Single()!;
				Assert.AreEqual((decimal)allowed,(decimal)row["AllowedOverride"]!);
			}
		}

		[TestMethod]
		public void IsDateCleared_OnlyADateThatWasThere() {
			Assert.IsTrue(B.ClaimsPaymentRouted.IsDateCleared(new DateTime(2026,11,3)," "));
			Assert.IsFalse(B.ClaimsPaymentRouted.IsDateCleared(new DateTime(2026,11,3),"11/04/2026"));
			Assert.IsFalse(B.ClaimsPaymentRouted.IsDateCleared(DateTime.MinValue,""),"A row that had none.");
		}

		[TestMethod]
		public void ReceiveClaimPayment_PreauthByProcedure_TheEstimatesAsPreauthRows() {
			Fake.AnswerJson("receiveClaimPayment",new Claim { ClaimNum=81 });
			B.ClaimProc claimProc=new B.ClaimProc { ClaimProcNum=702,ClaimNum=81,ProcNum=502,Status=B.ClaimProcStatus.Preauth,InsPayEst=55 };
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByProcedure,
				new List<B.ClaimProc> { claimProc }),x => null,out _));
			JsonNode row=Fake.Calls.Last(x => x.OperationId=="receiveClaimPayment").BodyJson!["Procedures"]!.AsArray().Single()!;
			Assert.AreEqual("Preauth",(string)row["Status"]!);
			Assert.AreEqual(55m,(decimal)row["InsPayEst"]!);
		}

		[TestMethod]
		public void ReceiveClaimPayment_InPlace_EachRowsSecDateTEdit_RowChangedRefusedInTheApisWords() {
			Fake.AnswerProblem("receiveClaimPayment",409,"row_changed",
				"Another user changed this claim's procedures since you started typing. The claim is reloaded; please enter the payment again.");
			List<B.ClaimProc> listClaimProcs=MakeClaimProcs();
			DateTime dateTimeTyped=new DateTime(2026,12,1,9,30,0);
			Dictionary<long,DateTime> dictSecDateTEdit=new Dictionary<long,DateTime> { { 701,dateTimeTyped },{ 702,dateTimeTyped } };
			Assert.IsFalse(B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeInPlace,
				listClaimProcs,dictSecDateTEdit),x => null,out string errorText));
			StringAssert.StartsWith(errorText,"Another user changed this claim's procedures");
			JsonNode body=Fake.Calls.Last(x => x.OperationId=="receiveClaimPayment").BodyJson!;
			Assert.AreEqual("InPlace",(string)body["Mode"]!);
			JsonArray jsonArrayRows=body["Procedures"]!.AsArray();
			Assert.AreEqual(2,jsonArrayRows.Count);
			Assert.AreEqual(new DateTimeOffset(DateTime.SpecifyKind(dateTimeTyped,DateTimeKind.Local)),
				DateTimeOffset.Parse((string)jsonArrayRows[0]!["SecDateTEdit"]!,System.Globalization.CultureInfo.InvariantCulture));
		}

		[TestMethod]
		public void ReceiveClaimPayment_NotAskedAgain_ACancelledQuestionWritesNothing() {
			Fake.AnswerProblem("receiveClaimPayment",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("overpaid_procedures","Continue?"));
			Assert.IsFalse(B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByProcedure,
				MakeClaimProcs()),x => null,out string errorText));
			Assert.AreEqual("",errorText,"Cancelled: nothing shown.");
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="receiveClaimPayment"));
		}
		#endregion G23: payment entry

		#region Somebody else changed the claim, and the payment is refused
		private static readonly DateTime _dateTimeRead=new DateTime(2026,12,1,9,30,0);
		private const string TEXT_CHANGED="This claim was changed on another computer. Close it and open it again to see the change.";

		private static List<B.ClaimProc> MakeClaimProcsRead() {
			List<B.ClaimProc> listClaimProcs=MakeClaimProcs();
			listClaimProcs.ForEach(x => x.SecDateTEdit=_dateTimeRead);
			return listClaimProcs;
		}

		private static DateTimeOffset ToMoment(DateTime dateTime) {
			return new DateTimeOffset(DateTime.SpecifyKind(dateTime,DateTimeKind.Local));
		}

		[TestMethod]
		[DataRow(B.ClaimsPaymentRouted.ModeByProcedure)]
		[DataRow(B.ClaimsPaymentRouted.ModeByTotal)]
		public void PaymentEntry_EachStoredRow_TheTimeTheWindowReadItWith(string mode) {
			List<B.ClaimProc> listClaimProcsOld=MakeClaimProcsRead();
			List<B.ClaimProc> listClaimProcs=listClaimProcsOld.Select(x => x.Copy()).ToList();
			listClaimProcsOld[1].SecDateTEdit=DateTime.MinValue;
			ClaimPaymentEntry entry=B.ClaimsPaymentRouted.MakePaymentEntry(mode,listClaimProcs,listClaimProcsOld:listClaimProcsOld);
			Assert.AreEqual(ToMoment(_dateTimeRead),entry.Procedures![0].SecDateTEdit);
			Assert.IsNull(entry.Procedures[1].SecDateTEdit,"The window cannot tell: nothing is sent.");
			entry=B.ClaimsPaymentRouted.MakePaymentEntry(mode,listClaimProcs);
			Assert.IsNull(entry.Procedures![0].SecDateTEdit,"The rows as the window read them are not given.");
		}

		[TestMethod]
		public void PaymentEntry_Supplemental_TheTimeOfTheRowItFollows_ATotalRowHasNone() {
			List<B.ClaimProc> listSupp=B.ClaimsPaymentRouted.MakeSuppClaimProcs(MakeClaimProcsRead(),payPlanNum => false);
			List<B.ClaimProc> listSuppOld=listSupp.Select(x => x.Copy()).ToList();
			ClaimPaymentEntryProceduresItem row=B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeSupplemental,listSupp,listClaimProcsOld:listSuppOld).Procedures!.Single();
			Assert.AreEqual(701L,row.FromClaimProcNum);
			Assert.AreEqual(ToMoment(_dateTimeRead),row.SecDateTEdit);
			B.ClaimProc claimProcTotal=B.ClaimsPaymentRouted.TagNewRow(new B.ClaimProc { ClaimNum=81,SecDateTEdit=_dateTimeRead },"total",B.ClaimsPaymentRouted.NewRowTotal);
			row=B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByTotal,new[] { claimProcTotal },listClaimProcsOld:new[] { claimProcTotal.Copy() }).Procedures!.Single();
			Assert.IsNull(row.SecDateTEdit,"It follows no stored row.");
		}

		[TestMethod]
		public void OwnWrite_TheWindowsOwnChange_IsKnown_SomebodyElses_IsNot() {
			List<B.ClaimProc> listShown=MakeClaimProcsRead();
			List<B.ClaimProc> listDb=MakeClaimProcsRead();
			listDb[1].SecDateTEdit=_dateTimeRead.AddMinutes(5);//somebody else, before the window's own write
			Assert.IsTrue(B.ClaimProcsSeen.OwnWrite(listShown,() => listDb.Select(x => x.Copy()).ToList(),() => {
				listDb.ForEach(x => x.SecDateTEdit=_dateTimeRead.AddMinutes(10));
				return true;
			}));
			Assert.AreEqual(_dateTimeRead.AddMinutes(10),listShown[0].SecDateTEdit,"The window's own change.");
			Assert.AreEqual(_dateTimeRead,listShown[1].SecDateTEdit,"Changed by somebody else before, which the API has to see.");
			Assert.IsTrue(B.ClaimProcsSeen.OwnWrite(listShown,() => listDb.Select(x => x.Copy()).ToList(),() => true));
			Assert.AreEqual(_dateTimeRead.AddMinutes(10),listShown[0].SecDateTEdit,"Nothing changed.");
		}

		///<summary>CLICKS: a window that closes with its save does not read the rows again; one that stays open after all does.</summary>
		[TestMethod]
		public void OwnWrite_OfAWindowThatCloses_ReadsTheRowsOnlyWhenItStaysOpen() {
			List<B.ClaimProc> listShown=MakeClaimProcsRead();
			List<B.ClaimProc> listDb=MakeClaimProcsRead();
			int countReads=0;
			Action? actionStaysOpen=null;
			Assert.IsTrue(B.ClaimProcsSeen.OwnWrite(listShown,() => {
				countReads++;
				return listDb.Select(x => x.Copy()).ToList();
			},() => {
				listDb[0].SecDateTEdit=_dateTimeRead.AddMinutes(10);
				return true;
			},() => true,x => actionStaysOpen=x));
			Assert.AreEqual(1,countReads);
			Assert.AreEqual(_dateTimeRead,listShown[0].SecDateTEdit);
			actionStaysOpen!();
			Assert.AreEqual(2,countReads);
			Assert.AreEqual(_dateTimeRead.AddMinutes(10),listShown[0].SecDateTEdit);
		}

		[TestMethod]
		public void OwnWrite_WhereTheWindowCannotTell_NoTime() {
			List<B.ClaimProc> listShown=MakeClaimProcsRead();
			List<B.ClaimProc> listDb=MakeClaimProcsRead();
			List<B.ClaimProc> Read() => listDb.Select(x => x.Copy()).ToList();
			Assert.IsFalse(B.ClaimProcsSeen.OwnWrite(listShown,Read,() => {
				listDb[0].SecDateTEdit=_dateTimeRead.AddMinutes(1);
				return false;//refused, or no answer came
			}));
			Assert.AreEqual(DateTime.MinValue,listShown[0].SecDateTEdit);
			Assert.AreEqual(_dateTimeRead,listShown[1].SecDateTEdit,"Not changed meanwhile.");
			listShown=MakeClaimProcsRead();
			listDb=MakeClaimProcsRead();
			Assert.IsTrue(B.ClaimProcsSeen.OwnWrite(listShown,Read,() => {
				listDb.Add(new B.ClaimProc { ClaimProcNum=703,ClaimNum=81,SecDateTEdit=_dateTimeRead });
				return true;
			}));
			Assert.IsTrue(listShown.All(x => x.SecDateTEdit==DateTime.MinValue),"A row the window does not show.");
			listShown=MakeClaimProcsRead();
			Assert.ThrowsExactly<InvalidOperationException>(() => B.ClaimProcsSeen.OwnWrite(listShown,Read,() => throw new InvalidOperationException()));
			Assert.IsTrue(listShown.All(x => x.SecDateTEdit==DateTime.MinValue));
		}

		private static SystemCapabilities MakeCapabilities(string path,params string[] arrayFeatures) {
			return new SystemCapabilities { Parts=new List<SystemPart> { new SystemPart { Enabled=true,
				Resources=new List<SystemPartResourcesItem> { new SystemPartResourcesItem { Path=path,Features=arrayFeatures.ToList() } } } } };
		}

		[TestMethod]
		public void CreateFinalizePayment_TheClaimsRows_OnlyForAnApiThatTakesThem() {
			JsonNode? GetSent(List<B.ClaimProc>? listShown,SystemCapabilities? systemCapabilities) {
				Fake.AnswerJson("createClaimPaymentBatch",new ClaimPayment { ClaimPaymentNum=95,CheckAmt=60m });
				Assert.IsNotNull(B.ClaimsPaymentRouted.CreateFinalizePayment(81,true,null,x => new B.ClaimPayment { ClaimPaymentNum=x },out _,listClaimProcsShown:listShown,
					funcGetCapabilities:() => systemCapabilities));
				return Fake.Calls.Last(x => x.OperationId=="createClaimPaymentBatch").BodyJson!["ClaimProcs"];
			}
			SystemCapabilities systemCapabilitiesNew=MakeCapabilities("/claimpayments","AutoDeposit","BatchClaimProcs");
			JsonArray jsonArray=GetSent(MakeClaimProcsRead(),systemCapabilitiesNew)!.AsArray();
			CollectionAssert.AreEqual(new long[] { 701,702 },jsonArray.Select(x => (long)x!["ClaimProcNum"]!).ToArray());
			Assert.AreEqual(ToMoment(_dateTimeRead),DateTimeOffset.Parse((string)jsonArray[0]!["SecDateTEdit"]!,System.Globalization.CultureInfo.InvariantCulture));
			Assert.AreEqual(2,jsonArray[0]!.AsObject().Count);
			Assert.IsNull(GetSent(MakeClaimProcsRead(),MakeCapabilities("/claimpayments","AutoDeposit")),"An older API refuses a field it does not know.");
			Assert.IsNull(GetSent(MakeClaimProcsRead(),MakeCapabilities("/claims","BatchClaimProcs")));
			Assert.IsNull(GetSent(MakeClaimProcsRead(),null));
			Assert.IsNull(GetSent(null,systemCapabilitiesNew),"Create Check");
			List<B.ClaimProc> listOneUnknown=MakeClaimProcsRead();
			listOneUnknown[1].SecDateTEdit=DateTime.MinValue;
			Assert.IsNull(GetSent(listOneUnknown,systemCapabilitiesNew),"A list without one of the rows would look as if somebody else had added it.");
		}

		///<summary>Batch and This Claim Only with the claim's rows, the answer lost, and Yes to "Try it once more now?": the rows go again too, in the same request with the same key. It ended in an error of the program.</summary>
		[TestMethod]
		public void AnswerLost_TheBatchWithItsRows_GoesOnceMore() {
			for(int i=0;i<2;i++) {
				Fake.Answer("createClaimPaymentBatch",call => new FakeAnswer { IsAbort=true });
			}
			Fake.AnswerJson("createClaimPaymentBatch",new ClaimPayment { ClaimPaymentNum=90,CheckAmt=600 });
			int countAsked=0;
			B.ClaimPayment? claimPayment=B.ClaimsPaymentRouted.CreateFinalizePayment(81,true,null,x => new B.ClaimPayment { ClaimPaymentNum=x },out string errorText,listClaimProcsShown:MakeClaimProcsRead(),
				funcGetCapabilities:() => MakeCapabilities("/claimpayments","BatchClaimProcs"),funcAskAgain:x => {
					countAsked++;
					return true;
				});
			Assert.AreEqual("",errorText);
			Assert.AreEqual(1,countAsked);
			Assert.AreEqual(90L,claimPayment!.ClaimPaymentNum);
			Assert.AreEqual(600d,claimPayment.CheckAmt);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Where(x => x.OperationId=="createClaimPaymentBatch").ToList();
			Assert.AreEqual(3,listCalls.Count);
			Assert.AreEqual(1,listCalls.Select(x => x.IdempotencyKey+x.Body).Distinct().Count());
			Assert.IsTrue(listCalls[0].BodyJson!["ClaimProcs"]!.AsArray().Count>0);
		}

		[TestMethod]
		public void AChangeOnAnotherComputer_TheReasonIsShown_ADetailForTheProgramIsNot() {
			const string reason="There are no insurance payments to attach.";
			string Receive() {
				Assert.IsFalse(B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByProcedure,MakeClaimProcs()),x => null,
					out string errorText));
				return errorText;
			}
			string Finalize() {
				Assert.IsNull(B.ClaimsPaymentRouted.CreateFinalizePayment(81,true,null,x => null,out string errorText));
				return errorText;
			}
			foreach((string operationId,Func<string> func) in new (string,Func<string>)[] { ("receiveClaimPayment",Receive),("createClaimPaymentBatch",Finalize) }) {
				Fake.AnswerProblem(operationId,412,"precondition_failed","It changed since you read it",detail:TEXT_CHANGED+"\n"+reason);
				Fake.AnswerProblem(operationId,412,"precondition_failed","It changed since you read it",detail:"Read it again, re-apply the change and retry.");
				Assert.AreEqual(TEXT_CHANGED+"\r\n"+reason,func(),operationId);
				Assert.AreEqual(ApiPreconditionFailedException.GetUserMessage("item"),func(),operationId);
			}
		}
		#endregion Somebody else changed the claim, and the payment is refused

		#region G25: Process Unsent Claims of the Next Insurance
		private static ProblemQuestion NextInsuranceQuestion(params long[] arrayClaimNums) {
			return new ProblemQuestion { Code="next_insurance_claims",Text="There is at least one unsent claim for the next insurance on the received procedures.",
				Choices=new List<ProblemQuestionChoicesItem> {
					new ProblemQuestionChoicesItem { Label="Change the claim status to 'Waiting to send'",Value="WaitingToSend" },
					new ProblemQuestionChoicesItem { Label="Send",Value="Send" },new ProblemQuestionChoicesItem { Label="Print",Value="Print" },
					new ProblemQuestionChoicesItem { Label="Do nothing",Value="DoNothing" } },
				ClaimNums=arrayClaimNums.ToList() };
		}

		[TestMethod]
		public void ApplyNextInsuranceClaims_AlwaysAsked_TheAnswerApplied_PrintedByTheProgram() {
			Fake.AnswerProblem("applyNextInsuranceClaims",409,ApiClaims.CodeQuestion,"A question.",NextInsuranceQuestion(91,92));
			Fake.AnswerJson("applyNextInsuranceClaims",new ApplyNextInsuranceClaimsResponse { ClaimNums=new List<long> { 91,92 } });
			List<long> listPrinted=new List<long>();
			B.ClaimsNextInsurance.ActionPrintProgram=x => listPrinted.AddRange(x);
			Assert.IsTrue(B.ClaimsEraRouted.ApplyNextInsuranceClaims(41,7,81,out string errorText,x => "Print"));
			Assert.AreEqual("",errorText);
			CollectionAssert.AreEqual(new List<long> { 91,92 },listPrinted,"The question's claims, printed after the API set them waiting to send.");
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Where(x => x.OperationId=="applyNextInsuranceClaims").ToList();
			Assert.AreEqual(2,listCalls.Count);
			Assert.AreEqual("/etranss/41/NextInsuranceClaims",listCalls[1].Path);
			JsonNode body=listCalls[1].BodyJson!;
			Assert.AreEqual(7,(int)body["ClpSegmentIndex"]!);
			Assert.AreEqual(81L,(long)body["ClaimNum"]!);
			Assert.AreEqual("Print",(string)body["Answers"]!["next_insurance_claims"]!);
			Assert.AreEqual("",listCalls[1].IfMatch,"No ETag: the operation takes none.");
		}

		[TestMethod]
		public void ApplyNextInsuranceClaims_Refused_TheProgramsWords_NothingAsked() {
			Fake.AnswerProblem("applyNextInsuranceClaims",422,"unprocessable","The selected claim must be received before claims of the next insurance can be sent.");
			Assert.IsFalse(B.ClaimsEraRouted.ApplyNextInsuranceClaims(41,7,81,out string errorText,x => { Assert.Fail("Nothing asked."); return null; }));
			Assert.AreEqual("The selected claim must be received before claims of the next insurance can be sent.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
		}

		[TestMethod]
		public void ApplyNextInsuranceClaims_Cancelled_NothingWritten_NothingPrinted() {
			Fake.AnswerProblem("applyNextInsuranceClaims",409,ApiClaims.CodeQuestion,"A question.",NextInsuranceQuestion(91));
			B.ClaimsNextInsurance.ActionPrintProgram=x => Assert.Fail("Nothing printed.");
			Assert.IsFalse(B.ClaimsEraRouted.ApplyNextInsuranceClaims(41,7,81,out string errorText,x => null));
			Assert.AreEqual("",errorText);
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="applyNextInsuranceClaims"));
		}
		#endregion G25: Process Unsent Claims of the Next Insurance
	}
}
