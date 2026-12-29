// READS-TP (docs/port-notes/READS-TP.md, 2.4): what a tooth chart is drawn from, when an answer of the OpenPMS API has it (getTreatPlanModule with ToothChart). Without it whoever draws reads the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public sealed class ToothChartFacts {
		private readonly List<Procedure> _listProcedures;
		public List<ToothInitial> ListToothInitials { get; }
		public List<OrthoHardware> ListOrthoHardwares { get; }
		///<summary>The numbers of the procedures whose L is a lingual Class V.</summary>
		public HashSet<long> HashSetLingualClassV { get; }

		///<param name="listProcedures">Every one of the patient that is not deleted, with as much as the chart shows.</param>
		public ToothChartFacts(List<Procedure> listProcedures,HashSet<long> hashSetLingualClassV,List<ToothInitial> listToothInitials,List<OrthoHardware> listOrthoHardwares) {
			_listProcedures=listProcedures;
			HashSetLingualClassV=hashSetLingualClassV;
			ListToothInitials=listToothInitials;
			ListOrthoHardwares=listOrthoHardwares;
		}

		///<summary>New ones each time: who draws a treatment plan changes them.</summary>
		public List<Procedure> GetProcedures() {
			return _listProcedures.Select(x => x.Copy()).ToList();
		}
	}
}
