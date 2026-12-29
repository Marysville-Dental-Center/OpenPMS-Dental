// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Edit Claim's lock through the OpenPMS API, while the claim is read there. The words and the band are those of FormClaimEdit.BesideProgram.cs. The claim is taken
// while the window opens: nobody waits for it, and without an answer the window works as before, without a hold. One that waits hears at once when the claim is free, and asks from time to time as well.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		private bool _isLockClosed;
		///<summary>While one is asked about the hold, no second one is.</summary>
		private bool _isLockAsking;
		///<summary>Only of a window that waits.</summary>
		private ApiScreen<ClaimEditLockQuestion,ClaimEditLockState>? _apiScreenLock;

		private async void LockReads_Take() {
			long claimNum=_claim.ClaimNum;
			bool isRefused=false;
			ClaimEditLockState? claimEditLockState=await LockReads_Ask("taken",() => ClaimEditLockCalls.Take(claimNum),ex => isRefused=IsLockRefused(ex));
			if(claimEditLockState==null) {
				if(isRefused && !_isLockClosed && !IsDisposed) {
					Lock_MakeReadOnly();
				}
				return;
			}
			if(_isLockClosed || IsDisposed) {
				if(claimEditLockState.IsMine) {
					await LockReads_Ask("given back",() => {
						ClaimEditLockCalls.GiveBack(claimNum);
						return claimEditLockState;
					});
				}
				return;
			}
			if(!claimEditLockState.IsMine && claimEditLockState.Holder==null) {
				return;
			}
			_timerLock=new Timer { Interval=claimEditLockState.KeepSeconds*1000 };
			_timerLock.Tick+=Lock_TimerTick;
			_timerLock.Start();
			if(claimEditLockState.IsMine) {
				_isLockHeld=true;
				return;
			}
			Lock_MakeReadOnly();
			Lock_ShowHeld(claimEditLockState.Holder!);
			_apiScreenLock=new ApiScreen<ClaimEditLockQuestion,ClaimEditLockState>(new ApiScreenSurroundings { ActionInvoke=x => BeginInvoke(x) },"Edit Claim's lock",
				(x,y) => new ClaimEditLockState(ApiOperations.GetClaimEditLock,y),LockReads_ShowHolder,(x,y) => { });
			_apiScreenLock.Ask(new ClaimEditLockQuestion(claimNum));
		}

		///<summary>The user may see the claim and not change it, which the window did not know when it opened: it is shown only, as one that is so from the start, without a word.</summary>
		private static bool IsLockRefused(Exception ex) {
			return ex is ApiException apiException && apiException.Status==403;
		}

		///<summary>Off the window's thread. Null: no answer, which the log says.</summary>
		private async System.Threading.Tasks.Task<ClaimEditLockState?> LockReads_Ask(string what,Func<ClaimEditLockState> func,Action<ApiException>? actionFailed=null) {
			try {
				return await System.Threading.Tasks.Task.Run(func);
			}
			catch(ApiException ex) {
				ApiLog.Write("Edit Claim lock for claim "+_claim.ClaimNum+" not "+what+": "+ex.ToLogLine());
				actionFailed?.Invoke(ex);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Edit Claim lock for claim "+_claim.ClaimNum+" not "+what+": "+ex.GetType().Name);
			}
			return null;
		}

		private async void LockReads_Tick() {
			if(!_isLockHeld) {
				_apiScreenLock?.Ask(new ClaimEditLockQuestion(_claim.ClaimNum),isAnew:true);
				return;
			}
			if(_isLockAsking) {
				return;
			}
			long claimNum=_claim.ClaimNum;
			_isLockAsking=true;
			ClaimEditLockState? claimEditLockState=await LockReads_Ask("kept",() => ClaimEditLockCalls.Keep(claimNum));
			_isLockAsking=false;
			if(claimEditLockState==null || claimEditLockState.IsMine || !_isLockHeld || _isLockClosed || IsDisposed) {
				return;
			}
			_isLockHeld=false;
			Lock_MakeReadOnly();
			Lock_ShowBand(ClaimEditLocks.TEXT_LOST,isEditNow:false,isRelease:false);
		}

		///<summary>For a window that waits. It never takes the claim by itself: two people who wait would race.</summary>
		private void LockReads_ShowHolder(ClaimEditLockState claimEditLockState) {
			if(_isLockClosed || IsDisposed) {
				return;
			}
			if(claimEditLockState.Holder!=null) {
				if(claimEditLockState.Holder.ForkRecordLockNum!=_recordLockOther?.ForkRecordLockNum) {
					Lock_ShowHeld(claimEditLockState.Holder);
				}
			}
			else if(_recordLockOther!=null) {
				Lock_ShowFreed(_recordLockOther);
			}
		}
	}
}
