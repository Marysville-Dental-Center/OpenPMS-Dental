using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {

	public partial class FormAutoNoteEdit :FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public bool IsNew;
		public AutoNote AutoNoteCur;
		private int _textSelectionStartNum;
		private List<AutoNoteControl> _listAutoNoteControls;
		///<summary>AUTONOTE-ARRIVE: says how to type the procedure codes; disposed when the window closes.</summary>
		private readonly ToolTip _toolTip=new ToolTip();
		///<summary>As loaded.</summary>
		private AutoNote _autoNoteOld;
		///<summary>As loaded.</summary>
		private string _procCodesOld="";

		public FormAutoNoteEdit() {
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<AutoNote>(textBoxAutoNoteName,nameof(AutoNote.AutoNoteName));
			_textLimits.Set<AutoNote>(textMain,nameof(AutoNote.MainText));
			Lan.F(this);
			FormClosed+=(sender,e) => _toolTip.Dispose();
		}

		private void FormAutoNoteEdit_Load(object sender, EventArgs e) {
			//Stopped half-way, the box of the note's text was empty, and Save would store it so.
			if(!TaskSideWindows.TryRead(this,FillWindow)) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			if(Security.IsAuthorized(EnumPermType.AutoNoteQuickNoteEdit,true)) {//user has permission to edit auto notes
				gridMain.CellDoubleClick+=new ODGridClickEventHandler(gridMain_CellDoubleClick);
			}
			else {
				butAdd.Enabled=false;
				butDelete.Enabled=false;
				butSave.Enabled=false;
				textMain.ReadOnly=true;
				textMain.BackColor=SystemColors.Window;
				textBoxAutoNoteName.ReadOnly=true;
				textBoxAutoNoteName.BackColor=SystemColors.Window;
				butProcCodes.Visible=false;
				textProcCodes.ReadOnly=true;
				textProcCodes.BackColor=CodeBase.UiTheme.SurfaceRaised;//as the boxes above (SystemColors.Window, SurfaceRaised's partner)
			}
			_autoNoteOld=OpenPmsDentalBusiness.Api.SetupLists.SetupListRefusal.CopyOf(AutoNoteCur);
			textBoxAutoNoteName.Text=AutoNoteCur.AutoNoteName;
			//AUTONOTE-ARRIVE: the procedure codes this auto note goes with; the visit's group note gets it when the patient arrives
			if(!IsNew) {
				_procCodesOld=AutoNoteProcCodes.GetForAutoNote(AutoNoteCur.AutoNoteNum);
				textProcCodes.Text=_procCodesOld;
			}
			_toolTip.SetToolTip(textProcCodes,Lan.g(this,"Codes and ranges separated by commas, like D2330-D2394, D2950. When a patient with one of "
				+"these procedures is marked arrived, this auto note goes into the visit's group note, once."));
			_toolTip.SetToolTip(butProcCodes,Lan.g(this,"Choose codes from the Procedure Codes list"));
			textMain.Text=AutoNoteCur.MainText;
			FillGrid();
		}

		///<summary></summary>
		private void FillGrid() {
			AutoNoteControls.RefreshCache();
			_listAutoNoteControls=AutoNoteControls.GetDeepCopy(false);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn("",100);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			//AUTONOTE-PROCS: the built-in Completed Procedures prompt first, unless the practice has a prompt of its own by that name
			if(!_listAutoNoteControls.Exists(x => x.Descript==AutoNoteProcedures.PROMPT_NAME)) {
				row=new GridRow();
				row.Cells.Add(AutoNoteProcedures.PROMPT_NAME);
				row.Tag=null;
				gridMain.ListGridRows.Add(row);
			}
			for(int i=0;i<_listAutoNoteControls.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listAutoNoteControls[i].Descript);  
				row.Tag=_listAutoNoteControls[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(!(gridMain.ListGridRows[e.Row].Tag is AutoNoteControl autoNoteControl)) {
				//AUTONOTE-PROCS: the built-in prompt has nothing to edit
				MsgBox.Show(this,"Completed Procedures is built in. It lists the completed procedures attached to the note, one per line, as an "
					+"appointment shows them (#4-MO-CompP2). While none is complete, it stays in the note and fills in when they are set complete.");
				return;
			}
			using FormAutoNoteControlEdit formAutoNoteControlEdit=new FormAutoNoteControlEdit();
			formAutoNoteControlEdit.AutoNoteControlCur=autoNoteControl;
			formAutoNoteControlEdit.ShowDialog();
			if(formAutoNoteControlEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillGrid();
		}

		///<summary>CODES-SEVERAL (docs/specs/choose-several-codes.md): the codes chosen in the list, behind what the box has.</summary>
		private void butProcCodes_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.CanAllowMultipleSelections=true;
			if(formProcCodes.ShowDialog()!=DialogResult.OK) {
				return;
			}
			string procCodes=AutoNoteProcCodes.AddCodes(textProcCodes.Text,formProcCodes.ListProcedureCodesSelected.ConvertAll(x => x.ProcCode),out string errorProcCodes);
			if(procCodes==null) {
				MsgBox.Show(errorProcCodes);
				textProcCodes.Focus();
				return;
			}
			textProcCodes.Text=procCodes;
		}

		private void butAdd_Click(object sender,EventArgs e) {
			using FormAutoNoteControlEdit formAutoNoteControlEdit=new FormAutoNoteControlEdit();
			AutoNoteControl autoNoteControl=new AutoNoteControl();
			autoNoteControl.ControlType="Text";
			formAutoNoteControlEdit.AutoNoteControlCur=autoNoteControl;
			formAutoNoteControlEdit.IsNew=true;
			formAutoNoteControlEdit.ShowDialog();
			if(formAutoNoteControlEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillGrid();
		}

		///<summary>At the cursor, also before the last character (a full stop, for example); at the end when the cursor is there.</summary>
		public static string InsertAt(string text,int index,string inserted) {
			return text.Insert(Math.Min(index,text.Length),inserted);
		}

		private void butInsert_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"Please select a prompt first.");
				return;
			}
			string fieldStr=AutoNoteProcedures.PROMPT_NAME;//AUTONOTE-PROCS: the built-in prompt's row has no AutoNoteControl
			if(gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag is AutoNoteControl autoNoteControl) {
				fieldStr=autoNoteControl.Descript;
			}
			textMain.Text=InsertAt(textMain.Text,_textSelectionStartNum,"[Prompt:\""+fieldStr+"\"]");
			textMain.Select(_textSelectionStartNum+fieldStr.Length+11,0);
			textMain.Focus();
		}

		private void textMain_Leave(object sender,EventArgs e) {
			_textSelectionStartNum=textMain.SelectionStart;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			List<SheetFieldDef> listSheetFieldDefs=new List<SheetFieldDef>();
			if(!IsNew) {
				listSheetFieldDefs=SheetFieldDefs.GetForAutoNote(AutoNoteCur.AutoNoteNum);
			}
			if(listSheetFieldDefs.Count>0) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"There are sheet field definitions associated with this autonote. Delete this autonote and the associated fields?")) {
					return;
				}
				for(int i=0;i<listSheetFieldDefs.Count && OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.IsDirect();i++) {//else the OpenPMS API, with the note
					SheetFieldDefs.Delete(listSheetFieldDefs[i].SheetFieldDefNum);
				}
			}
			else if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this autonote?")){
				return;
			}
			if(IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!SetupSaveL.TrySave(() => AutoNotes.Delete(AutoNoteCur.AutoNoteNum))) {
				return;
			}
			DataValid.SetInvalid(InvalidType.AutoNotes);
			if(listSheetFieldDefs.Count>0) {
				DataValid.SetInvalid(InvalidType.Sheets);//Otherwise a sheet filled here before the next refresh still has the deleted field.
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			string procCodes=AutoNoteProcCodes.Tidy(textProcCodes.Text,out string errorProcCodes);//AUTONOTE-ARRIVE
			if(procCodes==null) {
				MsgBox.Show(errorProcCodes);
				textProcCodes.Focus();
				return;
			}
			AutoNoteCur.AutoNoteName=textBoxAutoNoteName.Text;
			AutoNoteCur.MainText=textMain.Text;
			//AUTONOTE-ARRIVE: with its procedure codes
			if(!SetupSaveL.TrySave(() => AutoNotes.SaveWithProcCodes(AutoNoteCur,IsNew ? null : _autoNoteOld,procCodes,_procCodesOld),AutoNoteCur,_autoNoteOld)) {
				return;
			}
			DataValid.SetInvalid(InvalidType.AutoNotes);
			DialogResult=DialogResult.OK;
		}

	}
}