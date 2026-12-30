// READS-BILLING (docs/port-notes/READS-BILLING.md): the window of a repeating charge, opened from an Account that is read through the OpenPMS API: the patient and their other charges are in the Account's
// answer, so nothing is asked. Off in this build, where the database answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormRepeatChargeEdit {
		///<summary>Set by the Account when it is read through the API. Null: the database is asked.</summary>
		public Patient? PatientOfAccount { get; set; }
		///<summary>The patient's charges, with PatientOfAccount.</summary>
		public IReadOnlyList<RepeatCharge> ListRepeatChargesOfAccount { get; set; }=Array.Empty<RepeatCharge>();

		private Patient GetPatient() {
			return PatientOfAccount?.PatNum==_repeatCharge.PatNum ? PatientOfAccount : Patients.GetPat(_repeatCharge.PatNum);
		}

		///<summary>RepeatCharges.ActiveRepeatChargeExists.</summary>
		private bool HasActiveCharge() {
			if(PatientOfAccount?.PatNum!=_repeatCharge.PatNum) {
				return RepeatCharges.ActiveRepeatChargeExists(_repeatCharge.PatNum);
			}
			return ListRepeatChargesOfAccount.Any(x => x.PatNum==_repeatCharge.PatNum && x.DateStart.Year>=1880 && x.DateStart<=DateTime.Today && (x.DateStop.Year<1880 || x.DateStop>=DateTime.Today));
		}
	}
}
