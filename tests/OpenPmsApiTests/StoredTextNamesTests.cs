// NAMES-2 (docs/specs/record-names-2.md): stored text named when it is shown, without a window or a database: the references a text holds (the
// fixed "<kind> #<n>" form, the database labels the program wrote before, the task history's old phrase, the OpenPMS API's own words), the text
// shown with the names (the numbers each kind keeps, a record that is gone, one the user may not see), Edit Task's boxes saved back as references,
// and the cache a screen reads its names through. Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class StoredTextNamesTests {
		private CultureInfo _cultureBefore=CultureInfo.CurrentCulture;

		[TestInitialize]
		public void SetCulture() {
			_cultureBefore=CultureInfo.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
		}

		[TestCleanup]
		public void RestoreCulture() {
			Thread.CurrentThread.CurrentCulture=_cultureBefore;
		}

		private static RecordNameBook Book() {
			RecordNameBook recordNameBook=new RecordNameBook();
			recordNameBook.Add(RecordNames.GetPlainName(RecordKind.Patient,2,"Sampleton, Alex",2));
			recordNameBook.Add(RecordNames.GetClaimName(new ClaimNameFacts { ClaimNum=456,PatNum=2,PatientName="Sampleton, Alex",
				DateService=new DateTime(2026,6,10),ClaimType="P",CarrierName="Example Dental Benefits",ClaimFee=412,ClaimStatus="S" }));
			recordNameBook.Add(RecordNames.GetProcedureName(789,"D2740","3","",new DateTime(2026,6,30),"Sampleton, Alex",2));
			recordNameBook.Add(RecordNames.GetTaskName(88,"Call the payer about the crown",2));
			recordNameBook.Add(RecordNames.GetPaymentName(31,"Sampleton, Alex",50,new DateTime(2026,12,1),2));
			recordNameBook.Add(RecordNames.GetGone(RecordKind.Appointment,301));
			recordNameBook.Add(RecordNames.GetKindOnly(RecordKind.Image,5512));
			return recordNameBook;
		}

		private static string Shown(string text,StoredTextSource? storedTextSource=null,bool isShowingPaymentNums=false) {
			return StoredTextNames.Render(text,StoredTextNames.Find(text,storedTextSource),Book(),isShort:false,isShowingPaymentNums).Text;
		}

		[TestMethod]
		public void ReferenceForm_EveryKind_OneWord() {
			foreach(RecordKind recordKind in Enum.GetValues(typeof(RecordKind))) {
				string reference=RecordReferenceText.Of(recordKind,12);
				List<StoredReference> listFound=StoredTextNames.Find("See "+reference+" today.");
				Assert.AreEqual(1,listFound.Count,reference);
				Assert.AreEqual(recordKind,listFound[0].Kind,reference);
				Assert.AreEqual(12,listFound[0].Num,reference);
				Assert.AreEqual(reference,("See "+reference+" today.").Substring(listFound[0].Index,listFound[0].Length));
			}
			Assert.AreEqual("insurance payment #4",RecordReferenceText.Of(RecordKind.InsPayment,4));
			Assert.AreEqual("payment plan #4",RecordReferenceText.Of(RecordKind.PayPlan,4));
		}

		[TestMethod]
		public void ReferenceForm_LongestWordFirst_AnyCase_NotInsideWords() {
			List<StoredReference> listFound=StoredTextNames.Find("Payment Plan #7 and insurance payment #8, plan #9.");
			CollectionAssert.AreEqual(new RecordKind?[] { RecordKind.PayPlan,RecordKind.InsPayment,RecordKind.InsPlan },listFound.Select(x => x.Kind).ToArray());
			Assert.AreEqual(0,StoredTextNames.Find("subtask #4, task#4, task 4, task #0, task #4a, #task #4x").Count);
		}

		[TestMethod]
		public void ApiOnlyWords_ShownAsWritten() {
			string text="Run #3 made batch #9 and transaction #11 for claim #456.";
			List<StoredReference> listFound=StoredTextNames.Find(text);
			Assert.AreEqual(4,listFound.Count);
			Assert.IsNull(listFound[0].Kind);
			CollectionAssert.AreEqual(new[] { (RecordKind.Claim,456L) },StoredTextNames.GetRecords(listFound));
			StringAssert.StartsWith(Shown(text),"Run #3 made batch #9 and transaction #11 for the claim of Sampleton, Alex");
		}

		[TestMethod]
		public void ApiDescription_AfterAReference_IsKept() {
			string shown=Shown("Moved procedure #789 (D2740 #3, Crn) to the claim.");
			Assert.AreEqual("Moved the procedure D2740 #3, 6/30/2026, Sampleton, Alex (D2740 #3, Crn) to the claim.",shown);
		}

		[TestMethod]
		public void Labels_TheProgramWroteBefore() {
			List<StoredReference> listFound=StoredTextNames.Find("PatNum: 2, ClaimNum 456, DocNum #5512, TaskNum:88");
			CollectionAssert.AreEqual(new RecordKind?[] { RecordKind.Patient,RecordKind.Claim,RecordKind.Image,RecordKind.Task },
				listFound.Select(x => x.Kind).ToArray());
			Assert.AreEqual(0,StoredTextNames.Find("PatNumber 2, xPatNum: 2, PatNum: 0").Count);
		}

		[TestMethod]
		public void FreeNumbers_NeverMatched() {
			Assert.AreEqual(0,StoredTextNames.Find("Called 2 times about tooth 30, 456 dollars, see the 88 notes.").Count);
		}

		[TestMethod]
		public void TaskHistory_CopiedPhrase_OnlyInTheHistory() {
			string text="This task was copied from task 88";
			Assert.AreEqual(0,StoredTextNames.Find(text).Count);
			Assert.AreEqual(1,StoredTextNames.Find(text,StoredTextSource.TaskHistory()).Count);
			StringAssert.Contains(Shown(text,StoredTextSource.TaskHistory()),"(task #88)");
		}

		[TestMethod]
		public void Render_NumbersKept_ByKind() {
			Assert.AreEqual("Ask Sampleton, Alex, Patient #2 to call.",Shown("Ask patient #2 to call."));
			StringAssert.EndsWith(Shown("See claim #456"),"(claim #456)");
			StringAssert.EndsWith(Shown("See task #88"),"(task #88)");
			Assert.IsFalse(Shown("See procedure #789").Contains("#789"),"a procedure is named without its number");
			Assert.IsFalse(Shown("See payment #31").Contains("#31"),"a payment's number shows only with Show payment numbers");
			StringAssert.EndsWith(Shown("See payment #31",isShowingPaymentNums:true),"(payment #31)");
		}

		[TestMethod]
		public void Render_Gone_Hidden_Unknown() {
			StringAssert.EndsWith(Shown("Moved appointment #301"),"(appointment #301)");
			Assert.AreEqual("Filed image #5512.",Shown("Filed image #5512."),"one the user may not see keeps the stored words");
			Assert.AreEqual("Filed mount #77.",Shown("Filed mount #77."),"one not read keeps the stored words");
		}

		[TestMethod]
		public void Render_SentenceStart_Capitalized() {
			StringAssert.StartsWith(Shown("procedure #789 was moved."),"The procedure");
			StringAssert.StartsWith(Shown("Done. procedure #789 was moved."),"Done. The procedure");
		}

		[TestMethod]
		public void EditBox_ShownNames_SavedAsReferences() {
			string stored="Call patient #2 about claim #456 today.";
			(string text,List<(int start,int length,string shown,string words)> listSpans)
				=StoredTextNames.RenderForEdit(stored,StoredTextNames.Find(stored),Book(),isShowingPaymentNums:false);
			Assert.AreEqual(2,listSpans.Count);
			Assert.AreEqual(stored,StoredTextNames.ToStored(text,listSpans.Select(x => (x.shown,x.words))));
			string typed=text.Replace("today","tomorrow")+" Thanks.";
			Assert.AreEqual("Call patient #2 about claim #456 tomorrow. Thanks.",StoredTextNames.ToStored(typed,listSpans.Select(x => (x.shown,x.words))));
			string removed=text.Replace(listSpans[1].shown,"the claim");
			Assert.AreEqual("Call patient #2 about the claim today.",StoredTextNames.ToStored(removed,listSpans.Select(x => (x.shown,x.words))));
		}

		[TestMethod]
		public void Namer_ReadsOnce_UntilMaxAge_NothingForPlainText() {
			int countReads=0;
			FakeTime fakeTime=new FakeTime();
			StoredTextNamer storedTextNamer=new StoredTextNamer(x => { countReads++; return Book(); },fakeTime);
			List<string> listShown=storedTextNamer.Name(new[] { "Plain text, 2 calls.",null },null,isShort:false);
			Assert.AreEqual(0,countReads,"no reference, nothing read");
			CollectionAssert.AreEqual(new[] { "Plain text, 2 calls.","" },listShown);
			storedTextNamer.Name(new[] { "patient #2","claim #456" },null,isShort:true);
			storedTextNamer.Name(new[] { "patient #2" },null,isShort:true);
			Assert.AreEqual(1,countReads,"read once for both texts, then kept");
			fakeTime.Advance(StoredTextNamer.MaxAge+TimeSpan.FromSeconds(1));
			storedTextNamer.Name(new[] { "patient #2" },null,isShort:true);
			Assert.AreEqual(2,countReads,"read again after MaxAge");
		}

		[TestMethod]
		public void Namer_ShownByNum_ReferenceWhenNotNamed() {
			StoredTextNamer storedTextNamer=new StoredTextNamer(x => Book());
			Dictionary<long,string> dictShown=storedTextNamer.GetShownByNum(RecordKind.Task,new long[] { 88,0 },isShort:false);
			Assert.AreEqual(1,dictShown.Count);
			StringAssert.EndsWith(dictShown[88],"(task #88)");
			Assert.AreEqual("image #5512",storedTextNamer.GetShownOne(RecordKind.Image,5512,isShort:false));
			Assert.AreEqual("",storedTextNamer.GetShownOne(RecordKind.Image,0,isShort:false));
		}

		[TestMethod]
		public void TaskTexts_DescriptionsAndNotes_NamedTogether() {
			int countReads=0;
			StoredTextNamer storedTextNamer=new StoredTextNamer(x => { countReads++; return Book(); });
			List<Task> listTasks=new List<Task> { new Task { TaskNum=1,Descript="Call patient #2" },new Task { TaskNum=3,Descript="Plain" } };
			List<TaskNote> listNotes=new List<TaskNote> { new TaskNote { TaskNoteNum=7,TaskNum=1,Note="Re claim #456" } };
			(Dictionary<long,string> dictDescripts,Dictionary<long,string> dictNotes)=TaskTextNames.Name(listTasks,listNotes,storedTextNamer);
			Assert.AreEqual(1,countReads);
			StringAssert.StartsWith(dictDescripts[1],"Call Sampleton, Alex");
			Assert.AreEqual("Plain",dictDescripts[3]);
			StringAssert.StartsWith(dictNotes[7],"Re the claim of Sampleton");
			Assert.AreEqual("stored",TaskTextNames.Get(dictNotes,99,"stored"));
		}

		[TestMethod]
		public void FindLabelled_ReadsTheReferenceForm_ForAlertsAndWorkflow() {
			List<RecordReference> listReferences=RecordNameText.FindLabelled("Claim #456 for patient #2 was sent.");
			CollectionAssert.AreEqual(new[] { (RecordKind.Claim,456L),(RecordKind.Patient,2L) },listReferences.Select(x => (x.Kind,x.Num)).ToArray());
		}

		[TestMethod]
		public void DbmLog_NewClaimFromInvalidClaimNum_StoresThePatientsId() {
			//A log stores ids, never a patient's name (owner, 2026-12-20); the maintenance window's own result lines keep the name.
			string source=ClaimsReviewFailureTests.ReadSource("OpenPmsDentalBusiness","Data Interface","DatabaseMaintenances.cs");
			StringAssert.Contains(source,
				"\"Added new claim from ClaimProcWithInvalidClaimNum. \"+RecordReferenceText.Of(RecordKind.Patient,claim.PatNum)");
			Assert.IsFalse(source.Contains("ClaimProcWithInvalidClaimNum. {patient.PatNum} - {patient.GetNameFL()}"),"no name in the log");
			Assert.AreEqual("patient #2",RecordReferenceText.Of(RecordKind.Patient,2));
		}

		private sealed class FakeTime:TimeProvider {
			private DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,20,9,0,0,TimeSpan.Zero);

			public override DateTimeOffset GetUtcNow() {
				return _dateTimeNow;
			}

			public void Advance(TimeSpan timeSpan) {
				_dateTimeNow+=timeSpan;
			}
		}
	}
}
