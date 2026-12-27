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
		public static HealthImportAllergy MakeSheetAllergy(string name) {
			return new HealthImportAllergy { Do=DoAdd,Name=name,Unlisted=UnlistedDefinition };
		}

		///<summary>The same for a problem.</summary>
		public static HealthImportProblem MakeSheetProblem(string name) {
			return new HealthImportProblem { Do=DoAdd,Name=name,Unlisted=UnlistedDefinition };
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
		///<summary>The allergy and problem fields of an eForm that is imported by itself, as EFormImport reads them: "none" stops every active one, a list typed in adds
		///each that no check box covers, a check box or radio button adds its own or stops all of its name. What is stopped comes first, and what the patient has already is not
		///added, whichever definition of the name it has, also a hidden one. A No to "Other" of a patient who has several stops none, and listNotImported says so. listFieldsAll:
		///every field of the form. listAllergies, listDiseases: the patient's active ones. listAllergyDefs, listDiseaseDefs: every definition, also the hidden ones.</summary>
		public static ImportHealthHistoryRequest MakeEFormAuto(long eFormNum,List<EFormField> listFields,List<EFormField> listFieldsAll,List<Allergy> listAllergies,
			List<AllergyDef> listAllergyDefs,List<Disease> listDiseases,List<DiseaseDef> listDiseaseDefs,bool isAllergyAsOther,bool isProblemAsOther,List<string>? listNotImported=null)
		{
			ImportHealthHistoryRequest request=MakeRequest("EFormAuto",eFormNum:eFormNum);
			Read(listFields,listFieldsAll,"allergiesNone","allergiesOther","allergy:",listAllergies.Select(x => (x.AllergyNum,
				listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)?.Description??"",x.Reaction)).ToList(),name => listAllergyDefs.Exists(x => HealthImportMatch.IsSameName(x.Description,name)),
				num => request.Allergies!.Add(new HealthImportAllergy { Do=DoStop,AllergyNum=num }),
				(name,isChecked) => request.Allergies!.Add(new HealthImportAllergy { Do=DoAdd,Name=name,Unlisted=GetUnlisted(isChecked,isAllergyAsOther) }),
				() => listNotImported?.Add(EFormImport.GetAllergiesNotStoppedText()));
			Read(listFields,listFieldsAll,"problemsNone","problemsOther","problem:",listDiseases.Select(x => (x.DiseaseNum,
				listDiseaseDefs.Find(y => y.DiseaseDefNum==x.DiseaseDefNum)?.DiseaseName??"",x.PatNote)).ToList(),name => listDiseaseDefs.Exists(x => HealthImportMatch.IsSameName(x.DiseaseName,name)),
				num => request.Problems!.Add(new HealthImportProblem { Do=DoStop,DiseaseNum=num }),
				(name,isChecked) => request.Problems!.Add(new HealthImportProblem { Do=DoAdd,Name=name,Unlisted=GetUnlisted(isChecked,isProblemAsOther) }),
				() => listNotImported?.Add(EFormImport.GetProblemsNotStoppedText()));
			return request;
		}

		private static string GetUnlisted(bool isChecked,bool isAsOther) {
			return isChecked ? UnlistedDefinition : isAsOther ? UnlistedOther : UnlistedLeaveOut;
		}

		///<summary>One kind's fields: those that stop something, then those that add. actionAdd: whether the name is a check box's own.</summary>
		private static void Read(List<EFormField> listFields,List<EFormField> listFieldsAll,string linkNone,string linkOther,string linkOne,List<(long num,string name,string text)> listActive,
			Func<string,bool> funcIsListed,Action<long> actionStop,Action<string,bool> actionAdd,Action actionWhichUnknown)
		{
			List<string> listChecks=listFieldsAll.FindAll(x => x.DbLink.StartsWith(linkOne,StringComparison.Ordinal)).Select(x => x.DbLink.Substring(linkOne.Length)).ToList();
			string? typed=listFieldsAll.Find(x => x.DbLink==linkOther)?.ValueString;
			foreach(EFormField eFormField in EFormImport.OrderStopsFirst(listFields)) {
				string value=eFormField.ValueString??"";
				if(eFormField.DbLink==linkNone && value=="X" && !HealthImportMatch.SaysBoth(listFieldsAll,linkNone)) {
					listActive.ForEach(x => actionStop(x.num));
					listActive.Clear();
				}
				else if(eFormField.DbLink==linkOther) {
					foreach(string name in HealthImportMatch.SplitTyped(value).Where(x => !listChecks.Contains(x))) {
						bool isThere=listActive.Exists(x => HealthImportMatch.IsSameName(x.name,name))
							|| (!funcIsListed(name) && listActive.Exists(x => HealthImportMatch.IsSameName(x.name,HealthImportMatch.OTHER) && HealthImportMatch.IsSameName(x.text,name)));
						if(!isThere) {
							actionAdd(name,false);
						}
					}
				}
				else if(eFormField.DbLink.StartsWith(linkOne,StringComparison.Ordinal)) {
					string name=eFormField.DbLink.Substring(linkOne.Length);
					bool? hasIt=EFormImport.GetYesNo(eFormField);
					List<(long num,string name,string text)> listSame=listActive.FindAll(x => HealthImportMatch.IsSameName(x.name,name));
					if(hasIt==true && listSame.Count==0) {
						actionAdd(name,true);
					}
					else if(hasIt==false) {
						if(listSame.Count==0 || HealthImportMatch.IsTypedToo(name,typed,listChecks)) {
							continue;
						}
						if(HealthImportMatch.IsWhichUnknown(name,listSame.Select(x => x.text))) {
							actionWhichUnknown();
							continue;
						}
						listSame.ForEach(x => actionStop(x.num));
						listActive.RemoveAll(x => HealthImportMatch.IsSameName(x.name,name));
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
