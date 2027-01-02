// READS-G10: made-up rows for the requests for benefits and for the messages to the collection agency, on top of ReportReadsRows.SQL: a request with its answer and the clearinghouse's page, an old one that names
// nobody and has no answer, and a message of four kinds. For the test that every read has something to ask.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using OpenPmsDentalBusiness;

namespace ApiTrialTests.Reads {
	public static class InsuranceReadsRows {
		private const string TEXT_270="ISA*00*          *00*          *ZZ*991234567      *ZZ*OPENPMSAPI     *261210*0930*^*00501*000000041*0*T*:~GS*HS*991234567*OPENPMSAPI*20261210*0930*41*X*005010X279A1~ST*270*0001*005010X279A1~"
			+"BHT*0022*13*0001*20261210*093005~SE*3*0001~GE*1*41~IEA*1*000000041~";
		private const string TEXT_271="ISA*00*          *00*          *ZZ*OPENPMSAPI     *ZZ*991234567      *261210*0931*^*00501*000000042*0*T*:~GS*HB*OPENPMSAPI*991234567*20261210*0931*42*X*005010X279A1~ST*271*0001*005010X279A1~"
			+"BHT*0022*11*0001*20261210*093105~HL*1**20*1~NM1*PR*2*SYNTHETIC MUTUAL DENTAL*****PI*ZZ123~HL*2*1*21*1~NM1*1P*1*SAMPLE*GRACE****XX*1234567893~HL*3*2*22*0~NM1*IL*1*REPORTLING*HAL****MI*R403~"
			+"REF*6P*GRP100*SYNTHETIC EMPLOYERS GROUP~DMG*D8*19850304*M~DTP*346*D8*20260101~EB*1*IND*30^35~EB*C*IND*35***23*50~SE*14*0001~GE*1*42~IEA*1*000000042~";

		public static string GetSql() {
			string placement=string.Join("|",TsiMsgConstructor.GetPlacementFileHeader().Split('|').Select(x => x=="DEBTOR SSN" ? "000123456" : x=="DEBTOR DATE OF BIRTH" ? "03041985" : "f"));
			string clearinghouse="(SELECT MIN(ClearinghouseNum) FROM clearinghouse WHERE CommBridge="+(int)EclaimsCommBridge.ClaimConnect+")";
			string columns="EtransNum,DateTimeTrans,ClearingHouseNum,Etype,PatNum,PlanNum,InsSubNum,Note,AckCode,EtransMessageTextNum,AckEtransNum";
			return @"
INSERT INTO etransmessagetext (EtransMessageTextNum,MessageText) VALUES (8000601,'"+TEXT_270+"'),(8000602,'"+TEXT_271+@"'),(8000603,'<html><body>Benefits</body></html>');
INSERT INTO carrier (CarrierNum,CarrierName,ElectID,IsCDA,CDAnetVersion) VALUES (8000601,'Synthetic Canadian Carrier','770001',1,'04'),(8000602,'Synthetic Canadian Carrier, never asked','770002',1,'04'),
  (8000603,'Synthetic Carrier, no longer of CDAnet','770003',0,'04');
INSERT INTO etrans (EtransNum,DateTimeTrans,Etype,PatNum,ClaimNum,CarrierNum,OfficeSequenceNumber,CarrierTransCounter) VALUES
  (8000611,@reportday,"+(int)EtransType.Claim_CA+@",8000501,8000699,8000601,345,1),(8000612,@reportday,"+(int)EtransType.ClaimReversal_CA+@",8000501,8000699,8000601,345,2),
  (8000613,@reportday,"+(int)EtransType.EmailResponse_CA+@",0,0,8000602,0,0),(8000614,@reportday,"+(int)EtransType.RequestSumm_CA+@",0,0,8000603,0,0);
INSERT INTO etrans ("+columns+@") VALUES
  (8000601,@reportday,"+clearinghouse+","+(int)EtransType.BenefitInquiry270+@",8000501,7000903,8000503,'Sample note','',8000601,8000602),
  (8000602,@reportday,"+clearinghouse+","+(int)EtransType.BenefitResponse271+@",8000501,7000903,8000503,'','',8000602,8000603),
  (8000603,@reportday,"+clearinghouse+","+(int)EtransType.HTML+@",8000501,7000903,8000503,'','',8000603,0),
  (8000604,@reportday,"+clearinghouse+","+(int)EtransType.BenefitInquiry270+@",0,7000903,8000503,'Old note','',8000601,0);
INSERT INTO tsitranslog (TsiTransLogNum,PatNum,TransType,TransDateTime,TransAmt,AccountBalance,FKeyType,RawMsgText,ClientId,ClinicNum) VALUES
  (8000601,8000501,"+(int)TsiTransType.PL+",@reportday + INTERVAL 9 HOUR,120.5,120.5,0,'"+placement+@"','A1B2',6000001),
  (8000602,8000501,"+(int)TsiTransType.PP+@",@reportday + INTERVAL 10 HOUR,-20.5,100,0,'A1B2|8000501|PP|12102026|20.50|100.00','A1B2',0),
  (8000603,8000502,"+(int)TsiTransType.SS+@",@reportday + INTERVAL 11 HOUR,0,40,0,'A1B2|8000502|SS|12102026|0.00|40.00','A1B2',6000001),
  (8000604,8000501,"+(int)TsiTransType.None+",@reportday + INTERVAL 12 HOUR,0,100,"+(int)TsiFKeyType.PaySplit+@",'','A1B2',6000001);";
		}
	}
}
