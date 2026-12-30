// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "PatientData"): what PatientData fills itself with when it is first asked for, here through the OpenPMS API: each table by its plain reader, and what is only asked about a
// patient's procedures, with the pictures and the planned appointments, from the Chart module's own answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class PatientDataReads {
		///<summary>Whoever asks PatientData for these wants to know whether a procedure has a payment, an adjustment, a claim, an ortho case, a treatment of several visits or a group note. The Chart's answer says that
		///of every procedure, under the Chart's own right; the rows would be six lists, two of them the Account module's. So they are no whole rows (ChartModuleData.Facts): never shown and never saved.</summary>
		private static readonly EnumPdTable[] _arrayOnProcedures=new[] { EnumPdTable.Adjustment,EnumPdTable.ClaimProc,EnumPdTable.OrthoCase,EnumPdTable.PaySplit,EnumPdTable.ProcGroupItem,EnumPdTable.ProcMultiVisit };

		public static bool IsOn() {
			return ApiRouting.IsReadRouted(ApiArea.Clinical);
		}

		///<summary>With the tables that one answer has beside those asked for: a check that needs three of them one after the other asks once.</summary>
		public static EnumPdTable[] WithSameQuestion(EnumPdTable[] arrayPdTables) {
			return arrayPdTables.Any(x => _arrayOnProcedures.Contains(x)) && IsOn() ? arrayPdTables.Union(_arrayOnProcedures).ToArray() : arrayPdTables;
		}

		///<summary>A new object with these tables. What they are worked out from is taken from patientDataShown where that has it (the coverage for the history of the benefits), else it is read, too.</summary>
		public static PatientData Read(PatientData patientDataShown,List<EnumPdTable> listPdTables) {
			long patNum=patientDataShown.PatNum;
			PatientData patientData=new PatientData { PatNum=patNum,ListPatients=patientDataShown.ListPatients,ListInsSubs=patientDataShown.ListInsSubs,ListInsPlans=patientDataShown.ListInsPlans,
				ListPatPlans=patientDataShown.ListPatPlans,ListBenefits=patientDataShown.ListBenefits };
			List<Patient> GetPatients() => patientData.ListPatients??=Patients.GetPatientData(patNum);
			List<InsSub> GetInsSubs() => patientData.ListInsSubs??=InsSubs.GetPatientData(GetPatients());
			List<InsPlan> GetInsPlans() => patientData.ListInsPlans??=InsPlans.GetPatientData(GetInsSubs());
			List<PatPlan> GetPatPlans() => patientData.ListPatPlans??=PatPlans.GetPatientData(patNum);
			List<Benefit> GetBenefits() => patientData.ListBenefits??=Benefits.GetPatientData(GetPatPlans(),GetInsSubs());
			TakeFromChart(patientData,listPdTables);
			foreach(EnumPdTable enumPdTable in listPdTables.Except(_arrayOnProcedures)) {
				switch(enumPdTable) {
					case EnumPdTable.Document:
					case EnumPdTable.Mount:
					case EnumPdTable.TablePlannedAppts:
						break;//the Chart's
					case EnumPdTable.Patient:
						GetPatients();
						break;
					case EnumPdTable.InsSub:
						GetInsSubs();
						break;
					case EnumPdTable.InsPlan:
						GetInsPlans();
						break;
					case EnumPdTable.PatPlan:
						GetPatPlans();
						break;
					case EnumPdTable.Benefit:
						GetBenefits();
						break;
					case EnumPdTable.Allergy:
						patientData.ListAllergies=Allergies.GetPatientData(patNum);
						break;
					case EnumPdTable.Appointment:
						patientData.ListAppointments=Appointments.GetPatientData(patNum);
						break;
					case EnumPdTable.ClaimProcHist:
						patientData.ListClaimProcHists=ClaimProcs.GetPatientData(patNum,GetBenefits(),GetPatPlans(),GetInsPlans(),GetInsSubs());
						break;
					case EnumPdTable.Disease:
						patientData.ListDiseases=Diseases.GetPatientData(patNum);
						break;
					case EnumPdTable.EhrMeasureEvent:
						patientData.ListEhrMeasureEvents=EhrMeasureEvents.GetPatientData(patNum);
						break;
					case EnumPdTable.MedicationPat:
						patientData.ListMedicationPats=MedicationPats.GetPatientData(patNum);
						break;
					case EnumPdTable.OrthoChart:
						patientData.ListOrthoChartRows=OrthoChartRows.GetPatientData(patNum);
						patientData.ListOrthoCharts=OrthoCharts.GetPatientData(patNum);
						break;
					case EnumPdTable.OrthoHardware:
						patientData.ListOrthoHardwares=OrthoHardwares.GetPatientData(patNum);
						break;
					case EnumPdTable.PatField:
						patientData.ListPatFields=PatFields.GetPatientData(patNum);
						break;
					case EnumPdTable.PatientNote:
						patientData.PatientNote=PatientNotes.GetPatientData(patNum,GetPatients().FirstOrDefault()?.Guarantor??0);
						break;
					case EnumPdTable.PatientSuperFamHead:
						long superFamily=GetPatients().FirstOrDefault()?.SuperFamily??0;
						patientData.PatientSuperFamHead=superFamily==0 ? null : Patients.GetPat(superFamily);
						break;
					case EnumPdTable.PatRestriction:
						patientData.ListPatRestrictions=PatRestrictions.GetPatientData(patNum);
						break;
					case EnumPdTable.PayorType:
						patientData.ListPayorTypes=PayorTypes.GetPatientData(patNum);
						break;
					case EnumPdTable.Procedure:
						patientData.ListProcedures=Procedures.GetPatientData(patNum);
						break;
					case EnumPdTable.RefAttach:
						patientData.ListRefAttaches=RefAttaches.GetPatientData(patNum);
						break;
					case EnumPdTable.ToothInitial:
						patientData.ListToothInitials=ToothInitials.GetPatientData(patNum);
						break;
					default:
						throw new NotSupportedException("PatientData does not read "+enumPdTable+" through the OpenPMS API.");//nobody asks it for the progress notes alone or for the portal's access
				}
			}
			return patientData;
		}

		///<summary>The group notes' procedures. No whole rows: which procedure is in which group.</summary>
		public static List<ProcGroupItem> GetProcGroupItems(long patNum) {
			return Ask(patNum,ChartModuleParts.ProgressNotes).Facts.ListProcGroupItems;
		}

		public static DataTable GetPlannedAppts(long patNum) {
			PatientData patientData=new PatientData();
			Ask(patNum,ChartModuleParts.PlannedAppts).FillInto(patientData);
			return patientData.TablePlannedAppts;
		}

		private static void TakeFromChart(PatientData patientData,List<EnumPdTable> listPdTables) {
			bool isOnProcedures=listPdTables.Any(x => _arrayOnProcedures.Contains(x));
			bool isImages=listPdTables.Contains(EnumPdTable.Document) || listPdTables.Contains(EnumPdTable.Mount);
			bool isPlanned=listPdTables.Contains(EnumPdTable.TablePlannedAppts);
			ChartModuleParts chartModuleParts=(isOnProcedures ? ChartModuleParts.ProgressNotes : ChartModuleParts.None)|(isImages ? ChartModuleParts.Images : ChartModuleParts.None)
				|(isPlanned ? ChartModuleParts.PlannedAppts : ChartModuleParts.None);
			if(chartModuleParts==ChartModuleParts.None) {
				return;
			}
			ChartModuleData chartModuleData=Ask(patientData.PatNum,chartModuleParts);
			if(isOnProcedures) {
				patientData.ListAdjustments=chartModuleData.Facts.ListAdjustments;
				patientData.ListClaimProcs=chartModuleData.Facts.ListClaimProcs;
				patientData.ListOrthoCases=chartModuleData.Facts.ListOrthoCases;
				patientData.ListOrthoProcLinks=chartModuleData.Facts.ListOrthoProcLinks;
				patientData.ListPaySplits=chartModuleData.Facts.ListPaySplits;
				patientData.ListProcGroupItems=chartModuleData.Facts.ListProcGroupItems;
				patientData.ListProcMultiVisits=chartModuleData.Facts.ListProcMultiVisits;
			}
			PatientData patientDataChart=new PatientData();
			chartModuleData.FillInto(patientDataChart);
			patientData.ListDocuments=patientDataChart.ListDocuments;
			patientData.ListMounts=patientDataChart.ListMounts;
			patientData.TablePlannedAppts=patientDataChart.TablePlannedAppts;
		}

		///<summary>The first answer always has all of the patient's procedures; older rows of other kinds are not asked for. Whoever asks has the patient open, so it is no second opening of the record.</summary>
		private static ChartModuleData Ask(long patNum,ChartModuleParts chartModuleParts) {
			ChartModuleQuestion chartModuleQuestion=new ChartModuleQuestion(patNum,chartModuleParts);
			ApiCall apiCall=chartModuleQuestion.MakeCall();
			apiCall.IsReread=true;
			return new ChartModuleData(chartModuleQuestion,ClinicalCalls.GetSession().Send<JsonObject>(apiCall).Value!);
		}
	}
}
