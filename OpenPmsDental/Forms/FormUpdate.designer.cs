namespace OpenPmsDental {
	partial class FormUpdate {
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose(bool disposing) {
			if(disposing && (components != null)) {
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code
		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent() {
			this.labelThisComputer = new System.Windows.Forms.Label();
			this.labelThisComputerValue = new System.Windows.Forms.Label();
			this.labelPublished = new System.Windows.Forms.Label();
			this.labelPublishedValue = new System.Windows.Forms.Label();
			this.labelUpdateServer = new System.Windows.Forms.Label();
			this.labelUpdateServerValue = new System.Windows.Forms.Label();
			this.labelUpdatesHere = new System.Windows.Forms.Label();
			this.labelUpdatesHereValue = new System.Windows.Forms.Label();
			this.butTrust = new OpenPmsDental.UI.Button();
			this.labelState = new System.Windows.Forms.Label();
			this.butAction = new OpenPmsDental.UI.Button();
			this.butShowUpdateHistory = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			this.menuMain = new OpenPmsDental.UI.MenuOD();
			this.SuspendLayout();
			//
			// labelThisComputer
			//
			this.labelThisComputer.Location = new System.Drawing.Point(8, 32);
			this.labelThisComputer.Name = "labelThisComputer";
			this.labelThisComputer.Size = new System.Drawing.Size(140, 23);
			this.labelThisComputer.TabIndex = 0;
			this.labelThisComputer.Text = "This computer";
			this.labelThisComputer.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// labelThisComputerValue
			//
			this.labelThisComputerValue.Location = new System.Drawing.Point(154, 32);
			this.labelThisComputerValue.Name = "labelThisComputerValue";
			this.labelThisComputerValue.Size = new System.Drawing.Size(658, 23);
			this.labelThisComputerValue.TabIndex = 1;
			this.labelThisComputerValue.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelPublished
			//
			this.labelPublished.Location = new System.Drawing.Point(8, 63);
			this.labelPublished.Name = "labelPublished";
			this.labelPublished.Size = new System.Drawing.Size(140, 36);
			this.labelPublished.TabIndex = 2;
			this.labelPublished.Text = "Published";
			this.labelPublished.TextAlign = System.Drawing.ContentAlignment.TopRight;
			//
			// labelPublishedValue
			//
			this.labelPublishedValue.Location = new System.Drawing.Point(154, 63);
			this.labelPublishedValue.Name = "labelPublishedValue";
			this.labelPublishedValue.Size = new System.Drawing.Size(658, 36);
			this.labelPublishedValue.TabIndex = 3;
			this.labelPublishedValue.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			//
			// labelUpdateServer
			//
			this.labelUpdateServer.Location = new System.Drawing.Point(8, 103);
			this.labelUpdateServer.Name = "labelUpdateServer";
			this.labelUpdateServer.Size = new System.Drawing.Size(140, 23);
			this.labelUpdateServer.TabIndex = 4;
			this.labelUpdateServer.Text = "Update server";
			this.labelUpdateServer.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// labelUpdateServerValue
			//
			this.labelUpdateServerValue.Location = new System.Drawing.Point(154, 103);
			this.labelUpdateServerValue.Name = "labelUpdateServerValue";
			this.labelUpdateServerValue.Size = new System.Drawing.Size(658, 23);
			this.labelUpdateServerValue.TabIndex = 5;
			this.labelUpdateServerValue.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelUpdatesHere
			//
			this.labelUpdatesHere.Location = new System.Drawing.Point(8, 130);
			this.labelUpdatesHere.Name = "labelUpdatesHere";
			this.labelUpdatesHere.Size = new System.Drawing.Size(140, 23);
			this.labelUpdatesHere.TabIndex = 11;
			this.labelUpdatesHere.Text = "Updates here";
			this.labelUpdatesHere.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// labelUpdatesHereValue
			//
			this.labelUpdatesHereValue.Location = new System.Drawing.Point(154, 130);
			this.labelUpdatesHereValue.Name = "labelUpdatesHereValue";
			this.labelUpdatesHereValue.Size = new System.Drawing.Size(520, 23);
			this.labelUpdatesHereValue.TabIndex = 12;
			this.labelUpdatesHereValue.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butTrust
			//
			this.butTrust.Location = new System.Drawing.Point(680, 130);
			this.butTrust.Name = "butTrust";
			this.butTrust.Size = new System.Drawing.Size(132, 23);
			this.butTrust.TabIndex = 13;
			this.butTrust.Text = "Trust Release Key";
			this.butTrust.Visible = false;
			this.butTrust.Click += new System.EventHandler(this.butTrust_Click);
			//
			// labelState
			//
			this.labelState.Location = new System.Drawing.Point(8, 157);
			this.labelState.Name = "labelState";
			this.labelState.Size = new System.Drawing.Size(804, 46);
			this.labelState.TabIndex = 6;
			//
			// butAction
			//
			this.butAction.Location = new System.Drawing.Point(8, 215);
			this.butAction.Name = "butAction";
			this.butAction.Size = new System.Drawing.Size(132, 23);
			this.butAction.TabIndex = 7;
			this.butAction.Text = "Update";
			this.butAction.Click += new System.EventHandler(this.butAction_Click);
			//
			// butShowUpdateHistory
			//
			this.butShowUpdateHistory.Location = new System.Drawing.Point(599, 215);
			this.butShowUpdateHistory.Name = "butShowUpdateHistory";
			this.butShowUpdateHistory.Size = new System.Drawing.Size(132, 23);
			this.butShowUpdateHistory.TabIndex = 8;
			this.butShowUpdateHistory.Text = "Update History";
			this.butShowUpdateHistory.Click += new System.EventHandler(this.butShowUpdateHistory_Click);
			//
			// butClose
			//
			this.butClose.Location = new System.Drawing.Point(737, 215);
			this.butClose.Name = "butClose";
			this.butClose.Size = new System.Drawing.Size(75, 23);
			this.butClose.TabIndex = 9;
			this.butClose.Text = "Close";
			this.butClose.Click += new System.EventHandler(this.butClose_Click);
			//
			// menuMain
			//
			this.menuMain.Dock = System.Windows.Forms.DockStyle.Top;
			this.menuMain.Location = new System.Drawing.Point(0, 0);
			this.menuMain.Name = "menuMain";
			this.menuMain.Size = new System.Drawing.Size(820, 24);
			this.menuMain.TabIndex = 10;
			//
			// FormUpdate
			//
			this.ClientSize = new System.Drawing.Size(820, 246);
			this.Controls.Add(this.butClose);
			this.Controls.Add(this.butShowUpdateHistory);
			this.Controls.Add(this.butAction);
			this.Controls.Add(this.labelState);
			this.Controls.Add(this.butTrust);
			this.Controls.Add(this.labelUpdatesHereValue);
			this.Controls.Add(this.labelUpdatesHere);
			this.Controls.Add(this.labelUpdateServerValue);
			this.Controls.Add(this.labelUpdateServer);
			this.Controls.Add(this.labelPublishedValue);
			this.Controls.Add(this.labelPublished);
			this.Controls.Add(this.labelThisComputerValue);
			this.Controls.Add(this.labelThisComputer);
			this.Controls.Add(this.menuMain);
			this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormUpdate";
			this.Text = "Update";
			this.Load += new System.EventHandler(this.FormUpdate_Load);
			this.ResumeLayout(false);

		}
		#endregion
		private System.Windows.Forms.Label labelThisComputer;
		private System.Windows.Forms.Label labelThisComputerValue;
		private System.Windows.Forms.Label labelPublished;
		private System.Windows.Forms.Label labelPublishedValue;
		private System.Windows.Forms.Label labelUpdateServer;
		private System.Windows.Forms.Label labelUpdateServerValue;
		private System.Windows.Forms.Label labelUpdatesHere;
		private System.Windows.Forms.Label labelUpdatesHereValue;
		private OpenPmsDental.UI.Button butTrust;
		private System.Windows.Forms.Label labelState;
		private OpenPmsDental.UI.Button butAction;
		private OpenPmsDental.UI.Button butShowUpdateHistory;
		private OpenPmsDental.UI.Button butClose;
		private UI.MenuOD menuMain;
	}
}
