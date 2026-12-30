// READS-G10: the trial of the reads by itself (docs/port-notes/READS-G10.md): on two scratch databases of the tests' MariaDB, the program's own way against itself, and through what stands in for the service
// (Reads/ReadsStandIn.cs), without a fault and with one of each kind. Synthetic data only.
// Numbers of the made-up rows, by area; within a table each is given once (Reads/MadeUpRows.cs says at the start which is not). A new area takes the next free hundred, from 80006xx.
//   SQL_START     80000xx, shared by several areas: appointments 8000001 to 8000016, their procedures and log entries 8000031 to 8000034; Family 8000009 to 8000013; Images 8000021;
//                 Chart and Medical: patient 8000031, procedures 8000041 to 8000044
//   SQL_PAYMENTS  80003xx, insurance payments and deposits: 8000321 to 8000330; its claims' procedures 8000123 to 8000129 are meant to be missing
//   SQL_ACCOUNT   80003xx, adjustments, splits and recurring charges: 8000321 to 8000335; procedures 8000121 and 8000122
//   SQL_PLANS     80003xx, payment plans: patient 8000341, the rest 8000322 to 8000344; procedures 8000131 to 8000135
//   SQL_ORTHO     80004xx
//   SQL_OFFICE    80000xx, in tables of its own: supplies, time cards, accounting
//   ReportReadsRows.cs  80005xx, the reports
//   8000099, 8000997, 8000998 and 8000999 are never given: rows point at them whose record is gone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ApiTrialTests.Reads;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsApi.Tests;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests {
	[TestClass]
	public class ReadsTests {
		private const string DAY="Schedule, the day as the module shows it";
		///<summary>So many databases with the same rows, for so many tests at the same time (AssemblySetup), or for a long comparison that uses all of them (ReadRun.Beside).</summary>
		private const int COUNT_DATABASES=AssemblySetup.WORKERS;
		private static ScratchPair? _scratchPair;
		private static readonly BlockingCollection<TrialDatabaseAddress> _blockingCollectionFree=new BlockingCollection<TrialDatabaseAddress>();
		///<summary>The made-up rows, in the order in which they are written.</summary>
		private static readonly (string Name,string Sql)[] _arrayRows=new[] { ("ReadsTests.SQL_START",SQL_START),("ReadsTests.SQL_PAYMENTS",SQL_PAYMENTS),("ReadsTests.SQL_ACCOUNT",SQL_ACCOUNT),
			("ReadsTests.SQL_PLANS",SQL_PLANS),("ReadsTests.SQL_ORTHO",SQL_ORTHO),("ReadsTests.SQL_OFFICE",SQL_OFFICE),("ReportReadsRows.SQL",ReportReadsRows.SQL) };
		public TestContext TestContext { get; set; }=null!;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(ScratchPair.GetSkipReason()!=null) {
				return;
			}
			ApiTestKit.MakeCertificates();
			_scratchPair=new ScratchPair(COUNT_DATABASES-2);
			using(MySqlConnection mySqlConnection=_scratchPair.Addresses.First().Open()) {
				List<string> listTwice=MadeUpRows.FindTwice(_arrayRows,MadeUpRows.ReadPrimaryKeys(mySqlConnection));
				Assert.IsTrue(listTwice.Count==0,"Two made-up rows have the same number; the head of ReadsTests.cs says which area has which:\r\n"+string.Join("\r\n",listTwice));
			}
			foreach(TrialDatabaseAddress trialDatabaseAddress in _scratchPair.Addresses) {
				using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
				using MySqlCommand mySqlCommand=new MySqlCommand(string.Concat(_arrayRows.Select(x => x.Sql)),mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
				_blockingCollectionFree.Add(trialDatabaseAddress);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			_scratchPair?.Dispose();
			_scratchPair=null;
			ApiTestKit.AssemblyCleanup();
		}

		///<summary>A test's own databases, until it is done with them: what one test writes would be found by another in the same one.</summary>
		private sealed class Databases:IDisposable {
			public List<TrialDatabaseAddress> Addresses { get; }=new List<TrialDatabaseAddress>();

			public Databases(int count=1) {
				if(_scratchPair==null) {
					Assert.Inconclusive(ScratchPair.GetSkipReason()??"The scratch databases were not made.");
				}
				for(int i=0;i<count;i++) {//more than one only for a test that runs alone: two such would wait for each other's
					Addresses.Add(_blockingCollectionFree.Take());
				}
			}

			public void Dispose() {
				Addresses.ForEach(_blockingCollectionFree.Add);
			}
		}

		///<summary>ReportReadsRows.SQL_VISIT, for as long as a test needs it.</summary>
		private sealed class Visit:IDisposable {
			private readonly Databases _databases;

			public Visit(Databases databases) {
				_databases=databases;
				Execute(ReportReadsRows.SQL_VISIT);
			}

			public void Dispose() {
				Execute(ReportReadsRows.SQL_VISIT_GONE);
			}

			private void Execute(string sql) {
				foreach(TrialDatabaseAddress trialDatabaseAddress in _databases.Addresses) {
					using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
					using MySqlCommand mySqlCommand=new MySqlCommand(sql,mySqlConnection);
					mySqlCommand.ExecuteNonQuery();
				}
			}
		}

		///<summary>A day with appointments, hours, a blockout and a note of the practice, two patients who wait today, fields, vaccines and a user's last view; planned and unscheduled appointments, two of them ASAP, with procedures, lab cases, log entries and an e-mail that is hidden
		///in Edit Appointment. Operatories 3 and 6 are in the clinic of the user with
		///one clinic, 1 and 4 in the second, 2 and 5 in the third (tools/ApiTrial/practice.sql). The old rows' appointments have procedures and insurance, which the stand-in does not reckon with. Nor does it with lab cases: they are on appointments that the schedule does not show.</summary>
		private const string SQL_START=@"SET @day=CURDATE() + INTERVAL 60 DAY;
SET @confirmed=(SELECT MIN(DefNum) FROM definition WHERE Category=2);
DELETE FROM appointment;
SET @arrived=GREATEST(CURDATE() + INTERVAL 1 SECOND,NOW() - INTERVAL 25 MINUTE);
INSERT INTO patient (PatNum,LName,FName,Preferred,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,AddrNote,FamFinUrgNote,ApptModNote,MedUrgNote,ClinicNum,Title,Premed) VALUES
  (8000001,'Sampleton','Ada','',1,'1980-05-02','1 Example St','Sampleville','WA','98000','(206)555-0101',8000001,1,'Side door','Sample payment plan','Prefers mornings','Latex',6000001,'',0),
  (8000002,'Sampleton','Bea','Bee',1,'2019-11-20','1 Example St','Sampleville','WA','98000','(206)555-0101',8000001,1,'','','','',6000002,'',1),
  (8000003,'Example','Cy','',0,'0001-01-01','2 Example St','Sampleville','WA','98000','',8000003,1,'','','','',6000003,'',0);
UPDATE patient SET BalTotal=25,SSN='000000001' WHERE PatNum=8000001;
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,ProvHyg,AptDateTime,ProcDescript,ClinicNum,ProcsColored,ProvBarText) VALUES
  (8000001,8000001,1,'//XXXX//',@confirmed,3,'Sample note',1,0,@day + INTERVAL 9 HOUR,'Crn',6000001,'',''),
  (8000002,8000002,1,'/XXXXXX/',@confirmed,1,'',1,2,@day + INTERVAL 10 HOUR,'Exam',6000002,'','PB'),
  (8000003,8000003,2,'/XX/',@confirmed,5,'',2,0,@day + INTERVAL 11 HOUR,'',6000003,'',''),
  (8000004,8000001,5,'/XX/',@confirmed,6,'',2,0,@day + INTERVAL 13 HOUR,'',6000001,'',''),
  (8000005,8000003,7,'/XXXXXXXX/',@confirmed,3,'Call back',1,0,@day + INTERVAL 14 HOUR,'',6000001,'',''),
  (8000006,8000002,1,'/XX/',@confirmed,3,'',1,0,@day + INTERVAL 33 HOUR,'',6000001,'',''),
  (8000007,8000003,1,'/XX/',@confirmed,2,'',1,0,@day + INTERVAL 34 HOUR,'',6000003,'',''),
  (8000008,8000001,3,'/XX/',@confirmed,3,'',1,0,@day + INTERVAL 35 HOUR,'',6000001,'','');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,ProcsColored,DateTimeArrived) VALUES
  (8000011,8000001,1,'/XX/',@confirmed,3,'',1,CURDATE() + INTERVAL 8 HOUR,'',6000001,'',@arrived),
  (8000012,8000002,1,'/XX/',@confirmed,1,'',1,CURDATE() + INTERVAL 9 HOUR,'',6000002,'',@arrived);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,ProvHyg,AptDateTime,ProcDescript,ClinicNum,ProcsColored,ProvBarText,Priority) VALUES
  (8000013,8000001,6,'/XXXX/',@confirmed,0,'Sample plan',1,2,'0001-01-01','D0120',6000001,'','',1),
  (8000014,8000002,6,'/XX/',@confirmed,0,'',1,0,'0001-01-01','',6000002,'','',0),
  (8000015,8000003,3,'/XX/',@confirmed,0,'Any day',2,0,@day + INTERVAL 40 DAY,'D0140',6000003,'','',1),
  (8000016,8000002,3,'/XX/',@confirmed,0,'',1,0,'0001-01-01','',0,'','',0);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,PlannedAptNum,CodeNum,ProcFee,ProcStatus,ProcDate,DateTP,ProvNum,ClinicNum,ToothNum,Surf,UnitQty) VALUES
  (8000031,8000001,8000008,0,35,50,1,@day,CURDATE(),1,6000001,'','',1),
  (8000032,8000001,0,8000013,36,75.5,1,@day,CURDATE(),1,6000001,'3','MO',1),
  (8000033,8000003,8000015,0,36,75.5,1,@day,CURDATE(),2,6000003,'','',1),
  (8000034,8000002,0,0,35,50,1,@day,CURDATE(),1,6000002,'','',1);
INSERT INTO laboratory (LaboratoryNum,Description,Phone) VALUES (8000001,'Sample Laboratory','(206)555-0110');
INSERT INTO labcase (LabCaseNum,PatNum,LaboratoryNum,AptNum,PlannedAptNum,DateTimeDue,DateTimeCreated,DateTimeSent,DateTimeRecd,ProvNum,Instructions) VALUES
  (8000001,8000001,8000001,8000008,0,@day,NOW(),NOW(),'0001-01-01',1,'Shade A2'),
  (8000002,8000003,8000001,8000015,0,@day,NOW(),NOW(),NOW(),1,''),
  (8000003,8000001,8000001,0,8000013,@day,NOW(),'0001-01-01','0001-01-01',1,'Sample wax-up'),
  (8000004,8000003,8000001,0,0,@day,NOW(),'0001-01-01','0001-01-01',2,'');
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note) VALUES (8000031,8000001,NOW() - INTERVAL 2 DAY,0,'Sample call'),(8000032,8000001,NOW() - INTERVAL 1 DAY,0,'Sample answer');
INSERT INTO emailmessage (EmailMessageNum,PatNum,AptNum,MsgDateTime,Subject,HideIn) VALUES (8000001,8000001,8000008,NOW() - INTERVAL 1 DAY,'Sample subject',0),(8000002,8000001,8000008,NOW(),'Hidden subject',2);
INSERT INTO apptfielddef (ApptFieldDefNum,FieldName,FieldType,PickList,ItemOrder) VALUES (8000001,'Sample field',0,'',0);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,RecallStatus,Note,RecallTypeNum,Priority) VALUES
  (8000001,8000001,CURDATE(),CURDATE(),393216,0,'Sample recall',1,1),(8000002,8000002,CURDATE() + INTERVAL 20 DAY,CURDATE() + INTERVAL 20 DAY,393216,0,'',1,1);
INSERT INTO apptfield (AptNum,FieldName,FieldValue) VALUES (8000001,'Sample field','yes'),(8000001,'Another field','no'),(8000002,'Sample field','');
INSERT INTO patfield (PatNum,FieldName,FieldValue) VALUES (8000001,'Sample field','blue'),(8000002,'Sample field','green'),(8000002,'Another field','1');
INSERT INTO schedule (ScheduleNum,SchedDate,StartTime,StopTime,SchedType,ProvNum,BlockoutType,Note,EmployeeNum,ClinicNum) VALUES
  (8000001,@day,'08:00:00','12:00:00',1,1,0,'Morning',0,0),
  (8000002,@day,'09:00:00','17:00:00',1,2,0,'',0,0),
  (8000003,@day,'12:00:00','13:00:00',2,0,(SELECT MIN(DefNum) FROM definition WHERE Category=25),'Lunch',0,0),
  (8000004,@day,'00:00:00','00:00:00',0,0,0,'Sample note of the day',0,0),
  (8000005,@day,'00:00:00','00:00:00',0,0,0,'Sample note of one clinic',0,6000002),
  (8000006,@day,'08:00:00','16:00:00',3,0,0,'Front desk',6000001,0),
  (8000007,@day,'08:00:00','12:00:00',3,0,0,'',6000002,0),
  (8000008,@day,'13:00:00','15:30:00',3,0,0,'',6000001,0);
INSERT INTO scheduleop (ScheduleOpNum,ScheduleNum,OperatoryNum) VALUES (8000001,8000001,1),(8000002,8000001,3),(8000003,8000003,3),(8000004,8000003,1);
INSERT INTO vaccinepat (VaccinePatNum,VaccineDefNum,DateTimeStart,DateTimeEnd,AdministeredAmt,DrugUnitNum,LotNumber,PatNum,Note,FilledCity,FilledST,ProvNumOrdering) VALUES
  (8000001,0,@day,@day + INTERVAL 5 MINUTE,0.5,0,'LOT1',8000001,'','Sampleville','WA',1),
  (8000002,0,@day,@day,1.25,0,'LOT2',8000001,'Sample note','','',0);
INSERT INTO vaccineobs (VaccineObsNum,VaccinePatNum,ValReported,VaccineObsNumGroup,UcumCode,MethodCode,DateObs) VALUES
  (8000001,8000001,'V01',8000001,'','',@day),(8000002,8000001,'20330501',8000001,'','',@day);
INSERT INTO patient (PatNum,LName,FName,MiddleI,Guarantor,PriProv,ClinicNum) VALUES (8000009,'Example','Di','Q',8000009,1,6000001),(8000010,'Example','Ed','',8000009,1,6000001),(8000011,'Sampleton','Flo','',8000011,1,6000002);
SET @plan=(SELECT MIN(PlanNum) FROM insplan);
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID,DateEffective) VALUES (8000001,@plan,8000009,'S1','2025-02-01'),(8000002,(SELECT MAX(PlanNum) FROM insplan),8000010,'S2','2024-02-01'),(8000003,8999999,8000010,'S3','2024-02-01');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES (8000001,8000009,1,0,8000001),(8000002,8000010,1,0,8000002),(8000003,8000010,2,1,8000001),(8000004,8000011,1,2,8000001);
SET @adjtype=(SELECT MIN(DefNum) FROM definition WHERE Category=1 AND IsHidden=0);
SET @month=DATE_FORMAT(CURDATE(),'%Y-%m-01');
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,DateEntry,ClinicNum) VALUES
  (8000001,@month,-12.5,8000001,@adjtype,1,'Sample note',@month,@month,6000001),
  (8000002,@month,-7.25,8000009,@adjtype,2,'',@month,@month,6000002),
  (8000003,@month,30,8000003,@adjtype,0,'',@month,@month,0),
  (8000004,@month + INTERVAL 1 DAY,4.1,8000009,@adjtype,1,'',@month,@month,-1),
  (8000005,@month + INTERVAL 2 DAY,-1,8000002,@adjtype+1,1,'',@month,@month,6000001),
  (8000006,@month + INTERVAL 2 DAY,-2,8000001,@adjtype,1,'',@month,@month,6000003);
INSERT INTO computerpref (ComputerName,GraphicsSimple,ScanDocResolution,ScanDocQuality,TaskKeepListHidden,TaskDock,TaskX,TaskY,Zoom,ClinicNum) VALUES ('SAMPLE-STATION-1',1,150,40,0,1,700,500,120,6000001),('SAMPLE-STATION-2',0,300,80,1,0,900,625,0,0);
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum) VALUES (8000021,'Example','Gil',8000021,1,6000001);
SET @imagecat=(SELECT MIN(DefNum) FROM definition WHERE Category=18 AND IsHidden=0);
INSERT INTO mount (MountNum,PatNum,DocCategory,DateCreated,Description,Note,Width,Height,ColorBack,ProvNum,ColorFore,ColorTextBack,FlipOnAcquire,AdjModeAfterSeries) VALUES
  (8000001,8000021,@imagecat,@month,'Sample mount','',400,200,-16777216,1,-1,-16777216,0,0);
INSERT INTO mountitem (MountItemNum,MountNum,Xpos,Ypos,ItemOrder,Width,Height,RotateOnAcquire,ToothNumbers,TextShowing,FontSize) VALUES
  (8000001,8000001,0,0,1,200,200,0,'3','',0),(8000002,8000001,200,0,2,200,200,90,'','',0),(8000003,8000001,0,180,0,400,20,0,'','Sample text',12);
INSERT INTO mountitemguide (MountItemGuideNum,MountItemNum,GuideLabel,IsMirror,SlotKind) VALUES (8000001,8000001,'Sample guide',1,0);
INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ImgType,DegreesRotated,Note,SigIsTopaz,Signature,CropX,CropY,CropW,CropH,WindowingMin,WindowingMax,MountItemNum,RawBase64,Thumbnail,
  ExternalGUID,ExternalSource,ProvNum,IsCropOld,OcrResponseData,PrintHeading,ChartLetterStatus,UserNum,ChartLetterHash) VALUES
  (8000001,'Sample photo',@month,@imagecat,8000021,'sample1.jpg',2,90,'Sample note',0,'',10,10,50,40,0,255,0,'','','','None',1,0,'',0,0,0,''),
  (8000002,'Sample letter',@month,@imagecat,8000021,'sample2.pdf',0,0,'',0,'',0,0,0,0,0,0,0,'','','','None',0,0,'',0,0,0,''),
  (8000003,'Sample X-ray',@month,@imagecat,8000021,'sample3.png',1,0,'',0,'',0,0,0,0,20,200,8000001,'','','','None',1,0,'',0,0,0,''),
  (8000004,'Without a category',@month,0,8000021,'sample4.png',2,0,'',0,'',0,0,0,0,0,0,0,'','','','None',0,0,'',0,0,0,'');
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum) VALUES (8000031,'Example','Hal',8000031,1,6000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,DateEntryC,ProcFee,ProcStatus,ProvNum,ClinicNum,CodeNum,ToothNum,Surf) VALUES
  (8000041,8000031,@month,@month,50,2,1,6000001,(SELECT MIN(CodeNum) FROM procedurecode WHERE LaymanTerm<>''),'3','MO'),(8000042,8000031,@month,@month,60,2,2,6000001,(SELECT MAX(CodeNum) FROM procedurecode),'',''),
  (8000043,8000031,@month,@month,0,3,1,6000001,(SELECT CodeNum FROM procedurecode WHERE ProcCode='~GRP~'),'',''),(8000044,8000031,@month,@month,70,1,1,6000001,(SELECT MIN(CodeNum) FROM procedurecode WHERE LaymanTerm<>''),'14','B');
INSERT INTO procgroupitem (ProcGroupItemNum,ProcNum,GroupNum) VALUES (8000001,8000042,8000043),(8000002,8000041,8000043);
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,SigIsTopaz,Signature,Signature2) VALUES (8000001,8000031,8000043,@month,1,'Sample note of both',0,'',''),
  (8000002,8000031,8000041,@month,1,'Sample note',0,'',''),(8000003,8000031,8000041,@month + INTERVAL 1 HOUR,1,'Sample note, later',0,'','');
INSERT INTO perioexam (PerioExamNum,PatNum,ExamDate,ProvNum,DateTMeasureEdit,Note) VALUES (8000001,8000031,@month - INTERVAL 1 YEAR,1,@month,''),(8000002,8000031,@month,1,@month,'Sample exam');
INSERT INTO periomeasure (PerioExamNum,SequenceType,IntTooth,ToothValue,MBvalue,Bvalue,DBvalue,MLvalue,Lvalue,DLvalue) VALUES (8000001,4,3,-1,3,2,3,4,3,4),(8000002,4,3,-1,3,3,3,5,3,4),(8000002,0,3,1,-1,-1,-1,-1,-1,-1),
  (8000002,5,1,1,-1,-1,-1,-1,-1,-1);
INSERT INTO toothinitial (ToothInitialNum,PatNum,ToothNum,InitialType,Movement,DrawingSegment,DrawText) VALUES (8000001,8000031,'1',0,0,'','');
INSERT INTO cpt (CptCode,Description) VALUES ('99906','Sample counseling');
INSERT INTO intervention (InterventionNum,PatNum,ProvNum,CodeValue,CodeSystem,Note,DateEntry,CodeSet) VALUES (8000001,8000031,1,'99906','CPT','Sample note',@month,0),(8000002,8000031,1,'99907','CPT','Not in the list',@month,0);
INSERT INTO encounter (EncounterNum,PatNum,ProvNum,CodeValue,CodeSystem,Note,DateEncounter) VALUES (8000001,8000031,1,'99906','CPT','',@month),(8000002,8000031,1,'99907','CPT','',@month - INTERVAL 1 DAY);
INSERT INTO allergydef (AllergyDefNum,Description,SnomedType,MedicationNum,UniiCode) VALUES (8000001,'Sample pollen',0,0,'');
INSERT INTO allergy (AllergyNum,AllergyDefNum,PatNum,Reaction,StatusIsActive) VALUES (8000001,8000001,8000031,'Sample reaction',1),(8000002,8000001,8000031,'',1);
INSERT INTO ehrtrigger (EhrTriggerNum,Description,ProblemSnomedList,ProblemIcd9List,ProblemIcd10List,ProblemDefNumList,MedicationNumList,RxCuiList,CvxList,AllergyDefNumList,DemographicsList,LabLoincList,VitalLoincList,Instructions,Bibliography,Cardinality)
  VALUES (8000001,'Sample rule','','','','','','','',' 8000001 ','','','','Sample instructions','Sample source',0),(8000002,'Sample rule of two','','','','','','','',' 8000001 ','age,>=1','','','','',2);
INSERT INTO documentadjust (DocumentAdjustNum,DocNum,Gamma,Sharpen,Smooth,IsAutoContrast,IsInverted,TrimStartMs,TrimEndMs) VALUES (8000001,8000001,1.2,10,0,1,0,0,0);
INSERT INTO imagedraw (ImageDrawNum,DocNum,MountNum,ColorDraw,ColorBack,DrawingSegment,DrawText,FontSize,DrawType,ImageAnnotVendor,Details,PearlLayer,BetterDiagLayer) VALUES
  (8000001,8000001,0,-65536,0,'','10,10;Sample text',12,0,0,'',0,0),(8000002,0,8000001,-65536,0,'10,10;50,50','',0,1,0,'',0,0);
SET @code=(SELECT MIN(CodeNum) FROM procedurecode WHERE LaymanTerm<>'');
SET @codeother=(SELECT MAX(CodeNum) FROM procedurecode);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,ProcStatus,ProvNum,ClinicNum,CodeNum) VALUES
  (8000001,8000009,@month,50,1,1,6000001,@code),(8000002,8000010,@month,60,1,1,6000001,@codeother),(8000003,8000011,@month,70,1,2,6000002,@code),(8000004,8000009,@month,80,1,1,6000001,@codeother);
INSERT INTO referral (ReferralNum,LName,FName,MName) VALUES (8000001,'Specialist','Sam','T'),(8000002,'Sample Surgery','','');
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,RefToStatus,Note,ProcNum,DateProcComplete) VALUES
  (8000001,8000001,8000009,0,@month,0,1,'Sample note',8000001,'0001-01-01'),(8000002,8000002,8000010,0,@month,0,0,'',8000002,'0001-01-01'),
  (8000003,8000001,8000011,0,@month + INTERVAL 1 DAY,0,1,'',8000003,'0001-01-01'),(8000004,8000002,8000009,1,@month + INTERVAL 2 DAY,0,3,'',8000004,@month + INTERVAL 3 DAY);
INSERT INTO userodapptview (UserNum,ClinicNum,ApptViewNum) VALUES (6000001,0,2),(6000001,6000001,3),(6000005,6000001,4);
UPDATE program SET Enabled=1 WHERE ProgName IN ('DentalStudio','PreXionViewer');
UPDATE programproperty SET PropertyValue='sample-1' WHERE PropertyDesc='UserPassword' AND ProgramNum=(SELECT ProgramNum FROM program WHERE ProgName='DentalStudio');
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum,SSN,Birthdate,ChartNumber,EmployerNum,ResponsParty) VALUES
  (8000012,'Example','Gus',8000012,1,6000001,'000000002','1975-03-04','41',(SELECT MIN(EmployerNum) FROM employer),0),(8000013,'Example','Hal',8000012,1,6000001,'','2018-03-04','',0,8000012);
INSERT INTO guardian (GuardianNum,PatNumChild,PatNumGuardian,Relationship,IsGuardian) VALUES (8000001,8000013,8000012,0,1);
INSERT INTO patientrace (PatientRaceNum,PatNum,Race,CdcrecCode) VALUES (8000001,8000012,0,'2106-3');
INSERT INTO referral (ReferralNum,LName,FName,PatNum,SSN,IsDoctor) VALUES (8000011,'Example','Ivy',0,'000000003',1),(8000012,'Example','Gus',8000012,'000000002',0),(8000013,'Example','Joy',0,'',0);
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,Note) VALUES (8000011,8000011,8000012,1,'2026-02-01',0,'Sample note'),(8000012,8000012,8000013,1,'2026-02-02',1,''),
  (8000013,8000011,8000013,2,'2026-02-03',0,'');
INSERT INTO referralcliniclink (ReferralClinicLinkNum,ReferralNum,ClinicNum) VALUES (8000001,8000011,6000001),(8000002,8000011,6000002);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,Note,ReferralNum,UserNum) VALUES (8000001,0,'2026-02-04 10:00:00','Sample note',8000011,6000001);
INSERT INTO lettermerge (LetterMergeNum,Description,TemplateName,DataFileName) VALUES (8000001,'Sample merge with every field','sample.docx','sample.txt');
INSERT INTO lettermergefield (FieldNum,LetterMergeNum,FieldName) VALUES
  (8000001,8000001,'PatNum'),(8000002,8000001,'LName'),(8000003,8000001,'FName'),(8000004,8000001,'MiddleI'),(8000005,8000001,'Preferred'),(8000006,8000001,'Title'),(8000007,8000001,'Salutation'),(8000008,8000001,'Address'),(8000009,8000001,'Address2'),(8000010,8000001,'City'),(8000011,8000001,'State'),(8000012,8000001,'Zip'),
  (8000013,8000001,'HmPhone'),(8000014,8000001,'WkPhone'),(8000015,8000001,'WirelessPhone'),(8000016,8000001,'Birthdate'),(8000017,8000001,'Email'),(8000018,8000001,'SSN'),(8000019,8000001,'Gender'),(8000020,8000001,'PatStatus'),(8000021,8000001,'Position'),(8000022,8000001,'CreditType'),(8000023,8000001,'BillingType'),(8000024,8000001,'ChartNumber'),
  (8000025,8000001,'PriProv'),(8000026,8000001,'SecProv'),(8000027,8000001,'FeeSched'),(8000028,8000001,'ApptModNote'),(8000029,8000001,'AddrNote'),(8000030,8000001,'EstBalance'),(8000031,8000001,'FamFinUrgNote'),(8000032,8000001,'Guarantor'),(8000033,8000001,'ImageFolder'),(8000034,8000001,'MedUrgNote'),(8000035,8000001,'NextAptNum'),(8000036,8000001,'SchoolName'),
  (8000037,8000001,'StudentStatus'),(8000038,8000001,'MedicaidID'),(8000039,8000001,'Bal_0_30'),(8000040,8000001,'Bal_31_60'),(8000041,8000001,'Bal_61_90'),(8000042,8000001,'BalOver90'),(8000043,8000001,'InsEst'),(8000044,8000001,'BalTotal'),(8000045,8000001,'EmployerNum'),(8000046,8000001,'Race'),(8000047,8000001,'County'),(8000048,8000001,'GradeSchool'),
  (8000049,8000001,'GradeLevel'),(8000050,8000001,'Urgency'),(8000051,8000001,'DateFirstVisit'),(8000052,8000001,'Age'),(8000053,8000001,'SiteDescription'),(8000054,8000001,'DateOfLastSavedTP'),(8000055,8000001,'TPResponsPartyNameFL'),(8000056,8000001,'TPResponsPartyAddress'),(8000057,8000001,'TPResponsPartyCityStZip'),(8000058,8000001,'DateRecallDue'),(8000059,8000001,'NextSchedAppt'),(8000060,8000001,'CarrierName'),
  (8000061,8000001,'CarrierAddress'),(8000062,8000001,'CarrierAddress2'),(8000063,8000001,'CarrierCityStZip'),(8000064,8000001,'SubscriberNameFL'),(8000065,8000001,'SubscriberID'),(8000066,8000001,'referral.LName'),(8000067,8000001,'referral.FName'),(8000068,8000001,'referral.MName'),(8000069,8000001,'referral.Title'),(8000070,8000001,'referral.Address'),(8000071,8000001,'referral.Address2'),(8000072,8000001,'referral.City'),
  (8000073,8000001,'referral.ST'),(8000074,8000001,'referral.Zip'),(8000075,8000001,'referral.Telephone'),(8000076,8000001,'referral.Phone2'),(8000077,8000001,'referral.Email'),(8000078,8000001,'referral.IsHidden');
INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ImgType,DegreesRotated,Note,SigIsTopaz,Signature,CropX,CropY,CropW,CropH,WindowingMin,WindowingMax,MountItemNum,RawBase64,Thumbnail,
  ExternalGUID,ExternalSource,ProvNum,IsCropOld,OcrResponseData,PrintHeading,ChartLetterStatus,UserNum,ChartLetterHash) VALUES
  (8000005,'Sample chart letter',@month,0,8000021,'sample5.docx',0,0,'',0,'',0,0,0,0,0,0,0,'','','','None',1,0,'',0,2,1,'00112233445566778899AABBCCDDEEFF'),
  (8000006,'Sample chart letter',@month,0,8000021,'sample6.docx',0,0,'Sample note',0,'',0,0,0,0,0,0,0,'','','','None',0,0,'',0,1,1,'FFEEDDCCBBAA99887766554433221100');
INSERT INTO creditcard (CreditCardNum,PatNum,Address,Zip,XChargeToken,CCNumberMasked,CCExpiration,ItemOrder,ChargeAmt,Note,PayPlanNum,PayConnectToken,Procedures,CCSource,ClinicNum,ExcludeProcSync,PaySimpleToken,
  ChargeFrequency,CanChargeWhenNoBal,PaymentType,IsRecurringActive,Nickname,CardHolderName) VALUES
  (8000001,8000001,'','','sample-token-1','XXXXXXXXXXXX1111','2029-05-31',0,0,'',0,'','',1,0,0,'','',0,0,0,'',''),
  (8000002,8000002,'','','','XXXXXXXXXXXX2222','2029-06-30',0,0,'',0,'sample-token-2','',4,0,0,'','',0,0,0,'','');";

		///<summary>Insurance payments: one that is not finished, with claims of two patients whose numbers have a gap and one of which has another clinic than its procedures; one on a deposit of its own, with an EOB, whose work
		///has a claim to a further insurance; and others. Claims that were sent, received with an amount on no payment, and a pre-authorization. Deposits: of two clinics with an accounting transaction, one without a payment,
		///one without a clinic, and payments on none, one of them of a type that is on no slip.</summary>
		private const string SQL_PAYMENTS=@"
INSERT INTO definition (DefNum,Category,ItemOrder,ItemName,ItemValue,ItemColor,IsHidden) VALUES (8000001,10,801,'Sample check','',0,0),(8000002,10,802,'Sample, on no slip','N',0,0),(8000003,32,801,'Sample insurance check','',0,0),
  (8000004,40,801,'Sample group','',0,0),(8000005,48,801,'Sample account','',0,0);
UPDATE preference SET ValueString='1' WHERE PrefName='ShowAutoDeposit';
INSERT INTO patient (PatNum,LName,FName,MiddleI,Preferred,Guarantor,PriProv,ClinicNum) VALUES (8000321,'Sampleton','Gus','R','',8000321,1,6000001),(8000322,'Example','Hal','','Hap',8000322,1,6000002);
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID,DateEffective) VALUES (8000321,@plan,8000321,'S21','2025-02-01'),(8000322,(SELECT MAX(PlanNum) FROM insplan),8000322,'S22','2024-02-01');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ProvBill,ClaimFee,ClaimType,ClinicNum,InsSubNum,ClaimIdentifier) VALUES
  (8000321,8000321,CURDATE() - INTERVAL 10 DAY,CURDATE() - INTERVAL 9 DAY,'S','0001-01-01',@plan,1,1,120.5,'P',6000001,8000321,'8000321/8000321'),
  (8000322,8000321,CURDATE() - INTERVAL 40 DAY,CURDATE() - INTERVAL 39 DAY,'R',CURDATE() - INTERVAL 5 DAY,@plan,1,1,200,'P',6000001,8000321,'8000321/8000322'),
  (8000323,8000322,CURDATE() - INTERVAL 41 DAY,CURDATE() - INTERVAL 40 DAY,'R',CURDATE() - INTERVAL 5 DAY,@plan,2,1,90,'P',6000002,8000322,'8000322/8000323'),
  (8000324,8000322,CURDATE() - INTERVAL 50 DAY,CURDATE() - INTERVAL 49 DAY,'R',CURDATE() - INTERVAL 20 DAY,@plan,1,1,60,'P',6000002,8000322,'8000322/8000324'),
  (8000325,8000322,CURDATE() - INTERVAL 11 DAY,CURDATE() - INTERVAL 9 DAY,'S','0001-01-01',@plan,1,1,45,'P',0,8000322,'8000322/8000325'),
  (8000326,8000321,CURDATE() - INTERVAL 45 DAY,CURDATE() - INTERVAL 44 DAY,'R',CURDATE() - INTERVAL 6 DAY,@plan,1,1,75.25,'P',6000001,8000321,'8000321/8000326'),
  (8000327,8000321,CURDATE() - INTERVAL 45 DAY,'0001-01-01','W','0001-01-01',@plan,1,1,75.25,'S',6000001,8000321,'8000321/8000327'),
  (8000328,8000321,CURDATE() - INTERVAL 8 DAY,CURDATE() - INTERVAL 8 DAY,'S','0001-01-01',@plan,1,1,500,'PreAuth',6000001,8000321,'8000321/8000328'),
  (8000329,8000322,CURDATE() - INTERVAL 12 DAY,CURDATE() - INTERVAL 9 DAY,'S','0001-01-01',@plan,1,1,46,'P',6000003,8000322,'8000322/8000329');
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,BankBranch,Note,ClinicNum,DepositNum,CarrierName,DateIssued,IsPartial,PayType,PayGroup) VALUES
  (8000321,CURDATE() - INTERVAL 5 DAY,200,'3001','98-1','Sample check note',6000001,0,'Example Dental',CURDATE() - INTERVAL 7 DAY,1,8000003,0),
  (8000322,CURDATE() - INTERVAL 6 DAY,60.2,'3002','98-2','',6000001,8000321,'Example Dental','0001-01-01',0,8000003,8000004),
  (8000323,CURDATE() - INTERVAL 4 DAY,15.5,'3003','','',6000002,0,'Example Dental','0001-01-01',0,8000003,0),
  (8000324,CURDATE() - INTERVAL 4 DAY,20,'3004','','',0,0,'Example Dental','0001-01-01',0,8000003,8000004),
  (8000325,CURDATE() - INTERVAL 100 DAY,33,'3005','','',6000003,8000322,'Example Dental','0001-01-01',0,8000003,0),
  (8000326,CURDATE() - INTERVAL 3 DAY,0,'3006','','',6000001,0,'Example Dental','0001-01-01',0,8000003,0);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayAmt,Status,ClaimPaymentNum,PlanNum,InsSubNum,DateCP,ProcDate,ClinicNum,PaymentRow) VALUES
  (8000321,8000121,8000321,8000321,1,120.5,0,0,0,@plan,8000321,CURDATE() - INTERVAL 10 DAY,CURDATE() - INTERVAL 10 DAY,6000001,0),
  (8000322,8000122,8000322,8000321,1,150,100,1,8000321,@plan,8000321,CURDATE() - INTERVAL 5 DAY,CURDATE() - INTERVAL 40 DAY,6000001,2),
  (8000323,8000123,8000322,8000321,1,50,30.1,1,8000321,@plan,8000321,CURDATE() - INTERVAL 5 DAY,CURDATE() - INTERVAL 40 DAY,6000001,2),
  (8000324,8000124,8000323,8000322,2,90,50.2,1,8000321,@plan,8000322,CURDATE() - INTERVAL 5 DAY,CURDATE() - INTERVAL 41 DAY,6000003,5),
  (8000325,8000125,8000324,8000322,1,60,20,1,0,@plan,8000322,CURDATE() - INTERVAL 20 DAY,CURDATE() - INTERVAL 50 DAY,6000002,0),
  (8000326,8000126,8000325,8000322,1,45,0,0,0,@plan,8000322,CURDATE() - INTERVAL 11 DAY,CURDATE() - INTERVAL 11 DAY,0,0),
  (8000327,8000127,8000326,8000321,1,75.25,60.2,1,8000322,@plan,8000321,CURDATE() - INTERVAL 6 DAY,CURDATE() - INTERVAL 45 DAY,6000001,1),
  (8000328,8000127,8000327,8000321,1,75.25,0,0,0,@plan,8000321,CURDATE() - INTERVAL 45 DAY,CURDATE() - INTERVAL 45 DAY,6000001,0),
  (8000329,8000128,8000328,8000321,1,500,0,2,0,@plan,8000321,CURDATE() - INTERVAL 8 DAY,CURDATE() - INTERVAL 8 DAY,6000001,0),
  (8000330,8000129,8000329,8000322,1,46,0,0,0,@plan,8000322,CURDATE() - INTERVAL 12 DAY,CURDATE() - INTERVAL 12 DAY,6000003,0);
INSERT INTO eobattach (EobAttachNum,ClaimPaymentNum,DateTCreated,FileName) VALUES (8000321,8000322,CURDATE(),'sample.jpg');
INSERT INTO deposit (DepositNum,DateDeposit,BankAccountInfo,Amount,Memo,Batch,DepositAccountNum) VALUES
  (8000321,CURDATE() - INTERVAL 6 DAY,'Example Bank 555',60.2,'','A1',8000005),
  (8000322,CURDATE() - INTERVAL 3 DAY,'Example Bank 555',103,'Sample memo','B1',0),
  (8000323,CURDATE() - INTERVAL 7 DAY,'Example Bank 555',0,'','B0',0),
  (8000324,CURDATE() - INTERVAL 1 DAY,'Example Bank 555',12,'','B2',0);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,BankBranch,PatNum,ClinicNum,DateEntry,DepositNum) VALUES
  (8000321,8000001,CURDATE() - INTERVAL 5 DAY,50,'2001','98-3',8000321,6000001,CURDATE(),8000322),
  (8000322,8000001,CURDATE() - INTERVAL 6 DAY,20,'2002','',8000322,6000002,CURDATE(),8000322),
  (8000323,8000001,CURDATE() - INTERVAL 1 DAY,12,'2003','',8000322,0,CURDATE(),8000324),
  (8000324,8000001,CURDATE() - INTERVAL 2 DAY,61,'2004','98-3',8000321,6000001,CURDATE(),0),
  (8000325,8000001,CURDATE() - INTERVAL 2 DAY,62.75,'2005','',8000322,6000002,CURDATE(),0),
  (8000326,8000001,CURDATE() - INTERVAL 1 DAY,63,'2006','',8000322,0,CURDATE(),0),
  (8000327,8000002,CURDATE() - INTERVAL 1 DAY,64,'2007','',8000322,6000001,CURDATE(),0);
INSERT INTO account (AccountNum,Description,AcctType,BankNumber) VALUES (8000321,'Sample checking',"+ASSET+@",''),(8000322,'Sample income',"+INCOME+@",'');
INSERT INTO transaction (TransactionNum,DateTimeEntry,UserNum,DepositNum) VALUES (8000321,NOW(),6000001,8000322);
INSERT INTO journalentry (JournalEntryNum,TransactionNum,AccountNum,DateDisplayed,DebitAmt,CreditAmt,Memo,Splits,CheckNumber) VALUES
  (8000321,8000321,8000322,CURDATE() - INTERVAL 3 DAY,0,103,'','',''),(8000322,8000321,8000321,CURDATE() - INTERVAL 3 DAY,103,0,'','','');";

		///<summary>Adjustments: on a procedure of two units with insurance, a payment and others; on a payment, on a payment plan, of a discount plan and alone. Recurring charges of each status, of three clinics and none, by a
		///person and by the automatic run; one of a patient who is gone, and one whose payment is.</summary>
		private const string SQL_ACCOUNT=@"
INSERT INTO definition (DefNum,Category,ItemOrder,ItemName,ItemValue,ItemColor,IsHidden) VALUES (8000006,1,801,'Sample discount plan','dp',0,0),(8000007,1,802,'Sample addition','+',0,0),(8000008,1,803,'Sample courtesy','-',0,0);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcStatus,ProcFee,UnitQty,ToothNum,Surf,ProvNum,CodeNum,ClinicNum) VALUES
  (8000121,8000321,CURDATE() - INTERVAL 10 DAY,2,120.5,1,'8','',1,(SELECT MIN(CodeNum) FROM procedurecode),6000001),
  (8000122,8000321,CURDATE() - INTERVAL 40 DAY,2,75,2,'30','MO',1,(SELECT MIN(CodeNum) FROM procedurecode),6000001);
UPDATE claimproc SET InsPayEst=40.5,WriteOffEst=12,WriteOffEstOverride=10,WriteOff=9 WHERE ClaimProcNum=8000321;
UPDATE claimproc SET WriteOff=15.25 WHERE ClaimProcNum=8000322;
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,DateEntry,ClinicNum,ProcNum) VALUES
  (8000331,CURDATE() - INTERVAL 3 DAY,-10,8000321,8000008,1,'Sample note',CURDATE() - INTERVAL 40 DAY,CURDATE(),6000001,8000122),
  (8000332,CURDATE() - INTERVAL 3 DAY,5.25,8000321,8000007,1,'',CURDATE() - INTERVAL 40 DAY,CURDATE(),6000001,8000122),
  (8000333,CURDATE() - INTERVAL 3 DAY,30,8000321,8000007,1,'',CURDATE() - INTERVAL 3 DAY,CURDATE(),0,0),
  (8000334,CURDATE() - INTERVAL 2 DAY,40,8000321,8000007,2,'',CURDATE() - INTERVAL 2 DAY,CURDATE(),6000001,0),
  (8000335,CURDATE() - INTERVAL 2 DAY,-12,8000321,8000006,1,'',CURDATE() - INTERVAL 10 DAY,CURDATE(),6000001,8000121);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,ProcNum,DatePay,DateEntry,ClinicNum,AdjNum) VALUES
  (8000331,20,8000321,CURDATE(),8000321,1,8000122,CURDATE() - INTERVAL 5 DAY,CURDATE(),6000001,0),(8000332,30,8000321,CURDATE(),8000321,1,0,CURDATE() - INTERVAL 5 DAY,CURDATE(),6000001,8000333);
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,Note,IsDynamic) VALUES (8000321,8000321,8000321,CURDATE(),'',1);
INSERT INTO payplanlink (PayPlanLinkNum,PayPlanNum,LinkType,FKey) VALUES (8000321,8000321,"+PAYPLAN_ADJUSTMENT+@",8000334);
INSERT INTO recurringcharge (RecurringChargeNum,PatNum,ClinicNum,DateTimeCharge,ChargeStatus,FamBal,PayPlanDue,TotalDue,RepeatAmt,ChargeAmt,UserNum,PayNum,CreditCardNum,ErrorMsg) VALUES
  (8000321,8000321,6000001,NOW() - INTERVAL 1 DAY,1,150.5,0,150.5,50,50,6000001,8000321,8000001,''),(8000322,8000322,6000002,NOW() - INTERVAL 1 DAY,3,80,20.25,100.25,60,60,0,0,8000002,'Sample: declined'),
  (8000323,8000322,0,NOW() - INTERVAL 2 DAY,2,80,0,80,60,60,0,0,8000002,'Sample: no answer'),(8000324,8000999,6000001,NOW() - INTERVAL 3 DAY,1,10,0,10,10,10,0,8000322,8000001,''),
  (8000325,8000321,6000003,NOW() - INTERVAL 4 DAY,0,10,0,10,10,10,6000001,0,8000001,''),(8000326,8000321,6000001,NOW() - INTERVAL 100 DAY,1,45,0,45,45,45,0,8000998,8000001,'');";

		///<summary>Older payment plans: a patient's with a planned procedure, payments and a guarantor of another family; a closed one; an insurance's with a payment that is on no check yet.</summary>
		private const string SQL_PLANS=@"
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum) VALUES (8000341,'Sampleton','Ivy',8000341,1,6000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcStatus,ProcFee,UnitQty,ToothNum,Surf,ProvNum,CodeNum,ClinicNum) VALUES
  (8000131,8000341,CURDATE(),1,250,1,'14','MOD',1,(SELECT MIN(CodeNum) FROM procedurecode),6000001),(8000132,8000341,CURDATE() - INTERVAL 60 DAY,2,300,1,'','',2,(SELECT MIN(CodeNum)+1 FROM procedurecode),6000001),
  (8000135,8000341,CURDATE() - INTERVAL 10 DAY,2,95,1,'','',2,(SELECT MIN(CodeNum) FROM procedurecode),6000001);
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,Note,IsDynamic,CompletedAmt,NumberOfPayments,PayAmt,IsClosed,PlanNum,InsSubNum) VALUES
  (8000331,8000341,8000322,CURDATE() - INTERVAL 50 DAY,'Sample terms',0,300,5,0,0,0,0),(8000332,8000341,8000341,CURDATE() - INTERVAL 90 DAY,'',0,50,1,50,1,0,0),
  (8000333,8000321,0,CURDATE() - INTERVAL 50 DAY,'',0,100,2,0,0,@plan,8000321);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Interest,Note,ProvNum,ClinicNum,ChargeType,ProcNum) VALUES
  (8000331,8000331,8000322,8000341,CURDATE() - INTERVAL 45 DAY,100,1.5,'',1,6000001,0,0),(8000332,8000331,8000322,8000341,CURDATE() - INTERVAL 15 DAY,100,1.25,'',1,6000001,0,0),
  (8000333,8000331,8000322,8000341,CURDATE() + INTERVAL 15 DAY,350,0,'',1,-1,0,0),(8000334,8000331,8000341,8000341,CURDATE() - INTERVAL 50 DAY,300,0,'Sample credit',1,6000001,1,8000132),
  (8000335,8000331,8000341,8000341,'9999-12-31',250,0,'',1,6000001,1,8000131),(8000336,8000332,8000341,8000341,CURDATE() - INTERVAL 80 DAY,50,0,'Close Out Charge',1,6000001,0,0),
  (8000337,8000333,0,8000321,CURDATE() - INTERVAL 45 DAY,100,0,'',1,6000001,0,0);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,BankBranch,PatNum,ClinicNum,DateEntry) VALUES (8000331,8000001,CURDATE() - INTERVAL 40 DAY,130,'2101','',8000322,6000001,CURDATE() - INTERVAL 40 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum,PayPlanNum,PayPlanChargeNum) VALUES
  (8000341,101.5,8000341,CURDATE(),8000331,1,CURDATE() - INTERVAL 40 DAY,CURDATE() - INTERVAL 40 DAY,6000001,8000331,8000331),(8000342,20,8000341,CURDATE(),8000331,1,CURDATE() - INTERVAL 40 DAY,CURDATE() - INTERVAL 40 DAY,6000001,8000332,8000336),
  (8000343,7,8000341,CURDATE(),8000997,1,CURDATE() - INTERVAL 30 DAY,CURDATE() - INTERVAL 30 DAY,6000001,8000331,8000332),(8000344,8.5,8000341,CURDATE(),8000331,1,CURDATE() - INTERVAL 40 DAY,CURDATE() - INTERVAL 40 DAY,6000001,0,0);
UPDATE claimproc SET PayPlanNum=8000333 WHERE ClaimProcNum IN (8000322,8000323,8000327);
UPDATE payplan SET PayAmt=20,DatePayPlanStart=CURDATE() - INTERVAL 40 DAY,ChargeFrequency=3,DynamicPayPlanTPOption=1,APR=6,Note='Sample dynamic terms' WHERE PayPlanNum=8000321;
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcStatus,ProcFee,UnitQty,ToothNum,Surf,ProvNum,CodeNum,ClinicNum) VALUES
  (8000133,8000321,CURDATE() - INTERVAL 45 DAY,2,90,1,'19','O',1,(SELECT MIN(CodeNum) FROM procedurecode),6000001),(8000134,8000321,CURDATE(),1,77.5,1,'20','',1,(SELECT MIN(CodeNum) FROM procedurecode),6000001);
INSERT INTO payplanlink (PayPlanLinkNum,PayPlanNum,LinkType,FKey) VALUES (8000322,8000321,"+PAYPLAN_PROCEDURE+@",8000133),(8000323,8000321,"+PAYPLAN_PROCEDURE+@",8000134);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Interest,Note,ProvNum,ClinicNum,ChargeType,LinkType,FKey) VALUES
  (8000341,8000321,8000321,8000321,CURDATE() - INTERVAL 40 DAY,20,0,'',1,6000001,0,"+PAYPLAN_PROCEDURE+@",8000133);";

		///<summary>Automatic ortho claims: a patient with two coverages that are due, of two bandings of which the first counts, with claims sent; one in another clinic, by a code of the plan's own, and with one that is not due yet;
		///and one without a banding. Two ortho cases: one with a payment plan, two visits in another order than their numbers and an attachment whose procedure is gone, and a transfer. An ortho chart that somebody holds, with
		///two rows of the same moment and one without a cell, and one that is empty.</summary>
		private const string SQL_ORTHO=@"
INSERT INTO procedurecode (CodeNum,ProcCode,Descript,AbbrDesc,ProcCat) VALUES (8000401,'D8080.t','Sample banding','SampBand',(SELECT MIN(DefNum) FROM definition WHERE Category=11)),
  (8000402,'D8670.t','Sample visit','SampVisit',(SELECT MIN(DefNum) FROM definition WHERE Category=11));
UPDATE preference SET ValueString='8000401' WHERE PrefName='OrthoPlacementProcsList';
UPDATE preference SET ValueString='8000402' WHERE PrefName='OrthoAutoProcCodeNum';
UPDATE preference SET ValueString='24' WHERE PrefName='OrthoDefaultMonthsTreat';
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum) VALUES (8000401,'Example','Ivy',8000401,1,6000001),(8000402,'Sampleton','Jo',8000402,1,6000002),(8000403,'Example','Kit',8000403,1,6000001);
INSERT INTO patientnote (PatNum,OrthoMonthsTreatOverride,UserNumOrthoLocked) VALUES (8000401,18,6000001),(8000402,-1,0),(8000403,-1,0);
INSERT INTO insplan (PlanNum,CarrierNum,GroupName,OrthoType,OrthoAutoProcCodeNumOverride,OrthoAutoFeeBilled) SELECT 8000401,CarrierNum,'Sample ortho',2,0,150 FROM insplan WHERE PlanNum=@plan;
INSERT INTO insplan (PlanNum,CarrierNum,GroupName,OrthoType,OrthoAutoProcCodeNumOverride,OrthoAutoFeeBilled) SELECT 8000402,CarrierNum,'Sample ortho, own code',2,8000401,175 FROM insplan WHERE PlanNum=@plan;
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID,DateEffective) VALUES (8000401,8000401,8000401,'S41','2025-02-01'),(8000402,8000402,8000402,'S42','2025-02-01'),(8000403,8000401,8000403,'S43','2025-02-01'),
  (8000404,8000402,8000401,'S44','2025-02-01'),(8000405,8000401,8000402,'S45','2025-02-01');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum,OrthoAutoNextClaimDate,OrthoAutoFeeBilledOverride) VALUES
  (8000401,8000401,1,0,8000401,CURDATE() - INTERVAL 10 DAY,-1),(8000402,8000401,2,0,8000404,CURDATE() - INTERVAL 10 DAY,90),(8000403,8000402,1,0,8000402,CURDATE(),-1),
  (8000404,8000403,1,0,8000403,CURDATE() - INTERVAL 40 DAY,-1),(8000405,8000402,2,0,8000405,CURDATE() + INTERVAL 5 DAY,-1);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcStatus,ProcFee,UnitQty,ProvNum,CodeNum,ClinicNum) VALUES
  (8000401,8000401,CURDATE() - INTERVAL 200 DAY,2,1000,1,1,8000401,6000001),(8000402,8000401,CURDATE() - INTERVAL 100 DAY,2,500,1,2,8000401,6000002),
  (8000403,8000402,CURDATE() - INTERVAL 150 DAY,2,900,1,2,8000401,6000002),(8000404,8000401,CURDATE() - INTERVAL 40 DAY,2,75.5,2,1,8000402,6000001),
  (8000405,8000401,CURDATE() - INTERVAL 70 DAY,2,75.5,1,1,8000402,6000001),(8000406,8000401,CURDATE() + INTERVAL 300 DAY,1,250,1,1,8000401,6000001);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ProvBill,ClaimFee,ClaimType,ClinicNum,InsSubNum,ClaimIdentifier) VALUES
  (8000401,8000401,CURDATE() - INTERVAL 40 DAY,CURDATE() - INTERVAL 39 DAY,'S','0001-01-01',8000401,1,1,150,'P',6000001,8000401,'8000401/8000401'),
  (8000402,8000401,CURDATE() - INTERVAL 70 DAY,CURDATE() - INTERVAL 69 DAY,'R',CURDATE() - INTERVAL 60 DAY,8000401,1,1,150,'P',6000001,8000401,'8000401/8000402');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayAmt,Status,ClaimPaymentNum,PlanNum,InsSubNum,DateCP,ProcDate,ClinicNum) VALUES
  (8000401,8000404,8000401,8000401,1,150,0,0,0,8000401,8000401,CURDATE() - INTERVAL 40 DAY,CURDATE() - INTERVAL 40 DAY,6000001),
  (8000402,8000405,8000402,8000401,1,150,0,1,0,8000401,8000401,CURDATE() - INTERVAL 60 DAY,CURDATE() - INTERVAL 70 DAY,6000001);
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,Note,IsDynamic) VALUES (8000401,8000401,8000401,CURDATE(),'',1);
INSERT INTO orthocase (OrthoCaseNum,PatNum,ProvNum,ClinicNum,Fee,FeeInsPrimary,FeeInsSecondary,FeePat,BandingDate,DebondDate,DebondDateExpected,IsTransfer,OrthoType,IsActive) VALUES
  (8000401,8000401,1,6000001,5000,1500.25,500,2999.75,CURDATE() - INTERVAL 200 DAY,'0001-01-01',CURDATE() + INTERVAL 300 DAY,0,0,1),
  (8000402,8000402,2,6000002,1200,0,0,1200,CURDATE() - INTERVAL 150 DAY,CURDATE() - INTERVAL 5 DAY,'0001-01-01',1,0,0);
INSERT INTO orthoschedule (OrthoScheduleNum,BandingDateOverride,DebondDateOverride,BandingAmount,VisitAmount,DebondAmount,IsActive) VALUES
  (8000401,'0001-01-01','0001-01-01',1000,150.5,250,1),(8000402,CURDATE() - INTERVAL 160 DAY,CURDATE() - INTERVAL 4 DAY,0,100,0,0);
INSERT INTO orthoplanlink (OrthoPlanLinkNum,OrthoCaseNum,LinkType,FKey,IsActive) VALUES (8000401,8000401,0,8000401,1),(8000402,8000401,2,8000401,1),(8000403,8000402,0,8000402,0);
INSERT INTO orthoproclink (OrthoProcLinkNum,OrthoCaseNum,ProcNum,ProcLinkType) VALUES (8000401,8000401,8000401,0),(8000402,8000401,8000404,2),(8000403,8000401,8000405,2),(8000404,8000401,8000406,1),(8000405,8000401,8000998,2);
INSERT INTO orthochartrow (OrthoChartRowNum,PatNum,DateTimeService,UserNum,ProvNum,Signature) VALUES (8000401,8000401,CURDATE() - INTERVAL 40 DAY + INTERVAL 9 HOUR,6000001,1,'sample'),
  (8000402,8000401,CURDATE() - INTERVAL 70 DAY + INTERVAL 10 HOUR,0,2,''),(8000403,8000401,CURDATE() - INTERVAL 70 DAY + INTERVAL 10 HOUR,0,0,''),(8000404,8000402,CURDATE() - INTERVAL 20 DAY,0,1,'');
INSERT INTO orthochart (OrthoChartNum,PatNum,DateService,FieldName,FieldValue,UserNum,ProvNum,OrthoChartRowNum) VALUES (8000401,8000401,CURDATE() - INTERVAL 40 DAY,'Wire','Sample 16',0,0,8000401),
  (8000402,8000401,CURDATE() - INTERVAL 40 DAY,'Elastics','Sample',0,0,8000401),(8000403,8000401,CURDATE() - INTERVAL 70 DAY,'Wire','Sample 14',0,0,8000402),(8000404,8000402,CURDATE() - INTERVAL 20 DAY,'Wire','Sample 18',0,0,8000404);
INSERT INTO patfield (PatNum,FieldName,FieldValue) VALUES (8000401,'Sample field','violet'),(8000401,'Another field','2');";

		///<summary>Supplies with lots, a stock count and materials, time cards, and accounting with entries on both sides of a year's end, two reconciles and a document; a transaction whose deposit and payment are gone.</summary>
		private const string SQL_OFFICE=@"
INSERT INTO supplyneeded (SupplyNeededNum,Description,DateAdded) VALUES (8000003,'Second',CURDATE()),(8000002,'First',CURDATE()),(8000004,'Before',CURDATE() - INTERVAL 1 DAY);
INSERT INTO supplylot (SupplyLotNum,SupplyNum,LotNumber,DateExpiry,QtyOnHand,SupplyOrderItemNum,DateTimeEntry) VALUES (8000001,6000005,'LOT-A',@day,1,6000003,NOW()),(8000002,6000005,'LOT-B',@day,0,0,NOW());
INSERT INTO supplysetting (SupplyNum,ReorderLevel,IsLotTracked,IsImplant) VALUES (6000005,1,1,1);
INSERT INTO supplyproccode (CodeNum,SupplyNum,Quantity,ItemOrder) SELECT CodeNum,6000005,1,0 FROM procedurecode ORDER BY CodeNum LIMIT 2;
INSERT INTO supplyprocpending (SupplyProcPendingNum,ProcNum,PatNum,UserNum,DateTimeEntry) SELECT 8000001,ProcNum,PatNum,6000001,NOW() FROM procedurelog ORDER BY ProcNum LIMIT 1;
INSERT INTO supplyledger (SupplyLedgerNum,SupplyNum,SupplyLotNum,LedgerType,Quantity,UnitCost,ProcNum,PatNum,SupplyOrderItemNum,DispSupplyNum,UserNum,DateTimeEntry,Reason) VALUES
  (8000001,6000005,8000001,1,2,42,0,0,6000003,0,6000001,NOW() - INTERVAL 2 DAY,''),(8000002,6000005,8000001,2,-1,42,0,8000001,0,0,6000001,NOW() - INTERVAL 1 DAY,''),(8000003,6000005,0,5,3,42,0,0,0,0,6000001,NOW(),'Sample');
INSERT INTO supplycount (SupplyCountNum,CountStatus,UserNum,DateTimeEntry,UserNumClosed,Reason) VALUES (8000001,0,6000001,NOW(),0,'');
INSERT INTO supplycountline (SupplyCountLineNum,SupplyCountNum,SupplyNum,SupplyLotNum,LotNumber,QtyProgram,QtyCounted,QtyPosted,UserNum,DateTimeEntry) VALUES (8000001,8000001,6000005,8000001,'LOT-A',1,1,0,6000001,NOW());
INSERT INTO dispsupply (DispSupplyNum,SupplyNum,ProvNum,DateDispensed,DispQuantity,Note) VALUES (8000002,6000001,1,CURDATE(),1,''),(8000001,6000001,1,CURDATE(),2,'Sample');
INSERT INTO clockevent (ClockEventNum,EmployeeNum,TimeEntered1,TimeDisplayed1,TimeEntered2,TimeDisplayed2,ClockStatus,Note,OTimeHours,Rate2Hours,Rate3Hours,ClinicNum) VALUES
  (8000001,6000001,CURDATE() - INTERVAL 3 DAY + INTERVAL 10 HOUR,CURDATE() - INTERVAL 3 DAY + INTERVAL 10 HOUR,CURDATE() - INTERVAL 3 DAY + INTERVAL 610 MINUTE,CURDATE() - INTERVAL 3 DAY + INTERVAL 610 MINUTE,2,'','-01:00:00','-01:00:00','-01:00:00',6000001),
  (8000002,6000011,CURDATE() + INTERVAL 1 SECOND,CURDATE() + INTERVAL 1 SECOND,'0001-01-01','0001-01-01',0,'','-01:00:00','-01:00:00','-01:00:00',6000002),
  (8000003,6000012,CURDATE() - INTERVAL 1 DAY,CURDATE() - INTERVAL 1 DAY,CURDATE() + INTERVAL 2 DAY,CURDATE() + INTERVAL 2 DAY,0,'Sample','-01:00:00','-01:00:00','-01:00:00',6000001),
  (8000004,6000013,CURDATE() - INTERVAL 1 DAY,CURDATE() - INTERVAL 1 DAY,CURDATE() - INTERVAL 1 HOUR,CURDATE() - INTERVAL 1 HOUR,1,'','-01:00:00','-01:00:00','-01:00:00',6000001),
  (8000005,6000013,CURDATE() - INTERVAL 5 HOUR,CURDATE() - INTERVAL 5 HOUR,'0001-01-01','0001-01-01',2,'','-01:00:00','-01:00:00','-01:00:00',6000001);
INSERT INTO timeadjust (TimeAdjustNum,EmployeeNum,TimeEntry,RegHours,OTimeHours,PtoHours,Note,IsAuto,ClinicNum) SELECT 8000001,6000001,DateStart,'00:00:00','00:00:00','00:00:00','Sample note of the period',0,0 FROM payperiod
  WHERE DateStart<=CURDATE() AND DateStop>=CURDATE() LIMIT 1;
UPDATE supplier SET UserName='example',Password='not-a-secret' WHERE SupplierNum=6000001;
INSERT INTO account (AccountNum,Description,AcctType,BankNumber,Inactive,AccountColor,IsRetainedEarnings) VALUES (8000001,'Checking',0,'S-1',0,-1,0),(8000002,'Supplies',4,'',0,-1,0),
  (8000003,'Patient income',3,'',0,-1,0),(8000004,'Retained earnings',2,'',0,-1,1),(8000005,'Old savings',0,'',1,-1,0);
SET @january=MAKEDATE(YEAR(CURDATE()),1);
INSERT INTO transaction (TransactionNum,DateTimeEntry,UserNum,DepositNum,PayNum,SecUserNumEdit,TransactionInvoiceNum,NeedsReview) VALUES (8000001,NOW(),6000001,0,0,6000001,0,0),(8000002,NOW(),6000001,0,0,6000001,8000001,0),
  (8000003,NOW(),6000001,8000001,0,6000001,0,0),(8000004,NOW(),6000001,8000099,8000099,6000001,0,0);
INSERT INTO journalentry (JournalEntryNum,TransactionNum,AccountNum,DateDisplayed,DebitAmt,CreditAmt,Memo,Splits,CheckNumber,ReconcileNum,SecUserNumEntry,SecDateTEntry,SecUserNumEdit,Payee,Notes,NeedsReview) VALUES
  (8000001,8000001,8000001,@january - INTERVAL 40 DAY,500,0,'','Patient income','',8000001,6000001,NOW(),0,'','',0),(8000002,8000001,8000003,@january - INTERVAL 40 DAY,0,500,'','Checking','',0,6000001,NOW(),0,'','',0),
  (8000003,8000002,8000001,@january,0,60.25,'Gloves','Supplies','0101',8000002,6000001,NOW(),6000001,'Synthetic Supply','Sample note',1),(8000004,8000002,8000002,@january,60.25,0,'Gloves','Checking','0101',0,6000001,NOW(),6000001,'Synthetic Supply','Sample note',1),
  (8000006,8000003,8000003,@january,0,80,'','Checking','DEP',0,6000001,NOW(),0,'','',0),(8000005,8000003,8000001,@january,80,0,'','Patient income','DEP',0,6000001,NOW(),0,'','',0),
  (8000007,8000004,8000001,CURDATE(),20,0,'','Patient income','',0,6000001,NOW(),0,'','',0),(8000008,8000004,8000003,CURDATE(),0,20,'','Checking','',0,6000001,NOW(),0,'','',0);
INSERT INTO reconcile (ReconcileNum,AccountNum,StartingBal,EndingBal,DateReconcile,IsLocked) VALUES (8000001,8000001,0,500,@january - INTERVAL 10 DAY,1),(8000002,8000001,500,439.75,@january + INTERVAL 1 DAY,0);
INSERT INTO transactioninvoice (TransactionInvoiceNum,FileName,InvoiceData,FilePath) VALUES (8000001,'sample.txt','U2FtcGxl','');
INSERT INTO deposit (DepositNum,DateDeposit,BankAccountInfo,Amount,Memo,Batch,DepositAccountNum,IsSentToQuickBooksOnline) VALUES (8000001,@january,'',80,'','',0,0);";
		private const string PAYPLAN_ADJUSTMENT="1";
		private const string PAYPLAN_PROCEDURE="2";
		private const string ASSET="0";
		private const string INCOME="3";

		internal static string FolderAllowed => RepoFile.Find("tests","ApiTrialTests","Allowed","Reads");
		///<summary>What only the service answers differently, or only the rows of its kit: with the stand-in and its data it does not happen.</summary>
		internal static string FolderAllowedService => Path.Combine(FolderAllowed,"Service");

		///<summary>Parts of the reads' names, separated by |, for whoever works on a few of them: the three tests of every read compare only these. Empty: all of them.</summary>
		private const string VARIABLE_READS="OPMS_TRIAL_READS";

		private static bool AreSomeChosen => (Environment.GetEnvironmentVariable(VARIABLE_READS)??"").Trim(' ','|')!="";

		///<summary>The reads of this test that OPMS_TRIAL_READS chooses. When it chooses none of them, but others, this test has nothing to do.</summary>
		private static List<ReadTrial> Choose(IEnumerable<ReadTrial> listReadTrials) {
			List<ReadTrial> listChosen=ReadLists.Choose(listReadTrials,Environment.GetEnvironmentVariable(VARIABLE_READS));
			if(listChosen.Count==0) {
				Assert.Inconclusive(VARIABLE_READS+" chooses none of the reads that this test compares.");
			}
			return listChosen;
		}

		private static string ToWords(IEnumerable<ReadTrial> listReadTrials) {
			return string.Join(";;",listReadTrials.Select(x => x.Name));
		}

		private ReadRun Run(ReadsStandIn readsStandIn,string words="",string user="",string pathKnown="") {
			return Run(new[] { (readsStandIn.Address,readsStandIn.PathSettings) },isRouted:true,words,user,pathKnown:pathKnown);
		}

		private ReadRun Run(IReadOnlyList<(TrialDatabaseAddress address,string pathSettings)> listDatabases,bool isRouted,string words="",string user="",bool isMeasured=false,string pathKnown="",
			bool areWholeNames=false)
		{
			ReadRun readRun=new ReadRun(listDatabases[0].address,isRouted,isRouted ? FolderAllowed : "",pathKnown,listDatabases[0].pathSettings) { Words=words,AreWholeNames=areWholeNames,UserAsked=user,IsMeasured=isMeasured,Pairs=3,
				Beside=listDatabases.Skip(1).ToList() };
			try {
				readRun.Run();
			}
			finally {
				readRun.Dispose();
			}
			TestContext.WriteLine(readRun.ToString());
			return readRun;
		}

		[TestMethod]
		[DoNotParallelize]//it uses all databases
		public void DirectAgainstDirect_EveryReadAndUser_NoDifference() {
			string words=AreSomeChosen ? ToWords(Choose(ReadLists.All)) : "";
			using Databases databases=new Databases(COUNT_DATABASES);
			using Visit visit=new Visit(databases);
			ReadRun readRun=Run(databases.Addresses.Select(x => (x,"")).ToList(),isRouted:false,words,areWholeNames:true);
			Assert.IsTrue(readRun.IsGood,readRun.ToString());
			AssertReportsHaveRows(readRun);
		}

		[TestMethod]
		[DoNotParallelize]//it uses all databases
		public void DirectAgainstDirect_EveryReport_WithoutClinics() {
			string words=ToWords(Choose(ReportReads.Get()));
			using Databases databases=new Databases(COUNT_DATABASES);
			using Visit visit=new Visit(databases);
			ReadRun readRun=new ReadRun(databases.Addresses[0],isRouted:false,"") { Words=words,AreWholeNames=true,UserAsked=TrialUser.Administrator,IsMeasured=false,
				IsWithoutClinics=true,//the other users in a run against the service: with the program against itself they would only take their time
				Beside=databases.Addresses.Skip(1).Select(x => (x,"")).ToList() };
			using(readRun) {
				readRun.Run();
			}
			TestContext.WriteLine(readRun.ToString());
			Assert.IsTrue(readRun.IsGood,readRun.ToString());
			AssertReportsHaveRows(readRun);
		}

		///<summary>A report without a row in any of its cases compares nothing but its headings. Not the list of the patients who share an e-mail address: the table's own key lets nobody share one here.</summary>
		private static void AssertReportsHaveRows(ReadRun readRun) {
			Assert.AreEqual("",string.Join(", ",readRun.NamesWithoutRow.Intersect(ReportReads.Get().Select(x => x.Name).Where(x => x!=ReportReads.SHARED_EMAIL))));
		}

		///<summary>One answer for the whole day, one call for the lists, and each user as the specification has it. The report is that of a run against the service.</summary>
		[TestMethod]
		[DoNotParallelize]//it uses all databases
		public void ThroughTheStandIn_EveryReadAndUser_NoDifference_AndTimes() {
			List<ReadTrial> listReadTrials=Choose(GetReadsOfTheStandIn());
			using Databases databases=new Databases(COUNT_DATABASES);
			List<ReadsStandIn> listReadsStandIns=databases.Addresses.Select(x => new ReadsStandIn(x)).ToList();
			try {
				CompareThrough(listReadsStandIns,listReadTrials);
			}
			catch(AggregateException ex) when(listReadsStandIns.Exists(x => x.Problems.Count>0)) {//the program's side only says that nothing more is asked
				Assert.Fail(string.Join("\r\n",listReadsStandIns.SelectMany(x => x.Problems))+"\r\n"+ex.Message);
			}
			finally {
				listReadsStandIns.ForEach(x => x.Dispose());
			}
		}

		private static List<ReadTrial> GetReadsOfTheStandIn() {
			//The answers for these are tried by OpenPmsApiTests (FamilyModuleTests, PatientSearchTests, AuditTrailTests, TaskViewReadsTests, TaskSideReadTests, MyAlertReadTests, MailboxReadTests, SupplyReadsTests, AccountingReadsTests, TimeClockReadsTests, PatientEditRouteTests, PatientEditScreenTests, InsPlanEditDataTests, DciEligibilityValuesTests, ImagesModuleTests, TreatModuleTests, ClaimEditReadTests, ClaimFormFillTests, ClaimsToSendReadTests, InsuranceListsTests, InsuranceCoverageTests, InsuranceVerificationListTests, ProceduresRoundThreeTests); here their reads run direct against direct
			ApiOperation[] arrayOperationsElsewhere=new[] { ApiOperations.GetFamilyModule,ApiOperations.GetChartModule,ApiOperations.GetProcedureEditData,ApiOperations.GetProcedureGroupNote,ApiOperations.GetPerioChart,ApiOperations.SearchPatients,ApiOperations.GetAuditTrail,ApiOperations.GetRecordAuditTrail,
				ApiOperations.GetTaskView,ApiOperations.SearchTasks,ApiOperations.GetTaskListTree,ApiOperations.GetMyTasks,ApiOperations.GetMyAlertItems,ApiOperations.CountUnfinalizedInsPayments,
				ApiOperations.GetPatientEdit,ApiOperations.GetNextChartNumber,ApiOperations.GetPatientReferrals,ApiOperations.GetReferralWhole,ApiOperations.ListRecordUses,
				ApiOperations.GetInsPlanEdit,ApiOperations.ListInsPlanSubscribers,ApiOperations.GetInsPlanBenefitNotes,ApiOperations.GetInsSubUse,ApiOperations.GetTreatPlanModule,ApiOperations.GetPatientInsuranceSummary,ApiOperations.GetLetterMergeData,ApiOperations.GetChartLetter,ApiOperations.ListInsPlansShown,ApiOperations.ListCarriersShown,
				ApiOperations.ListInsPlanChanges,ApiOperations.ListPatPlanChanges,ApiOperations.ListInsVerifyWorklist,ApiOperations.GetProcedureInsuranceHistoryEdit,ApiRowTables.Get<Patient>().Get!,ApiRowTables.Get<Patient>().List!,ApiRowTables.Get<Procedure>().List!,
				ApiOperations.SearchEmailMessages,ApiOperations.GetImagesModule,ApiOperations.GetDocumentView,ApiOperations.GetMountView,ApiOperations.GetImagesToChoose,ApiOperations.GetClaimEdit,ApiOperations.FillClaimForms,ApiOperations.GetClaimsToSend,ApiOperations.GetClaimHistory,
				ApiOperations.ListSuppliesShown,ApiOperations.ListSuppliersShown,ApiRowTables.Get<Supply>().List!,ApiRowTables.Get<Supply>().Get!,ApiRowTables.Get<SupplyOrder>().List!,
				ApiRowTables.Get<SupplyOrder>().Get!,ApiOperations.GetSupplyOrderWhole,ApiRowTables.Get<SupplyOrderItem>().Get!,ApiOperations.GetSupplyStock,ApiRowTables.Get<SupplyLot>().List!,ApiOperations.GetSupplyCountOpen,
				ApiOperations.GetSupplyMaterials,ApiOperations.ListSupplyProcPendingsShown,ApiOperations.ListDispSuppliesShown,ApiOperations.ListAccountChoices,
				ApiOperations.GetAccountRegister,ApiOperations.GetNextCheckNumber,ApiOperations.GetTransactionEdit,ApiOperations.GetTransactionInvoice,ApiOperations.ListReconcilesShown,ApiOperations.GetReconcileEdit,
				ApiOperations.GetClockEventTimecard,ApiOperations.ListTimeCardsManaged,ApiOperations.ListClockStates,ApiRowTables.Get<ClockEvent>().List!,
				ApiOperations.GetAccountModule };//the last is only timed
			//The reports' answers: BPROCTests, ReportsByApi*DbTests; that the windows ask the service and show its answer is tried here with Adjustments and Referred Procedure Tracking
			string[] arrayReportsElsewhere=ReportReads.Get().Select(x => x.Name).Where(x => x!=ReportReads.ADJUSTMENTS && x!=ReportReads.REFERRED).ToArray();
			return ReadLists.All.Where(x => !x.Operations.Intersect(arrayOperationsElsewhere).Any() && !arrayReportsElsewhere.Contains(x.Name)
				&& !x.Name.StartsWith("Setup, ",StringComparison.Ordinal)//the answers for the setup windows and lists: SetupReadsTests and ListReadsTests
				&& !x.Name.StartsWith("Clinical, ",StringComparison.Ordinal)//ClinicalReadsTests
				&& !PaymentTrialReads.Get().Any(y => y.Name==x.Name)//LedgerListsTests
				&& !AppointmentWindowReads.Get().Any(y => y.Name==x.Name)).ToList();//those for the windows of appointments: AppointmentEditTests, AppointmentListsTests and ScheduleWindowTests
		}

		private void CompareThrough(List<ReadsStandIn> listReadsStandIns,List<ReadTrial> listReadTrials) {
			ReadRun readRun=Run(listReadsStandIns.Select(x => (x.Address,x.PathSettings)).ToList(),isRouted:true,ToWords(listReadTrials),isMeasured:true,
				pathKnown:RepoFile.Find("tests","ApiTrialTests","KnownFaults","Reads","stand-in.tsv"),areWholeNames:true);
			Assert.AreEqual("",string.Join("\r\n",listReadsStandIns.SelectMany(x => x.Problems)));
			Assert.IsTrue(readRun.IsAsKnown,readRun.ToString());
			Assert.AreEqual(listReadTrials.Count,readRun.Times.Count);
			if(AreSomeChosen) {
				AssertWritten(readRun,readRun.IsGood);
				return;//the budget of a day, and a run of one read alone, belong to the whole
			}
			ReadTime readTime=readRun.Times[DAY];
			Assert.AreEqual(1,readTime.RoutedCalls,"the budget of a day of the schedule (docs/specs/api-reads.md, section 1.1)");
			Assert.AreEqual(0,readTime.RoutedCommands,"the routed way still asks the database");
			Assert.IsTrue(readTime.DirectCommands>5,readTime.DirectCommands.ToString());
			AssertWritten(readRun,readRun.IsGood);
			AssertWritten(Run(listReadsStandIns[0],"Appointments.GetPeriodWaitingRoomTable"),true);
		}

		///<summary>What Run-ApiTrial.ps1 looks for.</summary>
		private static void AssertWritten(ReadRun readRun,bool isGood) {
			string path=readRun.Write();
			try {
				StringAssert.EndsWith(File.ReadAllLines(path)[1],isGood ? ": GOOD" : ": NOT GOOD");
			}
			finally {
				File.Delete(path);
			}
		}

		#region One fault of each kind
		private void AssertFound(string words,string user,Action<ReadsStandIn> action,params string[] arrayExpected) {
			using Databases databases=new Databases();
			using ReadsStandIn readsStandIn=new ReadsStandIn(databases.Addresses[0]);
			action(readsStandIn);
			ReadRun readRun=Run(readsStandIn,words,user);
			Assert.AreEqual("",string.Join("\r\n",readsStandIn.Problems));
			Assert.IsFalse(readRun.IsGood,readRun.ToString());
			foreach(string expected in arrayExpected) {
				StringAssert.Matches(readRun.ToString(),new Regex(expected));
			}
		}

		[TestMethod]
		public void AFieldOfAnAppointment_IsFound() {
			AssertFound(DAY,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Appointments"]!.AsArray().Where(y => (long?)y!["AptNum"]==8000001)) {
					jsonNode!["Production"]=0.01m;
				}
			},"DIFFERENT",@"result\.Appointments\.productionVal.*8000001");
		}

		[TestMethod]
		public void OneWhoWaits_IsMissing() {
			AssertFound("Appointments.GetPeriodWaitingRoomTable",TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => jsonObject["Items"]!.AsArray().RemoveAt(1),"Missing.*8000012");
		}

		///<summary>A fault that is known for this build is named as such, and the read is not the same all the same.</summary>
		[TestMethod]
		public void AKnownFault_IsNamed_AndAllowsNothing() {
			string path=Path.GetTempFileName();
			try {
				File.WriteAllText(path,"Appointments.GetPeriodWaitingRoomTable\tMissing\tresult\t\t*\t*\tcorrected in the next kit\r\n");
				using Databases databases=new Databases();
				using ReadsStandIn readsStandIn=new ReadsStandIn(databases.Addresses[0]);
				readsStandIn.ActionOnAnswer=(operationId,jsonObject) => jsonObject["Items"]!.AsArray().RemoveAt(1);
				ReadRun readRun=Run(readsStandIn,"Appointments.GetPeriodWaitingRoomTable",TrialUser.Administrator,path);
				Assert.IsFalse(readRun.IsGood);
				Assert.AreEqual(1,readRun.CountKnown,readRun.ToString());
				StringAssert.Contains(readRun.ToString(),"KNOWN (corrected in the next kit) ");
				//Corrected: the row has to go, so that nothing stays known for good
				readsStandIn.ActionOnAnswer=null;
				readRun=Run(readsStandIn,"Appointments.GetPeriodWaitingRoomTable",pathKnown:path);
				Assert.IsFalse(readRun.IsGood);
				StringAssert.Contains(readRun.ToString(),"A known fault that is gone, take it off KnownFaults/Reads: ");
			}
			finally {
				File.Delete(path);
			}
		}

		[TestMethod]
		public void AListInAnotherOrder_AndAPreferenceThatIsWithheld_AreFound() {
			AssertFound("List Defs;;List Prefs",TrialUser.Administrator,x => x.ActionOnList=(name,jsonArray) => {
				if(name=="Defs") {
					JsonNode? jsonNode=jsonArray[0];
					jsonArray.RemoveAt(0);
					jsonArray.Add(jsonNode);
				}
				else if(name=="Prefs") {
					JsonObject jsonObject=jsonArray[0]!.DeepClone().AsObject();
					jsonObject["PrefName"]="ArchiveKey";
					jsonArray.Add(jsonObject);
				}
			},"Order.*result","Refused.*ArchiveKey");
		}

		[TestMethod]
		public void WhoMaySeeIt_IsRefused_AndWhoMayNot_IsAnswered() {
			AssertFound("Appointments.GetPeriodApptsTable",TrialUser.FrontDesk,x => x.FuncIsRefused=y => y==ApiOperations.GetAppointmentPeriod.OperationId ? true : (bool?)null,"Refused.*refused");
			AssertFound("Appointments.GetPeriodApptsTable",TrialUser.NoPermission,x => x.FuncIsRefused=y => false,"Refused.*answered");
		}

		[TestMethod]
		public void WhatIsWrittenWhileItIsRead_IsFound() {
			AssertFound("VaccinePats.Refresh",TrialUser.Administrator,x => x.ActionWrite=(operationId,userNum,mySqlConnection) => {
				if(operationId==ApiOperations.GetReferenceData.OperationId) {
					return;
				}
				using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum) VALUES ("+(int)EnumPermType.ChartModule+","+userNum+",NOW(),'Opened',8000001);"
					+"UPDATE patient SET AskToArriveEarly=AskToArriveEarly+1 WHERE PatNum=8000003",mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			},"Wrote.*securitylog","Wrote.*patient.*AskToArriveEarly");
		}

		///<summary>One line for each showing, no matter how soon after the one before; a second for the same one is a fault, and so is none.</summary>
		[TestMethod]
		public void AMaskedNumberShown_HasOneLineEachTime() {
			void Write(MySqlConnection mySqlConnection,long userNum) {
				using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum) VALUES ("+(int)EnumPermType.PatientDOBView+","+userNum+",NOW(),'Date of birth unmasked in Family Module',8000001),("
					+(int)EnumPermType.PatientDOBView+","+userNum+",NOW(),'Date of birth unmasked in Family Module',8000001)",mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
			AssertFound("Patients.ViewBirthdate",TrialUser.Administrator,x => x.ActionWrite=(operationId,userNum,mySqlConnection) => {
				if(operationId==ApiOperations.ShowPatientField.OperationId) {
					Write(mySqlConnection,userNum);
				}
			},"Wrote.*securitylog.*a second one for the same showing");
		}

		///<summary>The relationship goes with the only coverage: some windows take that without asking.</summary>
		[TestMethod]
		public void APlanToChoose_ThatIsMissing_AndAnotherRelationship_AreFound() {
			AssertFound("Select Insurance Plan",TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(((long)jsonObject["PatNum"]!)==8000009) {
					jsonObject["InsSubs"]!.AsArray().RemoveAt(0);
				}
				if(((long)jsonObject["PatNum"]!)==8000011) {
					jsonObject["PatPlans"]![0]!["Relationship"]="Employee";
				}
			},@"PatNum 8000009: Missing result\.Items",@"PatNum 8000011: .*RelatOfOnly");
		}

		///<summary>An amount on the bank's slip, a deposit without a payment that nobody could open any more, a claim's place on its payment, and an outstanding claim of the page before.</summary>
		[TestMethod]
		public void AnInsurancePayment_AndADeposit_ThatAreWrong_AreFound() {
			AssertFound(InsPaymentReads.DEPOSIT,TrialUser.FrontDesk,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(jsonObject["Payments"] is JsonArray jsonArray && jsonArray.Count>0) {
					jsonArray[0]!["PayAmt"]=0.01m;
				}
			},"DIFFERENT",@"DepositNum 8000322: .*result\.Payments.*PayAmt");
			AssertFound(InsPaymentReads.DEPOSITS,TrialUser.OneClinic,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				JsonArray jsonArray=jsonObject["Items"]!.AsArray();
				jsonArray.Remove(jsonArray.FirstOrDefault(y => (long)y!["DepositNum"]! ==8000323));
			},"Missing.*8000323");
			AssertFound(InsPaymentReads.PAYMENT,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(jsonObject["ClaimPaymentNum"] is JsonNode jsonNode && (long)jsonNode==8000321) {//the payment, not the outstanding claims beside it
					jsonObject["Claims"]![1]!["PaymentRow"]=5;
				}
			},@"ClaimPaymentNum 8000321: .*PaymentRow");
			AssertFound(InsPaymentReads.OUTSTANDING,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				JsonArray jsonArray=jsonObject["Items"]!.AsArray();
				jsonArray.Remove(jsonArray.FirstOrDefault(y => (long)y!["ClaimNum"]! ==8000324));
			},"Missing.*8000324");
		}

		///<summary>What is left of a procedure, a payment that keeps an adjustment where it is, and a recurring charge that failed.</summary>
		[TestMethod]
		public void AnAdjustment_AndARecurringCharge_ThatAreWrong_AreFound() {
			AssertFound(AccountPaymentReads.ADJUSTMENT,TrialUser.FrontDesk,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(jsonObject["Procedure"] is JsonObject jsonObjectProcedure) {
					jsonObjectProcedure["PatientPortion"]=0.01m;
				}
				jsonObject["Splits"]!.AsArray().Clear();
			},"DIFFERENT",@"AdjNum 8000331: .*result\.Facts\.Value \(row PatientPortion",@"AdjNum 8000333: .*result\.Splits");
			AssertFound(AccountPaymentReads.HISTORY,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Items"]!.AsArray().Where(y => (long)y!["RecurringChargeNum"]! ==8000322)) {
					jsonNode!["ChargeStatus"]="ChargeSuccessful";
				}
			},"DIFFERENT","ChargeStatus.*8000322");
		}

		[TestMethod]
		public void AnOrthoClaim_ACase_AndAChart_ThatAreWrong_AreFound() {
			AssertFound(OrthoReads.CLAIMS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Items"]!.AsArray().Where(y => (long)y!["PatPlanNum"]! ==8000401)) {
					jsonNode!["SentCount"]=7;
				}
			},"DIFFERENT","NumSent.*8000401");
			AssertFound(OrthoReads.CASE,TrialUser.FrontDesk,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(jsonObject["Procedures"]!.AsArray().Count>0) {
					jsonObject["Procedures"]!.AsArray().RemoveAt(1);
				}
				jsonObject["HasSecondaryInsurance"]=false;
			},"DIFFERENT",@"OrthoCaseNum 8000401: .*result\.Procedures",@"result\.Facts\.Value \(row HasSecondaryInsurance");
			AssertFound(OrthoReads.CHART,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Rows"]!.AsArray().SelectMany(y => y!["Cells"]!.AsArray())) {
					jsonNode!["FieldValue"]="Another";
				}
				jsonObject["Lock"]!["Holder"]="Free";
			},"DIFFERENT",@"result\.Cells\.FieldValue",@"PatNum 8000401.*result\.Facts\.Value \(row UserNumLocked");
		}

		///<summary>A payment on a plan that is missing, a charge's day, and what is left of a procedure.</summary>
		[TestMethod]
		public void APaymentPlan_AndItsCredits_ThatAreWrong_AreFound() {
			AssertFound(PayPlanTrialReads.PLAN,TrialUser.FrontDesk,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if((long)jsonObject["PayPlan"]!["PayPlanNum"]! ==8000331) {
					jsonObject["Splits"]!.AsArray().RemoveAt(0);
					jsonObject["Charges"]![0]!["ChargeDate"]="2026-01-01";
				}
			},"DIFFERENT",@"PayPlanNum 8000331: .*result\.Charges.*ChargeDate",@"PayPlanNum 8000331: .*result\.Payments",@"PayPlanNum 8000331: .*AmountPaid");
			AssertFound(PayPlanTrialReads.CREDITS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Charges"]!.AsArray().Where(y => (long)y!["ProcNum"]! ==8000131)) {
					jsonNode!["LeftAttached"]=1.01m;
				}
			},"DIFFERENT",@"PayPlanNum 8000331, only what is attached: .*RemainingBefore");
		}

		///<summary>An amount in a row, and a sum that does not fit the rows: each is told by its place.</summary>
		[TestMethod]
		public void AReport_AnAmount_AndASum_AreFound() {
			AssertFound(ReportReads.ADJUSTMENTS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				JsonNode? jsonNodeRow=jsonObject["Tables"]![0]!["Rows"]!.AsArray().FirstOrDefault();
				if(jsonNodeRow!=null) {//the month without any has none
					jsonNodeRow[6]=0.01m;
				}
			},"DIFFERENT",@"result\.Date: [^:]*Amount");//a table by its title, which is the day here
			AssertFound(ReportReads.ADJUSTMENTS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => jsonObject["Tables"]![0]!["Sums"]!["Amount"]=0.01m,"DIFFERENT",@"result\.Texts\.Text.*sums");
		}

		///<summary>A name in a row, and the second page.</summary>
		[TestMethod]
		public void AListOfTheReports_AName_AndTheNextPage_AreFound() {
			AssertFound(ReportReads.REFERRED,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Items"]!.AsArray().Where(y => (long?)y!["RefAttachNum"]==8000001)) {
					jsonNode!["ReferralLName"]="Another";
				}
			},"DIFFERENT",@"result\.List\..*Referred To");
			AssertFound(ReportReads.REFERRED,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => jsonObject["Count"]=jsonObject["Items"]!.AsArray().Count,"DIFFERENT",@"Missing result\.List");
		}

		///<summary>A run that fails is told in a message, and no page opens.</summary>
		[TestMethod]
		public void AReportThatFails_IsFound() {
			AssertFound(ReportReads.ADJUSTMENTS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => jsonObject["State"]="Failed","DIFFERENT",@"result\.Said",@"Column result\.Date: .*not there");
		}

		[TestMethod]
		public void AnOperationThatTheServiceDoesNotList_IsSaid() {
			AssertFound("VaccinePats.Refresh",TrialUser.Administrator,x => x.LeaveOut("listVaccinePats"),"NOT SERVED VaccinePats.Refresh: the service does not list listVaccinePats");
		}
		#endregion One fault of each kind

		///<summary>Every way asks and is answered, over one connection each; the last way needs a machine that the stand-in does not have.</summary>
		[TestMethod]
		public void WhereTheTimeGoes_EveryWayIsMeasured_OnOneConnection() {
			using Databases databases=new Databases();
			using ReadsStandIn readsStandIn=new ReadsStandIn(databases.Addresses[0]);
			string text=ReadRun.RunParts(readsStandIn.Address,ReadRun.NamesOfParts.Where(x => !x.StartsWith("Family",StringComparison.Ordinal)).ToArray(),readsStandIn.PathSettings);//the stand-in does not answer that one
			TestContext.WriteLine(text);
			Assert.AreEqual("",string.Join("\r\n",readsStandIn.Problems));
			string[] arrayLines=text.Split("\r\n");
			foreach((string way,int count) in new[] { (CallParts.WAY_PROGRAM,2),(CallParts.WAY_ANSWER_KEPT,2),(CallParts.WAY_WITHOUT_RECORDER,2),(CallParts.WAY_HANDLER,3),(CallParts.WAY_BARE,3) }) {
				string[][] arrayFound=arrayLines.Where(x => x.StartsWith(way+"\t",StringComparison.Ordinal)).Select(x => x.Split('\t')).ToArray();
				Assert.AreEqual(count,arrayFound.Length,way);
				Assert.IsTrue(arrayFound.All(x => x.Length>14),way);
				Assert.IsTrue(arrayFound.All(x => x[13]=="" || x[13]=="1"),way+": more than one connection");
			}
			Assert.AreEqual(3,arrayLines.Count(x => x.StartsWith(CallParts.WAY_CURL_INSIDE+"\tnot measured",StringComparison.Ordinal)));
		}

		#region The lists while the event stream runs
		private FollowAnswer Follow(Action<ReadsStandIn>? action=null) {
			using Databases databases=new Databases();
			using ReadsStandIn readsStandIn=new ReadsStandIn(databases.Addresses[0]);
			action?.Invoke(readsStandIn);
			FollowAnswer followAnswer=ReadRun.Follow(readsStandIn.Address,readsStandIn.PathSettings);
			TestContext.WriteLine(followAnswer.ToString());
			Assert.AreEqual("",string.Join("\r\n",readsStandIn.Problems));
			return followAnswer;
		}

		[TestMethod]
		public void TheLists_FollowTheEventStream() {
			FollowAnswer followAnswer=Follow();
			Assert.AreEqual(0,followAnswer.Problems.Count,followAnswer.ToString());
			StringAssert.Contains(followAnswer.ToString(),"After a reset the 3 lists held were asked for again");
		}

		[TestMethod]
		public void AChangeThatNoEventTells_IsFound() {
			StringAssert.Matches(Follow(x => x.Events.IsSilent=true).ToString(),new Regex("somebody else added did not reach the list.*no event told of it"));
		}

		[TestMethod]
		public void AResetAgainAndAgain_IsFound() {
			StringAssert.Matches(Follow(x => x.Events.IsResetRepeated=true).ToString(),new Regex("One reset was due, and [0-9]+ came"));
		}

		[TestMethod]
		public void AListLeftOutOfTheAnswer_FailsLoudly() {
			string answer=Follow(x => x.ActionOnLists=jsonArray => {//only after the reset, when they are held already
				if(x.Events.IsResetSent) {
					jsonArray.Remove(jsonArray.FirstOrDefault(y => (string?)y!["Name"]=="Sites"));
				}
			}).ToString();
			StringAssert.Matches(answer,new Regex("getReferenceData for .*Sites.* failed with .*Sites"));
		}

		///<summary>An answer from before the change comes after it, as from a server's other thread: it is found, and it takes nothing away.</summary>
		[TestMethod]
		public void AnAnswerOlderThanTheEvent_IsFound_AndTakesNothingAway() {
			string answer=Follow(x => {
				x.FuncAsOfLess=() => x.Events.IsResetSent ? 50 : 0;
				x.ActionOnLists=jsonArray => {
					if(x.Events.IsResetSent && jsonArray.FirstOrDefault(y => (string?)y!["Name"]=="Defs") is JsonObject jsonObject) {
						jsonObject["Version"]="older";
						jsonObject["Rows"]=new JsonArray();
					}
				};
			}).ToString();
			StringAssert.Contains(answer,"is older than the one before it");
			Assert.IsFalse(answer.Contains("newer rows were taken away",StringComparison.Ordinal),answer);
		}
		#endregion The lists while the event stream runs

		///<summary>Each row of Allowed/Reads names the port note and the section that decide it, and the note names the column.</summary>
		[TestMethod]
		public void AllowedReads_EachHasItsSection() {
			List<string> listProblems=new List<string>();
			foreach(AllowedDifference allowedDifference in AllowedList.ReadFolder(FolderAllowed+"|"+FolderAllowedService).Entries) {
				Match match=Regex.Match(allowedDifference.ParityRow,"^(READS-[A-Z0-9-]+) ([A-Z])$");
				if(!match.Success) {
					listProblems.Add(allowedDifference+": its reason is no \"READS-S2 C\"");
					continue;
				}
				string[] arraySections=Regex.Split(File.ReadAllText(RepoFile.Find("docs","port-notes",match.Groups[1].Value+".md")),@"^## ",RegexOptions.Multiline);
				string? section=arraySections.FirstOrDefault(x => x.StartsWith(match.Groups[2].Value+". ",StringComparison.Ordinal));
				if(section==null || !section.Contains(allowedDifference.Column,StringComparison.Ordinal)) {
					listProblems.Add(allowedDifference+": "+allowedDifference.ParityRow+" does not name "+allowedDifference.Column);
				}
				if(allowedDifference.Action!="*" && !ReadLists.All.Any(x => x.Name==allowedDifference.Action)) {
					listProblems.Add(allowedDifference+": no read has this name");
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listProblems));
		}
	}
}
