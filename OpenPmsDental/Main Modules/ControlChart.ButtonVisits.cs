// FB-3e (docs/specs/fb3-revisions.md, section 6.2): a procedure button's visits in the Chart. When a button whose codes have visits is clicked
// with the entry status Treatment Plan, each code with visit v gets the Treatment Plan priority at position last + v, where last is the position
// of the highest priority among the patient's treatment-planned procedures (0 with none); a code with no visit takes the Priority box, as
// today. Missing priorities are added at the end of the list. The rules are ProcButtonVisits' (tested without a window or a database).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class ControlChart {
		///<summary>The priority of the code being added by a procedure button's click, from its visit; 0 when it has none (the Priority box).</summary>
		private long _priorityNumVisit;

		///<summary>The priority for a new procedure: its button visit's, else the Priority box's, else none.</summary>
		private long GetPriorityNumForNew() {
			if(_priorityNumVisit!=0) {
				return _priorityNumVisit;
			}
			if(comboPriority.SelectedIndex!=0) {
				return comboPriority.GetSelectedDefNum();
			}
			return 0;
		}

		///<summary>Each code's priority from its visit on the button (0: none), for the codes in the order the click adds them. All 0 for a quick
		///button, a button without visits, or an entry status other than Treatment Plan. Null when the list of priorities is too short and can't be made longer: the user has been told, and nothing is to be entered.
		///</summary>
		private long[] ButtonVisits_GetPriorities(ProcButton procButton,List<long> listCodeNums) {
			long[] arrayPriorityNums=new long[listCodeNums.Count];
			if(procButton==null || listCodeNums.Count==0 || _procStatNew!=ProcStat.TP) {
				return arrayPriorityNums;
			}
			int[] arrayVisits=ProcButtonVisits.MatchVisits(listCodeNums,ProcButtonItemVisits.GetCodeVisitsForButton(procButton.ProcButtonNum));
			if(arrayVisits.All(x => x==0)) {
				return arrayPriorityNums;
			}
			Pd.FillIfNeeded(EnumPdTable.Procedure);
			List<Def> listDefsPriority=Defs.GetDefsForCategory(DefCat.TxPriorities,true);
			List<long> listPriorityNumsPlanned=Pd.ListProcedures.FindAll(x => x.ProcStatus==ProcStat.TP || x.ProcStatus==ProcStat.TPi)
				.Select(x => x.Priority).ToList();
			int lastVisit=ProcButtonVisits.GetLastVisit(listPriorityNumsPlanned,listDefsPriority.Select(x => x.DefNum).ToList());
			int[] arrayPositions=ProcButtonVisits.GetPositions(lastVisit,arrayVisits);
			int positionMaximum=arrayPositions.Max();
			if(positionMaximum>listDefsPriority.Count) {
				//A new priority is a definition, and the OpenPMS API takes none from somebody who may not change definitions. Said here, before anything is entered.
				if(!Security.IsAuthorized(EnumPermType.DefEdit,true)) {
					MessageBox.Show(this,Lan.g(this,"Nothing was entered. This button puts its codes on later visits, and the practice has too few treatment plan priorities for them:")+" "
						+listDefsPriority.Count+" "+Lan.g(this,"of")+" "+positionMaximum+".\r\n"
						+Lan.g(this,"Adding them needs the permission")+" "+GroupPermissions.GetDesc(EnumPermType.DefEdit)+". "
						+Lan.g(this,"Somebody who has it can click this button for the patient, or add the priorities in Setup, Definitions, Treat' Plan Priorities."));
					return null;
				}
				try {
					listDefsPriority=ProcButtonItemVisits.AddPrioritiesUpTo(positionMaximum);
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					ProceduresQuestionL.ShowRefusal(this,ex);
					return null;
				}
				DataValid.SetInvalid(InvalidType.Defs);
				ButtonVisits_FillPriorityCombo(listDefsPriority);
				Logger.WriteLine("FB-3e: priorities added up to "+positionMaximum+" for procedure button "+procButton.ProcButtonNum,"Chart");
			}
			for(int i=0;i<arrayPositions.Length;i++) {
				if(arrayPositions[i]>0 && arrayPositions[i]<=listDefsPriority.Count) {
					arrayPriorityNums[i]=listDefsPriority[arrayPositions[i]-1].DefNum;
				}
			}
			return arrayPriorityNums;
		}

		///<summary>The Priority box with the priorities added, its choice kept.</summary>
		private void ButtonVisits_FillPriorityCombo(List<Def> listDefsPriority) {
			long priorityNumSelected=comboPriority.SelectedIndex>0 ? comboPriority.GetSelectedDefNum() : 0;
			comboPriority.Items.Clear();
			comboPriority.Items.AddDefNone(Lan.g(this,"no priority"));
			comboPriority.Items.AddDefs(listDefsPriority);
			comboPriority.SelectedIndex=0;
			for(int i=0;i<listDefsPriority.Count;i++) {
				if(listDefsPriority[i].DefNum==priorityNumSelected) {
					comboPriority.SelectedIndex=i+1;
				}
			}
		}
	}
}
