using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.IO;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormPath : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		///<summary>If this is set to true before opening this form, then the program cannot find the AtoZ path and needs user input.</summary>
		public bool IsStartingUp;
		private string _errorMsg="";
		private bool _didVerifySwitchingFromDBStorage;
		///<summary>CRASH-FOLDER: as it was read, null when it could not be.</summary>
		private string _crashFolderStored;
		///<summary>The folder in the box was looked at just now, and Save goes on.</summary>
		private bool _isCrashFolderChecked;
		#region Sftp Private Variables
		private Program _program;
		///<summary>Set to true if the Sftp stuff has been loaded already.</summary>
		private bool _hasSftpLoaded;
		private ProgramProperty _programPropertySftpPathAtoZ;
		private ProgramProperty _programPropertySftpHostname;
		private ProgramProperty _programPropertySftpUsername;
		private ProgramProperty _programPropertySftpPassword;
		private readonly NotShownBox _notShownBoxSftpPassword;//READS-SETUP: the OpenPMS API says only that a password is stored
		#endregion

		///<summary>This is the database storage type that the user has chosen (or was pulled from the database.
		///DO NOT change the value of this variable outside of SetRadioButtonChecked() or there is a chance for a stack overflow exception</summary>
		private DataStorageType _dataStorageType=DataStorageType.LocalAtoZ;

		///<summary></summary>
		public FormPath(){
			InitializeComponent();
			InitializeLayoutManager();
			_notShownBoxSftpPassword=new NotShownBox(textSftpPassword);
			_textLimits.Set<ReplicationServer>(textServerPath,nameof(ReplicationServer.AtoZpath));
			Lan.F(this);
			//We only show the tabs in the designer for development purposes.  We want to hide them for our users.
			//Because the tab control is in "flat buttons" appearance and "fixed size" style the tabs will not show even if they are one pixel tall.
			//0,0 does not work because some size is required.
			tabControlDataStorageType.TabsAreCollapsed=true;
		}

		private void FormPath_Load(object sender, System.EventArgs e){
			if(!IsStartingUp && !Security.IsAuthorized(EnumPermType.Setup)) {//Verify user has Setup permission to change paths, after user has logged in.
				butOK.Enabled=false;
			}
			textDocPath.Text=PrefC.GetString(PrefName.DocPath);
			//ComputerPref compPref=ComputerPrefs.GetForLocalComputer();
			if(ReplicationServers.GetCount()==0 || OpenPmsDentalBusiness.Api.ApiLists.IsOn()) {//READS-TP: through the API this computer is connected to no server of the database, so there is no path of one
				labelServerPath.Visible=false;
				textServerPath.Visible=false;
				butBrowseServer.Visible=false;
			}
			else {
				labelServerPath.Text="Path override for this server.  Server id = "+ReplicationServers.GetServerId().ToString();
				textServerPath.Text=ReplicationServers.GetAtoZpath();
			}
			textLocalPath.Text=OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath;//This was set on startup.  //compPref.AtoZpath;
			textExportPath.Text=PrefC.GetString(PrefName.ExportPath);
			textLetterMergePath.Text=PrefC.GetString(PrefName.LetterMergePath);
			textClaimAttachPath.Text=PrefC.GetString(PrefName.ClaimAttachExportPath);
			textDefaultImageImportFolder.Text=PrefC.GetString(PrefName.DefaultImageImportFolder);
			textAutoImportFolder.Text=PrefC.GetString(PrefName.AutoImportFolder);
			FillCrashFolder();
			SetRadioButtonChecked(PrefC.AtoZfolderUsed);
			// The opt***_checked event will enable/disable the appropriate UI elements.
			checkMultiplePaths.Checked=(textDocPath.Text.LastIndexOf(';')!=-1);	
			//Also set the "multiple paths" checkbox at startup based on the current image folder list format. No need to store this info in the db.
			if(IsStartingUp) {//and failed to find path
				MsgBox.Show(this,"Could not find the path for the AtoZ folder.");
				if(Security.CurUser==null || !Security.IsAuthorized(EnumPermType.Setup)) {
					//The user is still allowed to set the "Path override for this computer", thus the user has a way to temporariliy get into OD in worst case.
					//For example, if the primary folder path is wrong or has changed, the user can set the path override for this computer to get into OD, then
					//can to to Setup | Advanced Setup | Data Paths to fix the primary path.
					DisableMostControls();
					textLocalPath.ReadOnly=false;
					butBrowseLocal.Enabled=true;
					ActiveControl=textLocalPath;//Focus on textLocalPath, since this is the only textbox the user can edit in this case.
				}
			}
			if(PrefC.AtoZfolderUsed!=DataStorageType.InDatabase) {
				radioDatabaseStorage.Visible=false;
				//UI-12: SFTP takes the hidden database choice's place (the designer's grid row), not literal numbers.
				LayoutManager.MoveLocation(radioSftp,radioDatabaseStorage.Location);
			}
		}

		/// <summary>Returns true if user really wants to continue or N/A. Verifies if there is RawBase64 data currently stored in the database. It will warn users that switching away means they are no longer able to access that data.</summary>
		private bool VerifySwitchingAwayFromDBStorage() {
			if(_didVerifySwitchingFromDBStorage) {
				return true;//already verified
			}
			if(PrefC.AtoZfolderUsed!=DataStorageType.InDatabase) {
				return true;//N/A
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"You have chosen to switch away from storing images in the database. If you continue, you will not be able to switch back and you will lose access to your existing Imaging Module data currently stored in the database. Continue anyway?"))
			{
				//user will have one more chance to cancel because they can just cancel out of the form.
				SetRadioButtonChecked(_dataStorageType);
				return false;//changed their mind
			}
			_didVerifySwitchingFromDBStorage=true;
			return true;
		}

		private void DisableMostControls() {
			radioUseFolder.Enabled=false;
			textDocPath.ReadOnly=true;
			butBrowseDoc.Enabled=false;
			checkMultiplePaths.Enabled=false;
			textServerPath.ReadOnly=true;
			butBrowseServer.Enabled=false;
			radioDatabaseStorage.Enabled=false;
			textExportPath.ReadOnly=true;
			butBrowseExport.Enabled=false;
			textLetterMergePath.ReadOnly=true;
			butBrowseLetter.Enabled=false;
			textClaimAttachPath.ReadOnly=true;
			butBrowseClaimAttachPath.Enabled=false;
			textDefaultImageImportFolder.ReadOnly=true;
			butBrowseDefaultImageImportFolder.Enabled=false;
			textAutoImportFolder.ReadOnly=true;
			butBrowseAutoImportFolder.Enabled=false;
			textCrashFolder.ReadOnly=true;
			butBrowseCrashFolder.Enabled=false;
			textLocalPath.ReadOnly=true;
			butBrowseLocal.Enabled=false;
			radioSftp.Enabled=false;
			textSftpAtoZ.ReadOnly=true;
			textSftpHostname.ReadOnly=true;
			textSftpPassword.ReadOnly=true;
			textSftpUsername.ReadOnly=true;
			butSftpClear.Enabled=false;
		}

		private void SetRadioButtonChecked(DataStorageType dataStorageType) {
			switch(dataStorageType) {
				case DataStorageType.LocalAtoZ:
					_dataStorageType=DataStorageType.LocalAtoZ;
					radioUseFolder.Checked=true;//Will only do something when SetRadioButtonChecked is called on Load
					tabControlDataStorageType.SelectedTab=tabAtoZ;
					break;
				case DataStorageType.InDatabase:
					_dataStorageType=DataStorageType.InDatabase;
					radioDatabaseStorage.Checked=true;//Will only do something when SetRadioButtonChecked is called on Load
					tabControlDataStorageType.SelectedTab=tabInDatabase;
					break;
				case DataStorageType.DropboxAtoZ:
					//Dropbox storage was removed. Only reached on Load, for a database that still names it. No radio button is checked, and Save keeps
					//the saved type until the user picks another one.
					_dataStorageType=DataStorageType.DropboxAtoZ;
					radioUseFolder.Checked=false;//The designer checks it by default.
					radioDatabaseStorage.Checked=false;
					radioSftp.Checked=false;
					labelStorageRemoved.Text=Lan.g(this,Dropbox.StorageRemovedMessage);
					tabControlDataStorageType.SelectedTab=tabStorageRemoved;
					break;
				case DataStorageType.SftpAtoZ:
					if(!LoadSftpSetup()) {
						SetRadioButtonChecked(_dataStorageType);//This can cause a stack overflow exception if someone sets _storageType from outside of this method.
						MessageBox.Show(_errorMsg);
						return;
					}
					radioSftp.Checked=true;//Will only do something when SetRadioButtonChecked is called on Load
					tabControlDataStorageType.SelectedTab=tabSftp;
					_dataStorageType=DataStorageType.SftpAtoZ;
					break;
				default:
					MsgBox.Show(this,"There was an error retrieving your preferred data storage method.  Please call support to solve this issue.");
					break;
			}
		}

		///<summary>Tries to show the file browser dialog to the user.  Returns true if the user actually selected a path from the dialog.
		///Returns false if the user cancels out.  Also, shows a warning message and returns false if an exception occurred.</summary>
		private bool ShowFileBrowserDialog() {
			//A customer is having a "Unable to retrieve root folder" unhandled exception occur when trying to show the file browser dialog.
			//Therefore, try to show the dialog and if any exception occurs simply show a message box giving some suggestions to the user.
			try {
				return (folderBrowserDialog.ShowDialog()==DialogResult.OK);
			}
			catch(Exception) {
				MsgBox.Show(this,"There was an error showing the Browse window.\r\nTry running as an Administrator or manually typing in a path.");
				return false;
			}
		}

		///<summary>Returns the given path with the local OS path separators as necessary.</summary>
		public static string FixDirSeparators(string path){
			if(Environment.OSVersion.Platform==PlatformID.Unix){
				path.Replace('\\',Path.DirectorySeparatorChar);
			}
			else{//Windows
				path.Replace('/',Path.DirectorySeparatorChar);
			}
			return path;
		}

		private void butBrowseDoc_Click(object sender,EventArgs e) {
			if(!ShowFileBrowserDialog()) {
				return;
			}
			//Ensure that the path entered has slashes matching the current OS (in case entered manually).
			string path=FixDirSeparators(folderBrowserDialog.SelectedPath);
			if(checkMultiplePaths.Checked && textDocPath.Text.Length>0) {
				string messageText=Lan.g(this,"Replace existing document paths? Click No to add path to existing document paths.");
				switch(MessageBox.Show(messageText,"",MessageBoxButtons.YesNoCancel)) {
					case DialogResult.Yes:
						textDocPath.Text=path;//Replace existing paths with new path.
						break;
					case DialogResult.No://Append to existing paths?
						//Do not append a path which is already present in the list.
						if(!IsPathInList(path,textDocPath.Text)) {
							textDocPath.Text=textDocPath.Text+";"+path;
						}
						break;
					default://Cancel button.
						break;
				}
			}
			else{
				textDocPath.Text=path;//Just replace existing paths with new path.
			}
		}

		private void butBrowseServer_Click(object sender,EventArgs e) {
			if(ShowFileBrowserDialog()) {
				textServerPath.Text=folderBrowserDialog.SelectedPath;
			}
		}

		private void butBrowseLocal_Click(object sender,EventArgs e) {
			if(ShowFileBrowserDialog()) {
				textLocalPath.Text=folderBrowserDialog.SelectedPath;
			}
		}

		private void butBrowseExport_Click(object sender, System.EventArgs e) {
			if(ShowFileBrowserDialog()) {
				textExportPath.Text=folderBrowserDialog.SelectedPath;
			}
		}

		private void butBrowseLetter_Click(object sender, System.EventArgs e) {
			if(ShowFileBrowserDialog()) {
				textLetterMergePath.Text=folderBrowserDialog.SelectedPath;
			}
		}

		private void butBrowseClaimAttachPath_Click(object sender,EventArgs e) {
			BrowseFolder(textClaimAttachPath);
		}

		private void butBrowseDefaultImageImportFolder_Click(object sender,EventArgs e) {
			BrowseFolder(textDefaultImageImportFolder);
		}

		private void butBrowseAutoImportFolder_Click(object sender,EventArgs e) {
			BrowseFolder(textAutoImportFolder);
		}

		#region CRASH-FOLDER (docs/specs/crash-report-folder.md)
		private void butBrowseCrashFolder_Click(object sender,EventArgs e) {
			BrowseFolder(textCrashFolder);
		}

		private void FillCrashFolder() {
			_crashFolderStored=CrashFolder.GetStored();
			textCrashFolder.MaxLength=ForkSettings.VALUE_LENGTH_MAX;
			textCrashFolder.Text=_crashFolderStored??"";
			if(_crashFolderStored==null) {//an empty box must not take the place of a folder that nobody read
				CloseCrashFolder(Lan.g(this,"The folder for crash reports could not be read. Open this window again to change it."));
			}
		}

		///<summary>The box takes nothing more, and says why.</summary>
		private void CloseCrashFolder(string text) {
			textCrashFolder.ReadOnly=true;
			butBrowseCrashFolder.Enabled=false;
			labelCrashFolderNote.Text=text;
		}

		private bool IsCrashFolderChanged() {
			return _crashFolderStored!=null && textCrashFolder.Text.Trim()!=_crashFolderStored;
		}

		///<summary>Looks at the new folder in the background, then saves the window. Nothing is saved while the folder is not in order.</summary>
		private async void CheckCrashFolderAndSave() {
			string note=labelCrashFolderNote.Text;
			try {
				butOK.Enabled=false;
				textCrashFolder.ReadOnly=true;
				butBrowseCrashFolder.Enabled=false;
				labelCrashFolderNote.Text=Lan.g(this,"Looking at the folder for crash reports...");
				CrashFolderCheck crashFolderCheck=await CrashFolder.CheckAsync(textCrashFolder.Text);
				if(IsDisposed) {
					return;//closed meanwhile
				}
				butOK.Enabled=true;
				textCrashFolder.ReadOnly=false;
				butBrowseCrashFolder.Enabled=true;
				labelCrashFolderNote.Text=note;
				if(crashFolderCheck.Problem!="") {
					MessageBox.Show(Lan.g(this,"The folder for crash reports can't be used, and nothing was saved.")+"\r\n"+crashFolderCheck.Problem);
					textCrashFolder.Focus();
					return;
				}
				if(crashFolderCheck.Questions.Any(x => MessageBox.Show(x,"",MessageBoxButtons.YesNo)!=DialogResult.Yes)) {
					textCrashFolder.Focus();
					return;
				}
				textCrashFolder.Text=crashFolderCheck.Folder;
				_isCrashFolderChecked=true;
				butSave_Click(this,EventArgs.Empty);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"The folder for crash reports could not be saved."),ex);
			}
			finally {
				_isCrashFolderChecked=false;
			}
		}

		///<summary>By itself, after everything else of the window: an OpenPMS API that does not know this setting refuses the whole request. False when it was refused, which was shown.</summary>
		private bool TrySaveCrashFolder() {
			if(!IsCrashFolderChanged()) {
				return true;
			}
			string problem=CrashFolder.Save(textCrashFolder.Text);
			if(problem=="") {
				_crashFolderStored=textCrashFolder.Text;
				return true;
			}
			textCrashFolder.Text=_crashFolderStored;
			CloseCrashFolder(problem);
			MessageBox.Show(Lan.g(this,"Everything else in this window is saved. The folder for crash reports is not.")+"\r\n"+problem);
			return false;
		}
		#endregion

		///<summary>Opens on the folder of the box, and puts the chosen one there with a slash at the end.</summary>
		private void BrowseFolder(TextBox textBox) {
			folderBrowserDialog.SelectedPath=textBox.Text;
			if(ShowFileBrowserDialog()) {
				textBox.Text=ODFileUtils.CombinePaths(folderBrowserDialog.SelectedPath,"");
			}
		}

		///<summary>Returns true if the given path is part of the imagePaths list, false otherwise.</summary>
		private static bool IsPathInList(string path,string imagePaths){
			string[] stringArrayPaths=imagePaths.Split(';');
			for(int i=0;i<stringArrayPaths.Length;i++){
				if(stringArrayPaths[i]==path){//Case sensitive (since these could be unix paths).
					return true;
				}
			}
			return false;
		}

		private void radioUseFolder_Click(object sender,EventArgs e) {
			if(!VerifySwitchingAwayFromDBStorage()) { //they clicked cancel
				return;
			}
			labelPathSameForAll.Enabled = radioUseFolder.Checked;
			textDocPath.Enabled = radioUseFolder.Checked;
			butBrowseDoc.Enabled = radioUseFolder.Checked;
			checkMultiplePaths.Enabled = radioUseFolder.Checked;
			//even though server path might not be visible:
			labelServerPath.Enabled=radioUseFolder.Checked;
			textServerPath.Enabled=radioUseFolder.Checked;
			butBrowseServer.Enabled=radioUseFolder.Checked;
			//
			labelLocalPath.Enabled=radioUseFolder.Checked;
			textLocalPath.Enabled=radioUseFolder.Checked;
			butBrowseLocal.Enabled=radioUseFolder.Checked;
			SetRadioButtonChecked(DataStorageType.LocalAtoZ);
		}

		private void radioDatabaseStorage_Click(object sender,EventArgs e) {
			if(radioDatabaseStorage.Checked && PrefC.AtoZfolderUsed!=DataStorageType.InDatabase){//user attempting to use db to store images
				if(!RiskyStepL.Confirm("New images and documents are then stored in the database, on every computer. The ones in the image folder are not moved: the program no longer shows them. The database and its backups grow by the size of "
					+"every image.\r\n\r\nStore images in the database?"))
				{
					SetRadioButtonChecked(_dataStorageType);
					return;
				}
			}
			SetRadioButtonChecked(DataStorageType.InDatabase);
		}

		#region Sftp

		///<summary>Returns true if loading SFTP settings was successful.  False is something went wrong.
		///errorMsg will contain translated details about what went wrong in the case of a failure.</summary>
		private bool LoadSftpSetup() {
			_errorMsg="";
			if(_hasSftpLoaded) {
				return true;
			}
			_program=Programs.GetCur(ProgramName.SFTP);
			if(_program==null) {//Should never happen.
				_errorMsg=Lan.g(this,"The SFTP bridge is missing from the database.");
				return false;
			}
			List<ProgramProperty> listProgramProperties=ProgramProperties.GetForProgram(_program.ProgramNum);
			_programPropertySftpPathAtoZ=listProgramProperties.Find(x => x.PropertyDesc==ODSftp.PropertyDescs.AtoZPath);
			_programPropertySftpHostname=listProgramProperties.Find(x => x.PropertyDesc==ODSftp.PropertyDescs.SftpHostname);
			_programPropertySftpUsername=listProgramProperties.Find(x => x.PropertyDesc==ODSftp.PropertyDescs.UserName);
			_programPropertySftpPassword=listProgramProperties.Find(x => x.PropertyDesc==ODSftp.PropertyDescs.Password);
			if(_programPropertySftpPathAtoZ==null || _programPropertySftpHostname==null || _programPropertySftpUsername==null || _programPropertySftpPassword==null) {
				_errorMsg=Lan.g(this,"You are missing a program property for SFTP.  Please contact support to resolve this issue.");
				return false;
			}
			textSftpAtoZ.Text=_programPropertySftpPathAtoZ.PropertyValue;
			textSftpHostname.Text=_programPropertySftpHostname.PropertyValue;
			textSftpUsername.Text=_programPropertySftpUsername.PropertyValue;
			textSftpPassword.ReadOnly=!_programPropertySftpPassword.IsValueTold();//until Clear is clicked, as with a password that is known
			_notShownBoxSftpPassword.Fill(_programPropertySftpPassword.IsValueTold() ? _programPropertySftpPassword.PropertyValue : null);
			if(_notShownBoxSftpPassword.IsNotShown) {
				textSftpPassword.UseSystemPasswordChar=true;
			}
			else if(textSftpPassword.Text.Length>0) {
				string pass="";
				if(Secrets.DecryptSftp(textSftpPassword.Text,out pass)) {
					textSftpPassword.Text=pass;
				}
				textSftpPassword.UseSystemPasswordChar=true;
				textSftpPassword.ReadOnly=true;
			}
			_hasSftpLoaded=true;
			return true;
		}

		private void butSftpClear_Click(object sender,EventArgs e) {
			textSftpPassword.ReadOnly=false;
			_notShownBoxSftpPassword.Clear();
			textSftpPassword.UseSystemPasswordChar=false;
		}

		///<summary>The remembered SSH host keys (Setup, Advanced Setup, SSH Host Keys), where a changed key of the SFTP server is accepted. Security Admin only.</summary>
		private void butSshHostKeys_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			using FormSshHostKeys formSshHostKeys=new FormSshHostKeys();
			formSshHostKeys.ShowDialog();
		}
		
		private void radioSftp_Click(object sender,EventArgs e) {
			if(!VerifySwitchingAwayFromDBStorage()) { //they clicked cancel
				return;
			}
			if(_dataStorageType==DataStorageType.SftpAtoZ) {
				return;
			}
			SetRadioButtonChecked(DataStorageType.SftpAtoZ);
		}

		#endregion

		///<summary>The SFTP folder's program link: its four settings, saved together. False when the OpenPMS API refused it, which was shown.</summary>
		private bool TrySaveSftp(ref bool isChanged) {
			bool isAnyChanged=false;
			bool isSaved=SetupListsL.TrySaveProgramLink(_programPropertySftpPathAtoZ.ProgramNum,() => {
				isAnyChanged|=ProgramProperties.UpdateProgramPropertyWithValue(_programPropertySftpPathAtoZ,textSftpAtoZ.Text);
				isAnyChanged|=ProgramProperties.UpdateProgramPropertyWithValue(_programPropertySftpHostname,textSftpHostname.Text);
				isAnyChanged|=ProgramProperties.UpdateProgramPropertyWithValue(_programPropertySftpUsername,textSftpUsername.Text);
				string encryptedText=_notShownBoxSftpPassword.IsKept ? "" : Secrets.EncryptSftp(textSftpPassword.Text);
				if(encryptedText!="") { 
					isAnyChanged|=ProgramProperties.UpdateProgramPropertyWithValue(_programPropertySftpPassword,encryptedText);
				}
			});
			isChanged|=isAnyChanged;
			return isSaved;
		}

		///<summary>The folder on the SFTP server as it is stored, with its password: there is nothing to check, and without the password this computer couldn't.</summary>
		private bool IsSftpUnchanged() {
			return _notShownBoxSftpPassword.IsKept && PrefC.AtoZfolderUsed==DataStorageType.SftpAtoZ
				&& textSftpAtoZ.Text==_programPropertySftpPathAtoZ.PropertyValue
				&& textSftpHostname.Text==_programPropertySftpHostname.PropertyValue
				&& textSftpUsername.Text==_programPropertySftpUsername.PropertyValue;
		}

		///<summary>READS-FILES: with the server serving the files, a computer that can't reach their folder may still save the other paths. A changed path is checked as always.</summary>
		private bool IsUnchangedAndServed() {
			return PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ
				&& textDocPath.Text==PrefC.GetString(PrefName.DocPath)
				&& textServerPath.Text==ReplicationServers.GetAtoZpath()
				&& textLocalPath.Text==(OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath??"")
				&& OpenPmsDentalBusiness.Api.ImagesArea.PracticeStore.GetState()!=OpenPmsDentalBusiness.Api.ImagesArea.PracticeStoreState.NotServed;
		}

		private void butSave_Click(object sender, System.EventArgs e){
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(IsCrashFolderChanged() && !_isCrashFolderChecked) {
				CheckCrashFolderAndSave();
				return;
			}
			//remember that user might be using a website or a linux box to store images, therefore must allow forward slashes.
			if(radioUseFolder.Checked && !IsUnchangedAndServed()){
				if(textLocalPath.Text!="") {
					if(OpenPmsDentalBusiness.FileIO.FileAtoZ.GetValidPathFromString(textLocalPath.Text)==null) {
						MsgBox.Show(this,"The path override for this computer is invalid.  The folder must exist and must contain all 26 A through Z folders.");
						return;
					}
				}
				else if(textServerPath.Text!="") {
					if(OpenPmsDentalBusiness.FileIO.FileAtoZ.GetValidPathFromString(textServerPath.Text)==null) {
						MsgBox.Show(this,"The path override for this server is invalid.  The folder must exist and must contain all 26 A through Z folders.");
						return;
					}
				}
				else {
					if(OpenPmsDentalBusiness.FileIO.FileAtoZ.GetValidPathFromString(textDocPath.Text)==null) {
						MsgBox.Show(this,"The path is invalid.  The folder must exist and must contain all 26 A through Z folders.");
						return;
					}
				}				
    		}
			if(radioSftp.Checked && _notShownBoxSftpPassword.IsKept && !IsSftpUnchanged()) {
				MsgBox.Show(this,"The saved password is not shown to this computer. Click Clear and type it again, so that the folder on the SFTP server can be checked.");
				return;
			}
			Cursor=Cursors.WaitCursor;
			if(radioSftp.Checked && !IsSftpUnchanged()) {
				bool doesFileExist;
				try {
					//A refused host key throws, so its message (the server and both keys) is shown below.
					doesFileExist=OpenPmsDentalStorage.Sftp.FileExists(textSftpHostname.Text,textSftpUsername.Text,textSftpPassword.Text,SshHostKeys.Store,
						ODFileUtils.CombinePaths(textSftpAtoZ.Text,"A",'/'),doThrowHostKeyRefusal:true);
				}
				catch(Exception ex) {
					Cursor=Cursors.Default;
					MessageBox.Show(Lan.g(this,"Error connecting to SFTP host: ")+ex.Message);
					return;
				}
				if(!doesFileExist) {
					Cursor=Cursors.Default;
					MsgBox.Show(this,"The SFTP folder cannot be accessed or does not exist. The folder must contain all 26 A through Z folders.");
					return;
				}
			}
			Cursor=Cursors.Default;
			string sftpWarningMsg=Lan.g(this,"Warning: Updating workstations older than 16.3 while using SFTP may cause issues."
				+"\r\nIf experienced, use the Setup.exe located in the AtoZ folder on your SFTP server to reinstall.");
			if(radioSftp.Checked && PrefC.AtoZfolderUsed!=DataStorageType.SftpAtoZ
				&& !MsgBox.Show(this,MsgBoxButtons.OKCancel,sftpWarningMsg))
			{
				return;
			}
			bool isOwnPathChanged=false;
			void WriteLine() {//through the OpenPMS API each save has its line, but for this computer's own folder
				if(OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.IsOn() && !isOwnPathChanged) {
					return;
				}
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="ImagePathChanged" },() => SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Data Path"));
			}
			bool isChanged=false;
			if(radioSftp.Checked){
				if(!TrySaveSftp(ref isChanged)) {
					return;
				}
				if (isChanged) { 
					SetupListsL.SetInvalid(InvalidType.Programs);
				}
			}
			bool isSftpChanged=isChanged;
			isChanged=false;
			DataStorageType dataStorageTypeOld=PrefC.AtoZfolderUsed;
			bool isLetterPathChanged=textLetterMergePath.Text!=PrefC.GetString(PrefName.LetterMergePath);
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				if(Prefs.UpdateInt(PrefName.AtoZfolderUsed,(int)_dataStorageType)) {
					isChanged=true;
					OdOptions.LogChange(EnumPermType.SecurityAdmin,"Where images are stored",PrefName.AtoZfolderUsed.ToString(),dataStorageTypeOld.ToString(),_dataStorageType.ToString());
				}
				isChanged|=Prefs.UpdateString(PrefName.DocPath,textDocPath.Text);
				isChanged|=Prefs.UpdateString(PrefName.ExportPath,textExportPath.Text);
				isChanged|=Prefs.UpdateString(PrefName.LetterMergePath,textLetterMergePath.Text);
				isChanged|=Prefs.UpdateString(PrefName.ClaimAttachExportPath,textClaimAttachPath.Text);
				isChanged|=Prefs.UpdateString(PrefName.DefaultImageImportFolder,textDefaultImageImportFolder.Text);
				isChanged|=Prefs.UpdateString(PrefName.AutoImportFolder,textAutoImportFolder.Text);
			})) {
				if(isSftpChanged) {
					WriteLine();//of what is stored: Save finds it unchanged the next time
				}
				return;
			}
			if(isChanged) { 
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			isOwnPathChanged=OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath!=textLocalPath.Text
				|| (ReplicationServers.GetAtoZpath()!=textServerPath.Text && !OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsOn());
			if(OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath!=textLocalPath.Text) {//if local path changed
				OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath=textLocalPath.Text;
				//ComputerPref compPref=ComputerPrefs.GetForLocalComputer();
				ComputerPrefs.LocalComputer.AtoZpath=OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath;
				ComputerPrefs.Update(ComputerPrefs.LocalComputer);
			}
			if(ReplicationServers.GetAtoZpath()!=textServerPath.Text) {
				ReplicationServer replicationServer=ReplicationServers.GetForLocalComputer();
				if(OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY: with its line in the Audit Trail
					ReplicationServer replicationServerNew=replicationServer.Copy();
					replicationServerNew.AtoZpath=textServerPath.Text;
					if(!SecurityAreaL.TrySave(() => OpenPmsDentalBusiness.Api.SecurityArea.ReplicationSaves.Save(this,replicationServerNew,replicationServer,false,false))) {
						if(isSftpChanged || isOwnPathChanged || (isChanged && !PrefsL.IsOn())) {
							WriteLine();//of what is stored: Save finds it unchanged the next time
						}
						return;
					}
				}
				else {
					replicationServer.AtoZpath=textServerPath.Text;
					ReplicationServers.Update(replicationServer);
				}
				SecurityAreaL.SetInvalid(InvalidType.ReplicationServers);
			}
			if(!PrefsL.IsOn() || radioSftp.Checked || isOwnPathChanged) {//the OpenPMS API's line names the preferences
				WriteLine();
			}
			if(isLetterPathChanged && !OpenPmsDentalBusiness.Api.ImagesArea.PracticeStore.AreLetterTemplatesServed()) {
				MsgBox.Show(this,"The server doesn't open the letter templates of this folder. Each computer opens them itself, so every computer that makes letters has to reach the folder.");
			}
			if(!TrySaveCrashFolder()) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void FormPath_Closing(object sender,System.ComponentModel.CancelEventArgs e) {
			folderBrowserDialog?.Dispose();
			/*
			if(DialogResult==DialogResult.OK) {
				return;
			}
			if(!IsStartingUp) {
				return;
			}
			//no need to check paths here.  If user hits cancel when starting up, it should always notify and exit.
			if(radioUseFolder.Checked 
				&& ImageStore.GetValidPathFromString(textDocPath.Text)==null 
				&& ImageStore.GetValidPathFromString(textLocalPath.Text)==null) 
			{
				MsgBox.Show(this,"Invalid A to Z path.  Closing program.");
				Application.Exit();
			}*/
		}

	}
}
