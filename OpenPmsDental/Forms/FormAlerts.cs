using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;


namespace OpenPmsDental {
	///<summary>The Alerts window. ALERTS-ONE (docs/specs/consistency-fixes.md, section 4; owner, 2026-12-11, "one alert list, in the Alerts menu"; this
	///Open Dental window changed with the owner's approval, ui-organization.md U11): the program's alerts and the OpenPMS API's workflow alerts in one
	///list, with a From column; a workflow row's Read says Ack once acknowledged; the buttons follow the selected row's kind (AlertList.GetActions):
	///Open to the window the alert points to, Acknowledge and Resolve with an optional note (Workflow Setup), Delete never for a workflow alert. The
	///workflow alerts are read on a background thread when the window opens and again after an acknowledge or resolve; the line under the detail says
	///when they cannot be read. The rules are in AlertList, without a window. CH-AUTO-2 (docs/specs/clearinghouse-automation-program.md, part C; owner,
	///2026-12-16, "Grow Alerts (Recommended)"): the one work list: Open goes where the alert's Action says (the main window opens it), the For column
	///says whom an entry waits for, and Mine (with an OpenPMS API address) lists only what waits for the signed-in user or the user's provider.
	///ALERT-OPEN (docs/specs/alert-open-targets.md; owner, 2026-12-19, "By what to do"): tabs over the list (All, Claims, Patients and
	///appointments, Setup, Jobs and system), each with its count of open alerts, All selected on open; an alert is on the tab of the window its
	///Open opens (AlertList.GetTab). Mine filters every tab; the buttons, the line under Open and the details act on the selected tab's rows.
	///The one grid moves onto the selected tab's page.</summary>
	public partial class FormAlerts:FormODBase {
		#region Fields Public
		public AlertItem AlertItemCur;
		public ActionType ActionTypeCur;
		public List<AlertItem> ListAlertItems;
		public List<AlertRead> ListAlertReads;
		///<summary>ALERTS-ONE: what the window needs for the API's workflow alerts; null when this computer has no API address or the API does not serve
		///them (the program's alerts only, as before).</summary>
		public AlertListWorkflow AlertListWorkflow;
		///<summary>ALERTS-ONE: the workflow alert whose Open closed the window (ActionTypeCur OpenForm); null for a program alert.</summary>
		public WorkflowAlert WorkflowAlertCur;
		///<summary>UPDATE-CHECK: this computer's notice that a new version is available, shown as the first row; "" for none.</summary>
		public string UpdateNotice="";
		///<summary>UPDATE-CHECK: true when Open on the notice closed the window (ActionTypeCur OpenForm): the caller opens Help > Update.</summary>
		public bool IsUpdateNoticeOpened;
		///<summary>NAMES: the record whose name was double-clicked in the details (ActionTypeCur OpenForm): the caller opens it.</summary>
		public RecordName RecordNameOpened;
		#endregion Fields Public

		#region Fields Private
		///<summary>Used to maintain selected griditem after button events.</summary>
		private int _gridNum;
		///<summary>The rows shown, in the grid's order: ALERT-OPEN, the selected tab's.</summary>
		private List<AlertListRow> _listRows=new List<AlertListRow>();
		///<summary>ALERT-OPEN: every row (with Mine ticked, Mine's), All's; the tabs count them.</summary>
		private List<AlertListRow> _listRowsAll=new List<AlertListRow>();
		///<summary>ALERT-OPEN: Load has run (the lists are set): a tab's change and a new scale fill the grid from then on.</summary>
		private bool _isLoaded;
		///<summary>The workflow alerts as last read; null before the first read or when it failed.</summary>
		private List<WorkflowAlert> _listWorkflowAlerts;
		///<summary>READS-L5: the event stream's line, when it is the one that is shown; else "".</summary>
		private string _lineStream="";
		private bool _isReadingWorkflow;
		///<summary>CH-AUTO-2: Mine asked for a read while one was running: read again when it is back.</summary>
		private bool _isReadAgain;
		///<summary>CH-AUTO-2: the alerts for the user's provider (listWorkflowAlerts' ProvNum), read while Mine is ticked; null before or when that
		///read failed (Mine then keeps the user's own from the list read for everyone).</summary>
		private List<WorkflowAlert> _listWorkflowAlertsProvider;
		///<summary>CH-AUTO-2: Mine, made in Load when the window lists the API's alerts (under Resolve).</summary>
		private OpenPmsDental.UI.CheckBox _checkMine;
		///<summary>NAMES: the names of the records the workflow alerts name, read with them; empty until then (the texts keep their numbers).</summary>
		private RecordNameBook _recordNameBook=RecordNameBook.Empty;
		///<summary>NAMES: the names read so far; none before they are read (a window built without its initializers, as the galleries build it).</summary>
		private RecordNameBook RecordNameBookShown => _recordNameBook??RecordNameBook.Empty;
		///<summary>NAMES: the details shown, with where each name is in the box (the box's own character positions).</summary>
		private List<RecordNameSpan> _listSpansDetail=new List<RecordNameSpan>();
		#endregion Fields Private

		#region Constructor
		public FormAlerts() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			//ALERT-OPEN: at a new scale (the window moved to a screen of another dpi) the rows are measured again, at that scale.
			LayoutManager.ZoomChanged+=LayoutManager_ZoomChanged;
		}
		#endregion Constructor

		#region Events - Raise
		protected void OnClick() {
			ClickAlert?.Invoke(this,new EventArgs());
		}

		public event EventHandler ClickAlert=null;
		#endregion Events - Raise

		#region Methods - Event Handlers
		private void butOpenForm_Click(object sender,EventArgs e) {
			AlertListRow alertListRow=GetSelectedRow();
			WorkflowAlertCur=alertListRow?.Kind==AlertListKind.Workflow ? alertListRow.WorkflowAlert : null;
			IsUpdateNoticeOpened=alertListRow?.Kind==AlertListKind.Computer;
			ActionTypeCur=ActionType.OpenForm;
			Close();
			//Don't fire event. We want this form to close first.
		}

		private async void FormAlerts_Load(object sender,EventArgs e) {
			try {
				_isLoaded=true;
				labelOpenForm.Text="";
				label1.Text=Lan.g(this,AlertList.NoteAcknowledge);
				tabAlerts.SelectedIndex=(int)AlertListTab.All;//ALERT-OPEN: All when the window opens
				MakeCheckMine();
				SetWorkflowLine(AlertListWorkflow?.LineFirst??"");
				FillGrid();
				await ReadProgramNamesAsync();
				await ReadWorkflowAlertsAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Alerts: the workflow alerts could not be shown: "+ex.GetType().Name);
				SetWorkflowLine(AlertList.LineCouldNotRead+ex.Message);
			}
		}

		private void gridAlerts_CellClick(object sender,ODGridClickEventArgs e) {
			_gridNum=e.Row;
			UpdateButtons();
		}

		///<summary>ALERT-OPEN: another tab: the one grid moves onto its page and lists the tab's rows; the buttons, the line under Open and the details
		///follow the tab's selection.</summary>
		private void tabAlerts_SelectedIndexChanged(object sender,EventArgs e) {
			MoveGridToSelectedTab();
			if(!_isLoaded || IsDisposed) {
				return;
			}
			FillGrid();
		}

		///<summary>ALERT-OPEN: the rows measured again at the window's new scale (the mocks found a 150% window kept the rows of 100%).</summary>
		private void LayoutManager_ZoomChanged(object sender,EventArgs e) {
			if(!_isLoaded || IsDisposed) {
				return;
			}
			FillGrid();
		}

		///<summary>NAMES: a double-click on a record's name in the details opens it (the claim in Edit Claim, the patient in Account, ...): the window
		///closes and the main window opens it, as Open does.</summary>
		private void textDetail_MouseDoubleClick(object sender,MouseEventArgs e) {
			int index=textDetail.GetCharIndexFromPosition(e.Location);
			RecordName recordName=_listSpansDetail.FirstOrDefault(x => index>=x.Start && index<x.Start+x.Length)?.RecordName;
			if(recordName==null || !RecordNameOpen.CanOpen(recordName)) {
				return;
			}
			RecordNameOpened=recordName;
			ActionTypeCur=ActionType.OpenForm;
			Close();
		}

		private async void butMarkAsRead_Click(object sender,EventArgs e) {
			AlertListRow alertListRow=GetSelectedRow();
			if(alertListRow?.Kind==AlertListKind.Workflow) {
				try {
					await ActOnWorkflowAsync(new List<WorkflowAlert> { alertListRow.WorkflowAlert },isResolve:false);//acknowledged, for everyone
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("Alerts: Mark Read on a workflow alert failed: "+ex.GetType().Name);
				}
				return;
			}
			ActionTypeCur=ActionType.MarkAsRead;
			OnClick();
			gridMain.SetSelected(_gridNum,true);
			UpdateButtons();
		}

		private void butViewDetails_Click(object sender,EventArgs e) {
			AlertListRow alertListRow=GetSelectedRow();
			if(alertListRow?.Kind==AlertListKind.Workflow) {
				MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(GetDetail(alertListRow).Text);
				msgBoxCopyPaste.Show();
				return;
			}
			ActionTypeCur=ActionType.ShowItemValue;
			OnClick();
			gridMain.SetSelected(_gridNum,true);
			UpdateButtons();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"This will delete the alert for all users. Are you sure you want to delete it?")) {
				return;
			}
			ActionTypeCur=ActionType.Delete;
			OnClick();
			UpdateButtons();
		}

		///<summary>Deletes all selected program alerts that can be deleted; any that cannot be deleted are marked as read. ALERTS-ONE: the selected open
		///workflow alerts are acknowledged, for everyone, with one optional note (Workflow Setup).</summary>
		private async void butAcknowledge_Click(object sender,EventArgs e) {
			List<AlertListRow> listRowsSelected=gridMain.SelectedIndices.Where(x => x<_listRows.Count).Select(x => _listRows[x]).ToList();
			List<AlertItem> listAlertItemsSelected=listRowsSelected.Where(x => x.Kind==AlertListKind.Program && x.AlertItem!=null).Select(x => x.AlertItem).ToList();
			List<WorkflowAlert> listWorkflowAlerts=AlertList.GetToAcknowledge(listRowsSelected);
			int countAlertsToDelete=listAlertItemsSelected.Where(x => x.Actions.HasFlag(ActionType.Delete)).Count();
			if(countAlertsToDelete>0) {
				string message=Lans.g(this,"This will delete the alert for all users. Are you sure you want to delete it?");
				if(countAlertsToDelete>1) {
					message=Lans.g(this,"This will delete")+$" {countAlertsToDelete} "+Lans.g(this,"alerts for all users. Are you sure you want to delete them?");
				}
				if(!MsgBox.Show(MsgBoxButtons.OKCancel,message)) {
					return;
				}
			}
			for(int i=0; i<listAlertItemsSelected.Count(); i++) {
				AlertItemCur=listAlertItemsSelected[i];
				if(AlertItemCur.Actions.HasFlag(ActionType.Delete)) {
					ActionTypeCur=ActionType.Delete;
				}
				else {
					ActionTypeCur=ActionType.MarkAsRead;
				}
				OnClick();
			}
			if(listWorkflowAlerts.Count>0) {
				try {
					await ActOnWorkflowAsync(listWorkflowAlerts,isResolve:false);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("Alerts: Acknowledge on workflow alerts failed: "+ex.GetType().Name);
				}
			}
		}

		///<summary>ALERTS-ONE: resolves the selected workflow alert with an optional note (Workflow Setup); it closes for everyone.</summary>
		private async void butResolve_Click(object sender,EventArgs e) {
			AlertListRow alertListRow=GetSelectedRow();
			if(alertListRow?.Kind!=AlertListKind.Workflow) {
				return;
			}
			try {
				await ActOnWorkflowAsync(new List<WorkflowAlert> { alertListRow.WorkflowAlert },isResolve:true);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Alerts: Resolve failed: "+ex.GetType().Name);
			}
		}
		#endregion Methods - Event Handlers

		#region Methods - Public
		public void FillGrid() {
			long alertItemNumSelected=GetSelectedRow()?.AlertItem?.AlertItemNum??0;
			long alertNumSelected=GetSelectedRow()?.WorkflowAlert?.AlertNum??0;
			if(IsMineShown()) {
				//CH-AUTO-2: Mine, the workflow alerts that wait for this user or the user's provider, nothing else
				_listRowsAll=AlertList.GetRows(new List<AlertItem>(),new List<AlertRead>(),
					AlertList.GetMineAlerts(_listWorkflowAlerts,_listWorkflowAlertsProvider,AlertListWorkflow.Caller),x => x.Description,AlertListWorkflow.Caller,
					RecordNameBookShown);
			}
			else {
				_listRowsAll=AlertList.GetRows(ListAlertItems??new List<AlertItem>(),ListAlertReads??new List<AlertRead>(),_listWorkflowAlerts,
					x => AlertMenuItemHelper(x)+x.Description,AlertListWorkflow?.Caller,RecordNameBookShown);
				if(!string.IsNullOrEmpty(UpdateNotice)) {
					_listRowsAll.Insert(0,AlertList.GetComputerRow(UpdateNotice));//UPDATE-CHECK: this computer's own notice, first
				}
			}
			//ALERT-OPEN: each tab with its count of open alerts (Mine filters them all); the grid lists the selected tab's rows.
			int[] arrayCounts=AlertList.GetTabCounts(_listRowsAll);
			for(int i=0;i<tabAlerts.TabPages.Count && i<AlertList.ListTabNames.Count;i++) {
				tabAlerts.TabPages[i].Text=AlertList.GetTabText(Lan.g(this,AlertList.ListTabNames[i]),arrayCounts[i]);
			}
			tabAlerts.LayoutTabs();
			tabAlerts.Invalidate();
			AlertListTab alertListTab=GetSelectedTab();
			_listRows=_listRowsAll.Where(x => AlertList.IsOnTab(x,alertListTab)).ToList();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableAlerts","Alert #"),46,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableAlerts","Read"),45,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableAlerts","From"),70,HorizontalAlignment.Left);//ALERTS-ONE: Program or Workflow
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableAlerts","For"),90,HorizontalAlignment.Left);//CH-AUTO-2: the provider or user an entry waits for
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableAlerts","Description"),0,HorizontalAlignment.Left);
			col.IsWidthDynamic=true;
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listRows.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listRows[i].Number);
				row.Cells.Add(_listRows[i].Read);
				row.Cells.Add(Lan.g(this,_listRows[i].From));
				row.Cells.Add(_listRows[i].For);
				row.Cells.Add(_listRows[i].Description);
				if(_listRows[i].IsDanger) {
					row.ColorText=UiTheme.GetColor(EnumUiColor.Danger);
				}
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			//A workflow read again keeps the row selected (the program's own refills select by _gridNum, as before).
			int index=_listRows.FindIndex(x => (alertItemNumSelected!=0 && x.AlertItem?.AlertItemNum==alertItemNumSelected)
				|| (alertNumSelected!=0 && x.WorkflowAlert?.AlertNum==alertNumSelected));
			if(index>=0) {
				gridMain.SetSelected(index,true);
				_gridNum=index;
			}
			UpdateButtons();
		}
		#endregion Methods - Public

		#region Methods - Helpers
		///<summary>CH-AUTO-2: Mine, under Resolve, when the window lists the API's alerts (an OpenPMS API address); ticked, the list shows only the
		///workflow alerts that wait for this user or the user's provider (the For column), the provider's read through the API's ProvNum filter.</summary>
		private void MakeCheckMine() {
			if(AlertListWorkflow==null || _checkMine!=null) {
				return;
			}
			_checkMine=new OpenPmsDental.UI.CheckBox();
			_checkMine.Name="checkMine";
			_checkMine.Text=Lan.g(this,"Mine");
			_checkMine.Anchor=AnchorStyles.Top|AnchorStyles.Right;
			_checkMine.Bounds=new System.Drawing.Rectangle(butResolve.Left,butResolve.Bottom+12,butResolve.Width,20);
			_checkMine.Click+=checkMine_Click;
			LayoutManager.Add(_checkMine,this);
		}

		private bool IsMineShown() {
			return _checkMine!=null && _checkMine.Checked && AlertListWorkflow!=null;
		}

		///<summary>ALERT-OPEN: the selected tab (All before one is selected).</summary>
		private AlertListTab GetSelectedTab() {
			int index=tabAlerts.SelectedIndex;
			return index<0 || index>=AlertList.ListTabNames.Count ? AlertListTab.All : (AlertListTab)index;
		}

		///<summary>ALERT-OPEN: the one grid onto the selected tab's page (the pages are the same size, so it keeps its bounds), laid out there.</summary>
		private void MoveGridToSelectedTab() {
			OpenPmsDental.UI.TabPage tabPage=tabAlerts.SelectedTab;
			if(tabPage==null || gridMain==null || gridMain.Parent==null || gridMain.Parent==tabPage) {
				return;//during InitializeComponent the designer places it
			}
			gridMain.Parent.Controls.Remove(gridMain);
			tabPage.Controls.Add(gridMain);
			LayoutManager.LayoutControlBoundsAndFonts(tabPage);
		}

		private async void checkMine_Click(object sender,EventArgs e) {
			try {
				FillGrid();
				if(IsMineShown() && (AlertListWorkflow.Caller?.ProvNum??0)>0 && _listWorkflowAlertsProvider==null) {
					await ReadWorkflowAlertsAsync();//the provider's own read, with the rest read again
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Alerts: Mine could not be shown: "+ex.GetType().Name);
			}
		}

		private AlertListRow GetSelectedRow() {
			if(gridMain.SelectedIndices.Length!=1 || gridMain.SelectedIndices[0]>=_listRows.Count) {
				return null;
			}
			return _listRows[gridMain.SelectedIndices[0]];
		}

		///<summary>The buttons, the Open line and the detail for the selection (AlertList.GetActions). More than one row: only Acknowledge.</summary>
		private void UpdateButtons() {
			butDelete.Enabled=false;
			butMarkAsRead.Enabled=false;
			butOpenForm.Enabled=false;
			butViewDetails.Enabled=false;
			butResolve.Enabled=false;
			butAcknowledge.Enabled=true;
			labelOpenForm.Text="";
			SetDetail(new RecordNamedText("",new List<RecordNameSpan>()));
			List<AlertListRow> listRowsSelected=gridMain.SelectedIndices.Where(x => x<_listRows.Count).Select(x => _listRows[x]).ToList();
			label1.Text=Lan.g(this,AlertList.GetAcknowledgeNote(listRowsSelected));
			if(listRowsSelected.Count!=1) {
				return;//multiple alerts selected, leave all the action buttons disabled except Acknowledge.
			}
			AlertListRow alertListRow=listRowsSelected[0];
			if(alertListRow.Kind==AlertListKind.Program) {
				AlertItemCur=alertListRow.AlertItem;
			}
			AlertListActions alertListActions=AlertList.GetActions(alertListRow,AlertListWorkflow?.Access);
			butDelete.Enabled=alertListActions.HasFlag(AlertListActions.Delete);
			butMarkAsRead.Enabled=alertListActions.HasFlag(AlertListActions.MarkRead);
			butViewDetails.Enabled=alertListActions.HasFlag(AlertListActions.ViewDetails);
			butOpenForm.Enabled=alertListActions.HasFlag(AlertListActions.Open);
			butAcknowledge.Enabled=alertListActions.HasFlag(AlertListActions.Acknowledge);
			butResolve.Enabled=alertListActions.HasFlag(AlertListActions.Resolve);
			if(butOpenForm.Enabled) {
				string window=alertListRow.Kind==AlertListKind.Program ? alertListRow.AlertItem.FormToOpen.GetDescription()
					: alertListRow.Kind==AlertListKind.Computer ? "Update"//UPDATE-CHECK: Help > Update
					: AlertList.GetOpenTarget(alertListRow.WorkflowAlert).WindowName;
				//ALERTS-ONE: the window's name on its own line(s); ALERT-OPEN: a line after each comma, never inside a name
				labelOpenForm.Text=Lan.g(this,"Window to open")+":\r\n"+AlertList.GetWindowLines(Lan.g(this,window));
			}
			SetDetail(GetDetail(alertListRow));
		}

		private RecordNamedText GetDetail(AlertListRow alertListRow) {
			if(AlertListWorkflow==null) {
				return AlertList.GetNamedDetail(alertListRow,WorkflowTime.Utc,x => "",null,RecordNameBookShown);//the program's alerts' names too
			}
			return AlertList.GetNamedDetail(alertListRow,AlertListWorkflow.Time,AlertListWorkflow.FuncUserName,AlertListWorkflow.Caller,RecordNameBookShown);
		}

		///<summary>NAMES: the details, each name of a record that opens underlined in the accent colour (a double-click opens it). The box keeps its
		///lines with "\n" only, so the names' places are counted that way.</summary>
		private void SetDetail(RecordNamedText recordNamedText) {
			textDetail.Text=recordNamedText.Text.Replace("\r\n","\n");
			_listSpansDetail=RecordNameOpen.ToSingleNewLines(recordNamedText);
			foreach(RecordNameSpan recordNameSpan in _listSpansDetail.Where(x => RecordNameOpen.CanOpen(x.RecordName))) {
				textDetail.Select(recordNameSpan.Start,recordNameSpan.Length);
				using System.Drawing.Font fontUnderline=new System.Drawing.Font(textDetail.Font,textDetail.Font.Style|System.Drawing.FontStyle.Underline);
				textDetail.SelectionFont=fontUnderline;
				textDetail.SelectionColor=UiTheme.GetColor(EnumUiColor.Accent);
			}
			textDetail.Select(0,0);
		}

		///<summary>NAMES: the records the program's own alerts name by number ("PatNum: 2"), read off the UI thread and shown by their names.</summary>
		private async System.Threading.Tasks.Task ReadProgramNamesAsync() {
			List<(RecordKind kind,long num)> listRecords=AlertList.GetProgramRecords(ListAlertItems??new List<AlertItem>());
			if(listRecords.Count==0) {
				return;
			}
			RecordNameBook recordNameBook=await System.Threading.Tasks.Task.Run(() => RecordNameReader.ReadAsSeen(listRecords));
			if(IsDisposed || recordNameBook.Count==0) {
				return;
			}
			_recordNameBook=RecordNameBook.Merge(RecordNameBookShown,recordNameBook);
			FillGrid();
		}

		///<summary>The line about the API's alerts under the detail ("" hides nothing: the line is empty); a failure in the danger colour.</summary>
		private void SetWorkflowLine(string text) {
			labelWorkflow.Text=text;
			_lineStream=text!="" && text==AlertListWorkflow?.FuncLineStream() ? text : "";
			bool isProblem=text!="" && text!=AlertList.LineReading && text!=AlertList.LineMore;
			labelWorkflow.ForeColor=UiTheme.GetColor(isProblem ? EnumUiColor.Danger : EnumUiColor.TextSecondary);
		}

		///<summary>READS-L5: the event stream was lost or is open again while this window is open: the line that says so comes and goes. Any other line stays.</summary>
		public void RefreshLineStream() {
			if(!_isLoaded || AlertListWorkflow==null || _isReadingWorkflow || labelWorkflow.Text!=_lineStream) {
				return;//a read that goes on ends with the line of that moment
			}
			SetWorkflowLine(AlertListWorkflow.FuncLineStream());
		}

		///<summary>Reads the workflow alerts on a background thread and shows them with the program's; the line says why when they cannot be read.</summary>
		private async System.Threading.Tasks.Task ReadWorkflowAlertsAsync() {
			if(AlertListWorkflow==null) {
				return;
			}
			if(_isReadingWorkflow) {
				_isReadAgain=true;//CH-AUTO-2: Mine was ticked during a read
				return;
			}
			_isReadingWorkflow=true;
			_isReadAgain=false;
			string lineBefore=labelWorkflow.Text;
			SetWorkflowLine(AlertList.LineReading);
			try {
				Func<AlertWorkflowRead> funcRead=AlertListWorkflow.FuncRead;
				//CH-AUTO-2: with Mine ticked, the alerts for the user's provider too (listWorkflowAlerts' ProvNum), after the rest
				long provNum=IsMineShown() ? AlertListWorkflow.Caller?.ProvNum??0 : 0;
				Func<long,AlertWorkflowRead> funcReadProvider=AlertListWorkflow.FuncReadProvider;
				AlertWorkflowRead alertWorkflowReadProvider=null;
				Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> funcReadNames=AlertListWorkflow.FuncReadNames;
				RecordNameBook recordNameBook=RecordNameBook.Empty;
				AlertWorkflowRead alertWorkflowRead=await System.Threading.Tasks.Task.Run(() => {
					AlertWorkflowRead alertWorkflowReadAll=funcRead();
					if(provNum>0 && !alertWorkflowReadAll.IsEnded) {
						alertWorkflowReadProvider=funcReadProvider(provNum);
					}
					//NAMES: the records the alerts name, read with them, off the UI thread
					recordNameBook=AlertList.ReadNames(alertWorkflowReadAll.ListAlerts.Concat(alertWorkflowReadProvider?.ListAlerts??new List<WorkflowAlert>()),
						funcReadNames);
					return alertWorkflowReadAll;
				});
				if(IsDisposed) {
					return;
				}
				string lineProvider="";
				if(provNum==0) {
					_listWorkflowAlertsProvider=null;//read again when Mine is ticked next, not kept from an older read
				}
				if(alertWorkflowReadProvider!=null) {
					bool isProviderRead=alertWorkflowReadProvider.Problem=="" || alertWorkflowReadProvider.Problem==AlertList.LineMore;
					_listWorkflowAlertsProvider=isProviderRead ? alertWorkflowReadProvider.ListAlerts : null;
					if(!isProviderRead) {
						ApiLog.Write("Alerts: Mine's read of the provider's workflow alerts failed.");
						lineProvider=AlertList.LineMineCouldNotRead+alertWorkflowReadProvider.Problem;
					}
				}
				if(alertWorkflowRead.Access!=null) {
					AlertListWorkflow.Access=alertWorkflowRead.Access;
				}
				if(alertWorkflowRead.Time!=null) {
					AlertListWorkflow.Time=alertWorkflowRead.Time;
				}
				if(alertWorkflowRead.Problem=="" || alertWorkflowRead.Problem==AlertList.LineMore) {
					_listWorkflowAlerts=alertWorkflowRead.ListAlerts;
				}
				if(recordNameBook.Count>0) {
					_recordNameBook=RecordNameBook.Merge(RecordNameBookShown,recordNameBook);
				}
				SetWorkflowLine(alertWorkflowRead.Problem!="" ? alertWorkflowRead.Problem : lineProvider!="" ? lineProvider : AlertListWorkflow.FuncLineStream());
				FillGrid();
			}
			catch(Exception ex) when(ex is ApiException || ex is InvalidOperationException) {
				ApiLog.Write("Alerts: the workflow alerts could not be read: "+ex.GetType().Name);
				SetWorkflowLine(lineBefore!="" && lineBefore!=AlertList.LineReading ? lineBefore : AlertList.LineCouldNotRead+ex.Message);
			}
			finally {
				_isReadingWorkflow=false;
			}
			if(_isReadAgain && !IsDisposed) {
				await ReadWorkflowAlertsAsync();
			}
		}

		///<summary>Acknowledges or resolves workflow alerts: the user needs Workflow Setup, or to acknowledge, to be the alerts' recipient (OS-ALERTS;
		///said here, and checked again by the API), the main window asks for the note and saves; then the list is read again. Never throws: a failure is logged and said.</summary>
		private async System.Threading.Tasks.Task ActOnWorkflowAsync(List<WorkflowAlert> listWorkflowAlerts,bool isResolve) {
			try {
				if(AlertListWorkflow==null || listWorkflowAlerts.Count==0) {
					return;
				}
				string refusal=AlertList.GetRefusal(AlertListWorkflow.Access,isResolve,listWorkflowAlerts,AlertListWorkflow.Caller);
				if(refusal!="") {
					MsgBox.Show(this,refusal);
					return;
				}
				if(!AlertListWorkflow.FuncAct(listWorkflowAlerts,isResolve)) {
					return;
				}
				await ReadWorkflowAlertsAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Alerts: a workflow alert could not be "+(isResolve ? "resolved" : "acknowledged")+": "+ex.GetType().Name);
				MsgBox.Show(this,ex.Message);
			}
		}

		///<summary>Helper function to translate the title for the given alertItem.</summary>
		private string AlertMenuItemHelper(AlertItem alertItem) {
			string value="";
			switch(alertItem.Type) {
				case AlertType.Generic:
				case AlertType.ClinicsChangedInternal:
					break;
				case AlertType.OnlinePaymentsPending:
					value+=Lan.g(this,"Pending Online Payments")+": ";
					break;
				case AlertType.VoiceMailMonitor:
					value+=Lan.g(this,"Voice Mail Monitor")+": ";
					break;
				case AlertType.RadiologyProcedures:
					value+=Lan.g(this,"Radiology Orders")+": ";
					break;
				case AlertType.CallbackRequested:
					value+=Lan.g(this,"Patient would like a callback regarding this appointment")+": ";
					break;
				case AlertType.WebSchedNewPat:
					value+=Lan.g(this,"eServices")+": ";
					break;
				case AlertType.WebSchedNewPatApptCreated:
					value+=Lan.g(this,"New Web Sched New Patient Appointment")+": ";
					break;
				case AlertType.MaxConnectionsMonitor:
					value+=Lan.g(this,"MySQL Max Connections")+": ";
					break;
				case AlertType.WebSchedASAPApptCreated:
					value+=Lan.g(this,"New Web Sched ASAP Appointment")+": ";
					break;
				case AlertType.AsteriskServerMonitor:
					value+=Lan.g(this,"Phone Tracking Server")+": ";
					break;
				case AlertType.WebSchedRecallApptCreated:
					value+=Lan.g(this,"New Web Sched Recall Appointment")+": ";
					break;
				case AlertType.WebMailReceived:
					value+=Lan.g(this,"Unread Web Mails")+": ";
					break;
				case AlertType.WebFormsReady:
					value+=Lan.g(this,"Web Forms Ready to Retrieve")+": ";
					break;
				case AlertType.SignatureCleared:
					value+=Lan.g(this,"Signature Cleared")+": ";
					break;
				case AlertType.EconnectorEmailTooManySendFails:
				case AlertType.NumberBarredFromTexting:
				case AlertType.MultipleEConnectors:
				case AlertType.EConnectorDown:
				case AlertType.EConnectorError:
				case AlertType.DoseSpotProviderRegistered:
				case AlertType.DoseSpotClinicRegistered:
				case AlertType.ClinicsChanged:
				case AlertType.CloudAlertWithinLimit:
				case AlertType.WebSchedRecallsNotSending:
				case AlertType.EConnectorRedistributableMissing:
				default:
					value+=Lan.g(this,alertItem.Type.GetDescription())+": ";
					break;
			}
			return value;
		}
		#endregion Methods - Helpers

	}
}
