// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): the open claim, without its window. When it is asked for again is as for every screen: ApiScreen. Beside that, a save of the window that answers with the claim
// gives it at once to the code that goes on after the save, which has always read the claim again there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.Json.Nodes;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>All methods are called on the window's thread, and it calls the window there.</summary>
	public sealed class ClaimEditScreen:IApiSavedScreen,IDisposable {
		private readonly long _claimNum;
		private readonly ApiScreen<ClaimEditQuestion,ClaimEditData> _apiScreen;
		private readonly object _lock=new object();
		///<summary>The thread on which a save's answer is being read; 0 for none.</summary>
		private int _threadIdSave;
		///<summary>As the claim is after the window's last save, or as it was read just before one. Null: not known.</summary>
		private ClaimEditData? _claimEditDataKept;
		///<summary>A save went out since BeginSaves, so what is kept is of after it.</summary>
		private bool _isAfterSave;

		///<param name="actionDraw">It must not save or show a message: what comes after the drawing goes through WhenShown.</param>
		///<param name="actionState">As of ApiScreen.</param>
		public ClaimEditScreen(long claimNum,ApiScreenSurroundings apiScreenSurroundings,Action<ClaimEditData> actionDraw,Action<ScreenLoadState,Exception?> actionState) {
			_claimNum=claimNum;
			_apiScreen=new ApiScreen<ClaimEditQuestion,ClaimEditData>(apiScreenSurroundings,"Edit Claim",Read,actionDraw,actionState);
		}

		public ScreenLoadState State => _apiScreen.State;

		///<summary>The newest answer that was drawn; null before the first.</summary>
		public ClaimEditData? Shown => _apiScreen.Shown;

		public void Ask(bool isAnew=false) {
			_apiScreen.Ask(new ClaimEditQuestion(_claimNum),isAnew);
		}

		///<summary>Does it once the claim is shown, never before this returns.</summary>
		public void WhenShown(Action action) {
			_apiScreen.WhenShown(action);
		}

		///<summary>For the saves made from the window, and in the dialogs over it. Null, which using takes, before the session is open and inside another one of this window.
		///isAsShown (CLICKS): the claim before the save is the one shown, and is not read again. The save goes with its version, so a claim changed since is refused, and read then.</summary>
		public ApiSaveScope? BeginSaves(bool isAsShown=false) {
			if(ApiSaveScope.GetScreen<ClaimEditScreen>()==this) {
				return null;//one write inside another of this window
			}
			Forget();
			if(isAsShown && Shown!=null) {
				Keep(Shown);
			}
			return ApiSaveScope.For(_apiScreen.Saved==null ? null : this);
		}

		///<summary>The claim as it is now: what the last save brought, the first time after it; else it is asked for, and waited for. Null: it does not exist any more. Throws ApiException.</summary>
		public ClaimEditData? GetNow() {
			lock(_lock) {
				ClaimEditData? claimEditData=_isAfterSave ? _claimEditDataKept : null;
				Forget();
				if(claimEditData!=null) {
					return claimEditData;
				}
			}
			return ClaimReads.Read(_claimNum);
		}

		private void Forget() {
			lock(_lock) {
				_claimEditDataKept=null;
				_isAfterSave=false;
			}
		}

		///<summary>The claim's version after the save that was just made; "" when nothing was read or answered since. Called before the scope of the save (BeginSaves) ends.</summary>
		public string GetETagAfterSave() {
			lock(_lock) {
				return _isAfterSave ? _claimEditDataKept?.ETag??"" : "";
			}
		}

		///<summary>For ClaimReads, while the window saves.</summary>
		internal ClaimEditData? GetKept(long claimNum) {
			lock(_lock) {
				return claimNum==_claimNum ? _claimEditDataKept : null;
			}
		}

		internal void Keep(ClaimEditData claimEditData) {
			lock(_lock) {
				if(claimEditData.Question.ClaimNum==_claimNum) {
					_claimEditDataKept=claimEditData;
				}
			}
		}

		private ClaimEditData Read(ClaimEditQuestion claimEditQuestion,JsonObject jsonObject) {
			ClaimEditData claimEditData=new ClaimEditData(claimEditQuestion,jsonObject);
			lock(_lock) {
				if(_threadIdSave==Environment.CurrentManagedThreadId) {//else it is a read in the background
					_claimEditDataKept=claimEditData;
				}
			}
			return claimEditData;
		}

		#region Its saves (ApiSaveScope)
		ApiNamedScreen? IApiSavedScreen.GetNamed(ApiOperation apiOperationSave) {
			return _apiScreen.Saved?.GetNamed(apiOperationSave);
		}

		ApiFreshnessCall IApiSavedScreen.BeginSave(bool isScreenNamed) {
			lock(_lock) {
				_claimEditDataKept=null;
				_isAfterSave=true;
			}
			return (_apiScreen.Saved??throw new InvalidOperationException("The claim's window was closed.")).BeginSave(isScreenNamed);
		}

		void IApiSavedScreen.SaveDone(ApiFreshnessCall call,ApiAsOf? asOf) {
			_apiScreen.Saved?.SaveDone(call,asOf);
		}

		void IApiSavedScreen.SaveAnswered(ApiFreshnessCall call,ApiAsOf? asOf,ApiNamedScreenAnswer? apiNamedScreenAnswer) {
			lock(_lock) {
				_threadIdSave=Environment.CurrentManagedThreadId;
			}
			try {
				_apiScreen.Saved?.SaveAnswered(call,asOf,apiNamedScreenAnswer);
			}
			finally {
				lock(_lock) {
					_threadIdSave=0;
				}
			}
		}

		void IApiSavedScreen.SaveFailed(ApiFreshnessCall call,bool isOutcomeUnknown) {
			_apiScreen.Saved?.SaveFailed(call,isOutcomeUnknown);
		}
		#endregion Its saves (ApiSaveScope)

		public void Dispose() {
			_apiScreen.Dispose();
		}
	}
}
