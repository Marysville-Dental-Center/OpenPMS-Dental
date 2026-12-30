using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlServerConnections:UserControl,IPrefsPage {

		#region Fields - Private

		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public bool DoClearConnectionDictionary;
		#endregion Fields - Public

		///<summary>The read-only server's settings. They are saved together.</summary>
		private static readonly PrefName[] _arrayReadOnlyServerPrefs=new[] { PrefName.ReadOnlyServerCompName,PrefName.ReadOnlyServerDbName,
			PrefName.ReadOnlyServerMySqlUser,PrefName.ReadOnlyServerMySqlPassHash,PrefName.ReadOnlyServerURI,PrefName.ReadOnlyServerSslCa };

		///<summary>In the password's place among the values of the page: what is stored, and was not shown, goes.</summary>
		private const string PASSWORD_TAKEN_AWAY="(cleared)";
		private const int INDEX_PASSWORD=3;
		private readonly NotShownBox _notShownBoxMysqlPass;

		#region Constructors
		public UserControlServerConnections() {
			InitializeComponent();
			_notShownBoxMysqlPass=new NotShownBox(textMysqlPass);
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void checkReadOnlyServer_CheckChanged(object sender,EventArgs e) {
			SetReadOnlyServerUIEnabled();
		}

		private void comboDatabase_DropDown(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			FillComboDatabases();
			Cursor=Cursors.Default;
		}

		private void comboComputers_DropDown(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			FillComboComputers();
			Cursor=Cursors.Default;
		}

		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>Fills comboServerName with a list of all computer names on the network.</summary>
		private void FillComboComputers() {
			comboServerName.Items.Clear();
			comboServerName.Items.AddRange(GetComputerNames());
		}

		///<summary>Fills comboDatabase with a list of all database names on the selected server.</summary>
		private void FillComboDatabases() {
			comboDatabase.Items.Clear();
			comboDatabase.Items.AddRange(GetDatabases());
		}

		private void SetReadOnlyServerUIEnabled() {
			if(!checkUseReadOnlyServer.Checked) {
				radioReadOnlyServerDirect.Enabled=false;
				radioReadOnlyServerMiddleTier.Enabled=false;
				groupConnectionSettings.Enabled=false;
				//groupMiddleTier.Enabled=false;//Can't do this because we want hover info to still work
				labelURI.ForeColor=ColorOD.DisabledText;//just looks disabled, but it's really not
				textMiddleTierURI.Enabled=false;
			}
			else {
				radioReadOnlyServerDirect.Enabled=true;
				radioReadOnlyServerMiddleTier.Enabled=true;
				if(radioReadOnlyServerDirect.Checked) {
					groupConnectionSettings.Enabled=true;
					//groupMiddleTier.Enabled=false;
					labelURI.ForeColor=ColorOD.DisabledText;
					textMiddleTierURI.Enabled=false;
				}
				else {
					groupConnectionSettings.Enabled=false;
					groupMiddleTier.Enabled=true;
					labelURI.ForeColor=Color.Black;
					textMiddleTierURI.Enabled=true;
				}
			}
		}

		///<summary>Gets a list of all computer names on the network (this is not easy)</summary>
		private string[] GetComputerNames() {
			if(Environment.OSVersion.Platform==PlatformID.Unix) {
				return new string[0];
			}
			try {
				File.Delete(ODFileUtils.CombinePaths(Application.StartupPath,"tempCompNames.txt"));
				ArrayList retList = new ArrayList();
				//string myAdd=Dns.GetHostByName(Dns.GetHostName()).AddressList[0].ToString();//obsolete
				string myAdd = Dns.GetHostEntry(Dns.GetHostName()).AddressList[0].ToString();
				ProcessStartInfo processStartInfo = new ProcessStartInfo();
				processStartInfo.UseShellExecute=true;//Through the shell, as on .NET Framework, with the window hidden below (the .NET default is false).
				processStartInfo.FileName=@"C:\WINDOWS\system32\cmd.exe";//Path for the cmd prompt
				processStartInfo.Arguments="/c net view > tempCompNames.txt";//Arguments for the command prompt
				//"/c" tells it to run the following command which is "net view > tempCompNames.txt"
				//"net view" lists all the computers on the network
				//" > tempCompNames.txt" tells dos to put the results in a file called tempCompNames.txt
				processStartInfo.WindowStyle=ProcessWindowStyle.Hidden;//Hide the window
				ODFileUtils.ProcessStart(processStartInfo);
				StreamReader streamReader = null;
				string filename = ODFileUtils.CombinePaths(Application.StartupPath,"tempCompNames.txt");
				Thread.Sleep(200);//sleep for 1/5 second
				if(!File.Exists(filename)) {
					return new string[0];
				}
				try {
					streamReader=new StreamReader(filename);
				}
				catch(Exception) {
					if(ODBuild.IsDebug()){
						return new string[0];
					}
				}
				if(streamReader.EndOfStream){
					return new string[0];
				}
				while(!streamReader.ReadLine().StartsWith("--")) {
					//The line just before the data looks like: --------------------------
				}
				string line = "";
				retList.Add("localhost");
				while(true) {
					line=streamReader.ReadLine();
					if(line.StartsWith("The"))//cycle until we reach,"The command completed successfully."
					break;
					line=line.Split(char.Parse(" "))[0];// Split the line after the first space
																	// Normally, in the file it lists it like this
																	// \\MyComputer                 My Computer's Description
																	// Take off the slashes, "\\MyComputer" to "MyComputer"
					retList.Add(line.Substring(2,line.Length-2));
				}
				streamReader.Close();
				File.Delete(ODFileUtils.CombinePaths(Application.StartupPath,"tempCompNames.txt"));
				string[] retArray = new string[retList.Count];
				retList.CopyTo(retArray);
				return retArray;
			}
			catch(Exception) {//it will always fail if not WinXP
				return new string[0];
			}
		}

		///<summary>Get the Databases available based on the server/computer selected from comboServerName. Returns empty array if comboServerName.Text is empty.</summary>
		private string[] GetDatabases() {
			if(comboServerName.Text=="" || !FormReplicationSetup.IsOffered()) {
				return new string[0];
			}
			try {
				DataConnection dcon;
				//use the one table that we know exists
				//The read-only server of its own connects as before the connection rule, with the CA of this window (its preference) and nothing of
				//this computer's own connection (docs/specs/db-connection-security.md section 5.1).
				if(textMysqlUser.Text=="") {
					dcon=DataConnection.CreateForPreferenceServer(comboServerName.Text,"mysql","root",textMysqlPass.Text,textSslCaPem.Text.Trim());
				}
				else {
					dcon=DataConnection.CreateForPreferenceServer(comboServerName.Text,"mysql",textMysqlUser.Text,textMysqlPass.Text,textSslCaPem.Text.Trim());
				}
				string command = "SHOW DATABASES";
				//if this next step fails, table will simply have 0 rows
				DataTable table = dcon.GetTable(command,false);
				string[] dbNames = new string[table.Rows.Count];
				for(int i = 0;i<table.Rows.Count;i++) {
					dbNames[i]=table.Rows[i][0].ToString();
				}
				return dbNames;
			}
			catch(Exception) {
				return new string[0];
			}
		}

		#endregion Methods - Private

		#region Methods - Public
		public void FillServerConnections() {
			checkUseReadOnlyServer.Checked=PrefC.GetString(PrefName.ReadOnlyServerCompName)!="" || PrefC.GetString(PrefName.ReadOnlyServerURI)!="";
			radioReadOnlyServerDirect.Checked=PrefC.GetString(PrefName.ReadOnlyServerURI)=="";
			radioReadOnlyServerMiddleTier.Checked=PrefC.GetString(PrefName.ReadOnlyServerURI)!="";
			comboServerName.Text=PrefC.GetString(PrefName.ReadOnlyServerCompName);
			comboDatabase.Text=PrefC.GetString(PrefName.ReadOnlyServerDbName);
			textMysqlUser.Text=PrefC.GetString(PrefName.ReadOnlyServerMySqlUser);
			string passHash=Prefs.GetIfKnown(PrefName.ReadOnlyServerMySqlPassHash);
			string decryptedPass=null;
			if(passHash!=null) {
				Secrets.Decrypt(passHash,out decryptedPass);
				decryptedPass=decryptedPass??"";
			}
			_notShownBoxMysqlPass.Fill(decryptedPass);
			textMysqlPass.PasswordChar='*';
			textMiddleTierURI.Text=PrefC.GetString(PrefName.ReadOnlyServerURI);
			textSslCaPem.Text=PrefC.GetString(PrefName.ReadOnlyServerSslCa);
			textReplicationReadDelayMs.Value=ReplicationDelay.GetReadDelayMs();
			textReplicationSignalLookbackMs.Value=ReplicationDelay.GetSignalLookbackMs();
			FillComboComputers();
			FillComboDatabases();
			SetReadOnlyServerUIEnabled();

		}

		public bool SaveServerConnections() {
			if(!textReplicationReadDelayMs.IsValid() || !textReplicationSignalLookbackMs.IsValid()) {
				MsgBox.Show(this,"Replication delays must be whole numbers from 0 to 60000 milliseconds.");
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows, the read-only server as one. Called when the window has been filled, to remember them, and by Save
		///(PrefEdits).</summary>
		public void WritePrefs() {
			string[] arrayValues=GetReadOnlyServerValues();
			Changed|=EditedPrefs.Save("ReadOnlyServer",string.Join("\n",arrayValues),
				() => string.Join("\n",_arrayReadOnlyServerPrefs.Select(x => Prefs.GetIfKnown(x)??"")),() => SaveReadOnlyServer(arrayValues),checkUseReadOnlyServer.Text,
				isProgramOwn:true);
			int readDelayMs=textReplicationReadDelayMs.Value;
			int signalLookbackMs=textReplicationSignalLookbackMs.Value;
			EditedPrefs.Save(ReplicationDelay.PREF_READ_DELAY_MS,readDelayMs+","+signalLookbackMs,
				() => ReplicationDelay.GetReadDelayMs()+","+ReplicationDelay.GetSignalLookbackMs(),() => SaveReplicationDelays(readDelayMs,signalLookbackMs),
				labelReplicationReadDelay.Text+", "+labelReplicationSignalLookback.Text);
		}

		///<summary>What the page shows of the read-only server, in the order of _arrayReadOnlyServerPrefs. All blank when it is off.</summary>
		private string[] GetReadOnlyServerValues() {
			if(!checkUseReadOnlyServer.Checked) {
				return new[] { "","","","","","" };
			}
			if(!radioReadOnlyServerDirect.Checked) {
				return new[] { "","","","",textMiddleTierURI.Text,"" };
			}
			Secrets.Encrypt(textMysqlPass.Text,out string encryptedPass);
			return new[] { comboServerName.Text,comboDatabase.Text,textMysqlUser.Text,_notShownBoxMysqlPass.IsTakenAway ? PASSWORD_TAKEN_AWAY : encryptedPass??"","",textSslCaPem.Text };
		}

		private bool SaveReadOnlyServer(string[] arrayValues) {
			bool isChanged=false;
			for(int i=0;i<_arrayReadOnlyServerPrefs.Length;i++) {
				if(i==INDEX_PASSWORD && arrayValues[i]==PASSWORD_TAKEN_AWAY) {
					isChanged|=Prefs.ClearNotKnown(_arrayReadOnlyServerPrefs[i]);
					continue;
				}
				isChanged|=Prefs.UpdateString(_arrayReadOnlyServerPrefs[i],arrayValues[i]);
			}
			if(isChanged && arrayValues.Take(INDEX_PASSWORD).All(x => x=="")) {//no direct connection any more: its password goes too
				Prefs.ClearNotKnown(_arrayReadOnlyServerPrefs[INDEX_PASSWORD]);
			}
			if(isChanged) {
				DoClearConnectionDictionary=true;//The delays below do not change any connection.
			}
			return isChanged;
		}

		///<summary>B-SERVER (v25_2-server-replication-delay): stores the read and write delays and writes an Audit Trail entry when they change.</summary>
		private bool SaveReplicationDelays(int readDelayMs,int signalLookbackMs) {
			if(OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.IsCollecting) {
				//MA-ROUTE-PREFS: the write delay is a setting of the program's own and goes with the request; the read delay stays with the program, which writes it afterwards.
				ReplicationDelay.SaveSettings(ReplicationDelay.GetReadDelayMs(),signalLookbackMs);
				OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.AfterSaved(() => SaveReplicationDelays(readDelayMs,signalLookbackMs));
				Changed=true;
				return true;
			}
			int readDelayMsOld=ReplicationDelay.GetReadDelayMs();
			if(!ReplicationDelay.SaveSettings(readDelayMs,signalLookbackMs)) {
				return false;
			}
			if(readDelayMsOld!=readDelayMs) {
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Replication read delay after write changed from "+readDelayMsOld+" to "+readDelayMs+" ms");
			}
			Changed=true;
			return true;
		}
		#endregion Methods - Public

	}
}
