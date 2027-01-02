// Edit Claim with the claims area through the OpenPMS API, clicked through: a payment whose answer is lost, sent again or not, the window closed and opened again; and Save, which never writes over a payment that
// arrived while the window was open (docs/specs/unfinished-ledger-saves.md, "What every window says"; docs/specs/claims-move-program.md, "The claim's rows"). The stand-in of the API writes the scratch
// database as the server does, and keeps the keys and the claim's version. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BERATests;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;
using UnitTestsCore;
using Api=OpenPmsDentalBusiness.Api;
using Rig=BPAYTests.LedgerWindowRig;

namespace BPAYTests {
	///<summary>The claims area of the API over the scratch database.</summary>
	internal sealed class ClaimServer:IDisposable {
		private readonly FakeApiServer _server;
		private readonly Api.ApiTransport _transport;
		private readonly object _lock=new object();
		private readonly Dictionary<string,string> _dictContent=new Dictionary<string,string>();
		///<summary>By the key, what was answered the first time, also when that was lost: the API gives the same again, whatever became of the record.</summary>
		private readonly Dictionary<string,(object answer,string version)> _dictAnswer=new Dictionary<string,(object answer,string version)>();
		private readonly Func<Api.ApiArea,bool>? _funcRoutedWas=Api.ApiRouting.FuncIsRoutedOverride;
		private readonly long _claimNum;
		///<summary>Each change of a row has a time of its own, however fast the test is.</summary>
		private static int _seconds;
		///<summary>So many answers more are lost.</summary>
		public int CountToLose;
		///<summary>Of this operation; "" for whichever comes first.</summary>
		public string OperationToLose="";
		///<summary>Why a change of an insurance payment is refused; null for none.</summary>
		public Func<JsonNode,(string code,string text)?>? FuncRefusePayment;
		///<summary>What is sent is done only by Finish, as by a server that was cut off and goes on later.</summary>
		public bool IsLate;
		private readonly List<Action> _listLate=new List<Action>();

		public ClaimServer(long claimNum) {
			_claimNum=claimNum;
			ApiTestKit.MakeCertificates();
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			Api.ApiSession apiSession=Api.ApiSession.Open(_transport,TimeProvider.System,Security.CurUser.UserNum,Api.ApiAuthMethod.Password,"WORKSTATION-1",null);
			Api.ApiClaims.FuncGetSessionOverride=() => apiSession;
			//Batch sends the claim's rows with it, as in the program
			ClaimsPaymentRouted.FuncGetCapabilitiesOverride=() => new Api.SystemCapabilities { Parts=new List<Api.SystemPart> { new Api.SystemPart { Enabled=true,
				Resources=new List<Api.SystemPartResourcesItem> { new Api.SystemPartResourcesItem { Path="/claimpayments",Features=new List<string> { "BatchClaimProcs" } } } } } };
			Api.ApiRouting.FuncIsRoutedOverride=x => x==Api.ApiArea.Claims;
			Claims.Answer("getClaim",call => FakeClaimsApi.Json(200,new Api.Claim { ClaimNum=_claimNum },GetVersion()));
			Claims.Answer("getClaimProc",call => FakeClaimsApi.Json(200,ReadRow(NumIn(call.Path)),"\"1\""));
			Claims.Answer("getClaimPayment",call => DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment WHERE ClaimPaymentNum="+POut.Long(NumIn(call.Path)))=="0" ? FakeClaimsApi.Problem(404,"not_found","Gone",null)
				: FakeClaimsApi.Json(200,ReadPayment(NumIn(call.Path)),"\"1\""));
			Claims.Answer("deleteClaimPayment",call => {
				DataCore.NonQ("DELETE FROM claimpayment WHERE ClaimPaymentNum="+POut.Long(NumIn(call.Path)));
				return FakeClaimsApi.Json(200,new Api.ApiEmpty());
			});
			Claims.Answer("saveClaimProc",call => {
				WriteRow(NumIn(call.Path),call.BodyJson!);
				return FakeClaimsApi.Json(200,ReadRow(NumIn(call.Path)));
			});
			Claims.Answer("updateClaimProc",call => {
				WriteRow(NumIn(call.Path),call.BodyJson!);
				return FakeClaimsApi.Json(200,new Api.ClaimProc { ClaimProcNum=NumIn(call.Path) });
			});
			Claims.Answer("receiveClaimPayment",call => Do(call,() => {
				foreach(JsonNode? jsonNode in call.BodyJson!["Procedures"]!.AsArray()) {
					WriteRow((long)jsonNode!["ClaimProcNum"]!,jsonNode);
				}
				DataCore.NonQ("UPDATE claim SET ClaimStatus='R',DateReceived=CURDATE() WHERE ClaimNum="+POut.Long(_claimNum));
			}));
			Claims.Answer("receiveEraClaim",call => Do(call,() => {
				foreach(JsonNode? jsonNode in call.BodyJson!["Payment"]!["Procedures"]!.AsArray()) {
					WriteRow((long)jsonNode!["ClaimProcNum"]!,jsonNode);
				}
			}));
			Claims.Answer("createClaimPayment",call => FuncRefusePayment?.Invoke(call.BodyJson!) is (string code,string text) refusal ? FakeClaimsApi.Problem(422,refusal.code,refusal.text,null)
				: Do(call,() => OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.Insert(new ClaimPayment { CheckAmt=(double)(decimal)call.BodyJson!["CheckAmt"]!,
				CheckNum=(string)call.BodyJson["CheckNum"]!,CheckDate=DateTime.Today,CarrierName="",BankBranch="",Note=(string?)call.BodyJson["Note"]??"" }),
				() => new Api.ClaimPayment { ClaimPaymentNum=PIn.Long(DataCore.GetScalar("SELECT MAX(ClaimPaymentNum) FROM claimpayment")) }));
			Claims.Answer("updateClaimPayment",call => {
				(string code,string text)? refusal=FuncRefusePayment?.Invoke(call.BodyJson!);
				if(refusal!=null) {
					return FakeClaimsApi.Problem(422,refusal.Value.code,refusal.Value.text,null);
				}
				ClaimPayment claimPayment=OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.SelectOne(NumIn(call.Path));
				claimPayment.CheckAmt=(double)((decimal?)call.BodyJson!["CheckAmt"]??(decimal)claimPayment.CheckAmt);
				claimPayment.CheckNum=(string?)call.BodyJson["CheckNum"]??claimPayment.CheckNum;
				claimPayment.Note=(string?)call.BodyJson["Note"]??claimPayment.Note;
				OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.Update(claimPayment);
				return FakeClaimsApi.Json(200,ReadPayment(claimPayment.ClaimPaymentNum));
			});
			Claims.Answer("createClaimPaymentBatch",call => Do(call,() => {
				long claimPaymentNum=OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.Insert(new ClaimPayment { CheckAmt=300,CheckNum="",CheckDate=DateTime.Today,CarrierName="",BankBranch="",Note="",IsPartial=true });
				DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(claimPaymentNum)+",SecDateTEdit="+NextTime()+" WHERE Status="+POut.Int((int)ClaimProcStatus.Received)+" AND ClaimNum="+POut.Long(_claimNum));
			},() => new Api.ClaimPayment { ClaimPaymentNum=PIn.Long(DataCore.GetScalar("SELECT MAX(ClaimPaymentNum) FROM claimpayment")),CheckAmt=300 }));
			Claims.Answer("saveClaimEdit",call => Do(call,() => {
				foreach(JsonNode? jsonNode in call.BodyJson!["ClaimProcs"]?.AsArray()??new JsonArray()) {
					WriteRow((long)jsonNode!["ClaimProcNum"]!,jsonNode);
				}
				DataCore.NonQ("UPDATE claim SET ClaimStatus='"+POut.String((string)call.BodyJson["Claim"]!["ClaimStatus"]!)+"' WHERE ClaimNum="+POut.Long(_claimNum));
			}));
		}

		public FakeClaimsApi Claims => _server.Claims!;

		public List<FakeClaimsApi.Call> CallsOf(string operationId) => Claims.Calls.Where(x => x.OperationId==operationId).ToList();

		private static long NumIn(string path) => path.Split('/').Select(x => long.TryParse(x,out long num) ? num : 0).First(x => x>0);

		private static JsonObject ReadRow(long claimProcNum) {
			ClaimProc claimProc=ClaimProcs.GetOneClaimProc(claimProcNum);
			JsonObject jsonObject=ClaimsEditRouted.MakeClaimProcUpdateJson(claimProc);
			jsonObject["ClaimProcNum"]=claimProcNum;
			jsonObject["SecDateTEdit"]=JsonValue.Create(Api.PracticeClock.ToApiOrByThisComputer(claimProc.SecDateTEdit));
			return jsonObject;
		}

		private static Api.ClaimPayment ReadPayment(long claimPaymentNum) {
			ClaimPayment claimPayment=OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.SelectOne(claimPaymentNum);
			return new Api.ClaimPayment { ClaimPaymentNum=claimPaymentNum,CheckAmt=(decimal)claimPayment.CheckAmt,CheckDate=DateOnly.FromDateTime(claimPayment.CheckDate),CheckNum=claimPayment.CheckNum };
		}

		private string GetVersion() {
			return "\""+DataCore.GetScalar("SELECT CONCAT(ClaimStatus,(SELECT CONCAT('-',COUNT(*),'-',CAST(SUM(InsPayAmt)*100 AS SIGNED)) FROM claimproc WHERE ClaimNum=claim.ClaimNum)) FROM claim WHERE ClaimNum="+POut.Long(_claimNum))+"\"";
		}

		///<summary>funcAnswer: what is answered; null for the claim.</summary>
		private FakeAnswer Do(FakeClaimsApi.Call call,Action action,Func<object>? funcAnswer=null) {
			(object answer,string version) MakeAnswer() => (funcAnswer?.Invoke()??new Api.Claim { ClaimNum=_claimNum },GetVersion());
			void DoAndKeep() {
				action();
				_dictAnswer[call.IdempotencyKey]=MakeAnswer();
			}
			lock(_lock) {
				string content=call.Path+call.IfMatch+call.Body;
				if(_dictContent.TryGetValue(call.IdempotencyKey,out string? contentBefore)) {
					if(content!=contentBefore) {
						return FakeClaimsApi.Problem(422,"idempotency_mismatch","The key was used for another request",null);
					}
				}
				else {
					if(call.IfMatch!="" && call.IfMatch!=GetVersion()) {
						return FakeClaimsApi.Problem(412,"precondition_failed","Changed",null);
					}
					_dictContent[call.IdempotencyKey]=content;
					if(IsLate) {
						_listLate.Add(DoAndKeep);
					}
					else {
						DoAndKeep();
					}
				}
				if(CountToLose>0 && (OperationToLose=="" || OperationToLose==call.OperationId)) {
					CountToLose--;
					return new FakeAnswer { IsAbort=true };
				}
				(object answer,string version)=_dictAnswer.TryGetValue(call.IdempotencyKey,out (object answer,string version) answerKept) ? answerKept : MakeAnswer();
				return FakeClaimsApi.Json(200,answer,version);
			}
		}

		public void Finish() {
			lock(_lock) {
				_listLate.ForEach(x => x());
				_listLate.Clear();
				IsLate=false;
			}
		}

		private static string NextTime() => "'"+DateTime.Today.AddHours(1).AddSeconds(++_seconds).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"'";

		private void WriteRow(long claimProcNum,JsonNode jsonNode) {
			if(claimProcNum==0) {//a payment by total or a supplemental one
				ClaimProc claimProcOf=ClaimProcs.RefreshForClaims(new List<long> { _claimNum })[0];
				claimProcNum=OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(new ClaimProc { ClaimNum=_claimNum,PatNum=claimProcOf.PatNum,PlanNum=claimProcOf.PlanNum,InsSubNum=claimProcOf.InsSubNum,ProvNum=claimProcOf.ProvNum,
					ProcNum=PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX(ProcNum),0) FROM claimproc WHERE ClaimProcNum="+((long?)jsonNode["FromClaimProcNum"]??0))),ProcDate=claimProcOf.ProcDate,DateCP=DateTime.Today });
			}
			string status=(string?)jsonNode["Status"]??nameof(ClaimProcStatus.Received);
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)Enum.Parse<ClaimProcStatus>(status))+(jsonNode["InsPayAmt"]==null ? "" : ",InsPayAmt="+((decimal)jsonNode["InsPayAmt"]!).ToString(CultureInfo.InvariantCulture))
				+",SecDateTEdit="+NextTime()+" WHERE ClaimProcNum="+POut.Long(claimProcNum));
		}

		///<summary>Somebody else at another computer enters a supplemental payment on the row: a new one, and the row that it follows keeps its time.</summary>
		public static void SupplementElsewhere(long claimProcNum,double amount) {
			ClaimProc claimProc=ClaimProcs.GetOneClaimProc(claimProcNum);
			claimProc.Status=ClaimProcStatus.Supplemental;
			claimProc.InsPayAmt=amount;
			claimProc.DateCP=DateTime.Today;
			OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(claimProc);
		}

		///<summary>Somebody else at another computer pays the row.</summary>
		public static void PayElsewhere(long claimProcNum,double amount) {
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt="+POut.Double(amount)+",SecDateTEdit="+NextTime()+" WHERE ClaimProcNum="+POut.Long(claimProcNum));
		}

		public void Dispose() {
			Api.ApiRouting.FuncIsRoutedOverride=_funcRoutedWas;
			Api.ApiClaims.FuncGetSessionOverride=null;
			ClaimsPaymentRouted.FuncGetCapabilitiesOverride=null;
			_transport.Dispose();
			_server.Dispose();
			ApiTestKit.AssemblyCleanup();
		}
	}

	[TestClass]
	public class ClaimWindowSavesTests {
		private const string ASKED="Try it once more now?";
		private Patient _patient=null!;
		private long _claimNum;
		///<summary>Paid 300.00 before.</summary>
		private long _claimProcNumFilling;
		///<summary>Waits.</summary>
		private long _claimProcNumCrown;
		private ClaimServer _claimServer=null!;
		private bool _isSplitAutoWas;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => x!=EnumPermType.None && x!=EnumPermType.AdjustmentTypeDeny && !GroupPermissions.IsReserved(x)).ToArray());
			_patient=BPayDb.CreatePatient("Saves");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(_patient,"Example Carrier "+Guid.NewGuid().ToString("N").Substring(0,6));
			Procedure procedureFilling=BPayDb.CreateProcedure(_patient,ProcStat.C,600);
			Procedure procedureCrown=BPayDb.CreateProcedure(_patient,ProcStat.C,1000);
			_claimNum=ClaimT.CreateClaim(new List<Procedure> { procedureFilling,procedureCrown },insuranceInfo,"P","SAV"+_patient.PatNum).ClaimNum;
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(_claimNum);
			_claimProcNumFilling=listClaimProcs.Single(x => x.ProcNum==procedureFilling.ProcNum).ClaimProcNum;
			_claimProcNumCrown=listClaimProcs.Single(x => x.ProcNum==procedureCrown.ProcNum).ClaimProcNum;
			ClaimServer.PayElsewhere(_claimProcNumFilling,300);
			DataCore.NonQ("UPDATE claim SET ClaimStatus='S',DateSent=CURDATE() WHERE ClaimNum="+POut.Long(_claimNum));
			_isSplitAutoWas=PrefC.GetBool(PrefName.ClaimPayByTotalSplitsAuto);
			SetSplitAuto(false);//By Total makes its total row
			_claimServer=new ClaimServer(_claimNum);
		}

		private static void SetSplitAuto(bool isSplitAuto) {
			Prefs.UpdateBool(PrefName.ClaimPayByTotalSplitsAuto,isSplitAuto);
			Cache.Refresh(InvalidType.Prefs);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_claimServer!=null) {
				_claimServer.Dispose();
				SetSplitAuto(_isSplitAutoWas);
			}
		}

		#region The window
		private FormClaimEdit Open() => new FormClaimEdit(Claims.GetClaim(_claimNum),_patient,Patients.GetFamily(_patient.PatNum));

		///<summary>Opens Edit Claim and works it. isTryAgain: the answer to "Try it once more now?".</summary>
		private List<string> Work(Action<FormClaimEdit> action,bool isTryAgain=false,double amount=500,Action? actionAtMarkAll=null,bool isAnother=false) {
			return Rig.Run(() => {
				FormClaimEdit formClaimEdit=Open();
				Rig.WithOpen(formClaimEdit,() => action(formClaimEdit));
			},text => {
				if(text.Contains(ASKED,StringComparison.Ordinal)) {
					return isTryAgain ? DialogResult.Yes : DialogResult.No;
				}
				if(text.Contains("Enter it as another payment?",StringComparison.Ordinal)) {
					return isAnother ? DialogResult.Yes : DialogResult.No;
				}
				if(text.Contains("All items will be marked received",StringComparison.Ordinal)) {
					actionAtMarkAll?.Invoke();
					return DialogResult.OK;
				}
				if(text.Contains("has not been finalized",StringComparison.Ordinal)) {
					return DialogResult.Yes;
				}
				return text.Contains("Some of the items are marked received",StringComparison.Ordinal) ? DialogResult.OK : (DialogResult?)null;
			},form => {
				if(form is FormClaimPayTotal formClaimPayTotal) {
					GridOD gridOD=Rig.Get<GridOD>(form,"gridMain");
					gridOD.ListGridRows[0].Cells[gridOD.Columns.GetIndex("Ins Pay")].Text=amount.ToString("F2",CultureInfo.InvariantCulture);
					Rig.Call(form,"butSave_Click");
					return formClaimPayTotal.DialogResult==DialogResult.OK;
				}
				if(form is FormClaimProc) {
					Rig.Get<Control>(form,"textInsPayAmt").Text=amount.ToString("F2",CultureInfo.InvariantCulture);
					Rig.Call(form,"textInsPayAmt_Leave");
					Rig.Call(form,"butSave_Click");
					return form.DialogResult==DialogResult.OK;
				}
				return false;
			});
		}

		///<summary>What stands in the Ins Pay column, in the order of the rows.</summary>
		private static string GetPaidShown(FormClaimEdit formClaimEdit) {
			GridOD gridOD=Rig.Get<GridOD>(formClaimEdit,"gridProc");
			return string.Join(" ",gridOD.ListGridRows.Select(x => (x.Tag as ClaimProc)?.InsPayAmt.ToString("F0",CultureInfo.InvariantCulture)));
		}

		private static void ChooseReceived(FormClaimEdit formClaimEdit) {
			Rig.Get<OpenPmsDental.UI.ComboBox>(formClaimEdit,"comboClaimStatus").SelectedIndex=Rig.Get<List<ClaimStatus>>(formClaimEdit,"_listClaimStatuses").IndexOf(ClaimStatus.Received);
		}

		private static void Press(FormClaimEdit formClaimEdit,string mode) {
			if(mode=="Supplemental") {
				Rig.Get<GridOD>(formClaimEdit,"gridProc").SetSelected(0,true);//the one that is received
			}
			Rig.Call(formClaimEdit,mode=="By Total" ? "butPayTotal_Click" : mode=="Supplemental" ? "butPaySupp_Click" : "butPayProc_Click");
		}

		private double PaidOf(long claimProcNum) => PIn.Double(DataCore.GetScalar("SELECT InsPayAmt FROM claimproc WHERE ClaimProcNum="+POut.Long(claimProcNum)));
		private double PaidInAll() => PIn.Double(DataCore.GetScalar("SELECT SUM(InsPayAmt) FROM claimproc WHERE ClaimNum="+POut.Long(_claimNum)));
		#endregion The window

		#region A payment without an answer
		///<summary>Yes: the same request, with its key and the claim's version as it was; there is one payment, and the window shows it.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("By Procedure")]
		[DataRow("Supplemental")]
		public void AnswerLost_Yes_IsTheSameRequest_AndOnePayment(string mode) {
			_claimServer.CountToLose=2;
			string shown="";
			List<string> listMessages=Work(x => {
				Press(x,mode);
				shown=GetPaidShown(x);
			},isTryAgain:true);
			string messages=string.Join(" | ",listMessages);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains(ASKED,StringComparison.Ordinal)),messages);
			StringAssert.Contains(messages,"Don't enter it again.");
			List<FakeClaimsApi.Call> listCalls=_claimServer.CallsOf("receiveClaimPayment");
			Assert.AreEqual(3,listCalls.Count,messages);
			Assert.AreEqual(1,listCalls.Select(x => x.IdempotencyKey+x.IfMatch+x.Body).Distinct().Count(),messages);
			Assert.AreEqual(800d,PaidInAll(),messages);
			Assert.IsTrue(shown.Split(' ').Contains("500"),shown);
		}

		///<summary>No: the window reads the claim, so the payment that arrived is seen. Nothing more is sent.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("By Procedure")]
		[DataRow("Supplemental")]
		public void AnswerLost_No_TheWindowShowsThePaymentThatArrived(string mode) {
			_claimServer.CountToLose=2;
			string shown="";
			string messages=string.Join(" | ",Work(x => {
				Press(x,mode);
				shown=GetPaidShown(x);
			}));
			Assert.AreEqual(2,_claimServer.CallsOf("receiveClaimPayment").Count,messages);
			Assert.AreEqual(800d,PaidInAll(),messages);
			Assert.IsTrue(shown.Split(' ').Contains("500"),shown);
		}

		///<summary>Closed after No, before the server had finished; opened again and the same entered again: it goes with the first one's key.</summary>
		[TestMethod]
		public void AnswerLost_ClosedAndOpenedAgain_TheSameByTotal_IsThereOnce() {
			_claimServer.CountToLose=2;
			_claimServer.IsLate=true;
			Work(x => Press(x,"By Total"));
			Assert.AreEqual(300d,PaidInAll());
			_claimServer.Finish();
			string shown="";
			string messages=string.Join(" | ",Work(x => {
				shown=GetPaidShown(x);
				Press(x,"By Total");
			}));
			Assert.IsTrue(shown.Split(' ').Contains("500"),"The window that is opened again shows it: "+shown);
			Assert.AreEqual(1,_claimServer.CallsOf("receiveClaimPayment").Select(x => x.IdempotencyKey).Distinct().Count(),messages);
			Assert.AreEqual(800d,PaidInAll(),messages);
		}

		///<summary>The payment by total whose answer was lost arrived and was deleted by somebody, and is entered again in a new window: it is not taken for saved.</summary>
		[TestMethod]
		public void AnswerLost_DeletedSince_TheSameByTotal_IsSavedAnew() {
			_claimServer.CountToLose=2;
			Work(x => Press(x,"By Total"));
			Assert.AreEqual(800d,PaidInAll());
			DataCore.NonQ("DELETE FROM claimproc WHERE ProcNum=0 AND ClaimNum="+POut.Long(_claimNum));
			string messages=string.Join(" | ",Work(x => Press(x,"By Total")));
			StringAssert.Contains(messages,"it has been deleted since then. Nothing was saved now.");
			Assert.AreEqual(300d,PaidInAll(),messages);
			messages=string.Join(" | ",Work(x => Press(x,"By Total")));
			Assert.AreEqual(800d,PaidInAll(),messages);
		}

		///<summary>It arrives after the window was read, and staff enter it once more in the same window: the claim is not as it was shown. The question has what was typed, over the claim as it is now; Yes enters it
		///as another payment.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ByTotal_APaymentByTotalThatTheWindowDoesNotShow_IsSaid_AndNotDoubled(bool isAnother) {
			string shown="";
			string messages=string.Join(" | ",Work(x => {
				OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(new ClaimProc { ClaimNum=_claimNum,PatNum=_patient.PatNum,PlanNum=Claims.GetClaim(_claimNum).PlanNum,InsSubNum=Claims.GetClaim(_claimNum).InsSubNum,
					Status=ClaimProcStatus.Received,InsPayAmt=500,DateCP=DateTime.Today,ProcDate=DateTime.Today });
				Press(x,"By Total");
				shown=GetPaidShown(x);
			},isAnother:isAnother));
			StringAssert.Contains(messages,"this one may be there already");
			StringAssert.Contains(messages,"You entered: Ins Pay 500.00");
			Assert.AreEqual(isAnother ? 1 : 0,_claimServer.CallsOf("receiveClaimPayment").Count,messages);
			Assert.AreEqual(isAnother ? 1300d : 800d,PaidInAll(),messages);
			Assert.IsTrue(shown.Split(' ').Contains("500"),shown);
		}

		///<summary>The same supplemental payment is there already, from somebody else or from this program before it was started again: nothing in the request tells it from a second one, so staff are asked, with what is
		///stored and what was typed.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Supplemental_TheSameIsThereAlready_IsAsked(bool isAnother) {
			string messages=string.Join(" | ",Work(x => {
				ClaimServer.SupplementElsewhere(_claimProcNumFilling,500);
				Press(x,"Supplemental");
			},isAnother:isAnother));
			StringAssert.Contains(messages,"this one may be there already");
			StringAssert.Contains(messages,DateTime.Today.ToShortDateString()+", Supplemental: Ins Pay 500.00");
			StringAssert.Contains(messages,": Ins Pay 500.00, Deduct 0.00");
			Assert.AreEqual(isAnother ? 1 : 0,_claimServer.CallsOf("receiveClaimPayment").Count,messages);
			Assert.AreEqual(isAnother ? 1300d : 800d,PaidInAll(),messages);
		}

		///<summary>By Procedure on a row that somebody else has paid meanwhile: nothing is sent, and what was typed is in the message.</summary>
		[TestMethod]
		public void ByProcedure_TheRowIsPaidMeanwhile_IsSaid() {
			string shown="";
			string messages=string.Join(" | ",Work(x => {
				ClaimServer.PayElsewhere(_claimProcNumCrown,450);
				Press(x,"By Procedure");
				shown=GetPaidShown(x);
			}));
			StringAssert.Contains(messages,"Ins Pay 450.00");
			StringAssert.Contains(messages,": Ins Pay 500.00, Deduct 0.00");
			Assert.IsFalse(messages.Contains("Enter it as another payment?",StringComparison.Ordinal),messages);
			Assert.AreEqual(0,_claimServer.CallsOf("receiveClaimPayment").Count,messages);
			Assert.AreEqual("300 450",shown);
		}

		///<summary>What somebody else changed on another procedure of the claim is no reason to stop By Procedure.</summary>
		[TestMethod]
		public void ByProcedure_AnotherRowIsChangedMeanwhile_Goes() {
			string messages=string.Join(" | ",Work(x => {
				ClaimServer.PayElsewhere(_claimProcNumFilling,310);
				Press(x,"By Procedure");
			}));
			Assert.AreEqual(1,_claimServer.CallsOf("receiveClaimPayment").Count,messages);
			Assert.AreEqual(810d,PaidInAll(),messages);
		}

		///<summary>An ortho auto procedure whose payments belong to the banding's claim is set to 0.00, but not when it was paid while the question was open.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void OrthoAutoProcedure_PaidMeanwhile_IsNotSetToZero(bool isPaidMeanwhile) {
			Claim claim=Claims.GetClaim(_claimNum);
			long codeNum=PIn.Long(DataCore.GetScalar("SELECT CodeNum FROM procedurelog INNER JOIN claimproc USING(ProcNum) WHERE ClaimProcNum="+POut.Long(_claimProcNumCrown)));
			DataCore.NonQ("UPDATE insplan SET OrthoAutoProcCodeNumOverride="+POut.Long(codeNum)+" WHERE PlanNum="+POut.Long(claim.PlanNum));
			DataCore.NonQ("UPDATE carrier SET OrthoInsPayConsolidate="+POut.Int((int)EnumOrthoInsPayConsolidate.ForceConsolidateOn)+" WHERE CarrierNum=(SELECT CarrierNum FROM insplan WHERE PlanNum="+POut.Long(claim.PlanNum)+")");
			Cache.Refresh(InvalidType.Carriers);
			List<string> listMessages=Rig.Run(() => {
				FormClaimEdit formClaimEdit=Open();
				Rig.WithOpen(formClaimEdit,() => {
					Rig.Get<GridOD>(formClaimEdit,"gridProc").SetSelected(1,true);
					Rig.Call(formClaimEdit,"butPayProc_Click");
				});
			},text => {
				if(text.Contains("You have selected an ortho auto procedure",StringComparison.Ordinal)) {
					if(isPaidMeanwhile) {
						ClaimServer.PayElsewhere(_claimProcNumCrown,500);
					}
					return DialogResult.Yes;
				}
				return null;
			});
			string messages=string.Join(" | ",listMessages);
			StringAssert.Contains(messages,"You have selected an ortho auto procedure");
			Assert.AreEqual(isPaidMeanwhile,messages.Contains("so nothing was set to 0.00",StringComparison.Ordinal),messages);
			Assert.AreEqual(isPaidMeanwhile ? 0 : 1,_claimServer.CallsOf("updateClaimProc").Count,messages);
			Assert.AreEqual(isPaidMeanwhile ? 500d : 0d,PaidOf(_claimProcNumCrown),messages);
		}

		///<summary>Batch and This Claim Only: the button can't send the same again, as the claim's rows are on the check by then. So the question does, and opens the check; after No staff read where to look.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void ThisClaimOnly_AnswerLost_TheCheckIsFound(bool isTryAgain) {
			DefT.CreateDefinition(DefCat.InsurancePaymentType,"Check "+_patient.PatNum);
			Cache.Refresh(InvalidType.Defs);
			_claimServer.CountToLose=2;
			_claimServer.OperationToLose="createClaimPaymentBatch";//the claim is saved before it
			long claimPaymentNumOpened=0;
			int countChecksListed=0;
			string amountOpened="";
			bool canBeSaved=false;
			List<string> listMessages=Rig.Run(() => {
				FormClaimEdit formClaimEdit=Open();
				Rig.WithOpen(formClaimEdit,() => {
					Rig.Call(formClaimEdit,"butThisClaimOnly_Click");
					countChecksListed=Rig.Get<GridOD>(formClaimEdit,"gridPay").ListGridRows.Count;
				});
			},text => text.Contains(ASKED,StringComparison.Ordinal) ? isTryAgain ? DialogResult.Yes : DialogResult.No : text.Contains("Some of the items",StringComparison.Ordinal) ? DialogResult.OK : (DialogResult?)null,form => {
				if(form is FormClaimPayEdit formClaimPayEdit) {
					claimPaymentNumOpened=formClaimPayEdit.ClaimPaymentCur.ClaimPaymentNum;
					amountOpened=Rig.Get<Control>(form,"textAmount").Text;
					canBeSaved=Rig.Get<Control>(form,"butSave").Enabled && Rig.Get<Control>(form,"textCheckNum").Enabled && Rig.Get<Control>(form,"comboPayType").Enabled;
				}
				return false;
			});
			string messages=string.Join(" | ",listMessages);
			Assert.AreEqual(1,_claimServer.CallsOf("createClaimPaymentBatch").Select(x => x.IdempotencyKey).Distinct().Count(),messages);
			Assert.AreEqual(isTryAgain,claimPaymentNumOpened>0,messages);
			Assert.IsTrue(_claimServer.CallsOf("createClaimPaymentBatch").All(x => x.BodyJson!["ClaimProcs"]?.AsArray().Count==2),"With the claim's rows, as the program sends it.");
			if(isTryAgain) {
				Assert.AreEqual("300.00",amountOpened,"The check's window opens as after an ordinary answer.");
				Assert.IsTrue(canBeSaved);
			}
			Assert.AreEqual(!isTryAgain,messages.Contains("may be there already, marked as partial",StringComparison.Ordinal),messages);
			if(!isTryAgain) {
				Assert.AreEqual(1,countChecksListed,"It is in the claim's list of payments: "+messages);
			}
		}
		#endregion A payment without an answer

		#region The other two windows
		///<summary>The payment window of an ERA stays open after No, with what was typed; Save again, and a window that is opened again, send the first one again.</summary>
		[TestMethod]
		[DataRow("Yes")]
		[DataRow("No, and Save again")]
		[DataRow("No, closed and opened again")]
		public void EraPayment_AnswerLost_IsThereOnce(string what) {
			Claim claim=Claims.GetClaim(_claimNum);
			List<Procedure> listProcedures=Procedures.Refresh(_patient.PatNum).FindAll(x => x.ProcFee==1000);
			string text=Era835Builder.Build(claim.ClaimIdentifier,_patient.LName,_patient.FName,listProcedures[0].ProcDate,
				listProcedures.Select(x => new Era835Line(ProcedureCodes.GetProcCode(x.CodeNum).ProcCode,1000,500,x.ProcNum,("CO","45",500m))).ToList());
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Now);
			X835 x835=EtransT.Construct835(etrans,text,new List<ODTuple<Patient,long>> { new ODTuple<Patient,long>(_patient,_claimNum) },out List<Etrans835Attach> _);
			Family family=Patients.GetFamily(_patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			bool isTryAgain=what=="Yes";
			List<ClaimProc> listClaimProcsOpened=ClaimProcs.RefreshForClaim(_claimNum).FindAll(x => x.ClaimProcNum==_claimProcNumCrown);
			listClaimProcsOpened.ForEach(x => {
				x.Status=ClaimProcStatus.Received;
				x.InsPayAmt=500;
			});
			void WorkWindow(int countSaves) {
				using FormEtrans835ClaimPay formEtrans835ClaimPay=new FormEtrans835ClaimPay(x835,x835.ListClaimsPaid[0],claim,_patient,family,InsPlans.RefreshForSubList(listInsSubs),
					PatPlans.Refresh(_patient.PatNum),listInsSubs,isSupplementalPay:false) { ListClaimProcs=listClaimProcsOpened.Select(x => x.Copy()).ToList(),
					EraClaimPayRouted=new EraClaimPayRouted { EtransNum=etrans.EtransNum,ClpSegmentIndex=x835.ListClaimsPaid[0].ClpSegmentIndex,ClaimNum=_claimNum } };
				Assert.AreNotEqual(IntPtr.Zero,formEtrans835ClaimPay.Handle);
				Rig.Call(formEtrans835ClaimPay,"FormEtrans835ClaimPay_Load");
				GridOD gridOD=Rig.Get<GridOD>(formEtrans835ClaimPay,"gridPayments");
				int col=Rig.Get<int>(formEtrans835ClaimPay,"_idxInsPayEst");
				gridOD.ListGridRows[0].Cells[col].Text="480.00";
				for(int i=0;i<countSaves;i++) {
					Rig.Call(formEtrans835ClaimPay,"butSave_Click");
					Assert.AreEqual(_claimServer.CallsOf("receiveEraClaim").Count>2,formEtrans835ClaimPay.DialogResult==DialogResult.OK,"Open until the answer came.");
					Assert.AreEqual("480.00",gridOD.ListGridRows[0].Cells[col].Text,"What was typed is there.");
				}
			}
			_claimServer.CountToLose=2;
			List<string> listMessages=Rig.Run(() => {
				WorkWindow(what=="No, and Save again" ? 2 : 1);
				if(what=="No, closed and opened again") {
					WorkWindow(1);
				}
			},x => x.Contains(ASKED,StringComparison.Ordinal) ? isTryAgain ? DialogResult.Yes : DialogResult.No : (DialogResult?)null);
			string messages=string.Join(" | ",listMessages);
			List<FakeClaimsApi.Call> listCalls=_claimServer.CallsOf("receiveEraClaim");
			Assert.AreEqual(3,listCalls.Count,messages);
			Assert.AreEqual(1,listCalls.Select(x => x.IdempotencyKey+x.Body).Distinct().Count(),messages);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains(ASKED,StringComparison.Ordinal)),messages);
			Assert.AreEqual(480d,PaidOf(_claimProcNumCrown),messages);
		}

		///<summary>The payment window of an ERA begins in Allowed or InsPay, and what was typed stays when Include Writeoffs is changed; a value that is none is said, and the box stays as it was.</summary>
		[TestMethod]
		public void EraPayment_BeginsInTheRightColumn_AndKeepsWhatWasTyped() {
			Claim claim=Claims.GetClaim(_claimNum);
			List<Procedure> listProcedures=Procedures.Refresh(_patient.PatNum).FindAll(x => x.ProcFee==1000);
			string text=Era835Builder.Build(claim.ClaimIdentifier,_patient.LName,_patient.FName,listProcedures[0].ProcDate,
				listProcedures.Select(x => new Era835Line(ProcedureCodes.GetProcCode(x.CodeNum).ProcCode,1000,500,x.ProcNum,("CO","45",500m))).ToList());
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Now);
			X835 x835=EtransT.Construct835(etrans,text,new List<ODTuple<Patient,long>> { new ODTuple<Patient,long>(_patient,_claimNum) },out List<Etrans835Attach> _);
			Family family=Patients.GetFamily(_patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<string> listMessages=Rig.Run(() => {
				foreach(long allowedFeeSched in new long[] { 0,1 }) {
					listInsPlans.ForEach(x => x.AllowedFeeSched=allowedFeeSched);
					using FormEtrans835ClaimPay formEtrans835ClaimPay=new FormEtrans835ClaimPay(x835,x835.ListClaimsPaid[0],claim,_patient,family,listInsPlans,PatPlans.Refresh(_patient.PatNum),listInsSubs,
						isSupplementalPay:false) { ListClaimProcs=ClaimProcs.RefreshForClaim(_claimNum).FindAll(x => x.ClaimProcNum==_claimProcNumCrown) };
					Assert.AreNotEqual(IntPtr.Zero,formEtrans835ClaimPay.Handle);
					Rig.Call(formEtrans835ClaimPay,"FormEtrans835ClaimPay_Load");
					GridOD gridOD=Rig.Get<GridOD>(formEtrans835ClaimPay,"gridPayments");
					Rig.Call(formEtrans835ClaimPay,"FormEtrans835ClaimPay_Shown");
					int col=Rig.Get<int>(formEtrans835ClaimPay,"_idxInsPayEst");
					Assert.AreEqual(allowedFeeSched==0 ? col : Rig.Get<int>(formEtrans835ClaimPay,"_idxAllowed"),gridOD.SelectedCell.X,"Where the typing begins.");
					OpenPmsDental.UI.CheckBox checkBox=Rig.Get<OpenPmsDental.UI.CheckBox>(formEtrans835ClaimPay,"checkIncludeWOPercCoPay");
					gridOD.ListGridRows[0].Cells[col].Text="480.00";
					bool isChecked=checkBox.Checked;
					checkBox.Checked=!isChecked;
					Assert.AreEqual("480.00",gridOD.ListGridRows[0].Cells[col].Text);
					gridOD.ListGridRows[0].Cells[col].Text="48O";
					checkBox.Checked=isChecked;
					Assert.AreEqual("48O",gridOD.ListGridRows[0].Cells[col].Text);
					Assert.AreEqual(!isChecked,checkBox.Checked,"It goes with what the grid shows.");
				}
			});
			Assert.AreEqual(2,listMessages.Count(x => x.Contains("Ins Pay not valid",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		private static int CountChecks(string checkNum) => PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment WHERE CheckNum='"+POut.String(checkNum)+"'"));

		///<summary>Edit Insurance Payment has its button still: pressed again, or closed after its question and entered again, the check is there once. Another amount in the open window is said to be another.</summary>
		[TestMethod]
		[DataRow("Pressed again")]
		[DataRow("Closed and entered again")]
		[DataRow("Another amount")]
		public void InsurancePayment_AnswerLost_IsThereOnce(string what) {
			string checkNum="C"+_patient.PatNum;
			DefT.CreateDefinition(DefCat.InsurancePaymentType,"Check "+checkNum);
			Cache.Refresh(InvalidType.Defs);
			List<DialogResult> listResults=new List<DialogResult>();
			void WorkWindow(params string[] arrayAmounts) {
				FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(new ClaimPayment { CheckDate=DateTime.Today,CarrierName="Example Carrier",CheckNum="",BankBranch="",Note="" }) { IsNew=true };
				Rig.WithOpen(formClaimPayEdit,() => {
					Rig.Get<Control>(formClaimPayEdit,"textCheckNum").Text=checkNum;
					foreach(string amount in arrayAmounts) {
						Rig.Get<Control>(formClaimPayEdit,"textAmount").Text=amount;
						Rig.Call(formClaimPayEdit,"butSave_Click");
						listResults.Add(formClaimPayEdit.DialogResult);
						Assert.AreEqual(amount,Rig.Get<Control>(formClaimPayEdit,"textAmount").Text,"What was typed is there.");
					}
					if(formClaimPayEdit.DialogResult!=DialogResult.OK) {
						Assert.IsTrue(formClaimPayEdit.IsMaybeSaved,"The list behind it is read again.");
						formClaimPayEdit.DialogResult=DialogResult.Cancel;//as its X does when it is shown as a dialog
						formClaimPayEdit.Close();
					}
				});
			}
			_claimServer.CountToLose=2;
			List<string> listMessages=Rig.Run(() => {
				if(what=="Pressed again") {
					WorkWindow("800.00","800.00");
				}
				else if(what=="Another amount") {
					WorkWindow("800.00","750.00");
				}
				else {
					WorkWindow("800.00");
					WorkWindow("800.00");
				}
			},x => x.Contains("Close the window all the same?",StringComparison.Ordinal) ? DialogResult.Yes : (DialogResult?)null);
			string messages=string.Join(" | ",listMessages);
			StringAssert.Contains(messages,"Press the same button once more: nothing is saved twice.");
			Assert.AreEqual(1,_claimServer.CallsOf("createClaimPayment").Select(x => x.IdempotencyKey).Distinct().Count(),messages);
			Assert.AreEqual(1,CountChecks(checkNum),messages);
			Assert.AreEqual(what!="Another amount",listResults.Last()==DialogResult.OK,messages);
			Assert.AreEqual(what=="Another amount",messages.Contains("This was saved before",StringComparison.Ordinal),messages);
			Assert.AreEqual(what!="Pressed again",messages.Contains("Close the window all the same?",StringComparison.Ordinal),messages);
		}

		///<summary>The check whose answer was lost was found in the list and deleted, in this program or on another computer, and is entered again: the window does not close as if it were there.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void InsurancePayment_DeletedAfterTheLostAnswer_IsSavedAnew(bool isDeletedHere) {
			string checkNum="D"+_patient.PatNum;
			DefT.CreateDefinition(DefCat.InsurancePaymentType,"Check "+checkNum);
			Cache.Refresh(InvalidType.Defs);
			long GetNum() => PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX(ClaimPaymentNum),0) FROM claimpayment WHERE CheckNum='"+POut.String(checkNum)+"'"));
			List<DialogResult> listResults=new List<DialogResult>();
			long claimPaymentNumOfWindow=0;
			void WorkWindow(int countPresses) {
				FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(new ClaimPayment { CheckDate=DateTime.Today,CarrierName="Example Carrier",CheckNum="",BankBranch="",Note="" }) { IsNew=true };
				Rig.WithOpen(formClaimPayEdit,() => {
					Rig.Get<Control>(formClaimPayEdit,"textCheckNum").Text=checkNum;
					Rig.Get<Control>(formClaimPayEdit,"textAmount").Text="77.00";
					for(int i=0;i<countPresses;i++) {
						Rig.Call(formClaimPayEdit,"butSave_Click");
						listResults.Add(formClaimPayEdit.DialogResult);
					}
					if(formClaimPayEdit.DialogResult!=DialogResult.OK) {
						formClaimPayEdit.DialogResult=DialogResult.Cancel;//as its X does when it is shown as a dialog
						formClaimPayEdit.Close();
						return;
					}
					claimPaymentNumOfWindow=formClaimPayEdit.ClaimPaymentCur.ClaimPaymentNum;
				});
			}
			_claimServer.CountToLose=2;
			List<string> listMessages=Rig.Run(() => {
				WorkWindow(1);
				long claimPaymentNum=GetNum();
				Assert.IsTrue(claimPaymentNum>0);
				if(isDeletedHere) {
					ClaimPaymentsRouted.Delete(ClaimPayments.GetOne(claimPaymentNum));
				}
				else {
					DataCore.NonQ("DELETE FROM claimpayment WHERE ClaimPaymentNum="+POut.Long(claimPaymentNum));
				}
				Assert.AreEqual(0,CountChecks(checkNum));
				WorkWindow(2);
			},x => x.Contains("Close the window all the same?",StringComparison.Ordinal) ? DialogResult.Yes : (DialogResult?)null);
			string messages=string.Join(" | ",listMessages);
			StringAssert.Contains(messages,"it has been deleted since then. Nothing was saved now.");
			Assert.AreNotEqual(DialogResult.OK,listResults[1],"Not as if it were there: "+messages);
			Assert.AreEqual(DialogResult.OK,listResults[2],messages);
			Assert.AreEqual(1,CountChecks(checkNum),messages);
			Assert.AreEqual(GetNum(),claimPaymentNumOfWindow,"The window goes on with the check that is there.");
		}

		///<summary>A card was run in Edit Insurance Payment: its answer is only in the note, which was gone at Cancel without a word. An empty answer, as when nothing was sent, asks nothing.</summary>
		[TestMethod]
		public void InsurancePayment_ACardWasRun_CancelAsks() {
			const string ANSWER="Transaction type: Sale, approved, synthetic";
			List<string> Cancel(string answer,DialogResult dialogResult,out bool isOpen) {
				bool isOpenAfter=false;
				List<string> listMessages=Rig.Run(() => {
					FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(new ClaimPayment { CheckDate=DateTime.Today,CarrierName="Example Carrier",CheckNum="",BankBranch="",Note="",
						ProcessorNote="Of an earlier save\n" }) { IsNew=true };
					Rig.WithOpen(formClaimPayEdit,() => {
						formClaimPayEdit.ClaimPaymentCur.ProcessorNote+=answer+"\n";//as the card buttons do
						FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
						formClaimPayEdit.DialogResult=DialogResult.Cancel;
						Rig.Call(formClaimPayEdit,"FormClaimPayEdit_FormClosing",null,formClosingEventArgs);
						isOpenAfter=formClosingEventArgs.Cancel;
						formClaimPayEdit.DialogResult=DialogResult.OK;//for the rig's own close
					});
				},x => x.Contains("A card was run",StringComparison.Ordinal) ? dialogResult : (DialogResult?)null);
				isOpen=isOpenAfter;
				return listMessages;
			}
			Assert.AreEqual(1,Cancel(ANSWER,DialogResult.No,out bool isOpen).Count(x => x.Contains("A card was run",StringComparison.Ordinal)));
			Assert.IsTrue(isOpen,"No: the window stays, with the note.");
			Assert.AreEqual(1,Cancel(ANSWER,DialogResult.Yes,out isOpen).Count(x => x.Contains("A card was run",StringComparison.Ordinal)));
			Assert.IsFalse(isOpen);
			Assert.AreEqual(0,Cancel("",DialogResult.No,out isOpen).Count(x => x.Contains("A card was run",StringComparison.Ordinal)));
			Assert.IsFalse(isOpen);
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			PatientNoteL.IsLogOffForced=true;
			try {
				Assert.AreEqual(0,Cancel(ANSWER,DialogResult.No,out isOpen).Count,"The program logs off by itself: nobody is there to be asked.");
				Assert.IsFalse(isOpen);
				Assert.AreEqual(0,listTold.Count);
				PatientNoteL.TellWaiting();
				StringAssert.Contains(listTold.Single(),ANSWER);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
		}

		///<summary>A new insurance payment is saved after its card. When that save is refused, or the server doesn't answer, staff read that the card was charged, the window keeps the answer, and the next Save stores the
		///payment once without another charge. Closing asks.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void InsurancePayment_TheCardIsCharged_AndTheSaveFails(bool isRefused) {
			const string ANSWER="Transaction type: Sale, approved, synthetic";
			const string AGAIN="The card was charged 100.00 (approval SYN123) already, and the payment isn't saved yet. Charge the card again?";
			string checkNum="N"+_patient.PatNum;
			DefT.CreateDefinition(DefCat.InsurancePaymentType,"Check "+checkNum);
			Cache.Refresh(InvalidType.Defs);
			int countCharges=0;
			string buttonFirst="";
			List<DialogResult> listResults=new List<DialogResult>();
			void WorkWindow(bool isSavedAgain) {
				FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(new ClaimPayment { CheckDate=DateTime.Today,CarrierName="Example Carrier",CheckNum="",BankBranch="",Note="" }) { IsNew=true };
				Rig.WithOpen(formClaimPayEdit,() => {
					Rig.Get<Control>(formClaimPayEdit,"textCheckNum").Text=checkNum;
					Rig.Get<Control>(formClaimPayEdit,"textAmount").Text="100.00";
					void PressCard() => Rig.Call(formClaimPayEdit,"RunInsurersCard",(Func<FormPayment,string?>)(x => {//the card company
						countCharges++;
						typeof(FormPayment).GetProperty(nameof(FormPayment.ApprovalOfInsurer))!.SetValue(x,new CardApproval(CreditCardSource.PaySimple,CardApproval.KindSale,100,"SYN123",0,0,false,null,true,true));
						return ANSWER;
					}));
					PressCard();
					_claimServer.FuncRefusePayment=x => isRefused ? ("locked","The date is locked.") : ((string,string)?)null;
					_claimServer.CountToLose=isRefused ? 0 : 2;
					Rig.Call(formClaimPayEdit,"butSave_Click");
					listResults.Add(formClaimPayEdit.DialogResult);
					StringAssert.Contains(Rig.Get<Control>(formClaimPayEdit,"textNote").Text,ANSWER);
					if(isSavedAgain) {
						PressCard();//asked first, and No
						_claimServer.FuncRefusePayment=null;
						Rig.Call(formClaimPayEdit,"butSave_Click");
						listResults.Add(formClaimPayEdit.DialogResult);
						return;
					}
					FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
					formClaimPayEdit.DialogResult=DialogResult.Cancel;
					Rig.Call(formClaimPayEdit,"FormClaimPayEdit_FormClosing",null,formClosingEventArgs);
					Assert.IsTrue(formClosingEventArgs.Cancel,"No: the window stays.");
					Assert.AreEqual("&No",buttonFirst,"Enter closes nothing.");
					formClaimPayEdit.DialogResult=DialogResult.OK;//for the rig's own close
				});
			}
			DialogResult? No(string x) {
				if(!x.Contains("all the same?",StringComparison.Ordinal) && !x.Contains(AGAIN,StringComparison.Ordinal)) {
					return null;
				}
				buttonFirst=(Application.OpenForms.Cast<Form>().Last(y => y.GetType().Name=="FormUiMessageBox").AcceptButton as Control)?.Text??"";
				return DialogResult.No;
			}
			List<string> listMessages=Rig.Run(() => WorkWindow(isSavedAgain:true),No);
			string messages=string.Join(" | ",listMessages);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("The card was charged "+100m.ToString("n")+" (approval SYN123), but the payment isn't saved yet. Press Save again.",StringComparison.Ordinal)),messages);
			Assert.AreEqual((1,1,"&No"),(listMessages.Count(x => x.Contains(AGAIN,StringComparison.Ordinal)),countCharges,buttonFirst),"Pressed again, and Enter runs no card. "+messages);
			CollectionAssert.AreEqual(new[] { DialogResult.None,DialogResult.OK },listResults,messages);
			Assert.AreEqual(1,CountChecks(checkNum),messages);
			StringAssert.Contains(DataCore.GetScalar("SELECT Note FROM claimpayment WHERE CheckNum='"+POut.String(checkNum)+"'"),ANSWER);
			checkNum="M"+_patient.PatNum;
			listMessages=Rig.Run(() => WorkWindow(isSavedAgain:false),No);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("all the same?",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>A stored insurance payment whose change the server refuses, as of its amount on a deposit or its clinic with claims attached: the card was charged first, each time anew, and the save refused
		///afterwards. The card company is a stand-in that counts.</summary>
		[TestMethod]
		[DataRow("deposit_amount","Not allowed to change the amount on checks attached to deposits.")]
		[DataRow("claims_attached","Not allowed to change clinic when claims are attached.")]
		public void InsurancePayment_ACardIsRunOnlyOnAStoredPayment(string code,string text) {
			const string ANSWER="Transaction type: Sale, approved, synthetic";
			DefT.CreateDefinition(DefCat.InsurancePaymentType,"Check I"+_patient.PatNum);
			Cache.Refresh(InvalidType.Defs);
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=100,CarrierName="Example Carrier",CheckNum="I"+_patient.PatNum,BankBranch="",Note="",PayType=Defs.GetDefsForCategory(DefCat.InsurancePaymentType,true).Last().DefNum };
			OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.Insert(claimPayment);
			ClaimPayment GetStored() => OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.SelectOne(claimPayment.ClaimPaymentNum);
			int countCharges=0;
			double amountStoredAtCharge=0;
			string? RunCard(FormPayment formPayment,bool isApproved) {
				countCharges++;
				amountStoredAtCharge=GetStored().CheckAmt;
				return isApproved ? ANSWER : null;
			}
			DialogResult dialogResult=DialogResult.None;
			bool isStoredForCard=false;
			void WorkWindow(bool isApproved,int countPresses=1) {
				FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(GetStored());
				Rig.WithOpen(formClaimPayEdit,() => {
					Rig.Get<Control>(formClaimPayEdit,"textAmount").Text="90.00";
					for(int i=0;i<countPresses;i++) {
						Rig.Call(formClaimPayEdit,"RunInsurersCard",(Func<FormPayment,string?>)(x => RunCard(x,isApproved)));
					}
					formClaimPayEdit.DialogResult=DialogResult.Cancel;//as its X does when it is shown as a dialog
					formClaimPayEdit.Close();
					dialogResult=formClaimPayEdit.DialogResult;
					isStoredForCard=formClaimPayEdit.IsStoredForCard;
				});
			}
			DialogResult? GoOn(string x) => x.Contains("does not match Total Payments attached",StringComparison.Ordinal) ? DialogResult.OK : (DialogResult?)null;
			//Refused: no card, however often it is pressed, and the payment is as it was.
			_claimServer.FuncRefusePayment=x => x["CheckAmt"]==null ? ((string,string)?)null : (code,text);
			List<string> listMessages=Rig.Run(() => WorkWindow(isApproved:true,countPresses:2),GoOn);
			string messages=string.Join(" | ",listMessages);
			Assert.AreEqual((0,100d,""),(countCharges,GetStored().CheckAmt,GetStored().Note),messages);
			Assert.AreEqual(2,listMessages.Count(x => x.Contains(text,StringComparison.Ordinal)),messages);
			Assert.AreEqual((DialogResult.Cancel,false),(dialogResult,isStoredForCard));
			//Taken, and the card declined: the payment is stored as it was typed, and nothing of a card.
			_claimServer.FuncRefusePayment=null;
			messages=string.Join(" | ",Rig.Run(() => WorkWindow(isApproved:false),GoOn));
			Assert.AreEqual((1,90d,90d,""),(countCharges,amountStoredAtCharge,GetStored().CheckAmt,GetStored().Note),messages);
			Assert.AreEqual((DialogResult.Cancel,true),(dialogResult,isStoredForCard),"The window behind shows it anew.");
			//Approved: only the answer is written after the charge, and closing neither asks nor takes the payment for one that was never entered.
			int countCalls=_claimServer.CallsOf("updateClaimPayment").Count;
			messages=string.Join(" | ",Rig.Run(() => WorkWindow(isApproved:true),GoOn));
			Assert.AreEqual((2,90d),(countCharges,GetStored().CheckAmt),messages);
			StringAssert.Contains(GetStored().Note,ANSWER);
			Assert.AreEqual(countCalls+2,_claimServer.CallsOf("updateClaimPayment").Count,"Before the card, and the answer.");
			CollectionAssert.AreEqual(new[] { "Note" },_claimServer.CallsOf("updateClaimPayment").Last().BodyJson!.AsObject().Select(x => x.Key).ToList());
			Assert.IsFalse(messages.Contains("A card was run",StringComparison.Ordinal),messages);
			Assert.AreEqual(DialogResult.OK,dialogResult,messages);
			//The answer cannot be stored: it stays in the window, and closing asks.
			_claimServer.FuncRefusePayment=x => x["CheckAmt"]==null ? ("record_busy","Another user is saving it.") : ((string,string)?)null;
			messages=string.Join(" | ",Rig.Run(() => WorkWindow(isApproved:true),x => x.Contains("A card was run",StringComparison.Ordinal) ? DialogResult.Yes : GoOn(x)));
			StringAssert.Contains(messages,"The card company's answer is in the note. It isn't saved yet. Press Save again.");
			StringAssert.Contains(messages,"A card was run in this window.");
		}

		///<summary>The check whose answer was lost is there, and somebody has corrected it since: the same again makes no second one, however often it is pressed, and staff read what it says now.</summary>
		[TestMethod]
		public void InsurancePayment_CorrectedAfterTheLostAnswer_IsNotSavedAgain() {
			string checkNum="E"+_patient.PatNum;
			DefT.CreateDefinition(DefCat.InsurancePaymentType,"Check "+checkNum);
			Cache.Refresh(InvalidType.Defs);
			List<DialogResult> listResults=new List<DialogResult>();
			void WorkWindow(int countPresses) {
				FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(new ClaimPayment { CheckDate=DateTime.Today,CarrierName="Example Carrier",CheckNum="",BankBranch="",Note="" }) { IsNew=true };
				Rig.WithOpen(formClaimPayEdit,() => {
					Rig.Get<Control>(formClaimPayEdit,"textCheckNum").Text=checkNum;
					Rig.Get<Control>(formClaimPayEdit,"textAmount").Text="77.00";
					for(int i=0;i<countPresses;i++) {
						Rig.Call(formClaimPayEdit,"butSave_Click");
						listResults.Add(formClaimPayEdit.DialogResult);
					}
					formClaimPayEdit.DialogResult=DialogResult.Cancel;//as its X does when it is shown as a dialog
					formClaimPayEdit.Close();
				});
			}
			_claimServer.CountToLose=2;
			List<string> listMessages=Rig.Run(() => {
				WorkWindow(1);
				DataCore.NonQ("UPDATE claimpayment SET CheckAmt=80 WHERE CheckNum='"+POut.String(checkNum)+"'");
				WorkWindow(2);
				WorkWindow(1);
			},x => x.Contains("Close the window all the same?",StringComparison.Ordinal) ? DialogResult.Yes : (DialogResult?)null);
			string messages=string.Join(" | ",listMessages);
			Assert.AreEqual(3,listMessages.Count(x => x.Contains("somebody has changed it since then. It is there. Nothing was saved now.",StringComparison.Ordinal) && x.Contains("Amount "+80m.ToString("n"),StringComparison.Ordinal)),messages);
			Assert.IsFalse(listResults.Contains(DialogResult.OK),messages);
			Assert.AreEqual(1,CountChecks(checkNum),messages);
			Assert.AreEqual(1,_claimServer.CallsOf("createClaimPayment").Select(x => x.IdempotencyKey).Distinct().Count(),messages);
		}
		#endregion The other two windows

		#region Save
		///<summary>The crown's payment arrives while the window shows it as waiting: from the window itself after its answer was lost, or from somebody else, also while the question is open. Mark All Received wrote
		///it back to 0.00.</summary>
		[TestMethod]
		[DataRow("The window's own, without an answer")]
		[DataRow("Somebody else's")]
		[DataRow("Somebody else's, while the question is open")]
		public void Save_APaymentArrivedMeanwhile_IsNotWrittenOver(string whose) {
			string shownAfterRefusal="";
			int countRefused=-1;
			string note="";
			string messages=string.Join(" | ",Work(x => {
				if(whose.StartsWith("The window's own",StringComparison.Ordinal)) {
					_claimServer.CountToLose=2;
					_claimServer.IsLate=true;
					Press(x,"By Procedure");//and No
					_claimServer.Finish();
				}
				else if(whose=="Somebody else's") {
					ClaimServer.PayElsewhere(_claimProcNumCrown,500);
				}
				ChooseReceived(x);
				Rig.Get<Control>(x,"textNote").Text="Typed before Save";
				Rig.Call(x,"butSave_Click");
				countRefused=_claimServer.CallsOf("saveClaimEdit").Count;
				shownAfterRefusal=GetPaidShown(x);
				note=Rig.Get<Control>(x,"textNote").Text;
				Assert.AreEqual(500d,PaidOf(_claimProcNumCrown));
				Rig.Call(x,"butSave_Click");
			},actionAtMarkAll:whose.EndsWith("open",StringComparison.Ordinal) ? (Action)(() => ClaimServer.PayElsewhere(_claimProcNumCrown,500)) : null));
			StringAssert.Contains(messages,"This claim was changed after this window read it, for example by a payment that arrived, so nothing was saved.");
			Assert.AreEqual(0,countRefused,messages);
			Assert.AreEqual("300 500",shownAfterRefusal,messages);
			Assert.AreEqual("Typed before Save",note);
			Assert.AreEqual(1,_claimServer.CallsOf("saveClaimEdit").Count,"Pressed again, it goes: "+messages);
			Assert.AreEqual("Typed before Save",(string?)_claimServer.CallsOf("saveClaimEdit")[0].BodyJson!["Claim"]!["ClaimNote"]);
			Assert.AreEqual(500d,PaidOf(_claimProcNumCrown),messages);
			Assert.AreEqual(300d,PaidOf(_claimProcNumFilling),messages);
		}

		///<summary>What the window wrote itself is not somebody else's: Save goes at once after each of its own payments, after its save before a preview, and after nothing.</summary>
		[TestMethod]
		[DataRow("")]
		[DataRow("By Total")]
		[DataRow("By Procedure")]
		[DataRow("Supplemental")]
		[DataRow("Its own save")]
		[DataRow("Mark All Received at the payment")]
		public void Save_AfterTheWindowsOwnWrites_Goes(string step) {
			int countBefore=-1;
			string messages=string.Join(" | ",Work(x => {
				if(step=="Its own save") {
					Rig.Call(x,"UpdateClaim");
				}
				else if(step=="Mark All Received at the payment") {
					Rig.Call(x,"MarkAllReceived",true);
				}
				else if(step!="") {
					Press(x,step);
				}
				countBefore=_claimServer.CallsOf("saveClaimEdit").Count;
				ChooseReceived(x);
				Rig.Call(x,"butSave_Click");
			}));
			Assert.IsFalse(messages.Contains("so nothing was",StringComparison.Ordinal),messages);
			Assert.AreEqual(countBefore+1,_claimServer.CallsOf("saveClaimEdit").Count,messages);
			Assert.AreEqual((int)ClaimProcStatus.Received,PIn.Int(DataCore.GetScalar("SELECT Status FROM claimproc WHERE ClaimProcNum="+POut.Long(_claimProcNumCrown))),messages);
			Assert.AreEqual(step.StartsWith("By",StringComparison.Ordinal) || step=="Supplemental" ? 800d : 300d,PaidInAll(),messages);
		}

		///<summary>Edit Claim Procedure opened on the row that waits, and its payment arrives: OK wrote the whole row back. Opened again it goes.</summary>
		[TestMethod]
		public void EditClaimProcedure_APaymentArrivedMeanwhile_IsNotWrittenOver() {
			int countOpened=0;
			string remarks="";
			List<string> listMessages=Rig.Run(() => {
				FormClaimEdit formClaimEdit=Open();
				Rig.WithOpen(formClaimEdit,() => {
					for(int i=0;i<2;i++) {
						Rig.Call(formClaimEdit,"gridProc_CellDoubleClick",null,new ODGridClickEventArgs(0,1,MouseButtons.Left));
					}
					Assert.AreEqual("300 500",GetPaidShown(formClaimEdit));
				});
			},text => text.Contains("If you are trying to enter payment information",StringComparison.Ordinal) ? DialogResult.OK : (DialogResult?)null,form => {
				if(!(form is FormClaimProc)) {
					return false;
				}
				if(countOpened++==0) {
					ClaimServer.PayElsewhere(_claimProcNumCrown,500);
				}
				Rig.Get<Control>(form,"textRemarks").Text="Typed";
				Rig.Call(form,"butSave_Click");
				remarks=Rig.Get<Control>(form,"textRemarks").Text;
				return form.DialogResult==DialogResult.OK;
			});
			string messages=string.Join(" | ",listMessages);
			StringAssert.Contains(messages,"This procedure of the claim was changed after this window read it, so nothing was saved.");
			StringAssert.Contains(messages,"Insurance Paid: now 500, in this window 0");
			Assert.AreEqual("Typed",remarks);
			Assert.AreEqual(2,countOpened,messages);
			Assert.AreEqual(1,_claimServer.CallsOf("saveClaimProc").Count,messages);
			Assert.AreEqual(500d,PaidOf(_claimProcNumCrown),messages);
		}

		///<summary>The question after a payment marks each row at once: a row that somebody else paid meanwhile keeps its payment.</summary>
		[TestMethod]
		public void MarkAllReceivedAtThePayment_APaymentArrivedMeanwhile_IsSaid() {
			string shown="";
			string messages=string.Join(" | ",Work(x => {
				ClaimServer.PayElsewhere(_claimProcNumCrown,500);
				Rig.Call(x,"MarkAllReceived",true);
				shown=GetPaidShown(x);
			}));
			StringAssert.Contains(messages,"so nothing was marked received");
			Assert.AreEqual(0,_claimServer.CallsOf("updateClaimProc").Count);
			Assert.AreEqual("300 500",shown);
			Assert.AreEqual(500d,PaidOf(_claimProcNumCrown));
		}
		#endregion Save
	}
}
