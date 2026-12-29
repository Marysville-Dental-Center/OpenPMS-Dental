using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using System.Data;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {

	public partial class FormPatFieldDefEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public bool HasChanged;
		public PatFieldDef PatFieldDefCur;
		private string _fieldNameOld;
		private List<PatFieldType> _listPatFieldTypesCareCredit=PatFieldDefs.GetListPatFieldTypesCareCredit();
		private List<PatFieldPickItem> _listPatFieldPickItems=new List<PatFieldPickItem>();
		///<summary>The field with its pick list: saved row by row while the window is open, or, through the OpenPMS API, whole by Save.</summary>
		private PatFieldDefEdit _patFieldDefEdit;

		///<summary></summary>
		public FormPatFieldDefEdit() {
			// Required for Windows Form Designer support
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<PatFieldDef>(textName,nameof(PatFieldDef.FieldName));
			Lan.F(this);
		}

		private void FormPatFieldDefEdit_Load(object sender, EventArgs e) {
			_patFieldDefEdit=new PatFieldDefEdit(PatFieldDefCur);
			textName.Text=PatFieldDefCur.FieldName;
			TogglePickList(makeVisible:false);
			textName.ReadOnly=false;
			comboFieldType.Items.Clear();
			//InCaseOfEmergency DEPRECATED. (Only used 16.3.1,deprecated by 16.3.4)
			List<PatFieldType> listPatFieldTypes=Enum.GetValues(typeof(PatFieldType)).Cast<PatFieldType>().Where(x => x!=PatFieldType.InCaseOfEmergency).ToList();
			comboFieldType.Items.Clear();
			comboFieldType.Items.AddList(listPatFieldTypes,x => x.GetDescription());
			comboFieldType.SetSelectedEnum(PatFieldDefCur.FieldType);
			if(!IsNew) {
				_fieldNameOld=PatFieldDefCur.FieldName;
				checkHidden.Checked=PatFieldDefCur.IsHidden;
			}
			if(comboFieldType.GetSelected<PatFieldType>()==PatFieldType.PickList) {
				TogglePickList(makeVisible:true);
				FillGrid();
			}
			if(_listPatFieldTypesCareCredit.Contains(comboFieldType.GetSelected<PatFieldType>())) {
				comboFieldType.Enabled=false;
			}
		}

		private void comboFieldType_SelectedIndexChanged(object sender,EventArgs e) {
			if(!IsNew) {
				//todo: check existing values to make sure that it makes sense to change the type.  Especially when moving to currency or date.
			}
			TogglePickList(makeVisible:false);
			textName.ReadOnly=false;
			if(comboFieldType.GetSelected<PatFieldType>()==PatFieldType.PickList) {
				TogglePickList(makeVisible:true);
			}
		}

		private void buttonDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			//if deleting CareCredit type and it will leave 0 of that CareCredit type, don't allow.
			if(PatFieldDefs.IsLastOfCareCreditType(PatFieldDefCur)) {
				string str=Lang.g(this,"Not allowed to delete because this is the last field def with the type")
					+" "+PatFieldDefCur.FieldType.ToString()+".";
				MsgBox.Show(str);
				return;
			}
			// If picklist, check all picklist items associated with that PatFieldDefNum
			if(comboFieldType.GetSelected<PatFieldType>()==PatFieldType.PickList && !PatFieldDefEdit.IsUseAskedBySave()) {
				string message="";
				List<PatFieldPickItem> listPatFieldPickItems=PatFieldPickItems.GetWhere(x=>x.PatFieldDefNum==PatFieldDefCur.PatFieldDefNum);
				for(int i=0;i<listPatFieldPickItems.Count;i++) {
					List<long> listPatNumsUsingPickItem=PatFields.GetPatNumsUsingPickItem(listPatFieldPickItems[i].Name,PatFieldDefCur.FieldName);
					if(listPatNumsUsingPickItem.Count>0) {
						message+="\r\n"+listPatFieldPickItems[i].Name;
					}
				}
				if(message!="") {
					string str=Lang.g(this,"Not allowed to delete because the following pick list items are still in use:");
					MsgBox.Show(str+message);
					return;
				}
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this item?")) {
				return;
			}
			try {
				if(!SetupListsL.TrySave(() => PatFieldDefs.Delete(PatFieldDefCur))) {//Throws exception if in use
					return;
				}
				HasChanged=true;
			}
			catch(ApplicationException ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			if(!SetupListsApi.IsOn()) {//else the API deleted them with the field
				FieldDefLinks.DeleteForFieldDefNum(PatFieldDefCur.PatFieldDefNum,FieldDefTypes.Patient);//Delete any FieldDefLinks to this PatFieldDef
			}
			PatFieldDefCur=null;
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(_fieldNameOld!=textName.Text && !IsNew) {
				if(_listPatFieldTypesCareCredit.Contains(PatFieldDefCur.FieldType) && PatFields.IsFieldNameInUse(_fieldNameOld)) {
					MsgBox.Show(this,"CareCredit field name currently being used. Cannot rename.");
					textName.Text=_fieldNameOld;
					return;
				}
			}
			if(IsNew || _fieldNameOld!=textName.Text) {
				string nameProblem=PatFieldDefs.GetNameProblem(textName.Text,PatFieldDefCur.PatFieldDefNum);
				if(nameProblem!="") {
					MsgBox.Show(this,nameProblem);
					return;
				}
			}
			//Before PatFieldDefCur changes: it is the row in the list behind this window, which Up and Down write.
			if(comboFieldType.GetSelected<PatFieldType>()==PatFieldType.PickList && _listPatFieldPickItems.Count==0) {
				MsgBox.Show(this,"List cannot be blank.");
				return;
			}
			PatFieldDef patFieldDefOld=PatFieldDefCur.Copy();
			PatFieldDefCur.FieldName=textName.Text;
			PatFieldDefCur.IsHidden=checkHidden.Checked;
			PatFieldDefCur.FieldType=comboFieldType.GetSelected<PatFieldType>();
			if(!SetupListsL.TrySave(() => _patFieldDefEdit.Save(IsNew ? null : _fieldNameOld),PatFieldDefCur,patFieldDefOld)) {
				return;
			}
			HasChanged=true;
			if(_patFieldDefEdit.IsDisplayFieldRenamed) {
				SetupListsL.SetInvalid(InvalidType.DisplayFields);
			}
			DialogResult=DialogResult.OK;
		}

		private void FillGrid() {
			_listPatFieldPickItems=_patFieldDefEdit.GetItems();
			gridPickListItems.BeginUpdate();
			gridPickListItems.Columns.Clear();
			GridColumn gridColumn;
			gridColumn=new GridColumn(Lan.g(this,"Hidden"),50,HorizontalAlignment.Center);
			gridPickListItems.Columns.Add(gridColumn);
			gridColumn=new GridColumn(Lan.g(this,"Item Name"),200) { IsWidthDynamic=true };
			gridPickListItems.Columns.Add(gridColumn);
			gridColumn=new GridColumn(Lan.g(this,"Abbr"),50,HorizontalAlignment.Center);
			gridPickListItems.Columns.Add(gridColumn);
			gridPickListItems.ListGridRows.Clear();
			for(int i=0;i<_listPatFieldPickItems.Count;i++) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(_listPatFieldPickItems[i].IsHidden?"X":"");
				gridRow.Cells.Add(_listPatFieldPickItems[i].Name);
				gridRow.Cells.Add(_listPatFieldPickItems[i].Abbreviation);
				gridRow.Tag=_listPatFieldPickItems[i];
				gridPickListItems.ListGridRows.Add(gridRow);
			}
			gridPickListItems.EndUpdate();
			comboFieldType.Enabled=true;
			labelFieldType.Text="Field Type";
			if(comboFieldType.GetSelected<PatFieldType>()==PatFieldType.PickList && _listPatFieldPickItems.Count>0) {
				comboFieldType.Enabled=false;
				labelFieldType.Text="Field Type  (Picklist must be empty to change type)";
			}
		}

		private void gridPickListItems_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			PatFieldPickItem patFieldPickItem=(PatFieldPickItem)gridPickListItems.ListGridRows[e.Row].Tag;
			FrmPatFieldPickItem frmPatFieldPickItem=new FrmPatFieldPickItem();
			frmPatFieldPickItem.PatFieldPickItemCur=patFieldPickItem;
			frmPatFieldPickItem.PatFieldDefEditCur=_patFieldDefEdit;
			frmPatFieldPickItem.ShowDialog();
			if(frmPatFieldPickItem.IsDialogCancel) {
				return;
			}
			HasChanged=true;
			PatFieldPickItems.RefreshCache();
			FillGrid();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			PatFieldPickItem patFieldPickItem=new PatFieldPickItem();
			patFieldPickItem.IsNew=true;
			patFieldPickItem.ItemOrder=_listPatFieldPickItems.Count;
			patFieldPickItem.PatFieldDefNum=PatFieldDefCur.PatFieldDefNum;
			FrmPatFieldPickItem frmPatFieldPickItem=new FrmPatFieldPickItem();
			frmPatFieldPickItem.PatFieldPickItemCur=patFieldPickItem;
			frmPatFieldPickItem.PatFieldDefEditCur=_patFieldDefEdit;
			frmPatFieldPickItem.ShowDialog();
			if(frmPatFieldPickItem.IsDialogCancel) {
				return;
			}
			HasChanged=true;
			PatFieldPickItems.RefreshCache();
			FillGrid();
		}

		private void butUp_Click(object sender,EventArgs e) {
			if(gridPickListItems.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item in the grid first.");
				return;
			}
			List<int> listSelectedIncides=gridPickListItems.SelectedIndices.ToList();
			if(listSelectedIncides.Min()==0) { //Can't go up anymore
				return;
			}
			for(int i=0;i<listSelectedIncides.Count;i++) {
				_listPatFieldPickItems.Reverse(listSelectedIncides[i]-1,2);
			}
			HasChanged=true;
			_patFieldDefEdit.SetOrder(_listPatFieldPickItems); //Does PatFieldPickItems.RefreshCache(); in method
			FillGrid();
			for(int i=0;i<listSelectedIncides.Count;i++) {
				gridPickListItems.SetSelected(listSelectedIncides[i]-1,true);
			}
		}

		private void butDown_Click(object sender,EventArgs e) {
			if(gridPickListItems.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item in the grid first.");
				return;
			}
			List<int> listSelectedIncides=gridPickListItems.SelectedIndices.ToList();
			if(listSelectedIncides.Max()==_listPatFieldPickItems.Count-1) { //Can't go down anymore
				return;
			}
			for(int i= listSelectedIncides.Count-1;i>=0;i--) {
				_listPatFieldPickItems.Reverse(listSelectedIncides[i],2);
			}
			HasChanged=true;
			_patFieldDefEdit.SetOrder(_listPatFieldPickItems); //Does PatFieldPickItems.RefreshCache(); in method
			FillGrid();
			for(int i=0;i<listSelectedIncides.Count;i++) {
				gridPickListItems.SetSelected(listSelectedIncides[i]+1,true);
			}
		}


		private void TogglePickList(bool? makeVisible=null) {
			if(makeVisible==true) {
				gridPickListItems.Visible=true;
				butAdd.Visible=true;
				butUp.Visible=true;
				butDown.Visible=true;
				butMerge.Visible=true;
			}
			else if(makeVisible==false) {
				gridPickListItems.Visible=false;
				butAdd.Visible=false;
				butUp.Visible=false;
				butDown.Visible=false;
				butMerge.Visible=false;
			}
			else {//to the opposite of whatever it was
				gridPickListItems.Visible=!gridPickListItems.Visible;
				butAdd.Visible=!butAdd.Visible;
				butUp.Visible=!butUp.Visible;
				butDown.Visible=!butDown.Visible;
				butMerge.Visible=!butMerge.Visible;
			}
		}

		private void butMerge_Click(object sender,EventArgs e) {
			if(gridPickListItems.SelectedIndices.Count()!=2) {
				MsgBox.Show(this,"Please select exactly 2 items to merge together.");
				return;
			}
			PatFieldPickItem patFieldPickItemA=_listPatFieldPickItems[gridPickListItems.SelectedIndices[0]];
			PatFieldPickItem patFieldPickItemB=_listPatFieldPickItems[gridPickListItems.SelectedIndices[1]];
			string mergeProblem=_patFieldDefEdit.GetMergeProblem(patFieldPickItemA,patFieldPickItemB);
			if(mergeProblem!="") {
				MsgBox.Show(this,mergeProblem);
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Once items have been merged, it is not possible to unmerge them.  Continue?")) {
				return;
			}
			if(!SetupListsL.TrySave(() => _patFieldDefEdit.Merge(patFieldPickItemA,patFieldPickItemB))) {
				return;
			}
			PatFieldPickItems.RefreshCache();
			FillGrid();
		}
	}
}