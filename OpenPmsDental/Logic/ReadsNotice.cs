// READS-INSPAY (docs/port-notes/READS-INSPAY.md; docs/specs/api-reads.md, section 5.3): what a window, or a list in it, shows while its answer is on the way, and why when there is none. ScreenLoadNotice says
// when, ScreenNoticePanel draws it; here is what each window would otherwise repeat.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	///<summary>For one window that is read through the API. Made before the window is shown; all methods are called on its thread.</summary>
	internal sealed class ReadsNotice:IDisposable {
		private readonly Form _form;
		private readonly Control _controlCovered;
		private readonly bool _isInside;
		private readonly string _textFailed;
		private readonly ScreenNoticePanel _screenNoticePanel;
		private readonly ScreenLoadNotice _screenLoadNotice;
		private readonly List<Control> _listControlsWaiting=new List<Control>();

		///<param name="controlCovered">A list, or a panel of which everything is covered.</param>
		///<param name="textFailed">Translated: what cannot be shown now.</param>
		public ReadsNotice(Form form,Control controlCovered,LayoutManagerForms layoutManagerForms,string textFailed) {
			_form=form;
			_controlCovered=controlCovered;
			_isInside=controlCovered is Panel;
			_textFailed=textFailed;
			_screenNoticePanel=new ScreenNoticePanel(layoutManagerForms,_ => _isInside ? _controlCovered.ClientRectangle : _controlCovered.Bounds);
			layoutManagerForms.Add(_screenNoticePanel,_isInside ? controlCovered : controlCovered.Parent!);
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,Invoke,_screenNoticePanel.SetNotice,Lan.g("ReadsNotice","Loading..."));
			controlCovered.SizeChanged+=(sender,e) => _screenNoticePanel.Place();
			controlCovered.LocationChanged+=(sender,e) => _screenNoticePanel.Place();
		}

		///<summary>From any thread to the window's, for ApiScreenSurroundings.</summary>
		public void Invoke(Action action) {
			_form.BeginInvoke(action);
		}

		///<summary>For a covered panel: nothing in it takes a key until Release.</summary>
		public void Hold() {
			_listControlsWaiting.AddRange(_controlCovered.Controls.Cast<Control>().Where(x => x.Enabled && x!=_screenNoticePanel));
			_listControlsWaiting.ForEach(x => x.Enabled=false);
		}

		public void Release() {
			_listControlsWaiting.ForEach(x => x.Enabled=true);
			_listControlsWaiting.Clear();
		}

		public void Tell(ScreenLoadState screenLoadState,Exception? exception) {
			_screenLoadNotice.Tell(screenLoadState,screenLoadState!=ScreenLoadState.Failed ? "" : _textFailed+"\r\n"
				+((exception as ApiException)?.Message??Lan.g("ReadsNotice","The answer of the OpenPMS API cannot be used."))+"\r\n\r\n"
				+Lan.g("ReadsNotice","Open PMS keeps trying, and shows it as soon as there is an answer."));
		}

		public void Dispose() {
			_screenLoadNotice.Dispose();
		}
	}
}
