// PLAIN-READS (docs/port-notes/PLAIN-READS.md): which procedures belong to an ortho case, as the plain readers of OrthoProcLinks and OrthoCases read it from the database, here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbOrthoCase=OpenPmsDentalBusiness.OrthoCase;
using DbOrthoProcLink=OpenPmsDentalBusiness.OrthoProcLink;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class OrthoRows {
		public static bool IsOn() {
			return ProcedureRows.IsOn();
		}

		///<summary>In the order in which they were linked.</summary>
		public static List<DbOrthoProcLink> GetLinksOfCases(IEnumerable<long> enumerableOrthoCaseNums) {
			List<long> listOrthoCaseNums=ToKeys(enumerableOrthoCaseNums);
			return listOrthoCaseNums.Count==0 ? new List<DbOrthoProcLink>() : ApiRows.List(new OrthoProcLinkFilter { OrthoCaseNums=listOrthoCaseNums }).OrderBy(x => x.OrthoProcLinkNum).ToList();
		}

		///<summary>There is one at most.</summary>
		public static List<DbOrthoProcLink> GetLinksOfProcedure(long procNum) {
			return procNum<=0 ? new List<DbOrthoProcLink>() : ApiRows.List(new OrthoProcLinkFilter { ProcNum=procNum }).OrderBy(x => x.OrthoProcLinkNum).ToList();
		}

		///<summary>The list takes one procedure at a time. Several are found by their patients' cases, which are few: three questions at most, and two where nobody has an ortho case.</summary>
		public static List<DbOrthoProcLink> GetLinksOfProcedures(IEnumerable<long> enumerableProcNums) {
			List<long> listProcNums=ToKeys(enumerableProcNums);
			if(listProcNums.Count<=1) {
				return GetLinksOfProcedure(listProcNums.FirstOrDefault());
			}
			List<DbOrthoCase> listOrthoCases=GetCasesOf(ProcedureRows.GetMany(listProcNums,hasNote:false).Select(x => x.PatNum));
			return GetLinksOfCases(listOrthoCases.Select(x => x.OrthoCaseNum)).FindAll(x => listProcNums.Contains(x.ProcNum));
		}

		///<summary>Of these patients, the finished ones too.</summary>
		public static List<DbOrthoCase> GetCasesOf(IEnumerable<long> enumerablePatNums) {
			List<long> listPatNums=ToKeys(enumerablePatNums);
			return listPatNums.Count==0 ? new List<DbOrthoCase>() : ApiRows.List(new OrthoCaseFilter { PatNums=listPatNums }).OrderBy(x => x.OrthoCaseNum).ToList();
		}

		private static List<long> ToKeys(IEnumerable<long> enumerableNums) {
			return enumerableNums.Where(x => x>0).Distinct().ToList();
		}
	}
}
