// The payments of a front desk, one scene after the other (docs/specs/complete-run.md): splits that the program makes, several family members, a payment plan, unearned money, an amount and a split changed, a payment
// deleted, an adjustment and a refund. Each is held against the kit's own rows, its audit lines are kept, and it is opened again from the Account. No card is used.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using WindowChecksTests;
using WindowChecksTests.InProc;

namespace ApiTrialTests.Windows {
	public sealed partial class WindowCrawl {
		///<summary>Among the run's words: these scenes, before anything else.</summary>
		public const string PAYMENTS="PaymentScenes";
		private const string PAYMENT="FormPayment";
		private const string NOTE_OWN="Scene own splits";
		private const string NOTE_FAMILY="Scene family";
		private const string NOTE_PLAN="Scene plan";
		private const string NOTE_PREPAID="Scene prepaid";
		private const string NOTE_UNEARNED="Scene unearned";
		private const string NOTE_ADJUSTMENT="Scene adjustment";
		private const string NOTE_REFUND="Scene refund";

		private void RunPaymentScenes() {
			foreach((string name,Action action) in new (string name,Action action)[] {
				("1 a payment whose splits the program makes",PayOwnSplits),
				("2 a payment over several family members",PayFamily),
				("3 a payment with a payment plan",PayPlanCharge),
				("3a a prepayment",Prepay),
				("3b unearned money, with the question about the plan",AllocateUnearned),
				("4 a payment's amount and split changed, then deleted",ChangeAndDelete),
				("5 an adjustment",Adjust),
				("5b a refund",Refund),
			}) {
				if(IsTimeUp || _crawlJournal.Lines.Any(x => x.Window==PAYMENTS && x.Key==name+": begins")) {
					continue;//a process that ended in one goes on with the next
				}
				TellScene(name+": begins","","");
				long logNum=ToNum(SomebodyElse.Ask(_folder,SomebodyElse.AUDIT_NEWEST,0));
				ChoosePatient();
				PressMain("module:Account");
				action();
				CloseAll();
				TellScene(name+": audit lines","",SomebodyElse.Ask(_folder,SomebodyElse.AUDIT,logNum));
			}
		}

		#region The scenes
		private void PayOwnSplits() {
			IntPtr hwnd=OpenNewPayment("30.00");
			FillPayment(hwnd,NOTE_OWN,"30.00");
			SavePayment(hwnd,NOTE_OWN);
			CheckAgain(NOTE_OWN);
		}

		///<summary>The run's own patient may owe nothing. False when the kit has nobody of that kind.</summary>
		private bool ChooseWhoOwes(string who,string note) {
			long patNum=ToNum(SomebodyElse.Ask(_folder,who,0));
			TellScene(note+": patient","one who owes",patNum==0 ? "none in the kit" : "patient "+patNum);
			if(patNum==0) {
				return false;
			}
			ChoosePatient(patNum);
			PressMain("module:Account");
			return true;
		}

		private void PayFamily() {
			if(!ChooseWhoOwes(SomebodyElse.FAMILY_OWING,NOTE_FAMILY)) {
				return;
			}
			IntPtr hwnd=OpenNewPayment("30.00");
			string chosen=hwnd==IntPtr.Zero ? "no window" : Ask(() => ChooseCharges(hwnd,listEntries => listEntries.GroupBy(x => x.entry.PatNum).Select(x => x.First().row).Take(3).ToList()));//one charge of each member
			TellScene(NOTE_FAMILY+": charges chosen","of two members at least",chosen);
			MakeSplits(hwnd,NOTE_FAMILY);
		}

		private void PayPlanCharge() {
			if(!ChooseWhoOwes(SomebodyElse.PLAN_OWING,NOTE_PLAN)) {
				return;
			}
			IntPtr hwnd=OpenNewPayment("30.00");
			string chosen=hwnd==IntPtr.Zero ? "no window" : Ask(() => ChooseCharges(hwnd,listEntries => listEntries.Where(x => x.entry.PayPlanChargeNum>0 || x.entry.PayPlanNum>0).Select(x => x.row).Take(1).ToList()));
			TellScene(NOTE_PLAN+": charge chosen","of a payment plan",chosen);
			if(chosen=="none") {
				return;
			}
			List<string> listBefore=ReadPlans();
			MakeSplits(hwnd,NOTE_PLAN);
			//By the program's version of payment plans it may have no row of its own in the Account: then the plan shows it.
			TellScene(NOTE_PLAN+": what the plans' list says now","before: "+string.Join(" / ",listBefore),string.Join(" / ",ReadPlans()));
			TellScene(NOTE_PLAN+": the version of payment plans","",Ask(() => ((PayPlanVersions)PrefC.GetInt(PrefName.PayPlansVersion)).ToString()));
		}

		private List<string> ReadPlans() {
			return Ask(() => {
				GetGridAccount();
				return ((GridOD)Ui.GetField(_controlAccount,"gridPayPlan")).ListGridRows.Select(x => string.Join(" ",x.Cells.Select(y => y.Text))).ToList();
			});
		}

		private void Prepay() {
			if(!ChooseWhoOwes(SomebodyElse.PROCEDURE_OWING,NOTE_PREPAID)) {
				return;
			}
			IntPtr hwnd=OpenNewPayment("40.00");
			if(hwnd==IntPtr.Zero) {
				return;
			}
			FillPayment(hwnd,NOTE_PREPAID,"40.00");
			CrawlLine crawlLine=new CrawlLine();
			IntPtr hwndAsks=PressKey(hwnd,PAYMENT,"butPrePay",crawlLine);
			if(hwndAsks!=IntPtr.Zero && Native.IsWindowVisible(hwndAsks)) {
				crawlLine.Messages.Add("asks with "+GetTypeName(hwndAsks));
				ChooseAndGoOn(hwndAsks,crawlLine);
			}
			long payNum=GetPayNum(NOTE_PREPAID);
			_crawlJournal.Add(Scene(NOTE_PREPAID+": stored","40, unearned",SomebodyElse.Ask(_folder,SomebodyElse.PAYMENT_STORED,payNum)+"; "+SomebodyElse.Ask(_folder,SomebodyElse.SPLITS_STORED,payNum),crawlLine));
			CheckAgain(NOTE_PREPAID);
		}

		private void AllocateUnearned() {
			if(!ChooseWhoOwes(SomebodyElse.PROCEDURE_OWING,NOTE_UNEARNED)) {
				return;
			}
			CrawlLine crawlLine=new CrawlLine();
			IntPtr hwnd=PressKey(GetMain(),MAIN,"ControlAccount/ToolBarMain:Payment > Allocate Unearned",crawlLine);
			for(int i=0;i<3 && hwnd!=IntPtr.Zero && GetTypeName(hwnd)!=PAYMENT;i++) {//which work it is for
				hwnd=ChooseAndGoOn(hwnd,crawlLine);
			}
			TellScene(NOTE_UNEARNED+": opened",PAYMENT,hwnd==IntPtr.Zero ? "none; "+string.Join(" / ",crawlLine.Messages) : GetTypeName(hwnd));
			if(hwnd==IntPtr.Zero || GetTypeName(hwnd)!=PAYMENT) {
				return;
			}
			AskTyping(crawlLine,() => Clickables.Type(Control.FromHandle(hwnd),"textNote",NOTE_UNEARNED));
			SavePayment(hwnd,NOTE_UNEARNED);
			CheckAgain(NOTE_UNEARNED);
		}

		private void ChangeAndDelete() {
			IntPtr hwnd=OpenRow("PayNum",GetPayNum(NOTE_OWN));
			if(hwnd==IntPtr.Zero) {
				TellScene(NOTE_OWN+": opened from the Account",PAYMENT,"none");
				return;
			}
			CrawlLine crawlLine=new CrawlLine();
			IntPtr hwndSplit=Press(hwnd,PAYMENT,new Clickable { Key="the first split",Press=() => Clickables.DoubleClickRow((GridOD)Ui.GetField(Control.FromHandle(hwnd),"gridSplits"),0) },crawlLine,out _);
			if(hwndSplit!=IntPtr.Zero) {
				string amount=Ask(() => Clickables.ReadText(Control.FromHandle(hwndSplit),"textAmount"))??"0";
				string more=(ToAmount(amount)+5).ToString("n",CultureInfo.CurrentCulture);
				AskTyping(crawlLine,() => Clickables.Type(Control.FromHandle(hwndSplit),"textAmount",more));
				PressSave(hwndSplit,"FormPaySplitEdit",crawlLine);
				TellScene(NOTE_OWN+": split changed","from "+amount+" to "+more,"splits together "+ReadSplitTotal(hwnd)+"; "+string.Join(" / ",crawlLine.Messages));
			}
			string total=ReadSplitTotal(hwnd);
			AskTyping(crawlLine,() => Clickables.Type(Control.FromHandle(hwnd),"textAmount",total));
			SavePayment(hwnd,NOTE_OWN);
			CheckAgain(NOTE_OWN);
			long payNum=GetPayNum(NOTE_OWN);
			hwnd=OpenRow("PayNum",payNum);
			CrawlLine crawlLineDelete=new CrawlLine();
			if(hwnd!=IntPtr.Zero) {
				PressKey(hwnd,PAYMENT,"butDeletePayment",crawlLineDelete);
			}
			_crawlJournal.Add(Scene(NOTE_OWN+": deleted; what is left of it","nothing","'"+SomebodyElse.Ask(_folder,SomebodyElse.PAYMENT_STORED,payNum)+"' and "+SomebodyElse.Ask(_folder,SomebodyElse.SPLITS_STORED,payNum),crawlLineDelete));
			CloseAll();
			TellScene(NOTE_OWN+": its row in the Account after that","none",Ask(() => FindRow("PayNum",payNum))<0 ? "none" : "still there");
		}

		private void Adjust() {
			CrawlLine crawlLine=new CrawlLine();
			IntPtr hwnd=PressKey(GetMain(),MAIN,"ControlAccount/ToolBarMain:Adjustment",crawlLine);
			if(hwnd==IntPtr.Zero) {
				TellScene(NOTE_ADJUSTMENT+": opened","FormAdjust","none; "+string.Join(" / ",crawlLine.Messages));
				return;
			}
			AskTyping(crawlLine,() => {
				Control control=Control.FromHandle(hwnd);
				Clickables.Type(control,"listTypeNeg","#0");
				Clickables.Type(control,"textAmount","7.00");
				return Clickables.Type(control,"textNote",NOTE_ADJUSTMENT);
			});
			CrawlLine crawlLineSave=new CrawlLine();
			Dictionary<string,string> dictShown=ReadEverything(hwnd);
			PressSave(hwnd,"FormAdjust",crawlLineSave);
			long adjNum=ToNum(SomebodyElse.Ask(_folder,SomebodyElse.ADJUSTMENT_BY_NOTE,0,NOTE_ADJUSTMENT));
			_crawlJournal.Add(Scene(NOTE_ADJUSTMENT+": stored",Describe(dictShown,"textAmount","listTypeNeg","comboProv"),SomebodyElse.Ask(_folder,SomebodyElse.ADJUSTMENT_STORED,adjNum),crawlLineSave));
			CloseAll();
			hwnd=OpenRow("AdjNum",adjNum);
			TellScene(NOTE_ADJUSTMENT+": opened again",Describe(dictShown,"textAmount","listTypeNeg","textNote"),hwnd==IntPtr.Zero ? "none" : Describe(ReadEverything(hwnd),"textAmount","listTypeNeg","textNote"));
		}

		private void Refund() {
			if(!ChooseWhoOwes(SomebodyElse.FAMILY_OWING,NOTE_REFUND)) {
				return;
			}
			long payNum=GetPayNum(NOTE_FAMILY);
			int row=Ask(() => FindRow("PayNum",payNum));
			if(row<0) {
				TellScene(NOTE_REFUND+": the payment to give back","the one over the family","none");
				return;
			}
			Ask(() => {
				Clickables.SelectRow(GetGridAccount(),row);
				return true;
			});
			string before=SomebodyElse.Ask(_folder,SomebodyElse.PAYMENT_STORED,payNum)+"; "+SomebodyElse.Ask(_folder,SomebodyElse.SPLITS_STORED,payNum);
			CrawlLine crawlLine=new CrawlLine();
			IntPtr hwnd=PressKey(GetMain(),MAIN,"ControlAccount/gridAccount:context > Refund",crawlLine);
			if(hwnd==IntPtr.Zero || GetTypeName(hwnd)!=PAYMENT) {
				_crawlJournal.Add(Scene(NOTE_REFUND+": opened",PAYMENT,hwnd==IntPtr.Zero ? "none" : GetTypeName(hwnd),crawlLine));
				return;
			}
			AskTyping(crawlLine,() => Clickables.Type(Control.FromHandle(hwnd),"textNote",NOTE_REFUND));
			SavePayment(hwnd,NOTE_REFUND);
			CheckAgain(NOTE_REFUND);
			TellScene(NOTE_REFUND+": the payment that was given back stays",before,SomebodyElse.Ask(_folder,SomebodyElse.PAYMENT_STORED,payNum)+"; "+SomebodyElse.Ask(_folder,SomebodyElse.SPLITS_STORED,payNum));
		}
		#endregion The scenes

		#region What they have in common
		///<summary>Through the box that asks for the amount.</summary>
		private IntPtr OpenNewPayment(string amount) {
			CrawlLine crawlLine=new CrawlLine();
			IntPtr hwnd=PressKey(GetMain(),MAIN,"ControlAccount/ToolBarMain:Payment",crawlLine);
			if(hwnd==IntPtr.Zero) {
				_crawlJournal.Add(Scene("the amount box","InputBox","none",crawlLine));
				return IntPtr.Zero;
			}
			AskTyping(crawlLine,() => Clickables.Type(Control.FromHandle(hwnd),"textVDouble1",amount));
			hwnd=PressSave(hwnd,"InputBox",crawlLine);
			if(hwnd==IntPtr.Zero || GetTypeName(hwnd)!=PAYMENT) {
				_crawlJournal.Add(Scene("the payment window",PAYMENT,hwnd==IntPtr.Zero ? "none" : GetTypeName(hwnd),crawlLine));
				return IntPtr.Zero;
			}
			return hwnd;
		}

		private void FillPayment(IntPtr hwnd,string note,string amount) {
			if(hwnd==IntPtr.Zero) {
				return;
			}
			AskTyping(new CrawlLine(),() => {
				Control control=Control.FromHandle(hwnd);
				Clickables.Type(control,"listPayType","#0");
				Clickables.Type(control,"textAmount",amount);
				return Clickables.Type(control,"textNote",note);
			});
		}

		///<summary>Pay: a split for each charge that is chosen; the amount is what they are together.</summary>
		private void MakeSplits(IntPtr hwnd,string note) {
			if(hwnd==IntPtr.Zero) {
				return;
			}
			AskTyping(new CrawlLine(),() => Clickables.Type(Control.FromHandle(hwnd),"textAmount","0"));//else only up to the amount
			CrawlLine crawlLine=new CrawlLine();
			PressKey(hwnd,PAYMENT,"butPay",crawlLine);
			string total=ReadSplitTotal(hwnd);
			TellScene(note+": splits made","more than nothing",total+"; "+string.Join(" / ",crawlLine.Messages));
			FillPayment(hwnd,note,total);
			SavePayment(hwnd,note);
			CheckAgain(note);
		}

		private void SavePayment(IntPtr hwnd,string note) {
			if(hwnd==IntPtr.Zero) {
				return;
			}
			Dictionary<string,string> dictShown=ReadEverything(hwnd);
			CrawlLine crawlLine=new CrawlLine();
			IntPtr hwndAsks=PressSave(hwnd,PAYMENT,crawlLine);
			if(hwndAsks!=IntPtr.Zero && Native.IsWindowVisible(hwndAsks)) {//which payment plan the money belongs to
				crawlLine.Messages.Add("asks with "+GetTypeName(hwndAsks));
				ChooseAndGoOn(hwndAsks,crawlLine);
			}
			long payNum=GetPayNum(note);
			_crawlJournal.Add(Scene(note+": stored",Describe(dictShown,"textAmount","textSplitTotal","listPayType"),payNum==0 ? "NOTHING; the window is "+(Native.IsWindowVisible(hwnd) ? "still open" : "closed")
				: SomebodyElse.Ask(_folder,SomebodyElse.PAYMENT_STORED,payNum)+"; "+SomebodyElse.Ask(_folder,SomebodyElse.SPLITS_STORED,payNum),crawlLine));
			CloseAll();
		}

		private void CheckAgain(string note) {
			long payNum=GetPayNum(note);
			if(payNum==0) {
				return;
			}
			IntPtr hwnd=OpenRow("PayNum",payNum);
			TellScene(note+": opened again from the Account",SomebodyElse.Ask(_folder,SomebodyElse.PAYMENT_STORED,payNum),hwnd==IntPtr.Zero ? "none" : Describe(ReadEverything(hwnd),"textAmount","textSplitTotal","listPayType","textNote"));
			CloseAll();
		}

		///<summary>A list that asks something: its first row, and OK. Returns what opens then.</summary>
		private IntPtr ChooseAndGoOn(IntPtr hwnd,CrawlLine crawlLine) {
			string list=GetTypeName(hwnd);
			for(int i=0;i<30 && !ChooseRow(hwnd,list,0,crawlLine) && Native.IsWindowVisible(hwnd);i++) {
				System.Threading.Thread.Sleep(100);//its rows are still coming
			}
			return Native.IsWindowVisible(hwnd) ? PressSave(hwnd,list,crawlLine) : IntPtr.Zero;
		}

		private IntPtr PressSave(IntPtr hwnd,string window,CrawlLine crawlLine) {
			Clickable? clickable=FindIn(hwnd).FirstOrDefault(x => x.Kind==ClickKind.Save);
			return clickable==null ? IntPtr.Zero : PressYes(hwnd,window,clickable,crawlLine);
		}

		private IntPtr PressKey(IntPtr hwnd,string window,string key,CrawlLine crawlLine) {
			Clickable? clickable=FindAgain(hwnd,window,key);
			if(clickable==null) {
				crawlLine.Messages.Add("no "+key);
				return IntPtr.Zero;
			}
			return PressYes(hwnd,window,clickable,crawlLine);
		}

		///<summary>Somebody who wants to do it answers Yes.</summary>
		private IntPtr PressYes(IntPtr hwnd,string window,Clickable clickable,CrawlLine crawlLine) {
			CrawlLine crawlLinePress=new CrawlLine();
			IsAnsweredYes=true;
			try {
				return PressChosen(hwnd,window,clickable,crawlLinePress);
			}
			finally {
				IsAnsweredYes=false;
				crawlLine.Messages.AddRange(crawlLinePress.Messages);
				crawlLine.Requests.AddRange(crawlLinePress.Requests);
				crawlLine.Exceptions.AddRange(crawlLinePress.Exceptions);
			}
		}

		///<summary>By a double click on its row in the Account.</summary>
		private IntPtr OpenRow(string column,long num) {
			CloseAll();
			int row=num==0 ? -1 : Ask(() => FindRow(column,num));
			if(row<0) {
				return IntPtr.Zero;
			}
			return Press(GetMain(),MAIN,new Clickable { Key="the row of the Account",Press=() => Clickables.DoubleClickRow(GetGridAccount(),row) },new CrawlLine(),out _);
		}

		private Control _controlAccount=null!;

		///<summary>On the window's thread. -1 for none.</summary>
		private int FindRow(string column,long num) {
			DataSet dataSet=(DataSet)Ui.GetField(GetGridAccount()==null ? null : _controlAccount,"_dataSetMain");
			DataTable table=dataSet.Tables["account"]!;
			return Enumerable.Range(0,Math.Min(table.Rows.Count,GetGridAccount().ListGridRows.Count)).Where(x => table.Rows[x][column].ToString()==num.ToString(CultureInfo.InvariantCulture)).DefaultIfEmpty(-1).First();
		}

		///<summary>On the window's thread.</summary>
		private GridOD GetGridAccount() {
			_controlAccount=(Control)Ui.GetField(FormOpenDentalNow(),"controlAccount");
			return (GridOD)Ui.GetField(_controlAccount,"gridAccount");
		}

		private Form FormOpenDentalNow() {
			return Application.OpenForms.OfType<FormOpenDental>().First();
		}

		///<summary>On the window's thread. Chooses rows of the outstanding charges by what they are, and says which.</summary>
		private static string ChooseCharges(IntPtr hwnd,Func<List<(int row,AccountEntry entry)>,List<int>> funcChoose) {
			GridOD gridOD=(GridOD)Ui.GetField(Control.FromHandle(hwnd),"gridCharges");
			List<(int row,AccountEntry entry)> listEntries=new List<(int row,AccountEntry entry)>();
			for(int i=0;i<gridOD.ListGridRows.Count;i++) {
				AccountEntry? accountEntry=gridOD.ListGridRows[i].Tag as AccountEntry??(gridOD.ListGridRows[i].Tag as List<AccountEntry>)?.FirstOrDefault();
				if(accountEntry!=null && accountEntry.AmountEnd>0) {
					listEntries.Add((i,accountEntry));
				}
			}
			List<int> listRows=funcChoose(listEntries);
			gridOD.SetAll(false);
			listRows.ForEach(x => gridOD.SetSelected(x,true));
			return listRows.Count==0 ? "none" : string.Join(" / ",listEntries.Where(x => listRows.Contains(x.row)).Select(x => "patient "+x.entry.PatNum+", "+x.entry.AmountEnd.ToString("n",CultureInfo.CurrentCulture)
				+(x.entry.PayPlanNum>0 || x.entry.PayPlanChargeNum>0 ? ", of a payment plan" : "")))+"; of "+gridOD.ListGridRows.Count+" charges, "+listEntries.Select(x => x.entry.PatNum).Distinct().Count()+" patients";
		}

		private string ReadSplitTotal(IntPtr hwnd) {
			return Ask(() => Ui.GetField(Control.FromHandle(hwnd),"textSplitTotal") is Control control ? control.Text : "");
		}

		private long GetPayNum(string note) {
			return ToNum(SomebodyElse.Ask(_folder,SomebodyElse.PAYMENT_BY_NOTE,0,note));
		}

		private static long ToNum(string text) {
			return long.TryParse(text,NumberStyles.Integer,CultureInfo.InvariantCulture,out long num) ? num : 0;
		}

		private static decimal ToAmount(string text) {
			return decimal.TryParse(text,NumberStyles.Number,CultureInfo.CurrentCulture,out decimal amount) ? amount : 0;
		}

		private static string Describe(Dictionary<string,string> dictShown,params string[] arrayNames) {
			return string.Join("; ",arrayNames.Select(x => x+"="+(dictShown.TryGetValue(x,out string? shown) ? shown : "not shown")));
		}

		private void TellScene(string what,string expected,string found) {
			_crawlJournal.Add(Scene(what,expected,found,new CrawlLine()));
		}

		private static CrawlLine Scene(string what,string expected,string found,CrawlLine crawlLine) {
			return new CrawlLine { Kind=CrawlLineKind.SaveChecked,Window=PAYMENTS,Key=what,Text=expected,Why=found,Messages=crawlLine.Messages,Requests=crawlLine.Requests,Exceptions=crawlLine.Exceptions };
		}
		#endregion What they have in common
	}
}
