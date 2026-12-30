// Visits on procedure buttons (docs/specs/fb3-revisions.md section 6; package FB-3e; owner, 2026-12-11: "looks good, build it"). Edit Procedure
// Button gives each code of a button a visit (1 to 99, or none); when the button is clicked in the Chart with the entry status Treatment Plan,
// each code with visit v gets the Treatment Plan priority at position last + v, where last is the position of the highest priority among the
// patient's treatment-planned procedures (0 with none). The visits are kept in the fork table procbuttonitemvisit, written with the button's
// items (ProcButtonItemVisits); the rules are pure and tested without a database (ProcButtonVisits).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>A procedure button code's visit (a row of procbuttonitemvisit).</summary>
	public class ProcButtonItemVisit {
		public long ProcButtonItemVisitNum;
		public long ProcButtonItemNum;
		public int Visit;
	}

	///<summary>A code of a procedure button with its visit (0: none), in the button's order.</summary>
	public class ProcButtonCodeVisit {
		public long ProcButtonItemNum;
		public long CodeNum;
		public int Visit;
	}

	///<summary>The visits' rules, without a database.</summary>
	public static class ProcButtonVisits {
		public const int VISIT_MAXIMUM=99;
		///<summary>Visit of selected offers 1 to this, and blank.</summary>
		public const int VISIT_OF_SELECTED_MAXIMUM=20;

		///<summary>A visit typed in its cell: blank is 0 (none); 1 to 99; anything else is refused (null).</summary>
		public static int? ParseVisit(string? text) {
			string textTrimmed=(text??"").Trim();
			if(textTrimmed=="") {
				return 0;
			}
			if(!int.TryParse(textTrimmed,NumberStyles.None,CultureInfo.InvariantCulture,out int visit) || visit<1 || visit>VISIT_MAXIMUM) {
				return null;
			}
			return visit;
		}

		///<summary>The patient's last visit: the 1-based position in the priority list (in its order) of the highest priority among the patient's
		///treatment-planned procedures; 0 when none has a priority of the list.</summary>
		public static int GetLastVisit(IEnumerable<long> listPriorityNumsTreatPlanned,IList<long> listPriorityNumsInOrder) {
			int last=0;
			foreach(long priorityNum in listPriorityNumsTreatPlanned) {
				int index=listPriorityNumsInOrder.IndexOf(priorityNum);
				last=Math.Max(last,index+1);
			}
			return last;
		}

		///<summary>Each code's visit, the codes in the order the Chart adds them (listCodeNums) matched to the button's codes in its order: a code
		///that is on the button twice takes its visits in turn. 0 where the code has none.</summary>
		public static int[] MatchVisits(IList<long> listCodeNums,IEnumerable<ProcButtonCodeVisit> listCodeVisits) {
			List<ProcButtonCodeVisit> listUnused=listCodeVisits.ToList();
			int[] arrayVisits=new int[listCodeNums.Count];
			for(int i=0;i<listCodeNums.Count;i++) {
				ProcButtonCodeVisit? codeVisit=listUnused.FirstOrDefault(x => x.CodeNum==listCodeNums[i]);
				if(codeVisit==null) {
					continue;
				}
				listUnused.Remove(codeVisit);
				arrayVisits[i]=codeVisit.Visit;
			}
			return arrayVisits;
		}

		///<summary>The 1-based priority position of each visit after the last one: last + v; 0 for a code with no visit.</summary>
		public static int[] GetPositions(int lastVisit,IList<int> listVisits) {
			return listVisits.Select(x => x>0 ? lastVisit+x : 0).ToArray();
		}

		///<summary>The names of the priorities to add at the end of a list of countPriorities so it reaches positionMaximum: their numbers ("7",
		///"8"), as the Definitions window names a new one by default. Empty when the list is long enough.</summary>
		public static List<string> GetPrioritiesToAdd(int countPriorities,int positionMaximum) {
			List<string> listNames=new List<string>();
			for(int position=countPriorities+1;position<=positionMaximum;position++) {
				listNames.Add(position.ToString(CultureInfo.InvariantCulture));
			}
			return listNames;
		}
	}

	///<summary>The visits of the procedure buttons' codes in procbuttonitemvisit.</summary>
	public class ProcButtonItemVisits {
		///<summary>The button's procedure codes (not its Auto Codes) in its order, each with its visit (0: none).</summary>
		public static List<ProcButtonCodeVisit> GetCodeVisitsForButton(long procButtonNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ProcButtonCodeVisit>>(MethodBase.GetCurrentMethod(),procButtonNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-CLINICAL: without the items' own numbers, which nobody asks
				Api.ProcButtonWhole procButtonWhole;
				try {
					procButtonWhole=Api.SetupLists.SetupListCalls.Send<Api.ProcButtonWhole>(new Api.ApiCall(Api.ApiOperations.GetProcButtonWhole) {
						PathValues=new Dictionary<string,long> { [nameof(ProcButton.ProcButtonNum)]=procButtonNum } }).Value!;
				}
				catch(Api.ApiException ex) when(ex.Status==404) {
					return new List<ProcButtonCodeVisit>();//deleted meanwhile
				}
				if(procButtonWhole.Codes==null) {//missing is not empty
					throw Api.Rows.ApiRowValues.MakeInvalidAnswer(Api.ApiOperations.GetProcButtonWhole.OperationId,nameof(Api.ProcButtonWhole.Codes));
				}
				return procButtonWhole.Codes.FindAll(x => x.CodeNum>0).ConvertAll(x => new ProcButtonCodeVisit { CodeNum=x.CodeNum??0,Visit=x.Visit??0 });
			}
			string command="SELECT procbuttonitem.ProcButtonItemNum,procbuttonitem.CodeNum,COALESCE(procbuttonitemvisit.Visit,0) Visit "
				+"FROM procbuttonitem "
				+"LEFT JOIN procbuttonitemvisit ON procbuttonitemvisit.ProcButtonItemNum=procbuttonitem.ProcButtonItemNum "
				+"WHERE procbuttonitem.ProcButtonNum="+POut.Long(procButtonNum)+" AND procbuttonitem.CodeNum>0 "
				+"ORDER BY procbuttonitem.ItemOrder,procbuttonitem.ProcButtonItemNum";
			DataTable table=DataCore.GetTable(command);
			List<ProcButtonCodeVisit> listCodeVisits=new List<ProcButtonCodeVisit>();
			foreach(DataRow dataRow in table.Rows) {
				listCodeVisits.Add(new ProcButtonCodeVisit {
					ProcButtonItemNum=PIn.Long(dataRow["ProcButtonItemNum"].ToString()),
					CodeNum=PIn.Long(dataRow["CodeNum"].ToString()),
					Visit=PIn.Int(dataRow["Visit"].ToString()),
				});
			}
			return listCodeVisits;
		}

		///<summary>A row for each item with a visit (1 to 99); an item without one gets none.</summary>
		public static void InsertMany(List<ProcButtonItemVisit> listVisits) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listVisits);
				return;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("procbuttonitemvisit");
			foreach(ProcButtonItemVisit visit in listVisits) {
				if(visit.ProcButtonItemNum<=0 || visit.Visit<1 || visit.Visit>ProcButtonVisits.VISIT_MAXIMUM) {
					continue;
				}
				DataCore.NonQ("INSERT INTO procbuttonitemvisit (ProcButtonItemNum,Visit) VALUES ("+POut.Long(visit.ProcButtonItemNum)+","
					+POut.Int(visit.Visit)+")");
			}
		}

		///<summary>Deletes the visits of a button's items; called before the items are deleted (ProcButtonItems.DeleteAllForButton, ProcButtons.Delete).</summary>
		public static void DeleteForButton(long procButtonNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),procButtonNum);
				return;
			}
			DataCore.NonQ("DELETE procbuttonitemvisit FROM procbuttonitemvisit "
				+"INNER JOIN procbuttonitem ON procbuttonitem.ProcButtonItemNum=procbuttonitemvisit.ProcButtonItemNum "
				+"WHERE procbuttonitem.ProcButtonNum="+POut.Long(procButtonNum));
		}

		///<summary>Deletes one item's visit; called before the item is deleted (ProcButtonItems.Delete).</summary>
		public static void DeleteForItem(long procButtonItemNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),procButtonItemNum);
				return;
			}
			DataCore.NonQ("DELETE FROM procbuttonitemvisit WHERE ProcButtonItemNum="+POut.Long(procButtonItemNum));
		}

		///<summary>Deletes every visit; called when every button is deleted (ProcButtons.SetToDefault).</summary>
		public static void DeleteAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod());
				return;
			}
			DataCore.NonQ("DELETE FROM procbuttonitemvisit");
		}

		///<summary>Adds Treatment Plan priorities at the end of the list until it has positionMaximum visible ones, named by their number, as the
		///Definitions window adds them; logged. Returns the visible priorities in their order afterwards.</summary>
		public static List<Def> AddPrioritiesUpTo(int positionMaximum) {
			Meth.NoCheckMiddleTierRole();
			List<Def> listDefsVisible=Defs.GetDefsForCategory(DefCat.TxPriorities,true);
			List<string> listNames=ProcButtonVisits.GetPrioritiesToAdd(listDefsVisible.Count,positionMaximum);
			if(listNames.Count==0) {
				return listDefsVisible;
			}
			int itemOrder=Defs.GetDefsForCategory(DefCat.TxPriorities).Select(x => x.ItemOrder).DefaultIfEmpty(-1).Max()+1;
			foreach(string name in listNames) {
				Def def=new Def { Category=DefCat.TxPriorities,ItemName=name,ItemOrder=itemOrder };
				Defs.Insert(def);
				itemOrder++;
				Defs.MakeLogEntry(Lans.g("Defintions","Definition created:")+" "+def.ItemName+" "
					+Lans.g("Defintions","with category:")+" "+def.Category.GetDescription()+" (FB-3e: a procedure button's visit)");
			}
			Defs.RefreshCache();//the caller tells the other computers (DataValid.SetInvalid(InvalidType.Defs))
			return Defs.GetDefsForCategory(DefCat.TxPriorities,true);
		}
	}
}
