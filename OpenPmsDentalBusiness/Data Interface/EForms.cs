using CodeBase;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EForms{
		///<summary>Gets a single eForm from the database.  Then, gets all the fields for it.  So it returns a fully functional eForm. Returns null if the eform isn't found in the database.</summary>
		public static EForm GetEForm(long eFormNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<EForm>(MethodBase.GetCurrentMethod(),eFormNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Images)) {//READS-FORMS
				return FormReads.GetEForm(eFormNum);
			}
			EForm eForm=Crud.EFormCrud.SelectOne(eFormNum);
			if(eForm==null) {
				return null;//eForm was deleted.
			}
			NormalizeStatus(eForm);
			eForm.ListEFormFields=EFormFields.GetForForm(eFormNum);
			return eForm;
		}

		///<summary>Gets a list of eForms for a single patient from the database.
		///Optionally provide a list of EnumEFormStatus values to filter on. Rows that still hold the removed statuses 3 (Imported) and 4
		///(UnmatchedToPatient) count as Filled.</summary>
		public static List<EForm> GetForPatient(long patNum,params EnumEFormStatus[] listEFormStatusFilter) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<List<EForm>>(MethodBase.GetCurrentMethod(),patNum,listEFormStatusFilter);
			}
			string command="SELECT * FROM eform WHERE PatNum="+POut.Long(patNum)+" ";
			if(!listEFormStatusFilter.IsNullOrEmpty()) {
				command+=" AND eform.Status IN("+string.Join(",",GetStatusValuesForFilter(listEFormStatusFilter).Select(x => POut.Int(x)))+") ";
			}
			List<EForm> listEForms=Crud.EFormCrud.SelectMany(command);
			for(int i = 0;i<listEForms.Count;i++) {
				NormalizeStatus(listEForms[i]);
				listEForms[i].ListEFormFields=EFormFields.GetForForm(listEForms[i].EFormNum);
			}
			return listEForms;
		}

		///<summary>The stored numbers that match a status filter. Filled also matches 3 and 4, which Open Dental 25.1 and 25.2 removed and which load as
		///Filled.</summary>
		public static List<int> GetStatusValuesForFilter(params EnumEFormStatus[] listEFormStatusFilter) {
			Meth.NoCheckMiddleTierRole();
			List<int> listValues=listEFormStatusFilter.Select(x => (int)x).Distinct().ToList();
			if(listEFormStatusFilter.Contains(EnumEFormStatus.Filled)) {
				listValues.AddRange(EFormStatusCompat.ArrayRemovedValues.Where(x => !listValues.Contains(x)));
			}
			return listValues;
		}

		///<summary>The generated CRUD casts the stored number straight to the enum. This maps the removed values 3 and 4 (and any unknown number) to
		///Filled, so an eForm filled by Open Dental before 25.2 loads like any other filled form.</summary>
		public static void NormalizeStatus(EForm eForm) {
			Meth.NoCheckMiddleTierRole();
			eForm.Status=EFormStatusCompat.FromDb((int)eForm.Status);
		}

		///<summary></summary>
		public static long Insert(EForm eForm){
			ImagesCalls.CheckDirect("EForms.Insert");//MA-ROUTE-FORMS: an eForm is saved whole (EFormWindowSave)
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				eForm.EFormNum=Meth.GetLong(MethodBase.GetCurrentMethod(),eForm);
				return eForm.EFormNum;
			}
			return Crud.EFormCrud.Insert(eForm);
		}

		///<Summary>Saves a list of eForms, including their fields, to the Database. Only saves new eForms, ignores eForms that are not new.</Summary>
		public static void SaveNewEForms(List<EForm> listEForms) {
			ImagesCalls.CheckDirect("EForms.SaveNewEForms");
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listEForms);
				return;
			}
			for(int i=0;i<listEForms.Count;i++) {
				if(!listEForms[i].IsNew) {
					continue;
				}
				Crud.EFormCrud.Insert(listEForms[i]);
				List<EFormField> listEFormFields=listEForms[i].ListEFormFields;
				for(int j=0;j<listEFormFields.Count;j++) {
					listEFormFields[j].EFormNum=listEForms[i].EFormNum;
					EFormFields.EnsureEnglishCopies(listEFormFields[j]);
					Crud.EFormFieldCrud.Insert(listEFormFields[j]);
				}
			}
		}

		///<summary></summary>
		public static void Update(EForm eForm){
			ImagesCalls.CheckDirect("EForms.Update");
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),eForm);
				return;
			}
			Crud.EFormCrud.Update(eForm);
		}

		///<summary>True when somebody else saved the form since this copy of it was read (or last saved here), so that saving it writes over their answers: another computer, or the
		///patient on the website or the tablet. False for a new form, or one that is gone.</summary>
		public static bool IsChangedSinceRead(EForm eForm) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),eForm);
			}
			if(eForm.IsNew || eForm.EFormNum==0) {
				return false;
			}
			EForm eFormDb=Crud.EFormCrud.SelectOne(eForm.EFormNum);
			return eFormDb!=null && eFormDb.DateTEdited>eForm.DateTEdited;
		}

		///<summary></summary>
		public static void Delete(long eFormNum,long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),eFormNum,patNum);
				return;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-FORMS: with its fields and the security log's line
				EFormSaves.Delete(eFormNum);
				return;
			}
//todo: mark deleted instead, just like sheets
			Crud.EFormCrud.Delete(eFormNum);
		}

		///<summary>Open Dental 26.1 (also 25.4.79): the Audit Trail text for a deleted patient eForm. Names the form, the date it shows and its ID, and
		///the date submitted when it was set (25.4).</summary>
		public static string GetDeleteLogText(EForm eForm) {
			Meth.NoCheckMiddleTierRole();
			string text="eForm "+eForm.Description+" dated "+eForm.DateTimeShown.ToShortDateString()+" "+eForm.DateTimeShown.ToShortTimeString()
				+" ("+RecordReferenceText.Of(RecordKind.EForm,eForm.EFormNum)+") deleted";
			if(eForm.DateTimeSubmitted.Year>1880) {
				text+=", submitted "+eForm.DateTimeSubmitted.ToShortDateString()+" "+eForm.DateTimeSubmitted.ToShortTimeString();
			}
			return text;
		}

		///<summary>Call after EForms.Delete succeeds. Writes an EFormDelete Audit Trail entry for an eForm that was saved and attached to a patient.
		///Deleting a new form that was never saved, or one with no patient, logs nothing.</summary>
		public static void MakeDeleteLogEntry(EForm eForm) {
			Meth.NoCheckMiddleTierRole();
			if(eForm==null || eForm.IsNew || eForm.PatNum==0 || eForm.EFormNum==0) {
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.EFormDelete,eForm.PatNum,GetDeleteLogText(eForm));
		}

		/// <summary>The eFormDef passed in must have ListEFormFieldDefs already filled. The resulting EForm will also have its fields already attached. Neither the form nor the fields get inserted into the db here.</summary>
		public static EForm CreateEFormFromEFormDef(EFormDef eFormDef,long patNum,EnumEFormStatus status) {
			Meth.NoCheckMiddleTierRole();
			EForm eForm=new EForm();
			eForm.IsNew=true;
			eForm.FormType=eFormDef.FormType;
			eForm.PatNum=patNum;
			eForm.DateTimeShown=DateTime_.Now;
			eForm.DateTEdited=DateTime_.Now;
			eForm.Description=eFormDef.Description;
			eForm.MaxWidth=eFormDef.MaxWidth;
			eForm.RevID=eFormDef.RevID;
			eForm.ShowLabelsBold=eFormDef.ShowLabelsBold;
			eForm.SpaceBelowEachField=eFormDef.SpaceBelowEachField;
			eForm.SpaceToRightEachField=eFormDef.SpaceToRightEachField;
			eForm.SaveImageCategory=eFormDef.SaveImageCategory;
			eForm.ListEFormFields=EFormFields.FromListDefs(eFormDef.ListEFormFieldDefs);
			eForm.EFormDefNum=eFormDef.EFormDefNum;
			eForm.InternalType=eFormDef.InternalType;
			eForm.Status=status;
			return eForm;
		}

		///<summary>BUGS-IMAGES 14: puts the answers in the form a save stores, before a signature is sealed over them (GetSignatureKeyData): the answers only a minor's guardian gives are emptied for a patient who is not a minor, and phone numbers and the SSN get their format. An answer that is not valid stays as typed; Validate then refuses it. Never call this for a form that keeps a signature made earlier: its answers are part of that signature.</summary>
		public static void FinishAnswers(List<EFormField> listEFormFields,string maskedSSNOld) {
			Meth.NoCheckMiddleTierRole();
			EFormMinorRules.ClearHiddenByMinorRule(listEFormFields);
			for(int i=0;i<listEFormFields.Count;i++) {
				if(listEFormFields[i].FieldType!=EnumEFormFieldType.SigBox) {
					listEFormFields[i].ValueString=SignedTexts.Value(listEFormFields[i].ValueString);
				}
				if(IsPhoneField(listEFormFields[i]) && TelephoneNumbers.IsNumberValidTenDigit(listEFormFields[i].ValueString)) {
					listEFormFields[i].ValueString=TelephoneNumbers.AutoFormat(listEFormFields[i].ValueString);
				}
				ValidateSSN(listEFormFields[i],maskedSSNOld);//formats a valid one
			}
		}

		///<summary>True for a field linked to one of the patient's phone numbers. A patient field named "...Phone..." is free text.</summary>
		private static bool IsPhoneField(EFormField eFormField) {
			return eFormField.DbLink.Contains("Phone") && !EFormPatFields.IsPatFieldLink(eFormField.DbLink);
		}

		///<summary>BUGS-IMAGES 13: the two Audit Trail lines of an eForm saved for another patient than before, one in each patient's chart. Call after the save. Nothing when the patient is the same.</summary>
		public static void MakeMovedLogEntries(EForm eForm,long patNumOld) {
			Meth.NoCheckMiddleTierRole();
			if(eForm.PatNum==patNumOld) {
				return;
			}
			string textEForm=RecordReferenceText.Of(RecordKind.EForm,eForm.EFormNum);
			SecurityLogs.MakeLogEntry(EnumPermType.EFormEdit,patNumOld,textEForm+" "+Lans.g("FrmEFormFillEdit","moved to")+" "+RecordReferenceText.Of(RecordKind.Patient,eForm.PatNum));
			SecurityLogs.MakeLogEntry(EnumPermType.EFormEdit,eForm.PatNum,textEForm+" "+Lans.g("FrmEFormFillEdit","moved from")+" "+RecordReferenceText.Of(RecordKind.Patient,patNumOld));
		}

		///<summary>Validates a few fields like phone numbers and state format. The eForm must contain a list of eFormFields. The maskedSSNOld is used to keep track of what masked SSN was shown when the form was loaded, and stop us from storing masked SSNs on accident.  Returns an object that stores the error message and the page number that the problem field is located on. Use the page number to go directly to the problem field. If the return object has an empty error message, everything passed validation. Set doKeepAnswers for a form that keeps a signature made earlier: the phone numbers and the SSN are checked but not formatted, because they are part of that signature.</summary>
		public static EFormValidation Validate(EForm eForm,string maskedSSNOld,bool doKeepAnswers=false) {
			Meth.NoCheckMiddleTierRole();
			EFormValidation eFormValidation=new EFormValidation();
			List<EFormField> listEFormFields=eForm.ListEFormFields;
			int pageNum=1;
			for(int i=0;i<listEFormFields.Count;i++) {
				if(listEFormFields[i].FieldType==EnumEFormFieldType.PageBreak) {
					pageNum++;
					continue;
				}
				//Validating Allergies
				if(listEFormFields[i].DbLink=="allergiesNone") {
					List<EFormField> listEFormFieldsAllergyChecks=listEFormFields.FindAll(x=>x.DbLink.StartsWith("allergy:"));
					List<EFormField> listEFormFieldsAllergiesOther=listEFormFields.FindAll(x=>x.DbLink=="allergiesOther");
					if(listEFormFields[i].ValueString=="X") {
						if(listEFormFieldsAllergyChecks.Any(x=>!x.IsHiddenCondit && EFormImport.GetYesNo(x)==true) || listEFormFieldsAllergiesOther.Any(x=>!x.IsHiddenCondit && x.ValueString!="")) {
							eFormValidation.ErrorMsg="You cannot have '"+listEFormFields[i].ValueLabel+"' checked and an allergy checked or written in.";
							eFormValidation.PageNum=pageNum;
							return eFormValidation;
						}
					}
					else if(listEFormFields[i].IsRequired && !listEFormFields[i].IsHiddenCondit) {
						if(listEFormFieldsAllergyChecks.All(x=>x.ValueString=="") &&  listEFormFieldsAllergiesOther.All(x=>x.ValueString=="")) {
							eFormValidation.ErrorMsg="If you do not have any allergies, you must check '"+listEFormFields[i].ValueLabel+"'";
							eFormValidation.PageNum=pageNum;
							return eFormValidation;
						}
					}
				}
				//Validating Problems
				if(listEFormFields[i].DbLink=="problemsNone") {
					List<EFormField> listEFormFieldsProblemChecks=listEFormFields.FindAll(x=>x.DbLink.StartsWith("problem:"));
					List<EFormField> listEFormFieldsProblemsOther=listEFormFields.FindAll(x=>x.DbLink=="problemsOther");
					if(listEFormFields[i].ValueString=="X") {
						if(listEFormFieldsProblemChecks.Any(x=>!x.IsHiddenCondit && EFormImport.GetYesNo(x)==true) || listEFormFieldsProblemsOther.Any(x=>!x.IsHiddenCondit && x.ValueString!="")) {
							eFormValidation.ErrorMsg="You cannot have '"+listEFormFields[i].ValueLabel+"' checked and a problem checked or written in.";
							eFormValidation.PageNum=pageNum;
							return eFormValidation;
						}
					}
					else if(listEFormFields[i].IsRequired && !listEFormFields[i].IsHiddenCondit) {
						if(listEFormFieldsProblemChecks.All(x=>x.ValueString=="") && listEFormFieldsProblemsOther.All(x=>x.ValueString=="")) {
							eFormValidation.ErrorMsg="If you do not have any problems, you must check '"+listEFormFields[i].ValueLabel+"'";
							eFormValidation.PageNum=pageNum;
							return eFormValidation;
						}
					}
				}
				//Validating Medications
				if(listEFormFields[i].FieldType==EnumEFormFieldType.MedicationList){

				}
				//Validating State Field
				if(!ValidateStateField(eForm)) {
					eFormValidation.ErrorMsg="The State field must be exactly two characters in length.";
					eFormValidation.PageNum=pageNum;
					return eFormValidation;
				}
				//Validating Phone Numbers
				if(IsPhoneField(listEFormFields[i])) {
					if(TelephoneNumbers.IsNumberValidTenDigit(listEFormFields[i].ValueString)) {
						if(!doKeepAnswers) {
							listEFormFields[i].ValueString=TelephoneNumbers.AutoFormat(listEFormFields[i].ValueString);
						}
					}
					else {
						eFormValidation.ErrorMsg="Please fix the format on the entered phone number";
						eFormValidation.PageNum=pageNum;
						return eFormValidation;
					}
				}
				//Validating SSN
				if(!ValidateSSN(doKeepAnswers ? listEFormFields[i].Copy() : listEFormFields[i],maskedSSNOld)) {
					eFormValidation.ErrorMsg="Patient's Social Security Number is invalid.";
					eFormValidation.PageNum=pageNum;
					return eFormValidation;
				}
				//Validating patient field links (Open Dental 25.4): a Currency patient field must get a number.
				string errorPatField=EFormPatFields.Validate(listEFormFields[i]);
				if(errorPatField!="") {
					eFormValidation.ErrorMsg=errorPatField;
					eFormValidation.PageNum=pageNum;
					return eFormValidation;
				}
				//Validating vital sign links (Open Dental 26.2): a number in the vital sign's unit and plausible range, or nothing.
				string errorVitalSign=EFormVitalSigns.Validate(listEFormFields[i]);
				if(errorVitalSign!="") {
					eFormValidation.ErrorMsg=errorVitalSign;
					eFormValidation.PageNum=pageNum;
					return eFormValidation;
				}
//todo
//Validate email field always
			}
			return eFormValidation;//If we get to here, this object should still have default values and everything passed validation.
		}

		///<summary>Checks the required fields. eClipboard used to be the only place they were checked; with eClipboard cut, the desktop fill window
		///(FrmEFormFillEdit) calls this on Save. Fields hidden by conditional logic are never required. Checkboxes are only checked here when they are
		///allergiesNone or problemsNone, and those are checked in Validate. Returns an object that stores the error message and the page number that the problem field is located on: the first of them when several are missing. Use the page number to go directly to the problem field. If the return object has an empty error message, everything passed validation.</summary>
		public static EFormValidation ValidateRequired(EForm eForm,bool isMedNoneChecked){
			Meth.NoCheckMiddleTierRole();
			EFormValidation eFormValidation=new EFormValidation();
			List<EFormField> listEFormFields=eForm.ListEFormFields;
			EFormFields.SetIsHiddenConditFlags(listEFormFields,eForm.DateTimeShown);
			List<(string label,int pageNum)> listMissing=new List<(string label,int pageNum)>();
			int pageNum=1;
			for(int i=0;i<listEFormFields.Count;i++) {
				if(listEFormFields[i].FieldType==EnumEFormFieldType.PageBreak) {
					pageNum++;
					continue;
				}
				if(IsMissing(listEFormFields[i],listEFormFields,isMedNoneChecked)) {
					listMissing.Add((GetLabelOfMissing(listEFormFields[i]),pageNum));
				}
			}
			if(listMissing.Count==0) {
				return eFormValidation;
			}
			eFormValidation.PageNum=listMissing[0].pageNum;
			if(listMissing.Count==1) {
				eFormValidation.ErrorMsg=listMissing[0].label+" is a required field";
				return eFormValidation;
			}
			//PARITY-WEB: all at once, and not one after another with each Save
			eFormValidation.ErrorMsg=Lans.g("EForms","These fields are required:")+"\r\n\r\n"
				+string.Join("\r\n",listMissing.Take(MISSING_MAX).Select(x => x.label+(pageNum==1 ? "" : " ("+Lans.g("EForms","page")+" "+x.pageNum+")")));
			if(listMissing.Count>MISSING_MAX) {
				eFormValidation.ErrorMsg+="\r\n"+string.Format(Lans.g("EForms","and {0} more"),listMissing.Count-MISSING_MAX);
			}
			return eFormValidation;
		}

		///<summary>Of the required fields that are named in one message.</summary>
		private const int MISSING_MAX=20;

		private static bool IsMissing(EFormField eFormField,List<EFormField> listEFormFields,bool isMedNoneChecked) {
			if(eFormField.IsHiddenCondit || !eFormField.IsRequired) {
				return false;
			}
			if(eFormField.FieldType==EnumEFormFieldType.CheckBox) {
				return false;//Since 25.1 only allergiesNone and problemsNone checkboxes may be required, and Validate handles those.
			}
			if(eFormField.FieldType==EnumEFormFieldType.InsPick) {
				return false;//An empty Ins Pick answer means None (Open Dental 25.2 docs), which is a valid answer, so Required can't apply.
			}
			if(eFormField.FieldType==EnumEFormFieldType.MedicationList && EFormMedList.Read(eFormField.ValueString).Count==0) {
				return !isMedNoneChecked;
			}
			if(eFormField.DbLink=="allergiesNone" || eFormField.DbLink=="problemsNone") {
				return false;
			}
			//This is for all the other fields. This does work with radiobuttons, for example. A Patient List field holds the picked PatNum.
			return string.IsNullOrWhiteSpace(eFormField.ValueString) && !IsAnsweredByNone(eFormField,listEFormFields);
		}

		private static string GetLabelOfMissing(EFormField eFormField) {
			if(eFormField.FieldType==EnumEFormFieldType.MedicationList) {
				return "Medication List";//its label is the layout
			}
			string label=eFormField.FieldType==EnumEFormFieldType.PatientList ? EFormPatListLayout.Deserialize(eFormField.ValueLabel).Label : eFormField.ValueLabel;
			if(string.IsNullOrWhiteSpace(label)) {
				return Lans.g("EForms","A field without a label");
			}
			return label.Length<=LABEL_MAX ? label : label.Substring(0,LABEL_MAX).TrimEnd()+"...";
		}

		///<summary>A label can be a whole paragraph.</summary>
		private const int LABEL_MAX=100;

		///<summary>Whether the field asks for allergies or problems and the patient checked None of them. A None that is required is answered by any entry (Validate).</summary>
		private static bool IsAnsweredByNone(EFormField eFormField,List<EFormField> listEFormFields) {
			string linkNone=eFormField.DbLink=="allergiesOther" || eFormField.DbLink.StartsWith("allergy:") ? "allergiesNone"
				: eFormField.DbLink=="problemsOther" || eFormField.DbLink.StartsWith("problem:") ? "problemsNone" : "";
			return linkNone!="" && listEFormFields.Exists(x=>x.DbLink==linkNone && x.ValueString=="X" && !x.IsHiddenCondit);
		}

		///<summary>Verify that the InputField of "State" is exactly 2 characters in length. </summary>
		public static bool ValidateStateField(EForm eForm) {
			Meth.NoCheckMiddleTierRole();
			if(eForm.FormType!=EnumEFormType.PatientForm) {
				return true;
			}
			for(int i=0;i<eForm.ListEFormFields.Count;i++){
				if(eForm.ListEFormFields[i].DbLink!="State"){
					continue;
				}
				if(eForm.ListEFormFields[i].ValueString.Trim().Length!=2 && eForm.ListEFormFields[i].ValueString.Trim().Length>0) {
					return false;
				}
			}
			return true;
		}

		public static bool ValidateSSN(EFormField eFormField,string maskedSSNOld) {
			Meth.NoCheckMiddleTierRole();
			if(eFormField.DbLink!="SSN") {
				return true;
			}
			string textSSN=eFormField.ValueString;
			if(CultureInfo.CurrentCulture.Name!="en-US"){
				return true;
			}
			//only reformats if in USA and exactly 9 digits.
			if(string.IsNullOrEmpty(textSSN)){
				return true;
			}
			if(PrefC.GetBool(PrefName.PatientSSNMasked) || !Security.IsAuthorized(EnumPermType.PatientSSNView, true)) {
				if(textSSN==maskedSSNOld) {//If SSN hasn't changed, don't validate.  It is masked.
					return true;
				}
			}
			if(!Regex.IsMatch(textSSN,@"^\d{9}$") && !Regex.IsMatch(textSSN,@"^\d{3}-\d{2}-\d{4}$")) {
				return false;
			}
			if(textSSN.Length==9){//if just numbers, try to reformat.
				for(int j=0;j<textSSN.Length;j++){
					if(!Char.IsNumber(textSSN,j)){
						return false;
					}
				}
				eFormField.ValueString=textSSN.Substring(0,3)+"-"
					+textSSN.Substring(3,2)+"-"+textSSN.Substring(5,4);	
			}
			return true;
		}
		
		/// <summary>Page numbers will be incremented for each PageBreak field type found. If no breaks are found, PageNum will be 1.</summary>
		public static void SetPageNumber(EForm eForm) {
			Meth.NoCheckMiddleTierRole();
			int pageNum=1;
			for(int i=0;i<eForm.ListEFormFields.Count;i++) {
				if(eForm.ListEFormFields[i].FieldType==EnumEFormFieldType.PageBreak) {
					pageNum++;
					continue;
				}
				eForm.ListEFormFields[i].Page=pageNum;
			}
		}

		///<summary>Loops through all the fields and appends together all the ValueStrings. All the ValueStrings must have been filled first, and it excludes all SigBox types. The order is critical.</summary>
		public static string GetSignatureKeyData(List<EFormField> listEFormFields) {
			Meth.NoCheckMiddleTierRole();
			//The fields will already be sorted by ItemOrder
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<listEFormFields.Count;i++) {
				if(listEFormFields[i].FieldType.In(EnumEFormFieldType.SigBox)) {
					continue;
				}
				stringBuilder.Append(listEFormFields[i].ValueString);
			}
			return stringBuilder.ToString();
		}

		///<summary>Language will be empty string if the patient does not have a language set.</summary>
		public static void TranslateFields(EForm eForm,string langIso3){
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<eForm.ListEFormFields.Count;i++){
				if(eForm.ListEFormFields[i].FieldType==EnumEFormFieldType.RadioButtons){
					//Language translations are stored as pipe delimited string like this: "label|button1|button2"
					//Our setup window, FrmEFormDefEdit, rigorously ensures that the number of items in the translation exactly matches label+buttons.
					//List<string> listEnglishs=
					int numRadioBtns=eForm.ListEFormFields[i].PickListVis.Split('|').ToList().Count();
					string strLabels=eForm.ListEFormFields[i].ValueLabel+"|"+eForm.ListEFormFields[i].PickListVis;
					string strTranslations=LanguagePats.TranslateEFormField(eForm.ListEFormFields[i].EFormFieldDefNum,langDisplay:"",strLabels,langIso3:langIso3);
					List<string> listTranslations=strTranslations.Split('|').ToList();//Ex: [label,button1,button2]
					//int numTranslations=strTranslations.Split('|').ToList().Count()-1;
					if(listTranslations.Count-1!=numRadioBtns){//subtract 1 because of the label at idx 0.
						continue;//should never happen
					}
					eForm.ListEFormFields[i].ValueLabel=listTranslations[0];
					listTranslations.RemoveAt(0);
					eForm.ListEFormFields[i].PickListVis=string.Join("|",listTranslations);
					continue;
				}
				if(eForm.ListEFormFields[i].FieldType==EnumEFormFieldType.InsPick){
					//Same format as radio buttons: "label|None|New|Existing". The English copies stay for conditional logic.
					string strLabelsInsPick=eForm.ListEFormFields[i].ValueLabel+"|"+eForm.ListEFormFields[i].PickListVis;
					string strTranslationsInsPick=LanguagePats.TranslateEFormField(eForm.ListEFormFields[i].EFormFieldDefNum,langDisplay:"",strLabelsInsPick,langIso3:langIso3);
					List<string> listTranslationsInsPick=strTranslationsInsPick.Split('|').ToList();
					if(listTranslationsInsPick.Count!=4){
						continue;//no complete translation
					}
					eForm.ListEFormFields[i].ValueLabel=listTranslationsInsPick[0];
					listTranslationsInsPick.RemoveAt(0);
					eForm.ListEFormFields[i].PickListVis=string.Join("|",listTranslationsInsPick);
					continue;
				}
				if(eForm.ListEFormFields[i].FieldType==EnumEFormFieldType.PatientList){
					EFormPatListLayout eFormPatListLayout=EFormPatListLayout.Deserialize(eForm.ListEFormFields[i].ValueLabel);
					eFormPatListLayout.Label=LanguagePats.TranslateEFormField(eForm.ListEFormFields[i].EFormFieldDefNum,langDisplay:"",eFormPatListLayout.Label,langIso3:langIso3);
					eForm.ListEFormFields[i].ValueLabel=eFormPatListLayout.Serialize();
					continue;
				}
				if(eForm.ListEFormFields[i].FieldType==EnumEFormFieldType.MedicationList){
					//Language translations are stored as pipe delimited string.
					if(!EFormMedListLayout.TryDeserialize(eForm.ListEFormFields[i].ValueLabel,out EFormMedListLayout eFormMedListLayout)){
						continue;//its text stays as it is stored
					}
					string strEnglish=eFormMedListLayout.Title+"|"+eFormMedListLayout.HeaderCol1+"|"+eFormMedListLayout.HeaderCol2+"|Delete|Add|None";
					string strTranslations=LanguagePats.TranslateEFormField(eForm.ListEFormFields[i].EFormFieldDefNum,langDisplay:"",strEnglish,langIso3:langIso3);
					List<string> listTranslations=strTranslations.Split('|').ToList();
					eFormMedListLayout.Title=listTranslations[0];
					eFormMedListLayout.HeaderCol1=listTranslations[1];
					eFormMedListLayout.HeaderCol2=listTranslations[2];
					eFormMedListLayout.StrDelete=listTranslations[3];
					eFormMedListLayout.StrAdd=listTranslations[4];
					eFormMedListLayout.StrNone=listTranslations[5];
					eForm.ListEFormFields[i].ValueLabel=JsonConvert.SerializeObject(eFormMedListLayout);
					continue;
				}
				//checkbox,date,label,sigbox,textbox:
				eForm.ListEFormFields[i].ValueLabel=LanguagePats.TranslateEFormField(eForm.ListEFormFields[i].EFormFieldDefNum,langDisplay:"",eForm.ListEFormFields[i].ValueLabel,langIso3:langIso3);
			}
		}

		///<summary>Used by both FrmEFormDefs and FormEServicesEClipboard. If there are no EFormDefs in the db when this method is called, then this immediately copies all our internal forms into the db. This could have been done in the ConvertDb script, but it's easier here and we don't every run complex methods when updating versions. Returns true if internal forms were inserted, and returns false if eFormDefs already exist in the db.</summary>
		public static bool InsertInternalToDb(){
			Meth.NoCheckMiddleTierRole();
			List<EFormDef> listEFormDefsCustom=EFormDefs.GetDeepCopy();
			if(listEFormDefsCustom.Count>0){
				return false;//eFormDefs already exist in the db, no need to copy internal into db.
			}
			List<EFormDef> listEFormDefsInternal=EFormInternal.GetAllInternal();
			if(ImagesCalls.IsOn()) {//MA-ROUTE-FORMS: none when another computer was first
				return LayoutSaves.AddEFormDefs(listEFormDefsInternal,isOnlyIfNone:true)>0;
			}
			for(int i=0;i<listEFormDefsInternal.Count;i++){
				listEFormDefsInternal[i].DateTCreated=DateTime.Now;
				EFormDefs.Insert(listEFormDefsInternal[i]);
				for(int f=0;f<listEFormDefsInternal[i].ListEFormFieldDefs.Count;f++){
					listEFormDefsInternal[i].ListEFormFieldDefs[f].EFormDefNum=listEFormDefsInternal[i].EFormDefNum;
					EFormFieldDefs.Insert(listEFormDefsInternal[i].ListEFormFieldDefs[f]);
				}
			}
			return true;
		}

	}

	public class EFormValidation {
		///<summary>If this is empty, then no error.</summary>
		public string ErrorMsg="";
		///<summary>So that the UI can then jump to the page where the error was found.</summary>
		public int PageNum=0;
	}
}