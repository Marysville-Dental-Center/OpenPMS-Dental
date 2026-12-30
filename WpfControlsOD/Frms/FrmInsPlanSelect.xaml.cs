using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace OpenPmsDental {
///<summary></summary>
	public partial class FrmInsPlanSelect:FrmODBase {
		///<summary>After closing this form, this will contain the selected Plan.</summary>
		public InsPlan InsPlanSelected;
		///<summary>Supply a string here to start off the search with filtered employers.</summary>
		public string empText;
		///<summary>Supply a string here to start off the search with filtered carriers.</summary>
		public string carrierText;
		private DataTable _table;
		private bool trojan;
		///<summary>Supply a string here to start off the search with filtered group names.</summary>
		public string groupNameText;
		///<summary>Supply a string here to start off the search with filtered group nums.</summary>
		public string groupNumText;
		private FilterControlsAndAction _filterControlsAndAction;

		///<summary></summary>
		public FrmInsPlanSelect(){
			InitializeComponent();// Required for Windows Form Designer support
			Lang.F(this);
			Load+=FrmInsPlanSelect_Load;
			gridMain.CellDoubleClick+=gridMain_CellDoubleClick;
			PreviewKeyDown+=FrmInsPlanSelect_PreviewKeyDown;
		}

		private void FrmInsPlanSelect_Load(object sender, System.EventArgs e) {
			//USA uses "Group Num", Canada uses "Plan Number"
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				labelGroupNum.Text=Lang.g(this,"Plan Number");
			}
			else {
				labelGroupNum.Text=Lang.g(this,"Group Num");
			}
			Program program=Programs.GetCur(ProgramName.Trojan);
			if(program!=null && program.Enabled) {
				trojan=true;
			}
			else{
				labelTrojanID.Visible=false;
				textTrojanID.Visible=false;
			}
			textEmployer.Text=empText;
			textCarrier.Text=carrierText;
			textGroupName.Text=groupNameText;
			textGroupNum.Text=groupNumText;
			_filterControlsAndAction=new FilterControlsAndAction();
			_filterControlsAndAction.AddControl(textEmployer);
			_filterControlsAndAction.AddControl(textCarrier);
			_filterControlsAndAction.AddControl(textGroupName);
			_filterControlsAndAction.AddControl(textGroupNum);
			_filterControlsAndAction.AddControl(textPlanNum);
			_filterControlsAndAction.AddControl(textTrojanID);
			_filterControlsAndAction.AddControl(radioOrderCarrier);
			_filterControlsAndAction.AddControl(radioOrderEmp);
			_filterControlsAndAction.AddControl(checkShowHidden);
			_filterControlsAndAction.AddControl(checkLimit200);
			_filterControlsAndAction.FuncDb=RefreshFromDb;
			//59494 interval was 300 and MinChars was 0, but NADG was complaining about too many queries
			_filterControlsAndAction.SetInterval(500);
			_filterControlsAndAction.SetMinChars(4);
			_filterControlsAndAction.ActionComplete=FillGrid;
			ReadsLoad();
			Search();
		}

		private void FillGrid(object objectData) {
			Cursor=Cursors.Wait;
			_table=(DataTable)objectData;
			butBlank.IsEnabled=Security.IsAuthorized(EnumPermType.InsPlanEdit,true);
			string planNumSelected="";//the selected plan stays selected, wherever it is in the new list
			if(gridMain.SelectedIndices.Length==1){
				planNumSelected=gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag as string??"";
			}
			//USA uses Group Num, Canada uses Plan Num
			string groupNum="Group#";
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				groupNum="Plan#";
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lans.g("TableInsurancePlans","Employer"),160);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Carrier"),160);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Phone"),82){ IsPhoneNumber=true };//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the cell's menu when the softphone is on
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Address"),140);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","City"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","ST"),25);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Zip"),50);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans",groupNum),70);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Group Name"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","noE"),35);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","ElectID"),45);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Subs"),40);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Hidden"),45);
			gridMain.Columns.Add(col);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				col=new GridColumn(Lans.g("TableCarriers","CDAnet"),50);
				gridMain.Columns.Add(col);
			}
			if(trojan){
				col=new GridColumn(Lans.g("TableInsurancePlans","TrojanID"),60);
				gridMain.Columns.Add(col);
			}
			//PlanNote not shown
			gridMain.ListGridRows.Clear();
			GridRow row;
			//Carrier carrier;
			for(int i=0;i<_table.Rows.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_table.Rows[i]["EmpName"].ToString());
				row.Cells.Add(_table.Rows[i]["CarrierName"].ToString());
				row.Cells.Add(_table.Rows[i]["Phone"].ToString());
				row.Cells.Add(_table.Rows[i]["Address"].ToString());
				row.Cells.Add(_table.Rows[i]["City"].ToString());
				row.Cells.Add(_table.Rows[i]["State"].ToString());
				row.Cells.Add(_table.Rows[i]["Zip"].ToString());
				row.Cells.Add(_table.Rows[i]["GroupNum"].ToString());
				row.Cells.Add(_table.Rows[i]["GroupName"].ToString());
				row.Cells.Add(_table.Rows[i]["noSendElect"].ToString());
				row.Cells.Add(_table.Rows[i]["ElectID"].ToString());
				row.Cells.Add(_table.Rows[i]["subscribers"].ToString());
				row.Cells.Add(_table.Rows[i]["IsHidden"].ToString()=="0"?"":"X");
				if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
					row.Cells.Add((_table.Rows[i]["IsCDA"].ToString()=="0")?"":"X");
				}
				if(trojan){
					row.Cells.Add(_table.Rows[i]["TrojanID"].ToString());
				}
				row.Tag=_table.Rows[i]["PlanNum"].ToString();
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			int selectedRow=planNumSelected=="" ? -1 : gridMain.ListGridRows.FindIndex(x => (string)x.Tag==planNumSelected);
			if(selectedRow>-1) {
				gridMain.SetSelected(selectedRow,true);
			}
			Cursor=Cursors.Arrow;
		}

		private bool InsPlanExists(InsPlan insPlan) {
			if(insPlan==null || insPlan.PlanNum==0) {
				MsgBox.Show(this,"Insurance plan selected no longer exists.");
				Search();
				return false;
			}
			return true;
		}

		private void gridMain_CellDoubleClick(object sender,GridClickEventArgs e){
			Choose(e.Row);
		}

		private void Choose(int idxRow) {
			if(IsListOld || !TryGetPlan(PIn.Long(_table.Rows[idxRow]["PlanNum"].ToString()),out InsPlan insPlan) || !InsPlanExists(insPlan)) {
				return;
			}
			InsPlanSelected=insPlan;
			IsDialogOK=true;
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			Search();
		}

		private void butBlank_Click(object sender, System.EventArgs e) {
			InsPlanSelected=new InsPlan();
			IsDialogOK=true;
		}

		private void FrmInsPlanSelect_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
		}

		///<summary>This gets run on a background thread so that the UI will not lock up.</summary>
		private object RefreshFromDb(){
			return Dispatcher.Invoke(MakeRead)();
		}

		///<summary>What the boxes ask for now, to be read on any thread.</summary>
		private Func<DataTable> MakeRead() {
			string employer=textEmployer.Text;
			string carrier=textCarrier.Text;
			string groupName=textGroupName.Text;
			string groupNum=textGroupNum.Text;
			string planNum=textPlanNum.Text;
			string trojanID=textTrojanID.Text;
			bool isByEmployer=radioOrderEmp.Checked;
			bool isShowHidden=checkShowHidden.Checked==true;
			bool isIncludeAll=checkLimit200.Checked==false;
			return () => InsPlans.GetBigList(isByEmployer,employer,carrier,groupName,groupNum,planNum,trojanID,isShowHidden,isIncludeAll);
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(gridMain.SelectedIndices.Length==0){
				MessageBox.Show(Lans.g(this,"Please select an item first."));
				return;
			}
			if(gridMain.SelectedIndices.Length>1) {
				MessageBox.Show(Lans.g(this,"Please select only one item first."));
				return;
			}
			Choose(gridMain.SelectedIndices[0]);
		}
	}
}