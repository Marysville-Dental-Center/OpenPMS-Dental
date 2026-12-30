// READS-INSPAY (docs/port-notes/READS-INSPAY.md): a list by date, the newest at its end, that is read through the API in pages: the newest come first and the older ones by themselves after them. What was asked
// for shows its end; what comes by itself leaves the selection and the place in the list as they are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	///<summary>All methods are called on the window's thread. It ends with the window.</summary>
	internal sealed class ReadsPagedGrid<TQuestion,TData> where TQuestion:class,IApiScreenAsked where TData:class,IApiPagedData<TQuestion> {
		private readonly Form _form;
		private readonly GridOD _gridOD;
		private readonly string _title;
		private readonly Action<TData> _actionDraw;
		private readonly Func<int,long> _funcGetKey;
		private readonly ReadsNotice _readsNotice;
		private readonly ApiPagedScreen<TQuestion,TData> _apiPagedScreen;
		///<summary>Somebody asked for the list, and it has not come yet.</summary>
		private bool _isAskedFor;
		///<summary>What is drawn is the whole list, not its newest part.</summary>
		private bool _isAllDrawn;

		///<param name="name">For the log.</param>
		///<param name="textFailed">Translated: what cannot be shown now.</param>
		///<param name="actionDraw">Fills the grid's rows.</param>
		///<param name="funcGetKey">Of the row with this index, as it was drawn last.</param>
		public ReadsPagedGrid(Form form,GridOD gridOD,LayoutManagerForms layoutManagerForms,string name,string textFailed,Func<TQuestion,JsonObject,TData> funcRead,Action<TData> actionDraw,Func<int,long> funcGetKey) {
			_form=form;
			_gridOD=gridOD;
			_title=gridOD.Title;
			_actionDraw=actionDraw;
			_funcGetKey=funcGetKey;
			_readsNotice=new ReadsNotice(form,gridOD,layoutManagerForms,textFailed);
			_apiPagedScreen=new ApiPagedScreen<TQuestion,TData>(new ApiScreenSurroundings { ActionInvoke=_readsNotice.Invoke },name,funcRead,Draw,DrawAll,_readsNotice.Tell);
			form.FormClosed+=(sender,e) => {
				_apiPagedScreen.Dispose();
				_readsNotice.Dispose();
			};
		}

		///<summary>For ApiSaveScope: the saves of a window over the list are the list's too.</summary>
		public IApiSavedScreen? Saved => _apiPagedScreen.Saved;

		///<summary>Somebody opened the list, chose something else or refreshed it.</summary>
		public void Ask(TQuestion question) {
			_isAskedFor=true;
			_isAllDrawn=false;
			_apiPagedScreen.Ask(question,isAnew:true);
		}

		private void Draw(TData data) {
			bool isAskedFor=_isAskedFor;
			if(_form.IsDisposed || (!isAskedFor && _isAllDrawn && data.IsOlderLeft)) {
				return;//the whole list stays until the whole new one is there
			}
			_isAskedFor=false;
			Show(data);
			if(isAskedFor) {
				_gridOD.ScrollToEnd();
			}
		}

		private void DrawAll(TData data) {
			if(!_form.IsDisposed) {
				Show(data);
			}
		}

		private void Show(TData data) {
			bool isMoreBefore=!_isAllDrawn;//then the place in the list is counted from its end
			_isAllDrawn=!data.IsOlderLeft;
			int indexSelected=_gridOD.GetSelectedIndex();
			long keySelected=indexSelected<0 ? 0 : _funcGetKey(indexSelected);
			int scrollValue=_gridOD.ScrollValue;
			_gridOD.ScrollToEnd();
			int fromEnd=_gridOD.ScrollValue-scrollValue;
			_actionDraw(data);
			_gridOD.Title=_title+(data.IsOlderLeft ? " - "+Lan.g("ReadsNotice","the older ones are still loading") : "");
			_gridOD.ScrollToEnd();
			_gridOD.ScrollValue=isMoreBefore ? Math.Max(0,_gridOD.ScrollValue-fromEnd) : scrollValue;
			if(keySelected==0) {
				return;
			}
			int index=Enumerable.Range(0,_gridOD.ListGridRows.Count).Where(x => _funcGetKey(x)==keySelected).DefaultIfEmpty(-1).First();
			if(index>=0) {
				_gridOD.SetSelected(index);
			}
		}
	}
}
