// Routine maintenance (docs/specs/routine-maintenance.md): the due and overdue board, opened from the Manage module and from the alerts.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Every maintenance item with its due date and status: overdue, due soon (within its reminder lead time) and upcoming. Records a
	///completion (double-click or Record), sets items up (Add Item, Edit Item) and opens the history. Viewing needs only the Manage module;
	///setup needs MaintenanceSetup and recording MaintenanceRecord.</summary>
	public partial class FormMaintBoard:FormODBase {
		private List<MaintItem> _listMaintItems=new List<MaintItem>();
		private List<MaintRecord> _listMaintRecords=new List<MaintRecord>();
		private List<MaintBoardRow> _listMaintBoardRows=new List<MaintBoardRow>();
		private List<Equipment> _listEquipments=new List<Equipment>();
		///<summary>The server's date, read when the window opens and on Refresh.</summary>
		private DateTime _dateToday;
		///<summary>The work days due dates move to (MAINT-2), read with the items.</summary>
		private MaintWorkCalendar _maintWorkCalendar;
		private int _pagesPrinted;
		private bool _isHeadingPrinted;
		private int _heightHeading;
		private const string FILTER_ALL="all";
		private const string FILTER_UNASSIGNED="none";
		///<summary>OS-ALERTS: the item a maintenance reminder of the OpenPMS API opened the board on (its Resource /maintitems/{n}), selected when the
		///board opens; 0 for none.</summary>
		public long MaintItemNumShown;

		public FormMaintBoard() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormMaintBoard_Load(object sender,EventArgs e) {
			if(!RefreshData()) {
				OpeningWindow.CloseLater(this);
				return;
			}
			FillComboAssignee();
			FillGrid();
			SelectItemShown();
		}

		///<summary>OS-ALERTS: selects the item a reminder opened the board on, showing hidden items when it is hidden (the filters start at All).</summary>
		private void SelectItemShown() {
			if(MaintItemNumShown==0) {
				return;
			}
			MaintItem maintItem=_listMaintItems.Find(x => x.MaintItemNum==MaintItemNumShown);
			if(maintItem==null) {
				return;//Deleted since the reminder was raised.
			}
			if(maintItem.IsHidden && !checkShowHidden.Checked) {
				checkShowHidden.Checked=true;
				FillGrid();
			}
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				if(gridMain.ListGridRows[i].Tag is MaintBoardRow maintBoardRow && maintBoardRow.MaintItem.MaintItemNum==MaintItemNumShown) {
					gridMain.SetSelected(i,true);
					gridMain.ScrollToIndex(i);
					return;
				}
			}
		}

		///<summary>Reads the board's data. When maintenance goes through the OpenPMS API and it cannot be used (not answering, not served), says why
		///and offers Retry; false when the user cancels, and the data stays as it was.</summary>
		private bool RefreshData() {
			while(true) {
				try {
					if(OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Maintenance)) {//READS-SETUP: one call
						(_dateToday,_maintWorkCalendar,_listMaintItems,_listMaintRecords,_listEquipments)=OpenPmsDentalBusiness.Api.ApiMaintenance.GetBoard();
						return true;
					}
					DateTime dateToday=MaintAlerts.GetToday();
					MaintWorkCalendar maintWorkCalendar=MaintWorkDays.GetCalendar(dateToday);
					List<MaintItem> listMaintItems=MaintItems.GetAll(includeHidden:true);
					List<MaintRecord> listMaintRecords=MaintRecords.GetForItems(listMaintItems.Select(x => x.MaintItemNum).ToList());
					_dateToday=dateToday;
					_maintWorkCalendar=maintWorkCalendar;
					_listMaintItems=listMaintItems;
					_listMaintRecords=listMaintRecords;
					_listEquipments=Equipments.GetList(DateTime.MinValue.AddDays(1),DateTime.MaxValue,EnumEquipmentDisplayMode.All,"");
					return true;
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					if(MessageBox.Show(this,ex.Message,Lan.g(this,"Maintenance"),MessageBoxButtons.RetryCancel,MessageBoxIcon.Warning)!=DialogResult.Retry) {
						return false;
					}
				}
			}
		}

		///<summary>All, Unassigned, then every user and user group that some item is assigned to. Keeps the selection when it still exists.</summary>
		private void FillComboAssignee() {
			string tagSelected=comboAssignee.SelectedIndex>=0 ? comboAssignee.GetSelected<string>() : FILTER_ALL;
			comboAssignee.Items.Clear();
			comboAssignee.Items.Add(Lan.g(this,"All"),FILTER_ALL);
			comboAssignee.Items.Add(Lan.g(this,"Unassigned"),FILTER_UNASSIGNED);
			foreach(long userNum in _listMaintItems.Where(x => x.UserNumAssigned!=0).Select(x => x.UserNumAssigned).Distinct()
				.OrderBy(x => Userods.GetName(x)))
			{
				comboAssignee.Items.Add(Userods.GetName(userNum),"U"+userNum);
			}
			foreach(long userGroupNum in _listMaintItems.Where(x => x.UserGroupNumAssigned!=0).Select(x => x.UserGroupNumAssigned).Distinct()) {
				UserGroup userGroup=UserGroups.GetGroup(userGroupNum);
				comboAssignee.Items.Add(Lan.g(this,"Group")+": "+(userGroup==null ? "?" : userGroup.Description),"G"+userGroupNum);
			}
			int index=comboAssignee.Items.GetAll<string>().IndexOf(tagSelected);
			comboAssignee.SelectedIndex=Math.Max(0,index);
		}

		private bool IsShown(MaintItem maintItem) {
			if(maintItem.IsHidden && !checkShowHidden.Checked) {
				return false;
			}
			if(checkMine.Checked && !MaintItems.IsAssignedTo(maintItem,Security.CurUser)) {
				return false;
			}
			string filter=comboAssignee.SelectedIndex>=0 ? comboAssignee.GetSelected<string>() : FILTER_ALL;
			if(filter==FILTER_UNASSIGNED) {
				return maintItem.UserNumAssigned==0 && maintItem.UserGroupNumAssigned==0;
			}
			if(filter.StartsWith("U")) {
				return maintItem.UserNumAssigned==PIn.Long(filter.Substring(1));
			}
			if(filter.StartsWith("G")) {
				return maintItem.UserGroupNumAssigned==PIn.Long(filter.Substring(1));
			}
			return true;
		}

		private void FillGrid() {
			long maintItemNumSelected=gridMain.SelectedTag<MaintBoardRow>()?.MaintItem.MaintItemNum??0;
			_listMaintBoardRows=MaintBoard.GetRows(_listMaintItems.FindAll(x => IsShown(x)),_listMaintRecords,_dateToday,_maintWorkCalendar);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Status"),80));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Due"),80));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Days"),80));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Item"),220));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Assigned To"),130));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Schedule"),200));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Last Done"),160));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Equipment"),100){ IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			int indexSelect=-1;
			for(int i=0;i<_listMaintBoardRows.Count;i++) {
				MaintBoardRow maintBoardRow=_listMaintBoardRows[i];
				GridRow row=new GridRow();
				row.Cells.Add(MaintSchedules.GetStatusText(maintBoardRow.Status));
				row.Cells.Add(maintBoardRow.DateDue.Year>1880 ? maintBoardRow.DateDue.ToShortDateString() : "");
				row.Cells.Add(maintBoardRow.MaintItem.IsHidden ? "" : MaintSchedules.GetDaysText(maintBoardRow.DateDue,_dateToday));
				row.Cells.Add(maintBoardRow.MaintItem.ItemName);
				row.Cells.Add(MaintItems.GetAssigneeText(maintBoardRow.MaintItem));
				string schedule=MaintSchedules.GetScheduleText(maintBoardRow.MaintItem);
				if(maintBoardRow.IsNoWorkDay) {
					schedule+=" ("+Lan.g(this,"no work day found")+")";
				}
				row.Cells.Add(schedule);
				string lastDone="";
				if(maintBoardRow.MaintRecordLast!=null) {
					lastDone=maintBoardRow.MaintRecordLast.DateDone.ToShortDateString()+" "+Userods.GetName(maintBoardRow.MaintRecordLast.UserNum);
				}
				row.Cells.Add(lastDone);
				row.Cells.Add(GetEquipmentText(maintBoardRow.MaintItem.EquipmentNum));
				if(maintBoardRow.Status==EnumMaintStatus.Overdue) {
					row.ColorBackG=Color.FromArgb(255,215,215);
				}
				else if(maintBoardRow.Status==EnumMaintStatus.DueSoon) {
					row.ColorBackG=Color.FromArgb(255,245,200);
				}
				else if(maintBoardRow.Status==EnumMaintStatus.Hidden) {
					row.ColorText=Color.Gray;
				}
				row.Tag=maintBoardRow;
				gridMain.ListGridRows.Add(row);
				if(maintBoardRow.MaintItem.MaintItemNum==maintItemNumSelected) {
					indexSelect=i;
				}
			}
			gridMain.EndUpdate();
			if(indexSelect>=0) {
				gridMain.SetSelected(indexSelect,true);
			}
			int countOverdue=_listMaintBoardRows.Count(x => x.Status==EnumMaintStatus.Overdue);
			int countDueSoon=_listMaintBoardRows.Count(x => x.Status==EnumMaintStatus.DueSoon);
			labelSummary.Text=countOverdue+" "+Lan.g(this,"overdue")+", "+countDueSoon+" "+Lan.g(this,"due soon")+" ("+Lan.g(this,"today is")+" "
				+_dateToday.ToShortDateString()+")";
		}

		private string GetEquipmentText(long equipmentNum) {
			if(equipmentNum==0) {
				return "";
			}
			Equipment equipment=_listEquipments.FirstOrDefault(x => x.EquipmentNum==equipmentNum);
			if(equipment==null) {
				return Lan.g(this,"(not in the Equipment list)");
			}
			return equipment.Description+(string.IsNullOrEmpty(equipment.SerialNumber) ? "" : " ("+equipment.SerialNumber+")");
		}

		private MaintBoardRow GetSelectedRow() {
			MaintBoardRow maintBoardRow=gridMain.SelectedTag<MaintBoardRow>();
			if(maintBoardRow==null) {
				MsgBox.Show(this,"Please select an item first.");
			}
			return maintBoardRow;
		}

		private void RefreshAll() {
			if(!RefreshData()) {
				return;
			}
			FillComboAssignee();
			FillGrid();
		}

		private void comboAssignee_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void checkMine_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void checkShowHidden_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			RefreshAll();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			RecordSelected();
		}

		private void butRecord_Click(object sender,EventArgs e) {
			RecordSelected();
		}

		private void RecordSelected() {
			MaintBoardRow maintBoardRow=GetSelectedRow();
			if(maintBoardRow==null) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.MaintenanceRecord)) {
				return;
			}
			if(maintBoardRow.MaintItem.IsHidden) {
				MsgBox.Show(this,"This item is hidden. Show it again in Edit Item before recording a completion.");
				return;
			}
			using FormMaintRecordEdit formMaintRecordEdit=new FormMaintRecordEdit(maintBoardRow.MaintItem,maintBoardRow.DateDue,_dateToday);
			if(formMaintRecordEdit.ShowDialog()!=DialogResult.OK) {
				return;
			}
			RefreshAll();
		}

		///<summary>The Work days setting (MAINT-2): the weekdays that are work days past the last scheduled day.</summary>
		private void butWorkDays_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.MaintenanceSetup)) {
				return;
			}
			using FormMaintWorkDays formMaintWorkDays=new FormMaintWorkDays();
			if(formMaintWorkDays.ShowDialog()!=DialogResult.OK) {
				return;
			}
			RefreshAll();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.MaintenanceSetup)) {
				return;
			}
			//The first due date (the anchor) defaults to today, the server's date.
			MaintItem maintItem=MaintItems.CreateNew(MaintAlerts.GetToday());
			using FormMaintItemEdit formMaintItemEdit=new FormMaintItemEdit(maintItem,isNew:true);
			GiveFromBoard(formMaintItemEdit);
			if(formMaintItemEdit.ShowDialog()!=DialogResult.OK) {
				return;
			}
			RefreshAll();
		}

		///<summary>READS-SETUP: the day and the work days are in the board's answer.</summary>
		private void GiveFromBoard(FormMaintItemEdit formMaintItemEdit) {
			if(OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Maintenance)) {
				formMaintItemEdit.DateTodayOfBoard=_dateToday;
				formMaintItemEdit.MaintWorkCalendarOfBoard=_maintWorkCalendar;
			}
		}

		private void butEdit_Click(object sender,EventArgs e) {
			MaintBoardRow maintBoardRow=GetSelectedRow();
			if(maintBoardRow==null) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.MaintenanceSetup)) {
				return;
			}
			bool isReadThroughApi=OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Maintenance);//the window reads the item with the rest, in one call
			MaintItem maintItem;
			try {
				maintItem=isReadThroughApi ? maintBoardRow.MaintItem : MaintItems.GetOne(maintBoardRow.MaintItem.MaintItemNum);//API mode: keeps the item's ETag for its save.
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			if(maintItem==null) {
				MsgBox.Show(this,"This item was deleted by another user.");
				RefreshAll();
				return;
			}
			using FormMaintItemEdit formMaintItemEdit=new FormMaintItemEdit(maintItem,isNew:false);
			GiveFromBoard(formMaintItemEdit);
			if(formMaintItemEdit.ShowDialog()!=DialogResult.OK && !formMaintItemEdit.IsDeletedElsewhere) {
				return;
			}
			RefreshAll();
		}

		private void butHistory_Click(object sender,EventArgs e) {
			MaintBoardRow maintBoardRow=GetSelectedRow();
			if(maintBoardRow==null) {
				return;
			}
			using FormMaintHistory formMaintHistory=new FormMaintHistory(maintBoardRow.MaintItem.MaintItemNum);
			formMaintHistory.ShowDialog();
		}

		private void butHistoryAll_Click(object sender,EventArgs e) {
			using FormMaintHistory formMaintHistory=new FormMaintHistory(0);
			formMaintHistory.ShowDialog();
		}

		private void butExport_Click(object sender,EventArgs e) {
			gridMain.Export(gridMain.Title);
		}

		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.MaintenanceBoard),CodeBase.PrintoutOrientation.Landscape);
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangle=e.MarginBounds;
			Graphics g=e.Graphics;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangle.Top;
			int center=rectangle.X+rectangle.Width/2;
			if(!_isHeadingPrinted) {
				string text=Lan.g(this,"Maintenance Board");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				text=labelSummary.Text;
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=20;
				_isHeadingPrinted=true;
				_heightHeading=yPos;
			}
			yPos=gridMain.PrintPage(g,_pagesPrinted,rectangle,_heightHeading);
			_pagesPrinted++;
			e.HasMorePages=(yPos==-1);
			g.Dispose();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}
