// SCRIBE-3 (docs/specs/scribe-structured-entry.md, sections 5 and 8): drafts of a dictation without a window: what is sent (the practice's lists alone,
// the same each time), every refusal in staff words with the dictated text still there, late and cancelled answers, what is marked and why, hostile
// answers, the auto note filled for every type of prompt and for notes in notes, corrections kept, and that nothing of the patient's is sent by the
// program and no transcript or draft is in a log. Over the fake API; no window, no database, no language model. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationDraftTests {
		[TestInitialize]
		public void Initialize() {
			DraftKit.SetAutoNotes();
		}

		[TestCleanup]
		public void Cleanup() {
			DraftKit.ClearAutoNotes();
		}

		private static string GetBody(DictationDraftRequest dictationDraftRequest) {
			return JsonSerializer.Serialize(new SpeechDraftRequest { Kind=dictationDraftRequest.Kind,Context=dictationDraftRequest.Context },ApiJson.Options);
		}

		#region What is sent
		[TestMethod]
		public void Context_OfASummary_IsTheToothNumberingAlone() {
			Assert.AreEqual("{\"Context\":{\"ToothNumbering\":\"Universal\"},\"Kind\":\"Summary\"}",
				GetBody(DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal)));
			foreach(ToothNumberingNomenclature toothNumbering in Enum.GetValues(typeof(ToothNumberingNomenclature))) {
				Assert.AreEqual(toothNumbering.ToString(),DictationDraftRequest.ForSummary(toothNumbering).Context.ToothNumbering,"The API's names are the program's.");
			}
		}

		[TestMethod]
		public void Context_OfATemplate_HasEveryPrompt_InItsOrder_TheSameEachTime() {
			DictationDraftRequest request=DraftKit.Request();
			CollectionAssert.AreEqual(new[] {
				"Tooth (Which tooth?)",
				"Anesthetic (Which anesthetic?): Lidocaine 1:100,000",
				"Anesthetic (Which anesthetic?): Articaine",
				"Anesthetic (Which anesthetic?): Topical",
				"Shade (Which shade?)",
				"Isolation",
				"After (What comes after?)",
				"After is Crown needed : {Crown Prep} > Margin",
				"After is Crown needed : {Crown Prep} > Shade (Which shade?)",
			},request.Context.TemplatePrompts!.Select(x => x.Name).ToArray());
			Assert.IsNull(request.Context.TemplatePrompts![0].Options,"Free text.");
			CollectionAssert.AreEqual(new[] { "Yes" },request.Context.TemplatePrompts[1].Options);
			CollectionAssert.AreEqual(new[] { "A1","A2","A3" },request.Context.TemplatePrompts[4].Options);
			Assert.AreEqual(GetBody(request),GetBody(DraftKit.Request()),"The provider's cache serves the same lists.");
			Assert.IsFalse(GetBody(request).Contains(AutoNoteProcedures.PROMPT_NAME),"The program fills that prompt itself.");
			Assert.IsFalse(GetBody(request).Contains("Not in the list"),"A prompt the practice does not have is text.");
		}

		[TestMethod]
		public void Context_KeepsTheApisBounds_AndNamesTheSamePromptTwice() {
			string optionLong=new string('x',300);
			DraftKit.SetAutoNotes(new[] {
				new AutoNote { AutoNoteNum=30,AutoNoteName="Two Teeth",MainText="Upper: "+DraftKit.Prompt("Tooth")+"\r\nLower: "+DraftKit.Prompt("Tooth")+"\r\n"
					+DraftKit.Prompt("Tooth")+DraftKit.Prompt("Tooth") },
				new AutoNote { AutoNoteNum=31,AutoNoteName="Long",MainText=DraftKit.Prompt("Many")+DraftKit.Prompt("Wide")+DraftKit.Prompt("Several")+DraftKit.Prompt("Several B")
					+DraftKit.Prompt("Tooth")+DraftKit.Prompt("Empty") },
			},new[] {
				DraftKit.Control("Many","OneResponse","",string.Join("\r\n",Enumerable.Range(1,101))),
				DraftKit.Control("Wide","OneResponse",new string('l',400),optionLong+"a\r\n"+optionLong+"b\r\ntab\there"),
				DraftKit.Control("Several","MultiResponse","",string.Join("\r\n",Enumerable.Range(1,90))),
				DraftKit.Control("Several B","MultiResponse","",string.Join("\r\n",Enumerable.Range(1,90))),
				DraftKit.Control("Empty","OneResponse",""," \r\n"),
			});
			CollectionAssert.AreEqual(new[] { "Tooth (Which tooth?), after \"Upper:\"","Tooth (Which tooth?), after \"Lower:\"","Tooth (Which tooth?)","Tooth (Which tooth?) (2)" },
				DraftKit.Request(30).Prompts.Select(x => x.Name).ToArray());
			DictationDraftRequest request=DraftKit.Request(31);
			Assert.AreEqual(92,request.Prompts.Count,"Too many responses, no room and nothing to choose: not sent, and left open.");
			Assert.AreEqual("Tooth (Which tooth?)",request.Prompts.Last().Name,"What comes after still has room.");
			DictationDraftPrompt promptWide=request.Prompts[0];
			Assert.IsTrue(promptWide.Name.Length<=255);
			Assert.AreEqual(3,promptWide.Options.Select(x => x.Key).Distinct().Count());
			Assert.IsTrue(promptWide.Options.All(x => x.Key.Length<=255));
			Assert.AreEqual(optionLong+"b",promptWide.Options[1].Value,"What it stands for is the practice's whole response.");
			Assert.AreEqual("tab here",promptWide.Options[2].Key);
		}

		///<summary>The program sends nothing of the patient's, and neither the transcript nor the draft reaches a log or a file.</summary>
		[TestMethod]
		public void Privacy_NothingOfThePatientsIsSent_AndNoTextIsLogged() {
			using DictationRig rig=new DictationRig();
			const string text="Xaviera Recognisable, born 2/14/1980, chart RX-55123. "+DraftKit.Dictated;
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow,text);
			drafts.Show(DictationView.Summary);
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			Assert.AreEqual(DictationDraftState.Made,drafts.State);
			rig.Fake.DraftRefusal=(422,"draft_unusable");
			drafts.SetTemplate(DraftKit.NumCrown,"Crown Prep");
			rig.Fake.DraftRefusal=(0,"");
			rig.Fake.FuncDraft=(x,y) => new JsonObject { ["Fields"]="Xaviera Recognisable" };
			drafts.TryAgain();
			Assert.AreEqual(DictationDraftState.Failed,drafts.State);
			Assert.AreEqual(4,rig.Fake.ListDraftBodies.Count);
			string sent=string.Join("\n",rig.Fake.ListDraftBodies);
			string logged=string.Join("\n",rig.ListLog)+string.Join("\n",Directory.GetFiles(rig.FolderLog,"*",SearchOption.AllDirectories).Select(File.ReadAllText));
			foreach(string word in new[] { "Xaviera","Recognisable","1980","55123","carpules","PatNum","tolerated","Group note" }) {
				Assert.IsFalse(sent.Contains(word,StringComparison.OrdinalIgnoreCase),word+" was sent.");
				Assert.IsFalse(word!="PatNum" && logged.Contains(word,StringComparison.OrdinalIgnoreCase),word+" was logged.");
			}
			foreach(string body in rig.Fake.ListDraftBodies) {
				JsonObject jsonObject=JsonNode.Parse(body)!.AsObject();
				CollectionAssert.IsSubsetOf(jsonObject.Select(x => x.Key).ToList(),new[] { "Context","Kind" });
				CollectionAssert.IsSubsetOf(jsonObject["Context"]!.AsObject().Select(x => x.Key).ToList(),new[] { "ToothNumbering","TemplatePrompts" });
			}
			StringAssert.Contains(logged,"a draft was refused: ");
			Assert.IsFalse(Directory.GetFiles(rig.FolderTemp,"*",SearchOption.AllDirectories).Any(x => File.ReadAllText(x).Contains("Recognisable")),"Nor is it on the disk.");
			flow.Dispose();
		}

		[TestMethod]
		public void Dictations_AreMadeForTemplates_OnlyWhileDraftsAreOn() {
			using DictationRig rig=new DictationRig();
			DraftKit.Open(rig,out DictationJobFlow flow);
			Assert.AreEqual("Template",rig.Fake.Get(flow.Job!.JobNum).Kind,"A job the API makes both kinds of draft of.");
			Assert.AreEqual(DictationPlaceKind.GroupNote,DictationTarget.FromJob(flow.Job).Kind,"It opens its note from Dictations all the same.");
			flow.Close();
			DictationJobFlow flowOff=rig.MakeWaiting();
			Assert.AreEqual("Note",rig.Fake.Get(flowOff.Job!.JobNum).Kind);
			flowOff.Close();
		}

		[TestMethod]
		public void Setup_DraftsAreOn_WhenThePracticeSaysSo_AndTheApiMakesThem() {
			SpeechSetup Read(bool isServed,JsonNode? value) {
				SystemCapabilities systemCapabilities=new SystemCapabilities();
				new FakeSpeechApi { HasDrafts=isServed }.AddToCapabilities(systemCapabilities);
				JsonObject jsonObject=new JsonObject { ["Speech.Enabled"]=true,["Speech.DictationFolder"]=@"\\server.example.com\dictation" };
				if(value!=null) {
					jsonObject["Speech.DraftsEnabled"]=value;
				}
				return SpeechSetup.FromValues(systemCapabilities,jsonObject);
			}
			Assert.IsTrue(Read(true,true).AreDraftsOn);
			Assert.IsFalse(Read(true,false).AreDraftsOn);
			Assert.IsFalse(Read(true,null).AreDraftsOn,"Off is the default.");
			Assert.IsFalse(Read(true,"true").AreDraftsOn,"Not a value of the setting's type.");
			Assert.IsFalse(Read(false,true).AreDraftsOn,"An older API.");
			Assert.AreEqual(SpeechState.Available,Read(false,true).State,"Dictation needs none.");
		}
		#endregion What is sent

		#region Asking
		[TestMethod]
		public void Draft_IsAskedForWhenFirstShown_NeverByItself_AndOnce() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			Assert.AreEqual(0,rig.Fake.ListDraftBodies.Count,"Nothing leaves the practice before the user asks.");
			Assert.AreEqual(DraftKit.Dictated,drafts.Text);
			Assert.AreEqual("",drafts.StatusText);
			drafts.Show(DictationView.Summary);
			Assert.AreEqual(1,rig.Fake.ListDraftBodies.Count);
			Assert.IsTrue(drafts.IsDraftShown);
			StringAssert.StartsWith(drafts.Text,"#3 OD composite, shade A2. Anesthetic:");
			drafts.Show(DictationView.AsDictated);
			Assert.AreEqual(DraftKit.Dictated,drafts.Text);
			drafts.Show(DictationView.Summary);
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			drafts.Show(DictationView.Summary);
			drafts.Show(DictationView.FilledTemplate);
			Assert.AreEqual(2,rig.Fake.ListDraftBodies.Count,"Each once.");
			flow.Dispose();
		}

		[TestMethod]
		public void FirstView_IsTheUsersChoice_AndTheTemplateTheLastUsed() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow,dictationDraftChoice:new DictationDraftChoice(DictationView.Summary));
			Assert.AreEqual(DictationView.Summary,drafts.View);
			Assert.IsTrue(drafts.IsDraftShown);
			flow.Dispose();
			drafts=DraftKit.Open(rig,out flow,dictationDraftChoice:new DictationDraftChoice(DictationView.FilledTemplate,DraftKit.NumFilling,"Filling"));
			Assert.IsTrue(drafts.IsDraftShown);
			Assert.AreEqual("Template",drafts.DraftKind);
			flow.Dispose();
			List<long> listChosen=new List<long>();
			drafts=DraftKit.Open(rig,out flow,dictationDraftChoice:new DictationDraftChoice(DictationView.FilledTemplate),
				actionOptions:x => x.ActionTemplateChosen=(y,z) => listChosen.Add(y));
			Assert.AreEqual(DictationDraftState.ChooseTemplate,drafts.State);
			Assert.AreEqual(DictationDraftTexts.ChooseTemplate,drafts.StatusText);
			Assert.AreEqual(DraftKit.Dictated,drafts.Text,"The dictated text is there meanwhile.");
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			CollectionAssert.AreEqual(new[] { DraftKit.NumFilling },listChosen);
			Assert.IsTrue(drafts.IsDraftShown);
			flow.Dispose();
		}

		[TestMethod]
		public void EachRefusal_IsSaid_AndTheDictatedTextStaysUsable() {
			foreach((int status,string code,string text,bool canTryAgain) in new[] {
				(409,"drafts_off","turned off",false),(503,"drafts_unconfigured","not set up",false),(422,"redaction_unsafe","nothing was sent",false),
				(409,"patient_unavailable","chart could not be read",true),(422,"draft_unusable","No usable draft",true),(422,"draft_rejected","will not help",false),
				(503,"provider_unavailable","not answering",true),(422,"context_too_large","too long",false),(409,"wrong_state","no longer waiting",false),
				(409,"no_draft_for_kind","before drafts were turned on",false),(403,"forbidden",SpeechEntry.TextNoPermission,false),(404,"not_found",DictationTexts.Gone,false),
				(500,"some_new_code","The API's words for some_new_code",true),(422,"some_other_code","The API's words for some_other_code",false) })
			{
				using DictationRig rig=new DictationRig();
				DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
				rig.Fake.DraftRefusal=(status,code);
				drafts.Show(DictationView.Summary);
				Assert.AreEqual(DictationDraftState.Failed,drafts.State,code);
				StringAssert.Contains(drafts.StatusText,text,code);
				Assert.IsFalse(drafts.StatusText.Contains(code) && !text.Contains(code),"The code is not for staff: "+code);
				Assert.AreEqual(canTryAgain,drafts.CanTryAgain,code);
				Assert.AreEqual(DraftKit.Dictated,drafts.Text,code);
				Assert.AreEqual("",drafts.DraftKind,"What is added is the dictated text.");
				Assert.AreEqual(0,drafts.GetChecks().Count);
				Assert.AreEqual(DictationFlowState.Ready,flow.State,"The dictation itself is as it was.");
				rig.Fake.DraftRefusal=(0,"");
				drafts.TryAgain();
				Assert.AreEqual(canTryAgain,drafts.IsDraftShown,code);
				flow.Dispose();
			}
		}

		[TestMethod]
		public void ApiThatDoesNotAnswer_IsSaid() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			rig.Server.Dispose();
			drafts.Show(DictationView.Summary);
			StringAssert.StartsWith(drafts.StatusText,"The OpenPMS API did not answer.");
			Assert.IsTrue(drafts.CanTryAgain);
			flow.Dispose();
		}

		[TestMethod]
		public void TemplateGone_WithoutBlanks_OrOfAnOldDictation_IsSaid_AndNothingIsAsked() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			drafts.SetTemplate(999,"Deleted Meanwhile");
			Assert.AreEqual(DictationDraftTexts.TemplateGone,drafts.StatusText);
			drafts.SetTemplate(DraftKit.NumPlain,"Plain");
			Assert.AreEqual(DictationDraftTexts.NothingToFill,drafts.StatusText);
			rig.Fake.Get(flow.Job!.JobNum).Kind="Note";
			flow.Job.Kind="Note";
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			Assert.AreEqual(DictationDraftTexts.OldJob,drafts.StatusText);
			Assert.IsFalse(drafts.CanTryAgain);
			Assert.AreEqual(0,rig.Fake.ListDraftBodies.Count);
			drafts.Show(DictationView.Summary);
			Assert.IsTrue(drafts.IsDraftShown,"A summary is made of it all the same.");
			flow.Dispose();
		}

		[TestMethod]
		public void LateAndCancelledAnswers_AreDropped() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			//The template is changed while one is made: only the second's answer counts, whichever comes last.
			rig.IsHeld=true;
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			Assert.AreEqual(DictationDraftState.Making,drafts.State);
			Assert.AreEqual(DictationDraftTexts.MakingTemplate,drafts.StatusText);
			Assert.AreEqual(DraftKit.Dictated,drafts.Text);
			Action actionFirst=rig.QueueHeld.Dequeue();
			drafts.SetTemplate(DraftKit.NumCrown,"Crown Prep");
			Action actionSecond=rig.QueueHeld.Dequeue();
			actionSecond();
			string textCrown=drafts.Text;
			StringAssert.StartsWith(textCrown,"Margin: ");
			actionFirst();
			Assert.AreEqual(textCrown,drafts.Text);
			Assert.AreEqual(1,rig.Fake.ListDraftBodies.Count,"The one cancelled before it went was not sent.");
			//Another view meanwhile: it is made, and there when the user comes back.
			drafts.Show(DictationView.Summary);
			drafts.Show(DictationView.AsDictated);
			rig.RunBackground();
			Assert.AreEqual(DraftKit.Dictated,drafts.Text);
			drafts.Show(DictationView.Summary);
			Assert.IsTrue(drafts.IsDraftShown);
			flow.Dispose();
		}

		[TestMethod]
		public void DictateAgain_AndClosing_DropWhatIsBeingMade() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			long jobNumBefore=flow.Job!.JobNum;
			rig.IsHeld=true;
			drafts.Show(DictationView.Summary);
			Action actionDraft=rig.QueueHeld.Dequeue();
			rig.IsHeld=false;
			//The microphone does not start: the text is still there, and its summary is asked for again.
			rig.StartProblem="The microphone is used by another program.";
			flow.DictateAgain("");
			Assert.AreEqual(DictationFlowState.Ready,flow.State);
			Assert.IsTrue(drafts.IsDraftShown);
			rig.StartProblem="";
			flow.DictateAgain("");
			Assert.AreEqual(DictationFlowState.Recording,flow.State);
			actionDraft();
			Assert.AreEqual(DictationView.AsDictated,drafts.View);
			flow.StopAndSend();
			rig.Fake.Transcribe(flow.Job!.JobNum,"Something else.");
			rig.Events.Send("speech.job.transcribed",flow.Job.JobNum);
			Assert.AreNotEqual(jobNumBefore,flow.Job.JobNum);
			Assert.AreEqual("Something else.",drafts.Text);
			rig.IsHeld=true;
			drafts.Show(DictationView.Summary);
			flow.Close();
			int count=0;
			drafts.Changed+=() => count++;
			rig.RunBackground();
			Assert.AreEqual(0,count,"The window is gone.");
		}

		[TestMethod]
		public void DraftOnTheJob_IsUsedAgain_WhenTheDictationIsOpenedAgain() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			long jobNum=flow.Job!.JobNum;
			drafts.Show(DictationView.Summary);
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			string textTemplate=drafts.Text;
			flow.Close();
			Assert.AreEqual(2,rig.Fake.ListDraftBodies.Count);
			DictationJobFlow flowAgain=rig.MakeFlow(speechSetup:SpeechSetup.ForTests(rig.MakeFolder(),areDraftsOn:true));
			drafts=DraftKit.MakeDrafts(rig,flowAgain);
			flowAgain.OpenJob(jobNum);
			drafts.Show(DictationView.Summary);
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			Assert.AreEqual(textTemplate,drafts.Text);
			Assert.AreEqual(2,rig.Fake.ListDraftBodies.Count,"Nothing is sent a second time.");
			drafts.SetTemplate(DraftKit.NumCrown,"Crown Prep");
			Assert.AreEqual(3,rig.Fake.ListDraftBodies.Count,"Another auto note's blanks are.");
			flowAgain.Dispose();
		}
		#endregion Asking

		#region What is marked
		[TestMethod]
		public void Summary_MarksWhatIsNotInTheDictation_AndKnowsEachSentencesWords() {
			using DictationRig rig=new DictationRig();
			//New lines and a tab before the words: the places the API gives are of the transcript, those shown of the text cleaned.
			const string text="\r\n Composite on number three, occlusal and distal.\n\tShade A2.\u0007 Two carpules of lidocaine, rubber dam.";
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow,text);
			drafts.Show(DictationView.Summary);
			List<DictationCheck> listChecks=drafts.GetChecks();
			CollectionAssert.AreEqual(new[] { "Post-operative instructions were given.","Occlusion adjusted; patient tolerated the procedure well.","Was a liner placed?" },
				listChecks.Select(x => x.What).ToArray());
			CollectionAssert.AreEqual(new[] { DictationDraftTexts.NotFound,DictationDraftTexts.NotFound,DictationDraftTexts.Question },listChecks.Select(x => x.Why).ToArray());
			StringAssert.Contains(drafts.StatusText,"2 places are marked");
			DictationDraftSpan span=drafts.FindAt(5)!;
			CollectionAssert.AreEqual(new[] { "Composite on number three, occlusal and distal","Shade A2" },
				span.Quotes.Select(x => drafts.TextTranscribed.Substring(x.Start,x.Length)).ToArray());
			Assert.IsFalse(span.IsMarked);
			Assert.AreEqual("Post-operative instructions were given.",drafts.Text.Substring(listChecks[0].Span!.Start,listChecks[0].Span!.Length));
			flow.Dispose();
		}

		///<summary>The API says found; the program looks at the place all the same.</summary>
		[TestMethod]
		public void QuoteNotWhereTheApiSays_IsNotTaken() {
			foreach(Action<JsonObject> action in new Action<JsonObject>[] { x => x["Offset"]=0,x => x["Offset"]=999999,x => x["Offset"]=-4,x => x["Length"]=long.MaxValue,
				x => x["Length"]=0,x => x["Offset"]=null,x => x["Offset"]="3",x => x["Offset"]=1.5,x => x["Verified"]=false,x => x["Text"]="Shade A3" })
			{
				JsonObject sentence=DraftKit.Sentence(DraftKit.Dictated,"Shade A2.","Shade A2");
				action(sentence["Quotes"]![0]!.AsObject());
				DictationDraftText text=ReadSummary(sentence);
				Assert.AreEqual(DictationMark.NotFound,text.Spans.Single().Mark);
				Assert.AreEqual(0,text.Spans.Single().Quotes.Count);
			}
			Assert.AreEqual(DictationMark.None,ReadSummary(DraftKit.Sentence(DraftKit.Dictated,"Shade A2.","Shade A2")).Spans.Single().Mark);
			JsonObject sentenceUnsaid=DraftKit.Sentence(DraftKit.Dictated,"Shade A2.","Shade A2");
			sentenceUnsaid["Verified"]=false;
			Assert.AreEqual(DictationMark.NotFound,ReadSummary(sentenceUnsaid).Spans.Single().Mark,"The API's word against it counts.");
		}

		[TestMethod]
		public void WhatWasTakenOutOfTheText_IsMarked() {
			const string transcript="Jane Sample tolerated it well.";
			JsonObject sentence=DraftKit.Sentence(transcript,"[patient] tolerated it well.","tolerated it well");
			//The API finds a quote with the placeholder where the name was.
			sentence["Quotes"]!.AsArray().Add(new JsonObject { ["Text"]="[patient] tolerated",["Verified"]=true,["Offset"]=0,["Length"]=21 });
			DictationDraftText text=DictationDraftReader.Read(DraftKit.Draft(DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal),
				DraftKit.Summary(Array.Empty<string>(),sentence)),DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal),transcript,null);
			Assert.AreEqual(DictationMark.TakenOut,text.Spans.Single().Mark);
			Assert.AreEqual(2,text.Spans.Single().Quotes.Count);
		}

		private static DictationDraftText ReadSummary(params JsonObject[] arraySentences) {
			DictationDraftRequest request=DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal);
			return DictationDraftReader.Read(DraftKit.Draft(request,DraftKit.Summary(Array.Empty<string>(),arraySentences)),request,DraftKit.Dictated,null);
		}
		#endregion What is marked

		#region Filled Template
		private static DictationDraftText ReadTemplate(DictationDraftRequest request,params (string prompt,string? value,string? quote)[] arrayAnswers) {
			return DictationDraftReader.Read(DraftKit.Draft(request,DraftKit.Fields(arrayAnswers.Select(x => DraftKit.Field(DraftKit.Dictated,x.prompt,x.value,false,
				x.quote==null ? Array.Empty<string>() : new[] { x.quote })).ToArray())),request,DraftKit.Dictated,new List<Procedure>());
		}

		[TestMethod]
		public void Template_EveryTypeOfPrompt_FilledInPlace_WithTheRestLeftOpen() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			Assert.AreEqual("Tooth: #3, occlusal and distal\r\nAnesthetic: Lidocaine 1:100,000.\r\nShade: A2. Isolation: Rubber dam and retraction cord.\r\n"
				+DraftKit.Prompt("After")+"\r\nDone: "+AutoNoteProcedures.GetPromptText()+"\r\n"+DraftKit.Prompt("Not in the list"),drafts.Text);
			CollectionAssert.AreEqual(new[] { "Anesthetic: Lidocaine 1:100,000","Isolation: Rubber dam and retraction cord" },drafts.GetChecks().Select(x => x.What).ToArray());
			CollectionAssert.AreEqual(new[] { DictationDraftTexts.Uncertain,DictationDraftTexts.NotFound },drafts.GetChecks().Select(x => x.Why).ToArray());
			StringAssert.Contains(drafts.StatusText,"2 blanks stay open",drafts.StatusText);//After, and the prompt the practice does not have
			flow.Dispose();
		}

		[TestMethod]
		public void Template_SeveralResponses_AreInThePracticesOrder() {
			DictationDraftRequest request=DraftKit.Request();
			DictationDraftText text=ReadTemplate(request,("Anesthetic (Which anesthetic?): Topical","Yes","rubber dam"),
				("Anesthetic (Which anesthetic?): Lidocaine 1:100,000","Yes","lidocaine"),("Anesthetic (Which anesthetic?): Articaine",null,null));
			StringAssert.Contains(text.Text,"Anesthetic: Lidocaine 1:100,000, Topical.");
			Assert.AreEqual(2,text.Spans.Single().Quotes.Count,"Each has its own words.");
			Assert.IsFalse(text.Spans.Single().IsMarked);
		}

		///<summary>As composing it writes: the response's own words on a line, then the auto note it names, whose blanks were sent with the rest.</summary>
		[TestMethod]
		public void Template_AResponseThatNamesAnAutoNote_BringsItIn_WithItsOwnBlanks() {
			DictationDraftRequest request=DraftKit.Request();
			DictationDraftText text=ReadTemplate(request,("After (What comes after?)","Crown needed : {Crown Prep}","occlusion adjusted"),
				("After is Crown needed : {Crown Prep} > Shade (Which shade?)","A3",null),("Shade (Which shade?)","A2","Shade A2"));
			StringAssert.Contains(text.Text,"\r\nCrown needed \r\nMargin: "+DraftKit.Prompt("Margin")+", shade A3.\r\nDone: ");
			StringAssert.Contains(text.Text,"\r\nShade: A2. Isolation: ");
			CollectionAssert.AreEqual(new[] { "Shade: A2","After: Crown needed","Shade: A3" },text.Spans.Select(x => x.What).ToArray());
			//Blanks of a note that was not brought in are not used.
			text=ReadTemplate(request,("After is Crown needed : {Crown Prep} > Shade (Which shade?)","A3",null));
			Assert.IsFalse(text.Text.Contains("A3"));
		}

		[TestMethod]
		public void Template_NotesInNotes_EndWhereTheyBringThemselvesIn() {
			DraftKit.SetAutoNotes(new[] {
				new AutoNote { AutoNoteNum=40,AutoNoteName="Loop A",MainText="A "+DraftKit.Prompt("To B") },
				new AutoNote { AutoNoteNum=41,AutoNoteName="Loop B",MainText="B "+DraftKit.Prompt("To A") },
			},new[] { DraftKit.Control("To B","OneResponse","","{Loop B}"),DraftKit.Control("To A","OneResponse","","back : {Loop A}") });
			DictationDraftRequest request=DraftKit.Request(40);
			Assert.AreEqual(2,request.Prompts.Count);
			DictationDraftText text=ReadTemplate(request,(request.Prompts[0].Name,"{Loop B}","rubber dam"),(request.Prompts[1].Name,"back : {Loop A}","rubber dam"));
			Assert.AreEqual("A B back \r\nA "+DraftKit.Prompt("To B"),text.Text,"Brought in once more, with its prompt for staff.");
		}

		[TestMethod]
		public void Template_AnswersThatAreNotThePractices_AreNotUsed() {
			DictationDraftRequest request=DraftKit.Request();
			DictationDraftText text=ReadTemplate(request,("Shade (Which shade?)","B4 <b>bold</b>","Shade A2"),("Shade (Which shade?)","A2","Shade A2"),
				("Tooth (Which tooth?)","#3 "+DraftKit.Prompt("Shade"),"number three"),("Anesthetic (Which anesthetic?): Topical","No","rubber dam"),
				("A blank nobody asked for","Buy now","rubber dam"));
			Assert.AreEqual(0,text.Spans.Count,"The first answer of a prompt counts, and it was none.");
			StringAssert.Contains(text.Text,"Shade: "+DraftKit.Prompt("Shade")+".");
			StringAssert.Contains(text.Text,"Tooth: "+DraftKit.Prompt("Tooth")+"\r\n");
			Assert.IsFalse(text.Text.Contains("Buy now"));
			Assert.AreEqual(3,text.Questions.Count);
			StringAssert.StartsWith(text.Questions[0],"Shade: \"B4 <b>bold</b>\" is not one of its responses");
			StringAssert.StartsWith(text.Questions[1],"Tooth: the answer could not be used");
			Assert.IsFalse(text.Questions.Any(x => x.Contains("Buy now")));
		}

		///<summary>The API takes the patient's names out of the lists too: a patient named Shade.</summary>
		[TestMethod]
		public void Template_PromptsThatHoldThePatientsName_AreKnownAgain() {
			DictationDraftRequest request=DraftKit.Request();
			DictationDraftText text=ReadTemplate(request,request.Prompts.Select(x => x.Name=="Shade (Which shade?)" ? ("[patient] (Which [patient]?)",(string?)"A2",(string?)"Shade A2")
				: (x.Name,null,null)).ToArray());
			StringAssert.Contains(text.Text,"Shade: A2.");
			Assert.AreEqual("Shade: A2",text.Spans.Single().What);
			text=ReadTemplate(request,("[patient] (Which [patient]?)","A2","Shade A2"),("[patient]","x","Shade A2"),("[patient]lation","Rubber dam","rubber dam"));
			Assert.AreEqual("Isolation: Rubber dam",text.Spans.Single().What,"With blanks left out, one that could be several is none.");
		}

		[TestMethod]
		public void AutoNoteOnAWindowsLine_AndAPromptOfUnknownType_StayAsTheyAre() {
			DraftKit.SetAutoNotes(new[] { new AutoNote { AutoNoteNum=50,AutoNoteName="Odd",MainText="One\n"+DraftKit.Prompt("Odd Type")+" "+DraftKit.Prompt("Tooth") } },
				new[] { DraftKit.Control("Odd Type","Slider","","") });
			AutoNoteTemplate template=DraftKit.Template(50);
			Assert.AreEqual("Tooth",template.Blanks.Single().Descript);
			Assert.AreEqual("One\r\n"+DraftKit.Prompt("Odd Type")+" 3",template.Fill(x => "3",null).Text);
			Assert.AreEqual("Done: \r\n",DraftKit.Template().Fill(x => null,null).Text.Split(DraftKit.Prompt("After"))[1].Substring(2,8),
				"A note that is not a procedure's has no Completed Procedures.");
		}
		#endregion Filled Template

		#region Hostile answers
		[TestMethod]
		public void AnswersOfAnotherShapeOrTooLong_AreRefusedAsAWhole() {
			DictationDraftRequest summary=DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal);
			DictationDraftRequest template=DraftKit.Request();
			JsonObject Of(string json) {
				return JsonNode.Parse(json)!.AsObject();
			}
			string textLong=new string('w',DictationDraftReader.MaxText+1);
			List<(DictationDraftRequest request,JsonNode content)> listHostile=new List<(DictationDraftRequest,JsonNode)> {
				(summary,new JsonArray()),(summary,Of("{}")),(summary,Of("{\"Sentences\":\"text\"}")),(summary,Of("{\"Sentences\":[3]}")),
				(summary,Of("{\"Sentences\":[{\"Text\":{\"a\":1}}]}")),(summary,Of("{\"Sentences\":[],\"Note\":\"\"}")),(summary,Of("{\"Sentences\":[{\"Text\":\"\\u0007 \\u0000\"}]}")),
				(summary,Of("{\"Sentences\":[{\"Text\":\"a\"}],\"Questions\":[5]}")),(summary,DraftKit.Summary(Array.Empty<string>(),DraftKit.Sentence("",textLong))),
				(summary,DraftKit.Summary(Array.Empty<string>(),Enumerable.Range(0,20).Select(x => DraftKit.Sentence("",textLong.Substring(1))).ToArray())),
				(summary,DraftKit.Summary(Array.Empty<string>(),Enumerable.Range(0,501).Select(x => DraftKit.Sentence("","a")).ToArray())),
				(summary,DraftKit.Summary(Array.Empty<string>(),DraftKit.Sentence("a","a",Enumerable.Repeat("a",51).ToArray()))),
				(template,Of("{}")),(template,Of("{\"Fields\":[[]]}")),(template,DraftKit.Fields(DraftKit.Field("","Tooth (Which tooth?)",textLong))),
			};
			foreach((DictationDraftRequest request,JsonNode content) in listHostile) {
				InvalidDataException ex=Assert.ThrowsExactly<InvalidDataException>(() => DictationDraftReader.Read(DraftKit.Draft(request,content),request,DraftKit.Dictated,null));
				Assert.IsTrue(ex.Message.Length<80 && !ex.Message.Contains("www"),"It says what is wrong, none of its words: "+ex.Message);
			}
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			rig.Fake.FuncDraft=(x,y) => listHostile[1].content.DeepClone();
			drafts.Show(DictationView.Summary);
			Assert.AreEqual(DictationDraftTexts.Unusable,drafts.StatusText);
			Assert.IsTrue(drafts.CanTryAgain);
			Assert.AreEqual(DraftKit.Dictated,drafts.Text);
			Assert.ThrowsExactly<InvalidDataException>(() => DictationDraftReader.Read(new SpeechDraft { Kind="Summary" },summary,"",null),"No content at all.");
			flow.Dispose();
		}

		[TestMethod]
		public void ControlCharactersAreTakenOut_AndMarkupIsText() {
			DictationDraftText text=ReadSummary(DraftKit.Sentence(DraftKit.Dictated,"<Bold>Shade</Bold>\u0000 \u001b[31m{\\rtf1 A2}\nNext\ttab","Shade A2"));
			Assert.AreEqual("<Bold>Shade</Bold> [31m{\\rtf1 A2}\r\nNext tab",text.Text);
			text=DictationDraftReader.Read(DraftKit.Draft(DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal),
				DraftKit.Summary(Enumerable.Repeat("Which\r\n\u0007 shade? "+new string('q',900),80).ToArray(),DraftKit.Sentence("","a"))),
				DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal),"",null);
			Assert.AreEqual(DictationDraftReader.MaxQuestions,text.Questions.Count);
			StringAssert.StartsWith(text.Questions[0],"Which shade? qqq");
			Assert.IsTrue(text.Questions[0].Length<=DictationDraftReader.MaxQuestion+3);
			//Two sentences an API gives without marks: nothing says what they rest on.
			DictationDraftRequest request=DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal);
			text=DictationDraftReader.Read(DraftKit.Draft(request,new JsonObject { ["Note"]="One. Two." }),request,"One. Two.",null);
			Assert.AreEqual(DictationMark.NotFound,text.Spans.Single().Mark);
		}
		#endregion Hostile answers

		#region Corrections
		[TestMethod]
		public void Typing_KeepsEachMarkOnItsWords_AndClearsTheOneThatWasChanged() {
			DictationDraftText text=new DictationDraftText("One. Two. Three.",new[] { new DictationDraftSpan(0,4,"One.",Array.Empty<DictationQuote>(),DictationMark.NotFound),
				new DictationDraftSpan(5,4,"Two.",Array.Empty<DictationQuote>(),DictationMark.NotFound),
				new DictationDraftSpan(10,6,"Three.",Array.Empty<DictationQuote>(),DictationMark.Uncertain) },Array.Empty<string>());
			string Words(int index) {
				return text.Text.Substring(text.Spans[index].Start,text.Spans[index].Length);
			}
			text.Edit("Before. One. Two. Three.");
			Assert.AreEqual("One.|Two.|Three.",Words(0)+"|"+Words(1)+"|"+Words(2));
			Assert.AreEqual(3,text.GetMarked().Count,"Nothing of them was changed.");
			text.Edit("Before. One. Two and more. Three.");
			Assert.AreEqual("One.|Two and more.|Three.",Words(0)+"|"+Words(1)+"|"+Words(2));
			CollectionAssert.AreEqual(new[] { "One.","Three." },text.GetMarked().Select(x => x.What).ToArray());
			text.Edit("Before. One. Two and more.");
			CollectionAssert.AreEqual(new[] { "One." },text.GetMarked().Select(x => x.What).ToArray(),"What is gone needs no check.");
			text.Edit("Before. One. After. Two and more.");
			Assert.AreEqual("One.|Two and more.",Words(0)+"|"+Words(1));
			Assert.AreEqual("One.",text.FindAt(9)!.What);
			Assert.IsNull(text.FindAt(2));
			text.Edit("");
			Assert.AreEqual(0,text.GetMarked().Count);
			text.Edit("Typed anew.");
			Assert.AreEqual(0,text.GetMarked().Count);
		}

		[TestMethod]
		public void Corrections_AreKept_WhenAnotherTextIsShown() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			Assert.IsFalse(drafts.HasCorrections(""));
			drafts.SetText("My own words.");
			drafts.Show(DictationView.Summary);
			StringAssert.Contains(drafts.StatusText,DictationDraftTexts.WithoutChanges);
			string textSummary=drafts.Text+" And more.";
			drafts.SetText(textSummary);
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			Assert.IsFalse(drafts.IsTemplateCorrected);
			string textTemplate=drafts.Text.Replace("A2","A3",StringComparison.Ordinal);
			drafts.SetText(textTemplate);
			Assert.IsTrue(drafts.IsTemplateCorrected);
			drafts.Show(DictationView.AsDictated);
			Assert.AreEqual("My own words.",drafts.Text);
			drafts.Show(DictationView.Summary);
			Assert.AreEqual(textSummary,drafts.Text);
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			Assert.AreEqual(textTemplate,drafts.Text,"The same auto note again is no other.");
			Assert.IsTrue(drafts.HasCorrections(textTemplate),"One copied, two that are not.");
			//A window that closes without its user gives them to the next.
			DictationDraftsKept kept=drafts.GetKept();
			string textDictated=drafts.TextDictated;
			long jobNum=flow.Job!.JobNum;
			flow.Dispose();
			DictationJobFlow flowAgain=rig.MakeFlow(speechSetup:SpeechSetup.ForTests(rig.MakeFolder(),areDraftsOn:true));
			drafts=DraftKit.MakeDrafts(rig,flowAgain,actionOptions:x => x.FuncTakeKept=() => kept);
			flowAgain.OpenJob(jobNum);
			drafts.SetTextDictated(textDictated);
			Assert.AreEqual(DictationView.FilledTemplate,drafts.View);
			Assert.AreEqual(textTemplate,drafts.Text);
			Assert.AreEqual("Filling",drafts.Choice.AutoNoteName);
			drafts.Show(DictationView.Summary);
			Assert.AreEqual(textSummary,drafts.Text);
			flowAgain.Dispose();
		}

		[TestMethod]
		public void AddingADraftWithMarksLeft_AsksOnce() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow);
			Assert.AreEqual("",drafts.TakeAskOnAdd(),"As dictated there is nothing to ask.");
			drafts.Show(DictationView.Summary);
			StringAssert.StartsWith(drafts.TakeAskOnAdd(),"1 place of this draft is still marked");
			Assert.AreEqual("",drafts.TakeAskOnAdd());
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			StringAssert.StartsWith(drafts.TakeAskOnAdd(),"2 places");
			drafts.SetTemplate(DraftKit.NumCrown,"Crown Prep");
			Assert.AreEqual(0,drafts.GetChecks().Count(x => x.Span!=null));
			Assert.AreEqual("",drafts.TakeAskOnAdd(),"Nothing is marked.");
			flow.Dispose();
		}
		#endregion Corrections

		#region Accepting
		///<summary>Most of the template is prompts, which staff fill before they save: the dictation is in the note all the same.</summary>
		[TestMethod]
		public void AFilledTemplate_WhosePromptsStaffFilled_IsAccepted() {
			DictationNoteInserts inserts=new DictationNoteInserts();
			string text="Shade: A2. "+DraftKit.Prompt("Post operative instructions given")+DraftKit.Prompt("Next visit planned for")+DraftKit.Prompt("Referred to a specialist");
			inserts.Add(5,text,"");
			CollectionAssert.AreEqual(new[] { 5L },inserts.TakeAccepted("Shade: A2. In writing. In two weeks. No."));
			inserts.Add(6,text,"");
			Assert.AreEqual(0,inserts.TakeAccepted("In writing. In two weeks. No.").Count);
		}

		[TestMethod]
		public void Accepting_NamesTheDraftsKind_AlsoAfterTheApiWasAway() {
			using DictationRig rig=new DictationRig();
			long jobNumSummary=rig.Fake.Add(DictationRig.UserNum,"Ready").JobNum;
			long jobNumDictated=rig.Fake.Add(DictationRig.UserNum,"Ready").JobNum;
			long jobNumOdd=rig.Fake.Add(DictationRig.UserNum,"Ready").JobNum;
			rig.MakeOutbox().QueueAccept(jobNumSummary,"Summary");
			rig.MakeOutbox().QueueAccept(jobNumDictated);
			rig.MakeOutbox().QueueAccept(jobNumOdd,"Jane Sample");
			rig.Fake.HashSetDown.Add("accept");
			Assert.AreEqual(3,rig.MakeOutbox().SendAccepts(rig.Client));
			rig.Fake.HashSetDown.Clear();
			Assert.AreEqual(3,rig.MakeOutbox().GetAccepts().Count,"Another start of the program.");
			Assert.AreEqual(0,rig.MakeOutbox().SendAccepts(rig.Client));
			Assert.AreEqual("Summary",rig.Fake.Get(jobNumSummary).AcceptedDraftKind);
			Assert.IsNull(rig.Fake.Get(jobNumDictated).AcceptedDraftKind);
			Assert.IsNull(rig.Fake.Get(jobNumOdd).AcceptedDraftKind,"Only a kind the program knows is read back from a file.");
		}
		#endregion Accepting

		#region The host
		private static DictationHostRig MakeHostRig(bool areDraftsOn) {
			DictationHostRig rig=new DictationHostRig();
			rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder(),areDraftsOn:areDraftsOn);
			rig.Rig.Fake.FuncDraft=DraftKit.Answer;
			return rig;
		}

		[TestMethod]
		public void Host_WithDraftsOff_GivesTheWindowNone() {
			using DictationHostRig rig=MakeHostRig(false);
			rig.DraftChoice=new DictationDraftChoice(DictationView.Summary);
			rig.Host.Start();
			rig.Host.Dictate(new FakeNotePlace(DictationHostRig.GroupNote()));
			Assert.IsNull(rig.Desk.Window.Options.Drafts);
		}

		[TestMethod]
		public void Host_KeepsTheTemplate_AndAcceptsWithTheDraftsKind() {
			using DictationHostRig rig=MakeHostRig(true);
			rig.DraftChoice=new DictationDraftChoice(DictationView.Summary);
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			long jobNum=rig.Transcribe(DraftKit.Dictated);
			DictationDrafts drafts=rig.Desk.Window.Options.Drafts!;
			Assert.AreEqual(DictationView.Summary,drafts.View,"The user's first view.");
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			CollectionAssert.AreEqual(new[] { DraftKit.NumFilling },rig.ListTemplatesSaved);
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(drafts.Text));
			Assert.AreEqual(drafts.Text,place.Note);
			rig.Host.NoteSaved(place.ListInserted);
			Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State);
			Assert.AreEqual("Template",rig.Rig.Fake.Get(jobNum).AcceptedDraftKind);
			//The next dictation offers the same auto note, and one added as dictated names no draft.
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			long jobNumNext=rig.Transcribe(DraftKit.Dictated);
			drafts=rig.Desk.Window.Options.Drafts!;
			Assert.AreEqual(DraftKit.NumFilling,drafts.Choice.AutoNoteNum);
			drafts.Show(DictationView.AsDictated);
			rig.Desk.Window.Options.FuncAddToNote(drafts.Text);
			rig.Host.NoteSaved(new[] { jobNumNext });
			Assert.IsNull(rig.Rig.Fake.Get(jobNumNext).AcceptedDraftKind);
		}

		[TestMethod]
		public void Host_KeepsCorrectedDrafts_AtALogOff_ForTheirUserAlone() {
			using DictationHostRig rig=MakeHostRig(true);
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			rig.Transcribe(DraftKit.Dictated);
			DictationDrafts drafts=rig.Desk.Window.Options.Drafts!;
			drafts.Show(DictationView.Summary);
			string textCorrected=drafts.Text+" Shade confirmed.";
			drafts.SetText(textCorrected);
			rig.Desk.Window.HasCorrectedText=true;
			rig.Desk.Window.CorrectedText=drafts.TextDictated;
			rig.Host.KeepRecording();
			rig.EndSignIn(DictationRig.UserNum);
			rig.Host.Start();
			rig.Host.ShowMyDictations();
			rig.Desk.MyDictations!.ActionOpen(rig.Desk.MyDictations.FuncRows(0).Single());
			drafts=rig.Desk.Window.Options.Drafts!;
			Assert.AreEqual(DictationView.Summary,drafts.View);
			Assert.AreEqual(textCorrected,drafts.Text);
			Assert.AreEqual(1,rig.Rig.Fake.ListDraftBodies.Count,"The draft on the job is used again.");
			Assert.IsFalse(Directory.GetFiles(rig.Rig.FolderTemp,"*",SearchOption.AllDirectories).Any(x => File.ReadAllText(x).Contains("Shade")),"Never on the disk.");
		}
		#endregion The host
	}
}
