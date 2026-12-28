// A dental school's classes, courses, requirements, grading scales and evaluations, and after them the checks of Database Maintenance for the health history and the chart.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClinicalRows;
using static ApiTrialTests.Actions.ClinicalWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ClinicalSchoolActions {
		///<summary>A key that no row has.</summary>
		private const string GONE="6999999";

		public static readonly TrialAction[] Actions=new[] {
			#region Classes and courses
			AtSchool("A class is added",ArrangeSchool,x => Show(x,new FormSchoolClassEdit { IsNew=true,SchoolClassCur=new SchoolClass() },form => {
				Type(form,"textGradYear","2031");
				Type(form,"textDescript","Trial evening class");
				Press(form,"butSave_Click");
			})),
			AtSchool("A class gets another year",ArrangeSchool,x => Show(x,new FormSchoolClassEdit { SchoolClassCur=GetClass(x,"second class") },form => {
				Type(form,"textGradYear","2032");
				Press(form,"butSave_Click");
			})),
			AtSchool("A class is deleted",ArrangeSchool,x => Show(x,new FormSchoolClassEdit { SchoolClassCur=GetClass(x,"second class") },form => Press(form,"butDelete_Click"))),
			AtSchool("A class with students is deleted",ArrangeSchool,x => Show(x,new FormSchoolClassEdit { SchoolClassCur=GetClass(x,"class") },form => Press(form,"butDelete_Click")),"it is in use, so the window refuses"),
			AtSchool("A course is added",ArrangeSchool,x => Show(x,new FormSchoolCourseEdit(new SchoolCourse()) { IsNew=true },form => {
				Type(form,"textCourseID","TR 303");
				Type(form,"textDescript","Trial surgery");
				Press(form,"butSave_Click");
			})),
			AtSchool("A course gets another name",ArrangeSchool,x => Show(x,new FormSchoolCourseEdit(GetCourse(x,"second course")),form => {
				Type(form,"textDescript","Trial crowns and bridges");
				Press(form,"butSave_Click");
			})),
			AtSchool("A course is deleted",ArrangeSchool,x => Show(x,new FormSchoolCourseEdit(GetCourse(x,"second course")),form => Press(form,"butDelete_Click"))),
			AtSchool("A course with requirements is deleted",ArrangeRequirements,x => Show(x,new FormSchoolCourseEdit(GetCourse(x,"course")),form => Press(form,"butDelete_Click")),"it is in use, so the window refuses"),
			#endregion Classes and courses

			#region Requirements
			AtSchool("A requirement is added to a course",ArrangeRequirements,x => InRequirements(x,form => {
				Answer(x,nameof(FormReqNeededEdit),y => {
					Type(y,"textDescript","Third filling");
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
				Press(form,"butSave_Click");
			})),
			AtSchool("A requirement of a course gets another name",ArrangeRequirements,x => EditRequirement(x,y => {
				Type(y,"textDescript","First filling, upper jaw");
				Press(y,"butSave_Click");
			})),
			AtSchool("A requirement of a course is deleted",ArrangeRequirements,x => EditRequirement(x,y => Press(y,"butDelete_Click"))),
			AtSchool("The requirements of a course are copied to another class",ArrangeRequirements,x => InRequirements(x,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboClassTo").SelectedIndex=IndexOfClass(x,"second class");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboCourseTo").SelectedIndex=IndexOfCourse(x,"course");
				Press(form,"butCopy_Click");
				Press(form,"butSave_Click");
			})),
			AtSchool("All requirements of a course are deleted",ArrangeRequirements,x => InRequirements(x,form => {
				Press(form,"butDeleteReq_Click");
				Press(form,"butSave_Click");
			})),
			AtSchool("A student completes a requirement",ArrangeRequirements,x => Show(x,new FormReqStudentEdit { ReqStudentCur=ReqStudents.GetOne(x.Keys["student's requirement"]) },form => {
				Type(form,"textDateCompleted",DateTime.Today.AddDays(-1).ToShortDateString());
				Get<OpenPmsDental.UI.ComboBox>(form,"comboInstructor").SetSelectedProvNum(x.Keys["instructor"]);
				Press(form,"butSave_Click");
			})),
			AtSchool("A student's requirement is deleted",ArrangeRequirements,x => Show(x,new FormReqStudentEdit { ReqStudentCur=ReqStudents.GetOne(x.Keys["student's requirement"]) },form => {
				Press(form,"butDelete_Click");
			})),
			AtSchool("A student's requirement that the course no longer has is deleted",x => {
				ArrangeRequirements(x);
				DataCore.NonQ("UPDATE reqstudent SET ReqNeededNum="+GONE+" WHERE ReqNeededNum="+POut.Long(x.Keys["requirement"]));
			},x => Show(x,new FormReqStudentEdit { ReqStudentCur=ReqStudents.GetOne(x.Keys["student's requirement"]) },form => Press(form,"butDelete_Click")),"the program refuses it, the API does not (CHART 41)"),
			AtSchool("A requirement is attached to an appointment",ArrangeAttached,x => InAppointment(x,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboInstructor").SetSelectedProvNum(x.Keys["instructor"]);
				ChooseStudent(x,form);
				Get<GridOD>(form,"gridReqs").SetSelected(1,true);
				Press(form,"butAdd_Click");
				Press(form,"butSave_Click");
			})),
			AtSchool("A requirement is taken off an appointment",ArrangeAttached,x => InAppointment(x,form => {
				Get<GridOD>(form,"gridAttached").SetSelected(0,true);
				Press(form,"butRemove_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A requirement is taken off an appointment while somebody attaches another",ArrangeAttached,x => TasksCommlogWindows.InWindow(x,(FormReqAppt)x.Kept["window"],form => {
				Get<GridOD>(form,"gridAttached").SetSelected(0,true);
				Press(form,"butRemove_Click");
				Press(form,"butSave_Click");
			})) {
				User=TrialUser.Administrator,
				Read=x => {
					FormReqAppt formReqAppt=new FormReqAppt { AptNum=x.Keys["appointment"],PatNum=x.Keys["patient"] };
					formReqAppt.Show();
					x.Kept["window"]=formReqAppt;
				},
				Between=x => DataCore.NonQ("UPDATE reqstudent SET AptNum="+POut.Long(x.Keys["appointment"])+",PatNum="+POut.Long(x.Keys["patient"])
					+" WHERE ReqStudentNum="+POut.Long(x.Keys["student's second requirement"])),
			},
			#endregion Requirements

			#region Grading scales
			AtSchool("A grading scale is added with two grades",ArrangeScales,x => InScales(x,form => {
				Answer(x,nameof(FormGradingScaleEdit),y => {
					Type(y,"textDescription","Trial pass or fail");
					Get<OpenPmsDental.UI.ComboBox>(y,"comboScaleType").SelectedIndex=0;
					AddGrade(x,y,"1","Pass","Passed");
					AddGrade(x,y,"0","Fail","Failed");
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})),
			AtSchool("A new grading scale is given up",ArrangeScales,x => InScales(x,form => {
				Answer(x,nameof(FormGradingScaleEdit),y => {
					AddGrade(x,y,"1","Pass","Passed");
					y.DialogResult=DialogResult.Cancel;
				});
				Press(form,"butAdd_Click");
			}),"the scale the window made goes with Cancel"),
			AtSchool("A grading scale gets another name and one more grade",ArrangeScales,x => EditScale(x,y => {
				Type(y,"textDescription","Trial letters with a C");
				AddGrade(x,y,"2","C","Enough");
				Press(y,"butSave_Click");
			})),
			AtSchool("A grade of a grading scale is deleted",ArrangeScales,x => EditScale(x,y => {
				Answer(x,nameof(FrmGradingScaleItemEdit),z => Press(z,"butDelete_Click"));
				Get<GridOD>(y,"gridMain").SetSelected(0,true);
				Press(y,"gridMain_DoubleClick");
				Press(y,"butSave_Click");
			})),
			AtSchool("A grade is added to a grading scale, which is then cancelled",ArrangeScales,x => EditScale(x,y => {
				AddGrade(x,y,"2","C","Enough");
				y.DialogResult=DialogResult.Cancel;
			})),
			AtSchool("A grading scale is graded in percent from now on",ArrangeScales,x => EditScale(x,y => {
				Get<OpenPmsDental.UI.ComboBox>(y,"comboScaleType").SelectedIndex=1;
				Press(y,"butSave_Click");
			})),
			AtSchool("A grading scale is deleted",ArrangeScales,x => EditScale(x,y => Press(y,"butDelete_Click"))),
			AtSchool("A grading scale that an evaluation form uses is deleted",ArrangeEvaluationDef,x => EditScale(x,y => Press(y,"butDelete_Click")),"it is in use, so the window refuses"),
			#endregion Grading scales

			#region Evaluations
			AtSchool("An evaluation form is added with two rows",ArrangeEvaluationDef,x => InEvaluationDefs(x,form => {
				Answer(x,nameof(FormEvaluationDefEdit),y => {
					PickCourse(x,"course");
					Press(y,"butCoursePicker_Click");
					PickScale(x);
					Press(y,"butGradingScale_Click");
					Type(y,"textTitle","Trial surgery check");
					AddCriterion(x,y,"Preparation",true);
					AddCriterion(x,y,"Hygiene",false);
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})),
			AtSchool("The rows of an evaluation form change places",ArrangeEvaluationDef,x => EditEvaluationDef(x,y => {
				Get<GridOD>(y,"gridMain").SetSelected(1,true);
				Press(y,"butUp_Click");
				Type(y,"textTitle","Trial crown check, new");
				Press(y,"butSave_Click");
			})),
			AtSchool("A row of an evaluation form is deleted",ArrangeEvaluationDef,x => EditEvaluationDef(x,y => {
				Answer(x,nameof(FormEvaluationCriterionDefEdit),z => Press(z,"butDelete_Click"));
				Get<GridOD>(y,"gridMain").SetSelected(1,true);
				Press(y,"gridMain_CellDoubleClick",y,At(0,1));
				Press(y,"butSave_Click");
			})),
			AtSchool("A row is added to an evaluation form, which is then cancelled",ArrangeEvaluationDef,x => EditEvaluationDef(x,y => {
				AddCriterion(x,y,"Hygiene",false);
				y.DialogResult=DialogResult.Cancel;
			})),
			AtSchool("An evaluation form is copied",ArrangeEvaluationDef,x => InEvaluationDefs(x,form => {
				SelectEvaluationDef(x,form);
				Press(form,"butDuplicate_Click");
			})),
			AtSchool("An evaluation form is deleted",ArrangeEvaluationDef,x => EditEvaluationDef(x,y => Press(y,"butDelete_Click"))),
			AtSchool("A student is evaluated",x => {
				ArrangeEvaluationDef(x);
				Security.CurUser.ProvNum=x.Keys["instructor"];//a new evaluation is the instructor's own
				DataCore.NonQ("UPDATE userod SET ProvNum="+POut.Long(x.Keys["instructor"])+" WHERE UserNum="+POut.Long(Security.CurUser.UserNum));
			},x => {
				EvaluationDef evaluationDef=EvaluationDefs.GetOne(x.Keys["form"]);//as the window makes it of the form that was chosen
				Evaluation evaluation=new Evaluation { IsNew=true,DateEval=DateTime.Today,EvalTitle=evaluationDef.EvalTitle,GradingScaleNum=evaluationDef.GradingScaleNum,InstructNum=x.Keys["instructor"],
					SchoolCourseNum=evaluationDef.SchoolCourseNum,OverallGradeShowing="",Notes="" };
				List<EvaluationCriterion> listEvaluationCriterions=EvaluationCriterionDefs.GetAllForEvaluationDef(evaluationDef.EvaluationDefNum).Select(y => new EvaluationCriterion {
					CriterionDescript=y.CriterionDescript,GradeShowing="",Notes="",GradingScaleNum=y.GradingScaleNum,IsCategoryName=y.IsCategoryName,ItemOrder=y.ItemOrder,MaxPointsPoss=y.MaxPointsPoss }).ToList();
				Show(x,new FormEvaluationEdit(evaluation,listEvaluationCriterions),form => {
					Set(form,"_providerStudent",Providers.GetProv(x.Keys["student"]));
					Get<GridOD>(form,"gridCriterion").ListGridRows[1].Cells[4].Text="Careful work";
					Type(form,"textGradeNumberOverride","4");
					Type(form,"textGradeShowingOverride","A");
					Press(form,"butSave_Click");
				});
			}),
			AtSchool("An evaluation gets another grade",ArrangeEvaluation,x => Show(x,new FormEvaluationEdit(Evaluations.GetOne(x.Keys["evaluation"])),form => {
				Type(form,"textGradeNumberOverride","3");
				Type(form,"textGradeShowingOverride","B");
				Press(form,"butSave_Click");
			})),
			AtSchool("An evaluation is deleted",ArrangeEvaluation,x => Show(x,new FormEvaluationEdit(Evaluations.GetOne(x.Keys["evaluation"])),form => Press(form,"butDelete_Click"))),
			#endregion Evaluations

			#region Database Maintenance
			//The last ones: a check corrects what the actions before left, too.
			Fix(nameof(DatabaseMaintenances.AllergyWithInvalidAllergyDef),"UPDATE allergy SET AllergyDefNum="+GONE+" WHERE AllergyNum={allergy}"),
			Fix(nameof(DatabaseMaintenances.DiseaseWithInvalidDiseaseDef),"UPDATE disease SET DiseaseDefNum="+GONE+" WHERE DiseaseNum={problem}"),
			//CHART 18: a hidden definition that shares the first place with one that is not hidden.
			Fix(nameof(DatabaseMaintenances.EduResourceInvalidDiseaseDefNum),"UPDATE diseasedef SET ItemOrder=ItemOrder+10",//no place is below 0
				"UPDATE diseasedef SET ItemOrder=0,IsHidden=(DiseaseDefNum={asthma}) WHERE DiseaseDefNum IN ({asthma},{gout})",
				"INSERT INTO eduresource (DiseaseDefNum,MedicationNum,LabResultID,LabResultName,LabResultCompare,ResourceUrl,SmokingSnoMed) VALUES ("+GONE+",0,'','','','https://www.example.com/gone','')"),
			Fix(nameof(DatabaseMaintenances.Icd9InvalidCodes),"INSERT INTO icd9 (ICD9Code,Description) VALUES ('','Trial')"),
			//Another number than GONE, for the correction makes a medication of it.
			Fix(nameof(DatabaseMaintenances.MedicationPatWithInvalidMedNum),"UPDATE medicationpat SET MedicationNum=6999998 WHERE MedicationPatNum={medicationpat}"),
			Fix(nameof(DatabaseMaintenances.MedicationWithInvalidGenericNum),"UPDATE medication SET GenericNum="+GONE+" WHERE MedicationNum={brand}"),
			Fix(nameof(DatabaseMaintenances.OrthoChartFieldsWithoutValues),MakeOrthoValue("Trial one","")),
			Fix(nameof(DatabaseMaintenances.PerioMeasureDuplicateMissingTeeth),MakeSkippedTooth(5),MakeSkippedTooth(5),MakeSkippedTooth(6)),
			Fix(nameof(DatabaseMaintenances.PerioMeasureWithInvalidIntTooth),MakeSkippedTooth(40)),
			Fix(nameof(DatabaseMaintenances.PreferenceAllergiesIndicateNone),"UPDATE preference SET ValueString='"+GONE+"' WHERE PrefName='AllergiesIndicateNone'"),
			Fix(nameof(DatabaseMaintenances.PreferenceMedicationsIndicateNone),"UPDATE preference SET ValueString='"+GONE+"' WHERE PrefName='MedicationsIndicateNone'"),
			Fix(nameof(DatabaseMaintenances.PreferenceProblemsIndicateNone),"UPDATE preference SET ValueString='"+GONE+"' WHERE PrefName='ProblemsIndicateNone'"),
			Fix(nameof(DatabaseMaintenances.SummaryOfCaresWithoutReferralsAttached),
				"INSERT INTO refattach (ReferralNum,PatNum,ItemOrder,RefDate,RefType,RefToStatus,Note,IsTransitionOfCare,ProcNum,ProvNum) VALUES (0,{patient},0,CURDATE()-INTERVAL 2 DAY,"
					+POut.Int((int)ReferralType.RefTo)+",0,'',1,0,{provider})",
				"INSERT INTO ehrmeasureevent (DateTEvent,EventType,PatNum,MoreInfo,CodeValueEvent,CodeSystemEvent,CodeValueResult,CodeSystemResult,FKey,TobaccoCessationDesire) VALUES "
					+"(CURDATE()-INTERVAL 2 DAY,"+POut.Int((int)EhrMeasureEventType.SummaryOfCareProvidedToDr)+",{patient},'','','','','',0,0)"),
			Fix(nameof(DatabaseMaintenances.ToothChartInvalidDrawingSegments),"UPDATE toothinitial SET DrawingSegment='10,10;,;20,20' WHERE ToothInitialNum={line}"),
			Fix(nameof(DatabaseMaintenances.ToothChartInvalidInitialTypes),"UPDATE toothinitial SET InitialType=99 WHERE ToothInitialNum={line}"),
			new TrialAction("Database Maintenance deletes duplicates in the orthodontic chart",x => {
				ArrangeMaintenance(x);
				DataCore.NonQ("INSERT INTO orthochartrow (PatNum,DateTimeService,UserNum,ProvNum,Signature) VALUES ("+POut.Long(x.Keys["patient"])+",CURDATE()-INTERVAL 40 DAY,0,0,'')");
				string orthoChartRowNum=DataCore.GetScalar("SELECT MAX(OrthoChartRowNum) FROM orthochartrow WHERE PatNum="+POut.Long(x.Keys["patient"]));
				foreach(string field in new[] { "Trial one","Trial one","Trial two" }) {
					DataCore.NonQ(MakeOrthoValue(field,"Yes").Replace("{patient}",POut.Long(x.Keys["patient"])).Replace(","+GONE+")",","+orthoChartRowNum+")"));
				}
			},x => x.Say("The window's text",DatabaseMaintenances.OrthoChartDeleteDuplicates())) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Database Maintenance
		};

		#region Rows of the school
		private static TrialAction AtSchool(string name,Action<TrialContext> arrange,Action<TrialContext> act,string changesNothing="") {
			return new TrialAction(name,arrange,act) { User=TrialUser.Administrator,ChangesNothing=changesNothing };
		}

		///<summary>Two classes, the first with two students, two courses and an instructor.</summary>
		private static void ArrangeSchool(TrialContext trialContext) {
			Start(trialContext);
			trialContext.Keys["class"]=SchoolClasses.Insert(new SchoolClass { GradYear=2029,Descript="Trial class" });
			trialContext.Keys["second class"]=SchoolClasses.Insert(new SchoolClass { GradYear=2030,Descript="Trial class" });
			SchoolClasses.RefreshCache();
			trialContext.Keys["course"]=SchoolCourses.Insert(new SchoolCourse { CourseID="TR 101",Descript="Trial fillings" });
			trialContext.Keys["second course"]=SchoolCourses.Insert(new SchoolCourse { CourseID="TR 202",Descript="Trial crowns" });
			SchoolCourses.RefreshCache();
			trialContext.Keys["student"]=ProviderT.CreateProvider("TrStu1","Alex","Trialstudent");
			trialContext.Keys["second student"]=ProviderT.CreateProvider("TrStu2","Jo","Trialstudent");
			trialContext.Keys["instructor"]=ProviderT.CreateProvider("TrIns","Pat","Trialinstructor");
			DataCore.NonQ("UPDATE provider SET SchoolClassNum="+POut.Long(trialContext.Keys["class"])+" WHERE ProvNum IN ("+POut.Long(trialContext.Keys["student"])+","
				+POut.Long(trialContext.Keys["second student"])+")");
			DataCore.NonQ("UPDATE provider SET IsInstructor=1 WHERE ProvNum="+POut.Long(trialContext.Keys["instructor"]));
			Providers.RefreshCache();
		}

		///<summary>Two requirements of the first class in the first course, as each of its two students has them.</summary>
		private static void ArrangeRequirements(TrialContext trialContext) {
			ArrangeSchool(trialContext);
			trialContext.Keys["requirement"]=AddRequirement(trialContext,"First filling");
			trialContext.Keys["second requirement"]=AddRequirement(trialContext,"Second filling");
			trialContext.Keys["student's requirement"]=AddStudentRequirement(trialContext,"requirement","student","First filling");
			trialContext.Keys["student's second requirement"]=AddStudentRequirement(trialContext,"second requirement","student","Second filling");
			AddStudentRequirement(trialContext,"requirement","second student","First filling");
			AddStudentRequirement(trialContext,"second requirement","second student","Second filling");
		}

		private static long AddRequirement(TrialContext trialContext,string descript) {
			return ReqNeededs.Insert(new ReqNeeded { Descript=descript,SchoolClassNum=trialContext.Keys["class"],SchoolCourseNum=trialContext.Keys["course"] });
		}

		private static long AddStudentRequirement(TrialContext trialContext,string requirement,string student,string descript) {
			return ReqStudents.Insert(new ReqStudent { ReqNeededNum=trialContext.Keys[requirement],Descript=descript,SchoolCourseNum=trialContext.Keys["course"],ProvNum=trialContext.Keys[student] });
		}

		///<summary>The first requirement is attached to an appointment of the patient.</summary>
		private static void ArrangeAttached(TrialContext trialContext) {
			ArrangeRequirements(trialContext);
			trialContext.Keys["appointment"]=AppointmentT.CreateAppointment(trialContext.Keys["patient"],DateTime.Today.AddDays(30).AddHours(9),Rows.GetOperatory().OperatoryNum,
				trialContext.Keys["provider"]).AptNum;
			DataCore.NonQ("UPDATE reqstudent SET AptNum="+POut.Long(trialContext.Keys["appointment"])+",PatNum="+POut.Long(trialContext.Keys["patient"])
				+" WHERE ReqStudentNum="+POut.Long(trialContext.Keys["student's requirement"]));
		}

		///<summary>A scale of two letters. What the actions before made is gone: two scales may not have one name.</summary>
		private static void ArrangeScales(TrialContext trialContext) {
			ArrangeSchool(trialContext);
			foreach(string table in new[] { "gradingscale","gradingscaleitem","evaluation","evaluationcriterion","evaluationdef","evaluationcriteriondef" }) {
				DataCore.NonQ("DELETE FROM "+table);
			}
			trialContext.Keys["scale"]=GradingScales.Insert(new GradingScale { Description="Trial letters",ScaleType=EnumScaleType.PickList });
			GradingScaleItems.Insert(new GradingScaleItem { GradingScaleNum=trialContext.Keys["scale"],GradeNumber=4,GradeShowing="A",Description="Very good" });
			GradingScaleItems.Insert(new GradingScaleItem { GradingScaleNum=trialContext.Keys["scale"],GradeNumber=3,GradeShowing="B",Description="Good" });
		}

		///<summary>An evaluation form with a heading and one row to grade.</summary>
		private static void ArrangeEvaluationDef(TrialContext trialContext) {
			ArrangeScales(trialContext);
			trialContext.Keys["form"]=EvaluationDefs.Insert(new EvaluationDef { SchoolCourseNum=trialContext.Keys["course"],EvalTitle="Trial crown check",GradingScaleNum=trialContext.Keys["scale"] });
			AddCriterionDef(trialContext,"Work",true,0);
			AddCriterionDef(trialContext,"Margins",false,1);
		}

		private static void AddCriterionDef(TrialContext trialContext,string descript,bool isCategoryName,int itemOrder) {
			EvaluationCriterionDefs.Insert(new EvaluationCriterionDef { EvaluationDefNum=trialContext.Keys["form"],CriterionDescript=descript,IsCategoryName=isCategoryName,
				GradingScaleNum=trialContext.Keys["scale"],ItemOrder=itemOrder });
		}

		private static void ArrangeEvaluation(TrialContext trialContext) {
			ArrangeEvaluationDef(trialContext);
			trialContext.Keys["evaluation"]=Evaluations.Insert(new Evaluation { InstructNum=trialContext.Keys["instructor"],StudentNum=trialContext.Keys["student"],SchoolCourseNum=trialContext.Keys["course"],
				EvalTitle="Trial crown check",DateEval=DateTime.Today.AddDays(-7),GradingScaleNum=trialContext.Keys["scale"],OverallGradeShowing="A",OverallGradeNumber=4,Notes="" });
			EvaluationCriterions.Insert(new EvaluationCriterion { EvaluationNum=trialContext.Keys["evaluation"],CriterionDescript="Margins",GradingScaleNum=trialContext.Keys["scale"],GradeShowing="A",
				GradeNumber=4,Notes="",ItemOrder=0 });
		}
		#endregion Rows of the school

		#region Clicks
		private static SchoolClass GetClass(TrialContext trialContext,string schoolClass) {
			return SchoolClasses.GetDeepCopy().Single(x => x.SchoolClassNum==trialContext.Keys[schoolClass]);
		}

		private static SchoolCourse GetCourse(TrialContext trialContext,string schoolCourse) {
			return SchoolCourses.GetDeepCopy().Single(x => x.SchoolCourseNum==trialContext.Keys[schoolCourse]);
		}

		private static int IndexOfClass(TrialContext trialContext,string schoolClass) {
			return SchoolClasses.GetDeepCopy().FindIndex(x => x.SchoolClassNum==trialContext.Keys[schoolClass]);
		}

		private static int IndexOfCourse(TrialContext trialContext,string schoolCourse) {
			return SchoolCourses.GetDeepCopy().FindIndex(x => x.SchoolCourseNum==trialContext.Keys[schoolCourse]);
		}

		///<summary>The requirements of the first class in the first course.</summary>
		private static void InRequirements(TrialContext trialContext,Action<FormReqNeededs> action) {
			Show(trialContext,new FormReqNeededs(),form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboClassFrom").SelectedIndex=IndexOfClass(trialContext,"class");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboCourseFrom").SelectedIndex=IndexOfCourse(trialContext,"course");
				Press(form,"comboClass_SelectionChangeCommitted");
				trialContext.Say("Requirements",Get<GridOD>(form,"gridMain").ListGridRows.Count);
				action(form);
			});
		}

		private static void EditRequirement(TrialContext trialContext,Action<Form> action) {
			InRequirements(trialContext,form => {
				Answer(trialContext,nameof(FormReqNeededEdit),action);
				Press(form,"gridMain_CellDoubleClick",form,At(0,0));//"First filling": they are in the order of their names
				Press(form,"butSave_Click");
			});
		}

		private static void InAppointment(TrialContext trialContext,Action<FormReqAppt> action) {
			Show(trialContext,new FormReqAppt { AptNum=trialContext.Keys["appointment"],PatNum=trialContext.Keys["patient"] },action);
		}

		private static void ChooseStudent(TrialContext trialContext,FormReqAppt form) {
			Get<OpenPmsDental.UI.ComboBox>(form,"comboClass").SelectedIndex=IndexOfClass(trialContext,"class");
			Get<OpenPmsDental.UI.ComboBox>(form,"comboCourse").SelectedIndex=IndexOfCourse(trialContext,"course");
			Press(form,"FillStudents");
			Select<Provider>(trialContext,form,"gridStudents",x => x.ProvNum==trialContext.Keys["student"]);
			Press(form,"FillReqs");
		}

		private static void InScales(TrialContext trialContext,Action<FormGradingScales> action) {
			Show(trialContext,new FormGradingScales(),action);
		}

		private static void EditScale(TrialContext trialContext,Action<Form> action) {
			InScales(trialContext,form => {
				Answer(trialContext,nameof(FormGradingScaleEdit),action);
				SelectScale(trialContext,form);
				Press(form,"gridMain_DoubleClick");
			});
		}

		private static void SelectScale(TrialContext trialContext,object window) {
			int index=GradingScales.RefreshList().FindIndex(x => x.GradingScaleNum==trialContext.Keys["scale"]);
			Get<GridOD>(window,"gridMain").SetSelected(index,true);
		}

		private static void AddGrade(TrialContext trialContext,object window,string gradeNumber,string gradeShowing,string description) {
			Answer(trialContext,nameof(FrmGradingScaleItemEdit),x => {
				Type(x,"textGradeNumber",gradeNumber);
				Type(x,"textGradeShowing",gradeShowing);
				Type(x,"textDescription",description);
				Press(x,"butSave_Click");
			});
			Press(window,"butAdd_Click");
		}

		private static void InEvaluationDefs(TrialContext trialContext,Action<FormEvaluationDefs> action) {
			Show(trialContext,new FormEvaluationDefs(),action);
		}

		private static int SelectEvaluationDef(TrialContext trialContext,object window) {
			GridOD gridMain=Get<GridOD>(window,"gridMain");
			int index=gridMain.ListGridRows.FindIndex(x => x.Tag.ToString()==POut.Long(trialContext.Keys["form"]));
			gridMain.SetSelected(index,true);
			return index;
		}

		private static void EditEvaluationDef(TrialContext trialContext,Action<Form> action) {
			InEvaluationDefs(trialContext,form => {
				Answer(trialContext,nameof(FormEvaluationDefEdit),action);
				int index=SelectEvaluationDef(trialContext,form);
				Press(form,"gridMain_CellDoubleClick",form,At(0,index));
			});
		}

		private static void PickCourse(TrialContext trialContext,string schoolCourse) {
			Answer(trialContext,nameof(FormSchoolCourses),form => {
				int index=IndexOfCourse(trialContext,schoolCourse);
				Get<GridOD>(form,"gridMain").SetSelected(index,true);
				Press(form,"gridMain_CellDoubleClick",form,At(0,index));
			});
		}

		private static void PickScale(TrialContext trialContext) {
			Answer(trialContext,nameof(FormGradingScales),form => {
				SelectScale(trialContext,form);
				Press(form,"gridMain_DoubleClick");
			});
		}

		private static void AddCriterion(TrialContext trialContext,object window,string descript,bool isCategoryName) {
			Answer(trialContext,nameof(FormEvaluationCriterionDefEdit),form => {
				Type(form,"textDescript",descript);
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsCategoryName").Checked=isCategoryName;
				Press(form,"butSave_Click");
			});
			Press(window,"butCriterionAdd_Click");
		}
		#endregion Clicks

		#region Database Maintenance
		///<summary>A patient with one row of each kind that a check looks at, all of them right.</summary>
		private static void ArrangeMaintenance(TrialContext trialContext) {
			ArrangeAllergies(trialContext);
			AddDiseaseDefs(trialContext);
			trialContext.Keys["problem"]=DiseaseT.CreateDisease(trialContext.Keys["patient"],trialContext.Keys["diabetes"],DateTime.Today.AddYears(-1)).DiseaseNum;
			AddMedications(trialContext);
			trialContext.Keys["medicationpat"]=AddMedicationPat(trialContext,"lisinopril","One each morning");
			trialContext.Keys["exam"]=PerioExamT.CreatePerioExam(trialContext.Keys["patient"],DateTime.Today.AddDays(-60),trialContext.Keys["provider"]).PerioExamNum;
			trialContext.Keys["line"]=ToothInitialT.CreateToothInitial(GetPatient(trialContext),"10,10;20,20").ToothInitialNum;
		}

		private static string MakeSkippedTooth(int intTooth) {
			return "INSERT INTO periomeasure (PerioExamNum,SequenceType,IntTooth,ToothValue,MBvalue,Bvalue,DBvalue,MLvalue,Lvalue,DLvalue) VALUES ({exam},"+POut.Int((int)PerioSequenceType.SkipTooth)+","
				+POut.Int(intTooth)+",1,-1,-1,-1,-1,-1,-1)";
		}

		private static string MakeOrthoValue(string fieldName,string fieldValue) {
			return "INSERT INTO orthochart (PatNum,DateService,FieldName,FieldValue,UserNum,ProvNum,OrthoChartRowNum) VALUES ({patient},'0001-01-01','"+POut.String(fieldName)+"','"+POut.String(fieldValue)
				+"',0,0,"+GONE+")";
		}

		///<summary>arrayCommands: what makes the wrong row; {allergy} is the key of that row.</summary>
		private static TrialAction Fix(string check,params string[] arrayCommands) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				ArrangeMaintenance(x);
				foreach(string command in arrayCommands) {
					DataCore.NonQ(x.Keys.Aggregate(command,(y,key) => y.Replace("{"+key.Key+"}",POut.Long(key.Value))));
				}
				DiseaseDefs.RefreshCache();
				Medications.RefreshCache();
				Prefs.RefreshCache();
			},x => {
				MethodInfo methodInfo=typeof(DatabaseMaintenances).GetMethod(check)!;
				try {
					x.Say("The window's text",methodInfo.Invoke(null,methodInfo.GetParameters().Length==2 ? new object[] { true,DbmMode.Fix } : new object[] { true,DbmMode.Fix,0L }));
					DatabaseMaintenances.UpdateDateLastRun(check);//as the window does
					if(check==nameof(DatabaseMaintenances.EduResourceInvalidDiseaseDefNum)) {
						x.Say("The problem of the resource",DataCore.GetScalar("SELECT CONCAT(DiseaseName,IF(IsHidden,', hidden','')) FROM diseasedef WHERE DiseaseDefNum="
							+"(SELECT DiseaseDefNum FROM eduresource WHERE ResourceUrl='https://www.example.com/gone' ORDER BY EduResourceNum DESC LIMIT 1)"));
					}
				}
				catch(TargetInvocationException ex) when(ex.InnerException!=null) {
					ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}
		#endregion Database Maintenance
	}
}
