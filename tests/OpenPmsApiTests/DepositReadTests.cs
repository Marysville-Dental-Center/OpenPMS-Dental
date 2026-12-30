// READS-INSPAY (docs/port-notes/READS-INSPAY.md): the list of deposits, Edit Deposit Slip for a stored and a new deposit, and the slip that is printed, read through the OpenPMS API, with a scratch database and a
// stand-in of the API over the same rows: they look the same, read from either; the calls that each costs; what is marked after Refresh; and what is said when something changes elsewhere. And Insurance Payment
// Fix, which is one call. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DepositReadTests {
		private static readonly DateTime _date=new DateTime(2026,11,20);
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static B.Clinic _clinicNorth=null!;
		private static B.Clinic _clinicSouth=null!;
		private static long _defNumCheck;
		private static long _defNumIns;
		///<summary>Of two clinics, with an accounting transaction.</summary>
		private static long _depositBoth;
		private static long _depositNorth;
		///<summary>Without a payment.</summary>
		private static long _depositEmpty;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsDeposits").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			Fill();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			B.Api.PracticeClock.FuncGetPracticeTimeOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				B.LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ClaimWindowRig.UsePracticeTime();
		}

		private static B.Patient AddPatient(string fName) {
			B.Patient patient=new B.Patient { LName="Sampleton",FName=fName,MiddleI="Q",PatStatus=B.PatientStatus.Patient,PriProv=B.Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,
				BillingType=B.Defs.GetDefsForCategory(B.DefCat.BillingTypes,true)[0].DefNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private static void AddPayment(B.Patient patient,int days,double amount,long clinicNum,long depositNum,long payType=0) {
			Crud.PaymentCrud.Insert(new B.Payment { PatNum=patient.PatNum,PayDate=_date.AddDays(days),PayAmt=amount,PayType=payType==0 ? _defNumCheck : payType,CheckNum="20"+days,BankBranch="98-1",ClinicNum=clinicNum,
				DepositNum=depositNum,DateEntry=_date });
		}

		private static void AddInsPayment(int days,double amount,long clinicNum,long depositNum,bool isPartial=false) {
			Crud.ClaimPaymentCrud.Insert(new B.ClaimPayment { CheckDate=_date.AddDays(days),CheckAmt=amount,CheckNum="30"+days,BankBranch="98-2",CarrierName="Fictional Dental",PayType=_defNumIns,ClinicNum=clinicNum,
				DepositNum=depositNum,IsPartial=isPartial });
		}

		private static long AddDeposit(int days,double amount,string batch) {
			return Crud.DepositCrud.Insert(new B.Deposit { DateDeposit=_date.AddDays(days),Amount=amount,Batch=batch,BankAccountInfo="Example Bank 555",Memo="Sample memo" });
		}

		private static void Fill() {
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyNoClinics,false);
			B.Prefs.UpdateStringNoCache(B.PrefName.PracticeBankNumber,"Example Bank 555");
			B.Prefs.UpdateStringNoCache(B.PrefName.DateDepositsStarted,"2026-11-01");
			_clinicNorth=new B.Clinic { Description="North clinic",Abbr="North",ItemOrder=0 };
			_clinicNorth.ClinicNum=Crud.ClinicCrud.Insert(_clinicNorth);
			_clinicSouth=new B.Clinic { Description="South clinic",Abbr="South",ItemOrder=1,BankNumber="Example Bank 557" };
			_clinicSouth.ClinicNum=Crud.ClinicCrud.Insert(_clinicSouth);
			_defNumCheck=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.PaymentTypes,ItemName="Sample check",ItemValue="",ItemOrder=80 });
			long defNumNotOnSlip=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.PaymentTypes,ItemName="Not on slips",ItemValue="N",ItemOrder=81 });
			_defNumIns=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.InsurancePaymentType,ItemName="Sample insurance check",ItemValue="",ItemOrder=80 });
			B.Cache.Refresh(B.InvalidType.AllLocal);
			B.Patient anna=AddPatient("Anna");
			B.Patient ben=AddPatient("Ben");
			_depositBoth=AddDeposit(-3,170,"B1");
			AddPayment(anna,-5,50,_clinicNorth.ClinicNum,_depositBoth);
			AddPayment(ben,-6,20,_clinicNorth.ClinicNum,_depositBoth);
			AddInsPayment(-4,100,_clinicSouth.ClinicNum,_depositBoth);
			_depositNorth=AddDeposit(-2,35.5,"B2");
			AddPayment(anna,-2,35.5,_clinicNorth.ClinicNum,_depositNorth);
			AddPayment(ben,-1,12,0,AddDeposit(-1,12,"B3"));
			_depositEmpty=AddDeposit(-7,0,"B0");
			//On no deposit
			AddPayment(anna,1,61,_clinicNorth.ClinicNum,0);
			AddPayment(ben,2,62,_clinicSouth.ClinicNum,0);
			AddPayment(ben,3,63,0,0);
			AddPayment(ben,3,64,0,0,defNumNotOnSlip);
			AddPayment(ben,-60,65,0,0);//before the day the window begins with
			AddInsPayment(1,71,_clinicNorth.ClinicNum,0);
			AddInsPayment(2,72,_clinicSouth.ClinicNum,0);
			AddInsPayment(2,73,_clinicSouth.ClinicNum,0,isPartial:true);
			AddInsPayment(2,0,_clinicSouth.ClinicNum,0);
			long accountNum=Crud.AccountCrud.Insert(new B.Account { Description="Sample checking",AcctType=B.AccountType.Asset,BankNumber="" });
			long accountNumIncome=Crud.AccountCrud.Insert(new B.Account { Description="Sample income",AcctType=B.AccountType.Income,BankNumber="" });
			long transactionNum=Crud.TransactionCrud.Insert(new B.Transaction { DepositNum=_depositBoth });
			Crud.JournalEntryCrud.Insert(new B.JournalEntry { TransactionNum=transactionNum,AccountNum=accountNum,DateDisplayed=_date.AddDays(-3),DebitAmt=170,Memo="",Splits="",CheckNumber="" });
			Crud.JournalEntryCrud.Insert(new B.JournalEntry { TransactionNum=transactionNum,AccountNum=accountNumIncome,DateDisplayed=_date.AddDays(-3),CreditAmt=170,Memo="",Splits="",CheckNumber="" });
			B.Cache.Refresh(B.InvalidType.AllLocal);
		}
		#endregion The practice

		#region The stand-in
		///<summary>getDepositList, getDepositWhole and getNewDepositEdit over the rows that the database had when it was told last.</summary>
		private sealed class DepositPractice:ScreenPractice {
			private readonly object _lockFacts=new object();
			private List<B.Deposit> _listDeposits=new List<B.Deposit>();
			private List<B.Payment> _listPayments=new List<B.Payment>();
			private List<B.ClaimPayment> _listClaimPayments=new List<B.ClaimPayment>();
			private List<B.Patient> _listPatients=new List<B.Patient>();
			private List<B.Transaction> _listTransactions=new List<B.Transaction>();
			private List<B.JournalEntry> _listJournalEntries=new List<B.JournalEntry>();
			private Dictionary<long,string> _dictItemValues=new Dictionary<long,string>();
			public volatile int PageSize=1000;
			public volatile ManualResetEventSlim? HoldOlder;
			public volatile string PartMissing="";
			///<summary>DepositNum: its QuickBooksOnlineState in the list.</summary>
			public Dictionary<long,string> DictQuickBooksStates { get; }=new Dictionary<long,string>();
			public volatile string BankAccountInfo="Example Bank 555";

			public DepositPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
				Give();
			}

			public void Give() {
				lock(_lockFacts) {
					_listDeposits=Crud.DepositCrud.SelectMany("SELECT * FROM deposit ORDER BY DateDeposit,DepositNum");
					_listPayments=Crud.PaymentCrud.SelectMany("SELECT * FROM payment ORDER BY PayDate,PayNum");
					_listClaimPayments=Crud.ClaimPaymentCrud.SelectMany("SELECT * FROM claimpayment ORDER BY CheckDate,ClaimPaymentNum");
					_listPatients=Crud.PatientCrud.SelectMany("SELECT * FROM patient ORDER BY PatNum");
					_listTransactions=Crud.TransactionCrud.SelectMany("SELECT * FROM transaction");
					_listJournalEntries=Crud.JournalEntryCrud.SelectMany("SELECT * FROM journalentry WHERE DebitAmt!=0");
					_dictItemValues=Crud.DefCrud.SelectMany("SELECT * FROM definition").ToDictionary(x => x.DefNum,x => x.ItemValue);
				}
			}

			protected override bool IsOfScreen(string path) {
				return path.StartsWith("/api/v1/deposits/",StringComparison.Ordinal);
			}

			///<summary>Somebody changes a deposit on another computer. In the stand-in only: the database stays as it is.</summary>
			public void ChangeDeposit(long depositNum,Action<B.Deposit> action) {
				lock(_lockFacts) {
					action(_listDeposits.Find(x => x.DepositNum==depositNum)!);
				}
				Change();
			}

			///<summary>As ChangeDeposit, for the patient payment of this amount.</summary>
			public void ChangePayment(double amount,Action<B.Payment> action) {
				lock(_lockFacts) {
					action(_listPayments.Find(x => x.PayAmt==amount)!);
				}
				Change();
			}

			private List<TPayment> FindSent<TPayment>(JsonObject body,string member,string key,List<TPayment> listAll,Func<TPayment,long> funcGetNum) {
				return body[member]!.AsArray().Select(x => listAll.Find(y => funcGetNum(y)==(long)x![key]!)!).ToList();
			}

			///<summary>saveDeposit over the same rows, by the specification: refused with 412 when the deposit was changed since it was read, and with 409 when a payment is on another deposit or has another amount by
			///now. Returns the bodies that came.</summary>
			public List<JsonObject> ServeSaves(FakeSetupListsApi fakeSetupListsApi) {
				List<JsonObject> listBodies=new List<JsonObject>();
				fakeSetupListsApi.Serve(ApiOperations.SaveDeposit,call => {
					listBodies.Add(call.Body);
					JsonObject jsonObject;
					lock(_lockFacts) {
						B.Deposit? deposit=call.Body["DepositNum"]==null ? null : _listDeposits.Find(x => x.DepositNum==(long)call.Body["DepositNum"]!);
						if(deposit==null) {
							List<B.Payment> listPayments=FindSent(call.Body,"Payments","PayNum",_listPayments,x => x.PayNum);
							List<B.ClaimPayment> listClaimPayments=FindSent(call.Body,"ClaimPayments","ClaimPaymentNum",_listClaimPayments,x => x.ClaimPaymentNum);
							if(listPayments.Exists(x => x.DepositNum!=0) || listClaimPayments.Exists(x => x.DepositNum!=0)) {
								throw new FakeSetupListsApi.Refusal(409,"already_deposited","A payment is on another deposit.",x => {
									x["detail"]="1 patient payment is already attached to another deposit.";
									x["payments"]=new JsonObject { ["PayNums"]=new JsonArray(listPayments.Where(y => y.DepositNum!=0).Select(y => (JsonNode)y.PayNum).ToArray()),["ClaimPaymentNums"]=new JsonArray() };
								});
							}
							if(call.Body["Payments"]!.AsArray().Where((x,i) => (decimal)x!["PayAmt"]!!=(decimal)listPayments[i].PayAmt).Any()) {
								throw new FakeSetupListsApi.Refusal(409,"payments_changed","A payment was changed.",x => {
									x["detail"]="1 payment was changed meanwhile.";
									x["payments"]=new JsonObject { ["PayNums"]=new JsonArray(listPayments.Where((y,i) => (decimal)call.Body["Payments"]![i]!["PayAmt"]! !=(decimal)y.PayAmt).Select(y => (JsonNode)y.PayNum).ToArray()),
										["ClaimPaymentNums"]=new JsonArray() };
								});
							}
							deposit=new B.Deposit { DepositNum=_listDeposits.Max(x => x.DepositNum)+1,Amount=listPayments.Sum(x => x.PayAmt)+listClaimPayments.Sum(x => x.CheckAmt) };
							_listDeposits.Add(deposit);
							listPayments.ForEach(x => x.DepositNum=deposit.DepositNum);
							listClaimPayments.ForEach(x => x.DepositNum=deposit.DepositNum);
						}
						deposit.DateDeposit=DateTime.ParseExact((string)call.Body["DateDeposit"]!,"yyyy-MM-dd",CultureInfo.InvariantCulture);
						deposit.BankAccountInfo=(string)call.Body["BankAccountInfo"]!;
						deposit.Memo=(string)call.Body["Memo"]!;
						deposit.Batch=(string)call.Body["Batch"]!;
						jsonObject=MakeWhole(deposit.DepositNum)!;
					}
					Change();
					jsonObject["LedgerSaveNum"]=1;
					return jsonObject;
				},call => {
					if(call.Body["DepositNum"]==null) {
						return "";
					}
					string path="/deposits/"+call.Body["DepositNum"]+"/Whole";
					lock(_lockFacts) {
						fakeSetupListsApi.Documents[path]=MakeWhole((long)call.Body["DepositNum"]!)!;
					}
					return path;
				});
				return listBodies;
			}

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				if(dictQuery.ContainsKey("ItemsBefore")) {
					HoldOlder?.Wait(TimeSpan.FromSeconds(20));
				}
				JsonObject? jsonObject;
				lock(_lockFacts) {
					jsonObject=path.EndsWith("/List",StringComparison.Ordinal) ? MakeList(dictQuery) : path.EndsWith("/NewEdit",StringComparison.Ordinal) ? MakeNew(dictQuery)
						: MakeWhole(long.Parse(path.Split('/')[4],CultureInfo.InvariantCulture));
				}
				if(jsonObject!=null && PartMissing!="") {
					jsonObject.Remove(PartMissing);
				}
				return jsonObject;
			}

			private static string? ToDate(DateTime dateTime) {
				return dateTime.Year<1880 ? null : dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}

			private static List<long>? ReadNums(Dictionary<string,string> dictQuery,string name) {
				return dictQuery.TryGetValue(name,out string? value) ? value.Split(',').Select(x => long.Parse(x,CultureInfo.InvariantCulture)).ToList() : null;
			}

			private JsonObject MakeList(Dictionary<string,string> dictQuery) {
				List<long>? listClinicNums=ReadNums(dictQuery,"ClinicNums");
				List<JsonObject> listItems=new List<JsonObject>();
				foreach(B.Deposit deposit in _listDeposits) {
					List<long> listClinicNumsOfDeposit=_listPayments.Where(x => x.DepositNum==deposit.DepositNum).Select(x => x.ClinicNum)
						.Concat(_listClaimPayments.Where(x => x.DepositNum==deposit.DepositNum).Select(x => x.ClinicNum)).Distinct().OrderBy(x => x).ToList();
					long transactionNum=_listTransactions.Find(x => x.DepositNum==deposit.DepositNum)?.TransactionNum??0;
					if((listClinicNums!=null && listClinicNumsOfDeposit.Count>0 && !listClinicNumsOfDeposit.Intersect(listClinicNums).Any()) || (dictQuery.ContainsKey("Unattached") && transactionNum!=0)
						|| (dictQuery.TryGetValue("ItemsBefore",out string? before) && string.CompareOrdinal(ToDate(deposit.DateDeposit),before)>=0))
					{
						continue;
					}
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.Deposit>(),deposit);
					jsonObject["ClinicNums"]=new JsonArray(listClinicNumsOfDeposit.Select(x => (JsonNode)x).ToArray());
					jsonObject["TransactionNum"]=transactionNum==0 ? (long?)null : transactionNum;
					jsonObject["IsDraft"]=false;
					if(DictQuickBooksStates.TryGetValue(deposit.DepositNum,out string? state)) {
						jsonObject["QuickBooksOnlineState"]=state;
					}
					listItems.Add(jsonObject);
				}
				List<JsonObject> listPage=listItems.Skip(Math.Max(0,listItems.Count-PageSize)).ToList();//each day has one deposit here
				return new JsonObject { ["Items"]=ToArray(listPage),["ItemsNext"]=listPage.Count==listItems.Count ? null : (string?)listPage[0]["DateDeposit"] };
			}

			private void AddPayments(JsonObject jsonObject,List<B.Payment> listPayments,List<B.ClaimPayment> listClaimPayments) {
				jsonObject["Payments"]=ToArray(listPayments.Select(x => new JsonObject { ["PayNum"]=x.PayNum,["PayAmt"]=(decimal)x.PayAmt,["PatNum"]=x.PatNum,["PayDate"]=ToDate(x.PayDate),["PayType"]=x.PayType,
					["CheckNum"]=x.CheckNum,["BankBranch"]=x.BankBranch,["ClinicNum"]=x.ClinicNum==0 ? (long?)null : x.ClinicNum }));
				jsonObject["ClaimPayments"]=ToArray(listClaimPayments.Select(x => new JsonObject { ["ClaimPaymentNum"]=x.ClaimPaymentNum,["CheckAmt"]=(decimal)x.CheckAmt,["CheckDate"]=ToDate(x.CheckDate),
					["CarrierName"]=x.CarrierName,["PayType"]=x.PayType,["CheckNum"]=x.CheckNum,["BankBranch"]=x.BankBranch,["ClinicNum"]=x.ClinicNum==0 ? (long?)null : x.ClinicNum }));
				List<B.Patient> listPatients=_listPatients.FindAll(x => listPayments.Exists(y => y.PatNum==x.PatNum));
				jsonObject["People"]=ToArray(listPatients.Select(x => new JsonObject { ["PatNum"]=x.PatNum,["LName"]=x.LName,["FName"]=x.FName,["MiddleI"]=x.MiddleI,["Preferred"]=x.Preferred }));
				jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(listPatients.Select(x => (JsonNode)x.PatNum).ToArray()) };
			}

			private JsonObject? MakeWhole(long depositNum) {
				B.Deposit? deposit=_listDeposits.Find(x => x.DepositNum==depositNum);
				if(deposit==null) {
					return null;
				}
				B.Transaction? transaction=_listTransactions.Find(x => x.DepositNum==depositNum);
				B.JournalEntry? journalEntry=transaction==null ? null : _listJournalEntries.Find(x => x.TransactionNum==transaction.TransactionNum);
				JsonObject jsonObject=new JsonObject { ["Deposit"]=ApiRowValues.ToJson(ApiRowTables.Get<B.Deposit>(),deposit),["IsDraft"]=false,["TransactionNum"]=transaction?.TransactionNum,
					["AccountNum"]=journalEntry?.AccountNum,["AccountingDate"]=journalEntry==null ? null : ToDate(journalEntry.DateDisplayed),["AccountingAmt"]=journalEntry==null ? (decimal?)null : (decimal)journalEntry.DebitAmt,
					["DeleteRefusal"]=null };
				AddPayments(jsonObject,_listPayments.FindAll(x => x.DepositNum==depositNum),_listClaimPayments.FindAll(x => x.DepositNum==depositNum));
				return jsonObject;
			}

			private JsonObject MakeNew(Dictionary<string,string> dictQuery) {
				DateTime dateFrom=DateTime.ParseExact(dictQuery["DateFrom"],"yyyy-MM-dd",CultureInfo.InvariantCulture);
				List<long>? listClinicNums=ReadNums(dictQuery,"ClinicNum");
				List<long>? listPayTypes=ReadNums(dictQuery,"PayTypes");
				List<long>? listInsPayTypes=ReadNums(dictQuery,"InsPayTypes");
				bool IsOnSlips(long payType) => _dictItemValues.GetValueOrDefault(payType,"")=="";
				JsonObject jsonObject=new JsonObject { ["BankAccountInfo"]=listClinicNums==null ? BankAccountInfo : listClinicNums[0]==_clinicSouth.ClinicNum ? _clinicSouth.BankNumber : "" };
				AddPayments(jsonObject,
					_listPayments.FindAll(x => x.DepositNum==0 && x.PayDate>=dateFrom && IsOnSlips(x.PayType) && listClinicNums?.Contains(x.ClinicNum)!=false && listPayTypes?.Contains(x.PayType)!=false),
					_listClaimPayments.FindAll(x => x.DepositNum==0 && x.CheckDate>=dateFrom && IsOnSlips(x.PayType) && !x.IsPartial && x.CheckAmt!=0 && listClinicNums?.Contains(x.ClinicNum)!=false
						&& listInsPayTypes?.Contains(x.PayType)!=false));
				return jsonObject;
			}
		}

		private sealed class Rig:ClaimWindowRig {
			public DepositPractice? Practice;

			public Rig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					Route(x => Practice=new DepositPractice(x));
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Ledger;
				}
				SignIn();
			}

			///<summary>As in a release with the area: what is read and what is saved go through the API. Returns the bodies of the saves.</summary>
			public List<JsonObject> RouteSaves() {
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger;
				return Practice!.ServeSaves(Kit!.Lists);
			}

			///<summary>Clicks Save. Returns whether it saved, and wrote nothing and asked nothing of the database itself.</summary>
			public bool ClickSave() {
				WindowShown!.DialogResult=DialogResult.None;
				List<string> listCommands=Listen(() => WindowRig.Call(WindowShown,"butSave_Click"));
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
				return WindowShown.DialogResult==DialogResult.OK;
			}

			public new ScreenNoticePanel Notice => WindowRig.Get<ScreenNoticePanel>(WindowRig.Get<object>(WindowShown!,"_readsNotice"),"_screenNoticePanel");
			public GridOD Get(string name) => WindowRig.Get<GridOD>(WindowShown!,name);

			public void Open(Form form) {
				ShowAway(form);
			}

			public void ShowList(Action<FormDeposits> action,bool isSelectionMode=false) {
				FormDeposits formDeposits=new FormDeposits { IsSelectionMode=isSelectionMode };
				Open(formDeposits);
				WaitList();
				Kit?.Server.ClearRequests();
				action(formDeposits);
				WindowRig.Call(formDeposits,"ComboClinics_SelectionChangeCommitted");
				WaitList();
			}

			private void WaitList() {
				if(IsApi) {
					WaitUntil(() => !WindowRig.Get<bool>(WindowRig.Get<object>(WindowShown!,"_readsPagedGrid"),"_isAskedFor"),"the list");
				}
				Pump(100);
			}

			public void ShowDeposit(long depositNum) {
				Open(new FormDepositEdit(IsApi ? new B.Deposit { DepositNum=depositNum } : B.Deposits.GetOne(depositNum)));
				if(IsApi) {
					WaitUntil(() => WindowRig.Get<bool>(WindowShown!,"_isFilled"),"the deposit");
				}
				Pump(100);
			}

			public void ShowNew() {
				B.Prefs.UpdateStringNoCache(B.PrefName.DateDepositsStarted,"2026-11-01");//Refresh saves the day it was asked for
				B.Cache.Refresh(B.InvalidType.Prefs);
				Open(new FormDepositEdit(new B.Deposit { DateDeposit=_date,BankAccountInfo="Example Bank 555" }) { IsNew=true });
				WaitNew();
			}

			public void WaitNew() {
				if(IsApi) {
					WaitUntil(() => !WindowRig.Get<bool>(WindowShown!,"_isAskedFor"),"the payments");
				}
				Pump(100);
			}

			public static List<string> AmountsOf(GridOD gridOD,bool isSelected=false) {
				return Enumerable.Range(0,gridOD.ListGridRows.Count).Where(x => !isSelected || gridOD.SelectedIndices.Contains(x)).Select(x => gridOD.ListGridRows[x].Cells[5].Text).ToList();
			}
		}
		#endregion The stand-in

		private static void AssertSame(Action<Rig> action,string what,params string[] arrayTexts) {
			List<(string text,Bitmap bitmap)> listShown=new List<(string,Bitmap)>();
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				action(rig);
				rig.Draw().Dispose();//the first picture of a process can differ from its own second one
				listShown.Add((rig.GetText(),rig.Draw()));
			}
			Assert.AreEqual(listShown[0].text,listShown[1].text,what);
			Assert.AreEqual("",ClaimWindowRig.Compare(listShown[0].bitmap,listShown[1].bitmap),what);
			foreach(string text in arrayTexts) {
				StringAssert.Contains(listShown[1].text,text);
			}
			listShown.ForEach(x => x.bitmap.Dispose());
		}

		#region The list
		///<summary>A deposit without a payment is always there: from the database it was not with clinics, so nobody could open or delete it.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void TheList_LooksTheSame_ButForADepositWithoutPayments_AndIsOneCall() {
			WindowRig.Run(() => {
				List<string>[] arrayRows=new[] { new List<string>(),new List<string>() };
				List<string> listCalls=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					foreach(bool isSelectionMode in new[] { false,true }) {
						using Rig rig=new Rig(isApi);
						rig.ShowList(x => WindowRig.Get<ComboBoxClinicPicker>(x,"comboClinics").IsAllSelected=true,isSelectionMode);
						GridOD gridOD=rig.Get("grid");
						arrayRows[isApi ? 1 : 0].Add(string.Join("\n",gridOD.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text)))));
						if(isApi) {
							listCalls.AddRange(rig.TakeCalls());
						}
					}
				}
				string empty=_date.AddDays(-7).ToShortDateString()+"|0.00| \n";
				Assert.AreEqual(empty+arrayRows[0][0],arrayRows[1][0]);
				Assert.AreEqual(empty+arrayRows[0][1],arrayRows[1][1]);
				Assert.AreEqual(3,arrayRows[0][0].Split('\n').Length);
				Assert.AreEqual(2,arrayRows[0][1].Split('\n').Length,"One has an accounting transaction.");
				StringAssert.Contains(arrayRows[1][0],"170.00| (2)");
				StringAssert.Contains(arrayRows[1][0],"12.00| (None)");
				CollectionAssert.AreEqual(new[] { "GET /deposits/List","GET /deposits/List?Unattached=true" },listCalls);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheList_OfOneClinic_AndInPages() {
			WindowRig.Run(() => {
				using(Rig rig=new Rig(isApi:true)) {
					rig.ShowList(x => WindowRig.Get<ComboBoxClinicPicker>(x,"comboClinics").ClinicNumSelected=_clinicSouth.ClinicNum);
					CollectionAssert.AreEqual(new[] { "GET /deposits/List?ClinicNums="+_clinicSouth.ClinicNum },rig.TakeCalls());
					CollectionAssert.AreEqual(new[] { "0.00","170.00" },rig.Get("grid").ListGridRows.Select(x => x.Cells[1].Text).ToList());
				}
				using Rig rigPages=new Rig(isApi:true);
				using ManualResetEventSlim holdOlder=new ManualResetEventSlim();
				rigPages.Practice!.PageSize=2;
				rigPages.Practice.HoldOlder=holdOlder;
				rigPages.ShowList(x => WindowRig.Get<ComboBoxClinicPicker>(x,"comboClinics").IsAllSelected=true);
				GridOD gridOD=rigPages.Get("grid");
				Assert.AreEqual(2,gridOD.ListGridRows.Count);
				StringAssert.EndsWith(gridOD.Title,"the older ones are still loading");
				gridOD.SetSelected(0);
				holdOlder.Set();
				rigPages.WaitUntil(() => gridOD.ListGridRows.Count==4,"all");
				CollectionAssert.AreEqual(new[] { 2 },gridOD.SelectedIndices);
				Assert.IsFalse(gridOD.Title.Contains("loading",StringComparison.Ordinal));
			});
		}

		///<summary>A deposit whose send to QuickBooks Online has to be checked can be found without opening each. Without one the column isn't there; a state of a later version counts as in doubt.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheList_SaysWhichDepositHasToBeCheckedInQuickBooks() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				void ShowAll() => rig.ShowList(x => WindowRig.Get<ComboBoxClinicPicker>(x,"comboClinics").IsAllSelected=true);
				ShowAll();
				GridOD gridOD=rig.Get("grid");
				Assert.AreNotEqual("QuickBooks",gridOD.Columns[gridOD.Columns.Count-1].Heading);
				List<B.Deposit> listDeposits=WindowRig.Get<List<B.Deposit>>(rig.WindowShown!,"_listDeposits");
				rig.Practice!.DictQuickBooksStates[listDeposits[0].DepositNum]="InDoubt";
				rig.Practice.DictQuickBooksStates[listDeposits[1].DepositNum]="Sending";
				rig.Practice.DictQuickBooksStates[listDeposits[2].DepositNum]="SomethingNew";
				ShowAll();
				gridOD=rig.Get("grid");
				Assert.AreEqual("QuickBooks",gridOD.Columns[gridOD.Columns.Count-1].Heading);
				Assert.AreEqual("Check QBO,Sending,Check QBO,",string.Join(",",gridOD.ListGridRows.Take(4).Select(x => x.Cells.Last().Text)));
			});
		}
		#endregion The list

		#region A deposit
		[TestMethod]
		[Timeout(240000)]
		public void ADeposit_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				AssertSame(x => x.ShowDeposit(_depositBoth),"with a transaction","Sampleton, Ben Q","Fictional Dental","Sample insurance check","$170.00","Example Bank 555","Sample memo");
				AssertSame(x => x.ShowDeposit(_depositNorth),"without","35.50");
				AssertSame(x => x.ShowDeposit(_depositEmpty),"without payments","B0");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADeposit_IsOneCall_AndSoIsItsSlip() {
			WindowRig.Run(() => {
				using(Rig rigFirst=new Rig(isApi:true)) {
					rigFirst.ShowDeposit(_depositBoth);//what is read once per start is read
				}
				List<string> listFields=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					rig.Kit?.Server.ClearRequests();
					List<string> listCommands=ClaimWindowRig.Listen(() => rig.ShowDeposit(_depositBoth));
					if(isApi) {
						Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
						CollectionAssert.AreEqual(new[] { "GET /deposits/"+_depositBoth+"/Whole" },rig.TakeCalls());
					}
					System.Reflection.MethodInfo methodInfo=typeof(FormDepositEdit).GetMethod("CreateAndFillSheet",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
					B.Sheet sheet=(B.Sheet)methodInfo.Invoke(rig.WindowShown,null)!;
					listFields.Add(string.Join("\n",sheet.SheetFields.Select(x => x.FieldName+"="+x.FieldValue)));
					if(isApi) {
						CollectionAssert.AreEqual(new[] { "GET /deposits/"+_depositBoth+"/Whole" },rig.TakeCalls());
					}
				}
				Assert.AreEqual(listFields[0],listFields[1]);
				StringAssert.Contains(listFields[1],"Sampleton, Ben Q");
				StringAssert.Contains(listFields[1],"Fictional Dental");
			});
		}

		///<summary>What is typed is the user's. A payment that somebody takes off the deposit leaves the list.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADeposit_ThatChangesElsewhere_KeepsWhatIsTyped() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.ShowDeposit(_depositNorth);
				Control textMemo=WindowRig.Get<Control>(rig.WindowShown!,"textMemo");
				textMemo.Text="Typed here";
				B.DataCore.NonQ("UPDATE payment SET DepositNum=0 WHERE DepositNum="+_depositNorth);
				try {
					rig.Practice!.Give();
				}
				finally {
					B.DataCore.NonQ("UPDATE payment SET DepositNum="+_depositNorth+" WHERE PayAmt=35.5");
				}
				rig.Practice.Change();
				WindowRig.Get<ApiScreen<DepositQuestion,DepositData>>(rig.WindowShown!,"_apiScreenDeposit").Ask(new DepositQuestion(_depositNorth),isAnew:true);
				rig.WaitUntil(() => rig.Get("gridPat").ListGridRows.Count==0,"the payment gone");
				Assert.AreEqual("Typed here",textMemo.Text);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADeposit_ThatIsGone_OrCannotBeRead_IsSaid() {
			List<string> listMessages=WindowRig.Run(() => {
				using(Rig rig=new Rig(isApi:true)) {
					rig.Practice!.PartMissing="People";
					rig.Open(new FormDepositEdit(new B.Deposit { DepositNum=_depositNorth }));
					rig.WaitUntil(() => rig.Notice.Text.StartsWith("The deposit cannot be shown now.",StringComparison.Ordinal),"the reason");
					Assert.IsFalse(WindowRig.Get<Control>(rig.WindowShown!,"butSave").Enabled);
					rig.Practice.PartMissing="";
					rig.WaitUntil(() => WindowRig.Get<bool>(rig.WindowShown!,"_isFilled"),"the deposit");
					Assert.IsTrue(WindowRig.Get<Control>(rig.WindowShown!,"butSave").Enabled);
				}
				using(Rig rig=new Rig(isApi:true)) {
					rig.Open(new FormDepositEdit(new B.Deposit { DepositNum=987654321 }));
					rig.WaitUntil(() => !rig.WindowShown!.Visible,"closed");
				}
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"The deposit does not exist any more.");
		}
		#endregion A deposit

		#region A new deposit
		[TestMethod]
		[Timeout(240000)]
		public void ANewDeposit_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				AssertSame(x => x.ShowNew(),"all","61.00","62.00","63.00","71.00","72.00","329.00");
				AssertSame(x => {
					x.ShowNew();
					WindowRig.Get<ComboBoxClinicPicker>(x.WindowShown!,"comboClinic").ClinicNumSelected=_clinicSouth.ClinicNum;
					WindowRig.Get<Control>(x.WindowShown!,"textDateStart").Text=_date.AddDays(2).ToShortDateString();
					WindowRig.Call(x.WindowShown!,"butRefresh_Click");
					x.WaitNew();
				},"one clinic","134.00","Example Bank 557");
			});
		}

		///<summary>No patient payment type is chosen: the question for the insurance payments alone would bring the patient payments of every type.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void ANewDeposit_WithoutPatientPaymentTypes_HasInsurancePaymentsOnly() {
			WindowRig.Run(() => AssertSame(x => {
				x.ShowNew();
				WindowRig.Get<OpenPmsDental.UI.ListBox>(x.WindowShown!,"listPayType").ClearSelected();
				WindowRig.Call(x.WindowShown!,"butRefresh_Click");
				x.WaitNew();
				Assert.AreEqual(0,x.Get("gridPat").ListGridRows.Count);
				CollectionAssert.AreEqual(new[] { "71.00","72.00" },Rig.AmountsOf(x.Get("gridIns")));
			},"insurance only"));
		}

		///<summary>The marks are the user's: a payment that is entered meanwhile is only said, and Refresh brings it marked and leaves out what was not marked.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANewDeposit_WhenAPaymentIsEnteredMeanwhile_SaysSo_AndRefreshKeepsTheMarks() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.TakeCalls();
				rig.ShowNew();
				Assert.AreEqual(1,rig.TakeCalls().Count);
				GridOD gridPat=rig.Get("gridPat");
				string title=gridPat.Title;
				gridPat.SetSelected(1,false);
				B.DataCore.NonQ("UPDATE payment SET DepositNum=0 WHERE DepositNum="+_depositNorth);
				try {
					rig.Practice!.Give();
				}
				finally {
					B.DataCore.NonQ("UPDATE payment SET DepositNum="+_depositNorth+" WHERE PayAmt=35.5");
				}
				rig.Practice.Change();
				ApiScreen<NewDepositQuestion,NewDepositData> apiScreen=WindowRig.Get<ApiScreen<NewDepositQuestion,NewDepositData>>(rig.WindowShown!,"_apiScreenNew");
				apiScreen.Ask(apiScreen.Question!,isAnew:true);
				rig.WaitUntil(() => gridPat.Title==title+" - changed meanwhile, click Refresh","said");
				Assert.IsFalse(rig.Get("gridIns").Title.Contains("changed",StringComparison.Ordinal));
				CollectionAssert.AreEqual(new[] { "61.00","62.00","63.00" },Rig.AmountsOf(gridPat));
				CollectionAssert.AreEqual(new[] { "61.00","63.00" },Rig.AmountsOf(gridPat,isSelected:true));
				WindowRig.Call(rig.WindowShown!,"butRefresh_Click");
				rig.WaitNew();
				Assert.AreEqual(title,gridPat.Title);
				CollectionAssert.AreEqual(new[] { "35.50","61.00","62.00","63.00" },Rig.AmountsOf(gridPat));
				CollectionAssert.AreEqual(new[] { "35.50","61.00","63.00" },Rig.AmountsOf(gridPat,isSelected:true));
				Assert.IsTrue(WindowRig.Get<Control>(rig.WindowShown!,"butSave").Enabled);
			});
		}
		#endregion A new deposit

		#region Saved through the API too
		[TestMethod]
		[Timeout(180000)]
		public void ADeposit_IsSaved_WithoutAQuestionToTheDatabase() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				List<JsonObject> listBodies=rig.RouteSaves();
				rig.ShowDeposit(_depositBoth);
				rig.TakeCalls();
				WindowRig.Get<Control>(rig.WindowShown!,"textMemo").Text="Saved here";
				Assert.IsTrue(rig.ClickSave());
				CollectionAssert.AreEqual(new[] { "GET /deposits/"+_depositBoth+"/Whole","POST /deposits/Save" },rig.TakeCalls());
				Assert.AreEqual(_depositBoth,(long)listBodies.Single()["DepositNum"]!);
				Assert.AreEqual("Saved here",(string?)listBodies[0]["Memo"]);
				Assert.AreEqual("Example Bank 555",(string?)listBodies[0]["BankAccountInfo"]);
				Assert.IsFalse(listBodies[0].ContainsKey("Payments") || listBodies[0].ContainsKey("ClaimPayments"),"What is on a finished deposit is never sent.");
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>412. Changed by somebody before Save was clicked: it is seen when the deposit is read for its version, and not sent. Changed between that and the save: the API refuses it. What somebody else changed in
		///the same way, or on the payments alone, is no conflict of this window.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADeposit_ThatWasChangedElsewhere_IsNotSavedOverIt() {
			List<string> listMessages=WindowRig.Run(() => {
				foreach(bool isBeforeTheClick in new[] { true,false }) {
					using Rig rig=new Rig(isApi:true);
					List<JsonObject> listBodies=rig.RouteSaves();
					rig.ShowDeposit(_depositBoth);
					rig.TakeCalls();
					Control textMemo=WindowRig.Get<Control>(rig.WindowShown!,"textMemo");
					textMemo.Text="Typed here";
					void ChangeElsewhere() => rig.Practice!.ChangeDeposit(_depositBoth,x => x.Batch="B1 elsewhere");
					if(isBeforeTheClick) {
						ChangeElsewhere();
					}
					else {
						rig.Kit!.Lists.ActionBeforeWrite=ChangeElsewhere;
					}
					Assert.IsFalse(rig.ClickSave());
					Assert.AreEqual(isBeforeTheClick ? 0 : 1,rig.TakeCalls().Count(x => x.StartsWith("POST ",StringComparison.Ordinal)));
					Assert.AreEqual(0,listBodies.Count,"Nothing was saved.");
					Assert.AreEqual("Typed here",textMemo.Text);
					Assert.IsTrue(WindowRig.Get<Control>(rig.WindowShown!,"butSave").Enabled);
				}
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			foreach(string message in listMessages) {
				StringAssert.Contains(message,"deposit");
				StringAssert.Contains(message,"changed on another computer");
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void ANewDeposit_IsSaved_WithWhatIsMarked_InOneCall() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				List<JsonObject> listBodies=rig.RouteSaves();
				rig.ShowNew();
				rig.TakeCalls();
				rig.Get("gridPat").SetSelected(1,false);
				Assert.IsTrue(rig.ClickSave());
				CollectionAssert.AreEqual(new[] { "POST /deposits/Save" },rig.TakeCalls());
				Assert.IsFalse(listBodies.Single().ContainsKey("DepositNum") || listBodies[0].ContainsKey("IsDraft"));
				CollectionAssert.AreEqual(new[] { 61m,63m },listBodies[0]["Payments"]!.AsArray().Select(x => (decimal)x!["PayAmt"]!).ToList());
				CollectionAssert.AreEqual(new[] { 71m,72m },listBodies[0]["ClaimPayments"]!.AsArray().Select(x => (decimal)x!["CheckAmt"]!).ToList());
				B.Deposit deposit=WindowRig.Get<B.Deposit>(rig.WindowShown!,"_depositCur");
				Assert.AreEqual(267,deposit.Amount,"As it is stored.");
				Assert.AreNotEqual(0,deposit.DepositNum);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>409. The window reads nothing before it saves, so the API says that somebody else has a payment, or changed one. The marks stay, and Refresh and Save go on from there.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANewDeposit_WhosePaymentsSomebodyElseHas_IsRefused_AndGoesOnAfterRefresh() {
			List<string> listNamed=new List<string>();//the two payments, as the list shows them
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				List<JsonObject> listBodies=rig.RouteSaves();
				rig.ShowNew();
				rig.TakeCalls();
				GridOD gridPat=rig.Get("gridPat");
				List<string> GetMarked() => gridPat.ListGridRows.Where(x => x.ColorBackG.ToArgb()==UiTheme.WarningSubtle.ToArgb()).Select(x => x.Cells[5].Text).ToList();
				rig.Practice!.ChangePayment(61,x => x.DepositNum=_depositNorth);
				Assert.IsFalse(rig.ClickSave());
				CollectionAssert.AreEqual(new[] { "61.00" },GetMarked());
				foreach(int i in new[] { 0,1 }) {
					listNamed.Add(string.Join(", ",new[] { 0,1,5 }.Select(x => gridPat.ListGridRows[i].Cells[x].Text)));
				}
				rig.Practice.ChangePayment(61,x => x.DepositNum=0);
				rig.Practice.ChangePayment(62,x => x.PayAmt=62.5);
				Assert.IsFalse(rig.ClickSave());
				CollectionAssert.AreEqual(new[] { "62.00" },GetMarked(),"Only what this refusal is about.");
				CollectionAssert.AreEqual(new[] { "POST /deposits/Save","POST /deposits/Save" },rig.TakeCalls());
				CollectionAssert.AreEqual(new[] { "61.00","62.00","63.00" },Rig.AmountsOf(gridPat,isSelected:true));
				Assert.AreEqual(0,WindowRig.Get<B.Deposit>(rig.WindowShown!,"_depositCur").DepositNum,"There is none yet.");
				WindowRig.Call(rig.WindowShown!,"butRefresh_Click");
				rig.WaitNew();
				CollectionAssert.AreEqual(new[] { "61.00","62.50","63.00" },Rig.AmountsOf(gridPat,isSelected:true));
				Assert.AreEqual(0,GetMarked().Count);
				Assert.IsTrue(rig.ClickSave());
				CollectionAssert.AreEqual(new[] { 61m,62.5m,63m },listBodies.Last()["Payments"]!.AsArray().Select(x => (decimal)x!["PayAmt"]!).ToList());
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"These payments are on another deposit already:\r\n"+listNamed[0]+"\r\n\r\n");
			StringAssert.Contains(listMessages[1],"These payments were changed or deleted meanwhile:\r\n"+listNamed[1]+"\r\n\r\n");
		}

		///<summary>A payment of an old practice can name a patient who is not there any more: it is shown without a name, as from the database, and keeps nobody from the deposit.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APayment_WhosePatientIsGone_IsShownWithoutAName() {
			Crud.PaymentCrud.Insert(new B.Payment { PatNum=987654321,PayDate=_date.AddDays(1),PayAmt=66,PayType=_defNumCheck,CheckNum="2099",BankBranch="98-1",DateEntry=_date });
			try {
				WindowRig.Run(() => AssertSame(x => x.ShowNew(),"a patient who is gone","66.00","2099"));
			}
			finally {
				B.DataCore.NonQ("DELETE FROM payment WHERE PatNum=987654321");
			}
		}
		#endregion Saved through the API too

		#region The bank account that is saved
		///<summary>Made up. It passes as a card's number, and nobody on this computer knows that it is the practice's: the lists in memory are without it.</summary>
		private const string BANK="4111111111111111";

		///<summary>Presses Save, which goes to the API too, and gives what it sent.</summary>
		private static JsonObject Save(Rig rig) {
			List<JsonObject> listBodies=rig.RouteSaves();
			Assert.IsTrue(rig.ClickSave());
			return listBodies.Single();
		}

		[TestMethod]
		[Timeout(180000)]
		public void AStoredDeposit_WhoseMemoOrDateIsChanged_KeepsItsBankNumber() {
			B.DataCore.NonQ("UPDATE deposit SET BankAccountInfo='"+BANK+"' WHERE DepositNum="+_depositNorth);
			try {
				List<string> listMessages=WindowRig.Run(() => {
					foreach((string control,string text,string expected) in new[] { ("textMemo","Wednesday","Wednesday"),("textDate",_date.ToShortDateString(),"Sample memo") }) {
						using Rig rig=new Rig(isApi:true);
						using BankNumbersLeftOut bankNumbersLeftOut=new BankNumbersLeftOut();
						rig.ShowDeposit(_depositNorth);
						Assert.AreEqual(BANK,WindowRig.Get<Control>(rig.WindowShown!,"textBankAccountInfo").Text);
						WindowRig.Get<Control>(rig.WindowShown!,control).Text=text;
						JsonObject body=Save(rig);
						Assert.AreEqual(BANK+"|"+expected,body["BankAccountInfo"]+"|"+body["Memo"],control);
					}
				});
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			}
			finally {
				B.DataCore.NonQ("UPDATE deposit SET BankAccountInfo='Example Bank 555' WHERE DepositNum="+_depositNorth);
			}
		}

		///<summary>With no type chosen nothing is asked for: the empty lists can be used, though the answer to the question before was still on its way.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANewDeposit_WithNoTypeChosenWhileItLoads_IsNotCovered() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.ShowNew();
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				rig.Practice!.HoldReads=holdReads;
				WindowRig.Call(rig.WindowShown!,"FillGrids");
				rig.Practice.Change();
				WindowRig.Get<Control>(rig.WindowShown!,"textDateStart").Text="11/02/2026";
				WindowRig.Call(rig.WindowShown!,"FillGrids");
				rig.WaitUntil(() => rig.Notice.Visible,"another question, which covers the lists");
				Assert.IsFalse(rig.Get("gridPat").Enabled);
				foreach(string name in new[] { "listPayType","listInsPayType" }) {
					WindowRig.Get<OpenPmsDental.UI.ListBox>(rig.WindowShown!,name).SetAll(false);
				}
				WindowRig.Call(rig.WindowShown!,"FillGrids");
				rig.Pump(400);
				Assert.IsFalse(rig.Notice.Visible,rig.Notice.Text);
				Assert.IsTrue(rig.Get("gridPat").Enabled);
				Assert.AreEqual(0,rig.Get("gridPat").ListGridRows.Count+rig.Get("gridIns").ListGridRows.Count);
				holdReads.Set();
			});
		}

		///<summary>The number comes with the payments, when the window opens and with Refresh, and is sent as it came. A card's number that somebody types is masked.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANewDeposit_HasTheBankNumberOfTheAnswer() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				using BankNumbersLeftOut bankNumbersLeftOut=new BankNumbersLeftOut();
				rig.Practice!.BankAccountInfo="Example Bank 556";
				B.Prefs.UpdateStringNoCache(B.PrefName.DateDepositsStarted,"2026-11-01");
				rig.Open(new FormDepositEdit(new B.Deposit { DateDeposit=_date }) { IsNew=true });
				rig.WaitNew();
				Control textBankAccountInfo=WindowRig.Get<Control>(rig.WindowShown!,"textBankAccountInfo");
				Assert.AreEqual("Example Bank 556",textBankAccountInfo.Text);
				rig.Practice.BankAccountInfo=BANK;
				WindowRig.Call(rig.WindowShown!,"butRefresh_Click");
				rig.WaitNew();
				Assert.AreEqual(BANK,textBankAccountInfo.Text);
				WindowRig.Get<Control>(rig.WindowShown!,"textMemo").Text="Card 5555555555554444";
				JsonObject body=Save(rig);
				Assert.AreEqual(BANK+"|Card XXXXXXXXXXXX4444",body["BankAccountInfo"]+"|"+body["Memo"]);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}
		#endregion The bank account that is saved
	}
}
