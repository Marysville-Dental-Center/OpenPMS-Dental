// READS-SETUP (docs/port-notes/READS-SETUP.md), steps 2 and 3: the setup lists of their own, the counts of patients and who uses a record. Each question is asked twice: of a scratch database as today,
// and through the fake OpenPMS API, which has the same rows, while no statement may go to the database. Whole rows are compared, every column. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Bridges;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SetupReadsTests {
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
			foreach(string command in new[] {
				"DELETE FROM allergydef","DELETE FROM county","DELETE FROM reminderrule","DELETE FROM procbuttonquick","DELETE FROM provider","DELETE FROM medication","DELETE FROM clinic",
				"INSERT INTO allergydef (AllergyDefNum,Description,IsHidden,MedicationNum) VALUES (901,'zinc sample',0,0),(902,'Sample élan',1,901),(903,'sample ELAN ',0,0),(904,'Aloe sample',0,902)",
				"INSERT INTO cdspermission (UserNum,SetupCDS,ShowCDS) VALUES (901,1,1),(902,0,1),(903,0,0)",
				"INSERT INTO eduresource (DiseaseDefNum,MedicationNum,ResourceUrl) VALUES (0,903,'https://example.com/a'),(901,0,'https://example.com/b')",
				"INSERT INTO ehrprovkey (LName,FName,ProvKey,FullTimeEquiv,Notes,YearValue) VALUES ('Sampleton','Ann','one',1,'',30),('sampleton','ANN','two',0.5,'x',31),('Other','Ann','three',1,'',29)",
				"INSERT INTO ehrtrigger (Description,ProblemDefNumList,Instructions,Cardinality) VALUES ('Sample trigger',' 901 ','Look',2)",
				"INSERT INTO schoolclass (SchoolClassNum,GradYear,Descript) VALUES (901,2031,'Sample class')",
				"INSERT INTO schoolcourse (SchoolCourseNum,CourseID,Descript,SchoolClassNum) VALUES (901,'S2','Sample two',901),(902,'S1','Sample one',901)",
				"INSERT INTO evaluationdef (EvaluationDefNum,SchoolCourseNum,EvalTitle,GradingScaleNum) VALUES (901,901,'Sample b',901),(902,902,'Sample c',901),(903,901,'sample a',901),(904,0,'Not saved',901)",
				"INSERT INTO evaluationcriteriondef (EvaluationDefNum,CriterionDescript,GradingScaleNum,ItemOrder,MaxPointsPoss) VALUES (901,'two',901,2,5),(901,'one',901,1,2.5),(0,'free',901,0,0)",
				"INSERT INTO gradingscale (GradingScaleNum,Description,ScaleType) VALUES (901,'Sample scale',0),(902,'Percent sample',1)",
				"INSERT INTO gradingscaleitem (GradingScaleNum,GradeShowing,GradeNumber,Description) VALUES (901,'B',3,'Good'),(901,'A',4,'Very good'),(902,'X',1,'')",
				"INSERT INTO gradingscale (GradingScaleNum,Description,ScaleType) VALUES (903,'Unused scale',2)",
				//one of a course that was deleted, one of a student who was, and one with a scale that was
				"INSERT INTO evaluation (EvaluationNum,InstructNum,StudentNum,SchoolCourseNum,EvalTitle,DateEval,GradingScaleNum,OverallGradeShowing,OverallGradeNumber,Notes) VALUES (901,904,902,901,'Sample b','2031-03-02',901,'A',4,'n'),"
					+"(902,904,903,902,'Sample c','2031-03-01',902,'85',85.5,''),(903,901,902,999,'Sample d','2031-03-02',901,'B',3,''),(904,904,999,901,'Sample e','2031-03-02',901,'B',3,''),"
					+"(905,904,903,901,'Sample f','2031-03-02',901,'B',3,''),(906,904,902,901,'Sample g','2031-03-04',999,'B',3,'')",
				"INSERT INTO evaluationcriterion (EvaluationNum,CriterionDescript,IsCategoryName,GradingScaleNum,GradeShowing,GradeNumber,Notes,ItemOrder,MaxPointsPoss) VALUES (901,'one',0,902,'90',90,'x',1,0),(901,'two',0,901,'A',4,'',2,5),"
					+"(902,'three',0,902,'85',85.5,'',1,0)",
				"INSERT INTO screengroup (ScreenGroupNum,Description,SGDate,ProvName,ProvNum,PlaceService,County,GradeSchool,SheetDefNum) VALUES (901,'Sample grade','2031-03-03','Ann',901,0,'Sample','',0),(902,'other grade','2031-03-02','',0,1,'','',0),"
					+"(903,'later','2031-03-04','',0,0,'','',0)",
				"INSERT INTO screenpat (ScreenPatNum,PatNum,ScreenGroupNum,SheetNum,PatScreenPerm) VALUES (902,901,901,0,1),(901,902,901,0,0),(903,901,902,0,1)",
				"INSERT INTO screen (ScreenNum,Gender,GradeLevel,Age,Urgency,HasCaries,Birthdate,ScreenGroupNum,ScreenGroupOrder,Comments,ScreenPatNum) VALUES (901,1,3,8,1,1,'2022-02-03',901,2,'second',901),(902,0,2,7,0,2,'0001-01-01',901,1,'first',0),"
					+"(903,0,2,7,0,0,'0001-01-01',902,1,'',0)",
				"INSERT INTO sheet (SheetNum,SheetType,PatNum,DateTimeSheet) VALUES (901,18,902,'2031-03-03'),(902,18,0,'2031-03-03')",
				"UPDATE screen SET SheetNum=901 WHERE ScreenNum=901","UPDATE screen SET SheetNum=999 WHERE ScreenNum=902","UPDATE screen SET SheetNum=902 WHERE ScreenNum=903",
				"INSERT INTO screenpat (ScreenPatNum,PatNum,ScreenGroupNum,SheetNum,PatScreenPerm) VALUES (904,999,901,0,2)",
				//901 has the permission for all evaluations; 908 is the instructor Fox, who has not
				"INSERT INTO userod (UserNum,UserName,ProvNum) VALUES (908,'fox',904)","INSERT INTO usergroupattach (UserNum,UserGroupNum) VALUES (901,901),(908,902)",
				"INSERT INTO grouppermission (UserGroupNum,PermType) VALUES (901,"+(int)EnumPermType.AdminDentalEvaluations+")",
				"INSERT INTO hieclinic (ClinicNum,SupportedCarrierFlags,PathExportCCD,TimeOfDayExportCCD,IsEnabled) VALUES (0,1,'',0,1),(801,1,'C:/sample',36000000000,1),(802,1,'C:/other',0,0)",
				"INSERT INTO reminderrule (ReminderCriterion,CriterionFK,CriterionValue,Message) VALUES (2,901,'','Sample message'),(3,0,'<30','Young')",
				"INSERT INTO reqneeded (ReqNeededNum,Descript,SchoolCourseNum,SchoolClassNum) VALUES (901,'Two samples',901,901),(902,'one sample',901,901),(903,'Of no class',0,0),(904,'Of no course',0,901)",
				"INSERT INTO reqstudent (ReqNeededNum,Descript,SchoolCourseNum,ProvNum,DateCompleted) VALUES (901,'Two samples',901,903,'2031-02-03'),(901,'Two samples',901,902,'0001-01-01'),(902,'one sample',901,902,'2031-02-04')",
				"INSERT INTO contact (LName,FName,WkPhone,Fax,Category,Notes) VALUES ('zeta','Ann','555-0101','',901,'n'),('Émile','Bob','555-0102','',901,''),('Fox','Bob','555-0103','',901,''),('Other','Bob','','',902,'')",
				"INSERT INTO county (CountyName,CountyCode) VALUES ('Sample','01'),('sampleton','02'),('Élan','03'),('Elbow','')",
				"INSERT INTO pharmclinic (PharmacyNum,ClinicNum) VALUES (901,801),(901,802),(902,801)",
				"INSERT INTO questiondef (Description,ItemOrder,QuestType) VALUES ('Second?',1,0),('First?',0,1)",
				"INSERT INTO procbuttonquick (Description,CodeValue,Surf,YPos,ItemOrder,IsLabel) VALUES ('Sample','D0001','MO',1,2,0),('Label','','',0,1,1)",
				"DELETE FROM sigmessage",
				"INSERT INTO mountitemdef (MountItemDefNum,MountDefNum,Xpos,Ypos,ItemOrder,Width,Height) VALUES (901,901,0,0,3,100,80),(902,901,100,0,1,100,80),(903,902,0,0,2,50,60)",
				"INSERT INTO mountitemdefguide (MountItemDefNum,SlotKind) VALUES (901,1),(902,0),(903,1)",
				"INSERT INTO document (DocNum,PatNum,Description,DateCreated,DocCategory,FileName) VALUES (901,901,'Later','2031-03-02 10:00:00',901,'b.png'),(902,901,'Earlier','2031-03-01 10:00:00',901,'a.png'),(903,902,'Of another','2031-03-01 11:00:00',901,'c.png')",
				"INSERT INTO taskattachment (TaskAttachmentNum,TaskNum,DocNum,Description) VALUES (901,911,901,'Later'),(902,912,901,'Later'),(903,911,903,'Of another'),(904,911,0,'Text')",
				"INSERT INTO claimtracking (ClaimTrackingNum,ClaimNum,TrackingType,UserNum,DateTimeEntry,Note,TrackingDefNum,TrackingErrorDefNum) VALUES (901,901,'StatusHistory',0,'2031-03-02 10:00:00','Sample',0,0),"
					+"(902,901,'ClaimUser',0,'2031-03-02 10:05:00','',0,0),(903,902,'StatusHistory',0,'2031-03-02 10:06:00','n',0,0)",
				"INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,BankBranch,Note,ClinicNum,DepositNum,CarrierName,DateIssued,IsPartial,PayType,SecUserNumEntry,SecDateEntry,PayGroup) VALUES "
					+"(901,'2031-03-02',120.5,'77','12-34','Sample note',0,0,'Sample Mutual','0001-01-01',1,0,0,'2031-03-02',0)",
				"INSERT INTO etrans (EtransNum,DateTimeTrans,ClearingHouseNum,Etype,ClaimNum,PatNum,Note) VALUES (901,'2031-03-02 09:00:00',0,"+(int)EtransType.ClaimSent+",901,901,''),"
					+"(902,'2031-03-02 09:05:00',0,"+(int)EtransType.ClaimPrinted+",902,902,'n'),(903,'2031-03-02 09:06:00',0,"+(int)EtransType.TextReport+",901,901,''),(904,'2031-03-02 09:07:00',0,"+(int)EtransType.ClaimSent+",903,901,''),"
					+"(905,'2031-03-02 09:08:00',0,"+(int)EtransType.ClaimSent+",902,902,'"+POut.String(OpenPmsDentalBusiness.Eclaims.UnconfirmedSends.NoteStart)+"'),(906,'2031-03-02 09:09:00',0,"+(int)EtransType.ClaimSent+",901,901,'')",
				"INSERT INTO sigmessage (SigMessageNum,ButtonText,ButtonIndex,SynchIcon,FromUser,ToUser,MessageDateTime,AckDateTime,SigText,SigElementDefNumUser,SigElementDefNumExtra,SigElementDefNumMsg) VALUES "
					+"(901,'Exam',2,0,'','','2031-03-02 09:00:00','0001-01-01','',0,0,0),(902,'',0,0,'Ann','Bob','2031-03-02 08:00:00','2031-03-03 10:00:00','Sample text',901,0,902),"
					+"(903,'Exam',2,0,'','','2031-03-03 07:30:00','0001-01-01','',0,0,0),(904,'',0,0,'Ann','','2031-03-01 08:00:00','2031-03-01 09:00:00','Old text',0,0,0),"
					+"(905,'',0,0,'Bob','','2031-03-03 00:00:00','2031-03-03 00:00:00','Of that very moment',0,0,0)",
				"INSERT INTO dashboardlayout (DashboardLayoutNum,UserNum,UserGroupNum,DashboardTabName,DashboardTabOrder,DashboardRows,DashboardColumns,DashboardGroupName) VALUES (901,0,0,'Second tab',1,1,2,'Default'),"
					+"(902,0,0,'First tab',0,2,3,'default'),(903,0,0,'Another group',0,1,1,'Sample')",
				"INSERT INTO dashboardcell (DashboardLayoutNum,CellRow,CellColumn,CellType,CellSettings,LastQueryTime,LastQueryData,RefreshRateSeconds) VALUES (901,0,1,'IncomeGraph','{\"a\":1}','2031-03-02 08:09:10','x',5),"
					+"(902,1,2,'ProductionGraph','','0001-01-01','',0),(901,0,0,'NoSuchGraph','{}','0001-01-01','',0),(903,0,0,'NewPatientsGraph','{}','0001-01-01','',0)",
				"INSERT INTO discountplan (DiscountPlanNum,Description,FeeSchedNum,DefNum,IsHidden,PlanNote,AnnualMax) VALUES (901,'Sample plan',901,3,0,'note',1000.5),(902,'Hidden plan',902,3,1,'',-1),(903,'Empty plan',901,3,0,'',-1)",
				"INSERT INTO discountplansub (DiscountPlanNum,PatNum,SubNote) VALUES (901,902,''),(901,901,''),(901,904,''),(901,905,''),(902,903,''),(901,902,'again')",
				"INSERT INTO feeschedgroup (Description,FeeSchedNum,ClinicNums) VALUES ('Sample group',901,'801,802'),('Other group',901,'80'),('Third',902,'801')",
				"INSERT INTO feeschednote (FeeSchedNum,ClinicNums,Note,DateEntry) VALUES (901,'801','old','2030-01-01'),(901,'','new','2031-01-01'),(901,'','newer','2031-01-01'),(902,'','other','2031-01-01')",
				"INSERT INTO laboratory (LaboratoryNum,Description,Phone,Notes,Slip,IsHidden) VALUES (901,'zeta lab','555-0104','',0,0),(902,'Alpha lab','555-0105','x',0,1),(903,'Élan lab','','',0,0)",
				"INSERT INTO labturnaround (LaboratoryNum,Description,DaysPublished,DaysActual) VALUES (901,'Crown',5,7),(902,'Crown',5,8),(901,'Bridge',6,9)",
				"INSERT INTO payplantemplate (PayPlanTemplateName,ClinicNum,APR,PayAmt,Note) VALUES ('Sample',801,1.25,50.05,''),('Other',802,0,20,'')",
				"INSERT INTO payterminal (Name,ClinicNum,TerminalID,CCIntegration) VALUES ('z desk',801,'t1',''),('A desk',801,'t2','PayConnect'),('B desk',801,'t3','Other'),('C desk',802,'t4','')",
				"INSERT INTO supplier (SupplierNum,Name,Phone,CustomerId,Website,UserName,Password,Note) VALUES (901,'zeta supply','555-0106','1','https://example.com','','',''),(902,'Alpha supply','','','','','','n')",
				"INSERT INTO provider (ProvNum,Abbr,LName,FName,ItemOrder,ProvStatus,SchoolClassNum,IsInstructor,IsHidden) VALUES (901,'P1','Sampleton','Ann',2,0,0,0,0),(902,'P2','zeta','Bob',1,0,901,0,0),(903,'P3','Émile','Cat',3,0,901,0,1),"
					+"(904,'P4','Fox','Dan',4,1,0,1,0)",
				"INSERT INTO userod (UserNum,UserName,ProvNum) VALUES (901,'anna',901),(902,'ann',901),(903,'bob',902),(7,'Example',0)",
				"INSERT INTO clinic (ClinicNum,Description,Abbr,ItemOrder) VALUES (801,'Sample North','N',0),(802,'Sample South','S',1)",
				//901 a patient, 902 inactive, 903 archived, 904 deleted, 905 deceased, 906 a non-patient
				"INSERT INTO patient (PatNum,LName,FName,Preferred,PatStatus,PriProv,SecProv,ClinicNum,FeeSched,County,EmployerNum) VALUES (901,'Sampleton','Zoe','Zo',0,901,902,801,901,'Sample',901),"
					+"(902,'Sampleton','Ann','',2,901,0,801,901,'',0),(903,'Archived','Ann','',3,902,901,801,0,'',0),(904,'Deleted','Ann','',4,901,902,802,901,'',0),(905,'Deceased','Ann','',5,901,0,802,0,'',0),"
					+"(906,'Nonpatient','Ann','',1,902,0,0,0,'',0)",
				"INSERT INTO medication (MedicationNum,MedName,GenericNum) VALUES (901,'Samplol',901),(902,'Othersample',902),(903,'Edusample',903),(904,'Unused',904)",
				"INSERT INTO medicationpat (PatNum,MedicationNum) VALUES (901,901),(901,901),(902,901),(904,901)",
				"INSERT INTO allergy (AllergyDefNum,PatNum) VALUES (902,902),(902,901),(902,901),(904,903)",
				"INSERT INTO disease (DiseaseDefNum,PatNum) VALUES (901,901),(901,901),(901,902)",
				"INSERT INTO carrier (CarrierNum,CarrierName) VALUES (901,'Sample Mutual')",
				"INSERT INTO insplan (PlanNum,CarrierNum,FeeSched,CopayFeeSched,AllowedFeeSched) VALUES (901,901,901,901,0),(902,901,0,0,901),(903,901,902,0,0)",
				"INSERT INTO inssub (InsSubNum,PlanNum,Subscriber) VALUES (901,901,902),(902,902,902),(903,903,901)",
				"INSERT INTO referral (ReferralNum,LName) VALUES (901,'Sample source')",
				"INSERT INTO refattach (ReferralNum,PatNum,RefType) VALUES (901,901,0),(901,902,0),(901,902,0),(901,901,1),(901,903,2)",
				"INSERT INTO recall (PatNum,RecallTypeNum) VALUES (901,1),(902,1),(903,2)",
				"INSERT INTO orthochart (PatNum,FieldName,FieldValue) VALUES (901,'Sample field','x'),(902,'sample FIELD','y')",
				"INSERT INTO employer (EmployerNum,EmpName) VALUES (901,'Sample Works')",
				"INSERT INTO carrier (CarrierNum,CarrierName,Phone,ElectID,Address,City,State,Zip,IsHidden,NoSendElect) VALUES (902,'Another sample','(555)555-0107','12345','1 Main St','Sampleville','CA','99999',0,1),"
					+"(903,'Hidden sample','','','','','','',1,0)",
				"UPDATE insplan SET EmployerNum=901,GroupName='Sample group',GroupNum='G1',PlanType='p',ManualFeeSchedNum=902 WHERE PlanNum=901",
				"UPDATE insplan SET GroupNum='G2',PlanType='',IsBlueBookEnabled=1 WHERE PlanNum=902",
				"INSERT INTO insplan (PlanNum,CarrierNum,GroupNum,PlanType,IsHidden) VALUES (904,902,'G4','f',0),(905,902,'G5','c',1)",
				"INSERT INTO insplanpreference (PlanNum,FKey,FKeyType,ValueString) VALUES (901,911,0,'1')",
				"INSERT INTO feesched (FeeSchedNum,Description,FeeSchedType,ItemOrder,IsHidden) VALUES (901,'Sample fees',0,0,0),(902,'Hidden fees',0,1,1)",
				"INSERT INTO fee (Amount,FeeSched,CodeNum,ClinicNum,ProvNum,DateEffective) VALUES (10,901,911,0,0,'0001-01-01'),(11,901,911,0,0,'2020-01-01'),(12,901,911,801,0,'0001-01-01'),(13,901,911,0,902,'0001-01-01'),"
					+"(14,901,911,802,901,'0001-01-01'),(15,902,911,0,0,'0001-01-01'),(16,901,912,0,0,'0001-01-01'),(17,902,912,801,0,'0001-01-01')",
				"INSERT INTO clockevent (EmployeeNum,TimeEntered1,TimeDisplayed1,ClockStatus) VALUES (901,'2031-03-02 08:00:00','2031-03-02 08:00:00',0),(901,'2031-03-09 23:59:00','2031-03-09 23:59:00',2),"
					+"(902,'2031-03-10 00:00:00','2031-03-10 00:00:00',0)",
				"INSERT INTO appointment (AptNum,PatNum,AptDateTime,ProcDescript,AptStatus) VALUES (901,901,'2031-03-04 09:30:00','Sample work',1)",
				"UPDATE reqstudent SET PatNum=901,AptNum=901 WHERE ReqNeededNum=901 AND ProvNum=902",
				"INSERT INTO commlog (PatNum,ReferralNum,CommDateTime,Note) VALUES (0,901,'2031-03-04 09:30:00','later'),(0,901,'2031-03-03 09:30:00','earlier'),(0,902,'2031-03-03 09:30:00','other')",
				"INSERT INTO patfield (PatNum,FieldName,FieldValue) VALUES (901,'Sample field','x')",
				"DELETE FROM rxdef","DELETE FROM insbluebookrule","DELETE FROM codesystem","DELETE FROM deflink","DELETE FROM operatory","DELETE FROM appointmenttype",
				"INSERT INTO rxdef (RxDefNum,Drug,Sig,Disp,Refills,Notes,IsControlled,RxCui) VALUES (901,'zeta drug','Take one','20','0','',0,777),(902,'Élan drug','Take two','10','1','n',1,0),(903,'Elbow drug','','','','',0,0)",
				"INSERT INTO insbluebookrule (ItemOrder,RuleType,LimitValue,LimitType) VALUES (1,0,6,1),(0,2,0,0)",
				"INSERT INTO sshhostkey (Host,Port,KeyType,FingerprintSha256) VALUES ('b.example.com',22,'ssh-ed25519','b22'),('a.example.com',2222,'ssh-ed25519','a2222'),('a.example.com',22,'ssh-rsa','a22')",
				"INSERT INTO supply (SupplyNum,Descript,CatalogNumber) VALUES (901,'Sample gloves','G1'),(902,'Sample cups','C1')",
				"INSERT INTO supplyproccode (CodeNum,SupplyNum,ItemOrder) VALUES (912,901,0),(911,902,1),(911,901,0)",
				"INSERT INTO referralcliniclink (ReferralNum,ClinicNum) VALUES (901,801),(901,802),(902,802),(903,803)",
				"INSERT INTO providerclinic (ProvNum,ClinicNum,DEANum,StateLicense,StateRxID,StateWhereLicensed) VALUES (901,0,'dea0','lic0','rx0','CA'),(901,801,'','lic1','rx1','ca'),(902,802,'dea2','lic2','rx2','OR')",
				"INSERT INTO operatory (OperatoryNum,OpName,ItemOrder) VALUES (901,'Sample op',0)",
				"INSERT INTO appointmenttype (AppointmentTypeNum,AppointmentTypeName,ItemOrder) VALUES (901,'Sample type',0)",
				"INSERT INTO definition (DefNum,Category,ItemOrder,ItemName) VALUES (90011,25,90,'Sample blockout')",
				"INSERT INTO deflink (DefNum,FKey,LinkType) VALUES (911,801,0),(912,802,0),(911,901,1),(913,901,2),(913,901,3),(914,90011,4),(914,1,5)",
				"INSERT INTO hl7msg (HL7MsgNum,HL7Status,MsgText,AptNum,DateTStamp,PatNum,Note) VALUES (901,0,'MSH|^~&|sample',0,'2031-03-02 23:00:00',901,'n'),(902,1,'MSH|^~&|other',901,'2031-03-02 08:00:00',902,''),"
					+"(903,1,'',0,'2031-03-03 00:00:00',901,'')",
				"INSERT INTO codesystem (CodeSystemName,VersionCur,VersionAvail) VALUES ('SNOMEDCT','1',''),('CPT','2','2')",
				"INSERT INTO snomed (SnomedCode,Description) VALUES ('900002','Sample finding'),('900001','sample FINDING of an Élan'),('900003','Other')",
				"INSERT INTO loinc (LoincCode,NameLongCommon,UnitsUCUM,RankCommonTests,RankCommonOrders) VALUES ('9001-1','Sample test','mg',0,0),('9002-2','sample of blood','',7,0),('9003-3','Other','',3,0),('9004-4','Sample again','',3,0)",
				"INSERT INTO rxnorm (RxCui,MmslCode,Description) VALUES ('777','','Samplol 20 MG tablet'),('777','m1','Samplol'),('778','','zamplin tablet'),('1777','','samplol oral'),('779','','Tablet of samplol')",
				"INSERT INTO icd10 (Icd10Code,Description,IsCode) VALUES ('Z90.2','Sample second','1'),('Z90','Sample','0'),('Z90.1','First of a sample','1')",
				"INSERT INTO cpt (CptCode,Description,VersionIDs) VALUES ('90002','Sample visit','1'),('90001','Other visit','1')",
				"INSERT INTO hcpcs (HcpcsCode,DescriptionShort) VALUES ('S9002','Sample item'),('S9001','Other item')",
				"UPDATE medicationpat SET RxCui=777 WHERE PatNum=902",
				"UPDATE providerclinic SET CareCreditMerchantId='1234567890123456' WHERE ProvNum=901 AND ClinicNum=0",
				"UPDATE providerclinic SET CareCreditMerchantId='x1234567890123457' WHERE ProvNum=901 AND ClinicNum=801",
				"UPDATE providerclinic SET CareCreditMerchantId='12345' WHERE ProvNum=902 AND ClinicNum=802",
				"INSERT INTO repeatcharge (RepeatChargeNum,PatNum,ProcCode,ChargeAmt,DateStart,IsEnabled) VALUES (901,901,'S0001',12.35,'2031-01-05',1),(902,902,'S0001',12.35,'2030-12-31',0),(903,903,'S0001',12.35,'2031-01-05',1),"
					+"(904,901,'S0001',12.4,'2031-01-05',1),(905,901,'S0002',12.35,'2031-01-05',1)",
				"INSERT IGNORE INTO repeatcharge (RepeatChargeNum,PatNum,ProcCode,ChargeAmt,DateStart,IsEnabled) VALUES (906,901,'S0001',12.35,'0000-00-00',1)",
				"UPDATE patient SET SuperFamily=901 WHERE PatNum IN (901,902)",
				"INSERT INTO supplysetting (SupplyNum,ReorderLevel,IsLotTracked,IsImplant) VALUES (901,2.5,1,0),(903,0,1,1)",
				"UPDATE userod SET PasswordIsStrong=1,DomainUser='sample' WHERE UserNum=901",
				"INSERT INTO dunning (DunningNum,DunMessage,BillingType,AgeAccount,InsIsPending,MessageBold,EmailSubject,EmailBody,DaysInAdvance,ClinicNum,IsSuperFamily,EmailType) VALUES (901,'Second',3,90,1,'','','',0,801,0,0),"
					+"(902,'First',3,90,2,'Bold','Sample','<b>Text</b>',5,801,1,1),(903,'For all clinics',0,30,0,'','','',0,-2,0,0),(904,'Without a clinic',0,60,0,'','','',0,0,0,0)",
				"INSERT INTO cert (CertNum,Description,ItemOrder,CertCategoryNum) VALUES (901,'Second sample',1,901),(902,'First sample',0,901),(903,'Of another kind',0,902)",
				"INSERT INTO autonote (AutoNoteNum,AutoNoteName,MainText,Category) VALUES (901,'Sample note','Text',0),(902,'Without codes','Text',0),(903,'Another note','Text',0)",
				"INSERT INTO autonoteproccode (AutoNoteNum,ProcCodes) VALUES (903,'D2950'),(901,'D2330-D2394,D2950')",
				"INSERT INTO procbutton (ProcButtonNum,Description,ItemOrder,Category) VALUES (901,'Sample button',90,1)",
				"INSERT INTO procbuttonitem (ProcButtonItemNum,ProcButtonNum,AutoCodeNum,CodeNum,ItemOrder) VALUES (90101,901,0,912,2),(90102,901,0,911,1),(90103,901,5,0,1),(90104,901,0,911,3)",
				"INSERT INTO procbuttonitemvisit (ProcButtonItemNum,Visit) VALUES (90102,1),(90104,2)",
				"INSERT INTO schedule (ScheduleNum,SchedDate,SchedType,ProvNum,EmployeeNum) VALUES (990901,'2031-01-01',1,901,0),(990902,'2033-01-01',3,0,901),(990903,'2032-01-01',2,0,0),"//the tests' database has the low numbers
					+"(990904,'2032-02-01',0,0,0),(990905,'2030-12-31',1,901,0),(990906,'2033-01-02',1,901,0)",
				"INSERT INTO schedule (ScheduleNum,SchedDate,SchedType,Status,ClinicNum) VALUES (990907,'2031-03-04',0,2,0),(990908,'2031-03-05',0,2,802),(990909,'2031-03-06',0,0,0),(990910,'2031-03-06',1,2,0),(990911,'2031-04-01',0,2,0)",
				"INSERT INTO journalentry (AccountNum,DateDisplayed,DebitAmt) VALUES (901,'2031-01-01',5),(901,'2031-01-02',6)",
				"INSERT INTO benefit (CodeGroupNum) VALUES (901),(901),(902),(0)",
				"INSERT INTO userod (UserNum,UserName,IsHidden,UserNumCEMT) VALUES (909,'Central Sample',1,5)",
				"UPDATE patient SET BillingType=955 WHERE PatNum=901",
				"INSERT INTO updatehistory (DateTimeUpdated,ProgramVersion) VALUES ('2031-02-01 08:00:00','90.2.0.0'),('2031-01-01 08:00:00','90.1.0.0')",
			}) {
				DataCore.NonQ(command);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			Prefs.ClearCache();
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_dbName);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			ListsStandIn.KeepCaches();
			ListsStandIn.ClearCaches();
			OIDInternals.InsertMissingValues();//as the program does at its start
			CDSPermissions.GetAll();//likewise
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			ListsStandIn.SwitchOff();
			_areaKit?.Dispose();
		}
		#endregion The practice

		#region The questions
		private static string Show<T>(IEnumerable<T?> enumerableRows) where T:TableBase {
			return string.Join("\n",enumerableRows.Select(x => x==null ? "null" : ClinicalKit.ToJson(x).ToJsonString()));
		}

		private static string Show(DataTable table,params string[] arrayColumns) {
			return string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join("|",arrayColumns.Select(y => x[y].ToString()))));
		}

		private static string Sorted(string text) {
			return string.Join("\n",text.Split('\n').OrderBy(x => x,StringComparer.Ordinal));
		}

		private static string As(long userNum,Func<string> func) {
			Userod? userodWas=Security.CurUser;
			Security.CurUser=new Userod { UserNum=userNum,ProvNum=userNum==908 ? 904 : 901 };
			try {
				return func();
			}
			finally {
				Security.CurUser=userodWas;
			}
		}

		///<summary>For whoever sees all evaluations, and for an instructor.</summary>
		private static string AsBoth(Func<string> func) => As(901,func)+"\n--\n"+As(908,func);

		private static readonly string[] _arrayProviderColumns={ "ProvNum","Abbr","LName","FName","UserName","IsHidden","ItemOrder","ProvStatus","IsHiddenReport","PatCountPri","PatCountSec" };
		private static readonly string[] _arraySchoolColumns=_arrayProviderColumns.Concat(new[] { "GradYear","Descript","IsInstructor" }).ToArray();

		private static readonly string[] _arrayCarrierColumns={ "CarrierNum","CarrierName","Phone","Address","Address2","City","State","Zip","ElectID","insPlanCount","isCDA","isHidden" };
		private static readonly string[] _arrayPlanColumns={ "PlanNum","EmpName","CarrierName","Phone","Address","City","State","Zip","GroupNum","GroupName","noSendElect","ElectID","subscribers","TrojanID","IsHidden",
			"IsCDA","PlanType","InNet" };

		private static readonly (string name,Func<string> func)[] _arrayQuestions=new (string,Func<string>)[] {
			//lists of their own
			("allergies",() => Show(AllergyDefs.GetAll(includeHidden:false))+"\n"+Show(AllergyDefs.GetAll(includeHidden:true).Where(x => x.AllergyDefNum!=902 && x.AllergyDefNum!=903))),//two have the same place
			("an allergy",() => Show(new[] { AllergyDefs.GetOne(903),AllergyDefs.GetOne(999),AllergyDefs.GetForName("Sample ELAN"),AllergyDefs.GetForName("none"),AllergyDefs.GetAllergyDefFromMedication(901),
				AllergyDefs.GetAllergyDefFromMedication(999) })+AllergyDefs.GetDescription(904)+AllergyDefs.GetDescription(999)
				+Show(AllergyDefs.GetMultAllergyDefs(new List<long> { 903,0,999,901,903 }))),
			("decision support permissions",() => Show(CDSPermissions.GetAll())+Show(new[] { CDSPermissions.GetForUser(902) })),
			("education resources",() => Show(EduResources.SelectAll())),
			("EHR provider keys",() => Show(EhrProvKeys.GetAllKeys())+Show(EhrProvKeys.GetKeysByFLName("SAMPLETON","ann"))+EhrProvKeys.HasProvHadKey("sampleton","Ann")+EhrProvKeys.HasProvHadKey("sample","Ann")+EhrProvKeys.HasEhrKeys()),
			("EHR triggers",() => Show(EhrTriggers.GetAll())),
			("evaluations",() => Show(EvaluationDefs.GetAllByCourse(0),"EvaluationDefNum","EvalTitle","CourseID")+"\n"+Show(EvaluationDefs.GetAllByCourse(901),"EvaluationDefNum","EvalTitle","CourseID")
				+Show(new[] { EvaluationDefs.GetOne(902) })),
			("evaluation criteria",() => Show(EvaluationCriterionDefs.GetAvailableCriterionDefs())+Show(EvaluationCriterionDefs.GetAllForEvaluationDef(901))),
			("grading scales",() => Show(GradingScales.RefreshList())+Show(new[] { GradingScales.GetOne(902) })+GradingScales.IsDupicateDescription(new GradingScale { Description="SAMPLE scale" })
				+GradingScales.IsDupicateDescription(new GradingScale { GradingScaleNum=901,Description="Sample scale" })),
			("grades",() => Show(GradingScaleItems.Refresh(901))+Show(GradingScaleItems.GetForScales(new List<long> { 902,901 }))+Show(GradingScales.GetMany(new List<long> { 902,999 }))),
			("exchange by clinic",() => Show(HieClinics.Refresh())+Show(HieClinics.GetAllEnabled())),
			("OIDs",() => Show(OIDInternals.GetAll())+Show(new[] { OIDInternals.GetForType(IdentifierType.Patient) })),
			("reminder rules",() => Show(ReminderRules.SelectAll())),
			("requirements",() => Show(new[] { ReqNeededs.GetReq(901),ReqNeededs.GetReq(999) })+Show(ReqNeededs.GetListFromDb())+ReqStudents.InUseBy(901)+ReqStudents.InUseBy(999)),
			("contacts",() => Show(Contacts.Refresh(901))),
			("counties",() => Sorted(Show(Counties.Refresh("SAMPLE")))+Show(Counties.GetAll())+string.Join(",",Counties.GetListNames())+Counties.GetNameProblem("elan",0)+Counties.GetNameProblem("New",0)),
			("pharmacies of clinics",() => Show(PharmClinics.GetPharmClinicsForPharmacy(901))+Show(new[] { PharmClinics.GetOneForPharmacyAndClinic(901,802) })+Show(PharmClinics.GetPharmClinicsForPharmacies(new List<long> { 902,901 }))),
			("questions",() => Show(QuestionDefs.Refresh())),
			("quick buttons",() => Sorted(Show(ProcButtonQuicks.GetAll()))),
			("discount plans",() => Show(DiscountPlans.GetAll(includeHidden:false))+Show(DiscountPlans.GetPlans())+Show(new[] { DiscountPlans.GetPlan(902) })+Show(DiscountPlans.GetDiscountPlansByPlanNum(new List<long> { 903,901 }))),
			("patients of the discount plans",() => {
				string text=Show(DiscountPlans.GetAllWithCounts(includeHidden:false,out List<DiscountPlans.CountPerPlan> listCountPerPlan));
				return text+string.Join(",",listCountPerPlan.Where(x => x.Count>0).Select(x => x.DiscountPlanNum+":"+x.Count))+DiscountPlans.GetPatCountForPlan(901)
					+string.Join(";",DiscountPlans.GetPatNamesForPlan(901).Distinct().OrderBy(x => x,StringComparer.Ordinal));//as the windows
			}),
			("groups of a fee schedule",() => Show(FeeSchedGroups.GetAll())+Show(FeeSchedGroups.GetAllForFeeSched(901))+Show(FeeSchedGroups.GetListFeeSchedGroups(new List<long> { 902 }))
				+Show(new[] { FeeSchedGroups.GetOneForFeeSchedAndClinic(901,802),FeeSchedGroups.GetOneForFeeSchedAndClinic(901,8) })),
			("notes of a fee schedule",() => Show(FeeSchedNotes.GetForFeeSched(901).Take(3))),
			("laboratories",() => Show(Laboratories.Refresh())+Show(new[] { Laboratories.GetOne(902) })+Show(Laboratories.GetMany(new List<long> { 901,903 }))+Show(LabTurnarounds.GetForLab(901))),
			("payment plan templates",() => Show(PayPlanTemplates.GetAll())+Show(PayPlanTemplates.GetMany(802))),
			("payment terminals",() => Show(PayTerminals.Refresh(801).OrderBy(x => x.PayTerminalNum))),
			("suppliers",() => Show(Suppliers.GetAll())+Show(new[] { Suppliers.GetOne(901) })),
			//counts and uses
			("providers with patients",() => Show(Providers.RefreshStandard(canShowPatCount:true),_arrayProviderColumns)),
			("providers",() => Show(Providers.RefreshStandard(canShowPatCount:false),_arrayProviderColumns.SkipLast(2).ToArray())),
			("students",() => Show(Providers.RefreshForDentalSchool(901,"","","",selectInstructors:false,selectAll:false,isPatCountShown:true),_arraySchoolColumns)),
			("instructors",() => Show(Providers.RefreshForDentalSchool(0,"","","",selectInstructors:true,selectAll:false,isPatCountShown:true),_arraySchoolColumns)),
			("all by name and number",() => Show(Providers.RefreshForDentalSchool(0,"E","a","90",selectInstructors:false,selectAll:true,isPatCountShown:true),_arraySchoolColumns)),
			("uses of a provider",() => Providers.CountUses(902).ToString()),
			("patients of the clinics",() => string.Join(",",Clinics.GetListClinicPatientCount().Concat(Clinics.GetListClinicPatientCount(isAllStatuses:true)).Select(x => x.ClinicNum+":"+x.Count))+" "+Clinics.GetPatientCount(801)
				+" "+Clinics.GetPatientCount(802)),
			("patients of primary providers",() => string.Join(",",Patients.GetCountsByPriProv(new List<long> { 901,904 }).Select(x => x.Key+":"+x.Value))),
			("subscribers of a carrier",() => string.Join(";",Carriers.DependentPlans(new Carrier { CarrierNum=901 }))),
			("who has a medication",() => {
				(List<string> listNames,List<string> listNamesAllergy)=Medications.GetPatNamesUsing(901);
				return string.Join(";",listNames)+"/"+string.Join(";",listNamesAllergy)+"/"+Medications.CountPats(901);
			}),
			("medications in use",() => string.Join(",",Medications.GetAllInUseMedicationNums().OrderBy(x => x))),
			("patients of a referral source",() => {
				(List<string> listTo,List<string> listFrom)=RefAttaches.GetPatsToAndFrom(901);
				return string.Join(";",listTo.OrderBy(x => x,StringComparer.Ordinal))+"/"+string.Join(";",listFrom.OrderBy(x => x,StringComparer.Ordinal))+"/"+Referrals.CountReferralAttach(901);
			}),
			("recalls of a type",() => Recalls.GetCountForType(1)+","+Recalls.GetCountForType(99)),
			("a field of the ortho chart",() => OrthoCharts.IsInUse("Sample field")+","+OrthoCharts.IsInUse("Other")),
			("uses of a fee schedule",() => {
				(int countPlans,List<string> listPatNames)=InsPlans.GetFeeSchedUses(901);
				return countPlans+":"+string.Join(";",listPatNames.OrderBy(x => x,StringComparer.Ordinal));
			}),
			("carriers",() => Show(Carriers.GetBigList(false,false,"","",""),_arrayCarrierColumns)+"\n"+Show(Carriers.GetBigList(false,true,"SAMPLE","",""),_arrayCarrierColumns)+"\n"
				+Show(Carriers.GetBigList(false,true,"","55-0107","234"),_arrayCarrierColumns)),
			//plans of the same carrier and employer are in no order in the database, and by their group number from the service
			("insurance plans",() => string.Join("\n\n",new[] { InsPlans.GetBigList(false,"","","","","","",false,true),InsPlans.GetBigList(true,"","","","","","",true,false),
				InsPlans.GetBigList(false,"works","sample","group","g1","901","",false,true) }.Select((x,i) => (i==1 ? Show(x,"EmpName","CarrierName") : Show(x,"CarrierName"))+"\n"+Sorted(Show(x,_arrayPlanColumns))))+InsPlans.UnusedGetCount()),
			("plans by their fee schedule",() => string.Join("\n\n",new[] { InsPlans.GetListFeeCheck("","",0,0,FeeScheduleType.Normal),InsPlans.GetListFeeCheck("sample","another",0,901,FeeScheduleType.OutNetwork),
				InsPlans.GetListFeeCheck("","",901,0,FeeScheduleType.CoPay),InsPlans.GetListFeeCheck("","",0,902,FeeScheduleType.ManualBlueBook),InsPlans.GetListFeeCheck("","",0,0,FeeScheduleType.Normal,"p"),
				InsPlans.GetListFeeCheck("","",0,0,FeeScheduleType.Normal,"") }.Select(x => Show(x,"PlanNum","GroupName","GroupNum","CopayFeeSched","EmpName","CarrierName","EmployerNum","CarrierNum","FeeSchedName",
				"PlanType","IsBlueBookEnabled","feeSched")))),
			("fees of a code",() => Show(Fees.GetFeesForCodeNoOverrides(911).OrderBy(x => x.FeeNum))+"/"+Show(Fees.GetFeesForCode(911).OrderBy(x => x.FeeNum))+"/"
				+Show(Fees.GetFeesForCode(911,new List<long> { 0,801 }).OrderBy(x => x.FeeNum))),
			("fees of the Procedure Codes list",() => Show(Fees.GetListForSchedsAndClinics(901,new List<long> { 801 },902,902).OrderBy(x => x.FeeNum))+"/"+Show(Fees.GetListForSchedsAndClinics(902).OrderBy(x => x.FeeNum))
				+Fees.GetCountByFeeSchedNum(901)),
			("clock events of a period",() => Show(ClockEvents.GetAllForPeriod(new DateTime(2031,3,2),new DateTime(2031,3,9)).OrderBy(x => x.ClockEventNum))),
			("requirements of a student",() => Show(ReqStudents.RefreshOneStudent(902),"appointment","course","done","patient","ReqStudentNum","requirement")),
			("requirements of an appointment",() => Show(ReqStudents.GetForAppt(901))+"/"+Show(ReqStudents.GetForAppt(999))+"/"+Show(ReqStudents.GetForCourseClass(901,901),"Descript","ReqNeededNum")+"/"
				+Show(ReqStudents.GetForCourseClass(902,901),"Descript","ReqNeededNum")+Show(ReqStudents.GetForCourseClass(0,901),"Descript","ReqNeededNum")+"/"+Show(ReqStudents.GetForCourseClass(0,0),"Descript","ReqNeededNum")),
			("evaluations of the students",() => string.Join("\n/",new[] { ("2031-03-01","2031-03-04","","",0L,0L,0L),("2031-03-02","2031-03-02","","",0L,0L,0L),("2031-01-01","2031-12-31","ZET","",0L,0L,0L),("2031-01-01","2031-12-31","emile","a",0L,0L,0L),
				("2031-01-01","2031-12-31","","",902L,0L,0L),("2031-01-01","2031-12-31","","",0L,901L,0L),("2031-01-01","2031-12-31","","",0L,999L,0L),("2031-01-01","2031-12-31","","",0L,0L,901L),("2030-01-01","2030-12-31","","",0L,0L,0L) }
				.Select(x => Show(Evaluations.GetFilteredList(DateTime.Parse(x.Item1,CultureInfo.InvariantCulture),DateTime.Parse(x.Item2,CultureInfo.InvariantCulture),x.Item3,x.Item4,x.Item5,x.Item6,x.Item7),
					"EvaluationNum","EvalTitle","DateEval","StudentNum","InstructNum","LName","FName","CourseID","Description","OverallGradeShowing")))),
			("one evaluation",() => Show(new[] { Evaluations.GetOne(901),Evaluations.GetOne(999) })+Show(EvaluationCriterions.Refresh(901).OrderBy(x => x.EvaluationCriterionNum))),
			("students with evaluations",() => AsBoth(() => string.Join("/",new[] { (new List<long>(),new List<long>()),(new List<long> { 901 },new List<long> { 904 }),(new List<long> { 999 },new List<long>()),(new List<long>(),new List<long> { 901 }) }
				.Select(x => Show(Evaluations.GetFilteredList(x.Item1,x.Item2),"StudentNum","LName","FName"))))),
			("scales in use",() => string.Join(",",new[] { 901,902,903 }.Select(x => GradingScales.IsInUseByEvaluation(new GradingScale { GradingScaleNum=x })))),
			("screenings",() => Show(ScreenGroups.Refresh(new DateTime(2031,3,2),new DateTime(2031,3,3)))+"/"+Show(new[] { ScreenGroups.GetScreenGroup(901),ScreenGroups.GetScreenGroup(999) })+"/"+Show(Screens.GetScreensForGroup(901))+"/"
				+Show(new[] { Screens.GetOne(903),Screens.GetOne(999) })+"/"+Show(ScreenPats.GetForScreenGroup(901))),
			("a screening group's window",() => string.Join("/",new[] { 901L,902L }.Select(x => {
				OpenPmsDentalBusiness.Api.ImagesArea.ScreenGroupWindowData screenGroupWindowData=ScreenGroups.GetForWindow(x);
				return Show(screenGroupWindowData.ListScreenPats)+"\n"+Show(screenGroupWindowData.ListScreens)+"\n"+string.Join(";",screenGroupWindowData.DictNames.OrderBy(y => y.Key).Select(y => y.Key+" "+y.Value))+"\n"
					+string.Join(";",screenGroupWindowData.DictSheetPatNums.OrderBy(y => y.Key).Select(y => y.Key+" "+y.Value));
			}))),
			("students of a course",() => string.Join("/",new[] { 901L,902L }.Select(x => Show(ReqStudents.RefreshManyStudents(901,x),"donereq","totalreq","LName","FName","studentNum")))),
			("repeating charges to change",() => string.Join("/",new[] { (0L,"2031-01-01"),(901L,"0001-01-01"),(901L,"2031-01-05") }.Select(x => Show(RepeatCharges.GetRepeatChargesMulti(x.Item1,"S0001",12.35,
				DateTime.Parse(x.Item2,CultureInfo.InvariantCulture)).OrderBy(y => y.RepeatChargeNum))))),
			("names of patients",() => string.Join("/",OpenPmsDentalBusiness.Api.PatientsArea.NamesOfPatients.Get(new long[] { 902,901,902,0,999 }).OrderBy(x => x.PatNum).Select(x => x.PatNum+" "+x.GetNameLF()))),
			("CareCredit's numbers of the providers",() => string.Join(",",new[] { (901,801),(901,802),(901,0),(902,802),(902,801),(903,0) }.Select(x => CareCredit.GetMerchantStateByProv(x.Item1,x.Item2)))+";"
				+string.Join(",",ProviderClinics.GetProvNumsWithCareCreditMerchantNums(801))+";"+string.Join(",",ProviderClinics.GetProvNumsWithCareCreditMerchantNums().OrderBy(x => x))+";"
				+string.Join(";",new[] { (901,802),(901,801),(902,802),(903,802) }.Select(x => Ask(() => {
					CareCredit.CheckMerchantNumber(x.Item2,x.Item1,isProvOverride:true);
					return "usable";
				}))).Replace("Exception","")),
			("the program's versions",() => string.Join(",",UpdateHistories.GetAllNow().Concat(UpdateHistories.GetPreviousUpdateHistories(1)).Select(x => x.ProgramVersion+" "+x.DateTimeUpdated.ToString("s",CultureInfo.InvariantCulture)))),
			("commlog entries of a referral source",() => Show(Commlogs.GetForReferral(901))),
			("prescription templates",() => Show(RxDefs.Refresh())+Show(new[] { RxDefs.GetOne(902),RxDefs.GetOne(999) })),
			("out-of-network estimate rules",() => Show(InsBlueBookRules.GetAll())),
			("places of the mounts",() => Show(MountItemDefs.GetAll())+"/"+Show(MountItemDefGuides.GetForMountItemDefs(new List<long> { 901,903,999 }).OrderBy(x => x.MountItemDefNum))),
			("documents of a patient",() => Show(Documents.GetAllWithPat(901))+"/"+Show(Documents.GetAllWithPat(999))+"/"+Show(Documents.GetAllWithPat(0))),
			("tasks of a document",() => Show(TaskAttachments.GeyManyByDocNum(901).OrderBy(x => x.TaskAttachmentNum))+"/"+Show(TaskAttachments.GeyManyByDocNum(999))+"/"),
			("SSH host keys",() => Show(SshHostKeys.GetAll())+Show(new[] { SshHostKeys.GetForServer(" A.example.com",2222),SshHostKeys.GetForServer("c.example.com",22) })),
			("materials of the codes",() => Show(SupplyProcCodes.GetAll())+Show(SupplyProcCodes.GetForCodes(new List<long> { 911 }))+SupplyProcCodes.HasMaterials(912)+SupplyProcCodes.HasMaterials(913)
				+Show(Supplies.GetMany(new List<long> { 902,901 }).OrderBy(x => x.SupplyNum))),
			("clinics of the referral sources",() => Show(ReferralClinicLinks.GetAllForClinic(802))+Show(ReferralClinicLinks.GetAllForReferral(901))
				+string.Join(",",ReferralClinicLinks.GetReferralNumsOfOtherClinics(new List<long> { 801,803 }).OrderBy(x => x))+";"+string.Join(",",ReferralClinicLinks.GetReferralNumsOfOtherClinics(new List<long>()).OrderBy(x => x))),
			("a provider's numbers by clinic",() => Show(ProviderClinics.GetByProvNums(new List<long> { 902,901,0 }))+Show(ProviderClinics.GetByProvNumsAndClinicNum(new List<long> { 901 },801))
				+Show(ProviderClinics.GetByProvNumsAndClinicNum(new List<long> { 901,902 },802,true))+Show(ProviderClinics.GetByProvNumsAndClinicNums(new List<long> { 901,902 },new List<long> { 801,802 }))
				+Show(new[] { ProviderClinics.GetOne(901,801),ProviderClinics.GetOne(901,802),ProviderClinics.GetOneOrDefault(901,802) })+Show(ProviderClinics.GetListForProvider(901,new List<long> { 801 }))
				+Show(ProviderClinics.GetListForProvider(901))+ProviderClinics.GetDEANum(901,801)+ProviderClinics.GetDEANum(903)+ProviderClinics.GetStateWhereLicensed(901,802)
				+ProviderClinics.GetStateLicenseForProv(901,"CA",801)+ProviderClinics.GetStateLicenseForProv(901,"ca",802,true)+ProviderClinics.GetStateLicenseForProv(901,"OR",801)),
			("definitions linked to a record",() => string.Join("/",new[] { DefLinkType.ClinicSpecialty,DefLinkType.AppointmentType,DefLinkType.Operatory,DefLinkType.BlockoutType,DefLinkType.RecallType }
					.Select(x => Show(DefLinks.GetDefLinksByType(x))))+Show(DefLinks.GetDefLinksByType(DefLinkType.ClinicSpecialty,911))+Show(DefLinks.GetDefLinksForClinicSpecialties(802))
				+Show(DefLinks.GetDefLinksByTypeAndDefs(DefLinkType.Operatory,new List<long> { 913 }))+Show(DefLinks.GetForPatsAndType(new List<long> { 901,902 }))
				+Show(new[] { DefLinks.GetOneByFKey(901,DefLinkType.Patient),DefLinks.GetOneByFKey(902,DefLinkType.Patient) })),
			("the tabs of the graphic reports",() => string.Join("/",new[] { "Default","SAMPLE","none" }.Select(x => DashboardLayouts.GetDashboardLayout(x))
				.Select(x => string.Join("\n",x.Select(y => string.Join("|",y.DashboardLayoutNum,y.UserNum,y.UserGroupNum,y.DashboardTabName,y.DashboardTabOrder,y.DashboardRows,y.DashboardColumns,y.DashboardGroupName)
					+string.Concat(y.Cells.Select(z => "\n  "+string.Join("|",z.DashboardCellNum,z.DashboardLayoutNum,z.CellRow,z.CellColumn,z.CellType,z.CellSettings,z.LastQueryTime.ToString("s",CultureInfo.InvariantCulture),
						z.LastQueryData,z.RefreshRateSeconds)))))))),
			("claims sent just now, and those of which nobody knows",() => string.Join(",",OpenPmsDentalBusiness.Etranss.GetClaimNumsSentWithin(new List<long> { 901,902,999 },60).OrderBy(x => x))+"/"
				+string.Join(",",OpenPmsDentalBusiness.Etranss.GetClaimNumsSentWithin(new List<long> { 901,902,999 },60,EtransType.ClaimPrinted))+"/"
				+string.Join(",",OpenPmsDentalBusiness.Eclaims.UnconfirmedSends.GetForClaims(new List<long> { 901,902,999 }).Select(x => x.Key+" "+x.Value.ToString("s",CultureInfo.InvariantCulture)))),
			("a claim's custom tracking",() => Show(ClaimTrackings.RefreshForClaim(ClaimTrackingType.StatusHistory,901).OrderBy(x => x.ClaimTrackingNum))+"/"+Show(ClaimTrackings.GetForClaim(901).OrderBy(x => x.ClaimTrackingNum))
				+ClaimTrackings.GetForClaim(999).Count+ClaimTrackings.GetForClaim(0).Count),
			("insurance payments, and how claims were sent",() => Show(new[] { ClaimPayments.GetOne(901),ClaimPayments.GetOne(999),ClaimPayments.GetOne(0) })
				+"/"+Show(OpenPmsDentalBusiness.Eclaims.OpenPmsApiClaimDelivery.GetHistoryForClaims(new List<long> { 902,901,901,0,999 }).OrderBy(x => x.EtransNum))
				+OpenPmsDentalBusiness.Eclaims.OpenPmsApiClaimDelivery.GetHistoryForClaims(new List<long>()).Count),
			("messages and lights",() => Show(SigMessages.RefreshCurrentButState())+"/"+Show(SigMessages.GetSigMessagesSinceDateTime(new DateTime(2031,3,3)))+"/"+Show(SigMessages.GetSigMessagesSinceDateTime(new DateTime(2031,3,1)))
				+"/"+Show(SigMessages.GetSigMessages(new List<long> { 902,901,999 }).OrderBy(x => x.SigMessageNum))+SigMessages.GetSigMessages(new List<long>()).Count),
			("a patient's name",() => string.Join("/",new long[] { 901,902,999,0 }.Select(x => NamesOfPatients.GetOne(x)).Select(x => x.GetNameLF()+"|"+x.GetNameFL()+"|"+x.GetNameLFnoPref()))),
			("HL7 messages",() => Show(HL7Msgs.GetHL7Msgs(new DateTime(2031,3,2),new DateTime(2031,3,2),0,0))+"/"+Show(HL7Msgs.GetHL7Msgs(DateTime.MinValue,new DateTime(2031,3,3),901,0))+"/"
				+Show(HL7Msgs.GetHL7Msgs(DateTime.MinValue,new DateTime(2031,3,3),0,2))+"/"+Show(HL7Msgs.GetHL7Msgs(DateTime.MinValue,DateTime.MinValue,0,0))+Show(new[] { HL7Msgs.GetOne(901),HL7Msgs.GetOne(999) })),
			("code systems",() => Show(CodeSystems.GetForCurrentVersion(true))),
			("SNOMED CT",() => Show(Snomeds.GetByCodeOrDescription("SAMPLE"))+"/"+Show(Snomeds.GetByCodeOrDescription(""))+"/"+Show(Snomeds.GetByCodeOrDescription("3"))+"/"+Show(Snomeds.GetByCodes("900003,900001, 900002,"))
				+Show(new[] { Snomeds.GetByCode("900002"),Snomeds.GetByCode("9000"),Snomeds.GetByCode("") })+Snomeds.GetCodeAndDescription("900001")+Snomeds.GetCodeAndDescription("9")+Snomeds.CodeExists("900003")
				+Snomeds.CodeExists("1")+Snomeds.HasCodes()),
			("LOINC",() => Show(Loincs.GetBySearchString("sample"))+"/"+Show(Loincs.GetBySearchString("-1"))+"/"+Show(Loincs.GetBySearchString("9"))+"/"+Show(Loincs.GetForCodeList("9003-3,9001-1"))+Show(new[] { Loincs.GetByCode("9002-2"),Loincs.GetByCode("9") })
				+Loincs.CodeExists("9001-1")),
			("RxNorm",() => Show(RxNorms.GetListByCodeOrDesc("tablet sampl",false,false))+"/"+Show(RxNorms.GetListByCodeOrDesc("777",false,false))+"/"+Show(RxNorms.GetListByCodeOrDesc("samplol",false,true))+"/"
				+Show(RxNorms.GetListByCodeOrDesc("777",true,false))+"/"+Show(RxNorms.GetListByCodeOrDesc("ZAMPLIN tablet",true,false))+"/"+Show(RxNorms.GetListByCodeOrDesc("",false,true))
				+Show(new[] { RxNorms.GetByRxCUI("777"),RxNorms.GetByRxCUI("0") })+RxNorms.GetDescByRxCui("777")+RxNorms.GetMmslCodeByRxCui("777")+RxNorms.GetMmslCodeByRxCui("778")
				+Show(MedicationPats.GetForRxCuis(new List<string> { "777","778" }))),
			("ICD-10, CPT, HCPCS",() => Show(Icd10s.GetBySearchText("sample z90.  "))+"/"+Show(Icd10s.GetBySearchText(""))+Show(Icd10s.GetByCodes(new List<string> { "Z90.1","Z90.2" }))
				+Show(new[] { Icd10s.GetByCode("Z90") })+Icd10s.CodeExists("Z9")+"/"+Show(Cpts.GetBySearchText("visit 9000"))+Show(new[] { Cpts.GetByCode("90001") })+Cpts.CodeExists("9")+"/"
				+Show(Hcpcses.GetBySearchText("item sample"))+Show(new[] { Hcpcses.GetByCode("S9001"),Hcpcses.GetByCode("S9") })+Hcpcses.CodeExists("S9002")),
			("a patient field",() => PatFields.IsFieldNameInUse("Sample field")+","+PatFields.IsFieldNameInUse("Other")),
			("a problem",() => DiseaseDefs.IsDiseaseDefInUse(901)+","+DiseaseDefs.IsDiseaseDefInUse(999)+","+DiseaseDefs.GetPatientCount(901)+","+DiseaseDefs.GetPatientCount(999)),
			("fields of the ortho charts",() => string.Join(",",OrthoCharts.GetDistinctFieldNames())),
			("settings of the supplies",() => Show(SupplySettings.GetForSupplies(new List<long> { 901 }))+"/"+Show(SupplySettings.GetForSupplies(new List<long> { 901,902 }))+"/"+Show(SupplySettings.GetForSupplies(new List<long> { 902 }))+"/"
				+Show(SupplySettings.GetAll())+"/"+SupplySettings.GetForSupply(902).IsLotTracked),
			("dunning messages",() => string.Join("/",new[] { null,new List<long>(),new List<long> { 801,-2 },new List<long> { 999 } }.Select(x => Show(Dunnings.Refresh(x))))),
			("certifications",() => Show(Certs.GetAllForCategory(901))+"/"+Show(Certs.GetAllForCategory(903))+"/"+Show(new[] { Certs.GetOne(902),Certs.GetOne(999) })),
			("procedure codes of the auto notes",() => string.Join(";",AutoNoteProcCodes.GetAll().Select(x => x.AutoNoteNum+" "+x.ProcCodes))+";"+AutoNoteProcCodes.GetForAutoNote(903)+AutoNoteProcCodes.GetForAutoNote(902)),
			("codes of a procedure button",() => string.Join(";",ProcButtonItemVisits.GetCodeVisitsForButton(901).Select(x => x.CodeNum+" "+x.Visit))),
			("schedules of two years",() => Show(Schedules.GetTwoYearPeriod(new DateTime(2031,1,1)).OrderBy(x => x.ScheduleNum))),
			("holidays",() => string.Join("/",new[] { 0L,801L,802L }.Select(x => string.Join(",",Schedules.GetHolidays(new DateTime(2031,3,1),new DateTime(2031,3,31),x).OrderBy(y => y).Select(y => y.Day))))
				+" "+LabTurnarounds.ComputeDueDate(new DateTime(2031,3,3),1).ToString("yyyy-MM-dd HH",CultureInfo.InvariantCulture)//the 4th is a holiday
				+" "+LabTurnarounds.ComputeDueDate(new DateTime(2031,2,28),20).ToString("yyyy-MM-dd HH",CultureInfo.InvariantCulture)),
			("an account that is in use",() => JournalEntries.IsInUse(901)+","+JournalEntries.IsInUse(902)),
			("benefits of the code groups",() => string.Join(";",CodeGroupResets.GetBenefitCounts().OrderBy(x => x.Key).Select(x => x.Key+" "+x.Value))),
			("fees of one schedule, clinic and provider",() => string.Join("/",new[] { (901L,0L,0L),(901L,801L,0L),(901L,0L,902L),(903L,0L,0L) }.Select(x => Show(Fees.GetListExactAllDates(x.Item1,x.Item2,x.Item3))))),
			("names of users",() => string.Join(",",Userods.IsUserNameUnique("ANNA",0,false),Userods.IsUserNameUnique("anna",901,false),Userods.IsUserNameUnique("central sample",0,true),Userods.IsUserNameUnique("central sample",0,false),
				Userods.IsUserNameUnique("anna",0,false,true),Userods.IsUserNameUnique("",0,false),Userods.HasUsersForCEMTNoCache())),
			("users whose Windows accounts are linked here",() => string.Join(",",WindowsAccountList.GetUserods().Select(x => x.UserNum).OrderBy(x => x))),
		};
		#endregion The questions

		#region The service's side
		///<summary>What the service would answer, out of the same rows, by the words of its specification.</summary>
		private AreaKit MakeKit() {
			AreaKit areaKit=new AreaKit(ApiArea.SetupLists);
			_areaKit=areaKit;
			void Store<T>(List<T> listRows) where T:TableBase {
				ApiRowTable apiRowTable=ApiRowTables.Get<T>();
				listRows.ForEach(x => areaKit.Rows.AddStored(apiRowTable,ClinicalKit.ToJson(x)));
			}
			Store(OpenPmsDentalBusiness.Crud.AllergyDefCrud.SelectMany("SELECT * FROM allergydef"));
			Store(OpenPmsDentalBusiness.Crud.CDSPermissionCrud.SelectMany("SELECT * FROM cdspermission"));
			Store(OpenPmsDentalBusiness.Crud.EduResourceCrud.SelectMany("SELECT * FROM eduresource"));
			Store(OpenPmsDentalBusiness.Crud.EhrProvKeyCrud.SelectMany("SELECT * FROM ehrprovkey"));
			Store(OpenPmsDentalBusiness.Crud.EhrTriggerCrud.SelectMany("SELECT * FROM ehrtrigger"));
			Store(OpenPmsDentalBusiness.Crud.EvaluationDefCrud.SelectMany("SELECT * FROM evaluationdef"));
			Store(OpenPmsDentalBusiness.Crud.EvaluationCriterionDefCrud.SelectMany("SELECT * FROM evaluationcriteriondef"));
			Store(OpenPmsDentalBusiness.Crud.GradingScaleCrud.SelectMany("SELECT * FROM gradingscale"));
			Store(OpenPmsDentalBusiness.Crud.GradingScaleItemCrud.SelectMany("SELECT * FROM gradingscaleitem"));
			Store(OpenPmsDentalBusiness.Crud.HieClinicCrud.SelectMany("SELECT * FROM hieclinic"));
			Store(OpenPmsDentalBusiness.Crud.OIDInternalCrud.SelectMany("SELECT * FROM oidinternal"));
			Store(OpenPmsDentalBusiness.Crud.ReminderRuleCrud.SelectMany("SELECT * FROM reminderrule"));
			Store(OpenPmsDentalBusiness.Crud.ReqNeededCrud.SelectMany("SELECT * FROM reqneeded"));
			Store(OpenPmsDentalBusiness.Crud.ReqStudentCrud.SelectMany("SELECT * FROM reqstudent"));
			Store(OpenPmsDentalBusiness.Crud.EvaluationCrud.SelectMany("SELECT * FROM evaluation"));
			Store(OpenPmsDentalBusiness.Crud.ScreenGroupCrud.SelectMany("SELECT * FROM screengroup"));
			Store(OpenPmsDentalBusiness.Crud.ScreenCrud.SelectMany("SELECT * FROM screen"));
			Store(OpenPmsDentalBusiness.Crud.ScreenPatCrud.SelectMany("SELECT * FROM screenpat"));
			Store(OpenPmsDentalBusiness.Crud.ContactCrud.SelectMany("SELECT * FROM contact"));
			Store(OpenPmsDentalBusiness.Crud.CountyCrud.SelectMany("SELECT * FROM county"));
			Store(OpenPmsDentalBusiness.Crud.PharmClinicCrud.SelectMany("SELECT * FROM pharmclinic"));
			Store(OpenPmsDentalBusiness.Crud.QuestionDefCrud.SelectMany("SELECT * FROM questiondef"));
			Store(OpenPmsDentalBusiness.Crud.ProcButtonQuickCrud.SelectMany("SELECT * FROM procbuttonquick"));
			Store(OpenPmsDentalBusiness.Crud.DiscountPlanCrud.SelectMany("SELECT * FROM discountplan"));
			Store(OpenPmsDentalBusiness.Crud.FeeSchedGroupCrud.SelectMany("SELECT * FROM feeschedgroup"));
			Store(OpenPmsDentalBusiness.Crud.FeeSchedNoteCrud.SelectMany("SELECT * FROM feeschednote"));
			Store(OpenPmsDentalBusiness.Crud.LaboratoryCrud.SelectMany("SELECT * FROM laboratory"));
			Store(OpenPmsDentalBusiness.Crud.LabTurnaroundCrud.SelectMany("SELECT * FROM labturnaround"));
			Store(OpenPmsDentalBusiness.Crud.PayPlanTemplateCrud.SelectMany("SELECT * FROM payplantemplate"));
			Store(OpenPmsDentalBusiness.Crud.PayTerminalCrud.SelectMany("SELECT * FROM payterminal"));
			Store(OpenPmsDentalBusiness.Crud.SupplierCrud.SelectMany("SELECT * FROM supplier"));
			Store(OpenPmsDentalBusiness.Crud.PatFieldCrud.SelectMany("SELECT * FROM patfield"));
			Store(OpenPmsDentalBusiness.Crud.DiseaseCrud.SelectMany("SELECT * FROM disease"));
			Store(OpenPmsDentalBusiness.Crud.FeeCrud.SelectMany("SELECT * FROM fee"));
			Store(OpenPmsDentalBusiness.Crud.CommlogCrud.SelectMany("SELECT * FROM commlog"));
			Store(OpenPmsDentalBusiness.Crud.RxDefCrud.SelectMany("SELECT * FROM rxdef"));
			Store(OpenPmsDentalBusiness.Crud.InsBlueBookRuleCrud.SelectMany("SELECT * FROM insbluebookrule"));
			Store(OpenPmsDentalBusiness.Crud.SshHostKeyCrud.SelectMany("SELECT * FROM sshhostkey"));
			Store(OpenPmsDentalBusiness.Crud.SupplyCrud.SelectMany("SELECT * FROM supply"));
			Store(OpenPmsDentalBusiness.Crud.SupplyProcCodeCrud.SelectMany("SELECT * FROM supplyproccode"));
			Store(OpenPmsDentalBusiness.Crud.ReferralClinicLinkCrud.SelectMany("SELECT * FROM referralcliniclink"));
			Store(OpenPmsDentalBusiness.Crud.ProviderClinicCrud.SelectMany("SELECT * FROM providerclinic"));
			Store(OpenPmsDentalBusiness.Crud.DefLinkCrud.SelectMany("SELECT * FROM deflink"));
			Store(OpenPmsDentalBusiness.Crud.HL7MsgCrud.SelectMany("SELECT * FROM hl7msg"));
			Store(OpenPmsDentalBusiness.Crud.ClaimTrackingCrud.SelectMany("SELECT * FROM claimtracking"));
			Store(OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.SelectMany("SELECT * FROM claimpayment"));
			Store(OpenPmsDentalBusiness.Crud.EtransCrud.SelectMany("SELECT * FROM etrans"));
			Store(OpenPmsDentalBusiness.Crud.CodeSystemCrud.SelectMany("SELECT * FROM codesystem"));
			Store(OpenPmsDentalBusiness.Crud.SnomedCrud.SelectMany("SELECT * FROM snomed"));
			Store(OpenPmsDentalBusiness.Crud.LoincCrud.SelectMany("SELECT * FROM loinc"));
			Store(OpenPmsDentalBusiness.Crud.RepeatChargeCrud.SelectMany("SELECT * FROM repeatcharge"));
			Store(OpenPmsDentalBusiness.Crud.PatientCrud.SelectMany("SELECT * FROM patient"));
			Store(OpenPmsDentalBusiness.Crud.Icd10Crud.SelectMany("SELECT * FROM icd10"));
			Store(OpenPmsDentalBusiness.Crud.CptCrud.SelectMany("SELECT * FROM cpt"));
			Store(OpenPmsDentalBusiness.Crud.HcpcsCrud.SelectMany("SELECT * FROM hcpcs"));
			Store(OpenPmsDentalBusiness.Crud.MedicationPatCrud.SelectMany("SELECT * FROM medicationpat"));
			Store(OpenPmsDentalBusiness.Crud.CertCrud.SelectMany("SELECT * FROM cert"));
			Store(OpenPmsDentalBusiness.Crud.DunningCrud.SelectMany("SELECT * FROM dunning"));
			Store(OpenPmsDentalBusiness.Crud.SupplySettingCrud.SelectMany("SELECT * FROM supplysetting"));
			Store(OpenPmsDentalBusiness.Crud.UserodCrud.SelectMany("SELECT * FROM userod"));
			Store(OpenPmsDentalBusiness.Crud.MountItemDefCrud.SelectMany("SELECT * FROM mountitemdef"));
			Store(OpenPmsDentalBusiness.Crud.MountItemDefGuideCrud.SelectMany("SELECT * FROM mountitemdefguide"));
			Store(OpenPmsDentalBusiness.Crud.DocumentCrud.SelectMany("SELECT * FROM document"));
			Store(OpenPmsDentalBusiness.Crud.TaskAttachmentCrud.SelectMany("SELECT * FROM taskattachment"));
			ServeSetupOfTheChart(areaKit);
			ServeInsurance(areaKit);
			ServeStudentAndClock(areaKit);
			ServeSchool(areaKit);
			ServeDrugsAndCareCredit(areaKit);
			//the discount plans with how many patients each has, the deleted and the deceased left out
			ApiRowTable apiRowTablePlans=ApiRowTables.Get<DiscountPlan>();
			const string PLAN_PATIENTS="FROM discountplansub JOIN patient ON patient.PatNum=discountplansub.PatNum WHERE PatStatus NOT IN (4,5) AND discountplansub.DiscountPlanNum=";
			foreach(JsonObject jsonObject in areaKit.Rows.GetAll(apiRowTablePlans)) {
				jsonObject["PatCount"]=PIn.Int(DataCore.GetScalar("SELECT COUNT(DISTINCT patient.PatNum) "+PLAN_PATIENTS+jsonObject["DiscountPlanNum"]!.ToJsonString()));
				areaKit.Rows.AddStored(apiRowTablePlans,jsonObject);
			}
			JsonArray jsonArrayPlanPatients=ToItems("SELECT DISTINCT patient.PatNum,LName,FName,MiddleI,Preferred "+PLAN_PATIENTS+"901 ORDER BY LName,FName,patient.PatNum");
			areaKit.Api.Serve(ApiOperations.ListDiscountPlanPatients,call => new JsonObject { ["Items"]=call.Values[0]=="901" ? jsonArrayPlanPatients.DeepClone() : new JsonArray() });
			//how many patients each has
			Dictionary<string,JsonArray> dictCounts=new[] { ("PriProv","PriProv"),("SecProv","SecProv"),("Clinic","ClinicNum") }.ToDictionary(x => x.Item1,x => new JsonArray(DataCore.GetTable(
				"SELECT "+x.Item2+" Num,PatStatus+0 PatStatus,COUNT(*) Count FROM patient GROUP BY "+x.Item2+",PatStatus ORDER BY "+x.Item2+",PatStatus").Rows.Cast<DataRow>().Select(y => (JsonNode?)new JsonObject {
					["By"]=x.Item1,["Num"]=PIn.Long(y["Num"].ToString()),["PatStatus"]=((PatientStatus)PIn.Int(y["PatStatus"].ToString())).ToString(),["Count"]=PIn.Int(y["Count"].ToString()) }).ToArray()));
			areaKit.Api.Serve(ApiOperations.CountPatientsBy,call => new JsonObject { ["Items"]=new JsonArray(call.Query["By"].Split(',').SelectMany(x => dictCounts[x]).Select(x => x!.DeepClone()).ToArray()) });
			JsonObject jsonObjectUses=new JsonObject { ["CountPatients"]=PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM patient WHERE PatStatus=0 AND (PriProv=902 OR SecProv=902)")),["CountClaims"]=0 };
			areaKit.Api.Serve(ApiOperations.CountProviderUses,call => jsonObjectUses.DeepClone());
			JsonArray jsonArrayMedications=new JsonArray(DataCore.GetTable("SELECT MedicationNum FROM medicationpat UNION SELECT MedicationNum FROM allergydef WHERE MedicationNum!=0 UNION SELECT MedicationNum FROM eduresource "
				+"WHERE MedicationNum!=0").Rows.Cast<DataRow>().Select(x => (JsonNode?)PIn.Long(x[0].ToString())).ToArray());
			areaKit.Api.Serve(ApiOperations.ListMedicationsInUse,call => new JsonObject { ["MedicationNums"]=jsonArrayMedications.DeepClone() });
			//who uses it
			const string NAMES="SELECT patient.PatNum,patient.LName,patient.FName,patient.MiddleI,patient.Preferred,COUNT(*) Times FROM patient JOIN ",
				GROUP=" GROUP BY patient.PatNum ORDER BY patient.LName,patient.FName,patient.PatNum";
			JsonArray jsonArrayFieldNames=new JsonArray(DataCore.GetTable("SELECT FieldName,COUNT(*) Count FROM orthochart GROUP BY FieldName ORDER BY FieldName").Rows.Cast<DataRow>()
				.Select(x => (JsonNode?)new JsonObject { ["FieldName"]=x["FieldName"].ToString(),["Count"]=PIn.Int(x["Count"].ToString()) }).ToArray());
			Dictionary<string,(string use,JsonArray items,int count)[]> dictUses=new Dictionary<string,(string,JsonArray,int)[]> {
				["Medication 901"]=new[] { MakeUse("Patients",NAMES+"medicationpat m ON m.PatNum=patient.PatNum WHERE m.MedicationNum=901"+GROUP),
					MakeUse("Allergies",NAMES+"allergy a ON a.PatNum=patient.PatNum JOIN allergydef d ON d.AllergyDefNum=a.AllergyDefNum WHERE d.MedicationNum=901"+GROUP) },
				["Carrier 901"]=new[] { MakeUse("Subscribers",NAMES+"inssub s ON s.Subscriber=patient.PatNum JOIN insplan p ON p.PlanNum=s.PlanNum WHERE p.CarrierNum=901"+GROUP) },
				["Referral 901"]=new[] { MakeUse("ReferredTo",NAMES+"refattach r ON r.PatNum=patient.PatNum WHERE r.ReferralNum=901 AND r.RefType=0"+GROUP),
					MakeUse("ReferredFrom",NAMES+"refattach r ON r.PatNum=patient.PatNum WHERE r.ReferralNum=901 AND r.RefType=1"+GROUP),
					MakeUse("Custom",NAMES+"refattach r ON r.PatNum=patient.PatNum WHERE r.ReferralNum=901 AND r.RefType=2"+GROUP),
					MakeUse("Patients",NAMES+"refattach r ON r.PatNum=patient.PatNum WHERE r.ReferralNum=901"+GROUP) },
				["FeeSched 901"]=new[] { MakeUse("Patients",NAMES+"patient p ON p.PatNum=patient.PatNum WHERE patient.FeeSched=901 AND patient.PatStatus!=4"+GROUP),
					MakeNumber("Plans","SELECT COUNT(*) FROM insplan WHERE 901 IN (FeeSched,CopayFeeSched,AllowedFeeSched,ManualFeeSchedNum)") },
				["RecallType 1"]=new[] { MakeNumber("Recalls","SELECT COUNT(*) FROM recall WHERE RecallTypeNum=1") },
				["RecallType 99"]=new[] { MakeNumber("Recalls","SELECT COUNT(*) FROM recall WHERE RecallTypeNum=99") },
				["OrthoChartField Sample field"]=new[] { MakeNumber("Entries","SELECT COUNT(*) FROM orthochart WHERE FieldName='Sample field'") },
				["OrthoChartField Other"]=new[] { MakeNumber("Entries","SELECT COUNT(*) FROM orthochart WHERE FieldName='Other'") },
			};
			areaKit.Api.Serve(ApiOperations.ListRecordUses,call => {
				int offset=call.Query.TryGetValue("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0;
				int limit=Math.Min(LimitOfNames,call.Query.TryGetValue("Limit",out string? textLimit) ? int.Parse(textLimit,CultureInfo.InvariantCulture) : 200);
				if(call.Query["Kind"]=="OrthoChartField" && !call.Query.ContainsKey("FieldName")) {
					return new JsonObject { ["Uses"]=new JsonArray(),["FieldNames"]=jsonArrayFieldNames.DeepClone() };
				}
				return new JsonObject { ["Uses"]=new JsonArray(dictUses[call.Query["Kind"]+" "+(call.Query.TryGetValue("Num",out string? num) ? num : call.Query["FieldName"])]
					.Where(x => !call.Query.TryGetValue("Use",out string? use) || use==x.use).Select(x => (JsonNode?)new JsonObject { ["Use"]=x.use,["Count"]=x.count,
						["HasMore"]=limit>0 && x.items.Count>offset+limit,["Items"]=new JsonArray(x.items.Skip(offset).Take(limit).Select(y => y!.DeepClone()).ToArray()) }).ToArray()) };
			});
			return areaKit;
		}

		///<summary>These answers are asked of the database when they are first wanted, and kept: while the guard refuses every question to the database, they are there already.</summary>
		private static void ServeKept(AreaKit areaKit,ApiOperation apiOperation,Func<FakeSetupListsApi.Call,JsonNode?> func) {
			System.Collections.Concurrent.ConcurrentDictionary<string,string> dictAnswers=new System.Collections.Concurrent.ConcurrentDictionary<string,string>(StringComparer.Ordinal);
			areaKit.Api.Serve(apiOperation,call => JsonNode.Parse(dictAnswers.GetOrAdd(RowsOfPage+" "+string.Join(",",call.Values)+"?"+string.Join("&",call.Query.Select(x => x.Key+"="+x.Value)),
				x => func(call)!.ToJsonString())));
		}

		///<summary>The lists of carriers and plans, each question a statement of its own over the same rows, and the fees of a code.</summary>
		private static void ServeInsurance(AreaKit areaKit) {
			string Like(FakeSetupListsApi.Call call,string name,string column,string not="") => call.Query.TryGetValue(name,out string? text) ? " AND "+column+not+" LIKE '%"+POut.String(text)+"%'" : "";
			string Without(FakeSetupListsApi.Call call,string column) => call.Query.TryGetValue("WithHidden",out string? isWithHidden) && isWithHidden=="true" ? "" : " AND "+column+"=0";
			JsonObject ToPage(FakeSetupListsApi.Call call,string command,string[] arrayBools) {
				DataTable table=DataCore.GetTable(command);
				List<JsonObject> listRows=table.Rows.Cast<DataRow>().Select(x => new JsonObject(table.Columns.Cast<DataColumn>().Select(y => KeyValuePair.Create(y.ColumnName,
					ToNode(y.ColumnName,x[y].ToString()!,arrayBools.Contains(y.ColumnName)))))).ToList();
				int offset=call.Query.TryGetValue("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0,limit=call.Query.TryGetValue("Limit",out string? textLimit) ? Math.Min(RowsOfPage,int.Parse(textLimit,CultureInfo.InvariantCulture)) : RowsOfPage;
				return new JsonObject { ["Items"]=new JsonArray(listRows.Skip(offset).Take(limit).ToArray<JsonNode?>()),["Count"]=listRows.Count,["Next"]=listRows.Count>offset+limit ? "/api/v1/next" : null,
					["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },["ServerDateTime"]="2026-12-01T00:00:00Z" };
			}
			ServeKept(areaKit,ApiOperations.ListCarriersShown,call => ToPage(call,"SELECT CarrierNum,CarrierName,Phone,Address,Address2,City,State,Zip,ElectID,IsCDA,IsHidden,'\"e\"' ETag,"
				+"(SELECT COUNT(*) FROM insplan WHERE insplan.CarrierNum=carrier.CarrierNum) PlanCount FROM carrier WHERE 1"+Like(call,"CarrierName","CarrierName")+Like(call,"ElectID","ElectID")
				+(call.Query.TryGetValue("Phone",out string? phone) ? " AND REGEXP_REPLACE(Phone,'[^0-9]','') LIKE '%"+string.Concat(phone.Where(char.IsDigit))+"%'" : "")+Without(call,"IsHidden")
				+" ORDER BY CarrierName,CarrierNum",new[] { "IsCDA","IsHidden" }));
			ServeKept(areaKit,ApiOperations.ListInsPlansShown,call => {
				string column=(call.Query.TryGetValue("FeeSchedType",out string? feeSchedType) ? feeSchedType : "") switch { "OutNetwork" => "AllowedFeeSched","CoPay" => "CopayFeeSched","FixedBenefit" => "CopayFeeSched",
					"ManualBlueBook" => "ManualFeeSchedNum",_ => "FeeSched" };
				string planType=call.Query.TryGetValue("PlanType",out string? wordPlanType) ? " AND p.PlanType='"+wordPlanType switch { "PpoPercentage" => "p","CategoryPercentage" => "",_ => "?" }+"'" : "";
				return ToPage(call,"SELECT p.PlanNum,p.CarrierNum,CarrierName,c.Phone,c.Address,c.City,c.State,c.Zip,ElectID,NoSendElect,IsCDA,p.EmployerNum,EmpName,GroupNum,GroupName,PlanType,p.IsHidden,TrojanID,FeeSched,"
					+"CopayFeeSched,AllowedFeeSched,ManualFeeSchedNum,IsBlueBookEnabled,'\"e\"' ETag,(SELECT COUNT(DISTINCT Subscriber) FROM inssub s WHERE s.PlanNum=p.PlanNum) SubscriberCount,"
					+(call.Query.TryGetValue("CodeNum",out string? codeNum) ? "(SELECT ValueString FROM insplanpreference f WHERE f.PlanNum=p.PlanNum AND FKeyType=0 AND FKey="+codeNum+")" : "NULL")+" NoBillIns "
					+"FROM insplan p JOIN carrier c ON c.CarrierNum=p.CarrierNum LEFT JOIN employer e ON e.EmployerNum=p.EmployerNum WHERE 1"+Like(call,"CarrierName","CarrierName")
					+Like(call,"CarrierNameNot","CarrierName"," NOT")+Like(call,"EmpName","EmpName")+Like(call,"GroupName","GroupName")+Like(call,"GroupNum","GroupNum")+Like(call,"PlanNumHas","p.PlanNum")
					+Like(call,"TrojanID","TrojanID")+Without(call,"p.IsHidden")+planType+(call.Query.TryGetValue("FeeSchedNum",out string? feeSchedNum) ? " AND "+column+"="+feeSchedNum : "")
					+(call.Query.TryGetValue("FeeSchedNumNot",out string? feeSchedNumNot) ? " AND "+column+"!="+feeSchedNumNot : "")
					+" ORDER BY "+(call.Query.TryGetValue("OrderBy",out string? orderBy) && orderBy=="Employer" ? "EmpName IS NULL,EmpName,CarrierName" : "CarrierName,EmpName")+",GroupNum,p.PlanNum",
					new[] { "IsCDA","IsHidden","IsBlueBookEnabled" });
			});
			ServeKept(areaKit,ApiOperations.CountUnusedInsPlans,call => new JsonObject {
				["Count"]=PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM insplan LEFT JOIN inssub ON inssub.PlanNum=insplan.PlanNum WHERE IsHidden=0 AND InsSubNum IS NULL")) });
			areaKit.Api.Documents["/procedurecodes/911/Whole"]=new JsonObject { ["ProcedureCode"]=new JsonObject(),["Notes"]=new JsonArray(),["Fees"]=new JsonArray(OpenPmsDentalBusiness.Crud.FeeCrud.SelectMany(
				"SELECT * FROM fee f WHERE CodeNum=911 AND NOT EXISTS (SELECT * FROM fee n WHERE n.CodeNum=f.CodeNum AND n.FeeSched=f.FeeSched AND n.ClinicNum=f.ClinicNum AND n.ProvNum=f.ProvNum "
				+"AND n.DateEffective>f.DateEffective AND n.DateEffective<=CURDATE()) ORDER BY ClinicNum,ProvNum").Select(x => (JsonNode?)ClinicalKit.ToJson(x)).ToArray()) };
		}

		private static readonly string[] _arrayNumbers={ "CarrierNum","PlanNum","PlanCount","SubscriberCount" };
		private static readonly string[] _arrayNumbersOrNull={ "EmployerNum","FeeSched","CopayFeeSched","AllowedFeeSched","ManualFeeSchedNum" };

		///<summary>A value of a list row as the service writes it: a number that is not set, and the name of an employer that a plan does not have, are null.</summary>
		private static JsonNode? ToNode(string column,string text,bool isBool) {
			if(isBool) {
				return JsonValue.Create(text=="1");
			}
			if(_arrayNumbersOrNull.Contains(column)) {
				return OrNull(PIn.Long(text));
			}
			if(_arrayNumbers.Contains(column)) {
				return JsonValue.Create(PIn.Long(text));
			}
			if(column=="NoSendElect") {
				return JsonValue.Create(((NoSendElectType)PIn.Int(text)).ToString());
			}
			return text=="" && (column=="EmpName" || column=="NoBillIns") ? null : JsonValue.Create(text);
		}

		private static JsonNode? OrNull(long number) {
			return number==0 ? null : JsonValue.Create(number);
		}

		private static void ServeStudentAndClock(AreaKit areaKit) {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			ServeKept(areaKit,ApiRowTables.Get<SigMessage>().List!,call => new JsonObject { ["Items"]=new JsonArray(OpenPmsDentalBusiness.Crud.SigMessageCrud.SelectMany("SELECT * FROM sigmessage WHERE "
				+(call.Query.TryGetValue("SigMessageNums",out string? nums) ? "SigMessageNum IN("+POut.String(nums)+")" : call.Query.ContainsKey("Acknowledged") ? "AckDateTime<'1880-01-01'"
					: "(AckDateTime<'1880-01-01' OR MessageDateTime>='"+DateTimeOffset.Parse(call.Query["OpenOrSince"],CultureInfo.InvariantCulture).UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"' OR AckDateTime>='"
						+DateTimeOffset.Parse(call.Query["OpenOrSince"],CultureInfo.InvariantCulture).UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"')")
				+" ORDER BY SigMessageNum DESC").Select(x => (JsonNode?)ClinicalKit.ToJson(x)).ToArray()),["Next"]=null,["ServerDateTime"]="2031-03-03T00:00:00Z" });
			//in the order of the tabs, which is not the order of their numbers; the cells by their place
			ServeKept(areaKit,ApiOperations.GetDashboardGroup,call => new JsonObject { ["Items"]=new JsonArray(OpenPmsDentalBusiness.Crud.DashboardLayoutCrud.SelectMany("SELECT * FROM dashboardlayout "
				+"WHERE DashboardGroupName='"+POut.String(call.Values[0])+"' ORDER BY DashboardTabOrder").Select(x => (JsonNode?)new JsonObject { ["DashboardLayoutNum"]=x.DashboardLayoutNum,["UserNum"]=OrNull(x.UserNum),
					["UserGroupNum"]=OrNull(x.UserGroupNum),["DashboardTabName"]=x.DashboardTabName,["DashboardTabOrder"]=x.DashboardTabOrder,["DashboardRows"]=x.DashboardRows,["DashboardColumns"]=x.DashboardColumns,
					["DashboardGroupName"]=x.DashboardGroupName,["Cells"]=new JsonArray(DataCore.GetTable("SELECT * FROM dashboardcell WHERE DashboardLayoutNum="+POut.Long(x.DashboardLayoutNum)+" ORDER BY CellRow,CellColumn")
						.Rows.Cast<DataRow>().Select(y => (JsonNode?)new JsonObject { ["DashboardCellNum"]=PIn.Long(y["DashboardCellNum"].ToString()),["DashboardLayoutNum"]=x.DashboardLayoutNum,
							["CellRow"]=PIn.Int(y["CellRow"].ToString()),["CellColumn"]=PIn.Int(y["CellColumn"].ToString()),["CellType"]=y["CellType"].ToString(),["CellSettings"]=y["CellSettings"].ToString(),
							["LastQueryTime"]=PIn.DateT(y["LastQueryTime"].ToString()).Year<1880 ? null : PIn.DateT(y["LastQueryTime"].ToString()).ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture),
							["LastQueryData"]=y["LastQueryData"].ToString(),["RefreshRateSeconds"]=PIn.Int(y["RefreshRateSeconds"].ToString()) }).ToArray()) }).ToArray()) });
			ServeKept(areaKit,ApiOperations.ListStudentRequirements,call => new JsonObject { ["Items"]=new JsonArray(DataCore.GetTable("SELECT r.*,c.CourseID,a.AptDateTime,a.ProcDescript,p.LName,p.FName,p.MiddleI,p.Preferred "
				+"FROM reqstudent r LEFT JOIN schoolcourse c USING(SchoolCourseNum) LEFT JOIN appointment a ON a.AptNum=r.AptNum LEFT JOIN patient p ON p.PatNum=r.PatNum WHERE r.ProvNum="+call.Query["ProvNum"]
				+" ORDER BY CourseID,r.Descript,ReqStudentNum").Rows.Cast<DataRow>().Select(x => (JsonNode?)new JsonObject { ["ReqStudentNum"]=PIn.Long(x["ReqStudentNum"].ToString()),["ETag"]="\"e\"",
					["Descript"]=x["Descript"].ToString(),["SchoolCourseNum"]=PIn.Long(x["SchoolCourseNum"].ToString()),["CourseID"]=x["CourseID"].ToString(),
					["DateCompleted"]=PIn.Date(x["DateCompleted"].ToString()).Year<1880 ? null : PIn.Date(x["DateCompleted"].ToString()).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
					["PatNum"]=OrNull(PIn.Long(x["PatNum"].ToString())),["LName"]=x["LName"].ToString(),["FName"]=x["FName"].ToString(),["MiddleI"]=x["MiddleI"].ToString(),
					["Preferred"]=x["Preferred"].ToString(),["AptNum"]=OrNull(PIn.Long(x["AptNum"].ToString())),
					["AptDateTime"]=x.IsNull("AptDateTime") ? null : PIn.DateT(x["AptDateTime"].ToString()).ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture),["ProcDescript"]=x["ProcDescript"].ToString() })
				.ToArray()),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },["ServerDateTime"]="2026-12-01T00:00:00Z",["ProvNum"]=PIn.Long(call.Query["ProvNum"]) });
			//by the days asked for: the stand-in for rows knows only equality of a whole moment
			ServeKept(areaKit,ApiRowTables.Get<ClockEvent>().List!,call => new JsonObject { ["Items"]=new JsonArray(OpenPmsDentalBusiness.Crud.ClockEventCrud.SelectMany("SELECT * FROM clockevent WHERE DATE(TimeDisplayed1) BETWEEN '"
				+call.Query["DateStart"]+"' AND '"+call.Query["DateEnd"]+"'").Select(x => (JsonNode?)ClinicalKit.ToJson(x)).ToArray()),["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" });
		}

		///<summary>READS-SCHOOL. By days and by several numbers: statements of their own over the same rows.</summary>
		private static void ServeSetupOfTheChart(AreaKit areaKit) {
			foreach(AutoNote autoNote in OpenPmsDentalBusiness.Crud.AutoNoteCrud.SelectMany("SELECT * FROM autonote")) {//its procedure codes are a field of it
				JsonObject jsonObject=ClinicalKit.ToJson(autoNote);
				jsonObject["ProcCodes"]=DataCore.GetScalar("SELECT COALESCE(MAX(ProcCodes),'') FROM autonoteproccode WHERE AutoNoteNum="+autoNote.AutoNoteNum);
				areaKit.Rows.AddStored(ApiRowTables.Get<AutoNote>(),jsonObject);
			}
			ServeKept(areaKit,ApiRowTables.Get<Schedule>().List!,call => new JsonObject { ["Items"]=new JsonArray(OpenPmsDentalBusiness.Crud.ScheduleCrud.SelectMany("SELECT * FROM schedule WHERE SchedDate BETWEEN '"+call.Query["DateStart"]
				+"' AND '"+call.Query["DateEnd"]+"'").Select(x => (JsonNode?)ClinicalKit.ToJson(x)).ToArray()),["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" });
			ServeKept(areaKit,ApiOperations.GetProcButtonWhole,call => new JsonObject { ["ProcButtonNum"]=PIn.Long(call.Values[0]),["AutoCodeNums"]=new JsonArray(5),["Codes"]=new JsonArray(DataCore.GetTable(
				"SELECT i.CodeNum,v.Visit FROM procbuttonitem i LEFT JOIN procbuttonitemvisit v ON v.ProcButtonItemNum=i.ProcButtonItemNum WHERE i.CodeNum>0 AND i.ProcButtonNum="+call.Values[0]+" ORDER BY i.ItemOrder").Rows.Cast<DataRow>()
				.Select(x => (JsonNode?)new JsonObject { ["CodeNum"]=PIn.Long(x["CodeNum"].ToString()),["Visit"]=x["Visit"] is DBNull ? null : (JsonNode?)PIn.Int(x["Visit"].ToString()) }).ToArray()) });
			ServeKept(areaKit,ApiOperations.GetCodeGroupsReset,call => new JsonObject { ["Items"]=new JsonArray(DataCore.GetTable("SELECT CodeGroupNum,COUNT(*) CountBenefits FROM benefit WHERE CodeGroupNum>0 GROUP BY CodeGroupNum").Rows
				.Cast<DataRow>().Select(x => (JsonNode?)new JsonObject { ["CodeGroupNum"]=PIn.Long(x[0].ToString()),["CountBenefits"]=PIn.Int(x[1].ToString()) }).ToArray()) });
			ServeKept(areaKit,ApiOperations.GetAccountRegister,call => new JsonObject { ["Items"]=new JsonArray(DataCore.GetTable("SELECT JournalEntryNum FROM journalentry WHERE AccountNum="+call.Values[0]+" LIMIT "+call.Query["Limit"]).Rows
				.Cast<DataRow>().Select(x => (JsonNode?)new JsonObject { ["Kind"]="Entry" }).ToArray()) });
		}

		private static void ServeSchool(AreaKit areaKit) {
			ServeKept(areaKit,ApiOperations.ListClassRequirements,call => new JsonObject { ["Items"]=new JsonArray(DataCore.GetTable("SELECT p.ProvNum,p.LName,p.FName,COUNT(r.ReqStudentNum) Count,"
				+"COALESCE(SUM(r.DateCompleted>'1880-01-01'),0) CountCompleted FROM provider p LEFT JOIN reqstudent r ON r.ProvNum=p.ProvNum AND r.SchoolCourseNum="+call.Query["SchoolCourseNum"]
				+" WHERE p.SchoolClassNum="+call.Query["SchoolClassNum"]+" GROUP BY p.ProvNum ORDER BY p.LName,p.FName,p.ProvNum").Rows.Cast<DataRow>().Select(x => (JsonNode?)new JsonObject {
					["ProvNum"]=PIn.Long(x["ProvNum"].ToString()),["LName"]=x["LName"].ToString(),["FName"]=x["FName"].ToString(),["Count"]=PIn.Int(x["Count"].ToString()),["CountCompleted"]=PIn.Int(x["CountCompleted"].ToString()) }).ToArray()),
				["SchoolClassNum"]=PIn.Long(call.Query["SchoolClassNum"]),["SchoolCourseNum"]=PIn.Long(call.Query["SchoolCourseNum"]),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },["ServerDateTime"]="2026-12-01T00:00:00Z" });
			void ServeDays<T>(string dateColumn,string start,string end,Func<string,List<T>> funcSelect) where T:TableBase {
				ApiRowTable apiRowTable=ApiRowTables.Get<T>();
				ServeKept(areaKit,apiRowTable.List!,call => new JsonObject { ["Items"]=new JsonArray(funcSelect("SELECT * FROM "+apiRowTable.TableName+" WHERE "+string.Join(" AND ",call.Query.Where(x => x.Key!="Limit").Select(x =>
					x.Key==start ? dateColumn+">='"+x.Value+"'" : x.Key==end ? dateColumn+"<='"+x.Value+"'" : x.Key.EndsWith("Nums",StringComparison.Ordinal) ? x.Key.Substring(0,x.Key.Length-1)+" IN ("+x.Value+")" : x.Key+"="+x.Value)
					.DefaultIfEmpty("1"))+" ORDER BY 1").Select(x => (JsonNode?)ClinicalKit.ToJson(x)).ToArray()),["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" });
			}
			ServeDays("DateEval","DateStart","DateEnd",x => OpenPmsDentalBusiness.Crud.EvaluationCrud.SelectMany(x));
			ServeDays("SGDate","DateFrom","DateTo",x => OpenPmsDentalBusiness.Crud.ScreenGroupCrud.SelectMany(x));
			foreach(ScreenGroup screenGroup in OpenPmsDentalBusiness.Crud.ScreenGroupCrud.SelectMany("SELECT * FROM screengroup")) {
				string where=" WHERE ScreenGroupNum="+screenGroup.ScreenGroupNum;
				areaKit.Api.Documents["/screengroups/"+screenGroup.ScreenGroupNum+"/Edit"]=new JsonObject { ["Group"]=ClinicalKit.ToJson(screenGroup),["GroupETag"]="\"g\"",["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },
					["Patients"]=new JsonArray(OpenPmsDentalBusiness.Crud.ScreenPatCrud.SelectMany("SELECT * FROM screenpat"+where+" ORDER BY ScreenPatNum").Select(x => {
						JsonObject jsonObject=ClinicalKit.ToJson(x);
						jsonObject["Name"]=ToItems("SELECT PatNum,LName,FName,MiddleI,Preferred FROM patient WHERE PatNum="+x.PatNum).FirstOrDefault()?.DeepClone();
						jsonObject["Withheld"]=false;
						return (JsonNode?)jsonObject;
					}).ToArray()),
					["Screens"]=new JsonArray(OpenPmsDentalBusiness.Crud.ScreenCrud.SelectMany("SELECT * FROM screen"+where+" ORDER BY ScreenGroupOrder,ScreenNum").Select(x => {
						JsonObject jsonObject=ClinicalKit.ToJson(x);
						string patNumSheet=DataCore.GetScalar("SELECT MAX(PatNum) FROM sheet WHERE SheetNum="+x.SheetNum);
						jsonObject["SheetPatNum"]=patNumSheet=="" ? null : JsonValue.Create(PIn.Long(patNumSheet));
						return (JsonNode?)jsonObject;
					}).ToArray()) };
			}
			foreach(Evaluation evaluation in OpenPmsDentalBusiness.Crud.EvaluationCrud.SelectMany("SELECT * FROM evaluation")) {
				JsonObject jsonObject=ClinicalKit.ToJson(evaluation);
				jsonObject["Criterions"]=new JsonArray(OpenPmsDentalBusiness.Crud.EvaluationCriterionCrud.SelectMany("SELECT * FROM evaluationcriterion WHERE EvaluationNum="+evaluation.EvaluationNum).Select(x => (JsonNode?)ClinicalKit.ToJson(x)).ToArray());
				areaKit.Api.Documents["/evaluations/"+evaluation.EvaluationNum+"/Whole"]=jsonObject;
			}
			foreach(GradingScale gradingScale in OpenPmsDentalBusiness.Crud.GradingScaleCrud.SelectMany("SELECT * FROM gradingscale")) {
				JsonObject jsonObject=ClinicalKit.ToJson(gradingScale);
				jsonObject["Items"]=new JsonArray();
				jsonObject["IsInUse"]=DataCore.GetScalar("SELECT (SELECT COUNT(*) FROM evaluation WHERE GradingScaleNum="+gradingScale.GradingScaleNum+")+(SELECT COUNT(*) FROM evaluationcriterion WHERE GradingScaleNum="+gradingScale.GradingScaleNum+")")!="0";
				areaKit.Api.Documents["/gradingscales/"+gradingScale.GradingScaleNum+"/Whole"]=jsonObject;
			}
		}

		private static void ServeDrugsAndCareCredit(AreaKit areaKit) {
			ServeKept(areaKit,ApiRowTables.Get<RxNorm>().List!,call => {
				string where="1";
				if(call.Query.TryGetValue("Search",out string? search)) {
					string Has(string column,string text) => column+" LIKE '%"+POut.String(text)+"%'";
					string description=(call.Query.TryGetValue("SearchBy",out string? searchBy) ? searchBy : "Text")=="Words" ? string.Join(" AND ",search.Split(' ',StringSplitOptions.RemoveEmptyEntries)
						.Select(x => Has("Description",x))) : Has("Description",search);
					where=searchBy=="Exact" ? "(RxCui='"+POut.String(search)+"' OR Description='"+POut.String(search)+"')" : "("+Has("RxCui",search)+" OR ("+description+"))";
				}
				where+=(call.Query.TryGetValue("RxCui",out string? rxCui) ? " AND RxCui='"+POut.String(rxCui)+"'" : "")
					+(call.Query.TryGetValue("HasMmslCode",out string? hasMmslCode) ? " AND (MmslCode!='')="+hasMmslCode : "")
					+(call.Query.TryGetValue("HasDigits",out string? hasDigits) ? " AND (Description REGEXP '[0-9]')="+hasDigits : "");
				return new JsonObject { ["Items"]=new JsonArray(OpenPmsDentalBusiness.Crud.RxNormCrud.SelectMany("SELECT * FROM rxnorm WHERE "+where+" ORDER BY RxNormNum").Select(x => (JsonNode?)ClinicalKit.ToJson(x)).ToArray()),
					["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" };
			});
			ServeKept(areaKit,ApiOperations.ListCareCreditMerchants,call => new JsonObject { ["Items"]=new JsonArray(DataCore.GetTable("SELECT ProvNum,ClinicNum,CASE WHEN CareCreditMerchantId LIKE 'x%' THEN 'Closed' "
				+"WHEN CareCreditMerchantId REGEXP '^[0-9]{16}$' THEN 'Usable' ELSE 'Invalid' END State FROM providerclinic WHERE CareCreditMerchantId!='' ORDER BY ProvNum,ClinicNum").Rows.Cast<DataRow>().Select(x =>
				(JsonNode?)new JsonObject { ["ProvNum"]=PIn.Long(x["ProvNum"].ToString()),["ClinicNum"]=PIn.Long(x["ClinicNum"].ToString()),["State"]=x["State"].ToString() }).ToArray()) });
		}

		///<summary>The rows of one page of the lists of carriers and plans.</summary>
		private static int RowsOfPage { get; set; }=1000;

		///<summary>The names of one answer. More are asked for by their place.</summary>
		private static int LimitOfNames { get; set; }=1000;

		private static JsonArray ToItems(string command) {
			return new JsonArray(DataCore.GetTable(command).Rows.Cast<DataRow>().Select(x => {
				JsonObject jsonObject=new JsonObject { ["PatNum"]=PIn.Long(x["PatNum"].ToString()),["LName"]=x["LName"].ToString(),["FName"]=x["FName"].ToString(),["MiddleI"]=x["MiddleI"].ToString(),
					["Preferred"]=x["Preferred"].ToString() };
				if(x.Table.Columns.Contains("Times")) {
					jsonObject["Times"]=PIn.Int(x["Times"].ToString());
				}
				return (JsonNode?)jsonObject;
			}).ToArray());
		}

		private static (string,JsonArray,int) MakeUse(string use,string command) {
			JsonArray jsonArray=ToItems(command);
			return (use,jsonArray,jsonArray.Count);
		}

		private static (string,JsonArray,int) MakeNumber(string use,string command) {
			return (use,new JsonArray(),PIn.Int(DataCore.GetScalar(command)));
		}

		private static void SwitchListsOn() {
			ListsStandIn listsStandIn=ListsStandIn.MakeWithAll();
			listsStandIn.Set("Prefs",OpenPmsDentalBusiness.Crud.PrefCrud.SelectMany("SELECT * FROM preference").ToArray());
			listsStandIn.Set("Providers",OpenPmsDentalBusiness.Crud.ProviderCrud.SelectMany("SELECT * FROM provider ORDER BY ItemOrder").ToArray());
			listsStandIn.Set("Userods",OpenPmsDentalBusiness.Crud.UserodCrud.SelectMany("SELECT * FROM userod").ToArray());
			listsStandIn.Set("FeeScheds",OpenPmsDentalBusiness.Crud.FeeSchedCrud.SelectMany("SELECT * FROM feesched").ToArray());
			listsStandIn.Set("Operatories",OpenPmsDentalBusiness.Crud.OperatoryCrud.SelectMany("SELECT * FROM operatory").ToArray());
			listsStandIn.Set("AppointmentTypes",OpenPmsDentalBusiness.Crud.AppointmentTypeCrud.SelectMany("SELECT * FROM appointmenttype").ToArray());
			listsStandIn.Set("RecallTypes",OpenPmsDentalBusiness.Crud.RecallTypeCrud.SelectMany("SELECT * FROM recalltype").ToArray());
			listsStandIn.Set("Clinics",OpenPmsDentalBusiness.Crud.ClinicCrud.SelectMany("SELECT * FROM clinic").ToArray());
			listsStandIn.Set("Defs",OpenPmsDentalBusiness.Crud.DefCrud.SelectMany("SELECT * FROM definition").ToArray());
			listsStandIn.Set("SchoolClasses",OpenPmsDentalBusiness.Crud.SchoolClassCrud.SelectMany("SELECT * FROM schoolclass").ToArray());
			listsStandIn.Set("UserGroupAttaches",OpenPmsDentalBusiness.Crud.UserGroupAttachCrud.SelectMany("SELECT * FROM usergroupattach").ToArray());
			listsStandIn.Set("GroupPermissions",OpenPmsDentalBusiness.Crud.GroupPermissionCrud.SelectMany("SELECT * FROM grouppermission").ToArray());
			listsStandIn.Set("UpdateHistories",OpenPmsDentalBusiness.Crud.UpdateHistoryCrud.SelectMany("SELECT * FROM updatehistory").ToArray());
			listsStandIn.Set("ProgramProperties",OpenPmsDentalBusiness.Crud.ProgramPropertyCrud.SelectMany("SELECT * FROM programproperty").ToArray());
			listsStandIn.Set("SchoolCourses",OpenPmsDentalBusiness.Crud.SchoolCourseCrud.SelectMany("SELECT * FROM schoolcourse").ToArray());
			listsStandIn.SwitchOn();
		}
		#endregion The service's side

		private static string Ask(Func<string> func) {
			try {
				return func();
			}
			catch(Exception ex) {
				return ex.GetType().Name+": "+ex.Message;
			}
		}

		[TestMethod]
		public void EveryQuestion_TheSameAnswer_FromTheDatabaseAndThroughTheApi() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			Dictionary<string,string> dictExpected=_arrayQuestions.ToDictionary(x => x.name,x => Ask(x.func));
			MakeKit();
			SwitchListsOn();
			List<string> listWrong=new List<string>();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			_arrayQuestions.ToList().ForEach(x => Ask(x.func));//the service's side has its answers then (ServeKept)
			using(DatabaseGuard.On()) {
				foreach((string name,Func<string> func) in _arrayQuestions) {
					string answer=Ask(func);
					if(answer!=dictExpected[name] || answer.Contains("Exception: ")) {
						listWrong.Add(name+":\r\n  "+dictExpected[name]+"\r\n  "+answer);
					}
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		///<summary>The program's own way stores the rows that are missing when it looks for the first time. Through the API a look stores nothing: a user without a row is shown without permissions, a kind of OID
		///without one empty, and the first save makes the row by the user or the kind, never by a number of ours.</summary>
		[TestMethod]
		public void RowsThatWereNeverStored_AreShownEmpty_AndNotStoredByALook() {
			try {
				DataCore.NonQ("DELETE FROM cdspermission WHERE UserNum=902");
				DataCore.NonQ("DELETE FROM oidinternal WHERE IDType='Patient'");
				string countStored=DataCore.GetScalar("SELECT COUNT(*) FROM cdspermission")+","+DataCore.GetScalar("SELECT COUNT(*) FROM oidinternal");
				AreaKit areaKit=MakeKit();
				SwitchListsOn();
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				areaKit.TakeRequests();
				CDSPermission cDSPermission=CDSPermissions.GetAll().Single(x => x.UserNum==902);
				Assert.AreEqual((-902L,"000000000"),(cDSPermission.CDSPermissionNum,string.Concat(new[] { cDSPermission.SetupCDS,cDSPermission.ShowCDS,cDSPermission.ShowInfobutton,cDSPermission.EditBibliography,
					cDSPermission.ProblemCDS,cDSPermission.MedicationCDS,cDSPermission.AllergyCDS,cDSPermission.DemographicCDS,cDSPermission.VitalCDS }.Select(x => x ? "1" : "0"))));
				Assert.IsFalse(CDSPermissions.GetForUser(902).ShowCDS,"The windows ask for one user, who must be there.");
				Assert.IsTrue(CDSPermissions.GetForUser(901).ShowCDS);
				OIDInternal oIDInternal=OIDInternals.GetAll().Single(x => x.IDType==IdentifierType.Patient);
				Assert.AreEqual((0L,""),(oIDInternal.OIDInternalNum,oIDInternal.IDRoot));
				Assert.AreEqual("",OIDInternals.GetForType(IdentifierType.Patient).IDRoot);
				Assert.IsTrue(areaKit.TakeRequests().All(x => x.StartsWith("GET ",StringComparison.Ordinal)),"A look sends no save.");
				Assert.AreEqual(countStored,DataCore.GetScalar("SELECT COUNT(*) FROM cdspermission")+","+DataCore.GetScalar("SELECT COUNT(*) FROM oidinternal"));
				List<CDSPermission> listCDSPermissionsOld=CDSPermissions.GetAll();
				List<CDSPermission> listCDSPermissions=CDSPermissions.GetAll();
				listCDSPermissions.Single(x => x.UserNum==902).ShowCDS=true;
				JsonObject? jsonObjectSaved=null;
				ApiRouting.FuncIsRoutedOverride=x => true;
				areaKit.Api.Serve(ApiOperations.SaveCdsPermissions,call => {
					jsonObjectSaved=call.Body;
					return new JsonObject { ["Items"]=new JsonArray() };
				});
				OpenPmsDentalBusiness.Api.Clinical.EhrSetupSaves.SaveCdsPermissions(listCDSPermissions,listCDSPermissionsOld);
				JsonObject jsonObjectRow=jsonObjectSaved!["Items"]!.AsArray().Single()!.AsObject();
				Assert.AreEqual("902 true 2",jsonObjectRow["UserNum"]!.ToJsonString()+" "+jsonObjectRow["ShowCDS"]!.ToJsonString()+" "+jsonObjectRow.Count,"The one right that was given, and nothing else.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				DataCore.NonQ("DELETE FROM cdspermission WHERE UserNum=902");
				DataCore.NonQ("INSERT INTO cdspermission (UserNum,SetupCDS,ShowCDS) VALUES (902,0,1)");//as before; the OID comes with the next test's start
			}
		}

		///<summary>A patient without a use of their own is in no answer above by luck: the questions have something to find.</summary>
		[TestMethod]
		public void TheQuestions_HaveAnswers() {
			Assert.AreEqual("",string.Join(", ",_arrayQuestions.Select(x => (x.name,answer:Ask(x.func))).Where(x => x.answer.Trim()=="" || x.answer=="null" || x.answer.Contains("Exception: ")).Select(x => x.name+" "+x.answer)));
		}

		[TestMethod]
		public void WhoUsesARecord_MoreNamesThanOneAnswerHas_AreAskedForByTheirPlace() {
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			LimitOfNames=1;
			try {
				Assert.AreEqual("Deleted, Ann ;Sampleton, Ann ;Sampleton, Zoe Zo",string.Join(";",Medications.GetPatNamesUsing(901).listNames));
				Assert.AreEqual("GET /patients/RecordUses?Kind=Medication&Num=901&Limit=1000",areaKit.TakeRequests()[0]);
				Assert.AreEqual("Sampleton, Ann;Sampleton, Ann;Sampleton, Zoe",string.Join(";",Carriers.DependentPlans(new Carrier { CarrierNum=901 })));
				CollectionAssert.AreEqual(new[] { "GET /patients/RecordUses?Kind=Carrier&Num=901&Use=Subscribers&Limit=1000","GET /patients/RecordUses?Kind=Carrier&Num=901&Use=Subscribers&Offset=1&Limit=1000" },areaKit.TakeRequests());
			}
			finally {
				LimitOfNames=1000;
			}
		}

		[TestMethod]
		public void ANewRecord_IsNotAskedFor() {
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			Assert.AreEqual(0,Medications.GetPatNamesUsing(0).listNames.Count+Medications.GetPatNamesUsing(0).listNamesAllergy.Count+RefAttaches.GetPatsToAndFrom(0).listTo.Count+Carriers.DependentPlans(new Carrier()).Count
				+Recalls.GetCountForType(0)+DiscountPlans.GetPatCountForPlan(0)+InsPlans.GetFeeSchedUses(0).countPlans);
			Assert.AreEqual("",string.Join(",",areaKit.TakeRequests()));
		}

		///<summary>READS-SCHOOL: the Evaluation Report as the database's own question makes it, which stands in the window; and what is asked of the service.</summary>
		[TestMethod]
		public void TheEvaluationReport_IsMadeOfOneList_AndTheNamesInMemory() {
			string Report(List<long>? schoolCourseNums,List<long>? instructNums,params long[] studentNums) => string.Join("\n",Evaluations.GetForReport(new DateTime(2031,3,1),new DateTime(2031,3,4),schoolCourseNums,instructNums,
				studentNums.ToList()).Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)));
			string All() => Report(null,null,902,903);
			string Some() => Report(new List<long> { 901 },new List<long> { 904 },902);
			(string all,string some,string own)=(As(901,All),As(901,Some),As(908,All));
			Assert.AreEqual((4,1),(all.Split('\n').Length,some.Split('\n').Length),"There is something to find.");
			Assert.AreEqual(string.Join("\n",all.Split('\n').Where(x => x.Contains("|Fox, Dan|"))),own,"An instructor without the permission has their own, also when all are asked for.");
			Assert.AreNotEqual(all,own);
			AreaKit areaKit=MakeKit();
			SwitchListsOn();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			areaKit.TakeRequests();
			Assert.AreEqual(all,As(901,All));
			Assert.AreEqual("GET /evaluations?DateStart=2031-03-01&DateEnd=2031-03-04&Limit=1000, GET /gradingscales?Limit=1000",string.Join(", ",areaKit.TakeRequests()));
			Assert.AreEqual(some,As(901,Some));
			areaKit.TakeRequests();
			Assert.AreEqual(own,As(908,All));
			StringAssert.Contains(areaKit.TakeRequests()[0],"InstructNums=904","Asked for so, whatever the service leaves out by itself.");
		}

		///<summary>Computers: another computer's settings, asked for by its name; what the service leaves out stays marked as not known, for good: the columns of the removed Suni sensor
		///among them stay in the table (P262LinksTests, Suni_SupportIsRemoved_ColumnsStay), and no code uses them.</summary>
		[TestMethod]
		public void AnotherComputersSettings_KeepWhatIsNotKnown() {
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			foreach((long num,string name) in new[] { (61L,"SAMPLE-1"),(62L,"SAMPLE-2") }) {
				areaKit.Rows.AddStored(ApiRowTables.Get<ComputerPref>(),ClinicalKit.ToJson(new ComputerPref { ComputerPrefNum=num,ComputerName=name,Zoom=(int)num }));
			}
			areaKit.TakeRequests();
			ComputerPref computerPref=ComputerPrefs.GetForComputer("SAMPLE-2");
			Assert.AreEqual((62L,62),(computerPref.ComputerPrefNum,computerPref.Zoom));
			foreach(string column in new[] { "SensorType","SensorBinned","SensorPort","SensorExposure" }) {
				Assert.IsTrue(ApiLeftOut.IsNotKnown(computerPref,column),column);
			}
			Assert.IsFalse(ApiLeftOut.IsNotKnown(computerPref,"Zoom"));
			Assert.AreEqual(1,areaKit.TakeRequests().Count);
		}

		///<summary>A patient who had the plan twice is one patient, as in the list of names; the database's way counted both.</summary>
		[TestMethod]
		public void DiscountPlan_CountsEachPatientOnce() {
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.AreEqual(DataCore.GetScalar("SELECT COUNT(DISTINCT patient.PatNum) FROM discountplansub JOIN patient ON patient.PatNum=discountplansub.PatNum WHERE PatStatus NOT IN (4,5) AND discountplansub.DiscountPlanNum=901"),
				DiscountPlans.GetPatCountForPlan(901).ToString());
			Assert.AreEqual(DiscountPlans.GetPatCountForPlan(901),DiscountPlans.GetPatCountsForPlans(new List<long> { 901,902 }).Single(x => x.DiscountPlanNum==901).Count);
			Assert.AreEqual(DiscountPlans.GetPatCountForPlan(901),DiscountPlans.GetPatNamesForPlan(901).Distinct().Count());
		}

		///<summary>Edit Repeating Charges, Multi, without a start date: every charge of the amount, also an old one that has no start date.</summary>
		[TestMethod]
		public void RepeatingChargesToChange_WithoutADate_AreAllOfTheAmount() {
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.AreEqual("901,902,903,906",string.Join(",",RepeatCharges.GetRepeatChargesMulti(0,"S0001",12.35,DateTime.MinValue).Select(x => x.RepeatChargeNum).OrderBy(x => x)));
			Assert.AreEqual("901,902,906",string.Join(",",RepeatCharges.GetRepeatChargesMulti(901,"S0001",12.35,DateTime.MinValue).Select(x => x.RepeatChargeNum).OrderBy(x => x)));
			Assert.AreEqual("901,903",string.Join(",",RepeatCharges.GetRepeatChargesMulti(0,"S0001",12.35,new DateTime(2031,1,1)).Select(x => x.RepeatChargeNum).OrderBy(x => x)));
		}

		///<summary>A record that somebody else has deleted meanwhile: the window says so, in place of an empty list. Any other refusal is told as it is.</summary>
		[TestMethod]
		public void ARecordThatIsGone_IsSaid() {
			AreaKit areaKit=MakeKit();
			SwitchListsOn();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			(string what,Action action)[] arrayReads={
				("discount plan",() => DiscountPlans.GetPatCountForPlan(999)),("discount plan",() => DiscountPlans.GetPatNamesForPlan(999)),("provider",() => Providers.CountUses(999)),
				("provider",() => Claims.GetOutstandingClaimsByProvider(999,new DateTime(2031,1,1))),("procedure code",() => Fees.GetFeesForCode(999,null)),("procedure code",() => Fees.GetFeesForCodeNoOverrides(999)),
			};
			foreach((string what,Action action) in arrayReads) {
				areaKit.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(404,"not_found","Not found");
				string text="";
				OpenPmsDental.InsuranceL.ActionShowOverride=x => text=x;
				try {
					Assert.IsFalse(OpenPmsDental.InsuranceL.TrySave(action));
				}
				finally {
					OpenPmsDental.InsuranceL.ActionShowOverride=null;
				}
				Assert.AreEqual("This "+what+" was deleted on another computer.",text);
			}
			areaKit.Server.FuncRaw=x => x.PathAndQuery.Contains("999",StringComparison.Ordinal) ? new FakeRawAnswer { Status=403,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"You may not see this.\",\"status\":403,\"code\":\"not_granted\"}") } : null;
			foreach((_,Action action) in arrayReads) {
				Assert.Throws<ApiForbiddenException>(action);
			}
		}

		///<summary>One window, one call.</summary>
		[TestMethod]
		public void ProvidersAndDiscountPlans_AreOneCall_AndNoneWithoutTheNumbers() {
			AreaKit areaKit=MakeKit();
			SwitchListsOn();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			areaKit.TakeRequests();
			Providers.RefreshStandard(canShowPatCount:false);
			Providers.RefreshForDentalSchool(0,"","","",selectInstructors:false,selectAll:true);
			Assert.AreEqual("",string.Join(",",areaKit.TakeRequests()));
			Providers.RefreshStandard(canShowPatCount:true);
			Assert.AreEqual("GET /patients/Counts?By=PriProv,SecProv",string.Join(",",areaKit.TakeRequests()));
			DiscountPlans.GetAllWithCounts(includeHidden:true,out List<DiscountPlans.CountPerPlan> _);
			Assert.AreEqual("GET /discountplans",string.Join(",",areaKit.TakeRequests()));
		}

		[TestMethod]
		public void CarriersAndPlans_ByPages_AndTheOverrideOfACode() {
			AreaKit areaKit=MakeKit();
			SwitchListsOn();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			areaKit.TakeRequests();
			RowsOfPage=2;
			try {
				Assert.AreEqual("902,903,901",string.Join(",",Carriers.GetBigList(false,true,"","","").Rows.Cast<DataRow>().Select(x => x["CarrierNum"])));
				CollectionAssert.AreEqual(new[] { "GET /carriers/Shown?WithHidden=true","GET /carriers/Shown?WithHidden=true&Offset=2" },areaKit.TakeRequests());
				DataTable table=InsPlans.GetBigList(false,"","","","","","",false,false,codeNum:911);
				Assert.AreEqual(2,table.Rows.Count);//the first of the 200 that the window shows: no second page
				Assert.AreEqual("GET /insplans/Shown?CodeNum=911&Limit=200",areaKit.TakeRequests().Single());
			}
			finally {
				RowsOfPage=1000;
			}
			Assert.AreEqual("901:1",string.Join(",",InsPlans.GetBigList(false,"","","","","","",false,true,codeNum:911).Rows.Cast<DataRow>().Where(x => x["NoBillIns"].ToString()!="").Select(x => x["PlanNum"]+":"+x["NoBillIns"])));
		}

		///<summary>Edit Provider and Edit Clinic open with one call, which has the columns that the lists in memory leave out. Edit Referral: PatientEditScreenTests.</summary>
		[TestMethod]
		public void EditWindows_OpenWithOneCall() {
			AreaKit areaKit=MakeKit();
			JsonObject jsonObjectNumbers=new JsonObject { ["StateLicense"]="L1",["DEANum"]="D1",["StateRxID"]="",["StateWhereLicensed"]="CA",["CareCreditMerchantId"]="" };
			JsonObject jsonObjectOfClinic=jsonObjectNumbers.DeepClone().AsObject();
			jsonObjectOfClinic["ClinicNum"]=801;
			areaKit.Api.Documents["/providers/901/Whole"]=new JsonObject { ["Provider"]=ClinicalKit.ToJson(new Provider { ProvNum=901,Abbr="P1",SSN="555010100",MedicaidID="M1" }),["Defaults"]=jsonObjectNumbers,
				["ProviderClinics"]=new JsonArray(jsonObjectOfClinic),["IsAllClinics"]=true,["IsNoClinic"]=false,["ClinicNums"]=new JsonArray(),["Idents"]=new JsonArray(),["User"]=null };
			(Provider provider,List<ProviderClinic> listProviderClinics)=OpenPmsDentalBusiness.Api.SecurityArea.ProviderEdit.Read(901);
			Assert.AreEqual("P1 555010100 M1",provider.Abbr+" "+provider.SSN+" "+provider.MedicaidID);
			Assert.AreEqual("901 0 L1 D1 CA|901 801 L1 D1 CA",string.Join("|",listProviderClinics.Select(x => x.ProvNum+" "+x.ClinicNum+" "+x.StateLicense+" "+x.DEANum+" "+x.StateWhereLicensed)));
			areaKit.Api.Documents["/clinics/801/Whole"]=new JsonObject { ["Clinic"]=ClinicalKit.ToJson(new Clinic { ClinicNum=801,Abbr="N",BankNumber="0101" }),["SpecialtyDefNums"]=new JsonArray(5,6),
				["DefaultBillingType"]=null,["IsBenefitToPatient"]=false,["AutoReceiveNoAssign"]=null,["MedLabAccountNum"]="ML1" };
			(Clinic clinic,List<long> listSpecialtyDefNums)=OpenPmsDentalBusiness.Api.SecurityArea.ClinicEdit.Read(801);
			Assert.AreEqual("N 0101 ML1 5,6",clinic.Abbr+" "+clinic.BankNumber+" "+clinic.MedLabAccountNum+" "+string.Join(",",listSpecialtyDefNums));
			Assert.AreEqual("GET /providers/901/Whole|GET /clinics/801/Whole",string.Join("|",areaKit.TakeRequests()));
			areaKit.Api.Documents["/clinics/801/Whole"]["MedLabAccountNum"]="";//as in most clinics: empty is known too
			(clinic,listSpecialtyDefNums)=OpenPmsDentalBusiness.Api.SecurityArea.ClinicEdit.Read(801);
			Assert.AreEqual("",clinic.MedLabAccountNum);
		}

		[TestMethod]
		public void OpenClaimsOfAProvider_EveryPage_AsTheWindowNamesThem() {
			AreaKit areaKit=MakeKit();
			SwitchListsOn();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			JsonObject Claim(long claimNum) => new JsonObject { ["ClaimNum"]=claimNum,["PatNum"]=901,["LName"]="Sampleton",["FName"]="Zoe",["DateService"]="2031-03-04",["ClaimStatus"]="S",["ClaimFee"]=12.5,["ClinicNum"]=null,
				["CarrierName"]="Sample Mutual" };
			areaKit.Api.Serve(ApiOperations.ListProviderOpenClaims,call => new JsonObject { ["Items"]=new JsonArray(Claim(call.Query.ContainsKey("Offset") ? 2 : 1)),["Count"]=2,
				["Next"]=call.Query.ContainsKey("Offset") ? null : "/api/v1/next",["CountElsewhere"]=3,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(901) },["ServerDateTime"]="2026-12-01T00:00:00Z" });
			Assert.AreEqual("1 Sampleton, Zoe 2031-03-04 S 12.5 Sample Mutual|2 Sampleton, Zoe 2031-03-04 S 12.5 Sample Mutual",string.Join("|",Claims.GetOutstandingClaimsByProvider(901,new DateTime(2031,1,1))
				.Select(x => x.ClaimNum+" "+x.PatName+" "+x.DateClaim.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" "+x.ClaimStatus+" "+x.FeeBilled.ToString(CultureInfo.InvariantCulture)+" "+x.Carrier)));
			Assert.AreEqual(3,OpenPmsDentalBusiness.Api.SecurityArea.ProviderEdit.GetOpenClaims(901).countElsewhere);
			Assert.AreEqual("|One more claim is in a clinic that you cannot open.|More claims in clinics that you cannot open: 3",string.Join("|",new[] { 0,1,3 }.Select(OpenPmsDentalBusiness.Api.SecurityArea.ProviderEdit
				.GetOpenClaimsElsewhereText)));
		}

		///<summary>What the refusal of Combine Operatories names is shown by day; the title says so when it does not name all.</summary>
		[TestMethod]
		public void AppointmentsOfARefusal_ByDay_AndHowManyThereAre() {
			DataCore.NonQ("INSERT INTO appointment (AptNum,PatNum,AptDateTime,ProcDescript,AptStatus) VALUES (902,902,'2031-03-03 09:30:00','Earlier',1)");
			try {
				AreaKit areaKit=MakeKit();
				OpenPmsDentalBusiness.Crud.AppointmentCrud.SelectMany("SELECT * FROM appointment").ForEach(x => areaKit.Rows.AddStored(ApiRowTables.Get<Appointment>(),ClinicalKit.ToJson(x)));
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				Assert.AreEqual("902 902 Earlier|901 901 Sample work",string.Join("|",OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentConflicts.Get(new long[] { 901,902,901,999 }).Select(x => x.AptNum+" "+x.PatNum+" "
					+x.ProcDescript)));
			}
			finally {
				DataCore.NonQ("DELETE FROM appointment WHERE AptNum=902");
			}
			Assert.AreEqual("| (the first 200 of 345)",OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentConflicts.GetTitlePart(12,12)+OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentConflicts.GetTitlePart(12,0)
				+"|"+OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentConflicts.GetTitlePart(200,345));
		}

		///<summary>What the list of users in memory is without is asked for by the two windows that show it; the months of a graph are the server's.</summary>
		[TestMethod]
		public void UsersWithTheirAccounts_AndTheMonthsOfTheGraph() {
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsNull(Userods.GetPasswordStrengths(),"The users say it themselves.");
			AreaKit areaKit=MakeKit();
			SwitchListsOn();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			int countEmptied=0;
			areaKit.Api.Serve(ApiOperations.ResetAccountsReceivableMonths,call => {
				countEmptied++;
				return null;
			});
			using(DatabaseGuard.On()) {
				Dictionary<long,bool> dictStrengths=Userods.GetPasswordStrengths();
				Assert.IsTrue(dictStrengths[901] && !dictStrengths[902]);
				Assert.AreEqual("sample",WindowsAccountList.GetUserods().Single(x => x.UserNum==901).DomainUser);
				DashboardARs.Truncate();
			}
			Assert.AreEqual(1,countEmptied);
		}

		///<summary>About, Diagnostics: what the server tells, and no line for what it keeps to itself.</summary>
		[TestMethod]
		public void Diagnostics_AskTheServiceAboutTheServer() {
			AreaKit areaKit=MakeKit();
			SwitchListsOn();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			string level=OpenPmsDentalBusiness.Crud.PrefCrud.SelectMany("SELECT * FROM preference WHERE PrefName='ForkSchemaLevel'").Single().ValueString;
			areaKit.Api.Serve(ApiOperations.GetServerInfo,call => new JsonObject { ["DatabaseBytes"]=0,["DatabaseName"]="sample",["HostName"]="db.example.com",["Version"]="10.11.9-Sample",["VersionComment"]="Sample" });
			using(DatabaseGuard.On()) {
				DataRow dataRow=LocalDiagnostics.GetServerInfo().Rows[0];
				Assert.AreEqual("10.11.9-Sample",dataRow["ServerVersion"]);
				Assert.IsTrue(DateTime.TryParseExact(dataRow["ServerNow"].ToString(),"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime _));
				string text=LocalDiagnostics.GetDiagnostics();
				Assert.IsTrue(text.Contains("Server version: 10.11.9-Sample",StringComparison.Ordinal),text);
				Assert.IsFalse(text.Contains("Replication:",StringComparison.Ordinal) || text.Contains("storage engine",StringComparison.Ordinal),text);
				Assert.IsTrue(text.Contains("Last update: 90.2.0.0 on",StringComparison.Ordinal),text);
				Assert.AreNotEqual("",level);
				Assert.IsTrue(text.Contains("Fork schema level: "+level,StringComparison.Ordinal),text);
				Assert.IsFalse(new[] { "Open Dental schema","Fork schema level","Adopted from" }.Any(x => text.Contains(x+": ERROR",StringComparison.Ordinal)),text);
				Assert.IsFalse(ReplicationServers.IsUsingReplication());
			}
		}

		///<summary>Before a delete nothing is asked when the delete goes through the API too, which refuses it. While only the reading does, the program looks itself.</summary>
		[TestMethod]
		public void BeforeADelete_NothingIsAsked_OnlyWhenTheDeleteGoesThroughTheApi() {
			Func<string>[] arrayChecks=new Func<string>[] { () => AllergyDefs.DefIsInUse(902).ToString(),() => Counties.UsedBy("Sample"),() => Employers.DependentPatients(new Employer { EmployerNum=901 }),
				() => Defs.IsDefinitionInUse(new Def { DefNum=901,Category=DefCat.ContactCategories }).ToString(),() => Patients.IsBillingTypeInUse(955).ToString() };
			string found=string.Join("|",arrayChecks.Select(x => x()));
			Assert.AreEqual("True|Sampleton, Zoe|Sampleton, Zoe|True|True",found);
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.AreEqual(found,string.Join("|",arrayChecks.Select(x => x())));
			ApiRouting.FuncIsRoutedOverride=x => true;
			areaKit.TakeRequests();
			using(DatabaseGuard.On()) {
				Assert.AreEqual("False|||False|False",string.Join("|",arrayChecks.Select(x => x())));
			}
			Assert.AreEqual("",string.Join(",",areaKit.TakeRequests()));
		}

		///<summary>The setups of the program links ask for one setting after another: from the list in memory, the lowest key of a double row, and nothing for one that is not there.</summary>
		[TestMethod]
		public void OneSettingOfAProgramLink_IsReadFromTheListInMemory() {
			DataCore.NonQ("DELETE FROM programproperty WHERE ProgramNum=880001");
			DataCore.NonQ("INSERT INTO programproperty (ProgramPropertyNum,ProgramNum,PropertyDesc,PropertyValue,ComputerName,ClinicNum) VALUES (88000101,880001,'Address','a','',0),(88000102,880001,'Address','b','',0),"
				+"(88000103,880001,'Address','c','',2)");
			string Ask() => string.Join("|",new[] { ("Address",0L),("ADDRESS",2L),("Address",3L),("Key",0L) }.Select(x => ProgramProperties.GetOneFromDb(880001,x.Item1,x.Item2)).Select(x => x?.ProgramPropertyNum+" "
				+x?.PropertyValue));
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.AreEqual("88000101 a|88000103 c| | ",Ask());
			AreaKit areaKit=MakeKit();
			SwitchListsOn();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			Ask();
			areaKit.TakeRequests();
			using(DatabaseGuard.On()) {
				Assert.AreEqual("88000101 a|88000103 c| | ",Ask());
			}
			Assert.AreEqual("",string.Join(",",areaKit.TakeRequests()));
		}

		///<summary>eRx Setup, after its save: the old keys in plain text are blanked by the server, which gives nobody the list they are in.</summary>
		[TestMethod]
		public void OldKeysOfErx_AreNotLookedUp_ThroughTheApi() {
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			areaKit.TakeRequests();
			object formErxSetup=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(OpenPmsDental.FormErxSetup));//its rows are not looked at
			using(DatabaseGuard.Scope scope=DatabaseGuard.On()) {
				typeof(OpenPmsDental.FormErxSetup).GetMethod("BlankPlainTextClinicErxKeys",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formErxSetup,null);
				Assert.AreEqual("",string.Join(",",scope.Refusals));
			}
			Assert.AreEqual("",string.Join(",",areaKit.TakeRequests()));
		}

		///<summary>The list of operatories stores a new one when it closes, and opens it as any other before that.</summary>
		[TestMethod]
		public void UpdateProvs_OfAnOperatoryThatIsNotStoredYet_SaysThatItIsNew() {
			MakeKit();
			List<string> listMessages=BPROCTests.WindowRig.Run(() => {
				using OpenPmsDental.FormOperatoryEdit formOperatoryEdit=new OpenPmsDental.FormOperatoryEdit(new Operatory { OpName="Trial" });
				BPROCTests.WindowRig.CallWith(formOperatoryEdit,"ButUpdateProvs_Click",EventArgs.Empty);
			});
			Assert.HasCount(1,listMessages);
			StringAssert.Contains(listMessages[0],"Not for new operatories.");
		}

		[TestMethod]
		public void AnOperatorysFutureAppointments_AreCountedInEveryClinic() {
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			Dictionary<string,string> dictQuery=new Dictionary<string,string>();
			JsonObject jsonObjectUse=new JsonObject { ["Use"]="FutureAppointments",["Count"]=3,["CountElsewhere"]=2,["Items"]=new JsonArray(),["HasMore"]=false };
			areaKit.Api.Serve(ApiOperations.ListRecordUses,call => new JsonObject { ["Uses"]=new JsonArray(jsonObjectUse.DeepClone()) });
			Assert.AreEqual("3 2",Operatories.CountFutureApts(5,out int countElsewhere)+" "+countElsewhere);
			Assert.AreEqual("GET /patients/RecordUses?Kind=Operatory&Num=5&Use=FutureAppointments&Limit=0",string.Join(",",areaKit.TakeRequests()));
			string text="";
			BPROCTests.WindowRig.Run(() => {
				using OpenPmsDental.FormOperatoryEdit formOperatoryEdit=new OpenPmsDental.FormOperatoryEdit(new Operatory { OperatoryNum=5 });
				text=string.Join("|",new[] { 0,2 }.Select(x => typeof(OpenPmsDental.FormOperatoryEdit).GetMethod("GetTextFutureApts",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formOperatoryEdit,new object[] { 3,x })));
			});
			Assert.AreEqual("Operatory cannot be hidden if there are future appointments.|Operatory cannot be hidden if there are future appointments.\r\nFuture appointments: 3. Of these, in clinics that you cannot open: 2.",text);
			jsonObjectUse.Remove("CountElsewhere");
			Assert.Throws<ApiException>(() => Operatories.CountFutureApts(5,out int _),"A service that doesn't tell it is not taken for none.");
			Assert.AreEqual(0,Operatories.CountFutureApts(0,out int _),"A new one is not asked for.");
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			DataCore.NonQ("INSERT INTO appointment (AptNum,PatNum,Op,AptStatus,AptDateTime) VALUES (981,901,981,1,DATE_ADD(NOW(),INTERVAL 1 DAY)),(982,901,981,3,DATE_ADD(NOW(),INTERVAL 1 DAY)),(983,901,981,1,DATE_ADD(NOW(),INTERVAL -1 DAY))");
			try {
				Assert.AreEqual("1 0",Operatories.CountFutureApts(981,out countElsewhere)+" "+countElsewhere);
			}
			finally {
				DataCore.NonQ("DELETE FROM appointment WHERE Op=981");
			}
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			areaKit.Api.Serve(ApiRowTables.Get<Appointment>().List!,call => {
				dictQuery=call.Query;
				return new JsonObject { ["Items"]=new JsonArray(ClinicalKit.ToJson(new Appointment { AptNum=77 })),["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" };
			});
			Assert.AreEqual("Not allowed to delete appointment types that are in use on an appointment.",AppointmentTypes.CheckInUse(3));
			Assert.AreEqual("3",dictQuery["AppointmentTypeNum"]);
		}

		[TestMethod]
		public void WhoGetsAnotherPrimaryProvider_NothingIsChanged() {
			AreaKit areaKit=MakeKit();
			JsonObject? body=null;
			areaKit.Api.Serve(ApiOperations.ReassignPrimaryProviders,call => {
				body=call.Body;
				return new JsonObject { ["Run"]=false,["Patients"]=new JsonArray(new JsonObject { ["PatNum"]=901,["PriProv"]=901,["SeenMost"]=902 }) };
			});
			Assert.AreEqual((901L,901L,902L),PatientsManySaves.FindProviderChanges(new List<long> { 901,903 }).Single());
			Assert.AreEqual("{\"From\":[901,903],\"Run\":false}",body!.ToJsonString());
		}
	}
}
