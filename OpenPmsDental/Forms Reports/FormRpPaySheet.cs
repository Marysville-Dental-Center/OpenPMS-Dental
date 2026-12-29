using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpPaySheet : FormODBase{
		private List<Clinic> _listClinics;
		private List<Provider> _listProviders;
		private List<Def> _listInsDefs;
		private List<Def> _listPayDefs;
		private List<Def> _listClaimPayGroupDefs;

		///<summary></summary>
		public FormRpPaySheet(){
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,date1,date2);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void FormPaymentSheet_Load(object sender, System.EventArgs e) {
			_listProviders=Providers.GetListReports();
			_listProviders.Insert(0,Providers.GetUnearnedProv());
			date1.SelectionStart=DateTime.Today;
			date2.SelectionStart=DateTime.Today;
			if(!Security.IsAuthorized(EnumPermType.ReportDailyAllProviders,true)) {
				//They either have permission or have a provider at this point.  If they don't have permission they must have a provider.
				_listProviders=_listProviders.FindAll(x => x.ProvNum==Security.CurUser.ProvNum && x.ProvNum!=0);
				Provider prov=_listProviders.FirstOrDefault();
				if(prov!=null) {
					_listProviders.AddRange(Providers.GetWhere(x => x.FName==prov.FName && x.LName==prov.LName && x.ProvNum!=prov.ProvNum));
				}
				checkAllProv.Checked=false;
				checkAllProv.Enabled=false;
			}
			listProv.Items.AddList(_listProviders,x => x.GetLongDesc());
			//If the user is not allowed to run the report for all providers, default the selection to the first in the list box.
			if(checkAllProv.Enabled==false && listProv.Items.Count > 0) {
				listProv.SetSelected(0);
			}
			if(!Security.IsAuthorized(EnumPermType.ReportDailyAllProviders,true) && listProv.Items.Count>0) {
				listProv.SetAll(true);
			}
			if(!PrefC.HasClinicsEnabled) {
				listClin.Visible=false;
				labelClin.Visible=false;
				checkAllClin.Visible=false;
			}
			else {
				_listClinics=Clinics.GetForUserod(Security.CurUser);
				if(!Security.CurUser.ClinicIsRestricted) {
					listClin.Items.Add(Lan.g(this,"Unassigned"));
					listClin.SetSelected(0);
				}
				for(int i=0;i<_listClinics.Count;i++) {
					listClin.Items.Add(_listClinics[i].Abbr);
					if(Clinics.ClinicNum==0) {
						listClin.SetSelected(listClin.Items.Count-1);
						checkAllClin.Checked=true;
					}
					if(_listClinics[i].ClinicNum==Clinics.ClinicNum) {
						listClin.SelectedIndices.Clear();
						listClin.SetSelected(listClin.Items.Count-1);
					}
				}
			}
			checkReportDisplayUnearnedTP.Checked=PrefC.GetBool(PrefName.ReportsDoShowHiddenTPPrepayments);
			_listPayDefs=Defs.GetDefsForCategory(DefCat.PaymentTypes,true);
			_listPayDefs.Add(new Def {
				ItemName="Income Transfer",
				DefNum=0,//Income Transfer's PayType is 0.
			});
			_listInsDefs=Defs.GetDefsForCategory(DefCat.InsurancePaymentType,isShort:true);
			_listClaimPayGroupDefs=Defs.GetDefsForCategory(DefCat.ClaimPaymentGroups,true);
			listPatientTypes.Items.AddList(_listPayDefs,x => x.ItemName);
			listPatientTypes.Visible=false;
			listInsuranceTypes.Items.AddList(_listInsDefs,x => x.ItemName);
			listInsuranceTypes.Visible=false;
			listClaimPayGroups.Items.AddList(_listClaimPayGroupDefs,x => x.ItemName);
			listClaimPayGroups.Visible=false;
			Plugins.HookAddCode(this,"FormPaymentSheet_Load_end");
		}

		private void checkAllProv_Click(object sender,EventArgs e) {
			if(checkAllProv.Checked) {
				listProv.ClearSelected();
			}
		}

		private void listProv_Click(object sender,EventArgs e) {
			if(listProv.SelectedIndices.Count>0) {
				checkAllProv.Checked=false;
			}
		}

		private void checkAllClin_Click(object sender,EventArgs e) {
			if(checkAllClin.Checked) {
				listClin.SetAll(true);
			}
			else {
				listClin.ClearSelected();
			}
		}

		private void listClin_Click(object sender,EventArgs e) {
			if(listClin.SelectedIndices.Count>0) {
				checkAllClin.Checked=false;
			}
		}

		private void checkAllClaimPayGroups_Click(object sender,EventArgs e) {
			if(checkAllClaimPayGroups.Checked) {
				listClaimPayGroups.Visible=false;
			}
			else {
				listClaimPayGroups.Visible=true;
			}
		}

		private void checkAllTypes_Click(object sender,EventArgs e) {
			if(checkPatientTypes.Checked){
				listPatientTypes.Visible=false;
			}
			else{
				listPatientTypes.Visible=true;
			}
		}

		private void checkIns_Click(object sender,EventArgs e) {
			if(checkInsuranceTypes.Checked) {
				listInsuranceTypes.Visible=false;
			}
			else {
				listInsuranceTypes.Visible=true;
			}
		}

		///<summary>Gets all payments from the DataTable that was passed in and checks if its payment source is 
		///considered an online payment. If it is then it will add that DataRow to the returning DataTable and 
		///remove the DataRow from the table that was passed in.</summary>
		private DataTable ModifyRowsForOnlinePayments(DataTable table) {
			DataTable dataTableOnlinePayments=table.Clone();
			List<long> listPayNums=table.Select().Select(x => PIn.Long(x["PayNum"].ToString())).ToList();
			HashSet<long> hashSetPayNumsOnline=Payments.GetPayments(listPayNums)//No Cache
				.FindAll(x => x.ProcessStatus.In(ProcessStat.OnlinePending,ProcessStat.OnlineProcessed)).Select(x => x.PayNum).ToHashSet();
			//In the order of the table: a type of payment is one group, and a fee stays after its payment.
			foreach(DataRow dataRow in table.Select().Where(x => hashSetPayNumsOnline.Contains(PIn.Long(x["PayNum"].ToString())))) {
				dataTableOnlinePayments.Rows.Add(dataRow.ItemArray);
				table.Rows.Remove(dataRow);
			}
			return dataTableOnlinePayments;
		}

		private void butOK_Click(object sender,System.EventArgs e) {
			if(!checkAllProv.Checked && listProv.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one provider must be selected.");
				return;
			}
			if(PrefC.HasClinicsEnabled && listClin.SelectedIndices.Count==0 && !checkAllClin.Checked) {
				MsgBox.Show(this,"At least one clinic must be selected.");
				return;
			}
			if(!checkPatientTypes.Checked && listPatientTypes.SelectedIndices.Count==0
				&& !checkInsuranceTypes.Checked && listInsuranceTypes.SelectedIndices.Count==0)
			{
				MsgBox.Show(this,"At least one payment type must be selected.");
				return;
			}
			if(checkInsuranceTypes.Checked || listInsuranceTypes.SelectedIndices.Count!=0) {
				if(!checkAllClaimPayGroups.Checked && listClaimPayGroups.SelectedIndices.Count==0) {
					MsgBox.Show(this,"At least one claim payment group must be selected when any insurance payment types are selected.");
					return;
				}
			}
			ReportComplex report=new ReportComplex(true,false);
			List<long> listProvNums=new List<long>();
			List<long> listClinicNums=new List<long>();
			List<long> listInsTypes=new List<long>();
			List<long> listPatTypes=new List<long>();
			List<long> listSelectedClaimPayGroupNums=new List<long>();
			if(checkAllProv.Checked) {
				listProvNums=_listProviders.Select(x => x.ProvNum).ToList();
			}
			else {
				listProvNums=listProv.SelectedIndices.Select(x => _listProviders[x].ProvNum).ToList();
			}
			if(PrefC.HasClinicsEnabled) {
				for(int i=0;i<listClin.SelectedIndices.Count;i++) {
					if(Security.CurUser.ClinicIsRestricted) {
						listClinicNums.Add(_listClinics[listClin.SelectedIndices[i]].ClinicNum);//we know that the list is a 1:1 to _listClinics
					}
					else {
						if(listClin.SelectedIndices[i]==0) {
							listClinicNums.Add(0);
						}
						else {
							listClinicNums.Add(_listClinics[listClin.SelectedIndices[i]-1].ClinicNum);//Minus 1 from the selected index
						}
					}
				}
				if(checkAllClin.Checked) {
					listClinicNums=Clinics.GetClinicNumsOfAll(Security.CurUser);//"All": every clinic, and what has none. Empty: no limit
				}
			}
			if(checkInsuranceTypes.Checked) {
				listInsTypes=_listInsDefs.Select(x => x.DefNum).ToList();
			}
			else {
				listInsTypes=listInsuranceTypes.SelectedIndices.Select(x => _listInsDefs[x].DefNum).ToList();
			}
			if(checkPatientTypes.Checked) {
				listPatTypes=_listPayDefs.Select(x => x.DefNum).ToList();
			}
			else {
				listPatTypes=listPatientTypes.SelectedIndices.Select(x => _listPayDefs[x].DefNum).ToList();
			}
			if(checkAllClaimPayGroups.Checked) {
				listSelectedClaimPayGroupNums=_listClaimPayGroupDefs.Select(x => x.DefNum).ToList();
			}
			else {
				listSelectedClaimPayGroupNums=listClaimPayGroups.SelectedIndices.Select(x => _listClaimPayGroupDefs[x].DefNum).ToList();
			}
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable tableIns=new DataTable();
			DataTable tablePat=new DataTable();
			DataTable tableOnlinePat=new DataTable();
			if(ReportRuns.IsByApi("Payments")) {
				reportAnswer=ReportRunL.Run("Payments",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(date1.SelectionStart),
					DateTo=DateOnly.FromDateTime(date2.SelectionStart),
					ProvNums=checkAllProv.Checked ? null : listProvNums,
					ClinicNums=!PrefC.HasClinicsEnabled || checkAllClin.Checked ? null : listClinicNums,
					Options=ReportRunL.ToOptions(
						("InsurancePaymentTypes",checkInsuranceTypes.Checked ? null : listInsTypes),
						("ClaimPaymentGroups",checkAllClaimPayGroups.Checked || listSelectedClaimPayGroupNums.Count==0 ? null : listSelectedClaimPayGroupNums),
						("PatientPaymentTypes",checkPatientTypes.Checked ? null : listPatTypes),
						("ByPatient",radioPatient.Checked),
						("ByProvider",checkShowProvSeparate.Checked),
						("IncludeUnearned",checkUnearned.Checked),
						("IncludeHiddenUnearned",checkReportDisplayUnearnedTP.Checked),
						("OnlineSeparately",checkShowOnlinePatientPaymentsSeparately.Checked),
						("MerchantFees",checkShowMerchantFees.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				if(listProvNums.Count!=0) {
					tableIns=RpPaySheet.GetInsTable(date1.SelectionStart,date2.SelectionStart,listProvNums,listClinicNums,listInsTypes,
						listSelectedClaimPayGroupNums,checkAllProv.Checked,checkAllClin.Checked,checkInsuranceTypes.Checked,radioPatient.Checked,
						checkAllClaimPayGroups.Checked,checkShowProvSeparate.Checked);
					RpPaySheet.AddAfterFeeColumn(tableIns);
				}
				tablePat=RpPaySheet.GetPatTable(date1.SelectionStart,date2.SelectionStart,listProvNums,listClinicNums,listPatTypes,
					checkAllProv.Checked,checkAllClin.Checked,checkPatientTypes.Checked,radioPatient.Checked,checkUnearned.Checked,checkShowProvSeparate.Checked,
					checkReportDisplayUnearnedTP.Checked);
				//With merchant fees shown, each payment with a fee gets its own fee row, so the fee is not put on a provider or clinic.
				if(checkShowMerchantFees.Checked) {
					RpPaySheet.AddMerchantFeeRows(tablePat,PrefC.HasClinicsEnabled);
				}
				RpPaySheet.AddAfterFeeColumn(tablePat);
				if(checkShowOnlinePatientPaymentsSeparately.Checked) {
					tableOnlinePat=ModifyRowsForOnlinePayments(tablePat);
				}
			}
			int lengthAmount=120;
			int lengthPatientName=270;
			if(checkShowMerchantFees.Checked) { //Need to borrow 100 pixels for the Merchant Fee column.
				lengthAmount-=25;
				lengthPatientName-=75;
			}
			string subtitleProvs="";
			string subtitleClinics="";
			if(checkAllProv.Checked) {
				subtitleProvs=Lan.g(this,"All Providers");
			}
			else {
				subtitleProvs+=string.Join(", ",listProv.SelectedIndices.Select(x => _listProviders[x].Abbr));
			}
			if(PrefC.HasClinicsEnabled) {
				if(checkAllClin.Checked && !Security.CurUser.ClinicIsRestricted) {
					subtitleClinics=Lan.g(this,"All Clinics (includes hidden)");
				}
				else {
					for(int i=0;i<listClin.SelectedIndices.Count;i++) {
						if(i>0) {
							subtitleClinics+=", ";
						}
						if(Security.CurUser.ClinicIsRestricted) {
							subtitleClinics+=_listClinics[listClin.SelectedIndices[i]].Abbr;
						}
						else {
							if(listClin.SelectedIndices[i]==0) {
								subtitleClinics+=Lan.g(this,"Unassigned");
							}
							else {
								subtitleClinics+=_listClinics[listClin.SelectedIndices[i]-1].Abbr;//Minus 1 from the selected index
							}
						}
					}
				}
			}
			Font font=new Font("Tahoma",9);
			Font fontBold=new Font("Tahoma",9,FontStyle.Bold);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.ReportName=Lan.g(this,"Daily Payments");
			report.AddTitle("Title",Lan.g(this,"Daily Payments"),fontTitle);
			report.AddSubTitle("PracTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Providers",subtitleProvs,fontSubTitle);
			if(PrefC.HasClinicsEnabled) {
				report.AddSubTitle("Clinics",subtitleClinics,fontSubTitle);
			}
			Dictionary<long,string> dictInsDefNames=new Dictionary<long,string>();
			Dictionary<long,string> dictPatDefNames=new Dictionary<long,string>();
			List<Def> listDefsInsPayTypes=Defs.GetDefsForCategory(DefCat.InsurancePaymentType);
			List<Def> listDefsPayTypes=Defs.GetDefsForCategory(DefCat.PaymentTypes);
			for(int i=0;i<listDefsInsPayTypes.Count;i++) {
				dictInsDefNames.Add(listDefsInsPayTypes[i].DefNum,Defs.GetNameWithHidden(listDefsInsPayTypes[i].DefNum));
			}
			for(int i=0;i<listDefsPayTypes.Count;i++) {
				dictPatDefNames.Add(listDefsPayTypes[i].DefNum,Defs.GetNameWithHidden(listDefsPayTypes[i].DefNum));
			}
			dictPatDefNames.Add(0,"Income Transfer");//Otherwise income transfers show up with a payment type of "Undefined"
			QueryObject queryObject=null;
			try {
				queryObject=AddPayments(report,reportAnswer,"InsurancePayments",tableIns,1,dictInsDefNames,150,90,font,fontBold,fontSubTitle)??queryObject;
				queryObject=AddPayments(report,reportAnswer,"PatientPayments",tablePat,2,dictPatDefNames,lengthPatientName,lengthAmount,font,fontBold,fontSubTitle)??queryObject;
				if(checkShowOnlinePatientPaymentsSeparately.Checked) {
					queryObject=AddPayments(report,reportAnswer,"OnlinePayments",tableOnlinePat,3,dictPatDefNames,lengthPatientName,lengthAmount,font,fontBold,fontSubTitle)??queryObject;
				}
				if(queryObject!=null) {	//If we have any query objects to report, summarize the totals of each of their amt columns combined to include at the end of the report.
					AddSum(queryObject,"Total All Payments:","amt",reportAnswer?.GetTotal("AllPayments"),new List<int> { 1,2,3 },fontBold,20);
					//With merchant fees shown, the fee total of the Patient Payment and Online Patient Payment groups, and all payments after fees.
					if(checkShowMerchantFees.Checked) {
						AddSum(queryObject,"Total All Merchant Fees:",RpPaySheet.COLUMN_MERCHANT_FEE,reportAnswer?.GetTotal("AllMerchantFees"),new List<int> { 2,3 },fontBold,4);
						AddSum(queryObject,"Total All Payments After Fees:",RpPaySheet.COLUMN_AFTER_FEE,reportAnswer?.GetTotal("AllPaymentsAfterFees"),new List<int> { 1,2,3 },fontBold,4);
					}
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("Payments",ex);
				return;
			}
			report.AddPageNum(font);
			report.AddGridLines();
			report.AddPageFooterText("PageFooter","*Part of a bulk check, which can be located by going to the listed patient's account",font,0,
				ContentAlignment.MiddleLeft);
			//Try and fill out export tables for each query object, which will display on the report.
			if(!report.SubmitQueries()) {
				return;
			}
			using FormReportComplex formReportComplex=new FormReportComplex(report);
			formReportComplex.ShowDialog();
			DialogResult=DialogResult.OK;
		}

		///<summary>One table of payments: that of the answer when there is one (its key is keyTable), else dataTable, whose columns stand in this order. Null, and nothing added, when it has no rows.</summary>
		private QueryObject AddPayments(ReportComplex report,ReportAnswer reportAnswer,string keyTable,DataTable dataTable,int queryGroup,Dictionary<long,string> dictDefNames,int lengthName,int lengthAmount,
			Font font,Font fontBold,Font fontSubTitle)
		{
			ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable(keyTable);
			if((reportAnswerTable?.Rows.Count??dataTable.Rows.Count)==0) {
				return null;
			}
			bool isInsurance=keyTable=="InsurancePayments";
			bool hasFees=!isInsurance && checkShowMerchantFees.Checked;//only patients' payments show them
			string title="Patient Payments";
			string textTotal="Total Patient Payments:";
			string textAfterFees="Total Patient Payments After Fees:";
			if(isInsurance) {
				title="Insurance Payments";
				textTotal="Total Insurance Payments:";
			}
			else if(keyTable=="OnlinePayments") {
				title="Online Patient Payments";
				textTotal="Total Online Patient Payments:";
				textAfterFees="Total Online Payments After Fees:";
			}
			QueryObject queryObject=reportAnswer==null ? report.AddQuery(dataTable,title,"PayType",SplitByKind.Definition,queryGroup,true,dictDefNames,fontSubTitle)
				: report.AddQuery(reportAnswerTable,title,SplitByKind.Definition,queryGroup,true,dictDefNames,fontSubTitle);
			void AddColumn(string heading,int width,string keyColumn,FieldValueType fieldValueType=FieldValueType.String) {
				if(reportAnswer==null) {
					queryObject.AddColumn(heading,width,fieldValueType,font);
				}
				else {
					queryObject.AddColumn(heading,width,keyColumn,fieldValueType,font);
				}
			}
			void AddColumnOfWords(string heading,int width,Func<ReportAnswerRow,string> funcGetText) {
				if(reportAnswer==null) {
					queryObject.AddColumn(heading,width,FieldValueType.String,font);
				}
				else {
					queryObject.AddColumn(heading,width,funcGetText,font);
				}
			}
			AddColumn("Date",90,"Date",FieldValueType.Date);
			queryObject.GetColumnDetail("Date").StringFormat="d";
			if(isInsurance) {
				AddColumn("Carrier",150,"Carrier");
				AddColumnOfWords("Patient Name",lengthName,x => x.GetNum("PatientCount")>1 ? x.GetText("Patient").TrimEnd()+"*" : x.GetText("Patient"));
			}
			else {
				AddColumn("Paying Patient",lengthName,"Patient");
			}
			AddColumnOfWords("Provider",90,x => string.Join(",",x.GetNums("ProvNums").Select(y => Providers.GetAbbr(y)).Distinct()));
			if(PrefC.HasClinicsEnabled) {
				AddColumnOfWords("Clinic",120,x => hasFees && x.GetYesNo("IsFee") ? "" : GetClinicText(x.GetNum("ClinicNum"),!isInsurance));
			}
			AddColumn("Check#",75,"CheckNum");
			//With merchant fees shown, the Merchant Fee column goes before the Amount column, in the query object and in the base table.
			if(hasFees) {
				if(reportAnswer==null) {
					RpPaySheet.AddMerchantFeeColumn(dataTable);
				}
				AddColumn(RpPaySheet.COLUMN_MERCHANT_FEE,100,"MerchantFee",FieldValueType.Number);
			}
			AddColumn("Amount",lengthAmount,"Amount",FieldValueType.Number);
			//Summarize the total amts to include at the end of this query object, placing the summarized value under the Amount column.
			AddSum(queryObject,textTotal,"amt",reportAnswerTable?.GetSum("Amount"),new List<int> { queryGroup },fontBold,20);
			if(hasFees) {
				AddSum(queryObject,"Total Merchant Fees:",RpPaySheet.COLUMN_MERCHANT_FEE,reportAnswerTable?.GetSum("MerchantFee"),new List<int> { queryGroup },fontBold,4);
				AddSum(queryObject,textAfterFees,RpPaySheet.COLUMN_AFTER_FEE,reportAnswerTable?.GetSum("AmountAfterFee"),new List<int> { queryGroup },fontBold,4);
			}
			return queryObject;
		}

		///<summary>value: of the answer; null adds up the column of these groups' tables.</summary>
		private static void AddSum(QueryObject queryObject,string text,string column,decimal? value,List<int> listQueryGroups,Font fontBold,int offSetY) {
			if(value==null) {
				queryObject.AddGroupSummaryField(text,"Amount",column,SummaryOperation.Sum,listQueryGroups,Color.Black,fontBold,0,offSetY);
			}
			else {
				queryObject.AddGroupSummaryField(text,"Amount",value.Value,Color.Black,fontBold,0,offSetY);
			}
		}

		///<summary>As the queries of RpPaySheet name it. "(hidden)" stands at the payments of patients only.</summary>
		private static string GetClinicText(long clinicNum,bool isHiddenShown) {
			Clinic clinic=clinicNum==0 ? null : Clinics.GetClinic(clinicNum);
			if(string.IsNullOrEmpty(clinic?.Abbr)) {
				return Lans.g("FormReportsMore","Unassigned");
			}
			return clinic.Abbr+(isHiddenShown && clinic.IsHidden ? "("+Lans.g("FormRpPaySheet","hidden")+")" : "");
		}

	}
}