// READS-SETUP (docs/port-notes/READS-SETUP.md): a list shows the names of its rows by one question, however many rows it has: from the scratch database as today and through the fake OpenPMS API.
// One allergy, laboratory or grading scale at a time was a trip to the server for each row while the window waited. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Text.Json.Nodes;
using BPROCTests;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SetupNamesAtOnceTests {
		private const long PATIENT_ONE=901;
		private const long PATIENT_MANY=902;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();
			}
			ScratchDb.Create(_dbName);
			foreach(string command in new[] {
				"DELETE FROM allergydef","DELETE FROM reminderrule","DELETE FROM diseasedef",
				"INSERT INTO patient (PatNum,LName,FName,Guarantor) VALUES (901,'Sampleton','One',901),(902,'Sampleton','Many',902)",
				"INSERT INTO allergydef (AllergyDefNum,Description) VALUES (901,'Sample dust'),(902,'Sample nuts'),(903,'Sample latex'),(904,'Sample wool')",
				//the definition 999 is gone
				"INSERT INTO allergy (PatNum,AllergyDefNum,StatusIsActive) VALUES (901,901,1),(902,901,1),(902,902,0),(902,903,1),(902,904,1),(902,999,1)",
				"INSERT INTO laboratory (LaboratoryNum,Description,Phone) VALUES (901,'Sample lab','555-0104'),(902,'Other lab','555-0105')",
				"INSERT INTO labcase (PatNum,LaboratoryNum,DateTimeCreated) VALUES (901,901,'2031-01-01'),(902,901,'2031-01-01'),(902,902,'2031-01-02'),(902,999,'2031-01-03')",
				"INSERT INTO labcase (PatNum,LaboratoryNum,AptNum,DateTimeCreated) VALUES (901,999,977,'2031-01-01')",
				"INSERT INTO labcase (PatNum,LaboratoryNum,AptNum,PlannedAptNum,DateTimeCreated,Instructions) VALUES (903,901,981,0,'2031-01-01','sent'),(903,901,0,982,'2031-01-01','planned'),(903,902,981,982,'2031-01-01','both'),"
					+"(903,902,0,0,'2031-01-01','free')",
				"INSERT INTO reminderrule (ReminderCriterion,CriterionFK,CriterionValue,Message) VALUES (2,901,'','a'),(2,903,'','b'),(2,904,'','c'),(2,999,'','d')",
				"INSERT INTO rxdef (RxDefNum,Drug) VALUES (901,'Sample one'),(902,'Sample many')",
				"INSERT INTO rxalert (RxDefNum,AllergyDefNum,NotificationMsg) VALUES (901,901,''),(902,901,''),(902,903,''),(902,999,'')",
				"INSERT INTO provider (ProvNum,Abbr,LName) VALUES (901,'P1','Sampleton')",
				"INSERT INTO gradingscale (GradingScaleNum,Description,ScaleType) VALUES (901,'Sample scale',0),(902,'Other scale',0),(903,'Third scale',0)",
				"INSERT INTO gradingscaleitem (GradingScaleNum,GradeShowing,GradeNumber) VALUES (901,'B',3),(901,'A',4),(902,'X',1),(903,'Y',2)",
				"INSERT INTO evaluation (EvaluationNum,InstructNum,StudentNum,EvalTitle,GradingScaleNum) VALUES (901,901,901,'One',901),(902,901,901,'Many',901)",
				"INSERT INTO evaluationcriterion (EvaluationNum,CriterionDescript,GradingScaleNum,ItemOrder) VALUES (901,'a',901,0),(902,'a',901,0),(902,'b',902,1),(902,'c',903,2),(902,'d',902,3)" })
			{
				DataCore.NonQ(command);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
		}

		private static AreaKit MakeKit() {
			AreaKit areaKit=new AreaKit(ApiArea.SetupLists);
			void Store<T>(List<T> listRows) where T:TableBase {
				listRows.ForEach(x => areaKit.Rows.AddStored(ApiRowTables.Get<T>(),ClinicalKit.ToJson(x)));
			}
			Store(OpenPmsDentalBusiness.Crud.AllergyCrud.SelectMany("SELECT * FROM allergy"));
			Store(OpenPmsDentalBusiness.Crud.AllergyDefCrud.SelectMany("SELECT * FROM allergydef"));
			Store(OpenPmsDentalBusiness.Crud.CDSPermissionCrud.SelectMany("SELECT * FROM cdspermission"));
			Store(OpenPmsDentalBusiness.Crud.LaboratoryCrud.SelectMany("SELECT * FROM laboratory"));
			Store(OpenPmsDentalBusiness.Crud.LabCaseCrud.SelectMany("SELECT * FROM labcase"));
			Store(OpenPmsDentalBusiness.Crud.ReminderRuleCrud.SelectMany("SELECT * FROM reminderrule"));
			Store(OpenPmsDentalBusiness.Crud.GradingScaleCrud.SelectMany("SELECT * FROM gradingscale"));
			Store(OpenPmsDentalBusiness.Crud.GradingScaleItemCrud.SelectMany("SELECT * FROM gradingscaleitem"));
			List<Evaluation> listEvaluations=OpenPmsDentalBusiness.Crud.EvaluationCrud.SelectMany("SELECT * FROM evaluation");
			Store(listEvaluations);
			foreach(Evaluation evaluation in listEvaluations) {
				JsonObject jsonObject=ClinicalKit.ToJson(evaluation);
				jsonObject["Criterions"]=new JsonArray(OpenPmsDentalBusiness.Crud.EvaluationCriterionCrud.SelectMany("SELECT * FROM evaluationcriterion WHERE EvaluationNum="+evaluation.EvaluationNum)
					.Select(x => (JsonNode)ClinicalKit.ToJson(x)).ToArray());
				areaKit.Api.Documents["/evaluations/"+evaluation.EvaluationNum+"/Whole"]=jsonObject;
			}
			ServeAlertsAndRules(areaKit);
			return areaKit;
		}

		///<summary>The API finds out which alerts and rules concern a patient, and names what they are about: one question, and none for a definition (READS-CLINICAL). A definition that is gone has no name.</summary>
		private static void ServeAlertsAndRules(AreaKit areaKit) {
			Dictionary<long,string> dictNames=OpenPmsDentalBusiness.Crud.AllergyDefCrud.SelectMany("SELECT * FROM allergydef").ToDictionary(x => x.AllergyDefNum,x => x.Description);
			ILookup<long,long> lookupActive=OpenPmsDentalBusiness.Crud.AllergyCrud.SelectMany("SELECT * FROM allergy WHERE StatusIsActive=1").ToLookup(x => x.PatNum,x => x.AllergyDefNum);
			List<RxAlert> listRxAlerts=OpenPmsDentalBusiness.Crud.RxAlertCrud.SelectMany("SELECT * FROM rxalert ORDER BY RxAlertNum");
			List<EhrTrigger> listEhrTriggers=OpenPmsDentalBusiness.Crud.EhrTriggerCrud.SelectMany("SELECT * FROM ehrtrigger WHERE AllergyDefNumList<>''");
			areaKit.Api.Serve(ApiOperations.ListRxAlertMatches,call => new JsonObject { ["Items"]=new JsonArray(listRxAlerts
				.Where(x => x.RxDefNum==long.Parse(call.Values[0]) && lookupActive[long.Parse(call.Query["PatNum"])].Contains(x.AllergyDefNum)).Select(x => (JsonNode)new JsonObject { ["RxAlertNum"]=x.RxAlertNum,
					["Kind"]="Allergy",["DefNum"]=x.AllergyDefNum,["RowNum"]=1,["Name"]=dictNames.GetValueOrDefault(x.AllergyDefNum),["NotificationMsg"]="",["IsHighSignificance"]=false }).ToArray()) });
			List<ReminderRule> listReminderRules=OpenPmsDentalBusiness.Crud.ReminderRuleCrud.SelectMany("SELECT * FROM reminderrule ORDER BY ReminderRuleNum");
			areaKit.Api.Serve(ApiOperations.ListReminderRulesForPatient,call => new JsonObject { ["Items"]=new JsonArray(listReminderRules
				.Where(x => lookupActive[long.Parse(call.Query["PatNum"])].Contains(x.CriterionFK)).Select(x => (JsonNode)ClinicalKit.ToJson(x)).ToArray()) });
			areaKit.Api.Serve(ApiOperations.MatchEhrTriggers,call => {
				List<long> listActive=lookupActive[(long)call.Body["PatNum"]!].ToList();
				JsonArray jsonArrayRules=new JsonArray();
				foreach(EhrTrigger ehrTrigger in listEhrTriggers) {//each needs two of its allergies
					List<long> listNums=ehrTrigger.AllergyDefNumList.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).Where(listActive.Contains).ToList();
					if(listNums.Count>1) {
						jsonArrayRules.Add(new JsonObject { ["EhrTrigger"]=ClinicalKit.ToJson(ehrTrigger),["InterventionMessage"]="",["References"]=new JsonArray(listNums.Select(x => (JsonNode)new JsonObject {
							["Type"]="Allergy",["Code"]=x.ToString(),["CodeSystem"]="AllergyDef",["Description"]=dictNames[x] }).ToArray()) });
					}
				}
				return new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["Rules"]=jsonArrayRules }) };
			});
		}

		///<summary>What a window shows for the patient with one row and for the one with many, and how often each of the tables was asked for. Both ways show the same.</summary>
		private static (string shown,string[] counts)[] AskBothWays(Func<long,string> func,params Type[] arrayTables) {
			(string shown,string[] counts)[] arrayAnswers=Ask(func,new[] { false,true },arrayTables);
			Assert.AreEqual(arrayAnswers[0].shown,arrayAnswers[2].shown,"The same through the API");
			Assert.AreEqual(arrayAnswers[1].shown,arrayAnswers[3].shown,"The same through the API");
			return arrayAnswers;
		}

		private static (string shown,string[] counts)[] Ask(Func<long,string> func,bool[] arrayWays,params Type[] arrayTables) {
			List<(string,string[])> listAnswers=new List<(string,string[])>();
			foreach(bool isApi in arrayWays) {
				using AreaKit? areaKit=isApi ? MakeKit() : null;
				Userod? userodWas=Security.CurUser;
				try {
					Security.CurUser??=new Userod { UserNum=1,UserName="Example" };
					ApiRouting.FuncIsReadRoutedOverride=x => isApi && (x==ApiArea.Clinical || x==ApiArea.Appointments);
					foreach(long patNum in new[] { PATIENT_ONE,PATIENT_MANY }) {
						string shown="";
						List<string> listCommands=new List<string>();
						areaKit?.TakeRequests();
						WindowRig.Run(() => listCommands=ClaimWindowRig.Listen(() => shown=func(patNum)));
						List<string> listRequests=areaKit?.TakeRequests()??new List<string>();
						listAnswers.Add((shown,arrayTables.Select(x => {
							ApiRowTable apiRowTable=ApiRowTables.Get(x);
							int countStatements=listCommands.Count(y => y.Contains("FROM "+apiRowTable.TableName+" ",StringComparison.OrdinalIgnoreCase));
							int countRequests=listRequests.Count(y => y.StartsWith("GET "+apiRowTable.Collection,StringComparison.Ordinal) && (y.Length==("GET "+apiRowTable.Collection).Length || "?/".Contains(y["GET ".Length+apiRowTable.Collection.Length])));
							Assert.AreEqual(0,isApi ? countStatements : countRequests,"The other way was asked for "+apiRowTable.TableName);
							return x.Name+" "+(countStatements+countRequests);
						}).ToArray()));
					}
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=null;
					Security.CurUser=userodWas;
				}
			}
			return listAnswers.ToArray();
		}

		private static void AssertOnce((string shown,string[] counts)[] arrayAnswers,string shownOne,string shownMany,params string[] arrayCounts) {
			Assert.AreEqual(shownOne,arrayAnswers[0].shown);
			Assert.AreEqual(shownMany,arrayAnswers[1].shown);
			foreach((string shown,string[] counts) in arrayAnswers) {
				Assert.AreEqual(string.Join(",",arrayCounts),string.Join(",",counts),shown);
			}
		}

		private static string ShowGrid(object window,string field,int column=0) {
			return string.Join("|",WindowRig.Get<GridOD>(window,field).ListGridRows.Select(x => x.Cells[column].Text));
		}

		///<summary>Through the API the window's one answer has the names, also that of one whose definition is gone: MedicalWindowTests.</summary>
		[TestMethod]
		public void MedicalWindow_AsksForTheNamesOnce() {
			AssertOnce(Ask(patNum => {
				using FormMedical formMedical=new FormMedical(new PatientNote { PatNum=patNum },Patients.GetPat(patNum));
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(formMedical,"checkShowInactiveAllergies").Checked=true;//fills the list
				return ShowGrid(formMedical,"gridAllergies");
			},new[] { false },typeof(AllergyDef),typeof(CDSPermission)),"Sample dust","Sample dust|Sample nuts|Sample latex|Sample wool|MISSING ALLERGY","AllergyDef 1","CDSPermission 1");
		}

		[TestMethod]
		public void LabCasesToChoose_AskForTheLaboratoriesOnce() {
			AssertOnce(AskBothWays(patNum => {
				using FormLabCaseSelect formLabCaseSelect=new FormLabCaseSelect { PatNum=patNum,IsSelectingUnattached=true };
				WindowRig.Call(formLabCaseSelect,"FillGrid");
				return string.Join(",",(ShowGrid(formLabCaseSelect,"gridMain",1)+"|"+ShowGrid(formLabCaseSelect,"gridMain",2)).Split('|').OrderBy(x => x,StringComparer.Ordinal));
			},typeof(Laboratory),typeof(LabCase)),"555-0104,Sample lab",",555-0104,555-0105,Lab Not Found,Other lab,Sample lab","Laboratory 1","LabCase 1");
		}

		///<summary>READS-APPT, part 7 c: of the appointment, of the planned one, and what of the patient's can be attached to each.</summary>
		[TestMethod]
		public void LabCasesToChoose_AreThoseOfTheAppointment_OrThoseThatCanBeAttached() {
			foreach((bool isSelectingUnattached,bool isPlanned,string expected) in new[] { (false,false,"sent|both"),(false,true,"planned|both"),(true,false,"planned|free"),(true,true,"free") }) {
				(string shown,string[] counts)[] arrayAnswers=AskBothWays(patNum => {
					using FormLabCaseSelect formLabCaseSelect=new FormLabCaseSelect { PatNum=903,AptNum=isPlanned ? 982 : 981,IsPlanned=isPlanned,IsSelectingUnattached=isSelectingUnattached };
					WindowRig.Call(formLabCaseSelect,"FormLabCaseSelect_Load");
					return ShowGrid(formLabCaseSelect,"gridMain",3);
				},typeof(LabCase));
				AssertOnce(arrayAnswers,expected,expected,"LabCase 1");
			}
		}

		///<summary>Without an answer the window says why and doesn't open empty, as if the patient had no lab case.</summary>
		[TestMethod]
		public void LabCasesToChoose_WithoutAnAnswer_SaysSo_AndCloses() {
			using AreaKit areaKit=new AreaKit(ApiArea.SetupLists);
			try {
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
				areaKit.Server.FuncRaw=x => !x.PathAndQuery.StartsWith("/api/v1/labcases",StringComparison.Ordinal) ? null : new FakeRawAnswer { Status=503,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="Not now.",["status"]=503 }.ToJsonString()) };
				List<string> listMessages=WindowRig.Run(() => {
					using FormLabCaseSelect formLabCaseSelect=new FormLabCaseSelect { PatNum=903,IsSelectingUnattached=true };
					WindowRig.Call(formLabCaseSelect,"FormLabCaseSelect_Load");
					Assert.AreEqual(System.Windows.Forms.DialogResult.Cancel,formLabCaseSelect.DialogResult);
				});
				Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void PrescriptionAlert_AsksForTheNamesOnce_AndNamesTheOneThatIsGone() {
			foreach(bool isEdit in new[] { false,true }) {
				(string shown,string[] counts)[] arrayAnswers=AskBothWays(num => {
					if(isEdit) {
						using FormRxDefEdit formRxDefEdit=new FormRxDefEdit(RxDefs.GetOne(num));
						WindowRig.Call(formRxDefEdit,"FillAlerts");
						OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(formRxDefEdit,"listAlerts");
						return string.Join("|",Enumerable.Range(0,listBox.Items.Count).Select(x => listBox.Items.GetTextShowingAt(x)));//the place in the list says which alert a double-click opens
					}
					RxAlertL.DisplayAlerts(num,num);//the message is closed by the rig: not "Yes"
					return "";
				},typeof(AllergyDef));
				AssertOnce(arrayAnswers.Take(isEdit ? 4 : 2).ToArray(),isEdit ? "Sample dust" : "",isEdit ? "Sample dust|Sample latex|(allergy deleted)" : "","AllergyDef 1");
				if(!isEdit) {//the names come with the alerts
					Assert.AreEqual("AllergyDef 0,AllergyDef 0",string.Join(",",arrayAnswers.Skip(2).Select(x => x.counts.Single())));
				}
			}
			foreach(bool isApi in new[] { false,true }) {
				using AreaKit? areaKit=isApi ? MakeKit() : null;
				string message;
				try {
					ApiRouting.FuncIsReadRoutedOverride=x => isApi && x==ApiArea.Clinical;
					message=string.Join(" ",WindowRig.Run(() => RxAlertL.DisplayAlerts(PATIENT_MANY,902)));
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=null;
				}
				foreach(string name in new[] { "Sample dust","Sample latex","(an allergy without a name in the list)" }) {
					StringAssert.Contains(message,name);
				}
			}
		}

		///<summary>The alert of an allergy that is gone opens, and says so. One of each kind has a name in the list, also one that is about nothing any more, as the maintenance leaves it.</summary>
		[TestMethod]
		public void PrescriptionAlert_OfAnAllergyThatIsGone_Opens() {
			List<string> listMessages=WindowRig.Run(() => {
				RxDef rxDef=RxDefs.GetOne(PATIENT_MANY);
				RxAlert rxAlert=RxAlerts.Refresh(PATIENT_MANY).Single(x => x.AllergyDefNum==999);
				using FormRxAlertEdit formRxAlertEdit=new FormRxAlertEdit(rxAlert,rxDef,new OpenPmsDentalBusiness.Api.SetupLists.RxDefEdit(rxDef));
				WindowRig.Call(formRxAlertEdit,"FormRxAlertEdit_Load");
				Assert.AreEqual("(allergy deleted)",WindowRig.Get<System.Windows.Forms.TextBox>(formRxAlertEdit,"textName").Text);
				foreach((RxAlert alert,string name) in new[] { (new RxAlert(),"(nothing chosen)"),(new RxAlert { DiseaseDefNum=999 },"(problem deleted)"),(new RxAlert { MedicationNum=999 },"(medication deleted)") }) {
					Assert.AreEqual(name,FormRxDefEdit.GetAlertName(alert,new List<AllergyDef>()));
				}
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void Reminders_AskForTheNamesOnce() {
			AssertOnce(AskBothWays(patNum => {
				using FormEhrReminders formEhrReminders=new FormEhrReminders { PatCur=Patients.GetPat(patNum) };
				WindowRig.Call(formEhrReminders,"FillGrid");
				return ShowGrid(formEhrReminders,"gridMain");
			},typeof(AllergyDef)),"Allergy = Sample dust","Allergy = Sample dust|Allergy = Sample latex|Allergy = Sample wool|Allergy = (allergy deleted)","AllergyDef 1");
		}

		[TestMethod]
		public void Evaluation_AsksForTheScalesOnce() {
			(string shown,string[] counts)[] arrayAnswers=AskBothWays(num => {
				using FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(Evaluations.GetOne(num));
				WindowRig.Call(formEvaluationEdit,"FormEvaluationEdit_Load");
				Dictionary<long,List<GradingScaleItem>> dictionary=WindowRig.Get<Dictionary<long,List<GradingScaleItem>>>(formEvaluationEdit,"_dictionaryListsGradingScaleItems");
				return ShowGrid(formEvaluationEdit,"gridCriterion")+" "+string.Join(";",dictionary.OrderBy(x => x.Key).Select(x => x.Key+":"+string.Join(",",x.Value.Select(y => y.GradeShowing))));
			},typeof(GradingScale),typeof(GradingScaleItem));
			//every scale at once; the grades of the evaluation's own scale, then those of all its criteria
			AssertOnce(arrayAnswers,"a 901:A,B","a|b|c|d 901:A,B;902:X;903:Y","GradingScale 1","GradingScaleItem 2");
		}

		[TestMethod]
		public void MedicalHistorySheet_AsksForTheAllergiesOnce() {
			AssertOnce(AskBothWays(patNum => {
				Sheet sheet=new Sheet { SheetFields=new[] { "Sample dust","Sample nuts","Sample wool","none" }.SelectMany(x => new[] { "Y","N" }.Select(y => new SheetField { FieldName="allergy:"+x,RadioButtonValue=y,
					FieldType=SheetFieldType.CheckBox,FieldValue="" })).ToList() };
				typeof(SheetFiller).GetMethod("FillFieldsForMedicalHistory",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { sheet,Patients.GetPat(patNum) });
				return string.Join(",",sheet.SheetFields.Where(x => x.FieldValue=="X").Select(x => x.FieldName+x.RadioButtonValue));
			},typeof(AllergyDef)),"allergy:Sample dustY","allergy:Sample dustY,allergy:Sample nutsN,allergy:Sample woolY","AllergyDef 1");
		}

		///<summary>An old allergy or problem whose definition is gone stopped the program after Save in Reconcile, and at a click on its info button.</summary>
		[TestMethod]
		public void ADefinitionThatIsGone_IsNoRulesAndNoError() {
			Patient patient=Patients.GetPat(PATIENT_MANY);
			Assert.AreEqual(0,EhrTriggers.TriggerMatch((AllergyDef)null!,patient).Count);
			Assert.AreEqual(0,EhrTriggers.TriggerMatch((DiseaseDef)null!,patient).Count);
			Assert.AreEqual(0,EhrTriggers.ConvertToKnowledgeRequests(null!).Count);
		}

		[TestMethod]
		public void RoutingSlip_WithALaboratoryThatIsGone_HasNoName() {
			Sheet sheet=new Sheet { SheetFields=new List<SheetField> { new SheetField { FieldName="labName",FieldType=SheetFieldType.OutputText,FieldValue="" } } };
			typeof(SheetFiller).GetMethod("FillFieldsForRoutingSlip",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { sheet,Patients.GetPat(PATIENT_ONE),
				new Appointment { AptNum=977,PatNum=PATIENT_ONE } });
			Assert.AreEqual("",sheet.SheetFields[0].FieldValue);
		}

		///<summary>The rules for the patient's allergies: the names by one question, whatever the number of allergies and rules.</summary>
		[TestMethod]
		public void Rules_AskForTheAllergiesOnce() {
			DataCore.NonQ("INSERT INTO ehrtrigger (Description,AllergyDefNumList,Instructions,Cardinality) VALUES ('Sample rule',' 901 902 903 904 ','Look',2),('Second rule',' 901 903 904 ','Look',2)");
			try {
				(string shown,string[] counts)[] arrayAnswers=AskBothWays(patNum => string.Join(";",EhrTriggers.TriggerMatch(new AllergyDef { AllergyDefNum=901,Description="Sample dust" },Patients.GetPat(patNum))
					.Select(x => string.Join(",",x.TriggerObjects.Select(y => y.Description)))),typeof(AllergyDef));
				StringAssert.Contains(arrayAnswers[1].shown,"Sample latex");
				Assert.AreEqual("AllergyDef 1,AllergyDef 1,AllergyDef 0,AllergyDef 0",string.Join(",",arrayAnswers.Select(x => x.counts.Single())),"Through the API the names come with the rules.");
			}
			finally {
				DataCore.NonQ("DELETE FROM ehrtrigger WHERE AllergyDefNumList<>''");
			}
		}
	}
}
