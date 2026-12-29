// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 3): the made-up cases of DecisionRuleCases.json, straight through EhrTriggerMatcher: which rules for clinical decisions hold for what is entered, and their
// texts. No database. The OpenPMS API can run the same file. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EhrTests {
	[TestClass]
	public class DecisionRuleCasesTests {
		private JsonElement _lists;

		[TestMethod]
		public void EveryCase_GivesWhatIsExpected() {
			using Stream stream=typeof(DecisionRuleCasesTests).Assembly.GetManifestResourceStream("DecisionRuleCases.json")!;
			using JsonDocument jsonDocument=JsonDocument.Parse(stream);
			_lists=jsonDocument.RootElement.GetProperty("Lists");
			EhrTriggerNames ehrTriggerNames=new EhrTriggerNames { FuncGetIcd9=x => GetName("Icd9",x),FuncGetIcd10=x => GetName("Icd10",x),FuncGetSnomed=x => GetName("Snomed",x),FuncGetRxNorm=x => GetName("RxNorm",x),
				FuncGetLoinc=x => GetName("Loinc",x),FuncGetMedication=x => MakeMedication(x) };
			List<string> listWrong=new List<string>();
			int count=0;
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			try {
				foreach(string culture in new[] { "en-US","de-DE" }) {//a limit with a decimal is read the same with a comma for the decimal point
					CultureInfo.CurrentCulture=new CultureInfo(culture);
					foreach(JsonElement jsonElement in jsonDocument.RootElement.GetProperty("Cases").EnumerateArray()) {
						count++;
						List<EhrTriggerMatch> listEhrTriggerMatches=EhrTriggerMatcher.Match(MakeEntered(jsonElement.GetProperty("Entered")),jsonElement.TryGetProperty("IsNew",out JsonElement isNew) && isNew.GetBoolean(),
							jsonElement.GetProperty("Rules").EnumerateArray().Select(MakeRule).ToList(),MakePatient(jsonElement.GetProperty("Patient")),ehrTriggerNames);
						string actual=string.Concat(listEhrTriggerMatches.Select(x => x.Message));
						string expected=string.Concat(jsonElement.GetProperty("Expected").EnumerateArray()
							.Select(x => x.GetProperty("Rule").GetString()+":\r\n"+string.Concat(x.GetProperty("Text").EnumerateArray().Select(y => y.GetString()+"\r\n"))));
						if(actual!=expected) {
							listWrong.Add(jsonElement.GetProperty("Name").GetString()+" ("+culture+")\r\nexpected "+expected+"\r\nis "+actual);
						}
						Assert.IsTrue(listEhrTriggerMatches.All(x => x.ListObjects.Count>=(x.EhrTrigger.Cardinality==MatchCardinality.TwoOrMore ? 2 : 1)));
					}
				}
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfo;
			}
			Assert.IsTrue(count>120,count.ToString());
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		#region Out of the file
		private string? GetName(string list,string code) {
			return _lists.GetProperty(list).TryGetProperty(code,out JsonElement jsonElement) ? jsonElement.GetString() : null;
		}

		private static string GetText(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement value) ? value.ToString() : "";
		}

		private static float GetFloat(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement value) ? value.GetSingle() : 0;
		}

		private static IEnumerable<JsonElement> GetList(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement value) ? value.EnumerateArray() : Enumerable.Empty<JsonElement>();
		}

		///<summary>As the rule's window stores it: a blank before and after each.</summary>
		private static string Join(JsonElement jsonElement,string name) {
			return string.Concat(GetList(jsonElement,name).Select(x => " "+x+" "));
		}

		private static EhrTrigger MakeRule(JsonElement jsonElement) {
			return new EhrTrigger { Description=GetText(jsonElement,"Description"),ProblemDefNumList=Join(jsonElement,"Problems"),ProblemIcd9List=Join(jsonElement,"Icd9"),ProblemIcd10List=Join(jsonElement,"Icd10"),
				ProblemSnomedList=Join(jsonElement,"Snomed"),MedicationNumList=Join(jsonElement,"Medications"),RxCuiList=Join(jsonElement,"RxCuis"),CvxList="",AllergyDefNumList=Join(jsonElement,"Allergies"),
				DemographicsList=Join(jsonElement,"Conditions"),LabLoincList=Join(jsonElement,"Labs"),VitalLoincList=Join(jsonElement,"VitalSigns"),
				Cardinality=GetText(jsonElement,"Match") switch { "One" => MatchCardinality.One,"OneOfEach" => MatchCardinality.OneOfEachCategory,"TwoOrMore" => MatchCardinality.TwoOrMore,"All" => MatchCardinality.All,
					_ => throw new InvalidOperationException(jsonElement.ToString()) } };
		}

		private EhrTriggerPatient MakePatient(JsonElement jsonElement) {
			return new EhrTriggerPatient { Age=jsonElement.TryGetProperty("Age",out JsonElement age) ? age.GetInt32() : (int?)null,Gender=Enum.Parse<PatientGender>(GetText(jsonElement,"Gender")),
				ListDiseaseDefs=GetList(jsonElement,"Problems").Select(x => MakeProblem(x.GetInt64())).ToList(),ListMedicationPats=GetList(jsonElement,"Medications").Select(MakeMedicationPat).ToList(),
				ListAllergyDefs=GetList(jsonElement,"Allergies").Select(x => MakeAllergy(x.GetInt64())).ToList(),ListEhrLabResults=GetList(jsonElement,"Labs").Select(MakeLabResult).ToList() };
		}

		private object MakeEntered(JsonElement jsonElement) {
			JsonProperty jsonProperty=jsonElement.EnumerateObject().Single();
			return jsonProperty.Name switch {
				"Problem" => MakeProblem(jsonProperty.Value.GetInt64()),
				"Medication" => MakeMedication(jsonProperty.Value.GetInt64()),
				"RxCui" => new RxNorm { RxCui=jsonProperty.Value.ToString(),Description=GetName("RxNorm",jsonProperty.Value.ToString()) },
				"Allergy" => MakeAllergy(jsonProperty.Value.GetInt64()),
				"Lab" => MakeLabResult(jsonProperty.Value),
				"VitalSigns" => new Vitalsign { Height=GetFloat(jsonProperty.Value,"Height"),Weight=GetFloat(jsonProperty.Value,"Weight") },
				_ => throw new InvalidOperationException(jsonProperty.Name),
			};
		}

		private DiseaseDef MakeProblem(long diseaseDefNum) {
			JsonElement jsonElement=_lists.GetProperty("Problems").GetProperty(diseaseDefNum.ToString(CultureInfo.InvariantCulture));
			return new DiseaseDef { DiseaseDefNum=diseaseDefNum,DiseaseName=GetText(jsonElement,"Name"),ICD9Code=GetText(jsonElement,"Icd9"),Icd10Code=GetText(jsonElement,"Icd10"),SnomedCode=GetText(jsonElement,"Snomed") };
		}

		private Medication MakeMedication(long medicationNum) {
			JsonElement jsonElement=_lists.GetProperty("Medications").GetProperty(medicationNum.ToString(CultureInfo.InvariantCulture));
			return new Medication { MedicationNum=medicationNum,MedName=GetText(jsonElement,"Name"),RxCui=jsonElement.TryGetProperty("RxCui",out JsonElement rxCui) ? rxCui.GetInt64() : 0 };
		}

		///<summary>A number of the list, or one that the prescribing service sent, with a code and a text.</summary>
		private MedicationPat MakeMedicationPat(JsonElement jsonElement) {
			if(jsonElement.ValueKind==JsonValueKind.Object) {
				return new MedicationPat { RxCui=jsonElement.GetProperty("RxCui").GetInt64(),MedDescript=GetText(jsonElement,"Text") };
			}
			Medication medication=MakeMedication(jsonElement.GetInt64());
			return new MedicationPat { MedicationNum=medication.MedicationNum,RxCui=medication.RxCui,MedDescript="" };
		}

		private AllergyDef MakeAllergy(long allergyDefNum) {
			return new AllergyDef { AllergyDefNum=allergyDefNum,Description=GetName("Allergies",allergyDefNum.ToString(CultureInfo.InvariantCulture))! };
		}

		private static EhrLabResult MakeLabResult(JsonElement jsonElement) {
			return new EhrLabResult { ObservationIdentifierID=GetText(jsonElement,"Code"),ObservationIdentifierIDAlt=GetText(jsonElement,"Code2"),ObservationIdentifierText=GetText(jsonElement,"Text"),
				ObservationIdentifierTextAlt=GetText(jsonElement,"Text2"),ObservationIdentifierTextOriginal="" };
		}
		#endregion Out of the file
	}
}
