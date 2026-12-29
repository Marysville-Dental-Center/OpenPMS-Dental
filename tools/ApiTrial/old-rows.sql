/*
Old rows: the kinds of rows that an older database of this program carries, for the trial of the areas (tools/ApiTrial/README.md).

Run it once in a database made from db/init/new-database.sql, in any plain client that reads UTF-8. It needs nothing else: it makes
what it stands on (block 00). Every key is 7,000,000 or higher, and says its block: block 12 has the keys 7001200 to 7001299 in every
table. The number 7999999 is in no table. Each kind is on patients of its own, whose last name is Oldrow and the block's number, so that
ordinary work is not disturbed by them. All of it is made up: fictional names, telephone numbers 555-01xx, addresses at example.com.

Dates count from @day: SET @trial_day='2026-12-01' before it, or it is today.

Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
*/

SET NAMES utf8mb3;
SET @day=CAST(COALESCE(@trial_day,CURDATE()) AS DATE);
SET @old_sql_mode=@@SESSION.sql_mode, SESSION sql_mode='';
-- The time that a column of the type timestamp gets by itself: noon of that day, so that the same day gives the same rows.
SET SESSION timestamp=UNIX_TIMESTAMP(@day + INTERVAL 12 HOUR);

/* 00. What the other blocks stand on: providers, clinics, codes, a carrier and a plan of their own
   Met by: every area. */
INSERT INTO provider (ProvNum,Abbr,ItemOrder,LName,FName,Suffix,FeeSched,IsSecondary,ProvColor,IsHidden,OutlineColor,ProvStatus,DateTerm) VALUES
  (7000001,'OLDDOC',900,'Oldrow','Dentist','DDS',7000001,0,-5054721,0,-12566464,0,'0001-01-01'),
  (7000002,'OLDHYG',901,'Oldrow','Hygienist','RDH',7000001,1,-3870524,0,-12566464,0,'0001-01-01'),
  (7000003,'OLDHID',902,'Oldrow','Hidden','DDS',7000002,0,0,1,0,0,'2019-12-31'),
  (7000004,'OLDDEL',903,'Oldrow','Deleted','DDS',0,0,0,1,0,1,'0001-01-01');
INSERT INTO clinic (ClinicNum,Description,Address,City,State,Zip,Phone,DefaultProv,ItemOrder,Abbr,IsHidden) VALUES
  (7000001,'Old Rows Clinic','1 Fictional Street','Ambervale','WA','98101','2065550101',7000001,900,'OLDROWS',0),
  (7000002,'Old Rows Hidden Clinic','2 Fictional Street','Ambervale','WA','98101','2065550102',0,901,'OLDHID',1);
INSERT INTO operatory (OperatoryNum,OpName,Abbrev,ItemOrder,IsHidden,ProvDentist,ProvHygienist,ClinicNum) VALUES
  (7000001,'Old Rows 1','OLD1',900,0,7000001,7000002,7000001),
  (7000002,'Old Rows Hidden','OLDH',901,1,7000003,0,7000002);
INSERT INTO definition (DefNum,Category,ItemOrder,ItemName,ItemValue,IsHidden) VALUES
  (7000010,4,910,'Old Rows Billing','',0),
  (7000011,1,911,'Old Rows Adjustment','-',0),
  (7000012,10,912,'Old Rows Payment','',0),
  (7000013,11,913,'Old Rows Codes','',0),
  (7000014,2,914,'Old Rows Confirmed','',0),
  (7000015,18,915,'Old Rows Images','',0),
  (7000016,29,916,'Old Rows Prepayment','',0),
  (7000017,25,917,'Old Rows Blockout','',0),
  (7000018,27,918,'Old Rows Commlog','',0),
  (7000019,13,919,'Old Rows Recall Status','',0),
  (7000020,20,920,'Old Rows Priority','',0),
  (7000021,28,921,'Old Rows Supplies','',0),
  (7000022,32,922,'Old Rows Insurance Check','',0),
  (7000023,29,923,'Old Rows Prepayment Not In Account','X',0),
  (7000030,4,930,'Old Rows Billing Hidden','',1),
  (7000031,1,931,'Old Rows Adjustment Hidden','+',1),
  (7000032,10,932,'Old Rows Payment Hidden','',1),
  (7000033,11,933,'Old Rows Codes Hidden','',1),
  (7000034,2,934,'Old Rows Confirmed Hidden','',1),
  (7000035,18,935,'Old Rows Images Hidden','',1),
  (7000038,27,938,'Old Rows Commlog Hidden','',1),
  (7000039,1,939,'Old Rows Adjustment Charge','+',0);
INSERT INTO feesched (FeeSchedNum,Description,ItemOrder,IsHidden,IsGlobal) VALUES
  (7000001,'Old Rows Fees',900,0,1),
  (7000002,'Old Rows Fees Hidden',901,1,1);
INSERT INTO procedurecode (CodeNum,ProcCode,Descript,AbbrDesc,ProcTime,ProcCat,TreatArea,DefaultNote,LaymanTerm,SubstitutionCode) VALUES
  (7000001,'OR010','Old rows exam','exam','/X/',7000013,3,'','Old rows exam',''),
  (7000002,'OR020','Old rows filling','filling','/X/',7000013,1,'','Old rows filling',''),
  (7000003,'OR030','Old rows crown','crown','/X/',7000013,2,'','Old rows crown',''),
  (7000004,'OR040','Old rows deep cleaning','deep cleaning','/X/',7000013,4,'','Old rows deep cleaning',''),
  (7000005,'OR050','Old rows partial denture','partial denture','/X/',7000013,7,'','Old rows partial denture',''),
  (7000006,'OR060','Old rows hidden code','hidden code','/X/',7000033,2,'','Old rows hidden code',''),
  (7000007,'OR070','Old rows lab fee','lab fee','/X/',7000013,2,'','Old rows lab fee','');
INSERT INTO fee (FeeNum,Amount,FeeSched,CodeNum) VALUES
  (7000001,100.0,7000001,7000001),
  (7000002,200.0,7000001,7000002),
  (7000003,300.0,7000001,7000003),
  (7000004,400.0,7000001,7000004),
  (7000005,500.0,7000001,7000005),
  (7000006,600.0,7000001,7000006);
INSERT INTO carrier (CarrierNum,CarrierName,Address,City,State,Zip,Phone,ElectID,IsHidden) VALUES
  (7000001,'Old Rows Insurance','3 Fictional Street','Ambervale','WA','98101','2065550103','OLD01',0),
  (7000002,'Old Rows Insurance Hidden','','','','','2065550104','',1);
INSERT INTO employer (EmployerNum,EmpName) VALUES
  (7000001,'Old Rows Employer');
INSERT INTO claimform (ClaimFormNum,Description,FontName,FontSize,UniqueID,Width,Height) VALUES
  (7000001,'Old Rows Form','Arial',9.0,'',850,1100);
INSERT INTO insplan (PlanNum,GroupName,GroupNum,FeeSched,PlanType,ClaimFormNum,EmployerNum,CarrierNum,IsHidden) VALUES
  (7000001,'Old Rows Plan','OLD-1',7000001,'',7000001,7000001,7000001,0),
  (7000002,'Old Rows Hidden Plan','OLD-1',7000001,'',7000001,7000001,7000002,1);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7000001,'Oldrow00','Subscriber',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000001,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,DateEffective,ReleaseInfo,AssignBen,SubscriberID) VALUES
  (7000001,7000001,7000001,'2015-01-01',1,1,'OLD000001'),
  (7000002,7000002,7000001,'0001-01-01',1,1,'OLD000002');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum,SecDateTEntry) VALUES
  (7000001,7000001,1,0,7000001,@day - INTERVAL 60 DAY);
INSERT INTO usergroup (UserGroupNum,Description) VALUES
  (7000001,'Old Rows Group');
INSERT INTO employee (EmployeeNum,LName,FName,IsHidden,ClockStatus,PayrollID) VALUES
  (7000001,'Oldrow','Employee',0,'Home','OLD1'),
  (7000002,'Oldrow','Former',1,'Working','');
INSERT INTO userod (UserNum,UserName,EmployeeNum,ClinicNum,IsHidden,IsPasswordResetRequired) VALUES
  (7000001,'oldrows.user',7000001,0,0,1),
  (7000002,'oldrows.hidden',0,0,1,1);
INSERT INTO usergroupattach (UserGroupAttachNum,UserNum,UserGroupNum) VALUES
  (7000001,7000001,7000001),
  (7000002,7000002,7000001);
INSERT INTO recalltype (RecallTypeNum,Description,DefaultInterval,TimePattern,Procedures) VALUES
  (7000001,'Old Rows Recall',393216,'/XX/','OR010');
INSERT INTO tasklist (TaskListNum,Descript,DateTimeEntry) VALUES
  (7000001,'Old Rows Tasks',@day - INTERVAL 300 DAY);
INSERT INTO sheetdef (SheetDefNum,Description,SheetType,FontSize,FontName,Width,Height) VALUES
  (7000001,'Old Rows Consent',6,9.0,'Arial',850,1100);
INSERT INTO supplier (SupplierNum,Name,Phone,CustomerId,Website,UserName,Password,Note) VALUES
  (7000001,'Old Rows Supplier','2065550105','','','','','');

/* 01. Zero dates (0000-00-00) beside 0001-01-01, the "no date" of today
   Met by: Patients, Appointments, Ledger, Claims, Treatment plans, Tasks and commlog, Clinical.
   Patient 01 has the zero dates, patient 02 the same rows with 0001-01-01. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,AdmitDate,Title,DateTimeDeceased,SecDateEntry) VALUES
  (7000101,'Oldrow01','ZeroDates',1,'0000-00-00','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000101,7000001,7000010,'','','0000-00-00',7000001,'0000-00-00','','0000-00-00','0000-00-00');
INSERT INTO patientnote (PatNum,FamFinancial,ApptPhone,Medical,Service,MedicalComp,Treatment,DateOrthoPlacementOverride,SecDateTEntry) VALUES
  (7000101,'','','','','','','0000-00-00','0000-00-00');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,DateTimeArrived,DateTimeSeated,
  DateTimeDismissed,DateTimeAskedToArrive,SecDateTEntry) VALUES
  (7000110,7000101,3,'/XXXX/',7000014,0,'',7000001,'0000-00-00','Filling',7000001,'0000-00-00','0000-00-00','0000-00-00','0000-00-00','0000-00-00');
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateOriginalProsth,DateEntryC,ClinicNum,CodeNum,
  CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000110,7000101,0,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,'0000-00-00','0000-00-00',7000001,7000002,'','','','','',1,'0000-00-00','0000-00-00','0000-00-00'),
  (7000111,7000101,7000110,'0000-00-00',100.0,'MO','14',1,7000001,'0001-01-01','0000-00-00',7000001,7000002,'','','','','',1,'0000-00-00','0000-00-00','0001-01-01');
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,Signature,Signature2) VALUES
  (7000110,7000101,7000110,'0000-00-00',7000001,'A note without a date.','','');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum,OrthoAutoNextClaimDate,SecDateTEntry) VALUES
  (7000101,7000101,1,0,7000001,'0000-00-00','0000-00-00');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,PriorDate,ClaimNote,ClaimType,
  ProvBill,AccidentDate,OrthoDate,PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,DateResent,ClaimIdentifier,SecDateEntry,DateSentOrig,
  DateIllnessInjuryPreg,DateOther) VALUES
  (7000110,7000101,@day - INTERVAL 60 DAY,'0000-00-00','W','0000-00-00',7000001,7000001,100.0,80.0,'0000-00-00','','P',7000001,'0000-00-00','0000-00-00',0,7000001,'','',7000001,'0000-00-00','7000101/7000110','0000-00-00','0000-00-00','0000-00-00','0000-00-00');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry,DateSuppReceived,DateInsFinalized) VALUES
  (7000110,7000110,7000110,7000101,7000001,100.0,80.0,0,7000001,'0000-00-00','OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0000-00-00',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,'0000-00-00','0000-00-00','0000-00-00');
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry,RecurringChargeDate) VALUES
  (7000110,7000012,@day - INTERVAL 30 DAY,25.0,'110',7000101,7000001,'0000-00-00','0000-00-00');
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7000110,25.0,7000101,'0000-00-00',7000110,7000001,@day - INTERVAL 30 DAY,'0000-00-00',7000001);
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,DateEntry,ClinicNum) VALUES
  (7000110,@day - INTERVAL 50 DAY,-5.0,7000101,7000011,7000001,'','0000-00-00','0000-00-00',7000001);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,DatePrevious,RecallInterval,Note,RecallTypeNum,DisableUntilDate,DateScheduled) VALUES
  (7000110,7000101,'0000-00-00','0000-00-00','0000-00-00',393216,'',7000001,'0000-00-00','0000-00-00');
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum,DateTimeEnd,DateTEntry) VALUES
  (7000110,7000101,'0000-00-00',7000018,'Without a date',3,2,7000001,'0000-00-00','0000-00-00');
INSERT INTO statement (StatementNum,PatNum,DateSent,DateRangeFrom,DateRangeTo,Note,NoteBold) VALUES
  (7000110,7000101,'0000-00-00','0000-00-00','0000-00-00','','');
INSERT INTO treatplan (TreatPlanNum,PatNum,DateTP,Heading,Note,Signature,SecDateEntry,DateTSigned,DateTPracticeSigned) VALUES
  (7000110,7000101,'0000-00-00','Treatment plan without a date','','','0000-00-00','0000-00-00','0000-00-00');
INSERT INTO proctp (ProcTPNum,TreatPlanNum,PatNum,ProcNumOrig,ProcCode,Descript,FeeAmt,PatAmt,SecDateEntry,DateTP) VALUES
  (7000110,7000110,7000101,7000111,'OR020','Old rows filling',100.0,100.0,'0000-00-00','0000-00-00');
INSERT INTO task (TaskNum,TaskListNum,DateTask,KeyNum,Descript,ObjectType,DateTimeEntry,UserNum,DateTimeFinished,DateTimeOriginal) VALUES
  (7000110,7000001,'0000-00-00',7000101,'A task without dates',1,'0000-00-00',7000001,'0000-00-00','0000-00-00');
INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ImgType,Signature) VALUES
  (7000110,'Without a date','0000-00-00',7000015,7000101,'oldrow01-01.jpg',2,'');
INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,Sig,Disp,Refills,ProvNum,ClinicNum,UserNum) VALUES
  (7000110,7000101,'0000-00-00','Synthetic tablet','1 a day','10','0',7000001,7000001,7000001);
INSERT INTO emailmessage (EmailMessageNum,PatNum,ToAddress,FromAddress,Subject,BodyText,MsgDateTime,SentOrReceived,RawEmailIn,SecDateTEntry) VALUES
  (7000110,7000101,'oldrow01@example.com','office@example.com','Without a date','Text','0000-00-00',1,'','0000-00-00');
INSERT INTO medicationpat (MedicationPatNum,PatNum,PatNote,DateStart,DateStop,MedDescript) VALUES
  (7000110,7000101,'','0000-00-00','0000-00-00','Synthetic tablet');
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,Note,DateProcComplete) VALUES
  (7000110,7000301,7000101,1,'0000-00-00',1,'','0000-00-00');
INSERT INTO perioexam (PerioExamNum,PatNum,ExamDate,ProvNum,DateTMeasureEdit) VALUES
  (7000110,7000101,'0000-00-00',7000001,'0000-00-00');
INSERT INTO securitylog (SecurityLogNum,PermType,UserNum,LogDateTime,LogText,PatNum,CompName,DateTPrevious) VALUES
  (7000110,8,7000001,'0000-00-00','A line without a date',7000101,'OLDPC','0000-00-00');
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,AdmitDate,Title,DateTimeDeceased,SecDateEntry) VALUES
  (7000102,'Oldrow01','NoDates',0,'0001-01-01','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7000102,7000001,7000010,'','','0001-01-01',7000001,'0001-01-01','','0001-01-01','0001-01-01');
INSERT INTO patientnote (PatNum,FamFinancial,ApptPhone,Medical,Service,MedicalComp,Treatment,DateOrthoPlacementOverride,SecDateTEntry) VALUES
  (7000102,'','','','','','','0001-01-01','0001-01-01');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,DateTimeArrived,DateTimeSeated,
  DateTimeDismissed,DateTimeAskedToArrive,SecDateTEntry) VALUES
  (7000120,7000102,3,'/XXXX/',7000014,0,'',7000001,'0001-01-01','Filling',7000001,'0001-01-01','0001-01-01','0001-01-01','0001-01-01','0001-01-01');
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateOriginalProsth,DateEntryC,ClinicNum,CodeNum,
  CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000120,7000102,0,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,'0001-01-01','0001-01-01',7000001,7000002,'','','','','',1,'0001-01-01','0001-01-01','0001-01-01'),
  (7000121,7000102,7000120,'0001-01-01',100.0,'MO','14',1,7000001,'0001-01-01','0001-01-01',7000001,7000002,'','','','','',1,'0001-01-01','0001-01-01','0001-01-01');
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,Signature,Signature2) VALUES
  (7000120,7000102,7000120,'0001-01-01',7000001,'A note without a date.','','');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum,OrthoAutoNextClaimDate,SecDateTEntry) VALUES
  (7000102,7000102,1,0,7000001,'0001-01-01','0001-01-01');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,PriorDate,ClaimNote,ClaimType,
  ProvBill,AccidentDate,OrthoDate,PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,DateResent,ClaimIdentifier,SecDateEntry,DateSentOrig,
  DateIllnessInjuryPreg,DateOther) VALUES
  (7000120,7000102,@day - INTERVAL 60 DAY,'0001-01-01','W','0001-01-01',7000001,7000001,100.0,80.0,'0001-01-01','','P',7000001,'0001-01-01','0001-01-01',0,7000001,'','',7000001,'0001-01-01','7000102/7000120','0001-01-01','0001-01-01','0001-01-01','0001-01-01');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry,DateSuppReceived,DateInsFinalized) VALUES
  (7000120,7000120,7000120,7000102,7000001,100.0,80.0,0,7000001,'0001-01-01','OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,'0001-01-01','0001-01-01','0001-01-01');
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry,RecurringChargeDate) VALUES
  (7000120,7000012,@day - INTERVAL 30 DAY,25.0,'120',7000102,7000001,'0001-01-01','0001-01-01');
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7000120,25.0,7000102,'0001-01-01',7000120,7000001,@day - INTERVAL 30 DAY,'0001-01-01',7000001);
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,DateEntry,ClinicNum) VALUES
  (7000120,@day - INTERVAL 50 DAY,-5.0,7000102,7000011,7000001,'','0001-01-01','0001-01-01',7000001);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,DatePrevious,RecallInterval,Note,RecallTypeNum,DisableUntilDate,DateScheduled) VALUES
  (7000120,7000102,'0001-01-01','0001-01-01','0001-01-01',393216,'',7000001,'0001-01-01','0001-01-01');
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum,DateTimeEnd,DateTEntry) VALUES
  (7000120,7000102,'0001-01-01',7000018,'Without a date',3,2,7000001,'0001-01-01','0001-01-01');
INSERT INTO statement (StatementNum,PatNum,DateSent,DateRangeFrom,DateRangeTo,Note,NoteBold) VALUES
  (7000120,7000102,'0001-01-01','0001-01-01','0001-01-01','','');
INSERT INTO treatplan (TreatPlanNum,PatNum,DateTP,Heading,Note,Signature,SecDateEntry,DateTSigned,DateTPracticeSigned) VALUES
  (7000120,7000102,'0001-01-01','Treatment plan without a date','','','0001-01-01','0001-01-01','0001-01-01');
INSERT INTO proctp (ProcTPNum,TreatPlanNum,PatNum,ProcNumOrig,ProcCode,Descript,FeeAmt,PatAmt,SecDateEntry,DateTP) VALUES
  (7000120,7000120,7000102,7000121,'OR020','Old rows filling',100.0,100.0,'0001-01-01','0001-01-01');
INSERT INTO task (TaskNum,TaskListNum,DateTask,KeyNum,Descript,ObjectType,DateTimeEntry,UserNum,DateTimeFinished,DateTimeOriginal) VALUES
  (7000120,7000001,'0001-01-01',7000102,'A task without dates',1,'0001-01-01',7000001,'0001-01-01','0001-01-01');
INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ImgType,Signature) VALUES
  (7000120,'Without a date','0001-01-01',7000015,7000102,'oldrow01-02.jpg',2,'');
INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,Sig,Disp,Refills,ProvNum,ClinicNum,UserNum) VALUES
  (7000120,7000102,'0001-01-01','Synthetic tablet','1 a day','10','0',7000001,7000001,7000001);
INSERT INTO emailmessage (EmailMessageNum,PatNum,ToAddress,FromAddress,Subject,BodyText,MsgDateTime,SentOrReceived,RawEmailIn,SecDateTEntry) VALUES
  (7000120,7000102,'oldrow01@example.com','office@example.com','Without a date','Text','0001-01-01',1,'','0001-01-01');
INSERT INTO medicationpat (MedicationPatNum,PatNum,PatNote,DateStart,DateStop,MedDescript) VALUES
  (7000120,7000102,'','0001-01-01','0001-01-01','Synthetic tablet');
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,Note,DateProcComplete) VALUES
  (7000120,7000301,7000102,1,'0001-01-01',1,'','0001-01-01');
INSERT INTO perioexam (PerioExamNum,PatNum,ExamDate,ProvNum,DateTMeasureEdit) VALUES
  (7000120,7000102,'0001-01-01',7000001,'0001-01-01');
INSERT INTO securitylog (SecurityLogNum,PermType,UserNum,LogDateTime,LogText,PatNum,CompName,DateTPrevious) VALUES
  (7000120,8,7000001,'0001-01-01','A line without a date',7000102,'OLDPC','0001-01-01');

/* 02. NULL where a new row has an empty text
   Met by: every area that reads a text.
   Every column of these tables that takes NULL has it; the names stay. */
INSERT INTO patient (PatNum,LName,FName,MiddleI,Preferred,Birthdate,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,Guarantor,
  CreditType,Email,Salutation,PriProv,BillingType,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,
  County,ClinicNum,HasIns,TrophyFolder,Ward,SchedBeforeTime,SchedAfterTime,Language,Title) VALUES
  (7000201,'Oldrow02','Nulls',NULL,NULL,'1975-04-04',NULL,NULL,NULL,NULL,NULL,NULL,NULL,NULL,NULL,7000201,NULL,NULL,NULL,7000001,7000010,NULL,NULL,NULL,NULL,NULL,NULL,NULL,NULL,NULL,7000001,NULL,NULL,NULL,NULL,NULL,NULL,NULL);
INSERT INTO patientnote (PatNum,FamFinancial,ApptPhone,Medical,Service,MedicalComp,Treatment) VALUES
  (7000201,NULL,NULL,NULL,NULL,NULL,NULL);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum) VALUES
  (7000201,7000201,1,'/XX/',7000014,7000001,NULL,7000001,@day + INTERVAL 20 DAY + INTERVAL 660 MINUTE,NULL,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ToothRange,ProcStatus,ProvNum,Prosthesis,ClaimNote,ClinicNum,
  MedicalCode,DiagnosticCode,CodeNum,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,DateComplete) VALUES
  (7000201,7000201,0,@day - INTERVAL 40 DAY,50.0,NULL,NULL,NULL,2,7000001,NULL,NULL,7000001,NULL,NULL,7000001,NULL,NULL,NULL,NULL,NULL,1,'0001-01-01',@day - INTERVAL 40 DAY),
  (7000202,7000201,7000201,@day + INTERVAL 20 DAY,50.0,NULL,NULL,NULL,1,7000001,NULL,NULL,7000001,NULL,NULL,7000001,NULL,NULL,NULL,NULL,NULL,1,@day - INTERVAL 40 DAY,'0001-01-01');
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,Signature,Signature2) VALUES
  (7000201,7000201,7000201,@day - INTERVAL 40 DAY + INTERVAL 600 MINUTE,7000001,NULL,NULL,NULL);
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,PatID,InsSubNum) VALUES
  (7000201,7000201,1,NULL,7000001);
INSERT INTO insplan (PlanNum,GroupName,GroupNum,PlanType,CarrierNum,TrojanID,DivisionNo) VALUES
  (7000201,NULL,NULL,NULL,7000001,NULL,NULL);
INSERT INTO benefit (BenefitNum,PlanNum,CovCatNum,BenefitType,Percent,ToothRange) VALUES
  (7000201,7000201,0,1,80,NULL);
INSERT INTO claim (ClaimNum,PatNum,DateService,ClaimStatus,PlanNum,ProvTreat,ClaimFee,PreAuthString,IsProsthesis,ReasonUnderPaid,ClaimNote,ClaimType,
  ProvBill,RefNumString,AccidentRelated,AccidentST,ClinicNum,AttachedFlags,AttachmentID,InsSubNum) VALUES
  (7000201,7000201,@day - INTERVAL 40 DAY,'W',7000001,7000001,50.0,NULL,NULL,NULL,NULL,'P',7000001,NULL,NULL,NULL,7000001,NULL,NULL,7000001);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,Remarks,PlanNum,DateCP,CodeSent,AllowedOverride,ProcDate,DedEstOverride,
  InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum) VALUES
  (7000201,7000201,7000201,7000201,7000001,50.0,NULL,7000001,@day - INTERVAL 40 DAY,NULL,-1.0,@day - INTERVAL 40 DAY,-1.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001);
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,BankBranch,ClinicNum,CarrierName,PayType) VALUES
  (7000201,@day - INTERVAL 10 DAY,0.0,NULL,NULL,7000001,NULL,7000022);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,BankBranch,PatNum,ClinicNum,DateEntry) VALUES
  (7000201,7000012,@day - INTERVAL 10 DAY,10.0,NULL,NULL,7000201,7000001,@day - INTERVAL 10 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7000201,10.0,7000201,@day - INTERVAL 10 DAY,7000201,7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001);
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,DateEntry,ClinicNum) VALUES
  (7000201,@day - INTERVAL 10 DAY,-1.0,7000201,7000011,7000001,NULL,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001);
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,Note,CompletedAmt,PayAmt) VALUES
  (7000201,7000201,7000201,@day - INTERVAL 10 DAY,NULL,20.0,10.0);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Note,ProvNum,ClinicNum,SecDateTEntry) VALUES
  (7000201,7000201,7000201,7000201,@day - INTERVAL 10 DAY,10.0,NULL,7000001,7000001,@day - INTERVAL 10 DAY);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,RecallTypeNum) VALUES
  (7000201,7000201,@day + INTERVAL 40 DAY,@day + INTERVAL 40 DAY,393216,NULL,7000001);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,UserNum,CommSource) VALUES
  (7000201,7000201,@day - INTERVAL 10 DAY + INTERVAL 600 MINUTE,7000018,NULL,7000001,NULL);
INSERT INTO treatplan (TreatPlanNum,PatNum,DateTP,Heading,Note,Signature) VALUES
  (7000201,7000201,@day - INTERVAL 10 DAY,NULL,NULL,NULL);
INSERT INTO proctp (ProcTPNum,TreatPlanNum,PatNum,ProcNumOrig,ToothNumTP,Surf,ProcCode,Descript,FeeAmt,PatAmt) VALUES
  (7000201,7000201,7000201,7000202,NULL,NULL,NULL,NULL,50.0,50.0);
INSERT INTO task (TaskNum,TaskListNum,Descript,DateTimeEntry,UserNum,DateTimeOriginal) VALUES
  (7000201,7000001,NULL,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,7000001,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE);
INSERT INTO tasklist (TaskListNum,Descript,DateTimeEntry) VALUES
  (7000201,NULL,@day - INTERVAL 10 DAY);
INSERT INTO statement (StatementNum,PatNum,DateSent,Note,NoteBold,IsSent) VALUES
  (7000201,7000201,@day - INTERVAL 10 DAY,NULL,NULL,1);
INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ToothNumbers,Signature) VALUES
  (7000201,NULL,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,7000015,7000201,NULL,NULL,NULL);
INSERT INTO sheet (SheetNum,SheetType,PatNum,DateTimeSheet,FontSize,FontName,Width,Height,InternalNote) VALUES
  (7000201,6,7000201,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,9.0,NULL,850,1100,NULL);
INSERT INTO sheetfield (SheetFieldNum,SheetNum,FieldType,FieldName,FieldValue,FontSize,FontName,XPos,YPos,Width,Height,ReportableName) VALUES
  (7000201,7000201,1,NULL,NULL,9.0,NULL,50,50,200,17,NULL);
INSERT INTO medicationpat (MedicationPatNum,PatNum,PatNote,MedDescript) VALUES
  (7000201,7000201,NULL,'Synthetic tablet');
INSERT INTO disease (DiseaseNum,PatNum,DiseaseDefNum,PatNote) VALUES
  (7000201,7000201,7000301,NULL);
INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,Sig,Disp,Refills,ProvNum,Notes,DaysOfSupply) VALUES
  (7000201,7000201,@day - INTERVAL 10 DAY,NULL,NULL,NULL,NULL,7000001,NULL,NULL);
INSERT INTO popup (PopupNum,PatNum,Description,UserNum,DateTimeEntry) VALUES
  (7000201,7000201,NULL,7000001,@day - INTERVAL 10 DAY);
INSERT INTO patfield (PatFieldNum,PatNum,FieldName,FieldValue) VALUES
  (7000201,7000201,'Old Rows Field',NULL);
INSERT INTO toothinitial (ToothInitialNum,PatNum,ToothNum,InitialType,DrawingSegment) VALUES
  (7000201,7000201,'1',0,NULL);
INSERT INTO emailmessage (EmailMessageNum,PatNum,ToAddress,FromAddress,Subject,MsgDateTime,SentOrReceived) VALUES
  (7000201,7000201,NULL,NULL,NULL,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,1);
INSERT INTO securitylog (SecurityLogNum,PermType,UserNum,LogDateTime,LogText,PatNum) VALUES
  (7000201,8,7000001,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,NULL,7000201);
INSERT INTO repeatcharge (RepeatChargeNum,PatNum,ProcCode,ChargeAmt,DateStart,DateStop,Note) VALUES
  (7000201,7000201,NULL,5.0,@day - INTERVAL 90 DAY,@day - INTERVAL 30 DAY,NULL);
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,RefDate,RefType,Note) VALUES
  (7000201,7000301,7000201,@day - INTERVAL 10 DAY,1,NULL);
INSERT INTO clockevent (ClockEventNum,EmployeeNum,TimeEntered1,TimeDisplayed1,Note,TimeEntered2,TimeDisplayed2) VALUES
  (7000201,7000001,@day - INTERVAL 10 DAY + INTERVAL 480 MINUTE,@day - INTERVAL 10 DAY + INTERVAL 480 MINUTE,NULL,@day - INTERVAL 10 DAY + INTERVAL 720 MINUTE,@day - INTERVAL 10 DAY + INTERVAL 720 MINUTE);

/* 03. Numbers that point nowhere: provider, clinic, operatory, definition, code, referral, problem, allergy, medication
   Met by: Patients, Appointments, Procedures, Clinical.
   Row 7999999 exists in no table. */
INSERT INTO referral (ReferralNum,LName,FName,Telephone,Note,NationalProvID,IsDoctor) VALUES
  (7000301,'Oldrow','Referral','2065550106','','',1);
INSERT INTO diseasedef (DiseaseDefNum,DiseaseName,ItemOrder) VALUES
  (7000301,'Old rows problem',900);
INSERT INTO allergydef (AllergyDefNum,Description) VALUES
  (7000301,'Old rows allergy');
INSERT INTO medication (MedicationNum,MedName,GenericNum,Notes) VALUES
  (7000301,'Old rows medicine',7000301,''),
  (7000302,'Old rows medicine, generic gone',7999999,'');
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,SecProv,FeeSched,BillingType,AddrNote,
  FamFinUrgNote,EmployerNum,DateFirstVisit,ClinicNum,Title,SiteNum,ResponsParty,SecUserNumEntry,SecDateEntry,DiscountPlanNum) VALUES
  (7000301,'Oldrow03','PointsNowhere',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000301,7999999,7999999,7999999,7999999,'','',7999999,'2015-03-02',7999999,'',7999999,7999999,7999999,'2015-03-02',0),
  (7000302,'Oldrow03','NoProvider',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7000302,0,0,0,0,'','',0,'2015-03-02',0,'',0,0,0,'2015-03-02',0),
  (7000303,'Oldrow03','NegativeClinic',1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7000303,7000001,0,0,7000010,'','',0,'2015-03-02',-1,'',0,0,0,'2015-03-02',0);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,ProvHyg,AptDateTime,NextAptNum,UnschedStatus,ProcDescript,
  Assistant,ClinicNum,InsPlan1,AppointmentTypeNum,SecDateTEntry) VALUES
  (7000301,7000301,1,'/XXXX/',7999999,7999999,'',7999999,7999999,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,0,0,'Filling',7999999,7999999,7999999,7999999,@day - INTERVAL 60 DAY),
  (7000302,7000302,1,'/XXXX/',0,0,'',0,0,@day + INTERVAL 30 DAY + INTERVAL 600 MINUTE,0,0,'Filling',0,0,0,0,@day - INTERVAL 60 DAY),
  (7000303,7999999,1,'/XXXX/',7000014,7000001,'',7000001,0,@day + INTERVAL 30 DAY + INTERVAL 660 MINUTE,0,0,'Filling',0,7000001,0,0,@day - INTERVAL 60 DAY),
  (7000304,7000303,1,'/XXXX/',7000014,7000001,'',7000001,0,@day + INTERVAL 30 DAY + INTERVAL 720 MINUTE,0,0,'Filling',0,-1,0,0,@day - INTERVAL 60 DAY),
  (7000305,7000301,3,'/XXXX/',7000014,7000001,'',7000001,0,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,7999999,7999999,'Filling',0,7000001,0,0,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,Priority,ProcStatus,ProvNum,Dx,PlannedAptNum,DateEntryC,ClinicNum,
  ProcNumLab,CodeNum,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SiteNum,StatementNum,RepeatChargeNum,SecDateEntry,DateComplete) VALUES
  (7000301,7000301,7999999,@day - INTERVAL 60 DAY,100.0,'MO','14',7999999,2,7999999,7999999,7999999,@day - INTERVAL 60 DAY,7999999,0,7000002,'','','','','',1,@day - INTERVAL 60 DAY,7999999,0,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000302,7000301,0,@day - INTERVAL 60 DAY,100.0,'MO','14',0,2,7000001,0,0,@day - INTERVAL 60 DAY,7000001,0,7999999,'','','','','',1,@day - INTERVAL 60 DAY,0,0,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000303,7000301,0,@day - INTERVAL 60 DAY,100.0,'MO','14',0,1,7000001,0,0,@day - INTERVAL 60 DAY,7000001,0,0,'','','','','',1,@day - INTERVAL 60 DAY,0,0,0,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7000304,7000302,0,@day - INTERVAL 60 DAY,100.0,'MO','14',0,2,0,0,0,@day - INTERVAL 60 DAY,0,0,7000002,'','','','','',1,@day - INTERVAL 60 DAY,0,0,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000305,7999999,0,@day - INTERVAL 60 DAY,100.0,'MO','14',0,2,7000001,0,0,@day - INTERVAL 60 DAY,7000001,0,7000002,'','','','','',1,@day - INTERVAL 60 DAY,0,0,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000306,7000303,0,@day - INTERVAL 60 DAY,100.0,'MO','14',0,2,7000001,0,0,@day - INTERVAL 60 DAY,-1,0,7000002,'','','','','',1,@day - INTERVAL 60 DAY,0,0,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000307,7000301,0,@day - INTERVAL 60 DAY,100.0,'','',0,2,7000001,0,0,@day - INTERVAL 60 DAY,7000001,7999999,7000007,'','','','','',1,@day - INTERVAL 60 DAY,0,7999999,7999999,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,Note,ProcNum,ProvNum) VALUES
  (7000301,7999999,7000301,1,@day - INTERVAL 60 DAY,0,'',7999999,7999999);
INSERT INTO disease (DiseaseNum,PatNum,DiseaseDefNum,PatNote,DateStart) VALUES
  (7000301,7000301,7999999,'','2016-01-01');
INSERT INTO allergy (AllergyNum,AllergyDefNum,PatNum,Reaction,StatusIsActive) VALUES
  (7000301,7999999,7000301,'rash',1);
INSERT INTO medicationpat (MedicationPatNum,PatNum,MedicationNum,PatNote,ProvNum,MedDescript) VALUES
  (7000301,7000301,7999999,'',7999999,''),
  (7000302,7000301,0,'',0,'Typed medicine, on no list');
INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,ProvNum,PharmacyNum,ProcNum,ClinicNum,UserNum) VALUES
  (7000301,7000301,@day - INTERVAL 60 DAY,'Synthetic tablet',7999999,7999999,7999999,7999999,7999999);
INSERT INTO patfield (PatFieldNum,PatNum,FieldName,FieldValue) VALUES
  (7000301,7000301,'A field that has no definition','kept');
INSERT INTO guardian (GuardianNum,PatNumChild,PatNumGuardian,Relationship,IsGuardian) VALUES
  (7000301,7000301,7999999,1,1);
INSERT INTO popup (PopupNum,PatNum,Description,UserNum,DateTimeEntry) VALUES
  (7000301,7999999,'Of nobody',7999999,@day - INTERVAL 60 DAY);
INSERT INTO patientnote (PatNum,FamFinancial,ApptPhone,Medical,Service,MedicalComp,Treatment) VALUES
  (7000302,'','','','','','');
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,Signature,Signature2) VALUES
  (7000301,7000301,7999999,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7999999,'The note of a procedure that is gone','','');
INSERT INTO labcase (LabCaseNum,PatNum,LaboratoryNum,AptNum,PlannedAptNum,DateTimeDue,DateTimeCreated,ProvNum,Instructions) VALUES
  (7000301,7000301,7999999,7999999,7999999,@day - INTERVAL 50 DAY + INTERVAL 540 MINUTE,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7999999,'');
INSERT INTO operatory (OperatoryNum,OpName,Abbrev,ItemOrder,ProvDentist,ProvHygienist,ClinicNum) VALUES
  (7000301,'Old Rows Nowhere','OLDN',902,7999999,7999999,7999999);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,RecallStatus,Note,RecallTypeNum) VALUES
  (7000301,7000301,@day - INTERVAL 5 DAY,@day - INTERVAL 5 DAY,393216,7999999,'',7999999),
  (7000302,7999999,@day - INTERVAL 5 DAY,@day - INTERVAL 5 DAY,393216,0,'',7000001);
-- Patients 01 and 03 have no patientnote row at all.

/* 04. Rows that still point at a deleted procedure (ProcStatus 6)
   Met by: Procedures, Ledger, Claims, Treatment plans. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7000401,'Oldrow04','DeletedProcedure',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000401,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum,SecDateTEntry) VALUES
  (7000401,7000401,1,0,7000001,@day - INTERVAL 60 DAY);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7000401,7000401,2,'/XXXX/',7000014,7000001,'',7000001,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,ProcNumLab,CodeNum,CodeMod1,
  CodeMod2,CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000401,7000401,7000401,@day - INTERVAL 60 DAY,100.0,'MO','14',6,7000001,@day - INTERVAL 60 DAY,7000001,0,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7000402,7000401,7000401,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,0,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000403,7000401,0,@day - INTERVAL 60 DAY,100.0,'','',2,7000001,@day - INTERVAL 60 DAY,7000001,7000401,7000007,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7000401,7000012,@day - INTERVAL 30 DAY,40.0,'101',7000401,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,ProcNum,DateEntry,ClinicNum) VALUES
  (7000401,40.0,7000401,@day - INTERVAL 30 DAY,7000401,7000001,@day - INTERVAL 30 DAY,7000401,@day - INTERVAL 30 DAY,7000001);
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,ProcNum,DateEntry,ClinicNum) VALUES
  (7000401,@day - INTERVAL 50 DAY,-10.0,7000401,7000011,7000001,'',@day - INTERVAL 60 DAY,7000401,@day - INTERVAL 50 DAY,7000001);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7000401,7000401,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7000401/7000401',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7000401,7000401,7000401,7000401,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7000402,7000401,0,7000401,7000001,100.0,80.0,6,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO treatplan (TreatPlanNum,PatNum,DateTP,Heading,Note,Signature,TPStatus) VALUES
  (7000401,7000401,'0001-01-01','Active Treatment Plan','','',1);
INSERT INTO treatplanattach (TreatPlanAttachNum,TreatPlanNum,ProcNum) VALUES
  (7000401,7000401,7000401);
INSERT INTO proctp (ProcTPNum,TreatPlanNum,PatNum,ProcNumOrig,ProcCode,Descript,FeeAmt,PatAmt) VALUES
  (7000401,7000401,7000401,7000401,'OR020','Old rows filling',100.0,100.0);
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,Signature,Signature2) VALUES
  (7000401,7000401,7000401,@day - INTERVAL 60 DAY + INTERVAL 600 MINUTE,7000001,'The note of a deleted procedure','','');
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,Note,CompletedAmt,PayAmt,IsDynamic,ChargeFrequency,DatePayPlanStart) VALUES
  (7000401,7000401,7000401,@day - INTERVAL 50 DAY,'',100.0,20.0,1,3,@day - INTERVAL 50 DAY);
INSERT INTO payplanlink (PayPlanLinkNum,PayPlanNum,LinkType,FKey,SecDateTEntry) VALUES
  (7000401,7000401,2,7000401,@day - INTERVAL 50 DAY);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Note,ProvNum,ClinicNum,ProcNum,SecDateTEntry,FKey,
  LinkType) VALUES
  (7000401,7000401,7000401,7000401,@day - INTERVAL 50 DAY,20.0,'',7000001,7000001,7000401,@day - INTERVAL 50 DAY,7000401,2);

/* 05. Insurance that points nowhere: patplan without inssub, inssub without plan or subscriber, plan without carrier, claim rows without a claim
   Met by: Insurance setup, Claims. */
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID) VALUES
  (7000501,7999999,7000501,'OLD050001');
INSERT INTO insplan (PlanNum,GroupName,GroupNum,FeeSched,ClaimFormNum,CopayFeeSched,EmployerNum,CarrierNum,AllowedFeeSched) VALUES
  (7000502,'No carrier','',7999999,7999999,7999999,7999999,7999999,7999999),
  (7000503,'Carrier zero','',0,0,0,0,0,0);
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID) VALUES
  (7000502,7000502,7999999,'OLD050002'),
  (7000503,7000503,7000503,''),
  (7000504,0,7000504,'OLD050004');
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7000501,'Oldrow05','NoSubscription',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000501,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,InsSubNum) VALUES
  (7000501,7000501,1,7999999),
  (7000502,7000501,2,0);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7000502,'Oldrow05','NoPlan',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7000502,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7000503,7000502,1,0,7000501),
  (7000504,7000502,2,2,7000502);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7000503,'Oldrow05','NoCarrier',1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7000503,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,InsSubNum) VALUES
  (7000505,7000503,1,7000503);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7000504,'Oldrow05','PlanZero',0,'1980-05-05','104 Fictional Street','Ambervale','WA','98101','(206)555-0104',7000504,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,InsSubNum) VALUES
  (7000506,7000504,1,7000504),
  (7000507,7999999,1,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000501,7000501,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000503,7000503,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,PlanNum2,ClinicNum,ClaimForm,AttachedFlags,AttachmentID,InsSubNum,InsSubNum2,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7000501,7000501,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7999999,7999999,100.0,80.0,'','P',7999999,0,0,7000001,7999999,'','',7999999,0,'7000501/7000501',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY),
  (7000502,7000503,@day - INTERVAL 60 DAY,'0001-01-01','W','0001-01-01',7000503,7000001,100.0,80.0,'','P',7000001,0,0,7000001,0,'','',7000503,0,'7000503/7000502',@day - INTERVAL 60 DAY,'0001-01-01'),
  (7000503,7999999,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,0,7000001,0,'','',7000001,0,'7999999/7000503',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY),
  (7000504,7000502,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',0,7000001,100.0,80.0,'','P',7000001,0,7999999,7000001,0,'','',0,7999999,'7000502/7000504',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,ClaimPaymentNum,PlanNum,DateCP,CodeSent,
  AllowedOverride,BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,
  WriteOffEstOverride,ClinicNum,InsSubNum,PayPlanNum,ClaimPaymentTracking,SecDateEntry) VALUES
  (7000501,7000501,7000501,7000501,7000001,100.0,80.0,0,0,0,7999999,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7999999,0,0,@day - INTERVAL 60 DAY),
  (7000502,7000501,7999999,7000501,7000001,100.0,80.0,0,0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,0,0,@day - INTERVAL 60 DAY),
  (7000503,7999999,7000501,7000501,7000001,100.0,80.0,0,0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,0,0,@day - INTERVAL 60 DAY),
  (7000504,7000503,7000502,7000503,7000001,100.0,80.0,0,0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000503,0,0,@day - INTERVAL 60 DAY),
  (7000505,7000501,7000501,7000501,7000001,100.0,80.0,1,80.0,7999999,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,0,0,@day - INTERVAL 60 DAY),
  (7000506,7000501,7000501,7999999,7000001,100.0,80.0,0,0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,0,0,@day - INTERVAL 60 DAY),
  (7000507,0,0,7000501,7000001,0.0,0.0,3,50.0,0,7999999,@day - INTERVAL 60 DAY,'',-1.0,0.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,0.0,-1.0,-1.0,-1.0,-1.0,7000001,7999999,0,0,@day - INTERVAL 60 DAY),
  (7000508,7000501,7000501,7000501,7999999,100.0,80.0,0,0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7999999,7000001,7999999,7999999,@day - INTERVAL 60 DAY);
INSERT INTO benefit (BenefitNum,PlanNum,PatPlanNum,CovCatNum,BenefitType,Percent,TimePeriod,QuantityQualifier,Quantity,CodeNum,SecDateTEntry,
  CodeGroupNum,ToothRange) VALUES
  (7000501,7999999,0,7999999,1,80,2,0,0,0,@day - INTERVAL 60 DAY,0,''),
  (7000502,0,7999999,0,5,0,2,1,2,7999999,@day - INTERVAL 60 DAY,7999999,'');
INSERT INTO insverify (InsVerifyNum,DateLastVerified,UserNum,VerifyType,FKey,DefNum,DateTimeEntry) VALUES
  (7000501,@day - INTERVAL 60 DAY,7999999,2,7999999,7999999,@day - INTERVAL 60 DAY);
INSERT INTO inspending (InsPendingNum,PatNum,PatNumSubscriber,Ordinal,CarrierName) VALUES
  (7000501,7999999,7999999,1,'Of nobody');
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,ClinicNum,DepositNum,CarrierName,PayType) VALUES
  (7000501,@day - INTERVAL 20 DAY,80.0,'5001',7000001,7999999,'No claims',7999999);
INSERT INTO claimattach (ClaimAttachNum,ClaimNum,DisplayedFileName,ActualFileName) VALUES
  (7000501,7999999,'gone.jpg','gone.jpg');
INSERT INTO substitutionlink (SubstitutionLinkNum,PlanNum,CodeNum,SubstitutionCode) VALUES
  (7000501,7999999,7999999,'OR010');
INSERT INTO claimsnapshot (ClaimSnapshotNum,ProcNum,ClaimType,Fee,DateTEntry,ClaimProcNum) VALUES
  (7000501,7999999,'P',100.0,@day - INTERVAL 60 DAY,7999999);

/* 06. Families that do not fit together: a guarantor who is another one's dependant, who is gone or deleted; a super family without its head
   Met by: Patients, Ledger. */
INSERT INTO patient (PatNum,LName,FName,PatStatus,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,SuperFamily,SecDateEntry,HasSuperBilling) VALUES
  (7000601,'Oldrow06','Head',0,1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000601,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000602,'Oldrow06','DependantOfHead',0,0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7000601,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000603,'Oldrow06','DependantOfDependant',0,1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7000602,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000604,'Oldrow06','GuarantorGone',0,0,'1980-05-05','104 Fictional Street','Ambervale','WA','98101','(206)555-0104',7999999,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000605,'Oldrow06','GuarantorZero',0,1,'1980-05-06','105 Fictional Street','Ambervale','WA','98101','(206)555-0105',0,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000606,'Oldrow06','DeletedHead',4,0,'1980-05-07','106 Fictional Street','Ambervale','WA','98101','(206)555-0106',7000606,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000607,'Oldrow06','OfDeletedHead',0,1,'1980-05-08','107 Fictional Street','Ambervale','WA','98101','(206)555-0107',7000606,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000608,'Oldrow06','EachOtherA',0,0,'1980-05-09','108 Fictional Street','Ambervale','WA','98101','(206)555-0108',7000609,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000609,'Oldrow06','EachOtherB',0,1,'1980-05-10','109 Fictional Street','Ambervale','WA','98101','(206)555-0109',7000608,7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02',0),
  (7000610,'Oldrow06','SuperHeadGone',0,0,'1980-05-11','110 Fictional Street','Ambervale','WA','98101','(206)555-0110',7000610,7000001,7000010,'','','2015-03-02',7000001,'',7999999,'2015-03-02',0),
  (7000611,'Oldrow06','SuperHeadIsDependant',0,1,'1980-05-12','111 Fictional Street','Ambervale','WA','98101','(206)555-0111',7000611,7000001,7000010,'','','2015-03-02',7000001,'',7000602,'2015-03-02',0),
  (7000612,'Oldrow06','SuperHead',0,0,'1980-05-13','112 Fictional Street','Ambervale','WA','98101','(206)555-0112',7000612,7000001,7000010,'','','2015-03-02',7000001,'',7000612,'2015-03-02',1),
  (7000613,'Oldrow06','SuperMember',0,1,'1980-05-14','113 Fictional Street','Ambervale','WA','98101','(206)555-0113',7000613,7000001,7000010,'','','2015-03-02',7000001,'',7000612,'2015-03-02',1);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000601,7000603,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000602,7000604,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7000603,7000607,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7000601,7000012,@day - INTERVAL 30 DAY,30.0,'101',7000601,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7000601,30.0,7000603,@day - INTERVAL 30 DAY,7000601,7000001,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001);

/* 07. Hidden and deleted things that are in use
   Met by: Appointments, Procedures, Setup lists, Insurance setup, Time clock. */
INSERT INTO medication (MedicationNum,MedName,GenericNum,Notes,IsHidden) VALUES
  (7000701,'Old rows hidden medicine',7000701,'',1);
INSERT INTO allergydef (AllergyDefNum,Description,IsHidden) VALUES
  (7000701,'Old rows hidden allergy',1);
INSERT INTO diseasedef (DiseaseDefNum,DiseaseName,ItemOrder,IsHidden) VALUES
  (7000701,'Old rows hidden problem',901,1);
INSERT INTO referral (ReferralNum,LName,FName,Note,IsHidden,NationalProvID) VALUES
  (7000701,'Oldrow','Hidden Referral','',1,'');
INSERT INTO appointmenttype (AppointmentTypeNum,AppointmentTypeName,ItemOrder,IsHidden,Pattern) VALUES
  (7000701,'Old rows hidden type',900,1,'/XX/');
INSERT INTO laboratory (LaboratoryNum,Description,Phone,Notes,IsHidden) VALUES
  (7000701,'Old rows hidden laboratory','','',1);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,SecProv,FeeSched,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7000701,'Oldrow07','HiddenInUse',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000701,7000003,7000004,7000002,7000030,'','','2015-03-02',7000002,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,InsSubNum) VALUES
  (7000701,7000701,1,7000002);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,ProvHyg,AptDateTime,ProcDescript,ClinicNum,AppointmentTypeNum,
  SecDateTEntry) VALUES
  (7000701,7000701,1,'/XXXX/',7000034,7000002,'',7000003,7000004,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,'Filling',7000002,7000701,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,CodeMod4,
  RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000701,7000701,7000701,@day - INTERVAL 60 DAY,100.0,1,7000003,@day - INTERVAL 60 DAY,7000002,7000006,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7000702,7000701,0,@day - INTERVAL 60 DAY,100.0,2,7000004,@day - INTERVAL 60 DAY,7000002,7000006,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,DateEntry,ClinicNum) VALUES
  (7000701,@day - INTERVAL 50 DAY,10.0,7000701,7000031,7000003,'',@day - INTERVAL 60 DAY,@day - INTERVAL 50 DAY,7000002);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7000701,7000032,@day - INTERVAL 30 DAY,15.0,'101',7000701,7000002,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7000701,15.0,7000701,@day - INTERVAL 30 DAY,7000701,7000004,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000002);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7000701,7000701,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000002,7000003,100.0,80.0,'','P',7000004,0,7000002,'','',7000002,'7000701/7000701',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7000701,7000702,7000701,7000701,7000004,100.0,80.0,0,7000002,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000002,7000002,@day - INTERVAL 60 DAY);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000701,7000701,@day - INTERVAL 50 DAY + INTERVAL 540 MINUTE,7000038,'Of a hidden kind, by a hidden user',3,1,7000002);
INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ImgType,Signature) VALUES
  (7000701,'In a hidden category',@day - INTERVAL 50 DAY + INTERVAL 540 MINUTE,7000035,7000701,'oldrow07-01.jpg',2,'');
INSERT INTO medicationpat (MedicationPatNum,PatNum,MedicationNum,PatNote) VALUES
  (7000701,7000701,7000701,'');
INSERT INTO allergy (AllergyNum,AllergyDefNum,PatNum,StatusIsActive) VALUES
  (7000701,7000701,7000701,1);
INSERT INTO disease (DiseaseNum,PatNum,DiseaseDefNum,PatNote) VALUES
  (7000701,7000701,7000701,'');
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,Note) VALUES
  (7000701,7000701,7000701,1,@day - INTERVAL 50 DAY,1,'');
INSERT INTO labcase (LabCaseNum,PatNum,LaboratoryNum,AptNum,DateTimeCreated,ProvNum,Instructions) VALUES
  (7000701,7000701,7000701,7000701,@day - INTERVAL 50 DAY + INTERVAL 540 MINUTE,7000003,'');
INSERT INTO schedule (ScheduleNum,SchedDate,StartTime,StopTime,SchedType,ProvNum,Note,ClinicNum) VALUES
  (7000701,@day + INTERVAL 30 DAY,'08:00:00','17:00:00',1,7000003,'',7000002);
INSERT INTO scheduleop (ScheduleOpNum,ScheduleNum,OperatoryNum) VALUES
  (7000701,7000701,7000002);
INSERT INTO clockevent (ClockEventNum,EmployeeNum,TimeEntered1,TimeDisplayed1,Note) VALUES
  (7000701,7000002,@day - INTERVAL 400 DAY + INTERVAL 480 MINUTE,@day - INTERVAL 400 DAY + INTERVAL 480 MINUTE,'');
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,IsDisabled,RecallTypeNum,DisableUntilBalance) VALUES
  (7000701,7000701,@day + INTERVAL 10 DAY,@day + INTERVAL 10 DAY,393216,'',1,7000001,50.0);

/* 08. Every patient status, each with something still open; merged patients
   Met by: Patients, Appointments, Ledger. */
INSERT INTO patient (PatNum,LName,FName,PatStatus,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,DateTimeDeceased,SecDateEntry) VALUES
  (7000801,'Oldrow08','NonPatient',1,1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000801,7000001,7000010,'','','2015-03-02',7000001,'','0001-01-01','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7000801,7000801,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000801,7000801,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,RecallTypeNum) VALUES
  (7000801,7000801,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,393216,'',7000001);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000801,7000801,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,7000018,'Called',3,1,7000001);
INSERT INTO patient (PatNum,LName,FName,PatStatus,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,DateTimeDeceased,SecDateEntry) VALUES
  (7000802,'Oldrow08','Inactive',2,0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7000802,7000001,7000010,'','','2015-03-02',7000001,'','0001-01-01','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7000802,7000802,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 600 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000802,7000802,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,RecallTypeNum) VALUES
  (7000802,7000802,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,393216,'',7000001);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000802,7000802,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,7000018,'Called',3,1,7000001);
INSERT INTO patient (PatNum,LName,FName,PatStatus,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,DateTimeDeceased,SecDateEntry) VALUES
  (7000803,'Oldrow08','Archived',3,1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7000803,7000001,7000010,'','','2015-03-02',7000001,'','0001-01-01','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7000803,7000803,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 660 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000803,7000803,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,RecallTypeNum) VALUES
  (7000803,7000803,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,393216,'',7000001);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000803,7000803,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,7000018,'Called',3,1,7000001);
INSERT INTO patient (PatNum,LName,FName,PatStatus,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,DateTimeDeceased,SecDateEntry) VALUES
  (7000804,'Oldrow08','Deleted',4,0,'1980-05-05','104 Fictional Street','Ambervale','WA','98101','(206)555-0104',7000804,7000001,7000010,'','','2015-03-02',7000001,'','0001-01-01','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7000804,7000804,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 720 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000804,7000804,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,RecallTypeNum) VALUES
  (7000804,7000804,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,393216,'',7000001);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000804,7000804,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,7000018,'Called',3,1,7000001);
INSERT INTO patient (PatNum,LName,FName,PatStatus,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,DateTimeDeceased,SecDateEntry) VALUES
  (7000805,'Oldrow08','Deceased',5,1,'1980-05-06','105 Fictional Street','Ambervale','WA','98101','(206)555-0105',7000805,7000001,7000010,'','','2015-03-02',7000001,'',@day - INTERVAL 90 DAY,'2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7000805,7000805,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 780 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000805,7000805,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,RecallTypeNum) VALUES
  (7000805,7000805,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,393216,'',7000001);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000805,7000805,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,7000018,'Called',3,1,7000001);
INSERT INTO patient (PatNum,LName,FName,PatStatus,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,DateTimeDeceased,SecDateEntry) VALUES
  (7000806,'Oldrow08','Prospective',6,0,'1980-05-07','106 Fictional Street','Ambervale','WA','98101','(206)555-0106',7000806,7000001,7000010,'','','2015-03-02',7000001,'','0001-01-01','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7000806,7000806,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 840 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000806,7000806,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,RecallTypeNum) VALUES
  (7000806,7000806,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,393216,'',7000001);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000806,7000806,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,7000018,'Called',3,1,7000001);
INSERT INTO patient (PatNum,LName,FName,PatStatus,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,SecDateEntry,PatNumCloneFrom) VALUES
  (7000810,'Oldrow08','MergedInto',0,0,'1980-05-11','110 Fictional Street','Ambervale','WA','98101','(206)555-0110',7000810,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02',0),
  (7000811,'Oldrow08','MergedAway',3,1,'1980-05-12','111 Fictional Street','Ambervale','WA','98101','(206)555-0111',7000811,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02',0),
  (7000812,'Oldrow08','MergedTwice',3,0,'1980-05-13','112 Fictional Street','Ambervale','WA','98101','(206)555-0112',7000812,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02',0),
  (7000813,'Oldrow08','MergedAndDeleted',4,1,'1980-05-14','113 Fictional Street','Ambervale','WA','98101','(206)555-0113',7000813,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02',0),
  (7000814,'Oldrow08','MergedIntoNobody',3,0,'1980-05-15','114 Fictional Street','Ambervale','WA','98101','(206)555-0114',7000814,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02',0),
  (7000815,'Oldrow08','Clone',0,1,'1980-05-16','115 Fictional Street','Ambervale','WA','98101','(206)555-0115',7000815,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02',7000810);
INSERT INTO patientlink (PatientLinkNum,PatNumFrom,PatNumTo,LinkType,DateTimeLink) VALUES
  (7000801,7000811,7000810,1,@day - INTERVAL 300 DAY),
  (7000802,7000812,7000811,1,@day - INTERVAL 400 DAY),
  (7000803,7000813,7000810,1,@day - INTERVAL 300 DAY),
  (7000804,7000814,7999999,1,@day - INTERVAL 300 DAY),
  (7000805,7000810,7000815,2,@day - INTERVAL 200 DAY),
  (7000806,7000811,7000810,0,'0001-01-01 00:00:00');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000811,7000811,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000811,7000812,@day - INTERVAL 500 DAY + INTERVAL 540 MINUTE,7000018,'Left on the old chart',3,1,7000001);

/* 09. Values of earlier versions that are no longer written
   Met by: Appointments, Claims, Insurance setup, Tasks and commlog.
   schedule.Status 1 (closed), AptStatus 4 (ASAP, now Priority 1), PlanType f, claim status I and H, a task list by day, a problem and an insurance type that are out of range. */
INSERT INTO patient (PatNum,LName,FName,Gender,Position,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,CreditType,PriProv,BillingType,AddrNote,
  FamFinUrgNote,StudentStatus,GradeLevel,Urgency,DateFirstVisit,ClinicNum,PreferContactMethod,Title,SecDateEntry) VALUES
  (7000901,'Oldrow09','OldValues',2,4,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7000901,'x',7000001,7000010,'','','N',14,3,'2015-03-02',7000001,6,'','2015-03-02');
INSERT INTO schedule (ScheduleNum,SchedDate,StartTime,StopTime,SchedType,ProvNum,Note,Status,EmployeeNum,ClinicNum) VALUES
  (7000901,@day + INTERVAL 35 DAY,'00:00:00','00:00:00',1,7000001,'',1,0,7000001),
  (7000902,@day + INTERVAL 36 DAY,'00:00:00','00:00:00',0,0,'Closed',2,0,0),
  (7000903,@day + INTERVAL 37 DAY,'08:00:00','12:00:00',3,0,'',0,7000002,0),
  (7000904,@day - INTERVAL 2500 DAY,'08:00:00','12:00:00',1,7000001,'',1,0,0);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry,Priority) VALUES
  (7000901,7000901,4,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY,0),
  (7000902,7000901,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 600 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY,1),
  (7000903,7000901,7,'/XXXX/',7000014,7000001,'A note to the patient',7000001,@day + INTERVAL 30 DAY + INTERVAL 660 MINUTE,'',7000001,@day - INTERVAL 60 DAY,0),
  (7000904,7000901,8,'/XXXX/',7000014,7000001,'A finished note',7000001,@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,'',7000001,@day - INTERVAL 60 DAY,0),
  (7000905,7000901,0,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 780 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY,0);
INSERT INTO insplan (PlanNum,GroupName,GroupNum,FeeSched,PlanType,ClaimFormNum,CarrierNum,CobRule) VALUES
  (7000901,'Flat copay of old','',7000001,'f',7000001,7000001,0),
  (7000902,'Capitation','',7000001,'c',7000001,7000001,0),
  (7000903,'PPO','',7000001,'p',7000001,7000001,1);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000901,7000901,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7000901,7000901,@day - INTERVAL 60 DAY,'0001-01-01','I','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7000901/7000901',@day - INTERVAL 60 DAY,'0001-01-01'),
  (7000902,7000901,@day - INTERVAL 60 DAY,'0001-01-01','H','0001-01-01',7000001,7000001,100.0,80.0,'','S',7000001,0,7000001,'','',7000001,'7000901/7000902',@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7000901,7000901,7000901,7000901,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7000902,7000901,7000902,7000901,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,OldCode,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,
  CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7000902,7000901,'',@day - INTERVAL 60 DAY,100.0,'MO','14',7,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7000903,7000901,'',@day - INTERVAL 60 DAY,100.0,'MO','14',8,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7000904,7000901,'',@day - INTERVAL 60 DAY,100.0,'MO','14',5,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7000905,7000901,'0120',@day - INTERVAL 60 DAY,100.0,'','',2,7000001,@day - INTERVAL 60 DAY,7000001,7000001,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO tasklist (TaskListNum,Descript,DateTL,IsRepeating,DateType,DateTimeEntry) VALUES
  (7000901,'A list by day, from before',@day - INTERVAL 900 DAY,0,1,@day - INTERVAL 900 DAY),
  (7000902,'A repeating list','0001-01-01',1,2,@day - INTERVAL 900 DAY);
INSERT INTO task (TaskNum,TaskListNum,DateTask,Descript,IsRepeating,DateType,FromNum,DateTimeEntry,UserNum) VALUES
  (7000901,0,@day - INTERVAL 900 DAY,'A task of one day',0,1,7000902,@day - INTERVAL 900 DAY + INTERVAL 540 MINUTE,7000001),
  (7000902,7000902,'0001-01-01','A repeating task',1,3,0,@day - INTERVAL 900 DAY + INTERVAL 540 MINUTE,7000001);
INSERT INTO fee (FeeNum,Amount,OldCode,FeeSched,UseDefaultFee,UseDefaultCov,CodeNum) VALUES
  (7000901,77.0,'0120',7000001,1,1,7000007);
INSERT INTO emailmessage (EmailMessageNum,PatNum,ToAddress,FromAddress,Subject,BodyText,MsgDateTime,SentOrReceived,RawEmailIn) VALUES
  (7000901,7000901,'oldrow09@example.com','office@example.com','Encrypted, from the years of direct messages','x',@day - INTERVAL 900 DAY + INTERVAL 540 MINUTE,9,'');
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7000901,7000901,@day - INTERVAL 900 DAY + INTERVAL 540 MINUTE,0,'Without a type',0,0,0);
INSERT INTO screen (ScreenNum,Gender,RaceOld,GradeLevel,Age,Birthdate,ScreenGroupNum,Comments) VALUES
  (7000901,2,5,7,8,'0000-00-00',7999999,'From before the sheets');
INSERT INTO patientrace (PatientRaceNum,PatNum,Race) VALUES
  (7000901,7000901,10);

/* 10. Appointments that do not agree with their procedures: planned ones without a place in the order, complete ones without procedures
   Met by: Appointments, Procedures. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,PlannedIsDone,Title,SecDateEntry) VALUES
  (7001001,'Oldrow10','Planned',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001001,7000001,7000010,'','','2015-03-02',7000001,1,'','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,NextAptNum,ProcDescript,ClinicNum,SecDateTEntry,
  ItemOrderPlanned) VALUES
  (7001001,7001001,6,'/XXXX/',7000014,0,'',7000001,'0001-01-01',0,'Filling',7000001,@day - INTERVAL 60 DAY,0),
  (7001002,7001001,6,'/XXXX/',7000014,0,'',7000001,'0001-01-01',0,'Filling',7000001,@day - INTERVAL 60 DAY,0),
  (7001003,7001001,6,'/XXXX/',7000014,0,'',7000001,'0001-01-01',0,'Filling',7000001,@day - INTERVAL 60 DAY,7),
  (7001004,7001001,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,7001001,'Filling',7000001,@day - INTERVAL 60 DAY,0),
  (7001005,7001001,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 31 DAY + INTERVAL 540 MINUTE,7001001,'Filling',7000001,@day - INTERVAL 60 DAY,0);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,PlannedAptNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,
  CodeMod2,CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001001,7001001,0,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,7001001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7001002,7001001,7001005,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,7001003,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001002,'Oldrow10','CompleteAppointments',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7001002,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7001010,7001002,2,'/XXXX/',7000014,7000001,'',7000001,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,'',7000001,@day - INTERVAL 60 DAY),
  (7001011,7001002,2,'/XXXX/',7000014,7000001,'',7000001,@day - INTERVAL 61 DAY + INTERVAL 540 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,
  CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001010,7001002,7001011,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7001012,7001002,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 32 DAY + INTERVAL 540 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,
  CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001011,7001002,7001012,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7001013,7001002,5,'/XXXX/',7000014,7000001,'',7000001,@day - INTERVAL 20 DAY + INTERVAL 540 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,
  CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001012,7001002,7001013,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001003,'Oldrow10','StrangeTimes',1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7001003,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,DateTimeArrived,DateTimeSeated,
  DateTimeDismissed,SecDateTEntry) VALUES
  (7001020,7001003,1,'',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 480 MINUTE,'Filling',7000001,'0001-01-01 00:00:00','0001-01-01 00:00:00','0001-01-01 00:00:00',@day - INTERVAL 60 DAY),
  (7001021,7001003,1,NULL,7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,'Filling',7000001,'0001-01-01 00:00:00','0001-01-01 00:00:00','0001-01-01 00:00:00',@day - INTERVAL 60 DAY),
  (7001022,7001003,1,'XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 1320 MINUTE,'Ends on the next day',7000001,'0001-01-01 00:00:00','0001-01-01 00:00:00','0001-01-01 00:00:00',@day - INTERVAL 60 DAY),
  (7001023,7001003,1,'/XXXX/',7000014,7000001,'',7000001,'0001-01-01','Filling',7000001,'0001-01-01 00:00:00','0001-01-01 00:00:00','0001-01-01 00:00:00',@day - INTERVAL 60 DAY),
  (7001024,7001003,3,'/XXXX/',7000014,7000001,'',7000001,@day - INTERVAL 40 DAY + INTERVAL 540 MINUTE,'Filling',7000001,'0001-01-01 00:00:00','0001-01-01 00:00:00','0001-01-01 00:00:00',@day - INTERVAL 60 DAY),
  (7001025,7001003,1,'/XXXX/',7000014,0,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,'Filling',7000001,'0001-01-01 00:00:00','0001-01-01 00:00:00','0001-01-01 00:00:00',@day - INTERVAL 60 DAY),
  (7001026,7001003,1,'//XX//ab',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 840 MINUTE,'Filling',7000001,'0001-01-01 00:00:00','0001-01-01 00:00:00','0001-01-01 00:00:00',@day - INTERVAL 60 DAY),
  (7001027,7001003,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 900 MINUTE,'Filling',7000001,@day + INTERVAL 30 DAY + INTERVAL 960 MINUTE,@day + INTERVAL 30 DAY + INTERVAL 900 MINUTE,@day + INTERVAL 30 DAY + INTERVAL 840 MINUTE,@day - INTERVAL 60 DAY),
  (7001028,7001003,1,'/XXXX/',7000014,7000001,'',7000001,@day - INTERVAL 700 DAY + INTERVAL 540 MINUTE,'Filling',7000001,'0001-01-01 00:00:00','0001-01-01 00:00:00','0001-01-01 00:00:00',@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,
  CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001020,7001003,7001010,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7001021,7001003,7001024,@day - INTERVAL 55 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
-- Procedure 7001020 is on the appointment of another patient.
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7001030,7001003,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 570 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY),
  (7001031,7001003,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 30 DAY + INTERVAL 570 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY);
INSERT INTO histappointment (HistApptNum,HistUserNum,HistDateTStamp,HistApptAction,AptNum,PatNum,AptStatus,Note,ProcDescript,ProcsColored) VALUES
  (7001001,7000001,@day - INTERVAL 40 DAY + INTERVAL 540 MINUTE,3,7999999,7001003,1,'Of an appointment that is gone','','');

/* 11. Signatures as earlier versions wrote them
   Met by: Procedures, Treatment plans, Tasks and commlog, Forms.
   Signed over the text with each kind of line end; valid ones, one broken by a later change of the text, one without its signer, and strings of a Topaz pad.
   The dates are fixed, because they are part of what was signed. Signatures of the commlog are over the date as an en-US computer writes it. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001101,'Oldrow11','Signatures',1,'1970-07-07','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001101,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001101,7001101,'2012-03-05',100.0,'MO','14',2,7000001,'2012-03-05',7000001,7000002,'','','','','',1,'2012-03-05','2012-03-05','2012-03-05'),
  (7001102,7001101,'2012-03-05',100.0,'MO','14',2,7000001,'2012-03-05',7000001,7000002,'','','','','',1,'2012-03-05','2012-03-05','2012-03-05'),
  (7001103,7001101,'2012-03-05',100.0,'MO','14',2,7000001,'2012-03-05',7000001,7000002,'','','','','',1,'2012-03-05','2012-03-05','2012-03-05'),
  (7001104,7001101,'2012-03-05',100.0,'MO','14',2,7000001,'2012-03-05',7000001,7000002,'','','','','',1,'2012-03-05','2012-03-05','2012-03-05'),
  (7001105,7001101,'2012-03-05',100.0,'MO','14',2,7000001,'2012-03-05',7000001,7000002,'','','','','',1,'2012-03-05','2012-03-05','2012-03-05'),
  (7001106,7001101,'2012-03-05',100.0,'MO','14',2,7000001,'2012-03-05',7000001,7000002,'','','','','',1,'2012-03-05','2012-03-05','2012-03-05'),
  (7001107,7001101,'2012-03-05',100.0,'MO','14',2,7000001,'2012-03-05',7000001,7000002,'','','','','',1,'2012-03-05','2012-03-05','2012-03-05');
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,SigIsTopaz,Signature,UserNum2,Signature2) VALUES
  (7001101,7001101,7001101,'2012-03-05 10:00:00',7000001,'First line\nsecond line',0,'byV3490YPz89oN3BJsAZPCO0Z6B5ht3a1T0Sdnf4wKz1J9oOwIaumrZc9PEI14RL',0,''),
  (7001102,7001101,7001102,'2012-03-05 10:00:00',7000001,'First line\r\nsecond line',0,'byV3490YPz89oN3BJsAZPCO0Z6B5ht3a1T0Sdnf4wKz1J9oOwIaumrZc9PEI14RL',0,''),
  (7001103,7001101,7001103,'2012-03-05 10:00:00',7000001,'First line\r\nsecond line',0,'GMV0XEXfKqAHS2CHNVNHuIyCb2YOI3owHxD7TICbJFlMn6GZ26s1o7D1bP+kVv3p',0,''),
  (7001104,7001101,7001104,'2012-03-05 10:00:00',7000001,'First line\nsecond line',0,'GMV0XEXfKqAHS2CHNVNHuIyCb2YOI3owHxD7TICbJFlMn6GZ26s1o7D1bP+kVv3p',0,''),
  (7001105,7001101,7001105,'2012-03-05 10:00:00',7000001,'First line\nsecond line (changed later)',0,'byV3490YPz89oN3BJsAZPCO0Z6B5ht3a1T0Sdnf4wKz1J9oOwIaumrZc9PEI14RL',0,''),
  (7001106,7001101,7001106,'2012-03-05 10:00:00',7000001,'Signed by typing',0,'a1bRHzucP34ACKC0CzSsjLeq9BuamXlHPakAU/xLXd0Ofc9ispIPQGYno5LXLHoqHYrHfyeMMco36oelbLEcU7MwmGPf9Rii6ybifdc9IS4CTMIPn63chVk6d/H6bd7Jwxt/NEK6UCCLJ6aY1iqG3vkffr4E7S/2xriE35li0Kn8xin7PrLtcce0f0elbxtM9ctNwb4d386TUV1Bd9/6W+ecFRUgpWjDjj4NTzlFiWU=',0,''),
  (7001107,7001101,7001107,'2012-03-05 10:00:00',0,'Signed on a Topaz pad, by nobody known',1,'0100FFD8A0B1C2D3E4F50617283940516273',0,''),
  (7001108,7001101,7001101,'2012-03-04 10:00:00',7000001,'An earlier version, signed twice',0,'PKGwA8bVgTC71tCq5MRid7AMbceFapqCrV2IQM9pHpBGXz4vTsK9mELSdRNiDXfh',7000002,'z+Z2rAC4dm4Yl0D9Pgge0w==');
INSERT INTO treatplan (TreatPlanNum,PatNum,DateTP,Heading,Note,Signature,SecDateEntry,DateTSigned) VALUES
  (7001101,7001101,'2012-03-05','Signed plan','First line\nsecond line','1CnJ797tFANqg7cvXcJrGRUlUQZBLbjL0NoIVMWMYn8PwtnDU26RrlHXrjw9918E','2012-03-05','0001-01-01'),
  (7001102,7001101,'2012-03-05','Signed plan, text of a Windows box','First line\r\nsecond line','1CnJ797tFANqg7cvXcJrGRUlUQZBLbjL0NoIVMWMYn8PwtnDU26RrlHXrjw9918E','2012-03-05','0001-01-01 00:00:00');
INSERT INTO proctp (ProcTPNum,TreatPlanNum,PatNum,ProcNumOrig,ItemOrder,ProcCode,Descript,FeeAmt,PatAmt,ProvNum,DateTP,ClinicNum) VALUES
  (7001101,7001101,7001101,7001101,0,'OR020','Old rows filling',100.0,100.0,7000001,'2012-03-05',7000001),
  (7001102,7001102,7001101,7001101,0,'OR020','Old rows filling',100.0,100.0,7000001,'2012-03-05',7000001);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum,Signature,SigIsTopaz) VALUES
  (7001101,7001101,'2012-03-05 09:30:00',7000018,'Agreed on the phone',3,2,7000001,'fM1Nf1IeFISo6Cm/qLPjupGxGdZuNI8vTh4jslJtKV6BhyU4ceJQHiuSHmyaub0i',0),
  (7001102,7001101,'2012-03-05 09:31:00',7000018,'Signed on a pad',3,2,7000001,'0100FFD8A0B1C2D3E4F50617283940516273',1);
INSERT INTO sheet (SheetNum,SheetType,PatNum,DateTimeSheet,FontSize,FontName,Width,Height,InternalNote,Description,SheetDefNum) VALUES
  (7001101,6,7001101,'2012-03-05 09:00:00',9.0,'Arial',850,1100,'','Signed consent',7000001),
  (7001102,6,7001101,'2012-03-05 09:00:00',9.0,'Arial',850,1100,'','Signed on a pad',7000001);
INSERT INTO sheetfield (SheetFieldNum,SheetNum,FieldType,FieldName,FieldValue,FontSize,FontName,XPos,YPos,Width,Height,ReportableName) VALUES
  (7001101,7001101,2,'','I agree.',9.0,'Arial',50,50,300,40,''),
  (7001102,7001101,1,'name','Signatures Oldrow11',9.0,'Arial',50,100,300,40,''),
  (7001103,7001101,9,'','0pdWDMJHIcApM79+CIeZjoWxY9Zy8YoJ47rguluRpL1SUhtKvJWvGGylwY35iiXyw',9.0,'Arial',50,150,300,40,''),
  (7001104,7001102,2,'','I agree.',9.0,'Arial',50,50,300,40,''),
  (7001105,7001102,9,'','10100FFD8A0B1C2D3E4F50617283940516273',9.0,'Arial',50,150,300,40,''),
  (7001106,7001102,9,'','',9.0,'Arial',50,200,300,40,'');

/* 12. Rows that are there twice: estimates, recalls, insurance checks, fees, user settings, plans with the same place, fields, measurements
   Met by: Claims, Appointments, Insurance setup, Setup lists, Clinical, Preferences. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001201,'Oldrow12','Doubles',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001201,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,InsSubNum) VALUES
  (7001201,7001201,1,7000001),
  (7001202,7001201,1,7000002),
  (7001203,7001201,1,7000001);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001202,'Oldrow12','OrdinalFromTwo',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7001202,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,InsSubNum) VALUES
  (7001204,7001202,2,7000001);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001203,'Oldrow12','OrdinalZero',1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7001203,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,InsSubNum) VALUES
  (7001205,7001203,0,7000001),
  (7001206,7001203,3,7000002);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001201,7001201,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001201,7001201,0,7001201,7000001,100.0,80.0,6,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7001202,7001201,0,7001201,7000001,100.0,80.0,6,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7001203,7001201,0,7001201,7000001,100.0,80.0,6,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,Note,RecallTypeNum) VALUES
  (7001201,7001201,@day + INTERVAL 5 DAY,@day + INTERVAL 5 DAY,393216,'',7000001),
  (7001202,7001201,@day + INTERVAL 10 DAY,@day + INTERVAL 10 DAY,393216,'',7000001);
INSERT INTO insverify (InsVerifyNum,DateLastVerified,UserNum,VerifyType,FKey,DateTimeEntry) VALUES
  (7001201,@day - INTERVAL 30 DAY,7000001,2,7001201,@day - INTERVAL 30 DAY),
  (7001202,@day - INTERVAL 60 DAY,7000001,2,7001201,@day - INTERVAL 60 DAY),
  (7001203,@day - INTERVAL 30 DAY,0,1,7000001,@day - INTERVAL 30 DAY),
  (7001204,'0001-01-01',0,1,7000001,@day - INTERVAL 20 DAY);
INSERT INTO fee (FeeNum,Amount,FeeSched,CodeNum) VALUES
  (7001201,101.0,7000002,7000001),
  (7001202,101.0,7000002,7000001),
  (7001203,99.5,7000002,7000001);
INSERT INTO userodpref (UserOdPrefNum,UserNum,Fkey,FkeyType,ValueString) VALUES
  (7001201,7000001,0,5,'1'),
  (7001202,7000001,0,5,'1'),
  (7001203,7000001,0,5,'0');
INSERT INTO patfield (PatFieldNum,PatNum,FieldName,FieldValue) VALUES
  (7001201,7001201,'Old Rows Field','first'),
  (7001202,7001201,'Old Rows Field','second');
INSERT INTO patfielddef (PatFieldDefNum,FieldName,ItemOrder) VALUES
  (7001201,'Old Rows Field',900);
INSERT INTO benefit (BenefitNum,PlanNum,CovCatNum,BenefitType,Percent,CodeNum,SecDateTEntry,ToothRange) VALUES
  (7001201,7000001,0,1,80,7000001,@day - INTERVAL 60 DAY,''),
  (7001202,7000001,0,1,80,7000001,@day - INTERVAL 60 DAY,''),
  (7001203,7000001,0,1,50,7000001,@day - INTERVAL 60 DAY,'');
INSERT INTO perioexam (PerioExamNum,PatNum,ExamDate,ProvNum) VALUES
  (7001201,7001201,@day - INTERVAL 60 DAY,7000001);
INSERT INTO periomeasure (PerioMeasureNum,PerioExamNum,SequenceType,IntTooth,ToothValue,MBvalue,Bvalue,DBvalue,MLvalue,Lvalue,DLvalue) VALUES
  (7001201,7001201,5,3,1,-1,-1,-1,-1,-1,-1),
  (7001202,7001201,5,3,1,-1,-1,-1,-1,-1,-1);
INSERT INTO toothinitial (ToothInitialNum,PatNum,ToothNum,InitialType,DrawingSegment) VALUES
  (7001201,7001201,'3',0,''),
  (7001202,7001201,'3',0,'');
INSERT INTO treatplan (TreatPlanNum,PatNum,Heading,Note,Signature,TPStatus) VALUES
  (7001201,7001201,'Active Treatment Plan','','',1),
  (7001202,7001201,'Active Treatment Plan','','',1);
INSERT INTO treatplanattach (TreatPlanAttachNum,TreatPlanNum,ProcNum) VALUES
  (7001201,7001201,7001201),
  (7001202,7001201,7001201);
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,Note) VALUES
  (7001201,7000301,7001201,1,@day - INTERVAL 60 DAY,1,''),
  (7001202,7000301,7001201,1,@day - INTERVAL 60 DAY,1,'');
INSERT INTO schedule (ScheduleNum,SchedDate,StartTime,StopTime,SchedType,BlockoutType,Note,ClinicNum) VALUES
  (7001201,@day + INTERVAL 38 DAY,'12:00:00','13:00:00',2,7000017,'',7000001),
  (7001202,@day + INTERVAL 38 DAY,'12:00:00','13:00:00',2,7000017,'',7000001);
INSERT INTO scheduleop (ScheduleOpNum,ScheduleNum,OperatoryNum) VALUES
  (7001201,7001201,7000001),
  (7001202,7001202,7000001);
INSERT INTO computerpref (ComputerPrefNum,ComputerName,AtoZpath) VALUES
  (7001201,'OLDPC',''),
  (7001202,'OLDPC','');
INSERT INTO computer (ComputerNum,CompName,LastHeartBeat) VALUES
  (7001201,'OLDPC',@day - INTERVAL 900 DAY);
INSERT INTO usergroupattach (UserGroupAttachNum,UserNum,UserGroupNum) VALUES
  (7001201,7000001,7000001),
  (7001202,7000001,7000001);
INSERT INTO userclinic (UserClinicNum,UserNum,ClinicNum) VALUES
  (7001201,7000001,7000001),
  (7001202,7000001,7000001);
INSERT INTO employer (EmployerNum,EmpName) VALUES
  (7001201,'Old Rows Employer');
INSERT INTO carrier (CarrierNum,CarrierName,Phone,ElectID) VALUES
  (7001201,'Old Rows Insurance','2065550103','OLD01');
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,ClinicNum,CarrierName) VALUES
  (7001201,@day - INTERVAL 20 DAY,0.0,'1201',7000001,'Old Rows Insurance'),
  (7001202,@day - INTERVAL 20 DAY,0.0,'1201',7000001,'Old Rows Insurance');
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001204,'Oldrow12','SamePerson',0,'1990-01-01','104 Fictional Street','Ambervale','WA','98101','(206)555-0104',7001204,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02'),
  (7001205,'Oldrow12','SamePerson',1,'1990-01-01','105 Fictional Street','Ambervale','WA','98101','(206)555-0105',7001205,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO zipcode (ZipCodeNum,ZipCodeDigits,City,State) VALUES
  (7001201,'98101','Ambervale','WA'),
  (7001202,'98101','Ambervale','WA');
INSERT INTO alertsub (AlertSubNum,UserNum,ClinicNum,AlertCategoryNum) VALUES
  (7001201,7000001,0,1),
  (7001202,7000001,0,1);

/* 13. Texts with characters that need care: apostrophes, backslashes, lone line feeds and returns, tabs, symbols, blanks at the ends, markup
   Met by: every area that writes a text.
   The tables hold characters of up to three bytes (utf8mb3), so an emoji of four bytes cannot be in an older row: it was stored as question marks, as the last note here. */
INSERT INTO patient (PatNum,LName,FName,MiddleI,Preferred,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,Email,PriProv,BillingType,
  AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,ChartNumber,EmploymentNote,DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001301,'O\'Oldrow13',' Anne-Marie ','B.','\'Annie\'',1,'1980-05-02','12 Fictional\'s Way #4','Ambervale ','WA','98101','(206)555-0101',7001301,' oldrow13@example.com ',7000001,7000010,'Line one\nline two\n','Line one\rline two','It\'s "quoted" & 100% <b>not bold</b> \\ C:\\path_1 ; -- # {0} [note]','  blanks at both ends  ',' A 1 ','☺ ♥ éüñ 中文','2015-03-02',7000001,'','2015-03-02'),
  (7001302,'Oldrow13-Müller','Élodie','','',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7001302,'',7000001,7000010,'','','????','','','','2015-03-02',7000001,'','2015-03-02'),
  (7001303,'Oldrow13','','','',1,'1980-05-04','','','','','(206)555-0103',7001303,'',7000001,7000010,'','','','','','','2015-03-02',7000001,'','2015-03-02'),
  (7001304,'YYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYYY','XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX','','',0,'1980-05-05','104 Fictional Street','Ambervale','WA','98101','(206)555-0104',7001304,'',7000001,7000010,'','','','','','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patientnote (PatNum,FamFinancial,ApptPhone,Medical,Service,MedicalComp,Treatment) VALUES
  (7001301,'Mixed\r\nline\nends\r','','First\n\n\n\nlast','a\t\t\tb','','It\'s "quoted" & 100% <b>not bold</b> \\ C:\\path_1 ; -- # {0} [note]');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7001301,7001301,1,'/XXXX/',7000014,7000001,'Bring X-ray\'s\nand the card',7000001,@day + INTERVAL 30 DAY + INTERVAL 540 MINUTE,'Fill, \'MO\'',7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,ClaimNote,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,
  CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,BillingNote,SecDateEntry,DateComplete) VALUES
  (7001301,7001301,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,'Patient\'s request',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,' x ',@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,Signature,Signature2) VALUES
  (7001301,7001301,7001301,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7000001,'Tooth #14\nanesthetic: 1.7 ml\n\nPt\'s fine.  ','','');
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,UserNum) VALUES
  (7001301,7001301,@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,7000018,'It\'s "quoted" & 100% <b>not bold</b> \\ C:\\path_1 ; -- # {0} [note]\nsecond line',3,1,7000001),
  (7001302,7001301,@day - INTERVAL 29 DAY + INTERVAL 540 MINUTE,7000018,'',3,1,7000001),
  (7001303,7001301,@day - INTERVAL 28 DAY + INTERVAL 540 MINUTE,7000018,'WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW',3,1,7000001),
  (7001304,7001301,@day - INTERVAL 27 DAY + INTERVAL 540 MINUTE,7000018,'Controlcharacter',3,1,7000001);
INSERT INTO task (TaskNum,TaskListNum,KeyNum,Descript,ObjectType,DateTimeEntry,UserNum,DateTimeOriginal) VALUES
  (7001301,7000001,7001301,'Call Mr. O\'Oldrow13\nIt\'s "quoted" & 100% <b>not bold</b> \\ C:\\path_1 ; -- # {0} [note]',1,@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,7000001,@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE);
INSERT INTO carrier (CarrierNum,CarrierName,Address,Phone,ElectID) VALUES
  (7001301,'Old Rows\' Mutual & Co. ','','206.555.0107 x2',' OLD13');
INSERT INTO insplan (PlanNum,GroupName,GroupNum,PlanNote,CarrierNum) VALUES
  (7001301,'Local #13\'s plan',' 00013 ','a\nb',7001301);
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID,BenefitNotes,SubscNote) VALUES
  (7001301,7001301,7001301,'ID 13\'s','It\'s "quoted" & 100% <b>not bold</b> \\ C:\\path_1 ; -- # {0} [note]','é');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,PatID,InsSubNum) VALUES
  (7001301,7001301,1,' 1',7001301);
INSERT INTO claim (ClaimNum,PatNum,DateService,ClaimStatus,PlanNum,ProvTreat,ClaimFee,ClaimNote,ClaimType,ProvBill,ClinicNum,AttachedFlags,
  AttachmentID,InsSubNum,Narrative) VALUES
  (7001301,7001301,@day - INTERVAL 60 DAY,'W',7001301,7000001,100.0,'Tooth #14\'s decay\nsee x-ray ☺','P',7000001,7000001,'','',7001301,'It\'s "quoted" & 100% <b>not bold</b> \\ C:\\path_1 ; -- # {0} [note]');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,Remarks,PlanNum,DateCP,CodeSent,AllowedOverride,
  BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,EstimateNote,WriteOffEst,WriteOffEstOverride,
  ClinicNum,InsSubNum,SecDateEntry) VALUES
  (7001301,7001301,7001301,7001301,7000001,100.0,80.0,0,'\'',7001301,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,'It\'s "quoted" & 100% <b>not bold</b> \\ C:\\path_1 ; -- # {0} [note]',-1.0,-1.0,7000001,7001301,@day - INTERVAL 60 DAY);
INSERT INTO emailmessage (EmailMessageNum,PatNum,ToAddress,FromAddress,Subject,BodyText,MsgDateTime,SentOrReceived,RawEmailIn) VALUES
  (7001301,7001301,'a@example.com, b@example.com;c@example.com','"Office" <office@example.com>','It\'s "quoted" & 100% <b>not bold</b> \\ C:\\path_1 ; -- # {0} [note]','<html>&nbsp;[[img:x.jpg]]</html>',@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,1,'');
INSERT INTO procedurecode (CodeNum,ProcCode,Descript,ProcCat,DefaultNote,SubstitutionCode) VALUES
  (7001301,'OR13\'','Old rows code with an apostrophe',7000013,'','');
INSERT INTO sheet (SheetNum,SheetType,PatNum,DateTimeSheet,FontSize,FontName,Width,Height,InternalNote,Description) VALUES
  (7001301,9,7001301,@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,9.0,'Arial',850,1100,'','Patient\'s form');
INSERT INTO sheetfield (SheetFieldNum,SheetNum,FieldType,FieldName,FieldValue,FontSize,FontName,XPos,YPos,Width,Height,ReportableName) VALUES
  (7001301,7001301,1,'misc','Line\nwith | pipe, comma; and "quotes"',9.0,'Arial',50,50,300,40,'');
INSERT INTO pharmacy (PharmacyNum,PharmID,StoreName,Phone,Fax,Address,Address2,City,State,Zip,Note) VALUES
  (7001301,'','Old Rows\' Pharmacy','(206) 555-0108','1-206-555-0109','','','','','','');

/* 14. Amounts with more than two decimals, splits that do not add up, write-offs above the fee
   Met by: Ledger, Claims. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,EstBalance,PriProv,BillingType,AddrNote,
  FamFinUrgNote,Bal_0_30,BalTotal,DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001401,'Oldrow14','Amounts',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001401,33.333333333333336,7000001,7000010,'','',0.1,0.30000000000000004,'2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum,SecDateTEntry) VALUES
  (7001401,7001401,1,0,7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,Discount,SecDateEntry,DateComplete,TaxAmt) VALUES
  (7001401,7001401,@day - INTERVAL 60 DAY,33.333333333333336,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,0),
  (7001402,7001401,@day - INTERVAL 60 DAY,0.1,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,0),
  (7001403,7001401,@day - INTERVAL 60 DAY,-25.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,0),
  (7001404,7001401,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',3,@day - INTERVAL 60 DAY,12.345,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,0.005),
  (7001405,7001401,@day - INTERVAL 60 DAY,0.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,0);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7001401,7000012,@day - INTERVAL 30 DAY,100.0,'101',7001401,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,ProcNum,DateEntry,ClinicNum) VALUES
  (7001401,33.33,7001401,@day - INTERVAL 30 DAY,7001401,7000001,@day - INTERVAL 30 DAY,7001401,@day - INTERVAL 30 DAY,7000001),
  (7001402,33.33,7001401,@day - INTERVAL 30 DAY,7001401,7000001,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,7000001),
  (7001403,33.33,7001401,@day - INTERVAL 30 DAY,7001401,7000001,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,7000001);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7001402,7000012,@day - INTERVAL 30 DAY,50.005,'102',7001401,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7001404,50.0,7001401,@day - INTERVAL 30 DAY,7001402,7000001,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7001403,7000012,@day - INTERVAL 30 DAY,0.0,'103',7001401,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,UnearnedType,ClinicNum) VALUES
  (7001405,-20.0,7001401,@day - INTERVAL 30 DAY,7001403,7000001,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,0,7000001),
  (7001406,20.0,7001401,@day - INTERVAL 30 DAY,7001403,7000001,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000016,7000001);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7001404,7000012,@day - INTERVAL 30 DAY,60.0,'104',7001401,7000001,@day - INTERVAL 30 DAY),
  (7001405,7000012,@day - INTERVAL 30 DAY,-15.0,'105',7001401,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7001407,-15.0,7001401,@day - INTERVAL 30 DAY,7001405,7000001,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7001406,7000012,@day - INTERVAL 30 DAY,10.0,'106',7001401,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7001408,25.0,7001401,@day - INTERVAL 30 DAY,7001406,7000001,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001);
-- Payment 7001404 has no split; the splits of 7001401 are one cent short, those of 7001406 more than the payment.
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,ProcNum,DateEntry,ClinicNum) VALUES
  (7001401,@day - INTERVAL 40 DAY,-0.004,7001401,7000011,7000001,'',@day - INTERVAL 60 DAY,7001401,@day - INTERVAL 40 DAY,7000001),
  (7001402,@day - INTERVAL 40 DAY,12.0,7001401,7000011,7000001,'A plus amount of a minus type',@day - INTERVAL 60 DAY,0,@day - INTERVAL 40 DAY,7000001),
  (7001403,@day - INTERVAL 40 DAY,0.0,7001401,7000039,7000001,'',@day - INTERVAL 60 DAY,0,@day - INTERVAL 40 DAY,7000001);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,InsPayAmt,DedApplied,ClaimNote,
  ClaimType,ProvBill,PatRelat,WriteOff,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001401,7001401,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,133.33333,106.6666,80.005,-5.0,'','P',7000001,0,175.0,7000001,'','',7000001,'7001401/7001401',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,DedApplied,Status,InsPayAmt,ClaimPaymentNum,PlanNum,DateCP,
  WriteOff,CodeSent,AllowedOverride,BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,
  WriteOffEstOverride,ClinicNum,InsSubNum,SecDateEntry) VALUES
  (7001401,7001404,7001401,7001401,7000001,100.0,80.0,0,1,80.005,7001401,7000001,@day - INTERVAL 20 DAY,120.0,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7001402,7001401,7001401,7001401,7000001,33.333333333333336,80.0,0,1,0.0,7001401,7000001,@day - INTERVAL 20 DAY,-10.0,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7001403,7001402,7001401,7001401,7000001,0.1,80.0,250.0,1,99.0,7001401,7000001,@day - INTERVAL 20 DAY,0.0,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,ClinicNum,CarrierName,DateIssued,PayType) VALUES
  (7001401,@day - INTERVAL 20 DAY,175.0,'1401',7000001,'Old Rows Insurance',@day - INTERVAL 25 DAY,7000022);
INSERT INTO deposit (DepositNum,DateDeposit,BankAccountInfo,Amount) VALUES
  (7001401,@day - INTERVAL 15 DAY,'Old Rows Bank',999.99);
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,ClinicNum,DepositNum,CarrierName) VALUES
  (7001402,@day - INTERVAL 20 DAY,10.0,'1402',7000001,7001401,'Old Rows Insurance');
INSERT INTO deposit (DepositNum,DateDeposit,BankAccountInfo,Amount) VALUES
  (7001402,@day - INTERVAL 15 DAY,'',0.0);

/* 15. Splits that point nowhere, at themselves or at what does not fit
   Met by: Ledger. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001501,'Oldrow15','Splits',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001501,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001501,7001501,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001502,7001501,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry,DepositNum) VALUES
  (7001501,7999999,@day - INTERVAL 30 DAY,70.0,'101',7001501,7000001,@day - INTERVAL 30 DAY,7999999);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,PayPlanNum,DatePay,ProcNum,DateEntry,UnearnedType,ClinicNum,FSplitNum,AdjNum,
  PayPlanChargeNum) VALUES
  (7001501,10.0,7001501,@day - INTERVAL 30 DAY,7001501,7000001,0,@day - INTERVAL 30 DAY,7999999,@day - INTERVAL 30 DAY,0,7000001,0,0,0),
  (7001502,10.0,7001501,@day - INTERVAL 30 DAY,7001501,7000001,0,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,0,7000001,7001502,0,0),
  (7001503,10.0,7001501,@day - INTERVAL 30 DAY,7001501,7000001,7999999,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,0,7000001,0,0,0),
  (7001504,10.0,7001501,@day - INTERVAL 30 DAY,7001501,7000001,0,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,0,7000001,0,7999999,7999999),
  (7001505,10.0,7001501,@day - INTERVAL 30 DAY,7001501,7000001,0,@day - INTERVAL 30 DAY,7001501,@day - INTERVAL 30 DAY,7000016,7000001,0,0,0),
  (7001506,10.0,7001501,@day - INTERVAL 30 DAY,7001501,7000001,0,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,7999999,7000001,7999999,0,0),
  (7001507,10.0,7001501,@day - INTERVAL 30 DAY,7001501,7000001,0,@day - INTERVAL 30 DAY,7001502,@day - INTERVAL 30 DAY,0,7000001,0,0,0),
  (7001508,10.0,7001501,@day - INTERVAL 30 DAY,7999999,7000001,0,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,0,7000001,0,0,0),
  (7001509,5.0,7001501,@day - INTERVAL 30 DAY,0,7000001,0,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,0,7000001,0,0,0);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7001502,7000012,@day - INTERVAL 30 DAY,20.0,'102',7999999,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7001510,20.0,7999999,@day - INTERVAL 30 DAY,7001502,7000001,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001),
  (7001511,0.0,7001501,@day - INTERVAL 30 DAY,7001502,7999999,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,-1);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PayNote,PatNum,ClinicNum,DateEntry) VALUES
  (7001503,0,@day - INTERVAL 30 DAY,0.0,'103','An income transfer that does not come to zero',7001501,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,ProcNum,DateEntry,UnearnedType,ClinicNum) VALUES
  (7001512,-30.0,7001501,@day - INTERVAL 30 DAY,7001503,7000001,@day - INTERVAL 30 DAY,7001501,@day - INTERVAL 30 DAY,0,7000001),
  (7001513,25.0,7001501,@day - INTERVAL 30 DAY,7001503,7000001,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,0,7000001);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,PayNote,PatNum,ClinicNum,DateEntry) VALUES
  (7001504,7000012,@day + INTERVAL 400 DAY,5.0,'A date in the future',7001501,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,DateEntry,ClinicNum) VALUES
  (7001514,5.0,7001501,@day + INTERVAL 400 DAY,7001504,7000001,@day + INTERVAL 400 DAY,@day + INTERVAL 400 DAY,7000001);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,PayNote,PatNum,ClinicNum,DateEntry) VALUES
  (7001505,7000012,@day - INTERVAL 30 DAY,15.0,'Unearned of a type that the account does not show',7001501,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,ProcNum,DateEntry,UnearnedType,ClinicNum) VALUES
  (7001515,10.0,7001501,@day - INTERVAL 30 DAY,7001505,7000001,@day - INTERVAL 30 DAY,7001502,@day - INTERVAL 30 DAY,7000023,7000001),
  (7001516,5.0,7001501,@day - INTERVAL 30 DAY,7001505,0,@day - INTERVAL 30 DAY,0,@day - INTERVAL 30 DAY,7000023,7000002);
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,ProcNum,DateEntry,ClinicNum,StatementNum) VALUES
  (7001501,@day - INTERVAL 40 DAY,-5.0,7001501,7999999,7999999,'',@day - INTERVAL 60 DAY,7999999,@day - INTERVAL 40 DAY,-1,7999999),
  (7001502,@day - INTERVAL 40 DAY,-5.0,7999999,7000011,0,'',@day - INTERVAL 60 DAY,0,@day - INTERVAL 40 DAY,0,0);
INSERT INTO creditcard (CreditCardNum,PatNum,Address,Zip,XChargeToken,CCNumberMasked,CCExpiration,ChargeAmt,DateStart,PayPlanNum,Procedures) VALUES
  (7001501,7001501,'','','','XXXXXXXXXXXX1234','2019-01-31',25.0,'2017-01-01',7999999,'OR010,GONE');
INSERT INTO repeatcharge (RepeatChargeNum,PatNum,ProcCode,ChargeAmt,DateStart,Note,IsEnabled) VALUES
  (7001501,7001501,'GONE1',9.99,'2017-01-31','',1);
INSERT INTO installmentplan (InstallmentPlanNum,PatNum,DateAgreement,MonthlyPayment,APR,Note) VALUES
  (7001501,7001501,'2010-01-01',50.0,18.0,'From before the payment plans');
INSERT INTO statement (StatementNum,PatNum,DateSent,DateRangeFrom,DateRangeTo,Note,NoteBold,IsSent,DocNum,SuperFamily) VALUES
  (7001501,7001501,@day - INTERVAL 40 DAY,'0001-01-01','2200-01-01','','',1,7999999,0),
  (7001502,7999999,@day - INTERVAL 40 DAY,'0001-01-01','0001-01-01','','',0,0,7999999);

/* 16. Claims in every state and of every type; claims whose rows say something else than the claim
   Met by: Claims, Ledger. */
-- States U, H, W, P, S, R of a primary claim, then the other types: secondary, predetermination, other, capitation.
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,ClinicNum,CarrierName,DateIssued,IsPartial,PayType) VALUES
  (7001601,@day - INTERVAL 20 DAY,80.0,'1601',7000001,'Old Rows Insurance',@day - INTERVAL 22 DAY,0,7000022),
  (7001602,@day - INTERVAL 20 DAY,0.0,'1602',7000001,'Old Rows Insurance','0001-01-01',1,7000022);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001601,'Oldrow16','Unsent',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001601,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001601,7001601,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001601,7001601,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001601,7001601,@day - INTERVAL 60 DAY,'0001-01-01','U','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001601/7001601',@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001601,7001601,7001601,7001601,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001602,'Oldrow16','Held',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7001602,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001602,7001602,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001602,7001602,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001602,7001602,@day - INTERVAL 60 DAY,'0001-01-01','H','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001602/7001602',@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001602,7001602,7001602,7001602,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001603,'Oldrow16','Waiting',1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7001603,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001603,7001603,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001603,7001603,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001603,7001603,@day - INTERVAL 60 DAY,'0001-01-01','W','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001603/7001603',@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001603,7001603,7001603,7001603,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001604,'Oldrow16','ProbablySent',0,'1980-05-05','104 Fictional Street','Ambervale','WA','98101','(206)555-0104',7001604,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001604,7001604,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001604,7001604,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001604,7001604,@day - INTERVAL 60 DAY,'0001-01-01','P','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001604/7001604',@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001604,7001604,7001604,7001604,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001605,'Oldrow16','Sent',1,'1980-05-06','105 Fictional Street','Ambervale','WA','98101','(206)555-0105',7001605,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001605,7001605,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001605,7001605,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001605,7001605,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001605/7001605',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001605,7001605,7001605,7001605,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001606,'Oldrow16','Received',0,'1980-05-07','106 Fictional Street','Ambervale','WA','98101','(206)555-0106',7001606,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001606,7001606,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001606,7001606,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,InsPayAmt,ClaimNote,ClaimType,
  ProvBill,PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001606,7001606,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001606/7001606',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,ClaimPaymentNum,PlanNum,DateCP,CodeSent,
  AllowedOverride,BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,
  WriteOffEstOverride,ClinicNum,InsSubNum,SecDateEntry) VALUES
  (7001606,7001606,7001606,7001606,7000001,100.0,80.0,1,80.0,7001601,7000001,@day - INTERVAL 20 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001607,'Oldrow16','Secondary',1,'1980-05-08','107 Fictional Street','Ambervale','WA','98101','(206)555-0107',7001607,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001607,7001607,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001607,7001607,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001607,7001607,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','S',7000001,0,7000001,'','',7000001,'7001607/7001607',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001607,7001607,7001607,7001607,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001608,'Oldrow16','Predetermination',0,'1980-05-09','108 Fictional Street','Ambervale','WA','98101','(206)555-0108',7001608,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001608,7001608,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001608,7001608,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,PreAuthString,ClaimNote,
  ClaimType,ProvBill,PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001608,7001608,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'PA16','','PreAuth',7000001,0,7000001,'','',7000001,'7001608/7001608',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001608,7001608,7001608,7001608,7000001,100.0,80.0,2,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001609,'Oldrow16','PredeterminationReceived',1,'1980-05-10','109 Fictional Street','Ambervale','WA','98101','(206)555-0109',7001609,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001609,7001609,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001609,7001609,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001609,7001609,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,'','PreAuth',7000001,0,7000001,'','',7000001,'7001609/7001609',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,PlanNum,DateCP,CodeSent,AllowedOverride,
  BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,
  InsSubNum,SecDateEntry) VALUES
  (7001609,7001609,7001609,7001609,7000001,100.0,70.0,2,0.0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001610,'Oldrow16','Other',0,'1980-05-11','110 Fictional Street','Ambervale','WA','98101','(206)555-0110',7001610,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001610,7001610,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001610,7001610,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001610,7001610,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','Other',7000001,0,7000001,'','',7000001,'7001610/7001610',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001610,7001610,7001610,7001610,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001611,'Oldrow16','Capitation',1,'1980-05-12','111 Fictional Street','Ambervale','WA','98101','(206)555-0111',7001611,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001611,7001611,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001611,7001611,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001611,7001611,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,'','Cap',7000001,0,7000001,'','',7000001,'7001611/7001611',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,WriteOff,CodeSent,AllowedOverride,
  BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,
  InsSubNum,SecDateEntry) VALUES
  (7001611,7001611,7001611,7001611,7000001,100.0,80.0,5,7000001,@day - INTERVAL 60 DAY,100.0,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001612,'Oldrow16','Supplemental',0,'1980-05-13','112 Fictional Street','Ambervale','WA','98101','(206)555-0112',7001612,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001612,7001612,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001612,7001612,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,InsPayAmt,ClaimNote,ClaimType,
  ProvBill,PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001612,7001612,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,75.0,'','P',7000001,0,7000001,'','',7000001,'7001612/7001612',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,PlanNum,DateCP,CodeSent,AllowedOverride,
  BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,
  InsSubNum,SecDateEntry,DateSuppReceived) VALUES
  (7001612,7001612,7001612,7001612,7000001,100.0,80.0,1,50.0,7000001,@day - INTERVAL 20 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7001650,7001612,7001612,7001612,7000001,100.0,0.0,4,25.0,7000001,@day - INTERVAL 10 DAY,'OR020',-1.0,0.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY,@day - INTERVAL 10 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001620,'Oldrow16','SentRowsReceived',0,'1980-05-21','120 Fictional Street','Ambervale','WA','98101','(206)555-0120',7001620,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001620,7001620,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001620,7001620,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001620,7001620,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001620/7001620',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,PlanNum,DateCP,CodeSent,AllowedOverride,
  BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,
  InsSubNum,SecDateEntry) VALUES
  (7001620,7001620,7001620,7001620,7000001,100.0,80.0,1,80.0,7000001,@day - INTERVAL 20 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001621,'Oldrow16','ReceivedRowsNot',1,'1980-05-22','121 Fictional Street','Ambervale','WA','98101','(206)555-0121',7001621,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001621,7001621,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001621,7001621,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001621,7001621,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001621/7001621',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001621,7001621,7001621,7001621,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001622,'Oldrow16','ReceivedNoDate',0,'1980-05-23','122 Fictional Street','Ambervale','WA','98101','(206)555-0122',7001622,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001622,7001622,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001622,7001622,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001622,7001622,@day - INTERVAL 60 DAY,'0001-01-01','R','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001622/7001622',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001622,7001622,7001622,7001622,7000001,100.0,80.0,1,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001623,'Oldrow16','TotalPayment',1,'1980-05-24','123 Fictional Street','Ambervale','WA','98101','(206)555-0123',7001623,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001623,7001623,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001623,7001623,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001623,7001623,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001623/7001623',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,PlanNum,DateCP,CodeSent,AllowedOverride,
  BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,
  InsSubNum,SecDateEntry) VALUES
  (7001623,7001623,7001623,7001623,7000001,100.0,80.0,1,0.0,7000001,@day - INTERVAL 20 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7001651,0,7001623,7001623,7000001,0.0,0.0,1,44.0,7000001,'0001-01-01','',-1.0,0.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,0.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001624,'Oldrow16','EstimateOnClaim',0,'1980-05-25','124 Fictional Street','Ambervale','WA','98101','(206)555-0124',7001624,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001624,7001624,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001624,7001624,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001624,7001624,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001624/7001624',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001624,7001624,7001624,7001624,7000001,100.0,80.0,6,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001625,'Oldrow16','CapComplete',1,'1980-05-26','125 Fictional Street','Ambervale','WA','98101','(206)555-0125',7001625,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001625,7001625,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001625,7001625,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001625,7001625,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001625/7001625',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001625,7001625,7001625,7001625,7000001,100.0,80.0,7,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001626,'Oldrow16','CapEstimate',0,'1980-05-27','126 Fictional Street','Ambervale','WA','98101','(206)555-0126',7001626,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001626,7001626,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001626,7001626,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001626,7001626,@day - INTERVAL 60 DAY,'0001-01-01','W','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001626/7001626',@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001626,7001626,7001626,7001626,7000001,100.0,80.0,8,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001627,'Oldrow16','InsHist',1,'1980-05-28','127 Fictional Street','Ambervale','WA','98101','(206)555-0127',7001627,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001627,7001627,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001627,7001627,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001627,7001627,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001627/7001627',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001627,7001627,7001627,7001627,7000001,100.0,80.0,9,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001628,'Oldrow16','TreatmentPlannedOnClaim',0,'1980-05-01','128 Fictional Street','Ambervale','WA','98101','(206)555-0128',7001628,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001628,7001628,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001628,7001628,@day - INTERVAL 60 DAY,100.0,'MO','14',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001628,7001628,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001628/7001628',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001628,7001628,7001628,7001628,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001629,'Oldrow16','ClaimWithoutRows',1,'1980-05-02','129 Fictional Street','Ambervale','WA','98101','(206)555-0129',7001629,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001629,7001629,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001629/7001629',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001630,'Oldrow16','EmptyState',0,'1980-05-03','130 Fictional Street','Ambervale','WA','98101','(206)555-0130',7001630,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001630,7001630,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001630/7001630',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY),
  (7001631,7001630,'0001-01-01',@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,0.0,80.0,'','',7000001,0,7000001,'','',7000001,'7001630/7001631',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001632,'Oldrow16','OtherPatientsRow',0,'1980-05-05','132 Fictional Street','Ambervale','WA','98101','(206)555-0132',7001632,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001632,7001632,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001632,7001632,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001632,7001632,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001632/7001632',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001632,7001632,7001632,7001632,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7001652,7001632,7001632,7001605,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001633,'Oldrow16','PartialPayment',1,'1980-05-06','133 Fictional Street','Ambervale','WA','98101','(206)555-0133',7001633,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001633,7001633,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001633,7001633,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001633,7001633,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001633/7001633',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,ClaimPaymentNum,PlanNum,DateCP,CodeSent,
  AllowedOverride,BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,
  WriteOffEstOverride,ClinicNum,InsSubNum,SecDateEntry) VALUES
  (7001633,7001633,7001633,7001633,7000001,100.0,80.0,1,10.0,7001602,7000001,@day - INTERVAL 20 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001634,'Oldrow16','NoBill',0,'1980-05-07','134 Fictional Street','Ambervale','WA','98101','(206)555-0134',7001634,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001634,7001634,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001634,7001634,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001634,7001634,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001634/7001634',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,NoBillIns,
  BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,
  InsSubNum,SecDateEntry) VALUES
  (7001634,7001634,7001634,7001634,7000001,100.0,80.0,6,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,1,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001635,'Oldrow16','Resent',1,'1980-05-08','135 Fictional Street','Ambervale','WA','98101','(206)555-0135',7001635,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7001635,7001635,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001635,7001635,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,IsProsthesis,PriorDate,
  ClaimNote,ClaimType,ProvBill,RefNumString,AccidentRelated,AccidentDate,AccidentST,IsOrtho,OrthoRemainM,OrthoDate,PatRelat,ClinicNum,AttachedFlags,
  AttachmentID,InsSubNum,DateResent,CorrectionType,ClaimIdentifier,OrigRefNum,SecDateEntry,DateSentOrig) VALUES
  (7001635,7001635,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'S','0001-01-01',7000001,7000001,100.0,80.0,'R','2005-05-05','','P',7000001,'R16','A','2015-06-01','WA',1,12,'2015-01-01',0,7000001,'','',7000001,@day - INTERVAL 10 DAY,1,'7001635/7001635','REF16',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7001635,7001635,7001635,7001635,7000001,100.0,80.0,0,7000001,@day - INTERVAL 60 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);
INSERT INTO etrans (EtransNum,DateTimeTrans,ClearingHouseNum,Etype,ClaimNum,CarrierNum,PatNum,AckCode,Note,EtransMessageTextNum,AckEtransNum) VALUES
  (7001601,@day - INTERVAL 59 DAY + INTERVAL 540 MINUTE,7999999,0,7001605,7000001,7001605,'','Sent',7999999,7999999),
  (7001602,@day - INTERVAL 59 DAY + INTERVAL 540 MINUTE,0,1,7999999,7999999,7999999,'','',0,0);
INSERT INTO etrans835attach (Etrans835AttachNum,EtransNum,ClaimNum,ClpSegmentIndex,DateTimeEntry) VALUES
  (7001601,7999999,7999999,3,@day - INTERVAL 20 DAY);
INSERT INTO etransmessagetext (EtransMessageTextNum,MessageText) VALUES
  (7001601,'');
INSERT INTO claimcondcodelog (ClaimCondCodeLogNum,ClaimNum,Code0,Code1,Code2,Code3,Code4,Code5,Code6,Code7,Code8,Code9,Code10) VALUES
  (7001601,7001605,'AA','','','','','','','','','','');
INSERT INTO claimvalcodelog (ClaimValCodeLogNum,ClaimNum,ClaimField,ValCode,ValAmount) VALUES
  (7001601,7001605,'FL39A','01',100.005);

/* 17. Payment plans: static, dynamic, closed, of insurance; charges and guarantors that point nowhere
   Met by: Ledger. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001701,'Oldrow17','PaymentPlans',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001701,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02'),
  (7001702,'Oldrow17','PlanGuarantor',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7001702,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001701,7001701,@day - INTERVAL 60 DAY,300.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum,SecDateTEntry) VALUES
  (7001701,7001701,1,0,7000001,@day - INTERVAL 60 DAY);
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,APR,Note,PlanNum,CompletedAmt,InsSubNum,NumberOfPayments,PayAmt,IsClosed,PlanCategory,
  IsDynamic,ChargeFrequency,DatePayPlanStart,IsLocked) VALUES
  (7001701,7001701,7001702,@day - INTERVAL 90 DAY,18.25,'Static, with interest',0,300.0,0,3,100.0,0,0,0,0,'0001-01-01',0),
  (7001702,7001701,7999999,@day - INTERVAL 90 DAY,0,'',0,300.0,0,3,100.0,0,7999999,0,0,'0001-01-01',0),
  (7001703,7001701,7001702,@day - INTERVAL 90 DAY,0,'',0,300.0,0,3,100.0,1,0,0,0,'0001-01-01',0),
  (7001704,7001701,7001702,@day - INTERVAL 90 DAY,0,'',0,300.0,0,0,33.335,0,0,1,3,@day - INTERVAL 90 DAY,1),
  (7001705,7001701,7001702,@day - INTERVAL 90 DAY,0,'',7000001,300.0,7000001,3,100.0,0,0,0,0,'0001-01-01',0),
  (7001706,7999999,7999999,'0000-00-00',0,'',0,0,0,0,0,0,0,0,0,'0001-01-01',0);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Interest,Note,ProvNum,ClinicNum,ChargeType,ProcNum,
  SecDateTEntry,FKey,LinkType,IsDownPayment) VALUES
  (7001701,7001701,7001702,7001701,@day - INTERVAL 90 DAY,98.0,4.5625,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,0,0,0),
  (7001702,7001701,7001702,7001701,@day - INTERVAL 60 DAY,99.0,3.0625,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,0,0,0),
  (7001703,7001701,7001702,7001701,@day - INTERVAL 30 DAY,100.0,1.5625,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,0,0,0),
  (7001704,7001701,7001702,7001701,@day - INTERVAL 90 DAY,300.0,0,'',7000001,7000001,1,7001701,@day - INTERVAL 90 DAY,0,0,0),
  (7001705,7001701,7001702,7001701,@day + INTERVAL 10 DAY,50.0,0,'',0,7000001,0,0,@day - INTERVAL 90 DAY,0,0,0),
  (7001706,7999999,7001702,7001701,@day - INTERVAL 30 DAY,10.0,0,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,0,0,0),
  (7001707,7001702,7999999,7001701,@day - INTERVAL 30 DAY,10.0,0,'',7999999,7999999,0,0,@day - INTERVAL 90 DAY,0,0,0),
  (7001708,7001703,7001702,7001701,@day - INTERVAL 30 DAY,10.0,0,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,0,0,0),
  (7001709,7001703,7001702,7001701,@day - INTERVAL 30 DAY,-10.0,0,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,0,0,0),
  (7001710,7001704,7001702,7001701,@day - INTERVAL 60 DAY,33.335,0,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,7999999,2,0),
  (7001711,7001704,7001702,7001701,@day - INTERVAL 30 DAY,0.0,0,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,0,0,1),
  (7001712,7001705,7001701,7001701,@day - INTERVAL 30 DAY,100.0,0,'',7000001,7000001,0,0,@day - INTERVAL 90 DAY,0,0,0);
INSERT INTO payplanlink (PayPlanLinkNum,PayPlanNum,LinkType,FKey,AmountOverride,SecDateTEntry) VALUES
  (7001701,7001704,2,7999999,0,@day - INTERVAL 90 DAY),
  (7001702,7001704,0,0,0,@day - INTERVAL 90 DAY),
  (7001703,7999999,2,7001701,20.005,@day - INTERVAL 90 DAY);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7001701,7000012,@day - INTERVAL 30 DAY,150.0,'101',7001702,7000001,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,PayPlanNum,DatePay,DateEntry,ClinicNum,PayPlanChargeNum,
  PayPlanDebitType) VALUES
  (7001701,100.0,7001701,@day - INTERVAL 30 DAY,7001701,7000001,7001701,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001,7001701,0),
  (7001702,25.0,7001701,@day - INTERVAL 30 DAY,7001701,7000001,7001705,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001,0,0),
  (7001703,25.0,7001702,@day - INTERVAL 30 DAY,7001701,7000001,7001704,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001,0,2);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,
  PatRelat,ClinicNum,AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7001701,7001701,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,'','P',7000001,0,7000001,'','',7000001,'7001701/7001701',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,PlanNum,DateCP,CodeSent,AllowedOverride,
  BaseEst,ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,
  InsSubNum,PayPlanNum,SecDateEntry) VALUES
  (7001701,7001701,7001701,7001701,7000001,100.0,80.0,1,80.0,7000001,@day - INTERVAL 20 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,7001705,@day - INTERVAL 60 DAY),
  (7001702,7001701,7001701,7001701,7000001,100.0,80.0,1,0.0,7000001,@day - INTERVAL 20 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,7001701,@day - INTERVAL 60 DAY);

/* 18. Treatment plans: rows without a plan, plans without rows, two active ones, procedures in no plan
   Met by: Treatment plans. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001801,'Oldrow18','TreatmentPlans',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001801,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum,SecDateTEntry) VALUES
  (7001801,7001801,1,0,7000001,@day - INTERVAL 60 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,Priority,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,
  CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001801,7001801,@day - INTERVAL 60 DAY,100.0,'MO','14',7000020,1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7001802,7001801,@day - INTERVAL 60 DAY,100.0,'','3',0,1,7000001,@day - INTERVAL 60 DAY,7000001,7000003,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7001803,7001801,@day - INTERVAL 60 DAY,100.0,'','19',0,2,7000001,@day - INTERVAL 60 DAY,7000001,7000003,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001804,7001801,@day - INTERVAL 60 DAY,100.0,'','',0,8,7000001,@day - INTERVAL 60 DAY,7000001,7000001,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO treatplan (TreatPlanNum,PatNum,DateTP,Heading,Note,Signature,ResponsParty,DocNum,TPStatus,UserNumPresenter) VALUES
  (7001801,7001801,'0001-01-01','Active Treatment Plan','','',0,0,1,0),
  (7001802,7001801,'0001-01-01','Second active one','','',0,0,1,0),
  (7001803,7001801,'0001-01-01','Inactive, empty','','',0,0,2,0),
  (7001804,7001801,@day - INTERVAL 200 DAY,'Saved, without rows','','',7999999,7999999,0,7999999),
  (7001805,7999999,@day - INTERVAL 200 DAY,'Of nobody','','',0,0,0,0),
  (7001806,7001801,@day - INTERVAL 200 DAY,'Saved','Good for 90 days','',0,0,0,0);
INSERT INTO treatplanattach (TreatPlanAttachNum,TreatPlanNum,ProcNum,Priority) VALUES
  (7001801,7001801,7001801,7000020),
  (7001802,7001802,7001801,7999999),
  (7001803,7001801,7001803,0),
  (7001804,7001801,7999999,0),
  (7001805,7999999,7001801,0),
  (7001806,7001806,7001801,0);
-- Procedure 7001802 is planned and in no plan.
INSERT INTO proctp (ProcTPNum,TreatPlanNum,PatNum,ProcNumOrig,ItemOrder,Priority,ToothNumTP,ProcCode,Descript,FeeAmt,PriInsAmt,PatAmt,Discount,
  Prognosis,DateTP) VALUES
  (7001801,7999999,7001801,7001802,0,0,'','OR030','Old rows crown',300.0,240.0,60.0,0,'',@day - INTERVAL 200 DAY),
  (7001802,0,7001801,7001802,0,0,'','OR030','Old rows crown',300.0,240.0,60.0,0,'',@day - INTERVAL 200 DAY),
  (7001803,7001806,7001801,7999999,0,7999999,'3','OR030','Old rows crown',300.0,240.0,60.0,0.005,'Gone',@day - INTERVAL 200 DAY),
  (7001804,7001806,7999999,7001802,0,0,'','GONE1','',-1.0,0,-1.0,0,'','0001-01-01'),
  (7001805,7001806,7001801,7001802,0,0,'','OR030','Old rows crown',300.0,240.0,60.0,0,'',@day - INTERVAL 200 DAY);
INSERT INTO treatplanparam (TreatPlanParamNum,PatNum,TreatPlanNum) VALUES
  (7001801,7001801,7999999);
INSERT INTO treatplandecline (TreatPlanDeclineNum,TreatPlanNum,TreatPlanNumChosen,DateTDeclined) VALUES
  (7001801,7999999,7999999,@day - INTERVAL 100 DAY);

/* 19. Chart: teeth, surfaces and ranges that are not valid, units of 0, group notes, exams, drawings
   Met by: Procedures, Clinical. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7001901,'Oldrow19','Chart',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7001901,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ToothRange,ProcStatus,ProvNum,Prosthesis,DateOriginalProsth,DateEntryC,
  ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode,UnitQty,BaseUnits,StartTime,StopTime,DateTP,HideGraphics,ProcTime,ProcTimeEnd,
  IsLocked,SecDateEntry,DateComplete) VALUES
  (7001901,7001901,@day - INTERVAL 60 DAY,100.0,'','','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001902,7001901,@day - INTERVAL 60 DAY,100.0,'MO','99','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001903,7001901,@day - INTERVAL 60 DAY,100.0,'ZZ','1-4','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001904,7001901,@day - INTERVAL 60 DAY,100.0,'','','1-4',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001905,7001901,@day - INTERVAL 60 DAY,100.0,'','','1,2,x,33',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001906,7001901,@day - INTERVAL 60 DAY,100.0,'','','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000004,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001907,7001901,@day - INTERVAL 60 DAY,100.0,'UR ','','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000004,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001908,7001901,@day - INTERVAL 60 DAY,100.0,'MO','14','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',0,-1,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001909,7001901,@day - INTERVAL 60 DAY,100.0,'mo','A','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001910,7001901,@day - INTERVAL 60 DAY,100.0,'MO','51','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001911,7001901,@day - INTERVAL 60 DAY,100.0,'','','',2,7000001,'X','2030-01-01',@day - INTERVAL 60 DAY,7000001,7000003,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001912,7001901,@day + INTERVAL 400 DAY,100.0,'MO','14','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day + INTERVAL 400 DAY),
  (7001913,7001901,@day - INTERVAL 60 DAY,100.0,'MO','14','',0,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,0,'00:00:00','00:00:00',0,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7001914,7001901,@day - INTERVAL 60 DAY,100.0,'MO','14','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,0,0,@day - INTERVAL 60 DAY,1,'00:00:00','00:00:00',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7001915,7001901,@day - INTERVAL 60 DAY,100.0,'MO','14','',2,7000001,'','0001-01-01',@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,0,900,800,@day - INTERVAL 60 DAY,0,'26:00:00','00:00:00',0,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
SET @grp=(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='~GRP~');
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,
  CodeMod3,CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7001916,7001901,7999999,@day - INTERVAL 60 DAY,0.0,'','',3,7000001,@day - INTERVAL 60 DAY,7000001,IFNULL(@grp,0),'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO procgroupitem (ProcGroupItemNum,ProcNum,GroupNum) VALUES
  (7001901,7001901,7001916),
  (7001902,7999999,7001916),
  (7001903,7001902,7999999);
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,Signature,Signature2) VALUES
  (7001901,7001901,7001916,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7000001,'Group note','','');
INSERT INTO perioexam (PerioExamNum,PatNum,ExamDate,ProvNum) VALUES
  (7001901,7001901,@day - INTERVAL 60 DAY,7999999);
INSERT INTO periomeasure (PerioMeasureNum,PerioExamNum,SequenceType,IntTooth,ToothValue,MBvalue,Bvalue,DBvalue,MLvalue,Lvalue,DLvalue) VALUES
  (7001901,7001901,4,40,-1,3,2,119,-1,-1,-1),
  (7001902,7999999,4,3,-1,3,2,3,-1,-1,-1);
INSERT INTO toothinitial (ToothInitialNum,PatNum,ToothNum,InitialType,Movement,DrawingSegment,ColorDraw) VALUES
  (7001901,7001901,'',0,0,'',0),
  (7001902,7001901,'99',2,0,'',0),
  (7001903,7001901,'',9,0,'10,10;20,x;;',0),
  (7001904,7001901,'',9,0,'10,10;20,30;40,50',-65536),
  (7001905,7001901,'8',4,2.5,'',0),
  (7001906,7999999,'8',0,0,'',0);
INSERT INTO vitalsign (VitalsignNum,PatNum,Height,Weight,BpSystolic,DateTaken) VALUES
  (7001901,7001901,0.0,70.55,0,'0000-00-00');
INSERT INTO orthochart (OrthoChartNum,PatNum,DateService,FieldName,FieldValue,OrthoChartRowNum) VALUES
  (7001901,7001901,@day - INTERVAL 60 DAY,'Old Rows Wire','',7999999);
INSERT INTO orthochartrow (OrthoChartRowNum,PatNum,DateTimeService,UserNum,ProvNum) VALUES
  (7001901,7001901,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7999999,7999999);
INSERT INTO orthocase (OrthoCaseNum,PatNum,ProvNum,Fee,FeePat,IsActive) VALUES
  (7001901,7001901,7999999,1000.0,999.99,1),
  (7001902,7001901,7000001,1000.0,0,1);
INSERT INTO orthoproclink (OrthoProcLinkNum,OrthoCaseNum,ProcNum) VALUES
  (7001901,7999999,7001901);
INSERT INTO familyhealth (FamilyHealthNum,PatNum,Relationship,DiseaseDefNum,PersonName) VALUES
  (7001901,7001901,0,7999999,'');
INSERT INTO procedurecode (CodeNum,ProcCode,Descript,ProcTime,ProcCat,DefaultNote,PaintType,SubstitutionCode,ProvNumDefault) VALUES
  (7001901,'OR190','Old rows code without a category','',0,'',99,'',7999999),
  (7001902,'OR19,1','Old rows code with a comma','',7999999,'',0,'GONE1',0);
INSERT INTO autocode (AutoCodeNum,Description) VALUES
  (7001901,'Old Rows without items');
INSERT INTO autocodeitem (AutoCodeItemNum,AutoCodeNum,CodeNum) VALUES
  (7001901,7999999,7000002),
  (7001902,7999999,7999999);

/* 20. Recalls: intervals of nothing, dates that do not agree, disabled ones
   Met by: Appointments. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7002001,'Oldrow20','Recalls',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7002001,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO recalltype (RecallTypeNum,Description,TimePattern,Procedures) VALUES
  (7002001,'Old Rows Recall, nothing set','','GONE1,OR010'),
  (7002002,NULL,'','');
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,DatePrevious,RecallInterval,Note,IsDisabled,RecallTypeNum,DisableUntilDate,DateScheduled,
  Priority,TimePatternOverride) VALUES
  (7002001,7002001,@day - INTERVAL 100 DAY,'0001-01-01','0001-01-01',0,'',0,7000001,'0001-01-01','0001-01-01',0,''),
  (7002002,7002001,@day - INTERVAL 900 DAY,@day + INTERVAL 900 DAY,@day + INTERVAL 800 DAY,17170432,'',0,7002001,'0001-01-01','0001-01-01',0,''),
  (7002003,7002001,@day - INTERVAL 1 DAY,@day - INTERVAL 1 DAY,'0001-01-01',1,'disabled until a day that has passed',1,7002002,@day - INTERVAL 5 DAY,'0001-01-01',0,''),
  (7002004,7002001,@day - INTERVAL 1 DAY,@day - INTERVAL 1 DAY,'0001-01-01',393216,'',0,0,'0001-01-01',@day - INTERVAL 300 DAY,1,'//');

/* 21. Tasks in lists that are gone or go in a circle, done tasks without a time, notes and marks of no task
   Met by: Tasks and commlog. */
INSERT INTO tasklist (TaskListNum,Descript,Parent,DateTimeEntry,TaskListStatus) VALUES
  (7002101,'Circle A',7002102,@day - INTERVAL 300 DAY,0),
  (7002102,'Circle B',7002101,@day - INTERVAL 300 DAY,0),
  (7002103,'Its own parent',7002103,@day - INTERVAL 300 DAY,0),
  (7002104,'Parent gone',7999999,@day - INTERVAL 300 DAY,0),
  (7002105,'Archived, with an open task',0,@day - INTERVAL 300 DAY,1);
INSERT INTO task (TaskNum,TaskListNum,KeyNum,Descript,TaskStatus,ObjectType,DateTimeEntry,UserNum,DateTimeFinished,PriorityDefNum,ReminderGroupId,
  ReminderType,ReminderFrequency,DateTimeOriginal,Category) VALUES
  (7002101,7999999,0,'In a list that is gone',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7000001,'0001-01-01 00:00:00',0,'',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,0),
  (7002102,7002101,0,'In the circle',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7000001,'0001-01-01 00:00:00',0,'',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,0),
  (7002103,7000001,0,'Done, without a time',2,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7000001,'0001-01-01 00:00:00',0,'',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,0),
  (7002104,7000001,0,'Open, with a finish time',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7000001,@day - INTERVAL 100 DAY + INTERVAL 540 MINUTE,0,'',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,0),
  (7002105,7000001,7999999,'For a patient who is gone',0,1,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7000001,'0001-01-01 00:00:00',7999999,'',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7999999),
  (7002106,7000001,7999999,'For an appointment that is gone',0,2,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7000001,'0001-01-01 00:00:00',0,'',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,0),
  (7002107,7002105,0,'In an archived list',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7000001,'0001-01-01 00:00:00',0,'',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,0),
  (7002108,7000001,0,'',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7999999,'0001-01-01 00:00:00',0,'',0,0,'0001-01-01 00:00:00',0),
  (7002109,0,0,'A reminder without its group',0,0,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,7000001,'0001-01-01 00:00:00',0,'',1,1,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,0);
INSERT INTO taskancestor (TaskAncestorNum,TaskNum,TaskListNum) VALUES
  (7002101,7002103,7999999),
  (7002102,7999999,7000001);
INSERT INTO tasknote (TaskNoteNum,TaskNum,UserNum,DateTimeNote,Note) VALUES
  (7002101,7999999,7000001,@day - INTERVAL 200 DAY + INTERVAL 540 MINUTE,'Of no task'),
  (7002102,7002103,7999999,@day - INTERVAL 300 DAY + INTERVAL 540 MINUTE,'');
INSERT INTO taskunread (TaskUnreadNum,TaskNum,UserNum) VALUES
  (7002101,7999999,7000001),
  (7002102,7002103,7999999),
  (7002103,7002103,7000001),
  (7002104,7002103,7000001);
INSERT INTO tasksubscription (TaskSubscriptionNum,UserNum,TaskListNum,TaskNum) VALUES
  (7002101,7999999,7000001,0),
  (7002102,7000001,7999999,0),
  (7002103,7000001,0,0);
-- The tasks above have no taskancestor rows, as those of older versions.

/* 22. Messages of nobody, to nobody and in odd forms; e-mails with their files gone
   Met by: Tasks and commlog, Email. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,WirelessPhone,Guarantor,Email,PriProv,BillingType,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,TxtMsgOk,SecDateEntry) VALUES
  (7002201,'Oldrow22','Messages',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101','206-555-0122',7002201,'oldrow22@example.com,second@example.com',7000001,7000010,'','','2015-03-02',7000001,'',0,'2015-03-02');
INSERT INTO smsfrommobile (SmsFromMobileNum,PatNum,ClinicNum,CommlogNum,MsgText,DateTimeReceived,SmsPhoneNumber,MobilePhoneNumber,MsgPart,MsgTotal,
  SmsStatus,GuidMessage) VALUES
  (7002201,0,7999999,0,'Who is this?',@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,'12065550120','12065550121',1,1,0,'oldrow22-1'),
  (7002202,7002201,0,7999999,'',@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,'','206-555-0122',0,0,1,'');
INSERT INTO smstomobile (SmsToMobileNum,PatNum,MobilePhoneNumber,MsgText,SmsStatus,ClinicNum,CustErrorText,DateTimeSent,DateTimeTerminated) VALUES
  (7002201,7999999,'12065550122','Of nobody',1,-1,'',@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,'0001-01-01 00:00:00'),
  (7002202,7002201,'12065550122','We\'ll see you ☺',5,0,'failed',@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,'0000-00-00');
INSERT INTO emailmessage (EmailMessageNum,PatNum,ToAddress,FromAddress,Subject,BodyText,MsgDateTime,SentOrReceived,RawEmailIn,ProvNumWebMail,AptNum,
  UserNum) VALUES
  (7002201,7999999,'','','','',@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,0,'',0,0,0),
  (7002202,7002201,'oldrow22@example.com','office@example.com','With a file that is gone','x',@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,2,'',7999999,7999999,7999999);
INSERT INTO emailattach (EmailAttachNum,EmailMessageNum,DisplayedFileName,ActualFileName,EmailTemplateNum) VALUES
  (7002201,7002202,'gone.pdf','gone_123.pdf',0),
  (7002202,7999999,'','',7999999),
  (7002203,7002202,'both.pdf','both.pdf',1);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,UserNum,DateTimeEnd,ReferralNum) VALUES
  (7002201,0,@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,7999999,'Of nobody',7999999,'0001-01-01 00:00:00',7999999),
  (7002202,7999999,@day - INTERVAL 30 DAY + INTERVAL 540 MINUTE,7000018,'Of a patient who is gone',7000001,@day - INTERVAL 31 DAY + INTERVAL 540 MINUTE,0);

/* 23. Pictures without a category, a file, a patient or a mount
   Met by: Images. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,ImageFolder,AddrNote,
  FamFinUrgNote,DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7002301,'Oldrow23','Images',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7002301,7000001,7000010,'Oldrow23Images7002301','','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ImgType,DegreesRotated,ToothNumbers,Note,Signature,CropX,CropY,CropW,
  CropH,WindowingMin,WindowingMax,MountItemNum,RawBase64,Thumbnail,ProvNum,IsCropOld) VALUES
  (7002301,'',@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,0,7002301,'oldrow23-01.jpg',1,0,'','','',0,0,0,0,0,0,0,'','',0,0),
  (7002302,'',@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7999999,7002301,'',1,0,'','','',0,0,0,0,0,0,0,'','',0,0),
  (7002303,'',@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7000015,7002301,'gone.bmp',1,0,'99,x','','',-5,-5,10,0,0,0,7999999,'','',7999999,1),
  (7002304,'',@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7000015,7999999,'x.jpg',0,0,'','','',0,0,0,0,0,0,0,'','',0,0),
  (7002305,'',@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7000015,7002301,'two\\folders\\x.jpg',1,45.0,'','A note\nof two lines','',0,0,0,0,0,0,0,'','',0,0),
  (7002306,'In the database',@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7000015,7002301,'.jpg',1,0,'','','',0,0,0,0,0,0,0,'AAAA','AAAA',0,0),
  (7002307,'',@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7000015,7002301,'mounted.jpg',1,0,'','','',0,0,0,0,0,0,7002301,'','',0,0);
INSERT INTO mount (MountNum,PatNum,DocCategory,DateCreated,Description,Width,Height) VALUES
  (7002301,7002301,7000015,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,'Two places for one picture',400,200),
  (7002302,7002301,7999999,'0000-00-00','No places',0,0);
INSERT INTO mountitem (MountItemNum,MountNum,Xpos,ItemOrder,Width,Height) VALUES
  (7002301,7002301,0,0,200,200),
  (7002302,7002301,200,1,200,200),
  (7002303,7999999,0,0,0,0);

/* 24. Forms without fields, of a definition that is gone, not finished
   Met by: Images and forms. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7002401,'Oldrow24','Forms',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7002401,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO sheet (SheetNum,SheetType,PatNum,DateTimeSheet,FontSize,FontName,Width,Height,InternalNote,Description,ShowInTerminal,IsWebForm,IsDeleted,
  SheetDefNum,DocNum,ClinicNum) VALUES
  (7002401,9,7002401,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,9.0,'Arial',850,1100,'','No fields',0,0,0,0,0,0),
  (7002402,6,7002401,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,9.0,'Arial',850,1100,'','Definition gone',0,0,0,7999999,7999999,7999999),
  (7002403,9,0,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,9.0,'Arial',850,1100,'','A web form of nobody yet',0,1,0,0,0,0),
  (7002404,11,7002401,'0000-00-00',9.0,'Arial',850,1100,'','Deleted',0,0,1,0,0,0),
  (7002405,9,7002401,@day - INTERVAL 1 DAY + INTERVAL 540 MINUTE,9.0,'Arial',850,1100,'','Waiting in the kiosk since yesterday',1,0,0,0,0,0);
INSERT INTO sheetfield (SheetFieldNum,SheetNum,FieldType,FieldName,FieldValue,FontName,XPos,YPos,Width,Height,RadioButtonValue,RadioButtonGroup,
  IsRequired,ReportableName,ItemColor) VALUES
  (7002401,7002402,8,'misc','X','',50,50,200,17,'Yes','g',0,'',0),
  (7002402,7002402,8,'misc','X','',50,70,200,17,'No','g',0,'',-16777216),
  (7002403,7999999,1,'x','of no form','',50,50,200,17,'','',0,'',-16777216),
  (7002404,7002403,1,'Birthdate','13/45/19','',50,50,200,17,'','',0,'',-16777216),
  (7002405,7002405,1,'ssnOrMedicaid','','',50,50,200,17,'','',1,'',-16777216);
INSERT INTO eform (EFormNum,FormType,PatNum,DateTimeShown,Description,DateTEdited,EFormDefNum,Status,SaveImageCategory) VALUES
  (7002401,0,7002401,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,'No fields',@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7999999,1,7999999);
INSERT INTO eformfield (EFormFieldNum,EFormNum,PatNum,FieldType,ValueLabel,ValueString) VALUES
  (7002401,7999999,7002401,0,'x','of no form');

/* 25. Users and groups: in no group, restricted without a clinic, two of a name, grants of nothing
   Met by: Security. */
INSERT INTO userod (UserNum,UserName,UserGroupNum,EmployeeNum,ClinicNum,ProvNum,IsHidden,TaskListInBox,ClinicIsRestricted,DateTFail,FailedAttempts,
  IsPasswordResetRequired,DateTLastLogin) VALUES
  (7002501,'oldrows.nogroup',0,0,0,0,0,0,0,'0001-01-01 00:00:00',0,1,'0001-01-01 00:00:00'),
  (7002502,'oldrows.groupgone',7999999,7999999,7999999,7999999,0,7999999,0,'0001-01-01 00:00:00',0,1,'0001-01-01 00:00:00'),
  (7002503,'oldrows.restricted',0,0,0,0,0,0,1,'0001-01-01 00:00:00',0,1,'0001-01-01 00:00:00'),
  (7002504,'oldrows.twice',0,0,0,0,0,0,0,'0001-01-01 00:00:00',0,1,'0001-01-01 00:00:00'),
  (7002505,'OldRows.Twice',0,0,0,0,1,0,0,'0001-01-01 00:00:00',0,1,'0001-01-01 00:00:00'),
  (7002506,' oldrows.blank ',0,0,0,0,0,0,0,@day - INTERVAL 3 DAY + INTERVAL 540 MINUTE,9,1,'0000-00-00'),
  (7002507,'',0,0,0,0,1,0,0,'0001-01-01 00:00:00',0,1,'0001-01-01 00:00:00'),
  (7002508,'oldrows.both',0,7000001,0,7000001,0,0,0,'0001-01-01 00:00:00',0,1,'0001-01-01 00:00:00');
INSERT INTO usergroup (UserGroupNum,Description) VALUES
  (7002501,'Old Rows Empty Group'),
  (7002502,'');
INSERT INTO usergroupattach (UserGroupAttachNum,UserNum,UserGroupNum) VALUES
  (7002501,7002502,7999999),
  (7002502,7999999,7000001),
  (7002503,7002503,7000001),
  (7002504,7002504,7000001),
  (7002505,7002505,7000001),
  (7002506,7002506,7000001),
  (7002508,7002508,7000001);
INSERT INTO grouppermission (GroupPermNum,NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES
  (7002501,'0001-01-01',0,7999999,1,0),
  (7002502,'0001-01-01',0,7002501,22,7999999),
  (7002503,'0001-01-01',99999,7002501,27,0),
  (7002504,'2015-01-01',0,7002501,27,0),
  (7002505,'2015-01-01',0,7002501,27,0),
  (7002506,'0001-01-01',0,7002501,0,0),
  (7002507,'0001-01-01',5,7002501,1,0);
INSERT INTO userclinic (UserClinicNum,UserNum,ClinicNum) VALUES
  (7002501,7002508,7999999),
  (7002502,7999999,7000001);
INSERT INTO userodpref (UserOdPrefNum,UserNum,Fkey,FkeyType,ValueString) VALUES
  (7002501,7999999,0,1,'1'),
  (7002502,7002501,99,17,'a theme that is gone');
INSERT INTO alertsub (AlertSubNum,UserNum,ClinicNum,AlertCategoryNum) VALUES
  (7002501,7002501,7999999,7999999);
INSERT INTO alertitem (AlertItemNum,ClinicNum,Description,Type,Severity,FKey,UserNum,SecDateTEntry) VALUES
  (7002501,7999999,'An alert of long ago',0,2,7999999,0,@day - INTERVAL 900 DAY);
INSERT INTO securitylog (SecurityLogNum,PermType,UserNum,LogDateTime,LogText,PatNum,CompName,FKey,DefNum) VALUES
  (7002501,8,7999999,@day - INTERVAL 900 DAY + INTERVAL 540 MINUTE,'By a user who is gone: it\'s kept',7999999,'',7999999,7999999),
  (7002502,999,7000002,@day - INTERVAL 900 DAY + INTERVAL 540 MINUTE,'Of a permission without a name',0,'OLDPC',0,0);

/* 26. Time clock: events without an end, in the future, of nobody; pay periods that overlap
   Met by: Accounting, time and supplies. */
INSERT INTO clockevent (ClockEventNum,EmployeeNum,TimeEntered1,TimeDisplayed1,ClockStatus,Note,TimeEntered2,TimeDisplayed2,OTimeHours,Adjust,
  AdjustIsOverridden,ClinicNum) VALUES
  (7002601,7000001,@day - INTERVAL 20 DAY + INTERVAL 480 MINUTE,@day - INTERVAL 20 DAY + INTERVAL 480 MINUTE,0,'','0001-01-01 00:00:00','0001-01-01 00:00:00','00:00:00','00:00:00',0,0),
  (7002602,7000001,@day - INTERVAL 19 DAY + INTERVAL 480 MINUTE,@day - INTERVAL 19 DAY + INTERVAL 480 MINUTE,0,'',@day - INTERVAL 19 DAY + INTERVAL 420 MINUTE,@day - INTERVAL 19 DAY + INTERVAL 420 MINUTE,'00:00:00','00:00:00',0,0),
  (7002603,7000001,@day + INTERVAL 400 DAY + INTERVAL 480 MINUTE,@day + INTERVAL 400 DAY + INTERVAL 480 MINUTE,0,'',@day + INTERVAL 400 DAY + INTERVAL 540 MINUTE,@day + INTERVAL 400 DAY + INTERVAL 540 MINUTE,'00:00:00','00:00:00',0,0),
  (7002604,7999999,@day - INTERVAL 20 DAY + INTERVAL 480 MINUTE,@day - INTERVAL 20 DAY + INTERVAL 480 MINUTE,0,'',@day - INTERVAL 20 DAY + INTERVAL 720 MINUTE,@day - INTERVAL 20 DAY + INTERVAL 720 MINUTE,'00:00:00','00:00:00',0,-1),
  (7002605,7000001,@day - INTERVAL 18 DAY + INTERVAL 1320 MINUTE,@day - INTERVAL 18 DAY + INTERVAL 1320 MINUTE,0,'',@day - INTERVAL 17 DAY + INTERVAL 360 MINUTE,@day - INTERVAL 17 DAY + INTERVAL 360 MINUTE,'-01:00:00','-00:30:00',1,0),
  (7002606,7000001,@day - INTERVAL 16 DAY + INTERVAL 720 MINUTE,@day - INTERVAL 16 DAY + INTERVAL 720 MINUTE,2,'A break',@day - INTERVAL 16 DAY + INTERVAL 750 MINUTE,@day - INTERVAL 16 DAY + INTERVAL 750 MINUTE,'00:00:00','00:00:00',0,0),
  (7002607,7000001,@day - INTERVAL 15 DAY + INTERVAL 480 MINUTE,@day - INTERVAL 15 DAY + INTERVAL 480 MINUTE,1,'',@day - INTERVAL 15 DAY + INTERVAL 1020 MINUTE,'0000-00-00','00:00:00','00:00:00',0,0);
INSERT INTO timeadjust (TimeAdjustNum,EmployeeNum,TimeEntry,RegHours,OTimeHours,Note,IsAuto,ClinicNum,PtoDefNum,PtoHours) VALUES
  (7002601,7000001,@day - INTERVAL 20 DAY + INTERVAL 540 MINUTE,'-02:00:00','02:00:00','',1,0,0,'00:00:00'),
  (7002602,7999999,@day - INTERVAL 20 DAY + INTERVAL 540 MINUTE,'01:00:00','00:00:00','',0,-1,7999999,'08:00:00');
INSERT INTO payperiod (PayPeriodNum,DateStart,DateStop,DatePaycheck) VALUES
  (7002601,'2012-01-01','2012-01-14','2012-01-20'),
  (7002602,'2012-01-10','2012-01-24','2012-01-20'),
  (7002603,'2012-02-14','2012-02-01','0001-01-01');
INSERT INTO timecardrule (TimeCardRuleNum,EmployeeNum,OverHoursPerDay,AfterTimeOfDay,BeforeTimeOfDay) VALUES
  (7002601,7999999,'08:00:00','00:00:00','00:00:00');
INSERT INTO employee (EmployeeNum,LName,FName,ClockStatus,ReportsTo,Title) VALUES
  (7002601,'Oldrow','Supervisor Gone','',7999999,7999999);

/* 27. Supplies, orders, equipment and labs that point nowhere
   Met by: Accounting, time and supplies. */
INSERT INTO supply (SupplyNum,SupplierNum,CatalogNumber,Descript,Category,ItemOrder,LevelDesired,IsHidden,Price) VALUES
  (7002701,7999999,'','Of a supplier who is gone',7999999,0,2.5,0,1.005),
  (7002702,7000001,'','Hidden, on an order',7000021,0,0,1,-1.0),
  (7002703,7000001,'','Gloves, size "M"',7000021,0,0,0,9.99),
  (7002704,7000001,'','In the same place of the order',7000021,0,0,0,0);
INSERT INTO supplyorder (SupplyOrderNum,SupplierNum,DatePlaced,Note,AmountTotal,UserNum,DateReceived) VALUES
  (7002701,7999999,@day - INTERVAL 60 DAY,'',5.0,7999999,'0001-01-01'),
  (7002702,7000001,'2500-01-01','Not placed yet',0.0,0,'0001-01-01'),
  (7002703,7000001,@day - INTERVAL 90 DAY,'',12.345,7000001,@day - INTERVAL 100 DAY);
INSERT INTO supplyorderitem (SupplyOrderItemNum,SupplyOrderNum,SupplyNum,Qty,Price) VALUES
  (7002701,7002701,7999999,1,5.0),
  (7002702,7002703,7002702,0,0.0),
  (7002703,7002703,7002703,1,9.99),
  (7002704,7002703,7002703,1,9.99),
  (7002705,7999999,7002703,-2,1.0);
INSERT INTO equipment (EquipmentNum,Description,SerialNumber,ModelYear,DatePurchased,DateSold,PurchaseCost,ProvNumCheckedOut) VALUES
  (7002701,'Old rows compressor, sold','','','2008-01-01','2007-01-01',1000.0,7999999);
INSERT INTO supplyneeded (SupplyNeededNum,Description,DateAdded) VALUES
  (7002701,'','0000-00-00');
INSERT INTO dispsupply (DispSupplyNum,SupplyNum,ProvNum,DateDispensed,DispQuantity) VALUES
  (7002701,7999999,7999999,'0000-00-00',0.5);
INSERT INTO laboratory (LaboratoryNum,Description,Phone,Notes,Slip) VALUES
  (7002701,'Old rows laboratory','','',7999999);
INSERT INTO labcase (LabCaseNum,PatNum,LaboratoryNum,DateTimeCreated,Instructions) VALUES
  (7002701,7999999,7002701,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,'');
INSERT INTO maintitem (MaintItemNum,ItemName,EquipmentNum,IntervalCount,UserNumAssigned) VALUES
  (7002701,'Old rows check',7999999,0,7999999);
INSERT INTO maintrecord (MaintRecordNum,MaintItemNum,DateDone,UserNum) VALUES
  (7002701,7999999,@day - INTERVAL 60 DAY,7999999);

/* 28. Accounting: entries without a transaction or an account, a transaction out of balance
   Met by: Accounting, time and supplies. */
INSERT INTO account (AccountNum,Description,AcctType,Inactive) VALUES
  (7002801,'Old Rows Inactive',0,1),
  (7002802,'Old Rows Income',3,0);
INSERT INTO transaction (TransactionNum,DateTimeEntry,UserNum,DepositNum,PayNum) VALUES
  (7002801,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7000001,0,0),
  (7002802,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,7999999,7999999,7999999),
  (7002803,@day + INTERVAL 400 DAY + INTERVAL 540 MINUTE,7000001,0,0);
INSERT INTO journalentry (JournalEntryNum,TransactionNum,AccountNum,DateDisplayed,DebitAmt,CreditAmt,Memo,Splits,ReconcileNum,SecDateTEntry) VALUES
  (7002801,7002801,7002801,@day - INTERVAL 60 DAY,100.0,0,'','Old Rows Income 99.99',0,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE),
  (7002802,7002801,7002802,@day - INTERVAL 60 DAY,0,99.99,'','',0,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE),
  (7002803,7999999,7002802,@day - INTERVAL 60 DAY,0,1.0,'','',0,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE),
  (7002804,7002803,7999999,@day + INTERVAL 400 DAY,1.0,0,'','',7999999,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE),
  (7002805,7002803,7002802,@day + INTERVAL 400 DAY,0,1.0,'','',0,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE);

/* 29. Discount plans: gone, hidden, ended, beside insurance
   Met by: Insurance setup, Ledger. */
INSERT INTO discountplan (DiscountPlanNum,Description,FeeSchedNum,DefNum,IsHidden) VALUES
  (7002901,'Old Rows Discount',7999999,7999999,0),
  (7002902,'Old Rows Discount Hidden',7000002,7000031,1);
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7002901,'Oldrow29','DiscountGone',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7002901,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02'),
  (7002902,'Oldrow29','DiscountHidden',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7002902,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02'),
  (7002903,'Oldrow29','DiscountAndInsurance',1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7002903,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO discountplansub (DiscountSubNum,DiscountPlanNum,PatNum,DateEffective,DateTerm) VALUES
  (7002901,7999999,7002901,'0001-01-01','0001-01-01'),
  (7002902,7002902,7002902,'2015-01-01','2014-01-01'),
  (7002903,7002901,7002903,'0001-01-01','0001-01-01'),
  (7002904,7002901,7002903,'0001-01-01','0001-01-01'),
  (7002905,7002901,7999999,'0001-01-01','0001-01-01');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,InsSubNum) VALUES
  (7002901,7002903,1,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete,DiscountPlanAmt) VALUES
  (7002901,7002903,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,250.0);

/* 30. Contact data in forms that nobody checks: phones, states, birth dates, e-mail addresses, languages
   Met by: Patients. */
INSERT INTO patient (PatNum,LName,FName,Gender,Position,Birthdate,Address,City,State,Zip,HmPhone,WkPhone,WirelessPhone,Guarantor,CreditType,Email,
  PriProv,BillingType,AddrNote,FamFinUrgNote,MedicaidID,GradeLevel,DateFirstVisit,ClinicNum,Ward,SchedBeforeTime,SchedAfterTime,Language,Title,
  TxtMsgOk,Country,BillingCycleDay,SecDateEntry,ShortCodeOptIn) VALUES
  (7003001,'Oldrow30','Contacts',1,0,@day + INTERVAL 400 DAY,'101 Fictional Street','Ambervale','wa','98101-0001 ','5550130','206.555.0131 ext. 12','+1 (206) 555-0132',7003001,'a','not an address',7000001,7000010,'','',' ',0,'2015-03-02',7000001,'','26:00:00','00:00:00','xx-old','',9,'USA',0,'2015-03-02',9),
  (7003002,'Oldrow30','VeryOld',0,0,'1850-01-01','102 Fictional Street','Ambervale','Washington','0','no phone','','2065550133 (his mother)',7003002,'','',7000001,7000010,'','','',99,'2015-03-02',7000001,'',NULL,NULL,'','',0,'',1,'2015-03-02',0),
  (7003003,'Oldrow30','NoBirthdate',3,9,'0001-01-01','103 Fictional Street','Ambervale','WA','98101','(206)555-0103','','',7003003,'','',7000001,7000010,'','','',0,'2015-03-02',7000001,'',NULL,NULL,'','',0,'',1,'2015-03-02',0);
INSERT INTO phonenumber (PhoneNumberNum,PatNum,PhoneNumberVal,PhoneNumberDigits,PhoneType) VALUES
  (7003001,7003001,'5550130','5550130',1),
  (7003002,7003001,'+1 (206) 555-0132','2065550132',3),
  (7003003,7003001,'','',0),
  (7003004,7999999,'2065550134','2065550134',0),
  (7003005,7003002,'no phone','',1);
INSERT INTO patientrace (PatientRaceNum,PatNum,Race,CdcrecCode) VALUES
  (7003001,7003001,0,''),
  (7003002,7003001,0,''),
  (7003003,7999999,6,'2106-3');
INSERT INTO patfield (PatFieldNum,PatNum,FieldName,FieldValue) VALUES
  (7003001,7003001,'','of a field without a name');
INSERT INTO ehrpatient (PatNum,MotherMaidenFname) VALUES
  (7003001,'');
INSERT INTO county (CountyNum,CountyName,CountyCode) VALUES
  (7003001,'',NULL);
INSERT INTO site (SiteNum,Description,Note,ProvNum) VALUES
  (7003001,'',NULL,7999999);

/* 31. Bridge messages that wait or belong to nobody
   Met by: HL7. */
INSERT INTO hl7msg (HL7MsgNum,HL7Status,MsgText,AptNum,PatNum,Note) VALUES
  (7003101,0,'',0,0,''),
  (7003102,3,'MSH|^~\\&|OLD|OLD|||20120305093000||ADT^A04|1|P|2.3\rPID|1||7999999||OLDROW31^NOBODY\r',7999999,7999999,'Failed'),
  (7003103,99,NULL,0,0,'A status that is not known');

/* 32. Tables that the blocks before leave empty: statement and visit links, EOB scans, labs, the insurance log, notes and automations, views, coverage, vaccines, vital signs, medicines
   Met by: Ledger, Procedures, Claims, Clinical, Insurance setup, Setup lists, Appointments. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7003201,'Oldrow32','Tables',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7003201,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7003201,7003201,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003202,7003201,@day - INTERVAL 40 DAY,300.0,'','3',2,7000001,@day - INTERVAL 40 DAY,7000001,7000003,'','','','','',1,@day - INTERVAL 40 DAY,@day - INTERVAL 40 DAY,@day - INTERVAL 40 DAY),
  (7003203,7003201,@day - INTERVAL 40 DAY,300.0,'','3',1,7000001,@day - INTERVAL 40 DAY,7000001,7000003,'','','','','',1,@day - INTERVAL 40 DAY,@day - INTERVAL 40 DAY,'0001-01-01'),
  (7003204,7003201,@day - INTERVAL 30 DAY,300.0,'','30',1,7000001,@day - INTERVAL 30 DAY,7000001,7000003,'','','','','',1,@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,'0001-01-01');
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,DateEntry,ClinicNum) VALUES
  (7003201,@day - INTERVAL 30 DAY,5.0,7003201,7000039,7000001,'Late charge',@day - INTERVAL 30 DAY,@day - INTERVAL 30 DAY,7000001);
INSERT INTO statement (StatementNum,PatNum,DateSent,DateRangeFrom,DateRangeTo,Note,NoteBold,IsSent,StatementType,InsEst,BalTotal) VALUES
  (7003201,7003201,@day - INTERVAL 30 DAY,@day - INTERVAL 90 DAY,@day - INTERVAL 30 DAY,'','',1,'NotSet',0,100.0);
INSERT INTO statementprod (StatementProdNum,StatementNum,FKey,ProdType,LateChargeAdjNum,DocNum) VALUES
  (7003201,7003201,7003201,0,7003201,0),
  (7003202,7003201,7999999,0,0,7999999),
  (7003203,7999999,7003201,0,0,0),
  (7003204,7003201,7003201,1,7999999,0),
  (7003205,7003201,7999999,2,0,0),
  (7003206,0,7003202,0,0,0);
INSERT INTO procmultivisit (ProcMultiVisitNum,GroupProcMultiVisitNum,ProcNum,ProcStatus,IsInProcess,SecDateTEntry,PatNum) VALUES
  (7003201,7003201,7003202,2,1,@day - INTERVAL 40 DAY + INTERVAL 540 MINUTE,7003201),
  (7003202,7003201,7003203,1,1,@day - INTERVAL 40 DAY + INTERVAL 540 MINUTE,7003201),
  (7003203,7003203,7003204,2,0,'0001-01-01 00:00:00',7003201),
  (7003204,7999999,7999999,1,1,'0001-01-01 00:00:00',7003201),
  (7003205,0,7003201,2,0,'0001-01-01 00:00:00',0);
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,BankBranch,ClinicNum,CarrierName,PayType) VALUES
  (7003201,@day - INTERVAL 20 DAY,0.0,'32001','',7000001,'Old Rows Insurance',7000022);
INSERT INTO eobattach (EobAttachNum,ClaimPaymentNum,DateTCreated,FileName,RawBase64,ClaimNumPreAuth) VALUES
  (7003201,7003201,@day - INTERVAL 20 DAY + INTERVAL 540 MINUTE,'','',0),
  (7003202,7003201,@day - INTERVAL 20 DAY + INTERVAL 541 MINUTE,'old eob, file gone.pdf','',0),
  (7003203,7999999,@day - INTERVAL 20 DAY + INTERVAL 542 MINUTE,'7003203.jpg','',0),
  (7003204,0,@day - INTERVAL 20 DAY + INTERVAL 543 MINUTE,'7003204.gif','R0lGODlhAQABAIAAAAAAAP///ywAAAAAAQABAAACAUwAOw==',7999999);
INSERT INTO labpanel (LabPanelNum,PatNum,RawMessage,LabNameAddress,SpecimenCondition,SpecimenSource,ServiceId,ServiceName,MedicalOrderNum) VALUES
  (7003201,7003201,'','Old Rows Laboratory^1 Fictional Street','','','24331-1','Lipid 1996 panel',0),
  (7003202,7999999,'not a message','','','','','',7999999);
INSERT INTO labresult (LabResultNum,LabPanelNum,DateTimeTest,TestName,TestID,ObsValue,ObsUnits,ObsRange,AbnormalFlag) VALUES
  (7003201,7003201,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,'Cholesterol','14647-2','over 200','mg/dL','',3),
  (7003202,7003201,'0001-01-01 00:00:00','','','','','',0),
  (7003203,7999999,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,'Glucose','2339-0','95','mg/dL','70-100',2);
INSERT INTO medlab (MedLabNum,SendingApp,SendingFacility,PatNum,ProvNum,PatIDLab,PatIDAlt,PatAge,PatAccountNum,PatFasting,SpecimenID,SpecimenIDFiller,ObsTestID,ObsTestDescript,
  ObsTestLoinc,ObsTestLoincText,DateTimeCollected,TotalVolume,ActionCode,ClinicalInfo,DateTimeEntered,OrderingProvNPI,OrderingProvLocalID,OrderingProvLName,OrderingProvFName,
  SpecimenIDAlt,DateTimeReported,ResultStatus,ParentObsID,ParentObsTestID,NotePat,NoteLab,FileName,OriginalPIDSegment) VALUES
  (7003201,'OLD','OLDLAB',7003201,7000001,'','','','',0,'OLD-32-1','OLD-32-1','001','Old rows test','','',@day - INTERVAL 60 DAY + INTERVAL 480 MINUTE,'','','',@day - INTERVAL 60 DAY + INTERVAL 490 MINUTE,
    '','','','','',@day - INTERVAL 59 DAY + INTERVAL 480 MINUTE,'F','','','','','',''),
  (7003202,'OLD','OLDLAB',0,0,'','','','',0,'OLD-32-2','','002','Of nobody yet','','','0001-01-01 00:00:00','','','','0001-01-01 00:00:00','','','','','','0001-01-01 00:00:00','','','','','',
    'old file, gone.hl7','PID|1||7999999||OLDROW32^NOBODY'),
  (7003203,'OLD','OLDLAB',7999999,7999999,'','','','',0,'OLD-32-3','OLD-32-3','003','Of a patient who is gone','','',@day - INTERVAL 60 DAY,'','','',@day - INTERVAL 60 DAY,'','','','','',
    @day - INTERVAL 59 DAY,'P','','','','','','');
INSERT INTO medlabspecimen (MedLabSpecimenNum,MedLabNum,SpecimenID,SpecimenDescript,DateTimeCollected) VALUES
  (7003201,7003201,'OLD-32-1','Serum',@day - INTERVAL 60 DAY + INTERVAL 480 MINUTE),
  (7003202,7999999,'','','0001-01-01 00:00:00');
INSERT INTO medlabresult (MedLabResultNum,MedLabNum,ObsID,ObsText,ObsLoinc,ObsLoincText,ObsIDSub,ObsValue,ObsSubType,ObsUnits,ReferenceRange,AbnormalFlag,ResultStatus,DateTimeObs,FacilityID,DocNum,Note) VALUES
  (7003201,7003201,'001','Old rows value','','','','12','','mg/dL','10-20','','F',@day - INTERVAL 59 DAY + INTERVAL 480 MINUTE,'OL',0,''),
  (7003202,7003201,'002','','','','','','','','','XX','','0001-01-01 00:00:00','',7999999,''),
  (7003203,7999999,'003','','','','','','','','','','','0001-01-01 00:00:00','',0,'');
INSERT INTO inseditlog (InsEditLogNum,FKey,LogType,FieldName,OldValue,NewValue,UserNum,ParentKey,Description) VALUES
  (7003201,7000001,0,'GroupName','Old Rows','Old Rows Plan',7000001,0,'OLD-1 - Old Rows Plan'),
  (7003202,7999999,2,'Percent','80','50',7999999,7000001,''),
  (7003203,7000001,1,'CarrierName','','Old Rows Insurance',0,0,''),
  (7003204,7999999,0,'PlanNum','7999999','DELETED',7000001,0,''),
  (7003205,7000001,3,'','','',7000001,0,'');
INSERT INTO autonotecontrol (AutoNoteControlNum,Descript,ControlType,ControlLabel,ControlOptions) VALUES
  (7003201,'Old rows shade','OneResponse','Which shade?','A1\r\nA2\r\n\r\nA3'),
  (7003202,'Old rows without options','MultiResponse','','');
INSERT INTO autonote (AutoNoteNum,AutoNoteName,MainText,Category) VALUES
  (7003201,'Old rows note','Shade [Prompt:"Old rows shade"].\r\nThen [Prompt:"Old rows prompt, gone"].',0),
  (7003202,'Old rows note, category gone','',7999999),
  (7003203,'','A note without a name',0),
  (7003204,'Old rows note','A second note of this name',0);
INSERT INTO automation (AutomationNum,Description,Autotrigger,ProcCodes,AutoAction,SheetDefNum,CommType,MessageContent,AptStatus,AppointmentTypeNum,PatStatus) VALUES
  (7003201,'Old rows: a note to the lab fee',0,'OR070',4,0,0,'The old rows lab fee is complete.',0,0,0),
  (7003202,'Old rows: a letter, form gone',0,'OR060',0,7999999,0,'',0,0,0),
  (7003203,'Old rows: a commlog, type gone',0,' OR060, ,GONE,',1,0,7999999,'',0,0,0),
  (7003204,'',0,'',7,0,0,'',0,7999999,0);
INSERT INTO automationcondition (AutomationConditionNum,AutomationNum,CompareField,Comparison,CompareString) VALUES
  (7003201,7003201,4,1,'0'),
  (7003202,7003202,4,2,'not a number'),
  (7003203,7999999,0,0,'');
INSERT INTO apptview (ApptViewNum,Description,ItemOrder,RowsPerIncr,ClinicNum) VALUES
  (7003201,'Old Rows View',900,1,7000001),
  (7003202,'',901,0,7999999),
  (7003203,'Old Rows View, empty',902,1,0);
INSERT INTO apptviewitem (ApptViewItemNum,ApptViewNum,OpNum,ProvNum,ElementDesc,ElementOrder,ApptFieldDefNum,PatFieldDefNum) VALUES
  (7003201,7003201,7000001,0,'',0,0,0),
  (7003202,7003201,7999999,0,'',0,0,0),
  (7003203,7003201,0,7999999,'',0,0,0),
  (7003204,7003201,0,7000001,'',0,0,0),
  (7003205,7003201,0,0,'PatientName',0,0,0),
  (7003206,7003201,0,0,'OldElement',1,0,0),
  (7003207,7003201,0,0,'',2,7999999,0),
  (7003208,7999999,7000001,0,'',0,0,0);
INSERT INTO userodapptview (UserodApptViewNum,UserNum,ClinicNum,ApptViewNum) VALUES
  (7003201,7000001,7000001,7003201),
  (7003202,7000001,7000001,7999999),
  (7003203,7999999,7000001,7003201),
  (7003204,7000001,7999999,7003203);
INSERT INTO covcat (CovCatNum,Description,DefaultPercent,CovOrder,IsHidden,EbenefitCat) VALUES
  (7003201,'Old Rows Coverage',-1,900,1,0),
  (7003202,'',101,900,1,0);
INSERT INTO covspan (CovSpanNum,CovCatNum,FromCode,ToCode) VALUES
  (7003201,7003201,'OR010','OR050'),
  (7003202,7003201,'OR050','OR010'),
  (7003203,7003202,'',''),
  (7003204,7999999,'OR060','OR060');
INSERT INTO drugmanufacturer (DrugManufacturerNum,ManufacturerName,ManufacturerCode) VALUES
  (7003201,'Old Rows Maker','ORM');
INSERT INTO vaccinedef (VaccineDefNum,CVXCode,VaccineName,DrugManufacturerNum) VALUES
  (7003201,'999','Old rows vaccine',7003201),
  (7003202,'','Old rows vaccine, maker gone',7999999);
INSERT INTO vaccinepat (VaccinePatNum,VaccineDefNum,DateTimeStart,DateTimeEnd,AdministeredAmt,DrugUnitNum,LotNumber,PatNum,Note,FilledCity,FilledST,CompletionStatus,AdministrationNoteCode,
  UserNum,ProvNumOrdering,ProvNumAdminister,DateExpire,RefusalReason,ActionCode,AdministrationRoute,AdministrationSite) VALUES
  (7003201,7003201,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,@day - INTERVAL 60 DAY + INTERVAL 545 MINUTE,0.5,0,'OLD-LOT',7003201,'','','',0,0,7000001,7000001,7000002,@day + INTERVAL 100 DAY,0,0,0,0),
  (7003202,7999999,NULL,NULL,0,7999999,'',7003201,'','','',2,0,7999999,7999999,7999999,'0001-01-01',0,0,0,0),
  (7003203,7003202,@day - INTERVAL 60 DAY,NULL,-1,0,'',7999999,'','','',0,0,0,0,0,'0001-01-01',0,2,0,0);
INSERT INTO vitalsign (VitalsignNum,PatNum,Height,Weight,BpSystolic,BpDiastolic,DateTaken,Documentation,WeightCode,HeightExamCode,WeightExamCode,BMIExamCode,EhrNotPerformedNum,PregDiseaseNum,BMIPercentile,Pulse) VALUES
  (7003201,7003201,68,160,120,80,@day - INTERVAL 60 DAY,'','','','','',0,0,-1,72),
  (7003202,7003201,0,0,0,0,@day - INTERVAL 60 DAY,'','','','','',0,0,-1,0),
  (7003203,7003201,6800,-1,80,120,@day + INTERVAL 400 DAY,'','','','','',7999999,7999999,200,-5),
  (7003204,7999999,68,160,120,80,@day - INTERVAL 60 DAY,'','','','','',0,0,-1,72);
INSERT INTO rxdef (RxDefNum,Drug,Sig,Disp,Refills,Notes,IsControlled,RxCui,IsProcRequired,PatientInstruction) VALUES
  (7003201,'Old rows medicine 500 mg','One tablet, three times a day','21','0','',0,0,0,''),
  (7003202,'','','','as needed','',1,7999999,1,''),
  (7003203,'Old rows medicine 500 mg','','','','A second one of this name',0,0,0,'');
INSERT INTO rxalert (RxAlertNum,RxDefNum,DiseaseDefNum,AllergyDefNum,MedicationNum,NotificationMsg,IsHighSignificance) VALUES
  (7003201,7003201,7999999,0,0,'',0),
  (7003202,7999999,0,7999999,0,'',1);

/* 33. One thing gone and all the rest in order: the patient of a procedure, an appointment, a statement and a payment plan; the code of a procedure, and what hangs on that procedure
   Met by: Procedures, Appointments, Ledger. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7003301,'Oldrow33','CodeGone',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7003301,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7003301,7999999,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 33 DAY + INTERVAL 540 MINUTE,'Filling',7000001,@day - INTERVAL 60 DAY),
  (7003302,7003301,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 33 DAY + INTERVAL 600 MINUTE,'',7000001,@day - INTERVAL 60 DAY),
  (7003303,7003301,2,'/XXXX/',7000014,7000001,'',7000001,@day - INTERVAL 60 DAY + INTERVAL 600 MINUTE,'',7000001,@day - INTERVAL 90 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7003301,7999999,0,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003302,7999999,7003301,@day - INTERVAL 60 DAY,100.0,'MO','15',1,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003303,7003301,7003303,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7999999,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003304,7003301,7003302,@day - INTERVAL 60 DAY,100.0,'MO','15',1,7000001,@day - INTERVAL 60 DAY,7000001,7999999,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01');
INSERT INTO statement (StatementNum,PatNum,DateSent,DateRangeFrom,DateRangeTo,Note,NoteBold,IsSent,StatementType,InsEst,BalTotal) VALUES
  (7003301,7999999,@day - INTERVAL 30 DAY,@day - INTERVAL 90 DAY,@day - INTERVAL 30 DAY,'','',1,'NotSet',0,100.0),
  (7003302,7003301,@day - INTERVAL 30 DAY,@day - INTERVAL 90 DAY,@day - INTERVAL 30 DAY,'','',1,'NotSet',0,100.0);
INSERT INTO statementprod (StatementProdNum,StatementNum,FKey,ProdType,LateChargeAdjNum,DocNum) VALUES
  (7003301,7003301,7003301,0,0,0),
  (7003302,7003302,7003303,0,0,0);
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,Note,CompletedAmt,PayAmt,NumberOfPayments,IsDynamic,ChargeFrequency,DatePayPlanStart) VALUES
  (7003301,7999999,7999999,@day - INTERVAL 50 DAY,'',100.0,50.0,2,0,3,@day - INTERVAL 50 DAY),
  (7003302,7003301,7003301,@day - INTERVAL 50 DAY,'',100.0,50.0,0,1,3,@day - INTERVAL 50 DAY);
INSERT INTO payplanlink (PayPlanLinkNum,PayPlanNum,LinkType,FKey,SecDateTEntry) VALUES
  (7003301,7003302,2,7003303,@day - INTERVAL 50 DAY);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Note,ProvNum,ClinicNum,ProcNum,SecDateTEntry,FKey,LinkType) VALUES
  (7003301,7003301,7999999,7999999,@day - INTERVAL 50 DAY,50.0,'',7000001,7000001,0,@day - INTERVAL 50 DAY,0,0),
  (7003302,7003301,7999999,7999999,@day - INTERVAL 20 DAY,50.0,'',7000001,7000001,0,@day - INTERVAL 50 DAY,0,0),
  (7003303,7003302,7003301,7003301,@day - INTERVAL 50 DAY,50.0,'',7000001,7000001,7003303,@day - INTERVAL 50 DAY,7003303,2);

/* 34. Tooth ranges in forms that the program does not write today, on completed and on planned procedures; two on claims that wait to be sent, one of them readable
   Met by: Procedures, Claims. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7003401,'Oldrow34','RangesComplete',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7003401,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02'),
  (7003402,'Oldrow34','RangesPlanned',0,'1980-05-03','102 Fictional Street','Ambervale','WA','98101','(206)555-0102',7003402,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02'),
  (7003403,'Oldrow34','RangeOnClaim',1,'1980-05-04','103 Fictional Street','Ambervale','WA','98101','(206)555-0103',7003403,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02'),
  (7003404,'Oldrow34','RangeUnreadable',0,'1980-05-05','104 Fictional Street','Ambervale','WA','98101','(206)555-0104',7003404,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7003403,7003403,1,0,7000001),
  (7003404,7003404,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ToothRange,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7003401,7003401,@day - INTERVAL 60 DAY,500.0,'','','20-18',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003402,7003401,@day - INTERVAL 60 DAY,500.0,'','','A-C',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003403,7003401,@day - INTERVAL 60 DAY,500.0,'','','332',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003404,7003401,@day - INTERVAL 60 DAY,500.0,'','','1718',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003405,7003401,@day - INTERVAL 60 DAY,500.0,'','','112',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003406,7003401,@day - INTERVAL 60 DAY,500.0,'','','123',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003407,7003401,@day - INTERVAL 60 DAY,500.0,'','','A-5',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003408,7003401,@day - INTERVAL 60 DAY,500.0,'','','1-4,2',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003409,7003401,@day - INTERVAL 60 DAY,500.0,'','','3, 4',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003410,7003401,@day - INTERVAL 60 DAY,500.0,'','',',,,',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003411,7003402,@day - INTERVAL 60 DAY,500.0,'','','20-18',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003412,7003402,@day - INTERVAL 60 DAY,500.0,'','','A-C',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003413,7003402,@day - INTERVAL 60 DAY,500.0,'','','332',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003414,7003402,@day - INTERVAL 60 DAY,500.0,'','','1718',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003415,7003402,@day - INTERVAL 60 DAY,500.0,'','','112',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003416,7003402,@day - INTERVAL 60 DAY,500.0,'','','123',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003417,7003402,@day - INTERVAL 60 DAY,500.0,'','','A-5',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003418,7003402,@day - INTERVAL 60 DAY,500.0,'','','1-4,2',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003419,7003402,@day - INTERVAL 60 DAY,500.0,'','','3, 4',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003420,7003402,@day - INTERVAL 60 DAY,500.0,'','',',,,',1,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,'0001-01-01'),
  (7003425,7003403,@day - INTERVAL 60 DAY,500.0,'','','1-4',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY),
  (7003426,7003404,@day - INTERVAL 60 DAY,500.0,'','','112',2,7000001,@day - INTERVAL 60 DAY,7000001,7000005,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,ClaimStatus,PlanNum,ProvTreat,ClaimFee,InsPayEst,ClaimNote,ClaimType,ProvBill,PatRelat,ClinicNum,AttachedFlags,AttachmentID,
  InsSubNum,ClaimIdentifier,SecDateEntry) VALUES
  (7003425,7003403,@day - INTERVAL 60 DAY,'W',7000001,7000001,500.0,400.0,'','P',7000001,0,7000001,'','',7000001,'7003403/7003425',@day - INTERVAL 60 DAY),
  (7003426,7003404,@day - INTERVAL 60 DAY,'W',7000001,7000001,500.0,400.0,'','P',7000001,0,7000001,'','',7000001,'7003404/7003426',@day - INTERVAL 60 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,ClaimPaymentNum,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7003425,7003425,7003425,7003403,7000001,500.0,400.0,0,0,0,7000001,@day - INTERVAL 60 DAY,'OR050',-1.0,400.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,400.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY),
  (7003426,7003426,7003426,7003404,7000001,500.0,400.0,0,0,0,7000001,@day - INTERVAL 60 DAY,'OR050',-1.0,400.0,@day - INTERVAL 60 DAY,'0001-01-01',0.0,-1.0,400.0,-1.0,-1.0,-1.0,-1.0,7000001,7000001,@day - INTERVAL 60 DAY);

/* 35. ClinicNum -1 where blocks 03, 15, 22 and 26 have none: claims and what is paid on them, payments, payment plans, the history of appointments, cards, schedules, prescriptions, sheets
   Met by: Claims, Ledger, Appointments, Clinical, Forms. */
INSERT INTO patient (PatNum,LName,FName,Gender,Birthdate,Address,City,State,Zip,HmPhone,Guarantor,PriProv,BillingType,AddrNote,FamFinUrgNote,
  DateFirstVisit,ClinicNum,Title,SecDateEntry) VALUES
  (7003501,'Oldrow35','ClinicNegative',1,'1980-05-02','101 Fictional Street','Ambervale','WA','98101','(206)555-0101',7003501,7000001,7000010,'','','2015-03-02',7000001,'','2015-03-02');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES
  (7003501,7003501,1,0,7000001);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,CodeMod1,CodeMod2,CodeMod3,
  CodeMod4,RevCode,UnitQty,DateTP,SecDateEntry,DateComplete) VALUES
  (7003501,7003501,@day - INTERVAL 60 DAY,100.0,'MO','14',2,7000001,@day - INTERVAL 60 DAY,7000001,7000002,'','','','','',1,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY,@day - INTERVAL 60 DAY);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,InsPayAmt,ClaimNote,ClaimType,ProvBill,PatRelat,ClinicNum,
  AttachedFlags,AttachmentID,InsSubNum,ClaimIdentifier,SecDateEntry,DateSentOrig) VALUES
  (7003501,7003501,@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY,'R',@day - INTERVAL 20 DAY,7000001,7000001,100.0,80.0,80.0,'','P',7000001,0,-1,'','',7000001,'7003501/7003501',@day - INTERVAL 60 DAY,@day - INTERVAL 59 DAY);
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckAmt,CheckNum,BankBranch,ClinicNum,CarrierName,PayType) VALUES
  (7003501,@day - INTERVAL 20 DAY,80.0,'35001','',-1,'Old Rows Insurance',7000022);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,ClaimPaymentNum,PlanNum,DateCP,CodeSent,AllowedOverride,BaseEst,
  ProcDate,DateEntry,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,
  SecDateEntry) VALUES
  (7003501,7003501,7003501,7003501,7000001,100.0,80.0,1,80.0,7003501,7000001,@day - INTERVAL 20 DAY,'OR020',-1.0,80.0,@day - INTERVAL 60 DAY,@day - INTERVAL 20 DAY,0.0,-1.0,80.0,-1.0,-1.0,-1.0,-1.0,-1,7000001,@day - INTERVAL 60 DAY);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,PatNum,ClinicNum,DateEntry) VALUES
  (7003501,7000012,@day - INTERVAL 30 DAY,20.0,'101',7003501,-1,@day - INTERVAL 30 DAY);
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,DatePay,ProcNum,DateEntry,ClinicNum) VALUES
  (7003501,20.0,7003501,@day - INTERVAL 30 DAY,7003501,7000001,@day - INTERVAL 30 DAY,7003501,@day - INTERVAL 30 DAY,7000001);
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,Note,CompletedAmt,PayAmt,NumberOfPayments,DatePayPlanStart) VALUES
  (7003501,7003501,7003501,@day - INTERVAL 50 DAY,'',50.0,50.0,1,@day - INTERVAL 50 DAY);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Note,ProvNum,ClinicNum,SecDateTEntry) VALUES
  (7003501,7003501,7003501,7003501,@day - INTERVAL 50 DAY,50.0,'',7000001,-1,@day - INTERVAL 50 DAY);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum,SecDateTEntry) VALUES
  (7003501,7003501,1,'/XXXX/',7000014,7000001,'',7000001,@day + INTERVAL 33 DAY + INTERVAL 660 MINUTE,'',7000001,@day - INTERVAL 60 DAY);
INSERT INTO histappointment (HistApptNum,HistUserNum,HistDateTStamp,HistApptAction,AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,ProvNum,AptDateTime,ClinicNum,SecDateTEntry) VALUES
  (7003501,7000001,@day - INTERVAL 60 DAY + INTERVAL 540 MINUTE,0,7003501,7003501,1,'/XXXX/',7000014,7000001,7000001,@day + INTERVAL 33 DAY + INTERVAL 660 MINUTE,-1,@day - INTERVAL 60 DAY);
INSERT INTO creditcard (CreditCardNum,PatNum,Address,Zip,XChargeToken,CCNumberMasked,CCExpiration,PayPlanNum,Procedures,ClinicNum) VALUES
  (7003501,7003501,'','','','XXXXXXXXXXXX1235','2019-01-31',0,'',-1);
INSERT INTO schedule (ScheduleNum,SchedDate,StartTime,StopTime,SchedType,ProvNum,Note,ClinicNum) VALUES
  (7003501,@day + INTERVAL 39 DAY,'08:00:00','12:00:00',1,7000001,'',-1);
INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,Sig,Disp,Refills,ProvNum,ClinicNum,UserNum) VALUES
  (7003501,7003501,@day - INTERVAL 60 DAY,'Synthetic tablet','1 a day','10','0',7000001,-1,7000001);
INSERT INTO sheet (SheetNum,SheetType,PatNum,DateTimeSheet,FontSize,FontName,Width,Height,InternalNote,Description,ClinicNum) VALUES
  (7003501,6,7003501,@day - INTERVAL 10 DAY + INTERVAL 540 MINUTE,9.0,'Arial',850,1100,'','Old rows sheet',-1);

/* 36. NULL where a new row has a number: the place of an insurance filing code in its list
   Met by: Insurance setup. */
INSERT INTO insfilingcode (InsFilingCodeNum,Descript,EclaimCode,ItemOrder) VALUES
  (7003601,'Old rows filing code','',NULL);

/* The rows by the name of their kind, so that an action of the trial can ask for "a procedure with a zero date" (KeyNum is the primary key).
   The table is the trial's: no database of the program has it, and the comparison leaves it out. */
CREATE TABLE openpms_trial_row (
  Kind varchar(60) NOT NULL,
  TableName varchar(60) NOT NULL,
  KeyNum bigint(20) NOT NULL,
  PRIMARY KEY (Kind,TableName,KeyNum)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
INSERT INTO openpms_trial_row (Kind,TableName,KeyNum) VALUES
  ('zero-date','patient',7000101),
  ('zero-date','patientnote',7000101),
  ('zero-date','appointment',7000110),
  ('zero-date','procedurelog',7000110),
  ('zero-date','procedurelog',7000111),
  ('zero-date','procnote',7000110),
  ('zero-date','claim',7000110),
  ('zero-date','claimproc',7000110),
  ('zero-date','paysplit',7000110),
  ('zero-date','adjustment',7000110),
  ('zero-date','recall',7000110),
  ('zero-date','commlog',7000110),
  ('zero-date','statement',7000110),
  ('zero-date','treatplan',7000110),
  ('zero-date','proctp',7000110),
  ('zero-date','task',7000110),
  ('zero-date','document',7000110),
  ('zero-date','rxpat',7000110),
  ('zero-date','emailmessage',7000110),
  ('zero-date','medicationpat',7000110),
  ('zero-date','refattach',7000110),
  ('zero-date','perioexam',7000110),
  ('zero-date','securitylog',7000110),
  ('zero-date','patplan',7000101),
  ('no-date','patient',7000102),
  ('no-date','appointment',7000120),
  ('no-date','procedurelog',7000120),
  ('no-date','procedurelog',7000121),
  ('no-date','procnote',7000120),
  ('no-date','claim',7000120),
  ('no-date','claimproc',7000120),
  ('no-date','recall',7000120),
  ('no-date','commlog',7000120),
  ('no-date','statement',7000120),
  ('no-date','treatplan',7000120),
  ('no-date','task',7000120),
  ('no-date','document',7000120),
  ('null-text','patient',7000201),
  ('null-text','patientnote',7000201),
  ('null-text','appointment',7000201),
  ('null-text','procedurelog',7000201),
  ('null-text','procedurelog',7000202),
  ('null-text','procnote',7000201),
  ('null-text','patplan',7000201),
  ('null-text','insplan',7000201),
  ('null-text','benefit',7000201),
  ('null-text','claim',7000201),
  ('null-text','claimproc',7000201),
  ('null-text','claimpayment',7000201),
  ('null-text','payment',7000201),
  ('null-text','adjustment',7000201),
  ('null-text','payplan',7000201),
  ('null-text','payplancharge',7000201),
  ('null-text','recall',7000201),
  ('null-text','commlog',7000201),
  ('null-text','treatplan',7000201),
  ('null-text','proctp',7000201),
  ('null-text','task',7000201),
  ('null-text','tasklist',7000201),
  ('null-text','statement',7000201),
  ('null-text','document',7000201),
  ('null-text','sheet',7000201),
  ('null-text','sheetfield',7000201),
  ('null-text','medicationpat',7000201),
  ('null-text','disease',7000201),
  ('null-text','rxpat',7000201),
  ('null-text','popup',7000201),
  ('null-text','patfield',7000201),
  ('null-text','toothinitial',7000201),
  ('null-text','emailmessage',7000201),
  ('null-text','securitylog',7000201),
  ('null-text','repeatcharge',7000201),
  ('null-text','refattach',7000201),
  ('null-text','clockevent',7000201),
  ('provider-gone','patient',7000301),
  ('provider-gone','appointment',7000301),
  ('provider-gone','procedurelog',7000301),
  ('provider-gone','rxpat',7000301),
  ('provider-gone','medicationpat',7000301),
  ('provider-gone','operatory',7000301),
  ('provider-zero','patient',7000302),
  ('provider-zero','appointment',7000302),
  ('provider-zero','procedurelog',7000304),
  ('clinic-gone','patient',7000301),
  ('clinic-gone','appointment',7000301),
  ('clinic-gone','procedurelog',7000301),
  ('clinic-gone','rxpat',7000301),
  ('clinic-gone','operatory',7000301),
  ('clinic-negative','patient',7000303),
  ('clinic-negative','appointment',7000304),
  ('clinic-negative','procedurelog',7000306),
  ('operatory-gone','appointment',7000301),
  ('patient-gone','appointment',7000303),
  ('patient-gone','procedurelog',7000305),
  ('patient-gone','popup',7000301),
  ('patient-gone','recall',7000302),
  ('appointment-gone','procedurelog',7000301),
  ('appointment-gone','labcase',7000301),
  ('procedure-code-gone','procedurelog',7000302),
  ('procedure-code-zero','procedurelog',7000303),
  ('procedure-gone','procnote',7000301),
  ('procedure-gone','refattach',7000301),
  ('procedure-gone','rxpat',7000301),
  ('definition-gone','patient',7000301),
  ('definition-gone','appointment',7000301),
  ('definition-gone','appointment',7000305),
  ('definition-gone','procedurelog',7000301),
  ('definition-gone','recall',7000301),
  ('list-entry-gone','refattach',7000301),
  ('list-entry-gone','disease',7000301),
  ('list-entry-gone','allergy',7000301),
  ('list-entry-gone','medicationpat',7000301),
  ('list-entry-gone','labcase',7000301),
  ('list-entry-gone','recall',7000301),
  ('list-entry-gone','patfield',7000301),
  ('list-entry-gone','medication',7000302),
  ('not-on-the-list','medicationpat',7000302),
  ('deleted-procedure','procedurelog',7000401),
  ('deleted-procedure-in-use','procedurelog',7000403),
  ('deleted-procedure-in-use','paysplit',7000401),
  ('deleted-procedure-in-use','adjustment',7000401),
  ('deleted-procedure-in-use','claimproc',7000401),
  ('deleted-procedure-in-use','claimproc',7000402),
  ('deleted-procedure-in-use','treatplanattach',7000401),
  ('deleted-procedure-in-use','proctp',7000401),
  ('deleted-procedure-in-use','procnote',7000401),
  ('deleted-procedure-in-use','payplanlink',7000401),
  ('deleted-procedure-in-use','payplancharge',7000401),
  ('patplan-without-inssub','patplan',7000501),
  ('patplan-without-inssub','patplan',7000502),
  ('inssub-without-plan','inssub',7000501),
  ('inssub-without-plan','inssub',7000504),
  ('inssub-without-plan','patplan',7000503),
  ('inssub-without-subscriber','inssub',7000502),
  ('plan-without-carrier','insplan',7000502),
  ('plan-without-carrier','insplan',7000503),
  ('plan-gone','claim',7000501),
  ('plan-gone','claim',7000504),
  ('plan-gone','claimproc',7000501),
  ('plan-gone','claimproc',7000507),
  ('plan-gone','benefit',7000501),
  ('plan-gone','substitutionlink',7000501),
  ('plan-of-another-inssub','claimproc',7000504),
  ('claim-gone','claimproc',7000502),
  ('claim-gone','claimattach',7000501),
  ('procedure-gone','claimproc',7000503),
  ('procedure-gone','claimsnapshot',7000501),
  ('claimpayment-gone','claimproc',7000505),
  ('patient-gone','claim',7000503),
  ('patient-gone','claimproc',7000506),
  ('patient-gone','patplan',7000507),
  ('patient-gone','inspending',7000501),
  ('patplan-gone','benefit',7000502),
  ('patplan-gone','insverify',7000501),
  ('claimpayment-without-claims','claimpayment',7000501),
  ('guarantor-is-a-dependant','patient',7000603),
  ('guarantor-is-a-dependant','patient',7000611),
  ('guarantor-gone','patient',7000604),
  ('guarantor-zero','patient',7000605),
  ('guarantor-deleted','patient',7000607),
  ('guarantors-of-each-other','patient',7000608),
  ('guarantors-of-each-other','patient',7000609),
  ('super-family-head-gone','patient',7000610),
  ('hidden-in-use','patient',7000701),
  ('hidden-in-use','patplan',7000701),
  ('hidden-in-use','appointment',7000701),
  ('hidden-in-use','procedurelog',7000701),
  ('hidden-in-use','procedurelog',7000702),
  ('hidden-in-use','adjustment',7000701),
  ('hidden-in-use','payment',7000701),
  ('hidden-in-use','paysplit',7000701),
  ('hidden-in-use','claim',7000701),
  ('hidden-in-use','claimproc',7000701),
  ('hidden-in-use','commlog',7000701),
  ('hidden-in-use','document',7000701),
  ('hidden-in-use','medicationpat',7000701),
  ('hidden-in-use','allergy',7000701),
  ('hidden-in-use','disease',7000701),
  ('hidden-in-use','refattach',7000701),
  ('hidden-in-use','labcase',7000701),
  ('hidden-in-use','schedule',7000701),
  ('hidden-in-use','scheduleop',7000701),
  ('hidden-in-use','clockevent',7000701),
  ('patient-non-patient','patient',7000801),
  ('patient-non-patient','appointment',7000801),
  ('patient-inactive','patient',7000802),
  ('patient-inactive','appointment',7000802),
  ('patient-archived','patient',7000803),
  ('patient-archived','appointment',7000803),
  ('patient-deleted','patient',7000804),
  ('patient-deleted','appointment',7000804),
  ('patient-deceased','patient',7000805),
  ('patient-deceased','appointment',7000805),
  ('patient-prospective','patient',7000806),
  ('patient-prospective','appointment',7000806),
  ('merged-away','patient',7000811),
  ('merged-away','patient',7000812),
  ('merged-away','patient',7000813),
  ('merged-away','patient',7000814),
  ('merged-away','procedurelog',7000811),
  ('merged-away','commlog',7000811),
  ('merged-away','patientlink',7000801),
  ('merged-away','patientlink',7000802),
  ('merged-away','patientlink',7000803),
  ('merged-into','patient',7000810),
  ('clone','patient',7000815),
  ('clone','patientlink',7000805),
  ('old-value','patient',7000901),
  ('old-value','schedule',7000901),
  ('old-value','appointment',7000901),
  ('old-value','appointment',7000905),
  ('old-value','insplan',7000901),
  ('old-value','claim',7000901),
  ('old-value','procedurelog',7000905),
  ('old-value','tasklist',7000901),
  ('old-value','tasklist',7000902),
  ('old-value','task',7000901),
  ('old-value','task',7000902),
  ('old-value','fee',7000901),
  ('old-value','emailmessage',7000901),
  ('old-value','commlog',7000901),
  ('planned-without-place','appointment',7001001),
  ('planned-without-place','appointment',7001002),
  ('planned-twice-scheduled','appointment',7001004),
  ('planned-twice-scheduled','appointment',7001005),
  ('complete-without-procedures','appointment',7001010),
  ('complete-with-open-procedure','appointment',7001011),
  ('scheduled-with-complete-procedure','appointment',7001012),
  ('without-pattern','appointment',7001020),
  ('without-pattern','appointment',7001021),
  ('strange-pattern','appointment',7001026),
  ('over-midnight','appointment',7001022),
  ('scheduled-without-date','appointment',7001023),
  ('scheduled-without-operatory','appointment',7001025),
  ('scheduled-in-the-past','appointment',7001028),
  ('overlapping','appointment',7001030),
  ('overlapping','appointment',7001031),
  ('on-another-patients-appointment','procedurelog',7001020),
  ('signature-valid','procnote',7001101),
  ('signature-valid','procnote',7001102),
  ('signature-valid','treatplan',7001101),
  ('signature-valid','treatplan',7001102),
  ('signature-valid','commlog',7001101),
  ('signature-valid','sheet',7001101),
  ('signature-over-windows-line-ends','procnote',7001103),
  ('signature-over-windows-line-ends','procnote',7001104),
  ('signature-broken','procnote',7001105),
  ('signature-typed','procnote',7001106),
  ('signature-topaz','procnote',7001107),
  ('signature-topaz','commlog',7001102),
  ('signature-topaz','sheet',7001102),
  ('signature-second-signer','procnote',7001108),
  ('double','claimproc',7001201),
  ('double','claimproc',7001202),
  ('double','claimproc',7001203),
  ('double','recall',7001201),
  ('double','recall',7001202),
  ('double','insverify',7001201),
  ('double','insverify',7001202),
  ('double','fee',7001201),
  ('double','fee',7001202),
  ('double','userodpref',7001201),
  ('double','userodpref',7001202),
  ('double','patfield',7001201),
  ('double','patfield',7001202),
  ('double','benefit',7001201),
  ('double','benefit',7001202),
  ('double','periomeasure',7001201),
  ('double','periomeasure',7001202),
  ('double','toothinitial',7001201),
  ('double','toothinitial',7001202),
  ('double','treatplanattach',7001201),
  ('double','treatplanattach',7001202),
  ('double','refattach',7001201),
  ('double','refattach',7001202),
  ('double','schedule',7001201),
  ('double','schedule',7001202),
  ('double','computerpref',7001201),
  ('double','computerpref',7001202),
  ('double','usergroupattach',7001201),
  ('double','usergroupattach',7001202),
  ('double','userclinic',7001201),
  ('double','userclinic',7001202),
  ('double','carrier',7001201),
  ('double','employer',7001201),
  ('double','patient',7001204),
  ('double','patient',7001205),
  ('double','zipcode',7001201),
  ('double','zipcode',7001202),
  ('double','alertsub',7001201),
  ('double','alertsub',7001202),
  ('same-ordinal','patplan',7001201),
  ('same-ordinal','patplan',7001202),
  ('ordinal-from-two','patplan',7001204),
  ('ordinal-zero','patplan',7001205),
  ('text-special','patient',7001301),
  ('text-special','patient',7001302),
  ('text-special','patientnote',7001301),
  ('text-special','appointment',7001301),
  ('text-special','procedurelog',7001301),
  ('text-special','procnote',7001301),
  ('text-special','commlog',7001301),
  ('text-special','task',7001301),
  ('text-special','carrier',7001301),
  ('text-special','insplan',7001301),
  ('text-special','inssub',7001301),
  ('text-special','patplan',7001301),
  ('text-special','claim',7001301),
  ('text-special','claimproc',7001301),
  ('text-special','emailmessage',7001301),
  ('text-special','procedurecode',7001301),
  ('text-special','sheet',7001301),
  ('text-special','sheetfield',7001301),
  ('text-special','pharmacy',7001301),
  ('text-empty','patient',7001303),
  ('text-empty','commlog',7001302),
  ('text-long','patient',7001304),
  ('text-long','commlog',7001303),
  ('text-control-character','commlog',7001304),
  ('many-decimals','patient',7001401),
  ('many-decimals','procedurelog',7001401),
  ('many-decimals','procedurelog',7001404),
  ('many-decimals','payment',7001402),
  ('many-decimals','adjustment',7001401),
  ('many-decimals','claim',7001401),
  ('many-decimals','claimproc',7001401),
  ('many-decimals','claimproc',7001402),
  ('negative-fee','procedurelog',7001403),
  ('splits-do-not-add-up','payment',7001401),
  ('splits-do-not-add-up','payment',7001406),
  ('payment-without-split','payment',7001404),
  ('negative-payment','payment',7001405),
  ('income-transfer','payment',7001403),
  ('write-off-above-fee','claimproc',7001401),
  ('negative-write-off','claimproc',7001402),
  ('paid-above-fee','claimproc',7001403),
  ('check-does-not-add-up','claimpayment',7001401),
  ('check-does-not-add-up','deposit',7001401),
  ('empty-deposit','deposit',7001402),
  ('procedure-gone','paysplit',7001501),
  ('procedure-gone','adjustment',7001501),
  ('split-of-itself','paysplit',7001502),
  ('payplan-gone','paysplit',7001503),
  ('payplan-gone','paysplit',7001504),
  ('unearned-on-a-procedure','paysplit',7001505),
  ('unearned-not-in-account','paysplit',7001515),
  ('unearned-not-in-account','paysplit',7001516),
  ('payment-gone','paysplit',7001508),
  ('payment-zero','paysplit',7001509),
  ('patient-gone','payment',7001502),
  ('patient-gone','paysplit',7001510),
  ('patient-gone','adjustment',7001502),
  ('patient-gone','statement',7001502),
  ('transfer-not-zero','payment',7001503),
  ('future-date','payment',7001504),
  ('clinic-negative','paysplit',7001511),
  ('clinic-negative','adjustment',7001501),
  ('code-gone','creditcard',7001501),
  ('code-gone','repeatcharge',7001501),
  ('claim-unsent','claim',7001601),
  ('claim-held','claim',7001602),
  ('claim-waiting','claim',7001603),
  ('claim-probably-sent','claim',7001604),
  ('claim-sent','claim',7001605),
  ('claim-received','claim',7001606),
  ('claim-secondary','claim',7001607),
  ('claim-predetermination','claim',7001608),
  ('claim-predetermination','claim',7001609),
  ('claim-other','claim',7001610),
  ('claim-capitation','claim',7001611),
  ('claim-supplemental','claim',7001612),
  ('claim-rows-disagree','claim',7001620),
  ('claim-rows-disagree','claim',7001621),
  ('claim-rows-disagree','claim',7001624),
  ('claim-rows-disagree','claim',7001625),
  ('claim-rows-disagree','claim',7001626),
  ('claim-rows-disagree','claim',7001627),
  ('claim-rows-disagree','claim',7001628),
  ('claim-without-dates','claim',7001622),
  ('claim-without-dates','claim',7001631),
  ('claim-total-payment','claim',7001623),
  ('claim-without-rows','claim',7001629),
  ('claim-without-status','claim',7001630),
  ('claim-partly-paid','claim',7001633),
  ('claim-resent','claim',7001635),
  ('another-patients-row','claimproc',7001652),
  ('payplan-static','payplan',7001701),
  ('payplan-dynamic','payplan',7001704),
  ('payplan-closed','payplan',7001703),
  ('payplan-insurance','payplan',7001705),
  ('guarantor-gone','payplan',7001702),
  ('patient-gone','payplan',7001706),
  ('payplan-gone','payplancharge',7001706),
  ('payplan-gone','payplanlink',7001703),
  ('provider-gone','payplancharge',7001707),
  ('provider-zero','payplancharge',7001705),
  ('procedure-gone','payplancharge',7001710),
  ('procedure-gone','payplanlink',7001701),
  ('active-twice','treatplan',7001801),
  ('active-twice','treatplan',7001802),
  ('without-rows','treatplan',7001803),
  ('without-rows','treatplan',7001804),
  ('patient-gone','treatplan',7001805),
  ('plan-gone','treatplanattach',7001805),
  ('plan-gone','proctp',7001801),
  ('plan-gone','treatplandecline',7001801),
  ('plan-zero','proctp',7001802),
  ('procedure-gone','treatplanattach',7001804),
  ('procedure-gone','proctp',7001803),
  ('planned-in-no-plan','procedurelog',7001802),
  ('complete-in-a-plan','treatplanattach',7001803),
  ('tooth-empty','procedurelog',7001901),
  ('tooth-invalid','procedurelog',7001902),
  ('tooth-invalid','procedurelog',7001903),
  ('tooth-invalid','procedurelog',7001904),
  ('tooth-invalid','procedurelog',7001905),
  ('tooth-invalid','procedurelog',7001910),
  ('quadrant-empty','procedurelog',7001906),
  ('units-zero','procedurelog',7001908),
  ('future-date','procedurelog',7001912),
  ('status-zero','procedurelog',7001913),
  ('locked','procedurelog',7001914),
  ('group-note','procedurelog',7001916),
  ('procedure-gone','procgroupitem',7001902),
  ('procedure-gone','procgroupitem',7001903),
  ('procedure-gone','orthoproclink',7001901),
  ('invalid-measurement','periomeasure',7001901),
  ('exam-gone','periomeasure',7001902),
  ('invalid-drawing','toothinitial',7001903),
  ('invalid-code','procedurecode',7001901),
  ('invalid-code','procedurecode',7001902),
  ('interval-zero','recall',7002001),
  ('dates-disagree','recall',7002002),
  ('disabled','recall',7002003),
  ('type-zero','recall',7002004),
  ('list-in-a-circle','tasklist',7002101),
  ('list-in-a-circle','tasklist',7002102),
  ('list-in-a-circle','tasklist',7002103),
  ('list-in-a-circle','task',7002102),
  ('list-gone','tasklist',7002104),
  ('list-gone','task',7002101),
  ('done-without-time','task',7002103),
  ('open-with-finish-time','task',7002104),
  ('patient-gone','task',7002105),
  ('appointment-gone','task',7002106),
  ('list-archived','tasklist',7002105),
  ('list-archived','task',7002107),
  ('task-gone','tasknote',7002101),
  ('task-gone','taskunread',7002101),
  ('task-gone','taskancestor',7002102),
  ('user-gone','task',7002108),
  ('user-gone','tasknote',7002102),
  ('user-gone','taskunread',7002102),
  ('user-gone','tasksubscription',7002101),
  ('patient-gone','smstomobile',7002201),
  ('patient-gone','emailmessage',7002201),
  ('patient-gone','commlog',7002202),
  ('patient-zero','smsfrommobile',7002201),
  ('patient-zero','commlog',7002201),
  ('several-addresses','patient',7002201),
  ('file-gone','emailmessage',7002202),
  ('file-gone','emailattach',7002201),
  ('category-gone','document',7002302),
  ('category-gone','mount',7002302),
  ('category-zero','document',7002301),
  ('file-name-empty','document',7002302),
  ('mount-gone','document',7002303),
  ('mount-gone','mountitem',7002303),
  ('patient-gone','document',7002304),
  ('place-used-twice','mountitem',7002301),
  ('picture-in-the-database','document',7002306),
  ('without-fields','sheet',7002401),
  ('without-fields','eform',7002401),
  ('definition-gone','sheet',7002402),
  ('form-gone','sheetfield',7002403),
  ('form-gone','eformfield',7002401),
  ('not-finished','sheet',7002405),
  ('user-without-group','userod',7002501),
  ('user-without-group','userod',7002502),
  ('restricted-without-clinic','userod',7002503),
  ('same-user-name','userod',7002504),
  ('same-user-name','userod',7002505),
  ('empty-user-name','userod',7002507),
  ('group-gone','usergroupattach',7002501),
  ('group-gone','grouppermission',7002501),
  ('grant-twice','grouppermission',7002504),
  ('grant-twice','grouppermission',7002505),
  ('many-days','grouppermission',7002503),
  ('user-gone','usergroupattach',7002502),
  ('user-gone','userclinic',7002502),
  ('user-gone','userodpref',7002501),
  ('user-gone','securitylog',7002501),
  ('without-end','clockevent',7002601),
  ('end-before-start','clockevent',7002602),
  ('future-date','clockevent',7002603),
  ('employee-gone','clockevent',7002604),
  ('employee-gone','timeadjust',7002602),
  ('employee-gone','timecardrule',7002601),
  ('over-midnight','clockevent',7002605),
  ('overlapping','payperiod',7002601),
  ('overlapping','payperiod',7002602),
  ('supplier-gone','supply',7002701),
  ('supplier-gone','supplyorder',7002701),
  ('same-place','supply',7002703),
  ('same-place','supply',7002704),
  ('double','supplyorderitem',7002703),
  ('double','supplyorderitem',7002704),
  ('supply-gone','supplyorderitem',7002701),
  ('supply-gone','dispsupply',7002701),
  ('order-gone','supplyorderitem',7002705),
  ('not-placed','supplyorder',7002702),
  ('equipment-gone','maintitem',7002701),
  ('out-of-balance','transaction',7002801),
  ('without-entries','transaction',7002802),
  ('transaction-gone','journalentry',7002803),
  ('account-gone','journalentry',7002804),
  ('hidden','account',7002801),
  ('future-date','transaction',7002803),
  ('discount-plan-gone','discountplansub',7002901),
  ('discount-plan-gone','discountplan',7002901),
  ('discount-plan-ended','discountplansub',7002902),
  ('double','discountplansub',7002903),
  ('double','discountplansub',7002904),
  ('phone-odd','patient',7003001),
  ('phone-odd','patient',7003002),
  ('phone-odd','phonenumber',7003002),
  ('phone-odd','phonenumber',7003005),
  ('birthdate-odd','patient',7003001),
  ('birthdate-odd','patient',7003002),
  ('email-invalid','patient',7003001),
  ('no-birthdate','patient',7003003),
  ('hl7-pending','hl7msg',7003101),
  ('hl7-patient-gone','hl7msg',7003102),
  ('zero-date','payment',7000110),
  ('zero-date','screen',7000901),
  ('zero-date','payplan',7001706),
  ('zero-date','vitalsign',7001901),
  ('zero-date','smstomobile',7002202),
  ('zero-date','mount',7002302),
  ('zero-date','sheet',7002404),
  ('zero-date','userod',7002506),
  ('zero-date','clockevent',7002607),
  ('zero-date','dispsupply',7002701),
  ('zero-date','supplyneeded',7002701),
  ('statement-product','statementprod',7003201),
  ('product-gone','statementprod',7003202),
  ('statement-gone','statementprod',7003203),
  ('late-charge-gone','statementprod',7003204),
  ('product-gone','statementprod',7003205),
  ('statement-zero','statementprod',7003206),
  ('in-several-visits','procmultivisit',7003201),
  ('in-several-visits','procmultivisit',7003202),
  ('visits-disagree','procmultivisit',7003203),
  ('procedure-gone','procmultivisit',7003204),
  ('visits-without-group','procmultivisit',7003205),
  ('file-name-empty','eobattach',7003201),
  ('file-gone','eobattach',7003202),
  ('claimpayment-gone','eobattach',7003203),
  ('picture-in-the-database','eobattach',7003204),
  ('lab','labpanel',7003201),
  ('patient-gone','labpanel',7003202),
  ('lab','labresult',7003201),
  ('lab-empty','labresult',7003202),
  ('lab-gone','labresult',7003203),
  ('lab','medlab',7003201),
  ('patient-zero','medlab',7003202),
  ('patient-gone','medlab',7003203),
  ('lab','medlabspecimen',7003201),
  ('lab-gone','medlabspecimen',7003202),
  ('lab','medlabresult',7003201),
  ('invalid-code','medlabresult',7003202),
  ('lab-gone','medlabresult',7003203),
  ('insurance-log','inseditlog',7003201),
  ('benefit-gone','inseditlog',7003202),
  ('insurance-log','inseditlog',7003203),
  ('plan-gone','inseditlog',7003204),
  ('without-field','inseditlog',7003205),
  ('prompt','autonotecontrol',7003201),
  ('prompt-without-options','autonotecontrol',7003202),
  ('note-with-prompts','autonote',7003201),
  ('category-gone','autonote',7003202),
  ('name-empty','autonote',7003203),
  ('double','autonote',7003201),
  ('double','autonote',7003204),
  ('automation','automation',7003201),
  ('form-gone','automation',7003202),
  ('definition-gone','automation',7003203),
  ('appointment-type-gone','automation',7003204),
  ('automation','automationcondition',7003201),
  ('invalid-value','automationcondition',7003202),
  ('automation-gone','automationcondition',7003203),
  ('view','apptview',7003201),
  ('name-empty','apptview',7003202),
  ('view-without-items','apptview',7003203),
  ('operatory-gone','apptviewitem',7003202),
  ('provider-gone','apptviewitem',7003203),
  ('old-value','apptviewitem',7003206),
  ('definition-gone','apptviewitem',7003207),
  ('view-gone','apptviewitem',7003208),
  ('view-of-a-user','userodapptview',7003201),
  ('view-gone','userodapptview',7003202),
  ('double','userodapptview',7003201),
  ('double','userodapptview',7003202),
  ('user-gone','userodapptview',7003203),
  ('clinic-gone','userodapptview',7003204),
  ('percent-odd','covcat',7003201),
  ('percent-odd','covcat',7003202),
  ('span','covspan',7003201),
  ('span-backwards','covspan',7003202),
  ('span-empty','covspan',7003203),
  ('category-gone','covspan',7003204),
  ('vaccine','vaccinedef',7003201),
  ('definition-gone','vaccinedef',7003202),
  ('vaccine','vaccinepat',7003201),
  ('definition-gone','vaccinepat',7003202),
  ('patient-gone','vaccinepat',7003203),
  ('measurement','vitalsign',7003201),
  ('measurement-zero','vitalsign',7003202),
  ('invalid-measurement','vitalsign',7003203),
  ('patient-gone','vitalsign',7003204),
  ('medicine','rxdef',7003201),
  ('name-empty','rxdef',7003202),
  ('double','rxdef',7003201),
  ('double','rxdef',7003203),
  ('definition-gone','rxalert',7003201),
  ('medicine-gone','rxalert',7003202),
  ('only-patient-gone','procedurelog',7003301),
  ('only-patient-gone','procedurelog',7003302),
  ('only-patient-gone','appointment',7003301),
  ('only-patient-gone','statement',7003301),
  ('only-patient-gone','payplan',7003301),
  ('only-patient-gone','payplancharge',7003301),
  ('only-code-gone','procedurelog',7003303),
  ('only-code-gone','procedurelog',7003304),
  ('with-a-gone-code','appointment',7003302),
  ('with-a-gone-code','appointment',7003303),
  ('with-a-gone-code','statement',7003302),
  ('with-a-gone-code','payplan',7003302),
  ('tooth-range-backwards','procedurelog',7003401),
  ('tooth-range-backwards-planned','procedurelog',7003411),
  ('tooth-range-letters-only','procedurelog',7003402),
  ('tooth-range-letters-only-planned','procedurelog',7003412),
  ('tooth-range-run-together-332','procedurelog',7003403),
  ('tooth-range-run-together-332-planned','procedurelog',7003413),
  ('tooth-range-run-together-1718','procedurelog',7003404),
  ('tooth-range-run-together-1718-planned','procedurelog',7003414),
  ('tooth-range-run-together-112','procedurelog',7003405),
  ('tooth-range-run-together-112-planned','procedurelog',7003415),
  ('tooth-range-run-together-123','procedurelog',7003406),
  ('tooth-range-run-together-123-planned','procedurelog',7003416),
  ('tooth-range-letter-to-number','procedurelog',7003407),
  ('tooth-range-letter-to-number-planned','procedurelog',7003417),
  ('tooth-range-span-and-tooth','procedurelog',7003408),
  ('tooth-range-span-and-tooth-planned','procedurelog',7003418),
  ('tooth-range-with-a-blank','procedurelog',7003409),
  ('tooth-range-with-a-blank-planned','procedurelog',7003419),
  ('tooth-range-commas-only','procedurelog',7003410),
  ('tooth-range-commas-only-planned','procedurelog',7003420),
  ('tooth-range-readable-on-a-claim','procedurelog',7003425),
  ('tooth-range-readable-on-a-claim','claim',7003425),
  ('tooth-range-unreadable-on-a-claim','procedurelog',7003426),
  ('tooth-range-unreadable-on-a-claim','claim',7003426),
  ('clinic-negative','claim',7003501),
  ('clinic-negative','claimproc',7003501),
  ('clinic-negative','claimpayment',7003501),
  ('clinic-negative','payment',7003501),
  ('clinic-negative','payplancharge',7003501),
  ('clinic-negative','histappointment',7003501),
  ('clinic-negative','creditcard',7003501),
  ('clinic-negative','schedule',7003501),
  ('clinic-negative','rxpat',7003501),
  ('clinic-negative','sheet',7003501),
  ('clinic-negative','smstomobile',7002201),
  ('clinic-negative','clockevent',7002604),
  ('clinic-negative','timeadjust',7002602),
  ('null-number','insfilingcode',7003601);

SET SESSION timestamp=DEFAULT;
SET SESSION sql_mode=@old_sql_mode;
