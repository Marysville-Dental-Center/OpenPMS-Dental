// PERF-FIX (docs/specs/performance-fixes.md, 4): fewer queries, identical results. The Account module's claim adjustment totals from one query
// per family against the old per-claim query (kept here as the oracle); procedure codes from the cache first against the database. On the
// scratch database; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BACCTTests {
	[TestClass]
	public class QueryParityTests {
		[TestInitialize]
		public void TestInitialize() {
			TestDbAssembly.ConnectOrSkip();
			SalesTaxData.SetUp(0,"");
		}

		private static long CreateClaim(Patient patient,(InsPlan InsPlan,InsSub InsSub,PatPlan PatPlan) insurance,params Procedure[] arrayProcedures) {
			Claim claim=new Claim();
			claim.PatNum=patient.PatNum;
			claim.PlanNum=insurance.InsPlan.PlanNum;
			claim.InsSubNum=insurance.InsSub.InsSubNum;
			claim.ClaimType="P";
			claim.ClaimStatus="S";
			claim.DateService=DateTime.Today.AddDays(-20);
			claim.DateSent=DateTime.Today.AddDays(-19);
			claim.ClaimFee=arrayProcedures.Sum(x => x.ProcFee);
			claim.InsPayEst=10;
			claim.ProvTreat=SalesTaxData.ProvNumDefault();
			claim.ClaimNum=OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(claim);
			foreach(Procedure procedure in arrayProcedures) {
				ClaimProc claimProc=new ClaimProc();
				claimProc.ClaimNum=claim.ClaimNum;
				claimProc.ProcNum=procedure.ProcNum;
				claimProc.PatNum=patient.PatNum;
				claimProc.PlanNum=insurance.InsPlan.PlanNum;
				claimProc.InsSubNum=insurance.InsSub.InsSubNum;
				claimProc.Status=ClaimProcStatus.NotReceived;
				claimProc.ProvNum=SalesTaxData.ProvNumDefault();
				claimProc.FeeBilled=procedure.ProcFee;
				claimProc.InsPayEst=5;
				claimProc.ProcDate=procedure.ProcDate;
				OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(claimProc);
			}
			return claim.ClaimNum;
		}

		[TestMethod]
		public void ClaimAdjustments_OneQueryPerFamily_TheSameTotalsAsOneQueryPerClaim() {
			Patient patient=SalesTaxData.CreatePatient("Parityadj");
			var insurance=SalesTaxData.AddInsurance(patient);
			DateTime date=DateTime.Today.AddDays(-20);
			Procedure procedure1=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,120,ProcStat.C,date);
			Procedure procedure2=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,80,ProcStat.C,date);
			Procedure procedure3=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,45.5,ProcStat.C,date);
			long adjType=SalesTaxData.OtherAdjType();
			SalesTaxData.CreateAdjustment(patient,-10.10,date,adjType,procedure1.ProcNum);
			SalesTaxData.CreateAdjustment(patient,3.33,date,adjType,procedure1.ProcNum);
			SalesTaxData.CreateAdjustment(patient,-0.07,date,adjType,procedure3.ProcNum);
			SalesTaxData.CreateAdjustment(patient,-1.1,date,adjType,0);//not on a procedure
			long claimNum1=CreateClaim(patient,insurance,procedure1,procedure2);
			long claimNum2=CreateClaim(patient,insurance,procedure1,procedure3);//procedure 1 on two claims: counts for each
			long claimNum3=CreateClaim(patient,insurance,procedure2);//no adjustments
			//The query of AccountModules.GetAccount for the claim-procedure rows.
			DataTable rawProcNumsClaim=DataCore.GetTable("SELECT claim.ClaimNum,claimproc.ProcNum,ProcFee*(BaseUnits+UnitQty) procAmt_ "
				+"FROM claim "
				+"INNER JOIN claimproc ON claimproc.ClaimNum=claim.ClaimNum AND claimproc.ProcNum>0 "
				+"LEFT JOIN procedurelog ON procedurelog.ProcNum=claimproc.ProcNum "
				+"WHERE claim.ClaimType!='PreAuth' AND claim.PatNum IN ("+POut.Long(patient.PatNum)+")");
			int countQueries=0;
			Dictionary<string,double> dictAdjTotals=AccountModules.GetAdjTotalsByClaim(rawProcNumsClaim,command => {
				countQueries++;
				return DataCore.GetTable(command);
			});
			Assert.AreEqual(1,countQueries,"One query for the family's claims.");
			foreach(long claimNum in new[] { claimNum1,claimNum2,claimNum3 }) {
				List<long> listProcNums=rawProcNumsClaim.Rows.OfType<DataRow>().Where(x => x["ClaimNum"].ToString()==claimNum.ToString())
					.Select(x => x.Field<long>("ProcNum")).Distinct().ToList();
				string textOld=Adjustments.GetTotForProcs(listProcNums).ToStringNetFx();//the old per-claim query, the oracle
				Assert.AreEqual(textOld,dictAdjTotals[claimNum.ToString()].ToStringNetFx(),"Claim "+claimNum);
			}
			Assert.AreEqual("-6.77",dictAdjTotals[claimNum1.ToString()].ToStringNetFx());
			Assert.AreEqual("-6.84",dictAdjTotals[claimNum2.ToString()].ToStringNetFx());
			Assert.AreEqual("0",dictAdjTotals[claimNum3.ToString()].ToStringNetFx());
			Assert.AreEqual(0,AccountModules.GetAdjTotalsByClaim(rawProcNumsClaim.Clone(),command => throw new InvalidOperationException("no query")).Count,
				"No claim rows: no query.");
			//The Account module reads the family's adjustments on claims once.
			HashSet<DbQueryObj> setQueries=new HashSet<DbQueryObj>();//the monitor fires at the start and the end, with the same object
			ODEventHandler odEventHandler=e => {
				if(e.Tag is DbQueryObj dbQueryObj && dbQueryObj.Command!=null && dbQueryObj.Command.Contains("SUM(AdjAmt)")
					&& dbQueryObj.Command.Contains("FROM adjustment WHERE ProcNum IN")) {
					lock(setQueries) {
						setQueries.Add(dbQueryObj);
					}
				}
			};
			bool isMonitoringBefore=QueryMonitor.Monitor.IsMonitoring;
			QueryMonitor.Monitor.IsMonitoring=true;
			QueryMonitor.Monitor.Fired+=odEventHandler;
			try {
				AccountModules.GetAll(patient.PatNum,DateTime.MinValue,DateTime.Today.AddDays(1),false,false,false,false,false,false);
			}
			finally {
				QueryMonitor.Monitor.Fired-=odEventHandler;
				QueryMonitor.Monitor.IsMonitoring=isMonitoringBefore;
			}
			lock(setQueries) {
				Assert.AreEqual(1,setQueries.Count,"Three claims, one adjustments query: "+string.Join(" / ",setQueries.Select(x => x.Command)));
			}
		}

		[TestMethod]
		public void ProcCodes_CacheFirst_TheSameCodes_AndOneTheCacheLacksReadFromTheDatabaseOnce() {
			ProcedureCodes.RefreshCache();
			foreach(ProcedureCode procedureCodeDb in ProcedureCodes.GetAllCodes().Take(200)) {
				ProcedureCode procedureCode=ProcedureCodes.GetProcCodeCacheFirst(procedureCodeDb.CodeNum);
				Assert.AreEqual(procedureCodeDb.ProcCode,procedureCode.ProcCode);
				Assert.AreEqual(procedureCodeDb.TreatArea,procedureCode.TreatArea);
				Assert.AreEqual(procedureCodeDb.Descript,procedureCode.Descript);
			}
			//A code added on another computer, whose signal has not reached this one's cache.
			ProcedureCode procedureCodeNew=new ProcedureCode { ProcCode="ZPAR"+DateTime.Now.ToString("HHmmss"),Descript="Synthetic parity",AbbrDesc="SynPar",
				TreatArea=TreatmentArea.Surf,ProcCat=ProcedureCodes.GetAllCodes().First().ProcCat };
			procedureCodeNew.CodeNum=OpenPmsDentalBusiness.Crud.ProcedureCodeCrud.Insert(procedureCodeNew);
			Assert.AreEqual(0,ProcedureCodes.GetProcCode(procedureCodeNew.CodeNum).CodeNum,"Not in the cache yet.");
			Dictionary<long,ProcedureCode> dictFromDb=new Dictionary<long,ProcedureCode>();
			ProcedureCode procedureCodeRead=ProcedureCodes.GetProcCodeCacheFirst(procedureCodeNew.CodeNum,dictFromDb);
			Assert.AreEqual(procedureCodeNew.ProcCode,procedureCodeRead.ProcCode,"Read from the database.");
			Assert.AreEqual(TreatmentArea.Surf,procedureCodeRead.TreatArea);
			Assert.AreSame(procedureCodeRead,ProcedureCodes.GetProcCodeCacheFirst(procedureCodeNew.CodeNum,dictFromDb),"Once per code per refresh.");
			Assert.AreEqual(0,ProcedureCodes.GetProcCodeCacheFirst(0).CodeNum);
			//The Chart's progress notes show the code's treatment area for a procedure with it (the Surf column), from the database.
			Patient patient=SalesTaxData.CreatePatient("Paritycode");
			Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=procedureCodeNew.CodeNum,ProcFee=10,ProcStatus=ProcStat.C,ProcDate=DateTime.Today,
				DateTP=DateTime.Today,DateEntryC=DateTime.Today,ProvNum=SalesTaxData.ProvNumDefault(),UnitQty=1,ToothRange="",Surf="MO",ToothNum="3" };
			Procedures.Insert(procedure);
			DataTable tableProgNotes=ChartModules.GetProgNotes(patient.PatNum,false);
			DataRow dataRow=tableProgNotes.Rows.OfType<DataRow>().Single(x => x["ProcNum"].ToString()==procedure.ProcNum.ToString());
			Assert.AreEqual(procedureCodeNew.CodeNum.ToString(),dataRow["CodeNum"].ToString());
			Assert.AreEqual(Tooth.GetQuadrant("3"),dataRow["quadrant"].ToString(),"The code's treatment area (Surf), read from the database.");
			Assert.AreNotEqual("",dataRow["quadrant"].ToString());
			ProcedureCodes.RefreshCache();
		}
	}
}
