// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/specs/ui-organization.md): Record Visit... on the menu of the Chart's Print button,
// beside Visit Summary..., for the patient's appointment of today at a type the practice records. It is looked up as the menu opens, so the toolbar never
// changes with the patient, and nothing is there while the practice records no visits.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public partial class ControlChart {
		private DictationHost? _dictationHostVisits;
		private ToolStripMenuItem? _menuItemRecordVisit;

		///<summary>The main window gives it once, when it is made.</summary>
		public void StartVisits(DictationHost dictationHost) {
			_dictationHostVisits=dictationHost;
		}

		///<summary>The Print button's menu was made (AddVisitSummary).</summary>
		private void AddRecordVisit(ContextMenuStrip contextMenuStrip) {
			_menuItemRecordVisit=new ToolStripMenuItem(Lan.g(this,"Record Visit..."),null,(sender,e) => {
				if(_menuItemRecordVisit!.Tag is VisitAppointment visitAppointment) {
					_dictationHostVisits?.RecordVisit(visitAppointment.PatNum,visitAppointment.AptNum,null);
				}
			}) { Name="menuItemRecordVisit" };
			contextMenuStrip.Items.Add(_menuItemRecordVisit);
			contextMenuStrip.Opening+=(sender,e) => ShowRecordVisit();
			ShowRecordVisit();
		}

		private void ShowRecordVisit() {
			VisitAppointment? visitAppointment=null;
			if(_dictationHostVisits?.AreVisitsOn==true && Pd?.Patient!=null) {
				long patNum=Pd.Patient.PatNum;
				visitAppointment=Appointments.GetTodaysApptsForPat(patNum).Select(VisitAppointment.From).Where(x => _dictationHostVisits.IsVisitOffered(x,patNum))
					.OrderBy(x => Math.Abs((x!.AptDateTime-DateTime.Now).TotalMinutes)).FirstOrDefault();
			}
			_menuItemRecordVisit!.Tag=visitAppointment;
			_menuItemRecordVisit.Visible=visitAppointment!=null;
		}
	}
}
