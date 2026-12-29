// READS-PAYMENTS, piece P3 (docs/port-notes/READS-PAYMENTS.md): Credit Card Manage read through the OpenPMS API, in the background. Its one answer serves Edit Credit Card too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormCreditCardManage {
		///<summary>Null while the cards are read from the database.</summary>
		private ApiListWindow<SavedCards>? _apiList;
		///<summary>The answer that the rows are drawn from.</summary>
		private SavedCards? _savedCards;
		///<summary>The cards before one was added or opened; null when the list that comes is not the answer to that.</summary>
		private HashSet<long>? _hashSetNumsBefore;

		///<summary>False: not read this way.</summary>
		private bool Reads_Ask() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			_apiList??=new ApiListWindow<SavedCards>(gridMain,LayoutManager,"Credit Card Manage",SavedCards.Read,Reads_Draw,() => {
				_savedCards=null;
				_listCreditCards=new List<CreditCard>();
				FillRows();
			},x => ((CreditCard)gridMain.ListGridRows[x].Tag).CreditCardNum,Reads_Drawn);
			_apiList.Ask(SavedCards.Ask(_patient.PatNum));
			return true;
		}

		private void Reads_Draw(SavedCards savedCards) {
			_savedCards=savedCards;
			_listCreditCards=savedCards.ListCreditCards.ConvertAll(x => x.Copy());//a window that is cancelled leaves what it changed in its card
			FillRows();
		}

		private void Reads_Drawn() {
			if(_hashSetNumsBefore==null) {
				return;
			}
			SelectAdded(_hashSetNumsBefore);
			_hashSetNumsBefore=null;
			if(gridMain.GetSelectedIndex()<0 && gridMain.ListGridRows.Count>0) {//the card was deleted
				gridMain.SetSelected(0,true);
			}
		}

		///<summary>Opens the card with the answer that is here; what it saves brings the list. False: not read this way.</summary>
		private bool Reads_Edit(FormCreditCardEdit formCreditCardEdit) {
			if(_apiList==null) {
				return false;
			}
			formCreditCardEdit.SavedCardsRead=_savedCards;
			formCreditCardEdit.CreditCardCur=formCreditCardEdit.CreditCardCur.Copy();
			_hashSetNumsBefore=_listCreditCards.Select(x => x.CreditCardNum).ToHashSet();
			using(_apiList.Saves()) {
				formCreditCardEdit.ShowDialog();
			}
			return true;
		}

		private bool HasXChargeToken(CreditCard creditCard) {
			return _savedCards==null ? !string.IsNullOrEmpty(creditCard.XChargeToken) : _savedCards.HasXChargeToken(creditCard);
		}

		private bool HasPayConnectToken(CreditCard creditCard) {
			return _savedCards==null ? !string.IsNullOrEmpty(creditCard.PayConnectToken) : _savedCards.HasPayConnectToken(creditCard);
		}

		private bool HasPaySimpleToken(CreditCard creditCard) {
			return _savedCards==null ? !string.IsNullOrEmpty(creditCard.PaySimpleToken) : _savedCards.HasPaySimpleToken(creditCard);
		}
	}
}
