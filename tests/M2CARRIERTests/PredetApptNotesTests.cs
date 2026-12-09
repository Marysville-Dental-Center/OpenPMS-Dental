// PREDET-3 (docs/specs/predetermination-decision.md, section 5): the appointment window's note about the predeterminations of its procedures
// (PredetApptNotes) and the Sent cell's expected date, without a window or database. Synthetic codes and amounts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace M2CARRIERTests {
	[TestClass]
	public class PredetApptNotesTests {
		private static readonly CultureInfo _cultureUs=CultureInfo.GetCultureInfo("en-US");

		private static WorkflowPredetermination Sent(DateOnly? dateExpected) {
			return new WorkflowPredetermination { PatNum=5,ProcNum=11,State=PredetLogic.STATE_SENT,DateSent=new DateOnly(2026,12,6),DateExpected=dateExpected };
		}

		private static WorkflowPredetermination Answered(DateOnly? dateLapses) {
			return new WorkflowPredetermination { PatNum=5,ProcNum=12,State=PredetLogic.STATE_ANSWERED,PlanPays=820m,PatientPays=430m,DateLapses=dateLapses };
		}

		[TestMethod]
		public void BookedBeforeTheExpectedDate_SaysTheDesignsSentenceOnce() {
			PredetApptNote predetApptNote=PredetApptNotes.GetNote(new DateTime(2026,12,10,9,0,0),new List<(string,WorkflowPredetermination?)> {
				("D2740",Sent(new DateOnly(2026,12,13))),("D2950",Sent(new DateOnly(2026,12,11))),("D0120",null) },_cultureUs);
			Assert.AreEqual("Predetermination expected about 12/13: the patient's portion is an estimate until then.",predetApptNote.Text);
			Assert.IsFalse(predetApptNote.IsWarning);
		}

		[TestMethod]
		public void BookedOnOrAfterTheExpectedDate_OrNotScheduled_SaysWhenItIsExpected() {
			List<(string,WorkflowPredetermination?)> listProcs=new List<(string,WorkflowPredetermination?)> { ("D2740",Sent(new DateOnly(2026,12,13))) };
			Assert.AreEqual("Predetermination sent 12/06, expected about 12/13.",PredetApptNotes.GetNote(new DateTime(2026,12,13),listProcs,_cultureUs).Text);
			Assert.AreEqual("Predetermination sent 12/06, expected about 12/13.",PredetApptNotes.GetNote(null,listProcs,_cultureUs).Text);
			Assert.AreEqual("Predetermination sent 12/06, not answered yet.",PredetApptNotes.GetNote(new DateTime(2026,12,10),
				new List<(string,WorkflowPredetermination?)> { ("D2740",Sent(null)) },_cultureUs).Text);
		}

		[TestMethod]
		public void Answered_ShowsTheFigures_AndWarnsWhenItLapsesBeforeTheVisit() {
			List<(string,WorkflowPredetermination?)> listProcs=new List<(string,WorkflowPredetermination?)> { ("D2740",Answered(new DateOnly(2027,6,12))) };
			PredetApptNote predetApptNoteBefore=PredetApptNotes.GetNote(new DateTime(2027,6,12),listProcs,_cultureUs);
			Assert.AreEqual("Predetermination answered for D2740: the plan pays $820, the patient $430.",predetApptNoteBefore.Text);
			Assert.IsFalse(predetApptNoteBefore.IsWarning,"On the lapse date itself the estimate still holds.");
			PredetApptNote predetApptNoteAfter=PredetApptNotes.GetNote(new DateTime(2027,6,13),listProcs,_cultureUs);
			Assert.IsTrue(predetApptNoteAfter.IsWarning);
			Assert.AreEqual(1,predetApptNoteAfter.CountWarningLines,"The warning is the first line; the figures follow in the text colour.");
			Assert.AreEqual("Estimate for D2740 lapses 6/12/2027, before this visit: tick it again in Treatment Plan.",
				predetApptNoteAfter.ListLines[0],"The warning comes first.");
			Assert.AreEqual(2,predetApptNoteAfter.ListLines.Count);
			Assert.IsFalse(PredetApptNotes.GetNote(null,listProcs,_cultureUs).IsWarning,"An unscheduled appointment has no day to lapse before.");
		}

		[TestMethod]
		public void Lapsed_Warns_NothingDecided_SaysNothing() {
			PredetApptNote predetApptNote=PredetApptNotes.GetNote(new DateTime(2026,12,20),new List<(string,WorkflowPredetermination?)> {
				("D2750",new WorkflowPredetermination { PatNum=5,ProcNum=13,State=PredetLogic.STATE_LAPSED }) },_cultureUs);
			Assert.IsTrue(predetApptNote.IsWarning);
			StringAssert.StartsWith(predetApptNote.Text,"Estimate for D2750 has lapsed: tick it again in Treatment Plan.");
			Assert.IsTrue(PredetApptNotes.GetNote(new DateTime(2026,12,20),new List<(string,WorkflowPredetermination?)> {
				("D2740",null),("D2950",new WorkflowPredetermination { PatNum=5,ProcNum=14,State=PredetLogic.STATE_WAITING }),
				("D4341",new WorkflowPredetermination { PatNum=5,ProcNum=15,State=PredetLogic.STATE_DECLINED }) },_cultureUs).IsEmpty);
		}

		[TestMethod]
		public void SentCell_HoverSaysWhenTheAnswerIsExpected() {
			PredetCell predetCell=PredetLogic.GetCell(true,Sent(new DateOnly(2026,12,13)),_cultureUs);
			StringAssert.Contains(predetCell.ToolTip,"sent on 12/6/2026");
			StringAssert.Contains(predetCell.ToolTip,"expected about 12/13/2026");
			Assert.IsFalse(PredetLogic.GetCell(true,Sent(null),_cultureUs).ToolTip.Contains("expected",StringComparison.Ordinal));
		}
	}
}
