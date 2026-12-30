// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 10): the patient dashboard on a scratch database: all of its boxes show what was read once, only what the layout has a field for is read, and a
// refresh that fails is told and never leaves another patient's data in sight. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Crud=OpenPmsDentalBusiness.Crud;

namespace M2HISTTests {
	[TestClass]
	public class DashboardDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestInitialize]
		public void TestInitialize() {
			M2HistDb.Begin();
		}

		#region Helpers
		private static void RunSta(Action action) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					M2HistDb.Begin();//the connection is the thread's own
					action();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(2)));
			exceptionDispatchInfo?.Throw();
		}

		private static SheetDef MakeSheetDef(params SheetFieldDef[] arraySheetFieldDefs) {
			SheetDef sheetDef=new SheetDef { SheetFieldDefs=new List<SheetFieldDef>(),Parameters=new List<SheetParameter>(),SheetType=SheetTypeEnum.PatientDashboardWidget,Description="Sample dashboard",Width=600,Height=700,FontName="Arial",FontSize=8 };
			sheetDef.SheetFieldDefs.AddRange(arraySheetFieldDefs);
			return sheetDef;
		}

		private static SheetFieldDef MakeText(string text,int yPos=0) {
			return SheetFieldDef.NewStaticText(text,8,"Arial",false,0,yPos,300,20);
		}

		private static SheetFieldDef MakeGrid() {
			return SheetFieldDef.NewGrid(DashApptGrid.SheetFieldName,0,100,500,200);
		}

		private static Patient MakePatient(string fName,long guarantor=0) {
			Patient patient=PatientT.CreatePatient("Dash"+fName,lName:"Sample",fName:fName,birthDate:DateTime.Today.AddYears(-30));
			if(guarantor!=0) {
				Patient patientOld=patient.Copy();
				patient.Guarantor=guarantor;
				Patients.Update(patient,patientOld);
			}
			return patient;
		}

		private static Appointment MakeAppointment(long patNum,DateTime dateTime,ApptStatus apptStatus,string note,long nextAptNum=0) {
			Appointment appointment=new Appointment { PatNum=patNum,AptDateTime=dateTime,AptStatus=apptStatus,Note=note,Pattern="//XX//",ProcDescript=note,NextAptNum=nextAptNum };
			appointment.AptNum=Crud.AppointmentCrud.Insert(appointment);
			return appointment;
		}

		///<summary>The statements that go to the database on this thread.</summary>
		private static List<string> GetStatements(Action action) {
			List<DbQueryObj> listDbQueryObjs=new List<DbQueryObj>();//each is told when it begins and when it ends
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj && !listDbQueryObjs.Contains(dbQueryObj)) {
					listDbQueryObjs.Add(dbQueryObj);
				}
			};
			QueryMonitor.Monitor=queryMonitor;
			try {
				action();
			}
			finally {
				QueryMonitor.Monitor=null;
			}
			return listDbQueryObjs.ConvertAll(x => x.Command);
		}

		private static T GetField<T>(object obj,string name) {
			return (T)obj.GetType().GetField(name,FLAGS)!.GetValue(obj)!;
		}
		#endregion Helpers

		[TestMethod]
		public void OnlyWhatTheLayoutHas_IsRead_AndEachOnce() {
			Patient patient=MakePatient("Once");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Dashboard once");
			BenefitT.CreateAnnualMax(insuranceInfo.PriInsPlan.PlanNum,1000);
			int CountOf(List<string> listStatements,string table) => listStatements.Count(x => x.Contains("FROM "+table+" ",StringComparison.OrdinalIgnoreCase));
			List<string> listStatementsText=GetStatements(() => DashboardFacts.Read(patient,MakeSheetDef(MakeText("[nameFL]"))));
			foreach(string table in new[] { "claimproc","benefit","appointment","toothinitial","procedurelog","treatplan" }) {
				Assert.AreEqual(0,CountOf(listStatementsText,table),table);
			}
			DashboardFacts? dashboardFacts=null;
			List<string> listStatementsAll=GetStatements(() => dashboardFacts=DashboardFacts.Read(patient,MakeSheetDef(MakeText("[insAnnualMax] [insUsed] [treatmentPlanProcs]"),MakeGrid(),
				SheetFieldDef.NewSpecial(DashboardFacts.TOOTH_CHART,0,300,410,307),SheetFieldDef.NewSpecial(DashboardFacts.INDIVIDUAL_INSURANCE,0,0,193,160),
				SheetFieldDef.NewSpecial(DashboardFacts.FAMILY_INSURANCE,200,0,193,80))));
			foreach(string table in new[] { "toothinitial","orthohardware" }) {
				Assert.AreEqual(1,CountOf(listStatementsAll,table),table);
			}
			List<string> listStatementsBox=GetStatements(() => DashboardFacts.Read(patient,MakeSheetDef(SheetFieldDef.NewSpecial(DashboardFacts.INDIVIDUAL_INSURANCE,0,0,193,160))));
			foreach(string table in new[] { "benefit","patplan","inssub","claimproc" }) {
				Assert.AreEqual(CountOf(listStatementsBox,table),CountOf(listStatementsAll,table),table+": one box alone asks as often as two and the texts.");
			}
			Assert.AreEqual(1000,dashboardFacts!.ListCoverages.Single().AnnualMax);
			Assert.AreEqual(0,GetStatements(() => {//no box asks for more
				using DashIndividualInsurance dashIndividualInsurance=new DashIndividualInsurance();
				dashIndividualInsurance.RefreshData(dashboardFacts,null);
			}).Count);
		}

		[TestMethod]
		public void WithoutAPatient_NothingIsRead() {
			SheetDef sheetDef=MakeSheetDef(MakeText("[nameFL]"),MakeGrid(),SheetFieldDef.NewSpecial(DashboardFacts.TOOTH_CHART,0,300,410,307),SheetFieldDef.NewSpecial(DashboardFacts.INDIVIDUAL_INSURANCE,0,0,193,160));
			DashboardFacts? dashboardFacts=null;
			Assert.AreEqual(0,GetStatements(() => dashboardFacts=DashboardFacts.Read(null,sheetDef)).Count);
			Assert.AreEqual(0,dashboardFacts!.ListCoverages.Count+dashboardFacts.ListApptOthers.Count);
			Assert.IsNull(dashboardFacts.ToothChart);
		}

		///<summary>A module hands over the patient's own appointments: the next ones of the family are read for the text, as after a refresh.</summary>
		[TestMethod]
		public void NextAppointmentsOfTheFamily_AreThere_AlsoAfterAModuleHandedOverItsOwn() {
			Patient patient=MakePatient("Ada");
			Patient patientMember=MakePatient("Ben",guarantor:patient.PatNum);
			MakeAppointment(patient.PatNum,DateTime.Today.AddDays(5).AddHours(9),ApptStatus.Scheduled,"Own");
			MakeAppointment(patientMember.PatNum,DateTime.Today.AddDays(6).AddHours(10),ApptStatus.Scheduled,"Member");
			using PatientDashboardDataEventArgs patientDashboardDataEventArgs=new PatientDashboardDataEventArgs(new PatientDashboardDataEventArgs { Pat=patient,
				ListAppts=Appointments.GetPatientData(patient.PatNum) });
			SheetDef sheetDef=MakeSheetDef(MakeText("[nextSchedApptsFam]"));
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,patient.PatNum);
			SheetFiller.FillFields(sheet,patient:patient,staticTextData:patientDashboardDataEventArgs.StaticTextData);
			StringAssert.Contains(sheet.SheetFields.Single().FieldValue,"Own");
			StringAssert.Contains(sheet.SheetFields.Single().FieldValue,"Member");
		}

		///<summary>A planned appointment that is completed has no row, so the rows are not those of the list. The row's own appointment is looked for.</summary>
		[TestMethod]
		public void SelectedAppointment_IsTheRowsOwn_AlsoWhenARowIsLeftOut() {
			RunSta(() => {
				Patient patient=MakePatient("Rows");
				Appointment appointmentPlanned=MakeAppointment(patient.PatNum,new DateTime(1900,1,1),ApptStatus.Planned,"Planned and done");
				Appointment appointmentGone=MakeAppointment(patient.PatNum,DateTime.Today.AddDays(-30).AddHours(9),ApptStatus.Complete,"Done",appointmentPlanned.AptNum);
				Appointment appointmentPlannedOpen=MakeAppointment(patient.PatNum,new DateTime(1900,1,1),ApptStatus.Planned,"Planned");
				DashboardFacts dashboardFacts=DashboardFacts.Read(patient,MakeSheetDef(MakeGrid()));
				using Panel panel=new Panel { Width=600,Height=400 };
				using DashApptGrid dashApptGrid=new DashApptGrid { Width=500,Height=200 };
				panel.Controls.Add(dashApptGrid);
				int countRefreshes=0;
				dashApptGrid.ActionRefresh=() => countRefreshes++;
				dashApptGrid.RefreshData(dashboardFacts,null);
				dashApptGrid.RefreshView();
				GridOD gridOD=GetField<GridOD>(dashApptGrid,"gridMain");
				List<long> listAptNums=gridOD.ListGridRows.Select(x => (long)x.Tag).ToList();
				CollectionAssert.DoesNotContain(listAptNums,appointmentPlanned.AptNum);
				CollectionAssert.Contains(listAptNums,appointmentPlannedOpen.AptNum);
				//Deleted by somebody else: only what the row itself stands for counts
				DataCore.NonQ("DELETE FROM appointment WHERE AptNum="+appointmentPlanned.AptNum);
				for(int i=0;i<listAptNums.Count;i++) {
					gridOD.SetAll(false);
					gridOD.SetSelected(i,true);
					Assert.IsFalse(dashApptGrid.IsSelectedApptOtherNull(),"Row "+i);
				}
				Assert.AreEqual(0,countRefreshes);
			});
		}

		///<summary>The boxes are made on the window's thread and take what was read: none asks the database there. What failed is told, and nobody else's data stays.</summary>
		[TestMethod]
		public void Widget_ShowsWhatWasReadOnce_AndTellsAFault() {
			RunSta(() => {
				Patient patient=MakePatient("Cora");
				Patient patientOther=MakePatient("Dan");
				MakeAppointment(patient.PatNum,DateTime.Today.AddDays(5).AddHours(9),ApptStatus.Scheduled,"Own");
				SheetDef sheetDef=MakeSheetDef(MakeText("[nameF]"),MakeGrid());
				sheetDef.IsNew=true;
				SheetDefs.InsertOrUpdate(sheetDef);
				Cache.Refresh(InvalidType.Sheets);
				long patNumBefore=FormOpenDental.PatNumCur;
				using Form form=new Form { Width=700,Height=800 };
				using UserControlDashboardWidget userControlDashboardWidget=new UserControlDashboardWidget(sheetDef,new LayoutManagerForms());
				try {
					form.Controls.Add(userControlDashboardWidget);
					IntPtr handle=form.Handle;
					handle=userControlDashboardWidget.Handle;
					FormOpenDental.PatNumCur=patient.PatNum;
					Assert.AreEqual(0,GetStatements(() => Assert.IsTrue(userControlDashboardWidget.Initialize())).Count);
					Assert.IsTrue(userControlDashboardWidget.TryRefreshData());
					Assert.AreEqual(0,GetStatements(userControlDashboardWidget.RefreshView).Count,"The drawing reads nothing.");
					DashLabel dashLabel=userControlDashboardWidget.Controls.OfType<DashLabel>().Single();
					DashApptGrid dashApptGrid=userControlDashboardWidget.Controls.OfType<DashApptGrid>().Single();
					Assert.AreEqual(patient.FName,dashLabel.Text);
					Assert.AreEqual(1,GetField<GridOD>(dashApptGrid,"gridMain").ListGridRows.Count);
					Label labelNotice=GetField<Label>(userControlDashboardWidget,"_labelNotice");
					bool IsShown(Control control) => (bool)typeof(Control).GetMethod("GetState",FLAGS)!.Invoke(control,new[] { Enum.ToObject(typeof(Control).Assembly.GetType("System.Windows.Forms.Control+States")!,2) })!;//its own, without the window's
					Assert.IsFalse(IsShown(labelNotice));
					userControlDashboardWidget.ShowNotice("Not refreshed");
					Assert.IsTrue(IsShown(labelNotice) && IsShown(dashLabel),"The same patient's stays, with the line.");
					FormOpenDental.PatNumCur=patientOther.PatNum;
					userControlDashboardWidget.ShowNotice("Not refreshed");
					Assert.IsTrue(IsShown(labelNotice));
					Assert.IsFalse(IsShown(dashLabel) || IsShown(dashApptGrid),"Another patient's goes.");
					Assert.IsTrue(userControlDashboardWidget.TryRefreshData());
					userControlDashboardWidget.RefreshView();
					userControlDashboardWidget.ShowNotice("");
					Assert.IsFalse(IsShown(labelNotice));
					Assert.IsTrue(IsShown(dashLabel) && IsShown(dashApptGrid));
					Assert.AreEqual(patientOther.FName,dashLabel.Text);
					Assert.AreEqual(0,GetField<GridOD>(dashApptGrid,"gridMain").ListGridRows.Count);
				}
				finally {
					FormOpenDental.PatNumCur=patNumBefore;
				}
			});
		}
	}
}
