// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): Card Transactions and its Settle as FitGallery draws them, filled with fictional transactions (states cards-settle, cards-unreadable, cards-saves, cards-notlisted, cards-all,
// cards-kept of the window, and cardsettle-notknown, cardsettle-payment, cardsettle-todo, cardsettle-refused, cardsettle-since, cardsettle-save, cardsettle-savesince of Settle). Nothing is read from a database or the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace UiRefreshTests {
	public static class CardTransactionsGallery {
		public const string WINDOW="OpenPmsDental.FormCardTransactions";
		public const string WINDOW_SETTLE="OpenPmsDental.FormCardTransactionSettle";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static bool IsState(string window,string state) {
			return (window==WINDOW && state.StartsWith("cards-",StringComparison.Ordinal)) || (window==WINDOW_SETTLE && state.StartsWith("cardsettle-",StringComparison.Ordinal));
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form form=root as Form??root.FindForm()??throw new InvalidOperationException(window+" has no form.");
			CardListNames cardListNames=MakeNames();
			if(state=="cardsettle-since") {
				form.GetType().GetField("_cardSettle",FLAGS)!.SetValue(form,null);
				form.GetType().GetField("_ledgerQuestion",FLAGS)!.SetValue(form,new EnteredSinceQuestion(new EnteredSince(EnteredKind.Payment,71,33),"Rivera, Alex",
					EnteredSinceQuestion.Describe(75,"Check",new DateTime(2026,12,24)),EnteredSinceQuestion.Describe(75,"Check",new DateTime(2026,12,24))));
				form.GetType().GetMethod("Fill",FLAGS)!.Invoke(form,new object[] { new List<Payment>(),(Func<Payment,string>)(x => ""),(Func<Payment,string>)(x => "") });
				return;
			}
			if(state=="cardsettle-save" || state=="cardsettle-savesince") {
				form.GetType().GetField("_cardSettle",FLAGS)!.SetValue(form,null);
				form.GetType().GetField("_ledgerQuestion",FLAGS)!.SetValue(form,new UnfinishedSaveSettle(MakeSaves()[state=="cardsettle-save" ? 0 : 2],cardListNames));
				form.GetType().GetMethod("Fill",FLAGS)!.Invoke(form,new object[] { new List<Payment>(),(Func<Payment,string>)(x => ""),(Func<Payment,string>)(x => "") });
				return;
			}
			if(window==WINDOW_SETTLE) {
				CardRow cardRow=state=="cardsettle-refused" ? new CardRow(MakeKept(true)) : MakeRows().First(x => x.Transaction!=null && (state=="cardsettle-notknown" ? x.Transaction.State=="InDoubt"
					: state=="cardsettle-payment" ? x.Transaction.AccountState=="NeedsPerson" : x.HasReason(CardListText.ReasonRefundAdjustments)));
				CardSettle cardSettle=new CardSettle(cardRow,cardListNames);
				form.GetType().GetField("_cardSettle",FLAGS)!.SetValue(form,cardSettle);
				form.GetType().GetField("_ledgerQuestion",FLAGS)!.SetValue(form,cardSettle);
				List<Payment> listPayments=new List<Payment> { new Payment { PayNum=71,PayDate=new DateTime(2026,12,24),PayAmt=120,PayType=61 },new Payment { PayNum=60,PayDate=new DateTime(2026,11,2),PayAmt=120,PayType=61 } };
				form.GetType().GetMethod("Fill",FLAGS)!.Invoke(form,new object[] { listPayments,(Func<Payment,string>)(x => "Credit Card"),(Func<Payment,string>)(x => "Front1") });
				return;//nothing is chosen, as the window opens
			}
			CardListRead cardListRead=new CardListRead { CountToSettle=state=="cards-kept" ? 5 : state=="cards-saves" ? 8 : 4 };
			List<CardRow> listRows=MakeRows();
			if(state=="cards-unreadable") {
				RecurringChargeInDoubt recurringChargeInDoubt=listRows.Last().Recurring!;
				recurringChargeInDoubt.DetailsUnreadable=true;
				recurringChargeInDoubt.ClinicNum=0;
				recurringChargeInDoubt.Source=null;
				recurringChargeInDoubt.Reference="";
			}
			if(state=="cards-saves") {
				listRows=listRows.Concat(MakeSaves()).OrderByDescending(x => x.DateTimeStarted).ToList();
			}
			if(state=="cards-kept") {
				CardRow cardRowKept=new CardRow(MakeKept(false));
				listRows.Insert(0,cardRowKept);
			}
			cardListRead.ListRows.AddRange(state=="cards-all" ? listRows.Where(x => x.DateTimeStarted.Date==new DateTime(2026,12,24)) : listRows.Where(x => x.IsMarked));
			OpenPmsDental.UI.TabControl tabControl=(OpenPmsDental.UI.TabControl)form.GetType().GetField("tabMain",FLAGS)!.GetValue(form)!;
			tabControl.SelectedIndex=state=="cards-all" ? 1 : 0;
			foreach((string name,string text) in new[] { ("textDateFrom","12/24/2026"),("textDateTo","12/24/2026"),("textPatient","All") }) {
				((Control)form.GetType().GetField(name,FLAGS)!.GetValue(form)!).Text=text;
			}
			form.GetType().GetField("_hasClinics",FLAGS)!.SetValue(form,true);
			form.GetType().GetMethod("FillCombos",FLAGS)!.Invoke(form,null);
			OpenPmsDental.UI.ComboBoxClinicPicker comboClinic=(OpenPmsDental.UI.ComboBoxClinicPicker)form.GetType().GetField("comboClinic",FLAGS)!.GetValue(form)!;
			comboClinic.IsTestModeNoDb=true;
			comboClinic.GetType().GetMethod("FillClinics",FLAGS)!.Invoke(comboClinic,null);
			comboClinic.IsAllSelected=true;
			(CardRowKind kind,long num) key=cardListRead.ListRows[0].Key;
			if(state=="cards-unreadable") {
				key=cardListRead.ListRows.Last().Key;
			}
			if(state=="cards-notlisted") {//opened for a save that the API doesn't list yet
				key=(CardRowKind.LedgerSave,33);
				form.GetType().GetField("_ledgerSaveNumAwaited",FLAGS)!.SetValue(form,33L);
				form.GetType().GetField("_looksLeft",FLAGS)!.SetValue(form,3);
			}
			form.GetType().GetMethod("ShowRead",FLAGS)!.Invoke(form,new object?[] { cardListRead,cardListNames,"",key,state=="cards-kept" });
		}

		public static CardListNames MakeNames() {
			CardListNames cardListNames=new CardListNames { FuncGetUser=x => "Front"+x,FuncGetClinic=x => x==1 ? "North" : "South",ComputerName="DESK-1" };
			foreach((long patNum,string name) in new[] { (1L,"Rivera, Alex"),(2L,"Example, Pat"),(3L,"Sample, Jordan"),(4L,"Doe, Casey") }) {
				cardListNames.DictPatients[patNum]=name;
			}
			cardListNames.FuncGetDef=(x,y) => y==61 ? "Check" : "Courtesy Discount";
			cardListNames.FuncGetEntered=x => EnteredSinceQuestion.Describe(75,"Check",new DateTime(2026,12,24));
			cardListNames.DictPayments[73]=(new DateTime(2026,12,24),120.5);
			cardListNames.DictPayments[74]=(new DateTime(2026,12,24),75);
			cardListNames.DictPayments[71]=(new DateTime(2026,12,24),120);
			cardListNames.DictPayments[72]=(new DateTime(2026,12,24),45);
			cardListNames.DictAdjustments[15]="12/23/2026, Work not performed, "+(-60m).ToString("c");
			return cardListNames;
		}

		private static KeptCardResult MakeKept(bool isRefused) {
			KeptCardResult keptCardResult=new KeptCardResult();
			foreach((string name,object value) in new (string,object)[] { ("CardTransactionNum",19L),("Kind","Sale"),("Source","PayConnect"),("Result","Approved"),("Amount",35m),("Number","77319"),
				("DateTimeAnswered",new DateTime(2026,12,24,10,52,0)),("PatNum",3L),("IsRefused",isRefused),("Reason",isRefused ? "There is no such card transaction." : "") })
			{
				typeof(KeptCardResult).GetProperty(name)!.SetValue(keptCardResult,value);
			}
			return keptCardResult;
		}

		///<summary>Saves of the ledger that stopped: a payment, an adjustment, a payment with another one entered since, a payment plan.</summary>
		public static List<CardRow> MakeSaves() {
			CardRow make(long num,string operation,long patNum,string about,DateTime dateTime,string done,string missing) {
				return new CardRow(JsonSerializer.Deserialize<LedgerSave>(("{'LedgerSaveNum':"+num+",'Operation':'"+operation+"','State':'Stopped','UserNum':2,'ClinicNum':1,'PatNum':"+patNum+",'PatNums':["+patNum
					+"],'DateTimeStarted':'"+new DateTimeOffset(dateTime).ToString("yyyy-MM-ddTHH:mm:sszzz")+"','StepsDone':["+done+"],'StepsMissing':["+missing+"],"+about+"}").Replace('\'','"'))!);
			}
			return new List<CardRow> {
				make(33,"savePayment",2,"'Amount':120.5,'TypeDefNum':61,'RecordDate':'2026-12-24','Resources':['/payments/73']",new DateTime(2026,12,24,15,12,0),"'Payment'","'Splits','Accounting','Entries'"),
				make(32,"createAdjustment",3,"'Amount':-40,'TypeDefNum':62,'RecordDate':'2026-12-24','Resources':['/adjustments/16']",new DateTime(2026,12,24,13,5,0),"'Adjustments'","'Logs','Aging'"),
				make(31,"savePayment",1,"'Amount':75,'TypeDefNum':61,'RecordDate':'2026-12-24','Resources':[],'EnteredSince':'/payments/74'",new DateTime(2026,12,24,11,48,0),"","'Payment','Splits'"),
				make(30,"saveDynamicPayPlan",4,"'RecordDate':'2026-12-23','Resources':['/payplans/8']",new DateTime(2026,12,23,16,30,0),"'PayPlan'","'PayPlanLinks','PayPlanCharges'"),
			};
		}

		public static List<CardRow> MakeRows() {
			CardRow make(long num,long patNum,string kind,string source,string state,string accountState,decimal amount,int hour,int minute,string card,string more) {
				return new CardRow(JsonSerializer.Deserialize<CardTransaction>("{\"CardTransactionNum\":"+num+",\"Reference\":\"OP"+num+"\",\"Kind\":\""+kind+"\",\"Source\":\""+source+"\",\"State\":\""+state
					+"\",\"AccountState\":\""+accountState+"\",\"PatNum\":"+patNum+",\"ClinicNum\":1,\"Amount\":"+amount+",\"UserNum\":1,\"ComputerName\":\"DESK-2\",\"DateTimeStarted\":\""
					+new DateTimeOffset(new DateTime(2026,12,24,hour,minute,0)).ToString("yyyy-MM-ddTHH:mm:sszzz")+"\",\"CardBrand\":\"Visa\",\"CardLast4\":\""+card+"\""+more+"}")!);
			}
			return new List<CardRow> {
				make(24,1,"Sale","PayConnect","InDoubt","Nothing",50,14,41,"1111",",\"TerminalID\":\"T-1\",\"ActionReasons\":[\"InDoubt\"]"),
				make(23,2,"Sale","XServer","Approved","NeedsPerson",120,11,5,"4444",",\"TransactionID\":\"15042617\",\"ActionReasons\":[\"NeedsPerson\"],\"PossiblePayNum\":71"),
				make(22,2,"Sale","PayConnect","Declined","Nothing",45,10,58,"0002",""),
				make(21,3,"Void","EdgeExpressRCM","Approved","Written",60,10,30,"1117",",\"TransactionID\":\"880021\",\"ActionReasons\":[\"RefundAdjustments\"],\"KeptAdjNums\":[15]"),
				make(20,2,"Sale","MeetInTheCloudTerminal","Approved","Written",45,9,12,"4444",",\"AmountApproved\":45,\"PayNum\":72,\"TransactionID\":\"TRN_9\""),
				new CardRow(JsonSerializer.Deserialize<RecurringChargeInDoubt>("{\"RecurringChargeNum\":901,\"CreditCardNum\":8,\"PatNum\":4,\"ClinicNum\":2,\"Source\":\"PaySimple\",\"Reference\":\"RC901\",\"ChargeAmt\":85,"
					+"\"DateTimeCharge\":\""+new DateTimeOffset(new DateTime(2026,12,23,21,0,0)).ToString("yyyy-MM-ddTHH:mm:sszzz")+"\"}")!),
			};
		}
	}
}
