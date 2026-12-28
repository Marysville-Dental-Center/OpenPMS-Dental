// Which names of medications, allergies and problems are written almost alike (docs/specs/api-chart-clinical.md, 4.18). The rule alone: no window and no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class NameLikenessTests {
		private static bool IsAlmostSame(string name1,string name2,bool isMedication=true) {
			bool isAlmostSame=NameLikeness.IsAlmostSame(name1,name2,isMedication);
			Assert.AreEqual(isAlmostSame,NameLikeness.IsAlmostSame(name2,name1,isMedication),"The same in either order.");
			return isAlmostSame;
		}

		[TestMethod]
		[DataRow("Ibuprofen","Ibuprofin")]
		[DataRow("Penicillin","penecilin")]
		[DataRow("Xanax","Zanax")]
		[DataRow("Asthma","Athsma")]
		[DataRow("Peanut","Peanuts")]
		[DataRow("Co-Trimoxazole","Cotrimoxazole")]
		[DataRow("High blood pressure","High blood presure")]
		[DataRow("Caf\u00e9-au-lait spots","Cafe au lait spots")]
		public void AMisspelledName_LooksAlmostTheSame(string name,string nameTyped) {
			Assert.IsTrue(IsAlmostSame(name,nameTyped));
		}

		///<summary>Real medicines, and problems, that are mixed up because they look alike. They are pointed out, and never taken to be the same.</summary>
		[TestMethod]
		[DataRow("Hydroxyzine","Hydralazine")]
		[DataRow("Prednisone","Prednisolone")]
		[DataRow("Quinine","Quinidine")]
		[DataRow("Cyclosporine","Cycloserine")]
		[DataRow("Vinblastine","Vincristine")]
		[DataRow("Chlorpromazine","Chlorpropamide")]
		[DataRow("Sulfadiazine","Sulfasalazine")]
		[DataRow("Amoxicillin","Ampicillin")]
		[DataRow("Hypertension","Hypotension")]
		[DataRow("Hyperthyroidism","Hypothyroidism")]
		public void DifferentOnesThatLookAlike_ArePointedOut_AndAreNotTheSame(string name1,string name2) {
			Assert.IsTrue(IsAlmostSame(name1,name2));
			Assert.IsFalse(HealthImportMatch.IsSameName(name1,name2));
			HealthImportMatch.MatchMeds(new List<(string?,string?)> { (name1,"") },new List<EFormMed> { new EFormMed { MedName=name2 } },out List<EFormMedMatch> listMatches);
			Assert.IsFalse(listMatches[0].IsOnForm);
		}

		[TestMethod]
		[DataRow("Ibuprofen","ibuprofen ")]//the same: known by its name
		[DataRow("Clonidine","Klonopin")]
		[DataRow("Bupropion","Buspirone")]
		[DataRow("Lisinopril","Fosinopril")]
		[DataRow("Penicillin","Amoxicillin")]
		[DataRow("Vitamin D","Vitamin E")]
		[DataRow("Vitamin B6","Vitamin B12")]
		[DataRow("Hepatitis B","Hepatitis C")]
		[DataRow("High blood pressure","Low blood pressure")]
		[DataRow("Metoprolol tartrate","Metoprolol succinate")]
		[DataRow("Iron","Environmental dust")]//only whole words
		[DataRow("Sodium Citrate","Sodium Hydrogen Citrate")]//not side by side
		[DataRow("Other","Other nuts")]
		[DataRow("D","Vitamin D")]
		[DataRow("12","Vitamin B 12")]
		[DataRow("Ibuprofen","")]
		[DataRow("200 mg","400 mg")]
		public void OtherNames_AreNotPointedOut(string name1,string name2) {
			Assert.IsFalse(IsAlmostSame(name1,name2));
		}

		///<summary>Owner, 2026-12-27: also when one name contains the other.</summary>
		[TestMethod]
		[DataRow("Penicillin","Penicillin V Potassium")]
		[DataRow("Lisinopril","Lisinopril 10 MG Oral Tablet")]
		[DataRow("lisinopril 20 mg","Lisinopril 10 MG Oral Tablet")]
		[DataRow("V Potassium","Penicillin V Potassium")]
		[DataRow("Latex","Allergy to latex")]
		[DataRow("Diabetes","Type 2 diabetes")]
		[DataRow("Flu","Flu, seasonal")]
		public void ANameThatContainsTheOther_IsPointedOut(string name1,string name2) {
			Assert.IsTrue(IsAlmostSame(name1,name2));
			Assert.IsTrue(IsAlmostSame(name1,name2,isMedication:false));
		}

		///<summary>A strength is no spelling: with another strength it is still the same word, or the misspelled one.</summary>
		[TestMethod]
		[DataRow("Ibuprofen 200 mg","Ibuprofen 600mg")]
		[DataRow("Ibuprofen","Ibuprofen 200")]
		[DataRow("Ibuprofen 200 MG","Ibuprofin")]
		[DataRow("Hydrocodone-Acetaminophen 10-325 mg","Hydrocodone Acetaminophen 5/325")]
		[DataRow("Amoxicillin 400 mg/5 ml","Amoxicilin 250 mg / 5 ml")]
		[DataRow("Timolol 0.5 %","Timolol 0.25%")]
		[DataRow("Cholecalciferol 1,000 units","Cholecalciferol 50 mcg")]
		public void Strengths_DontCount(string name1,string name2) {
			Assert.IsTrue(IsAlmostSame(name1,name2));
		}

		///<summary>In the name of a problem a bare number is no strength.</summary>
		[TestMethod]
		public void ANumberInAProblem_IsPartOfItsName() {
			Assert.IsFalse(IsAlmostSame("Type 1 diabetes","Type 2 diabetes",isMedication:false));
			Assert.IsTrue(IsAlmostSame("Type 2 diabetes","Type 2 diabetis",isMedication:false));
			Assert.IsTrue(IsAlmostSame("Penicillin 500 mg","Penicilin",isMedication:false));
		}

		///<summary>What is said: the patient's own first, then the list's, the nearest first and three at most; the list is left out when it has the name itself.</summary>
		[TestMethod]
		public void TheHint_NamesThePatientsOwn_AndTheLists() {
			List<string> listPat=new List<string> { "Hydralazine","Aspirin","" };
			List<string> listList=new List<string> { "hydralazine","Hydroxyzine","Aspirin" };
			List<string> listNone=new List<string>();
			Assert.AreEqual("Looks almost like \"Hydralazine\", which the patient has. Looks almost like \"Hydroxyzine\" in the list.",NameLikeness.GetHint("Hydroxizine",listPat,listNone,listList,true));
			Assert.AreEqual("Looks almost like \"Hydralazine\", which the patient has.",NameLikeness.GetHint("hydroxyzine",listPat,listNone,listList,true));
			Assert.AreEqual("",NameLikeness.GetHint("Aspirin",listPat,listNone,listList,true));
			Assert.AreEqual("",NameLikeness.GetHint(null,listPat,listNone,listList,true));
			//What was stopped is named as such, unless the patient has it as well; then neither is said of the list.
			Assert.AreEqual("Looks almost like \"Hydroxyzine\", which the patient has as inactive.",NameLikeness.GetHint("Hydroxizine",listNone,new List<string> { "Hydroxyzine" },listList,true)
				.Replace(" Looks almost like \"hydralazine\" in the list.",""));
			Assert.AreEqual("Looks almost like \"Aspirin\", which the patient has.",NameLikeness.GetHint("Asprin",listPat,new List<string> { "ASPIRIN" },listList,true));
			Assert.AreEqual("The patient has it as inactive.",NameLikeness.GetHint("aspirin",new List<string> { "Hydralazine" },new List<string> { "Aspirin " },listList,true));
			Assert.AreEqual("",NameLikeness.GetHint(" ",listNone,new List<string> { "" },listNone,true));
			CollectionAssert.AreEqual(new[] { "Ibuprofen","Ibuprofan","Ibuprofeno" },
				NameLikeness.Find("Ibuprofe",new[] { "Ibuprofeno","Iprofe","Ibuprofan","Ibuprofen","IBUPROFEN","Aspirin" },true).ToArray());
		}

		///<summary>A name from a form can be anything.</summary>
		[TestMethod]
		public void AnyText_IsTaken() {
			Assert.IsFalse(IsAlmostSame("\ud83d","!!!"));
			Assert.IsFalse(IsAlmostSame(new string('a',60000),new string('b',60000)+"cc"));
			Assert.IsTrue(IsAlmostSame("Ibuprofen \ud83d\ude00","Ibuprofen"));
		}
	}
}
