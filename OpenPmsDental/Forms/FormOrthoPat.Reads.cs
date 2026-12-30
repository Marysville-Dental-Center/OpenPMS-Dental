// READS-ORTHO, part 4 (docs/port-notes/READS-ORTHO.md): the orthodontic setup of a coverage read through the OpenPMS API: the patient's name when the window that opens it doesn't have it, and, only when a day for the
// next claim is saved, whether a banding was completed. Off in this build, where the database answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	public partial class FormOrthoPat {
		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.InsuranceSetup);

		///<summary>For a window that doesn't have the coverage's patient. False, having said why, when there is no answer.</summary>
		public static bool TryGetPatient(Form owner,long patNum,out Patient? patient) {
			if(!IsReadThroughApi) {
				patient=Patients.GetLim(patNum);
				return true;
			}
			Patient? patientRead=null;
			bool isRead=ApiListWindow.TryRead(owner,() => patientRead=ApiRows.Get<Patient>(patNum));
			patient=patientRead;
			return isRead && patient!=null;
		}

		///<summary>Null, having said why, when nobody knows.</summary>
		private bool? GetHasBanding() {
			List<long> listOrthoCodeNums=ProcedureCodes.GetOrthoBandingCodeNums();
			if(!IsReadThroughApi) {
				return Procedures.GetProcsByStatusForPat(_patPlan.PatNum,ProcStat.C).Exists(x => listOrthoCodeNums.Contains(x.CodeNum));
			}
			bool hasBanding=false;
			return ApiListWindow.TryRead(this,() => hasBanding=ApiRows.List(new ProcedureFilter { PatNum=_patPlan.PatNum }).Any(x => x.ProcStatus==ProcStat.C && listOrthoCodeNums.Contains(x.CodeNum)))
				? hasBanding : (bool?)null;
		}
	}
}
