// READS-RD6 (docs/port-notes/READS-RD6.md, part 1): where somebody is in a list that is filled again by itself: the rows they selected and the row at the top stay, though others came before, between or after
// them. Somebody at the end of the list stays at the end.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public sealed class GridPlace {
		private readonly HashSet<string> _hashSetSelected=new HashSet<string>();
		private readonly bool _isAtEnd;
		private readonly int _scrollValue;
		///<summary>The row at the top, and by how much it is scrolled beyond its upper edge. "" for none.</summary>
		private readonly string _keyTop="";
		private readonly int _offset;

		///<param name="gridOD">As it is before it is filled again.</param>
		///<param name="listKeys">What each of its rows stands for, in their order. Several rows may have the same key.</param>
		public GridPlace(GridOD gridOD,IReadOnlyList<string> listKeys) {
			_scrollValue=gridOD.ScrollValue;
			gridOD.ScrollToEnd();
			_isAtEnd=gridOD.ScrollValue==_scrollValue;
			gridOD.ScrollValue=_scrollValue;
			if(listKeys.Count!=gridOD.ListGridRows.Count) {
				return;
			}
			List<string> listKeysNumbered=Number(listKeys);
			_hashSetSelected.UnionWith(gridOD.SelectedIndices.Select(x => listKeysNumbered[x]));
			int index=gridOD.ListGridRows.FindIndex(x => x.State.YPos+x.State.HeightTotal>_scrollValue);
			if(index>=0) {
				_keyTop=listKeysNumbered[index];
				_offset=_scrollValue-gridOD.ListGridRows[index].State.YPos;
			}
		}

		///<summary>After the grid was filled again.</summary>
		public void Restore(GridOD gridOD,IReadOnlyList<string> listKeys) {
			List<string> listKeysNumbered=listKeys.Count==gridOD.ListGridRows.Count ? Number(listKeys) : new List<string>();
			gridOD.SetAll(false);
			for(int i=0;i<listKeysNumbered.Count;i++) {
				if(_hashSetSelected.Contains(listKeysNumbered[i])) {
					gridOD.SetSelected(i,true);
				}
			}
			if(_isAtEnd) {
				gridOD.ScrollToEnd();
				return;
			}
			int index=_keyTop=="" ? -1 : listKeysNumbered.IndexOf(_keyTop);
			gridOD.ScrollValue=index<0 ? _scrollValue : gridOD.ListGridRows[index].State.YPos+_offset;
		}

		///<summary>Rows with the same key are told apart by their order.</summary>
		private static List<string> Number(IReadOnlyList<string> listKeys) {
			Dictionary<string,int> dictCounts=new Dictionary<string,int>();
			List<string> listKeysNumbered=new List<string>();
			foreach(string key in listKeys) {
				int count=dictCounts.GetValueOrDefault(key);
				dictCounts[key]=count+1;
				listKeysNumbered.Add(key+"#"+count.ToString(System.Globalization.CultureInfo.InvariantCulture));
			}
			return listKeysNumbered;
		}
	}
}
