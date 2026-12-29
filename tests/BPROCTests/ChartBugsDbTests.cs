// The Chart's own bugs found while its reading was compared (docs/port-notes/READS-CHART.md, 6.3): what its lists, its patient information and its
// menus show. Against a scratch database; the module is built in memory and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;
using UnitTestsWeb;

namespace BPROCTests {
	[TestClass]
	public class ChartBugsDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static string ReadSource(params string[] arrayParts) {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine(arrayParts)));
		}

		#region Planned appointments (D2)
		[DataTestMethod]
		[DataRow(ApptStatus.Broken,3,15)]
		[DataRow(ApptStatus.Broken,-3,15)]
		[DataRow(ApptStatus.UnschedList,0,15)]
		[DataRow(ApptStatus.Complete,3,11)]
		[DataRow(ApptStatus.Complete,0,11)]
		[DataRow(ApptStatus.Scheduled,3,13)]
		[DataRow(ApptStatus.Scheduled,0,9)]
		[DataRow(ApptStatus.Scheduled,-3,11)]
		public void PlannedAppt_TheStateOfTheAppointmentMadeFromItDecides(ApptStatus apptStatus,int days,int idxExpected) {
			DateTime dateToday=new DateTime(2026,3,2);
			Assert.AreEqual(idxExpected,ChartModules.GetPlannedApptColorIdx(apptStatus,dateToday.AddDays(days).AddHours(9),dateToday));
		}

		[TestMethod]
		public void PlannedAppt_NothingMadeFromIt_NoColor() {
			Assert.AreEqual(-1,ChartModules.GetPlannedApptColorIdx(ApptStatus.None,DateTime.MinValue,new DateTime(2026,3,2)));
		}

		///<summary>The row the Chart shows. The appointment made from it was broken; it would be in three days.</summary>
		[TestMethod]
		public void PlannedAppt_ABrokenOneHasTheColorOfBrokenOnes() {
			Patient patient=PatientT.CreatePatient(suffix:"PlannedColor",lName:"Sample",fName:"Jane");
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ProgNoteColors);
			Assert.AreNotEqual(listDefs[13].ItemColor.ToArgb(),listDefs[15].ItemColor.ToArgb(),"The test needs two colors.");
			long provNum=Providers.GetDeepCopy(true)[0].ProvNum;
			Appointment appointmentPlanned=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today,0,provNum,aptStatus:ApptStatus.Planned);
			Appointment appointmentBroken=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(3).AddHours(9),0,provNum,aptStatus:ApptStatus.Broken);
			DataCore.NonQ("UPDATE appointment SET NextAptNum="+POut.Long(appointmentPlanned.AptNum)+" WHERE AptNum="+POut.Long(appointmentBroken.AptNum));
			ChartModules.GetProgNotes(patient.PatNum,false);
			DataRow row=ChartModules.GetPlannedApt(patient.PatNum).Rows.Cast<DataRow>().Single();
			Assert.AreEqual(appointmentBroken.AptNum.ToString(),row["SchedAptNum"].ToString());
			Assert.AreEqual(listDefs[15].ItemColor.ToArgb().ToString(),row["colorBackG"].ToString());
			Assert.AreEqual(listDefs[14].ItemColor.ToArgb().ToString(),row["colorText"].ToString());
		}

		///<summary>E5: what a planned appointment became was looked up among the appointments of the patient whose progress notes were read last.</summary>
		[TestMethod]
		public void PlannedAppt_NotThePatientWhoseNotesWereReadLast() {
			long provNum=Providers.GetDeepCopy(true)[0].ProvNum;
			Patient patient=PatientT.CreatePatient(suffix:"PlannedOwn",lName:"Sample",fName:"Jane");
			Patient patientOther=PatientT.CreatePatient(suffix:"PlannedOther",lName:"Sample",fName:"Sam");
			Appointment appointmentPlanned=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today,0,provNum,aptStatus:ApptStatus.Planned);
			Appointment appointmentScheduled=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(3).AddHours(9),0,provNum,aptStatus:ApptStatus.Scheduled);
			DataCore.NonQ("UPDATE appointment SET NextAptNum="+POut.Long(appointmentPlanned.AptNum)+" WHERE AptNum="+POut.Long(appointmentScheduled.AptNum));
			ChartModules.GetProgNotes(patientOther.PatNum,false);
			DataRow row=ChartModules.GetPlannedApt(patient.PatNum).Rows.Cast<DataRow>().Single();
			Assert.AreEqual(appointmentPlanned.AptNum.ToString(),row["AptNum"].ToString());
			Assert.AreEqual(appointmentScheduled.AptNum.ToString(),row["SchedAptNum"].ToString());
		}
		#endregion Planned appointments (D2)

		#region Equal rows and the box Sheets (E2, E3)
		///<summary>Rows of one moment had no order of their own: from 17 rows on they could change places at each refresh.</summary>
		[TestMethod]
		public void ProgNotes_RowsOfOneMoment_AreInTheOrderTheyWereMade() {
			Patient patient=PatientT.CreatePatient(suffix:"SameMoment",lName:"Sample",fName:"Jane");
			List<string> listExpected=new List<string>();
			for(int i=0;i<40;i++) {
				Commlog commlog=new Commlog { PatNum=patient.PatNum,CommDateTime=new DateTime(2026,3,2,9,0,0),Note="Sample "+i,UserNum=Security.CurUser.UserNum };
				listExpected.Add(Commlogs.Insert(commlog).ToString());
			}
			List<string> listShown=ChartModules.GetProgNotes(patient.PatNum,false).Rows.Cast<DataRow>().Select(x => x["CommlogNum"].ToString()!).Where(x => x!="0").ToList();
			CollectionAssert.AreEqual(listExpected,listShown);
		}

		[DataTestMethod]
		[DataRow("SheetNum")]
		[DataRow("EFormNum")]
		[DataRow("FormPatNum")]
		[DataRow("DocNum")]
		public void ProgNotes_TheBoxSheetsHidesEveryKindOfForm(string columnName) {
			Patient patient=PatientT.CreatePatient(suffix:"BoxSheets",lName:"Sample",fName:"Jane");
			DataTable table=ChartModules.GetProgNotes(patient.PatNum,false);
			DataRow row=table.NewRow();
			foreach(DataColumn dataColumn in table.Columns) {
				row[dataColumn]=dataColumn.DataType==typeof(DateTime) ? (object)new DateTime(2026,3,2) : dataColumn.ColumnName.EndsWith("Num") ? "0" : "";
			}
			row[columnName]="7";
			List<bool> listShown=new List<bool>();
			WindowRig.Run(() => {
				using ControlChart controlChart=new ControlChart();
				controlChart.Pd=NewPatientData(patient);
				foreach(bool isChecked in new[] { true,false }) {
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(controlChart,"checkSheets").Checked=isChecked;
					listShown.Add((bool)typeof(ControlChart).GetMethod("DoesGridProgRowPassFilter",FLAGS)!.Invoke(controlChart,
						new object[] { row,new List<ProcGroupItem>(),new List<long>() })!);
				}
			});
			CollectionAssert.AreEqual(new[] { true,false },listShown);
		}
		#endregion Equal rows and the box Sheets (E2, E3)

		#region Search by clinic (D4)
		[DataTestMethod]
		[DataRow("elmsample",false,true)]
		[DataRow("elm sample street",true,true)]
		[DataRow("oak",true,false)]
		public void Search_FindsTheClinicByItsName(string searchTerm,bool isDescription,bool isFound) {
			Clinic clinic=ClinicT.CreateClinic("Elm Sample Street");
			DataCore.NonQ("UPDATE clinic SET Abbr='ElmSample' WHERE ClinicNum="+POut.Long(clinic.ClinicNum));
			Clinics.RefreshCache();
			DataTable table=new DataTable();
			table.Columns.Add("ClinicNum");
			table.Rows.Add(clinic.ClinicNum.ToString());
			List<string> listLeft=new List<string>();
			WindowRig.Run(() => {
				using ControlChart controlChart=new ControlChart();
				object[] arrayArgs={ "ClinicNum",table.Rows[0],new List<string> { searchTerm },isDescription,!isDescription };
				typeof(ControlChart).GetMethod("CheckForSearchMatch",FLAGS)!.Invoke(controlChart,arrayArgs);
				listLeft.AddRange((List<string>)arrayArgs[2]);
			});
			Assert.AreEqual(isFound ? 0 : 1,listLeft.Count,"The terms not found.");
		}
		#endregion Search by clinic (D4)

		#region Patient information (D5, D7)
		///<summary>A pending medical plan comes first, then a dental one: the primary insurance shown is the dental one, which is not pending.</summary>
		[DataTestMethod]
		[DataRow(true,false,"Sample Dental")]
		[DataRow(false,true,"Sample Dental (pending)")]
		public void PatientInfo_PendingIsSaidOfThePlanShown(bool isMedicalPending,bool isDentalPending,string expected) {
			PatientData patientData=NewPatientData(PatientT.CreatePatient(suffix:"Pending",lName:"Sample",fName:"Jane"));
			patientData.ListInsPlans=new List<InsPlan> {
				new InsPlan { PlanNum=1,IsMedical=true,CarrierNum=CarrierT.CreateCarrier("Sample Medical").CarrierNum },
				new InsPlan { PlanNum=2,CarrierNum=CarrierT.CreateCarrier("Sample Dental").CarrierNum },
			};
			patientData.ListInsSubs=new List<InsSub> { new InsSub { InsSubNum=11,PlanNum=1 },new InsSub { InsSubNum=12,PlanNum=2 } };
			patientData.ListPatPlans=new List<PatPlan> { new PatPlan { PatPlanNum=21,Ordinal=1,InsSubNum=11,IsPending=isMedicalPending },
				new PatPlan { PatPlanNum=22,Ordinal=2,InsSubNum=12,IsPending=isDentalPending } };
			Assert.AreEqual(expected,GetPatientInfo(patientData,"Pri Ins"));
		}

		[TestMethod]
		public void PatientInfo_SuperHead_TheGuarantorsDiffersOrTheHeadIsGone() {
			Patient patientHead=PatientT.CreatePatient(suffix:"",lName:"Headsample",fName:"Alex");
			PatientData patientData=NewPatientData(PatientT.CreatePatient(suffix:"SuperHead",lName:"Sample",fName:"Jane"));
			patientData.Patient.SuperFamily=patientHead.PatNum;
			patientData.PatientSuperFamHead=null;//the guarantor has no super family
			string expected=Patients.GetPat(patientHead.PatNum).GetNameLF()+" ("+patientHead.PatNum+")";
			Assert.AreEqual(expected,GetPatientInfo(patientData,"Super Head"));
			patientData.PatientSuperFamHead=PatientT.CreatePatient(suffix:"",lName:"Othersample",fName:"Sam");//the guarantor is in another one
			Assert.AreEqual(expected,GetPatientInfo(patientData,"Super Head"));
			patientData.PatientSuperFamHead=null;
			patientData.Patient.SuperFamily=999999999;
			Assert.AreEqual("Not found (999999999)",GetPatientInfo(patientData,"Super Head"));
		}

		private static PatientData NewPatientData(Patient patient) {
			return new PatientData { PatNum=patient.PatNum,Patient=patient,Family=Patients.GetFamily(patient.PatNum),PatientNote=PatientNotes.Refresh(patient.PatNum,patient.Guarantor) };
		}

		///<summary>What the Chart's patient information shows for one of its fields, as the only field of the practice.</summary>
		private static string GetPatientInfo(PatientData patientData,string internalName) {
			string text="";
			long displayFieldNum=DisplayFieldT.CreateDisplayField(internalName,0,DisplayFieldCategory.ChartPatientInformation,0).DisplayFieldNum;
			try {
				DisplayFields.RefreshCache();
				List<string> listMessages=WindowRig.Run(() => {
					using ControlChart controlChart=new ControlChart();
					WindowRig.Set(controlChart,"_isModuleSelected",true);
					controlChart.Pd=patientData;
					controlChart.FillPtInfo(false);
					text=WindowRig.Get<GridOD>(controlChart,"gridPtInfo").ListGridRows.Single().Cells[1].Text;
				});
				Assert.AreEqual(0,listMessages.Count,string.Join("; ",listMessages));
			}
			finally {
				DataCore.NonQ("DELETE FROM displayfield WHERE DisplayFieldNum="+POut.Long(displayFieldNum));
				DisplayFields.RefreshCache();
			}
			return text;
		}
		#endregion Patient information (D5, D7)

		#region Right-click menu (D9)
		[TestMethod]
		public void MenuItem_AddedOnce_HoweverOftenTheGridIsFilled() {
			int countItems=0;
			int countOpening=0;
			WindowRig.Run(() => {
				using GridOD grid=new GridOD();
				void Opening(object? sender,EventArgs e) {
					countOpening++;
				}
				for(int i=0;i<3;i++) {
					GridMenuL.AddItemOnce(grid,"ViewDOB","View DOB",(sender,e) => { },Opening);
				}
				GridMenuL.AddItemOnce(grid,"ViewSS#","View SS#",(sender,e) => { },(sender,e) => { });
				countItems=grid.ContextMenuStrip.Items.Count;
				typeof(ToolStripDropDown).GetMethod("OnOpening",FLAGS)!.Invoke(grid.ContextMenuStrip,new object[] { new System.ComponentModel.CancelEventArgs() });
			});
			Assert.AreEqual(2,countItems,"One item each.");
			Assert.AreEqual(1,countOpening,"Asked once when the menu opens.");
		}

		[DataTestMethod]
		[DataRow("ControlChart.cs","ViewDOB")]
		[DataRow("ControlFamily.cs","ViewDOB")]
		[DataRow("ControlFamily.cs","ViewSS#")]
		public void MenuItem_TheModulesAddTheirsThatWay(string file,string name) {
			string source=ReadSource("OpenPmsDental","Main Modules",file);
			StringAssert.Contains(source,",\""+name+"\",");
			Assert.IsFalse(source.Contains(".Name=\""+name+"\";"),"The item is made in one place, once.");
		}
		#endregion Right-click menu (D9)

		#region White priority (D10)
		[TestMethod]
		public void Priority_WhiteTextIsShownBlack() {
			Def defWhite=DefT.CreateDefinition(DefCat.TxPriorities,"Sample white",itemColor:Color.FromArgb(255,255,255,255));
			Def defRed=DefT.CreateDefinition(DefCat.TxPriorities,"Sample red",itemColor:Color.FromArgb(255,200,0,0));
			try {
				Defs.RefreshCache();
				Assert.IsFalse(Defs.GetColor(DefCat.TxPriorities,defWhite.DefNum)==Color.White,"A color of the database is not the named one.");
				Assert.AreEqual(Color.Black.ToArgb(),Defs.GetColorForText(DefCat.TxPriorities,defWhite.DefNum).ToArgb());
				Assert.AreEqual(Color.Black.ToArgb(),Defs.GetColorForText(DefCat.TxPriorities,0).ToArgb(),"No priority.");
				Assert.AreEqual(Color.FromArgb(255,200,0,0).ToArgb(),Defs.GetColorForText(DefCat.TxPriorities,defRed.DefNum).ToArgb());
			}
			finally {
				DefT.DeleteOne(defWhite.DefNum);
				DefT.DeleteOne(defRed.DefNum);
				Defs.RefreshCache();
			}
		}

		[DataTestMethod]
		[DataRow("OpenPmsDental","Main Modules","ControlChart.cs")]
		[DataRow("OpenPmsDentalBusiness","Db Multi Table","TreatmentPlanModules.cs")]
		[DataRow("OpenPmsDentalBusiness","SheetFramework","SheetDataTableUtil.cs")]
		public void Priority_EveryPlanAsksForTheTextsColor(string project,string folder,string file) {
			string source=ReadSource(project,folder,file);
			StringAssert.Contains(source,"Defs.GetColorForText(DefCat.TxPriorities,");
			Assert.IsFalse(source.Contains("Defs.GetColor(DefCat.TxPriorities,"),"White on white.");
		}
		#endregion White priority (D10)

		#region Rows that were missing (D12)
		[TestMethod]
		public void LabCase_ItsLaboratoryIsGone_IsShownAndSaysSo() {
			Patient patient=PatientT.CreatePatient(suffix:"LabGone",lName:"Sample",fName:"Jane");
			Laboratory laboratory=LaboratoryT.CreateLaboratory("Sample Lab","555-0142");
			LabCaseT.CreateLabCase(patient.PatNum,laboratory.LaboratoryNum,0);
			LabCase labCaseGone=LabCaseT.CreateLabCase(patient.PatNum,999999999,0);
			List<DataRow> listRows=ChartModules.GetProgNotes(patient.PatNum,false).Rows.Cast<DataRow>().Where(x => x["LabCaseNum"].ToString()!="0").ToList();
			Assert.AreEqual(2,listRows.Count);
			StringAssert.StartsWith(listRows.Single(x => x["LabCaseNum"].ToString()==labCaseGone.LabCaseNum.ToString())["description"].ToString(),"LabCase - (laboratory not found)");
			StringAssert.StartsWith(listRows.Single(x => x["LabCaseNum"].ToString()!=labCaseGone.LabCaseNum.ToString())["description"].ToString(),"LabCase - Sample Lab 555-0142");
		}

		///<summary>A Canadian lab fee is under its procedure. When that one was deleted, it is a row of its own, at its date.</summary>
		[TestMethod]
		public void LabFee_ItsProcedureIsNotInTheList_IsShownAndSaysSo() {
			Patient patient=PatientT.CreatePatient(suffix:"LabFee",lName:"Sample",fName:"Jane");
			DateTime date=new DateTime(2026,3,2);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7401",ProcStat.C,"",100,date);
			Procedure procedureOther=ProcedureT.CreateProcedure(patient,"Z7402",ProcStat.C,"",25,date);
			Procedure procedureLab=ProcedureT.CreateProcedure(patient,"Z7403",ProcStat.C,"",40,date,procNumLab:procedure.ProcNum);
			List<DataRow> listRows=GetProcRows(patient);
			int idx=listRows.FindIndex(x => x["ProcNum"].ToString()==procedure.ProcNum.ToString());
			Assert.AreEqual(procedureLab.ProcNum.ToString(),listRows[idx+1]["ProcNum"].ToString(),"Under its procedure.");
			StringAssert.StartsWith(listRows[idx+1]["description"].ToString(),"^ ^ ");
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+POut.Enum(ProcStat.D)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			listRows=GetProcRows(patient);
			CollectionAssert.AreEquivalent(new[] { procedureOther.ProcNum.ToString(),procedureLab.ProcNum.ToString() },listRows.Select(x => x["ProcNum"].ToString()).ToArray());
			string description=listRows.Single(x => x["ProcNum"].ToString()==procedureLab.ProcNum.ToString())["description"].ToString()!;
			StringAssert.EndsWith(description,"(procedure not found)");
			Assert.IsFalse(description.StartsWith("^"),"The mark points to the row above, which is not its procedure.");
		}

		private static List<DataRow> GetProcRows(Patient patient) {
			return ChartModules.GetProgNotes(patient.PatNum,false).Rows.Cast<DataRow>().Where(x => x["ProcNum"].ToString()!="0").ToList();
		}
		#endregion Rows that were missing (D12)

		#region Group Note (D14)
		[TestMethod]
		public void GroupNote_ShowsSurfacesAndAmountAsTheChart() {
			Patient patient=PatientT.CreatePatient(suffix:"GroupSurf",lName:"Sample",fName:"Jane");
			long codeNum=ProcedureCodeT.CreateProcCode("Z7404").CodeNum;
			DataCore.NonQ("UPDATE procedurecode SET TreatArea="+POut.Enum(TreatmentArea.Surf)+" WHERE CodeNum="+POut.Long(codeNum));
			ProcedureCodes.RefreshCache();
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7404",ProcStat.C,"3",50,new DateTime(2026,3,2),surf:"L");
			DataCore.NonQ("UPDATE procedurelog SET UnitQty=3 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			ProcLingualClassVs.Set(procedure.ProcNum,true);
			DataRow rowChart=GetProcRows(patient).Single();
			Assert.AreEqual("L5",rowChart["surf"].ToString());
			Assert.AreEqual("150.00",rowChart["procFee"].ToString());
			string surf="";
			string amount="";
			List<string> listMessages=WindowRig.Run(() => {
				using FormProcGroup formProcGroup=new FormProcGroup();
				formProcGroup.ListProcedures=new List<Procedure> { Procedures.GetOneProc(procedure.ProcNum,false) };
				WindowRig.Call(formProcGroup,"FillProcedures");
				GridOD grid=WindowRig.Get<GridOD>(formProcGroup,"gridProc");
				List<string> listFields=DisplayFields.GetForCategory(DisplayFieldCategory.ProcedureGroupNote).Select(x => x.InternalName).ToList();
				surf=grid.ListGridRows[0].Cells[listFields.IndexOf("Surf")].Text;
				amount=grid.ListGridRows[0].Cells[listFields.IndexOf("Amount")].Text;
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("; ",listMessages));
			Assert.AreEqual("L5",surf);
			Assert.AreEqual("150.00",amount);
		}
		#endregion Group Note (D14)
	}
}
