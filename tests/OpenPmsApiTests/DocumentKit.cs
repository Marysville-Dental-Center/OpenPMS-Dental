// SCRIBE-7: what the tests and pictures of documents share: a fictional patient's chart texts for the claim narrative, the referral letter and the visit
// summary, the language model's answers to them (each quote looked for in the source text and marked, as the API does), and DocumentDraft over the
// dictation rig. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	public static class DocumentKit {
		public static readonly DateTime DateVisit=new DateTime(2026,12,8);
		public const long CodeExam=11;
		public const long CodeExtraction=12;
		public const long CodeFilling=13;

		public static DocumentNames GetNames(DocumentKind documentKind) {
			return new DocumentNames {
				PatientName=documentKind==DocumentKind.VisitSummary ? "Jane" : "Jane Sample",
				PatientNames=new[] { "Jane Sample","Sample, Jane","Jane","Sample" },
				DoctorName="Robin Specimen, DMD",PracticeName="Example Dental",PracticePhone="(555)555-0142",
			};
		}

		public static DocumentSources GetSources(DocumentKind documentKind) {
			List<DocumentSource> listSources=new List<DocumentSource>();
			void Add(string heading,string what,string from,string text) {
				listSources.Add(new DocumentSource(heading,what,from,text));
			}
			if(documentKind==DocumentKind.ClaimNarrative) {
				Add(DocumentSource.HeadingClaimProcedures,"D2740 Crown, ceramic, tooth 14","Procedure, 12/8/2026","December 8, 2026: D2740 Crown, ceramic, tooth 14, completed; diagnosis: Fracture");
				Add(DocumentSource.HeadingClaimProcedures,"D2950 Crown buildup, tooth 14","Procedure, 12/8/2026","December 8, 2026: D2950 Crown buildup, tooth 14, completed");
				Add(DocumentSource.HeadingNotes,"The visit's note","Group note, 12/8/2026","December 8, 2026, the visit's note:\r\nTooth 14: the mesiolingual cusp broke off to the gum line. "
					+"An old large amalgam with recurrent decay under it. Less than half of the crown was left after the decay was removed.\r\nBuildup placed, prepared for a ceramic crown.");
				Add(DocumentSource.HeadingFindings,"Fractured cusp, tooth 14","Condition, 11/30/2026","November 30, 2026: Fractured cusp, tooth 14; painful on biting for 2 weeks");
			}
			else if(documentKind==DocumentKind.ReferralLetter) {
				Add(DocumentSource.HeadingReferral,"The referral and its note","Referrals, 12/8/2026","Referred on December 8, 2026 to a specialist (Endodontist)\r\nReason: evaluate #30 for root canal treatment");
				Add(DocumentSource.HeadingNotes,"The visit's note","Group note, 12/8/2026","December 8, 2026, the visit's note:\r\nTooth 30 aches at night and to cold, lingering about 1 minute. "
					+"Percussion positive. Deep distal decay close to the pulp on the X-ray.");
				Add(DocumentSource.HeadingPlanned,"D2740 Crown, ceramic, tooth 30","Treatment plan, priority 1","D2740 Crown, ceramic, tooth 30, priority 1");
			}
			else {
				Add(DocumentSource.HeadingCompleted,"D0140 Limited exam","Completed, 12/8/2026","December 8, 2026: D0140 Limited exam, completed");
				Add(DocumentSource.HeadingCompleted,"D7140 Extraction, tooth 17","Completed, 12/8/2026","December 8, 2026: D7140 Extraction, tooth 17, completed");
				Add(DocumentSource.HeadingNotes,"The visit's note","Group note, 12/8/2026","December 8, 2026, the visit's note:\r\nTooth 17 not restorable. Extracted under local anesthetic, 2 carpules lidocaine. "
					+"Bleeding stopped with gauze. Told to take ibuprofen 400 mg if it hurts.");
				Add(DocumentSource.HeadingPlanned,"D2392 Filling, white, two surfaces, tooth 19, surfaces MO","Treatment plan, priority 1",
					"D2392 Filling, white, two surfaces, tooth 19, surfaces MO, priority 1");
				Add(DocumentSource.HeadingNext,"The next appointment","Appointment, 1/12/2027","Tuesday, January 12, 2027, 10:00 AM, for: D2392 Filling, white, two surfaces, tooth 19, surfaces MO");
			}
			return new DocumentSources { Items=listSources,Names=GetNames(documentKind),DrugNames=new[] { "Zorvolex 35mg caps" },
				Codes=documentKind!=DocumentKind.VisitSummary ? Array.Empty<DocumentCode>()
					: new[] { new DocumentCode(CodeExam,"D0140","Limited exam"),new DocumentCode(CodeExtraction,"D7140","Extraction") } };
		}

		#region The language model's answers
		public static JsonObject Aftercare(string text) {
			return new JsonObject { ["Text"]=text,["Quotes"]=new JsonArray(),["Verified"]=false,["Aftercare"]=true };
		}

		public static JsonObject Document(string[] arrayQuestions,params JsonObject[] arrayParagraphs) {
			return new JsonObject { ["Title"]="Example",["Text"]=string.Join("\n\n",arrayParagraphs.Select(x => (string?)x["Text"])),["Paragraphs"]=new JsonArray(arrayParagraphs),
				["Questions"]=new JsonArray(arrayQuestions.Select(x => (JsonNode)x!).ToArray()) };
		}

		///<summary>The language model at work on GetSources: a narrative, a letter with its greeting, and a summary with aftercare when it was asked for.</summary>
		public static JsonNode Answer(SpeechDraftRequest speechDraftRequest,string source) {
			switch(speechDraftRequest.Context!.DocumentType) {
				case "ClaimNarrative":
					if(speechDraftRequest.Context.Change!=null || source.Contains("What to change",StringComparison.Ordinal)) {
						return Document(Array.Empty<string>(),DraftKit.Sentence(source,"[patient name]'s tooth 14 lost its mesiolingual cusp to the gum line, with recurrent decay under an old large amalgam. "
							+"A buildup and a ceramic crown were needed.","mesiolingual cusp broke off to the gum line","recurrent decay under it"));
					}
					return Document(new[] { "When was the old filling placed?" },
						DraftKit.Sentence(source,"[patient name] came in with pain on biting on tooth 14 for 2 weeks. The mesiolingual cusp had broken off to the gum line, and there was recurrent decay under an old large amalgam.",
							"painful on biting for 2 weeks","mesiolingual cusp broke off to the gum line","recurrent decay under it"),
						DraftKit.Sentence(source,"Less than half of the crown was left after the decay was removed, so a buildup was needed to hold the ceramic crown.","Less than half of the crown was left after the decay was removed"),
						DraftKit.Sentence(source,"The X-ray shows no other problem with the root."));
				case "ReferralLetter":
					return Document(Array.Empty<string>(),DraftKit.Sentence(source,"Dear Doctor,"),
						DraftKit.Sentence(source,"Thank you for seeing [patient name] about tooth 30.","evaluate #30 for root canal treatment"),
						DraftKit.Sentence(source,"The tooth aches at night and to cold, lingering for about a minute, and is tender to percussion. The X-ray shows deep distal decay close to the pulp.",
							"aches at night and to cold, lingering about 1 minute","Percussion positive","Deep distal decay close to the pulp"),
						DraftKit.Sentence(source,"Once the root canal treatment is done, we plan a ceramic crown on it here. Please call us at [practice phone] with any question.","D2740 Crown, ceramic, tooth 30"),
						DraftKit.Sentence(source,"Sincerely,"),DraftKit.Sentence(source,"[doctor]"));
			}
			List<JsonObject> listParagraphs=new List<JsonObject> {
				DraftKit.Sentence(source,"[patient name], today we took out tooth 17. It could not be saved.","Tooth 17 not restorable","Extracted under local anesthetic"),
				DraftKit.Sentence(source,"If it hurts, take ibuprofen 400 mg as we told you.","take ibuprofen 400 mg if it hurts"),
				DraftKit.Sentence(source,"Next we will put a white filling in tooth 19. Your appointment is on Tuesday, January 12, 2027, at 10:00 AM.","Tuesday, January 12, 2027, 10:00 AM"),
			};
			if(speechDraftRequest.Context.Aftercare==true) {
				listParagraphs.Add(Aftercare("Bite on the gauze for 30 to 45 minutes. Do not rinse, spit hard, smoke or drink through a straw for 24 hours."));
				listParagraphs.Add(Aftercare("Eat soft food for a few days. From tomorrow, rinse gently with warm salt water after meals."));
				listParagraphs.Add(Aftercare("Call us at [practice phone] if the bleeding does not stop, the pain gets worse after the third day, or you have a fever."));
			}
			return Document(Array.Empty<string>(),listParagraphs.ToArray());
		}
		#endregion The language model's answers

		public static DocumentDraft Open(DictationRig rig,DocumentKind documentKind,Action<DocumentDraftOptions>? actionOptions=null,DocumentSources? documentSources=null) {
			rig.Fake.FuncDraft=Answer;
			DocumentDraftOptions documentDraftOptions=new DocumentDraftOptions(documentKind,rig.Client,DictationRig.PatNum) {
				FuncReadSources=x => {
					Assert.IsTrue(rig.IsInBackground,"The chart is read off the UI thread.");
					return documentSources??GetSources(documentKind);
				},
				Place=new SpeechPlace { Window="FormClaimEdit",Field="ClaimNote" },HasAftercare=true,
				ActionCloseJob=(jobNum,isUsed) => rig.InBackground(() => {
					if(isUsed) {
						rig.Client.AcceptJob(jobNum,DocumentDraftReader.KindDocument);
					}
					else {
						rig.Client.DiscardJob(jobNum);
					}
				}),
				ActionBackground=rig.InBackground,ActionInvoke=rig.OnUi,ActionLog=rig.ListLog.Add,
			};
			if(documentKind==DocumentKind.VisitSummary) {
				documentDraftOptions.FuncReadVisits=() => new List<DateTime> { DateVisit,new DateTime(2026,6,16) };
			}
			actionOptions?.Invoke(documentDraftOptions);
			return new DocumentDraft(documentDraftOptions);
		}

		///<summary>With the draft there.</summary>
		public static DocumentDraft Write(DictationRig rig,DocumentKind documentKind,Action<DocumentDraftOptions>? actionOptions=null,DocumentSources? documentSources=null) {
			DocumentDraft documentDraft=Open(rig,documentKind,actionOptions,documentSources);
			documentDraft.Open();
			documentDraft.Write();
			Assert.AreEqual(DocumentDraftState.Written,documentDraft.State,documentDraft.Problem);
			return documentDraft;
		}
	}
}
