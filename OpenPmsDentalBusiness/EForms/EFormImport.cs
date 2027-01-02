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
	///(Open Dental 25.1, eformfield.AutoImport) are written here, without review, by the save that first stores the filled form. By itself the import only fills what is empty in the chart and adds allergies, problems and
	///pending insurance (owner, 2027-01-01: "Only fill gaps and add"). What would replace or stop something waits for a person, who uses Import on the form. Where the server imports (IsImportedByServer), nothing is written here.
	///</summary>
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
		///<summary>As the server says it, which does not tell whether the form showed them to the patient.</summary>
		private const string MEDS_LEFT="Medications left in the chart (they are not on the form): ";
		private const string MEDS_REMOVED="Medications left in the chart (the patient removed them from the form): ";
		private const string ALLERGIES_REMOVED="Allergies left in the chart (the patient removed them from the form): ";
		private const string PROBLEMS_REMOVED="Problems left in the chart (the patient removed them from the form): ";

		///<summary>The starts of the lines of a form that says None and names one too.</summary>
		private const string ALLERGIES_BOTH="Allergies: the form says both None and an allergy";
		private const string PROBLEMS_BOTH="Problems: the form says both None and a problem";

		///<summary>The starts of the lines of an answer that is neither a clear Yes nor a clear No.</summary>
		private const string ALLERGY_UNCLEAR="Allergy not imported, to be decided: ";
		private const string PROBLEM_UNCLEAR="Problem not imported, to be decided: ";

		private const string PATIENT_REFUSED="Patient information not imported: ";
		///<summary>The start of the line of the fields that wait: the chart has something else in them, or in another part of the same address or emergency contact. It begins as PATIENT_REFUSED, whose reason it has in the Audit Trail.</summary>
		private const string PATIENT_WAITING=PATIENT_REFUSED+"to be compared with the chart: ";
		///<summary>The start of the line of the answers that the chart can't hold: no date, no choice of the field.</summary>
		private const string PATIENT_NOT_READABLE=PATIENT_REFUSED+"the form's answer can't be read: ";
		///<summary>The starts of the lines of what the form says No or None to and the chart has.</summary>
		private const string ALLERGIES_DENIED="Allergies left in the chart (the form says that the patient does not have them): ";
		private const string ALLERGIES_NEWER="Allergies not imported (changed in the chart after the form was filled out): ";
		private const string PROBLEMS_NEWER="Problems not imported (changed in the chart after the form was filled out): ";
		private const string PROBLEMS_DENIED="Problems left in the chart (the form says that the patient does not have them): ";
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
			yield return ("AllergiesNotStopped",ALLERGIES_DENIED);
			yield return ("ProblemsNotStopped",PROBLEMS_DENIED);
			yield return ("AllergiesUnmatched",GetAllergyNotImportedText(""));//the OpenPMS API's line of it is the same (importHealthHistory)
			yield return ("ProblemsUnmatched",GetProblemNotImportedText(""));
			yield return ("AllergiesUnmatched",EFormUnlistedTexts.Allergies.NoOther);
			yield return ("AllergiesUnmatched",EFormUnlistedTexts.Allergies.OtherUnsaid);
			yield return ("ProblemsUnmatched",EFormUnlistedTexts.Problems.NoOther);
			yield return ("ProblemsUnmatched",EFormUnlistedTexts.Problems.OtherUnsaid);
			yield return ("AllergiesUnmatched",ALLERGY_UNCLEAR);
			yield return ("ProblemsUnmatched",PROBLEM_UNCLEAR);
			yield return ("AllergyNames",EFormUnlistedTexts.Allergies.AddedAsOther);
			yield return ("ProblemNames",EFormUnlistedTexts.Problems.AddedAsOther);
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
				.Sum(y => dictCounts.TryGetValue(y,out int count) ? count : 1) }).GroupBy(x => x.Reason).Select(x => new AuditLeftOut { Reason=x.Key,Count=x.Sum(y => y.Count) })
				.Where(x => x.Count>0).ToList();
		}

		///<summary>Whether the next try may still get it through. Beside no answer at all: the first request is still running (the transport sends one again at once when the connection breaks), or somebody else is saving
		///the record at this moment. Neither is a refusal of what the form says.</summary>
		private static bool IsToTryAgain(ApiException apiException) {
			return Api.ImagesArea.ImagesCalls.IsWithoutAnswer(apiException) || apiException.IsRecordBusy || apiException.Code=="idempotency_in_progress";
		}

		private static bool IsLeftInChart(string line) {
			return new[] { MEDS_NOT_ON_FORM,MEDS_REMOVED,MEDS_LEFT,ALLERGIES_REMOVED,PROBLEMS_REMOVED,ALLERGIES_BOTH,PROBLEMS_BOTH,ALLERGIES_DENIED,PROBLEMS_DENIED }.Any(x => line.StartsWith(x,StringComparison.Ordinal));
		}

		///<summary>The typed box of allergies or problems, when it is imported by itself. An emptied one too, which GetAutoImportFields leaves out. Null when there is none.</summary>
		private static EFormField GetTypedField(EForm eForm,string dbLink) {
			return eForm.ListEFormFields.Find(x => x.DbLink==dbLink && x.AutoImport && !x.IsHiddenCondit && EFormFieldsAvailable.IsAutoImportAllowed(x.DbLink));
		}

		///<summary>The questions of allergies or problems that are imported by themselves and have neither a Yes nor a No. The form had filled in a Yes for what the chart has (EFormFiller), so the patient took it away. Not "Other", of
		///which nobody knows what it was, nor one that the patient typed as well.</summary>
		private static List<string> GetNamesCleared(EForm eForm,string linkOther,string linkOne) {
			string typed=HealthImportMatch.GetTyped(eForm.ListEFormFields,linkOther);
			return eForm.ListEFormFields.FindAll(x => x.DbLink.StartsWith(linkOne,StringComparison.Ordinal) && x.FieldType==EnumEFormFieldType.RadioButtons && x.AutoImport && !x.IsHiddenCondit
				&& EFormFieldsAvailable.IsAutoImportAllowed(x.DbLink) && string.IsNullOrWhiteSpace(x.ValueString) && EFormYesNo.CanShowYesOfChart(x)).ConvertAll(x => x.DbLink.Substring(linkOne.Length))
				.FindAll(x => !HealthImportMatch.IsSameName(x,HealthImportMatch.OTHER) && !HealthImportMatch.IsTypedToo(x,typed));
		}

		///<summary>What None or a No of the form would stop: a line for the allergies and one for the problems. The import by itself stops nothing. Not what the patient typed too, nor a No to "Other" of a patient with several,
		///which has a line of its own. Call after the import.</summary>
		private static List<string> GetDeniedTexts(EForm eForm,long patNum,Dictionary<string,int> dictCounts,out List<Allergy> listAllergiesDenied,out List<Disease> listDiseasesDenied) {
			List<string> listLines=new List<string>();
			List<EFormField> listEFormFields=eForm.ListEFormFields.FindAll(x => IsAutoImportField(x));
			List<T> GetDenied<T>(string linkNone,string linkOther,string linkOne,Func<List<T>> funcGetActive,Func<List<T>,string,List<T>> funcFind,Func<T,string> funcGetText) {
				List<string> listNames=listEFormFields.FindAll(x => x.DbLink.StartsWith(linkOne,StringComparison.Ordinal) && GetYesNo(x)==false).ConvertAll(x => x.DbLink.Substring(linkOne.Length));
				bool isNone=listEFormFields.Exists(x => x.DbLink==linkNone && EFormYesNo.IsNone(x)) && !HealthImportMatch.SaysBoth(eForm.ListEFormFields,linkNone);
				if(!isNone && listNames.Count==0) {
					return new List<T>();
				}
				List<T> listActive=funcGetActive();
				if(isNone) {
					return listActive;
				}
				string typed=HealthImportMatch.GetTyped(eForm.ListEFormFields,linkOther);
				return listNames.Where(x => !HealthImportMatch.IsTypedToo(x,typed)).SelectMany(x => {
					List<T> listSame=funcFind(listActive,x);
					return HealthImportMatch.IsWhichUnknown(x,listSame.Select(funcGetText)) ? new List<T>() : listSame;
				}).Distinct().ToList();
			}
			void AddLine(string start,List<string> listNames) {
				if(listNames.Count>0) {
					listLines.Add(start+string.Join("; ",listNames));
					dictCounts[listLines.Last()]=listNames.Count;
				}
			}
			List<AllergyDef> listAllergyDefs=listEFormFields.Exists(x => x.DbLink=="allergiesNone" || x.DbLink.StartsWith("allergy:",StringComparison.Ordinal)) ? AllergyDefs.GetAll(includeHidden:true) : new List<AllergyDef>();
			listAllergiesDenied=GetDenied("allergiesNone","allergiesOther","allergy:",() => Allergies.GetAll(patNum,showInactive:false),
				(list,name) => HealthImportMatch.FindAllergies(list,listAllergyDefs,name),x => x.Reaction);
			AddLine(ALLERGIES_DENIED,NameLikeness.GetNames(listAllergiesDenied,listAllergyDefs));
			listDiseasesDenied=GetDenied("problemsNone","problemsOther","problem:",() => Diseases.Refresh(patNum,showActiveOnly:true),HealthImportMatch.FindProblems,x => x.PatNote);
			AddLine(PROBLEMS_DENIED,NameLikeness.GetNames(listDiseasesDenied));
			return listLines;
		}

		///<summary>A line for the allergies and one for the problems when the form says both None and an entry, and what None would have stopped. Call after the import.</summary>
		private static List<string> GetBothTexts(EForm eForm,long patNum) {
			List<string> listLines=new List<string>();
			bool IsBoth(string linkNone) => eForm.ListEFormFields.Exists(x => x.DbLink==linkNone && IsAutoImportField(x)) && HealthImportMatch.SaysBoth(eForm.ListEFormFields,linkNone);
			void AddLine(string start,List<string> listNames) => listLines.Add(start+(listNames.Count==0 ? "" : ". Left in the chart: "+string.Join("; ",listNames)));
			if(IsBoth("allergiesNone")) {
				List<string> listNamed=HealthImportMatch.GetNamed(eForm.ListEFormFields,"allergiesNone",isHiddenToo:false,isUnclearToo:true);
				List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
				AddLine(ALLERGIES_BOTH,NameLikeness.GetNames(Allergies.GetAll(patNum,showInactive:false)
					.FindAll(x => !HealthImportMatch.IsNamed(listNamed,listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)?.Description,x.Reaction)),listAllergyDefs));
			}
			if(IsBoth("problemsNone")) {
				List<string> listNamed=HealthImportMatch.GetNamed(eForm.ListEFormFields,"problemsNone",isHiddenToo:false,isUnclearToo:true);
				AddLine(PROBLEMS_BOTH,NameLikeness.GetNames(Diseases.Refresh(patNum,showActiveOnly:true)
					.FindAll(x => !HealthImportMatch.IsNamed(listNamed,DiseaseDefs.GetName(x.DiseaseDefNum),x.PatNote))));
			}
			return listLines;
		}

		///<summary>What the patient took off the typed boxes of a form that is imported by itself, and the questions whose Yes they took away. Nothing is stopped by it: the staff learn it, and choose. Call after the import: what None or a No is about
		///has been named already (GetDeniedTexts).</summary>
		private static List<string> GetRemovedTexts(EForm eForm,long patNum,Dictionary<string,int> dictCounts,List<Allergy> listAllergiesNamed,List<Disease> listDiseasesNamed) {
			List<string> listLines=new List<string>();
			List<string> GetChecks(string link) => eForm.ListEFormFields.FindAll(x => x.DbLink.StartsWith(link,StringComparison.Ordinal)).ConvertAll(x => x.DbLink.Substring(link.Length));
			void AddLine(string start,List<string> listNames) {
				if(listNames.Count>0) {
					listLines.Add(start+string.Join("; ",listNames));
					dictCounts[listLines.Last()]=listNames.Count;
				}
			}
			EFormField eFormFieldAllergies=GetTypedField(eForm,"allergiesOther");
			List<string> listAllergiesCleared=GetNamesCleared(eForm,"allergiesOther","allergy:");
			if(eFormFieldAllergies!=null || listAllergiesCleared.Count>0) {
				List<string> listChecks=GetChecks("allergy:");
				List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
				bool IsTakenOff(string name,string words) => listAllergiesCleared.Exists(x => HealthImportMatch.IsSameName(x,name))
					|| (eFormFieldAllergies!=null && HealthImportMatch.IsNotTyped(HealthImportMatch.GetTyped(eForm.ListEFormFields,"allergiesOther"),listChecks,name,words));
				AddLine(ALLERGIES_REMOVED,NameLikeness.GetNames(Allergies.GetAll(patNum,showInactive:false).FindAll(x => !listAllergiesNamed.Exists(y => y.AllergyNum==x.AllergyNum) && HealthImportMatch.WasShown(eForm,x.DateTStamp)
					&& IsTakenOff(listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)?.Description,x.Reaction)),listAllergyDefs));
			}
			EFormField eFormFieldProblems=GetTypedField(eForm,"problemsOther");
			List<string> listProblemsCleared=GetNamesCleared(eForm,"problemsOther","problem:");
			if(eFormFieldProblems!=null || listProblemsCleared.Count>0) {
				bool IsTakenOff(string name,string words) => listProblemsCleared.Exists(x => HealthImportMatch.IsSameName(x,name))
					|| (eFormFieldProblems!=null && HealthImportMatch.IsNotTyped(HealthImportMatch.GetTyped(eForm.ListEFormFields,"problemsOther"),GetChecks("problem:"),name,words));
				PatientsOwnWords patientsOwnWords=new PatientsOwnWords(patNum);
				AddLine(PROBLEMS_REMOVED,NameLikeness.GetNames(Diseases.Refresh(patNum,showActiveOnly:true).FindAll(x => !listDiseasesNamed.Exists(y => y.DiseaseNum==x.DiseaseNum)
					&& HealthImportMatch.WasShown(eForm,x.DateTStamp)
					&& IsTakenOff(DiseaseDefs.GetName(x.DiseaseDefNum),x.PatNote)
					&& (!OtherEntryConverts.IsOtherProblem(x) || patientsOwnWords.IsProblem(x.PatNote)))));//EFormFiller shows the patient no note of the staff
			}
			return listLines;
		}

		///<summary>An import by itself never stops or adds a medication. The staff learn which ones the patient took off the list, and which ones the form had not shown and the patient did not
		///name.</summary>
		private static List<string> GetMedsLeftTexts(EForm eForm,long patNum,Dictionary<string,int> dictCounts) {
			List<string> listLines=new List<string>();
			EFormField eFormField=EFormMedList.GetFirst(eForm.ListEFormFields,out List<EFormMed> listEFormMeds,out bool isList);
			if(eFormField==null || eFormField.IsHiddenCondit || !isList) {
				return listLines;//no list, one that was never filled in, or text: it says nothing of what is not on it
			}
			EFormMedListLayout eFormMedListLayout=EFormMedListLayout.Deserialize(eFormField.ValueLabel);
			if(!eFormMedListLayout.ImportCol1) {
				return listLines;
			}
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patNum,includeDiscontinued:false);
			List<string> listNames=NameLikeness.GetNames(listMedicationPats);
			HealthImportMatch.MatchMeds(Enumerable.Range(0,listNames.Count).Select(x => (listNames[x],listMedicationPats[x].PatNote)).ToList(),
				listEFormMeds,out List<EFormMedMatch> listEFormMedMatches);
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
			List<string> listNamesAllergies=new List<string>();
			List<string> listNamesProblems=new List<string>();
			MakeHealthRequest(eForm,listEFormFields,patNum,new List<string>(),listNamesAllergies,listNamesProblems);
			AddNamesToCheck(listLines,"allergy",listNamesAllergies,() => HealthNames.ForAllergies(Allergies.GetAll(patNum,showInactive:true),AllergyDefs.GetAll(includeHidden:true)));
			AddNamesToCheck(listLines,"problem",listNamesProblems,() => HealthNames.ForProblems(Diseases.Refresh(patNum,showActiveOnly:false)));
			return listLines;
		}

		///<summary>What of the form's allergies and problems goes into the chart (HealthImports.MakeEFormAuto), by the patient's chart and the practice's lists as they are now.</summary>
		private static Api.ImportHealthHistoryRequest MakeHealthRequest(EForm eForm,List<EFormField> listEFormFields,long patNum,List<string> listNotImported,List<string> listNamesAllergies=null,
			List<string> listNamesProblems=null)
		{
			return Api.Clinical.HealthImports.MakeEFormAuto(eForm.EFormNum,listEFormFields,eForm.ListEFormFields,Allergies.GetAll(patNum,showInactive:false),
				AllergyDefs.GetAll(includeHidden:true).OrderBy(x => x.IsHidden).ToList(),Diseases.Refresh(patNum,showActiveOnly:true),DiseaseDefs.GetDeepCopy().OrderBy(x => x.IsHidden).ToList(),
				IsAllergiesAsOther(),IsProblemsAsOther(),listNotImported,listNamesAllergies,listNamesProblems);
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
			List<string> listWaiting=listNotImported.FindAll(x => new[] { PATIENT_WAITING,ALLERGIES_NEWER,PROBLEMS_NEWER }.Any(y => x.StartsWith(y,StringComparison.Ordinal)));
			List<string> listAsOther=listNotImported.FindAll(x => IsAddedAsOther(x));
			List<string> listUnclear=listNotImported.FindAll(x => x.StartsWith(ALLERGY_UNCLEAR,StringComparison.Ordinal) || x.StartsWith(PROBLEM_UNCLEAR,StringComparison.Ordinal));
			if(listUnclear.Count>0) {
				listMessages.Add(Lans.g("EFormImport","The form's answer to these is neither a clear Yes nor a clear No:")+"\r\n"+string.Join("\r\n",listUnclear)+"\r\n"
					+Lans.g("EFormImport","Ask the patient, then use Import on the form to decide."));
			}
			listMessages.Add(GetSkippedMessage(listNotImported.FindAll(x => !listNamesToCheck.Contains(x) && !listLeftInChart.Contains(x) && !listWaiting.Contains(x) && !listAsOther.Contains(x) && !listUnclear.Contains(x))));
			if(listAsOther.Count>0) {
				listMessages.Add(Lans.g("EFormImport","The practice's list does not have these names. They are in the chart as Other, in the patient's words:")+"\r\n"+string.Join("\r\n",listAsOther)+"\r\n"
					+Lans.g("EFormImport","Open each one in the patient's medical history and use Convert to put it under its right name."));
			}
			if(listWaiting.Count>0) {
				listMessages.Add(string.Join("\r\n",listWaiting)+"\r\n"+Lans.g("EFormImport","Compare the two, then use Import on the form for what the chart is to have."));
			}
			if(listNamesToCheck.Count>0) {
				listMessages.Add(Lans.g("EFormImport","These names may be misspelled, or be in the chart twice:")+"\r\n"+string.Join("\r\n",listNamesToCheck));
			}
			if(listLeftInChart.Count>0) {
				listMessages.Add(string.Join("\r\n",listLeftInChart)+"\r\n"+Lans.g("EFormImport","Ask the patient, then use Import on the form to stop the ones that no longer apply."));
			}
			return string.Join("\r\n\r\n",listMessages.Where(x => x!=""));
		}

		private static bool IsAddedAsOther(string line) {
			return line.StartsWith(EFormUnlistedTexts.Allergies.AddedAsOther,StringComparison.Ordinal) || line.StartsWith(EFormUnlistedTexts.Problems.AddedAsOther,StringComparison.Ordinal);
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

		#region Import by the server (EFORM-SERVER)
		///<summary>Whether the practice's server takes the answers of a new form over by itself: it fills what is empty in the chart and adds allergies and problems, and an alert tells what waits for a person. Then the program
		///imports nothing by itself. False for capabilities that are not known.</summary>
		public static bool IsImportedByServer(Api.SystemCapabilities systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,"/eforms","ImportsUnasked");
		}

		///<summary>Whether the server imports a stored form by itself when it is asked to (ImportFromForm).</summary>
		public static bool IsImportedFromForm(Api.SystemCapabilities systemCapabilities) {
			return IsImportedByServer(systemCapabilities) || (systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,"/eforms","ImportsByItself"));
		}

		///<summary>Asks the server to import the form as it stored it, by the same rule as ImportAutoFields, and returns the lines of what waits for a person (GetNotImportedMessage). It imports once: asked again, or when it
		///did it unasked, it only says what waits. Throws ApiException.</summary>
		public static List<string> ImportFromForm(EForm eForm) {
			return GetTextsOfWaits(PatientImports.ImportFromForm(eForm.PatNum,eForm.EFormNum),eForm.ListEFormFields);
		}

		///<summary>The lines of what waits, as ImportAutoFields has them. Not of answers that the practice did not set to import by themselves: Import on the form is for those, as ever.</summary>
		public static List<string> GetTextsOfWaits(List<PatientFormWaiting> listWaits,List<EFormField> listEFormFields) {
			List<string> listFieldNames=new List<string>();
			List<string> listLines=new List<string>();
			Dictionary<string,List<string>> dictNames=new Dictionary<string,List<string>>();
			void AddName(string start,string name) {
				if(!dictNames.ContainsKey(start)) {
					dictNames.Add(start,new List<string>());
				}
				dictNames[start].Add(name);
			}
			foreach(PatientFormWaiting wait in listWaits) {
				string link=listEFormFields.Find(x => x.EFormFieldNum==wait.EFormFieldNum)?.DbLink??"";
				bool isAllergy=wait.AllergyNum!=0 || link.StartsWith("allerg",StringComparison.Ordinal);
				bool isProblem=wait.DiseaseNum!=0 || link.StartsWith("problem",StringComparison.Ordinal);
				switch(wait.Reason) {
					case "by_hand":
						string textUnclear=listEFormFields.FindAll(x => x.EFormFieldNum==wait.EFormFieldNum).ConvertAll(x => GetUnclearText(x)).Find(x => x!=null);
						EFormField eFormFieldNo=listEFormFields.Find(x => (isAllergy || isProblem) && wait.Name!="" && HealthImportMatch.IsNoAndTyped(x,isAllergy ? "allergy:" : "problem:",
							HealthImportMatch.GetTyped(listEFormFields,isAllergy ? "allergiesOther" : "problemsOther")) && HealthImportMatch.IsSameName(x.DbLink.Substring(x.DbLink.IndexOf(':')+1),wait.Name));
						textUnclear??=eFormFieldNo==null ? null : GetNoAndTypedText(eFormFieldNo);
						if(textUnclear!=null) {
							listLines.Add(textUnclear);
						}
						break;
					case "would_overwrite":
					case "differs":
					case "belongs_together":
						if(isAllergy || isProblem) {
							AddName(isAllergy ? ALLERGIES_DENIED : PROBLEMS_DENIED,wait.Name);
						}
						else {
							listFieldNames.Add(link);
						}
						break;
					case "newer_in_chart"://staff made it inactive since, or wrote another value
						if(isAllergy || isProblem) {
							AddName(isAllergy ? ALLERGIES_NEWER : PROBLEMS_NEWER,wait.Name);
						}
						else {
							listFieldNames.Add(link);
						}
						break;
					case "would_make_inactive":
					case "none_while_active":
						AddName(isAllergy ? ALLERGIES_DENIED : PROBLEMS_DENIED,wait.Name);
						break;
					case "not_on_form":
						AddName(isAllergy ? ALLERGIES_REMOVED : isProblem ? PROBLEMS_REMOVED : MEDS_LEFT,wait.Name);
						break;
					case "none_and_named":
						listLines.Add(isAllergy ? ALLERGIES_BOTH : PROBLEMS_BOTH);
						break;
					case "other":
						EFormUnlistedTexts eFormUnlistedTexts=isAllergy ? EFormUnlistedTexts.Allergies : EFormUnlistedTexts.Problems;
						EFormField eFormField=listEFormFields.Find(x => x.EFormFieldNum==wait.EFormFieldNum);
						listLines.Add(eFormField!=null && GetYesNo(eFormField)!=false ? eFormUnlistedTexts.OtherUnsaid : eFormUnlistedTexts.NotStopped);//a Yes, or the word in the typed list; else a No
						break;
					case "not_in_list":
					case "almost_in_list":
						listLines.Add(wait.AllergyNum!=0 ? EFormUnlistedTexts.Allergies.AddedAsOther+wait.Name : wait.DiseaseNum!=0 ? EFormUnlistedTexts.Problems.AddedAsOther+wait.Name
							: (isAllergy ? "Allergy" : "Problem")+" not imported (the list has no such name): "+wait.Name);
						break;
					case "email_on_other_chart":
						listLines.Add(GetEmailNotImportedText());
						break;
					case "insurance_incomplete":
					case "insurance_gone":
						listLines.Add("Insurance not imported"+(wait.Name=="" ? "" : ": "+wait.Name));
						break;
					default://an answer that could not be read, a medication, and what a later server says
						listLines.Add("Not imported: "+(wait.Name!="" ? wait.Name : link!="" ? link : "an answer of the form")+(wait.Reason=="" ? "" : " ("+wait.Reason.Replace('_',' ')+")"));
						break;
				}
			}
			if(listFieldNames.Count>0) {
				listLines.Insert(0,PATIENT_WAITING+string.Join(", ",listFieldNames.Distinct()));
			}
			listLines.AddRange(dictNames.Select(x => x.Key+string.Join("; ",x.Value.Distinct())));
			return listLines.Distinct().ToList();
		}
		#endregion Import by the server (EFORM-SERVER)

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

		///<summary>The fields of the form that auto import would write. Of two fields for one thing the first counts, as in the import window; but of typed allergies or problems each does. Sets the conditional-logic flags on the form's fields.</summary>
		public static List<EFormField> GetAutoImportFields(EForm eForm) {
			EFormFields.SetIsHiddenConditFlags(eForm.ListEFormFields,eForm.DateTimeShown);
			List<EFormField> listAnswers=GetAnswers(eForm);
			return eForm.ListEFormFields.FindAll(x => IsAutoImportField(x) && (x.DbLink=="allergiesOther" || x.DbLink=="problemsOther" || !listAnswers.Exists(y => y.DbLink==x.DbLink) || listAnswers.Contains(x)));
		}

		///<summary>The fields that showed and have an answer, whether they import by themselves or not; of two with the same link the first. Call EFormFields.SetIsHiddenConditFlags first.</summary>
		private static List<EFormField> GetAnswers(EForm eForm) {
			return eForm.ListEFormFields.FindAll(x => !x.IsHiddenCondit && !string.IsNullOrEmpty(x.DbLink) && !string.IsNullOrWhiteSpace(x.ValueString)).GroupBy(x => x.DbLink).Select(x => x.First()).ToList();
		}

		///<summary>The fields of the patient whose answer says nothing that the chart can hold: no date, or no choice of the field.</summary>
		private static List<string> GetNamesNotReadable(List<EFormField> listEFormFields) {
			bool IsReadable(EFormField eFormField) {
				string value=eFormField.ValueString;
				switch(eFormField.DbLink) {
					case "Birthdate":
						return PIn.Date(value).Year>=1880;
					case "Gender":
						return Enum.TryParse(value,out PatientGender patientGender) && Enum.IsDefined(typeof(PatientGender),patientGender);
					case "Position":
						return Enum.TryParse(value,out PatientPosition patientPosition) && Enum.IsDefined(typeof(PatientPosition),patientPosition);
					case "PreferConfirmMethod":
					case "PreferContactMethod":
					case "PreferRecallMethod":
						return TryParseContactMethod(value,out ContactMethod _);
					case "StudentStatus":
						return value.In("N","P","F");
					default:
						return true;
				}
			}
			return listEFormFields.FindAll(x => !IsReadable(x)).ConvertAll(x => x.DbLink);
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
							ssn=new string(ssn.Where(x => x!='-' && !char.IsWhiteSpace(x)).ToArray());//stored without punctuation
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

		///<summary>The import by itself replaces nothing: puts back each field in which the chart has something else, and returns their names. An address is one thing, and so are an emergency contact's name and phone: when one
		///part waits, all of it does, so that no address is put together of two. A part waits when the chart has something else in it, and when the practice did not set it to import by itself and the chart doesn't have that answer
		///(listAnswers: all answers of the form). All of it waits, too, while the chart has a street that the form doesn't give: an empty city beside it may be another address's. Without a
		///street in the chart the form has to give all parts that are there. So it is with the name of the emergency contact. What differs only in capitals, blanks or the punctuation of a number is the same: the chart's stays, and nothing waits. listSame: the names of those.</summary>
		private static List<string> KeepWhatTheChartHas(Patient patient,Patient patientOld,PatientNote patientNote,PatientNote patientNoteOld,List<EFormField> listAnswers,out List<string> listSame) {
			List<string> listKept=new List<string>();
			List<string> listFieldsSame=new List<string>();
			void KeepAsOne(string nameFirst,Dictionary<string,string> dictChart,params (string name,bool hasOld,bool isChanged,Action actionPutBack)[] arrayFields) {
				bool IsAsInChart(EFormField eFormField) {
					return IsSameAnswer(dictChart[eFormField.DbLink],eFormField.ValueString,isNumber:eFormField.DbLink=="ICEPhone");
				}
				List<EFormField> listParts=listAnswers.FindAll(x => dictChart.ContainsKey(x.DbLink));
				List<string> listNamesByHand=listParts.FindAll(x => !IsAutoImportField(x) && !IsAsInChart(x)).ConvertAll(x => x.DbLink);
				//The street, or the contact's name, says which address or whose number it is. Where the chart has none of these, the form has to say everything that is there.
				List<string> listNamesToSay=dictChart.Where(x => !string.IsNullOrWhiteSpace(x.Value)).Select(x => x.Key).ToList();
				if(listNamesToSay.Contains(nameFirst)) {
					listNamesToSay=new List<string> { nameFirst };
				}
				bool isAnotherOne=listNamesToSay.Exists(x => !listParts.Exists(y => y.DbLink==x && IsAsInChart(y)));
				if(!arrayFields.Any(x => x.isChanged) || (listNamesByHand.Count==0 && !isAnotherOne && !arrayFields.Any(x => x.hasOld && x.isChanged))) {
					return;
				}
				foreach((string name,bool hasOld,bool isChanged,Action actionPutBack) in arrayFields.Where(x => x.isChanged || listNamesByHand.Contains(x.name))) {
					if(isChanged) {
						actionPutBack();
					}
					listKept.Add(name);
				}
			}
			void Keep((string,bool,bool,Action) field) {
				KeepAsOne("",new Dictionary<string,string>(),field);
			}
			(string,bool,bool,Action) Text(string name,string valueOld,string valueNew,Action<string> actionSet,bool isNumber=false) {
				bool isChanged=(valueOld??"")!=(valueNew??"");
				if(isChanged && !string.IsNullOrWhiteSpace(valueOld) && IsSameAnswer(valueOld,valueNew,isNumber)) {
					actionSet(valueOld);
					listFieldsSame.Add(name);
					isChanged=false;
				}
				return (name,!string.IsNullOrWhiteSpace(valueOld),isChanged,() => actionSet(valueOld));
			}
			(string,bool,bool,Action) Choice<T>(string name,T valueOld,T valueNew,T valueNone,Action<T> actionSet) where T:struct {
				return (name,!valueOld.Equals(valueNone),!valueOld.Equals(valueNew),() => actionSet(valueOld));
			}
			Keep(Text("LName",patientOld.LName,patient.LName,x => patient.LName=x));
			Keep(Text("FName",patientOld.FName,patient.FName,x => patient.FName=x));
			Keep(Text("MiddleI",patientOld.MiddleI,patient.MiddleI,x => patient.MiddleI=x));
			Keep(Text("Preferred",patientOld.Preferred,patient.Preferred,x => patient.Preferred=x));
			KeepAsOne("Address",new Dictionary<string,string> { ["Address"]=patientOld.Address,["Address2"]=patientOld.Address2,["City"]=patientOld.City,["State"]=patientOld.State,["Zip"]=patientOld.Zip },
				Text("Address",patientOld.Address,patient.Address,x => patient.Address=x),Text("Address2",patientOld.Address2,patient.Address2,x => patient.Address2=x),
				Text("City",patientOld.City,patient.City,x => patient.City=x),Text("State",patientOld.State,patient.State,x => patient.State=x),Text("Zip",patientOld.Zip,patient.Zip,x => patient.Zip=x));
			Keep(Text("HmPhone",patientOld.HmPhone,patient.HmPhone,x => patient.HmPhone=x,isNumber:true));
			Keep(Text("WirelessPhone",patientOld.WirelessPhone,patient.WirelessPhone,x => patient.WirelessPhone=x,isNumber:true));
			Keep(Text("WkPhone",patientOld.WkPhone,patient.WkPhone,x => patient.WkPhone=x,isNumber:true));
			Keep(Text("Email",patientOld.Email,patient.Email,x => patient.Email=x));
			KeepAsOne("ICEName",new Dictionary<string,string> { ["ICEName"]=patientNoteOld.ICEName,["ICEPhone"]=patientNoteOld.ICEPhone },
				Text("ICEName",patientNoteOld.ICEName,patientNote.ICEName,x => patientNote.ICEName=x),Text("ICEPhone",patientNoteOld.ICEPhone,patientNote.ICEPhone,x => patientNote.ICEPhone=x,isNumber:true));
			Keep(Text("StudentStatus",patientOld.StudentStatus,patient.StudentStatus,x => patient.StudentStatus=x));
			Keep(Text("SSN",patientOld.SsnShown,patient.SsnShown,x => patient.SSN=x,isNumber:true));//a masked one is one that the chart has
			//Of a birth date that this user may not see, nobody knows here whether the chart has one.
			Keep(("Birthdate",!patientOld.IsBirthdateTold || patientOld.Birthdate.Year>=1880,patient.IsBirthdateTold && (!patientOld.IsBirthdateTold || patient.Birthdate.Date!=patientOld.Birthdate.Date),
				() => patient.Birthdate=patientOld.IsBirthdateTold ? patientOld.Birthdate : DateTime.MinValue));
			Keep(Choice("Gender",patientOld.Gender,patient.Gender,PatientGender.Unknown,x => patient.Gender=x));
			//Single is what every new chart has, so it may be nobody's answer. It is still one that staff can have chosen.
			Keep(("Position",true,patientOld.Position!=patient.Position,() => patient.Position=patientOld.Position));
			Keep(Choice("PreferConfirmMethod",patientOld.PreferConfirmMethod,patient.PreferConfirmMethod,ContactMethod.None,x => patient.PreferConfirmMethod=x));
			Keep(Choice("PreferContactMethod",patientOld.PreferContactMethod,patient.PreferContactMethod,ContactMethod.None,x => patient.PreferContactMethod=x));
			Keep(Choice("PreferRecallMethod",patientOld.PreferRecallMethod,patient.PreferRecallMethod,ContactMethod.None,x => patient.PreferRecallMethod=x));
			listSame=listFieldsSame;
			return listKept;
		}

		///<summary>Two answers that differ only in capitals and blanks. isNumber: also in the punctuation of a phone number or a Social Security number.</summary>
		private static bool IsSameAnswer(string value1,string value2,bool isNumber) {
			string Simplify(string value) {
				return string.Join(" ",(value??"").Split((char[])null,StringSplitOptions.RemoveEmptyEntries));
			}
			string GetDigits(string value) {
				return new string((value??"").Where(x => x>='0' && x<='9').ToArray());
			}
			if(string.Equals(Simplify(value1),Simplify(value2),StringComparison.OrdinalIgnoreCase)) {
				return true;
			}
			//Letters are not punctuation: an extension, or the X of a masked number.
			return isNumber && GetDigits(value1)!="" && GetDigits(value1)==GetDigits(value2) && !value1.Concat(value2).Any(x => char.IsLetter(x));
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
			if(listEFormFields.Count==0 && GetTypedField(eForm,"allergiesOther")==null && GetTypedField(eForm,"problemsOther")==null && GetNamesCleared(eForm,"allergiesOther","allergy:").Count==0
				&& GetNamesCleared(eForm,"problemsOther","problem:").Count==0)
			{
				return listChangesAll;
			}
			Patient patientOld=Patients.GetPat(eForm.PatNum);
			if(patientOld==null) {
				return listChangesAll;
			}
			string strSource="eForm #"+eForm.EFormNum+" ("+eForm.Description+")";
			Dictionary<string,int> dictCounts=new Dictionary<string,int>();
			if(listEFormFields.Count==0) {//only a typed box that the patient emptied, or a question whose answer they took away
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
				List<string> listWaiting=KeepWhatTheChartHas(patient,patientOld,patientNote,patientNoteOld,GetAnswers(eForm),out List<string> listSame);
				listChangesPatient.RemoveAll(x => listWaiting.Concat(listSame).Any(y => x.StartsWith(y+" ",StringComparison.Ordinal)));
				if(listWaiting.Count>0) {
					listNotImportedPatient.Add(PATIENT_WAITING+string.Join(", ",listWaiting));
				}
				List<string> listNotReadable=GetNamesNotReadable(listEFormFields);
				if(listNotReadable.Count>0) {
					listNotImportedPatient.Add(PATIENT_NOT_READABLE+string.Join(", ",listNotReadable));
				}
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
					Api.ImportHealthHistoryRequest request=MakeHealthRequest(eForm,listEFormFields,patient.PatNum,listNotImportedHealth);
					List<string> listChangesAllergies=ImportAllergies(request,patient.PatNum);
					if(listChangesAllergies.Count>0) {
						SecurityLogs.MakeLogEntry(EnumPermType.PatAllergyListEdit,patient.PatNum,"Auto import from "+strSource+":\r\n"+string.Join("\r\n",listChangesAllergies));
						progress.ListChanges.AddRange(listChangesAllergies);
					}
					List<string> listChangesProblems=ImportProblems(request,patient.PatNum);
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
			listNotImported.AddRange(GetUnclearTexts(eForm));
			listNotImported.AddRange(GetBothTexts(eForm,patNum));
			listNotImported.AddRange(GetDeniedTexts(eForm,patNum,dictCounts,out List<Allergy> listAllergiesDenied,out List<Disease> listDiseasesDenied));
			listNotImported.AddRange(GetRemovedTexts(eForm,patNum,dictCounts,listAllergiesDenied,listDiseasesDenied));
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
					progress.HealthAsked=MakeHealthRequest(eForm,listEFormFields,patNum,listLeft);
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
				listNotImported.RemoveAll(x => IsAddedAsOther(x));//it was not
				listNotImported.Add(ex.IsMaybeSaved ? HEALTH_UNSURE+UNSURE : GetHealthRefusedText()+" "+ex.Message);
				return new List<string>();
			}
		}

		///<summary>What HealthImports.MakeEFormAuto asks the OpenPMS API to add, added in the database. Returns the lines of the changes.</summary>
		private static List<string> ImportAllergies(Api.ImportHealthHistoryRequest request,long patNum) {
			List<string> listChanges=new List<string>();
			foreach(Api.HealthImportAllergy healthImportAllergy in request.Allergies) {
				bool isOther=healthImportAllergy.Unlisted==Api.Clinical.HealthImports.UnlistedOther;
				AllergyDef allergyDef=AllergyDefs.GetForName(isOther ? HealthImportMatch.OTHER : healthImportAllergy.Name);//also a hidden one, whose alerts the patient needs too
				Allergies.Insert(new Allergy { PatNum=patNum,AllergyDefNum=allergyDef.AllergyDefNum,Reaction=isOther ? healthImportAllergy.Name : "",StatusIsActive=true });
				listChanges.Add("Allergy added: "+(isOther ? "Other ("+healthImportAllergy.Name+")" : allergyDef.Description));
			}
			return listChanges;
		}

		///<summary>For allergy: and problem: fields. True for a checked box or a Yes, false for an unchecked box or a No, null for a radio group with no answer, and for an answer that staff have to
		///read (EFormYesNo.IsUnclear): whoever asks here has to say that one too.</summary>
		public static bool? GetYesNo(EFormField eFormField) {
			EnumEFormYesNo enumEFormYesNo=EFormYesNo.Read(eFormField);
			return enumEFormYesNo==EnumEFormYesNo.Yes ? true : enumEFormYesNo==EnumEFormYesNo.No ? false : (bool?)null;
		}

		///<summary>The lines of the answers that staff have to read: neither a clear Yes nor a clear No, or a No to what the patient also typed.</summary>
		private static List<string> GetUnclearTexts(EForm eForm) {
			List<string> listTexts=eForm.ListEFormFields.FindAll(x => IsAutoImportField(x)).ConvertAll(x => GetUnclearText(x)).FindAll(x => x!=null);
			foreach((string linkOne,string linkOther) in new[] { ("allergy:","allergiesOther"),("problem:","problemsOther") }) {
				bool isTypedImported=GetTypedField(eForm,linkOther)!=null;
				string typed=HealthImportMatch.GetTyped(eForm.ListEFormFields,linkOther,isHiddenToo:false);
				listTexts.AddRange(eForm.ListEFormFields.FindAll(x => (isTypedImported || IsAutoImportField(x)) && HealthImportMatch.IsNoAndTyped(x,linkOne,typed)).ConvertAll(x => GetNoAndTypedText(x)));
			}
			return listTexts.Distinct().ToList();
		}

		private static string GetNoAndTypedText(EFormField eFormField) {
			return (eFormField.DbLink.StartsWith("allerg",StringComparison.Ordinal) ? ALLERGY_UNCLEAR : PROBLEM_UNCLEAR)+eFormField.DbLink.Substring(eFormField.DbLink.IndexOf(':')+1)
				+" (the form says: "+HealthImportMatch.NO_AND_TYPED+")";
		}

		///<summary>The line of an answer that is neither a clear Yes nor a clear No, with the patient's words. Null for any other.</summary>
		private static string GetUnclearText(EFormField eFormField) {
			if(!EFormYesNo.IsUnclear(eFormField)) {
				return null;
			}
			string name=eFormField.DbLink.EndsWith("None",StringComparison.Ordinal) && !eFormField.DbLink.Contains(":") ? "None" : eFormField.DbLink.Substring(eFormField.DbLink.IndexOf(':')+1);
			return (eFormField.DbLink.StartsWith("allerg",StringComparison.Ordinal) ? ALLERGY_UNCLEAR : PROBLEM_UNCLEAR)+name+" (the form says: "+EFormYesNo.GetWords(eFormField)+")";
		}

		///<summary>The same as ImportAllergies, for problems.</summary>
		private static List<string> ImportProblems(Api.ImportHealthHistoryRequest request,long patNum) {
			List<string> listChanges=new List<string>();
			foreach(Api.HealthImportProblem healthImportProblem in request.Problems) {
				bool isOther=healthImportProblem.Unlisted==Api.Clinical.HealthImports.UnlistedOther;
				DiseaseDef diseaseDef=DiseaseDefs.GetForName(isOther ? HealthImportMatch.OTHER : healthImportProblem.Name);
				Diseases.Insert(new Disease { PatNum=patNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote=isOther ? healthImportProblem.Name : "",ProbStatus=ProblemStatus.Active });
				listChanges.Add("Problem added: "+(isOther ? "Other ("+healthImportProblem.Name+")" : diseaseDef.DiseaseName));
			}
			return listChanges;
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
			EFormFields.SetIsHiddenConditFlags(eForm.ListEFormFields,eForm.DateTimeShown);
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
