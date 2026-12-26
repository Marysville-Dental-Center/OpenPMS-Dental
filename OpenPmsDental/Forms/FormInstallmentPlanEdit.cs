using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormInstallmentPlanEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public InstallmentPlan InstallmentPlanCur;
		public bool IsNew;
		///<summary>As the window opened with it.</summary>
		private InstallmentPlan _installmentPlanOld;

		public FormInstallmentPlanEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<InstallmentPlan>(textNote,nameof(InstallmentPlan.Note));
			Lan.F(this);
		}

		private void FormInstallmentPlanEdit_Load(object sender,EventArgs e) {
			_installmentPlanOld=InstallmentPlanCur.Copy();
			textDateAgreement.Text=InstallmentPlanCur.DateAgreement.ToShortDateString();
			textDateFirstPay.Text=InstallmentPlanCur.DateFirstPayment.ToShortDateString();
			textMonthlyPayment.Text=InstallmentPlanCur.MonthlyPayment.ToStringNetFx("f");
			textAPR.Text=InstallmentPlanCur.APR.ToStringNetFx();
			textNote.Text=InstallmentPlanCur.Note;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Are you sure you would like to delete this installment plan?")) {
				return;
			}
			if(!LedgerL.TrySave(this,() => InstallmentPlans.Delete(InstallmentPlanCur.InstallmentPlanNum))) {
				return;
			}
			if(!LedgerCalls.IsOn())
			InstallmentPlans.MakeLogEntry(InstallmentPlanCur,isDeleted:true);
			DialogResult=DialogResult.Cancel;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textDateAgreement.IsValid() || !textDateFirstPay.IsValid()) {
				MsgBox.Show(this,"Please enter valid dates.");
				return;
			}
			if(!textMonthlyPayment.IsValid()) {
				MsgBox.Show(this,"Please enter a valid monthly payment.");
				return;
			}
			if(!textAPR.IsValid()){
				MsgBox.Show(this,"Please enter a valid annual percentage rate (APR).");
				return;
			}
			InstallmentPlan installmentPlanOld=InstallmentPlanCur.Copy();
			InstallmentPlanCur.DateAgreement=PIn.Date(textDateAgreement.Text);
			InstallmentPlanCur.DateFirstPayment=PIn.Date(textDateFirstPay.Text);
			InstallmentPlanCur.MonthlyPayment=PIn.Double(textMonthlyPayment.Text);
			InstallmentPlanCur.APR=PIn.Float(textAPR.Text);
			InstallmentPlanCur.Note=PIn.String(textNote.Text);
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: with its log line
				if(LedgerL.TrySave(this,() => {
					if(IsNew) {
						InstallmentPlanCur.InstallmentPlanNum=InstallmentPlans.Insert(InstallmentPlanCur);
						return;
					}
					LedgerCalls.IsRouted();//throws when the API cannot be used
					ApiRows.Update(InstallmentPlanCur,_installmentPlanOld);//refused when someone else changed the same since
				})) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(IsNew) {
				InstallmentPlanCur.InstallmentPlanNum=InstallmentPlans.Insert(InstallmentPlanCur);
				InstallmentPlans.MakeLogEntry(InstallmentPlanCur);
			}
			else {
				InstallmentPlans.Update(InstallmentPlanCur);
				InstallmentPlans.MakeLogEntry(InstallmentPlanCur,installmentPlanOld);
			}
			DialogResult=DialogResult.OK;
		}

	}
}