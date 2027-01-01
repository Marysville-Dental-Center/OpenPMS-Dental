// Number 80 (docs/specs/api-ledger.md, section 9): every place of the program that stores one of these texts, or sends it to the OpenPMS API, asks TypedNotes first. Read from the source, so that a
// new writer is found when it is written: commlog.Note, task.Descript and DescriptOverride, tasknote.Note, taskattachment.Description and TextValue, appointment.Note, patientnote.FamFinancial,
// patient.FamFinUrgNote, the notes on calls, and the memo, payee, notes and check number of a journal entry.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TypedNotesSourceTests {
		///<summary>Writers that change none of these texts, or none that somebody types: the file and the beginning of the method ("" for the whole file), with why.</summary>
		private static readonly (string File,string Method,string Why)[] _arrayExempt={
			("Commlogs.cs","private static long InsertRow(","Insert(commlog) has masked it; or it is a text message, as it was sent"),
			("CommlogSaves.cs","private static JsonObject Send(","what Update made"),
			("CommlogSaves.cs","public void Discard(","sends again what Save made"),
			("CommlogsKept.cs","public List<CommlogKept> SendAgain(","sends again what Save made; what was typed since goes through CommlogSaves.Update"),
			("TaskSaves.cs","public static void CloseNotes(","no text"),
			("TaskSaves.cs","private static string ReadETag(","reads"),
			("TaskOperations.cs","","names the area's operations"),
			("TaskTables.cs","","describes the rows; nothing of them is saved by the generic row calls"),
			("AppointmentOperations.cs","","names the area's operations"),
			("AppointmentEditSave.cs","public static AppointmentPlacedResult Save(","MakeBody has masked it"),
			("AppointmentEditSave.cs","private static AppointmentPlacedResult? FinishUnanswered(","sends again what MakeBody made"),
			("AppointmentEditSave.cs","public static bool StoreDraft(","MakeBody has masked it, and Save sends it"),
			("AppointmentSaves.cs","private static ApiException MakeBreakSettingChanged(","no text: compares the operation of a refusal"),
			("PatientOperations.cs","","names the area's operations"),
			("CrmSession.cs","","asks which operations the API has"),
			("PatientAppointmentReads.cs","internal AppointmentsOfPatient(","reads: the urgent note as getPatientAppointments has it, for a window that shows it"),
			("PatientSaves.cs","private static void SaveFamFinancial(","PatientNotes.Update has masked it"),
			("AccountingSaves.cs","public static IReadOnlyList<string> OperationIds","names the area's operations"),
			("AccountingSaves.cs","private static string ReadTransactionETag(","reads"),
			("Patients.cs","public static void ChangeGuarantorToCur(","the note moves with its guarantor"),
			("Patients.cs","public static void CombineGuarantors(","the notes of two families become one"),
			("ControlAccount.Reads.cs","private void FillNotesRead(","what was read before a text was typed, for the save to compare with; the typed text is masked where it is saved"),
		};
		private static readonly Lazy<List<(string File,string Method)>> _lazyMethods=new Lazy<List<(string File,string Method)>>(GetMethods);

		private static List<(string File,string Method)> GetMethods() {
			string root=FrontDeskTests.FindRoot();
			List<(string,string)> listMethods=new List<(string,string)>();
			foreach(string folder in new[] { "OpenPmsDentalBusiness","OpenPmsDental","WpfControlsOD","OpenPmsDentalHL7" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					string relative=Path.GetRelativePath(root,path).Replace('\\','/');
					if(Regex.IsMatch(relative,@"/(bin|obj|Crud|Generated)/|/ConvertDatabases\w*\.cs$")) {
						continue;
					}
					string text=File.ReadAllText(path).Replace("\r\n","\n");
					if(!Regex.IsMatch(text,"Commlog|Task|Appointment|FamFin|CommNote|JournalEntry",RegexOptions.IgnoreCase)) {
						continue;
					}
					text=Regex.Replace(text,@"/\*.*?\*/","",RegexOptions.Singleline);
					listMethods.AddRange(Regex.Split(text,@"\n(?=\t\t(?:public|private|internal|protected) )").Select(x => (Path.GetFileName(path),x)));
				}
			}
			return listMethods;
		}

		private static void AssertEachAsks(string pattern,int countMin) {
			List<string> listMissing=new List<string>();
			int count=0;
			foreach((string file,string method) in _lazyMethods.Value.Where(x => Regex.IsMatch(x.Method,pattern))) {
				count++;
				if(!method.Contains("TypedNotes.Of") && !_arrayExempt.Any(x => x.File==file && method.TrimStart().StartsWith(x.Method,StringComparison.Ordinal))) {
					listMissing.Add(file+": "+method.TrimStart().Split('\n')[0].Trim());
				}
			}
			Assert.AreEqual("",string.Join("\n",listMissing),"These save a text without TypedNotes.");
			Assert.IsTrue(count>=countMin,"Found "+count);
		}

		[TestMethod]
		public void EveryDirectWriter_AsksTypedNotes() {
			AssertEachAsks(@"Crud\.(Commlog|Task|TaskNote|TaskAttachment|Appointment)Crud\.(Insert\w*|Update|Sync)\(",13);
			AssertEachAsks(@"(?i)(UPDATE|INSERT INTO|REPLACE INTO)\s+(commlog|task|tasknote|taskattachment|appointment)\b[^;]*\b(Note|Descript|DescriptOverride|Description|TextValue)\s*=",0);
			AssertEachAsks(@"\bFamFinancial\s*=\s*'",2);
			AssertEachAsks(@"Crud\.JournalEntryCrud\.(Insert\w*|Update|Sync)\(",2);
			AssertEachAsks(@"(?i)(UPDATE|INSERT INTO|REPLACE INTO)\s+journalentry\b[^;]*\b(Memo|Payee|Notes|CheckNumber)\s*=",0);
		}

		[TestMethod]
		public void EveryRequestWithSuchAText_AsksTypedNotes() {
			AssertEachAsks(@"ApiOperations\.(CreateCommlogs?|UpdateCommlog|CreateTask|UpdateTask|CreateTaskNote|UpdateTaskNote|CreateTaskAttachment|UpdateTaskAttachment|SaveAppointmentEdit|CreateCommNote"
				+@"|UpdateCommNote|SetPatientNoteFamilyFinancial|SaveTransaction)\b",13);
		}

		///<summary>What the exempt methods of an appointment's save rest on: the body is made in one place, which masks before it makes it.</summary>
		[TestMethod]
		public void TheAppointmentsBody_IsMasked_BeforeItIsMade() {
			string method=_lazyMethods.Value.Single(x => x.File=="AppointmentEditSave.cs" && x.Method.TrimStart().StartsWith("private static JsonObject MakeBody(",StringComparison.Ordinal)).Method;
			int indexMask=method.IndexOf("TypedNotes.OfAppointment(",StringComparison.Ordinal);
			Assert.IsTrue(indexMask>0 && indexMask<method.IndexOf("MakeNew(",StringComparison.Ordinal) && indexMask<method.IndexOf("GetChanges(",StringComparison.Ordinal));
		}

		///<summary>The urgent note is a column of the patient's row, which many windows save: what counts is who puts a text into it.
		///textBegun (ControlAccount) is what was stored before somebody typed, put back after a save that failed, for the next one to compare with; the typed text goes into the box only.</summary>
		[TestMethod]
		public void WhoeverPutsATextIntoTheFamilysNotes_AsksTypedNotes() {
			AssertEachAsks(@"\.(FamFinUrgNote|FamFinancial)\s*=(?!=)(?!\s*(?:patientNoteGuarantor\.|textBegun;))",4);
		}

		///<summary>A signature is made over the text that is stored.</summary>
		[TestMethod]
		public void TheCommlogWindow_MasksBeforeItSigns() {
			string method=_lazyMethods.Value.Single(x => x.File=="FrmCommItem.xaml.cs" && x.Method.Contains("bool SyncCommlogWithUI(")).Method;
			int indexMask=method.IndexOf("TypedNotes.OfCommlog(",StringComparison.Ordinal);
			Assert.IsTrue(indexMask>0 && indexMask<method.IndexOf("signatureBoxWrapper.GetSignature(",StringComparison.Ordinal));
		}
	}
}
