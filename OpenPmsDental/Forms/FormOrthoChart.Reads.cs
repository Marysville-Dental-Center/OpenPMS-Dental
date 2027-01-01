// READS-ORTHO, part 1 (docs/port-notes/READS-ORTHO.md, part 9): the Ortho Chart read through the OpenPMS API: one answer when it opens, and one with the lock and with the day that it begins. It follows what is changed
// anywhere; the rows of whoever holds the chart are not drawn anew once something was typed. With the area off, the database answers; the window fills itself by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormOrthoChart {
		///<summary>Null: read from the database.</summary>
		private ApiScreen<OrthoChartQuestion,OrthoChartData>? _apiScreen;
		private ReadsNotice? _readsNotice;
		///<summary>The newest answer. Its rows may be newer than those shown, while the chart is being written.</summary>
		private OrthoChartData? _orthoChartData;
		///<summary>The first answer fills the window; until then nothing in it can be used.</summary>
		private bool _isFilled;
		///<summary>This window began the day: today's row without a value is its own, and is shown.</summary>
		private bool _isDayBegun;

		private static bool IsReadThroughApi => OrthoChartReads.IsOn();

		private OrthoChartQuestion Reads_MakeQuestion() {
			return new OrthoChartQuestion(_patient.PatNum,PrefC.GetBool(PrefName.OrthoCaseInfoInOrthoChart));
		}

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!IsReadThroughApi) {
				return false;
			}
			_readsNotice=new ReadsNotice(this,PanelClient,LayoutManager,Lan.g(this,"The ortho chart cannot be shown now."));
			_readsNotice.Hold();
			_apiScreen=new ApiScreen<OrthoChartQuestion,OrthoChartData>(new ApiScreenSurroundings { ActionInvoke=_readsNotice.Invoke },"Ortho chart",(x,y) => new OrthoChartData(x,y),Reads_Draw,Reads_StateChanged);
			FormClosed+=(sender,e) => {
				_apiScreen.Dispose();
				_readsNotice.Dispose();
			};
			_apiScreen.Ask(Reads_MakeQuestion());
			_apiScreen.WhenShown(Reads_Fill);
			return true;
		}

		///<summary>Around a save whose answer is to bring the chart. Null, which using takes, when the database is read.</summary>
		private ApiSaveScope? Reads_BeginSaves() {
			return ApiSaveScope.For(_apiScreen?.Saved);
		}

		private void Reads_StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(IsDisposed || _isFilled) {
				return;//what is shown stays, and it is asked for again by itself
			}
			if(screenLoadState==ScreenLoadState.Failed && exception is ApiException apiException && apiException.Status==404) {
				_readsNotice!.Invoke(CloseAsPatientGone);
				return;
			}
			_readsNotice!.Tell(screenLoadState,exception);
		}

		///<summary>With the first answer: takes the chart when nobody holds it, begins the day, and shows all.</summary>
		private void Reads_Fill() {
			if(IsDisposed || _isFilled || _apiScreen?.Shown==null) {
				return;
			}
			_orthoChartData=_apiScreen.Shown;
			OpeningWindow.Fill(this,() => {
				_readsNotice!.Release();
				_isFilled=true;
				if(_orthoChartData!.IsPatientGone(_patStatusAtOpen)) {
					CloseAsPatientGone();
					return;
				}
				FillLockedInitial();
				_listOrthoChartRows=_orthoChartData.CopyRows();
				ShowRows();
			},() => {
				_isFilled=false;
				_readsNotice!.Hold();
			});
		}

		///<summary>Each later answer: a change made anywhere, and those of this window's own lock and day.</summary>
		private void Reads_Draw(OrthoChartData orthoChartData) {
			if(IsDisposed || !_isFilled || _isClosingForPatientGone) {
				return;
			}
			_orthoChartData=orthoChartData;
			FillGridPat();
			if(PrefC.GetBool(PrefName.OrthoCaseInfoInOrthoChart)) {
				FillOrtho();
			}
			if(!_isLockedByMe || (!IsLostTo(orthoChartData.UserNumLocked) && !IsWriting())) {
				Reads_ShowRows();
			}
			_apiScreen!.WhenShown(Reads_AfterDraw);//what may save or ask doesn't belong into the drawing
		}

		private void Reads_AfterDraw() {
			if(IsDisposed || _isClosingForPatientGone || _orthoChartData==null) {
				return;
			}
			if(_orthoChartData.IsPatientGone(_patStatusAtOpen)) {
				CloseAsPatientGone();
				return;
			}
			if(!_isReadOnly) {
				ApplyLock(_orthoChartData.UserNumLocked);
			}
		}

		///<summary>Whether the lock is not this window's any more. While it changes users to sign, the lock says only that.</summary>
		private bool IsLostTo(long userNumLocked) {
			return userNumLocked!=_userNumLocked && userNumLocked!=PatientNotes.ORTHO_LOCK_LOCAL_SWITCH;
		}

		///<summary>Something was typed, signed, added or deleted since the rows were read, or a cell is being typed into.</summary>
		private bool IsWriting() {
			return _hasChanged || signatureBoxWrapper.SigChanged || gridMain.SelectedCell.Y!=-1;
		}

		///<summary>The rows of the newest answer, at the place where the grid stands.</summary>
		private void Reads_ShowRows() {
			int scrollValue=gridMain.ScrollValue;
			LoadRows();
			FillGrid();
			gridMain.ScrollValue=scrollValue;
		}

		///<summary>The rows as they are stored, and what a save compares them with. Through the API they are those of the newest answer.</summary>
		private void LoadRows() {
			if(IsReadThroughApi) {
				_listOrthoChartRows=_orthoChartData!.CopyRows();
				if(_isDayBegun && _isLockedByMe) {
					OrthoSaves.MarkNewDay(_listOrthoChartRows,DateTime.Today);
				}
			}
			else {
				_listOrthoChartRows=OrthoChartRows.GetInOrder(OrthoChartRows.GetAllForPatient(_patient.PatNum));
			}
			_listOrthoChartRowsLoaded=OrthoSaves.CopyRows(_listOrthoChartRows);
			LogRefreshOrthoChartRowsInMemory();
		}

		///<summary>After somebody else had a few seconds to save: the chart as it is now. False, having said why, when it cannot be read.</summary>
		private bool TryLoadRowsNow() {
			if(IsReadThroughApi) {
				OrthoChartData? orthoChartData=null;
				if(!ApiListWindow.TryRead(this,() => orthoChartData=OrthoChartReads.Read(Reads_MakeQuestion()))) {
					return false;
				}
				if(orthoChartData==null) {
					CloseAsPatientGone();
					return false;
				}
				_orthoChartData=orthoChartData;
			}
			LoadRows();
			return true;
		}

		///<summary>Whether the timer asks who holds the chart: only while no events come, which say it otherwise.</summary>
		private static bool Reads_IsAskingForLock() {
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			return apiEventStream!=null && apiEventStream.State!=ApiEventStreamState.Connected;
		}
	}
}
