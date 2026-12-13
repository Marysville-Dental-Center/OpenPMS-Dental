// PERF-FIX (docs/specs/performance-fixes.md, 2.2 and 2.3): the Account module's aging after the module shows, and the families' aging run
// through the progress window's runner. On the scratch database, through the database path of the rules (ApiRouting.FuncIsRoutedOverride
// false): the same figures and tables as the aging run first. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BACCTTests {
	[TestClass]
	public class AccountAgingDeferredTests {
		[TestInitialize]
		public void TestInitialize() {
			TestDbAssembly.ConnectOrSkip();
			SalesTaxData.SetUp(0,"");
		}

		///<summary>A family of two with completed work 40 and 10 days ago and an adjustment; its stored aging is all zero (aging never ran).</summary>
		private static Patient CreateFamily(string lName) {
			Patient patientGuarantor=SalesTaxData.CreatePatient(lName);
			Patient patientChild=SalesTaxData.CreatePatient(lName);
			Patient patientChildOld=patientChild.Copy();
			patientChild.Guarantor=patientGuarantor.PatNum;
			OpenPmsDentalBusiness.Crud.PatientCrud.Update(patientChild,patientChildOld);
			SalesTaxData.CreateProc(patientGuarantor,SalesTaxData.CODE_PLAIN,100,ProcStat.C,DateTime.Today.AddDays(-40));
			SalesTaxData.CreateProc(patientChild,SalesTaxData.CODE_PLAIN,60,ProcStat.C,DateTime.Today.AddDays(-10));
			SalesTaxData.CreateAdjustment(patientChild,-15,DateTime.Today.AddDays(-5),SalesTaxData.OtherAdjType());
			return patientGuarantor;
		}

		private static AccountModules.LoadData GetAll(long patNum,bool isAgingDeferred) {
			return AccountModules.GetAll(patNum,DateTime.MinValue,DateTime.Today.AddDays(1),false,false,false,false,false,false,isAgingDeferred);
		}

		private static List<string> GetRowTexts(DataTable dataTable) {
			List<string> listTexts=new List<string>();
			foreach(DataRow dataRow in dataTable.Rows) {
				listTexts.Add(string.Join("|",dataTable.Columns.Cast<DataColumn>().Select(x => x.ColumnName+"="+dataRow[x])));
			}
			return listTexts;
		}

		[TestMethod]
		public void Deferred_SameTables_AndTheAgingAfterShowGivesTheFiguresOfTheAgingRunFirst() {
			Patient patientGuarantor=CreateFamily("Agingdeferred");
			AccountModules.LoadData loadDataDeferred=GetAll(patientGuarantor.PatNum,true);
			Assert.AreEqual(0,loadDataDeferred.Fam.ListPats[0].BalTotal,"Deferred: the module shows the aging stored last.");
			List<AccountAgingFigures> listAgingFigures=AccountAgingAfterShow.AgeFamily(patientGuarantor.PatNum);
			Assert.IsNotNull(listAgingFigures);
			AccountModules.LoadData loadDataFirst=GetAll(patientGuarantor.PatNum,false);
			foreach(string tableName in new[] { "account","misc" }) {
				CollectionAssert.AreEqual(GetRowTexts(loadDataFirst.DataSetMain.Tables[tableName]),GetRowTexts(loadDataDeferred.DataSetMain.Tables[tableName]),
					tableName+": the aging changes nothing GetAll reads but the family's figures.");
			}
			Assert.AreEqual(145,loadDataFirst.Fam.ListPats[0].BalTotal,0.001);
			foreach(Patient patient in loadDataFirst.Fam.ListPats) {
				AccountAgingFigures accountAgingFigures=listAgingFigures.Single(x => x.PatNum==patient.PatNum);
				Patient patientDeferred=loadDataDeferred.Fam.ListPats.Single(x => x.PatNum==patient.PatNum);
				accountAgingFigures.ApplyTo(patientDeferred);
				foreach(Func<Patient,double> funcField in new Func<Patient,double>[] { x => x.Bal_0_30,x => x.Bal_31_60,x => x.Bal_61_90,x => x.BalOver90,
					x => x.BalTotal,x => x.InsEst,x => x.PayPlanDue })
				{
					Assert.AreEqual(funcField(patient),funcField(patientDeferred),0.001,"Patient "+patient.PatNum+": the same figures, applied after the show.");
				}
			}
			Assert.AreEqual(145,loadDataFirst.Fam.ListPats[0].Bal_0_30+loadDataFirst.Fam.ListPats[0].Bal_31_60,0.001,"The work of 40 and 10 days ago.");
		}

		[TestMethod]
		public void AfterShow_RunsOffTheCallersThread_ANewerStartSupersedes() {
			int threadIdTest=Environment.CurrentManagedThreadId;
			int threadIdAging=0;
			using ManualResetEventSlim manualResetEventGo=new ManualResetEventSlim();
			AccountAgingAfterShow accountAgingAfterShow=new AccountAgingAfterShow(guarantorNum => {
				threadIdAging=Environment.CurrentManagedThreadId;
				manualResetEventGo.Wait(TimeSpan.FromSeconds(20));
				return new List<AccountAgingFigures> { new AccountAgingFigures { PatNum=guarantorNum,BalTotal=guarantorNum } };
			});
			Assert.IsTrue(accountAgingAfterShow.GetPendingAsync().IsCompleted,"Nothing pending before a start.");
			long ticketFirst=accountAgingAfterShow.Start(901);
			Assert.IsFalse(accountAgingAfterShow.GetPendingAsync().IsCompleted,"An action that reads the aging waits for it.");
			long ticketSecond=accountAgingAfterShow.Start(902);
			Assert.IsFalse(accountAgingAfterShow.IsLatest(ticketFirst));
			Assert.IsTrue(accountAgingAfterShow.IsLatest(ticketSecond));
			manualResetEventGo.Set();
			List<AccountAgingFigures> listAgingFigures=accountAgingAfterShow.GetPendingAsync().GetAwaiter().GetResult();
			Assert.AreEqual(902,listAgingFigures.Single().PatNum,"The latest start's result.");
			Assert.AreNotEqual(threadIdTest,threadIdAging);
			accountAgingAfterShow.Clear();
			Assert.IsFalse(accountAgingAfterShow.IsLatest(ticketSecond),"No family shown: a result on its way is dropped.");
			Assert.IsNull(accountAgingAfterShow.GetPendingAsync().GetAwaiter().GetResult());
		}

		[TestMethod]
		public void AgingUpdate_RunsThroughTheRunner_OffTheCallersThread() {
			Patient patientGuarantor=CreateFamily("Agingbatch");
			int threadIdTest=Environment.CurrentManagedThreadId;
			int threadIdAging=0;
			string message=AgingUpdate.Run(new List<long> { patientGuarantor.PatNum },action => {
				//As the progress window: the action on a background thread, the caller waiting without blocking its own work.
				Thread thread=new Thread(() => {
					threadIdAging=Environment.CurrentManagedThreadId;
					action();
				});
				thread.Start();
				thread.Join();
			});
			Assert.AreEqual("",message);
			Assert.AreNotEqual(threadIdTest,threadIdAging);
			Assert.AreEqual(145,Patients.GetPat(patientGuarantor.PatNum).BalTotal,0.001);
		}

		[TestMethod]
		public void AgingUpdate_ARefusal_IsTheMessage_NotAnException() {
			string message=AgingUpdate.Run(new List<long> { 1 },action => action());
			Assert.AreEqual("",message,"The database path ages a family that has no rows as zero.");
			Func<OpenPmsDentalBusiness.Api.ApiArea,bool> funcIsRoutedBefore=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride;
			try {
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;//as in the program on a computer with no API address
				message=AgingUpdate.Run(new List<long> { 1 },action => action());
			}
			finally {
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
			}
			StringAssert.Contains(message,"no OpenPMS API address is set on this computer");
		}
	}
}
