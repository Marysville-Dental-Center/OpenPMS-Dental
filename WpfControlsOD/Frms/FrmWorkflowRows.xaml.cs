// API-2: the rows of a list of objects in a form (docs/specs/openpms-api-mode.md, 3.7.1): a sequence's steps, the quiet hours. Each row is a
// form of the item schema of its own (FrmWorkflowForm); the rows keep every member, also those this build does not know.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Input;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Workflow;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmWorkflowRows:FrmODBase {
		///<summary>The most columns: the item's first simple properties.</summary>
		public const int MaxColumns=5;
		private readonly string _title;
		private readonly JsonObject _jsonObjectItemSchema;
		private readonly WorkflowWindowContext _workflowWindowContext;
		private readonly int _depth;
		private readonly bool _isEditable;
		private readonly List<KeyValuePair<string,string>> _listColumns=new List<KeyValuePair<string,string>>();

		///<summary>The rows as edited (copies; the caller's are not changed until OK).</summary>
		public List<JsonObject> ListRows { get; }

		public FrmWorkflowRows(string title,JsonObject jsonObjectItemSchema,List<JsonObject> listRows,WorkflowWindowContext workflowWindowContext,int depth,
			bool isEditable)
		{
			_title=title;
			_jsonObjectItemSchema=jsonObjectItemSchema;
			_workflowWindowContext=workflowWindowContext;
			_depth=depth;
			_isEditable=isEditable;
			ListRows=listRows.Select(x => (JsonObject)x.DeepClone()).ToList();
			InitializeComponent();
			Load+=FrmWorkflowRows_Load;
			PreviewKeyDown+=FrmWorkflowRows_PreviewKeyDown;
		}

		private void FrmWorkflowRows_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text=_title;
			gridRows.Title=_title;
			if(_jsonObjectItemSchema["properties"] is JsonObject jsonObjectProperties) {
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectProperties) {
					if(_listColumns.Count>=MaxColumns) {
						break;
					}
					if(keyValuePair.Value is JsonObject jsonObjectProperty && (jsonObjectProperty["properties"]!=null || jsonObjectProperty["items"]!=null)) {
						continue;
					}
					string title=keyValuePair.Value?["title"] is JsonValue jsonValueTitle && jsonValueTitle.TryGetValue(out string? text) && !string.IsNullOrEmpty(text)
						? WorkflowView.Clean(text,60) : keyValuePair.Key;
					_listColumns.Add(new KeyValuePair<string,string>(keyValuePair.Key,title));
				}
			}
			butAdd.IsEnabled=_isEditable;
			butDelete.IsEnabled=_isEditable;
			butUp.IsEnabled=_isEditable;
			butDown.IsEnabled=_isEditable;
			butEdit.Text=_isEditable ? "_Edit" : "_View";
			if(!_isEditable) {
				butOK.Visible=false;
				butCancel.Text="_Close";
			}
			FillGrid(0);
		}

		private void FillGrid(int indexSelected) {
			gridRows.BeginUpdate();
			gridRows.Columns.Clear();
			int width=_listColumns.Count==0 ? 600 : Math.Max(80,(int)(gridRows.Width-20)/_listColumns.Count);
			foreach(KeyValuePair<string,string> keyValuePair in _listColumns) {
				gridRows.Columns.Add(new GridColumn(keyValuePair.Value,width));
			}
			if(_listColumns.Count==0) {
				gridRows.Columns.Add(new GridColumn("Row",width));
			}
			gridRows.ListGridRows.Clear();
			foreach(JsonObject jsonObjectRow in ListRows) {
				GridRow gridRow=new GridRow();
				if(_listColumns.Count==0) {
					gridRow.Cells.Add(WorkflowForm.GetRowSummary(jsonObjectRow));
				}
				foreach(KeyValuePair<string,string> keyValuePair in _listColumns) {
					JsonNode? jsonNode=jsonObjectRow[keyValuePair.Key];
					string text=jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out string? textValue) ? textValue??"" : WorkflowForm.ToJsonText(jsonNode);
					gridRow.Cells.Add(WorkflowView.Clean(text,200));
				}
				gridRow.Tag=jsonObjectRow;
				gridRows.ListGridRows.Add(gridRow);
			}
			gridRows.EndUpdate();
			if(indexSelected>=0 && indexSelected<ListRows.Count) {
				gridRows.SetSelected(indexSelected,true);
			}
		}

		private void FrmWorkflowRows_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		///<summary>Edits one row in a form of its own; the row is replaced on OK.</summary>
		private JsonObject? EditRow(JsonObject? jsonObjectRow) {
			WorkflowForm workflowForm=new WorkflowForm(_jsonObjectItemSchema,jsonObjectRow,_workflowWindowContext.Time,_depth);
			FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm(_title,workflowForm,_workflowWindowContext,!_isEditable);
			if(!frmWorkflowForm.ShowDialog()) {
				return null;
			}
			return frmWorkflowForm.Result;
		}

		private void gridRows_CellDoubleClick(object sender,GridClickEventArgs e) {
			butEdit_Click(sender,EventArgs.Empty);
		}

		private void butAdd_Click(object? sender,EventArgs e) {
			JsonObject? jsonObjectRow=EditRow(null);
			if(jsonObjectRow==null) {
				return;
			}
			ListRows.Add(jsonObjectRow);
			FillGrid(ListRows.Count-1);
		}

		private void butEdit_Click(object? sender,EventArgs e) {
			int index=gridRows.GetSelectedIndex();
			if(index<0) {
				MsgBox.Show(this,"Select a row first.");
				return;
			}
			JsonObject? jsonObjectRow=EditRow(ListRows[index]);
			if(jsonObjectRow==null || !_isEditable) {
				return;
			}
			ListRows[index]=jsonObjectRow;
			FillGrid(index);
		}

		private void butDelete_Click(object? sender,EventArgs e) {
			int index=gridRows.GetSelectedIndex();
			if(index<0) {
				MsgBox.Show(this,"Select a row first.");
				return;
			}
			ListRows.RemoveAt(index);
			FillGrid(Math.Min(index,ListRows.Count-1));
		}

		private void butUp_Click(object? sender,EventArgs e) {
			Move(-1);
		}

		private void butDown_Click(object? sender,EventArgs e) {
			Move(1);
		}

		private void Move(int step) {
			int index=gridRows.GetSelectedIndex();
			int indexNew=index+step;
			if(index<0 || indexNew<0 || indexNew>=ListRows.Count) {
				return;
			}
			JsonObject jsonObjectRow=ListRows[index];
			ListRows.RemoveAt(index);
			ListRows.Insert(indexNew,jsonObjectRow);
			FillGrid(indexNew);
		}

		private void butOK_Click(object? sender,EventArgs e) {
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogCancel=true;
		}
	}
}
