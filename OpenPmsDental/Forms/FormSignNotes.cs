// FB-2a (docs/specs/fb2-chart-notes-and-claims.md, section 3.4): Sign Note, opened from the Progress Notes right-click menu for the selected
// procedure notes. One signature, the doctor's; the rules and the save are ProcNoteEditing's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Signs one or several procedure notes with one signature. A note that cannot be signed is listed with the reason and skipped.</summary>
	public partial class FormSignNotes:FormODBase {
		private readonly List<long> _listProcNums;
		private readonly Func<long,bool> _funcHasDraft;
		private Userod _userod=Security.CurUser;
		private readonly OpenPmsDentalBusiness.Api.ApiSigners _apiSigners;
		///<summary>The number of notes signed when the window closed with Sign.</summary>
		public int CountSigned { get; private set; }

		public FormSignNotes(List<long> listProcNums,Func<long,bool> funcHasDraft) {
			_listProcNums=listProcNums.Distinct().ToList();
			_funcHasDraft=funcHasDraft;
			InitializeComponent();
			_apiSigners=SignerL.Open(this);
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormSignNotes_Load(object sender,EventArgs e) {
			signatureBoxWrapper.SetAllowDigitalSig(true);
			signatureBoxWrapper.UserSig=_userod;
			FillGrid();
		}

		///<summary>The notes with what Sign will do to each: "Will be signed" or the reason it is skipped.</summary>
		private void FillGrid() {
			bool canUserSign=Userods.CanUserSignNote(_userod);
			bool areSigsBlockedByPrompts=PrefC.GetBool(PrefName.ProcNoteSigsBlockedAutoNoteIncomplete);
			int countToSign=0;
			gridNotes.BeginUpdate();
			gridNotes.Columns.Clear();
			gridNotes.Columns.Add(new GridColumn(Lan.g(this,"Date"),80));
			gridNotes.Columns.Add(new GridColumn(Lan.g(this,"Code"),70));
			gridNotes.Columns.Add(new GridColumn(Lan.g(this,"Note"),220));
			gridNotes.Columns.Add(new GridColumn(Lan.g(this,"Status"),100){ IsWidthDynamic=true });
			gridNotes.ListGridRows.Clear();
			Dictionary<long,Procedure> dictProcedures=ProcNoteEditing.LoadProcedures(_listProcNums);
			for(int i=0;i<_listProcNums.Count;i++) {
				Procedure procedure=dictProcedures.GetValueOrDefault(_listProcNums[i]);
				GridRow gridRow=new GridRow();
				if(procedure==null) {
					gridRow.Cells.Add("");
					gridRow.Cells.Add("");
					gridRow.Cells.Add("");
					gridRow.Cells.Add(Lan.g(this,"The procedure was deleted by another user."));
					gridNotes.ListGridRows.Add(gridRow);
					continue;
				}
				string refusal=ProcNoteEditing.GetSignRefusal(ProcNoteEditing.CanEdit(procedure,isAuditMode:false),canUserSign,procedure.Note,
					!string.IsNullOrEmpty(procedure.Signature),_funcHasDraft(procedure.ProcNum),areSigsBlockedByPrompts);
				gridRow.Cells.Add(procedure.ProcDate.ToShortDateString());
				gridRow.Cells.Add(ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false));
				string note=(procedure.Note??"").Replace("\r\n"," ").Replace("\n"," ");
				gridRow.Cells.Add(note.Length>80 ? note.Substring(0,80)+"..." : note);
				gridRow.Cells.Add(refusal=="" ? Lan.g(this,"Will be signed") : refusal);
				if(refusal=="") {
					countToSign++;
				}
				else {
					gridRow.ColorText=UiTheme.TextSecondary;
				}
				gridNotes.ListGridRows.Add(gridRow);
			}
			gridNotes.EndUpdate();
			labelSignAs.Text=Lan.g(this,"Sign")+" "+countToSign+" "+(countToSign==1 ? Lan.g(this,"note as:") : Lan.g(this,"notes as:"))+" "+_userod.UserName;
			signatureBoxWrapper.Enabled=canUserSign && countToSign>0;
			butSign.Enabled=canUserSign && countToSign>0;
		}

		///<summary>Change User..., as Procedure Info's: a simple switch, the domain login of DomainLoginForSigBoxes included.</summary>
		private void butChangeUser_Click(object sender,EventArgs e) {
			using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:true,isSigBox:true);
			formLogOn.ShowDialog();
			if(formLogOn.DialogResult!=DialogResult.OK) {
				return;
			}
			if(!SignerL.TryChange(this,_apiSigners,1,_userod,formLogOn.UserodSimpleSwitch,formLogOn.IsDomainAuthenticated)) {
				return;
			}
			_userod=formLogOn.UserodSimpleSwitch;
			signatureBoxWrapper.ClearSignature();
			signatureBoxWrapper.UserSig=_userod;
			FillGrid();
		}

		private void butSign_Click(object sender,EventArgs e) {
			if(signatureBoxWrapper.SigIsBlank) {
				MsgBox.Show(this,"Please sign in the box first.");
				return;
			}
			bool isTopaz=signatureBoxWrapper.GetSigIsTopaz();
			if(isTopaz) {
				try {
					signatureBoxWrapper.CheckTopazSignatureReachable();
				}
				catch(Helper32Exception ex) {
					MessageBox.Show(this,ex.Message);
					return;
				}
			}
			List<ProcNoteSignResult> listResults=ProcNoteEditing.Sign(_listProcNums,_userod,
				keyData => (signatureBoxWrapper.GetSignature(keyData),isTopaz),_funcHasDraft,_apiSigners.Get());
			CountSigned=listResults.Count(x => x.IsSigned);
			List<ProcNoteSignResult> listSkipped=listResults.FindAll(x => !x.IsSigned);
			if(listSkipped.Count>0) {
				MessageBox.Show(this,Lan.g(this,"Signed")+": "+CountSigned+"\r\n"+Lan.g(this,"Skipped")+": "+listSkipped.Count+"\r\n\r\n"
					+string.Join("\r\n",listSkipped.Select(x => x.Reason).Distinct()));
			}
			DialogResult=DialogResult.OK;
		}

		private void butCancel_Click(object sender,EventArgs e) {
			DialogResult=DialogResult.Cancel;
		}
	}
}
