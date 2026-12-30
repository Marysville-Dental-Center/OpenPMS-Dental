// READS-G10: made-up rows for the reminders and the reactivations of the Recall List, on top of ReadsTests.SQL_START: two patients who were last seen two years ago, one reminded by telephone and by the online
// recall, the other contacted once, with a note. For the test that every read has something to ask.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace ApiTrialTests.Reads {
	public static class PatientListRows {
		public const string SQL=@"
INSERT INTO definition (DefNum,Category,ItemOrder,ItemName,ItemValue,ItemColor,IsHidden) VALUES (8000701,27,801,'Sample reactivation','REACT',0,0);
INSERT INTO patient (PatNum,LName,FName,Guarantor,PriProv,ClinicNum,Birthdate,HmPhone,Email,PreferRecallMethod) VALUES
  (8000701,'Recalling','Ned',8000701,1,6000001,'1980-02-03','(206)555-0171','ned@example.com',2),(8000702,'Recalling','Oda',8000701,1,6000002,'1982-04-05','(206)555-0172','oda@example.com',0);
INSERT INTO procedurelog (ProcNum,PatNum,ProcDate,DateComplete,ProcStatus,ProcFee,UnitQty,ToothNum,Surf,ProvNum,CodeNum,ClinicNum) VALUES
  (8000701,8000701,CURDATE() - INTERVAL 2 YEAR,CURDATE() - INTERVAL 2 YEAR,2,60,1,'','',1,(SELECT CodeNum FROM procedurecode WHERE ProcCode='D0120'),6000001),
  (8000702,8000702,CURDATE() - INTERVAL 26 MONTH,CURDATE() - INTERVAL 26 MONTH,2,60,1,'','',1,(SELECT CodeNum FROM procedurecode WHERE ProcCode='D0120'),6000002);
INSERT INTO recall (RecallNum,PatNum,DateDueCalc,DateDue,RecallInterval,RecallStatus,Note,RecallTypeNum,Priority) VALUES
  (8000701,8000701,CURDATE() - INTERVAL 18 MONTH,CURDATE() - INTERVAL 18 MONTH,393216,0,'Sample recall',1,0);
INSERT INTO commlog (CommlogNum,PatNum,CommDateTime,CommType,Note,Mode_,SentOrReceived,CommSource) VALUES
  (8000701,8000701,CURDATE() - INTERVAL 20 DAY + INTERVAL 10 HOUR,(SELECT MIN(DefNum) FROM definition WHERE Category=27 AND ItemValue='RECALL'),'Sample reminder',3,1,0),
  (8000702,8000702,CURDATE() - INTERVAL 200 DAY + INTERVAL 11 HOUR,8000701,'Sample contact',3,1,0);
INSERT INTO webschedrecall (WebSchedRecallNum,ClinicNum,PatNum,RecallNum,DateTimeEntry,DateDue,DateTimeSent,Source) VALUES
  (8000701,6000001,8000701,8000701,CURDATE() - INTERVAL 25 DAY,CURDATE() - INTERVAL 18 MONTH,CURDATE() - INTERVAL 25 DAY + INTERVAL 9 HOUR,2);
INSERT INTO reactivation (ReactivationNum,PatNum,ReactivationStatus,ReactivationNote,DoNotContact) VALUES (8000701,8000702,0,'Sample note',0);";
	}
}
