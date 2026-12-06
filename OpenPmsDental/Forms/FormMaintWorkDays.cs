// Routine maintenance, round 2 (docs/specs/routine-maintenance-2.md, sections 4 and 6): the Work days setting of maintenance due dates.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Edits the weekdays that are work days past the last scheduled day (forksetting MaintWorkWeekdays, Monday to Friday until changed).
	///Saving needs Maintenance Setup (checked again by ForkSettings.Save) and is logged. The caller checks Maintenance Setup before opening it.</summary>
	public partial class FormMaintWorkDays:FormODBase {
		private List<OpenPmsDental.UI.CheckBox> _listCheckWeekdays;

		public FormMaintWorkDays() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormMaintWorkDays_Load(object sender,EventArgs e) {
			try {
				LoadWorkDays();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//Maintenance through the OpenPMS API, which cannot be used now.
				MessageBox.Show(this,ex.Message);
				BeginInvoke(new Action(Close));
			}
		}

		private void LoadWorkDays() {
			_listCheckWeekdays=new List<OpenPmsDental.UI.CheckBox> { checkSun,checkMon,checkTue,checkWed,checkThu,checkFri,checkSat };
			string[] arrayDayNames=System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
			int weekdays=MaintWorkDays.GetWeekdays();
			for(int i=0;i<7;i++) {
				_listCheckWeekdays[i].Text=arrayDayNames[i];
				_listCheckWeekdays[i].Checked=MaintSchedules.HasWeekday(weekdays,(DayOfWeek)i);
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			int weekdays=0;
			for(int i=0;i<7;i++) {
				if(_listCheckWeekdays[i].Checked) {
					weekdays|=MaintSchedules.GetWeekdayBit((DayOfWeek)i);
				}
			}
			if(weekdays==0) {
				MsgBox.Show(this,"Please check at least one work day.");
				return;
			}
			try {
				MaintWorkDays.SaveWeekdays(weekdays);
			}
			catch(Exception ex) when(ex is ApplicationException || ex is OpenPmsDentalBusiness.Api.ApiException) {
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}
	}
}
