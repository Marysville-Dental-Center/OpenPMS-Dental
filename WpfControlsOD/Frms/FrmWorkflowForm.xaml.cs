// API-2: a form generated from a schema (docs/specs/openpms-api-mode.md, 3.7.1): a job, a template, a row of a list, a note. OK checks the
// fields and, when the caller saves through the API, saves on a background thread and stays open with the API's message when it is refused.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmWorkflowForm:FrmODBase {
		///<summary>The most the fields take before the panel scrolls.</summary>
		public const int HeightFieldsMax=460;
		private readonly string _title;
		private readonly WorkflowForm _workflowForm;
		private readonly WorkflowWindowContext _workflowWindowContext;
		private readonly bool _isReadOnly;
		private readonly string _textExtra;
		private WorkflowFormPanel? _workflowFormPanel;
		private bool _isBusy;

		///<summary>Saves the built object and its changes (on a background thread); returns "" when saved, or the message to show (the window stays
		///open). Null: OK only builds the result.</summary>
		public Func<JsonObject,JsonObject,string>? FuncSave { get; set; }
		///<summary>Asked on the UI thread before saving, with the built object and its changes; false stops (the user said no).</summary>
		public Func<JsonObject,JsonObject,bool>? FuncConfirm { get; set; }
		///<summary>The extra button (Preview), with the object as it is typed now; null hides the button.</summary>
		public Action<JsonObject>? ActionExtra { get; set; }
		///<summary>INSCHECK-TIME: a read-only line under the fields (a job whose schedule is the practice's: its times, set in Scheduled Processes);
		///"" for none.</summary>
		public string TextSchedule { get; set; }="";
		///<summary>INSCHECK-TIME: the line's button, Scheduled Processes...; null hides it.</summary>
		public Action? ActionSchedule { get; set; }
		///<summary>OS-DATA: the button's text, its access key after the underscore (PracticeJobs.GetSetupButtonText); "" keeps _Scheduled Processes....
		///</summary>
		public string TextScheduleButton { get; set; }="";
		///<summary>After OK: the whole object (every member kept) and the changed members.</summary>
		public JsonObject? Result { get; private set; }
		public JsonObject? Changes { get; private set; }

		public FrmWorkflowForm(string title,WorkflowForm workflowForm,WorkflowWindowContext workflowWindowContext,bool isReadOnly,string textExtra="") {
			_title=title;
			_workflowForm=workflowForm;
			_workflowWindowContext=workflowWindowContext;
			_isReadOnly=isReadOnly;
			_textExtra=textExtra;
			InitializeComponent();
			Load+=FrmWorkflowForm_Load;
			PreviewKeyDown+=FrmWorkflowForm_PreviewKeyDown;
		}

		private void FrmWorkflowForm_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text=_title;
			labelHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelHint.IsWrap=true;
			_workflowFormPanel=new WorkflowFormPanel(_workflowForm,_workflowWindowContext,panelFields,panelFields.Width,labelHint,_isReadOnly);
			//A form of one field (a note) shows its description at once ("No patient data"); others when a field has the focus.
			if(_workflowForm.ListFields.Count==1) {
				labelHint.Text=_workflowForm.ListFields[0].Description;
			}
			double heightFields=Math.Min(HeightFieldsMax,Math.Max(UiGrid.PITCH*2,_workflowFormPanel.HeightContent));
			panelFields.Height=heightFields;
			double yHint=UiGrid.PAD+heightFields+UiGrid.PAD;
			if(TextSchedule!="") {
				yHint+=LayOutSchedule(yHint)+UiGrid.PAD;
			}
			labelHint.Margin=new Thickness(UiGrid.PAD,yHint,0,0);
			Height=yHint+labelHint.Height+UiGrid.PAD+butOK.Height+UiGrid.PAD;
			butExtra.Visible=ActionExtra!=null;
			if(_textExtra!="") {
				butExtra.Text=_textExtra;
			}
			if(_isReadOnly) {
				butOK.Visible=false;
				butCancel.Text="_Close";
			}
		}

		///<summary>INSCHECK-TIME: the schedule line at y, wrapped to its text's height, with Scheduled Processes... beside it when there is an action;
		///returns the row's height.</summary>
		private double LayOutSchedule(double y) {
			bool hasButton=ActionSchedule!=null;
			if(TextScheduleButton!="") {
				butSchedule.Text=TextScheduleButton;
			}
			double widthLabel=panelFields.Width-(hasButton ? butSchedule.Width+UiGrid.PAD : 0);
			labelSchedule.IsWrap=true;
			labelSchedule.Text=TextSchedule;
			labelSchedule.Width=widthLabel;
			//The label's own inner margin is taken off the width and added to the height.
			double heightText=WorkflowFormPanel.MeasureTextHeight(TextSchedule,Math.Max(1,widthLabel-UiGrid.SNAP));
			double heightRow=Math.Max(butSchedule.Height,Math.Ceiling(heightText)+UiGrid.SNAP);
			labelSchedule.Height=heightRow;
			labelSchedule.Margin=new Thickness(UiGrid.PAD,y,0,0);
			labelSchedule.Visible=true;
			butSchedule.Margin=new Thickness(UiGrid.PAD+widthLabel+UiGrid.PAD,y,0,0);
			butSchedule.Visible=hasButton;
			return heightRow;
		}

		private void butSchedule_Click(object? sender,EventArgs e) {
			if(ActionSchedule==null || _isBusy) {
				return;
			}
			try {
				ActionSchedule();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				string window=GetScheduleButtonText().Replace("_","").TrimEnd('.');
				ApiLog.Write("Workflow, "+_title+", "+window+" could not be opened: "+ex.GetType().Name);
				MsgBox.Show(this,window+" could not be opened: "+ex.Message);
			}
		}

		private string GetScheduleButtonText() {
			return TextScheduleButton=="" ? "_Scheduled Processes..." : TextScheduleButton;
		}

		///<summary>The button's access key: the letter after the underscore of its text (S for Scheduled Processes...).</summary>
		private Key GetScheduleButtonKey() {
			string text=GetScheduleButtonText();
			int index=text.IndexOf('_');
			if(index<0 || index+1>=text.Length || !char.IsLetter(text[index+1])) {
				return Key.S;
			}
			return (Key)Enum.Parse(typeof(Key),char.ToUpperInvariant(text[index+1]).ToString());
		}

		private void FrmWorkflowForm_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSchedule.Visible && butSchedule.IsAltKey(GetScheduleButtonKey(),e)) {
				butSchedule_Click(this,new EventArgs());
			}
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		///<summary>The form as typed now; null with the problems shown when a field does not pass.</summary>
		private bool TryBuild(out JsonObject jsonObjectResult,out JsonObject jsonObjectChanges) {
			_workflowFormPanel!.ReadInto();
			jsonObjectResult=new JsonObject();
			if(!_workflowForm.TryBuildChanges(out jsonObjectChanges,out List<string> listProblems)
				|| !_workflowForm.TryBuild(out jsonObjectResult,out listProblems))
			{
				MsgBox.Show(this,string.Join(Environment.NewLine,listProblems));
				return false;
			}
			return true;
		}

		private void butExtra_Click(object? sender,EventArgs e) {
			if(ActionExtra==null || _isBusy) {
				return;
			}
			if(!TryBuild(out JsonObject jsonObjectResult,out _)) {
				return;
			}
			ActionExtra(jsonObjectResult);
		}

		private async void butOK_Click(object? sender,EventArgs e) {
			if(_isBusy || _isReadOnly) {
				return;
			}
			try {
				if(!TryBuild(out JsonObject jsonObjectResult,out JsonObject jsonObjectChanges)) {
					return;
				}
				if(FuncConfirm!=null && !FuncConfirm(jsonObjectResult,jsonObjectChanges)) {
					return;
				}
				if(FuncSave!=null) {
					_isBusy=true;
					butOK.IsEnabled=false;
					Func<JsonObject,JsonObject,string> funcSave=FuncSave;
					string message=await System.Threading.Tasks.Task.Run(() => funcSave(jsonObjectResult,jsonObjectChanges));
					if(message!="") {
						MsgBox.Show(this,message);
						return;
					}
				}
				Result=jsonObjectResult;
				Changes=jsonObjectChanges;
				IsDialogOK=true;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Workflow, "+_title+", OK failed: "+ex.GetType().Name);
				MsgBox.Show(this,"It could not be saved: "+ex.Message);
			}
			finally {
				_isBusy=false;
				butOK.IsEnabled=true;
			}
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogCancel=true;
		}
	}
}
