using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TimeClock;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormTimeCardSetup:FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		private bool _hasChanged;
		///<summary>Every box shows what is stored. Else nothing is checked or saved as the window closes: a box that was never filled is no choice.</summary>
		private bool _isRead;

		///<summary>Locally cached list of pay periods.</summary>
		private List<PayPeriod> _listPayPeriods;

		///<summary></summary>
		public FormTimeCardSetup() {
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			components=components??new Container();
			ToolTip toolTip=new ToolTip(components) { AutoPopDelay=20000 };//SETTINGS-PLACES: the help it had in Preferences
			toolTip.SetToolTip(checkClockEventAllowBreak,Lan.g(this,"Checked: Count up to 30 minutes of break time as paid. Enables View Breaks button from the Manage Module and Breaks radio button in Time Card. "
				+"Allows clock-out status of Lunch for unpaid breaks.\r\nUnchecked: All break time is considered unpaid. Disables Lunch clock-out status, View Breaks button, and Breaks radio button.\r\n"
				+"Changing this does not affect historical time card breaks."));
		}

		private void FormPayPeriods_Load(object sender,System.EventArgs e) {
			checkUseDecimal.Checked=PrefC.GetBool(PrefName.TimeCardsUseDecimalInsteadOfColon);
			checkAdjOverBreaks.Checked=PrefC.GetBool(PrefName.TimeCardsMakesAdjustmentsForOverBreaks);
			checkShowSeconds.Checked=PrefC.GetBool(PrefName.TimeCardShowSeconds);
			for(int i=0;i<7;i++) {
				comboOvertimeFirstDayOfWeek.Items.Add(Lan.g("enumDayOfWeek",Enum.GetNames(typeof(DayOfWeek))[i]));
			}
			comboOvertimeFirstDayOfWeek.SelectedIndex=PrefC.GetInt(PrefName.TimeCardOvertimeFirstDayOfWeek);
			checkClockEventAllowBreak.Checked=PrefC.GetBool(PrefName.ClockEventAllowBreak);
			checkTimeCardUseLocal.Checked=PrefC.GetBool(PrefName.LocalTimeOverridesServerTime);
			checkTimeCardADP.Checked=PrefC.GetBool(PrefName.TimeCardADPExportIncludesName);
			textADPRunIID.Text=PrefC.GetString(PrefName.ADPRunIID);
			textADPCompanyCode.Text=PrefC.GetString(PrefName.ADPCompanyCode);
			_isRead=TaskSideWindows.TryRead(this,() => {
				Employees.RefreshCache();
				FillGrid();
				FillRules();
			});
			if(!_isRead) {
				DialogResult=DialogResult.Cancel;
			}
		}

		///<param name="isReadAgain">False: the cached list was read again just now.</param>
		private void FillGrid(bool isReadAgain=true) {
			if(isReadAgain) {
				PayPeriods.RefreshCache();
			}
			_listPayPeriods=PayPeriods.GetDeepCopy().OrderBy(x => x.DateStart).ToList();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn("Start Date",80);
			gridMain.Columns.Add(col);
			col=new GridColumn("End Date",80);
			gridMain.Columns.Add(col);
			col=new GridColumn("Paycheck Date",100);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			UI.GridRow row;
			for (int i=0;i<_listPayPeriods.Count;i++) {
				PayPeriod payPeriod = _listPayPeriods[i];
				if(checkHideOlder.Checked && payPeriod.DateStart < DateTime.Today.AddMonths(-6)) {
					continue;
				}
				row=new OpenPmsDental.UI.GridRow();
				row.Cells.Add(payPeriod.DateStart.ToShortDateString());
				row.Cells.Add(payPeriod.DateStop.ToShortDateString());
				if(payPeriod.DatePaycheck.Year<1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(payPeriod.DatePaycheck.ToShortDateString());
				}
				row.Tag=payPeriod;
				if(payPeriod.DateStart<=DateTime.Today && payPeriod.DateStop >=DateTime.Today) {
					row.ColorBackG=Color.LightCyan;
				}
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void FillRules() {
			TimeCardRules.RefreshCache();
			//Start with a convenient sorting of all employees on top, followed by a last name sort.
			List<TimeCardRule> listTimeCardRules=TimeCardRules.GetDeepCopy().OrderBy(x => x.IsOvertimeExempt)
				.ThenBy(x => x.EmployeeNum!=0)
				.ThenBy(x => (Employees.GetEmp(x.EmployeeNum)??new Employee()).LName)
				.ToList();
			gridRules.BeginUpdate();
			gridRules.Columns.Clear();
			GridColumn col=new GridColumn("Employee",150,GridSortingStrategy.StringCompare);
			gridRules.Columns.Add(col);
			col=new GridColumn("Rate 2 before x Time",90,GridSortingStrategy.TimeParse);
			gridRules.Columns.Add(col);
			col=new GridColumn("Rate 2 after x Time",90,GridSortingStrategy.TimeParse);
			gridRules.Columns.Add(col);
			col=new GridColumn("OT after x Hours",90,GridSortingStrategy.TimeParse);
			gridRules.Columns.Add(col);
			col=new GridColumn("Min Clock In Time",90,GridSortingStrategy.TimeParse);
			gridRules.Columns.Add(col);
			col=new GridColumn("Is OT Exempt",80,HorizontalAlignment.Center,GridSortingStrategy.StringCompare);
			gridRules.Columns.Add(col);
			col=new GridColumn("Has Weekend Rate 3",80,HorizontalAlignment.Center,GridSortingStrategy.StringCompare);
			gridRules.Columns.Add(col);
			gridRules.ListGridRows.Clear();
			UI.GridRow row;
			for(int i=0;i<listTimeCardRules.Count;i++) {
				row=new GridRow();
				if(listTimeCardRules[i].EmployeeNum==0) {
					row.Cells.Add(Lan.g(this,"All Employees"));
				}
				else {
					Employee emp=Employees.GetEmp(listTimeCardRules[i].EmployeeNum);
					row.Cells.Add(emp==null ? Lan.g(this,"(deleted employee)") : emp.FName+" "+emp.LName);
				}
				row.Cells.Add(listTimeCardRules[i].BeforeTimeOfDay.ToStringHmm());
				row.Cells.Add(listTimeCardRules[i].AfterTimeOfDay.ToStringHmm());
				row.Cells.Add(listTimeCardRules[i].OverHoursPerDay.ToStringHmm());
				row.Cells.Add(listTimeCardRules[i].MinClockInTime.ToStringHmm());
				row.Cells.Add(listTimeCardRules[i].IsOvertimeExempt ? "X" : "");
				row.Cells.Add(listTimeCardRules[i].HasWeekendRate3  ? "X" : "");
				row.Tag=listTimeCardRules[i];
				gridRules.ListGridRows.Add(row);
			}
			gridRules.EndUpdate();
		}

		///<summary>Makes sure that the pay periods that the user has selected are safe to delete.
		///A pay period cannot be deleted in bulk if: 
		///a) It is in the past OR 
		///b) There are clockevents tied to it and there are no other pay periods for the date of the clockevent.</summary>
		private bool IsSafeToDelete(List<PayPeriod> listPayPeriodsSelected) {
			if(listPayPeriodsSelected.FindAll(x => x.DateStop < DateTime.Today).Count() > 0) {
				MsgBox.Show(this,"You may not delete past pay periods from here. Delete them individually by double clicking them instead.");
				return false;
			}
			List<ClockEvent> listClockEventsAll=null;
			if(!TaskSideWindows.TryRead(this,() => listClockEventsAll=ClockEvents.GetAllForPeriod(listPayPeriodsSelected.Min(x => x.DateStart),listPayPeriodsSelected.Max(x => x.DateStop)))) {
				return false;
			}
			if(PayPeriods.IsAnyEventOnlyInSelected(_listPayPeriods,listPayPeriodsSelected,listClockEventsAll)) {
				MsgBox.Show(this,"You may not delete all pay periods where a clock event exists.");
				return false;
			}
			return true;
		}

		private void gridMain_CellDoubleClick(object sender,OpenPmsDental.UI.ODGridClickEventArgs e) {
			using FormPayPeriodEdit formPayPeriodEdit=new FormPayPeriodEdit((PayPeriod)gridMain.ListGridRows[e.Row].Tag);
			formPayPeriodEdit.ShowDialog();
			if(formPayPeriodEdit.DialogResult==DialogResult.Cancel) {
				return;
			}
			FillGrid();
			_hasChanged=true;
		}

		private void butAdd_Click(object sender,System.EventArgs e) {
			PayPeriod payPeriod=new PayPeriod();
			if(PayPeriods.GetCount()==0) {
				payPeriod.DateStart=DateTime.Today;
			}
			else {
				payPeriod.DateStart=PayPeriods.GetLast().DateStop.AddDays(1);
			}
			payPeriod.DateStop=payPeriod.DateStart.AddDays(13);//payPeriodCur.DateStop is inclusive, this is effectively a 14 day default pay period. This only affects default date of newly created pay periods.
			payPeriod.DatePaycheck=payPeriod.DateStop.AddDays(4);
			using FormPayPeriodEdit formPayPeriodEdit=new FormPayPeriodEdit(payPeriod);
			formPayPeriodEdit.IsNew=true;
			formPayPeriodEdit.ShowDialog();
			if(formPayPeriodEdit.DialogResult==DialogResult.Cancel) {
				return;
			}
			FillGrid();
			_hasChanged=true;
		}

		private void butGenerate_Click(object sender,EventArgs e) {
			//Automatically generate payperiods based on settings.
			using FormPayPeriodManager formPayPeriodManager=new FormPayPeriodManager();
			formPayPeriodManager.ShowDialog();
			if(formPayPeriodManager.DialogResult == DialogResult.Cancel) {
				return;
			}
			FillGrid(isReadAgain:!TimeClockCalls.IsOn());//else its save read the periods again
		}

		private void checkUseDecimal_Click(object sender,EventArgs e) {
			if(!PrefsL.TrySave(() => {
				if(Prefs.UpdateBool(PrefName.TimeCardsUseDecimalInsteadOfColon,checkUseDecimal.Checked)) {
					_hasChanged=true;
				}
			})) {
				checkUseDecimal.Checked=PrefC.GetBool(PrefName.TimeCardsUseDecimalInsteadOfColon);
			}
		}

		private void checkAdjOverBreaks_Click(object sender,EventArgs e) {
			if(!PrefsL.TrySave(() => {
				if(Prefs.UpdateBool(PrefName.TimeCardsMakesAdjustmentsForOverBreaks,checkAdjOverBreaks.Checked)) {
					_hasChanged=true;
				}
			})) {
				checkAdjOverBreaks.Checked=PrefC.GetBool(PrefName.TimeCardsMakesAdjustmentsForOverBreaks);
			}
		}

		private void checkShowSeconds_Click(object sender,EventArgs e) {
			if(!PrefsL.TrySave(() => {
				if(Prefs.UpdateBool(PrefName.TimeCardShowSeconds,checkShowSeconds.Checked)) {
					_hasChanged=true;
				}
			})) {
				checkShowSeconds.Checked=PrefC.GetBool(PrefName.TimeCardShowSeconds);
			}
		}

		private void comboOvertimeFirstDayOfWeek_SelectionChangeCommitted(object sender,EventArgs e) {
			if(!PrefsL.TrySave(() => {
				if(Prefs.UpdateInt(PrefName.TimeCardOvertimeFirstDayOfWeek,comboOvertimeFirstDayOfWeek.SelectedIndex)) {
					_hasChanged=true;
				}
			})) {
				comboOvertimeFirstDayOfWeek.SelectedIndex=PrefC.GetInt(PrefName.TimeCardOvertimeFirstDayOfWeek);
			}
		}

		private void checkClockEventAllowBreak_Click(object sender,EventArgs e) {
			if(!PrefsL.TrySave(() => {
				if(Prefs.UpdateBool(PrefName.ClockEventAllowBreak,checkClockEventAllowBreak.Checked)) {
					_hasChanged=true;
				}
			})) {
				checkClockEventAllowBreak.Checked=PrefC.GetBool(PrefName.ClockEventAllowBreak);
			}
		}

		private void checkTimeCardUseLocal_Click(object sender,EventArgs e) {
			if(!PrefsL.TrySave(() => {
				if(Prefs.UpdateBool(PrefName.LocalTimeOverridesServerTime,checkTimeCardUseLocal.Checked)) {
					_hasChanged=true;
				}
			})) {
				checkTimeCardUseLocal.Checked=PrefC.GetBool(PrefName.LocalTimeOverridesServerTime);
			}
		}

		private void checkTimeCardADP_Click(object sender,EventArgs e) {
			if(!PrefsL.TrySave(() => {
				if(Prefs.UpdateBool(PrefName.TimeCardADPExportIncludesName,checkTimeCardADP.Checked)) {
					_hasChanged=true;
				}
			})) {
				checkTimeCardADP.Checked=PrefC.GetBool(PrefName.TimeCardADPExportIncludesName);
			}
		}

		private void butAddRule_Click(object sender,EventArgs e) {
			using FormTimeCardRuleEdit formTimeCardRuleEdit=new FormTimeCardRuleEdit();
			formTimeCardRuleEdit.ShowDialog();
			FillRules();
			_hasChanged=true;
		}
		
		private void butDeleteRules_Click(object sender,EventArgs e) {
			if(gridRules.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select one or more Rules to delete.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Are you sure you want to delete all selected Rules?")) {
				return;
			}
			List<long> listTimeCardRuleNums=gridRules.SelectedTags<TimeCardRule>().Select(x => x.TimeCardRuleNum).ToList();
			if(!SetupListsL.TrySave(() => TimeCardRules.DeleteMany(listTimeCardRuleNums))) {
				return;
			}
			FormTimeCardRuleEdit.SetInvalidRules();
			FillRules();
		}

		private void gridRules_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using FormTimeCardRuleEdit formTimeCardRuleEdit=new FormTimeCardRuleEdit((TimeCardRule)gridRules.ListGridRows[e.Row].Tag);
			formTimeCardRuleEdit.ShowDialog();
			FillRules();
			_hasChanged=true;
		}

		private void checkHideOlder_CheckedChanged(object sender,EventArgs e) {
			FillGrid();
			if(checkHideOlder.Checked) {
				gridMain.ScrollToEnd();
			}
		}

		///<summary>Deletes all the selected pay periods. Performs validation to make sure the delete is safe.</summary>
		private void butDelete_Click(object sender,EventArgs e) {
			//validation
			if(gridMain.SelectedIndices.Length == 0) {
				MsgBox.Show(this,"Please select one or more Pay Periods to delete.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Are you sure you want to delete all selected pay periods?")) {
				return;
			}
			List<PayPeriod> listPayPeriodsSelected = new List<PayPeriod>();
			for(int i = 0;i < gridMain.SelectedIndices.Length;i++) {
				listPayPeriodsSelected.Add((PayPeriod)gridMain.ListGridRows[gridMain.SelectedIndices[i]].Tag);
			}
			if(!IsSafeToDelete(listPayPeriodsSelected)) {
				return;
			}
			//Actual deletion logic below.
			if(TimeClockCalls.IsOn()) {//MA-ROUTE-ACCT: all or none
				using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<PayPeriod>(listPayPeriodsSelected).Begin();
				if(!SetupListsL.TrySave(() => TimeClockSaves.DeletePayPeriods(listPayPeriodsSelected.ConvertAll(x => x.PayPeriodNum)))) {
					return;
				}
			}
			else {
				for(int i=0;i<listPayPeriodsSelected.Count;i++) {
					PayPeriods.Delete(listPayPeriodsSelected[i]);
				}
			}
			FillGrid();
		}

		///<summary>Says what has to be corrected first. When the program logs off by itself nobody may be there: the window closes, and its user is told at the next sign-in.</summary>
		private void StayOpen(FormClosingEventArgs e,string text) {
			if(LogOffL.IsToldLater(Text+":\r\n"+text)) {
				return;
			}
			MessageBox.Show(text);
			e.Cancel=true;
		}

		private void FormPayPeriods_FormClosing(object sender,FormClosingEventArgs e) {
			//validation on Form_Closing to account for if the user doesn't use the close button to close the form.
			if(!_isRead) {
				return;
			}
			string errors="";
			try {
				errors=TimeCardRules.ValidateOvertimeRules();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//nobody could correct them now, and the time cards check them again
				OpenPmsDentalBusiness.Api.ApiLog.Write("Time Card Setup: the overtime rules were not checked as it closed: "+ex.ToLogLine());
			}
			if(!string.IsNullOrEmpty(errors)) {
				StayOpen(e,"Fix the following errors:\r\n"+errors);
			}
			bool isAdpCodeValid=textADPCompanyCode.Text=="" || Regex.IsMatch(textADPCompanyCode.Text,"^[a-zA-Z0-9]{2,3}$");
			if(!isAdpCodeValid) {
				StayOpen(e,Lan.g(this,"ADP Company Code must be two or three alpha-numeric characters.\r\nFix or clear before continuing."));
			}
			if(!PrefsL.TrySaveClosing(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				if(isAdpCodeValid && Prefs.UpdateString(PrefName.ADPCompanyCode,textADPCompanyCode.Text)) {
					_hasChanged=true;
				}
				if(Prefs.UpdateString(PrefName.ADPRunIID,textADPRunIID.Text)) {
					_hasChanged=true;
				}
			},Text)) {
				e.Cancel=true;
			}
			if(_hasChanged) {
				if(TimeClockCalls.IsOn()) {//MA-ROUTE-ACCT: the API told the other computers of the periods and rules; the options are still written here
					DataValid.SetInvalid(InvalidType.Prefs);
					DataValid.SetInvalidNoSignal(InvalidType.Employees,InvalidType.TimeCardRules);
					return;
				}
				DataValid.SetInvalid(InvalidType.Employees,InvalidType.Prefs,InvalidType.TimeCardRules);
			}
		}

	}
}