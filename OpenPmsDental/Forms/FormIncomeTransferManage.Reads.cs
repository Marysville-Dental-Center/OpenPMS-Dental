// READS-PAYMENTS, piece P4 (docs/port-notes/READS-PAYMENTS.md, section 7): Income Transfer Manager read through the OpenPMS API: what is owed and the transfers made, each in the background.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;

namespace OpenPmsDental {
	public partial class FormIncomeTransferManage {
		///<summary>Null while the window is read from the database, as is the next one.</summary>
		private ApiListWindow<AccountChargeRows>? _apiListCharges;
		///<summary>What the grid of the transfers says while it has none.</summary>
		private ScreenLoadNotice? _screenLoadNoticeTransfers;
		///<summary>False: they are to be read again.</summary>
		private bool _areTransfersAsked;
		private bool _isReadingTransfers;
		///<summary>What is drawn.</summary>
		private AccountChargeRows? _accountChargeRows;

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
			_apiListCharges.Ask(AccountChargeRows.AskTransfer(_patient.PatNum,datePickerAsOf.Value));
			if(!_areTransfersAsked) {
				Reads_AskTransfers();
			}
			return true;
		}

		///<summary>After a save: its answer brings the charges, and the transfers are asked for again.</summary>
		private void Reads_ForgetTransfers() {
			_areTransfersAsked=false;
		}

		///<summary>The API does not say when this list has changed. A transfer changes the charges, so it is also asked for with each new answer of them.</summary>
		private async void Reads_AskTransfers() {
			try {
				_areTransfersAsked=true;
				_isReadingTransfers=true;
				if(_screenLoadNoticeTransfers==null) {
					ScreenNoticePanel screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => gridTransfers.Bounds) { Anchor=gridTransfers.Anchor };
					LayoutManager.Add(screenNoticePanel,gridTransfers.Parent!);
					_screenLoadNoticeTransfers=new ScreenLoadNotice(TimeProvider.System,x => gridTransfers.BeginInvoke(x),screenNoticePanel.SetNotice,Lan.g(this,"Loading..."));
					gridTransfers.Disposed+=(sender,e) => _screenLoadNoticeTransfers.Dispose();
					FillTransfers(new List<Payment>());
					_screenLoadNoticeTransfers.Tell(ScreenLoadState.Loading);
				}
				long[] arrayPatNums=_family.GetPatNums().ToArray();
				(List<Payment>? listPayments,string textFailed)=await LedgerL.TryReadAsync(() => LedgerLists.GetTransfers(arrayPatNums));
				_isReadingTransfers=false;
				if(IsDisposed || gridTransfers.IsDisposed) {
					return;
				}
				if(!_areTransfersAsked) {//something was saved meanwhile
					Reads_AskTransfers();
					return;
				}
				if(listPayments==null) {
					_areTransfersAsked=false;
					FillTransfers(new List<Payment>());
					_screenLoadNoticeTransfers.Tell(ScreenLoadState.Failed,Lan.g(this,"The transfers cannot be shown now.")+"\r\n"+textFailed);
					return;
				}
				long payNumSelected=gridTransfers.SelectedTags<Payment>().FirstOrDefault()?.PayNum??0;
				FillTransfers(listPayments);
				int index=gridTransfers.ListGridRows.FindIndex(x => ((Payment)x.Tag).PayNum==payNumSelected);
				if(index>=0) {
					gridTransfers.SetSelected(index,true);
				}
				_screenLoadNoticeTransfers.Tell(ScreenLoadState.Shown);
			}
			catch(Exception ex) {
				_isReadingTransfers=false;
				FriendlyException.Show(Lan.g(this,"The transfers cannot be shown now."),ex);
			}
		}

		private void Reads_Draw(AccountChargeRows accountChargeRows) {
			bool isNew=_accountChargeRows!=null && _accountChargeRows!=accountChargeRows;//not the first ones, and not the same ones drawn in another way
			_accountChargeRows=accountChargeRows;
			FillGridCharges();
			//With a reason why no transfer can be made the button stays on: pressed, it says it.
			bool hasProblem=accountChargeRows.Answer.Problems.Count>0;
			butTransfer.Enabled=hasProblem || accountChargeRows.Answer.CanTransfer==true;
			butFIFO.Enabled=PrefC.GetEnum<RigorousAccounting>(PrefName.RigorousAccounting)!=RigorousAccounting.EnforceFully && (hasProblem || accountChargeRows.Answer.CanTransferFifo==true);
			if((isNew && !_isReadingTransfers) || !_areTransfersAsked) {
				Reads_AskTransfers();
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
