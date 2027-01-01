using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormEhrCarePlanEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS

		private EhrCarePlan _ehrCarePlan;
		private Snomed _snomedGoal;

		public FormEhrCarePlanEdit(EhrCarePlan ehrCarePlan) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<EhrCarePlan>(textInstructions,nameof(EhrCarePlan.Instructions));
			Lan.F(this);
			_ehrCarePlan=ehrCarePlan;
		}

		private void FormEhrCarePlanEdit_Load(object sender,EventArgs e) {
			//Stopped half-way, the box of the instructions was empty, and Save would store it so.
			if(!TaskSideWindows.TryRead(this,FillWindow)) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			textDate.Text=_ehrCarePlan.DatePlanned.ToShortDateString();
			_snomedGoal=null;
			if(!String.IsNullOrEmpty(_ehrCarePlan.SnomedEducation)) {//Blank if new
				_snomedGoal=Snomeds.GetByCode(_ehrCarePlan.SnomedEducation);
				textSnomedGoal.Text=_snomedGoal?.Description??"";//a code that is not in the list any more: Save asks for a goal
			}
			textInstructions.Text=_ehrCarePlan.Instructions;
		}

		private void butSnomedGoalSelect_Click(object sender,EventArgs e) {
			using FormSnomeds formS=new FormSnomeds();
			formS.IsSelectionMode=true;
			if(formS.ShowDialog()==DialogResult.OK) {
				_snomedGoal=formS.SnomedSelected;
				textSnomedGoal.Text=_snomedGoal.Description;
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(_ehrCarePlan.IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(ClinicalL.TrySave(() => EhrCarePlans.Delete(_ehrCarePlan.EhrCarePlanNum))) {
				DialogResult=DialogResult.OK;
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			DateTime date;
			try {
				date=DateTime.Parse(textDate.Text);
			}
			catch {
				MsgBox.Show(this,"Date invalid");
				return;
			}
			if(_snomedGoal==null) {
				MsgBox.Show(this,"Missing SNOMED CT goal");
				return;
			}
			EhrCarePlan ehrCarePlanOld=_ehrCarePlan.Clone();
			_ehrCarePlan.DatePlanned=date;
			_ehrCarePlan.SnomedEducation=_snomedGoal.SnomedCode;
			_ehrCarePlan.Instructions=textInstructions.Text;
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(ClinicalL.TrySave(() => HealthSaves.SaveRow(_ehrCarePlan,ehrCarePlanOld,_ehrCarePlan.IsNew),_ehrCarePlan,ehrCarePlanOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(_ehrCarePlan.IsNew) {
				EhrCarePlans.Insert(_ehrCarePlan);
			}
			else {
				EhrCarePlans.Update(_ehrCarePlan);
			}
			DialogResult=DialogResult.OK;
		}

	}
}