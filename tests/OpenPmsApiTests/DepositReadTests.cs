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
			_clinicSouth=new B.Clinic { Description="South clinic",Abbr="South",ItemOrder=1 };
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
				JsonObject jsonObject=new JsonObject { ["BankAccountInfo"]="Example Bank 555" };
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
				},"one clinic","134.00");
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
	}
}
