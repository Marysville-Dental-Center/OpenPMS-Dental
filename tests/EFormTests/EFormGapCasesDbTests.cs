// What an eForm puts into the chart by itself, by the table of cases that the OpenPMS API goes by as well (Data/eform-gap-cases.json, the same file in both, byte for byte; its About explains the members). On a scratch
// database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EFormTests {
	[TestClass]
	public class EFormGapCasesDbTests {
		private static readonly string DB_NAME=TestDb.ScratchName("ef3");
		private static readonly string[] _arrayFields=new[] { "FName","LName","MiddleI","Preferred","Address","Address2","City","State","Zip","HmPhone","WirelessPhone","WkPhone","Email","StudentStatus","SSN","Birthdate","Gender",
			"Position","PreferConfirmMethod","PreferContactMethod","PreferRecallMethod","ICEName","ICEPhone" };
		private static readonly string[] _arrayAsOne=new[] { "Address","Address2","City","State","Zip","ICEName","ICEPhone" };
		private const string WAITING="Patient information not imported: to be compared with the chart: ";
		private const string NOT_READABLE="Patient information not imported: the form's answer can't be read: ";
		private static string? _skipReason;
		private static JsonDocument _jsonDocument=null!;
		///<summary>How an answer is read by the choices of its question: proposed for the common table (About in the file), and tested here with it.</summary>
		private static JsonDocument _jsonDocumentChoices=null!;
		private CultureInfo _cultureInfoOld=null!;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=TestDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			TestDb.CreateFresh25_3(DB_NAME);
			Security.CurUser=Userods.GetFirstOrDefault(x => true)??new Userod() { UserNum=1,UserName="Admin" };
			_jsonDocument=JsonDocument.Parse(File.ReadAllText(TestDb.FindRepoFile(Path.Combine("tests","EFormTests","Data","eform-gap-cases.json"))));
			_jsonDocumentChoices=JsonDocument.Parse(File.ReadAllText(TestDb.FindRepoFile(Path.Combine("tests","EFormTests","Data","eform-choice-cases.json"))));
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null) {
				return;
			}
			_jsonDocument.Dispose();
			_jsonDocumentChoices.Dispose();
			try {
				TestDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//Harmless; the name is unique to this run.
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			_cultureInfoOld=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US",useUserOverride:false);
			TestDb.Connect(DB_NAME);
		}

		[TestCleanup]
		public void TestCleanup() {
			Thread.CurrentThread.CurrentCulture=_cultureInfoOld??Thread.CurrentThread.CurrentCulture;
		}

		private static Dictionary<string,string> ToDictionary(JsonElement jsonElement) {
			return jsonElement.EnumerateObject().ToDictionary(x => x.Name,x => x.Value.GetString()!);
		}

		private static EFormField MakeField(JsonElement jsonElement) {
			string GetText(string name,string valueElse) => jsonElement.TryGetProperty(name,out JsonElement value) ? value.GetString()! : valueElse;
			EFormField eFormField=EFormLogicTests.Field((EnumEFormFieldType)Enum.Parse(typeof(EnumEFormFieldType),GetText("Type","TextField")),GetText("DbLink",""),GetText("Value",""));
			eFormField.AutoImport=!jsonElement.TryGetProperty("AutoImport",out JsonElement isAutoImport) || isAutoImport.GetBoolean();
			(eFormField.PickListVis,eFormField.PickListDb,eFormField.PickListVisEnglish)=(GetText("Vis",""),GetText("Db",""),GetText("English",""));
			return eFormField;
		}

		///<summary>What the chart has, by the names of the links; what is empty isn't in it.</summary>
		private static Dictionary<string,string> ReadChart(long patNum) {
			Patient patient=Patients.GetPat(patNum);
			PatientNote patientNote=PatientNotes.Refresh(patNum,patNum);
			Dictionary<string,string> dictChart=new Dictionary<string,string>();
			foreach(string name in _arrayFields) {
				object value=name.StartsWith("ICE",StringComparison.Ordinal) ? typeof(PatientNote).GetField(name)!.GetValue(patientNote)! : typeof(Patient).GetField(name)?.GetValue(patient)
					??typeof(Patient).GetProperty(name)!.GetValue(patient)!;
				string text=value is DateTime date ? date.Year<1880 ? "" : date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) : value.ToString()!;
				if(text!="" && !(name=="Gender" && text=="Unknown") && !(name.StartsWith("Prefer",StringComparison.Ordinal) && text=="None") && !(name=="Position" && text=="Single")) {
					dictChart.Add(name,text);
				}
			}
			return dictChart;
		}

		private static long InsertPatient(Dictionary<string,string> dictChart) {
			Patient patient=new Patient { LName="",FName="",PatStatus=PatientStatus.Patient,Gender=PatientGender.Unknown };
			PatientGender GetGender(string text) => (PatientGender)Enum.Parse(typeof(PatientGender),text);
			ContactMethod GetMethod(string text) => (ContactMethod)Enum.Parse(typeof(ContactMethod),text);
			foreach(KeyValuePair<string,string> pair in dictChart) {
				switch(pair.Key) {
					case "Gender": patient.Gender=GetGender(pair.Value); break;
					case "Position": patient.Position=(PatientPosition)Enum.Parse(typeof(PatientPosition),pair.Value); break;
					case "PreferConfirmMethod": patient.PreferConfirmMethod=GetMethod(pair.Value); break;
					case "PreferContactMethod": patient.PreferContactMethod=GetMethod(pair.Value); break;
					case "PreferRecallMethod": patient.PreferRecallMethod=GetMethod(pair.Value); break;
					case "Birthdate": patient.Birthdate=DateTime.ParseExact(pair.Value,"yyyy-MM-dd",CultureInfo.InvariantCulture); break;
					case "FName": patient.FName=pair.Value; break;
					case "LName": patient.LName=pair.Value; break;
					case "Address": patient.Address=pair.Value; break;
					case "Address2": patient.Address2=pair.Value; break;
					case "City": patient.City=pair.Value; break;
					case "HmPhone": patient.HmPhone=pair.Value; break;
					case "WkPhone": patient.WkPhone=pair.Value; break;
					case "SSN": patient.SSN=pair.Value; break;
					case "ICEName":
					case "ICEPhone": break;//below
					default: throw new AssertFailedException("The table has a field of the chart that this test does not fill: "+pair.Key);
				}
			}
			Patients.Insert(patient,false);
			DataCore.NonQ("UPDATE patient SET Guarantor=PatNum WHERE PatNum="+POut.Long(patient.PatNum));
			PatientNotes.Refresh(patient.PatNum,patient.PatNum);//makes the row
			DataCore.NonQ("UPDATE patientnote SET ICEName='"+POut.String(dictChart.TryGetValue("ICEName",out string? name) ? name : "")+"',ICEPhone='"
				+POut.String(dictChart.TryGetValue("ICEPhone",out string? phone) ? phone : "")+"' WHERE PatNum="+POut.Long(patient.PatNum));
			return patient.PatNum;
		}

		///<summary>isShown: the form is known to have shown the patient what the chart has (HealthImportMatch.IsFilledFromChart).</summary>
		private static EForm SaveForm(long patNum,JsonElement jsonElementFields,Func<string,string>? funcGetLink=null,bool isShown=true) {
			EForm eForm=new EForm { IsNew=true,PatNum=patNum,Description="Synthetic registration",DateTimeShown=DateTime.Now,Status=isShown ? EnumEFormStatus.None : EnumEFormStatus.Filled,
				ListEFormFields=jsonElementFields.EnumerateArray().Select(x => MakeField(x)).ToList() };
			for(int i=0;i<eForm.ListEFormFields.Count;i++) {
				eForm.ListEFormFields[i].DbLink=funcGetLink?.Invoke(eForm.ListEFormFields[i].DbLink)??eForm.ListEFormFields[i].DbLink;
				eForm.ListEFormFields[i].PatNum=patNum;
				eForm.ListEFormFields[i].ItemOrder=i;
			}
			EForms.SaveNewEForms(new List<EForm> { eForm });
			return eForm;
		}

		private static string ToText(IEnumerable<KeyValuePair<string,string>> pairs) {
			return string.Join("; ",pairs.OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+"="+x.Value));
		}

		///<summary>The patient's fields. An answer that the practice did not set to import by itself is said only where it holds the rest of its address or contact back (EFormImport.GetTextsOfWaits says why).</summary>
		[TestMethod]
		public void Person() {
			List<string> listWrong=new List<string>();
			int count=0;
			foreach(JsonElement jsonElement in new[] { _jsonDocument,_jsonDocumentChoices }.SelectMany(x => x.RootElement.GetProperty("Person").EnumerateArray())) {
				count++;
				Dictionary<string,string> dictChart=ToDictionary(jsonElement.GetProperty("Chart"));
				long patNumOther=jsonElement.TryGetProperty("IsEmailOnOtherChart",out JsonElement isOnOther) && isOnOther.GetBoolean() ? InsertPatient(new Dictionary<string,string>()) : 0;
				if(patNumOther!=0) {
					DataCore.NonQ("UPDATE patient SET Email='ann@example.com' WHERE PatNum="+POut.Long(patNumOther));
				}
				long patNum=InsertPatient(dictChart);
				Dictionary<string,string> dictExpected=ReadChart(patNum);
				foreach(KeyValuePair<string,string> pair in ToDictionary(jsonElement.GetProperty("Fills"))) {
					dictExpected[pair.Key]=pair.Value;
				}
				EFormImport.ImportAutoFields(SaveForm(patNum,jsonElement.GetProperty("Form")),out List<string> listNotImported);
				Dictionary<string,string> dictWaits=ToDictionary(jsonElement.GetProperty("Waits"));
				List<string> listWaits=dictWaits.Where(x => x.Value!="by_hand" || _arrayAsOne.Contains(x.Key)).Select(x => x.Key).OrderBy(x => x,StringComparer.Ordinal).ToList();
				List<string> listSaid=listNotImported.SelectMany(x => x==EFormImport.GetEmailNotImportedText() ? new[] { "Email" } : x.StartsWith(WAITING,StringComparison.Ordinal) ? x.Substring(WAITING.Length).Split(", ")
					: x.StartsWith(NOT_READABLE,StringComparison.Ordinal) ? x.Substring(NOT_READABLE.Length).Split(", ") : new[] { x }).OrderBy(x => x,StringComparer.Ordinal).ToList();
				string expected="["+ToText(dictExpected)+"] waits: "+string.Join(", ",listWaits);
				string actual="["+ToText(ReadChart(patNum))+"] waits: "+string.Join(", ",listSaid);
				if(actual!=expected) {
					listWrong.Add(jsonElement.GetProperty("Name").GetString()+"\r\n  expected "+expected+"\r\n  actual   "+actual);
				}
				DataCore.NonQ("UPDATE patient SET Email='' WHERE PatNum IN("+POut.Long(patNum)+","+POut.Long(patNumOther)+")");//an address is one patient's
			}
			Assert.IsTrue(count>=44,"The tables were read.");
			Assert.AreEqual(0,listWrong.Count,"\r\n"+string.Join("\r\n",listWrong));
		}

		private static void FillLists(JsonElement jsonElement) {
			DataCore.NonQ("DELETE FROM allergydef");
			DataCore.NonQ("DELETE FROM diseasedef");
			int itemOrder=0;
			foreach(JsonElement jsonElementDef in jsonElement.EnumerateArray()) {
				string name=jsonElementDef.GetProperty("Name").GetString()!;
				bool isHidden=jsonElementDef.TryGetProperty("IsHidden",out JsonElement isHiddenValue) && isHiddenValue.GetBoolean();
				AllergyDefs.Insert(new AllergyDef { Description=name,IsHidden=isHidden });
				DiseaseDefs.Insert(new DiseaseDef { DiseaseName=name,IsHidden=isHidden,ItemOrder=itemOrder++ });
			}
			DiseaseDefs.RefreshCache();
		}

		///<summary>The patient's active allergies or problems, "Other" ones with their words.</summary>
		private static List<string> ReadHealth(long patNum,bool isProblem) {
			return DataCore.GetTable(isProblem ? "SELECT DiseaseName,PatNote FROM disease INNER JOIN diseasedef ON disease.DiseaseDefNum=diseasedef.DiseaseDefNum WHERE ProbStatus=0 AND PatNum="+POut.Long(patNum)
				: "SELECT Description,Reaction FROM allergy INNER JOIN allergydef ON allergy.AllergyDefNum=allergydef.AllergyDefNum WHERE StatusIsActive=1 AND PatNum="+POut.Long(patNum)).Select()
				.Select(x => x[0]+(x[1].ToString()=="" ? "" : " ("+x[1]+")")).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		///<summary>Each line that the program says of an allergy that waits; the same for problems (isProblem).</summary>
		private static List<string> GetLines(JsonElement jsonElement,bool isProblem,bool isAsOther,List<string> listAddsAsOther,bool isShown) {
			EFormUnlistedTexts eFormUnlistedTexts=isProblem ? EFormUnlistedTexts.Problems : EFormUnlistedTexts.Allergies;
			string kinds=isProblem ? "Problems" : "Allergies";
			Dictionary<string,string> dictStarts=new Dictionary<string,string> {
				{ "would_make_inactive",kinds+" left in the chart (the form says that the patient does not have them): " },
				{ "not_on_form",kinds+" left in the chart (the patient removed them from the form): " },
			};
			dictStarts["none_while_active"]=dictStarts["would_make_inactive"];
			List<(string name,string reason)> listWaits=jsonElement.GetProperty("Waits").EnumerateArray().Select(x => (x[0].GetString()!,x[1].GetString()!)).Where(x => (x.Item2!="by_hand" || jsonElement.TryGetProperty("Says",out _))
				&& (isShown || x.Item2!="not_on_form")).ToList();//of a form that may not have shown it, the program does not say that the patient took it off
			List<string> listLines=listWaits.Where(x => dictStarts.ContainsKey(x.reason)).GroupBy(x => dictStarts[x.reason]).Select(x => x.Key+string.Join("; ",x.Select(y => y.name))).ToList();
			foreach((string name,string reason) in listWaits.Where(x => !dictStarts.ContainsKey(x.reason))) {
				switch(reason) {
					case "by_hand"://an answer that staff have to read
						listLines.Add((isProblem ? "Problem" : "Allergy")+" not imported, to be decided: "+(name=="" ? "None" : name)+" (the form says: "+jsonElement.GetProperty("Says").GetString()+")");
						break;
					case "none_and_named":
						listLines.Add(isProblem ? "Problems: the form says both None and a problem" : "Allergies: the form says both None and an allergy");
						break;
					case "other":
						listLines.Add(eFormUnlistedTexts.OtherUnsaid);
						break;
					case "not_in_list":
					case "almost_in_list":
						listLines.Add((listAddsAsOther.Contains(name) ? eFormUnlistedTexts.AddedAsOther : isAsOther ? eFormUnlistedTexts.NoOther : eFormUnlistedTexts.Unwanted)+name);
						if(reason=="almost_in_list") {
							listLines.Add("Check the name of "+(isProblem ? "problem" : "allergy")+" \""+name+"\". Looks almost like "+string.Join(", ",ToList(jsonElement,"Likely").Select(x => "\""+x+"\""))+" in the list.");
						}
						break;
					default:
						throw new AssertFailedException("The table has a reason that this test does not know: "+reason);
				}
			}
			return listLines;
		}

		private static List<string> ToList(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement list) ? list.EnumerateArray().Select(x => x.GetString()!).ToList() : new List<string>();
		}

		///<summary>IsShown: the form is known to have shown the patient what the chart has, as each one that is filled in the program. A case without it goes with a form from elsewhere, and with one of the program as well, unless
		///that makes it another case: a question without an answer is then a Yes that the patient took away.</summary>
		private static IEnumerable<(JsonElement jsonElement,bool isShown)> GetCasesOfAllergies() {
			foreach(JsonElement jsonElement in new[] { _jsonDocument,_jsonDocumentChoices }.SelectMany(x => x.RootElement.GetProperty("Allergies").EnumerateArray())) {
				bool isShown=jsonElement.TryGetProperty("IsShown",out JsonElement isShownValue) && isShownValue.GetBoolean();
				bool hasQuestionWithoutAnswer=jsonElement.GetProperty("Form").EnumerateArray().Any(x => x.GetProperty("DbLink").GetString()!.StartsWith("allergy:",StringComparison.Ordinal) && x.GetProperty("Value").GetString()==""
					&& x.TryGetProperty("Type",out JsonElement type) && type.GetString()==nameof(EnumEFormFieldType.RadioButtons));
				if(isShown || !hasQuestionWithoutAnswer) {
					yield return (jsonElement,true);
				}
				if(!isShown) {
					yield return (jsonElement,false);
				}
			}
		}

		///<summary>Allergies, and problems by the same cases. The practice's lists stay as they are, and the same form imported twice adds nothing twice.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AllergiesAndProblems(bool isProblem) {
			List<string> listWrong=new List<string>();
			int count=0;
			string ToKind(string link) => isProblem ? link.Replace("allergies","problems").Replace("allergy:","problem:") : link;
			try {
				foreach((JsonElement jsonElement,bool isShown) in GetCasesOfAllergies()) {
					count++;
					FillLists(jsonElement.TryGetProperty("AllergyList",out JsonElement allergyList) ? allergyList : _jsonDocument.RootElement.GetProperty("AllergyList"));
					bool isAsOther=!jsonElement.TryGetProperty("AsOther",out JsonElement isAsOtherValue) || isAsOtherValue.GetBoolean();
					EFormImport.SetAllergiesAsOther(isAsOther);
					EFormImport.SetProblemsAsOther(isAsOther);
					long patNum=InsertPatient(new Dictionary<string,string>());
					foreach(JsonElement jsonElementChart in jsonElement.GetProperty("Chart").EnumerateArray()) {
						string name=jsonElementChart.GetProperty("Name").GetString()!;
						string words=jsonElementChart.GetProperty("Words").GetString()!;
						if(isProblem) {
							Diseases.Insert(new Disease { PatNum=patNum,DiseaseDefNum=DiseaseDefs.GetForName(name).DiseaseDefNum,PatNote=words,ProbStatus=ProblemStatus.Active });
						}
						else {
							Allergies.Insert(new Allergy { PatNum=patNum,AllergyDefNum=AllergyDefs.GetForName(name).AllergyDefNum,Reaction=words,StatusIsActive=true });
						}
					}
					List<string> listAddsAsOther=ToList(jsonElement,"AddsAsOther");
					List<string> listExpected=ReadHealth(patNum,isProblem).Concat(ToList(jsonElement,"Adds")).Concat(listAddsAsOther.Select(x => "Other ("+x+")")).OrderBy(x => x,StringComparer.Ordinal).ToList();
					string GetListNames() => string.Join(",",DataCore.GetTable("SELECT Description FROM allergydef UNION ALL SELECT DiseaseName FROM diseasedef").Select().Select(x => x[0].ToString()));
					string listNamesBefore=GetListNames();
					EForm eForm=SaveForm(patNum,jsonElement.GetProperty("Form"),ToKind,isShown);
					EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
					string expected=string.Join("; ",listExpected)+"\r\n             "+string.Join("\r\n             ",GetLines(jsonElement,isProblem,isAsOther,listAddsAsOther,isShown).OrderBy(x => x,StringComparer.Ordinal));
					string actual=string.Join("; ",ReadHealth(patNum,isProblem))+"\r\n             "+string.Join("\r\n             ",listNotImported.OrderBy(x => x,StringComparer.Ordinal));
					string name1=jsonElement.GetProperty("Name").GetString()!+(isShown ? "" : " (a form from elsewhere)");
					if(actual!=expected) {
						listWrong.Add(name1+"\r\n  expected   "+expected+"\r\n  actual     "+actual);
					}
					if(GetListNames()!=listNamesBefore) {
						listWrong.Add(name1+": the practice's list was changed: "+GetListNames());
					}
					EFormImport.ImportAutoFields(eForm,out _);
					if(!ReadHealth(patNum,isProblem).SequenceEqual(listExpected)) {
						listWrong.Add(name1+": the same form again: "+string.Join("; ",ReadHealth(patNum,isProblem)));
					}
				}
			}
			finally {
				EFormImport.SetAllergiesAsOther(true);
				EFormImport.SetProblemsAsOther(true);
			}
			Assert.IsTrue(count>=94,"The tables were read.");
			Assert.AreEqual(0,listWrong.Count,"\r\n"+string.Join("\r\n",listWrong));
		}
	}
}
