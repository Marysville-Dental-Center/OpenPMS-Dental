// FB-2d-2 (docs/specs/fb2d-windows-beside-the-program.md, sections 3, 5, 7 and 8): Commlog, Insurance Plan and Edit Patient beside the program.
// Without a database: the callers read from the source (the module callers open the windows beside the program; adding a patient or a plan,
// and every caller inside another blocking window, still block), the unsaved-edit watch, and a new record's own window number. On the scratch
// database (Fb2Db): Insurance Plan's save-time check of a plan changed elsewhere, and each window opened beside the program, invisibly (its own
// Load runs): its title names the patient, nothing is unsaved until the user edits, then the question's Yes saves it and No closes it. Synthetic
// data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class FB2d2WiringTests {
		private static string ReadSource(params string[] arrayParts) {
			return File.ReadAllText(Fb2Db.FindRepoFile(Path.Combine(arrayParts)));
		}

		///<summary>The body of the method that starts with signature, up to the next method at the same indent.</summary>
		private static string GetMethod(string source,string signature) {
			int start=source.IndexOf(signature,StringComparison.Ordinal);
			Assert.IsTrue(start>=0,signature);
			int end=source.IndexOf("\n\t\tprivate ",start+signature.Length,StringComparison.Ordinal);
			int endPublic=source.IndexOf("\n\t\tpublic ",start+signature.Length,StringComparison.Ordinal);
			if(end<0 || (endPublic>=0 && endPublic<end)) {
				end=endPublic;
			}
			return end<0 ? source.Substring(start) : source.Substring(start,end-start);
		}

		[TestMethod]
		public void Family_PatientAndPlan_BesideTheProgram_NewOnesStillBlock() {
			string source=ReadSource("OpenPmsDental","Main Modules","ControlFamily.cs");
			StringAssert.Contains(GetMethod(source,"private void gridPat_CellDoubleClick("),"ShowPatientEditBeside();");
			StringAssert.Contains(GetMethod(source,"private void gridFamily_CellDoubleClick("),"ShowPatientEditBeside();");
			StringAssert.Contains(GetMethod(source,"private void ShowPatientEditBeside()"),"BesideProgramWindows.ShowPatientEdit(");
			StringAssert.Contains(GetMethod(source,"private void gridIns_CellDoubleClick("),"BesideProgramWindows.ShowInsPlan(");
			//Adding a family member, a plan or coverage for the family uses the result to go on: still blocking.
			Assert.AreEqual(1,Count(source,"BesideProgramWindows.ShowPatientEdit("));
			Assert.AreEqual(1,Count(source,"BesideProgramWindows.ShowInsPlan("));
			Assert.AreEqual(4,Count(source,"formInsPlan.ShowDialog()"),"the double-click without the registry, a converted pending plan, a new plan, coverage for the family");
			Assert.AreEqual(2,Count(source,"formPatientEdit.ShowDialog()"),"Edit Patient without the registry, a new family member");
		}

		[TestMethod]
		public void AccountAndChart_CommlogAndPatient_BesideTheProgram() {
			string account=ReadSource("OpenPmsDental","Main Modules","ControlAccount.cs");
			StringAssert.Contains(GetMethod(account,"private void gridComm_CellDoubleClick("),"BesideProgramWindows.ShowCommlog(");
			StringAssert.Contains(GetMethod(account,"private void gridPatInfo_CellDoubleClick("),"BesideProgramWindows.ShowPatientEdit(");
			string chart=ReadSource("OpenPmsDental","Main Modules","ControlChart.cs");
			StringAssert.Contains(GetMethod(chart,"private void gridPtInfo_CellDoubleClick("),"BesideProgramWindows.ShowPatientEdit(");
			StringAssert.Contains(GetMethod(chart,"private void Tool_Commlog_Click()"),"BesideProgramWindows.ShowCommlog(");
			Assert.AreEqual(2,Count(chart,"BesideProgramWindows.ShowCommlog("),"a commlog's row in Progress Notes, the eCW Commlog button");
		}

		[TestMethod]
		public void MainToolbar_NewCommlog_BesideTheProgram() {
			string source=ReadSource("OpenPmsDental","Main Modules","FormOpenDental.cs");
			StringAssert.Contains(GetMethod(source,"private void toolButCommlog_Click()"),"BesideProgramWindows.ShowCommlog(_patientWindows,GetNewCommlog()");
			StringAssert.Contains(ReadSource("OpenPmsDental","Main Modules","FormOpenDentalPatientWindows.cs"),"controlFamily.PatientWindowsOpen=_patientWindows;");
		}

		[TestMethod]
		public void CallersInsideBlockingWindows_StillBlock() {
			//Edit Appointment and the Recall List open a commlog from inside themselves and use it; automation waits for it.
			StringAssert.Contains(ReadSource("OpenPmsDental","Forms","FormApptEdit.cs"),"frmCommItem.ShowDialog()");
			StringAssert.Contains(ReadSource("OpenPmsDental","Forms","FormRecallList.cs"),"frmCommItem.ShowDialog()");
			StringAssert.Contains(ReadSource("OpenPmsDental","Logic","AutomationL.cs"),"frmCommItem.ShowDialog()");
			StringAssert.Contains(ReadSource("OpenPmsDental","Forms","FormInsPlans.cs"),"ShowDialog()");
		}

		[TestMethod]
		public void InsPlan_SaveChecksThePlanStamp() {
			string source=ReadSource("OpenPmsDental","Forms","FormInsPlan.cs");
			string save=GetMethod(source,"private void butSave_Click(");
			int indexCheck=save.IndexOf("BesideProgram_IsPlanUnchangedElsewhere()",StringComparison.Ordinal);
			Assert.IsTrue(indexCheck>0,"the check is in Save");
			//BUGS-INSURANCE: the plan is written by InsPlanEditSave, which Save calls; once written, its own new stamp is kept.
			Assert.IsTrue(indexCheck<save.IndexOf("insPlanEditSave.Save()",StringComparison.Ordinal),"before anything is written");
			Assert.AreEqual(3,Count(source,"BesideProgram_KeepPlanStamp("),"at Load, when a plan is picked from the list and after the plan is saved");
		}

		private static int Count(string source,string text) {
			int count=0;
			int index=source.IndexOf(text,StringComparison.Ordinal);
			while(index>=0) {
				count++;
				index=source.IndexOf(text,index+text.Length,StringComparison.Ordinal);
			}
			return count;
		}
	}

	[TestClass]
	public class UnsavedEditWatchTests {
		[TestMethod]
		public void Watch_NotesEditsAfterAttach_IgnoresNamedButtons() {
			StaRunner.Run(() => {
				using Form form=new Form();
				TextBox textBox=new TextBox { Name="textNote" };
				System.Windows.Forms.CheckBox checkBox=new System.Windows.Forms.CheckBox { Name="checkIsOn" };
				System.Windows.Forms.Button butSave=new System.Windows.Forms.Button { Name="butSave" };
				System.Windows.Forms.Button butBenefits=new System.Windows.Forms.Button { Name="butBenefits" };
				Panel panel=new Panel();
				panel.Controls.Add(checkBox);
				form.Controls.AddRange(new Control[] { textBox,panel,butSave,butBenefits });
				textBox.Text="filled by Load";
				UnsavedEditWatch unsavedEditWatch=UnsavedEditWatch.Attach(form,"butSave");
				Assert.IsFalse(unsavedEditWatch.IsChanged,"what Load filled is not an edit");
				Click(butSave);
				Assert.IsFalse(unsavedEditWatch.IsChanged,"an ignored button");
				checkBox.Checked=true;
				Assert.IsTrue(unsavedEditWatch.IsChanged,"a check box in a panel");
				UnsavedEditWatch unsavedEditWatch2=UnsavedEditWatch.Attach(form,"butSave");
				textBox.Text="typed";
				Assert.IsTrue(unsavedEditWatch2.IsChanged,"typing");
				UnsavedEditWatch unsavedEditWatch3=UnsavedEditWatch.Attach(form,"butSave");
				Click(butBenefits);
				Assert.IsTrue(unsavedEditWatch3.IsChanged,"a button that may change what is saved");
			});
		}

		///<summary>A click as the user makes it (PerformClick does nothing on a window never shown).</summary>
		private static void Click(Control control) {
			typeof(Control).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(control,new object[] { EventArgs.Empty });
		}

		[TestMethod]
		public void NewRecords_EachGetTheirOwnWindowNumber() {
			PatientWindows patientWindows=new PatientWindows();
			long first=patientWindows.GetRecordNumForNew();
			long second=patientWindows.GetRecordNumForNew();
			Assert.IsTrue(first<0 && second<0,"never a saved record's key");
			Assert.AreNotEqual(first,second);
		}
	}

	[TestClass]
	public class FB2d2WindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
		}

		[TestMethod]
		public void InsPlanEditCheck_RefusesOnlyAPlanChangedSinceOpening() {
			Patient patient=PatientT.CreatePatientWithInsurance(lName:"Sampleton",fName:"Plan"+Suffix());
			PatPlan patPlan=PatPlans.Refresh(patient.PatNum)[0];
			long planNum=InsSubs.GetOne(patPlan.InsSubNum).PlanNum;
			DateTime? dateTStampAtOpen=InsPlanEditCheck.GetStampNow(planNum);
			Assert.IsNotNull(dateTStampAtOpen);
			Assert.IsNull(InsPlanEditCheck.GetRefusal(planNum,dateTStampAtOpen,x => x),"unchanged");
			Assert.IsNull(InsPlanEditCheck.GetRefusal(planNum,null,x => x),"no stamp kept (a new plan)");
			//Another window or computer saves the plan (the stamp moves; set here, as two saves can fall in the same second).
			Fb2Db.Execute("UPDATE insplan SET GroupName='Changed elsewhere',SecDateTEdit=SecDateTEdit+INTERVAL 5 SECOND WHERE PlanNum="+planNum);
			Assert.AreEqual(InsPlanEditCheck.TEXT_CHANGED,InsPlanEditCheck.GetRefusal(planNum,dateTStampAtOpen,x => x));
			Assert.IsNull(InsPlanEditCheck.GetRefusal(planNum,InsPlanEditCheck.GetStampNow(planNum),x => x),"opened again: saves");
			Fb2Db.Execute("DELETE FROM insplan WHERE PlanNum="+planNum);
			Assert.IsNull(InsPlanEditCheck.GetRefusal(planNum,dateTStampAtOpen,x => x),"removed: the window's own check says so");
		}

		[TestMethod]
		[Timeout(180000)]
		public void Commlog_BesideTheProgram_NewOnesEachTheirOwn_YesSaves_NoDiscards() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Comm"+Suffix());
			StaRunner.Run(() => {
				Fb2Db.Connect();
				Fb2Db.LogInWith(EnumPermType.CommlogCreate,EnumPermType.CommlogEdit);
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=true;
				PatientWindows patientWindows=new PatientWindows();
				List<bool> listClosedSaved=new List<bool>();
				try {
					BesideProgramWindows.ShowCommlog(patientWindows,NewCommlog(patient),isSaved => listClosedSaved.Add(isSaved));
					BesideProgramWindows.ShowCommlog(patientWindows,NewCommlog(patient),isSaved => listClosedSaved.Add(isSaved));
					Settle();
					List<IPatientWindow> listWindows=patientWindows.GetOpen();
					Assert.AreEqual(2,listWindows.Count,"two new commlogs, two windows");
					Assert.AreNotEqual(listWindows[0].RecordNum,listWindows[1].RecordNum);
					Assert.IsTrue(listWindows.All(x => x.WindowKind==BesideProgramWindows.KIND_COMMLOG && x.PatNum==patient.PatNum));
					FrmCommItem frmCommItem=GetFrm(listWindows[0]);
					Form formFrame=(Form)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmCommItem)!;
					StringAssert.EndsWith(formFrame.Text," - "+patient.GetNameLF());
					Assert.IsFalse(listWindows[0].HasUnsavedChanges,"nothing typed yet");
					SetNote(frmCommItem,"Called about the next visit.");
					Assert.IsTrue(listWindows[0].HasUnsavedChanges,"typed");
					//Yes: saves and closes.
					Assert.IsTrue(listWindows[0].SaveAndClose());
					Settle();
					Assert.IsTrue(listWindows[0].IsClosed);
					Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM commlog WHERE PatNum="+patient.PatNum+" AND Note='Called about the next visit.'"));
					//No: the other closes without saving.
					SetNote(GetFrm(listWindows[1]),"Not kept.");
					listWindows[1].CloseWithoutSaving();
					Settle();
					Assert.IsTrue(listWindows[1].IsClosed);
					Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM commlog WHERE PatNum="+patient.PatNum+" AND Note='Not kept.'"));
					CollectionAssert.AreEqual(new List<bool> { true,false },listClosedSaved,"the module refreshes after each");
					Assert.AreEqual(0,patientWindows.GetOpen().Count);
				}
				finally {
					patientWindows.CloseAllWithoutSaving();
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void EditPatient_BesideTheProgram_OnePerPatient_EditAsks_YesSaves() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Edit"+Suffix());
			//Its own chart number: Save refuses one another patient of the scratch database has (the test patients share theirs).
			Fb2Db.Execute("UPDATE patient SET ChartNumber='E"+patient.PatNum+"' WHERE PatNum="+patient.PatNum);
			StaRunner.Run(() => {
				Fb2Db.Connect();
				Fb2Db.LogInWith(GetGrantablePermissions());
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=true;
				FormOpenDental.PatNumCur=patient.PatNum;
				PatientWindows patientWindows=new PatientWindows();
				List<bool> listClosedSaved=new List<bool>();
				try {
					Family family=Patients.GetFamily(patient.PatNum);
					BesideProgramWindows.ShowPatientEdit(patientWindows,null,Patients.GetPat(patient.PatNum),family,patientSaved => listClosedSaved.Add(patientSaved!=null));
					BesideProgramWindows.ShowPatientEdit(patientWindows,null,Patients.GetPat(patient.PatNum),family,patientSaved => listClosedSaved.Add(patientSaved!=null));
					Settle();
					Assert.AreEqual(1,patientWindows.GetOpen().Count,"one window per patient: the second brings the first forward");
					IPatientWindow patientWindow=patientWindows.GetOpen()[0];
					Form form=GetForm(patientWindow);
					StringAssert.EndsWith(form.Text," - "+patient.GetNameLF());
					Assert.IsFalse(form.Modal);
					Assert.IsFalse(patientWindow.HasUnsavedChanges,"nothing typed yet");
					FindControl(form,"textMiddleI").Text="Q";
					Assert.IsTrue(patientWindow.HasUnsavedChanges,"typed");
					Assert.IsTrue(patientWindow.SaveAndClose(),"Yes saves");
					Settle();
					Assert.IsTrue(patientWindow.IsClosed);
					Assert.AreEqual("Q",Patients.GetPat(patient.PatNum).MiddleI);
					CollectionAssert.AreEqual(new List<bool> { true },listClosedSaved);
				}
				finally {
					patientWindows.CloseAllWithoutSaving();
					FormOpenDental.PatNumCur=0;
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void InsPlan_BesideTheProgram_EditAsks_NoCloses_OkClosesItself() {
			Patient patient=PatientT.CreatePatientWithInsurance(lName:"Sampleton",fName:"Ins"+Suffix());
			StaRunner.Run(() => {
				Fb2Db.Connect();
				Fb2Db.LogInWith(GetGrantablePermissions());
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=true;
				FormOpenDental.PatNumCur=patient.PatNum;
				PatientWindows patientWindows=new PatientWindows();
				List<bool> listClosedSaved=new List<bool>();
				try {
					PatPlan patPlan=PatPlans.Refresh(patient.PatNum)[0];
					InsSub insSub=InsSubs.GetOne(patPlan.InsSubNum);
					InsPlan insPlan=InsPlans.GetPlan(insSub.PlanNum,new List<InsPlan>());
					BesideProgramWindows.ShowInsPlan(patientWindows,null,insPlan,patPlan,insSub,patient,isSaved => listClosedSaved.Add(isSaved));
					Settle();
					IPatientWindow patientWindow=patientWindows.GetOpen().Single();
					Assert.AreEqual(BesideProgramWindows.KIND_INS_PLAN,patientWindow.WindowKind);
					Assert.AreEqual(patPlan.PatPlanNum,patientWindow.RecordNum);
					Form form=GetForm(patientWindow);
					StringAssert.EndsWith(form.Text," - "+patient.GetNameLF());
					Assert.IsFalse(patientWindow.HasUnsavedChanges,"nothing typed yet");
					FindControl(form,"textGroupName").Text="Sample Group";
					Assert.IsTrue(patientWindow.HasUnsavedChanges,"typed");
					patientWindow.CloseWithoutSaving();//No
					Settle();
					Assert.IsTrue(patientWindow.IsClosed);
					Assert.AreNotEqual("Sample Group",InsPlans.GetPlan(insSub.PlanNum,new List<InsPlan>()).GroupName,"No saves nothing");
					//The window's own Save sets DialogResult, which closes only a blocking window: beside the program it is closed for it.
					BesideProgramWindows.ShowInsPlan(patientWindows,null,InsPlans.GetPlan(insSub.PlanNum,new List<InsPlan>()),patPlan,insSub,patient,
						isSaved => listClosedSaved.Add(isSaved));
					Settle();
					IPatientWindow patientWindow2=patientWindows.GetOpen().Single();
					Form form2=GetForm(patientWindow2);
					FindControl(form2,"textGroupName").Text="Sample Group";
					typeof(FormInsPlan).GetMethod("butSave_Click",FLAGS)!.Invoke(form2,new object[] { form2,EventArgs.Empty });
					Settle();
					Assert.IsTrue(patientWindow2.IsClosed,"closed once Save set its result");
					Assert.AreEqual("Sample Group",InsPlans.GetPlan(insSub.PlanNum,new List<InsPlan>()).GroupName);
					CollectionAssert.AreEqual(new List<bool> { false,true },listClosedSaved);
				}
				finally {
					patientWindows.CloseAllWithoutSaving();
					FormOpenDental.PatNumCur=0;
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
			});
		}

		#region Helpers
		///<summary>Every permission that can be granted, so the windows open without a permission message (which would wait for a click).</summary>
		private static EnumPermType[] GetGrantablePermissions() {
			return Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => !GroupPermissions.IsReserved(x)).ToArray();
		}

		private static string Suffix() {
			return Guid.NewGuid().ToString("N").Substring(0,5);
		}

		private static Commlog NewCommlog(Patient patient) {
			return new Commlog { PatNum=patient.PatNum,CommDateTime=DateTime.Now,CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC),
				Mode_=CommItemMode.Phone,SentOrReceived=CommSentOrReceived.Received,UserNum=Security.CurUser.UserNum,IsNew=true };
		}

		private static void Settle() {
			for(int i=0;i<10;i++) {
				Application.DoEvents();
				FrmODBase.DoEvents();
				Application.RaiseIdle(EventArgs.Empty);//the program's message loop raises it when idle; a test has no loop
			}
		}

		private static FrmCommItem GetFrm(IPatientWindow patientWindow) {
			return (FrmCommItem)typeof(PatientWindowOfFrm).GetField("_frmODBase",FLAGS)!.GetValue(patientWindow)!;
		}

		private static Form GetForm(IPatientWindow patientWindow) {
			return (Form)typeof(PatientWindowOfForm).GetField("_form",FLAGS)!.GetValue(patientWindow)!;
		}

		private static void SetNote(FrmCommItem frmCommItem,string text) {
			object textNote=typeof(FrmCommItem).GetField("textNote",FLAGS)!.GetValue(frmCommItem)!;
			textNote.GetType().GetProperty("Text")!.SetValue(textNote,text);
		}

		private static Control FindControl(Control control,string name) {
			Control? controlFound=control.Controls.Find(name,true).FirstOrDefault();
			Assert.IsNotNull(controlFound,name);
			return controlFound!;
		}
		#endregion Helpers
	}
}
