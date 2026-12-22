// SCRIBE-1c (docs/specs/scribe-1-dictation.md, section 5): My dictations, the dictations waiting to be reviewed: where each goes, when it was recorded
// and its state in words. The rows are MyDictationsLogic's, given by the host, which also does what the buttons say. Nothing here is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What My dictations works with (DictationHost fills it).</summary>
	public sealed class MyDictationsUi {
		///<summary>Mine, then the providers the user may review for.</summary>
		public Func<List<MyDictationsShow>> FuncShowList { get; set; }=() => new List<MyDictationsShow> { new MyDictationsShow(0,MyDictationsLogic.TextMine) };
		///<summary>The rows of a provider, 0 for Mine.</summary>
		public Func<long,List<MyDictationRow>> FuncRows { get; set; }=x => new List<MyDictationRow>();
		///<summary>Why the list may be out of date (the API not answering), "" when it is not.</summary>
		public Func<string> FuncMessage { get; set; }=() => "";
		///<summary>Opens the note with its Dictation window.</summary>
		public Action<MyDictationRow> ActionOpen { get; set; }=x => { };
		///<summary>Reads a dictation's text, then calls the second with it, or with "" and why not, on the UI thread.</summary>
		public Action<MyDictationRow,Action<string,string>> ActionReadText { get; set; }=(x,y) => { };
		///<summary>Retry and Throw Away: the second is called on the UI thread with "" when done, else why not.</summary>
		public Action<MyDictationRow,Action<string>> ActionRetry { get; set; }=(x,y) => { };
		public Action<MyDictationRow,Action<string>> ActionThrowAway { get; set; }=(x,y) => { };
	}

	public partial class FrmMyDictations:FrmODBase {
		private readonly MyDictationsUi _myDictationsUi;
		private readonly CrmGridFit _crmGridFit;
		private List<MyDictationsShow> _listShow=new List<MyDictationsShow>();
		private string _problem="";

		public FrmMyDictations(MyDictationsUi myDictationsUi) {
			_myDictationsUi=myDictationsUi;
			InitializeComponent();
			_crmGridFit=new CrmGridFit(gridMain);
			Load+=FrmMyDictations_Load;
			PreviewKeyDown+=FrmMyDictations_PreviewKeyDown;
			KeyDown+=FrmMyDictations_KeyDown;
			comboShow.SelectionChangeCommitted+=(sender,e) => FillGrid();
			gridMain.SelectionCommitted+=(sender,e) => SetButtons();
			gridMain.SizeChanged+=(sender,e) => {
				if(gridMain.ListGridRows.Count==0) {//CrmGridFit fits the rows' texts; an empty list's headings fit the list's width here
					gridMain.BeginUpdate();
					gridMain.EndUpdate();
				}
			};
			gridMain.CellDoubleClick+=(sender,e) => butOpen_Click(this,EventArgs.Empty);
		}

		private void FrmMyDictations_Load(object? sender,EventArgs e) {
			Lang.F(this);
			RefreshRows();
		}

		///<summary>The host read the jobs again: the rows, the Show list and the selection kept.</summary>
		public void RefreshRows() {
			List<MyDictationsShow> listShow=_myDictationsUi.FuncShowList();
			if(!listShow.Select(x => x.ProvNum).SequenceEqual(_listShow.Select(x => x.ProvNum))) {
				long provNum=GetProvNumShown();
				_listShow=listShow;
				comboShow.Items.Clear();
				foreach(MyDictationsShow myDictationsShow in _listShow) {
					comboShow.Items.Add(myDictationsShow.Text);
				}
				comboShow.SelectedIndex=Math.Max(0,_listShow.FindIndex(x => x.ProvNum==provNum));
			}
			//Mine alone is no choice.
			labelShow.Visible=_listShow.Count>1;
			comboShow.Visible=_listShow.Count>1;
			FillGrid();
		}

		private long GetProvNumShown() {
			return comboShow.SelectedIndex>=0 && comboShow.SelectedIndex<_listShow.Count ? _listShow[comboShow.SelectedIndex].ProvNum : 0;
		}

		private void FillGrid() {
			MyDictationRow? myDictationRowSelected=GetSelected();
			List<MyDictationRow> listRows=_myDictationsUi.FuncRows(GetProvNumShown());
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn("Patient",176));
			gridMain.Columns.Add(new GridColumn("Where",196));
			gridMain.Columns.Add(new GridColumn("Recorded",130));
			gridMain.Columns.Add(new GridColumn("Length",54));
			gridMain.Columns.Add(new GridColumn("State",150) { IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			foreach(MyDictationRow myDictationRow in listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(myDictationRow.Patient);
				gridRow.Cells.Add(myDictationRow.Where);
				gridRow.Cells.Add(myDictationRow.Recorded);
				gridRow.Cells.Add(myDictationRow.Length);
				gridRow.Cells.Add(myDictationRow.Deleted=="" ? myDictationRow.State : myDictationRow.State.TrimEnd('.')+". "+myDictationRow.Deleted);
				gridRow.Tag=myDictationRow;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
			_crmGridFit.Capture();
			int index=myDictationRowSelected==null ? -1 : listRows.FindIndex(x => x.JobNum==myDictationRowSelected.JobNum && x.UnsentId==myDictationRowSelected.UnsentId);
			if(index<0 && listRows.Count==1) {
				index=0;//one dictation: Open opens it
			}
			if(index>=0) {
				gridMain.SetSelected(index);
			}
			SetButtons();
			ShowMessage(listRows.Count);
		}

		private void ShowMessage(int countRows) {
			string message=_problem!="" ? _problem : _myDictationsUi.FuncMessage();
			labelMessage.ColorText=UiTheme.GetColorWpf(message=="" ? EnumUiColor.TextSecondary : EnumUiColor.Danger);
			labelMessage.Text=message=="" && countRows==0 ? "No dictation is waiting to be reviewed." : message;
			labelMessage.Margin=new System.Windows.Thickness(comboShow.Visible ? 280 : 8,8,8,0);
		}

		private MyDictationRow? GetSelected() {
			return gridMain.GetSelectedIndex()<0 ? null : gridMain.SelectedTag<MyDictationRow>();
		}

		private void SetButtons() {
			MyDictationRow? myDictationRow=GetSelected();
			butOpen.IsEnabled=myDictationRow?.CanOpen??false;
			butCopyText.IsEnabled=myDictationRow?.CanCopyText??false;
			butRetry.IsEnabled=myDictationRow?.CanRetry??false;
			butThrowAway.IsEnabled=myDictationRow?.CanThrowAway??false;
		}

		private void FrmMyDictations_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOpen.IsAltKey(Key.O,e)) {
				butOpen_Click(this,EventArgs.Empty);
			}
			if(butCopyText.IsAltKey(Key.C,e)) {
				butCopyText_Click(this,EventArgs.Empty);
			}
			if(butRetry.IsAltKey(Key.R,e)) {
				butRetry_Click(this,EventArgs.Empty);
			}
			if(butThrowAway.IsAltKey(Key.A,e)) {
				butThrowAway_Click(this,EventArgs.Empty);
			}
		}

		///<summary>Enter opens the selected dictation; a button that has the keyboard takes Enter itself.</summary>
		private void FrmMyDictations_KeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Enter && !e.Handled && !e.IsRepeat) {
				e.Handled=true;
				butOpen_Click(this,EventArgs.Empty);
			}
		}

		private void butOpen_Click(object? sender,EventArgs e) {
			MyDictationRow? myDictationRow=GetSelected();
			if(myDictationRow==null || !myDictationRow.CanOpen) {
				return;
			}
			_problem="";
			_myDictationsUi.ActionOpen(myDictationRow);
		}

		private void butCopyText_Click(object? sender,EventArgs e) {
			MyDictationRow? myDictationRow=GetSelected();
			if(myDictationRow==null || !myDictationRow.CanCopyText) {
				return;
			}
			Start();
			_myDictationsUi.ActionReadText(myDictationRow,(text,problem) => {
				if(problem=="" && text!="") {
					try {
						System.Windows.Clipboard.SetText(text);
					}
					catch(ExternalException) {//another program holds the clipboard
						problem="The text could not be copied. Try again.";
					}
				}
				Finish(problem);
			});
		}

		private void butRetry_Click(object? sender,EventArgs e) {
			MyDictationRow? myDictationRow=GetSelected();
			if(myDictationRow==null || !myDictationRow.CanRetry) {
				return;
			}
			Start();
			_myDictationsUi.ActionRetry(myDictationRow,Finish);
		}

		private void butThrowAway_Click(object? sender,EventArgs e) {
			MyDictationRow? myDictationRow=GetSelected();
			if(myDictationRow==null || !myDictationRow.CanThrowAway) {
				return;
			}
			if(!MsgBox.Show(MsgBoxButtons.YesNo,myDictationRow.UnsentId=="" ? DictationTexts.AskThrowAway : DictationTexts.AskThrowAwayUnsent)) {
				return;
			}
			Start();
			_myDictationsUi.ActionThrowAway(myDictationRow,Finish);
		}

		///<summary>While the API is asked no other button works.</summary>
		private void Start() {
			_problem="";
			foreach(Button button in new[] { butOpen,butCopyText,butRetry,butThrowAway }) {
				button.IsEnabled=false;
			}
		}

		private void Finish(string problem) {
			_problem=problem;
			if(_formFrame!=null) {//closed meanwhile
				RefreshRows();
			}
		}
	}
}
