// READS-INSPAY (docs/port-notes/READS-INSPAY.md): Edit Deposit Slip read through the OpenPMS API: a deposit with its payments and its accounting transaction (getDepositWhole), or the payments that a new one is made
// of (getNewDepositEdit). With the area off, the database is read. What is typed and marked is the user's: nothing that changes elsewhere fills it in again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;

namespace OpenPmsDental {
	public partial class FormDepositEdit {
		private ReadsNotice? _readsNotice;
		///<summary>For a stored deposit. Null: read from the database.</summary>
		private ApiScreen<DepositQuestion,DepositData>? _apiScreenDeposit;
		///<summary>For a new deposit. Null: read from the database.</summary>
		private ApiScreen<NewDepositQuestion,NewDepositData>? _apiScreenNew;
		///<summary>Whose payments are in the two lists.</summary>
		private DepositAnswer? _depositAnswer;
		private bool _isFilled;
		///<summary>A new deposit: the payments were asked for by the user and have not come yet.</summary>
		private bool _isAskedFor;
		///<summary>A new deposit that was printed: what was marked then is on it, also when its types are not chosen any more.</summary>
		private readonly HashSet<long> _hashSetPayNumsPrinted=new HashSet<long>();
		private readonly HashSet<long> _hashSetClaimPaymentNumsPrinted=new HashSet<long>();

		private bool IsReadThroughApi => DepositReads.IsOn();

		#region A stored deposit
		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!IsReadThroughApi) {
				return false;
			}
			_readsNotice=new ReadsNotice(this,PanelClient,LayoutManager,Lan.g(this,IsNew ? "The payments for a deposit cannot be shown now." : "The deposit cannot be shown now."));
			FormClosed+=(sender,e) => {
				_apiScreenDeposit?.Dispose();
				_apiScreenNew?.Dispose();
				_readsNotice.Dispose();
			};
			if(IsNew) {
				_apiScreenNew=new ApiScreen<NewDepositQuestion,NewDepositData>(new ApiScreenSurroundings { ActionInvoke=_readsNotice.Invoke },"New deposit",(x,y) => new NewDepositData(y),Reads_DrawNew,_readsNotice.Tell);
				return false;//the window fills itself, and FillGrids asks for the payments
			}
			_readsNotice.Hold();
			_apiScreenDeposit=new ApiScreen<DepositQuestion,DepositData>(new ApiScreenSurroundings { ActionInvoke=_readsNotice.Invoke },"Deposit",(x,y) => new DepositData(x,y),Reads_DrawDeposit,Reads_StateChanged);
			_apiScreenDeposit.Ask(new DepositQuestion(_depositCur.DepositNum));
			_apiScreenDeposit.WhenShown(Reads_Fill);
			return true;
		}

		private void Reads_StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(IsDisposed || _isFilled) {
				return;//what is shown stays, and it is asked for again by itself
			}
			if(screenLoadState==ScreenLoadState.Failed && exception is ApiException apiException && apiException.Status==404) {
				_readsNotice!.Invoke(() => {
					if(!IsDisposed) {
						MsgBox.Show(this,"The deposit does not exist any more.");
						DialogResult=DialogResult.Cancel;
						Close();
					}
				});
				return;
			}
			_readsNotice!.Tell(screenLoadState,exception);
		}

		private void Reads_Fill() {
			if(IsDisposed || _isFilled || _apiScreenDeposit?.Shown==null) {
				return;
			}
			_depositAnswer=_apiScreenDeposit.Shown;
			_depositCur=_apiScreenDeposit.Shown.Deposit.Copy();
			_depositOld=_depositCur.Copy();
			OpeningWindow.Fill(this,() => {
				_readsNotice!.Release();
				LoadDeposit();
				_isFilled=true;
			},_readsNotice!.Hold);
		}

		///<summary>What was changed elsewhere meanwhile shows in the lists of payments. The fields are the user's; Save finds out what else was changed.</summary>
		private void Reads_DrawDeposit(DepositData depositData) {
			if(IsDisposed || !_isFilled) {
				return;
			}
			_depositAnswer=depositData;
			FillGrids();
			Search();
			ComputeAmt();
		}
		#endregion A stored deposit

		#region A new deposit
		///<summary>The payments that can be put on a new deposit. False: not read this way.</summary>
		private bool Reads_AskNew(DateTime dateFrom,List<long> listPayTypes,List<long> listInsPayTypes) {
			if(_apiScreenNew==null) {
				return false;
			}
			if(listPayTypes.Count==0 && listInsPayTypes.Count==0) {//left out they would mean every type
				_apiScreenNew.Leave();
				_isAskedFor=false;
				_readsNotice!.Release();
				_readsNotice.Tell(ScreenLoadState.Shown,null);//Leave tells no state
				Reads_TakeNew(new List<Payment>(),new List<ClaimPayment>());
				return true;
			}
			_isAskedFor=true;
			_readsNotice!.Hold();//what is marked now is not what the lists will have
			long depositNum=_hasBeenSavedToDB ? _depositCur.DepositNum : 0;
			_apiScreenNew.Ask(new NewDepositQuestion(dateFrom,Math.Max(0,comboClinic.ClinicNumSelected),depositNum,listPayTypes,listInsPayTypes),isAnew:true);
			return true;
		}

		private void Reads_DrawNew(NewDepositData newDepositData) {
			if(IsDisposed) {
				return;
			}
			(List<Payment> listPayments,List<ClaimPayment> listClaimPayments)=Reads_GetOfTypes(newDepositData);
			if(!_isAskedFor) {//only that something changed: the marks are the user's
				Reads_SetTitle(gridPat,!Reads_GetFacts(listPayments).SequenceEqual(Reads_GetFacts(_listPaymentsPat)));
				Reads_SetTitle(gridIns,!Reads_GetFacts(listClaimPayments).SequenceEqual(Reads_GetFacts(_listClaimPayments)));
				return;
			}
			_isAskedFor=false;
			_depositAnswer=newDepositData;
			_bankAccountInfoGiven=newDepositData.BankAccountInfo;
			textBankAccountInfo.Text=_bankAccountInfoGiven;
			_readsNotice!.Release();
			Reads_TakeNew(listPayments,listClaimPayments);
		}

		///<summary>What was printed is on the slip since then, which is no change from elsewhere.</summary>
		private IEnumerable<(long,double)> Reads_GetFacts(List<Payment> listPayments) {
			return listPayments.Where(x => !_hashSetPayNumsPrinted.Contains(x.PayNum)).Select(x => (x.PayNum,x.PayAmt));
		}

		private IEnumerable<(long,double)> Reads_GetFacts(List<ClaimPayment> listClaimPayments) {
			return listClaimPayments.Where(x => !_hashSetClaimPaymentNumsPrinted.Contains(x.ClaimPaymentNum)).Select(x => (x.ClaimPaymentNum,x.CheckAmt));
		}

		///<summary>A kind of which no type is chosen shows nothing: the answer has every type of it then.</summary>
		private (List<Payment>,List<ClaimPayment>) Reads_GetOfTypes(NewDepositData newDepositData) {
			bool hasPayTypes=listPayType.SelectedIndices.Count>0;
			bool hasInsPayTypes=listInsPayType.SelectedIndices.Count>0;
			return (newDepositData.ListPayments.Where(x => hasPayTypes || _hashSetPayNumsPrinted.Contains(x.PayNum)).ToList(),
				newDepositData.ListClaimPayments.Where(x => hasInsPayTypes || _hashSetClaimPaymentNumsPrinted.Contains(x.ClaimPaymentNum)).ToList());
		}

		///<summary>All are marked, but those that the user had not marked before.</summary>
		private void Reads_TakeNew(List<Payment> listPayments,List<ClaimPayment> listClaimPayments) {
			HashSet<long> hashSetPayNumsOff=Enumerable.Range(0,gridPat.ListGridRows.Count).Except(gridPat.SelectedIndices).Select(x => _listPaymentsPat[x].PayNum).ToHashSet();
			HashSet<long> hashSetClaimPaymentNumsOff=Enumerable.Range(0,gridIns.ListGridRows.Count).Except(gridIns.SelectedIndices).Select(x => _listClaimPayments[x].ClaimPaymentNum).ToHashSet();
			_listPaymentsPat=listPayments;
			_listClaimPayments=listClaimPayments;
			DrawGrids();
			Reads_SetTitle(gridPat,isChanged:false);
			Reads_SetTitle(gridIns,isChanged:false);
			for(int i=0;i<listPayments.Count;i++) {
				gridPat.SetSelected(i,!hashSetPayNumsOff.Contains(listPayments[i].PayNum));
			}
			for(int i=0;i<listClaimPayments.Count;i++) {
				gridIns.SetSelected(i,!hashSetClaimPaymentNumsOff.Contains(listClaimPayments[i].ClaimPaymentNum));
			}
			ComputeAmt();
		}

		private void Reads_SetTitle(GridOD gridOD,bool isChanged) {
			string changed=" - "+Lan.g(this,"changed meanwhile, click Refresh");
			string title=gridOD.Title.EndsWith(changed,StringComparison.Ordinal) ? gridOD.Title.Substring(0,gridOD.Title.Length-changed.Length) : gridOD.Title;
			gridOD.Title=title+(isChanged ? changed : "");
			gridOD.Invalidate();
		}

		///<summary>The slip was saved so that it can be printed.</summary>
		private void Reads_NotePrinted(List<Payment> listPayments,List<ClaimPayment> listClaimPayments) {
			_hashSetPayNumsPrinted.Clear();
			_hashSetPayNumsPrinted.UnionWith(listPayments.Select(x => x.PayNum));
			_hashSetClaimPaymentNumsPrinted.Clear();
			_hashSetClaimPaymentNumsPrinted.UnionWith(listClaimPayments.Select(x => x.ClaimPaymentNum));
		}
		#endregion A new deposit

		///<summary>The slip that is printed, with the deposit as it is stored now. Null: it could not be read, which was said.</summary>
		private DepositData? Reads_ReadForSlip() {
			try {
				return DepositReads.Read(_depositCur.DepositNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-INSPAY: deposit "+_depositCur.DepositNum+" not read for its slip: "+ex.ToLogLine());
				MessageBox.Show(this,Lan.g(this,"The deposit could not be read, so its slip cannot be made now. Try again.")+"\r\n"+ex.Message);
				return null;
			}
		}
	}
}
