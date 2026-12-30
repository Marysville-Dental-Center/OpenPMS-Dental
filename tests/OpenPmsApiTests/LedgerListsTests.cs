// READS-PAYMENTS, piece P2 (docs/port-notes/READS-PAYMENTS.md): the practice's lists of money, each window read once from a scratch database and once from the stand-in of the API: the same cells; what each asks;
// pages, no answer, and what a list that is not a whole row is never used for. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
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
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class LedgerListsTests {
		private const string CODE="T0142";
		private const string HISTORY="/api/v1/workflow/billingcharges/RecurringChargeHistory";
		private const string ONLINE="/api/v1/payments/Online";
		private const string CARECREDIT="/api/v1/carecredit/responses";
		private const string INVOICE="/api/v1/statements/InvoiceChoices";
		private const string PORTAL="/api/v1/cardtransactions/Portal";
		private const string XCHARGE="/api/v1/xchargetransactions/Differences";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNum;
		private static Patient _patientDora=null!;
		private static Patient _patientEli=null!;
		private static readonly List<RecurringCharge> _listRecurringCharges=new List<RecurringCharge>();
		private static readonly List<Payment> _listPayments=new List<Payment>();
		private static readonly List<CareCreditWebResponse> _listCareCreditWebResponses=new List<CareCreditWebResponse>();
		private static Procedure _procedure=null!;
		private static Adjustment _adjustment=null!;

		#region The practice
		private static Patient AddPatient(string fName,string preferred,Patient? patientHead) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,Preferred=preferred,PatStatus=PatientStatus.Patient,PriProv=_provNum,Birthdate=new DateTime(1985,6,7),HasSuperBilling=true };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			patient.SuperFamily=patientHead?.PatNum??patient.PatNum;
			Crud.PatientCrud.Update(patient);
			return Patients.GetPat(patient.PatNum);
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsLedgerLists").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Cache.Refresh(InvalidType.AllLocal);
			_provNum=Crud.ProviderCrud.Insert(new Provider { Abbr="DocL",LName="Sample",FName="Dana" });
			Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=CODE,Descript="Sample filling",AbbrDesc="Fill",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			Cache.Refresh(InvalidType.AllLocal);
			_patientDora=AddPatient("Dora","Dee",null);
			_patientEli=AddPatient("Eli","",_patientDora);
			_listRecurringCharges.Add(new RecurringCharge { PatNum=_patientDora.PatNum,DateTimeCharge=DateTime.Today.AddDays(-3).AddHours(9),ChargeStatus=RecurringChargeStatus.ChargeDeclined,FamBal=120.5,PayPlanDue=20,
				TotalDue=140.5,RepeatAmt=50,ChargeAmt=50,ErrorMsg="Declined" });
			_listRecurringCharges.Add(new RecurringCharge { PatNum=_patientEli.PatNum,DateTimeCharge=DateTime.Today.AddDays(-2).AddHours(10),ChargeStatus=RecurringChargeStatus.NotYetCharged,FamBal=30,TotalDue=30,RepeatAmt=30,
				ChargeAmt=30,ErrorMsg="" });
			_listRecurringCharges.ForEach(x => x.RecurringChargeNum=Crud.RecurringChargeCrud.Insert(x));
			_listPayments.Add(new Payment { PatNum=_patientDora.PatNum,PayDate=DateTime.Today.AddDays(-4),PayAmt=45.25,PayNote="From the portal",DateEntry=DateTime.Today,PaymentSource=CreditCardSource.XWebPortalLogin,
				ProcessStatus=ProcessStat.OnlinePending });
			_listPayments.Add(new Payment { PatNum=_patientEli.PatNum,PayDate=DateTime.Today.AddDays(-3),PayAmt=12,PayNote="",DateEntry=DateTime.Today,PaymentSource=CreditCardSource.XWebPortalLogin,
				ProcessStatus=ProcessStat.OnlinePending });
			_listPayments.ForEach(x => x.PayNum=Crud.PaymentCrud.Insert(x));
			_listCareCreditWebResponses.Add(new CareCreditWebResponse { PatNum=_patientEli.PatNum,PayNum=_listPayments[1].PayNum,Amount=12,RefNumber="R1",ServiceType=CareCreditServiceType.Prefill,TransType=CareCreditTransType.Purchase,
				ProcessingStatus=CareCreditWebStatus.Completed,DateTimeCompleted=DateTime.Today.AddHours(8),MerchantNumber="M1",LastResponseStr="",WebToken="" });
			_listCareCreditWebResponses.Add(new CareCreditWebResponse { PatNum=_patientDora.PatNum,PayNum=_listPayments[0].PayNum,Amount=45.25,RefNumber="R2",ServiceType=CareCreditServiceType.Prefill,
				TransType=CareCreditTransType.Refund,ProcessingStatus=CareCreditWebStatus.Completed,DateTimeCompleted=DateTime.Today.AddHours(9),MerchantNumber="M1",LastResponseStr="",WebToken="" });
			_listCareCreditWebResponses.Add(new CareCreditWebResponse { PatNum=_patientDora.PatNum,RefNumber="R3",ServiceType=CareCreditServiceType.Batch,ProcessingStatus=CareCreditWebStatus.Pending,
				DateTimePending=DateTime.Today.AddHours(7),MerchantNumber="M1",LastResponseStr="",WebToken="" });
			foreach(CareCreditWebResponse careCreditWebResponse in _listCareCreditWebResponses) {
				careCreditWebResponse.CareCreditWebResponseNum=Crud.CareCreditWebResponseCrud.Insert(careCreditWebResponse);
				careCreditWebResponse.DateTimeEntry=Crud.CareCreditWebResponseCrud.SelectOne(careCreditWebResponse.CareCreditWebResponseNum).DateTimeEntry;
			}
			_procedure=new Procedure { PatNum=_patientDora.PatNum,ProcStatus=ProcStat.C,CodeNum=ProcedureCodes.GetProcCode(CODE).CodeNum,ProcDate=DateTime.Today.AddDays(-6),ProvNum=_provNum,ProcFee=1234.5,UnitQty=1,ToothNum="3" };
			_procedure.ProcNum=Crud.ProcedureCrud.Insert(_procedure);
			_adjustment=new Adjustment { PatNum=_patientEli.PatNum,AdjType=Defs.GetNegativeAdjTypes()[0].DefNum,AdjAmt=-7.5,AdjDate=DateTime.Today.AddDays(-2),ProvNum=_provNum,DateEntry=DateTime.Today };
			_adjustment.AdjNum=Crud.AdjustmentCrud.Insert(_adjustment);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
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
		}
		#endregion The practice

		#region The answers
		private static DateTimeOffset? ToApi(DateTime dateTime) {
			return dateTime.Year<1880 ? (DateTimeOffset?)null : new DateTimeOffset(dateTime);
		}

		private static Patient GetPatient(long patNum) {
			return patNum==_patientDora.PatNum ? _patientDora : _patientEli;
		}

		private static PatientNames GetNames(long patNum) {
			Patient patient=GetPatient(patNum);
			return new PatientNames { PatNum=patNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred };
		}

		private static JsonObject Finish(JsonObject jsonObject) {
			jsonObject["TotalCount"]=(int)jsonObject["Count"]!;
			jsonObject["Offset"]=0;
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patientDora.PatNum,_patientEli.PatNum) };
			return jsonObject;
		}

		private static JsonObject MakeHistory(Dictionary<string,string> dictQuery,int countPage=1000) {
			return Finish(ListsPractice.MakePage(dictQuery,_listRecurringCharges.Select(x => {
				Patient patient=GetPatient(x.PatNum);
				return ScreenPractice.ToNode(new WorkflowRecurringChargeHistoryRow { RecurringChargeNum=x.RecurringChargeNum,PatNum=x.PatNum,DateTimeCharge=ToApi(x.DateTimeCharge),ChargeStatus=x.ChargeStatus.ToString(),
					FamBal=(decimal)x.FamBal,PayPlanDue=(decimal)x.PayPlanDue,TotalDue=(decimal)x.TotalDue,RepeatAmt=(decimal)x.RepeatAmt,ChargeAmt=(decimal)x.ChargeAmt,ErrorMsg=x.ErrorMsg,
					PatientName=new WorkflowPatientName { LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred } });
			}).ToList(),countPage));
		}

		private static JsonObject MakeOnline(Dictionary<string,string> dictQuery) {
			return Finish(ListsPractice.MakePage(dictQuery,_listPayments.Select(x => ScreenPractice.ToNode(new OnlinePayment { PayNum=x.PayNum,PatNum=x.PatNum,PayDate=DateOnly.FromDateTime(x.PayDate),PayAmt=(decimal)x.PayAmt,
				PayNote=x.PayNote,PaymentSource=x.PaymentSource.ToString(),ProcessStatus=x.ProcessStatus.ToString(),PatientName=GetNames(x.PatNum) })).ToList()));
		}

		private static JsonObject MakeCareCredit(Dictionary<string,string> dictQuery) {
			IEnumerable<CareCreditWebResponse> enumerableRows=dictQuery["View"]=="Approved" ? _listCareCreditWebResponses.Take(2) : dictQuery["View"]=="BatchScreens" ? _listCareCreditWebResponses.Skip(2)
				: new List<CareCreditWebResponse>();
			return Finish(ListsPractice.MakePage(dictQuery,enumerableRows.Select(x => {
				Patient patient=GetPatient(x.PatNum);
				return ScreenPractice.ToNode(new SystemCareCreditResponseRow { CareCreditWebResponseNum=x.CareCreditWebResponseNum,PatNum=x.PatNum,PayNum=x.PayNum,Amount=(decimal)x.Amount,RefNumber=x.RefNumber,
					ServiceType=x.ServiceType.ToString(),TransType=x.TransType.ToString(),ProcessingStatus=x.ProcessingStatus.ToString(),DateTimeEntry=ToApi(x.DateTimeEntry),DateTimePending=ToApi(x.DateTimePending),
					DateTimeCompleted=ToApi(x.DateTimeCompleted),MerchantNumber=x.MerchantNumber,
					PatientName=new SystemPatientName { LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred } });
			}).ToList()));
		}

		private static JsonObject MakeInvoice(Dictionary<string,string> dictQuery) {
			JsonObject jsonObject=Finish(ListsPractice.MakePage(dictQuery,new List<JsonObject> {
				ScreenPractice.ToNode(new InvoiceChoice { Type="Adjustment",AdjNum=_adjustment.AdjNum,AdjType=_adjustment.AdjType,Date=DateOnly.FromDateTime(_adjustment.AdjDate),PatNum=_adjustment.PatNum,ProvNum=_provNum,
					Amount=(decimal)_adjustment.AdjAmt }),
				ScreenPractice.ToNode(new InvoiceChoice { Type="Procedure",ProcNum=_procedure.ProcNum,CodeNum=_procedure.CodeNum,ToothNum="3",Date=DateOnly.FromDateTime(_procedure.ProcDate),PatNum=_procedure.PatNum,ProvNum=_provNum,
					Amount=(decimal)_procedure.ProcFee }) }));
			jsonObject["Patients"]=ScreenPractice.ToArray(new[] { _patientDora,_patientEli }.Select(x => ScreenPractice.ToNode(GetNames(x.PatNum))));
			return jsonObject;
		}
		#endregion The answers

		#region The rig
		///<summary>The program with one of the two ways to read.</summary>
		private sealed class Rig:IDisposable {
			public readonly LedgerApiKit? Kit;
			public readonly ListsPractice Practice=null!;
			private readonly ApiEventStream? _apiEventStream;

			public Rig(bool isApi) {
				ScratchDb.Connect(_dbName);
				Userod userod=Userods.GetFirstOrDefault(x => !x.IsHidden);
				if(isApi) {
					Kit=new LedgerApiKit(userod);
					Practice=new ListsPractice(Kit.Server);
					Practice.DictLists[HISTORY]=x => MakeHistory(x);
					Practice.DictLists[ONLINE]=MakeOnline;
					Practice.DictLists[CARECREDIT]=MakeCareCredit;
					Practice.DictLists[INVOICE]=MakeInvoice;
					Practice.DictLists[CARDS]=x => MakeCards(Kit,x);
					Practice.PathInSaves=CARDS;
					Kit.ServeCards();
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Ledger && !ListsPractice.IsFromDatabase;
				}
				Security.CurUser=userod;
			}

			///<summary>Method, operation's path and filters of what was sent, and forgets them.</summary>
			public string TakeAsked() {
				string asked=string.Join("\n",Kit!.Server.GetRequests().Select(x => (x.Method=="GET" ? "" : x.Method+" ")+Uri.UnescapeDataString(x.PathAndQuery).Substring("/api/v1".Length)));
				Kit.Server.ClearRequests();
				return asked;
			}

			public void Dispose() {
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				Kit?.Dispose();
			}
		}

		///<summary>Of the thread of the window under test.</summary>
		[ThreadStatic]
		private static Form? _formOpen;

		private static IEnumerable<string> ListNotices(Control control) {
			return (control is ScreenNoticePanel ? new[] { control.Text } : new string[0]).Concat(control.Controls.Cast<Control>().SelectMany(ListNotices)).Where(x => x!="");
		}

		private static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what+(_formOpen==null ? "" : ". The window says: "+string.Join(" | ",ListNotices(_formOpen))));
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static void Pump(int ms=300) {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static List<string> InWindow<T>(Func<T> funcMake,string methodLoad,Action<T> action) where T:Form {
			List<string> listSeen=new List<string>();
			return WindowRig.Run(() => {
				using T form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				_formOpen=form;
				try {
					WindowRig.Call(form,methodLoad);
					action(form);
				}
				catch(Exception ex) when(listSeen.Count>0) {
					throw new AssertFailedException(ex.Message+"\nThe messages before that: "+string.Join(" | ",listSeen),ex);
				}
			},x => {
				string text=string.Join(" ",x.Controls.Cast<Control>().Select(y => y.Text));
				listSeen.Add(text);
				DialogResult dialogResult=text.Contains("Delete payment plan?") ? DialogResult.OK : text.Contains("is negative. Continue?") || text.Contains("Close the window all the same?") ? DialogResult.No : DialogResult.None;
				if(dialogResult==DialogResult.None) {
					return false;
				}
				x.GetType().GetMethod("Answer",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)!.Invoke(x,new object[] { dialogResult });
				return true;
			});
		}

		private static List<string> GetRows(GridOD grid) {
			return grid.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))).ToList();
		}

		private static string ToDate(DateTime date) {
			return date.ToString("yyyy-MM-dd");
		}

		///<summary>The rows of the grids of the same window, as it opens, read from the database and from the API; they are the same. Returns them, and what the API was asked.</summary>
		private static (List<string> listRows,string asked) Compare<T>(Func<T> funcMake,string methodLoad,params string[] arrayGrids) where T:Form {
			List<string>[] arrayRows=new List<string>[2];
			string asked="";
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				List<string> listMessages=InWindow(funcMake,methodLoad,form => {
					List<GridOD> listGrids=arrayGrids.Select(x => WindowRig.Get<GridOD>(form,x)).ToList();
					if(i==1) {
						WaitUntil(() => listGrids.All(x => x.ListGridRows.Count>0),"the lists");
						asked=rig.TakeAsked();
					}
					arrayRows[i]=listGrids.SelectMany(GetRows).ToList();
				});
				Assert.AreEqual("",string.Join("\n",listMessages));
			}
			CollectionAssert.AreEqual(arrayRows[0],arrayRows[1],"Database:\n"+string.Join("\n",arrayRows[0])+"\nAPI:\n"+string.Join("\n",arrayRows[1]));
			return (arrayRows[1],asked);
		}
		#endregion The rig

		#region The same in both ways to read
		[TestMethod]
		public void OnlinePayments_AreTheSame_InOneCall() {
			(List<string> listRows,string asked)=Compare(() => new FormOnlinePayments(),"FormPendingOnlinePayments_Load","gridMain");
			Assert.AreEqual(2,listRows.Count);
			StringAssert.StartsWith(listRows[0],"Sampleton, Dora|","Without the preferred name, as before.");
			StringAssert.StartsWith(asked,"/payments/Online?DateFrom="+ToDate(DateTime.Today.AddDays(-30))+"&DateTo=");
			Assert.IsFalse(asked.Contains('\n'),asked);
		}

		[TestMethod]
		public void CareCreditTransactions_AreTheSame_EachGridWithItsList() {
			(List<string> listRows,string asked)=Compare(() => new FormCareCreditTransactions(),"FormCareCreditTransactions_Load","gridMain","gridQSBatchTrans");
			Assert.AreEqual(3,listRows.Count);
			StringAssert.StartsWith(listRows[0],"Sampleton, 'Dee' Dora|45.25|");
			StringAssert.StartsWith(listRows[1],"Sampleton, Eli|12.00|");
			CollectionAssert.AreEquivalent(new[] { "Approved","BatchErrors","BatchScreens" },asked.Split('\n').Select(x => x.Split("View=")[1].Split('&')[0]).ToArray(),asked);
		}

		[TestMethod]
		public void TheEntriesForAnInvoice_AreTheSame_AndGivenBackAsBefore() {
			(List<string> listRows,string asked)=Compare(() => new FormInvoiceItemSelect(_patientDora.SuperFamily),"FormInvoiceItemSelect_Load","_gridMain");
			Assert.AreEqual(2,listRows.Count);
			StringAssert.EndsWith(listRows[1],"|Sample filling|1234.50");
			Assert.AreEqual("/statements/InvoiceChoices?SuperFamily="+_patientDora.SuperFamily,asked);
			string WriteTable(DataTable table) => string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join("|",table.Columns.Cast<DataColumn>().Select(y => y.ColumnName+"="+x[y]))));
			string database;
			using(new Rig(isApi:false)) {
				database=WriteTable(Patients.GetSuperFamProcAdjustsPPCharges(_patientDora.SuperFamily));
			}
			using Rig rig=new Rig(isApi:true);
			Assert.AreEqual(database,WriteTable(LedgerLists.ReadInvoiceChoices(_patientDora.SuperFamily)));
		}
		#endregion The same in both ways to read

		#region What the windows ask
		[TestMethod]
		public void AListOfSeveralPages_IsReadWhole_EachRowOnce() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[HISTORY]=x => MakeHistory(x,countPage:1);
			InWindow(() => new FormRecurringChargesHistory(),"FormRecurringChargesHistory_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==2,"the list");
				Assert.AreEqual(2,GetRows(grid).Distinct().Count());
				StringAssert.EndsWith(rig.TakeAsked(),"&Offset=1");
			});
		}

		[TestMethod]
		public void WithoutAnAnswer_TheListSaysSo_AndTheEntriesForAnInvoiceToo() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[HISTORY]=x => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["ChargeStatus"]="Unheard" }),["Count"]=1 };
			rig.Practice.DictLists[INVOICE]=x => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["Type"]="Unheard" }),["TotalCount"]=1,["Patients"]=new JsonArray() };
			InWindow(() => new FormRecurringChargesHistory(),"FormRecurringChargesHistory_Load",form => {
				WaitUntil(() => WindowRig.Get<ApiListWindow<RecurringChargeHistoryData>>(form,"_apiListWindow").State==ScreenLoadState.Failed,"the word that there is none");
				Assert.AreEqual(0,WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count);
			});
			InWindow(() => new FormInvoiceItemSelect(_patientDora.SuperFamily),"FormInvoiceItemSelect_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"_gridMain");
				WaitUntil(() => grid.Parent!.Controls.OfType<ScreenNoticePanel>().Any(x => x.Kind==ScreenLoadNoticeKind.Failed),"the word that there is none");
				Assert.AreEqual(0,grid.ListGridRows.Count);
			});
		}

		///<summary>Which clinics, days and patient are asked for; a list of the portal has the columns of the program's own, a declined one, a return and a deleted payment included.</summary>
		[TestMethod]
		public void ThePortalsPayments_HaveTheProgramsColumns() {
			using Rig rig=new Rig(isApi:true);
			PortalPayment Make(long number,string processor,string type,Action<PortalPayment> action) {
				PortalPayment portalPayment=new PortalPayment { Number=number,Processor=processor,Type=type,PatNum=_patientDora.PatNum,PatientName=GetNames(_patientDora.PatNum),DateTime=ToApi(DateTime.Today.AddHours(8)),Amount=20,
					CardNumberMasked="XXXXXXXXXXXX2222",CardExpiration=new DateOnly(2030,12,1),TransactionID="X"+number,PayNum=_listPayments[0].PayNum,PaymentExists=true,CanVoid=true,PayDate=new DateOnly(2026,1,2),PayAmt=3 };
				action(portalPayment);
				return portalPayment;
			}
			rig.Practice.DictLists[PORTAL]=x => Finish(ListsPractice.MakePage(x,new[] { Make(1,"XWeb","Payment",_ => { }),Make(1,"PayConnect","Payment",y => { y.CardNumberMasked=null;y.ClinicNum=5; }),
				Make(2,"XWeb","Payment",y => { y.IsDeclined=true;y.CanVoid=false; }),Make(3,"PayConnect","Return",y => { y.CanVoid=false;y.PaymentExists=false;y.PayDate=null;y.PayAmt=null; }) }.Select(y => ScreenPractice.ToNode(y)).ToList()));
			DataTable table=LedgerLists.ReadPortalPayments(new CardListFilter { DateTo=DateTime.Today,PatNum=_patientDora.PatNum });
			Assert.AreEqual("/cardtransactions/Portal?DateFrom=1880-01-01&DateTo="+ToDate(DateTime.Today)+"&PatNum="+_patientDora.PatNum,rig.TakeAsked());
			List<CardRow> listRows=table.Rows.Cast<DataRow>().Select(x => new CardRow(x)).ToList();
			CardListNames cardListNames=new CardListNames();
			Assert.AreEqual("Sampleton, Dora|20.00|X-Web|2222|Approved\nSampleton, Dora|20.00|PayConnect||Approved\nSampleton, Dora|20.00|X-Web|2222|Declined\nSampleton, Dora|20.00|PayConnect|2222|Approved",
				string.Join("\n",listRows.Select(x => string.Join("|",CardListText.GetPatient(x,cardListNames),CardListText.GetAmount(x),CardListText.GetCompanyName(x),CardListText.GetCard(x),CardListText.GetStatus(x)))));
			CollectionAssert.AreEqual(new[] { true,true,false,false },table.Rows.Cast<DataRow>().Select(PortalPaymentL.CanVoid).ToArray());
			Assert.AreEqual(4,listRows.Select(x => x.Key).Distinct().Count());
			Assert.AreEqual("Deleted",CardListText.GetPayment(listRows[3],cardListNames));
			cardListNames=CardListNames.Read(listRows,new CardListRead());
			Assert.AreEqual(new DateTime(2026,1,2).ToShortDateString()+", 3.00|Deleted",CardListText.GetPayment(listRows[0],cardListNames)+"|"+CardListText.GetPayment(listRows[3],cardListNames),"The answer's, not the database's.");
			Assert.AreEqual(DateTime.Today.AddHours(8),listRows[0].DateTimeStarted);
			Assert.AreEqual("12/30",table.Rows[0]["ExpDate"]);
			Assert.AreEqual("0,5",string.Join(",",table.Rows.Cast<DataRow>().Take(2).Select(x => x["ClinicNum"])),"A void goes by the row.");
			Assert.AreEqual("XXXXXXXXXXXX2222|CC Not Saved",table.Rows[0]["MaskedAcctNum"]+"|"+table.Rows[1]["MaskedAcctNum"],"The words of the program's own list.");
		}

		///<summary>With the names of the answer nothing is looked up; a payment that the answer does not have was deleted.</summary>
		[TestMethod]
		public void CardTransactions_TheNamesComeWithTheList() {
			using Rig rig=new Rig(isApi:true);
			CardListRead cardListRead=new CardListRead();
			cardListRead.ListRows.Add(new CardRow(new CardTransaction { CardTransactionNum=1,PatNum=_patientDora.PatNum,PayNum=_listPayments[0].PayNum }));
			cardListRead.ListRows.Add(new CardRow(new CardTransaction { CardTransactionNum=2,PatNum=_patientEli.PatNum,PayNum=_listPayments[1].PayNum }));
			cardListRead.ListPatients.Add(new PatientNames { PatNum=_patientDora.PatNum,LName="Answer",FName="From" });
			cardListRead.ListPayments.Add(new CardTransactionListPaymentsItem { PayNum=_listPayments[0].PayNum,PayDate=new DateOnly(2026,1,2),PayAmt=3 });
			CardListNames cardListNames=CardListNames.Read(cardListRead.ListRows,cardListRead);
			Assert.AreEqual("Answer, From|"+new DateTime(2026,1,2).ToShortDateString()+", 3.00",CardListText.GetPatient(cardListRead.ListRows[0],cardListNames)+"|"+CardListText.GetPayment(cardListRead.ListRows[0],cardListNames));
			Assert.AreEqual("|Deleted",CardListText.GetPatient(cardListRead.ListRows[1],cardListNames)+"|"+CardListText.GetPayment(cardListRead.ListRows[1],cardListNames));
			cardListNames=CardListNames.Read(cardListRead.ListRows);
			Assert.AreEqual("Sampleton, Eli",CardListText.GetPatient(cardListRead.ListRows[1],cardListNames),"From the database without them.");
		}

		[TestMethod]
		public void XChargeReconcile_TheReportsHaveTheirColumns() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[XCHARGE]=x => ScreenPractice.ToNode(new XChargeDifferences { Patients=new List<PatientNames> { GetNames(_patientDora.PatNum) },
				Rows=x["Parts"]!="Rows" ? null : new List<XChargeRow> { new XChargeRow { XChargeTransactionNum=1,TransactionDateTime=ToApi(DateTime.Today.AddHours(8)),TransType="CCPurchase",PatNum=null,Amount=5,BatchTotal=9 } },
				Payments=x["Parts"]!="Payments" ? null : _listPayments.Take(1).Select(y => new XChargePayment { PayNum=y.PayNum,PatNum=y.PatNum,DateEntry=DateOnly.FromDateTime(y.DateEntry),PayDate=DateOnly.FromDateTime(y.PayDate),
					PayAmt=(decimal)y.PayAmt }).ToList() });
			XChargeDifferences xChargeDifferences=LedgerLists.ReadXCharge("Rows",DateTime.Today.AddDays(-1),DateTime.Today);
			Assert.AreEqual("/xchargetransactions/Differences?DateFrom="+ToDate(DateTime.Today.AddDays(-1))+"&DateTo="+ToDate(DateTime.Today)+"&Parts=Rows",rig.TakeAsked());
			string GetColumns(DataTable table) => string.Join(",",table.Columns.Cast<DataColumn>().Select(x => x.ColumnName));
			DataTable tableRows=LedgerLists.MakeXChargeRows(xChargeDifferences.Rows);
			Assert.AreEqual("TransactionDateTime,TransType,ClerkID,ItemNum,PatNum,CreditCardNum,Expiration,Result,Amount",GetColumns(tableRows));
			Assert.AreEqual(5d,tableRows.Rows[0]["Amount"]);
			xChargeDifferences=LedgerLists.ReadXCharge("Payments",DateTime.Today.AddDays(-1),DateTime.Today);
			DataTable tablePayments=LedgerLists.MakeXChargePayments(xChargeDifferences.Payments,xChargeDifferences.Patients,isCounted:true);
			Assert.AreEqual("Count,PatNum,LName,FName,DateEntry,PayDate,PayNote,PayAmt",GetColumns(tablePayments));
			Assert.AreEqual("1|Sampleton|Dora|45.25",string.Join("|",new[] { "Count","LName","FName","PayAmt" }.Select(x => tablePayments.Rows[0][x])));
			Assert.AreEqual(GetColumns(XChargeTransactions.GetMissingXTransTable(DateTime.Today,DateTime.Today)),GetColumns(LedgerLists.MakeXChargePayments(null,new List<PatientNames>(),isCounted:false)));
		}
		#endregion What the windows ask
	}
}
