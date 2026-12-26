using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FormHL7DefSegmentEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public HL7DefSegment HL7DefSegmentCur;
		public bool IsHL7DefInternal;
		public HL7InternalType HL7InternalType_;
		///<summary>Through the OpenPMS API: the segment was deleted in this window. FormHL7DefMessageEdit takes it out of its message.</summary>
		public bool IsDeleted;
		///<summary>Whether the segment is part of a definition kept in memory, which FormHL7DefEdit saves whole through the OpenPMS API.</summary>
		private readonly bool _isInMemory=SetupListsApi.IsOn();

		///<summary></summary>
		public FormHL7DefSegmentEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<HL7DefSegment>(textNote,nameof(HL7DefSegment.Note));
			Lan.F(this);
		}

		private void FormHL7DefSegmentEdit_Load(object sender,EventArgs e) {
			FillGrid();
			for(int i=0;i<Enum.GetNames(typeof(SegmentNameHL7)).Length;i++) {
				comboSegmentName.Items.Add(Lan.g("enumSegmentNameHL7",Enum.GetName(typeof(SegmentNameHL7),i).ToString()));
			}
			if(HL7DefSegmentCur!=null) {
				comboSegmentName.SelectedIndex=(int)HL7DefSegmentCur.SegmentName;
				textItemOrder.Text=HL7DefSegmentCur.ItemOrder.ToString();
				checkCanRepeat.Checked=HL7DefSegmentCur.CanRepeat;
				checkIsOptional.Checked=HL7DefSegmentCur.IsOptional;
				textNote.Text=HL7DefSegmentCur.Note;
			}
			if(IsHL7DefInternal || HL7InternalType_==HL7InternalType.MedLabv2_3) {
				butSave.Enabled=false;
				butDelete.Enabled=false;
				labelDelete.Visible=true;
				butAdd.Enabled=false;
				if(HL7InternalType_==HL7InternalType.MedLabv2_3) {
					labelDelete.Text=Lan.g(this,"The segments and their item orders cannot be modified in a MedLabv2_3 definition.");
				}
			}
		}

		private void FillGrid() {
			if(!IsHL7DefInternal && !HL7DefSegmentCur.IsNew && !_isInMemory) {
				HL7DefSegmentCur.hl7DefFields=HL7DefFields.GetFromDb(HL7DefSegmentCur.HL7DefSegmentNum);
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g(this,"Field Name"),180);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Fixed Text"),240);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Type"),40);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Order"),40,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Table ID"),75);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			if(HL7DefSegmentCur!=null && HL7DefSegmentCur.hl7DefFields!=null) {
				for(int i=0;i<HL7DefSegmentCur.hl7DefFields.Count;i++) {
					GridRow row=new GridRow();
					row.Cells.Add(HL7DefSegmentCur.hl7DefFields[i].FieldName);
					row.Cells.Add(HL7DefSegmentCur.hl7DefFields[i].FixedText);
					row.Cells.Add(Lan.g("enumDataTypeHL7",HL7DefSegmentCur.hl7DefFields[i].DataType.ToString()));
					row.Cells.Add(HL7DefSegmentCur.hl7DefFields[i].OrdinalPos.ToString());
					row.Cells.Add(HL7DefSegmentCur.hl7DefFields[i].TableId);
					gridMain.ListGridRows.Add(row);
				}
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using FormHL7DefFieldEdit formHL7DefFieldEdit=new FormHL7DefFieldEdit();
			formHL7DefFieldEdit.HL7DefFieldCur=HL7DefSegmentCur.hl7DefFields[e.Row];
			formHL7DefFieldEdit.IsHL7DefInternal=IsHL7DefInternal;
			formHL7DefFieldEdit.ShowDialog();
			TakeField(formHL7DefFieldEdit);
			FillGrid();
		}

		///<summary>Through the OpenPMS API: puts the field in the segment, or takes a deleted one out.</summary>
		private void TakeField(FormHL7DefFieldEdit formHL7DefFieldEdit) {
			if(!_isInMemory || IsHL7DefInternal || formHL7DefFieldEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			if(HL7DefSegmentCur.hl7DefFields==null) {
				HL7DefSegmentCur.hl7DefFields=new List<HL7DefField>();
			}
			if(formHL7DefFieldEdit.IsDeleted) {
				HL7DefSegmentCur.hl7DefFields.Remove(formHL7DefFieldEdit.HL7DefFieldCur);
				return;
			}
			HL7DefEdit.PutInOrder(HL7DefSegmentCur.hl7DefFields,formHL7DefFieldEdit.HL7DefFieldCur,x => x.OrdinalPos);
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete Segment?")) {
				return;
			}
			if(HL7DefSegmentCur.IsNew) {//nothing was saved yet
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(_isInMemory) {
				IsDeleted=true;
				DialogResult=DialogResult.OK;
				return;
			}
			for(int f=0;f<HL7DefSegmentCur.hl7DefFields.Count;f++) {
				HL7DefFields.Delete(HL7DefSegmentCur.hl7DefFields[f].HL7DefFieldNum);
			}
			HL7DefSegments.Delete(HL7DefSegmentCur.HL7DefSegmentNum);
			DialogResult=DialogResult.OK;
		}

		private void butAdd_Click(object sender,EventArgs e) {
			if(HL7DefSegmentCur.IsNew && !_isInMemory) {
				HL7DefSegments.Insert(HL7DefSegmentCur);
				HL7DefSegmentCur.IsNew=false;
			}
			using FormHL7DefFieldEdit formHL7DefFieldEdit=new FormHL7DefFieldEdit();
			formHL7DefFieldEdit.HL7DefFieldCur=new HL7DefField();
			formHL7DefFieldEdit.HL7DefFieldCur.HL7DefSegmentNum=HL7DefSegmentCur.HL7DefSegmentNum;
			formHL7DefFieldEdit.HL7DefFieldCur.IsNew=true;
			formHL7DefFieldEdit.HL7DefFieldCur.FixedText="";
			formHL7DefFieldEdit.IsHL7DefInternal=false;
			formHL7DefFieldEdit.ShowDialog();
			TakeField(formHL7DefFieldEdit);
			FillGrid();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			//not enabled if internal
			if(!textItemOrder.IsValid()) {
				MsgBox.Show(this,"Please fix data entry error first.");
				return;
			}
			HL7DefSegmentCur.SegmentName=(SegmentNameHL7)comboSegmentName.SelectedIndex;
			HL7DefSegmentCur.ItemOrder=PIn.Int(textItemOrder.Text);
			HL7DefSegmentCur.CanRepeat=checkCanRepeat.Checked;
			HL7DefSegmentCur.IsOptional=checkIsOptional.Checked;
			HL7DefSegmentCur.Note=textNote.Text;
			string headerProblem=HL7DefSegments.GetHeaderProblem(HL7DefSegmentCur);
			if(headerProblem!="") {
				MsgBox.Show(this,headerProblem);
				return;
			}
			if(_isInMemory) {
				HL7DefSegmentCur.IsNew=false;
			}
			else if(HL7DefSegmentCur.IsNew) {
				HL7DefSegments.Insert(HL7DefSegmentCur);
			}
			else {
				HL7DefSegments.Update(HL7DefSegmentCur);
			}
			DialogResult=DialogResult.OK;
		}

	}
}