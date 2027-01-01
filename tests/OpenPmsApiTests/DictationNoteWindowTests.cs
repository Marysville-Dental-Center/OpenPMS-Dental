// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 2, 4 and 10): the real note windows with dictation, over a scratch database and the fake API: the
// Group Note and Append Note windows built and loaded, never shown. The note saved accepts its dictation; closed without saving, or saved after the
// text was taken out again, it does not; a signature of the note is cleared as typing clears it; a read-only note takes none; and what the program
// reads of the database for dictation (DictationRecords). Synthetic rows only. Inconclusive without a local MariaDB.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class DictationNoteWindowTests {
		private const string TextDictated="Prepared number three, two surfaces, composite placed.";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _codeNumGroup;
		private static long _codeNumFilling;
		private static long _provNum;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=System.IO.Directory.CreateTempSubdirectory("OpmsDictationWindows").FullName;
			LocalWindowSizes.PathOverride=System.IO.Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			_codeNumFilling=OpenPmsDentalBusiness.Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="DNT01",Descript="Dictation test",AbbrDesc="DNT",
				ProcTime="/X/",TreatArea=TreatmentArea.Tooth });
			_provNum=OpenPmsDentalBusiness.Crud.ProviderCrud.Insert(new Provider { Abbr="DNA",LName="Example",FName="Alex",Suffix="DDS",ItemOrder=90 });
			Cache.Refresh(InvalidType.AllLocal);
			_codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				System.IO.Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}

		///<summary>On a thread of its own, as a window needs, connected and signed in as the database's administrator.</summary>
		private static void Run(Action action) {
			WpfGalleryKit.RunSta(() => {
				ScratchDb.Connect(_dbName);
				Security.CurUser=Userods.GetFirstOrDefault(x => x.UserName=="Admin")??Userods.GetFirstOrDefault(x => true);
				action();
			});
		}

		private static Procedure NewGroupNote(string note="",string signature="",bool isLocked=false) {
			long patNum=OpenPmsDentalBusiness.Crud.PatientCrud.Insert(new Patient { LName="Sample",FName="Jane",PatStatus=PatientStatus.Patient,PriProv=_provNum,
				Birthdate=new DateTime(1980,1,1) });
			Procedure procedureFilling=NewProcedure(patNum,_codeNumFilling,ProcStat.C,"3");
			Procedure procedureGroup=NewProcedure(patNum,_codeNumGroup,ProcStat.EC,"",note,signature,isLocked);
			ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedureFilling.ProcNum,GroupNum=procedureGroup.ProcNum });
			return procedureGroup;
		}

		private static Procedure NewProcedure(long patNum,long codeNum,ProcStat procStat,string toothNum,string note="",string signature="",bool isLocked=false,
			long aptNum=0,int daysAgo=0)
		{
			DateTime date=DateTime.Today.AddDays(-daysAgo);
			Procedure procedure=new Procedure { PatNum=patNum,CodeNum=codeNum,ProcStatus=procStat,ProcDate=date,DateTP=date,AptNum=aptNum,
				DateEntryC=date,ProvNum=_provNum,ToothNum=toothNum,Surf="",ToothRange="",Note=note,Signature=signature,UserNum=Security.CurUser.UserNum,
				IsLocked=isLocked };
			procedure.ProcNum=Procedures.Insert(procedure);
			if(signature!="") {//Insert writes the note alone
				ProcNotes.Insert(new ProcNote { PatNum=patNum,ProcNum=procedure.ProcNum,UserNum=procedure.UserNum,Note=note,Signature=signature });
				Assert.AreEqual(signature,ProcNoteEditing.LoadProcedure(procedure.ProcNum)!.Signature);
			}
			return Procedures.GetOneProc(procedure.ProcNum,true);
		}

		///<summary>The window loaded as it opens, with its handles, never shown.</summary>
		private static T Load<T>(T form) where T:Form {
			IntPtr handle=form.Handle;
			Assert.AreNotEqual(IntPtr.Zero,handle);
			foreach(Control control in GetAll(form)) {
				handle=control.Handle;
			}
			typeof(T).GetMethod(typeof(T).Name+"_Load",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(form,new object[] { form,EventArgs.Empty });
			return form;
		}

		private static IEnumerable<Control> GetAll(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => GetAll(x).Prepend(x));
		}

		private static void Click(Form form,string method) {
			form.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(form,new object[] { form,EventArgs.Empty });
		}

		private static T Get<T>(Form form,string field) {
			return (T)form.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!;
		}

		private static FormProcGroup MakeGroupNote(Procedure procedureGroup,DictationHostRig rig) {
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.GetForGroup(procedureGroup.ProcNum);
			return Load(new FormProcGroup { ProcedureGroup=procedureGroup,ListProcGroupItems=listProcGroupItems,
				ListProcedures=listProcGroupItems.Select(x => Procedures.GetOneProc(x.ProcNum,false)).ToList(),FuncDictationHost=() => rig.Host });
		}

		///<summary>Dictates into the window's note and adds the text; returns the job.</summary>
		private static long DictateInto(IDictationNotePlace dictationNotePlace,DictationHostRig rig) {
			rig.Host.Dictate(dictationNotePlace);
			Assert.IsFalse(rig.Host.CanClose(dictationNotePlace,isSaving:true),"The window stays while it records.");
			rig.Host.Dictate(dictationNotePlace);
			long jobNum=rig.Transcribe(TextDictated);
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(TextDictated));
			return jobNum;
		}

		[TestMethod]
		public void GroupNote_Saved_AcceptsItsDictation() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				Procedure procedureGroup=NewGroupNote("Patient seen.");
				using FormProcGroup formProcGroup=MakeGroupNote(procedureGroup,rig);
				Assert.AreEqual(procedureGroup.ProcNum,formProcGroup.DictationNote.GetTarget()?.ProcNum);
				long jobNum=DictateInto(formProcGroup.DictationNote,rig);
				Assert.AreEqual(procedureGroup.PatNum,rig.Rig.Fake.Get(jobNum).PatNum);
				Assert.AreEqual("Patient seen. "+TextDictated,Get<ODtextBox>(formProcGroup,"textNotes").Text,"At the cursor, the note's end, with a space.");
				Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNum).State);
				Click(formProcGroup,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formProcGroup.DialogResult);
				Assert.AreEqual("Patient seen. "+TextDictated,Procedures.GetOneProc(procedureGroup.ProcNum,true).Note);
				Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State);
			});
		}

		[TestMethod]
		public void GroupNote_TextTakenOutAgain_OrNotSaved_LeavesTheDictation() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				using(FormProcGroup formProcGroup=MakeGroupNote(NewGroupNote("Patient seen."),rig)) {
					long jobNum=DictateInto(formProcGroup.DictationNote,rig);
					ODtextBox textNotes=Get<ODtextBox>(formProcGroup,"textNotes");
					textNotes.Undo();
					Assert.AreEqual("Patient seen.",textNotes.Text,"Ctrl+Z takes it out.");
					textNotes.Text="Patient seen. Nothing else to say.";
					Click(formProcGroup,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formProcGroup.DialogResult);
					Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNum).State);
				}
				long jobNumCancelled;
				using(FormProcGroup formProcGroup=MakeGroupNote(NewGroupNote(),rig)) {
					jobNumCancelled=DictateInto(formProcGroup.DictationNote,rig);
				}
				Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNumCancelled).State,"Closed without saving.");
				Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length);
			});
		}

		[TestMethod]
		public void GroupNote_Signature_IsClearedAsTypingClearsIt() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				foreach(bool isDictated in new[] { false,true }) {
					using FormProcGroup formProcGroup=MakeGroupNote(NewGroupNote("Patient seen.","not a real signature"),rig);
					Assert.IsFalse(Get<bool>(formProcGroup,"_hasSigChanged"));
					if(isDictated) {
						DictateInto(formProcGroup.DictationNote,rig);
					}
					else {
						Get<ODtextBox>(formProcGroup,"textNotes").SelectedText=" typed";
					}
					Assert.IsTrue(Get<bool>(formProcGroup,"_hasSigChanged"),isDictated ? "dictated" : "typed");
				}
			});
		}

		[TestMethod]
		public void LockedGroupNote_HasNoDictate_AndIsAppendedTo() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				Procedure procedureGroup=NewGroupNote("Patient seen.",isLocked:true);
				using(FormProcGroup formProcGroup=MakeGroupNote(procedureGroup,rig)) {
					Assert.IsNull(formProcGroup.DictationNote.GetTarget());
				}
				DictationTarget dictationTarget=new DictationTarget(DictationPlaceKind.GroupNote,procedureGroup.PatNum,procedureGroup.ProcNum);
				Assert.AreEqual(DictationOpenAs.AppendNote,new DictationRecords().GetOpenAs(dictationTarget));
				using FormProcNoteAppend formProcNoteAppend=Load(new FormProcNoteAppend { ProcedureCur=Procedures.GetOneProc(procedureGroup.ProcNum,true),
					FuncDictationHost=() => rig.Host });
				long jobNum=DictateInto(formProcNoteAppend.DictationNote,rig);
				Assert.AreEqual("FormProcNoteAppend",rig.Rig.Fake.Get(jobNum).Place!.Window);
				Click(formProcNoteAppend,"butSave_Click");
				StringAssert.EndsWith(Procedures.GetOneProc(procedureGroup.ProcNum,true).Note,TextDictated);
				Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State);
			});
		}

		///<summary>A locked note that nobody signed: Append is for whoever may change the note, as in the Chart's list.</summary>
		[TestMethod]
		public void LockedGroupNote_IsAppendedTo_OnlyByWhoMayChangeIt() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				Procedure procedureGroup=NewGroupNote("Patient seen.",isLocked:true);
				Userod userodAdmin=Security.CurUser;
				try {
					foreach(bool hasRights in new[] { true,false }) {
						Security.CurUser=hasRights ? userodAdmin : new Userod { UserNum=userodAdmin.UserNum+500,UserName="NoRights" };
						using FormProcGroup formProcGroup=MakeGroupNote(Procedures.GetOneProc(procedureGroup.ProcNum,true),rig);
						Assert.AreEqual(hasRights,Get<Control>(formProcGroup,"butAppend").Enabled);
					}
				}
				finally {
					Security.CurUser=userodAdmin;
				}
			});
		}

		///<summary>Adding to a locked note takes another user's signature away: it asks first, as the row in the Chart does. One's own goes without a question.</summary>
		[TestMethod]
		public void AppendedTo_ANoteThatAnotherUserSigned_AsksFirst() {
			foreach(bool isOwn in new[] { true,false }) {
				long procNum=0;
				DialogResult dialogResult=DialogResult.None;
				List<string> listMessages=BPROCTests.WindowRig.Run(() => {
					ScratchDb.Connect(_dbName);
					Security.CurUser=Userods.GetFirstOrDefault(x => x.UserName=="Admin")??Userods.GetFirstOrDefault(x => true);
					procNum=NewGroupNote("Patient seen.","not a real signature",isLocked:true).ProcNum;
					Procedure procedure=ProcNoteEditing.LoadProcedure(procNum)!;
					if(!isOwn) {
						procedure.UserNum+=500;
					}
					using FormProcNoteAppend formProcNoteAppend=Load(new FormProcNoteAppend { ProcedureCur=procedure,FuncDictationHost=() => null! });
					Get<ODtextBox>(formProcNoteAppend,"textAppended").Text="One more line.";
					Click(formProcNoteAppend,"butSave_Click");
					dialogResult=formProcNoteAppend.DialogResult;
				});
				Assert.AreEqual(isOwn ? 0 : 1,listMessages.Count(x => x.Contains("removes another user's signature",StringComparison.Ordinal)),string.Join(" | ",listMessages));
				Assert.AreEqual(isOwn ? DialogResult.OK : DialogResult.None,dialogResult,"The question was closed, which is Cancel.");
				ScratchDb.Connect(_dbName);
				Assert.AreEqual(isOwn,Procedures.GetOneProc(procNum,true).Note.Contains("One more line.",StringComparison.Ordinal));
			}
		}

		///<summary>Review finding 6: a note signed and not locked opens in its own window, which asks before a signature is cleared; another user's, without
		///the permission to edit it, takes nothing.</summary>
		[TestMethod]
		public void SignedGroupNote_OpensInItsWindow_ForWhoMayEditIt() {
			Run(() => {
				Procedure procedureGroup=NewGroupNote("Patient seen.","not a real signature");
				DictationTarget dictationTarget=new DictationTarget(DictationPlaceKind.GroupNote,procedureGroup.PatNum,procedureGroup.ProcNum);
				Assert.AreEqual(DictationOpenAs.GroupNote,new DictationRecords().GetOpenAs(dictationTarget));
				Assert.AreEqual(DictationOpenAs.GroupNote,new DictationRecords().GetOpenAs(new DictationTarget(DictationPlaceKind.AppendNote,procedureGroup.PatNum,
					procedureGroup.ProcNum)),"Appended to while it was locked, unlocked since.");
				Userod userodAdmin=Security.CurUser;
				Procedure procedureLocked=NewGroupNote("Patient seen.","not a real signature",isLocked:true);
				Assert.AreEqual(DictationOpenAs.AppendNote,new DictationRecords().GetOpenAs(new DictationTarget(DictationPlaceKind.GroupNote,procedureLocked.PatNum,
					procedureLocked.ProcNum)),"Locked: Append Note alone.");
				try {
					Security.CurUser=new Userod { UserNum=userodAdmin.UserNum+500,UserName="NoRights" };
					Assert.AreEqual(DictationOpenAs.ChartAndCopyText,new DictationRecords().GetOpenAs(dictationTarget));
				}
				finally {
					Security.CurUser=userodAdmin;
				}
			});
		}

		///<summary>A note box that shows something else once the note is written.</summary>
		private sealed class ChangingBox:ODtextBox {
			public Func<bool> FuncIsWritten=() => false;

			public override string Text {
				get {
					return FuncIsWritten!=null && FuncIsWritten() ? "Something else." : base.Text;
				}
				set {
					base.Text=value;
				}
			}
		}

		///<summary>Puts a ChangingBox with the box's text where the window reads it.</summary>
		private static void ChangeBox(Form form,string field,long procNum) {
			ODtextBox textBox=Get<ODtextBox>(form,field);
			ChangingBox changingBox=new ChangingBox { Text=textBox.Text,FuncIsWritten=() => Procedures.GetOneProc(procNum,true).Note.Contains(TextDictated) };
			form.Disposed+=(sender,e) => changingBox.Dispose();
			form.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(form,changingBox);
		}

		///<summary>Review finding 8: a dictation is accepted, which deletes its text, for what was written, not for what the box shows then.</summary>
		[TestMethod]
		public void Accepted_ByTheNoteAsItWasWritten() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				Procedure procedureGroup=NewGroupNote("Patient seen.");
				using(FormProcGroup formProcGroup=MakeGroupNote(procedureGroup,rig)) {
					long jobNum=DictateInto(formProcGroup.DictationNote,rig);
					ChangeBox(formProcGroup,"textNotes",procedureGroup.ProcNum);
					Click(formProcGroup,"butSave_Click");
					StringAssert.Contains(Procedures.GetOneProc(procedureGroup.ProcNum,true).Note,TextDictated);
					Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State,"The Group Note window.");
				}
				Procedure procedureLocked=NewGroupNote("Patient seen.",isLocked:true);
				using(FormProcNoteAppend formProcNoteAppend=Load(new FormProcNoteAppend { ProcedureCur=procedureLocked,FuncDictationHost=() => rig.Host })) {
					long jobNum=DictateInto(formProcNoteAppend.DictationNote,rig);
					ChangeBox(formProcNoteAppend,"textAppended",procedureLocked.ProcNum);
					Click(formProcNoteAppend,"butSave_Click");
					StringAssert.Contains(Procedures.GetOneProc(procedureLocked.ProcNum,true).Note,TextDictated);
					Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State,"Append Note.");
				}
				//The words of the note so far are not the dictation's: taken out again, it stays, though the note said the same before.
				Procedure procedureSame=NewGroupNote(TextDictated,isLocked:true);
				using(FormProcNoteAppend formProcNoteAppend=Load(new FormProcNoteAppend { ProcedureCur=procedureSame,FuncDictationHost=() => rig.Host })) {
					long jobNum=DictateInto(formProcNoteAppend.DictationNote,rig);
					Get<ODtextBox>(formProcNoteAppend,"textAppended").Text="Nothing to add.";
					Click(formProcNoteAppend,"butSave_Click");
					Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNum).State);
				}
			});
		}

		///<summary>Review finding 1: the note is being typed in its row when its dictation opens the Group Note window. The row is saved first, so the
		///window has what was typed, and the row, opened again, has what was dictated; with a draft kept there the window does not open.</summary>
		[TestMethod]
		public void GroupNoteTypedInItsRow_IsSavedBeforeItsWindowOpens() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				RunChart(rig,controlChart => {
					Procedure procedureGroup=NewGroupNote("Patient seen.");
					controlChart.ModuleSelected(procedureGroup.PatNum);
					Assert.IsTrue((bool)Call(controlChart,"NoteRow_Open",Call(controlChart,"NoteRow_FindRowIndex",procedureGroup.ProcNum),null)!);
					ODtextBox textNoteRow=(ODtextBox)typeof(ControlChart).GetField("_textNoteRow",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(controlChart)!;
					textNoteRow.Text="Patient seen. Typed in the row.";
					Assert.AreEqual("",controlChart.PrepareNoteWindow(procedureGroup.ProcNum));
					Assert.AreEqual("Patient seen. Typed in the row.",Procedures.GetOneProc(procedureGroup.ProcNum,true).Note);
					using(FormProcGroup formProcGroup=MakeGroupNote(Procedures.GetOneProc(procedureGroup.ProcNum,true),rig)) {
						DictateInto(formProcGroup.DictationNote,rig);
						Click(formProcGroup,"butSave_Click");
					}
					controlChart.ModuleSelected(procedureGroup.PatNum);
					Assert.IsTrue((bool)Call(controlChart,"NoteRow_Open",Call(controlChart,"NoteRow_FindRowIndex",procedureGroup.ProcNum),null)!);
					Assert.AreEqual("Patient seen. Typed in the row. "+TextDictated,textNoteRow.Text);
					Assert.IsTrue((bool)Call(controlChart,"NoteRow_TryCommit")!);
					Assert.AreEqual("Patient seen. Typed in the row. "+TextDictated,Procedures.GetOneProc(procedureGroup.ProcNum,true).Note);
					Dictionary<long,string> dictDrafts=(Dictionary<long,string>)typeof(ControlChart).GetField("_dictNoteDrafts",
						BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(controlChart)!;
					dictDrafts[procedureGroup.ProcNum]="A draft kept when its save was cancelled.";
					Assert.AreEqual(DictationTexts.NoteHasDraft,controlChart.PrepareNoteWindow(procedureGroup.ProcNum));
					Assert.AreEqual("",controlChart.PrepareNoteWindow(procedureGroup.ProcNum+99999),"Another note's draft is not in the way.");
				});
			});
		}

		///<summary>The Chart module in a window of the program, never shown.</summary>
		private static void RunChart(DictationHostRig rig,Action<ControlChart> action) {
			FormOpenDental formOpenDental=(FormOpenDental)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
			FieldInfo fieldInfoSingleton=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)!;
			object? formOpenDentalBefore=fieldInfoSingleton.GetValue(null);
			typeof(FormOpenDental).GetField("splitContainer",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formOpenDental,
				new OpenPmsDental.UI.SplitContainer { Panel2Collapsed=true });
			fieldInfoSingleton.SetValue(null,formOpenDental);//the Chart asks the main window for its layout
			try {
				using HostForm form=new HostForm();
				LayoutManagerForms layoutManager=form.GetLayoutManager();
				if(form.PanelClient==null || form.PanelBorders==null) {
					layoutManager.SetPanelClient(form);
				}
				using ControlChart controlChart=new ControlChart { Bounds=new System.Drawing.Rectangle(0,0,1400,800),Pd=new PatientData() };
				layoutManager.Add(controlChart,form.PanelClient);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				foreach(Control control in GetAll(form)) {
					Assert.AreNotEqual(IntPtr.Zero,control.Handle);
				}
				controlChart.InitializeOnStartup();
				controlChart.StartDictation(rig.Host);
				action(controlChart);
			}
			finally {
				fieldInfoSingleton.SetValue(null,formOpenDentalBefore);
			}
		}

		///<summary>A group note typed in its row of Progress Notes: the Chart module filled as the program fills it, never shown.</summary>
		[TestMethod]
		public void GroupNoteInItsRow_Saved_AcceptsItsDictation_AndEscLeavesIt() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				FormOpenDental formOpenDental=(FormOpenDental)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
				FieldInfo fieldInfoSingleton=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)!;
				object? formOpenDentalBefore=fieldInfoSingleton.GetValue(null);
				typeof(FormOpenDental).GetField("splitContainer",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formOpenDental,
					new OpenPmsDental.UI.SplitContainer { Panel2Collapsed=true });
				fieldInfoSingleton.SetValue(null,formOpenDental);//the Chart asks the main window for its layout
				try {
					using HostForm form=new HostForm();
					LayoutManagerForms layoutManager=form.GetLayoutManager();
					if(form.PanelClient==null || form.PanelBorders==null) {
						layoutManager.SetPanelClient(form);
					}
					using ControlChart controlChart=new ControlChart { Bounds=new System.Drawing.Rectangle(0,0,1400,800),Pd=new PatientData() };
					layoutManager.Add(controlChart,form.PanelClient);
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					foreach(Control control in GetAll(form)) {
						Assert.AreNotEqual(IntPtr.Zero,control.Handle);
					}
					controlChart.InitializeOnStartup();
					controlChart.StartDictation(rig.Host);
					foreach(bool isSaved in new[] { true,false }) {
						Procedure procedureGroup=NewGroupNote("Patient seen.");
						controlChart.ModuleSelected(procedureGroup.PatNum);
						object rowPlace=typeof(ControlChart).GetField("_dictationRowPlace",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(controlChart)!;
						IDictationNotePlace place=(IDictationNotePlace)rowPlace;
						Assert.IsNull(place.GetTarget(),"No note is open in its row.");
						DictationTarget dictationTarget=new DictationTarget(DictationPlaceKind.GroupNote,procedureGroup.PatNum,procedureGroup.ProcNum);
						int rowIndex=(int)Call(controlChart,"NoteRow_FindRowIndex",procedureGroup.ProcNum)!;
						Assert.IsTrue((bool)Call(controlChart,"NoteRow_Open",rowIndex,null)!);
						Assert.IsTrue(place.TryOpen(dictationTarget));
						Assert.IsFalse(place.TryOpen(new DictationTarget(DictationPlaceKind.GroupNote,procedureGroup.PatNum+1,procedureGroup.ProcNum+99999)));
						rig.Host.Dictate(place);
						rig.Host.Dictate(place);
						long jobNum=rig.Transcribe(TextDictated);
						Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(TextDictated));
						if(isSaved) {
							Assert.IsTrue((bool)Call(controlChart,"NoteRow_Save")!);
						}
						else {
							Call(controlChart,"textNoteRow_KeyDown",controlChart,new KeyEventArgs(Keys.Escape));
						}
						Assert.AreEqual(isSaved ? "Patient seen. "+TextDictated : "Patient seen.",Procedures.GetOneProc(procedureGroup.ProcNum,true).Note);
						Assert.AreEqual(isSaved ? "Accepted" : "Ready",rig.Rig.Fake.Get(jobNum).State);
					}
				}
				finally {
					fieldInfoSingleton.SetValue(null,formOpenDentalBefore);
				}
			});
		}

		///<summary>A window of the program for the module to be in, never shown.</summary>
		private sealed class HostForm:FormODBase {
			public HostForm() {
				ClientSize=new System.Drawing.Size(1420,840);
				InitializeLayoutManager();
			}
		}

		private static object? Call(ControlChart controlChart,string method,params object?[] arrayArgs) {
			return typeof(ControlChart).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(controlChart,arrayArgs);
		}

		#region Edit Procedure
		private static long NewPatient() {
			return OpenPmsDentalBusiness.Crud.PatientCrud.Insert(new Patient { LName="Sample",FName="Jane",PatStatus=PatientStatus.Patient,PriProv=_provNum,
				Birthdate=new DateTime(1980,1,1) });
		}

		///<summary>Which group note Dictate in Edit Procedure opens: the procedure's own, else the one of its date; never a guess between two; one that takes
		///no text says why; with none, one is made where the Chart could make it.</summary>
		[TestMethod]
		public void NoteOfProcedure_ItsOwn_ElseTheVisits_ElseOneToMake() {
			Run(() => {
				DictationRecords dictationRecords=new DictationRecords();
				long patNum=NewPatient();
				Procedure procedure=NewProcedure(patNum,_codeNumFilling,ProcStat.C,"3");
				Func<DictationNoteChoice> choose=() => dictationRecords.GetNoteOfProcedure(patNum,procedure.ProcNum);
				Assert.IsTrue(choose().IsToMake,"No group note yet.");
				Assert.AreEqual(DictationVisitNote.TextProcedureGone,dictationRecords.GetNoteOfProcedure(patNum+1,procedure.ProcNum).Problem,"Another patient's.");
				Procedure procedureOtherDay=NewProcedure(patNum,_codeNumGroup,ProcStat.EC,"");
				Procedure procedureOtherDayChanged=procedureOtherDay.Copy();
				procedureOtherDayChanged.ProcDate=DateTime.Today.AddDays(-7);
				Procedures.Update(procedureOtherDayChanged,procedureOtherDay);
				Assert.IsTrue(choose().IsToMake,"Another day's, though entered today.");
				Procedure procedureVisit=NewProcedure(patNum,_codeNumGroup,ProcStat.EC,"","Patient seen.");
				Assert.AreEqual(procedureVisit.ProcNum,choose().Target?.ProcNum,"The one of its date.");
				Procedure procedureSecond=NewProcedure(patNum,_codeNumGroup,ProcStat.EC,"");
				Assert.AreEqual(DictationVisitNote.TextMoreThanOne,choose().Problem);
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureSecond.ProcNum });
				Assert.AreEqual(procedureSecond.ProcNum,choose().Target?.ProcNum,"The one it belongs to, whatever others there are.");
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureVisit.ProcNum });
				Assert.AreEqual(DictationVisitNote.TextMoreThanOne,choose().Problem,"It belongs to two.");
			});
		}

		[TestMethod]
		public void NoteOfProcedure_SignedLockedOrWithoutPermission() {
			Run(() => {
				DictationRecords dictationRecords=new DictationRecords();
				Procedure procedureSigned=NewGroupNote("Patient seen.","not a real signature");
				long procNumSigned=ProcGroupItems.GetForGroup(procedureSigned.ProcNum).Single().ProcNum;
				DictationTarget dictationTarget=dictationRecords.GetNoteOfProcedure(procedureSigned.PatNum,procNumSigned).Target!;
				Assert.AreEqual(procedureSigned.ProcNum,dictationTarget.ProcNum);
				Assert.AreEqual(DictationOpenAs.GroupNote,dictationRecords.GetOpenAs(dictationTarget));
				Procedure procedureLocked=NewGroupNote("Patient seen.",isLocked:true);
				dictationTarget=dictationRecords.GetNoteOfProcedure(procedureLocked.PatNum,ProcGroupItems.GetForGroup(procedureLocked.ProcNum).Single().ProcNum).Target!;
				Assert.AreEqual(DictationOpenAs.AppendNote,dictationRecords.GetOpenAs(dictationTarget));
				long patNum=NewPatient();
				Procedure procedureAlone=NewProcedure(patNum,_codeNumFilling,ProcStat.C,"4");
				Procedure procedureLockedAlone=NewProcedure(NewPatient(),_codeNumFilling,ProcStat.C,"5",isLocked:true);
				Assert.AreEqual(DictationVisitNote.TextNoneYet+"Locked procedures cannot be attached to a group note.",
					dictationRecords.GetNoteOfProcedure(procedureLockedAlone.PatNum,procedureLockedAlone.ProcNum).Problem);
				Userod userodAdmin=Security.CurUser;
				try {
					Security.CurUser=new Userod { UserNum=userodAdmin.UserNum+500,UserName="NoRights" };
					StringAssert.StartsWith(dictationRecords.GetNoteOfProcedure(procedureSigned.PatNum,procNumSigned).Problem,"The visit's group note takes no text now. You need ");
					Assert.AreEqual(DictationVisitNote.TextNoneYet+DictationVisitNote.TextNoPermission,dictationRecords.GetNoteOfProcedure(patNum,procedureAlone.ProcNum).Problem,
						"No note is made that could not be typed in.");
				}
				finally {
					Security.CurUser=userodAdmin;
				}
			});
		}

		///<summary>A group note made for the visit, as the Chart makes one: its completed procedures attached; saved it stays, cancelled nothing of it is
		///left, and its dictation waits.</summary>
		[TestMethod]
		public void GroupNoteMadeForTheVisit_CancelledLeavesNothing() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				foreach(bool isSaved in new[] { false,true }) {
					long patNum=NewPatient();
					Procedure procedure=NewProcedure(patNum,_codeNumFilling,ProcStat.C,"3");
					Procedure procedureOther=NewProcedure(patNum,_codeNumFilling,ProcStat.C,"14");
					NewProcedure(patNum,_codeNumFilling,ProcStat.TP,"19");
					List<Procedure> listProcedures=GroupNoteL.GetVisitProcedures(procedure);
					CollectionAssert.AreEquivalent(new[] { procedure.ProcNum,procedureOther.ProcNum },listProcedures.Select(x => x.ProcNum).ToArray(),
						"The visit's completed procedures; what is only planned is not of it.");
					Procedure procedureGroup=GroupNoteL.Insert(patNum,listProcedures,out List<ProcGroupItem> listProcGroupItems);
					using FormProcGroup formProcGroup=Load(new FormProcGroup { ProcedureGroup=procedureGroup,ListProcGroupItems=listProcGroupItems,
						ListProcedures=listProcedures,FuncDictationHost=() => rig.Host });
					long jobNum=DictateInto(formProcGroup.DictationNote,rig);
					Assert.AreEqual(procedureGroup.ProcNum,DictationTarget.FromJob(rig.Rig.Fake.Get(jobNum)).ProcNum);
					if(isSaved) {
						Click(formProcGroup,"butSave_Click");
						StringAssert.Contains(Procedures.GetOneProc(procedureGroup.ProcNum,true).Note,TextDictated);
						Assert.AreEqual(2,ProcGroupItems.GetForGroup(procedureGroup.ProcNum).Count);
						Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State);
						Assert.AreEqual(procedureGroup.ProcNum,new DictationRecords().GetNoteOfProcedure(patNum,procedureOther.ProcNum).Target?.ProcNum);
						continue;
					}
					Get<ODtextBox>(formProcGroup,"textNotes").Text=Get<Procedure>(formProcGroup,"_procedureGroupOld").Note;//else the window asks about the changed note
					typeof(FormProcGroup).GetMethod("FormProcGroup_FormClosing",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formProcGroup,
						new object[] { formProcGroup,new FormClosingEventArgs(CloseReason.UserClosing,false) });
					Assert.AreEqual(ProcStat.D,Procedures.GetOneProc(procedureGroup.ProcNum,false).ProcStatus,"No empty note is left behind.");
					Assert.AreEqual(0,ProcGroupItems.GetForGroup(procedureGroup.ProcNum).Count);
					Assert.IsTrue(new DictationRecords().GetNoteOfProcedure(patNum,procedure.ProcNum).IsToMake);
					Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNum).State,"It waits in Dictations, with Copy Text.");
					Assert.AreEqual(DictationOpenAs.ChartAndCopyText,new DictationRecords().GetOpenAs(DictationTarget.FromJob(rig.Rig.Fake.Get(jobNum))));
				}
			});
		}

		///<summary>The real Edit Procedure window: Dictate is there though its note is read only; what is typed in it stays, and it is neither saved nor
		///closed.</summary>
		[TestMethod]
		public void EditProcedure_HasDictate_AndKeepsItsChanges() {
			Run(() => {
				using DictationHostRig rig=new DictationHostRig(dictationRecords:new DictationRecords());
				rig.Host.Start();
				rig.Desk.PlaceOpened=new FakeNotePlace(null);
				Procedure procedureGroup=NewGroupNote("Patient seen.");
				Procedure procedure=Procedures.GetOneProc(ProcGroupItems.GetForGroup(procedureGroup.ProcNum).Single().ProcNum,true);
				foreach(bool isNew in new[] { false,true }) {
					Patient patient=Patients.GetPat(procedure.PatNum);
					using FormProcEdit formProcEdit=new FormProcEdit(procedure,patient,Patients.GetFamily(patient.PatNum)) { IsNew=isNew,FuncDictationHost=() => rig.Host };
					Assert.AreNotEqual(IntPtr.Zero,formProcEdit.Handle);
					Click(formProcEdit,"FormProcInfo_Load");
					Assert.IsTrue(Get<ODtextBox>(formProcEdit,"textNotes").ReadOnly);
					DictationNoteBox dictationNoteBox=Get<DictationNoteBox>(formProcEdit,"_dictationNoteBox");
					Assert.IsNull(dictationNoteBox.GetTarget());
					Assert.AreEqual(procedure.ProcNum,dictationNoteBox.GetProcedure()?.ProcNum);
					ODtextBox textClaimNote=Get<ODtextBox>(formProcEdit,"textClaimNote");
					textClaimNote.Text="Typed and not saved.";
					rig.Desk.ListOpened.Clear();
					rig.Host.Dictate(dictationNoteBox);
					if(isNew) {
						Assert.AreEqual(DictationVisitNote.TextSaveFirst,rig.Desk.ListMessages.Single());
						Assert.AreEqual(0,rig.Desk.ListOpened.Count);
						continue;
					}
					Assert.AreEqual("note GroupNote "+procedureGroup.ProcNum,rig.Desk.ListOpened.Single());
					Assert.AreSame(formProcEdit,rig.Desk.FormOwnerOfNote);
					Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
					Assert.AreEqual("Typed and not saved.",textClaimNote.Text);
					Assert.AreEqual(DialogResult.None,formProcEdit.DialogResult);
					Assert.AreEqual("",Procedures.GetOneProc(procedure.ProcNum,true).ClaimNote);
					rig.Desk.Window.Flow.Cancel();
				}
			});
		}
		#endregion Edit Procedure

		[TestMethod]
		public void WindowWithoutAHost_HasNoDictate() {
			Run(() => {
				List<ProcGroupItem> listProcGroupItems=new List<ProcGroupItem>();
				using FormProcGroup formProcGroup=Load(new FormProcGroup { ProcedureGroup=NewGroupNote(),ListProcGroupItems=listProcGroupItems,
					ListProcedures=new List<Procedure>() });
				Assert.IsTrue(formProcGroup.DictationNote.CanClose());
				formProcGroup.DictationNote.Saved("Any text.");
			});
		}

		[TestMethod]
		public void Records_NameTheNote_AndFindTheVisitsNote() {
			Run(() => {
				DictationRecords dictationRecords=new DictationRecords();
				Procedure procedureGroup=NewGroupNote("Patient seen.");
				DictationTarget dictationTarget=new DictationTarget(DictationPlaceKind.GroupNote,procedureGroup.PatNum,procedureGroup.ProcNum);
				Assert.AreEqual("Jane Sample",dictationRecords.GetPatientName(procedureGroup.PatNum));
				Assert.AreEqual("Group note, "+DateTime.Today.ToShortDateString(),dictationRecords.GetWhere(dictationTarget,isShort:false));
				Assert.AreEqual("Alex Example, DDS",dictationRecords.GetProviderName(_provNum));
				Assert.AreEqual(_provNum,dictationRecords.GetProvNum(dictationTarget),"No appointment today: the primary provider.");
				Assert.AreEqual(DictationOpenAs.GroupNote,dictationRecords.GetOpenAs(dictationTarget));
				Assert.AreEqual(procedureGroup.ProcNum,dictationRecords.GetVisitNote(procedureGroup.PatNum)?.ProcNum);
				DictationTarget dictationTargetOther=new DictationTarget(DictationPlaceKind.GroupNote,procedureGroup.PatNum+1,procedureGroup.ProcNum);
				Assert.AreEqual("",dictationRecords.GetWhere(dictationTargetOther,isShort:false),"A job's keys are not taken on trust: another patient's note.");
				Assert.AreEqual(DictationOpenAs.ChartAndCopyText,dictationRecords.GetOpenAs(dictationTargetOther));
				NewProcedure(procedureGroup.PatNum,_codeNumGroup,ProcStat.EC,"");
				Assert.IsNull(dictationRecords.GetVisitNote(procedureGroup.PatNum),"Two group notes today: nothing is guessed.");
				long procNumFilling=ProcGroupItems.GetForGroup(procedureGroup.ProcNum).Single().ProcNum;
				Assert.AreEqual(DictationOpenAs.ChartAndCopyText,dictationRecords.GetOpenAs(new DictationTarget(DictationPlaceKind.ProcedureNote,
					procedureGroup.PatNum,procNumFilling)),"A procedure's own note takes no text (FB-3a).");
			});
		}
	}
}
