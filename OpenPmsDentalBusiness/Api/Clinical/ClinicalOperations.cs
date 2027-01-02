// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, section 5): the operations the chart and clinical area calls, which the server must list all before the area is
// served, and its feature.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class ClinicalOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/chartmodules";
		public const string FeatureClinicalArea="ClinicalArea";

		///<summary>The tables whose rows are saved one by one, or as a list, by the one adapter.</summary>
		private static readonly Type[] _arrayTypesRows=new[] { typeof(Allergy),typeof(AllergyDef),typeof(Disease),typeof(MedicationPat),typeof(Medication),
			typeof(FamilyHealth),typeof(RxPat),typeof(ToothInitial),typeof(OrthoHardware),typeof(OrthoHardwareSpec),typeof(OrthoRx),typeof(MedicalOrder),
			typeof(LabPanel),typeof(LabResult),
			//The EHR's records
			typeof(EhrMeasureEvent),typeof(EhrNotPerformed),typeof(EhrCarePlan),typeof(Encounter),typeof(Intervention),typeof(EhrAptObs),typeof(EhrAmendment),
			//The EHR's setup
			typeof(EhrTrigger),typeof(ReminderRule),typeof(EduResource),typeof(VaccineDef),typeof(DrugManufacturer),typeof(DrugUnit),typeof(EhrProvKey),
			//The dental school
			typeof(SchoolClass),typeof(SchoolCourse),typeof(ReqStudent) };

		private static readonly ApiOperation[] _arrayOperations=new[] {
			//Health history
			ApiOperations.SaveMedicalHistory,ApiOperations.ImportHealthHistory,ApiOperations.ReconcilePatientAllergies,ApiOperations.ReconcilePatientProblems,
			ApiOperations.ReconcilePatientMedications,ApiOperations.ConvertPatientAllergy,ApiOperations.ConvertPatientProblem,ApiOperations.MergeAllergyDefs,
			ApiOperations.MergeDiseaseDefs,ApiOperations.FillDiseaseDefSnomedCodes,
			ApiRowTables.Get<DiseaseDef>().Get!,ApiRowTables.Get<DiseaseDef>().Create!,ApiRowTables.Get<DiseaseDef>().Update!,ApiRowTables.Get<DiseaseDef>().GetAll!,ApiRowTables.Get<DiseaseDef>().ReplaceAll!,//a problem is deleted with the list
			ApiOperations.MergeMedications,ApiOperations.ImportMedications,
			ApiOperations.FindOrCreateMedication,ApiOperations.SaveVitalsign,ApiRowTables.Get<Vitalsign>().Get!,ApiRowTables.Get<Vitalsign>().Delete!,
			//The EHR's records
			ApiOperations.GetVaccinePatWhole,ApiOperations.SaveVaccinePat,ApiRowTables.Get<VaccinePat>().Get!,ApiRowTables.Get<VaccinePat>().Delete!,
			ApiRowTables.Get<EhrSummaryCcd>().Create!,
			ApiOperations.SaveEhrAmendmentFile,ApiOperations.DeleteEhrAmendmentFile,ApiOperations.CreateEncountersFromProcedures,
			//The EHR's setup
			ApiOperations.SaveCdsPermissions,ApiOperations.SaveOidInternals,ApiRowTables.Get<HieClinic>().GetAll!,ApiRowTables.Get<HieClinic>().ReplaceAll!,
			//The dental school
			ApiRowTables.Get<ReqNeeded>().GetAll!,ApiRowTables.Get<ReqNeeded>().ReplaceAll!,ApiOperations.SaveAppointmentRequirements,
			ApiOperations.GetGradingScaleWhole,ApiOperations.SaveGradingScale,ApiRowTables.Get<GradingScale>().Get!,ApiRowTables.Get<GradingScale>().Delete!,
			ApiOperations.GetEvaluationDefWhole,ApiOperations.SaveEvaluationDef,ApiOperations.CopyEvaluationDef,ApiRowTables.Get<EvaluationDef>().Get!,ApiRowTables.Get<EvaluationDef>().Delete!,
			ApiOperations.GetEvaluationWhole,ApiOperations.SaveEvaluation,ApiRowTables.Get<Evaluation>().Get!,ApiRowTables.Get<Evaluation>().Delete!,
			//Prescriptions
			ApiOperations.PrintRxPats,ApiOperations.SyncErxPrescriptions,ApiOperations.SetErxGuids,ApiOperations.RecordErxOpened,ApiOperations.RecordPdmpAccess,
			ApiOperations.SetOidExternal,
			ApiOperations.SetToothMarks,
			//Orthodontics
			ApiOperations.StartOrthoChartDay,ApiOperations.SaveOrthoChart,ApiOperations.ReplaceOrthoChartTabs,ApiOperations.SaveOrthoChartColumns,ApiOperations.AddOrthoHardwares,
			ApiOperations.SetOrthoHardwaresHidden,ApiOperations.DeleteOrthoHardwares,ApiOperations.ReorderOrthoHardwareSpecs,ApiOperations.ReorderOrthoRxs,
			//Lab orders and medical labs
			ApiOperations.GetEhrLabWhole,ApiOperations.SaveEhrLab,ApiOperations.DeleteEhrLab,ApiOperations.SetEhrLabImages,ApiOperations.SetMedLabProvider,
			ApiOperations.MoveMedLabsToPatient,ApiOperations.DeleteMedLabReport,
			//The Code System Importer
			ApiOperations.ImportCpts,ApiOperations.ImportEhrValueSets,
			//Database Maintenance
			ApiOperations.RunClinicalMaintenanceCheck,
			//Perio
			ApiOperations.CreatePerioExam,ApiOperations.SavePerioExam,ApiOperations.GetPerioChart,ApiOperations.SetPerioExamSkippedTeeth,ApiRowTables.Get<PerioExam>().Get!,
			ApiRowTables.Get<PerioExam>().Update!,ApiRowTables.Get<PerioExam>().Delete!,
		};

		///<summary>The operations the area's saves use; the server must list them all.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Concat(ErxServer.Operations).Concat(_arrayTypesRows.SelectMany(x => ApiRowTables.Get(x).GetOperations()))
			.Select(x => x.OperationId).Distinct().ToArray();
	}
}
