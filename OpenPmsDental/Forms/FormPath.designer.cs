using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormPath {
		private System.ComponentModel.IContainer components = null;

		///<summary></summary>
		protected override void Dispose( bool disposing ){
			if( disposing ){
				if(components != null){
					components.Dispose();
				}
			}
			base.Dispose( disposing );
		}

		#region Windows Form Designer generated code

		private void InitializeComponent(){
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormPath));
			this.labelCrashFolderNote = new System.Windows.Forms.Label();
			this.butBrowseCrashFolder = new OpenPmsDental.UI.Button();
			this.textCrashFolder = new System.Windows.Forms.TextBox();
			this.labelCrashFolder = new System.Windows.Forms.Label();
			this.butBrowseAutoImportFolder = new OpenPmsDental.UI.Button();
			this.textAutoImportFolder = new System.Windows.Forms.TextBox();
			this.labelAutoImportFolder = new System.Windows.Forms.Label();
			this.butBrowseDefaultImageImportFolder = new OpenPmsDental.UI.Button();
			this.textDefaultImageImportFolder = new System.Windows.Forms.TextBox();
			this.labelDefaultImageImportFolder = new System.Windows.Forms.Label();
			this.butBrowseClaimAttachPath = new OpenPmsDental.UI.Button();
			this.textClaimAttachPath = new System.Windows.Forms.TextBox();
			this.labelClaimAttachPath = new System.Windows.Forms.Label();
			this.butOK = new OpenPmsDental.UI.Button();
			this.textDocPath = new System.Windows.Forms.TextBox();
			this.textExportPath = new System.Windows.Forms.TextBox();
			this.butBrowseExport = new OpenPmsDental.UI.Button();
			this.butBrowseDoc = new OpenPmsDental.UI.Button();
			this.folderBrowserDialog = new OpenPmsDental.FolderBrowserDialog();
			this.label1 = new System.Windows.Forms.Label();
			this.labelPathSameForAll = new System.Windows.Forms.Label();
			this.label3 = new System.Windows.Forms.Label();
			this.butBrowseLetter = new OpenPmsDental.UI.Button();
			this.textLetterMergePath = new System.Windows.Forms.TextBox();
			this.checkMultiplePaths = new OpenPmsDental.UI.CheckBox();
			this.groupbox1 = new OpenPmsDental.UI.GroupBox();
			this.radioSftp = new System.Windows.Forms.RadioButton();
			this.tabControlDataStorageType = new OpenPmsDental.UI.TabControl();
			this.tabAtoZ = new OpenPmsDental.UI.TabPage();
			this.butBrowseLocal = new OpenPmsDental.UI.Button();
			this.butBrowseServer = new OpenPmsDental.UI.Button();
			this.labelServerPath = new System.Windows.Forms.Label();
			this.textServerPath = new System.Windows.Forms.TextBox();
			this.labelLocalPath = new System.Windows.Forms.Label();
			this.textLocalPath = new System.Windows.Forms.TextBox();
			this.tabInDatabase = new OpenPmsDental.UI.TabPage();
			this.label2 = new System.Windows.Forms.Label();
			this.tabStorageRemoved = new OpenPmsDental.UI.TabPage();
			this.labelStorageRemoved = new System.Windows.Forms.Label();
			this.tabSftp = new OpenPmsDental.UI.TabPage();
			this.label11 = new System.Windows.Forms.Label();
			this.butSftpClear = new OpenPmsDental.UI.Button();
			this.butSshHostKeys = new OpenPmsDental.UI.Button();
			this.label10 = new System.Windows.Forms.Label();
			this.label9 = new System.Windows.Forms.Label();
			this.textSftpPassword = new System.Windows.Forms.TextBox();
			this.label8 = new System.Windows.Forms.Label();
			this.textSftpUsername = new System.Windows.Forms.TextBox();
			this.label6 = new System.Windows.Forms.Label();
			this.textSftpAtoZ = new System.Windows.Forms.TextBox();
			this.label7 = new System.Windows.Forms.Label();
			this.textSftpHostname = new System.Windows.Forms.TextBox();
			this.radioDatabaseStorage = new System.Windows.Forms.RadioButton();
			this.radioUseFolder = new System.Windows.Forms.RadioButton();
			this.groupbox1.SuspendLayout();
			this.tabControlDataStorageType.SuspendLayout();
			this.tabAtoZ.SuspendLayout();
			this.tabInDatabase.SuspendLayout();
			this.tabStorageRemoved.SuspendLayout();
			this.tabSftp.SuspendLayout();
			this.SuspendLayout();
			// 
			// butOK
			// 
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Location = new System.Drawing.Point(592, 721);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(75, 24);
			this.butOK.TabIndex = 2;
			this.butOK.Text = "&Save";
			this.butOK.Click += new System.EventHandler(this.butSave_Click);
			// 
			// textDocPath
			// 
			this.textDocPath.Location = new System.Drawing.Point(8, 60);
			this.textDocPath.Name = "textDocPath";
			this.textDocPath.Size = new System.Drawing.Size(541, 23);
			this.textDocPath.TabIndex = 1;
			// 
			// textExportPath
			// 
			this.textExportPath.Location = new System.Drawing.Point(8, 449);
			this.textExportPath.Name = "textExportPath";
			this.textExportPath.Size = new System.Drawing.Size(577, 23);
			this.textExportPath.TabIndex = 1;
			// 
			// butBrowseExport
			// 
			this.butBrowseExport.Location = new System.Drawing.Point(591, 449);
			this.butBrowseExport.Name = "butBrowseExport";
			this.butBrowseExport.Size = new System.Drawing.Size(76, 23);
			this.butBrowseExport.TabIndex = 91;
			this.butBrowseExport.Text = "Browse";
			this.butBrowseExport.Click += new System.EventHandler(this.butBrowseExport_Click);
			// 
			// butBrowseDoc
			// 
			this.butBrowseDoc.Location = new System.Drawing.Point(555, 60);
			this.butBrowseDoc.Name = "butBrowseDoc";
			this.butBrowseDoc.Size = new System.Drawing.Size(76, 23);
			this.butBrowseDoc.TabIndex = 2;
			this.butBrowseDoc.Text = "&Browse";
			this.butBrowseDoc.Click += new System.EventHandler(this.butBrowseDoc_Click);
			// 
			// label1
			// 
			this.label1.Location = new System.Drawing.Point(8, 397);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(659, 50);
			this.label1.TabIndex = 92;
			this.label1.Text = resources.GetString("label1.Text");
			this.label1.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// labelPathSameForAll
			// 
			this.labelPathSameForAll.Location = new System.Drawing.Point(8, 8);
			this.labelPathSameForAll.Name = "labelPathSameForAll";
			this.labelPathSameForAll.Size = new System.Drawing.Size(623, 50);
			this.labelPathSameForAll.TabIndex = 93;
			this.labelPathSameForAll.Text = resources.GetString("labelPathSameForAll.Text");
			this.labelPathSameForAll.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// label3
			// 
			this.label3.Location = new System.Drawing.Point(8, 480);
			this.label3.Name = "label3";
			this.label3.Size = new System.Drawing.Size(659, 50);
			this.label3.TabIndex = 96;
			this.label3.Text = resources.GetString("label3.Text");
			this.label3.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// butBrowseLetter
			// 
			this.butBrowseLetter.Location = new System.Drawing.Point(591, 532);
			this.butBrowseLetter.Name = "butBrowseLetter";
			this.butBrowseLetter.Size = new System.Drawing.Size(76, 23);
			this.butBrowseLetter.TabIndex = 95;
			this.butBrowseLetter.Text = "Browse";
			this.butBrowseLetter.Click += new System.EventHandler(this.butBrowseLetter_Click);
			// 
			// textLetterMergePath
			// 
			this.textLetterMergePath.Location = new System.Drawing.Point(8, 532);
			this.textLetterMergePath.Name = "textLetterMergePath";
			this.textLetterMergePath.Size = new System.Drawing.Size(577, 23);
			this.textLetterMergePath.TabIndex = 94;
			// 
			// checkMultiplePaths
			// 
			this.checkMultiplePaths.CheckAlign = System.Drawing.ContentAlignment.TopLeft;
			this.checkMultiplePaths.Location = new System.Drawing.Point(8, 91);
			this.checkMultiplePaths.Name = "checkMultiplePaths";
			this.checkMultiplePaths.Size = new System.Drawing.Size(623, 50);
			this.checkMultiplePaths.TabIndex = 98;
			this.checkMultiplePaths.Text = resources.GetString("checkMultiplePaths.Text");
			// 
			// groupbox1
			// 
			this.groupbox1.Controls.Add(this.radioSftp);
			this.groupbox1.Controls.Add(this.tabControlDataStorageType);
			this.groupbox1.Controls.Add(this.radioDatabaseStorage);
			this.groupbox1.Controls.Add(this.radioUseFolder);
			this.groupbox1.Location = new System.Drawing.Point(8, 8);
			this.groupbox1.Name = "groupbox1";
			this.groupbox1.Size = new System.Drawing.Size(659, 381);
			this.groupbox1.TabIndex = 0;
			this.groupbox1.Text = "A to Z Images Folder for storing images and documents";
			// 
			// radioSftp
			// 
			this.radioSftp.Location = new System.Drawing.Point(8, 71);
			this.radioSftp.Name = "radioSftp";
			this.radioSftp.Size = new System.Drawing.Size(346, 20);
			this.radioSftp.TabIndex = 103;
			this.radioSftp.Text = "Store images on a server via SSH File Transfer Protocol (SFTP)";
			this.radioSftp.UseVisualStyleBackColor = true;
			this.radioSftp.Click += new System.EventHandler(this.radioSftp_Click);
			// 
			// tabControlDataStorageType
			// 
			this.tabControlDataStorageType.Controls.Add(this.tabAtoZ);
			this.tabControlDataStorageType.Controls.Add(this.tabInDatabase);
			this.tabControlDataStorageType.Controls.Add(this.tabStorageRemoved);
			this.tabControlDataStorageType.Controls.Add(this.tabSftp);
			this.tabControlDataStorageType.Location = new System.Drawing.Point(8, 99);
			this.tabControlDataStorageType.Name = "tabControlDataStorageType";
			this.tabControlDataStorageType.Size = new System.Drawing.Size(643, 274);
			this.tabControlDataStorageType.TabIndex = 97;
			this.tabControlDataStorageType.TabStop = false;
			// 
			// tabAtoZ
			// 
			this.tabAtoZ.Controls.Add(this.butBrowseLocal);
			this.tabAtoZ.Controls.Add(this.labelPathSameForAll);
			this.tabAtoZ.Controls.Add(this.butBrowseServer);
			this.tabAtoZ.Controls.Add(this.butBrowseDoc);
			this.tabAtoZ.Controls.Add(this.labelServerPath);
			this.tabAtoZ.Controls.Add(this.textDocPath);
			this.tabAtoZ.Controls.Add(this.textServerPath);
			this.tabAtoZ.Controls.Add(this.checkMultiplePaths);
			this.tabAtoZ.Controls.Add(this.labelLocalPath);
			this.tabAtoZ.Controls.Add(this.textLocalPath);
			this.tabAtoZ.Location = new System.Drawing.Point(2, 21);
			this.tabAtoZ.Name = "tabAtoZ";
			this.tabAtoZ.Padding = new System.Windows.Forms.Padding(3);
			this.tabAtoZ.Size = new System.Drawing.Size(639, 251);
			this.tabAtoZ.TabIndex = 0;
			this.tabAtoZ.Text = "AtoZ";
			// 
			// butBrowseLocal
			// 
			this.butBrowseLocal.Location = new System.Drawing.Point(555, 220);
			this.butBrowseLocal.Name = "butBrowseLocal";
			this.butBrowseLocal.Size = new System.Drawing.Size(76, 23);
			this.butBrowseLocal.TabIndex = 103;
			this.butBrowseLocal.Text = "Browse";
			this.butBrowseLocal.Click += new System.EventHandler(this.butBrowseLocal_Click);
			// 
			// butBrowseServer
			// 
			this.butBrowseServer.Location = new System.Drawing.Point(555, 169);
			this.butBrowseServer.Name = "butBrowseServer";
			this.butBrowseServer.Size = new System.Drawing.Size(76, 23);
			this.butBrowseServer.TabIndex = 106;
			this.butBrowseServer.Text = "Browse";
			this.butBrowseServer.Click += new System.EventHandler(this.butBrowseServer_Click);
			// 
			// labelServerPath
			// 
			this.labelServerPath.Location = new System.Drawing.Point(8, 149);
			this.labelServerPath.Name = "labelServerPath";
			this.labelServerPath.Size = new System.Drawing.Size(623, 18);
			this.labelServerPath.TabIndex = 107;
			this.labelServerPath.Text = "Path override for this server.  Usually leave blank.";
			this.labelServerPath.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// textServerPath
			// 
			this.textServerPath.Location = new System.Drawing.Point(8, 169);
			this.textServerPath.Name = "textServerPath";
			this.textServerPath.Size = new System.Drawing.Size(541, 23);
			this.textServerPath.TabIndex = 105;
			// 
			// labelLocalPath
			// 
			this.labelLocalPath.Location = new System.Drawing.Point(8, 200);
			this.labelLocalPath.Name = "labelLocalPath";
			this.labelLocalPath.Size = new System.Drawing.Size(623, 18);
			this.labelLocalPath.TabIndex = 104;
			this.labelLocalPath.Text = "Path override for this computer.  Usually leave blank.";
			this.labelLocalPath.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// textLocalPath
			// 
			this.textLocalPath.Location = new System.Drawing.Point(8, 220);
			this.textLocalPath.Name = "textLocalPath";
			this.textLocalPath.Size = new System.Drawing.Size(541, 23);
			this.textLocalPath.TabIndex = 102;
			// 
			// tabInDatabase
			// 
			this.tabInDatabase.Controls.Add(this.label2);
			this.tabInDatabase.Location = new System.Drawing.Point(2, 21);
			this.tabInDatabase.Name = "tabInDatabase";
			this.tabInDatabase.Padding = new System.Windows.Forms.Padding(3);
			this.tabInDatabase.Size = new System.Drawing.Size(639, 251);
			this.tabInDatabase.TabIndex = 1;
			this.tabInDatabase.Text = "Database";
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(8, 8);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(623, 235);
			this.label2.TabIndex = 97;
			this.label2.Text = resources.GetString("label2.Text");
			// 
			// tabStorageRemoved
			// 
			this.tabStorageRemoved.Controls.Add(this.labelStorageRemoved);
			this.tabStorageRemoved.Location = new System.Drawing.Point(2, 21);
			this.tabStorageRemoved.Name = "tabStorageRemoved";
			this.tabStorageRemoved.Padding = new System.Windows.Forms.Padding(3);
			this.tabStorageRemoved.Size = new System.Drawing.Size(639, 251);
			this.tabStorageRemoved.TabIndex = 2;
			this.tabStorageRemoved.Text = "Removed";
			// 
			// labelStorageRemoved
			// 
			this.labelStorageRemoved.Location = new System.Drawing.Point(8, 8);
			this.labelStorageRemoved.Name = "labelStorageRemoved";
			this.labelStorageRemoved.Size = new System.Drawing.Size(623, 235);
			this.labelStorageRemoved.TabIndex = 93;
			this.labelStorageRemoved.Text = "The A to Z storage type saved in this database is no longer supported.";
			// 
			// tabSftp
			// 
			this.tabSftp.Controls.Add(this.label11);
			this.tabSftp.Controls.Add(this.butSftpClear);
			this.tabSftp.Controls.Add(this.butSshHostKeys);
			this.tabSftp.Controls.Add(this.label10);
			this.tabSftp.Controls.Add(this.label9);
			this.tabSftp.Controls.Add(this.textSftpPassword);
			this.tabSftp.Controls.Add(this.label8);
			this.tabSftp.Controls.Add(this.textSftpUsername);
			this.tabSftp.Controls.Add(this.label6);
			this.tabSftp.Controls.Add(this.textSftpAtoZ);
			this.tabSftp.Controls.Add(this.label7);
			this.tabSftp.Controls.Add(this.textSftpHostname);
			this.tabSftp.Location = new System.Drawing.Point(2, 21);
			this.tabSftp.Name = "tabSftp";
			this.tabSftp.Size = new System.Drawing.Size(639, 251);
			this.tabSftp.TabIndex = 3;
			this.tabSftp.Text = "SFTP";
			// 
			// label11
			// 
			this.label11.Location = new System.Drawing.Point(8, 29);
			this.label11.Name = "label11";
			this.label11.Size = new System.Drawing.Size(623, 18);
			this.label11.TabIndex = 137;
			this.label11.Text = "Any subfolders defined in the AtoZ Path must be separated with the forward slash " +
    "\" / \" character.";
			this.label11.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// butSftpClear
			// 
			this.butSftpClear.Location = new System.Drawing.Point(388, 136);
			this.butSftpClear.Name = "butSftpClear";
			this.butSftpClear.Size = new System.Drawing.Size(56, 23);
			this.butSftpClear.TabIndex = 97;
			this.butSftpClear.Text = "Clear";
			this.butSftpClear.Click += new System.EventHandler(this.butSftpClear_Click);
			//
			// butSshHostKeys
			//
			this.butSshHostKeys.Location = new System.Drawing.Point(82, 163);
			this.butSshHostKeys.Name = "butSshHostKeys";
			this.butSshHostKeys.Size = new System.Drawing.Size(134, 23);
			this.butSshHostKeys.TabIndex = 98;
			this.butSshHostKeys.Text = "SSH Host Keys";
			this.butSshHostKeys.Click += new System.EventHandler(this.butSshHostKeys_Click);
			// 
			// label10
			// 
			this.label10.Location = new System.Drawing.Point(8, 8);
			this.label10.Name = "label10";
			this.label10.Size = new System.Drawing.Size(623, 17);
			this.label10.TabIndex = 136;
			this.label10.Text = "Store images on a server via SSH File Transfer Protocol (SFTP). ";
			this.label10.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// label9
			// 
			this.label9.Location = new System.Drawing.Point(8, 136);
			this.label9.Name = "label9";
			this.label9.Size = new System.Drawing.Size(68, 23);
			this.label9.TabIndex = 135;
			this.label9.Text = "Password";
			this.label9.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textSftpPassword
			// 
			this.textSftpPassword.Location = new System.Drawing.Point(82, 136);
			this.textSftpPassword.Name = "textSftpPassword";
			this.textSftpPassword.Size = new System.Drawing.Size(300, 23);
			this.textSftpPassword.TabIndex = 134;
			// 
			// label8
			// 
			this.label8.Location = new System.Drawing.Point(8, 109);
			this.label8.Name = "label8";
			this.label8.Size = new System.Drawing.Size(68, 23);
			this.label8.TabIndex = 133;
			this.label8.Text = "Username";
			this.label8.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textSftpUsername
			// 
			this.textSftpUsername.Location = new System.Drawing.Point(82, 109);
			this.textSftpUsername.Name = "textSftpUsername";
			this.textSftpUsername.Size = new System.Drawing.Size(300, 23);
			this.textSftpUsername.TabIndex = 132;
			// 
			// label6
			// 
			this.label6.Location = new System.Drawing.Point(8, 55);
			this.label6.Name = "label6";
			this.label6.Size = new System.Drawing.Size(68, 23);
			this.label6.TabIndex = 131;
			this.label6.Text = "AtoZ Path";
			this.label6.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textSftpAtoZ
			// 
			this.textSftpAtoZ.Location = new System.Drawing.Point(82, 55);
			this.textSftpAtoZ.Name = "textSftpAtoZ";
			this.textSftpAtoZ.Size = new System.Drawing.Size(300, 23);
			this.textSftpAtoZ.TabIndex = 128;
			// 
			// label7
			// 
			this.label7.Location = new System.Drawing.Point(8, 82);
			this.label7.Name = "label7";
			this.label7.Size = new System.Drawing.Size(68, 23);
			this.label7.TabIndex = 129;
			this.label7.Text = "Hostname";
			this.label7.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textSftpHostname
			// 
			this.textSftpHostname.Location = new System.Drawing.Point(82, 82);
			this.textSftpHostname.Name = "textSftpHostname";
			this.textSftpHostname.Size = new System.Drawing.Size(300, 23);
			this.textSftpHostname.TabIndex = 130;
			// 
			// radioDatabaseStorage
			// 
			this.radioDatabaseStorage.Location = new System.Drawing.Point(8, 47);
			this.radioDatabaseStorage.Name = "radioDatabaseStorage";
			this.radioDatabaseStorage.Size = new System.Drawing.Size(475, 20);
			this.radioDatabaseStorage.TabIndex = 101;
			this.radioDatabaseStorage.Text = "Store images directly in database.  No AtoZ folder. (Some features will be unavai" +
    "lable)";
			this.radioDatabaseStorage.UseVisualStyleBackColor = true;
			this.radioDatabaseStorage.Click += new System.EventHandler(this.radioDatabaseStorage_Click);
			// 
			// radioUseFolder
			// 
			this.radioUseFolder.Checked = true;
			this.radioUseFolder.Location = new System.Drawing.Point(8, 23);
			this.radioUseFolder.Name = "radioUseFolder";
			this.radioUseFolder.Size = new System.Drawing.Size(330, 20);
			this.radioUseFolder.TabIndex = 0;
			this.radioUseFolder.TabStop = true;
			this.radioUseFolder.Text = "Store images and documents on a local or network folder.";
			this.radioUseFolder.UseVisualStyleBackColor = true;
			this.radioUseFolder.Click += new System.EventHandler(this.radioUseFolder_Click);
			// 
			// labelClaimAttachPath
			// 
			this.labelClaimAttachPath.Location = new System.Drawing.Point(8, 567);
			this.labelClaimAttachPath.Name = "labelClaimAttachPath";
			this.labelClaimAttachPath.Size = new System.Drawing.Size(208, 23);
			this.labelClaimAttachPath.TabIndex = 108;
			this.labelClaimAttachPath.Text = "Claim attachment export path";
			this.labelClaimAttachPath.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textClaimAttachPath
			// 
			this.textClaimAttachPath.Location = new System.Drawing.Point(222, 567);
			this.textClaimAttachPath.Name = "textClaimAttachPath";
			this.textClaimAttachPath.Size = new System.Drawing.Size(363, 23);
			this.textClaimAttachPath.TabIndex = 109;
			// 
			// butBrowseClaimAttachPath
			// 
			this.butBrowseClaimAttachPath.Location = new System.Drawing.Point(591, 567);
			this.butBrowseClaimAttachPath.Name = "butBrowseClaimAttachPath";
			this.butBrowseClaimAttachPath.Size = new System.Drawing.Size(76, 23);
			this.butBrowseClaimAttachPath.TabIndex = 110;
			this.butBrowseClaimAttachPath.Text = "Browse";
			this.butBrowseClaimAttachPath.Click += new System.EventHandler(this.butBrowseClaimAttachPath_Click);
			// 
			// labelDefaultImageImportFolder
			// 
			this.labelDefaultImageImportFolder.Location = new System.Drawing.Point(8, 594);
			this.labelDefaultImageImportFolder.Name = "labelDefaultImageImportFolder";
			this.labelDefaultImageImportFolder.Size = new System.Drawing.Size(208, 23);
			this.labelDefaultImageImportFolder.TabIndex = 111;
			this.labelDefaultImageImportFolder.Text = "Default import folder for images";
			this.labelDefaultImageImportFolder.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textDefaultImageImportFolder
			// 
			this.textDefaultImageImportFolder.Location = new System.Drawing.Point(222, 594);
			this.textDefaultImageImportFolder.Name = "textDefaultImageImportFolder";
			this.textDefaultImageImportFolder.Size = new System.Drawing.Size(363, 23);
			this.textDefaultImageImportFolder.TabIndex = 112;
			// 
			// butBrowseDefaultImageImportFolder
			// 
			this.butBrowseDefaultImageImportFolder.Location = new System.Drawing.Point(591, 594);
			this.butBrowseDefaultImageImportFolder.Name = "butBrowseDefaultImageImportFolder";
			this.butBrowseDefaultImageImportFolder.Size = new System.Drawing.Size(76, 23);
			this.butBrowseDefaultImageImportFolder.TabIndex = 113;
			this.butBrowseDefaultImageImportFolder.Text = "Browse";
			this.butBrowseDefaultImageImportFolder.Click += new System.EventHandler(this.butBrowseDefaultImageImportFolder_Click);
			// 
			// labelAutoImportFolder
			// 
			this.labelAutoImportFolder.Location = new System.Drawing.Point(8, 621);
			this.labelAutoImportFolder.Name = "labelAutoImportFolder";
			this.labelAutoImportFolder.Size = new System.Drawing.Size(208, 23);
			this.labelAutoImportFolder.TabIndex = 114;
			this.labelAutoImportFolder.Text = "Default folder for automatic import";
			this.labelAutoImportFolder.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textAutoImportFolder
			// 
			this.textAutoImportFolder.Location = new System.Drawing.Point(222, 621);
			this.textAutoImportFolder.Name = "textAutoImportFolder";
			this.textAutoImportFolder.Size = new System.Drawing.Size(363, 23);
			this.textAutoImportFolder.TabIndex = 115;
			// 
			// butBrowseAutoImportFolder
			// 
			this.butBrowseAutoImportFolder.Location = new System.Drawing.Point(591, 621);
			this.butBrowseAutoImportFolder.Name = "butBrowseAutoImportFolder";
			this.butBrowseAutoImportFolder.Size = new System.Drawing.Size(76, 23);
			this.butBrowseAutoImportFolder.TabIndex = 116;
			this.butBrowseAutoImportFolder.Text = "Browse";
			this.butBrowseAutoImportFolder.Click += new System.EventHandler(this.butBrowseAutoImportFolder_Click);
			// 
			// labelCrashFolder
			// 
			this.labelCrashFolder.Location = new System.Drawing.Point(8, 648);
			this.labelCrashFolder.Name = "labelCrashFolder";
			this.labelCrashFolder.Size = new System.Drawing.Size(208, 23);
			this.labelCrashFolder.TabIndex = 117;
			this.labelCrashFolder.Text = "Folder for crash reports";
			this.labelCrashFolder.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textCrashFolder
			// 
			this.textCrashFolder.Location = new System.Drawing.Point(222, 648);
			this.textCrashFolder.Name = "textCrashFolder";
			this.textCrashFolder.Size = new System.Drawing.Size(363, 23);
			this.textCrashFolder.TabIndex = 118;
			// 
			// butBrowseCrashFolder
			// 
			this.butBrowseCrashFolder.Location = new System.Drawing.Point(591, 648);
			this.butBrowseCrashFolder.Name = "butBrowseCrashFolder";
			this.butBrowseCrashFolder.Size = new System.Drawing.Size(76, 23);
			this.butBrowseCrashFolder.TabIndex = 119;
			this.butBrowseCrashFolder.Text = "Browse";
			this.butBrowseCrashFolder.Click += new System.EventHandler(this.butBrowseCrashFolder_Click);
			// 
			// labelCrashFolderNote
			// 
			this.labelCrashFolderNote.Location = new System.Drawing.Point(8, 675);
			this.labelCrashFolderNote.Name = "labelCrashFolderNote";
			this.labelCrashFolderNote.Size = new System.Drawing.Size(659, 34);
			this.labelCrashFolderNote.TabIndex = 120;
			this.labelCrashFolderNote.Text = "Every computer also puts a copy of its crash reports here; blank for none. A copy has numbers and names of program parts, no patient names. Everybody who may open the folder can read it.";
			// 
			// FormPath
			// 
			this.AcceptButton = this.butOK;
			this.ClientSize = new System.Drawing.Size(675, 753);
			this.Controls.Add(this.labelCrashFolderNote);
			this.Controls.Add(this.butBrowseCrashFolder);
			this.Controls.Add(this.textCrashFolder);
			this.Controls.Add(this.labelCrashFolder);
			this.Controls.Add(this.butBrowseAutoImportFolder);
			this.Controls.Add(this.textAutoImportFolder);
			this.Controls.Add(this.labelAutoImportFolder);
			this.Controls.Add(this.butBrowseDefaultImageImportFolder);
			this.Controls.Add(this.textDefaultImageImportFolder);
			this.Controls.Add(this.labelDefaultImageImportFolder);
			this.Controls.Add(this.butBrowseClaimAttachPath);
			this.Controls.Add(this.textClaimAttachPath);
			this.Controls.Add(this.labelClaimAttachPath);
			this.Controls.Add(this.groupbox1);
			this.Controls.Add(this.butBrowseLetter);
			this.Controls.Add(this.butBrowseExport);
			this.Controls.Add(this.label3);
			this.Controls.Add(this.textLetterMergePath);
			this.Controls.Add(this.label1);
			this.Controls.Add(this.textExportPath);
			this.Controls.Add(this.butOK);
			this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormPath";
			this.Text = "Edit Paths";
			this.Closing += new System.ComponentModel.CancelEventHandler(this.FormPath_Closing);
			this.Load += new System.EventHandler(this.FormPath_Load);
			this.groupbox1.ResumeLayout(false);
			this.tabControlDataStorageType.ResumeLayout(false);
			this.tabAtoZ.ResumeLayout(false);
			this.tabAtoZ.PerformLayout();
			this.tabInDatabase.ResumeLayout(false);
			this.tabStorageRemoved.ResumeLayout(false);
			this.tabSftp.ResumeLayout(false);
			this.tabSftp.PerformLayout();
			this.ResumeLayout(false);
			this.PerformLayout();

		}
		#endregion

		private OpenPmsDental.UI.Button butOK;
		private System.Windows.Forms.TextBox textExportPath;
		private System.Windows.Forms.TextBox textDocPath;
		private OpenPmsDental.UI.Button butBrowseExport;
		private OpenPmsDental.UI.Button butBrowseDoc;
		private System.Windows.Forms.Label label1;
		private System.Windows.Forms.Label labelPathSameForAll;
		private System.Windows.Forms.Label label3;
		private OpenPmsDental.UI.Button butBrowseLetter;
		private System.Windows.Forms.TextBox textLetterMergePath;
		private OpenPmsDental.UI.CheckBox checkMultiplePaths;
		private RadioButton radioDatabaseStorage;
		private RadioButton radioUseFolder;
		private Label labelLocalPath;
		private TextBox textLocalPath;
		private OpenPmsDental.UI.Button butBrowseLocal;
		private OpenPmsDental.UI.Button butBrowseServer;
		private Label labelServerPath;
		private TextBox textServerPath;
		private OpenPmsDental.UI.GroupBox groupbox1;
		private OpenPmsDental.UI.TabControl tabControlDataStorageType;
		private OpenPmsDental.UI.TabPage tabAtoZ;
		private OpenPmsDental.UI.TabPage tabInDatabase;
		private OpenPmsDental.UI.TabPage tabStorageRemoved;
		private Label label2;
		private Label labelStorageRemoved;
		private RadioButton radioSftp;
		private OpenPmsDental.UI.TabPage tabSftp;
		private Label label6;
		private TextBox textSftpAtoZ;
		private Label label7;
		private TextBox textSftpHostname;
		private Label label9;
		private TextBox textSftpPassword;
		private Label label8;
		private TextBox textSftpUsername;
		private Label label10;
		private UI.Button butSftpClear;
		private UI.Button butSshHostKeys;
		private Label label11;
		private FolderBrowserDialog folderBrowserDialog;
		private System.Windows.Forms.Label labelClaimAttachPath;
		private System.Windows.Forms.TextBox textClaimAttachPath;
		private UI.Button butBrowseClaimAttachPath;
		private System.Windows.Forms.Label labelDefaultImageImportFolder;
		private System.Windows.Forms.TextBox textDefaultImageImportFolder;
		private UI.Button butBrowseDefaultImageImportFolder;
		private System.Windows.Forms.Label labelAutoImportFolder;
		private System.Windows.Forms.TextBox textAutoImportFolder;
		private UI.Button butBrowseAutoImportFolder;
		private System.Windows.Forms.Label labelCrashFolder;
		private System.Windows.Forms.TextBox textCrashFolder;
		private UI.Button butBrowseCrashFolder;
		private System.Windows.Forms.Label labelCrashFolderNote;
	}
}
