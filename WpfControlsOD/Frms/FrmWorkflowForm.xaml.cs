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
			labelHint.Margin=new Thickness(UiGrid.PAD,UiGrid.PAD+heightFields+UiGrid.PAD,0,0);
			Height=UiGrid.PAD+heightFields+UiGrid.PAD+labelHint.Height+UiGrid.PAD+butOK.Height+UiGrid.PAD;
			butExtra.Visible=ActionExtra!=null;
			if(_textExtra!="") {
				butExtra.Text=_textExtra;
			}
			if(_isReadOnly) {
				butOK.Visible=false;
				butCancel.Text="_Close";
			}
		}

		private void FrmWorkflowForm_PreviewKeyDown(object sender,KeyEventArgs e) {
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
