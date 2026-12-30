// READS-CHART (docs/port-notes/READS-CHART.md, section 3): the Group Note window filled from one answer of the OpenPMS API, getProcedureGroupNote. It is asked once: what somebody else saves while the window is open
// is found by its save (Procedure Note Merge).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	public partial class FormProcGroup {
		///<summary>Null: read from the database, or a new group note.</summary>
		private CoveredWindowReads<GroupNoteQuestion,GroupNoteData>? _windowReads;
		///<summary>What the window was filled from. Null: from the database.</summary>
		private GroupNoteData? _groupNoteData;

		///<summary>The window is open and its note has not come yet: there is nothing to save or to lose.</summary>
		public bool IsReadsWaiting => _windowReads!=null && !_windowReads.IsFilled;

		///<summary>Raised once, when a window that opened waiting shows its note.</summary>
		public event Action? Filled;

		///<summary>Gives the window a stored group note to open. False: it does not exist any more.</summary>
		public bool SetStored(long procNum,long patNum) {
			if(ProcedureReads.IsOn()) {
				ProcedureGroup=new Procedure { ProcNum=procNum,PatNum=patNum };
				return true;
			}
			ProcedureGroup=Procedures.GetOneProc(procNum,true);
			ListProcGroupItems=ProcGroupItems.GetForGroup(ProcedureGroup.ProcNum);
			ListProcedures=ListProcGroupItems.Select(x => Procedures.GetOneProc(x.ProcNum,false)).ToList();
			return ProcedureGroup.ProcNum!=0;
		}

		///<summary>False: not read this way. Else the rest of Load is done when the note is there.</summary>
		private bool Reads_Open() {
			if(!ProcedureReads.IsOn() || IsUnsaved || ProcedureGroup.IsNew) {
				return false;
			}
			_windowReads=new CoveredWindowReads<GroupNoteQuestion,GroupNoteData>(this,PanelClient,LayoutManager,"Group Note",new CoveredWindowTexts(Lan.g(this,"Loading..."),
				Lan.g(this,"The group note cannot be shown now."),Lan.g(this,"Open PMS keeps trying. The group note shows here as soon as there is an answer."),Lan.g(this,"The group note has been deleted.")),
				(x,y) => new GroupNoteData(x,y),Reads_Fill,_ => { }) { IsAskedOnce=true };
			_windowReads.Ask(new GroupNoteQuestion(ProcedureGroup.ProcNum,ProcedureGroup.PatNum));
			return true;
		}

		private void Reads_Fill(GroupNoteData groupNoteData) {
			_groupNoteData=groupNoteData;
			ProcedureGroup=groupNoteData.ProcedureGroup;
			ListProcGroupItems=groupNoteData.ListProcGroupItems;
			ListProcedures=groupNoteData.ListProcedures;
			LoadGroupNote();
			Filled?.Invoke();
		}

		private ProcNote? GetNoteNewest() {
			if(_groupNoteData!=null) {
				return _groupNoteData.NoteNewest;
			}
			return IsUnsaved && ProcedureReads.IsOn() ? null : ProcNotes.GetNewestForProc(ProcedureGroup.ProcNum);
		}

		///<summary>The links that the signatures are checked with when the window opens; later they are read again, since a save can change them.</summary>
		private void RefreshLinksAtLoad() {
			if(_groupNoteData==null && !(IsUnsaved && ProcedureReads.IsOn())) {
				ListProcGroupItems=ProcGroupItems.GetForGroup(ProcedureGroup.ProcNum);
			}
		}

		///<summary>The links as they are stored now, in the order that a signature's text has them.</summary>
		private List<ProcGroupItem> ReadLinks() {
			if(!ProcedureReads.IsOn()) {
				return ProcGroupItems.GetForGroup(ProcedureGroup.ProcNum);
			}
			return ProcedureGroup.ProcNum<=0 ? new List<ProcGroupItem>() : GroupNoteData.ReadNow(ProcedureGroup.ProcNum,ProcedureGroup.PatNum)?.ListProcGroupItems??new List<ProcGroupItem>();
		}

		private bool IsInProcess(Procedure procedure) {
			return IsOfAnswer(procedure) ? _groupNoteData!.ProcNumsInProcess.Contains(procedure.ProcNum) : ProcMultiVisits.IsProcInProcess(procedure.ProcNum);
		}

		///<summary>One attached in this window since is not.</summary>
		private bool IsOfAnswer(Procedure procedure) {
			return _groupNoteData!=null && _groupNoteData.ListProcedures.Any(x => x.ProcNum==procedure.ProcNum);
		}

		private string GetSurfToDisplay(Procedure procedure) {
			return IsOfAnswer(procedure) ? ProcLingualClassVs.SurfToDisplay(procedure,_groupNoteData!.ProcNumsLingualClassV.Contains(procedure.ProcNum)) : ProcLingualClassVs.SurfToDisplay(procedure);
		}
	}
}
