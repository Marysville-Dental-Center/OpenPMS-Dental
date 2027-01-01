// READS-PAYMENTS, piece P1 (docs/port-notes/READS-PAYMENTS.md): a dialog that is filled from one answer of the OpenPMS API, asked for in the background. Until the answer is there the window is covered and
// nothing in it can be used; without one it says why and keeps asking. What comes after that goes to the window, which never takes from it what somebody types.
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
	///<summary>All methods are called on the window's thread. It ends with the window.</summary>
	public sealed class ApiDialog<TQuestion,TData> where TQuestion:class,IApiScreenAsked where TData:class {
		private readonly Form _form;
		private readonly Func<bool> _funcFill;
		private readonly Action _actionTake;
		private readonly string _textNotNow;
		private readonly string _textGone;
		private readonly ScreenLoadNotice _screenLoadNotice;
		private readonly ScreenNoticePanel _screenNoticePanel;
		private readonly ApiScreen<TQuestion,TData> _apiScreen;
		///<summary>What the cover keeps from the keyboard; enabled again before the window is filled.</summary>
		private readonly List<Control> _listControlsCovered;
		private bool _isFilling;
		///<summary>The filling stopped half-way. It is not tried again: some of it would be there twice.</summary>
		private bool _isFillFailed;
		///<summary>Handlers at work, and the filling; an answer that comes meanwhile is taken after the last of them.</summary>
		private int _countHeld;
		private TData? _dataWaiting;

		///<param name="controlParent">What is covered: the parent of the window's controls.</param>
		///<param name="name">For the log: the window's name, never data.</param>
		///<param name="funcFill">Fills the window from Data, once. It may ask and save. False when it closed the window instead.</param>
		///<param name="actionTake">Data is newer than what the window shows: everything but what is typed, chosen or ticked.</param>
		///<param name="textNotNow">"The adjustment cannot be shown now."</param>
		///<param name="textGone">What is said when the API does not have it, before the window closes.</param>
		public ApiDialog(Form form,Control controlParent,LayoutManagerForms layoutManager,string name,Func<TQuestion,JsonObject,TData> funcRead,Func<bool> funcFill,Action actionTake,string textNotNow,string textGone) {
			_form=form;
			_funcFill=funcFill;
			_actionTake=actionTake;
			_textNotNow=textNotNow;
			_textGone=textGone;
			_=form.Handle;//BeginInvoke needs it
			_listControlsCovered=controlParent.Controls.Cast<Control>().Where(x => x.Enabled).ToList();
			_listControlsCovered.ForEach(x => x.Enabled=false);//or Tab and Enter would reach them under the cover
			_screenNoticePanel=new ScreenNoticePanel(layoutManager,_ => controlParent.ClientRectangle) { Bounds=controlParent.ClientRectangle,
				Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			layoutManager.Add(_screenNoticePanel,controlParent);
			_screenNoticePanel.SetNotice(ScreenLoadNoticeKind.Loading,"");//an empty window, not one with empty boxes
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,Invoke,(screenLoadNoticeKind,text) => {
				if(!IsFilled && screenLoadNoticeKind.In(ScreenLoadNoticeKind.Loading,ScreenLoadNoticeKind.Failed)) {
					_screenNoticePanel.SetNotice(screenLoadNoticeKind,text);
				}
			},Lans.g("ApiDialog","Loading..."));
			_apiScreen=new ApiScreen<TQuestion,TData>(new ApiScreenSurroundings { ActionInvoke=Invoke },name,funcRead,Draw,StateChanged);
			form.Disposed+=(sender,e) => {
				_apiScreen.Dispose();
				_screenLoadNotice.Dispose();
			};
		}

		///<summary>The newest answer that the window has taken. Null before it is filled. After Ask for something else it is still the one before, until the new one comes.</summary>
		public TData? Data { get; private set; }

		public bool IsFilled { get; private set; }

		public TQuestion? Question => _apiScreen.Question;

		///<summary>The window's question. Another one, once it is filled, leaves everything as it is until its answer comes.</summary>
		public void Ask(TQuestion question,bool isAnew=false) {
			_apiScreen.Ask(question,isAnew);
		}

		///<summary>For the whole of a handler that saves, or opens a window that does, while this one stays open: the save's answer brings this window, and it is taken when the handler has ended.</summary>
		public IDisposable Saves() {
			_countHeld++;
			return new Held(this,ApiSaveScope.For(_apiScreen.Saved));
		}

		///<summary>For the whole of a handler that asks the user or works on what the window shows: a newer answer is taken when it has ended.</summary>
		public IDisposable Holds() {
			_countHeld++;
			return new Held(this,null);
		}

		private void Invoke(Action action) {
			if(_form.IsDisposed || !_form.IsHandleCreated) {
				return;
			}
			try {
				_form.BeginInvoke(action);
			}
			catch(InvalidOperationException) {//closed meanwhile
				return;
			}
		}

		private void StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(IsFilled || _isFilling || _isFillFailed) {
				return;//what it shows stays, and can be saved
			}
			if(screenLoadState==ScreenLoadState.Failed && (exception as ApiException)?.Status==404) {
				Invoke(() => {
					_screenLoadNotice.Dispose();
					MessageBox.Show(_form,_textGone);
					_form.DialogResult=DialogResult.Cancel;
					if(!_form.Modal) {
						_form.Close();
					}
				});
				return;
			}
			_screenLoadNotice.Tell(screenLoadState,screenLoadState!=ScreenLoadState.Failed ? "" : _textNotNow+"\r\n"
				+ApiException.GetNoticeText(exception)+"\r\n\r\n"
				+Lans.g("ApiDialog","Open PMS keeps trying. This window is filled as soon as there is an answer."));
		}

		private void Draw(TData data) {
			if(!IsFilled || _countHeld>0) {
				_dataWaiting=data;
				if(!IsFilled && !_isFilling) {
					Invoke(Fill);//it can ask and save, which a drawing must not
				}
				return;
			}
			Data=data;
			_actionTake();
		}

		private void Fill() {
			if(IsFilled || _isFilling || _isFillFailed || _dataWaiting==null || _form.IsDisposed || _form.DialogResult!=DialogResult.None) {
				return;
			}
			Data=_dataWaiting;
			_dataWaiting=null;
			_isFilling=true;
			_countHeld++;
			bool isDone=false;
			try {
				OpeningWindow.Fill(_form,() => {
					_listControlsCovered.ForEach(x => x.Enabled=true);
					IsFilled=_funcFill();
					isDone=true;
				},SetNotFilled);
			}
			finally {
				_isFilling=false;
				_countHeld--;
				if(!isDone) {//a refusal or a fault too: the window stays then, covered
					SetNotFilled();
				}
			}
			if(!IsFilled) {
				return;
			}
			_screenLoadNotice.Tell(ScreenLoadState.Shown);
			_screenNoticePanel.SetNotice(ScreenLoadNoticeKind.None,"");
			TakeWaiting();
		}

		///<summary>Half of it is there, under the cover: no key may reach Save.</summary>
		private void SetNotFilled() {
			if(_isFillFailed || _form.IsDisposed) {
				return;
			}
			_isFillFailed=true;
			_listControlsCovered.ForEach(x => x.Enabled=false);
			_screenNoticePanel.SetNotice(ScreenLoadNoticeKind.Failed,_textNotNow+"\r\n\r\n"+Lans.g("ApiDialog","Close this window and open it again."));
		}

		private void TakeWaiting() {
			if(_countHeld>0 || !IsFilled || _dataWaiting==null) {
				return;
			}
			TData data=_dataWaiting;
			_dataWaiting=null;
			if(!_form.IsDisposed && data==_apiScreen.Shown) {
				Data=data;
				_actionTake();
			}
		}

		private sealed class Held:IDisposable {
			private readonly ApiDialog<TQuestion,TData> _apiDialog;
			private readonly ApiSaveScope? _apiSaveScope;
			private bool _isDisposed;

			public Held(ApiDialog<TQuestion,TData> apiDialog,ApiSaveScope? apiSaveScope) {
				_apiDialog=apiDialog;
				_apiSaveScope=apiSaveScope;
			}

			public void Dispose() {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
				_apiSaveScope?.Dispose();
				_apiDialog._countHeld--;
				_apiDialog.TakeWaiting();
			}
		}
	}
}
