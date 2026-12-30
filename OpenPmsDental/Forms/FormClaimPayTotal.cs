using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Summary description for FormClaimPayTotal.</summary>
	public partial class FormClaimPayTotal : FormODBase {
		private List<Procedure> _listProcedures;
		private Patient _patient;
		private Family _family;
		private List<InsPlan> _listInsPlans;
		private List<PatPlan> _listPatPlans;
		private List<InsSub> _listInsSubs;
		private List<Def> _listDefs;
		private List<ClaimProc> _listClaimProcsOld;
		///<summary>True if the user has permission to edit WriteOffs based on the minimum proc.DateEntryC of the procedures to which the claimprocs
		///in the ClaimProcsToEdit array are attached.</summary>
		private bool _isWriteOffEditable;
		///<summary>True if the Pat Resp column is showing in gridMain.</summary>
		private bool _doShowPatResp;
		///<summary>Holds all data needed to make blue book estimates.</summary>
		private BlueBookEstimateData _blueBookEstimateData;
		/// <summary>The amount of money to allocate coming from a Pay As Total payment. </summary>
		private double _totalPayAmt;
		///<summary></summary>
		public ClaimProc[] ClaimProcArray;
		///<summary>Is only set when called from FormClaimEdit and to signify the recieving of a claim.</summary>
		public bool IsCalledFromClaimEdit=false;
		///<summary>CLAIMS-MOVE G23: set with the claims area served: nothing is written here; the caller saves ClaimProcArray (and ListClaimProcsNew)
		///through receiveClaimPayment, which writes the side effects of Save (ClaimPayEntry.SaveSideEffects) too.</summary>
		public bool IsServed;
		///<summary>CLAIMS-MOVE G23: with IsServed, Canada's labs' total row Write Off made (the program inserts it at once), keyed, not yet saved.
		///</summary>
		public List<ClaimProc> ListClaimProcsNew=new List<ClaimProc>();
		///<summary>READS-RD6: the procedures of the claim and their labs, which Edit Claim has already. Null: all of the patient's are read here.</summary>
		public List<Procedure> ListProceduresRead;

		///<summary></summary>
		public FormClaimPayTotal(Patient patient,Family family,List <InsPlan> listInsPlans,List<PatPlan> listPatPlans,List<InsSub> listInsSubs
			,BlueBookEstimateData blueBookEstimateData,double totalPayAmt=0)
		{
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			_family=family;
			_patient=patient;
			_listInsPlans=listInsPlans;
			_listInsSubs=listInsSubs;
			_listPatPlans=listPatPlans;
			_blueBookEstimateData=blueBookEstimateData;
			_totalPayAmt=totalPayAmt;
			Lan.F(this);
		}

		private void FormClaimPayTotal_Load(object sender,EventArgs e) {
			_listClaimProcsOld=new List<ClaimProc>();
			for(int i=0;i<ClaimProcArray.Length;i++) {
				_listClaimProcsOld.Add(ClaimProcArray[i].Copy());
			}
			_listProcedures=ListProceduresRead??Procedures.Refresh(_patient.PatNum);
			DateTime dateTClaimProcMin=_listProcedures.FindAll(x => ClaimProcArray.Any(y => y.ProcNum==x.ProcNum)).Select(x => x.DateEntryC).Min();
			_isWriteOffEditable=Security.IsAuthorized(EnumPermType.InsWriteOffEdit, dateTClaimProcMin);
			butWriteOff.Enabled=_isWriteOffEditable;
			_doShowPatResp=PrefC.GetBool(PrefName.ClaimEditShowPatResponsibility);
			textPatResp.Visible=_doShowPatResp;
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				textLabFees.Visible=false;
				LayoutManager.MoveLocation(textDedApplied,textLabFees.Location);
				LayoutManager.MoveLocation(textInsPayAllowed,new Point(textDedApplied.Right-1,textInsPayAllowed.Location.Y));
				LayoutManager.MoveLocation(textInsPayAmt,new Point(textInsPayAllowed.Right-1,textInsPayAllowed.Location.Y));
				LayoutManager.MoveLocation(textWriteOff,new Point(textInsPayAmt.Right-1,textInsPayAllowed.Location.Y));
				if(_doShowPatResp) {
					LayoutManager.MoveLocation(textPatResp,new Point(textWriteOff.Right-1,textInsPayAllowed.Location.Y));
				}
			}
			//Canada (25.4): Pay Labs, only when a procedure in this payment has its labs in it too.
			butPayLabs.Visible=CultureInfo.CurrentCulture.Name.EndsWith("CA") && ClaimProcs.HasPayLabsGroups(ClaimProcArray,_listProcedures);
			_listDefs=Defs.GetDefsForCategory(DefCat.ClaimPaymentTracking,true);
			if(_totalPayAmt>=0) {
				ApplyAsTotalPayment();
			}
			FillGrid();
		}

		private void FormClaimPayTotal_Shown(object sender,EventArgs e) {
			InsPlan insPlan=InsPlans.GetPlan(ClaimProcArray[0].PlanNum,_listInsPlans);
			bool isBlueBookOn=PrefC.GetEnum<AllowedFeeSchedsAutomate>(PrefName.AllowedFeeSchedsAutomate)==AllowedFeeSchedsAutomate.BlueBook;
			//Start in the allowed column if plan uses blue book or it has an allowed fee schedule.
			if((isBlueBookOn && insPlan.PlanType=="" && insPlan.IsBlueBookEnabled) || insPlan.AllowedFeeSched!=0) {
				gridMain.SetSelected(new Point(gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Allowed")),0));//Allowed, first row.
			}
			else{
				gridMain.SetSelected(new Point(gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Ins Pay")),0));//InsPay, first row.
			}
		}

		private void FillGrid(){
			//Changes made in this window do not get saved until after this window closes.
			//But if you double click on a row, then you will end up saving.  That shouldn't hurt anything, but could be improved.
			//also calculates totals for this "payment"
			//the payment itself is imaginary and is simply the sum of the claimprocs on this form
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			List<string> listStringsDefDescriptions=new List<string>();
			listStringsDefDescriptions.Add("None");
			for(int i=0;i<_listDefs.Count;i++){
				listStringsDefDescriptions.Add(_listDefs[i].ItemName);
			}
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Date"),70));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Prov"),50));
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Code"),75));
			}
			else {
				gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Code"),50));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Tth"),27));
			}
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Description"),126));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Fee"),62,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Billed to Ins"),75,HorizontalAlignment.Right));
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Labs"),62,HorizontalAlignment.Right));
			}
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Deduct"),62,HorizontalAlignment.Right,true));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Allowed"),62,HorizontalAlignment.Right,true));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Ins Pay"),62,HorizontalAlignment.Right,true));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Write-off"),62,HorizontalAlignment.Right,_isWriteOffEditable));
			if(_doShowPatResp) {
				gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Pat Resp"),62,HorizontalAlignment.Right));
			}
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Status"),50,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Pmt"),30,HorizontalAlignment.Center));
			if(PrefC.GetBool(PrefName.ClaimEditShowPayTracking)) {
				gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Pay Tracking"),90) { ListDisplayStrings=listStringsDefDescriptions,DropDownWidth=160 });
			}
			gridMain.Columns.Add(new GridColumn(Lan.g("TableClaimProc","Remarks"),130,true){ IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<ClaimProcArray.Length;i++) {
				row=new GridRow();
				if(ClaimProcArray[i].ProcNum==0) {//Total payment
					//We want to always show the "Payment Date" instead of the procedure date for total payments because they are not associated to procedures.
					row.Cells.Add(ClaimProcArray[i].DateCP.ToShortDateString());
				}
				else {
					row.Cells.Add(ClaimProcArray[i].ProcDate.ToShortDateString());
				}
				row.Cells.Add(Providers.GetAbbr(ClaimProcArray[i].ProvNum));
				double procFeeTotal=0;
				if(ClaimProcArray[i].ProcNum==0) {
					row.Cells.Add("");
					if(!Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
						row.Cells.Add("");
					}
					row.Cells.Add(Lan.g(this,"Total Payment"));
				}
				else {
					Procedure procedure=Procedures.GetProcFromList(_listProcedures,ClaimProcArray[i].ProcNum);//will return a new procedure if none found.
					procFeeTotal=procedure.ProcFeeTotal;
					ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
					row.Cells.Add(procedureCode.ProcCode);
					if(!Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
						row.Cells.Add(procedure.ToothNum=="" ? Tooth.SurfTidyFromDbToDisplay(procedure.Surf,procedure.ToothNum) : Tooth.Display(procedure.ToothNum));
					}
					string descript=procedureCode.Descript;
					if(procedureCode.IsCanadianLab) {
						descript="^ ^ "+descript;
					}
					row.Cells.Add(descript);
				}
				row.Cells.Add(procFeeTotal.ToStringNetFx("F"));
				row.Cells.Add(ClaimProcArray[i].FeeBilled.ToStringNetFx("F"));
				if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
					double labFeesForProc=Procedures.GetCanadianLabFees(ClaimProcArray[i].ProcNum,_listProcedures).Sum(x => x.ProcFee);
					row.Cells.Add(labFeesForProc.ToStringNetFx("F"));
				}
				row.Cells.Add(ClaimProcArray[i].DedApplied.ToStringNetFx("F"));
				if(ClaimProcArray[i].AllowedOverride==-1){
					row.Cells.Add("");
				}
				else{
					row.Cells.Add(ClaimProcArray[i].AllowedOverride.ToStringNetFx("F"));
				}
				row.Cells.Add(ClaimProcArray[i].InsPayAmt.ToStringNetFx("F"));
				row.Cells.Add(ClaimProcArray[i].WriteOff.ToStringNetFx("F"));
				if(_doShowPatResp) {
					if(ClaimProcArray[i].Status==ClaimProcStatus.Supplemental) {
						procFeeTotal=0;
					}
					row.Cells.Add((procFeeTotal-ClaimProcArray[i].InsPayAmt-ClaimProcArray[i].WriteOff).ToStringNetFx("F"));
				}
				switch(ClaimProcArray[i].Status){
					case ClaimProcStatus.Received:
						row.Cells.Add(Lan.g("TableClaimProc","Recd"));
						break;
					//adjustment would never show here
					case ClaimProcStatus.Preauth:
						row.Cells.Add(Lan.g("TableClaimProc","PreA"));
						break;
					case ClaimProcStatus.Supplemental:
						row.Cells.Add(Lan.g("TableClaimProc","Supp"));
						break;
					case ClaimProcStatus.CapClaim:
						row.Cells.Add(Lan.g("TableClaimProc","Cap"));
						break;
					case ClaimProcStatus.NotReceived:
					default:
						row.Cells.Add("");
						break;
					//Estimate would never show here
					//CapEstimate and CapComplete would never show here
				}
				if(ClaimProcArray[i].ClaimPaymentNum>0){
					row.Cells.Add("X");
				}
				else{
					row.Cells.Add("");
				}
				if(PrefC.GetBool(PrefName.ClaimEditShowPayTracking)) {
					bool isDefPresent=false;
					for(int j=0;j<_listDefs.Count;j++) {
						if(ClaimProcArray[i].ClaimPaymentTracking==_listDefs[j].DefNum) {
							row.Cells.Add(_listDefs[j].ItemName);
							row.Cells[row.Cells.Count-1].ComboSelectedIndex=j+1;
							isDefPresent=true;
							break;
						}
					}
					if(!isDefPresent) {
						long defNumTracking=ClaimProcArray[i].ClaimPaymentTracking;
						row.Cells.Add(defNumTracking==0 ? "" : Defs.GetNameWithHidden(defNumTracking));
						row.Cells[row.Cells.Count-1].ComboSelectedIndex=defNumTracking==0 ? 0 : -1;//-1: hidden since, and kept until another is chosen (GetRow)
					}
				}
				row.Cells.Add(ClaimProcArray[i].Remarks);
				row.Tag=ClaimProcArray[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			FillTotals();
		}

		/// <summary>Goes through logic to apply an AsTotal payment to specific procedures depending on their current amount of allocated money. </summary>
		private void ApplyAsTotalPayment() {
			ClaimProcs.ApplyAsTotalPayment(ref ClaimProcArray,_totalPayAmt,_listProcedures);
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(!SaveGridChanges()) {
				return;
			}
			List<ClaimProcHist> listClaimProcHists=null;
			List<ClaimProcHist> listClaimprocHistsLoop=null;
			using FormClaimProc formClaimProc=new FormClaimProc(ClaimProcArray[e.Row],null,_family,_patient,_listInsPlans,listClaimProcHists,ref listClaimprocHistsLoop,_listPatPlans,false,_listInsSubs);
			formClaimProc.IsInClaim=true;
			formClaimProc.AreInsPlansOfClaim=true;
			formClaimProc.IsLogTheApis=IsServed;//CLAIMS-MOVE-13 (S5): receiveClaimPayment writes the window's logs for the rows
			//no need to worry about permissions here
			formClaimProc.ShowDialog();
			if(formClaimProc.DialogResult!=DialogResult.OK){
				return;
			}
			FillGrid();
			FillTotals();
		}

		private void gridMain_CellTextChanged(object sender,EventArgs e) {
			//The user could have just changed the text in a cell that impacts the Pat Resp value (Ins Pay or Write-off).
			//Recalculate the Pat Resp value and update the corresponding cell with the new value if it is showing.
			if(_doShowPatResp && gridMain.GetSelectedIndex() > -1) {
				//Get the GridRow object which will be needed to manipulate cell text along with getting the Tag object.
				GridRow gridRowSelected=gridMain.SelectedGridRows.First();
				ClaimProc claimProc=(ClaimProc)gridRowSelected.Tag;
				//FB-2a.4: Pat Resp from ClaimPayEntry, as Edit Claim's in-place entry computes it.
				double patResp=ClaimPayEntry.GetPatResp(claimProc,GetRow(gridMain.ListGridRows.IndexOf(gridRowSelected)),_listProcedures);
				gridRowSelected.Cells[gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Pat Resp"))].Text=patResp.ToStringNetFx("F");
				gridMain.Invalidate();//Redraw the grid so that the user can see the new value.
			}
			//Recalculate all of the Totals text boxes that show up underneath the Procedures grid.
			FillTotals();
		}

		///<Summary>Fails silently if text is in invalid format.</Summary>
		private void FillTotals(){
			//FB-2a.4: the totals from ClaimPayEntry.
			Func<int,double> funcLabFees=null;
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				int idxLabs=gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Labs"));
				funcLabFees=i => PIn.Double(gridMain.ListGridRows[i].Cells[idxLabs].Text);
			}
			ClaimPayEntryTotals totals=ClaimPayEntry.GetTotals(ClaimProcArray,GetRows(),_listProcedures,funcLabFees);
			textClaimFee.Text=totals.ClaimFee.ToStringNetFx("F");
			textLabFees.Text=totals.LabFees.ToStringNetFx("F");
			textDedApplied.Text=totals.DedApplied.ToStringNetFx("F");
			textInsPayAllowed.Text=totals.Allowed.ToStringNetFx("F");
			textInsPayAmt.Text=totals.InsPayAmt.ToStringNetFx("F");
			textWriteOff.Text=totals.WriteOff.ToStringNetFx("F");
			if(_doShowPatResp) {
				textPatResp.Text=totals.PatResp.ToStringNetFx("F");
			}
		}

		///<summary>FB-2a.4: one row of the grid as typed.</summary>
		private ClaimPayEntryRow GetRow(int i) {
			GridRow gridRow=gridMain.ListGridRows[i];
			ClaimPayEntryRow row=new ClaimPayEntryRow();
			row.Deduct=gridRow.Cells[gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Deduct"))].Text;
			row.Allowed=gridRow.Cells[gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Allowed"))].Text;
			row.InsPay=gridRow.Cells[gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Ins Pay"))].Text;
			row.WriteOff=gridRow.Cells[gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Write-off"))].Text;
			row.Remarks=gridRow.Cells[gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Remarks"))].Text;
			if(PrefC.GetBool(PrefName.ClaimEditShowPayTracking)) {
				int idxCol=gridMain.Columns.GetIndex(Lan.g("TableClaimProc","Pay Tracking"));
				if(idxCol>-1 && idxCol<gridRow.Cells.Count) {
					int idx=gridRow.Cells[idxCol].ComboSelectedIndex;
					row.PayTrackingDefNum=idx<0 ? (long?)null : idx==0 ? 0 : _listDefs[idx-1].DefNum;//null: the claim procedure keeps its own, which was hidden since
				}
			}
			return row;
		}

		private List<ClaimPayEntryRow> GetRows() {
			List<ClaimPayEntryRow> listRows=new List<ClaimPayEntryRow>();
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				listRows.Add(GetRow(i));
			}
			return listRows;
		}

		private bool SaveGridChanges(bool skipChecks=false){
			//FB-2a.4: By Procedure's checks and the values applied, from ClaimPayEntry.
			List<ClaimPayEntryRow> listRows=GetRows();
			string error;
			try {
				error=ClaimPayEntry.GetRowsError(ClaimProcArray,listRows);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				ClaimL.ShowCreditsNotRead(ex);
				return false;
			}
			if(error!="") {
				MessageBox.Show(this,error);
				return false;
			}
			if(!skipChecks && ClaimL.AreCreditsGreaterThanProcFee(ClaimPayEntry.GetHypothetical(ClaimProcArray,listRows))) {
				return false;
			}
			ClaimPayEntry.ApplyRows(ClaimProcArray,listRows);
			return true;
		}

		///<summary>Checks the ValidDouble fields below the grid and makes sure they are within their min/max values.  Returns true if valid.</summary>
		private bool ValidateTotals() {
			if(textLabFees.IsValid() && textClaimFee.IsValid() && textDedApplied.IsValid() && textInsPayAllowed.IsValid() && textInsPayAmt.IsValid() && textWriteOff.IsValid() && textPatResp.IsValid()) {
				return true;
			}
			return false;
		}

		private void butDeductible_Click(object sender,EventArgs e) {
			if(gridMain.SelectedCell.X==-1){
				MsgBox.Show(this,"Please select one procedure.  Then click this button to assign the deductible to that procedure.");
				return;
			}
			if(!SaveGridChanges()) {
				return;
			}
			if(!ClaimPayEntry.MoveDeductible(ClaimProcArray,gridMain.SelectedCell.Y)) {//FB-2a.4
				MsgBox.Show(this,"There does not seem to be a deductible to apply.  You can still apply a deductible manually by double clicking on a procedure.");
				return;
			}
			FillGrid();
		}

		///<summary>Canada: for carriers that pay the whole amount against the main procedure. Moves the lab part of each procedure's insurance payment
		///onto its lab rows (ClaimProcs.PayLabs). Nothing is saved until Save; closing the window without saving undoes it.</summary>
		private void butPayLabs_Click(object sender,EventArgs e) {
			if(!SaveGridChanges(skipChecks:true)) {
				return;
			}
			if(ClaimProcs.PayLabs(ClaimProcArray,_listProcedures)==0) {
				MsgBox.Show(this,"Nothing to move. Enter what the carrier paid on each procedure first, then click Pay Labs to move the lab amounts "
					+"onto the lab rows.");
			}
			FillGrid();
		}

		public void butWriteOff_Click(object sender,EventArgs e) {
			DialogResult dialogResult=DialogResult.Cancel;
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				dialogResult=MessageBox.Show(
					 Lan.g(this,"Write off unpaid amounts on labs and procedures?")+"\r\n"
					+Lan.g(this,"Choose Yes to write off unpaid amounts on both labs and procedures.")+"\r\n"
					+Lan.g(this,"Choose No to write off unpaid amounts on procedures only."),"",MessageBoxButtons.YesNoCancel);
				if(dialogResult!=DialogResult.Yes && dialogResult!=DialogResult.No) {//Cancel
					return;
				}
			}
			else {//United States
				if(MessageBox.Show(Lan.g(this,"Write off unpaid amount on each procedure?"),"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
					return;
				}
			}
			if(!SaveGridChanges(skipChecks:true)) {
				return;
			}
			bool isCanadian=CultureInfo.CurrentCulture.Name.EndsWith("CA");//Canadian. en-CA or fr-CA 
			List<Procedure> listProceduresLabs=new List<Procedure>();
			if(isCanadian) {
				listProceduresLabs=ListProceduresRead==null ? Procedures.GetCanadianLabFees(ClaimProcArray.Select(x => x.ProcNum).ToList())
					: ClaimProcArray.Select(x => x.ProcNum).Distinct().SelectMany(x => Procedures.GetCanadianLabFees(x,ListProceduresRead)).ToList();//0, 1 or 2 lab fees per procedure
			}
			if(isCanadian && dialogResult==DialogResult.Yes) {//Canadian lab fees should be written off.
				Claim claim=Claims.GetClaim(ClaimProcArray[0].ClaimNum);//There should be at least one, since a claim can only be created with one or more procedures.
				ClaimProc claimProcTotalLabs=ClaimPayEntry.GetLabsTotalPayment(ClaimProcArray,claim,listProceduresLabs,DateTime.Now);//FB-2a.4
				if(claimProcTotalLabs!=null) {
					if(IsServed) {//CLAIMS-MOVE G23: saved with the payment by receiveClaimPayment (NewRow LabsTotal)
						ListClaimProcsNew.RemoveAll(x => ClaimsPaymentRouted.GetRowKey(x)=="labs");
						ListClaimProcsNew.Add(ClaimsPaymentRouted.TagNewRow(claimProcTotalLabs,"labs",ClaimsPaymentRouted.NewRowLabsTotal));
					}
					else {
						ClaimProcs.Insert(claimProcTotalLabs);
					}
				}
			}
			//fix later: does not take into account other payments.
			ClaimPayEntry.WriteOffUnpaid(ClaimProcArray,ListProceduresRead??Procedures.Refresh(_patient.PatNum),listProceduresLabs);//FB-2a.4
			FillGrid();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(!SaveGridChanges()) {
				return;
			}
			if(!ValidateTotals()) {
				MsgBox.Show(this,"One or more column totals exceed the maximum allowed value, please fix data entry errors.");
				return;
			}
			//FB-2a.4: allowed fees (not with Blue Book), snapshot, claim tracking and audit entries, from ClaimPayEntry.
			if(!IsServed) {//CLAIMS-MOVE G23: served, receiveClaimPayment writes them with the rows
				ClaimPayEntry.SaveSideEffects(ClaimProcArray,_listClaimProcsOld,_blueBookEstimateData,
					listClaimProcs => FeeL.SaveAllowedFeesFromClaimPayment(listClaimProcs,_listInsPlans),IsCalledFromClaimEdit,Security.CurUser.UserNum);
			}
			DialogResult=DialogResult.OK;
		}

	}
}