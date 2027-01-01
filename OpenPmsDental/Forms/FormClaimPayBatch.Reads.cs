// READS-INSPAY (docs/port-notes/READS-INSPAY.md): an insurance payment with its claims read through the OpenPMS API (getClaimPaymentEdit), and the claims that could be put on it (listOutstandingClaims). Off in
// this build, where the database is read. Both follow what is changed anywhere. After a save of the window nothing is asked for: the save brings the payment with it.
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
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ClaimPaySplit=OpenPmsDentalBusiness.ClaimPaySplit;

namespace OpenPmsDental {
	public partial class FormClaimPayBatch {
		///<summary>Null: read from the database.</summary>
		private ApiScreen<InsurancePaymentQuestion,InsurancePaymentData>? _apiScreenPayment;
		///<summary>Null: the list below isn't shown.</summary>
		private ApiPagedScreen<OutstandingClaimsQuestion,OutstandingClaimsData>? _apiPagedScreenOut;
		private ReadsNotice? _readsNotice;
		private ReadsNotice? _readsNoticeOut;
		private bool _isFilled;
		///<summary>What the list below was made of. An answer without its older claims doesn't take the place of a whole one.</summary>
		private OutstandingClaimsData? _outstandingClaimsData;
		///<summary>Somebody asked for the list below anew: what they detached is in it then.</summary>
		private bool _isOutAsked;
		///<summary>The selected row while claims are being attached from the list below: the row that takes its place is selected. -1: none.</summary>
		private int _indexAttaching=-1;
		private long _claimNumAttaching;
		private bool _isSaved;
		///<summary>The payment as it is while the window closes; null: it doesn't exist any more.</summary>
		private InsurancePaymentData? _insurancePaymentDataClosing;
		///<summary>Save has just read it.</summary>
		private bool _isClosingRead;

		private bool IsReadThroughApi => InsurancePaymentReads.IsOn();

		///<summary>The window is open and its payment has not come yet.</summary>
		private bool IsReadsWaiting => _apiScreenPayment!=null && !_isFilled;

		#region Asking
		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!IsReadThroughApi) {
				return false;
			}
			_readsNotice=new ReadsNotice(this,PanelClient,LayoutManager,Lan.g(this,"The insurance payment cannot be shown now."));
			_readsNotice.Hold();
			_apiScreenPayment=new ApiScreen<InsurancePaymentQuestion,InsurancePaymentData>(new ApiScreenSurroundings { ActionInvoke=_readsNotice.Invoke },"Insurance payment",
				(x,y) => new InsurancePaymentData(x,y),Reads_Draw,Reads_StateChanged);
			FormClosed+=(sender,e) => {
				_apiScreenPayment.Dispose();
				_apiPagedScreenOut?.Dispose();
				_readsNotice.Dispose();
				_readsNoticeOut?.Dispose();
			};
			_apiScreenPayment.Ask(new InsurancePaymentQuestion(_claimPayment.ClaimPaymentNum));
			_apiScreenPayment.WhenShown(Reads_Fill);
			return true;
		}

		///<summary>FillGrids. False: not read this way.</summary>
		private bool Reads_FillGrids(bool doRefreshOutstandingClaims) {
			if(!IsReadThroughApi) {
				return false;
			}
			if(!_isFilled) {
				return true;//Reads_Fill draws
			}
			//A save through the API brought the payment with it. Saved past the API, nothing says that something changed.
			_apiScreenPayment!.Ask(new InsurancePaymentQuestion(_claimPayment.ClaimPaymentNum),isAnew:_isSaved ? !ApiClaims.IsClaimsAreaServed() : doRefreshOutstandingClaims);
			_isSaved=false;
			if(_apiPagedScreenOut==null) {
				return true;
			}
			if(doRefreshOutstandingClaims) {
				_isOutAsked=true;
				_apiPagedScreenOut.Ask(new OutstandingClaimsQuestion(textCarrier.Text),isAnew:true);
			}
			else if(_outstandingClaimsData!=null) {
				Reads_DrawOut();
			}
			return true;
		}

		///<summary>Around what the window or a dialog over it saves: the answer brings the payment. Null, which using takes, when it is read from the database.</summary>
		private ApiSaveScope? Reads_BeginSaves() {
			_isSaved=true;
			return ApiSaveScope.For(_apiScreenPayment?.Saved);
		}

		private InsurancePaymentData? Reads_GetShown() {
			return _apiScreenPayment?.Shown;
		}
		#endregion Asking

		#region The payment and its claims
		private void Reads_StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(IsDisposed || _isFilled) {
				return;//what is shown stays, and it is asked for again by itself
			}
			if(screenLoadState==ScreenLoadState.Failed && exception is ApiException apiException && apiException.Status==404) {
				_readsNotice!.Invoke(Reads_SayGone);
				return;
			}
			_readsNotice!.Tell(screenLoadState,exception);
		}

		private void Reads_SayGone() {
			if(IsDisposed || DialogResult==DialogResult.Abort) {
				return;
			}
			DialogResult=DialogResult.Abort;//first: the window may be closed while the message is open
			MsgBox.Show(this,"Claim payment does not exist.");
			if(!IsDisposed && !Modal) {
				Close();
			}
		}

		///<summary>The first answer fills the window (Reads_Fill), the later ones what may have changed.</summary>
		private void Reads_Draw(InsurancePaymentData insurancePaymentData) {
			if(!IsDisposed && _isFilled) {
				Reads_ShowPayment(insurancePaymentData);
			}
		}

		private void Reads_Fill() {
			if(IsDisposed || _isFilled || _apiScreenPayment?.Shown==null) {
				return;
			}
			InsurancePaymentData insurancePaymentData=_apiScreenPayment.Shown;
			void fill() {
				_readsNotice!.Release();
				_claimPayment=insurancePaymentData.CopyPayment();
				LoadPayment();
				_isFilled=true;
				Reads_ShowPayment(insurancePaymentData);
			}
			if(IsFromClaim && IsNew) {//its Cancel deletes the payment: it is never closed by itself, and stays as it is
				fill();
			}
			else {
				OpeningWindow.Fill(this,fill,() => {
					_isFilled=false;
					_readsNotice!.Hold();
				});
			}
			if(!_isFilled || !HasGridOut()) {
				return;
			}
			_readsNoticeOut=new ReadsNotice(this,gridOut,LayoutManager,Lan.g(this,"The outstanding claims cannot be shown now."));
			_apiPagedScreenOut=new ApiPagedScreen<OutstandingClaimsQuestion,OutstandingClaimsData>(new ApiScreenSurroundings { ActionInvoke=_readsNoticeOut.Invoke },"Outstanding claims",
				(x,y) => new OutstandingClaimsData(x,y),Reads_OutCame,Reads_OutCameAll,_readsNoticeOut.Tell);
			_isOutAsked=true;
			_apiPagedScreenOut.Ask(new OutstandingClaimsQuestion(textCarrier.Text));
		}

		private void Reads_ShowPayment(InsurancePaymentData insurancePaymentData) {
			_claimPayment=insurancePaymentData.CopyPayment();
			FillClaimPayment();
			ShowEob(insurancePaymentData.HasEob);
			List<long> listClaimNumsSelected=gridAttached.SelectedTags<ClaimPaySplit>().Select(x => x.ClaimNum).ToList();
			int scrollValue=gridAttached.ScrollValue;
			_listClaimsAttached=insurancePaymentData.ListClaims.ToList();
			DrawGridAttached();
			gridAttached.ScrollValue=scrollValue;
			Reads_Select(gridAttached,_listClaimsAttached,listClaimNumsSelected);
			if(_outstandingClaimsData!=null) {
				Reads_DrawOut();//without the claims that are on the payment
			}
		}

		private static void Reads_Select(GridOD gridOD,List<ClaimPaySplit> listClaimPaySplits,List<long> listClaimNumsSelected) {
			for(int i=0;i<gridOD.ListGridRows.Count;i++) {
				if(gridOD.ListGridRows[i].Tag is ClaimPaySplit claimPaySplit && listClaimNumsSelected.Contains(claimPaySplit.ClaimNum)) {
					gridOD.SetSelected(i);
				}
			}
		}
		#endregion The payment and its claims

		#region The outstanding claims
		///<summary>The newest of them, or all.</summary>
		private void Reads_OutCame(OutstandingClaimsData outstandingClaimsData) {
			if(IsDisposed || (!_isOutAsked && outstandingClaimsData.IsOlderLeft && _outstandingClaimsData?.IsOlderLeft==false)) {
				return;//the whole list stays until the whole new one is there
			}
			Reads_TakeOut(outstandingClaimsData);
		}

		private void Reads_OutCameAll(OutstandingClaimsData outstandingClaimsData) {
			if(!IsDisposed) {
				Reads_TakeOut(outstandingClaimsData);
			}
		}

		private void Reads_TakeOut(OutstandingClaimsData outstandingClaimsData) {
			if(_isOutAsked) {
				_isOutAsked=false;
				_listDetachedClaims.Clear();
			}
			_outstandingClaimsData=outstandingClaimsData;
			Reads_DrawOut();
		}

		///<summary>What came, without the claims that are on the payment, and with those that were taken off it here.</summary>
		private void Reads_DrawOut() {
			List<long> listClaimNumsSelected=gridOut.SelectedTags<ClaimPaySplit>().Select(x => x.ClaimNum).ToList();
			int scrollValue=gridOut.ScrollValue;
			HashSet<long> hashSetClaimNumsAttached=_listClaimsAttached.Select(x => x.ClaimNum).ToHashSet();
			_listClaimsOutstanding=_outstandingClaimsData!.ListClaims.Concat(_listDetachedClaims).Where(x => !hashSetClaimNumsAttached.Contains(x.ClaimNum)).GroupBy(x => x.ClaimNum).Select(x => x.First()).ToList();
			DrawGridOut();
			gridOut.Title=Lan.g(this,"All Outstanding Claims")+(_outstandingClaimsData.IsOlderLeft ? " - "+Lan.g("ReadsNotice","the older ones are still loading") : "");
			gridOut.ScrollValue=scrollValue;
			Reads_Select(gridOut,_listClaimsOutstanding,listClaimNumsSelected);
			if(_indexAttaching<0 || _outstandingClaimsData.IsOlderLeft || _listClaimsOutstanding.Any(x => x.ClaimNum==_claimNumAttaching)) {
				return;
			}
			//The claim that was attached is gone from the list, whichever of the two answers came first: the row in its place is selected.
			if(gridOut.SelectedIndices.Length==0) {
				gridOut.SetSelected(_indexAttaching);
			}
			_indexAttaching=-1;
		}

		///<summary>Before the selected claims are attached: which row it was.</summary>
		private void Reads_BeginAttach() {
			_indexAttaching=gridOut.GetSelectedIndex();
			_claimNumAttaching=gridOut.SelectedTags<ClaimPaySplit>().Select(x => x.ClaimNum).FirstOrDefault();
		}

		///<summary>Attaches the claims below the attached ones: all in one call. textNone: what is said when one of them has nothing to attach. False: not this way, nothing was done.</summary>
		private bool Reads_TryAttach(List<long> listClaimNums,string textNone) {
			if(!IsReadThroughApi) {
				return false;
			}
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
				List<long> listAttached=ClaimsEditRouted.AttachClaimsInOne(_claimPayment.ClaimPaymentNum,listClaimNums,gridAttached.ListGridRows.Count+1,
					() => InsurancePaymentReads.Read(_claimPayment.ClaimPaymentNum).ListClaims.Select(x => x.ClaimNum));
				if(listAttached.Count<listClaimNums.Distinct().Count()) {
					MsgBox.Show(this,textNone);
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: attachClaimsToClaimPayment to payment "+_claimPayment.ClaimPaymentNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
			}
			return true;
		}
		#endregion The outstanding claims

		#region Closing
		///<summary>The payment as it is now, for the comparison of its amount with that of its claims. False: it could not be read, which was said.</summary>
		private bool Reads_TryReadForClosing() {
			if(!IsReadThroughApi) {
				return true;
			}
			if(_isClosingRead) {
				_isClosingRead=false;
				return true;
			}
			try {
				_insurancePaymentDataClosing=InsurancePaymentReads.Read(_claimPayment.ClaimPaymentNum,hasSecondaryClaims:_claimPayment.IsPartial && !PrefC.GetBool(PrefName.PromptForSecondaryClaim));
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-INSPAY: insurance payment "+_claimPayment.ClaimPaymentNum+" not read again: "+ex.ToLogLine());
				MessageBox.Show(this,Lan.g(this,"The insurance payment could not be read again, so it stays as it is. To finish it, open it again later.")+"\r\n"+ex.Message);
				return false;
			}
		}

		///<summary>False: not this way. The families are found by the patients.</summary>
		private bool Reads_RunAging() {
			if(!IsReadThroughApi || !StatementRunL.IsApiWay()) {
				return false;
			}
			StatementRunL.UpdateAging(this,(_insurancePaymentDataClosing?.ListClaims.ToList()??_listClaimsAttached).Select(x => x.PatNum).ToList());
			return true;
		}
		#endregion Closing
	}
}
