using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using System.Linq;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class FormBenefitElectHistory:FormODBase {
		private List<BenefitRequestShown> _listBenefitRequestShowns=new List<BenefitRequestShown>();
		private long _planNum;
		private long _patPlanNum;
		public List<Benefit> ListBenefits;
		private long _subNum;
		private long _subPatNum;
		private long _carrierNum;
		///<summary>The patient whose insurance plan is open.</summary>
		private long _patNumPlan;

		public FormBenefitElectHistory(long planNum,long patPlanNum,long subNum,long subPatNum,long carrierNum,long patNumPlan) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_planNum=planNum;
			_patPlanNum=patPlanNum;
			_subNum=subNum;
			_subPatNum=subPatNum;
			_carrierNum=carrierNum;
			_patNumPlan=patNumPlan;
		}

		private void FormBenefitElectHistory_Load(object sender,EventArgs e) {
			if(!FillGrid()) {
				DialogResult=DialogResult.Cancel;
			}
		}

		///<summary>False when they cannot be read, which was said; the list stays as it was.</summary>
		private bool FillGrid(){
			if(!InsuranceReadsL.TryRead(this,() => _listBenefitRequestShowns=BenefitRequestShown.Read(_planNum,_subNum,_subPatNum))) {
				return false;
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn column=new GridColumn(Lan.g(this,"Date"),100);
			gridMain.Columns.Add(column);
			column=new GridColumn(Lan.g(this,"Patient"),100);
			gridMain.Columns.Add(column);
			column=new GridColumn(Lan.g(this,"Response"),100);
			gridMain.Columns.Add(column);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listBenefitRequestShowns.Count;i++){
				row=new GridRow();
				row.Cells.Add(_listBenefitRequestShowns[i].Request.DateTimeTrans.ToShortDateString());
				row.Cells.Add(_listBenefitRequestShowns[i].Name);
				row.Cells.Add(_listBenefitRequestShowns[i].Request.Note);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			return true;
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Etrans etrans=_listBenefitRequestShowns[e.Row].Request;
			if(etrans.Etype==EtransType.Eligibility_CA) {
				if(InsuranceLists.IsOn() && !ClaimReads.IsOn()) {
					etrans=Etranss.GetEtrans(etrans.EtransNum);//Edit Transaction reads the rest of it only when the area of claims is read through the API
					if(etrans==null) {
						MsgBox.Show(this,"This request was deleted by another user.");
						FillGrid();
						return;
					}
				}
				using FormEtransEdit formEtransEdit=new FormEtransEdit();
				formEtransEdit.EtransCur=etrans;
				formEtransEdit.ShowDialog();
			}
			else {
				string settingErrors271=X271.ValidateSettings();
				if(settingErrors271!="") {
					MessageBox.Show(settingErrors271);
					return;
				}
				bool isDependent=(etrans.PatNum!=0 && _subPatNum!=etrans.PatNum);//Old rows will be 0, but when 0 then request was for subscriber.
				Carrier carrier=Carriers.GetCarrier(_carrierNum);
				using FormEtrans270Edit formEtrans270Edit=new FormEtrans270Edit(_patPlanNum,_planNum,_subNum,isDependent,_subPatNum,carrier.IsCoinsuranceInverted);
				formEtrans270Edit.EtransCur=etrans;
				formEtrans270Edit.PatNumPlan=_patNumPlan;
				formEtrans270Edit.ListBenefits=ListBenefits;
				formEtrans270Edit.ShowDialog();
			}
			FillGrid();
		}

	}
}