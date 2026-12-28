// READS-S1 (docs/specs/api-reads.md, sections 5.3 and 15.4; docs/port-notes/READS-S1.md): Select Patient with its list from the OpenPMS API: asked for in the background, so that the window opens and takes
// the next letter at once. While the area is not read through the API, the window searches as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class FrmPatientSelect {
		///<summary>Until this the list of the letters before stays, without taking a click: longer than an answer takes, so that nothing flickers while somebody types.</summary>
		private static readonly TimeSpan _timeSpanNotice=TimeSpan.FromSeconds(1);
		///<summary>Null while the list is read from the database.</summary>
		private PatientSearchScreen? _patientSearchScreen;
		private ScreenLoadNotice? _screenLoadNotice;

		///<summary>The list is not that of the last search: nobody is opened from it.</summary>
		private bool IsListOld => _screenLoadNotice?.IsContentOld==true;

		private void ReadsLoad() {
			if(!ApiRouting.IsReadInThisBuild(ApiArea.Patients)) {
				return;
			}
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => Dispatcher.BeginInvoke(x),ShowNotice,Lang.g(this,"Loading..."),_timeSpanNotice);
			_patientSearchScreen=new PatientSearchScreen(new DispatcherSynchronizationContext(Dispatcher),ShowFound,SearchStateChanged);
			_filterControlsAndAction.ActionSearch=() => SearchNow(isAnew:false);
		}

		private void ReadsClose() {
			_patientSearchScreen?.Dispose();
			_screenLoadNotice?.Dispose();
		}

		///<summary>Search, Get All, a page, a column, and when the window opens. isAnew: also what the list has already.</summary>
		private void SearchNow(bool isAnew=true) {
			if(_patientSearchScreen==null) {
				FillGrid(RefreshFromDb());
				return;
			}
			if(checkRefresh.Checked==false && !_ignoreRefresh) {//it waits for Search
				_isGridRefreshed=false;
				return;
			}
			PtTableSearchParams ptTableSearchParams=MakeSearchParams();
			_isTextNewer=false;
			_isLastSearchOnePage=ptTableSearchParams.DoLimit;
			_doLimitOnePage=true;
			_ignoreRefresh=false;
			_isGridRefreshed=!_patientSearchScreen.Ask(ptTableSearchParams,isAnew) && _patientSearchScreen.State==ScreenLoadState.Shown;
		}

		private void ShowFound(PatientSearchFound patientSearchFound) {
			if(patientSearchFound.IsRest) {
				ShowRest(patientSearchFound);
				return;
			}
			_doLimitOnePage=patientSearchFound.Params.DoLimit;
			FillGrid(patientSearchFound.Table);
			if(patientSearchFound.IsRestComing) {
				labelMatchingRecords.Text=_tablePats.Rows.Count+" "+Lang.g(this,"Records, loading more...");
			}
		}

		///<summary>All of Get All in place of the first: who was chosen meanwhile stays chosen, and the list stands where it stood.</summary>
		private void ShowRest(PatientSearchFound patientSearchFound) {
			if(patientSearchFound.ExceptionRest!=null) {
				labelMatchingRecords.Text=Lang.g(this,"Only")+" "+_tablePats.Rows.Count+" "+Lang.g(this,"Records loaded");
				return;
			}
			int idxSelected=gridMain.GetSelectedIndex();
			int scrollValue=gridMain.ScrollValue;
			_doLimitOnePage=false;
			FillGrid(patientSearchFound.Table);
			gridMain.SetSelected(idxSelected,true);
			gridMain.ScrollValue=scrollValue;
		}

		private void SearchStateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				string reason=exception is ApiException apiException ? apiException.Message : Lang.g(this,"The answer of the OpenPMS API cannot be used.");
				text=Lang.g(this,"Patients cannot be searched now.")+"\r\n"+reason+"\r\n\r\n"+Lang.g(this,"Search tries again.");
			}
			_screenLoadNotice!.Tell(screenLoadState,text);
		}

		private void ShowNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			bool isInPlaceOfList=screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed;
			if(isInPlaceOfList) {
				gridMain.BeginUpdate();
				gridMain.ListGridRows.Clear();
				gridMain.EndUpdate();
				_tablePats=null!;//nothing is shown, and nothing can be chosen
				labelMatchingRecords.Text="";
				butNext.IsEnabled=false;
				butPrevious.IsEnabled=false;
			}
			labelNotice.Text=text;
			labelNotice.Visible=isInPlaceOfList;
		}
	}
}
