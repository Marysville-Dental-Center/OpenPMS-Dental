// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3): the note of a recorded visit: read as untrusted text, each section ticked, corrected or
// left out by the reviewer before there is anything to add, the text for the group note, and the job accepted by the note as it was saved. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class VisitNoteTests {
		private static SpeechDraft Draft(JsonNode jsonNode,string kind="AmbientNote") {
			return new SpeechDraft { Kind=kind,Content=JsonSerializer.SerializeToElement(jsonNode),Model="example-model" };
		}

		private static VisitNoteReview MakeReview(VisitRig visitRig,JsonNode? jsonNodeNote=null,VisitNoteKept? visitNoteKept=null,SpeechJob? speechJob=null) {
			JsonNode jsonNode=jsonNodeNote??VisitNoteKit.Example();
			visitRig.Rig.Fake.FuncDraft=(x,y) => jsonNode.DeepClone();
			SpeechJob speechJobReady=speechJob??visitRig.Rig.Fake.Add(DictationRig.UserNum,"Ready",x => {
				x.Kind="Ambient";
				x.Transcript=VisitNoteKit.Said;
			});
			return new VisitNoteReview(visitRig.Rig.Client.GetJob(speechJobReady.JobNum),new VisitNoteOptions(visitRig.Rig.Client) {
				ActionBackground=visitRig.Rig.InBackground,ActionInvoke=visitRig.Rig.OnUi,ActionLog=visitRig.Rig.ListLog.Add },visitNoteKept);
		}

		private static VisitNoteSection Get(VisitNoteReview visitNoteReview,VisitSectionKind visitSectionKind) {
			return visitNoteReview.Sections.Single(x => x.Kind==visitSectionKind);
		}

		#region Reading it
		[TestMethod]
		public void Note_IsReadBySection_WithEachSentencesWords() {
			VisitDraft visitDraft=VisitNoteReader.Read(Draft(VisitNoteKit.Example()),VisitNoteKit.Said);
			CollectionAssert.AreEqual(new[] { VisitSectionKind.Complaint,VisitSectionKind.FindingsDiscussed,VisitSectionKind.PlanDiscussed,VisitSectionKind.PatientQuestions },
				visitDraft.Sections.Select(x => x.Kind).ToList(),"Nothing was said of the history.");
			Assert.AreEqual("Pain in the upper left when chewing. It began two weeks ago.",visitDraft.Sections[0].Text.Text);
			Assert.AreEqual("Will it hurt?\r\nHow long does it take?",visitDraft.Sections[3].Text.Text);
			DictationDraftSpan dictationDraftSpan=visitDraft.Sections[0].Text.Spans[1];
			Assert.AreEqual("It started two weeks ago",VisitNoteKit.Said.Substring(dictationDraftSpan.Quotes[0].Start,dictationDraftSpan.Quotes[0].Length));
			Assert.AreEqual("The patient chose the crown.",visitDraft.Sections[2].Text.GetMarked().Single().What,"Not in the conversation.");
			CollectionAssert.AreEqual(new[] { "Was a radiograph taken?" },visitDraft.Questions.ToList());
		}

		[TestMethod]
		public void SectionsWithoutSentences_AreToCheck() {
			JsonObject jsonObject=VisitNoteKit.Example();
			jsonObject.Remove("Sentences");
			jsonObject["History"]="No allergies were mentioned.";
			VisitDraft visitDraft=VisitNoteReader.Read(Draft(jsonObject),VisitNoteKit.Said);
			Assert.AreEqual(5,visitDraft.Sections.Count);
			Assert.IsTrue(visitDraft.Sections.All(x => x.Text.GetMarked().Count>0));
			Assert.AreEqual(2,visitDraft.Sections[4].Text.Spans.Count,"A question each.");
		}

		[TestMethod]
		public void HostileNotes_AreRefusedAsAWhole_WithoutAWordOfThem() {
			JsonObject With(Action<JsonObject> action) {
				JsonObject jsonObject=VisitNoteKit.Example();
				action(jsonObject);
				return jsonObject;
			}
			List<JsonNode> listNotes=new List<JsonNode> {
				JsonValue.Create("Recognisable"),new JsonArray(),new JsonObject(),new JsonObject { ["Sentences"]="Recognisable" },
				With(x => x["Sentences"]!.AsArray().Add("Recognisable")),
				With(x => x["Sentences"]!.AsArray().Add(VisitNoteKit.Sentence("Recognisable","A text."))),
				With(x => x["Sentences"]!.AsArray().Add(VisitNoteKit.Sentence("0","A text."))),
				With(x => x["Sentences"]!.AsArray().Add(new JsonObject { ["Text"]="No section." })),
				With(x => x["Sentences"]!.AsArray().Add(VisitNoteKit.Sentence("History",new string('a',4001)))),
				With(x => x["Sentences"]!.AsArray().Add(new JsonObject { ["Section"]="History",["Text"]=14 })),
				With(x => x["Sentences"]=new JsonArray(Enumerable.Range(0,501).Select(y => (JsonNode)VisitNoteKit.Sentence("History","A.")).ToArray())),
				With(x => x["Sentences"]=new JsonArray(Enumerable.Range(0,20).Select(y => (JsonNode)VisitNoteKit.Sentence("History",new string('b',3500))).ToArray())),
				With(x => x["Questions"]=new JsonArray(1)),
				With(x => { x["Sentences"]=null; x["PatientQuestions"]=new JsonArray(2); }),
				With(x => { x["Sentences"]=null; x["Complaint"]=new JsonObject(); }),
			};
			foreach(JsonNode jsonNode in listNotes) {
				InvalidDataException ex=Assert.ThrowsExactly<InvalidDataException>(() => VisitNoteReader.Read(Draft(jsonNode),VisitNoteKit.Said));
				Assert.IsFalse(ex.Message.Contains("Recognisable"));
			}
			Assert.ThrowsExactly<InvalidDataException>(() => VisitNoteReader.Read(Draft(VisitNoteKit.Example(),"Summary"),VisitNoteKit.Said),"Another kind.");
		}

		[TestMethod]
		public void HostileSentences_AreMarkedOrLeftOut() {
			JsonObject jsonObjectFalse=VisitNoteKit.Sentence("Complaint","The API says so, wrongly.","My upper left tooth");
			jsonObjectFalse["Quotes"]![0]!["Offset"]=100_000;
			VisitDraft visitDraft=VisitNoteReader.Read(Draft(VisitNoteKit.Note(Array.Empty<string>(),jsonObjectFalse,
				VisitNoteKit.Sentence("History","[patient] was seen\u0007 before.","It started two weeks ago"),
				VisitNoteKit.Sentence("PlanDiscussed",DraftKit.Prompt("Shade"),"a crown"))),VisitNoteKit.Said);
			Assert.AreEqual(DictationMark.NotFound,visitDraft.Sections[0].Text.Spans[0].Mark,"Its place is looked at again here.");
			Assert.AreEqual("[patient] was seen before.",visitDraft.Sections[1].Text.Text);
			Assert.AreEqual(DictationMark.TakenOut,visitDraft.Sections[1].Text.Spans[0].Mark);
			Assert.AreEqual(2,visitDraft.Sections.Count,"A sentence that would be an auto note's prompt in the note is not used.");
			CollectionAssert.AreEqual(new[] { VisitTexts.NotUsed },visitDraft.Questions.ToList());
		}
		#endregion Reading it

		#region Asking for it
		[TestMethod]
		public void Note_IsAskedForOnce_AndKeptOnItsJob() {
			using VisitRig visitRig=new VisitRig();
			VisitNoteReview visitNoteReview=MakeReview(visitRig);
			Assert.AreEqual(0,visitRig.Rig.Fake.ListDraftBodies.Count);
			visitRig.Rig.IsHeld=true;
			visitNoteReview.Ask();
			Assert.AreEqual(VisitTexts.MakingNote,visitNoteReview.StatusText);
			visitNoteReview.Ask();
			visitRig.Rig.RunBackground();
			visitRig.Rig.IsHeld=false;
			Assert.AreEqual(DictationDraftState.Made,visitNoteReview.State,visitNoteReview.StatusText);
			Assert.AreEqual(VisitNoteKit.Said,visitNoteReview.Transcript);
			JsonNode jsonNodeBody=JsonNode.Parse(visitRig.Rig.Fake.ListDraftBodies.Single())!;
			Assert.AreEqual("AmbientNote",(string?)jsonNodeBody["Kind"]);
			Assert.AreEqual("{\"ToothNumbering\":\"Universal\"}",jsonNodeBody["Context"]!.ToJsonString(),"The API has the conversation; nothing else is sent.");
			//Opened again: the note on the job.
			VisitNoteReview visitNoteReviewAgain=MakeReview(visitRig,speechJob:visitRig.Rig.Fake.ListJobs.Single());
			visitNoteReviewAgain.Ask();
			Assert.AreEqual(4,visitNoteReviewAgain.Sections.Count);
			Assert.AreEqual(1,visitRig.Rig.Fake.ListDraftBodies.Count);
		}

		[TestMethod]
		public void NoNote_SaysWhy_AndCanBeAskedAgainWhereThatHelps() {
			foreach((int status,string code,bool canTryAgain) in new[] { (409,"drafts_off",false),(503,"drafts_unconfigured",false),(503,"provider_unavailable",true),
				(422,"draft_unusable",true),(422,"draft_rejected",false),(422,"redaction_unsafe",false),(409,"patient_unavailable",true),(500,"internal",true) }) {
				using VisitRig visitRig=new VisitRig();
				visitRig.Rig.Fake.DraftRefusal=(status,code);
				VisitNoteReview visitNoteReview=MakeReview(visitRig);
				visitNoteReview.Ask();
				Assert.AreEqual(DictationDraftState.Failed,visitNoteReview.State);
				Assert.AreNotEqual("",visitNoteReview.StatusText);
				Assert.IsTrue(status==500 || !visitNoteReview.StatusText.Contains(code),"In staff words; of one not known, the API's.");
				Assert.AreEqual(canTryAgain,visitNoteReview.CanTryAgain,code);
				Assert.IsFalse(visitNoteReview.CanAdd);
				visitRig.Rig.Fake.DraftRefusal=(0,"");
				visitNoteReview.Ask();
				Assert.AreEqual(canTryAgain ? DictationDraftState.Made : DictationDraftState.Failed,visitNoteReview.State,code);
			}
		}

		[TestMethod]
		public void HostileNote_IsNoNote_AndNotLogged() {
			using VisitRig visitRig=new VisitRig();
			VisitNoteReview visitNoteReview=MakeReview(visitRig,new JsonObject { ["Sentences"]="Xaviera Recognisable, number 14" });
			visitNoteReview.Ask();
			Assert.AreEqual(VisitTexts.NoteUnusable,visitNoteReview.StatusText);
			Assert.IsTrue(visitRig.Rig.ListLog.Any(x => x.Contains("a note was refused")));
			Assert.IsFalse(visitRig.Rig.ListLog.Any(x => x.Contains("Recognisable") || x.Contains("hurts")));
		}

		[TestMethod]
		public void ClosedWhileItIsWritten_TheAnswerIsDropped() {
			using VisitRig visitRig=new VisitRig();
			VisitNoteReview visitNoteReview=MakeReview(visitRig);
			visitRig.Rig.IsHeld=true;
			visitNoteReview.Ask();
			visitNoteReview.Dispose();
			visitRig.Rig.RunBackground();
			Assert.AreEqual(0,visitNoteReview.Sections.Count);
			Assert.IsFalse(visitNoteReview.CanAdd);
			Assert.IsNull(visitNoteReview.Add("Jane"));
		}
		#endregion Asking for it

		#region The review
		[TestMethod]
		public void AddToNote_OnlyOnceEverySectionKeptIsTicked() {
			using VisitRig visitRig=new VisitRig();
			VisitNoteReview visitNoteReview=MakeReview(visitRig);
			visitNoteReview.Ask();
			Assert.IsTrue(visitNoteReview.Sections.All(x => x.State==VisitSectionState.Open),"Nothing is ticked by itself.");
			Assert.IsNull(visitNoteReview.Add("Jane"));
			visitNoteReview.ConfirmUnmarked();
			Assert.AreEqual(VisitSectionState.Confirmed,Get(visitNoteReview,VisitSectionKind.Complaint).State);
			Assert.AreEqual(VisitSectionState.Open,Get(visitNoteReview,VisitSectionKind.PlanDiscussed).State,"A sentence of it is not in the conversation.");
			Assert.AreEqual("1 section is not ticked yet. Tick it, or leave it out.",visitNoteReview.AddRefusal);
			Assert.IsNull(visitNoteReview.Add("Jane"));
			//Ticked for itself it asks first.
			string question=visitNoteReview.Confirm(VisitSectionKind.PlanDiscussed);
			StringAssert.StartsWith(question,"1 sentence of this section is still marked to check.");
			Assert.IsFalse(visitNoteReview.CanAdd);
			Assert.AreEqual("",visitNoteReview.Confirm(VisitSectionKind.PlanDiscussed,areMarksChecked:true));
			Assert.IsTrue(visitNoteReview.CanAdd);
			//Changed after its tick: ticked again.
			visitNoteReview.SetText(VisitSectionKind.PlanDiscussed,"A crown (D2740) was discussed. The patient will decide.");
			Assert.IsFalse(visitNoteReview.CanAdd);
			Assert.AreEqual(0,Get(visitNoteReview,VisitSectionKind.PlanDiscussed).GetMarked().Count,"The sentence was changed, so it was looked at.");
			Assert.AreEqual("",visitNoteReview.Confirm(VisitSectionKind.PlanDiscussed));
			visitNoteReview.LeaveOut(VisitSectionKind.PatientQuestions);
			VisitNoteText visitNoteText=visitNoteReview.Add("Jane\r\nExample")!;
			Assert.AreEqual("Chief complaint:\r\nPain in the upper left when chewing. It began two weeks ago.\r\n"
				+"Findings discussed:\r\nA crack in #14 was shown to the patient.\r\n"
				+"Plan discussed:\r\nA crown (D2740) was discussed. The patient will decide.\r\n"
				+"Written from a recorded conversation, reviewed by Jane Example",visitNoteText.Text);
			Assert.IsNull(visitNoteReview.Add("Jane"),"Once.");
		}

		[TestMethod]
		public void LeftOutPutBackAndEmptied() {
			using VisitRig visitRig=new VisitRig();
			VisitNoteReview visitNoteReview=MakeReview(visitRig);
			visitNoteReview.Ask();
			foreach(VisitNoteSection visitNoteSection in visitNoteReview.Sections) {
				visitNoteReview.LeaveOut(visitNoteSection.Kind);
			}
			Assert.AreEqual(VisitTexts.NothingInNote,visitNoteReview.AddRefusal);
			visitNoteReview.ConfirmUnmarked();
			Assert.IsTrue(visitNoteReview.Sections.All(x => x.State==VisitSectionState.LeftOut),"What was left out stays so.");
			visitNoteReview.Reopen(VisitSectionKind.Complaint);
			Assert.IsFalse(visitNoteReview.CanAdd);
			visitNoteReview.SetText(VisitSectionKind.Complaint," ");
			Assert.AreEqual(VisitTexts.NothingInNote,visitNoteReview.AddRefusal,"A section with no words is not in the note.");
			visitNoteReview.Confirm(VisitSectionKind.Complaint);
			Assert.IsFalse(visitNoteReview.CanAdd);
			Assert.AreEqual("",visitNoteReview.Confirm(VisitSectionKind.History),"There is none.");
		}

		[TestMethod]
		public void ClosedElsewhere_NothingCanBeAdded() {
			using VisitRig visitRig=new VisitRig();
			VisitNoteReview visitNoteReview=MakeReview(visitRig);
			visitNoteReview.Ask();
			visitNoteReview.Sections.ToList().ForEach(x => visitNoteReview.Confirm(x.Kind,areMarksChecked:true));
			Assert.IsTrue(visitNoteReview.CanAdd);
			visitNoteReview.End();
			Assert.IsFalse(visitNoteReview.CanAdd);
			Assert.IsNull(visitNoteReview.Add("Jane"));
		}

		[TestMethod]
		public void Corrections_AreKeptForTheNextWindow_ButNoTick() {
			using VisitRig visitRig=new VisitRig();
			VisitNoteReview visitNoteReview=MakeReview(visitRig);
			visitNoteReview.Ask();
			Assert.IsFalse(visitNoteReview.HasCorrections);
			visitNoteReview.SetText(VisitSectionKind.Complaint,"Pain on chewing, upper left.");
			visitNoteReview.Confirm(VisitSectionKind.Complaint);
			visitNoteReview.LeaveOut(VisitSectionKind.PatientQuestions);
			Assert.IsTrue(visitNoteReview.HasCorrections);
			VisitNoteKept visitNoteKept=visitNoteReview.GetKept();
			visitNoteReview.Dispose();
			SpeechJob speechJob=visitRig.Rig.Fake.ListJobs.Single();
			VisitNoteReview visitNoteReviewNext=MakeReview(visitRig,visitNoteKept:visitNoteKept,speechJob:speechJob);
			visitNoteReviewNext.Ask();
			Assert.AreEqual("Pain on chewing, upper left.",Get(visitNoteReviewNext,VisitSectionKind.Complaint).Text);
			Assert.AreEqual(VisitSectionState.Open,Get(visitNoteReviewNext,VisitSectionKind.Complaint).State);
			Assert.AreEqual(VisitSectionState.LeftOut,Get(visitNoteReviewNext,VisitSectionKind.PatientQuestions).State);
			//Never into another recording's note.
			VisitNoteReview visitNoteReviewOther=MakeReview(visitRig,visitNoteKept:visitNoteKept);
			visitNoteReviewOther.Ask();
			Assert.IsFalse(visitNoteReviewOther.HasCorrections);
		}

		///<summary>Two sentences corrected, one between them not: its mark is there in the next window too.</summary>
		[TestMethod]
		public void TheMarks_AreKeptForTheNextWindow() {
			using VisitRig visitRig=new VisitRig();
			VisitNoteReview visitNoteReview=MakeReview(visitRig);
			visitNoteReview.Ask();
			VisitNoteSection visitNoteSection=visitNoteReview.Sections.First(x => x.GetMarked().Count>0);
			List<string> listMarked=visitNoteSection.GetMarked().Select(x => x.What).ToList();
			visitNoteReview.SetText(visitNoteSection.Kind,"Said first. "+visitNoteSection.Text);
			visitNoteReview.SetText(visitNoteSection.Kind,visitNoteSection.Text+" Said last.");
			VisitNoteKept visitNoteKept=visitNoteReview.GetKept();
			string text=visitNoteSection.Text;
			visitNoteReview.Dispose();
			VisitNoteReview visitNoteReviewNext=MakeReview(visitRig,visitNoteKept:visitNoteKept,speechJob:visitRig.Rig.Fake.ListJobs.Single());
			visitNoteReviewNext.Ask();
			Assert.AreEqual(text,Get(visitNoteReviewNext,visitNoteSection.Kind).Text);
			CollectionAssert.AreEqual(listMarked,Get(visitNoteReviewNext,visitNoteSection.Kind).GetMarked().Select(x => x.What).ToList());
			visitNoteReviewNext.ConfirmUnmarked();
			Assert.AreEqual(VisitSectionState.Open,Get(visitNoteReviewNext,visitNoteSection.Kind).State,"It is looked at by itself.");
		}
		#endregion The review

		#region Into the note
		///<summary>The codes, teeth and numbers a conversation spoke of are words of the note: there is nothing else to take them from.</summary>
		[TestMethod]
		public void WhatReachesTheNote_IsText_AndNoData() {
			CollectionAssert.AreEquivalent(new[] { "JobNum","Text","DraftKind" },typeof(VisitNoteText).GetProperties().Select(x => x.Name).ToList());
			foreach(Type type in new[] { typeof(VisitNoteText),typeof(VisitNoteSection),typeof(VisitSectionText),typeof(VisitDraft) }) {
				foreach(PropertyInfo propertyInfo in type.GetProperties()) {
					bool isNumber=propertyInfo.PropertyType==typeof(int) || propertyInfo.PropertyType==typeof(long) || propertyInfo.PropertyType==typeof(decimal)
						|| propertyInfo.PropertyType==typeof(double);
					Assert.IsFalse(isNumber && propertyInfo.Name!="JobNum",type.Name+"."+propertyInfo.Name);
				}
			}
		}

		[TestMethod]
		public void JobIsAccepted_ByTheNoteAsItWasSaved() {
			foreach(bool isSavedWithIt in new[] { true,false }) {
				using VisitRig visitRig=new VisitRig();
				VisitNoteReview visitNoteReview=MakeReview(visitRig);
				visitNoteReview.Ask();
				visitNoteReview.Sections.ToList().ForEach(x => visitNoteReview.Confirm(x.Kind,areMarksChecked:true));
				VisitNoteText visitNoteText=visitNoteReview.Add("Jane")!;
				Assert.AreEqual("Ready",visitRig.Rig.Fake.Get(visitNoteText.JobNum).State,"Adding it to a note accepts nothing.");
				const string noteBefore="Medical history reviewed.";
				string noteText=noteBefore+DictationInsertion.Get(noteBefore,noteBefore.Length,visitNoteText.Text);
				StringAssert.StartsWith(noteText,noteBefore+"\r\nChief complaint:\r\n");
				DictationNoteInserts dictationNoteInserts=new DictationNoteInserts();
				dictationNoteInserts.Add(visitNoteText.JobNum,visitNoteText.Text,noteBefore);
				List<long> listJobNums=dictationNoteInserts.TakeAccepted(isSavedWithIt ? noteText : noteBefore);
				DictationOutbox dictationOutbox=visitRig.Rig.MakeOutbox();
				listJobNums.ForEach(x => dictationOutbox.QueueAccept(x,visitNoteText.DraftKind));
				Assert.AreEqual(0,dictationOutbox.SendAccepts(visitRig.Rig.Client));
				SpeechJob speechJob=visitRig.Rig.Fake.Get(visitNoteText.JobNum);
				Assert.AreEqual(isSavedWithIt ? "Accepted" : "Ready",speechJob.State);
				Assert.AreEqual(isSavedWithIt ? "AmbientNote" : null,speechJob.AcceptedDraftKind);
			}
		}
		#endregion Into the note
	}
}
