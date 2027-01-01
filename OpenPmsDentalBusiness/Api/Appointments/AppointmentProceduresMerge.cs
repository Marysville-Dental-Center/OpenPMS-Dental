// Edit Appointment: what others did with the procedures of the appointment while its window was open (docs/port-notes/LOST-CHANGES.md). The save sends all the procedures that the appointment is to have,
// so each is compared three ways: as it was stored when the window read it, as it is stored now, and as it is ticked. What the user did not touch stays as it is stored.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public sealed class AppointmentProceduresMerge {
		///<summary>Put on the appointment elsewhere, and not ticked here: to be ticked.</summary>
		public List<Procedure> Added { get; }=new List<Procedure>();
		///<summary>Taken off it elsewhere, and still ticked here: to be unticked.</summary>
		public List<Procedure> Removed { get; }=new List<Procedure>();
		///<summary>Ticked here, and not among the patient's procedures for it any more: deleted, or done on another appointment. A save that names one is refused.</summary>
		public List<Procedure> Gone { get; }=new List<Procedure>();

		///<param name="dictStoredBefore">By number, whether each procedure was on the appointment as this window knows it: from its last answer, or its own last save.</param>
		///<param name="listShownBefore">The window's rows until now.</param>
		///<param name="listNow">As they are stored now.</param>
		///<param name="hashSetTicked">The numbers of those ticked in the window.</param>
		///<param name="hashSetOwn">Changed from this window itself since, in Edit Procedure: no news to its user, and they stay ticked as they are.</param>
		public AppointmentProceduresMerge(IReadOnlyDictionary<long,bool> dictStoredBefore,IEnumerable<Procedure> listShownBefore,IReadOnlyCollection<Procedure> listNow,Func<Procedure,bool> funcIsOnAppointment,
			HashSet<long> hashSetTicked,HashSet<long> hashSetOwn)
		{
			foreach(Procedure procedure in listNow.Where(x => !hashSetOwn.Contains(x.ProcNum))) {
				bool wasOn=dictStoredBefore.TryGetValue(procedure.ProcNum,out bool isOnBefore) && isOnBefore;
				bool isOn=funcIsOnAppointment(procedure);
				bool isTicked=hashSetTicked.Contains(procedure.ProcNum);
				if(isTicked!=wasOn || isOn==wasOn) {
					continue;//the user's own choice, or nothing happened
				}
				(isOn ? Added : Removed).Add(procedure);
			}
			HashSet<long> hashSetNow=listNow.Select(x => x.ProcNum).ToHashSet();
			Gone.AddRange(listShownBefore.Where(x => hashSetTicked.Contains(x.ProcNum) && !hashSetNow.Contains(x.ProcNum) && !hashSetOwn.Contains(x.ProcNum)));
		}

		public bool IsAnything => Added.Count+Removed.Count+Gone.Count>0;
	}

	///<summary>A procedure that is still there, and is another now than the user knows it: what they would set complete, and charge, is not what they saw.</summary>
	public sealed class ProcedureChangedElsewhere {
		public Procedure Before { get; }
		public Procedure Now { get; }
		///<summary>Another code, tooth, surface or range of teeth.</summary>
		public bool IsWorkChanged => Before.CodeNum!=Now.CodeNum || !IsSame(Before.ToothNum,Now.ToothNum) || !IsSame(Before.Surf,Now.Surf) || !IsSame(Before.ToothRange,Now.ToothRange);
		public bool IsStatusChanged => Before.ProcStatus!=Now.ProcStatus;
		///<summary>With its quantity.</summary>
		public bool IsFeeChanged => IsOther(Before.ProcFeeTotal,Now.ProcFeeTotal);
		public bool IsDiscountChanged => IsOther(Before.Discount,Now.Discount);
		public bool IsProviderChanged => Before.ProvNum!=Now.ProvNum;

		private ProcedureChangedElsewhere(Procedure procedureBefore,Procedure procedureNow) {
			Before=procedureBefore;
			Now=procedureNow;
		}

		///<summary>Null when nothing is another that the user goes by. Notes, estimates and the like are not looked at.</summary>
		public static ProcedureChangedElsewhere? Compare(Procedure procedureBefore,Procedure procedureNow) {
			ProcedureChangedElsewhere procedureChangedElsewhere=new ProcedureChangedElsewhere(procedureBefore,procedureNow);
			return procedureChangedElsewhere.IsWorkChanged || procedureChangedElsewhere.IsStatusChanged || procedureChangedElsewhere.IsFeeChanged || procedureChangedElsewhere.IsDiscountChanged
				|| procedureChangedElsewhere.IsProviderChanged ? procedureChangedElsewhere : null;
		}

		private static bool IsSame(string? text1,string? text2) {
			return string.Equals(text1??"",text2??"",StringComparison.Ordinal);
		}

		private static bool IsOther(double amount1,double amount2) {
			return Math.Abs(amount1-amount2)>=0.005;
		}
	}
}
