// READS-PAYMENTS, piece P4 (docs/port-notes/READS-PAYMENTS.md, section 7): Income Transfer Manager read through the OpenPMS API: what is owed and the transfers made, each in the background.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;
using Payment=OpenPmsDentalBusiness.Payment;

namespace OpenPmsDental {
	public partial class FormIncomeTransferManage {
		///<summary>Null while the window is read from the database, as is the next one.</summary>
		private ApiListWindow<AccountChargeRows>? _apiListCharges;
		private ApiListWindow<List<Payment>>? _apiListTransfers;
		///<summary>What is drawn.</summary>
		private AccountChargeRows? _accountChargeRows;

		///<summary>What insurance paid by total goes onto the procedures as the window opens; its answer brings the charges.</summary>
		private ApiFirstSave? _apiFirstSave;
		///<summary>Why that was not done; "" for nothing to say.</summary>
		private volatile string _textNotTransferred="";
		///<summary>It made a payment, which belongs in the list of the transfers.</summary>
		private volatile bool _isPaymentMade;

		///<summary>PaymentEdit.TransferClaimsPayAsTotal without the window waiting for it. False: it is the window's to do, as the area or the claims are not the API's.</summary>
		private bool Reads_TransferClaimsFirst() {
			if(!LedgerL.IsReadThroughApi || !ClaimsOutsideRouted.IsServedNow()) {
				return false;
			}
			long patNum=_patient.PatNum;
			List<long> listPatNums=_family.GetPatNums();
			_apiFirstSave=new ApiFirstSave(() => {
				try {
					_isPaymentMade=PaymentEdit.TransferClaimsPayAsTotal(patNum,listPatNums,LOG_TRANSFER_CLAIMS).ListPaySplitsInserted.Count>0;
				}
				catch(ApplicationException ex) {//every refusal, and no answer too
					_textNotTransferred=ex.Message;
				}
			});
			return true;
		}

		///<summary>False: not read this way.</summary>
		private bool Reads_Ask() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			_apiListCharges??=new ApiListWindow<AccountChargeRows>(gridImbalances,LayoutManager,"Income Transfer Manager",AccountChargeRows.Read,Reads_Draw,() => {
				_accountChargeRows=null;
				gridImbalances.BeginUpdate();
				gridImbalances.ListGridRows.Clear();
				gridImbalances.EndUpdate();
				butTransfer.Enabled=false;
				butFIFO.Enabled=false;
			},Reads_GetKey);
			_apiListTransfers??=new ApiListWindow<List<Payment>>(gridTransfers,LayoutManager,"Income Transfer Manager, transfers",LedgerLists.ReadTransfers,FillTransfers,() => FillTransfers(new List<Payment>()),
				x => ((Payment)gridTransfers.ListGridRows[x].Tag).PayNum);
			ApiListQuestion apiListQuestion=AccountChargeRows.AskTransfer(_patient.PatNum,datePickerAsOf.Value);
			apiListQuestion.FirstSave=_apiFirstSave;
			_apiListCharges.Ask(apiListQuestion);
			Reads_AskTransfers();
			return true;
		}

		private void Reads_AskTransfers() {
			_apiListTransfers!.Ask(LedgerLists.AskTransfers(_family.GetPatNums()));
		}

		///<summary>After a save: its answer brings the charges, and the transfers are asked for again.</summary>
		private void Reads_ForgetTransfers() {
			_apiListTransfers?.Forget();
		}

		private void Reads_Draw(AccountChargeRows accountChargeRows) {
			_accountChargeRows=accountChargeRows;
			FillGridCharges();
			//With a reason why no transfer can be made the button stays on: pressed, it says it.
			bool hasProblem=accountChargeRows.Answer.Problems.Count>0;
			butTransfer.Enabled=hasProblem || accountChargeRows.Answer.CanTransfer==true;
			butFIFO.Enabled=PrefC.GetEnum<RigorousAccounting>(PrefName.RigorousAccounting)!=RigorousAccounting.EnforceFully && (hasProblem || accountChargeRows.Answer.CanTransferFifo==true);
			if(_isPaymentMade) {
				_isPaymentMade=false;
				Reads_ForgetTransfers();
				Reads_AskTransfers();
			}
			if(_textNotTransferred!="") {
				string text=_textNotTransferred;
				_textNotTransferred="";
				BeginInvoke(() => MsgBox.Show(text));//after the drawing
			}
		}

		///<summary>Of a group, its patient, provider and clinic; of a charge below it, the charge.</summary>
		private long Reads_GetKey(int index) {
			AccountEntry accountEntry=gridImbalances.ListGridRows[index].Tag as AccountEntry??((List<AccountEntry>)gridImbalances.ListGridRows[index].Tag).First();
			bool isGroup=!(gridImbalances.ListGridRows[index].Tag is AccountEntry);
			return System.HashCode.Combine(isGroup,accountEntry.PatNum,accountEntry.ProvNum,accountEntry.ClinicNum,isGroup ? "" : accountEntry.TagTypeName,isGroup ? 0 : accountEntry.PriKey);
		}
	}
}
