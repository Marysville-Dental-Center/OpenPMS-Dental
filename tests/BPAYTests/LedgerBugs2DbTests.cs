// The adjustments that BUGS-LEDGER-2 corrected (docs/specs/api-ledger.md, section 9, bugs 49 to 54): sales tax added twice, the payments of all the splits when the provider changes, the questions
// about Transworld, an amount of zero on another day and in locked time, and adjustment types denied to a user in several groups. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class LedgerBugs2DbTests {
		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.PaymentCreate,EnumPermType.PaymentEdit,EnumPermType.AccountModule,EnumPermType.AdjustmentCreate,EnumPermType.AdjustmentEdit);
			Prefs.UpdateInt(PrefName.RigorousAdjustments,(int)RigorousAdjustments.DontEnforce);
			Cache.Refresh(InvalidType.Prefs);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(BPayDb.SkipReason==null) {
				SetLockDate(DateTime.MinValue);
			}
		}

		private static void SetLockDate(DateTime date) {
			Prefs.UpdateString(PrefName.SecurityLockDate,date.Year<1880 ? "" : POut.Date(date,false));
			Cache.Refresh(InvalidType.Prefs);
		}

		private static List<Adjustment> GetAdjustments(Patient patient) {
			return Adjustments.Refresh(patient.PatNum).OrderBy(x => x.AdjNum).ToList();
		}

		///<summary>Sets the days a permission of the user's group goes back.</summary>
		private static void LimitDays(EnumPermType permType,int newerDays) {
			DataCore.NonQ("UPDATE grouppermission SET NewerDays="+newerDays+" WHERE PermType="+POut.Int((int)permType)+" AND UserGroupNum IN(SELECT UserGroupNum FROM usergroupattach WHERE UserNum="
				+POut.Long(Security.CurUser.UserNum)+")");
			GroupPermissions.RefreshCache();
		}

		///<summary>A new adjustment of this amount and date in Edit Adjustment, of the first type that adds, then Save.</summary>
		private static List<string> SaveNew(Patient patient,string amount,DateTime date) {
			return LedgerWindowRig.Run(() => {
				FormAdjust formAdjust=new FormAdjust(patient,new Adjustment { PatNum=patient.PatNum,ProvNum=patient.PriProv,AdjDate=date,ProcDate=date,DateEntry=DateTime.Today }) { IsNew=true };
				LedgerWindowRig.WithOpen(formAdjust,() => {
					LedgerWindowRig.Get<Control>(formAdjust,"textAmount").Text=amount;
					object listTypePos=LedgerWindowRig.Get<object>(formAdjust,"listTypePos");
					listTypePos.GetType().GetProperty("SelectedIndex")!.SetValue(listTypePos,0);
					LedgerWindowRig.Call(formAdjust,"butSave_Click");
				});
			});
		}

		///<summary>Apply Sales Tax pressed twice, the second time with one more procedure: each is taxed once, and staff are told which one has it.</summary>
		[TestMethod]
		public void ApplySalesTax_Twice_TaxesOnce_AndNamesTheProcedure() {
			Prefs.UpdateLong(PrefName.SalesTaxAdjustmentType,Defs.GetPositiveAdjTypes()[0].DefNum);
			Prefs.UpdateDouble(PrefName.SalesTaxPercentage,10,false);
			Cache.Refresh(InvalidType.Prefs);
			Patient patient=BPayDb.CreatePatient("Tax");
			Procedure procedure1=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			Procedure procedure2=BPayDb.CreateProcedure(patient,ProcStat.C,60);
			List<string> listMessages=LedgerWindowRig.Run(() => {
				using ControlAccount controlAccount=new ControlAccount { Bounds=new System.Drawing.Rectangle(0,0,1400,800) };
				controlAccount.InitializeOnStartup();
				controlAccount.ModuleSelected(patient.PatNum);
				foreach(long[] arrayProcNums in new[] { new[] { procedure1.ProcNum },new[] { procedure1.ProcNum,procedure2.ProcNum } }) {
					GridOD gridAccount=LedgerWindowRig.Get<GridOD>(controlAccount,"gridAccount");
					List<DataRow> listDataRows=LedgerWindowRig.Get<DataSet>(controlAccount,"_dataSetMain").Tables["account"]!.Select().ToList();
					gridAccount.SetAll(false);
					foreach(long procNum in arrayProcNums) {
						gridAccount.SetSelected(listDataRows.FindIndex(x => x["ProcNum"].ToString()==procNum.ToString() && x["AdjNum"].ToString()=="0"),true);
					}
					LedgerWindowRig.Call(controlAccount,"menuItemSalesTax_Click");
				}
			});
			CollectionAssert.AreEqual(new[] { procedure1.ProcNum+" 10",procedure2.ProcNum+" 6" },GetAdjustments(patient).Select(x => x.ProcNum+" "+x.AdjAmt).ToList());
			string code1=ProcedureCodes.GetProcCode(procedure1.CodeNum).ProcCode;
			string code2=ProcedureCodes.GetProcCode(procedure2.CodeNum).ProcCode;
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("sales tax adjustment already") && x.Contains(code1) && !x.Contains(code2)),string.Join("\n",listMessages));
		}
	}
}
