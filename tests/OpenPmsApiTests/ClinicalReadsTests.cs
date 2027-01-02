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
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalReadsTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private AreaKit? _areaKit;
		///<summary>Two members of listProcedures that the service does not answer yet.</summary>
		private bool _isAnsweringWhatKeepsProvider;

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
		private static HashSet<long> GetNums(string command) {
			return DataCore.GetTable(command).Rows.Cast<DataRow>().Select(x => PIn.Long(x[0].ToString())).ToHashSet();
		}

		private AreaKit MakeKit() {
			AreaKit areaKit=new AreaKit(ApiArea.Clinical);
			_areaKit=areaKit;
			void Store<T>(List<T> listRows,Func<T,string>? funcGetCode=null,Action<T,JsonObject>? actionAdd=null) where T:TableBase {
				ApiRowTable apiRowTable=ApiRowTables.Get<T>();
				listRows.ForEach(x => {
					JsonObject jsonObject=ClinicalKit.ToJson(x);
					if(funcGetCode!=null) {
						jsonObject["CodeDescription"]=funcGetCode(x) is string code && code.EndsWith('1') ? "Name of "+code : null;
					}
					actionAdd?.Invoke(x,jsonObject);
					areaKit.Rows.AddStored(apiRowTable,jsonObject);
				});
			}
			Store(Crud.PatientCrud.SelectMany("SELECT * FROM patient"));
			Store(Crud.PopupCrud.SelectMany("SELECT * FROM popup"));
			Store(Crud.AppointmentCrud.SelectMany("SELECT * FROM appointment"));
			Store(Crud.AllergyCrud.SelectMany("SELECT * FROM allergy"));
			Store(Crud.DiseaseCrud.SelectMany("SELECT * FROM disease"));
			Store(Crud.MedicationPatCrud.SelectMany("SELECT * FROM medicationpat"));
			Store(Crud.RxPatCrud.SelectMany("SELECT * FROM rxpat"));
			Store(Crud.InterventionCrud.SelectMany("SELECT * FROM intervention"),x => x.CodeValue);
			Store(Crud.EncounterCrud.SelectMany("SELECT * FROM encounter"),x => x.CodeValue);
			HashSet<long> hashSetMarked=GetNums("SELECT ProcNum FROM proclingualclassv");
			HashSet<long> hashSetPaid=GetNums("SELECT ProcNum FROM paysplit");
			HashSet<long> hashSetReceived=GetNums("SELECT ProcNum FROM claimproc WHERE Status IN("+(int)ClaimProcStatus.Received+","+(int)ClaimProcStatus.Supplemental+","+(int)ClaimProcStatus.CapClaim+")");
			Store(Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog"),actionAdd:(x,jsonObject) => {
				jsonObject["IsLingualClassV"]=hashSetMarked.Contains(x.ProcNum);
				if(_isAnsweringWhatKeepsProvider) {
					jsonObject["HasPaySplits"]=hashSetPaid.Contains(x.ProcNum);
					jsonObject["HasReceivedClaimProc"]=hashSetReceived.Contains(x.ProcNum);
				}
			});
			Store(Crud.ToothInitialCrud.SelectMany("SELECT * FROM toothinitial"));
			Store(Crud.FormPatCrud.SelectMany("SELECT * FROM formpat"));
			Store(Crud.QuestionCrud.SelectMany("SELECT * FROM question"));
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
			("the newest note of a procedure",1,() => Show(new List<ProcNote> { ProcNotes.GetNewestForProc(902) })),
			("what the claims have of procedures",2,() => Show(ClaimProcs.RefreshForProcs(new List<long> { 901,902 }))),
			("what the claims have of one procedure",1,() => Show(ClaimProcs.RefreshForProc(901))),
			("payments to a procedure",2,() => Show(PaySplits.GetPaySplitsFromProcs(new List<long> { 901 }))),
			("payments to a procedure, unearned",1,() => Show(PaySplits.GetPaySplitsFromProcs(new List<long> { 901 },onlyUnearned:true))),
			("vital signs, by day",2,() => Show(Vitalsigns.Refresh(901))),
			("the newest exam with height and weight",1,() => Show(new List<Vitalsign> { Vitalsigns.GetOneWithValidHeightAndWeight(901) })),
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

		///<summary>What the EHR window asks for its summary of a patient (READS-EHR, part 8): the edges of its days, a controlled prescription, a deleted procedure's note, and of two events of a kind the newer.</summary>
		[TestMethod]
		public void WhatTheEhrWindowAsks_IsTheSame_BothWays() {
			int year=DateTime.Today.Year;
			string[] arrayTables=new[] { "patient","rxpat","procedurelog","procnote","ehrmeasureevent" };
			string InsertProc(int procNum,string day,int isCpoe,ProcStat procStat) => "INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ProvNum,ProcStatus,ProcDate,DateEntryC,IsCpoe) SELECT "+procNum+",950,CodeNum,1,"+(int)procStat+",'"+day
				+"','"+day+"',"+isCpoe+" FROM procedurecode WHERE ProcCode='D0274'";
			string kind=((int)EhrMeasureEventType.DrugDrugInteractChecking)+"";
			try {
				foreach(string command in new[] {
					"INSERT INTO patient (PatNum,LName,FName,MiddleI,Preferred,Guarantor,PatStatus,AddrNote,FamFinUrgNote) VALUES (950,'Example','Eve','','',950,0,'','')",
					"INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,Sig,Disp,Refills,Notes,RxType,IsControlled) VALUES (950,950,'2026-03-01','First day','','','','',0,0),(951,950,'2026-03-31','Last day','','','','',0,0),"
						+"(952,950,'2026-04-01','After','','','','',0,0),(953,950,'2026-03-05','Controlled','','','','',0,1),(954,950,'2026-03-05','Another type','','','','',1,0)",
					InsertProc(950,year+"-01-01",1,ProcStat.C),InsertProc(951,year+"-12-31",1,ProcStat.TP),InsertProc(952,(year-1)+"-12-31",1,ProcStat.C),InsertProc(953,year+"-01-01",0,ProcStat.C),InsertProc(954,year+"-01-01",1,ProcStat.D),
					"INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,SigIsTopaz,Signature,Signature2) VALUES (950,950,950,'2026-03-04 10:00:00',7,'Newest of one that is left',0,'SIGNED',''),"
						+"(951,950,950,'2026-03-03 10:00:00',7,'Earlier',0,'',''),(952,950,954,'2026-03-05 10:00:00',7,'Of a deleted one',0,'',''),(953,950,951,'2026-03-07 10:00:00',7,'After the last day',0,'','')",
					"INSERT INTO ehrmeasureevent (EhrMeasureEventNum,DateTEvent,EventType,PatNum,MoreInfo,CodeValueEvent,CodeSystemEvent,CodeValueResult,CodeSystemResult) VALUES (950,'"+year+"-01-01 00:00:00',"+kind+",0,'First','','','',''),"
						+"(951,'"+year+"-12-31 00:00:00',"+kind+",0,'Last','','','',''),(952,'"+year+"-12-31 10:00:00',"+kind+",0,'Newest','','','',''),(953,'"+(year-1)+"-12-31 23:59:59',"+kind+",0,'Before','','','',''),(954,'"+year+"-02-01 08:00:00',"
						+(int)EhrMeasureEventType.PatientList+",0,'Another kind','','','','')",
				}) {
					DataCore.NonQ(command);
				}
				string ShowMeasures(EhrMeasureStage ehrMeasureStage) => string.Join("\n",EhrMeasures.GetMeasuresToCalc(ehrMeasureStage).Select(x => x.MeasureType+" "+x.Numerator+" "+x.Denominator));
				(DateTime dateStart,DateTime dateEnd)=(new DateTime(year,1,1),new DateTime(year,12,31));
				//The number of rows, and of questions to the API.
				(string name,int count,int requests,Func<string> func)[] arrayQuestions=new (string,int,int,Func<string>)[] {
					("prescriptions",2,1,() => Show(RxPats.GetPermissableForDateRange(950,new DateTime(2026,3,1),new DateTime(2026,3,31)))),
					("radiology ordered through CPOE",2,1,() => Show(Procedures.GetProcsRadiologyCpoeForPat(950).OrderBy(x => x.ProcNum))),
					("the newest note",1,2,() => Show(new[] { ProcNotes.GetProcNotesForPat(950,new DateTime(2026,3,1),new DateTime(2026,3,6)) })),
					("events of a kind, both days whole",3,1,() => Show(EhrMeasureEvents.GetAllByTypeFromDB(dateStart,dateEnd,EhrMeasureEventType.DrugDrugInteractChecking,isAll:false))),
					("events of every kind",4,1,() => Show(EhrMeasureEvents.GetAllByTypeFromDB(dateStart,dateEnd,default,isAll:true).FindAll(x => x.EhrMeasureEventNum>=950))),
					("the newest of a kind",1,1,() => EhrMeasureEvents.GetLatestInfoByType(EhrMeasureEventType.DrugDrugInteractChecking)),
					("the measures of Stage 2",EhrMeasures.GetStageMeasureTypes(EhrMeasureStage.Stage2).Count,0,() => ShowMeasures(EhrMeasureStage.Stage2)),
					("the measures of Modified Stage 2",EhrMeasures.GetStageMeasureTypes(EhrMeasureStage.ModifiedStage2).Count,0,() => ShowMeasures(EhrMeasureStage.ModifiedStage2)),
				};
				string[] arrayExpected=arrayQuestions.Select(x => x.func()).ToArray();
				StringAssert.Contains(arrayExpected[2],"Newest of one that is left");
				Assert.AreEqual("Newest",arrayExpected[5]);
				AreaKit areaKit=MakeKit();
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				using(DatabaseGuard.On()) {
					for(int i=0;i<arrayQuestions.Length;i++) {
						areaKit.TakeRequests();
						Assert.AreEqual(arrayExpected[i],arrayQuestions[i].func(),arrayQuestions[i].name);
						Assert.AreEqual(arrayQuestions[i].count,arrayExpected[i].Split('\n').Length,arrayQuestions[i].name);
						Assert.AreEqual(arrayQuestions[i].requests,areaKit.TakeRequests().Count,arrayQuestions[i].name);
					}
				}
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				foreach(string table in arrayTables) {
					DataCore.NonQ("DELETE FROM "+table+" WHERE PatNum=950"+(table=="ehrmeasureevent" ? " OR EhrMeasureEventNum BETWEEN 950 AND 954" : ""));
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

		///<summary>A tooth will be missing when it is marked so, or when its extraction is planned or done; not by an inactive plan. A lingual Class V is shown by its mark.</summary>
		[TestMethod]
		public void TeethThatWillBeMissing_AndLingualClassV_AreTheSame_BothWays() {
			string[] arrayDeletes={ "DELETE FROM toothinitial WHERE PatNum=903","DELETE FROM procedurelog WHERE PatNum=903","DELETE FROM proclingualclassv" };
			string Get() => string.Join(",",new[] { "3","14","15","16","19","" }.Select(x => Procedures.WillBeMissing(x,903) ? "missing" : "there"))
				+" "+string.Join(",",ProcLingualClassVs.GetProcNumsForProcs(new List<long> { 921,924,925,0 }))
				+" "+string.Join(",",Procedures.GetCanadianLabFees(924).Concat(Procedures.GetCanadianLabFees(new List<long> { 921,924 })).Select(x => x.ProcNum))+" "+Procedures.GetCanadianLabFees(921).Count;
			try {
				foreach(string command in new[] {
					"UPDATE procedurecode SET PaintType="+(int)ToothPaintingType.Extraction+" WHERE ProcCode='D7140'",
					"INSERT INTO toothinitial (PatNum,ToothNum,InitialType) VALUES (903,'3',"+(int)ToothInitialType.Missing+"),(903,'19',"+(int)ToothInitialType.Hidden+")",
					"INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ToothNum,ProcStatus) SELECT 921,903,CodeNum,'14',"+(int)ProcStat.TP+" FROM procedurecode WHERE ProcCode='D7140'",
					"INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ToothNum,ProcStatus) SELECT 922,903,CodeNum,'15',"+(int)ProcStat.TPi+" FROM procedurecode WHERE ProcCode='D7140'",
					"INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ToothNum,ProcStatus) SELECT 923,903,CodeNum,'16',"+(int)ProcStat.D+" FROM procedurecode WHERE ProcCode='D7140'",
					"INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ToothNum,Surf,ProcStatus) SELECT 924,903,CodeNum,'19','L',"+(int)ProcStat.C+" FROM procedurecode WHERE ProcCode='D0274'",
					"INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ToothNum,Surf,ProcStatus) SELECT 925,903,CodeNum,'19','L',"+(int)ProcStat.C+" FROM procedurecode WHERE ProcCode='D0274'",
					"INSERT INTO proclingualclassv (ProcNum) VALUES (924)",
				}) {
					DataCore.NonQ(command);
				}
				Cache.Refresh(InvalidType.ProcCodes);
				DataCore.NonQ("UPDATE procedurelog SET ProcNumLab=924 WHERE ProcNum IN(923,925)");//923 is deleted
				string expected=Get();
				Assert.AreEqual("missing,missing,there,there,there,there 924 925,925 0",expected);
				MakeKit();
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				using(DatabaseGuard.On()) {
					Assert.AreEqual(expected,Get());
				}
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				foreach(string command in arrayDeletes) {
					DataCore.NonQ(command);
				}
			}
		}

		[TestMethod]
		public void AQuestionnaire_HasItsOwnQuestionsInOrder_BothWays() {
			DataCore.NonQ("INSERT INTO formpat (FormPatNum,PatNum,FormDateTime) VALUES (901,901,'2026-03-04 10:00:00'),(902,901,'2026-03-05 10:00:00')");
			DataCore.NonQ("INSERT INTO question (QuestionNum,PatNum,ItemOrder,Description,Answer,FormPatNum) VALUES (901,901,2,'Second?','No',901),(902,901,1,'First?','Yes',901),(903,901,1,'Of the other','',902)");
			string Get() => string.Join(" | ",FormPats.GetOne(901).QuestionList.Select(x => x.Description+x.Answer))+" "+FormPats.GetOne(901).FormDateTime.ToString("s",CultureInfo.InvariantCulture)
				+(FormPats.GetOne(999)==null ? " none" : "");
			try {
				Assert.AreEqual("First?Yes | Second?No 2026-03-04T10:00:00 none",Get());
				MakeKit();
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				using(DatabaseGuard.On()) {
					Assert.AreEqual("First?Yes | Second?No 2026-03-04T10:00:00 none",Get());
				}
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				DataCore.NonQ("DELETE FROM formpat");
				DataCore.NonQ("DELETE FROM question");
			}
		}

		///<summary>The provider of a completed procedure stays when insurance or the patient paid for it. While the service does not say so, nobody takes that for "no".</summary>
		[TestMethod]
		public void WhatKeepsTheProvider_ComesWithTheProcedures_AndIsNeverGuessed() {
			_isAnsweringWhatKeepsProvider=true;
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			areaKit.TakeRequests();
			using(DatabaseGuard.On()) {
				Assert.AreEqual((true,true),ProcedureReads.GetWhatKeepsProvider(new List<long> { 901,903 }));
				Assert.AreEqual((false,true),ProcedureReads.GetWhatKeepsProvider(new List<long> { 902 }));
				Assert.AreEqual((false,false),ProcedureReads.GetWhatKeepsProvider(new List<long> { 903 }));
			}
			Assert.AreEqual(3,areaKit.TakeRequests().Count);
			areaKit.Dispose();
			_isAnsweringWhatKeepsProvider=false;
			MakeKit();
			Assert.ThrowsExactly<ApiException>(() => ProcedureReads.GetWhatKeepsProvider(new List<long> { 903 }));
		}

		///<summary>For a received record: the whole name and the birthday, whatever the capitals, the accents and the kind of apostrophe. An archived patient is nobody's match, a deceased one is.</summary>
		[TestMethod]
		public void ThePatientOfAName_IsTheSame_BothWays_AndTheNameIsInNoAddress() {
			(string lName,string fName,string preferred,PatientStatus patStatus)[] arrayPatients={ ("O'Sample","Ann","",PatientStatus.Patient),("O\u2019SAMPLE","\u00C1nn","",PatientStatus.Deceased),("O'Sampleton","Ann","",PatientStatus.Patient),
				("O'Sample","Ann","",PatientStatus.Archived),("O'Sample","Annabel","Ann",PatientStatus.Patient) };
			for(int i=0;i<arrayPatients.Length;i++) {
				DataCore.NonQ("INSERT INTO patient (PatNum,LName,FName,Preferred,PatStatus,Birthdate,ClinicNum,Guarantor,AddrNote,FamFinUrgNote) VALUES ("+(931+i)+",'"+POut.String(arrayPatients[i].lName)+"','"+POut.String(arrayPatients[i].fName)+"','"
					+arrayPatients[i].preferred+"',"+(int)arrayPatients[i].patStatus+",'1980-02-03',"+(i==1 ? 2 : 0)+","+(931+i)+",'','')");
			}
			DateTime birthdate=new DateTime(1980,2,3);
			string Get() => string.Join(" | ",new[] { Patients.GetListPatNumsByNameAndBirthday("o\u2019sample","ann",birthdate),Patients.GetListPatNumsByNameAndBirthday("O'Sample","Ann",birthdate,isPreferredMatch:true),
				Patients.GetListPatNumsByNameAndBirthday("O'Sample","nna",birthdate,isExactMatch:false),Patients.GetListPatNumsByNameAndBirthday("O'Sample","Ann",birthdate,clinicNum:2),
				Patients.GetListPatNumsByNameAndBirthday("O'Sample","Ann",birthdate.AddDays(1)),Patients.GetListPatNumsByNameAndBirthday("O_S%","Ann",birthdate) }.Select(x => string.Join(",",x.Order())));
			try {
				const string EXPECTED="931,932 | 931,932,935 | 935 | 932 |  | ";
				Assert.AreEqual(EXPECTED,Get());
				AreaKit areaKit=MakeKit();
				List<Patient> listPatients=Crud.PatientCrud.SelectMany("SELECT * FROM patient WHERE PatNum BETWEEN 931 AND 935 ORDER BY PatNum");
				//As the search of the window: names by their start, an escaped sign by itself, the first name or the preferred one.
				static bool IsStart(string? start,string name) => start==null || DatabaseText.StartsWith(name,start.Replace("\\_","_").Replace("\\%","%"));
				areaKit.Api.Serve(ApiOperations.SearchPatients,call => new JsonObject { ["Items"]=new JsonArray(listPatients.FindAll(x => IsStart((string?)call.Body["LName"],x.LName)
						&& (IsStart((string?)call.Body["FName"],x.FName) || IsStart((string?)call.Body["FName"],x.Preferred)) && (string?)call.Body["Birthdate"]==x.Birthdate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))
					.Select(x => (JsonNode)new JsonObject { ["PatNum"]=x.PatNum,["LName"]=x.LName,["FName"]=x.FName,["Preferred"]=x.Preferred,["PatStatus"]=x.PatStatus.ToString(),["ClinicNum"]=x.ClinicNum,["Guarantor"]=x.PatNum }).ToArray()),
					["HasMore"]=false,["ServerDateTime"]="2026-03-04T10:00:00-08:00" });
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				areaKit.TakeRequests();
				using(DatabaseGuard.On()) {
					Assert.AreEqual(EXPECTED,Get());
				}
				CollectionAssert.AreEqual(Enumerable.Repeat("POST /patients/Search",6).ToList(),areaKit.TakeRequests());
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				DataCore.NonQ("DELETE FROM patient WHERE PatNum BETWEEN 931 AND 935");
			}
		}

		///<summary>For Add Family's question whether a patient may be there already: the whole last and first name, whatever the capitals, in every status but deleted, and not by the preferred name.</summary>
		[TestMethod]
		public void WhoHasTheSameName_IsTheSame_BothWays() {
			(string lName,string fName,string preferred,PatientStatus patStatus,string birthdate)[] arrayPatients={ ("O'Sample","Ann","",PatientStatus.Patient,"1980-02-03"),("O'SAMPLE","ann","",PatientStatus.Archived,"0001-01-01"),
				("O'Sampleton","Ann","",PatientStatus.Patient,"1980-02-03"),("O'Sample","Ann","",PatientStatus.Deleted,"1980-02-03"),("O'Sample","Annabel","Ann",PatientStatus.Patient,"1980-02-03") };
			for(int i=0;i<arrayPatients.Length;i++) {
				DataCore.NonQ("INSERT INTO patient (PatNum,LName,FName,Preferred,PatStatus,Birthdate,Guarantor,AddrNote,FamFinUrgNote) VALUES ("+(931+i)+",'"+POut.String(arrayPatients[i].lName)+"','"+arrayPatients[i].fName+"','"
					+arrayPatients[i].preferred+"',"+(int)arrayPatients[i].patStatus+",'"+arrayPatients[i].birthdate+"',"+(931+i)+",'','')");
			}
			string Get() => string.Join(" | ",new[] { Patients.GetListByName("o'sample","Ann",0),Patients.GetListByName("O'Sample","Ann",931),Patients.GetListByName("O'Sample","Bea",0) }
				.Select(x => string.Join(",",x.OrderBy(y => y.PatNum).Select(y => y.PatNum+" "+y.PatStatus+" "+y.Birthdate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)))));
			try {
				const string EXPECTED="931 Patient 1980-02-03,932 Archived 0001-01-01 | 932 Archived 0001-01-01 | ";
				Assert.AreEqual(EXPECTED,Get());
				AreaKit areaKit=MakeKit();
				List<Patient> listPatients=Crud.PatientCrud.SelectMany("SELECT * FROM patient WHERE PatNum BETWEEN 931 AND 935 AND PatStatus!="+(int)PatientStatus.Deleted+" ORDER BY PatNum");
				static bool IsStart(string? start,string name) => start==null || DatabaseText.StartsWith(name,start);
				areaKit.Api.Serve(ApiOperations.SearchPatients,call => new JsonObject { ["Items"]=new JsonArray(listPatients.FindAll(x => IsStart((string?)call.Body["LName"],x.LName)
						&& (IsStart((string?)call.Body["FName"],x.FName) || IsStart((string?)call.Body["FName"],x.Preferred)))
					.Select(x => (JsonNode)new JsonObject { ["PatNum"]=x.PatNum,["LName"]=x.LName,["FName"]=x.FName,["Preferred"]=x.Preferred,["PatStatus"]=x.PatStatus.ToString(),
						["Birthdate"]=x.Birthdate.Year<1880 ? null : x.Birthdate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),["ClinicNum"]=x.ClinicNum,["Guarantor"]=x.PatNum }).ToArray()),
					["HasMore"]=false,["ServerDateTime"]="2026-03-04T10:00:00-08:00" });
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				areaKit.TakeRequests();
				using(DatabaseGuard.On()) {
					Assert.AreEqual(EXPECTED,Get());
				}
				CollectionAssert.AreEqual(Enumerable.Repeat("POST /patients/Search",3).ToList(),areaKit.TakeRequests());
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				DataCore.NonQ("DELETE FROM patient WHERE PatNum BETWEEN 931 AND 935");
			}
		}

		///<summary>Each race with its name, and which of them is an ethnicity. While the service does not name them, that is not taken for no race.</summary>
		[TestMethod]
		public void RacesOfAPatient_AreTheSame_BothWays_AndAMissingNameIsRefused() {
			DataCore.NonQ("INSERT INTO cdcrec (CdcrecCode,HeirarchicalCode,Description) VALUES ('T-1','R9.01','Sample race'),('T-2','E9','Sample ethnicity')");
			DataCore.NonQ("INSERT INTO patientrace (PatientRaceNum,PatNum,CdcrecCode) VALUES (901,901,'T-1'),(902,901,'T-2'),(903,901,'"+PatientRace.DECLINE_SPECIFY_ETHNICITY_CODE+"'),(904,902,'T-1'),(905,901,'"+PatientRace.DECLINE_SPECIFY_RACE_CODE+"'),(906,901,'"+PatientRace.MULTI_RACE_CODE+"')");
			string Get() => string.Join(" | ",PatientRaces.GetForPatient(901).OrderBy(x => x.PatientRaceNum).Select(x => x.PatientRaceNum+" "+x.PatNum+" "+x.CdcrecCode+" "+x.Description+" "+x.IsEthnicity+" "+x.HeirarchicalCode));
			try {
				string expected=Get();
				StringAssert.StartsWith(expected,"901 901 T-1 Sample race False R9.01 | 902 901 T-2 Sample ethnicity True E9 | 903 901 ");
				AreaKit areaKit=MakeKit();
				bool isNamed=true;
				areaKit.Api.Serve(ApiOperations.ListPatientRaces,call => {
					JsonObject MakeRace(long patientRaceNum,string code,string name,string heirarchicalCode) {
						JsonObject jsonObject=new JsonObject { ["PatientRaceNum"]=patientRaceNum,["PatNum"]=long.Parse(call.Query["PatNum"]),["CdcrecCode"]=code };
						if(isNamed) {
							jsonObject["Description"]=name;
							jsonObject["HeirarchicalCode"]=heirarchicalCode;
							jsonObject["IsEthnicity"]=heirarchicalCode.StartsWith('E') || code==PatientRace.DECLINE_SPECIFY_ETHNICITY_CODE;
						}
						return jsonObject;
					}
					return new JsonObject { ["Items"]=new JsonArray(MakeRace(901,"T-1","Sample race","R9.01"),MakeRace(902,"T-2","Sample ethnicity","E9"),MakeRace(903,PatientRace.DECLINE_SPECIFY_ETHNICITY_CODE,"",""),
						MakeRace(905,PatientRace.DECLINE_SPECIFY_RACE_CODE,"",""),MakeRace(906,PatientRace.MULTI_RACE_CODE,"","")),["Next"]=null,
						["ServerDateTime"]="2026-03-04T10:00:00-08:00" };
				});
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				using(DatabaseGuard.On()) {
					Assert.AreEqual(expected,Get());
					isNamed=false;
					Assert.ThrowsExactly<ApiException>(() => Get());
				}
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				DataCore.NonQ("DELETE FROM patientrace");
				DataCore.NonQ("DELETE FROM cdcrec WHERE CdcrecCode IN('T-1','T-2')");
			}
		}

		///<summary>What was charted at a visit, with the group notes that belong to it: one of the other appointment of the day, and one with a procedure of another day. A deleted procedure counts for nothing.</summary>
		[TestMethod]
		public void VisitChart_IsTheSame_BothWays_InFiveQuestions() {
			string today=DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			string yesterday=DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			string[] arrayDeletes={ "DELETE FROM appointment WHERE PatNum=904","DELETE FROM procedurelog WHERE PatNum=904","DELETE FROM procnote WHERE PatNum=904","DELETE FROM procgroupitem WHERE ProcGroupItemNum BETWEEN 911 AND 916" };
			try {
				foreach(string command in new[] {
					"INSERT INTO appointment (AptNum,PatNum,AptStatus,AptDateTime,ProvNum,Note,ProcDescript,Pattern) VALUES (911,904,2,'"+today+" 09:00:00',1,'','',''),(912,904,2,'"+today+" 14:00:00',1,'','','')",
					"INSERT INTO procedurelog (ProcNum,PatNum,AptNum,CodeNum,ProvNum,ProcStatus,ProcDate) VALUES (911,904,911,1,1,2,'"+today+"'),(912,904,912,1,1,2,'"+today+"'),(913,904,0,1,1,3,'"+today+"'),"
						+"(914,904,0,1,1,3,'"+today+"'),(915,904,0,1,1,2,'"+yesterday+"'),(916,904,912,1,1,"+(int)ProcStat.D+",'"+today+"')",
					"INSERT INTO procgroupitem (ProcGroupItemNum,ProcNum,GroupNum) VALUES (911,911,913),(912,915,913),(913,912,914),(914,916,913)",
					"INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,SigIsTopaz,Signature,Signature2) VALUES (913,904,913,'2026-03-04 10:00:00',7,'Of the morning',0,'',''),"
						+"(914,904,914,'2026-03-04 10:00:00',7,'Of the afternoon',0,'','')" })
				{
					DataCore.NonQ(command);
				}
				string Describe() {
					VisitChart visitChart=VisitChart.ReadOf(904,911)!;
					string GetNums(IEnumerable<long> nums) => string.Join(",",nums.OrderBy(x => x));
					return string.Join("\n",visitChart.ListProcedures.Select(x => x.ProcNum+" "+x.Note+" in "+GetNums(visitChart.GetGroupNums(x.ProcNum))+" has "+GetNums(visitChart.GetAttached(x.ProcNum).Select(y => y.ProcNum))
						+(visitChart.IsOthers(x,911) ? " other's" : "")+(visitChart.IsOthersNote(x.ProcNum,911) ? " other's note" : "")))+"\n"+(visitChart.Get(916)==null)+(VisitChart.ReadOf(903,911)==null);
				}
				string expected=Describe();
				Assert.AreEqual("911  in 913 has \n912  in 914 has  other's\n913 Of the morning in  has 911,915\n914 Of the afternoon in  has 912 other's note\nTrueTrue",expected);
				AreaKit areaKit=MakeKit();
				areaKit.Api.Serve(ApiOperations.ListProcedureGroupNotes,call => new JsonObject { ["Items"]=new JsonArray(call.Query["PatNum"]!="904" ? new JsonNode[0] : new[] { (913L,new long[] { 911,915 }),(914L,new long[] { 912 }) }
					.Select(x => (JsonNode)new JsonObject { ["ProcNum"]=x.Item1,["PatNum"]=904,["ProcNums"]=new JsonArray(x.Item2.Select(y => (JsonNode)y).ToArray()),["Note"]="",["IsSigned"]=false }).ToArray()) });
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				areaKit.TakeRequests();
				using(DatabaseGuard.On()) {
					Assert.AreEqual(expected,Describe());
				}
				List<string> listRequests=areaKit.TakeRequests();
				Assert.AreEqual(1+5+1,listRequests.Count,string.Join("\n",listRequests)+"\nWhich day, the day, and the procedure asked for with another patient's number.");
			}
			finally {
				foreach(string command in arrayDeletes) {
					DataCore.NonQ(command);
				}
			}
		}

		///<summary>One code by itself, several by the whole list: one question. One that the list has not has no name.</summary>
		[TestMethod]
		public void VaccineCodes_HaveTheSameNames_BothWays() {
			DataCore.NonQ("INSERT INTO cvx (CvxCode,Description,IsActive) VALUES ('T01','Sample vaccine',''),('T02','Other vaccine','')");
			try {
				string Describe() => string.Join("; ",new[] { new[] { "T01" },new[] { "T01","T02","T99" },new[] { "T99" },new string[0] }
					.Select(x => string.Join(",",CodedRows.GetNames("CVX",x).OrderBy(y => y.Key,StringComparer.Ordinal).Select(y => y.Key+"="+y.Value))));
				string expected=Describe();
				Assert.AreEqual("T01=Sample vaccine; T01=Sample vaccine,T02=Other vaccine; ; ",expected);
				string DescribeOne() => Cvxs.GetByCode("T02").Description+", "+Cvxs.GetOneFromDb("t01").Description+", "+(Cvxs.GetByCode("T99")==null)+", "+Cvxs.CodeExists("T01")+Cvxs.CodeExists("T99")+", "+Cvxs.HasCodes()+", "
					+string.Join(",",Cvxs.GetAll().Where(x => x.CvxCode.StartsWith("T0",StringComparison.Ordinal)).Select(x => x.CvxCode).Order(StringComparer.Ordinal))+"; "
					+string.Join("; ",new[] { "sample","vaccine T0","T02 VACC","sample other","T0  other" }.Select(x => string.Join(",",Cvxs.GetBySearchText(x).Select(y => y.CvxCode).Order(StringComparer.Ordinal))));//the window CVX Codes: every word, in either column
				const string EXPECTED="Other vaccine, Sample vaccine, True, TrueFalse, True, T01,T02; T01; T01,T02; T02; ; T02";
				Assert.AreEqual(EXPECTED,DescribeOne());
				AreaKit areaKit=MakeKit();
				areaKit.Api.Serve(ApiOperations.ListCvxs,call => new JsonObject { ["Items"]=new JsonArray(new[] { ("T01","Sample vaccine"),("T02","Other vaccine") }.Where(x => string.Equals(call.Query.GetValueOrDefault("CvxCode",x.Item1),x.Item1,StringComparison.OrdinalIgnoreCase))
					.Select((x,i) => (JsonNode)new JsonObject { ["CvxNum"]=i+1,["CvxCode"]=x.Item1,["Description"]=x.Item2,["IsActive"]="" }).ToArray()),["Next"]=null,["ServerDateTime"]="2026-03-04T10:00:00-08:00" });
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				areaKit.TakeRequests();
				using(DatabaseGuard.On()) {
					Assert.AreEqual(expected,Describe());
				}
				Assert.AreEqual(3,areaKit.TakeRequests().Count);
				using(DatabaseGuard.On()) {
					Assert.AreEqual(EXPECTED,DescribeOne());
				}
			}
			finally {
				DataCore.NonQ("DELETE FROM cvx WHERE CvxCode IN('T01','T02')");
			}
		}

		///<summary>What the vaccine windows, Lab Orders, the popups and Provider Key ask beside their lists: the same both ways. A patient without a row has empty texts, and none is made by a read through the API.</summary>
		[TestMethod]
		public void WhatTheEhrWindowsAskBeside_IsTheSame_BothWays() {
			string[] arrayDeletes={ "DELETE FROM ehrpatient WHERE PatNum IN(901,902)","DELETE FROM ehrlab WHERE EhrLabNum BETWEEN 941 AND 943","DELETE FROM ehrlabnote WHERE EhrLabNum=941","DELETE FROM ehrlabresult WHERE EhrLabNum=941" };
			try {
				foreach(string command in new[] {
					"INSERT INTO ehrpatient (PatNum,MotherMaidenFname,MotherMaidenLname,VacShareOk,MedicaidState,SexualOrientation,GenderIdentity,SexualOrientationNote,GenderIdentityNote) VALUES (901,'Sam','Sampleton',1,'ZZ','','','','')",
					"INSERT INTO ehrlab (EhrLabNum,PatNum,PlacerOrderNum,PlacerOrderUniversalID,FillerOrderNum,FillerOrderUniversalID) VALUES (941,901,'P1','1.2.3','F1','1.2.4'),(942,902,'P2','1.2.3','F1','1.2.4'),(943,902,'P1','1.2.9','','')",
				}) {
					DataCore.NonQ(command);
				}
				string Describe() {
					EhrPatient ehrPatient=EhrPatients.Refresh(901);
					EhrPatient ehrPatientNone=EhrPatients.Refresh(902);
					string GetOther(long ehrLabNum,string placer,string filler) => EhrLabs.GetOther(new EhrLab { EhrLabNum=ehrLabNum,PlacerOrderNum=placer,PlacerOrderUniversalID="1.2.3",FillerOrderNum=filler,FillerOrderUniversalID="1.2.4" })?.EhrLabNum.ToString()??"none";
					Provider provider=Providers.GetDeepCopy().First(x => x.LName!="" && x.FName!="");
					return ehrPatient.MotherMaidenFname+" "+ehrPatient.MotherMaidenLname+" "+ehrPatient.VacShareOk+" "+ehrPatient.MedicaidState+", "+ehrPatientNone.PatNum+" '"+ehrPatientNone.MotherMaidenFname+ehrPatientNone.MedicaidState+"' "
						+ehrPatientNone.VacShareOk+", "+GetOther(941,"P1","")+" "+GetOther(941,"P1","F1")+" "+GetOther(0,"P1","")+" "+GetOther(0,"","")+", '"
						+EhrProvKeys.GetSaveError(provider.LName.ToUpper(),provider.FName,26)+"' "+(EhrProvKeys.GetSaveError(provider.LName,"Nobodyexample",26)!="");
				}
				string expected=Describe();
				StringAssert.StartsWith(expected,"Sam Sampleton Yes ZZ, 902 '' Unknown, none 942 941 none, '' True");
				DataCore.NonQ("DELETE FROM ehrpatient WHERE PatNum=902");//the read from the database made it
				AreaKit areaKit=MakeKit();
				areaKit.Rows.AddStored(ApiRowTables.Get<EhrPatient>(),ClinicalKit.ToJson(Crud.EhrPatientCrud.SelectOne(901L)));
				List<EhrLab> listEhrLabs=Crud.EhrLabCrud.SelectMany("SELECT * FROM ehrlab WHERE EhrLabNum BETWEEN 941 AND 943 ORDER BY EhrLabNum");
				areaKit.Api.Serve(ApiOperations.ListEhrLabs,call => new JsonObject { ["Items"]=new JsonArray(listEhrLabs.Where(x => (x.PlacerOrderNum,x.PlacerOrderUniversalID)==(call.Query["OrderNumber"],call.Query["OrderUniversalID"])
					|| (x.FillerOrderNum,x.FillerOrderUniversalID)==(call.Query["OrderNumber"],call.Query["OrderUniversalID"])).Select(x => (JsonNode)ClinicalKit.ToJson(x)).ToArray()),["Next"]=null,["ServerDateTime"]="2026-03-04T10:00:00-08:00" });
				ApiRouting.FuncIsReadRoutedOverride=x => x!=ApiArea.ReferenceData;
				using(DatabaseGuard.On(new[] { "ehrpatient","ehrlab","provider" })) {
					Assert.AreEqual(expected,Describe());
				}
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM ehrpatient WHERE PatNum=902"));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				foreach(string command in arrayDeletes) {
					DataCore.NonQ(command);
				}
			}
		}

		private static string GetText(GridOD gridOD) {
			return string.Join("\n",gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text))));
		}

		///<summary>The window that edits one: whom it is for, when it was changed last, and the super family among its levels only for somebody who has one.</summary>
		[TestMethod]
		public void OnePopup_LooksTheSame_BothWays() {
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				List<Popup> listPopups=Crud.PopupCrud.SelectMany("SELECT * FROM popup WHERE PopupNum IN(901,903) ORDER BY PopupNum");
				foreach(bool isApi in new[] { false,true }) {
					AreaKit? areaKit=isApi ? MakeKit() : null;
					ApiRouting.FuncIsReadRoutedOverride=x => isApi;
					foreach(Popup popup in listPopups) {
						areaKit?.TakeRequests();
						using(isApi ? DatabaseGuard.On() : null) {
							FrmPopupEdit frmPopupEdit=new FrmPopupEdit { PopupCur=popup };
							WindowRig.Call(frmPopupEdit,"FrmPopupEdit_Load");
							if(isApi) {//the date comes behind the window
								WaitForDate(() => WindowRig.Get<WpfControls.UI.TextBox>(frmPopupEdit,"textEditDate").Text,arrayTexts[0][arrayTexts[1].Count].Split(" | ")[1]);
							}
							arrayTexts[isApi ? 1 : 0].Add(WindowRig.Get<WpfControls.UI.TextBox>(frmPopupEdit,"textPatient").Text+" | "+WindowRig.Get<WpfControls.UI.TextBox>(frmPopupEdit,"textEditDate").Text+" | "
								+WindowRig.Get<WpfControls.UI.ComboBox>(frmPopupEdit,"comboPopupLevel").Items.Count);
						}
						if(areaKit!=null) {//a popup that was never changed shows no date, so nothing says when its question goes out
							int count=areaKit.TakeRequests().Count;
							for(DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);count<2 && DateTime.Now<dateTimeEnd;count+=areaKit.TakeRequests().Count) {
								Application.DoEvents();
								System.Threading.Thread.Sleep(10);
							}
							Assert.AreEqual(2,count);
						}
					}
				}
			});
			CollectionAssert.AreEqual(arrayTexts[0],arrayTexts[1]);
			StringAssert.StartsWith(arrayTexts[0][0],"Sampleton, 'Annie' Ann | 3/3/2026");
			StringAssert.StartsWith(arrayTexts[0][1],"Sampleton, Ben Q");
		}

		///<summary>Lets the window take what comes behind it.</summary>
		private static void WaitForDate(Func<string> funcGetText,string textExpected) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
			while(funcGetText()!=textExpected && DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				FrmODBase.DoEvents();
				System.Threading.Thread.Sleep(10);
			}
			Assert.AreEqual(textExpected,funcGetText());
		}

		///<summary>The popup that comes up and the one that is edited: the date of the last change, as from the database; and blank, without a word and without an end of the program, when the API refuses or its
		///answer can't be used, and when the window was closed before.</summary>
		[TestMethod]
		public void APopupsLastChange_ComesBehindTheWindow_OrStaysBlank() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				Popup popup=Crud.PopupCrud.SelectOne(901);
				string dateExpected="";
				string Open(bool isClosedAtOnce,Action<Func<string>>? actionWait) {
					FormPopupDisplay formPopupDisplay=new FormPopupDisplay { PopupCur=popup.Copy() };
					FrmPopupEdit frmPopupEdit=new FrmPopupEdit { PopupCur=popup.Copy() };
					WindowRig.Call(formPopupDisplay,"FormPopupDisplay_Load");
					WindowRig.Call(frmPopupEdit,"FrmPopupEdit_Load");
					string GetText() => WindowRig.Get<Control>(formPopupDisplay,"textEditDate").Text+"|"+WindowRig.Get<WpfControls.UI.TextBox>(frmPopupEdit,"textEditDate").Text;
					if(isClosedAtOnce) {
						formPopupDisplay.Dispose();
					}
					actionWait?.Invoke(GetText);
					string text=GetText();
					formPopupDisplay.Dispose();
					return text;
				}
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				dateExpected=Open(false,null);
				StringAssert.StartsWith(dateExpected,"3/3/2026");
				AreaKit areaKit=MakeKit();
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				int status=0;
				Func<RecordedRequest,FakeRawAnswer?>? funcRaw=areaKit.Server.FuncRaw;
				areaKit.Server.FuncRaw=x => status==0 || !x.PathAndQuery.Contains("/popups?") ? funcRaw?.Invoke(x) : new FakeRawAnswer { Status=status,ContentType=status==200 ? "application/json" : "application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes(status==200 ? "{}" : "{\"type\":\"about:blank\",\"title\":\"Not allowed.\",\"status\":403,\"code\":\"forbidden\"}") };
				Assert.AreEqual(dateExpected,Open(false,x => WaitForDate(x,dateExpected)));
				void WaitForAnswers(Func<string> _) {
					DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
					while(areaKit.Server.GetRequests().Count(x => x.PathAndQuery.Contains("/popups?"))<2 && DateTime.Now<dateTimeEnd) {
						System.Threading.Thread.Sleep(10);
					}
					for(int i=0;i<30;i++) {
						Application.DoEvents();
						FrmODBase.DoEvents();
						System.Threading.Thread.Sleep(10);
					}
				}
				foreach((int statusOfAnswer,bool isClosedAtOnce) in new[] { (403,false),(200,false),(403,true),(0,true) }) {
					status=statusOfAnswer;
					areaKit.TakeRequests();
					string text=Open(isClosedAtOnce,WaitForAnswers);
					Assert.AreEqual(isClosedAtOnce && statusOfAnswer==0 ? "|"+dateExpected.Split('|')[1] : "|",text,statusOfAnswer+" "+isClosedAtOnce);
				}
			});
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

		#region What a button changes before Save
		///<summary>The save compares the record with what it was when the window opened. A button that writes into the record itself is lost in that comparison, or looks like somebody else's change.</summary>
		[TestMethod]
		public void AllergyDefinition_OnlyTheMedicationIsChosen_IsSaved() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				AreaKit areaKit=MakeKit();
				foreach((long medicationNumBefore,long medicationNumAfter) in new[] { (0L,55L),(55L,56L),(56L,0L) }) {
					AllergyDef allergyDef=new AllergyDef { AllergyDefNum=950+medicationNumBefore,Description="Sample latex",UniiCode="",MedicationNum=medicationNumBefore };
					areaKit.Rows.AddStored(ApiRowTables.Get<AllergyDef>(),ClinicalKit.ToJson(allergyDef));
					areaKit.TakeRequests();
					using FormAllergyDefEdit formAllergyDefEdit=new FormAllergyDefEdit { AllergyDefCur=allergyDef };
					Assert.AreNotEqual(IntPtr.Zero,formAllergyDefEdit.Handle);
					WindowRig.Call(formAllergyDefEdit,"FormAllergyDefEdit_Load");
					_medicationNumPicked=medicationNumAfter;
					WindowRig.Call(formAllergyDefEdit,medicationNumAfter==0 ? "butNone_Click" : "butMedicationSelect_Click");
					WindowRig.Call(formAllergyDefEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formAllergyDefEdit.DialogResult);
					JsonObject body=areaKit.GetBody();
					CollectionAssert.AreEqual(new[] { "MedicationNum" },body.Select(x => x.Key).ToArray());
					Assert.AreEqual(medicationNumAfter,(long?)body["MedicationNum"]??0);
					Assert.AreEqual(1,areaKit.TakeRequests().Count(x => x.StartsWith("PUT ")));
					Assert.AreEqual(medicationNumAfter,allergyDef.MedicationNum);
				}
				AllergyDef allergyDefOfList=new AllergyDef { AllergyDefNum=990,Description="Sample latex",UniiCode="",MedicationNum=55 };
				using FormAllergyDefEdit formCancelled=new FormAllergyDefEdit { AllergyDefCur=allergyDefOfList };
				WindowRig.Call(formCancelled,"FormAllergyDefEdit_Load");
				WindowRig.Call(formCancelled,"butNone_Click");
				Assert.AreEqual(55,allergyDefOfList.MedicationNum,"Without Save the list's own object is as it was.");
			},form => {
				if(!(form is FormMedications formMedications)) {
					return false;
				}
				formMedications.BeginInvoke(new Action(() => {
					formMedications.SelectedMedicationNum=_medicationNumPicked;
					formMedications.DialogResult=DialogResult.OK;
				}));
				return true;
			});
		}

		///<summary>What the test's Medications window answers.</summary>
		private long _medicationNumPicked;

		[TestMethod]
		public void Problem_TodayBesideADate_IsSaved() {
			List<string> listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				AreaKit areaKit=MakeKit();
				DiseaseDefs.FillCacheFromTable(Crud.DiseaseDefCrud.ListToTable(new List<DiseaseDef> { new DiseaseDef { DiseaseDefNum=1,DiseaseName="Sample problem",SnomedCode="",ICD9Code="",Icd10Code="" } },"DiseaseDef"));
				try {
					foreach(string name in new[] { "Start","Stop" }) {
						Disease disease=new Disease { DiseaseNum=name=="Start" ? 951 : 952,PatNum=901,DiseaseDefNum=1,PatNote="Synthetic",SnomedProblemType="55607006" };
						areaKit.Rows.AddStored(ApiRowTables.Get<Disease>(),ClinicalKit.ToJson(disease));
						areaKit.TakeRequests();
						FrmDiseaseEdit frmDiseaseEdit=new FrmDiseaseEdit(disease);
						WindowRig.Call(frmDiseaseEdit,"FrmDiseaseEdit_Load");
						WindowRig.Call(frmDiseaseEdit,"butToday"+name+"_Click");
						WindowRig.Call(frmDiseaseEdit,"butSave_Click");
						Assert.IsTrue(frmDiseaseEdit.IsDialogOK,name);
						JsonObject body=areaKit.GetBody();
						CollectionAssert.AreEqual(new[] { "Date"+name },body.Select(x => x.Key).ToArray());
						Assert.AreEqual(DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),(string?)body["Date"+name]);
						Assert.AreEqual(1,areaKit.TakeRequests().Count(x => x.StartsWith("PUT ")));
					}
					//Refused: the list that opened the window has the problem as it is stored, not with the date that was refused.
					Disease diseaseOfList=new Disease { DiseaseNum=953,PatNum=901,DiseaseDefNum=1,PatNote="Synthetic",SnomedProblemType="55607006" };
					areaKit.Rows.AddStored(ApiRowTables.Get<Disease>(),ClinicalKit.ToJson(diseaseOfList));
					areaKit.Rows.ChangeElsewhere(ApiRowTables.Get<Disease>(),953,"PatNote","Somebody else's");
					FrmDiseaseEdit frmRefused=new FrmDiseaseEdit(diseaseOfList);
					WindowRig.Call(frmRefused,"FrmDiseaseEdit_Load");
					WindowRig.Call(frmRefused,"butTodayStart_Click");
					WindowRig.Call(frmRefused,"butSave_Click");
					Assert.IsFalse(frmRefused.IsDialogOK);
					Assert.AreEqual(DateTime.MinValue,diseaseOfList.DateStart);
				}
				finally {
					DiseaseDefs.RefreshCache();
				}
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("another computer")),string.Join(" | ",listMessages));
		}
		#endregion What a button changes before Save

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
