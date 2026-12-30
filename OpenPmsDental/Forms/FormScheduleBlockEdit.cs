using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormScheduleBlockEdit : FormODBase	{
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private Schedule _schedule;
		private long _clinicNum;
		private List<Operatory> _listOperatories;
		///<summary>Operatories the blockout is in that the list does not show: another clinic's, or hidden ones. Saving keeps them.</summary>
		private List<long> _listOpNumsNotShown=new List<long>();
		private List<Def> _listDefsBlockoutCategories;
		///<summary>25.1: the blockout type when the window opened. 0 for a new blockout.</summary>
		private long _blockoutTypeOriginal;
		///<summary>READS-S2: whether an operatory is in the list. The schedule leaves out those that it does not show to the user; a blockout that is in one keeps it. Null: all.</summary>
		public Func<long,bool> FuncIsOpOffered;
		///<summary>MA-ROUTE-APPT: the blockout as it was loaded.</summary>
		private Schedule _scheduleOld;

		///<summary>Setting clinicNum to 0 will show all operatories, otherwise only operatories for the clinic passed in will show.  
		///If a list of defs is passed in it will fill the blockout type select box.  If no list is passed in, it will show all defs.</summary>
		public FormScheduleBlockEdit(Schedule schedule, long clinicNum, List<Def> listDefsToShow=null) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Schedule>(textNote,nameof(Schedule.Note));
			_schedule=schedule;
			_clinicNum=clinicNum;
			_listDefsBlockoutCategories=listDefsToShow;
			Lan.F(this);
		}

		private void FormScheduleBlockEdit_Load(object sender,System.EventArgs e) {
			listType.Items.Clear();
			//This list will be null if there isn't a passed in list.  We pass in lists if we want to show a special modified list.
			if(_listDefsBlockoutCategories==null) {
				//25.1: only the types this user may manage. NS/DC-flagged types need BlockoutsFlagged.
				//25.4: unflagged types need Blockout Add for a new blockout and Blockout Edit for an existing one.
				_listDefsBlockoutCategories=BlockoutPerms.ForCurrentUser().FilterTypes(Defs.GetDefsForCategory(DefCat.BlockoutTypes,true),
					IsNew ? BlockoutAction.Create : BlockoutAction.Edit);
			}
			_blockoutTypeOriginal=IsNew ? 0 : _schedule.BlockoutType;
			_scheduleOld=_schedule.Copy();
			//25.1: Delete follows the permission for the blockout's own type (25.4: Blockout Delete for an unflagged type).
			if(!IsNew && !Security.IsAuthorized(BlockoutPerms.GetPermType(BlockoutAction.Delete,_schedule.BlockoutType),true)) {
				butDelete.Enabled=false;
			}
			listType.Items.AddList(_listDefsBlockoutCategories,x => x.ItemName);
			listType.SetSelectedDefNum(DefCat.BlockoutTypes,_schedule.BlockoutType);
			if(listType.Items.Count==0){
				MsgBox.Show(this,"You must setup blockout types first in Setup-Definitions.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(listType.GetSelectedDefNum()==0){
				listType.SelectedIndex=0;
			}
			listOp.Items.Clear();
			//Filter clinics by the clinic passed in.
			List<Operatory> listOperatories=Operatories.GetDeepCopy(true);
			_listOperatories=new List<Operatory>();
			//Get all op nums for this schedule, as _schedCur.Ops may not actually contain all of them.
			//READS-APPT: the schedule read through the API holds each blockout with all of its operatories, also those it does not show, and the save is refused when they were changed since.
			List<long> listSchedOpNums=_schedule.ScheduleNum==0 ? new List<long>() : IsReadThroughApi ? _schedule.Ops.ToList() : ScheduleOps.GetForSched(_schedule.ScheduleNum).Select(x=>x.OperatoryNum).ToList();
			for(int i=0;i<listOperatories.Count;i++) {
				if(PrefC.HasClinicsEnabled && _clinicNum!=0) {//Using clinics and a clinic filter was passed in.
					if(listOperatories[i].ClinicNum!=_clinicNum) {
						continue;
					}
				}
				if(FuncIsOpOffered!=null && !FuncIsOpOffered(listOperatories[i].OperatoryNum)) {
					continue;
				}
				listOp.Items.Add(listOperatories[i].OpName);
				_listOperatories.Add(listOperatories[i]);
				if(_schedule.Ops.Contains(listOperatories[i].OperatoryNum) || listSchedOpNums.Contains(listOperatories[i].OperatoryNum)) {
					listOp.SetSelected(listOp.Items.Count-1);
				}
			}
			//Operatories of another clinic, or hidden ones, are not in the list, so the user cannot have meant to remove them.
			_listOpNumsNotShown=listSchedOpNums.FindAll(x => !_listOperatories.Exists(y => y.OperatoryNum==x));
			DateTime time;
			for(int i=0;i<24;i++){
				time=DateTime.Today+TimeSpan.FromHours(7)+TimeSpan.FromMinutes(30*i);
				comboStart.Items.Add(time.ToShortTimeString());
				comboStop.Items.Add(time.ToShortTimeString());
			}
			comboStart.Text=_schedule.StartTime.ToShortTimeString();
			comboStop.Text=_schedule.StopTime.ToShortTimeString();
			textNote.Text=_schedule.Note;
			comboStart.Select();
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(!IsNew && !Security.IsAuthorized(BlockoutPerms.GetPermType(BlockoutAction.Delete,_blockoutTypeOriginal))) {//25.1; 25.4: Blockout Delete.
				return;
			}
			if(MessageBox.Show(Lan.g(this,"Delete Blockout?"),"",MessageBoxButtons.OKCancel)!=DialogResult.OK){
			  return;   
			}
			if(IsNew){
				DialogResult=DialogResult.Cancel; 
			}
			else if(!AppointmentL.TrySave(this,() => Schedules.DeleteBlockout(_schedule,BlockoutAction.Delete))) {
				return;
			}
			DialogResult=DialogResult.Cancel;
		}

		///<summary>READS-APPT: the operatories and the blockouts in the way are not read before the save.</summary>
		private static bool IsReadThroughApi {
			get { return ApiRouting.IsReadInThisBuild(ApiArea.Appointments) && AppointmentCalls.IsOn(); }
		}

		private bool IsReplacingAgreed() {
			return MsgBox.Show(this,MsgBoxButtons.OKCancel,"Creating this blockout will cause blockouts to overlap. Continuing will delete the existing "
				+"blockout(s). Continue?");
		}

		///<summary>What the API asks at the save: about the blockouts in the way in the words of this window.</summary>
		private string AskToReplace(ApiQuestion apiQuestion) {
			if(apiQuestion.Code==ScheduleSaves.AnswerBlockoutReplace) {
				return AppointmentAnswer.Of(IsReplacingAgreed());
			}
			return AppointmentL.Ask(apiQuestion);
		}

		private void butSave_Click(object sender, System.EventArgs e) { 
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(listOp.SelectedIndices.Count==0){
				MsgBox.Show(this,"Please select at least one operatory first.");
				return;
			}
			try{
				_schedule.StartTime=DateTime.Parse(comboStart.Text).TimeOfDay;
				_schedule.StopTime=DateTime.Parse(comboStop.Text).TimeOfDay;
			}
			catch{
				MsgBox.Show(this,"Incorrect time format");
				return;
			}
			long blockoutTypeNew=listType.GetSelectedDefNum();//also one that was hidden since
			//25.1: the new type's permission, and on an edit also the original type's permission (changing between kinds needs both).
			//25.4: for an unflagged type that is Blockout Add on a new blockout and Blockout Edit on an existing one.
			BlockoutAction blockoutAction=IsNew ? BlockoutAction.Create : BlockoutAction.Edit;
			if(!Security.IsAuthorized(BlockoutPerms.GetPermType(blockoutAction,blockoutTypeNew))) {
				return;
			}
			if(!IsNew && !Security.IsAuthorized(BlockoutPerms.GetPermType(BlockoutAction.Edit,_blockoutTypeOriginal))) {
				return;
			}
			_schedule.Note=textNote.Text;
			_schedule.BlockoutType=blockoutTypeNew;
			_schedule.Ops=new List<long>();
			for(int i=0;i<listOp.SelectedIndices.Count;i++){
				_schedule.Ops.Add(_listOperatories[listOp.SelectedIndices[i]].OperatoryNum);
			}
			_schedule.Ops.AddRange(_listOpNumsNotShown);//The blockout stays in the operatories this window does not list.
			try {
				Schedules.Validate(_schedule);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			if(IsReadThroughApi) {//the save itself looks for those in the way, and asks or refuses
				if(AppointmentL.TrySave(this,() => Schedules.SaveBlockout(_schedule,new List<Schedule>(),IsNew ? BlockoutAction.Create : BlockoutAction.Edit,_scheduleOld,AskToReplace))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			List<Schedule> listOverlapSchedules;
			if(Schedules.Overlaps(_schedule,out listOverlapSchedules)) {
				if(!PrefC.GetBool(PrefName.ReplaceExistingBlockout) || !Schedules.IsAppointmentBlocking(_schedule.BlockoutType)) {
					MsgBox.Show(this,"Blockouts not allowed to overlap.");
					return;
				}
				//25.4: replacing deletes the overlapping blockouts, which needs the delete permission of each one's kind.
				if(!BlockoutPerms.GetPermTypesToDelete(listOverlapSchedules).All(x => Security.IsAuthorized(x))) {
					return;
				}
				if(!IsReplacingAgreed()) {
					return;
				}
			}
			if(AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: with its entry
				if(AppointmentL.TrySave(this,() => Schedules.SaveBlockout(_schedule,listOverlapSchedules,IsNew ? BlockoutAction.Create : BlockoutAction.Edit,_scheduleOld))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(IsNew) {
				try {
					Schedules.SaveBlockout(_schedule,listOverlapSchedules);
					Schedules.BlockoutLogHelper(BlockoutAction.Create,_schedule);
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
				DialogResult=DialogResult.OK;	
				return;
			}
			try {
				Schedules.SaveBlockout(_schedule,listOverlapSchedules);
				Schedules.BlockoutLogHelper(BlockoutAction.Edit,_schedule);
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}