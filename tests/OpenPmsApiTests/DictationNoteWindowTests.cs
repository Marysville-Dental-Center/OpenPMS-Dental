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
	public class DictationNoteWindowTests {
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

		private static Procedure NewProcedure(long patNum,long codeNum,ProcStat procStat,string toothNum,string note="",string signature="",bool isLocked=false) {
			Procedure procedure=new Procedure { PatNum=patNum,CodeNum=codeNum,ProcStatus=procStat,ProcDate=DateTime.Today,DateTP=DateTime.Today,
				DateEntryC=DateTime.Today,ProvNum=_provNum,ToothNum=toothNum,Surf="",ToothRange="",Note=note,Signature=signature,UserNum=Security.CurUser.UserNum,
				IsLocked=isLocked };
			procedure.ProcNum=Procedures.Insert(procedure);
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
