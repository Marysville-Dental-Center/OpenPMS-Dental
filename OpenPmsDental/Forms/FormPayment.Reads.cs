// READS-PAYMENTS, piece P6 (docs/port-notes/READS-PAYMENTS.md, section 4): the window of a payment read through the OpenPMS API: one answer with the payment and its splits, what is owed without them, the invoices,
// the cards, the plans, the deposit and the accounting. The window puts the splits on its screen on the charges itself. With the area off, the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;
using Payment=OpenPmsDentalBusiness.Payment;
using PaySplit=OpenPmsDentalBusiness.PaySplit;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>Null: read from the database.</summary>
		private ApiDialog<PaymentEditQuestion,PaymentEditData>? _apiDialog;
		///<summary>What _loadData.ChargeRows are, or will be, the answer to.</summary>
		private PaymentEditQuestion? _paymentEditQuestion;
		///<summary>Staff clicked the box of the super family: until then the API decides by the payment's splits.</summary>
		private bool _isGroupChosen;
		private bool _isWatchAsked;
		///<summary>The combo has cards that can be run: with their tokens, or with a mark for each (CardTokens).</summary>
		private bool _areCardsTaken;
		private PaySplitEditFacts? _paySplitEditFacts;
		private AccountChargeRows? _accountChargeRowsOfFacts;

		#region Open
		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			if(IsNew && !Security.IsAuthorized(EnumPermType.PaymentCreate,_payment.PayDate)) {//to prevent backdating of payments, before anything is asked
				DialogResult=DialogResult.Cancel;
				return true;
			}
			_apiDialog=new ApiDialog<PaymentEditQuestion,PaymentEditData>(this,butSave.Parent!,LayoutManager,"Payment",(paymentEditQuestion,jsonObject) => new PaymentEditData(paymentEditQuestion,jsonObject),
				Reads_Fill,Reads_Take,Lan.g(this,"The payment cannot be shown now."),Lan.g(this,"The payment has been deleted."));
			_apiDialog.Ask(new PaymentEditQuestion(_payment.PayNum,_patient.PatNum,null,IsIncomeTransfer || Payments.IsIncomeTransfer(_payment)));
			return true;
		}

		private bool Reads_Fill() {
			PaymentEditData paymentEditData=_apiDialog!.Data!;
			List<PaySplit> listPaySplits=_payment.PayNum==0 ? ListPaySplitsRefund??new List<PaySplit>() : new List<PaySplit>();
			if(paymentEditData.Stored!=null) {
				LedgerCalls.TakeStored(_payment,paymentEditData.Stored.PaymentCur);
				_paymentOld=_payment.Clone();
				listPaySplits=paymentEditData.Stored.ListPaySplits.Select(x => x.Copy()).ToList();
			}
			_paymentEditQuestion=paymentEditData.Question;
			_loadData=paymentEditData.ToLoadData(_patient,_family,_payment,listPaySplits);
			Fill();
			if(DialogResult!=DialogResult.None) {
				return false;
			}
			if(_isWatchAsked) {
				_unsavedEditWatch=UnsavedEditWatch.Attach(this,nameof(butSave));
			}
			return true;
		}

		private bool Reads_IsNotFilled() {
			return _apiDialog!=null && !_apiDialog.IsFilled && (_payment.PayNum==0 || !IsNew);//a new one that is stored already is deleted, as with Cancel
		}

		///<summary>What is owed now. The payment itself and its splits stay as they are on the screen: somebody else's change is told at the save.</summary>
		private void Reads_Take() {
			PaymentEditData paymentEditData=_apiDialog!.Data!;
			if(DialogResult!=DialogResult.None || !paymentEditData.Question.Equals(_paymentEditQuestion)) {
				return;
			}
			paymentEditData.SetCharges(_loadData,_family);
			_keyPlansShown="";//somebody else may have paid the plan: asked anew, with the figures of before until then
			Reads_Redraw();
		}

		///<summary>What is shown of the account, drawn anew. What is chosen stays chosen.</summary>
		private void Reads_Redraw() {
			bool hasUnsaved=_unsavedEditWatch?.IsChanged==true;
			List<PaySplit> listPaySplitsSelected=gridSplits.SelectedTags<PaySplit>();
			HashSet<string> hashSetCharges=GetSelectedKeys(gridCharges);
			HashSet<string> hashSetTreatPlan=GetSelectedKeys(gridTreatPlan);
			_listInvoiceInfosFilter=null;
			Reinitialize();
			listPaySplitsSelected.ForEach(SelectPaySplit);
			SelectKeys(gridCharges,hashSetCharges);
			SelectKeys(gridTreatPlan,hashSetTreatPlan);
			UpdateChargeTotalWithSelectedEntries();
			if(!hasUnsaved) {
				_unsavedEditWatch?.MarkUnchanged();
			}
		}

		private static HashSet<string> GetSelectedKeys(GridOD grid) {
			return grid.SelectedIndices.Select(x => GetKey(grid.ListGridRows[x].Tag)).ToHashSet();
		}

		private static void SelectKeys(GridOD grid,HashSet<string> hashSetKeys) {
			for(int i=0;i<grid.ListGridRows.Count && hashSetKeys.Count>0;i++) {
				if(hashSetKeys.Contains(GetKey(grid.ListGridRows[i].Tag))) {
					grid.SetSelected(i,true);
				}
			}
		}

		///<summary>Of a charge or a group of charges.</summary>
		private static string GetKey(object tag) {
			List<AccountEntry> listAccountEntries=tag as List<AccountEntry>??new List<AccountEntry> { (AccountEntry)tag };
			return string.Join(";",listAccountEntries.Select(x => x.TagTypeName+" "+x.PriKey+(x is FauxAccountEntry fauxAccountEntry && fauxAccountEntry.Interest!=0 ? " interest" : "")));
		}
		#endregion Open

		#region The charges
		///<summary>The boxes, or the payment itself, are other than what the charges were asked for: until the new ones come there are none. A payment that has been stored since keeps those it has: they are
		///without its splits.</summary>
		private void Reads_Ask() {
			if(_apiDialog==null) {
				return;
			}
			PaymentEditQuestion paymentEditQuestion=new PaymentEditQuestion(_payment.PayNum,_patient.PatNum,_isGroupChosen ? checkShowSuperfamily.Checked : (bool?)null,checkPayTypeNone.Checked);
			if(paymentEditQuestion.Equals(_paymentEditQuestion)) {
				return;
			}
			if(paymentEditQuestion.IsSuperFamily!=_paymentEditQuestion!.IsSuperFamily || paymentEditQuestion.IsTransfer!=_paymentEditQuestion.IsTransfer) {
				_loadData.ChargeRows=null;
				_listInvoiceInfosFilter=null;
			}
			_paymentEditQuestion=paymentEditQuestion;
			if(paymentEditQuestion.Equals(_apiDialog.Data?.Question)) {//the box was clicked and clicked again
				_apiDialog.Data!.SetCharges(_loadData,_family);
			}
			_apiDialog.Ask(paymentEditQuestion);
		}

		///<summary>Before the window makes splits by itself. False when what is owed cannot be read, which is said.</summary>
		private bool Reads_HasCharges() {
			if(_apiDialog==null || _loadData.ChargeRows!=null) {
				return true;
			}
			PaymentEditData? paymentEditData=null;
			if(!LedgerL.TrySave(this,() => paymentEditData=PaymentEditData.Read(_paymentEditQuestion!)) || paymentEditData==null) {
				return false;
			}
			paymentEditData.SetCharges(_loadData,_family);
			return true;
		}

		///<summary>For Transfer, which is always the family's. False when it cannot be read or no transfer can be made, which is said.</summary>
		private bool Reads_TryGetRowsOfTransfer(out AccountChargeRows? accountChargeRows) {
			AccountChargeRows? accountChargeRowsRead=_loadData.ChargeRows;
			if((accountChargeRowsRead==null || accountChargeRowsRead.Answer.Scope!="Family")
				&& !LedgerL.TrySave(this,() => accountChargeRowsRead=AccountChargeRows.Read(AccountChargeRows.AskForPayment(_patient.PatNum,isSuperFamily:false,isTransfer:true,_payment.PayNum))))
			{
				accountChargeRows=null;
				return false;
			}
			accountChargeRows=accountChargeRowsRead;
			if(accountChargeRows==null || accountChargeRows.Answer.Problems.Count==0) {
				return accountChargeRows!=null;
			}
			MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(string.Join("\r\n",accountChargeRows.Answer.Problems.Select(x => x.Detail)));
			msgBoxCopyPaste.Show();
			return false;
		}

		private List<Procedure> GetProceduresOfSplits(List<long> listProcNums) {
			if(_apiDialog==null) {
				return Procedures.GetManyProc(listProcNums,false);
			}
			List<Procedure> listProcedures=new List<Procedure>();
			if(listProcNums.Count==0 || (_isShownQuietly && LedgerL.IsUnfinished(_payment))) {//the server has just not answered: asked now, staff would wait once more
				return listProcedures;
			}
			Action actionRead=() => listProcedures=ApiRows.GetMany<Procedure>(listProcNums);
			if(!_isShownQuietly) {
				LedgerL.TrySave(this,actionRead);
				return listProcedures;
			}
			try {
				actionRead();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("The procedures of the splits that a payment's save has added: "+ex.ToLogLine());
			}
			return listProcedures;
		}

		private bool _isShownQuietly;

		///<summary>The splits that a save has added which was refused or got no answer, with their total. Staff have just read why: nothing more is said, and the code of a procedure that is not known here comes later.</summary>
		private void Reads_ShowSplitsAdded() {
			_isShownQuietly=true;
			try {
				FillGridSplits();
			}
			finally {
				_isShownQuietly=false;
			}
		}

		///<summary>So that the grid does not ask for it.</summary>
		private void Reads_RememberProcedure(FormPaySplitEdit formPaySplitEdit) {
			Procedure? procedure=formPaySplitEdit.ProcedureAttached;
			if(_apiDialog!=null && procedure!=null && !_loadData.ListProcsForSplits.Exists(x => x.ProcNum==procedure.ProcNum)) {
				_loadData.ListProcsForSplits.Add(procedure);
			}
		}

		///<summary>For the window of one split; null where that reads the database.</summary>
		private PaySplitEditFacts? Reads_GetSplitFacts() {
			if(_apiDialog==null) {
				return null;
			}
			if(_paySplitEditFacts==null || _accountChargeRowsOfFacts!=_loadData.ChargeRows) {
				_accountChargeRowsOfFacts=_loadData.ChargeRows;
				_paySplitEditFacts=new PaySplitEditFacts(_payment.PayNum,_apiDialog.Data!.HashSetMerged,_accountChargeRowsOfFacts);
			}
			return _paySplitEditFacts;
		}
		#endregion The charges

		#region Beside the payment
		///<summary>Name and guarantor. For somebody who is in no answer, who was chosen for a split, the API is asked.</summary>
		private Patient GetPatientLim(long patNum) {
			if(_apiDialog==null) {
				return Patients.GetLim(patNum);
			}
			Patient? patient=_family.ListPats.FirstOrDefault(x => x.PatNum==patNum)??_apiDialog.Data!.ListPatients.Find(x => x.PatNum==patNum);
			if(patient==null) {
				LedgerL.TrySave(this,() => patient=ApiRows.Get<Patient>(patNum));
			}
			return patient??new Patient { PatNum=patNum,LName="",FName="",MiddleI="",Preferred="" };
		}

		private Deposit? Reads_GetDeposit() {
			OpenPmsDentalBusiness.Api.PaymentEditWindowDeposit? deposit=_apiDialog!.Data!.Answer.Deposit;
			return deposit==null ? null : new Deposit { DepositNum=deposit.DepositNum,Amount=(double)deposit.Amount,DateDeposit=deposit.DateDeposit?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue };
		}

		///<summary>The day and the amount on the account of the money; "" when the transaction has none.</summary>
		private string Reads_GetDepositAccountText() {
			OpenPmsDentalBusiness.Api.PaymentEditWindowAccounting? accounting=_apiDialog!.Data!.Answer.Accounting;
			return accounting?.AccountNum==null ? "" : (accounting.DateDisplayed?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue).ToShortDateString()+" "+accounting.Amount.ToString("c");
		}

		///<summary>As CardNumbersOfPayment.Get. None for a payment that was new when the window opened: what was run for it since is this window's own.</summary>
		private List<string> Reads_GetNumbersToVoid() {
			return _apiDialog!.Data!.Answer.NumbersToVoid??new List<string>();
		}

		private bool Reads_IsFromPortal() {
			return _apiDialog!.Data!.Answer.OnlineTransaction?.IsFromPortal==true;
		}

		///<summary>A saved card's token comes with the start of its transaction (CardTokens). Where only the reads go through the API, as in their trial, nothing is started there: the cards' own rows are read.
		///</summary>
		private bool Reads_IsTokenWithStart => _apiDialog!=null && LedgerCalls.IsOn();

		private static List<CreditCard> MarkCards(SavedCards savedCards) {
			return savedCards.ListCreditCards.ConvertAll(x => CardTokens.Mark(x,savedCards));
		}

		///<summary>Before a card is charged. The one that is chosen stays chosen.</summary>
		private void Reads_TakeCards() {
			if(_apiDialog==null || _areCardsTaken) {
				return;
			}
			_areCardsTaken=true;
			long creditCardNum=comboCreditCards.GetSelected<CreditCard>()?.CreditCardNum??0;
			_listCreditCards=Reads_IsTokenWithStart ? MarkCards(_apiDialog.Data!.SavedCards) : CreditCards.Refresh(_patient.PatNum);
			AddCreditCardsToCombo(_listCreditCards,x => x.CreditCardNum==creditCardNum);
		}

		///<summary>The saved card that is chosen, to be run; null for a new one. The combo's own row stays without what the run brings.</summary>
		private CreditCard? GetCardToRun() {
			if(!Reads_IsTokenWithStart) {
				List<CreditCard> listCreditCards=CreditCards.Refresh(_patient.PatNum);
				return comboCreditCards.SelectedIndex>-1 && comboCreditCards.SelectedIndex<listCreditCards.Count ? listCreditCards[comboCreditCards.SelectedIndex] : null;
			}
			Reads_TakeCards();
			CreditCard? creditCard=comboCreditCards.GetSelected<CreditCard>();
			return creditCard==null || creditCard.CreditCardNum==0 ? null : creditCard.Copy();
		}

		///<summary>X-Charge takes no card whose token another saved card has too.</summary>
		private bool IsXChargeTokenShared(CreditCard creditCard) {
			return Reads_IsTokenWithStart ? _apiDialog!.Data!.SavedCards.IsTokenShared(creditCard) : CreditCards.GetXChargeTokenCount(creditCard.XChargeToken,false)!=1;
		}

		///<summary>After a card was run: the patient's cards as they are now, the one that was run or saved chosen. funcIsCard: which one that is, by its token. creditCardNum: its number, 0 when it was saved
		///with this run. The API gives no token to compare. When the cards can't be read now, those that are shown stay: the run itself is over.</summary>
		private void ShowCardsAfterRun(Func<CreditCard,bool> funcIsCard,long creditCardNum=0) {
			if(!Reads_IsTokenWithStart) {
				AddCreditCardsToCombo(CreditCards.Refresh(_patient.PatNum),funcIsCard);
				return;
			}
			if(creditCardNum==0) {
				creditCardNum=_cardRunApproved?.Recorded?.CreditCardNum??0;
			}
			List<CreditCard> listCreditCards;
			try {
				listCreditCards=MarkCards(SavedCards.ReadNow(_patient.PatNum));
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("READS-PAYMENTS: the patient's cards were not read again after a card was run: status "+ex.Status+", code "+ex.Code+".");
				return;
			}
			_areCardsTaken=true;
			_listCreditCards=listCreditCards;
			AddCreditCardsToCombo(_listCreditCards,x => creditCardNum!=0 && x.CreditCardNum==creditCardNum);
		}

		private string GetTokenText(CreditCard creditCard) {
			if(_apiDialog==null || _areCardsTaken || !string.IsNullOrEmpty(creditCard.XChargeToken+creditCard.PayConnectToken+creditCard.PaySimpleToken)) {
				return creditCard.GetTokenString();
			}
			SavedCards savedCards=_apiDialog.Data!.SavedCards;
			return creditCard.GetTokenString(savedCards.HasXChargeToken(creditCard),savedCards.HasPayConnectToken(creditCard),savedCards.HasPaySimpleToken(creditCard));
		}

		private Payment? GetPaymentStoredNow() {
			if(_apiDialog==null) {
				return Payments.GetPayment(_payment.PayNum);
			}
			Payment? payment=null;
			LedgerL.TrySave(this,() => payment=PaymentSaves.Read(_payment.PayNum).paymentStored.PaymentCur);
			return payment;
		}
		#endregion Beside the payment

		#region Save
		///<summary>savePayment and deletePayment refuse or ask what the window would have looked up.</summary>
		private bool Reads_IsCheckedByApi() {
			return _apiDialog!=null && LedgerCalls.IsOn();
		}

		///<summary>The version of the payment as it was read after a card was recorded on it; "" for none.</summary>
		private string _eTagStored="";

		///<summary>"" when the answer that the window has is not of the payment as it was read: the save looks then.</summary>
		private string Reads_GetETagShown() {
			if(_eTagStored!="") {
				return _eTagStored;
			}
			PaymentEditData? paymentEditData=_apiDialog?.Data;
			return _paymentStored!=null && paymentEditData?.Stored!=null && PaymentSaves.IsUnchanged(paymentEditData.Stored,_paymentStored,_listPaySplitsStored) ? paymentEditData.WholeETag : "";
		}
		#endregion Save
	}
}
