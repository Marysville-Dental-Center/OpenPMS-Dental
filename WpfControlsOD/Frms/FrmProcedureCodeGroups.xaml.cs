// SEAT-DATE-3 (docs/specs/seat-date-claims.md, section 6): the code groups window, opened by Edit... on a setting of the type ProcedureCodeGroups
// (Workflow Setup's Settings: which seat codes release which preparation codes for the claims dated on the seat). A grid of the groups (Name,
// Preparation codes, Seat codes) typed in place, Add and Delete, a button under each code column that adds the codes picked in Procedure Codes
// (selection mode, several at once) to the selected group, and OK, which takes the groups only when ProcedureCodeGroupsEditor's checks pass; what
// is wrong is listed under the grid by group, and those groups' rows are drawn in the danger colour. The logic is ProcedureCodeGroupsEditor's;
// this window only draws and collects.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmProcedureCodeGroups:FrmODBase {
		private const int WidthName=160;
		private const int WidthPrepCodes=380;
		///<summary>The rest of the grid's 801 inside its scroll bar. A fixed width: the dynamic one came out a few pixels wide in the window (G-SEAT-DATE-3).</summary>
		private const int WidthSeatCodes=240;
		private readonly string _title;
		private readonly bool _isEditable;
		private readonly Func<List<string>>? _funcPickCodes;
		private readonly ProcedureCodeGroupsEditor _procedureCodeGroupsEditor;
		private List<ProcedureCodeGroupProblem> _listProblems;

		///<summary>On OK: the groups as the API takes them.</summary>
		public JsonArray? Result { get; private set; }

		///<summary>title: the setting's label; jsonNodeValue: its groups (not changed; the window works on a copy); isEditable: false shows them only
		///(Close); funcPickCodes: the program's Procedure Codes in selection mode, the ProcCodes picked (empty when cancelled), null for no picker;
		///listProblems: problems to show under their groups when the window opens (the API's field errors of a refused save), or null.</summary>
		public FrmProcedureCodeGroups(string title,JsonNode? jsonNodeValue,bool isEditable,Func<List<string>>? funcPickCodes,
			List<ProcedureCodeGroupProblem>? listProblems=null)
		{
			_title=title;
			_isEditable=isEditable;
			_funcPickCodes=funcPickCodes;
			_procedureCodeGroupsEditor=ProcedureCodeGroupsEditor.FromValue(jsonNodeValue);
			_listProblems=listProblems??new List<ProcedureCodeGroupProblem>();
			InitializeComponent();
			Load+=FrmProcedureCodeGroups_Load;
			PreviewKeyDown+=FrmProcedureCodeGroups_PreviewKeyDown;
		}

		///<summary>The groups as the window holds them now (the gallery and the tests).</summary>
		public ProcedureCodeGroupsEditor Editor {
			get {
				return _procedureCodeGroupsEditor;
			}
		}

		private void FrmProcedureCodeGroups_Load(object? sender,EventArgs e) {
			Lang.F(this);
			if(_title!="") {
				Text=_title;
			}
			labelIntro.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelProblems.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			butAdd.IsEnabled=_isEditable;
			butDelete.IsEnabled=_isEditable;
			butPickPrep.Visible=_funcPickCodes!=null;
			butPickSeat.Visible=_funcPickCodes!=null;
			butPickPrep.IsEnabled=_isEditable;
			butPickSeat.IsEnabled=_isEditable;
			if(!_isEditable) {
				butOK.Visible=false;
				butCancel.Text="_Close";
			}
			FillGrid(-1);
			ShowProblems();
		}

		private void FillGrid(int indexSelected) {
			gridGroups.BeginUpdate();
			gridGroups.Columns.Clear();
			gridGroups.Columns.Add(new GridColumn("Name",WidthName) { IsEditable=_isEditable });
			gridGroups.Columns.Add(new GridColumn("Preparation codes",WidthPrepCodes) { IsEditable=_isEditable });
			gridGroups.Columns.Add(new GridColumn("Seat codes",WidthSeatCodes) { IsEditable=_isEditable });
			gridGroups.ListGridRows.Clear();
			HashSet<int> hashSetProblemRows=new HashSet<int>(_listProblems.Select(x => x.GroupIndex));
			for(int i=0;i<_procedureCodeGroupsEditor.Rows.Count;i++) {
				ProcedureCodeGroupRow procedureCodeGroupRow=_procedureCodeGroupsEditor.Rows[i];
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(procedureCodeGroupRow.Name);
				gridRow.Cells.Add(procedureCodeGroupRow.PrepCodesText);
				gridRow.Cells.Add(procedureCodeGroupRow.SeatCodesText);
				if(hashSetProblemRows.Contains(i)) {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
				}
				gridRow.Tag=procedureCodeGroupRow;
				gridGroups.ListGridRows.Add(gridRow);
			}
			gridGroups.EndUpdate();
			if(indexSelected>=0 && indexSelected<gridGroups.ListGridRows.Count) {
				gridGroups.SetSelected(new ColRow(0,indexSelected));
			}
		}

		///<summary>What the grid's cells hold now into the groups (an edited cell's text is the cell's as it is typed).</summary>
		private void ReadGrid() {
			for(int i=0;i<gridGroups.ListGridRows.Count && i<_procedureCodeGroupsEditor.Rows.Count;i++) {
				GridRow gridRow=gridGroups.ListGridRows[i];
				ProcedureCodeGroupRow procedureCodeGroupRow=_procedureCodeGroupsEditor.Rows[i];
				procedureCodeGroupRow.Name=gridRow.Cells[0].Text??"";
				procedureCodeGroupRow.PrepCodesText=gridRow.Cells[1].Text??"";
				procedureCodeGroupRow.SeatCodesText=gridRow.Cells[2].Text??"";
			}
		}

		///<summary>The problems under the grid, a line per group, as many as fit (the rest counted).</summary>
		private void ShowProblems() {
			labelProblems.Text=FitLines(ProcedureCodeGroupsEditor.GetProblemText(_listProblems));
		}

		private string FitLines(string text) {
			if(text=="") {
				return "";
			}
			double width=labelProblems.Width-4;
			List<string> listLines=text.Split(new[] { Environment.NewLine },StringSplitOptions.None).ToList();
			for(int count=listLines.Count;count>=1;count--) {
				string shown=string.Join(Environment.NewLine,listLines.Take(count))
					+(count<listLines.Count ? Environment.NewLine+"... and "+(listLines.Count-count)+" more." : "");
				if(WorkflowFormPanel.MeasureTextHeight(shown,width)<=labelProblems.Height) {
					return shown;
				}
			}
			//One group's line alone is longer than the room: cut at a word that fits.
			string line=listLines[0];
			while(line.Length>20 && WorkflowFormPanel.MeasureTextHeight(line+"...",width)>labelProblems.Height) {
				int indexSpace=line.LastIndexOf(' ',line.Length-2);
				line=indexSpace>0 ? line.Substring(0,indexSpace) : line.Substring(0,line.Length-1);
			}
			return line+"...";
		}

		private void FrmProcedureCodeGroups_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private void butAdd_Click(object? sender,EventArgs e) {
			if(!_isEditable) {
				return;
			}
			ReadGrid();
			int index=_procedureCodeGroupsEditor.Add();
			FillGrid(index);
		}

		private void butDelete_Click(object? sender,EventArgs e) {
			if(!_isEditable) {
				return;
			}
			int index=gridGroups.GetSelectedIndex();
			if(index<0 || index>=_procedureCodeGroupsEditor.Rows.Count) {
				MsgBox.Show(this,"Select a group first.");
				return;
			}
			ReadGrid();
			_procedureCodeGroupsEditor.Delete(index);
			_listProblems=new List<ProcedureCodeGroupProblem>();
			ShowProblems();
			FillGrid(Math.Min(index,_procedureCodeGroupsEditor.Rows.Count-1));
		}

		private void butPickPrep_Click(object? sender,EventArgs e) {
			PickCodes(ProcedureCodeGroupColumn.PrepCodes);
		}

		private void butPickSeat_Click(object? sender,EventArgs e) {
			PickCodes(ProcedureCodeGroupColumn.SeatCodes);
		}

		///<summary>The codes picked in Procedure Codes added to the selected group's list.</summary>
		private void PickCodes(ProcedureCodeGroupColumn column) {
			if(!_isEditable || _funcPickCodes==null) {
				return;
			}
			int index=gridGroups.GetSelectedIndex();
			if(index<0 || index>=_procedureCodeGroupsEditor.Rows.Count) {
				MsgBox.Show(this,"Select a group first.");
				return;
			}
			ReadGrid();
			List<string> listCodes=_funcPickCodes();
			if(listCodes.Count==0) {
				return;
			}
			_procedureCodeGroupsEditor.AddCodes(index,column,listCodes);
			FillGrid(index);
		}

		private void butOK_Click(object? sender,EventArgs e) {
			if(!_isEditable) {
				return;
			}
			ReadGrid();
			if(!_procedureCodeGroupsEditor.TryBuild(out JsonArray jsonArray,out List<ProcedureCodeGroupProblem> listProblems)) {
				_listProblems=listProblems;
				int index=gridGroups.GetSelectedIndex();
				FillGrid(index);
				ShowProblems();
				return;
			}
			Result=jsonArray;
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
