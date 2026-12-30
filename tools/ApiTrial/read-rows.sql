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
