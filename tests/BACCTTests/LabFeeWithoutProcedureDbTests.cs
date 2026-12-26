// A completed lab fee whose procedure is not on the account (it was deleted, or is not completed any more) is a line of its own: the account's balance is the aging's.
// On the scratch database, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BACCTTests {
	[TestClass]
	public class LabFeeWithoutProcedureDbTests {
		private static readonly DateTime _date=DateTime.Today.AddDays(-10);

		[TestInitialize]
		public void TestInitialize() {
			TestDbAssembly.ConnectOrSkip();
			SalesTaxData.SetUp(0,"");
		}

		private static Procedure CreateLabFee(Patient patient,Procedure procedure,double fee) {
			Procedure procedureLab=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,fee,ProcStat.C,_date);
			DataCore.NonQ("UPDATE procedurelog SET ProcNumLab="+POut.Long(procedure.ProcNum)+" WHERE ProcNum="+POut.Long(procedureLab.ProcNum));
			return procedureLab;
		}

		private static List<DataRow> GetStatementRows(Patient patient,bool isIntermingled) {
			Statement statement=new Statement { PatNum=patient.PatNum,DateSent=DateTime.Today,DateRangeFrom=DateTime.MinValue,DateRangeTo=DateTime.Today.AddDays(1),
				Mode_=StatementMode.InPerson,SinglePatient=true,Intermingled=isIntermingled,StatementType=StmtType.NotSet,Note="",NoteBold="" };
			return AccountModules.GetAccount(patient.PatNum,statement).Tables["account"].Rows.Cast<DataRow>().ToList();
		}

		private static string GetKeys(IEnumerable<DataRow> listRows) {
			return string.Join(",",listRows.Where(x => x["ProcNum"].ToString()!="0").Select(x => x["ProcNum"].ToString()));
		}

		[TestMethod]
		[DataRow(ProcStat.D)]
		[DataRow(ProcStat.TP)]
		public void TheProcedureIsNotOnTheAccount_TheLabFeeIsALineOfItsOwn(ProcStat procStat) {
			Patient patient=SalesTaxData.CreatePatient("Labalone"+procStat);
			Procedure procedure=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,100,ProcStat.C,_date);
			Procedure procedureLab=CreateLabFee(patient,procedure,40);
			Procedure procedureLater=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,25,ProcStat.C,_date.AddDays(3));
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+POut.Enum(procStat)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));

			AccountModules.LoadData loadData=AccountModules.GetAll(patient.PatNum,DateTime.MinValue,DateTime.Today.AddDays(1),false,false,false,false,false,false);

			List<DataRow> listRows=loadData.DataSetMain.Tables["account"].Rows.Cast<DataRow>().ToList();
			string keys=procedureLab.ProcNum+","+procedureLater.ProcNum;
			Assert.AreEqual(keys,GetKeys(listRows),"At its own date.");
			Assert.IsFalse(listRows[0]["description"].ToString().StartsWith("^"),"The mark points to the line above, which is not its procedure.");
			Assert.AreEqual(65,PIn.Double(listRows.Last()["balanceDouble"].ToString()),0.001);
			Assert.AreEqual(65,loadData.Fam.ListPats[0].BalTotal,0.001,"The aging counts the lab fee.");
			Assert.AreEqual(65,Patients.GetPat(patient.PatNum).EstBalance,0.001);
			Assert.AreEqual(keys,GetKeys(GetStatementRows(patient,isIntermingled:false)),"A statement.");
			Assert.AreEqual(keys,GetKeys(GetStatementRows(patient,isIntermingled:true)),"A statement with the family's lines together.");
		}

		[TestMethod]
		public void TheProcedureIsOnTheAccount_TheLabFeeComesRightAfterIt() {
			Patient patient=SalesTaxData.CreatePatient("Labwith");
			Procedure procedure=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,100,ProcStat.C,_date);
			Procedure procedureOther=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,25,ProcStat.C,_date);
			Procedure procedureLab=CreateLabFee(patient,procedure,40);

			AccountModules.LoadData loadData=AccountModules.GetAll(patient.PatNum,DateTime.MinValue,DateTime.Today.AddDays(1),false,false,false,false,false,false);

			List<DataRow> listRows=loadData.DataSetMain.Tables["account"].Rows.Cast<DataRow>().ToList();
			Assert.AreEqual(procedure.ProcNum+","+procedureLab.ProcNum+","+procedureOther.ProcNum,GetKeys(listRows));
			Assert.IsTrue(listRows[1]["description"].ToString().StartsWith("^ ^ "));
			Assert.AreEqual(165,PIn.Double(listRows.Last()["balanceDouble"].ToString()),0.001);
		}
	}
}
