// TYPED-TEXT (docs/port-notes/TYPED-TEXT.md): what is typed in the Chart and not saved yet, a group note in its row and the treatment note: a colleague's text is asked about and never written over, a drawing
// takes nothing away, and at the log-off nothing goes to another user. The rig and the practice are those of ChartModuleTests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	public partial class ChartModuleTests {
		private const string STORED="Stored before anybody typed.";
		private const string TYPED="Typed and not saved yet.";
		private const string COLLEAGUE="What a colleague has saved meanwhile.";

		private static string GetAllText(Control control) {
			return control.Text+" "+string.Join(" ",control.Controls.Cast<Control>().Select(GetAllText));
		}

		#region The group note in its row
		///<summary>The module from the database, with a group note of its own that is open in its row, and TYPED in it. Returns the texts of the windows that were shown.</summary>
		private static List<string> RunWithDraft(Action<ModuleRig,long> action) {
			List<string> listTexts=new List<string>();
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				DateTime date=new DateTime(2026,2,4);
				long procNum=OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(new Procedure { PatNum=_chartDb.Ben.PatNum,CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode),ProcStatus=ProcStat.EC,
					ProcDate=date,DateTP=date,DateEntryC=date,ProvNum=_chartDb.Ben.PriProv });
				try {
					SaveNote(procNum,STORED);
					using ModuleRig moduleRig=new ModuleRig(isApi:false);
					moduleRig.Show(_chartDb.Ben);
					Open(moduleRig,procNum);
					moduleRig.Get<Control>("_textNoteRow").Text=TYPED;
					Assert.AreEqual(TYPED,GetDrafts(moduleRig)[procNum]);
					action(moduleRig,procNum);
				}
				finally {
					ScratchDb.Connect(_dbName);
					DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+procNum);
					DataCore.NonQ("DELETE FROM procnote WHERE ProcNum="+procNum);
				}
			},form => {
				listTexts.Add(GetAllText(form));
				return false;
			});
			return listTexts;
		}

		private static long SaveNote(long procNum,string note,long userNum=1,string signature="") {
			return OpenPmsDentalBusiness.Crud.ProcNoteCrud.Insert(new ProcNote { PatNum=_chartDb.Ben.PatNum,ProcNum=procNum,UserNum=userNum,Note=note,Signature=signature });
		}

		private static void Open(ModuleRig moduleRig,long procNum) {
			Assert.IsTrue((bool)moduleRig.Call("NoteRow_Open",moduleRig.Call("NoteRow_FindRowIndex",procNum),null)!);
		}

		private static Dictionary<long,string> GetDrafts(ModuleRig moduleRig) => moduleRig.Get<Dictionary<long,string>>("_dictNoteDrafts");

		private static long GetNoteNumBegun(ModuleRig moduleRig) {
			object noteInRow=moduleRig.GetField("_noteInRow")!;
			return ((ProcNote)noteInRow.GetType().GetField("ProcNoteAtLoad")!.GetValue(noteInRow)!).ProcNoteNum;
		}

		///<summary>The module is drawn again while the note is typed, as after a procedure from the tooth chart: before, the draft went on from the colleague's note, and wrote over it without Procedure Note Merge.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteInItsRow_ThatAColleagueSavedToo_IsAskedAbout() {
			List<string> listTexts=RunWithDraft((moduleRig,procNum) => {
				long procNoteNumBegun=GetNoteNumBegun(moduleRig);
				long procNoteNumColleague=SaveNote(procNum,COLLEAGUE);
				moduleRig.Show(_chartDb.Ben);
				Assert.AreEqual(TYPED,moduleRig.Get<Control>("_textNoteRow").Text);
				Assert.AreEqual(procNoteNumBegun,GetNoteNumBegun(moduleRig),"The draft was begun from this one.");
				Assert.IsFalse((bool)moduleRig.Call("NoteRow_Save")!,"Procedure Note Merge comes, and is closed here.");
				Assert.AreEqual(procNoteNumColleague,ProcNotes.GetNewestForProc(procNum).ProcNoteNum,"Nothing was written over it.");
				Assert.AreEqual(TYPED,GetDrafts(moduleRig)[procNum]);
				moduleRig.Call("textNoteRow_KeyDown",null,new KeyEventArgs(Keys.Escape));
				Assert.AreEqual(COLLEAGUE,moduleRig.Prog.ListGridRows[(int)moduleRig.Call("NoteRow_FindRowIndex",procNum)!].Note,"Without the draft the list shows what is stored.");
			});
			Assert.AreEqual(1,listTexts.Count,string.Join(" | ",listTexts));
		}

		///<summary>The ordinary day: the note is typed, and then a procedure is set complete, whose default note goes into the same note. Nothing is asked, and both texts are saved. Before, the draft wrote over the default note.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteInItsRow_ToWhichTheUsersOwnProcedureAdds_HasBoth_AndAsksNothing() {
			List<string> listTexts=RunWithDraft((moduleRig,procNum) => {
				SaveNote(procNum,STORED+"\r\nThe default note of a filling.",Security.CurUser.UserNum);
				moduleRig.Show(_chartDb.Ben);
				Assert.IsTrue((bool)moduleRig.Call("NoteRow_Save")!);
				Assert.AreEqual(TYPED+"\r\nThe default note of a filling.",ProcNoteEditing.NormalizeLineBreaks(ProcNotes.GetNewestForProc(procNum).Note));
			});
			Assert.AreEqual(0,listTexts.Count,string.Join(" | ",listTexts));
		}

		[TestMethod]
		public void WhatIsAddedToADraft() {
			Assert.AreEqual("Typed\r\nAdded",ProcNoteEditing.AddToDraft("Begun","Typed","Begun\nAdded"));
			Assert.AreEqual("Typed\r\nAdded",ProcNoteEditing.AddToDraft("","Typed","Added"));
			Assert.AreEqual("Typed",ProcNoteEditing.AddToDraft("Begun","Typed","Begun"));
			Assert.IsNull(ProcNoteEditing.AddToDraft("Begun","Typed","Begun again\r\nAdded"));
			Assert.IsNull(ProcNoteEditing.AddToDraft("Begun","Typed","Another note"));
		}

		///<summary>Where a practice lets the program put two notes together, no Procedure Note Merge comes: the signature that a colleague has made meanwhile is still asked about.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteInItsRow_ThatAColleagueSignedMeanwhile_AsksBeforeTheSignatureGoes() {
			List<string> listTexts=RunWithDraft((moduleRig,procNum) => {
				bool isAutoMerge=PrefC.GetBool(PrefName.ProcNoteConcurrencyMerge);
				Prefs.UpdateBool(PrefName.ProcNoteConcurrencyMerge,true);
				try {
					long procNoteNumColleague=SaveNote(procNum,COLLEAGUE,Security.CurUser.UserNum+500,"not a real signature");
					moduleRig.Show(_chartDb.Ben);
					Assert.AreEqual(TYPED,moduleRig.Get<Control>("_textNoteRow").Text);
					Assert.IsFalse((bool)moduleRig.Call("NoteRow_Save")!,"The question was answered with Cancel.");
					Assert.AreEqual(procNoteNumColleague,ProcNotes.GetNewestForProc(procNum).ProcNoteNum);
				}
				finally {
					Prefs.UpdateBool(PrefName.ProcNoteConcurrencyMerge,isAutoMerge);
				}
			});
			StringAssert.Contains(listTexts.Single(),"removes another user's signature");
		}

		[TestMethod]
		[Timeout(180000)]
		public void ANoteInItsRow_WhoseGroupNoteIsDeleted_IsShownToBeCopied() {
			List<string> listTexts=RunWithDraft((moduleRig,procNum) => {
				DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+procNum);
				moduleRig.Call("NoteRow_Save");
				Assert.AreEqual(0,GetDrafts(moduleRig).Count);
			});
			StringAssert.Contains(listTexts.Single(),TYPED);
		}

		///<summary>Its save was refused before, and the user logs off: the text is shown with whose note it is, and the next user has nothing of it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteInItsRow_ThatIsLeftAtTheLogOff_IsShownToBeCopied_AndGone() {
			List<string> listTexts=RunWithDraft((moduleRig,procNum) => {
				moduleRig.Call("NoteRow_Close");
				moduleRig.Module.UserLogOffCommited();
				Assert.AreEqual(0,GetDrafts(moduleRig).Count);
				moduleRig.Show(_chartDb.Ben);
				Assert.IsFalse(moduleRig.GetText().Contains(TYPED,StringComparison.Ordinal));
				Open(moduleRig,procNum);
				Assert.AreEqual(STORED,moduleRig.Get<Control>("_textNoteRow").Text);
			});
			StringAssert.Contains(listTexts.Single(),TYPED);
			StringAssert.Contains(listTexts.Single(),_chartDb.Ben.GetNameLF());
		}

		///<summary>Its save at the log-off gets no answer, at the program's own (NoteRow_SaveUnasked) and at one by hand (NoteRow_Save): the user isn't told that it was not saved.</summary>
		[TestMethod]
		[Timeout(240000)]
		[DataRow(true)]
		[DataRow(false)]
		public void ANoteInItsRow_WhoseSaveGotNoAnswer_MayHaveBeenSaved(bool isLogOffForced) {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				List<string> listTexts=RunWithDraft((moduleRig,procNum) => {
					Userod userod=Security.CurUser;
					Func<ApiArea,bool>? funcIsRouted=ApiRouting.FuncIsRoutedOverride;
					using(ProceduresApiKit proceduresApiKit=new ProceduresApiKit()) {
						Security.CurUser=userod;
						proceduresApiKit.Server.FuncRaw=x => x.Method=="GET" ? null : new FakeRawAnswer { IsAnswerLost=true };
						PatientNoteL.IsLogOffForced=isLogOffForced;
						moduleRig.Call("NoteRow_BeforePatientOrModuleChange",0L);
					}
					Security.CurUser=userod;
					ApiRouting.FuncIsRoutedOverride=funcIsRouted;
					Assert.AreEqual(TYPED,GetDrafts(moduleRig)[procNum]);
					moduleRig.Module.UserLogOffCommited();
					Assert.AreEqual(0,GetDrafts(moduleRig).Count);
					Assert.AreEqual(0,moduleRig.Get<HashSet<long>>("_hashSetProcNumsMaybeSaved").Count);
					PatientNoteL.IsLogOffForced=false;
					PatientNoteL.TellWaiting();
				});
				Assert.AreEqual(isLogOffForced ? 0 : 1,listTexts.Count,"By hand the reason is said at once: "+string.Join(" | ",listTexts));
				StringAssert.Contains(listTold.Single(),TYPED);
				StringAssert.Contains(listTold[0],"This note may have been saved, or not.");
				Assert.IsFalse(listTold[0].Contains("This note was not saved:",StringComparison.Ordinal),listTold[0]);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
		}

		///<summary>The program logs the user off by itself, with a colleague's note in the way: no window stands on the screen, and the text waits for the same user (PatientNoteL.TellWaiting).</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteInItsRow_LoggedOffByTheProgram_AsksNothing_AndWaitsForItsUser() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				List<string> listTexts=RunWithDraft((moduleRig,procNum) => {
					SaveNote(procNum,COLLEAGUE);
					Userod userod=Security.CurUser;
					PatientNoteL.IsLogOffForced=true;
					moduleRig.Module.ModuleUnselected(isLoggingOff:true);
					moduleRig.Module.UserLogOffCommited();
					Assert.AreEqual(COLLEAGUE,ProcNotes.GetNewestForProc(procNum).Note);
					Assert.AreEqual(0,GetDrafts(moduleRig).Count);
					Assert.AreEqual(0,listTold.Count);
					Assert.AreEqual("",moduleRig.Get<Control>("_textNoteRow").Text,"The hidden box is not gone with its user.");
					Assert.AreEqual("",moduleRig.Get<Control>("_textNoteMeasure").Text);
					Assert.AreEqual(0,moduleRig.Get<System.Collections.IDictionary>("_dictNoteLines").Count);
					Userod userodOther=userod.Copy();
					userodOther.UserNum=userod.UserNum+500;
					Security.CurUser=userodOther;
					PatientNoteL.TellWaiting();
					Assert.AreEqual(0,listTold.Count,"Nobody else's.");
					Security.CurUser=userod;
					PatientNoteL.TellWaiting();
				});
				Assert.AreEqual(0,listTexts.Count,string.Join(" | ",listTexts));
				StringAssert.Contains(listTold.Single(),TYPED);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
		}

		///<summary>Nothing left the module when the program was closed: the note open in its row was gone without a word.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteInItsRow_IsSaved_WhenTheProgramCloses() {
			List<string> listTexts=RunWithDraft((moduleRig,procNum) => {
				moduleRig.Module.ProgramCloses();
				Assert.AreEqual(TYPED,ProcNotes.GetNewestForProc(procNum).Note);
			});
			Assert.AreEqual(0,listTexts.Count,string.Join(" | ",listTexts));
		}
		#endregion The group note in its row

		#region The treatment note
		private static JsonObject ServeNote(ModuleRig moduleRig) {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;
			return moduleRig.Kit!.AddDocument(ApiRowTables.Get<PatientNote>(),ApiOperations.UpdatePatientNote,moduleRig.Module.Pd.PatientNote);
		}

		private static List<string> GetNotesSent(ModuleRig moduleRig) {
			return moduleRig.Kit!.Server.GetRequests().Where(x => x.Method=="PUT" && x.PathAndQuery.Contains("/patientnotes/",StringComparison.Ordinal)).Select(x => x.Body).ToList();
		}

		private static FakeRawAnswer? RefuseNotes(RecordedRequest recordedRequest,Func<RecordedRequest,FakeRawAnswer?> funcRaw) {
			return !recordedRequest.PathAndQuery.Contains("/patientnotes/",StringComparison.Ordinal) ? funcRaw(recordedRequest) : new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
		}

		///<summary>The question whether the program closes takes the focus, and the note goes in the background: refused there, it was gone with the program.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ATreatmentNote_ThatIsRefusedInTheBackground_IsShown_WhenTheProgramCloses() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.Show(_chartDb.Anna);
					ServeNote(moduleRig);
					Func<RecordedRequest,FakeRawAnswer?> funcRaw=moduleRig.Kit!.Server.FuncRaw!;
					moduleRig.Kit.Server.FuncRaw=x => RefuseNotes(x,funcRaw);
					moduleRig.Get<Control>("textTreatmentNotes").Text=TYPED;
					moduleRig.Module.UpdateTreatmentNote(EnumNoteSave.Unasked);
					Assert.IsFalse(moduleRig.Module.IsTreatmentNoteChanged);
					moduleRig.Module.ProgramCloses();
				});
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
			}
			StringAssert.Contains(listTold.Single(),TYPED);
		}

		///<summary>The save was refused, and then something draws the patient once more: before, the box had the stored text again, and what was typed was gone.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ATypedTreatmentNote_StaysWhenThePatientIsDrawnAgain_AndIsSavedLater() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				ServeNote(moduleRig);
				Func<RecordedRequest,FakeRawAnswer?> funcRaw=moduleRig.Kit!.Server.FuncRaw!;
				moduleRig.Kit.Server.FuncRaw=x => RefuseNotes(x,funcRaw);
				moduleRig.Get<Control>("textTreatmentNotes").Text=TYPED;
				moduleRig.Show(_chartDb.Anna);
				Assert.AreEqual(TYPED,moduleRig.Get<Control>("textTreatmentNotes").Text);
				Assert.IsTrue(moduleRig.Module.IsTreatmentNoteChanged);
				moduleRig.Show(_chartDb.Anna);//tried again behind the screen, without another message
				moduleRig.WaitUntil(() => moduleRig.Module.IsTreatmentNoteChanged,"the second refusal");
				Assert.AreEqual(TYPED,moduleRig.Get<Control>("textTreatmentNotes").Text);
				OpenPmsDentalBusiness.Api.PatientsArea.BackgroundSaves.Shared.WaitForClosing(TimeSpan.FromSeconds(20));
				moduleRig.Kit.Server.FuncRaw=funcRaw;
				moduleRig.Kit.Server.ClearRequests();
				moduleRig.Module.UpdateTreatmentNote();
				Assert.AreEqual("{\"Treatment\":\""+TYPED+"\"}",GetNotesSent(moduleRig).Single());
				Assert.IsFalse(moduleRig.Module.IsTreatmentNoteChanged);
			});
			Assert.AreEqual(1,listMessages.Count,"Said once: "+string.Join(" | ",listMessages));
		}

		///<summary>The colleague's note comes with an event while somebody types: before, the save took it for the text that it started from, and wrote over it.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(true)]
		[DataRow(false)]
		public void ATreatmentNote_ThatAColleagueSavedToo_IsAskedAbout(bool isReplaced) {
			List<string> listQuestions=new List<string>();
			ChangedElsewhereL.FuncAskOverride=x => {
				listQuestions.Add(x);
				return isReplaced;
			};
			try {
				WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.Show(_chartDb.Anna);
					JsonObject jsonObjectStored=ServeNote(moduleRig);
					Control textTreatmentNotes=moduleRig.Get<Control>("textTreatmentNotes");
					textTreatmentNotes.Text=TYPED;
					moduleRig.Happens("patientnote.updated",_chartDb.Anna,x => x["PatientNote"]!["Treatment"]=COLLEAGUE);
					jsonObjectStored["Treatment"]=COLLEAGUE;
					moduleRig.WaitUntil(() => moduleRig.Module.Pd.PatientNote.Treatment==COLLEAGUE,"the colleague's note");
					moduleRig.Pump(50);
					Assert.AreEqual(TYPED,textTreatmentNotes.Text);
					moduleRig.Kit!.Server.ClearRequests();
					moduleRig.Module.UpdateTreatmentNote();
					Assert.AreEqual(isReplaced ? 1 : 0,GetNotesSent(moduleRig).Count);
					Assert.AreEqual(isReplaced ? TYPED : COLLEAGUE,textTreatmentNotes.Text);
					Assert.AreEqual(isReplaced ? TYPED : COLLEAGUE,(string?)jsonObjectStored["Treatment"]);
					Assert.IsFalse(moduleRig.Module.IsTreatmentNoteChanged);
					textTreatmentNotes.Text="One more word.";
					moduleRig.Module.UpdateTreatmentNote();
					Assert.AreEqual("One more word.",(string?)jsonObjectStored["Treatment"],"The next save goes on from there.");
				});
			}
			finally {
				ChangedElsewhereL.FuncAskOverride=null;
			}
			StringAssert.Contains(listQuestions.Single(),TYPED);
			StringAssert.Contains(listQuestions.Single(),COLLEAGUE);
		}
		#endregion The treatment note
	}
}
