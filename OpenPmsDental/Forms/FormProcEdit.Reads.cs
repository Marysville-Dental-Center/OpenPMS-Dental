// READS-CHART (docs/port-notes/READS-CHART.md, section 2): Edit Procedure filled from one answer of the OpenPMS API, asked for in the background. Until it is there the window is covered and nothing can be saved.
// It then follows the events: a later answer brings the referral, the payments, the adjustments and the coverage anew, and the estimates after something was done with them here. What is typed is never touched;
// the save finds out what else became of the procedure. Off in this build, where the database is read. The window is filled by the same code either way (LoadProcedure).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Procs;
using ApiSaveScope=OpenPmsDentalBusiness.Api.ApiSaveScope;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using ProcedureEditData=OpenPmsDentalBusiness.Api.Procs.ProcedureEditData;

namespace OpenPmsDental {
	public partial class FormProcEdit {
		///<summary>Null: read from the database, or a new procedure.</summary>
		private CoveredWindowReads<ProcedureEditQuestion,ProcedureEditData>? _windowReads;
		///<summary>What the window was filled from. Null: from the database.</summary>
		private ProcedureEditData? _procedureEditData;
		private bool _isWatchWanted;
		///<summary>Something here may have changed the stored estimates: the next answer's are taken.</summary>
		private bool _areEstimatesWanted;
		private bool _isPatientWhole;
		private readonly HashSet<long> _hashSetInsSubNumsRepaired=new HashSet<long>();
		///<summary>For a new procedure, from a caller that has the patient's coverage already: the window asks nothing for it. Null: it reads it.</summary>
		public ProcEdit.LoadData? LoadDataOfCaller { get; set; }
		///<summary>What was used of the benefits before this procedure, and by the planned ones before it, for a caller that reads them only when an estimate's window is opened.</summary>
		public Func<(List<ClaimProcHist> listClaimProcHists,List<ClaimProcHist> listClaimProcHistsLoop)>? FuncGetClaimProcHists { get; set; }

		///<summary>The window is open and its procedure has not come yet: there is nothing to save or to lose.</summary>
		private bool IsReadsWaiting => _windowReads!=null && !_windowReads.IsFilled;

		#region Opening
		///<summary>What a caller gives the window for a stored procedure: read through the API only its number, as the window reads it itself. Null: it does not exist any more.</summary>
		public static Procedure? GetToOpen(long procNum,long patNum) {
			return ProcedureReads.IsOn() ? new Procedure { ProcNum=procNum,PatNum=patNum } : Procedures.GetOneProc(procNum,true);
		}

		///<summary>What the planned procedures before this one use of the benefits, in the order that the caller lists them. Without the procedure among them, all of them come before it.</summary>
		public static List<ClaimProcHist> GetHistsLoop(long procNum,IEnumerable<Procedure> listProceduresTP,List<ClaimProc> listClaimProcs) {
			return listProceduresTP.TakeWhile(x => x.ProcNum!=procNum).SelectMany(x => ClaimProcs.GetHistForProc(listClaimProcs,x,x.CodeNum)).ToList();
		}

		///<summary>GetHistsLoop by all planned procedures of the patient as they are stored now, without what payment plans have of other patients: their estimates are not the patient's.</summary>
		public static List<ClaimProcHist> GetHistsLoopOfPatient(long procNum,long patNum) {
			List<Procedure> listProcedures=Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.TP);
			listProcedures.Sort(ProcedureLogic.CompareProcedures);
			return GetHistsLoop(procNum,listProcedures,ClaimProcs.RefreshForTP(patNum));
		}

		///<summary>False: not read this way. Else the rest of Load and Shown is done when the procedure is there.</summary>
		private bool Reads_Open() {
			if(!ProcedureReads.IsOn() || IsNew || _isQuickAdd || _procedure.ProcNum<=0) {
				return false;
			}
			Reads_Ask(isFilled:false);
			return true;
		}

		private void Reads_Ask(bool isFilled) {
			_windowReads=new CoveredWindowReads<ProcedureEditQuestion,ProcedureEditData>(this,PanelClient,LayoutManager,"Edit Procedure",new CoveredWindowTexts(Lan.g(this,"Loading..."),
				Lan.g(this,"The procedure cannot be shown now."),Lan.g(this,"Open PMS keeps trying. The procedure shows here as soon as there is an answer."),Lan.g(this,"The procedure has been deleted.")),
				(x,y) => new ProcedureEditData(x,y),Reads_Fill,Reads_Take,isFilled);
			_windowReads.Ask(new ProcedureEditQuestion(_procedure.ProcNum,_procedure.PatNum));
		}

		///<summary>CLICKS: the version of _procedureOld; a later answer changes neither. "": read from the database, or a new procedure.</summary>
		private string _eTagShown="";

		private void Reads_Fill(ProcedureEditData procedureEditData) {
			_procedureEditData=procedureEditData;
			procedureEditData.CopyTo(_procedure);
			_procedureOld=_procedure.Copy();
			_eTagShown=procedureEditData.ETag;
			LoadProcedure();
			if(IsDisposed || DialogResult!=DialogResult.None) {
				return;
			}
			ShownProcedure();
			if(_isWatchWanted) {
				WatchUnsavedEdits();
			}
			Reads_Repair();
		}

		///<summary>A coverage of the patient whose plan is gone. The program mends it as a step of its own, once for each.</summary>
		private void Reads_Repair() {
			if(!InsuranceCalls.IsOn() || _windowReads?.Shown==null) {
				return;
			}
			using ApiSaveScope? apiSaveScope=Reads_Saves();
			foreach(long insSubNum in _windowReads.Shown.ListInsSubNumsToRepair.Where(_hashSetInsSubNumsRepaired.Add)) {
				CoverageCalls.Repair(insSubNum);
			}
		}
		#endregion Opening

		#region A later answer
		///<summary>For the whole of a handler that opens a window that saves: the save's answer brings this one. Null while the program reads from the database.</summary>
		private ApiSaveScope? Reads_Saves() {
			return ApiSaveScope.For(_windowReads?.Saved);
		}

		///<summary>What nobody types here.</summary>
		private void Reads_Take(ProcedureEditData procedureEditData) {
			ProcEdit.LoadData loadData=procedureEditData.MakeLoadData();
			_loadData.ListRefAttaches=loadData.ListRefAttaches;
			_loadData.ListPaySplitsForProc=loadData.ListPaySplitsForProc;
			_loadData.ListPaymentsForProc=loadData.ListPaymentsForProc;
			_loadData.ArrAdjustments=loadData.ArrAdjustments;
			_listInsSubs=_loadData.ListInsSubs=loadData.ListInsSubs;
			_listInsPlans=_loadData.ListInsPlans=loadData.ListInsPlans;
			_listPatPlans=_loadData.ListPatPlans=loadData.ListPatPlans;
			_listBenefits=_loadData.ListBenefits=loadData.ListBenefits;
			_listSubstitutionLinks=procedureEditData.ListSubstitutionLinks;
			FillReferral(false);
			FillPayments(false);
			FillAdj();
			if(_areEstimatesWanted) {
				_areEstimatesWanted=false;
				_listClaimProcs=loadData.ListClaimProcsForProc;
			}
			FillIns(false);
		}

		///<summary>After a window that may have saved something of the procedure. True: what it changed comes with the answer, and nothing is read here.</summary>
		private bool Reads_IsRefreshed(bool areEstimatesChanged=false) {
			if(_windowReads==null) {
				return false;
			}
			if(areEstimatesChanged) {
				if(_windowReads.Shown!=null) {//those that are stored, as far as they are known here; what a save changed is on its way to this window
					_listClaimProcs=_windowReads.Shown.MakeLoadData().ListClaimProcsForProc;
				}
				_areEstimatesWanted=true;
			}
			_windowReads.AskAgain(isAnew:!ProceduresArea.IsOn());
			return true;
		}

		///<summary>A new procedure that the window has stored on the way: from now on it is one like any other.</summary>
		private void Reads_Stored() {
			if(ProcedureReads.IsOn() && _windowReads==null) {
				Reads_Ask(isFilled:true);
			}
		}
		#endregion A later answer

		#region Where the fields come from
		private ProcEdit.LoadData GetLoadData() {
			return _procedureEditData?.MakeLoadData()??(IsUnsaved && ProcedureReads.IsOn() ? LoadDataOfCaller : null)??ProcEdit.GetLoadData(_procedure,_patient,_family);
		}

		///<summary>Of the note as it was when the window opened.</summary>
		private bool IsNoteSignedAtLoad() {
			return _procedureEditData==null ? !_procedureOld.Signature.IsNullOrEmpty() : _procedureEditData.IsNoteSigned;
		}

		private ProcNote? GetNoteNewest() {
			return _procedureEditData==null ? ProcNotes.GetNewestForProc(_procedure.ProcNum) : _procedureEditData.NoteNewest;
		}

		///<summary>LINGUAL-V.</summary>
		private bool IsMarkedLingualClassV() {
			if(IsUnsaved) {
				return false;
			}
			return _procedureEditData==null ? ProcLingualClassVs.GetForProcs(new List<long> { _procedure.ProcNum }).Contains(_procedure.ProcNum) : _procedureEditData.IsLingualClassV;
		}

		private Snomed? GetSnomedBodySite() {
			if(_procedureEditData!=null) {
				return _procedureEditData.SnomedBodySite;
			}
			return _procedure.SnomedBodySite.IsNullOrEmpty() ? null : Snomeds.GetByCode(_procedure.SnomedBodySite);
		}

		private List<Procedure> GetLabFees() {
			if(IsUnsaved) {
				return new List<Procedure>();
			}
			return _procedureEditData==null ? Procedures.GetCanadianLabFees(_procedure.ProcNum) : _procedureEditData.ListProceduresLab;
		}

		private List<string> GetPrimaryTeeth() {
			if(_procedureEditData!=null) {
				return _procedureEditData.ListPrimaryTeeth.ToList();
			}
			_listToothInitialsPat??=ToothInitials.GetPatientData(_patient.PatNum);
			return ToothInitials.GetPriTeeth(_listToothInitialsPat);
		}

		private bool HasMaterials() {
			return _procedureEditData==null ? InventoryTracking.GetProcMaterials(new List<long> { _procedure.ProcNum }).Count>0 : _procedureEditData.CountMaterials>0;
		}

		private string GetImplantLotText() {
			return _procedureEditData==null ? MaterialsUsedL.GetImplantLotText(_procedure.ProcNum) : MaterialsUsedL.GetImplantLotText(_procedureEditData.ListImplantLots);
		}
		#endregion Where the fields come from

		#region What is stored now
		//With the window's own answer, asked again: it has its right, which the lists of claims' and payments' rows do not take.
		private List<ClaimProc> ReadClaimProcs() {
			if(!ProcedureReads.IsOn()) {
				return ClaimProcs.RefreshForProc(_procedure.ProcNum);
			}
			return ProcedureEditData.ReadNow(_procedure.ProcNum,_procedure.PatNum)?.MakeLoadData().ListClaimProcsForProc??new List<ClaimProc>();
		}

		private List<Procedure> ReadLabFees() {
			return ProcedureReads.IsOn() ? ProcedureEditData.ReadNow(_procedure.ProcNum,_procedure.PatNum)?.ListProceduresLab??new List<Procedure>() : Procedures.GetCanadianLabFees(_procedure.ProcNum);
		}

		private double GetTotalPaid() {
			if(!ProcedureReads.IsOn()) {
				return PaySplits.GetTotForProc(_procedure);
			}
			//The window follows the payments; a new procedure has none.
			return IsUnsaved ? 0 : (ProcedureEditData.ReadNow(_procedure.ProcNum,_procedure.PatNum)?.MakeLoadData().ListPaySplitsForProc??_loadData.ListPaySplitsForProc).Sum(x => x.SplitAmt);
		}
		#endregion What is stored now

		#region What only some handlers need
		///<summary>Before another window gets the patient: the module that opened this one may have a mask in the place of a value.</summary>
		private void NeedPatientWhole() {
			if(!ProcedureReads.IsOn() || _isPatientWhole) {
				return;
			}
			_family=Patients.GetFamily(_patient.PatNum);
			_patient=_family.GetPatient(_patient.PatNum);
			_isPatientWhole=true;
		}

		///<summary>The fee comes from the API, as the estimates do.</summary>
		private static bool Reads_IsFeeOfApi => ProcedureReads.IsOn() && IsClaimsAreaServedNow();

		///<summary>The procedure's fee, by its code, provider, clinic and status now. False, said why, when there is no answer: then it is as before.</summary>
		private bool Reads_TrySetProcFee(bool isListRead) {
			if(!Reads_IsFeeOfApi) {
				_procedure.ProcFee=Procedures.GetProcFee(_patient,_listPatPlans,_listInsSubs,_listInsPlans,_procedure,listFees:isListRead ? _listFees : null);
				return true;
			}
			if(_procedure.DateComplete.Year>1880 && _procedure.DateComplete<DateTime.Today && _procedure.ProcStatus==ProcStat.C) {//as GetProcFee: completed on an earlier day it keeps its fee
				return true;
			}
			try {
				_procedure.ProcFee=ProcedureFees.Lookup(_procedure);
				return true;
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return false;
			}
		}

		///<summary>Before the window of an estimate.</summary>
		private void NeedClaimProcHists() {
			if(FuncGetClaimProcHists==null) {
				return;
			}
			(ListClaimProcHists,ListClaimProcHistsLoop)=FuncGetClaimProcHists();
			FuncGetClaimProcHists=null;
		}
		#endregion What only some handlers need
	}
}
