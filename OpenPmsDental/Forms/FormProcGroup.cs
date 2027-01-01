using System;
using System.Diagnostics;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Text;
using System.Data;
using Microsoft.Win32;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Speech;
using CodeBase;
using SparksToothChart;
using OpenPmsDental.UI;
using System.Text.RegularExpressions;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormProcGroup:FormODBase {
		private ErrorProvider _errorProvider=new ErrorProvider();
		public List<ClaimProcHist> ListClaimProcHists;
		public Procedure ProcedureGroup;
		private Procedure _procedureGroupOld;
		public List<ProcGroupItem> ListProcGroupItems;
		public List<Procedure> ListProcedures;
		private List<Procedure> ListProceduresOld;
		///<summary>This keeps the noteChanged event from erasing the signature when first loading.</summary>
		private bool _isStartingUp;
		///<summary>The note's text as of the last TextChanged. The rich text box also raises TextChanged when only its font is set (the layout sets
		///a new size on a change of Windows scale or zoom), which is not an edit and must not clear the signature (owner, 2026-11-17; Open Dental
		///cleared it).</summary>
		private string _textNotesLast;
		private bool _hasSigChanged;
		///<summary>The changed signatures as TryReadSignaturesBeforeWrites read them, before SaveAndClose wrote anything, with their key data;
		///null when not read (S3a-14g).</summary>
		private string _signatureRead;
		private string _keyDataSignatureRead;
		private string _signature2Read;
		private string _keyDataSignature2Read;
		private PatField[] _patFieldArray;
		///<summary>Used when making an Rx.  Only used when the Rx button is pushed when Orion is enabled.</summary>
		public static bool IsOpen;
		///<summary>Used when making an Rx.  Only used when the Rx button is pushed when Orion is enabled.</summary>
		public static long RxNum;
		private DataTable _tablePlanned;
		///<summary>Users can temporarily log in on this form.  Defaults to Security.CurUser.</summary>
		private Userod _userod=Security.CurUser;
		///<summary>True if the user clicked the Change User button.</summary>
		private bool _hasUserChanged;
		private List<PatFieldDef> _listPatFieldDefs;
		///<summary>Statuses of the procedures attached when the window opened. Decides which permission applies (see GroupNotes): a group note on at least
		///one completed procedure, or on none (25.1), is treated as complete.</summary>
		private List<ProcStat> _listProcStatsAtLoad;
		///<summary>The permission and date that guard editing this group note, from _listProcStatsAtLoad.</summary>
		private EnumPermType _permissionNote;
		private DateTime _datePermission;
		///<summary>25.1: true if the user may change the date, the provider and the attached procedures in this window.</summary>
		private bool _canEditStructure;
		private const string _autoNotePromptRegex=@"\[Prompt:""[a-zA-Z_0-9 ]+""\]";
		///<summary>26.1: the user who signs the second box. Defaults to Security.CurUser; Change User next to the box switches it.</summary>
		private Userod _userod2=Security.CurUser;
		///<summary>26.1: true once the second box was signed, cleared or changed since the window opened. A second signature loaded with the note is
		///kept as it is until then.</summary>
		private bool _hasSig2Changed;
		///<summary>26.1: true when Change User was used for the second box.</summary>
		private bool _hasUser2Changed;
		///<summary>25.4 Procedure Note Merge: the newest procnote row of the group note when the window opened (null when it had none). Saving reads it
		///again; when somebody else saved a newer note meanwhile, the merge window is shown.</summary>
		private ProcNote _procNoteNewestAtLoad;
		///<summary>25.4: the merges resolved in this window, logged when the group note is saved.</summary>
		private List<string> _listNoteMergeLogTexts=new List<string>();
		///<summary>Name under which this window's size is remembered per user (LocalWindowSizes).</summary>
		private const string WINDOW_SIZE_NAME="FormProcGroup";
		///<summary>The size the window opened at before a remembered size was applied (screen pixels). It is also the smallest width, so the second
		///signature box always fits.</summary>
		private Size _sizeDefault;

		///<summary>SCRIBE-1c: the note with its Dictate button; null before the load.</summary>
		public DictationNoteBox DictationNote { get; private set; }
		///<summary>The main window's dictation; a test gives its own.</summary>
		public Func<DictationHost> FuncDictationHost=DictationHost.Find;

		public FormProcGroup() {
			InitializeComponent();
			_apiSigners=SignerL.Open(this);
			InitializeLayoutManager();
			Lan.F(this);
		}

		///<summary>Inserts are no longer done within this dialog, but must be done ahead of time from outside.You must specify a procedure to edit, and only the changes that are made in this dialog get saved.  Only used when double click in Account, Chart, TP, and in ContrChart.AddProcedure().  The procedure may be deleted if new, and user hits Cancel.</summary>

		//Constructor from ProcEdit. Lots of this will need to be copied into the new Load function.
		/*public FormProcGroup(long groupNum) {
			GroupCur=Procedures.GetOneProc(groupNum,true);
			ProcGroupItem=ProcGroupItems.Refresh(groupNum);
			//Proc
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}*/

		private void FormProcGroup_Load(object sender, System.EventArgs e){
			signatureBoxWrapper.SetAllowDigitalSig(true);
			signatureBoxWrapper2.SetAllowDigitalSig(true);
			ApplyRememberedSize();
			IsOpen=true;
			if(!Reads_Open()) {//READS-CHART, FormProcGroup.Reads.cs
				LoadGroupNote();
			}
		}

		private void LoadGroupNote() {
			_isStartingUp=true;
			//ProcList gets set in ContrChart where this form is created.
			//25.4: remember the newest note, to find a newer one saved by somebody else before this window saves (Procedure Note Merge).
			_procNoteNewestAtLoad=GetNoteNewest();
			_procNoteNumAtLoad=_procNoteNewestAtLoad?.ProcNoteNum??0;
			LoadSecondSignature();
			_procedureGroupOld=ProcedureGroup.Copy();
			ListProcedures=ListProcedures.FindAll(x => x!=null && x.ProcNum!=0);
			ListProceduresOld=new List<Procedure>();
			for(int i=0;i<ListProcedures.Count;i++){
				ListProceduresOld.Add(ListProcedures[i].Copy());
			}
			_listProcStatsAtLoad=ListProcedures.Select(x => x.ProcStatus).ToList();
			textProcDate.Text=ProcedureGroup.ProcDate.ToShortDateString();
			comboProv.Items.AddProvsAbbr(Providers.GetProvsForClinic(ProcedureGroup.ClinicNum));
			comboProv.SetSelectedProvNum(ProcedureGroup.ProvNum);
			textDateEntry.Text=ProcedureGroup.DateEntryC.ToShortDateString();
			textUser.Text=Userods.GetName(ProcedureGroup.UserNum);//might be blank. Will change automatically if user changes note or alters sig.
			textNotes.Text=ProcedureGroup.Note;
			textNotes.FuncGetAutoNoteProcedures=() => ListProcedures;//AUTONOTE-PROCS: the box's own Insert and Edit Auto Note
			if(ProcedureGroup.ProcStatus==ProcStat.EC && PrefC.GetBool(PrefName.ProcLockingIsAllowed) && !ProcedureGroup.IsLocked) {
				butLock.Visible=true;
			}
			else {
				butLock.Visible=false;
			}
			EnumPermType permissions=EnumPermType.ProcCompleteEdit;
			if(ProcedureGroup.ProcStatus.In(ProcStat.EO,ProcStat.EC)) {
				permissions=EnumPermType.ProcExistingEdit;
			}
			if(Security.IsGlobalDateLock(permissions,ProcedureGroup.ProcDate)) {
				butLock.Enabled=false;
			}
			//Edit Note on Completed Procedure when a completed procedure is attached or nothing is attached (25.1), otherwise TP Procedure Delete.
			_permissionNote=GroupNotes.GetNotePermission(_listProcStatsAtLoad);
			_datePermission=GroupNotes.GetPermissionDate(ProcedureGroup,_listProcStatsAtLoad);
			if(ProcedureGroup.IsLocked) {//Whether locking is currently allowed, this proc group may have been locked previously.
				butSave.Enabled=false;
				butDelete.Enabled=false;
				labelLocked.Visible=true;
				butAppend.Visible=true;
				//Adding to a locked note takes the note's own permission, as Append in the Chart's list: the OpenPMS API refuses it else, after it was typed.
				butAppend.Enabled=Security.IsAuthorized(_permissionNote,_datePermission,true,true);
				textNotes.ReadOnly=true;//just for visual cue.  No way to save changes, anyway.
				textNotes.BackColor=SystemColors.Control;
				butInvalidate.Visible=true;
				butInvalidate.Location=butLock.Location;
			}
			else {
				butInvalidate.Visible=false;
				permissions=_permissionNote;
				DateTime dateForPerm=_datePermission;
				//because islocked overrides security:
				//This is mainly to make sure that the global security lock date is considered.
				if(!Security.IsAuthorized(permissions,dateForPerm)) {
					butSave.Enabled=false;
					butDelete.Enabled=false;
					textNotes.ReadOnly=true;
					textNotes.BackColor=SystemColors.Control;
					butAppend.Enabled=false;
					butChangeUser.Enabled=false;
					signatureBoxWrapper.Enabled=false;
					butChangeUser2.Enabled=false;
					signatureBoxWrapper2.Enabled=false;
					buttonUseAutoNote.Enabled=false;
					butLock.Enabled=false;
					butInvalidate.Enabled=false;
				}
			}
			if(ProcedureGroup.ProcStatus==ProcStat.D) {//an invalidated proc
				labelInvalid.Visible=true;
				butInvalidate.Visible=false;
				labelLocked.Visible=false;
				butAppend.Visible=false;
				butSave.Enabled=false;
				butDelete.Enabled=false;
			}
			FillProcedures();
			textNotes.Select();
			RefreshLinksAtLoad();
			FillSignature(signatureBoxWrapper,ProcedureGroup.SigIsTopaz,GroupNotes.GetSignatureKeys(ProcedureGroup,ListProcGroupItems),ProcedureGroup.Signature);
			signatureBoxWrapper.BringToFront();
			//26.1: the second signature, bound to the same data with its own signer (GroupNoteSignatures.GetSignatureKey2).
			FillSignature(signatureBoxWrapper2,ProcedureGroup.SigIsTopaz2,GroupNoteSignatures.GetSignatureKeys2(ProcedureGroup,ListProcGroupItems),ProcedureGroup.Signature2);
			signatureBoxWrapper2.BringToFront();
			textUser2.Text=(ProcedureGroup.UserNum2==0) ? "" : Userods.GetName(ProcedureGroup.UserNum2);
			bool hasEditSignedPermission=Security.IsAuthorized(EnumPermType.GroupNoteEditSigned,true);
			//As in 24.3, applied to each signature: only the signer, or a user with Group Note Edit Signed, may edit a signed note.
			if(!GroupNoteSignatures.CanEditNoteText(hasEditSignedPermission,Security.CurUser.UserNum,ProcedureGroup.UserNum,signatureBoxWrapper.SigIsBlank,
				ProcedureGroup.UserNum2,signatureBoxWrapper2.SigIsBlank))
			{
				//User does not have permission and this note was signed by someone else.
				textNotes.ReadOnly=true;
				signatureBoxWrapper.Enabled=false;
				labelPermAlert.Visible=true;
				butAppend.Enabled=false;
				buttonUseAutoNote.Enabled=false;
				butChangeUser.Enabled=false;
				butDelete.Enabled=false;
			}
			else if(!Userods.CanUserSignNote()) {
				signatureBoxWrapper.Enabled=false;
				labelPermAlert.Visible=true;
				labelPermAlert.Text=Lans.g(this,"Notes can only be signed by providers.");
			}
			//26.1: the second box can be signed by a second user who may not edit the text (signing does not change it), as long as it is blank or
			//theirs, the note can be saved, and the user may sign notes. Locked and invalidated group notes can't be saved, so both boxes stay read-only.
			bool canUseBox2=butSave.Enabled
				&& GroupNoteSignatures.CanSignBox2(hasEditSignedPermission,Security.CurUser.UserNum,ProcedureGroup.UserNum2,signatureBoxWrapper2.SigIsBlank);
			butChangeUser2.Enabled=canUseBox2;
			signatureBoxWrapper2.Enabled=canUseBox2 && Userods.CanUserSignNote();
			//25.1: the date, the provider and the attached procedures can be changed when the note itself can be, and the user has the permission for
			//changing a procedure (Edit Completed Procedure when the group note is treated as complete, otherwise TP Procedure Delete).
			_canEditStructure=butSave.Enabled && !textNotes.ReadOnly
				&& Security.IsAuthorized(GroupNotes.GetStructurePermission(_listProcStatsAtLoad),_datePermission,true,true);
			textProcDate.ReadOnly=!_canEditStructure;
			comboProv.Enabled=_canEditStructure;
			butAdd.Enabled=_canEditStructure;
			butRemove.Enabled=_canEditStructure;
			_listPatFieldDefs=PatFieldDefs.GetDeepCopy(true);
			textNotes.Select(textNotes.Text.Length,0);
			_textNotesLast=textNotes.Text;
			_isStartingUp=false;
			butEditAutoNote.Visible=HasAutoNotePrompt();
			//FB-2a, 3.5: the second signature box shows only when the office turned it on (Setup > Preferences > Chart - General > Procedures; off by default:
			//only the doctor signs). A note already carrying a second signature keeps it, and the Signed column still names both signers.
			if(!ChartNoteSettings.IsGroupNoteSecondSignatureShown()) {
				labelSignature2.Visible=false;
				signatureBoxWrapper2.Visible=false;
				labelUser2.Visible=false;
				textUser2.Visible=false;
				butChangeUser2.Visible=false;
			}
			if(!butAppend.Visible) {
				LayoutManager.MoveLocation(butDictate,butAppend.Location);//SCRIBE-1c: beside Auto Note; Append takes its place in a locked note, which is not dictated into
			}
			DictationNote=new DictationNoteBox(this,textNotes,butDictate,() => butSave.Enabled ? new DictationTarget(DictationPlaceKind.GroupNote,
				ProcedureGroup.PatNum,ProcedureGroup.ProcNum,ProcedureGroup.AptNum) : null,FuncDictationHost());
			//string retVal=GroupCur.Note+GroupCur.UserNum.ToString();
			//using MsgBoxCopyPaste msgb=new MsgBoxCopyPaste(retVal);
			//msgb.ShowDialog();
		}

		private void FillProcedures(){
			gridProc.BeginUpdate();
			gridProc.Columns.Clear();
			GridColumn col;
			if(!ProcedureReads.IsOn()) {
				DisplayFields.RefreshCache();//probably needs to be removed
			}
			List<DisplayField> listDisplayFields=DisplayFields.GetForCategory(DisplayFieldCategory.ProcedureGroupNote);
			for(int i=0;i<listDisplayFields.Count;i++) {
				if(listDisplayFields[i].Description=="") {
					col=new GridColumn(listDisplayFields[i].InternalName,listDisplayFields[i].ColumnWidth);
				}
				else {
					col=new GridColumn(listDisplayFields[i].Description,listDisplayFields[i].ColumnWidth);
				}
				if(listDisplayFields[i].InternalName=="Amount") {
					col.TextAlign=HorizontalAlignment.Right;
				}
				if(listDisplayFields[i].InternalName=="Proc Code") {
					col.TextAlign=HorizontalAlignment.Center;
				}
				gridProc.Columns.Add(col);
			}
			gridProc.ListGridRows.Clear();
			for(int i=0;i<ListProcedures.Count;i++) {
				GridRow row=new GridRow();
				for(int f=0;f<listDisplayFields.Count;f++) {
					switch(listDisplayFields[f].InternalName) {
						case "Date":
							row.Cells.Add(ListProcedures[i].ProcDate.ToShortDateString());
							break;
						case "Th":
							row.Cells.Add(Tooth.Display(ListProcedures[i].ToothNum));
							break;
						case "Surf":
							row.Cells.Add(GetSurfDisplay(ListProcedures[i]));
							break;
						case "Description":
							row.Cells.Add(ProcedureCodes.GetLaymanTerm(ListProcedures[i].CodeNum));
							break;
						case "Stat":
							if(IsInProcess(ListProcedures[i])) {
								row.Cells.Add(Lan.g("enumProcStat",ProcStatExt.InProcess));
							}
							else {
								row.Cells.Add(Lan.g("enumProcStat",ListProcedures[i].ProcStatus.ToString()));
							}
							break;
						case "Prov":
							row.Cells.Add(Providers.GetAbbr(ListProcedures[i].ProvNum));
							break;
						case "Amount":
							row.Cells.Add(ListProcedures[i].ProcFeeTotal.ToStringNetFx("F"));//all units, as in the Chart
							break;
						case "Proc Code":
							row.Cells.Add(ProcedureCodes.GetStringProcCode(ListProcedures[i].CodeNum));
							break;
						case "Stat 2":
							row.Cells.Add("");//deprecated
							break;
						case "On Call":
							row.Cells.Add("");
							break;
						case "Effective Comm":
							row.Cells.Add("");
							break;
						case "Repair":
							row.Cells.Add("");
							break;
						case "DPCpost":
							row.Cells.Add("");//deprecated
							break;
					}
				}
				row.Tag=ListProcedures[i];
				gridProc.ListGridRows.Add(row);
			}
			gridProc.EndUpdate();
		}

		///<summary>The surfaces as the Chart shows them: L5 and B5, and a sextant in the practice's numbering.</summary>
		private string GetSurfDisplay(Procedure procedure) {
			if(ProcedureCodes.GetProcCode(procedure.CodeNum).TreatArea==TreatmentArea.Sextant) {
				return Tooth.GetSextant(procedure.Surf,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
			}
			return GetSurfToDisplay(procedure);
		}

		///<summary>25.1: attaches procedures picked from the patient's chart. Any status, date or provider is allowed. Group notes, locked procedures and
		///deleted or invalidated procedures are refused. Nothing is attached when the user may not save the result, for example a completed procedure
		///on a group note on TP procedures only without Edit Completed Procedure; saving checks again. Saved when the window is saved.</summary>
		private void butAdd_Click(object sender,EventArgs e) {
			using FormSheetProcSelect formSheetProcSelect=new FormSheetProcSelect();
			formSheetProcSelect.PatNum=ProcedureGroup.PatNum;
			formSheetProcSelect.ShowDialog();
			if(formSheetProcSelect.DialogResult!=DialogResult.OK || formSheetProcSelect.ListProcNumsSelected==null) {
				return;
			}
			List<string> listRefused=new List<string>();
			List<Procedure> listProceduresToAdd=new List<Procedure>();
			List<Procedure> listProceduresSelected=Procedures.GetManyProc(formSheetProcSelect.ListProcNumsSelected.Distinct().ToList(),includeNote:false);
			for(int i=0;i<formSheetProcSelect.ListProcNumsSelected.Count;i++) {
				long procNum=formSheetProcSelect.ListProcNumsSelected[i];
				if(procNum==ProcedureGroup.ProcNum && procNum!=0) {
					listRefused.Add(Lan.g(this,"You cannot attach a group note to another group note."));
					continue;
				}
				if(ListProcedures.Any(x => x.ProcNum==procNum) || listProceduresToAdd.Any(x => x.ProcNum==procNum)) {
					continue;//already attached
				}
				Procedure procedure=listProceduresSelected.Find(x => x.ProcNum==procNum);
				string blockReason=GroupNotes.GetAttachBlockReason(procedure);
				if(blockReason!=null) {
					string procText=(procedure==null) ? "" : ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false)+" "+procedure.ProcDate.ToShortDateString()+": ";
					listRefused.Add(procText+Lan.g(this,blockReason));
					continue;
				}
				listProceduresToAdd.Add(procedure);
			}
			if(listProceduresToAdd.Count>0) {
				List<Procedure> listProceduresAfter=ListProcedures.Concat(listProceduresToAdd).ToList();
				if(!IsAuthorizedForChanges(listProceduresAfter,GetProcDateEntered(),isNoteChanged:false)) {
					return;//The user was told which permission is missing.
				}
				ListProcedures.AddRange(listProceduresToAdd);
				OnAttachedProceduresChanged();
			}
			if(listRefused.Count>0) {
				MessageBox.Show(Lan.g(this,"These procedures were not attached:")+"\r\n"+string.Join("\r\n",listRefused.Distinct()));
			}
		}

		///<summary>25.1: detaches the selected procedures. Nothing is detached when the user may not save the result, for example removing every
		///procedure (a group note with nothing attached counts as complete) without Edit Completed Procedure; saving checks again. Saved when the
		///window is saved.</summary>
		private void butRemove_Click(object sender,EventArgs e) {
			List<Procedure> listProceduresSelected=gridProc.SelectedTags<Procedure>();
			if(listProceduresSelected.Count==0) {
				MsgBox.Show(this,"Please select procedures to remove first.");
				return;
			}
			List<Procedure> listProceduresAfter=ListProcedures.FindAll(x => !listProceduresSelected.Contains(x));
			if(!IsAuthorizedForChanges(listProceduresAfter,GetProcDateEntered(),isNoteChanged:false)) {
				return;//The user was told which permission is missing.
			}
			ListProcedures=listProceduresAfter;
			OnAttachedProceduresChanged();
		}

		private void OnAttachedProceduresChanged() {
			//The attached procedures are part of the signature key, so the signature that was loaded no longer applies.
			ClearLoadedSignature();
			FillProcedures();
		}

		private void textProcDate_TextChanged(object sender,EventArgs e) {
			if(_isStartingUp) {
				return;
			}
			//The date is part of the signature key. Reformatting the same date (when the box loses focus) doesn't count.
			if(DateTime.TryParse(textProcDate.Text,out DateTime dateProc) && dateProc.Date==_procedureGroupOld.ProcDate.Date) {
				return;
			}
			ClearLoadedSignature();
		}

		///<summary>Clears the signatures that were loaded with the group note, as editing the note does, when something they are bound to changes. A
		///signature drawn since the window opened is kept, because it is bound to the data when the window is saved. 26.1: both boxes.</summary>
		private void ClearLoadedSignature() {
			if(_isStartingUp) {
				return;
			}
			if(!_hasSigChanged) {
				signatureBoxWrapper.ClearSignature();
			}
			if(!_hasSig2Changed) {
				signatureBoxWrapper2.ClearSignature();
			}
		}

		///<summary>The date in the Procedure Date box when it can be edited and holds a date, otherwise the date the group note had when the window
		///opened.</summary>
		private DateTime GetProcDateEntered() {
			if(_canEditStructure && textProcDate.IsValid()) {
				DateTime dateProc=PIn.Date(textProcDate.Text);
				if(dateProc.Year>=1880) {
					return dateProc;
				}
			}
			return _procedureGroupOld.ProcDate;
		}

		///<summary>True if the note's text differs from the saved one, or a signature (in either box) was drawn since the window opened.</summary>
		private bool IsNoteOrSignatureChanged() {
			if((_procedureGroupOld.Note??"").Replace("\r","")!=textNotes.Text.Replace("\r","")) {
				return true;
			}
			if(_hasSig2Changed && !signatureBoxWrapper2.SigIsBlank) {
				return true;
			}
			return _hasSigChanged && !signatureBoxWrapper.SigIsBlank;
		}

		///<summary>Checks, and tells the user when refused, the permissions needed to save the group note with listProceduresAttached attached and
		///dated dateProc (GroupNotes.GetSaveChecks). The statuses are read again from the database, because they may have changed since the window
		///opened.</summary>
		private bool IsAuthorizedForChanges(List<Procedure> listProceduresAttached,DateTime dateProc,bool isNoteChanged) {
			List<Procedure> listProceduresDb=Procedures.GetManyProc(listProceduresAttached.Select(x => x.ProcNum).ToList(),false);
			List<ProcStat> listProcStatsNow=listProceduresAttached
				.Select(x => (listProceduresDb.FirstOrDefault(y => y.ProcNum==x.ProcNum)??x).ProcStatus).ToList();
			bool isAttachedChanged=!new HashSet<long>(listProceduresAttached.Select(x => x.ProcNum)).SetEquals(ListProceduresOld.Select(x => x.ProcNum));
			bool isProvChanged=_canEditStructure && comboProv.GetSelectedProvNum()!=_procedureGroupOld.ProvNum;
			List<GroupNotePermCheck> listGroupNotePermChecks=GroupNotes.GetSaveChecks(_listProcStatsAtLoad,listProcStatsNow,isAttachedChanged,isProvChanged,
				_procedureGroupOld.ProcDate,dateProc,_procedureGroupOld.DateEntryC,isNoteChanged);
			return GroupNotes.IsSaveAuthorized(listGroupNotePermChecks,(permType,dateLimit) => Security.IsAuthorized(permType,dateLimit));
		}

		///<summary>The procedures attached now that weren't attached when the window opened.</summary>
		private List<Procedure> GetProceduresAdded() {
			return ListProcedures.FindAll(x => !ListProceduresOld.Any(y => y.ProcNum==x.ProcNum));
		}

		///<summary>The procedures attached when the window opened that aren't attached now.</summary>
		private List<Procedure> GetProceduresRemoved() {
			return ListProceduresOld.FindAll(x => !ListProcedures.Any(y => y.ProcNum==x.ProcNum));
		}

		private void RefreshGrids(){
			FillProcedures();
		}

		private void buttonUseAutoNote_Click(object sender,EventArgs e) {
			FrmAutoNoteCompose frmAutoNoteCompose=new FrmAutoNoteCompose();
			frmAutoNoteCompose.ListProceduresNote=ListProcedures;//AUTONOTE-PROCS: the procedures attached in this window
			frmAutoNoteCompose.ShowDialog();
			if(frmAutoNoteCompose.IsDialogOK) {
				textNotes.AppendText(frmAutoNoteCompose.StrCompletedNote);
				butEditAutoNote.Visible=HasAutoNotePrompt();
			}
		}

		private void ButEditAutoNote_Click(object sender,EventArgs e) {
			if(HasAutoNotePrompt()) {
				FrmAutoNoteCompose frmAutoNoteCompose=new FrmAutoNoteCompose();
				frmAutoNoteCompose.StrMainTextNote=textNotes.Text;
				frmAutoNoteCompose.ListProceduresNote=ListProcedures;//AUTONOTE-PROCS
				frmAutoNoteCompose.ShowDialog();
				if(frmAutoNoteCompose.IsDialogOK) {
					textNotes.Text=frmAutoNoteCompose.StrCompletedNote;
					butEditAutoNote.Visible=HasAutoNotePrompt();
				}
				return;
			}
			MessageBox.Show(Lan.g(this,"No Auto Note available to edit."));
		}

		private bool HasAutoNotePrompt() {
			return Regex.IsMatch(textNotes.Text,_autoNotePromptRegex);
		}

		private void butExamSheets_Click(object sender,EventArgs e) {
			using FormExamSheets formExamSheets=new FormExamSheets();
			formExamSheets.PatNum=ProcedureGroup.PatNum;
			formExamSheets.ShowDialog();
			//TODO: Print a note about Exam Sheet added.
		}

		private void textNotes_TextChanged(object sender,EventArgs e) {
			string textNotesNew=textNotes.Text;
			bool isNoteChanged=textNotesNew!=_textNotesLast;//false for a font change alone
			_textNotesLast=textNotesNew;
			if(!isNoteChanged) {
				return;
			}
			if(!_isStartingUp//so this happens only if user changes the note
				&& !_hasSigChanged)//and the original signature is still showing.
			{
				//SigChanged=true;//happens automatically through the event.
				signatureBoxWrapper.ClearSignature();
			}
			if(!_isStartingUp && !_hasSig2Changed) {//26.1: editing the note clears both signatures.
				signatureBoxWrapper2.ClearSignature();
			}
		}

		///<summary>Unchanged from 24.3 (see GroupNotes.GetSignatureKey), so existing signatures stay valid. Reads the links from the database, so it must
		///run after added or removed procedures are saved.</summary>
		private string GetSignatureKey(){
			ListProcGroupItems=ProcGroupItems.GetForGroup(ProcedureGroup.ProcNum);//Orders the list to ensure same key in all cases.
			return GroupNotes.GetSignatureKey(ProcedureGroup,ListProcGroupItems);
		}

		///<summary>Shows both stored signatures, with the links as they are in the database now.</summary>
		private void FillStoredSignatures() {
			ListProcGroupItems=ProcGroupItems.GetForGroup(ProcedureGroup.ProcNum);
			FillSignature(signatureBoxWrapper,ProcedureGroup.SigIsTopaz,GroupNotes.GetSignatureKeys(ProcedureGroup,ListProcGroupItems),ProcedureGroup.Signature);
			FillSignature(signatureBoxWrapper2,ProcedureGroup.SigIsTopaz2,GroupNoteSignatures.GetSignatureKeys2(ProcedureGroup,ListProcGroupItems),ProcedureGroup.Signature2);
		}

		///<summary>Shows a stored signature, tried over each text it may have been made over; when none fits, the box says that it is invalid.</summary>
		private static void FillSignature(SignatureBoxWrapper signatureBox,bool isTopaz,List<string> listKeys,string signature) {
			for(int i=0;i<listKeys.Count;i++) {
				signatureBox.FillSignature(isTopaz,listKeys[i],signature);
				if(string.IsNullOrEmpty(signature) || signatureBox.GetNumberOfTabletPoints(isTopaz)>0) {
					return;
				}
			}
			if(listKeys.Count>1) {
				signatureBox.FillSignature(isTopaz,listKeys[0],signature);
			}
		}

		private void butChangeUser_Click(object sender,EventArgs e) {
			using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:true,isSigBox:true);
			formLogOn.ShowDialog();
			if(formLogOn.DialogResult!=DialogResult.OK) {
				return;
			}
			if(!SignerL.TryChange(this,_apiSigners,1,_userod,formLogOn.UserodSimpleSwitch,formLogOn.IsDomainAuthenticated,
				OpenPmsDentalBusiness.Api.ApiSignerPlace.GroupNote,ProcedureGroup.PatNum,ProcedureGroup.ProcNum))
			{
				return;
			}
			if(formLogOn.IsDomainAuthenticated && !ProceduresArea.IsOn()) {//else the API logged it
				SecurityLogs.MakeLogEntry(EnumPermType.GroupNoteEditSigned,ProcedureGroup.PatNum,
					DomainLogin.GetSwitchLogText(Lan.g(this,"Group note"),_userod,formLogOn.UserodSimpleSwitch,isDomainAuthenticated:true),
					ProcedureGroup.ProcNum,DateTime.MinValue);
			}
			_userod=formLogOn.UserodSimpleSwitch; //assign temp user
			bool canUserSignNote=Userods.CanUserSignNote(_userod);//only show if user can sign
			signatureBoxWrapper.Enabled=canUserSignNote;
			if(!labelPermAlert.Visible && !canUserSignNote) {
				labelPermAlert.Text=Lans.g(this,"Notes can only be signed by providers.");
				labelPermAlert.Visible=true;
			}
			signatureBoxWrapper.ClearSignature(); //clear sig
			signatureBoxWrapper.UserSig=_userod;
			textUser.Text=_userod.UserName; //update user textbox.
			_hasSigChanged=true;
			_hasUserChanged=true;
		}

		///<summary>False, after showing the message, when a changed Topaz signature's 32-bit helper cannot be reached, for example it ended after
		///the patient signed and the signature went with it: nothing is written, and the user can clear the box and sign again (S3a-14f).</summary>
		private bool AreTopazSignaturesReachable() {
			try {
				if(_hasSigChanged && signatureBoxWrapper.GetSigIsTopaz()) {
					signatureBoxWrapper.CheckTopazSignatureReachable();
				}
				if(_hasSig2Changed && signatureBoxWrapper2.GetSigIsTopaz()) {
					signatureBoxWrapper2.CheckTopazSignatureReachable();
				}
			}
			catch(Helper32Exception ex) {
				MessageBox.Show(this,ex.Message);
				return false;
			}
			return true;
		}

		///<summary>Reads the changed signatures with the key data they are saved with, before SaveAndClose writes anything (S3a-14g): the 32-bit
		///helper could otherwise end between the check at the top of SaveAndClose and SaveSignature, after the links were written. The key holds
		///the links' primary keys, so when isSyncingLinks would add a link (its key is not known before it is written) the signatures are read in
		///SaveSignature, after the links, as before. False, after showing the message, for a Topaz signature the helper lost: nothing is written.
		///</summary>
		private bool TryReadSignaturesBeforeWrites(bool isSyncingLinks) {
			_keyDataSignatureRead=null;
			_signatureRead=null;
			_keyDataSignature2Read=null;
			_signature2Read=null;
			if(!_hasSigChanged && !_hasSig2Changed) {
				return true;
			}
			//The links as SaveSignature will read them (GetSignatureKey): those in the database, less the ones ProcGroupItems.SyncForGroup removes.
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.GetForGroup(ProcedureGroup.ProcNum);
			if(isSyncingLinks) {
				List<long> listProcNumsWanted=ListProcedures.Select(x => x.ProcNum).Where(x => x!=0 && x!=ProcedureGroup.ProcNum).Distinct().ToList();
				if(listProcNumsWanted.Any(x => !listProcGroupItems.Exists(y => y.ProcNum==x))) {
					return true;//a link is added
				}
				listProcGroupItems=listProcGroupItems.FindAll(x => listProcNumsWanted.Contains(x.ProcNum));
			}
			try {
				if(_hasSigChanged) {
					string keyData=GroupNotes.GetSignatureKey(ProcedureGroup,listProcGroupItems);
					_signatureRead=signatureBoxWrapper.GetSignature(keyData);
					_keyDataSignatureRead=keyData;
				}
				if(_hasSig2Changed && !signatureBoxWrapper2.SigIsBlank) {
					Procedure procedureKey=ProcedureGroup.Copy();
					procedureKey.UserNum2=_userod2.UserNum;//as SaveSignature2 sets it
					string keyData2=GroupNoteSignatures.GetSignatureKey2(procedureKey,listProcGroupItems);
					_signature2Read=signatureBoxWrapper2.GetSignature(keyData2);
					_keyDataSignature2Read=keyData2;
				}
			}
			catch(Helper32Exception ex) {
				MessageBox.Show(this,ex.Message);
				return false;
			}
			catch(Exception ex) {
				ex.DoNothing();//SaveSignature reads them again and says "Error saving signature.", as before S3a-14g.
			}
			return true;
		}

		private void SaveSignature(){
			if(_hasSigChanged){
				string keyData=GetSignatureKey();
				if(_signatureRead!=null && keyData==_keyDataSignatureRead) {
					ProcedureGroup.Signature=_signatureRead;//read before anything was written (S3a-14g)
				}
				else {
					ProcedureGroup.Signature=signatureBoxWrapper.GetSignature(keyData);
				}
				ProcedureGroup.SigIsTopaz=signatureBoxWrapper.GetSigIsTopaz();
			}
			if(_hasSig2Changed) {
				SaveSignature2();
			}
		}

		///<summary>26.1: the second box. Blank: no second signature (UserNum2 0). Signed: by the box's user, bound to the note as saved.</summary>
		private void SaveSignature2() {
			if(signatureBoxWrapper2.SigIsBlank) {
				ProcedureGroup.UserNum2=0;
				ProcedureGroup.Signature2="";
				ProcedureGroup.SigIsTopaz2=false;
				return;
			}
			ProcedureGroup.UserNum2=_userod2.UserNum;
			GetSignatureKey();//Reads the links from the database, which the key needs.
			string keyData2=GroupNoteSignatures.GetSignatureKey2(ProcedureGroup,ListProcGroupItems);
			if(_signature2Read!=null && keyData2==_keyDataSignature2Read) {
				ProcedureGroup.Signature2=_signature2Read;//read before anything was written (S3a-14g)
			}
			else {
				ProcedureGroup.Signature2=signatureBoxWrapper2.GetSignature(keyData2);
			}
			ProcedureGroup.SigIsTopaz2=signatureBoxWrapper2.GetSigIsTopaz();
		}

		private void signatureBoxWrapper_SignatureChanged(object sender,EventArgs e) {
			ProcedureGroup.UserNum=_userod.UserNum;
			if(!textUser.Text.IsNullOrEmpty() && textUser.Text!=_userod.UserName) {
				_hasUserChanged=true;
			}
			textUser.Text=_userod.UserName;
			_hasSigChanged=true;
		}

		///<summary>26.1: the second box was signed, cleared or started. Its user is the box's user; nobody while it is blank.</summary>
		private void signatureBoxWrapper2_SignatureChanged(object sender,EventArgs e) {
			_hasSig2Changed=true;
			if(signatureBoxWrapper2.SigIsBlank && !_hasUser2Changed) {
				textUser2.Text="";
				return;
			}
			textUser2.Text=_userod2.UserName;
		}

		///<summary>26.1: switches the user who signs the second box, like Change User for the first box (with the domain login option).</summary>
		private void butChangeUser2_Click(object sender,EventArgs e) {
			using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:true,isSigBox:true);
			formLogOn.ShowDialog();
			if(formLogOn.DialogResult!=DialogResult.OK) {
				return;
			}
			if(!SignerL.TryChange(this,_apiSigners,2,_userod2,formLogOn.UserodSimpleSwitch,formLogOn.IsDomainAuthenticated,
				OpenPmsDentalBusiness.Api.ApiSignerPlace.GroupNoteSignature2,ProcedureGroup.PatNum,ProcedureGroup.ProcNum))
			{
				return;
			}
			if(formLogOn.IsDomainAuthenticated && !ProceduresArea.IsOn()) {//else the API logged it
				SecurityLogs.MakeLogEntry(EnumPermType.GroupNoteEditSigned,ProcedureGroup.PatNum,
					DomainLogin.GetSwitchLogText(Lan.g(this,"Group note signature 2"),_userod2,formLogOn.UserodSimpleSwitch,isDomainAuthenticated:true),
					ProcedureGroup.ProcNum,DateTime.MinValue);
			}
			_userod2=formLogOn.UserodSimpleSwitch;
			bool canUserSignNote=Userods.CanUserSignNote(_userod2);
			signatureBoxWrapper2.Enabled=canUserSignNote;
			if(!labelPermAlert.Visible && !canUserSignNote) {
				labelPermAlert.Text=Lans.g(this,"Notes can only be signed by providers.");
				labelPermAlert.Visible=true;
			}
			_hasUser2Changed=true;
			signatureBoxWrapper2.ClearSignature();
			signatureBoxWrapper2.UserSig=_userod2;
			textUser2.Text=_userod2.UserName;
			_hasSig2Changed=true;
		}

		///<summary>This button is only visible if 1. Pref ProcLockingIsAllowed is true, 2. Proc isn't already locked, 3. Proc status is C.</summary>
		private void butLock_Click(object sender,EventArgs e) {
			if(DictationNote?.CanSave()==false) {
				return;
			}
			FillCompletedProceduresPrompt();
			if(!EntriesAreValid()) {
				return;
			}
			if(!TryResolveNoteMerge()) {
				return;
			}
			//S3a-14g: the merge window is a dialog, and the 32-bit helper can end while it is open.
			if(!AreTopazSignaturesReachable()) {
				return;
			}
			ProcedureGroup.IsLocked=true;
			SaveAndClose();//saves all the other various changes that the user made
			if(DialogResult!=DialogResult.OK) {
				ProcedureGroup.IsLocked=false;//Not saved (a lost Topaz signature stopped it, S3a-14f): the window stays open and the note is not locked.
			}
		}

		///<summary>This button is only visible when proc IsLocked.</summary>
		private void butInvalidate_Click(object sender,EventArgs e) {
			//What this will really do is "delete" the procedure.
			if(!Security.IsAuthorized(EnumPermType.ProcDelete,ProcedureGroup.DateEntryC)) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.GroupNoteEditSigned)) {
				return;
			}
			if(ProceduresArea.IsOn()) {
				if(DeleteRouted(isInvalidating:true)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			try {
				Procedures.Delete(ProcedureGroup.ProcNum);//also deletes any claimprocs (other than ins payments of course).
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			//Log entry does not show procstatus because group notes don't technically have a status, always EC.
			SecurityLogs.MakeLogEntry(EnumPermType.ProcDelete,ProcedureGroup.PatNum,Lan.g(this,"Invalidated: ")+
				ProcedureCodes.GetStringProcCode(ProcedureGroup.CodeNum).ToString()+", "+ProcedureGroup.ProcDate.ToShortDateString());
			DialogResult=DialogResult.OK;
		}

		///<summary>This button is only visible when proc IsLocked.</summary>
		private void butAppend_Click(object sender,EventArgs e) {
			using FormProcNoteAppend formProcNoteAppend=new FormProcNoteAppend();
			formProcNoteAppend.ProcedureCur=ProcedureGroup;
			formProcNoteAppend.ListProcGroupItems=_groupNoteData?.ListProcGroupItems;//READS-CLINICAL
			formProcNoteAppend.ShowDialog();
			if(formProcNoteAppend.DialogResult!=DialogResult.OK) {
				return;
			}
			DialogResult=DialogResult.OK;//exit out of this window.  Change already saved, and OK button is disabled in this window, anyway.
		}

		private bool EntriesAreValid() {
			//S3a-14f: SigIsBlank below (and the save's) throws for a Topaz signature the 32-bit helper lost: show it, and the window stays open.
			if(!AreTopazSignaturesReachable()) {
				return false;
			}
			if(!textProcDate.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return false;
			}
			if(_canEditStructure) {
				DateTime dateProc=PIn.Date(textProcDate.Text);
				if(dateProc.Year<1880) {
					MsgBox.Show(this,"Please enter a procedure date.");
					return false;
				}
				if(dateProc.Date!=_procedureGroupOld.ProcDate.Date && dateProc.Date>DateTime.Today && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
					MsgBox.Show(this,"Group notes cannot be dated in the future.");
					return false;
				}
			}
			//The permissions for what is saved, not only for what was attached when the window opened: adding a completed procedure, removing every
			//procedure or moving the date can need Edit Completed Procedure, on the new date (which also applies the global lock date) and the old one.
			if(!IsAuthorizedForChanges(ListProcedures,GetProcDateEntered(),IsNoteOrSignatureChanged())) {
				return false;
			}
			bool hasAutoNotePrompt=Regex.IsMatch(textNotes.Text,_autoNotePromptRegex);
			//If ProcNoteSigsBlockedAutoNoteIncomplete is true, do not allow the user to save a changed signature if there are still autonote prompts.
			if(_hasSigChanged && !signatureBoxWrapper.SigIsBlank && hasAutoNotePrompt && PrefC.GetBool(PrefName.ProcNoteSigsBlockedAutoNoteIncomplete)) {
				MessageBox.Show(Lan.g(this,"Remaining auto note prompts must be completed to sign this note. Use Edit Auto Note to resume."));
				return false;
			}
			if(!signatureBoxWrapper.IsValid) {
				MsgBox.Show(this,"Your signature is invalid. Please sign and click OK again.");
				return false;
			}
			return AreSecondSignatureEntriesValid(hasAutoNotePrompt);
		}

		///<summary>26.1: the same checks for the second box, and the second signer must be another user than the first.</summary>
		private bool AreSecondSignatureEntriesValid(bool hasAutoNotePrompt) {
			if(_hasSig2Changed && !signatureBoxWrapper2.SigIsBlank && hasAutoNotePrompt && PrefC.GetBool(PrefName.ProcNoteSigsBlockedAutoNoteIncomplete)) {
				MessageBox.Show(Lan.g(this,"Remaining auto note prompts must be completed to sign this note. Use Edit Auto Note to resume."));
				return false;
			}
			if(!signatureBoxWrapper2.IsValid) {
				MsgBox.Show(this,"Signature 2 is invalid. Please sign it again, or clear it, and click OK again.");
				return false;
			}
			long userNum2=_hasSig2Changed ? _userod2.UserNum : ProcedureGroup.UserNum2;
			string error=GroupNoteSignatures.GetSignersError(ProcedureGroup.UserNum,signatureBoxWrapper.SigIsBlank,userNum2,signatureBoxWrapper2.SigIsBlank);
			if(error!=null) {
				MsgBox.Show(this,error);
				return false;
			}
			return true;
		}

		private void SaveAndClose() {
			if(!AreTopazSignaturesReachable()) {//S3a-14f: before anything is written (the links below), not only at SaveSignature
				return;
			}
			ProcedureGroup.Note=SignedTexts.Note(textNotes.Text);
			List<Procedure> listProceduresAdded=new List<Procedure>();
			List<Procedure> listProceduresRemoved=new List<Procedure>();
			if(_canEditStructure) {
				ProcedureGroup.ProcDate=PIn.Date(textProcDate.Text);
				ProcedureGroup.ProvNum=comboProv.GetSelectedProvNum();
				listProceduresAdded=GetProceduresAdded();
				listProceduresRemoved=GetProceduresRemoved();
			}
			if(!TryReadSignaturesBeforeWrites(_canEditStructure && (listProceduresAdded.Count>0 || listProceduresRemoved.Count>0))) {
				return;//S3a-14g: a Topaz signature the 32-bit helper lost, read before the links below are written
			}
			if(ProceduresArea.IsOn()) {
				SaveRouted();//MA-ROUTE-PROC, FormProcGroup.Routed.cs
				return;
			}
			if(_canEditStructure) {
				if(listProceduresAdded.Count>0 || listProceduresRemoved.Count>0) {
					//Before the signature is saved: the signature key is built from the links in the database.
					ListProcGroupItems=ProcGroupItems.SyncForGroup(ProcedureGroup.ProcNum,ListProcedures.Select(x => x.ProcNum).ToList());
				}
			}
			try {
				SaveSignature();
			}
			catch(Helper32Exception ex) {
				//S3a-14f: a Topaz signature the patient signed was lost with the 32-bit helper (it ended after the check at the top of this method).
				//The group note is not saved without it: the window stays open, so the user can clear the box and sign again.
				MessageBox.Show(ex.Message);
				return;
			}
			catch(Exception ex){
				MessageBox.Show(Lan.g(this,"Error saving signature.")+"\r\n"+ex.Message);
			}
			Procedures.Update(ProcedureGroup,_procedureGroupOld);
			string logText=GroupNotes.GetEditLogText(_procedureGroupOld,ProcedureGroup,listProceduresAdded,listProceduresRemoved,
				x => ProcedureCodes.GetStringProcCode(x,doThrowIfMissing:false),x => Providers.GetAbbr(x));
			//26.1: who made or cleared the second signature.
			logText=GroupNoteSignatures.AppendSecondSignatureLog(logText,
				GroupNoteSignatures.GetSecondSignatureLogPart(_procedureGroupOld,ProcedureGroup,x => Userods.GetName(x)),ProcedureGroup.ProcDate);
			if(logText!="") {
				//Logged as a procedure edit on the group note.
				SecurityLogs.MakeLogEntry(EnumPermType.ProcEdit,ProcedureGroup.PatNum,logText,ProcedureGroup.ProcNum,_procedureGroupOld.DateTStamp);
			}
			//25.4: merges resolved in this window, under the permission the note is saved with.
			for(int i=0;i<_listNoteMergeLogTexts.Count;i++) {
				SecurityLogs.MakeLogEntry(ProcNoteMerges.GetLogPermission(GroupNotes.IsTreatedAsComplete(_listProcStatsAtLoad)),ProcedureGroup.PatNum,
					_listNoteMergeLogTexts[i],ProcedureGroup.ProcNum,DateTime.MinValue);
			}
			DictationNote?.Saved(ProcedureGroup.Note);//SCRIBE-1c: what was written, not what the box shows
			DialogResult=DialogResult.OK;
			IsOpen=false;
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(DictationNote?.CanClose()==false) {
				return;//SCRIBE-1c
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Delete this group note?")){
				return;
			}
			if(ProceduresArea.IsOn()) {
				if(DeleteRouted(isInvalidating:false)) {
					ListProcedures=new List<Procedure>();
					DialogResult=DialogResult.OK;
					IsOpen=false;
				}
				return;
			}
			try { 
				Procedures.Delete(ProcedureGroup.ProcNum);
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message+"\r\n"+Lan.g(this,"Please call support."));//GroupNotes should never fail deletion.
				return;
			}
			ListProcGroupItems=ProcGroupItems.GetForGroup(ProcedureGroup.ProcNum);
			for(int i=0;i<ListProcGroupItems.Count;i++){
				ProcGroupItems.Delete(ListProcGroupItems[i].ProcGroupItemNum);
			}
			//This log entry is similar to the log entry made when right-clicking in the Chart and using the delete option,
			//except there is an extra : in the description for this log entry, so we programmers can know for sure where the entry was made from.
			//Change Status or Delete a Completed Procedure when the group note was treated as complete (on a completed procedure, or on none).
			SecurityLogs.MakeLogEntry(GroupNotes.GetDeleteLogPermission(_listProcStatsAtLoad),ProcedureGroup.PatNum,
				":"+ProcedureCodes.GetStringProcCode(ProcedureGroup.CodeNum).ToString()+" ("+ProcedureGroup.ProcStatus+"), "+ProcedureGroup.ProcDate.ToShortDateString());
			ListProcedures=new List<Procedure>();//Nothing is attached any more, so the Chart doesn't clear aggregated notes.
			DialogResult=DialogResult.OK;
			IsOpen=false;
		}		

		///<summary>AUTONOTE-PROCS: a Completed Procedures prompt still in the note is filled at Save or Lock when a procedure attached here is
		///complete by then. Never in a note that was signed or locked when the window opened: the program does not change one.</summary>
		private void FillCompletedProceduresPrompt() {
			if(!AutoNoteProcedures.HasPrompt(textNotes.Text) || _procedureGroupOld.IsLocked
				|| !string.IsNullOrEmpty(_procedureGroupOld.Signature) || !string.IsNullOrEmpty(_procedureGroupOld.Signature2))
			{
				return;
			}
			textNotes.Text=AutoNoteProcedures.FillForProcedures(textNotes.Text,ListProcedures);
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			//SCRIBE-1c: while its dictation is recorded, or its text is not in the note yet, the note stays and the Dictation window says so.
			if(DictationNote?.CanSave()==false) {
				return;
			}
			FillCompletedProceduresPrompt();
			if(!EntriesAreValid()) {
				return;
			}
			if(!TryResolveNoteMerge()) {
				return;
			}
			//S3a-14g: the merge window is a dialog, and the 32-bit helper can end while it is open (the SigIsBlank below would end the program).
			if(!AreTopazSignaturesReachable()) {
				return;
			}
			if(!ConfirmSecondSignatureRemoved()) {
				return;
			}
			bool isAlertFirstSigner=false;
			if(_hasUserChanged && !_procedureGroupOld.Signature.IsNullOrEmpty()) {
				//Ask the user to re-sign if the user has changed, there was a signature when the window loaded, and the signature box is currently blank.
				if(signatureBoxWrapper.SigIsBlank) {
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,
						"The signature box has not been re-signed.  Continuing will remove the previous signature from this procedure.  Exit anyway?"))
					{
						return;
					}
				}
				isAlertFirstSigner=true;
			}
			//S3a-14g: the questions above are dialogs, and the 32-bit helper can end while one is open: checked again before the alerts are written.
			if(!AreTopazSignaturesReachable()) {
				return;
			}
			if(isAlertFirstSigner && !ProceduresArea.IsOn()) {//MA-ROUTE-PROC: the API alerts both signers
				//Check if user is subcribed to the alertType.SignatureCleared and create an alert.
				if(AlertSubs.GetAllAlertTypesForUser(_procedureGroupOld.UserNum).Contains(AlertType.SignatureCleared)) {
					string procCode=ProcedureCodes.GetStringProcCode(_procedureGroupOld.CodeNum);
					string provider=Providers.GetAbbr(_procedureGroupOld.ProvNum);
					string alertDescription="Group Note Changed for PatNum: "+_procedureGroupOld.PatNum
					+" Provider: "+provider
					+" Date: "+_procedureGroupOld.ProcDate.ToShortDateString()
					+" Procedure Code: "+procCode;
					AlertItems.Insert(new AlertItem {
						//Allow to alert to be deleted or marked as read.
						Actions=ActionType.MarkAsRead | ActionType.Delete,
						Description=Lans.g("Procedures",alertDescription),
						Severity=SeverityType.Low,
						Type=AlertType.SignatureCleared,
						UserNum=_procedureGroupOld.UserNum,
						ClinicNum=_procedureGroupOld.ClinicNum,
					});
				}
			}
			if(!ProceduresArea.IsOn()) {
				AlertSecondSignerCleared();
			}
			SaveAndClose();
		}

		#region 26.1 second signature
		///<summary>Fills the second signature from the newest note row when the group note was loaded by a reader that does not select it (most do not,
		///for example Procedures.GetOneProc), and the row is the note the window shows.</summary>
		private void LoadSecondSignature() {
			if(_procNoteNewestAtLoad==null || ProcedureGroup.UserNum2!=0 || !string.IsNullOrEmpty(ProcedureGroup.Signature2)) {
				return;
			}
			if(ProcNoteMerges.IsNoteTextChanged(_procNoteNewestAtLoad.Note,ProcedureGroup.Note) || _procNoteNewestAtLoad.UserNum!=ProcedureGroup.UserNum
				|| (_procNoteNewestAtLoad.Signature??"")!=(ProcedureGroup.Signature??""))
			{
				return;
			}
			ProcNotes.CopySecondSignatureTo(_procNoteNewestAtLoad,ProcedureGroup);
		}

		///<summary>Asks before a second signature that was saved with the note is removed (the box is blank now). False when the user goes back.</summary>
		private bool ConfirmSecondSignatureRemoved() {
			if(_procedureGroupOld.Signature2.IsNullOrEmpty() || !_hasSig2Changed || !signatureBoxWrapper2.SigIsBlank) {
				return true;
			}
			return MsgBox.Show(this,MsgBoxButtons.OKCancel,
				"Signature 2 has not been re-signed.  Continuing will remove the previous second signature from this group note.  Exit anyway?");
		}

		///<summary>The "signature cleared" alert for the second signer, as the first signer gets it: when somebody else cleared or replaced their
		///signature, and they subscribe to the alert.</summary>
		private void AlertSecondSignerCleared() {
			List<long> listUserNumsActing=new List<long> { Security.CurUser.UserNum,_userod.UserNum,_userod2.UserNum };
			//After Keep Mine or Save Merged the old copy holds the newer note's second signature, which the save replaces even when box 2 was not touched.
			bool isSig2Changed=_hasSig2Changed || ProcNotes.IsSecondSignatureChanged(ProcedureGroup,_procedureGroupOld);
			long userNum2=GroupNoteSignatures.GetSecondSignerToAlert(_procedureGroupOld,isSig2Changed,listUserNumsActing);
			if(userNum2==0 || !AlertSubs.GetAllAlertTypesForUser(userNum2).Contains(AlertType.SignatureCleared)) {
				return;
			}
			string alertDescription=GroupNoteSignatures.GetSignatureClearedAlertText(_procedureGroupOld,ProcedureCodes.GetStringProcCode(_procedureGroupOld.CodeNum),
				Providers.GetAbbr(_procedureGroupOld.ProvNum),isSecondSignature:true);
			AlertItems.Insert(new AlertItem {
				Actions=ActionType.MarkAsRead | ActionType.Delete,
				Description=Lans.g("Procedures",alertDescription),
				Severity=SeverityType.Low,
				Type=AlertType.SignatureCleared,
				UserNum=userNum2,
				ClinicNum=_procedureGroupOld.ClinicNum,
			});
		}
		#endregion 26.1 second signature

		#region 25.4 Procedure Note Merge
		///<summary>Before saving: when somebody else saved a newer note on this group note since the window opened, and this save writes a new note row,
		///shows the Procedure Note Merge window. False when the window stays open: Cancel, or the saved text differs from what was signed here, so the
		///user signs again. Not shown when the office uses the older automatic merge (preference ProcNoteConcurrencyMerge).</summary>
		private bool TryResolveNoteMerge() {
			if(ProcedureGroup.ProcNum<=0 || ProcNoteMerges.IsAutoMergeOn()) {
				return true;
			}
			//Exactly when Procedures.Update will write a note row (the text compared exactly, as it does).
			bool isNoteRowWritten=ProcNoteMerges.IsNoteRowWritten(ProcedureGroup,_procedureGroupOld,textNotes.Text,_hasSigChanged || _hasSig2Changed);
			ProcNote procNoteNow=ProcNotes.GetNewestForProc(ProcedureGroup.ProcNum);
			if(!ProcNoteMerges.IsMergeNeeded(_procNoteNewestAtLoad,procNoteNow,isNoteRowWritten)) {
				return true;
			}
			bool isSig1Drawn=_hasSigChanged && !signatureBoxWrapper.SigIsBlank;
			bool isSig2Drawn=_hasSig2Changed && !signatureBoxWrapper2.SigIsBlank;
			bool isTheirsSigned=!procNoteNow.Signature.IsNullOrEmpty() || !procNoteNow.Signature2.IsNullOrEmpty();
			//Rule 4 applies to the newer note too: only its signers, or a user with Group Note Edit Signed, may change it. A user whose note box is
			//read-only here (for example a co-signer of someone else's note) never changes the text through the merge window.
			bool canEditTheirs=GroupNoteSignatures.CanEditNoteText(Security.IsAuthorized(EnumPermType.GroupNoteEditSigned,true),Security.CurUser.UserNum,
				procNoteNow.UserNum,procNoteNow.Signature.IsNullOrEmpty(),procNoteNow.UserNum2,procNoteNow.Signature2.IsNullOrEmpty());
			bool canChangeText=ProcNoteMerges.CanChangeText(!textNotes.ReadOnly,canEditTheirs);
			string noteMine=textNotes.Text;
			FrmProcNoteMerge frmProcNoteMerge=new FrmProcNoteMerge(procNoteNow.Note,Userods.GetName(procNoteNow.UserNum),procNoteNow.EntryDateTime,isTheirsSigned,
				noteMine,ProcNoteMerges.GetMergedDefault(procNoteNow.Note,_procedureGroupOld.Note,noteMine),isSig1Drawn || isSig2Drawn,canChangeText);
			frmProcNoteMerge.ShowDialog();
			ProcNoteMergeChoice choice=frmProcNoteMerge.MergeChoice;
			if(choice==ProcNoteMergeChoice.Cancel || !ProcNoteMerges.IsChoiceAllowed(choice,canChangeText)) {
				return false;
			}
			//S3a-14g: the 32-bit helper can end while the merge window is open; the SigIsBlank calls after the choice (LockForSignedNote, the
			//caller's) would end the program. Nothing is taken over yet.
			if(!AreTopazSignaturesReachable()) {
				return false;
			}
			if(choice==ProcNoteMergeChoice.KeepTheirs && !canEditTheirs && IsStructureOrProviderChanged()) {
				//Saving them would change (and unsign) a note this user may not edit. Nothing is taken over yet; the next save asks again.
				MsgBox.Show(this,"The newer note is signed by another user, so the date, the provider and the attached procedures can't be changed here. Undo those changes, or close this window without saving.");
				return false;
			}
			SetMergeSent(procNoteNow,choice,noteMine);//MA-ROUTE-PROC: sent with the save
			//From now on the newer note is the one this window saves over.
			_procNoteNewestAtLoad=procNoteNow;
			ProcNoteMerges.TakeAsBaseline(_procedureGroupOld,procNoteNow);
			_listNoteMergeLogTexts.Add(ProcNoteMerges.GetLogText(choice,Lan.g(this,"Group note")+" "+ProcedureGroup.ProcDate.ToShortDateString(),
				Userods.GetName(procNoteNow.UserNum)));
			if(choice==ProcNoteMergeChoice.KeepTheirs) {
				return KeepTheirNote(procNoteNow,canEditTheirs,isSig1Drawn || isSig2Drawn);
			}
			if(!procNoteNow.Signature.IsNullOrEmpty() && procNoteNow.UserNum!=Security.CurUser.UserNum && procNoteNow.UserNum!=_userod.UserNum) {
				_hasUserChanged=true;//Their signature is not kept: the usual prompt and "signature cleared" alert go to their signer.
			}
			string noteResult=ProcNoteMerges.GetResultText(choice,procNoteNow.Note,noteMine,frmProcNoteMerge.NoteMerged);
			if(ProcNoteMerges.IsNoteTextChanged(textNotes.Text,noteResult)) {
				textNotes.Text=noteResult;//Clears signatures loaded with the note; signatures drawn here are checked below.
			}
			bool isResign1=ProcNoteMerges.IsResignNeeded(isSig1Drawn,noteMine,noteResult);
			bool isResign2=ProcNoteMerges.IsResignNeeded(isSig2Drawn,noteMine,noteResult);
			if(isResign1) {
				signatureBoxWrapper.ClearSignature();
			}
			if(isResign2) {
				signatureBoxWrapper2.ClearSignature();
			}
			if(isResign1 || isResign2) {
				MsgBox.Show(this,"The saved note differs from the note you signed. Please sign again, then save.");
				return false;
			}
			return true;
		}

		///<summary>Keep Theirs: the window takes the newer note with its signatures and users; my other changes are still saved, and no note row is
		///written. When the date or the attached procedures changed here, their signatures no longer fit, so they are cleared and, when there were any,
		///the user signs again (only reached when the user may edit their note). A signature drawn here was made over my note, which is not kept, so it
		///is dropped and the window stays open (false) for signing the kept note again. When the user may not edit the kept note (canEditTheirs), the
		///note and the boxes they may not sign become read-only, as when such a note is opened.</summary>
		private bool KeepTheirNote(ProcNote procNoteTheirs,bool canEditTheirs,bool isSigDrawn) {
			bool isStartingUpOld=_isStartingUp;
			_isStartingUp=true;
			signatureBoxWrapper.ClearSignature();
			signatureBoxWrapper2.ClearSignature();
			textNotes.Text=procNoteTheirs.Note??"";
			//The text as the note box returns it, in both copies, so Procedures.Update writes no note row.
			ProcNoteMerges.ApplyTheirNote(ProcedureGroup,_procedureGroupOld,procNoteTheirs,textNotes.Text);
			textUser.Text=Userods.GetName(procNoteTheirs.UserNum);
			textUser2.Text=(procNoteTheirs.UserNum2==0) ? "" : Userods.GetName(procNoteTheirs.UserNum2);
			_hasUserChanged=false;
			bool isTheirsSigned=!procNoteTheirs.Signature.IsNullOrEmpty() || !procNoteTheirs.Signature2.IsNullOrEmpty();
			if(IsStructureChanged()) {
				//Their signatures were made over the old date and procedures. The blank boxes are saved.
				_hasSigChanged=true;
				_hasSig2Changed=true;
				//Their first signer gets the usual prompt and "signature cleared" alert on save (the second signer gets AlertSecondSignerCleared).
				_hasUserChanged=!procNoteTheirs.Signature.IsNullOrEmpty() && procNoteTheirs.UserNum!=Security.CurUser.UserNum
					&& procNoteTheirs.UserNum!=_userod.UserNum;
				_isStartingUp=isStartingUpOld;
				if(isTheirsSigned || isSigDrawn) {
					MsgBox.Show(this,"The signatures on that note no longer apply because the date or the attached procedures changed here. Please sign again, then save.");
					return false;
				}
				return true;
			}
			_hasSigChanged=false;
			_hasSig2Changed=false;
			FillStoredSignatures();
			_isStartingUp=isStartingUpOld;
			if(!canEditTheirs) {
				LockForSignedNote();
			}
			if(!isSigDrawn) {
				return true;
			}
			if(signatureBoxWrapper.Enabled || signatureBoxWrapper2.Enabled) {
				MsgBox.Show(this,"Your signature was made over your note, which was not kept. Please sign the note again, then save.");
			}
			else {
				MsgBox.Show(this,"Your signature was not saved, because the note you kept was signed by another user. Save again to save your other changes.");
			}
			return false;
		}

		///<summary>True when the date or the attached procedures were changed in this window. The signatures are bound to both.</summary>
		private bool IsStructureChanged() {
			if(!_canEditStructure) {
				return false;
			}
			if(GetProcDateEntered().Date!=_procedureGroupOld.ProcDate.Date) {
				return true;
			}
			return GetProceduresAdded().Count>0 || GetProceduresRemoved().Count>0;
		}

		///<summary>True when the date, the provider or the attached procedures were changed in this window: the changes only a user who may edit the
		///note can make (25.1).</summary>
		private bool IsStructureOrProviderChanged() {
			return IsStructureChanged() || (_canEditStructure && comboProv.GetSelectedProvNum()!=_procedureGroupOld.ProvNum);
		}

		///<summary>Keep Theirs, or a save whose second signature is left, kept a note this user may not edit (rule 4: signed by another user, and no Group Note Edit Signed): the note, the first
		///box and the date, provider and procedures become read-only, as when such a note is opened, and the second box stays usable only when the user
		///may still sign it (GroupNoteSignatures.CanSignBox2). Called only when no date, provider or procedure change is pending.</summary>
		private void LockForSignedNote() {
			bool hasEditSignedPermission=Security.IsAuthorized(EnumPermType.GroupNoteEditSigned,true);
			if(!GroupNoteSignatures.CanEditNoteText(hasEditSignedPermission,Security.CurUser.UserNum,ProcedureGroup.UserNum,signatureBoxWrapper.SigIsBlank,
				ProcedureGroup.UserNum2,signatureBoxWrapper2.SigIsBlank))
			{
				textNotes.ReadOnly=true;
				signatureBoxWrapper.Enabled=false;
				labelPermAlert.Text=_isStoredStillOpen ? Lan.g(this,"Notes and Signature locked. The note was signed by another user.")
					: Lan.g(this,"Notes and Signature locked. The note you kept was signed by another user.");
				labelPermAlert.Visible=true;
				butAppend.Enabled=false;
				buttonUseAutoNote.Enabled=false;
				butChangeUser.Enabled=false;
				butDelete.Enabled=false;
				_canEditStructure=false;
				textProcDate.ReadOnly=true;
				comboProv.Enabled=false;
				butAdd.Enabled=false;
				butRemove.Enabled=false;
			}
			if(!GroupNoteSignatures.CanSignBox2(hasEditSignedPermission,Security.CurUser.UserNum,ProcedureGroup.UserNum2,signatureBoxWrapper2.SigIsBlank)) {
				butChangeUser2.Enabled=false;
				signatureBoxWrapper2.Enabled=false;
			}
		}
		#endregion 25.4 Procedure Note Merge

		#region 25.4 window size
		///<summary>The window opens larger than before 25.4 and can be resized; the Notes box takes the extra space. A size the user chose is
		///remembered per user on this workstation (fork) and used the next time, within the screen's working area.</summary>
		private void ApplyRememberedSize() {
			_sizeDefault=Size;
			MinimumSize=new Size(_sizeDefault.Width,Math.Min(_sizeDefault.Height,LayoutManager.Scale(560)));
			Tuple<int,int> size96=LocalWindowSizes.Get(WINDOW_SIZE_NAME,Security.CurUser.UserNum);
			if(size96==null) {
				return;
			}
			Rectangle rectangleWorkingArea=System.Windows.Forms.Screen.FromControl(this).WorkingArea;
			Tuple<int,int> sizeOpen=LocalWindowSizes.GetSizeToOpen(Tuple.Create(LayoutManager.Scale(size96.Item1),LayoutManager.Scale(size96.Item2)),
				MinimumSize.Width,MinimumSize.Height,rectangleWorkingArea.Width,rectangleWorkingArea.Height);
			Point pointCenter=new Point(Left+Width/2,Top+Height/2);
			Size=new Size(sizeOpen.Item1,sizeOpen.Item2);
			int x=Math.Min(Math.Max(rectangleWorkingArea.Left,pointCenter.X-Width/2),Math.Max(rectangleWorkingArea.Left,rectangleWorkingArea.Right-Width));
			int y=Math.Min(Math.Max(rectangleWorkingArea.Top,pointCenter.Y-Height/2),Math.Max(rectangleWorkingArea.Top,rectangleWorkingArea.Bottom-Height));
			Location=new Point(x,y);
		}

		private void FormProcGroup_FormClosed(object sender,FormClosedEventArgs e) {
			if(_sizeDefault.IsEmpty || WindowState!=FormWindowState.Normal || Security.CurUser==null) {
				return;
			}
			LocalWindowSizes.Set(WINDOW_SIZE_NAME,Security.CurUser.UserNum,LayoutManager.Unscale(Width),LayoutManager.Unscale(Height));
		}
		#endregion 25.4 window size

		private void FormProcGroup_FormClosing(object sender,FormClosingEventArgs e) {
			if(IsReadsWaiting) {//nothing was shown or typed
				IsOpen=false;
				return;
			}
			if(DictationNote?.CanClose()==false) {//SCRIBE-1c: first, before anything below deletes a new group note
				e.Cancel=true;
				return;
			}
			signatureBoxWrapper?.SetTabletState(0);
			signatureBoxWrapper2?.SetTabletState(0);
			if(DialogResult==DialogResult.OK) {
				return;
			}
			if(_procedureGroupOld.Note.Replace("\r","").Trim()!=textNotes.Text.Replace("\r","").Trim()) {
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Note has been changed.  Unsaved changes will be lost.  Continue?")) {
					e.Cancel=true;//Prevent the form from closing.
					IsOpen=true;
					return;
				}
			}
			if(ProcedureGroup.IsNew && !ProceduresArea.IsOn()) {
				Procedures.Delete(ProcedureGroup.ProcNum);
				ListProcGroupItems=ProcGroupItems.GetForGroup(ProcedureGroup.ProcNum);
				for(int i=0;i<ListProcGroupItems.Count;i++) {
					ProcGroupItems.Delete(ListProcGroupItems[i].ProcGroupItemNum);
				}
			}
			DialogResult=_isStoredStillOpen ? DialogResult.OK : DialogResult.Cancel;
			IsOpen=false;
		}
	}
}
