// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Insurance Claims read through the OpenPMS API: one question for the claims that wait and one beside it for the history, which then follow the events: a claim
// that a colleague sends leaves the list by itself. Off in this build, where the database is read. The grids are filled by the same code either way. Before claims are sent, printed or validated the list
// is asked for once more, and waited for; when it cannot be read, nothing is sent or printed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Eclaims;
using ClaimEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimEditData;
using ClaimsToSendData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimsToSendData;

namespace OpenPmsDental {
	public partial class FormClaimsSend {
		///<summary>Null: read from the database.</summary>
		private ApiScreen<ClaimsToSendQuestion,ClaimsToSendData>? _apiScreenClaims;
		private ApiScreen<ClaimHistoryQuestion,ClaimHistoryData>? _apiScreenHistory;
		private OpenPmsDental.UI.Button? _butShowOlder;
		private ScreenLoadNotice? _screenLoadNoticeClaims;
		private ScreenLoadNotice? _screenLoadNoticeHistory;
		private readonly ClaimHistoryList _claimHistoryList=new ClaimHistoryList();
		///<summary>Came while a message or another window was open over this one, perhaps of a send that is still going through the rows. Drawn when it is closed.</summary>
		private ClaimsToSendData? _claimsToSendDataPending;
		private ClaimHistoryData? _claimHistoryDataPending;
		///<summary>Somebody asked for the history: its end is shown. Else what comes by itself leaves the place and the selection.</summary>
		private bool _isHistoryToEnd;
		///<summary>Just sent: selected in the history as soon as it has them.</summary>
		private readonly HashSet<long> _hashSetClaimNumsJustSent=new HashSet<long>();

		private bool IsReadThroughApi => _apiScreenClaims!=null;

		#region Opening
		///<summary>The beginning of Load. False: not read this way.</summary>
		private bool Reads_Open() {
			if(!ClaimReads.IsOn()) {
				return false;
			}
			_tableHistory=ClaimHistoryData.MakeTable(Array.Empty<ClaimHistoryItem>());
			Reads_MakeButton();
			_screenLoadNoticeClaims=Reads_MakeNotice(gridMain);
			_screenLoadNoticeHistory=Reads_MakeNotice(gridHistory);
			ApiScreenSurroundings apiScreenSurroundings=new ApiScreenSurroundings { ActionInvoke=Reads_Invoke };
			_apiScreenClaims=new ApiScreen<ClaimsToSendQuestion,ClaimsToSendData>(apiScreenSurroundings,"Insurance Claims",(question,jsonObject) => new ClaimsToSendData(jsonObject),
				claimsToSendData => {
					_claimsToSendDataPending=claimsToSendData;
					Reads_DrawPending();
				},(state,exception) => Reads_StateChanged(_screenLoadNoticeClaims,state,exception,Lan.g(this,"The claims to send cannot be shown now.")));
			_apiScreenHistory=new ApiScreen<ClaimHistoryQuestion,ClaimHistoryData>(apiScreenSurroundings,"Insurance Claims' history",(question,jsonObject) => new ClaimHistoryData(question,jsonObject),
				claimHistoryData => {
					_claimHistoryDataPending=claimHistoryData;
					Reads_DrawPending();
				},(state,exception) => Reads_StateChanged(_screenLoadNoticeHistory,state,exception,Lan.g(this,"The history cannot be shown now.")));
			Activated+=(sender,e) => Reads_Invoke(Reads_DrawPending);//after what opened that window has gone on, not in the middle of it
			FormClosed+=(sender,e) => {
				_apiScreenClaims.Dispose();
				_apiScreenHistory.Dispose();
				_screenLoadNoticeClaims.Dispose();
				_screenLoadNoticeHistory.Dispose();
			};
			_apiScreenClaims.Ask(new ClaimsToSendQuestion());
			_apiScreenClaims.WhenShown(Reads_AfterOpening);
			return true;
		}

		private ScreenLoadNotice Reads_MakeNotice(GridOD gridOD) {
			ScreenNoticePanel screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => gridOD.Bounds);
			LayoutManager.Add(screenNoticePanel,gridOD.Parent!);
			gridOD.LocationChanged+=(sender,e) => screenNoticePanel.Place();//also when the splitter is moved
			gridOD.SizeChanged+=(sender,e) => screenNoticePanel.Place();
			return new ScreenLoadNotice(TimeProvider.System,Reads_Invoke,screenNoticePanel.SetNotice,Lan.g(this,"Loading..."));
		}

		private void Reads_Invoke(Action action) {
			if(IsHandleCreated && !IsDisposed) {
				BeginInvoke(action);
			}
		}

		///<summary>What Load does before the list when it is read from the database: the reports of the program's own connections, and the checks when the practice wants them on opening.</summary>
		private void Reads_AfterOpening() {
			if(IsDisposed) {
				return;
			}
			RetrieveReports();//what they bring to the history comes with its events
			if(PrefC.GetBool(PrefName.ClaimsSendWindowValidatesOnLoad)) {
				ValidateClaims(_claimSendQueueItemArrayQueueAll.ToList());
			}
		}

		private void Reads_StateChanged(ScreenLoadNotice? screenLoadNotice,ScreenLoadState screenLoadState,Exception? exception,string textFailed) {
			if(IsDisposed) {
				return;
			}
			screenLoadNotice!.Tell(screenLoadState,screenLoadState!=ScreenLoadState.Failed ? "" : textFailed+"\r\n"
				+ApiException.GetNoticeText(exception)+"\r\n\r\n"+Lan.g(this,"Open PMS keeps trying. The list shows here as soon as there is an answer."));
		}
		#endregion Opening

		#region What came
		private void Reads_DrawPending() {
			if(IsDisposed || !CanFocus) {
				return;
			}
			if(_claimsToSendDataPending!=null) {
				ClaimsToSendData claimsToSendData=_claimsToSendDataPending;
				_claimsToSendDataPending=null;
				Reads_Take(claimsToSendData);
			}
			if(_claimHistoryDataPending!=null) {
				_claimHistoryList.Take(_claimHistoryDataPending);
				_claimHistoryDataPending=null;
				Reads_ShowHistory();
			}
		}

		private void Reads_Take(ClaimsToSendData claimsToSendData) {
			_claimSendQueueItemArrayQueueAll=claimsToSendData.TakeOver(_claimSendQueueItemArrayQueueAll);
			_dictLegacyOpen=claimsToSendData.DictOpen;
			GridPlace gridPlace=new GridPlace(gridMain,GetKeysClaims());
			FillGrid(isRefreshRequired:false);
			gridPlace.Restore(gridMain,GetKeysClaims());
		}

		private List<string> GetKeysClaims() {
			return gridMain.ListGridRows.Select(x => ((ClaimSendQueueItem)x.Tag).ClaimNum.ToString(CultureInfo.InvariantCulture)).ToList();
		}

		private List<string> GetKeysHistory() {
			return _tableHistory.Rows.Cast<DataRow>().Select(x => x["EtransNum"].ToString()!).ToList();
		}
		#endregion What came

		#region The claims
		///<summary>Asks again; what is shown stays until the answer is there.</summary>
		private void Reads_AskClaims() {
			_apiScreenClaims!.Ask(new ClaimsToSendQuestion(),isAnew:true);
		}

		///<summary>Before something is done with the claims. False, after saying it, while they are not there.</summary>
		private bool Reads_CanUseClaims() {
			if(!IsReadThroughApi || _apiScreenClaims!.State==ScreenLoadState.Shown) {
				return true;
			}
			MsgBox.Show(this,_apiScreenClaims.State==ScreenLoadState.Failed ? "The claims to send cannot be shown now." : "The claims to send are not shown yet. Please try again in a moment.");
			return false;
		}

		///<summary>Before the history is printed. False, after saying it, while it is not there.</summary>
		private bool Reads_CanUseHistory() {
			if(!IsReadThroughApi || _apiScreenHistory!.State==ScreenLoadState.Shown) {
				return true;
			}
			MsgBox.Show(this,_apiScreenHistory.State==ScreenLoadState.Failed ? "The history cannot be shown now." : "The history is not shown yet. Please try again in a moment.");
			return false;
		}

		///<summary>The list as it is now, for the claims that are about to be sent, printed or validated; it is shown too. Those of them that still wait, not checked yet. Null: it could not be read, which was
		///said, or the user stopped it: then nothing may be sent or printed.</summary>
		private List<ClaimSendQueueItem>? Reads_RefreshSelections(List<long> listClaimNums) {
			ClaimsToSendData? claimsToSendData=null;
			try {
				if(!ClaimL.RunWaiting(Lan.g(this,"Reading the claims..."),true,null,() => claimsToSendData=ClaimListReads.ReadToSend())) {
					return null;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: the claims to send were not read again: "+ex.ToLogLine());
				MessageBox.Show(this,Lan.g(this,"The claims could not be read again, so nothing was sent or printed. Try again in a minute.")+"\r\n"+ex.Message);
				return null;
			}
			_claimsToSendDataPending=null;//older than this one
			List<ClaimSendQueueItem> listClaimSendQueueItems=claimsToSendData!.ListItems.Where(x => listClaimNums.Contains(x.ClaimNum)).Select(x => x.Copy()).ToList();
			if(listClaimSendQueueItems.Count<listClaimNums.Count) {
				MsgBox.Show(this,"WARNING: Some of the selected claims are not waiting to be sent any more.  They were sent, received, held or deleted meanwhile, and will be removed from the grid.");
			}
			Reads_Take(claimsToSendData);
			return listClaimSendQueueItems;
		}

		///<summary>Those that passed the checks, for the warnings about attachments. Empty when the user stops it.</summary>
		private List<OpenPmsApiAttachmentRequirements.ClaimToCheck> Reads_GetClaimsToCheck(List<ClaimSendQueueItem> listClaimSendQueueItems) {
			List<long> listClaimNums=listClaimSendQueueItems.Where(x => x.IsValid).Select(x => x.ClaimNum).ToList();
			List<OpenPmsApiAttachmentRequirements.ClaimToCheck> listClaimsToCheck=new List<OpenPmsApiAttachmentRequirements.ClaimToCheck>();
			if(listClaimNums.Count==0 || !ClaimL.RunWaiting(Lan.g(this,"Checking the attachments of the claims..."),true,null,
				() => listClaimsToCheck=OpenPmsApiAttachmentRequirements.ReadClaimsToCheck(listClaimNums)))
			{
				return new List<OpenPmsApiAttachmentRequirements.ClaimToCheck>();
			}
			return listClaimsToCheck;
		}

		///<summary>Of a claim that is to be deleted: its rows as they are now. False: the claim does not exist any more, or it could not be read; it was said.</summary>
		private bool TryReadToDelete(long claimNum,out OpenPmsDentalBusiness.Claim? claim,out List<OpenPmsDentalBusiness.ClaimProc> listClaimProcs) {
			claim=null;
			listClaimProcs=new List<OpenPmsDentalBusiness.ClaimProc>();
			try {
				if(!IsReadThroughApi) {
					claim=Claims.GetClaim(claimNum);
					listClaimProcs=ClaimProcs.RefreshForClaim(claimNum);
				}
				else {
					ClaimEditData? claimEditData=ClaimReads.Read(claimNum);
					claim=claimEditData?.Claim.Copy();
					listClaimProcs=claimEditData?.LoadData.ListClaimProcs.FindAll(x => x.ClaimNum==claimNum)??listClaimProcs;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: claim "+claimNum+" not read before it is deleted: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
				return false;
			}
			if(claim==null) {
				MsgBox.Show(this,"Claim has been deleted by another user.");
				FillGrid();
				return false;
			}
			return true;
		}
		#endregion The claims

		#region The history
		///<summary>isOwnChange: something in it was changed here.</summary>
		private void Reads_AskHistory(DateTime dateFrom,DateTime dateTo,List<EtransType> listEtransTypes,bool isOwnChange) {
			_isHistoryToEnd=!isOwnChange;
			if(isOwnChange) {
				_claimHistoryList.ForgetOlder();
			}
			_apiScreenHistory!.Ask(new ClaimHistoryQuestion(dateFrom,dateTo,listEtransTypes),isAnew:true);
		}

		private void Reads_ShowHistory() {
			GridPlace gridPlace=new GridPlace(gridHistory,GetKeysHistory());
			_tableHistory=ClaimHistoryData.MakeTable(_claimHistoryList.GetItems());
			ShowHistory();
			gridPlace.Restore(gridHistory,GetKeysHistory());
			bool isJustSentShown=false;
			for(int i=0;i<_tableHistory.Rows.Count;i++) {
				bool isJustSent=_hashSetClaimNumsJustSent.Contains(PIn.Long(_tableHistory.Rows[i]["ClaimNum"].ToString()));
				isJustSentShown|=isJustSent;
				if(isJustSent) {
					gridHistory.SetSelected(i,true);
				}
			}
			if(isJustSentShown) {
				_hashSetClaimNumsJustSent.Clear();
			}
			if(_isHistoryToEnd || isJustSentShown) {
				gridHistory.ScrollToEnd();
			}
			_isHistoryToEnd=false;
			_butShowOlder!.Visible=_claimHistoryList.DateNext!=null;
		}

		///<summary>There only while there are older ones: the API answers the newest thousand.</summary>
		private void Reads_MakeButton() {
			_butShowOlder=new OpenPmsDental.UI.Button { Name="butShowOlder",Text=Lan.g(this,"Show Older"),Visible=false,
				Bounds=new Rectangle(dateRangePicker.Right+LayoutManager.Scale(8),dateRangePicker.Top,LayoutManager.Scale(92),LayoutManager.Scale(24)) };
			_butShowOlder.Click+=(sender,e) => Reads_ShowOlder();
			LayoutManager.Add(_butShowOlder,panelHistory);
		}

		private void Reads_ShowOlder() {
			ClaimHistoryQuestion? claimHistoryQuestion=_claimHistoryList.GetQuestionOlder();
			if(claimHistoryQuestion==null) {
				return;
			}
			ClaimHistoryData? claimHistoryData=null;
			try {
				if(!ClaimL.RunWaiting(Lan.g(this,"Reading the older transactions..."),true,null,() => claimHistoryData=ClaimListReads.ReadHistory(claimHistoryQuestion))) {
					return;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: older transactions were not read: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
				return;
			}
			if(_claimHistoryList.TakeOlder(claimHistoryData!)) {
				Reads_ShowHistory();
				gridHistory.ScrollValue=0;
			}
		}
		#endregion The history
	}
}
