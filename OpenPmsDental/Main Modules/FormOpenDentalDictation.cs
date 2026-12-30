// SCRIBE-1c (docs/specs/scribe-1-dictation.md; port note SCRIBE-1c): dictation in the main window: DictationHost with the program's own parts (the
// OpenPMS API's session, the database, the microphones, the worn buttons, the tones), its start at each sign-in, its minute, its end at log off and
// exit before the API session ends, the toolbar's Dictations (n) after Inbox (docs/specs/ui-organization.md #78, U4), and the windows it opens: the
// Dictation window, My dictations, and a patient's Group Note or Append Note.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public partial class FormOpenDental:IDictationHostWindow {
		private DictationHost? _dictationHost;
		private Timer? _timerDictation;
		///<summary>The toolbar's "Dictations (3)", "" while there is none.</summary>
		private string _textDictations="";
		///<summary>When the user last spoke a dictation or a worn button's press was taken, MinValue before any (CheckLogOff's warning).</summary>
		private DateTime _dateTimeDictationActivity;

		///<summary>For the note windows (DictationHost.Find) and Setup > Chart > Dictation (ButtonSource, ReadSetupAgain).</summary>
		public DictationHost? DictationHost {
			get {
				return _dictationHost;
			}
		}

		///<summary>Makes the host; nothing is asked and no button listened to until a sign-in.</summary>
		private void InitializeDictation() {
			DictationRecords dictationRecords=new DictationRecords();
			DictationHostParts dictationHostParts=new DictationHostParts(GetDictationSession,dictationRecords,new Microphones(),new RawInputButtons(),
				() => new MicrophoneRecorder(),
				(funcSession,speechSetupKnown) => SpeechSetup.Read(ApiConnection.GetAddress()!=null,x => Security.IsAuthorized(x,true),funcSession,
					ApiConnection.ETags,speechSetupKnown),
				() => new DictationOutbox(DictationOutbox.GetDefaultFolder(),ApiConnection.GetAddressText(),Security.CurUser.UserNum,TimeProvider.System))
			{
				FuncUser=() => Security.CurUser==null ? (0,0) : (Security.CurUser.UserNum,Security.CurUser.ProvNum),
				FuncReadComputer=DictationComputerSettings.Load,
				FuncReadHoldToTalk=DictationComputerSettings.GetIsHoldToTalk,
				FuncReadDraftChoice=DictationComputerSettings.GetDraftChoice,
				ActionSaveTemplate=DictationComputerSettings.SetTemplate,
				FuncToothNumbering=() => (ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers),
				FuncReadAutoNote=DictationComputerSettings.GetAutoNote,
				//As saved: a procedure attached in the note's window since is in the note's prompt once the note is saved (AUTONOTE-PROCS, section 3).
				FuncReadProcedures=x => x.ProcNum==0 ? new List<Procedure>() : AutoNoteProcedures.GetProceduresForNote(x.ProcNum),
				FuncReadAssistants=x => new ApiSettingsClient(x,ApiConnection.ETags).ListReviewAssistants(out _),
				FuncReadTerms=SpeechPrompt.ReadTerms,
				FuncReadPrompt=SpeechPrompt.BuildForPractice,
				Events=new DictationEvents(ApiConnection.GetEvents,DictationInvoke),
				FuncSubscribeSettings=x => ApiConnection.GetEvents()?.Subscribe(SpeechClient.EventSettings,listEvents => x(),null,DictationInvoke),
				FuncSoundOutput=() => new NAudioSoundOutput(),
				ActionTone=DictationTones.Play,
				FuncIsUserActive=IsDictationUserActive,
				ActionActivity=NoteDictationActivity,
				ActionInvoke=DictationInvoke,
			};
			_dictationHost=new DictationHost(dictationHostParts,new DictationDesk(this));
			controlChart.StartDictation(_dictationHost);
			InitializeDocuments(_dictationHost);//SCRIBE-7: before the sign-in, whose answer lays the Chart's toolbar out
			InitializeVisits(_dictationHost,dictationRecords);
			_timerDictation=new Timer { Interval=60000 };
			_timerDictation.Tick+=(sender,e) => _dictationHost.Tick();
			Disposed+=(sender,e) => {
				_timerDictation.Dispose();
				_dictationHost.Dispose();
			};
		}

		///<summary>The session of the sign-in under way: once that has ended it refuses, and never gives the next user's.</summary>
		private static Func<ApiSession> GetDictationSession() {
			long generationSignIn=ApiConnection.GetGenerationSignIn();
			return () => ApiConnection.GetSession(generationSignIn);
		}

		///<summary>Speaking a dictation, and a worn button, are using the program, as a key or the mouse is (ODGlobalUserActiveHandler): the automatic log
		///off waits, and the API's session is kept, or opened again, by the same rule.</summary>
		private void NoteDictationActivity() {
			_dateTimeDictationActivity=DateTime.Now;
			Security.DateTimeLastActivity=_dateTimeDictationActivity;
		}

		///<summary>After a sign-in: whether dictation is there is read off the UI thread; the sign-in never waits for the API.</summary>
		private void StartDictation() {
			_dictationHost?.Start();
			_timerDictation?.Start();
		}

		///<summary>At log off and exit, before ApiConnection.EndSession.</summary>
		private void StopDictation() {
			_timerDictation?.Stop();
			_dictationHost?.Stop();
		}

		///<summary>Runs a result on the UI thread. While the main window closes there is nobody to show it to: it is dropped.</summary>
		private void DictationInvoke(Action action) {
			if(IsDisposed || !IsHandleCreated) {
				return;
			}
			try {
				BeginInvoke(action);
			}
			catch(InvalidOperationException ex) {
				ApiLog.Write("Dictation: a result could not be shown: "+ex.GetType().Name);
			}
		}

		///<summary>The alert poll's rule for an idle computer, so dictation keeps no session alive either.</summary>
		private static bool IsDictationUserActive() {
			TimeSpan timeSpanInactive=WorkflowAlertMonitor.GetInactiveLimit(PrefC.GetInt(PrefName.AlertInactiveMinutes),
				PrefC.GetInt(PrefName.SecurityLogOffAfterMinutes));
			return DateTime.Now-Security.DateTimeLastActivity<=timeSpanInactive;
		}

		///<summary>Setup > Chart > Dictation over the program's one button source; the host reads everything again when it saved something and when it closed.
		///</summary>
		private void ShowDictationSetup() {
			if(_dictationHost==null) {
				return;
			}
			DictationHost dictationHost=_dictationHost;
			dictationHost.RunSetup(() => DictationSetupL.ShowSetup(dictationHost.ButtonSource,dictationHost.ReadSetupAgain,dictationHost.GetTestProblem));
		}

		///<summary>Adds the toolbar's Dictations after Inbox, from the sign-in's answer that dictation is there on (section 5 of the design).</summary>
		private void AddDictationsButton() {
			if(_textDictations=="") {
				return;
			}
			//The count is in the text: the toolbar draws a button's NotificationText for drop-downs only.
			ToolBarMain.Buttons.Add(new ODToolBarButton(_textDictations,-1,Lan.g(this,"The dictations waiting to be reviewed"),"Dictations"));
		}

		private void toolButDictations_Click() {
			_dictationHost?.ShowMyDictations();
		}

		///<summary>What the host needs of the main window.</summary>
		private sealed class DictationDesk:IDictationDesk {
			private readonly FormOpenDental _formOpenDental;
			private FrmMyDictations? _frmMyDictations;

			public DictationDesk(FormOpenDental formOpenDental) {
				_formOpenDental=formOpenDental;
			}

			public long PatNumSelected {
				get {
					return PatNumCur;
				}
			}

			public Form? GetBlockingWindow(out string title) {
				//The last one opened is in front: a blocking window opens over those before it.
				Form? form=Application.OpenForms.Cast<Form>().LastOrDefault(x => x.Modal && x.Visible && !x.IsDisposed);
				if(form!=null) {
					title=form.Text.Trim()=="" ? "the window in front" : "\""+form.Text.Trim()+"\"";
					return form;
				}
				title=NativeMethods.IsWindowEnabled(_formOpenDental.Handle) ? "" : "the message on the screen";
				return null;
			}

			public Form? GetActiveWindow() {
				return Form.ActiveForm;
			}

			public IDictationWindow OpenWindow(DictationWindowOptions dictationWindowOptions) {
				dictationWindowOptions.FormOwner??=_formOpenDental;
				FrmDictation frmDictation=new FrmDictation(dictationWindowOptions);
				frmDictation.Show();
				return frmDictation;
			}

			public void SetToolbar(string text) {
				if(text==_formOpenDental._textDictations) {
					return;
				}
				_formOpenDental._textDictations=text;
				_formOpenDental.LayoutToolBar();//the button's width follows its text
			}

			public void ShowMessage(string text) {
				MsgBox.Show(_formOpenDental,text);
			}

			public void OpenPatientChart(long patNum) {
				if(patNum<=0 || (PatNumCur==patNum && _formOpenDental.controlChart.Visible)) {
					return;
				}
				_formOpenDental.GotoModule_ModuleSelected(EnumModuleType.Chart,patNum:patNum);
				_formOpenDental.Activate();
			}

			public string PrepareNote(DictationTarget dictationTarget) {
				return _formOpenDental.controlChart.PrepareNoteWindow(dictationTarget.ProcNum);
			}

			public bool OpenNewNote(DictationProcedure dictationProcedure,Action<IDictationNotePlace> actionShown,Form? formOwner) {
				Procedure? procedure=Procedures.GetOneProc(dictationProcedure.ProcNum,true);
				if(procedure==null || procedure.ProcNum==0 || procedure.PatNum!=dictationProcedure.PatNum) {
					return false;
				}
				List<Procedure> listProcedures=GroupNoteL.GetVisitProcedures(procedure,dictationProcedure.AptNum);
				//With ProcGroupNoteDoesAggregate the notes move into the group note: not that of the procedure whose window is open, which holds its note.
				listProcedures.Where(x => x.ProcNum==procedure.ProcNum).ToList().ForEach(x => x.Note="");
				Procedure procedureGroup=GroupNoteL.Insert(procedure.PatNum,listProcedures,out List<ProcGroupItem> listProcGroupItems);
				using FormProcGroup formProcGroup=new FormProcGroup();
				formProcGroup.ProcedureGroup=procedureGroup;
				formProcGroup.ListProcGroupItems=listProcGroupItems;
				formProcGroup.ListProcedures=listProcedures;
				return ShowNote(formProcGroup,() => formProcGroup.DictationNote,actionShown,procedure.PatNum,formOwner,
					() => GroupNoteL.Kept(procedureGroup,listProcedures));
			}

			public bool OpenNote(DictationTarget dictationTarget,DictationOpenAs dictationOpenAs,Action<IDictationNotePlace> actionShown,Form? formOwner=null) {
				Procedure? procedure=Procedures.GetOneProc(dictationTarget.ProcNum,true);
				if(procedure==null || procedure.PatNum!=dictationTarget.PatNum) {
					return false;
				}
				if(dictationOpenAs==DictationOpenAs.GroupNote) {
					using FormProcGroup formProcGroup=new FormProcGroup();
					if(!formProcGroup.SetStored(procedure.ProcNum,procedure.PatNum)) {
						return false;
					}
					return ShowNote(formProcGroup,() => formProcGroup.DictationNote,actionShown,dictationTarget.PatNum,formOwner);
				}
				if(dictationOpenAs==DictationOpenAs.AppendNote) {
					using FormProcNoteAppend formProcNoteAppend=new FormProcNoteAppend();
					formProcNoteAppend.ProcedureCur=procedure;
					return ShowNote(formProcNoteAppend,() => formProcNoteAppend.DictationNote,actionShown,dictationTarget.PatNum,formOwner);
				}
				return false;
			}

			public IPerioVoicePlace? OpenPerioChart(long patNum) {
				FormPerio? formPerio=FindPerioChart(patNum);
				if(formPerio!=null) {
					_formOpenDental.PatientWindowsOpen.TryBringForward(BesideProgramWindows.KIND_PERIO,patNum);
					return formPerio;
				}
				OpenPatientChart(patNum);
				if(PatNumCur!=patNum || !_formOpenDental.controlChart.Visible) {
					return null;//the user may not see the Chart, or stayed where they are
				}
				_formOpenDental.controlChart.OpenPerioChart();
				return FindPerioChart(patNum);
			}

			public IObservationPlace? OpenObservations(long patNum) {
				OpenPatientChart(patNum);
				if(PatNumCur!=patNum || !_formOpenDental.controlChart.Visible) {
					return null;//the user may not see the Chart, or stayed where they are
				}
				return _formOpenDental.controlChart.Observations_Open();
			}

			public DictationChartState GetChartState(long patNum) {
				if(PatNumCur!=patNum || !_formOpenDental.controlChart.Visible) {
					return DictationChartState.Elsewhere;
				}
				return _formOpenDental.controlChart.IsHoldingCommands ? DictationChartState.OnTheWay : DictationChartState.Shown;
			}

			private static FormPerio? FindPerioChart(long patNum) {
				return Application.OpenForms.OfType<FormPerio>().FirstOrDefault(x => x.PatNum==patNum && !x.IsDisposed && !x.Disposing);
			}

			///<summary>Shows the note window as the Chart does, blocking; the Dictation window opens above it once it is on the screen. False when its note
			///cannot be typed in after all; the window then closes again. actionSaved: once it was saved, before the Chart shows it.</summary>
			private bool ShowNote(Form form,Func<IDictationNotePlace?> funcPlace,Action<IDictationNotePlace> actionShown,long patNum,Form? formOwner,
				Action? actionSaved=null)
			{
				bool isTaken=false;
				void ShowPlace() {
					IDictationNotePlace? dictationNotePlace=funcPlace();
					if(dictationNotePlace?.GetTarget()==null) {
						form.Close();
						return;
					}
					isTaken=true;
					actionShown(dictationNotePlace);
				}
				form.Shown+=(sender,e) => {
					if(form is FormProcGroup { IsReadsWaiting: true } formProcGroup) {//READS-CHART: its note is not there yet
						formProcGroup.Filled+=ShowPlace;
						return;
					}
					ShowPlace();
				};
				form.ShowDialog(formOwner==null || formOwner.IsDisposed ? _formOpenDental : formOwner);
				if(form.DialogResult==DialogResult.OK) {
					actionSaved?.Invoke();
				}
				if(form.DialogResult==DialogResult.OK && PatNumCur==patNum) {
					_formOpenDental.RefreshCurrentModule();
				}
				return isTaken;
			}

			public AutoNote? PickTemplate(Form? formOwner) {
				using FormAutoNotes formAutoNotes=new FormAutoNotes();
				formAutoNotes.IsSelectionMode=true;
				formAutoNotes.IsPickOnly=true;
				formAutoNotes.ShowDialog(formOwner==null || formOwner.IsDisposed ? _formOpenDental : formOwner);
				return formAutoNotes.DialogResult==DialogResult.OK ? formAutoNotes.AutoNoteCur : null;
			}

			public void ShowMyDictations(MyDictationsUi myDictationsUi) {
				if(_frmMyDictations!=null) {
					_frmMyDictations.RefreshRows();
					_frmMyDictations.BringForward();
					return;
				}
				_frmMyDictations=new FrmMyDictations(myDictationsUi);
				_frmMyDictations.FormClosed+=(sender,e) => _frmMyDictations=null;
				_frmMyDictations.Show();
			}

			public void RefreshMyDictations() {
				_frmMyDictations?.RefreshRows();
			}

			public void CloseMyDictations() {
				_frmMyDictations?.Close();
			}
		}

		private static class NativeMethods {
			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindowEnabled(IntPtr hWnd);
		}
	}
}
