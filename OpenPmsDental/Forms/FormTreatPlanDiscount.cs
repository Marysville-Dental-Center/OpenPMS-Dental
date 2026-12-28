using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Procs;
using System.Linq;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormTreatmentPlanDiscount:FormODBase {
		private List<Procedure> _listProceduresOld;
		private List<Procedure> _listProcedures;

		public FormTreatmentPlanDiscount(List<Procedure> listProcedures) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_listProceduresOld=new List<Procedure>();
			for(int i=0;i<listProcedures.Count;i++) {
				_listProceduresOld.Add(listProcedures[i].Copy());
			}
			_listProcedures=listProcedures;
		}

		private void FormTreatmentPlanDiscount_Load(object sender,EventArgs e) {
			textPercentage.Text=PrefC.GetDoubleText(PrefName.TreatPlanDiscountPercent);
		}

		///<summary>MA-ROUTE-PROC (docs/specs/api-procedures.md, W24): the discount of all of them through the OpenPMS API, in one call with its log; those of an ortho case
		///are left, and the API says how many.</summary>
		private void SaveRouted(decimal percent) {
			List<string> listWarnings;
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				(_,listWarnings)=ProcedureSaves.Discount(_listProcedures,percent,
					x => x.Code=="discount_exists" ? ProcedureCalls.Yes : null);//butSave_Click has asked
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;
			}
			if(listWarnings.Count>0) {
				MessageBox.Show(this,string.Join("\r\n",listWarnings));
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			int countProcsLinkedToOrthoCase=0;
			if(!decimal.TryParse(textPercentage.Text,out decimal percent)) {
				MsgBox.Show(this,"Percent is invalid. Please enter a valid number to continue.");
				return;
			}
			bool hasDiscount=false;
			for(int i=0;i<_listProcedures.Count;i++) {
				if(_listProcedures[i].Discount!=0) {
					hasDiscount=true;
					break;
				}
			}
			if(hasDiscount //A discount exists for a procedure
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"One or more of the selected procedures has a discount value already set.  This will overwrite current discount values with a new value.  Continue?")) 
			{
				return;
			}
			if(ProceduresArea.IsOn()) {
				SaveRouted(percent);
				return;
			}
			List<long> listProcNumsLinkedToOrthoCases=OrthoProcLinks.GetManyForProcs(_listProcedures.Select(x => x.ProcNum).ToList()).Select(y => y.ProcNum).ToList();
			for(int j=0;j<_listProcedures.Count;j++) {
				if(listProcNumsLinkedToOrthoCases.Contains(_listProcedures[j].ProcNum)) {
					countProcsLinkedToOrthoCase++;
				}
				else {
					_listProcedures[j].Discount=Procedures.GetPercentDiscount(_listProcedures[j],percent);//0 clears an old discount
				}
				if(_listProcedures[j].Discount!=_listProceduresOld[j].Discount) {//Discount was changed
					string message=Lan.g(this,"Discount created or changed from Treat Plan module for procedure")
						+": "+ProcedureCodes.GetProcCode(_listProcedures[j].CodeNum).ProcCode+"  "+Lan.g(this,"Dated")
						+": "+_listProcedures[j].ProcDate.ToShortDateString()+"  "+Lan.g(this,"With a Fee of")+": "+_listProcedures[j].ProcFeeTotal.ToStringNetFx("c")+".  "+Lan.g(this,"Attributed a")+" "+percent.ToString()
					+" "+Lan.g(this,"percent discount, changing the discount value from")+" "+_listProceduresOld[j].Discount.ToStringNetFx("c")+" "+Lan.g(this,"to")+" "+_listProcedures[j].Discount.ToStringNetFx("c");
					SecurityLogs.MakeLogEntry(EnumPermType.TreatPlanDiscountEdit,_listProcedures[j].PatNum,message);
				}
				Procedures.Update(_listProcedures[j],_listProceduresOld[j]);
			}
			if(countProcsLinkedToOrthoCase>0) {
				string countProcsSkipped=countProcsLinkedToOrthoCase.ToString();
				MessageBox.Show(this,Lans.g(this,"Procedures attached to ortho cases cannot have discounts. Procedures skipped:")+" "+countProcsSkipped);
			}
			DialogResult=DialogResult.OK;
		}

	}
}