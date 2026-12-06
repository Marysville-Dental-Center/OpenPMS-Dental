// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	///<summary>What the caller band's buttons do (CRM-3b, docs/specs/crm.md 13.3): the main window's. None answers or declines the call. On the UI
	///thread.</summary>
	public interface ISoftphoneCallerBandHost {
		///<summary>Selects the patient in the main window (the Family module) and brings it forward. Returns the problem to show in the band ("" when
		///done): a modal window is open.</summary>
		string OpenChart(long patNum);
		///<summary>Opens or brings forward the CRM contact window.</summary>
		void OpenContact(long contactNum);
		///<summary>Adds the number's contact (createCommContact: the number's own when it has one) and opens it. Returns the problem ("" when opened).
		///</summary>
		System.Threading.Tasks.Task<string> AddAndOpenAsync(string phone);
		///<summary>The program's Select Patient with the number in its phone box; the patient chosen goes to the main window.</summary>
		void SelectPatientByPhone(string phone);
	}

	///<summary>The caller band of the incoming-call notice and the softphone window (CRM-3b, crm.md 13.3 and 13.11): four rows on the grid's pitch,
	///reserved from the start, so a result never moves Answer or Decline: three rows of text (or a list three rows high) and a row of buttons at the
	///left. Every control has a fixed place: a view only shows, hides and fills them, so nothing moves at any scale. Controls are added to the window
	///itself (no designer file); a long text is cut with an ellipsis and its full text is the tool tip.</summary>
	public sealed class SoftphoneCallerBand {
		///<summary>The band's height at 100%: four rows on the 27 px pitch.</summary>
		public const int Height=4*UiGrid.PITCH;
		public const int WidthButton=100;
		private readonly Control _controlParent;
		private readonly ToolTip _toolTip;
		private readonly Label[] _arrayLabels=new Label[CallerView.MaxLines];
		private readonly UI.ListBox _listBox;
		private readonly Label _labelNoteList;
		private readonly UI.Button _butOpenChart;
		private readonly UI.Button _butOpenContact;
		private readonly UI.Button _butOpenContactAlone;
		private readonly UI.Button _butAddAndOpen;
		private CallerView _callerView=CallerView.None;
		private string _note="";
		private bool _isButtonRowHidden;

		public ISoftphoneCallerBandHost Host { get; set; }
		///<summary>The view shown.</summary>
		public CallerView CallerView => _callerView;
		///<summary>The top of the button row (the softphone window puts Got their number? there).</summary>
		public int YButtons { get; }

		///<summary>Adds the band's controls to controlParent at (x,y), width wide; tabIndex: the first tab stop of its controls.</summary>
		public SoftphoneCallerBand(Control controlParent,ToolTip toolTip,int x,int y,int width,int tabIndex) {
			_controlParent=controlParent;
			_toolTip=toolTip;
			for(int i=0;i<_arrayLabels.Length;i++) {
				_arrayLabels[i]=new Label { Name="labelCaller"+(i+1).ToString(System.Globalization.CultureInfo.InvariantCulture),Location=new Point(x,y+i*UiGrid.PITCH),
					Size=new Size(width,UiGrid.FIELD_HEIGHT),TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true };
				controlParent.Controls.Add(_arrayLabels[i]);
			}
			_listBox=new UI.ListBox { Name="listCallers",Location=new Point(x,y),Size=new Size(width,3*UiGrid.PITCH-UiGrid.ROW_GAP),Visible=false,TabIndex=tabIndex };
			_listBox.SelectionChangeCommitted+=ListBox_SelectionChangeCommitted;
			_listBox.SelectedIndexChanged+=(sender,e) => RefreshButtons();
			controlParent.Controls.Add(_listBox);
			YButtons=y+3*UiGrid.PITCH;
			int xSlot2=x+WidthButton+UiGrid.ITEM_GAP;
			_butOpenChart=AddButton("butOpenChart","Open chart",x,tabIndex+1,ButOpenChart_Click);
			_butAddAndOpen=AddButton("butAddAndOpen","Add and open",x,tabIndex+2,ButAddAndOpen_Click);
			_butOpenContactAlone=AddButton("butOpenContactAlone","Open contact",x,tabIndex+3,ButOpenContact_Click);
			_butOpenContact=AddButton("butOpenContact","Open contact",xSlot2,tabIndex+4,ButOpenContact_Click);
			//With a list, a button's problem shows beside the buttons (the list keeps its three rows).
			int xNote=xSlot2+WidthButton+UiGrid.ITEM_GAP;
			_labelNoteList=new Label { Name="labelCallerNote",Location=new Point(xNote,YButtons),Size=new Size(x+width-xNote,26),TextAlign=ContentAlignment.MiddleLeft,
				UseMnemonic=false,AutoEllipsis=true,ForeColor=UiTheme.Danger,Visible=false };
			controlParent.Controls.Add(_labelNoteList);
			Show(CallerView.None);
		}

		private UI.Button AddButton(string name,string text,int x,int tabIndex,EventHandler eventHandler) {
			UI.Button button=new UI.Button { Name=name,Text=text,Size=new Size(WidthButton,26),Location=new Point(x,YButtons),Visible=false,TabIndex=tabIndex };
			button.Click+=eventHandler;
			_controlParent.Controls.Add(button);
			return button;
		}

		///<summary>The band's controls whose place is fixed but which overlap by design (a list over the text rows, the buttons sharing the first slot):
		///only one of each group is ever shown. For the layout audit.</summary>
		public static bool IsBandControl(string name) {
			return name.StartsWith("labelCaller",StringComparison.Ordinal) || name=="listCallers" || name=="butOpenChart" || name=="butAddAndOpen"
				|| name=="butOpenContactAlone" || name=="butOpenContact";
		}

		///<summary>Shows a view (CallerView.None: the band empty). Never moves or resizes anything.</summary>
		public void Show(CallerView callerView) {
			_callerView=callerView??CallerView.None;
			_note="";
			if(_callerView.IsList) {
				_listBox.Items.Clear();
				foreach(CallerListRow callerListRow in _callerView.ListRows) {
					_listBox.Items.Add(callerListRow.Text,callerListRow);
				}
				_listBox.SelectedIndex=0;
			}
			_listBox.Visible=_callerView.IsList;
			RefreshLines();
			RefreshButtons();
		}

		///<summary>A problem of a button, until the next view: in the third row, or beside the buttons under a list.</summary>
		public void ShowNote(string note) {
			_note=note??"";
			RefreshLines();
		}

		///<summary>True: the band's buttons are hidden (the softphone window's Got their number? uses the row).</summary>
		public bool IsButtonRowHidden {
			get {
				return _isButtonRowHidden;
			}
			set {
				_isButtonRowHidden=value;
				RefreshButtons();
			}
		}

		private void RefreshLines() {
			for(int i=0;i<_arrayLabels.Length;i++) {
				CallerLine callerLine=!_callerView.IsList && i<_callerView.Lines.Count ? _callerView.Lines[i] : null;
				if(!_callerView.IsList && i==_arrayLabels.Length-1 && _note!="") {
					callerLine=new CallerLine(_note,CallerLineStyle.Danger);
				}
				Label label=_arrayLabels[i];
				label.Visible=!_callerView.IsList;
				label.Text=callerLine?.Text??"";
				label.Font=callerLine?.Style==CallerLineStyle.Name ? UiTheme.FontGridBold : UiTheme.FontBody;
				label.ForeColor=callerLine==null ? UiTheme.Text
					: callerLine.Style==CallerLineStyle.Detail ? UiTheme.TextSecondary
					: callerLine.Style==CallerLineStyle.Danger ? UiTheme.Danger : UiTheme.Text;
				_toolTip.SetToolTip(label,label.Text);
			}
			_labelNoteList.Visible=_callerView.IsList && _note!="";
			_labelNoteList.Text=_callerView.IsList ? _note : "";
			_toolTip.SetToolTip(_labelNoteList,_labelNoteList.Text);
		}

		private void RefreshButtons() {
			bool isChart=!_isButtonRowHidden && _callerView.GetPatNumToOpen(_callerView.IsList ? _listBox.SelectedIndex : -1)>0;
			bool isContact=!_isButtonRowHidden && _callerView.ContactNum>0;
			bool isAdd=!_isButtonRowHidden && !isChart && _callerView.IsAddAndOpen;
			_butOpenChart.Visible=isChart;
			_butAddAndOpen.Visible=isAdd;
			//Open contact is the first button when Open chart and Add and open are not shown, else the second.
			_butOpenContactAlone.Visible=isContact && !isChart && !isAdd;
			_butOpenContact.Visible=isContact && (isChart || isAdd);
		}

		private void ListBox_SelectionChangeCommitted(object sender,EventArgs e) {
			int index=_listBox.SelectedIndex;
			if(index<0 || index>=_callerView.ListRows.Count) {
				return;
			}
			if(_callerView.ListRows[index].IsMore) {
				Host?.SelectPatientByPhone(_callerView.Phone);
			}
			RefreshButtons();
		}

		private void ButOpenChart_Click(object sender,EventArgs e) {
			long patNum=_callerView.GetPatNumToOpen(_callerView.IsList ? _listBox.SelectedIndex : -1);
			if(patNum<=0 || Host==null) {
				return;
			}
			string problem=Host.OpenChart(patNum);
			if(problem!="") {
				ShowNote(problem);
			}
		}

		private void ButOpenContact_Click(object sender,EventArgs e) {
			if(_callerView.ContactNum>0) {
				Host?.OpenContact(_callerView.ContactNum);
			}
		}

		private async void ButAddAndOpen_Click(object sender,EventArgs e) {
			if(Host==null || _callerView.Phone=="") {
				return;
			}
			_butAddAndOpen.Enabled=false;
			try {
				string problem=await Host.AddAndOpenAsync(_callerView.Phone);
				if(problem!="") {
					ShowNote(problem);
				}
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ArgumentException) {
				Logger.WriteLine("Softphone: Add and open failed: "+ex.GetType().Name,"Softphone");
				ShowNote(Lan.g("FormSoftphone","The contact could not be added."));
			}
			finally {
				if(!_butAddAndOpen.IsDisposed) {
					_butAddAndOpen.Enabled=true;
				}
			}
		}
	}
}
