using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TasksArea;
using System.Linq;
using CodeBase;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormTaskListEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private TaskList _taskList;
		///<summary>The list as the window loaded it.</summary>
		private readonly TaskList _taskListOld;
		///<summary></summary>
		public bool IsNew;

		///<summary></summary>
		public FormTaskListEdit(TaskList taskList)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<TaskList>(textDescript,nameof(TaskList.Descript));
			_taskList=taskList;
			_taskListOld=taskList.Copy();
			Lan.F(this);
		}

		private void FormTaskListEdit_Load(object sender, System.EventArgs e) {
			if(ODBuild.IsDebug()) {
				labelTaskListNum.Visible=true;
				textTaskListNum.Visible=true;
				textTaskListNum.Text=_taskList.TaskListNum.ToString();
			}
			bool isTasksUseRepeating=PrefC.GetBool(PrefName.TasksUseRepeating);
			if(!isTasksUseRepeating){//Repeating Task List (Legacy) disabled.
				labelDate.Visible=false;
				labelDate2.Visible=false;
				labelDateType.Visible=false;
				textDateTL.Visible=false;
				listDateType.Visible=false;
				checkFromNum.Visible=false;
			}
			textDescript.Text=_taskList.Descript;
			if(_taskList.DateTL.Year>1880){
				textDateTL.Text=_taskList.DateTL.ToShortDateString();
			}
			listDateType.Items.AddEnums<TaskDateType>();
			listDateType.SetSelectedEnum(_taskList.DateType);
			if(_taskList.FromNum==0){
				checkFromNum.Checked=false;
				checkFromNum.Enabled=false;
			}
			else{
				checkFromNum.Checked=true;
			}
			if(_taskList.IsRepeating){
				textDateTL.Enabled=false;
				listObjectType.Enabled=false;
				if(_taskList.Parent!=0){//not a main parent
					listDateType.Enabled=false;
				}
			}
			listObjectType.Items.AddEnums<TaskObjectType>();
			listObjectType.SetSelectedEnum(_taskList.ObjectType);
			FillComboGlobalFilter();
		}

		private void FillComboGlobalFilter() {
			if((EnumTaskFilterType)PrefC.GetInt(PrefName.TasksGlobalFilterType)==EnumTaskFilterType.Disabled) {
				comboGlobalFilter.Visible=false;
				labelGlobalFilter.Visible=false;
				return;
			}
			comboGlobalFilter.Items.Add(Lan.g(this,EnumTaskFilterType.Default.GetDescription()),EnumTaskFilterType.Default);
			comboGlobalFilter.Items.Add(Lan.g(this,EnumTaskFilterType.None.GetDescription()),EnumTaskFilterType.None);
			if(PrefC.HasClinicsEnabled) {
				comboGlobalFilter.Items.Add(Lan.g(this,EnumTaskFilterType.Clinic.GetDescription()),EnumTaskFilterType.Clinic);
				if(Defs.GetDefsForCategory(DefCat.Regions).Count>0) {
					comboGlobalFilter.Items.Add(Lan.g(this,EnumTaskFilterType.Region.GetDescription()),EnumTaskFilterType.Region);
				}
			}
			comboGlobalFilter.SetSelectedEnum(_taskList.GlobalTaskFilterType);
			if(comboGlobalFilter.SelectedIndex!=-1) {
				return;
			}
			errorProvider1.SetError(comboGlobalFilter,$"Previous selection \"{_taskList.GlobalTaskFilterType.GetDescription()}\" is no longer available.  "
				+"Saving will overwrite previous setting.");
			comboGlobalFilter.SelectedIndex=0;
		}

		private void comboGlobalFilter_SelectionChangeCommitted(object sender,EventArgs e) {
			errorProvider1.SetError(comboGlobalFilter,string.Empty);//Clear the error, if applicable.
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textDateTL.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			_taskList.Descript=textDescript.Text;
			_taskList.DateTL=PIn.Date(textDateTL.Text);
			_taskList.DateType=listDateType.GetSelected<TaskDateType>();
			if(!checkFromNum.Checked){//user unchecked the box
				_taskList.FromNum=0;
			}
			_taskList.ObjectType=listObjectType.GetSelected<TaskObjectType>();
			//Save filter type only if filtering is not disabled in Task Preferences.
			if((EnumTaskFilterType)PrefC.GetInt(PrefName.TasksGlobalFilterType)!=EnumTaskFilterType.Disabled) {
				_taskList.GlobalTaskFilterType=comboGlobalFilter.GetSelected<EnumTaskFilterType>();
			}
			if(IsNew) {
				try{
					TaskLists.Insert(_taskList);
				}
				catch(Exception ex){
					MessageBox.Show(ex.Message);
					return;
				}
				if(!TaskCalls.IsOn()) {//MA-ROUTE-TASKS: the API writes it
					SecurityLogs.MakeLogEntry(EnumPermType.TaskListCreate,0,_taskList.Descript+" "+Lan.g(this,"added"));
				}
				DialogResult=DialogResult.OK;
				return;
			}
			try{
				if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS: refused when someone else changed it
					TaskLists.Update(_taskList,_taskListOld);
				}
				else {
					TaskLists.Update(_taskList);
				}
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
				if(TaskCalls.IsOn()) {
					OpenPmsDentalBusiness.Api.SetupLists.SetupListRefusal.CopyColumns(_taskListOld,_taskList);//the list behind shows this object
				}
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}
