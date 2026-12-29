using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormRpRecall : FormODBase {
		private string SQLselect;
		private string SQLfrom;
		private string SQLwhere;
		private string SQLstatement;
		private List<long> RecallNumList;

		///<summary></summary>
		public FormRpRecall(){
			InitializeComponent();
			InitializeLayoutManager();
			SQLselect="";
			SQLfrom="FROM patient "; 
			SQLwhere="WHERE ";
			FillPatientSelectList(); 
			Lan.F(this); 
		}

		///<summary></summary>
		public FormRpRecall(List<long> recallNumList) {
			InitializeComponent();
			InitializeLayoutManager();
			RecallNumList=new List<long>(recallNumList);
			SQLselect="";
			SQLfrom="FROM patient ";
			SQLwhere="WHERE ";
			FillPatientSelectList();
		} 
 
		private void FillPatientSelectList(){ 
			listPatientSelect.Items.Add(Lan.g(this,"LName"),"LName");
			listPatientSelect.Items.Add(Lan.g(this,"FName"),"FName");
			listPatientSelect.Items.Add(Lan.g(this,"MiddleI"),"MiddleI");
			listPatientSelect.Items.Add(Lan.g(this,"Preferred"),"Preferred");
			listPatientSelect.Items.Add(Lan.g(this,"Salutation"),"Salutation");
			listPatientSelect.Items.Add(Lan.g(this,"Address"),"Address"); 
			listPatientSelect.Items.Add(Lan.g(this,"Address2"),"Address2");
			listPatientSelect.Items.Add(Lan.g(this,"City"),"City"); 
			listPatientSelect.Items.Add(Lan.g(this,"State"),"State");
			listPatientSelect.Items.Add(Lan.g(this,"Zip"),"Zip");
			listPatientSelect.Items.Add(Lan.g(this,"HmPhone"),"HmPhone");
			listPatientSelect.Items.Add(Lan.g(this,"WkPhone"),"WkPhone"); 
			listPatientSelect.Items.Add(Lan.g(this,"WirelessPhone"),"WirelessPhone");
			if(RawReportFields.IsOffered("Birthdate")) {//PII-MASK
				listPatientSelect.Items.Add(Lan.g(this,"Birthdate"),"Birthdate");
			}
			listPatientSelect.Items.Add(Lan.g(this,"RecallStatus"),"RecallStatus");
			listPatientSelect.Items.Add(Lan.g(this,"DateDue"),"DateDue");
			listPatientSelect.SetAll(true);
			listPatientSelect2.Items.Add(Lan.g(this,"BillingType"),"BillingType");
			listPatientSelect2.Items.Add(Lan.g(this,"CreditType"),"CreditType");
			if(RawReportFields.IsOffered("SSN")) {//PII-MASK
				listPatientSelect2.Items.Add(Lan.g(this,"SSN"),"SSN");
			}
			listPatientSelect2.Items.Add(Lan.g(this,"ChartNumber"),"ChartNumber");
			listPatientSelect2.Items.Add(Lan.g(this,"FeeSched"),"FeeSched");
			listPatientSelect2.Items.Add(Lan.g(this,"Position"),"Position"); 
			listPatientSelect2.Items.Add(Lan.g(this,"Gender"),"Gender");
			listPatientSelect2.Items.Add(Lan.g(this,"PatStatus"),"PatStatus");
			listPatientSelect2.Items.Add(Lan.g(this,"PatNum"),"PatNum"); 
			listPatientSelect2.Items.Add(Lan.g(this,"Email"),"Email");
			listPatientSelect2.Items.Add(Lan.g(this,"EstBalance"),"EstBalance"); 
			listPatientSelect2.Items.Add(Lan.g(this,"AddrNote"),"AddrNote");
			listPatientSelect2.Items.Add(Lan.g(this,"FamFinUrgNote"),"FamFinUrgNote");
			listPatientSelect2.Items.Add(Lan.g(this,"MedUrgNote"),"MedUrgNote");
			listPatientSelect2.Items.Add(Lan.g(this,"ApptModNote"),"ApptModNote");
			//listPatientSelect2.Items.Add(Lan.g(this,"PriPlanNum"));//Primary Carrier?
			//listPatientSelect2.Items.Add(Lan.g(this,"PriRelationship"));// ?
			//listPatientSelect2.Items.Add(Lan.g(this,"SecPlanNum"));//Secondary Carrier? 
			//listPatientSelect2.Items.Add(Lan.g(this,"SecRelationship"));// ?
			listPatientSelect2.Items.Add(Lan.g(this,"RecallInterval"),"RecallInterval");
			listPatientSelect2.Items.Add(Lan.g(this,"StudentStatus"),"StudentStatus");
			listPatientSelect2.Items.Add(Lan.g(this,"SchoolName"),"SchoolName");
			listPatientSelect2.Items.Add(Lan.g(this,"PriProv"),"PriProv");
			listPatientSelect2.Items.Add(Lan.g(this,"SecProv"),"SecProv");
			//listPatientSelect2.Items.Add(Lan.g(this,"NextAptNum"));
			listPatientSelect2.Items.Add(Lan.g(this,"Guarantor"),"Guarantor");
			listPatientSelect2.Items.Add(Lan.g(this,"ImageFolder"),"ImageFolder");
		}

		private void FillSQLstatement(){
			SQLstatement=SQLselect+SQLfrom+SQLwhere;
		}

	private void CreateSQL(){
		CreateSQLselect();
		CreateSQLfrom();
		CreateSQLwhere();
		FillSQLstatement();
	}

	private void CreateSQLselect(){
		SQLselect="";
		if(listPatientSelect.SelectedIndices.Count==0 && listPatientSelect2.SelectedIndices.Count==0){
				butOK.Enabled=false;
				return;
			}
			SQLselect="SELECT ";
			List<string> PatFieldsSelected=new List<string>();
			for(int i=0;i<listPatientSelect.SelectedIndices.Count;i++) {
				PatFieldsSelected.Add((string)listPatientSelect.Items.GetObjectAt(listPatientSelect.SelectedIndices[i]));
			}
			for(int i=0;i<listPatientSelect2.SelectedIndices.Count;i++) {
				PatFieldsSelected.Add((string)listPatientSelect2.Items.GetObjectAt(listPatientSelect2.SelectedIndices[i]));
			}
			for(int i=0;i<PatFieldsSelected.Count;i++){
				if(i>0){
					SQLselect+=",";
				}
				if(PatFieldsSelected[i]=="RecallInterval"){
					//Years, months, weeks and days are a byte each (Interval). Returns the years and the months, as months.
					SQLselect+="((recall.RecallInterval DIV 16777216)*12+(recall.RecallInterval DIV 65536) MOD 256) AS MonthInterval";
				}
				else if(PatFieldsSelected[i]=="DateDue"
					|| PatFieldsSelected[i]=="RecallStatus"){
					SQLselect+="recall."+PatFieldsSelected[i];
				}
				else{
					SQLselect+="patient."+PatFieldsSelected[i];
				}
			}
			butOK.Enabled=true;
		}

	private void CreateSQLfrom(){ 
	  SQLfrom=" FROM patient,recall ";
	}

	private void CreateSQLwhere() {
	  SQLwhere="WHERE patient.PatNum=recall.PatNum ";
			if(RecallNumList.Count>0) {
				SQLwhere+=$"AND recall.RecallNum IN({string.Join(",",RecallNumList.Select(x => POut.Long(x)))})";
			}
	}

		private void ListPatientSelect_SelectedIndexChanged(object sender, System.EventArgs e) {
			CreateSQL();
		}

		private void listPatientSelect2_SelectedIndexChanged(object sender, System.EventArgs e) {
			CreateSQL();
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(!RawReportFields.IsAllowed(SQLstatement)) {//PII-MASK
				return;
			}
			if(ReportRuns.IsByApi("RecallsRaw")) {
				List<string> listFields=listPatientSelect.SelectedIndices.Select(x => (string)listPatientSelect.Items.GetObjectAt(x))
					.Concat(listPatientSelect2.SelectedIndices.Select(x => (string)listPatientSelect2.Items.GetObjectAt(x))).ToList();
				if(RawReportL.ShowRows("RecallsRaw","RecallNums",RecallNumList,"Recalls",listFields)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			ReportSimpleGrid report=new ReportSimpleGrid();
			report.Query=SQLstatement;
			using FormQuery FormQuery2=new FormQuery(report);
			FormQuery2.IsReport=false;
			FormQuery2.SubmitQuery();
			FormQuery2.textQuery.Text=report.Query;
			FormQuery2.ShowDialog();
			DialogResult=DialogResult.OK;
		}

	}
}