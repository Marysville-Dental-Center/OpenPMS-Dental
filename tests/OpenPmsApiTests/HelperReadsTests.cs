// PLAIN-READS (docs/port-notes/PLAIN-READS.md): what the helpers beside the windows ask through the OpenPMS API: unearned money, a card charged twice, a fee, an override of a plan, group notes, and
// what a claim's carriers and codes are. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;
using Rows=OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class HelperReadsTests {
		private const long PATIENT=21;
		private const long UNEARNED=8;
		private const long UNEARNED_HIDDEN=9;
		private AreaKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.TasksCommlog);
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiArea[] arrayAreas={ ApiArea.Procedures,ApiArea.Claims,ApiArea.Ledger,ApiArea.InsuranceSetup,ApiArea.Patients,ApiArea.Statements };
			ApiRouting.FuncIsReadRoutedOverride=x => arrayAreas.Contains(x);
			ApiStatements.FuncGetSessionOverride=() => Rows.ApiRows.FuncGetSessionOverride!();
			B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def> { new B.Def { DefNum=UNEARNED,Category=B.DefCat.PaySplitUnearnedType,ItemName="Prepayment",ItemValue="" },
				new B.Def { DefNum=UNEARNED_HIDDEN,Category=B.DefCat.PaySplitUnearnedType,ItemName="Planned",ItemValue="X" } },"Def"));
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=31,ProcCode="Z0001" },new B.ProcedureCode { CodeNum=32,ProcCode="Z0002" },
				new B.ProcedureCode { CodeNum=86,ProcCode="D9986" } },"ProcedureCode"));
			B.FeeScheds.FillCacheFromTable(B.Crud.FeeSchedCrud.ListToTable(new List<B.FeeSched> { new B.FeeSched { FeeSchedNum=4,Description="Sample" } },"FeeSched"));
			_kit.TakeRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			B.FeeScheds.ClearCache();
			B.ProcedureCodes.ClearCache();
			B.Defs.ClearCache();
			ApiStatements.FuncGetSessionOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		private long Add<T>(JsonObject jsonObject) where T:B.TableBase {
			return _kit.Rows.Add(Rows.ApiRowTables.Get(typeof(T)),jsonObject);
		}

		///<summary>Money that is on a procedure, and that of a type that is hidden, is not unearned.</summary>
		[TestMethod]
		public void UnearnedMoney_IsOneQuestion() {
			void AddSplit(double amount,long unearnedType,long? procNum=null,long patNum=PATIENT) =>
				Add<B.PaySplit>(new JsonObject { ["PatNum"]=patNum,["PayNum"]=100+(long)amount,["SplitAmt"]=amount,["UnearnedType"]=unearnedType==0 ? (long?)null : unearnedType,["ProcNum"]=procNum,["DatePay"]="2026-11-02" });
			AddSplit(50,UNEARNED);
			AddSplit(7,UNEARNED,patNum:22);
			AddSplit(20,UNEARNED,procNum:41);
			AddSplit(30,UNEARNED_HIDDEN);
			AddSplit(40,0);
			AddSplit(1000,UNEARNED,patNum:23);
			Assert.AreEqual(57m,B.PaySplits.GetTotalAmountOfUnearnedForPats(new List<long> { PATIENT,22 }));
			Assert.AreEqual(7m,B.PaySplits.GetTotalAmountOfUnearnedForPats(new List<long> { PATIENT,22 },payNumExcluded:150));
			Assert.AreEqual(2,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void ACardChargedTheSameAmountToday_IsFound() {
			void AddPayment(double amount,string source,bool isCompleted,string date="2026-11-02") => Add<B.Payment>(new JsonObject { ["PatNum"]=PATIENT,["PayAmt"]=amount,["PaymentSource"]=source,
				["IsCcCompleted"]=isCompleted,["PayDate"]=date });
			AddPayment(80,"XServer",true);
			AddPayment(90,"XServer",false);
			AddPayment(70,"None",true);
			AddPayment(60,"XServer",true,"2026-11-01");
			bool Has(double amount,long payNumExclude=0) => B.Payments.HasSameCardPaymentOnDate(PATIENT,amount,new DateTime(2026,11,2),payNumExclude);
			Assert.AreEqual("True False False False",Has(80)+" "+Has(90)+" "+Has(70)+" "+Has(60),"completed, not completed, no card, yesterday");
			Assert.IsFalse(Has(80,B.Payments.Refresh(PATIENT).First(x => x.PayAmt==80).PayNum),"itself");
		}

		///<summary>By the program's own rules: the clinic's before the general one, and none that begins later.</summary>
		[TestMethod]
		public void AFee_AndAPlansOverride() {
			void AddFee(double amount,long? clinicNum,string? dateEffective=null) => Add<B.Fee>(new JsonObject { ["FeeSched"]=4,["CodeNum"]=31,["Amount"]=amount,["ClinicNum"]=clinicNum,["DateEffective"]=dateEffective });
			AddFee(100,null);
			AddFee(120,5);
			AddFee(500,5,"2099-01-01");
			Assert.AreEqual(120,B.Fees.GetAmount0(31,4,5));
			Assert.AreEqual(100,B.Fees.GetAmount0(31,4,6));
			Assert.AreEqual(0,B.Fees.GetAmount0(32,4,5));
			Assert.AreEqual(3,_kit.TakeRequests().Count);
			Add<B.InsPlanPreference>(new JsonObject { ["PlanNum"]=9,["FKey"]=31,["FKeyType"]="ProcCodeNoBillIns",["ValueString"]=((int)B.NoBillInsOverride.DoNotUsuallyBillToIns).ToString() });
			B.ProcedureCode procedureCode=B.ProcedureCodes.GetProcCode(31);
			Assert.IsTrue(B.InsPlanPreferences.NoBillIns(procedureCode,new B.InsPlan { PlanNum=9 }));
			Assert.IsFalse(B.InsPlanPreferences.NoBillIns(procedureCode,new B.InsPlan { PlanNum=10 }));
		}

		[TestMethod]
		public void WhetherSomethingWasCompleted_ABrokenVisitAside() {
			void AddProcedure(long codeNum,string status) => Add<B.Procedure>(new JsonObject { ["PatNum"]=PATIENT,["CodeNum"]=codeNum,["ProcStatus"]=status,["ProcDate"]="2026-11-02" });
			AddProcedure(86,"C");
			AddProcedure(31,"TP");
			Assert.IsFalse(B.Procedures.AreAnyComplete(PATIENT));
			AddProcedure(32,"C");
			Assert.IsTrue(B.Procedures.AreAnyComplete(PATIENT));
			_kit.TakeRequests();
			Assert.IsFalse(B.Procedures.AreAnyComplete(0));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void WhatGroupNotesAreOf_IsOneQuestion() {
			_kit.Api.Serve(ApiOperations.ListProcedureGroupNotes,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["ProcNum"]=61,["PatNum"]=PATIENT,["ProcNums"]=new JsonArray(41,42),["Note"]="",["IsSigned"]=false }) });
			Assert.AreEqual("61 41,61 42",string.Join(",",B.ProcGroupItems.Refresh(PATIENT).Select(x => x.GroupNum+" "+x.ProcNum)));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Assert.AreEqual(0,B.ProcGroupItems.Refresh(0).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>A statement that was deleted meanwhile is none, as from the database.</summary>
		[TestMethod]
		public void AStatementThatIsGone_IsNone() {
			_kit.Api.Serve(ApiOperations.GetStatement,call => throw new FakeSetupListsApi.Refusal(404,"not_found","Not found."));
			Assert.IsNull(B.Statements.GetStatement(7));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Assert.IsNull(B.Statements.GetStatement(0));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>A code for each procedure of the claim, and what the patient still owes of those that are complete.</summary>
		[TestMethod]
		public void AClaimsCodes_AndThePatientsPart() {
			long procNum=Add<B.Procedure>(new JsonObject { ["PatNum"]=PATIENT,["CodeNum"]=31,["ProcStatus"]="C",["ProcFee"]=100,["UnitQty"]=1,["ProcDate"]="2026-11-02" });
			long procNumOther=Add<B.Procedure>(new JsonObject { ["PatNum"]=PATIENT,["CodeNum"]=32,["ProcStatus"]="C",["ProcFee"]=900,["UnitQty"]=1,["ProcDate"]="2026-11-02" });
			Add<B.ClaimProc>(new JsonObject { ["PatNum"]=PATIENT,["ClaimNum"]=71,["ProcNum"]=procNum,["Status"]="NotReceived",["InsPayEst"]=60,["FeeBilled"]=100 });
			Add<B.ClaimProc>(new JsonObject { ["PatNum"]=PATIENT,["ClaimNum"]=72,["ProcNum"]=procNumOther,["Status"]="NotReceived",["InsPayEst"]=1 });
			Add<B.Adjustment>(new JsonObject { ["PatNum"]=PATIENT,["ProcNum"]=procNum,["AdjAmt"]=-5,["AdjDate"]="2026-11-02" });
			Assert.AreEqual("Z0001",string.Join(",",B.ProcedureCodes.GetForClaim(71).Select(x => x.ProcCode)));
			Assert.AreEqual(35m,B.ClaimProcs.GetPatPortionForClaim(new B.Claim { ClaimNum=71,PatNum=PATIENT }));
		}
	}
}
