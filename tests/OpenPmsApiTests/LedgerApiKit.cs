// MA-ROUTE-LEDGER (docs/specs/api-ledger.md): the ledger against the fake API: the session, rows stored under their paths, the operations served from the request, and what went out. No
// database exists in this suite: a direct write fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class LedgerApiKit:IDisposable {
		private readonly ApiTransport _transport;
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		///<summary>The thread's own: the first control a test makes puts Windows Forms' in its place, which the next test on the thread must not inherit.</summary>
		private readonly SynchronizationContext? _synchronizationContext=SynchronizationContext.Current;
		public FakeApiServer Server { get; }
		public FakeSetupListsApi Api { get; }=new FakeSetupListsApi();
		public List<string> ListLog { get; }=new List<string>();
		///<summary>The codes of the questions put to the user, in their order.</summary>
		public List<string> ListAsked { get; }=new List<string>();

		private readonly B.Userod? _userodWas=B.Security.CurUser;

		///<summary>userod: who is signed in, for a test with a database; null for an example.</summary>
		public LedgerApiKit(B.Userod? userod=null) {
			Server=ApiTestKit.StartServer();
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger;
			B.Security.CurUser=userod??new B.Userod { UserNum=7,UserName="Example" };
			Server.ClearRequests();
		}

		public void Dispose() {
			SynchronizationContext.SetSynchronizationContext(_synchronizationContext);
			B.Security.CurUser=_userodWas;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_prefsFilled.Dispose();
			_transport.Dispose();
			Server.Dispose();
		}

		///<summary>Puts a question to a user who answers Yes.</summary>
		public string? Yes(ApiQuestion apiQuestion) {
			ListAsked.Add(apiQuestion.Code);
			return "Yes";
		}

		///<summary>And to one who presses Cancel.</summary>
		public string? Cancel(ApiQuestion apiQuestion) {
			ListAsked.Add(apiQuestion.Code);
			return null;
		}

		#region Rows
		public static string PathOf(string resource,long key) {
			return "/"+resource+"/"+key.ToString(CultureInfo.InvariantCulture);
		}

		public void Store<T>(string resource,long key,T row) where T:B.TableBase {
			Api.Documents[PathOf(resource,key)]=ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);
		}

		public JsonObject GetStored(string resource,long key) {
			return Api.Documents[PathOf(resource,key)];
		}

		public bool IsStored(string resource,long key) {
			return Api.Documents.ContainsKey(PathOf(resource,key));
		}

		///<summary>The columns a body has are put on the stored row; members that are no column are left.</summary>
		public static void Merge(JsonObject jsonObjectRow,JsonObject jsonObjectBody) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectBody.Where(x => jsonObjectRow.ContainsKey(x.Key)).ToList()) {
				jsonObjectRow[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
		}

		///<summary>A new row of what the body has, stored under a number of its own.</summary>
		public JsonObject Add<T>(string resource,JsonObject jsonObjectBody,Action<JsonObject>? action=null) where T:B.TableBase,new() {
			long key=Api.NextKey();
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<T>(),new T());
			Merge(jsonObject,jsonObjectBody);
			jsonObject[ApiRowTables.Get<T>().Key]=key;
			action?.Invoke(jsonObject);
			Api.Documents[PathOf(resource,key)]=jsonObject;
			return jsonObject;
		}

		///<summary>Serves a create of one row.</summary>
		public void ServeCreate<T>(ApiOperation apiOperation,string resource,Action<JsonObject>? action=null) where T:B.TableBase,new() {
			Api.Serve(apiOperation,call => Add<T>(resource,call.Body,action).DeepClone());
		}

		///<summary>Serves an update of one row, whose key is the path's.</summary>
		public void ServeUpdate(ApiOperation apiOperation,string resource) {
			Api.Serve(apiOperation,call => {
				JsonObject jsonObject=Api.Documents["/"+resource+"/"+call.Values[0]].DeepClone().AsObject();
				Merge(jsonObject,call.Body);
				Api.Documents["/"+resource+"/"+call.Values[0]]=jsonObject;
				return jsonObject.DeepClone();
			},call => "/"+resource+"/"+call.Values[0]);
		}

		public void ServeDelete(ApiOperation apiOperation,string resource,Action<FakeSetupListsApi.Call>? action=null) {
			Api.Serve(apiOperation,call => {
				action?.Invoke(call);
				Api.Documents.Remove("/"+resource+"/"+call.Values[0]);
				return null;
			},call => "/"+resource+"/"+call.Values[0]);
		}
		#endregion Rows

		#region Payments and deposits
		private static string WholeOf(string resource,JsonNode? jsonNodeKey) {
			return jsonNodeKey==null ? "" : "/"+resource+"/"+jsonNodeKey.ToJsonString()+"/Whole";
		}

		///<summary>A payment with its splits, as getPaymentWhole answers it.</summary>
		public void StorePayment(B.Payment payment,params B.PaySplit[] arrayPaySplits) {
			Api.Documents[WholeOf("payments",payment.PayNum)]=new JsonObject { ["Payment"]=ApiRowValues.ToJson(ApiRowTables.Get<B.Payment>(),payment),
				["Splits"]=new JsonArray(arrayPaySplits.Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<B.PaySplit>(),x)).ToArray()),
				["CardTransactionNums"]=new JsonArray(),["TransactionNum"]=null };
		}

		public JsonObject GetWhole(string resource,long key) {
			return Api.Documents[WholeOf(resource,key)];
		}

		public List<JsonObject> GetPayments() {
			return Api.Documents.Where(x => x.Key.StartsWith("/payments/",StringComparison.Ordinal)).Select(x => x.Value).ToList();
		}

		private JsonObject SavePayment(JsonObject body,long payNum) {
			string path=WholeOf("payments",payNum);
			JsonObject jsonObjectPayment=Api.Documents.TryGetValue(path,out JsonObject? stored) ? stored["Payment"]!.DeepClone().AsObject()
				: ApiRowValues.ToJson(ApiRowTables.Get<B.Payment>(),new B.Payment { DateEntry=new DateTime(2026,12,1) });
			Merge(jsonObjectPayment,body);
			jsonObjectPayment["PayNum"]=payNum;
			JsonArray jsonArraySplits=new JsonArray();
			foreach(JsonNode? jsonNode in body["Splits"]!.AsArray()) {
				JsonObject jsonObjectSplit=ApiRowValues.ToJson(ApiRowTables.Get<B.PaySplit>(),new B.PaySplit());
				Merge(jsonObjectSplit,jsonNode!.AsObject());
				jsonObjectSplit["PayNum"]=payNum;
				if(jsonNode!["SplitNum"]==null) {
					jsonObjectSplit["SplitNum"]=Api.NextKey();
				}
				jsonArraySplits.Add(jsonObjectSplit);
			}
			JsonObject jsonObject=new JsonObject { ["Payment"]=jsonObjectPayment,["Splits"]=jsonArraySplits,["CardTransactionNums"]=new JsonArray(),["TransactionNum"]=null };
			Api.Documents[path]=jsonObject;
			return jsonObject;
		}

		public void ServePayments(Action<JsonObject>? actionAnswer=null) {
			Api.Serve(ApiOperations.SavePayment,call => {
				JsonObject jsonObject=SavePayment(call.Body,call.Body["PayNum"]==null ? Api.NextKey() : (long)call.Body["PayNum"]!).DeepClone().AsObject();
				jsonObject["LedgerSaveNum"]=1;
				actionAnswer?.Invoke(jsonObject);
				return jsonObject;
			},call => WholeOf("payments",call.Body["PayNum"]));
			Api.Serve(ApiOperations.DeletePayment,call => {
				Api.Documents.Remove("/payments/"+call.Values[0]+"/Whole");
				return null;
			},call => "/payments/"+call.Values[0]+"/Whole");
			Api.Serve(ApiOperations.RefundPayment,call => {
				JsonObject body=call.Body.DeepClone().AsObject();
				body["PayAmt"]=-(decimal)body["PayAmt"]!;
				body["PayDate"]=DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
				foreach(JsonNode? jsonNode in body["Adjustments"] as JsonArray??new JsonArray()) {
					Add<B.Adjustment>("adjustments",jsonNode!.AsObject());
				}
				return SavePayment(body,Api.NextKey())["Payment"]!.DeepClone();
			},call => "/payments/"+call.Values[0]+"/Whole");
		}

		public void StoreDeposit(B.Deposit deposit) {
			Api.Documents[WholeOf("deposits",deposit.DepositNum)]=new JsonObject { ["Deposit"]=ApiRowValues.ToJson(ApiRowTables.Get<B.Deposit>(),deposit),["Payments"]=new JsonArray(),
				["ClaimPayments"]=new JsonArray(),["IsDraft"]=false };
		}

		public bool IsDepositStored(long depositNum) {
			return Api.Documents.ContainsKey(WholeOf("deposits",depositNum));
		}

		public void ServeDeposits() {
			Api.Serve(ApiOperations.SaveDeposit,call => {
				long depositNum=call.Body["DepositNum"]==null ? Api.NextKey() : (long)call.Body["DepositNum"]!;
				string path=WholeOf("deposits",depositNum);
				JsonObject jsonObject=Api.Documents.TryGetValue(path,out JsonObject? stored) ? stored.DeepClone().AsObject()
					: new JsonObject { ["Deposit"]=ApiRowValues.ToJson(ApiRowTables.Get<B.Deposit>(),new B.Deposit()),["Payments"]=new JsonArray(),["ClaimPayments"]=new JsonArray() };
				Merge(jsonObject["Deposit"]!.AsObject(),call.Body);
				jsonObject["Deposit"]!["DepositNum"]=depositNum;
				if((string?)call.Body["SentToQuickBooks"]=="Online") {
					jsonObject["Deposit"]!["IsSentToQuickBooksOnline"]=true;
				}
				foreach(string member in new[] { "Payments","ClaimPayments" }) {
					if(call.Body[member]!=null) {
						jsonObject[member]=call.Body[member]!.DeepClone();
					}
				}
				jsonObject["Deposit"]!["Amount"]=jsonObject["Payments"]!.AsArray().Sum(x => (decimal)x!["PayAmt"]!)+jsonObject["ClaimPayments"]!.AsArray().Sum(x => (decimal)x!["CheckAmt"]!);
				jsonObject["IsDraft"]=(bool?)call.Body["IsDraft"]??false;
				Api.Documents[path]=jsonObject;
				JsonObject jsonObjectAnswer=jsonObject.DeepClone().AsObject();
				jsonObjectAnswer["LedgerSaveNum"]=1;
				return jsonObjectAnswer;
			},call => WholeOf("deposits",call.Body["DepositNum"]));
			Api.Serve(ApiOperations.DeleteDeposit,call => {
				Api.Documents.Remove("/deposits/"+call.Values[0]+"/Whole");
				return null;
			},call => "/deposits/"+call.Values[0]+"/Whole");
		}
		#endregion Payments and deposits

		#region Payment plans
		///<summary>Production that removePayPlanProduction leaves, because something is paid on it.</summary>
		public List<long> ListLinkNumsPaid { get; }=new List<long>();

		public void StorePayPlan(B.PayPlan payPlan,List<B.PayPlanCharge> listCharges,List<B.PayPlanLink> listLinks) {
			Api.Documents[WholeOf("payplans",payPlan.PayPlanNum)]=new JsonObject { ["PayPlan"]=ApiRowValues.ToJson(ApiRowTables.Get<B.PayPlan>(),payPlan),
				["Charges"]=new JsonArray(listCharges.Select(x => {
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.PayPlanCharge>(),x);
					if(x.ChargeDate.Date==DateTime.MaxValue.Date) {
						jsonObject["ChargeDate"]=null;
					}
					return (JsonNode?)jsonObject;
				}).ToArray()),
				["Links"]=new JsonArray(listLinks.Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<B.PayPlanLink>(),x)).ToArray()),["AmountPaid"]=0,["IsUnfinished"]=false };
		}

		private JsonArray ToPlanRows<T>(JsonArray jsonArray,long payPlanNum) where T:B.TableBase,new() {
			return new JsonArray(jsonArray.Select(x => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<T>(),new T());
				Merge(jsonObject,x!.AsObject());
				jsonObject["PayPlanNum"]=payPlanNum;
				if(x![ApiRowTables.Get<T>().Key]==null) {
					jsonObject[ApiRowTables.Get<T>().Key]=Api.NextKey();
				}
				return (JsonNode?)jsonObject;
			}).ToArray());
		}

		private JsonNode SavePayPlan(FakeSetupListsApi.Call call) {
			long payPlanNum=call.Body["PayPlanNum"]==null ? Api.NextKey() : (long)call.Body["PayPlanNum"]!;
			string path=WholeOf("payplans",payPlanNum);
			JsonObject jsonObject=Api.Documents.TryGetValue(path,out JsonObject? stored) ? stored.DeepClone().AsObject() : new JsonObject {
				["PayPlan"]=ApiRowValues.ToJson(ApiRowTables.Get<B.PayPlan>(),new B.PayPlan { Signature="" }),["Charges"]=new JsonArray(),["Links"]=new JsonArray(),["AmountPaid"]=0,["IsUnfinished"]=false };
			Merge(jsonObject["PayPlan"]!.AsObject(),call.Body);
			jsonObject["PayPlan"]!["PayPlanNum"]=payPlanNum;
			if((bool?)call.Body["Close"]==true) {
				jsonObject["PayPlan"]!["IsClosed"]=true;
			}
			if(call.Body["Charges"]!=null) {
				jsonObject["Charges"]=ToPlanRows<B.PayPlanCharge>(call.Body["Charges"]!.AsArray(),payPlanNum);
			}
			if(call.Body["Links"]!=null) {
				jsonObject["Links"]=ToPlanRows<B.PayPlanLink>(call.Body["Links"]!.AsArray(),payPlanNum);
			}
			Api.Documents[path]=jsonObject;
			JsonObject jsonObjectAnswer=jsonObject.DeepClone().AsObject();
			jsonObjectAnswer["LedgerSaveNum"]=1;
			return jsonObjectAnswer;
		}

		public void ServePayPlans() {
			Api.Serve(ApiOperations.SaveDynamicPayPlan,SavePayPlan,call => WholeOf("payplans",call.Body["PayPlanNum"]));
			Api.Serve(ApiOperations.SaveStaticPayPlan,SavePayPlan,call => WholeOf("payplans",call.Body["PayPlanNum"]));
			Api.Serve(ApiOperations.DeletePayPlan,call => {
				Api.Documents.Remove("/payplans/"+call.Values[0]+"/Whole");
				return null;
			},call => "/payplans/"+call.Values[0]+"/Whole");
			Api.Serve(ApiOperations.RemovePayPlanProduction,call => {
				JsonObject jsonObject=Api.Documents["/payplans/"+call.Values[0]+"/Whole"];
				List<long> listNums=call.Body["PayPlanLinkNums"]!.AsArray().Select(x => (long)x!).ToList();
				jsonObject["Links"]=new JsonArray(jsonObject["Links"]!.AsArray().Where(x => !listNums.Contains((long)x!["PayPlanLinkNum"]!) || ListLinkNumsPaid.Contains((long)x!["PayPlanLinkNum"]!))
					.Select(x => x!.DeepClone()).ToArray());
				JsonObject jsonObjectAnswer=jsonObject.DeepClone().AsObject();
				jsonObjectAnswer["NotRemoved"]=new JsonArray(listNums.Where(x => ListLinkNumsPaid.Contains(x)).Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
				return jsonObjectAnswer;
			},call => "/payplans/"+call.Values[0]+"/Whole");
			Api.Serve(ApiOperations.IssueNextPayPlanCharge,call => Api.Documents["/payplans/"+call.Values[0]+"/Whole"].DeepClone(),call => "/payplans/"+call.Values[0]+"/Whole");
			Api.Serve(ApiOperations.ZeroPayPlanCharges,call => Api.Documents[WholeOf("payplans",call.Body["PayPlanNum"])].DeepClone(),call => WholeOf("payplans",call.Body["PayPlanNum"]));
			Api.Serve(ApiOperations.SignPayPlan,call => new JsonObject { ["IsSigned"]=call.Body["Clear"]==null,["Valid"]=null,["KeyText"]="" },call => "/payplans/"+call.Values[0]+"/Whole");
		}
		#endregion Payment plans

		#region Card transactions, saved cards and terminals
		private static readonly string[] _arrayCardMembers={ "Kind","Source","PatNum","ClinicNum","Amount","TerminalID","ComputerName","CreditCardNum","OriginalTransactionNum" };

		///<summary>READS-PAYMENTS P7: RunBy of a start that says CanRun; null for an API that has none.</summary>
		public string? RunBy { get; set; }
		///<summary>With RunBy Server: changes the start's answer (IsTest, AccountClinicNum).</summary>
		public Action<JsonObject>? ActionStarted { get; set; }
		///<summary>The card in the answer of a start with a saved card that the program sends: its token, and what goes with it.</summary>
		public JsonObject? CardOfStart { get; set; }
		///<summary>What the server's call ends as: a State. Sent: it doesn't end.</summary>
		public string EndOfRun { get; set; }="Approved";
		public string ResultCode { get; set; }="";
		///<summary>The page in the answer of the run, null for none.</summary>
		public JsonObject? PageOfRun { get; set; }
		public string ResultText { get; set; }="";
		public const string NumberOfServer="SRV-1001";
		public const string NoteOfServer="Synthetic note of the server";
		public const string ReceiptOfServer="SYNTHETIC RECEIPT OF THE SERVER";

		///<summary>startCardTransaction, sendCardTransaction, recordCardTransactionResult, settleCardTransaction and the list. An approval of a patient's card writes the payment of the start, a void or a
		///refund without one a payment of its own. actionRecorded changes the answer to a result.</summary>
		public void ServeCards(Action<JsonObject>? actionRecorded=null,Action? actionSend=null) {
			Dictionary<long,JsonObject> dictDrafts=new Dictionary<long,JsonObject>();
			Api.Documents["/cardtransactions"]=new JsonObject { ["Items"]=new JsonArray() };
			Api.Documents["/cardtransactions/OpenApprovals"]=new JsonObject { ["Items"]=new JsonArray() };//asked before every card that is run
			Api.Serve(ApiOperations.StartCardTransaction,call => {
				long cardTransactionNum=Api.NextKey();
				JsonObject jsonObject=new JsonObject { ["CardTransactionNum"]=cardTransactionNum,["Reference"]="OP"+cardTransactionNum.ToString(CultureInfo.InvariantCulture),["State"]="Prepared",
					["AccountState"]="Nothing",["UserNum"]=7,["DateTimeStarted"]="2026-12-01T09:00:00-08:00",["PayNum"]=null };
				foreach(string member in _arrayCardMembers) {
					jsonObject[member]=call.Body[member]?.DeepClone();
				}
				if((bool?)call.Body["CanRun"]==true && RunBy!=null) {
					jsonObject["RunBy"]=RunBy;
					ActionStarted?.Invoke(jsonObject);
				}
				if(call.Body["Payment"] is JsonObject jsonObjectDraft) {
					dictDrafts[cardTransactionNum]=jsonObjectDraft.DeepClone().AsObject();
				}
				Api.Documents[PathOf("cardtransactions",cardTransactionNum)]=jsonObject;
				long numOriginal=(long?)call.Body["OriginalTransactionNum"]??0;
				JsonObject jsonObjectStarted=new JsonObject { ["CardTransaction"]=jsonObject.DeepClone(),
					["OriginalTransactionID"]=numOriginal==0 ? "" : (string?)Api.Documents[PathOf("cardtransactions",numOriginal)]["TransactionID"] };
				if(CardOfStart!=null && call.Body["CreditCardNum"]!=null && (string?)jsonObject["RunBy"]!="Server") {
					jsonObjectStarted["Card"]=CardOfStart.DeepClone();
				}
				return jsonObjectStarted;
			});
			Api.Serve(ApiOperations.SendCardTransaction,call => {
				actionSend?.Invoke();
				Api.Documents["/cardtransactions/"+call.Values[0]]["State"]="Sent";
				Api.Documents["/cardtransactions/"+call.Values[0]]["ProcessorReference"]=(string?)call.Body["ProcessorReference"];
				return Api.Documents["/cardtransactions/"+call.Values[0]].DeepClone();
			});
			JsonNode Approve(string number,JsonObject body,string result) {
				JsonObject jsonObject=Api.Documents["/cardtransactions/"+number];
				if((string?)jsonObject["State"]=="Approved") {//the same result once more, for example after a restart, with another key: answered as it is
					return jsonObject.DeepClone();
				}
				jsonObject["State"]=result=="Unknown" ? "InDoubt" : result;
				string kind=(string)jsonObject["Kind"]!;
				if(result=="Approved") {
					jsonObject["TransactionID"]=(string?)body["TransactionID"];
					jsonObject["AmountApproved"]=body["Amount"]?.DeepClone();
					jsonObject["IsCardSaved"]=body["SavedCard"]!=null;
				}
				if(result=="Approved" && kind!="Authorize" && kind!="SaveCard" && jsonObject["PatNum"]!=null) {
					decimal amount=(decimal)body["Amount"]!;
					JsonObject jsonObjectPayment=dictDrafts.TryGetValue((long)jsonObject["CardTransactionNum"]!,out JsonObject? draft) ? draft.DeepClone().AsObject()
						: new JsonObject { ["PatNum"]=jsonObject["PatNum"]!.DeepClone(),["PayDate"]=DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
							["Splits"]=new JsonArray(new JsonObject { ["PatNum"]=jsonObject["PatNum"]!.DeepClone(),["SplitAmt"]=-amount }) };
					bool isVoidOfRefund=kind=="Void" && draft!=null && (decimal)draft["Splits"]![0]!["SplitAmt"]!>0;
					jsonObjectPayment["PayAmt"]=(kind=="Refund" || kind=="Void") && !isVoidOfRefund ? -amount : amount;
					jsonObjectPayment["PayNote"]=(string?)body["PayNote"]??"";
					jsonObjectPayment["Receipt"]=(string?)body["Receipt"]??"";
					jsonObjectPayment["IsCcCompleted"]=true;
					jsonObjectPayment["PaymentSource"]=(string?)jsonObject["Source"];
					long payNum=(long?)jsonObjectPayment["PayNum"]??Api.NextKey();
					SavePayment(jsonObjectPayment,payNum)["CardTransactionNums"]=new JsonArray(jsonObject["CardTransactionNum"]!.DeepClone());
					jsonObject["PayNum"]=payNum;
					jsonObject["AccountState"]="Written";
				}
				actionRecorded?.Invoke(jsonObject);
				return jsonObject.DeepClone();
			}
			Api.Serve(ApiOperations.RecordCardTransactionResult,call => Approve(call.Values[0],call.Body,(string)call.Body["Result"]!));
			Api.Serve(ApiOperations.SettleCardTransaction,call => Approve(call.Values[0],call.Body,(string?)call.Body["Action"]=="NotCharged" ? "NotCharged" : "Approved"));
			Api.Serve(ApiOperations.RunCardTransaction,call => {
				JsonObject jsonObject=Api.Documents["/cardtransactions/"+call.Values[0]];
				if((string?)jsonObject["State"]!="Prepared") {//sent once, whatever is asked
					return jsonObject.DeepClone();
				}
				jsonObject["State"]="Sent";
				JsonNode jsonNodeAnswer=jsonObject.DeepClone();
				if(PageOfRun!=null) {
					jsonNodeAnswer["Page"]=PageOfRun.DeepClone();
				}
				if(EndOfRun=="Approved") {//the next look has the end
					Approve(call.Values[0],new JsonObject { ["TransactionID"]=NumberOfServer,["Amount"]=jsonObject["Amount"]!.DeepClone(),["PayNote"]=NoteOfServer,["Receipt"]=ReceiptOfServer },"Approved");
					jsonObject["NoteText"]=NoteOfServer;
					jsonObject["ReceiptText"]=ReceiptOfServer;
				}
				else {
					jsonObject["State"]=EndOfRun;
				}
				if(ResultCode!="") {
					jsonObject["ResultCode"]=ResultCode;
				}
				if(ResultText!="") {
					jsonObject["ResultText"]=ResultText;
				}
				return jsonNodeAnswer;
			});
			JsonObject ToCard(JsonObject body,long creditCardNum,long patNum) {
				JsonObject jsonObject=body.DeepClone().AsObject();
				jsonObject.Remove("Answers");
				jsonObject.Remove("CopyOfCreditCardNum");
				jsonObject["CreditCardNum"]=creditCardNum;
				jsonObject["PatNum"]=patNum;
				jsonObject["ItemOrder"]=0;
				jsonObject["CCSource"]="None";
				jsonObject["HasToken"]=false;
				return jsonObject;
			}
			Api.Serve(ApiOperations.CreateCreditCard,call => {
				long creditCardNum=Api.NextKey();
				Api.Documents[PathOf("creditcards",creditCardNum)]=ToCard(call.Body,creditCardNum,(long)call.Body["PatNum"]!);
				return Api.Documents[PathOf("creditcards",creditCardNum)].DeepClone();
			});
			ServeUpdate(ApiOperations.UpdateCreditCard,"creditcards");
			ServeUpdate(ApiOperations.MoveCreditCard,"creditcards");
			ServeDelete(ApiOperations.DeleteCreditCard,"creditcards");
			Api.Serve(ApiOperations.SetCreditCardOrder,call => new JsonObject { ["Items"]=new JsonArray() });
			Api.Serve(ApiOperations.SetDefaultCardProcedures,call => new JsonObject { ["Changed"]=1 });
			ApiRowTable apiRowTable=ApiRowTables.Get<B.PayTerminal>();
			ServeCreate<B.PayTerminal>(apiRowTable.Create!,"payterminals");
			ServeUpdate(apiRowTable.Update!,"payterminals");
			ServeDelete(apiRowTable.Delete!,"payterminals");
			Api.Serve(ApiOperations.ImportXChargeTransactions,call => new JsonObject { ["Added"]=call.Body["Rows"]!.AsArray().Count,["Replaced"]=0,["Unchanged"]=0 });
		}

		///<summary>A saved card, as getCreditCard answers it: never with its token.</summary>
		public void StoreCard(B.CreditCard creditCard) {
			JsonObject jsonObject=B.Api.Ledger.CreditCardSaves.ToBody(creditCard);
			jsonObject["CreditCardNum"]=creditCard.CreditCardNum;
			jsonObject["PatNum"]=creditCard.PatNum;
			jsonObject["ItemOrder"]=creditCard.ItemOrder;
			jsonObject["CCSource"]=creditCard.CCSource.ToString();
			jsonObject["HasToken"]=true;
			Api.Documents[PathOf("creditcards",creditCard.CreditCardNum)]=jsonObject;
		}
		#endregion Card transactions, saved cards and terminals

		#region Requests
		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		public void AssertRequests(params string[] arrayRequests) {
			CollectionAssert.AreEqual(arrayRequests,TakeRequests());
		}

		///<summary>The bodies of the requests that had one, in their order.</summary>
		public List<JsonObject> GetBodies() {
			return Server.GetRequests().Where(x => x.Body!="").Select(x => JsonNode.Parse(x.Body)!.AsObject()).ToList();
		}

		public JsonObject GetBody() {
			return GetBodies().Last();
		}

		///<summary>The Idempotency-Keys of the requests that had one, in their order.</summary>
		public List<string> GetKeys() {
			return Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Where(x => x!="").ToList();
		}
		#endregion Requests

		public static void AssertJson(string expected,JsonNode? jsonNode) {
			Assert.AreEqual(expected.Replace('\'','"'),jsonNode?.ToJsonString());
		}

		///<summary>No direct write: the direct code of these methods would ask for a database, which this suite has none of.</summary>
		public static void AssertStops(string method,Action action) {
			StringAssert.StartsWith(Assert.ThrowsExactly<InvalidOperationException>(action,method).Message,method+" writes the database");
		}
	}
}
