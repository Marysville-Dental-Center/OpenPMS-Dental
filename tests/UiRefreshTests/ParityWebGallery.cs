// PARITY-WEB (docs/specs/parity-web.md): pictures of the windows that got what the web app has, on DocScreenshots' fictional practice, at 100% and 150%. Opt-in: OPMS_PARITY_WEB_GALLERY names the folder; the
// pictures before are drawn by the same test without the change. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;
using Crud=OpenPmsDentalBusiness.Crud;

namespace UiRefreshTests {
	[TestClass]
	public partial class ParityWebGallery {
		public const string VARIABLE_FOLDER="OPMS_PARITY_WEB_GALLERY";

		///<summary>The pictures that there is no before of.</summary>
		static partial void DrawNew(string folder,float scale,DocSampleData docSampleData,List<string> listSaved,List<string> listFailed);

		[TestMethod]
		public void ParityWebGallery_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listSaved=new List<string>();
			List<string> listFailed=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US",false);
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					FormOpenDental.PatNumCur=docSampleData.PatNumSelected;
					Patient patient=Patients.GetPat(docSampleData.PatNumSelected);
					DiscountPlan discountPlan=AddRows(patient,out Evaluation evaluation);
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							foreach((string name,Func<FormODBase> funcMake) in new (string,Func<FormODBase>)[] { ("rx-manage",() => new FormRxManage(patient)),
								("evaluation",() => new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum))),
								("discount-plan",() => new FormDiscountPlanEdit { DiscountPlanCur=DiscountPlans.GetPlan(discountPlan.DiscountPlanNum) }),
								("discount-plan-patients",() => new FormPatientListDiscount { DiscountPlanCur=discountPlan }),
								("medical",() => new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient)),("perio",() => new FormPerio(patient)),("decision-rule",() => new FormCdsTriggerEdit { EhrTriggerCur=MakeRule() }) })
							{
								DocScreenshots.Save(folder,name+"-"+(int)Math.Round(scale*100),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(funcMake(),scale));
							}
							DocScreenshots.Save(folder,"chart-"+(int)Math.Round(scale*100),listSaved,listFailed,() => ObservationsGallery.Draw(patient.PatNum,scale,null,null,DocScreenshots.SizeMain));
							DrawNew(folder,scale,docSampleData,listSaved,listFailed);
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		private static EhrTrigger MakeRule() {
			return new EhrTrigger { Description="Sample rule: glucose before a long visit",ProblemSnomedList="",ProblemIcd9List="",ProblemIcd10List=" E11.9  E11.65 ",ProblemDefNumList="",MedicationNumList="",RxCuiList="",CvxList="",
				AllergyDefNumList="",DemographicsList=" age,>55 ",LabLoincList="",VitalLoincList="",Instructions="Ask for the last reading.",Bibliography="",Cardinality=MatchCardinality.TwoOrMore };
		}

		private static DiscountPlan AddRows(Patient patient,out Evaluation evaluation) {
			long provNum=Providers.GetDeepCopy(true)[0].ProvNum;
			//prescriptions, and a look into the monitoring service
			foreach((string drug,string sig) in new[] { ("Amoxicillin 500 mg","Take 1 capsule three times a day"),("Ibuprofen 600 mg","Take 1 tablet every 6 hours as needed") }) {
				Crud.RxPatCrud.Insert(new RxPat { PatNum=patient.PatNum,ProvNum=provNum,RxDate=DateTime.Today.AddDays(-9),Drug=drug,Sig=sig,Disp="21",Refills="0",Notes="" });
			}
			Crud.RxPatCrud.Insert(new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today.AddDays(-9),RxType=RxTypes.LogicoyAccess,UserNum=Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum,Drug="",Sig="",Disp="",Refills="",
				Notes="" });
			DataCore.NonQ("UPDATE program SET Enabled=1 WHERE ProgName='PDMP'");
			//a discount plan with a few patients
			long feeSchedNum=Crud.FeeSchedCrud.Insert(new FeeSched { Description="Sample in-house plan",FeeSchedType=FeeScheduleType.Normal });
			long defNum=Crud.DefCrud.Insert(new Def { Category=DefCat.AdjTypes,ItemName="Sample plan discount",ItemValue="dp",ItemOrder=99 });
			DiscountPlan discountPlan=new DiscountPlan { Description="Sample Smile Plan",FeeSchedNum=feeSchedNum,DefNum=defNum,PlanNote="Yearly, paid in January.",ExamFreqLimit=2,XrayFreqLimit=-1,ProphyFreqLimit=2,
				FluorideFreqLimit=-1,PerioFreqLimit=-1,LimitedExamFreqLimit=-1,PAFreqLimit=-1,AnnualMax=-1 };
			discountPlan.DiscountPlanNum=Crud.DiscountPlanCrud.Insert(discountPlan);
			foreach(Patient patientOther in Crud.PatientCrud.SelectMany("SELECT * FROM patient WHERE PatStatus=0 ORDER BY PatNum LIMIT 6")) {
				Crud.DiscountPlanSubCrud.Insert(new DiscountPlanSub { PatNum=patientOther.PatNum,DiscountPlanNum=discountPlan.DiscountPlanNum,SubNote="" });
			}
			//an evaluation with a category
			long gradingScaleNum=Crud.GradingScaleCrud.Insert(new GradingScale { ScaleType=EnumScaleType.Percentage,Description="Percent" });
			long schoolCourseNum=Crud.SchoolCourseCrud.Insert(new SchoolCourse { CourseID="OP 101",Descript="Sample Operative" });
			evaluation=new Evaluation { EvalTitle="Sample preparation",DateEval=DateTime.Today,GradingScaleNum=gradingScaleNum,SchoolCourseNum=schoolCourseNum,InstructNum=provNum,StudentNum=provNum,OverallGradeShowing="85",
				OverallGradeNumber=85,Notes="Good margins. Work on the isolation next time." };
			evaluation.EvaluationNum=Crud.EvaluationCrud.Insert(evaluation);
			int itemOrder=0;
			foreach((string text,bool isCategory,float grade) in new[] { ("Preparation",true,0f),("Margins",false,80f),("Isolation",false,90f) }) {
				Crud.EvaluationCriterionCrud.Insert(new EvaluationCriterion { EvaluationNum=evaluation.EvaluationNum,CriterionDescript=text,IsCategoryName=isCategory,GradingScaleNum=gradingScaleNum,GradeNumber=grade,
					GradeShowing=isCategory ? "" : grade.ToString(),Notes="",ItemOrder=itemOrder++ });
			}
			Cache.Refresh(InvalidType.AllLocal);
			return discountPlan;
		}
	}
}
