// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 4.16): what an import (a sheet, an eForm, an HL7 message, a file bridge) says of a patient's allergies, problems,
// medications and vital signs, in one save through the OpenPMS API, which finds or makes the definitions, skips what is there and writes the security log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class HealthImports {
		public const string DoAdd="Add";
		public const string DoStop="Stop";
		public const string DoReactivate="Reactivate";
		public const string DoSetNote="SetNote";
		public const string DoSetFromMessage="SetFromMessage";
		///<summary>What becomes of a name that is not in the list: the catch-all definition with the name as its text, a new definition, or nothing.</summary>
		public const string UnlistedOther="Other";
		public const string UnlistedDefinition="Definition";
		public const string UnlistedLeaveOut="LeaveOut";

		public static ImportHealthHistoryRequest MakeRequest(string source,long sheetNum=0,long eFormNum=0) {
			return new ImportHealthHistoryRequest { Source=source,SheetNum=ClinicalCalls.ToKey(sheetNum),EFormNum=ClinicalCalls.ToKey(eFormNum),
				Allergies=new List<HealthImportAllergy>(),Problems=new List<HealthImportProblem>(),Medications=new List<HealthImportMedication>() };
		}

		public static bool IsEmpty(ImportHealthHistoryRequest request) {
			return request.Allergies!.Count==0 && request.Problems!.Count==0 && request.Medications!.Count==0 && request.Vitals==null;
		}

		///<summary>Carries the import out. saved: what is imported (the window, the form), with which the save's key is kept while no answer came. Null when there is nothing
		///to do.</summary>
		public static HealthImportResult? Import(object saved,long patNum,ImportHealthHistoryRequest request) {
			if(IsEmpty(request)) {
				return null;
			}
			return ClinicalCalls.Save<HealthImportResult>(saved,ApiOperations.ImportHealthHistory,request,ClinicalCalls.Path("PatNum",patNum)).Value!;
		}

		///<summary>The request as the part of importPatientForm it is there: the lists that have something, without the form's source and number. Empty when there is
		///nothing to do.</summary>
		public static JsonObject ToFormPart(ImportHealthHistoryRequest request) {
			JsonObject jsonObject=ProcedureCalls.ToBody(request);
			JsonObject jsonObjectPart=new JsonObject();
			foreach(string name in new[] { "Allergies","Medications","Problems","Vitals" }) {
				if(jsonObject[name] is JsonNode jsonNode && !(jsonNode is JsonArray jsonArray && jsonArray.Count==0)) {
					jsonObjectPart[name]=jsonNode.DeepClone();
				}
			}
			return jsonObjectPart;
		}

		///<summary>A Yes on a sheet to an allergy that is not in the patient's list by that name: the definition of the name, also a hidden one, or one that is made; an inactive row of
		///it is set active (SheetImportHealth.AddAllergy).</summary>
		public static HealthImportAllergy MakeSheetAllergy(string name,bool isAddedToList) {
			return new HealthImportAllergy { Do=DoAdd,Name=name,Unlisted=isAddedToList ? UnlistedDefinition : UnlistedOther };
		}

		///<summary>The same for a problem.</summary>
		public static HealthImportProblem MakeSheetProblem(string name,bool isAddedToList) {
			return new HealthImportProblem { Do=DoAdd,Name=name,Unlisted=isAddedToList ? UnlistedDefinition : UnlistedOther };
		}

		///<summary>One problem of a file bridge: its note added to the row the patient has (disease), or a new row with it.</summary>
		public static void ImportBridgeProblem(long patNum,long diseaseDefNum,Disease? disease,string text) {
			ImportHealthHistoryRequest request=MakeRequest("Bridge");
			request.Problems!.Add(disease==null ? new HealthImportProblem { Do=DoAdd,DiseaseDefNum=diseaseDefNum,Text=text }
				: new HealthImportProblem { Do=DoSetNote,DiseaseNum=disease.DiseaseNum,Text=text });
			Import(new object(),patNum,request);
		}

		#region HL7
		///<summary>The drug allergy of a message's code, unless the patient has it.</summary>
		public static void ImportMessageAllergy(long patNum,long rxCui) {
			ImportHealthHistoryRequest request=MakeRequest("Hl7");
			request.Allergies!.Add(new HealthImportAllergy { Do=DoAdd,RxCui=rxCui });
			Import(new object(),patNum,request);
		}

		///<summary>The medication of a message's code, unless the patient has it, with the patient's provider.</summary>
		public static void ImportMessageMedication(long patNum,long rxCui) {
			ImportHealthHistoryRequest request=MakeRequest("Hl7");
			request.Medications!.Add(new HealthImportMedication { Do=DoAdd,RxCui=rxCui });
			Import(new object(),patNum,request);
		}

		///<summary>A message's problem, known by its number in the sending system: added or updated, active, and the patient's other active ones of its definition set
		///inactive. Returns Added, Updated or LeftOut.</summary>
		public static string ImportMessageProblem(long patNum,string snomedCode,DateTime dateStart,DateTime dateStop,string externalRoot,string externalId) {
			ImportHealthHistoryRequest request=MakeRequest("Hl7");
			request.Problems!.Add(new HealthImportProblem { Do=DoSetFromMessage,SnomedCode=snomedCode,DateStart=ClinicalCalls.ToDate(dateStart),
				DateStop=ClinicalCalls.ToDate(dateStop),ExternalRoot=externalRoot,ExternalId=externalId });
			return Import(new object(),patNum,request)!.Problems.Select(x => x.Result).FirstOrDefault()??"LeftOut";
		}
		#endregion HL7

		#region eForm, by itself
		///<summary>The allergy and problem fields of an eForm that is imported by itself: a list typed in adds each name whose own check box or question doesn't say Yes already (HealthImportMatch.ReadOwnBox), and a check box or radio button adds its own. Nothing is stopped by itself, by None
		///or a No: that waits for a person (EFormImport.GetDeniedTexts). What the patient has already is not added, whichever definition of the name it has, also a hidden one. A name that the practice's list lacks, typed or a
		///box's, goes in as "Other" with the patient's words, and waits for a person to put it under the right name. Nothing is added to the practice's list: without "Other" in it, or where the practice doesn't want that
		///(isAllergyAsOther, isProblemAsOther), it only waits. listNotImported gets the lines of what waits; listNamesAllergies and listNamesProblems each name that goes in, or would. listFieldsAll:
		///every field of the form. listAllergies, listDiseases: the patient's active ones. listAllergyDefs, listDiseaseDefs: every definition, also the hidden ones.</summary>
		public static ImportHealthHistoryRequest MakeEFormAuto(long eFormNum,List<EFormField> listFields,List<EFormField> listFieldsAll,List<Allergy> listAllergies,
			List<AllergyDef> listAllergyDefs,List<Disease> listDiseases,List<DiseaseDef> listDiseaseDefs,bool isAllergyAsOther,bool isProblemAsOther,List<string>? listNotImported=null,
			List<string>? listNamesAllergies=null,List<string>? listNamesProblems=null)
		{
			ImportHealthHistoryRequest request=MakeRequest("EFormAuto",eFormNum:eFormNum);
			List<string> listLines=listNotImported??new List<string>();
			Read(listFields,listFieldsAll,"allergiesOther","allergy:",listAllergies.Select(x => (listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)?.Description??"",x.Reaction)).ToList(),
				listAllergyDefs.ConvertAll(x => x.Description),isAllergyAsOther,EFormUnlistedTexts.Allergies,listLines,listNamesAllergies??new List<string>(),
				(name,unlisted) => request.Allergies!.Add(new HealthImportAllergy { Do=DoAdd,Name=name,Unlisted=unlisted }));
			Read(listFields,listFieldsAll,"problemsOther","problem:",listDiseases.Select(x => (listDiseaseDefs.Find(y => y.DiseaseDefNum==x.DiseaseDefNum)?.DiseaseName??"",x.PatNote)).ToList(),
				listDiseaseDefs.ConvertAll(x => x.DiseaseName),isProblemAsOther,EFormUnlistedTexts.Problems,listLines,listNamesProblems??new List<string>(),
				(name,unlisted) => request.Problems!.Add(new HealthImportProblem { Do=DoAdd,Name=name,Unlisted=unlisted }));
			return request;
		}

		///<summary>One kind's fields. actionAdd: with what the API does when the name is not in the list (any more).</summary>
		private static void Read(List<EFormField> listFields,List<EFormField> listFieldsAll,string linkOther,string linkOne,List<(string name,string text)> listActive,List<string> listNamesInList,bool isAsOther,
			EFormUnlistedTexts eFormUnlistedTexts,List<string> listNotImported,List<string> listNames,Action<string,string> actionAdd)
		{
			string? typed=HealthImportMatch.GetTyped(listFieldsAll,linkOther);
			bool isOtherInList=listNamesInList.Exists(x => HealthImportMatch.IsSameName(x,HealthImportMatch.OTHER));
			void Add(string name) {
				bool isInList=listNamesInList.Exists(x => HealthImportMatch.IsSameName(x,name));
				if(listNames.Exists(x => HealthImportMatch.IsSameName(x,name)) || listActive.Exists(x => HealthImportMatch.IsSameName(x.name,name))
					|| (!isInList && listActive.Exists(x => HealthImportMatch.IsSameName(x.name,HealthImportMatch.OTHER) && HealthImportMatch.IsSameName(x.text,name))))
				{
					return;//the form says it twice, or the patient has it
				}
				if(HealthImportMatch.IsSameName(name,HealthImportMatch.OTHER)) {
					listNotImported.Add(eFormUnlistedTexts.OtherUnsaid);
					return;
				}
				listNames.Add(name);
				if(isInList) {
					actionAdd(name,UnlistedLeaveOut);
					return;
				}
				if(!isAsOther || !isOtherInList) {
					listNotImported.Add((isAsOther ? eFormUnlistedTexts.NoOther : eFormUnlistedTexts.Unwanted)+name);
					return;
				}
				actionAdd(name,UnlistedOther);
				listNotImported.Add(eFormUnlistedTexts.AddedAsOther+name);
			}
			foreach(EFormField eFormField in listFields) {
				if(eFormField.DbLink==linkOther) {
					foreach(string nameTyped in HealthImportMatch.SplitTyped(eFormField.ValueString)) {
						EnumEFormYesNo ownBox=HealthImportMatch.ReadOwnBox(listFieldsAll,linkOne,nameTyped);
						bool isByBox=ownBox==EnumEFormYesNo.Yes && listFields.Exists(x => x.DbLink.StartsWith(linkOne,StringComparison.Ordinal) && EFormImport.GetYesNo(x)==true && HealthImportMatch.IsSameName(x.DbLink.Substring(linkOne.Length),nameTyped));
						if(ownBox==EnumEFormYesNo.Nothing || (ownBox==EnumEFormYesNo.Yes && !isByBox)) {//else its box adds it, or it waits (EFormImport.GetUnclearTexts)
							Add(nameTyped);
						}
					}
				}
				else if(eFormField.DbLink.StartsWith(linkOne,StringComparison.Ordinal)) {
					string name=eFormField.DbLink.Substring(linkOne.Length);
					bool? hasIt=EFormImport.GetYesNo(eFormField);
					if(hasIt==true) {
						Add(name);
					}
					else if(hasIt==false && !HealthImportMatch.IsTypedToo(name,typed)
						&& HealthImportMatch.IsWhichUnknown(name,listActive.FindAll(x => HealthImportMatch.IsSameName(x.name,name)).Select(x => x.text)))
					{
						listNotImported.Add(eFormUnlistedTexts.NotStopped);
					}
				}
			}
		}

		#endregion eForm, by itself

		#region Vital signs of an eForm
		///<summary>The vital signs of an eForm, unless the same are on file. The API writes the security log's line, which the result has as its Description.</summary>
		public static EFormVitalImportResult ImportVitals(long patNum,Vitalsign vitalsign,long eFormNum) {
			ImportHealthHistoryRequest request=MakeRequest("EForm",eFormNum:eFormNum);
			request.Vitals=MakeVitals(vitalsign);
			HealthImportResult healthImportResult=Import(new object(),patNum,request)!;
			return ToVitalResult(vitalsign.DateTaken,healthImportResult.VitalsignNum,healthImportResult.VitalsAlreadyThere,healthImportResult.Changes);
		}

		public static ImportHealthHistoryRequestVitals MakeVitals(Vitalsign vitalsign) {
			return new ImportHealthHistoryRequestVitals { DateTaken=DateOnly.FromDateTime(vitalsign.DateTaken),Height=vitalsign.Height==0 ? (decimal?)null : (decimal)vitalsign.Height,
				Weight=vitalsign.Weight==0 ? (decimal?)null : (decimal)vitalsign.Weight,BpSystolic=ToMeasure(vitalsign.BpSystolic),BpDiastolic=ToMeasure(vitalsign.BpDiastolic),
				Pulse=ToMeasure(vitalsign.Pulse) };
		}

		///<summary>What became of the vital signs, from the answer to the import they went with. listChanges: its changes, the vital signs' last.</summary>
		public static EFormVitalImportResult ToVitalResult(DateTime dateTaken,long? vitalsignNum,bool isAlreadyThere,List<string> listChanges) {
			return new EFormVitalImportResult { VitalsignNum=vitalsignNum??0,IsDuplicate=isAlreadyThere,
				Description=isAlreadyThere ? "The same vital signs are already on file for "+dateTaken.ToShortDateString()+"." : listChanges.LastOrDefault()??"" };
		}

		private static int? ToMeasure(int value) {
			return value==0 ? (int?)null : value;
		}
		#endregion Vital signs of an eForm
	}
}
