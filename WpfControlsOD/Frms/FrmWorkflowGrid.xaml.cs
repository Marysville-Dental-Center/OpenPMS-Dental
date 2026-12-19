// API-2: a list of the Workflow window (docs/specs/openpms-api-mode.md, 3.7.1): a job's preview, a run's items, the job types to add from.
// Lists that name patients load one page at a time (Show more), because the API records every patient listed as viewed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmWorkflowGrid:FrmODBase {
		private readonly string _title;
		private readonly WorkflowGrid _workflowGrid;
		private bool _isBusy;

		///<summary>The line above the grid (counts, the patient).</summary>
		public string TextTop { get; set; }="";
		///<summary>The text of the selected row for the box under the grid; null hides the box.</summary>
		public Func<object?,string>? FuncDetail { get; set; }
		///<summary>NAMES: what a double-click on a row opens (its tag given), when the window is not a pick list; null opens nothing.</summary>
		public Action<object?>? ActionOpenRow { get; set; }
		///<summary>Loads the next page (on a background thread): its rows and whether there is more; null: no Show more.</summary>
		public Func<Tuple<WorkflowGrid,bool>>? FuncMore { get; set; }
		public bool IsMore { get; set; }
		///<summary>A pick list: OK returns the selected row's tag; CanPick says whether a row may be picked (or the reason it may not).</summary>
		public bool IsPick { get; set; }
		public Func<object?,string>? FuncWhyNotPick { get; set; }
		public object? TagPicked { get; private set; }

		public FrmWorkflowGrid(string title,WorkflowGrid workflowGrid) {
			_title=title;
			_workflowGrid=workflowGrid;
			InitializeComponent();
			Load+=FrmWorkflowGrid_Load;
			PreviewKeyDown+=FrmWorkflowGrid_PreviewKeyDown;
		}

		private void FrmWorkflowGrid_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text=_title;
			gridMain.Title=_title;
			labelTop.Text=TextTop;
			labelStatus.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			if(FuncDetail==null) {
				textDetail.Visible=false;
				gridMain.Margin=new System.Windows.Thickness(UiGrid.PAD,gridMain.Margin.Top,UiGrid.PAD,UiGrid.PAD+24+UiGrid.PAD);
			}
			butOK.Visible=IsPick;
			butClose.Text=IsPick ? "_Cancel" : "_Close";
			butMore.Visible=FuncMore!=null;
			butMore.IsEnabled=IsMore;
			WorkflowGridFill.Fill(gridMain,_workflowGrid,isAppend:false);
			if(FuncDetail!=null && gridMain.ListGridRows.Count>0) {
				gridMain.SetSelected(0,true);
				textDetail.Text=FuncDetail(gridMain.SelectedTag<object>());
			}
		}

		private void FrmWorkflowGrid_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,new EventArgs());
			}
			if(butMore.IsAltKey(Key.M,e)) {
				butMore_Click(this,new EventArgs());
			}
		}

		private void gridMain_SelectionCommitted(object? sender,EventArgs e) {
			if(FuncDetail==null) {
				return;
			}
			textDetail.Text=FuncDetail(gridMain.SelectedTag<object>());
		}

		private void gridMain_CellDoubleClick(object sender,GridClickEventArgs e) {
			if(IsPick) {
				butOK_Click(sender,EventArgs.Empty);
				return;
			}
			ActionOpenRow?.Invoke(gridMain.SelectedTag<object>());
		}

		private async void butMore_Click(object? sender,EventArgs e) {
			if(FuncMore==null || _isBusy || !IsMore) {
				return;
			}
			try {
				_isBusy=true;
				butMore.IsEnabled=false;
				labelStatus.Text="Loading...";
				Func<Tuple<WorkflowGrid,bool>> funcMore=FuncMore;
				Tuple<WorkflowGrid,bool> tupleMore=await System.Threading.Tasks.Task.Run(() => funcMore());
				WorkflowGridFill.Fill(gridMain,tupleMore.Item1,isAppend:true);
				IsMore=tupleMore.Item2;
				labelStatus.Text="";
			}
			catch(ApiException ex) {
				labelStatus.Text=ex.Message;
				labelStatus.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			}
			finally {
				_isBusy=false;
				butMore.IsEnabled=IsMore;
			}
		}

		private void butOK_Click(object? sender,EventArgs e) {
			object? tag=gridMain.SelectedTag<object>();
			if(tag==null) {
				MsgBox.Show(this,"Select a row first.");
				return;
			}
			string why=FuncWhyNotPick?.Invoke(tag)??"";
			if(why!="") {
				MsgBox.Show(this,why);
				return;
			}
			TagPicked=tag;
			IsDialogOK=true;
		}

		private void butClose_Click(object? sender,EventArgs e) {
			if(IsPick) {
				IsDialogCancel=true;
				return;
			}
			Close();
		}
	}

	///<summary>Fills a grid from a WorkflowGrid: its columns, its rows, the danger rows in the theme's danger colour.</summary>
	public static class WorkflowGridFill {
		public static void Fill(Grid grid,WorkflowGrid workflowGrid,bool isAppend) {
			grid.BeginUpdate();
			if(!isAppend) {
				grid.Columns.Clear();
				foreach(Tuple<string,int> tuple in workflowGrid.ListColumns) {
					grid.Columns.Add(new GridColumn(tuple.Item1,tuple.Item2));
				}
				grid.ListGridRows.Clear();
			}
			foreach(WorkflowGridRow workflowGridRow in workflowGrid.ListRows) {
				GridRow gridRow=new GridRow();
				foreach(string cell in workflowGridRow.ListCells) {
					gridRow.Cells.Add(cell);
				}
				gridRow.Tag=workflowGridRow.Tag;
				gridRow.ColorText=UiTheme.GetColorWpf(workflowGridRow.IsDanger ? EnumUiColor.Danger : EnumUiColor.Text);
				grid.ListGridRows.Add(gridRow);
			}
			grid.EndUpdate();
		}
	}
}
