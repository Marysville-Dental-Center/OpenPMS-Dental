using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TimeClock;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormTimeAdjustEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private TimeAdjust _timeAdjust;
		private TimeAdjust _timeAdjustOld;

		///<summary></summary>
		public FormTimeAdjustEdit(TimeAdjust timeAdjust){
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<TimeAdjust>(textNote,nameof(TimeAdjust.Note));
			Lan.F(this);
			_timeAdjust=timeAdjust.Copy();
			_timeAdjustOld=timeAdjust.Copy();
		}

		private void FormTimeAdjustEdit_Load(object sender, System.EventArgs e) {
			if(_timeAdjust.IsAuto) {
				radioAuto.Checked=true;
			}
			else {
				radioManual.Checked=true;
			}
			textTimeEntry.Text=_timeAdjust.TimeEntry.ToString();
			if(_timeAdjust.OTimeHours.TotalHours==0){
				if(_timeAdjust.PtoDefNum==0) {
					if(_timeAdjust.TimeAdjustNum!=0 && _timeAdjust.RegHours==TimeSpan.Zero) {
						//Existing adjustments of 0 hours should display as 0.
						textHours.Text=_timeAdjust.RegHours.TotalHours.ToStringNetFx("n0");
					}
					else {
						textHours.Text=ClockEvents.Format(_timeAdjust.RegHours);
					}
				}
				else {//Is PTO
					textHours.Text=ClockEvents.Format(_timeAdjust.PtoHours);
				}
			}
			else{
				checkOvertime.Checked=true;
				textHours.Text=ClockEvents.Format(_timeAdjust.OTimeHours);
			}
			checkUnpaidProtectedLeave.Checked=_timeAdjust.IsUnpaidProtectedLeave;
			if(IsNew) {
				textUser.Text=Security.CurUser.UserName;
			}
			else if(_timeAdjust.SecuUserNumEntry==0) {
				textUser.Text="";
			}
			else {
				textUser.Text=Userods.GetName(_timeAdjust.SecuUserNumEntry);
			}
			textNote.Text=_timeAdjust.Note;
			comboPTO.Items.Clear();
			comboPTO.Items.Add(Lan.g(this,"None"));
			comboPTO.SelectedIndex=0;
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.TimeCardAdjTypes).OrderBy(x => x.ItemName).ToList();
			for(int i=0;i<listDefs.Count;i++) {
				if(listDefs[i].IsHidden && listDefs[i].DefNum==_timeAdjust.PtoDefNum) {
					comboPTO.Items.Add(listDefs[i].ItemName+" "+Lan.g(this,"(hidden)"),listDefs[i]);
				}
				else if(!listDefs[i].IsHidden) {
					comboPTO.Items.Add(listDefs[i].ItemName,listDefs[i]);
				}
				if(listDefs[i].DefNum==_timeAdjust.PtoDefNum) {
					comboPTO.SelectedIndex=comboPTO.Items.Count-1;
				}
			}
		}

		private void checkUnpaidProtectedLeave_Click(object sender,EventArgs e) {
			//User that is not the employee on the adjustment must have the  ProtectedLeaveAdjustmentEdit permission.
			if(Security.CurUser.EmployeeNum!=_timeAdjust.EmployeeNum && !Security.IsAuthorized(EnumPermType.ProtectedLeaveAdjustmentEdit)) {
				checkUnpaidProtectedLeave.Checked=!checkUnpaidProtectedLeave.Checked;
			}
		}

		///<summary>One line in the Audit Trail; a blank text (nothing changed) makes none. Protected leave has its own permission there.</summary>
		private void MakeLogEntry(string logText,bool isProtectedLeave) {
			if(logText=="") {
				return;
			}
			EnumPermType enumPermType=isProtectedLeave ? EnumPermType.ProtectedLeaveAdjustmentEdit : EnumPermType.TimeAdjustEdit;
			SecurityLogs.MakeLogEntry(enumPermType,0,logText,_timeAdjust.TimeAdjustNum,DateTime.MinValue);
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(TimeClockCalls.IsOn()) {//MA-ROUTE-ACCT: with its line in the log
				if(SetupListsL.TrySave(() => TimeAdjusts.Delete(_timeAdjust))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			TimeAdjusts.Delete(_timeAdjust);
			if(_timeAdjust.TimeAdjustNum!=0) {//If we are deleting a time card adjustment that is in the DB, log this action.
				MakeLogEntry(TimeCardLog.GetTimeAdjustDeleted(_timeAdjustOld),_timeAdjustOld.IsUnpaidProtectedLeave);
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			DateTime dateTimeEntry;
			try {
				dateTimeEntry=DateTime.Parse(textTimeEntry.Text);
			}
			catch {
				MsgBox.Show(this,"Please enter a valid Date/Time.");
				return;
			}
			TimeSpan timeSpanHoursEntered;
			try {
				if(textHours.Text.Contains(":")) {
					timeSpanHoursEntered=ClockEvents.ParseHours(textHours.Text);
				}
				else {
					timeSpanHoursEntered=CodeBase.ODTimeSpan.FromHours(Double.Parse(textHours.Text));
				}
			}
			catch {
				MsgBox.Show(this,"Please enter valid Hours and Minutes.");
				return;
			}
			//Hours the user did not change stay exact.
			timeSpanHoursEntered=TypedHours.KeepIfUnchanged(textHours.Text,timeSpanHoursEntered,TypedHours.GetShown(_timeAdjustOld));
			if(PayPeriods.CannotEditPayPeriodOfDate(dateTimeEntry,_timeAdjust.EmployeeNum)) {
				MsgBox.Show(this,"You only have permission to edit your time card for the current pay period. "
					+"The date you have entered does not fall within the current pay period.");
				return;
			}
			if((checkOvertime.Checked || checkUnpaidProtectedLeave.Checked) && comboPTO.SelectedIndex!=0) {
				MsgBox.Show(this,"Overtime and Protected Leave Adjustments must have PTO Type set to 'None'.\r\n"
					+"Please select 'None' for PTO Type or uncheck Overtime Adjustment or Protected Leave.");
				return;
			}
			if(checkUnpaidProtectedLeave.Checked && radioAuto.Checked) {
				MsgBox.Show(this,"Protected Leave Adjustments cannot be marked as automatically entered.");
				return;
			}
			if(checkUnpaidProtectedLeave.Checked && checkOvertime.Checked) {
				MsgBox.Show(this,"Protected Leave Adjustments cannot be marked as overtime.");
				return;
			}
			//HQ users without the TimecardEditAll permission can only make Time Card Adjustments for PTO and UPL.
			//end of validation
			_timeAdjust.IsAuto=radioAuto.Checked;
			_timeAdjust.TimeEntry=DateTime.Parse(textTimeEntry.Text);
			if(_timeAdjust.TimeEntry.TimeOfDay.Ticks==0 && _timeAdjust.TimeEntry.Year>1880) {//an old adjustment without a date keeps none
				_timeAdjust.TimeEntry=_timeAdjust.TimeEntry.AddMinutes(1);
			}
			if(checkOvertime.Checked){
				_timeAdjust.RegHours=-timeSpanHoursEntered;
				_timeAdjust.OTimeHours=timeSpanHoursEntered;
				_timeAdjust.PtoHours=TimeSpan.FromHours(0);
				_timeAdjust.PtoDefNum=0;
			}
			else if(comboPTO.SelectedIndex==0) {
				_timeAdjust.RegHours=timeSpanHoursEntered;
				_timeAdjust.OTimeHours=TimeSpan.FromHours(0);
				_timeAdjust.PtoHours=TimeSpan.FromHours(0);
				_timeAdjust.PtoDefNum=0;
			}
			else {//Is PTO
				Def def=comboPTO.GetSelected<Def>();
				_timeAdjust.RegHours=TimeSpan.FromHours(0);
				_timeAdjust.OTimeHours=TimeSpan.FromHours(0);
				_timeAdjust.PtoHours=timeSpanHoursEntered;
				_timeAdjust.PtoDefNum=def.DefNum;
			}
			_timeAdjust.Note=textNote.Text;
			_timeAdjust.IsUnpaidProtectedLeave=checkUnpaidProtectedLeave.Checked;
			if(TimeClockCalls.IsOn()) {//MA-ROUTE-ACCT: with its line in the log
				if(SetupListsL.TrySave(() => TimeClockCalls.Area.SaveRow(_timeAdjust,_timeAdjustOld,IsNew))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(IsNew){
				_timeAdjust.SecuUserNumEntry=Security.CurUser.UserNum;
				TimeAdjusts.Insert(_timeAdjust);
				MakeLogEntry(TimeCardLog.GetTimeAdjustCreated(_timeAdjust),_timeAdjust.IsUnpaidProtectedLeave);
			}
			else{
				TimeAdjusts.Update(_timeAdjust,_timeAdjustOld);
				MakeLogEntry(TimeCardLog.GetTimeAdjustEdited(_timeAdjustOld,_timeAdjust),_timeAdjust.IsUnpaidProtectedLeave || _timeAdjustOld.IsUnpaidProtectedLeave);
			}
			DialogResult=DialogResult.OK;
		}

	}
}





















