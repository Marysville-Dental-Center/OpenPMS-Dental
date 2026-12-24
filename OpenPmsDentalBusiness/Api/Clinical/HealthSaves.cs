// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, sections 4.1 to 4.3 and 4.17): a patient's health history through the OpenPMS API: its rows, a list reconciled with
// a received summary, an entry made as Other, the Medical window's own fields, vital signs, and the merges and tools of the practice's lists.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class HealthSaves {
		#region Rows
		///<summary>Saves one row of a window: new, or what differs from the row as it was loaded. The API writes the security log's line of what it stores; false when
		///nothing differed, so nothing was sent and the window writes the line it always wrote.</summary>
		public static bool SaveRow<T>(T row,T rowOld,bool isNew) where T:TableBase {
			ClinicalCalls.IsRouted();//throws when the API cannot be used
			if(isNew) {
				ApiRows.Insert(row);
				return true;
			}
			return ApiRows.Update(row,rowOld);
		}

		///<summary>Deletes the row with this key.</summary>
		public static void DeleteRow<T>(long key) where T:TableBase,new() {
			ClinicalCalls.IsRouted();
			T row=new T();
			ApiRowTables.Get<T>().FieldKey.FieldInfo.SetValue(row,key);
			ApiRows.Delete(row);
		}

		///<summary>A new problem definition, last on the list. Its name may be one the list has, as in the program.</summary>
		public static long InsertDiseaseDef(DiseaseDef diseaseDef) {
			ApiRowTable apiRowTable=ApiRowTables.Get<DiseaseDef>();
			JsonObject jsonObjectBody=PatientCalls.ToBody(apiRowTable,diseaseDef,apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create)));
			jsonObjectBody["AllowSameName"]=true;
			DiseaseDef diseaseDefStored=ClinicalCalls.ToRow<DiseaseDef>(
				ClinicalCalls.Save<JsonObject>(diseaseDef,apiRowTable.Create!,jsonObjectBody,isCreating:true).Value!,apiRowTable.Create!);
			diseaseDef.DiseaseDefNum=diseaseDefStored.DiseaseDefNum;
			diseaseDef.ItemOrder=diseaseDefStored.ItemOrder;
			return diseaseDef.DiseaseDefNum;
		}
		#endregion Rows

		#region Reconcile
		///<summary>Brings the patient's active allergies in step with the reconciled list: those of listReconciled that are the patient's stay, those of listNew are added
		///(listDefs has the definition of each, at the same place), every other active one is stopped.</summary>
		public static void Reconcile(long patNum,List<Allergy> listReconciled,List<Allergy> listNew,List<AllergyDef> listDefs) {
			ReconcilePatientAllergiesRequest request=new ReconcilePatientAllergiesRequest { PatNum=patNum,StopAll=listReconciled.Count==0,
				Keep=listReconciled.Where(x => x.AllergyNum>0).Select(x => x.AllergyNum).ToList() };
			foreach((Allergy allergy,AllergyDef allergyDef) in Pair(listReconciled,listNew,listDefs)) {
				request.New.Add(new ReconcilePatientAllergiesRequestNewItem { MedicationNum=ClinicalCalls.ToKey(allergyDef.MedicationNum),Description=allergyDef.Description??"",
					SnomedType=allergyDef.SnomedType.ToString(),Reaction=allergy.Reaction??"",SnomedReaction=allergy.SnomedReaction??"",
					StatusIsActive=allergy.StatusIsActive,DateAdverseReaction=ClinicalCalls.ToDate(allergy.DateAdverseReaction) });
			}
			ReconciledAllergies reconciledAllergies=ClinicalCalls.Save<ReconciledAllergies>(listReconciled,ApiOperations.ReconcilePatientAllergies,request).Value!;
			List<Allergy> listAdded=Pair(listReconciled,listNew,listDefs).Select(x => x.row).ToList();
			for(int i=0;i<listAdded.Count && i<reconciledAllergies.Added.Count;i++) {
				ApiAllergy? apiAllergy=reconciledAllergies.Items.Find(x => x.AllergyNum==reconciledAllergies.Added[i]);
				listAdded[i].AllergyNum=reconciledAllergies.Added[i];
				listAdded[i].AllergyDefNum=apiAllergy?.AllergyDefNum??GetStoredAllergy(reconciledAllergies.Added[i]).AllergyDefNum;//an inactive one is not in Items
			}
		}

		private static Allergy GetStoredAllergy(long allergyNum) {
			ApiOperation apiOperation=ApiRowTables.Get<Allergy>().Get!;
			return ClinicalCalls.ToRow<Allergy>(ClinicalCalls.Read<JsonObject>(apiOperation,ClinicalCalls.Path("AllergyNum",allergyNum)).Value!,apiOperation);
		}

		///<summary>The same for the problems.</summary>
		public static void Reconcile(long patNum,List<Disease> listReconciled,List<Disease> listNew,List<DiseaseDef> listDefs) {
			ReconcilePatientProblemsRequest request=new ReconcilePatientProblemsRequest { PatNum=patNum,StopAll=listReconciled.Count==0,
				Keep=listReconciled.Where(x => x.DiseaseNum>0).Select(x => x.DiseaseNum).ToList() };
			foreach((Disease disease,DiseaseDef diseaseDef) in Pair(listReconciled,listNew,listDefs)) {
				request.New.Add(new ReconcilePatientProblemsRequestNewItem { SnomedCode=diseaseDef.SnomedCode??"",DiseaseName=diseaseDef.DiseaseName??"",
					ProbStatus=disease.ProbStatus.ToString(),DateStart=ClinicalCalls.ToDate(disease.DateStart),DateStop=ClinicalCalls.ToDate(disease.DateStop),
					PatNote=disease.PatNote??"",SnomedProblemType=disease.SnomedProblemType??"",FunctionStatus=disease.FunctionStatus.ToString() });
			}
			ReconciledProblems reconciledProblems=ClinicalCalls.Save<ReconciledProblems>(listReconciled,ApiOperations.ReconcilePatientProblems,request).Value!;
			List<Disease> listAdded=Pair(listReconciled,listNew,listDefs).Select(x => x.row).ToList();
			for(int i=0;i<listAdded.Count && i<reconciledProblems.Added.Count;i++) {
				ApiDisease? apiDisease=reconciledProblems.Items.Find(x => x.DiseaseNum==reconciledProblems.Added[i]);
				listAdded[i].DiseaseNum=reconciledProblems.Added[i];
				listAdded[i].DiseaseDefNum=apiDisease?.DiseaseDefNum??listAdded[i].DiseaseDefNum;
			}
		}

		///<summary>The same for the medications; the API also counts the reconciliation (ehrmeasureevent).</summary>
		public static void Reconcile(long patNum,List<MedicationPat> listReconciled,List<MedicationPat> listNew) {
			List<MedicationPat> listAdded=listReconciled.FindAll(x => listNew.Contains(x));
			ReconcilePatientMedicationsRequest request=new ReconcilePatientMedicationsRequest { PatNum=patNum,StopAll=listReconciled.Count==0,
				Keep=listReconciled.Where(x => x.MedicationPatNum>0).Select(x => x.MedicationPatNum).ToList(),
				New=listAdded.Select(x => new ReconcilePatientMedicationsRequestNewItem { RxCui=x.RxCui,MedDescript=x.MedDescript??"",PatNote=x.PatNote??"",
					DateStart=ClinicalCalls.ToDate(x.DateStart),DateStop=ClinicalCalls.ToDate(x.DateStop) }).ToList() };
			ReconciledMedications reconciledMedications=ClinicalCalls.Save<ReconciledMedications>(listReconciled,ApiOperations.ReconcilePatientMedications,request).Value!;
			for(int i=0;i<listAdded.Count && i<reconciledMedications.Added.Count;i++) {
				ApiMedicationPat? apiMedicationPat=reconciledMedications.Items.Find(x => x.MedicationPatNum==reconciledMedications.Added[i]);
				listAdded[i].MedicationPatNum=reconciledMedications.Added[i];
				listAdded[i].MedicationNum=apiMedicationPat?.MedicationNum??listAdded[i].MedicationNum;
				listAdded[i].ProvNum=0;
			}
		}

		///<summary>The new rows that are on the reconciled list, in its order, each with its definition.</summary>
		private static List<(T row,TDef def)> Pair<T,TDef>(List<T> listReconciled,List<T> listNew,List<TDef> listDefs) where T:class {
			return listReconciled.Where(x => listNew.IndexOf(x)>=0).Select(x => (x,listDefs[listNew.IndexOf(x)])).ToList();
		}
		#endregion Reconcile

		#region An entry made as Other
		///<summary>Gives an allergy entered as Other its listed definition. allergy has what the window shows beside it (the text, the date, the reaction's code, active): what differs
		///from allergyOld, the row as it was loaded, is saved with it. The row then is what is stored.</summary>
		public static void Convert(Allergy allergy,Allergy allergyOld,long allergyDefNum,bool isTextKept,bool isMerge) {
			JsonObject jsonObjectBody=ProcedureCalls.ToBody(new ConvertPatientAllergyRequest { AllergyDefNum=allergyDefNum,KeepText=isTextKept,Merge=isMerge,
				Reaction=isTextKept ? GetChanged(allergy.Reaction,allergyOld.Reaction) : null,SnomedReaction=GetChanged(allergy.SnomedReaction,allergyOld.SnomedReaction),
				StatusIsActive=allergy.StatusIsActive==allergyOld.StatusIsActive ? (bool?)null : allergy.StatusIsActive });
			PutChangedDate(jsonObjectBody,nameof(Allergy.DateAdverseReaction),allergy.DateAdverseReaction,allergyOld.DateAdverseReaction);
			TakeStored(allergy,ClinicalCalls.Save<JsonObject>(allergy,ApiOperations.ConvertPatientAllergy,jsonObjectBody,ClinicalCalls.Path("AllergyNum",allergy.AllergyNum),
				() => ClinicalCalls.ReadETag(allergy,allergyOld,"allergy"),what:"allergy").Value!,ApiOperations.ConvertPatientAllergy);
		}

		///<summary>The same for a problem entered as Other.</summary>
		public static void Convert(Disease disease,Disease diseaseOld,long diseaseDefNum,bool isTextKept,bool isMerge) {
			JsonObject jsonObjectBody=ProcedureCalls.ToBody(new ConvertPatientProblemRequest { DiseaseDefNum=diseaseDefNum,KeepText=isTextKept,Merge=isMerge,
				PatNote=isTextKept ? GetChanged(disease.PatNote,diseaseOld.PatNote) : null,SnomedProblemType=GetChanged(disease.SnomedProblemType,diseaseOld.SnomedProblemType),
				ProbStatus=disease.ProbStatus==diseaseOld.ProbStatus ? null : disease.ProbStatus.ToString(),
				FunctionStatus=disease.FunctionStatus==diseaseOld.FunctionStatus ? null : disease.FunctionStatus.ToString() });
			PutChangedDate(jsonObjectBody,nameof(Disease.DateStart),disease.DateStart,diseaseOld.DateStart);
			PutChangedDate(jsonObjectBody,nameof(Disease.DateStop),disease.DateStop,diseaseOld.DateStop);
			TakeStored(disease,ClinicalCalls.Save<JsonObject>(disease,ApiOperations.ConvertPatientProblem,jsonObjectBody,ClinicalCalls.Path("DiseaseNum",disease.DiseaseNum),
				() => ClinicalCalls.ReadETag(disease,diseaseOld,"problem"),what:"problem").Value!,ApiOperations.ConvertPatientProblem);
		}

		///<summary>null takes a date away; one that did not change is left out.</summary>
		private static void PutChangedDate(JsonObject jsonObjectBody,string name,DateTime date,DateTime dateOld) {
			if(date.Date!=dateOld.Date) {
				jsonObjectBody[name]=ClinicalCalls.ToDate(date) is DateOnly dateOnly ? dateOnly.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) : null;
			}
		}

		private static void TakeStored<T>(T row,JsonObject jsonObjectStored,ApiOperation apiOperation) where T:TableBase {
			T rowStored=ClinicalCalls.ToRow<T>(jsonObjectStored,apiOperation);
			foreach(ApiRowField apiRowField in ApiRowTables.Get<T>().Fields) {
				apiRowField.FieldInfo.SetValue(row,apiRowField.FieldInfo.GetValue(rowStored));
			}
		}
		#endregion An entry made as Other

		#region The Medical window
		///<summary>What the Medical window saves beside its lists, in one save: only what the user changed. isMedsDocumented: null when it is not to be recorded or taken
		///away. saved: the window. Returns true when the practice's value sets have no code for "current medications documented", so it was not recorded.</summary>
		public static bool SaveMedical(object saved,Patient patient,Patient patientOld,PatientNote patientNote,PatientNote patientNoteOld,bool? isMedsDocumented) {
			SaveMedicalHistoryRequest request=new SaveMedicalHistoryRequest {
				SmokingSnoMed=GetChanged(patient.SmokingSnoMed,patientOld.SmokingSnoMed),MedUrgNote=GetChanged(patient.MedUrgNote,patientOld.MedUrgNote),
				Premed=patient.Premed==patientOld.Premed ? (bool?)null : patient.Premed,Medical=GetChanged(patientNote.Medical,patientNoteOld.Medical),
				Service=GetChanged(patientNote.Service,patientNoteOld.Service),MedicalComp=GetChanged(patientNote.MedicalComp,patientNoteOld.MedicalComp),
				MedsDocumented=isMedsDocumented };
			JsonObject jsonObjectBody=ProcedureCalls.ToBody(request);
			if(jsonObjectBody.Count==0) {
				return false;
			}
			return ClinicalCalls.Save<SaveMedicalHistoryResponse>(saved,ApiOperations.SaveMedicalHistory,jsonObjectBody,ClinicalCalls.Path("PatNum",patient.PatNum))
				.Value!.MedsNotRecorded;
		}

		private static string? GetChanged(string? text,string? textOld) {
			return (text??"")==(textOld??"") ? null : text??"";
		}
		#endregion The Medical window

		#region Vital signs
		///<summary>The vital signs window's Save. vitalsign has what was entered, and then what is stored: the percentile, the codes and the pregnancy are the API's.
		///vitalsignOld: as it was loaded, null for a new one. diseaseDefNumPreg: the definition of a pregnancy to add when the patient has none that day, 0 for the
		///practice's own. isNotPerformedKept: false deletes what was recorded as not performed.</summary>
		public static void SaveVitalsign(Vitalsign vitalsign,Vitalsign? vitalsignOld,bool isPregnant,long diseaseDefNumPreg,bool isNotPerformedKept) {
			SaveVitalsignRequest request=new SaveVitalsignRequest { VitalsignNum=ClinicalCalls.ToKey(vitalsign.VitalsignNum),PatNum=vitalsign.PatNum,
				DateTaken=DateOnly.FromDateTime(vitalsign.DateTaken),Height=(decimal)vitalsign.Height,Weight=(decimal)vitalsign.Weight,BpSystolic=vitalsign.BpSystolic,
				BpDiastolic=vitalsign.BpDiastolic,Pulse=vitalsign.Pulse,HeightExamCode=vitalsign.HeightExamCode??"",WeightExamCode=vitalsign.WeightExamCode??"",
				Documentation=vitalsign.Documentation??"",IsPregnant=isPregnant,DiseaseDefNum=isPregnant ? ClinicalCalls.ToKey(diseaseDefNumPreg) : null,
				EhrNotPerformedNum=ClinicalCalls.ToKey(vitalsign.EhrNotPerformedNum),KeepNotPerformed=isNotPerformedKept };
			ApiOperation apiOperation=ApiOperations.SaveVitalsign;
			Vitalsign vitalsignStored=ClinicalCalls.ToRow<Vitalsign>(ClinicalCalls.Save<JsonObject>(vitalsign,apiOperation,request,
				funcReadETag:vitalsign.VitalsignNum==0 ? (Func<string>?)null : () => ClinicalCalls.ReadETag(vitalsign,vitalsignOld,"vital sign exam"),isCreating:vitalsign.VitalsignNum==0,
				what:"vital sign exam").Value!,apiOperation);
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Vitalsign>().Fields) {
				apiRowField.FieldInfo.SetValue(vitalsign,apiRowField.FieldInfo.GetValue(vitalsignStored));
			}
		}

		///<summary>Deletes what was recorded as not performed; a vital signs exam that names it loses the link, and nothing else of it changes.</summary>
		public static void DeleteNotPerformed(long ehrNotPerformedNum) {
			Dictionary<string,long> dictPath=ClinicalCalls.Path("EhrNotPerformedNum",ehrNotPerformedNum);
			ClinicalCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteEhrNotPerformed,null,dictPath,
				() => ClinicalCalls.Read<JsonObject>(ApiOperations.GetEhrNotPerformed,dictPath).ETag);
		}
		#endregion Vital signs

		#region The practice's lists
		public static void MergeAllergyDefs(long allergyDefNumKeep,long allergyDefNumMerged) {
			ClinicalCalls.Save<JsonObject>(new object(),ApiOperations.MergeAllergyDefs,
				new MergeAllergyDefsRequest { IntoNum=allergyDefNumKeep,FromNums=new List<long> { allergyDefNumMerged } });
		}

		public static DiseaseDefMergeResult MergeDiseaseDefs(long diseaseDefNumKeep,long diseaseDefNumDiscard) {
			ApiDiseaseDefMergeResult result=ClinicalCalls.Save<ApiDiseaseDefMergeResult>(new object(),ApiOperations.MergeDiseaseDefs,
				new MergeDiseaseDefsRequest { IntoNum=diseaseDefNumKeep,FromNum=diseaseDefNumDiscard }).Value!;
			return new DiseaseDefMergeResult { DiseaseDefNumKept=result.DiseaseDefNumKept??diseaseDefNumKeep,DiseaseNameKept=result.DiseaseNameKept??"",
				DiseaseDefNumDiscarded=result.DiseaseDefNumDiscarded??diseaseDefNumDiscard,DiseaseNameDiscarded=result.DiseaseNameDiscarded??"",
				CountProblemsMoved=result.CountProblemsMoved??0,CountPatientsWithBoth=result.CountPatientsWithBoth??0,CountRxAlertsMoved=result.CountRxAlertsMoved??0,
				CountEduResourcesMoved=result.CountEduResourcesMoved??0,CountFamilyHealthMoved=result.CountFamilyHealthMoved??0,
				CountReminderRulesMoved=result.CountReminderRulesMoved??0,CountCdsTriggersMoved=result.CountCdsTriggersMoved??0,
				IsProblemsIndicateNoneMoved=result.IsProblemsIndicateNoneMoved??false,CountSheetFieldDefsNamingDiscarded=result.CountSheetFieldDefsNamingDiscarded??0,
				CountEFormFieldDefsNamingDiscarded=result.CountEFormFieldDefsNamingDiscarded??0 };
		}

		///<summary>Map to ICD9 of the SNOMED CT window. Returns how many definitions got their code.</summary>
		public static int FillSnomedCodes() {
			return ClinicalCalls.Save<FillDiseaseDefSnomedCodesResponse>(new object(),ApiOperations.FillDiseaseDefSnomedCodes,null).Value!.Count;
		}

		///<summary>Returns how many rows named the merged medication.</summary>
		public static long MergeMedications(long medicationNumFrom,long medicationNumInto) {
			return ClinicalCalls.Save<MergeMedicationsResponse>(new object(),ApiOperations.MergeMedications,
				new MergeMedicationsRequest { FromNum=medicationNumFrom,IntoNum=medicationNumInto }).Value!.RowsChanged;
		}

		///<summary>The medications of an import file, generics first. Returns how many were added.</summary>
		public static int ImportMedications(List<Medication> listMedications) {
			return ClinicalCalls.Save<ImportMedicationsResponse>(listMedications,ApiOperations.ImportMedications,new ImportMedicationsRequest {
				Rows=listMedications.Select(x => new ImportMedicationsRequestRowsItem { MedName=x.MedName??"",GenericName=x.GenericName??"",Notes=x.Notes??"",RxCui=x.RxCui })
				.ToList() }).Value!.Added;
		}

		///<summary>The medication with this RxNorm code, made when the list has none. nameOutside: what a received record calls it, its name then; "" for the name the practice's
		///RxNorm table has.</summary>
		public static Medication FindOrCreateMedication(long rxCui,string nameOutside="") {
			ApiOperation apiOperation=ApiOperations.FindOrCreateMedication;
			return ClinicalCalls.ToRow<Medication>(ClinicalCalls.Save<JsonObject>(new object(),apiOperation,
				new FindOrCreateMedicationRequest { RxCui=rxCui,Name=string.IsNullOrWhiteSpace(nameOutside) ? null : nameOutside }).Value!,apiOperation);
		}
		#endregion The practice's lists
	}
}
