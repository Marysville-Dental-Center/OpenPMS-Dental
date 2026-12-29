// SREL-1 (docs/specs/scheduling-releases.md, section 4): the Chart's Planned Appts tab on a computer with an OpenPMS API address. A Scheduling column
// gives each planned appointment's release in one line, read with one listSchedulingReleases call for the patient after the tab fills (in the
// background: the tab shows at once and the column fills when the API answers); a right-click Scheduling... opens the appointment at its Scheduling
// tab.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsDental {
	public partial class ControlChart {
		private int _schedulingReleasesGeneration;
		private ContextMenuStrip? _contextMenuPlanned;

		///<summary>Whether the Planned Appts grid has the Scheduling column (an API address on this computer).</summary>
		private static bool SchedulingReleases_IsShown() {
			return UserControlSchedulingRelease.IsShown();
		}

		///<summary>After FillPlanned: the right-click menu, once, and the column's lines for the patient, in the background.</summary>
		private void SchedulingReleases_AfterFillPlanned() {
			if(!SchedulingReleases_IsShown() || IsPatientNull()) {
				return;
			}
			if(_contextMenuPlanned==null) {
				_contextMenuPlanned=new ContextMenuStrip();
				_contextMenuPlanned.Items.Add(Lan.g(this,"Scheduling..."),null,menuPlannedScheduling_Click);
				gridPlanned.ContextMenuStrip=_contextMenuPlanned;
			}
			if(!IsReadThroughApi) {//READS-CHART: else the lines came with the planned appointments
				SchedulingReleases_FillColumnAsync(Pd.PatNum);
			}
		}

		private async void SchedulingReleases_FillColumnAsync(long patNum) {
			try {
				int generation=++_schedulingReleasesGeneration;
				SchedulingReleaseApiClient client=new SchedulingReleaseApiClient(ApiConnection.GetSession);
				Dictionary<long,string>? dictLines=await System.Threading.Tasks.Task.Run(() => SchedulingReleases_Read(client,patNum));
				if(IsDisposed || dictLines==null || generation!=_schedulingReleasesGeneration || IsPatientNull() || Pd.PatNum!=patNum) {
					return;
				}
				int indexColumn=gridPlanned.Columns.Count-1;
				gridPlanned.BeginUpdate();
				for(int i=0;i<gridPlanned.ListGridRows.Count;i++) {
					GridRow gridRow=gridPlanned.ListGridRows[i];
					if(gridRow.Tag is long aptNum && gridRow.Cells.Count>indexColumn) {
						gridRow.Cells[indexColumn].Text=dictLines.TryGetValue(aptNum,out string? line) ? Lan.g(this,line) : "";
					}
				}
				gridPlanned.EndUpdate();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("SREL-1: the Chart's Scheduling column could not be filled: "+ex.GetType().Name);
			}
		}

		///<summary>The state line of each planned appointment with a release, by AptNum; null when the API does not offer releases or could not be
		///read (the column stays blank; the log says why).</summary>
		private static Dictionary<long,string>? SchedulingReleases_Read(SchedulingReleaseApiClient client,long patNum) {
			try {
				if(!client.IsServed()) {
					return null;
				}
				Dictionary<long,string> dictLines=new Dictionary<long,string>();
				foreach(KeyValuePair<long,SchedulingRelease> pair in SchedulingReleaseLogic.GetShownByPlannedApt(client.ListForPatient(patNum))) {
					dictLines[pair.Key]=SchedulingReleaseLogic.GetStateText(pair.Value,aptNum => Appointments.GetOneApt(aptNum)?.AptDateTime);
				}
				return dictLines;
			}
			catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException || ex is SchedulingReleaseNotServedException) {
				ApiLog.Write("SREL-1: the releases of patient "+patNum.ToString(CultureInfo.InvariantCulture)+" could not be read: "+ex.GetType().Name);
				return null;
			}
		}

		private void menuPlannedScheduling_Click(object? sender,EventArgs e) {
			using ApiSaveScope? apiSaveScope=SavesOfChart();//READS-CHART
			int index=gridPlanned.GetSelectedIndex();
			if(index<0) {
				MsgBox.Show(this,"Select a planned appointment first.");
				return;
			}
			long aptNum=(long)gridPlanned.ListGridRows[index].Tag;
			if(PatientWindowsOpen!=null) {//FB-2d-3: beside the program; the module refreshes when it closes
				long patNumShown=Pd.PatNum;
				BesideProgramWindows.ShowApptEdit(PatientWindowsOpen,FindForm(),aptNum,isSaved => RefreshIfShowing(patNumShown),
					formApptEdit => formApptEdit.IsOpenAtScheduling=true,patNum:patNumShown);
				return;
			}
			using FormApptEdit formApptEdit=new FormApptEdit(aptNum);
			formApptEdit.IsOpenAtScheduling=true;
			formApptEdit.ShowDialog();
			if(_isModuleSelected) {
				ModuleSelected(Pd.PatNum);
			}
		}
	}
}
