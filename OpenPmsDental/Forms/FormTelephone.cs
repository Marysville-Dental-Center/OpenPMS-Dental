using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormTelephone : FormODBase {

		///<summary></summary>
		public FormTelephone()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormTelephone_Load(object sender, System.EventArgs e) {
		
		}

		private void butReformat_Click(object sender, System.EventArgs e) {
			string problem=OpenPmsDentalBusiness.Api.PatientsArea.PatientCalls.IsDirect() ? "" : OpenPmsDentalBusiness.Api.PatientsArea.PatientsManySaves.GetProblemOfReformat();
			if(problem!="") {
				MsgBox.Show(this,problem);
				return;
			}
			if(CultureInfo.CurrentCulture.Name!="en-US"){
				if(MessageBox.Show(Lan.g(this,"Are you sure?  The phone number formatting is only meant for the United States?"),"",MessageBoxButtons.OKCancel)!=DialogResult.OK){
					return;
				}
			}
			if(!SetupListsL.TrySave(() => Patients.ReformatAllPhoneNumbers())) {
				return;
			}
			if(!OpenPmsDentalBusiness.Api.PatientsArea.PatientCalls.IsDirect()) {//MA-ROUTE-PAT: the API wrote the line and told the other computers
				DataValid.SetInvalidNoSignal(InvalidType.Carriers);
				MessageBox.Show(Lan.g(this,"Telephone numbers reformatted."));
				return;
			}
			//refresh carriers:
			DataValid.SetInvalid(InvalidType.Carriers);
			MessageBox.Show(Lan.g(this,"Telephone numbers reformatted."));
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Telephone");
		}

	}
}
