/* Rows for the reads of the trial (tests/ApiTrialTests/Reads): Edit Patient, its referral windows and the Images module, of patients that no action uses; and
the dental school's evaluations, one of today's instructor and student and the old one: a category name, a row with the evaluation's scale, one with a scale of its own.
Every key is 8,000,000 or higher. Runs after practice.sql, whose clinics and users it names, and after column-rows.sql, which has the old evaluation. The patients' rows stand in ReadsTests.SQL_START too. */
SET @month=DATE_FORMAT(COALESCE(@trial_day,CURDATE()),'%Y-%m-01');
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
INSERT INTO documentadjust (DocumentAdjustNum,DocNum,Gamma,Sharpen,Smooth,IsAutoContrast,IsInverted,TrimStartMs,TrimEndMs) VALUES (8000001,8000001,1.2,10,0,1,0,0,0);
INSERT INTO imagedraw (ImageDrawNum,DocNum,MountNum,ColorDraw,ColorBack,DrawingSegment,DrawText,FontSize,DrawType,ImageAnnotVendor,Details,PearlLayer,BetterDiagLayer) VALUES
  (8000001,8000001,0,-65536,0,'','10,10;Sample text',12,0,0,'',0,0),(8000002,0,8000001,-65536,0,'10,10;50,50','',0,1,0,'',0,0);
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum,SSN,Birthdate,ChartNumber,EmployerNum,ResponsParty) VALUES
  (8000012,'Example','Gus',8000012,1,6000001,'000000002','1975-03-04','41',(SELECT MIN(EmployerNum) FROM employer),0),(8000013,'Example','Hal',8000012,1,6000001,'','2018-03-04','',0,8000012);
INSERT INTO guardian (GuardianNum,PatNumChild,PatNumGuardian,Relationship,IsGuardian) VALUES (8000001,8000013,8000012,0,1);
INSERT INTO patientrace (PatientRaceNum,PatNum,Race,CdcrecCode) VALUES (8000001,8000012,0,'2106-3');
INSERT INTO referral (ReferralNum,LName,FName,PatNum,SSN,IsDoctor) VALUES (8000011,'Example','Ivy',0,'000000003',1),(8000012,'Example','Gus',8000012,'000000002',0),(8000013,'Example','Joy',0,'',0);
INSERT INTO refattach (RefAttachNum,ReferralNum,PatNum,ItemOrder,RefDate,RefType,Note) VALUES (8000011,8000011,8000012,1,'2026-02-01',0,'Sample note'),(8000012,8000012,8000013,1,'2026-02-02',1,''),
  (8000013,8000011,8000013,2,'2026-02-03',0,'');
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
