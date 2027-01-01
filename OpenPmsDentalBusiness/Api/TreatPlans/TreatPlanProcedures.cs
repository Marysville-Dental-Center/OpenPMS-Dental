// Which procedures Edit Treatment Plan saves on an active, an inactive or a new plan when somebody else put some on it, or took some off, while it was open (docs/port-notes/MA-ROUTE-TP.md, difference 22). The API takes the
// whole list of a plan's procedures, so what the window does not name comes off. Without a window and without the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	///<summary>One window's, from its opening on.</summary>
	public sealed class TreatPlanProcedures {
		private readonly HashSet<long> _hashSetOnPlan;
		private readonly HashSet<long> _hashSetShown;
		private readonly bool _isUnassigned;
		///<summary>What the window had at each save without an answer, which may have been done: what is on the plan since, or off it, can be this window's own.</summary>
		private readonly List<HashSet<long>> _listTries=new List<HashSet<long>>();

		///<param name="procNumsOnPlan">Those that the plan had when the window opened.</param>
		///<param name="procNumsShown">Those that the window showed on it: with an active plan also what is on an appointment.</param>
		///<param name="isUnassigned">The plan of the procedures that are on no other one. The audit takes one off it as soon as it is on another plan, so nobody has taken it off.</param>
		public TreatPlanProcedures(IEnumerable<long> procNumsOnPlan,IEnumerable<long> procNumsShown,bool isUnassigned) {
			_hashSetOnPlan=new HashSet<long>(procNumsOnPlan);
			_hashSetShown=new HashSet<long>(procNumsShown);
			_isUnassigned=isUnassigned;
		}

		///<summary>What the user did, and what somebody else did meanwhile: both count. A procedure is on the plan or it is not, so two people who changed the same one wanted the same. Only what is still planned: one
		///that was completed or deleted is off the plan, and the API would refuse it. On an active plan is everything that is on an appointment by now.</summary>
		///<param name="listProceduresWindow">As the window shows the plan.</param>
		///<param name="listProceduresPlannedNow">All planned ones of the patient, read just before the save.</param>
		///<param name="procNumsOnPlanNow">Those that the plan has now, read with them.</param>
		public List<DbProcedure> GetToSave(List<DbProcedure> listProceduresWindow,List<DbProcedure> listProceduresPlannedNow,IEnumerable<long> procNumsOnPlanNow,bool isActive) {
			HashSet<long> hashSetWindow=new HashSet<long>(listProceduresWindow.Select(x => x.ProcNum));
			HashSet<long> hashSetNow=new HashSet<long>(procNumsOnPlanNow);
			return listProceduresPlannedNow.FindAll(x => (isActive && (x.AptNum>0 || x.PlannedAptNum>0))
				|| (hashSetWindow.Contains(x.ProcNum) ? !IsTakenOffElsewhere(x.ProcNum,hashSetNow) : IsAddedElsewhere(x.ProcNum,hashSetNow)));
		}

		private bool IsTakenOffElsewhere(long procNum,HashSet<long> hashSetNow) {
			return _hashSetOnPlan.Contains(procNum) && !hashSetNow.Contains(procNum) && !_isUnassigned && _listTries.TrueForAll(x => x.Contains(procNum));
		}

		private bool IsAddedElsewhere(long procNum,HashSet<long> hashSetNow) {
			return hashSetNow.Contains(procNum) && !_hashSetShown.Contains(procNum) && !_hashSetOnPlan.Contains(procNum) && !_listTries.Exists(x => x.Contains(procNum));
		}

		///<summary>A save got no answer.</summary>
		public void NoteUnanswered(List<DbProcedure> listProceduresWindow) {
			_listTries.Add(new HashSet<long>(listProceduresWindow.Select(x => x.ProcNum)));
		}
	}
}
