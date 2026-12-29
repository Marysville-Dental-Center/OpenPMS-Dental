/*
Old rows by column, for the trial of the areas (tools/ApiTrial/README.md): for each date column a row with a zero date (0000-00-00), for each text column that may be NULL one with NULL.
Made by New-ColumnRows.ps1 from the schema and column-values.txt: change those, not this file.

Run it once, after old-rows.sql, on which it stands. Its keys are 7,100,000 and higher: each table has a hundred of its own, of which the first is its patient and what else its rows stand on. In
a row one column is odd and the others are as today; what can be hidden is hidden. All of it is made up.

Tables without rows here: anestheticdata anestheticrecord anesthmedsgiven anesthmedsintake anesthmedsinventory anesthmedsinventoryadj anesthmedsuppliers anesthvsdata apisubscription apptgeneralmessagesent apptnewpatthankyousent apptremindersent apptthankyousent asapcomm autocommexcludedate branding chatmsg chatuserattach chatuserod cloudaddress confirmationrequest deletedobj eclipboardimagecapture emailsecure emailsecureattach erouting eroutingaction eroutingactiondef eroutingdef eservicelog eserviceshortguid eservicesignal fhircontactpoint fhirsubscription instructor mobileappdevice mobiledatabyte mobilenotification msgtopaysent orionproc patientportalinvite paysuitepayment promotion promotionlog registrationkey reseller resellerservice schoolapproval schoolcoursesched sessiontoken smsphone toothgriddef userweb webschedrecall activeinstance databasemaintenance entrylog forkrecordlock loginattempt scheduledprocess signalod updatehistory wikilisthist wikipage wikipagehist.

Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
*/

SET NAMES utf8mb3;
SET @day=CAST(COALESCE(@trial_day,CURDATE()) AS DATE);
SET @old_sql_mode=@@SESSION.sql_mode, SESSION sql_mode='';
SET SESSION timestamp=UNIX_TIMESTAMP(@day + INTERVAL 12 HOUR);

-- accountingautopay
INSERT INTO accountingautopay (AccountingAutoPayNum,PayType,PickList) VALUES
  (7100101,7000012,NULL);

-- adjustment
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7100200,'Oldrow adjustment','Columns',7100200,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,ProcNum,DateEntry,ClinicNum,SecUserNumEntry) VALUES
  (7100201,'0000-00-00',-10,7100200,7000011,7000001,'',@day - INTERVAL 10 DAY,0,@day - INTERVAL 10 DAY,7000001,7000001);

-- alertitem
INSERT INTO alertitem (AlertItemNum,ClinicNum,Description,UserNum,SecDateTEntry) VALUES
  (7100301,-1,'Old alert',0,'0000-00-00');

-- allergy
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7100400,'Oldrow allergy','Columns',7100400,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO allergy (AllergyNum,AllergyDefNum,PatNum,DateAdverseReaction) VALUES
  (7100401,7001901,7100400,'0000-00-00');

-- appointmentrule
INSERT INTO appointmentrule (AppointmentRuleNum,RuleDesc,CodeStart,CodeEnd) VALUES
  (7100501,NULL,'OR010','OR010'),
  (7100502,'Old rule',NULL,'OR010'),
  (7100503,'Old rule','OR010',NULL);

-- apptview
INSERT INTO apptview (ApptViewNum,Description,ItemOrder,RowsPerIncr,ClinicNum) VALUES
  (7100601,NULL,990,1,7000001);

-- apptviewitem
INSERT INTO apptviewitem (ApptViewItemNum,ApptViewNum,ProvNum,ElementDesc) VALUES
  (7100701,7003201,0,NULL);

-- autocode
INSERT INTO autocode (AutoCodeNum,Description,IsHidden) VALUES
  (7100801,NULL,1);

-- autonote
INSERT INTO autonote (AutoNoteNum,AutoNoteName,MainText) VALUES
  (7100901,NULL,'Old note'),
  (7100902,'Old note',NULL);

-- autonotecontrol
INSERT INTO autonotecontrol (AutoNoteControlNum,Descript,ControlType,ControlLabel,ControlOptions) VALUES
  (7101001,NULL,'Text','',''),
  (7101002,'Old prompt 7101002',NULL,'',''),
  (7101003,'Old prompt 7101003','Text',NULL,''),
  (7101004,'Old prompt 7101004','Text','',NULL);

-- benefit
INSERT INTO benefit (BenefitNum,PlanNum,CovCatNum,Percent,CodeNum,SecDateTEntry,ToothRange) VALUES
  (7101101,7000002,7003201,80,0,'0000-00-00','');

-- benefityearlymax
INSERT INTO benefityearlymax (BenefitYearlyMaxNum,BenefitNum,BenefitDateTEntry,IsSeparate) VALUES
  (7101201,7101101,'0000-00-00',1);

-- canadiannetwork
INSERT INTO canadiannetwork (CanadianNetworkNum,Abbrev,Descript) VALUES
  (7101301,NULL,'Old network'),
  (7101302,'OLD',NULL);

-- carecreditwebresponse
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7101400,'Oldrow carecreditwebresponse','Columns',7101400,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO carecreditwebresponse (CareCreditWebResponseNum,PatNum,PayNum,Amount,ProcessingStatus,DateTimeEntry,DateTimePending,DateTimeCompleted,DateTimeExpired,DateTimeLastError,ClinicNum) VALUES
  (7101401,7101400,0,10,'Completed','0000-00-00','0001-01-01','0001-01-01','0001-01-01','0001-01-01',7000001),
  (7101402,7101400,0,10,'Completed','0001-01-01','0000-00-00','0001-01-01','0001-01-01','0001-01-01',7000001),
  (7101403,7101400,0,10,'Completed','0001-01-01','0001-01-01','0000-00-00','0001-01-01','0001-01-01',7000001),
  (7101404,7101400,0,10,'Completed','0001-01-01','0001-01-01','0001-01-01','0000-00-00','0001-01-01',7000001),
  (7101405,7101400,0,10,'Completed','0001-01-01','0001-01-01','0001-01-01','0001-01-01','0000-00-00',7000001);

-- carrier
INSERT INTO carrier (CarrierNum,CarrierName,IsHidden,SecUserNumEntry,SecDateEntry) VALUES
  (7101501,'Old carrier 7101501',1,7000001,'0000-00-00');

-- certemployee
INSERT INTO certemployee (CertEmployeeNum,EmployeeNum,DateCompleted,UserNum) VALUES
  (7101601,7000001,'0000-00-00',7000001);

-- claim
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7101700,'Oldrow claim','Columns',7101700,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,PlanNum,ProvTreat,ClaimFee,InsPayEst,PreAuthString,IsProsthesis,ReasonUnderPaid,ClaimNote,ClaimType,ProvBill,RefNumString,AccidentRelated,AccidentST,ClinicNum,AttachedFlags,AttachmentID,CanadianDateInitialLower,CanadianDateInitialUpper,InsSubNum,CanadaEstTreatStartDate,SecUserNumEntry,SecDateEntry,DateSentOrig) VALUES
  (7101701,7101700,'0000-00-00',@day - INTERVAL 10 DAY,'S',7000001,7000001,100,80,'','','','','P',7000001,'','','',7000001,'','','0001-01-01','0001-01-01',7000001,'0001-01-01',7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY),
  (7101702,7101700,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,NULL,7000001,7000001,100,80,'','','','','P',7000001,'','','',7000001,'','','0001-01-01','0001-01-01',7000001,'0001-01-01',7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY),
  (7101703,7101700,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S',7000001,7000001,100,80,'','','','',NULL,7000001,'','','',7000001,'','','0001-01-01','0001-01-01',7000001,'0001-01-01',7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY),
  (7101704,7101700,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S',7000001,7000001,100,80,'','','','','P',7000001,'','','',7000001,'','','0000-00-00','0001-01-01',7000001,'0001-01-01',7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY),
  (7101705,7101700,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S',7000001,7000001,100,80,'','','','','P',7000001,'','','',7000001,'','','0001-01-01','0000-00-00',7000001,'0001-01-01',7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY),
  (7101706,7101700,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S',7000001,7000001,100,80,'','','','','P',7000001,'','','',7000001,'','','0001-01-01','0001-01-01',7000001,'0000-00-00',7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,UnitQty,DateTP,SecDateEntry,DateComplete,ToothRange,Prosthesis,ClaimNote,MedicalCode,DiagnosticCode,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode) VALUES
  (7101701,7101700,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','',''),
  (7101702,7101700,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','',''),
  (7101703,7101700,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','',''),
  (7101704,7101700,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','',''),
  (7101705,7101700,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','',''),
  (7101706,7101700,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','','');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,BaseEst,InsEstTotal,InsEstTotalOverride,AllowedOverride,CopayAmt,PercentOverride,CopayOverride,DedEstOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,PlanNum,InsSubNum,DateCP,ProcDate,DateEntry,ClinicNum,CodeSent,Remarks) VALUES
  (7101701,7101701,7101701,7101700,7000001,100,80,80,80,-1,-1,-1,-1,-1,-1,-1,-1,-1,7000001,7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001,'OR020',''),
  (7101702,7101702,7101702,7101700,7000001,100,80,80,80,-1,-1,-1,-1,-1,-1,-1,-1,-1,7000001,7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001,'OR020',''),
  (7101703,7101703,7101703,7101700,7000001,100,80,80,80,-1,-1,-1,-1,-1,-1,-1,-1,-1,7000001,7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001,'OR020',''),
  (7101704,7101704,7101704,7101700,7000001,100,80,80,80,-1,-1,-1,-1,-1,-1,-1,-1,-1,7000001,7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001,'OR020',''),
  (7101705,7101705,7101705,7101700,7000001,100,80,80,80,-1,-1,-1,-1,-1,-1,-1,-1,-1,7000001,7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001,'OR020',''),
  (7101706,7101706,7101706,7101700,7000001,100,80,80,80,-1,-1,-1,-1,-1,-1,-1,-1,-1,7000001,7000001,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001,'OR020','');

-- claimattach
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7101800,'Oldrow claimattach','Columns',7101800,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,ClaimType,PlanNum,InsSubNum,ProvTreat,ProvBill,ClaimFee,InsPayEst,ClinicNum,SecDateEntry,PreAuthString,IsProsthesis,ReasonUnderPaid,ClaimNote,RefNumString,AccidentRelated,AccidentST,AttachedFlags,AttachmentID) VALUES
  (7101800,7101800,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S','P',7000001,7000001,7000001,7000001,100,80,7000001,@day - INTERVAL 10 DAY,'','','','','','','','','');
INSERT INTO claimattach (ClaimAttachNum,ClaimNum,DisplayedFileName,ActualFileName) VALUES
  (7101801,7101800,NULL,'old7101801.jpg'),
  (7101802,7101800,'old.jpg',NULL);

-- claimcondcodelog
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7101900,'Oldrow claimcondcodelog','Columns',7101900,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,ClaimType,PlanNum,InsSubNum,ProvTreat,ProvBill,ClaimFee,InsPayEst,ClinicNum,SecDateEntry,PreAuthString,IsProsthesis,ReasonUnderPaid,ClaimNote,RefNumString,AccidentRelated,AccidentST,AttachedFlags,AttachmentID) VALUES
  (7101900,7101900,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S','P',7000001,7000001,7000001,7000001,100,80,7000001,@day - INTERVAL 10 DAY,'','','','','','','','','');
INSERT INTO claimcondcodelog (ClaimCondCodeLogNum,ClaimNum,Code0,Code1,Code2,Code3,Code4,Code5,Code6,Code7,Code8,Code9,Code10) VALUES
  (7101901,7101900,NULL,'','','','','','','','','',''),
  (7101902,7101900,'',NULL,'','','','','','','','',''),
  (7101903,7101900,'','',NULL,'','','','','','','',''),
  (7101904,7101900,'','','',NULL,'','','','','','',''),
  (7101905,7101900,'','','','',NULL,'','','','','',''),
  (7101906,7101900,'','','','','',NULL,'','','','',''),
  (7101907,7101900,'','','','','','',NULL,'','','',''),
  (7101908,7101900,'','','','','','','',NULL,'','',''),
  (7101909,7101900,'','','','','','','','',NULL,'',''),
  (7101910,7101900,'','','','','','','','','',NULL,''),
  (7101911,7101900,'','','','','','','','','','',NULL);

-- claimform
INSERT INTO claimform (ClaimFormNum,Description,IsHidden,FontName,FontSize,UniqueID,Width,Height) VALUES
  (7102001,NULL,1,'Arial',9,'',850,1100),
  (7102002,'Old form',1,NULL,9,'',850,1100),
  (7102003,'Old form',1,'Arial',9,NULL,850,1100);

-- claimformitem
INSERT INTO claimformitem (ClaimFormItemNum,ClaimFormNum,ImageFileName,FieldName,FormatString) VALUES
  (7102101,7102001,NULL,'FixedText',''),
  (7102102,7102001,'',NULL,''),
  (7102103,7102001,'','FixedText',NULL);

-- claimpayment
INSERT INTO claimpayment (ClaimPaymentNum,CheckDate,CheckNum,BankBranch,ClinicNum,CarrierName,DateIssued,PayType,SecUserNumEntry,SecDateEntry) VALUES
  (7102201,'0000-00-00','7102201','',7000001,'',@day - INTERVAL 10 DAY,7000022,7000001,@day - INTERVAL 10 DAY),
  (7102202,@day - INTERVAL 10 DAY,'7102202','',7000001,'','0000-00-00',7000022,7000001,@day - INTERVAL 10 DAY),
  (7102203,@day - INTERVAL 10 DAY,'7102203','',7000001,'',@day - INTERVAL 10 DAY,7000022,7000001,'0000-00-00');

-- claimproc
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7102300,'Oldrow claimproc','Columns',7102300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,UnitQty,DateTP,SecDateEntry,DateComplete,ToothRange,Prosthesis,ClaimNote,MedicalCode,DiagnosticCode,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode) VALUES
  (7102300,7102300,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','','');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,ClaimType,PlanNum,InsSubNum,ProvTreat,ProvBill,ClaimFee,InsPayEst,ClinicNum,SecDateEntry,PreAuthString,IsProsthesis,ReasonUnderPaid,ClaimNote,RefNumString,AccidentRelated,AccidentST,AttachedFlags,AttachmentID) VALUES
  (7102300,7102300,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S','P',7000001,7000001,7000001,7000001,100,80,7000001,@day - INTERVAL 10 DAY,'','','','','','','','','');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,Remarks,PlanNum,DateCP,CodeSent,AllowedOverride,PercentOverride,CopayAmt,BaseEst,CopayOverride,ProcDate,DateEntry,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,ClinicNum,InsSubNum,PayPlanNum,SecUserNumEntry) VALUES
  (7102301,7102300,7102300,7102300,7000001,100,80,0,'',7000001,@day - INTERVAL 10 DAY,'OR020',-1,-1,-1,80,-1,'0000-00-00',@day - INTERVAL 10 DAY,-1,80,-1,-1,-1,-1,7000001,7000001,0,7000001);

-- claimsnapshot
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7102400,'Oldrow claimsnapshot','Columns',7102400,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,UnitQty,DateTP,SecDateEntry,DateComplete,ToothRange,Prosthesis,ClaimNote,MedicalCode,DiagnosticCode,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode) VALUES
  (7102400,7102400,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','','');
INSERT INTO claimsnapshot (ClaimSnapshotNum,ProcNum,ClaimType,InsPayEst,Fee,DateTEntry) VALUES
  (7102401,7102400,'P',80,100,'0000-00-00');

-- clearinghouse
INSERT INTO clearinghouse (ClearinghouseNum,Description,ExportPath,Payors,ISA05,SenderTIN,ISA07,ISA08,ISA15,Password,ResponsePath,ClientProgram,LoginID,SenderName,SenderTelephone,GS03,ClinicNum,IsEraDownloadAllowed,IsClaimExportAllowed,IsAttachmentSendAllowed) VALUES
  (7102501,NULL,'','','','','','OLD','','','','','','','','',7000001,0,0,0),
  (7102502,'Old clearinghouse',NULL,'','','','','OLD','','','','','','','','',7000001,0,0,0),
  (7102503,'Old clearinghouse','',NULL,'','','','OLD','','','','','','','','',7000001,0,0,0),
  (7102504,'Old clearinghouse','','',NULL,'','','OLD','','','','','','','','',7000001,0,0,0),
  (7102505,'Old clearinghouse','','','',NULL,'','OLD','','','','','','','','',7000001,0,0,0),
  (7102506,'Old clearinghouse','','','','',NULL,'OLD','','','','','','','','',7000001,0,0,0),
  (7102507,'Old clearinghouse','','','','','',NULL,'','','','','','','','',7000001,0,0,0),
  (7102508,'Old clearinghouse','','','','','','OLD',NULL,'','','','','','','',7000001,0,0,0),
  (7102509,'Old clearinghouse','','','','','','OLD','',NULL,'','','','','','',7000001,0,0,0),
  (7102510,'Old clearinghouse','','','','','','OLD','','',NULL,'','','','','',7000001,0,0,0),
  (7102511,'Old clearinghouse','','','','','','OLD','','','',NULL,'','','','',7000001,0,0,0),
  (7102512,'Old clearinghouse','','','','','','OLD','','','','',NULL,'','','',7000001,0,0,0),
  (7102513,'Old clearinghouse','','','','','','OLD','','','','','',NULL,'','',7000001,0,0,0),
  (7102514,'Old clearinghouse','','','','','','OLD','','','','','','',NULL,'',7000001,0,0,0),
  (7102515,'Old clearinghouse','','','','','','OLD','','','','','','','',NULL,7000001,0,0,0);

-- clinic
INSERT INTO clinic (ClinicNum,Description,Address,Address2,City,State,Zip,Phone,BankNumber,SmsContractDate,ItemOrder,Abbr,IsHidden) VALUES
  (7102601,NULL,'','','','','','','','0001-01-01',990,'OLD7102601',1),
  (7102602,'Old clinic 7102602',NULL,'','','','','','','0001-01-01',990,'OLD7102602',1),
  (7102603,'Old clinic 7102603','',NULL,'','','','','','0001-01-01',990,'OLD7102603',1),
  (7102604,'Old clinic 7102604','','',NULL,'','','','','0001-01-01',990,'OLD7102604',1),
  (7102605,'Old clinic 7102605','','','',NULL,'','','','0001-01-01',990,'OLD7102605',1),
  (7102606,'Old clinic 7102606','','','','',NULL,'','','0001-01-01',990,'OLD7102606',1),
  (7102607,'Old clinic 7102607','','','','','',NULL,'','0001-01-01',990,'OLD7102607',1),
  (7102608,'Old clinic 7102608','','','','','','',NULL,'0001-01-01',990,'OLD7102608',1),
  (7102609,'Old clinic 7102609','','','','','','','','0000-00-00',990,'OLD7102609',1);

-- clockevent
INSERT INTO clockevent (ClockEventNum,EmployeeNum,TimeEntered1,TimeDisplayed1,Note,TimeEntered2,TimeDisplayed2,OTimeHours,Rate2Hours,ClinicNum,Rate3Hours) VALUES
  (7102701,7000001,'0000-00-00',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR + INTERVAL 2 HOUR,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR + INTERVAL 2 HOUR,'-01:00:00','-01:00:00',7000001,'-01:00:00'),
  (7102702,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00','',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR + INTERVAL 2 HOUR,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR + INTERVAL 2 HOUR,'-01:00:00','-01:00:00',7000001,'-01:00:00'),
  (7102703,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'','0000-00-00',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR + INTERVAL 2 HOUR,'-01:00:00','-01:00:00',7000001,'-01:00:00');

-- computer
INSERT INTO computer (ComputerNum,CompName,LastHeartBeat) VALUES
  (7102801,NULL,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR),
  (7102802,'OLD-7102802','0000-00-00');

-- computerpref
INSERT INTO computerpref (ComputerPrefNum,ComputerName,SensorType,AtoZpath,DirectXFormat,ClinicNum) VALUES
  (7102901,'OLD-7102901',NULL,'','',7000001),
  (7102902,'OLD-7102902','D',NULL,'',7000001),
  (7102903,'OLD-7102903','D','',NULL,7000001);

-- contact
INSERT INTO contact (ContactNum,LName,FName,WkPhone,Fax,Notes) VALUES
  (7103001,NULL,'Contact','','',''),
  (7103002,'Oldrow',NULL,'','',''),
  (7103003,'Oldrow','Contact',NULL,'',''),
  (7103004,'Oldrow','Contact','',NULL,''),
  (7103005,'Oldrow','Contact','','',NULL);

-- covcat
INSERT INTO covcat (CovCatNum,Description,DefaultPercent,CovOrder,IsHidden) VALUES
  (7103101,NULL,-1,990,1);

-- covspan
INSERT INTO covspan (CovSpanNum,CovCatNum,FromCode,ToCode) VALUES
  (7103201,7003201,NULL,'OR010'),
  (7103202,7003201,'OR010',NULL);

-- creditcard
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7103300,'Oldrow creditcard','Columns',7103300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO creditcard (CreditCardNum,PatNum,Address,Zip,XChargeToken,CCNumberMasked,CCExpiration,DateStart,DateStop,PayPlanNum,PayConnectTokenExp,ClinicNum) VALUES
  (7103301,7103300,NULL,'','','XXXXXXXXXXXX0000','2020-01-31','0001-01-01','0001-01-01',0,'0001-01-01',7000001),
  (7103302,7103300,'',NULL,'','XXXXXXXXXXXX0000','2020-01-31','0001-01-01','0001-01-01',0,'0001-01-01',7000001),
  (7103303,7103300,'','',NULL,'XXXXXXXXXXXX0000','2020-01-31','0001-01-01','0001-01-01',0,'0001-01-01',7000001),
  (7103304,7103300,'','','',NULL,'2020-01-31','0001-01-01','0001-01-01',0,'0001-01-01',7000001),
  (7103305,7103300,'','','','XXXXXXXXXXXX0000','0000-00-00','0001-01-01','0001-01-01',0,'0001-01-01',7000001),
  (7103306,7103300,'','','','XXXXXXXXXXXX0000','2020-01-31','0000-00-00','0001-01-01',0,'0001-01-01',7000001),
  (7103307,7103300,'','','','XXXXXXXXXXXX0000','2020-01-31','0001-01-01','0000-00-00',0,'0001-01-01',7000001),
  (7103308,7103300,'','','','XXXXXXXXXXXX0000','2020-01-31','0001-01-01','0001-01-01',0,'0000-00-00',7000001);

-- custrefentry
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7103400,'Oldrow custrefentry','Columns',7103400,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO custrefentry (CustRefEntryNum,PatNumCust,PatNumRef,DateEntry,Note) VALUES
  (7103401,7103400,7103400,'0000-00-00','Old reference');

-- custreference
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7103500,'Oldrow custreference','Columns',7103500,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO custreference (CustReferenceNum,PatNum,DateMostRecent) VALUES
  (7103501,7103500,'0000-00-00');

-- dashboardar
INSERT INTO dashboardar (DashboardARNum,DateCalc) VALUES
  (7103601,'0000-00-00');

-- dashboardcell
INSERT INTO dashboardcell (DashboardCellNum,LastQueryTime) VALUES
  (7103701,'0000-00-00');

-- dbmlog
INSERT INTO dbmlog (DbmLogNum,UserNum,DateTimeEntry,MethodName,LogText) VALUES
  (7103801,7000001,'0000-00-00','Old','Old');

-- definition
INSERT INTO definition (DefNum,Category,ItemOrder,ItemName,ItemValue,IsHidden) VALUES
  (7103901,4,990,NULL,'',1),
  (7103902,4,990,'Old definition',NULL,1);

-- deposit
INSERT INTO deposit (DepositNum,DateDeposit,BankAccountInfo) VALUES
  (7104001,'0000-00-00',''),
  (7104002,@day - INTERVAL 10 DAY,NULL);

-- discountplansub
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7104100,'Oldrow discountplansub','Columns',7104100,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO discountplansub (DiscountSubNum,DiscountPlanNum,PatNum,DateEffective,DateTerm) VALUES
  (7104101,7002902,7104100,'0000-00-00','0001-01-01'),
  (7104102,7002902,7104100,'0001-01-01','0000-00-00');

-- disease
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7104200,'Oldrow disease','Columns',7104200,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO disease (DiseaseNum,PatNum,DiseaseDefNum,PatNote,DateStart,DateStop) VALUES
  (7104201,7104200,7104301,'','0000-00-00','0001-01-01'),
  (7104202,7104200,7104301,'',@day - INTERVAL 10 DAY,'0000-00-00');

-- diseasedef
INSERT INTO diseasedef (DiseaseDefNum,DiseaseName,ItemOrder,IsHidden) VALUES
  (7104301,NULL,990,1);

-- displayfield
INSERT INTO displayfield (DisplayFieldNum,InternalName,ItemOrder,Description) VALUES
  (7104401,NULL,990,'Old field'),
  (7104402,'',990,NULL);

-- documentmisc
INSERT INTO documentmisc (DocMiscNum,DateCreated) VALUES
  (7104501,'0000-00-00');

-- documentpair
INSERT INTO documentpair (DocumentPairNum,DocNumOriginal,DocNumDisplay,DateTCreated) VALUES
  (7104601,7002304,7002305,'0000-00-00');

-- dunning
INSERT INTO dunning (DunningNum,DunMessage,BillingType,AgeAccount,MessageBold,ClinicNum) VALUES
  (7104701,NULL,7000010,90,'',7000001),
  (7104702,'Old message',7000010,90,NULL,7000001);

-- eform
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7104800,'Oldrow eform','Columns',7104800,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO eform (EFormNum,PatNum,DateTimeShown,Description,DateTEdited,MaxWidth,Status,DateTimeSubmitted) VALUES
  (7104801,7104800,'0000-00-00','Old form',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,450,3,'0001-01-01'),
  (7104802,7104800,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'Old form','0000-00-00',450,3,'0001-01-01'),
  (7104803,7104800,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'Old form',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,450,3,'0000-00-00');

-- eformdef
INSERT INTO eformdef (EFormDefNum,Description,DateTCreated,IsInternalHidden,MaxWidth) VALUES
  (7104901,'Old form','0000-00-00',1,450);

-- eformfield
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7105000,'Oldrow eformfield','Columns',7105000,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO eform (EFormNum,PatNum,Description,DateTimeShown,DateTEdited,Status,MaxWidth) VALUES
  (7105000,7105000,'Old form',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,3,450);
INSERT INTO eformfield (EFormFieldNum,EFormNum,PatNum,ValueLabel,FontScale,DateTimeSig) VALUES
  (7105001,7105000,7105000,'Old field',100,'0000-00-00');

-- ehramendment
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7105100,'Oldrow ehramendment','Columns',7105100,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO ehramendment (EhrAmendmentNum,PatNum,Description,DateTRequest,DateTAcceptDeny,DateTAppend) VALUES
  (7105101,7105100,'Old amendment','0000-00-00','0001-01-01','0001-01-01'),
  (7105102,7105100,'Old amendment',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00','0001-01-01'),
  (7105103,7105100,'Old amendment',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0001-01-01','0000-00-00');

-- ehrcareplan
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7105200,'Oldrow ehrcareplan','Columns',7105200,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO ehrcareplan (EhrCarePlanNum,PatNum,DatePlanned) VALUES
  (7105201,7105200,'0000-00-00');

-- ehrmeasureevent
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7105300,'Oldrow ehrmeasureevent','Columns',7105300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO ehrmeasureevent (EhrMeasureEventNum,DateTEvent,PatNum,DateStartTobacco) VALUES
  (7105301,'0000-00-00',7105300,'0001-01-01'),
  (7105302,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7105300,'0000-00-00');

-- ehrnotperformed
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7105400,'Oldrow ehrnotperformed','Columns',7105400,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO ehrnotperformed (EhrNotPerformedNum,PatNum,ProvNum,DateEntry) VALUES
  (7105401,7105400,7000001,'0000-00-00');

-- ehrpatient
INSERT INTO ehrpatient (PatNum,DischargeDate) VALUES
  (7105501,'0000-00-00');
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7105501,'Oldrow ehrpatient','Column',7105501,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');

-- ehrsummaryccd
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7105600,'Oldrow ehrsummaryccd','Columns',7105600,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO ehrsummaryccd (EhrSummaryCcdNum,PatNum,DateSummary) VALUES
  (7105601,7105600,'0000-00-00');

-- electid
INSERT INTO electid (ElectIDNum,PayorID,CarrierName,ProviderTypes,Comments) VALUES
  (7105701,NULL,'Old payer','',''),
  (7105702,'OLD7105702',NULL,'',''),
  (7105703,'OLD7105703','Old payer',NULL,''),
  (7105704,'OLD7105704','Old payer','',NULL);

-- emailattach
INSERT INTO emailattach (EmailAttachNum,EmailMessageNum,DisplayedFileName,ActualFileName) VALUES
  (7105801,7002202,NULL,'old7105801.txt'),
  (7105802,7002202,'old.txt',NULL);

-- emailmessageuid
INSERT INTO emailmessageuid (EmailMessageUidNum,MsgId,RecipientAddress) VALUES
  (7105901,NULL,'office@example.com');

-- emailtemplate
INSERT INTO emailtemplate (EmailTemplateNum,Subject,BodyText,Description) VALUES
  (7106001,NULL,'Old template','Old template'),
  (7106002,'Old template',NULL,'Old template');

-- employee
INSERT INTO employee (EmployeeNum,LName,FName,MiddleI,IsHidden,ClockStatus) VALUES
  (7106101,NULL,'Employee','',1,'Home'),
  (7106102,'Oldrow',NULL,'',1,'Home'),
  (7106103,'Oldrow','Employee',NULL,1,'Home'),
  (7106104,'Oldrow','Employee','',1,NULL);

-- employer
INSERT INTO employer (EmployerNum,EmpName,Address,Address2,City,State,Zip,Phone) VALUES
  (7106201,NULL,'','','','','',''),
  (7106202,'Old employer 7106202',NULL,'','','','',''),
  (7106203,'Old employer 7106203','',NULL,'','','',''),
  (7106204,'Old employer 7106204','','',NULL,'','',''),
  (7106205,'Old employer 7106205','','','',NULL,'',''),
  (7106206,'Old employer 7106206','','','','',NULL,''),
  (7106207,'Old employer 7106207','','','','','',NULL);

-- encounter
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7106300,'Oldrow encounter','Columns',7106300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO encounter (EncounterNum,PatNum,ProvNum,CodeValue,CodeSystem,DateEncounter) VALUES
  (7106301,7106300,7000001,'185349003','SNOMEDCT','0000-00-00');

-- eobattach
INSERT INTO eobattach (EobAttachNum,ClaimPaymentNum,DateTCreated,FileName) VALUES
  (7106401,7003201,'0000-00-00','old7106401.jpg');

-- equipment
INSERT INTO equipment (EquipmentNum,Description,SerialNumber,ModelYear,DatePurchased,DateSold,DateEntry,DateCheckedOut,DateExpectedBack) VALUES
  (7106501,'Old equipment',NULL,'12',@day - INTERVAL 10 DAY,'0001-01-01',@day - INTERVAL 10 DAY,'0001-01-01','0001-01-01'),
  (7106502,'Old equipment','OLD',NULL,@day - INTERVAL 10 DAY,'0001-01-01',@day - INTERVAL 10 DAY,'0001-01-01','0001-01-01'),
  (7106503,'Old equipment','OLD','12','0000-00-00','0001-01-01',@day - INTERVAL 10 DAY,'0001-01-01','0001-01-01'),
  (7106504,'Old equipment','OLD','12',@day - INTERVAL 10 DAY,'0000-00-00',@day - INTERVAL 10 DAY,'0001-01-01','0001-01-01'),
  (7106505,'Old equipment','OLD','12',@day - INTERVAL 10 DAY,'0001-01-01','0000-00-00','0001-01-01','0001-01-01'),
  (7106506,'Old equipment','OLD','12',@day - INTERVAL 10 DAY,'0001-01-01',@day - INTERVAL 10 DAY,'0000-00-00','0001-01-01'),
  (7106507,'Old equipment','OLD','12',@day - INTERVAL 10 DAY,'0001-01-01',@day - INTERVAL 10 DAY,'0001-01-01','0000-00-00');

-- etrans
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7106600,'Oldrow etrans','Columns',7106600,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,ClaimType,PlanNum,InsSubNum,ProvTreat,ProvBill,ClaimFee,InsPayEst,ClinicNum,SecDateEntry,PreAuthString,IsProsthesis,ReasonUnderPaid,ClaimNote,RefNumString,AccidentRelated,AccidentST,AttachedFlags,AttachmentID) VALUES
  (7106600,7106600,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S','P',7000001,7000001,7000001,7000001,100,80,7000001,@day - INTERVAL 10 DAY,'','','','','','','','','');
INSERT INTO etrans (EtransNum,DateTimeTrans,ClaimNum,CarrierNum,PatNum,AckCode,Note,PlanNum,InsSubNum,UserNum) VALUES
  (7106601,'0000-00-00',7106600,7000001,7106600,'','',7000001,7000001,7000001),
  (7106602,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7106600,7000001,7106600,NULL,'',7000001,7000001,7000001),
  (7106603,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7106600,7000001,7106600,'',NULL,7000001,7000001,7000001);

-- etrans835attach
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7106700,'Oldrow etrans835attach','Columns',7106700,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,ClaimType,PlanNum,InsSubNum,ProvTreat,ProvBill,ClaimFee,InsPayEst,ClinicNum,SecDateEntry,PreAuthString,IsProsthesis,ReasonUnderPaid,ClaimNote,RefNumString,AccidentRelated,AccidentST,AttachedFlags,AttachmentID) VALUES
  (7106700,7106700,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S','P',7000001,7000001,7000001,7000001,100,80,7000001,@day - INTERVAL 10 DAY,'','','','','','','','','');
INSERT INTO etrans835attach (Etrans835AttachNum,EtransNum,ClaimNum,DateTimeEntry) VALUES
  (7106701,7106601,7106700,'0000-00-00');

-- evaluation
INSERT INTO evaluation (EvaluationNum,InstructNum,StudentNum,EvalTitle,DateEval) VALUES
  (7106801,7000001,7000001,'Old evaluation','0000-00-00');

-- fee
INSERT INTO fee (FeeNum,Amount,FeeSched,CodeNum,ClinicNum,ProvNum,SecUserNumEntry,SecDateEntry,DateEffective) VALUES
  (7106901,10,7000002,7000007,7000001,0,7000001,'0000-00-00','0001-01-01'),
  (7106902,10,7000002,7000007,7000001,0,7000001,'0001-01-01','0000-00-00');

-- feesched
INSERT INTO feesched (FeeSchedNum,Description,ItemOrder,IsHidden,SecUserNumEntry,SecDateEntry) VALUES
  (7107001,NULL,990,1,7000001,'0001-01-01'),
  (7107002,'Old fees',990,1,7000001,'0000-00-00');

-- feeschednote
INSERT INTO feeschednote (FeeSchedNoteNum,FeeSchedNum,Note,DateEntry,SecUserNumEntry,SecDateEntry) VALUES
  (7107101,7000002,'Old note','0000-00-00',7000001,'0001-01-01'),
  (7107102,7000002,'Old note','0001-01-01',7000001,'0000-00-00');

-- forkgrouppermission
INSERT INTO forkgrouppermission (ForkGroupPermNum,NewerDate,UserGroupNum,PermType) VALUES
  (7107201,'0000-00-00',7000001,10001);

-- forkreleasepart
INSERT INTO forkreleasepart (ForkReleasePartNum,PartType,FileName,DateCreated) VALUES
  (7107301,1,'old7107301','0000-00-00');

-- forksetting
INSERT INTO forksetting (ForkSettingNum,SettingKey,DateTEdit) VALUES
  (7107401,'OldRow7107401','0000-00-00');

-- formpat
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7107500,'Oldrow formpat','Columns',7107500,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO formpat (FormPatNum,PatNum,FormDateTime) VALUES
  (7107501,7107500,'0000-00-00');

-- glidewellacct
INSERT INTO glidewellacct (GlidewellAcctNum,AccountNumber,DateTimeExpires) VALUES
  (7107601,'OLD7107601','0000-00-00');

-- grouppermission
INSERT INTO grouppermission (GroupPermNum,NewerDate,UserGroupNum,PermType) VALUES
  (7107701,'0000-00-00',7000001,16);

-- histappointment
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7107800,'Oldrow histappointment','Columns',7107800,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO histappointment (HistApptNum,HistUserNum,HistDateTStamp,HistApptAction,PatNum,AptStatus,Pattern,Confirmed,Op,ProvNum,AptDateTime,ClinicNum,DateTimeArrived,DateTimeSeated,DateTimeDismissed,DateTimeAskedToArrive,SecUserNumEntry,SecDateTEntry) VALUES
  (7107801,7000001,'0000-00-00',1,7107800,1,'/XXXX/',7000014,7000001,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0001-01-01','0001-01-01','0001-01-01','0001-01-01',7000001,'0001-01-01'),
  (7107802,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,1,7107800,1,'/XXXX/',7000014,7000001,7000001,'0000-00-00',7000001,'0001-01-01','0001-01-01','0001-01-01','0001-01-01',7000001,'0001-01-01'),
  (7107803,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,1,7107800,1,'/XXXX/',7000014,7000001,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0000-00-00','0001-01-01','0001-01-01','0001-01-01',7000001,'0001-01-01'),
  (7107804,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,1,7107800,1,'/XXXX/',7000014,7000001,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0001-01-01','0000-00-00','0001-01-01','0001-01-01',7000001,'0001-01-01'),
  (7107805,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,1,7107800,1,'/XXXX/',7000014,7000001,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0001-01-01','0001-01-01','0000-00-00','0001-01-01',7000001,'0001-01-01'),
  (7107806,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,1,7107800,1,'/XXXX/',7000014,7000001,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0001-01-01','0001-01-01','0001-01-01','0000-00-00',7000001,'0001-01-01'),
  (7107807,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,1,7107800,1,'/XXXX/',7000014,7000001,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0001-01-01','0001-01-01','0001-01-01','0001-01-01',7000001,'0000-00-00');

-- imagingdevicesetting
INSERT INTO imagingdevicesetting (ImagingDeviceSettingNum,SettingKey,DateTEdit) VALUES
  (7107901,'OldRow7107901','0000-00-00');

-- insbluebook
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7108000,'Oldrow insbluebook','Columns',7108000,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,UnitQty,DateTP,SecDateEntry,DateComplete,ToothRange,Prosthesis,ClaimNote,MedicalCode,DiagnosticCode,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode) VALUES
  (7108000,7108000,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','','');
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,ClaimType,PlanNum,InsSubNum,ProvTreat,ProvBill,ClaimFee,InsPayEst,ClinicNum,SecDateEntry,PreAuthString,IsProsthesis,ReasonUnderPaid,ClaimNote,RefNumString,AccidentRelated,AccidentST,AttachedFlags,AttachmentID) VALUES
  (7108000,7108000,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'S','P',7000001,7000001,7000001,7000001,100,80,7000001,@day - INTERVAL 10 DAY,'','','','','','','','','');
INSERT INTO insbluebook (InsBlueBookNum,ProcCodeNum,CarrierNum,PlanNum,InsPayAmt,DateTEntry,ProcNum,ProcDate,ClaimType,ClaimNum) VALUES
  (7108001,7000002,7000001,7000001,80,'0000-00-00',7108000,@day - INTERVAL 10 DAY,'P',7108000),
  (7108002,7000002,7000001,7000001,80,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7108000,'0000-00-00','P',7108000);

-- insbluebooklog
INSERT INTO insbluebooklog (InsBlueBookLogNum,DateTEntry,Description) VALUES
  (7108101,'0000-00-00','Old entry');

-- insfilingcode
INSERT INTO insfilingcode (InsFilingCodeNum,Descript,EclaimCode,ItemOrder) VALUES
  (7108201,NULL,'',990),
  (7108202,'Old filing code',NULL,990);

-- insfilingcodesubtype
INSERT INTO insfilingcodesubtype (InsFilingCodeSubtypeNum,InsFilingCodeNum,Descript) VALUES
  (7108301,7108201,NULL);

-- insplan
INSERT INTO insplan (PlanNum,GroupName,GroupNum,FeeSched,PlanType,ClaimFormNum,EmployerNum,CarrierNum,TrojanID,DivisionNo,IsHidden,SecUserNumEntry,SecDateEntry,BillingType) VALUES
  (7108401,'Old plan','7108401',7000001,'',7000001,7000001,7000001,'','',1,7000001,'0000-00-00',7000010);

-- inssub
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7108500,'Oldrow inssub','Columns',7108500,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,DateEffective,DateTerm,ReleaseInfo,AssignBen,SubscriberID,SecUserNumEntry,SecDateEntry) VALUES
  (7108501,7000001,7108500,'0000-00-00','0001-01-01',1,1,'OLD7108501',7000001,'0001-01-01'),
  (7108502,7000001,7108500,'2015-01-01','0000-00-00',1,1,'OLD7108502',7000001,'0001-01-01'),
  (7108503,7000001,7108500,'2015-01-01','0001-01-01',1,1,'OLD7108503',7000001,'0000-00-00');

-- installmentplan
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7108600,'Oldrow installmentplan','Columns',7108600,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO installmentplan (InstallmentPlanNum,PatNum,DateAgreement,DateFirstPayment,MonthlyPayment) VALUES
  (7108601,7108600,'0000-00-00','0001-01-01',10),
  (7108602,7108600,'0001-01-01','0000-00-00',10);

-- insverify
INSERT INTO insverify (InsVerifyNum,DateLastVerified,UserNum,VerifyType,FKey,DateLastAssigned,DateTimeEntry) VALUES
  (7108701,'0000-00-00',7000001,1,7000002,'0001-01-01','0001-01-01'),
  (7108702,@day - INTERVAL 10 DAY,7000001,1,7000002,'0000-00-00','0001-01-01'),
  (7108703,@day - INTERVAL 10 DAY,7000001,1,7000002,'0001-01-01','0000-00-00');

-- insverifyhist
INSERT INTO insverifyhist (InsVerifyHistNum,DateLastVerified,UserNum,VerifyType,FKey,DateLastAssigned,DateTimeEntry) VALUES
  (7108801,'0000-00-00',7000001,1,7000002,'0001-01-01','0001-01-01'),
  (7108802,@day - INTERVAL 10 DAY,7000001,1,7000002,'0000-00-00','0001-01-01'),
  (7108803,@day - INTERVAL 10 DAY,7000001,1,7000002,'0001-01-01','0000-00-00');

-- intervention
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7108900,'Oldrow intervention','Columns',7108900,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO intervention (InterventionNum,PatNum,ProvNum,CodeValue,CodeSystem,DateEntry) VALUES
  (7108901,7108900,7000001,'OLD','SNOMEDCT','0000-00-00');

-- journalentry
INSERT INTO journalentry (JournalEntryNum,TransactionNum,AccountNum,DateDisplayed,Memo,Splits,CheckNumber,SecUserNumEntry,SecDateTEntry) VALUES
  (7109001,7119001,7002801,'0000-00-00','Old entry','','',7000001,'0001-01-01'),
  (7109002,7119001,7002801,@day - INTERVAL 10 DAY,NULL,'','',7000001,'0001-01-01'),
  (7109003,7119001,7002801,@day - INTERVAL 10 DAY,'Old entry',NULL,'',7000001,'0001-01-01'),
  (7109004,7119001,7002801,@day - INTERVAL 10 DAY,'Old entry','',NULL,7000001,'0001-01-01'),
  (7109005,7119001,7002801,@day - INTERVAL 10 DAY,'Old entry','','',7000001,'0000-00-00');

-- labcase
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7109100,'Oldrow labcase','Columns',7109100,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO labcase (LabCaseNum,PatNum,LaboratoryNum,DateTimeDue,DateTimeCreated,DateTimeSent,DateTimeRecd,DateTimeChecked,ProvNum,Instructions) VALUES
  (7109101,7109100,7109201,'0000-00-00',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0001-01-01','0001-01-01','0001-01-01',7000001,''),
  (7109102,7109100,7109201,'0001-01-01','0000-00-00','0001-01-01','0001-01-01','0001-01-01',7000001,''),
  (7109103,7109100,7109201,'0001-01-01',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00','0001-01-01','0001-01-01',7000001,''),
  (7109104,7109100,7109201,'0001-01-01',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0001-01-01','0000-00-00','0001-01-01',7000001,''),
  (7109105,7109100,7109201,'0001-01-01',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0001-01-01','0001-01-01','0000-00-00',7000001,''),
  (7109106,7109100,7109201,'0001-01-01',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0001-01-01','0001-01-01','0001-01-01',7000001,NULL);

-- laboratory
INSERT INTO laboratory (LaboratoryNum,Description,Phone,Notes,IsHidden) VALUES
  (7109201,NULL,'','',1),
  (7109202,'Old laboratory',NULL,'',1),
  (7109203,'Old laboratory','',NULL,1);

-- labresult
INSERT INTO labresult (LabResultNum,LabPanelNum,DateTimeTest,TestName) VALUES
  (7109301,7003201,'0000-00-00','Old test');

-- labturnaround
INSERT INTO labturnaround (LabTurnaroundNum,LaboratoryNum,Description,DaysPublished,DaysActual) VALUES
  (7109401,7109201,NULL,10,14);

-- language
INSERT INTO language (LanguageNum,EnglishComments,ClassType,English) VALUES
  (7109501,NULL,'OldRows','Old text'),
  (7109502,'',NULL,'Old text'),
  (7109503,'','OldRows',NULL);

-- languageforeign
INSERT INTO languageforeign (LanguageForeignNum,ClassType,English,Culture,Translation,Comments) VALUES
  (7109601,NULL,'Old text','xx-XX','Old text',''),
  (7109602,'OldRows',NULL,'xx-XX','Old text',''),
  (7109603,'OldRows','Old text',NULL,'Old text',''),
  (7109604,'OldRows','Old text','xx-XX',NULL,''),
  (7109605,'OldRows','Old text','xx-XX','Old text',NULL);

-- letter
INSERT INTO letter (LetterNum,Description,BodyText) VALUES
  (7109701,NULL,'Old letter'),
  (7109702,'Old letter',NULL);

-- lettermerge
INSERT INTO lettermerge (LetterMergeNum,Description,TemplateName,DataFileName) VALUES
  (7109801,NULL,'',''),
  (7109802,'Old merge',NULL,''),
  (7109803,'Old merge','',NULL);

-- lettermergefield
INSERT INTO lettermergefield (FieldNum,LetterMergeNum,FieldName) VALUES
  (7109901,7109801,NULL);

-- maintitem
INSERT INTO maintitem (MaintItemNum,ItemName,IntervalCount,DateAnchor,IsHidden,SecUserNumEntry,SecDateTEntry) VALUES
  (7110001,'Old maintenance',1,'0000-00-00',1,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR),
  (7110002,'Old maintenance',1,'0001-01-01',1,7000001,'0000-00-00');

-- maintrecord
INSERT INTO maintrecord (MaintRecordNum,MaintItemNum,DateDone,DateDue,UserNum,SecDateTEntry,DateTCorrected) VALUES
  (7110101,7110001,'0000-00-00','0001-01-01',7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0001-01-01'),
  (7110102,7110001,@day - INTERVAL 10 DAY,'0000-00-00',7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0001-01-01'),
  (7110103,7110001,@day - INTERVAL 10 DAY,'0001-01-01',7000001,'0000-00-00','0001-01-01'),
  (7110104,7110001,@day - INTERVAL 10 DAY,'0001-01-01',7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00');

-- medicalorder
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7110200,'Oldrow medicalorder','Columns',7110200,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO medicalorder (MedicalOrderNum,PatNum,DateTimeOrder,Description,ProvNum) VALUES
  (7110201,7110200,'0000-00-00','Old order',7000001);

-- medication
INSERT INTO medication (MedicationNum,MedName,GenericNum,Notes,IsHidden) VALUES
  (7110301,NULL,7110301,'',1),
  (7110302,'Old medicine 7110302',7110302,NULL,1);

-- medlab
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7110400,'Oldrow medlab','Columns',7110400,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO medlab (MedLabNum,PatNum,ProvNum,SpecimenID,ObsTestID,DateTimeCollected,DateTimeEntered,DateTimeReported,ResultStatus) VALUES
  (7110401,7110400,7000001,'OLD-7110401','001','0000-00-00',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'F'),
  (7110402,7110400,7000001,'OLD-7110402','001',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'F'),
  (7110403,7110400,7000001,'OLD-7110403','001',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00','F');

-- medlabresult
INSERT INTO medlabresult (MedLabResultNum,MedLabNum,ObsID,DateTimeObs) VALUES
  (7110501,7003201,'7110501','0000-00-00');

-- medlabspecimen
INSERT INTO medlabspecimen (MedLabSpecimenNum,MedLabNum,SpecimenID,DateTimeCollected) VALUES
  (7110601,7003201,'OLD-7110601','0000-00-00');

-- mountdef
INSERT INTO mountdef (MountDefNum,Description,ItemOrder,Width,Height) VALUES
  (7110701,NULL,990,100,100);

-- operatory
INSERT INTO operatory (OperatoryNum,OpName,Abbrev,ItemOrder,IsHidden,ClinicNum) VALUES
  (7110801,NULL,'OLD',990,1,7000001),
  (7110802,'Old operatory',NULL,990,1,7000001);

-- orthocase
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7110900,'Oldrow orthocase','Columns',7110900,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO orthocase (OrthoCaseNum,PatNum,ProvNum,ClinicNum,Fee,BandingDate,DebondDate,DebondDateExpected,SecDateTEntry,SecUserNumEntry) VALUES
  (7110901,7110900,7000001,7000001,1000,'0000-00-00','0001-01-01','0001-01-01','0001-01-01',7000001),
  (7110902,7110900,7000001,7000001,1000,@day - INTERVAL 10 DAY,'0000-00-00','0001-01-01','0001-01-01',7000001),
  (7110903,7110900,7000001,7000001,1000,@day - INTERVAL 10 DAY,'0001-01-01','0000-00-00','0001-01-01',7000001),
  (7110904,7110900,7000001,7000001,1000,@day - INTERVAL 10 DAY,'0001-01-01','0001-01-01','0000-00-00',7000001);

-- orthochart
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7111000,'Oldrow orthochart','Columns',7111000,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO orthochartrow (OrthoChartRowNum,PatNum,DateTimeService,UserNum,ProvNum) VALUES
  (7111000,7111000,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,7000001);
INSERT INTO orthochart (OrthoChartNum,PatNum,DateService,FieldName,FieldValue,UserNum,ProvNum,OrthoChartRowNum) VALUES
  (7111001,7111000,'0000-00-00','Old field','Old value',7000001,7000001,7111000);

-- orthochartlog
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7111100,'Oldrow orthochartlog','Columns',7111100,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO orthochartlog (OrthoChartLogNum,PatNum,DateTimeLog,DateTimeService,UserNum,ProvNum,OrthoChartRowNum) VALUES
  (7111101,7111100,'0000-00-00',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,7000001,0),
  (7111102,7111100,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00',7000001,7000001,0);

-- orthochartrow
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7111200,'Oldrow orthochartrow','Columns',7111200,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO orthochartrow (OrthoChartRowNum,PatNum,DateTimeService,UserNum,ProvNum) VALUES
  (7111201,7111200,'0000-00-00',7000001,7000001);

-- orthohardware
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7111300,'Oldrow orthohardware','Columns',7111300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO orthohardware (OrthoHardwareNum,PatNum,DateExam,ToothRange,IsHidden) VALUES
  (7111301,7111300,'0000-00-00','8,9',1);

-- orthoplanlink
INSERT INTO orthoplanlink (OrthoPlanLinkNum,OrthoCaseNum,SecDateTEntry,SecUserNumEntry) VALUES
  (7111401,7110901,'0000-00-00',7000001);

-- orthoproclink
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7111500,'Oldrow orthoproclink','Columns',7111500,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,UnitQty,DateTP,SecDateEntry,DateComplete,ToothRange,Prosthesis,ClaimNote,MedicalCode,DiagnosticCode,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode) VALUES
  (7111500,7111500,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','','');
INSERT INTO orthoproclink (OrthoProcLinkNum,OrthoCaseNum,ProcNum,SecDateTEntry,SecUserNumEntry,ProcLinkType) VALUES
  (7111501,7110901,7111500,'0000-00-00',7000001,1);

-- orthoschedule
INSERT INTO orthoschedule (OrthoScheduleNum,BandingDateOverride,DebondDateOverride) VALUES
  (7111601,'0000-00-00','0001-01-01'),
  (7111602,'0001-01-01','0000-00-00');

-- patfield
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7111700,'Oldrow patfield','Columns',7111700,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO patfield (PatFieldNum,PatNum,FieldName,FieldValue,SecUserNumEntry,SecDateEntry) VALUES
  (7111701,7111700,NULL,'Old value',7000001,'0001-01-01'),
  (7111702,7111700,'Old field','Old value',7000001,'0000-00-00');

-- patfielddef
INSERT INTO patfielddef (PatFieldDefNum,FieldName,ItemOrder,IsHidden) VALUES
  (7111801,NULL,990,1);

-- patient
INSERT INTO patient (PatNum,LName,FName,MiddleI,Preferred,Birthdate,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,Guarantor,CreditType,Email,Salutation,PriProv,FeeSched,BillingType,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,DateFirstVisit,ClinicNum,HasIns,TrophyFolder,Ward,Language,Title,SecUserNumEntry) VALUES
  (7111901,NULL,'Column','','','1980-05-02','','','','','','','','','',7111901,'','','',7000001,7000001,7000010,'','','','','','','','','','2015-03-02',7000001,'','','','','',7000001),
  (7111902,'Oldrow patient',NULL,'','','1980-05-02','','','','','','','','','',7111902,'','','',7000001,7000001,7000010,'','','','','','','','','','2015-03-02',7000001,'','','','','',7000001);

-- patientlink
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112000,'Oldrow patientlink','Columns',7112000,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO patientlink (PatientLinkNum,PatNumFrom,PatNumTo,DateTimeLink) VALUES
  (7112001,7112000,7000001,'0000-00-00');

-- payconnectresponseweb
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112100,'Oldrow payconnectresponseweb','Columns',7112100,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO payconnectresponseweb (PayConnectResponseWebNum,PatNum,PayNum,ProcessingStatus,DateTimeEntry,DateTimePending,DateTimeCompleted,DateTimeExpired,DateTimeLastError,LogGuid) VALUES
  (7112101,7112100,0,'Completed','0000-00-00','0001-01-01','0001-01-01','0001-01-01','0001-01-01',''),
  (7112102,7112100,0,'Completed','0001-01-01','0000-00-00','0001-01-01','0001-01-01','0001-01-01',''),
  (7112103,7112100,0,'Completed','0001-01-01','0001-01-01','0000-00-00','0001-01-01','0001-01-01',''),
  (7112104,7112100,0,'Completed','0001-01-01','0001-01-01','0001-01-01','0000-00-00','0001-01-01',''),
  (7112105,7112100,0,'Completed','0001-01-01','0001-01-01','0001-01-01','0001-01-01','0000-00-00',''),
  (7112106,7112100,0,'Completed','0001-01-01','0001-01-01','0001-01-01','0001-01-01','0001-01-01',NULL);

-- payment
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112200,'Oldrow payment','Columns',7112200,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,CheckNum,BankBranch,PatNum,ClinicNum,DateEntry,SecUserNumEntry) VALUES
  (7112201,7000012,'0000-00-00',10,'','',7112200,7000001,@day - INTERVAL 10 DAY,7000001);
INSERT INTO paysplit (SplitNum,PayNum,PatNum,SplitAmt,DatePay,ProcDate,DateEntry,ProvNum,ClinicNum) VALUES
  (7112201,7112201,7112200,10,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,7000001,7000001);

-- payortype
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112300,'Oldrow payortype','Columns',7112300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO payortype (PayorTypeNum,PatNum,DateStart,SopCode) VALUES
  (7112301,7112300,'0000-00-00','1');

-- payperiod
INSERT INTO payperiod (PayPeriodNum,DateStart,DateStop,DatePaycheck) VALUES
  (7112401,'0000-00-00','2012-01-14','2012-01-19'),
  (7112402,'2012-01-01','0000-00-00','2012-01-19'),
  (7112403,'2012-01-01','2012-01-14','0000-00-00');

-- payplan
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112500,'Oldrow payplan','Columns',7112500,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,Note,PlanNum,CompletedAmt,InsSubNum,NumberOfPayments,PayAmt,DatePayPlanStart,DateInterestStart) VALUES
  (7112501,7112500,7112500,@day - INTERVAL 10 DAY,'',0,100,0,2,50,'0000-00-00','0001-01-01'),
  (7112502,7112500,7112500,@day - INTERVAL 10 DAY,'',0,100,0,2,50,@day - INTERVAL 10 DAY,'0000-00-00');
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,PatNum,Guarantor,ChargeDate,Principal,ProvNum,ClinicNum,SecDateTEntry,Note) VALUES
  (7112501,7112501,7112500,7112500,@day - INTERVAL 10 DAY,100,7000001,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,''),
  (7112502,7112502,7112500,7112500,@day - INTERVAL 10 DAY,100,7000001,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'');

-- payplancharge
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112600,'Oldrow payplancharge','Columns',7112600,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,DatePayPlanStart,NumberOfPayments,PayAmt,CompletedAmt,Note) VALUES
  (7112600,7112600,7112600,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,2,50,100,'');
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Note,ProvNum,ClinicNum,ProcNum,SecDateTEntry) VALUES
  (7112601,7112600,7112600,7112600,'0000-00-00',10,'',7000001,7000001,0,'0001-01-01'),
  (7112602,7112600,7112600,7112600,@day - INTERVAL 10 DAY,10,'',7000001,7000001,0,'0000-00-00');

-- payplanlink
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112700,'Oldrow payplanlink','Columns',7112700,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,DatePayPlanStart,NumberOfPayments,PayAmt,CompletedAmt,Note) VALUES
  (7112700,7112700,7112700,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,2,50,100,'');
INSERT INTO payplanlink (PayPlanLinkNum,PayPlanNum,LinkType,FKey,SecDateTEntry) VALUES
  (7112701,7112700,2,7003201,'0000-00-00');

-- payplanperiodskipped
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112800,'Oldrow payplanperiodskipped','Columns',7112800,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,DatePayPlanStart,NumberOfPayments,PayAmt,CompletedAmt,Note) VALUES
  (7112800,7112800,7112800,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,2,50,100,'');
INSERT INTO payplanperiodskipped (PayPlanPeriodSkippedNum,PayPlanNum,PeriodDate,SecUserNumEntry,SecDateTEntry) VALUES
  (7112801,7112800,'0000-00-00',7000001,'0001-01-01'),
  (7112802,7112800,@day - INTERVAL 10 DAY,7000001,'0000-00-00');

-- paysplit
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7112900,'Oldrow paysplit','Columns',7112900,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,UnitQty,DateTP,SecDateEntry,DateComplete,ToothRange,Prosthesis,ClaimNote,MedicalCode,DiagnosticCode,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode) VALUES
  (7112900,7112900,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','','');
INSERT INTO payment (PayNum,PatNum,PayType,PayDate,DateEntry,PayAmt,ClinicNum,CheckNum,BankBranch) VALUES
  (7112900,7112900,7000012,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,10,7000001,'','');
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,PayPlanNum,DatePay,ProcNum,DateEntry,ClinicNum,SecUserNumEntry) VALUES
  (7112901,10,7112900,@day - INTERVAL 10 DAY,7112900,7000001,0,'0000-00-00',7112900,@day - INTERVAL 10 DAY,7000001,7000001);

-- pearlrequest
INSERT INTO pearlrequest (PearlRequestNum,RequestId,DocNum,RequestStatus,DateTSent,DateTChecked) VALUES
  (7113001,'old7113001',7002305,2,'0000-00-00','0001-01-01'),
  (7113002,'old7113002',7002305,2,@day - INTERVAL 10 DAY,'0000-00-00');

-- periomeasure
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7113100,'Oldrow periomeasure','Columns',7113100,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO perioexam (PerioExamNum,PatNum,ExamDate,ProvNum) VALUES
  (7113100,7113100,@day - INTERVAL 10 DAY,7000001);
INSERT INTO periomeasure (PerioMeasureNum,PerioExamNum,SequenceType,IntTooth,ToothValue,MBvalue,Bvalue,DBvalue,MLvalue,Lvalue,DLvalue,SecDateTEntry) VALUES
  (7113101,7113100,4,3,-1,3,3,3,3,3,3,'0000-00-00');

-- pharmacy
INSERT INTO pharmacy (PharmacyNum,PharmID,StoreName,Phone,Fax,Address,Address2,City,State,Zip,Note) VALUES
  (7113201,NULL,'Old pharmacy','','','','','','','',''),
  (7113202,'',NULL,'','','','','','','',''),
  (7113203,'','Old pharmacy',NULL,'','','','','','',''),
  (7113204,'','Old pharmacy','',NULL,'','','','','',''),
  (7113205,'','Old pharmacy','','',NULL,'','','','',''),
  (7113206,'','Old pharmacy','','','',NULL,'','','',''),
  (7113207,'','Old pharmacy','','','','',NULL,'','',''),
  (7113208,'','Old pharmacy','','','','','',NULL,'',''),
  (7113209,'','Old pharmacy','','','','','','',NULL,''),
  (7113210,'','Old pharmacy','','','','','','','',NULL);

-- phonenumber
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7113300,'Oldrow phonenumber','Columns',7113300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO phonenumber (PhoneNumberNum,PatNum,PhoneNumberVal) VALUES
  (7113301,7113300,NULL);

-- popup
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7113400,'Oldrow popup','Columns',7113400,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO popup (PopupNum,PatNum,Description,IsDisabled,UserNum,DateTimeEntry,DateTimeDisabled) VALUES
  (7113401,7113400,'Old popup',1,7000001,'0000-00-00','0001-01-01'),
  (7113402,7113400,'Old popup',1,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00');

-- preference
INSERT INTO preference (PrefNum,Comments) VALUES
  (7113501,NULL);

-- printer
INSERT INTO printer (PrinterNum,ComputerNum,PrinterName) VALUES
  (7113601,7102801,NULL);

-- procbutton
INSERT INTO procbutton (ProcButtonNum,Description,ItemOrder,ButtonImage) VALUES
  (7113701,NULL,990,''),
  (7113702,'Old button',990,NULL);

-- proccodenote
INSERT INTO proccodenote (ProcCodeNoteNum,CodeNum,ProvNum,Note,ProcTime,ProcStatus) VALUES
  (7113801,7000006,7000001,NULL,'/X/',2),
  (7113802,7000006,7000001,'',NULL,2);

-- procedurecode
INSERT INTO procedurecode (CodeNum,ProcCode,Descript,AbbrDesc,ProcTime,ProcCat,TreatArea,DefaultNote,AlternateCode1,MedicalCode,LaymanTerm,SubstitutionCode) VALUES
  (7113901,'X7113901',NULL,'old','/X/',7000033,3,'','','','',''),
  (7113902,'X7113902','Old code',NULL,'/X/',7000033,3,'','','','',''),
  (7113903,'X7113903','Old code','old',NULL,7000033,3,'','','','',''),
  (7113904,'X7113904','Old code','old','/X/',7000033,3,NULL,'','','',''),
  (7113905,'X7113905','Old code','old','/X/',7000033,3,'',NULL,'','',''),
  (7113906,'X7113906','Old code','old','/X/',7000033,3,'','',NULL,'',''),
  (7113907,'X7113907','Old code','old','/X/',7000033,3,'','','',NULL,''),
  (7113908,'X7113908','Old code','old','/X/',7000033,3,'','','','',NULL);

-- procmultivisit
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7114000,'Oldrow procmultivisit','Columns',7114000,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,UnitQty,DateTP,SecDateEntry,DateComplete,ToothRange,Prosthesis,ClaimNote,MedicalCode,DiagnosticCode,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode) VALUES
  (7114000,7114000,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','','');
INSERT INTO procmultivisit (ProcMultiVisitNum,ProcNum,SecDateTEntry,PatNum) VALUES
  (7114001,7114000,'0000-00-00',7114000);

-- program
INSERT INTO program (ProgramNum,ProgName,ProgDesc,Note) VALUES
  (7114101,NULL,'Old program link',''),
  (7114102,'',NULL,''),
  (7114103,'','Old program link',NULL);

-- programproperty
INSERT INTO programproperty (ProgramPropertyNum,ProgramNum,PropertyDesc,PropertyValue,ClinicNum) VALUES
  (7114201,7114101,NULL,'',0),
  (7114202,7114101,'Old property',NULL,0);

-- provider
INSERT INTO provider (ProvNum,Abbr,ItemOrder,LName,FName,MI,Suffix,FeeSched,SSN,StateLicense,DEANum,IsHidden,BlueCrossID,MedicaidID,NationalProvID,CanadianOfficeNum,Birthdate,DateTerm) VALUES
  (7114301,NULL,990,'Oldrow','Provider','','',7000001,'','','',1,'','','','','0001-01-01','0001-01-01'),
  (7114302,'OLD7114302',990,NULL,'Provider','','',7000001,'','','',1,'','','','','0001-01-01','0001-01-01'),
  (7114303,'OLD7114303',990,'Oldrow',NULL,'','',7000001,'','','',1,'','','','','0001-01-01','0001-01-01'),
  (7114304,'OLD7114304',990,'Oldrow','Provider',NULL,'',7000001,'','','',1,'','','','','0001-01-01','0001-01-01'),
  (7114305,'OLD7114305',990,'Oldrow','Provider','',NULL,7000001,'','','',1,'','','','','0001-01-01','0001-01-01'),
  (7114306,'OLD7114306',990,'Oldrow','Provider','','',7000001,NULL,'','',1,'','','','','0001-01-01','0001-01-01'),
  (7114307,'OLD7114307',990,'Oldrow','Provider','','',7000001,'',NULL,'',1,'','','','','0001-01-01','0001-01-01'),
  (7114308,'OLD7114308',990,'Oldrow','Provider','','',7000001,'','',NULL,1,'','','','','0001-01-01','0001-01-01'),
  (7114309,'OLD7114309',990,'Oldrow','Provider','','',7000001,'','','',1,NULL,'','','','0001-01-01','0001-01-01'),
  (7114310,'OLD7114310',990,'Oldrow','Provider','','',7000001,'','','',1,'',NULL,'','','0001-01-01','0001-01-01'),
  (7114311,'OLD7114311',990,'Oldrow','Provider','','',7000001,'','','',1,'','',NULL,'','0001-01-01','0001-01-01'),
  (7114312,'OLD7114312',990,'Oldrow','Provider','','',7000001,'','','',1,'','','',NULL,'0001-01-01','0001-01-01'),
  (7114313,'OLD7114313',990,'Oldrow','Provider','','',7000001,'','','',1,'','','','','0000-00-00','0001-01-01'),
  (7114314,'OLD7114314',990,'Oldrow','Provider','','',7000001,'','','',1,'','','','','0001-01-01','0000-00-00');

-- providerident
INSERT INTO providerident (ProviderIdentNum,ProvNum,PayorID,IDNumber) VALUES
  (7114401,7000003,NULL,'7114401'),
  (7114402,7000003,'OLD01',NULL);

-- question
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7114500,'Oldrow question','Columns',7114500,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO question (QuestionNum,PatNum,Description,Answer) VALUES
  (7114501,7114500,NULL,''),
  (7114502,7114500,'Old question',NULL);

-- questiondef
INSERT INTO questiondef (QuestionDefNum,Description,ItemOrder) VALUES
  (7114601,NULL,990);

-- quickpastecat
INSERT INTO quickpastecat (QuickPasteCatNum,Description,ItemOrder,DefaultForTypes) VALUES
  (7114701,NULL,990,''),
  (7114702,'Old notes',990,NULL);

-- quickpastenote
INSERT INTO quickpastenote (QuickPasteNoteNum,QuickPasteCatNum,Note,Abbreviation) VALUES
  (7114801,7114701,NULL,''),
  (7114802,7114701,'Old note',NULL);

-- recalltype
INSERT INTO recalltype (RecallTypeNum,Description,DefaultInterval,TimePattern,Procedures) VALUES
  (7114901,'Old recall',393216,NULL,'OR010'),
  (7114902,'Old recall',393216,'/XX/',NULL);

-- reconcile
INSERT INTO reconcile (ReconcileNum,AccountNum,DateReconcile) VALUES
  (7115001,7002801,'0000-00-00');

-- recurringcharge
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7115100,'Oldrow recurringcharge','Columns',7115100,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO recurringcharge (RecurringChargeNum,PatNum,ClinicNum,DateTimeCharge,ChargeStatus,UserNum,PayNum) VALUES
  (7115101,7115100,7000001,'0000-00-00',1,7000001,0);

-- referral
INSERT INTO referral (ReferralNum,LName,FName,MName,SSN,ST,Telephone,Address,Address2,City,Zip,Note,Phone2,IsHidden,Title,EMail,PatNum,NationalProvID) VALUES
  (7115201,NULL,'Referral','','','','','','','','','','',1,'','',0,''),
  (7115202,'Oldrow',NULL,'','','','','','','','','','',1,'','',0,''),
  (7115203,'Oldrow','Referral',NULL,'','','','','','','','','',1,'','',0,''),
  (7115204,'Oldrow','Referral','',NULL,'','','','','','','','',1,'','',0,''),
  (7115205,'Oldrow','Referral','','',NULL,'','','','','','','',1,'','',0,''),
  (7115206,'Oldrow','Referral','','','',NULL,'','','','','','',1,'','',0,''),
  (7115207,'Oldrow','Referral','','','','',NULL,'','','','','',1,'','',0,''),
  (7115208,'Oldrow','Referral','','','','','',NULL,'','','','',1,'','',0,''),
  (7115209,'Oldrow','Referral','','','','','','',NULL,'','','',1,'','',0,''),
  (7115210,'Oldrow','Referral','','','','','','','',NULL,'','',1,'','',0,''),
  (7115211,'Oldrow','Referral','','','','','','','','',NULL,'',1,'','',0,''),
  (7115212,'Oldrow','Referral','','','','','','','','','',NULL,1,'','',0,''),
  (7115213,'Oldrow','Referral','','','','','','','','','','',1,NULL,'',0,''),
  (7115214,'Oldrow','Referral','','','','','','','','','','',1,'',NULL,0,''),
  (7115215,'Oldrow','Referral','','','','','','','','','','',1,'','',0,NULL);

-- repeatcharge
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7115300,'Oldrow repeatcharge','Columns',7115300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO repeatcharge (RepeatChargeNum,PatNum,ProcCode,ChargeAmt,DateStart,DateStop,Note,IsEnabled) VALUES
  (7115301,7115300,'OR010',10,'0000-00-00','0001-01-01','',0),
  (7115302,7115300,'OR010',10,@day - INTERVAL 10 DAY,'0000-00-00','',0);

-- reqneeded
INSERT INTO reqneeded (ReqNeededNum,Descript) VALUES
  (7115401,NULL);

-- reqstudent
INSERT INTO reqstudent (ReqStudentNum,ReqNeededNum,Descript,ProvNum,PatNum,DateCompleted,ProcNum) VALUES
  (7115501,7115401,NULL,7000001,0,'0001-01-01',0),
  (7115502,7115401,'Old requirement',7000001,0,'0000-00-00',0);

-- rxdef
INSERT INTO rxdef (RxDefNum,Drug,Sig,Disp,Refills,Notes) VALUES
  (7115601,NULL,'','','',''),
  (7115602,'Old medicine',NULL,'','',''),
  (7115603,'Old medicine','',NULL,'',''),
  (7115604,'Old medicine','','',NULL,''),
  (7115605,'Old medicine','','','',NULL);

-- schedule
INSERT INTO schedule (ScheduleNum,SchedDate,StartTime,StopTime,SchedType,ProvNum,Note,EmployeeNum,ClinicNum) VALUES
  (7115701,'0000-00-00','08:00:00','09:00:00',1,7000001,'',0,7000001),
  (7115702,@day + INTERVAL 33 DAY,'08:00:00','09:00:00',1,7000001,NULL,0,7000001);

-- schoolclass
INSERT INTO schoolclass (SchoolClassNum,GradYear,Descript) VALUES
  (7115801,2012,NULL);

-- schoolcourse
INSERT INTO schoolcourse (SchoolCourseNum,CourseID,Descript,DateStart,DateEnd) VALUES
  (7115901,NULL,'Old course','0001-01-01','0001-01-01'),
  (7115902,'OLD',NULL,'0001-01-01','0001-01-01'),
  (7115903,'OLD','Old course','0000-00-00','0001-01-01'),
  (7115904,'OLD','Old course','0001-01-01','0000-00-00');

-- screen
INSERT INTO screen (ScreenNum,Birthdate,ScreenGroupNum,Comments,SheetNum) VALUES
  (7116001,'2005-01-01',7116101,NULL,0);

-- screengroup
INSERT INTO screengroup (ScreenGroupNum,Description,SGDate,ProvNum) VALUES
  (7116101,NULL,@day - INTERVAL 10 DAY,7000001),
  (7116102,'Old screening','0000-00-00',7000001);

-- sheet
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7116200,'Oldrow sheet','Columns',7116200,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO sheet (SheetNum,SheetType,PatNum,DateTimeSheet,FontSize,FontName,Width,Height,InternalNote,ClinicNum,DateTSheetEdited,DateTimeSubmitted) VALUES
  (7116201,6,7116200,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,9,'Arial',850,1100,'',7000001,'0000-00-00','0001-01-01'),
  (7116202,6,7116200,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,9,'Arial',850,1100,'',7000001,'0001-01-01','0000-00-00');

-- sheetdef
INSERT INTO sheetdef (SheetDefNum,Description,SheetType,FontSize,FontName,Width,Height,DateTCreated) VALUES
  (7116301,NULL,6,9,'Arial',850,1100,'0001-01-01'),
  (7116302,'Old form',6,9,NULL,850,1100,'0001-01-01'),
  (7116303,'Old form',6,9,'Arial',850,1100,'0000-00-00');

-- sheetfield
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7116400,'Oldrow sheetfield','Columns',7116400,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO sheet (SheetNum,PatNum,SheetType,DateTimeSheet,FontSize,FontName,Width,Height,ClinicNum,InternalNote) VALUES
  (7116400,7116400,6,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,9,'Arial',850,1100,7000001,'');
INSERT INTO sheetfield (SheetFieldNum,SheetNum,FieldType,FieldName,FieldValue,FontSize,FontName,Width,Height,ReportableName,DateTimeSig) VALUES
  (7116401,7116400,2,'','Old text',9,'Arial',100,20,'','0000-00-00');

-- sheetfielddef
INSERT INTO sheetfielddef (SheetFieldDefNum,SheetDefNum,FieldType,FieldName,FieldValue,FontSize,FontName,Width,Height,ReportableName) VALUES
  (7116501,7116301,2,NULL,'Old text',9,'Arial',100,20,''),
  (7116502,7116301,2,'','Old text',9,NULL,100,20,''),
  (7116503,7116301,2,'','Old text',9,'Arial',100,20,NULL);

-- sigbutdef
INSERT INTO sigbutdef (SigButDefNum,ButtonText,ButtonIndex,ComputerName) VALUES
  (7116601,NULL,99,'OLD'),
  (7116602,'Old button',99,NULL);

-- sigelementdef
INSERT INTO sigelementdef (SigElementDefNum,SigText,Sound,ItemOrder) VALUES
  (7116701,NULL,'',990),
  (7116702,'Old text',NULL,990);

-- sigmessage
INSERT INTO sigmessage (SigMessageNum,ButtonText,MessageDateTime,AckDateTime) VALUES
  (7116801,'Old button','0000-00-00',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR),
  (7116802,'Old button',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00');

-- site
INSERT INTO site (SiteNum,Description,Note,ProvNum) VALUES
  (7116901,NULL,'',7000001);

-- smsfrommobile
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7117000,'Oldrow smsfrommobile','Columns',7117000,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO smsfrommobile (SmsFromMobileNum,PatNum,ClinicNum,MsgText,DateTimeReceived,MobilePhoneNumber,IsHidden,GuidMessage) VALUES
  (7117001,7117000,7000001,'Old text','0000-00-00','2065550136',1,'old7117001');

-- smstomobile
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7117100,'Oldrow smstomobile','Columns',7117100,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO smstomobile (SmsToMobileNum,PatNum,ClinicNum,DateTimeSent,IsHidden,SecUserNumEntry) VALUES
  (7117101,7117100,7000001,'0000-00-00',1,7000001);

-- sshhostkey
INSERT INTO sshhostkey (SshHostKeyNum,Host,Port,KeyType,FingerprintSha256,UserNum,DateTStored,DateTRefused) VALUES
  (7117201,'old7117201.example.com',22,'ssh-ed25519','old',7000001,'0000-00-00','0001-01-01'),
  (7117202,'old7117202.example.com',22,'ssh-ed25519','old',7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00');

-- supplier
INSERT INTO supplier (SupplierNum,Name,Phone,CustomerId,Website,UserName,Password,Note) VALUES
  (7117301,NULL,'','','','','',''),
  (7117302,'Old supplier',NULL,'','','','',''),
  (7117303,'Old supplier','',NULL,'','','',''),
  (7117304,'Old supplier','','',NULL,'','',''),
  (7117305,'Old supplier','','','',NULL,'',''),
  (7117306,'Old supplier','','','','',NULL,''),
  (7117307,'Old supplier','','','','','',NULL);

-- supply
INSERT INTO supply (SupplyNum,SupplierNum,CatalogNumber,Descript,Category,ItemOrder,IsHidden) VALUES
  (7117401,7000001,NULL,'Old supply',7000021,990,1),
  (7117402,7000001,'OLD',NULL,7000021,990,1);

-- supplycount
INSERT INTO supplycount (SupplyCountNum,CountStatus,UserNum,DateTimeEntry,DateTimeClosed) VALUES
  (7117501,1,7000001,'0000-00-00','0001-01-01'),
  (7117502,1,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'0000-00-00');

-- supplycountline
INSERT INTO supplycountline (SupplyCountLineNum,SupplyCountNum,SupplyNum,LotNumber,DateExpiry,UserNum,DateTimeEntry) VALUES
  (7117601,7117501,7002702,'7117601','0000-00-00',7000001,'0001-01-01'),
  (7117602,7117501,7002702,'7117602','0001-01-01',7000001,'0000-00-00');

-- supplyledger
INSERT INTO supplyledger (SupplyLedgerNum,SupplyNum,ProcNum,PatNum,UserNum,DateTimeEntry,Reason) VALUES
  (7117701,7002702,0,0,7000001,'0000-00-00','Old entry');

-- supplylot
INSERT INTO supplylot (SupplyLotNum,SupplyNum,LotNumber,DateExpiry,DateTimeEntry) VALUES
  (7117801,7002702,'7117801','0000-00-00','0001-01-01'),
  (7117802,7002702,'7117802','0001-01-01','0000-00-00');

-- supplyneeded
INSERT INTO supplyneeded (SupplyNeededNum,Description) VALUES
  (7117901,NULL);

-- supplyorder
INSERT INTO supplyorder (SupplyOrderNum,SupplierNum,DatePlaced,Note,UserNum,DateReceived) VALUES
  (7118001,7000001,'0000-00-00','',7000001,@day - INTERVAL 10 DAY),
  (7118002,7000001,@day - INTERVAL 10 DAY,NULL,7000001,@day - INTERVAL 10 DAY),
  (7118003,7000001,@day - INTERVAL 10 DAY,'',7000001,'0000-00-00');

-- supplyorderitem
INSERT INTO supplyorderitem (SupplyOrderItemNum,SupplyOrderNum,SupplyNum,Qty,Price,DateReceived) VALUES
  (7118101,7118001,7002702,1,1,'0000-00-00');

-- supplyprocpending
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7118200,'Oldrow supplyprocpending','Columns',7118200,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,ProcFee,Surf,ToothNum,ProcStatus,ProvNum,DateEntryC,ClinicNum,CodeNum,UnitQty,DateTP,SecDateEntry,DateComplete,ToothRange,Prosthesis,ClaimNote,MedicalCode,DiagnosticCode,CodeMod1,CodeMod2,CodeMod3,CodeMod4,RevCode) VALUES
  (7118200,7118200,@day - INTERVAL 10 DAY,100,'MO','14',2,7000001,@day - INTERVAL 10 DAY,7000001,7000002,1,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,@day - INTERVAL 10 DAY,'','','','','','','','','','');
INSERT INTO supplyprocpending (SupplyProcPendingNum,ProcNum,PatNum,UserNum,DateTimeEntry) VALUES
  (7118201,7118200,7118200,7000001,'0000-00-00');

-- taskhist
INSERT INTO taskhist (TaskHistNum,UserNumHist,DateTStamp,TaskNum,TaskListNum,DateTask,Descript,TaskStatus,DateTimeEntry,UserNum,DateTimeFinished,DateTimeOriginal) VALUES
  (7118301,7000001,'0000-00-00',7002103,7000001,'0001-01-01','Old task',2,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0001-01-01','0001-01-01'),
  (7118302,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7002103,7000001,'0000-00-00','Old task',2,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0001-01-01','0001-01-01'),
  (7118303,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7002103,7000001,'0001-01-01','Old task',2,'0000-00-00',7000001,'0001-01-01','0001-01-01'),
  (7118304,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7002103,7000001,'0001-01-01','Old task',2,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0000-00-00','0001-01-01'),
  (7118305,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7002103,7000001,'0001-01-01','Old task',2,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,7000001,'0001-01-01','0000-00-00');

-- tasklist
INSERT INTO tasklist (TaskListNum,Descript,Parent,DateTL,DateTimeEntry) VALUES
  (7118401,'Old list',7000001,'0000-00-00',@day - INTERVAL 10 DAY + INTERVAL 9 HOUR),
  (7118402,'Old list',7000001,'0001-01-01','0000-00-00');

-- tasknote
INSERT INTO tasknote (TaskNoteNum,TaskNum,UserNum,DateTimeNote,Note) VALUES
  (7118501,7002103,7000001,'0000-00-00','Old note');

-- terminalactive
INSERT INTO terminalactive (TerminalActiveNum,ComputerName,PatNum) VALUES
  (7118601,NULL,0);

-- timeadjust
INSERT INTO timeadjust (TimeAdjustNum,EmployeeNum,TimeEntry,RegHours,Note,ClinicNum,SecuUserNumEntry) VALUES
  (7118701,7000001,'0000-00-00','01:00:00','',7000001,7000001),
  (7118702,7000001,@day - INTERVAL 10 DAY + INTERVAL 9 HOUR,'01:00:00',NULL,7000001,7000001);

-- toolbutitem
INSERT INTO toolbutitem (ToolButItemNum,ProgramNum,ButtonText) VALUES
  (7118801,7114101,NULL);

-- toothinitial
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7118900,'Oldrow toothinitial','Columns',7118900,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO toothinitial (ToothInitialNum,PatNum,ToothNum,DrawingSegment,SecDateTEntry) VALUES
  (7118901,7118900,NULL,'','0001-01-01'),
  (7118902,7118900,'3','','0000-00-00');

-- transaction
INSERT INTO transaction (TransactionNum,DateTimeEntry,UserNum,PayNum) VALUES
  (7119001,'0000-00-00',7000001,0);

-- transactioninvoice
INSERT INTO transactioninvoice (TransactionInvoiceNum,FileName,InvoiceData) VALUES
  (7119101,'old.pdf',NULL);

-- treatplandecline
INSERT INTO treatplandecline (TreatPlanDeclineNum,TreatPlanNum,DateTDeclined) VALUES
  (7119201,7000120,'0000-00-00');

-- tsitranslog
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7119300,'Oldrow tsitranslog','Columns',7119300,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO tsitranslog (TsiTransLogNum,PatNum,UserNum,TransType,TransDateTime,ClinicNum) VALUES
  (7119301,7119300,7000001,1,'0000-00-00',7000001);

-- usergroup
INSERT INTO usergroup (UserGroupNum,Description) VALUES
  (7119401,NULL);

-- userod
INSERT INTO userod (UserNum,UserName,Password,EmployeeNum,ClinicNum,ProvNum,IsHidden,DateTFail) VALUES
  (7119501,NULL,'',0,0,0,1,'0001-01-01'),
  (7119502,'oldrows.7119502',NULL,0,0,0,1,'0001-01-01'),
  (7119503,'oldrows.7119503','',0,0,0,1,'0000-00-00');
INSERT INTO usergroupattach (UserGroupAttachNum,UserNum,UserGroupNum) VALUES
  (7119501,7119501,7000001),
  (7119502,7119502,7000001),
  (7119503,7119503,7000001);

-- userquery
INSERT INTO userquery (QueryNum,Description,FileName,QueryText) VALUES
  (7119601,NULL,'','SELECT 1'),
  (7119602,'Old query',NULL,'SELECT 1');

-- vaccineobs
INSERT INTO vaccineobs (VaccineObsNum,VaccinePatNum,DateObs) VALUES
  (7119701,7003201,'0000-00-00');

-- vaccinepat
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7119800,'Oldrow vaccinepat','Columns',7119800,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO vaccinepat (VaccinePatNum,VaccineDefNum,DateTimeStart,DateTimeEnd,PatNum,UserNum,ProvNumOrdering,ProvNumAdminister,DateExpire) VALUES
  (7119801,7003201,'0000-00-00','0001-01-01',7119800,7000001,7000001,7000001,'0001-01-01'),
  (7119802,7003201,'0001-01-01','0000-00-00',7119800,7000001,7000001,7000001,'0001-01-01'),
  (7119803,7003201,'0001-01-01','0001-01-01',7119800,7000001,7000001,7000001,'0000-00-00');

-- xchargetransaction
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7119900,'Oldrow xchargetransaction','Columns',7119900,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO xchargetransaction (XChargeTransactionNum,TransType,Amount,PatNum,TransactionDateTime) VALUES
  (7119901,'Purchase',10,7119900,'0000-00-00');

-- xwebresponse
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,BillingType,ClinicNum,Birthdate,DateFirstVisit,MiddleI,Preferred,SSN,Address,Address2,City,State,Zip,HmPhone,WkPhone,WirelessPhone,CreditType,Email,Salutation,ImageFolder,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,StudentStatus,MedicaidID,EmploymentNote,County,HasIns,TrophyFolder,Ward,Language,Title) VALUES
  (7120000,'Oldrow xwebresponse','Columns',7120000,7000001,7000010,7000001,'1980-05-02','2015-03-02','','','','','','','','','','','','','','','','','','','','','','','','','','','','');
INSERT INTO xwebresponse (XWebResponseNum,PatNum,ProvNum,ClinicNum,DateTEntry,DateTUpdate,TransactionStatus,HpfExpiration,Amount,AccountExpirationDate,LogGuid) VALUES
  (7120001,7120000,7000001,7000001,'0000-00-00','0001-01-01',3,'0001-01-01',10,'0001-01-01',''),
  (7120002,7120000,7000001,7000001,'0001-01-01','0000-00-00',3,'0001-01-01',10,'0001-01-01',''),
  (7120003,7120000,7000001,7000001,'0001-01-01','0001-01-01',3,'0000-00-00',10,'0001-01-01',''),
  (7120004,7120000,7000001,7000001,'0001-01-01','0001-01-01',3,'0001-01-01',10,'0000-00-00',''),
  (7120005,7120000,7000001,7000001,'0001-01-01','0001-01-01',3,'0001-01-01',10,'0001-01-01',NULL);

-- zipcode
INSERT INTO zipcode (ZipCodeNum,ZipCodeDigits,City,State) VALUES
  (7120101,NULL,'Ambervale','WA'),
  (7120102,'98101',NULL,'WA'),
  (7120103,'98101','Ambervale',NULL);

-- The rows by name: zero-date-<column> and null-text-<column>. A number below 7,100,000 is a row of old-rows.sql.
INSERT INTO openpms_trial_row (Kind,TableName,KeyNum) VALUES
  ('null-text-PickList','accountingautopay',7100101),
  ('zero-date-AdjDate','adjustment',7100201),
  ('null-text-AdjNote','adjustment',7000201),
  ('zero-date-ProcDate','adjustment',7000110),
  ('zero-date-DateEntry','adjustment',7000110),
  ('zero-date-SecDateTEntry','alertitem',7100301),
  ('zero-date-DateAdverseReaction','allergy',7100401),
  ('null-text-Pattern','appointment',7001021),
  ('null-text-Note','appointment',7000201),
  ('zero-date-AptDateTime','appointment',7000110),
  ('null-text-ProcDescript','appointment',7000201),
  ('zero-date-DateTimeArrived','appointment',7000110),
  ('zero-date-DateTimeSeated','appointment',7000110),
  ('zero-date-DateTimeDismissed','appointment',7000110),
  ('zero-date-DateTimeAskedToArrive','appointment',7000110),
  ('zero-date-SecDateTEntry','appointment',7000110),
  ('null-text-RuleDesc','appointmentrule',7100501),
  ('null-text-CodeStart','appointmentrule',7100502),
  ('null-text-CodeEnd','appointmentrule',7100503),
  ('null-text-Description','apptview',7100601),
  ('null-text-ElementDesc','apptviewitem',7100701),
  ('null-text-Description','autocode',7100801),
  ('null-text-AutoNoteName','autonote',7100901),
  ('null-text-MainText','autonote',7100902),
  ('null-text-Descript','autonotecontrol',7101001),
  ('null-text-ControlType','autonotecontrol',7101002),
  ('null-text-ControlLabel','autonotecontrol',7101003),
  ('null-text-ControlOptions','autonotecontrol',7101004),
  ('zero-date-SecDateTEntry','benefit',7101101),
  ('null-text-ToothRange','benefit',7000201),
  ('zero-date-BenefitDateTEntry','benefityearlymax',7101201),
  ('null-text-Abbrev','canadiannetwork',7101301),
  ('null-text-Descript','canadiannetwork',7101302),
  ('zero-date-DateTimeEntry','carecreditwebresponse',7101401),
  ('zero-date-DateTimePending','carecreditwebresponse',7101402),
  ('zero-date-DateTimeCompleted','carecreditwebresponse',7101403),
  ('zero-date-DateTimeExpired','carecreditwebresponse',7101404),
  ('zero-date-DateTimeLastError','carecreditwebresponse',7101405),
  ('zero-date-SecDateEntry','carrier',7101501),
  ('zero-date-DateCompleted','certemployee',7101601),
  ('zero-date-DateService','claim',7101701),
  ('zero-date-DateSent','claim',7000110),
  ('null-text-ClaimStatus','claim',7101702),
  ('zero-date-DateReceived','claim',7000110),
  ('null-text-PreAuthString','claim',7000201),
  ('null-text-IsProsthesis','claim',7000201),
  ('zero-date-PriorDate','claim',7000110),
  ('null-text-ReasonUnderPaid','claim',7000201),
  ('null-text-ClaimNote','claim',7000201),
  ('null-text-ClaimType','claim',7101703),
  ('null-text-RefNumString','claim',7000201),
  ('null-text-AccidentRelated','claim',7000201),
  ('zero-date-AccidentDate','claim',7000110),
  ('null-text-AccidentST','claim',7000201),
  ('zero-date-OrthoDate','claim',7000110),
  ('null-text-AttachedFlags','claim',7000201),
  ('null-text-AttachmentID','claim',7000201),
  ('zero-date-CanadianDateInitialLower','claim',7101704),
  ('zero-date-CanadianDateInitialUpper','claim',7101705),
  ('zero-date-CanadaEstTreatStartDate','claim',7101706),
  ('zero-date-DateResent','claim',7000110),
  ('zero-date-SecDateEntry','claim',7000110),
  ('zero-date-DateSentOrig','claim',7000110),
  ('zero-date-DateIllnessInjuryPreg','claim',7000110),
  ('zero-date-DateOther','claim',7000110),
  ('null-text-DisplayedFileName','claimattach',7101801),
  ('null-text-ActualFileName','claimattach',7101802),
  ('null-text-Code0','claimcondcodelog',7101901),
  ('null-text-Code1','claimcondcodelog',7101902),
  ('null-text-Code2','claimcondcodelog',7101903),
  ('null-text-Code3','claimcondcodelog',7101904),
  ('null-text-Code4','claimcondcodelog',7101905),
  ('null-text-Code5','claimcondcodelog',7101906),
  ('null-text-Code6','claimcondcodelog',7101907),
  ('null-text-Code7','claimcondcodelog',7101908),
  ('null-text-Code8','claimcondcodelog',7101909),
  ('null-text-Code9','claimcondcodelog',7101910),
  ('null-text-Code10','claimcondcodelog',7101911),
  ('null-text-Description','claimform',7102001),
  ('null-text-FontName','claimform',7102002),
  ('null-text-UniqueID','claimform',7102003),
  ('null-text-ImageFileName','claimformitem',7102101),
  ('null-text-FieldName','claimformitem',7102102),
  ('null-text-FormatString','claimformitem',7102103),
  ('zero-date-CheckDate','claimpayment',7102201),
  ('null-text-CheckNum','claimpayment',7000201),
  ('null-text-BankBranch','claimpayment',7000201),
  ('null-text-CarrierName','claimpayment',7000201),
  ('zero-date-DateIssued','claimpayment',7102202),
  ('zero-date-SecDateEntry','claimpayment',7102203),
  ('null-text-Remarks','claimproc',7000201),
  ('zero-date-DateCP','claimproc',7000110),
  ('null-text-CodeSent','claimproc',7000201),
  ('zero-date-ProcDate','claimproc',7102301),
  ('zero-date-DateEntry','claimproc',7000110),
  ('zero-date-SecDateEntry','claimproc',7000110),
  ('zero-date-DateSuppReceived','claimproc',7000110),
  ('zero-date-DateInsFinalized','claimproc',7000110),
  ('zero-date-DateTEntry','claimsnapshot',7102401),
  ('null-text-Description','clearinghouse',7102501),
  ('null-text-ExportPath','clearinghouse',7102502),
  ('null-text-Payors','clearinghouse',7102503),
  ('null-text-ISA05','clearinghouse',7102504),
  ('null-text-SenderTIN','clearinghouse',7102505),
  ('null-text-ISA07','clearinghouse',7102506),
  ('null-text-ISA08','clearinghouse',7102507),
  ('null-text-ISA15','clearinghouse',7102508),
  ('null-text-Password','clearinghouse',7102509),
  ('null-text-ResponsePath','clearinghouse',7102510),
  ('null-text-ClientProgram','clearinghouse',7102511),
  ('null-text-LoginID','clearinghouse',7102512),
  ('null-text-SenderName','clearinghouse',7102513),
  ('null-text-SenderTelephone','clearinghouse',7102514),
  ('null-text-GS03','clearinghouse',7102515),
  ('null-text-Description','clinic',7102601),
  ('null-text-Address','clinic',7102602),
  ('null-text-Address2','clinic',7102603),
  ('null-text-City','clinic',7102604),
  ('null-text-State','clinic',7102605),
  ('null-text-Zip','clinic',7102606),
  ('null-text-Phone','clinic',7102607),
  ('null-text-BankNumber','clinic',7102608),
  ('zero-date-SmsContractDate','clinic',7102609),
  ('zero-date-TimeEntered1','clockevent',7102701),
  ('zero-date-TimeDisplayed1','clockevent',7102702),
  ('null-text-Note','clockevent',7000201),
  ('zero-date-TimeEntered2','clockevent',7102703),
  ('zero-date-TimeDisplayed2','clockevent',7002607),
  ('zero-date-CommDateTime','commlog',7000110),
  ('null-text-Note','commlog',7000201),
  ('zero-date-DateTimeEnd','commlog',7000110),
  ('zero-date-DateTEntry','commlog',7000110),
  ('null-text-CompName','computer',7102801),
  ('zero-date-LastHeartBeat','computer',7102802),
  ('null-text-SensorType','computerpref',7102901),
  ('null-text-AtoZpath','computerpref',7102902),
  ('null-text-DirectXFormat','computerpref',7102903),
  ('null-text-LName','contact',7103001),
  ('null-text-FName','contact',7103002),
  ('null-text-WkPhone','contact',7103003),
  ('null-text-Fax','contact',7103004),
  ('null-text-Notes','contact',7103005),
  ('null-text-CountyCode','county',7003001),
  ('null-text-Description','covcat',7103101),
  ('null-text-FromCode','covspan',7103201),
  ('null-text-ToCode','covspan',7103202),
  ('null-text-Address','creditcard',7103301),
  ('null-text-Zip','creditcard',7103302),
  ('null-text-XChargeToken','creditcard',7103303),
  ('null-text-CCNumberMasked','creditcard',7103304),
  ('zero-date-CCExpiration','creditcard',7103305),
  ('zero-date-DateStart','creditcard',7103306),
  ('zero-date-DateStop','creditcard',7103307),
  ('zero-date-PayConnectTokenExp','creditcard',7103308),
  ('zero-date-DateEntry','custrefentry',7103401),
  ('zero-date-DateMostRecent','custreference',7103501),
  ('zero-date-DateCalc','dashboardar',7103601),
  ('zero-date-LastQueryTime','dashboardcell',7103701),
  ('zero-date-DateTimeEntry','dbmlog',7103801),
  ('null-text-ItemName','definition',7103901),
  ('null-text-ItemValue','definition',7103902),
  ('zero-date-DateDeposit','deposit',7104001),
  ('null-text-BankAccountInfo','deposit',7104002),
  ('zero-date-DateEffective','discountplansub',7104101),
  ('zero-date-DateTerm','discountplansub',7104102),
  ('null-text-PatNote','disease',7000201),
  ('zero-date-DateStart','disease',7104201),
  ('zero-date-DateStop','disease',7104202),
  ('null-text-DiseaseName','diseasedef',7104301),
  ('null-text-InternalName','displayfield',7104401),
  ('null-text-Description','displayfield',7104402),
  ('zero-date-DateDispensed','dispsupply',7002701),
  ('null-text-Description','document',7000201),
  ('zero-date-DateCreated','document',7000110),
  ('null-text-FileName','document',7000201),
  ('null-text-ToothNumbers','document',7000201),
  ('null-text-Signature','document',7000201),
  ('zero-date-DateCreated','documentmisc',7104501),
  ('zero-date-DateTCreated','documentpair',7104601),
  ('null-text-DunMessage','dunning',7104701),
  ('null-text-MessageBold','dunning',7104702),
  ('zero-date-DateTimeShown','eform',7104801),
  ('zero-date-DateTEdited','eform',7104802),
  ('zero-date-DateTimeSubmitted','eform',7104803),
  ('zero-date-DateTCreated','eformdef',7104901),
  ('zero-date-DateTimeSig','eformfield',7105001),
  ('zero-date-DateTRequest','ehramendment',7105101),
  ('zero-date-DateTAcceptDeny','ehramendment',7105102),
  ('zero-date-DateTAppend','ehramendment',7105103),
  ('zero-date-DatePlanned','ehrcareplan',7105201),
  ('zero-date-DateTEvent','ehrmeasureevent',7105301),
  ('zero-date-DateStartTobacco','ehrmeasureevent',7105302),
  ('zero-date-DateEntry','ehrnotperformed',7105401),
  ('zero-date-DischargeDate','ehrpatient',7105501),
  ('zero-date-DateSummary','ehrsummaryccd',7105601),
  ('null-text-PayorID','electid',7105701),
  ('null-text-CarrierName','electid',7105702),
  ('null-text-ProviderTypes','electid',7105703),
  ('null-text-Comments','electid',7105704),
  ('null-text-DisplayedFileName','emailattach',7105801),
  ('null-text-ActualFileName','emailattach',7105802),
  ('null-text-ToAddress','emailmessage',7000201),
  ('null-text-FromAddress','emailmessage',7000201),
  ('null-text-Subject','emailmessage',7000201),
  ('zero-date-MsgDateTime','emailmessage',7000110),
  ('zero-date-SecDateTEntry','emailmessage',7000110),
  ('null-text-MsgId','emailmessageuid',7105901),
  ('null-text-Subject','emailtemplate',7106001),
  ('null-text-BodyText','emailtemplate',7106002),
  ('null-text-LName','employee',7106101),
  ('null-text-FName','employee',7106102),
  ('null-text-MiddleI','employee',7106103),
  ('null-text-ClockStatus','employee',7106104),
  ('null-text-EmpName','employer',7106201),
  ('null-text-Address','employer',7106202),
  ('null-text-Address2','employer',7106203),
  ('null-text-City','employer',7106204),
  ('null-text-State','employer',7106205),
  ('null-text-Zip','employer',7106206),
  ('null-text-Phone','employer',7106207),
  ('zero-date-DateEncounter','encounter',7106301),
  ('zero-date-DateTCreated','eobattach',7106401),
  ('null-text-SerialNumber','equipment',7106501),
  ('null-text-ModelYear','equipment',7106502),
  ('zero-date-DatePurchased','equipment',7106503),
  ('zero-date-DateSold','equipment',7106504),
  ('zero-date-DateEntry','equipment',7106505),
  ('zero-date-DateCheckedOut','equipment',7106506),
  ('zero-date-DateExpectedBack','equipment',7106507),
  ('zero-date-DateTimeTrans','etrans',7106601),
  ('null-text-AckCode','etrans',7106602),
  ('null-text-Note','etrans',7106603),
  ('zero-date-DateTimeEntry','etrans835attach',7106701),
  ('zero-date-DateEval','evaluation',7106801),
  ('zero-date-SecDateEntry','fee',7106901),
  ('zero-date-DateEffective','fee',7106902),
  ('null-text-Description','feesched',7107001),
  ('zero-date-SecDateEntry','feesched',7107002),
  ('zero-date-DateEntry','feeschednote',7107101),
  ('zero-date-SecDateEntry','feeschednote',7107102),
  ('zero-date-NewerDate','forkgrouppermission',7107201),
  ('zero-date-DateCreated','forkreleasepart',7107301),
  ('zero-date-DateTEdit','forksetting',7107401),
  ('zero-date-FormDateTime','formpat',7107501),
  ('zero-date-DateTimeExpires','glidewellacct',7107601),
  ('zero-date-NewerDate','grouppermission',7107701),
  ('zero-date-HistDateTStamp','histappointment',7107801),
  ('zero-date-AptDateTime','histappointment',7107802),
  ('zero-date-DateTimeArrived','histappointment',7107803),
  ('zero-date-DateTimeSeated','histappointment',7107804),
  ('zero-date-DateTimeDismissed','histappointment',7107805),
  ('zero-date-DateTimeAskedToArrive','histappointment',7107806),
  ('zero-date-SecDateTEntry','histappointment',7107807),
  ('null-text-MsgText','hl7msg',7003103),
  ('zero-date-DateTEdit','imagingdevicesetting',7107901),
  ('zero-date-DateTEntry','insbluebook',7108001),
  ('zero-date-ProcDate','insbluebook',7108002),
  ('zero-date-DateTEntry','insbluebooklog',7108101),
  ('null-text-Descript','insfilingcode',7108201),
  ('null-text-EclaimCode','insfilingcode',7108202),
  ('null-text-Descript','insfilingcodesubtype',7108301),
  ('null-text-GroupName','insplan',7000201),
  ('null-text-GroupNum','insplan',7000201),
  ('null-text-PlanType','insplan',7000201),
  ('null-text-TrojanID','insplan',7000201),
  ('null-text-DivisionNo','insplan',7000201),
  ('zero-date-SecDateEntry','insplan',7108401),
  ('zero-date-DateEffective','inssub',7108501),
  ('zero-date-DateTerm','inssub',7108502),
  ('zero-date-SecDateEntry','inssub',7108503),
  ('zero-date-DateAgreement','installmentplan',7108601),
  ('zero-date-DateFirstPayment','installmentplan',7108602),
  ('zero-date-DateLastVerified','insverify',7108701),
  ('zero-date-DateLastAssigned','insverify',7108702),
  ('zero-date-DateTimeEntry','insverify',7108703),
  ('zero-date-DateLastVerified','insverifyhist',7108801),
  ('zero-date-DateLastAssigned','insverifyhist',7108802),
  ('zero-date-DateTimeEntry','insverifyhist',7108803),
  ('zero-date-DateEntry','intervention',7108901),
  ('zero-date-DateDisplayed','journalentry',7109001),
  ('null-text-Memo','journalentry',7109002),
  ('null-text-Splits','journalentry',7109003),
  ('null-text-CheckNumber','journalentry',7109004),
  ('zero-date-SecDateTEntry','journalentry',7109005),
  ('zero-date-DateTimeDue','labcase',7109101),
  ('zero-date-DateTimeCreated','labcase',7109102),
  ('zero-date-DateTimeSent','labcase',7109103),
  ('zero-date-DateTimeRecd','labcase',7109104),
  ('zero-date-DateTimeChecked','labcase',7109105),
  ('null-text-Instructions','labcase',7109106),
  ('null-text-Description','laboratory',7109201),
  ('null-text-Phone','laboratory',7109202),
  ('null-text-Notes','laboratory',7109203),
  ('zero-date-DateTimeTest','labresult',7109301),
  ('null-text-Description','labturnaround',7109401),
  ('null-text-EnglishComments','language',7109501),
  ('null-text-ClassType','language',7109502),
  ('null-text-English','language',7109503),
  ('null-text-ClassType','languageforeign',7109601),
  ('null-text-English','languageforeign',7109602),
  ('null-text-Culture','languageforeign',7109603),
  ('null-text-Translation','languageforeign',7109604),
  ('null-text-Comments','languageforeign',7109605),
  ('null-text-Description','letter',7109701),
  ('null-text-BodyText','letter',7109702),
  ('null-text-Description','lettermerge',7109801),
  ('null-text-TemplateName','lettermerge',7109802),
  ('null-text-DataFileName','lettermerge',7109803),
  ('null-text-FieldName','lettermergefield',7109901),
  ('zero-date-DateAnchor','maintitem',7110001),
  ('zero-date-SecDateTEntry','maintitem',7110002),
  ('zero-date-DateDone','maintrecord',7110101),
  ('zero-date-DateDue','maintrecord',7110102),
  ('zero-date-SecDateTEntry','maintrecord',7110103),
  ('zero-date-DateTCorrected','maintrecord',7110104),
  ('zero-date-DateTimeOrder','medicalorder',7110201),
  ('null-text-MedName','medication',7110301),
  ('null-text-Notes','medication',7110302),
  ('null-text-PatNote','medicationpat',7000201),
  ('zero-date-DateStart','medicationpat',7000110),
  ('zero-date-DateStop','medicationpat',7000110),
  ('zero-date-DateTimeCollected','medlab',7110401),
  ('zero-date-DateTimeEntered','medlab',7110402),
  ('zero-date-DateTimeReported','medlab',7110403),
  ('zero-date-DateTimeObs','medlabresult',7110501),
  ('zero-date-DateTimeCollected','medlabspecimen',7110601),
  ('zero-date-DateCreated','mount',7002302),
  ('null-text-Description','mountdef',7110701),
  ('null-text-OpName','operatory',7110801),
  ('null-text-Abbrev','operatory',7110802),
  ('zero-date-BandingDate','orthocase',7110901),
  ('zero-date-DebondDate','orthocase',7110902),
  ('zero-date-DebondDateExpected','orthocase',7110903),
  ('zero-date-SecDateTEntry','orthocase',7110904),
  ('zero-date-DateService','orthochart',7111001),
  ('zero-date-DateTimeLog','orthochartlog',7111101),
  ('zero-date-DateTimeService','orthochartlog',7111102),
  ('zero-date-DateTimeService','orthochartrow',7111201),
  ('zero-date-DateExam','orthohardware',7111301),
  ('zero-date-SecDateTEntry','orthoplanlink',7111401),
  ('zero-date-SecDateTEntry','orthoproclink',7111501),
  ('zero-date-BandingDateOverride','orthoschedule',7111601),
  ('zero-date-DebondDateOverride','orthoschedule',7111602),
  ('null-text-FieldName','patfield',7111701),
  ('null-text-FieldValue','patfield',7000201),
  ('zero-date-SecDateEntry','patfield',7111702),
  ('null-text-FieldName','patfielddef',7111801),
  ('null-text-LName','patient',7111901),
  ('null-text-FName','patient',7111902),
  ('null-text-MiddleI','patient',7000201),
  ('null-text-Preferred','patient',7000201),
  ('zero-date-Birthdate','patient',7000101),
  ('null-text-SSN','patient',7000201),
  ('null-text-Address','patient',7000201),
  ('null-text-Address2','patient',7000201),
  ('null-text-City','patient',7000201),
  ('null-text-State','patient',7000201),
  ('null-text-Zip','patient',7000201),
  ('null-text-HmPhone','patient',7000201),
  ('null-text-WkPhone','patient',7000201),
  ('null-text-WirelessPhone','patient',7000201),
  ('null-text-CreditType','patient',7000201),
  ('null-text-Email','patient',7000201),
  ('null-text-Salutation','patient',7000201),
  ('null-text-ImageFolder','patient',7000201),
  ('null-text-AddrNote','patient',7000201),
  ('null-text-FamFinUrgNote','patient',7000201),
  ('null-text-MedUrgNote','patient',7000201),
  ('null-text-ApptModNote','patient',7000201),
  ('null-text-StudentStatus','patient',7000201),
  ('null-text-MedicaidID','patient',7000201),
  ('null-text-EmploymentNote','patient',7000201),
  ('null-text-County','patient',7000201),
  ('zero-date-DateFirstVisit','patient',7000101),
  ('null-text-HasIns','patient',7000201),
  ('null-text-TrophyFolder','patient',7000201),
  ('null-text-Ward','patient',7000201),
  ('null-text-Language','patient',7000201),
  ('zero-date-AdmitDate','patient',7000101),
  ('null-text-Title','patient',7000201),
  ('zero-date-DateTimeDeceased','patient',7000101),
  ('zero-date-SecDateEntry','patient',7000101),
  ('zero-date-DateTimeLink','patientlink',7112001),
  ('null-text-FamFinancial','patientnote',7000201),
  ('null-text-ApptPhone','patientnote',7000201),
  ('null-text-Medical','patientnote',7000201),
  ('null-text-Service','patientnote',7000201),
  ('null-text-MedicalComp','patientnote',7000201),
  ('null-text-Treatment','patientnote',7000201),
  ('zero-date-DateOrthoPlacementOverride','patientnote',7000101),
  ('zero-date-SecDateTEntry','patientnote',7000101),
  ('null-text-PatID','patplan',7000201),
  ('zero-date-OrthoAutoNextClaimDate','patplan',7000101),
  ('zero-date-SecDateTEntry','patplan',7000101),
  ('zero-date-DateTimeEntry','payconnectresponseweb',7112101),
  ('zero-date-DateTimePending','payconnectresponseweb',7112102),
  ('zero-date-DateTimeCompleted','payconnectresponseweb',7112103),
  ('zero-date-DateTimeExpired','payconnectresponseweb',7112104),
  ('zero-date-DateTimeLastError','payconnectresponseweb',7112105),
  ('null-text-LogGuid','payconnectresponseweb',7112106),
  ('zero-date-PayDate','payment',7112201),
  ('null-text-CheckNum','payment',7000201),
  ('null-text-BankBranch','payment',7000201),
  ('zero-date-DateEntry','payment',7000110),
  ('zero-date-RecurringChargeDate','payment',7000110),
  ('zero-date-DateStart','payortype',7112301),
  ('zero-date-DateStart','payperiod',7112401),
  ('zero-date-DateStop','payperiod',7112402),
  ('zero-date-DatePaycheck','payperiod',7112403),
  ('zero-date-PayPlanDate','payplan',7001706),
  ('null-text-Note','payplan',7000201),
  ('zero-date-DatePayPlanStart','payplan',7112501),
  ('zero-date-DateInterestStart','payplan',7112502),
  ('zero-date-ChargeDate','payplancharge',7112601),
  ('null-text-Note','payplancharge',7000201),
  ('zero-date-SecDateTEntry','payplancharge',7112602),
  ('zero-date-SecDateTEntry','payplanlink',7112701),
  ('zero-date-PeriodDate','payplanperiodskipped',7112801),
  ('zero-date-SecDateTEntry','payplanperiodskipped',7112802),
  ('zero-date-ProcDate','paysplit',7000110),
  ('zero-date-DatePay','paysplit',7112901),
  ('zero-date-DateEntry','paysplit',7000110),
  ('zero-date-DateTSent','pearlrequest',7113001),
  ('zero-date-DateTChecked','pearlrequest',7113002),
  ('zero-date-ExamDate','perioexam',7000110),
  ('zero-date-DateTMeasureEdit','perioexam',7000110),
  ('zero-date-SecDateTEntry','periomeasure',7113101),
  ('null-text-PharmID','pharmacy',7113201),
  ('null-text-StoreName','pharmacy',7113202),
  ('null-text-Phone','pharmacy',7113203),
  ('null-text-Fax','pharmacy',7113204),
  ('null-text-Address','pharmacy',7113205),
  ('null-text-Address2','pharmacy',7113206),
  ('null-text-City','pharmacy',7113207),
  ('null-text-State','pharmacy',7113208),
  ('null-text-Zip','pharmacy',7113209),
  ('null-text-Note','pharmacy',7113210),
  ('null-text-PhoneNumberVal','phonenumber',7113301),
  ('null-text-Description','popup',7000201),
  ('zero-date-DateTimeEntry','popup',7113401),
  ('zero-date-DateTimeDisabled','popup',7113402),
  ('null-text-Comments','preference',7113501),
  ('null-text-PrinterName','printer',7113601),
  ('null-text-Description','procbutton',7113701),
  ('null-text-ButtonImage','procbutton',7113702),
  ('null-text-Note','proccodenote',7113801),
  ('null-text-ProcTime','proccodenote',7113802),
  ('null-text-Descript','procedurecode',7113901),
  ('null-text-AbbrDesc','procedurecode',7113902),
  ('null-text-ProcTime','procedurecode',7113903),
  ('null-text-DefaultNote','procedurecode',7113904),
  ('null-text-AlternateCode1','procedurecode',7113905),
  ('null-text-MedicalCode','procedurecode',7113906),
  ('null-text-LaymanTerm','procedurecode',7113907),
  ('null-text-SubstitutionCode','procedurecode',7113908),
  ('zero-date-ProcDate','procedurelog',7000111),
  ('null-text-Surf','procedurelog',7000201),
  ('null-text-ToothNum','procedurelog',7000201),
  ('null-text-ToothRange','procedurelog',7000201),
  ('null-text-Prosthesis','procedurelog',7000201),
  ('zero-date-DateOriginalProsth','procedurelog',7000110),
  ('null-text-ClaimNote','procedurelog',7000201),
  ('zero-date-DateEntryC','procedurelog',7000110),
  ('null-text-MedicalCode','procedurelog',7000201),
  ('null-text-DiagnosticCode','procedurelog',7000201),
  ('null-text-CodeMod1','procedurelog',7000201),
  ('null-text-CodeMod2','procedurelog',7000201),
  ('null-text-CodeMod3','procedurelog',7000201),
  ('null-text-CodeMod4','procedurelog',7000201),
  ('null-text-RevCode','procedurelog',7000201),
  ('zero-date-DateTP','procedurelog',7000110),
  ('zero-date-SecDateEntry','procedurelog',7000110),
  ('zero-date-DateComplete','procedurelog',7000110),
  ('zero-date-SecDateTEntry','procmultivisit',7114001),
  ('zero-date-EntryDateTime','procnote',7000110),
  ('null-text-Note','procnote',7000201),
  ('null-text-Signature','procnote',7000201),
  ('null-text-Signature2','procnote',7000201),
  ('null-text-ToothNumTP','proctp',7000201),
  ('null-text-Surf','proctp',7000201),
  ('null-text-ProcCode','proctp',7000201),
  ('null-text-Descript','proctp',7000201),
  ('zero-date-SecDateEntry','proctp',7000110),
  ('zero-date-DateTP','proctp',7000110),
  ('null-text-ProgName','program',7114101),
  ('null-text-ProgDesc','program',7114102),
  ('null-text-Note','program',7114103),
  ('null-text-PropertyDesc','programproperty',7114201),
  ('null-text-PropertyValue','programproperty',7114202),
  ('null-text-Abbr','provider',7114301),
  ('null-text-LName','provider',7114302),
  ('null-text-FName','provider',7114303),
  ('null-text-MI','provider',7114304),
  ('null-text-Suffix','provider',7114305),
  ('null-text-SSN','provider',7114306),
  ('null-text-StateLicense','provider',7114307),
  ('null-text-DEANum','provider',7114308),
  ('null-text-BlueCrossID','provider',7114309),
  ('null-text-MedicaidID','provider',7114310),
  ('null-text-NationalProvID','provider',7114311),
  ('null-text-CanadianOfficeNum','provider',7114312),
  ('zero-date-Birthdate','provider',7114313),
  ('zero-date-DateTerm','provider',7114314),
  ('null-text-PayorID','providerident',7114401),
  ('null-text-IDNumber','providerident',7114402),
  ('null-text-Description','question',7114501),
  ('null-text-Answer','question',7114502),
  ('null-text-Description','questiondef',7114601),
  ('null-text-Description','quickpastecat',7114701),
  ('null-text-DefaultForTypes','quickpastecat',7114702),
  ('null-text-Note','quickpastenote',7114801),
  ('null-text-Abbreviation','quickpastenote',7114802),
  ('zero-date-DateDueCalc','recall',7000110),
  ('zero-date-DateDue','recall',7000110),
  ('zero-date-DatePrevious','recall',7000110),
  ('null-text-Note','recall',7000201),
  ('zero-date-DisableUntilDate','recall',7000110),
  ('zero-date-DateScheduled','recall',7000110),
  ('null-text-Description','recalltype',7002002),
  ('null-text-TimePattern','recalltype',7114901),
  ('null-text-Procedures','recalltype',7114902),
  ('zero-date-DateReconcile','reconcile',7115001),
  ('zero-date-DateTimeCharge','recurringcharge',7115101),
  ('zero-date-RefDate','refattach',7000110),
  ('null-text-Note','refattach',7000201),
  ('zero-date-DateProcComplete','refattach',7000110),
  ('null-text-LName','referral',7115201),
  ('null-text-FName','referral',7115202),
  ('null-text-MName','referral',7115203),
  ('null-text-SSN','referral',7115204),
  ('null-text-ST','referral',7115205),
  ('null-text-Telephone','referral',7115206),
  ('null-text-Address','referral',7115207),
  ('null-text-Address2','referral',7115208),
  ('null-text-City','referral',7115209),
  ('null-text-Zip','referral',7115210),
  ('null-text-Note','referral',7115211),
  ('null-text-Phone2','referral',7115212),
  ('null-text-Title','referral',7115213),
  ('null-text-EMail','referral',7115214),
  ('null-text-NationalProvID','referral',7115215),
  ('null-text-ProcCode','repeatcharge',7000201),
  ('zero-date-DateStart','repeatcharge',7115301),
  ('zero-date-DateStop','repeatcharge',7115302),
  ('null-text-Note','repeatcharge',7000201),
  ('null-text-Descript','reqneeded',7115401),
  ('null-text-Descript','reqstudent',7115501),
  ('zero-date-DateCompleted','reqstudent',7115502),
  ('null-text-Drug','rxdef',7115601),
  ('null-text-Sig','rxdef',7115602),
  ('null-text-Disp','rxdef',7115603),
  ('null-text-Refills','rxdef',7115604),
  ('null-text-Notes','rxdef',7115605),
  ('zero-date-RxDate','rxpat',7000110),
  ('null-text-Drug','rxpat',7000201),
  ('null-text-Sig','rxpat',7000201),
  ('null-text-Disp','rxpat',7000201),
  ('null-text-Refills','rxpat',7000201),
  ('null-text-Notes','rxpat',7000201),
  ('zero-date-SchedDate','schedule',7115701),
  ('null-text-Note','schedule',7115702),
  ('null-text-Descript','schoolclass',7115801),
  ('null-text-CourseID','schoolcourse',7115901),
  ('null-text-Descript','schoolcourse',7115902),
  ('zero-date-DateStart','schoolcourse',7115903),
  ('zero-date-DateEnd','schoolcourse',7115904),
  ('zero-date-Birthdate','screen',7000901),
  ('null-text-Comments','screen',7116001),
  ('null-text-Description','screengroup',7116101),
  ('zero-date-SGDate','screengroup',7116102),
  ('zero-date-LogDateTime','securitylog',7000110),
  ('null-text-LogText','securitylog',7000201),
  ('zero-date-DateTPrevious','securitylog',7000110),
  ('zero-date-DateTimeSheet','sheet',7002404),
  ('null-text-FontName','sheet',7000201),
  ('null-text-InternalNote','sheet',7000201),
  ('zero-date-DateTSheetEdited','sheet',7116201),
  ('zero-date-DateTimeSubmitted','sheet',7116202),
  ('null-text-Description','sheetdef',7116301),
  ('null-text-FontName','sheetdef',7116302),
  ('zero-date-DateTCreated','sheetdef',7116303),
  ('null-text-FieldName','sheetfield',7000201),
  ('null-text-FieldValue','sheetfield',7000201),
  ('null-text-FontName','sheetfield',7000201),
  ('null-text-ReportableName','sheetfield',7000201),
  ('zero-date-DateTimeSig','sheetfield',7116401),
  ('null-text-FieldName','sheetfielddef',7116501),
  ('null-text-FontName','sheetfielddef',7116502),
  ('null-text-ReportableName','sheetfielddef',7116503),
  ('null-text-ButtonText','sigbutdef',7116601),
  ('null-text-ComputerName','sigbutdef',7116602),
  ('null-text-SigText','sigelementdef',7116701),
  ('null-text-Sound','sigelementdef',7116702),
  ('zero-date-MessageDateTime','sigmessage',7116801),
  ('zero-date-AckDateTime','sigmessage',7116802),
  ('null-text-Description','site',7116901),
  ('null-text-Note','site',7003001),
  ('zero-date-DateTimeReceived','smsfrommobile',7117001),
  ('zero-date-DateTimeSent','smstomobile',7117101),
  ('zero-date-DateTimeTerminated','smstomobile',7002202),
  ('zero-date-DateTStored','sshhostkey',7117201),
  ('zero-date-DateTRefused','sshhostkey',7117202),
  ('zero-date-DateSent','statement',7000110),
  ('zero-date-DateRangeFrom','statement',7000110),
  ('zero-date-DateRangeTo','statement',7000110),
  ('null-text-Note','statement',7000201),
  ('null-text-NoteBold','statement',7000201),
  ('null-text-Name','supplier',7117301),
  ('null-text-Phone','supplier',7117302),
  ('null-text-CustomerId','supplier',7117303),
  ('null-text-Website','supplier',7117304),
  ('null-text-UserName','supplier',7117305),
  ('null-text-Password','supplier',7117306),
  ('null-text-Note','supplier',7117307),
  ('null-text-CatalogNumber','supply',7117401),
  ('null-text-Descript','supply',7117402),
  ('zero-date-DateTimeEntry','supplycount',7117501),
  ('zero-date-DateTimeClosed','supplycount',7117502),
  ('zero-date-DateExpiry','supplycountline',7117601),
  ('zero-date-DateTimeEntry','supplycountline',7117602),
  ('zero-date-DateTimeEntry','supplyledger',7117701),
  ('zero-date-DateExpiry','supplylot',7117801),
  ('zero-date-DateTimeEntry','supplylot',7117802),
  ('null-text-Description','supplyneeded',7117901),
  ('zero-date-DateAdded','supplyneeded',7002701),
  ('zero-date-DatePlaced','supplyorder',7118001),
  ('null-text-Note','supplyorder',7118002),
  ('zero-date-DateReceived','supplyorder',7118003),
  ('zero-date-DateReceived','supplyorderitem',7118101),
  ('zero-date-DateTimeEntry','supplyprocpending',7118201),
  ('zero-date-DateTask','task',7000110),
  ('null-text-Descript','task',7000201),
  ('zero-date-DateTimeEntry','task',7000110),
  ('zero-date-DateTimeFinished','task',7000110),
  ('zero-date-DateTimeOriginal','task',7000110),
  ('zero-date-DateTStamp','taskhist',7118301),
  ('zero-date-DateTask','taskhist',7118302),
  ('zero-date-DateTimeEntry','taskhist',7118303),
  ('zero-date-DateTimeFinished','taskhist',7118304),
  ('zero-date-DateTimeOriginal','taskhist',7118305),
  ('null-text-Descript','tasklist',7000201),
  ('zero-date-DateTL','tasklist',7118401),
  ('zero-date-DateTimeEntry','tasklist',7118402),
  ('zero-date-DateTimeNote','tasknote',7118501),
  ('null-text-ComputerName','terminalactive',7118601),
  ('zero-date-TimeEntry','timeadjust',7118701),
  ('null-text-Note','timeadjust',7118702),
  ('null-text-ButtonText','toolbutitem',7118801),
  ('null-text-ToothNum','toothinitial',7118901),
  ('null-text-DrawingSegment','toothinitial',7000201),
  ('zero-date-SecDateTEntry','toothinitial',7118902),
  ('zero-date-DateTimeEntry','transaction',7119001),
  ('null-text-InvoiceData','transactioninvoice',7119101),
  ('zero-date-DateTP','treatplan',7000110),
  ('null-text-Heading','treatplan',7000201),
  ('null-text-Note','treatplan',7000201),
  ('null-text-Signature','treatplan',7000201),
  ('zero-date-SecDateEntry','treatplan',7000110),
  ('zero-date-DateTSigned','treatplan',7000110),
  ('zero-date-DateTPracticeSigned','treatplan',7000110),
  ('zero-date-DateTDeclined','treatplandecline',7119201),
  ('zero-date-TransDateTime','tsitranslog',7119301),
  ('null-text-Description','usergroup',7119401),
  ('null-text-UserName','userod',7119501),
  ('null-text-Password','userod',7119502),
  ('zero-date-DateTFail','userod',7119503),
  ('zero-date-DateTLastLogin','userod',7002506),
  ('null-text-Description','userquery',7119601),
  ('null-text-FileName','userquery',7119602),
  ('zero-date-DateObs','vaccineobs',7119701),
  ('zero-date-DateTimeStart','vaccinepat',7119801),
  ('zero-date-DateTimeEnd','vaccinepat',7119802),
  ('zero-date-DateExpire','vaccinepat',7119803),
  ('zero-date-DateTaken','vitalsign',7001901),
  ('zero-date-TransactionDateTime','xchargetransaction',7119901),
  ('zero-date-DateTEntry','xwebresponse',7120001),
  ('zero-date-DateTUpdate','xwebresponse',7120002),
  ('zero-date-HpfExpiration','xwebresponse',7120003),
  ('zero-date-AccountExpirationDate','xwebresponse',7120004),
  ('null-text-LogGuid','xwebresponse',7120005),
  ('null-text-ZipCodeDigits','zipcode',7120101),
  ('null-text-City','zipcode',7120102),
  ('null-text-State','zipcode',7120103);

SET SESSION timestamp=DEFAULT;
SET SESSION sql_mode=@old_sql_mode;
