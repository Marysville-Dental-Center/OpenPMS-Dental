// READS-TP (docs/port-notes/READS-TP.md, part 2): a window that opens with one answer of the OpenPMS API and keeps it: asked for in the background, the window covered meanwhile and nothing in it at work. For a
// window that is told of changes while it is open there is ApiScreen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental.UI {
	public static class ApiWindowRead {
		///<summary>Called by the window's Load, on its thread. funcRead: runs off it, and may wait. actionFill: gets the answer. actionRefused: gets why there is none; it says so and closes the window.
		///Neither is called when the window was closed meanwhile.</summary>
		public static async void Open<TData>(FormODBase form,LayoutManagerForms layoutManager,Func<TData> funcRead,Action<TData> actionFill,Action<ApiException> actionRefused) where TData:class {
			_=form.Handle;//BeginInvoke needs it
			Control controlParent=form.PanelClient??(Control)form;//a window has it from its Load on; one that was never shown has none
			List<Control> listControlsCovered=controlParent.Controls.Cast<Control>().Where(x => x.Enabled).ToList();
			listControlsCovered.ForEach(x => x.Enabled=false);//or Tab and Enter would reach them under the cover
			ScreenNoticePanel screenNoticePanel=new ScreenNoticePanel(layoutManager,_ => controlParent.ClientRectangle);
			layoutManager.Add(screenNoticePanel,controlParent);
			screenNoticePanel.SetNotice(ScreenLoadNoticeKind.Loading,"");//an empty window, not one with empty boxes
			using ScreenLoadNotice screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => Invoke(form,x),(screenLoadNoticeKind,text) => {
				if(screenLoadNoticeKind==ScreenLoadNoticeKind.Loading && !screenNoticePanel.IsDisposed) {
					screenNoticePanel.SetNotice(screenLoadNoticeKind,text);
				}
			},OpenPmsDentalBusiness.Lans.g("ApiWindowRead","Loading..."));
			screenLoadNotice.Tell(ScreenLoadState.Loading);
			TData? data=null;
			ApiException? apiException=null;
			try {
				data=await Task.Run(funcRead);
			}
			catch(ApiException ex) {
				apiException=ex;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("A window's answer could not be used: "+ex.GetType().Name);
				apiException=new ApiException("",0,"","",OpenPmsDentalBusiness.Lans.g("ApiWindowRead","The answer of the OpenPMS API cannot be used."));
			}
			if(form.IsDisposed || form.DialogResult!=DialogResult.None) {
				return;
			}
			screenLoadNotice.Tell(ScreenLoadState.Shown);
			if(data==null) {
				actionRefused(apiException!);
				return;
			}
			listControlsCovered.ForEach(x => x.Enabled=true);
			screenNoticePanel.SetNotice(ScreenLoadNoticeKind.None,"");
			OpeningWindow.Fill(form,() => actionFill(data),() => listControlsCovered.ForEach(x => x.Enabled=false));
		}

		private static void Invoke(Form form,Action action) {
			if(form.IsDisposed || !form.IsHandleCreated) {
				return;
			}
			try {
				form.BeginInvoke(action);
			}
			catch(InvalidOperationException) {//closed meanwhile
				return;
			}
		}
	}
}
