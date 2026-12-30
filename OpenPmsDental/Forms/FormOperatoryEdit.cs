using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormOperatoryEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private Operatory _operatory;
		public List<Operatory> ListOperatories;
		///<summary>This reference is passed in because it's needed for the "Update Provs on Future Appts" tool.</summary>
		public ControlAppt ControlApptRef;

		///<summary></summary>
		public FormOperatoryEdit(Operatory operatory) {
			_operatory=operatory;
			ControlApptRef=null;
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Operatory>(textOpName,nameof(Operatory.OpName));
			_textLimits.Set<Operatory>(textAbbrev,nameof(Operatory.Abbrev));
			Lan.F(this);
		}

		private void FormOperatoryEdit_Load(object sender, System.EventArgs e) {
			textOpName.Text=_operatory.OpName;
			textAbbrev.Text=_operatory.Abbrev;
			checkIsHidden.Checked=_operatory.IsHidden;
			comboClinic.SelectClinicOfRow(_operatory.ClinicNum,IsNew);//can be 0
			FillCombosProv();
			comboProv.SetSelectedProvNum(_operatory.ProvDentist);
			comboHyg.SetSelectedProvNum(_operatory.ProvHygienist);
			checkIsHygiene.Checked=_operatory.IsHygiene;
			checkSetProspective.Checked=_operatory.SetProspective;
			if(ControlApptRef==null) {
				butUpdateProvs.Visible=false;
				label5.Visible=false;
				label11.Visible=false;
			}
			comboOpType.Items.AddDefNone(); //Add none so can clear the Operatory Type
			comboOpType.Items.AddDefs(Defs.GetDefsForCategory(DefCat.OperatoryTypes,true));
			comboOpType.SetSelectedDefNum(_operatory.OperatoryType);
		}

		private void butPickProv_Click(object sender,EventArgs e) {
			FrmProviderPick frmProviderPick=new FrmProviderPick(comboProv.Items.GetAll<Provider>());
			frmProviderPick.ProvNumSelected=comboProv.GetSelectedProvNum();
			frmProviderPick.ShowDialog();
			if(!frmProviderPick.IsDialogOK) {
				return;
			}
			comboProv.SetSelectedProvNum(frmProviderPick.ProvNumSelected);
		}

		private void butPickHyg_Click(object sender,EventArgs e) {
			FrmProviderPick frmProviderPick=new FrmProviderPick(comboHyg.Items.GetAll<Provider>());
			frmProviderPick.ProvNumSelected=comboHyg.GetSelectedProvNum();
			frmProviderPick.ShowDialog();
			if(!frmProviderPick.IsDialogOK) {
				return;
			}
			comboHyg.SetSelectedProvNum(frmProviderPick.ProvNumSelected);
		}

		private void ComboClinic_SelectionChangeCommitted(object sender, EventArgs e){
			FillCombosProv();
		}

		///<summary>Fills combo provider based on which clinic is selected and attempts to preserve provider selection if any.</summary>
		private void FillCombosProv() {
			long provNum=comboProv.GetSelectedProvNum();
			comboProv.Items.Clear();
			comboProv.Items.AddProvNone();
			comboProv.Items.AddProvsAbbr(Providers.GetProvsForClinic(comboClinic.ClinicNumSelected));
			comboProv.SetSelectedProvNum(provNum);
			provNum=comboHyg.GetSelectedProvNum();
			comboHyg.Items.Clear();
			comboHyg.Items.AddProvNone();
			comboHyg.Items.AddProvsAbbr(Providers.GetProvsForClinic(comboClinic.ClinicNumSelected));
			comboHyg.SetSelectedProvNum(provNum);
		}

		private void ButUpdateProvs_Click(object sender, EventArgs e){
			if(IsNew || _operatory.OperatoryNum==0) {//opened again from the list that stores it only when it closes
				MsgBox.Show(this,"Not for new operatories.");
				return;
			}
			//Check against cache. Instead of saving changes, make them get out and reopen. Safer and simpler.
			Operatory operatory=Operatories.GetOperatory(_operatory.OperatoryNum);
			if(operatory.OpName!=textOpName.Text
				|| operatory.Abbrev!=textAbbrev.Text
				|| operatory.IsHidden!=checkIsHidden.Checked
				|| operatory.ClinicNum!=comboClinic.GetClinicNumToStore(operatory.ClinicNum)
				|| operatory.ProvDentist!=comboProv.GetSelectedProvNum()
				|| operatory.ProvHygienist!=comboHyg.GetSelectedProvNum()
				|| operatory.IsHygiene!=checkIsHygiene.Checked
				|| operatory.SetProspective!=checkSetProspective.Checked)
			{
				MsgBox.Show(this,"Changes were detected above.  Save all changes, get completely out of the operatories window, and then re-enter.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.Setup) || !Security.IsAuthorized(EnumPermType.AppointmentEdit)) {
				return;
			}
			//Operatory operatory=Operatories.GetOperatory(contrApptPanel.OpNumClicked);
			if(Security.CurUser.ClinicIsRestricted && !Clinics.GetForUserod(Security.CurUser).Exists(x => x.ClinicNum==_operatory.ClinicNum)) {
				MsgBox.Show(this,"You are restricted from accessing the clinic belonging to the selected operatory.  No changes will be made.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,
				"WARNING: We recommend backing up your database before running this tool.  "
				+"This tool may take a very long time to run and should be run after hours.  "
				+"In addition, this tool could potentially change hundreds of appointments.  "
				+"The changes made by this tool can only be manually reversed.  "
				+"Are you sure you want to continue?"))
			{
				return;
			}
			if(AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: with its checks and its entries, over the whole operatory
				List<long> listAptNumsSkipped=new List<long>();
				Cursor=Cursors.WaitCursor;
				bool isDone=AppointmentL.TrySave(this,() => {
					AppointmentCalls.IsRouted();//throws when the API cannot be used
					listAptNumsSkipped=AppointmentSetupSaves.UpdateProviders(_operatory.OperatoryNum);
				});
				Cursor=Cursors.Default;
				List<Appointment> listAppointmentsSkipped=new List<Appointment>();
				if(isDone && listAptNumsSkipped.Count>0) {
					if(!ApiRouting.IsReadInThisBuild(ApiArea.Appointments)) {
						listAppointmentsSkipped=Appointments.GetMultApts(listAptNumsSkipped);
					}
					else if(!AppointmentL.TrySave(this,() => listAppointmentsSkipped=AppointmentConflicts.Get(listAptNumsSkipped))) {//READS-SETUP
						return;
					}
				}
				if(listAppointmentsSkipped.Count>0) {
					ControlAppt.ShowProvsSkipped(listAppointmentsSkipped);
				}
				else if(isDone) {
					MsgBox.Show(this,"Done");
				}
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,Lan.g(this,"Update Provs on Future Appts tool run on operatory ")+_operatory.Abbrev+".");
			List<Appointment> listAppointments=Appointments.GetAppointmentsForOpsByPeriod(new List<long>() {_operatory.OperatoryNum},DateTime.Now);//no end date, so all future
			List<Appointment> listAppointmentsOld=new List<Appointment>();
			for(int i=0;i<listAppointments.Count;i++) {
				listAppointmentsOld.Add(listAppointments[i].Copy());
			}
			bool isUpdateSuccessful=ControlApptRef.MoveAppointments(listAppointments,listAppointmentsOld,_operatory);
			if(isUpdateSuccessful) {
				MsgBox.Show(this,"Done");
			}
		}

		///<summary>countElsewhere: a user who is limited to clinics doesn't find all of the appointments, so the window says how many are in others.</summary>
		private string GetTextFutureApts(int count,int countElsewhere) {
			string text=Lan.g(this,"Operatory cannot be hidden if there are future appointments.");
			if(countElsewhere==0) {
				return text;
			}
			return text+"\r\n"+Lan.g(this,"Future appointments:")+" "+count+". "+Lan.g(this,"Of these, in clinics that you cannot open:")+" "+countElsewhere+".";
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textOpName.Text==""){
				MsgBox.Show(this,"Operatory name cannot be blank.");
				return;
			}
			if(checkIsHidden.Checked==true) {
				int count=0;
				int countElsewhere=0;
				if(!AppointmentL.TrySave(this,() => count=Operatories.CountFutureApts(_operatory.OperatoryNum,out countElsewhere))) {
					return;
				}
				if(count>0) {
					MessageBox.Show(GetTextFutureApts(count,countElsewhere));
					checkIsHidden.Checked=false;
					return;
				}
			}
			_operatory.OpName=textOpName.Text;
			_operatory.OperatoryType=comboOpType.GetSelectedDefNum();
			_operatory.Abbrev=textAbbrev.Text;
			_operatory.IsHidden=checkIsHidden.Checked;
			_operatory.ClinicNum=comboClinic.GetClinicNumToStore(_operatory.ClinicNum);
			_operatory.ProvDentist=comboProv.GetSelectedProvNum();
			_operatory.ProvHygienist=comboHyg.GetSelectedProvNum();
			_operatory.IsHygiene=checkIsHygiene.Checked;
			_operatory.SetProspective=checkSetProspective.Checked;
			//IsWebSched and the Web Sched appointment type links were set up for Open Dental's hosted Web Sched, which was removed. They are left as they are.
			if(IsNew) {
				ListOperatories.Insert(_operatory.ItemOrder,_operatory);//Insert into list at appropriate spot
				for(int i=0;i<ListOperatories.Count;i++) {
					ListOperatories[i].ItemOrder=i;//reset/correct item orders
				}
			}
			DialogResult=DialogResult.OK;
		}

	}
}