// READS-INS, piece 5 (docs/port-notes/READS-INS.md): the list to pick an insurance plan from, read through the OpenPMS API in the background: the list before stays while somebody types, and takes no click.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FrmInsPlanSelect {
		///<summary>Until this the list of the letters before stays: longer than an answer takes, so that nothing flickers while somebody types.</summary>
		private static readonly TimeSpan _timeSpanNotice=TimeSpan.FromSeconds(1);
		///<summary>Null while the list is read from the database.</summary>
		private ScreenLoader<DataTable>? _screenLoader;
		private ScreenLoadNotice? _screenLoadNotice;
		private string _textFailed="";

		///<summary>The list is not that of the last search: nothing is chosen from it.</summary>
		private bool IsListOld => _screenLoadNotice?.IsContentOld==true;

		private void ReadsLoad() {
			if(!InsuranceLists.IsOn()) {
				return;
			}
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => Dispatcher.BeginInvoke(x),ShowNotice,Lang.g(this,"Loading..."),_timeSpanNotice);
			_screenLoader=new ScreenLoader<DataTable>(new DispatcherSynchronizationContext(Dispatcher),x => _screenLoadNotice.Tell(x,_textFailed),isOneAtATime:true);
			_filterControlsAndAction.ActionSearch=Search;
			FormClosed+=(sender,e) => {
				_screenLoader.Dispose();
				_screenLoadNotice.Dispose();
			};
		}

		private void Search() {
			if(_screenLoader==null) {
				FillGrid(RefreshFromDb());
				return;
			}
			Func<DataTable> funcRead=MakeRead();
			_screenLoader.Start(x => Task.FromResult(funcRead()),FillGrid,ex => _textFailed=Lang.g(this,"Insurance plans cannot be shown now.")+"\r\n"
				+(ex is ApiException apiException ? apiException.Message : Lang.g(this,"The answer of the OpenPMS API cannot be used."))+"\r\n\r\n"+Lang.g(this,"Refresh tries again."));
		}

		private void ShowNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			bool isInPlaceOfList=screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed;
			if(isInPlaceOfList) {//nothing is shown, and nothing can be chosen
				gridMain.BeginUpdate();
				gridMain.ListGridRows.Clear();
				gridMain.EndUpdate();
			}
			labelNotice.Text=text;
			labelNotice.Visible=isInPlaceOfList;
		}

		///<summary>The plan as it is stored now, null when it is gone. False, having said why, when there is no answer.</summary>
		private bool TryGetPlan(long planNum,out InsPlan? insPlan) {
			InsPlan? insPlanRead=null;
			bool isRead=InsuranceL.TryRead(() => insPlanRead=InsuranceLists.GetPlans(new List<long> { planNum }).FirstOrDefault());
			insPlan=insPlanRead;
			return isRead;
		}
	}
}
