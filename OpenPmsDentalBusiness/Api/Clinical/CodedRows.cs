// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 4): rows of a patient with the names of their codes, and the names of many codes in one question, from the database or through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>A row with the name of its code; null when the practice's lists of codes do not have it.</summary>
	public sealed class CodedRow<T> where T:TableBase {
		public T Row { get; }
		public string? Name { get; }
		///<summary>Of an assessment, the status that was found.</summary>
		public string? NameResult { get; }

		public CodedRow(T row,string? name,string? nameResult=null) {
			Row=row;
			Name=name;
			NameResult=nameResult;
		}
	}

	public static class CodedRows {
		private const string NAME="CodeDescription";

		public static List<CodedRow<Intervention>> GetInterventions(long patNum) {
			if(ApiRouting.IsReadRouted(ApiArea.Clinical)) {
				return ApiRows.ListWithText(new InterventionFilter { PatNum=patNum },NAME).ConvertAll(x => new CodedRow<Intervention>(x.row,x.text));
			}
			return AddNames(Interventions.Refresh(patNum),x => x.CodeSystem,x => x.CodeValue);
		}

		public static List<CodedRow<Encounter>> GetEncounters(long patNum) {
			if(ApiRouting.IsReadRouted(ApiArea.Clinical)) {
				return ApiRows.ListWithText(new EncounterFilter { PatNum=patNum },NAME).OrderBy(x => x.row.DateEncounter).Select(x => new CodedRow<Encounter>(x.row,x.text)).ToList();
			}
			return AddNames(Encounters.Refresh(patNum),x => x.CodeSystem,x => x.CodeValue);
		}

		public static List<CodedRow<T>> AddNames<T>(List<T> listRows,Func<T,string> funcGetCodeSystem,Func<T,string> funcGetCode) where T:TableBase {
			Dictionary<string,Dictionary<string,string>> dictNames=listRows.GroupBy(funcGetCodeSystem).ToDictionary(x => x.Key,x => GetNames(x.Key,x.Select(funcGetCode)));
			return listRows.ConvertAll(x => new CodedRow<T>(x,dictNames[funcGetCodeSystem(x)].GetValueOrDefault(funcGetCode(x))));
		}

		///<summary>By code, those that the practice's list of the code system has. Of LOINC the short name. The code systems are named as in the rows of the patient (SNOMEDCT, ICD10CM, RXNORM).</summary>
		public static Dictionary<string,string> GetNames(string codeSystem,IEnumerable<string> codes) {
			List<string> listCodes=codes.Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
			Dictionary<string,string> dictNames=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);//as the database compares them
			if(listCodes.Count==0) {
				return dictNames;
			}
			IEnumerable<(string code,string name)> enumerableNames=codeSystem switch {
				"SNOMEDCT" => Snomeds.GetByCodes(string.Join(",",listCodes)).Select(x => (x.SnomedCode,x.Description)),
				"ICD10CM" => Icd10s.GetByCodes(listCodes).Select(x => (x.Icd10Code,x.Description)),
				"RXNORM" => RxNorms.GetByRxCuis(listCodes).Select(x => (x.RxCui,x.Description)),
				"LOINC" => Loincs.GetForCodeList(string.Join(",",listCodes)).Select(x => (x.LoincCode,x.NameShort)),
				"ICD9CM" => listCodes.Select(x => (x,ICD9s.GetByCode(x)?.Description)).Where(x => x.Item2!=null).Select(x => (x.x,x.Item2!)),//in memory
				"CVX" => Cvxs.GetNames(listCodes).Select(x => (x.Key,x.Value)),
				"CPT" => listCodes.Select(x => Cpts.GetByCode(x)).Where(x => x!=null).Select(x => (x.CptCode,x.Description)),
				"HCPCS" => listCodes.Select(x => Hcpcses.GetByCode(x)).Where(x => x!=null).Select(x => (x.HcpcsCode,x.DescriptionShort)),
				"CDT" => listCodes.Select(x => (x,ProcedureCodes.GetProcCode(x).Descript)),//in memory
				_ => Array.Empty<(string,string)>(),
			};
			foreach((string code,string name) in enumerableNames) {
				dictNames.TryAdd(code,name);
			}
			return dictNames;
		}
	}
}
