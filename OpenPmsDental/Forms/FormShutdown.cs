using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormShutdown:FormODBase {
		///<summary>Set to true if part of the update process. Makes it behave more discretely to avoid worrying people.</summary>
		public bool IsUpdate;
		private List<ShutdownSession> _listShutdownSessions=new List<ShutdownSession>();
		private List<Computer> _listComputers;
		private List<Userod> _listUserods;
		///<summary>READS-L5: the sessions come from the OpenPMS API, and it tells the programs to close.</summary>
		private readonly bool _isApi=OpenPmsDentalBusiness.Api.ApiRouting.IsReadOn();

		///<summary>One program that runs somewhere: a row of activeinstance, or a session of the OpenPMS API.</summary>
		private class ShutdownSession {
			public string ComputerName;
			public string UserName;
			public DateTime DateTimeLastActive;
			///<summary>Null: the API does not know it.</summary>
			public string ConnectionType;
			public bool IsThisProgram;
			public ActiveInstance ActiveInstance_;
			public long SessionNum;
		}

		public FormShutdown() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormShutdown_Load(object sender,EventArgs e) {
			_listComputers=Computers.GetDeepCopy();
			_listUserods=Userods.GetDeepCopy();
			if(_isApi) {
				if(!SetupSaveL.TrySave(() => _listShutdownSessions=GetSessionsOfApi())) {
					butCloseSessions.Enabled=false;
				}
			}
			else {
				_listShutdownSessions=GetSessionsOfDatabase();
			}
			if(IsUpdate) {
				butShutdown.Text=Lan.g(this,"Continue");
				butCloseSessions.Enabled=false;
			}
			FillGrid();
		}

		private List<ShutdownSession> GetSessionsOfDatabase() {
			return ActiveInstances.GetAllResponsiveActiveInstances().OrderByDescending(x => x.DateTimeLastActive).Select(x => new ShutdownSession {
				ComputerName=_listComputers.FirstOrDefault(y => y.ComputerNum==x.ComputerNum)?.CompName??"UNKNOWN",
				UserName=_listUserods.FirstOrDefault(y => y.UserNum==x.UserNum)?.UserName??"",
				DateTimeLastActive=x.DateTimeLastActive,
				ConnectionType=x.ConnectionType.ToString(),
				IsThisProgram=x.ProcessId==Environment.ProcessId && _listComputers.Exists(y => y.ComputerNum==x.ComputerNum && y.CompName==ODEnvironment.MachineName),
				ActiveInstance_=x,
			}).ToList();
		}

		private List<ShutdownSession> GetSessionsOfApi() {
			return OpenPmsDentalBusiness.Api.SetupLists.ApiWorkstations.GetStaffSessions().Select(x => new ShutdownSession {
				ComputerName=string.IsNullOrEmpty(x.SessionName) ? "UNKNOWN" : x.SessionName,
				UserName=_listUserods.FirstOrDefault(y => y.UserNum==x.UserNum)?.UserName??"",
				DateTimeLastActive=(x.DateTimeLastUsed??x.DateTimeStart).LocalDateTime,
				IsThisProgram=x.IsCurrent==true || OpenPmsDentalBusiness.Api.ApiConnection.IsSessionOfThisProgram(x.SessionNum),
				SessionNum=x.SessionNum,
			}).ToList();
		}

		private void FillGrid() {
			gridActiveInstances.BeginUpdate();
			//Columns
			gridActiveInstances.Columns.Clear();
			gridActiveInstances.Columns.Add(new GridColumn(Lan.g(this,"Computer Name"),118));
			gridActiveInstances.Columns.Add(new GridColumn(Lan.g(this,"User"),110));
			gridActiveInstances.Columns.Add(new GridColumn(Lan.g(this,"Last Active"),140,GridSortingStrategy.DateParse));
			if(!_isApi) {
				gridActiveInstances.Columns.Add(new GridColumn(Lan.g(this,"Connection Type"),102));
			}
			//Rows
			gridActiveInstances.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listShutdownSessions.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listShutdownSessions[i].ComputerName);
				row.Cells.Add(_listShutdownSessions[i].UserName);
				row.Cells.Add(_listShutdownSessions[i].DateTimeLastActive.ToString());
				if(!_isApi) {
					row.Cells.Add(_listShutdownSessions[i].ConnectionType);
				}
				if(_listShutdownSessions[i].IsThisProgram) {
					row.ColorBackG=Color.FromArgb(255,255,252,138);
				}
				row.Tag=_listShutdownSessions[i];
				gridActiveInstances.ListGridRows.Add(row);
			}
			gridActiveInstances.EndUpdate();
		}


		private void butShutdown_Click(object sender,EventArgs e) {
			if(IsUpdate) {
				DialogResult=DialogResult.OK;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Shutdown this program on all workstations except this one? Users will be given a 15 second warning to save data.")) {
				return;
			}
			//happens outside this form
			DialogResult=DialogResult.OK;
		}

		private void butCloseSessions_Click(object sender,EventArgs e) {
			if(gridActiveInstances.SelectedTags<ShutdownSession>().Count==0) {
				MsgBox.Show(this,"Please select a session to close.");
				return;
			}
			if(!MsgBox.Show(MsgBoxButtons.OKCancel,Lan.g(this,"Shutdown selected session(s)? Users will be given a 15 second warning to save data."))) {
				return;
			}
			List<ShutdownSession> listShutdownSessions=gridActiveInstances.SelectedTags<ShutdownSession>().Where(x => !x.IsThisProgram).ToList();
			if(_isApi) {
				if(listShutdownSessions.Count>0
					&& !SetupSaveL.TrySave(() => OpenPmsDentalBusiness.Api.SetupLists.ApiWorkstations.CloseSessions(listShutdownSessions.Select(x => x.SessionNum).ToList())))
				{
					return;
				}
			}
			else {
				SecurityLogs.MakeLogEntry(EnumPermType.CloseOtherSessions,0,"User "+Security.CurUser.UserName
					+" ended "+listShutdownSessions.Count+" sessions via Shutdown Workstations.");
				ActiveInstances.CloseActiveInstances(listShutdownSessions.Select(x => x.ActiveInstance_).ToList());
			}
			_listShutdownSessions.RemoveAll(x => listShutdownSessions.Contains(x));
			FillGrid();
		}

	}
}