using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormElectIDs {
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		protected override void Dispose( bool disposing )	{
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
			this.gridElectIDs = new OpenPmsDental.UI.GridOD();
			this.butOK = new OpenPmsDental.UI.Button();
			this.butAdd = new OpenPmsDental.UI.Button();
			this.labelCommBridge = new System.Windows.Forms.Label();
			this.comboCommBridge = new OpenPmsDental.UI.ComboBox();
			this.labelOtherClearinghouses = new System.Windows.Forms.Label();
			this.butClearinghousePayers = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			// 
			// gridElectIDs
			// 
			this.gridElectIDs.AllowSelection = false;
			this.gridElectIDs.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridElectIDs.Location = new System.Drawing.Point(8, 75);
			this.gridElectIDs.Name = "gridElectIDs";
			this.gridElectIDs.Size = new System.Drawing.Size(900, 600);
			this.gridElectIDs.TabIndex = 140;
			this.gridElectIDs.TranslationName = "TableApptProcs";
			this.gridElectIDs.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridElectIDs_CellDoubleClick);
			this.gridElectIDs.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridElectIDs_CellClick);
			// 
			// butOK
			// 
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Location = new System.Drawing.Point(833, 698);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(75, 25);
			this.butOK.TabIndex = 1;
			this.butOK.Text = "&OK";
			this.butOK.Click += new System.EventHandler(this.butOK_Click);
			// 
			// butAdd
			// 
			this.butAdd.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butAdd.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butAdd.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butAdd.Location = new System.Drawing.Point(8, 698);
			this.butAdd.Name = "butAdd";
			this.butAdd.Size = new System.Drawing.Size(75, 25);
			this.butAdd.TabIndex = 141;
			this.butAdd.Text = "&Add";
			this.butAdd.Click += new System.EventHandler(this.butAdd_Click);
			// 
			// labelCommBridge
			// 
			this.labelCommBridge.Location = new System.Drawing.Point(8, 8);
			this.labelCommBridge.Name = "labelCommBridge";
			this.labelCommBridge.Size = new System.Drawing.Size(84, 23);
			this.labelCommBridge.TabIndex = 280;
			this.labelCommBridge.Text = "CommBridge";
			this.labelCommBridge.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboCommBridge
			// 
			this.comboCommBridge.Location = new System.Drawing.Point(98, 8);
			this.comboCommBridge.Name = "comboCommBridge";
			this.comboCommBridge.Size = new System.Drawing.Size(160, 23);
			this.comboCommBridge.TabIndex = 279;
			this.comboCommBridge.SelectionChangeCommitted += new System.EventHandler(this.comboCommBridge_SelectionChangeCommitted);
			// 
			// labelOtherClearinghouses
			// 
			this.labelOtherClearinghouses.Location = new System.Drawing.Point(8, 35);
			this.labelOtherClearinghouses.Name = "labelOtherClearinghouses";
			this.labelOtherClearinghouses.Size = new System.Drawing.Size(764, 32);
			this.labelOtherClearinghouses.TabIndex = 281;
			this.labelOtherClearinghouses.Text = "Claims go through the OpenPMS API: carriers pick their payer from Clearinghouse Payers. This list is for other clearinghouses.";
			this.labelOtherClearinghouses.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butClearinghousePayers
			// 
			this.butClearinghousePayers.Location = new System.Drawing.Point(778, 39);
			this.butClearinghousePayers.Name = "butClearinghousePayers";
			this.butClearinghousePayers.Size = new System.Drawing.Size(130, 24);
			this.butClearinghousePayers.TabIndex = 282;
			this.butClearinghousePayers.Text = "Clearinghouse Payers";
			this.butClearinghousePayers.Click += new System.EventHandler(this.butClearinghousePayers_Click);
			// 
			// FormElectIDs
			// 
			this.ClientSize = new System.Drawing.Size(916, 731);
			this.Controls.Add(this.butClearinghousePayers);
			this.Controls.Add(this.labelOtherClearinghouses);
			this.Controls.Add(this.labelCommBridge);
			this.Controls.Add(this.comboCommBridge);
			this.Controls.Add(this.butOK);
			this.Controls.Add(this.butAdd);
			this.Controls.Add(this.gridElectIDs);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormElectIDs";
			this.ShowInTaskbar = false;
			this.Text = "Electronic Payer ID\'s";
			this.Load += new System.EventHandler(this.FormElectIDs_Load);
			this.ResumeLayout(false);

		}
		#endregion
		private OpenPmsDental.UI.Button butOK;
		private UI.GridOD gridElectIDs;
		private UI.Button butAdd;
		private Label labelCommBridge;
		private UI.ComboBox comboCommBridge;
		private Label labelOtherClearinghouses;
		private UI.Button butClearinghousePayers;
	}
}
