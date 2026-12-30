// READS-G10: the EHR's plain rows (READS-EHR, part 8, docs/port-notes/READS-EHR.md): each a list of one table by its patient, its appointment or its order, or one row by its number, in the order in which the program shows them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class EhrReads {
		///<summary>Those with the most rows.</summary>
		private const int COUNT=10;

		public static IEnumerable<ReadTrial> Get() {
			yield return ByOwner<VaccinePat>("VaccinePats.Refresh","PatNum",x => VaccinePats.Refresh(x),nameof(VaccinePat.DateTimeStart));
			yield return ByOwner<VaccineObs>("VaccineObses.GetForVaccine","VaccinePatNum",x => VaccineObses.GetForVaccine(x),nameof(VaccineObs.VaccineObsNumGroup));
			yield return ByOwner<EhrMeasureEvent>("EhrMeasureEvents.Refresh","PatNum",x => EhrMeasureEvents.Refresh(x),nameof(EhrMeasureEvent.DateTEvent));
			yield return ByOwner<EhrNotPerformed>("EhrNotPerformeds.Refresh","PatNum",x => EhrNotPerformeds.Refresh(x),nameof(EhrNotPerformed.DateEntry));
			yield return ByOwner<EhrAmendment>("EhrAmendments.Refresh","PatNum",x => EhrAmendments.Refresh(x),nameof(EhrAmendment.DateTRequest));
			yield return ByOwner<EhrCarePlan>("EhrCarePlans.Refresh","PatNum",x => EhrCarePlans.Refresh(x),nameof(EhrCarePlan.DatePlanned));
			yield return ByOwner<EhrAptObs>("EhrAptObses.Refresh","AptNum",x => EhrAptObses.Refresh(x),"");
			yield return ByNumber<MedicalOrder>("MedicalOrders.GetOne",x => MedicalOrders.GetOne(x));
			yield return ByOwner<LabPanel>("LabPanels.Refresh","PatNum",x => LabPanels.Refresh(x),"");
			yield return ByNumber<LabPanel>("LabPanels.GetOne",x => LabPanels.GetOne(x));
			yield return ByOwner<LabPanel>("LabPanels.GetPanelsForOrder","MedicalOrderNum",x => LabPanels.GetPanelsForOrder(x),"");
			yield return ByOwner<LabResult>("LabResults.GetForPanel","LabPanelNum",x => LabResults.GetForPanel(x),"");
			yield return ByOwner<EhrSummaryCcd>("EhrSummaryCcds.Refresh","PatNum",x => EhrSummaryCcds.Refresh(x),nameof(EhrSummaryCcd.DateSummary));
			yield return ByNumber<MedicationPat>("MedicationPats.GetOne",x => MedicationPats.GetOne(x));
			yield return ByNumber<DrugUnit>("DrugUnits.GetOne",x => DrugUnits.GetOne(x));
			yield return ByOwner<PerioExam>("PerioExams.Refresh","PatNum",x => PerioExams.Refresh(x),nameof(PerioExam.ExamDate));
			yield return ByNumber<PerioExam>("PerioExams.GetOnePerioExam",x => PerioExams.GetOnePerioExam(x));
			yield return GetOrderTable();
			yield return ByOwner<MedicalOrder>("MedicalOrders.GetLabsByDate","PatNum",x => MedicalOrders.GetLabsByDate(x,DateTime.Today.AddYears(-20),DateTime.Today),"");
			yield return GetMedicationsByPat();
			yield return new ReadTrial("LabResults.GetAllForPatient") { Covers=new[] { "LabResults.GetAllForPatient" },Rights=new[] { EnumPermType.ChartModule },
				Operations=new[] { ApiRowTables.Get<LabPanel>().List!,ApiRowTables.Get<LabResult>().List! },
				Cases=x => x.GetNums("SELECT PatNum FROM labpanel WHERE PatNum!=0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT).Append(999999999)
					.Select(patNum => new ReadCase("PatNum "+patNum,() => LabResults.GetAllForPatient(patNum)) { Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
			yield return new ReadTrial("Procedures.GetProcsForFormProcBandingSelect") { Covers=new[] { "Procedures.GetProcsForFormProcBandingSelect" },
				Rights=GetRights(ApiRowTables.Get<Procedure>().List!),Operations=new[] { ApiRowTables.Get<Procedure>().List! },
				Cases=x => x.GetNums("SELECT PatNum FROM procedurelog WHERE ProcStatus="+(int)ProcStat.TP+" GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT).Append(999999999)
					.Select(patNum => new ReadCase("PatNum "+patNum,() => Procedures.GetProcsForFormProcBandingSelect(patNum)) {
						Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME },ColumnsLeftOut=ApiRowTables.Get<Procedure>().NotServed.Keys.ToList() } }) };
			yield return GetAllergyByDescription();
		}

		///<summary>The orders of the patients with the most, with the panels and results that the description of a laboratory's order names.</summary>
		private static ReadTrial GetOrderTable() {
			return new ReadTrial("MedicalOrders.GetOrderTable") { Covers=new[] { "MedicalOrders.GetForPat" },Rights=new[] { EnumPermType.ChartModule },
				Operations=new[] { ApiRowTables.Get<MedicalOrder>().List!,ApiRowTables.Get<LabPanel>().List!,ApiRowTables.Get<LabResult>().List! },
				Cases=x => x.GetNums("SELECT PatNum FROM medicalorder WHERE PatNum!=0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT).Append(999999999)
					.SelectMany(patNum => new[] { false,true }.Select(isAll => new ReadCase("PatNum "+patNum+", discontinued "+isAll,() => MedicalOrders.GetOrderTable(patNum,isAll)) {
						Rules=new ReadRules { OrderColumns={ ["orders"]="DateTime" } } })) };
		}

		///<summary>Each medication once: the program's question gives one for each of the patient's rows, and a row is told apart by its number here.</summary>
		private static ReadTrial GetMedicationsByPat() {
			return new ReadTrial("Medications.GetMedicationsByPat") { Covers=new[] { "Medications.GetMedicationsByPat" },Rights=new[] { EnumPermType.ChartModule },
				Operations=new[] { ApiRowTables.Get<MedicationPat>().List! },
				Cases=x => x.GetNums("SELECT PatNum FROM medicationpat WHERE PatNum!=0 AND MedicationNum!=0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT).Append(999999999)
					.Select(patNum => new ReadCase("PatNum "+patNum,() => Medications.GetMedicationsByPat(patNum).GroupBy(y => y.MedicationNum).Select(y => y.First()).ToList()) {
						Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME },ColumnsLeftOut=ApiRowTables.Get<Medication>().NotServed.Keys.ToList() } }) };
		}

		private static ReadTrial GetAllergyByDescription() {
			return new ReadTrial("AllergyDefs.GetByDescription") { Covers=new[] { "AllergyDefs.GetByDescription" },Operations=new[] { ApiRowTables.Get<AllergyDef>().List! },
				Cases=x => x.GetNums("SELECT MIN(AllergyDefNum) FROM allergydef GROUP BY Description ORDER BY MIN(AllergyDefNum) LIMIT "+COUNT).Append(999999999)
					.Select(num => new ReadCase("the name of AllergyDefNum "+num,() => Rows(AllergyDefs.GetByDescription((OpenPmsDentalBusiness.Crud.AllergyDefCrud.SelectOne(num)?.Description??"No such allergy").ToUpperInvariant()))) {
						Rules=new ReadRules { ColumnsLeftOut=ApiRowTables.Get<AllergyDef>().NotServed.Keys.ToList() } }) };
		}

		private static List<T> Rows<T>(T? row) where T:TableBase {
			return row==null ? new List<T>() : new List<T> { row };
		}

		private static EnumPermType[] GetRights(ApiOperation apiOperation) {
			return apiOperation.Permission.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(x => Enum.Parse<EnumPermType>(x)).ToArray();
		}

		private static ReadTrial Make<T>(string method,ApiOperation apiOperation,string command,string column,Func<long,object?> funcRead,string columnOrder) where T:TableBase {
			return new ReadTrial(method) { Covers=new[] { method },Operations=new[] { apiOperation },Rights=GetRights(apiOperation),
				Cases=x => x.GetNums(command).Append(999999999).Select(num => new ReadCase(column+" "+num,() => funcRead(num)) {//the last has none
					Rules=new ReadRules { OrderColumns={ [ReadResult.NAME]=columnOrder },ColumnsLeftOut=ApiRowTables.Get<T>().NotServed.Keys.ToList() } }) };
		}

		///<summary>The owners with the most rows. columnOrder: the program's question sorts by it alone; "" for one that asks for no order.</summary>
		private static ReadTrial ByOwner<T>(string method,string column,Func<long,object?> funcRead,string columnOrder) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			return Make<T>(method,apiRowTable.List!,"SELECT "+column+" FROM "+apiRowTable.TableName+" WHERE "+column+"!=0 GROUP BY "+column+" ORDER BY COUNT(*) DESC,"+column+" LIMIT "+COUNT,column,funcRead,
				columnOrder=="" ? column : columnOrder);
		}

		private static ReadTrial ByNumber<T>(string method,Func<long,T?> funcRead) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			return Make<T>(method,apiRowTable.Get!,"SELECT "+apiRowTable.Key+" FROM "+apiRowTable.TableName+" ORDER BY "+apiRowTable.Key+" DESC LIMIT "+COUNT,apiRowTable.Key,x => Rows(funcRead(x)),apiRowTable.Key);
		}
	}
}
