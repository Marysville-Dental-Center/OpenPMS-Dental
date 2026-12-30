// READS-G10: made-up rows for the reports of the groups 3 to 5, on top of ReadsTests.SQL_START and of tools/ApiTrial: a patient with a capitation, a PPO and a state plan, a completed visit, prepayments, a dynamic
// payment plan that charged too much, a school's screening and used supplies. For the test that every report shows a row in some case.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace ApiTrialTests.Reads {
	public static class ReportReadsRows {
		///<summary>The plans 7000902 (capitation) and 7000903 (PPO), and the supply 6000001, are those of tools/ApiTrial.</summary>
		public const string SQL=@"
SET @reportday=CURDATE() - INTERVAL 10 DAY;
SET @reportcategory=(SELECT ProcCat FROM procedurecode WHERE ProcCode='D1110');
UPDATE preference SET ValueString='[{""Line"":""19a"",""Description"":""Sample line"",""Codes"":""D1110,D1120""}]' WHERE PrefName='UdsPlusDentalLineCodes';
INSERT INTO definition (DefNum,Category,ItemOrder,ItemName,ItemValue,ItemColor,IsHidden) VALUES (8000401,10,804,'NOAH','',0,0);
INSERT INTO procedurecode (CodeNum,ProcCode,Descript,AbbrDesc,ProcTime,ProcCat,TreatArea,DefaultNote,LaymanTerm,SubstitutionCode) VALUES
  (8000401,'D9986','Sample missed visit','missed','/X/',@reportcategory,3,'','','');
INSERT INTO carrier (CarrierNum,CarrierName) VALUES (8000401,'NOAH');
INSERT INTO insplan (PlanNum,GroupName,GroupNum,PlanType,CarrierNum) VALUES (8000401,'Sample state plan','','',8000401);
INSERT INTO patient (PatNum,LName,FName,MiddleI,Gender,Birthdate,Address,City,State,Zip,Guarantor,PriProv,ClinicNum) VALUES
  (8000401,'Reportling','Hal','',0,'1985-03-04','4 Example St','Sampleville','WA','98000',8000401,1,6000001),
  (8000402,'Reportling','Ida','',1,'1987-06-05','4 Example St','Sampleville','WA','98000',8000402,1,6000001);
INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,SubscriberID,DateEffective) VALUES
  (8000401,8000401,8000401,'R401','2025-01-01'),(8000402,7000902,8000401,'R402','2025-01-01'),(8000403,7000903,8000401,'R403','2025-01-01');
INSERT INTO patplan (PatPlanNum,PatNum,Ordinal,Relationship,InsSubNum) VALUES (8000401,8000401,1,0,8000401),(8000402,8000401,2,0,8000402),(8000403,8000401,3,0,8000403);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,DateComplete,ProcStatus,ProcFee,UnitQty,ToothNum,Surf,ProvNum,CodeNum,ClinicNum) VALUES
  (8000401,8000401,@reportday,@reportday,2,100,1,'','',1,(SELECT CodeNum FROM procedurecode WHERE ProcCode='D1110'),6000001),
  (8000402,8000401,@reportday,@reportday,2,80.5,1,'','',1,(SELECT CodeNum FROM procedurecode WHERE ProcCode='D1120'),6000001),
  (8000403,8000401,@reportday,@reportday,2,25,1,'','',1,8000401,6000001),
  (8000404,8000401,@reportday,@reportday,2,60,1,'','',1,(SELECT CodeNum FROM procedurecode WHERE ProcCode='D0120'),6000001);
INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ProvBill,ClaimFee,ClaimType,ClinicNum,InsSubNum,ClaimIdentifier) VALUES
  (8000401,8000401,@reportday,@reportday,'R',@reportday,7000903,1,1,80.5,'P',6000001,8000403,'8000401/8000401'),
  (8000402,8000401,@reportday,@reportday,'S','0001-01-01',7000903,1,1,60,'P',6000001,8000403,'8000401/8000402');
INSERT INTO claimproc (ClaimProcNum,ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayAmt,InsPayEst,WriteOff,Status,IsOverpay,InsEstTotalOverride,ClaimPaymentNum,PlanNum,InsSubNum,DateCP,ProcDate,ClinicNum) VALUES
  (8000401,8000401,0,8000401,1,100,0,0,40,7,0,-1,0,7000902,8000402,@reportday,@reportday,6000001),
  (8000402,8000402,8000401,8000401,1,80.5,50,50,12.5,1,0,-1,0,7000903,8000403,@reportday,@reportday,6000001),
  (8000403,8000404,8000402,8000401,1,60,0,30,0,0,1,7.5,0,7000903,8000403,@reportday,@reportday,6000001);
INSERT INTO adjustment (AdjNum,AdjDate,AdjAmt,PatNum,AdjType,ProvNum,AdjNote,ProcDate,DateEntry,ClinicNum) VALUES
  (8000401,@reportday,3.5,8000401,(SELECT ValueString FROM preference WHERE PrefName='FinanceChargeAdjustmentType'),1,'',@reportday,@reportday,6000001);
INSERT INTO payment (PayNum,PayType,PayDate,PayAmt,PatNum,ClinicNum,DateEntry) VALUES
  (8000401,8000401,@reportday - INTERVAL 5 DAY,40,8000401,6000001,CURDATE()),(8000402,8000401,@reportday - INTERVAL 5 DAY,25,8000402,6000001,CURDATE());
INSERT INTO paysplit (SplitNum,SplitAmt,PatNum,ProcDate,PayNum,ProvNum,ProcNum,DatePay,DateEntry,ClinicNum,UnearnedType) VALUES
  (8000401,40,8000401,@reportday - INTERVAL 5 DAY,8000401,1,0,@reportday - INTERVAL 5 DAY,CURDATE(),6000001,(SELECT MIN(DefNum) FROM definition WHERE Category=29 AND ItemValue='' AND IsHidden=0)),
  (8000402,25,8000402,@reportday - INTERVAL 5 DAY,8000402,1,0,@reportday - INTERVAL 5 DAY,CURDATE(),6000001,(SELECT MIN(DefNum) FROM definition WHERE Category=29 AND ItemValue='' AND IsHidden=0));
INSERT INTO payplan (PayPlanNum,PatNum,Guarantor,PayPlanDate,DatePayPlanStart,Note,PayAmt,IsDynamic) VALUES (8000401,8000401,8000401,@reportday,@reportday,'',10,1);
INSERT INTO payplanlink (PayPlanLinkNum,PayPlanNum,LinkType,FKey,AmountOverride,SecDateTEntry) VALUES (8000401,8000401,2,8000403,10,@reportday);
INSERT INTO payplancharge (PayPlanChargeNum,PayPlanNum,Guarantor,PatNum,ChargeDate,Principal,Note,ProvNum,ClinicNum,ChargeType,FKey,LinkType) VALUES (8000401,8000401,8000401,8000401,@reportday,55,'',1,6000001,0,8000403,2);
INSERT INTO screengroup (ScreenGroupNum,Description,SGDate,ProvName,ProvNum,PlaceService,County,GradeSchool,SheetDefNum) VALUES (8000401,'Sample screening',@reportday,'Sample Provider',1,0,'Sample County','Sample School',0);
INSERT INTO screen (ScreenNum,Gender,GradeLevel,Age,Urgency,HasCaries,NeedsSealants,Birthdate,ScreenGroupNum,ScreenGroupOrder,Comments) VALUES
  (8000401,1,3,8,1,2,1,'2018-02-03',8000401,1,'Sample comment'),(8000402,0,4,9,0,0,1,'2017-04-05',8000401,2,'');
INSERT INTO supplyledger (SupplyLedgerNum,SupplyNum,LedgerType,Quantity,UnitCost,ProcNum,PatNum,UserNum,DateTimeEntry,Reason) VALUES
  (8000401,6000001,2,-2,8.25,8000401,8000401,6000001,@reportday + INTERVAL 11 HOUR,'');";

		///<summary>The visit of the two files for the state. Only while the program is held against itself: the stand-in's appointments know no insurance and no procedures.</summary>
		public const string SQL_VISIT=@"
INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,ProvHyg,AptDateTime,ProcDescript,ClinicNum,ProcsColored,ProvBarText) VALUES
  (8000401,8000401,2,'/XX/',(SELECT MIN(DefNum) FROM definition WHERE Category=2),3,'',1,0,CURDATE() - INTERVAL 10 DAY + INTERVAL 10 HOUR,'',6000001,'','');
UPDATE procedurelog SET AptNum=8000401 WHERE ProcNum IN (8000401,8000402,8000404);";
		public const string SQL_VISIT_GONE="DELETE FROM appointment WHERE AptNum=8000401;UPDATE procedurelog SET AptNum=0 WHERE AptNum=8000401;";
	}
}
