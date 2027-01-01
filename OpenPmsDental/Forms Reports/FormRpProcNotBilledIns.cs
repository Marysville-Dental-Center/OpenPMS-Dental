using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Data;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.PreferencesArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormRpProcNotBilledIns : FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		///<summary>The pictures of the window's old list by index (UI-9b-4, docs/port-notes/UI-9b.md, section 5), as icons. Nothing showed this list; kept at its indexes (never cut).</summary>
		public static readonly EnumIcons[] ArrayIconsImageListCalendar=new EnumIcons[] { EnumIcons.ChevronDown,EnumIcons.ChevronUp };
		private ReportComplex _myReport;
		private decimal _procTotalAmt;
		private DateTime _myReportDateFrom;
		private DateTime _myReportDateTo;
		private const int _colWidthPatName=200;
		private const int _colWidthStat=45;
		private const int _colWidthProcDate=110;
		private const int _colWidthAmount=90;
		private const int _colWidthClinic=75;
		private DateTime _dateFromPrev=DateTime.MaxValue;
		private DateTime _dateToPrev=DateTime.MaxValue;
		//Used to track which window the calling form is currently displaying from, this way we know if we want to minimize this window or let it stay in view.
		private System.Windows.Forms.Screen _screenParent;
		///<summary>Called when claims are created, only executes if at least 1 claim was created.</summary>
		public event OnPostClaimCreationHandler OnPostClaimCreation=null;

		///<summary></summary>
		public FormRpProcNotBilledIns(Control controlParentForm){
			InitializeComponent();
			ReportPeriodRows.AddBelowRangePicker(this,dateRangePicker);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
			_screenParent=System.Windows.Forms.Screen.FromHandle(controlParentForm.Handle);
		}

		private void FormProcNotAttach_Load(object sender, System.EventArgs e) {
			gridMain.ContextMenuStrip=contextMenuGrid;
			gridMain.DoAddGridItemsToContextMenuStrip=true;
			dateRangePicker.SetDateTimeTo(DateTime.Today);
			dateRangePicker.SetDateTimeFrom(DateTime.Today);
			if(PrefC.GetBool(PrefName.ShowFeatureMedicalInsurance)) {
				checkMedical.Visible=true;
			}
			if(PrefC.GetBool(PrefName.ClaimProcsNotBilledToInsAutoGroup)) {
				checkAutoGroupProcs.Checked=true;
			}
			listBoxShowProcsBeforeIns.Items.Clear();
			EnumShowProcsBeforeIns[] arrayShowProcsBeforeIns=(EnumShowProcsBeforeIns[])Enum.GetValues(typeof(EnumShowProcsBeforeIns));
			for(int i=0;i<arrayShowProcsBeforeIns.Length;i++) {
				listBoxShowProcsBeforeIns.Items.Add(Lan.g(this,arrayShowProcsBeforeIns[i].GetDescription()),arrayShowProcsBeforeIns[i]);
				if(arrayShowProcsBeforeIns[i]==EnumShowProcsBeforeIns.None) {//Default to None
					listBoxShowProcsBeforeIns.SelectedIndex=listBoxShowProcsBeforeIns.Items.Count-1;
				}
			}
			ReadDates();
			FillGrid();
		}
		
		public void FillGrid() {
			if(!TryRefreshReport()) {
				return;//cancelled, or the user was told; the list stays
			}
			gridMain.BeginUpdate();
			GridColumn col=null;
			if(gridMain.Columns.Count==0) {
				col=new UI.GridColumn(Lan.g(this,"Patient Name"),_colWidthPatName,UI.GridSortingStrategy.StringCompare);
				gridMain.Columns.Add(col);
				col=new UI.GridColumn(Lan.g(this,"Stat"),_colWidthStat,HorizontalAlignment.Center,UI.GridSortingStrategy.StringCompare);
				gridMain.Columns.Add(col);
				col=new UI.GridColumn(Lan.g(this,"Procedure Date"),_colWidthProcDate,HorizontalAlignment.Center,UI.GridSortingStrategy.DateParse);
				gridMain.Columns.Add(col);
				col=new UI.GridColumn(Lan.g(this,"Procedure Description"),410,UI.GridSortingStrategy.StringCompare) { IsWidthDynamic=true };
				gridMain.Columns.Add(col);
				if(PrefC.HasClinicsEnabled) {
					col=new UI.GridColumn(Lan.g(this,"Clinic"),_colWidthClinic,UI.GridSortingStrategy.StringCompare);
					gridMain.Columns.Add(col);
				}
				col=new UI.GridColumn(Lan.g(this,"Amount"),_colWidthAmount,HorizontalAlignment.Right,UI.GridSortingStrategy.AmountParse);
				gridMain.Columns.Add(col);
			}
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_myReport.ReportObjects.Count;i++) {
				if(_myReport.ReportObjects[i].ObjectType!=ReportObjectType.QueryObject) {
					continue;
				}
				QueryObject queryObj=(QueryObject)_myReport.ReportObjects[i];
				for(int j=0;j<queryObj.ReportTable.Rows.Count;j++) {
					row=new GridRow();
					row.Cells.Add(queryObj.ReportTable.Rows[j][0].ToString());//Procedure Name
					row.Cells.Add(Lan.g("enumProcStat",PIn.String(queryObj.ReportTable.Rows[j][1].ToString())));//Stat
					row.Cells.Add(PIn.Date(queryObj.ReportTable.Rows[j][2].ToString()).ToShortDateString());//Procedure Date
					row.Cells.Add(queryObj.ReportTable.Rows[j][3].ToString());//Procedure Description
					if(PrefC.HasClinicsEnabled) {
						long clinicNum=PIn.Long(queryObj.ReportTable.Rows[j][6].ToString());
						if(clinicNum==0) {
							row.Cells.Add("Unassigned");
						}
						else {
							row.Cells.Add(Clinics.GetAbbr(clinicNum));
						}
					}
					row.Cells.Add(PIn.Double(queryObj.ReportTable.Rows[j][4].ToString()).ToStringNetFx("c"));//Amount
					_procTotalAmt+=PIn.Decimal(queryObj.ReportTable.Rows[j][4].ToString());
					row.Tag=((QueryObject)_myReport.ReportObjects[i]).ReportTable.Rows[j];
					gridMain.ListGridRows.Add(row);
				}
			}
			gridMain.EndUpdate();
		}

		///<summary>RD-8: reads the procedures through the OpenPMS API, into a table with the columns of the query in their order; the service takes the procedure codes, too. Null when the user cancelled
		///or was told why not.</summary>
		private DataTable ReadProcedures(out string asOfText) {
			asOfText="";
			string beforeInsurance="Exclude";
			switch(listBoxShowProcsBeforeIns.GetSelected<EnumShowProcsBeforeIns>()) {
				case EnumShowProcsBeforeIns.All:
					beforeInsurance="Include";
					break;
				case EnumShowProcsBeforeIns.Effectve:
					beforeInsurance="WithinEffectiveDates";
					break;
			}
			bool hasCodes=checkOnlyProcCodes.Checked || checkExcludeProcCodes.Checked;
			ReportAnswer reportAnswer=ReportRunL.Run("ProcsNotBilled",new ReportRunRequest {
				DateFrom=DateOnly.FromDateTime(_myReportDateFrom),
				DateTo=DateOnly.FromDateTime(_myReportDateTo),
				ClinicNums=ReportAnswerL.GetClinicNums(comboClinics),
				Options=ReportRunL.ToOptions(("IncludeMedical",checkMedical.Checked),("BeforeInsurance",beforeInsurance),("IncludeInProcess",checkShowProcsInProcess.Checked),
					("ProcCodes",hasCodes ? textProcedureCodes.Text : null),("ProcCodesAre",!hasCodes ? null : checkOnlyProcCodes.Checked ? "Only" : "Excluded"))
			});
			if(reportAnswer==null) {
				return null;
			}
			try {
				DataTable table=ReportAnswerL.ToDataTable(reportAnswer.GetTable("Procedures").Rows,
					("PatientName",x => ReportAnswerL.GetPatNumText(x,"-")+x.GetText("Patient")),
					("Stat",x => Lans.g("enumProcStat",x.GetYesNo("IsInProcess") ? ProcStatExt.InProcess : ProcStat.C.ToString())),
					("ProcDate",x => x.GetDate("Date")),
					("Descript",x => x.GetText("Descript")),
					("procFee",x => x.GetMoney("Fee")),
					("ProcNum",x => x.GetNum("ProcNum")),
					("ClinicNum",x => PrefC.HasClinicsEnabled ? x.GetNum("ClinicNum") : 0),
					("PatNum",x => x.GetNum("PatNum")));
				asOfText=reportAnswer.GetAsOfText();
				_dictAnswerRows=reportAnswer.GetTable("Procedures").Rows.GroupBy(x => x.GetNum("ProcNum")).ToDictionary(x => x.Key,x => x.First());//for New Claims
				return table;
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("ProcsNotBilled",ex);
				return null;
			}
		}

		//Only called in FillGrid().
		private bool TryRefreshReport() {
			if(PrefC.HasClinicsEnabled && comboClinics.ListClinicNumsSelected.Count==0) {
				comboClinics.IsAllSelected=true;
			}
			//not truly all clinics; just the ones user has permission for
			bool isByApi=ReportRuns.IsByApi("ProcsNotBilled");
			string asOfText="";
			DataTable tableNotBilled;
			if(isByApi) {
				tableNotBilled=ReadProcedures(out asOfText);
				if(tableNotBilled==null) {
					if(_myReport!=null) {
						return false;
					}
					tableNotBilled=new DataTable();//when the window opens: an empty list
				}
			}
			else {
				tableNotBilled=RpProcNotBilledIns.GetProcsNotBilled(ReportAnswerL.GetClinicNumsOfQuery(comboClinics),checkMedical.Checked,_myReportDateFrom,_myReportDateTo,
					listBoxShowProcsBeforeIns.GetSelected<EnumShowProcsBeforeIns>(),checkShowProcsInProcess.Checked);
			}
			string subtitleClinics="";
			if(PrefC.HasClinicsEnabled) {
				subtitleClinics=Lan.g(this,"Clinics: ")+comboClinics.GetStringSelectedClinics();
			}
			_myReport=new ReportComplex(true,false);
			_myReport.AsOfText=asOfText;
			_myReport.ReportName=Lan.g(this,"Procedures Not Billed to Insurance");
			_myReport.AddTitle("Title",Lan.g(this,"Procedures Not Billed to Insurance"));
			_myReport.AddSubTitle("Practice Name",PrefC.GetString(PrefName.PracticeTitle));
			if(_myReportDateFrom==_myReportDateTo) {
				_myReport.AddSubTitle("Report Dates",_myReportDateFrom.ToShortDateString());
			}
			else {
				_myReport.AddSubTitle("Report Dates",_myReportDateFrom.ToShortDateString()+" - "+_myReportDateTo.ToShortDateString());
			}
			if(PrefC.HasClinicsEnabled) {
				_myReport.AddSubTitle("Clinics",subtitleClinics);
			}
			List<string> listProcedureCodes=textProcedureCodes.Text.Split(",",StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).ToList();
			List<DataRow> listDataRows=tableNotBilled.Select().ToList();
			for(int i=0;i<listDataRows.Count && !isByApi;i++) { //Filters listDataRows for specific ProcCodes
				DataRow dataRow=listDataRows[i];	
				ProcedureCode procedureCode=ProcedureCodes.GetFirstOrDefault(x=>x.CodeNum==PIn.Long(dataRow["CodeNum"]
					.ToString()));
				if(!listProcedureCodes.Contains(procedureCode.ProcCode) && checkOnlyProcCodes.Checked) {
					tableNotBilled.Rows.Remove(dataRow); //ProcCodes listed in textProcedureCodes will only be shown
				}
				if(listProcedureCodes.Contains(procedureCode.ProcCode) && checkExcludeProcCodes.Checked) {
					tableNotBilled.Rows.Remove(dataRow); //ProcCodes listed in textProcedureCodes will be excluded
				}
			}
			QueryObject query=_myReport.AddQuery(tableNotBilled,DateTime.Today.ToShortDateString());
			query.AddColumn("Patient Name",_colWidthPatName,FieldValueType.String);
			query.AddColumn("Stat",_colWidthStat,FieldValueType.String);
			query.AddColumn("Procedure Date",_colWidthProcDate,FieldValueType.Date);
			query.GetColumnDetail("Procedure Date").StringFormat="d";
			query.AddColumn("Procedure Description",300,FieldValueType.String);
			query.AddColumn("Amount",_colWidthAmount,FieldValueType.Number);
			_myReport.AddPageNum();
			_myReport.SubmitQueries();
			return true;
		}
		
		///<summary>Takes the dates for the list. When they can't be used, says why and returns false; the list and its dates stay as they are.</summary>
		private bool ReadDates() {
			DateTime dateFrom=dateRangePicker.GetDateTimeFrom();
			DateTime dateTo=dateRangePicker.GetDateTimeTo();
			if(dateFrom.Year<=1880 || dateTo.Year<=1880) {
				MsgBox.Show(this,"Please enter a start date and an end date.");
				return false;
			}
			if(dateTo<dateFrom) {
				MsgBox.Show(this,"End date cannot be before start date.");
				return false;
			}
			_myReportDateFrom=dateFrom;
			_myReportDateTo=dateTo;
			return true;
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			if((checkExcludeProcCodes.Checked || checkOnlyProcCodes.Checked) && textProcedureCodes.Text.IsNullOrEmpty()) {
				MsgBox.Show(this,"Please enter the procedure codes you want to filter.");
				return;
			}//If procCodes are entered, check that one of the Only/Exclude textboxs are checked too.
			if((!checkExcludeProcCodes.Checked && !checkOnlyProcCodes.Checked) && !textProcedureCodes.Text.IsNullOrEmpty()) {
				MsgBox.Show(this,"At least one checkbox (Only or Exclude) must be checked.");
				return;
			}
			if(!ReadDates()) {
				return;
			}
			FillGrid();
		}
		
		private void butPrint_Click(object sender,EventArgs e) {
			using FormReportComplex FormR=new FormReportComplex(_myReport);
			FormR.ShowDialog();
		}
		
		private void butSelectAll_Click(object sender,EventArgs e) {
			gridMain.SetAll(true);
		}

		private void butNewClaims_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length==0) {//No selections made.
				MsgBox.Show(this,"Please select at least one procedure.");
				return;
			}
			if(!ClaimL.CheckClearinghouseDefaults()) {
				return;
			}
			//Ignore date lock for now, we just want to check the general permission for the button.
			if(!Security.IsAuthorized(EnumPermType.NewClaimsProcNotBilled,DateTime.Today)) {
				return;
			}
			bool? isRouted=IsNewClaimsRouted();
			if(isRouted==null) {
				return;
			}
			if(isRouted.Value) {
				NewClaims_Routed();
				return;
			}
			//Generate List and Table----------------------------------------------------------------------------------------------------------------------
			//List of all procedures being shown.
			//Pulls procedures based off of the PatNum, if the row was selected in gridMain and if it has been attached to a claim.
			List<ProcNotBilled> listNotBilledProcs=new List<ProcNotBilled>();
			List<long> listPatNums=new List<long>();
			Patient patOld=new Patient();
			bool isPatientGone=false;//no claim can be made for one
			List<Claim> listPatClaims=new List<Claim>();
			List<ClaimProc> listPatClaimProcs=new List<ClaimProc>();
			List<ClaimProc> listCurClaimProcs=new List<ClaimProc>();
			List<PatPlan> listPatPlans=null;
			List<InsSub> listInsSubs=null;
			List<InsPlan> listInsPlans=null;
			//find the date user is restricted by for this permission so it doesn't get called in a loop. General permission was already checked.
			DateTime dateRestricted=GroupPermissions.GetDateRestrictedForPermission(EnumPermType.NewClaimsProcNotBilled,
				Security.CurUser.GetGroups(true).Select(x => x.UserGroupNum).ToList());
			//Table rows need to be 1:1 with gridMain rows due to logic in ContrAccount.toolBarButIns_Click(...).
			DataTable table=new DataTable();
			//Required columns as mentioned by ContrAccount.toolBarButIns_Click().
			table.Columns.Add("ProcNum");
			table.Columns.Add("chargesDouble");
			table.Columns.Add("ProcNumLab");
			List<long> listProcNumsPastLockDate=new List<long>();
			bool isGoneSelected=false;
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {//Loop through every row in gridMain to construct datatable and listNotBilledProcs.
				//Table is passed to toolBarButIns_Click(...) and must contain data for every row in the grid.
				DataRow rowCur=(DataRow)gridMain.ListGridRows[i].Tag;
				long procNumCur=PIn.Long(rowCur["ProcNum"].ToString());
				Procedure procCur=Procedures.GetOneProc(procNumCur,false);
				if(procCur.ProcDate <= dateRestricted) {//current procedure is past or on the lock date. 
					listProcNumsPastLockDate.Add(procNumCur);
				}
				long patNumCur=procCur.PatNum;
				if(patOld.PatNum!=patNumCur) {//Procedures in gridMain are ordered by patient, so when the patient changes, we know previous patient is complete.
					listPatClaims=Claims.Refresh(patNumCur);
					listPatClaimProcs=ClaimProcs.Refresh(patNumCur);
					patOld=Patients.GetPat(procCur.PatNum);
					isPatientGone=patOld==null;
					patOld??=new Patient { PatNum=patNumCur };
					listPatPlans=PatPlans.Refresh(patNumCur);
					listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patNumCur));
					listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
				}
				listCurClaimProcs=ClaimProcs.GetForProc(listPatClaimProcs,procNumCur);
				bool hasPriClaim=false;
				bool hasSecClaim=false;
				bool hasTertiaryClaim=false;
				for(int j=0;j<listCurClaimProcs.Count;j++) {
					ClaimProc claimProcCur=listCurClaimProcs[j];
					if(claimProcCur.ClaimNum > 0 && claimProcCur.Status!=ClaimProcStatus.Preauth && claimProcCur.Status!=ClaimProcStatus.Estimate) {
						Claim claimCur=Claims.GetFromList(listPatClaims,claimProcCur.ClaimNum);
						switch(claimCur.ClaimType) {
							case "P":
								hasPriClaim=true;
								break;
							case "S":
								hasSecClaim=true;
								break;
							case "Other":
								int tertiaryOrdinal=PatPlans.GetOrdinal(PriSecMed.Tertiary,listPatPlans,listInsPlans,listInsSubs);
								if(listPatPlans.Exists(x => x.Ordinal==tertiaryOrdinal && x.InsSubNum==claimCur.InsSubNum)) {
									hasTertiaryClaim=true;
								}
								break;
						}
					}
				}
				bool isSelected=gridMain.SelectedIndices.Contains(i);
				if(isSelected && isPatientGone) {
					isGoneSelected=true;
					isSelected=false;
				}
				listNotBilledProcs.Add(new ProcNotBilled(patOld,procNumCur,i,isSelected,hasPriClaim,hasSecClaim,hasTertiaryClaim,procCur.ClinicNum,procCur.PlaceService));
				DataRow row=table.NewRow();
				row["ProcNum"]=procNumCur;
				#region Calculate chargesDouble
				double writeOffCapSum=listPatClaimProcs.Where(x => x.Status==ClaimProcStatus.CapComplete).Sum(y => y.WriteOff);
				row["chargesDouble"]=(procCur.ProcFeeTotal-writeOffCapSum).ToStringNetFx();
				row["ProcNumLab"]=procCur.ProcNumLab;
				#endregion Calculate chargesDouble
				table.Rows.Add(row);
				if(listPatNums.Contains(patNumCur)) {
					continue;
				}
				listPatNums.Add(patNumCur);
			}
			if(isGoneSelected) {
				MsgBox.Show(this,"No claim is made for a procedure whose patient no longer exists.");
				if(!listNotBilledProcs.Exists(x => x.IsRowSelected)) {
					return;
				}
			}
			List<List<ProcNotBilled>> listGroupedProcs=new List<List<ProcNotBilled>>();
			Patient patCur=null;
			List<Procedure> listPatientProcs=null;
			ProcNotBilled procNotBilled=new ProcNotBilled();//When automatically grouping,  this is used as the procedure to group by.
			long patNumOld=0;
			int claimCreatedCount=0;
			int patIndex=0;
			//The procedures show in the grid ordered by patient.  Also listPatNums contains unique patnums which are in the same order as the grid.
			while(patIndex < listPatNums.Count) {
				List<ProcNotBilled> listProcs=listNotBilledProcs.Where(x => x.Patient.PatNum==listPatNums[patIndex] && x.IsRowSelected && !x.IsAttached 
					&& !listProcNumsPastLockDate.Contains(x.ProcNum)).ToList();
				if(listProcs.Count==0) {
					patNumOld=listPatNums[patIndex];
					patIndex++;//No procedures were selected for this patient.
					continue;
				}
				else {
					//Maintain the same patient, in order to create one or more additional claims for the remaining procedures.
					//Currently will only happen for specific instances; 
					//--Canadian customers who are attempting to create a claim with over 7 procedures.
					//--When checkAutoGroupProcs is checked and when there are multiple procedure groupings by GroupKey status, ClinicNum, and placeService.
				}
				if(patNumOld!=listPatNums[patIndex]) {//The patient could repeat if we had to group the procedures for the patinet into multiple claims.
					patCur=Patients.GetPat(listPatNums[patIndex]);
					listPatPlans=PatPlans.Refresh(patCur.PatNum);
					listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patCur.PatNum));
					listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
					listPatientProcs=Procedures.Refresh(patCur.PatNum);
				}
				if(checkAutoGroupProcs.Checked) {//Automatically Group Procedures.
					procNotBilled=listProcs[0];
					//Update listProcs to reflect those that match the procNotBilled values.
					listProcs=listProcs.FindAll(x => x.HasPriClaim==procNotBilled.HasPriClaim && x.HasSecClaim==procNotBilled.HasSecClaim && x.HasTertiaryClaim==procNotBilled.HasTertiaryClaim);
					if(PrefC.HasClinicsEnabled) {//Group by clinic only if clinics enabled.
						listProcs=listProcs.FindAll(x => x.ClinicNum==procNotBilled.ClinicNum);
					}
					else if(!PrefC.GetBool(PrefName.EasyHidePublicHealth)) {//Group by Place of Service only if Public Health feature is enabled.
						listProcs=listProcs.FindAll(x => x.PlaceService==procNotBilled.PlaceService);
					}
				}
				GetUniqueDiagnosticCodes(listProcs,listPatientProcs,listPatPlans,listInsSubs,listInsPlans);
				if(listProcs.Count>7 && CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
					listProcs=listProcs.Take(7).ToList();//Returns first 7 items of the list.
				}
				listProcs.ForEach(x => x.IsAttached=true);//This way we can not attach procedures to multiple claims thanks to the logic above.
				if((!PrefC.GetBool(PrefName.EasyHidePublicHealth) && listProcs.Any(x => listProcs[0].PlaceService!=x.PlaceService))
					|| (PrefC.HasClinicsEnabled && listProcs.Any(x => listProcs[0].ClinicNum!=x.ClinicNum)))
				{
					//Regardless if we are automatically grouping or not,
					//if all procs in our list at this point do not share the same PlaceService or ClinicNum then claims will not be made (AccountModules.CreateClaim, by the same two settings).
				}
				else {//Basic validation passed.
					if(!listProcs[0].HasPriClaim //Medical claim.
						&& PatPlans.GetOrdinal(PriSecMed.Medical,listPatPlans,listInsPlans,listInsSubs)>0 //Has medical ins.
						&& PatPlans.GetOrdinal(PriSecMed.Primary,listPatPlans,listInsPlans,listInsSubs)==0 //Does not have primary dental ins.
						&& PatPlans.GetOrdinal(PriSecMed.Secondary,listPatPlans,listInsPlans,listInsSubs)==0) //Does not have secondary dental ins.
					{
						claimCreatedCount++;
					}
					else {//Not a medical claim.
						if(!listProcs[0].HasPriClaim&&PatPlans.GetOrdinal(PriSecMed.Primary,listPatPlans,listInsPlans,listInsSubs)>0) {//Primary claim.
							claimCreatedCount++;
						}
						if(!listProcs[0].HasSecClaim&&PatPlans.GetOrdinal(PriSecMed.Secondary,listPatPlans,listInsPlans,listInsSubs)>0) {//Secondary claim.
							claimCreatedCount++;
						}
						if(!listProcs[0].HasTertiaryClaim&&PatPlans.GetOrdinal(PriSecMed.Tertiary,listPatPlans,listInsPlans,listInsSubs)>0) {//Tertiary claim.
							claimCreatedCount++;
						}
					}
				}
				listGroupedProcs.Add(listProcs);
			}
			if(!ConfirmNewClaims(claimCreatedCount,listProcNumsPastLockDate.Count)) {
				return;
			}
			//Create Claims--------------------------------------------------------------------------------------------------------------------------------
			claimCreatedCount=0;
			patNumOld=0;
			string claimErrors="";
			int countNotRead=0;//claims without attachments that the provider chose, because these could not be read (SILENT-READS)
			List<string> listNamesNotRead=new List<string>();
			List<string> listAttachmentMessages=new List<string>();
			foreach(List<ProcNotBilled> listProcs in listGroupedProcs) { 
				patCur=listProcs[0].Patient;
				gridMain.SetAll(false);//Need to deslect all rows each time so that ContrAccount.toolBarButIns_Click(...) only uses pertinent rows.
				for(int j=0;j<listProcs.Count;j++) {
					gridMain.SetSelected(listProcs[j].RowIndex,true);//Select the pertinent rows so that they will be attached to the claim below.
				}
				int[] arraySelectedIndices=(int[])gridMain.SelectedIndices.Clone();
				CreateClaimDataWrapper createClaimDataWrapper=ClaimL.GetCreateClaimDataWrapper(patCur,Patients.GetFamily(patCur.PatNum)
					,ClaimL.GetCreateClaimItems(table,arraySelectedIndices),false);
				procNotBilled=checkAutoGroupProcs.Checked ? listProcs[0] : new ProcNotBilled();//the claims that this group has already, not those of the last one
				createClaimDataWrapper=ClaimL.CreateClaimFromWrapper(false,createClaimDataWrapper,procNotBilled.HasPriClaim,procNotBilled.HasSecClaim,procNotBilled.HasTertiaryClaim);
				string errorTitle=patCur.PatNum+" "+patCur.GetNameLFnoPref()+" - ";
				if(!string.IsNullOrEmpty(createClaimDataWrapper.ErrorMessage)) {
					claimErrors+=(patNumOld==patCur.PatNum ? "\t\t" : errorTitle)+createClaimDataWrapper.ErrorMessage+"\r\n";
					patNumOld=patCur.PatNum;//the next error of this patient stands under this one
				}
				claimCreatedCount+=createClaimDataWrapper.CountClaimsCreated;
				if(createClaimDataWrapper.CountClaimsAttachmentsNotRead>0) {
					countNotRead+=createClaimDataWrapper.CountClaimsAttachmentsNotRead;
					listNamesNotRead.Add(patCur.GetNameLF());
				}
				foreach(string message in createClaimDataWrapper.ListAttachmentMessages) {
					listAttachmentMessages.Add(patCur.GetNameLF()+": "+message);
				}
			}
			FillGrid();
			if(claimCreatedCount>0) {
				OnPostClaimCreation?.Invoke();
			}
			if(!string.IsNullOrEmpty(claimErrors)) {
				using MsgBoxCopyPaste form=new MsgBoxCopyPaste(claimErrors);
				form.ShowDialog();
			}
			string textAttachments=OpenPmsDentalBusiness.Eclaims.ProcedureAttachmentsClaim.GetBatchText(countNotRead,listNamesNotRead,listAttachmentMessages);
			if(textAttachments!="") {//one message for all the claims
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(textAttachments);
				msgBoxCopyPaste.ShowDialog();
			}
			MessageBox.Show(Lan.g(this,"Number of claims created")+": "+claimCreatedCount);
		}
		
		///<summary>The questions before claims are made. countLocked: the procedures of the list from before the lock date.</summary>
		private bool ConfirmNewClaims(int countClaims,int countLocked) {
			if(countClaims<=0 && countLocked>0) {//No claims can be created because of the lock date.
				MsgBox.Show(this,"No claims can be created because all procedure dates extend past the lock date for this report.\n" +
					"To set a new lock date for this report, go to Setup | Users and Security | Security | User Groups | Reports | Procedures Not Billed to Insurance, New Claims button.");
				return false;
			}
			if(countLocked>0 && !MsgBox.Show(this,MsgBoxButtons.OKCancel,POut.Int(countLocked)
				+" Claims will not be created because these procedure dates extend past the lock date for this report.\n" 
				+ "To set a new lock date for this report, go to Setup | Users and Security | Security | User Groups | Reports | Procedures Not Billed to Insurance, New Claims button.")) 
			{
				return false;
			}
			return MsgBox.Show(this,MsgBoxButtons.OKCancel,"Clicking OK will create up to "+POut.Int(countClaims)
				+" claims and cannot be undone, except by manually going to each account.  "
				+"Some claims may not be created if there are validation issues.\r\n"
				+"Click OK to continue, otherwise click Cancel.");
		}

		///<summary>Mimics ContrAccount.CreateClaim(...).  Removes items from listProcs until unique diagnosis code count is low enough.</summary>
		private void GetUniqueDiagnosticCodes(List<ProcNotBilled> listProcs,List<Procedure> listPatProcs,List <PatPlan> listPatPlans,
			List<InsSub> listInsSubs,List<InsPlan> listInsPlans)
		{
			List<Procedure> listProcedures=new List<Procedure>();
			for(int i=0;i<listProcs.Count;i++) {
				listProcedures.Add(Procedures.GetProcFromList(listPatProcs,listProcs[i].ProcNum));
			}
			//If they have medical insurance and no dental, make the claim type Medical.  This is to avoid the scenario of multiple med ins and no dental.
			bool isMedical=false;
			if(PatPlans.GetOrdinal(PriSecMed.Medical,listPatPlans,listInsPlans,listInsSubs)>0
				&& PatPlans.GetOrdinal(PriSecMed.Primary,listPatPlans,listInsPlans,listInsSubs)==0
				&& PatPlans.GetOrdinal(PriSecMed.Secondary,listPatPlans,listInsPlans,listInsSubs)==0)
			{
				isMedical=true;
			}
			while(!isMedical && Procedures.GetUniqueDiagnosticCodes(listProcedures,false).Count > 4) {//dental
				int index=listProcedures.Count-1;
				listProcedures.RemoveAt(index);
				listProcs.RemoveAt(index);
			}
			while(isMedical && Procedures.GetUniqueDiagnosticCodes(listProcedures,true).Count > 12) {//medical
				int index=listProcedures.Count-1;
				listProcedures.RemoveAt(index);
				listProcs.RemoveAt(index);
			}
		}

		private void menuItemGridGoToAccount_Click(object sender,EventArgs e) {
			//accessed by right clicking the history grid
			if(gridMain.SelectedIndices.Length!=1) {
				MsgBox.Show(this,"Please select exactly one item first.");
				return;
			}
			DataRow row=(DataRow)gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag;
			long patNum=PIn.Long(row["PatNum"].ToString());
			if(patNum==0) {
				MsgBox.Show(this,"Please select an item with a patient.");
				return;
			}
			if(Patients.GetPat(patNum)==null) {
				MsgBox.Show(this,"The patient no longer exists.");
				return;
			}
			System.Windows.Forms.Screen screen=System.Windows.Forms.Screen.FromHandle(this.Handle);
			if(screen.DeviceName==_screenParent.DeviceName) {//If on same screen as main OD
				this.WindowState=FormWindowState.Minimized;//Minimize
			}
			ODEvent.Fire(ODEventType.FormProcNotBilled_GoTo,patNum);		
		}

		private void FormRpProcNotBilledIns_FormClosing(object sender,FormClosingEventArgs e) {
			if(!PrefsL.TrySaveClosing(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				if(Prefs.UpdateBool(PrefName.ClaimProcsNotBilledToInsAutoGroup,checkAutoGroupProcs.Checked)) {
					DataValid.SetInvalid(InvalidType.Prefs);
				}
			},Text)) {
				e.Cancel=true;
				return;
			}
		}

		public delegate void OnPostClaimCreationHandler();

		private void checkOnly_Click(object sender,EventArgs e) {
			if(checkOnlyProcCodes.Checked) {
				checkExcludeProcCodes.Checked = false;
			}
		}

		private void checkExclude_Click(object sender,EventArgs e) {
			if(checkExcludeProcCodes.Checked) {
				checkOnlyProcCodes.Checked = false;
			}
		}
	}//end class FormRpProcNotBilledIns

	///<summary>Used so that we can easily select pertinent procedures for a specific patient when creating claims.</summary>
	internal class ProcNotBilled {
		public Patient Patient;
		public long ProcNum;
		public int RowIndex;
		public bool IsRowSelected;
		///<summary>Flag used to make sure we do not attach procedures to multiple claims.
		///Very important for Canadian customers when we need to make multiple claims.</summary>
		public bool IsAttached;
		public bool HasPriClaim;
		public bool HasSecClaim;
		public bool HasTertiaryClaim;
		public long ClinicNum;
		public PlaceOfService PlaceService;

		public ProcNotBilled() {
			HasPriClaim=false;
			HasSecClaim=false;
			HasTertiaryClaim=false;
		}

		public ProcNotBilled(Patient pat,long procNum,int rowIndex,bool isRowSelected,
			bool hasPriClaim,bool hasSecClaim,bool hasTertirayClaim,long clinicNum,PlaceOfService placeService)
		{
			Patient=pat;
			ProcNum=procNum;
			RowIndex=rowIndex;
			IsRowSelected=isRowSelected;
			IsAttached=false;
			HasPriClaim=hasPriClaim;
			HasSecClaim=hasSecClaim;
			HasTertiaryClaim=hasTertirayClaim;
			ClinicNum=clinicNum;
			PlaceService=placeService;
		}

	}
}