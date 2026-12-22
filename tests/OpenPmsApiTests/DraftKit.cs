// SCRIBE-3: what the tests of drafts share: a practice's auto notes of every prompt type (put into the caches, no database), drafts as the API answers
// them (each quote looked for in the transcript and marked, as the API does), and DictationDrafts over the dictation rig. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	public static class DraftKit {
		public const long NumFilling=21;
		public const long NumCrown=22;
		public const long NumPlain=23;
		public const string Dictated="Composite on number three, occlusal and distal. Two carpules of lidocaine, rubber dam. Shade A2, occlusion adjusted. The patient tolerated "
			+"the procedure well.";
		public static readonly string TextFilling="Tooth: "+Prompt("Tooth")+"\r\nAnesthetic: "+Prompt("Anesthetic")+".\r\nShade: "+Prompt("Shade")
			+". Isolation: "+Prompt("Isolation")+".\r\n"+Prompt("After")+"\r\nDone: "+AutoNoteProcedures.GetPromptText()+"\r\n"+Prompt("Not in the list");

		public static string Prompt(string name) {
			return "[Prompt:\""+name+"\"]";
		}

		///<summary>The practice's auto notes and prompts: Filling (every type), Crown Prep (brought in by a response of After), Plain (no blanks).</summary>
		public static void SetAutoNotes(IEnumerable<AutoNote>? listAutoNotesMore=null,IEnumerable<AutoNoteControl>? listAutoNoteControlsMore=null) {
			List<AutoNote> listAutoNotes=new List<AutoNote> {
				new AutoNote { AutoNoteNum=NumCrown,AutoNoteName="Crown Prep",MainText="Margin: "+Prompt("Margin")+", shade "+Prompt("Shade")+".\r\n" },
				new AutoNote { AutoNoteNum=NumFilling,AutoNoteName="Filling",MainText=TextFilling },
				new AutoNote { AutoNoteNum=NumPlain,AutoNoteName="Plain",MainText="Post-op instructions given." },
			};
			List<AutoNoteControl> listAutoNoteControls=new List<AutoNoteControl> {
				Control("After","OneResponse","What comes after?","Nothing else.\r\nReferred.\r\nCrown needed : {Crown Prep}"),
				Control("Anesthetic","MultiResponse","Which anesthetic?","Lidocaine 1:100,000\r\nArticaine\r\nTopical"),
				Control("Isolation","Text","Isolation",""),
				Control("Margin","OneResponse","","Shoulder\r\nChamfer"),
				Control("Shade","OneResponse","Which shade?","A1\r\nA2\r\nA3"),
				Control("Tooth","Text","Which tooth?",""),
			};
			AutoNotes.FillCacheFromTable(OpenPmsDentalBusiness.Crud.AutoNoteCrud.ListToTable(listAutoNotes.Concat(listAutoNotesMore??Array.Empty<AutoNote>()).ToList(),"AutoNote"));
			AutoNoteControls.FillCacheFromTable(OpenPmsDentalBusiness.Crud.AutoNoteControlCrud.ListToTable(
				listAutoNoteControls.Concat(listAutoNoteControlsMore??Array.Empty<AutoNoteControl>()).ToList(),"AutoNoteControl"));
		}

		///<summary>For the tests that follow, which read a database's.</summary>
		public static void ClearAutoNotes() {
			AutoNotes.ClearCache();
			AutoNoteControls.ClearCache();
		}

		public static AutoNoteControl Control(string descript,string type,string label,string options) {
			return new AutoNoteControl { Descript=descript,ControlType=type,ControlLabel=label,ControlOptions=options };
		}

		public static AutoNoteTemplate Template(long autoNoteNum=NumFilling) {
			return AutoNoteTemplate.Build(AutoNotes.GetWhere(x => x.AutoNoteNum==autoNoteNum).Single());
		}

		public static DictationDraftRequest Request(long autoNoteNum=NumFilling,bool hasTemplateAnswers=false) {
			return DictationDraftRequest.ForTemplate(ToothNumberingNomenclature.Universal,Template(autoNoteNum),hasTemplateAnswers);
		}

		///<summary>Dictated as the transcription service posts it: a passage every 4 seconds, from the start on.</summary>
		public static readonly (string text,decimal start,decimal end)[] Passages={ ("Composite on number three, occlusal and distal.",0m,3.6m),
			("Two carpules of lidocaine, rubber dam.",4m,7.2m),("Shade A2, occlusion adjusted.",8m,11.5m),("The patient tolerated the procedure well.",12m,15.9m) };

		#region Drafts as the API answers them
		///<summary>A quote, looked for in the transcript as the API does.</summary>
		private static JsonObject Quote(string transcript,string text) {
			int offset=transcript.IndexOf(text,StringComparison.OrdinalIgnoreCase);
			return new JsonObject { ["Text"]=text,["Verified"]=offset>=0,["Offset"]=offset>=0 ? offset : (JsonNode?)null,
				["Length"]=offset>=0 ? text.Length : (JsonNode?)null,["Start"]=null };
		}

		private static (JsonArray quotes,bool isVerified) Quotes(string transcript,string[] arrayQuotes) {
			JsonArray jsonArray=new JsonArray(arrayQuotes.Select(x => (JsonNode)Quote(transcript,x)).ToArray());
			return (jsonArray,arrayQuotes.Length>0 && arrayQuotes.All(x => transcript.Contains(x,StringComparison.OrdinalIgnoreCase)));
		}

		public static JsonObject Sentence(string transcript,string text,params string[] arrayQuotes) {
			(JsonArray quotes,bool isVerified)=Quotes(transcript,arrayQuotes);
			return new JsonObject { ["Text"]=text,["Quotes"]=quotes,["Verified"]=isVerified };
		}

		public static JsonObject Summary(string[] arrayQuestions,params JsonObject[] arraySentences) {
			return new JsonObject { ["Note"]=string.Join(" ",arraySentences.Select(x => (string?)x["Text"])),["Sentences"]=new JsonArray(arraySentences),
				["Questions"]=new JsonArray(arrayQuestions.Select(x => (JsonNode)x!).ToArray()) };
		}

		///<summary>A field; value null: nothing was said about it.</summary>
		public static JsonObject Field(string transcript,string prompt,string? value,bool isUncertain=false,params string[] arrayQuotes) {
			(JsonArray quotes,bool isVerified)=Quotes(transcript,arrayQuotes);
			return new JsonObject { ["Prompt"]=prompt,["Value"]=value,["Uncertain"]=isUncertain,["Quotes"]=quotes,["Verified"]=isVerified };
		}

		public static JsonObject Fields(params JsonObject[] arrayFields) {
			return new JsonObject { ["Fields"]=new JsonArray(arrayFields),["Questions"]=new JsonArray() };
		}

		///<summary>The language model at work on Dictated: a summary with one sentence the dictation does not hold, and the template's fields.</summary>
		public static JsonNode Answer(SpeechDraftRequest speechDraftRequest,string transcript) {
			if(speechDraftRequest.Kind==DictationDraftRequest.KindSummary) {
				return Summary(new[] { "Was a liner placed?" },
					Sentence(transcript,"#3 OD composite, shade A2.","Composite on number three, occlusal and distal","Shade A2"),
					Sentence(transcript,"Anesthetic: 2 carpules lidocaine; rubber dam isolation.","Two carpules of lidocaine, rubber dam"),
					Sentence(transcript,"Post-operative instructions were given."),
					Sentence(transcript,"Occlusion adjusted; patient tolerated the procedure well.","occlusion adjusted","The patient tolerated the procedure well"));
			}
			return Fields(speechDraftRequest.Context!.TemplatePrompts!.Select((x,i) => WithPlaces(FieldFor(transcript,x),x,i)).ToArray());
		}

		///<summary>A field as an API with Feature TemplateAnswers writes it: with its prompt's place and those of the options it chose.</summary>
		public static JsonObject WithPlaces(JsonObject field,SpeechDraftContextTemplatePromptsItem prompt,int place) {
			List<string> listOptions=prompt.Options??new List<string>();
			List<string> listChosen=((string?)field["Value"]??"").Split('|').Where(x => listOptions.Contains(x)).ToList();
			field["Index"]=place;
			field["Values"]=prompt.Several==true ? new JsonArray(listChosen.Select(x => (JsonNode)x!).ToArray()) : null;
			field["OptionIndexes"]=listOptions.Count==0 ? null : new JsonArray(listChosen.Select(x => (JsonNode)listOptions.IndexOf(x)).ToArray());
			if(prompt.Several==true) {
				field["Value"]=null;
			}
			return field;
		}

		private static JsonObject FieldFor(string transcript,SpeechDraftContextTemplatePromptsItem prompt) {
			if(prompt.Name.StartsWith("Tooth",StringComparison.Ordinal)) {
				return Field(transcript,prompt.Name,"#3, occlusal and distal",false,"number three, occlusal and distal");
			}
			if(prompt.Several==true) {
				return Field(transcript,prompt.Name,"Lidocaine 1:100,000",true,"Two carpules of lidocaine");
			}
			if(prompt.Name.Contains("Lidocaine",StringComparison.Ordinal)) {
				return Field(transcript,prompt.Name,"Yes",true,"Two carpules of lidocaine");
			}
			if(prompt.Name.StartsWith("Shade",StringComparison.Ordinal)) {
				return Field(transcript,prompt.Name,"A2",false,"Shade A2");
			}
			if(prompt.Name.StartsWith("Isolation",StringComparison.Ordinal)) {
				return Field(transcript,prompt.Name,"Rubber dam and retraction cord",false,"rubber dam and cord");
			}
			return Field(transcript,prompt.Name,null);
		}

		public static SpeechDraft Draft(DictationDraftRequest dictationDraftRequest,JsonNode jsonNodeContent) {
			return new SpeechDraft { Kind=dictationDraftRequest.Kind,Content=JsonSerializer.SerializeToElement(jsonNodeContent),Model="example-model" };
		}
		#endregion Drafts as the API answers them

		///<summary>A flow whose text can be checked in the practice's drafts: As Dictated is shown first unless choice says otherwise. hasFeatures: over an API with
		///the Features TemplateAnswers and PlaceholderKinds. passages: the dictation's; its recording is then 16 seconds long.</summary>
		public static DictationDrafts Open(DictationRig rig,out DictationJobFlow dictationJobFlow,string text=Dictated,DictationDraftChoice? dictationDraftChoice=null,
			Action<DictationDraftOptions>? actionOptions=null,bool hasFeatures=false,IEnumerable<(string text,decimal start,decimal end)>? passages=null)
		{
			rig.Fake.FuncDraft=Answer;
			if(passages!=null) {
				rig.ActionRecorderMade=x => {
					x.Elapsed=TimeSpan.FromSeconds(16);
					x.SecondsWritten=16;
				};
			}
			if(hasFeatures) {
				Action<DictationDraftOptions>? actionMore=actionOptions;
				actionOptions=x => {
					x.HasTemplateAnswers=true;
					x.HasPlaceholderKinds=true;
					actionMore?.Invoke(x);
				};
			}
			dictationJobFlow=rig.MakeFlow(new DictationTarget(DictationPlaceKind.GroupNote,DictationRig.PatNum,DictationRig.ProcNum,
				words:"Group note of Xaviera Recognisable"),SpeechSetup.ForTests(rig.MakeFolder(),areDraftsOn:true,hasTemplateAnswers:hasFeatures));
			DictationDrafts dictationDrafts=MakeDrafts(rig,dictationJobFlow,dictationDraftChoice,actionOptions);
			dictationJobFlow.Start("");
			dictationJobFlow.StopAndSend();
			rig.Fake.Transcribe(dictationJobFlow.Job!.JobNum,text,passages);
			rig.Events.Send("speech.job.transcribed",dictationJobFlow.Job.JobNum);
			Assert.AreEqual(DictationFlowState.Ready,dictationJobFlow.State);
			return dictationDrafts;
		}

		public static DictationDrafts MakeDrafts(DictationRig rig,DictationJobFlow dictationJobFlow,DictationDraftChoice? dictationDraftChoice=null,
			Action<DictationDraftOptions>? actionOptions=null)
		{
			DictationDraftOptions dictationDraftOptions=new DictationDraftOptions(rig.Client) {
				Choice=dictationDraftChoice??new DictationDraftChoice(),
				FuncToothNumbering=() => InBackground(rig,ToothNumberingNomenclature.Universal),
				FuncReadAutoNote=x => InBackground(rig,AutoNotes.GetWhere(y => y.AutoNoteNum==x).FirstOrDefault()),
				FuncReadProcedures=() => InBackground(rig,new List<Procedure>()),
				ActionBackground=rig.InBackground,ActionInvoke=rig.OnUi,ActionLog=rig.ListLog.Add,
			};
			actionOptions?.Invoke(dictationDraftOptions);
			return new DictationDrafts(dictationJobFlow,dictationDraftOptions);
		}

		private static T InBackground<T>(DictationRig rig,T value) {
			Assert.IsTrue(rig.IsInBackground,"The database is asked off the UI thread.");
			return value;
		}
	}
}
