// The Chart module's side of a change of status (ProcStatusChange): its message boxes, the plugins' hook and automation, as they were in ControlChart.cs before the change itself
// moved to the business layer (SCRIBE-4; docs/port-notes/SCRIBE-4.md). Also what the Chart gives ObservationSaver for dictated treatment.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public sealed class ChartProcStatusUi:IProcStatusChangeUi {
		private readonly ControlChart _controlChart;

		public ChartProcStatusUi(ControlChart controlChart) {
			_controlChart=controlChart;
		}

		public void Show(string text) {
			MsgBox.Show(text);
		}

		public bool AskYesNo(string text) {
			return OpenPmsDentalBusiness.Api.Procs.ProcedurePrompts.IsDefaultNo(text) ? MsgBox.ShowDefaultNo(MsgBoxButtons.YesNo,text) : MsgBox.Show(MsgBoxButtons.YesNo,text);
		}

		public void Changing(Procedure procedureNew,Procedure procedureOld) {
			Plugins.HookAddCode(_controlChart,"ContrChart.menuItemSetComplete_Click_procLoop",procedureNew,procedureOld);
		}

		public void Completed(List<string> listProcCodes,long patNum) {
			AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,listProcCodes,patNum);
		}
	}
}
