// Which kinds of workflow jobs Workflow Setup offers a preview of (docs/specs/openpms-api-mode.md, 3.7.1). The one place where that is said.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>A preview shows what a run of the job would do. It is offered for the kinds of jobs that have one; for every other one, and for a kind that this build does not know,
	///it is not.</summary>
	public static class JobPreviews {
		private static readonly HashSet<string> _hashSetJobTypes=new HashSet<string>(StringComparer.Ordinal) {
			//messages and booking
			"AppointmentReminder","BookingConfirmation","FollowUpSequence","MissedCallFollowUp","RecallReminder","SchedulingReleaseNotice",
			//tasks and lists for staff
			"AttendancePolicy","MetricsDigest","StaffList",
			//claims
			"ClaimSnapshot","ClaimsSentCheck","ClearinghouseCollection","PredeterminationFollowUp",
			//upkeep, and what is fetched
			"CareCreditQuickScreen","CareCreditResults","EmailInbox","MergeDuplicateCharts","RecallSync","SignalPurge" };
		///<summary>The API's refusal for a kind without a preview; its detail says that nothing was done, and where to look instead.</summary>
		public const string CodeUnavailable="preview_unavailable";
		public const string TextNotOffered="Preview is not offered for this kind of job: it is not certain that it would change nothing.";

		public static bool IsOffered(string? jobType) {
			return jobType!=null && _hashSetJobTypes.Contains(jobType);
		}
	}
}
