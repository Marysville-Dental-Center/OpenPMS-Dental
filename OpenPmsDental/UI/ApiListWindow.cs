// READS-APPT (docs/port-notes/READS-APPT.md, part 4): a list window whose list is read through the OpenPMS API: asked for in the background, never drawn anew under somebody's hands. It covers the grid while the
// answer is on the way, says why when there is none, says in the grid's title that something changed since, and keeps the rows chosen and the place when the list comes again. A list without a Refresh
// button is drawn anew by itself instead (isFollowed).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental.UI {
	///<summary>What the list windows share.</summary>
	public static class ApiListWindow {
		public static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Appointments);

		///<summary>The clinic to ask for; null for all of the user's.</summary>
		public static long? GetClinicNum(ComboBoxClinicPicker comboBoxClinicPicker) {
			long clinicNum=comboBoxClinicPicker.ClinicNumSelected;
			return clinicNum<0 ? (long?)null : clinicNum;
		}

		///<summary>So long a read is waited for with the wait cursor; only then the progress window comes. Most take a tenth of it, and a window at each of them flashed.</summary>
		public const int MS_WITHOUT_WINDOW=300;

		///<summary>Runs a read that staff wait for, under the progress window when it takes longer. False, having said why, when there is no answer, or when it was cancelled. owner: null when no window of the program is in front.</summary>
		public static bool TryRead(Form? owner,Action action,string startingMessage="") {
			string? error=null;
			ProgressWin progressWin=new ProgressWin { ShowDelayMS=MS_WITHOUT_WINDOW };
			if(startingMessage!="") {
				progressWin.StartingMessage=startingMessage;
			}
			progressWin.ActionMain=() => {
				try {
					action();
				}
				catch(ApiException ex) {
					error=ex.Message;
				}
			};
			progressWin.ShowDialog();
			if(error!=null) {
				if(owner!=null) {
					owner.Cursor=Cursors.Default;
				}
				MessageBox.Show(owner,error);
			}
			return error==null && !progressWin.IsCancelled;
		}

		///<summary>READS-SETUP: for whole rows of what is a list in memory (Providers.GetWhole). Only while those lists come from the API there is something to wait for; else action runs at once, and no progress
		///window flashes. As after a cancelled TryRead action may still be at work, it leaves what the window shows alone: the caller takes the result when this is true.</summary>
		public static bool TryReadWhole(Form? owner,Action action) {
			if(ApiLists.IsOn()) {
				return TryRead(owner,action);
			}
			action();
			return true;
		}
	}

	///<summary>For one grid. All methods are called on the window's thread. It ends with the grid.</summary>
	public sealed class ApiListWindow<TData> where TData:class {
		private readonly GridOD _grid;
		private readonly Action<TData> _actionDraw;
		private readonly Action _actionClear;
		private readonly Func<int,long> _funcGetKey;
		private readonly Action? _actionDrawn;
		private readonly TimeProvider _timeProvider;
		private readonly ApiScreen<ApiListQuestion,TData> _apiScreen;
		private readonly ScreenLoadNotice _screenLoadNotice;
		private readonly ScreenNoticePanel _screenNoticePanel;
		///<summary>The grid's own, while it says that something changed; null otherwise.</summary>
		private string? _titleOwn;
		///<summary>Of the list that was taken away while the same is asked for again.</summary>
		private List<long> _listKeysSelected=new List<long>();
		private int _scrollValue;
		private ApiListQuestion? _apiListQuestionForgotten;
		///<summary>What is still drawn is the answer to another question.</summary>
		private bool _isOther;
		///<summary>Handlers at work with the rows; what comes meanwhile is drawn after the last of them.</summary>
		private int _countHeld;
		private TData? _dataWaiting;

		///<param name="name">For the log: the list's name, never data.</param>
		///<param name="actionDraw">Fills the grid. The rows chosen before and the place are kept by this class.</param>
		///<param name="actionClear">Takes the rows away: from the grid, and from what the window's buttons work with.</param>
		///<param name="funcGetKey">The number of the record in the grid's row with this index.</param>
		///<param name="actionDrawn">After the rows are chosen again, for what depends on them.</param>
		///<param name="isFollowed">What changed elsewhere is drawn by itself, with the same rows chosen: for a window that has no Refresh.</param>
		public ApiListWindow(GridOD grid,LayoutManagerForms layoutManager,string name,Func<ApiListQuestion,JsonObject,TData> funcRead,Action<TData> actionDraw,Action actionClear,Func<int,long> funcGetKey,
			Action? actionDrawn=null,TimeProvider? timeProvider=null,bool isFollowed=false)
		{
			_grid=grid;
			_actionDraw=actionDraw;
			_actionClear=actionClear;
			_funcGetKey=funcGetKey;
			_actionDrawn=actionDrawn;
			_timeProvider=timeProvider??TimeProvider.System;
			_=grid.Handle;//BeginInvoke needs it
			_screenNoticePanel=new ScreenNoticePanel(layoutManager,_ => grid.Bounds);
			layoutManager.Add(_screenNoticePanel,grid.Parent!);
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,Invoke,ShowNotice,Lans.g("ApiListWindow","Loading..."));
			_apiScreen=new ApiScreen<ApiListQuestion,TData>(new ApiScreenSurroundings { ActionInvoke=Invoke },name,funcRead,Draw,StateChanged,isFollowed ? (Action<bool>?)null : Changed);
			grid.LocationChanged+=(sender,e) => _screenNoticePanel.Place();
			grid.SizeChanged+=(sender,e) => _screenNoticePanel.Place();
			grid.Disposed+=(sender,e) => {
				_apiScreen.Dispose();
				_screenLoadNotice.Dispose();
			};
			actionClear();
		}

		///<summary>What is drawn; null while there is none.</summary>
		public TData? Shown => _apiScreen.Shown;

		public ScreenLoadState State => _apiScreen.State;

		///<summary>Says so, and answers true, while the rows that were asked for are not there: for a button that means all rows, or those chosen among them.</summary>
		public bool SayIfLoading() {
			if(_apiScreen.State==ScreenLoadState.Shown || (_apiScreen.Question==null && _apiListQuestionForgotten==null)) {//the second: ShowUnasked, there is nothing to wait for
				return false;
			}
			MessageBox.Show(Lans.g("ApiListWindow","The list is still loading. Please try again when it is there."));
			return true;
		}

		///<summary>The same question as before costs no call, since nothing is drawn anew by itself and a save made in Saves brings the list.</summary>
		public void Ask(ApiListQuestion apiListQuestion) {
			if(!apiListQuestion.Equals(_apiScreen.Question??_apiListQuestionForgotten)) {
				_listKeysSelected.Clear();
				_scrollValue=0;
				_isOther=true;
			}
			_apiListQuestionForgotten=null;
			_apiScreen.Ask(apiListQuestion);
		}

		///<summary>For a choice of filters that needs no question: draws this, and asks nothing until the next Ask.</summary>
		public void ShowUnasked(TData data) {
			_apiListQuestionForgotten=null;
			_dataWaiting=null;
			_isOther=true;
			_listKeysSelected.Clear();
			_scrollValue=0;
			_apiScreen.Leave();
			Changed(false);
			_screenLoadNotice.Tell(ScreenLoadState.Shown);
			Draw(data);
		}

		///<summary>For Refresh: the next Ask reads in any case, as when the window opens: "Loading..." when it takes long, and a word when there is no answer.</summary>
		public void Forget() {
			if(_apiScreen.Question!=null) {
				Remember();
				_apiListQuestionForgotten=_apiScreen.Question;
				_apiScreen.Leave();
			}
		}

		///<summary>Draws what is there once more, for a filter of the window itself.</summary>
		public void Redraw() {
			if(_apiScreen.Shown!=null) {
				Draw(_apiScreen.Shown);
			}
		}

		///<summary>For the whole of a handler that saves or opens a dialog that does: the answer brings the list, and it is drawn when the handler has ended, so that the rows it works with stay where they are.
		///isSeveral: many saves in a loop, after which the list comes once.</summary>
		public IDisposable Saves(bool isSeveral=false) {
			_countHeld++;
			return new SaveScopes(this,ApiSaveScope.For(_apiScreen.Saved),isSeveral ? ApiSaveScope.Several() : null);
		}

		private void EndHold() {
			_countHeld--;
			TData? data=_dataWaiting;
			if(_countHeld==0 && data!=null) {
				_dataWaiting=null;
				if(data==_apiScreen.Shown || _apiScreen.Question==null) {//or drawn without a question
					Draw(data);
				}
			}
		}

		private sealed class SaveScopes:IDisposable {
			private readonly ApiListWindow<TData> _apiListWindow;
			private readonly ApiSaveScope? _apiSaveScope;
			private readonly ApiSaveScope? _apiSaveScopeSeveral;
			private bool _isDisposed;

			public SaveScopes(ApiListWindow<TData> apiListWindow,ApiSaveScope? apiSaveScope,ApiSaveScope? apiSaveScopeSeveral) {
				_apiListWindow=apiListWindow;
				_apiSaveScope=apiSaveScope;
				_apiSaveScopeSeveral=apiSaveScopeSeveral;
			}

			public void Dispose() {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
				_apiSaveScopeSeveral?.Dispose();
				_apiSaveScope?.Dispose();
				_apiListWindow.EndHold();
			}
		}

		private void Invoke(Action action) {
			_grid.BeginInvoke(action);
		}

		///<summary>What is chosen in the grid, and where it stands.</summary>
		private void Remember() {
			if(_grid.ListGridRows.Count==0) {
				return;//taken away already
			}
			_listKeysSelected=_grid.SelectedIndices.Select(_funcGetKey).ToList();
			_scrollValue=_grid.ScrollValue;
		}

		private void Draw(TData data) {
			if(_countHeld>0) {
				_dataWaiting=data;
				return;
			}
			if(!_isOther) {
				Remember();
			}
			_isOther=false;
			_actionDraw(data);
			HashSet<long> hashSetKeys=_grid.SelectionMode==GridSelectionMode.OneCell ? new HashSet<long>() : _listKeysSelected.ToHashSet();//a cell is chosen again by the window
			for(int i=0;i<_grid.ListGridRows.Count && hashSetKeys.Count>0;i++) {
				if(hashSetKeys.Contains(_funcGetKey(i))) {
					_grid.SetSelected(i,true);
				}
			}
			_grid.ScrollValue=_scrollValue;
			_listKeysSelected.Clear();
			_actionDrawn?.Invoke();
		}

		private void StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(screenLoadState!=ScreenLoadState.Shown) {
				Changed(false);
			}
			_screenLoadNotice.Tell(screenLoadState,screenLoadState!=ScreenLoadState.Failed ? "" : Lans.g("ApiListWindow","The list cannot be shown now.")+"\r\n"
				+ApiException.GetNoticeText(exception)+"\r\n\r\n"
				+Lans.g("ApiListWindow","Open PMS keeps trying. The list shows here as soon as there is an answer."));
		}

		private void ShowNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) {
				_actionClear();//no button works with rows that are not those asked for
			}
			_screenNoticePanel.SetNotice(screenLoadNoticeKind,text);
		}

		///<summary>Rows do not move under the pointer of somebody who works through them: the title says it, and Refresh brings it.</summary>
		private void Changed(bool isChanged) {
			if(!isChanged) {
				if(_titleOwn!=null) {
					_grid.Title=_titleOwn;
					_titleOwn=null;
				}
				return;
			}
			if(_titleOwn==null) {
				_titleOwn=_grid.Title;
				_grid.Title=_titleOwn+" - "+Lans.g("ApiListWindow","something changed at")+" "+_timeProvider.GetLocalNow().DateTime.ToShortTimeString()+"; "+Lans.g("ApiListWindow","Refresh shows it");
			}
		}
	}
}
