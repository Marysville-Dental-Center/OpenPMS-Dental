// SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 4; docs/port-notes/SCRIBE-2b.md): Setup > Chart > Dictation, Words: every kind of work a dentist may say at an exam, in
// every case its code depends on, with the practice's code. The page is filled in beforehand (WorkCodeTable) from the practice's own setup and code list; a person checks and
// saves it, and until then nothing suggested here is used. Saving needs the Setup permission; without it the page is read only. The practice's database is read and written
// on background threads.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Charting;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmDictationSetup {
		private WorkCodeTable? _workCodeTable;

		///<summary>The page as it would be saved, null until it is read; for the tests.</summary>
		public WorkCodeTable? WorkCodeTableShown {
			get {
				return _workCodeTable;
			}
		}

		private async System.Threading.Tasks.Task ReadWordsAsync() {
			DictationSetupWindowData dictationSetupWindowData=_dictationSetupWindowData;
			WorkCodeTable? workCodeTable=null;
			string message="";
			try {
				workCodeTable=await System.Threading.Tasks.Task.Run(() => dictationSetupWindowData.FuncReadWords());
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Dictation Setup: the codes for the words could not be read: "+ex.GetType().Name);
				message="Your procedure codes could not be read. Press Reload.";
			}
			if(!_isClosed) {
				ShowWords(workCodeTable,message);
			}
		}

		///<summary>The page, or why it is not there.</summary>
		public void ShowWords(WorkCodeTable? workCodeTable,string message) {
			_workCodeTable=workCodeTable;
			labelWordsMessage.Text=message;
			labelWordsMessage.Visible=workCodeTable==null;
			gridWords.Visible=workCodeTable!=null;
			FillWords();
		}

		private void FillWords() {
			WorkCodeRow? rowSelected=GetSelected<WorkCodeRow>(gridWords);
			gridWords.BeginUpdate();
			gridWords.Columns.Clear();
			gridWords.Columns.Add(new GridColumn("Kind of work",144));
			gridWords.Columns.Add(new GridColumn("Case",174));
			gridWords.Columns.Add(new GridColumn("Code",56));
			gridWords.Columns.Add(new GridColumn("Your description",140) { IsWidthDynamic=true });
			gridWords.Columns.Add(new GridColumn("Code from",82));
			gridWords.Columns.Add(new GridColumn("To check",170) { IsWidthDynamic=true });
			gridWords.ListGridRows.Clear();
			List<WorkCodeRow> listRows=_workCodeTable?.GetRows()??new List<WorkCodeRow>();
			foreach(WorkCodeRow workCodeRow in listRows) {
				GridRow row=new GridRow { Tag=workCodeRow };
				bool hasCode=workCodeRow.Choice.ProcCode!="";
				row.Cells.Add(workCodeRow.Word.Name);
				row.Cells.Add(workCodeRow.GetCaseText());
				row.Cells.Add(new GridCell(hasCode ? workCodeRow.Choice.ProcCode : "None"));
				row.Cells.Add(_workCodeTable!.PracticeCodes.GetCode(workCodeRow.Choice.ProcCode)?.Descript??"");
				row.Cells.Add(workCodeRow.GetOriginText());
				row.Cells.Add(workCodeRow.Note);
				if(!hasCode || workCodeRow.IsDoubted) {
					row.ColorBackG=UiTheme.GetColorWpf(hasCode ? EnumUiColor.WarningSubtle : EnumUiColor.DangerSubtle);
				}
				gridWords.ListGridRows.Add(row);
			}
			gridWords.EndUpdate();
			int index=rowSelected==null ? -1 : listRows.FindIndex(x => x.Word==rowSelected.Word && x.GetCaseText()==rowSelected.GetCaseText());
			if(index>=0) {
				gridWords.SetSelected(index);
			}
			string findingCode=_workCodeTable?.FindingCode??"";
			textFindingCode.Text=findingCode;
			labelFindingNote.Text=_workCodeTable==null ? "" : findingCode=="" ? "None: a finding is a line in the visit's note only." : _workCodeTable!.PracticeCodes.GetCode(findingCode)?.Descript??"Not in your code list";
			ShowWordsNote();
			SetWordsEnabled();
		}

		private bool CanChangeWords {
			get {
				return _dictationSetupWindowData.FuncCanChangeWords();
			}
		}

		private void ShowWordsNote() {
			if(_workCodeTable==null) {
				labelWordsNote.Text="";
				return;
			}
			List<WorkCodeRow> listRows=_workCodeTable.GetRows();
			int countNone=listRows.Count(x => x.Choice.ProcCode=="");
			int countDoubted=listRows.Count(x => x.Choice.ProcCode!="" && x.IsDoubted);
			string used=(listRows.Count-countNone)+" of "+listRows.Count+" have a code"+(countDoubted==0 ? "" : ", "+countDoubted+" of them to check")
				+". What has none is asked when it is said, and so is a bridge whose material was not said.";
			labelWordsNote.Text=!CanChangeWords ? "You can look at this page. Changing it needs the Setup permission."
				: _workCodeTable.IsToSave ? "Not saved yet: until you save, only the codes marked In use today, from your Auto Codes and buttons, are used. "+used : "Saved. "+used;
		}

		private void SetWordsEnabled() {
			bool canChange=!_isBusy && _workCodeTable!=null && CanChangeWords;
			foreach(Button button in new[] { butEditWord,butClearWord,butPickFinding,butNoFinding }) {
				button.IsEnabled=canChange;
			}
			butSaveWords.IsEnabled=canChange && _workCodeTable!.IsToSave;
			butReloadWords.IsEnabled=!_isBusy;
		}

		private void butEditWord_Click(object? sender,EventArgs e) {
			if(_workCodeTable==null || !butEditWord.IsEnabled) {
				return;
			}
			WorkCodeRow? workCodeRow=GetSelected<WorkCodeRow>(gridWords);
			if(workCodeRow==null) {
				MsgBox.Show(this,"Select a kind of work first.");
				return;
			}
			FrmDictationWordEdit frmDictationWordEdit=new FrmDictationWordEdit(_workCodeTable,workCodeRow,_dictationSetupWindowData.FuncPickProcedureCode);
			frmDictationWordEdit.ShowDialog();
			if(frmDictationWordEdit.IsDialogOK) {
				_workCodeTable.SetCode(frmDictationWordEdit.Choice);
				FillWords();
			}
		}

		private void butClearWord_Click(object? sender,EventArgs e) {
			if(_workCodeTable==null || !butClearWord.IsEnabled) {
				return;
			}
			WorkCodeRow? workCodeRow=GetSelected<WorkCodeRow>(gridWords);
			if(workCodeRow==null || workCodeRow.Choice.ProcCode=="") {
				MsgBox.Show(this,"Select a kind of work that has a code first.");
				return;
			}
			WorkCodeChoice choice=workCodeRow.Choice;
			_workCodeTable.SetCode(new WorkCodeChoice(choice.WorkKey,"",choice.SurfaceCount,choice.Position,choice.Arch,choice.Dentition));
			FillWords();
		}

		private void butPickFinding_Click(object? sender,EventArgs e) {
			if(_workCodeTable==null || !butPickFinding.IsEnabled || _dictationSetupWindowData.FuncPickProcedureCode==null) {
				return;
			}
			ProcedureCode? procedureCode=_workCodeTable.PracticeCodes.GetCode(_dictationSetupWindowData.FuncPickProcedureCode());
			if(procedureCode==null) {
				return;
			}
			_workCodeTable.SetFindingCode(procedureCode.ProcCode);
			FillWords();
		}

		private void butNoFinding_Click(object? sender,EventArgs e) {
			if(_workCodeTable==null || !butNoFinding.IsEnabled) {
				return;
			}
			_workCodeTable.SetFindingCode("");
			FillWords();
		}

		private async void butSaveWords_Click(object? sender,EventArgs e) {
			try {
				if(_workCodeTable==null || !butSaveWords.IsEnabled) {
					return;
				}
				WorkCodeTable workCodeTable=_workCodeTable;
				DictationSetupWindowData dictationSetupWindowData=_dictationSetupWindowData;
				string problem="";
				SetBusy(true);
				try {
					await System.Threading.Tasks.Task.Run(() => dictationSetupWindowData.ActionSaveWords(workCodeTable));
				}
				catch(ApplicationException ex) {
					problem=ex.Message;
				}
				finally {
					SetBusy(false);
				}
				if(_isClosed) {
					return;
				}
				if(problem!="") {
					MsgBox.Show(this,problem);
					return;
				}
				dictationSetupWindowData.ActionSetupChanged();
				await ReadWordsAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("The codes could not be saved",ex);
			}
		}

		private async void butReloadWords_Click(object? sender,EventArgs e) {
			try {
				if(_workCodeTable?.IsChangedByHand==true && !_dictationSetupWindowData.FuncConfirm(this,"Read the codes again without saving your changes?")) {
					return;
				}
				await ReloadAsync(ReadWordsAsync);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("The codes could not be read",ex);
			}
		}
	}
}
