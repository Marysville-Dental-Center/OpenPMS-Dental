// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md, "Settle"): one row of Card Transactions that somebody has to settle: a question and two answers, none chosen beforehand. CardSettle has the
// words and sends the answer; a refusal is shown and the window stays open. Also the question whether a payment, adjustment or saved card entered since is the same one (EnteredSinceQuestion), and what
// becomes of a save of the ledger that stopped (UnfinishedSaveSettle).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormCardTransactionSettle:FormODBase {
		private LedgerQuestion _ledgerQuestion;
		///<summary>Null when no card transaction is asked about.</summary>
		private readonly CardSettle? _cardSettle;
		private const string CODE_STATE="card_transaction_state";

		public FormCardTransactionSettle(LedgerQuestion ledgerQuestion) {
			_ledgerQuestion=ledgerQuestion;
			_cardSettle=ledgerQuestion as CardSettle;
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormCardTransactionSettle_Load(object sender,EventArgs e) {
			List<Payment> listPayments=new List<Payment>();
			if(_cardSettle!=null && _cardSettle.HasPayments && !LedgerL.TrySave(this,() => listPayments=_cardSettle.GetPayments())) {
				DialogResult=DialogResult.Cancel;//an empty list would say that the payment is not on the account, and the other answer puts it there
				return;
			}
			Fill(listPayments,x => x.PayType==0 ? Lan.g(this,"Income Transfer") : Defs.GetName(DefCat.PaymentTypes,x.PayType),x => Userods.GetName(x.SecUserNumEntry));
		}

		///<summary>listPayments: what the account has that may be this transaction.</summary>
		private void Fill(List<Payment> listPayments,Func<Payment,string> funcGetType,Func<Payment,string> funcGetEnteredBy) {
			if(_cardSettle==null) {
				Text=_ledgerQuestion.GetTitle()!="" ? _ledgerQuestion.GetTitle() : _ledgerQuestion is UnfinishedSaveSettle ? Lan.g(this,"Settle Unfinished Save") : Lan.g(this,"Entered Since");
			}
			labelQuestion.Text=_ledgerQuestion.GetQuestion();
			textFacts.Text=string.Join("\n",_ledgerQuestion.GetFacts().Select(x => x.label+"\t"+x.text.Replace("\r\n","\n\t")));
			textFacts.SelectAll();
			textFacts.SelectionTabs=new[] { LayoutManager.Scale(110) };
			textFacts.SelectionHangingIndent=LayoutManager.Scale(110);
			textFacts.Select(0,0);
			radioAnswer1.Text=GetText(_ledgerQuestion.GetAnswer1());
			CardSettleAnswer? answer2=_ledgerQuestion.GetAnswer2();
			radioAnswer2.Text=answer2==null ? "" : GetText(answer2);
			textAmount.Text=_cardSettle?.Row.Amount==null ? "" : Math.Abs(_cardSettle.Row.Amount.Value).ToString("n2");
			labelNotSure.Text=_ledgerQuestion.GetNotSure();
			butCopy.Visible=_cardSettle?.Kind==CardSettleKind.Refused;
			butOpen.Visible=_ledgerQuestion.EnteredShown!=null;
			LayoutManager.MoveLocation(butOpen,butCopy.Location);//one of the two at most
			if(_ledgerQuestion.HasPayments) {
				FillPayments(listPayments,funcGetType,funcGetEnteredBy);
			}
			LayOutAnswers(answer2!=null);
			SetEnabled();
		}

		private static string GetText(CardSettleAnswer cardSettleAnswer) {
			return (cardSettleAnswer.First+" "+cardSettleAnswer.Text).Trim();
		}

		///<summary>Only what the question needs is shown, one below the other. The facts get as much of the room that is left as they need, and scroll only when that is not enough.</summary>
		private void LayOutAnswers(bool hasAnswer2) {
			int gap=LayoutManager.Scale(4);
			int heightAnswers=0;
			List<Control[]> listShown=new List<Control[]>();
			void show(bool isShown,params Control[] arrayControls) {
				foreach(Control control in arrayControls) {
					control.Visible=isShown;
				}
				if(isShown) {
					listShown.Add(arrayControls);
					heightAnswers+=arrayControls.Max(x => x.Height)+gap;
				}
			}
			show(true,radioAnswer1);
			show(_ledgerQuestion.HasNumber,labelNumber,textNumber);
			show(_ledgerQuestion.HasAmount,labelAmount,textAmount);
			show(_ledgerQuestion.HasPayments,gridPayments);
			show(hasAnswer2,radioAnswer2);
			show(labelNotSure.Text!="",labelNotSure);
			int heightNeeded=textFacts.GetPositionFromCharIndex(textFacts.TextLength).Y+textFacts.Font.Height+LayoutManager.Scale(8);
			int heightMost=butSave.Top-gap-heightAnswers-LayoutManager.Scale(8)-textFacts.Top;
			LayoutManager.MoveHeight(textFacts,Math.Max(textFacts.Height,Math.Min(heightNeeded,heightMost)));
			int y=textFacts.Bottom+LayoutManager.Scale(8);
			foreach(Control[] arrayControls in listShown) {
				foreach(Control control in arrayControls) {
					LayoutManager.MoveLocation(control,new Point(control.Left,y));
				}
				y+=arrayControls.Max(x => x.Height)+gap;
			}
			int heightEmpty=butSave.Top-LayoutManager.Scale(8)-y;
			if(_ledgerQuestion.IsWindowFitted && heightEmpty>0) {
				Height-=heightEmpty;//Save is anchored to the bottom
			}
		}

		private void FillPayments(List<Payment> listPayments,Func<Payment,string> funcGetType,Func<Payment,string> funcGetEnteredBy) {
			gridPayments.BeginUpdate();
			gridPayments.Columns.Clear();
			gridPayments.Columns.Add(new GridColumn(Lan.g(gridPayments.TranslationName,"Date"),80));
			gridPayments.Columns.Add(new GridColumn(Lan.g(gridPayments.TranslationName,"Type"),130));
			gridPayments.Columns.Add(new GridColumn(Lan.g(gridPayments.TranslationName,"Amount"),80,HorizontalAlignment.Right));
			gridPayments.Columns.Add(new GridColumn(Lan.g(gridPayments.TranslationName,"Entered By"),100) { IsWidthDynamic=true });
			gridPayments.ListGridRows.Clear();
			foreach(Payment payment in listPayments) {
				GridRow row=new GridRow();
				row.Cells.Add(payment.PayDate.ToShortDateString());
				row.Cells.Add(funcGetType(payment));
				row.Cells.Add(payment.PayAmt.ToStringNetFx("n2"));
				row.Cells.Add(funcGetEnteredBy(payment));
				row.Tag=payment;
				gridPayments.ListGridRows.Add(row);
			}
			gridPayments.EndUpdate();
			if(listPayments.Count>0) {
				gridPayments.SetSelected(0,true);
			}
		}

		///<summary>The fields of an answer are open once it is chosen.</summary>
		private void SetEnabled() {
			textNumber.Enabled=radioAnswer1.Checked;
			textAmount.Enabled=radioAnswer1.Checked;
			gridPayments.Enabled=radioAnswer1.Checked;
			butSave.Enabled=radioAnswer1.Checked || radioAnswer2.Checked;
		}

		private void radioAnswer_CheckedChanged(object sender,EventArgs e) {
			SetEnabled();
		}

		///<summary>What a person needs to enter it by hand.</summary>
		private void butCopy_Click(object sender,EventArgs e) {
			ODClipboard.SetClipboard(CardListText.GetKeptNumbers(_cardSettle!.Row));
		}

		///<summary>The one that was entered since.</summary>
		private void butOpen_Click(object sender,EventArgs e) {
			if(_ledgerQuestion.EnteredShown!=null) {
				LedgerL.OpenEntered(this,_ledgerQuestion.EnteredShown);
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(radioAnswer2.Checked) {
				string askAgain=_ledgerQuestion.GetAskAgain();
				if(askAgain!="" && MessageBox.Show(this,askAgain,"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
					return;
				}
				if(!TrySend(() => _ledgerQuestion.SendAnswer2())) {
					return;
				}
			}
			else if(!SendAnswer1()) {
				return;
			}
			if(_ledgerQuestion.Said!="") {
				MessageBox.Show(this,_ledgerQuestion.Said);
			}
			if(_ledgerQuestion.Next!=null) {
				ShowNext(_ledgerQuestion.Next);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		///<summary>The answer brought up another question: again nothing is chosen beforehand.</summary>
		private void ShowNext(LedgerQuestion ledgerQuestion) {
			_ledgerQuestion=ledgerQuestion;
			radioAnswer1.Checked=false;
			radioAnswer2.Checked=false;
			Fill(new List<Payment>(),x => "",x => "");
		}

		private bool SendAnswer1() {
			decimal? amount=null;
			long payNum=0;
			if(_ledgerQuestion.HasNumber && textNumber.Text.Trim()=="") {
				MsgBox.Show(this,"Enter the card company's transaction number.");
				return false;
			}
			if(_ledgerQuestion.HasAmount) {
				if(!decimal.TryParse(textAmount.Text,NumberStyles.Currency,CultureInfo.CurrentCulture,out decimal amountEntered) || amountEntered<=0) {
					MsgBox.Show(this,"Enter the amount.");
					return false;
				}
				amount=amountEntered;
			}
			if(_ledgerQuestion.HasPayments) {
				payNum=gridPayments.SelectedTag<Payment>()?.PayNum??0;
				if(payNum==0) {
					MsgBox.Show(this,"No payment of this amount is on the account. Enter it there first, without running the card, or choose the other answer.");
					return false;
				}
			}
			long payNumThis=0;
			if(TrySend(() => _ledgerQuestion.SendAnswer1(textNumber.Text.Trim(),amount,payNum,x => Ask(x,out payNumThis)))) {
				return true;
			}
			return payNumThis>0 && TrySend(() => _ledgerQuestion.SendAnswer1(textNumber.Text.Trim(),amount,payNumThis,LedgerL.Ask));
		}

		///<summary>The account has a payment that may be this charge already. payNumThis: it is, so it is linked and no other is made.</summary>
		private string? Ask(ApiQuestion apiQuestion,out long payNumThis) {
			payNumThis=0;
			Payment? payment=apiQuestion.Code==CardSettle.CodePaymentExists ? _cardSettle?.GetPayments().FirstOrDefault() : null;
			if(payment==null) {
				return LedgerL.Ask(apiQuestion);
			}
			string text=Lan.g(this,"A payment is on the account already:")+" "+payment.PayDate.ToShortDateString()+", "+payment.PayAmt.ToStringNetFx("c")+"\r\n\r\n"
				+Lan.g(this,"Is it this one? Click No to put another payment on the account.");
			switch(MessageBox.Show(this,text,"",MessageBoxButtons.YesNoCancel)) {
				case DialogResult.Yes:
					payNumThis=payment.PayNum;
					return null;//sent again with it
				case DialogResult.No:
					return LedgerCalls.Yes;
				default:
					return null;
			}
		}

		///<summary>False when the API refused it: the reason is shown, and the window stays open.</summary>
		private bool TrySend(Action action) {
			try {
				Cursor=Cursors.WaitCursor;
				action();
				return true;
			}
			catch(ApiException ex) when(ex.Code==CODE_STATE && _cardSettle?.Kind==CardSettleKind.NotOnAccount && radioAnswer2.Checked) {
				MsgBox.Show(this,"The server no longer has what this payment was for. Enter the payment in the patient's account, without running the card. Then settle this row again with Yes.");
				return false;
			}
			catch(ApiException ex) {//nothing is shown for a question that was answered with Cancel
				LedgerL.ShowRefusal(this,ex);
				return false;
			}
			finally {
				Cursor=Cursors.Default;
			}
		}
	}
}
