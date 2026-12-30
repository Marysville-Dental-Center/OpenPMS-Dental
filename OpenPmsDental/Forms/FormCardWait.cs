// The card windows (docs/specs/api-card-windows.md): waits for a charge that the server runs at a terminal. Staff can stop waiting, and choose what becomes of an approval that still comes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormCardWait:FormODBase {
		private readonly CardWait _cardWait;
		private readonly CardLeave _cardLeave;
		///<summary>It ended, or was left: the window may close.</summary>
		private bool _isOver;

		///<summary>cardLeave: how it is left; a page that the customer has finished with is waited for here, too.</summary>
		public FormCardWait(CardWait cardWait,CardLeave cardLeave=CardLeave.StoppedWaiting) {
			_cardWait=cardWait;
			_cardLeave=cardLeave;
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormCardWait_Load(object sender,EventArgs e) {
			CardStart cardStart=_cardWait.Run.Start;
			labelWhat.Text=(cardStart.Amount??0).ToString("c")+", "+CardListText.GetCompanyName(cardStart.Source.ToString());
			bool isInsurersCard=cardStart.ClaimPaymentCarrier!="";
			if(isInsurersCard || cardStart.Kind==CardKinds.Authorize) {
				radioKeep.Text=Lan.g(this,"Only tell us, with an alert");
			}
			groupIfApproved.Visible=_cardWait.CanChooseVoid;
			ShowStatus(_cardWait.Current);
			_=_cardWait.Watch(x => RunHere(() => ShowStatus(x)),() => RunHere(End));
		}

		///<summary>From the thread that watches. Nothing when the window is gone.</summary>
		private void RunHere(Action action) {
			try {
				BeginInvoke(action);
			}
			catch(InvalidOperationException) {
				//The window closed meanwhile; the answer is in CardWait.
			}
		}

		private void ShowStatus(CardTransaction? cardTransaction) {
			labelStatus.Text=CardWaitL.GetStatus(cardTransaction)??labelStatus.Text;
			if(cardTransaction?.State==CardOutcome.Approved) {//nothing is left to choose: it is approved
				groupIfApproved.Enabled=false;
			}
		}

		///<summary>At its end, or its time is over: then the window leaves it (FormClosing).</summary>
		private void End() {
			_isOver=_cardWait.IsAtEnd();
			Close();
		}

		private void butStop_Click(object sender,EventArgs e) {
			Close();
		}

		///<summary>However it closes, also when the user is signed out: it is left first, and what the server answers counts. A second try when no answer comes; then the server goes on by itself.</summary>
		private void FormCardWait_FormClosing(object sender,FormClosingEventArgs e) {
			if(_isOver || _cardWait.IsAtEnd()) {
				return;
			}
			_isOver=true;
			Cursor=Cursors.WaitCursor;
			CardWaitL.Leave(_cardWait,_cardLeave,groupIfApproved.Visible && radioVoid.Checked);
			Cursor=Cursors.Default;
		}
	}
}
