using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.UI;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	public partial class FormApptPrintSetup:FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		public DateTime DateTimeApptPrintStart;
		public DateTime DateTimeApptPrintStop;
		public int ApptPrintFontSize;
		public int ApptPrintColsPerPage;
		public bool IsPrintPreview;
		public ApptPrintColorBehavior ApptPrintColorBehavior_;
		///<summary>Only used if user clicks to print all routing slips for current view.</summary>
		private List<long> _listAptNums;
		private DateTime _dateSelected;
		private bool _isWeeklyView;
		public bool IsLandscape;

		public FormApptPrintSetup(List<long> listAptNums,DateTime dateSelected,bool isWeeklyView) {
			InitializeComponent();
			InitializeLayoutManager();
			_listAptNums=listAptNums;
			_dateSelected=dateSelected;
			_isWeeklyView=isWeeklyView;
			Lan.F(this);
		}

		private void FormApptPrintSetup_Load(object sender,EventArgs e) {
			TimeSpan timeSpan;
			string timeStart=PrefC.GetDateT(PrefName.ApptPrintTimeStart).ToShortTimeString();
			string timeStop=PrefC.GetDateT(PrefName.ApptPrintTimeStop).ToShortTimeString();
			for(int i=0;i<=24;i++) {
				timeSpan=new TimeSpan(i,0,0);
				comboStart.Items.Add(timeSpan.ToShortTimeString());
				comboStop.Items.Add(timeSpan.ToShortTimeString());
				if(timeSpan.ToShortTimeString()==timeStart) {
					comboStart.SelectedIndex=i;
				}
				if(timeSpan.ToShortTimeString()==timeStop) {
					comboStop.SelectedIndex=i;
				}
			}
			IsLandscape=PrefC.GetBool(PrefName.ApptPrintIsLandscape);
			radioLandscape.Checked=IsLandscape;
			radioPortrait.Checked=!IsLandscape;
			textFontSize.Text=PrefC.GetString(PrefName.ApptPrintFontSize);
			textColumnsPerPage.Text=PrefC.GetInt(PrefName.ApptPrintColumnsPerPage).ToString();
			ApptPrintColorBehavior_=PrefC.GetEnum<ApptPrintColorBehavior>(PrefName.ApptPrintColorBehavior);
			radioFullColor.Checked=true;
			if(ApptPrintColorBehavior_==ApptPrintColorBehavior.LessColor) {
				radioLessColor.Checked=true;
			}
			else if(ApptPrintColorBehavior_==ApptPrintColorBehavior.Grayscale) {
				radioGrayscale.Checked=true;
			}
			if(PrefC.HasClinicsEnabled && Clinics.ClinicNum==0) {//Hide if clinics is enabled and headquarters is selected
				groupBoxPrintRouting.Enabled=false;
			}
			if(_isWeeklyView) { //Disable if the user has the weekly view selected in the appt module
				groupBoxPrintRouting.Enabled=false;
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(!ValidEntries()) {
				return;
			}
			SaveChanges(false);
		}

		private bool ValidEntries() {
			DateTime dateStart=PIn.DateT(comboStart.GetSelected<string>());
			DateTime dateStop=PIn.DateT(comboStop.GetSelected<string>());
			if(dateStart.Minute>0 || dateStop.Minute>0) {
				MsgBox.Show(this,"Please use hours only, no minutes.");
				return false;
			}
			//If stop time is the same as start time and not midnight to midnight.
			if(dateStop.Hour==dateStart.Hour && (dateStop.Hour!=0 && dateStart.Hour!=0)) {
				MsgBox.Show(this,"Start time must be different than stop time.");
				return false;
			}
			if(dateStop.Hour!=0 && dateStop.Hour<dateStart.Hour) {//If stop time is earlier than start time.
				MsgBox.Show(this,"Start time cannot exceed stop time.");
				return false;
			}
			if(dateStart==DateTime.MinValue) {
				MsgBox.Show(this,"Please enter a valid start time.");
				return false;
			}
			if(dateStop==DateTime.MinValue) {
				MsgBox.Show(this,"Please enter a valid stop time.");
				return false;
			}
			if(!textColumnsPerPage.IsValid() || !textFontSize.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return false;
			}
			if(PIn.Int(textColumnsPerPage.Text)<1) {
				MsgBox.Show(this,"Columns per page cannot be 0 or less.");
				return false;
			}
			return true;
		}

		///<summary>Only the time counts: the same time on another date is no change.</summary>
		private static bool UpdateTime(PrefName prefName,DateTime dateTime) {
			return PrefEdits.GetTimeText(PrefC.GetDateT(prefName))!=PrefEdits.GetTimeText(dateTime) && Prefs.UpdateDateT(prefName,dateTime);
		}

		private void SaveChanges(bool suppressMessage) {
			if(ValidEntries()) {
				bool isChanged=false;
				if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request
					isChanged|=UpdateTime(PrefName.ApptPrintTimeStart,PIn.DateT(comboStart.GetSelected<string>()));
					isChanged|=UpdateTime(PrefName.ApptPrintTimeStop,PIn.DateT(comboStop.GetSelected<string>()));
					isChanged|=Prefs.UpdateString(PrefName.ApptPrintFontSize,textFontSize.Text);
					isChanged|=Prefs.UpdateInt(PrefName.ApptPrintColumnsPerPage,PIn.Int(textColumnsPerPage.Text));
					IsLandscape=radioLandscape.Checked;
					isChanged|=Prefs.UpdateBool(PrefName.ApptPrintIsLandscape,IsLandscape);
					if(radioFullColor.Checked) {
						isChanged|=Prefs.UpdateInt(PrefName.ApptPrintColorBehavior,(int)ApptPrintColorBehavior.FullColor);
						ApptPrintColorBehavior_=ApptPrintColorBehavior.FullColor;
					}
					else if(radioLessColor.Checked) {
						isChanged|=Prefs.UpdateInt(PrefName.ApptPrintColorBehavior,(int)ApptPrintColorBehavior.LessColor);
						ApptPrintColorBehavior_=ApptPrintColorBehavior.LessColor;
					}
					else {
						isChanged|=Prefs.UpdateInt(PrefName.ApptPrintColorBehavior,(int)ApptPrintColorBehavior.Grayscale);
						ApptPrintColorBehavior_=ApptPrintColorBehavior.Grayscale;
					}
				})) {
					return;
				}
				if(isChanged) {
					DataValid.SetInvalid(InvalidType.Prefs);
				}
				if(!suppressMessage) {
					MsgBox.Show(this,"Settings saved.");
				}
			}
		}

		private bool PrintViewSetup() {
			bool changed=false;
			if(!ValidEntries()) {
				return false;
			}
			if(PIn.DateT(comboStart.GetSelected<string>()).Hour!=PrefC.GetDateT(PrefName.ApptPrintTimeStart).Hour
				|| PIn.DateT(comboStop.GetSelected<string>()).Hour!=PrefC.GetDateT(PrefName.ApptPrintTimeStop).Hour
				|| textFontSize.Text!=PrefC.GetString(PrefName.ApptPrintFontSize)
				|| textColumnsPerPage.Text!=PrefC.GetInt(PrefName.ApptPrintColumnsPerPage).ToString())
			{
				changed=true;
			}
			if(ApptPrintColorBehavior_==ApptPrintColorBehavior.FullColor && !radioFullColor.Checked) {
				changed=true;
			}
			else if(ApptPrintColorBehavior_==ApptPrintColorBehavior.LessColor && !radioLessColor.Checked) {
				changed=true;
			}
			else if(ApptPrintColorBehavior_==ApptPrintColorBehavior.Grayscale && !radioGrayscale.Checked) {
				changed=true;
			}
			if(IsLandscape!=radioLandscape.Checked) {
				changed=true;
			}
			if(changed) {
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"Save the changes that were made?")) {
					SaveChanges(true);
				}
			}
			DateTimeApptPrintStart=PIn.DateT(comboStart.GetSelected<string>());
			DateTimeApptPrintStop=PIn.DateT(comboStop.GetSelected<string>());
			ApptPrintFontSize=PIn.Int(textFontSize.Text);
			ApptPrintColsPerPage=PIn.Int(textColumnsPerPage.Text);
			IsLandscape=radioLandscape.Checked;
			ApptPrintColorBehavior_=ApptPrintColorBehavior.FullColor;
			if(radioLessColor.Checked) {
				ApptPrintColorBehavior_=ApptPrintColorBehavior.LessColor;
			}
			else if(radioGrayscale.Checked) {
				ApptPrintColorBehavior_=ApptPrintColorBehavior.Grayscale;
			}
			return true;
		}

		private void butPreview_Click(object sender,EventArgs e) {
			if(!PrintViewSetup()) {
				return;
			}
			IsPrintPreview=true;
			DialogResult=DialogResult.OK;
		}

		///<summary>Run the RpRouting report for the selected day, current clinic, and all providers</summary>
		private void butAllForDay_Click(object sender,EventArgs e) {
			if(!FormReportsMore.IsAuthorizedForReport("ODRoutingSlips")) {
				return;
			}
			using FormRpRouting formRpRouting=new FormRpRouting();
			formRpRouting.DateSelected=_dateSelected;
			formRpRouting.IsAutoRunForDateSelected=true;
			formRpRouting.ShowDialog();
		}

		///<summary>Run the RpRouting report for the currently selected appointment view.</summary>
		private void butCurrentView_Click(object sender,EventArgs e) {
			using FormRpRouting formRpRouting=new FormRpRouting();
			formRpRouting.ListAptNums=_listAptNums;
			formRpRouting.IsAutoRunForListAptNums=true;
			formRpRouting.ShowDialog();
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(!PrintViewSetup()) {
				return;
			}
			IsPrintPreview=false;
			DialogResult=DialogResult.OK;
		}

	}
}