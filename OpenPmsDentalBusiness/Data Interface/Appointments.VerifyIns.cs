// The "[V]" of the schedule, insurance that is to be verified (docs/port-notes/READS-S2.md, part D, 2): split out of Appointments.GetPeriodApptsTable, which compared the number of a verification before
// its kind, looked at no enrollment when no appointment of the period had a plan, and knew Medicaid's days only for the plans of the period.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public partial class Appointments {
		///<summary>When the benefits of a plan or the enrollment of a patient were verified last. PatNum: with an enrollment. Plan: null when its row is gone.</summary>
		internal sealed class VerifiedInsurance {
			public bool IsEnrollment { get; }
			public long PlanNum { get; }
			public long PatNum { get; }
			public DateTime DateLast { get; }
			public InsPlan? Plan { get; }

			public VerifiedInsurance(bool isEnrollment,long planNum,long patNum,DateTime dateLast,InsPlan? insPlan) {
				IsEnrollment=isEnrollment;
				PlanNum=planNum;
				PatNum=patNum;
				DateLast=dateLast;
				Plan=insPlan;
			}
		}

		///<summary>The practice's days, as dates before which a verification is too old.</summary>
		internal sealed class VerifyInsuranceRule {
			public DateTime DateBenefits { get; set; }
			public DateTime DateBenefitsMedicaid { get; set; }
			public DateTime DateEnrollment { get; set; }
			public DateTime DateEnrollmentMedicaid { get; set; }
			///<summary>The filing codes that are Medicaid.</summary>
			public IReadOnlyCollection<long> FilingCodesMedicaid { get; set; }=Array.Empty<long>();
			///<summary>"Don't Verify" on a plan counts for the enrollments in it too.</summary>
			public bool IsHiddenPlanWithoutEnrollment { get; set; }

			internal static VerifyInsuranceRule FromPreferences(DateTime dateToday) {
				DateTime Before(PrefName prefName) => dateToday.AddDays(-PrefC.GetInt(prefName));
				return new VerifyInsuranceRule {
					DateBenefits=Before(PrefName.InsVerifyBenefitEligibilityDays),DateBenefitsMedicaid=Before(PrefName.InsVerifyBenefitEligibilityDaysMedicaid),
					DateEnrollment=Before(PrefName.InsVerifyPatientEnrollmentDays),DateEnrollmentMedicaid=Before(PrefName.InsVerifyPatientEnrollmentDaysMedicaid),
					FilingCodesMedicaid=PrefC.GetString(PrefName.InsVerifyMedicaidFilingCodes).Split(',',StringSplitOptions.RemoveEmptyEntries).Select(x => PIn.Long(x,hasExceptions:false)).ToHashSet(),
					IsHiddenPlanWithoutEnrollment=PrefC.GetBool(PrefName.InsVerifyExcludePatVerify),
				};
			}

			///<summary>Whether one of the verifications for this appointment is too old: the benefits of its two plans, and the enrollment of every coverage of its patient. What was never verified has no mark.</summary>
			internal bool IsToVerify(long patNum,long planNum1,long planNum2,IEnumerable<VerifiedInsurance> enumerableVerified) {
				return enumerableVerified.Any(x => {
					bool isMedicaid=x.Plan!=null && FilingCodesMedicaid.Contains(x.Plan.FilingCode);
					bool isHidden=x.Plan!=null && x.Plan.HideFromVerifyList;
					if(x.IsEnrollment) {
						return x.PatNum==patNum && !(isHidden && IsHiddenPlanWithoutEnrollment) && x.DateLast<(isMedicaid ? DateEnrollmentMedicaid : DateEnrollment);
					}
					return x.PlanNum!=0 && (x.PlanNum==planNum1 || x.PlanNum==planNum2) && !isHidden && x.DateLast<(isMedicaid ? DateBenefitsMedicaid : DateBenefits);
				});
			}
		}

		///<summary>The last verification of the benefits of these plans and of every coverage of these patients. listInsPlans: plans that are read already.</summary>
		private static List<VerifiedInsurance> GetVerifiedInsurance(List<long> listPlanNums,List<long> listPatNums,List<InsPlan> listInsPlans) {
			Meth.NoCheckMiddleTierRole();
			List<string> listCommands=new List<string>();
			if(listPatNums.Count>0) {
				listCommands.Add("SELECT 1 IsEnrollment,MAX(DateLastVerified) DateLastVerified,patplan.PatNum,inssub.PlanNum "
					+"FROM insverify "
					+"INNER JOIN patplan ON patplan.PatPlanNum=insverify.FKey "
					+"LEFT JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum "
					+"WHERE patplan.PatNum IN("+string.Join(",",listPatNums.Select(x => POut.Long(x)))+") "
					+"AND insverify.VerifyType="+POut.Enum<VerifyTypes>(VerifyTypes.PatientEnrollment)+" "
					+"GROUP BY patplan.PatPlanNum");//the latest, should there be several rows for one coverage
			}
			if(listPlanNums.Count>0) {
				listCommands.Add("SELECT 0 IsEnrollment,MAX(DateLastVerified) DateLastVerified,0 PatNum,insverify.FKey PlanNum "
					+"FROM insverify "
					+"WHERE insverify.FKey IN("+string.Join(",",listPlanNums.Select(x => POut.Long(x)))+") "
					+"AND insverify.VerifyType="+POut.Enum<VerifyTypes>(VerifyTypes.InsuranceBenefit)+" "
					+"GROUP BY insverify.FKey");
			}
			if(listCommands.Count==0) {
				return new List<VerifiedInsurance>();
			}
			DataTable table=Db.GetTable(string.Join(" UNION ALL ",listCommands));
			List<(bool isEnrollment,long planNum,long patNum,DateTime dateLast)> listRows=table.Rows.Cast<DataRow>().Select(x => (x["IsEnrollment"].ToString()=="1",PIn.Long(x["PlanNum"].ToString()),
				PIn.Long(x["PatNum"].ToString()),PIn.Date(x["DateLastVerified"].ToString()))).ToList();
			Dictionary<long,InsPlan> dictPlans=listInsPlans.DistinctBy(x => x.PlanNum).ToDictionary(x => x.PlanNum);
			List<long> listPlanNumsMore=listRows.Select(x => x.planNum).Where(x => x>0 && !dictPlans.ContainsKey(x)).Distinct().ToList();
			if(listPlanNumsMore.Count>0) {
				foreach(InsPlan insPlan in InsPlans.GetPlans(listPlanNumsMore)) {
					dictPlans[insPlan.PlanNum]=insPlan;
				}
			}
			return listRows.Select(x => new VerifiedInsurance(x.isEnrollment,x.planNum,x.patNum,x.dateLast,dictPlans.GetValueOrDefault(x.planNum))).ToList();
		}
	}
}
