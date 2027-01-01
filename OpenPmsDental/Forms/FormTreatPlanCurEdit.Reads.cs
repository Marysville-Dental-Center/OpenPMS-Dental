// READS-TP (docs/port-notes/READS-TP.md, 2.3): Edit Treatment Plan of an active, an inactive or a new plan, opened with one answer of the OpenPMS API, and saved after the same question once more.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental {
	public partial class FormTreatPlanCurEdit {
		///<summary>Only with the area's saves: a save that writes the database works with rows that the answer does not have.</summary>
		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.TreatmentPlans) && TreatPlanCalls.IsOn();
		///<summary>Null until it is there, and for good while the program reads the database.</summary>
		private TreatPlanCurEditData? _treatPlanCurEditData;
		///<summary>The last save without an answer: what the window had, and what was sent of the procedures.</summary>
		private (string window,List<Procedure> listProcedures)? _saveUnanswered;
		///<summary>The plan as each save without an answer sent it.</summary>
		private readonly List<TreatPlan> _listTreatPlansUnanswered=new List<TreatPlan>();

		private void Reads_Open() {
			long patNum=TreatPlanCur.PatNum;
			long treatPlanNum=TreatPlanCur.TreatPlanNum;
			ApiWindowRead.Open(this,LayoutManager,() => TreatPlanCurEditData.Read(patNum,treatPlanNum),Reads_Fill,Reads_Refused);
		}

		private void Reads_Fill(TreatPlanCurEditData treatPlanCurEditData) {
			_treatPlanCurEditData=treatPlanCurEditData;
			if(treatPlanCurEditData.TreatPlan==null) {
				TreatPlanCur.TPType=treatPlanCurEditData.HasDiscountPlan ? TreatPlanType.Discount : TreatPlanType.Insurance;
			}
			else {
				TreatPlanCur=treatPlanCurEditData.TreatPlan;
				_treatPlanOld=TreatPlanCur.Copy();
			}
			_treatPlanUnassigned=new TreatPlan { TreatPlanNum=treatPlanCurEditData.TreatPlanNumUnassigned };//only its number counts
			_listTreatPlanAttachesAll=treatPlanCurEditData.ListTreatPlanAttaches;
			_listProceduresAll=treatPlanCurEditData.ListProcedures;
			_listAppointments=treatPlanCurEditData.ListAppointments;
			Fill();
		}

		private void Reads_Refused(ApiException apiException) {
			if(apiException.Status==404) {
				MsgBox.Show(this,"This treatment plan no longer exists.");
			}
			else {
				MessageBox.Show(this,Lan.g(this,"The treatment plan cannot be opened now.")+"\r\n"+TreatPlanCalls.GetUserText(apiException));
			}
			DialogResult=DialogResult.Cancel;
		}

		///<summary>With the L of a lingual Class V as L5, and a facial one as B5 or F5.</summary>
		private string GetSurfShown(Procedure procedure) {
			return _treatPlanCurEditData==null ? ProcLingualClassVs.SurfToDisplay(procedure)
				: Tooth.SurfTidyFromDbToDisplay(ProcLingualClassVs.MarkSurf(procedure,_treatPlanCurEditData.HashSetLingualClassV),procedure.ToothNum);
		}

		#region The save through the API
		///<summary>With what somebody else put on the plan, or took off it, since the window opened. After a save without an answer the same one goes again as it was, before anything is read: else what this window had
		///changed itself would look like somebody else's. Throws ApiException.</summary>
		private void SaveRouted() {
			string window=GetTextOfSave();
			List<Procedure> listProcedures;
			(TreatPlan treatPlan,string eTag)? stored=null;
			if(_saveUnanswered?.window==window && TreatPlanCalls.IsUnanswered(TreatPlanCur)) {
				listProcedures=_saveUnanswered.Value.listProcedures;
			}
			else {
				listProcedures=ReadToSave(out stored);
			}
			try {
				TreatPlanSaves.SaveCurrent(TreatPlanCur,_treatPlanOld,_makeActive,listProcedures,stored,_listTreatPlansUnanswered);
			}
			catch(ApiException) when(TreatPlanCalls.IsUnanswered(TreatPlanCur)) {
				_treatPlanProcedures.NoteUnanswered(_listProcedures);
				_listTreatPlansUnanswered.Add(TreatPlanCur.Copy());
				_saveUnanswered=(window,listProcedures);
				throw;
			}
		}

		///<summary>What is planned by now, and what is on the plan. Through the API the plan's own text comes with them, so the save reads nothing itself; else stored is null.</summary>
		private List<Procedure> ReadToSave(out (TreatPlan treatPlan,string eTag)? stored) {
			long treatPlanNum=_treatPlanOld?.TreatPlanNum??0;
			List<Procedure> listProceduresPlanned;
			List<TreatPlanAttach> listTreatPlanAttaches;
			stored=null;
			if(IsReadThroughApi) {
				TreatPlanCurEditData treatPlanCurEditData=TreatPlanCurEditData.Read(TreatPlanCur.PatNum,treatPlanNum,isReread:true);
				listProceduresPlanned=treatPlanCurEditData.ListProcedures;
				listTreatPlanAttaches=treatPlanCurEditData.ListTreatPlanAttaches;
				if(treatPlanCurEditData.TreatPlan!=null) {
					stored=(treatPlanCurEditData.TreatPlan,treatPlanCurEditData.ETag);
				}
			}
			else {
				listProceduresPlanned=Procedures.GetProcsByStatusForPat(TreatPlanCur.PatNum,new[] { ProcStat.TP,ProcStat.TPi });
				listTreatPlanAttaches=TreatPlanAttaches.GetAllForPatNum(TreatPlanCur.PatNum);
			}
			return _treatPlanProcedures.GetToSave(_listProcedures,listProceduresPlanned,listTreatPlanAttaches.FindAll(x => x.TreatPlanNum==treatPlanNum).Select(x => x.ProcNum),
				TreatPlanCur.TPStatus==TreatPlanStatus.Active);
		}

		///<summary>Everything that this window saves, to tell whether something was changed since the last save.</summary>
		private string GetTextOfSave() {
			return string.Join("\n",TreatPlanCur.Heading,TreatPlanCur.TPType,_makeActive,string.Join(",",_listProcedures.Select(x => x.ProcNum).Distinct().OrderBy(x => x)),TreatPlanCur.Note);
		}
		#endregion The save through the API
	}
}
