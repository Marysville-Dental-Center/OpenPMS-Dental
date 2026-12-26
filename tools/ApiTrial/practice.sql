/*
The trial's practice: what tools/SyntheticData leaves out of a small practice, for the trial of the areas (tools/ApiTrial/README.md):
three clinics, the trial's five users and their permissions, supplies and the time clock; and every outside connection off.

New-TrialStart.ps1 runs it once, after the made-up patients and before old-rows.sql. It also runs in a database made from
db/init/new-database.sql alone. Its keys are 6,000,001 and higher. All of it is made up: fictional names, telephone numbers 555-01xx,
addresses at example.com.

Dates count from @day: SET @trial_day='2026-12-01' before it, or it is today.

Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
*/

SET NAMES utf8mb3;
SET @day=CAST(COALESCE(@trial_day,CURDATE()) AS DATE);
SET @old_sql_mode=@@SESSION.sql_mode, SESSION sql_mode='';
SET SESSION timestamp=UNIX_TIMESTAMP(@day + INTERVAL 12 HOUR);

/* Clinics. An operatory is in one of them, a family in one, and what a patient has is in the patient's. */
UPDATE preference SET ValueString='0' WHERE PrefName='EasyNoClinics';
INSERT INTO clinic (ClinicNum,Description,Abbr,Address,Address2,City,State,Zip,Phone,Fax,BankNumber,ItemOrder,DefaultProv) VALUES
  (6000001,'Harbor Clinic','HARBOR','1 Lantern Way','','Ambervale','WA','98101','2065550141','2065550142','',0,(SELECT MIN(ProvNum) FROM provider WHERE IsSecondary=0 AND IsHidden=0)),
  (6000002,'Hillside Clinic','HILLSIDE','2 Orchard Row','','Ambervale','WA','98102','2065550143','2065550144','',1,(SELECT MIN(ProvNum) FROM provider WHERE IsSecondary=0 AND IsHidden=0)),
  (6000003,'Old Mill Clinic','OLDMILL','3 Mill Lane','','Ambervale','WA','98103','2065550145','2065550146','',2,(SELECT MIN(ProvNum) FROM provider WHERE IsSecondary=0 AND IsHidden=0));
UPDATE operatory SET ClinicNum=6000001+OperatoryNum%3;
UPDATE patient SET ClinicNum=6000001+Guarantor%3;
UPDATE appointment a INNER JOIN patient p ON p.PatNum=a.PatNum LEFT JOIN operatory o ON o.OperatoryNum=a.Op SET a.ClinicNum=COALESCE(o.ClinicNum,p.ClinicNum);
UPDATE procedurelog x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE claim x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE claimproc x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE payment x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE paysplit x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE adjustment x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE payplancharge x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE proctp x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE rxpat x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;
UPDATE sheet x INNER JOIN patient p ON p.PatNum=x.PatNum SET x.ClinicNum=p.ClinicNum;

/* The trial's users, without a password: whoever loads the dump sets how they sign in.
   trial.admin       the group with every permission
   trial.frontdesk   the group of regular users
   trial.nopermission a group without a permission
   trial.dayslimit   as the front desk, but where a permission takes a limit it is 7 days
   trial.oneclinic   as the front desk, restricted to the Harbor Clinic */
SET @admins=(SELECT MIN(UserGroupNum) FROM grouppermission WHERE PermType=24);
SET @regulars=(SELECT MIN(UserGroupNum) FROM usergroup WHERE Description='Regular Users');
/* The administrators' group has every permission: one row for each type, without a date or days and for every record. In a new database it lacks about a hundred, and
   what it lacks both sides would refuse without trying it. Not here: AdjustmentTypeDeny (222), which takes types of adjustment away, and the types that the program
   reserves and ignores (GroupPermissions.IsReserved). A test compares the rows with EnumPermType: a new type goes on in @last_type, or in the second list. */
SET @last_type=277;
DELETE FROM grouppermission WHERE UserGroupNum=@admins AND PermType=222;
DELETE d FROM grouppermission d INNER JOIN grouppermission k ON k.UserGroupNum=d.UserGroupNum AND k.PermType=d.PermType AND k.GroupPermNum<d.GroupPermNum WHERE d.UserGroupNum=@admins;
UPDATE grouppermission SET NewerDate='0001-01-01',NewerDays=0,FKey=0 WHERE UserGroupNum=@admins;
INSERT INTO grouppermission (GroupPermNum,NewerDate,NewerDays,UserGroupNum,PermType,FKey)
  WITH RECURSIVE types AS (SELECT 1 AS n UNION ALL SELECT n+1 FROM types WHERE n<@last_type)
  SELECT 6001000+n,'0001-01-01',0,@admins,n,0 FROM types
  WHERE n NOT IN (50,166,167,168,172,176,177,222,240,244,250,251,254,268,269,274,276) AND n NOT IN (SELECT PermType FROM grouppermission WHERE UserGroupNum=@admins) ORDER BY n;
DELETE d FROM forkgrouppermission d INNER JOIN forkgrouppermission k ON k.UserGroupNum=d.UserGroupNum AND k.PermType=d.PermType AND k.ForkGroupPermNum<d.ForkGroupPermNum WHERE d.UserGroupNum=@admins;
UPDATE forkgrouppermission SET NewerDate='0001-01-01',NewerDays=0,FKey=0 WHERE UserGroupNum=@admins;
INSERT INTO forkgrouppermission (ForkGroupPermNum,NewerDate,NewerDays,UserGroupNum,PermType,FKey)
  WITH types AS (SELECT 10000 AS n UNION ALL VALUES (10001),(10050),(10100),(10150),(10200),(10201),(10202),(10203),(10204),(10205),(10206))
  SELECT 6000000+n,'0001-01-01',0,@admins,n,0 FROM types WHERE n NOT IN (SELECT PermType FROM forkgrouppermission WHERE UserGroupNum=@admins) ORDER BY n;
INSERT INTO usergroup (UserGroupNum,Description,UserGroupNumCEMT) VALUES
  (6000001,'Trial, without permissions',0),
  (6000002,'Trial, with a limit in days',0);
INSERT INTO grouppermission (GroupPermNum,NewerDate,NewerDays,UserGroupNum,PermType,FKey)
  SELECT 6000000+GroupPermNum,'0001-01-01',IF(PermType IN (14,15,16,17,18,23,30,31,32,37,38,40,41,42,43,44,45,49,79,89,95,118,119,125,145,153,162,163,174,185,186,187,188,189,201,259),7,0),
    6000002,PermType,FKey FROM grouppermission WHERE UserGroupNum=@regulars;
INSERT INTO forkgrouppermission (ForkGroupPermNum,NewerDate,NewerDays,UserGroupNum,PermType,FKey)
  SELECT 6000000+ForkGroupPermNum,'0001-01-01',0,6000002,PermType,FKey FROM forkgrouppermission WHERE UserGroupNum=@regulars;
INSERT INTO employee (EmployeeNum,LName,FName,MiddleI,ClockStatus,PayrollID) VALUES
  (6000001,'Brindleworth','Ansa','','Home','TRIAL1'),
  (6000002,'Quorndale','Belio','','Home','TRIAL2'),
  (6000003,'Fennimarsh','Corva','','Home','TRIAL3');
INSERT INTO userod (UserNum,UserName,Password,EmployeeNum,ClinicNum,ClinicIsRestricted) VALUES
  (6000001,'trial.admin','',0,0,0),
  (6000002,'trial.frontdesk','',6000001,0,0),
  (6000003,'trial.nopermission','',0,0,0),
  (6000004,'trial.dayslimit','',6000002,0,0),
  (6000005,'trial.oneclinic','',6000003,6000001,1);
INSERT INTO usergroupattach (UserGroupAttachNum,UserNum,UserGroupNum) VALUES
  (6000001,6000001,@admins),
  (6000002,6000002,@regulars),
  (6000003,6000003,6000001),
  (6000004,6000004,6000002),
  (6000005,6000005,@regulars);
INSERT INTO userclinic (UserClinicNum,UserNum,ClinicNum) VALUES
  (6000001,6000005,6000001);

/* Time clock: four pay periods of two weeks around the day, two employees on the last ten days, a rule and an adjustment. */
INSERT INTO payperiod (PayPeriodNum,DateStart,DateStop,DatePaycheck) VALUES
  (6000001,@day - INTERVAL 34 DAY,@day - INTERVAL 21 DAY,@day - INTERVAL 16 DAY),
  (6000002,@day - INTERVAL 20 DAY,@day - INTERVAL 7 DAY,@day - INTERVAL 2 DAY),
  (6000003,@day - INTERVAL 6 DAY,@day + INTERVAL 7 DAY,@day + INTERVAL 12 DAY),
  (6000004,@day + INTERVAL 8 DAY,@day + INTERVAL 21 DAY,@day + INTERVAL 26 DAY);
INSERT INTO clockevent (ClockEventNum,EmployeeNum,TimeEntered1,TimeDisplayed1,TimeEntered2,TimeDisplayed2,ClockStatus,Note,OTimeHours,OTimeAuto,Adjust,AdjustAuto,Rate2Hours,Rate2Auto,Rate3Hours,Rate3Auto,ClinicNum)
  WITH RECURSIVE days AS (SELECT 1 AS n UNION ALL SELECT n+1 FROM days WHERE n<10),
    parts AS (SELECT 0 AS part,6000001 AS EmployeeNum UNION ALL SELECT 1,6000001 UNION ALL SELECT 2,6000002)
  SELECT 6000000+n*10+part,EmployeeNum,
    @day - INTERVAL n DAY + INTERVAL IF(part=1,780,480)+n MINUTE,@day - INTERVAL n DAY + INTERVAL IF(part=1,780,480)+n MINUTE,
    @day - INTERVAL n DAY + INTERVAL IF(part=0,720,1020) MINUTE,@day - INTERVAL n DAY + INTERVAL IF(part=0,720,1020) MINUTE,
    IF(part=0,1,0),'','-01:00:00','00:00:00','00:00:00','00:00:00','-01:00:00','00:00:00','-01:00:00','00:00:00',6000001
  FROM days CROSS JOIN parts ORDER BY n,part;
INSERT INTO timeadjust (TimeAdjustNum,EmployeeNum,TimeEntry,RegHours,OTimeHours,PtoHours,Note,ClinicNum) VALUES
  (6000001,6000001,@day - INTERVAL 8 DAY + INTERVAL 9 HOUR,'01:30:00','00:00:00','00:00:00','Training',6000001);
INSERT INTO timecardrule (TimeCardRuleNum,EmployeeNum,OverHoursPerDay,AfterTimeOfDay,BeforeTimeOfDay,MinClockInTime) VALUES
  (6000001,6000002,'08:00:00','18:00:00','00:00:00','00:00:00');

/* Supplies: two suppliers, a category, eight supplies, an order that came and one that is not placed, two pieces of equipment. */
INSERT INTO definition (DefNum,Category,ItemOrder,ItemName,ItemValue,ItemColor,IsHidden) VALUES
  (6000001,28,800,'Trial Disposables','',0,0),
  (6000002,28,801,'Trial Restorative','',0,0);
INSERT INTO supplier (SupplierNum,Name,Phone,CustomerId,Website,UserName,Password,Note) VALUES
  (6000001,'Lanternlight Dental Supply','2065550151','TRIAL-1','','','',''),
  (6000002,'Millstone Materials','2065550152','TRIAL-2','','','','');
INSERT INTO supply (SupplyNum,SupplierNum,CatalogNumber,Descript,Category,ItemOrder,LevelDesired,LevelOnHand,Price,OrderQty) VALUES
  (6000001,6000001,'T-100','Gloves, small, box',6000001,0,10,4,8.25,0),
  (6000002,6000001,'T-101','Gloves, medium, box',6000001,1,10,12,8.25,0),
  (6000003,6000001,'T-102','Masks, box',6000001,2,6,2,6.5,4),
  (6000004,6000001,'T-103','Cotton rolls, bag',6000001,3,4,4,5.75,0),
  (6000005,6000002,'T-200','Filling material, shade A2',6000002,0,3,1,42,2),
  (6000006,6000002,'T-201','Filling material, shade A3',6000002,1,3,3,42,0),
  (6000007,6000002,'T-202','Bonding agent',6000002,2,2,0,61.4,2),
  (6000008,6000002,'T-203','Polishing discs',6000002,3,2,2,19.95,0);
INSERT INTO supplyorder (SupplyOrderNum,SupplierNum,DatePlaced,Note,AmountTotal,UserNum,ShippingCharge,DateReceived) VALUES
  (6000001,6000001,@day - INTERVAL 20 DAY,'',43.25,6000002,4,@day - INTERVAL 14 DAY),
  (6000002,6000002,'2500-01-01','',206.8,0,0,'0001-01-01');
INSERT INTO supplyorderitem (SupplyOrderItemNum,SupplyOrderNum,SupplyNum,Qty,Price,DateReceived) VALUES
  (6000001,6000001,6000001,2,8.25,@day - INTERVAL 14 DAY),
  (6000002,6000001,6000003,3,6.5,@day - INTERVAL 14 DAY),
  (6000003,6000002,6000005,2,42,'0001-01-01'),
  (6000004,6000002,6000007,2,61.4,'0001-01-01');
UPDATE supplyorder o SET AmountTotal=(SELECT SUM(Qty*Price) FROM supplyorderitem i WHERE i.SupplyOrderNum=o.SupplyOrderNum) WHERE SupplyOrderNum>=6000000;
INSERT INTO equipment (EquipmentNum,Description,SerialNumber,ModelYear,DatePurchased,PurchaseCost,MarketValue,Location,DateEntry,DispenseNote,Status) VALUES
  (6000001,'Autoclave','TRIAL-SN-1','20',@day - INTERVAL 900 DAY,4200,2600,'Harbor Clinic, sterilization',@day - INTERVAL 900 DAY,'',''),
  (6000002,'Compressor','TRIAL-SN-2','18',@day - INTERVAL 1500 DAY,3100,900,'Hillside Clinic, utility room',@day - INTERVAL 1500 DAY,'','');

/* Every outside connection off. New-TrialStart.ps1 checks it at the end, of all rows, and writes no dump otherwise. */
UPDATE program SET Enabled=0;
UPDATE clearinghouse SET LoginID='',Password='',IsClaimExportAllowed=0,IsEraDownloadAllowed=0,IsAttachmentSendAllowed=0,EnableXConnect=0;
UPDATE hl7def SET IsEnabled=0;
UPDATE emailaddress SET SMTPserver='',EmailPassword='',Pop3ServerIncoming='',AccessToken='',RefreshToken='',DownloadInbox=0;
UPDATE clinic SET SmsContractDate='0001-01-01',IsConfirmEnabled=0;
UPDATE preference SET ValueString='0' WHERE PrefName IN ('ApptConfirmAutoEnabled','ApptRemindAutoEnabled','ApptThankYouAutoEnabled','BillingUseElectronic','EConnectorEnabled','EServiceListenerEnabled','PatientPortalInviteEnabled',
  'RecurringChargesAutomatedEnabled','SupplementalBackupEnabled','WebSchedAsapEnabled','WebSchedNewPatApptEnabled');
UPDATE preference SET ValueString='' WHERE PrefName IN ('BillingElectPassword','BillingElectUserName','EClipboardClinicsSignedUp','EmailPassword','EmailSMTPserver','EmailUsername','NistTimeServerUrl','SmsContractDate','SmsContractName');

SET SESSION timestamp=DEFAULT;
SET SESSION sql_mode=@old_sql_mode;
