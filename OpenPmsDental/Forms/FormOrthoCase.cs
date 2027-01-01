using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDental.UI;
using System.Linq;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormOrthoCase:FormODBase {
		///<summary>True only when the form is opened by adding a new OrthoCase from the Account Module.</summary>
		private bool _isNew;
		///<summary>Flag for allowing or preventing the clearing of most text boxes.</summary>
		private bool _doClearAndDisableTextFields=true;
		///<summary>Currently selected patient.</summary>
		private Patient _patient;
		///<summary>Will be null if the Orthocase is a transfer or a banding proc has not been selected yet.</summary>
		private Procedure _procedureBanding;
		///<summary>Will be null if a debond procedure has not been completed yet.</summary>
		private Procedure _procedureDebond;
		///<summary>List of all Visit procedure links for completed visit procs.</summary>
		private List<OrthoProcLink> _listOrthoProcLinksVisit=new List<OrthoProcLink>();
		///<summary>List of all Visit procedure completed for the OrthoCase.</summary>
		private List<Procedure> _listProceduresVisit=new List<Procedure>();
		///<summary>Assigned a copy of _orthoCaseCur on load if _isNew is false.</summary>
		private OrthoCase _orthoCaseOld;
		///<summary>Null when OrthoCase is new.</summary>
		private OrthoCase _orthoCase;
		///<summary>Assigned a copy of _orthoScheduleCur on load if _isNew is false.</summary>
		private OrthoSchedule _orthoScheduleOld;
		///<summary>Null when OrthoCase is new.</summary>
		private OrthoSchedule _orthoSchedule;
		///<summary>Assigned a copy of _orthoPlanLinkScheduleCur on load if _isNew is false.</summary>
		private OrthoPlanLink _orthoPlanLinkScheduleOld;
		///<summary>Null when OrthoCase is new.</summary>
		private OrthoPlanLink _orthoPlanLinkSchedule;
		///<summary>Null when OrthoCase is new or is a transfer.</summary>
		private OrthoProcLink _orthoProcLinkBanding;
		///<summary>Null when banding procedure hasn't been completed yet.</summary>
		private OrthoProcLink _orthoProcLinkDebond;
		///<summary>list of proclinks that have been detached from the OrthoCase. Will be deleted if user clicks OK or Closes Case.</summary>
		private List<OrthoProcLink> _listOrthoProcLinksDetached=new List<OrthoProcLink>();
		///<summary>Used to return early from TextChanged events.</summary>
		private bool _doPreventTextChangedEvent=false;
		///<summary>Used to communicate if this case is showing secondary insurance fields</summary>
		private bool _isShowingSecondary;
		///<summary>Dynamic payment plan linked to the ortho case. Can be null.</summary>
		private PayPlan _payPlanPatient;
		///<summary>OrthoPlanLink between dynamic pay plan and ortho case. Can be null.</summary>
		private OrthoPlanLink _orthoPlanLinkPatPayPlan;

		///<summary>List of all completed procedures linked to ortho case. Includes banding, debond, and all visit procs. Nulls are removed.</summary>
		private List<Procedure> ListAllCompletedProcs() {
				List<Procedure> listProceduresLinked=new List<Procedure>(){_procedureBanding,_procedureDebond};
				listProceduresLinked.AddRange(_listProceduresVisit);
				listProceduresLinked.RemoveAll(x => x==null);
				//FUTURE TO DO: Need to change this when treatment planned procs can be added to dynamic pay plans as we will add TP'd banding procs as well.
				listProceduresLinked.RemoveAll(x => x.ProcStatus!=ProcStat.C);
				return listProceduresLinked;
		}

		///<summary>Used to determine what calculation we should make for a field linked field after a textChanged event.</summary>
		private enum FieldType {
			///<summary> 0 - Either the insurance portion or the patient portion</summary>
			Fee,
			///<summary> 1- A banding, debond, or all visit percent</summary>
			Percent,
			///<summary> 2- A banding, debond, or all visit amount</summary>
			Amount,
		}

		public FormOrthoCase(bool isNew,Patient patient,OrthoCase orthoCase=null) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_isNew=isNew;
			_patient=patient;
			_orthoCase=orthoCase;
		}

		private void FormOrthoCase_Load(object sender,EventArgs e) {
			#region This label and group of text fields will be used by a future job regarding payment plans.
			labelAR.Visible=false;
			textTotalAR.Visible=false;
			textPrimaryInsAR.Visible=false;
			textSecondaryInsAR.Visible=false;
			textPatAR.Visible=false;
			#endregion
			FillGridOrthoScheduleColumns();
			//Show secondary insurance fee fields if patient has more than one insurance plan.
			bool hasSecondaryInsurance;
			if(!IsReadThroughApi) {
				hasSecondaryInsurance=PatPlans.GetPatPlansForPat(_patient.PatNum).Count>1;
			}
			else if(_isNew) {
				hasSecondaryInsurance=HasSecondaryInsuranceNew;
			}
			else if(!Reads_TryFill(out hasSecondaryInsurance)) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			DoShowSecondaryIns(hasSecondaryInsurance);
			if(_isNew) {
				_doPreventTextChangedEvent=true;
				if(!_isShowingSecondary) {
					textSecondaryInsuranceFee.Text="0.00";//Need this to be 0.00 for later calculations when not showing secondary insurance.
				}
				_doPreventTextChangedEvent=false;
				butDeleteOrthoCase.Visible=false;
				butCloseOrthoCase.Visible=false;
				butDetachProcs.Visible=false;
				return;	
			}
			//Else, existing ortho case, get data
			_orthoCaseOld=_orthoCase.Copy();
			if(!IsReadThroughApi) {
				FillFromDatabase();
			}
			//In the order of the days: the database gives them in none (docs/port-notes/READS-ORTHO.md, OB3).
			_listProceduresVisit=_listProceduresVisit.OrderBy(x => x.ProcDate).ThenBy(x => x.ProcNum).ToList();
			//Set Fields, buttons, and Grid
			checkIsTransfer.Checked=_orthoCase.IsTransfer;//Have to set this control here so that SetExistingOrthoCaseControls() can use checked state.
			SetExistingOrthoCaseControls();
			RefreshGridOrthoScheduleRows();
			if(_orthoCaseEditData!=null) {
				OrthoCaseSave orthoCaseSave=MakeSave(isClosing:false,out OrthoCase orthoCase);
				_orthoCaseSaver=new OrthoCaseSaver(_orthoCaseEditData,OrthoCaseTerms.Of(orthoCase,orthoCaseSave));
			}
		}

		///<summary>What a stored case has beside its own row.</summary>
		private void FillFromDatabase() {
			_orthoPlanLinkSchedule=OrthoPlanLinks.GetOneForOrthoCaseByType(_orthoCase.OrthoCaseNum,OrthoPlanLinkType.OrthoSchedule);
			_orthoPlanLinkScheduleOld=_orthoPlanLinkSchedule.Copy();
			_orthoSchedule=OrthoSchedules.GetOne(_orthoPlanLinkSchedule.FKey);
			_orthoScheduleOld=_orthoSchedule.Copy();
			if(!_orthoCase.IsTransfer) {
				_orthoProcLinkBanding=OrthoProcLinks.GetByType(_orthoCase.OrthoCaseNum,OrthoProcType.Banding);
				//Existing Orthocases that aren't transfers should always have _bandingProcLink, so no need for _bandingProcLink null check.
				_procedureBanding=Procedures.GetOneProc(_orthoProcLinkBanding.ProcNum,false);
				if(_procedureBanding.ProcNum==0) {//Set to null if GetOneProc returned a blank proc.
					_procedureBanding=null;
				}
			}
			_orthoProcLinkDebond=OrthoProcLinks.GetByType(_orthoCase.OrthoCaseNum,OrthoProcType.Debond);
			if(_orthoProcLinkDebond!=null) {
				_procedureDebond=Procedures.GetOneProc(_orthoProcLinkDebond.ProcNum,false);
				if(_procedureDebond.ProcNum==0) {//Set to null if GetOneProc returned a blank proc.
					_procedureDebond=null;
				}
			}
			_listOrthoProcLinksVisit=OrthoProcLinks.GetVisitLinksForOrthoCase(_orthoCase.OrthoCaseNum);
			_listProceduresVisit=Procedures.GetManyProc(_listOrthoProcLinksVisit.Select(x => x.ProcNum).ToList(),false);
			_listProceduresVisit.RemoveAll(x => x.ProcNum==0);//Remove any blank procs that were added to list by GetManyProc(), mostly precautionary
			//Should only be one patient pay plan linked per ortho case.
			_orthoPlanLinkPatPayPlan=OrthoPlanLinks.GetOneForOrthoCaseByType(_orthoCase.OrthoCaseNum,OrthoPlanLinkType.PatPayPlan);
		}

		private void FillGridOrthoScheduleColumns() {
			gridOrthoSchedule.BeginUpdate();
			gridOrthoSchedule.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g("TableOrthoSchedule","Procedure"),80);
			gridOrthoSchedule.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoSchedule","Percent"),60,HorizontalAlignment.Right);
			gridOrthoSchedule.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoSchedule","Amount"),80,HorizontalAlignment.Right);
			gridOrthoSchedule.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoSchedule","Date Completed"),90,HorizontalAlignment.Right){ IsWidthDynamic=true };
			gridOrthoSchedule.Columns.Add(col);
			gridOrthoSchedule.EndUpdate();
		}

		private void SetExistingOrthoCaseControls() {
			_doPreventTextChangedEvent=true;
			//Is Transfer
			if(checkIsTransfer.Checked) {
				labelBandingDate.Text=Lans.g(this,"Transfer Date");
			}
			else {
				labelBandingDate.Text=Lans.g(this,"Banding Date");
				FillTextBandingProc();
				textBandingAmount.Text=_orthoSchedule.BandingAmount.ToStringNetFx("f");
				textBandingPercent.Text=(_orthoSchedule.BandingAmount/_orthoCase.Fee*100).ToStringNetFx("f");
			}
			//Fee Details
			//Pat may not have secondary insurance, but we want to show secondary ins fee if it was entered previously when they did have secondary ins.
			if(CompareDecimal.IsGreaterThanZero(_orthoCase.FeeInsSecondary)) {
				DoShowSecondaryIns(true);
			}
			textTotalFee.Text=_orthoCase.Fee.ToStringNetFx("f");
			textPrimaryInsuranceFee.Text=_orthoCase.FeeInsPrimary.ToStringNetFx("f");
			textSecondaryInsuranceFee.Text=_orthoCase.FeeInsSecondary.ToStringNetFx("f");
			textPatientFee.Text=_orthoCase.FeePat.ToStringNetFx("f");
			double totalCompleted=_listProceduresVisit.Sum(x => x.ProcFeeTotal);
			if(_procedureBanding!=null && _procedureBanding.ProcStatus==ProcStat.C) {
				totalCompleted+=_procedureBanding.ProcFeeTotal;
			}
			if(_procedureDebond!=null && _procedureDebond.ProcStatus==ProcStat.C) {
				totalCompleted+=_procedureDebond.ProcFeeTotal;
			}
			textTotalCompleted.Text=totalCompleted.ToStringNetFx("f");
			textTotalRemaining.Text=(_orthoCase.Fee-PIn.Double(textTotalCompleted.Text)).ToStringNetFx("f");
			textPrimaryInsCompleted.Text=(totalCompleted*_orthoCase.FeeInsPrimary/_orthoCase.Fee).ToStringNetFx("f");
			textPrimaryInsRemaining.Text=(_orthoCase.FeeInsPrimary-PIn.Double(textPrimaryInsCompleted.Text)).ToStringNetFx("f");
			textSecondaryInsCompleted.Text=(totalCompleted*_orthoCase.FeeInsSecondary/_orthoCase.Fee).ToStringNetFx("f");
			textSecondaryInsRemaining.Text=(_orthoCase.FeeInsSecondary-PIn.Double(textSecondaryInsCompleted.Text)).ToStringNetFx("f");
			double insTotalCompleted=PIn.Double(textPrimaryInsCompleted.Text)+PIn.Double(textSecondaryInsCompleted.Text);
			textPatCompleted.Text=(totalCompleted-insTotalCompleted).ToStringNetFx("f");
			textPatRemaining.Text=(_orthoCase.FeePat-PIn.Double(textPatCompleted.Text)).ToStringNetFx("f");
			//Procedure Breakdown
			textDebondAmount.Text=_orthoSchedule.DebondAmount.ToStringNetFx("f");
			textAllVisitsAmount.Text=(_orthoCase.Fee-_orthoSchedule.BandingAmount-_orthoSchedule.DebondAmount).ToStringNetFx("f");
			textDebondPercent.Text=(_orthoSchedule.DebondAmount/_orthoCase.Fee*100).ToStringNetFx("f");
			textAllVisitsPercent.Text=(PIn.Double(textAllVisitsAmount.Text)/_orthoCase.Fee*100).ToStringNetFx("f");
			//Visit Details
			textVisitAmount.Text=_orthoSchedule.VisitAmount.ToStringNetFx("f");
			textVisitPercent.Text=(_orthoSchedule.VisitAmount/_orthoCase.Fee*100).ToStringNetFx("f");
			textVisitCountPlanned.Text=OrthoSchedules.CalculatePlannedVisitsCount(_orthoSchedule.BandingAmount,_orthoSchedule.DebondAmount
				,_orthoSchedule.VisitAmount,_orthoCase.Fee).ToString();
			TextVisitCountComplete.Text=_listProceduresVisit.Count.ToString();
			if(_orthoSchedule.VisitAmount==0) {//Set visits planned to zero if we divided by 0 above.
				textVisitCountPlanned.Text="0";
			}
			//Dates
			textBandingDate.Text=_orthoCase.BandingDate.ToShortDateString();
			textExpectedDebondDate.Text=_orthoCase.DebondDateExpected.ToShortDateString();
			labelExpectedDebondDate.Text=Lans.g(this,"Expected Debond Date");
			labelTreatmentLength.Text=Lans.g(this,"Expected days of treatment");
			if(_procedureDebond!=null && _procedureDebond.ProcStatus==ProcStat.C) {
				textExpectedDebondDate.Text=_orthoCase.DebondDate.ToShortDateString();
				labelExpectedDebondDate.Text=Lans.g(this,"Debond Date");
				labelTreatmentLength.Text=Lans.g(this,"Days of treatment");
			}
			textTreatmentLength.Text=(PIn.Date(textExpectedDebondDate.Text)-PIn.Date(textBandingDate.Text)).Days.ToString();
			EnableControls();
			_doPreventTextChangedEvent=false;
		}

		private void EnableControls() {
			checkIsTransfer.Enabled=true;
			butAddBandingProcedure.Enabled=true;
			EnableTextFields();
			textBandingDate.Enabled=true;
			textExpectedDebondDate.Enabled=true;
			butDeleteOrthoCase.Visible=true;
			butDetachProcs.Visible=true;
			butCloseOrthoCase.Visible=true;
			if(!_orthoCase.IsActive) {
				checkIsTransfer.Enabled=false;
				butAddBandingProcedure.Enabled=false;
				DisableTextFields();
				textBandingDate.Enabled=false;
				textExpectedDebondDate.Enabled=false;
				butDeleteOrthoCase.Visible=false;
				butDetachProcs.Visible=false;
				butCloseOrthoCase.Visible=false;
				return;
			}
			if(_listProceduresVisit.Count>0 || (_procedureDebond!=null && _procedureDebond.ProcStatus==ProcStat.C) 
					|| (_procedureBanding!=null && _procedureBanding.ProcStatus==ProcStat.C)) 
			{
				checkIsTransfer.Enabled=false;
				butAddBandingProcedure.Enabled=false;
				DisableTextFields();
				textBandingDate.Enabled=false;
				if(_procedureDebond!=null && _procedureDebond.ProcStatus==ProcStat.C) {
					textExpectedDebondDate.Enabled=false;
				}
			}
			else {
				butCloseOrthoCase.Visible=false;
			}
		}

		private void RefreshGridOrthoScheduleRows() {
			gridOrthoSchedule.BeginUpdate();
			gridOrthoSchedule.ListGridRows.Clear();
			if((textBandingAmount.Enabled && textBandingAmount.Text=="") || (textBandingPercent.Enabled && textBandingPercent.Text=="")
				|| textTotalFee.Text=="" || textAllVisitsAmount.Text=="" || textDebondAmount.Text=="" || textAllVisitsPercent.Text==""
				|| textDebondPercent.Text=="" || textVisitPercent.Text=="" || textVisitAmount.Text=="" || textVisitCountPlanned.Text=="") {
				gridOrthoSchedule.EndUpdate();
				return;
			}
			//Add Banding
			GridRow row;
			string notCompleteText=Lans.g("TableOrthoSchedule","Not Complete");
			string dateCompleted=notCompleteText;
			if(!checkIsTransfer.Checked) {
				row=new GridRow();
				row.Cells.Add(Lans.g("TableOrthoSchedule","Banding"));
				row.Cells.Add(textBandingPercent.Text);
				row.Cells.Add(textBandingAmount.Text);
				if(_procedureBanding!=null && _procedureBanding.ProcStatus==ProcStat.C) {
					dateCompleted=_procedureBanding.ProcDate.ToShortDateString();
					row.ColorText=Color.Green;
					row.Tag=_procedureBanding;
				}
				row.Cells.Add(dateCompleted);
				gridOrthoSchedule.ListGridRows.Add(row);
			}
			//Add Visits
			int visitRowCount=Math.Max(PIn.Int(textVisitCountPlanned.Text,false),_listProceduresVisit.Count);
			for(int i=0;i<visitRowCount;i++) {
				row=new GridRow();
				row.Cells.Add(Lans.g("TableOrthoSchedule","Visit"));
				if(i+1<PIn.Int(textVisitCountPlanned.Text,false)) {
					row.Cells.Add(PIn.Double(textVisitPercent.Text).ToStringNetFx("f"));
					row.Cells.Add(PIn.Double(textVisitAmount.Text).ToStringNetFx("f"));
				}
				else if(i+1==PIn.Int(textVisitCountPlanned.Text,false)) {
					double lastVisitAmount=PIn.Double(textAllVisitsAmount.Text)-i*PIn.Double(textVisitAmount.Text);
					double lastVisitPercent=lastVisitAmount/PIn.Double(textTotalFee.Text)*100;
					row.Cells.Add(lastVisitPercent.ToStringNetFx("f"));
					row.Cells.Add(lastVisitAmount.ToStringNetFx("f"));
				}
				else {
					row.Cells.Add(0.ToString());
					row.Cells.Add(0.ToString("f"));
				}
				dateCompleted=notCompleteText;
				if(i<_listProceduresVisit.Count) {
					dateCompleted=_listProceduresVisit[i].ProcDate.ToShortDateString();
					row.ColorText=Color.Green;
					row.Tag=_listProceduresVisit[i];
				}
				row.Cells.Add(dateCompleted);
				gridOrthoSchedule.ListGridRows.Add(row);
			}
			//Add Debond
			row=new GridRow();
			row.Cells.Add(Lans.g("TableOrthoSchedule","Debond"));
			row.Cells.Add(textDebondPercent.Text);
			row.Cells.Add(textDebondAmount.Text);
			dateCompleted=notCompleteText;
			if(_procedureDebond!=null && _procedureDebond.ProcStatus==ProcStat.C) {
				dateCompleted=_procedureDebond.ProcDate.ToShortDateString();
				row.ColorText=Color.Green;
				row.Tag=_procedureDebond;
			}
			row.Cells.Add(dateCompleted);
			gridOrthoSchedule.ListGridRows.Add(row);
			gridOrthoSchedule.EndUpdate();
		}

		private void ButAddBandingProcedure_Click(object sender,EventArgs e) {
			using FormProcBandingSelect formProcBandingSelect=new FormProcBandingSelect(_patient.PatNum);
			if(formProcBandingSelect.ShowDialog()!=DialogResult.OK) {
				return;
			}
			_procedureBanding=formProcBandingSelect.ProcedureSelected;
			FillTextBandingProc();
			_doClearAndDisableTextFields=false;//Prevent text fields from being cleared if checkIsTransfer switches from checked to unchecked.
			checkIsTransfer.Checked=false;//Uncheck IsTransfer box as we cannot have a banding proc attached to a transfer.
			_doClearAndDisableTextFields=true;
			EnableTextFields();
		}

		private void FillTextBandingProc() {
			if(_procedureBanding==null) {
				return;
			}
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(_procedureBanding.CodeNum);
			textBandingProc.Text=procedureCode.ProcCode+" - "+procedureCode.AbbrDesc;
		}

		private void CheckIsTransfer_CheckedChanged(object sender,EventArgs e) {
			_doPreventTextChangedEvent=true;
			if(checkIsTransfer.Checked) {
				_procedureBanding=null;
				textBandingProc.Text="";
				textBandingAmount.Text="";
				textBandingPercent.Text="";
				EnableTextFields();
				textBandingAmount.Enabled=false;
				textBandingPercent.Enabled=false;
				labelBandingDate.Text=Lans.g(this,"Transfer Date");
			}
			else {
				labelBandingDate.Text=Lans.g(this,"Banding Date");
				if(_doClearAndDisableTextFields) {//Only want to clear text fields and disable them if we have unchecked this without adding a banding proc.
					ClearTextFields();
					DisableTextFields();
				}
			}
			RefreshGridOrthoScheduleRows();
			SetAmountAndFeeFieldColors();
			_doPreventTextChangedEvent=false;
		}

		///<summary>Whether something is in the box that is no number, and would count as 0. An empty one is no mistake here.</summary>
		private static bool IsNoNumber(System.Windows.Forms.TextBox textBox) {
			return textBox.Text.Trim()!="" && !(textBox is ValidNum ? int.TryParse(textBox.Text,out int _) : double.TryParse(textBox.Text,out double _));
		}

		///<summary>Whether something is in the box that it cannot take: no number, or too much. The boxes that are worked out from it are empty then.</summary>
		private bool IsRefused(System.Windows.Forms.TextBox textBox) {
			if(textBox.Text.Trim()=="") {
				return false;
			}
			if(textBox is ValidNum validNum) {
				return !validNum.IsValid();
			}
			ValidDouble validDouble=(ValidDouble)textBox;
			double limit=validDouble==textVisitAmount ? PIn.Double(textAllVisitsAmount.Text) : validDouble==textVisitPercent ? PIn.Double(textAllVisitsPercent.Text)
				: validDouble.MaxVal<=100 ? validDouble.MaxVal : PIn.Double(textTotalFee.Text);//the percents, and the parts of the fee
			return !validDouble.IsValid() || CompareDouble.IsGreaterThan(PIn.Double(validDouble.Text),limit);
		}

		///<summary>Whether the box that is left is empty because one that it is worked out from is refused. It stays empty then: with 0 in it, the other one would be worked out anew, and what was typed there would be gone.</summary>
		private bool IsLeftEmpty(System.Windows.Forms.TextBox textBox,params System.Windows.Forms.TextBox[] arrayLinked) {
			return textBox.Text.Trim()=="" && arrayLinked.Any(IsRefused);
		}

		///<summary>What is no number stays as it was typed, for the box to say so: it became 0.00.</summary>
		private void FormatAmount(ValidDouble validDouble,params System.Windows.Forms.TextBox[] arrayLinked) {
			if(!IsNoNumber(validDouble) && !IsLeftEmpty(validDouble,arrayLinked)) {
				validDouble.Text=PIn.Double(validDouble.Text).ToStringNetFx("f");
			}
		}

		#region Leave Methods
		private void TextTotalFee_Leave(object sender,EventArgs e) {
			FormatAmount(textTotalFee);
		}

		private void TextPrimaryInsuranceFee_Leave(object sender,EventArgs e) {
			FormatAmount(textPrimaryInsuranceFee,textPatientFee);
		}

		private void TextSecondaryInsuranceFee_Leave(object sender,EventArgs e) {
			FormatAmount(textSecondaryInsuranceFee);
		}

		private void TextPatientFee_Leave(object sender,EventArgs e) {
			FormatAmount(textPatientFee,textPrimaryInsuranceFee);
		}

		private void TextBandingAmount_Leave(object sender,EventArgs e) {
			FormatAmount(textBandingAmount,textBandingPercent);
		}

		private void TextDebondAmount_Leave(object sender,EventArgs e) {
			FormatAmount(textDebondAmount,textDebondPercent);
		}

		private void TextAllVisitsAmount_Leave(object sender,EventArgs e) {
			FormatAmount(textAllVisitsAmount,textAllVisitsPercent);
		}

		private void TextBandingPercent_Leave(object sender,EventArgs e) {
			FormatAmount(textBandingPercent,textBandingAmount);
		}

		private void TextDebondPercent_Leave(object sender,EventArgs e) {
			FormatAmount(textDebondPercent,textDebondAmount);
		}

		private void TextAllVisitsPercent_Leave(object sender,EventArgs e) {
			FormatAmount(textAllVisitsPercent,textAllVisitsAmount);
		}

		private void TextVisitCountPlanned_Leave(object sender,EventArgs e) {
			if(!IsNoNumber(textVisitCountPlanned) && !IsLeftEmpty(textVisitCountPlanned,textVisitPercent,textVisitAmount)) {
				textVisitCountPlanned.Text=PIn.Int(textVisitCountPlanned.Text,false).ToString();
			}
		}

		private void TextVisitPercent_Leave(object sender,EventArgs e) {
			FormatAmount(textVisitPercent,textVisitAmount,textVisitCountPlanned);
		}

		private void TextVisitAmount_Leave(object sender,EventArgs e) {
			FormatAmount(textVisitAmount,textVisitPercent,textVisitCountPlanned);
		}
		#endregion Leave Methods

		#region TextChanged Methods
		private void TextTotalFee_TextChanged(object sender,EventArgs e) {
			if(_doPreventTextChangedEvent) {
				return;
			}
			_doPreventTextChangedEvent=true;
			ClearSubordinateFields(textTotalFee);
			_doPreventTextChangedEvent=false;
		}

		private void TextPrimaryInsuranceFee_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textPrimaryInsuranceFee,PIn.Double(textTotalFee.Text),textPatientFee,FieldType.Fee,textSecondaryInsuranceFee);
		}

		private void TextSecondaryInsuranceFee_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textSecondaryInsuranceFee,PIn.Double(textTotalFee.Text),textPatientFee,FieldType.Fee,textPrimaryInsuranceFee);
		}

		private void TextPatientFee_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textPatientFee,PIn.Double(textTotalFee.Text),textPrimaryInsuranceFee,FieldType.Fee,textSecondaryInsuranceFee);
		}

		private void TextBandingPercent_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textBandingPercent,100,textBandingAmount,FieldType.Amount);
		}

		private void TextDebondPercent_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textDebondPercent,100,textDebondAmount,FieldType.Amount);
		}

		private void TextAllVisitsPercent_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textAllVisitsPercent,100,textAllVisitsAmount,FieldType.Amount);
		}

		private void TextBandingAmount_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textBandingAmount,PIn.Double(textTotalFee.Text),textBandingPercent,FieldType.Percent);
		}

		private void TextDebondAmount_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textDebondAmount,PIn.Double(textTotalFee.Text),textDebondPercent,FieldType.Percent);
		}

		private void TextAllVisitsAmount_TextChanged(object sender,EventArgs e) {
			TextFieldChangedHelper(textAllVisitsAmount,PIn.Double(textTotalFee.Text),textAllVisitsPercent,FieldType.Percent);
		}

		private void TextVisitCountPlanned_TextChanged(object sender,EventArgs e) {
			if(_doPreventTextChangedEvent) {
				return;
			}
			_doPreventTextChangedEvent=true;
			int visitCount=PIn.Int(textVisitCountPlanned.Text,false);
			if(visitCount<0 || IsNoNumber(textVisitCountPlanned)) {
				textVisitPercent.Text="";
				textVisitAmount.Text="";
				textVisitCountPlanned.ForeColor=Color.Red;
			}
			else if(visitCount==0) {
				textVisitPercent.Text=0.ToString();
				textVisitAmount.Text=0.ToString("f");
				SetVisitFieldColors(Color.Black);
				if(PIn.Double(textAllVisitsAmount.Text)!=0) {
					textVisitCountPlanned.ForeColor=Color.Red;
				}
			}
			else {
				double allVisitsAmount=PIn.Double(textAllVisitsAmount.Text);
				textVisitAmount.Text=(allVisitsAmount/visitCount).ToStringNetFx("f");
				textVisitPercent.Text=(PIn.Double(textVisitAmount.Text)/PIn.Double(textTotalFee.Text)*100).ToStringNetFx("f");
				SetVisitFieldColors(Color.Black);
				if(CompareDouble.IsZero(PIn.Double(textVisitAmount.Text))) {
					textVisitPercent.Text="";
					textVisitAmount.Text="";
					textVisitCountPlanned.ForeColor=Color.Red;
				}
			}
			RefreshGridOrthoScheduleRows();
			_doPreventTextChangedEvent=false;
		}

		private void TextVisitPercent_TextChanged(object sender,EventArgs e) {
			if(_doPreventTextChangedEvent) {
				return;
			}
			_doPreventTextChangedEvent=true;
			double visitPercent=PIn.Double(textVisitPercent.Text);
			double allVisitsPercent=PIn.Double(textAllVisitsPercent.Text);
			if(CompareDouble.IsLessThan(visitPercent,0) || CompareDouble.IsGreaterThan(visitPercent,allVisitsPercent) || IsNoNumber(textVisitPercent)) {
				textVisitCountPlanned.Text="";
				textVisitAmount.Text="";
				textVisitPercent.ForeColor=Color.Red;
			}
			else if(visitPercent==0) {
				textVisitCountPlanned.Text="0";
				textVisitAmount.Text=0.ToString("f");
				SetVisitFieldColors(Color.Black);
				if(PIn.Double(textAllVisitsAmount.Text)!=0) {
					textVisitPercent.ForeColor=Color.Red;
				}
			}
			else {
				double totalFee=PIn.Double(textTotalFee.Text);
				textVisitAmount.Text=(totalFee*visitPercent/100).ToStringNetFx("f");
				textVisitCountPlanned.Text=OrthoSchedules.CalculatePlannedVisitsCount(PIn.Double(textBandingAmount.Text),PIn.Double(textDebondAmount.Text)
					,PIn.Double(textVisitAmount.Text),PIn.Double(textTotalFee.Text)).ToString();
				SetVisitFieldColors(Color.Black);
			}
			RefreshGridOrthoScheduleRows();
			_doPreventTextChangedEvent=false;
		}

		private void TextVisitAmount_TextChanged(object sender,EventArgs e) {
			if(_doPreventTextChangedEvent) {
				return;
			}
			_doPreventTextChangedEvent=true;
			double visitAmount=PIn.Double(textVisitAmount.Text);
			double allVisitsAmount=PIn.Double(textAllVisitsAmount.Text);
			if(CompareDouble.IsLessThan(visitAmount,0) || CompareDouble.IsGreaterThan(visitAmount,allVisitsAmount) || IsNoNumber(textVisitAmount)) {
				textVisitCountPlanned.Text="";
				textVisitPercent.Text="";
				textVisitAmount.ForeColor=Color.Red;
			}
			else if(visitAmount==0) {
				textVisitCountPlanned.Text="0";
				textVisitPercent.Text=0.ToString();
				SetVisitFieldColors(Color.Black);
				if(PIn.Double(textAllVisitsAmount.Text)!=0) {
					textVisitAmount.ForeColor=Color.Red;
				}
			}
			else {
				double totalFee=PIn.Double(textTotalFee.Text);
				textVisitPercent.Text=(visitAmount/totalFee*100).ToStringNetFx("f");
				textVisitCountPlanned.Text=OrthoSchedules.CalculatePlannedVisitsCount(PIn.Double(textBandingAmount.Text),PIn.Double(textDebondAmount.Text)
					,PIn.Double(textVisitAmount.Text),PIn.Double(textTotalFee.Text)).ToString();
				SetVisitFieldColors(Color.Black);
			}
			RefreshGridOrthoScheduleRows();
			_doPreventTextChangedEvent=false;
		}

		private void TextBandingDate_TextChanged(object sender,EventArgs e) {
			SetDateFieldColors();
		}

		private void TextExpectedDebondDate_TextChanged(object sender,EventArgs e) {
			SetDateFieldColors();
		}
		#endregion TextChanged Methods

		///<summary>Updates the field linked to the changed field. Sets field color red where there are errors. Clears subordinate fields.  validDoubleSecondLinkedField is specifically for fields of the Fee Details group box. Behavior changes when secondary ins is visible.</summary>
		private void TextFieldChangedHelper(ValidDouble validDoubleChangedField,double changedFieldLimit,ValidDouble validDoubleLinkedField,FieldType fieldTypeLinked
			,ValidDouble validDoubleSecondLinkedField=null)
		{
			if(_doPreventTextChangedEvent) {
				return;
			}
			_doPreventTextChangedEvent=true;
			double totalFee=PIn.Double(textTotalFee.Text);
			double changedFieldNumber=PIn.Double(validDoubleChangedField.Text);
			if(CompareDecimal.IsGreaterThanOrEqualToZero(changedFieldNumber) && changedFieldNumber<=changedFieldLimit && !IsNoNumber(validDoubleChangedField)) {
				switch(fieldTypeLinked){
					case FieldType.Fee:
						if(!_isShowingSecondary) {//Can only auto-calculate a linked Fee field when we are working with one insurance plan.
							validDoubleLinkedField.Text=(totalFee-changedFieldNumber).ToStringNetFx("f");
						}
						break;
					case FieldType.Percent:
						validDoubleLinkedField.Text=(changedFieldNumber/totalFee*100).ToStringNetFx("f");
						break;
					case FieldType.Amount:
						validDoubleLinkedField.Text=(totalFee*changedFieldNumber/100).ToStringNetFx("f");
						break;
				}
			}
			else {
				validDoubleLinkedField.Text="";
				//We should only clear both linked fields if we are working with both primary and secondary insurance.
				if(_isShowingSecondary && validDoubleSecondLinkedField!=null) {
					validDoubleSecondLinkedField.Text="";
				}
			}
			ClearSubordinateFields(validDoubleChangedField);
			SetAmountAndFeeFieldColors();
			_doPreventTextChangedEvent=false;
		}

		private void EnableTextFields() {
			textTotalFee.Enabled=true;
			textPrimaryInsuranceFee.Enabled=true;
			textSecondaryInsuranceFee.Enabled=true;
			textPatientFee.Enabled=true;
			if(!checkIsTransfer.Checked) {//If this isn't a transfer, enable banding fields.
				textBandingPercent.Enabled=true;
				textBandingAmount.Enabled=true;
			}
			textDebondPercent.Enabled=true;
			textDebondAmount.Enabled=true;
			textAllVisitsPercent.Enabled=true;
			textAllVisitsAmount.Enabled=true;
			textVisitCountPlanned.Enabled=true;
			textVisitPercent.Enabled=true;
			textVisitAmount.Enabled=true;
		}

		private void DisableTextFields() {
			textTotalFee.Enabled=false;
			textPrimaryInsuranceFee.Enabled=false;
			textSecondaryInsuranceFee.Enabled=false;
			textPatientFee.Enabled=false;
			textBandingPercent.Enabled=false;
			textBandingAmount.Enabled=false;
			textDebondPercent.Enabled=false;
			textDebondAmount.Enabled=false;
			textAllVisitsPercent.Enabled=false;
			textAllVisitsAmount.Enabled=false;
			textVisitCountPlanned.Enabled=false;
			textVisitPercent.Enabled=false;
			textVisitAmount.Enabled=false;
		}

		private void ClearTextFields() {
			textTotalFee.Text="";
			textPrimaryInsuranceFee.Text="";
			if(_isShowingSecondary) {
				textSecondaryInsuranceFee.Text="";//Keep the 0.00 for future calculations
			}
			textPatientFee.Text="";
			textBandingPercent.Text="";
			textBandingAmount.Text="";
			textDebondPercent.Text="";
			textDebondAmount.Text="";
			textAllVisitsPercent.Text="";
			textAllVisitsAmount.Text="";
			textVisitCountPlanned.Text="";
			textVisitPercent.Text="";
			textVisitAmount.Text="";
		}

		private void DoShowSecondaryIns(bool doShowSecondaryIns) {
			labelSecondaryInsuranceFee.Visible=doShowSecondaryIns;
			textSecondaryInsuranceFee.Visible=doShowSecondaryIns;
			textSecondaryInsCompleted.Visible=doShowSecondaryIns;
			textSecondaryInsRemaining.Visible=doShowSecondaryIns;
			//textSecondaryInsAR.Visible=doShowSecondaryIns; uncomment when doing job to integrate payment plans.
			_isShowingSecondary=doShowSecondaryIns;
		}

		///<summary>This form is intended to be filled from top to bottom. To encourage this and to prevent some amounts from being invalid,
		///we clear certain fields when a field they depend on has changed.</summary>
		private void ClearSubordinateFields(object sender) {
			if(sender==textTotalFee || sender==textBandingAmount || sender==textBandingPercent || sender==textDebondAmount || sender==textDebondPercent
				|| sender==textAllVisitsAmount || sender==textAllVisitsPercent) 
			{
				textVisitCountPlanned.Text="";
				textVisitPercent.Text="";
				textVisitAmount.Text="";
			}
			if(sender==textTotalFee) {
				textPrimaryInsuranceFee.Text="";
				if(_isShowingSecondary) {//Keep the 0.00 for future calculations
					textSecondaryInsuranceFee.Text="";
				}
				textPatientFee.Text="";
				textBandingPercent.Text="";
				textBandingAmount.Text="";
				textDebondPercent.Text="";
				textDebondAmount.Text="";
				textAllVisitsPercent.Text="";
				textAllVisitsAmount.Text="";
			}
			gridOrthoSchedule.BeginUpdate();
			gridOrthoSchedule.ListGridRows.Clear();
			gridOrthoSchedule.EndUpdate();
		}

		private void SetDateFieldColors() {
			if(PIn.Date(textBandingDate.Text)>PIn.Date(textExpectedDebondDate.Text)) {
				textBandingDate.ForeColor=Color.Red;
				textExpectedDebondDate.ForeColor=Color.Red;
				return;
			}
			textBandingDate.ForeColor=Color.Black;
			textExpectedDebondDate.ForeColor=Color.Black;
			textTreatmentLength.Text=(PIn.Date(textExpectedDebondDate.Text)-PIn.Date(textBandingDate.Text)).Days.ToString();
		}

		private void SetAmountAndFeeFieldColors() {
			double sumAmountFields=PIn.Double(textBandingAmount.Text)+PIn.Double(textDebondAmount.Text)+PIn.Double(textAllVisitsAmount.Text);
			if(CompareDouble.IsEqual(sumAmountFields,PIn.Double(textTotalFee.Text))) {
				textBandingAmount.ForeColor=Color.Black;
				textDebondAmount.ForeColor=Color.Black;
				textAllVisitsAmount.ForeColor=Color.Black;
			}
			else {
				textBandingAmount.ForeColor=Color.Red;
				textDebondAmount.ForeColor=Color.Red;
				textAllVisitsAmount.ForeColor=Color.Red;
			}
			double sumFeeFields=PIn.Double(textPrimaryInsuranceFee.Text)+PIn.Double(textSecondaryInsuranceFee.Text)+PIn.Double(textPatientFee.Text);
			if(CompareDouble.IsEqual(sumFeeFields,PIn.Double(textTotalFee.Text))) {
				textPrimaryInsuranceFee.ForeColor=Color.Black;
				textSecondaryInsuranceFee.ForeColor=Color.Black;
				textPatientFee.ForeColor=Color.Black;
			}
			else {
				textPrimaryInsuranceFee.ForeColor=Color.Red;
				textSecondaryInsuranceFee.ForeColor=Color.Red;
				textPatientFee.ForeColor=Color.Red;
			}
		}

		private void SetVisitFieldColors(Color color) {
			textVisitCountPlanned.ForeColor=color;
			textVisitPercent.ForeColor=color;
			textVisitAmount.ForeColor=color;
		}

		///<summary>Selects all rows at and below the selected row.</summary>
		private void GridOrthoSchedule_CellClick(object sender,ODGridClickEventArgs e) {
			SelectOrthoGridRowsHelper();
		}

		private void gridOrthoSchedule_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			SelectOrthoGridRowsHelper();
		}

		///<summary>Ortho grid rows should never have only 1 grid row selected. This is because when detaching procedures, all procedures
		///under the one selected need to be removed as well.</summary>
		private void SelectOrthoGridRowsHelper() {
			if(gridOrthoSchedule.SelectedGridRows.Count<=0) {
				return;
			}
			int indexSelectedRow=gridOrthoSchedule.ListGridRows.IndexOf(gridOrthoSchedule.SelectedGridRows[0]);
			gridOrthoSchedule.SelectionMode=GridSelectionMode.MultiExtended;
			for(int i = indexSelectedRow+1;i<gridOrthoSchedule.ListGridRows.Count;i++) {
				gridOrthoSchedule.SelectedGridRows.Add(gridOrthoSchedule.ListGridRows[i]);
				gridOrthoSchedule.SetSelected(i,true);
			}
			gridOrthoSchedule.SelectionMode=GridSelectionMode.OneRow;
		}

		private void ButDetachProc_Click(object sender,EventArgs e) {
			if(gridOrthoSchedule.SelectedGridRows.Where(x => x.Tag!=null).ToList().Count<=0) {//Return if no selected rows have an attached procedure.
				return;
			}
			//If row is bandingProc prompt for deletion of orthocase
			if(_procedureBanding!=null && (gridOrthoSchedule.SelectedGridRows[0].Tag as Procedure)?.ProcNum==_procedureBanding.ProcNum) {
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Detaching the banding procedure requires that the ortho case be deleted. " +
					"Do you want to delete this ortho case?")) 
				{
					return;
				}
				try {
					DeleteCase();
					DialogResult=DialogResult.OK;
					return;
				}
				catch(ApplicationException ex) {
					FriendlyException.Show(ProcedureCalls.GetTextShown(ex),ex);
					return;
				}
			}
			//Else detach all procedures for selected rows.
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,$"Detach all procedures for the selected rows?")) 
			{
				return;
			}
			for(int i=0;i<gridOrthoSchedule.SelectedGridRows.Count;i++) {
				if(gridOrthoSchedule.SelectedGridRows[i].Tag!=null) {
					DetachProcedure(((Procedure)gridOrthoSchedule.SelectedGridRows[i].Tag).ProcNum);
				}
			}
			string dateDebondTyped=textExpectedDebondDate.Enabled ? textExpectedDebondDate.Text : null;//the only box that can be typed in while procedures are attached
			SetExistingOrthoCaseControls();//the stored values
			if(dateDebondTyped!=null) {
				textExpectedDebondDate.Text=dateDebondTyped;
			}
			RefreshGridOrthoScheduleRows();
		}

		private void DetachProcedure(long procNum) {
			if(_procedureDebond!=null && _procedureDebond.ProcNum==procNum) {//detching debond
				_procedureDebond=null;
				_listOrthoProcLinksDetached.Add(_orthoProcLinkDebond);
				_orthoProcLinkDebond=null;
			}
			else {
				_listOrthoProcLinksDetached.AddRange(_listOrthoProcLinksVisit.Where(x => x.ProcNum==procNum).ToList());
				_listOrthoProcLinksVisit.RemoveAll(x => x.ProcNum==procNum);
				_listProceduresVisit.RemoveAll(x => x.ProcNum==procNum);
			}
		}

		///<summary>The case, its schedule and its links as they stand in the window.</summary>
		private OrthoCaseSave MakeSave(bool isClosing,out OrthoCase orthoCase) {
			orthoCase=_isNew ? new OrthoCase { PatNum=_patient.PatNum } : _orthoCase.Copy();
			orthoCase.Fee=PIn.Double(textTotalFee.Text);
			orthoCase.FeeInsPrimary=PIn.Double(textPrimaryInsuranceFee.Text);
			orthoCase.FeeInsSecondary=PIn.Double(textSecondaryInsuranceFee.Text);
			orthoCase.FeePat=PIn.Double(textPatientFee.Text);
			orthoCase.BandingDate=PIn.Date(textBandingDate.Text);
			orthoCase.IsTransfer=checkIsTransfer.Checked;
			if(_procedureDebond==null) {
				orthoCase.DebondDateExpected=PIn.Date(textExpectedDebondDate.Text);
			}
			return new OrthoCaseSave {
				BandingAmount=PIn.Double(textBandingAmount.Text),
				AllVisitsAmount=PIn.Double(textAllVisitsAmount.Text),
				VisitAmount=PIn.Double(textVisitAmount.Text),
				DebondAmount=PIn.Double(textDebondAmount.Text),
				BandingProcNum=orthoCase.IsTransfer ? 0 : _procedureBanding?.ProcNum??0,
				DetachedProcNums=_listOrthoProcLinksDetached.Select(x => x.ProcNum).Distinct().ToList(),
				PayPlanNum=_payPlanPatient!=null && _orthoPlanLinkPatPayPlan==null ? _payPlanPatient.PayPlanNum : 0,
				IsClosed=isClosing,
			};
		}

		///<summary>MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.13): Save and Close through the OpenPMS API: the case, its schedule and its links in one call. The window
		///stays open when it is refused.</summary>
		private void SaveRouted(bool isClosing) {
			OrthoCaseSave orthoCaseSave=MakeSave(isClosing,out OrthoCase orthoCase);
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				if(_orthoCaseSaver!=null) {
					_orthoCaseSaver.Save(orthoCase,orthoCaseSave);
				}
				else {
					OrthoCasesApi.Save(orthoCase,_isNew ? null : _orthoCaseOld,orthoCaseSave,saved:this);//orthoCase is another object at each press: after a lost answer the case would be refused as the patient's second one
				}
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;
			}
			_orthoCase=orthoCase;
			DialogResult=DialogResult.OK;
		}

		///<summary>True, with a message that names it, when a box has something in it that it cannot take. It would count as 0 or as no date.</summary>
		private bool IsBoxMistyped() {
			foreach((System.Windows.Forms.TextBox textBox,bool isValid,string name) in new (System.Windows.Forms.TextBox,bool,string)[] {
				(textTotalFee,textTotalFee.IsValid(),labelTotalFee.Text),
				(textPrimaryInsuranceFee,textPrimaryInsuranceFee.IsValid(),labelPrimaryInsuranceFee.Text),
				(textSecondaryInsuranceFee,textSecondaryInsuranceFee.IsValid(),labelSecondaryInsuranceFee.Text),
				(textPatientFee,textPatientFee.IsValid(),labelPatientFee.Text),
				(textBandingDate,textBandingDate.IsValid(),labelBandingDate.Text),
				(textExpectedDebondDate,textExpectedDebondDate.IsValid(),labelExpectedDebondDate.Text),
				(textBandingAmount,textBandingAmount.IsValid(),labelBandingFee.Text),
				(textBandingPercent,textBandingPercent.IsValid(),labelBandingFee.Text+" (%)"),
				(textDebondAmount,textDebondAmount.IsValid(),labelDebondFee.Text),
				(textDebondPercent,textDebondPercent.IsValid(),labelDebondFee.Text+" (%)"),
				(textAllVisitsAmount,textAllVisitsAmount.IsValid(),labelVisitsFees.Text),
				(textAllVisitsPercent,textAllVisitsPercent.IsValid(),labelVisitsFees.Text+" (%)"),
				(textVisitCountPlanned,textVisitCountPlanned.IsValid(),labelVisitsPlanned.Text),
				(textVisitPercent,textVisitPercent.IsValid(),labelVisitPercent.Text),
				(textVisitAmount,textVisitAmount.IsValid(),labelVisitAmount.Text) })
			{
				if(!isValid) {
					MessageBox.Show(this,string.Format(Lan.g(this,"What is typed in '{0}' is not valid. Please correct it first."),name));
					textBox.Focus();
					return true;
				}
			}
			return false;
		}

		private bool HasErrors() {
			if(IsBoxMistyped()) {
				return true;
			}
			if(PIn.Date(textBandingDate.Text) > PIn.Date(textExpectedDebondDate.Text) && (textBandingDate.Enabled || textExpectedDebondDate.Enabled)) {
				MsgBox.Show(this,"Expected Debond Date cannot be earlier than Banding Date.");
				return true;
			}
			double sumFeeFields=PIn.Double(textPrimaryInsuranceFee.Text)+PIn.Double(textSecondaryInsuranceFee.Text)+PIn.Double(textPatientFee.Text);
			if(!CompareDouble.IsEqual(sumFeeFields,PIn.Double(textTotalFee.Text))) {
				MsgBox.Show(this,"Sum of Patient Portion and insurance fees must equal Total Fee.");
				return true;
			}
			double amountFieldsTotal=PIn.Double(textBandingAmount.Text)+PIn.Double(textDebondAmount.Text)+PIn.Double(textAllVisitsAmount.Text);
			if(!(CompareDouble.IsEqual(amountFieldsTotal,PIn.Double(textTotalFee.Text)))) {
				MsgBox.Show(this,"Sum of Banding, Debond, and All Visits amounts must equal the Total Fee.");
				return true;
			}
			if(CompareDouble.IsGreaterThan(PIn.Double(textVisitAmount.Text),PIn.Double(textAllVisitsAmount.Text)) 
				|| PIn.Double(textVisitPercent.Text)>PIn.Double(textAllVisitsPercent.Text)) 
			{
				MsgBox.Show(this,"Percent or amount per visit cannot exceed percent or amount for all visits.");
				return true;
			}
			if(_procedureBanding!=null && checkIsTransfer.Checked) {
				MsgBox.Show(this,"Transfers cannot have a banding procedure.");
				return true;
			}
			if(PIn.Int(textVisitCountPlanned.Text,false)<1 && PIn.Double(textAllVisitsAmount.Text)!=0) {
				MsgBox.Show(this,"Number of Visits cannot be zero if an amount is entered for All Visits.");
				return true;
			}
			if(textTotalFee.Text=="" 
				|| textPrimaryInsuranceFee.Text==""
				|| textSecondaryInsuranceFee.Text==""
				|| textPatientFee.Text=="" 
				|| textBandingDate.Text=="" 
				|| textExpectedDebondDate.Text==""
				|| (textBandingAmount.Enabled && textBandingAmount.Text=="") 
				|| (textBandingPercent.Enabled && textBandingPercent.Text=="")
				|| textDebondPercent.Text=="" 
				|| textDebondAmount.Text=="" 
				|| textAllVisitsPercent.Text=="" 
				|| textAllVisitsAmount.Text==""
				|| textVisitCountPlanned.Text=="" 
				|| textVisitPercent.Text=="" 
				|| textVisitAmount.Text=="") 
			{
				MsgBox.Show(this,"All fields must be completed.");
				return true;
			}
			return false;
		}

		private void ButPatPayPlan_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.PayPlanEdit)) {
				return;
			}
			//Refresh if we are opening the pay plan again, in case it was deleted. Get from link if we have not opened pay plan yet.
			long payPlanNum=_payPlanPatient!=null ? _payPlanPatient.PayPlanNum : _orthoPlanLinkPatPayPlan!=null ? _orthoPlanLinkPatPayPlan.FKey : 0;
			if(payPlanNum!=0) {
				if(!TryGetPayPlan(payPlanNum,out PayPlan payPlan)) {
					return;
				}
				_payPlanPatient=payPlan;
			}
			if(_payPlanPatient==null) {//If pay plan is null it was never created or it was deleted since the window opened.
				_orthoPlanLinkPatPayPlan=null;
				CreateNewPayPlan();
			}
			List<Procedure> listProcedures=ListAllCompletedProcs();
			using FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(_payPlanPatient,false);
			formPayPlanDynamic.ListOrthoCaseProcsForNewPayPlan=listProcedures;
			formPayPlanDynamic.ShowDialog();
			if(LedgerCalls.IsOn() && _payPlanPatient.IsNew) {//MA-ROUTE-LEDGER: there was no plan before it was saved; null when it was not
				if(formPayPlanDynamic.PayPlanNumSaved==0) {
					_payPlanPatient=null;
				}
				else if(TryGetPayPlan(formPayPlanDynamic.PayPlanNumSaved,out PayPlan payPlanSaved)) {
					_payPlanPatient=payPlanSaved;
				}
				else {//it was saved, and is linked by its number with the case
					_payPlanPatient.PayPlanNum=formPayPlanDynamic.PayPlanNumSaved;
					_payPlanPatient.IsNew=false;
				}
			}
			else if(formPayPlanDynamic.DialogResult==DialogResult.Cancel && _payPlanPatient.IsNew) {
				try {
					PayPlans.Delete(_payPlanPatient);
					_payPlanPatient=null;
					_orthoPlanLinkPatPayPlan=null;
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
			}
			else {
				if(!TryGetPayPlan(_payPlanPatient.PayPlanNum,out PayPlan payPlanNow)) {
					return;
				}
				_payPlanPatient=payPlanNow;
				if(_payPlanPatient==null) {//In case pay plan was deleted from form.
					_orthoPlanLinkPatPayPlan=null;
				}
			}
		}

		private void CreateNewPayPlan() {
			_payPlanPatient=new PayPlan();
			_payPlanPatient.IsNew=true;
			_payPlanPatient.PatNum=_patient.PatNum;
			_payPlanPatient.Guarantor=_patient.Guarantor;
			_payPlanPatient.PayPlanDate=DateTime.Today;
			_payPlanPatient.CompletedAmt=0;
			_payPlanPatient.IsDynamic=true;
			_payPlanPatient.ChargeFrequency=PayPlanFrequency.Monthly;
			if(!LedgerCalls.IsOn()) {
				_payPlanPatient.PayPlanNum=PayPlans.Insert(_payPlanPatient);
			}
		}

		private void ButCloseOrthoCase_Click(object sender,EventArgs e) {
			if(HasErrors()) {
				return;
			}
			if(ProceduresArea.IsOn()) {
				SaveRouted(isClosing:true);
				return;
			}
			_orthoCase.IsActive=false;
			_orthoSchedule.IsActive=false;
			_orthoPlanLinkSchedule.IsActive=false;
			UpdateOrthoCase();
			OrthoProcLinks.DeleteMany(_listOrthoProcLinksDetached.Select(x => x.OrthoProcLinkNum).ToList());
			DialogResult=DialogResult.OK;
		}

		private void ButDeleteOrthoCase_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Do you want to delete this ortho case?")) {
				return;
			}
			try {
				DeleteCase();
			}
			catch(ApplicationException ex) {
				FriendlyException.Show(ProcedureCalls.GetTextShown(ex),ex);
				if(ProceduresArea.IsOn()) {
					return;//MA-ROUTE-PROC: refused, nothing is deleted
				}
			}
			DialogResult=DialogResult.OK;
		}

		private void UpdateOrthoCase() {
			//OrthoCase
			_orthoCase.Fee=PIn.Double(textTotalFee.Text);
			_orthoCase.FeeInsPrimary=PIn.Double(textPrimaryInsuranceFee.Text);
			_orthoCase.FeeInsSecondary=PIn.Double(textSecondaryInsuranceFee.Text);
			_orthoCase.FeePat=PIn.Double(textPatientFee.Text);
			_orthoCase.BandingDate=PIn.Date(textBandingDate.Text);
			_orthoCase.IsTransfer=checkIsTransfer.Checked;
			//If we don't have a debond proc, user may have updated the expected debond date and we may need to set debond date back to min value.
			if(_procedureDebond==null) {
				_orthoCase.DebondDateExpected=PIn.Date(textExpectedDebondDate.Text);
				_orthoCase.DebondDate=DateTime.MinValue;
			}
			if(checkIsTransfer.Checked && _orthoProcLinkBanding!=null) {//OrthoCase has been changed to a transfer. Delete banding proc link if it exists.
				OrthoProcLinks.Delete(_orthoProcLinkBanding.OrthoProcLinkNum);
			}
			else if(!checkIsTransfer.Checked) {
				if(_orthoProcLinkBanding==null) {//OrthoCase has been changed to a non-transfer. Link banding proc.
					OrthoProcLink orthoProcLink=new OrthoProcLink {
						OrthoCaseNum=_orthoCase.OrthoCaseNum,
						ProcNum=_procedureBanding.ProcNum,
						SecUserNumEntry=Security.CurUser.UserNum,
						ProcLinkType=OrthoProcType.Banding
					};
					OrthoProcLinks.Insert(orthoProcLink);
				}
				else {//OrthoCase is still a non-transfer, but banding proc linked may have changed so update.
					OrthoProcLink orthoProcLinkNewBanding=_orthoProcLinkBanding.Copy();
					orthoProcLinkNewBanding.ProcNum=_procedureBanding.ProcNum;
					OrthoProcLinks.Update(orthoProcLinkNewBanding,_orthoProcLinkBanding);
				}
				if(_procedureBanding!=null && _procedureBanding.AptNum!=0) {//Banding proc may have changed, so check to see if it is scheduled and update bandingDate.
					_orthoCase.BandingDate=_procedureBanding.ProcDate;
				}
			}
			OrthoCases.Update(_orthoCase,_orthoCaseOld);
			//OrthoSchedule
			_orthoSchedule.BandingAmount=PIn.Double(textBandingAmount.Text);
			_orthoSchedule.DebondAmount=PIn.Double(textDebondAmount.Text);
			_orthoSchedule.VisitAmount=PIn.Double(textVisitAmount.Text);
			OrthoSchedules.Update(_orthoSchedule,_orthoScheduleOld);
			OrthoPlanLinks.Update(_orthoPlanLinkSchedule,_orthoPlanLinkScheduleOld);
		}

		private void ButSave_Click(object sender,EventArgs e) {
			if(HasErrors()) {
				return;
			}
			if(ProceduresArea.IsOn()) {
				SaveRouted(isClosing:false);
				return;
			}
			if(_isNew) {
				//Ortho Case
				OrthoCase orthoCaseNew=new OrthoCase();
				orthoCaseNew.PatNum=_patient.PatNum;
				orthoCaseNew.Fee=PIn.Double(textTotalFee.Text);
				orthoCaseNew.FeeInsPrimary=PIn.Double(textPrimaryInsuranceFee.Text);
				orthoCaseNew.FeeInsSecondary=PIn.Double(textSecondaryInsuranceFee.Text);
				orthoCaseNew.FeePat=PIn.Double(textPatientFee.Text);
				orthoCaseNew.BandingDate=PIn.Date(textBandingDate.Text);
				orthoCaseNew.DebondDateExpected=PIn.Date(textExpectedDebondDate.Text);
				orthoCaseNew.IsTransfer=checkIsTransfer.Checked;
				orthoCaseNew.SecUserNumEntry=Security.CurUser.UserNum;
				orthoCaseNew.IsActive=true;//New Ortho Cases can only be added if there are no other active ones. So we automatically set a new ortho case as active.
				if(_procedureBanding!=null && _procedureBanding.AptNum!=0) {//If banding is scheduled save the appointment date instead.
					orthoCaseNew.BandingDate=_procedureBanding.ProcDate;
				}
				long orthoCaseNum=OrthoCases.Insert(orthoCaseNew);
				_orthoCase=orthoCaseNew;
				//Ortho Schedule
				OrthoSchedule orthoScheduleNew=new OrthoSchedule();
				orthoScheduleNew.BandingAmount=PIn.Double(textBandingAmount.Text);
				orthoScheduleNew.DebondAmount=PIn.Double(textDebondAmount.Text);
				orthoScheduleNew.VisitAmount=PIn.Double(textVisitAmount.Text);
				orthoScheduleNew.IsActive=true;
				long orthoScheduleNum=OrthoSchedules.Insert(orthoScheduleNew);
				//Ortho Plan Link
				OrthoPlanLink orthoPlanLinkScheduleNew=new OrthoPlanLink();
				orthoPlanLinkScheduleNew.OrthoCaseNum=orthoCaseNum;
				orthoPlanLinkScheduleNew.LinkType=OrthoPlanLinkType.OrthoSchedule;
				orthoPlanLinkScheduleNew.FKey=orthoScheduleNum;
				orthoPlanLinkScheduleNew.IsActive=true;
				orthoPlanLinkScheduleNew.SecUserNumEntry=Security.CurUser.UserNum;
				OrthoPlanLinks.Insert(orthoPlanLinkScheduleNew);
				//Banding Proc Link
				if(!orthoCaseNew.IsTransfer) {
					OrthoProcLink orthoProcLink=new OrthoProcLink {
						OrthoCaseNum=orthoCaseNum,
						ProcNum=_procedureBanding.ProcNum,
						SecUserNumEntry=Security.CurUser.UserNum,
						ProcLinkType=OrthoProcType.Banding
					};
					OrthoProcLinks.Insert(orthoProcLink);
				}
			}
			else {
				UpdateOrthoCase();
			}
			OrthoProcLinks.DeleteMany(_listOrthoProcLinksDetached.Select(x => x.OrthoProcLinkNum).ToList());
			if(_payPlanPatient!=null && _orthoPlanLinkPatPayPlan==null) {
				_orthoPlanLinkPatPayPlan=new OrthoPlanLink();
				_orthoPlanLinkPatPayPlan.LinkType=OrthoPlanLinkType.PatPayPlan;
				_orthoPlanLinkPatPayPlan.FKey=_payPlanPatient.PayPlanNum;
				_orthoPlanLinkPatPayPlan.OrthoCaseNum=_orthoCase.OrthoCaseNum;
				_orthoPlanLinkPatPayPlan.IsActive=true;
				_orthoPlanLinkPatPayPlan.SecUserNumEntry=Security.CurUser.UserNum;
				OrthoPlanLinks.Insert(_orthoPlanLinkPatPayPlan);
			}
			DialogResult=DialogResult.OK;
		}

		private void FormOrthoCase_FormClosing(object sender,FormClosingEventArgs e) {
			if(DialogResult!=DialogResult.Cancel) {
				return;
			}
			if(_isNew && _payPlanPatient!=null) {
				try {
					if(MsgBox.Show(this,MsgBoxButtons.YesNo,"You are canceling a new ortho case. Do you want to delete the payment plan associated to it?")) {
						PayPlans.Delete(_payPlanPatient);
					}
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
			}
		}

	}
}