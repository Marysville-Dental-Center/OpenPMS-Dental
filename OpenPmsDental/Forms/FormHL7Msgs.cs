using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class FormHL7Msgs:FormODBase {
		private long _patNumSelected;
		private List<HL7Msg> _listHL7Msgs;
		///<summary>This gets set externally beforehand.  Lets user quickly select the HL7 messages for the current patient.</summary>
		public long PatNumCur;
		///<summary>Set beforehand by an alert about a message: the window opens on its day, with the message selected and open. 0: none.</summary>
		public long HL7MsgNumShown;

		public FormHL7Msgs() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormHL7Msgs_Load(object sender,EventArgs e) {
			textDateStart.Text=DateTime.Today.ToShortDateString();//Set both start and stop date to today to limit the number of messages that load immediately
			textDateEnd.Text=DateTime.Today.ToShortDateString();
			comboHL7Status.Items.Add(Lan.g(this,"All"));
			comboHL7Status.SelectedIndex=0;
			foreach(HL7MessageStatus hL7MessageStatus in Enum.GetValues(typeof(HL7MessageStatus))) {//in their order: the box's index is the filter
				comboHL7Status.Items.Add(Hl7InterfaceL.GetTextOfStatus(hL7MessageStatus));
			}
			_patNumSelected=0;
			HL7Msg hL7Msg=null;
			if(HL7MsgNumShown>0 && SetupListsL.TryRead(OpenPmsDentalBusiness.Api.SetupLists.SetupListsApi.IsOn(),() => hL7Msg=HL7Msgs.GetOne(HL7MsgNumShown)) && hL7Msg!=null) {
				textDateStart.Text=hL7Msg.DateTStamp.ToShortDateString();
				textDateEnd.Text=hL7Msg.DateTStamp.ToShortDateString();
			}
			FillGrid();
			if(HL7MsgNumShown>0) {
				Shown+=FormHL7Msgs_ShownOnMessage;
			}
		}

		///<summary>After the window is there, so that the message's own window stands in front of it.</summary>
		private void FormHL7Msgs_ShownOnMessage(object sender,EventArgs e) {
			int index=_listHL7Msgs?.FindIndex(x => x.HL7MsgNum==HL7MsgNumShown)??-1;
			if(index<0) {
				MsgBox.Show(this,"This message is not there any more.");
				return;
			}
			gridMain.SetSelected(index,true);
			gridMain.ScrollToIndex(index);
			OpenMessage(index);
		}

		private void FillGrid() {
			if(!textDateStart.IsValid() || !textDateEnd.IsValid()) {
				return;
			}
			if(_patNumSelected>0) {
				textPatient.Text=NamesOfPatients.Get(new[] { _patNumSelected }).FirstOrDefault()?.GetNameLF()??"";
			}
			else {
				textPatient.Text="";
			}
			_listHL7Msgs=HL7Msgs.GetHL7Msgs(PIn.Date(textDateStart.Text),PIn.Date(textDateEnd.Text),_patNumSelected,comboHL7Status.SelectedIndex);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g(this,"DateTime"),180);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Patient"),170);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"AptNum"),60);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Status"),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Note"),385);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			if(_listHL7Msgs==null) {
				gridMain.EndUpdate();
				return;
			}
			List<Patient> listPatients=NamesOfPatients.Get(_listHL7Msgs.Select(x => x.PatNum));
			for(int i=0;i<_listHL7Msgs.Count;i++) {
				GridRow row=new GridRow();
				row.Cells.Add(_listHL7Msgs[i].DateTStamp.ToString());
				row.Cells.Add(listPatients.Find(x => x.PatNum==_listHL7Msgs[i].PatNum)?.GetNameFL()??"");
				if(_listHL7Msgs[i].AptNum>0) {
					row.Cells.Add(_listHL7Msgs[i].AptNum.ToString());
				}
				else {
					row.Cells.Add("");
				}
				row.Cells.Add(Hl7InterfaceL.GetTextOfStatus(_listHL7Msgs[i].HL7Status));
				row.Cells.Add(_listHL7Msgs[i].Note);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,UI.ODGridClickEventArgs e) {
			OpenMessage(e.Row);
		}

		private void OpenMessage(int index) {
			using FormHL7MsgEdit formHL7MsgEdit=new FormHL7MsgEdit();
			formHL7MsgEdit.HL7MsgCur=HL7Msgs.GetOne(_listHL7Msgs[index].HL7MsgNum);
			formHL7MsgEdit.ShowDialog();
			FillGrid();
		}

		private void comboHL7Status_SelectedIndexChanged(object sender,EventArgs e) {
			FillGrid();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void butCurrent_Click(object sender,EventArgs e) {
			_patNumSelected=PatNumCur;
			FillGrid();
		}

		private void butFind_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			_patNumSelected=frmPatientSelect.PatNumSelected;
			FillGrid();
		}

		private void butAll_Click(object sender,EventArgs e) {
			_patNumSelected=0;
			FillGrid();
		}

	}
}