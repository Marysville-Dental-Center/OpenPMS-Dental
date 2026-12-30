// MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.5.1, 3.5.2 and 4.3): what the chart needs to send one click's procedures in one request: a procedure not stored
// yet for Edit Procedure's window, and the multi-visit groups of a procedure button.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class ChartEntry {
		///<summary>Makes the procedure one that Edit Procedure opens before it is stored: its number is PROCNUM_UNSAVED, it is entered today, and no text is null, as the
		///window finds a stored one.</summary>
		public static void MakeUnsaved(Procedure procedure) {
			procedure.ProcNum=ProcedureSaves.PROCNUM_UNSAVED;
			procedure.DateEntryC=DateTime.Today;
			foreach(FieldInfo fieldInfo in typeof(Procedure).GetFields(BindingFlags.Public|BindingFlags.Instance)) {
				if(fieldInfo.FieldType==typeof(string) && fieldInfo.GetValue(procedure)==null) {
					fieldInfo.SetValue(procedure,"");
				}
			}
		}

		///<summary>What somebody who charts typed or chose: everything else, as the provider and the fee, the API fills in as ChartModules.SetFieldsForEntry does (ProcedureSaves.IsLeftToApi). The code, the place in the
		///mouth and DateTP are there already.</summary>
		public static void SetFieldsTyped(Procedure procedure,long patNum,ProcStat procStat,long priorityNum,long diagnosisNum,long prognosisNum) {
			procedure.PatNum=patNum;
			procedure.ProcStatus=procStat;
			if(procStat!=ProcStat.EO) {
				procedure.ProcDate=procedure.DateTP;
			}
			procedure.Priority=priorityNum;
			procedure.Dx=diagnosisNum;
			procedure.Prognosis=prognosisNum;
		}

		///<summary>The groups of a multi-visit button's procedures, as places in the list: one of all when the button has an auto code (a bridge), else one per tooth
		///without a range, then one of those with no tooth. A group has two at least. listTeethSelected: the chart's, empty for none.</summary>
		public static List<List<int>> GetMultiVisitGroups(List<Procedure> listProcedures,bool hasAutoCodes,List<string> listTeethSelected) {
			List<List<int>> listGroups=new List<List<int>>();
			List<int> listAll=Enumerable.Range(0,listProcedures.Count).ToList();
			if(hasAutoCodes) {
				listGroups.Add(listAll);
			}
			else {
				List<int> listOfTeeth=listAll.FindAll(x => GetToothNumStored(listProcedures[x])!="" && string.IsNullOrEmpty(listProcedures[x].ToothRange));
				List<string> listTeeth=listTeethSelected.Count>0 ? listTeethSelected : listOfTeeth.Select(x => GetToothNumStored(listProcedures[x])).Distinct().ToList();
				listGroups.AddRange(listTeeth.Select(x => listOfTeeth.FindAll(y => GetToothNumStored(listProcedures[y])==x)));
				listGroups.Add(listAll.FindAll(x => GetToothNumStored(listProcedures[x])==""));
			}
			return listGroups.FindAll(x => x.Count>1);
		}

		///<summary>The tooth as it is stored: only an area of one tooth keeps it.</summary>
		private static string GetToothNumStored(Procedure procedure) {
			TreatmentArea treatmentArea=ProcedureCodes.GetProcCode(procedure.CodeNum).TreatArea;
			return treatmentArea==TreatmentArea.Tooth || treatmentArea==TreatmentArea.Surf ? procedure.ToothNum??"" : "";
		}
	}
}
