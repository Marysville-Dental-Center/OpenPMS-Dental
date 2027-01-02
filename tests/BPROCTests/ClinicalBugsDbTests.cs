// The chart and clinical windows against a scratch database (BUGS-CHART; docs/specs/api-chart-clinical.md, section 9): allergies, reconciled medications, problem
// definitions, screenings, evaluations, labs, amendments, imports and prescriptions. The windows are built in memory and never shown. The Perio Chart's are in
// tests/FB2Tests/PerioSaveTests.cs. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.Bridges;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ClinicalBugsDbTests {
		private static readonly DateTime _dateYesterday=DateTime.Today.AddDays(-1);

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static string Unique(string name) {
			return name+" "+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		private static long NewPatient() {
			return PatientT.CreatePatient(suffix:"Clin",lName:"Sample",fName:"Jane").PatNum;
		}

		private static void Load(Form form,string method) {
			Assert.AreNotEqual(IntPtr.Zero,form.Handle);
			WindowRig.Call(form,method);
		}

		private static string Scalar(string command) {
			return DataCore.GetScalar(command);
		}

		#region Decision support permissions and educational resources (bugs 76 and 77)
		///<summary>Bug 76: "Show i" gave the right to edit decision support, and "Edit CDS" the info button.</summary>
		[TestMethod]
		public void DecisionSupportPermissions_EachHeadingNamesWhatAClickChanges() {
			Userod userod=UserodT.CreateUser();
			WindowRig.Run(() => {
				using FormCDSSetup formCDSSetup=new FormCDSSetup();
				Load(formCDSSetup,"FormCDSSetup_Load");
				GridOD gridOD=WindowRig.Get<GridOD>(formCDSSetup,"gridMain");
				void Click(string heading) {
					int row=gridOD.ListGridRows.ToList().FindIndex(x => x.Cells[0].Text==userod.UserName);
					int col=gridOD.Columns.ToList().FindIndex(x => x.Heading==heading);
					WindowRig.CallWith(formCDSSetup,"gridMain_CellClick",new ODGridClickEventArgs(col,row,MouseButtons.Left));
					Assert.AreEqual("X",gridOD.ListGridRows[row].Cells[col].Text,heading);
				}
				Click("Show i");
				Click("Source");
				WindowRig.Call(formCDSSetup,"butSave_Click");
			});
			CDSPermission cDSPermission=CDSPermissions.GetForUser(userod.UserNum);
			Assert.AreEqual((false,true,true),(cDSPermission.SetupCDS,cDSPermission.ShowInfobutton,cDSPermission.EditBibliography));
		}

		///<summary>Bug 77: a new one was saved without anything it is about, with a lab result that had no name or comparison.</summary>
		[TestMethod]
		public void EducationalResource_ANewOneAboutNothing_IsNotSaved() {
			string url="https://example.com/"+Guid.NewGuid().ToString("N");
			List<string> listMessages=WindowRig.Run(() => {
				using FormEduResourceEdit formEduResourceEdit=new FormEduResourceEdit { IsNew=true,EduResourceCur=new EduResource() };
				Load(formEduResourceEdit,"FormEduResourceEdit_Load");
				WindowRig.Get<Control>(formEduResourceEdit,"textUrl").Text=url;
				WindowRig.Call(formEduResourceEdit,"butSave_Click");
				Assert.AreNotEqual(DialogResult.OK,formEduResourceEdit.DialogResult);
			});
			StringAssert.Contains(listMessages.Single(),"Please Select a valid problem, medication, or lab result.");
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM eduresource WHERE ResourceUrl='"+url+"'"));
		}
		#endregion Decision support permissions and educational resources (bugs 76 and 77)

		#region Requirements Needed (bug 78)
		///<summary>Bug 78: new requirements have no number yet, so changing or deleting the second one took the first.</summary>
		[TestMethod]
		public void RequirementsNeeded_ANewOneChangedBeforeSave_IsThatOne() {
			long schoolClassNum=SchoolClasses.Insert(new SchoolClass { GradYear=2030,Descript=Unique("Class") });
			long schoolCourseNum=SchoolCourses.Insert(new SchoolCourse { CourseID=Unique("C"),Descript=Unique("Course") });
			SchoolClasses.RefreshCache();
			SchoolCourses.RefreshCache();
			string textNext="";
			WindowRig.Run(() => {
				using FormReqNeededs formReqNeededs=new FormReqNeededs();
				Load(formReqNeededs,"FormRequirementsNeeded_Load");
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formReqNeededs,"comboClassFrom").SelectedIndex=SchoolClasses.GetDeepCopy().FindIndex(x => x.SchoolClassNum==schoolClassNum);
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formReqNeededs,"comboCourseFrom").SelectedIndex=SchoolCourses.GetDeepCopy().FindIndex(x => x.SchoolCourseNum==schoolCourseNum);
				foreach(string descript in new[] { "Alpha","Beta" }) {
					textNext=descript;
					WindowRig.Call(formReqNeededs,"butAdd_Click");
				}
				textNext="Gamma";
				WindowRig.CallWith(formReqNeededs,"gridMain_CellDoubleClick",new ODGridClickEventArgs(0,1,MouseButtons.Left));
				WindowRig.Call(formReqNeededs,"butSave_Click");
			},form => {
				if(!(form is FormReqNeededEdit)) {
					return false;
				}
				form.BeginInvoke(() => {
					WindowRig.Get<Control>(form,"textDescript").Text=textNext;
					WindowRig.Call(form,"butSave_Click");
				});
				return true;
			});
			CollectionAssert.AreEquivalent(new[] { "Alpha","Gamma" },ReqNeededs.GetListFromDb().Where(x => x.SchoolClassNum==schoolClassNum).Select(x => x.Descript).ToList());
		}
		#endregion Requirements Needed (bug 78)

		#region Students' requirements and grading scales (bugs 79 and 80)
		///<summary>Bug 79: the appointment stayed on a requirement without its patient.</summary>
		[TestMethod]
		public void StudentRequirement_DetachThePatient_DetachesTheAppointment() {
			WindowRig.Run(() => {
				using FormReqStudentEdit formReqStudentEdit=new FormReqStudentEdit { ReqStudentCur=new ReqStudent { PatNum=5,AptNum=6 } };
				WindowRig.Call(formReqStudentEdit,"butDetachPat_Click");
				Assert.AreEqual((0L,0L),(formReqStudentEdit.ReqStudentCur.PatNum,formReqStudentEdit.ReqStudentCur.AptNum));
			});
		}

		///<summary>Bug 80: the scale of an evaluation without rows could be changed, and with it the grade.</summary>
		[TestMethod]
		public void GradingScale_OfAnEvaluationWithoutRows_IsInUse() {
			DataCore.NonQ("DELETE FROM evaluationcriterion");
			GradingScale gradingScale=new GradingScale { Description=Unique("Scale"),ScaleType=EnumScaleType.Percentage };
			GradingScales.Insert(gradingScale);
			Assert.IsFalse(GradingScales.IsInUseByEvaluation(gradingScale));
			Evaluations.Insert(new Evaluation { EvalTitle=Unique("Evaluation"),GradingScaleNum=gradingScale.GradingScaleNum,DateEval=DateTime.Today,OverallGradeShowing="",Notes="" });
			Assert.IsTrue(GradingScales.IsInUseByEvaluation(gradingScale));
		}
		#endregion Students' requirements and grading scales (bugs 79 and 80)

		#region Counted EHR events (bugs 83 and 84)
		///<summary>Bug 83: only the event's own window left a line; Delete in the lists of the EHR's windows left none.</summary>
		[TestMethod]
		public void CountedEvent_DeletedFromAList_LeavesALine() {
			long patNum=NewPatient();
			using TestUser testUser=new TestUser(EnumPermType.EhrMeasureEventEdit);//the permission that changing and deleting one asks for (owner, 2026-12-26)
			EhrMeasureEvents.Insert(new EhrMeasureEvent { PatNum=patNum,DateTEvent=new DateTime(2026,3,4,9,30,0),EventType=EhrMeasureEventType.ReminderSent,MoreInfo="Synthetic" });
			WindowRig.Run(() => {
				using FormEhrReminders formEhrReminders=new FormEhrReminders { PatCur=Patients.GetPat(patNum) };
				Assert.AreNotEqual(IntPtr.Zero,formEhrReminders.Handle);
				WindowRig.Call(formEhrReminders,"FillGridProvided");
				WindowRig.Get<GridOD>(formEhrReminders,"gridProvided").SetSelected(0,true);
				WindowRig.Call(formEhrReminders,"butDelete_Click");
			});
			Assert.AreEqual(0,EhrMeasureEvents.RefreshByType(patNum,EhrMeasureEventType.ReminderSent).Count);
			string logText=Scalar("SELECT LogText FROM securitylog WHERE PermType="+(int)EnumPermType.EhrMeasureEventEdit+" AND PatNum="+patNum);
			StringAssert.StartsWith(logText,"Ehr Measure Event was deleted.  Date: 3/4/2026 9:30:00 AM  Type: ReminderSent");
		}

		///<summary>Bug 84: the time of a new event has fractions of a second, which its box does not show, so a save that changed nothing said that the date was changed to itself.</summary>
		[TestMethod]
		public void CountedEvent_SavedAsItIs_LeavesNoLine() {
			long patNum=NewPatient();
			using TestUser testUser=new TestUser(EnumPermType.EhrMeasureEventEdit);//the permission that changing and deleting one asks for (owner, 2026-12-26)
			WindowRig.Run(() => {
				using FormEhrMeasureEventEdit formEhrMeasureEventEdit=new FormEhrMeasureEventEdit(new EhrMeasureEvent { IsNew=true,PatNum=patNum,
					DateTEvent=new DateTime(2026,3,4,9,30,0).AddMilliseconds(250),EventType=EhrMeasureEventType.DrugFormularyChecking,MoreInfo="Synthetic" });
				Load(formEhrMeasureEventEdit,"FormEhrMeasureEventEdit_Load");
				WindowRig.Call(formEhrMeasureEventEdit,"butSave_Click");
			});
			Assert.AreEqual(1,EhrMeasureEvents.RefreshByType(patNum,EhrMeasureEventType.DrugFormularyChecking).Count);
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+(int)EnumPermType.EhrMeasureEventEdit+" AND PatNum="+patNum));
		}
		#endregion Counted EHR events (bugs 83 and 84)

		///<summary>READS-SCHOOL: the Evaluation Report follows the list of evaluations: without Admin Dental Evaluations it has the user's own.</summary>
		[TestMethod]
		public void EvaluationReport_WithoutThePermissionForAll_HasTheUsersOwn() {
			long schoolCourseNum=SchoolCourses.Insert(new SchoolCourse { CourseID=Unique("C"),Descript="Course" });
			SchoolCourses.RefreshCache();
			long gradingScaleNum=GradingScales.Insert(new GradingScale { Description=Unique("Scale"),ScaleType=EnumScaleType.Percentage });
			long[] arrayProvNums=new[] { "SchInsA","SchInsB","SchStuA","SchStuB" }.Select(x => NewProvider(x)).ToArray();
			DataCore.NonQ("UPDATE provider SET IsInstructor=1 WHERE ProvNum IN ("+arrayProvNums[0]+","+arrayProvNums[1]+")");
			Cache.Refresh(InvalidType.Providers);
			for(int i=0;i<2;i++) {
				Evaluations.Insert(new Evaluation { SchoolCourseNum=schoolCourseNum,GradingScaleNum=gradingScaleNum,EvalTitle="Example "+i,InstructNum=arrayProvNums[i],StudentNum=arrayProvNums[i+2],DateEval=DateTime.Today,
					OverallGradeShowing="",Notes="" });
			}
			//What the window offers, and the students and lines of the report when all are asked for
			(bool hasAll,string instructors,string students,string titles,string said) Open(long provNumUser,params EnumPermType[] arrayPermTypes) {
				using TestUser testUser=new TestUser(arrayPermTypes);
				Security.CurUser.ProvNum=provNumUser;
				(bool,string,string,string,string) result=(false,"","","","");
				WindowRig.Run(() => {
					string said="";
					using FormEvaluationReport formEvaluationReport=new FormEvaluationReport { ActionShowMessageOverride=x => said+=x,StartPosition=FormStartPosition.Manual,
						Location=new System.Drawing.Point(-9000,0),ShowInTaskbar=false };
					formEvaluationReport.Show();//far off the screen
					if(said!="") {
						result=(false,"","","",said);
						return;
					}
					WindowRig.Call(formEvaluationReport,"FillInstructors");
					WindowRig.Call(formEvaluationReport,"FillStudents");
					string Shown(string grid) => string.Join(",",WindowRig.Get<OpenPmsDental.UI.GridOD>(formEvaluationReport,grid).ListGridRows.Select(x => PIn.Long(x.Tag.ToString())).Where(x => arrayProvNums.Contains(x))
						.Select(x => Array.IndexOf(arrayProvNums,x)).OrderBy(x => x));
					string titles=string.Join(",",Evaluations.GetForReport(DateTime.Today,DateTime.Today,new List<long> { schoolCourseNum },null,arrayProvNums.ToList()).Rows.Cast<System.Data.DataRow>().Select(x => x["EvalTitle"]).OrderBy(x => x));
					result=(WindowRig.Get<Control>(formEvaluationReport,"checkAllInstructors").Visible,Shown("gridInstructors"),Shown("gridStudents"),titles,said);
					formEvaluationReport.Close();
				});
				return result;
			}
			Assert.AreEqual((true,"0,1","2,3","Example 0,Example 1",""),Open(0,EnumPermType.AdminDentalEvaluations));
			Assert.AreEqual((false,"1","3","Example 1",""),Open(arrayProvNums[1]));
			StringAssert.StartsWith(Open(arrayProvNums[2]).said,"Only users with the");
			StringAssert.StartsWith(Open(0).said,"Only users with the");
		}

		#region Deleted courses (bug 86)
		///<summary>Bug 86: the forms and evaluations of a deleted course were in no list any more.</summary>
		[TestMethod]
		public void SchoolCourse_WithAFormOrAnEvaluation_IsNotDeleted_AndTheLostOnesShowAgain() {
			long schoolCourseNum=SchoolCourses.Insert(new SchoolCourse { CourseID=Unique("C"),Descript="Course" });
			long gradingScaleNum=GradingScales.Insert(new GradingScale { Description=Unique("Scale"),ScaleType=EnumScaleType.Percentage });
			string title=Unique("Example");
			long evaluationDefNum=EvaluationDefs.Insert(new EvaluationDef { SchoolCourseNum=schoolCourseNum,GradingScaleNum=gradingScaleNum,EvalTitle=title });
			StringAssert.Contains(Assert.ThrowsExactly<Exception>(() => SchoolCourses.Delete(schoolCourseNum)).Message,"Course is in use by evaluation forms.");
			EvaluationDefs.Delete(evaluationDefNum);
			long provNum=NewProvider("ClinSchool");
			long evaluationNum=Evaluations.Insert(new Evaluation { SchoolCourseNum=schoolCourseNum,GradingScaleNum=gradingScaleNum,EvalTitle=title,StudentNum=provNum,InstructNum=provNum,
				DateEval=DateTime.Today,OverallGradeShowing="",Notes="" });
			StringAssert.Contains(Assert.ThrowsExactly<Exception>(() => SchoolCourses.Delete(schoolCourseNum)).Message,"Course is in use by evaluations.");
			//As a course could be deleted before.
			evaluationDefNum=EvaluationDefs.Insert(new EvaluationDef { SchoolCourseNum=schoolCourseNum,GradingScaleNum=gradingScaleNum,EvalTitle=title });
			DataCore.NonQ("DELETE FROM schoolcourse WHERE SchoolCourseNum="+POut.Long(schoolCourseNum));
			string CourseOf(System.Data.DataTable table,string column,long num) {
				return table.Select().Single(x => PIn.Long(x[column].ToString())==num)["CourseID"].ToString()!;
			}
			Assert.AreEqual("(deleted course)",CourseOf(EvaluationDefs.GetAllByCourse(0),"EvaluationDefNum",evaluationDefNum));
			Assert.AreEqual("(deleted course)",CourseOf(Evaluations.GetFilteredList(DateTime.Today,DateTime.Today,"","",provNum,0,0),"EvaluationNum",evaluationNum));
			using(new TestUser(EnumPermType.AdminDentalEvaluations)) {
				Assert.AreEqual(1,Evaluations.GetFilteredList(new List<long>(),new List<long> { provNum }).Rows.Count);
			}
			//One that is new and not saved yet is in no list.
			long evaluationDefNumNew=EvaluationDefs.Insert(new EvaluationDef());
			Assert.IsFalse(EvaluationDefs.GetAllByCourse(0).Select().Any(x => PIn.Long(x["EvaluationDefNum"].ToString())==evaluationDefNumNew));
			EvaluationDefs.Delete(evaluationDefNumNew);
		}
		#endregion Deleted courses (bug 86)

		#region Dates that are asked for (bug 87)
		private static string ReadForm(string file) {
			string? folder=AppContext.BaseDirectory;
			while(folder!=null && !System.IO.Directory.Exists(System.IO.Path.Combine(folder,"db","migrations"))) {
				folder=System.IO.Path.GetDirectoryName(folder);
			}
			return System.IO.File.ReadAllText(System.IO.Path.Combine(folder!,"OpenPmsDental","Forms",file)).Replace("\r\n","\n");
		}

		///<summary>READS-TP: whoever opens Edit Encounter has the patient, so the window does not read one for its title; opened without the name it still has it. The list of the rules asks for them once each time it is
		///filled.</summary>
		[TestMethod]
		public void WhatIsKnownAlready_IsNotAskedForAgain() {
			Patient patient=Patients.GetPat(NewPatient());
			Encounter encounter=new Encounter { IsNew=true,PatNum=patient.PatNum,ProvNum=NewProvider("ClinDates"),DateEncounter=DateTime.Today,CodeValue="D0120",CodeSystem="CDT",Note="" };
			WindowRig.Run(() => {
				List<DbQueryObj> listQueries=new List<DbQueryObj>();
				QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
				queryMonitor.Fired+=e => {
					if(e.Tag is DbQueryObj dbQueryObj && !listQueries.Contains(dbQueryObj)) {//told when it begins and when it ends
						listQueries.Add(dbQueryObj);
					}
				};
				void AssertAsked(int countExpected,string words) {
					Assert.AreEqual(countExpected,listQueries.Count(x => x.Command.Contains(words)),string.Join("\n",listQueries.Select(x => x.Command)));
					listQueries.Clear();
				}
				QueryMonitor.Monitor=queryMonitor;
				try {
					foreach(string? name in new[] { null,patient.GetNameLF() }) {
						using FormEncounterEdit formEncounterEdit=new FormEncounterEdit(encounter) { PatientNameLF=name! };
						listQueries.Clear();
						Load(formEncounterEdit,"FormEncounters_Load");
						StringAssert.EndsWith(formEncounterEdit.Text," - "+patient.GetNameLF());
						AssertAsked(name==null ? 1 : 0,"FROM patient ");
					}
					using FormCdsTriggers formCdsTriggers=new FormCdsTriggers();
					listQueries.Clear();
					Load(formCdsTriggers,"FormEhrTriggers_Load");
					AssertAsked(1,"FROM ehrtrigger");
				}
				finally {
					QueryMonitor.Monitor=null;//this thread's own
				}
			});
		}

		///<summary>READS-TP: the names of the codes come once for each code system. A stored intervention whose code is in none of the lists has its name all the same.</summary>
		[TestMethod]
		public void AnIntervention_ShowsTheNameOfItsCode() {
			string code="9"+DateTime.Now.Ticks.ToString().Substring(6);
			OpenPmsDentalBusiness.Crud.SnomedCrud.Insert(new Snomed { SnomedCode=code,Description="Synthetic counseling" });
			WindowRig.Run(() => {
				foreach((string codeValue,string name) in new[] { (code,"Synthetic counseling"),(code+"1","") }) {
					using FormInterventionEdit formInterventionEdit=new FormInterventionEdit { InterventionCur=new Intervention { InterventionNum=1,PatNum=1,DateEntry=DateTime.Today,CodeValue=codeValue,CodeSystem="SNOMEDCT",
						CodeSet=InterventionCodeSet.Dialysis,Note="" } };
					Load(formInterventionEdit,"FormInterventionEdit_Load");
					GridOD gridOD=WindowRig.Get<GridOD>(formInterventionEdit,"gridMain");
					Assert.AreEqual(codeValue+"|SNOMEDCT|(saved code, not in this list) "+name,string.Join("|",gridOD.ListGridRows[gridOD.SelectedIndices.Single()].Cells.Select(x => x.Text)));
				}
			});
		}

		///<summary>Bug 87: an empty box was stored as the year 1.</summary>
		[TestMethod]
		public void AnEmptyDate_IsAskedFor() {
			Patient patient=Patients.GetPat(NewPatient());
			long provNum=NewProvider("ClinDates");
			List<string> listMessages=WindowRig.Run(() => {
				using FormEncounterEdit formEncounterEdit=new FormEncounterEdit(new Encounter { IsNew=true,PatNum=patient.PatNum,ProvNum=provNum,DateEncounter=DateTime.Today,CodeValue="D0120",
					CodeSystem="CDT",Note="" });
				Load(formEncounterEdit,"FormEncounters_Load");
				WindowRig.Get<Control>(formEncounterEdit,"textDateEnc").Text="";
				WindowRig.Call(formEncounterEdit,"butSave_Click");
				using FormEhrMedicalOrderLabEdit formEhrMedicalOrderLabEdit=new FormEhrMedicalOrderLabEdit { IsNew=true,MedOrderCur=new MedicalOrder { PatNum=patient.PatNum,DateTimeOrder=DateTime.Now } };
				using FormEhrMedicalOrderRadEdit formEhrMedicalOrderRadEdit=new FormEhrMedicalOrderRadEdit { IsNew=true,MedOrderCur=new MedicalOrder { PatNum=patient.PatNum,DateTimeOrder=DateTime.Now } };
				foreach(Form form in new Form[] { formEhrMedicalOrderLabEdit,formEhrMedicalOrderRadEdit }) {
					WindowRig.Get<Control>(form,"textDescription").Text="Synthetic";
					WindowRig.Get<Control>(form,"textDateTime").Text="";
					WindowRig.Call(form,"butSave_Click");
				}
				RxPat rxPat=new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today,Drug="Drug A",Sig="",Disp="10",Refills="0",Notes="",ProvNum=provNum };
				using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { IsNew=true };
				Load(formRxEdit,"FormRxEdit_Load");
				WindowRig.Get<Control>(formRxEdit,"textDate").Text="";
				WindowRig.Call(formRxEdit,"SaveRx");
			});
			Assert.AreEqual(4,listMessages.Count);
			StringAssert.Contains(listMessages[0],"You must enter a valid date");
			StringAssert.Contains(listMessages[1],"Please enter a Date Time");
			StringAssert.Contains(listMessages[2],"Please enter a Date Time");
			StringAssert.Contains(listMessages[3],"Please enter a date.");
			foreach(string table in new[] { "encounter","medicalorder","rxpat" }) {
				Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM "+table+" WHERE PatNum="+POut.Long(patient.PatNum)),table);
			}
			//Medical and the smoking window need the imported lists of codes, so their three clicks are read here.
			foreach(string file in new[] { "FormMedical.cs","FormEhrPatientSmoking.cs" }) {
				string source=ReadForm(file);
				foreach((string box,int count) in new[] { ("PIn.DateT(textDateAssessed.Text);",2),("PIn.Date(textDateIntervention.Text);",1) }) {
					Assert.AreEqual(count,System.Text.RegularExpressions.Regex.Matches(source,System.Text.RegularExpressions.Regex.Escape(box)+@"[^\n]*\n\t\t\tif\(\w+\.Year<1880\) \{").Count,file+" "+box);
				}
			}
		}

		///<summary>One that was stored without a date before can still be corrected in its other fields, and gets the date that is typed.</summary>
		[TestMethod]
		public void OneStoredWithoutADate_CanStillBeSaved_AndGetsADateThatIsTyped() {
			Patient patient=Patients.GetPat(NewPatient());
			long provNum=NewProvider("ClinDates");
			long encounterNum=Encounters.Insert(new Encounter { PatNum=patient.PatNum,ProvNum=provNum,CodeValue="D0120",CodeSystem="CDT",Note="" });
			long medicalOrderNum=MedicalOrders.Insert(new MedicalOrder { PatNum=patient.PatNum,ProvNum=provNum,Description="" });
			long rxNum=RxPats.Insert(new RxPat { PatNum=patient.PatNum,Drug="Drug A",Sig="",Disp="10",Refills="0",Notes="",ProvNum=provNum });
			long ehrMeasureEventNum=EhrMeasureEvents.Insert(new EhrMeasureEvent { PatNum=patient.PatNum,EventType=EhrMeasureEventType.TobaccoUseAssessed,MoreInfo="" });
			(Form form,string load,string save,string boxDate,string boxText)[] Open() {
				return new (Form,string,string,string,string)[] {
					(new FormEncounterEdit(Encounters.GetOne(encounterNum)),"FormEncounters_Load","butSave_Click","textDateEnc","textNote"),
					(new FormEhrMedicalOrderRadEdit { MedOrderCur=OpenPmsDentalBusiness.Crud.MedicalOrderCrud.SelectOne(medicalOrderNum) },"FormMedicalOrderRadEdit_Load","butSave_Click","textDateTime","textDescription"),
					(new FormRxEdit(patient,RxPats.GetRx(rxNum)),"FormRxEdit_Load","SaveRx","textDate","textDisp"),
					(new FormEhrMeasureEventEdit(OpenPmsDentalBusiness.Crud.EhrMeasureEventCrud.SelectOne(ehrMeasureEventNum)),"FormEhrMeasureEventEdit_Load","butSave_Click","textDateTime","textMoreInfo") };
			}
			string Stored(string columns) {
				return string.Join(" ",new[] { ("Note","DateEncounter","encounter"),("Description","DateTimeOrder","medicalorder"),("Disp","RxDate","rxpat"),("MoreInfo","DateTEvent","ehrmeasureevent") }
					.Select(x => Scalar("SELECT "+(columns=="date" ? "DATE_FORMAT("+x.Item2+",'%Y-%m-%d')" : x.Item1)+" FROM "+x.Item3+" WHERE PatNum="+POut.Long(patient.PatNum))));
			}
			void SaveAll(string text,string date) {
				Assert.AreEqual("",string.Join(" | ",WindowRig.Run(() => {
					foreach((Form form,string load,string save,string boxDate,string boxText) in Open()) {
						using(form) {
							Load(form,load);
							Assert.AreEqual("",WindowRig.Get<Control>(form,boxDate).Text);
							WindowRig.Get<Control>(form,boxText).Text=text;
							WindowRig.Get<Control>(form,boxDate).Text=date;
							WindowRig.Call(form,save);
						}
					}
				})),"nothing is asked");
			}
			Userod? userodBefore=Security.CurUser;
			long userGroupNum=UserGroupT.CreateUserGroup(Unique("Prescriptions"));
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.RxEdit,NewerDate=DateTime.MinValue });//a prescription's fields are locked without it
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.EhrMeasureEventEdit,NewerDate=DateTime.MinValue });
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			try {
				SaveAll("11","");
				Assert.AreEqual("11 11 11 11",Stored("text"));
				Assert.AreEqual("0001-01-01 0001-01-01 0001-01-01 0001-01-01",Stored("date"));
				SaveAll("12","3/4/2026");
				Assert.AreEqual("12 12 12 12",Stored("text"));
				Assert.AreEqual("2026-03-04 2026-03-04 2026-03-04 2026-03-04",Stored("date"));
			}
			finally {
				Security.CurUser=userodBefore;
			}
		}
		#endregion Dates that are asked for (bug 87)

		#region Allergies (bug 1)
		[TestMethod]
		public void Allergy_WithAHiddenDefinition_KeepsItWhenSaved() {
			long patNum=NewPatient();
			AllergyDefT.CreateAllergyDef("AAA first in the list");
			AllergyDef allergyDef=AllergyDefT.CreateAllergyDef(Unique("Latex"),isHidden:true);
			Allergy allergy=AllergyT.CreateAllergy(patNum,allergyDef.AllergyDefNum,"Rash");
			WindowRig.Run(() => {
				using FormAllergyEdit formAllergyEdit=new FormAllergyEdit { AllergyCur=allergy };
				Load(formAllergyEdit,"FormAllergyEdit_Load");
				WindowRig.Get<Control>(formAllergyEdit,"textReaction").Text="Hives";
				WindowRig.Call(formAllergyEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formAllergyEdit.DialogResult);
			});
			Allergy allergyDb=Allergies.GetAll(patNum,true).Single();
			Assert.AreEqual(allergyDef.AllergyDefNum,allergyDb.AllergyDefNum);
			Assert.AreEqual("Hives",allergyDb.Reaction);
		}

		///<summary>A definition that no longer exists is not replaced by the first one either: Save asks.</summary>
		[TestMethod]
		public void Allergy_WithoutItsDefinition_AsksForOne() {
			long patNum=NewPatient();
			AllergyDefT.CreateAllergyDef("AAA first in the list");
			Allergy allergy=AllergyT.CreateAllergy(patNum,987654321);
			List<string> listMessages=WindowRig.Run(() => {
				using FormAllergyEdit formAllergyEdit=new FormAllergyEdit { AllergyCur=allergy };
				Load(formAllergyEdit,"FormAllergyEdit_Load");
				WindowRig.Call(formAllergyEdit,"butSave_Click");
			});
			StringAssert.Contains(listMessages.Single(),"select an allergy");
			Assert.AreEqual(987654321,Allergies.GetAll(patNum,true).Single().AllergyDefNum);
		}
		#endregion Allergies (bug 1)

		#region Medications (bugs 2, 23, 29)
		private static MedicationPat NewMedicationPat(long patNum,Medication? medication,string descript="",long rxCui=0,DateTime dateStop=default) {
			MedicationPat medicationPat=new MedicationPat { PatNum=patNum,MedicationNum=medication==null ? 0 : medication.MedicationNum,MedDescript=descript,PatNote="",RxCui=rxCui,
				DateStop=dateStop };
			MedicationPats.Insert(medicationPat);
			return medicationPat;
		}

		///<summary>One from eRx that is not in the medication list: the window opens, shows its own description, and keeps it.</summary>
		[TestMethod]
		public void Reconcile_AMedicationNotInTheMedicationList_IsShownAndKept() {
			Patient patient=Patients.GetPat(NewPatient());
			NewMedicationPat(patient.PatNum,null,"From eRx",rxCui:777002);
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=new List<MedicationPat>() };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				Assert.AreEqual("From eRx",WindowRig.Get<GridOD>(formReconcileMedication,"gridMedExisting").ListGridRows[0].Cells[3].Text);
				WindowRig.Call(formReconcileMedication,"butSave_Click");
			});
			Assert.AreEqual(1,MedicationPats.Refresh(patient.PatNum,false).Count);
		}

		///<summary>With and without an RxNorm code, and one that ends later: Save without a change stops none.</summary>
		[TestMethod]
		public void Reconcile_MedicationsKeptInTheList_AreNotStopped() {
			Patient patient=Patients.GetPat(NewPatient());
			NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("Without code")));
			NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("With code"),"777001"),rxCui:777001);
			NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("Ends later")),dateStop:DateTime.Today.AddDays(5));
			Medications.RefreshCache();
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=new List<MedicationPat>() };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				WindowRig.Call(formReconcileMedication,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formReconcileMedication.DialogResult);
			});
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patient.PatNum,true);
			Assert.AreEqual(3,listMedicationPats.Count);
			CollectionAssert.AreEquivalent(new[] { 1,1,DateTime.Today.AddDays(5).Year },listMedicationPats.Select(x => x.DateStop.Year).ToList());
		}

		///<summary>Bug 23 too: stopped as of yesterday, so it is not active today.</summary>
		[TestMethod]
		public void Reconcile_AMedicationRemovedFromTheList_IsStoppedAtOnce() {
			Patient patient=Patients.GetPat(NewPatient());
			MedicationPat medicationPatKept=NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("Kept")));
			MedicationPat medicationPatRemoved=NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("Removed")));
			Medications.RefreshCache();
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=new List<MedicationPat>() };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				WindowRig.Get<List<MedicationPat>>(formReconcileMedication,"_listMedicationPatsReconcile").RemoveAll(x => x.MedicationPatNum==medicationPatRemoved.MedicationPatNum);
				WindowRig.Call(formReconcileMedication,"butSave_Click");
			});
			Assert.AreEqual(_dateYesterday,MedicationPats.GetOne(medicationPatRemoved.MedicationPatNum).DateStop);
			Assert.IsFalse(MedicationPats.IsMedActive(MedicationPats.GetOne(medicationPatRemoved.MedicationPatNum)));
			Assert.AreEqual(medicationPatKept.MedicationPatNum,MedicationPats.Refresh(patient.PatNum,false).Single().MedicationPatNum);
		}

		[TestMethod]
		public void ReconciledList_KeepsByItsRow_ElseByCodeAndMedication() {
			MedicationPat medicationPat=new MedicationPat { MedicationPatNum=5,MedicationNum=7,RxCui=100 };
			MedicationPat medicationPatNoCode=new MedicationPat { MedicationPatNum=6,MedicationNum=8 };
			List<MedicationPat> listReconciled=new List<MedicationPat> { new MedicationPat { MedicationNum=7,RxCui=100 },new MedicationPat { MedicationNum=8 } };
			Assert.IsTrue(MedicationPats.IsInReconciledList(medicationPat,listReconciled));
			Assert.IsFalse(MedicationPats.IsInReconciledList(medicationPatNoCode,listReconciled),"No code is not a code they share.");
			Assert.IsTrue(MedicationPats.IsInReconciledList(medicationPatNoCode,new List<MedicationPat> { medicationPatNoCode.Clone() }));
			Assert.IsFalse(MedicationPats.IsInReconciledList(medicationPat,new List<MedicationPat> { new MedicationPat { MedicationNum=9,RxCui=100 } }));
		}

		[TestMethod]
		public void MedicationImport_IsADuplicateOnlyOfOneRow() {
			string nameA=Unique("Alpha");
			string nameB=Unique("Beta");
			Medication medicationA=MedicationT.CreateMedication(nameA,"777101",isGeneric:true);
			Medication medicationB=MedicationT.CreateMedication(nameB,"777102",isGeneric:true);
			List<Medication> listExisting=new List<Medication> { medicationA,medicationB };
			listExisting.ForEach(x => x.Notes="");
			List<Medication> listImport=new List<Medication> {
				new Medication { MedName=nameA,GenericName=nameB,RxCui=777102,Notes="" },//name, generic and code are each there, on two rows
				new Medication { MedName=nameA,GenericName=nameA,RxCui=777101,Notes="" },//A itself
				new Medication { MedName=nameB,GenericName="",RxCui=777102,Notes="" },//B itself, its generic not named
			};
			Assert.AreEqual(1,MedicationL.ImportMedications(listImport,listExisting));
			Assert.AreEqual("2",Scalar("SELECT COUNT(*) FROM medication WHERE MedName='"+nameA+"'"));
			Assert.AreEqual(medicationB.MedicationNum.ToString(),Scalar("SELECT GenericNum FROM medication WHERE MedName='"+nameA+"' AND RxCui=777102"));
			Assert.AreEqual(0,MedicationL.ImportMedications(new List<Medication> { new Medication { MedName=nameA,GenericName=nameB,RxCui=777102,Notes="" } },listExisting),
				"The one just added.");
		}
		#endregion Medications (bugs 2, 23, 29)

		#region Problem definitions (bugs 3, 4, 6, 18)
		[TestMethod]
		public void ProblemDefinition_WithoutThePermission_CannotBeDeleted() {
			DiseaseDef diseaseDef=DiseaseDefT.CreateDiseaseDef(Unique("Problem"));
			Userod userodWas=Security.CurUser;
			WindowRig.Run(() => {
				Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup(Unique("Clinical group")) });
				try {
					using FormDiseaseDefEdit formDiseaseDefEdit=new FormDiseaseDefEdit(diseaseDef);
					Load(formDiseaseDefEdit,"FormDiseaseDefEdit_Load");
					Assert.IsFalse(WindowRig.Get<OpenPmsDental.UI.Button>(formDiseaseDefEdit,"butDelete").Enabled);
				}
				finally {
					Security.CurUser=userodWas;
				}
				using FormDiseaseDefEdit formDiseaseDefEditAllowed=new FormDiseaseDefEdit(diseaseDef);
				Load(formDiseaseDefEditAllowed,"FormDiseaseDefEdit_Load");
				Assert.IsTrue(WindowRig.Get<OpenPmsDental.UI.Button>(formDiseaseDefEditAllowed,"butDelete").Enabled);
				using FormDiseaseDefEdit formDiseaseDefEditSheet=new FormDiseaseDefEdit(diseaseDef,isSheetField:true);
				Load(formDiseaseDefEditSheet,"FormDiseaseDefEdit_Load");
				Assert.IsFalse(WindowRig.Get<OpenPmsDental.UI.Button>(formDiseaseDefEditSheet,"butDelete").Enabled);
			});
		}

		[TestMethod]
		public void ProblemDefinition_APickedCode_GoesInWithSaveOnly() {
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName="Asthma",ICD9Code="1",Icd10Code="2",SnomedCode="3" };
			WindowRig.Run(() => {
				using FormDiseaseDefEdit formDiseaseDefEdit=new FormDiseaseDefEdit(diseaseDef);
				Load(formDiseaseDefEdit,"FormDiseaseDefEdit_Load");
				WindowRig.Set(formDiseaseDefEdit,"_icd9Code","11");
				WindowRig.Set(formDiseaseDefEdit,"_icd10Code","22");
				WindowRig.Set(formDiseaseDefEdit,"_snomedCode","33");
				Assert.AreEqual("1 2 3",diseaseDef.ICD9Code+" "+diseaseDef.Icd10Code+" "+diseaseDef.SnomedCode);
				WindowRig.Call(formDiseaseDefEdit,"butSave_Click");
				Assert.AreEqual("11 22 33",diseaseDef.ICD9Code+" "+diseaseDef.Icd10Code+" "+diseaseDef.SnomedCode);
			});
		}

		[TestMethod]
		public void Problems_PickedFromAFilteredList_TestsTheCodeOfTheOnePicked() {
			string nameFirst=Unique("AAA");
			string namePicked=Unique("ZZZ");
			DataCore.NonQ("UPDATE diseasedef SET ItemOrder=ItemOrder+1");
			DiseaseDefs.Insert(new DiseaseDef { DiseaseName=nameFirst,ICD9Code="",Icd10Code="",SnomedCode="notacode",ItemOrder=0 });
			DiseaseDefs.Insert(new DiseaseDef { DiseaseName=namePicked,ICD9Code="",Icd10Code="",SnomedCode="",ItemOrder=5000 });
			DiseaseDefs.RefreshCache();
			BoxStop Pick(string name) {
				return BoxlessWindow.Run(() => {
					using FormDiseaseDefs formDiseaseDefs=new FormDiseaseDefs { IsSelectionMode=true };
					Load(formDiseaseDefs,"FormDiseaseDefs_Load");
					Assert.AreEqual(nameFirst,WindowRig.Get<List<DiseaseDef>>(formDiseaseDefs,"_listDiseaseDefs")[0].DiseaseName);
					WindowRig.Get<Control>(formDiseaseDefs,"textDescript").Text=name;
					WindowRig.Call(formDiseaseDefs,"FillGrid");
					GridOD gridMain=WindowRig.Get<GridOD>(formDiseaseDefs,"gridMain");
					Assert.AreEqual(1,gridMain.ListGridRows.Count);
					gridMain.SetSelected(0,true);
					WindowRig.Call(formDiseaseDefs,"butOK_Click");
					Assert.AreEqual(DialogResult.OK,formDiseaseDefs.DialogResult);
				});
			}
			Assert.AreEqual(BoxStop.None,Pick(namePicked),"Its code is fine; the first one's is not asked about.");
			Assert.AreEqual(BoxStop.OtherBox,Pick(nameFirst),"Its own code is not valid.");
		}

		[TestMethod]
		public void PaperlessTechnology_AnUnknownProblem_GoesInTheNoteOnly() {
			long patNum=NewPatient();
			string name=Unique("Problem");
			DiseaseDefT.CreateDiseaseDef(name);
			Assert.AreEqual("Disease: Not in the list, mild\r\n",PaperlessTechnology.ImportProblem(patNum,"Not in the list","mild"));
			Assert.AreEqual(0,Diseases.Refresh(patNum).Count);
			Assert.AreEqual("",PaperlessTechnology.ImportProblem(patNum,name,"mild"));
			Assert.AreEqual("",PaperlessTechnology.ImportProblem(patNum,name,"worse"));
			Assert.AreEqual("mild  worse",Diseases.Refresh(patNum).Single().PatNote);
		}

		///<summary>Problems that came in with the list and one of the patient's own, more rows than the patient has problems.</summary>
		[TestMethod]
		public void ReconcileProblems_AddingBackAProblem_LooksAtTheReconciledList() {
			Patient patient=Patients.GetPat(NewPatient());
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName=Unique("Own"),ICD9Code="",Icd10Code="",SnomedCode=Unique("s") };
			DiseaseDefs.Insert(diseaseDef);
			DiseaseDefs.RefreshCache();
			Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote="" });
			WindowRig.Run(() => {
				using FormReconcileProblem formReconcileProblem=new FormReconcileProblem(patient);
				formReconcileProblem.ListDiseasesNew=new List<Disease> { new Disease { IsNew=true },new Disease { IsNew=true } };
				formReconcileProblem.ListDiseaseDefsNew=new List<DiseaseDef> { new DiseaseDef { DiseaseName="New 1",SnomedCode="n1",IsNew=true },
					new DiseaseDef { DiseaseName="New 2",SnomedCode="n2",IsNew=true } };
				Load(formReconcileProblem,"FormReconcileProblem_Load");
				List<Disease> listReconcile=WindowRig.Get<List<Disease>>(formReconcileProblem,"_listDiseasesReconcile");
				listReconcile.RemoveAll(x => !x.IsNew);
				Assert.AreEqual(2,listReconcile.Count);
				WindowRig.Get<GridOD>(formReconcileProblem,"gridProbExisting").SetSelected(0,true);
				WindowRig.Call(formReconcileProblem,"butAddExist_Click");
				Assert.AreEqual(3,listReconcile.Count);
			});
		}
		#endregion Problem definitions (bugs 3, 4, 6, 18)

		#region Screenings (bug 12)
		private static OpenPmsDentalBusiness.Screen NewScreen(long screenGroupNum) {
			OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroupNum,ScreenGroupOrder=4,Age=9,Birthdate=new DateTime(2017,3,1),
				Gender=PatientGender.Female,GradeLevel=PatientGrade.Fourth,Comments="First child" };
			Screens.Insert(screen);
			return screen;
		}

		[TestMethod]
		public void Screening_DeleteInANewOne_LeavesTheOneBefore() {
			ScreenGroup screenGroup=new ScreenGroup { Description=Unique("School") };
			ScreenGroups.Insert(screenGroup);
			NewScreen(screenGroup.ScreenGroupNum);
			WindowRig.Run(() => {
				using FormScreenEdit formScreenEdit=new FormScreenEdit { IsNew=true,ScreenGroupCur=screenGroup };
				formScreenEdit.ScreenCur=Screens.GetScreensForGroup(screenGroup.ScreenGroupNum)[0].Copy();//with its number: as the group's window gave it
				Load(formScreenEdit,"FormScreenEdit_Load");
				WindowRig.Call(formScreenEdit,"butDelete_Click");
				Assert.AreEqual(DialogResult.Cancel,formScreenEdit.DialogResult);
			});
			Assert.AreEqual(1,Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Count);
		}

		private static long NewGroup(string county="",string gradeSchool="") {
			return ScreenGroups.Insert(new ScreenGroup { Description=Unique("School"),SGDate=DateTime.Today,ProvName="",County=county,GradeSchool=gradeSchool });
		}

		///<summary>Opens the group's window, does something in it and presses Save.</summary>
		private static List<string> SaveInWindow(long screenGroupNum,DialogResult dialogResult,Action<FormScreenGroupEdit> action) {
			return WindowRig.Run(() => {
				using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(ScreenGroups.GetScreenGroup(screenGroupNum));
				Load(formScreenGroupEdit,"FormScreenGroup_Load");
				action(formScreenGroupEdit);
				WindowRig.Call(formScreenGroupEdit,"butSave_Click");
				Assert.AreEqual(dialogResult,formScreenGroupEdit.DialogResult);
			});
		}

		private static void Type(Form form,string name,string text) {
			WindowRig.Get<TextBoxBase>(form,name).Text=text;
		}

		///<summary>The window wrote back every field as it had opened with it, so what another computer had saved meanwhile was lost.</summary>
		[TestMethod]
		public void ScreeningGroup_WhatAnotherComputerChanged_Stays() {
			long screenGroupNum=NewGroup();
			SaveInWindow(screenGroupNum,DialogResult.OK,form => {
				DataCore.NonQ("UPDATE screengroup SET Description='Third grade',County='Marion' WHERE ScreenGroupNum="+POut.Long(screenGroupNum));//the other computer
				Type(form,"textProvName","Sample, Ann");
			});
			Assert.AreEqual("Third grade|Marion|Sample, Ann",Scalar("SELECT CONCAT_WS('|',Description,County,ProvName) FROM screengroup WHERE ScreenGroupNum="+POut.Long(screenGroupNum)));
			SaveInWindow(screenGroupNum,DialogResult.OK,form => {
				DataCore.NonQ("UPDATE screengroup SET Description='Fourth grade' WHERE ScreenGroupNum="+POut.Long(screenGroupNum));
				Type(form,"textDescription","Fifth grade");
			});
			Assert.AreEqual("Fifth grade",ScreenGroups.GetScreenGroup(screenGroupNum).Description,"Both changed it: the last save counts.");
		}

		///<summary>A county and a school that are not in the lists any more were emptied by any save.</summary>
		[TestMethod]
		public void ScreeningGroup_ACountyAndASchoolThatAreGone_Stay() {
			long screenGroupNum=NewGroup(county:"Former county",gradeSchool:"Former school");
			SaveInWindow(screenGroupNum,DialogResult.OK,form => Type(form,"textDescription","Third grade"));
			Assert.AreEqual("Third grade|Former county|Former school",
				Scalar("SELECT CONCAT_WS('|',Description,County,GradeSchool) FROM screengroup WHERE ScreenGroupNum="+POut.Long(screenGroupNum)));
			SaveInWindow(screenGroupNum,DialogResult.OK,form => WindowRig.CallWith(form,"comboGradeSchool_KeyDown",new KeyEventArgs(Keys.Delete)));
			Assert.AreEqual("",ScreenGroups.GetScreenGroup(screenGroupNum).GradeSchool,"The window shows it, so it can be taken away.");
		}

		///<summary>Save closed the window as if all was well, and left the patients that it had added without a group.</summary>
		[TestMethod]
		public void ScreeningGroup_DeletedOnAnotherComputer_IsSaid_AndNothingIsSaved() {
			long screenGroupNum=NewGroup();
			List<string> listMessages=SaveInWindow(screenGroupNum,DialogResult.None,form => {
				WindowRig.Get<List<ScreenPat>>(form,"_listScreenPats").Add(new ScreenPat { PatNum=NewPatient(),ScreenGroupNum=screenGroupNum });
				DataCore.NonQ("DELETE FROM screengroup WHERE ScreenGroupNum="+POut.Long(screenGroupNum));
			});
			StringAssert.Contains(string.Join("|",listMessages),"This screening group was deleted on another computer.");
			Assert.AreEqual(0,ScreenPats.GetForScreenGroup(screenGroupNum).Count);
		}

		///<summary>The database puts a new row in the place of a deleted one, and the children were screened in that order.</summary>
		[TestMethod]
		public void ScreeningGroup_ItsPatients_AreInTheOrderTheyWereAdded() {
			long screenGroupNum=ScreenGroups.Insert(new ScreenGroup { Description=Unique("School") });
			List<long> listScreenPatNums=new List<long>();
			for(int i=0;i<3;i++) {
				listScreenPatNums.Add(ScreenPats.Insert(new ScreenPat { PatNum=NewPatient(),ScreenGroupNum=screenGroupNum }));
			}
			DataCore.NonQ("DELETE FROM screenpat WHERE ScreenPatNum="+POut.Long(listScreenPatNums[0]));
			listScreenPatNums.RemoveAt(0);
			listScreenPatNums.Add(ScreenPats.Insert(new ScreenPat { PatNum=NewPatient(),ScreenGroupNum=screenGroupNum }));
			CollectionAssert.AreEqual(listScreenPatNums,ScreenPats.GetForScreenGroup(screenGroupNum).Select(x => x.ScreenPatNum).ToList());
		}

		[TestMethod]
		public void Screening_TheNextOne_HasOnlyTheGradeAndTheAgeOfTheOneBefore_OrThePatientsOwnData() {
			OpenPmsDentalBusiness.Screen screenBefore=NewScreen(1);
			screenBefore.Urgency=TreatmentUrgency.Urgent;
			screenBefore.RaceOld=PatientRaceOld.White;
			screenBefore.HasCaries=screenBefore.NeedsSealants=screenBefore.CariesExperience=screenBefore.EarlyChildCaries=screenBefore.ExistingSealants=screenBefore.MissingAllTeeth=YN.Yes;
			screenBefore.ScreenPatNum=7;
			screenBefore.SheetNum=8;
			OpenPmsDentalBusiness.Screen screen=Screens.CreateNext(new List<OpenPmsDentalBusiness.Screen> { screenBefore });
			Assert.AreEqual(0,screen.ScreenNum);
			Assert.AreEqual(5,screen.ScreenGroupOrder);
			Assert.AreEqual(4,screenBefore.ScreenGroupOrder);
			Assert.AreEqual(1,screen.ScreenGroupNum);
			Assert.AreEqual(PatientGrade.Fourth,screen.GradeLevel);
			Assert.AreEqual(9,screen.Age);
			Assert.IsTrue(string.IsNullOrEmpty(screen.Comments),screen.Comments);
			Assert.AreEqual(DateTime.MinValue,screen.Birthdate);
			Assert.AreEqual("Unknown Unknown Unknown",screen.Gender+" "+screen.RaceOld+" "+screen.Urgency);
			foreach(YN yN in new[] { screen.HasCaries,screen.NeedsSealants,screen.CariesExperience,screen.EarlyChildCaries,screen.ExistingSealants,screen.MissingAllTeeth }) {
				Assert.AreEqual(YN.Unknown,yN,"A finding of the person before.");
			}
			Assert.AreEqual(0,screen.ScreenPatNum+screen.SheetNum);
			Screens.SetFromPatient(screen,new Patient { Gender=PatientGender.Male,GradeLevel=PatientGrade.First });
			Assert.AreEqual(0,screen.Age,"Not the last child's.");
			Assert.AreEqual(DateTime.MinValue,screen.Birthdate);
			Assert.AreEqual(PatientGrade.First,screen.GradeLevel);
			Screens.SetFromPatient(screen,new Patient { Birthdate=DateTime.Today.AddYears(-8) });
			Assert.AreEqual(8,screen.Age);
			Assert.AreEqual(PatientGrade.Unknown,screen.GradeLevel);
			Assert.AreEqual(1,Screens.CreateNext(new List<OpenPmsDentalBusiness.Screen>()).ScreenGroupOrder);
		}

		///<summary>The next child's sheet begins as the layout has it, but for the grade and the age.</summary>
		[TestMethod]
		public void ScreeningSheet_TheNextOne_HasOnlyTheGradeAndTheAgeOfTheOneBefore() {
			Sheet MakeSheet(string grade,string age,string comments,string chart) {
				return new Sheet { SheetFields=new List<SheetField> { new SheetField { FieldName="GradeLevel",FieldType=SheetFieldType.ComboBox,FieldValue=grade+";Unknown|First|Fourth" },
					new SheetField { FieldName="Age",FieldType=SheetFieldType.InputField,FieldValue=age },new SheetField { FieldName="Comments",FieldType=SheetFieldType.InputField,FieldValue=comments },
					new SheetField { FieldName="ChartSealantTreatment",FieldType=SheetFieldType.ScreenChart,FieldValue=chart } } };
			}
			Sheet sheetNext=MakeSheet("Unknown","","","");
			Screens.FillNextSheet(sheetNext,MakeSheet("Fourth","9","First child","C"));
			Assert.AreEqual("Fourth;Unknown|First|Fourth/9//",string.Join("/",sheetNext.SheetFields.Select(x => x.FieldValue)));
		}

		///<summary>The next child's sheet, or the sheet changed later: the age is the sheet's, not the one before.</summary>
		[TestMethod]
		public void ScreeningFromASheet_TheAgeIsTheSheets() {
			long screenGroupNum=NewGroup();//its own: number 1 can be another test's group
			OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroupNum };
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.Screening,Parameters=new List<SheetParameter> { new SheetParameter(true,"ScreenGroupNum") { ParamValue=screenGroupNum } } };
			SheetField sheetFieldAge=new SheetField { FieldName="Age",FieldValue="9" };
			SheetField sheetFieldBirthdate=new SheetField { FieldName="Birthdate",FieldValue="" };
			sheet.SheetFields=new List<SheetField> { sheetFieldBirthdate,sheetFieldAge };
			Screens.CreateScreenFromSheet(sheet,screen);
			Assert.AreEqual(9,screen.Age);
			sheetFieldAge.FieldValue="6";
			Screens.CreateScreenFromSheet(sheet,screen);
			Assert.AreEqual(6,Screens.GetOne(screen.ScreenNum).Age);
			sheetFieldAge.FieldValue="";
			sheetFieldBirthdate.FieldValue=DateTime.Today.AddYears(-7).ToShortDateString();
			Screens.CreateScreenFromSheet(sheet,screen);
			Assert.AreEqual(7,Screens.GetOne(screen.ScreenNum).Age);
		}
		#endregion Screenings (bug 12)

		#region Evaluations (bugs 14, 16)
		private static EvaluationDef NewEvaluationDef() {
			EvaluationDef evaluationDef=new EvaluationDef { EvalTitle=Unique("Prep") };
			evaluationDef.GradingScaleNum=GradingScales.Insert(new GradingScale { ScaleType=EnumScaleType.Percentage,Description=Unique("Percent") });
			evaluationDef.SchoolCourseNum=SchoolCourses.Insert(new SchoolCourse { CourseID=Unique("C"),Descript="Course" });
			SchoolCourses.RefreshCache();
			evaluationDef.EvaluationDefNum=EvaluationDefs.Insert(evaluationDef);
			EvaluationCriterionDefs.Insert(new EvaluationCriterionDef { EvaluationDefNum=evaluationDef.EvaluationDefNum,CriterionDescript="Margins",
				GradingScaleNum=evaluationDef.GradingScaleNum });
			return evaluationDef;
		}

		private static long NewProvider(string abbr) {
			long provNum=ProviderT.CreateProvider(abbr);
			Cache.Refresh(InvalidType.Providers);
			return provNum;
		}

		private static Evaluation NewEvaluation(EvaluationDef evaluationDef,long provNum,bool isNew) {
			return new Evaluation { IsNew=isNew,DateEval=DateTime.Today,EvalTitle=evaluationDef.EvalTitle,GradingScaleNum=evaluationDef.GradingScaleNum,InstructNum=provNum,
				SchoolCourseNum=evaluationDef.SchoolCourseNum,StudentNum=provNum,OverallGradeShowing=isNew ? "" : "0" };
		}

		private static string CountEvaluations(EvaluationDef evaluationDef) {
			return Scalar("SELECT COUNT(*) FROM evaluation WHERE EvalTitle='"+evaluationDef.EvalTitle+"'");
		}

		[TestMethod]
		public void Evaluation_CancelledWhenNew_IsNotStored_AndSavedOnceWithItsRows() {
			long provNum=NewProvider("ClinIns");
			EvaluationDef evaluationDef=NewEvaluationDef();
			string countCriterions=Scalar("SELECT COUNT(*) FROM evaluationcriterion");
			WindowRig.Run(() => {
				foreach(bool isSaved in new[] { false,true }) {
					List<EvaluationCriterion> listEvaluationCriterions=new List<EvaluationCriterion> { new EvaluationCriterion { CriterionDescript="Margins",
						GradingScaleNum=evaluationDef.GradingScaleNum,GradeShowing="80",GradeNumber=80,Notes="" } };
					using FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(NewEvaluation(evaluationDef,provNum,isNew:true),listEvaluationCriterions);
					Load(formEvaluationEdit,"FormEvaluationEdit_Load");
					if(!isSaved) {
						WindowRig.Call(formEvaluationEdit,"butDelete_Click");
						Assert.AreEqual(DialogResult.Cancel,formEvaluationEdit.DialogResult);
						Assert.AreEqual("0",CountEvaluations(evaluationDef));
						Assert.AreEqual(countCriterions,Scalar("SELECT COUNT(*) FROM evaluationcriterion"));
						continue;
					}
					WindowRig.Call(formEvaluationEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formEvaluationEdit.DialogResult);
				}
			});
			Assert.AreEqual("1",CountEvaluations(evaluationDef));
			Assert.AreEqual("80",Scalar("SELECT OverallGradeNumber FROM evaluation WHERE EvalTitle='"+evaluationDef.EvalTitle+"'"));
			Assert.AreEqual("80",Scalar("SELECT GradeNumber FROM evaluationcriterion INNER JOIN evaluation USING(EvaluationNum) WHERE EvalTitle='"+evaluationDef.EvalTitle+"'"));
		}

		///<summary>Bug 16 through the list the user picks from: its window is closed without a save.</summary>
		[TestMethod]
		public void Evaluation_PickedAndClosed_IsNotStored() {
			long provNum=NewProvider("ClinIn2");
			EvaluationDef evaluationDef=NewEvaluationDef();
			WindowRig.Run(() => {
				long provNumWas=Security.CurUser.ProvNum;
				Security.CurUser.ProvNum=provNum;
				try {
					using FormEvaluationDefs formEvaluationDefs=new FormEvaluationDefs { IsSelectionMode=true };
					Load(formEvaluationDefs,"FormEvaluationDefs_Load");
					GridOD gridMain=WindowRig.Get<GridOD>(formEvaluationDefs,"gridMain");
					gridMain.SetSelected(gridMain.ListGridRows.ToList().FindIndex(x => x.Cells[1].Text==evaluationDef.EvalTitle),true);
					WindowRig.Call(formEvaluationDefs,"CopyDefToEvaluation");
				}
				finally {
					Security.CurUser.ProvNum=provNumWas;
				}
			});
			Assert.AreEqual("0",CountEvaluations(evaluationDef));
		}

		[TestMethod]
		public void Evaluation_ATypedGradeNumber_IsSaved_AndShownAgain() {
			long provNum=NewProvider("ClinIn3");
			Evaluation evaluation=NewEvaluation(NewEvaluationDef(),provNum,isNew:false);
			Evaluations.Insert(evaluation);
			WindowRig.Run(() => {
				using(FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum))) {
					Load(formEvaluationEdit,"FormEvaluationEdit_Load");
					WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumberOverride").Text="95";
					WindowRig.Call(formEvaluationEdit,"butSave_Click");
				}
				Assert.AreEqual(95,Evaluations.GetOne(evaluation.EvaluationNum).OverallGradeNumber);
				using FormEvaluationEdit formEvaluationEditAgain=new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum));
				Load(formEvaluationEditAgain,"FormEvaluationEdit_Load");
				Assert.AreEqual("95",WindowRig.Get<Control>(formEvaluationEditAgain,"textGradeNumberOverride").Text);
			});
		}

		///<summary>A category is a heading. It counted as a criterion with the grade 0, which pulled the average down, and its points counted as points that could be had.</summary>
		[TestMethod]
		[DataRow(EnumScaleType.Percentage,"85","85")]
		[DataRow(EnumScaleType.PickList,"80","B")]
		[DataRow(EnumScaleType.Weighted,"170","170/200")]
		public void Evaluation_ACategory_IsNoGrade(EnumScaleType scaleType,string number,string showing) {
			long provNum=NewProvider("ClinI"+(int)scaleType);
			EvaluationDef evaluationDef=NewEvaluationDef();
			evaluationDef.GradingScaleNum=GradingScales.Insert(new GradingScale { ScaleType=scaleType,Description=Unique("Scale") });
			foreach((string show,float grade) in new[] { ("A",95f),("B",80f),("F",0f),("D",55f) }) {
				GradingScaleItems.Insert(new GradingScaleItem { GradingScaleNum=evaluationDef.GradingScaleNum,GradeShowing=show,GradeNumber=grade,Description="" });
			}
			Evaluation evaluation=NewEvaluation(evaluationDef,provNum,isNew:false);
			List<EvaluationCriterion> listEvaluationCriterions=new[] { (true,0f),(false,80f),(false,90f) }.Select(x => new EvaluationCriterion { CriterionDescript="Row",IsCategoryName=x.Item1,
				GradingScaleNum=evaluation.GradingScaleNum,GradeNumber=x.Item2,GradeShowing=x.Item2.ToString(),Notes="",MaxPointsPoss=100 }).ToList();
			Evaluations.InsertWithCriterions(evaluation,listEvaluationCriterions);
			WindowRig.Run(() => {
				using FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum));
				Load(formEvaluationEdit,"FormEvaluationEdit_Load");
				Assert.AreEqual(number+" "+showing,WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumber").Text+" "+WindowRig.Get<Control>(formEvaluationEdit,"textGradeShowing").Text);
			});
		}

		///<summary>PARITY-WEB: the program stored the notes of an evaluation and had no field for them.</summary>
		[TestMethod]
		public void Evaluation_ItsNotes_AreShownAndSaved() {
			long provNum=NewProvider("ClinIn5");
			Evaluation evaluation=NewEvaluation(NewEvaluationDef(),provNum,isNew:false);
			evaluation.Notes="Good margins";
			Evaluations.Insert(evaluation);
			WindowRig.Run(() => {
				using FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum));
				Load(formEvaluationEdit,"FormEvaluationEdit_Load");
				Control textNotes=WindowRig.Get<Control>(formEvaluationEdit,"textNotes");
				Assert.AreEqual("Good margins",textNotes.Text);
				textNotes.Text="Good margins\r\nSlow start";
				WindowRig.Call(formEvaluationEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formEvaluationEdit.DialogResult);
			});
			Assert.AreEqual("Good margins\r\nSlow start",Evaluations.GetOne(evaluation.EvaluationNum).Notes);
		}

		///<summary>The database rounds a grade like 83.33333: that is not a grade somebody typed, so it goes on following the criteria.</summary>
		[TestMethod]
		public void Evaluation_AGradeTheDatabaseRounded_IsNoTypedGrade() {
			long provNum=NewProvider("ClinIn4");
			Evaluation evaluation=NewEvaluation(NewEvaluationDef(),provNum,isNew:false);
			List<EvaluationCriterion> listEvaluationCriterions=new[] { 80f,85f,85f }.Select(x => new EvaluationCriterion { CriterionDescript="Row",
				GradingScaleNum=evaluation.GradingScaleNum,GradeNumber=x,GradeShowing=x.ToString(),Notes="" }).ToList();
			Evaluations.InsertWithCriterions(evaluation,listEvaluationCriterions);
			WindowRig.Run(() => {
				for(int i=0;i<2;i++) {
					using FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum));
					Load(formEvaluationEdit,"FormEvaluationEdit_Load");
					WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumberOverride").Text=i==0 ? "" : WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumberOverride").Text;
					Assert.AreEqual("",WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumberOverride").Text);
					WindowRig.Call(formEvaluationEdit,"butSave_Click");
				}
			});
			Assert.AreEqual(83.33333f,Evaluations.GetOne(evaluation.EvaluationNum).OverallGradeNumber,0.001f);
			Assert.IsTrue(Evaluations.IsGradeNumberOverridden(83.33333f,83.4f));
			Assert.IsTrue(Evaluations.IsGradeNumberOverridden(0,1));
		}
		#endregion Evaluations (bugs 14, 16)

		#region Labs and amendments (bugs 19, 21)
		[TestMethod]
		public void Lab_OnlyAnOlderResultIsRefused() {
			Assert.IsTrue(EhrLabs.IsOlderResult("20260301100000-0800","20260302100000-0800"));
			Assert.IsFalse(EhrLabs.IsOlderResult("20260302100000-0800","20260301100000-0800"));
			Assert.IsFalse(EhrLabs.IsOlderResult("20260301100000-0800","20260301100000-0800"),"The same one again.");
			Assert.IsFalse(EhrLabs.IsOlderResult("20260301080000-0800","20260301100000-0500"),"An hour later, in another time zone.");
			Assert.IsTrue(EhrLabs.IsOlderResult("20260228","20260301100000.1234-0800"));
			Assert.IsFalse(EhrLabs.IsOlderResult("202604","20260301100000"));
			Assert.IsTrue(EhrLabs.IsOlderResult("","20260301"));
			Assert.IsFalse(EhrLabs.IsOlderResult("20260301",""));
			Assert.IsFalse(EhrLabs.IsOlderResult(null!,null!));
			Assert.IsFalse(EhrLabs.IsOlderResult("20269999","20260301"),"Not a date: as text.");
		}

		///<summary>The numbers come from the lab's message and are values, not SQL.</summary>
		[TestMethod]
		public void Lab_ItsNumberIsAValue() {
			string root=Unique("root");
			EhrLab ehrLab=new EhrLab { PatNum=1,PlacerOrderNum="O'Neil 1",PlacerOrderUniversalID=root };
			EhrLabs.Insert(ehrLab);
			Assert.AreEqual(ehrLab.EhrLabNum,EhrLabs.GetByGUID(root,"O'Neil 1").EhrLabNum);
			Assert.IsNull(EhrLabs.GetByGUID(root,"x' OR '1'='1"));
		}

		[TestMethod]
		public void Amendment_TheDatesFilledInByThemselves_AreKept() {
			DateTime dateTimeNow=new DateTime(2026,12,22,9,30,0);
			DateTime dateTimeTyped=new DateTime(2026,12,1);
			EhrAmendment ehrAmendment=new EhrAmendment { IsNew=true };
			EhrAmendments.SetStatusAndDates(ehrAmendment,YN.Unknown,DateTime.MinValue,DateTime.MinValue,dateTimeNow);
			Assert.AreEqual((dateTimeNow,DateTime.MinValue,YN.Unknown),(ehrAmendment.DateTRequest,ehrAmendment.DateTAcceptDeny,ehrAmendment.IsAccepted));
			ehrAmendment.IsNew=false;
			EhrAmendments.SetStatusAndDates(ehrAmendment,YN.Yes,dateTimeTyped,DateTime.MinValue,dateTimeNow);
			Assert.AreEqual((dateTimeTyped,dateTimeNow,YN.Yes),(ehrAmendment.DateTRequest,ehrAmendment.DateTAcceptDeny,ehrAmendment.IsAccepted));
			EhrAmendments.SetStatusAndDates(ehrAmendment,YN.No,dateTimeTyped,dateTimeTyped,dateTimeNow);
			Assert.AreEqual(dateTimeTyped,ehrAmendment.DateTAcceptDeny,"What was typed goes first.");
			EhrAmendments.SetStatusAndDates(ehrAmendment,YN.No,DateTime.MinValue,DateTime.MinValue,dateTimeNow);
			Assert.AreEqual((DateTime.MinValue,DateTime.MinValue),(ehrAmendment.DateTRequest,ehrAmendment.DateTAcceptDeny),"Cleared by the user, nothing new.");
		}

		[TestMethod]
		public void AmendmentWindow_ANewOne_GetsItsRequestDate() {
			EhrAmendment ehrAmendment=new EhrAmendment { PatNum=NewPatient(),IsNew=true };
			EhrAmendments.Insert(ehrAmendment);
			WindowRig.Run(() => {
				using FormEhrAmendmentEdit formEhrAmendmentEdit=new FormEhrAmendmentEdit(ehrAmendment);
				Load(formEhrAmendmentEdit,"FormEhrAmendmentEdit_Load");
				WindowRig.Get<System.Windows.Forms.ComboBox>(formEhrAmendmentEdit,"comboSource").SelectedIndex=0;
				WindowRig.Get<Control>(formEhrAmendmentEdit,"textSourceName").Text="Example";
				WindowRig.Get<Control>(formEhrAmendmentEdit,"textDescription").Text="Change";
				WindowRig.Call(formEhrAmendmentEdit,"butSave_Click");
			});
			Assert.AreEqual(DateTime.Today,EhrAmendments.GetOne(ehrAmendment.EhrAmendmentNum).DateTRequest.Date);
		}
		#endregion Labs and amendments (bugs 19, 21)

		#region Orthodontic chart (bugs 28, 54)
		///<summary>A trigger notes who holds the chart at the moment the cell is written.</summary>
		[TestMethod]
		public void OrthoChart_Save_WritesBeforeTheLockIsGivenBack() {
			long patNum=NewPatient();
			DataCore.NonQ("CREATE TABLE clinicallock (UserNum bigint NOT NULL) ENGINE=MyISAM");
			DataCore.NonQ("CREATE TRIGGER clinicallock_ins BEFORE INSERT ON orthochart FOR EACH ROW INSERT INTO clinicallock SELECT UserNumOrthoLocked FROM patientnote WHERE PatNum="
				+patNum);
			try {
				WindowRig.Run(() => {
					using FormOrthoChart formOrthoChart=new FormOrthoChart(Patients.GetPat(patNum));
					Load(formOrthoChart,"FormOrthoChart_Load");
					WindowRig.Set(formOrthoChart,"_listDisplayFieldsOrth",new List<DisplayField> { new DisplayField { Description="Bite" } });
					OrthoChartRow orthoChartRow=WindowRig.Get<List<OrthoChartRow>>(formOrthoChart,"_listOrthoChartRows").Single();
					orthoChartRow.ListOrthoCharts=new List<OrthoChart> { new OrthoChart { PatNum=patNum,OrthoChartRowNum=orthoChartRow.OrthoChartRowNum,FieldName="Bite",
						FieldValue="Closed",DateService=DateTime.Today } };
					WindowRig.Set(formOrthoChart,"_hasChanged",true);
					WindowRig.Call(formOrthoChart,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formOrthoChart.DialogResult);
				});
				Assert.AreEqual(Security.CurUser.UserNum.ToString(),Scalar("SELECT UserNum FROM clinicallock"));
				Assert.AreEqual(0,PatientNotes.GetUserNumOrthoLocked(patNum));
			}
			finally {
				DataCore.NonQ("DROP TRIGGER IF EXISTS clinicallock_ins");
				DataCore.NonQ("DROP TABLE clinicallock");
			}
		}

		///<summary>Two rows of one day, the first unsigned, the second signed, each entered by the signed-in user or by another person. The signed-in user has Ortho Chart Edit (same user,
		///signed) alone. actionBefore runs once the window shows them; then the second row's cell is changed. Returns the second row and what was shown.</summary>
		private static (OrthoChartRow orthoChartRow,List<string> listMessages) ChangeTheSecondRow(bool isFirstMine,bool isSecondMine,Action<FormOrthoChart,long> actionBefore) {
			long patNum=NewPatient();
			Userod? userodBefore=Security.CurUser;
			long userGroupNum=UserGroupT.CreateUserGroup(Unique("Ortho"));
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.OrthoChartEditUser,NewerDate=DateTime.MinValue });
			GroupPermissions.RefreshCache();
			Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			long userNumOther=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum }).UserNum;
			string column=Unique("Wire");
			List<long> listDisplayFieldNums=new List<long> {
				DisplayFields.Insert(new DisplayField { Category=DisplayFieldCategory.OrthoChart,Description=column,InternalName="",ColumnWidth=100 }),
				DisplayFields.Insert(new DisplayField { Category=DisplayFieldCategory.OrthoChart,Description=Unique("Sig"),InternalName="Signature",ColumnWidth=100,ItemOrder=1 }) };
			long orthoChartTabNum=OrthoChartTabs.GetDeepCopy(true)[0].OrthoChartTabNum;
			OrthoChartTabLinks.Sync(OrthoChartTabLinks.GetDeepCopy().Concat(listDisplayFieldNums.Select((x,i) =>
				new OrthoChartTabLink { OrthoChartTabNum=orthoChartTabNum,DisplayFieldNum=x,ItemOrder=i })).ToList(),OrthoChartTabLinks.GetDeepCopy());
			Cache.Refresh(InvalidType.DisplayFields,InvalidType.OrthoChartTabs);
			foreach((long userNum,string signature) in new[] { (isFirstMine ? userod.UserNum : userNumOther,""),(isSecondMine ? userod.UserNum : userNumOther,"0:synthetic") }) {
				OrthoChartRow orthoChartRowNew=new OrthoChartRow { PatNum=patNum,DateTimeService=_dateYesterday,UserNum=userNum,Signature=signature };
				orthoChartRowNew.OrthoChartRowNum=OrthoChartRows.Insert(orthoChartRowNew);
				OrthoCharts.Insert(new OrthoChart { PatNum=patNum,OrthoChartRowNum=orthoChartRowNew.OrthoChartRowNum,FieldName=column,FieldValue="14",DateService=_dateYesterday });
			}
			Security.CurUser=userod;
			try {
				OrthoChartRow orthoChartRow=new OrthoChartRow();
				List<string> listMessages=WindowRig.Run(() => {
					using FormOrthoChart formOrthoChart=new FormOrthoChart(Patients.GetPat(patNum));
					Load(formOrthoChart,"FormOrthoChart_Load");
					GridOD gridOD=WindowRig.Get<GridOD>(formOrthoChart,"gridMain");
					int idxRow=gridOD.ListGridRows.FindIndex(x => ((OrthoChartRow)x.Tag).Signature!="");
					orthoChartRow=(OrthoChartRow)gridOD.ListGridRows[idxRow].Tag;
					Assert.AreEqual(1,idxRow,"The signed row is the second of its day.");
					actionBefore(formOrthoChart,userNumOther);
					gridOD.ListGridRows[idxRow].Cells[1].Text="18";
					typeof(FormOrthoChart).GetMethod("gridMain_CellLeave",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
						.Invoke(formOrthoChart,new object?[] { null,new ODGridClickEventArgs(1,idxRow,MouseButtons.None) });
				});
				return (orthoChartRow,listMessages);
			}
			finally {
				Security.CurUser=userodBefore;
				DataCore.NonQ("DELETE FROM displayfield WHERE DisplayFieldNum IN ("+string.Join(",",listDisplayFieldNums)+")");
				DataCore.NonQ("DELETE FROM orthocharttablink WHERE DisplayFieldNum IN ("+string.Join(",",listDisplayFieldNums)+")");
				Cache.Refresh(InvalidType.DisplayFields,InvalidType.OrthoChartTabs);
			}
		}

		///<summary>Bug 54: the first row of a day answered for all of them.</summary>
		[TestMethod]
		public void OrthoChart_ARowAnotherPersonSigned_IsNotChanged_WhateverTheFirstRowOfTheDayIs() {
			foreach(bool isFirstMine in new[] { true,false }) {
				(OrthoChartRow orthoChartRow,List<string> listMessages)=ChangeTheSecondRow(isFirstMine,isSecondMine:false,(formOrthoChart,userNumOther) => { });
				Assert.AreEqual("14",orthoChartRow.ListOrthoCharts.Single().FieldValue);
				Assert.AreEqual("0:synthetic",orthoChartRow.Signature);
				StringAssert.Contains(listMessages.Single(),"You need either Ortho Chart Edit (full)");
			}
		}

		///<summary>Bug 54: the answer was kept for the life of the window, also after Change User.</summary>
		[TestMethod]
		public void OrthoChart_AfterChangeUser_ARowTheFirstUserSigned_IsNotChanged() {
			(OrthoChartRow orthoChartRow,List<string> listMessages)=ChangeTheSecondRow(isFirstMine:true,isSecondMine:true,(formOrthoChart,userNumOther) =>
				WindowRig.Set(formOrthoChart,"_userodCurUser",Userods.GetUser(userNumOther)));
			Assert.AreEqual("14",orthoChartRow.ListOrthoCharts.Single().FieldValue);
			Assert.AreEqual("0:synthetic",orthoChartRow.Signature);
			StringAssert.Contains(listMessages.Single(),"You need either Ortho Chart Edit (full)");
		}

		///<summary>What was right stays: the user's own signed row is changed, which takes its signature off.</summary>
		[TestMethod]
		public void OrthoChart_TheUsersOwnSignedRow_IsChanged() {
			(OrthoChartRow orthoChartRow,List<string> listMessages)=ChangeTheSecondRow(isFirstMine:false,isSecondMine:true,(formOrthoChart,userNumOther) => { });
			Assert.AreEqual("18",orthoChartRow.ListOrthoCharts.Single().FieldValue);
			Assert.AreEqual(0,listMessages.Count);
		}
		#endregion Orthodontic chart (bugs 28, 54)

		#region Imports and prescriptions (bugs 23, 24, 25)
		private static EForm NewEForm(long patNum,string allergy,string problem) {
			return new EForm { PatNum=patNum,ListEFormFields=new List<EFormField> {
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="allergy:"+allergy,ValueString="X",ValueLabel="" },
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="allergy:"+allergy+" not checked",ValueString="",ValueLabel="" },
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="problem:"+problem,ValueString="X",ValueLabel="" } } };
		}

		///<summary>Neither looking nor the import adds a name to the practice's lists: it goes in as Other, in the patient's words. Only a tick in Add to List adds it (FormImportStopsDbTests).</summary>
		[TestMethod]
		public void EFormImport_AMissingDefinition_IsNotAddedByItself() {
			EnsureOther();
			long patNum=NewPatient();
			string allergy=Unique("Allergy");
			string problem=Unique("Problem");
			string Counts() {
				return Scalar("SELECT COUNT(*) FROM allergydef WHERE Description LIKE '"+allergy+"%'")+" "+Scalar("SELECT COUNT(*) FROM diseasedef WHERE DiseaseName='"+problem+"'");
			}
			WindowRig.Run(() => {
				using(FormSheetImport formSheetImport=new FormSheetImport { EFormCur=NewEForm(patNum,allergy,problem) }) {
					Load(formSheetImport,"FormSheetImport_Load");
				}
				Assert.AreEqual("0 0",Counts());
				using(FormSheetImport formSheetImport=new FormSheetImport { EFormCur=NewEForm(patNum,allergy,problem) }) {
					Load(formSheetImport,"FormSheetImport_Load");
					WindowRig.Call(formSheetImport,"butImport_Click");
				}
				Assert.AreEqual("0 0",Counts());
			});
			Allergy allergyAdded=Allergies.GetAll(patNum,false).Single();
			Assert.AreEqual("Other "+allergy,AllergyDefs.GetDescription(allergyAdded.AllergyDefNum)+" "+allergyAdded.Reaction);
			Disease diseaseAdded=Diseases.Refresh(patNum).Single();
			Assert.AreEqual("Other "+problem,DiseaseDefs.GetName(diseaseAdded.DiseaseDefNum)+" "+diseaseAdded.PatNote);
		}

		[TestMethod]
		public void StoppedMedication_IsNotActiveToday_AndOnlyItsStopDateIsWritten() {
			long patNum=NewPatient();
			MedicationPat medicationPat=NewMedicationPat(patNum,MedicationT.CreateMedication(Unique("Med")));
			DataCore.NonQ("UPDATE medicationpat SET PatNote='Changed since' WHERE MedicationPatNum="+medicationPat.MedicationPatNum);
			MedicationPats.Discontinue(medicationPat);
			MedicationPat medicationPatDb=MedicationPats.GetOne(medicationPat.MedicationPatNum);
			Assert.IsFalse(MedicationPats.IsMedActive(medicationPatDb));
			Assert.AreEqual(_dateYesterday,medicationPatDb.DateStop);
			Assert.AreEqual("Changed since",medicationPatDb.PatNote);
			Assert.AreEqual(0,MedicationPats.Refresh(patNum,false).Count);
		}

		///<summary>SILENT-READS: the medication is stored and can't be tied to its prescription. Before, nothing was said, the medication never reached eRx, and the next save added it again.</summary>
		[TestMethod]
		public void Prescription_WhoseMedicationCannotBeStored_IsSaid_AndTheNextSaveAddsItOnce() {
			long provNum=NewProvider("ClinRxMed");
			Patient patient=Patients.GetPat(NewPatient());
			RxPat rxPat=new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today,Drug="Drug A",Sig="",Disp="10",Refills="0",Notes="",ProvNum=provNum };
			string Count(string table) {
				return Scalar("SELECT COUNT(*) FROM "+table+" WHERE PatNum="+patient.PatNum);
			}
			List<string> listMessages=WindowRig.Run(() => {
				using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { IsNew=true,RxDefNum=1 };
				object? Save() => typeof(FormRxEdit).GetMethod("SaveRx",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formRxEdit,null);
				Load(formRxEdit,"FormRxEdit_Load");
				DataCore.NonQ("CREATE TRIGGER notstoredmedication BEFORE UPDATE ON medicationpat FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='refused by the test'");
				try {
					Assert.AreEqual(false,Save());
				}
				finally {
					DataCore.NonQ("DROP TRIGGER notstoredmedication");
				}
				Assert.AreEqual("1 0",Count("rxpat")+" "+Count("medicationpat"));
				Assert.AreEqual(true,Save());
				Assert.AreEqual(true,Save());
			});
			Assert.AreEqual("1 1",Count("rxpat")+" "+Count("medicationpat"),string.Join("\n",listMessages));
			Assert.AreEqual(Scalar("SELECT ErxGuid FROM rxpat WHERE PatNum="+patient.PatNum),Scalar("SELECT ErxGuid FROM medicationpat WHERE PatNum="+patient.PatNum));
			Assert.AreNotEqual("",Scalar("SELECT ErxGuid FROM rxpat WHERE PatNum="+patient.PatNum));
		}

		///<summary>SILENT-READS: the problems in use are all of them or an error, never the ones that could be looked up.</summary>
		[TestMethod]
		public void ProblemsInUse_WhenTheDatabaseFails_AreNotNone() {
			DataCore.NonQ("RENAME TABLE disease TO disease_notstored");
			try {
				Exception? exception=null;
				try {
					DiseaseDefs.ValidateDeleteList();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception);
			}
			finally {
				DataCore.NonQ("RENAME TABLE disease_notstored TO disease");
			}
		}

		///<summary>Printing the patient instructions saves; Save after it finds nothing changed, or logs what changed since.</summary>
		[TestMethod]
		public void Prescription_SavedAgain_LogsFromWhatWasSavedLast() {
			long provNum=NewProvider("ClinRx");
			Patient patient=Patients.GetPat(NewPatient());
			RxPat rxPat=new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today,Drug="Drug A",Sig="",Disp="10",Refills="0",Notes="",ProvNum=provNum };
			string CountEdits() {
				return Scalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+(int)EnumPermType.RxEdit+" AND PatNum="+patient.PatNum);
			}
			WindowRig.Run(() => {
				using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { IsNew=true };
				Load(formRxEdit,"FormRxEdit_Load");
				WindowRig.Call(formRxEdit,"SaveRx");
				Assert.AreNotEqual(0,rxPat.RxNum);
				WindowRig.Call(formRxEdit,"SaveRx");
				Assert.AreEqual("0",CountEdits());
				WindowRig.Get<Control>(formRxEdit,"textDisp").Text="20";
				WindowRig.Call(formRxEdit,"SaveRx");
			});
			Assert.AreEqual("1",CountEdits());
			string logText=Scalar("SELECT LogText FROM securitylog WHERE PermType="+(int)EnumPermType.RxEdit+" AND PatNum="+patient.PatNum);
			StringAssert.StartsWith(logText,"FROM("+DateTime.Today.ToShortDateString()+",Drug A,");
			StringAssert.Contains(logText,",10,0)");
		}
		#endregion Imports and prescriptions (bugs 23, 24, 25)

		#region Wrong and missing records (bugs 43, 44, 46, 47, 48, 56, 58)
		///<summary>Bug 43: it became the first medication that has no code either.</summary>
		[TestMethod]
		public void Reconcile_AMedicationWithoutACode_IsFoundByItsName_ElseAdded() {
			Patient patient=Patients.GetPat(NewPatient());
			MedicationT.CreateMedication(Unique("AAA another without a code"));
			Medication medicationSame=MedicationT.CreateMedication(Unique("Listed"));
			string nameNew=Unique("Not listed");
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=new List<MedicationPat> {
					new MedicationPat { PatNum=patient.PatNum,MedDescript=medicationSame.MedName.ToUpper(),PatNote="",IsNew=true },
					new MedicationPat { PatNum=patient.PatNum,MedDescript=nameNew,PatNote="",IsNew=true } } };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				WindowRig.Call(formReconcileMedication,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formReconcileMedication.DialogResult);
			});
			Medications.RefreshCache();
			CollectionAssert.AreEquivalent(new[] { medicationSame.MedName,nameNew },
				MedicationPats.Refresh(patient.PatNum,true).Select(x => Medications.GetMedication(x.MedicationNum).MedName).ToList());
		}

		///<summary>Bug 58: without a code it was taken for any other one without a code, and left out of the list the window proposes.</summary>
		[TestMethod]
		public void Reconcile_WhatComesWithoutACode_IsProposed_UnlessThePatientHasItByName() {
			Patient patient=Patients.GetPat(NewPatient());
			NewMedicationPat(patient.PatNum,null,"Own medication");
			AllergyT.CreateAllergy(patient.PatNum,AllergyDefT.CreateAllergyDef("Own allergy").AllergyDefNum,"");
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName="Own problem",ICD9Code="",Icd10Code="",SnomedCode="" };
			DiseaseDefs.Insert(diseaseDef);
			DiseaseDefs.RefreshCache();
			Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote="",ProbStatus=ProblemStatus.Active });
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=new[] { "OWN MEDICATION","New medication" }
					.Select(x => new MedicationPat { PatNum=patient.PatNum,MedDescript=x,PatNote="",IsNew=true }).ToList() };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				List<MedicationPat> listMedicationPats=WindowRig.Get<List<MedicationPat>>(formReconcileMedication,"_listMedicationPatsReconcile");
				CollectionAssert.AreEqual(new[] { "Own medication","New medication" },listMedicationPats.Select(x => x.MedDescript).ToList());
				WindowRig.Get<GridOD>(formReconcileMedication,"gridMedReconcile").SetSelected(0,true);
				WindowRig.Call(formReconcileMedication,"butRemoveRec_Click");
				Assert.AreEqual(1,listMedicationPats.Count);
				WindowRig.Get<GridOD>(formReconcileMedication,"gridMedExisting").SetSelected(0,true);
				WindowRig.Call(formReconcileMedication,"butAddExist_Click");
				Assert.AreEqual(2,listMedicationPats.Count,"One that is not in the medication list is put back.");
				using FormReconcileAllergy formReconcileAllergy=new FormReconcileAllergy(patient) { ListAllergiesNew=new List<Allergy> { new Allergy { IsNew=true },new Allergy { IsNew=true } },
					ListAllergyDefsNew=new List<AllergyDef> { new AllergyDef { Description="OWN ALLERGY" },new AllergyDef { Description="New allergy" } } };
				Load(formReconcileAllergy,"FormReconcileAllergy_Load");
				List<Allergy> listAllergies=WindowRig.Get<List<Allergy>>(formReconcileAllergy,"_listAllergiesReconcile");
				Assert.IsFalse(listAllergies.Contains(formReconcileAllergy.ListAllergiesNew[0]));
				Assert.IsTrue(listAllergies.Contains(formReconcileAllergy.ListAllergiesNew[1]));
				WindowRig.Get<GridOD>(formReconcileAllergy,"gridAllergyReconcile").SetSelected(0,true);
				WindowRig.Call(formReconcileAllergy,"butRemoveRec_Click");
				Assert.AreEqual(1,listAllergies.Count);
				WindowRig.Get<GridOD>(formReconcileAllergy,"gridAllergyExisting").SetSelected(0,true);
				WindowRig.Call(formReconcileAllergy,"butAddExist_Click");
				Assert.AreEqual(2,listAllergies.Count,"One without a medication is put back.");
				using FormReconcileProblem formReconcileProblem=new FormReconcileProblem(patient) { ListDiseasesNew=new List<Disease> { new Disease { IsNew=true },new Disease { IsNew=true } },
					ListDiseaseDefsNew=new List<DiseaseDef> { new DiseaseDef { DiseaseName="OWN PROBLEM",SnomedCode="" },new DiseaseDef { DiseaseName="New problem",SnomedCode="" } } };
				Load(formReconcileProblem,"FormReconcileProblem_Load");
				List<Disease> listDiseases=WindowRig.Get<List<Disease>>(formReconcileProblem,"_listDiseasesReconcile");
				Assert.IsFalse(listDiseases.Contains(formReconcileProblem.ListDiseasesNew[0]));
				Assert.IsTrue(listDiseases.Contains(formReconcileProblem.ListDiseasesNew[1]));
			});
		}

		///<summary>One allergy of a received summary of care. code: the element of what the patient does not tolerate. type: of the value; status: its SNOMED code, or the attributes of its value, or null for
		///an allergy without a status; reactions: each the attributes of one reaction's value.</summary>
		private static string MakeCcdAllergy(string code,string type="code=\"416098002\" codeSystem=\"2.16.840.1.113883.6.96\" displayName=\"Drug allergy\"",string negation="",string? status="55561003",
			params string[] reactions)
		{
			string reactionsXml=string.Concat(reactions.Select(x => "<entryRelationship><observation><templateId root=\"2.16.840.1.113883.10.20.22.4.9\"/><code code=\"ASSERTION\" codeSystem=\"2.16.840.1.113883.5.4\"/>"
				+"<value "+x+"/></observation></entryRelationship>"));
			return "<act><templateId root=\"2.16.840.1.113883.10.20.22.4.30\"/><code code=\"48765-2\" codeSystem=\"2.16.840.1.113883.6.1\"/><entryRelationship><observation "+negation+">"
				+"<templateId root=\"2.16.840.1.113883.10.20.22.4.7\"/><code code=\"ASSERTION\" codeSystem=\"2.16.840.1.113883.5.4\"/><value "+type+"/>"
				+"<participant><participantRole><playingEntity>"+code+"</playingEntity></participantRole></participant>"
				+(status==null ? "" : "<entryRelationship><observation><templateId root=\"2.16.840.1.113883.10.20.22.4.28\"/><value "
					+(status.Contains("=") ? status : "code=\""+status+"\" codeSystem=\"2.16.840.1.113883.6.96\"")+"/></observation></entryRelationship>")
				+reactionsXml+"</observation></entryRelationship></act>";
		}

		private static string RxNormCode(string code,string? name) {
			return "<code code=\""+code+"\""+(name==null ? "" : " displayName=\""+name+"\"")+" codeSystem=\"2.16.840.1.113883.6.88\"/>";
		}

		private static (List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs) ReadCcdAllergies(params string[] acts) {
			System.Xml.XmlDocument xmlDocument=new System.Xml.XmlDocument();
			xmlDocument.LoadXml("<ClinicalDocument>"+string.Concat(acts)+"</ClinicalDocument>");
			List<Allergy> listAllergies=new List<Allergy>();
			List<AllergyDef> listAllergyDefs=new List<AllergyDef>();
			List<Medication> listMedicationsNew=new List<Medication>();
			string countMedications=Scalar("SELECT COUNT(*) FROM medication");
			Assert.AreEqual(0,EhrCCD.GetListAllergies(xmlDocument,listAllergies,listAllergyDefs,listMedicationsNew),"None is left out.");
			Assert.AreEqual(countMedications,Scalar("SELECT COUNT(*) FROM medication"),"Reading a document stores nothing.");
			EhrCCD.AddMedications(listAllergyDefs,listMedicationsNew);
			Assert.AreEqual(listAllergies.Count,listAllergyDefs.Count,"Each allergy with its own definition.");
			return (listAllergies,listAllergyDefs);
		}

		private static string MedNameOf(AllergyDef allergyDef) {
			return allergyDef.MedicationNum==0 ? "none" : Scalar("SELECT MedName FROM medication WHERE MedicationNum="+allergyDef.MedicationNum);
		}

		///<summary>The medications of a document's allergies went into the practice's list as the document was read, and stayed there when nothing was saved.</summary>
		[TestMethod]
		public void ReceivedAllergies_AddTheirMedications_OnlyWithTheSave_AndOnlyTheChosenOnes() {
			Patient patient=PatientT.CreatePatient(Unique("Reconcile"));
			string nameChosen=Unique("Chosen"),nameRemoved=Unique("Removed");
			string Count(string name) => Scalar("SELECT COUNT(*) FROM medication WHERE MedName='"+name+"'");
			System.Xml.XmlDocument xmlDocument=new System.Xml.XmlDocument();
			xmlDocument.LoadXml("<ClinicalDocument>"+MakeCcdAllergy(RxNormCode("778801",nameChosen),reactions:REACTION_HIVES)+MakeCcdAllergy(RxNormCode("778801",nameChosen),reactions:"")
				+MakeCcdAllergy(RxNormCode("",nameRemoved),reactions:"")+"</ClinicalDocument>");
			FormReconcileAllergy Make() {
				FormReconcileAllergy formReconcileAllergy=new FormReconcileAllergy(patient) { ListAllergiesNew=new List<Allergy>(),ListAllergyDefsNew=new List<AllergyDef>() };
				EhrCCD.GetListAllergies(xmlDocument,formReconcileAllergy.ListAllergiesNew,formReconcileAllergy.ListAllergyDefsNew,formReconcileAllergy.ListMedicationsNew);
				return formReconcileAllergy;
			}
			WindowRig.Run(() => {
				using(FormReconcileAllergy formReconcileAllergy=Make()) {
					Load(formReconcileAllergy,"FormReconcileAllergy_Load");
					Assert.AreEqual("-1 -1 -2",string.Join(" ",formReconcileAllergy.ListAllergyDefsNew.Select(x => x.MedicationNum)),"One number for the same medication.");
				}
				Assert.AreEqual("0 0",Count(nameChosen)+" "+Count(nameRemoved),"Closed without Save.");
				using(FormReconcileAllergy formReconcileAllergy=Make()) {
					Load(formReconcileAllergy,"FormReconcileAllergy_Load");
					WindowRig.Get<List<Allergy>>(formReconcileAllergy,"_listAllergiesReconcile").Remove(formReconcileAllergy.ListAllergiesNew[2]);
					WindowRig.Call(formReconcileAllergy,"butSave_Click");
				}
			});
			Assert.AreEqual("1 0",Count(nameChosen)+" "+Count(nameRemoved));
			Assert.AreEqual("778801",Scalar("SELECT RxCui FROM medication WHERE MedName='"+nameChosen+"'"));
			Assert.IsTrue(Allergies.Refresh(patient.PatNum).Exists(x => MedNameOf(AllergyDefs.GetOne(x.AllergyDefNum))==nameChosen),"The allergy has its medication.");
		}

		private const string REACTION_HIVES="code=\"247472004\" codeSystem=\"2.16.840.1.113883.6.96\" displayName=\"Hives\"";

		///<summary>Bug 94: an allergy of a received summary became an allergy to the first medication of the list that has no code.</summary>
		[TestMethod]
		public void ReceivedAllergy_WithoutACode_IsFoundByItsName_ElseAdded_NeverAnotherMedication() {
			Medication medicationOther=MedicationT.CreateMedication(Unique("AAA another without a code"));
			Medication medicationListed=MedicationT.CreateMedication(Unique("Listed"));
			Medication medicationCoded=MedicationT.CreateMedication(Unique("Coded"),"777301");
			string nameNew=Unique("Not listed");
			string nameText=Unique("Not a number");
			Assert.IsNull(Medications.GetMedicationFromDbByRxCui(0),"No code is no medication's code.");
			Assert.IsNull(Medications.GetMedicationFromDbByRxCui(-1));
			(List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs)=ReadCcdAllergies(
				MakeCcdAllergy(RxNormCode(""," "+medicationListed.MedName.ToUpper()+" "),reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("",nameNew),reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("",null),reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("0",nameNew),reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("see note",nameText),reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("777301","Another name for it"),reactions:REACTION_HIVES));
			CollectionAssert.AreEqual(new[] { medicationListed.MedName,nameNew,"none",nameNew,nameText,medicationCoded.MedName },listAllergyDefs.Select(MedNameOf).ToList());
			CollectionAssert.AreEqual(new[] { medicationListed.MedName.ToUpper(),nameNew,"Drug allergy",nameNew,nameText,"Another name for it" },listAllergyDefs.Select(x => x.Description).ToList());
			Assert.IsFalse(listAllergyDefs.Any(x => x.MedicationNum==medicationOther.MedicationNum));
			Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM medication WHERE MedName='"+nameNew+"' AND RxCui=0 AND GenericNum=MedicationNum"),"Made once.");
			Assert.IsTrue(listAllergies.All(x => x.Reaction=="Hives" && x.SnomedReaction=="247472004" && x.StatusIsActive));
		}

		///<summary>Bug 94: one that is no medication (a food, or nothing coded) stopped the whole list, and one without a reaction gave its place to the next one, which took its name.</summary>
		[TestMethod]
		public void ReceivedAllergies_EachKeepsItsOwnReaction_WhateverIsMissing() {
			string namePeanut=Unique("Peanut");
			string nameCream=Unique("Cream");
			string nameTwo=Unique("Two reactions");
			(List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs)=ReadCcdAllergies(
				MakeCcdAllergy(RxNormCode("",nameCream)),//no reaction
				MakeCcdAllergy("<code code=\"QE1QX6B99R\" codeSystem=\"2.16.840.1.113883.4.9\" displayName=\""+namePeanut+"\"/>",
					"code=\"414285001\" codeSystem=\"2.16.840.1.113883.6.96\" displayName=\"Food allergy\"",reactions:REACTION_HIVES),
				MakeCcdAllergy("<code nullFlavor=\"UNK\"/>","nullFlavor=\"UNK\"",status:"73425007",reactions:"nullFlavor=\"UNK\""),//as the program writes one without a medication, a code and a type
				MakeCcdAllergy(RxNormCode("",nameTwo),reactions:new[] { REACTION_HIVES,"code=\"49727002\" codeSystem=\"2.16.840.1.113883.6.96\" displayName=\"Cough\"" }),
				MakeCcdAllergy(RxNormCode("",Unique("Denied")),negation:"negationInd=\"true\"",reactions:REACTION_HIVES));//the patient does not have it
			CollectionAssert.AreEqual(new[] { nameCream+": ",namePeanut+": Hives","Allergy without a name: ",nameTwo+": Hives",nameTwo+": Cough" },
				listAllergies.Select((x,i) => listAllergyDefs[i].Description+": "+x.Reaction).ToList());
			CollectionAssert.AreEqual(new[] { nameCream,"none","none",nameTwo,nameTwo },listAllergyDefs.Select(MedNameOf).ToList());
			CollectionAssert.AreEqual(new[] { SnomedAllergy.DrugAllergy,SnomedAllergy.FoodAllergy,SnomedAllergy.None,SnomedAllergy.DrugAllergy,SnomedAllergy.DrugAllergy },
				listAllergyDefs.Select(x => x.SnomedType).ToList());
			CollectionAssert.AreEqual(new[] { true,true,false,true,true },listAllergies.Select(x => x.StatusIsActive).ToList());
			//The window shows them and saves each to its own definition.
			Patient patient=Patients.GetPat(NewPatient());
			WindowRig.Run(() => {
				using FormReconcileAllergy formReconcileAllergy=new FormReconcileAllergy(patient) { ListAllergiesNew=listAllergies,ListAllergyDefsNew=listAllergyDefs };
				Load(formReconcileAllergy,"FormReconcileAllergy_Load");
				WindowRig.Call(formReconcileAllergy,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formReconcileAllergy.DialogResult);
			});
			CollectionAssert.AreEquivalent(new[] { nameCream+": ",namePeanut+": Hives","Allergy without a name: ",nameTwo+": Hives",nameTwo+": Cough" },
				DataCore.GetTable("SELECT d.Description,a.Reaction FROM allergy a INNER JOIN allergydef d ON d.AllergyDefNum=a.AllergyDefNum WHERE a.PatNum="+patient.PatNum).Rows
				.Cast<System.Data.DataRow>().Select(x => x[0]+": "+x[1]).ToList());
		}

		///<summary>Bug 94: the medications of a received summary: two without a code were taken for one, and a code that is no number stopped the list.</summary>
		[TestMethod]
		public void ReceivedMedications_WithoutACode_AreAllListed() {
			System.Xml.XmlDocument xmlDocument=new System.Xml.XmlDocument();
			xmlDocument.LoadXml("<ClinicalDocument>"+MakeMedication(RxNormCode("","First"))+MakeMedication(RxNormCode("see note","Second"))+MakeMedication(RxNormCode("","FIRST "))
				+MakeMedication(RxNormCode("777302","Third"))+MakeMedication(RxNormCode("777302","Third again"))+MakeMedication(RxNormCode("777303",null))+"</ClinicalDocument>");
			List<MedicationPat> listMedicationPats=new List<MedicationPat>();
			Assert.AreEqual(0,EhrCCD.GetListMedicationPats(xmlDocument,listMedicationPats));
			CollectionAssert.AreEqual(new[] { "0 First","0 Second","777302 Third","777303 RxNorm 777303" },listMedicationPats.Select(x => x.RxCui+" "+x.MedDescript).ToList());
		}

		private static string MakeMedication(string code,string negation="",string statusAndTime="") {
			return "<substanceAdministration "+negation+"><templateId root=\"2.16.840.1.113883.10.20.22.4.16\"/>"+statusAndTime+"<consumable><manufacturedProduct><templateId root=\"2.16.840.1.113883.10.20.22.4.23\"/>"
				+"<manufacturedMaterial>"+code+"</manufacturedMaterial></manufacturedProduct></consumable></substanceAdministration>";
		}

		///<summary>Bug 116: a medication that the sender marks as completed, without an end date, came in as being taken without a word.  Of one that is there twice, the row that is taken stays: first one without
		///that mark, then one with it, then a stopped one.</summary>
		[TestMethod]
		public void ReceivedMedication_CompletedWithoutAnEnd_IsTaken_AndMarked() {
			const string COMPLETED="<statusCode code=\"completed\"/>";
			const string STOPPED="<effectiveTime><low value=\"20260102\"/><high value=\"20260203\"/></effectiveTime>";
			System.Xml.XmlDocument xmlDocument=new System.Xml.XmlDocument();
			xmlDocument.LoadXml("<ClinicalDocument>"+MakeMedication(RxNormCode("","No time"),statusAndTime:COMPLETED)
				+MakeMedication(RxNormCode("","End unknown"),statusAndTime:COMPLETED+"<effectiveTime><low value=\"20260102\"/><high nullFlavor=\"UNK\"/></effectiveTime>")
				+MakeMedication(RxNormCode("","Stopped"),statusAndTime:COMPLETED+STOPPED)+MakeMedication(RxNormCode("","Active"),statusAndTime:"<statusCode code=\"active\"/>")
				+MakeMedication(RxNormCode("","Status of the supply"),statusAndTime:"<entryRelationship><supply>"+COMPLETED+"</supply></entryRelationship>")
				+MakeMedication(RxNormCode("777401","Stopped first"),statusAndTime:COMPLETED+STOPPED)+MakeMedication(RxNormCode("777401","Marked, after stopped"),statusAndTime:COMPLETED)
				+MakeMedication(RxNormCode("777402","Marked first"),statusAndTime:COMPLETED)+MakeMedication(RxNormCode("777402","Taken, after marked"))
				+MakeMedication(RxNormCode("777403","Taken first"))+MakeMedication(RxNormCode("777403","Marked second"),statusAndTime:COMPLETED)
				+MakeMedication(RxNormCode("777404","Marked, before stopped"),statusAndTime:COMPLETED)+MakeMedication(RxNormCode("777404","Stopped second"),statusAndTime:COMPLETED+STOPPED)+"</ClinicalDocument>");
			List<MedicationPat> listMedicationPats=new List<MedicationPat>();
			List<MedicationPat> listMarkedCompleted=new List<MedicationPat>();
			Assert.AreEqual(0,EhrCCD.GetListMedicationPats(xmlDocument,listMedicationPats,listMarkedCompleted));
			CollectionAssert.AreEqual(new[] { "No time (marked)","End unknown (marked)","Stopped","Active","Status of the supply","Marked, after stopped (marked)","Taken, after marked","Taken first","Marked, before stopped (marked)" },
				listMedicationPats.Select(x => x.MedDescript+(listMarkedCompleted.Contains(x) ? " (marked)" : "")).ToList());
			Assert.AreEqual(4,listMarkedCompleted.Count,"Only rows of the list.");
		}

		///<summary>Bug 116: the row says it in both lists; the name, the directions and the matching by name stay without it.</summary>
		[TestMethod]
		public void Reconcile_AMedicationMarkedAsCompleted_SaysSoAtItsRow_AndSavesNothingOfIt() {
			const string SENTENCE="The sender marks this one as completed, without an end date.";
			Patient patient=Patients.GetPat(NewPatient());
			Medication medicationHas=MedicationT.CreateMedication(Unique("Has it"));
			NewMedicationPat(patient.PatNum,medicationHas);
			Medications.RefreshCache();
			string nameNew=Unique("Marked");
			WindowRig.Run(() => {
				List<MedicationPat> listMedicationPatsNew=new[] { nameNew,medicationHas.MedName,Unique("Not marked") }.Select(x => new MedicationPat { MedDescript=x,PatNote="",IsNew=true }).ToList();
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=listMedicationPatsNew,ListMedicationPatsCompleted=listMedicationPatsNew.Take(2).ToList() };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				GridOD gridImport=WindowRig.Get<GridOD>(formReconcileMedication,"gridMedImport");
				CollectionAssert.AreEqual(new[] { nameNew+"\r\n"+SENTENCE,medicationHas.MedName+"\r\n"+SENTENCE,listMedicationPatsNew[2].MedDescript },gridImport.ListGridRows.Select(x => x.Cells[3].Text).ToList());
				GridOD gridReconcile=WindowRig.Get<GridOD>(formReconcileMedication,"gridMedReconcile");
				CollectionAssert.AreEqual(new[] { medicationHas.MedName+"|",nameNew+"|"+SENTENCE,listMedicationPatsNew[2].MedDescript+"|" },gridReconcile.ListGridRows.Select(x => x.Cells[3].Text+"|"+x.Cells[4].Text).ToList());
				WindowRig.Call(formReconcileMedication,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formReconcileMedication.DialogResult);
			});
			Medications.RefreshCache();
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patient.PatNum,true);
			Assert.AreEqual(3,listMedicationPats.Count);
			Assert.IsTrue(listMedicationPats.Any(x => Medications.GetMedication(x.MedicationNum).MedName==nameNew));
			Assert.IsFalse(listMedicationPats.Any(x => ((x.PatNote??"")+x.MedDescript+Medications.GetMedication(x.MedicationNum).MedName).Contains("sender")));
		}

		private static string UniiCode(string code,string? name) {
			return "<code code=\""+code+"\""+(name==null ? "" : " displayName=\""+name+"\"")+" codeSystem=\"2.16.840.1.113883.4.9\"/>";
		}

		///<summary>Bug 117: the UNII of a received allergy was dropped.  Only what has the form of one is taken, in capitals: the window of a definition takes no others.</summary>
		[TestMethod]
		public void ReceivedAllergy_BringsItsUnii() {
			MedicationT.CreateMedication(Unique("Coded with a UNII"),"777305");
			(List<Allergy> _,List<AllergyDef> listAllergyDefs)=ReadCcdAllergies(
				MakeCcdAllergy(UniiCode("QE1QX6B99R","Peanut")),
				MakeCcdAllergy(UniiCode(" qe1qx6b99r ","Small letters")),
				MakeCcdAllergy("<code code=\"777305\" codeSystem=\"2.16.840.1.113883.6.88\" displayName=\"Medication\"><translation code=\"TESTUNII07\" codeSystem=\"2.16.840.1.113883.4.9\"/></code>"),
				MakeCcdAllergy("<code code=\"TESTUNII08\" codeSystem=\"2.16.840.1.113883.6.69\" displayName=\"Another system\"/>"),
				MakeCcdAllergy(UniiCode("QE1QX6B99","Too short")),
				MakeCcdAllergy(UniiCode("QE1QX6B99R1","Too long")),
				MakeCcdAllergy(UniiCode("QE1QX-B99R","Another character")),
				MakeCcdAllergy(UniiCode("TESTUNII09",null)));
			CollectionAssert.AreEqual(new[] { "Peanut QE1QX6B99R","Small letters QE1QX6B99R","Medication TESTUNII07","Another system ","Too short ","Too long ","Another character ","UNII TESTUNII09 TESTUNII09" },
				listAllergyDefs.Select(x => x.Description+" "+x.UniiCode).ToList());
		}

		///<summary>A definition of the list with a UNII.</summary>
		private static AllergyDef NewUniiDef(string description,string uniiCode,bool isHidden=false) {
			AllergyDef allergyDef=new AllergyDef { Description=description,UniiCode=uniiCode,IsHidden=isHidden };
			AllergyDefs.Insert(allergyDef);
			return allergyDef;
		}

		///<summary>A UNII that no other test has.</summary>
		private static string NewUnii() {
			return Guid.NewGuid().ToString("N").Substring(0,10).ToUpper();
		}

		///<summary>Bug 117: an allergy goes on the definition of its medication, else on that of its UNII, else on that of its name.  A definition that is there is not changed; a new one gets the UNII, unless it has a
		///medication (a definition has one code only, as its window asks).  Matched by its UNII to another name, the row shows both before Save: a wrong UNII on a definition would file it under another substance unseen.</summary>
		[TestMethod]
		public void Reconcile_AnAllergy_IsFoundByMedication_Unii_Name_AndShowsAnotherName() {
			Patient patient=Patients.GetPat(NewPatient());
			Medication medication=MedicationT.CreateMedication(Unique("Medication"));
			Medication medicationNew=MedicationT.CreateMedication(Unique("Medication without a definition"));
			string[] arrayUniis=Enumerable.Range(0,8).Select(x => NewUnii()).ToArray();
			//0: by its medication, although another one has the UNII. 1: by the UNII in small letters, another name; the first of the visible ones. 2: the one of the same name before a visible one. 3: only a hidden one.
			AllergyDef allergyDefMedication=new AllergyDef { Description=Unique("By medication"),MedicationNum=medication.MedicationNum,UniiCode="" };
			AllergyDefs.Insert(allergyDefMedication);
			NewUniiDef(Unique("Not this one"),arrayUniis[0]);
			NewUniiDef(Unique("Hidden"),arrayUniis[1],isHidden:true);
			AllergyDef allergyDefVisible=NewUniiDef(Unique("Visible"),arrayUniis[1]);
			NewUniiDef(Unique("Visible, later"),arrayUniis[1]);
			NewUniiDef(Unique("Visible, another name"),arrayUniis[2]);
			AllergyDef allergyDefSameName=NewUniiDef(Unique("Same name"),arrayUniis[2],isHidden:true);
			AllergyDef allergyDefHidden=NewUniiDef(Unique("Only hidden"),arrayUniis[3],isHidden:true);
			//4: by its name, although the UNII there is another one, which stays. 5: new, with its UNII; 7 has the same. 6: the patient has it by its UNII, under another name.
			string uniiOther=NewUnii();
			AllergyDef allergyDefName=NewUniiDef(Unique("By name"),uniiOther);
			AllergyDef allergyDefHas=NewUniiDef(Unique("Patient has it"),arrayUniis[6]);
			AllergyT.CreateAllergy(patient.PatNum,allergyDefHas.AllergyDefNum,"");
			//8: new, with a medication: without the UNII. 9 has that UNII and no medication: it gets its own.
			List<AllergyDef> listAllergyDefsNew=new List<AllergyDef> {
				new AllergyDef { Description=Unique("Document 0"),MedicationNum=medication.MedicationNum,UniiCode=arrayUniis[0],IsNew=true },new AllergyDef { Description=Unique("Document 1"),UniiCode=arrayUniis[1].ToLower(),IsNew=true },
				new AllergyDef { Description=allergyDefSameName.Description.ToUpper(),UniiCode=arrayUniis[2],IsNew=true },new AllergyDef { Description=Unique("Document 3"),UniiCode=arrayUniis[3],IsNew=true },
				new AllergyDef { Description=allergyDefName.Description,UniiCode=arrayUniis[4],IsNew=true },new AllergyDef { Description=Unique("Document 5"),UniiCode=arrayUniis[5],IsNew=true },
				new AllergyDef { Description=Unique("Document 6"),UniiCode=arrayUniis[6],IsNew=true },new AllergyDef { Description=Unique("Document 7"),UniiCode=arrayUniis[5],IsNew=true },
				new AllergyDef { Description=Unique("Document 8"),MedicationNum=medicationNew.MedicationNum,UniiCode=arrayUniis[7],IsNew=true },new AllergyDef { Description=Unique("Document 9"),UniiCode=arrayUniis[7],IsNew=true } };
			string[] arrayNames=listAllergyDefsNew.Select(x => x.Description).ToArray();
			foreach((int index,AllergyDef allergyDef) in new[] { (1,allergyDefVisible),(3,allergyDefHidden),(6,allergyDefHas),(7,listAllergyDefsNew[5]) }) {
				arrayNames[index]+="\r\nIn your list of allergies: "+allergyDef.Description;
			}
			List<Allergy> listAllergiesNew=listAllergyDefsNew.Select(x => new Allergy { IsNew=true,StatusIsActive=true,Reaction="",SnomedReaction="" }).ToList();
			WindowRig.Run(() => {
				using FormReconcileAllergy formReconcileAllergy=new FormReconcileAllergy(patient) { ListAllergiesNew=listAllergiesNew,ListAllergyDefsNew=listAllergyDefsNew };
				Load(formReconcileAllergy,"FormReconcileAllergy_Load");
				CollectionAssert.AreEqual(arrayNames,WindowRig.Get<GridOD>(formReconcileAllergy,"gridAllergyImport").ListGridRows.Select(x => x.Cells[1].Text).ToList());
				CollectionAssert.AreEqual(new[] { allergyDefHas.Description }.Concat(arrayNames.Where((x,i) => i!=6)).ToList(),
					WindowRig.Get<GridOD>(formReconcileAllergy,"gridAllergyReconcile").ListGridRows.Select(x => x.Cells[1].Text).ToList(),"The patient has the one with the same UNII.");
				WindowRig.Call(formReconcileAllergy,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formReconcileAllergy.DialogResult);
			});
			Assert.AreEqual(string.Join(",",new[] { allergyDefMedication,allergyDefVisible,allergyDefSameName,allergyDefHidden,allergyDefName }.Select(x => x.AllergyDefNum)),
				string.Join(",",listAllergiesNew.Take(5).Select(x => x.AllergyDefNum)));
			List<AllergyDef> listAllergyDefsSaved=listAllergiesNew.Select(x => AllergyDefs.GetOne(x.AllergyDefNum)).ToList();
			Assert.AreEqual(arrayNames[5]+" "+arrayUniis[5],listAllergyDefsSaved[5].Description+" "+listAllergyDefsSaved[5].UniiCode);
			Assert.AreEqual(listAllergyDefsSaved[5].AllergyDefNum,listAllergyDefsSaved[7].AllergyDefNum,"The same UNII in one document.");
			Assert.AreEqual(arrayNames[8]+" "+medicationNew.MedicationNum+" ",listAllergyDefsSaved[8].Description+" "+listAllergyDefsSaved[8].MedicationNum+" "+listAllergyDefsSaved[8].UniiCode,"One code only.");
			Assert.AreEqual(arrayNames[9]+" 0 "+arrayUniis[7],listAllergyDefsSaved[9].Description+" "+listAllergyDefsSaved[9].MedicationNum+" "+listAllergyDefsSaved[9].UniiCode);
			Assert.AreEqual("",listAllergyDefsSaved[0].UniiCode,"A definition that is there is not changed.");
			Assert.AreEqual(uniiOther,listAllergyDefsSaved[4].UniiCode);
		}

		///<summary>One problem of a received summary of care. value: the element. status: the attributes of its value, or null for a problem without a status.</summary>
		private static string MakeProblem(string value,string? status=null,string high="",string negation="") {
			return "<act><templateId root=\"2.16.840.1.113883.10.20.22.4.3\"/><effectiveTime><low value=\"20260102\"/>"+high+"</effectiveTime><entryRelationship><observation "+negation+">"
				+"<templateId root=\"2.16.840.1.113883.10.20.22.4.4\"/><code code=\"55607006\" codeSystem=\"2.16.840.1.113883.6.96\"/>"+value
				+(status==null ? "" : "<entryRelationship><observation><templateId root=\"2.16.840.1.113883.10.20.22.4.6\"/><value "+status+"/></observation></entryRelationship>")
				+"</observation></entryRelationship></act>";
		}

		///<summary>Bug 95: an allergy whose status is unknown, or in another code system, was left out without a word. Only a status that is known to be another one makes it inactive.</summary>
		[TestMethod]
		public void ReceivedAllergy_WithAnUnknownStatus_IsActive_NeverLeftOut() {
			string name=Unique("Status");
			(List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs)=ReadCcdAllergies(
				MakeCcdAllergy(RxNormCode("",name+"1"),status:"nullFlavor=\"UNK\"",reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("",name+"2"),status:"code=\"inactive\" codeSystem=\"2.16.840.1.113883.5.14\"",reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("",name+"3"),status:null,reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("",name+"4"),status:"73425007",reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("",name+"5"),status:"55561003",reactions:REACTION_HIVES),
				MakeCcdAllergy(RxNormCode("",name+"6"),status:"code=\"\" codeSystem=\"2.16.840.1.113883.6.96\"",reactions:REACTION_HIVES));
			CollectionAssert.AreEqual(new[] { name+"1 True",name+"2 True",name+"3 True",name+"4 False",name+"5 True",name+"6 True" },
				listAllergies.Select((x,i) => listAllergyDefs[i].Description+" "+x.StatusIsActive).ToList());
		}

		///<summary>Bug 95: an allergy named only by the sender's own words, there or in the readable part, and by another code system with the code we know as its translation.</summary>
		[TestMethod]
		public void ReceivedAllergy_IsNamedByTheSendersWords_AndCodedByTheTranslation() {
			Medication medicationCoded=MedicationT.CreateMedication(Unique("Translated"),"777304");
			(List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs)=ReadCcdAllergies(
				MakeCcdAllergy("<code nullFlavor=\"OTH\"><originalText>Strawberry\r\n  jam</originalText></code>"),
				MakeCcdAllergy("<code nullFlavor=\"UNK\"><originalText><reference value=\"#a2\"/></originalText></code>"),
				MakeCcdAllergy("<name>Adhesive tape</name>"),
				MakeCcdAllergy("<code code=\"0001\" codeSystem=\"2.16.840.1.113883.6.69\" displayName=\"By its package\"><translation code=\"777304\" codeSystem=\"2.16.840.1.113883.6.88\"/></code>"),
				"<section><text><table><tr><td ID=\"a2\">Bee venom</td></tr></table></text></section>");
			CollectionAssert.AreEqual(new[] { "Strawberry jam none","Bee venom none","Adhesive tape none","By its package "+medicationCoded.MedName },
				listAllergyDefs.Select(x => x.Description+" "+MedNameOf(x)).ToList());
		}

		///<summary>Bug 95: a medication or a problem without a code that the program can store was left out without a word, and a problem without a name or a code stopped the list.</summary>
		[TestMethod]
		public void ReceivedMedicationsAndProblems_WithoutOurCode_AreListedByName_AndTheRestIsCounted() {
			const string SNOMED="codeSystem=\"2.16.840.1.113883.6.96\"";
			const string ACTIVE="code=\"55561003\" "+SNOMED;
			string medications=MakeMedication("<code nullFlavor=\"UNK\" displayName=\"By display\"/>")+MakeMedication("<code nullFlavor=\"UNK\"><originalText>By words</originalText></code>")
				+MakeMedication("<code code=\"0002\" codeSystem=\"2.16.840.1.113883.6.69\" displayName=\"By package\"/>")+MakeMedication("<code nullFlavor=\"UNK\"/><name>By its name</name>")
				+MakeMedication("<code nullFlavor=\"UNK\"/>")+MakeMedication("<code code=\"0003\" codeSystem=\"2.16.840.1.113883.6.69\"/>")
				+MakeMedication(RxNormCode("","Not taken"),"negationInd=\"true\"");
			string problems=MakeProblem("<value code=\"195967001\" "+SNOMED+" displayName=\"Asthma\"/>",ACTIVE)
				+MakeProblem("<value nullFlavor=\"OTH\"><originalText>In words</originalText></value>",ACTIVE)
				+MakeProblem("<value code=\"J30.9\" codeSystem=\"2.16.840.1.113883.6.90\" displayName=\"By another code\"/>",ACTIVE)
				+MakeProblem("<value nullFlavor=\"OTH\"><translation code=\"38341003\" "+SNOMED+" displayName=\"Translated\"/></value>","code=\"413322009\" "+SNOMED)
				+MakeProblem("<value code=\"999999999\" "+SNOMED+"/>","code=\"73425007\" "+SNOMED)
				+MakeProblem("<value nullFlavor=\"UNK\" displayName=\"No status\"/>")
				+MakeProblem("<value nullFlavor=\"UNK\" displayName=\"Status unknown\"/>","nullFlavor=\"UNK\"")
				+MakeProblem("<value nullFlavor=\"UNK\" displayName=\"Ended\"/>",high:"<high value=\"20260203\"/>")
				+MakeProblem("<value nullFlavor=\"UNK\"/>",ACTIVE)+MakeProblem("",ACTIVE)
				+MakeProblem("<value code=\"55607006\" "+SNOMED+" displayName=\"Problem\"/>",ACTIVE,negation:"negationInd=\"true\"");//no known problems
			string xml="<ClinicalDocument>"+medications+problems+"</ClinicalDocument>";
			System.Xml.XmlDocument xmlDocument=new System.Xml.XmlDocument();
			xmlDocument.LoadXml(xml);
			List<MedicationPat> listMedicationPats=new List<MedicationPat>();
			Assert.AreEqual(2,EhrCCD.GetListMedicationPats(xmlDocument,listMedicationPats));
			CollectionAssert.AreEqual(new[] { "0 By display","0 By words","0 By package","0 By its name" },listMedicationPats.Select(x => x.RxCui+" "+x.MedDescript).ToList());
			List<Disease> listDiseases=new List<Disease>();
			List<DiseaseDef> listDiseaseDefs=new List<DiseaseDef>();
			Assert.AreEqual(2,EhrCCD.GetListDiseases(xmlDocument,listDiseases,listDiseaseDefs));
			CollectionAssert.AreEqual(new[] { "195967001 Asthma Active"," In words Active"," By another code Active","38341003 Translated Resolved","999999999 SNOMED CT 999999999 Inactive",
				" No status Active"," Status unknown Active"," Ended Inactive" },listDiseases.Select((x,i) => listDiseaseDefs[i].SnomedCode+" "+listDiseaseDefs[i].DiseaseName+" "+x.ProbStatus).ToList());
			Assert.IsTrue(listDiseases.All(x => x.SnomedProblemType=="55607006" && x.DateStart==new DateTime(2026,1,2)));
			Assert.AreEqual(new DateTime(2026,2,3),listDiseases[7].DateStop);
			//Staff are told, once for each list, and not when nothing is left out.
			Patient patient=Patients.GetPat(NewPatient());
			List<string> listMessages=WindowRig.Run(() => {
				using FormEhrSummaryCcdEdit formEhrSummaryCcdEdit=new FormEhrSummaryCcdEdit(xml,null!,patient,"");
				WindowRig.Call(formEhrSummaryCcdEdit,"butReconcileMedications_Click");
				WindowRig.Call(formEhrSummaryCcdEdit,"butReconcileProblems_Click");
				WindowRig.Call(formEhrSummaryCcdEdit,"butReconcileAllergies_Click");
			});
			Assert.AreEqual(2,listMessages.Count(x => x.Contains("neither a code nor a name") && x.Contains(": 2.")),string.Join(" | ",listMessages));
			Assert.AreEqual(5,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>The practice's lists have "Other": no import makes one.</summary>
		private static void EnsureOther() {
			if(AllergyDefs.GetForName("Other")==null) {
				AllergyDefT.CreateAllergyDef("Other");
			}
			if(DiseaseDefs.GetForName("Other")==null) {
				NewDiseaseDef("Other");
			}
		}

		///<summary>The allergies and problems of a form that is imported by itself, in the database.</summary>
		private static void ImportByItself(EForm eForm) {
			EnsureOther();
			const System.Reflection.BindingFlags FLAGS=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
			object request=typeof(EFormImport).GetMethod("MakeHealthRequest",FLAGS)!.Invoke(null,new object?[] { eForm,eForm.ListEFormFields,eForm.PatNum,new List<string>(),null,null })!;
			foreach(string method in new[] { "ImportAllergies","ImportProblems" }) {
				typeof(EFormImport).GetMethod(method,FLAGS)!.Invoke(null,new object[] { request,eForm.PatNum });
			}
		}

		private static void Import(EForm eForm) {
			EnsureOther();
			WindowRig.Run(() => {
				using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm };
				Load(formSheetImport,"FormSheetImport_Load");
				WindowRig.Call(formSheetImport,"butImport_Click");
				Assert.AreEqual(DialogResult.OK,formSheetImport.DialogResult);
			});
		}

		///<summary>Bug 44: typed in another case, or twice, it was added beside the one the patient has.</summary>
		[TestMethod]
		public void EFormImport_WhatThePatientHas_IsNotAddedAgain() {
			long patNum=NewPatient();
			AllergyDef allergyDef=AllergyDefT.CreateAllergyDef(Unique("Latex"));
			Allergy allergy=AllergyT.CreateAllergy(patNum,allergyDef.AllergyDefNum,"Rash");
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName=Unique("Asthma"),ICD9Code="",Icd10Code="",SnomedCode="" };
			DiseaseDefs.Insert(diseaseDef);
			DiseaseDefs.Insert(new DiseaseDef { DiseaseName="Other",ICD9Code="",Icd10Code="",SnomedCode="" });//here, because no main window refreshes the list when the import adds it
			DiseaseDefs.RefreshCache();
			Disease disease=new Disease { PatNum=patNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote="Since childhood",ProbStatus=ProblemStatus.Active };
			Diseases.Insert(disease);
			string allergyTyped=Unique("Pollen");
			string problemTyped=Unique("Migraine");
			Import(new EForm { PatNum=patNum,ListEFormFields=new List<EFormField> {
				new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink="allergiesOther",ValueString=allergyDef.Description.ToUpper()+", "+allergyTyped+", "+allergyTyped,ValueLabel="" },
				new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink="problemsOther",ValueString=diseaseDef.DiseaseName.ToUpper()+", "+problemTyped+", "+problemTyped,
					ValueLabel="" } } });
			List<Allergy> listAllergies=Allergies.GetAll(patNum,true);
			Assert.AreEqual(2,listAllergies.Count);
			Assert.IsTrue(listAllergies.Exists(x => x.AllergyNum==allergy.AllergyNum && x.StatusIsActive && x.Reaction=="Rash"));
			Assert.IsTrue(listAllergies.Exists(x => x.Reaction==allergyTyped));
			List<Disease> listDiseases=Diseases.Refresh(patNum);
			Assert.AreEqual(2,listDiseases.Count);
			Assert.IsTrue(listDiseases.Exists(x => x.DiseaseNum==disease.DiseaseNum && x.ProbStatus==ProblemStatus.Active && x.PatNote=="Since childhood"));
			Assert.IsTrue(listDiseases.Exists(x => x.PatNote==problemTyped));
		}

		///<summary>Bug 44: in another case it was stopped and added as a new one.</summary>
		[TestMethod]
		public void EFormImport_AMedicationThePatientTakes_StaysAsItIs() {
			long patNum=NewPatient();
			Medication medication=MedicationT.CreateMedication(Unique("Taken"));
			Medications.RefreshCache();
			MedicationPat medicationPat=NewMedicationPat(patNum,medication);
			string name=medication.MedName;
			string nameTyped=Unique("Typed twice");
			Import(new EForm { PatNum=patNum,ListEFormFields=new List<EFormField> { new EFormField { FieldType=EnumEFormFieldType.MedicationList,DbLink="",
				ValueLabel=Newtonsoft.Json.JsonConvert.SerializeObject(new EFormMedListLayout { ImportCol1=true }),
				ValueString=Newtonsoft.Json.JsonConvert.SerializeObject(new[] { name.ToUpper(),nameTyped,nameTyped }.Select(x => new EFormMed { MedName=x }).ToList()) } } });
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patNum,true);
			Assert.AreEqual(2,listMedicationPats.Count);
			Assert.IsTrue(MedicationPats.IsMedActive(listMedicationPats.Single(x => x.MedicationPatNum==medicationPat.MedicationPatNum)));
			Assert.AreEqual(nameTyped,listMedicationPats.Single(x => x.MedicationPatNum!=medicationPat.MedicationPatNum).MedDescript);
		}

		///<summary>Bug 46: Print Patient Instructions saves the prescription; after Cancel its medication was missing. What is changed after it goes into the same medication.</summary>
		[TestMethod]
		public void Prescription_OfATemplate_SavedByPrinting_HasItsMedication_AndOneOnly() {
			long provNum=NewProvider("ClinRx");
			Patient patient=Patients.GetPat(NewPatient());
			RxPat rxPat=new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today,Drug="Drug B",Sig="1 daily",Disp="10",Refills="0",Notes="",ProvNum=provNum };
			string CountOrdered() {
				return Scalar("SELECT COUNT(*) FROM ehrmeasureevent WHERE EventType="+(int)EhrMeasureEventType.CPOE_MedOrdered+" AND PatNum="+patient.PatNum);
			}
			WindowRig.Run(() => {
				using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { IsNew=true,RxDefNum=1 };
				Load(formRxEdit,"FormRxEdit_Load");
				WindowRig.Call(formRxEdit,"SaveRx");
				Assert.AreNotEqual(0,rxPat.RxNum);
				Assert.AreEqual("1 daily",MedicationPats.Refresh(patient.PatNum,true).Single().PatNote);
				Assert.AreEqual("1",CountOrdered());
				WindowRig.Get<Control>(formRxEdit,"textSig").Text="2 daily";
				WindowRig.Call(formRxEdit,"SaveRx");
			});
			MedicationPat medicationPat=MedicationPats.Refresh(patient.PatNum,true).Single();
			Assert.AreEqual("2 daily",medicationPat.PatNote);
			Assert.AreEqual(RxPats.GetRx(rxPat.RxNum).ErxGuid,medicationPat.ErxGuid);
			Assert.AreEqual("1",CountOrdered());
		}

		///<summary>Bug 47: its medication entry was deleted, then made again.</summary>
		[TestMethod]
		public void DoseSpot_APrescriptionDeletedThere_LeavesTheMedicationListToo() {
			Patient patient=Patients.GetPat(NewPatient());
			patient.PriProv=NewProvider("ClinDs");
			UserOdPrefs.Insert(new UserOdPref { UserNum=1,Fkey=Programs.GetCur(ProgramName.eRx).ProgramNum,FkeyType=UserOdFkeyType.Program,ValueString="7001" });
			UserOdPrefs.RefreshCache();
			RxPats.Insert(new RxPat { PatNum=patient.PatNum,RxDate=_dateYesterday,Drug="Example",Sig="",Disp="",Refills="",Notes="",ProvNum=patient.PriProv,ErxGuid="9001" });
			MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedDescript="Example",PatNote="",RxCui=723,ErxGuid="9001" });
			List<RxPat> listRxPatsNew=new List<RxPat>();
			Assert.IsTrue(DoseSpot.SyncDirect(patient,new List<DoseSpotMedicationWrapper> { new DoseSpotMedicationWrapper(new DoseSpotPrescription { PrescriptionId=9001,PrescriberId=7001,
				Status=DoseSpotREST.PrescriptionStatus.Deleted,MedicationStatus=DoseSpotREST.MedicationStatus.Inactive,DisplayName="Example",Directions="",Quantity="0",RxCUI="723",
				WrittenDate=_dateYesterday },null) },x => "",x => listRxPatsNew.AddRange(x)));
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM rxpat WHERE PatNum="+patient.PatNum));
			Assert.AreEqual(0,MedicationPats.Refresh(patient.PatNum,true).Count);
			Assert.AreEqual(0,listRxPatsNew.Count);
		}

		///<summary>A prescription's medication was looked for by the numbers of self-reported ones only, so that it stayed active; a self-reported one with the same number, which
		///DoseSpot did not name, ended instead.</summary>
		[TestMethod]
		[DataRow(DoseSpotREST.MedicationStatus.Inactive,DoseSpotREST.PrescriptionStatus.eRxSent,true)]
		[DataRow(DoseSpotREST.MedicationStatus.Discontinued,DoseSpotREST.PrescriptionStatus.eRxSent,true)]
		[DataRow(DoseSpotREST.MedicationStatus.Deleted,DoseSpotREST.PrescriptionStatus.eRxSent,true)]
		[DataRow(DoseSpotREST.MedicationStatus.Completed,DoseSpotREST.PrescriptionStatus.eRxSent,true)]
		[DataRow(DoseSpotREST.MedicationStatus.Cancelled,DoseSpotREST.PrescriptionStatus.eRxSent,true)]
		[DataRow(DoseSpotREST.MedicationStatus.ChangeD,DoseSpotREST.PrescriptionStatus.eRxSent,true)]
		[DataRow(DoseSpotREST.MedicationStatus.Unknown,DoseSpotREST.PrescriptionStatus.eRxSent,false)]
		[DataRow(DoseSpotREST.MedicationStatus.Active,DoseSpotREST.PrescriptionStatus.eRxSent,false)]
		[DataRow(DoseSpotREST.MedicationStatus.CancelRequested,DoseSpotREST.PrescriptionStatus.eRxSent,false)]
		[DataRow(DoseSpotREST.MedicationStatus.CancelPending,DoseSpotREST.PrescriptionStatus.eRxSent,false)]
		[DataRow(DoseSpotREST.MedicationStatus.CancelDenied,DoseSpotREST.PrescriptionStatus.eRxSent,false)]
		[DataRow(DoseSpotREST.MedicationStatus.Active,DoseSpotREST.PrescriptionStatus.Error,false)]
		public void DoseSpot_APrescriptionThatEndedThere_EndsInTheMedicationList(DoseSpotREST.MedicationStatus medicationStatus,DoseSpotREST.PrescriptionStatus prescriptionStatus,bool isEnded) {
			Patient patient=Patients.GetPat(NewPatient());
			patient.PriProv=NewProvider("ClinDsEnd");
			string prescriber=patient.PatNum.ToString();//of this test alone
			UserOdPrefs.Insert(new UserOdPref { UserNum=1,Fkey=Programs.GetCur(ProgramName.eRx).ProgramNum,FkeyType=UserOdFkeyType.Program,ValueString=prescriber });
			UserOdPrefs.RefreshCache();
			string daysBefore=PrefC.GetString(PrefName.MedDefaultStopDays);
			try {
				Prefs.UpdateString(PrefName.MedDefaultStopDays,"0");//otherwise a prescription's medication has a last day from the start
				Prefs.RefreshCache();
				RxPats.Insert(new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today.AddDays(-9),Drug="Example",Sig="",Disp="",Refills="",Notes="",ProvNum=patient.PriProv,ErxGuid="9003" });
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedDescript="Example",PatNote="",RxCui=723,ErxGuid="9003" });
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedDescript="Own",PatNote="",ErxGuid=Erx.DoseSpotPatReportedPrefix+"9003" });
				DoseSpot.SyncDirect(patient,new List<DoseSpotMedicationWrapper> {
					new DoseSpotMedicationWrapper(new DoseSpotPrescription { PrescriptionId=9003,PrescriberId=int.Parse(prescriber),Status=prescriptionStatus,MedicationStatus=medicationStatus,
						DisplayName="Example",Directions="",Quantity="0",RxCUI="723",WrittenDate=DateTime.Today.AddDays(-9),DateInactive=isEnded ? _dateYesterday : (DateTime?)null },null) },x => "");
			}
			finally {
				Prefs.UpdateString(PrefName.MedDefaultStopDays,daysBefore);
				Prefs.RefreshCache();
			}
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patient.PatNum,true);
			Assert.AreEqual(isEnded ? _dateYesterday.Date : DateTime.MinValue,listMedicationPats.Single(x => x.ErxGuid=="9003").DateStop.Date);
			Assert.AreEqual(DateTime.MinValue,listMedicationPats.Single(x => x.ErxGuid!="9003").DateStop.Date);
			Assert.AreEqual(isEnded ? "1" : "0",Scalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+patient.PatNum+" AND LogText='Example DoseSpot set inactive'"));
		}

		///<summary>Bug 48: without a number the first provider who has no NPI was named as the prescriber.</summary>
		[TestMethod]
		public void NewCrop_APrescriptionWithoutAPrescriber_IsNobodysRealPrescription() {
			long patNum=NewPatient();
			long provNumWithoutNpi=NewProvider("ClinNoNpi");
			Assert.AreEqual("",Providers.GetProv(provNumWithoutNpi).NationalProvID??"");
			long provNumWithNpi=NewProvider("ClinNpi");
			DataCore.NonQ("UPDATE provider SET NationalProvID='1234567893' WHERE ProvNum="+provNumWithNpi);
			Providers.RefreshCache();
			long GetProvNum(string strProvNumOrNpi) {
				RxPat rxPat=new RxPat { PatNum=patNum,RxDate=_dateYesterday };
				OpenPmsDentalBusiness.NewCrop.SetProvNum(rxPat,null,strProvNumOrNpi);
				return rxPat.ProvNum;
			}
			Assert.AreEqual("ERX UNKNOWN",Providers.GetProv(GetProvNum("")).FName+" "+Providers.GetProv(GetProvNum("")).LName);
			Assert.AreEqual(provNumWithNpi,GetProvNum("1234567893"));
			Assert.AreEqual(provNumWithoutNpi,GetProvNum(provNumWithoutNpi.ToString()),"An older prescription has the provider's own number.");
		}

		///<summary>Bug 56: a wire or an elastic was charted on no tooth.</summary>
		[TestMethod]
		public void OrthoRx_WithoutTeeth_ChartsNothing() {
			foreach(EnumOrthoHardwareType orthoHardwareType in Enum.GetValues(typeof(EnumOrthoHardwareType))) {
				Assert.AreEqual(0,OrthoHardwares.MakeFromRx(5,new OrthoRx { OrthoHardwareSpecNum=3,ToothRange="" },new OrthoHardwareSpec { OrthoHardwareType=orthoHardwareType },out _).Count,
					orthoHardwareType.ToString());
			}
			List<string> Make(EnumOrthoHardwareType orthoHardwareType,string toothRange) {
				return OrthoHardwares.MakeFromRx(5,new OrthoRx { OrthoHardwareSpecNum=3,ToothRange=toothRange },new OrthoHardwareSpec { OrthoHardwareType=orthoHardwareType },out _)
					.Select(x => x.OrthoHardwareType+" "+x.ToothRange).ToList();
			}
			CollectionAssert.AreEqual(new[] { "Bracket 7","Bracket 8" },Make(EnumOrthoHardwareType.Bracket,"7,8"));
			CollectionAssert.AreEqual(new[] { "Wire 2-15" },Make(EnumOrthoHardwareType.Wire,"2-15"));
			CollectionAssert.AreEqual(new[] { "Elastic 6,27" },Make(EnumOrthoHardwareType.Elastic,"6,27"));
		}

		///<summary>An empty message box was shown.</summary>
		[TestMethod]
		public void OrthoRx_WithAToothThatIsNone_SaysWhichPrescriptionAndWhichTooth() {
			List<OrthoHardware> listOrthoHardwares=OrthoHardwares.MakeFromRx(5,new OrthoRx { Description="Upper brackets",ToothRange="7,45,8" },
				new OrthoHardwareSpec { OrthoHardwareType=EnumOrthoHardwareType.Bracket },out string textInvalid);
			Assert.AreEqual("7",listOrthoHardwares.Single().ToothRange);
			StringAssert.Contains(textInvalid,"Upper brackets, tooth \"45\"");
			StringAssert.Contains(textInvalid,"Ortho Prescriptions");
		}
		#endregion Wrong and missing records (bugs 43, 44, 46, 47, 48, 56, 58)

		#region Long texts of an e-prescribing service (TEXT-LENGTHS)
		private static readonly string _directionsLong=string.Join(" ",Enumerable.Range(1,60).Select(x => "word"+x));

		private static void AssertLongDirections(long patNum,string instructionsAfter) {
			RxPat rxPat=RxPats.GetAllForPat(patNum).Single();
			Assert.IsTrue(rxPat.Sig.Length<=255 && rxPat.Sig.EndsWith(ErxTexts.SIG_MARK),rxPat.Sig);
			Assert.AreEqual("Directions:\r\n"+_directionsLong+instructionsAfter,rxPat.PatientInstruction);
			Assert.AreEqual(_directionsLong,MedicationPats.Refresh(patNum,true).Single().PatNote,"The medication list has them whole.");
		}

		///<summary>What was typed here stayed only by luck: a sync wrote the whole row, with an empty pharmacy, procedure and instructions.</summary>
		private static void TypeIntoTheRx(long patNum) {
			RxPat rxPat=RxPats.GetAllForPat(patNum).Single();
			rxPat.Notes="Staff note";
			rxPat.PharmacyNum=17;
			rxPat.DaysOfSupply=5;
			rxPat.PatientInstruction+="\r\n\r\nDrink water.";
			RxPats.Update(rxPat);
		}

		private static void AssertTyped(long patNum) {
			RxPat rxPat=RxPats.GetAllForPat(patNum).Single();
			Assert.AreEqual("Staff note 17 5",rxPat.Notes+" "+rxPat.PharmacyNum+" "+rxPat.DaysOfSupply);
		}

		[TestMethod]
		public void DoseSpot_LongDirections_AreKeptWhole_AndTheSameAgainIsNoChange() {
			Patient patient=Patients.GetPat(NewPatient());
			patient.PriProv=NewProvider("ClinLong");
			UserOdPrefs.Insert(new UserOdPref { UserNum=1,Fkey=Programs.GetCur(ProgramName.eRx).ProgramNum,FkeyType=UserOdFkeyType.Program,ValueString="7002" });
			UserOdPrefs.RefreshCache();
			bool Sync(string directions,string notes) {
				return DoseSpot.SyncDirect(patient,new List<DoseSpotMedicationWrapper> { new DoseSpotMedicationWrapper(new DoseSpotPrescription { PrescriptionId=9002,PrescriberId=7002,
					Status=DoseSpotREST.PrescriptionStatus.eRxSent,MedicationStatus=DoseSpotREST.MedicationStatus.Active,DisplayName="Example",Directions=directions,
					PharmacyNotes=notes,Quantity="0",Refills="0",RxCUI="723",WrittenDate=_dateYesterday },null) },x => "");
			}
			Assert.IsTrue(Sync(_directionsLong,string.Concat(Enumerable.Repeat("internal remark ",30))));
			AssertLongDirections(patient.PatNum,"");
			RxPat rxPat=RxPats.GetAllForPat(patient.PatNum).Single();
			Assert.IsTrue(rxPat.Notes.Length<=255 && rxPat.Notes.EndsWith("..."),rxPat.Notes);
			Assert.IsFalse((rxPat.Sig+rxPat.PatientInstruction).Contains("internal"),"Notes do not print.");
			Assert.IsFalse(Sync(_directionsLong,string.Concat(Enumerable.Repeat("internal remark ",30))),"The same prescription again was a change each time.");
			TypeIntoTheRx(patient.PatNum);
			Sync(_directionsLong,"");
			AssertTyped(patient.PatNum);
			AssertLongDirections(patient.PatNum,"\r\n\r\nDrink water.");
			Assert.IsTrue(Sync("Take 1 daily",""));
			rxPat=RxPats.GetAllForPat(patient.PatNum).Single();
			Assert.AreEqual("Take 1 daily|Drink water.",rxPat.Sig+"|"+rxPat.PatientInstruction,"The old directions do not stay in what prints for the patient.");
		}

		[TestMethod]
		public void NewCrop_LongDirections_AreKeptWhole_AndAMessageToThePharmacistIsNowhere() {
			long patNum=NewPatient();
			string xml="<NewDataSet><Table><ExternalPatientID>"+patNum+"</ExternalPatientID><PrescriptionGuid>ba4d4a84-af0a-4cbf-9437-36feda97d1b6</PrescriptionGuid>"
				+"<PrescriptionDate>"+_dateYesterday.ToString("yyyy-MM-ddTHH:mm:ss")+"</PrescriptionDate><DrugInfo>Example 5 mg Tab</DrugInfo><DrugName>Example</DrugName>"
				+"<PatientFriendlySIG>"+_directionsLong.Substring(0,200)+"</PatientFriendlySIG><PrescriptionNotes>"+_directionsLong.Substring(201)+"</PrescriptionNotes>"
				+"<PharmacistMessage>internal remark</PharmacistMessage><Dispense>10</Dispense><Refills>1</Refills><RxCUI>723</RxCUI></Table></NewDataSet>";
			List<RxPat> listRxPatsNew=new List<RxPat>();
			Assert.IsTrue(OpenPmsDentalBusiness.NewCrop.StorePrescriptions(patNum,xml,ref listRxPatsNew));
			Assert.AreEqual(1,listRxPatsNew.Count);
			AssertLongDirections(patNum,"");
			TypeIntoTheRx(patNum);
			Assert.IsTrue(OpenPmsDentalBusiness.NewCrop.StorePrescriptions(patNum,xml,ref listRxPatsNew));
			AssertTyped(patNum);
			AssertLongDirections(patNum,"\r\n\r\nDrink water.");
			RxPat rxPat=RxPats.GetAllForPat(patNum).Single();
			foreach(System.Reflection.FieldInfo fieldInfo in typeof(RxPat).GetFields().Where(x => x.FieldType==typeof(string))) {
				Assert.IsFalse(((string)fieldInfo.GetValue(rxPat)??"").Contains("internal"),fieldInfo.Name);
			}
		}
		#endregion Long texts of an e-prescribing service (TEXT-LENGTHS)

		#region Prescription alerts and the definitions made on the way (bugs 42, 59, 60)
		///<summary>A prescription template with an alert on the allergy or the problem.</summary>
		private static long NewRxDefWithAlert(long allergyDefNum=0,long diseaseDefNum=0) {
			RxDef rxDef=new RxDef { Drug=Unique("Drug"),Sig="",Disp="",Refills="",Notes="",PatientInstruction="" };
			rxDef.RxDefNum=RxDefs.Insert(rxDef);
			RxAlerts.Insert(new RxAlert { RxDefNum=rxDef.RxDefNum,AllergyDefNum=allergyDefNum,DiseaseDefNum=diseaseDefNum,NotificationMsg="" });
			return rxDef.RxDefNum;
		}

		///<summary>What staff is shown when they prescribe from the template.</summary>
		private static string GetAlert(long patNum,long rxDefNum) {
			return string.Join(" | ",WindowRig.Run(() => RxAlertL.DisplayAlerts(patNum,rxDefNum)));
		}

		private static DiseaseDef NewDiseaseDef(string name,bool isHidden=false,string snomedCode="") {
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName=name,ICD9Code="",Icd10Code="",SnomedCode=snomedCode,IsHidden=isHidden };
			DiseaseDefs.Insert(diseaseDef);
			DiseaseDefs.RefreshCache();
			return diseaseDef;
		}

		private static string CountDefs(string table,string column,string name) {
			return Scalar("SELECT COUNT(*) FROM "+table+" WHERE "+column+"='"+name+"'");
		}

		///<summary>The alert said "Other" and not which: whoever prescribes has to know. One of its own name is named alone, as before.</summary>
		[TestMethod]
		public void AnAlertOnAnOther_SaysThePatientsWords() {
			EnsureOther();
			long patNum=NewPatient();
			AllergyDef allergyDefNamed=AllergyDefT.CreateAllergyDef(Unique("Pollen"));
			AllergyDef allergyDefOther=AllergyDefs.GetForName("Other");
			DiseaseDef diseaseDefOther=DiseaseDefs.GetForName("Other");
			foreach((long allergyDefNum,string reaction) in new[] { (allergyDefOther.AllergyDefNum,"Walked kiwi"),(allergyDefOther.AllergyDefNum,"Blue plum"),(allergyDefNamed.AllergyDefNum,"Rash") }) {
				Allergies.Insert(new Allergy { PatNum=patNum,AllergyDefNum=allergyDefNum,Reaction=reaction,StatusIsActive=true });
			}
			Diseases.Insert(new Disease { PatNum=patNum,DiseaseDefNum=diseaseDefOther.DiseaseDefNum,PatNote="Sleepy knee",ProbStatus=ProblemStatus.Active });
			string alert=GetAlert(patNum,NewRxDefWithAlert(allergyDefNum:allergyDefOther.AllergyDefNum));
			StringAssert.Contains(alert,"Other (Walked kiwi)");
			StringAssert.Contains(alert,"Other (Blue plum)");
			StringAssert.Contains(GetAlert(patNum,NewRxDefWithAlert(diseaseDefNum:diseaseDefOther.DiseaseDefNum)),"Other (Sleepy knee)");
			alert=GetAlert(patNum,NewRxDefWithAlert(allergyDefNum:allergyDefNamed.AllergyDefNum));
			StringAssert.Contains(alert,allergyDefNamed.Description);
			Assert.IsFalse(alert.Contains("Rash"),alert);
		}

		///<summary>Bug 42: the allergy got a second definition of the same name, and the alert on the first one did not fire. isMedication: the record names a medication the
		///practice's definition is not linked to.</summary>
		[TestMethod]
		public void Reconcile_AnAllergyThePracticeHasByName_KeepsItsAlert() {
			foreach((bool isHidden,bool isMedication) in new[] { (false,false),(true,false),(false,true) }) {
				Patient patient=Patients.GetPat(NewPatient());
				string name=Unique("Latex");
				AllergyDef allergyDef=AllergyDefT.CreateAllergyDef(name,isHidden:isHidden);
				long rxDefNum=NewRxDefWithAlert(allergyDefNum:allergyDef.AllergyDefNum);
				long medicationNum=isMedication ? MedicationT.CreateMedication(Unique("Med")).MedicationNum : 0;
				WindowRig.Run(() => {
					using FormReconcileAllergy formReconcileAllergy=new FormReconcileAllergy(patient) { ListAllergiesNew=new List<Allergy> { new Allergy { IsNew=true,StatusIsActive=true,Reaction="" } },
						ListAllergyDefsNew=new List<AllergyDef> { new AllergyDef { Description=name.ToUpper(),MedicationNum=medicationNum,IsNew=true } } };
					Load(formReconcileAllergy,"FormReconcileAllergy_Load");
					WindowRig.Call(formReconcileAllergy,"butSave_Click");
				});
				string what=(isHidden ? "hidden" : "shown")+(isMedication ? ", a medication" : "");
				StringAssert.Contains(GetAlert(patient.PatNum,rxDefNum),name,what);
				Assert.AreEqual(allergyDef.AllergyDefNum,Allergies.GetAll(patient.PatNum,true).Single().AllergyDefNum,what);
				Assert.AreEqual("1",CountDefs("allergydef","Description",name),what);
				Assert.AreEqual(isHidden,AllergyDefs.GetOne(allergyDef.AllergyDefNum).IsHidden,"A hidden one stays hidden.");
			}
		}

		///<summary>The one that is not hidden is taken when there are two.</summary>
		[TestMethod]
		public void Reconcile_AProblemThePracticeHasByName_KeepsItsAlert() {
			foreach((bool isHidden,string snomedCode) in new[] { (false,""),(true,""),(false,"73211009") }) {
				Patient patient=Patients.GetPat(NewPatient());
				string name=Unique("Diabetes");
				if(!isHidden) {
					NewDiseaseDef(name,isHidden:true);
				}
				DiseaseDef diseaseDef=NewDiseaseDef(name,isHidden);
				long rxDefNum=NewRxDefWithAlert(diseaseDefNum:diseaseDef.DiseaseDefNum);
				ReconcileProblem(patient,name.ToUpper(),snomedCode);
				string what=(isHidden ? "hidden" : "shown")+" "+snomedCode;
				StringAssert.Contains(GetAlert(patient.PatNum,rxDefNum),name,what);
				Assert.AreEqual(diseaseDef.DiseaseDefNum,Diseases.Refresh(patient.PatNum).Single().DiseaseDefNum,what);
			}
		}

		private static void ReconcileProblem(Patient patient,string name,string snomedCode) {
			WindowRig.Run(() => {
				using FormReconcileProblem formReconcileProblem=new FormReconcileProblem(patient) { ListDiseasesNew=new List<Disease> { new Disease { IsNew=true,PatNote="" } },
					ListDiseaseDefsNew=new List<DiseaseDef> { new DiseaseDef { DiseaseName=name,ICD9Code="",Icd10Code="",SnomedCode=snomedCode,IsNew=true } } };
				formReconcileProblem.ListDiseasesNew[0].PatNum=patient.PatNum;
				Load(formReconcileProblem,"FormReconcileProblem_Load");
				WindowRig.Call(formReconcileProblem,"butSave_Click");
			});
			DiseaseDefs.RefreshCache();
		}

		///<summary>Bug 59: a problem without a code became the first problem of the list that has none.</summary>
		[TestMethod]
		public void Reconcile_AProblemWithoutACode_IsNotAnotherOneWithoutACode() {
			Patient patient=Patients.GetPat(NewPatient());
			NewDiseaseDef(Unique("Another without a code"));
			string name=Unique("New problem");
			ReconcileProblem(patient,name,"");
			Assert.AreEqual(name,DiseaseDefs.GetName(Diseases.Refresh(patient.PatNum).Single().DiseaseDefNum));
		}

		///<summary>Bug 42, for a checkbox of an eForm whose allergy is hidden in the list: by the import window and by the form itself.</summary>
		[TestMethod]
		public void EForm_ACheckedAllergyOrProblemThatIsHidden_KeepsItsAlert() {
			foreach(bool isWindow in new[] { true,false }) {
				long patNum=NewPatient();
				string allergy=Unique("Latex");
				string problem=Unique("Diabetes");
				long rxDefNumAllergy=NewRxDefWithAlert(allergyDefNum:AllergyDefT.CreateAllergyDef(allergy,isHidden:true).AllergyDefNum);
				long rxDefNumProblem=NewRxDefWithAlert(diseaseDefNum:NewDiseaseDef(problem,isHidden:true).DiseaseDefNum);
				EForm eForm=NewEForm(patNum,allergy,problem);
				if(isWindow) {
					Import(eForm);
				}
				else {
					ImportByItself(eForm);
				}
				StringAssert.Contains(GetAlert(patNum,rxDefNumAllergy),allergy,isWindow ? "the window" : "the form");
				StringAssert.Contains(GetAlert(patNum,rxDefNumProblem),problem,isWindow ? "the window" : "the form");
				Assert.AreEqual("1",CountDefs("allergydef","Description",allergy));
				Assert.AreEqual("1",CountDefs("diseasedef","DiseaseName",problem));
			}
		}

		///<summary>Bug 42, for Add while an "Other" allergy or problem is converted: the one of that name is taken, also a hidden one.</summary>
		[TestMethod]
		public void OtherConversion_AddOfANameTheListHas_TakesThatOne() {
			string allergy=Unique("Latex");
			AllergyDef allergyDef=AllergyDefT.CreateAllergyDef(allergy,isHidden:true);
			string problem=Unique("Diabetes");
			DiseaseDef diseaseDef=NewDiseaseDef(problem,isHidden:true);
			List<string> listMessages=WindowRig.Run(() => {
				using FormAllergyDefEdit formAllergyDefEdit=new FormAllergyDefEdit { AllergyDefCur=new AllergyDef { IsNew=true,Description=allergy.ToUpper() },IsForConvert=true };
				Load(formAllergyDefEdit,"FormAllergyDefEdit_Load");
				WindowRig.Call(formAllergyDefEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formAllergyDefEdit.DialogResult);
				Assert.AreEqual(allergyDef.AllergyDefNum,formAllergyDefEdit.AllergyDefCur.AllergyDefNum);
				using FormDiseaseDefs formDiseaseDefs=new FormDiseaseDefs { IsSelectionMode=true,TextOtherToConvert=problem };
				Load(formDiseaseDefs,"FormDiseaseDefs_Load");
				Assert.AreEqual(true,typeof(FormDiseaseDefs).GetMethod("PickSameNameForOtherConvert",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(formDiseaseDefs,new object[] { problem.ToUpper() }));
				typeof(FormDiseaseDefs).GetMethod("FormDiseaseDefs_FormClosing",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(formDiseaseDefs,new object?[] { null,new FormClosingEventArgs(CloseReason.None,false) });
				Assert.AreEqual(diseaseDef.DiseaseDefNum,formDiseaseDefs.ListDiseaseDefsSelected.Single().DiseaseDefNum);
			});
			Assert.AreEqual(2,listMessages.Count);
			Assert.AreEqual("1",CountDefs("allergydef","Description",allergy));
		}

		///<summary>Bug 60: the import window failed for a patient with an allergy whose definition is hidden.</summary>
		[TestMethod]
		public void EFormImport_OpensForAPatientWithAHiddenAllergy() {
			long patNum=NewPatient();
			string allergy=Unique("Pollen");
			AllergyT.CreateAllergy(patNum,AllergyDefT.CreateAllergyDef(allergy,isHidden:true).AllergyDefNum,"");
			Import(NewEForm(patNum,allergy,Unique("Asthma")));
			Assert.AreEqual(1,Allergies.GetAll(patNum,true).Count,"Checked in the form, and there already.");
		}

		///<summary>Bug 42, for a name the patient types into an eForm: a hidden one became "Other", without its alert.</summary>
		[TestMethod]
		public void EForm_ATypedAllergyThatIsHidden_KeepsItsAlert() {
			foreach(bool isWindow in new[] { true,false }) {
				long patNum=NewPatient();
				string allergy=Unique("Latex");
				long rxDefNum=NewRxDefWithAlert(allergyDefNum:AllergyDefT.CreateAllergyDef(allergy,isHidden:true).AllergyDefNum);
				EForm eForm=new EForm { PatNum=patNum,ListEFormFields=new List<EFormField> {
					new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink="allergiesOther",ValueString=allergy.ToLower()+", "+Unique("Unknown"),ValueLabel="" } } };
				if(isWindow) {
					Import(eForm);
				}
				else {
					ImportByItself(eForm);
				}
				string what=isWindow ? "the window" : "the form";
				StringAssert.Contains(GetAlert(patNum,rxDefNum),allergy,what);
				Assert.AreEqual(2,Allergies.GetAll(patNum,true).Count,what+": the unknown one is an Other entry, as before.");
			}
		}

		///<summary>Bug 62: a Yes on a medical history sheet to an allergy or problem that is hidden in the list, or written in another case, or no longer in it, was imported as nothing, and nobody
		///was told.</summary>
		[TestMethod]
		public void MedicalHistorySheet_AYes_IsNeverLeftOut() {
			long patNum=NewPatient();
			string hidden=Unique("Latex");
			string otherCase=Unique("Pollen");
			string gone=Unique("Dust");
			long rxDefNumHidden=NewRxDefWithAlert(allergyDefNum:AllergyDefT.CreateAllergyDef(hidden,isHidden:true).AllergyDefNum);
			AllergyDefT.CreateAllergyDef(otherCase);
			string problemHidden=Unique("Diabetes");
			string problemGone=Unique("Asthma");
			long rxDefNumProblem=NewRxDefWithAlert(diseaseDefNum:NewDiseaseDef(problemHidden,isHidden:true).DiseaseDefNum);
			SheetField Yes(string fieldName) {
				return new SheetField { FieldType=SheetFieldType.CheckBox,FieldName=fieldName,FieldValue="X",RadioButtonValue="Y" };
			}
			EnsureOther();
			for(int i=0;i<2;i++) {//imported again, nothing is added twice
				Sheet sheet=new Sheet { SheetType=SheetTypeEnum.MedicalHistory,PatNum=patNum,DateTimeSheet=DateTime.Now,Description="Synthetic history",SheetFields=new List<SheetField> {
					Yes("allergy:"+hidden),Yes("allergy:"+otherCase.ToUpper()),Yes("allergy:"+gone),Yes("problem:"+problemHidden),Yes("problem:"+problemGone) } };
				WindowRig.Run(() => {
					using FormSheetImport formSheetImport=new FormSheetImport { SheetCur=sheet };
					Load(formSheetImport,"FormSheetImport_Load");
					WindowRig.Call(formSheetImport,"butImport_Click");
				});
				DiseaseDefs.RefreshCache();
				CollectionAssert.AreEquivalent(new[] { hidden+" ",otherCase+" ","Other "+gone },Allergies.GetAll(patNum,true).ConvertAll(x => AllergyDefs.GetDescription(x.AllergyDefNum)+" "+x.Reaction));
				CollectionAssert.AreEquivalent(new[] { problemHidden+" ","Other "+problemGone },Diseases.Refresh(patNum).ConvertAll(x => DiseaseDefs.GetName(x.DiseaseDefNum)+" "+x.PatNote));
				Assert.IsTrue(AllergyDefs.GetForName(gone)==null && DiseaseDefs.GetForName(problemGone)==null,"Nothing goes into the practice's lists without a tick.");
			}
			StringAssert.Contains(GetAlert(patNum,rxDefNumHidden),hidden);
			StringAssert.Contains(GetAlert(patNum,rxDefNumProblem),problemHidden);
		}

		///<summary>Bug 62: an old inactive row beside the active one stays as it is; only inactive ones: one is set active.</summary>
		[TestMethod]
		public void MedicalHistorySheet_AYes_LeavesOneActiveRow() {
			long patNum=NewPatient();
			string allergy=Unique("Latex");
			long allergyDefNum=AllergyDefT.CreateAllergyDef(allergy).AllergyDefNum;
			Allergies.Insert(new Allergy { PatNum=patNum,AllergyDefNum=allergyDefNum,StatusIsActive=false });
			WindowRig.Run(() => SheetImportHealth.AddAllergy(patNum,allergy,isAddedToList:false));
			Assert.AreEqual("True",string.Join(",",Allergies.GetAll(patNum,true).ConvertAll(x => x.StatusIsActive)));
			Allergies.Insert(new Allergy { PatNum=patNum,AllergyDefNum=allergyDefNum,StatusIsActive=true });
			Allergy allergyFirst=Allergies.GetAll(patNum,true)[0];
			allergyFirst.StatusIsActive=false;
			Allergies.Update(allergyFirst);
			WindowRig.Run(() => SheetImportHealth.AddAllergy(patNum,allergy,isAddedToList:false));
			CollectionAssert.AreEquivalent(new[] { false,true },Allergies.GetAll(patNum,true).ConvertAll(x => x.StatusIsActive));
		}

		///<summary>Bug 42: a hidden "Other" is used for what the list does not have, by the window and by the form itself; it got a second one.</summary>
		[TestMethod]
		public void EForm_AnUnknownAllergy_TakesTheHiddenOther() {
			AllergyDef allergyDefOther=AllergyDefs.GetForName("Other")??AllergyDefT.CreateAllergyDef("Other");
			bool isHiddenOld=allergyDefOther.IsHidden;
			string countBefore=CountDefs("allergydef","Description","Other");
			try {
				DataCore.NonQ("UPDATE allergydef SET IsHidden=1 WHERE Description='Other'");
				foreach(bool isWindow in new[] { true,false }) {
					long patNum=NewPatient();
					EForm eForm=new EForm { PatNum=patNum,ListEFormFields=new List<EFormField> {
						new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink="allergiesOther",ValueString=Unique("Unknown"),ValueLabel="" } } };
					if(isWindow) {
						Import(eForm);
					}
					else {
						ImportByItself(eForm);
					}
					Assert.AreEqual("Other",AllergyDefs.GetDescription(Allergies.GetAll(patNum,true).Single().AllergyDefNum));
					Assert.AreEqual(countBefore,CountDefs("allergydef","Description","Other"),isWindow ? "the window" : "the form");
				}
			}
			finally {
				DataCore.NonQ("UPDATE allergydef SET IsHidden="+(isHiddenOld ? "1" : "0")+" WHERE AllergyDefNum="+allergyDefOther.AllergyDefNum);
			}
		}
		#endregion Prescription alerts and the definitions made on the way (bugs 42, 59, 60, 62)

		#region Lists of the setup (bug 127)
		///<summary>Bug 127: no window told the other computers, which offered the old list until they were started again.</summary>
		[TestMethod]
		public void VaccinesManufacturersAndUnits_EverySaveAndDelete_TellsTheOtherComputers() {
			List<InvalidType> listInvalidTypes=new List<InvalidType>();
			void Handler(object? sender,ValidEventArgs validEventArgs) {
				if(!validEventArgs.OnlyLocal && !validEventArgs.IsSignalSent) {
					listInvalidTypes.AddRange(validEventArgs.ITypes);
				}
			}
			void AssertTold(string what,Action action) {
				listInvalidTypes.Clear();
				WindowRig.Run(action,form => {//Delete? OK
					form.BeginInvoke(new Action(() => ((System.Windows.Forms.Button)form.Controls.Find("butOK",true).Single()).PerformClick()));
					return true;
				});
				CollectionAssert.AreEqual(new[] { InvalidType.Vaccines },listInvalidTypes,what);
			}
			DrugManufacturer drugManufacturer=new DrugManufacturer();
			DrugUnit drugUnit=new DrugUnit();
			VaccineDef vaccineDef=new VaccineDef();
			void EditManufacturer(bool isNew,string method) {
				FrmDrugManufacturerEdit frmDrugManufacturerEdit=new FrmDrugManufacturerEdit { IsNew=isNew,DrugManufacturerCur=drugManufacturer };
				WindowRig.Get<WpfControls.UI.TextBox>(frmDrugManufacturerEdit,"textManufacturerName").Text=Unique("Example");
				WindowRig.Get<WpfControls.UI.TextBox>(frmDrugManufacturerEdit,"textManufacturerCode").Text=Guid.NewGuid().ToString("N").Substring(0,8);
				WindowRig.Call(frmDrugManufacturerEdit,method);
			}
			void EditUnit(bool isNew,string method) {
				FrmDrugUnitEdit frmDrugUnitEdit=new FrmDrugUnitEdit { IsNew=isNew,DrugUnitCur=drugUnit };
				WindowRig.Get<WpfControls.UI.TextBox>(frmDrugUnitEdit,"textUnitIdentifier").Text=Guid.NewGuid().ToString("N").Substring(0,8);
				WindowRig.Get<WpfControls.UI.TextBox>(frmDrugUnitEdit,"textUnitText").Text=Unique("unit");
				WindowRig.Call(frmDrugUnitEdit,method);
			}
			void EditVaccine(bool isNew,string method) {
				DrugManufacturers.RefreshCache();
				vaccineDef.DrugManufacturerNum=drugManufacturer.DrugManufacturerNum;
				using FormVaccineDefEdit formVaccineDefEdit=new FormVaccineDefEdit { IsNew=isNew,VaccineDefCur=vaccineDef };
				Load(formVaccineDefEdit,"FormVaccineDefEdit_Load");
				WindowRig.Get<Control>(formVaccineDefEdit,"textCVXCode").Text="998";
				WindowRig.Get<Control>(formVaccineDefEdit,"textVaccineName").Text=Unique("Example");
				WindowRig.Call(formVaccineDefEdit,method);
			}
			DataValid.EventInvalid+=Handler;
			try {
				foreach((string what,bool isNew,string method) in new[] { ("added",true,"butSave_Click"),("changed",false,"butSave_Click") }) {
					AssertTold("a manufacturer is "+what,() => EditManufacturer(isNew,method));
					AssertTold("a unit is "+what,() => EditUnit(isNew,method));
					AssertTold("a vaccine is "+what,() => EditVaccine(isNew,method));
				}
				AssertTold("a vaccine is deleted",() => EditVaccine(false,"butDelete_Click"));
				AssertTold("a unit is deleted",() => EditUnit(false,"butDelete_Click"));
				AssertTold("a manufacturer is deleted",() => EditManufacturer(false,"butDelete_Click"));
			}
			finally {
				DataValid.EventInvalid-=Handler;
				VaccineDefs.RefreshCache();
				DrugManufacturers.RefreshCache();
				DrugUnits.RefreshCache();
			}
			Assert.AreEqual("0",Scalar("SELECT (SELECT COUNT(*) FROM vaccinedef WHERE VaccineDefNum="+vaccineDef.VaccineDefNum+")+(SELECT COUNT(*) FROM drugunit WHERE DrugUnitNum="+drugUnit.DrugUnitNum
				+")+(SELECT COUNT(*) FROM drugmanufacturer WHERE DrugManufacturerNum="+drugManufacturer.DrugManufacturerNum+")"));
		}
		#endregion Lists of the setup (bug 127)

		#region Tobacco cessation (READS-CLINICAL, C1)
		///<summary>The note of a cessation medication stood in the column Declined, and the row was sorted as one that was declined.</summary>
		[TestMethod]
		public void CessationMedication_ItsNoteIsInDocumentation_AndNotUnderDeclined() {
			Patient patient=Patients.GetPat(NewPatient());
			const long RXCUI=999000111;
			DataCore.NonQ("INSERT INTO rxnorm (RxCui,MmslCode,Description) VALUES ('"+RXCUI+"','','Samplenicotine 14 mg patch')");
			long ehrCodeNum=OpenPmsDentalBusiness.Crud.EhrCodeCrud.Insert(new EhrCode { MeasureIds="",ValueSetName="Synthetic",ValueSetOID=CqmCatalog.OID_TOBACCO_PHARMACOTHERAPY,QDMCategory="",CodeValue=RXCUI.ToString(),
				Description="Samplenicotine 14 mg patch",CodeSystem="RXNORM",CodeSystemOID="" });
			OpenPmsDentalBusiness.Crud.MedicationPatCrud.Insert(new MedicationPat { PatNum=patient.PatNum,RxCui=RXCUI,MedDescript="Samplenicotine",PatNote="One patch a day",DateStart=new DateTime(2026,3,4) });
			EhrCodes.UpdateList();
			EhrCodes.Listt.ForEach(x => x.IsInDb=true);//as with whole lists of codes
			try {
				WindowRig.Run(() => {
					using FormMedical formMedical=new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient);
					using FormEhrPatientSmoking formEhrPatientSmoking=new FormEhrPatientSmoking { PatCur=patient };
					foreach(Form form in new Form[] { formMedical,formEhrPatientSmoking }) {
						WindowRig.Call(form,"FillGridInterventions");
						GridOD gridOD=WindowRig.Get<GridOD>(form,"gridInterventions");
						Assert.AreEqual(1,gridOD.ListGridRows.Count,form.Name);
						Dictionary<string,string> dictCells=Enumerable.Range(0,gridOD.Columns.Count).ToDictionary(x => gridOD.Columns[x].Heading,x => gridOD.ListGridRows[0].Cells[x].Text);
						Assert.AreEqual("Samplenicotine 14 mg patch",dictCells["Description"],form.Name);
						Assert.AreEqual("",dictCells["Declined"],form.Name);
						Assert.AreEqual("One patch a day",dictCells["Documentation"],form.Name);
					}
				});
			}
			finally {
				DataCore.NonQ("DELETE FROM rxnorm WHERE RxCui='"+RXCUI+"'");
				DataCore.NonQ("DELETE FROM ehrcode WHERE EhrCodeNum="+ehrCodeNum);
				EhrCodes.UpdateList();
			}
		}
		#endregion Tobacco cessation (READS-CLINICAL, C1)

		#region The smoking status and the rules (READS-CLINICAL, C3 and C4)
		///<summary>With nothing selected in the box of the smoking statuses Save wrote "2" over the patient's status: the box is empty without the EHR features, and it selected nothing for a SNOMED CT code that is not one of
		///its eight. A code whose list was not imported was shown as None, and Save cleared it. A "2" from then goes with the next Save.</summary>
		[TestMethod]
		public void SmokingStatus_ThatTheBoxDoesNotSelect_IsKept() {
			const string OTHER_CODE="999000222";
			const string UNKNOWN_CODE="999000333";//not in the list
			bool isEhrShown=PrefC.GetBool(PrefName.ShowFeatureEhr);
			DataCore.NonQ("INSERT INTO snomed (SnomedCode,Description) VALUES ('"+OTHER_CODE+"','Synthetic smoking status')");
			void AssertShown(Form form,string smokingSnoMed) {
				string text=WindowRig.Get<System.Windows.Forms.ComboBox>(form,"comboSmokeStatus").Text;
				if(smokingSnoMed=="" || smokingSnoMed=="2") {
					Assert.AreEqual("None",text);
				}
				else if(smokingSnoMed==OTHER_CODE) {
					Assert.AreEqual("Synthetic smoking status",text);
				}
				else if(smokingSnoMed==UNKNOWN_CODE) {
					Assert.AreEqual(UNKNOWN_CODE+" (unknown code)",text);
				}
				else {
					Assert.AreNotEqual("None",text);
				}
			}
			try {
				foreach((bool isEhr,string smokingSnoMed,string expected) in new[] { (false,"266919005","266919005"),(false,OTHER_CODE,OTHER_CODE),(false,"",""),(true,"266919005","266919005"),(true,OTHER_CODE,OTHER_CODE),(true,"",""),(true,"2",""),(false,"2",""),(false,UNKNOWN_CODE,UNKNOWN_CODE),
					(true,UNKNOWN_CODE,UNKNOWN_CODE) })
				{
					Prefs.UpdateBool(PrefName.ShowFeatureEhr,isEhr);
					Patient patient=Patients.GetPat(NewPatient());
					DataCore.NonQ("UPDATE patient SET SmokingSnoMed='"+smokingSnoMed+"' WHERE PatNum="+patient.PatNum);
					string GetStored() => Scalar("SELECT SmokingSnoMed FROM patient WHERE PatNum="+patient.PatNum);
					WindowRig.Run(() => {
						patient=Patients.GetPat(patient.PatNum);
						using FormMedical formMedical=new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient);
						Load(formMedical,"FormMedical_Load");
						if(isEhr) {
							AssertShown(formMedical,smokingSnoMed);
						}
						WindowRig.Call(formMedical,"butSave_Click");
						Assert.AreEqual(expected,GetStored(),"Medical, EHR "+isEhr+", "+smokingSnoMed);
						if(!isEhr) {
							return;
						}
						DataCore.NonQ("UPDATE patient SET SmokingSnoMed='"+smokingSnoMed+"' WHERE PatNum="+patient.PatNum);
						using FormEhrPatientSmoking formEhrPatientSmoking=new FormEhrPatientSmoking { PatCur=Patients.GetPat(patient.PatNum) };
						Load(formEhrPatientSmoking,"FormPatientSmoking_Load");
						AssertShown(formEhrPatientSmoking,smokingSnoMed);
						WindowRig.Call(formEhrPatientSmoking,"butSave_Click");
						Assert.AreEqual(expected,GetStored(),"Smoking status, "+smokingSnoMed);
					});
				}
			}
			finally {
				Prefs.UpdateBool(PrefName.ShowFeatureEhr,isEhrShown);
				DataCore.NonQ("DELETE FROM snomed WHERE SnomedCode='"+OTHER_CODE+"'");
			}
		}

		///<summary>What is stored for the patient, read for the rules; the rules themselves are in EhrTests (DecisionRuleCases.json).</summary>
		[TestMethod]
		public void ARuleForClinicalDecisions_CountsWhatIsBeingAdded_AndWhatIsStored() {
			Patient patient=Patients.GetPat(NewPatient());
			long NewProblem(string name) {
				DiseaseDef diseaseDef=new DiseaseDef { DiseaseName=Unique(name),ICD9Code="",Icd10Code="",SnomedCode="" };
				return diseaseDef.DiseaseDefNum=DiseaseDefs.Insert(diseaseDef);
			}
			long problemStored=NewProblem("Stored");
			long problemResolved=NewProblem("Resolved");
			AllergyDef allergyDef=new AllergyDef { Description=Unique("Example allergy") };
			allergyDef.AllergyDefNum=AllergyDefs.Insert(allergyDef);
			Medication medication=new Medication { MedName=Unique("Examplolol"),Notes="" };
			medication.MedicationNum=Medications.Insert(medication);
			DiseaseDefs.RefreshCache();
			Medications.RefreshCache();
			Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=problemStored,PatNote="" });
			Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=problemResolved,PatNote="",ProbStatus=ProblemStatus.Resolved });
			Allergies.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=allergyDef.AllergyDefNum,Reaction="",StatusIsActive=true });
			List<long> listEhrTriggerNums=new List<long>();
			void AddRule(string description,params long[] arrayProblems) {
				listEhrTriggerNums.Add(EhrTriggers.Insert(new EhrTrigger { Description=description,ProblemDefNumList=string.Concat(arrayProblems.Select(x => " "+x+" ")),ProblemSnomedList="",ProblemIcd9List="",ProblemIcd10List="",
					MedicationNumList=" "+medication.MedicationNum+" ",RxCuiList="",CvxList="",AllergyDefNumList=" "+allergyDef.AllergyDefNum+" ",DemographicsList="",LabLoincList="",VitalLoincList="",Instructions="",Bibliography="",
					Cardinality=MatchCardinality.All }));
			}
			try {
				AddRule("Holds",problemStored);
				AddRule("Does not hold",problemStored,problemResolved);
				Assert.AreEqual(0,EhrTriggers.TriggerMatch(medication,patient).Count,"Not the patient's.");
				CDSIntervention cdsIntervention=EhrTriggers.TriggerMatch(medication,patient,isNew:true).Single();
				Assert.AreEqual("Holds",cdsIntervention.EhrTrigger.Description);
				StringAssert.Contains(cdsIntervention.InterventionMessage,"  - "+medication.MedName+"\r\n");
				StringAssert.Contains(cdsIntervention.InterventionMessage,"  -(Allergy) "+allergyDef.Description+"\r\n");
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedicationNum=medication.MedicationNum,PatNote="",MedDescript="" });
				Assert.AreEqual("Holds",EhrTriggers.TriggerMatch(medication,patient).Single().EhrTrigger.Description);
				Assert.AreEqual("Holds",EhrTriggers.TriggerMatch(allergyDef,patient).Single().EhrTrigger.Description);
			}
			finally {
				listEhrTriggerNums.ForEach(x => DataCore.NonQ("DELETE FROM ehrtrigger WHERE EhrTriggerNum="+x));
			}
		}

		///<summary>Medical read the whole list of medications again at each filling, which hid that a medication made for an intervention was told to nobody.</summary>
		[TestMethod]
		public void AMedicationMadeForAnIntervention_IsToldToTheOtherComputers_Once() {
			const string RXCUI="999000444";
			List<InvalidType> listInvalidTypes=new List<InvalidType>();
			void Handler(object? sender,ValidEventArgs validEventArgs) {
				if(!validEventArgs.OnlyLocal && !validEventArgs.IsSignalSent) {
					listInvalidTypes.AddRange(validEventArgs.ITypes);
				}
			}
			DataValid.EventInvalid+=Handler;
			try {
				Medication medication=ClinicalL.GetOrMakeMedication(RXCUI)!;
				Assert.AreEqual(medication.MedicationNum,medication.GenericNum);
				Assert.AreEqual(medication.MedicationNum,Medications.GetMedication(medication.MedicationNum).MedicationNum,"In this computer's list.");
				Assert.AreEqual(medication.MedicationNum,ClinicalL.GetOrMakeMedication(RXCUI)!.MedicationNum);
				CollectionAssert.AreEqual(new[] { InvalidType.Medications },listInvalidTypes);
			}
			finally {
				DataValid.EventInvalid-=Handler;
				DataCore.NonQ("DELETE FROM medication WHERE RxCui="+RXCUI);
				Medications.RefreshCache();
			}
		}
		#endregion The smoking status and the rules (READS-CLINICAL, C3 and C4)
	}
}
