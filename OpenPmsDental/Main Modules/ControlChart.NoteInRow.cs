// FB-2a (docs/specs/fb2-chart-notes-and-claims.md, sections 3.2 to 3.4): a procedure's note typed in its own row of the Progress Notes list,
// the new right-click items (Edit Procedure..., Open..., Auto Note..., Add Procedure..., Sign Note...) and the Signed column's text. The rules are
// ProcNoteEditing's (OpenPmsDentalBusiness); this file holds the window part only. ControlChart.cs calls in with one-line hooks.
// FB-3a (docs/specs/fb3-revisions.md, section 2): only group notes are typed in their row; a procedure's click only selects it and its
// double-click opens Procedure Info. A click opens the group note with the cursor where it landed and the list still; the box is exactly the
// note's lines, with no strip under it: Auto Note..., Edit Auto Note and Append... are on the right-click menu, the hint is the box's tooltip,
// and the Signed column says Unsaved while a draft is held.
// FB-4a (docs/specs/fb4-revisions.md, section 2): a group note looks the same typed or not: the list draws it with the box's own line breaks
// and places (a second box, never shown, lays it out), the box has no border and the row's colours, and a click in its lines types there
// without changing the selection. While the list scrolls the box steps aside and the list draws the unsaved text; it comes back where the
// scrolling stops. A click on the group note's top line (its bar) selects it with its procedures, which are listed right above it.
// FB-4e (docs/specs/fb4-revisions.md, section 8): the typing box's right-click menu adds Insert Auto Note... and Open Group Note... (the Group Note
// window: its procedures and Auto Note), and the list's menu calls its item for a group note Open Group Note....
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Procs;
using ApiSaveScope=OpenPmsDentalBusiness.Api.ApiSaveScope;

namespace OpenPmsDental {
	public partial class ControlChart {
		#region Fields - note in row
		///<summary>The procedure whose note is open for typing in its row; null when none.</summary>
		private NoteInRowState _noteInRow;
		///<summary>Unsaved drafts by ProcNum: kept while the module reloads, so a draft stays with its procedure (3.2). Owned by this module.</summary>
		private readonly Dictionary<long,string> _dictNoteDrafts=new Dictionary<long,string>();
		///<summary>TYPED-TEXT: the note as it was when each draft was begun. Opened again, a draft goes on from there, so that its save still asks about what somebody else saved meanwhile.</summary>
		private readonly Dictionary<long,NoteInRowState> _dictNoteDraftsBegun=new Dictionary<long,NoteInRowState>();
		///<summary>The procedure to open again after the Progress Notes refill (FillProgNotes), 0 for none.</summary>
		private long _procNumNoteReopen;
		private ODtextBox _textNoteRow;
		private Font _fontNoteRow;
		///<summary>The refusal shown over a row whose note cannot be typed.</summary>
		private ToolTip _toolTipNoteRow;
		///<summary>FB-3a: the box's own tooltip, "Ctrl+Enter saves, Esc reverts" (the strip's hint before).</summary>
		private ToolTip _toolTipNoteHint;
		///<summary>True while the note box's text is set by code, so TextChanged does not take it for typing.</summary>
		private bool _isNoteRowSetting;
		///<summary>FB-3a: true while the box opens at a click, so placing the cursor there never scrolls the list.</summary>
		private bool _isNoteRowOpening;
		///<summary>FB-3a: the Signed column's index in the last fill, -1 when the view has none (its cell says Unsaved while a draft is held).</summary>
		private int _indexColumnSigned=-1;
		private ToolStripSeparator _menuItemNoteSeparator;
		private ToolStripMenuItem _menuItemNoteEditProc;
		private ToolStripMenuItem _menuItemNoteAutoNote;
		private ToolStripMenuItem _menuItemNoteEditAutoNote;
		private ToolStripMenuItem _menuItemNoteAppend;
		private ToolStripMenuItem _menuItemNoteAddProc;
		private ToolStripMenuItem _menuItemNoteSign;
		///<summary>FB-4e: the typing box's own items, after the text box's (cut, copy, paste...).</summary>
		private ToolStripMenuItem _menuItemBoxAutoNote;
		private ToolStripMenuItem _menuItemBoxGroupNote;
		///<summary>FB-4a: lays out group notes as the box does (the same class and settings), never shown; the list draws its lines.</summary>
		private ODtextBox _textNoteMeasure;
		///<summary>FB-4a: the lines of each note text at a width, so the list does not lay out a note again at every paint.</summary>
		private readonly Dictionary<string,GridNoteLines> _dictNoteLines=new Dictionary<string,GridNoteLines>();
		///<summary>FB-4a: brings the box back where the list's scrolling stopped.</summary>
		private Timer _timerNoteScroll;
		///<summary>FB-4a: true while the box is hidden for a scroll; its cursor kept in the two fields below.</summary>
		private bool _isNoteRowScrollHidden;
		private int _selectionStartBeforeScroll;
		private int _selectionLengthBeforeScroll;
		///<summary>FB-4a: true while the note's own typing scrolls the list to keep the cursor in view: the box then moves with it.</summary>
		private bool _isNoteRowScrollingItself;

		///<summary>The note open in its row.</summary>
		private class NoteInRowState {
			public long ProcNum;
			public long PatNum;
			///<summary>The newest procnote row when the row opened (Procedure Note Merge compares it at save).</summary>
			public ProcNote ProcNoteAtLoad;
			///<summary>The note as saved when the row opened; for a draft that was opened again, when it was begun.</summary>
			public string NoteSaved="";
			///<summary>The note as saved now. Another one than NoteSaved when somebody else saved it since the draft was begun: what the list shows without the draft.</summary>
			public string NoteStored="";
			///<summary>For a text that is shown to be copied.</summary>
			public string PatientName="";
			public long UserNumLoaded;
			public string SignatureLoaded="";
			public ProcStat ProcStatus;
			public DateTime ProcDate;
			public long CodeNum;
			public ProcNoteEditCheck Check;
			///<summary>3.6: a group note, with the Group Note window's rules (its second signature, its alerts and log).</summary>
			public bool IsGroupNote;
			public long UserNum2Loaded;
			public string Signature2Loaded="";
			public long ProvNum;
			public long ClinicNum;
		}

		#endregion Fields - note in row

		#region Startup and menu
		///<summary>Adds the FB-2a items at the top of the Progress Notes right-click menu, above Open Dental's. Called once at startup.</summary>
		private void NoteRow_InitializeOnStartup() {
			if(_menuItemNoteEditProc!=null) {
				return;
			}
			_menuItemNoteEditProc=new ToolStripMenuItem(Lan.g(this,"Edit Procedure..."),null,menuItemNoteEditProc_Click);
			_menuItemNoteAutoNote=new ToolStripMenuItem(Lan.g(this,"Auto Note..."),null,menuItemNoteAutoNote_Click);
			_menuItemNoteEditAutoNote=new ToolStripMenuItem(Lan.g(this,"Edit Auto Note"),null,menuItemNoteEditAutoNote_Click);
			_menuItemNoteAppend=new ToolStripMenuItem(Lan.g(this,"Append..."),null,menuItemNoteAppend_Click);
			_menuItemNoteAddProc=new ToolStripMenuItem(Lan.g(this,"Add Procedure..."),null,menuItemNoteAddProc_Click);
			_menuItemNoteSign=new ToolStripMenuItem(Lan.g(this,"Sign Note..."),null,menuItemNoteSign_Click);
			_menuItemNoteSeparator=new ToolStripSeparator();
			//FB-3a: every note is a group note, so Group Note moves up from Open Dental's items to under Edit Procedure... (2.3).
			menuProgRight.Items.Remove(menuItemGroupSelected);
			ToolStripItem[] arrayItemsTop=new ToolStripItem[] { _menuItemNoteEditProc,menuItemGroupSelected,_menuItemNoteAutoNote,
				_menuItemNoteEditAutoNote,_menuItemNoteAppend,_menuItemNoteAddProc,_menuItemNoteSign,_menuItemNoteSeparator };
			for(int i=0;i<arrayItemsTop.Length;i++) {
				menuProgRight.Items.Insert(i,arrayItemsTop[i]);
			}
			Disposed+=(sender,e) => NoteRow_DisposeControls();
			NoteRow_CreateControls();
			gridProg.NoteLinesGetter=NoteRow_GetNoteLines;//FB-4a
			gridProg.MouseDownTakenByOwner=NoteRow_IsMouseDownTaken;
		}

		///<summary>Shows the FB-2a items that apply to the selection (3.3). Edit Procedure... (Open... for other row types) for one row; FB-3a: Auto
		///Note... for one group note row, Edit Auto Note while its note has prompts, Append... for a locked one; Add Procedure... with a patient; Sign
		///Note... for users who may sign notes, enabled when the selection holds a procedure note.</summary>
		private void NoteRow_MenuPopup() {
			if(_menuItemNoteEditProc==null) {
				return;
			}
			bool hasPatient=!IsPatientNull();
			int[] arraySelected=gridProg.SelectedIndices;
			bool isOneRow=hasPatient && arraySelected.Length==1;
			bool isOneProc=isOneRow && NoteRow_GetProcNum(arraySelected[0])!=0;
			bool isOneGroupNote=isOneRow && NoteRow_IsGroupNoteRow(arraySelected[0]);
			bool isLocked=isOneGroupNote && gridProg.ListGridRows[arraySelected[0]].Tag is DataRow dataRowLocked
				&& PIn.Bool(dataRowLocked["IsLocked"].ToString());
			_menuItemNoteEditProc.Visible=isOneRow;
			//FB-4e: a group note's row opens the Group Note window (its procedures, Auto Note), so the item says so
			_menuItemNoteEditProc.Text=isOneGroupNote ? Lan.g(this,"Open Group Note...") : isOneProc ? Lan.g(this,"Edit Procedure...") : Lan.g(this,"Open...");
			_menuItemNoteEditProc.Enabled=!(isOneProc && checkAudit.Checked);
			_menuItemNoteAutoNote.Visible=isOneGroupNote && !isLocked;
			_menuItemNoteAutoNote.Enabled=!checkAudit.Checked;
			string noteNow=isOneGroupNote ? NoteRow_GetNoteShown(arraySelected[0]) : "";
			_menuItemNoteEditAutoNote.Visible=isOneGroupNote && !isLocked && ProcNoteEditing.HasAutoNotePrompts(noteNow);
			_menuItemNoteEditAutoNote.Enabled=!checkAudit.Checked;
			_menuItemNoteAppend.Visible=isLocked;
			_menuItemNoteAppend.Enabled=!checkAudit.Checked;
			_menuItemNoteAddProc.Visible=hasPatient;
			_menuItemNoteAddProc.Enabled=!checkAudit.Checked;
			_menuItemNoteSign.Visible=hasPatient && Userods.CanUserSignNote();
			_menuItemNoteSign.Enabled=!checkAudit.Checked && NoteRow_GetSelectedProcNums().Count>0;
			_menuItemNoteSeparator.Visible=hasPatient;
		}

		private void menuItemNoteEditProc_Click(object sender,EventArgs e) {
			int[] arraySelected=gridProg.SelectedIndices;
			if(arraySelected.Length!=1) {
				return;
			}
			if(!NoteRow_TryCommit()) {
				return;
			}
			OpenProgNotesRow(arraySelected[0]);
		}

		private void menuItemNoteAutoNote_Click(object sender,EventArgs e) {
			int[] arraySelected=gridProg.SelectedIndices;
			if(arraySelected.Length!=1 || !NoteRow_Open(arraySelected[0])) {
				return;
			}
			NoteRow_InsertAutoNote();
		}

		private void menuItemNoteEditAutoNote_Click(object sender,EventArgs e) {
			int[] arraySelected=gridProg.SelectedIndices;
			if(arraySelected.Length!=1 || !NoteRow_Open(arraySelected[0])) {
				return;
			}
			NoteRow_EditAutoNote();
		}

		private void menuItemNoteAppend_Click(object sender,EventArgs e) {
			int[] arraySelected=gridProg.SelectedIndices;
			if(arraySelected.Length!=1 || !NoteRow_Open(arraySelected[0])) {
				return;
			}
			NoteRow_Append();
		}

		private void menuItemNoteAddProc_Click(object sender,EventArgs e) {
			if(!NoteRow_TryCommit()) {
				return;
			}
			butAddProc_Click(this,EventArgs.Empty);//Enter Treatment's procedure list: the Chart's entry status, date, provider and selected teeth.
		}

		private void menuItemNoteSign_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			List<long> listProcNums=NoteRow_GetSelectedProcNums();
			if(listProcNums.Count==0) {
				return;
			}
			if(!NoteRow_TryCommit()) {
				return;
			}
			using FormSignNotes formSignNotes=new FormSignNotes(listProcNums,procNum => _dictNoteDrafts.ContainsKey(procNum));
			formSignNotes.ShowDialog();
			if(formSignNotes.CountSigned>0) {
				FillProgNotes(retainToothSelection:true);
			}
		}
		#endregion Startup and menu

		#region Rows
		///<summary>The ProcNum of a procedure row or a group note row (3.6), or 0 for the other rows.</summary>
		private long NoteRow_GetProcNum(int rowIndex) {
			if(rowIndex<0 || rowIndex>=gridProg.ListGridRows.Count || !(gridProg.ListGridRows[rowIndex].Tag is DataRow dataRow)) {
				return 0;
			}
			if(ChartModules.GetRowType(dataRow,out long procNum)!=ProgNotesRowType.Proc) {
				return 0;
			}
			return procNum;
		}

		///<summary>FB-3a: a group note row, the only kind whose note is typed in the list (2.3).</summary>
		private bool NoteRow_IsGroupNoteRow(int rowIndex) {
			if(NoteRow_GetProcNum(rowIndex)==0) {
				return false;
			}
			DataRow dataRow=(DataRow)gridProg.ListGridRows[rowIndex].Tag;
			return dataRow["ProcCode"].ToString()==ProcedureCodes.GroupProcCode;
		}

		///<summary>The row's note as it stands: its unsaved draft, else the note the list shows.</summary>
		private string NoteRow_GetNoteShown(int rowIndex) {
			long procNum=NoteRow_GetProcNum(rowIndex);
			if(procNum!=0 && _dictNoteDrafts.TryGetValue(procNum,out string draft)) {
				return draft;
			}
			return gridProg.ListGridRows[rowIndex].Tag is DataRow dataRow ? dataRow["note"].ToString() : "";
		}

		///<summary>The ProcNums of the selected procedure and group note rows (Sign Note).</summary>
		private List<long> NoteRow_GetSelectedProcNums() {
			List<long> listProcNums=new List<long>();
			int[] arraySelected=gridProg.SelectedIndices;
			for(int i=0;i<arraySelected.Length;i++) {
				long procNum=NoteRow_GetProcNum(arraySelected[i]);
				if(procNum!=0) {
					listProcNums.Add(procNum);
				}
			}
			return listProcNums;
		}

		private int NoteRow_FindRowIndex(long procNum) {
			for(int i=0;i<gridProg.ListGridRows.Count;i++) {
				if(gridProg.ListGridRows[i].Tag is DataRow dataRow && ChartModules.GetRowType(dataRow,out long rowPk)==ProgNotesRowType.Proc
					&& rowPk==procNum)
				{
					return i;
				}
			}
			return -1;
		}

		///<summary>The Signed column's width (96 dpi, as the chart view sets it): at least what "Unsigned" needs in the grid's font, so the word
		///the column shows for every note nobody signed is never cut (UI-12). The chart layout sizes the list to its columns (FillDownFitColumns).</summary>
		private static int NoteRow_GetSignedColumnWidth(int widthSet) {
			using Bitmap bitmap=new Bitmap(1,1);
			return NoteRow_GetSignedColumnWidth(widthSet,bitmap);
		}

		///<summary>bitmap: a new one has the screen's resolution, and the grid scales the width to the screen itself.</summary>
		private static int NoteRow_GetSignedColumnWidth(int widthSet,Bitmap bitmap) {
			bitmap.SetResolution(96,96);
			//The grid draws cells with GDI+ (Graphics.DrawString), so measured the same way, plus the cell's margins.
			using Graphics g=Graphics.FromImage(bitmap);
			int widthNeeded=(int)Math.Ceiling(g.MeasureString(Lan.g("TableProg","Unsigned"),UiTheme.FontGrid).Width)+6;
			return Math.Max(widthSet,widthNeeded);
		}

		///<summary>The Signed column (3.2, 3.6): for a procedure's or a group note's note, "Unsigned" or the signer's name (a group note's two
		///signers both); other rows as before.</summary>
		private string NoteRow_GetSignedText(DataRow dataRow) {
			if(ChartModules.GetRowType(dataRow,out long procNum)==ProgNotesRowType.Proc && _dictNoteDrafts.ContainsKey(procNum)) {
				return Lan.g(this,"Unsaved");//FB-3a: the strip's "Unsaved" moved to the Signed column
			}
			string signature=dataRow["signature"].ToString();
			if(dataRow["ProcNum"].ToString()=="0" || dataRow["note"].ToString()=="") {
				return signature;
			}
			return ProcNoteEditing.GetSignedColumnText(signature,dataRow["user"].ToString());
		}
		#endregion Rows

		#region Hooks from ControlChart.cs
		///<summary>FB-3a (2.2, 2.3): a double-click on a group note opens it in its row at the click; on a procedure it is not handled here, so
		///Procedure Info opens (OpenProgNotesRow), whatever its status. True when handled.</summary>
		private bool NoteRow_DoubleClick(int rowIndex) {
			if(checkAudit.Checked || !NoteRow_IsGroupNoteRow(rowIndex)) {
				return false;
			}
			if(_noteInRow!=null && NoteRow_FindRowIndex(_noteInRow.ProcNum)==rowIndex) {
				return true;//already open from the first click, the cursor where it landed
			}
			NoteRow_Open(rowIndex,gridProg.PointToClient(Cursor.Position));
			return true;
		}

		///<summary>A click in another row first saves the open note (3.2); FB-3a: a click on a group note row's note line opens it with the cursor
		///where it landed (a procedure's only selects it). Called from gridProg_MouseDown, before the grid selects the row.</summary>
		private void NoteRow_GridMouseDown(MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left) {
				return;
			}
			int rowIndex=gridProg.PointToRow(e.Y);
			if(_noteInRow!=null && NoteRow_FindRowIndex(_noteInRow.ProcNum)!=rowIndex) {
				long procNumOld=_noteInRow.ProcNum;
				if(!NoteRow_TryCommit()) {
					//Cancel in a question: back to the previous row with its draft, after the grid finished its own click.
					BeginInvoke((Action)(() => NoteRow_ReselectAndOpen(procNumOld)));
					return;
				}
			}
			if(rowIndex<0 || !NoteRow_IsGroupNoteRow(rowIndex) || checkAudit.Checked) {
				return;
			}
			Rectangle rectangleNote=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
			if(rectangleNote.Height>0 && rectangleNote.Contains(e.Location)) {
				Point pointClick=e.Location;
				BeginInvoke((Action)(() => NoteRow_Open(rowIndex,pointClick)));
				return;
			}
			if(Control.ModifierKeys==Keys.None) {
				long procNumGroup=NoteRow_GetProcNum(rowIndex);
				BeginInvoke((Action)(() => NoteRow_SelectGroupWithProcedures(procNumGroup)));//FB-4a 2.3: the bar, after the grid's own click
			}
		}

		///<summary>FB-4a 2.3: the list leaves its selection alone for a click in a group note's lines (the click types there). Not in audit mode.</summary>
		private bool NoteRow_IsMouseDownTaken(MouseEventArgs e) {
			if(checkAudit.Checked || IsPatientNull()) {
				return false;
			}
			int rowIndex=gridProg.PointToRow(e.Y);
			if(rowIndex<0 || !NoteRow_IsGroupNoteRow(rowIndex)) {
				return false;
			}
			Rectangle rectangleNote=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
			return rectangleNote.Height>0 && rectangleNote.Contains(e.Location);
		}

		///<summary>FB-4a 2.3: the group note's bar clicked: the group note and its procedures shown in the list are selected.</summary>
		private void NoteRow_SelectGroupWithProcedures(long procNumGroup) {
			int rowGroup=NoteRow_FindRowIndex(procNumGroup);
			if(procNumGroup==0 || rowGroup<0 || !gridProg.SelectedIndices.Contains(rowGroup)) {
				return;
			}
			List<long> listProcNums=(IsReadThroughApi ? Pd.ListProcGroupItems.FindAll(x => x.GroupNum==procNumGroup) : ProcGroupItems.GetForGroup(procNumGroup)).Select(x => x.ProcNum).ToList();
			for(int i=0;i<listProcNums.Count;i++) {
				int rowIndex=NoteRow_FindRowIndex(listProcNums[i]);
				if(rowIndex>=0) {
					gridProg.SetSelected(rowIndex,true);
				}
			}
			gridProg.Invalidate();
		}

		///<summary>Enter or F2 on one selected group note row opens its note, the cursor at its end. True when handled.</summary>
		private bool NoteRow_GridKeyDown(KeyEventArgs e) {
			if((e.KeyCode!=Keys.Enter && e.KeyCode!=Keys.F2) || !NoteRow_IsOpenedByKey()) {
				return false;
			}
			NoteRow_Open(gridProg.SelectedIndices[0]);
			return true;
		}

		///<summary>One group note is marked, so Enter and F2 in the list open it.</summary>
		private bool NoteRow_IsOpenedByKey() {
			int[] arraySelected=gridProg.SelectedIndices;
			return arraySelected.Length==1 && !checkAudit.Checked && NoteRow_IsGroupNoteRow(arraySelected[0]);
		}

		///<summary>Before the Progress Notes refill: the open note closes, its draft kept, to open again after the fill (NoteRow_AfterFill).</summary>
		private void NoteRow_BeforeFill() {
			_indexColumnSigned=-1;//set again by the fill when the view has a Signed column
			if(_noteInRow==null) {
				return;
			}
			_procNumNoteReopen=_noteInRow.ProcNum;
			NoteRow_Close();
		}

		///<summary>After the Progress Notes refill: opens the note again when its row is still there and selected alone.</summary>
		private void NoteRow_AfterFill() {
			//FB-4a: a note with an unsaved draft shows the draft, as the box would
			foreach(KeyValuePair<long,string> keyValuePair in _dictNoteDrafts) {
				int rowDraft=NoteRow_FindRowIndex(keyValuePair.Key);
				if(rowDraft>=0) {
					gridProg.ListGridRows[rowDraft].Note=keyValuePair.Value;
				}
			}
			long procNum=_procNumNoteReopen;
			_procNumNoteReopen=0;
			if(procNum==0 || !_dictNoteDrafts.ContainsKey(procNum)) {
				return;
			}
			int rowIndex=NoteRow_FindRowIndex(procNum);
			if(rowIndex<0) {
				return;
			}
			BeginInvoke((Action)(() => NoteRow_Open(rowIndex)));//FB-4a: the click no longer selects the row, so it is not asked
		}

		///<summary>Another patient, the module left, log off or closing: the draft is saved first (3.2). Called first in ModuleSelected and
		///ModuleUnselected.</summary>
		private void NoteRow_BeforePatientOrModuleChange(long patNumNew) {
			if(_noteInRow==null) {
				return;
			}
			if(patNumNew!=0 && patNumNew==_noteInRow.PatNum) {
				return;//a refresh of the same patient: the draft stays with its procedure (NoteRow_BeforeFill)
			}
			if(PatientNoteL.IsLogOffForced) {
				NoteRow_SaveUnasked();
			}
			else {
				NoteRow_TryCommit();//a Cancel keeps the draft in memory: it opens again with the patient
			}
			NoteRow_Close();
		}

		///<summary>TYPED-TEXT: the user logs off, or the program closes. What could not be saved is shown to be copied (or kept for the same user, when nobody is there: PatientNoteL.Tell), and is gone from here: it
		///never shows, and is never saved, under another user's name.</summary>
		private void NoteRow_UserLeaves() {
			List<(string draft,NoteInRowState noteInRowBegun)> GetDrafts(bool isMaybeSaved) {
				return _dictNoteDrafts.Where(x => _hashSetProcNumsMaybeSaved.Contains(x.Key)==isMaybeSaved).Select(x => (x.Value,_dictNoteDraftsBegun.GetValueOrDefault(x.Key))).ToList();
			}
			string text=string.Join("\r\n\r\n",new[] { NoteRow_GetTextNotSaved(GetDrafts(false)),NoteRow_GetTextNotSaved(GetDrafts(true),isMaybeSaved:true) }.Where(x => x!=""));
			foreach(long procNum in _dictNoteDrafts.Keys.ToList()) {
				NoteRow_DropDraft(procNum);
				NoteRow_DictationsDropped(procNum);
			}
			if(text!="") {
				PatientNoteL.Tell(text);
			}
			NoteRow_EmptyBoxes();
		}

		///<summary>The box that a note was typed in, and the one that lays notes out, are hidden and not gone: neither they nor the lines kept for drawing keep a text beyond its user.</summary>
		private void NoteRow_EmptyBoxes() {
			_dictNoteLines.Clear();
			if(_textNoteRow==null) {
				return;//nobody was in the Chart yet
			}
			_isNoteRowSetting=true;
			foreach(ODtextBox textBox in new[] { _textNoteRow,_textNoteMeasure }) {
				textBox.Text="";
				textBox.ClearUndo();
			}
			_isNoteRowSetting=false;
		}

		///<summary>The program logs off by itself: a question would stand on the screen, unanswered, and the user would stay signed in. What cannot be saved without one is kept for the user (NoteRow_UserLeaves).</summary>
		private void NoteRow_SaveUnasked() {
			if(!_noteInRow.Check.CanEdit || !_dictNoteDrafts.ContainsKey(_noteInRow.ProcNum)
				|| ProcNoteEditing.GetOtherSignersCleared(new Procedure { UserNum=_noteInRow.UserNumLoaded,Signature=_noteInRow.SignatureLoaded,UserNum2=_noteInRow.UserNum2Loaded,
					Signature2=_noteInRow.Signature2Loaded },Security.CurUser.UserNum).Count>0)
			{
				return;
			}
			ProcNoteSaveResult procNoteSaveResult=ProcNoteEditing.Save(_noteInRow.ProcNum,_noteInRow.ProcNoteAtLoad,_textNoteRow.Text,Security.CurUser.UserNum,checkAudit.Checked);
			if(procNoteSaveResult.Status==ProcNoteSaveStatus.Saved || procNoteSaveResult.Status==ProcNoteSaveStatus.NothingToSave) {
				NoteRow_DictationsSaved(_noteInRow.ProcNum,procNoteSaveResult.Procedure.Note);
				NoteRow_DropDraft(_noteInRow.ProcNum);
			}
			else if(procNoteSaveResult.IsMaybeSaved) {
				_hashSetProcNumsMaybeSaved.Add(_noteInRow.ProcNum);
			}
		}

		///<summary>Of the drafts, those of which a save got no answer: they may be stored.</summary>
		private readonly HashSet<long> _hashSetProcNumsMaybeSaved=new HashSet<long>();

		private void NoteRow_DropDraft(long procNum) {
			_hashSetProcNumsMaybeSaved.Remove(procNum);
			_dictNoteDrafts.Remove(procNum);
			_dictNoteDraftsBegun.Remove(procNum);
		}

		///<summary>The draft cannot be saved any more, by what somebody else did: it is shown to be copied, with the reason, and the list has the stored note again. False without a draft: nobody was told.</summary>
		private bool NoteRow_GiveUpDraft(long procNum,string reason,string noteStored) {
			if(!_dictNoteDrafts.TryGetValue(procNum,out string draft)) {
				return false;
			}
			string text=NoteRow_GetTextNotSaved(new List<(string,NoteInRowState)> { (draft,_dictNoteDraftsBegun.GetValueOrDefault(procNum)) });
			NoteRow_DropDraft(procNum);
			NoteRow_DictationsDropped(procNum);
			NoteRow_ShowNote(procNum,noteStored);
			PatientNoteL.Tell(reason+"\r\n\r\n"+text);
			return true;
		}

		///<summary>"" for none. Each with whose note it is and of which day.</summary>
		private string NoteRow_GetTextNotSaved(List<(string draft,NoteInRowState noteInRowBegun)> listDrafts,bool isMaybeSaved=false) {
			if(listDrafts.Count==0) {
				return "";
			}
			string text;
			if(isMaybeSaved) {
				text=listDrafts.Count==1 ? Lan.g(this,"This note may have been saved, or not. Look there before you enter it again:")
					: Lan.g(this,"These notes may have been saved, or not. Look there before you enter them again:");
			}
			else {
				text=listDrafts.Count==1 ? Lan.g(this,"This note was not saved:") : Lan.g(this,"These notes were not saved:");
			}
			foreach((string draft,NoteInRowState noteInRowBegun) in listDrafts) {
				text+="\r\n\r\n"+(noteInRowBegun==null ? "" : noteInRowBegun.PatientName+", "+noteInRowBegun.ProcDate.ToShortDateString()+"\r\n")
					+draft.Replace("\r\n","\n").Replace("\n","\r\n");
			}
			return text;
		}
		#endregion Hooks from ControlChart.cs

		#region Open, layout, close
		///<summary>Opens the note of the group note row for typing in the row (3.2, FB-3a 2.3): loaded fresh with its newest note; a draft held for
		///it comes back. A note that cannot be edited shows why in a tooltip; a locked one opens read-only (Append... on the menu). pointClick, in
		///the list's client coordinates: the cursor goes to the character there and the list does not move; without it the cursor goes to the end.
		///True when the box is open.</summary>
		private bool NoteRow_Open(int rowIndex,Point? pointClick=null) {
			long procNum=NoteRow_GetProcNum(rowIndex);
			if(procNum==0 || IsPatientNull() || !NoteRow_IsGroupNoteRow(rowIndex)) {
				return false;
			}
			if(_noteInRow!=null) {
				if(_noteInRow.ProcNum==procNum) {
					_textNoteRow.Focus();
					return true;
				}
				if(!NoteRow_TryCommit()) {
					return false;
				}
				rowIndex=NoteRow_FindRowIndex(procNum);
				if(rowIndex<0) {
					return false;
				}
			}
			Procedure procedure=ProcNoteEditing.LoadProcedure(procNum);
			if(procedure==null) {
				if(!NoteRow_GiveUpDraft(procNum,Lan.g(this,"This procedure has been deleted by another user."),"")) {
					MsgBox.Show(this,"This procedure has been deleted by another user.");
				}
				FillProgNotes(retainToothSelection:true);
				return false;
			}
			ProcNoteEditCheck check=ProcNoteEditing.CanEdit(procedure,checkAudit.Checked);
			if(!check.CanEdit && !checkAudit.Checked && NoteRow_GiveUpDraft(procNum,check.Reason,procedure.Note)) {//signed or locked by somebody else since the draft was begun
				FillProgNotes(retainToothSelection:true);
				return false;
			}
			if(!check.CanEdit && !(check.State==ProcNoteEditState.Locked && check.CanAppend)) {
				NoteRow_ShowRefusal(rowIndex,check.Reason);
				return false;
			}
			_noteInRow=new NoteInRowState {
				ProcNum=procNum,
				PatNum=procedure.PatNum,
				ProcNoteAtLoad=ProcNotes.GetNewestForProc(procNum),
				NoteSaved=procedure.Note??"",
				NoteStored=procedure.Note??"",
				PatientName=Pd.Patient.GetNameLF(),
				UserNumLoaded=procedure.UserNum,
				SignatureLoaded=procedure.Signature??"",
				ProcStatus=procedure.ProcStatus,
				ProcDate=procedure.ProcDate,
				CodeNum=procedure.CodeNum,
				Check=check,
				IsGroupNote=ProcNoteEditing.IsGroupNote(procedure),
				UserNum2Loaded=procedure.UserNum2,
				Signature2Loaded=procedure.Signature2??"",
				ProvNum=procedure.ProvNum,
				ClinicNum=procedure.ClinicNum,
			};
			NoteRow_CreateControls();
			string text=_noteInRow.NoteSaved;
			if(check.CanEdit && _dictNoteDrafts.TryGetValue(procNum,out string draft)) {
				text=draft;
				if(NoteRow_TryTakeOwnAddition(_noteInRow,ref draft)) {
					text=draft;
				}
				else if(_dictNoteDraftsBegun.TryGetValue(procNum,out NoteInRowState noteInRowBegun)) {//TYPED-TEXT: not from what somebody else saved meanwhile, which nobody has seen here
					_noteInRow.ProcNoteAtLoad=noteInRowBegun.ProcNoteAtLoad;
					_noteInRow.NoteSaved=noteInRowBegun.NoteSaved;
					//The signers are those of now: the save would take away a signature that was made meanwhile, and asks first.
				}
			}
			_isNoteRowSetting=true;
			_textNoteRow.Text=text;
			_isNoteRowSetting=false;
			_textNoteRow.ReadOnly=!check.CanEdit;
			//FB-4a 2.1: the row's own colours, so opening the note changes nothing on screen
			_textNoteRow.BackColor=gridProg.GetRowColorBack(rowIndex);
			_textNoteRow.ForeColor=gridProg.GetRowColorText(rowIndex);
			_toolTipNoteHint.SetToolTip(_textNoteRow,check.CanEdit ? Lan.g(this,"Ctrl+Enter saves, Esc reverts") : check.Reason);
			NoteRow_UpdateState();
			NoteRow_Layout();
			_isNoteRowOpening=true;
			try {
				_textNoteRow.Visible=true;
				_textNoteRow.Focus();
				int indexCaret=_textNoteRow.TextLength;
				if(pointClick.HasValue) {
					indexCaret=NoteRow_GetCaretIndexAt(new Point(pointClick.Value.X-_textNoteRow.Left,pointClick.Value.Y-_textNoteRow.Top));
				}
				_textNoteRow.Select(indexCaret,0);
			}
			finally {
				_isNoteRowOpening=false;
			}
			if(!pointClick.HasValue) {
				NoteRow_KeepCaretVisible();//from the keyboard or the menu: the end of the note in view; at a click the list stays as it was
			}
			if(check.CanEdit && PrefC.GetBool(PrefName.ProcPromptForAutoNote)) {
				NoteRow_PromptForAutoNotes();//the user put the cursor in the note, so the prompts come now (3.2, Auto Notes)
			}
			return true;
		}

		///<summary>TYPED-TEXT: the user went on in the Chart while the draft was open, and a procedure that they set complete has put its default note into this note: that is no other user's change to be asked about. The draft gets
		///what was added, and goes on from the note as it is stored now.</summary>
		private bool NoteRow_TryTakeOwnAddition(NoteInRowState noteInRow,ref string draft) {
			if(!_dictNoteDraftsBegun.TryGetValue(noteInRow.ProcNum,out NoteInRowState noteInRowBegun) || noteInRow.UserNumLoaded!=Security.CurUser.UserNum
				|| noteInRow.SignatureLoaded!="" || noteInRow.Signature2Loaded!="" || (noteInRow.ProcNoteAtLoad?.ProcNoteNum??0)==(noteInRowBegun.ProcNoteAtLoad?.ProcNoteNum??0))
			{
				return false;
			}
			string noteBegun=noteInRowBegun.NoteSaved;
			if(AutoNoteProcedures.HasPrompt(noteBegun)) {//filled by the same procedure; in the draft it is filled by the save
				noteBegun=AutoNoteProcedures.FillForProcedures(noteBegun,AutoNoteProcedures.GetProceduresForNote(noteInRow.ProcNum));
			}
			string draftNow=ProcNoteEditing.AddToDraft(noteBegun,draft,noteInRow.NoteSaved);
			if(draftNow==null) {
				return false;
			}
			draft=draftNow;
			_dictNoteDrafts[noteInRow.ProcNum]=draft;
			_dictNoteDraftsBegun[noteInRow.ProcNum]=noteInRow;
			NoteRow_ShowNote(noteInRow.ProcNum,draft);
			return true;
		}

		private void NoteRow_ShowRefusal(int rowIndex,string reason) {
			if(_toolTipNoteRow==null) {
				_toolTipNoteRow=new ToolTip();
			}
			Rectangle rectangle=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
			Point point=rectangle.Height>0 ? new Point(rectangle.Left,rectangle.Top) : gridProg.PointToClient(Cursor.Position);
			_toolTipNoteRow.Show(reason,gridProg,point,LayoutManager.Scale(4000));
		}

		///<summary>Creates the note box once, as a child of the grid, in the theme's font and colours. FB-3a: no strip under it.</summary>
		private void NoteRow_CreateControls() {
			if(_textNoteRow!=null) {
				return;
			}
			_fontNoteRow=new Font(UiTheme.FontGrid.FontFamily,LayoutManager.ScaleFontODZoom(UiTheme.FontGrid.SizeInPoints),UiTheme.FontGrid.Style);
			_textNoteRow=new ODtextBox();
			NoteRow_SetUpBox(_textNoteRow);
			_textNoteRow.ForeColor=UiTheme.Text;
			_textNoteMeasure=new ODtextBox();
			NoteRow_SetUpBox(_textNoteMeasure);
			_textNoteMeasure.TabStop=false;//never parented: its size never lays out the list again
			_timerNoteScroll=new Timer { Interval=250 };
			_timerNoteScroll.Tick+=timerNoteScroll_Tick;
			_textNoteRow.TextChanged+=textNoteRow_TextChanged;
			_textNoteRow.KeyDown+=textNoteRow_KeyDown;
			_textNoteRow.SelectionChanged+=(sender,e) => NoteRow_KeepCaretVisible();
			_textNoteRow.MouseWheel+=NoteRow_MouseWheel;
			NoteRow_AddBoxMenuItems();
			_toolTipNoteHint=new ToolTip();
			gridProg.Controls.Add(_textNoteRow);
			gridProg.Resize+=(sender,e) => NoteRow_Layout();
			gridProg.VertScrollChanged+=(sender,e) => NoteRow_Scrolled();
			gridProg.HorizScrolled+=(sender,e) => NoteRow_Scrolled();//FB-4b: Progress Notes narrower than its columns scrolls sideways
		}

		///<summary>FB-4e: the typing box's right-click menu: after the text box's own items (kept in their places, which it finds by index), Insert
		///Auto Note... (the composer, its text at the cursor) and Open Group Note... (the Group Note window, the note saved first).</summary>
		private void NoteRow_AddBoxMenuItems() {
			ContextMenuStrip contextMenuStrip=_textNoteRow.ContextMenuStrip;
			if(contextMenuStrip==null || _menuItemBoxGroupNote!=null) {
				return;
			}
			_menuItemBoxAutoNote=new ToolStripMenuItem(Lan.g(this,"Insert Auto Note..."),null,(sender,e) => NoteRow_InsertAutoNote());
			_menuItemBoxGroupNote=new ToolStripMenuItem(Lan.g(this,"Open Group Note..."),null,menuItemBoxGroupNote_Click);
			contextMenuStrip.Items.Add(new ToolStripSeparator());
			contextMenuStrip.Items.Add(NoteRow_CreateDictateItem());//SCRIBE-1c, ControlChart.Dictation.cs
			contextMenuStrip.Items.Add(_menuItemBoxAutoNote);
			contextMenuStrip.Items.Add(_menuItemBoxGroupNote);
			contextMenuStrip.Opening+=(sender,e) => {
				_menuItemBoxAutoNote.Enabled=_noteInRow!=null && _noteInRow.Check.CanEdit && !checkAudit.Checked;
				_menuItemBoxGroupNote.Enabled=_noteInRow!=null && !checkAudit.Checked;
				NoteRow_ShowDictateItem();
			};
		}

		///<summary>FB-4e: Open Group Note... on the typing box: the note saved (as a click elsewhere saves it), then the Group Note window on it, as
		///the list's item opens it.</summary>
		private void menuItemBoxGroupNote_Click(object sender,EventArgs e) {
			if(_noteInRow==null) {
				return;
			}
			long procNum=_noteInRow.ProcNum;
			if(!NoteRow_TryCommit()) {
				return;
			}
			int rowIndex=NoteRow_FindRowIndex(procNum);
			if(rowIndex<0) {
				return;
			}
			OpenProgNotesRow(rowIndex);
		}

		///<summary>FB-4a: the typing box and the box that lays notes out for the list, set up alike so they wrap alike: no border (the note looks as
		///the list draws it), no scroll bars (the box is always as tall as the whole note; only the list scrolls, owner, 2026-12-03).</summary>
		private void NoteRow_SetUpBox(ODtextBox textBox) {
			textBox.Multiline=true;
			textBox.WordWrap=true;
			textBox.BorderStyle=BorderStyle.None;
			textBox.ScrollBars=RichTextBoxScrollBars.None;
			textBox.Font=_fontNoteRow;
			textBox.Visible=false;
		}

		///<summary>FB-4a 2.1: a group note row's note as the box lays it out at width: its lines and places, and the box's height. Null for other rows
		///(drawn as before). The row's Note is what the list shows: the saved note, or the draft while one is held.</summary>
		private GridNoteLines NoteRow_GetNoteLines(GridRow gridRow,int width) {
			if(_textNoteMeasure==null || width<=0 || !(gridRow.Tag is DataRow dataRow) || ChartModules.GetRowType(dataRow,out long _)!=ProgNotesRowType.Proc
				|| dataRow["ProcCode"].ToString()!=ProcedureCodes.GroupProcCode)
			{
				return null;
			}
			string text=gridRow.Note??"";
			string key=width.ToString()+"\u0001"+text;
			if(_dictNoteLines.TryGetValue(key,out GridNoteLines gridNoteLinesKept)) {
				return gridNoteLinesKept;
			}
			if(_dictNoteLines.Count>500) {
				_dictNoteLines.Clear();
			}
			IntPtr handle=_textNoteMeasure.Handle;//made now if needed, so it can lay out
			if(_textNoteMeasure.Width!=width) {
				//never shown, the box does not lay its text out again when it is widened: it wraps where it is told, and its text is set again
				_textNoteMeasure.Width=width;
				_textNoteMeasure.RightMargin=width;
				_textNoteMeasure.Text="";
			}
			if(_textNoteMeasure.Text!=text.Replace("\r\n","\n")) {
				_textNoteMeasure.Text=text;
			}
			//the note area: the box's height and the row's line under it (the list draws that line on the area's last pixel)
			GridNoteLines gridNoteLines=new GridNoteLines(_fontNoteRow,NoteRow_GetBoxHeight(_textNoteMeasure)+1);
			string textBox=_textNoteMeasure.Text;//the box keeps line breaks as \n: its character indexes count them so
			int countLines=handle==IntPtr.Zero ? 0 : _textNoteMeasure.GetLineFromCharIndex(textBox.Length)+1;
			for(int i=0;i<countLines;i++) {
				int start=_textNoteMeasure.GetFirstCharIndexFromLine(i);
				if(start<0 || start>textBox.Length) {
					break;
				}
				int end=i+1<countLines ? _textNoteMeasure.GetFirstCharIndexFromLine(i+1) : textBox.Length;
				if(end<start) {
					end=textBox.Length;
				}
				string line=textBox.Substring(start,end-start).TrimEnd('\r','\n');
				if(line.Length==0) {
					continue;
				}
				gridNoteLines.ListLines.Add(new GridNoteLine(line,_textNoteMeasure.GetPositionFromCharIndex(start)));
			}
			_dictNoteLines[key]=gridNoteLines;
			return gridNoteLines;
		}

		///<summary>The box's bounds over the row's note span, inside the list's visible width (the note span runs past it when the columns are wider
		///than the list); its height is the row's note area. Empty when the row is not found.</summary>
		private Rectangle NoteRow_GetBoxBounds(int rowIndex) {
			Rectangle rectangle=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
			//FB-4a: the width the list lays the note out in, so the box wraps it alike (cut to the rows area by NoteRow_ClipTo when wider)
			rectangle.Width=Math.Max(1,gridProg.GetNoteLayoutWidth());
			return rectangle;
		}

		///<summary>FB-3a: gives the row's note area the height of the note's own lines in the box, no more (no blank line, no strip), however long
		///the note (the box never scrolls; the list does), and lays the box over it.</summary>
		private void NoteRow_Layout() {
			if(_noteInRow==null || _textNoteRow==null) {
				return;
			}
			int rowIndex=NoteRow_FindRowIndex(_noteInRow.ProcNum);
			if(rowIndex<0) {
				NoteRow_Close();
				return;
			}
			Rectangle rectangleBox=NoteRow_GetBoxBounds(rowIndex);
			if(_textNoteRow.Width!=rectangleBox.Width) {
				_textNoteRow.Width=rectangleBox.Width;//the lines wrap at the box's width before they are measured
			}
			gridProg.SetRowNoteEditing(gridProg.ListGridRows[rowIndex],NoteRow_GetBoxHeight()+1);//FB-4a: and the row's line under the box
			NoteRow_PlaceControls();
		}

		///<summary>FB-3a: the box's height for its text: the top of the line after the last character, plus one line and the borders. An empty note
		///is one line. Measured by the box itself (its handle is made if needed), so the height is exactly its wrapped lines.</summary>
		private int NoteRow_GetBoxHeight() {
			return NoteRow_GetBoxHeight(_textNoteRow);
		}

		///<summary>FB-4a: the height of textBox for its text (the typing box, or the box that lays notes out for the list: the same rule for both).</summary>
		private int NoteRow_GetBoxHeight(ODtextBox textBox) {
			IntPtr handle=textBox.Handle;//made now if the box was never shown, so it can measure
			int heightLine=_fontNoteRow.Height;
			int topFirst=Math.Max(0,textBox.GetPositionFromCharIndex(0).Y);
			int topLast=topFirst;
			if(textBox.TextLength>0) {
				topLast=Math.Max(topFirst,textBox.GetPositionFromCharIndex(textBox.TextLength).Y);
				if(handle!=IntPtr.Zero && textBox.Text.EndsWith("\n",StringComparison.Ordinal)) {
					//a note ending in a new line: its empty last line is where the cursor goes, so it counts
					topLast=Math.Max(topLast,textBox.GetPositionFromCharIndex(textBox.TextLength-1).Y+heightLine);
				}
			}
			int heightBorders=textBox.BorderStyle==BorderStyle.None ? 0 : 2*SystemInformation.BorderSize.Height;
			return topLast+heightLine+topFirst+heightBorders;
		}

		///<summary>FB-3a: the cursor index for a click at point (in the box's coordinates): the character the click is on, after it when the click is
		///on its right half, and the end of the line when the click is past it.</summary>
		private int NoteRow_GetCaretIndexAt(Point point) {
			if(_textNoteRow.TextLength==0) {
				return 0;
			}
			int index=_textNoteRow.GetCharIndexFromPosition(point);
			index=Math.Max(0,Math.Min(index,_textNoteRow.TextLength));
			if(index>=_textNoteRow.TextLength) {
				return _textNoteRow.TextLength;
			}
			char character=_textNoteRow.Text[index];
			if(character=='\r' || character=='\n') {
				return index;//past the end of its line: the line's end
			}
			Point pointChar=_textNoteRow.GetPositionFromCharIndex(index);
			int widthChar=TextRenderer.MeasureText(character.ToString(),_fontNoteRow,new Size(int.MaxValue,int.MaxValue),
				TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width;
			if(index+1<=_textNoteRow.TextLength) {
				Point pointNext=_textNoteRow.GetPositionFromCharIndex(Math.Min(index+1,_textNoteRow.TextLength));
				if(pointNext.Y==pointChar.Y && pointNext.X>pointChar.X) {
					widthChar=pointNext.X-pointChar.X;
				}
			}
			if(point.X>pointChar.X+widthChar/2) {
				return index+1;
			}
			return index;
		}

		///<summary>Lays the box over the row's note span where the row is now (after a scroll too), clipped to the list's rows area so it never
		///covers the title, the headers or the scroll bars.</summary>
		private void NoteRow_PlaceControls() {
			if(_noteInRow==null || _textNoteRow==null) {
				return;
			}
			int rowIndex=NoteRow_FindRowIndex(_noteInRow.ProcNum);
			if(rowIndex<0) {
				return;
			}
			Rectangle rectangle=NoteRow_GetBoxBounds(rowIndex);
			//FB-4a: the note area less its last pixel, the row's line, which the box leaves showing
			_textNoteRow.Bounds=new Rectangle(rectangle.Left,rectangle.Top,rectangle.Width,Math.Max(_fontNoteRow.Height,rectangle.Height-1));
			NoteRow_ClipTo(_textNoteRow,gridProg.GetRowsArea());
		}

		///<summary>Shows only the part of control inside the list's rows area (its Region; the old one is disposed).</summary>
		private static void NoteRow_ClipTo(Control control,Rectangle rectangleRows) {
			Rectangle rectangleVisible=Rectangle.Intersect(control.Bounds,rectangleRows);
			rectangleVisible.Offset(-control.Left,-control.Top);
			Region regionOld=control.Region;
			control.Region=new Region(rectangleVisible.Width>0 && rectangleVisible.Height>0 ? rectangleVisible : Rectangle.Empty);
			regionOld?.Dispose();
		}

		///<summary>Scrolls the Progress Notes list so the line with the cursor is in view, only as far as needed. FB-3a: never while the box opens
		///at a click, so the list does not move.</summary>
		private void NoteRow_KeepCaretVisible() {
			if(_isNoteRowOpening || _noteInRow==null || _textNoteRow==null || !_textNoteRow.Visible) {
				return;
			}
			int indexChar=Math.Min(_textNoteRow.SelectionStart,Math.Max(0,_textNoteRow.TextLength-1));
			int topCaret=_textNoteRow.Top+_textNoteRow.GetPositionFromCharIndex(indexChar).Y;
			int bottomCaret=topCaret+_fontNoteRow.Height;
			Rectangle rectangleRows=gridProg.GetRowsArea();
			_isNoteRowScrollingItself=true;//FB-4a: the box moves with the list (NoteRow_Scrolled)
			try {
				if(bottomCaret>rectangleRows.Bottom) {
					gridProg.ScrollValue+=bottomCaret-rectangleRows.Bottom;
				}
				else if(topCaret<rectangleRows.Top) {
					gridProg.ScrollValue-=rectangleRows.Top-topCaret;
				}
			}
			finally {
				_isNoteRowScrollingItself=false;
			}
		}

		///<summary>FB-4a 2.2: the list scrolled. The box steps aside while it scrolls (the list draws the unsaved text, which looks the same), and
		///comes back with its cursor a quarter second after the last step. A scroll the note's own typing made moves the box with it.</summary>
		private void NoteRow_Scrolled() {
			if(_noteInRow==null || _textNoteRow==null) {
				return;
			}
			if(_isNoteRowScrollingItself || (!_textNoteRow.Visible && !_isNoteRowScrollHidden)) {
				NoteRow_PlaceControls();
				return;
			}
			if(!_isNoteRowScrollHidden) {
				_selectionStartBeforeScroll=_textNoteRow.SelectionStart;
				_selectionLengthBeforeScroll=_textNoteRow.SelectionLength;
				_isNoteRowScrollHidden=true;
				bool hadFocus=_textNoteRow.ContainsFocus;
				_textNoteRow.Visible=false;
				if(hadFocus && gridProg.CanFocus) {
					gridProg.Focus();//the wheel goes on scrolling the list
				}
			}
			_timerNoteScroll.Stop();
			_timerNoteScroll.Start();
		}

		private void timerNoteScroll_Tick(object sender,EventArgs e) {
			_timerNoteScroll.Stop();
			if(!_isNoteRowScrollHidden) {
				return;
			}
			_isNoteRowScrollHidden=false;
			if(_noteInRow==null) {
				return;
			}
			NoteRow_PlaceControls();
			_isNoteRowOpening=true;//the cursor goes back where it was without scrolling the list
			try {
				_textNoteRow.Visible=true;
				_textNoteRow.Focus();
				_textNoteRow.Select(Math.Min(_selectionStartBeforeScroll,_textNoteRow.TextLength),_selectionLengthBeforeScroll);
			}
			finally {
				_isNoteRowOpening=false;
			}
		}

		///<summary>The wheel over the box scrolls the list, as over its rows (the box has no scroll of its own).</summary>
		private void NoteRow_MouseWheel(object sender,MouseEventArgs e) {
			int linesPerNotch=Math.Max(1,SystemInformation.MouseWheelScrollLines);
			gridProg.ScrollValue-=e.Delta*linesPerNotch*_fontNoteRow.Height/120;
		}

		///<summary>FB-3a: the Signed column's cell says Unsaved while a draft is held, else what the fill put there (NoteRow_GetSignedText).</summary>
		private void NoteRow_UpdateState() {
			if(_noteInRow==null || _indexColumnSigned<0) {
				return;
			}
			int rowIndex=NoteRow_FindRowIndex(_noteInRow.ProcNum);
			if(rowIndex<0 || !(gridProg.ListGridRows[rowIndex].Tag is DataRow dataRow)) {
				return;
			}
			GridRow gridRow=gridProg.ListGridRows[rowIndex];
			if(_indexColumnSigned>=gridRow.Cells.Count) {
				return;
			}
			string text=NoteRow_GetSignedText(dataRow);
			if(gridRow.Cells[_indexColumnSigned].Text!=text) {
				gridRow.Cells[_indexColumnSigned].Text=text;
				gridProg.Invalidate();
			}
		}

		///<summary>Closes the box without saving; the draft, if any, stays in memory with its procedure.</summary>
		private void NoteRow_Close() {
			if(_noteInRow==null) {
				return;
			}
			_noteInRow=null;
			_isNoteRowScrollHidden=false;
			_timerNoteScroll?.Stop();
			bool hadFocus=_textNoteRow.ContainsFocus;
			_textNoteRow.Visible=false;
			gridProg.SetRowNoteEditing(null,0);
			if(hadFocus && gridProg.CanFocus) {
				gridProg.Focus();
			}
		}

		///<summary>FB-4a: the list shows text as the procedure's note (the saved note after Esc, or after a draft typed back to it).</summary>
		private void NoteRow_ShowNote(long procNum,string text) {
			int rowIndex=NoteRow_FindRowIndex(procNum);
			if(rowIndex>=0) {
				gridProg.ListGridRows[rowIndex].Note=text??"";
			}
		}

		private void NoteRow_ReselectAndOpen(long procNum) {
			int rowIndex=NoteRow_FindRowIndex(procNum);
			if(rowIndex<0) {
				return;
			}
			gridProg.SetAll(false);
			gridProg.SetSelected(rowIndex,true);
			NoteRow_Open(rowIndex);
		}

		private void NoteRow_DisposeControls() {
			_toolTipNoteRow?.Dispose();
			_toolTipNoteHint?.Dispose();
			_timerNoteScroll?.Dispose();
			_textNoteMeasure?.Dispose();
			_fontNoteRow?.Dispose();
			_textNoteRow?.Region?.Dispose();//the clip region of NoteRow_ClipTo
		}
		#endregion Open, layout, close

		#region Typing
		private void textNoteRow_TextChanged(object sender,EventArgs e) {
			if(_isNoteRowSetting || _noteInRow==null || !_noteInRow.Check.CanEdit) {
				return;
			}
			if(ProcNoteEditing.IsSaveNeeded(_noteInRow.NoteSaved,_textNoteRow.Text)) {
				_dictNoteDrafts[_noteInRow.ProcNum]=_textNoteRow.Text;
				_dictNoteDraftsBegun.TryAdd(_noteInRow.ProcNum,_noteInRow);
			}
			else {
				NoteRow_DropDraft(_noteInRow.ProcNum);
			}
			int rowIndexTyped=NoteRow_FindRowIndex(_noteInRow.ProcNum);
			if(rowIndexTyped>=0) {
				gridProg.ListGridRows[rowIndexTyped].Note=_textNoteRow.Text;//FB-4a: the list draws what is typed when the box steps aside
			}
			NoteRow_UpdateState();
			NoteRow_Layout();
			NoteRow_KeepCaretVisible();
		}

		private void textNoteRow_KeyDown(object sender,KeyEventArgs e) {
			if(_noteInRow==null || NoteRow_DictateKeyDown(e)) {
				return;
			}
			if(e.KeyCode==Keys.Enter && e.Control) {
				e.SuppressKeyPress=true;
				e.Handled=true;
				NoteRow_Save();
				return;
			}
			if(e.KeyCode==Keys.Escape) {
				e.SuppressKeyPress=true;
				e.Handled=true;
				long procNum=_noteInRow.ProcNum;
				NoteRow_DropDraft(procNum);//Esc: the draft is dropped and the saved note shown
				NoteRow_DictationsDropped(procNum);
				NoteRow_ShowNote(procNum,_noteInRow.NoteStored);
				NoteRow_Close();
			}
		}

		///<summary>Auto Note...: the composer, as Procedure Info's button; the composed text goes in at the cursor.</summary>
		private void NoteRow_InsertAutoNote() {
			if(_noteInRow==null || !_noteInRow.Check.CanEdit) {
				return;
			}
			FrmAutoNoteCompose frmAutoNoteCompose=new FrmAutoNoteCompose();
			frmAutoNoteCompose.ListProceduresNote=AutoNoteProcedures.GetProceduresForNote(_noteInRow.ProcNum);//AUTONOTE-PROCS
			frmAutoNoteCompose.ShowDialog();
			if(!frmAutoNoteCompose.IsDialogOK || _noteInRow==null) {
				return;
			}
			_textNoteRow.SelectedText=frmAutoNoteCompose.StrCompletedNote;
			_textNoteRow.Focus();
		}

		///<summary>Edit Auto Note: completes the prompts, as Procedure Info's button.</summary>
		private void NoteRow_EditAutoNote() {
			if(_noteInRow==null || !_noteInRow.Check.CanEdit || !ProcNoteEditing.HasAutoNotePrompts(_textNoteRow.Text)) {
				return;
			}
			FrmAutoNoteCompose frmAutoNoteCompose=new FrmAutoNoteCompose();
			frmAutoNoteCompose.StrMainTextNote=_textNoteRow.Text;
			frmAutoNoteCompose.ListProceduresNote=AutoNoteProcedures.GetProceduresForNote(_noteInRow.ProcNum);//AUTONOTE-PROCS
			frmAutoNoteCompose.ShowDialog();
			if(frmAutoNoteCompose.IsDialogOK && _noteInRow!=null) {
				_textNoteRow.Text=frmAutoNoteCompose.StrCompletedNote;
				_textNoteRow.Select(_textNoteRow.TextLength,0);
				NoteRow_KeepCaretVisible();
			}
		}

		///<summary>ProcPromptForAutoNote: each [[auto note]] in the note is composed in turn, as Procedure Info's PromptForAutoNotes.</summary>
		private void NoteRow_PromptForAutoNotes() {
			List<Match> listMatches=Regex.Matches(_textNoteRow.Text,@"\[\[.+?\]\]").OfType<Match>().ToList();
			listMatches.RemoveAll(x => AutoNotes.GetByTitle(x.Value.TrimStart('[').TrimEnd(']'))=="");
			int location=0;
			for(int i=0;i<listMatches.Count;i++) {
				string note=AutoNotes.GetByTitle(listMatches[i].Value.TrimStart('[').TrimEnd(']'));
				int matchLocation=_textNoteRow.Text.IndexOf(listMatches[i].Value,location,StringComparison.Ordinal);
				if(matchLocation<0) {
					continue;
				}
				FrmAutoNoteCompose frmAutoNoteCompose=new FrmAutoNoteCompose();
				frmAutoNoteCompose.StrMainTextNote=note;
				if(_noteInRow!=null) {
					frmAutoNoteCompose.ListProceduresNote=AutoNoteProcedures.GetProceduresForNote(_noteInRow.ProcNum);//AUTONOTE-PROCS
				}
				frmAutoNoteCompose.ShowDialog();
				if(!frmAutoNoteCompose.IsDialogOK || _noteInRow==null) {
					location=matchLocation+listMatches[i].Value.Length;
					continue;
				}
				location=matchLocation+frmAutoNoteCompose.StrCompletedNote.Replace("\r\n","\n").Length;
				string text=_textNoteRow.Text;
				_textNoteRow.Text=text.Substring(0,matchLocation)+frmAutoNoteCompose.StrCompletedNote+text.Substring(matchLocation+listMatches[i].Value.Length);
			}
		}

		///<summary>Append... on a locked procedure: Open Dental's append window, a new procnote row.</summary>
		private void NoteRow_Append() {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(_noteInRow==null) {
				return;
			}
			Procedure procedure=ProcNoteEditing.LoadProcedure(_noteInRow.ProcNum);
			if(procedure==null) {
				return;
			}
			using FormProcNoteAppend formProcNoteAppend=new FormProcNoteAppend();
			formProcNoteAppend.ProcedureCur=procedure;
			formProcNoteAppend.ShowDialog();
			if(formProcNoteAppend.DialogResult==DialogResult.OK) {
				NoteRow_Close();
				FillProgNotes(retainToothSelection:true);
			}
		}
		#endregion Typing

		#region Saving
		///<summary>Saves the open note's draft, if any, and closes the box. False when the user cancelled a question or the save was refused: the
		///box stays open with its draft.</summary>
		private bool NoteRow_TryCommit() {
			if(_noteInRow==null) {
				return true;
			}
			if(!_dictNoteDrafts.ContainsKey(_noteInRow.ProcNum)) {
				if(_noteInRow.NoteStored!=_noteInRow.NoteSaved) {//typed back to what it began from, and somebody else has saved another one
					NoteRow_ShowNote(_noteInRow.ProcNum,_noteInRow.NoteStored);
				}
				NoteRow_Close();
				return true;
			}
			return NoteRow_Save();
		}

		///<summary>Ctrl+Enter, or leaving the row: saves through ProcNoteEditing.Save, with Procedure Info's questions (a cleared signature of another
		///user, Procedure Note Merge) and its alerts and audit entries. Then the row is refreshed in place (FillProgNotes, same patient).</summary>
		private bool NoteRow_Save() {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(_noteInRow==null) {
				return true;
			}
			NoteInRowState noteInRow=_noteInRow;
			string draft=_textNoteRow.Text;
			if(noteInRow.Check.CanEdit && AutoNoteProcedures.HasPrompt(draft)
				&& string.IsNullOrEmpty(noteInRow.SignatureLoaded) && string.IsNullOrEmpty(noteInRow.Signature2Loaded))
			{
				//AUTONOTE-PROCS: a Completed Procedures prompt still in the note is filled when an attached procedure is complete by now (never in a
				//signed note: the program does not change one)
				draft=AutoNoteProcedures.FillForProcedures(draft,AutoNoteProcedures.GetProceduresForNote(noteInRow.ProcNum));
			}
			if(!noteInRow.Check.CanEdit || !ProcNoteEditing.IsSaveNeeded(noteInRow.NoteSaved,draft)) {
				NoteRow_DropDraft(noteInRow.ProcNum);
				NoteRow_DictationsDropped(noteInRow.ProcNum);
				NoteRow_ShowNote(noteInRow.ProcNum,noteInRow.NoteStored);
				NoteRow_Close();
				return true;
			}
			long userNum=Security.CurUser.UserNum;
			Procedure procedureLoaded=new Procedure { UserNum=noteInRow.UserNumLoaded,Signature=noteInRow.SignatureLoaded,
				UserNum2=noteInRow.UserNum2Loaded,Signature2=noteInRow.Signature2Loaded };
			//Every other signer whose signature the edit clears (a group note's co-signer too, 3.6): asked once, alerted after the save.
			List<long> listSignersCleared=ProcNoteEditing.GetOtherSignersCleared(procedureLoaded,userNum);
			if(listSignersCleared.Count>0 && !MsgBox.Show(this,MsgBoxButtons.OKCancel,
				"Saving this note removes another user's signature from it. Continue?"))
			{
				return false;
			}
			ProcNote procNoteAtLoad=noteInRow.ProcNoteAtLoad;
			List<string> listLogTexts=new List<string>();
			List<long> listUserNumsToAlert=new List<long>(listSignersCleared);
			ProcNoteMergeSent procNoteMergeSent=null;
			for(int attempt=0;attempt<2;attempt++) {
				ProcNoteSaveResult result=ProcNoteEditing.Save(noteInRow.ProcNum,procNoteAtLoad,draft,userNum,checkAudit.Checked,procNoteMergeSent);
				switch(result.Status) {
					case ProcNoteSaveStatus.Saved:
					case ProcNoteSaveStatus.NothingToSave:
						NoteRow_DictationsSaved(noteInRow.ProcNum,result.Procedure.Note);
						NoteRow_AfterSave(noteInRow,result.Procedure,listLogTexts,listUserNumsToAlert);
						return true;
					case ProcNoteSaveStatus.Deleted:
						NoteRow_Close();
						if(!NoteRow_GiveUpDraft(noteInRow.ProcNum,result.Reason,"")) {
							MessageBox.Show(this,result.Reason);
						}
						FillProgNotes(retainToothSelection:true);
						return true;
					case ProcNoteSaveStatus.Refused:
					case ProcNoteSaveStatus.Invalid:
						if(result.IsMaybeSaved) {
							_hashSetProcNumsMaybeSaved.Add(noteInRow.ProcNum);
						}
						MessageBox.Show(this,result.Reason);
						return false;
					case ProcNoteSaveStatus.MergeNeeded:
						if(attempt>0) {
							MsgBox.Show(this,"Another user saved this note again. Please review it and save again.");
							return false;
						}
						if(!NoteRow_Merge(noteInRow,result.ProcNoteNewer,ref draft,listLogTexts,listUserNumsToAlert,out bool isKeepTheirs,out ProcNoteMergeChoice choice)) {
							return false;
						}
						procNoteMergeSent=new ProcNoteMergeSent(noteInRow.ProcNoteAtLoad?.ProcNoteNum??0,result.ProcNoteNewer.ProcNoteNum,
							choice);
						if(isKeepTheirs) {
							if(ProceduresArea.IsOn()) {//MA-ROUTE-PROC: nothing of the note is saved; the API logs the choice
								result=ProcNoteEditing.Save(noteInRow.ProcNum,procNoteAtLoad,draft,userNum,checkAudit.Checked,procNoteMergeSent);
								if(result.Status!=ProcNoteSaveStatus.NothingToSave) {
									MessageBox.Show(this,result.Reason);
									return false;
								}
							}
							NoteRow_DropDraft(noteInRow.ProcNum);
							NoteRow_DictationsDropped(noteInRow.ProcNum);
							NoteRow_AfterSave(noteInRow,result.Procedure,listLogTexts,listUserNumsToAlert);
							return true;
						}
						procNoteAtLoad=result.ProcNoteNewer;
						break;
				}
			}
			return false;
		}

		///<summary>Procedure Note Merge, as Procedure Info's NoteMerge_TryResolve: Keep Mine, Keep Theirs, Save Merged or Cancel. False for Cancel.
		///draft becomes the text to save.</summary>
		private bool NoteRow_Merge(NoteInRowState noteInRow,ProcNote procNoteNow,ref string draft,List<string> listLogTexts,
			List<long> listUserNumsToAlert,out bool isKeepTheirs,out ProcNoteMergeChoice choice)
		{
			isKeepTheirs=false;
			choice=ProcNoteMergeChoice.Cancel;
			bool isTheirsSigned=!string.IsNullOrEmpty(procNoteNow.Signature);
			bool canEditTheirs;
			if(noteInRow.IsGroupNote) {//3.6: the Group Note window's rule for the newer note
				canEditTheirs=GroupNoteSignatures.CanEditNoteText(Security.IsAuthorized(EnumPermType.GroupNoteEditSigned,true),Security.CurUser.UserNum,
					procNoteNow.UserNum,!isTheirsSigned,procNoteNow.UserNum2,string.IsNullOrEmpty(procNoteNow.Signature2));
			}
			else {
				canEditTheirs=ProcNoteMerges.CanEditProcNote(Security.IsAuthorized(EnumPermType.ProcedureNoteFull,true),
					Security.IsAuthorized(EnumPermType.ProcedureNoteUser,true),Security.CurUser.UserNum,procNoteNow.UserNum,!isTheirsSigned);
			}
			bool canChangeText=ProcNoteMerges.CanChangeText(true,canEditTheirs);
			FrmProcNoteMerge frmProcNoteMerge=new FrmProcNoteMerge(procNoteNow.Note,Userods.GetName(procNoteNow.UserNum),procNoteNow.EntryDateTime,
				isTheirsSigned,draft,ProcNoteMerges.GetMergedDefault(procNoteNow.Note,noteInRow.NoteSaved,draft),false,canChangeText);
			frmProcNoteMerge.ShowDialog();
			choice=frmProcNoteMerge.MergeChoice;
			if(choice==ProcNoteMergeChoice.Cancel || !ProcNoteMerges.IsChoiceAllowed(choice,canChangeText)) {
				return false;
			}
			listLogTexts.Add(ProcNoteMerges.GetLogText(choice,
				ProcedureCodes.GetStringProcCode(noteInRow.CodeNum,doThrowIfMissing:false)+" "+noteInRow.ProcDate.ToShortDateString(),
				Userods.GetName(procNoteNow.UserNum)));
			listUserNumsToAlert.AddRange(ProcNoteMerges.GetTheirSignersToAlert(choice,procNoteNow,new List<long> { Security.CurUser.UserNum }));
			if(choice==ProcNoteMergeChoice.KeepTheirs) {
				isKeepTheirs=true;
				return true;
			}
			draft=ProcNoteMerges.GetResultText(choice,procNoteNow.Note,draft,frmProcNoteMerge.NoteMerged);
			return true;
		}

		///<summary>After a save: the signature-cleared alerts (when the signer subscribes) and the merge audit entries, as Procedure Info writes them;
		///the draft dropped, the box closed and the row refreshed.</summary>
		private void NoteRow_AfterSave(NoteInRowState noteInRow,Procedure procedure,List<string> listLogTexts,List<long> listUserNumsToAlert) {
			if(ProceduresArea.IsOn()) {//MA-ROUTE-PROC: the API alerted the signers and wrote the merge's log line with the note
				listLogTexts=new List<string>();
				listUserNumsToAlert=new List<long>();
			}
			List<long> listUserNums=listUserNumsToAlert.Distinct().Where(x => x!=0 && x!=Security.CurUser.UserNum).ToList();
			for(int i=0;i<listUserNums.Count;i++) {
				if(!AlertSubs.GetAllAlertTypesForUser(listUserNums[i]).Contains(AlertType.SignatureCleared)) {
					continue;
				}
				string procCode=ProcedureCodes.GetStringProcCode(noteInRow.CodeNum,doThrowIfMissing:false);
				string alertDescription="Procedure Note Changed for PatNum: "+noteInRow.PatNum.ToString()
					+" Date: "+noteInRow.ProcDate.ToShortDateString()
					+" Procedure Code: "+procCode;
				if(noteInRow.IsGroupNote) {//3.6: the Group Note window's texts, the co-signer's its own
					Procedure procedureOld=new Procedure { PatNum=noteInRow.PatNum,ProcDate=noteInRow.ProcDate,ProvNum=noteInRow.ProvNum,
						CodeNum=noteInRow.CodeNum,UserNum=noteInRow.UserNumLoaded,UserNum2=noteInRow.UserNum2Loaded };
					bool isSecondSigner=listUserNums[i]==noteInRow.UserNum2Loaded && listUserNums[i]!=noteInRow.UserNumLoaded;
					alertDescription=GroupNoteSignatures.GetSignatureClearedAlertText(procedureOld,procCode,Providers.GetAbbr(noteInRow.ProvNum),isSecondSigner);
				}
				AlertItems.Insert(new AlertItem {
					Actions=ActionType.MarkAsRead | ActionType.Delete,
					Description=Lans.g("Procedures",alertDescription),
					Severity=SeverityType.Low,
					Type=AlertType.SignatureCleared,
					UserNum=listUserNums[i],
					ClinicNum=procedure?.ClinicNum??0,
				});
			}
			bool isComplete=noteInRow.IsGroupNote
				? GroupNotes.IsTreatedAsComplete(ProcNoteEditing.GetGroupProcStats(noteInRow.ProcNum))
				: ProcNoteMerges.IsCompleteStatus(noteInRow.ProcStatus);
			EnumPermType permType=ProcNoteMerges.GetLogPermission(isComplete);
			for(int i=0;i<listLogTexts.Count;i++) {
				SecurityLogs.MakeLogEntry(permType,noteInRow.PatNum,listLogTexts[i],noteInRow.ProcNum,DateTime.MinValue);
			}
			NoteRow_DropDraft(noteInRow.ProcNum);
			NoteRow_Close();
			FillProgNotes(retainToothSelection:true);
		}
		#endregion Saving

		#region New group note
		///<summary>FB-4a 2.5: the group note just made from the right-click menu opens the Group Note window (Auto Note, the procedures attached, Add
		///and Remove), as in Open Dental: OK keeps it, Cancel removes it (the window's own Cancel). Kept, the notes copied into it leave their
		///procedures when ProcGroupNoteDoesAggregate is on (unsigned notes only, of the procedures still attached).</summary>
		private void NoteRow_OpenNewGroupNote(Procedure procedureGroup,List<ProcGroupItem> listProcGroupItems,List<Procedure> listProcedures) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			using FormProcGroup formProcGroup=new FormProcGroup();
			formProcGroup.ProcedureGroup=procedureGroup;
			formProcGroup.ListProcGroupItems=listProcGroupItems;
			formProcGroup.ListProcedures=listProcedures;
			formProcGroup.ShowDialog();
			if(formProcGroup.DialogResult==DialogResult.OK) {
				GroupNoteL.Kept(procedureGroup,listProcedures);
			}
			ModuleSelected(Pd.PatNum);
		}
		#endregion New group note
	}
}
