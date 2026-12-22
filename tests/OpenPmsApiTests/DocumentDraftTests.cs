// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, sections 2, 4 and 5): documents drafted from the chart, without a window, over the fake API: what
// is sent and what never is, placeholders, hostile drafts, Write Again, how every job ends, aftercare's tick, drugs and doses, the practice's own
// aftercare, and the room in a claim's note for every electronic format and claim form the program has. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using Claim=OpenPmsDentalBusiness.Claim;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DocumentDraftTests {
		private static SpeechDraft Draft(JsonNode jsonNode) {
			return new SpeechDraft { Kind="Document",Content=JsonSerializer.SerializeToElement(jsonNode),Model="example-model" };
		}

		private static DocumentRequestText Request(DocumentKind documentKind,string change="",string textBefore="") {
			return DocumentRequestText.Build(documentKind,DocumentKit.GetSources(documentKind).Items,change,textBefore);
		}

		private static DocumentDraftTextParts Read(DocumentKind documentKind,Func<string,JsonNode> funcAnswer,bool isAftercareAsked=true) {
			DocumentRequestText documentRequestText=Request(documentKind);
			return DocumentDraftReader.Read(Draft(funcAnswer(documentRequestText.Text)),documentKind,documentRequestText,DocumentKit.GetNames(documentKind),isAftercareAsked);
		}

		private static List<string> GetStates(DictationRig rig) {
			return rig.Fake.ListJobs.Select(x => x.State+(x.AcceptedDraftKind==null ? "" : " "+x.AcceptedDraftKind)).ToList();
		}

		#region What is sent
		[TestMethod]
		public void TheText_HasEachTickedSourceUnderItsHeading_InTheSameOrder() {
			DocumentSources documentSources=DocumentKit.GetSources(DocumentKind.VisitSummary);
			string text=DocumentRequestText.Build(DocumentKind.VisitSummary,documentSources.Items.Reverse()).Text;
			int indexBefore=-1;
			foreach(string heading in new[] { "Patient: [patient name]","Completed at the visit","Notes","Planned treatment","Next appointment" }) {
				int index=text.IndexOf(heading,StringComparison.Ordinal);
				Assert.IsTrue(index>indexBefore,heading);
				indexBefore=index;
			}
			Assert.AreEqual(1,text.Split("Completed at the visit").Length-1,"a heading once");
			StringAssert.Contains(text,"Treating provider: [doctor]\r\nPractice: [practice], telephone [practice phone]");
			documentSources.Items[1].IsTicked=false;
			text=DocumentRequestText.Build(DocumentKind.VisitSummary,documentSources.Items).Text;
			Assert.IsFalse(text.Contains("December 8, 2026: D7140",StringComparison.Ordinal));
			StringAssert.Contains(Request(DocumentKind.ReferralLetter).Text,"prints the address, the date, the greeting and the signature");
		}

		[TestMethod]
		public void WriteAgain_SendsTheLineAndTheDraftBefore_WithoutTheNames_AndNothingRestsOnThem() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.ClaimNarrative);
			StringAssert.Contains(documentDraft.Main!.Text,"Jane Sample came in");
			documentDraft.SetMain(documentDraft.Main.Text+" Mrs. Sample agreed.");
			documentDraft.Write("shorter,\r\n for Jane");
			string source=rig.Fake.Get(rig.Fake.ListJobs[1].JobNum).Transcript!;
			StringAssert.Contains(source,"not from the chart)\r\nshorter, for [patient]\r\n");
			StringAssert.Contains(source,"[patient name] came in");
			StringAssert.Contains(source,"Mrs. [patient] agreed.");
			AssertNoNames(source);
			StringAssert.StartsWith(documentDraft.Main.Text,"Jane Sample's tooth 14");
			//The words quoted are only in the line that was typed: the paragraph rests on nothing.
			DocumentRequestText documentRequestText=Request(DocumentKind.ClaimNarrative,"say that the tooth was sensitive for a year");
			DocumentDraftTextParts parts=DocumentDraftReader.Read(Draft(DocumentKit.Document(Array.Empty<string>(),DraftKit.Sentence(documentRequestText.Text,
				"It was sensitive for a year.","sensitive for a year"))),DocumentKind.ClaimNarrative,documentRequestText,DocumentKit.GetNames(DocumentKind.ClaimNarrative),false);
			Assert.AreEqual(DictationMark.NotFound,parts.Main.Spans[0].Mark);
		}

		private static void AssertNoNames(string text) {
			foreach(string name in new[] { "Jane","Sample","Robin","Specimen","Example Dental","555-0142" }) {
				Assert.IsFalse(text.Contains(name,StringComparison.OrdinalIgnoreCase),name+" is in what is sent");
			}
		}

		[TestMethod]
		public void TheRequests_NameNobody_AndNoLogLineHoldsAText() {
			foreach(DocumentKind documentKind in new[] { DocumentKind.ClaimNarrative,DocumentKind.ReferralLetter,DocumentKind.VisitSummary }) {
				using DictationRig rig=new DictationRig();
				DocumentDraft documentDraft=DocumentKit.Write(rig,documentKind,x => x.AptNum=77);
				List<string> listBodies=rig.Server.GetRequests().Where(x => x.PathAndQuery.Contains("/speech/",StringComparison.Ordinal)).Select(x => x.Body).ToList();
				Assert.IsTrue(listBodies.Count>=2);
				listBodies.ForEach(AssertNoNames);
				JsonObject jsonObject=JsonNode.Parse(rig.Fake.ListDraftBodies.Single())!.AsObject();
				Assert.AreEqual("Document",(string?)jsonObject["Kind"]);
				CollectionAssert.AreEquivalent(documentKind==DocumentKind.VisitSummary ? new[] { "ToothNumbering","DocumentType","Aftercare" }
					: new[] { "ToothNumbering","DocumentType" },jsonObject["Context"]!.AsObject().Where(x => x.Value!=null).Select(x => x.Key).ToArray());
				Assert.AreEqual(77L,rig.Fake.ListJobs[0].AptNum);
				rig.Fake.DraftRefusal=(422,"draft_unusable");
				documentDraft.Write("shorter");
				documentDraft.Close();
				string log=string.Join("\n",rig.ListLog)+string.Join("\n",Directory.GetFiles(rig.FolderLog,"*",SearchOption.AllDirectories).Select(File.ReadAllText));
				foreach(string word in new[] { "cusp","aches","Extracted","gauze","shorter","Jane" }) {
					Assert.IsFalse(log.Contains(word,StringComparison.OrdinalIgnoreCase),word+" is in the log");
				}
			}
		}

		[TestMethod]
		public void Aftercare_IsAskedForOnlyWhereItBelongs() {
			(bool? asked,DocumentDraft draft) Run(Action<DocumentDraftOptions>? actionOptions=null,DocumentSources? documentSources=null) {
				using DictationRig rig=new DictationRig();
				DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.VisitSummary,actionOptions,documentSources);
				return ((bool?)JsonNode.Parse(rig.Fake.ListDraftBodies.Single())!["Context"]!["Aftercare"],documentDraft);
			}
			Assert.AreEqual(true,Run().asked);
			Assert.IsNotNull(Run().draft.Aftercare);
			DocumentSources documentSources=DocumentKit.GetSources(DocumentKind.VisitSummary);
			documentSources.Codes=documentSources.Codes.Where(x => x.IsDiagnostic).ToList();
			Assert.IsNull(Run(null,documentSources).asked,"an exam needs none");
		}

		[TestMethod]
		public void NothingTicked_NothingThere_OrTooLong_SaysSo_AndSendsNothing() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Open(rig,DocumentKind.ClaimNarrative);
			Assert.AreEqual(DocumentDraftTexts.Reading,documentDraft.GetWriteProblem());
			documentDraft.Open();
			for(int i=0;i<documentDraft.Sources.Count;i++) {
				documentDraft.Tick(i,false);
			}
			Assert.AreEqual(DocumentDraftTexts.NothingTicked,documentDraft.GetWriteProblem());
			DocumentSources documentSources=new DocumentSources { Items=new[] { new DocumentSource(DocumentSource.HeadingNotes,"A long note","Group note",new string('a',70000)),
				new DocumentSource(DocumentSource.HeadingNotes,"Another","Group note",new string('b',40000)) } };
			documentDraft=DocumentKit.Open(rig,DocumentKind.ClaimNarrative,null,documentSources);
			documentDraft.Open();
			StringAssert.Contains(documentDraft.GetWriteProblem(),"characters too long to write from. Untick something; the longest is \"A long note\"");
			documentDraft.Write();
			Assert.AreEqual(DocumentDraftState.Choosing,documentDraft.State);
			documentDraft.Tick(0,false);
			Assert.AreEqual("",documentDraft.GetWriteProblem());
			documentDraft=DocumentKit.Open(rig,DocumentKind.VisitSummary,x => x.FuncReadVisits=() => new List<DateTime>(),new DocumentSources());
			documentDraft.Open();
			Assert.AreEqual(DocumentDraftTexts.NothingCompleted,documentDraft.GetWriteProblem());
			documentDraft=DocumentKit.Open(rig,DocumentKind.ClaimNarrative,null,new DocumentSources());
			documentDraft.Open();
			Assert.AreEqual(DocumentDraftTexts.NothingToWriteFrom,documentDraft.GetWriteProblem());
			documentDraft=DocumentKit.Open(rig,DocumentKind.ClaimNarrative,x => x.FuncReadSources=y => throw new InvalidOperationException("a value of the database"));
			documentDraft.Open();
			Assert.AreEqual(DocumentDraftTexts.ReadFailed,documentDraft.GetWriteProblem());
			Assert.AreEqual(0,rig.Fake.ListJobs.Count);
			Assert.IsFalse(string.Join("",rig.ListLog).Contains("a value",StringComparison.Ordinal));
		}
		#endregion What is sent

		#region Reading a draft
		[TestMethod]
		public void Placeholders_AreFilledAfterTheDraftCameBack_AndOneLeftStopsTheText() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.ReferralLetter);
			StringAssert.StartsWith(documentDraft.Main!.Text,"Thank you for seeing Jane Sample about tooth 30.","the letter prints its own greeting");
			StringAssert.EndsWith(documentDraft.Main.Text,"Please call us at (555)555-0142 with any question.","and its own signature");
			Assert.AreEqual("",documentDraft.GetUseProblem());
			DocumentSources documentSources=DocumentKit.GetSources(DocumentKind.ReferralLetter);
			documentSources.Names.PracticePhone="";
			documentDraft=DocumentKit.Write(rig,DocumentKind.ReferralLetter,null,documentSources);
			Assert.AreEqual(DocumentDraftTexts.GetBlankLeft("[practice phone]"),documentDraft.GetUseProblem());
			Assert.AreEqual(DocumentDraftTexts.Blank,documentDraft.GetChecks().Single(x => x.Length>0).Why);
			documentDraft.SetMain(documentDraft.Main!.Text.Replace("[practice phone]","555-0142",StringComparison.Ordinal));
			Assert.AreEqual("",documentDraft.GetUseProblem());
			Assert.AreEqual(0,documentDraft.GetChecks().Count);
		}

		[TestMethod]
		public void ASentence_ShowsTheWordsItsParagraphRestsOn_AndOneOfNoneIsMarked() {
			DocumentDraftTextParts parts=Read(DocumentKind.ClaimNarrative,x => DocumentKit.Answer(new SpeechDraftRequest { Kind="Document",
				Context=new SpeechDraftContext { DocumentType="ClaimNarrative" } },x),false);
			string source=Request(DocumentKind.ClaimNarrative).Text;
			DictationDraftSpan dictationDraftSpan=parts.Main.FindAt(3)!;
			CollectionAssert.AreEqual(new[] { "painful on biting for 2 weeks","mesiolingual cusp broke off to the gum line","recurrent decay under it" },
				dictationDraftSpan.Quotes.Select(x => source.Substring(x.Start,x.Length)).ToList());
			CollectionAssert.AreEqual(new[] { DictationMark.None,DictationMark.None,DictationMark.None,DictationMark.NotFound },parts.Main.Spans.Select(x => x.Mark).ToList());
			Assert.AreEqual("When was the old filling placed?",parts.Main.Questions.Single());
		}

		[TestMethod]
		public void HostileDrafts_AreRefusedWhole_OrMadeHarmless() {
			void Refused(Func<string,JsonNode> funcAnswer,string because) {
				InvalidDataException ex=Assert.ThrowsExactly<InvalidDataException>(() => Read(DocumentKind.VisitSummary,funcAnswer),because);
				Assert.IsFalse(ex.Message.Contains("secret",StringComparison.Ordinal),"no word of a draft in a message");
			}
			Refused(x => new JsonArray("secret"),"no object");
			Refused(x => new JsonObject { ["Paragraphs"]="secret" },"no list");
			Refused(x => DocumentKit.Document(Array.Empty<string>()),"nothing in it");
			Refused(x => DocumentKit.Document(Array.Empty<string>(),DraftKit.Sentence(x,new string('a',DictationDraftReader.MaxText+1))),"a paragraph too long");
			Refused(x => DocumentKit.Document(Array.Empty<string>(),Enumerable.Repeat(0,DictationDraftReader.MaxItems+1).Select(y => DraftKit.Sentence(x,"secret")).ToArray()),"too many");
			Refused(x => DocumentKit.Document(Array.Empty<string>(),DocumentKit.Aftercare("Rinse.")),"aftercare alone is no summary");
			DocumentDraftTextParts parts=Read(DocumentKind.VisitSummary,x => {
				JsonObject jsonObject=DraftKit.Sentence(x,"<b>All</b>\u0007 [nameF] is\u0000 well.\nHe said \"yes\".","Extracted under local anesthetic");
				jsonObject["Quotes"]![0]!["Offset"]=3;//not where it says
				return DocumentKit.Document(new[] { "a\u0007\r\nb" },jsonObject);
			});
			Assert.AreEqual("<b>All</b> [nameF] is well.\r\nHe said \"yes\".",parts.Main.Text,"markup and fields are text");
			Assert.IsTrue(parts.Main.Spans.All(x => x.Mark==DictationMark.NotFound));
			Assert.AreEqual((11,"[nameF]"),DocumentNames.GetBlanks(parts.Main.Text).Single());
			Assert.AreEqual("a b",parts.Main.Questions[0]);
			//Aftercare nobody asked for, or in another document, never stands in the text.
			foreach((DocumentKind documentKind,bool isAsked) in new[] { (DocumentKind.VisitSummary,false),(DocumentKind.ReferralLetter,true) }) {
				parts=Read(documentKind,x => DocumentKit.Document(Array.Empty<string>(),DraftKit.Sentence(x,"Fine."),DocumentKit.Aftercare("Take 800 mg of something.")),isAsked);
				Assert.IsNull(parts.Aftercare);
				Assert.AreEqual("Fine.",parts.Main.Text);
				Assert.AreEqual(DocumentDraftTexts.AftercareLeftOut,parts.Main.Questions.Single());
			}
		}
		#endregion Reading a draft

		#region Aftercare
		[TestMethod]
		public void Aftercare_StopsTheSummary_UntilItIsTickedOrTakenOut() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.VisitSummary);
			Assert.IsFalse(documentDraft.Main!.Text.Contains("gauze",StringComparison.Ordinal),"it stands apart");
			Assert.AreEqual(DocumentDraftTexts.AftercareUnticked,documentDraft.GetUseProblem());
			Assert.AreEqual(DocumentDraftTexts.AftercareUnticked,documentDraft.GetKeepProblem(new[] { DocumentKit.CodeExtraction }));
			documentDraft.TickAftercare(true);
			Assert.AreEqual("",documentDraft.GetUseProblem());
			StringAssert.Contains(documentDraft.GetText(),"\r\n\r\nAftercare\r\nBite on the gauze");
			documentDraft.Write();
			Assert.IsFalse(documentDraft.IsAftercareTicked,"a new text is read anew");
			documentDraft.TakeOutAftercare();
			Assert.AreEqual("",documentDraft.GetUseProblem());
			Assert.IsFalse(documentDraft.GetText().Contains("Aftercare",StringComparison.Ordinal));
		}

		[TestMethod]
		public void MedicinesDosesAndTimes_AreTakenOutOrConfirmed_OneByOne() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.VisitSummary);
			documentDraft.TickAftercare(true);
			Assert.AreEqual(0,documentDraft.GetChecks().Count(x => x.IsDrug),"ibuprofen 400 mg is in the notes, and nothing of a medicine in the aftercare");
			documentDraft.SetAftercare(documentDraft.Aftercare!.Text+" Take Ibuprofen 800 mg and acetaminophen. Zorvolex is for later, or two tablets of moxicillin.");
			CollectionAssert.AreEqual(new[] { "Ibuprofen","800 mg","acetaminophen","Zorvolex","two tablets","moxicillin" },documentDraft.GetChecks().Select(x => x.What).ToList());
			Assert.AreEqual(DocumentDraftTexts.GetDrugsLeft(6),documentDraft.GetUseProblem());
			foreach(DocumentCheck documentCheck in documentDraft.GetChecks()) {
				Assert.IsTrue(documentCheck.IsInAftercare && documentCheck.Why==DocumentDraftTexts.MedicineInAftercare);
				Assert.AreEqual(documentCheck.What,documentDraft.Aftercare.Text.Substring(documentCheck.Start,documentCheck.Length));
			}
			documentDraft.Confirm(documentDraft.GetChecks()[1]);
			Assert.AreEqual(5,documentDraft.GetChecks().Count);
			documentDraft.SetAftercare(documentDraft.Aftercare.Text+" Then ibuprofen 800 mg again.");
			Assert.AreEqual(7,documentDraft.GetChecks().Count,"another place is another question");
			documentDraft.SetAftercare("Rest.");
			Assert.AreEqual("",documentDraft.GetUseProblem());
			documentDraft.SetMain(documentDraft.Main!.Text+" Your amoxicillin is at the pharmacy.");
			Assert.AreEqual("amoxicillin",documentDraft.GetChecks().Single().What,"the summary itself is checked too");
			Assert.IsFalse(documentDraft.GetChecks().Single().IsInAftercare);
		}

		[TestMethod]
		public void AftercareCheck_KnowsDosesAndTimes_AndLeavesTheRestAlone() {
			AftercareCheck aftercareCheck=new AftercareCheck(Array.Empty<string>());
			void Find(string text,string expected) {
				Assert.AreEqual(expected,string.Join("|",aftercareCheck.FindAll(text).Select(x => x.Text)),text);
			}
			Find("Rinse with 0.12% chlorhexidine, 15 ml. Take one to two pills of 500mg.","0.12%|chlorhexidine|15 ml|one to two pills|500mg");
			Find("Take eight hundred milligrams of ibuprofen three times a day.","eight hundred milligrams|ibuprofen|three times a day");
			Find("Take one (1) tablet q6h for 3 days, or ibuprofen 800.","one (1) tablet|q6h|3 days|ibuprofen|800");
			Find("Take half a tablet twice a day. Every 8 hours at most.","half a tablet|twice a day|Every 8 hours");
			Find("Take the antibiotic until it is gone. Use .5 mg at bedtime.","antibiotic|until it is gone|.5 mg|at bedtime");
			Find("Amoxicillin 500 mg t.i.d. \u00D7 7 days.","Amoxicillin|500 mg|t.i.d|7 days");
			Find("Bite on gauze for 30 to 45 minutes. Rinse 3 times a day with warm salt water, brush for 2 minutes, wear the guard at night. "
				+"Call 555-0142. Tooth 14, grade 2. Medicine your physician gave you: go on as before.","");
			Find("Take it easy for 2 days. It can take 2 weeks to heal. The stitches are taken out in 7 days. Take small bites for a week.","");
		}

		[TestMethod]
		public void AHostileText_IsCheckedInATime() {
			AftercareCheck aftercareCheck=new AftercareCheck(Array.Empty<string>());
			foreach(string word in new[] { "1 ","one ","a ","take ","ibuprofen ","1 to ","every ","(1) ","until x ","1-" }) {
				string text=string.Concat(Enumerable.Repeat(word,DictationDraftReader.MaxText/word.Length));
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				aftercareCheck.FindNew(text,text);
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(5),word+": "+stopwatch.Elapsed);
			}
		}

		[TestMethod]
		public void ThePracticesOwnText_IsUsedWordForWord_InPlaceOfTheModels() {
			using DictationRig rig=new DictationRig();
			DocumentSources documentSources=DocumentKit.GetSources(DocumentKind.VisitSummary);
			documentSources.AftercareTexts=new[] { new AftercareText(new[] { DocumentKit.CodeExtraction },"Keep the gauze in for 45 minutes. Take paracetamol 500 mg if you need it.") };
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.VisitSummary,null,documentSources);
			Assert.IsNull((bool?)JsonNode.Parse(rig.Fake.ListDraftBodies.Single())!["Context"]!["Aftercare"],"the model's is not asked for");
			Assert.IsTrue(documentDraft.IsAftercareOwn);
			Assert.AreEqual("Keep the gauze in for 45 minutes. Take paracetamol 500 mg if you need it.",documentDraft.Aftercare!.Text);
			CollectionAssert.AreEqual(new[] { "paracetamol","500 mg" },documentDraft.GetChecks().Select(x => x.What).ToList(),"one kept before medicines were refused is asked about like any other");
			foreach(DocumentCheck documentCheck in documentDraft.GetChecks()) {
				documentDraft.Confirm(documentCheck);
			}
			Assert.AreEqual(DocumentDraftTexts.AftercareUnticked,documentDraft.GetUseProblem(),"still read and ticked");
			documentDraft.SetOwnAftercareWanted(false);
			documentDraft.Write();
			Assert.IsFalse(documentDraft.IsAftercareOwn);
			StringAssert.StartsWith(documentDraft.Aftercare.Text,"Bite on the gauze");
		}

		[TestMethod]
		public void UseThisNextTime_KeepsTheTextForTheCodes_NamesNobody() {
			using DictationRig rig=new DictationRig();
			List<AftercareText> listKept=new List<AftercareText>();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.VisitSummary,x => x.ActionKeepAftercare=y => {
				Assert.IsTrue(rig.IsInBackground);
				listKept.Add(y);
			});
			documentDraft.TickAftercare(true);
			documentDraft.SetAftercare(documentDraft.Aftercare!.Text+" Rest today, Jane.");
			Assert.AreEqual(DocumentDraftTexts.KeepNamesPatient,documentDraft.GetKeepProblem(new[] { DocumentKit.CodeExtraction }));
			documentDraft.SetAftercare("Rest today.\r\nCall [practice phone].");
			Assert.AreEqual(DocumentDraftTexts.Blank+".",documentDraft.GetKeepProblem(new[] { DocumentKit.CodeExtraction }));
			documentDraft.SetAftercare("Rest today.");
			StringAssert.StartsWith(documentDraft.GetKeepProblem(Array.Empty<long>()),"Tick at least one");
			Assert.AreEqual("",documentDraft.GetKeepProblem(new[] { DocumentKit.CodeExtraction }));
			(bool isDone,string text)=(false,"");
			documentDraft.KeepAftercare(new[] { DocumentKit.CodeExtraction },(x,y) => (isDone,text)=(x,y));
			Assert.IsTrue(isDone);
			Assert.AreEqual(DocumentDraftTexts.Kept,text);
			Assert.AreEqual("Rest today.",listKept.Single().Text);
			documentDraft=DocumentKit.Write(rig,DocumentKind.VisitSummary,x => x.ActionKeepAftercare=y => throw new ApplicationException("Only a user with this permission"));
			documentDraft.KeepAftercare(new[] { DocumentKit.CodeExtraction },(x,y) => (isDone,text)=(x,y));
			Assert.IsFalse(isDone);
			Assert.AreEqual("Only a user with this permission",text);
		}

		[TestMethod]
		public void KeptTexts_AreUsedAtAVisitThatHadAllTheirCodes_TheOneForTheMostFirst() {
			AftercareText extraction=new AftercareText(new[] { 12L },"a");
			AftercareText both=new AftercareText(new[] { 13L,12L },"b");
			AftercareText filling=new AftercareText(new[] { 13L },"c");
			CollectionAssert.AreEqual(new[] { both },AftercareTexts.Choose(new[] { extraction,both,filling },new[] { 11L,12L,13L }));
			CollectionAssert.AreEqual(new[] { extraction },AftercareTexts.Choose(new[] { extraction,both,filling },new[] { 11L,12L }));
			CollectionAssert.AreEqual(new[] { extraction,filling },AftercareTexts.Choose(new[] { filling,extraction },new[] { 12L,13L }));
			Assert.AreEqual(0,AftercareTexts.Choose(new[] { both },new[] { 12L }).Count);
			StringAssert.Contains(AftercareTexts.GetProblem(new AftercareText(new[] { 12L },new string('a',ForkSettings.VALUE_LENGTH_MAX))),"too long to keep");
			StringAssert.Contains(AftercareTexts.GetProblem(new AftercareText(new[] { 12L },"Take ibuprofen 400 mg.")),"\"ibuprofen\", \"400 mg\"");
			Assert.IsTrue(AftercareTexts.IsKey("VisitAftercare12"));
			Assert.IsFalse(AftercareTexts.IsKey("VisitAftercareSetup"));
			ForkSettingChange forkSettingChange=new ForkSettingChange("VisitAftercare12",null,"Rest today.");
			Assert.IsFalse(ForkSettings.GetLogText("",new[] { forkSettingChange }).Contains("Rest",StringComparison.Ordinal),"the security log says changed, not the words");
		}
		#endregion Aftercare

		#region Jobs
		[TestMethod]
		public void EveryJobIsClosed_UsedThrownAwayOrLate() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.ClaimNarrative);
			documentDraft.Write("shorter");
			CollectionAssert.AreEqual(new[] { "Discarded","Ready" },GetStates(rig),"the one before goes once the new one is there");
			documentDraft.MarkUsed();
			documentDraft.Close();
			CollectionAssert.AreEqual(new[] { "Discarded","Accepted Document" },GetStates(rig));
			rig.Fake.ListJobs.Clear();
			documentDraft=DocumentKit.Write(rig,DocumentKind.ClaimNarrative);
			documentDraft.Close();
			CollectionAssert.AreEqual(new[] { "Discarded" },GetStates(rig));
			//Nobody waits any more when the answer comes.
			rig.Fake.ListJobs.Clear();
			documentDraft=DocumentKit.Open(rig,DocumentKind.ClaimNarrative);
			documentDraft.Open();
			rig.IsHeld=true;
			documentDraft.Write();
			Assert.AreEqual(DocumentDraftState.Writing,documentDraft.State);
			documentDraft.StopWriting();
			Assert.AreEqual(DocumentDraftState.Choosing,documentDraft.State);
			rig.IsHeld=false;
			rig.RunBackground();
			Assert.IsNull(documentDraft.Main);
			CollectionAssert.AreEqual(new[] { "Discarded" },GetStates(rig));
			rig.Fake.ListJobs.Clear();
			documentDraft=DocumentKit.Open(rig,DocumentKind.ClaimNarrative);
			documentDraft.Open();
			rig.IsHeld=true;
			documentDraft.Write();
			documentDraft.Close();
			rig.IsHeld=false;
			rig.RunBackground();
			CollectionAssert.AreEqual(new[] { "Discarded" },GetStates(rig),"the window closed while it was written");
		}

		[TestMethod]
		public void ARefusal_IsSaidInStaffWords_TheJobIsClosed_AndTheTextBeforeStays() {
			foreach((int status,string code,string words) in new[] { (409,"drafts_off","turned off for the practice"),(503,"drafts_unconfigured","not set up with a language model"),
				(422,"redaction_unsafe","nothing was sent"),(409,"patient_unavailable","could not be read"),(422,"draft_unusable","No usable draft"),
				(422,"draft_rejected","refused this request"),(503,"provider_unavailable","not answering"),(422,"context_too_large","too long"),(422,"something_new","The API's words") })
			{
				using DictationRig rig=new DictationRig();
				DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.ClaimNarrative);
				string text=documentDraft.Main!.Text;
				rig.Fake.DraftRefusal=(status,code);
				documentDraft.Write("shorter");
				StringAssert.Contains(documentDraft.Problem,words,code);
				Assert.AreEqual(DocumentDraftState.Written,documentDraft.State);
				Assert.AreEqual(text,documentDraft.Main.Text);
				CollectionAssert.AreEqual(new[] { "Ready","Discarded" },GetStates(rig),code);
			}
			using DictationRig rigDown=new DictationRig();
			rigDown.Fake.HashSetDown.Add("create");
			DocumentDraft documentDraftDown=DocumentKit.Open(rigDown,DocumentKind.ClaimNarrative);
			documentDraftDown.Open();
			documentDraftDown.Write();
			Assert.AreEqual(DocumentDraftState.Choosing,documentDraftDown.State);
			Assert.AreNotEqual("",documentDraftDown.Problem);
		}

		[TestMethod]
		public void TheOutbox_ClosesAJobLater_WhenTheApiDoesNotAnswer() {
			using DictationRig rig=new DictationRig();
			long jobNumUsed=rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.Kind="Document").JobNum;
			long jobNumDiscarded=rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.Kind="Document").JobNum;
			DictationOutbox dictationOutbox=rig.MakeOutbox();
			dictationOutbox.QueueAccept(jobNumUsed,DocumentDraftReader.KindDocument);
			dictationOutbox.QueueDiscard(jobNumDiscarded);
			rig.Fake.HashSetDown.UnionWith(new[] { "accept","discard" });
			Assert.AreEqual(2,dictationOutbox.SendAccepts(rig.Client));
			rig.Fake.HashSetDown.Clear();
			Assert.AreEqual(0,rig.MakeOutbox().SendAccepts(rig.Client),"after a restart too");
			CollectionAssert.AreEqual(new[] { "Accepted Document","Discarded" },GetStates(rig));
		}

		[TestMethod]
		public void TheHost_OffersDocumentsWithDraftsOn_AndDoesNotCountThemAsDictations() {
			using(DictationHostRig hostRig=new DictationHostRig()) {
				hostRig.Host.Start();
				Assert.IsTrue(hostRig.Host.IsShown);
				Assert.IsFalse(hostRig.Host.AreDocumentsShown,"drafts are off");
			}
			using(DictationHostRig hostRig=new DictationHostRig()) {
				hostRig.Setup=SpeechSetup.ForTests(hostRig.Rig.MakeFolder(),areDraftsOn:true,hasAftercare:true);
				hostRig.Rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.Kind="Document");
				hostRig.Host.Start();
				Assert.IsTrue(hostRig.Host.AreDocumentsShown);
				Assert.AreEqual("",hostRig.Host.VisitSummaryProblem);
				Assert.AreEqual("Dictations",hostRig.Desk.Toolbar,"no dictation waits");
				DocumentDraftOptions documentDraftOptions=hostRig.Host.MakeDocumentOptions(DocumentKind.VisitSummary,DictationRig.PatNum)!;
				Assert.IsTrue(documentDraftOptions.HasAftercare);
				long jobNum=hostRig.Rig.Fake.ListJobs[0].JobNum;
				documentDraftOptions.ActionCloseJob(jobNum,false);
				Assert.AreEqual("Discarded",hostRig.Rig.Fake.Get(jobNum).State);
				hostRig.Host.Stop();
				Assert.IsFalse(hostRig.Host.AreDocumentsShown);
				Assert.IsNull(hostRig.Host.MakeDocumentOptions(DocumentKind.VisitSummary,DictationRig.PatNum),"nobody is signed in");
			}
			using(DictationHostRig hostRig=new DictationHostRig()) {
				hostRig.Setup=SpeechSetup.ForTests(hostRig.Rig.MakeFolder(),areDraftsOn:true,hasAftercare:false);
				hostRig.Host.Start();
				Assert.IsTrue(hostRig.Host.AreDocumentsShown,"the narrative and the letter");
				Assert.AreEqual(DocumentDraftTexts.SummaryNeedsNewerApi,hostRig.Host.VisitSummaryProblem);
			}
		}

		[TestMethod]
		public void Capabilities_SayWhetherAftercareIsServed() {
			foreach(bool hasAftercare in new[] { true,false }) {
				FakeSpeechApi fakeSpeechApi=new FakeSpeechApi { HasAftercare=hasAftercare };
				SystemCapabilities systemCapabilities=new SystemCapabilities();
				fakeSpeechApi.AddToCapabilities(systemCapabilities);
				Assert.AreEqual(hasAftercare,SpeechSetup.FromValues(systemCapabilities,new JsonObject()).HasAftercare);
			}
		}
		#endregion Jobs

		#region The claim's note
		[TestMethod]
		public void TheNotesRoom_ForEveryElectronicFormat() {
			Dictionary<ElectronicClaimFormat,int> dictRooms=new Dictionary<ElectronicClaimFormat,int> { { ElectronicClaimFormat.None,400 },{ ElectronicClaimFormat.x837D_4010,80 },
				{ ElectronicClaimFormat.Renaissance,400 },{ ElectronicClaimFormat.Canadian,400 },{ ElectronicClaimFormat.Dutch,400 },{ ElectronicClaimFormat.x837D_5010_dental,400 },
				{ ElectronicClaimFormat.x837_5010_med_inst,80 },{ ElectronicClaimFormat.Ramq,200 } };
			foreach(ElectronicClaimFormat electronicClaimFormat in Enum.GetValues(typeof(ElectronicClaimFormat))) {//a new one needs an answer here
				EnumClaimMedType enumClaimMedType=electronicClaimFormat==ElectronicClaimFormat.x837_5010_med_inst ? EnumClaimMedType.Medical : EnumClaimMedType.Dental;
				Assert.AreEqual(dictRooms[electronicClaimFormat],ClaimNoteRoom.GetMax(electronicClaimFormat,enumClaimMedType),electronicClaimFormat.ToString());
			}
			Assert.AreEqual(400,ClaimNoteRoom.GetMax(ElectronicClaimFormat.x837_5010_med_inst,EnumClaimMedType.Institutional),"the program keeps no more");
			Claim claim=new Claim { AttachmentID="NEA#1234567" };
			OpenPmsDentalBusiness.Clearinghouse clearinghouse=new OpenPmsDentalBusiness.Clearinghouse { Eformat=ElectronicClaimFormat.x837D_5010_dental,ISA08="",Description="" };
			Assert.AreEqual(400-12,ClaimNoteRoom.For(claim,clearinghouse,EnumClaimMedType.Dental,null).Max,"the attachment's ID goes in front of it");
			clearinghouse.CommBridge=EclaimsCommBridge.OpenPmsApi;
			Assert.AreEqual(400,ClaimNoteRoom.For(claim,clearinghouse,EnumClaimMedType.Dental,null).Max);
		}

		[TestMethod]
		public void TheNotesRoom_OnEveryClaimFormOfTheProgram() {
			string folder=AppContext.BaseDirectory;
			while(!File.Exists(Path.Combine(folder,"OpenDental.Local.slnf"))) {
				folder=Path.GetDirectoryName(folder)??throw new AssertFailedException("no repository above the test");
			}
			string note=string.Concat(Enumerable.Repeat("The mesiolingual cusp broke off to the gum line, with decay under an old amalgam. ",5)).Substring(0,400);
			int countWithBox=0;
			foreach(string path in Directory.GetFiles(Path.Combine(folder,"OpenPmsDentalBusiness","Resources","ClaimForms"),"*.xml")) {
				using StreamReader streamReader=new StreamReader(path);
				ClaimForm claimForm=(ClaimForm)new System.Xml.Serialization.XmlSerializer(typeof(ClaimForm)).Deserialize(streamReader)!;
				ClaimNoteRoom claimNoteRoom=ClaimNoteRoom.For(new Claim { AttachmentID="" },null,EnumClaimMedType.Dental,claimForm);
				Assert.AreEqual(400,claimNoteRoom.Max);
				int count=claimNoteRoom.CountPrinted(note);
				bool hasBox=claimForm.Items.Any(x => x.FieldName=="Remarks");
				countWithBox+=hasBox ? 1 : 0;
				Assert.IsTrue(hasBox ? count>=90 && count<400 : count==400,Path.GetFileName(path)+" prints "+count);
				Assert.AreEqual(20,claimNoteRoom.CountPrinted(note.Substring(0,20)));
				Assert.IsTrue(!hasBox || ClaimNoteRoom.For(new Claim { AttachmentID="NEA#1234567" },null,EnumClaimMedType.Dental,claimForm).CountPrinted(note)<count,
					"the attachment's ID is printed in front of it");
			}
			Assert.IsTrue(countWithBox>=10);
		}

		[TestMethod]
		public void ToNote_IsOneParagraph_WithPlainCharacters() {
			Assert.AreEqual("The patient's \"cusp\" - broke... off.",ClaimNoteRoom.ToNote("The patient\u2019s \u201Ccusp\u201D \u2014 broke\u2026\r\n\r\n  off."));
		}
		#endregion The claim's note
	}
}
