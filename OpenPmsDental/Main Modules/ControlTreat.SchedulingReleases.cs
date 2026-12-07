// SREL-1 (docs/specs/scheduling-releases.md, section 4): Treatment Plan's Plan + Release, beside Plan Appt on a computer with an OpenPMS API address.
// It makes the planned appointment as Plan Appt does and opens its window at the Scheduling tab, where the provider releases it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class ControlTreat {
		///<summary>At startup: the Plan + Release button under Plan Appt, the two planning buttons together: Refresh moves up into the button column's
		///free row, Plan Appt into Refresh's place, and Plan + Release takes Plan Appt's, on the column's pitch.</summary>
		private void SchedulingReleases_MakeButton() {
			if(!UserControlSchedulingRelease.IsShown() || Programs.UsingEcwTightOrFullMode()) {
				return;
			}
			SchedulingReleases_AddButton();
		}

		///<summary>Adds the button (also the gallery's call).</summary>
		private void SchedulingReleases_AddButton() {
			UI.Button butPlannedRelease=new UI.Button();
			butPlannedRelease.Name="butPlannedRelease";
			butPlannedRelease.Text=Lan.g(this,"Plan + Release");
			butPlannedRelease.Anchor=butPlannedAppt.Anchor;
			int pitch=butPlannedAppt.Top-butRefresh.Top;
			butPlannedRelease.Bounds=butPlannedAppt.Bounds;
			LayoutManager.MoveLocation(butPlannedAppt,new Point(butPlannedAppt.Left,butRefresh.Top));
			LayoutManager.MoveLocation(butRefresh,new Point(butRefresh.Left,butRefresh.Top-pitch));
			butPlannedRelease.Font=butPlannedAppt.Font;
			butPlannedRelease.Click+=butPlannedRelease_Click;
			LayoutManager.Add(butPlannedRelease,this);
		}

		private void butPlannedRelease_Click(object? sender,EventArgs e) {
			CreatePlannedAppt(isOpenAtScheduling:true);
		}
	}
}
