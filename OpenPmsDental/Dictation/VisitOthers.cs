// SCRIBE-8 (docs/port-notes/SCRIBE-8.md, "Which day, and which note"): a patient can have two appointments in a day. What is charted for the other one is not
// the recorded visit's. What was planned at the visit for an appointment of another day is.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>What belongs to another appointment of the day of a visit. For one question of the user's: it reads each appointment once.</summary>
	public sealed class VisitOthers {
		private readonly long _aptNum;
		private readonly DateTime _date;
		private readonly Dictionary<long,bool> _dictIsOther=new Dictionary<long,bool>();

		///<summary>aptNum: the visit's own, 0 when nothing is another's.</summary>
		public VisitOthers(long aptNum,DateTime date) {
			_aptNum=aptNum;
			_date=date.Date;
		}

		public bool Has(Procedure procedure) {
			if(_aptNum==0 || procedure.AptNum==0 || procedure.AptNum==_aptNum) {
				return false;
			}
			if(!_dictIsOther.TryGetValue(procedure.AptNum,out bool isOther)) {
				isOther=Appointments.GetOneApt(procedure.AptNum)?.AptDateTime.Date==_date;
				_dictIsOther[procedure.AptNum]=isOther;
			}
			return isOther;
		}

		///<summary>A group note with something of the other appointment attached to it, and nothing of the visit's own.</summary>
		public bool HasNote(long groupNum) {
			if(_aptNum==0) {
				return false;
			}
			List<Procedure> listProcedures=ProcGroupItems.GetForGroup(groupNum).Select(x => Procedures.GetOneProc(x.ProcNum,false)).Where(x => x!=null).ToList();
			return listProcedures.Any(Has) && !listProcedures.Any(x => x.AptNum==_aptNum);
		}
	}
}
