// Patients - Raw and Referrals - Raw: what was chosen and typed for each condition of the list, so that Change Row can put it back into the boxes. A condition with several values has a row for each.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDental {
	public sealed class RawConditionInput {
		///<summary>Places in the box of the fields, and in the list of the comparisons.</summary>
		public int IdxField;
		public int IdxComparison;
		public string Text="";
		///<summary>The values chosen in the list, by their places.</summary>
		public List<int> ListIndices=new List<int>();
	}

	///<summary>Goes row by row with the list of the conditions.</summary>
	public sealed class RawConditionInputs {
		private readonly List<RawConditionInput> _listInputs=new List<RawConditionInput>();
		///<summary>The condition that is in the boxes to be changed: Add puts the new one in its place. Null when Add adds one.</summary>
		public RawConditionInput? Changing { get; private set; }

		public void Add(RawConditionInput rawConditionInput,int countRows) {
			_listInputs.AddRange(Enumerable.Repeat(rawConditionInput,countRows));
		}

		public void Remove(IEnumerable<int> places) {
			foreach(int place in places.Distinct().OrderByDescending(x => x)) {
				_listInputs.RemoveAt(place);
			}
		}

		public RawConditionInput BeginChange(int place) {
			Changing=_listInputs[place];
			return Changing;
		}

		///<summary>The rows that the new condition replaces, none when one was added; the change is over then.</summary>
		public List<int> EndChange() {
			List<int> listPlaces=Changing==null ? new List<int>() : Enumerable.Range(0,_listInputs.Count).Where(x => _listInputs[x]==Changing).ToList();
			Changing=null;
			return listPlaces;
		}
	}
}
