// READS-APPT-LISTS (docs/port-notes/READS-APPT-LISTS.md): what an e-mail template says of a patient beyond the patient's own record, from one answer of the OpenPMS API. The functions that fill in a template take it
// in place of their own questions to the database; the words and the dates are written by them either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>Everything is known: null or empty says that there is none.</summary>
	public sealed class MessageFacts {
		///<summary>The next one that is scheduled, in whatever clinic: its time, when the patient is asked to come, and its provider.</summary>
		public Appointment? AppointmentNext;
		///<summary>Of AppointmentNext, a line for each.</summary>
		public List<string> ListProcedureLines=new List<string>();
		///<summary>The latest of the patient's recalls; year 1 without a date.</summary>
		public DateTime DateRecallDue;
		public string MonthlyCardsOnFile="";
		public Patient? Guarantor;
		///<summary>The guarantor first.</summary>
		public List<Patient> ListFamily=new List<Patient>();
		///<summary>Who referred the patient, in the order of the referrals.</summary>
		public List<Referral> ListReferralsFrom=new List<Referral>();
	}
}
