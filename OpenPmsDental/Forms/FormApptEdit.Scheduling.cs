// SREL-1 (docs/specs/scheduling-releases.md, section 3): a planned appointment's window on a computer with an OpenPMS API address shows the Comm Log
// and the Scheduling tab (UserControlSchedulingRelease) in the Comm Log's place, so the window keeps its size. Its ASAP box and the release's urgency are
// one concept (owner, 2026-12-07). The release is sent after the appointment is saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormApptEdit {
		///<summary>SREL-1: set by the caller to open a planned appointment at its Scheduling tab (Chart's Scheduling..., Treatment Plan's Create Planned
		///Appt and Release...).</summary>
		public bool IsOpenAtScheduling;
		private UI.TabControl? _tabControlComm;
		private UserControlSchedulingRelease? _userControlSchedulingRelease;

		///<summary>At the end of Load: the tabs, for a planned appointment with an API address; then the release is read in the background.</summary>
		private void Scheduling_Load() {
			if(!_isPlanned || !UserControlSchedulingRelease.IsShown()) {
				return;
			}
			Scheduling_MakeTabs();
			List<Operatory> listOperatories=Operatories.GetDeepCopy(isShort:true)
				.Where(x => _appointment.ClinicNum==0 || x.ClinicNum==0 || x.ClinicNum==_appointment.ClinicNum).ToList();
			_userControlSchedulingRelease!.Init(_appointment,_listAppointments??new List<Appointment>(),listOperatories);
			_userControlSchedulingRelease.LoadFromApiAsync();
		}

		///<summary>Puts the Comm Log grid in a Comm Log tab and adds the Scheduling tab beside it, in the area the grid and its check box took. The show
		///automated check box moves to the tab row's right end and shows with the Comm Log tab. Also called by the gallery (no Load).</summary>
		private void Scheduling_MakeTabs() {
			Rectangle rectangleArea=new Rectangle(gridComm.Left,checkShowCommAuto.Top,gridComm.Width,gridComm.Bottom-checkShowCommAuto.Top);
			_tabControlComm=new UI.TabControl();
			_tabControlComm.Name="tabControlComm";
			_tabControlComm.Bounds=rectangleArea;
			_tabControlComm.Anchor=gridComm.Anchor;
			LayoutManager.Add(_tabControlComm,this);
			UI.TabPage tabPageComm=new UI.TabPage();
			tabPageComm.Name="tabPageComm";
			tabPageComm.Text=Lan.g(this,"Comm Log");
			LayoutManager.Add(tabPageComm,_tabControlComm);
			UI.TabPage tabPageScheduling=new UI.TabPage();
			tabPageScheduling.Name="tabPageScheduling";
			tabPageScheduling.Text=Lan.g(this,"Scheduling");
			LayoutManager.Add(tabPageScheduling,_tabControlComm);
			LayoutManager.TransferTo(LayoutManager,gridComm,tabPageComm);
			LayoutManager.MoveLocation(checkShowCommAuto,new Point(_tabControlComm.Right-checkShowCommAuto.Width,_tabControlComm.Top));
			checkShowCommAuto.BringToFront();
			_userControlSchedulingRelease=new UserControlSchedulingRelease();
			_userControlSchedulingRelease.Name="userControlSchedulingRelease";
			_userControlSchedulingRelease.Dock=System.Windows.Forms.DockStyle.Fill;
			_userControlSchedulingRelease.AutoScroll=true;//UI-12: a page taller than its area scrolls; nothing is cut
			LayoutManager.AddUnscaled(_userControlSchedulingRelease,tabPageScheduling);
			LayoutManager.LayoutControlBoundsAndFonts(tabPageScheduling);
			_userControlSchedulingRelease.AsapChanged+=isAsap => checkASAP.Checked=isAsap;
			_userControlSchedulingRelease.FuncIsAsapBox=() => checkASAP.Checked;
			checkASAP.Click+=(sender,e) => _userControlSchedulingRelease.SetAsapFromBox(checkASAP.Checked);
			_tabControlComm.SelectedIndexChanged+=(sender,e) => checkShowCommAuto.Visible=_tabControlComm.SelectedIndex==0;
			if(IsOpenAtScheduling) {
				_tabControlComm.SelectedIndex=1;
				checkShowCommAuto.Visible=false;
			}
		}

		///<summary>At the start of Save: false, with the reason shown, when the Scheduling tab's values cannot be sent; nothing is saved then.</summary>
		private bool Scheduling_IsValidToSave() {
			if(_userControlSchedulingRelease==null || _userControlSchedulingRelease.IsValidToSave()) {
				return true;
			}
			if(_tabControlComm!=null) {
				_tabControlComm.SelectedIndex=1;
			}
			return false;
		}

		///<summary>After the appointment is saved: sends the release's change (a refusal is shown; the appointment stays saved).</summary>
		private void Scheduling_SaveAfterAppointment() {
			_userControlSchedulingRelease?.SaveAfterAppointment();
		}
	}
}
