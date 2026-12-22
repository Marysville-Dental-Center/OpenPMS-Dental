// SCRIBE-API (docs/port-notes/SCRIBE-API.md): what the program does with each of the OpenPMS API's Features of drafts, and without it: a template's answers
// by place and a note filled into a template (TemplateAnswers), the recording played from a passage (Segments), a document written again with what to
// change (DocumentChange), what was taken out named by its kind (PlaceholderKinds), and aftercare that was withheld (Aftercare). Hostile answers; nothing
// of the patient's sent or logged. Without a window; the fake API. Synthetic data only.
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

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ScribeApiTests {
		[TestInitialize]
		public void Initialize() {
			DraftKit.SetAutoNotes();
		}

		[TestCleanup]
		public void Cleanup() {
			DraftKit.ClearAutoNotes();
		}

		private static string GetLogged(DictationRig rig) {
			return string.Join("\n",rig.ListLog)+string.Join("\n",Directory.GetFiles(rig.FolderLog,"*",SearchOption.AllDirectories).Select(File.ReadAllText));
		}

		[TestMethod]
		public void EachFeature_IsReadByItself() {
			SpeechSetup Read(Action<FakeSpeechApi> action) {
				FakeSpeechApi fakeSpeechApi=new FakeSpeechApi();
				action(fakeSpeechApi);
				SystemCapabilities systemCapabilities=new SystemCapabilities();
				fakeSpeechApi.AddToCapabilities(systemCapabilities);
				return SpeechSetup.FromValues(systemCapabilities,new JsonObject());
			}
			string Get(SpeechSetup x) {
				return x.HasAftercare+"|"+x.HasTemplateAnswers+"|"+x.HasDocumentChange+"|"+x.HasPlaceholderKinds;
			}
			Assert.AreEqual("True|True|True|True",Get(Read(x => { })));
			Assert.AreEqual("False|True|True|True",Get(Read(x => x.HasAftercare=false)));
			Assert.AreEqual("True|False|True|True",Get(Read(x => x.HasTemplateAnswers=false)));
			Assert.AreEqual("True|True|False|True",Get(Read(x => x.HasDocumentChange=false)));
			Assert.AreEqual("True|True|True|False",Get(Read(x => x.HasPlaceholderKinds=false)));
			Assert.AreEqual("False|False|False|False",Get(Read(x => x.IsNewer=false)));
		}

		///<summary>What the sign-in read of the API is what its windows work with.</summary>
		[TestMethod]
		public void TheHost_GivesEachWindowTheFeatures() {
			foreach(bool hasFeatures in new[] { true,false }) {
				using DictationHostRig rig=new DictationHostRig();
				rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder(),areDraftsOn:true,hasTemplateAnswers:hasFeatures,hasDocumentChange:hasFeatures,hasPlaceholderKinds:hasFeatures);
				rig.Rig.Fake.FuncDraft=DraftKit.Answer;
				rig.Host.Start();
				FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
				rig.Host.Dictate(place);
				rig.Host.Dictate(place);
				long jobNum=rig.Transcribe(DraftKit.Dictated);
				Assert.AreEqual(hasFeatures ? "Note" : "Template",rig.Rig.Fake.Get(jobNum).Kind);
				rig.Desk.Window.Options.Drafts!.SetTemplate(DraftKit.NumFilling,"Filling");
				Assert.AreEqual(DictationDraftState.Made,rig.Desk.Window.Options.Drafts.State);
				string sent=rig.Rig.Fake.ListDraftBodies.Single();
				Assert.AreEqual(hasFeatures,sent.Contains("\"Several\":true",StringComparison.Ordinal));
				Assert.AreEqual(hasFeatures,sent.Contains("\"Placeholders\":\"Kinds\"",StringComparison.Ordinal));
				DocumentDraftOptions documentDraftOptions=rig.Host.MakeDocumentOptions(DocumentKind.ClaimNarrative,DictationRig.PatNum)!;
				Assert.AreEqual(hasFeatures,documentDraftOptions.HasDocumentChange);
				Assert.AreEqual(hasFeatures,documentDraftOptions.HasPlaceholderKinds);
			}
		}

		#region TemplateAnswers
		private static DictationDraftText ReadByPlace(DictationDraftRequest request,params JsonObject[] arrayFields) {
			return DictationDraftReader.Read(DraftKit.Draft(request,DraftKit.Fields(arrayFields)),request,DraftKit.Dictated,new List<Procedure>());
		}

		private static JsonObject Field(int place,string? value,int[]? arrayPlaces=null,string quote="Shade A2") {
			JsonObject jsonObject=DraftKit.Field(DraftKit.Dictated,"(not looked at)",value,false,quote);
			jsonObject["Index"]=place;
			jsonObject["OptionIndexes"]=arrayPlaces==null ? null : new JsonArray(arrayPlaces.Select(x => (JsonNode)x).ToArray());
			return jsonObject;
		}

		[TestMethod]
		public void ANote_IsDictatedAsANote_WhereItCanBeFilledIntoATemplate() {
			foreach(bool hasTemplateAnswers in new[] { true,false }) {
				using DictationRig rig=new DictationRig();
				DraftKit.Open(rig,out DictationJobFlow flow,hasFeatures:hasTemplateAnswers);
				Assert.AreEqual(hasTemplateAnswers ? "Note" : "Template",rig.Fake.Get(flow.Job!.JobNum).Kind);
				flow.Close();
			}
		}

		[TestMethod]
		public void APromptThatTakesSeveral_IsSentAsOne_ToAnApiThatAnswersByPlace() {
			DictationDraftRequest request=DraftKit.Request(hasTemplateAnswers:true);
			CollectionAssert.AreEqual(new[] { "Tooth (Which tooth?)","Anesthetic (Which anesthetic?)","Shade (Which shade?)","Isolation","After (What comes after?)",
				"After is Crown needed : {Crown Prep} > Margin","After is Crown needed : {Crown Prep} > Shade (Which shade?)" },request.Prompts.Select(x => x.Name).ToArray());
			SpeechDraftContextTemplatePromptsItem prompt=request.Context.TemplatePrompts![1];
			Assert.AreEqual(true,prompt.Several);
			CollectionAssert.AreEqual(new[] { "Lidocaine 1:100,000","Articaine","Topical" },prompt.Options);
			Assert.IsTrue(request.Context.TemplatePrompts.Where(x => x!=prompt).All(x => x.Several==null),"Several without Options is refused.");
			string older=JsonSerializer.Serialize(DraftKit.Request().Context,ApiJson.Options);
			Assert.IsFalse(older.Contains("Several",StringComparison.Ordinal),"An older API refuses a field it does not know.");
		}

		///<summary>The same template, the same words: what staff see is what an older API's answer gives.</summary>
		[TestMethod]
		public void AFilledTemplate_IsTheSame_WithAndWithoutTheFeature() {
			List<string> listTexts=new List<string>();
			List<string> listChecks=new List<string>();
			foreach(bool hasFeatures in new[] { true,false }) {
				using DictationRig rig=new DictationRig();
				rig.Fake.HasTemplateAnswers=hasFeatures;
				rig.Fake.HasPlaceholderKinds=hasFeatures;
				DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow,hasFeatures:hasFeatures);
				drafts.SetTemplate(DraftKit.NumFilling,"Filling");
				Assert.AreEqual(DictationDraftState.Made,drafts.State,drafts.StatusText);
				listTexts.Add(drafts.Text);
				listChecks.Add(string.Join("|",drafts.GetChecks().Select(x => x.What+": "+x.Why)));
				Assert.AreEqual(hasFeatures,rig.Fake.ListDraftBodies.Single().Contains("\"Placeholders\":\"Kinds\"",StringComparison.Ordinal));
				flow.Dispose();
			}
			Assert.AreEqual(listTexts[1],listTexts[0]);
			StringAssert.Contains(listTexts[0],"Anesthetic: Lidocaine 1:100,000.\r\nShade: A2.");
			Assert.AreEqual(listChecks[1],listChecks[0]);
		}

		[TestMethod]
		public void Answers_AreReadByPlace_NeverByText() {
			DictationDraftRequest request=DraftKit.Request(hasTemplateAnswers:true);
			//The texts say other things: a patient named Shade, or a model's own words.
			DictationDraftText text=ReadByPlace(request,Field(2,"A3",new[] { 1 }),Field(1,"[patient]",new[] { 2,0,2 }));
			StringAssert.Contains(text.Text,"Shade: A2. Isolation");
			StringAssert.Contains(text.Text,"Anesthetic: Lidocaine 1:100,000, Topical.","In the practice's order, each once.");
			Assert.AreEqual(0,text.GetMarked().Count,"[patient] was in the answer's text, which is not used.");
			Assert.AreEqual(0,text.Questions.Count);
			//A response that names an auto note, and the blanks of the note it brings in.
			text=ReadByPlace(request,Field(4,null,new[] { 2 }),Field(6,null,new[] { 2 }),Field(2,null,Array.Empty<int>()));
			StringAssert.Contains(text.Text,"\r\nCrown needed \r\nMargin: "+DraftKit.Prompt("Margin")+", shade A3.");
			StringAssert.Contains(text.Text,"\r\nShade: "+DraftKit.Prompt("Shade"));
		}

		[TestMethod]
		public void APlaceThatWasNotSent_OrComesTwice_RefusesTheDraft() {
			DictationDraftRequest request=DraftKit.Request(hasTemplateAnswers:true);
			foreach(JsonNode? place in new JsonNode?[] { null,-1,7,long.MaxValue,1.5,"2" }) {
				JsonObject field=Field(2,"A2",new[] { 1 });
				field["Index"]=place;
				InvalidDataException ex=Assert.ThrowsExactly<InvalidDataException>(() => ReadByPlace(request,Field(0,"#3"),field),place?.ToJsonString()??"none");
				Assert.IsFalse(ex.Message.Contains("A2",StringComparison.Ordinal));
			}
			Assert.ThrowsExactly<InvalidDataException>(() => ReadByPlace(request,Field(0,"#3"),Field(0,"#4")));
			Assert.ThrowsExactly<InvalidDataException>(() => ReadByPlace(request,Enumerable.Range(0,501).Select(x => Field(x,"a")).ToArray()));
			JsonObject fieldOdd=Field(2,"A2");
			fieldOdd["OptionIndexes"]="1";
			Assert.ThrowsExactly<InvalidDataException>(() => ReadByPlace(request,fieldOdd));
		}

		[TestMethod]
		public void AResponseThatWasNotSent_IsNotUsed_AndSaid() {
			DictationDraftRequest request=DraftKit.Request(hasTemplateAnswers:true);
			JsonObject fieldText=Field(2,"A2",new[] { 0 });
			fieldText["OptionIndexes"]=new JsonArray("0");
			foreach(JsonObject field in new[] { Field(2,"A2",new[] { 3 }),Field(2,"A2",new[] { -1 }),Field(2,"A2",new[] { 0,1 }),Field(2,"A2"),fieldText }) {
				DictationDraftText text=ReadByPlace(request,field);
				StringAssert.Contains(text.Text,"Shade: "+DraftKit.Prompt("Shade")+".",field.ToJsonString());
				StringAssert.StartsWith(text.Questions.Single(),"Shade: the answer could not be used");
			}
			DictationDraftText textSeveral=ReadByPlace(request,Field(1,null,new[] { 0,9 }));
			StringAssert.Contains(textSeveral.Text,"Anesthetic: "+DraftKit.Prompt("Anesthetic"));
			Assert.AreEqual(1,textSeveral.Questions.Count);
			//A free text that would read as a prompt, and a pick list about which something unclear was said.
			JsonObject fieldUnclear=Field(2,null,Array.Empty<int>());
			fieldUnclear["Uncertain"]=true;
			DictationDraftText textOdd=ReadByPlace(request,Field(0,"#3 "+DraftKit.Prompt("Shade")),fieldUnclear);
			Assert.AreEqual(0,textOdd.Spans.Count);
			StringAssert.StartsWith(textOdd.Questions[0],"Tooth: the answer could not be used");
			StringAssert.StartsWith(textOdd.Questions[1],"Shade: what was said about it was not clear");
		}

		///<summary>The practice puts its responses in another order, and the place that was A2 is now A1.</summary>
		[TestMethod]
		public void ADraftKeptOnTheJob_IsUsedAgain_OnlyWhileItsPlacesMeanTheSame() {
			using DictationRig rig=new DictationRig();
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow,hasFeatures:true);
			long jobNum=flow.Job!.JobNum;
			drafts.SetTemplate(DraftKit.NumFilling,"Filling");
			StringAssert.Contains(drafts.Text,"Shade: A2.");
			flow.Close();
			DictationDrafts Reopen(bool hasTemplateAnswers) {
				flow=rig.MakeFlow(speechSetup:SpeechSetup.ForTests(rig.MakeFolder(),areDraftsOn:true));
				DictationDrafts draftsAgain=DraftKit.MakeDrafts(rig,flow,actionOptions:x => x.HasTemplateAnswers=hasTemplateAnswers);
				flow.OpenJob(jobNum);
				draftsAgain.SetTemplate(DraftKit.NumFilling,"Filling");
				Assert.AreEqual(DictationDraftState.Made,draftsAgain.State,draftsAgain.StatusText);
				return draftsAgain;
			}
			Reopen(true);
			flow.Close();
			Assert.AreEqual(1,rig.Fake.ListDraftBodies.Count,"The one on the job.");
			AutoNoteControls.FillCacheFromTable(OpenPmsDentalBusiness.Crud.AutoNoteControlCrud.ListToTable(new[] { "After","Anesthetic","Isolation","Margin","Tooth" }
				.Select(x => AutoNoteControls.GetByDescript(x)).Append(DraftKit.Control("Shade","OneResponse","Which shade?","A3\r\nA1\r\nA2")).ToList(),"AutoNoteControl"));
			StringAssert.Contains(Reopen(true).Text,"Shade: A2.");
			flow.Close();
			Assert.AreEqual(2,rig.Fake.ListDraftBodies.Count,"A new one: place 1 is another shade now.");
			//One that has a name taken out is known all the same.
			JsonNode content=JsonNode.Parse(rig.Fake.Get(jobNum).Drafts!.Single().Content.GetRawText())!;
			content["Fields"]![2]!["Prompt"]="[birth date] (Which [patient]?)";
			content["Fields"]![2]!["Value"]="A[phone]";
			rig.Fake.Get(jobNum).Drafts!.Single().Content=JsonSerializer.SerializeToElement(content);
			StringAssert.Contains(Reopen(true).Text,"Shade: A2.");
			flow.Close();
			Assert.AreEqual(2,rig.Fake.ListDraftBodies.Count);
			//An API that lost the Feature: a prompt for each response again, so another request.
			rig.Fake.Get(jobNum).Kind="Template";
			Reopen(false);
			flow.Close();
			Assert.AreEqual(3,rig.Fake.ListDraftBodies.Count);
		}

		[TestMethod]
		public void ADictationOfBeforeDraftsWereTurnedOn_IsFilledIntoATemplateToo() {
			foreach(bool hasTemplateAnswers in new[] { true,false }) {
				using DictationRig rig=new DictationRig();
				DictationJobFlow flowBefore=rig.MakeReady(DraftKit.Dictated);
				long jobNum=flowBefore.Job!.JobNum;
				Assert.AreEqual("Note",rig.Fake.Get(jobNum).Kind);
				flowBefore.Close();
				rig.Fake.FuncDraft=DraftKit.Answer;
				DictationJobFlow flow=rig.MakeFlow(speechSetup:SpeechSetup.ForTests(rig.MakeFolder(),areDraftsOn:true,hasTemplateAnswers:hasTemplateAnswers));
				DictationDrafts drafts=DraftKit.MakeDrafts(rig,flow,actionOptions:x => x.HasTemplateAnswers=hasTemplateAnswers);
				flow.OpenJob(jobNum);
				drafts.SetTemplate(DraftKit.NumFilling,"Filling");
				Assert.AreEqual(hasTemplateAnswers ? DictationDraftState.Made : DictationDraftState.Failed,drafts.State);
				Assert.AreEqual(hasTemplateAnswers ? 1 : 0,rig.Fake.ListDraftBodies.Count);
				if(!hasTemplateAnswers) {
					Assert.AreEqual(DictationDraftTexts.OldJob,drafts.StatusText);
				}
				flow.Dispose();
			}
		}
		#endregion TemplateAnswers

		#region Segments
		private static SpeechJob MakeJob(string transcript,decimal? seconds,params (string? text,decimal start,decimal end)[] arrayPassages) {
			return new SpeechJob { JobNum=9,Transcript=transcript,AudioSeconds=seconds,
				Segments=arrayPassages.Select(x => new SpeechJobSegmentsItem { Text=x.text!,Start=x.start,End=x.end }).ToList() };
		}

		///<summary>The passage heard at this second, null for none.</summary>
		private static string? Words(string text,DictationPassages passages,double seconds,bool isCorrected) {
			(int start,int length)=passages.GetPlace(TimeSpan.FromSeconds(seconds),isCorrected);
			return length==0 ? null : text.Substring(start,length);
		}

		[TestMethod]
		public void Passages_AreFoundInTheTextAsItIsShown() {
			//New lines, a tab and a control character before the words: the text shown has other places.
			const string transcript="\r\n Upper left.\n\tUpper left.\u0007 Shade\tA2. ";
			const string shown="Upper left.\r\n Upper left. Shade A2.";
			DictationPassages passages=DictationPassages.Read(MakeJob(transcript,12m,(" Upper left.",0.5m,1),("Upper left. ",3,4),("  ",5,5),("Shade\tA2.",6,400)))!;
			Assert.AreEqual(3,passages.Count);
			Assert.AreEqual(TimeSpan.FromSeconds(0.5),passages.FindStart(0,true));
			Assert.AreEqual(TimeSpan.FromSeconds(3),passages.FindStart(shown.LastIndexOf("left",StringComparison.Ordinal),true),"The second of two that say the same.");
			Assert.AreEqual(TimeSpan.FromSeconds(6),passages.FindStart(shown.Length,false));
			Assert.IsNull(passages.FindStart(12,false),"Between two.");
			Assert.IsNull(Words(shown,passages,0.4,false),"Nothing is said yet.");
			Assert.AreEqual("Upper left.",Words(shown,passages,1.5,false));
			Assert.AreEqual((14,11),passages.GetPlace(TimeSpan.FromSeconds(5),false),"Until the next one begins.");
			Assert.AreEqual("Shade A2.",Words(shown,passages,500,false));
		}

		[TestMethod]
		public void PassagesThatCannotBeRight_AreNotUsed_AndNoWordIsLogged() {
			const string transcript="Tooth three. Tooth four. Tooth five.";
			foreach((string why,SpeechJob speechJob) in new[] {
				("order",MakeJob(transcript,10m,("Tooth three.",4,5),("Tooth four.",3,4))),
				("order",MakeJob(transcript,10m,("Tooth three.",-1,5))),
				("not in the text",MakeJob(transcript,10m,("Tooth four.",0,1),("Tooth three.",2,3))),
				("not in the text",MakeJob(transcript,10m,("Tooth three.",0,1),("Tooth three.",2,3))),
				("not in the text",MakeJob(transcript,10m,("Tooth six.",0,1))) })
			{
				List<string> listLog=new List<string>();
				Assert.IsNull(DictationPassages.Read(speechJob,listLog.Add));
				StringAssert.Contains(listLog.Single(),why);
				Assert.IsFalse(listLog[0].Contains("Tooth",StringComparison.Ordinal));
			}
			List<string> listLogMore=new List<string>();
			SpeechJob speechJobMany=MakeJob(transcript,10m);
			speechJobMany.Segments=Enumerable.Range(0,DictationPassages.MaxPassages+1).Select(x => new SpeechJobSegmentsItem { Text="" }).ToList();
			Assert.IsNull(DictationPassages.Read(speechJobMany,listLogMore.Add));
			SpeechJob speechJobNull=MakeJob(transcript,10m);
			speechJobNull.Segments!.Add(null!);
			Assert.IsNull(DictationPassages.Read(speechJobNull,listLogMore.Add));
			Assert.AreEqual(2,listLogMore.Count);
			//One that begins after the recording's end is left out, whatever number it says; the others play.
			DictationPassages passagesLeft=DictationPassages.Read(MakeJob(transcript,10m,("Tooth three.",0,11),("Tooth four.",10,11),("Tooth five.",decimal.MaxValue,decimal.MaxValue)))!;
			Assert.AreEqual(1,passagesLeft.Count);
			Assert.IsNull(passagesLeft.FindStart(transcript.Length-2,false));
			Assert.AreEqual(1,DictationPassages.Read(MakeJob(transcript,null,("Tooth three.",0,1),("Tooth four.",decimal.MaxValue,0)))!.Count);
			//None at all, as of an older job or a closed one: nothing is wrong.
			listLogMore.Clear();
			Assert.IsNull(DictationPassages.Read(new SpeechJob { JobNum=9,Transcript=transcript },listLogMore.Add));
			Assert.IsNull(DictationPassages.Read(MakeJob(transcript,10m),listLogMore.Add));
			Assert.IsNull(DictationPassages.Read(MakeJob("",10m,("x",0,1)),listLogMore.Add));
			Assert.AreEqual(0,listLogMore.Count);
		}

		[TestMethod]
		public void ACorrectedText_KeepsItsPassages_WhereTheirWordsAre() {
			DictationPassages passages=DictationPassages.Read(MakeJob(DraftKit.Dictated,16m,DraftKit.Passages.Select(x => ((string?)x.text,x.start,x.end)).ToArray()))!;
			TimeSpan? Find(string text,string words) {
				return passages.FindStart(text.IndexOf(words,StringComparison.Ordinal)+1,true);
			}
			//Typed before it, a word corrected in it, another added.
			string corrected="Exam. "+DraftKit.Dictated.Replace("number three","#3",StringComparison.Ordinal).Replace("Shade A2,","Shade A3 (confirmed),",StringComparison.Ordinal);
			passages.Edit("Exam. "+DraftKit.Dictated);
			passages.Edit(corrected);
			Assert.AreEqual(TimeSpan.Zero,Find(corrected,"#3"));
			Assert.AreEqual(TimeSpan.FromSeconds(8),Find(corrected,"confirmed"));
			Assert.AreEqual(TimeSpan.FromSeconds(12),Find(corrected,"tolerated"));
			Assert.IsNull(passages.FindStart(2,true),"Exam. was typed.");
			Assert.AreEqual("Shade A3 (confirmed), occlusion adjusted.",Words(corrected,passages,9,true));
			Assert.AreEqual("Shade A2, occlusion adjusted.",Words(DraftKit.Dictated,passages,9,false),"The text as transcribed is as it was.");
			//Written anew: nobody said it so. Taken out: it is nowhere.
			string anew=corrected.Replace("Two carpules of lidocaine, rubber dam.","Local anesthetic given; field isolated.",StringComparison.Ordinal)
				.Replace(" The patient tolerated the procedure well.","",StringComparison.Ordinal);
			passages.Edit(anew);
			Assert.IsNull(Find(anew,"isolated"));
			Assert.IsNull(Words(anew,passages,5,true));
			Assert.IsNull(Words(anew,passages,14,true));
			Assert.AreEqual(TimeSpan.FromSeconds(8),Find(anew,"confirmed"));
			passages.Edit("Something else altogether was typed here.");
			Assert.IsNull(passages.FindStart(3,true));
			//A text of an earlier window, put in whole over the one transcribed.
			passages=DictationPassages.Read(MakeJob(DraftKit.Dictated,16m,DraftKit.Passages.Select(x => ((string?)x.text,x.start,x.end)).ToArray()))!;
			passages.Edit(corrected);
			Assert.AreEqual(TimeSpan.FromSeconds(12),Find(corrected,"tolerated"));
			Assert.AreEqual(TimeSpan.FromSeconds(8),Find(corrected,"confirmed"));
		}

		[TestMethod]
		public void TheRecording_PlaysFromAPlaceInIt_AndFromItsStartWhenItHasNoSuchPlace() {
			byte[] arrayFile=FakeDictationRecorder.MakeWav(2);
			for(int i=PcmWavFile.HeaderBytes;i<arrayFile.Length;i++) {
				arrayFile[i]=(byte)(i%251);
			}
			byte[] arrayCut=PcmWavFile.CutFrom(arrayFile,TimeSpan.FromSeconds(0.5))!;
			using(MemoryStream memoryStream=new MemoryStream(arrayCut)) {
				Assert.AreEqual(TimeSpan.FromSeconds(1.5),PcmWavFile.Check(memoryStream,out string problem),problem);
			}
			CollectionAssert.AreEqual(arrayFile.Skip(PcmWavFile.HeaderBytes+16000).ToArray(),arrayCut.Skip(PcmWavFile.HeaderBytes).ToArray());
			CollectionAssert.AreEqual(arrayFile,PcmWavFile.CutFrom(arrayFile,TimeSpan.Zero));
			Assert.IsNull(PcmWavFile.CutFrom(arrayFile,TimeSpan.FromSeconds(2)));
			Assert.IsNull(PcmWavFile.CutFrom(arrayFile,TimeSpan.FromSeconds(-1)));
			Assert.IsNull(PcmWavFile.CutFrom(new byte[80],TimeSpan.FromMilliseconds(1)),"No file of ours.");
			using DictationRig rig=new DictationRig();
			DraftKit.Open(rig,out DictationJobFlow flow,passages:DraftKit.Passages);
			foreach((double asked,double given) in new[] { (0d,0d),(4d,4d),(15.5,15.5),(16d,0d),(9999d,0d) }) {
				DictationAudio? dictationAudio=null;
				flow.Play(x => dictationAudio=x,TimeSpan.FromSeconds(asked));
				Assert.AreEqual("",dictationAudio!.Problem);
				Assert.AreEqual(TimeSpan.FromSeconds(given),dictationAudio.Start);
				Assert.AreEqual(PcmWavFile.HeaderBytes+(int)((16-given)*32000),dictationAudio.Bytes.Length);
			}
			flow.Dispose();
		}
		#endregion Segments

		#region DocumentChange
		private static JsonObject GetContext(string body) {
			return JsonNode.Parse(body)!["Context"]!.AsObject();
		}

		[TestMethod]
		public void WriteAgain_SendsWhatToChange_BesideTheText() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.ReferralLetter,x => x.HasDocumentChange=true);
			Assert.IsNull(GetContext(rig.Fake.ListDraftBodies[0])["Change"],"There is nothing to change yet.");
			Assert.IsNull(GetContext(rig.Fake.ListDraftBodies[0])["Previous"]);
			string source=rig.Fake.ListJobs[0].Transcript!;
			documentDraft.SetMain(documentDraft.Main!.Text+" Jane Sample says hello to Robin Specimen, DMD.");
			documentDraft.Write("shorter, and\r\nleave Jane out");
			Assert.AreEqual(DocumentDraftState.Written,documentDraft.State,documentDraft.Problem);
			JsonObject context=GetContext(rig.Fake.ListDraftBodies[1]);
			Assert.AreEqual("shorter, and leave [patient] out",(string?)context["Change"]);
			string previous=(string)context["Previous"]!;
			StringAssert.StartsWith(previous,"Thank you for seeing [patient name] about tooth 30.");
			StringAssert.Contains(previous,"Please call us at [practice phone]");
			StringAssert.EndsWith(previous," [patient name] says hello to [doctor].");
			string sourceAgain=rig.Fake.ListJobs[1].Transcript!;
			Assert.AreEqual(source,sourceAgain,"What it is written from is the chart's texts alone, the same as before.");
			foreach(string token in DocumentNames.Tokens) {
				StringAssert.Contains(sourceAgain,token,"One of the program's words that the source lacks would be marked.");
			}
			foreach(string word in new[] { "Jane","Sample","Robin","Specimen","Example Dental","555-0142" }) {
				Assert.IsFalse(string.Concat(rig.Fake.ListDraftBodies).Contains(word,StringComparison.OrdinalIgnoreCase),word+" is sent");
			}
			foreach(string word in new[] { "shorter","hello","aches","Jane" }) {
				Assert.IsFalse(GetLogged(rig).Contains(word,StringComparison.OrdinalIgnoreCase),word+" is in the log");
			}
			//Written anew from what is ticked: no line, so nothing to change.
			documentDraft.Write("  ");
			Assert.IsNull(GetContext(rig.Fake.ListDraftBodies[2])["Change"]);
			Assert.IsNull(GetContext(rig.Fake.ListDraftBodies[2])["Previous"]);
		}

		[TestMethod]
		public void WithoutTheFeature_WhatToChangeStandsUnderTheText_AsBefore() {
			using DictationRig rig=new DictationRig();
			rig.Fake.HasDocumentChange=false;
			rig.Fake.HasPlaceholderKinds=false;
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.ReferralLetter);
			documentDraft.Write("shorter");
			Assert.AreEqual(DocumentDraftState.Written,documentDraft.State,documentDraft.Problem);
			StringAssert.Contains(rig.Fake.ListJobs[1].Transcript,"What to change (asked by the practice; not from the chart)\r\nshorter\r\n");
			StringAssert.Contains(rig.Fake.ListJobs[1].Transcript,"The draft before (not from the chart)\r\nThank you for seeing [patient name]");
			CollectionAssert.AreEquivalent(new[] { "ToothNumbering","DocumentType" },GetContext(rig.Fake.ListDraftBodies[1]).Where(x => x.Value!=null).Select(x => x.Key).ToArray());
		}

		[TestMethod]
		public void WhatIsSentAlong_KeepsTheApisBounds() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.ReferralLetter,x => x.HasDocumentChange=true);
			//Each Jane becomes a longer word; none is sent in half.
			documentDraft.Write(string.Concat(Enumerable.Repeat("Jane ",120)));
			Assert.AreEqual(DocumentDraftState.Written,documentDraft.State,documentDraft.Problem);
			string change=(string)GetContext(rig.Fake.ListDraftBodies[1])["Change"]!;
			Assert.IsTrue(change.Length<=DocumentRequestText.MaxChange && change.Length>480,change.Length.ToString());
			StringAssert.EndsWith(change,"[patient]");
			Assert.AreEqual("[doctor] and",DocumentNames.Cut("[doctor] and [practice phone]",20));
			Assert.AreEqual("[doctor]",DocumentNames.Cut("[doctor]",8));
			//A draft too long to go along: the line alone.
			documentDraft.SetMain(new string('x',DocumentRequestText.MaxPrevious+1));
			documentDraft.Write("shorter");
			Assert.AreEqual(DocumentDraftState.Written,documentDraft.State,documentDraft.Problem);
			Assert.AreEqual("shorter",(string?)GetContext(rig.Fake.ListDraftBodies[2])["Change"]);
			Assert.IsNull(GetContext(rig.Fake.ListDraftBodies[2])["Previous"]);
		}

		///<summary>What the line or the draft before says is no word of the chart's.</summary>
		[TestMethod]
		public void WhatIsOnlyInTheChange_IsNotFoundInTheNotes() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Write(rig,DocumentKind.VisitSummary,x => x.HasDocumentChange=true);
			rig.Fake.FuncDraft=(x,y) => DocumentKit.Document(new[] { "The change asks for amoxicillin, which the chart text does not have." },
				DraftKit.Sentence(y,"Tooth 17 was taken out.","Tooth 17 not restorable"),DraftKit.Sentence(y,"Take amoxicillin 500 mg.","amoxicillin 500 mg"));
			documentDraft.Write("say that they take amoxicillin 500 mg, and add aftercare");
			CollectionAssert.AreEqual(new[] { "Take amoxicillin 500 mg." },documentDraft.GetChecks().Where(x => x.Kind==DocumentCheckKind.NotFound).Select(x => x.What).ToArray());
			CollectionAssert.IsSubsetOf(new[] { "amoxicillin","500 mg" },documentDraft.GetChecks().Where(x => x.IsDrug).Select(x => x.What).ToArray());
			Assert.IsTrue(documentDraft.GetChecks().Any(x => x.Kind==DocumentCheckKind.Question && x.What.StartsWith("The change asks",StringComparison.Ordinal)));
			Assert.AreEqual(true,(bool?)GetContext(rig.Fake.ListDraftBodies[1])["Aftercare"],"Aftercare is asked for each time, by its own field.");
		}
		#endregion DocumentChange

		#region PlaceholderKinds
		private static readonly (string word,string why)[] _arrayKinds={ ("[birth date]","A birth date was"),("[phone]","A phone number was"),("[email]","An e-mail address was"),
			("[address]","An address was"),("[number]","A chart, insurance or Social Security number was") };

		[TestMethod]
		public void InADocument_EachKindIsSaid_AndStopsTheText_AndIsNeverFilled() {
			using DictationRig rig=new DictationRig();
			foreach((string word,string why) in _arrayKinds.Append(("[patient]","A name or number was"))) {
				DocumentDraft documentDraft=DocumentKit.Open(rig,DocumentKind.ReferralLetter,x => x.HasPlaceholderKinds=true);
				rig.Fake.FuncDraft=(x,y) => DocumentKit.Document(Array.Empty<string>(),DraftKit.Sentence(y,"The mother can be reached, "+word+", at any time.","evaluate #30"));
				documentDraft.Open();
				documentDraft.Write();
				Assert.AreEqual("Kinds",(string?)GetContext(rig.Fake.ListDraftBodies.Last())["Placeholders"]);
				StringAssert.Contains(documentDraft.Main!.Text,word,"[phone] is not the practice's.");
				DocumentCheck documentCheck=documentDraft.GetChecks().Single(x => x.Kind==DocumentCheckKind.Blank);
				Assert.AreEqual(word,documentCheck.What);
				StringAssert.StartsWith(documentCheck.Why,why);
				StringAssert.Contains(documentDraft.GetUseProblem(),word);
				documentDraft.SetMain(documentDraft.Main.Text.Replace(word,"at home",StringComparison.Ordinal));
				Assert.AreEqual("",documentDraft.GetUseProblem());
			}
			Assert.AreEqual(DocumentDraftTexts.Blank,DocumentDraftTexts.GetWhyBlank("[date]"));
		}

		[TestMethod]
		public void InADictationsDraft_EachKindIsMarked_AndSaid() {
			const string transcript="Jane Sample, born 2/14/1980, tolerated it well.";
			DictationDraftRequest request=DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal,hasPlaceholderKinds:true);
			Assert.AreEqual("Kinds",request.Context.Placeholders);
			Assert.IsNull(DictationDraftRequest.ForSummary(ToothNumberingNomenclature.Universal).Context.Placeholders,"An older API refuses it.");
			DictationDraftText Read(string text) {
				JsonObject sentence=DraftKit.Sentence(transcript,text,"tolerated it well");
				//The API finds a quote with the word where what was taken out stood.
				sentence["Quotes"]!.AsArray().Add(new JsonObject { ["Text"]="born [birth date], tolerated",["Verified"]=true,["Offset"]=13,["Length"]=25 });
				return DictationDraftReader.Read(DraftKit.Draft(request,DraftKit.Summary(Array.Empty<string>(),sentence)),request,transcript,null);
			}
			foreach((string word,string why) in _arrayKinds) {
				DictationDraftSpan span=Read("Seen today, "+word+", and tolerated it well.").Spans.Single();
				Assert.AreEqual(DictationMark.TakenOut,span.Mark,word);
				StringAssert.StartsWith(DictationDraftTexts.GetWhy(span),why);
				Assert.AreEqual(2,span.Quotes.Count);
			}
			Assert.AreEqual("A name and a birth date were taken out: write them in, or take this out",
				DictationDraftTexts.GetWhy(Read("[patient], born [Birth Date], tolerated it well.").Spans.Single()));
			Assert.AreEqual(DictationDraftTexts.TakenOut,DictationDraftTexts.GetWhy(Read("[patient] tolerated it well.").Spans.Single()),"[patient] alone can be any of them.");
			//In a filled blank too.
			DictationDraftRequest template=DraftKit.Request(hasTemplateAnswers:true);
			DictationDraftText textFilled=ReadByPlace(template,Field(0,"#3, call [phone]"));
			Assert.AreEqual(DictationMark.TakenOut,textFilled.Spans.Single().Mark);
			StringAssert.Contains(textFilled.Text,"Tooth: #3, call [phone]");
		}

		[TestMethod]
		public void ALettersSignature_WithANumberTakenOut_IsOneAllTheSame() {
			DocumentRequestText documentRequestText=DocumentRequestText.Build(DocumentKind.ReferralLetter,DocumentKit.GetSources(DocumentKind.ReferralLetter).Items);
			JsonNode jsonNode=DocumentKit.Document(Array.Empty<string>(),DraftKit.Sentence(documentRequestText.Text,"The tooth aches at night."),
				DraftKit.Sentence(documentRequestText.Text,"Sincerely,\n[patient]\n[phone]"));
			Assert.AreEqual("The tooth aches at night.",DocumentDraftReader.Read(new SpeechDraft { Kind="Document",Content=JsonSerializer.SerializeToElement(jsonNode),Model="example-model" },
				DocumentKind.ReferralLetter,documentRequestText,DocumentKit.GetNames(DocumentKind.ReferralLetter),false).Main.Text);
		}
		#endregion PlaceholderKinds

		#region Aftercare
		[TestMethod]
		public void AftercareThatWasWithheld_IsSaid_WithItsReason() {
			const string reason="The general aftercare was left out: a paragraph named a medicine.";
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Open(rig,DocumentKind.VisitSummary);
			string[] arrayQuestions={ reason };
			rig.Fake.FuncDraft=(x,y) => DocumentKit.Document(arrayQuestions,DraftKit.Sentence(y,"Tooth 17 was taken out.","Tooth 17 not restorable"));
			documentDraft.Open();
			documentDraft.Write();
			Assert.IsNull(documentDraft.Aftercare);
			StringAssert.EndsWith(documentDraft.GetDraftLine(),DocumentDraftTexts.AftercareNotThereAsks);
			DocumentCheck documentCheck=documentDraft.GetChecks().Single(x => x.Kind==DocumentCheckKind.Question);
			Assert.AreEqual(reason,documentCheck.What);
			Assert.AreEqual(DocumentDraftTexts.Remark,documentCheck.Why,"It asks nothing.");
			arrayQuestions=Array.Empty<string>();
			documentDraft.Write();
			StringAssert.EndsWith(documentDraft.GetDraftLine(),DocumentDraftTexts.AftercareNotThere);
			//There, and taken out by the user: nothing is missing.
			rig.Fake.FuncDraft=DocumentKit.Answer;
			documentDraft.Write();
			documentDraft.TakeOutAftercare();
			Assert.IsFalse(documentDraft.GetDraftLine().Contains("aftercare",StringComparison.OrdinalIgnoreCase));
		}

		[TestMethod]
		public void ADraftThatOnlyAsks_ShowsItsQuestions() {
			using DictationRig rig=new DictationRig();
			DocumentDraft documentDraft=DocumentKit.Open(rig,DocumentKind.ClaimNarrative,x => x.HasDocumentChange=true);
			rig.Fake.FuncDraft=(x,y) => DocumentKit.Document(new[] { "Which tooth is this about?" });
			documentDraft.Open();
			documentDraft.Write();
			Assert.AreEqual(DocumentDraftState.Written,documentDraft.State,documentDraft.Problem);
			Assert.AreEqual(DocumentDraftTexts.OnlyQuestions,documentDraft.GetDraftLine());
			Assert.AreEqual("Which tooth is this about?",documentDraft.GetChecks().Single().What);
			Assert.AreEqual(DocumentDraftTexts.Question,documentDraft.GetChecks().Single().Why);
			Assert.AreEqual(DocumentDraftTexts.NoText,documentDraft.GetUseProblem());
			documentDraft.Write("tooth 14");
			Assert.IsNull(GetContext(rig.Fake.ListDraftBodies[1])["Previous"],"There is no draft before.");
			documentDraft.SetMain("The cusp broke off.");
			Assert.AreEqual("",documentDraft.GetUseProblem());
			StringAssert.StartsWith(documentDraft.GetDraftLine(),DocumentDraftTexts.ReadFirst);
			//Nothing at all is still no draft.
			rig.Fake.FuncDraft=(x,y) => DocumentKit.Document(Array.Empty<string>());
			documentDraft.Write("again");
			Assert.AreEqual(DocumentDraftTexts.Unusable,documentDraft.Problem);
			Assert.AreEqual("The cusp broke off.",documentDraft.Main!.Text);
			documentDraft.Close();
		}
		#endregion Aftercare
	}
}
