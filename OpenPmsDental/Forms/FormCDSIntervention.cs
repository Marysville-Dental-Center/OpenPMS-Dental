using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormCDSIntervention:FormODBase {
		///<summary>The picture of the grid's info button column (UI-9b-4): 0 Info. The grid takes a list at its own scale (GridColumn.ImageListFactory).</summary>
		public static readonly EnumIcons[] ArrayIconsImageListInfoButton=new EnumIcons[] { EnumIcons.Info };
		private ImageList _imageListInfoButton;

		///<summary>The info button list at the grid's pixel size (UI-9b-4): the grid calls it at its scale and again when the scale changes.</summary>
		private ImageList GetImageListInfoButton(int sizePixels) {
			_imageListInfoButton=IconLibrary.GetImageListForSize(_imageListInfoButton,ArrayIconsImageListInfoButton,sizePixels);
			return _imageListInfoButton;
		}

		///<summary>This should be set to the result from EhrTriggers.TriggerMatch.</summary>
		public List<CDSIntervention> ListCDSInterventions;
		/////<summary>This should be set to the result from EhrTriggers.TriggerMatch.  Key is a string that contains the message to be displayed.  
		/////The value is a list of objects to be passed to form infobutton.</summary>
		//public Dictionary<string,List<object>> DictEhrTriggerResults;
		///<summary>Used for assembling the Interventions, values set using ShowIfRequired().</summary>
		private DataTable _table;

		public FormCDSIntervention() {
			InitializeComponent();
			Disposed+=(sender,e) => _imageListInfoButton?.Dispose();//UI-9b-4
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormCDSIntervention_Load(object sender,EventArgs e) {
			FillGrid();
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn column;
			if(CDSPermissions.GetForUser(Security.CurUser.UserNum).ShowInfobutton) {
				column=new GridColumn("",18);//infobutton
				column.ImageListFactory=GetImageListInfoButton;
				gridMain.Columns.Add(column);
			}
			column=new GridColumn("Conditions",300);
			gridMain.Columns.Add(column);
			column=new GridColumn("Instructions",400);
			gridMain.Columns.Add(column);
			column=new GridColumn("Bibliography",120);
			gridMain.Columns.Add(column);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_table.Rows.Count;i++) {
				row=new GridRow();
				if(CDSPermissions.GetForUser(Security.CurUser.UserNum).ShowInfobutton) {
					row.Cells.Add(_table.Rows[i][0].ToString());//infobutton
				}
				row.Cells.Add(_table.Rows[i][1].ToString());//Trigger Text
				row.Cells.Add(_table.Rows[i][2].ToString());//TriggerInstructions
				row.Cells.Add(_table.Rows[i][3].ToString());//Bibliography
				row.Tag=(List<KnowledgeRequest>)_table.Rows[i][4];//List of objects to be sent to FormInfobutton;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellClick(object sender,ODGridClickEventArgs e) {
			if(!CDSPermissions.GetForUser(Security.CurUser.UserNum).ShowInfobutton) {
				return;
			}
			if(e.Col!=0) {
				return;//not infobutton column
			}
			using FormInfobutton formInfobutton=new FormInfobutton((List<KnowledgeRequest>)gridMain.ListGridRows[e.Row].Tag);
			formInfobutton.ShowDialog();
		}

		///<summary>For several that were entered together (DiseaseDef, Medication or AllergyDef), one after the other, those that a rule concerns.</summary>
		public static void ShowForEach(IReadOnlyList<object> listEntered,Patient patient) {
			foreach(List<CDSIntervention> listCDSInterventions in EhrTriggers.TriggerMatchEach(listEntered,patient)) {
				using FormCDSIntervention formCDSIntervention=new FormCDSIntervention { ListCDSInterventions=listCDSInterventions };
				formCDSIntervention.ShowIfRequired();
			}
		}

		///<summary>Run after assigning value to DictEhrTriggerResults.  FormCDSIntervention will display if needed, otherwise Dialogresult will be null.</summary>
		public void ShowIfRequired() {
			if(ListCDSInterventions.IsNullOrEmpty()) {
				DialogResult=DialogResult.Cancel;
				return;//No interventions found
			}
			_table=new DataTable();
			_table.Columns.Add("");//infobutton
			_table.Columns.Add("");//Conditions = Description and match conditions
			_table.Columns.Add("");//Instructions
			_table.Columns.Add("");//Bibliographic information
			_table.Columns.Add("",typeof(List<KnowledgeRequest>));//Used to store the list of matched objects to later be passed to formInfobutton.
			for(int i = 0;i<ListCDSInterventions.Count;++i) {
				DataRow row=_table.NewRow();
				row[0]="0";
				row[1]=ListCDSInterventions[i].InterventionMessage;
				row[2]=ListCDSInterventions[i].EhrTrigger.Instructions;
				row[3]=ListCDSInterventions[i].EhrTrigger.Bibliography;
				row[4]=ListCDSInterventions[i].TriggerObjects;
				_table.Rows.Add(row);
			}
			if(_table.Rows.Count==0) {
				DialogResult=DialogResult.Cancel;
				return;//should never happen
			}
			this.ShowDialog();
		}

		private void butOK_Click(object sender,EventArgs e) {
			DialogResult=DialogResult.OK;
		}
	}
}