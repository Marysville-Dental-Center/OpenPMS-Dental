// READS-G10: the EHR's plain rows (READS-EHR, part 8, docs/port-notes/READS-EHR.md): each a list of one table by its patient, its appointment or its order, or one row by its number, in the order in which the program shows them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class EhrReads {
		public const string LAB_ORDERS="Lab Orders, the list with the number of results";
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
			yield return new ReadTrial("The printed report of a laboratory") { Covers=new[] { "MedLabReportData.ReadToPrint" },Operations=new[] { ApiOperations.GetMedLabReport },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => x.GetNums("SELECT MedLabNum FROM medlab WHERE PatNum!=0 ORDER BY MedLabNum DESC LIMIT "+COUNT).Select(medLabNum => OpenPmsDentalBusiness.Crud.MedLabCrud.SelectOne(medLabNum)).ToList().Select(medLab =>
					new ReadCase("MedLabNum "+medLab.MedLabNum,() => OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(null,null,"MedLabResults",null,medLab))) };
			yield return new ReadTrial("Medical labs, one and those of a specimen") { Covers=new[] { "MedLabs.GetOne","MedLabs.GetForPatAndSpecimen" },Operations=new[] { ApiOperations.GetMedLabReport,ApiOperations.ListMedLabOrders },
				Rights=new[] { EnumPermType.ChartModule },Cases=x => x.GetNums("SELECT MedLabNum FROM medlab WHERE PatNum!=0 ORDER BY MedLabNum DESC LIMIT "+COUNT).Select(medLabNum => OpenPmsDentalBusiness.Crud.MedLabCrud.SelectOne(medLabNum)).ToList()
					.Select(medLab => new ReadCase("MedLabNum "+medLab.MedLabNum,() => ShowMedLabs(new[] { MedLabs.GetOne(medLab.MedLabNum) }.Concat(MedLabs.GetForPatAndSpecimen(medLab.PatNum,medLab.SpecimenID,medLab.SpecimenIDFiller))))) };
			yield return GetOrderTable();
			yield return ByOwner<EhrLab>("EhrLabs.GetAllForPat","PatNum",x => EhrLabs.GetAllForPat(x),"");
			yield return ByOwner<EhrLab>("EhrLabs.GetAllForPatInDateRange","PatNum",x => EhrLabs.GetAllForPatInDateRange(x,new DateTime(1900,1,1),DateTime.Today.AddDays(-10)),"");
			yield return ByNumber<EhrLab>("EhrLabs.GetOne",x => EhrLabs.GetOne(x));
			yield return GetLabOrders();
			yield return GetLabByNumber();
			yield return ByOwner<EhrLabImage>("EhrLabImages.Refresh","EhrLabNum",x => EhrLabImages.Refresh(x),"");
			yield return ByOwner<EhrLabImage>("EhrLabImages.IsWaitingForImages","EhrLabNum",x => EhrLabImages.IsWaitingForImages(x) ? "waiting" : "not waiting","");
			yield return ByOwner<EhrLabResult>("EhrLabResults.GetForLab","EhrLabNum",x => EhrLabResults.GetForLab(x),"");
			yield return new ReadTrial("EhrLabResults.GetAllForPatient") { Covers=new[] { "EhrLabResults.GetAllForPatient" },Rights=new[] { EnumPermType.ChartModule },Operations=new[] { ApiRowTables.Get<EhrLabResult>().List! },
				Cases=x => x.GetNums("SELECT PatNum FROM ehrlab WHERE PatNum!=0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT).Append(999999999)
					.Select(patNum => new ReadCase("PatNum "+patNum,() => EhrLabResults.GetAllForPatient(patNum)) { Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
			yield return Whole<EhrCode>("EhrCodes.GetAllFromDb",("all",() => EhrCodes.GetAllFromDb()));
			yield return Whole<Ucum>("Ucums, all, by code and by search",("all",() => Ucums.GetAll()),("the codes",() => Ucums.GetAllCodes().OrderBy(x => x,StringComparer.Ordinal).ToList()),("a",() => Rows(Ucums.GetByCode("a"))),
				("A",() => Rows(Ucums.GetByCode("A"))),("none",() => Rows(Ucums.GetByCode("no such unit"))),("searched",() => Ucums.GetBySearchText("YEAR")),("searched by two words",() => Ucums.GetBySearchText("a time")));
			yield return new ReadTrial("ReminderRules.GetRemindersForPatient") { Covers=new[] { "ReminderRules.GetRemindersForPatient" },Rights=new[] { EnumPermType.ChartModule },
				Operations=new[] { ApiOperations.ListReminderRulesForPatient },
				Cases=x => x.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 ORDER BY (SELECT COUNT(*) FROM disease WHERE disease.PatNum=patient.PatNum)+(SELECT COUNT(*) FROM medicationpat WHERE medicationpat.PatNum=patient.PatNum) DESC,"
					+"PatNum LIMIT "+COUNT).Select(patNum => new ReadCase("PatNum "+patNum,() => ReminderRules.GetRemindersForPatient(Patients.GetPat(patNum))) { Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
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

		private static ReadTrial GetLabOrders() {
			return new ReadTrial(LAB_ORDERS) { Operations=new[] { ApiOperations.ListEhrLabs },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => x.GetNums("SELECT PatNum FROM ehrlab WHERE PatNum!=0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT).Append(999999999).Select(patNum => new ReadCase("PatNum "+patNum,
					() => ShowOrders(EhrLabs.GetAllForPat(patNum).Select(y => new EhrLabShown(y,y.ListEhrLabResults.Count))),
					() => ShowOrders(EhrLabReads.ReadOrders(ClinicalCalls.Read<System.Text.Json.Nodes.JsonObject>(ApiOperations.ListEhrLabs,null,("PatNum",patNum.ToString())).Value!)))) };
		}

		///<summary>What the windows show of them; the report leaves out what they don't use (the message's own text).</summary>
		private static List<string> ShowMedLabs(IEnumerable<OpenPmsDentalBusiness.MedLab> enumerableMedLabs) {
			return enumerableMedLabs.Select(x => string.Join("|",x.MedLabNum,x.PatNum,x.ProvNum,x.SpecimenID,x.SpecimenIDFiller,x.ObsTestID,x.ObsTestDescript,x.ResultStatus,x.ActionCode,x.PatAccountNum,x.FileName,x.NotePat,x.NoteLab)).ToList();
		}

		private static List<string> ShowOrders(IEnumerable<EhrLabShown> enumerableOrders) {
			return enumerableOrders.Select(x => string.Join("|",x.EhrLab.EhrLabNum,x.EhrLab.ResultDateTime,x.EhrLab.PlacerOrderNum,x.EhrLab.FillerOrderNum,x.EhrLab.UsiText,x.CountResults)).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		///<summary>By the placer's number, by the filler's, by a number whose universal ID is another's, and without one.</summary>
		private static ReadTrial GetLabByNumber() {
			return new ReadTrial("EhrLabs.GetByGUID") { Covers=new[] { "EhrLabs.GetByGUID" },Operations=new[] { ApiOperations.ListEhrLabs },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => x.GetNums("SELECT EhrLabNum FROM ehrlab ORDER BY EhrLabNum DESC LIMIT "+COUNT).SelectMany(num => {
					EhrLab ehrLab=OpenPmsDentalBusiness.Crud.EhrLabCrud.SelectOne(num);
					return new[] { ("placer",ehrLab.PlacerOrderUniversalID,ehrLab.PlacerOrderNum),("filler",ehrLab.FillerOrderUniversalID,ehrLab.FillerOrderNum),("another's",ehrLab.PlacerOrderUniversalID+".9",ehrLab.PlacerOrderNum),
						("no universal ID","",ehrLab.PlacerOrderNum) }.Select(y => new ReadCase("EhrLabNum "+num+", "+y.Item1,() => Rows(EhrLabs.GetByGUID(y.Item2,y.Item3))));
				}) };
		}

		///<summary>A small table, whole.</summary>
		private static ReadTrial Whole<T>(string name,params (string name,Func<object?> func)[] arrayCases) where T:TableBase {
			ReadRules readRules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME },ColumnsLeftOut=ApiRowTables.Get<T>().NotServed.Keys.ToList() };
			return new ReadTrial(name) { Covers=typeof(T)==typeof(Ucum) ? new[] { "Ucums.GetAll","Ucums.GetAllCodes","Ucums.GetByCode","Ucums.GetBySearchText" } : new[] { name },Operations=new[] { ApiRowTables.Get<T>().List! },
				Cases=_ => arrayCases.Select(x => new ReadCase(x.name,x.func) { Rules=readRules }) };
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
