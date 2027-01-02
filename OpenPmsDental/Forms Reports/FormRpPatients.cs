using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using System.IO;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormRpPatients:FormODBase {
		private FormUserQuery FormUserQuery2;
		private string SQLselect;
		private string SQLfrom;
		private string SQLwhereComparison;
		private string SQLwhereRelation;
		private string SQLgroup;
		private string sItem;//just used in local loops
		private List<string> _listPatFilter;
		private List<bool> UsingInsPlans;//this is outdated.
		private List<bool> UsingProcLogFirst;
		private List<bool> UsingProcLogLast;
		private List<bool> _usingProcFComplete;
		private List<bool> _usingProcLComplete;
		private List<bool> UsingRefDent;
		private List<bool> UsingRefPat;
		private List<bool> UsingRecall;
		private bool IsText;
		private bool IsDate;
		private bool IsDropDown;
		private bool NeedInsPlan=false;
		private bool NeedRefDent=false;
		private bool NeedRefPat=false;
		private bool NeedProcLogLast=false;
		private bool NeedProcLogFirst=false;
		private bool _needProcLogLComplete=false;
		private bool _needProcLogFComplete=false;
		private bool NeedRecall=false;
		private bool IsWhereRelation=false;
		private bool RefToSel;
		private bool RefFromSel;
		private List<FeeSched> _listFeeScheds;
		private List<Provider> _listProviders;
		private List<Def> _listBillingTypeDefs;
		private List<Def> _listRecallUnschedStatusDefs;
		///<summary>API-READS: the conditions of listPrerequisites, row by row, as the service asks for them.</summary>
		private readonly RawReportWhere _rawReportWhere=new RawReportWhere();
		///<summary>What was entered for each row of listPrerequisites.</summary>
		private readonly RawConditionInputs _rawConditionInputs=new RawConditionInputs();

		///<summary></summary>
		public FormRpPatients() {
			InitializeComponent();
			InitializeLayoutManager();
			_listPatFilter=new List<string>();
			UsingInsPlans=new List<bool>();
			UsingRefDent=new List<bool>();
			UsingRefPat=new List<bool>();
			UsingProcLogFirst=new List<bool>();
			UsingProcLogLast=new List<bool>();
			UsingRecall=new List<bool>();
			_usingProcFComplete=new List<bool>();
			_usingProcLComplete=new List<bool>();
			Fill();
			SQLselect="";
			SQLfrom="FROM "+GetSqlPatients()+" ";
			SQLwhereComparison="";
			SQLwhereRelation="";
			SQLgroup="";
			listConditions.SelectedIndex=0;
			IsText=false;
			IsDate=false;
			IsDropDown=false;
			TextValidAge.MinVal=0;
			TextValidAge.MaxVal=125;
			_listProviders=Providers.GetDeepCopy();
			_listFeeScheds=FeeScheds.GetDeepCopy();
			_listBillingTypeDefs=Defs.GetDefsForCategory(DefCat.BillingTypes);
			_listRecallUnschedStatusDefs=Defs.GetDefsForCategory(DefCat.RecallUnschedStatus);
			listBoxRefType.Items.AddEnums<ReferralType>();
			Lan.F(this);
		}

		#region Fill

		private void Fill() {
			FillPatFilterList();
			FillRefSelectList();
			FillPatientSelectList();
			FillFilterDropList();
		}

		private void FillPatFilterList() {
			_listPatFilter.Add("Address");
			_listPatFilter.Add("Address2");
			_listPatFilter.Add("Age");
			_listPatFilter.Add("ApptModNote");
			_listPatFilter.Add("BillingType");
			_listPatFilter.Add("Birthdate");
			_listPatFilter.Add("Birthday");//new, need to add functionality
			_listPatFilter.Add("City");
			_listPatFilter.Add("ChartNumber");
			_listPatFilter.Add("CreditType");
			_listPatFilter.Add("Email");
			_listPatFilter.Add("EstBalance");
			_listPatFilter.Add("AddrNote");
			_listPatFilter.Add("FamFinUrgNote");
			_listPatFilter.Add("FeeSched");
			_listPatFilter.Add("First Complete Proc");
			_listPatFilter.Add("First Visit Date");//new, need to add functionality  
			_listPatFilter.Add("FName");
			_listPatFilter.Add("Gender");
			_listPatFilter.Add("HmPhone");
			_listPatFilter.Add("Last Complete Proc");
			_listPatFilter.Add("Last Visit Date");//new, need to add functionality 
			_listPatFilter.Add("LName");
			_listPatFilter.Add("MedUrgNote");
			_listPatFilter.Add("MiddleI");
			//_listPatFilter.Add("NextAptNum");
			_listPatFilter.Add("PatNum");
			_listPatFilter.Add("PatStatus");
			_listPatFilter.Add("Position");
			_listPatFilter.Add("Preferred");
			//_listPatFilter.Add("Primary Carrier"); 
			_listPatFilter.Add("PriProv");
			//_listPatFilter.Add("PriRelationship"); 
			//_listPatFilter.Add("RecallInterval"); 
			_listPatFilter.Add("RecallStatus");
			_listPatFilter.Add("Referred From Provider");//new, need to add functionality
			_listPatFilter.Add("Referred From Patient");//new, need to add functionality 
			_listPatFilter.Add("Salutation");
			//_listPatFilter.Add("Secondary Carrier");
			_listPatFilter.Add("SecProv");
			_listPatFilter.Add("SchoolName");
			_listPatFilter.Add("SSN");
			_listPatFilter.Add("State");
			_listPatFilter.Add("StudentStatus");
			_listPatFilter.Add("WirelessPhone");
			_listPatFilter.Add("WkPhone");
			_listPatFilter.Add("Zip");
		}

		private void FillPatientSelectList() {
			listPatientSelect.Items.Clear();
			listPatientSelect.Items.Add("PatNum");
			listPatientSelect.Items.Add("LName");
			listPatientSelect.Items.Add("FName");
			listPatientSelect.Items.Add("MiddleI");
			listPatientSelect.Items.Add("Preferred");
			listPatientSelect.Items.Add("Salutation");
			listPatientSelect.Items.Add("Address");
			listPatientSelect.Items.Add("Address2");
			listPatientSelect.Items.Add("City");
			listPatientSelect.Items.Add("State");
			listPatientSelect.Items.Add("Zip");
			listPatientSelect.Items.Add("HmPhone");
			listPatientSelect.Items.Add("WkPhone");
			listPatientSelect.Items.Add("WirelessPhone");
			if(RawReportFields.IsOffered("Birthdate")) {//PII-MASK
				listPatientSelect.Items.Add("Birthdate");
			}
			listPatientSelect.Items.Add("Email");
			if(RawReportFields.IsOffered("SSN")) {//PII-MASK
				listPatientSelect.Items.Add("SSN");
			}
			listPatientSelect.Items.Add("Gender");
			listPatientSelect.Items.Add("PatStatus");
			listPatientSelect.Items.Add("Position");
			listPatientSelect.Items.Add("CreditType");
			listPatientSelect.Items.Add("BillingType");
			listPatientSelect.Items.Add("ChartNumber");
			listPatientSelect.Items.Add("PriProv");
			listPatientSelect.Items.Add("SecProv");
			listPatientSelect.Items.Add("FeeSched");
			listPatientSelect.Items.Add("ApptModNote");
			listPatientSelect.Items.Add("AddrNote");
			listPatientSelect.Items.Add("EstBalance");
			listPatientSelect.Items.Add("FamFinUrgNote");
			listPatientSelect.Items.Add("Guarantor");
			listPatientSelect.Items.Add("ImageFolder");
			listPatientSelect.Items.Add("MedUrgNote");
			//listPatientSelect.Items.Add("NextAptNum"); 
			//listPatientSelect.Items.Add("PriPlanNum");//Primary Carrier?
			//listPatientSelect.Items.Add("PriRelationship");// ?
			//listPatientSelect.Items.Add("SecPlanNum");//Secondary Carrier? 
			//listPatientSelect.Items.Add("SecRelationship");// ?
			//listPatientSelect.Items.Add("RecallInterval")); 
			listPatientSelect.Items.Add("RecallStatus");
			listPatientSelect.Items.Add("SchoolName");
			listPatientSelect.Items.Add("StudentStatus");
			listPatientSelect.Items.Add("MedicaidID");
			listPatientSelect.Items.Add("Bal_0_30");
			listPatientSelect.Items.Add("Bal_31_60");
			listPatientSelect.Items.Add("Bal_61_90");
			listPatientSelect.Items.Add("BalOver90");
			listPatientSelect.Items.Add("InsEst");
			//listPatientSelect.Items.Add("PrimaryTeeth");
			listPatientSelect.Items.Add("BalTotal");
			listPatientSelect.Items.Add("EmployerNum");
			//EmploymentNote
			//listPatientSelect.Items.Add("Race"); //This column is depricated.
			listPatientSelect.Items.Add("County");
			//listPatientSelect.Items.Add("GradeSchool");
			listPatientSelect.Items.Add("GradeLevel");
			listPatientSelect.Items.Add("Urgency");
			listPatientSelect.Items.Add("DateFirstVisit");
			//listPatientSelect.Items.Add("PriPending");
			//listPatientSelect.Items.Add("SecPending");
			listPatientSelect.Items.Add("ClinicNum");
			listPatientSelect.Items.Add("HasIns");
			listPatientSelect.Items.Add("TrophyFolder");
			//listPatientSelect.Items.Add("PlannedIsDone");
			//listPatientSelect.Items.Add("PreMed");
			listPatientSelect.Items.Add("Ward");
			//listPatientSelect.Items.Add("PreferConfirmMethod");
			//listPatientSelect.Items.Add("PreferContactMethod");
			//listPatientSelect.Items.Add("PreferRecallMethod");
			//listPatientSelect.Items.Add("SchedBeforeTime");
			//listPatientSelect.Items.Add("SchedAfterTime");
			//listPatientSelect.Items.Add("SchedDayOfWeek");
			//listPatientSelect.Items.Add("Language");
			listPatientSelect.Items.Add("AdmitDate");
			listPatientSelect.Items.Add("Title");
			listPatientSelect.Items.Add("PayPlanDue");
			listPatientSelect.Items.Add("SiteNum");
			listPatientSelect.Items.Add("DateTStamp");
			listPatientSelect.Items.Add("ResponsParty");
			//listPatientSelect.Items.Add("CanadianEligibilityCode");
			//listPatientSelect.Items.Add("AskToArriveEarly");
			listPatientSelect.Items.Add("First Complete Proc"); // new, need to add functionality*
			listPatientSelect.Items.Add("Last Complete Proc"); // new, need to add functionality*
			SQLselect="";
		}

		private void FillRefSelectList() {
			listReferredToSelect.Items.Clear();
			listReferredToSelect.Items.Add("LName");
			listReferredToSelect.Items.Add("FName");
			listReferredToSelect.Items.Add("MName");
			listReferredToSelect.Items.Add("Title");
			listReferredToSelect.Items.Add("Address");
			listReferredToSelect.Items.Add("Address2");
			listReferredToSelect.Items.Add("City");
			listReferredToSelect.Items.Add("ST");
			listReferredToSelect.Items.Add("Zip");
			listReferredToSelect.Items.Add("Telephone");
			listReferredToSelect.Items.Add("Phone2");
			listReferredToSelect.Items.Add("Email");
			listReferredToSelect.Items.Add("IsHidden");
			listReferredToSelect.Items.Add("NotPerson");
			listReferredToSelect.Items.Add("PatNum");
			listReferredToSelect.Items.Add("ReferralNum");
			listReferredToSelect.Items.Add("Specialty");
			if(RawReportFields.IsOffered("SSN")) {//PII-MASK
				listReferredToSelect.Items.Add("SSN");
			}
			listReferredToSelect.Items.Add("UsingTIN");
			listReferredToSelect.Items.Add("Note");
			SQLselect="";
		}

		private void FillFilterDropList() {
			for(int i = 0;i<_listPatFilter.Count;i++) {
				if(RawReportFields.IsOffered(_listPatFilter[i])) {//PII-MASK
					DropListFilter.Items.Add(_listPatFilter[i]);
				}
			}
		}

		private void FillSQLbox() {
			if(ReportRuns.IsByApi("PatientsRaw")) {//no query is made then: the columns and the conditions that were chosen
				TextSQL.Text=Lan.g(this,"Columns:")+" "+string.Join(", ",GetFieldsSelected(listPatientSelect).Concat(GetFieldsSelected(listReferredToSelect).Select(x => x+"_1")))
					+"\r\n"+Lan.g(this,"Conditions:")+" "+string.Join(" ",listPrerequisites.Items.GetAll<string>());
				return;
			}
			TextSQL.Text=SQLselect+SQLfrom+SQLwhereRelation+SQLwhereComparison+SQLgroup;
		}

		#endregion

		#region CreateSQL    

		private void CreateSQL() {
			GetTablesNeeded();
			CreateSQLselect();
			CreateSQLfrom();
			CreateSQLwhereRelation();
			CreateSQLwhereComparison();
			CreateSQLgroup();
			FillSQLbox();
		}

		private void GetTablesNeeded() {
			IsWhereRelation=false;
			NeedInsPlan=false;
			NeedRefDent=false;
			NeedRefPat=false;
			NeedProcLogFirst=false;
			NeedProcLogLast=false;
			_needProcLogFComplete=false;
			_needProcLogLComplete=false;
			NeedRecall=false;
			for(int i = 0;i<UsingInsPlans.Count;i++) {
				if(UsingInsPlans[i]) {
					NeedInsPlan=true;
					IsWhereRelation=true;
				}
				else if(UsingRefDent[i]) {
					NeedRefDent=true;
					IsWhereRelation=true;
				}
				else if(UsingRefPat[i]) {
					NeedRefPat=true;
					IsWhereRelation=true;
				}
				else if(UsingProcLogFirst[i]) {
					NeedProcLogFirst=true;
					IsWhereRelation=true;
				}
				else if(UsingProcLogLast[i]) {
					NeedProcLogLast=true;
					IsWhereRelation=true;
				}
				else if(UsingRecall[i]) {
					NeedRecall=true;
					IsWhereRelation=true;
				}
				else if(_usingProcFComplete[i]) {
					_needProcLogFComplete=true;
				}
				else if(_usingProcLComplete[i]) {
					_needProcLogLComplete=true;
				}
			}
			for(int i = 0;i<listPatientSelect.SelectedIndices.Count;i++) {
				if((string)listPatientSelect.Items.GetObjectAt(listPatientSelect.SelectedIndices[i])=="RecallStatus") {
					NeedRecall=true;
					IsWhereRelation=true;
					break;
				}
			}
		}

		private void CreateSQLselect() {
			bool PatSel=false;
			RefToSel=false;
			RefFromSel=false;
			SQLselect="";
			butOK.Enabled=false;
			string field;
			if(listPatientSelect.SelectedIndices.Count>0) {
				PatSel=true;
				SQLselect="SELECT ";
				for(int i = 0;i<listPatientSelect.SelectedIndices.Count;i++) {
					field=(string)listPatientSelect.Items.GetObjectAt(listPatientSelect.SelectedIndices[i]);
					if(i>0) {
						SQLselect+=",";
					}
					if (field.Contains("st Complete Proc")) { // check for both firST and laST versions
						bool isFirst=field.StartsWith("F");
						SQLselect+=RawReportConditions.GetSqlCompleted(isFirst)+" AS "+(isFirst ? "'First Complete Proc Date'" : "'Last Complete Proc Date'");
					}
					else if(field=="RecallStatus") {
						SQLselect+=$"recall.{field}";
					}
					else {
						SQLselect+=$"patient.{field}";
					}
				}
				SQLselect+=" ";
				butOK.Enabled=true;
			}
			if(listReferredToSelect.SelectedIndices.Count>0) {
				RefToSel=true;
				if(PatSel==false) {
					SQLselect="SELECT ";
				}
				else {
					SQLselect+=",";
				}
				for(int i = 0;i<listReferredToSelect.SelectedIndices.Count;i++) {
					field=(string)listReferredToSelect.Items.GetObjectAt(listReferredToSelect.SelectedIndices[i]);
					if(i>0) {
						SQLselect+=",";
					}
					SQLselect+="referral."+field+" "+field+"_1";
				}
				SQLselect+=" ";
				butOK.Enabled=true;
			}
		}

		///<summary>The patients of the report: for a user who is limited to clinics those of their clinics and those without one, whatever conditions follow.</summary>
		private static string GetSqlPatients() {
			string andClinics=Clinics.GetAndInClinics("patient.ClinicNum",Clinics.GetClinicNumsOfAll(Security.CurUser));
			if(andClinics=="") {
				return "patient";
			}
			return "(SELECT patient.* FROM patient WHERE TRUE"+andClinics+") patient";
		}

		private void CreateSQLfrom() {
			SQLfrom="FROM "+GetSqlPatients();
			if(RefToSel || RefFromSel || NeedRefPat || NeedRefDent) {
				SQLfrom+=",referral,refattach";
			}
			if(NeedRecall) {
				SQLfrom+=",recall";
			}
			if(NeedInsPlan) {
				SQLfrom+=",insplan";
			}
			if(NeedProcLogFirst || NeedProcLogLast) {
				SQLfrom+=",procedurelog";
			}
			SQLfrom+=" ";
		}

		private void CreateSQLwhereRelation() {
			List<string> listWhereClauses=new List<string>();
			if(RefToSel || RefFromSel || NeedRefPat || NeedRefDent) {
				listWhereClauses.Add("patient.patnum=refattach.patnum");
				listWhereClauses.Add("referral.referralnum=refattach.referralnum");
				if(!listBoxRefType.GetListSelected<ReferralType>().IsNullOrEmpty()) {
					listWhereClauses.Add("refattach.RefType IN ("+String.Join(",",listBoxRefType.GetListSelected<ReferralType>().Select(x => POut.Int((int)x))) + ") ");
				}
			}
			if(NeedInsPlan) {
				listWhereClauses.Add("(patient.priplannum=insplan.plannum OR patient.secplannum=insplan.plannum)");
			}
			if(NeedProcLogFirst || NeedProcLogLast) {
				listWhereClauses.Add("procedurelog.patnum=patient.patnum");
				listWhereClauses.Add("procedurelog.procstatus!="+POut.Enum<ProcStat>(ProcStat.D));
				listWhereClauses.Add(RawReportConditions.SQL_HAS_PROCDATE);
			}
			if(NeedRecall) {
				listWhereClauses.Add("recall.PatNum=patient.PatNum");
			}
			if(!IsWhereRelation && !RefToSel && !RefFromSel) {
				SQLwhereRelation="";
			}
			else {
				SQLwhereRelation="WHERE "+string.Join(" AND ",listWhereClauses)+" ";
			}
		}

		private void CreateSQLwhereComparison() {
			//The conditions on the first and last visit are in the list too, so that users can delete them. They are for CreateSQLgroup().
			string where=RawReportConditions.GetWhere(listPrerequisites.Items.GetAll<string>());
			SQLwhereComparison=where=="" ? "" : (SQLwhereRelation=="" ? "WHERE " : "AND ")+where;
		}

		private void CreateSQLgroup() {
			if(!NeedProcLogLast && !NeedProcLogFirst) {
				SQLgroup="";
				return;
			}
			//The procedures only tell the first and last visit. A row for each patient, recall and referral stays, as without these conditions.
			SQLgroup=" GROUP BY procedurelog.patnum";
			if(NeedRecall) {
				SQLgroup+=",recall.RecallNum";
			}
			if(RefToSel || RefFromSel || NeedRefPat || NeedRefDent) {
				SQLgroup+=",refattach.RefAttachNum";
			}
			SQLgroup+=" HAVING "+RawReportConditions.GetHaving(listPrerequisites.Items.GetAll<string>());
		}

		#endregion

		#region SetConditions

		private void SetListBoxConditions() {
			listBoxColumns.Visible=true;
			TextDate.Visible=false;
			TextBox.Visible=false;
			TextValidAge.Visible=false;
			IsDropDown=true;
			IsDate=false;
			IsText=false;
			listConditions.Enabled=true;
			listBoxColumns.SelectedIndex=-1;
			butAddFilter.Enabled=false;
			labelHelp.Visible=false;
		}

		private void SetTextBoxConditions() {
			TextBox.Clear();
			listConditions.Enabled=true;
			TextBox.Visible=true;
			TextDate.Visible=false;
			listBoxColumns.Visible=false;
			TextValidAge.Visible=false;
			TextBox.Select();
			IsText=true;
			IsDate=false;
			IsDropDown=false;
			butAddFilter.Enabled=true;
			labelHelp.Visible=false;
		}

		private void SetDateConditions() {
			TextDate.Visible=true;
			TextBox.Visible=false;
			listBoxColumns.Visible=false;
			TextValidAge.Visible=false;
			IsDate=true;
			IsText=false;
			IsDropDown=false;
			TextDate.Clear();
			TextDate.Select();
			listConditions.Enabled=true;
			butAddFilter.Enabled=true;
			labelHelp.Visible=true;
		}

		#endregion

		#region Selected Index Changes

		private void DropListFilter_SelectedIndexChanged(object sender,System.EventArgs e) {
			if(DropListFilter.SelectedItem==null) {
				return;
			}
			switch(DropListFilter.SelectedItem.ToString()) {
				case "Address":
				case "Address2":
				case "ApptModNote":
				case "ChartNumber":
				case "City":
				case "CreditType":
				case "Email":
				case "EstBalance":
				case "AddrNote":
				case "FamFinUrgNote":
				case "FName":
				case "HmPhone":
				case "LName":
				case "MedUrgNote":
				case "MiddleI":
				case "NextAptNum":
				case "PatNum":
				case "Preferred":
				//case "RecallInterval":
				case "Salutation":
				case "SchoolName":
				case "State":
				case "StudentStatus":
				case "WirelessPhone":
				case "WkPhone":
				case "Zip":
					SetTextBoxConditions();
					break;
				case "SSN":
					SetTextBoxConditions();
					labelHelp.Visible=true;
					labelHelp.Text="Type in SSN as 123456789";
					break;
				case "Primary Carrier":
				case "Secondary Carrier":
					SetTextBoxConditions();
					labelHelp.Visible=true;
					labelHelp.Text="Type in Name of Insurance Company";
					break;
				case "Referred From Provider":
					labelHelp.Visible=true;
					SetTextBoxConditions();
					labelHelp.Text="Type in last name of provider";
					break;
				case "Referred From Patient":
					SetTextBoxConditions();
					labelHelp.Visible=true;
					labelHelp.Text="Type in last name of patient";
					break;
				case "Age":
					TextValidAge.Clear();
					listConditions.Enabled=true;
					TextBox.Visible=false;
					TextDate.Visible=false;
					listBoxColumns.Visible=false;
					TextValidAge.Visible=true;
					TextValidAge.Select();
					IsText=false;
					IsDate=false;
					IsDropDown=false;
					butAddFilter.Enabled=true;
					labelHelp.Text="Please Input a number";
					break;
				case "Birthdate":
				case "Last Visit Date":
				case "First Visit Date":
					SetDateConditions();
					labelHelp.Text="Type Date as mm/dd/yyyy";
					break;
				case "Birthday":
					SetDateConditions();
					labelHelp.Text="Type Date as mm/dd";
					break;
				case "PatStatus":
					SetListBoxConditions();
					listBoxColumns.Items.Clear();
					listBoxColumns.Items.AddEnums<PatientStatus>();
					break;
				case "Gender":
					SetListBoxConditions();
					listBoxColumns.Items.Clear();
					listBoxColumns.Items.AddEnums<PatientGender>();
					break;
				case "Position":
					SetListBoxConditions();
					listConditions.SelectedIndex=1;
					listConditions.Enabled=false;
					listBoxColumns.Items.Clear();
					listBoxColumns.Items.AddEnums<PatientPosition>();
					break;
				case "FeeSched":
					SetListBoxConditions();
					listBoxColumns.Items.Clear();
					for(int i = 0;i<_listFeeScheds.Count;i++) {
						sItem=_listFeeScheds[i].Description;
						if(_listFeeScheds[i].IsHidden) {
							sItem+="(hidden)";
						}
						listBoxColumns.Items.Add(sItem);
					}
					break;
				case "BillingType":
					SetListBoxConditions();
					listBoxColumns.Items.Clear();
					for(int i = 0;i<_listBillingTypeDefs.Count;i++) {
						sItem=_listBillingTypeDefs[i].ItemName.ToString();
						if(_listBillingTypeDefs[i].IsHidden) {
							sItem+="(hidden)";
						}
						listBoxColumns.Items.Add(sItem);
					}
					break;
				case "RecallStatus":
					SetListBoxConditions();
					listBoxColumns.Items.Clear();
					for(int i = 0;i<_listRecallUnschedStatusDefs.Count;i++) {
						sItem=_listRecallUnschedStatusDefs[i].ItemName.ToString();
						if(_listRecallUnschedStatusDefs[i].IsHidden) {
							sItem+="(hidden)";
						}
						listBoxColumns.Items.Add(sItem);
					}
					break;
				case "PriProv":
				case "SecProv":
					SetListBoxConditions();
					listBoxColumns.Items.Clear();
					for(int i = 0;i<_listProviders.Count;i++) {
						sItem=_listProviders[i].LName+", "
							+_listProviders[i].MI+" "+_listProviders[i].FName;
						if(_listProviders[i].IsHidden) {
							sItem+="(hidden)";
						}
						if(_listProviders[i].ProvStatus==ProviderStatus.Deleted) {
							sItem+="(deleted)";
						}
						listBoxColumns.Items.Add(sItem);
					}
					break;
				case "PriRelationship":
				case "SecRelationship":
					SetListBoxConditions();
					listBoxColumns.Items.Clear();
					listBoxColumns.Items.Add("Self");
					listBoxColumns.Items.Add("Spouse");
					listBoxColumns.Items.Add("Child");
					listBoxColumns.Items.Add("Employee");
					listBoxColumns.Items.Add("HandicapDep");
					listBoxColumns.Items.Add("SignifOther");
					listBoxColumns.Items.Add("InjuredPlantiff");
					listBoxColumns.Items.Add("LifePartner");
					listBoxColumns.Items.Add("Dependent");
					break;
				case "First Complete Proc":
				case "Last Complete Proc":
					SetDateConditions();
					labelHelp.Text="Type Date as mm/dd/yyyy";
					break;
			}
		}

		private void listBoxColumns_SelectedIndexChanged(object sender,System.EventArgs e) {
			if(listBoxColumns.SelectedIndices.Count>0) {
				butAddFilter.Enabled=true;
			}
			else {
				butAddFilter.Enabled=false;
			}
		}

		private void listPrerequisites_SelectedIndexChanged(object sender,System.EventArgs e) {
			butDeleteFilter.Enabled=false;
			if(listPrerequisites.Items.Count>0 && listPrerequisites.SelectedIndices.Count>0) {
				butDeleteFilter.Enabled=true;
			}
			butChangeFilter.Enabled=listPrerequisites.SelectedIndices.Count==1;
		}

		private void listPatientSelect_SelectedIndexChanged(object sender,System.EventArgs e) {
			CreateSQL();
		}

		private void listReferredToSelect_SelectedIndexChanged(object sender,System.EventArgs e) {
			CreateSQL();
		}

		private void listReferredFromSelect_SelectedIndexChanged(object sender,System.EventArgs e) {
			CreateSQL();
		}

		private void listBoxRefType_SelectionChangeCommitted(object sender,EventArgs e) {
			CreateSQL();
		}

		#endregion

		#region Button Clicks

		private static List<string> GetFieldsSelected(OpenPmsDental.UI.ListBox listBox) {
			return listBox.SelectedIndices.Select(x => (string)listBox.Items.GetObjectAt(x)).ToList();
		}

		///<summary>API-READS: the condition as the service asks for it. False when it has none like it: the user was told.</summary>
		private bool TryAddCondition() {
			string field=DropListFilter.SelectedItem.ToString();
			string comparison=listConditions.SelectedItem.ToString();
			RawFieldKind rawFieldKind=RawFieldKind.Text;
			List<object> listValues=new List<object>();
			if(IsText) {
				if(field=="EstBalance" || field=="PatNum") {
					rawFieldKind=RawFieldKind.Number;
					if(!decimal.TryParse(TextBox.Text,out decimal number)) {
						MsgBox.Show(this,"Please enter a number.");
						return false;
					}
					listValues.Add(number);
				}
				else {
					listValues.Add(TextBox.Text);
				}
			}
			else if(field=="Age") {
				rawFieldKind=RawFieldKind.Number;
				listValues.Add(Convert.ToInt32(TextValidAge.Text));
			}
			else if(IsDate) {
				DateTime date=DateTime.Parse(TextDate.Text);
				if(field!="Birthday") {
					rawFieldKind=RawFieldKind.Date;
					listValues.Add(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
				}
				else if(comparison=="LIKE") {//the month of the date
					field="BirthMonth";
					comparison="=";
					rawFieldKind=RawFieldKind.Number;
					listValues.Add(date.Month);
				}
				else {
					listValues.Add(date.ToString("MM-dd",CultureInfo.InvariantCulture));
				}
			}
			else {
				rawFieldKind=RawFieldKind.Choice;
				listValues=listBoxColumns.SelectedIndices.Select(x => GetChoice(field,x)).ToList();
			}
			switch(field) {
				case "Birthdate":
					field="PatientBirthdate";
					break;
				case "First Visit Date":
					field="FirstVisit";
					break;
				case "Last Visit Date":
					field="LastVisit";
					break;
				case "First Complete Proc":
				case "Last Complete Proc":
					field=field.Replace(" ","");
					break;
				case "Referred From Provider":
					field="ReferredByProvider";
					break;
				case "Referred From Patient":
					field="ReferredByPatient";
					break;
			}
			if(!_rawReportWhere.TryAdd(field,rawFieldKind,comparison,listValues)) {
				RawReportL.TellComparison(this);
				return false;
			}
			return true;
		}

		///<summary>The value of a row of the list, as the list of the field was filled.</summary>
		private object GetChoice(string field,int index) {
			switch(field) {
				case "FeeSched":
					return _listFeeScheds[index].FeeSchedNum;
				case "BillingType":
					return _listBillingTypeDefs[index].DefNum;
				case "RecallStatus":
					return _listRecallUnschedStatusDefs[index].DefNum;
				case "PriProv":
				case "SecProv":
					return _listProviders[index].ProvNum;
				case "PatStatus":
					return ((PatientStatus)index).ToString();
				case "Gender":
					return ((PatientGender)index).ToString();
				default:
					return ((PatientPosition)index).ToString();
			}
		}

		private void butAddFilter_Click(object sender,System.EventArgs e) {
			if(!TextDate.IsValid() || !TextValidAge.IsValid() || (TextDate.Text=="" &&  IsDate)) {
				MessageBox.Show("Please fix data entry errors first.");
				return;
			}
			if(DropListFilter.SelectedItem == null) {
				return;
			}
			if(TextValidAge.Text=="" && DropListFilter.SelectedItem.ToString()=="Age") {
				MessageBox.Show("Please enter age.");
				return;
			}
			if(listConditions.SelectedIndex==-1) {
				MessageBox.Show("Please select a condition.");
				return;
			}
			if(ReportRuns.IsByApi("PatientsRaw") && !TryAddCondition()) {
				return;
			}
			int countRowsBefore=listPrerequisites.Items.Count;
			RawConditionInput rawConditionInput=new RawConditionInput { IdxField=DropListFilter.SelectedIndex,IdxComparison=listConditions.SelectedIndex,
				Text=IsText ? TextBox.Text : IsDate ? TextDate.Text : IsDropDown ? "" : TextValidAge.Text,ListIndices=IsDropDown ? listBoxColumns.SelectedIndices.ToList() : new List<int>() };
			UsingRefDent.Add(false);
			UsingRefPat.Add(false);
			UsingProcLogFirst.Add(false);
			UsingProcLogLast.Add(false);
			UsingRecall.Add(false);
			UsingInsPlans.Add(false);
			_usingProcFComplete.Add(false);
			_usingProcLComplete.Add(false);
			#region IsText
			if(IsText) {
				if(DropListFilter.SelectedItem.ToString()=="Primary Carrier") {
					if(listConditions.SelectedIndex==0) {
						//spaces around = are necessary
						listPrerequisites.Items.Add("insplan.Carrier LIKE '%"+POut.String(TextBox.Text)+"%'");
					}
					else {
						listPrerequisites.Items.Add("insplan.Carrier "+listConditions.SelectedItem.ToString()+" '"+POut.String(TextBox.Text)+"'");
					}
					UsingInsPlans[UsingInsPlans.Count-1]=true;
				}//end if(DropListFilter.SelectedItem.ToString()=="Primary Carrier")
				else if(DropListFilter.SelectedItem.ToString()=="Secondary Carrier") {
					if(listConditions.SelectedIndex==0) {
						listPrerequisites.Items.Add("insplan.Carrier LIKE '%"+POut.String(TextBox.Text)+"%'");
					}
					else {
						listPrerequisites.Items.Add("insplan.Carrier "
							+listConditions.SelectedItem.ToString()+" '"+POut.String(TextBox.Text)+"'");
					}
					UsingInsPlans[UsingInsPlans.Count-1]=true;
				}//	end	else if(DropListFilter.SelectedItem.ToString()=="Secondary Carrier"){
				else if(DropListFilter.SelectedItem.ToString()=="Referred From Provider") {
					if(listConditions.SelectedIndex==0) {
						listPrerequisites.Items.Add("referral.patnum=0 AND referral.LName LIKE '%" +POut.String(TextBox.Text)+"%'");
					}
					else {
						listPrerequisites.Items.Add("referral.patnum=0 AND referral.LName "+listConditions.SelectedItem.ToString()
						 +" '"+POut.String(TextBox.Text)+"'");
					}
					UsingRefDent[UsingInsPlans.Count-1]=true;
				}
				else if(DropListFilter.SelectedItem.ToString()=="Referred From Patient") {
					if(listConditions.SelectedIndex==0) {
						listPrerequisites.Items.Add("referral.patnum > '0' AND referral.LName LIKE '%" +POut.String(TextBox.Text)+"%'");
					}
					else {
						listPrerequisites.Items.Add("referral.patnum > '0' AND referral.LName "+listConditions.SelectedItem.ToString()
						 +" '"+POut.String(TextBox.Text)+"'");
					}
					UsingRefPat[UsingInsPlans.Count-1]=true;
				}
				else {
					if(listConditions.SelectedIndex==0) {
						listPrerequisites.Items.Add("patient."+DropListFilter.SelectedItem.ToString()+" LIKE '%"+POut.String(TextBox.Text)+"%'");
					}
					else {
						listPrerequisites.Items.Add("patient."+DropListFilter.SelectedItem.ToString()+" "
							+listConditions.SelectedItem.ToString()+" '"+POut.String(TextBox.Text)+"'");
					}
				}
			}
			#endregion IsText
			#region Age
			else if(DropListFilter.SelectedItem.ToString()=="Age") {
				if(listConditions.SelectedIndex==0) {
					listPrerequisites.Items.Add($"{RawReportFields.SQL_AGE}LIKE '%{Convert.ToInt32(TextValidAge.Text)}%' ,false)");
				}
				else {

					listPrerequisites.Items.Add($"{RawReportFields.SQL_AGE}{listConditions.SelectedItem} {Convert.ToInt32(TextValidAge.Text)} ,false)");
				}
			}
			#endregion Age
			#region IsDate
			else if(IsDate) {
				string field=DropListFilter.SelectedItem.ToString();
				string comparison=listConditions.SelectedItem.ToString();
				DateTime date=DateTime.Parse(TextDate.Text);
				bool isFirst=field.StartsWith("First");
				if(field=="First Visit Date" || field=="Last Visit Date") {
					listPrerequisites.Items.Add(RawReportConditions.GetRowVisit(isFirst,comparison,date));
					(isFirst ? UsingProcLogFirst : UsingProcLogLast)[UsingInsPlans.Count-1]=true;
				}
				else if(field=="First Complete Proc" || field=="Last Complete Proc") {
					listPrerequisites.Items.Add(RawReportConditions.GetRowCompleted(isFirst,comparison,date));
					(isFirst ? _usingProcFComplete : _usingProcLComplete)[UsingInsPlans.Count-1]=true;
				}
				else if(field=="Birthday") {
					listPrerequisites.Items.Add(RawReportConditions.GetRowBirthday(comparison,date));
				}
				else {//Birthdate
					listPrerequisites.Items.Add(RawReportConditions.GetRowBirthdate(comparison,date));
				}
			}
			#endregion IsDate
			#region IsDropDown
			else if(IsDropDown) {
				string field=DropListFilter.SelectedItem.ToString();
				List<string> listValues;
				switch(field) {
					case "FeeSched":
						listValues=listBoxColumns.SelectedIndices.Select(x => _listFeeScheds[x].FeeSchedNum.ToString()).ToList();
						break;
					case "BillingType":
						listValues=listBoxColumns.SelectedIndices.Select(x => _listBillingTypeDefs[x].DefNum.ToString()).ToList();
						break;
					case "RecallStatus":
						listValues=listBoxColumns.SelectedIndices.Select(x => _listRecallUnschedStatusDefs[x].DefNum.ToString()).ToList();
						break;
					case "PriProv":
					case "SecProv":
						listValues=listBoxColumns.SelectedIndices.Select(x => _listProviders[x].ProvNum.ToString()).ToList();
						break;
					default://PatStatus, Gender, Position
						listValues=listBoxColumns.SelectedIndices.Select(x => x.ToString()).ToList();
						break;
				}
				listPrerequisites.Items.AddStrings(RawReportConditions.GetRows((field=="RecallStatus" ? "recall." : "patient.")+field,listConditions.SelectedItem.ToString(),listValues));
				UsingRecall[UsingRecall.Count-1]=field=="RecallStatus";
				for(int i=1;i<listValues.Count;i++) {//each value is a row
					UsingInsPlans.Add(false);
					UsingRefDent.Add(false);
					UsingRefPat.Add(false);
					UsingProcLogFirst.Add(false);
					UsingProcLogLast.Add(false);
					UsingRecall.Add(field=="RecallStatus");
					_usingProcFComplete.Add(false);
					_usingProcLComplete.Add(false);
				}
				listBoxColumns.SelectedIndex=-1;
				butAddFilter.Enabled=false;
			}
			#endregion IsDropDown
			_rawConditionInputs.Add(rawConditionInput,listPrerequisites.Items.Count-countRowsBefore);
			DeleteRows(_rawConditionInputs.EndChange());//the one that was changed
			butAddFilter.Text=Lan.g(this,"Add");
			CreateSQL();
			FillSQLbox();
			TextBox.Clear();
			TextDate.Clear();
			TextValidAge.Clear();
		}

		private void butDeleteFilter_Click(object sender,System.EventArgs e) {
			DeleteRows(listPrerequisites.SelectedIndices.ToList());
			CreateSQL();
		}

		///<summary>Puts the condition back into the boxes. It stays in the list until the changed one is added in its place.</summary>
		private void butChangeFilter_Click(object sender,EventArgs e) {
			if(listPrerequisites.SelectedIndices.Count!=1) {
				return;
			}
			RawConditionInput rawConditionInput=_rawConditionInputs.BeginChange(listPrerequisites.SelectedIndices[0]);
			DropListFilter.SelectedIndex=rawConditionInput.IdxField;//shows the boxes of the field
			listConditions.SelectedIndex=rawConditionInput.IdxComparison;
			if(IsDropDown) {
				listBoxColumns.SelectedIndices=rawConditionInput.ListIndices.ToList();
				butAddFilter.Enabled=true;
			}
			else {
				(IsText ? TextBox : IsDate ? TextDate : (System.Windows.Forms.Control)TextValidAge).Text=rawConditionInput.Text;
			}
			butAddFilter.Text=Lan.g(this,"Replace");
		}

		///<summary>The rows at these places, and all that goes with them.</summary>
		private void DeleteRows(List<int> listPlacesToDelete) {
			if(listPlacesToDelete.Count==0) {
				return;
			}
			List<int> listPlaces=listPlacesToDelete.OrderByDescending(x => x).ToList();
			_rawConditionInputs.Remove(listPlaces);
			List<string> listRows=RawReportConditions.Remove(listPrerequisites.Items.GetAll<string>(),listPlaces);
			if(ReportRuns.IsByApi("PatientsRaw")) {
				_rawReportWhere.Remove(listPlaces);
			}
			for(int i=0;i<listPlaces.Count;i++) {
				UsingInsPlans.RemoveAt(listPlaces[i]);
				UsingRefDent.RemoveAt(listPlaces[i]);
				UsingRefPat.RemoveAt(listPlaces[i]);
				UsingProcLogFirst.RemoveAt(listPlaces[i]);
				UsingProcLogLast.RemoveAt(listPlaces[i]);
				UsingRecall.RemoveAt(listPlaces[i]);
				_usingProcFComplete.RemoveAt(listPlaces[i]);
				_usingProcLComplete.RemoveAt(listPlaces[i]);
			}
			listPrerequisites.Items.Clear();
			listPrerequisites.Items.AddStrings(listRows);
			butDeleteFilter.Enabled=false;
			butChangeFilter.Enabled=false;
		}

		private void butOK_Click(object sender,System.EventArgs e) {
			if(ReportRuns.IsByApi("PatientsRaw")) {
				if(RawReportFields.IsAllowed(SQLselect+SQLwhereComparison)) {//PII-MASK
					RawReportL.ShowPatients(GetFieldsSelected(listPatientSelect),GetFieldsSelected(listReferredToSelect),listBoxRefType.GetListSelected<ReferralType>().Select(x => x.ToString()).ToList(),_rawReportWhere);
				}
				return;
			}
			if(!RawReportFields.IsAllowed(TextSQL.Text)) {//PII-MASK
				return;
			}
			FormUserQuery2=new FormUserQuery(TextSQL.Text, submitQueryOnLoad: true);
			FormUserQuery2.textTitle.Text="Patients Raw Report";
			FormUserQuery2.ShowDialog();
			FormUserQuery2.Dispose();
		}

		#endregion
	}
}