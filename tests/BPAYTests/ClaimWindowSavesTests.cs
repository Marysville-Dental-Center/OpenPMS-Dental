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
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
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
		private readonly Func<Api.ApiArea,bool>? _funcRoutedWas=Api.ApiRouting.FuncIsRoutedOverride;
		private readonly long _claimNum;
		///<summary>Each change of a row has a time of its own, however fast the test is.</summary>
		private static int _seconds;
		///<summary>So many answers more are lost.</summary>
		public int CountToLose;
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
			Api.ApiRouting.FuncIsRoutedOverride=x => x==Api.ApiArea.Claims;
			Claims.Answer("getClaim",call => FakeClaimsApi.Json(200,new Api.Claim { ClaimNum=_claimNum },GetVersion()));
			Claims.Answer("getClaimProc",call => FakeClaimsApi.Json(200,ReadRow(NumIn(call.Path)),"\"1\""));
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

		private string GetVersion() {
			return "\""+DataCore.GetScalar("SELECT CONCAT(ClaimStatus,(SELECT CONCAT('-',COUNT(*),'-',CAST(SUM(InsPayAmt)*100 AS SIGNED)) FROM claimproc WHERE ClaimNum=claim.ClaimNum)) FROM claim WHERE ClaimNum="+POut.Long(_claimNum))+"\"";
		}

		private FakeAnswer Do(FakeClaimsApi.Call call,Action action) {
			lock(_lock) {
				string content=call.Path+call.IfMatch+call.Body;
				if(_dictContent.TryGetValue(call.IdempotencyKey,out string? contentBefore)) {
					if(content!=contentBefore) {
						return FakeClaimsApi.Problem(422,"idempotency_mismatch","The key was used for another request",null);
					}
				}
				else {
					if(call.IfMatch!=GetVersion()) {
						return FakeClaimsApi.Problem(412,"precondition_failed","Changed",null);
					}
					_dictContent[call.IdempotencyKey]=content;
					if(IsLate) {
						_listLate.Add(action);
					}
					else {
						action();
					}
				}
				if(CountToLose>0) {
					CountToLose--;
					return new FakeAnswer { IsAbort=true };
				}
				return FakeClaimsApi.Json(200,new Api.Claim { ClaimNum=_claimNum },GetVersion());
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

		///<summary>Somebody else at another computer pays the row.</summary>
		public static void PayElsewhere(long claimProcNum,double amount) {
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt="+POut.Double(amount)+",SecDateTEdit="+NextTime()+" WHERE ClaimProcNum="+POut.Long(claimProcNum));
		}

		public void Dispose() {
			Api.ApiRouting.FuncIsRoutedOverride=_funcRoutedWas;
			Api.ApiClaims.FuncGetSessionOverride=null;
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
			_claimServer=new ClaimServer(_claimNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			_claimServer?.Dispose();
		}

		#region The window
		private FormClaimEdit Open() => new FormClaimEdit(Claims.GetClaim(_claimNum),_patient,Patients.GetFamily(_patient.PatNum));

		///<summary>Opens Edit Claim and works it. isTryAgain: the answer to "Try it once more now?".</summary>
		private List<string> Work(Action<FormClaimEdit> action,bool isTryAgain=false,double amount=500,Action? actionAtMarkAll=null) {
			return Rig.Run(() => {
				FormClaimEdit formClaimEdit=Open();
				Rig.WithOpen(formClaimEdit,() => action(formClaimEdit));
			},text => {
				if(text.Contains(ASKED,StringComparison.Ordinal)) {
					return isTryAgain ? DialogResult.Yes : DialogResult.No;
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

		///<summary>It arrives after the window was read, and staff enter it once more in the same window: the claim is not as it was shown.</summary>
		[TestMethod]
		public void ByTotal_APaymentByTotalThatTheWindowDoesNotShow_IsSaid_AndNotDoubled() {
			string shown="";
			string messages=string.Join(" | ",Work(x => {
				OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(new ClaimProc { ClaimNum=_claimNum,PatNum=_patient.PatNum,PlanNum=Claims.GetClaim(_claimNum).PlanNum,InsSubNum=Claims.GetClaim(_claimNum).InsSubNum,
					Status=ClaimProcStatus.Received,InsPayAmt=500,DateCP=DateTime.Today,ProcDate=DateTime.Today });
				Press(x,"By Total");
				shown=GetPaidShown(x);
			}));
			StringAssert.Contains(messages,"it may be there already");
			Assert.AreEqual(0,_claimServer.CallsOf("receiveClaimPayment").Count,messages);
			Assert.AreEqual(800d,PaidInAll(),messages);
			Assert.IsTrue(shown.Split(' ').Contains("500"),shown);
		}
		#endregion A payment without an answer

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
