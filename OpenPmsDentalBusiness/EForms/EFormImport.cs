using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CodeBase;
using Newtonsoft.Json;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness {
	///<summary>Writes eForm answers into the patient record. The office reviews and imports most answers in FormSheetImport. Fields marked Auto Import
	///(Open Dental 25.1, eformfield.AutoImport) are written here, without review, by the save that first stores the filled form.</summary>
	public class EFormImport {
		//Any changes to the DbLinks handled here should also be duplicated in EFormFiller and EFormFieldsAvailable.

		#region Unmatched allergies and problems (ODOPTS)
		///<summary>Open Dental's preference row (ODOPTS; Open Dental 25.3.48 has it, its meaning is not public): 1 = an allergy the patient typed
		///(allergiesOther) that matches no allergy in the list is imported as an "Other" allergy with the patient's text in Reaction; 0 = it is not
		///imported (the form keeps it, and the manual import lists it unticked). Read and written by name outside PrefName, so the office's value
		///carries over. A missing row reads as on, the behaviour of 24.3 (INFERRED; Open Dental's default is not public). docs/port-notes/ODOPTS.md.
		///</summary>
		public const string PREF_ALLERGIES_AS_OTHER="EFormImportAllergiesAsOther";
		///<summary>The same for problems (problemsOther): an unmatched problem is imported as an "Other" problem with the patient's text in PatNote.
		///</summary>
		public const string PREF_PROBLEMS_AS_OTHER="EFormImportProblemsAsOther";

		public static bool IsAllergiesAsOther() {
			return OdOptions.GetBool(PREF_ALLERGIES_AS_OTHER,defaultValue:true);
		}

		public static bool IsProblemsAsOther() {
			return OdOptions.GetBool(PREF_PROBLEMS_AS_OTHER,defaultValue:true);
		}

		///<summary>Saves the allergy setting and updates this workstation's cache. Returns true if the stored value changed; the caller signals
		///InvalidType.Prefs and makes the security log entry.</summary>
		public static bool SetAllergiesAsOther(bool isOn) {
			return OdOptions.SetBool(PREF_ALLERGIES_AS_OTHER,isOn,defaultValue:true);
		}

		///<summary>Saves the problem setting. See SetAllergiesAsOther.</summary>
		public static bool SetProblemsAsOther(bool isOn) {
			return OdOptions.SetBool(PREF_PROBLEMS_AS_OTHER,isOn,defaultValue:true);
		}

		///<summary>The Audit Trail line of a typed allergy that auto import skipped because it matches no allergy in the list and
		///EFormImportAllergiesAsOther is off.</summary>
		public static string GetAllergyNotImportedText(string allergyTyped) {
			return "Allergy not imported (matches no allergy in the list; "+PREF_ALLERGIES_AS_OTHER+" off): "+allergyTyped;
		}

		///<summary>The Audit Trail line of a typed problem that auto import skipped (EFormImportProblemsAsOther off).</summary>
		public static string GetProblemNotImportedText(string problemTyped) {
			return "Problem not imported (matches no problem in the list; "+PREF_PROBLEMS_AS_OTHER+" off): "+problemTyped;
		}

		///<summary>The line of a No to "Other" of a patient with several of them. It names none: it goes in the Audit Trail.</summary>
		public static string GetAllergiesNotStoppedText() {
			return "Allergies not set inactive (No to \"Other\", and the patient has several)";
		}

		///<summary>The same for problems.</summary>
		public static string GetProblemsNotStoppedText() {
			return "Problems not set inactive (No to \"Other\", and the patient has several)";
		}

		///<summary>The starts of the lines of what stays in the chart though the form lacks it: medications that the patient did not put on a list that began empty, and medications, allergies and
		///problems that they took off a list or box that was filled from the chart.</summary>
		private const string MEDS_NOT_ON_FORM="Medications left in the chart (the form did not show them to the patient, and they are not on it): ";
		private const string MEDS_REMOVED="Medications left in the chart (the patient removed them from the form): ";
		private const string ALLERGIES_REMOVED="Allergies left in the chart (the patient removed them from the form): ";
		private const string PROBLEMS_REMOVED="Problems left in the chart (the patient removed them from the form): ";

		///<summary>The starts of the lines of a form that says None and names one too.</summary>
		private const string ALLERGIES_BOTH="Allergies: the form says both None and an allergy";
		private const string PROBLEMS_BOTH="Problems: the form says both None and a problem";

		private const string PATIENT_REFUSED="Patient information not imported: ";
		///<summary>The start of the lines of a save of which nobody can tell what became of it.</summary>
		private const string PATIENT_UNSURE="Patient information may be missing in the chart: ";
		private const string HEALTH_UNSURE="Allergies and problems may be missing in the chart: ";
		private const string UNSURE="the server could not say whether all of it was saved. Compare the chart with the form.";

		///<summary>READS-SETUP: the reasons of logAuditLines, each with the start of its line here, in the order in which the lines stand (EFormImported).</summary>
		private static IEnumerable<(string reason,string start)> GetReasons() {
			yield return ("EmailOnOtherChart",GetEmailNotImportedText());
			yield return ("PatientRefused",PATIENT_REFUSED);
			yield return ("PatientRefused",PATIENT_UNSURE);
			yield return ("AllergiesNotStopped",GetAllergiesNotStoppedText());
			yield return ("ProblemsNotStopped",GetProblemsNotStoppedText());
			yield return ("AllergiesUnmatched",GetAllergyNotImportedText(""));//the OpenPMS API's line of it is the same (importHealthHistory)
			yield return ("ProblemsUnmatched",GetProblemNotImportedText(""));
			yield return ("HealthRefused",GetHealthRefusedText());
			yield return ("HealthRefused",HEALTH_UNSURE);
			yield return ("AllergyNames",CHECK_NAME+"allergy \"");
			yield return ("ProblemNames",CHECK_NAME+"problem \"");
			yield return ("AllergiesNoneAndNamed",ALLERGIES_BOTH);
			yield return ("ProblemsNoneAndNamed",PROBLEMS_BOTH);
			yield return ("AllergiesTakenOff",ALLERGIES_REMOVED);
			yield return ("ProblemsTakenOff",PROBLEMS_REMOVED);
			yield return ("MedicationsTakenOff",MEDS_REMOVED);
			yield return ("MedicationsNotShown",MEDS_NOT_ON_FORM);
		}

		private static string GetHealthRefusedText() {
			return Lans.g("EFormImport","Allergies and problems were not imported:");
		}

		///<summary>What was not imported as numbers alone, without the names that the lines have. dictCounts: how many a line names, for one that names several; any other stands for one.</summary>
		private static List<AuditLeftOut> GetLeftOut(List<string> listNotImported,Dictionary<string,int> dictCounts) {
			return GetReasons().Select(x => new AuditLeftOut { Reason=x.reason,Count=listNotImported.Where(y => y.StartsWith(x.start,StringComparison.Ordinal))
				.Sum(y => dictCounts.TryGetValue(y,out int count) ? count : 1) }).Where(x => x.Count>0).ToList();
		}

		///<summary>Whether the next try may still get it through. Beside no answer at all: the first request is still running (the transport sends one again at once when the connection breaks), or somebody else is saving
		///the record at this moment. Neither is a refusal of what the form says.</summary>
		private static bool IsToTryAgain(ApiException apiException) {
			return Api.ImagesArea.ImagesCalls.IsWithoutAnswer(apiException) || apiException.IsRecordBusy || apiException.Code=="idempotency_in_progress";
		}

		private static bool IsLeftInChart(string line) {
			return new[] { MEDS_NOT_ON_FORM,MEDS_REMOVED,ALLERGIES_REMOVED,PROBLEMS_REMOVED,ALLERGIES_BOTH,PROBLEMS_BOTH }.Any(x => line.StartsWith(x,StringComparison.Ordinal));
		}

		///<summary>The typed box of allergies or problems, when it is imported by itself. An emptied one too, which GetAutoImportFields leaves out. Null when there is none.</summary>
		private static EFormField GetTypedField(EForm eForm,string dbLink) {
			return eForm.ListEFormFields.Find(x => x.DbLink==dbLink && x.AutoImport && !x.IsHiddenCondit && EFormFieldsAvailable.IsAutoImportAllowed(x.DbLink));
		}

		///<summary>A line for the allergies and one for the problems when the form says both None and an entry, and what None would have stopped. Call after the import.</summary>
		private static List<string> GetBothTexts(EForm eForm,long patNum) {
			List<string> listLines=new List<string>();
			bool IsBoth(string linkNone) => eForm.ListEFormFields.Exists(x => x.DbLink==linkNone && IsAutoImportField(x)) && HealthImportMatch.SaysBoth(eForm.ListEFormFields,linkNone);
			void AddLine(string start,List<string> listNames) => listLines.Add(start+(listNames.Count==0 ? "" : ". Left in the chart: "+string.Join("; ",listNames)));
			if(IsBoth("allergiesNone")) {
				List<string> listNamed=HealthImportMatch.GetNamed(eForm.ListEFormFields,"allergiesNone",isHiddenToo:false);
				List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
				AddLine(ALLERGIES_BOTH,NameLikeness.GetNames(Allergies.GetAll(patNum,showInactive:false)
					.FindAll(x => !HealthImportMatch.IsNamed(listNamed,listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)?.Description,x.Reaction)),listAllergyDefs));
			}
			if(IsBoth("problemsNone")) {
				List<string> listNamed=HealthImportMatch.GetNamed(eForm.ListEFormFields,"problemsNone",isHiddenToo:false);
				AddLine(PROBLEMS_BOTH,NameLikeness.GetNames(Diseases.Refresh(patNum,showActiveOnly:true)
					.FindAll(x => !HealthImportMatch.IsNamed(listNamed,DiseaseDefs.GetName(x.DiseaseDefNum),x.PatNote))));
			}
			return listLines;
		}

		///<summary>What the patient took off the typed boxes of a form that is imported by itself. Nothing is stopped by it: the staff learn it, and choose. Call after the import: what None or a No has
		///stopped is not named.</summary>
		private static List<string> GetRemovedTexts(EForm eForm,long patNum,Dictionary<string,int> dictCounts) {
			List<string> listLines=new List<string>();
			List<string> GetChecks(string link) => eForm.ListEFormFields.FindAll(x => x.DbLink.StartsWith(link,StringComparison.Ordinal)).ConvertAll(x => x.DbLink.Substring(link.Length));
			void AddLine(string start,List<string> listNames) {
				if(listNames.Count>0) {
					listLines.Add(start+string.Join("; ",listNames));
					dictCounts[listLines.Last()]=listNames.Count;
				}
			}
			EFormField eFormFieldAllergies=GetTypedField(eForm,"allergiesOther");
			if(eFormFieldAllergies!=null) {
				List<string> listChecks=GetChecks("allergy:");
				List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
				AddLine(ALLERGIES_REMOVED,NameLikeness.GetNames(Allergies.GetAll(patNum,showInactive:false).FindAll(x => HealthImportMatch.WasShown(eForm,x.DateTStamp)
					&& HealthImportMatch.IsNotTyped(eFormFieldAllergies.ValueString,listChecks,listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)?.Description,x.Reaction)),listAllergyDefs));
			}
			EFormField eFormFieldProblems=GetTypedField(eForm,"problemsOther");
			if(eFormFieldProblems!=null) {
				List<string> listChecks=GetChecks("problem:");
				AddLine(PROBLEMS_REMOVED,NameLikeness.GetNames(Diseases.Refresh(patNum,showActiveOnly:true).FindAll(x => HealthImportMatch.WasShown(eForm,x.DateTStamp)
					&& HealthImportMatch.IsNotTyped(eFormFieldProblems.ValueString,listChecks,DiseaseDefs.GetName(x.DiseaseDefNum),x.PatNote))));
			}
			return listLines;
		}

		///<summary>An import by itself never stops or adds a medication. The staff learn which ones the patient took off the list, and which ones the form had not shown and the patient did not
		///name.</summary>
		private static List<string> GetMedsLeftTexts(EForm eForm,long patNum,Dictionary<string,int> dictCounts) {
			List<string> listLines=new List<string>();
			EFormField eFormField=eForm.ListEFormFields.Find(x => x.FieldType==EnumEFormFieldType.MedicationList);
			if(eFormField==null || eFormField.IsHiddenCondit || !EFormMedList.IsList(eFormField.ValueString)) {
				return listLines;//no list, one that was never filled in, or text: it says nothing of what is not on it
			}
			EFormMedListLayout eFormMedListLayout=EFormMedListLayout.Deserialize(eFormField.ValueLabel);
			if(!eFormMedListLayout.ImportCol1) {
				return listLines;
			}
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patNum,includeDiscontinued:false);
			List<string> listNames=NameLikeness.GetNames(listMedicationPats);
			HealthImportMatch.MatchMeds(Enumerable.Range(0,listNames.Count).Select(x => (listNames[x],listMedicationPats[x].PatNote)).ToList(),
				EFormMedList.Read(eFormField.ValueString),out List<EFormMedMatch> listEFormMedMatches);
			void AddLine(string start,bool wasShown) {
				List<string> listNamesLeft=Enumerable.Range(0,listNames.Count).Where(x => !listEFormMedMatches[x].IsOnForm && !string.IsNullOrWhiteSpace(listNames[x])
					&& HealthImportMatch.WasShown(eForm,eFormMedListLayout,listMedicationPats[x])==wasShown).Select(x => listNames[x]).ToList();
				if(listNamesLeft.Count>0) {
					listLines.Add(start+string.Join("; ",listNamesLeft));
					dictCounts[listLines.Last()]=listNamesLeft.Count;
				}
			}
			AddLine(MEDS_REMOVED,wasShown:true);
			AddLine(MEDS_NOT_ON_FORM,wasShown:false);
			return listLines;
		}

		///<summary>The start of the line of a name that looks almost like another one. It says nothing of whether the entry was imported: it may have been, or not.</summary>
		private const string CHECK_NAME="Check the name of ";

		///<summary>What to check of the names that a form adds by itself, before it is imported (docs/specs/api-chart-clinical.md, 4.18). It changes nothing.</summary>
		private static List<string> GetNamesToCheck(EForm eForm,List<EFormField> listEFormFields,long patNum) {
			List<string> listLines=new List<string>();
			if(!listEFormFields.Exists(x => x.DbLink.StartsWith("allerg",StringComparison.Ordinal) || x.DbLink.StartsWith("problem",StringComparison.Ordinal))) {
				return listLines;
			}
			List<Allergy> listAllergies=Allergies.GetAll(patNum,showInactive:false);
			List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
			List<Disease> listDiseases=Diseases.Refresh(patNum,showActiveOnly:true);
			Api.ImportHealthHistoryRequest request=Api.Clinical.HealthImports.MakeEFormAuto(eForm.EFormNum,listEFormFields,eForm.ListEFormFields,listAllergies,listAllergyDefs,listDiseases,
				DiseaseDefs.GetDeepCopy(),IsAllergiesAsOther(),IsProblemsAsOther());
			AddNamesToCheck(listLines,"allergy",request.Allergies.Select(x => x.Name),() => HealthNames.ForAllergies(Allergies.GetAll(patNum,showInactive:true),AllergyDefs.GetAll(includeHidden:true)));
			AddNamesToCheck(listLines,"problem",request.Problems.Select(x => x.Name),() => HealthNames.ForProblems(Diseases.Refresh(patNum,showActiveOnly:false)));
			return listLines;
		}

		private static void AddNamesToCheck(List<string> listLines,string kind,IEnumerable<string> names,Func<HealthNames> funcGetHealthNames) {
			List<string> listNames=names.Where(x => !string.IsNullOrEmpty(x)).ToList();//what is stopped has no name
			if(listNames.Count==0) {
				return;
			}
			HealthNames healthNames=funcGetHealthNames();
			foreach(string name in listNames) {
				string hint=healthNames.GetHint(name);
				if(hint!="") {
					listLines.Add(CHECK_NAME+kind+" \""+name+"\". "+hint);
				}
			}
		}

		///<summary>The fields that stop something before those that add, so that nothing is stopped that the same form adds.</summary>
		internal static List<EFormField> OrderStopsFirst(List<EFormField> listEFormFields) {
			return listEFormFields.OrderBy(x => x.DbLink.In("allergiesNone","problemsNone")
				|| ((x.DbLink.StartsWith("allergy:",StringComparison.Ordinal) || x.DbLink.StartsWith("problem:",StringComparison.Ordinal)) && GetYesNo(x)==false) ? 0 : 1).ToList();
		}

		///<summary>The line of an e-mail address that auto import left out because another patient's chart has it (UNIQUE-EMAIL). It goes in the Audit
		///Trail too, so it names neither the address nor the other patient; Import on the form names them.</summary>
		public static string GetEmailNotImportedText() {
			return "E-mail address not imported (it is already on another patient's chart)";
		}

		///<summary>The text shown to the user who saved the form when auto import skipped typed entries, or added a name that looks almost like another one. Blank when there is nothing to say.</summary>
		public static string GetNotImportedMessage(List<string> listNotImported) {
			if(listNotImported==null || listNotImported.Count==0) {
				return "";
			}
			List<string> listNamesToCheck=listNotImported.FindAll(x => x.StartsWith(CHECK_NAME,StringComparison.Ordinal));
			List<string> listMessages=new List<string>();
			List<string> listLeftInChart=listNotImported.FindAll(x => IsLeftInChart(x));
			listMessages.Add(GetSkippedMessage(listNotImported.FindAll(x => !listNamesToCheck.Contains(x) && !listLeftInChart.Contains(x))));
			if(listNamesToCheck.Count>0) {
				listMessages.Add(Lans.g("EFormImport","These names may be misspelled, or be in the chart twice:")+"\r\n"+string.Join("\r\n",listNamesToCheck));
			}
			if(listLeftInChart.Count>0) {
				listMessages.Add(string.Join("\r\n",listLeftInChart)+"\r\n"+Lans.g("EFormImport","Ask the patient, then use Import on the form to stop the ones that no longer apply."));
			}
			return string.Join("\r\n\r\n",listMessages.Where(x => x!=""));
		}

		private static string GetSkippedMessage(List<string> listNotImported) {
			if(listNotImported.Count==0) {
				return "";
			}
			if(listNotImported.All(x => x==GetAllergiesNotStoppedText() || x==GetProblemsNotStoppedText())) {
				return Lans.g("EFormImport","Auto import left these in the chart:")+"\r\n"+string.Join("\r\n",listNotImported)+"\r\n\r\n"
					+Lans.g("EFormImport","Ask the patient which ones no longer apply, then use Import on the form to choose them.");
			}
			return Lans.g("EFormImport","Auto import did not add these entries to the chart:")+"\r\n"+string.Join("\r\n",listNotImported)+"\r\n\r\n"
				+Lans.g("EFormImport",listNotImported.All(x => x==GetEmailNotImportedText())
					? "Ask the patient for a different e-mail address, then enter it in Edit Patient."
					: "Use Import on the form to add them as Other, or add them by hand.");
		}
		#endregion Unmatched allergies and problems (ODOPTS)

		///<summary>Call before the save. Auto import runs once, on the save that first inserts the form, and only for a form tied to a patient. A form
		///already in the database (saved earlier on the desktop, or filled and handled by Open Dental) is never imported again by opening and saving
		///it, whatever its status: Open Dental leaves desktop-filled forms at None, so the status cannot tell whether a form was imported.</summary>
		public static bool ShouldAutoImportOnSave(EForm eForm) {
			return eForm.IsNew && eForm.PatNum!=0;
		}

		///<summary>True if this field's answer is written into the database without review: it is marked Auto Import, its link supports it, it is not
		///hidden by conditional logic, and it has an answer. Text, date and radio-button fields with no answer are skipped, so an empty answer never
		///wipes stored data. Checkboxes are imported as they are. Call EFormFields.SetIsHiddenConditFlags first.</summary>
		public static bool IsAutoImportField(EFormField eFormField) {
			if(!eFormField.AutoImport || eFormField.IsHiddenCondit) {
				return false;
			}
			if(!EFormFieldsAvailable.IsAutoImportAllowed(eFormField.DbLink)) {
				return false;
			}
			if(!eFormField.FieldType.In(EnumEFormFieldType.TextField,EnumEFormFieldType.DateField,EnumEFormFieldType.RadioButtons,EnumEFormFieldType.CheckBox,
				EnumEFormFieldType.InsPick))
			{
				return false;
			}
			if(eFormField.FieldType==EnumEFormFieldType.InsPick && EFormInsPick.GetOrdinal(eFormField.DbLink)==0) {
				return false;//only the ins1PlanFromList and ins2PlanFromList links may Auto Import
			}
			if(eFormField.FieldType!=EnumEFormFieldType.CheckBox && string.IsNullOrWhiteSpace(eFormField.ValueString)) {
				return false;
			}
			return true;
		}

		///<summary>The fields of the form that auto import would write. Sets the conditional-logic flags on the form's fields.</summary>
		public static List<EFormField> GetAutoImportFields(EForm eForm) {
			EFormFields.SetIsHiddenConditFlags(eForm.ListEFormFields);
			return eForm.ListEFormFields.FindAll(x => IsAutoImportField(x));
		}

		///<summary>Copies the patient and patient-note answers of these fields onto the objects passed in. Fields with other links are ignored. Returns
		///one line per value that changed, for the audit trail. Values that can't be read (an unknown gender, an invalid date) are skipped. Does not
		///touch the database.</summary>
		public static List<string> ApplyPatientFields(List<EFormField> listEFormFields,Patient patient,PatientNote patientNote) {
			List<string> listChanges=new List<string>();
			for(int i=0;i<listEFormFields.Count;i++) {
				string value=listEFormFields[i].ValueString??"";
				string dbLink=listEFormFields[i].DbLink;
				switch(dbLink) {
					case "Address":
						SetString(listChanges,dbLink,patient.Address,value,x => patient.Address=x);
						break;
					case "Address2":
						SetString(listChanges,dbLink,patient.Address2,value,x => patient.Address2=x);
						break;
					case "Birthdate":
						DateTime dateBirth=PIn.Date(value);
						if(dateBirth.Year<1880) {
							break;//not a usable date
						}
						if(!patient.IsBirthdateTold) {//a user who may not see it: the OpenPMS API compares, and the stored date sent again is no change
							listChanges.Add(dbLink+" taken from the form");
							patient.Birthdate=dateBirth.Date;
						}
						else if(patient.Birthdate.Date!=dateBirth.Date) {
							listChanges.Add(dbLink+" changed from '"+patient.Birthdate.ToShortDateString()+"' to '"+dateBirth.ToShortDateString()+"'");
							patient.Birthdate=dateBirth.Date;
						}
						break;
					case "City":
						SetString(listChanges,dbLink,patient.City,value,x => patient.City=x);
						break;
					case "Email":
						SetString(listChanges,dbLink,patient.Email,value,x => patient.Email=x);
						break;
					case "FName":
						SetString(listChanges,dbLink,patient.FName,value,x => patient.FName=x);
						break;
					case "Gender":
						if(Enum.TryParse(value,out PatientGender patientGender) && Enum.IsDefined(typeof(PatientGender),patientGender)) {
							SetEnum(listChanges,dbLink,patient.Gender,patientGender,x => patient.Gender=x);
						}
						break;
					case "HmPhone":
						SetString(listChanges,dbLink,patient.HmPhone,value,x => patient.HmPhone=x);
						break;
					case "ICEName":
						SetString(listChanges,dbLink,patientNote.ICEName,value,x => patientNote.ICEName=x);
						break;
					case "ICEPhone":
						SetString(listChanges,dbLink,patientNote.ICEPhone,value,x => patientNote.ICEPhone=x);
						break;
					case "LName":
						SetString(listChanges,dbLink,patient.LName,value,x => patient.LName=x);
						break;
					case "MiddleI":
						SetString(listChanges,dbLink,patient.MiddleI,value,x => patient.MiddleI=x);
						break;
					case "Position":
						if(Enum.TryParse(value,out PatientPosition patientPosition) && Enum.IsDefined(typeof(PatientPosition),patientPosition)) {
							SetEnum(listChanges,dbLink,patient.Position,patientPosition,x => patient.Position=x);
						}
						break;
					case "PreferConfirmMethod":
						if(TryParseContactMethod(value,out ContactMethod contactMethodConfirm)) {
							SetEnum(listChanges,dbLink,patient.PreferConfirmMethod,contactMethodConfirm,x => patient.PreferConfirmMethod=x);
						}
						break;
					case "PreferContactMethod":
						if(TryParseContactMethod(value,out ContactMethod contactMethodContact)) {
							SetEnum(listChanges,dbLink,patient.PreferContactMethod,contactMethodContact,x => patient.PreferContactMethod=x);
						}
						break;
					case "PreferRecallMethod":
						if(TryParseContactMethod(value,out ContactMethod contactMethodRecall)) {
							SetEnum(listChanges,dbLink,patient.PreferRecallMethod,contactMethodRecall,x => patient.PreferRecallMethod=x);
						}
						break;
					case "Preferred":
						SetString(listChanges,dbLink,patient.Preferred,value,x => patient.Preferred=x);
						break;
					case "SSN":
						if(Patients.IsSSNMasked(value,patient.SsnShown)) {
							break;//not answered: the form shows the number as a mask
						}
						string ssn=value;
						if(CultureInfo.CurrentCulture.Name=="en-US") {
							ssn=ssn.Replace("-","");//stored without dashes
						}
						if(patient.IsSsnMasked || patient.SSN!=ssn) {//a masked one is compared by the OpenPMS API
							listChanges.Add(patient.IsSsnMasked ? dbLink+" taken from the form" : "SSN changed");//the number itself is not written to the audit trail
							patient.SSN=ssn;
						}
						break;
					case "State":
						SetString(listChanges,dbLink,patient.State,value,x => patient.State=x);
						break;
					case "StudentStatus":
						if(value.In("N","P","F")) {
							SetString(listChanges,dbLink,patient.StudentStatus,value,x => patient.StudentStatus=x);
						}
						break;
					case "WirelessPhone":
						SetString(listChanges,dbLink,patient.WirelessPhone,value,x => patient.WirelessPhone=x);
						break;
					case "WkPhone":
						SetString(listChanges,dbLink,patient.WkPhone,value,x => patient.WkPhone=x);
						break;
					case "Zip":
						SetString(listChanges,dbLink,patient.Zip,value,x => patient.Zip=x);
						break;
				}
			}
			return listChanges;
		}

		private static void SetString(List<string> listChanges,string fieldName,string valueOld,string valueNew,Action<string> actionSet) {
			if((valueOld??"")==valueNew) {
				return;
			}
			listChanges.Add(fieldName+" changed from '"+valueOld+"' to '"+valueNew+"'");
			actionSet(valueNew);
		}

		private static void SetEnum<T>(List<string> listChanges,string fieldName,T valueOld,T valueNew,Action<T> actionSet) where T:struct {
			if(valueOld.Equals(valueNew)) {
				return;
			}
			listChanges.Add(fieldName+" changed from '"+valueOld+"' to '"+valueNew+"'");
			actionSet(valueNew);
		}

		private static bool TryParseContactMethod(string value,out ContactMethod contactMethod) {
			return Enum.TryParse(value,out contactMethod) && Enum.IsDefined(typeof(ContactMethod),contactMethod);
		}

		///<summary>Writes the Auto Import fields of a form into the patient record, logs each change, and adds one EFormImport audit entry for the form.
		///Returns the changes made (empty if there was nothing to import). Status is not changed: since Open Dental 25.2 an eForm's status does not
		///record imports, the audit trail does.</summary>
		public static List<string> ImportAutoFields(EForm eForm) {
			return ImportAutoFields(eForm,out List<string> _);
		}

		///<summary>ImportAutoFields, and listNotImported gets the typed allergies and problems that auto import skipped because they match no list
		///entry while EFormImportAllergiesAsOther or EFormImportProblemsAsOther is off (ODOPTS), and the names that look almost like another one. Those lines go in the form's EFormImport Audit Trail
		///entry, apart from its count of changes, so a skipped entry is never dropped without a trace; the caller shows them to the user.</summary>
		public static List<string> ImportAutoFields(EForm eForm,out List<string> listNotImported) {
			return ImportAutoFields(eForm,new EFormAutoImportProgress(),out listNotImported);
		}

		///<summary>For an import that is tried again: with the same form and the same progress, what an earlier try had done is left out, since somebody may have corrected it in the chart meanwhile. A part whose answer
		///was lost is what the first try asked for, not what the form and the chart say now: it may be stored since. Throws ApiException when the OpenPMS API didn't answer; what was refused is a line of
		///listNotImported.</summary>
		public static List<string> ImportAutoFields(EForm eForm,EFormAutoImportProgress progress,out List<string> listNotImported) {
			listNotImported=new List<string>();
			List<string> listChangesAll=new List<string>();
			List<EFormField> listEFormFields=GetAutoImportFields(eForm);
			if(listEFormFields.Count==0 && GetTypedField(eForm,"allergiesOther")==null && GetTypedField(eForm,"problemsOther")==null) {
				return listChangesAll;
			}
			Patient patientOld=Patients.GetPat(eForm.PatNum);
			if(patientOld==null) {
				return listChangesAll;
			}
			string strSource="eForm #"+eForm.EFormNum+" ("+eForm.Description+")";
			Dictionary<string,int> dictCounts=new Dictionary<string,int>();
			if(listEFormFields.Count==0) {//only a typed box that the patient emptied
				AddLeftInChart(eForm,patientOld.PatNum,listNotImported,dictCounts);
				LogAutoImport(eForm,strSource,listChangesAll,listNotImported,dictCounts);
				return listChangesAll;
			}
			Patient patient=patientOld.Copy();
			bool isRouted=!PatientCalls.IsDirect();
			if(!progress.IsPatientDone && progress.PatientAsked!=null) {
				List<string> listNotImportedAgain=new List<string>();
				progress.ListChanges.AddRange(ImportPatientAgain(eForm,progress.PatientAsked,patientOld,listNotImportedAgain));
				progress.ListNotImported.AddRange(listNotImportedAgain);
				progress.IsPatientDone=true;
			}
			if(!progress.IsPatientDone) {
				PatientNote patientNote=PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
				PatientNote patientNoteOld=patientNote.Copy();
				List<string> listNotImportedPatient=new List<string>();
				List<string> listChangesPatient=ApplyPatientFields(listEFormFields,patient,patientNote);
				//UNIQUE-EMAIL: checked before anything is saved. An address on another patient's chart is left out and reported; the rest is imported.
				if(PatientEmailRule.KeepEmailIfTaken(patient,patientOld.Email)) {
					listChangesPatient.RemoveAll(x => x.StartsWith("Email changed from '",StringComparison.Ordinal));
					listNotImportedPatient.Add(GetEmailNotImportedText());
				}
				if(isRouted) {//MA-ROUTE-ROWS: with the referral source, in one save that writes its own lines
					Referral referral=FindReferredFrom(patient.PatNum,listEFormFields.Find(x => x.DbLink=="referredFrom")?.ValueString);
					progress.PatientAsked=new EFormPatientAsked { Patient=patient,PatientOld=patientOld,PatientNote=patientNote,PatientNoteOld=patientNoteOld,Referral=referral,
						ListChanges=new List<string>(listChangesPatient),ListNotImported=new List<string>(listNotImportedPatient) };
					listChangesPatient=ImportPatientRouted(eForm,patient,patientOld,patientNote,patientNoteOld,listChangesPatient,referral,listNotImportedPatient);
				}
				else if(listChangesPatient.Count>0) {
					Patients.Update(patient,patientOld);
					PatientNotes.Update(patientNote,patientNoteOld,patient.Guarantor);
					SecurityLogs.MakeLogEntry(EnumPermType.PatientEdit,patient.PatNum,"Auto import from "+strSource+":\r\n"+string.Join("\r\n",listChangesPatient));
				}
				progress.ListChanges.AddRange(listChangesPatient);
				progress.ListNotImported.AddRange(listNotImportedPatient);
				progress.IsPatientDone=true;
			}
			if(!progress.IsHealthDone) {
				List<string> listNotImportedHealth=new List<string>();
				List<string> listNamesToCheck=progress.ListNamesToCheck??=GetNamesToCheck(eForm,listEFormFields,patient.PatNum);//of the chart before the import
				if(Api.Clinical.ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: allergies and problems in one save, which writes a line in the security log for each list that changed
					progress.ListChanges.AddRange(ImportHealthRouted(eForm,listEFormFields,patient.PatNum,listNotImportedHealth,progress));
				}
				else {
					List<string> listChangesAllergies=ImportAllergies(listEFormFields,eForm.ListEFormFields,patient.PatNum,listNotImportedHealth);
					if(listChangesAllergies.Count>0) {
						SecurityLogs.MakeLogEntry(EnumPermType.PatAllergyListEdit,patient.PatNum,"Auto import from "+strSource+":\r\n"+string.Join("\r\n",listChangesAllergies));
						progress.ListChanges.AddRange(listChangesAllergies);
					}
					List<string> listChangesProblems=ImportProblems(listEFormFields,eForm.ListEFormFields,patient.PatNum,listNotImportedHealth);
					if(listChangesProblems.Count>0) {
						SecurityLogs.MakeLogEntry(EnumPermType.PatProblemListEdit,patient.PatNum,"Auto import from "+strSource+":\r\n"+string.Join("\r\n",listChangesProblems));
						progress.ListChanges.AddRange(listChangesProblems);
					}
				}
				progress.ListNotImported.AddRange(listNotImportedHealth);
				progress.ListNotImported.AddRange(listNamesToCheck);
				progress.IsHealthDone=true;
			}
			listNotImported.AddRange(progress.ListNotImported);
			AddLeftInChart(eForm,patient.PatNum,listNotImported,dictCounts);
			EFormField eFormFieldReferral=listEFormFields.Find(x => x.DbLink=="referredFrom");
			if(eFormFieldReferral!=null && !isRouted) {
				string changeReferral=ImportReferredFrom(patient.PatNum,eFormFieldReferral.ValueString);
				if(changeReferral!="") {
					SecurityLogs.MakeLogEntry(EnumPermType.RefAttachAdd,patient.PatNum,changeReferral+" (auto import from "+strSource+")");
					progress.ListChanges.Add(changeReferral);
				}
			}
			//Ins Pick fields (Open Dental 25.2) make pending insurance, never real plans. Each created row logs its own EFormImport entry. A field that
			//can't be imported (no subscriber ID, conflicting relationship) is left for the manual import, which shows why.
			foreach(EFormField eFormField in listEFormFields.FindAll(x => x.FieldType==EnumEFormFieldType.InsPick && !progress.HashSetInsPicksDone.Contains(x))) {
				List<InsPickImportResult> listInsPickImportResults=ImportInsPickFields(eForm,new List<EFormField> { eFormField },isThrownWithoutAnswer:true,progress.DictInsPendingsAsked);
				progress.ListChanges.AddRange(listInsPickImportResults.FindAll(x => x.IsCreated).Select(x => x.Description));
				progress.HashSetInsPicksDone.Add(eFormField);
			}
			listChangesAll.AddRange(progress.ListChanges);
			LogAutoImport(eForm,strSource,listChangesAll,listNotImported,dictCounts);
			return listChangesAll;
		}

		///<summary>After the import: what the form lacks and the chart still has.</summary>
		private static void AddLeftInChart(EForm eForm,long patNum,List<string> listNotImported,Dictionary<string,int> dictCounts) {
			listNotImported.AddRange(GetBothTexts(eForm,patNum));
			listNotImported.AddRange(GetRemovedTexts(eForm,patNum,dictCounts));
			listNotImported.AddRange(GetMedsLeftTexts(eForm,patNum,dictCounts));
		}

		///<summary>Once, after everything else of the import.</summary>
		private static void LogAutoImport(EForm eForm,string strSource,List<string> listChangesAll,List<string> listNotImported,Dictionary<string,int> dictCounts) {
			if(listChangesAll.Count==0 && listNotImported.Count==0) {
				return;
			}
			//ODOPTS: the entries skipped for EFormImportAllergiesAsOther or EFormImportProblemsAsOther off are listed after the count, not in it.
			string logText="Auto import from "+strSource+": "+listChangesAll.Count+" change(s).";
			if(listNotImported.Count>0) {
				logText+="\r\n"+string.Join("\r\n",listNotImported);
			}
			//READS-SETUP: told to the OpenPMS API in numbers alone. Each thing that it saved has its line already, and the user is shown the names (GetNotImportedMessage).
			List<AuditLeftOut> listLeftOut=GetLeftOut(listNotImported,dictCounts);
			Api.SecurityArea.AuditTrailLines.Enter(new ApiAuditLine { Kind="EFormImported",EFormNum=eForm.EFormNum,Count=listChangesAll.Count,LeftOut=listLeftOut.Count==0 ? null : listLeftOut },
				() => SecurityLogs.MakeLogEntry(EnumPermType.EFormImport,eForm.PatNum,logText));
		}

		///<summary>MA-ROUTE-CHART: the allergy and problem fields through the OpenPMS API. A refusal is reported with what was not imported. Throws ApiException when no answer came: the next
		///try sends the same request with its key, so that what was stored is not added again after somebody took it off the chart. The API itself adds nothing that the patient has.</summary>
		private static List<string> ImportHealthRouted(EForm eForm,List<EFormField> listEFormFields,long patNum,List<string> listNotImported,EFormAutoImportProgress progress) {
			try {
				if(progress.HealthAsked==null) {
					List<string> listLeft=new List<string>();
					progress.HealthAsked=Api.Clinical.HealthImports.MakeEFormAuto(eForm.EFormNum,listEFormFields,
						eForm.ListEFormFields,Allergies.GetAll(patNum,showInactive:false),AllergyDefs.GetAll(includeHidden:true).OrderBy(x => x.IsHidden).ToList(),Diseases.Refresh(patNum,showActiveOnly:true),
						DiseaseDefs.GetDeepCopy().OrderBy(x => x.IsHidden).ToList(),IsAllergiesAsOther(),IsProblemsAsOther(),listLeft);
					progress.ListHealthLeft.AddRange(listLeft);
				}
				listNotImported.AddRange(progress.ListHealthLeft);
				Api.HealthImportResult healthImportResult=Api.Clinical.HealthImports.Import(eForm,patNum,progress.HealthAsked);
				if(healthImportResult==null) {
					return new List<string>();
				}
				listNotImported.AddRange(healthImportResult.NotImported);
				return healthImportResult.Changes;
			}
			catch(Api.ApiException ex) when(!IsToTryAgain(ex)) {
				listNotImported.Add(ex.IsMaybeSaved ? HEALTH_UNSURE+UNSURE : GetHealthRefusedText()+" "+ex.Message);
				return new List<string>();
			}
		}

		///<summary>allergiesNone, allergiesOther and allergy: fields. listEFormFieldsAll is every field of the form; typed-in allergies already covered
		///by an allergy: field are skipped. listNotImported gets a line (GetAllergyNotImportedText) for each typed allergy that matches no allergy in
		///the list while EFormImportAllergiesAsOther is off.</summary>
		private static List<string> ImportAllergies(List<EFormField> listEFormFields,List<EFormField> listEFormFieldsAll,long patNum,
			List<string> listNotImported)
		{
			List<string> listChanges=new List<string>();
			if(!listEFormFields.Exists(x => x.DbLink.In("allergiesNone","allergiesOther") || x.DbLink.StartsWith("allergy:"))) {
				return listChanges;
			}
			listEFormFields=OrderStopsFirst(listEFormFields);
			string allergiesTyped=listEFormFieldsAll.Find(x=>x.DbLink=="allergiesOther")?.ValueString;
			List<string> listStrAllergiesChecks=listEFormFieldsAll.FindAll(x=>x.DbLink.StartsWith("allergy:")).Select(x=>x.DbLink.Substring(8)).ToList();
			List<Allergy> listAllergiesPat=Allergies.GetAll(patNum,showInactive:false);//just active allergies
			List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);//AllergyDefs are not cached
			for(int i=0;i<listEFormFields.Count;i++) {
				EFormField eFormField=listEFormFields[i];
				if(eFormField.DbLink=="allergiesNone") {
					if(eFormField.ValueString!="X" || HealthImportMatch.SaysBoth(listEFormFieldsAll,"allergiesNone")) {
						continue;
					}
					for(int a=0;a<listAllergiesPat.Count;a++) {
						listAllergiesPat[a].StatusIsActive=false;
						Allergies.Update(listAllergiesPat[a]);
						listChanges.Add("Allergy set inactive: "+GetAllergyName(listAllergiesPat[a],listAllergyDefs));
					}
					listAllergiesPat=Allergies.GetAll(patNum,showInactive:false);
					continue;
				}
				if(eFormField.DbLink=="allergiesOther") {
					List<string> listStrsInput=HealthImportMatch.SplitTyped(eFormField.ValueString);
					for(int a=0;a<listStrsInput.Count;a++) {
						if(listStrAllergiesChecks.Contains(listStrsInput[a])) {
							continue;//covered by a checkbox or radio button
						}
						if(HealthImportMatch.HasTypedAllergy(listAllergiesPat,listAllergyDefs,listStrsInput[a])) {
							continue;//the patient has it already
						}
						AllergyDef allergyDef=AllergyDefs.GetForName(listStrsInput[a]);//also a hidden one, whose alerts the patient needs too
						if(allergyDef==null && !IsAllergiesAsOther()) {
							//ODOPTS: EFormImportAllergiesAsOther off, an unmatched allergy is not imported, but it is recorded and shown.
							listNotImported.Add(GetAllergyNotImportedText(listStrsInput[a]));
							continue;
						}
						if(allergyDef==null) {
							//No matching definition: the catch-all "Other" definition, with the typed text in Reaction.
							AllergyDef allergyDefOther=AllergyDefs.GetForName("Other");//also a hidden one, instead of making a second one
							if(allergyDefOther==null) {
								allergyDefOther=new AllergyDef();
								allergyDefOther.Description="Other";
								AllergyDefs.Insert(allergyDefOther);
								listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
							}
							Allergy allergyOther=new Allergy();
							allergyOther.PatNum=patNum;
							allergyOther.AllergyDefNum=allergyDefOther.AllergyDefNum;
							allergyOther.Reaction=listStrsInput[a];
							allergyOther.StatusIsActive=true;
							Allergies.Insert(allergyOther);
							listChanges.Add("Allergy added: Other ("+listStrsInput[a]+")");
							listAllergiesPat=Allergies.GetAll(patNum,showInactive:false);
							continue;
						}
						Allergy allergyMatch=new Allergy();
						allergyMatch.PatNum=patNum;
						allergyMatch.AllergyDefNum=allergyDef.AllergyDefNum;
						allergyMatch.StatusIsActive=true;
						Allergies.Insert(allergyMatch);
						listChanges.Add("Allergy added: "+allergyDef.Description);
						listAllergiesPat=Allergies.GetAll(patNum,showInactive:false);
					}
					continue;
				}
				if(eFormField.DbLink.StartsWith("allergy:")) {
					bool? hasAllergy=GetYesNo(eFormField);
					if(hasAllergy==null) {
						continue;//no answer means no change
					}
					string strAllergy=eFormField.DbLink.Substring(8);
					AllergyDef allergyDef=AllergyDefs.GetForName(strAllergy);//also a hidden one, instead of making a second one of the name
					List<Allergy> listAllergiesSame=HealthImportMatch.FindAllergies(listAllergiesPat,listAllergyDefs,strAllergy);
					if(hasAllergy.Value && listAllergiesSame.Count==0) {
						if(allergyDef==null) {
							//The definition was renamed or never existed in this database. Add it so the answer is kept.
							allergyDef=new AllergyDef();
							allergyDef.Description=strAllergy;
							AllergyDefs.Insert(allergyDef);
							listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
						}
						Allergy allergyPat=new Allergy();
						allergyPat.PatNum=patNum;
						allergyPat.AllergyDefNum=allergyDef.AllergyDefNum;
						allergyPat.StatusIsActive=true;
						Allergies.Insert(allergyPat);
						listChanges.Add("Allergy added: "+allergyDef.Description);
						listAllergiesPat=Allergies.GetAll(patNum,showInactive:false);
					}
					else if(!hasAllergy.Value && listAllergiesSame.Count>0) {
						if(HealthImportMatch.IsTypedToo(strAllergy,allergiesTyped,listStrAllergiesChecks)) {
							continue;//the patient typed it, in another spelling than the box
						}
						if(HealthImportMatch.IsWhichUnknown(strAllergy,listAllergiesSame.Select(x=>x.Reaction))) {
							listNotImported.Add(GetAllergiesNotStoppedText());
							continue;
						}
						foreach(Allergy allergy in listAllergiesSame) {
							allergy.StatusIsActive=false;
							Allergies.Update(allergy);
							listChanges.Add("Allergy set inactive: "+allergyDef.Description);
						}
						listAllergiesPat=Allergies.GetAll(patNum,showInactive:false);
					}
				}
			}
			return listChanges;
		}

		private static string GetAllergyName(Allergy allergy,List<AllergyDef> listAllergyDefs) {
			AllergyDef allergyDef=listAllergyDefs.Find(x => x.AllergyDefNum==allergy.AllergyDefNum);
			if(allergyDef==null) {
				return "#"+allergy.AllergyDefNum;
			}
			if(allergyDef.Description=="Other" && !string.IsNullOrEmpty(allergy.Reaction)) {
				return "Other ("+allergy.Reaction+")";
			}
			return allergyDef.Description;
		}

		///<summary>For allergy: and problem: fields. True for a checked box or a "Y" radio button, false for an unchecked box or "N", null for a
		///radio group with no answer.</summary>
		public static bool? GetYesNo(EFormField eFormField) {
			if(eFormField.ValueString=="X" || eFormField.ValueString=="Y") {
				return true;
			}
			if(eFormField.ValueString=="N") {
				return false;
			}
			if(eFormField.FieldType==EnumEFormFieldType.CheckBox && string.IsNullOrEmpty(eFormField.ValueString)) {
				return false;
			}
			return null;
		}

		///<summary>problemsNone, problemsOther and problem: fields. Same rules as allergies (GetProblemNotImportedText for listNotImported).</summary>
		private static List<string> ImportProblems(List<EFormField> listEFormFields,List<EFormField> listEFormFieldsAll,long patNum,
			List<string> listNotImported)
		{
			List<string> listChanges=new List<string>();
			if(!listEFormFields.Exists(x => x.DbLink.In("problemsNone","problemsOther") || x.DbLink.StartsWith("problem:"))) {
				return listChanges;
			}
			listEFormFields=OrderStopsFirst(listEFormFields);
			string problemsTyped=listEFormFieldsAll.Find(x=>x.DbLink=="problemsOther")?.ValueString;
			List<string> listStrProbsChecks=listEFormFieldsAll.FindAll(x=>x.DbLink.StartsWith("problem:")).Select(x=>x.DbLink.Substring(8)).ToList();
			List<Disease> listDiseasesPat=Diseases.Refresh(patNum,showActiveOnly:true);
			for(int i=0;i<listEFormFields.Count;i++) {
				EFormField eFormField=listEFormFields[i];
				if(eFormField.DbLink=="problemsNone") {
					if(eFormField.ValueString!="X" || HealthImportMatch.SaysBoth(listEFormFieldsAll,"problemsNone")) {
						continue;
					}
					for(int a=0;a<listDiseasesPat.Count;a++) {
						listDiseasesPat[a].ProbStatus=ProblemStatus.Inactive;
						listDiseasesPat[a].DateStop=DateTime.Today.AddDays(-1);//yesterday
						Diseases.Update(listDiseasesPat[a]);
						listChanges.Add("Problem set inactive: "+DiseaseDefs.GetName(listDiseasesPat[a].DiseaseDefNum));
					}
					listDiseasesPat=Diseases.Refresh(patNum,showActiveOnly:true);
					continue;
				}
				if(eFormField.DbLink=="problemsOther") {
					List<string> listStrsInput=HealthImportMatch.SplitTyped(eFormField.ValueString);
					for(int a=0;a<listStrsInput.Count;a++) {
						if(listStrProbsChecks.Contains(listStrsInput[a])) {
							continue;
						}
						if(HealthImportMatch.HasTypedProblem(listDiseasesPat,listStrsInput[a])) {
							continue;//the patient has it already
						}
						DiseaseDef diseaseDef=DiseaseDefs.GetForName(listStrsInput[a]);
						if(diseaseDef==null && !IsProblemsAsOther()) {
							//ODOPTS: EFormImportProblemsAsOther off, an unmatched problem is not imported, but it is recorded and shown.
							listNotImported.Add(GetProblemNotImportedText(listStrsInput[a]));
							continue;
						}
						if(diseaseDef==null) {
							DiseaseDef diseaseDefOther=GetOrInsertDiseaseDef("Other");
							Disease diseaseOther=new Disease();
							diseaseOther.PatNum=patNum;
							diseaseOther.DiseaseDefNum=diseaseDefOther.DiseaseDefNum;
							diseaseOther.PatNote=listStrsInput[a];
							diseaseOther.ProbStatus=ProblemStatus.Active;
							Diseases.Insert(diseaseOther);
							listChanges.Add("Problem added: Other ("+listStrsInput[a]+")");
							listDiseasesPat=Diseases.Refresh(patNum,showActiveOnly:true);
							continue;
						}
						Disease diseaseMatch=new Disease();
						diseaseMatch.PatNum=patNum;
						diseaseMatch.DiseaseDefNum=diseaseDef.DiseaseDefNum;
						diseaseMatch.ProbStatus=ProblemStatus.Active;
						Diseases.Insert(diseaseMatch);
						listChanges.Add("Problem added: "+diseaseDef.DiseaseName);
						listDiseasesPat=Diseases.Refresh(patNum,showActiveOnly:true);
					}
					continue;
				}
				if(eFormField.DbLink.StartsWith("problem:")) {
					bool? hasProblem=GetYesNo(eFormField);
					if(hasProblem==null) {
						continue;
					}
					string strProblem=eFormField.DbLink.Substring(8);
					DiseaseDef diseaseDef=DiseaseDefs.GetForName(strProblem);
					List<Disease> listDiseasesSame=HealthImportMatch.FindProblems(listDiseasesPat,strProblem);
					if(hasProblem.Value && listDiseasesSame.Count==0) {
						if(diseaseDef==null) {
							diseaseDef=GetOrInsertDiseaseDef(strProblem);
						}
						Disease diseasePat=new Disease();
						diseasePat.PatNum=patNum;
						diseasePat.DiseaseDefNum=diseaseDef.DiseaseDefNum;
						diseasePat.ProbStatus=ProblemStatus.Active;
						Diseases.Insert(diseasePat);
						listChanges.Add("Problem added: "+diseaseDef.DiseaseName);
						listDiseasesPat=Diseases.Refresh(patNum,showActiveOnly:true);
					}
					else if(!hasProblem.Value && listDiseasesSame.Count>0) {
						if(HealthImportMatch.IsTypedToo(strProblem,problemsTyped,listStrProbsChecks)) {
							continue;//the patient typed it, in another spelling than the box
						}
						if(HealthImportMatch.IsWhichUnknown(strProblem,listDiseasesSame.Select(x=>x.PatNote))) {
							listNotImported.Add(GetProblemsNotStoppedText());
							continue;
						}
						foreach(Disease disease in listDiseasesSame) {
							disease.ProbStatus=ProblemStatus.Inactive;
							disease.DateStop=DateTime.Today.AddDays(-1);//yesterday
							Diseases.Update(disease);
							listChanges.Add("Problem set inactive: "+diseaseDef.DiseaseName);
						}
						listDiseasesPat=Diseases.Refresh(patNum,showActiveOnly:true);
					}
				}
			}
			return listChanges;
		}

		private static DiseaseDef GetOrInsertDiseaseDef(string diseaseName) {
			DiseaseDef diseaseDef=DiseaseDefs.GetFirstOrDefault(x=>x.DiseaseName==diseaseName);
			if(diseaseDef!=null) {
				return diseaseDef;
			}
			diseaseDef=new DiseaseDef();
			diseaseDef.DiseaseName=diseaseName;
			DiseaseDefs.Insert(diseaseDef);
			Signalods.SetInvalid(InvalidType.Diseases);
			DiseaseDefs.RefreshCache();
			return diseaseDef;
		}

		///<summary>The referral named in a referredFrom answer is attached as "referred from" only when the patient has no referral source yet and
		///exactly one visible referral has that name (first and last, ignoring case). Otherwise nothing changes and the office picks the referral
		///in the import review, as before. Returns a line for the audit trail, or empty string.</summary>
		private static string ImportReferredFrom(long patNum,string strReferral) {
			Referral referral=FindReferredFrom(patNum,strReferral);
			if(referral==null) {
				return "";
			}
			RefAttach refAttach=new RefAttach();
			refAttach.RefType=ReferralType.RefFrom;
			refAttach.ItemOrder=1;
			refAttach.PatNum=patNum;
			refAttach.RefDate=DateTime.Today;
			refAttach.ReferralNum=referral.ReferralNum;
			RefAttaches.Insert(refAttach);
			return GetReferredFromText(referral);
		}

		private static string GetReferredFromText(Referral referral) {
			return "Referred From "+referral.GetNameFL();
		}

		///<summary>The one referral with the typed name, for a patient who has no referral source yet; else null.</summary>
		private static Referral FindReferredFrom(long patNum,string strReferral) {
			if(string.IsNullOrWhiteSpace(strReferral)) {
				return null;
			}
			if(Referrals.GetReferralForPat(patNum)!=null) {
				return null;//the manual import doesn't change an existing referral source either
			}
			string strName=strReferral.Trim();
			List<Referral> listReferrals=Referrals.GetWhere(x => !x.IsHidden && string.Equals(x.GetNameFL().Trim(),strName,StringComparison.OrdinalIgnoreCase));
			return listReferrals.Count==1 ? listReferrals[0] : null;
		}

		///<summary>MA-ROUTE-ROWS (docs/specs/api-patients.md, 7.1): the patient's part of an auto import through importPatientForm, which writes its Audit Trail lines. Returns
		///the changes made. The form is saved already, so a refusal is no error of its save: it is one more line of what was not imported. Throws ApiException when no answer came.</summary>
		public static List<string> ImportPatientRouted(EForm eForm,Patient patient,Patient patientOld,PatientNote patientNote,PatientNote patientNoteOld,
			List<string> listChangesPatient,Referral referral,List<string> listNotImported)
		{
			List<string> listChanges=new List<string>(listChangesPatient);
			PatientFormSave patientFormSave=new PatientFormSave(eForm,PatientFormSource.EFormAuto,eForm.EFormNum,patient,patientOld) { PatientNote=patientNote,
				PatientNoteOld=patientNoteOld,ReferralNum=referral?.ReferralNum??0 };
			PatientFormImported patientFormImported;
			try {
				patientFormImported=PatientImports.ImportForm(patientFormSave);
			}
			catch(ApiException ex) when(!IsToTryAgain(ex) && ex.Code!=PatientImports.CodeOtherRequest) {//only a try after a lost answer gets that one
				ApiLog.Write("MA-ROUTE-ROWS: an eForm's auto import was refused: "+ex.ToLogLine());
				listNotImported.Add(ex.IsMaybeSaved ? PATIENT_UNSURE+UNSURE : PATIENT_REFUSED+ex.Message);
				return new List<string>();
			}
			if(patientFormImported==null) {
				return listChanges;//nothing new
			}
			if(patientFormImported.IsEmailLeftOut) {
				listChanges.RemoveAll(x => x.StartsWith("Email changed from '",StringComparison.Ordinal));
				listNotImported.Add(GetEmailNotImportedText());
			}
			if(patientFormImported.IsReferralAttached) {
				listChanges.Add(GetReferredFromText(referral));
			}
			return listChanges;
		}

		///<summary>The patient's part again, whose answer was lost: nobody knows whether the first try is stored. patientNow: as the chart has them now. A field that is neither as it was then nor as the form has it was
		///entered since, and stays. Without one, the same request goes again with its key: stored, the API only repeats its answer. With one, the rest goes with that key, and an API that knows it says so
		///(idempotency_mismatch), whatever became of the first one: stored, still running, or cut off as the server stopped. The chart tells which: with the form's values there it is stored, and nothing more is to do.
		///Otherwise staff are told to look.</summary>
		private static List<string> ImportPatientAgain(EForm eForm,EFormPatientAsked asked,Patient patientNow,List<string> listNotImported) {
			PatientNote patientNoteNow=PatientNotes.Refresh(patientNow.PatNum,patientNow.Guarantor);
			Patient patient=asked.Patient.Copy();
			PatientNote patientNote=asked.PatientNote.Copy();
			List<string> listEntered=PatientImports.LeaveEnteredSince(patient,asked.PatientOld,patientNow);
			listEntered.AddRange(PatientImports.LeaveEnteredSince(patientNote,asked.PatientNoteOld,patientNoteNow));
			List<string> listChanges=asked.ListChanges.FindAll(x => !listEntered.Exists(y => x.StartsWith(y+" ",StringComparison.Ordinal)));
			if(listEntered.Count>0) {
				ApiLog.Write("MA-ROUTE-FORMS: entered in the chart since eForm "+eForm.EFormNum+" was saved, and left as it is: "+string.Join(", ",listEntered));
			}
			listNotImported.AddRange(asked.ListNotImported);
			try {
				return ImportPatientRouted(eForm,patient,asked.PatientOld,patientNote,asked.PatientNoteOld,listChanges,asked.Referral,listNotImported);
			}
			catch(ApiException ex) when(ex.Code==PatientImports.CodeOtherRequest) {
				(List<string> listAsAsked,List<string> listAsBefore)=PatientImports.CompareWithChart(patient,asked.PatientOld,patientNow);
				(List<string> listAsAskedNote,List<string> listAsBeforeNote)=PatientImports.CompareWithChart(patientNote,asked.PatientNoteOld,patientNoteNow);
				listAsBefore.AddRange(listAsBeforeNote);
				//These say nothing: an address on another chart is left out, and the user may not see the other two.
				listAsBefore.RemoveAll(x => x==nameof(Patient.Email) || (x==nameof(Patient.SSN) && patientNow.IsSsnMasked) || (x==nameof(Patient.Birthdate) && !patientNow.IsBirthdateTold));
				if(listAsAsked.Count+listAsAskedNote.Count==0 || listAsBefore.Count>0) {
					ApiLog.Write("MA-ROUTE-FORMS: it is not known whether the patient's part of eForm "+eForm.EFormNum+" is stored; as before the import: "+string.Join(", ",listAsBefore));
					listNotImported.Add(PATIENT_UNSURE+UNSURE);
					return new List<string>();
				}
				if(patient.Email!=asked.PatientOld.Email && patientNow.Email==asked.PatientOld.Email) {//the API left it out: it is on another chart
					listNotImported.Add(GetEmailNotImportedText());
					return asked.ListChanges.FindAll(x => !x.StartsWith("Email changed from '",StringComparison.Ordinal));
				}
				return asked.ListChanges;
			}
		}

		///<summary>The master-list medication that a typed eForm medication name links to on import: an exact name match (ignoring case) among the
		///medications that are not hidden (Open Dental 25.1, medication.IsHidden). Null if there is none, in which case the import stores the typed name
		///on the patient's medication without a link.</summary>
		public static Medication FindMedicationForImport(string medName) {
			if(string.IsNullOrWhiteSpace(medName)) {
				return null;
			}
			string medNameLower=medName.Trim().ToLower();
			return Medications.GetFirstOrDefault(x => !x.IsHidden && x.MedName.ToLower()==medNameLower);
		}

		#region Ins Pick (Open Dental 25.2)
		///<summary>Works out what importing one Ins Pick field would do, without writing anything. New makes a pending row from the field's child fields
		///(subscriber from the Patient List field, relationship, carrier, phone, group, employer, subscriber ID). Existing "InsSubNum:####" makes a pending
		///row from that subscription unless the patient already has it. Existing "InsPendingNum:####" copies that pending row for this patient. None, and
		///fields hidden by conditional logic, do nothing. A pending row identical to one the patient already has is not made again, so importing a form
		///twice is harmless. Never makes insplan, inssub or patplan rows; only conversion does. Call EFormFields.SetIsHiddenConditFlags first.</summary>
		public static InsPickImportResult GetInsPickImport(EForm eForm,EFormField eFormFieldInsPick,Family family,List<PatPlan> listPatPlans,
			List<InsPending> listInsPendingsPat)
		{
			InsPickImportResult result=new InsPickImportResult();
			result.EFormField=eFormFieldInsPick;
			byte ordinal=EFormInsPick.GetOrdinal(eFormFieldInsPick.DbLink);
			string strSlot=ordinal==0 ? "Ins Pick" : "Ins Pick "+ordinal;
			if(eFormFieldInsPick.IsHiddenCondit) {
				result.Description=strSlot+": hidden, nothing to import";
				return result;
			}
			Patient patient=family.GetPatient(eForm.PatNum);
			if(patient==null) {
				result.Error=strSlot+": the form has no patient";
				return result;
			}
			string valueString=eFormFieldInsPick.ValueString??"";
			InsPending insPending=null;
			if(valueString==EFormInsPick.VALUE_NEW) {
				List<EFormField> listChildren=EFormInsPick.GetChildFields(eFormFieldInsPick,eForm.ListEFormFields).FindAll(x => !x.IsHiddenCondit);
				//Subscriber: the Patient List child, else the patient when the relationship is Self, else a family member named in the SubscriberNameF box.
				Relat? relat=null;
				EFormField eFormFieldRelat=listChildren.Find(x => EFormInsPick.GetInsFieldSuffix(x.DbLink)=="Relat");
				if(eFormFieldRelat!=null && Enum.TryParse(eFormFieldRelat.ValueString,out Relat relatParsed) && Enum.IsDefined(typeof(Relat),relatParsed)) {
					relat=relatParsed;
				}
				long patNumSubscriber=EFormInsPick.GetPatNumPicked(listChildren.Find(x => x.FieldType==EnumEFormFieldType.PatientList));
				if(patNumSubscriber==0 && relat==Relat.Self) {
					patNumSubscriber=patient.PatNum;
				}
				if(patNumSubscriber==0) {
					string nameSub=EFormInsPick.GetChildValue(listChildren,"SubscriberNameF");
					List<Patient> listPatientsNamed=family.ListPats.Where(x => nameSub!=""
						&& (string.Equals((x.FName??"").Trim(),nameSub,StringComparison.OrdinalIgnoreCase)
						|| string.Equals(x.GetNameFL().Trim(),nameSub,StringComparison.OrdinalIgnoreCase))).ToList();
					if(listPatientsNamed.Count==1) {
						patNumSubscriber=listPatientsNamed[0].PatNum;
					}
				}
				if(patNumSubscriber==0) {
					result.Error=strSlot+": no subscriber was picked";
					return result;
				}
				if(family.GetPatient(patNumSubscriber)==null) {
					result.Error=strSlot+": the subscriber is not in the patient's family";
					return result;
				}
				if(relat==null) {
					if(patNumSubscriber!=patient.PatNum) {
						result.Error=strSlot+": no relationship to the subscriber was chosen";
						return result;
					}
					relat=Relat.Self;
				}
				insPending=new InsPending();
				insPending.PatNum=patient.PatNum;
				insPending.PatNumSubscriber=patNumSubscriber;
				insPending.Ordinal=ordinal;
				insPending.Relationship=relat.Value;
				insPending.CarrierName=EFormInsPick.GetChildValue(listChildren,"CarrierName");
				insPending.Phone=EFormInsPick.GetChildValue(listChildren,"CarrierPhone");
				insPending.GroupName=EFormInsPick.GetChildValue(listChildren,"GroupName");
				insPending.GroupNum=EFormInsPick.GetChildValue(listChildren,"GroupNum");
				insPending.Employer=EFormInsPick.GetChildValue(listChildren,"EmployerName");
				insPending.SubscriberID=EFormInsPick.GetChildValue(listChildren,"SubscriberID");
			}
			else if(EFormInsPick.GetInsSubNum(valueString)>0) {
				InsSub insSub=InsSubs.GetOne(EFormInsPick.GetInsSubNum(valueString));
				if(insSub==null) {
					result.Error=strSlot+": the picked insurance no longer exists";
					return result;
				}
				if(listPatPlans.Exists(x => x.InsSubNum==insSub.InsSubNum)) {
					result.Description=strSlot+": the patient already has this insurance";
					return result;
				}
				Patient patientSubscriber=family.GetPatient(insSub.Subscriber)??Patients.GetPat(insSub.Subscriber);
				insPending=InsPendings.CreateFromInsSub(patient.PatNum,insSub,InsPendings.GuessRelationship(patient,patientSubscriber),ordinal);
			}
			else if(EFormInsPick.GetInsPendingNum(valueString)>0) {
				InsPending insPendingSource=InsPendings.GetOne(EFormInsPick.GetInsPendingNum(valueString));
				if(insPendingSource==null) {
					result.Error=strSlot+": the picked pending insurance no longer exists";
					return result;
				}
				if(insPendingSource.PatNum==patient.PatNum) {
					result.Description=strSlot+": the patient already has this pending insurance";
					return result;
				}
				Relat relat=insPendingSource.Relationship;
				if(insPendingSource.PatNumSubscriber==patient.PatNum) {
					relat=Relat.Self;
				}
				else if(relat==Relat.Self) {//the source patient was the subscriber; this patient is not
					Patient patientSubscriber=family.GetPatient(insPendingSource.PatNumSubscriber)??Patients.GetPat(insPendingSource.PatNumSubscriber);
					relat=InsPendings.GuessRelationship(patient,patientSubscriber);
				}
				byte ordinalCopy=ordinal==0 ? insPendingSource.Ordinal : ordinal;
				insPending=InsPendings.CopyForPatient(insPendingSource,patient.PatNum,relat,ordinalCopy);
			}
			else {
				result.Description=strSlot+": None";
				return result;
			}
			InsPendings.Normalize(insPending);
			if(insPending.SubscriberID=="") {
				result.Error=strSlot+": the subscriber ID is blank, so it can't be imported";
				return result;
			}
			string error=InsPendings.Validate(insPending);
			if(error!="") {
				result.Error=strSlot+": "+error;
				return result;
			}
			if(listInsPendingsPat.Exists(x => InsPendings.IsSameForPatient(x,insPending))) {
				result.Description=strSlot+": the same pending insurance is already on file";
				return result;
			}
			result.InsPending=insPending;
			result.Description=strSlot+": pending insurance "+InsPendings.GetDescription(insPending,family);
			return result;
		}

		///<summary>Imports Ins Pick fields of the form (all of them when listEFormFieldsInsPick is null): inserts the pending rows that GetInsPickImport
		///works out and logs each one (EFormImport, "Pending insurance created from eForm #N"). Returns one result per field. isThrownWithoutAnswer: throws ApiException when no answer came, for a caller that
		///tries again: a row that is there by then is found. dictInsPendingsAsked: for such a caller, the rows that its tries before have asked for: the same one goes again with its key, so that one that was stored, and
		///deleted or made a plan by now, is not made anew.</summary>
		public static List<InsPickImportResult> ImportInsPickFields(EForm eForm,List<EFormField> listEFormFieldsInsPick=null,bool isThrownWithoutAnswer=false,Dictionary<EFormField,InsPending> dictInsPendingsAsked=null) {
			List<InsPickImportResult> listResults=new List<InsPickImportResult>();
			if(listEFormFieldsInsPick==null) {
				listEFormFieldsInsPick=eForm.ListEFormFields.FindAll(x => x.FieldType==EnumEFormFieldType.InsPick);
			}
			if(listEFormFieldsInsPick.Count==0 || eForm.PatNum==0) {
				return listResults;
			}
			EFormFields.SetIsHiddenConditFlags(eForm.ListEFormFields);
			Family family=Patients.GetFamily(eForm.PatNum);
			List<PatPlan> listPatPlans=PatPlans.Refresh(eForm.PatNum);
			for(int i=0;i<listEFormFieldsInsPick.Count;i++) {
				List<InsPending> listInsPendingsPat=InsPendings.GetForPat(eForm.PatNum);
				InsPickImportResult result=GetInsPickImport(eForm,listEFormFieldsInsPick[i],family,listPatPlans,listInsPendingsPat);
				if(result.InsPending!=null && dictInsPendingsAsked!=null) {
					if(dictInsPendingsAsked.TryGetValue(listEFormFieldsInsPick[i],out InsPending insPendingAsked)) {
						result.InsPending=insPendingAsked;
					}
					dictInsPendingsAsked[listEFormFieldsInsPick[i]]=result.InsPending;
				}
				if(result.InsPending!=null) {
					try {
						InsertPending(result.InsPending,eForm,eForm.PatNum,family);
					}
					catch(Api.ApiException ex) when(!isThrownWithoutAnswer || !IsToTryAgain(ex)) {//MA-ROUTE-INS: the field stays, for the manual import
						Api.ApiLog.Write("MA-ROUTE-INS: the pending insurance of eForm "+InsuranceCalls.ToText(eForm.EFormNum)+" was not saved: "+ex.ToLogLine());
						result.InsPending=null;
						result.Error=InsuranceCalls.GetUserText(ex);
						listResults.Add(result);
						continue;
					}
					result.IsCreated=true;
				}
				listResults.Add(result);
			}
			return listResults;
		}

		///<summary>One pending insurance that the form asks for, with its line in the Audit Trail: the OpenPMS API writes it with the save, from the form's number. Throws ApiException when it refuses.</summary>
		public static void InsertPending(InsPending insPending,EForm eForm,long patNum,Family family) {
			if(InsPendings.InsertOfEForm(insPending,eForm.EFormNum)) {
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.EFormImport,patNum,"Pending insurance created from eForm #"+eForm.EFormNum
				+" ("+eForm.Description+"): "+InsPendings.GetDescription(insPending,family));
		}
		#endregion Ins Pick (Open Dental 25.2)
	}

	///<summary>What the tries of one form's auto import have done so far (EFormImport.ImportAutoFields). Not thread-safe.</summary>
	public sealed class EFormAutoImportProgress {
		///<summary>The patient's fields, with the referral source when it goes through the OpenPMS API.</summary>
		internal bool IsPatientDone;
		///<summary>Allergies and problems.</summary>
		internal bool IsHealthDone;
		///<summary>What the first try asked for, for the tries after it: its answer may be the only thing that was lost. Null before it.</summary>
		internal EFormPatientAsked PatientAsked;
		internal Api.ImportHealthHistoryRequest HealthAsked;
		internal readonly List<string> ListHealthLeft=new List<string>();
		internal List<string> ListNamesToCheck;
		internal readonly Dictionary<EFormField,InsPending> DictInsPendingsAsked=new Dictionary<EFormField,InsPending>();
		internal readonly HashSet<EFormField> HashSetInsPicksDone=new HashSet<EFormField>();
		internal readonly List<string> ListChanges=new List<string>();
		internal readonly List<string> ListNotImported=new List<string>();
	}

	///<summary>The patient's part of a form's auto import as it was first asked for.</summary>
	internal sealed class EFormPatientAsked {
		public Patient Patient;
		///<summary>As the chart had them before it.</summary>
		public Patient PatientOld;
		public PatientNote PatientNote;
		public PatientNote PatientNoteOld;
		public Referral Referral;
		public List<string> ListChanges;
		public List<string> ListNotImported;
	}

	///<summary>What importing one Ins Pick field did or would do.</summary>
	public class InsPickImportResult {
		public EFormField EFormField;
		///<summary>The pending row that the import makes. Null when there is nothing to make or the field can't be imported.</summary>
		public InsPending InsPending;
		///<summary>True once the row was inserted.</summary>
		public bool IsCreated;
		///<summary>A short line for the user and the audit trail.</summary>
		public string Description="";
		///<summary>Why the field can't be imported. Empty when it can.</summary>
		public string Error="";
	}
}
