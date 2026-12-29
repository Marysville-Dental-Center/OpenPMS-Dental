using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using DataConnectionBase;

namespace OpenPmsDental {
	public partial class FormReplicationSetup:FormODBase {
		private bool _isChanged;
		private List<ReplicationServer> _listReplicationServers;

		///<summary>READS-SETUP: false when the program reads through the OpenPMS API: replication, the reporting server and the read-only server are then set up at the host, whose service alone uses
		///them. Asked too by Preferences (Server Connections) and Report Setup (Report Server).</summary>
		public static bool IsOffered() {
			return !OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Security);
		}

		public FormReplicationSetup() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_isChanged=false;
		}

		private void FormReplicationSetup_Load(object sender,EventArgs e) {
			checkRandomPrimaryKeys.Checked=PrefC.GetBool(PrefName.RandomPrimaryKeys);
			int heightBand=0;
			if(checkRandomPrimaryKeys.Checked) {
				//not allowed to uncheck it
				checkRandomPrimaryKeys.Enabled=false;
			}
			else {
				checkRandomPrimaryKeys.Visible=false;//Don't allow them to turn random primary keys on if they don't already have it.
				//Without random primary keys the Set Ranges and Test band under the grid is hidden: the window keeps the designer's width and loses
				//the band's height, from Set Ranges' top to the Force Sync group's (anchored to the bottom, as the Replication Failure group).
				//UI-12: derived from the designer; the literal 901 x 640 of before the layout grid was narrower and shorter than its client area.
				heightBand=groupBox1.Top-butSetRanges.Top;
				Height-=heightBand;
				butSetRanges.Visible=false;
				label1.Visible=false;
				butTest.Visible=false;
				label2.Visible=false;
			}
			bool isReplicationFailure=PrefC.GetInt(PrefName.ReplicationFailureAtServer_id)>0;
			if(isReplicationFailure) {
				groupBoxReplicationFailure.Visible=true;
				textReplicaitonFailureAtServer_id.Text=PrefC.GetInt(PrefName.ReplicationFailureAtServer_id).ToString();
			}
			if(heightBand>0 && !isReplicationFailure) {
				//The band is empty: the grid reaches down again to 8 px (UiGrid.PAD) over the Force Sync group (the failure group, when shown,
				//stands on the band's top, 8 px under the grid).
				LayoutManager.MoveHeight(gridMain,groupBox1.Top-LayoutManager.Scale(UiGrid.PAD)-gridMain.Top);
			}
			FillGrid();
		}

		private void FillGrid(){
			ReplicationServers.RefreshCache();
			_listReplicationServers=ReplicationServers.GetDeepCopy();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("FormReplicationSetup","Description"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("FormReplicationSetup","server_id"),65);
			gridMain.Columns.Add(col);
			if(PrefC.GetBool(PrefName.RandomPrimaryKeys)) {	
				col=new GridColumn(Lan.g("FormReplicationSetup","Key Range Start"),160);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g("FormReplicationSetup","Key Range End"),160);
				gridMain.Columns.Add(col);
			}			
			col=new GridColumn(Lan.g("FormReplicationSetup","AtoZ Path"),160);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("FormReplicationSetup","UpdateBlocked"),100,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("FormReplicationSetup","IsTempAllowed"),100,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listReplicationServers.Count;i++){
				row=new GridRow();
				row.Cells.Add(_listReplicationServers[i].Descript);
				row.Cells.Add(_listReplicationServers[i].ServerId.ToString());
				if(PrefC.GetBool(PrefName.RandomPrimaryKeys)) {
					row.Cells.Add(_listReplicationServers[i].RangeStart.ToString("n0"));
					row.Cells.Add(_listReplicationServers[i].RangeEnd.ToString("n0"));
				}
				row.Cells.Add(_listReplicationServers[i].AtoZpath);
				row.Cells.Add(_listReplicationServers[i].UpdateBlocked ? "X" : "");
				row.Cells.Add(_listReplicationServers[i].ReplicationServerNum==PrefC.GetLong(PrefName.ReplicationUserQueryServer) ? "X" : "");
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}
		
		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using FormReplicationEdit formReplicationEdit=new FormReplicationEdit();
			formReplicationEdit.ReplicationServerCur=_listReplicationServers[e.Row];
			formReplicationEdit.ShowDialog();
			if(formReplicationEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			_isChanged=true;
			FillGrid();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			using FormReplicationEdit formReplicationEdit=new FormReplicationEdit();
			formReplicationEdit.ReplicationServerCur=new ReplicationServer();
			formReplicationEdit.ReplicationServerCur.IsNew=true;
			formReplicationEdit.ShowDialog();
			if(formReplicationEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			_isChanged=true;
			FillGrid();
		}

		private void butSetRanges_Click(object sender,EventArgs e) {
			if(_listReplicationServers.Count==0){
				MessageBox.Show(Lan.g(this,"Please add at least one replication server to the list first"));
				return;
			}
			if(OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY: the OpenPMS API divides them the same way
				if(SecurityAreaL.TrySave(OpenPmsDentalBusiness.Api.SecurityArea.ReplicationSaves.SetRanges)) {
					_isChanged=true;
				}
				FillGrid();
				return;
			}
			//long serverCount=ReplicationServers.Listt.Count;
			long offset=10000;
			long maxValue=9000000000000000000;//use 9 quintillion instead of max long to ensure a buffer for the ranges.
			long span=(maxValue-offset) / (long)_listReplicationServers.Count;//rounds down
			long counter=offset;
			for(int i=0;i<_listReplicationServers.Count;i++) {
				_listReplicationServers[i].RangeStart=counter;
				counter+=span-1;
				if(i==_listReplicationServers.Count-1) {
					_listReplicationServers[i].RangeEnd=maxValue;
				}
				else {
					_listReplicationServers[i].RangeEnd=counter;
					counter+=1;
				}
				ReplicationServers.Update(_listReplicationServers[i]);
			}
			_isChanged=true;
			FillGrid();
		}

		private void butTest_Click(object sender,EventArgs e) {
			long server_id=ReplicationServers.GetServerId();
			string msg="";
			if(server_id==0) {
				msg="server_id not set for this server.\r\n\r\n";
			}
			else {
				msg="server_id = "+server_id.ToString()+"\r\n\r\n";
			} 
			msg+="Sample generated keys:";
			long key;
			List<long> listKeys=new List<long>();
			for(int i=0;i<15;i++){
				do{
					key=ReplicationServers.GetKey("patient","PatNum");
					//unfortunately this "random" key is based on time, so we need to ensure that the result set is unique.
					//I think it takes one millisecond to get each key this way.
				}
				while(listKeys.Contains(key));
				listKeys.Add(key);
				msg+="\r\n"+key.ToString("n0");
			}
			MessageBox.Show(msg);
		}

		private void butSynch_Click(object sender,EventArgs e) {
			if(textUsername.Text=="") {
				MsgBox.Show(this,"Please enter a username first.");
				return;
			}
			if(_listReplicationServers.Count==0) {
				MsgBox.Show(this,"Please add at servers to the list first.");
				return;
			}
			Cursor=Cursors.WaitCursor;
			string databaseNameOriginal=MiscData.GetCurrentDatabase();
			string compNameOriginal=DataConnection.GetServerName();
			DataConnection dataConnection;
			bool isReplicationSucessfull=true;
			for(int i=0;i<_listReplicationServers.Count;i++) {
				string compName=_listReplicationServers[i].Descript;
				dataConnection=new DataConnection();
				try {
					dataConnection.SetDb(compName,databaseNameOriginal,textUsername.Text,textPassword.Text,"","",DataConnection.DBtype);
				}
				catch(Exception ex) {
					Cursor=Cursors.Default;
					MessageBox.Show(Lan.g(this,"Error forcing sync on server")+" "+compName+": "+ex.Message);
					isReplicationSucessfull=false;
					break;//Cancel operation.
				}
				//Connection is considered to be successfull at this point. Now restart the slave process to force replication.
				string command="STOP SLAVE; START SLAVE;";
				dataConnection.NonQ(command);
				command="SHOW SLAVE STATUS";
				DataTable slaveStatus=dataConnection.GetTable(command);
				//Wait for the slave process to become active again.
				for(int j=0;j<40 && slaveStatus.Rows[0]["Slave_IO_Running"].ToString().ToLower()!="yes";j++) {
					Thread.Sleep(1000);
					slaveStatus=dataConnection.GetTable(command);
				}
				if(slaveStatus.Rows[0]["Slave_IO_Running"].ToString().ToLower()!="yes") {
					Cursor=Cursors.Default;
					MessageBox.Show(Lan.g(this,"Error forcing sync on server")+" "+compName+": "
						+Lan.g(this,"Slave IO is not running on server")+" "+compName);
					isReplicationSucessfull=false;
					break;
				}
				if(slaveStatus.Rows[0]["Slave_SQL_Running"].ToString().ToLower()!="yes") {
					Cursor=Cursors.Default;
					MessageBox.Show(Lan.g(this,"Error forcing sync on server")+" "+compName+": "
						+Lan.g(this,"Slave SQL is not running on server")+" "+compName);
					isReplicationSucessfull=false;
					break;
				}
				//Wait for replication to complete.
				while(slaveStatus.Rows[0]["Slave_IO_State"].ToString().ToLower()!="waiting for master to send event" || 
					slaveStatus.Rows[0]["Seconds_Behind_Master"].ToString()!="0") {
					slaveStatus=dataConnection.GetTable(command);
				}
			}
			if(isReplicationSucessfull) {
				Cursor=Cursors.Default;
				MessageBox.Show(Lan.g(this,"Database sync completed successfully."));
			}
			//Do not leave this function without connecting back to original database, or closing program.
			//At this point we are still connected to the last replication server in the list, try to connect back up to the original database.
			bool isReconnectSuccessful=false;
			while(!isReconnectSuccessful) {
				dataConnection=new DataConnection();
				try {
					//Reconnect back to original database.
					dataConnection.SetDb(compNameOriginal,databaseNameOriginal,textUsername.Text,textPassword.Text,"","",DataConnection.DBtype);
				}
				catch(Exception ex) {
					if(MessageBox.Show(Lan.g(this,"Error reconnecting to server")+" "+compNameOriginal+": "+ex.Message+"\r\n"+
						Lan.g(this,"Would you like to retry?  Cancel will close the program."),"",MessageBoxButtons.OKCancel)!=DialogResult.OK)
					{
						FormOpenDental.S_ProcessKillCommand();
					}
					continue;
				}
				isReconnectSuccessful=true;//No exception thrown, leave while loop.
			}
		}

		private void butResetReplicationFailureAtServer_id_Click(object sender,EventArgs e) {
			if(Prefs.UpdateInt(PrefName.ReplicationFailureAtServer_id,0)) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
		}

		private void FormReplicationSetup_FormClosing(object sender,FormClosingEventArgs e) {
			if(_isChanged) {
				SecurityAreaL.SetInvalid(InvalidType.ReplicationServers);
			}
		}

	}
}