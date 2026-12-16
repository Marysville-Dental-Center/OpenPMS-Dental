// FB-4a (docs/specs/fb4-revisions.md, section 2.4): in Progress Notes, each group note's procedures are listed right above it, in their usual
// order, instead of where their date and status put them; the group note stays where its own date puts it. A procedure attached to more than one
// group note shown (a signed one and a new one beside it, FB-3g) goes above the newest. Rows the view hides stay hidden (only the rows given are
// ordered). Kept apart from the window so it is tested without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	public static class ProgNotesGroupOrder {
		///<summary>The rows with each group note's procedures moved right above it. funcProcNum gives a row's procedure (0 for a row that is no
		///procedure: a comm log, a task, an appointment); funcIsGroupNote tells a group note row. The newest group note is the one with the highest
		///ProcNum. Every row given comes back once.</summary>
		public static List<T> PutProceduresAboveGroupNotes<T>(List<T> listRows,Func<T,long> funcProcNum,Func<T,bool> funcIsGroupNote,
			List<ProcGroupItem> listProcGroupItems)
		{
			HashSet<long> hashSetGroupsShown=new HashSet<long>();
			for(int i=0;i<listRows.Count;i++) {
				if(funcIsGroupNote(listRows[i])) {
					hashSetGroupsShown.Add(funcProcNum(listRows[i]));
				}
			}
			//Each procedure's group note: the newest one shown that it is attached to.
			Dictionary<long,long> dictGroupByProc=new Dictionary<long,long>();
			for(int i=0;i<listProcGroupItems.Count;i++) {
				ProcGroupItem procGroupItem=listProcGroupItems[i];
				if(!hashSetGroupsShown.Contains(procGroupItem.GroupNum)) {
					continue;
				}
				if(!dictGroupByProc.TryGetValue(procGroupItem.ProcNum,out long groupNum) || procGroupItem.GroupNum>groupNum) {
					dictGroupByProc[procGroupItem.ProcNum]=procGroupItem.GroupNum;
				}
			}
			if(dictGroupByProc.Count==0) {
				return new List<T>(listRows);
			}
			Dictionary<long,List<T>> dictRowsByGroup=new Dictionary<long,List<T>>();
			for(int i=0;i<listRows.Count;i++) {
				long procNum=funcProcNum(listRows[i]);
				if(procNum==0 || funcIsGroupNote(listRows[i]) || !dictGroupByProc.TryGetValue(procNum,out long groupNum)) {
					continue;
				}
				if(!dictRowsByGroup.TryGetValue(groupNum,out List<T>? listRowsGroup)) {
					listRowsGroup=new List<T>();
					dictRowsByGroup[groupNum]=listRowsGroup;
				}
				listRowsGroup.Add(listRows[i]);
			}
			List<T> listOrdered=new List<T>(listRows.Count);
			for(int i=0;i<listRows.Count;i++) {
				long procNum=funcProcNum(listRows[i]);
				if(funcIsGroupNote(listRows[i])) {
					if(dictRowsByGroup.TryGetValue(procNum,out List<T>? listRowsGroup)) {
						listOrdered.AddRange(listRowsGroup);
					}
					listOrdered.Add(listRows[i]);
					continue;
				}
				if(procNum!=0 && dictGroupByProc.ContainsKey(procNum)) {
					continue;//listed above its group note
				}
				listOrdered.Add(listRows[i]);
			}
			return listOrdered;
		}
	}
}
