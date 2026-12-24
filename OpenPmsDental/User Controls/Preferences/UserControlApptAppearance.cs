using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlApptAppearance:UserControl,IPrefsPage {
		
		#region Fields - Private
		private ColorDialog _colorDialog=new ColorDialog();
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Private

		#region Constructors
		public UserControlApptAppearance() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers
		private void butApptLineColor_Click(object sender,EventArgs e) {
			_colorDialog.Color=butApptLineColor.BackColor;//Pre-select current pref color
			if(_colorDialog.ShowDialog()==DialogResult.OK) {
				butApptLineColor.BackColor=_colorDialog.Color;
			}
			_colorDialog.Dispose();
		}

		private void butColor_Click(object sender,EventArgs e) {
			_colorDialog.Color=butColor.BackColor;//Pre-select current pref color
			if(_colorDialog.ShowDialog()==DialogResult.OK) {
				butColor.BackColor=_colorDialog.Color;
			}
			_colorDialog.Dispose();
		}

		#region Methods - Event Handlers Sync

		private void checkApptSecondaryProviderConsiderOpOnly_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ApptSecondaryProviderConsiderOpOnly);
			prefValSync.PrefVal=POut.Bool(checkApptSecondaryProviderConsiderOpOnly.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#endregion Methods - Event Handlers Sync

		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>One of the three statuses that stamp a time. Only a change of it adds the new status to the lists that follow them.</summary>
		private bool UpdateTrigger(PrefName prefName,UI.ComboBox comboBox,string label) {
			long defNum=comboBox.SelectedIndex>0 ? comboBox.GetSelectedDefNum() : 0;
			return EditedPrefs.UpdateLong(prefName,defNum,label,() => ApptStatusTriggers.AddToLists(prefName,defNum));
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillApptAppearance() {
			checkSolidBlockouts.Checked=PrefC.GetBool(PrefName.SolidBlockouts);
			checkApptBubbleDelay.Checked = PrefC.GetBool(PrefName.ApptBubbleDelay);
			checkAppointmentBubblesDisabled.Checked=PrefC.GetBool(PrefName.AppointmentBubblesDisabled);			
			checkApptExclamation.Checked=PrefC.GetBool(PrefName.ApptExclamationShowForUnsentIns);
			checkApptRefreshEveryMinute.Checked=PrefC.GetBool(PrefName.ApptModuleRefreshesEveryMinute);
			for(int i=0;i<11;i++) {
				double seconds=(double)i/10;
				if(i==0) {
					comboDelay.Items.Add(Lan.g(this,"No delay"),seconds);
				} 
				else {
					comboDelay.Items.Add(seconds.ToStringNetFx("f1") + " "+Lan.g(this,"seconds"),seconds);
				}
				if(PrefC.GetDouble(PrefName.FormClickDelay,doUseEnUSFormat: true)==seconds) {
					comboDelay.SelectedIndex=i;
				}
			}
			butColor.BackColor=PrefC.GetColor(PrefName.WaitingRoomAlertColor);
			butApptLineColor.BackColor=PrefC.GetColor(PrefName.AppointmentTimeLineColor);
			checkApptModuleDefaultToWeek.Checked=PrefC.GetBool(PrefName.ApptModuleDefaultToWeek);
			comboWeekViewStartDay.Items.Add(Lan.g(this,"Sunday"));
			comboWeekViewStartDay.Items.Add(Lan.g(this,"Monday"));
			comboWeekViewStartDay.SetSelected(PrefC.GetInt(PrefName.ApptWeekViewStartDay));
			textApptFontSize.Text=PrefC.GetDoubleText(PrefName.ApptFontSize);
			textApptProvbarWidth.Text=PrefC.GetString(PrefName.ApptProvbarWidth);
			comboTimeArrived.Items.AddDefNone();
			comboTimeArrived.SelectedIndex=0;
			comboTimeArrived.Items.AddDefs(Defs.GetDefsForCategory(DefCat.ApptConfirmed,true));
			comboTimeArrived.SetSelectedDefNum(PrefC.GetLong(PrefName.AppointmentTimeArrivedTrigger));
			comboTimeSeated.Items.AddDefNone();
			comboTimeSeated.SelectedIndex=0;
			comboTimeSeated.Items.AddDefs(Defs.GetDefsForCategory(DefCat.ApptConfirmed,true));
			comboTimeSeated.SetSelectedDefNum(PrefC.GetLong(PrefName.AppointmentTimeSeatedTrigger));
			comboTimeDismissed.Items.AddDefNone();
			comboTimeDismissed.SelectedIndex=0;
			comboTimeDismissed.Items.AddDefs(Defs.GetDefsForCategory(DefCat.ApptConfirmed,true));
			comboTimeDismissed.SetSelectedDefNum(PrefC.GetLong(PrefName.AppointmentTimeDismissedTrigger));
			checkWaitingRoomFilterByView.Checked=PrefC.GetBool(PrefName.WaitingRoomFilterByView);
			textWaitRoomWarn.Text=PrefC.GetInt(PrefName.WaitingRoomAlertTime).ToString();
			textApptBubNoteLength.Text=PrefC.GetInt(PrefName.AppointmentBubblesNoteLength).ToString();
			//checkApptSecondaryProviderConsiderOpOnly.Checked=PrefC.GetBool(PrefName.ApptSecondaryProviderConsiderOpOnly);
			comboApptSchedEnforceSpecialty.Items.AddList(Enum.GetValues(typeof(ApptSchedEnforceSpecialty)).OfType<ApptSchedEnforceSpecialty>()
				.Select(x => x.GetDescription()).ToArray());
			comboApptSchedEnforceSpecialty.SelectedIndex=PrefC.GetInt(PrefName.ApptSchedEnforceSpecialty);
			if(!PrefC.HasClinicsEnabled) {
				comboApptSchedEnforceSpecialty.Visible=false;
				labelApptSchedEnforceSpecialty.Visible=false;
			}
			checkReplaceBlockouts.Checked=PrefC.GetBool(PrefName.ReplaceExistingBlockout);
			//25.2 and 25.3 time bar preferences, kept in fork-owned preference rows (see ApptTimeBars).
			checkProvTimeOnOpBackground.Checked=ApptTimeBars.IsProvTimeOnOpBackground();
			checkTimeBarSecondaryColor.Checked=ApptTimeBars.IsSecondaryColorNoProvTime();
		}

		public bool SaveApptAppearance() {
			int noteLength=0;
			if(!int.TryParse(textApptBubNoteLength.Text,out noteLength)) {
				MsgBox.Show(this,"Max appointment note length is invalid. Please enter a valid number to continue.");
				return false;
			}
			if(noteLength<0) {
				MsgBox.Show(this,"Max appointment note length cannot be a negative number.");
				return false;
			}
			float apptFontSize=0;
			if(!float.TryParse(textApptFontSize.Text,out apptFontSize) || !float.IsFinite(apptFontSize)){
				MsgBox.Show(this,"Appt Font Size invalid.");
				return false;
			}
			if(apptFontSize<1 || apptFontSize>40){
				MsgBox.Show(this,"Appt Font Size must be between 1 and 40.");
				return false;
			}
			if(!textApptProvbarWidth.IsValid()) {
				MsgBox.Show(this,"Please fix data errors first.");
				return false;
			}
			int waitingRoomAlertTime=0;
			try {
				waitingRoomAlertTime=PIn.Int(textWaitRoomWarn.Text);
				if(waitingRoomAlertTime<0) {
					throw new ApplicationException("Waiting room time cannot be negative");//User never sees this message.
				}
			}
			catch {
				MsgBox.Show(this,"Waiting room alert time is invalid.");
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			float.TryParse(textApptFontSize.Text,out float apptFontSize);//Save has checked it
			Changed|=EditedPrefs.UpdateInt(PrefName.AppointmentBubblesNoteLength,PIn.Int(textApptBubNoteLength.Text,false),label21.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AppointmentBubblesDisabled,checkAppointmentBubblesDisabled.Checked,checkAppointmentBubblesDisabled.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptBubbleDelay,checkApptBubbleDelay.Checked,checkApptBubbleDelay.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.SolidBlockouts,checkSolidBlockouts.Checked,checkSolidBlockouts.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptExclamationShowForUnsentIns,checkApptExclamation.Checked,checkApptExclamation.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptModuleRefreshesEveryMinute,checkApptRefreshEveryMinute.Checked,checkApptRefreshEveryMinute.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.WaitingRoomAlertColor,butColor.BackColor.ToArgb(),label23.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.AppointmentTimeLineColor,butApptLineColor.BackColor.ToArgb(),label25.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptModuleDefaultToWeek,checkApptModuleDefaultToWeek.Checked,checkApptModuleDefaultToWeek.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.ApptWeekViewStartDay,comboWeekViewStartDay.SelectedIndex,label45.Text);
			Changed|=EditedPrefs.UpdateDouble(PrefName.FormClickDelay,comboDelay.GetSelected<double>(),apptClickDelay.Text,doUseEnUSFormat:true);
			Changed|=EditedPrefs.UpdateString(PrefName.ApptFontSize,apptFontSize.ToStringNetFx(),label54.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.ApptProvbarWidth,PIn.Int(textApptProvbarWidth.Text,false),label58.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.WaitingRoomFilterByView,checkWaitingRoomFilterByView.Checked,checkWaitingRoomFilterByView.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.WaitingRoomAlertTime,PIn.Int(textWaitRoomWarn.Text,false),label22.Text);
			//Changed|=Prefs.UpdateBool(PrefName.ApptSecondaryProviderConsiderOpOnly,checkApptSecondaryProviderConsiderOpOnly.Checked);
			Changed|=EditedPrefs.UpdateInt(PrefName.ApptSchedEnforceSpecialty,comboApptSchedEnforceSpecialty.SelectedIndex,labelApptSchedEnforceSpecialty.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ReplaceExistingBlockout,checkReplaceBlockouts.Checked,checkReplaceBlockouts.Text);
			Changed|=EditedPrefs.Save(ApptTimeBars.PREF_PROV_TIME_ON_OP_BACKGROUND,POut.Bool(checkProvTimeOnOpBackground.Checked),
				() => POut.Bool(ApptTimeBars.IsProvTimeOnOpBackground()),
				() => ApptTimeBars.UpdateBoolPref(ApptTimeBars.PREF_PROV_TIME_ON_OP_BACKGROUND,checkProvTimeOnOpBackground.Checked),checkProvTimeOnOpBackground.Text);
			Changed|=EditedPrefs.Save(ApptTimeBars.PREF_SECONDARY_COLOR_NO_PROV_TIME,POut.Bool(checkTimeBarSecondaryColor.Checked),
				() => POut.Bool(ApptTimeBars.IsSecondaryColorNoProvTime()),
				() => ApptTimeBars.UpdateBoolPref(ApptTimeBars.PREF_SECONDARY_COLOR_NO_PROV_TIME,checkTimeBarSecondaryColor.Checked),checkTimeBarSecondaryColor.Text);
			Changed|=UpdateTrigger(PrefName.AppointmentTimeDismissedTrigger,comboTimeDismissed,label6.Text);//first: general messages go to this one
			Changed|=UpdateTrigger(PrefName.AppointmentTimeArrivedTrigger,comboTimeArrived,label3.Text);
			Changed|=UpdateTrigger(PrefName.AppointmentTimeSeatedTrigger,comboTimeSeated,label5.Text);
		}

		public void FillSynced() {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ApptSecondaryProviderConsiderOpOnly);
			checkApptSecondaryProviderConsiderOpOnly.Checked=PIn.Bool(prefValSync.PrefVal);
		}
		#endregion Methods - Public
	}
}
