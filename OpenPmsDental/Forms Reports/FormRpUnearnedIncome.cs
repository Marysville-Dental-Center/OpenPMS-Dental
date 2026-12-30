using CodeBase;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	public partial class FormRpUnearnedIncome:FormODBase {


		public FormRpUnearnedIncome() {
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,dateLineItemFrom,dateLineItemTo);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
		}
		
		private void FormRpUnearnedIncome_Load(object sender,System.EventArgs e) {
			checkUnearnedAllocationShowProv.Checked=PrefC.GetBool(PrefName.AllowPrepayProvider);
			checkLineItemShowProv.Checked=PrefC.GetBool(PrefName.AllowPrepayProvider);
			checkUnearnedAllocationExcludeZero.Checked=true;
			FillClinics();
			FillProviders();
			FillUnearnedTypes();
			FillDates();
		}

		#region Fill Methods
		private void FillClinics() {
			if(PrefC.HasClinicsEnabled) {//fill clinic list
				List<Clinic> listClinics=Clinics.GetForUserod(Security.CurUser,true,Lan.g(this,"Unassigned"));
				foreach(Clinic clinCur in listClinics) {
					listUnearnedAllocationClins.Items.Add(clinCur.Abbr,clinCur);
					listNetUnearnedClins.Items.Add(clinCur.Abbr,clinCur);
					listLineItemClins.Items.Add(clinCur.Abbr,clinCur);
					listUnearnedAcctClins.Items.Add(clinCur.Abbr,clinCur);
					if(clinCur.ClinicNum == Clinics.ClinicNum) {
						listUnearnedAllocationClins.SetSelectedKey<Clinic>(clinCur.ClinicNum,x => x.ClinicNum);
						listNetUnearnedClins.SetSelectedKey<Clinic>(clinCur.ClinicNum,x => x.ClinicNum);
						listLineItemClins.SetSelectedKey<Clinic>(clinCur.ClinicNum,x => x.ClinicNum);
						listUnearnedAcctClins.SetSelectedKey<Clinic>(clinCur.ClinicNum,x => x.ClinicNum);;
					}
				}
				if(Clinics.ClinicNum==0) {
					checkUnearnedAllocationAllClins.Checked=true;
					checkNetUnearnedAllClins.Checked=true;
					checkLineItemAllClins.Checked=true;
					checkUnearnedAcctAllClins.Checked=true;
				}
			}
			else {//hide label,list,and check box if clinics are not enabled
				listUnearnedAllocationClins.Visible=false;
				labelUnearnedAllocationClins.Visible=false;
				checkUnearnedAllocationAllClins.Visible=false;
				listNetUnearnedClins.Visible=false;
				labelNetUnearnedClins.Visible=false;
				checkNetUnearnedAllClins.Visible=false;
				listLineItemClins.Visible=false;
				labelLineItemClins.Visible=false;
				checkLineItemAllClins.Visible=false;
				listUnearnedAcctClins.Visible=false;
				labelUnearnedAcctClins.Visible=false;
				checkUnearnedAcctAllClins.Visible=false;
			}
		}

		private void FillProviders() {
			List<Provider> listProvs = Providers.GetListReports();
			foreach(Provider provCur in listProvs) {
				listUnearnedAllocationProvs.Items.Add(provCur.Abbr,provCur);
				listNetUnearnedProvs.Items.Add(provCur.Abbr,provCur);
			}
			checkUnearnedAllocationAllProvs.Checked=true;
			checkNetUnearnedAllProvs.Checked=true;
		}

		private void FillUnearnedTypes() {
			List<Def> listDefs = Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true);
			foreach(Def defCur in listDefs) {
				listUnearnedAllocationTypes.Items.Add(defCur.ItemName,defCur);
				listNetUnearnedTypes.Items.Add(defCur.ItemName,defCur);
			}
			checkUnearnedAllocationAllTypes.Checked=true;
			checkNetUnearnedAllTypes.Checked=true;
		}

		private void FillDates() {
			DateTime dateThisFirst = new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
			dateLineItemFrom.SelectionStart=dateThisFirst.AddMonths(-1);
			dateLineItemTo.SelectionStart=dateThisFirst.AddDays(-1);
		}
		#endregion

		#region Unearned Allocation

		private void checkUnearnedAllocationAllProvs_CheckedChanged(object sender,EventArgs e) {
			if(checkUnearnedAllocationAllProvs.Checked) {
				listUnearnedAllocationProvs.SelectedIndices.Clear();
			}
		}

		private void checkUnearnedAllocationAllTypes_CheckedChanged(object sender,EventArgs e) {
			if(checkUnearnedAllocationAllTypes.Checked) {
				listUnearnedAllocationTypes.SelectedIndices.Clear();
			}
		}

		private void checkUnearnedAllocationAllClins_CheckedChanged(object sender,EventArgs e) {
			if(checkUnearnedAllocationAllClins.Checked) {
				listUnearnedAllocationClins.SelectedIndices.Clear();
			}
		}

		private void listUnearnedAllocationTypes_Click(object sender,EventArgs e) {
			if(listUnearnedAllocationTypes.SelectedIndices.Count>0) {
				checkUnearnedAllocationAllTypes.Checked=false;
			}
		}

		private void listUnearnedAllocationProvs_Click(object sender,EventArgs e) {
			if(listUnearnedAllocationProvs.SelectedIndices.Count>0) {
				checkUnearnedAllocationAllProvs.Checked=false;
			}
		}

		private void listUnearnedAllocationClins_Click(object sender,EventArgs e) {
			if(listUnearnedAllocationClins.SelectedIndices.Count>0) {
				checkUnearnedAllocationAllClins.Checked=false;
			}
		}

		private void butUnearnedAllocationOK_Click(object sender,EventArgs e) {
			if(PrefC.HasClinicsEnabled) {
				if(!checkUnearnedAllocationAllClins.Checked && listUnearnedAllocationClins.SelectedIndices.Count==0) {
					MsgBox.Show(this,"At least one clinic must be selected.");
					return;
				}
			}
			if(!checkUnearnedAllocationAllProvs.Checked && listUnearnedAllocationProvs.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one provider must be selected.");
				return;
			}
			if(!checkUnearnedAllocationAllTypes.Checked && listUnearnedAllocationTypes.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one unearned type must be selected.");
				return;
			}
			List<long> listClinicNums = listUnearnedAllocationClins.GetListSelected<Clinic>().Select(x => x.ClinicNum).ToList();
			if(checkUnearnedAllocationAllClins.Checked) {//All Clinics selected; add all visible or hidden unrestricted clinics to the list
				AddHiddenClinicNums(ref listClinicNums);
			}
			List<long> listProvNums = listUnearnedAllocationProvs.GetListSelected<Provider>().Select(x => x.ProvNum).ToList();
			List<long> listUnearnedTypeNums = listUnearnedAllocationTypes.GetListSelected<Def>().Select(x => x.DefNum).ToList();
			ReportComplex report = new ReportComplex(true,true);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("UnearnedIncome")) {
				reportAnswer=ReportRunL.Run("UnearnedIncome",new ReportRunRequest {
					ClinicNums=!PrefC.HasClinicsEnabled || checkUnearnedAllocationAllClins.Checked ? null : listClinicNums,
					ProvNums=checkUnearnedAllocationAllProvs.Checked ? null : listProvNums,
					Options=ReportRunL.ToOptions(("View","Allocation"),("UnearnedTypes",checkUnearnedAllocationAllTypes.Checked ? null : listUnearnedTypeNums),
						("ExcludeNetZeroFamilies",checkUnearnedAllocationExcludeZero.Checked),("ShowProvider",checkUnearnedAllocationShowProv.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				try {
					table=GetAllocationTable(reportAnswer,checkUnearnedAllocationShowProv.Checked);
				}
				catch(ApiException ex) {//an answer without a column
					ReportRunL.Tell("UnearnedIncome",ex);
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table = RpUnearnedIncome.GetUnearnedAllocationData(listClinicNums,listProvNums,listUnearnedTypeNums,
					checkUnearnedAllocationExcludeZero.Checked,checkUnearnedAllocationShowProv.Checked);
			}
			report.ReportName="Unearned Allocation Report";
			QueryObject query=report.AddQuery(table,"Unearned Allocation Report");
			query.AddColumn("Guarantor",150,FieldValueType.String);
			query.GetColumnDetail("Guarantor").Font=new Font(query.GetColumnDetail("Guarantor").Font,FontStyle.Bold);
			query.AddColumn("FamBal",100,FieldValueType.String);
			query.GetColumnDetail("FamBal").Font=new Font(query.GetColumnDetail("FamBal").Font,FontStyle.Bold);
			query.AddColumn("FamUnearned",100,FieldValueType.String);
			query.GetColumnDetail("FamUnearned").Font=new Font(query.GetColumnDetail("FamUnearned").Font,FontStyle.Bold);
			query.AddColumn("FamRemAmt",100,FieldValueType.String);
			query.GetColumnDetail("FamRemAmt").Font=new Font(query.GetColumnDetail("FamRemAmt").Font,FontStyle.Bold);
			if(checkUnearnedAllocationShowProv.Checked) {
				query.AddColumn("Prov",50,FieldValueType.String);
				query.GetColumnDetail("Prov").Font=new Font(query.GetColumnDetail("Prov").Font,FontStyle.Bold);
			}
			query.AddColumn("Patient",150,FieldValueType.String);
			query.AddColumn("Code",50,FieldValueType.String);
			query.AddColumn("Date",80,FieldValueType.String);
			query.AddColumn("Fee",100,FieldValueType.String);
			query.AddColumn("RemAmt",100,FieldValueType.String);
			report.AddTitle("Title","Unearned Allocation Report");
			report.AddSubTitle("Practice Title",PrefC.GetString(PrefName.PracticeTitle));
			if(checkUnearnedAllocationAllTypes.Checked) {
				report.AddSubTitle("UnearnedTypes","All Unearned Types");
			}
			else {
				string unearnedTypes = string.Join(", ",listUnearnedAllocationTypes.GetListSelected<Def>().Select(x => x.ItemName));
				report.AddSubTitle("UnearnedTypes",unearnedTypes);
			}
			if(checkUnearnedAllocationAllProvs.Checked) {
				report.AddSubTitle("Provs",Lan.g(this,"All Providers"));
			}
			else {
				string provNames = string.Join(", ",listUnearnedAllocationProvs.GetListSelected<Provider>().Select(x => x.Abbr));
				report.AddSubTitle("ProvNames",provNames);
			}
			if(PrefC.HasClinicsEnabled) {//show sub titles if clinics are enabled. 
				if(checkUnearnedAllocationAllClins.Checked) {
					report.AddSubTitle("Clinics",Lan.g(this,"All Clinics"));
				}
				else {
					string clinNames = string.Join(", ",listUnearnedAllocationClins.GetListSelected<Clinic>().Select(x => x.Abbr));
					report.AddSubTitle("Clinics",clinNames);
				}
			}
			report.AddPageNum();
			report.AddGridLines();
			if(!report.SubmitQueries()) {
				return;
			}
			//Display report
			using FormReportComplex FormRC = new FormReportComplex(report);
			FormRC.ShowDialog();
			DialogResult=DialogResult.OK;
		}

		#endregion

		#region Net Unearned Income
		private void checkNetUnearnedAllTypes_CheckedChanged(object sender,EventArgs e) {
			if(checkNetUnearnedAllTypes.Checked) {
				listNetUnearnedTypes.SelectedIndices.Clear();
			}
		}

		private void checkNetUnearnedAllProvs_CheckedChanged(object sender,EventArgs e) {
			if(checkNetUnearnedAllProvs.Checked) {
				listNetUnearnedProvs.SelectedIndices.Clear();
			}
		}

		private void checkNetUnearnedAllClins_CheckedChanged(object sender,EventArgs e) {
			if(checkNetUnearnedAllClins.Checked) {
				listNetUnearnedClins.SelectedIndices.Clear();
			}
		}

		private void listNetUnearnedTypes_Click(object sender,EventArgs e) {
			if(listNetUnearnedTypes.SelectedIndices.Count>0) {
				checkNetUnearnedAllTypes.Checked=false;
			}
		}

		private void listNetUnearnedProvs_Click(object sender,EventArgs e) {
			if(listNetUnearnedProvs.SelectedIndices.Count>0) {
				checkNetUnearnedAllProvs.Checked=false;
			}
		}

		private void listNetUnearnedClins_Click(object sender,EventArgs e) {
			if(listNetUnearnedClins.SelectedIndices.Count>0) {
				checkNetUnearnedAllClins.Checked=false;
			}
		}

		private void butNetUnearnedOK_Click(object sender,EventArgs e) {
			if(PrefC.HasClinicsEnabled) {
				if(!checkNetUnearnedAllClins.Checked && listNetUnearnedClins.SelectedIndices.Count==0) {
					MsgBox.Show(this,"At least one clinic must be selected.");
					return;
				}
			}
			if(!checkNetUnearnedAllProvs.Checked && listNetUnearnedProvs.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one provider must be selected.");
				return;
			}
			if(!checkNetUnearnedAllTypes.Checked && listNetUnearnedTypes.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one unearned type must be selected.");
				return;
			}
			List<long> listClinicNums = listNetUnearnedClins.GetListSelected<Clinic>().Select(x => x.ClinicNum).ToList();
			if(checkNetUnearnedAllClins.Checked) {//All Clinics selected; add all visible or hidden unrestricted clinics to the list
				AddHiddenClinicNums(ref listClinicNums);
			}
			List<long> listProvNums = listNetUnearnedProvs.GetListSelected<Provider>().Select(x => x.ProvNum).ToList();
			List<long> listUnearnedTypeNums = listNetUnearnedTypes.GetListSelected<Def>().Select(x => x.DefNum).ToList();
			ReportComplex report = new ReportComplex(true,false);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("UnearnedIncome")) {
				reportAnswer=ReportRunL.Run("UnearnedIncome",new ReportRunRequest {
					ClinicNums=!PrefC.HasClinicsEnabled || checkNetUnearnedAllClins.Checked ? null : listClinicNums,
					ProvNums=checkNetUnearnedAllProvs.Checked ? null : listProvNums,
					Options=ReportRunL.ToOptions(("View","Net"),("UnearnedTypes",checkNetUnearnedAllTypes.Checked ? null : listUnearnedTypeNums),
						("ExcludeNetZeroPatients",checkNetUnearnedExcludeZero.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table = RpUnearnedIncome.GetNetUnearnedData(listClinicNums,listProvNums,listUnearnedTypeNums,checkNetUnearnedExcludeZero.Checked);
			}
			report.ReportName="Net Unearned Income Report";
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Patients");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,"","",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,"",SplitByKind.None,1,true);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient",170,"Patient",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Guarantor",170,"GuarantorName",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Unearned Amt",100,"Amount",FieldValueType.Number);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Fam Bal",100,x => x.GetMoney("FamBalance").ToString("f"));
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("UnearnedIncome",ex);
				return;
			}
			report.AddTitle("Title","Net Unearned Income");
			report.AddSubTitle("Practice Title",PrefC.GetString(PrefName.PracticeTitle));
			if(checkNetUnearnedAllTypes.Checked) {
				report.AddSubTitle("UnearnedTypes","All Unearned Types");
			}
			else {
				string unearnedTypes = string.Join(", ",listNetUnearnedTypes.GetListSelected<Def>().Select(x => x.ItemName).ToList());
				report.AddSubTitle("UnearnedTypes",unearnedTypes);
			}
			if(checkNetUnearnedAllProvs.Checked) {
				report.AddSubTitle("Provs",Lan.g(this,"All Providers"));
			}
			else {
				string provNames = string.Join(", ",listNetUnearnedProvs.GetListSelected<Provider>().Select(x => x.Abbr).ToList());
				report.AddSubTitle("ProvNames",provNames);
			}
			if(PrefC.HasClinicsEnabled) {//show sub titles if clinics are enabled. 
				if(checkNetUnearnedAllClins.Checked) {
					report.AddSubTitle("Clinics",Lan.g(this,"All Clinics"));
				}
				else {
					string clinNames = string.Join(", ",listNetUnearnedClins.GetListSelected<Clinic>().Select(x => x.Abbr));
					report.AddSubTitle("Clinics",clinNames);
				}
			}
			report.AddPageNum();
			report.AddGridLines();
			if(!report.SubmitQueries()) {
				return;
			}
			//Display report
			using FormReportComplex FormRC = new FormReportComplex(report);
			FormRC.ShowDialog();
			DialogResult=DialogResult.OK;
		}
		#endregion

		#region Line Item Unearned Income
		private void checkLineItemAllClins_CheckedChanged(object sender,EventArgs e) {
			if(checkLineItemAllClins.Checked) {
				listLineItemClins.SelectedIndices.Clear();
			}
		}

		private void listLineItemClins_Click(object sender,EventArgs e) {
			if(listLineItemClins.SelectedIndices.Count>0) {
				checkLineItemAllClins.Checked=false;
			}
		}

		private void butLineItemOK_Click(object sender,EventArgs e) {
			if(dateLineItemTo.SelectionStart<dateLineItemFrom.SelectionStart) {
				MsgBox.Show(this,"End date cannot be before start date.");
				return;
			}
			if(PrefC.HasClinicsEnabled) {
				if(!checkLineItemAllClins.Checked && listLineItemClins.SelectedIndices.Count==0) {
					MsgBox.Show(this,"At least one clinic must be selected.");
					return;
				}
			}
			List<long> listClinicNums = new List<long>(); //stores clinicNums of the selected indices
			listClinicNums.AddRange(listLineItemClins.GetListSelected<Clinic>().Select(x => x.ClinicNum).ToList());//empty if "All" is checked.
			if(checkLineItemAllClins.Checked) {//All Clinics selected; add all visible or hidden unrestricted clinics to the list
				AddHiddenClinicNums(ref listClinicNums);
			}
			ReportComplex report = new ReportComplex(true,false);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("UnearnedIncome")) {
				reportAnswer=ReportRunL.Run("UnearnedIncome",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(dateLineItemFrom.SelectionStart),
					DateTo=DateOnly.FromDateTime(dateLineItemTo.SelectionStart),
					ClinicNums=!PrefC.HasClinicsEnabled || checkLineItemAllClins.Checked ? null : listClinicNums,
					Options=ReportRunL.ToOptions(("View","LineItems"),("ShowProvider",checkLineItemShowProv.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table = RpUnearnedIncome.GetLineItemUnearnedData(listClinicNums,dateLineItemFrom.SelectionStart,dateLineItemTo.SelectionStart,
					checkLineItemShowProv.Checked);
			}
			report.ReportName="Line Item Unearned Income Report";
			report.AddTitle("Title","Line Item Unearned Income Activity");
			report.AddSubTitle("Practice Title",PrefC.GetString(PrefName.PracticeTitle));
			string dateRange = dateLineItemFrom.SelectionStart.ToShortDateString()+" - "+dateLineItemTo.SelectionStart.ToShortDateString();
			report.AddSubTitle("Date",dateRange);			
			if(PrefC.HasClinicsEnabled) {//show sub titles if clinics are enabled. 
				if(checkLineItemAllClins.Checked) {
					report.AddSubTitle("Clinics",Lan.g(this,"All Clinics"));
				}
				else {
					string clinNames = string.Join(",",listLineItemClins.GetListSelected<Clinic>().Select(x => x.Abbr));
					report.AddSubTitle("Clinics",clinNames);
				}
			}
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("LineItems");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,"","",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,"",SplitByKind.None,1,true);
				if(PrefC.HasClinicsEnabled) {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",100,"Date",FieldValueType.Date);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient",180,"Patient",FieldValueType.String);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Type",120,x => Defs.GetName(DefCat.PaySplitUnearnedType,x.GetNum("UnearnedType")));
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Clinic",80,x => Clinics.GetAbbr(x.GetNum("ClinicNum")));
					if(checkLineItemShowProv.Checked) {
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Prov",50,x => Providers.GetAbbr(x.GetNum("ProvNum")));
					}
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Amount",100,"Amount",FieldValueType.Number);
				}
				else {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",100,"Date",FieldValueType.Date);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient",260,"Patient",FieldValueType.String);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Type",120,x => Defs.GetName(DefCat.PaySplitUnearnedType,x.GetNum("UnearnedType")));
					if(checkLineItemShowProv.Checked) {
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Prov",50,x => Providers.GetAbbr(x.GetNum("ProvNum")));
					}
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Amount",100,"Amount",FieldValueType.Number);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("UnearnedIncome",ex);
				return;
			}
			report.AddPageNum();
			report.AddGridLines();
			if(!report.SubmitQueries()) {
				return;
			}
			//Display report
			using FormReportComplex FormRC = new FormReportComplex(report);
			FormRC.ShowDialog();
			DialogResult=DialogResult.OK;
		}
		#endregion

		#region Unearned Accounts
		private void checkUnearnedAcctAllClins_CheckedChanged(object sender,EventArgs e) {
			if(checkUnearnedAcctAllClins.Checked) {
				listUnearnedAcctClins.SelectedIndices.Clear();
			}
		}

		private void listUnearnedAcctClins_Click(object sender,EventArgs e) {
			if(listUnearnedAcctClins.SelectedIndices.Count>0) {
				checkUnearnedAcctAllClins.Checked=false;
			}
		}

		private void butUnearnedAcctOk_Click(object sender,EventArgs e) {
			if(PrefC.HasClinicsEnabled) {
				if(!checkUnearnedAcctAllClins.Checked && listUnearnedAcctClins.SelectedIndices.Count==0) {
					MsgBox.Show(this,"At least one clinic must be selected.");
					return;
				}
			}
			List<long> listClinicNums = new List<long>(); //stores clinicNums of the selected indices
			listClinicNums.AddRange(listUnearnedAcctClins.GetListSelected<Clinic>().Select(x => x.ClinicNum).ToList());
			if(checkUnearnedAcctAllClins.Checked) {//All Clinics selected; add all visible or hidden unrestricted clinics to the list
				AddHiddenClinicNums(ref listClinicNums);
			}
			ReportComplex report = new ReportComplex(true,false);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("UnearnedIncome")) {
				reportAnswer=ReportRunL.Run("UnearnedIncome",new ReportRunRequest {
					ClinicNums=!PrefC.HasClinicsEnabled || checkUnearnedAcctAllClins.Checked ? null : listClinicNums,
					Options=ReportRunL.ToOptions(("View","Accounts"))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table = RpUnearnedIncome.GetUnearnedAccountData(listClinicNums);
			}
			report.ReportName="Unearned Accounts Report";
			report.AddTitle("Title","Unearned Accounts");
			report.AddSubTitle("Practice Title",PrefC.GetString(PrefName.PracticeTitle));
			if(PrefC.HasClinicsEnabled) {//show sub titles if clinics are enabled. 
				if(checkUnearnedAcctAllClins.Checked) {
					report.AddSubTitle("Clinics",Lan.g(this,"All Clinics"));
				}
				else {
					string clinNames = string.Join(",",listUnearnedAcctClins.GetListSelected<Clinic>().Select(x => x.Abbr));
					report.AddSubTitle("Clinics",clinNames);
				}
			}
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Accounts");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,"","",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,"",SplitByKind.None,1,true);
				if(PrefC.HasClinicsEnabled) {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Guarantor",280,"GuarantorName",FieldValueType.String);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Type",120,x => GetUnearnedTypeNames(x));
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Clinic",80,x => Clinics.GetAbbr(x.GetNum("ClinicNum")));
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Amount",100,"Amount",FieldValueType.Number);
				}
				else {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Guarantor",360,"GuarantorName",FieldValueType.String);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Type",120,x => GetUnearnedTypeNames(x));
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Amount",100,"Amount",FieldValueType.Number);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("UnearnedIncome",ex);
				return;
			}
			report.AddPageNum();
			report.AddGridLines();
			if(!report.SubmitQueries()) {
				return;
			}
			//Display report
			using FormReportComplex FormRC = new FormReportComplex(report);
			FormRC.ShowDialog();
			DialogResult=DialogResult.OK;
		}
		#endregion Unearned Accounts

		#region General Form Methods

		///<summary>RD-8: the names of a family's types, as the query writes them: "Prepayment,Retainer".</summary>
		private static string GetUnearnedTypeNames(ReportAnswerRow row) {
			return string.Join(",",row.GetNums("UnearnedTypes").Select(x => Defs.GetName(DefCat.PaySplitUnearnedType,x)).Where(x => x!="").Distinct().OrderBy(x => x,StringComparer.CurrentCultureIgnoreCase));
		}

		///<summary>RD-8: the table of GetUnearnedAllocationData from the answer: a family's rows (one, or one for each provider), and below them its procedures.</summary>
		private static DataTable GetAllocationTable(ReportAnswer reportAnswer,bool hasProvider) {
			DataTable table=new DataTable();
			string[] arrayColumnsFamily=hasProvider ? new[] { "Guar","FamBal","FamUnearned","FamRemAmt","Prov" } : new[] { "Guar","FamBal","FamUnearned","FamRemAmt" };
			foreach(string column in arrayColumnsFamily.Concat(new[] { "Patient","Code","Date","Fee","RemAmt" })) {
				table.Columns.Add(column);
			}
			ILookup<long,ReportAnswerRow> lookupProcedures=reportAnswer.GetTable("Procedures").Rows.ToLookup(x => x.GetNum("Guarantor"));
			foreach(IGrouping<long,ReportAnswerRow> groupFamily in reportAnswer.GetTable("Families").Rows.GroupBy(x => x.GetNum("Guarantor"))) {
				foreach(ReportAnswerRow rowFamily in groupFamily) {
					DataRow row=table.NewRow();
					row["Guar"]=rowFamily.GetText("GuarantorFullName");
					row["FamBal"]=rowFamily.GetMoney("FamBalance").ToString("f");
					row["FamUnearned"]=rowFamily.GetMoney("Amount").ToString("f");
					row["FamRemAmt"]=rowFamily.GetMoney("Remaining").ToString("f");
					if(hasProvider) {
						row["Prov"]=Providers.GetAbbr(rowFamily.GetNum("ProvNum"));
					}
					table.Rows.Add(row);
				}
				foreach(ReportAnswerRow rowProcedure in lookupProcedures[groupFamily.Key]) {
					DataRow row=table.NewRow();
					row["Patient"]=rowProcedure.GetText("PatientFullName");
					row["Code"]=rowProcedure.GetText("ProcCode");
					row["Date"]=rowProcedure.GetDate("Date").ToShortDateString();
					row["Fee"]=rowProcedure.GetMoney("Fee").ToString("f");
					row["RemAmt"]=rowProcedure.GetMoney("Remaining").ToString("f");
					table.Rows.Add(row);
				}
			}
			return table;
		}

		///<summary>If the "All" option is selected for a Clinics list, add hidden (but not restricted) clinics and those with unassigned clinics (0) to the report</summary>
		private void AddHiddenClinicNums(ref List<long> listClinicNums) {
			listClinicNums=listClinicNums.Union(Clinics.GetAllForUserod(Security.CurUser).Select(x => x.ClinicNum).Append(0)).ToList();
		}

		///<summary>tabControl event handler for selected tab.</summary>
		private void tabControlMain_SelectedIndexChanged(object sender,EventArgs e) {
			if(tabControlMain.SelectedIndex==1 && !ReportRuns.IsByApi("UnearnedIncome")) {//Unearned Allocation; by the API: its server can make it
				try {
					Version versionMySQL=new Version(MiscData.GetMySqlVersion());
					if(versionMySQL <= new Version("5.5.62")) {//highest version possible of MySQL 5.5
						MsgBox.Show(this,"This option has been disabled for MySQL 5.5. Call support for assistance in enabling this feature.");
						butUnearnedAllocationOK.Enabled=false;
					}
				}
				catch(Exception ex) {
					ex.DoNothing();//failed to get version, just proceed as if the version is OK
				}
			}
		}
		#endregion

	}
}