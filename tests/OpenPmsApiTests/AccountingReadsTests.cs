// API-READS, RD-7 (docs/port-notes/READS-ACCT.md): the windows of accounting over the stand-in API: what each asks and shows, an account with more entries than a page has, what is gone meanwhile, and no answer.
// No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountingArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AccountingReadsTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		///<summary>Instead of _api's, by "path?query".</summary>
		private Func<string,JsonObject?> _funcAnswer=x => null;
		private int _status=200;
		private static readonly B.Account _accountChecking=new B.Account { AccountNum=1,Description="Checking",AcctType=B.AccountType.Asset,BankNumber="",AccountColor=Color.White };
		private static readonly B.Account _accountSupplies=new B.Account { AccountNum=2,Description="Supplies",AcctType=B.AccountType.Expense,BankNumber="",AccountColor=Color.LightYellow };

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=x => {
				if(_status!=200) {
					return new FakeRawAnswer { Status=_status,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="No.",["status"]=_status,
						["code"]=_status==404 ? "not_found" : "unavailable" }.ToJsonString()) };
				}
				string request=x.PathAndQuery.Substring("/api/v1".Length);
				JsonObject? jsonObject=_funcAnswer(request);
				if(jsonObject!=null) {
					_api.DictAnswers[request.Split('?')[0]]=jsonObject;
				}
				return _api.Answer(x);
			};
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Accounting;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Accounting;
			B.Accounts.FillCacheFromTable(B.Crud.AccountCrud.ListToTable(new List<B.Account> { _accountChecking,_accountSupplies },"Account"));
			B.UserGroups.FillCacheFromTable(B.Crud.UserGroupCrud.ListToTable(new List<B.UserGroup> { new B.UserGroup { UserGroupNum=3,Description="Everybody" } },"UserGroup"));//for a permission with a date limit
			B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new[] { B.EnumPermType.Accounting,B.EnumPermType.AccountingCreate,B.EnumPermType.AccountingEdit }
				.Select((x,i) => new B.GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			B.Accounts.ClearCache();
			_kit.Dispose();
		}

		#region The stand-in
		private static JsonObject MakeEntry(long journalEntryNum,long transactionNum,string date,decimal debit,decimal credit,long? reconcileNum=null,long accountNum=1,string memo="",string checkNumber="") {
			return new JsonObject { ["JournalEntryNum"]=journalEntryNum,["TransactionNum"]=transactionNum,["AccountNum"]=accountNum,["DateDisplayed"]=date,["DebitAmt"]=debit,["CreditAmt"]=credit,["Memo"]=memo,
				["Splits"]="Supplies",["CheckNumber"]=checkNumber,["ReconcileNum"]=reconcileNum,["SecUserNumEntry"]=7,["SecDateTEntry"]="2026-02-01T10:00:00-08:00",["SecUserNumEdit"]=null,["SecDateTEdit"]=null,
				["Payee"]="Synthetic Supply",["Notes"]="",["NeedsReview"]=false };
		}

		private static JsonObject MakeRegisterRow(string kind,string date,decimal debit,decimal credit,decimal balance,JsonObject? entry=null) {
			return new JsonObject { ["Kind"]=kind,["DateDisplayed"]=date,["DebitAmt"]=debit,["CreditAmt"]=credit,["Balance"]=balance,["Entry"]=entry };
		}

		private static JsonArray ToArray(IEnumerable<JsonObject> rows) => new JsonArray(rows.Select(x => (JsonNode?)x).ToArray());

		private static JsonObject MakePage(params JsonObject[] rows) => new JsonObject { ["Items"]=ToArray(rows),["Count"]=rows.Length,["Offset"]=0,["Next"]=null };

		private static JsonObject MakeAccount(B.Account account) => ApiRowValues.ToJson(ApiRowTables.Get<B.Account>(),account);

		private static JsonObject MakeChoice(B.Account account,decimal? balance) {
			JsonObject jsonObject=MakeAccount(account);
			jsonObject["Balance"]=balance;
			jsonObject["ETag"]="\"1\"";
			return jsonObject;
		}

		private static JsonObject MakeRegister(params JsonObject[] rows) {
			JsonObject jsonObject=MakePage(rows);
			jsonObject["Account"]=MakeAccount(_accountChecking);
			return jsonObject;
		}

		private static JsonObject MakeReconcile(bool isLocked) => new JsonObject { ["ReconcileNum"]=5,["AccountNum"]=1,["StartingBal"]=0,["EndingBal"]=60,["DateReconcile"]="2026-02-28",["IsLocked"]=isLocked };

		///<summary>getReconcileEdit, in pages of 1000.</summary>
		private JsonObject AnswerReconcileEdit(string request,bool isLocked,List<JsonObject> listEntries) {
			System.Collections.Specialized.NameValueCollection query=System.Web.HttpUtility.ParseQueryString(request.Substring(request.IndexOf('?')));
			List<JsonObject> listShown=listEntries.Where(x => !isLocked || query["Unlocked"]=="true" || x["ReconcileNum"]!=null).ToList();
			int offset=int.Parse(query["Offset"]??"0");
			int limit=int.Parse(query["Limit"]!);
			return new JsonObject { ["Reconcile"]=query["ReconcileNum"]==null ? null : MakeReconcile(isLocked),["WholeETag"]="\"1\"",["Account"]=MakeAccount(_accountChecking),
				["Items"]=ToArray(listShown.Skip(offset).Take(limit).Select(x => x.DeepClone().AsObject())),["Count"]=listShown.Count,["Next"]=offset+limit<listShown.Count ? "/reconciles/Edit?more" : null };
		}

		private static JsonObject MakeTransactionEdit(long? depositNum=null,JsonObject? deposit=null,long? payNum=null,JsonObject? payment=null,long? invoiceNum=null,long? reconcileNum=null,string? dateReconcile=null) {
			JsonObject MakeEditEntry(long num,long accountNum,decimal debit,decimal credit,long? num2) {
				JsonObject jsonObject=MakeEntry(num,20,"2026-02-01",debit,credit,num2,accountNum,"Gloves","1001");
				jsonObject["AccountDescription"]=accountNum==1 ? "Checking" : "Supplies";
				jsonObject["AcctType"]=accountNum==1 ? "Asset" : "Expense";
				return jsonObject;
			}
			return new JsonObject { ["Transaction"]=new JsonObject { ["TransactionNum"]=20,["DateTimeEntry"]="2026-02-01T10:00:00-08:00",["UserNum"]=7,["DepositNum"]=depositNum,["PayNum"]=payNum,["SecUserNumEdit"]=7,
					["SecDateTEdit"]="2026-02-02T10:00:00-08:00",["TransactionInvoiceNum"]=invoiceNum,["NeedsReview"]=false },
				["WholeETag"]="\"1\"",["Entries"]=ToArray(new[] { MakeEditEntry(31,1,0,60,reconcileNum),MakeEditEntry(32,2,60,0,null) }),["UserName"]="Example",["UserNameEdit"]="Example",["IsReconciled"]=reconcileNum!=null,
				["DateReconcile"]=dateReconcile,["Deposit"]=deposit,["Payment"]=payment,["InvoiceFileName"]=invoiceNum==null ? null : "invoice.pdf",["Covers"]=new JsonObject() };
		}

		private string TakeAsked() {
			string asked=string.Join(" | ",_api.ListAsked.Select(x => x.request));
			_api.ListAsked.Clear();
			return asked;
		}
		#endregion The stand-in

		#region The windows
		private static void Run(Func<Form> funcMake,Action<Form> action) {
			ApiSendAsyncTests.RunInWindow(form => {
				using Form formShown=funcMake();
				formShown.ShowInTaskbar=false;
				formShown.Opacity=0;
				formShown.Show(form);
				action(formShown);
				return Task.CompletedTask;
			});
		}

		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		private static void Click(Form form,string method) {
			form.GetType().GetMethod(method,FLAGS)!.Invoke(form,new object?[] { form,EventArgs.Empty });
		}

		private static string GetText(Form form,string name) => Get<Control>(form,name).Text;

		private static string GetRows(Form form,string name="gridMain") => string.Join(" / ",Get<GridOD>(form,name).ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))));

		///<summary>With no answer the window says so once and closes itself.</summary>
		private void AssertClosesWithoutAnswer(Func<Form> funcMake) {
			_status=503;
			_kit.ListShown.Clear();
			Run(funcMake,x => Assert.AreEqual(DialogResult.Cancel,x.DialogResult,x.GetType().Name));
			Assert.AreEqual(1,_kit.ListShown.Count,string.Join(" | ",_kit.ListShown));
			_status=200;
		}

		private static string N(double amount) => amount.ToString("n");

		private static string D(string date) => DateTime.Parse(date,System.Globalization.CultureInfo.InvariantCulture).ToShortDateString();
		#endregion The windows

		#region Chart of Accounts
		[TestMethod]
		public void ChartOfAccounts_IsOneQuestion_AndTheAccountComesFromItsRow() {
			B.Account accountNew=new B.Account { AccountNum=3,Description="Savings",AcctType=B.AccountType.Asset,BankNumber="S-1",AccountColor=Color.White,Inactive=true };//not in this computer's list yet
			_api.DictAnswers["/accounts/Choices"]=new JsonObject { ["Items"]=ToArray(new[] { MakeChoice(_accountChecking,1234.5m),MakeChoice(accountNew,0),MakeChoice(_accountSupplies,-3) }) };
			ChartToShow chartToShow=AccountingReads.GetChart(new DateTime(2026,2,1),isInactiveIncluded:true);
			Assert.AreEqual("GET /accounts/Choices?DateAsOf=2026-02-01&IncludeInactive=true",TakeAsked());
			Assert.AreEqual("Checking "+1234.5m.ToString("N")+"  1, Savings "+0m.ToString("N")+" X 3, Supplies "+(-3m).ToString("N")+"  2",
				string.Join(", ",chartToShow.Table.Rows.Cast<System.Data.DataRow>().Select(x => x["Description"]+" "+x["balance"]+" "+x["inactive"]+" "+x["AccountNum"])));
			Assert.AreEqual("S-1",chartToShow.GetAccount(3)!.BankNumber);
			Run(() => new FormAccounting(),x => {
				Assert.AreEqual("GET /accounts/Choices?DateAsOf="+DateTime.Today.ToString("yyyy-MM-dd"),TakeAsked());
				Assert.AreEqual(3,Get<GridOD>(x,"gridMain").ListGridRows.Count);
				_status=503;
				Click(x,"butRefresh_Click");
				Assert.AreEqual(1,_kit.ListShown.Count);
				Assert.AreEqual(3,Get<GridOD>(x,"gridMain").ListGridRows.Count,"What is shown stays");
			});
		}

		[TestMethod]
		public void ChartOfAccounts_WithoutAnAnswer_StaysOpen_AndRefreshAsksAgain() {
			_status=503;
			Run(() => new FormAccounting(),x => {
				Assert.AreEqual(1,_kit.ListShown.Count);
				Assert.AreEqual("0 5",Get<GridOD>(x,"gridMain").ListGridRows.Count+" "+Get<GridOD>(x,"gridMain").Columns.Count);
				_status=200;
				_api.DictAnswers["/accounts/Choices"]=new JsonObject { ["Items"]=ToArray(new[] { MakeChoice(_accountChecking,1) }) };
				Click(x,"butRefresh_Click");
				Assert.AreEqual(1,Get<GridOD>(x,"gridMain").ListGridRows.Count);
			});
		}

		[TestMethod]
		public void PickingAnAccount_ShowsTheBalanceOfAssetsAlone() {
			_api.DictAnswers["/accounts/Choices"]=new JsonObject { ["Items"]=ToArray(new[] { MakeChoice(_accountChecking,12),MakeChoice(_accountSupplies,null) }) };
			Run(() => new FormAccountPick(),x => {
				Assert.AreEqual("GET /accounts/Choices",TakeAsked());
				string[] arrayRows=GetRows(x).Split(" / ");
				StringAssert.Contains(arrayRows[0],"|Checking|"+N(12)+"|");
				StringAssert.Contains(arrayRows[1],"|Supplies||");
				Get<GridOD>(x,"gridMain").SetSelected(1);
				Click(x,"butOK_Click");
				Assert.AreEqual(2,((FormAccountPick)x).SelectedAccount.AccountNum);
			});
			AssertClosesWithoutAnswer(() => new FormAccountPick());
		}
		#endregion Chart of Accounts

		#region Journal
		[TestMethod]
		public void Journal_HasItsStartingBalanceAndTheYearsEnds_InTheApisOrder() {
			_api.DictAnswers["/accounts/1/Register"]=MakeRegister(MakeRegisterRow("Starting","2025-12-31",100,0,100),MakeRegisterRow("Entry","2026-12-31",0,40,60,MakeEntry(9,20,"2026-12-31",0,40)),
				MakeRegisterRow("Auto","2026-12-31",0,60,0));
			List<B.JournalEntry> listJournalEntries=B.JournalEntries.GetForAccount(_accountChecking,new DateTime(2026,1,1),new DateTime(2027,2,1));
			Assert.AreEqual("GET /accounts/1/Register?DateFrom=2026-01-01&DateTo=2027-02-01&Limit=1000",TakeAsked());
			Assert.AreEqual("0:(starting balance):100-0 9::0-40 0:(auto):0-60",string.Join(" ",listJournalEntries.Select(x => x.JournalEntryNum+":"+x.Memo+":"+x.DebitAmt+"-"+x.CreditAmt)));
			Assert.AreEqual(new DateTime(2025,12,31),listJournalEntries[0].DateDisplayed);
			Assert.AreEqual("20 7 Synthetic Supply",listJournalEntries[1].TransactionNum+" "+listJournalEntries[1].SecUserNumEntry+" "+listJournalEntries[1].Payee);
		}

		[TestMethod]
		public void Journal_AStartingBalanceOfZero_IsLeftOutByTheApi_AndIsTheFirstRowForTheWindow() {
			_api.DictAnswers["/accounts/1/Register"]=MakeRegister(MakeRegisterRow("Entry","2026-02-01",10,0,10,MakeEntry(9,20,"2026-02-01",10,0)));
			List<B.JournalEntry> listJournalEntries=B.JournalEntries.GetForAccount(_accountChecking,DateTime.MinValue,DateTime.MaxValue);
			Assert.AreEqual("GET /accounts/1/Register?Limit=1000",TakeAsked());
			Assert.AreEqual("0:0-0 9:10-0",string.Join(" ",listJournalEntries.Select(x => x.JournalEntryNum+":"+x.DebitAmt+"-"+x.CreditAmt)));
			Assert.AreEqual("0",string.Join(" ",B.JournalEntries.GetForAccount(_accountChecking,new DateTime(2026,2,1),new DateTime(2026,1,1)).Select(x => x.JournalEntryNum)),"The last day before the first: no entry");
			Assert.AreEqual("GET /accounts/1/Register?DateFrom=2026-02-01&DateTo=2026-02-01&Limit=1000",TakeAsked());
		}

		[TestMethod]
		public void JournalWindow_AddsUpItsRows_AndKeepsThemWithoutAnAnswer() {
			_api.DictAnswers["/accounts/1/Register"]=MakeRegister(MakeRegisterRow("Entry","2026-02-01",100,0,100,MakeEntry(8,19,"2026-02-01",100,0,memo:"In")),
				MakeRegisterRow("Entry","2026-02-01",0,40,60,MakeEntry(9,20,"2026-02-01",0,40,memo:"Out",checkNumber:"1001")));
			Run(() => new FormJournal(_accountChecking) { DateInitialAsOf=new DateTime(2026,2,1) },x => {
				Assert.AreEqual("GET /accounts/1/Register?DateFrom=2025-01-01&DateTo=2026-02-01&Limit=1000",TakeAsked());
				string[] arrayRows=GetRows(x).Split(" / ");
				Assert.AreEqual(2,arrayRows.Length);
				StringAssert.Contains(arrayRows[0],"|"+N(100)+"||"+N(100)+"|Example|");
				StringAssert.Contains(arrayRows[1],"1001|"+D("2026-02-01")+"|Out|Synthetic Supply|Supplies||"+N(40)+"|"+N(60)+"|");
				_status=503;
				Click(x,"butRefresh_Click");
				Assert.AreEqual(1,_kit.ListShown.Count);
				Assert.AreEqual(2,Get<GridOD>(x,"gridMain").ListGridRows.Count);
			});
			AssertClosesWithoutAnswer(() => new FormJournal(_accountChecking) { DateInitialAsOf=new DateTime(2026,2,1) });
		}

		[TestMethod]
		public void NextCheckNumber_LeavesOutTheTransactionThatIsEdited() {
			_api.DictAnswers["/journalentries/NextCheckNumber"]=new JsonObject { ["CheckNumber"]="000124" };
			Assert.AreEqual("000124",B.JournalEntries.GetNextCheckNumber(1,20));
			B.JournalEntries.GetNextCheckNumber(1);
			Assert.AreEqual("GET /journalentries/NextCheckNumber?AccountNum=1&TransactionNumExclude=20 | GET /journalentries/NextCheckNumber?AccountNum=1",TakeAsked());
		}
		#endregion Journal

		#region Edit Transaction
		private static B.Transaction MakeTransaction() => new B.Transaction { TransactionNum=20 };

		[TestMethod]
		public void EditTransaction_AsksOnce_WithItsDepositItsPaymentAndItsDocument() {
			_api.DictAnswers["/transactions/20/Edit"]=MakeTransactionEdit(3,new JsonObject { ["DepositNum"]=3,["DateDeposit"]="2026-02-03",["Amount"]=60 },4,new JsonObject { ["PayNum"]=4,["PatNum"]=5,["PayDate"]="2026-02-04",
				["PayAmt"]=60,["LName"]="Example",["FName"]="Ann",["Preferred"]="",["MiddleI"]="" },6);
			TransactionToEdit transactionToEdit=AccountingReads.GetTransaction(20)!;
			Assert.AreEqual("GET /transactions/20/Edit",TakeAsked());
			Run(() => new FormTransactionEdit(transactionToEdit.Transaction,1,transactionToEdit),x => {
				Assert.AreEqual("",TakeAsked(),"The journal has just read it");
				Assert.AreEqual(D("2026-02-03")+"  "+60.ToString("c"),GetText(x,"textSourceDeposit"));
				Assert.AreEqual("Ann Example "+D("2026-02-04")+" "+60.ToString("c"),GetText(x,"textSourcePay"));
				Assert.AreEqual("invoice.pdf",GetText(x,"textSourceInvoice"));
				Assert.AreEqual(N(-60)+" Gloves 1001",GetText(x,"textAmount")+" "+GetText(x,"textMemo")+" "+GetText(x,"textCheckNumber"));
				_status=404;
				Click(x,"butOpenInvoice_Click");
				Assert.AreEqual("This invoice was deleted by another user.",string.Join(" | ",_kit.ListShown));
			});
		}

		[TestMethod]
		public void EditTransaction_WhoseDepositAndPaymentAreGone_OpensWithEmptyBoxes() {
			_api.DictAnswers["/transactions/20/Edit"]=MakeTransactionEdit(depositNum:3,payNum:4);
			Run(() => new FormTransactionEdit(MakeTransaction(3,4),1),x => {
				Assert.AreEqual("GET /transactions/20/Edit",TakeAsked());
				Assert.AreEqual(" ",GetText(x,"textSourceDeposit")+" "+GetText(x,"textSourcePay"));
				Assert.AreEqual("Detach Detach",GetText(x,"butAttachDep")+" "+GetText(x,"butAttachPay"));
			});
		}

		private static B.Transaction MakeTransaction(long depositNum,long payNum) => new B.Transaction { TransactionNum=20,DepositNum=depositNum,PayNum=payNum };

		[TestMethod]
		public void EditTransaction_ThatIsReconciled_ShowsTheDateItCameWith_AndOneThatIsGoneClosesItself() {
			_api.DictAnswers["/transactions/20/Edit"]=MakeTransactionEdit(reconcileNum:5,dateReconcile:"2026-02-28");
			Run(() => new FormTransactionEdit(MakeTransaction(),1),x => {
				Assert.AreEqual("GET /transactions/20/Edit",TakeAsked());
				Assert.AreEqual(D("2026-02-28"),GetText(x,"textReconcileDate"));
			});
			_status=404;
			Assert.IsNull(AccountingReads.GetTransaction(20));
			Run(() => new FormTransactionEdit(MakeTransaction(),1),x => Assert.AreEqual(DialogResult.Cancel,x.DialogResult));
			Assert.AreEqual("Cannot edit this transaction since it was removed by another user.",string.Join(" | ",_kit.ListShown));
			AssertClosesWithoutAnswer(() => new FormTransactionEdit(MakeTransaction(),1));
		}

		///<summary>A text that looks like a card number asks for the customer numbers at suppliers, which stay whole. Without an answer nothing is saved, and the window keeps what was typed.</summary>
		[TestMethod]
		public void EditTransaction_WithACardNumber_WithoutAnAnswer_SaysSo_AndStaysOpen() {
			_api.DictAnswers["/transactions/20/Edit"]=MakeTransactionEdit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Accounting || x==ApiArea.Supplies;
			using BankNumbersLeftOut bankNumbersLeftOut=new BankNumbersLeftOut();
			Run(() => new FormTransactionEdit(MakeTransaction(),1),x => {
				_status=503;
				Get<Control>(x,"textMemo").Text="Card 4111111111111111";
				Click(x,"butSave_Click");
				Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
				Assert.AreEqual("None Card 4111111111111111",x.DialogResult+" "+GetText(x,"textMemo"));
			});
		}

		[TestMethod]
		public void NewTransaction_AsksNothing() {
			Run(() => new FormTransactionEdit(new B.Transaction { UserNum=7 },1) { IsNew=true },x => {
				Assert.AreEqual("",TakeAsked());
				Assert.AreEqual(DialogResult.None,x.DialogResult);
			});
		}

		[TestMethod]
		public void EditEntry_WhoseReconcileIsGone_OpensWithoutItsDate() {
			_api.DictAnswers["/reconciles/Edit"]=AnswerReconcileEdit("/reconciles/Edit?ReconcileNum=5&Limit=0",false,new List<JsonObject>());
			B.JournalEntry journalEntry=new B.JournalEntry { JournalEntryNum=31,AccountNum=1,ReconcileNum=5,DebitAmt=60,Memo="",CheckNumber="",Payee="",Notes="" };
			Run(() => new FormJournalEntryEdit { JournalEntryCur=journalEntry },x => {
				Assert.AreEqual("GET /reconciles/Edit?ReconcileNum=5&Limit=0",TakeAsked());
				Assert.AreEqual(D("2026-02-28"),GetText(x,"textReconcile"));
			});
			_status=404;
			Run(() => new FormJournalEntryEdit { JournalEntryCur=journalEntry },x => {
				Assert.AreEqual("",GetText(x,"textReconcile"));
				Assert.AreEqual(DialogResult.None,x.DialogResult);
				Assert.IsTrue(Get<OpenPmsDental.ValidDouble>(x,"textDebit").ReadOnly,"It still counts as reconciled");
			});
			Assert.AreEqual(0,_kit.ListShown.Count);
		}
		#endregion Edit Transaction

		#region Reconciles
		[TestMethod]
		public void Reconciles_AreListedByTheApisOrder() {
			_api.DictAnswers["/reconciles/Shown"]=MakePage(MakeReconcile(true));
			Run(() => new FormReconciles(1),x => {
				Assert.AreEqual("GET /reconciles/Shown?AccountNum=1&Limit=1000",TakeAsked());
				Assert.AreEqual(D("2026-02-28")+"|"+60.ToString("F"),GetRows(x,"grid"));
				Assert.IsTrue(Get<List<B.Reconcile>>(x,"_listReconciles").Single().IsLocked);
			});
			AssertClosesWithoutAnswer(() => new FormReconciles(1));
		}

		///<summary>The sum is of all pages: with the first alone it would be wrong, and Save would free the entries of the others.</summary>
		[TestMethod]
		public void EditReconcile_WithMoreEntriesThanAPage_AddsUpAllOfThem() {
			List<JsonObject> listEntries=Enumerable.Range(1,1003).Select(x => MakeEntry(x,x,"2026-02-01",1,0,x%2==1 ? 5 : (long?)null)).ToList();
			_funcAnswer=x => x.StartsWith("/reconciles/Edit?") ? AnswerReconcileEdit(x,false,listEntries) : null;
			Run(() => new FormReconcileEdit(new B.Reconcile { ReconcileNum=5,AccountNum=1,EndingBal=502,DateReconcile=new DateTime(2026,2,28) }),x => {
				Assert.AreEqual("GET /reconciles/Edit?ReconcileNum=5&Unlocked=true&Limit=1000 | GET /reconciles/Edit?ReconcileNum=5&Unlocked=true&Limit=1000&Offset=1000",TakeAsked());
				Assert.AreEqual(1003,Get<GridOD>(x,"gridMain").ListGridRows.Count);
				Assert.AreEqual(N(502),GetText(x,"textSum"));
				Assert.AreEqual(GetText(x,"textTarget"),GetText(x,"textSum"));
			});
		}

		[TestMethod]
		public void EditReconcile_TakingTheLockOff_BringsTheFreeEntries_ByDateThenNumber_AndWithoutAnAnswerItStaysLocked() {
			List<JsonObject> listEntries=new List<JsonObject> { MakeEntry(1,1,"2026-02-01",60,0,5),MakeEntry(2,2,"2026-02-01",7,0),MakeEntry(3,3,"2026-02-01",8,0,5),MakeEntry(4,4,"2026-01-15",9,0) };
			listEntries=listEntries.OrderBy(x => x["DateDisplayed"]!.GetValue<string>()).ThenBy(x => x["JournalEntryNum"]!.GetValue<long>()).ToList();
			_funcAnswer=x => x.StartsWith("/reconciles/Edit?") ? AnswerReconcileEdit(x,true,listEntries) : null;
			Run(() => new FormReconcileEdit(new B.Reconcile { ReconcileNum=5,AccountNum=1,EndingBal=68,IsLocked=true,DateReconcile=new DateTime(2026,2,28) }),x => {
				Assert.AreEqual("GET /reconciles/Edit?ReconcileNum=5&Limit=1000",TakeAsked());
				string GetNums() => string.Join(",",Get<List<B.JournalEntry>>(x,"_listJournalEntries").Select(y => y.JournalEntryNum));
				Assert.AreEqual("1,3",GetNums());
				OpenPmsDental.UI.CheckBox checkLocked=Get<OpenPmsDental.UI.CheckBox>(x,"checkLocked");
				_status=503;
				checkLocked.Checked=false;
				Click(x,"checkLocked_Click");
				Assert.IsTrue(checkLocked.Checked);
				Assert.AreEqual("1,3 1",GetNums()+" "+_kit.ListShown.Count);
				_status=200;
				checkLocked.Checked=false;
				Click(x,"checkLocked_Click");
				Assert.AreEqual("4,1,2,3",GetNums());
				Assert.IsFalse(checkLocked.Checked);
			});
			AssertClosesWithoutAnswer(() => new FormReconcileEdit(new B.Reconcile { ReconcileNum=5,AccountNum=1,DateReconcile=new DateTime(2026,2,28) }));
		}

		[TestMethod]
		public void NewReconcile_AsksForTheFreeEntriesOfItsAccount() {
			_funcAnswer=x => x.StartsWith("/reconciles/Edit?") ? AnswerReconcileEdit(x,false,new List<JsonObject> { MakeEntry(2,2,"2026-02-01",7,0) }) : null;
			Run(() => new FormReconcileEdit(new B.Reconcile { ReconcileNum=AccountingSaves.ReconcileNumNew,AccountNum=1,DateReconcile=DateTime.Today }) { IsNew=true },x => {
				Assert.AreEqual("GET /reconciles/Edit?AccountNum=1&Limit=1000",TakeAsked());
				Assert.AreEqual(1,Get<GridOD>(x,"gridMain").ListGridRows.Count);
			});
			Assert.AreEqual(0,B.JournalEntries.GetForReconcile(1,false,AccountingSaves.ReconcileNumNew).Count);
			Assert.AreEqual("",TakeAsked());
		}
		#endregion Reconciles
	}
}
