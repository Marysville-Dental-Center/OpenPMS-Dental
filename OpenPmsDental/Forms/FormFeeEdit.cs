using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormFeeEdit : FormODBase {
		///<summary></summary>
		public Fee FeeCur;
		///<summary></summary>
		public bool IsNew;

		///<summary></summary>
		public FormFeeEdit(){//(Fee feeCur){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			//FeeCur=feeCur;
			//checkDefFee.Checked=FeeCur.UseDefaultFee;
			//checkDefCov.Checked=FeeCur.UseDefaultCov;
			Lan.F(this, new System.Windows.Forms.Control[] {
				//exclude:
				this.checkDefCov,
				this.checkDefFee,
			});
		}

		private void FormFeeEdit_Load(object sender, System.EventArgs e) {
			FeeSched feeSched=FeeScheds.GetFirstOrDefault(x => x.FeeSchedNum==FeeCur.FeeSched);
			if(!FeeL.CanEditFee(feeSched,FeeCur.ProvNum,FeeCur.ClinicNum)) {
				DialogResult=DialogResult.Cancel;
				Close();
				return;
			}
			Location=new Point(Location.X-190,Location.Y-20);
			textFee.Text=FeeCur.Amount.ToStringNetFx("F");
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!textFee.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry error first."));
				return;
			}
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				SaveRouted();
				return;
			}
			DateTime datePrevious=FeeCur.SecDateTEdit;
			if(textFee.Text==""){
				Fees.Delete(FeeCur);
			}
			else if(CompareDouble.IsEqual(FeeCur.Amount,PIn.Double(textFee.Text))) {
				DialogResult=DialogResult.OK;
				return;
			}
			else{
				Fee feeOld=FeeCur.Copy();
				FeeCur.Amount=PIn.Double(textFee.Text);
				Fees.Update(FeeCur,feeOld);//Fee object always created and inserted externally first
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ProcFeeEdit,0,Lan.g(this,"Procedure")+": "+ProcedureCodes.GetStringProcCode(FeeCur.CodeNum)
				+", "+Lan.g(this,"Fee: ")+""+FeeCur.Amount.ToStringNetFx("c")+", "+Lan.g(this,"Fee Schedule")+": "+FeeScheds.GetDescription(FeeCur.FeeSched)
				+". "+Lan.g(this,"Manual edit in Edit Fee window."),FeeCur.CodeNum,DateTime.MinValue);
			SecurityLogs.MakeLogEntry(EnumPermType.LogFeeEdit,0,Lan.g(this,"Fee Updated"),FeeCur.FeeNum,datePrevious);
			DialogResult=DialogResult.OK;
		}

		///<summary>MA-ROUTE-INS: a new fee is made here, not before the window opened, and the API writes the audit trail. Refused, the window stays open.</summary>
		private void SaveRouted() {
			Fee feeNew=FeeCur.Copy();
			feeNew.Amount=PIn.Double(textFee.Text);
			bool isBlank=textFee.Text=="";
			try {
				if(FeeCur.FeeNum==0) {
					if(!isBlank) {
						Fees.Insert(feeNew);
					}
				}
				else if(isBlank) {
					Fees.Delete(FeeCur);
				}
				else {
					Fees.Update(feeNew,FeeCur);
				}
			}
			catch(ApplicationException ex) {
				InsuranceL.ShowRefusal(ex);
				return;
			}
			if(!isBlank) {
				FeeCur.FeeNum=feeNew.FeeNum;
				FeeCur.Amount=feeNew.Amount;
			}
			DialogResult=DialogResult.OK;
		}

		private void FormFeeEdit_Closing(object sender, System.ComponentModel.CancelEventArgs e) {
			if(DialogResult==DialogResult.OK || InsuranceCalls.IsOn()) {
				return;
			}
			if(IsNew){
				Fees.Delete(FeeCur);
			}
		}

	}
}
