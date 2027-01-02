// READS-SETUP (docs/port-notes/READS-SETUP.md, "The lines of the Audit Trail"): what an eForm that imports by itself tells the OpenPMS API for its line, once and last: how many changes, and how many of each
// reason were left out, never a name. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;
using UnitTestsCore;

namespace BPROCTests {
	public partial class FormImportStopsDbTests {
		private const long EFORM_NUM=71;

		///<summary>Imports with the lines of the Audit Trail told to the API, and these areas saved through it. Returns the lines told, each as its text.</summary>
		private static List<string> ImportTold(EForm eForm,out List<string> listChanges,out List<string> listNotImported,ApiException? apiExceptionOfLine=null,params ApiArea[] arrayAreasSaved) {
			List<string> listTold=new List<string>();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Security;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Security || arrayAreasSaved.Contains(x);
			ApiRows.FuncGetSessionOverride=() => throw new ApiException("importHealthHistory",409,"patient_deleted","","The patient is deleted");
			SecurityCalls.FuncAnswerOverride=x => {
				lock(listTold) {
					listTold.Add(((JsonObject)x.Body!)["Lines"]!.AsArray().Single()!.ToJsonString());
				}
				if(apiExceptionOfLine!=null) {
					throw apiExceptionOfLine;
				}
				return null;
			};
			try {
				eForm.EFormNum=EFORM_NUM;
				eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
				listChanges=EFormImport.ImportAutoFields(eForm,out listNotImported);
				Assert.IsTrue(SpinWait.SpinUntil(() => ApiConnection.AuditLines.CountQueued()==0,TimeSpan.FromSeconds(30)),"The line is on its way still.");
				lock(listTold) {
					return listTold.ToList();
				}
			}
			finally {
				SecurityCalls.FuncAnswerOverride=null;
				ApiRows.FuncGetSessionOverride=null;
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		private string CountOwnLines() {
			return DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+_patNum+" AND PermType="+(int)EnumPermType.EFormImport);
		}

		private static List<(string reason,int count)> GetLeftOut(string line) {
			return (JsonNode.Parse(line)!["LeftOut"] as JsonArray??new JsonArray()).Select(x => ((string)x!["Reason"]!,(int)x!["Count"]!)).ToList();
		}

		///<summary>One form with every reason but the two refusals, in the order of the list. A line that names several stands for as many.</summary>
		[TestMethod]
		public void EForm_ByItself_TellsHowManyOfEachReason_WithoutAName() {
			Patient patientOther=PatientT.CreatePatient(suffix:"Mail",lName:"Sample",fName:"Kim");
			string email="taken"+Guid.NewGuid().ToString("N")+"@example.com";
			DataCore.NonQ("UPDATE patient SET Email='"+email+"' WHERE PatNum="+patientOther.PatNum);
			(string allergy,string problem)=("Fenwickine","Lorribundosis");
			NewAllergy(allergy);
			NewAllergy("Other","Kiwi");
			NewAllergy("Other","Peanut");
			NewProblem(problem);
			NewProblem("Other","Vastigoria");
			NewProblem("Other","Morvathitis");
			MedicationPat medicationPatOnForm=NewMed(Unique("Text A"));
			MedicationPat medicationPatLater=NewMed(Unique("Text B"));
			NewMed(Unique("Text C"));
			NewMed(Unique("Text D"));
			DataCore.NonQ("UPDATE medicationpat SET DateTStamp='"+DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm:ss")+"' WHERE MedicationPatNum="+medicationPatLater.MedicationPatNum);
			EForm eForm=NewMedForm(null,(medicationPatOnForm.MedDescript,""));
			eForm.ListEFormFields.AddRange(new[] { Typed("Email",email),Typed("City","Newtown"),
				Field("allergiesNone","X"),Field("allergy:Other","N",EnumEFormFieldType.RadioButtons),Typed("allergiesOther","Fenwikine, Quorvaxilen"),
				Field("problemsNone","X"),Field("problem:Other","N",EnumEFormFieldType.RadioButtons),Typed("problemsOther","Lorribundosys, Brevantoxia") });
			List<string> listTold;
			List<string> listChanges;
			List<string> listNotImported;
			EFormImport.SetAllergiesAsOther(false);
			EFormImport.SetProblemsAsOther(false);
			try {
				listTold=ImportTold(eForm,out listChanges,out listNotImported);
			}
			finally {
				EFormImport.SetAllergiesAsOther(true);
				EFormImport.SetProblemsAsOther(true);
			}
			Assert.AreEqual(1,listTold.Count,"One line for the whole import.");
			Assert.AreEqual(1,listChanges.Count,string.Join(" | ",listChanges));
			JsonNode line=JsonNode.Parse(listTold[0])!;
			Assert.AreEqual(("EFormImported",EFORM_NUM,1),((string)line["Kind"]!,(long)line["EFormNum"]!,(int)line["Count"]!));
			CollectionAssert.AreEqual(new[] { "Count","EFormNum","Kind","LeftOut" },line.AsObject().Select(x => x.Key).OrderBy(x => x,StringComparer.Ordinal).ToArray());
			int CountNames(string start) => listNotImported.Single(x => x.StartsWith(start,StringComparison.Ordinal)).Split("; ").Length;
			string all=string.Join("\r\n",listNotImported);
			CollectionAssert.AreEqual(new[] { ("EmailOnOtherChart",1),("AllergiesNotStopped",1),("ProblemsNotStopped",1),("AllergiesUnmatched",2),("ProblemsUnmatched",2),("AllergyNames",1),("ProblemNames",1),
				("AllergiesNoneAndNamed",1),("ProblemsNoneAndNamed",1),("AllergiesTakenOff",CountNames("Allergies left in the chart")),("ProblemsTakenOff",CountNames("Problems left in the chart")),
				("MedicationsTakenOff",2),("MedicationsNotShown",1) },GetLeftOut(listTold[0]),all+"\r\n"+listTold[0]);
			foreach(string name in new[] { email,allergy,"Fenwikine","Kiwi",problem,"Brevantoxia","Text","Newtown","Synthetic" }) {
				Assert.IsFalse(listTold[0].Contains(name,StringComparison.OrdinalIgnoreCase),name);
			}
			Assert.AreEqual("0",CountOwnLines(),"The program writes none of its own then.");
		}

		///<summary>The patient's part and the medical history are saved by the API, and it refuses both: each is one reason. The user reads why, the line has the number.</summary>
		[TestMethod]
		public void EForm_ByItself_TellsARefusedSave() {
			List<string> listTold=ImportTold(NewEForm(Typed("City","Newtown"),Typed("allergiesOther",Unique("Latex"))),out List<string> listChanges,out List<string> listNotImported,null,ApiArea.Patients,ApiArea.Clinical);
			Assert.AreEqual(0,listChanges.Count);
			Assert.AreEqual(2,listNotImported.Count,string.Join(" | ",listNotImported));
			CollectionAssert.AreEqual(new[] { ("PatientRefused",1),("HealthRefused",1) },GetLeftOut(listTold.Single()));
			Assert.AreEqual(0,(int)JsonNode.Parse(listTold[0])!["Count"]!);
			Assert.IsFalse(listTold[0].Contains("deleted"),"Not the reason's words.");
		}

		///<summary>Changes alone: no list of reasons. Nothing changed and nothing left out: no line, which the API would refuse.</summary>
		[TestMethod]
		public void EForm_ByItself_WithoutAReason_TellsTheNumber_AndNothingWhenNothingWasDone() {
			string allergy=Unique("Latex");
			string problem=Unique("Gout");
			GetAllergyDefNum(allergy);//in the lists: nothing waits of them
			GetDiseaseDefNum(problem);
			List<string> listTold=ImportTold(NewEForm(Typed("City","Newtown"),Typed("allergiesOther",allergy),Field("problem:"+problem,"X")),out List<string> listChanges,out _);
			Assert.AreEqual(3,listChanges.Count);
			Assert.AreEqual("{\"Count\":3,\"EFormNum\":71,\"Kind\":\"EFormImported\"}",listTold.Single());
			Assert.AreEqual(0,ImportTold(NewEForm(Typed("City","Newtown"),Typed("allergiesOther",allergy)),out listChanges,out List<string> listNotImported).Count,string.Join(" | ",listNotImported));
			Assert.AreEqual(0,listChanges.Count);
		}

		///<summary>A server that doesn't know the kind yet: the import is done all the same, and the line is not sent again.</summary>
		[TestMethod]
		public void EForm_ByItself_ALineThatIsRefused_EndsNothing() {
			List<string> listTold=ImportTold(NewEForm(Typed("City","Newtown")),out List<string> listChanges,out List<string> listNotImported,new ApiException("logAuditLines",400,"invalid_value","","The value is not valid"));
			Assert.AreEqual((1,1,0),(listTold.Count,listChanges.Count,listNotImported.Count));
			Assert.AreEqual("Newtown",Patients.GetPat(_patNum).City);
		}
	}
}
