
namespace OpenPmsDental {
	partial class UserControlChartProcedures {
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

		#region Component Designer generated code

		/// <summary> 
		/// Required method for Designer support - do not modify 
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent() {
			this.groupBoxProcedures = new OpenPmsDental.UI.GroupBox();
			this.checkProcProvChangesCp = new OpenPmsDental.UI.CheckBox();
			this.checkAllowSettingProcsComplete = new OpenPmsDental.UI.CheckBox();
			this.checkProcEditRequireAutoCode = new OpenPmsDental.UI.CheckBox();
			this.comboProcFeeUpdatePrompt = new OpenPmsDental.UI.ComboBox();
			this.checkClaimProcsAllowEstimatesOnCompl = new OpenPmsDental.UI.CheckBox();
			this.labelProcFeeUpdatePrompt = new System.Windows.Forms.Label();
			this.checkProcLockingIsAllowed = new OpenPmsDental.UI.CheckBox();
			this.groupProcNotes = new OpenPmsDental.UI.GroupBox();
			this.checkProcNoteSigsBlocked = new OpenPmsDental.UI.CheckBox();
			this.checkProcsPromptForAutoNote = new OpenPmsDental.UI.CheckBox();
			this.checkSignatureAllowDigital = new OpenPmsDental.UI.CheckBox();
			this.checkProcGroupNoteDoesAggregate = new OpenPmsDental.UI.CheckBox();
			this.checkNotesProviderSigOnly = new OpenPmsDental.UI.CheckBox();
			this.checkProcNoteConcurrencyMerge = new OpenPmsDental.UI.CheckBox();
			this.groupChartNotes = new OpenPmsDental.UI.GroupBox();
			this.checkDoubleClickEditsNote = new OpenPmsDental.UI.CheckBox();
			this.checkGroupNoteSecondSignature = new OpenPmsDental.UI.CheckBox();
			this.groupBoxProcedures.SuspendLayout();
			this.groupProcNotes.SuspendLayout();
			this.groupChartNotes.SuspendLayout();
			this.SuspendLayout();
			// 
			// groupBoxProcedures
			// 
			this.groupBoxProcedures.Controls.Add(this.comboProcFeeUpdatePrompt);
			this.groupBoxProcedures.Controls.Add(this.checkProcProvChangesCp);
			this.groupBoxProcedures.Controls.Add(this.checkAllowSettingProcsComplete);
			this.groupBoxProcedures.Controls.Add(this.checkProcEditRequireAutoCode);
			this.groupBoxProcedures.Controls.Add(this.checkClaimProcsAllowEstimatesOnCompl);
			this.groupBoxProcedures.Controls.Add(this.labelProcFeeUpdatePrompt);
			this.groupBoxProcedures.Controls.Add(this.checkProcLockingIsAllowed);
			this.groupBoxProcedures.Location = new System.Drawing.Point(8, 8);
			this.groupBoxProcedures.Name = "groupBoxProcedures";
			this.groupBoxProcedures.Size = new System.Drawing.Size(478, 174);
			this.groupBoxProcedures.TabIndex = 240;
			this.groupBoxProcedures.Text = "Procedures";
			// 
			// checkProcProvChangesCp
			// 
			this.checkProcProvChangesCp.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkProcProvChangesCp.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkProcProvChangesCp.Location = new System.Drawing.Point(8, 146);
			this.checkProcProvChangesCp.Name = "checkProcProvChangesCp";
			this.checkProcProvChangesCp.Size = new System.Drawing.Size(328, 20);
			this.checkProcProvChangesCp.TabIndex = 241;
			this.checkProcProvChangesCp.Text = "Changing treating provider updates Claim Proc provider";
			// 
			// checkAllowSettingProcsComplete
			// 
			this.checkAllowSettingProcsComplete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkAllowSettingProcsComplete.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAllowSettingProcsComplete.Location = new System.Drawing.Point(8, 23);
			this.checkAllowSettingProcsComplete.Name = "checkAllowSettingProcsComplete";
			this.checkAllowSettingProcsComplete.Size = new System.Drawing.Size(212, 20);
			this.checkAllowSettingProcsComplete.TabIndex = 75;
			this.checkAllowSettingProcsComplete.Text = "Allow setting procedures complete";
			// 
			// checkProcEditRequireAutoCode
			// 
			this.checkProcEditRequireAutoCode.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkProcEditRequireAutoCode.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkProcEditRequireAutoCode.Location = new System.Drawing.Point(8, 71);
			this.checkProcEditRequireAutoCode.Name = "checkProcEditRequireAutoCode";
			this.checkProcEditRequireAutoCode.Size = new System.Drawing.Size(224, 20);
			this.checkProcEditRequireAutoCode.TabIndex = 222;
			this.checkProcEditRequireAutoCode.Text = "Require use of suggested auto codes";
			// 
			// comboProcFeeUpdatePrompt
			// 
			this.comboProcFeeUpdatePrompt.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.comboProcFeeUpdatePrompt.Location = new System.Drawing.Point(204, 119);
			this.comboProcFeeUpdatePrompt.Name = "comboProcFeeUpdatePrompt";
			this.comboProcFeeUpdatePrompt.Size = new System.Drawing.Size(266, 23);
			this.comboProcFeeUpdatePrompt.TabIndex = 227;
			// 
			// checkClaimProcsAllowEstimatesOnCompl
			// 
			this.checkClaimProcsAllowEstimatesOnCompl.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkClaimProcsAllowEstimatesOnCompl.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimProcsAllowEstimatesOnCompl.Checked = true;
			this.checkClaimProcsAllowEstimatesOnCompl.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkClaimProcsAllowEstimatesOnCompl.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F);
			this.checkClaimProcsAllowEstimatesOnCompl.Location = new System.Drawing.Point(8, 95);
			this.checkClaimProcsAllowEstimatesOnCompl.Name = "checkClaimProcsAllowEstimatesOnCompl";
			this.checkClaimProcsAllowEstimatesOnCompl.Size = new System.Drawing.Size(389, 20);
			this.checkClaimProcsAllowEstimatesOnCompl.TabIndex = 223;
			this.checkClaimProcsAllowEstimatesOnCompl.Text = "Allow estimates to be created for backdated completed procedures";
			this.checkClaimProcsAllowEstimatesOnCompl.Click += new System.EventHandler(this.checkClaimProcsAllowEstimatesOnCompl_Click);
			// 
			// labelProcFeeUpdatePrompt
			// 
			this.labelProcFeeUpdatePrompt.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelProcFeeUpdatePrompt.Location = new System.Drawing.Point(24, 119);
			this.labelProcFeeUpdatePrompt.Name = "labelProcFeeUpdatePrompt";
			this.labelProcFeeUpdatePrompt.Size = new System.Drawing.Size(174, 23);
			this.labelProcFeeUpdatePrompt.TabIndex = 228;
			this.labelProcFeeUpdatePrompt.Text = "Procedure fee update behavior";
			this.labelProcFeeUpdatePrompt.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkProcLockingIsAllowed
			// 
			this.checkProcLockingIsAllowed.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkProcLockingIsAllowed.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkProcLockingIsAllowed.Location = new System.Drawing.Point(8, 47);
			this.checkProcLockingIsAllowed.Name = "checkProcLockingIsAllowed";
			this.checkProcLockingIsAllowed.Size = new System.Drawing.Size(178, 20);
			this.checkProcLockingIsAllowed.TabIndex = 224;
			this.checkProcLockingIsAllowed.Text = "Procedure locking is allowed";
			this.checkProcLockingIsAllowed.Click += new System.EventHandler(this.checkProcLockingIsAllowed_Click);
			// 
			// groupProcNotes
			// 
			this.groupProcNotes.Controls.Add(this.checkProcNoteSigsBlocked);
			this.groupProcNotes.Controls.Add(this.checkProcsPromptForAutoNote);
			this.groupProcNotes.Controls.Add(this.checkSignatureAllowDigital);
			this.groupProcNotes.Controls.Add(this.checkProcGroupNoteDoesAggregate);
			this.groupProcNotes.Controls.Add(this.checkNotesProviderSigOnly);
			this.groupProcNotes.Controls.Add(this.checkProcNoteConcurrencyMerge);
			this.groupProcNotes.Location = new System.Drawing.Point(8, 190);
			this.groupProcNotes.Name = "groupProcNotes";
			this.groupProcNotes.Size = new System.Drawing.Size(478, 171);
			this.groupProcNotes.TabIndex = 239;
			this.groupProcNotes.Text = "Procedure Notes";
			// 
			// checkProcNoteSigsBlocked
			// 
			this.checkProcNoteSigsBlocked.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkProcNoteSigsBlocked.Location = new System.Drawing.Point(8, 143);
			this.checkProcNoteSigsBlocked.Name = "checkProcNoteSigsBlocked";
			this.checkProcNoteSigsBlocked.Size = new System.Drawing.Size(462, 20);
			this.checkProcNoteSigsBlocked.TabIndex = 249;
			this.checkProcNoteSigsBlocked.Text = "Block procedure note signatures when there are uncompleted auto note prompts";
			// 
			// checkProcsPromptForAutoNote
			// 
			this.checkProcsPromptForAutoNote.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkProcsPromptForAutoNote.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkProcsPromptForAutoNote.Location = new System.Drawing.Point(8, 23);
			this.checkProcsPromptForAutoNote.Name = "checkProcsPromptForAutoNote";
			this.checkProcsPromptForAutoNote.Size = new System.Drawing.Size(209, 20);
			this.checkProcsPromptForAutoNote.TabIndex = 234;
			this.checkProcsPromptForAutoNote.Text = "Procedures Prompt For Auto Note";
			// 
			// checkSignatureAllowDigital
			// 
			this.checkSignatureAllowDigital.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkSignatureAllowDigital.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkSignatureAllowDigital.Location = new System.Drawing.Point(8, 47);
			this.checkSignatureAllowDigital.Name = "checkSignatureAllowDigital";
			this.checkSignatureAllowDigital.Size = new System.Drawing.Size(149, 20);
			this.checkSignatureAllowDigital.TabIndex = 238;
			this.checkSignatureAllowDigital.Text = "Allow digital signatures";
			// 
			// checkProcGroupNoteDoesAggregate
			// 
			this.checkProcGroupNoteDoesAggregate.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkProcGroupNoteDoesAggregate.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkProcGroupNoteDoesAggregate.Location = new System.Drawing.Point(8, 71);
			this.checkProcGroupNoteDoesAggregate.Name = "checkProcGroupNoteDoesAggregate";
			this.checkProcGroupNoteDoesAggregate.Size = new System.Drawing.Size(335, 20);
			this.checkProcGroupNoteDoesAggregate.TabIndex = 235;
			this.checkProcGroupNoteDoesAggregate.Text = "When creating a Group Note, aggregate procedure notes";
			// 
			// checkNotesProviderSigOnly
			// 
			this.checkNotesProviderSigOnly.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkNotesProviderSigOnly.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkNotesProviderSigOnly.Location = new System.Drawing.Point(8, 119);
			this.checkNotesProviderSigOnly.Name = "checkNotesProviderSigOnly";
			this.checkNotesProviderSigOnly.Size = new System.Drawing.Size(232, 20);
			this.checkNotesProviderSigOnly.TabIndex = 237;
			this.checkNotesProviderSigOnly.Text = "Notes can only be signed by providers";
			// 
			// checkProcNoteConcurrencyMerge
			// 
			this.checkProcNoteConcurrencyMerge.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkProcNoteConcurrencyMerge.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkProcNoteConcurrencyMerge.Location = new System.Drawing.Point(8, 95);
			this.checkProcNoteConcurrencyMerge.Name = "checkProcNoteConcurrencyMerge";
			this.checkProcNoteConcurrencyMerge.Size = new System.Drawing.Size(372, 20);
			this.checkProcNoteConcurrencyMerge.TabIndex = 236;
			this.checkProcNoteConcurrencyMerge.Text = "Procedure notes merge together when concurrency issues occur";
			// 
			// groupChartNotes
			// 
			this.groupChartNotes.Controls.Add(this.checkDoubleClickEditsNote);
			this.groupChartNotes.Controls.Add(this.checkGroupNoteSecondSignature);
			this.groupChartNotes.Location = new System.Drawing.Point(8, 369);
			this.groupChartNotes.Name = "groupChartNotes";
			this.groupChartNotes.Size = new System.Drawing.Size(478, 75);
			this.groupChartNotes.TabIndex = 241;
			this.groupChartNotes.Text = "Chart Notes";
			// 
			// checkDoubleClickEditsNote
			// 
			this.checkDoubleClickEditsNote.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkDoubleClickEditsNote.Location = new System.Drawing.Point(8, 23);
			this.checkDoubleClickEditsNote.Name = "checkDoubleClickEditsNote";
			this.checkDoubleClickEditsNote.Size = new System.Drawing.Size(462, 20);
			this.checkDoubleClickEditsNote.TabIndex = 0;
			this.checkDoubleClickEditsNote.Text = "Double-click a procedure to edit its note in Progress Notes";
			// 
			// checkGroupNoteSecondSignature
			// 
			this.checkGroupNoteSecondSignature.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkGroupNoteSecondSignature.Location = new System.Drawing.Point(8, 47);
			this.checkGroupNoteSecondSignature.Name = "checkGroupNoteSecondSignature";
			this.checkGroupNoteSecondSignature.Size = new System.Drawing.Size(462, 20);
			this.checkGroupNoteSecondSignature.TabIndex = 1;
			this.checkGroupNoteSecondSignature.Text = "Group notes: show a second signature box (co-signer)";
			// 
			// UserControlChartProcedures
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.groupBoxProcedures);
			this.Controls.Add(this.groupProcNotes);
			this.Controls.Add(this.groupChartNotes);
			this.Name = "UserControlChartProcedures";
			this.Size = new System.Drawing.Size(494, 660);
			this.groupBoxProcedures.ResumeLayout(false);
			this.groupProcNotes.ResumeLayout(false);
			this.groupChartNotes.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion

		private OpenPmsDental.UI.CheckBox checkAllowSettingProcsComplete;
		private OpenPmsDental.UI.CheckBox checkProcEditRequireAutoCode;
		private OpenPmsDental.UI.CheckBox checkClaimProcsAllowEstimatesOnCompl;
		private OpenPmsDental.UI.CheckBox checkProcLockingIsAllowed;
		private UI.ComboBox comboProcFeeUpdatePrompt;
		private System.Windows.Forms.Label labelProcFeeUpdatePrompt;
		private OpenPmsDental.UI.CheckBox checkSignatureAllowDigital;
		private OpenPmsDental.UI.CheckBox checkNotesProviderSigOnly;
		private OpenPmsDental.UI.CheckBox checkProcNoteConcurrencyMerge;
		private OpenPmsDental.UI.CheckBox checkProcGroupNoteDoesAggregate;
		private OpenPmsDental.UI.CheckBox checkProcsPromptForAutoNote;
		private UI.GroupBox groupProcNotes;
		private UI.GroupBox groupBoxProcedures;
		private OpenPmsDental.UI.CheckBox checkProcProvChangesCp;
		private OpenPmsDental.UI.CheckBox checkProcNoteSigsBlocked;
		private UI.GroupBox groupChartNotes;
		private OpenPmsDental.UI.CheckBox checkDoubleClickEditsNote;
		private OpenPmsDental.UI.CheckBox checkGroupNoteSecondSignature;
	}
}
