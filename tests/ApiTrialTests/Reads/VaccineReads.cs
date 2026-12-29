// READS-G10: a patient's vaccines and the observations of each. The program's methods have no routed line yet, so each case says how the API is asked (docs/port-notes/READS-G.md, G5).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class VaccineReads {
		///<summary>The patients with the most, and one without any.</summary>
		private const int COUNT=20;

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("VaccinePats.Refresh") {
				Rights=new[] { EnumPermType.ChartModule },Operations=new[] { ApiRowTables.Get<VaccinePat>().List! },
				Cases=x => x.GetNums("SELECT PatNum FROM vaccinepat GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT)
					.Concat(x.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 AND PatNum NOT IN (SELECT PatNum FROM vaccinepat) ORDER BY PatNum LIMIT 1"))
					.Select(patNum => new ReadCase("PatNum "+patNum,() => VaccinePats.Refresh(patNum),
						() => ApiRows.List<VaccinePat>(new VaccinePatFilter { PatNum=patNum }).OrderBy(y => y.DateTimeStart).ThenBy(y => y.VaccinePatNum).ToList()) { Rules=GetRules<VaccinePat>(nameof(VaccinePat.DateTimeStart)) }),
			};
			yield return new ReadTrial("VaccineObses.GetForVaccine") {
				Rights=new[] { EnumPermType.ChartModule },Operations=new[] { ApiRowTables.Get<VaccineObs>().List! },
				Cases=x => x.GetNums("SELECT VaccinePatNum FROM vaccineobs GROUP BY VaccinePatNum ORDER BY COUNT(*) DESC,VaccinePatNum LIMIT "+COUNT)
					.Concat(x.GetNums("SELECT VaccinePatNum FROM vaccinepat WHERE VaccinePatNum NOT IN (SELECT VaccinePatNum FROM vaccineobs) ORDER BY VaccinePatNum LIMIT 1"))
					.Select(vaccinePatNum => new ReadCase("VaccinePatNum "+vaccinePatNum,() => VaccineObses.GetForVaccine(vaccinePatNum),
						() => ApiRows.List<VaccineObs>(new VaccineObsFilter { VaccinePatNum=vaccinePatNum }).OrderBy(y => y.VaccineObsNumGroup).ThenBy(y => y.VaccineObsNum).ToList()) {
							Rules=GetRules<VaccineObs>(nameof(VaccineObs.VaccineObsNumGroup)) }),
			};
		}

		///<summary>What the specification does not serve of a table read row by row. columnOrder: the API gives a page by the rows' numbers, so the program sorts them as its own question does.</summary>
		private static ReadRules GetRules<T>(string columnOrder) where T:TableBase {
			return new ReadRules { OrderColumns={ [ReadResult.NAME]=columnOrder },ColumnsLeftOut=ApiRowTables.Get<T>().NotServed.Keys.ToList() };
		}
	}
}
