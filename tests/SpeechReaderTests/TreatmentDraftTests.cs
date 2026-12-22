// The draft of a dictated treatment (SCRIBE-4; docs/port-notes/SCRIBE-4.md), without a database: the lists it is asked with, and how it is read. A model writes it, so most of
// these are drafts that are wrong. Made-up procedure codes and synthetic phrases only.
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
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	///<summary>Drafts as the API answers them: each quote looked for in the transcript and marked.</summary>
	internal static class TreatmentKit {
		public const long PRIORITY_ONE=501;
		public const long PRIORITY_TWO=502;
		public const long PROGNOSIS_GOOD=601;

		public static readonly Def[] Priorities={ new Def { DefNum=PRIORITY_ONE,ItemName="One",ItemOrder=0 },new Def { DefNum=PRIORITY_TWO,ItemName="Two",ItemOrder=1 } };
		public static readonly Def[] Prognoses={ new Def { DefNum=PROGNOSIS_GOOD,ItemName="Good" } };

		public static DictationDraftRequest Request(PracticeCodes practiceCodes,ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal,string findingCode="") {
			return DictationDraftRequest.ForTreatment(TreatmentDraftLists.Create(practiceCodes,Priorities,Prognoses,findingCode,numbering));
		}

		public static JsonObject Quote(string transcript,string text) {
			int offset=transcript.IndexOf(text,StringComparison.OrdinalIgnoreCase);
			return new JsonObject { ["Text"]=text,["Verified"]=offset>=0,["Offset"]=offset>=0 ? offset : (JsonNode?)null,["Length"]=offset>=0 ? text.Length : (JsonNode?)null,
				["Start"]=null };
		}

		///<summary>An item. quote null: the whole transcript.</summary>
		public static JsonObject Item(string transcript,string kind,string teeth="",string surfaces="",long codeNum=0,string area="",string words="",string note="",
			string question="",string? quote=null,int units=1,long priority=0,long prognosis=0,string? doneHere=null)
		{
			quote??=transcript;
			bool isVerified=transcript.Contains(quote,StringComparison.OrdinalIgnoreCase) && transcript.Contains(words,StringComparison.OrdinalIgnoreCase)
				&& (doneHere==null || transcript.Contains(doneHere,StringComparison.OrdinalIgnoreCase));
			return new JsonObject { ["Kind"]=kind,["ToothNum"]=teeth,["Surfaces"]=surfaces,["Area"]=area,["CodeNum"]=codeNum,["Units"]=units,["PriorityDefNum"]=priority,
				["PrognosisDefNum"]=prognosis,["Words"]=words,["DoneHere"]=doneHere!=null,["DoneHereQuote"]=doneHere==null ? null : Quote(transcript,doneHere),["Note"]=note,
				["Question"]=question,["Quotes"]=new JsonArray(Quote(transcript,quote)),["Verified"]=isVerified,["ProcCode"]=null,["Tooth"]=null,["Priority"]=null };
		}

		public static JsonObject Content(params JsonNode?[] arrayItems) {
			return new JsonObject { ["Items"]=new JsonArray(arrayItems),["Note"]=null,["Sentences"]=new JsonArray(),["Questions"]=new JsonArray() };
		}

		public static SpeechDraft Draft(JsonNode jsonNodeContent,string kind=DictationDraftRequest.KindTreatmentPlan) {
			return new SpeechDraft { Kind=kind,Content=JsonSerializer.SerializeToElement(jsonNodeContent),Model="example-model" };
		}

		public static TreatmentDraft Read(PracticeCodes practiceCodes,string transcript,JsonNode jsonNodeContent,ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal,
			string findingCode="")
		{
			return DictationDraftReader.ReadTreatment(Draft(jsonNodeContent),Request(practiceCodes,numbering,findingCode),transcript);
		}
	}

	[TestClass]
	public class TreatmentDraftListsTests {
		private static TreatmentDraftLists Create(PracticeCodes practiceCodes,string findingCode="") {
			return TreatmentDraftLists.Create(practiceCodes,TreatmentKit.Priorities,TreatmentKit.Prognoses,findingCode,ToothNumberingNomenclature.FDI);
		}

		private static string Json(TreatmentDraftLists lists) {
			return JsonSerializer.Serialize(lists.Context);
		}

		[TestMethod]
		public void WhatIsSent() {
			PracticeSetup practiceSetup=new PracticeSetup().AddCode(30,TreatmentArea.Quad).AddCode(10,TreatmentArea.Surf).AddCode(20,TreatmentArea.Tooth,isHidden:true)
				.AddCode(40,TreatmentArea.None).AddCode(50,TreatmentArea.Tooth);
			practiceSetup.Codes.ListProcedureCodes.Find(x => x.CodeNum==10)!.Descript="made up\r\n of surfaces ";
			practiceSetup.Codes.ListProcedureCodes.Find(x => x.CodeNum==10)!.AbbrDesc="Abbr";
			practiceSetup.Codes.ListProcedureCodes.Add(new ProcedureCode { CodeNum=60,ProcCode="~GRP~" });
			practiceSetup.Codes.ListProcedureCodes.Add(new ProcedureCode { CodeNum=70,ProcCode="99111",IsCanadianLab=true });
			TreatmentDraftLists lists=Create(practiceSetup.Codes,"Z50");
			CollectionAssert.AreEqual(new long?[] { 10,30,40,50 },lists.Context.ProcedureCodes!.Select(x => x.CodeNum).ToArray());
			Assert.AreEqual("Z10 Abbr made up of surfaces Surf",string.Join(" ",new[] { lists.Context.ProcedureCodes![0] }.Select(x => x.ProcCode+" "+x.AbbrDesc+" "+x.Descript+" "+x.TreatArea)));
			Assert.AreEqual("Quad",lists.Context.ProcedureCodes[1].TreatArea);
			Assert.IsNull(lists.Context.ProcedureCodes[2].TreatArea);
			Assert.IsNull(lists.Context.ProcedureCodes[2].Descript);
			Assert.AreEqual(50L,lists.Context.ConditionCodeNum);
			Assert.AreEqual("FDI",lists.Context.ToothNumbering);
			CollectionAssert.AreEqual(new long[] { 501,502 },lists.Context.Priorities!.Select(x => x.DefNum).ToArray());
			Assert.AreEqual("Good",lists.Context.Prognoses!.Single().ItemName);
			Assert.IsTrue(lists.HasCode(10) && !lists.HasCode(20) && !lists.HasCode(60) && lists.HasPriority(501) && !lists.HasPriority(601) && lists.HasPrognosis(601));
			Assert.AreEqual(0,lists.CountLeftOut);
			Assert.AreEqual("",lists.GetLeftOutText());
			//Nothing else is in it: no provider, drug, prompt or document.
			Assert.IsNull(lists.Context.Providers);
			Assert.IsNull(lists.Context.Drugs);
			Assert.IsNull(lists.Context.TemplatePrompts);
			Assert.IsNull(lists.Context.DocumentType);
			Assert.IsNull(Create(practiceSetup.Codes,"Z20").Context.ConditionCodeNum,"A hidden code");
		}

		///<summary>Its order comes from the lists, so that the provider's cache serves them.</summary>
		[TestMethod]
		public void TheSameListsAreTheSameText() {
			PracticeSetup practiceSetup=PracticeSetup.CreateUsual();
			string json=Json(Create(practiceSetup.Codes));
			practiceSetup.Codes.ListProcedureCodes.Reverse();
			Assert.AreEqual(json,JsonSerializer.Serialize(TreatmentDraftLists.Create(practiceSetup.Codes,TreatmentKit.Priorities.Reverse(),TreatmentKit.Prognoses,"",
				ToothNumberingNomenclature.FDI).Context));
		}

		[TestMethod]
		public void HiddenAndUnnamedDefinitionsAreNotSent() {
			Def[] arrayDefs={ new Def { DefNum=1,ItemName="Hidden",IsHidden=true },new Def { DefNum=2,ItemName=" " },new Def { DefNum=3,ItemName=new string('n',400) } };
			TreatmentDraftLists lists=TreatmentDraftLists.Create(new PracticeCodes(),arrayDefs,arrayDefs,"",ToothNumberingNomenclature.Universal);
			Assert.AreEqual(255,lists.Context.Priorities!.Single().ItemName.Length);
			lists=TreatmentDraftLists.Create(new PracticeCodes(),Enumerable.Range(1,300).Select(x => new Def { DefNum=x,ItemName="P"+x,ItemOrder=x }),arrayDefs,"",
				ToothNumberingNomenclature.Universal);
			Assert.AreEqual(200,lists.Context.Priorities!.Count);
		}

		///<summary>The API takes 3000 codes and 500,000 characters: the practice's buttons and Auto Codes first, then codes that look like CDT, and the rest is said.</summary>
		[TestMethod]
		public void MoreCodesThanTheApiTakes() {
			PracticeCodes practiceCodes=new PracticeCodes();
			for(int i=1;i<=4000;i++) {
				practiceCodes.ListProcedureCodes.Add(new ProcedureCode { CodeNum=i,ProcCode=i<=2990 ? "D"+i.ToString("0000") : "9"+i.ToString("0000"),AbbrDesc=new string('a',50),
					Descript=new string('d',255),TreatArea=TreatmentArea.ToothRange });
			}
			practiceCodes.ListAutoCodeItems.Add(new AutoCodeItem { CodeNum=4000 });
			practiceCodes.ListProcButtonItems.Add(new ProcButtonItem { CodeNum=3999 });
			practiceCodes.ListProcButtonQuicks.Add(new ProcButtonQuick { CodeValue="93998" });
			TreatmentDraftLists lists=Create(practiceCodes);
			Assert.AreEqual(TreatmentDraftLists.MaxCodes,lists.Context.ProcedureCodes!.Count);
			Assert.IsTrue(lists.HasCode(4000) && lists.HasCode(3999) && lists.HasCode(3998) && lists.HasCode(1) && lists.HasCode(2990) && lists.HasCode(2997) && !lists.HasCode(2998));
			Assert.AreEqual(1000,lists.CountLeftOut);
			StringAssert.StartsWith(lists.GetLeftOutText(),"1000 of the practice's procedure codes");
			int countCharacters=lists.Context.ProcedureCodes.Sum(x => x.ProcCode.Length+x.AbbrDesc!.Length+x.Descript!.Length+x.TreatArea!.Length)
				+lists.Context.Priorities!.Concat(lists.Context.Prognoses!).Sum(x => x.ItemName.Length);
			Assert.AreEqual(countCharacters,lists.CountCharacters);
			Assert.IsTrue(countCharacters<=TreatmentDraftLists.MaxCharacters);
			Assert.AreEqual(80,lists.Context.ProcedureCodes[0].Descript!.Length,"Shorter descriptions before fewer codes");
		}

		///<summary>Nothing of a patient's can be in them: they are made of the practice's setup only, and the request takes nothing else.</summary>
		[TestMethod]
		public void NothingOfAPatientCanBeSent() {
			Type[] arrayTypesAllowed={ typeof(PracticeCodes),typeof(IEnumerable<Def>),typeof(string),typeof(ToothNumberingNomenclature) };
			Assert.AreEqual(0,typeof(TreatmentDraftLists).GetMethod(nameof(TreatmentDraftLists.Load))!.GetParameters().Length);
			CollectionAssert.AreEquivalent(arrayTypesAllowed,typeof(TreatmentDraftLists).GetMethod(nameof(TreatmentDraftLists.Create))!.GetParameters().Select(x => x.ParameterType)
				.Distinct().ToArray());
			CollectionAssert.AreEqual(new[] { typeof(TreatmentDraftLists),typeof(bool) },
				typeof(DictationDraftRequest).GetMethod(nameof(DictationDraftRequest.ForTreatment))!.GetParameters().Select(x => x.ParameterType).ToArray());
			JsonObject jsonObject=JsonSerializer.SerializeToNode(TreatmentKit.Request(PracticeSetup.CreateUsual().Codes).Context)!.AsObject();
			CollectionAssert.AreEquivalent(new[] { "ToothNumbering","ProcedureCodes","Priorities","Prognoses" },jsonObject.Where(x => x.Value!=null).Select(x => x.Key).ToArray());
		}
	}

	[TestClass]
	public class TreatmentDraftReaderTests {
		private const string SAID="Three MO caries into dentin, plan MO composite, priority one. Completed crown on fourteen, two carpules lidocaine.";
		private static readonly PracticeSetup _practiceSetup=PracticeSetup.CreateUsual();

		private static TreatmentDraftItem ReadOne(JsonNode? jsonNodeItem,string transcript=SAID) {
			TreatmentDraft treatmentDraft=TreatmentKit.Read(_practiceSetup.Codes,transcript,TreatmentKit.Content(jsonNodeItem));
			Assert.AreEqual(1,treatmentDraft.Items.Count,"Never dropped");
			return treatmentDraft.Items[0];
		}

		private static JsonObject Good() {
			return TreatmentKit.Item(SAID,"PlannedTreatment","3","MO",112,words:"MO caries into dentin",quote:"plan MO composite",priority:501,prognosis:601,note:"bond");
		}

		[TestMethod]
		public void AnItem() {
			TreatmentDraftItem item=ReadOne(Good());
			Assert.AreEqual(ConditionKind.PlannedTreatment,item.Kind);
			CollectionAssert.AreEqual(new[] { "3" },item.ListTeeth.ToArray());
			Assert.AreEqual("MO 112 1 501 601",item.Surfaces+" "+item.CodeNum+" "+item.Units+" "+item.PriorityDefNum+" "+item.PrognosisDefNum);
			Assert.AreEqual("MO caries into dentin",item.Words);
			Assert.AreEqual("bond",item.Note);
			Assert.IsTrue(item.IsVerified);
			Assert.AreEqual(TreatmentDraftFault.None,item.Faults);
			Assert.AreEqual("plan MO composite",item.WordsQuoted);
			Assert.AreEqual(SAID.IndexOf("plan MO",StringComparison.Ordinal),item.Quotes.Single().Start);
			Assert.IsFalse(item.ToString()!.Contains("caries",StringComparison.Ordinal));
		}

		[TestMethod]
		[DataRow("PlannedTreatment",ConditionKind.PlannedTreatment)]
		[DataRow("CompletedTreatment",ConditionKind.CompletedTreatment)]
		[DataRow("ExistingWork",ConditionKind.ExistingWork)]
		[DataRow("Finding",ConditionKind.Finding)]
		public void TheFourKinds(string said,ConditionKind conditionKind) {
			TreatmentDraftItem item=ReadOne(TreatmentKit.Item(SAID,said,"14"));
			Assert.AreEqual(conditionKind,item.Kind);
			Assert.AreEqual(TreatmentDraftFault.None,item.Faults);
		}

		///<summary>One field after another is not what it can be: that field is empty, the item is there with its fault, and the rest is read.</summary>
		[TestMethod]
		[DataRow("Kind","\"Billed\"",TreatmentDraftFault.Kind)]
		[DataRow("Kind","null",TreatmentDraftFault.Kind)]
		[DataRow("Kind","7",TreatmentDraftFault.Kind|TreatmentDraftFault.Shape)]
		[DataRow("ToothNum","\"33\"",TreatmentDraftFault.Tooth)]
		[DataRow("ToothNum","\"3,99\"",TreatmentDraftFault.Tooth)]
		[DataRow("ToothNum","\"51\"",TreatmentDraftFault.Tooth)]
		[DataRow("ToothNum","\"3;14\"",TreatmentDraftFault.Tooth)]
		[DataRow("ToothNum","\"14-19\"",TreatmentDraftFault.Tooth)]
		[DataRow("ToothNum","\"1-2-3\"",TreatmentDraftFault.Tooth)]
		[DataRow("ToothNum","\"3,\"",TreatmentDraftFault.Tooth)]
		[DataRow("ToothNum","3",TreatmentDraftFault.Shape)]
		[DataRow("Surfaces","\"MOX\"",TreatmentDraftFault.Surfaces)]
		[DataRow("Area","\"UX\"",TreatmentDraftFault.Area)]
		[DataRow("Area","\"7\"",TreatmentDraftFault.Area)]
		[DataRow("CodeNum","999",TreatmentDraftFault.Code)]
		[DataRow("CodeNum","-112",TreatmentDraftFault.Code)]
		[DataRow("CodeNum","112.5",TreatmentDraftFault.Code)]
		[DataRow("CodeNum","1e40",TreatmentDraftFault.Code)]
		[DataRow("CodeNum","\"112\"",TreatmentDraftFault.Code)]
		[DataRow("Units","100",TreatmentDraftFault.Units)]
		[DataRow("Units","-1",TreatmentDraftFault.Units)]
		[DataRow("Units","{}",TreatmentDraftFault.Units)]
		[DataRow("PriorityDefNum","601",TreatmentDraftFault.Priority)]
		[DataRow("PrognosisDefNum","501",TreatmentDraftFault.Prognosis)]
		[DataRow("Words","[1]",TreatmentDraftFault.Shape)]
		[DataRow("Quotes","\"plan MO composite\"",TreatmentDraftFault.Shape)]
		[DataRow("Quotes","[7]",TreatmentDraftFault.None)]//one that is not found
		[DataRow("Note","\"for [patient] today\"",TreatmentDraftFault.TakenOut)]
		[DataRow("Note","\"call [phone] today\"",TreatmentDraftFault.TakenOut)]
		[DataRow("DoneHere","true",TreatmentDraftFault.DoneHere)]
		public void AFieldThatIsNotValid(string name,string json,TreatmentDraftFault faults) {
			JsonObject jsonObject=Good();
			jsonObject[name]=JsonNode.Parse(json);
			TreatmentDraftItem item=ReadOne(jsonObject);
			Assert.AreEqual(faults,item.Faults);
			Assert.AreEqual(name=="ToothNum" ? 0 : 1,item.ListTeeth.Count,"All of the teeth or none");
			Assert.AreEqual(name=="Surfaces" ? "" : "MO",item.Surfaces);
			Assert.AreEqual(name=="CodeNum" ? 0L : 112L,item.CodeNum);
			Assert.AreEqual(name=="PriorityDefNum" ? 0L : 501L,item.PriorityDefNum);
			Assert.AreEqual(name=="PrognosisDefNum" ? 0L : 601L,item.PrognosisDefNum);
			Assert.AreEqual(1,item.Units);
			Assert.AreEqual("",item.Area);
			Assert.IsFalse(item.IsDoneHere);
			if(name=="Quotes" || name=="DoneHere") {
				Assert.IsFalse(item.IsVerified);
			}
		}

		[TestMethod]
		public void AnItemThatIsNoItem_IsThere() {
			foreach(string json in new[] { "7","\"crown on 14\"","[]" }) {
				TreatmentDraftItem item=ReadOne(JsonNode.Parse(json));
				Assert.IsTrue((item.Faults&TreatmentDraftFault.Kind)!=0);
				Assert.IsFalse(item.IsVerified);
			}
			Assert.IsTrue((ReadOne(new JsonObject()).Faults&TreatmentDraftFault.Kind)!=0);
			Assert.IsTrue((ReadOne(null).Faults&TreatmentDraftFault.Kind)!=0);
		}

		[TestMethod]
		public void ATextOverItsBounds_KeepsItsBeginning() {
			JsonObject jsonObject=Good();
			jsonObject["Note"]=new string('n',5000);
			TreatmentDraftItem item=ReadOne(jsonObject);
			Assert.AreEqual(DictationDraftReader.MaxItemText,item.Note.Length);
			Assert.AreEqual(TreatmentDraftFault.TextTooLong,item.Faults);
		}

		///<summary>The API's word is not enough: the program looks for the quotes and the words itself.</summary>
		[TestMethod]
		public void WhatTheDictationDoesNotHold_IsNotVerified() {
			JsonObject jsonObject=Good();
			jsonObject["Words"]="DO caries into the pulp";
			Assert.IsFalse(ReadOne(jsonObject).IsVerified);
			jsonObject=Good();
			jsonObject["Quotes"]!.AsArray()[0]!["Offset"]=2;
			TreatmentDraftItem item=ReadOne(jsonObject);
			Assert.IsFalse(item.IsVerified);
			Assert.AreEqual(0,item.Quotes.Count);
			jsonObject=Good();
			jsonObject["Quotes"]=new JsonArray();
			Assert.IsFalse(ReadOne(jsonObject).IsVerified);
			jsonObject=Good();
			jsonObject["Verified"]=false;
			Assert.IsFalse(ReadOne(jsonObject).IsVerified);
			//Punctuation and case are nothing.
			jsonObject=Good();
			jsonObject["Words"]="mo caries, into dentin.";
			Assert.IsTrue(ReadOne(jsonObject).IsVerified);
		}

		[TestMethod]
		public void DoneHere_OnlyWithItsWords() {
			const string said="Existing crown on fourteen, done here.";
			Assert.IsTrue(ReadOne(TreatmentKit.Item(said,"ExistingWork","14",codeNum:201,doneHere:"done here"),said).IsDoneHere);
			TreatmentDraftItem item=ReadOne(TreatmentKit.Item(said,"ExistingWork","14",codeNum:201,doneHere:"we did it"),said);
			Assert.IsFalse(item.IsDoneHere);
			Assert.IsFalse(item.IsVerified);
			Assert.AreEqual(TreatmentDraftFault.DoneHere,item.Faults);
		}

		[TestMethod]
		[DataRow(ToothNumberingNomenclature.Universal,"","",false)]
		[DataRow(ToothNumberingNomenclature.Universal,"14","14",false)]
		[DataRow(ToothNumberingNomenclature.Universal,"#14","14",false)]
		[DataRow(ToothNumberingNomenclature.Universal,"a","A",false)]
		[DataRow(ToothNumberingNomenclature.Universal,"8,9","8,9",false)]
		[DataRow(ToothNumberingNomenclature.Universal,"3, 14, 3","3,14",false)]
		[DataRow(ToothNumberingNomenclature.Universal,"3-5","3,4,5",true)]
		[DataRow(ToothNumberingNomenclature.Universal,"5-3","3,4,5",true)]
		[DataRow(ToothNumberingNomenclature.Universal,"3-4","3,4",false)]
		[DataRow(ToothNumberingNomenclature.Universal,"A-C","A,B,C",true)]
		[DataRow(ToothNumberingNomenclature.Universal,"18-20,30","18,19,20,30",true)]
		[DataRow(ToothNumberingNomenclature.FDI,"26","14",false)]
		[DataRow(ToothNumberingNomenclature.FDI,"13-11","6,7,8",true)]
		[DataRow(ToothNumberingNomenclature.FDI,"11,21","8,9",false)]
		[DataRow(ToothNumberingNomenclature.FDI,"55","A",false)]
		[DataRow(ToothNumberingNomenclature.Haderup,"+6","14",false)]
		[DataRow(ToothNumberingNomenclature.Haderup,"6-","30",false)]
		[DataRow(ToothNumberingNomenclature.Palmer,"UL6","14",false)]
		[DataRow(ToothNumberingNomenclature.Palmer,"UR3-UR1","6,7,8",true)]
		public void TeethAsSaid(ToothNumberingNomenclature numbering,string said,string teeth,bool isRange) {
			TreatmentDraftItem item=TreatmentKit.Read(_practiceSetup.Codes,SAID,TreatmentKit.Content(TreatmentKit.Item(SAID,"PlannedTreatment",said,quote:"plan MO composite")),
				numbering).Items[0];//words that name no tooth
			Assert.AreEqual(teeth!="" && numbering==ToothNumberingNomenclature.Haderup ? TreatmentDraftFault.Jaw : TreatmentDraftFault.None,item.Faults);
			Assert.AreEqual(teeth,string.Join(",",item.ListTeeth));
			Assert.AreEqual(isRange,item.IsRange);
		}

		[TestMethod]
		public void ADraftThatIsNone_IsRefusedAsAWhole() {
			DictationDraftRequest dictationDraftRequest=TreatmentKit.Request(_practiceSetup.Codes);
			JsonObject jsonObjectTooMany=TreatmentKit.Content(Enumerable.Range(0,501).Select(x => (JsonNode?)Good()).ToArray());
			JsonObject jsonObjectTooLong=TreatmentKit.Content(Enumerable.Range(0,20).Select(x => {
				JsonObject jsonObject=Good();
				jsonObject["Note"]=new string('n',4000);
				return (JsonNode?)jsonObject;
			}).ToArray());
			JsonObject jsonObjectNote=TreatmentKit.Content(Good());
			jsonObjectNote["Note"]=7;
			foreach(JsonNode jsonNode in new JsonNode[] { new JsonArray(),new JsonObject(),new JsonObject { ["Items"]="none" },TreatmentKit.Content(),jsonObjectTooMany,jsonObjectTooLong,
				jsonObjectNote })
			{
				InvalidDataException ex=Assert.ThrowsExactly<InvalidDataException>(() => DictationDraftReader.ReadTreatment(TreatmentKit.Draft(jsonNode),dictationDraftRequest,SAID));
				Assert.IsFalse(ex.Message.Contains("caries",StringComparison.Ordinal));
			}
			Assert.ThrowsExactly<InvalidDataException>(() => DictationDraftReader.ReadTreatment(TreatmentKit.Draft(TreatmentKit.Content(Good()),"Summary"),dictationDraftRequest,SAID));
			Assert.ThrowsExactly<InvalidDataException>(() => DictationDraftReader.Read(TreatmentKit.Draft(TreatmentKit.Content(Good())),dictationDraftRequest,SAID,null),
				"Not read as a note");
		}

		[TestMethod]
		public void TheNoteAndTheQuestions() {
			JsonObject jsonObject=TreatmentKit.Content(Good());
			jsonObject["Note"]="Two carpules of lidocaine. Rubber dam.";
			jsonObject["Sentences"]=new JsonArray(
				new JsonObject { ["Text"]="Two carpules of lidocaine.",["Quotes"]=new JsonArray(TreatmentKit.Quote(SAID,"two carpules lidocaine")),["Verified"]=true },
				new JsonObject { ["Text"]="Rubber dam.",["Quotes"]=new JsonArray(),["Verified"]=false });
			jsonObject["Questions"]=new JsonArray("Which shade?");
			TreatmentDraft treatmentDraft=TreatmentKit.Read(_practiceSetup.Codes,SAID,jsonObject);
			Assert.AreEqual("Two carpules of lidocaine. Rubber dam.",treatmentDraft.Note!.Text);
			Assert.AreEqual("Rubber dam.",treatmentDraft.Note.GetMarked().Single().What);
			CollectionAssert.AreEqual(new[] { "Which shade?" },treatmentDraft.Questions.ToArray());
			Assert.IsNull(TreatmentKit.Read(_practiceSetup.Codes,SAID,TreatmentKit.Content(Good())).Note);
		}
	}
}
