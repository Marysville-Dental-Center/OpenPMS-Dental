// CODES-SEVERAL (docs/specs/choose-several-codes.md): the procedure codes chosen in the Procedure Codes list, in the order they were chosen. The list shows only what is searched for, so what was chosen
// under another search or category is kept here until a click without Ctrl or Shift, or Clear.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public sealed class ProcCodesChosen {
		private readonly List<ProcedureCode> _listChosen=new List<ProcedureCode>();

		///<summary>In the order they were chosen.</summary>
		public IReadOnlyList<ProcedureCode> Chosen => _listChosen;

		public ProcCodesChosen(IEnumerable<ProcedureCode> enumerableChosen) {
			_listChosen.AddRange(enumerableChosen);
		}

		public bool IsChosen(long codeNum) {
			return _listChosen.Exists(x => x.CodeNum==codeNum);
		}

		///<summary>After a click: listShown is what the list shows, listSelected what is selected of it. Says nothing of the codes that the list does not show.</summary>
		public void Take(IEnumerable<ProcedureCode> listShown,IEnumerable<ProcedureCode> listSelected) {
			HashSet<long> hashSetShown=listShown.Select(x => x.CodeNum).ToHashSet();
			List<ProcedureCode> listNow=listSelected.ToList();
			_listChosen.RemoveAll(x => hashSetShown.Contains(x.CodeNum) && !listNow.Exists(y => y.CodeNum==x.CodeNum));
			_listChosen.AddRange(listNow.FindAll(x => !IsChosen(x.CodeNum)));
		}

		public void Add(ProcedureCode procedureCode) {
			if(!IsChosen(procedureCode.CodeNum)) {
				_listChosen.Add(procedureCode);
			}
		}

		public void Clear() {
			_listChosen.Clear();
		}

		///<summary>For the line under the list; "" while none is chosen.</summary>
		public string GetText() {
			return _listChosen.Count==0 ? "" : Lan.g("FormProcCodes","Chosen")+" ("+_listChosen.Count+"): "+string.Join(", ",_listChosen.Select(x => x.ProcCode));
		}
	}
}
