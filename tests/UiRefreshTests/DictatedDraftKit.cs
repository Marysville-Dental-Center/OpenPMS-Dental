// SCRIBE-4b, SCRIBE-6: drafts as the OpenPMS API answers them, read by the program with the lists of the practice in the scratch database: what the Chart's Dictation tab is
// shown and tested with. For the gallery (DictatedListsGallery) and the tests of the real Chart (tests/FB2Tests/DictatedListsTabTests.cs, which compiles this file too).
// Synthetic words only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace UiRefreshTests {
	internal static class DictatedDraftKit {
		private static long _jobNumLast=500;

		public static JsonObject Quote(string said,string text) {
			int offset=said.IndexOf(text,StringComparison.OrdinalIgnoreCase);
			return new JsonObject { ["Text"]=text,["Verified"]=offset>=0,["Offset"]=offset>=0 ? offset : (JsonNode?)null,["Length"]=offset>=0 ? text.Length : (JsonNode?)null,["Start"]=null };
		}

		private static void AddQuote(JsonObject jsonObject,string said,string quote) {
			jsonObject["Quotes"]=new JsonArray(Quote(said,quote));
			jsonObject["Verified"]=said.Contains(quote,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>An item of a treatment. procCode "": none was chosen.</summary>
		public static JsonObject Item(string said,string kind,string quote,string procCode,string teeth="",string surfaces="",string area="",string note="",string question="",
			long priorityNum=0,int units=1)
		{
			JsonObject jsonObject=new JsonObject { ["Kind"]=kind,["ToothNum"]=teeth,["Surfaces"]=surfaces,["Area"]=area,["CodeNum"]=procCode=="" ? 0 : ProcedureCodes.GetCodeNum(procCode),
				["Units"]=units,["PriorityDefNum"]=priorityNum,["PrognosisDefNum"]=0,["Words"]="",["DoneHere"]=false,["Note"]=note,["Question"]=question };
			AddQuote(jsonObject,said,quote);
			return jsonObject;
		}

		public static JsonObject Step(string said,string kind,string text,string quote,string? when=null,params string[] arrayCodes) {
			JsonObject jsonObject=new JsonObject { ["Kind"]=kind,["Text"]=text,["ProcCodes"]=new JsonArray(arrayCodes.Select(x => (JsonNode)x!).ToArray()),["When"]=when,["ProvNum"]=null,
				["Question"]=null };
			AddQuote(jsonObject,said,quote);
			return jsonObject;
		}

		public static JsonObject Flag(string said,string kind,string text,string quote,string? question=null) {
			JsonObject jsonObject=new JsonObject { ["Kind"]=kind,["Text"]=text,["Question"]=question };
			AddQuote(jsonObject,said,quote);
			return jsonObject;
		}

		public static JsonObject Sentence(string said,string text,string quote) {
			return new JsonObject { ["Text"]=text,["Quotes"]=new JsonArray(Quote(said,quote)),["Verified"]=true };
		}

		///<summary>A dictation in which each item is said in a sentence of its own (Item, its quote), and then what the note's sentences rest on.</summary>
		public static DictationListResult Said(long patNum,(string Said,Func<string,JsonObject> FuncItem)[] arrayItems,string[]? arrayQuestions=null,(string Text,string Said)[]? arraySentences=null,
			long jobNum=0)
		{
			string said=string.Join(". ",arrayItems.Select(x => x.Said).Concat((arraySentences??Array.Empty<(string,string)>()).Select(x => x.Item2)
				.Where(x => !arrayItems.Any(y => y.Said==x))))+".";
			return Treatment(patNum,said,arrayItems.Select(x => x.FuncItem(said)).ToArray(),arrayQuestions,arraySentences?.Select(x => Sentence(said,x.Text,x.Said)).ToArray(),jobNum:jobNum);
		}

		///<summary>dateDictated: today when it is not given.</summary>
		public static DictationListResult Treatment(long patNum,string said,JsonObject[] arrayItems,string[]? arrayQuestions=null,JsonObject[]? arraySentences=null,long procNum=0,long jobNum=0,
			DateTime? dateDictated=null)
		{
			return Read(new DictationTarget(DictationPlaceKind.Treatment,patNum,procNum),said,new JsonObject { ["Items"]=new JsonArray(arrayItems),["Note"]=null,
				["Sentences"]=new JsonArray(arraySentences??Array.Empty<JsonObject>()),["Questions"]=Texts(arrayQuestions) },jobNum,dateDictated);
		}

		public static DictationListResult Steps(long patNum,string said,JsonObject[] arraySteps,string[]? arrayQuestions=null,long jobNum=0) {
			return Read(new DictationTarget(DictationPlaceKind.NextSteps,patNum,0),said,new JsonObject { ["Steps"]=new JsonArray(arraySteps),["Questions"]=Texts(arrayQuestions) },jobNum);
		}

		public static DictationListResult Flags(long patNum,string said,params JsonObject[] arrayFlags) {
			return Read(new DictationTarget(DictationPlaceKind.MedHistory,patNum,0),said,new JsonObject { ["Flags"]=new JsonArray(arrayFlags),["Questions"]=new JsonArray() },0);
		}

		public static DictationListResult Lab(long patNum,string said,string restoration,string tooth,string material,string shade,string? due,string instructions,params string[] arrayQuestions) {
			return LabOf(null,patNum,said,restoration,tooth,material,shade,due,instructions,arrayQuestions);
		}

		public static DictationListResult LabOf(DateTime? dateDictated,long patNum,string said,string restoration,string tooth,string material,string shade,string? due,string instructions,
			params string[] arrayQuestions)
		{
			JsonObject jsonObject=new JsonObject { ["Restoration"]=restoration,["Teeth"]=new JsonArray(tooth),["Material"]=material,["Shade"]=shade,["DueDate"]=due,["Instructions"]=instructions,
				["Questions"]=Texts(arrayQuestions) };
			AddQuote(jsonObject,said,said);
			return Read(new DictationTarget(DictationPlaceKind.LabCase,patNum,0),said,jsonObject,0,dateDictated);
		}

		private static JsonArray Texts(string[]? arrayTexts) {
			return new JsonArray((arrayTexts??Array.Empty<string>()).Select(x => (JsonNode)x!).ToArray());
		}

		private static DictationListResult Read(DictationTarget dictationTarget,string said,JsonObject content,long jobNum,DateTime? dateDictated=null) {
			DictationDraftRequest dictationDraftRequest=DictationDraftRequest.ForList(dictationTarget);
			SpeechDraft speechDraft=new SpeechDraft { Kind=dictationDraftRequest.Kind,Content=JsonSerializer.SerializeToElement(content),Model="example-model" };
			bool isTreatment=dictationTarget.Kind==DictationPlaceKind.Treatment;
			return new DictationListResult(dictationTarget,jobNum!=0 ? jobNum : ++_jobNumLast,speechDraft.Kind,
				isTreatment ? DictationDraftReader.ReadTreatment(speechDraft,dictationDraftRequest,said) : null,
				isTreatment ? null : DictationDraftReader.ReadOrders(speechDraft,dictationDraftRequest,said),said,dateDictated:dateDictated);
		}

		///<summary>As the host does once the draft is there.</summary>
		public static void Add(this ObservationStage observationStage,DictationListResult dictationListResult,long provNum) {
			string problem=((IObservationPlace)observationStage.Chart).AddDraft(dictationListResult,provNum);
			if(problem!="") {
				throw new InvalidOperationException(problem);
			}
		}
	}
}
