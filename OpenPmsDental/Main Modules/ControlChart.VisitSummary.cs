// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/specs/ui-organization.md #82): Visit Summary... on the menu of the Chart's Print
// button, the page the patient takes home beside the progress notes staff print. The button has a menu only while documents are there. With an OpenPMS API
// that cannot write one safely the item is grey and says so.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class ControlChart {
		private DocumentWindows? _documentWindows;
		private ContextMenuStrip? _contextMenuStripPrint;
		private bool _isVisitSummaryShown;
		private string _visitSummaryProblem="";

		///<summary>The main window gives it once, when it is made.</summary>
		public void StartVisitSummary(DocumentWindows documentWindows) {
			_documentWindows=documentWindows;
			_documentWindows.Changed+=() => {
				if(_isVisitSummaryShown!=_documentWindows.IsShown || _visitSummaryProblem!=_documentWindows.VisitSummaryProblem) {
					LayoutToolBar();
				}
			};
			Disposed+=(sender,e) => _contextMenuStripPrint?.Dispose();
		}

		///<summary>LayoutToolBar's Print button gets its menu.</summary>
		private void AddVisitSummary(ODToolBarButton toolBarButtonPrint) {
			_isVisitSummaryShown=_documentWindows?.IsShown??false;
			_visitSummaryProblem=_documentWindows?.VisitSummaryProblem??"";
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
				AddRecordVisit(_contextMenuStripPrint);
			}
			ToolStripItem toolStripItem=_contextMenuStripPrint.Items[0];
			toolStripItem.Enabled=_visitSummaryProblem=="";
			toolStripItem.Text=_visitSummaryProblem=="" ? Lan.g(this,"Visit Summary...")
				: Lan.g(this,"Visit Summary")+": "+Lan.g(this,"needs a newer OpenPMS API");
			toolBarButtonPrint.Style=ODToolBarButtonStyle.DropDownButton;
			toolBarButtonPrint.ContextMenuStripDropDown=_contextMenuStripPrint;
		}
	}
}
