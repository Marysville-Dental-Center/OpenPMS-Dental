using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlEnterpriseReports:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlEnterpriseReports() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers
		private void checkUseReportServer_CheckedChanged(object sender,EventArgs e) {
			SetReportServerUIEnabled();
		}

		private void RadioReportServerDirect_CheckedChanged(object sender,EventArgs e) {
			SetReportServerUIEnabled();
		}

		private void ComboDatabase_DropDown(object sender,EventArgs e) {
			FillComboDatabases();
		}

		#region Methods - Event Handlers Sync

		private void textReportingServerCompName_Validating(object sender,CancelEventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ReportingServerCompName);
			prefValSync.PrefVal=textReportingServerCompName.Text;
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void textReportingServerURI_Validating(object sender,CancelEventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ReportingServerURI);
			prefValSync.PrefVal=textReportingServerURI.Text;
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#endregion Methods - Event Handlers Sync

		#endregion Methods - Event Handlers

		#region Methods - Private
		private void FillComboDatabases() {
			comboReportingServerDbName.Items.Clear();
			comboReportingServerDbName.Items.AddRange(GetDatabases());
		}

		private string[] GetDatabases() {
			if(textReportingServerCompName.Text=="") {
				return new string[0];
			}
			DataConnection dataConnection;
			DataTable table;
			string command="SHOW DATABASES";
			//use the one table that we know exists
			//The reporting server of its own connects as before the connection rule, with the CA of its preference (this window has no CA field)
			//and nothing of this computer's own connection (docs/specs/db-connection-security.md section 5.1).
			if(textReportingServerMySqlUser.Text=="") {
				dataConnection=DataConnection.CreateForPreferenceServer(textReportingServerCompName.Text,"mysql","root",textMysqlPass.Text,
					PrefC.ReportingServer.SslCa);
			}
			else {
				dataConnection=DataConnection.CreateForPreferenceServer(textReportingServerCompName.Text,"mysql",textReportingServerMySqlUser.Text,
					textMysqlPass.Text,PrefC.ReportingServer.SslCa);
			}
			try {	//if this next step fails, table will simply have 0 rows
				table=dataConnection.GetTable(command,false);
			}
			catch(Exception) {
				return new string[0];
			}
			string[] stringArrayNames=new string[table.Rows.Count];
			for(int i=0;i<table.Rows.Count;i++) {
				stringArrayNames[i]=table.Rows[i][0].ToString();
			}
			return stringArrayNames;
		}

			private void SetReportServerUIEnabled() {
			if(checkReportingServerCompNameOrURI.Checked) {
				radioReportServerDirect.Enabled=true;
				radioReportServerMiddleTier.Enabled=true;
				if(radioReportServerDirect.Checked) {
					groupConnectionSettings.Enabled=true;
					groupMiddleTier.Enabled=false;
				}
				else {
					groupConnectionSettings.Enabled=false;
					groupMiddleTier.Enabled=true;
				}
			}
			else {
				radioReportServerDirect.Enabled=false;
				radioReportServerMiddleTier.Enabled=false;
				groupConnectionSettings.Enabled=false;
				groupMiddleTier.Enabled=false;
			}
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillEnterpriseReports() {
			//Before the check box: SetReportServerUIEnabled reads the two.
			radioReportServerMiddleTier.Checked=PrefC.GetString(PrefName.ReportingServerURI)!="";
			radioReportServerDirect.Checked=!radioReportServerMiddleTier.Checked;
			checkReportingServerCompNameOrURI.Checked=(PrefC.GetString(PrefName.ReportingServerCompName)!="" || PrefC.GetString(PrefName.ReportingServerURI)!="");
			//textReportingServerCompName.Text=PrefC.GetString(PrefName.ReportingServerCompName);
			comboReportingServerDbName.Text=PrefC.GetString(PrefName.ReportingServerDbName);
			textReportingServerMySqlUser.Text=PrefC.GetString(PrefName.ReportingServerMySqlUser);
			string decryptedPass;
			Secrets.Decrypt(PrefC.GetString(PrefName.ReportingServerMySqlPassHash),out decryptedPass);
			textMysqlPass.Text=decryptedPass;
			//textReportingServerURI.Text=PrefC.GetString(PrefName.ReportingServerURI);
			FillComboDatabases();
			SetReportServerUIEnabled();
		}

		public bool SaveEnterpriseReports() {
			WritePrefs();
			return true;
		}

		///<summary>The server is one setting. Called when the window has been filled, to remember it, and by Save (PrefEdits). FormPreferences keeps the server's
		///name and address for the pages that ask whether there is one, but only this page saves them.</summary>
		public void WritePrefs() {
			ReportingServerPrefs reportingServerPrefs=GetServerPrefs();
			Changed|=EditedPrefs.Save(ReportingServerPrefs.KEY,reportingServerPrefs.ToText(),() => ReportingServerPrefs.GetStored().ToText(),
				() => SaveServerPrefs(reportingServerPrefs),checkReportingServerCompNameOrURI.Text,isProgramOwn:true);
		}

		///<summary>What the page shows. The certificate is set in Report Setup: it stays with a direct connection, and goes with the server otherwise.</summary>
		private ReportingServerPrefs GetServerPrefs() {
			ReportingServerPrefs reportingServerPrefs=new ReportingServerPrefs();
			if(!checkReportingServerCompNameOrURI.Checked) {
				return reportingServerPrefs;//off: all of it is blank
			}
			if(!radioReportServerDirect.Checked) {
				reportingServerPrefs.URI=textReportingServerURI.Text;
				return reportingServerPrefs;
			}
			reportingServerPrefs.CompName=textReportingServerCompName.Text;
			reportingServerPrefs.DbName=comboReportingServerDbName.Text;
			reportingServerPrefs.MySqlUser=textReportingServerMySqlUser.Text;
			Secrets.Encrypt(textMysqlPass.Text,out string mySqlPassHash);
			reportingServerPrefs.MySqlPassHash=mySqlPassHash??"";
			reportingServerPrefs.SslCa=PrefC.GetStringSilent(PrefName.ReportingServerSslCa);
			return reportingServerPrefs;
		}

		private static bool SaveServerPrefs(ReportingServerPrefs reportingServerPrefs) {
			ReportingServerPrefs reportingServerPrefsOld=ReportingServerPrefs.GetStored();
			if(!reportingServerPrefs.Save()) {
				return false;
			}
			DataValid.SetInvalid(InvalidType.ConnectionStoreClear);
			string logText=ReportingServerPrefs.GetLogText(reportingServerPrefsOld,reportingServerPrefs);
			if(logText!="") {
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,logText);
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Report settings have been changed.");
			return true;
		}

		public void FillSynced() {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ReportingServerCompName);
			textReportingServerCompName.Text=prefValSync.PrefVal;
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ReportingServerURI);
			textReportingServerURI.Text=prefValSync.PrefVal;
		}
		#endregion Methods - Public
	}
}
