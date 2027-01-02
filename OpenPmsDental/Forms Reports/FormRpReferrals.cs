using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpReferrals : FormODBase	{
		private FormQuery FormQuery2;
		private string SQLselect;
		private string SQLfrom;
		private string SQLwhere;
		private bool isText;
		private bool isDropDown;
		private ArrayList ALrefSelect;
		private ArrayList ALrefFilter;
		///<summary>API-READS: the conditions of listPrerequisites, row by row, as the service asks for them.</summary>
		private readonly RawReportWhere _rawReportWhere=new RawReportWhere();
		///<summary>What was entered for each row of listPrerequisites.</summary>
		private readonly RawConditionInputs _rawConditionInputs=new RawConditionInputs();

		///<summary></summary>
		public FormRpReferrals(){
			InitializeComponent();
			InitializeLayoutManager();
			Text=Lan.g(this,"Referral Report");
      ALrefSelect=new ArrayList();
			ALrefFilter=new ArrayList();
      Fill();
			SQLselect="";
			SQLfrom="FROM referral ";
			SQLwhere="";
			listConditions.SelectedIndex=0;
			Lan.F(this);
		}

		private void Fill()  {
			FillALrefFilter();
			FillSelectList();
			FillDropListFilter();
		}

		private void FillSelectList(){
      listSelect.Items.Add("Address");
      listSelect.Items.Add("Address2");
      listSelect.Items.Add("City");
      listSelect.Items.Add("Email");
      listSelect.Items.Add("FName");
      listSelect.Items.Add("IsHidden");
      listSelect.Items.Add("LName");
      listSelect.Items.Add("MName");
      listSelect.Items.Add("Note");
      listSelect.Items.Add("NotPerson");
      listSelect.Items.Add("Phone2");
			listSelect.Items.Add("ReferralNum");
      listSelect.Items.Add("Specialty");
			if(RawReportFields.IsOffered("SSN")) {//PII-MASK
				listSelect.Items.Add("SSN");
			}
      listSelect.Items.Add("ST");
      listSelect.Items.Add("Telephone");
      listSelect.Items.Add("Title");
      listSelect.Items.Add("UsingTIN");
      listSelect.Items.Add("Zip");
		}

		private void FillALrefFilter(){//FillALrefFilter
      ALrefFilter.Add("Address"); 
      ALrefFilter.Add("Address2"); 
      ALrefFilter.Add("City");
      ALrefFilter.Add("Email");  
      ALrefFilter.Add("FName"); 
      ALrefFilter.Add("IsHidden"); 
      ALrefFilter.Add("LName");
      ALrefFilter.Add("MName");
      ALrefFilter.Add("Note");  
      ALrefFilter.Add("NotPerson");   
      ALrefFilter.Add("Phone2");
			ALrefFilter.Add("ReferralNum"); 
      ALrefFilter.Add("Specialty"); 
      ALrefFilter.Add("SSN"); 
      ALrefFilter.Add("ST"); 
      ALrefFilter.Add("Telephone");
      ALrefFilter.Add("Title"); 
      ALrefFilter.Add("UsingTIN");
      ALrefFilter.Add("Zip");  
		}

		private void FillDropListFilter(){
			for(int i=0;i<ALrefFilter.Count;i++){
				if(RawReportFields.IsOffered((string)ALrefFilter[i])) {//PII-MASK
					DropListFilter.Items.Add((string)ALrefFilter[i]);
				}
			}
		}

		private void fillSQLbox(){
			if(ReportRuns.IsByApi("ReferralsRaw")) {//no query is made then: the columns and the conditions that were chosen
				textSQL.Text=Lan.g(this,"Columns:")+" "+string.Join(", ",GetFieldsSelected())+"\r\n"+Lan.g(this,"Conditions:")+" "+string.Join(" ",listPrerequisites.Items.GetAll<string>());
				return;
			}
			textSQL.Text=SQLselect+SQLfrom+SQLwhere;
		}

		private void createSQLfrom(){
			List<string> listfieldsSelected=new List<string>(); 
			if(listSelect.SelectedIndices.Count>0){
				SQLselect="SELECT ";
				for(int i=0;i<listSelect.SelectedIndices.Count;i++){
					if(i>0){
						SQLselect+=", ";
					}
					SQLselect+=listSelect.Items.GetTextShowingAt(listSelect.SelectedIndices[i]);
				}
				SQLselect+=" ";
				fillSQLbox();
				butOK.Enabled=true;
			}
			else{
				SQLselect="";
				fillSQLbox();
				butOK.Enabled=false;
			}
		}

		private void listSelect_SelectedIndexChanged(object sender, System.EventArgs e) {
			createSQLfrom();
		}

		private void createSQLwhere(){
			SQLwhere="WHERE "+RawReportConditions.GetWhere(listPrerequisites.Items.GetAll<string>());
			fillSQLbox();
			if(listSelect.SelectedIndices.Count>0) {
				butOK.Enabled=true;
			}
		}

		
		
		private void DropListFilter_SelectedIndexChanged(object sender, System.EventArgs e) {
			if(DropListFilter.SelectedItem==null) {
				return;
			}
			switch(DropListFilter.SelectedItem.ToString()){
   		  case "Address":
   		  case "Address2":
   		  case "City":
        case "Email":
        case "FName":
  		  case "LName":
   		  case "MName":
        case "Note":
   		  case "Phone2":
        case "ReferralNum":
   		  case "ST":
   		  case "SSN":
   		  case "Telephone":
   		  case "Title":
   		  case "Zip":
					textBox.Clear();
			    listConditions.Enabled=true;
          textBox.Visible=true;
					listOptions.Visible=false;
					textBox.Select();
					isText=true;
					isDropDown=false;
    			butAddFilter.Enabled=true;
					break;
   		  case "Specialty":
          setListBoxConditions();
          listOptions.Items.Clear();
					Def[] specDefs=Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true).ToArray();
					for(int i=0;i<specDefs.Length;i++) {
						listOptions.Items.Add(Lan.g("enumDentalSpecialty",specDefs[i].ItemName));
					}
					break;
   		  case "UsingTIN":
        case "IsHidden":
        case "NotPerson": 
          setListBoxConditions();
					listOptions.Items.Clear();
					listOptions.Items.Add("False");
					listOptions.Items.Add("True");
					break;
			}
		}

		private void setListBoxConditions(){
			listOptions.Visible=true;
      textBox.Visible=false;
			isDropDown=true;
			isText=false;
			listConditions.Enabled=true;
			listOptions.SelectedIndex=-1;
			butAddFilter.Enabled=false;
		}

		private List<string> GetFieldsSelected() {
			return listSelect.SelectedIndices.Select(x => listSelect.Items.GetTextShowingAt(x)).ToList();
		}

		///<summary>API-READS: the condition as the service asks for it. False when it has none like it: the user was told.</summary>
		private bool TryAddCondition() {
			string field=DropListFilter.SelectedItem.ToString();
			RawFieldKind rawFieldKind=RawFieldKind.Text;
			List<object> listValues=new List<object>();
			if(isDropDown) {
				rawFieldKind=RawFieldKind.Choice;
				List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true);
				listValues=listOptions.SelectedIndices.Select(x => field=="Specialty" ? (object)listDefs[x].DefNum : x==1).ToList();
			}
			else if(field=="ReferralNum") {
				rawFieldKind=RawFieldKind.Number;
				if(!long.TryParse(textBox.Text,out long referralNum)) {
					MsgBox.Show(this,"Please enter a number.");
					return false;
				}
				listValues.Add(referralNum);
			}
			else {
				listValues.Add(textBox.Text);
			}
			if(!_rawReportWhere.TryAdd(field,rawFieldKind,listConditions.SelectedItem.ToString(),listValues)) {
				RawReportL.TellComparison(this);
				return false;
			}
			return true;
		}

		private void butAddFilter_Click(object sender, System.EventArgs e) {
			if(ReportRuns.IsByApi("ReferralsRaw") && !TryAddCondition()) {
				return;
			}
			int countRowsBefore=listPrerequisites.Items.Count;
			RawConditionInput rawConditionInput=new RawConditionInput { IdxField=DropListFilter.SelectedIndex,IdxComparison=listConditions.SelectedIndex,Text=isText ? textBox.Text : "",
				ListIndices=isDropDown ? listOptions.SelectedIndices.ToList() : new List<int>() };
			if(isText){
				if(listConditions.SelectedIndex==0){
					listPrerequisites.Items.Add(DropListFilter.SelectedItem.ToString()+" LIKE '%"+POut.String(textBox.Text)+"%'");
				}
				else{
					listPrerequisites.Items.Add(DropListFilter.SelectedItem.ToString()+" "+listConditions.SelectedItem.ToString()+" '"+POut.String(textBox.Text)+"'");
				}
  		}//end if(isText)
			else if(isDropDown){
				List<string> listValues=listOptions.SelectedIndices.Select(x => x.ToString()).ToList();//false and true
				if(DropListFilter.SelectedItem.ToString()=="Specialty"){
					List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true);
					listValues=listOptions.SelectedIndices.Select(x => listDefs[x].DefNum.ToString()).ToList();
				}
				listPrerequisites.Items.AddStrings(RawReportConditions.GetRows(DropListFilter.SelectedItem.ToString(),listConditions.SelectedItem.ToString(),listValues));
				listOptions.SelectedIndex=-1;
				butAddFilter.Enabled=false;
			}//end else if(isDropDown)
			_rawConditionInputs.Add(rawConditionInput,listPrerequisites.Items.Count-countRowsBefore);
			DeleteRows(_rawConditionInputs.EndChange());//the one that was changed
			butAddFilter.Text=Lan.g(this,"Add");
			createSQLwhere();
			listConditions.Enabled=true;
			textBox.Clear();
		}

		private void butDeleteFilter_Click(object sender, System.EventArgs e) {
			DeleteRows(listPrerequisites.SelectedIndices.ToList());
			ShowWhere();
		}

		private void ShowWhere() {
			if(listPrerequisites.Items.Count>0){
				createSQLwhere();
			}
			else{
				SQLwhere="";
			}
			fillSQLbox();
		}

		///<summary>Puts the condition back into the boxes. It stays in the list until the changed one is added in its place.</summary>
		private void butChangeFilter_Click(object sender,EventArgs e) {
			if(listPrerequisites.SelectedIndices.Count!=1) {
				return;
			}
			RawConditionInput rawConditionInput=_rawConditionInputs.BeginChange(listPrerequisites.SelectedIndices[0]);
			DropListFilter.SelectedIndex=rawConditionInput.IdxField;
			DropListFilter_SelectedIndexChanged(this,EventArgs.Empty);//shows the boxes of the field: it answers only the user's own choice by itself
			listConditions.SelectedIndex=rawConditionInput.IdxComparison;
			if(isDropDown) {
				listOptions.SelectedIndices=rawConditionInput.ListIndices.ToList();
				butAddFilter.Enabled=true;
			}
			else {
				textBox.Text=rawConditionInput.Text;
			}
			butAddFilter.Text=Lan.g(this,"Replace");
		}

		///<summary>The rows at these places, and all that goes with them.</summary>
		private void DeleteRows(List<int> listPlaces) {
			if(listPlaces.Count==0) {
				return;
			}
			_rawConditionInputs.Remove(listPlaces);
			List<string> listRows=RawReportConditions.Remove(listPrerequisites.Items.GetAll<string>(),listPlaces);
			if(ReportRuns.IsByApi("ReferralsRaw")) {
				_rawReportWhere.Remove(listPlaces);
			}
			listPrerequisites.Items.Clear();
			listPrerequisites.Items.AddStrings(listRows);
			butDeleteFilter.Enabled=false;
			butChangeFilter.Enabled=false;
		}

		private void butAll_Click(object sender, System.EventArgs e){		
			listSelect.SetAll(true);
			createSQLfrom();
		}

		private void butNone_Click(object sender, System.EventArgs e) {
			listSelect.SetAll(false);
			createSQLfrom();	
		}

		private void listOptions_SelectedIndexChanged(object sender, System.EventArgs e) {
			if(listOptions.SelectedIndices.Count>0) {
				butAddFilter.Enabled=true;
			}
			else {
				butAddFilter.Enabled=false;
			}
		}

		private void ListPrerequisites_SelectedIndexChanged(object sender, System.EventArgs e) {
			butDeleteFilter.Enabled=false;
			if(listPrerequisites.Items.Count>0 && listPrerequisites.SelectedIndices.Count>0){
				butDeleteFilter.Enabled=true;
			}
			butChangeFilter.Enabled=listPrerequisites.SelectedIndices.Count==1;
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(ReportRuns.IsByApi("ReferralsRaw")) {
				if(RawReportFields.IsAllowed(SQLselect+SQLwhere)) {//PII-MASK
					RawReportL.ShowReferrals(GetFieldsSelected(),_rawReportWhere);
				}
				return;
			}
			if(!RawReportFields.IsAllowed(textSQL.Text)) {//PII-MASK
				return;
			}
			ReportSimpleGrid report=new ReportSimpleGrid();
			report.Query=textSQL.Text;
			FormQuery2=new FormQuery(report);
			FormQuery2.IsReport=false;
			FormQuery2.SubmitQuery();
			FormQuery2.textQuery.Text=report.Query;
			FormQuery2.ShowDialog();
			FormQuery2.Dispose();
			//DialogResult=DialogResult.OK;	
		}

	}
}