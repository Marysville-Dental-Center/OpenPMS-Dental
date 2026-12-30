// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md): the small clinical windows. Each question is asked of the database and through the OpenPMS API, while no statement may go to the database: the answers are the same.
// Then the two windows with an answer of their own, Popups and Radiology Orders, as they show it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalReadsTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private AreaKit? _areaKit;

		#region The practice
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
			string today=DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			string yesterday=DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			string tomorrow=DateTime.Today.AddDays(1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			foreach(string command in new[] {
				"INSERT INTO patient (PatNum,LName,FName,MiddleI,Preferred,Guarantor,SuperFamily,PatStatus,AddrNote,FamFinUrgNote) VALUES (901,'Sampleton','Ann','','Annie',901,901,0,'',''),(902,'Sampleton','Ben','Q','',901,901,0,'',''),"
					+"(903,'Example','Cy','','',903,901,0,'',''),(904,'Example','Di','','',903,901,0,'','')",
				"INSERT INTO allergy (AllergyNum,AllergyDefNum,PatNum,Reaction,StatusIsActive) VALUES (901,1,901,'Rash',1),(902,2,901,'Old',0),(903,1,902,'Other patient',1)",
				"INSERT INTO disease (DiseaseNum,PatNum,DiseaseDefNum,PatNote,ProbStatus) VALUES (901,901,1,'Active one',0),(902,901,2,'Resolved one',1),(903,901,3,'Inactive one',2)",
				"INSERT INTO medicationpat (MedicationPatNum,PatNum,MedicationNum,PatNote,MedDescript,DateStop) VALUES (901,901,1,'No end','','0001-01-01'),(902,901,2,'Ends today','','"+today+"'),(903,901,3,'Ended','','"+yesterday
					+"'),(904,901,4,'Ends tomorrow','','"+tomorrow+"')",
				"INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,Sig,Disp,Refills,Notes,RxType) VALUES (901,901,'2026-03-04','Samplicillin','One a day','10','0','',0),(902,901,'2026-03-05','','','','','',1)",
				"INSERT INTO intervention (InterventionNum,PatNum,ProvNum,CodeValue,CodeSystem,Note,DateEntry,CodeSet) VALUES (901,901,1,'C1','CPT','Weight','2026-03-04',"+(int)InterventionCodeSet.AboveNormalWeight
					+"),(902,901,1,'C2','CPT','Tobacco','2026-03-05',"+(int)InterventionCodeSet.TobaccoCessation+")",
				"INSERT INTO encounter (EncounterNum,PatNum,ProvNum,CodeValue,CodeSystem,Note,DateEncounter) VALUES (901,901,1,'E2','CPT','Later','2026-04-05'),(902,901,1,'E1','CPT','Earlier','2026-03-04')",
				"INSERT INTO cpt (CptCode,Description) VALUES ('C1','Name of C1'),('E1','Name of E1')",
				"INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,SigIsTopaz,Signature,Signature2) VALUES (901,901,901,'2026-03-04 10:00:00',7,'Before',0,'',''),(902,901,901,'2026-03-04 11:00:00',8,'Newest',0,'SIGNED','SECOND'),"
					+"(903,902,902,'2026-03-04 10:00:00',7,'Earlier number',0,'',''),(904,902,902,'2026-03-04 10:00:00',7,'Later number',0,'','')",
				"INSERT INTO claimproc (ClaimProcNum,ProcNum,PatNum,ProvNum,Status,FeeBilled) VALUES (901,901,901,1,"+(int)ClaimProcStatus.Received+",50),(902,902,902,1,"+(int)ClaimProcStatus.Estimate+",60)",
				"INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcNum,ProvNum,UnearnedType) VALUES (901,10,901,901,1,0),(902,20,901,901,1,5),(903,30,902,902,1,0)",
				"INSERT INTO vitalsign (VitalsignNum,PatNum,Height,Weight,DateTaken,Documentation,EhrNotPerformedNum,PregDiseaseNum) VALUES (901,901,64.5,150,'2026-02-01','Later',0,0),(902,901,64,149,'2026-01-01','Earlier',901,901),"
					+"(903,902,60,140,'2026-01-01','Other patient',0,0)",
				"INSERT INTO ehrnotperformed (EhrNotPerformedNum,PatNum,ProvNum,CodeValue,CodeSystem,CodeValueReason,CodeSystemReason,Note,DateEntry) VALUES (901,901,1,'N1','CPT','R1','SNOMEDCT','Not now','2026-01-01')",
				"INSERT INTO ehrmeasureevent (EhrMeasureEventNum,DateTEvent,EventType,PatNum,MoreInfo,CodeValueEvent,CodeSystemEvent,CodeValueResult,CodeSystemResult) VALUES (901,'2026-02-03 10:00:00',"
					+(int)EhrMeasureEventType.TobaccoUseAssessed+",901,'Later','','','',''),(902,'2026-01-03 10:00:00',"+(int)EhrMeasureEventType.TobaccoUseAssessed+",901,'Earlier','','','',''),(903,'2026-01-03 10:00:00',"
					+(int)EhrMeasureEventType.CurrentMedsDocumented+",901,'Another kind','','','','')",
				"INSERT INTO familyhealth (FamilyHealthNum,PatNum,Relationship,DiseaseDefNum,PersonName) VALUES (901,901,0,1,'Pat Sampleton')",
				"INSERT INTO popup (PopupNum,PatNum,Description,PopupLevel,DateTimeEntry,IsArchived,PopupNumArchive,DateTimeDisabled) VALUES (901,901,'For Ann',0,'2026-03-04 10:00:00',0,0,'0001-01-01'),"
					+"(902,902,'For the family',1,'2026-03-04 10:00:00',0,0,'0001-01-01'),(903,902,'For Ben',0,'2026-03-04 10:00:00',0,0,'0001-01-01'),(904,903,'For the other family',1,'2026-03-04 10:00:00',0,0,'0001-01-01'),"
					+"(905,904,'For all of them',2,'2026-03-04 10:00:00',0,0,'0001-01-01'),(906,901,'Disabled',0,'2026-03-04 10:00:00',0,0,'2026-03-05 10:00:00'),(907,901,'Deleted',0,'2026-03-04 10:00:00',1,0,'0001-01-01'),"
					+"(908,901,'The text before',0,'2026-03-03 10:00:00',1,901,'0001-01-01')",
				"UPDATE procedurecode SET IsRadiology=1 WHERE ProcCode='D0274'",
				"INSERT INTO appointment (AptNum,PatNum,AptStatus,AptDateTime,ProvNum,Note,ProcDescript,Pattern) VALUES (901,901,1,'"+tomorrow+" 10:00:00',1,'','',''),(902,902,1,'"+today+" 23:00:00',1,'','',''),(903,901,1,'"+yesterday
					+" 10:00:00',1,'','','')",
				"INSERT INTO procedurelog (ProcNum,PatNum,AptNum,CodeNum,ProvNum,ProcStatus,ProcDate) SELECT 901,901,901,CodeNum,1,1,'"+today+"' FROM procedurecode WHERE ProcCode='D0274'",
				"INSERT INTO procedurelog (ProcNum,PatNum,AptNum,CodeNum,ProvNum,ProcStatus,ProcDate) SELECT 902,902,902,CodeNum,1,1,'"+today+"' FROM procedurecode WHERE ProcCode='D0274'",
				"INSERT INTO procedurelog (ProcNum,PatNum,AptNum,CodeNum,ProvNum,ProcStatus,ProcDate) SELECT 903,901,903,CodeNum,1,1,'"+today+"' FROM procedurecode WHERE ProcCode='D0274'",
			}) {
				DataCore.NonQ(command);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_areaKit?.Dispose();
		}
		#endregion The practice

		#region The service's side
		private AreaKit MakeKit() {
			AreaKit areaKit=new AreaKit(ApiArea.Clinical);
			_areaKit=areaKit;
			void Store<T>(List<T> listRows,Func<T,string>? funcGetCode=null) where T:TableBase {
				ApiRowTable apiRowTable=ApiRowTables.Get<T>();
				listRows.ForEach(x => {
					JsonObject jsonObject=ClinicalKit.ToJson(x);
					if(funcGetCode!=null) {
						jsonObject["CodeDescription"]=funcGetCode(x) is string code && code.EndsWith('1') ? "Name of "+code : null;
					}
					areaKit.Rows.AddStored(apiRowTable,jsonObject);
				});
			}
			Store(Crud.AllergyCrud.SelectMany("SELECT * FROM allergy"));
			Store(Crud.DiseaseCrud.SelectMany("SELECT * FROM disease"));
			Store(Crud.MedicationPatCrud.SelectMany("SELECT * FROM medicationpat"));
			Store(Crud.RxPatCrud.SelectMany("SELECT * FROM rxpat"));
			Store(Crud.InterventionCrud.SelectMany("SELECT * FROM intervention"),x => x.CodeValue);
			Store(Crud.EncounterCrud.SelectMany("SELECT * FROM encounter"),x => x.CodeValue);
			Store(Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog"));
			Store(Crud.ProcNoteCrud.SelectMany("SELECT * FROM procnote"));
			Store(Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc"));
			Store(Crud.PaySplitCrud.SelectMany("SELECT * FROM paysplit"));
			Store(Crud.VitalsignCrud.SelectMany("SELECT * FROM vitalsign"));
			Store(Crud.EhrNotPerformedCrud.SelectMany("SELECT * FROM ehrnotperformed"));
			Store(Crud.EhrMeasureEventCrud.SelectMany("SELECT * FROM ehrmeasureevent"));
			Store(Crud.FamilyHealthCrud.SelectMany("SELECT * FROM familyhealth"));
			return areaKit;
		}

		///<summary>By the words of the specification, for Ann (901): her family is 901 and 902, her super family has 903 and 904 too.</summary>
		private static JsonObject MakePopups(bool withArchived) {
			List<Popup> listPopups=Crud.PopupCrud.SelectMany("SELECT * FROM popup WHERE PopupNumArchive=0"+(withArchived ? "" : " AND IsArchived=0"));
			return new JsonObject { ["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(901L) },["PatNum"]=901,["ServerDateTime"]="2026-12-29T10:00:00Z",["Items"]=new JsonArray(listPopups.Select(x => {
				Patient patient=Patients.GetPat(x.PatNum);
				return (JsonNode)new JsonObject { ["PopupNum"]=x.PopupNum,["PatNum"]=x.PatNum,["Description"]=x.Description,["PopupLevel"]=x.PopupLevel.ToString(),["IsArchived"]=x.IsArchived,["PopupNumArchive"]=null,
					["DateTimeEntry"]=PracticeClock.ToApiText(x.DateTimeEntry),["DateTimeDisabled"]=PracticeClock.ToApiText(x.DateTimeDisabled),["UserNum"]=null,["ETag"]="\"1\"",["IsOver"]=x.DateTimeDisabled.Year>1880,
					["IsForPatient"]=new long[] { 901,902,905,906,907 }.Contains(x.PopupNum),["LName"]=patient.LName,["FName"]=patient.FName,["MiddleI"]=patient.MiddleI,["Preferred"]=patient.Preferred };
			}).ToArray()) };
		}

		private static JsonObject MakeOrders() {
			return new JsonObject { ["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(901L) },["ProvNum"]=1,["ServerDateTime"]="2026-12-29T10:00:00Z",["Items"]=new JsonArray(new[] { (902L,902L,902L),(901L,901L,901L) }.Select(x => {
				Patient patient=Patients.GetPat(x.Item2);
				return (JsonNode)new JsonObject { ["ProcNum"]=x.Item1,["PatNum"]=x.Item2,["AptNum"]=x.Item3,["AptDateTime"]=PracticeClock.ToApiText(Appointments.GetOneApt(x.Item3).AptDateTime),
					["CodeNum"]=ProcedureCodes.GetCodeNum("D0274"),["ETag"]="\"1\"",["LName"]=patient.LName,["FName"]=patient.FName,["MiddleI"]=patient.MiddleI,["Preferred"]=patient.Preferred };
			}).ToArray()) };
		}
		#endregion The service's side

		private static string Show<T>(IEnumerable<T> enumerableRows) where T:TableBase {
			return string.Join("\n",enumerableRows.Select(x => ClinicalKit.ToJson(x).ToJsonString()));
		}

		private static readonly (string name,int count,Func<string> func)[] _arrayQuestions=new (string,int,Func<string>)[] {
			("allergies",2,() => Show(Allergies.Refresh(901))),
			("allergies, active",1,() => Show(Allergies.GetAll(901,showInactive:false))),
			("allergies, inactive too",2,() => Show(Allergies.GetAll(901,showInactive:true))),
			("problems",3,() => Show(Diseases.Refresh(901))),
			("problems, active",1,() => Show(Diseases.Refresh(901,showActiveOnly:true))),
			("problems, active and resolved",2,() => Show(Diseases.GetPatientDiseases(901,includeInactive:false))),
			("problems, inactive too",3,() => Show(Diseases.GetPatientDiseases(901,includeInactive:true))),
			("medications",4,() => Show(MedicationPats.Refresh(901,includeDiscontinued:true))),
			("medications taken now",3,() => Show(MedicationPats.Refresh(901,includeDiscontinued:false))),
			("medications to reconcile",2,() => Show(MedicationPats.GetMedPatsForReconcile(901))),
			("prescriptions",1,() => Show(RxPats.GetAllForPat(901))),
			("interventions",2,() => Show(Interventions.Refresh(901))),
			("interventions, tobacco",1,() => Show(Interventions.Refresh(901,InterventionCodeSet.TobaccoCessation))),
			("encounters",2,() => Show(Encounters.Refresh(901))),
			("interventions with the names of their codes",2,() => string.Join("\n",CodedRows.GetInterventions(901).Select(x => x.Row.InterventionNum+" "+(x.Name??"no name")))),
			("encounters with the names of their codes",2,() => string.Join("\n",CodedRows.GetEncounters(901).Select(x => x.Row.EncounterNum+" "+(x.Name??"no name")))),
			("procedures by number",2,() => Show(Procedures.GetManyProc(new List<long> { 901,902 },includeNote:false).OrderBy(x => x.ProcNum))),
			("what the claims have of procedures",2,() => Show(ClaimProcs.RefreshForProcs(new List<long> { 901,902 }))),
			("payments to a procedure",2,() => Show(PaySplits.GetPaySplitsFromProcs(new List<long> { 901 }))),
			("payments to a procedure, unearned",1,() => Show(PaySplits.GetPaySplitsFromProcs(new List<long> { 901 },onlyUnearned:true))),
			("vital signs, by day",2,() => Show(Vitalsigns.Refresh(901))),
			("one exam",1,() => Show(new List<Vitalsign> { Vitalsigns.GetOne(902) })),
			("the exam of a reason why not",1,() => Show(new List<Vitalsign> { Vitalsigns.GetFromEhrNotPerformedNum(901) })),
			("the exams of a pregnancy",1,() => Show(Vitalsigns.GetListFromPregDiseaseNum(901))),
			("one reason why not",1,() => Show(new List<EhrNotPerformed> { EhrNotPerformeds.GetOne(901) })),
			("one problem",1,() => Show(new List<Disease> { Diseases.GetOne(901) })),
			("one prescription",1,() => Show(new List<RxPat> { RxPats.GetRx(901) })),
			("assessments of tobacco use, by time",2,() => Show(EhrMeasureEvents.RefreshByType(901,EhrMeasureEventType.TobaccoUseAssessed))),
			("family health",1,() => Show(FamilyHealths.GetFamilyHealthForPat(901))),
		};

		[TestMethod]
		public void EveryQuestion_TheSameAnswer_FromTheDatabaseAndThroughTheApi() {
			string[] arrayExpected=_arrayQuestions.Select(x => x.func()).ToArray();
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			using(DatabaseGuard.On()) {
				for(int i=0;i<_arrayQuestions.Length;i++) {
					areaKit.TakeRequests();
					Assert.AreEqual(arrayExpected[i],_arrayQuestions[i].func(),_arrayQuestions[i].name);
					Assert.AreEqual(_arrayQuestions[i].count,arrayExpected[i].Split('\n').Length,_arrayQuestions[i].name);
					Assert.AreEqual(1,areaKit.TakeRequests().Count,_arrayQuestions[i].name);
				}
			}
		}

		///<summary>Reconcile Allergies names the practice's definition that a received allergy is taken for by its UNII alone: by the same rule when the list is saved through the API, which has the UNII too.</summary>
		[TestMethod]
		public void AnAllergyKnownByItsUnii_IsFoundBothWays() {
			DataCore.NonQ("INSERT INTO allergydef (Description,IsHidden,SnomedType,MedicationNum,UniiCode) VALUES ('Example peanut',0,0,0,'TESTUNII09')");
			AllergyDef allergyDefNew=new AllergyDef { Description="Example groundnut",UniiCode="TESTUNII09",IsNew=true };
			string Find() => AllergyDefs.GetOtherNameByUnii(allergyDefNew,new List<AllergyDef>(),new List<AllergyDef>(),AllergyDefs.GetAll(includeHidden:true))?.Description??"";
			try {
				Assert.IsFalse(ClinicalCalls.IsOn());
				Assert.AreEqual("Example peanut",Find());
				MakeKit();
				Assert.IsTrue(ClinicalCalls.IsOn());
				Assert.AreEqual("Example peanut",Find());
			}
			finally {
				DataCore.NonQ("DELETE FROM allergydef WHERE UniiCode='TESTUNII09'");
			}
		}

		///<summary>Each with its newest note, of two in one second the later number, and both signatures: by two calls, however many procedures.</summary>
		[TestMethod]
		public void ProceduresWithTheirNotes_AreTheSame_BothWays() {
			string GetNotes() => string.Join("\n",Procedures.GetManyProc(new List<long> { 901,902,903 },includeNote:true).OrderBy(x => x.ProcNum)
				.Select(x => x.ProcNum+" "+x.Note+" "+x.UserNum+" "+x.Signature+" "+x.Signature2));
			string expected=GetNotes();
			StringAssert.StartsWith(expected,"901 Newest 8 SIGNED SECOND\n902 Later number 7");
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			areaKit.TakeRequests();
			using(DatabaseGuard.On()) {
				Assert.AreEqual(expected,GetNotes());
			}
			Assert.AreEqual(2,areaKit.TakeRequests().Count);
		}

		private static string GetText(GridOD gridOD) {
			return string.Join("\n",gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text))));
		}

		///<summary>The window Popups, with and without the deleted ones: the same rows in the same order, by one call.</summary>
		[TestMethod]
		public void Popups_LooksTheSame_BothWays() {
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				foreach(bool isApi in new[] { false,true }) {
					Patient patient=isApi ? new Patient { PatNum=901 } : Patients.GetPat(901);
					AreaKit? areaKit=null;
					if(isApi) {
						areaKit=MakeKit();
						Dictionary<string,JsonObject> dictAnswers=new Dictionary<string,JsonObject> { ["false"]=MakePopups(false),["true"]=MakePopups(true) };
						areaKit.Api.Serve(ApiOperations.ListFamilyPopups,call => dictAnswers[areaKit.Server.GetRequests().Last().PathAndQuery.Contains("WithArchived=true") ? "true" : "false"].DeepClone());
						areaKit.TakeRequests();
						ApiRouting.FuncIsReadRoutedOverride=x => true;
					}
					using(isApi ? DatabaseGuard.On() : null) {
						using FormPopupsForFam formPopupsForFam=new FormPopupsForFam(new List<PopupEvent>()) { PatientCur=patient };
						WindowRig.Call(formPopupsForFam,"FormPopupsForFam_Load");
						arrayTexts[isApi ? 1 : 0].Add(GetText(WindowRig.Get<GridOD>(formPopupsForFam,"gridMain")));
						Assert.IsTrue(areaKit==null || areaKit.TakeRequests().Count==1);
						WindowRig.Get<OpenPmsDental.UI.CheckBox>(formPopupsForFam,"checkDeleted").Checked=true;
						WindowRig.Call(formPopupsForFam,"checkDeleted_CheckedChanged");
						arrayTexts[isApi ? 1 : 0].Add(GetText(WindowRig.Get<GridOD>(formPopupsForFam,"gridMain")));
					}
				}
			});
			CollectionAssert.AreEqual(arrayTexts[0],arrayTexts[1]);
			StringAssert.StartsWith(arrayTexts[0][0],"Example, Di | ","The super family's comes first.");
			StringAssert.Contains(arrayTexts[0][0],"Sampleton, 'Annie' Ann | ");
			Assert.IsFalse(arrayTexts[0][0].Contains("Deleted",StringComparison.Ordinal));
			StringAssert.Contains(arrayTexts[0][1],"Deleted");
			Assert.IsFalse(arrayTexts[0][1].Contains("The text before",StringComparison.Ordinal));
		}

		[TestMethod]
		public void RadiologyOrders_LooksTheSame_BothWays() {
			List<string> listTexts=new List<string>();
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				foreach(bool isApi in new[] { false,true }) {
					AreaKit? areaKit=null;
					if(isApi) {
						areaKit=MakeKit();
						JsonObject jsonObject=MakeOrders();
						areaKit.Api.Serve(ApiOperations.ListRadiologyOrders,call => jsonObject.DeepClone());
						areaKit.TakeRequests();
						ApiRouting.FuncIsReadRoutedOverride=x => true;
					}
					using(isApi ? DatabaseGuard.On() : null) {
						using FormRadOrderList formRadOrderList=new FormRadOrderList(new Userod { UserNum=7,ProvNum=1 });
						WindowRig.Call(formRadOrderList,"FormProcRadLists_Load");
						listTexts.Add(GetText(WindowRig.Get<GridOD>(formRadOrderList,"gridMain")));
					}
					Assert.IsTrue(areaKit==null || areaKit.TakeRequests().SequenceEqual(new[] { "GET /procedurelogs/RadiologyOrders" }));
				}
			});
			Assert.AreEqual(listTexts[0],listTexts[1]);
			string[] arrayRows=listTexts[0].Split('\n');
			Assert.AreEqual(2,arrayRows.Length,"Not that of yesterday.");
			StringAssert.Contains(arrayRows[0],"Sampleton, Ben Q | D0274");
			StringAssert.Contains(arrayRows[1],"Sampleton, 'Annie' Ann | D0274");
		}
	}
}
