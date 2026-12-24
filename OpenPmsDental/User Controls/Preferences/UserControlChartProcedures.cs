using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlChartProcedures:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlChartProcedures() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void checkClaimProcsAllowEstimatesOnCompl_Click(object sender,EventArgs e) {
			if(checkClaimProcsAllowEstimatesOnCompl.Checked //the user turns it on
				&& !RiskyStepL.Confirm("Insurance estimates are then also made for completed procedures with an earlier date. Changing or adding such a procedure can change what patients owe for visits that were settled long ago.\r\n\r\n"
					+"Allow it?"))
			{
				checkClaimProcsAllowEstimatesOnCompl.Checked=false;
			}
		}

		private void checkProcLockingIsAllowed_Click(object sender,EventArgs e) {
			if(checkProcLockingIsAllowed.Checked) {//if user is checking box			
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"This option is not normally used, because all notes are already locked internally, and all changes to notes are viewable in the audit mode of the Chart module.  This option is only for offices that insist on locking each procedure and only allowing notes to be appended.  Using this option, there really is no way to unlock a procedure, regardless of security permission.  So locked procedures can instead be marked as invalid in the case of mistakes.  But it's a hassle to mark procedures invalid, and they also cause clutter.  This option can be turned off later, but locked procedures will remain locked.\r\n\r\nContinue anyway?")) {
					checkProcLockingIsAllowed.Checked=false;
				}
			}
			else {//unchecking box
				MsgBox.Show(this,"Turning off this option will not affect any procedures that are already locked or invalidated.");
			}
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillChartProcedures() {
			checkProcGroupNoteDoesAggregate.Checked=PrefC.GetBool(PrefName.ProcGroupNoteDoesAggregate);
			checkProcsPromptForAutoNote.Checked=PrefC.GetBool(PrefName.ProcPromptForAutoNote);
			checkSignatureAllowDigital.Checked=PrefC.GetBool(PrefName.SignatureAllowDigital);
			checkProcNoteConcurrencyMerge.Checked=PrefC.GetBool(PrefName.ProcNoteConcurrencyMerge);
			checkNotesProviderSigOnly.Checked=PrefC.GetBool(PrefName.NotesProviderSignatureOnly);
			checkAllowSettingProcsComplete.Checked=PrefC.GetBool(PrefName.AllowSettingProcsComplete);
			checkProcLockingIsAllowed.Checked=PrefC.GetBool(PrefName.ProcLockingIsAllowed);
			checkProcEditRequireAutoCode.Checked=PrefC.GetBool(PrefName.ProcEditRequireAutoCodes);
			checkClaimProcsAllowEstimatesOnCompl.Checked=PrefC.GetBool(PrefName.ClaimProcsAllowedToBackdate);
			comboProcFeeUpdatePrompt.Items.Add(Lan.g(this,"No prompt, don't change fee"));
			comboProcFeeUpdatePrompt.Items.Add(Lan.g(this,"No prompt, always change fee"));
			comboProcFeeUpdatePrompt.Items.Add(Lan.g(this,"Prompt, when patient portion changes"));
			comboProcFeeUpdatePrompt.Items.Add(Lan.g(this,"Prompt, always"));
			comboProcFeeUpdatePrompt.SelectedIndex=PrefC.GetInt(PrefName.ProcFeeUpdatePrompt);
			checkProcProvChangesCp.Checked=PrefC.GetBool(PrefName.ProcProvChangesClaimProcWithClaim);
			checkProcNoteSigsBlocked.Checked=PrefC.GetBool(PrefName.ProcNoteSigsBlockedAutoNoteIncomplete);
			//FB-2a: the program's own settings (forksetting).
			checkGroupNoteSecondSignature.Checked=ChartNoteSettings.IsGroupNoteSecondSignatureShown();
		}

		public bool SaveChartProcedures() {
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.ProcGroupNoteDoesAggregate,checkProcGroupNoteDoesAggregate.Checked,checkProcGroupNoteDoesAggregate.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.SignatureAllowDigital,checkSignatureAllowDigital.Checked,checkSignatureAllowDigital.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ProcNoteConcurrencyMerge,checkProcNoteConcurrencyMerge.Checked,checkProcNoteConcurrencyMerge.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.NotesProviderSignatureOnly,checkNotesProviderSigOnly.Checked,checkNotesProviderSigOnly.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ProcPromptForAutoNote,checkProcsPromptForAutoNote.Checked,checkProcsPromptForAutoNote.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AllowSettingProcsComplete,checkAllowSettingProcsComplete.Checked,checkAllowSettingProcsComplete.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ProcLockingIsAllowed,checkProcLockingIsAllowed.Checked,checkProcLockingIsAllowed.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ProcEditRequireAutoCodes,checkProcEditRequireAutoCode.Checked,checkProcEditRequireAutoCode.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimProcsAllowedToBackdate,checkClaimProcsAllowEstimatesOnCompl.Checked,checkClaimProcsAllowEstimatesOnCompl.Text,
				() => OdOptions.LogChange(EnumPermType.SecurityAdmin,checkClaimProcsAllowEstimatesOnCompl.Text,PrefName.ClaimProcsAllowedToBackdate.ToString(),
					OdOptions.GetOnOff(!checkClaimProcsAllowEstimatesOnCompl.Checked),OdOptions.GetOnOff(checkClaimProcsAllowEstimatesOnCompl.Checked)));
			Changed|=EditedPrefs.UpdateLong(PrefName.ProcFeeUpdatePrompt,comboProcFeeUpdatePrompt.SelectedIndex,labelProcFeeUpdatePrompt.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ProcProvChangesClaimProcWithClaim,checkProcProvChangesCp.Checked,checkProcProvChangesCp.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ProcNoteSigsBlockedAutoNoteIncomplete,checkProcNoteSigsBlocked.Checked,checkProcNoteSigsBlocked.Text);
			Changed|=EditedPrefs.Save(ChartNoteSettings.KEY_GROUP_NOTE_SECOND_SIGNATURE,POut.Bool(checkGroupNoteSecondSignature.Checked),
				() => POut.Bool(ChartNoteSettings.IsGroupNoteSecondSignatureShown()),() => ChartNoteSettings.Save(checkGroupNoteSecondSignature.Checked),
				checkGroupNoteSecondSignature.Text);//FB-2a; FB-3a removed the double-click setting
		}
		#endregion Methods - Public
	}
}
