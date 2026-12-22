// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/specs/ui-organization.md #82): Visit Summary... on the menu of the Chart's Print
// button, the page the patient takes home beside the progress notes staff print. The button has a menu only while documents are there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class ControlChart {
		private DocumentWindows? _documentWindows;
		private ContextMenuStrip? _contextMenuStripPrint;
		private bool _isVisitSummaryShown;

		///<summary>The main window gives it once, when it is made.</summary>
		public void StartVisitSummary(DocumentWindows documentWindows) {
			_documentWindows=documentWindows;
			_documentWindows.Changed+=() => {
				if(_isVisitSummaryShown!=_documentWindows.IsShown) {
					LayoutToolBar();
				}
			};
			Disposed+=(sender,e) => _contextMenuStripPrint?.Dispose();
		}

		///<summary>LayoutToolBar's Print button gets its menu.</summary>
		private void AddVisitSummary(ODToolBarButton toolBarButtonPrint) {
			_isVisitSummaryShown=_documentWindows?.IsShown??false;
			if(!_isVisitSummaryShown) {
				return;
			}
			if(_contextMenuStripPrint==null) {
				_contextMenuStripPrint=new ContextMenuStrip();
				_contextMenuStripPrint.Items.Add(new ToolStripMenuItem(Lan.g(this,"Visit Summary..."),null,(sender,e) => {
					if(Pd?.Patient!=null) {
						_documentWindows!.WriteVisitSummary(Pd.Patient.PatNum);
					}
				}));
			}
			toolBarButtonPrint.Style=ODToolBarButtonStyle.DropDownButton;
			toolBarButtonPrint.ContextMenuStripDropDown=_contextMenuStripPrint;
		}
	}
}
