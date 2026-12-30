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

		///<summary>Edit Adjustment enabled Detach again after it had found the split: the adjustment could be taken off its procedure with a payment on it.</summary>
		[TestMethod]
		public void AnAdjustmentThatAPaymentIsOn_CannotBeDetached() {
			Patient patient=BPayDb.CreatePatient("Detach");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",50,DateTime.Today);
			foreach(bool isPaid in new[] { false,true }) {
				Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,40,procNum:procedure.ProcNum,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:patient.PriProv);
				if(isPaid) {
					Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,20,DateTime.Today,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum);
					PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,AdjNum=adjustment.AdjNum,ProvNum=patient.PriProv,SplitAmt=20,DatePay=payment.PayDate });
				}
				LedgerWindowRig.Run(() => {
					FormAdjust formAdjust=new FormAdjust(patient,Adjustments.GetOne(adjustment.AdjNum));
					LedgerWindowRig.WithOpen(formAdjust,() => {
						Assert.AreEqual(!isPaid,LedgerWindowRig.Get<Control>(formAdjust,"butAttachProc").Enabled);
						Assert.AreEqual(!isPaid,LedgerWindowRig.Get<Control>(formAdjust,"butDetachProc").Enabled);
					});
				});
			}
		}

		///<summary>An adjustment of an earlier version whose patient is no longer in the database opens and is saved, with Transworld and without it, also where the window is given no patient (a report).</summary>
		[TestMethod]
		public void AnAdjustmentWhosePatientIsGone_OpensAndIsSaved() {
			Patient patient=BPayDb.CreatePatient("Gone");
			Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,40,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:patient.PriProv);
			DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(patient.PatNum));
			bool isTransworldOld=Programs.IsEnabled(ProgramName.Transworld);
			try {
				foreach(bool isTransworld in new[] { false,true }) {
					DataCore.NonQ("UPDATE program SET Enabled="+POut.Bool(isTransworld)+" WHERE ProgName='Transworld'");
					Cache.Refresh(InvalidType.Programs);
					LedgerWindowRig.Run(() => {
						FormAdjust formAdjust=new FormAdjust(isTransworld ? null : patient,Adjustments.GetOne(adjustment.AdjNum));
						LedgerWindowRig.WithOpen(formAdjust,() => {
							LedgerWindowRig.Get<Control>(formAdjust,"textNote").Text="Note "+isTransworld;
							LedgerWindowRig.Call(formAdjust,"butSave_Click");
						});
					});
					Assert.AreEqual("Note "+isTransworld,Adjustments.GetOne(adjustment.AdjNum).AdjNote);
				}
			}
			finally {
				DataCore.NonQ("UPDATE program SET Enabled="+POut.Bool(isTransworldOld)+" WHERE ProgName='Transworld'");
				Cache.Refresh(InvalidType.Programs);
				DataCore.NonQ("DELETE FROM adjustment WHERE AdjNum="+POut.Long(adjustment.AdjNum));
			}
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

		///<summary>Two splits, both with another provider: the first's payment is open, the second's is in locked time. Neither changes.</summary>
		[TestMethod]
		public void ProviderChanged_EverySplitsPaymentHasToBeOpen() {
			RigorousAccounting rigorousAccountingOld=PrefC.GetEnum<RigorousAccounting>(PrefName.RigorousAccounting);
			Prefs.UpdateInt(PrefName.RigorousAccounting,(int)RigorousAccounting.EnforceFully);
			Cache.Refresh(InvalidType.Prefs);
			try {
				Patient patient=BPayDb.CreatePatient("ProvChange");
				long provNumNew=ProviderT.CreateProvider("PC"+Guid.NewGuid().ToString("N").Substring(0,4));
				Cache.Refresh(InvalidType.Providers);
				Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,40,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:patient.PriProv);
				foreach(int daysAgo in new[] { 0,30 }) {
					Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,20,DateTime.Today.AddDays(-daysAgo),payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum);
					PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,AdjNum=adjustment.AdjNum,ProvNum=patient.PriProv,SplitAmt=20,DatePay=payment.PayDate });
				}
				SetLockDate(DateTime.Today.AddDays(-10));
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormAdjust formAdjust=new FormAdjust(patient,Adjustments.GetOne(adjustment.AdjNum));
					LedgerWindowRig.WithOpen(formAdjust,() => {
						object comboProv=LedgerWindowRig.Get<object>(formAdjust,"comboProv");
						comboProv.GetType().GetMethod("SetSelectedProvNum")!.Invoke(comboProv,new object[] { provNumNew });
						LedgerWindowRig.Call(formAdjust,"butSave_Click");
					});
				},text => text.Contains("associated payment splits") ? DialogResult.OK : (DialogResult?)null);
				string messages=string.Join("\n",listMessages);
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM paysplit WHERE AdjNum="+POut.Long(adjustment.AdjNum)+" AND ProvNum="+POut.Long(provNumNew)),messages);
				Assert.AreEqual(patient.PriProv,Adjustments.GetOne(adjustment.AdjNum).ProvNum,messages);
				Assert.IsTrue(listMessages.Any(x => x.Contains("Locked by Administrator")),messages);
			}
			finally {
				Prefs.UpdateInt(PrefName.RigorousAccounting,(int)rigorousAccountingOld);
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		private static List<string> SaveMultiple(Patient patient,Func<string,DialogResult?>? funcAnswer,params Adjustment[] arrayAdjustments) {
			return LedgerWindowRig.Run(() => {
				FormAdjMulti formAdjMulti=new FormAdjMulti(patient,listAdjustments:arrayAdjustments.ToList());
				LedgerWindowRig.WithOpen(formAdjMulti,() => LedgerWindowRig.Call(formAdjMulti,"butSave_Click"));
			},funcAnswer);
		}

		private static Adjustment NewAdjustment(Patient patient,double amount,DateTime date,long adjType) {
			return new Adjustment { PatNum=patient.PatNum,ProvNum=patient.PriProv,AdjAmt=amount,AdjDate=date,AdjType=adjType,AdjNote="" };
		}

		///<summary>Update in Add Multiple Adjustments: a mistyped amount became 0.00 in the selected adjustments, and an empty date 01/01/0001, without a word.</summary>
		[TestMethod]
		public void AddMultiple_Update_TakesNoMistypedAmountOrDate() {
			Patient patient=BPayDb.CreatePatient("MultiTyped");
			long adjType=Defs.GetPositiveAdjTypes()[0].DefNum;
			string today=DateTime.Today.ToShortDateString();
			foreach((string amount,string date,string message) in new[] { ("2O",today,"valid amount"),("",today,"valid amount"),("20","13/45/2026","valid date"),("20","","valid date"),("20",today,"") }) {
				Adjustment adjustment=NewAdjustment(patient,35,DateTime.Today.AddDays(-1),adjType);
				string messages=string.Join(" | ",LedgerWindowRig.Run(() => {
					FormAdjMulti formAdjMulti=new FormAdjMulti(patient,listAdjustments:new List<Adjustment> { adjustment });
					LedgerWindowRig.WithOpen(formAdjMulti,() => {
						GridOD gridOD=LedgerWindowRig.Get<GridOD>(formAdjMulti,"gridMain");
						gridOD.SetAll(false);
						gridOD.SetSelected(gridOD.ListGridRows.FindIndex(x => x.Tag is Adjustment),true);
						OpenPmsDental.UI.ListBox listBox=LedgerWindowRig.Get<OpenPmsDental.UI.ListBox>(formAdjMulti,"listTypePos");
						listBox.SetSelected(0);
						LedgerWindowRig.Get<Control>(formAdjMulti,"dateAdjustment").Text=date;
						LedgerWindowRig.Get<Control>(formAdjMulti,"textAmt").Text=amount;
						LedgerWindowRig.Call(formAdjMulti,"butUpdate_Click");
					});
				}));
				string name="\""+amount+"\" \""+date+"\": "+messages;
				if(message!="") {
					StringAssert.Contains(messages,message,name);
				}
				Assert.AreEqual(message=="" ? 20 : 35,adjustment.AdjAmt,0.001,name);
				Assert.AreEqual(message=="" ? DateTime.Today : DateTime.Today.AddDays(-1),adjustment.AdjDate,name);
			}
		}

		///<summary>One type that Transworld is not told of and one that it is, for a guarantor in collections: both questions are asked, and a No to either saves nothing.</summary>
		[TestMethod]
		public void AddMultiple_ExcludedAndNotExcluded_AsksBothQuestions() {
			if(Defs.GetPositiveAdjTypes().Count<2) {
				DefT.CreateDefinition(DefCat.AdjTypes,"Another charge","+");
			}
			DefT.CreateDefinition(DefCat.BillingTypes,"Collections"+Guid.NewGuid().ToString("N").Substring(0,6),"C");
			Cache.Refresh(InvalidType.Defs);
			List<Def> listDefs=Defs.GetPositiveAdjTypes();
			Programs.InsertIfMissing(ProgramName.Transworld,"Transworld");
			DataCore.NonQ("UPDATE program SET Enabled=1 WHERE ProgName='Transworld'");
			Cache.Refresh(InvalidType.Programs);
			foreach((string desc,string value) in new[] { ("SftpServerAddress","sftp.example.com"),("SftpUsername","u"),("SelectedServices","0"),
				(ProgramProperties.PropertyDescs.TransWorld.SyncExcludePosAdjType,listDefs[0].DefNum.ToString()) })
			{
				ProgramPropertyT.UpdateProgramProperty(ProgramName.Transworld,desc,value);
			}
			try {
				Patient patient=BPayDb.CreatePatient("MultiTsi");
				DataCore.NonQ("UPDATE patient SET BalTotal=500,BillingType="+POut.Long(Defs.GetDefsForCategory(DefCat.BillingTypes,true).First(x => x.ItemValue.ToLower()=="c").DefNum)
					+" WHERE PatNum="+POut.Long(patient.PatNum));
				TsiTransLogs.Insert(new TsiTransLog { PatNum=patient.PatNum,TransType=TsiTransType.PL,AccountBalance=500,ClientId="",RawMsgText="",TransJson="" });
				patient=Patients.GetPat(patient.PatNum);
				const string EXCLUDED="will not reduce the balance";
				const string SYNCHED="could result in a TSI charge";
				foreach((string no,int countExpected) in new[] { (EXCLUDED,0),(SYNCHED,0),("",2) }) {
					List<string> listMessages=SaveMultiple(patient,text => no!="" && text.Contains(no) ? DialogResult.Cancel : text.Contains("sent to TSI") ? DialogResult.OK : (DialogResult?)null,
						NewAdjustment(patient,5,DateTime.Today,listDefs[0].DefNum),NewAdjustment(patient,6,DateTime.Today,listDefs[1].DefNum));
					string messages="No to '"+no+"': "+string.Join("\n",listMessages);
					Assert.IsTrue(listMessages.Any(x => x.Contains(EXCLUDED)),messages);
					Assert.AreEqual(no!=EXCLUDED,listMessages.Any(x => x.Contains(SYNCHED)),messages);
					Assert.AreEqual(countExpected,GetAdjustments(patient).Count,messages);
				}
			}
			finally {
				DataCore.NonQ("UPDATE program SET Enabled=0 WHERE ProgName='Transworld'");
				Cache.Refresh(InvalidType.Programs);
			}
		}

		///<summary>Adjustment Create goes back two days, and Edit Zero is granted: 0.00 five days ago is saved, as it is for a user without Adjustment Create; 5.00 is not.</summary>
		[TestMethod]
		public void AdjustmentOfZero_OnAnotherDay_NeedsOnlyEditZero() {
			BPayDb.LogInWith(EnumPermType.AdjustmentCreate,EnumPermType.AdjustmentEditZero);
			LimitDays(EnumPermType.AdjustmentCreate,2);
			Patient patient=BPayDb.CreatePatient("ZeroDay");
			DateTime date=DateTime.Today.AddDays(-5);
			List<string> listMessages=SaveNew(patient,"0",date);
			List<Adjustment> listAdjustments=GetAdjustments(patient);
			Assert.AreEqual(1,listAdjustments.Count,string.Join("\n",listMessages));
			Assert.AreEqual(date,listAdjustments[0].AdjDate);
			Assert.IsTrue(SaveNew(patient,"5",date).Any(x => x.Contains("Not authorized")));
			SetLockDate(DateTime.Today.AddDays(-3));
			Assert.IsTrue(SaveNew(patient,"0",date).Any(x => x.Contains("Locked by Administrator")));
			Assert.AreEqual(1,GetAdjustments(patient).Count,"The global lock holds for zero too.");
		}

		///<summary>Zeros in locked time are refused, as in Edit Adjustment. Beyond the user's own days they go through, as before.</summary>
		[TestMethod]
		public void AddMultiple_ZerosInLockedTime_AreRefused() {
			BPayDb.LogInWith(EnumPermType.AdjustmentCreate,EnumPermType.AdjustmentEditZero);
			LimitDays(EnumPermType.AdjustmentCreate,2);
			Patient patient=BPayDb.CreatePatient("MultiZero");
			long adjType=Defs.GetPositiveAdjTypes()[0].DefNum;
			SaveMultiple(patient,null,NewAdjustment(patient,0,DateTime.Today.AddDays(-5),adjType));
			Assert.AreEqual(1,GetAdjustments(patient).Count,"Beyond the user's days.");
			SetLockDate(DateTime.Today.AddDays(-3));
			List<string> listMessages=SaveMultiple(patient,null,NewAdjustment(patient,0,DateTime.Today,adjType),NewAdjustment(patient,0,DateTime.Today.AddDays(-5),adjType));
			Assert.AreEqual(1,GetAdjustments(patient).Count,string.Join("\n",listMessages));
			Assert.IsTrue(listMessages.Any(x => x.Contains("Locked by Administrator before")),string.Join("\n",listMessages));
		}

		///<summary>A group that has a row for every type and one for this type counts as one group: a user of it alone is denied the type, and a user who is also in a group that allows it is not.</summary>
		[TestMethod]
		public void AdjustmentTypeDenied_CountsGroups_NotRows() {
			Def defAdjType=Defs.GetPositiveAdjTypes()[0];
			foreach(long fKey in new[] { 0,defAdjType.DefNum }) {
				DataCore.NonQ("INSERT INTO grouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey) SELECT '0001-01-01',0,UserGroupNum,"+POut.Int((int)EnumPermType.AdjustmentTypeDeny)+","
					+POut.Long(fKey)+" FROM usergroupattach WHERE UserNum="+POut.Long(Security.CurUser.UserNum));
			}
			GroupPermissions.RefreshCache();
			bool isAllowedInOneGroup=GroupPermissions.HasPermissionForAdjType(defAdjType);
			long userGroupNum=UserGroupT.CreateUserGroup("B-PAY allows "+Guid.NewGuid().ToString("N").Substring(0,8));
			DataCore.NonQ("INSERT INTO usergroupattach (UserNum,UserGroupNum) VALUES ("+POut.Long(Security.CurUser.UserNum)+","+POut.Long(userGroupNum)+")");
			Cache.Refresh(InvalidType.Security);
			bool isAllowedInTwoGroups=GroupPermissions.HasPermissionForAdjType(defAdjType);
			Assert.AreEqual("One group, which denies it twice: False. Another that allows it: True.","One group, which denies it twice: "+isAllowedInOneGroup+". Another that allows it: "+isAllowedInTwoGroups+".");
		}
	}
}
