// SCRIBE-7 and SCRIBE-3 after their review (docs/port-notes/SCRIBE-7.md, "After the review"): who is named in a document, what is a blank, which medicines, doses
// and times are asked about and which text may be kept for other patients, how long a mark stays while a sentence is edited, marks that outlive their
// window, a letter's signature, and jobs whose creation got no answer. No window; the fake API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DocumentReviewTests {
		#region Helpers
		///<summary>The language model answers these paragraphs, each with the words it rests on, and this aftercare ("" for none).</summary>
		private static DocumentDraft Write(DictationRig rig,DocumentKind documentKind,string aftercare,string note,params (string text,string quote)[] arrayParagraphs) {
			DocumentSources documentSources=DocumentKit.GetSources(documentKind);
			if(note!="") {
				documentSources.Items=documentSources.Items.Append(new DocumentSource(DocumentSource.HeadingNotes,"Another note","Group note",note)).ToList();
			}
			DocumentDraft documentDraft=DocumentKit.Open(rig,documentKind,null,documentSources);
			rig.Fake.FuncDraft=(speechDraftRequest,source) => DocumentKit.Document(Array.Empty<string>(),arrayParagraphs
				.Select(x => x.quote=="" ? DraftKit.Sentence(source,x.text) : DraftKit.Sentence(source,x.text,x.quote))
				.Concat(aftercare=="" ? Array.Empty<JsonObject>() : new[] { DocumentKit.Aftercare(aftercare) }).ToArray());
			documentDraft.Open();
			documentDraft.Write();
			Assert.AreEqual(DocumentDraftState.Written,documentDraft.State,documentDraft.Problem);
			return documentDraft;
		}

		private static List<string> GetMedicines(DocumentDraft documentDraft) {
			return documentDraft.GetChecks().Where(x => x.IsDrug).Select(x => x.What).ToList();
		}
		#endregion Helpers

		#region Names and blanks
		///<summary>The API writes [patient] for whatever it took out: the mother's surname, a doctor of the same name, a birth date.</summary>
		[TestMethod]
		public void WhatTheApiTookOut_IsNeverFilledWithThePatientsName_AndStopsTheText() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=Write(rig,DocumentKind.ReferralLetter,"","",("Lisa [patient], the mother, came along. She was born on [patient].","evaluate #30"));
			Assert.AreEqual("Lisa [patient], the mother, came along. She was born on [patient].",documentDraft.Main!.Text);
			Assert.AreEqual(2,documentDraft.GetChecks().Count(x => x.What=="[patient]"));
			StringAssert.Contains(documentDraft.GetUseProblem(),"[patient]");
			documentDraft.SetMain("Lisa Placeholder, the mother, came along.");
			Assert.AreEqual("",documentDraft.GetUseProblem());
		}

		///<summary>The API's redaction leaves exactly these alone; a word added or spelled otherwise here must be changed there first.</summary>
		[TestMethod]
		public void TheProgramWritesFourWordsInBrackets_AndNoOther() {
			CollectionAssert.AreEqual(new[] { "[patient name]","[doctor]","[practice]","[practice phone]" },DocumentNames.Tokens.ToList());
			foreach(DocumentKind documentKind in Enum.GetValues<DocumentKind>()) {
				using DictationRig rig=new DictationRig();
				DocumentDraft documentDraft=DocumentKit.Write(rig,documentKind);
				documentDraft.Write("shorter, and call Jane Sample by name");
				foreach(string source in rig.Fake.ListJobs.Select(x => x.Transcript).Where(x => x!=null).Append(documentDraft.TextSources)!) {
					List<string> listInBrackets=Regex.Matches(source,@"\[[^\]]*\]").Select(x => x.Value).Distinct().ToList();
					CollectionAssert.IsSubsetOf(listInBrackets,DocumentNames.Tokens.ToList(),string.Join(" ",listInBrackets));
					Assert.IsTrue(listInBrackets.Count==4,string.Join(" ",listInBrackets));
				}
			}
			//A blank of the chart's own is not taken for one of them and filled in.
			DocumentRequestText documentRequestText=DocumentRequestText.Build(DocumentKind.ReferralLetter,new[] { new DocumentSource(DocumentSource.HeadingNotes,"Note","Group note",
				"Seen before by [doctor] on [date].") });
			StringAssert.Contains(documentRequestText.Text,"- Seen before by (doctor) on [date].");
		}

		[TestMethod]
		public void AnyWordInBrackets_StopsTheText() {
			using DictationRig rig=new DictationRig();
			foreach(string blank in new[] { "[date]","[doctors]","[birth date]","[phone]","[ ]","[patient nam" }) {
				DocumentDraft documentDraft=Write(rig,DocumentKind.ReferralLetter,"","",("The X-ray was taken on "+blank+" and shows decay.","Deep distal decay close to the pulp"));
				Assert.AreNotEqual("",documentDraft.GetUseProblem(),blank);
				Assert.IsTrue(documentDraft.GetChecks().Count>0,blank+" is shown");
				documentDraft.SetMain(documentDraft.Main!.Text.Replace(blank,"December 8",StringComparison.Ordinal));
				Assert.AreEqual("",documentDraft.GetUseProblem(),blank);
			}
		}

		[TestMethod]
		public void WriteAgain_SendsNoNameThatTheProgramFilledIn() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=Write(rig,DocumentKind.ReferralLetter,"","",("Seen by [doctor] of [practice], telephone [practice phone].","evaluate #30"));
			StringAssert.Contains(documentDraft.Main!.Text,"Robin Specimen, DMD of Example Dental, telephone (555)555-0142");
			documentDraft.Write("shorter");
			string source=rig.Fake.ListJobs[1].Transcript!;
			StringAssert.Contains(source,"Seen by [doctor] of [practice], telephone [practice phone].");
			foreach(string name in new[] { "Robin","Specimen","Example Dental","555-0142" }) {
				Assert.IsFalse(source.Contains(name,StringComparison.OrdinalIgnoreCase),name+" is sent");
			}
		}

		[TestMethod]
		public void ALettersEnd_IsTakenOffOnlyWhenItIsASignature() {
			string Read(params string[] arrayParagraphs) {
				DocumentRequestText documentRequestText=DocumentRequestText.Build(DocumentKind.ReferralLetter,DocumentKit.GetSources(DocumentKind.ReferralLetter).Items);
				JsonNode jsonNode=DocumentKit.Document(Array.Empty<string>(),arrayParagraphs.Select(x => DraftKit.Sentence(documentRequestText.Text,x)).ToArray());
				return DocumentDraftReader.Read(new SpeechDraft { Kind="Document",Content=JsonSerializer.SerializeToElement(jsonNode),Model="example-model" },DocumentKind.ReferralLetter,
					documentRequestText,DocumentKit.GetNames(DocumentKind.ReferralLetter),false).Main.Text;
			}
			const string body="The tooth aches at night.";
			foreach(string end in new[] { "Thank you, and please send us your report when the tooth is finished.","Thank you, we would like to see the X-ray.",
				"Kind regards to your team, who saw her so quickly.","Sincerely hoping that the tooth can be saved, we wait for your report." })
			{
				Assert.AreEqual(body+"\r\n\r\n"+end,Read(body,end));
				Assert.AreEqual(body+"\r\n\r\n"+end,Read(body,end,"Sincerely,","[doctor]"));
			}
			foreach(string end in new[] { "Sincerely,","Thank you,\n[doctor]","Kind regards,\n[doctor]\n[practice]\n[practice phone]","Thank you, Robin Specimen, DMD","Respectfully,\nThe team at [practice]",
				"Best regards, Dr. M. Placeholder","Yours truly,\nTreating Dentist" })
			{
				Assert.AreEqual(body,Read(body,end),end);
			}
			Assert.AreEqual(body,Read("Dear Dr. Placeholder,",body,"Sincerely,"));
			Assert.AreEqual("Hello, the tooth aches again\r\n\r\n"+body,Read("Hello, the tooth aches again",body));
		}
		#endregion Names and blanks

		#region Medicines, doses and times
		[TestMethod]
		public void Aftercare_EveryMedicineDoseAndTime_IsConfirmedOneByOne_WhateverTheNotesSay() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=Write(rig,DocumentKind.VisitSummary,"Take ibuprofen 400 mg every 6 hours for 3 days. Bite on the gauze for 30 to 45 minutes.","",
				("Tooth 17 was taken out.","Tooth 17 not restorable"));
			CollectionAssert.AreEqual(new[] { "ibuprofen","400 mg","every 6 hours","3 days" },GetMedicines(documentDraft));
			documentDraft.TickAftercare(true);
			Assert.AreNotEqual("",documentDraft.GetUseProblem());
		}

		[TestMethod]
		public void TheSummary_AMedicineIsUnmarked_OnlyWhereTheSamePhraseStandsInANote() {
			using DictationRig rig=new DictationRig();
			const string note="December 8, 2026, the visit's note:\r\nAllergic to penicillin. Told to take ibuprofen 400 mg every 6 hours. Amoxicillin 500 mg three times a day for 7 days given.\r\n"
				+"Allergies:\r\nCodeine\r\nTylenol 3";
			List<string> Find(string text) {
				return GetMedicines(Write(rig,DocumentKind.VisitSummary,"",note,(text,"Tooth 17 not restorable")));
			}
			Assert.AreEqual("",string.Join("|",Find("Take ibuprofen 400 mg every 6 hours.")));
			Assert.AreEqual("",string.Join("|",Find("Take ibuprofen four hundred milligrams every six hours.")));
			Assert.AreEqual("",string.Join("|",Find("Take amoxicillin 500 mg 3 times a day for 7 days.")));
			Assert.AreEqual("ibuprofen|400 mg|every 4 hours",string.Join("|",Find("Take ibuprofen 400 mg every 4 hours.")),"another frequency");
			Assert.AreEqual("ibuprofen|500 mg",string.Join("|",Find("Take ibuprofen 500 mg.")),"another medicine's dose");
			Assert.AreEqual("ibuprofen|eight hundred milligrams",string.Join("|",Find("Take ibuprofen, eight hundred milligrams.")));
			Assert.AreEqual("one (1) tablet|every 6 hours",string.Join("|",Find("Take one (1) tablet every 6 hours.")),"of what?");
			Assert.AreEqual("ibuprofen|400 mg",string.Join("|",Find("Do not take ibuprofen 400 mg.")),"the notes say to take it");
			Assert.AreEqual("penicillin",string.Join("|",Find("Take your penicillin.")),"an allergy");
			Assert.AreEqual("codeine",string.Join("|",Find("Take your codeine.")),"in a list of allergies");
			Assert.AreEqual("tylenol",string.Join("|",Find("Take your tylenol.")),"in a list of allergies");
		}

		[TestMethod]
		public void ATextWithAMedicine_IsNotKeptForOtherPatients() {
			using DictationRig rig=new DictationRig();
			foreach(string text in new[] { "Take ibuprofen if it hurts.","Take 400 mg if it hurts.","Take two tablets if it hurts.","Take it every 6 hours.","Take your medicine for 7 days." }) {
				DocumentDraft documentDraft=Write(rig,DocumentKind.VisitSummary,text,"",("Tooth 17 was taken out.","Tooth 17 not restorable"));
				documentDraft.TickAftercare(true);
				while(documentDraft.GetChecks().FirstOrDefault(x => x.IsDrug) is DocumentCheck documentCheck) {
					documentDraft.Confirm(documentCheck);
				}
				Assert.AreEqual("",documentDraft.GetUseProblem(),"for this patient it was confirmed");
				Assert.AreNotEqual("",documentDraft.GetKeepProblem(new[] { DocumentKit.CodeExtraction }),text);
			}
			DocumentDraft documentDraftFine=Write(rig,DocumentKind.VisitSummary,"Rinse with warm salt water 3 times a day. Take it easy for 2 days.","",("Tooth 17 was taken out.","Tooth 17 not restorable"));
			documentDraftFine.TickAftercare(true);
			Assert.AreEqual("",documentDraftFine.GetKeepProblem(new[] { DocumentKit.CodeExtraction }));
		}

		[TestMethod]
		public void AConfirmation_IsForItsOwnPlace() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=Write(rig,DocumentKind.VisitSummary,"Take acetaminophen 800 mg.","",("Take ibuprofen 800 mg.","Tooth 17 not restorable"));
			foreach(DocumentCheck documentCheck in documentDraft.GetChecks().Where(x => x.IsInAftercare).ToList()) {
				documentDraft.Confirm(documentCheck);
			}
			Assert.AreEqual("ibuprofen|800 mg",string.Join("|",GetMedicines(documentDraft)),"what was confirmed in the aftercare says nothing of the summary");
			documentDraft.SetAftercare("Take aspirin 800 mg.");
			Assert.AreEqual(2,documentDraft.GetChecks().Count(x => x.IsDrug && x.IsInAftercare),"800 mg of another medicine");
		}
		#endregion Medicines, doses and times

		#region Marks
		[TestMethod]
		public void AnEdit_LeavesTheMarksOfTheOtherSentences_AndANotFoundOneItsOwn() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=Write(rig,DocumentKind.ReferralLetter,"","",("The tooth was hit in a fall. It is loose now. The patient wants it kept.",""));
			List<DocumentCheck> listChecks=documentDraft.GetChecks();
			CollectionAssert.AreEqual(new[] { "The tooth was hit in a fall.","It is loose now.","The patient wants it kept." },listChecks.Select(x => x.What).ToList());
			documentDraft.SetMain(documentDraft.Main!.Text.Replace("fall.","fall!",StringComparison.Ordinal));
			Assert.AreEqual(3,documentDraft.GetChecks().Count,"one keystroke checks nothing");
			documentDraft.SetMain("The front tooth was hit in a fall! The molar is firm and painless. The patient wants it kept.");
			CollectionAssert.AreEqual(new[] { "The tooth was hit in a fall.","The patient wants it kept." },documentDraft.GetChecks().Select(x => x.What).ToList(),"one is written anew");
			documentDraft.SetMain("The patient wants it kept.");
			CollectionAssert.AreEqual(new[] { "The patient wants it kept." },documentDraft.GetChecks().Select(x => x.What).ToList(),"what is gone needs no check");
			documentDraft.SetMain("");
			documentDraft.SetMain("We thank you. The patient wants it kept.");
			Assert.AreEqual(1,documentDraft.GetChecks().Count,"cut and put in again");
		}

		///<summary>However a text is changed, each sentence nobody touched keeps its own words and its mark.</summary>
		[TestMethod]
		public void AnyEdit_LeavesTheSentencesItDidNotTouch() {
			Random random=new Random(20261222);
			string[] arrayWords="the tooth was not loose and we took it out again The A crown".Split(' ');
			string MakeSentence(int index) {
				return "S"+index+" "+string.Join(" ",Enumerable.Range(0,random.Next(1,7)).Select(x => arrayWords[random.Next(arrayWords.Length)]))+".";
			}
			for(int round=0;round<400;round++) {
				List<string> listSentences=Enumerable.Range(0,random.Next(1,8)).Select(MakeSentence).ToList();
				List<DictationDraftSpan> listSpans=new List<DictationDraftSpan>();
				string text="";
				foreach(string sentence in listSentences) {
					text+=text=="" ? "" : random.Next(3)==0 ? "\r\n\r\n" : " ";
					listSpans.Add(new DictationDraftSpan(text.Length,sentence.Length,sentence,Array.Empty<DictationQuote>(),DictationMark.NotFound));
					text+=sentence;
				}
				foreach(bool isUntilConfirmed in new[] { false,true }) {
					DictationDraftText dictationDraftText=new DictationDraftText(text,listSpans.Select(x => new DictationDraftSpan(x.Start,x.Length,x.What,x.Quotes,x.Mark)).ToList(),
						Array.Empty<string>(),isUntilConfirmed);
					//Some sentences changed or taken out, some put in, all in one edit.
					List<string> listNew=new List<string>();
					HashSet<string> hashSetLeft=new HashSet<string>();
					foreach(string sentence in listSentences) {
						int what=random.Next(6);
						if(what==0) {
							continue;
						}
						if(what==1) {
							listNew.Add("New "+random.Next(1000)+" words.");
						}
						listNew.Add(what==2 ? "X"+sentence.Replace(" ","  ",StringComparison.Ordinal) : sentence);
						if(what!=2) {
							hashSetLeft.Add(sentence);
						}
					}
					string textNew=string.Join(" ",listNew);
					dictationDraftText.Edit(textNew);
					Assert.AreEqual(textNew,dictationDraftText.Text);
					foreach(DictationDraftSpan dictationDraftSpan in dictationDraftText.Spans) {
						Assert.IsTrue(dictationDraftSpan.Start>=0 && dictationDraftSpan.Length>=0 && dictationDraftSpan.Start+dictationDraftSpan.Length<=textNew.Length);
						if(hashSetLeft.Contains(dictationDraftSpan.What)) {
							Assert.AreEqual(dictationDraftSpan.What,textNew.Substring(dictationDraftSpan.Start,dictationDraftSpan.Length),"round "+round+": "+text+" -> "+textNew);
							Assert.IsTrue(dictationDraftSpan.IsMarked,"round "+round+": "+dictationDraftSpan.What+" in "+text+" -> "+textNew);
						}
					}
				}
			}
		}

		[TestMethod]
		public void ANotFoundSentence_IsConfirmedByItself() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=Write(rig,DocumentKind.ReferralLetter,"","",("The tooth was hit in a fall. It is loose now.",""));
			Assert.AreEqual(DocumentDraftTexts.GetAskOnUse(2),documentDraft.TakeAskOnUse());
			documentDraft.Confirm(documentDraft.GetChecks()[1]);
			Assert.AreEqual("The tooth was hit in a fall.",documentDraft.GetChecks().Single().What);
			documentDraft.SetMain("Seen today. "+documentDraft.Main!.Text);
			Assert.AreEqual("The tooth was hit in a fall.",documentDraft.GetChecks().Single().What,"it stays confirmed");
		}

		[TestMethod]
		public void ABlankFilledIn_LeavesItsSentenceNotFound() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=Write(rig,DocumentKind.ReferralLetter,"","",("The tooth was hit on [date] in a fall.",""));
			documentDraft.SetMain("The tooth was hit on December 1 in a fall.");
			Assert.AreEqual("",documentDraft.GetUseProblem());
			Assert.AreEqual(DocumentDraftTexts.NotFound,documentDraft.GetChecks().Single().Why);
		}

		[TestMethod]
		public void ADraftsMarks_OutliveItsWindow() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			drafts.Show(DictationView.Summary);
			int count=drafts.GetChecks().Count(x => x.Span!=null);
			Assert.IsTrue(count>0);
			//Changed at both ends: what lies between was not.
			string text="Seen today. "+drafts.Text+" Done.";
			drafts.SetText("Seen today. "+drafts.Text);
			drafts.SetText(text);
			Assert.AreEqual(count,drafts.GetChecks().Count(x => x.Span!=null));
			DictationDraftsKept dictationDraftsKept=drafts.GetKept();
			long jobNum=flow.Job!.JobNum;
			flow.Dispose();
			DictationJobFlow flowAgain=rig.MakeFlow(speechSetup:SpeechSetup.ForTests(rig.MakeFolder(),areDraftsOn:true));
			drafts=DraftKit.MakeDrafts(rig,flowAgain,actionOptions:x => x.FuncTakeKept=() => dictationDraftsKept);
			flowAgain.OpenJob(jobNum);
			Assert.AreEqual(text,drafts.Text);
			List<DictationCheck> listChecks=drafts.GetChecks().Where(x => x.Span!=null).ToList();
			Assert.AreEqual(count,listChecks.Count,"the next window has them too");
			Assert.AreEqual(listChecks[0].What,text.Substring(listChecks[0].Span!.Start,listChecks[0].Span!.Length));
			flowAgain.Dispose();
		}
		#endregion Marks

		#region The API's part
		[TestMethod]
		public void WithoutTheFeatureAftercare_NoSummaryIsWritten() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Open(rig,DocumentKind.VisitSummary,x => x.HasAftercare=false);
			documentDraft.Open();
			StringAssert.Contains(documentDraft.GetWriteProblem(),"newer OpenPMS API");
			documentDraft.Write();
			Assert.AreEqual(0,rig.Fake.ListJobs.Count,"an older API writes aftercare into the text, unmarked");
		}

		///<summary>The API has the text, and its answer did not come: the job is found by its document's number, now or after a restart, and thrown away.</summary>
		[TestMethod]
		public void AJobWhoseCreationGotNoAnswer_IsFoundAndThrownAway() {
			using DictationHostRig hostRig=new DictationHostRig();
			hostRig.Setup=SpeechSetup.ForTests(hostRig.Rig.MakeFolder(),areDraftsOn:true,hasAftercare:true);
			hostRig.Host.Start();
			DocumentDraft Ask() {
				DocumentDraftOptions documentDraftOptions=hostRig.Host.MakeDocumentOptions(DocumentKind.ClaimNarrative,DictationRig.PatNum)!;
				documentDraftOptions.FuncReadSources=x => DocumentKit.GetSources(DocumentKind.ClaimNarrative);
				documentDraftOptions.Place=new SpeechPlace { Window="FormClaimEdit",Field="ClaimNote",Keys=JsonSerializer.SerializeToElement(new Dictionary<string,long> { { "ClaimNum",12 } }) };
				DocumentDraft documentDraft=new DocumentDraft(documentDraftOptions);
				documentDraft.Open();
				documentDraft.Write();
				return documentDraft;
			}
			FakeSpeechApi fakeSpeechApi=hostRig.Rig.Fake;
			fakeSpeechApi.CountCreateAnswersLost=2;
			Assert.AreEqual(DocumentDraftState.Choosing,Ask().State);
			Assert.AreEqual("Discarded",fakeSpeechApi.ListJobs.Single().State,"at once, when the API answers again");
			Assert.AreEqual(12L,fakeSpeechApi.ListJobs.Single().Place.Keys!.Value.GetProperty("ClaimNum").GetInt64());
			fakeSpeechApi.CountCreateAnswersLost=2;
			fakeSpeechApi.HashSetDown.Add("list");
			Ask();
			Assert.AreEqual("Ready",fakeSpeechApi.ListJobs[1].State);
			fakeSpeechApi.HashSetDown.Clear();
			long jobNumOther=fakeSpeechApi.Add(DictationRig.UserNum,"Ready",x => x.Kind="Document").JobNum;
			hostRig.Host.Tick();
			Assert.AreEqual("Discarded",fakeSpeechApi.ListJobs[1].State,"each minute");
			Assert.AreEqual("Ready",fakeSpeechApi.Get(jobNumOther).State,"another window's, or another computer's, is not touched");
			//One the API never had is looked for a while, and then no longer.
			fakeSpeechApi.HashSetDown.Add("create");
			Ask();
			DictationOutbox dictationOutbox=hostRig.Rig.MakeOutbox();
			Assert.IsTrue(dictationOutbox.HasToSend);
			Assert.IsFalse(hostRig.Rig.GetOutboxFiles().Any(x => System.IO.File.ReadAllText(x).Contains("cusp",StringComparison.Ordinal)),"no text on the disk");
			hostRig.Rig.Clock.Advance(DictationOutbox.DocumentLookedFor);
			Assert.AreEqual(0,dictationOutbox.SendAccepts(hostRig.Rig.Client));
			Assert.IsFalse(dictationOutbox.HasToSend);
		}

		///<summary>The window's day belongs to it: another day's summary is another window, and the job of a day chosen in the window is not the appointment's.</summary>
		[TestMethod]
		public void ASummary_IsOfItsOwnDay() {
			using DictationRig rig=new DictationRig();
			DateTime dateBefore=new DateTime(2026,6,16);
			DocumentDraft documentDraft=DocumentKit.Open(rig,DocumentKind.VisitSummary,x => {
				x.DateVisit=DocumentKit.DateVisit;
				x.AptNum=77;
			});
			documentDraft.Open();
			Assert.IsTrue(documentDraft.IsOfVisit(DocumentKit.DateVisit) && documentDraft.IsOfVisit(default),"the last visit");
			Assert.IsFalse(documentDraft.IsOfVisit(dateBefore));
			documentDraft.SetVisit(dateBefore);
			Assert.IsTrue(documentDraft.IsOfVisit(dateBefore));
			Assert.IsFalse(documentDraft.IsOfVisit(DocumentKit.DateVisit) || documentDraft.IsOfVisit(default));
			documentDraft.Write();
			Assert.IsNull(rig.Fake.ListJobs.Single().AptNum);
			documentDraft.Close();
		}

		///<summary>What is sent by itself is said where it is chosen and where drafts are turned on.</summary>
		[TestMethod]
		public void ShowFirst_IsToldWhereDraftsAreTurnedOn() {
			Assert.IsFalse(DictationDraftTexts.SettingDescription.Contains("nothing is sent until a user asks",StringComparison.Ordinal));
			foreach(string text in new[] { DictationDraftTexts.SettingDescription,DictationDraftTexts.AskTurnOn }) {
				StringAssert.Contains(text,"Show first");
				StringAssert.Contains(text,"by itself as soon as it is ready");
			}
		}
		#endregion The API's part
	}
}
