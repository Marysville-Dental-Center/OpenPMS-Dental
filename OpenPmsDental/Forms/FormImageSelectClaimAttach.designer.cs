using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormImageSelectClaimAttach {
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		protected override void Dispose( bool disposing )
		{
			if( disposing )
			{
				if(components != null)
				{
					components.Dispose();
				}
			}
			base.Dispose( disposing );
		}

		#region Windows Form Designer generated code
		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent()
		{
			this.components = new System.ComponentModel.Container();
			this.butOK = new OpenPmsDental.UI.Button();
			this.thumbnailPicker = new OpenPmsDental.UI.ThumbnailPicker();
			this.pictureBoxPreview = new System.Windows.Forms.PictureBox();
			this.labelHint = new System.Windows.Forms.Label();
			this.labelPasteImage = new System.Windows.Forms.Label();
			this.butPasteImage = new OpenPmsDental.UI.Button();
			this.butSnipTool = new OpenPmsDental.UI.Button();
			this.butImport = new OpenPmsDental.UI.Button();
			this.timerMonitorClipboard = new System.Windows.Forms.Timer(this.components);
			this.timerKillSnipToolProcesses = new System.Windows.Forms.Timer(this.components);
			((System.ComponentModel.ISupportInitialize)(this.pictureBoxPreview)).BeginInit();
			this.SuspendLayout();
			// 
			// butOK
			// 
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Location = new System.Drawing.Point(904, 606);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(96, 26);
			this.butOK.TabIndex = 1;
			this.butOK.Text = "&Attach";
			this.butOK.Click += new System.EventHandler(this.butOK_Click);
			// 
			// thumbnailPicker
			// 
			this.thumbnailPicker.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.thumbnailPicker.Location = new System.Drawing.Point(8, 8);
			this.thumbnailPicker.Name = "thumbnailPicker";
			this.thumbnailPicker.Size = new System.Drawing.Size(592, 586);
			this.thumbnailPicker.TabIndex = 0;
			this.thumbnailPicker.SelectionChanged += new System.EventHandler(this.thumbnailPicker_SelectionChanged);
			this.thumbnailPicker.TilesActivated += new System.EventHandler(this.thumbnailPicker_TilesActivated);
			// 
			// pictureBoxPreview
			// 
			this.pictureBoxPreview.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.pictureBoxPreview.Location = new System.Drawing.Point(608, 8);
			this.pictureBoxPreview.Name = "pictureBoxPreview";
			this.pictureBoxPreview.Size = new System.Drawing.Size(288, 586);
			this.pictureBoxPreview.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pictureBoxPreview.TabIndex = 21;
			this.pictureBoxPreview.TabStop = false;
			// 
			// labelHint
			// 
			this.labelHint.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelHint.Location = new System.Drawing.Point(8, 606);
			this.labelHint.Name = "labelHint";
			this.labelHint.Size = new System.Drawing.Size(592, 26);
			this.labelHint.TabIndex = 22;
			this.labelHint.Text = "Click a picture to select it, Ctrl or Shift for several. Double-click or Attach to attach.";
			this.labelHint.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelPasteImage
			// 
			this.labelPasteImage.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelPasteImage.Location = new System.Drawing.Point(904, 92);
			this.labelPasteImage.Name = "labelPasteImage";
			this.labelPasteImage.Size = new System.Drawing.Size(96, 18);
			this.labelPasteImage.TabIndex = 20;
			this.labelPasteImage.Text = "(from clipboard)";
			this.labelPasteImage.TextAlign = System.Drawing.ContentAlignment.TopCenter;
			// 
			// butPasteImage
			// 
			this.butPasteImage.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butPasteImage.Location = new System.Drawing.Point(904, 64);
			this.butPasteImage.Name = "butPasteImage";
			this.butPasteImage.Size = new System.Drawing.Size(96, 24);
			this.butPasteImage.TabIndex = 19;
			this.butPasteImage.Text = "Paste Image";
			this.butPasteImage.UseVisualStyleBackColor = true;
			this.butPasteImage.Click += new System.EventHandler(this.butPasteImage_Click);
			// 
			// butSnipTool
			// 
			this.butSnipTool.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butSnipTool.Location = new System.Drawing.Point(904, 36);
			this.butSnipTool.Name = "butSnipTool";
			this.butSnipTool.Size = new System.Drawing.Size(96, 24);
			this.butSnipTool.TabIndex = 17;
			this.butSnipTool.Text = "Snipping Tool";
			this.butSnipTool.UseVisualStyleBackColor = true;
			this.butSnipTool.Click += new System.EventHandler(this.butSnipTool_Click);
			// 
			// butImport
			// 
			this.butImport.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butImport.Location = new System.Drawing.Point(904, 8);
			this.butImport.Name = "butImport";
			this.butImport.Size = new System.Drawing.Size(96, 24);
			this.butImport.TabIndex = 18;
			this.butImport.Text = "Import";
			this.butImport.UseVisualStyleBackColor = true;
			this.butImport.Click += new System.EventHandler(this.butImport_Click);
			// 
			// timerMonitorClipboard
			// 
			this.timerMonitorClipboard.Interval = 250;
			this.timerMonitorClipboard.Tick += new System.EventHandler(this.timerMonitorClipboard_Tick);
			// 
			// timerKillSnipToolProcesses
			// 
			this.timerKillSnipToolProcesses.Tick += new System.EventHandler(this.timerKillSnipToolProcesses_Tick);
			// 
			// FormImageSelectClaimAttach
			// 
			this.ClientSize = new System.Drawing.Size(1008, 640);
			this.Controls.Add(this.labelHint);
			this.Controls.Add(this.pictureBoxPreview);
			this.Controls.Add(this.labelPasteImage);
			this.Controls.Add(this.butPasteImage);
			this.Controls.Add(this.butSnipTool);
			this.Controls.Add(this.butImport);
			this.Controls.Add(this.butOK);
			this.Controls.Add(this.thumbnailPicker);
			this.Name = "FormImageSelectClaimAttach";
			this.ShowInTaskbar = false;
			this.Text = "Attach Images";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormImageSelectClaimAttach_FormClosing);
			this.Load += new System.EventHandler(this.FormImageSelect_Load);
			((System.ComponentModel.ISupportInitialize)(this.pictureBoxPreview)).EndInit();
			this.ResumeLayout(false);

		}
		#endregion
		private OpenPmsDental.UI.Button butOK;
		private OpenPmsDental.UI.ThumbnailPicker thumbnailPicker;
		private System.Windows.Forms.PictureBox pictureBoxPreview;
		private Label labelHint;
		private Label labelPasteImage;
		private UI.Button butPasteImage;
		private UI.Button butSnipTool;
		private UI.Button butImport;
		private System.Windows.Forms.Timer timerMonitorClipboard;
		private System.Windows.Forms.Timer timerKillSnipToolProcesses;
	}
}
