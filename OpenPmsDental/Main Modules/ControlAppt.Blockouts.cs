// FB-2b-1 (docs/specs/fb2-blockouts-and-mounts.md, section 3): the Appointments module's side of a blockout dragged on the schedule or
// double-clicked. The drop is checked in the order of section 3.1 (permission, past midnight, changed on another computer, overlapping
// blockouts, appointments) and saved through BlockoutMove; no "Move blockout?" question (owner, 2026-12-02). A double-click opens Edit
// Blockout exactly as its right-click item does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental {
	public partial class ControlAppt {
		///<summary>Called from the constructor.</summary>
		private void WireBlockoutDrag() {
			contrApptPanel.BlockoutDropped+=contrApptPanel_BlockoutDropped;
			contrApptPanel.BlockoutDoubleClicked+=contrApptPanel_BlockoutDoubleClicked;
		}

		private void contrApptPanel_BlockoutDoubleClicked(object? sender,ApptMainClickEventArgs e) {
			_opNumClickedBlockout=e.OpNum;
			_dateTimeClickedBlockout=e.DateT;
			menuBlockEdit_Click(this,EventArgs.Empty);//its permission check, Edit Blockout, then the schedule refreshes
		}

		private void contrApptPanel_BlockoutDropped(object? sender,BlockoutDroppedEventArgs e) {
			using IDisposable? savesOfPeriod=SavesOfPeriod();//READS-S2: what is saved here brings the schedule with its answer
			BlockoutMovePlan plan=BlockoutMove.Plan(e.ScheduleDrawn,e.OpNumGrabbed,e.DateNew,e.TimeNew,e.OpNumNew,e.Kind,contrApptPanel.MinPerIncr,
				x => Operatories.GetOperatory(x)?.ClinicNum??0);
			if(plan.IsUnchanged) {
				return;
			}
			if(!contrApptPanel.IsOpAllowed(e.OpNumNew)) {//READS-S2
				return;
			}
			if(!IsAuthorizedForBlockoutType(BlockoutAction.Edit,e.ScheduleDrawn.BlockoutType)) {//Blockout Edit, or Blockouts Flagged
				return;
			}
			if(plan.Refusal!=null || plan.ScheduleNew==null) {
				MsgBox.Show(this,plan.Refusal??BlockoutMove.TEXT_CHANGED);
				return;
			}
			List<Schedule>? listSchedulesShown=GetSchedulesInTheWay();//READS-APPT: the save is refused when the blockout is no longer as drawn
			Schedule? scheduleCurrent=listSchedulesShown==null ? BlockoutMove.GetFromDb(e.ScheduleDrawn.ScheduleNum) : e.ScheduleDrawn.Copy();
			if(BlockoutMove.CheckFresh(e.ScheduleDrawn,scheduleCurrent)!=null || scheduleCurrent==null) {
				MsgBox.Show(this,BlockoutMove.TEXT_CHANGED);
				RefreshPeriodSchedules();
				return;
			}
			Schedule scheduleNew=plan.ScheduleNew;
			List<Schedule> listSchedulesOverlap;
			bool isReplacing=Schedules.Overlaps(scheduleNew,out listSchedulesOverlap,listSchedulesShown);
			if(isReplacing) {
				if(!PrefC.GetBool(PrefName.ReplaceExistingBlockout) || !Schedules.IsAppointmentBlocking(scheduleNew.BlockoutType)) {
					MsgBox.Show(this,"Blockouts not allowed to overlap.");
					return;
				}
				if(!IsAuthorizedToReplaceBlockouts(listSchedulesOverlap)) {
					return;
				}
				if(!MsgBox.Show(MsgBoxButtons.OKCancel,BlockoutsOutsideView.GetReplaceQuestion(
					"Moving this blockout will cause blockouts to overlap. Continuing will delete the existing blockout(s). Continue?",GetOpNamesOutsideView(listSchedulesOverlap.ToArray()),x => Lan.g(this,x))))
				{
					return;
				}
			}
			string? question=listSchedulesShown==null ? BlockoutMove.GetAppointmentQuestion(scheduleCurrent,scheduleNew,x => Lan.g(this,x)) : null;//else the save asks it
			if(question!=null && !MsgBox.Show(MsgBoxButtons.YesNo,question)) {
				return;
			}
			if(AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: with those it replaces and their entries
				Dictionary<string,string> dictAnswers=new Dictionary<string,string>();
				if(isReplacing) {
					dictAnswers[ScheduleSaves.AnswerBlockoutReplace]=AppointmentAnswer.Yes;
				}
				if(question!=null) {
					dictAnswers[ScheduleSaves.AnswerBlockoutAppointments]=AppointmentAnswer.Yes;
				}
				AppointmentL.TrySave(this,() => {
					AppointmentCalls.IsRouted();//throws when the API cannot be used
					ScheduleSaves.MoveBlockout(scheduleNew,scheduleCurrent,e.Kind==BlockoutDragKind.Resize,e.OpNumGrabbed,e.OpNumNew,dictAnswers,AppointmentL.Ask);
				});
				RefreshPeriodSchedules();
				return;
			}
			if(isReplacing) {
				Schedules.DeleteMany(listSchedulesOverlap.Select(x => x.ScheduleNum).ToList());
				for(int i=0;i<listSchedulesOverlap.Count;i++) {
					Schedules.BlockoutLogHelper(BlockoutAction.Delete,listSchedulesOverlap[i]);
				}
			}
			BlockoutMove.Apply(scheduleNew,scheduleCurrent,e.Kind);
			RefreshPeriodSchedules();
		}
	}
}
