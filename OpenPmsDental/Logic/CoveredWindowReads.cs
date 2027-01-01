// READS-CHART (docs/port-notes/READS-CHART.md, sections 2 to 4): a window of one record that is filled from one answer of the OpenPMS API (Edit Procedure, Group Note, Perio Chart). Until the answer is there the
// window is covered, its controls are off, and nothing can be saved. Then it is filled once; later answers, of saves made from the window and of events, go to the window as they come.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	///<summary>The texts of one window, translated.</summary>
	public sealed class CoveredWindowTexts {
		public string Loading { get; }
		///<summary>Above the reason, when there is no answer.</summary>
		public string NotShown { get; }
		///<summary>Under it.</summary>
		public string KeepsTrying { get; }
		public string Gone { get; }

		public CoveredWindowTexts(string loading,string notShown,string keepsTrying,string gone) {
			Loading=loading;
			NotShown=notShown;
			KeepsTrying=keepsTrying;
			Gone=gone;
		}
	}

	public sealed class CoveredWindowReads<TQuestion,TData>:IDisposable where TQuestion:class,IApiScreenAsked where TData:class {
		private readonly Form _form;
		private readonly CoveredWindowTexts _coveredWindowTexts;
		private readonly Action<TData> _actionFill;
		private readonly Action<TData> _actionTake;
		private readonly ApiScreen<TQuestion,TData> _apiScreen;
		private readonly List<Control> _listControlsCovered=new List<Control>();
		private readonly ScreenLoadNotice? _screenLoadNotice;
		private readonly ScreenNoticePanel? _screenNoticePanel;
		private bool _isFilling;
		///<summary>The filling stopped half-way. It is not tried again: some of it would be there twice.</summary>
		private bool _isFillFailed;

		///<param name="name">For the log: the window's name.</param>
		///<param name="actionFill">Fills the window from the first answer, after the drawing: it can ask something, or close the window.</param>
		///<param name="actionTake">Gets every later answer. It must not ask or save.</param>
		///<param name="isFilled">The window shows its record already, a new one that was stored on the way: it is not covered, and all answers go to actionTake.</param>
		public CoveredWindowReads(Form form,Control controlClient,LayoutManagerForms layoutManager,string name,CoveredWindowTexts coveredWindowTexts,Func<TQuestion,JsonObject,TData> funcRead,Action<TData> actionFill,
			Action<TData> actionTake,bool isFilled=false)
		{
			_form=form;
			_coveredWindowTexts=coveredWindowTexts;
			_actionFill=actionFill;
			_actionTake=actionTake;
			IsFilled=isFilled;
			_=form.Handle;//BeginInvoke needs it
			if(!isFilled) {
				_listControlsCovered=controlClient.Controls.Cast<Control>().Where(x => x.Enabled).ToList();
				_listControlsCovered.ForEach(x => x.Enabled=false);//or Tab and Enter would reach them under the cover
				_screenNoticePanel=new ScreenNoticePanel(layoutManager,_ => controlClient.ClientRectangle) { Bounds=controlClient.ClientRectangle,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
				layoutManager.Add(_screenNoticePanel,controlClient);
				_screenNoticePanel.SetNotice(ScreenLoadNoticeKind.Loading,"");//an empty window, not one with empty boxes
				_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,Invoke,(kind,text) => {
					if(!IsFilled && kind.In(ScreenLoadNoticeKind.Loading,ScreenLoadNoticeKind.Failed)) {
						_screenNoticePanel.SetNotice(kind,text);
					}
				},coveredWindowTexts.Loading);
			}
			_apiScreen=new ApiScreen<TQuestion,TData>(new ApiScreenSurroundings { ActionInvoke=Invoke },name,funcRead,Draw,StateChanged);
			form.Disposed+=(sender,e) => Dispose();
		}

		public bool IsFilled { get; private set; }
		///<summary>The first answer is the only one: the window is not asked for again when something changes.</summary>
		public bool IsAskedOnce { get; set; }
		///<summary>The newest answer; null before the first.</summary>
		public TData? Shown => _apiScreen.Shown;
		public IApiSavedScreen? Saved => _apiScreen.Saved;

		public void Ask(TQuestion question) {
			_apiScreen.Ask(question);
		}

		///<summary>After something that can have changed the record. A save that went through the API has brought the window with its answer, and an event says what else happened: then it costs no call. isAnew: a
		///save went past the API.</summary>
		public void AskAgain(bool isAnew) {
			if(_apiScreen.Question!=null) {
				_apiScreen.Ask(_apiScreen.Question,isAnew);
			}
		}

		private bool IsClosed => _form.IsDisposed || _form.DialogResult!=DialogResult.None;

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
			if(IsFilled || _isFillFailed || _form.IsDisposed) {
				return;//what is shown stays, and it is asked for again by itself
			}
			if(screenLoadState==ScreenLoadState.Failed && (exception as ApiException)?.Status==404) {
				Invoke(SayGone);
				return;
			}
			_screenLoadNotice!.Tell(screenLoadState,screenLoadState!=ScreenLoadState.Failed ? "" : _coveredWindowTexts.NotShown+"\r\n"
				+ApiException.GetNoticeText(exception)+"\r\n\r\n"+_coveredWindowTexts.KeepsTrying);
		}

		private void SayGone() {
			if(IsFilled || IsClosed) {
				return;
			}
			_screenLoadNotice!.Dispose();
			_form.DialogResult=DialogResult.Cancel;//first: a window that is closed while the message is open does not tell it twice
			MessageBox.Show(_form,_coveredWindowTexts.Gone);
			if(!_form.Modal && !_form.IsDisposed) {
				_form.Close();
			}
		}

		private void Draw(TData data) {
			if(_form.IsDisposed) {
				return;
			}
			if(!IsFilled || _isFilling) {
				Invoke(Fill);
				return;
			}
			_actionTake(data);
		}

		private void Fill() {
			TData? data=_apiScreen.Shown;
			if(data==null || IsClosed || _isFilling || _isFillFailed) {
				return;
			}
			if(IsFilled) {//it came while the window was being filled
				_actionTake(data);
				return;
			}
			_isFilling=true;
			bool isDone=false;
			try {
				OpeningWindow.Fill(_form,() => {
					IsFilled=true;
					_listControlsCovered.ForEach(x => x.Enabled=true);
					_actionFill(data);
					isDone=true;
				},SetNotFilled);
			}
			finally {
				_isFilling=false;
				if(!isDone) {//a refusal or a fault too: the window stays then, covered
					SetNotFilled();
				}
			}
			if(IsClosed || !IsFilled) {
				return;
			}
			_screenLoadNotice!.Tell(ScreenLoadState.Shown);
			_screenNoticePanel!.SetNotice(ScreenLoadNoticeKind.None,"");
			if(IsAskedOnce) {
				Dispose();
				return;
			}
			if(_apiScreen.Shown!=null && _apiScreen.Shown!=data) {
				_actionTake(_apiScreen.Shown);
			}
		}

		///<summary>Half of it is there, under the cover: no key may reach Save, and the window's closing has nothing to save.</summary>
		private void SetNotFilled() {
			if(_isFillFailed || _form.IsDisposed) {
				return;
			}
			_isFillFailed=true;
			IsFilled=false;
			_listControlsCovered.ForEach(x => x.Enabled=false);
			_screenNoticePanel!.SetNotice(ScreenLoadNoticeKind.Failed,_coveredWindowTexts.NotShown+"\r\n\r\n"+Lan.g("CoveredWindowReads","Close this window and open it again."));
		}

		public void Dispose() {
			_apiScreen.Dispose();
			_screenLoadNotice?.Dispose();
		}
	}
}
