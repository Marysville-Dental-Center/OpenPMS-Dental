/* Rows for the reads of the trial (tests/ApiTrialTests/Reads): Edit Patient, its referral windows and the Images module, of patients that no action uses; and
the dental school's evaluations, one of today's instructor and student and the old one: a category name, a row with the evaluation's scale, one with a scale of its own; and what came over the web (portal, CareCredit) and an invoice can have.
Every key is 8,000,000 or higher. Runs after practice.sql, whose clinics and users it names, and after column-rows.sql, which has the old evaluation. The patients' rows stand in ReadsTests.SQL_START too. */
SET @month=DATE_FORMAT(COALESCE(@trial_day,CURDATE()),'%Y-%m-01');
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum) VALUES (8000021,'Example','Gil',8000021,1,6000001);
SET @imagecat=(SELECT MIN(DefNum) FROM definition WHERE Category=18 AND IsHidden=0);
INSERT INTO mount (MountNum,PatNum,DocCategory,DateCreated,Description,Note,Width,Height,ColorBack,ProvNum,ColorFore,ColorTextBack,FlipOnAcquire,AdjModeAfterSeries) VALUES
  (8000001,8000021,@imagecat,@month,'Sample mount','',400,200,-16777216,1,-1,-16777216,0,0);
INSERT INTO mountitem (MountItemNum,MountNum,Xpos,Ypos,ItemOrder,Width,Height,RotateOnAcquire,ToothNumbers,TextShowing,FontSize) VALUES
  (8000001,8000001,0,0,1,200,200,0,'3','',0),(8000002,8000001,200,0,2,200,200,90,'','',0),(8000003,8000001,0,180,0,400,20,0,'','Sample text',12);
INSERT INTO mountitemguide (MountItemGuideNum,MountItemNum,GuideLabel,IsMirror,SlotKind) VALUES (8000001,8000001,'Sample guide',1,0);
INSERT INTO mountdef (MountDefNum,Description,ItemOrder,Width,Height,ColorBack,ColorFore,ColorTextBack,ScaleValue,DefaultCat,FlipOnAcquire,AdjModeAfterSeries) VALUES
  (8000001,'Sample layout',901,400,200,-16777216,-1,-16777216,'',0,0,0);
INSERT INTO mountitemdef (MountItemDefNum,MountDefNum,Xpos,Ypos,Width,Height,ItemOrder,RotateOnAcquire,ToothNumbers,TextShowing,FontSize) VALUES
  (8000001,8000001,0,0,200,180,1,0,'3','',0),(8000002,8000001,200,0,200,180,2,90,'','',0),(8000003,8000001,0,180,400,20,0,0,'','Sample text',12);
INSERT INTO mountitemdefguide (MountItemDefGuideNum,MountItemDefNum,GuideLabel,IsMirror,SlotKind) VALUES (8000001,8000001,'Sample guide',1,0);
INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ImgType,DegreesRotated,Note,SigIsTopaz,Signature,CropX,CropY,CropW,CropH,WindowingMin,WindowingMax,MountItemNum,RawBase64,Thumbnail,
  ExternalGUID,ExternalSource,ProvNum,IsCropOld,OcrResponseData,PrintHeading,ChartLetterStatus,UserNum,ChartLetterHash) VALUES
  (8000001,'Sample photo',@month,@imagecat,8000021,'sample1.jpg',2,90,'Sample note',0,'',10,10,50,40,0,255,0,'','','','None',1,0,'',0,0,0,''),
  (8000002,'Sample letter',@month,@imagecat,8000021,'sample2.pdf',0,0,'',0,'',0,0,0,0,0,0,0,'','','','None',0,0,'',0,0,0,''),
  (8000003,'Sample X-ray',@month,@imagecat,8000021,'sample3.png',1,0,'',0,'',0,0,0,0,20,200,8000001,'','','','None',1,0,'',0,0,0,''),
  (8000004,'Without a category',@month,0,8000021,'sample4.png',2,0,'',0,'',0,0,0,0,0,0,0,'','','','None',0,0,'',0,0,0,'');
INSERT INTO documentadjust (DocumentAdjustNum,DocNum,Gamma,Sharpen,Smooth,IsAutoContrast,IsInverted,TrimStartMs,TrimEndMs) VALUES (8000001,8000001,1.2,10,0,1,0,0,0);
INSERT INTO sheetdef (SheetDefNum,Description,SheetType,FontSize,FontName,Width,Height) VALUES (8000001,'Sample dashboard',25,8,'Arial',600,900);
INSERT INTO sheetfielddef (SheetFieldDefNum,SheetDefNum,FieldType,FieldName,FieldValue,FontSize,FontName,XPos,YPos,Width,Height,RadioButtonValue,RadioButtonGroup,UiLabelMobile,UiLabelMobileRadioButton,Language) VALUES
  (8000001,8000001,2,'','[nameFL], [Birthdate], [SSN], [age], [HmPhone], [guarantorNameFL], [balTotal], [premedicateYN], [clinicPatDescription], [clinicCurDescription], [referredFrom]',8,'Arial',0,0,500,20,'','','','',''),
  (8000002,8000001,2,'','[insAnnualMax], [insUsed], [insPending], [dateLastAppt], [nextSchedApptDateT], [nextSchedApptsFam], [activeAllergies], [activeProblems], [currentMedications], [famPopups]',8,'Arial',0,20,500,20,'','','','',''),
  (8000003,8000001,2,'','[treatmentPlanProcs], [dateRecallDue], [dateOfLastSavedTP], [medicalSummary], [plannedAppointmentInfo], [unknownWord]',8,'Arial',0,40,500,20,'','','','',''),
  (8000004,8000001,10,@imagecat,'',8,'Arial',0,60,100,100,'','','','',''),(8000005,8000001,12,'ApptsGrid','',8,'Arial',0,160,500,200,'','','','',''),
  (8000006,8000001,11,'toothChart','',8,'Arial',0,360,410,307,'','','','',''),(8000007,8000001,11,'individualInsurance','',8,'Arial',0,670,193,160,'','','','','');
INSERT INTO imagedraw (ImageDrawNum,DocNum,MountNum,ColorDraw,ColorBack,DrawingSegment,DrawText,FontSize,DrawType,ImageAnnotVendor,Details,PearlLayer,BetterDiagLayer) VALUES
  (8000001,8000001,0,-65536,0,'','10,10;Sample text',12,0,0,'',0,0),(8000002,0,8000001,-65536,0,'10,10;50,50','',0,1,0,'',0,0);
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum,SSN,Birthdate,ChartNumber,EmployerNum,ResponsParty) VALUES
  (8000012,'Example','Gus',8000012,1,6000001,'000000002','1975-03-04','41',(SELECT MIN(EmployerNum) FROM employer),0),(8000013,'Example','Hal',8000012,1,6000001,'','2018-03-04','',0,8000012);
INSERT INTO guardian (GuardianNum,PatNumChild,PatNumGuardian,Relationship,IsGuardian) VALUES (8000001,8000013,8000012,0,1);
INSERT INTO patientrace (PatientRaceNum,PatNum,Race,CdcrecCode) VALUES (8000001,8000012,0,'2106-3');
INSERT INTO referral (ReferralNum,LName,FName,PatNum,SSN,IsDoctor) VALUES (8000011,'Example','Ivy',0,'000000003',1),(8000012,'Example','Gus',8000012,'000000002',0),(8000013,'Example','Joy',0,'',0);
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,Note) VALUES (8000011,8000011,8000012,1,'2026-02-01',0,'Sample note'),(8000012,8000012,8000013,1,'2026-02-02',1,''),
  (8000013,8000011,8000013,2,'2026-02-03',0,'');
INSERT INTO popup (PopupNum,PatNum,Description,IsDisabled,PopupLevel,UserNum,DateTimeEntry,IsArchived,PopupNumArchive,DateTimeDisabled) VALUES
  (8000001,8000012,'Sample pop-up',0,1,6000001,@month,0,0,'0001-01-01'),(8000002,8000012,'Sample pop-up, second text',0,1,6000001,@month + INTERVAL 2 HOUR,1,8000001,'0001-01-01'),
  (8000003,8000012,'First text',0,0,6000002,@month + INTERVAL 1 HOUR,1,8000001,'0001-01-01'),(8000004,8000013,'Pop-up of another patient',0,0,6000001,@month,0,0,'0001-01-01'),
  (8000005,8000013,'What it said before',0,0,6000001,@month + INTERVAL 1 HOUR,1,8000004,'0001-01-01');
INSERT INTO referralcliniclink (ReferralClinicLinkNum,ReferralNum,ClinicNum) VALUES (8000001,8000011,6000001),(8000002,8000011,6000002);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,Note,ReferralNum,UserNum) VALUES (8000001,0,'2026-02-04 10:00:00','Sample note',8000011,6000001);
SET @instructor=COALESCE((SELECT MIN(ProvNum) FROM provider WHERE IsInstructor=1),0);
SET @student=COALESCE((SELECT MIN(ProvNum) FROM provider WHERE IsInstructor=0 AND SchoolClassNum>0),0);
INSERT INTO gradingscale (GradingScaleNum,Description,ScaleType) VALUES (8000001,'Sample letters',0),(8000002,'Sample points',2);
INSERT INTO gradingscaleitem (GradingScaleItemNum,GradingScaleNum,GradeShowing,GradeNumber,Description) VALUES (8000001,8000001,'A',4,'Very good'),(8000002,8000001,'B',3,'Good'),(8000003,8000001,'C',2,'');
INSERT INTO evaluation (EvaluationNum,InstructNum,StudentNum,SchoolCourseNum,EvalTitle,DateEval,GradingScaleNum,OverallGradeShowing,OverallGradeNumber,Notes,GradeOverride) VALUES
  (8000001,@instructor,@student,COALESCE((SELECT MIN(SchoolCourseNum) FROM schoolcourse WHERE SchoolClassNum>0),0),'Sample evaluation','2026-11-12',8000001,'B',3.5,'Sample note',-1);
SET @old_evaluation=(SELECT MIN(EvaluationNum) FROM evaluation WHERE EvaluationNum<8000000);
INSERT INTO evaluationcriterion (EvaluationCriterionNum,EvaluationNum,CriterionDescript,IsCategoryName,GradingScaleNum,GradeShowing,GradeNumber,Notes,ItemOrder,MaxPointsPoss) VALUES
  (8000001,8000001,'Preparation',1,0,'',0,'',0,0),(8000002,8000001,'Outline form',0,8000001,'A',4,'Sample note',1,0),(8000003,8000001,'Time taken',0,8000002,'8',8,'',2,10),
  (8000004,@old_evaluation,'Old category',1,0,'',0,'',0,0),(8000005,@old_evaluation,'Old row',0,8000001,'C',2,'',1,0);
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
/* Money that came over the web, for Online Payments, Portal Payments, CareCredit Transactions and what an invoice can have: a family and its super family that no action uses. Nothing is pending at a card company,
so nobody asks one. The tokens are words, the card numbers have their last four digits only; there is no stored card, since the start may have none that could be charged. */
SET @readday=DATE(COALESCE(@trial_day,CURDATE()));
SET @paytype=(SELECT MIN(DefNum) FROM definition WHERE Category=10 AND IsHidden=0);
SET @adjplus=(SELECT MIN(DefNum) FROM definition WHERE Category=1 AND IsHidden=0 AND ItemValue='+');
SET @readcode=(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D1110');
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum,SuperFamily,HasSuperBilling) VALUES (8000081,'Example','Kim',8000081,1,6000001,8000081,1),(8000082,'Example','Lee',8000081,1,6000001,8000081,0),
  (8000083,'Sample','Mia',8000083,1,6000002,8000081,1),(8000084,'Sample','Ned',8000084,1,6000002,8000081,0);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,ProcStatus,ProvNum,ClinicNum,CodeNum,ToothNum,Surf,UnitQty,StatementNum) VALUES
  (8000081,8000081,@readday-INTERVAL 40 DAY,85,2,1,6000001,@readcode,'','',1,0),(8000082,8000082,@readday-INTERVAL 39 DAY,60.5,2,1,6000001,@readcode,'3','MO',1,0),
  (8000083,8000083,@readday-INTERVAL 38 DAY,45,2,1,6000002,@readcode,'','',1,0),(8000084,8000084,@readday-INTERVAL 37 DAY,30,2,1,6000002,@readcode,'','',1,0),
  (8000085,8000081,@readday-INTERVAL 36 DAY,20,1,1,6000001,@readcode,'','',1,0),(8000086,8000083,@readday-INTERVAL 35 DAY,25,2,1,6000002,@readcode,'','',1,7999999);
INSERT INTO adjustment (AdjNum,PatNum,AdjDate,ProcDate,DateEntry,AdjAmt,AdjType,ProvNum,ClinicNum,ProcNum,StatementNum) VALUES
  (8000081,8000082,@readday-INTERVAL 20 DAY,@readday-INTERVAL 20 DAY,@readday-INTERVAL 20 DAY,12.25,@adjplus,1,6000001,0,0),(8000082,8000083,@readday-INTERVAL 19 DAY,@readday-INTERVAL 19 DAY,@readday-INTERVAL 19 DAY,5,@adjplus,1,6000002,0,0);
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,DatePayPlanStart,CompletedAmt,PayAmt,NumberOfPayments) VALUES (8000081,8000082,8000081,@readday-INTERVAL 60 DAY,@readday-INTERVAL 30 DAY,40,20,2);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Interest,ProvNum,ClinicNum,ChargeType,ProcNum,StatementNum) VALUES
  (8000081,8000081,8000081,8000082,@readday-INTERVAL 30 DAY,20,0.5,1,6000001,0,0,0),(8000082,8000081,8000081,8000082,@readday+INTERVAL 1 MONTH,20,0.25,1,6000001,0,0,0),
  (8000083,8000081,8000081,8000082,@readday+INTERVAL 5 MONTH,20,0,1,6000001,0,0,0),(8000084,8000081,8000081,8000082,@readday-INTERVAL 60 DAY,40,0,1,6000001,1,8000082,0);
INSERT INTO payment (PayNum,PayType,PayDate,DateEntry,PayAmt,PatNum,ClinicNum,PayNote,PaymentSource,ProcessStatus) VALUES (8000081,@paytype,@readday-INTERVAL 5 DAY,@readday-INTERVAL 5 DAY,25,8000081,6000001,'Sample portal payment',5,2),
  (8000082,@paytype,@readday-INTERVAL 6 DAY,@readday-INTERVAL 6 DAY,30.75,8000083,6000002,'',9,2),(8000083,@paytype,@readday-INTERVAL 80 DAY,@readday-INTERVAL 80 DAY,10,8000082,0,'Sample old one',8,1),
  (8000084,@paytype,@readday-INTERVAL 7 DAY,@readday-INTERVAL 7 DAY,50,8000081,6000001,'',10,1),(8000085,@paytype,@readday-INTERVAL 8 DAY,@readday-INTERVAL 8 DAY,15,8000084,6000002,'Taken in the office',0,0);
INSERT INTO xwebresponse (XWebResponseNum,PatNum,ProvNum,ClinicNum,PaymentNum,DateTEntry,DateTUpdate,TransactionStatus,ResponseCode,XWebResponseCode,TransactionID,MaskedAcctNum,ExpDate,AccountExpirationDate,Amount,CCSource) VALUES
  (8000081,8000081,1,6000001,8000081,@readday-INTERVAL 5 DAY,@readday-INTERVAL 5 DAY+INTERVAL 630 MINUTE,3,0,'Approval','sample-1','XXXXXXXXXXXX0001','0530','2030-05-31',25,5),
  (8000082,8000083,1,6000002,7999999,@readday-INTERVAL 4 DAY,@readday-INTERVAL 4 DAY+INTERVAL 640 MINUTE,13,0,'Approval','sample-2','XXXXXXXXXXXX0002','0631','2031-06-30',12.5,12),
  (8000083,8000082,1,0,0,@readday-INTERVAL 3 DAY,@readday-INTERVAL 3 DAY+INTERVAL 650 MINUTE,2,1,'Declined','sample-3','XXXXXXXXXXXX0003','','0001-01-01',8,5),
  (8000084,8000081,1,6000001,8000081,@readday-INTERVAL 2 DAY,@readday-INTERVAL 2 DAY+INTERVAL 660 MINUTE,7,0,'Approval','sample-4','XXXXXXXXXXXX0001','0530','2030-05-31',25,5);
INSERT INTO payconnectresponseweb (PayConnectResponseWebNum,PatNum,PayNum,PaymentToken,ProcessingStatus,DateTimeEntry,DateTimeCompleted,CCSource,Amount,RefNumber,TransType) VALUES
  (8000081,8000083,8000082,'sample-token-1','Completed',@readday-INTERVAL 6 DAY,@readday-INTERVAL 6 DAY+INTERVAL 540 MINUTE,9,30.75,'sample-5','SALE'),
  (8000082,8000082,8000083,'sample-token-2','Completed',@readday-INTERVAL 80 DAY,@readday-INTERVAL 80 DAY+INTERVAL 550 MINUTE,8,10,'sample-6','SALE'),
  (8000083,8000081,0,'','Cancelled',@readday-INTERVAL 9 DAY,'0001-01-01',9,5,'','');
INSERT INTO carecreditwebresponse (CareCreditWebResponseNum,PatNum,PayNum,RefNumber,Amount,ProcessingStatus,DateTimeEntry,DateTimeCompleted,DateTimeExpired,DateTimeLastError,ClinicNum,ServiceType,TransType,MerchantNumber,HasLogged) VALUES
  (8000081,8000081,8000084,'sample-7',50,'Completed',@readday-INTERVAL 7 DAY,@readday-INTERVAL 7 DAY+INTERVAL 600 MINUTE,'0001-01-01','0001-01-01',6000001,'Prefill','Purchase','',1),
  (8000082,8000083,0,'sample-8',0,'PreApproved',@readday-INTERVAL 6 DAY,@readday-INTERVAL 6 DAY+INTERVAL 600 MINUTE,'0001-01-01','0001-01-01',6000002,'Batch','None','',1),
  (8000083,8000082,0,'sample-9',0,'Declined',@readday-INTERVAL 5 DAY,@readday-INTERVAL 5 DAY+INTERVAL 600 MINUTE,'0001-01-01','0001-01-01',0,'Batch','None','',1),
  (8000084,8000081,0,'sample-10',0,'ExpiredBatch',@readday-INTERVAL 90 DAY,'0001-01-01',@readday-INTERVAL 30 DAY,'0001-01-01',6000001,'Batch','None','',1),
  (8000085,8000084,0,'sample-11',0,'BatchError',@readday-INTERVAL 4 DAY,'0001-01-01','0001-01-01',@readday-INTERVAL 4 DAY+INTERVAL 600 MINUTE,6000002,'Batch','None','',1),
  (8000086,8000084,0,'sample-12',0,'ErrorAcknowledged',@readday-INTERVAL 20 DAY,@readday-INTERVAL 19 DAY,'0001-01-01',@readday-INTERVAL 20 DAY,6000002,'Batch','None','',1);
-- READS-TP: two procedures with a lingual surface that is a Class V
INSERT IGNORE INTO proclingualclassv (ProcNum) SELECT ProcNum FROM procedurelog WHERE Surf='L' AND ProcStatus!=6 ORDER BY ProcNum DESC LIMIT 2;
/* Two group notes whose procedures are all there: one with an earlier and a signed note, one that is locked. */
SET @readgroup=(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='~GRP~');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,ProcStatus,ProvNum,ClinicNum,CodeNum,ToothNum,Surf,UnitQty,DateEntryC,IsLocked) VALUES
  (8000087,8000081,@readday-INTERVAL 40 DAY,40,2,1,6000001,@readcode,'14','MO',1,@readday-INTERVAL 40 DAY,0),(8000088,8000081,@readday-INTERVAL 40 DAY,0,3,1,6000001,@readgroup,'','',1,@readday-INTERVAL 40 DAY,0),
  (8000089,8000083,@readday-INTERVAL 38 DAY,0,3,1,6000002,@readgroup,'','',1,@readday-INTERVAL 38 DAY,1);
INSERT INTO procgroupitem (ProcGroupItemNum,ProcNum,GroupNum) VALUES (8000081,8000081,8000088),(8000082,8000087,8000088),(8000083,8000083,8000089);
INSERT INTO procnote (ProcNoteNum,PatNum,ProcNum,EntryDateTime,UserNum,Note,SigIsTopaz,Signature) VALUES (8000081,8000081,8000088,@readday-INTERVAL 40 DAY+INTERVAL 600 MINUTE,6000001,'Sample note, first',0,''),
  (8000082,8000081,8000088,@readday-INTERVAL 40 DAY+INTERVAL 620 MINUTE,6000001,'Sample note, changed',0,'Sample signature'),(8000083,8000083,8000089,@readday-INTERVAL 38 DAY+INTERVAL 600 MINUTE,6000001,'Sample note of a locked group',0,'');
-- ERA-ROWS: two payers' files for the reads of the claims' windows (EraWindowReads, ClaimPartReads). ReadsTests takes the lines from here to the line ERA-ROWS-END for its scratch databases (EraReadsRows.cs).
/* The first file has a claim that waits, one that was entered from it and is on a check with its scan, a payment that is taken back, a preauthorization, one that nobody knows and one that somebody
detached. The second is an old one: it has two payments, and its row does not say which of them it is. */
SET @eraday=DATE(COALESCE(@trial_day,CURDATE()));
SET @eraplan=(SELECT MIN(PlanNum) FROM insplan);
INSERT INTO patient (PatNum,LName,FName,Birthdate,Guarantor,PriProv,ClinicNum) VALUES (8000801,'Remitson','Una','1980-05-02',8000801,1,6000001),(8000802,'Remitson','Vic','2012-05-02',8000801,1,6000002);
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID,DateEffective) VALUES (8000801,@eraplan,8000801,'R801','2025-02-01');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES (8000801,8000801,1,0,8000801),(8000802,8000802,1,2,8000801);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,DateEntryC,ProcFee,ProcStatus,ProvNum,ClinicNum,CodeNum,ToothNum,Surf,UnitQty) VALUES
  (8000801,8000801,@eraday-INTERVAL 20 DAY,@eraday-INTERVAL 20 DAY,100,2,1,6000001,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D0120'),'','',1),
  (8000802,8000801,@eraday-INTERVAL 20 DAY,@eraday-INTERVAL 20 DAY,200,2,1,6000001,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D1110'),'','',1),
  (8000803,8000801,@eraday-INTERVAL 30 DAY,@eraday-INTERVAL 30 DAY,1000,2,1,6000001,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D2740'),'3','',1),
  (8000804,8000802,@eraday-INTERVAL 40 DAY,@eraday-INTERVAL 40 DAY,80,2,1,6000002,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D0230'),'','',1),
  (8000805,8000802,@eraday-INTERVAL 15 DAY,@eraday-INTERVAL 15 DAY,500,1,1,6000002,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D2740'),'14','',1);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,DateSentOrig,ClaimStatus,DateReceived,PlanNum,InsSubNum,ProvTreat,ProvBill,ClaimFee,InsPayEst,InsPayAmt,WriteOff,ClaimType,ClinicNum,ClaimIdentifier,SecDateEntry) VALUES
  (8000801,8000801,@eraday-INTERVAL 20 DAY,@eraday-INTERVAL 19 DAY,@eraday-INTERVAL 19 DAY,'S','0001-01-01',@eraplan,8000801,1,1,300,240,0,0,'P',6000001,'8000801/8000801',@eraday-INTERVAL 20 DAY),
  (8000802,8000801,@eraday-INTERVAL 30 DAY,@eraday-INTERVAL 29 DAY,@eraday-INTERVAL 29 DAY,'R',@eraday-INTERVAL 5 DAY,@eraplan,8000801,1,1,1000,500,400,100,'P',6000001,'8000801/8000802',@eraday-INTERVAL 30 DAY),
  (8000803,8000802,@eraday-INTERVAL 40 DAY,@eraday-INTERVAL 39 DAY,@eraday-INTERVAL 39 DAY,'R',@eraday-INTERVAL 25 DAY,@eraplan,8000801,1,1,80,80,80,0,'P',6000002,'8000802/8000803',@eraday-INTERVAL 40 DAY),
  (8000804,8000802,@eraday-INTERVAL 15 DAY,@eraday-INTERVAL 14 DAY,@eraday-INTERVAL 14 DAY,'S','0001-01-01',@eraplan,8000801,1,1,500,250,0,0,'PreAuth',6000002,'8000802/8000804',@eraday-INTERVAL 15 DAY),
  (8000805,8000801,@eraday-INTERVAL 30 DAY,'0001-01-01','0001-01-01','U','0001-01-01',@eraplan,8000801,1,1,1000,100,0,0,'S',6000001,'8000801/8000805',@eraday-INTERVAL 30 DAY);
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,SecDateEntry,CheckAmt,CheckNum,BankBranch,Note,ClinicNum,CarrierName,IsPartial,PayType) VALUES
  (8000801,@eraday-INTERVAL 5 DAY,@eraday-INTERVAL 5 DAY,400,'8010','','Sample check',6000001,'Sample Dental Plan',0,(SELECT MIN(DefNum) FROM definition WHERE Category=32 AND IsHidden=0));
INSERT INTO eobattach (EobAttachNum,ClaimPaymentNum,DateTCreated,FileName,RawBase64) VALUES (8000801,8000801,@eraday-INTERVAL 5 DAY,'sample801.jpg','');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,InsPayAmt,WriteOff,Status,ClaimPaymentNum,PaymentRow,PlanNum,InsSubNum,DateCP,ProcDate,DateEntry,SecDateEntry,CodeSent,Percentage,
  BaseEst,InsEstTotal,PercentOverride,CopayAmt,CopayOverride,AllowedOverride,DedEst,DedEstOverride,InsEstTotalOverride,PaidOtherIns,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,LineNumber,Etrans835AttachNum) VALUES
  (8000801,8000801,8000801,8000801,1,100,80,0,0,0,0,0,@eraplan,8000801,@eraday-INTERVAL 20 DAY,@eraday-INTERVAL 20 DAY,'0001-01-01',@eraday-INTERVAL 20 DAY,'D0120',80,
    80,80,-1,-1,-1,-1,0,-1,-1,-1,-1,-1,-1,6000001,1,0),
  (8000802,8000802,8000801,8000801,1,200,160,0,0,0,0,0,@eraplan,8000801,@eraday-INTERVAL 20 DAY,@eraday-INTERVAL 20 DAY,'0001-01-01',@eraday-INTERVAL 20 DAY,'D1110',80,
    160,160,-1,-1,-1,-1,0,-1,-1,-1,-1,-1,-1,6000001,2,0),
  (8000803,8000803,8000802,8000801,1,1000,500,400,100,1,8000801,1,@eraplan,8000801,@eraday-INTERVAL 5 DAY,@eraday-INTERVAL 30 DAY,@eraday-INTERVAL 5 DAY,@eraday-INTERVAL 30 DAY,'D2740',50,
    500,500,-1,-1,-1,-1,0,-1,-1,-1,-1,-1,-1,6000001,1,8000802),
  (8000804,8000804,8000803,8000802,1,80,80,80,0,1,0,0,@eraplan,8000801,@eraday-INTERVAL 25 DAY,@eraday-INTERVAL 40 DAY,@eraday-INTERVAL 25 DAY,@eraday-INTERVAL 40 DAY,'D0230',100,
    80,80,-1,-1,-1,-1,0,-1,-1,-1,-1,-1,-1,6000002,1,0),
  (8000805,8000805,8000804,8000802,1,500,250,0,0,2,0,0,@eraplan,8000801,@eraday-INTERVAL 15 DAY,@eraday-INTERVAL 15 DAY,'0001-01-01',@eraday-INTERVAL 15 DAY,'D2740',50,
    250,250,-1,-1,-1,-1,0,-1,-1,-1,-1,-1,-1,6000002,1,0),
  (8000806,8000803,8000805,8000801,1,1000,100,0,0,0,0,0,@eraplan,8000801,@eraday-INTERVAL 30 DAY,@eraday-INTERVAL 30 DAY,'0001-01-01',@eraday-INTERVAL 30 DAY,'D2740',50,
    100,100,-1,-1,-1,-1,0,-1,-1,-1,-1,-1,-1,6000001,1,0);
INSERT INTO insbluebooklog (InsBlueBookLogNum,ClaimProcNum,AllowedFee,DateTEntry,Description) VALUES (8000801,8000801,90,@eraday-INTERVAL 19 DAY,'Sample, by the average');
SET @erasix=REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(CONCAT('ISA*00*          *00*          *ZZ*EXAMPLEPAYER   *ZZ*EXAMPLEOFFICE  *261120*1450*^*00501*000000801*0*P*:~GS*HP*EXAMPLEPAYER*EXAMPLEOFFICE*20261120*1450*801*X*005010X221A1~',
  'ST*835*0001~BPR*I*585.5*C*ACH*CCP*01*888999777*DA*24681012*1935665544**01*111333555*DA*144449876*{DAY}~TRN*1*TRACE801*1810624427~DTM*405*{DAY}~',
  'N1*PR*SAMPLE DENTAL PLAN*XV*77777~N3*1 EXAMPLE WAY*SUITE 2~N4*SAMPLEVILLE*WA*98000~PER*BL*TECHNICAL*TE*2065550101*EX*12~PER*CX**TE*2065550102~',
  'N1*PE*SYNTHETIC DENTAL OFFICE*XX*1999999999~LX*1~',
  'CLP*8000801/8000801*1*300*150*50*12*PCN801~CAS*OA*23*0~NM1*QC*1*REMITSON*UNA****MI*R801~NM1*IL*1*REMITSON*UNA****34*000000001~MOA***MA15~DTM*232*{D20}~DTM*233*{D20}~DTM*050*{DAY}~AMT*AU*200~',
  'SVC*AD:D0120*100*80**1~DTM*472*{D20}~CAS*CO*45*10~CAS*PR*1*5**2*5~REF*6R*x8000801/1/{PLAN}~AMT*B6*90~LQ*HE*N130~SVC*AD:D1110*200*70**1~DTM*472*{D20}~CAS*PR*2*40~CAS*PI*45*90~',
  'CLP*8000801/8000802*1*1000*400*500*12*PCN802~NM1*QC*1*REMITSON*UNA****MI*R801~DTM*232*{D30}~SVC*AD:D2740*1000*400**1~DTM*472*{D30}~CAS*CO*45*100~CAS*PR*2*500~',
  'CLP*8000802/8000803*22*-80*-80*0*12*PCN803~NM1*QC*1*REMITSON*VIC~SVC*AD:D0230*-80*-80~DTM*472*{D40}~',
  'CLP*8000802/8000804*25*500*0*100*12*PCN804~CAS*CO*45*20~NM1*QC*1*REMITSON*VIC~SVC*AD:D2740*500*0~CAS*OA*101*380~CAS*PR*2*100~',
  'CLP*UNKNOWN1*1*44*35.5*8.5*12*PCN805~NM1*QC*1*SAMPLETON*BO~SVC*AD:D0140*44*35.5~DTM*472*{D20}~CAS*PR*2*8.5~',
  'CLP*8000801/8000805*2*1000*0*0*12*PCN806~NM1*QC*1*REMITSON*UNA****MI*R801~DTM*232*{D30}~SVC*AD:D2740*1000*0~DTM*472*{D30}~CAS*OA*23*1000~',
  'PLB*1999999999*{DAY}*WO:REF9*30*72:X*-110~',
  'SE*61*0001~',
  'GE*1*801~IEA*1*000000801~'),'{DAY}',DATE_FORMAT(@eraday-INTERVAL 5 DAY,'%Y%m%d')),'{D20}',DATE_FORMAT(@eraday-INTERVAL 20 DAY,'%Y%m%d')),'{D30}',DATE_FORMAT(@eraday-INTERVAL 30 DAY,'%Y%m%d')),'{D40}',DATE_FORMAT(@eraday-INTERVAL 40 DAY,'%Y%m%d')),'{PLAN}',@eraplan);
SET @eratwo=REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(CONCAT('ISA*00*          *00*          *ZZ*EXAMPLEPAYER   *ZZ*EXAMPLEOFFICE  *261120*1450*^*00501*000000811*0*P*:~GS*HP*EXAMPLEPAYER*EXAMPLEOFFICE*20261120*1450*811*X*005010X221A1~',
  'ST*835*0001~BPR*I*10*C*CHK************{DAY}~TRN*1*TRACE811*1810624427~DTM*405*{DAY}~',
  'N1*PR*SAMPLE DENTAL PLAN*XV*77777~N3*1 EXAMPLE WAY*SUITE 2~N4*SAMPLEVILLE*WA*98000~PER*BL*TECHNICAL*TE*2065550101*EX*12~PER*CX**TE*2065550102~',
  'N1*PE*SYNTHETIC DENTAL OFFICE*XX*1999999999~LX*1~',
  'CLP*UNKNOWN2*1*20*10*10*12*PCN811~NM1*QC*1*SAMPLETON*CY~SVC*AD:D0140*20*10~DTM*472*{D20}~CAS*PR*2*10~',
  'SE*17*0001~',
  'ST*835*0002~BPR*I*25*C*CHK************{DAY}~TRN*1*TRACE812*1810624427~DTM*405*{DAY}~',
  'N1*PR*SAMPLE DENTAL PLAN*XV*77777~N3*1 EXAMPLE WAY*SUITE 2~N4*SAMPLEVILLE*WA*98000~PER*BL*TECHNICAL*TE*2065550101*EX*12~PER*CX**TE*2065550102~',
  'N1*PE*SYNTHETIC DENTAL OFFICE*XX*1999999999~LX*1~',
  'CLP*8000801/8000802*1*1000*25*0*12*PCN812~NM1*QC*1*REMITSON*UNA****MI*R801~DTM*232*{D30}~SVC*AD:D2740*1000*25**1~DTM*472*{D30}~CAS*OA*23*975~',
  'SE*18*0002~',
  'GE*2*811~IEA*1*000000811~'),'{DAY}',DATE_FORMAT(@eraday-INTERVAL 5 DAY,'%Y%m%d')),'{D20}',DATE_FORMAT(@eraday-INTERVAL 20 DAY,'%Y%m%d')),'{D30}',DATE_FORMAT(@eraday-INTERVAL 30 DAY,'%Y%m%d')),'{D40}',DATE_FORMAT(@eraday-INTERVAL 40 DAY,'%Y%m%d')),'{PLAN}',@eraplan);
INSERT INTO etransmessagetext (EtransMessageTextNum,MessageText) VALUES (8000801,@erasix),(8000802,@eratwo);
INSERT INTO etrans (EtransNum,DateTimeTrans,Etype,AckCode,Note,EtransMessageTextNum,TranSetId835,CarrierNameRaw,PatientNameRaw) VALUES
  (8000801,@eraday-INTERVAL 5 DAY+INTERVAL 540 MINUTE,27,'','Sample note',8000801,'0001','SAMPLE DENTAL PLAN',''),
  (8000802,@eraday-INTERVAL 3 DAY+INTERVAL 540 MINUTE,27,'','',8000802,'','SAMPLE DENTAL PLAN','');
INSERT INTO etrans835 (Etrans835Num,EtransNum,PayerName,TransRefNum,InsPaid,ControlId,PaymentMethodCode,PatientName,Status,AutoProcessed,IsApproved) VALUES
  (8000801,8000801,'SAMPLE DENTAL PLAN','TRACE801',585.5,'0001','ACH','(6)',2,3,0),(8000802,8000802,'SAMPLE DENTAL PLAN','TRACE811',10,'0001','CHK','SAMPLETON, CY',1,1,1);
INSERT INTO etrans835attach (Etrans835AttachNum,EtransNum,ClaimNum,ClpSegmentIndex,DateTimeEntry) VALUES
  (8000801,8000801,8000801,LENGTH(SUBSTRING_INDEX(@erasix,'PCN801',1))-LENGTH(REPLACE(SUBSTRING_INDEX(@erasix,'PCN801',1),'~','')),@eraday-INTERVAL 5 DAY),
  (8000802,8000801,8000802,LENGTH(SUBSTRING_INDEX(@erasix,'PCN802',1))-LENGTH(REPLACE(SUBSTRING_INDEX(@erasix,'PCN802',1),'~','')),@eraday-INTERVAL 5 DAY),
  (8000803,8000801,0,LENGTH(SUBSTRING_INDEX(@erasix,'PCN806',1))-LENGTH(REPLACE(SUBSTRING_INDEX(@erasix,'PCN806',1),'~','')),@eraday-INTERVAL 4 DAY);
-- ERA-ROWS-END
/* An automation for each condition that a patient alone meets or not. Their code is of no procedure, so no action sets one off. */
INSERT INTO automation (AutomationNum,Description,Autotrigger,ProcCodes,AutoAction,MessageContent) VALUES (8000001,'Sample, older than 18',0,'READAUTO',4,'Sample'),(8000002,'Sample, younger than 18',0,'READAUTO',4,'Sample'),
  (8000003,'Sample, gender',0,'READAUTO',4,'Sample'),(8000004,'Sample, a problem',0,'READAUTO',4,'Sample'),(8000005,'Sample, a medication',0,'READAUTO',4,'Sample'),(8000006,'Sample, an allergy',0,'READAUTO',4,'Sample'),
  (8000007,'Sample, billing type',0,'READAUTO',4,'Sample'),(8000008,'Sample, insurance not effective',0,'READAUTO',4,'Sample'),(8000009,'Sample, a plan',0,'READAUTO',4,'Sample'),(8000010,'Sample, needs a sheet',0,'READAUTO',4,'Sample'),
  (8000011,'Sample, two conditions',0,'READAUTO,D1110',4,'Sample'),(8000012,'Sample, a lab result',0,'READAUTO',4,'Sample');
INSERT INTO automationcondition (AutomationConditionNum,AutomationNum,CompareField,Comparison,CompareString) VALUES (8000001,8000001,4,1,'18'),(8000002,8000002,4,2,'18'),(8000003,8000003,5,0,'f'),(8000004,8000004,1,3,'A'),
  (8000005,8000005,2,3,'a'),(8000006,8000006,3,3,'a'),(8000007,8000007,8,3,'STANDARD'),(8000008,8000008,7,4,''),(8000009,8000009,12,0,'1'),(8000010,8000010,0,0,'Sample form'),(8000011,8000011,4,1,'18'),(8000012,8000011,5,0,'M'),
  (8000013,8000012,6,3,'a');
/* Two X-rays that are planned for a visit and that the instructor's provider has yet to order: the radiology orders of a user. */
SET @readprov=COALESCE((SELECT ProvNum FROM userod WHERE UserName='trial.instructor'),7);
SET @readxray=(SELECT MIN(CodeNum) FROM procedurecode WHERE IsRadiology=1);
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,AptDateTime,ProcDescript,ClinicNum) VALUES (8000081,8000084,1,'/XX/',19,0,'',@readprov,@readday+INTERVAL 45 DAY+INTERVAL 15 HOUR,'Sample X-rays',6000002);
INSERT INTO procedurelog (ProcNum,PatNum,AptNum,ProcDate,ProcFee,ProcStatus,ProvNum,ClinicNum,CodeNum,ToothNum,Surf,UnitQty,DateTP) VALUES
  (8000090,8000084,8000081,@readday+INTERVAL 45 DAY,30,1,@readprov,6000002,@readxray,'','',1,@readday),(8000091,8000084,8000081,@readday+INTERVAL 45 DAY,12,1,@readprov,6000002,@readxray+1,'3','',1,@readday);
/* A letter to the referring dentist that has the tooth chart. */
INSERT INTO sheetdef (SheetDefNum,Description,SheetType,FontSize,FontName,Width,Height,DateTCreated) VALUES (8000091,'Sample letter with a tooth chart',8,9,'Arial',850,1100,NOW());
INSERT INTO sheetfielddef (SheetFieldDefNum,SheetDefNum,FieldType,FieldName,FieldValue,FontSize,FontName,XPos,YPos,Width,Height,RadioButtonValue,RadioButtonGroup,ReportableName,UiLabelMobile,UiLabelMobileRadioButton,Language)
  VALUES (8000091,8000091,11,'toothChart','',0,'',100,300,500,370,'','','','','','');
/* A plan without a group number (NULL, not empty) with two claims: one paid, which the blue book has, and one that waits to be sent. */
SET @readcarrier=(SELECT CarrierNum FROM insplan WHERE PlanNum=@eraplan);
INSERT INTO patient (PatNum,LName,FName,Birthdate,Guarantor,PriProv,ClinicNum) VALUES (8000901,'Example','Nia','1984-03-09',8000901,1,6000001);
INSERT INTO insplan (PlanNum,GroupName,GroupNum,PlanType,CarrierNum,ClaimFormNum,IsBlueBookEnabled) VALUES (8000901,'Sample group',NULL,'',@readcarrier,(SELECT MIN(ClaimFormNum) FROM claimform),1);
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID,DateEffective) VALUES (8000901,8000901,8000901,'N901','2025-02-01');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES (8000901,8000901,1,0,8000901);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,DateEntryC,ProcFee,ProcStatus,ProvNum,ClinicNum,CodeNum,ToothNum,Surf,UnitQty) VALUES
  (8000901,8000901,@readday-INTERVAL 22 DAY,@readday-INTERVAL 22 DAY,100,2,1,6000001,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D0120'),'','',1),
  (8000902,8000901,@readday-INTERVAL 4 DAY,@readday-INTERVAL 4 DAY,200,2,1,6000001,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D1110'),'','',1);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,DateSentOrig,ClaimStatus,DateReceived,PlanNum,InsSubNum,ProvTreat,ProvBill,ClaimFee,InsPayEst,InsPayAmt,WriteOff,ClaimType,ClinicNum,ClaimIdentifier,SecDateEntry) VALUES
  (8000901,8000901,@readday-INTERVAL 22 DAY,@readday-INTERVAL 21 DAY,@readday-INTERVAL 21 DAY,'R',@readday-INTERVAL 8 DAY,8000901,8000901,1,1,100,80,80,0,'P',6000001,'8000901/8000901',@readday-INTERVAL 22 DAY),
  (8000902,8000901,@readday-INTERVAL 4 DAY,'0001-01-01','0001-01-01','W','0001-01-01',8000901,8000901,1,1,200,160,0,0,'P',6000001,'8000901/8000902',@readday-INTERVAL 4 DAY);
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,InsPayAmt,WriteOff,Status,ClaimPaymentNum,PaymentRow,PlanNum,InsSubNum,DateCP,ProcDate,DateEntry,SecDateEntry,CodeSent,Percentage,
  BaseEst,InsEstTotal,PercentOverride,CopayAmt,CopayOverride,AllowedOverride,DedEst,DedEstOverride,InsEstTotalOverride,PaidOtherIns,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,LineNumber,Etrans835AttachNum) VALUES
  (8000901,8000901,8000901,8000901,1,100,80,80,0,1,0,0,8000901,8000901,@readday-INTERVAL 8 DAY,@readday-INTERVAL 22 DAY,@readday-INTERVAL 8 DAY,@readday-INTERVAL 22 DAY,'D0120',80,
    80,80,-1,-1,-1,-1,0,-1,-1,-1,-1,-1,-1,6000001,1,0),
  (8000902,8000902,8000902,8000901,1,200,160,0,0,0,0,0,8000901,8000901,@readday-INTERVAL 4 DAY,@readday-INTERVAL 4 DAY,'0001-01-01',@readday-INTERVAL 4 DAY,'D1110',80,
    160,160,-1,-1,-1,-1,0,-1,-1,-1,-1,-1,-1,6000001,1,0);
INSERT INTO insbluebook (InsBlueBookNum,ProcCodeNum,CarrierNum,PlanNum,GroupNum,InsPayAmt,AllowedOverride,DateTEntry,ProcNum,ProcDate,ClaimType,ClaimNum) VALUES
  (8000901,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D0120'),@readcarrier,8000901,'',80,-1,@readday-INTERVAL 8 DAY,8000901,@readday-INTERVAL 22 DAY,'P',8000901);
/* A plan that pays for a code though the practice bills it to nobody. */
INSERT INTO insplanpreference (InsPlanPrefNum,PlanNum,FKey,FKeyType,ValueString) VALUES (8000901,8000901,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D0120'),0,'0');
/* A request for benefits with its answer and the clearinghouse's page, one without the page, and an old one that names nobody and has no answer. They were never sent. */
SET @readclaimconnect=(SELECT MIN(ClearinghouseNum) FROM clearinghouse WHERE CommBridge=4);
INSERT INTO etransmessagetext (EtransMessageTextNum,MessageText) VALUES (8000921,'ISA*00*          *00*          *ZZ*SAMPLEOFFICE   *ZZ*SAMPLEPAYER    *261210*0930*^*00501*000000041*0*T*:~GS*HS*SAMPLEOFFICE*SAMPLEPAYER*20261210*0930*41*X*005010X279A1~ST*270*0001*005010X279A1~BHT*0022*13*0001*20261210*093005~SE*3*0001~GE*1*41~IEA*1*000000041~'),
  (8000922,'ISA*00*          *00*          *ZZ*SAMPLEPAYER    *ZZ*SAMPLEOFFICE   *261210*0931*^*00501*000000042*0*T*:~GS*HB*SAMPLEPAYER*SAMPLEOFFICE*20261210*0931*42*X*005010X279A1~ST*271*0001*005010X279A1~BHT*0022*11*0001*20261210*093105~HL*1**20*1~NM1*PR*2*SAMPLE DENTAL PLAN*****PI*ZZ123~HL*2*1*21*1~NM1*1P*1*SAMPLE*GRACE****XX*1234567893~HL*3*2*22*0~NM1*IL*1*REMITSON*UNA****MI*R801~REF*6P*GRP100*SAMPLE EMPLOYERS GROUP~DMG*D8*19800502*F~DTP*346*D8*20260101~EB*1*IND*30^35~EB*C*IND*35***23*50~SE*14*0001~GE*1*42~IEA*1*000000042~'),
  (8000923,'<html><body>Sample benefits</body></html>');
INSERT INTO etrans (EtransNum,DateTimeTrans,ClearingHouseNum,Etype,PatNum,PlanNum,InsSubNum,Note,AckCode,EtransMessageTextNum,AckEtransNum) VALUES
  (8000921,@readday-INTERVAL 3 DAY+INTERVAL 570 MINUTE,@readclaimconnect,24,8000801,@eraplan,8000801,'Sample note','',8000921,8000922),
  (8000922,@readday-INTERVAL 3 DAY+INTERVAL 571 MINUTE,@readclaimconnect,25,8000801,@eraplan,8000801,'','',8000922,8000923),
  (8000923,@readday-INTERVAL 3 DAY+INTERVAL 571 MINUTE,@readclaimconnect,32,8000801,@eraplan,8000801,'','',8000923,0),
  (8000924,@readday-INTERVAL 2 DAY+INTERVAL 570 MINUTE,0,24,8000901,8000901,8000901,'','',8000921,8000925),
  (8000925,@readday-INTERVAL 2 DAY+INTERVAL 571 MINUTE,0,25,8000901,8000901,8000901,'','',8000922,0),
  (8000926,@readday-INTERVAL 1 DAY+INTERVAL 570 MINUTE,0,24,0,8000901,8000901,'Old note','',8000921,0);
/* What was used of the benefits elsewhere: of this year and of the last, for a coverage whose own benefits nothing else counts. */
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,InsPayAmt,DedApplied,WriteOff,Status,ClaimPaymentNum,PaymentRow,PlanNum,InsSubNum,DateCP,ProcDate,DateEntry,SecDateEntry,CodeSent,Percentage,
  BaseEst,InsEstTotal,PercentOverride,CopayAmt,CopayOverride,AllowedOverride,DedEst,DedEstOverride,InsEstTotalOverride,PaidOtherIns,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,LineNumber,Etrans835AttachNum) VALUES
  (8000921,0,0,8000901,0,0,0,120.5,50,0,3,0,0,8000901,8000901,'0001-01-01',@readday-INTERVAL 5 DAY,'0001-01-01',@readday-INTERVAL 5 DAY,'',-1,0,0,-1,-1,-1,-1,-1,-1,-1,-1,-1,-1,-1,0,0,0),
  (8000922,0,0,8000901,0,0,0,300,0,0,3,0,0,8000901,8000901,'0001-01-01',@readday-INTERVAL 1 YEAR,'0001-01-01',@readday-INTERVAL 1 YEAR,'',-1,0,0,-1,-1,-1,-1,-1,-1,-1,-1,-1,-1,-1,0,0,0);
/* Substitution codes of the newest plans: always, for molars, and never. */
INSERT INTO substitutionlink (SubstitutionLinkNum,PlanNum,CodeNum,SubstitutionCode,SubstOnlyIf) VALUES (8000921,8000901,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D2740'),'D2750',0),
  (8000922,8000901,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D2392'),'D2150',1),(8000923,8000401,(SELECT MIN(CodeNum) FROM procedurecode WHERE ProcCode='D2740'),'',3);
/* Sheets that are found by what they were made from (sheetfield.FieldType 3, a parameter): a lab case's slip, behind one that was deleted; the paper of a prescription; two slips of one referral source. */
INSERT INTO laboratory (LaboratoryNum,Description,Phone,Notes) VALUES (8001001,'Sample laboratory','(206)555-0101','');
INSERT INTO labcase (LabCaseNum,PatNum,LaboratoryNum,DateTimeCreated,ProvNum,Instructions) VALUES (8001001,8000012,8001001,@readday-INTERVAL 9 DAY,1,'Sample instructions'),
  (8001002,8000012,8001001,@readday-INTERVAL 8 DAY,1,'Without a slip');
INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,Sig,Disp,Refills,ProvNum) VALUES (8001001,8000012,@readday-INTERVAL 9 DAY,'Synthetic tablet','1 a day','10','0',1);
INSERT INTO sheet (SheetNum,SheetType,PatNum,DateTimeSheet,FontSize,FontName,Width,Height,InternalNote,Description,IsDeleted) VALUES
  (8001001,12,8000012,@readday-INTERVAL 9 DAY+INTERVAL 600 MINUTE,9,'Arial',850,1100,'','Lab Slip',1),(8001002,12,8000012,@readday-INTERVAL 8 DAY+INTERVAL 600 MINUTE,9,'Arial',850,1100,'Sample note','Lab Slip',0),
  (8001003,5,8000012,@readday-INTERVAL 9 DAY+INTERVAL 610 MINUTE,9,'Arial',425,550,'','Rx',0),(8001004,3,8000012,@readday-INTERVAL 9 DAY+INTERVAL 620 MINUTE,9,'Arial',550,850,'','Referral Slip',0),
  (8001005,3,8000012,@readday-INTERVAL 8 DAY+INTERVAL 620 MINUTE,9,'Arial',550,850,'','Referral Slip',0);
INSERT INTO sheetfield (SheetFieldNum,SheetNum,FieldType,FieldName,FieldValue,FontSize,FontName,XPos,YPos,Width,Height,ReportableName) VALUES (8001001,8001001,3,'LabCaseNum','8001001',0,'',0,0,0,0,''),
  (8001002,8001002,3,'LabCaseNum','8001001',0,'',0,0,0,0,''),(8001003,8001003,3,'RxNum','8001001',0,'',0,0,0,0,''),(8001004,8001004,3,'ReferralNum','8000011',0,'',0,0,0,0,''),
  (8001005,8001005,3,'ReferralNum','8000011',0,'',0,0,0,0,'');
