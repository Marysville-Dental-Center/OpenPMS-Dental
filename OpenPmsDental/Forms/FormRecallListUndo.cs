using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.RecallsArea;

namespace OpenPmsDental {
	public partial class FormRecallListUndo:FormODBase {
		public FormRecallListUndo() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRecallListUndo_Load(object sender,EventArgs e) {
			bool isTodayAlready=odDatePicker.GetDateTime()==DateTime.Today;//on January 1, which is the date that the box begins with: then its text does not change, and nobody would ask for the count
			odDatePicker.SetDateTime(DateTime.Today);
			if(isTodayAlready) {
				odDatePicker_DateTextChanged(this,EventArgs.Empty);
			}
		}

		private void odDatePicker_DateTextChanged(object sender,EventArgs e) {
			DateTime date=odDatePicker.GetDateTime();
			if(date!=DateTime.MinValue) {
				if(!ApiRouting.IsReadInThisBuild(ApiArea.Recalls)) {
					labelCount.Text=Commlogs.GetRecallUndoCount(date).ToString();
					return;
				}
				labelCount.Text="";
				if(!Security.IsAuthorized(EnumPermType.SecurityAdmin,true)) {
					return;//the OpenPMS API tells it only to whoever may undo; the others are stopped at OK
				}
				try {
					labelCount.Text=RecallListReads.GetUndoCount(date).ToString();
				}
				catch(ApiException ex) {
					MessageBox.Show(this,ex.Message);
				}
				return;
			}
			labelCount.Text="";
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			DateTime date=odDatePicker.GetDateTime();
			if(date==DateTime.MinValue) {
				MsgBox.Show(this,"Invalid date");
				return;
			}
			if(date < DateTime.Today.AddDays(-7)){
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Date is from more than one week ago.  Continue anyway?")){
					return;
				}
			}
			if(MessageBox.Show("Delete all "+labelCount.Text+" commlog entries?","",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
				return;
			}
			if(!SetupListsL.TrySave(() => Commlogs.RecallUndo(date,PIn.Int(labelCount.Text)))) {//MA-ROUTE-TASKS: refused when there are not as many any more
				odDatePicker_DateTextChanged(this,EventArgs.Empty);
				return;
			}
			MsgBox.Show(this,"Done");
			DialogResult=DialogResult.OK;
		}

	}
}