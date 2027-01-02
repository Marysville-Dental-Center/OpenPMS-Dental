/* HL7 messages, the comparison set (docs/specs/api-hl7.md, section 9): the made-up practice that every case of cases.json, cases-ecw-older.json and incoming.json begins with.
   Run it on a scratch database made by db/init/new-database.sql, before each case; it puts its tables back to the same state each time. Never on a practice's database: it empties tables.
   Synthetic data only: fictional people, 555-01xx phones, example.com addresses, identifiers under 1.2.3.4. */
SET SESSION sql_mode='';
TRUNCATE TABLE patient;
DELETE FROM patientnote;
TRUNCATE TABLE patientrace;
DELETE FROM patientlink;
TRUNCATE TABLE appointment;
TRUNCATE TABLE histappointment;
TRUNCATE TABLE procedurelog;
TRUNCATE TABLE procnote;
TRUNCATE TABLE claimproc;
TRUNCATE TABLE toothinitial;
TRUNCATE TABLE encounter;
TRUNCATE TABLE allergy;
DELETE FROM allergydef;
DELETE FROM medication;
TRUNCATE TABLE medicationpat;
TRUNCATE TABLE disease;
DELETE FROM diseasedef;
DELETE FROM patplan;
DELETE FROM inssub;
DELETE FROM insplan;
DELETE FROM carrier;
DELETE FROM employer;
DELETE FROM benefit;
DELETE FROM fee;
TRUNCATE TABLE provider;
DELETE FROM clinic;
DELETE FROM site;
DELETE FROM operatory;
TRUNCATE TABLE hl7def;
TRUNCATE TABLE hl7msg;
TRUNCATE TABLE hl7procattach;
TRUNCATE TABLE oidexternal;
DELETE FROM oidinternal;
DELETE FROM cdcrec;
DELETE FROM icd9;
DELETE FROM icd10;
TRUNCATE TABLE securitylog;
DELETE FROM feesched;
DELETE FROM definition WHERE DefNum>=90000;
DELETE FROM procedurecode WHERE CodeNum>=90000 OR ProcCode IN('D0120','D0274','D1110','D2392','D2740','D4341','D5110','D5213','D7140','D9986','T2740LAB');
/* The practice */
UPDATE preference SET ValueString='Example Dental' WHERE PrefName='PracticeTitle';
UPDATE preference SET ValueString='90101' WHERE PrefName='PracticeDefaultProv';
UPDATE preference SET ValueString='90001' WHERE PrefName='PracticeDefaultBillType';
UPDATE preference SET ValueString='0' WHERE PrefName IN('EasyNoClinics','ShowFeaturePatientClone','FutureTransDatesAllowed','RandomPrimaryKeys');
UPDATE program SET Enabled=0 WHERE ProgName='eClinicalWorks';
UPDATE programproperty SET PropertyValue='0' WHERE PropertyDesc IN('IsQuadAsToothNum','FeeSchedulesSetManually');
INSERT INTO definition (DefNum,Category,ItemOrder,ItemName,ItemValue) VALUES
 (90001,4,900,'Example Standard',''),
 (90002,2,900,'Example Unconfirmed','ExUnc'),
 (90003,2,901,'Example Confirmed','ExConf');
INSERT INTO oidinternal (OIDInternalNum,IDType,IDRoot) VALUES
 (1,'Root','1.2.3.4'),(2,'LabOrder','1.2.3.4.1'),(3,'Patient','1.2.3.4.2'),(4,'Provider','1.2.3.4.3'),(5,'CqmItem','1.2.3.4.4'),(6,'Problem','1.2.3.4.5'),(7,'Appointment','1.2.3.4.6'),(8,'InsPlan','1.2.3.4.7'),(9,'Procedure','1.2.3.4.8');
INSERT INTO cdcrec (CdcrecNum,CdcrecCode,HeirarchicalCode,Description) VALUES
 (1,'2106-3','R5','WHITE'),(2,'2028-9','R2','ASIAN'),(3,'2054-5','R3','BLACK OR AFRICAN AMERICAN'),(4,'2186-5','E2','NOT HISPANIC OR LATINO'),(5,'2135-2','E1','HISPANIC OR LATINO');
INSERT INTO icd9 (ICD9Num,ICD9Code,Description) VALUES (1,'521.00','Example diagnosis nine');
INSERT INTO icd10 (Icd10Num,Icd10Code,Description,IsCode) VALUES (1,'K02.9','Example diagnosis ten','1');
INSERT INTO feesched (FeeSchedNum,Description,FeeSchedType,ItemOrder) VALUES (53,'Standard',0,0),(90011,'Example PPO',0,1);
INSERT INTO clinic (ClinicNum,Description,Abbr,ItemOrder) VALUES (90021,'North Clinic','North',0),(90022,'South Clinic','South',1);
INSERT INTO site (SiteNum,Description,Note) VALUES (90031,'Example Elementary','');
INSERT INTO provider (ProvNum,Abbr,ItemOrder,LName,FName,MI,Suffix,FeeSched,IsSecondary,EcwID) VALUES
 (90101,'DrAble',0,'Able','Sarah','L','DMD',53,0,'E101'),
 (90102,'HygBaker',1,'Baker','Tom','','RDH',53,1,'E102'),
 (90103,'DrCole',2,'Cole','Ann','','DDS',53,0,'');
INSERT INTO operatory (OperatoryNum,OpName,Abbrev,ItemOrder,ProvDentist,ProvHygienist,ClinicNum) VALUES (90041,'Room One','R1',0,90101,90102,90021),(90042,'Room Two','R2',1,90103,0,0);
INSERT INTO procedurecode (CodeNum,ProcCode,Descript,AbbrDesc,ProcTime,ProcCat,TreatArea,IsHygiene,PaintType,LaymanTerm,DefaultNote,ProvNumDefault) VALUES
 (90201,'D0120','example exam','Ex','/X/',73,3,1,0,'Exam','',0),
 (90202,'D2392','example filling, two surfaces','Fill2','/XX/',73,1,0,3,'Filling','',0),
 (90203,'D2740','example crown','Crn','/XX/',73,2,0,5,'Crown','',0),
 (90204,'D4341','example scaling, quadrant','SRP','/XX/',73,4,1,0,'Deep cleaning','',0),
 (90205,'D5110','example denture, arch','Dent','/XX/',73,6,0,0,'Denture','',0),
 (90206,'D5213','example partial denture','Part','/XX/',73,7,0,0,'Partial denture','',90103),
 (90207,'D7140','example extraction','Ext','/X/',73,2,0,1,'Extraction','',0),
 (90208,'D9986','example missed appointment','Miss','/X/',73,3,0,0,'','',0),
 (90209,'D0274A','example code with a letter behind it','Let','/X/',73,3,0,0,'','',0),
 (90210,'T2740LAB','example code of the practice','Own','/X/',73,5,0,0,'Own code','',0);
INSERT INTO fee (FeeNum,Amount,FeeSched,CodeNum,ClinicNum,ProvNum) VALUES
 (1,50,53,90201,0,0),(2,210.5,53,90202,0,0),(3,1100,53,90203,0,0),(4,240,53,90204,0,0),(5,1800,53,90205,0,0),(6,1500,53,90206,0,0),(7,180,53,90207,0,0),
 (8,150,90011,90202,0,0),(9,120,90011,90207,0,0);
/* Insurance: a PPO plan of an employer, and a plan paid by percentage */
INSERT INTO carrier (CarrierNum,CarrierName,Address,Address2,City,State,Zip,Phone,ElectID) VALUES
 (90051,'Example Mutual','100 Insurance Way','Suite 5','Salem','OR','97301','(800)555-0150','EX001'),
 (90052,'Sample Dental','200 Carrier St','','Albany','OR','97321','555-0151','EX002');
INSERT INTO employer (EmployerNum,EmpName) VALUES (90061,'Example Works');
INSERT INTO insplan (PlanNum,GroupName,GroupNum,FeeSched,PlanType,EmployerNum,CarrierNum) VALUES (90071,'Example Group','G-100',90011,'p',90061,90051),(90072,'','',53,'',0,90052);
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,DateEffective,DateTerm,ReleaseInfo,AssignBen,SubscriberID) VALUES
 (90081,90071,90501,'2020-01-01','0001-01-01',1,1,'SUB100'),(90082,90072,90502,'0001-01-01','2031-12-31',0,0,'SUB200');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,PatID,InsSubNum) VALUES (90091,90501,1,0,'',90081),(90092,90503,1,2,'DEP7',90081),(90093,90503,2,2,'',90082);
/* Patients: a family of three, somebody with almost nothing, a deleted chart, a chart merged into another, two of one name */
INSERT INTO patient (PatNum,LName,FName,MiddleI,Preferred,PatStatus,Gender,Position,Birthdate,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,Guarantor,Email,PriProv,SecProv,BillingType,FeeSched,AddrNote,ChartNumber,
  GradeLevel,Urgency,ClinicNum,SiteNum,HasIns,Title) VALUES
 (90501,'Example','Jane','Q','Janie',0,1,1,'1980-02-10','900551111','1 Old St','Apt 2','Salem','OR','97301','(503)555-0101','(503)555-0102','(503)555-0103',90501,'jane@example.com',90101,90102,90001,0,'Old note','A501',0,2,90021,90031,'I','Ms'),
 (90502,'Example','Robert','','',0,0,1,'1978-07-04','','1 Old St','Apt 2','Salem','OR','97301','(503)555-0101','','',90501,'robert@example.com',90101,0,90001,0,'','502',0,0,0,0,'I',''),
 (90503,'Example','Kim','','',0,2,2,'2015-09-30','','1 Old St','Apt 2','Salem','OR','97301','555-0104','','',90501,'',90103,0,90001,0,'','A503',5,0,90022,0,'I',''),
 (90504,'Sparse','Pat','','',0,2,0,'0001-01-01','','','','','','','','','',90504,'',90101,0,90001,0,'','',0,0,0,0,'',''),
 (90505,'Gone','Dale','','',4,0,0,'1970-01-15','','5 Past Rd','','Salem','OR','97301','','','',90505,'',90101,0,90001,0,'','A505',0,0,0,0,'',''),
 (90506,'Example','Jayne','','',3,1,1,'1980-02-10','','1 Older St','','Salem','OR','97301','','','',90506,'',90101,0,90001,0,'','A506',0,0,0,0,'',''),
 (90507,'Twin','Lee','','',0,0,0,'1990-05-05','','7 Same St','','Salem','OR','97301','','','',90507,'',90101,0,90001,0,'','A507',0,0,0,0,'',''),
 (90508,'Twin','Lee','','',0,0,0,'1990-05-05','','8 Same St','','Salem','OR','97301','','','',90508,'',90101,0,90001,0,'','A508',0,0,0,0,'',''),
 (90509,'O|Mark^s & Sons','A~B','','',0,0,0,'1985-12-31','','9 Back\\slash St','','Salem','OR','97301','','','',90509,'',90101,0,90001,0,'','A509',0,0,0,0,'','');
INSERT INTO patientnote (PatNum) VALUES (90501),(90502),(90503),(90504),(90505),(90506),(90507),(90508),(90509);
INSERT INTO patientrace (PatientRaceNum,PatNum,Race,CdcrecCode) VALUES (1,90501,9,'2106-3'),(2,90501,10,'2186-5'),(3,90503,3,'2028-9');
INSERT INTO patientlink (PatientLinkNum,PatNumFrom,PatNumTo,LinkType,DateTimeLink) VALUES (1,90506,90501,1,'2024-03-01 09:00:00');
INSERT INTO oidexternal (OIDExternalNum,IDType,IDInternal,IDExternal,rootExternal) VALUES
 (1,'Patient',90501,'7684','9.8.7.2'),(2,'Patient',90501,'X-77','9.8.6.2'),(3,'Provider',90101,'55','9.8.7.3'),(4,'Problem',90401,'P-1','9.8.7.9');
/* Health: a medication with its allergy, a second one, two problems */
INSERT INTO medication (MedicationNum,MedName,GenericNum,RxCui) VALUES (90301,'Examplicillin',90301,1001),(90302,'Sampleprofen',90302,1002);
INSERT INTO allergydef (AllergyDefNum,Description,SnomedType,MedicationNum) VALUES (90311,'Examplicillin allergy',2,90301);
INSERT INTO diseasedef (DiseaseDefNum,DiseaseName,ItemOrder,SnomedCode) VALUES (90321,'Example condition',0,'111000'),(90322,'Sample condition',1,'222000');
INSERT INTO disease (DiseaseNum,PatNum,DiseaseDefNum,ProbStatus,DateStart) VALUES (90401,90501,90321,0,'2019-01-01'),(90402,90501,90322,0,'2018-06-01');
/* Appointments and procedures */
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,ProvHyg,AptDateTime,ClinicNum,ProcDescript) VALUES
 (90601,90501,1,'/XXXXXX/',90002,90041,'First line\r\nsecond line',90101,90102,'2026-03-02 09:30:00',90021,'Ex, Fill2'),
 (90602,90504,1,'XX',90002,0,'',90103,0,'2026-03-03 14:00:00',0,''),
 (90603,90502,2,'//XXXX//',90003,90042,'Done',90103,0,'2026-02-02 08:00:00',0,'Crn');
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ToothRange,ProcStatus,ProvNum,ClinicNum,CodeNum,DateTP,DateEntryC,DiagnosticCode,DiagnosticCode2,DiagnosticCode3,IcdVersion) VALUES
 (90701,90501,90601,'2026-03-02',50,'','','',2,90102,90021,90201,'2026-01-05','2026-03-02','','','',10),
 (90702,90501,90601,'2026-03-02',210.5,'MO','3','',2,90101,90021,90202,'2026-01-05','2026-03-02','K02.9','521.00','UNKNOWN',10),
 (90703,90501,90601,'2026-03-02',240,'UL','','',2,90102,90021,90204,'2026-01-05','2026-03-02','','','',10),
 (90704,90501,90601,'2026-03-02',1500,'','','2,3,4',2,90103,0,90206,'2026-01-05','2026-03-02','','','',10),
 (90705,90501,90601,'2026-03-02',1800,'U','','',2,90101,90021,90205,'2026-01-05','2026-03-02','','','',10),
 (90706,90501,90601,'2026-03-02',1100,'','14','',2,90101,90021,90203,'2026-01-05','2026-03-02','','','',10),
 (90707,90501,90601,'2026-03-02',75,'','','',2,90101,90021,90209,'2026-01-05','2026-03-02','','','',10),
 (90708,90501,0,'2026-01-05',180,'','T','',1,90101,90021,90207,'2026-01-05','0001-01-01','','','',10),
 (90709,90502,90603,'2026-02-02',1100,'','19','',2,90103,0,90203,'2026-01-05','2026-02-02','','','',10);
/* New rows count from 95001, the same in every case */
INSERT INTO patient (PatNum) VALUES (95000);
DELETE FROM patient WHERE PatNum=95000;
INSERT INTO patientrace (PatientRaceNum) VALUES (95000);
DELETE FROM patientrace WHERE PatientRaceNum=95000;
INSERT INTO appointment (AptNum) VALUES (95000);
DELETE FROM appointment WHERE AptNum=95000;
INSERT INTO histappointment (HistApptNum) VALUES (95000);
DELETE FROM histappointment WHERE HistApptNum=95000;
INSERT INTO procedurelog (ProcNum) VALUES (95000);
DELETE FROM procedurelog WHERE ProcNum=95000;
INSERT INTO procnote (ProcNoteNum) VALUES (95000);
DELETE FROM procnote WHERE ProcNoteNum=95000;
INSERT INTO claimproc (ClaimProcNum) VALUES (95000);
DELETE FROM claimproc WHERE ClaimProcNum=95000;
INSERT INTO toothinitial (ToothInitialNum) VALUES (95000);
DELETE FROM toothinitial WHERE ToothInitialNum=95000;
INSERT INTO encounter (EncounterNum) VALUES (95000);
DELETE FROM encounter WHERE EncounterNum=95000;
INSERT INTO allergy (AllergyNum) VALUES (95000);
DELETE FROM allergy WHERE AllergyNum=95000;
INSERT INTO medicationpat (MedicationPatNum) VALUES (95000);
DELETE FROM medicationpat WHERE MedicationPatNum=95000;
INSERT INTO disease (DiseaseNum) VALUES (95000);
DELETE FROM disease WHERE DiseaseNum=95000;
INSERT INTO provider (ProvNum) VALUES (95000);
DELETE FROM provider WHERE ProvNum=95000;
INSERT INTO oidexternal (OIDExternalNum) VALUES (95000);
DELETE FROM oidexternal WHERE OIDExternalNum=95000;
INSERT INTO hl7def (HL7DefNum) VALUES (95000);
DELETE FROM hl7def WHERE HL7DefNum=95000;
INSERT INTO hl7msg (HL7MsgNum) VALUES (95000);
DELETE FROM hl7msg WHERE HL7MsgNum=95000;
INSERT INTO hl7procattach (HL7ProcAttachNum) VALUES (95000);
DELETE FROM hl7procattach WHERE HL7ProcAttachNum=95000;
INSERT INTO securitylog (SecurityLogNum) VALUES (95000);
DELETE FROM securitylog WHERE SecurityLogNum=95000;
