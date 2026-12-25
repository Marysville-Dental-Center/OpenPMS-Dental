using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental{
	/// <summary>description for FormBasicTemplate.</summary>
	public partial class FormProcTPEdit : FormODBase {
		private DateTime _dateTP;
		private bool _isSigned;
		private List<Def> _listDefsTxPriority;
		public ProcTP ProcTPCur;
		///<summary>The row as this window got it, to save only what the user changed.</summary>
		private readonly ProcTP _procTPOld;
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>The fee when the window opened, for the ProcTPEditFee log.</summary>
		private double _feeAmtOld;
		///<summary>Explains a read-only fee box. Null when the fee is editable.</summary>
		private System.Windows.Forms.ToolTip _toolTipFee;

		///<summary></summary>
		public FormProcTPEdit(ProcTP procTP,DateTime dateTP,bool isSigned)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			ProcTPCur=procTP.Copy();
			_procTPOld=procTP.Copy();
			_dateTP=dateTP;
			_isSigned=isSigned;
			_textLimits.Set<ProcTP>(textToothNumTP,nameof(ProcTP.ToothNumTP));
			_textLimits.Set<ProcTP>(textSurf,nameof(ProcTP.Surf));
			_textLimits.Set<ProcTP>(textCode,nameof(ProcTP.ProcCode));
			_textLimits.Set<ProcTP>(textDescript,nameof(ProcTP.Descript));
			_textLimits.Set<ProcTP>(textPrognosis,nameof(ProcTP.Prognosis));
			_textLimits.Set<ProcTP>(textDx,nameof(ProcTP.Dx));
			_textLimits.Set<ProcTP>(textProcAbbr,nameof(ProcTP.ProcAbbr));
		}

		private void FormProcTPEdit_Load(object sender, System.EventArgs e){
			//this window never comes up for new TP.  Always saved ahead of time.
			if(!Security.IsAuthorized(EnumPermType.TreatPlanEdit,_dateTP) || _isSigned) {
				if(_isSigned) {
					labelWarning.Visible=true;
				}
				butSave.Enabled=false;
				butDelete.Enabled=false;
			}
			comboPriority.Items.Add(Lan.g(this,"none"));
			comboPriority.SelectedIndex=0;
			_listDefsTxPriority=Defs.GetDefsForCategory(DefCat.TxPriorities,true);
			for(int i=0;i<_listDefsTxPriority.Count;i++){
				comboPriority.Items.Add(_listDefsTxPriority[i].ItemName);
				if(ProcTPCur.Priority==_listDefsTxPriority[i].DefNum){
					comboPriority.SelectedIndex=i+1;
				}
			}
			textToothNumTP.Text=ProcTPCur.ToothNumTP;
			textSurf.Text=ProcTPCur.Surf;//already converted to international format before saved to db.
			textCode.Text=ProcTPCur.ProcCode;
			textDescript.Text=ProcTPCur.Descript;
			textFeeAmt.Text=ProcTPCur.FeeAmt.ToStringNetFx("F");
			textPriInsAmt.Text=ProcTPCur.PriInsAmt.ToStringNetFx("F");
			textSecInsAmt.Text=ProcTPCur.SecInsAmt.ToStringNetFx("F");
			textDiscount.Text=ProcTPCur.Discount.ToStringNetFx("F");
			textPatAmt.Text=ProcTPCur.PatAmt.ToStringNetFx("F");
			textPrognosis.Text=ProcTPCur.Prognosis;
			textDx.Text=ProcTPCur.Dx;
			textProcAbbr.Text=ProcTPCur.ProcAbbr;
			if(ProcTPCur.FeeAllowed>-1) {
				textFeeAllowed.Text=ProcTPCur.FeeAllowed.ToStringNetFx("F");
			}
			else {
				textFeeAllowed.Text="";
			}
			//Treatment Planned Procedure Edit Fee (25.2). Saved treatment plan rows are snapshots, not procedures; covering them is our choice.
			_feeAmtOld=ProcTPCur.FeeAmt;
			if(!ProcTPFeeEdit.CanEditFee(ProcStat.TP,Security.IsAuthorized(EnumPermType.ProcTPEditFee,true))) {
				textFeeAmt.ReadOnly=true;
				_toolTipFee=new System.Windows.Forms.ToolTip();
				_toolTipFee.SetToolTip(textFeeAmt,ProcTPFeeEdit.GetNoPermissionTip());
			}
			if(!Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				return;	
			}
			labelToothNum.Visible=false;
			textToothNumTP.Visible=false;
			labelSurface.Visible=false;
			textSurf.Visible=false;
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(TreatPlanCalls.IsOn()) {//MA-ROUTE-TP: the API writes the log line
				bool isSent=false;
				if(!TreatPlansL.TrySave(this,() => isSent=TreatPlanSaves.DeleteRow(ProcTPCur))) {
					return;
				}
				if(!isSent) {//gone already: logged all the same, as below
					SecurityLogs.MakeLogEntry(EnumPermType.TreatPlanEdit,ProcTPCur.PatNum,"Delete tp proc: "+ProcTPCur.Descript);
				}
				ProcTPCur=null;
				DialogResult=DialogResult.OK;
				return;
			}
			ProcTPs.Delete(ProcTPCur);
			SecurityLogs.MakeLogEntry(EnumPermType.TreatPlanEdit,ProcTPCur.PatNum,"Delete tp proc: "+ProcTPCur.Descript);
			ProcTPCur=null;
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!textFeeAmt.IsValid()
				|| !textPriInsAmt.IsValid()
				|| !textSecInsAmt.IsValid()
				|| !textDiscount.IsValid()
				|| !textPatAmt.IsValid()
				|| !textFeeAllowed.IsValid()) 
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(comboPriority.SelectedIndex==0){
				ProcTPCur.Priority=0;
			}
			else{
				ProcTPCur.Priority=_listDefsTxPriority[comboPriority.SelectedIndex-1].DefNum;
			}
			ProcTPCur.ToothNumTP=textToothNumTP.Text;
			ProcTPCur.Surf=textSurf.Text;
			ProcTPCur.ProcCode=textCode.Text;
			ProcTPCur.Descript=textDescript.Text;
			ProcTPCur.FeeAmt=PIn.Double(textFeeAmt.Text);
			ProcTPCur.PriInsAmt=PIn.Double(textPriInsAmt.Text);
			ProcTPCur.SecInsAmt=PIn.Double(textSecInsAmt.Text);
			ProcTPCur.Discount=PIn.Double(textDiscount.Text);
			ProcTPCur.PatAmt=PIn.Double(textPatAmt.Text);
			ProcTPCur.Prognosis=textPrognosis.Text;
			ProcTPCur.Dx=textDx.Text;
			ProcTPCur.ProcAbbr=textProcAbbr.Text;
			if(String.IsNullOrWhiteSpace(textFeeAllowed.Text)) {
				ProcTPCur.FeeAllowed=-1;
			}
			else {
				ProcTPCur.FeeAllowed=PIn.Double(textFeeAllowed.Text);
			}
			if(TreatPlanCalls.IsOn()) {//MA-ROUTE-TP: the API writes the log lines
				bool isSent=false;
				if(!TreatPlansL.TrySave(this,() => isSent=TreatPlanSaves.SaveRow(ProcTPCur,_procTPOld))) {
					return;
				}
				if(!isSent) {//nothing changed: Save is logged all the same, as below
					SecurityLogs.MakeLogEntry(EnumPermType.TreatPlanEdit,ProcTPCur.PatNum,"Edit proc: "+ProcTPCur.Descript);
				}
				DialogResult=DialogResult.OK;
				return;
			}
			ProcTPs.InsertOrUpdate(ProcTPCur,false);//IsNew not applicable here
			SecurityLogs.MakeLogEntry(EnumPermType.TreatPlanEdit,ProcTPCur.PatNum,"Edit proc: "+ProcTPCur.Descript);
			if(ProcTPFeeEdit.ShouldLog(ProcStat.TP,_feeAmtOld,ProcTPCur.FeeAmt)) {
				SecurityLogs.MakeLogEntry(EnumPermType.ProcTPEditFee,ProcTPCur.PatNum,
					ProcTPFeeEdit.GetLogText(ProcTPCur.ProcCode,_feeAmtOld,ProcTPCur.FeeAmt)+" ("+Lan.g(this,"saved treatment plan")+")");
			}
			DialogResult=DialogResult.OK;
		}

	}
}