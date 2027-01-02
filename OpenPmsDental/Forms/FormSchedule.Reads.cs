// READS-APPT (docs/port-notes/READS-APPT.md, part 6): the calendar of the Schedule window through the OpenPMS API, asked for in the background like the lists beside the schedule.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental {
	public partial class FormSchedule {
		///<summary>Null while the calendar is read from the database.</summary>
		private ApiListWindow<ScheduleCalendar>? _apiList;
		///<summary>That of the calendar that is drawn; null while there is none.</summary>
		private ScheduleCalendarQuestion? _scheduleCalendarQuestionDrawn;
		///<summary>What is drawn, for counting.</summary>
		private IReadOnlyList<SchedulePeriodRow>? _listSchedulePeriodRows;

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
			_listSchedulePeriodRows=scheduleCalendar.ListRows;
			_dateFromDate=scheduleCalendar.Question.DateFrom;
			_dateToDate=scheduleCalendar.Question.DateTo;
			_tableScheds=scheduleCalendar.Table;
			DrawGrid();
		}

		private void Reads_Clear() {
			_scheduleCalendarQuestionDrawn=null;
			_listSchedulePeriodRows=null;
			_tableScheds=null;
			gridMain.BeginUpdate();
			gridMain.ListGridRows.Clear();
			gridMain.EndUpdate();
		}

		#region PARITY-WEB (docs/specs/parity-web.md, section 2): how many entries come and go
		///<summary>Whether the numbers can be told: the server reads and saves the schedules, and the calendar is there.</summary>
		private bool Reads_HasRows() {
			return AppointmentCalls.IsOn() && _listSchedulePeriodRows!=null;
		}

		///<summary>Reads the days copied from and to, and counts. Null when they can't be read, which is said: then nothing is copied either.</summary>
		private ScheduleCounts? Counts_ReadCopy(DateTime dateTo,int? repeat,ScheduleScope scheduleScope) {
			List<(DateTime dateFrom,DateTime dateTo)> listDays=ScheduleCounts.GetDays(_dateCopyStart,_dateCopyEnd,dateTo,repeat,Routed_GetView());
			Cursor=Cursors.WaitCursor;
			try {
				return ScheduleCounts.OfCopy(ScheduleReads.ReadRows(listDays.SelectMany(x => new[] { x.dateFrom,x.dateTo }),scheduleScope),listDays,scheduleScope,checkReplace.Checked);
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				MessageBox.Show(this,ex.Message);
				return null;
			}
			finally {
				Cursor=Cursors.Default;
			}
		}

		///<summary>Whether it is done. With nothing to do it says so, and it isn't.</summary>
		private bool Counts_Ask(ScheduleCounts scheduleCounts,string text) {
			if(scheduleCounts.IsNothing) {
				MessageBox.Show(this,text);
				return false;
			}
			return MessageBox.Show(this,text,"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}
		#endregion
	}
}
