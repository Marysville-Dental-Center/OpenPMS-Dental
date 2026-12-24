// ANS-TIME (docs/port-notes/ANS-TIME.md; owner, 2026-12-23): every change of a time card is in the Audit Trail, the pay period's note needs the right to
// change the card, and reconciles, the chart of accounts and the accounting setup need Accounting Edit. With the windows themselves, off the screen, on the
// scratch database (Fb2Db). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using static FB2Tests.TimeCardAndAccountingWindowBugsTests;

namespace FB2Tests {
	[TestClass]
	public class TimeCardAndAccountingRightsTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const string NOT_AUTHORIZED="Not authorized.\r\nA user with the SecurityAdmin permission must grant you access for:\r\n";
		private static readonly DateTime _date=new DateTime(2026,3,4);

		#region Helpers
		private static long LastLog() {
			return long.Parse(Fb2Db.Scalar("SELECT COALESCE(MAX(SecurityLogNum),0) FROM securitylog")!);
		}

		///<summary>The Audit Trail's lines after that one, each with its permission.</summary>
		private static string LogsAfter(long securityLogNum) {
			Fb2Db.Execute("SET SESSION group_concat_max_len=100000");
			string? count=Fb2Db.Scalar("SELECT COUNT(*) FROM securitylog WHERE SecurityLogNum>"+securityLogNum);
			List<string> listLogs=new List<string>();
			for(int i=0;i<int.Parse(count!);i++) {
				string row=" FROM securitylog WHERE SecurityLogNum>"+securityLogNum+" ORDER BY SecurityLogNum LIMIT "+i+",1";
				listLogs.Add((EnumPermType)int.Parse(Fb2Db.Scalar("SELECT PermType"+row)!)+": "+Fb2Db.Scalar("SELECT LogText"+row));
			}
			return string.Join("\n",listLogs);
		}

		private static void Invoke(object window,string method) {
			MethodInfo methodInfo=window.GetType().GetMethod(method,FLAGS)!;
			methodInfo.Invoke(window,methodInfo.GetParameters().Length==0 ? null : new object?[] { null,EventArgs.Empty });
			Settle();
		}

		private static void LogIn(long employeeNum,params EnumPermType[] arrayPermTypes) {
			Userod userod=Fb2Db.LogInWith(arrayPermTypes);
			userod.EmployeeNum=employeeNum;
		}

		private static void SetPref(PrefName prefName,bool value) {
			Prefs.UpdateBool(prefName,value);
			Prefs.RefreshCache();
		}
		#endregion Helpers

		#region 1: every change of a time card is logged
		[TestMethod]
		[Timeout(180000)]
		public void AChangedClockEvent_IsLogged_OldAndNew() {
			List<string> listMessages=Run(new[] { EnumPermType.TimecardsEditAll,EnumPermType.TimecardDeleteEntry },() => {
				Employee employee=NewEmployee("Ida");
				ClockEvent clockEvent=NewEvent(employee,_date.AddHours(8),_date.AddHours(17));
				long securityLogNum=LastLog();
				FormClockEventEdit formClockEventEdit=new FormClockEventEdit(clockEvent);
				Show(formClockEventEdit);
				Find(formClockEventEdit,"textTimeDisplayed1").Text="3/4/2026 7:30:00 AM";
				Find(formClockEventEdit,"textOTimeHours").Text="1:15";
				Find(formClockEventEdit,"textNote").Text="Synthetic reason";
				Press(formClockEventEdit,"butSave");
				string reference="employee #"+employee.EmployeeNum+" (ClockEventNum: "+clockEvent.ClockEventNum+")";
				Assert.AreEqual("TimecardsEditAll: Clock event edited for "+reference+". Clock-in: 3/4/2026 8:00:00 AM -> 3/4/2026 7:30:00 AM. Overtime: none -> 1:15. "
					+"Note changed.",LogsAfter(securityLogNum));
				//Saved again as it is: no change, no line.
				securityLogNum=LastLog();
				formClockEventEdit=new FormClockEventEdit(ClockEvents.GetOne(clockEvent.ClockEventNum));
				Show(formClockEventEdit);
				Press(formClockEventEdit,"butSave");
				Assert.AreEqual("",LogsAfter(securityLogNum));
				formClockEventEdit=new FormClockEventEdit(ClockEvents.GetOne(clockEvent.ClockEventNum));
				Show(formClockEventEdit);
				Press(formClockEventEdit,"butDelete");
				string log=LogsAfter(securityLogNum);
				StringAssert.StartsWith(log,"TimecardDeleteEntry: Original entry: ");
				StringAssert.EndsWith(log,"Clock event deleted for "+reference+". Clock-in: 3/4/2026 7:30:00 AM. Clock-out: 3/4/2026 5:00:00 PM. Status: Home. Overtime: 1:15.");
			});
			CollectionAssert.AreEqual(new[] { "Delete this clock event?" },listMessages);
		}

		///<summary>The window writes the whole row: a clock-out made while it was open is overwritten, and the line says so.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AClockOutMadeMeanwhile_AndOverwritten_IsInTheLine() {
			Run(new[] { EnumPermType.TimecardsEditAll },() => {
				ClockEvent clockEvent=NewEvent(NewEmployee("Ida"),_date.AddHours(8),DateTime.MinValue);
				long securityLogNum=LastLog();
				FormClockEventEdit formClockEventEdit=new FormClockEventEdit(clockEvent);
				Show(formClockEventEdit);
				Fb2Db.Execute("UPDATE clockevent SET TimeDisplayed2='2026-03-04 17:00:00'");
				Press(formClockEventEdit,"butSave");
				StringAssert.EndsWith(LogsAfter(securityLogNum),"Clock-in: 3/4/2026 8:00:00 AM. Clock-out: 3/4/2026 5:00:00 PM -> none.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ATimeAdjustment_IsLogged_WithItsHours() {
			Run(new[] { EnumPermType.TimecardsEditAll,EnumPermType.ProtectedLeaveAdjustmentEdit },() => {
				Employee employee=NewEmployee("Jo");
				long securityLogNum=LastLog();
				FormTimeAdjustEdit formTimeAdjustEdit=new FormTimeAdjustEdit(new TimeAdjust { EmployeeNum=employee.EmployeeNum,TimeEntry=_date.AddHours(12) }) { IsNew=true };
				Show(formTimeAdjustEdit);
				Find(formTimeAdjustEdit,"textHours").Text="2:30";
				Press(formTimeAdjustEdit,"butSave");
				string reference="employee #"+employee.EmployeeNum+" (TimeAdjustNum: "+Scalar("SELECT TimeAdjustNum FROM timeadjust")+"). ";
				Assert.AreEqual("TimeAdjustEdit: Time Card Adjustment created for "+reference+"Date: 3/4/2026 12:00:00 PM. Regular hours: 2:30.",LogsAfter(securityLogNum));
				//Edited, then not changed, then made protected leave, then deleted.
				TimeAdjust Stored() => TimeAdjusts.Refresh(employee.EmployeeNum,_date,_date).Single();
				string Edit(string control,string text,string press="butSave") {
					securityLogNum=LastLog();
					FormTimeAdjustEdit formTimeAdjustEditNext=new FormTimeAdjustEdit(Stored());
					Show(formTimeAdjustEditNext);
					if(control=="checkUnpaidProtectedLeave") {
						Control check=Find(formTimeAdjustEditNext,control);
						check.GetType().GetProperty("Checked")!.SetValue(check,true);
					}
					else if(control!="") {
						Find(formTimeAdjustEditNext,control).Text=text;
					}
					Press(formTimeAdjustEditNext,press);
					return LogsAfter(securityLogNum);
				}
				Assert.AreEqual("TimeAdjustEdit: Time Card Adjustment edited for "+reference+"Date: 3/4/2026 12:00:00 PM. Regular hours: 2:30 -> 1:00.",Edit("textHours","1"));
				Assert.AreEqual("",Edit("",""),"Nothing changed.");
				Assert.AreEqual("TimeAdjustEdit: Time Card Adjustment edited for "+reference+"Date: 3/4/2026 12:00:00 PM. Note changed.",Edit("textNote","Private"));
				Assert.AreEqual("ProtectedLeaveAdjustmentEdit: Protected Leave Time Card Adjustment edited for "+reference
					+"Date: 3/4/2026 12:00:00 PM. Protected leave: no -> yes.",Edit("checkUnpaidProtectedLeave",""));
				Assert.AreEqual("ProtectedLeaveAdjustmentEdit: Protected Leave Time Card Adjustment deleted for "+reference
					+"Date: 3/4/2026 12:00:00 PM. Regular hours: 1:00. Protected leave: yes.",Edit("","","butDelete"));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ClearManual_LeavesOneLine_WithWhatItCleared() {
			Run(new[] { EnumPermType.TimecardsEditAll },() => {
				Employee employee=NewEmployee("Kay");
				NewEvent(employee,_date.AddHours(8),_date.AddHours(17));
				long[] arrayNums=new long[2];
				for(int i=0;i<2;i++) {
					ClockEvent clockEvent=NewEvent(employee,_date.AddDays(i+1).AddHours(8),_date.AddDays(i+1).AddHours(17));
					clockEvent.OTimeHours=i==0 ? TimeSpan.FromHours(2) : TimeSpan.FromHours(-1);
					clockEvent.Rate2Hours=i==0 ? new TimeSpan(1,30,0) : TimeSpan.FromHours(-1);
					clockEvent.AdjustIsOverridden=i==1;
					clockEvent.Adjust=i==1 ? TimeSpan.FromMinutes(-20) : TimeSpan.Zero;
					ClockEvents.Update(clockEvent);
					arrayNums[i]=clockEvent.ClockEventNum;
				}
				long securityLogNum=LastLog();
				TimeCardRules.ClearManual(employee.EmployeeNum,_date,_date.AddDays(6));
				Assert.AreEqual("TimeAdjustEdit: Hours entered by hand were cleared for employee #"+employee.EmployeeNum+", 3/4/2026 to 3/10/2026. "
					+"3/5/2026 8:00:00 AM (ClockEventNum: "+arrayNums[0]+"): Overtime 2:00, Rate 2 1:30. "
					+"3/6/2026 8:00:00 AM (ClockEventNum: "+arrayNums[1]+"): Adjustment -0:20.",LogsAfter(securityLogNum));
				Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM clockevent WHERE OTimeHours!='-01:00:00' OR Rate2Hours!='-01:00:00' OR AdjustIsOverridden=1 OR Adjust!='00:00:00'"));
				securityLogNum=LastLog();
				TimeCardRules.ClearManual(employee.EmployeeNum,_date,_date.AddDays(6));
				Assert.AreEqual("",LogsAfter(securityLogNum),"Nothing left to clear.");
			});
		}
		#endregion

		#region 3: the pay period's note
		///<summary>Opens the time card on the period of today, or the one before, types a note, saves. Returns the messages, the stored note and the lines.</summary>
		private static (bool IsReadOnly,string Note,string Logs) TypeNote(Employee employee,int idxPayPeriod) {
			long securityLogNum=LastLog();
			FormTimeCard formTimeCard=new FormTimeCard(new List<Employee> { employee }) { EmployeeCur=employee,IdxPayPeriodSelected=idxPayPeriod };
			Show(formTimeCard);
			TextBox textNote=(TextBox)Find(formTimeCard,"textNote");
			bool isReadOnly=textNote.ReadOnly;
			textNote.Text+="Private note";
			Press(formTimeCard,"butSave");
			formTimeCard.Close();
			return (isReadOnly,Scalar("SELECT COALESCE(GROUP_CONCAT(Note),'') FROM timeadjust"),LogsAfter(securityLogNum));
		}

		[TestMethod]
		[Timeout(180000)]
		public void ThePayPeriodsNote_NeedsTheRightToChangeTheCard() {
			List<string> listMessages=Run(new[] { EnumPermType.TimecardsEditAll },() => {
				NewPayPeriod(DateTime.Today.AddDays(-20),DateTime.Today.AddDays(-7));
				NewPayPeriod(DateTime.Today.AddDays(-6),DateTime.Today.AddDays(7));
				Employee employee=NewEmployee("Lee");
				string start="employee #"+employee.EmployeeNum+", pay period starting ";
				try {
					//Another's card.
					LogIn(0);
					Assert.AreEqual((true,"",""),TypeNote(employee,1),"Another's, without the permission.");
					LogIn(0,EnumPermType.TimecardsEditAll);
					Assert.AreEqual((false,"Private note","TimeAdjustEdit: Pay period note added for "+start+DateTime.Today.AddDays(-6).ToShortDateString()+"."),TypeNote(employee,1));
					Fb2Db.Execute("DELETE FROM timeadjust");
					//One's own.
					LogIn(employee.EmployeeNum);
					Assert.AreEqual((false,"Private note","TimeAdjustEdit: Pay period note added for "+start+DateTime.Today.AddDays(-20).ToShortDateString()+"."),TypeNote(employee,0));
					Assert.AreEqual((false,"Private notePrivate note","TimeAdjustEdit: Pay period note changed for "+start+DateTime.Today.AddDays(-20).ToShortDateString()+"."),
						TypeNote(employee,0));
					Fb2Db.Execute("DELETE FROM timeadjust");
					SetPref(PrefName.TimecardSecurityEnabled,true);
					SetPref(PrefName.TimecardUsersCantEditPastPayPeriods,true);
					Assert.AreEqual((true,"",""),TypeNote(employee,0),"A past one.");
					Assert.IsFalse(TypeNote(employee,1).IsReadOnly,"The current one.");
					Fb2Db.Execute("DELETE FROM timeadjust");
					SetPref(PrefName.TimecardUsersDontEditOwnCard,true);
					Assert.AreEqual((true,"",""),TypeNote(employee,1),"Not one's own.");
				}
				finally {
					SetPref(PrefName.TimecardSecurityEnabled,false);
					SetPref(PrefName.TimecardUsersCantEditPastPayPeriods,false);
					SetPref(PrefName.TimecardUsersDontEditOwnCard,false);
				}
			});
			Assert.AreEqual(3,listMessages.Count,string.Join("|",listMessages));
			StringAssert.StartsWith(listMessages[0],NOT_AUTHORIZED);
			Assert.AreEqual("You do not have permission to modify your past pay periods.",listMessages[1]);
			Assert.AreEqual("You do not have permission to modify your time card.",listMessages[2]);
		}

		[TestMethod]
		[Timeout(180000)]
		public void ANoteNobodyChanged_WritesAndLogsNothing() {
			List<string> listMessages=Run(new[] { EnumPermType.TimecardsEditAll },() => {
				NewPayPeriod(DateTime.Today.AddDays(-6),DateTime.Today.AddDays(7));
				Employee employee=NewEmployee("Lee");
				TypeNote(employee,0);
				LogIn(0);//opening and closing another's card is still allowed with time card security off
				long securityLogNum=LastLog();
				FormTimeCard formTimeCard=new FormTimeCard(new List<Employee> { employee }) { EmployeeCur=employee,IdxPayPeriodSelected=0 };
				Show(formTimeCard);
				Press(formTimeCard,"butSave");
				Assert.AreEqual("",LogsAfter(securityLogNum));
				Assert.AreEqual("Private note",Scalar("SELECT Note FROM timeadjust"));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
		}
		#endregion

		#region 4: Accounting Edit
		private static Reconcile NewReconcile(Account account) {
			Reconcile reconcile=new Reconcile { AccountNum=account.AccountNum,DateReconcile=DateTime.Today,StartingBal=0,EndingBal=0 };
			Reconciles.Insert(reconcile);
			return reconcile;
		}

		private static string StoredReconcile(Reconcile reconcile) {
			return Fb2Db.Scalar("SELECT CONCAT(EndingBal,' ',IsLocked) FROM reconcile WHERE ReconcileNum="+reconcile.ReconcileNum)??"none";
		}

		///<summary>Owner, 2026-12-24: who locks a reconcile and who takes the lock off is in the Audit Trail, when Save stores it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void LockingAndUnlockingAReconcile_AreLogged_WhenTheyAreSaved() {
			List<string> listMessages=Run(new[] { EnumPermType.Accounting,EnumPermType.AccountingEdit },() => {
				Reconcile reconcile=NewReconcile(NewAccount("Checking (synthetic)",AccountType.Asset));
				string line=EnumPermType.AccountingEdit+": Reconcile #"+reconcile.ReconcileNum+" of "+DateTime.Today.ToShortDateString()+", account Checking (synthetic): ";
				FormReconcileEdit Open() {
					FormReconcileEdit formReconcileEdit=new FormReconcileEdit(Reconciles.GetOne(reconcile.ReconcileNum));
					Show(formReconcileEdit);
					return formReconcileEdit;
				}
				void ClickLocked(FormReconcileEdit formReconcileEdit,bool isLocked) {
					((OpenPmsDental.UI.CheckBox)Find(formReconcileEdit,"checkLocked")).Checked=isLocked;
					Invoke(formReconcileEdit,"checkLocked_Click");
				}
				long securityLogNum=LastLog();
				FormReconcileEdit formReconcileEditCur=Open();
				ClickLocked(formReconcileEditCur,true);
				formReconcileEditCur.Close();//without Save
				Press(Open(),"butSave");//without a change
				Assert.AreEqual("",LogsAfter(securityLogNum));
				formReconcileEditCur=Open();
				ClickLocked(formReconcileEditCur,true);
				Press(formReconcileEditCur,"butSave");
				Assert.AreEqual(line+"locked.",LogsAfter(securityLogNum));
				securityLogNum=LastLog();
				Press(Open(),"butSave");//locked, and stays so
				formReconcileEditCur=Open();
				ClickLocked(formReconcileEditCur,false);
				Press(formReconcileEditCur,"butSave");
				Assert.AreEqual(line+"unlocked.",LogsAfter(securityLogNum));
				//Unlocked and locked again: nothing without a change, both lines with one.
				formReconcileEditCur=Open();
				ClickLocked(formReconcileEditCur,true);
				Press(formReconcileEditCur,"butSave");
				securityLogNum=LastLog();
				formReconcileEditCur=Open();
				ClickLocked(formReconcileEditCur,false);
				ClickLocked(formReconcileEditCur,true);
				Press(formReconcileEditCur,"butSave");
				Assert.AreEqual("",LogsAfter(securityLogNum));
				formReconcileEditCur=Open();
				ClickLocked(formReconcileEditCur,false);
				Find(formReconcileEditCur,"textStart").Text="5.00";
				Find(formReconcileEditCur,"textEnd").Text="5.00";
				ClickLocked(formReconcileEditCur,true);
				Press(formReconcileEditCur,"butSave");
				Assert.AreEqual(line+"unlocked.\n"+line+"locked.",LogsAfter(securityLogNum));
				formReconcileEditCur=Open();
				ClickLocked(formReconcileEditCur,false);
				Press(formReconcileEditCur,"butSave");
				//Opened before another computer locked it: this Save takes that lock off.
				formReconcileEditCur=Open();
				Fb2Db.Execute("UPDATE reconcile SET IsLocked=1 WHERE ReconcileNum="+reconcile.ReconcileNum);
				securityLogNum=LastLog();
				Press(formReconcileEditCur,"butSave");
				Assert.AreEqual(line+"unlocked.",LogsAfter(securityLogNum));
				Assert.AreEqual("0",Scalar("SELECT MAX(PatNum) FROM securitylog WHERE SecurityLogNum>"+securityLogNum));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
		}

		///<summary>Owner, 2026-12-24: hidden until Show, which needs the permission to edit suppliers; each look is in the Audit Trail. The list never shows it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASuppliersPassword_IsHiddenUntilShow_AndEachLookIsLogged() {
			List<string> listMessages=Run(new[] { EnumPermType.SupplierEdit },() => {
				Supplier supplier=new Supplier { Name="Example Dental Supply",UserName="front",Password="synthetic-secret",Phone="",CustomerId="",Website="",Note="" };
				Suppliers.Insert(supplier);
				string line=EnumPermType.SupplierEdit+": Supplier #"+supplier.SupplierNum+": website password shown.";
				FormSuppliers formSuppliers=new FormSuppliers();
				Show(formSuppliers);
				OpenPmsDental.UI.GridOD gridMain=(OpenPmsDental.UI.GridOD)Find(formSuppliers,"gridMain");
				Assert.IsTrue(gridMain.ListGridRows.Count>0);
				Assert.IsFalse(gridMain.ListGridRows.SelectMany(x => x.Cells).Any(x => x.Text.Contains("synthetic-secret")));
				Assert.IsFalse(Enumerable.Range(0,gridMain.Columns.Count).Any(x => gridMain.Columns[x].Heading=="Password"));
				FormSupplierEdit formSupplierEdit=new FormSupplierEdit { SupplierCur=Suppliers.GetOne(supplier.SupplierNum) };
				Show(formSupplierEdit);
				System.Windows.Forms.TextBox textPassword=(System.Windows.Forms.TextBox)Find(formSupplierEdit,"textPassword");
				long securityLogNum=LastLog();
				Assert.IsTrue(textPassword.UseSystemPasswordChar,"Windows copies nothing out of such a box.");
				LogIn(0);
				Press(formSupplierEdit,"butShowPassword");//without the permission
				Assert.IsTrue(textPassword.UseSystemPasswordChar);
				LogIn(0,EnumPermType.SupplierEdit);
				Assert.AreEqual("",LogsAfter(securityLogNum));
				Press(formSupplierEdit,"butShowPassword");
				Assert.AreEqual("False Hide synthetic-secret",textPassword.UseSystemPasswordChar+" "+Find(formSupplierEdit,"butShowPassword").Text+" "+textPassword.Text);
				Press(formSupplierEdit,"butShowPassword");
				Assert.AreEqual("True Show",textPassword.UseSystemPasswordChar+" "+Find(formSupplierEdit,"butShowPassword").Text);
				Assert.AreEqual(line,LogsAfter(securityLogNum));
				Press(formSupplierEdit,"butShowPassword");
				Assert.AreEqual(line+"\n"+line,LogsAfter(securityLogNum),"Each look.");
				Press(formSupplierEdit,"butSave");
				Assert.AreEqual("synthetic-secret",Scalar("SELECT Password FROM supplier WHERE SupplierNum="+supplier.SupplierNum));
				//A new one: only what was typed just now.
				securityLogNum=LastLog();
				formSupplierEdit=new FormSupplierEdit { SupplierCur=new Supplier { IsNew=true } };
				Show(formSupplierEdit);
				Find(formSupplierEdit,"textPassword").Text="synthetic-new";
				Press(formSupplierEdit,"butShowPassword");
				Assert.AreEqual("",LogsAfter(securityLogNum));
			});
			CollectionAssert.AreEqual(new[] { NOT_AUTHORIZED+GroupPermissions.GetDesc(EnumPermType.SupplierEdit) },listMessages);
		}

		///<summary>With a lock date and the permission limited to new transactions: neither matters for a reconcile.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AReconcile_NeedsAccountingEdit() {
			string notAuthorized=NOT_AUTHORIZED+GroupPermissions.GetDesc(EnumPermType.AccountingEdit);
			List<string> listMessages=Run(new[] { EnumPermType.Accounting },() => {
				Prefs.UpdateString(PrefName.AccountingLockDate,POut.Date(DateTime.Today,false));
				Prefs.RefreshCache();
				try {
					Account account=NewAccount("Checking (synthetic)",AccountType.Asset);
					Reconcile reconcile=NewReconcile(account);
					FormReconciles formReconciles=new FormReconciles(account.AccountNum);
					Show(formReconciles);
					Press(formReconciles,"butAdd");
					Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM reconcile WHERE AccountNum="+account.AccountNum));
					FormReconcileEdit formReconcileEdit=new FormReconcileEdit(reconcile);
					Show(formReconcileEdit);//says so
					foreach(string name in new[] { "textDate","textStart","textEnd","checkLocked","butDelete","butSave" }) {
						Assert.IsFalse(Find(formReconcileEdit,name).Enabled,name);
					}
					Assert.IsTrue(Find(formReconcileEdit,"butPrint").Enabled);
					//Opened with the permission, saved, locked and deleted without it.
					LogIn(0,EnumPermType.Accounting,EnumPermType.AccountingEdit);
					formReconcileEdit=new FormReconcileEdit(reconcile);
					Show(formReconcileEdit);
					Assert.IsTrue(Find(formReconcileEdit,"textEnd").Enabled);
					Find(formReconcileEdit,"textEnd").Text="12.00";
					LogIn(0,EnumPermType.Accounting);
					Press(formReconcileEdit,"butSave");
					Press(formReconcileEdit,"butDelete");
					OpenPmsDental.UI.CheckBox checkLocked=(OpenPmsDental.UI.CheckBox)Find(formReconcileEdit,"checkLocked");
					checkLocked.Checked=true;
					Invoke(formReconcileEdit,"checkLocked_Click");
					Assert.IsFalse(checkLocked.Checked);
					Assert.AreEqual("0 0",StoredReconcile(reconcile));
					//With it.
					LogIn(0,EnumPermType.Accounting,EnumPermType.AccountingEdit);
					Press(formReconcileEdit,"butSave");
					Assert.AreEqual("12 0",StoredReconcile(reconcile));
					formReconcileEdit=new FormReconcileEdit(reconcile);
					Show(formReconcileEdit);
					Press(formReconcileEdit,"butDelete");
					Assert.AreEqual("none",StoredReconcile(reconcile));
				}
				finally {
					Prefs.UpdateString(PrefName.AccountingLockDate,"");
					Prefs.RefreshCache();
				}
			});
			CollectionAssert.AreEqual(Enumerable.Repeat(notAuthorized,5).ToList(),listMessages,string.Join("|",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheChartOfAccounts_AndTheSetup_NeedAccountingEdit() {
			string notAuthorized=NOT_AUTHORIZED+GroupPermissions.GetDesc(EnumPermType.AccountingEdit);
			List<string> listMessages=Run(new[] { EnumPermType.Accounting },() => {
				FormAccounting formAccounting=new FormAccounting();
				foreach(string method in new[] { "Add_Click","Edit_Click","menuItemOpenDental_Click","menuItemQuickBooks_Click","menuItemQuickBooksOnline_Click" }) {
					Invoke(formAccounting,method);
				}
			});
			CollectionAssert.AreEqual(Enumerable.Repeat(notAuthorized,5).ToList(),listMessages,string.Join("|",listMessages));
			listMessages=Run(new[] { EnumPermType.Accounting,EnumPermType.AccountingEdit },() => {
				FormAccounting formAccounting=new FormAccounting();
				Invoke(formAccounting,"menuItemOpenDental_Click");
				Invoke(formAccounting,"menuItemQuickBooks_Click");
			});
			Assert.AreEqual(2,listMessages.Count);
			Assert.IsTrue(listMessages.All(x => x.StartsWith("[")),"The windows open.\n"+string.Join("|",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void AnAccount_AndTheSetup_AreAskedAgainAtTheSave() {
			string notAuthorized=NOT_AUTHORIZED+GroupPermissions.GetDesc(EnumPermType.AccountingEdit);
			List<string> listMessages=Run(new[] { EnumPermType.Accounting },() => {
				Account account=NewAccount("Savings (synthetic)",AccountType.Asset);
				string Stored() => Scalar("SELECT COALESCE(GROUP_CONCAT(BankNumber),'gone') FROM account WHERE AccountNum="+account.AccountNum);
				FrmAccountEdit frmAccountEdit=new FrmAccountEdit(account);
				frmAccountEdit.Show();
				Settle();
				object textBankNumber=typeof(FrmAccountEdit).GetField("textBankNumber",FLAGS)!.GetValue(frmAccountEdit)!;
				textBankNumber.GetType().GetProperty("Text")!.SetValue(textBankNumber,"0001");
				Invoke(frmAccountEdit,"butSave_Click");
				Invoke(frmAccountEdit,"butDelete_Click");
				Assert.AreEqual("",Stored());
				LogIn(0,EnumPermType.Accounting,EnumPermType.AccountingEdit);
				Invoke(frmAccountEdit,"butSave_Click");
				Assert.AreEqual("0001",Stored());
				LogIn(0,EnumPermType.Accounting);
				FormAccountingSetup formAccountingSetup=new FormAccountingSetup();
				Show(formAccountingSetup);
				typeof(FormAccountingSetup).GetField("_selectedDepAccountNum",FLAGS)!.SetValue(formAccountingSetup,account.AccountNum);
				Press(formAccountingSetup,"butOK");
				Assert.AreNotEqual(account.AccountNum.ToString(),Scalar("SELECT ValueString FROM preference WHERE PrefName='AccountingIncomeAccount'"));
				LogIn(0,EnumPermType.Accounting,EnumPermType.AccountingEdit);
				Press(formAccountingSetup,"butOK");
				Assert.AreEqual(account.AccountNum.ToString(),Scalar("SELECT ValueString FROM preference WHERE PrefName='AccountingIncomeAccount'"));
				Prefs.UpdateLong(PrefName.AccountingIncomeAccount,0);
				Prefs.RefreshCache();
			});
			CollectionAssert.AreEqual(Enumerable.Repeat(notAuthorized,3).ToList(),listMessages,string.Join("|",listMessages));
		}

		///<summary>An invoice is stored when it is attached or detached, not at Save: a transaction in the locked time keeps its own.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnInvoice_OfATransactionInTheLockedTime_IsNotDetached() {
			List<string> listMessages=Run(new[] { EnumPermType.AccountingEdit },() => {
				Account account=NewAccount("Checking (synthetic)",AccountType.Asset);
				Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
				transaction.TransactionInvoiceNum=TransactionInvoices.Insert(new TransactionInvoice { FileName="synthetic.pdf",FilePath="synthetic.pdf",InvoiceData="" });
				Transactions.Insert(transaction);
				foreach((double Debit,double Credit) entry in new[] { (60d,0d),(0d,60d) }) {
					JournalEntries.Insert(new JournalEntry { TransactionNum=transaction.TransactionNum,AccountNum=account.AccountNum,DebitAmt=entry.Debit,CreditAmt=entry.Credit,
						DateDisplayed=DateTime.Today.AddDays(-40),Memo="",Splits="",CheckNumber="" });
				}
				string Stored() => Scalar("SELECT COUNT(*) FROM transactioninvoice WHERE TransactionInvoiceNum="+transaction.TransactionInvoiceNum);
				Prefs.UpdateString(PrefName.AccountingLockDate,POut.Date(DateTime.Today.AddDays(-30),false));
				Prefs.RefreshCache();
				FormTransactionEdit formTransactionEdit=new FormTransactionEdit(Transactions.GetTrans(transaction.TransactionNum),account.AccountNum);
				Show(formTransactionEdit);//says "Locked by Administrator." itself
				Press(formTransactionEdit,"butAttachInvoice");
				Assert.AreEqual("1",Stored());
				Prefs.UpdateString(PrefName.AccountingLockDate,"");
				Prefs.RefreshCache();
				Press(formTransactionEdit,"butAttachInvoice");
				Assert.AreEqual("0",Stored());
			});
			CollectionAssert.AreEqual(new[] { "Locked by Administrator.","Locked by Administrator.","Detach invoice file?" },listMessages,string.Join("|",listMessages));
		}
		#endregion
	}
}
