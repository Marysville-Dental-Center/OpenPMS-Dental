// READS-APPT (docs/port-notes/READS-APPT.md, part 6): the calendar of the Schedule window through the OpenPMS API, asked for in the background like the lists beside the schedule.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental {
	public partial class FormSchedule {
		///<summary>Null while the calendar is read from the database.</summary>
		private ApiListWindow<ScheduleCalendar>? _apiList;
		///<summary>That of the calendar that is drawn; null while there is none.</summary>
		private ScheduleCalendarQuestion? _scheduleCalendarQuestionDrawn;

		///<summary>The dates of the text boxes and what is chosen in the lists; the answer is drawn when it is there.</summary>
		private void Reads_Ask(List<long> listProvNums,List<long> listEmployeeNums) {
			_apiList??=new ApiListWindow<ScheduleCalendar>(gridMain,LayoutManager,"Schedule's calendar",ScheduleReads.ReadCalendar,Reads_Draw,Reads_Clear,x => x,
				() => SelectClickedCell(isScrolling:gridMain.ScrollValue==0));
			ScheduleCalendarQuestion scheduleCalendarQuestion=new ScheduleCalendarQuestion(PIn.Date(textDateFrom.Text),PIn.Date(textDateTo.Text),Routed_GetScope(listProvNums,listEmployeeNums),
				checkShowClinicSchedules.Checked);
			if(!scheduleCalendarQuestion.Equals(_scheduleCalendarQuestionDrawn)) {
				gridMain.SetSelected(new Point(-1,-1));//until the new calendar is there no button works with a day of the old one
			}
			if(scheduleCalendarQuestion.IsEmpty) {
				_apiList.ShowUnasked(scheduleCalendarQuestion.MakeEmpty());
				return;
			}
			_apiList.Ask(scheduleCalendarQuestion);
			if(scheduleCalendarQuestion.Equals(_scheduleCalendarQuestionDrawn)) {
				_apiList.Redraw();//with the days of the week that are chosen now
			}
		}

		private void Reads_Draw(ScheduleCalendar scheduleCalendar) {
			_scheduleCalendarQuestionDrawn=scheduleCalendar.Question;
			_dateFromDate=scheduleCalendar.Question.DateFrom;
			_dateToDate=scheduleCalendar.Question.DateTo;
			_tableScheds=scheduleCalendar.Table;
			DrawGrid();
		}

		private void Reads_Clear() {
			_scheduleCalendarQuestionDrawn=null;
			_tableScheds=null;
			gridMain.BeginUpdate();
			gridMain.ListGridRows.Clear();
			gridMain.EndUpdate();
		}
	}
}
