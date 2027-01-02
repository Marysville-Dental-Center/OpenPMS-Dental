// RX-ALLERGIES (docs/specs/rx-allergies.md, section 3): when a drug is asked about because of the patient's allergies, by the cases that the web app reads too (tests/Shared/rx-allergy-cases.json).
// No database, no window. Every patient is invented.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class RxAllergyCasesTests {
		private static JsonNode Read(params string[] arrayPath) {
			string? folder=AppContext.BaseDirectory;
			while(folder!=null && !File.Exists(Path.Combine(folder,Path.Combine(arrayPath)))) {
				folder=Path.GetDirectoryName(folder);
			}
			return JsonNode.Parse(File.ReadAllText(Path.Combine(folder!,Path.Combine(arrayPath))))!;
		}

		///<summary>The families of the shared file, as if each were approved.</summary>
		private static List<RxAllergyFamily> ReadFamiliesApproved() {
			JsonArray jsonArrayGroups=Read("OpenPmsDentalBusiness","Resources","rx-allergy-words.json")["families"]!["groups"]!.AsArray();
			foreach(JsonNode? jsonNode in jsonArrayGroups) {
				jsonNode!["approved"]=true;
			}
			return RxAllergyFamily.Read(jsonArrayGroups);
		}

		///<summary>The medication and its generic one, as rows of the practice's list.</summary>
		private static Medication? Make(JsonNode? jsonNode,List<Medication> listMedications) {
			if(jsonNode==null) {
				return null;
			}
			Medication? generic=Make(jsonNode["generic"],listMedications);
			Medication medication=new Medication { MedicationNum=listMedications.Count+1,MedName=(string)jsonNode["name"]!,RxCui=(long)jsonNode["RxNorm"]! };
			medication.GenericNum=generic?.MedicationNum??medication.MedicationNum;
			listMedications.Add(medication);
			return medication;
		}

		///<summary>isEachApproved: what is asked once every family has been approved. The cases that wait for it have those words beside today's.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Cases_TheSameAsTheWebApps(bool isEachApproved) {
			List<string> listWrong=new List<string>();
			List<RxAllergyFamily>? listFamilies=isEachApproved ? ReadFamiliesApproved() : null;
			JsonArray arrayCases=Read("tests","Shared","rx-allergy-cases.json")["cases"]!.AsArray();
			Assert.IsTrue(arrayCases.Count>=88);
			foreach(JsonNode? jsonNode in arrayCases) {
				List<Medication> listMedications=new List<Medication>();
				foreach(JsonNode? jsonNodeMedication in (jsonNode!["medications"] as JsonArray)??new JsonArray()) {
					Make(jsonNodeMedication,listMedications);
				}
				List<RxAllergy> listRxAllergies=new List<RxAllergy>();
				foreach(JsonNode? jsonNodeAllergy in jsonNode["allergies"]!.AsArray().Where(x => (bool)x!["isActive"]!)) {//RxAllergies.Read takes the active ones alone
					Medication? medication=Make(jsonNodeAllergy!["medication"],listMedications);
					listRxAllergies.Add(new RxAllergy(listRxAllergies.Count+1,(string)jsonNodeAllergy["name"]!,(string)jsonNodeAllergy["reaction"]!,medication,
						listMedications.Find(x => medication!=null && x.MedicationNum==medication.GenericNum)));
				}
				string drug=(string)jsonNode["drug"]!;
				RxAllergies rxAllergies=new RxAllergies(listRxAllergies,isNoneEntered:false);
				string? question=null;
				bool isToPrescribe=new RxAllergyQuestions().Ask(rxAllergies,drug,RxAllergies.GetTermsOfDrug(drug,(long?)jsonNode["drugRxNorm"]??0,listMedications),x => {
					question=x;
					return false;
				},listFamilies);
				string? words=(string?)(isEachApproved && jsonNode["wordsWhenApproved"]!=null ? jsonNode["wordsWhenApproved"] : jsonNode["words"]);
				if(question!=words || isToPrescribe!=(words==null) || (!isEachApproved && isToPrescribe==(bool)jsonNode["asks"]!)) {
					listWrong.Add((string)jsonNode["why"]!+" "+drug+" -> "+(question??"not asked"));
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		[TestMethod]
		public void Questions_EachDrugAndAllergyOnce_AndNotWhatARuleJustSaid() {
			RxAllergies rxAllergies=new RxAllergies(new[] { new RxAllergy(1,"Codeine","Hives"),new RxAllergy(2,"Acetaminophen",""),new RxAllergy(3,"Other","codeine") },isNoneEntered:false);
			RxAllergyQuestions rxAllergyQuestions=new RxAllergyQuestions();
			List<string> listAsked=new List<string>();
			bool isYes=true;
			bool Ask(string drug) => rxAllergyQuestions.Ask(rxAllergies,drug,RxAllergies.GetTermsOfDrug(drug,0,new List<Medication>()),x => {
				listAsked.Add(x);
				return isYes;
			});
			rxAllergyQuestions.SetSaid(rxAllergies,"Codeine 30 mg",new[] { "CODEINE","Other" });
			Assert.IsTrue(Ask("Codeine 30 mg") && Ask("codeine 30 mg"));
			Assert.AreEqual("Codeine 30 mg: this patient is allergic to Other (codeine). Prescribe it anyway?",listAsked.Single(),"the rule has named Codeine, and Other says nothing");
			Assert.IsTrue(Ask("Codeine with Acetaminophen"),"another name is another question");
			isYes=false;
			Assert.IsFalse(Ask("Acetaminophen") || Ask("Acetaminophen"),"a No is asked again");
			Assert.AreEqual(4,listAsked.Count);
		}

		[TestMethod]
		public void Text_IsWhole_AndTellsNoKnownAllergiesFromNotRecorded() {
			Assert.AreEqual("Codeine (Hives)\r\nOther (from a bee)\r\nLatex",new RxAllergies(new[] { new RxAllergy(1,"Codeine","Hives"),new RxAllergy(2,"Other","from a bee"),new RxAllergy(3,"Latex","") },false).GetText());
			Assert.AreEqual("No known allergies",new RxAllergies(new RxAllergy[0],isNoneEntered:true).GetText());
			Assert.AreEqual("No known allergies",new RxAllergies(new[] { new RxAllergy(1,"NKDA","") },false).GetText());
			Assert.AreEqual("No known allergies",new RxAllergies(new[] { new RxAllergy(1,"Other","No known drug allergies.") },false).GetText());
			StringAssert.StartsWith(new RxAllergies(new RxAllergy[0],false).GetText(),"Not recorded.");
			Assert.AreEqual("Latex",new RxAllergies(new[] { new RxAllergy(1,"Latex","") },isNoneEntered:true).GetText(),"what is entered counts");
		}

		///<summary>The families are data of the shared file. One that is not approved is as if it weren't there, and a name of its own goes before the family.</summary>
		[TestMethod]
		public void Families_OnlyApprovedOnesCount_AndEachRelatedAllergyHasItsSentence() {
			string? Ask(bool isApproved,params RxAllergy[] arrayAllergies) {
				List<RxAllergyFamily> listFamilies=RxAllergyFamily.Read(new JsonArray(new JsonObject { ["name"]="Madeupcillins",["oneOfThem"]="a madeupcillin",["approved"]=isApproved,
					["members"]=new JsonArray("penicillin","sampcillin") },new JsonObject { ["name"]="Not marked",["oneOfThem"]="one",["members"]=new JsonArray("codeine","sampcillin") }));
				string? question=null;
				new RxAllergyQuestions().Ask(new RxAllergies(arrayAllergies,isNoneEntered:false),"Sampcillin 500 mg",RxAllergies.GetTermsOfDrug("Sampcillin 500 mg",0,new List<Medication>()),x => {
					question=x;
					return false;
				},listFamilies);
				return question;
			}
			RxAllergy rxAllergyPcn=new RxAllergy(1,"PCN","Rash");
			RxAllergy rxAllergyOwn=new RxAllergy(2,"Sampcillin","");
			RxAllergy rxAllergyCodeine=new RxAllergy(3,"Codeine","");
			RxAllergy rxAllergyPenicillin=new RxAllergy(4,"Penicillin","");
			Assert.IsNull(Ask(false,rxAllergyPcn),"not approved");
			Assert.IsNull(Ask(true,rxAllergyCodeine),"its family has no mark");
			Assert.AreEqual("Sampcillin 500 mg: this patient is allergic to Sampcillin. Prescribe it anyway?",Ask(true,rxAllergyOwn,rxAllergyCodeine),"by name, without the family");
			Assert.AreEqual("Sampcillin 500 mg: this patient is allergic to PCN (Rash), and sampcillin is a madeupcillin. This patient is also allergic to Penicillin, and sampcillin is a madeupcillin. Prescribe it anyway?",
				Ask(true,rxAllergyPcn,rxAllergyPenicillin));
			Assert.AreEqual("Sampcillin 500 mg: this patient is allergic to Sampcillin. This patient is also allergic to PCN (Rash), and sampcillin is a madeupcillin. Prescribe it anyway?",Ask(true,rxAllergyPcn,rxAllergyOwn));
		}
	}
}
