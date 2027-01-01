using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormApptViews : FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		///<summary>The lists were read and every box shows what is stored. Else nothing is saved as the window closes: a box that was never filled is no choice.</summary>
		private bool _isRead;
		private bool _changed;
		private List<ApptView> _listApptViews;

		///<summary></summary>
		public FormApptViews()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormApptViews_Load(object sender, System.EventArgs e) {
			_isRead=TaskSideWindows.TryRead(this,FillWindow);
			if(!_isRead) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			comboClinic.ClinicNumSelected=Clinics.ClinicNum;
			FillViewList();
			if(PrefC.GetInt(PrefName.AppointmentTimeIncrement)==5){
				radioFive.Checked=true;
			}
			else if(PrefC.GetInt(PrefName.AppointmentTimeIncrement)==10) {
				radioTen.Checked=true;
			}
			else{
				radioFifteen.Checked=true;
			}
		}

		private void FillViewList(){
			ApptViews.RefreshCache();
			ApptViewItems.RefreshCache();
			listViews.Items.Clear();
			_listApptViews=new List<ApptView>();
			List<ApptView> listApptViews=ApptViews.GetDeepCopy();
			string F;
			listApptViews=listApptViews.FindAll(x => x.ClinicNum==comboClinic.ClinicNumSelected);
			for(int i=0;i<listApptViews.Count;i++){
				if(listViews.Items.Count<12){
					F="F"+(listViews.Items.Count+1).ToString()+"-";
				}
				else{
					F="";
				}
				listViews.Items.Add(F+listApptViews[i].Description);
				_listApptViews.Add(listApptViews[i]);
			}
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			FillViewList();
		}
		
		private void butAdd_Click(object sender, System.EventArgs e) {
			ApptView apptView=new ApptView();
			if(_listApptViews.Count==0) {
				apptView.ItemOrder=0;
			}
			else {
				apptView.ItemOrder=_listApptViews[_listApptViews.Count-1].ItemOrder+1;
			}
			apptView.ApptTimeScrollStart=DateTime.Parse("08:00:00").TimeOfDay;//default to 8 AM
			apptView.RowsPerIncr=1;//Should never be zero because it will cause OD to hang on an infinite loop.
			if(!AppointmentCalls.IsOn()) {//else it is saved with its rows
				ApptViews.Insert(apptView);//this also gets the primary key
			}
			using FormApptViewEdit formApptViewEdit=new FormApptViewEdit();
			formApptViewEdit.ApptViewCur=apptView;
			formApptViewEdit.IsNew=true;
			formApptViewEdit.ClinicNumInitial=comboClinic.ClinicNumSelected;
			formApptViewEdit.ShowDialog();
			if(formApptViewEdit.DialogResult!=DialogResult.OK){
				return;
			}
			_changed=true;
			FillViewList();
			listViews.SelectedIndex=listViews.Items.Count-1;//this works even if no items
		}

		private void listViews_SelectedIndexChanged(object sender,EventArgs e) {
			butCopy.Enabled=(listViews.SelectedIndex!=-1);
		}

		///<summary>24.4 Copy View: copies the selected view with all of its settings and items, then opens the copy. Cancel deletes the copy, as
		///with Add.</summary>
		private void butCopy_Click(object sender,EventArgs e) {
			if(listViews.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select a view first.");
				return;
			}
			int selectedIndex=listViews.SelectedIndex;
			ApptView apptViewSource=_listApptViews[selectedIndex];
			bool isRouted=AppointmentCalls.IsOn();//MA-ROUTE-APPT: the copy is stored by its window's OK, with its line in the Audit Trail; Cancel leaves nothing
			ApptView apptViewCopy=isRouted ? ApptViews.MakeCopy(apptViewSource) : ApptViews.CopyView(apptViewSource.ApptViewNum);
			if(apptViewCopy==null) {
				MsgBox.Show(this,"The selected view no longer exists.");
				FillViewList();
				return;
			}
			if(!isRouted) {
				_changed=true;
				ApptViews.RefreshCache();
				ApptViewItems.RefreshCache();//The edit window reads the copy's items from the cache.
			}
			using FormApptViewEdit formApptViewEdit=new FormApptViewEdit();
			formApptViewEdit.ApptViewCur=apptViewCopy;
			formApptViewEdit.IsNew=true;//Cancel deletes the copy.
			formApptViewEdit.IsCopy=true;//Keeps the copied settings instead of the defaults for a new view.
			formApptViewEdit.ApptViewNumCopied=isRouted ? apptViewSource.ApptViewNum : 0;
			formApptViewEdit.ClinicNumInitial=apptViewSource.ClinicNum;
			formApptViewEdit.ShowDialog();
			FillViewList();
			if(formApptViewEdit.DialogResult!=DialogResult.OK) {
				if(selectedIndex<listViews.Items.Count) {
					listViews.SelectedIndex=selectedIndex;
				}
				return;
			}
			_changed=true;
			if(!isRouted) {//else the API entered it with the copy
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,ApptViews.GetCopyLogText(apptViewSource.Description,formApptViewEdit.ApptViewCur.Description));
			}
			listViews.SelectedIndex=_listApptViews.FindIndex(x => x.ApptViewNum==apptViewCopy.ApptViewNum);//-1 if the copy moved to another clinic.
		}

		private void listViews_DoubleClick(object sender, System.EventArgs e) {
			if(listViews.SelectedIndex==-1){
				return;
			}
			int selected=listViews.SelectedIndex;
			ApptView apptView=_listApptViews[listViews.SelectedIndex];
			using FormApptViewEdit formApptViewEdit=new FormApptViewEdit();
			formApptViewEdit.ApptViewCur=apptView;
			formApptViewEdit.ClinicNumInitial=comboClinic.ClinicNumSelected;
			formApptViewEdit.ShowDialog();
			if(formApptViewEdit.DialogResult!=DialogResult.OK){
				return;
			}
			_changed=true;
			FillViewList();
			if(selected<listViews.Items.Count) {
				listViews.SelectedIndex=selected;
			}
			else {
				listViews.SelectedIndex=-1;
			}
		}

		private void butUp_Click(object sender, System.EventArgs e) {
			if(listViews.SelectedIndex==-1){
				MessageBox.Show(Lan.g(this,"Please select a category first."));
				return;
			}
			if(listViews.SelectedIndex==0){
				return;//can't go up any more
			}
			if(AppointmentCalls.IsOn()) {
				MoveThroughApi(listViews.SelectedIndex,isUp:true);
				return;
			}
			ApptView apptView=_listApptViews[listViews.SelectedIndex];
			ApptViews.Move(_listApptViews,listViews.SelectedIndex,isUp:true);
			_changed=true;
			FillViewList();
			listViews.SelectedIndex=_listApptViews.FindIndex(x => x.ApptViewNum==apptView.ApptViewNum);
		}

		private void butDown_Click(object sender, System.EventArgs e) {
			if(listViews.SelectedIndex==-1){
				MessageBox.Show(Lan.g(this,"Please select a category first."));
				return;
			}
			if(listViews.SelectedIndex==listViews.Items.Count-1){
				return;//can't go down any more
			}
			if(AppointmentCalls.IsOn()) {
				MoveThroughApi(listViews.SelectedIndex,isUp:false);
				return;
			}
			ApptView apptView=_listApptViews[listViews.SelectedIndex];
			ApptViews.Move(_listApptViews,listViews.SelectedIndex,isUp:false);
			_changed=true;
			FillViewList();
			listViews.SelectedIndex=_listApptViews.FindIndex(x => x.ApptViewNum==apptView.ApptViewNum);
		}

		///<summary>MA-ROUTE-APPT: the move in one request, and the views are shown as they are stored.</summary>
		private void MoveThroughApi(int index,bool isUp) {
			long apptViewNum=_listApptViews[index].ApptViewNum;
			AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentSetupSaves.ReorderViews(OpenPmsDentalBusiness.Api.SetupLists.SetupListsApi.Moved(_listApptViews,index,isUp));
				_changed=true;
			});
			FillViewList();
			listViews.SelectedIndex=_listApptViews.FindIndex(x => x.ApptViewNum==apptViewNum);
		}

		private void butProcColors_Click(object sender,EventArgs e) {
			using FormProcApptColors formProcApptColors=new FormProcApptColors();
			formProcApptColors.ShowDialog();
			DialogResult=DialogResult.None;//This is required to prevent FormApptViews from closing.
		}

		private void FormApptViews_FormClosing(object sender,FormClosingEventArgs e) {
			if(!_isRead) {
				return;
			}
			int newIncrement=15;
			if(radioFive.Checked) {
				newIncrement=5;
			}
			if(radioTen.Checked) {
				newIncrement=10;
			}
			if(!PrefsL.TrySaveClosing(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				if(Prefs.UpdateInt(PrefName.AppointmentTimeIncrement,newIncrement)){
					DataValid.SetInvalid(InvalidType.Prefs);
				}
			},Text)) {
				e.Cancel=true;
				return;
			}
			if(_changed){
				AppointmentL.SetInvalid(InvalidType.Views);
			}
		}

	}
}