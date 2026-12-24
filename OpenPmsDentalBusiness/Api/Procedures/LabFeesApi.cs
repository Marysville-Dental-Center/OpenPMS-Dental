// Canada (docs/specs/api-procedures.md, 7.1): the lab fees typed in Edit Procedure go with its save (ProcedureSave.LabFees), and the OpenPMS API changes, makes, attaches
// or takes away the lab procedures. What the window checks before is here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class LabFeesApi {
		///<summary>Whether a lab procedure is added: the procedure must not be on a claim then.</summary>
		public static bool IsAdding(List<Procedure> listProceduresLab,params double[] arrayFees) {
			for(int i=0;i<arrayFees.Length;i++) {
				if(arrayFees[i]!=0 && i>=listProceduresLab.Count) {
					return true;
				}
			}
			return false;
		}
	}
}
