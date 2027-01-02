// READS-G10: what the small windows about a patient's coverage read (docs/port-notes/READS-INS.md, section 5): Insurance History and the subscriptions of Add Insurance.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using DbInsPending=OpenPmsDentalBusiness.InsPending;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;

namespace ApiTrialTests.Reads {
	public static class CoverageReads {
		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Insurance History") { Covers=new[] { "InsHistDates.GetShown" },
				Operations=new[] { ApiOperations.GetProcedureInsuranceHistoryEdit },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AccountModule,EnumPermType.ClaimView,
					EnumPermType.InsuranceVerification,EnumPermType.InsPlanEdit },Cases=GetHistoryCases };
			yield return new ReadTrial("The subscriptions of a subscriber") { Covers=new[] { "SubscriberPlans.GetSubs","SubscriberPlans.ReadPatPlans" },
				Operations=new[] { ApiRowTables.Get<DbInsSub>().List!,ApiRowTables.Get<DbInsPlan>().List!,ApiRowTables.Get<DbPatPlan>().List! },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule,EnumPermType.AccountModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule,EnumPermType.InsuranceVerification },Cases=GetSubscriberCases };
			yield return new ReadTrial("The review of a pending insurance") { Covers=new[] { "InsPendingReviewData.Read","InsPendingReviewData.GetPatPlans","InsPlanEditData.ReadFamily" },
				Operations=new[] { ApiRowTables.Get<DbInsPending>().List!,ApiRowTables.Get<DbPatient>().List!,ApiRowTables.Get<DbPatPlan>().List! },Rights=new[] { EnumPermType.FamilyModule },
				Cases=x => GetPendings(x).Select(y => new ReadCase("InsPendingNum "+y,() => ToText(InsPendingReviewData.Read(y)))) };
			yield return new ReadTrial("The pending insurance of a family") { Covers=new[] { "InsPendingReviewData.ReadForPats" },Operations=new[] { ApiRowTables.Get<DbInsPending>().List! },
				Rights=new[] { EnumPermType.FamilyModule },Cases=x => GetPendings(x).Select(y => {
					List<long> listPatNums=x.GetNums("SELECT f.PatNum FROM inspending INNER JOIN patient p ON p.PatNum=inspending.PatNum INNER JOIN patient f ON f.Guarantor=p.Guarantor WHERE InsPendingNum="+y+" ORDER BY f.PatNum");
					return new ReadCase("InsPendingNum "+y,() => InsPendingReviewData.ReadForPats(listPatNums));
				}).Concat(x.GetNums("SELECT PatNum FROM patient WHERE PatNum NOT IN (SELECT PatNum FROM inspending) ORDER BY PatNum LIMIT 1").Select(y =>
					new ReadCase("PatNum "+y+", without any",() => InsPendingReviewData.ReadForPats(new List<long> { y })))) };
			yield return new ReadTrial("A request for benefits with its answer") { Covers=new[] { "BenefitRequestData.Read" },
				Operations=new[] { ApiOperations.GetEtransEdit,ApiRowTables.Get<DbInsPlan>().List!,ApiRowTables.Get<DbPatient>().List! },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.TPModule,EnumPermType.ClaimView },
				Cases=x => x.GetNums("(SELECT EtransNum FROM etrans WHERE Etype="+(int)EtransType.BenefitInquiry270+" AND AckEtransNum!=0 ORDER BY EtransNum DESC LIMIT 3) UNION (SELECT EtransNum FROM etrans WHERE Etype="
					+(int)EtransType.BenefitInquiry270+" AND AckEtransNum=0 ORDER BY EtransNum DESC LIMIT 1)").Select(y => new ReadCase("EtransNum "+y,() => ToText(BenefitRequestData.Read(Etranss.GetEtrans(y),
						Etranss.GetEtrans(y).PlanNum,x.GetNums("SELECT Subscriber FROM inssub WHERE InsSubNum="+Etranss.GetEtrans(y).InsSubNum).FirstOrDefault())))) };
			yield return new ReadTrial("The history of requests for benefits") { Covers=new[] { "BenefitRequestShown.Read" },Operations=new[] { ApiOperations.ListInsPlanBenefitRequests },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule,EnumPermType.InsuranceVerification },
				Cases=x => x.GetNums("(SELECT InsSubNum FROM etrans WHERE InsSubNum!=0 AND Etype IN ("+(int)EtransType.BenefitInquiry270+","+(int)EtransType.Eligibility_CA+") GROUP BY InsSubNum ORDER BY COUNT(*) DESC,InsSubNum LIMIT 3) UNION "
					+"(SELECT InsSubNum FROM inssub WHERE PlanNum IN (SELECT PlanNum FROM insplan) AND InsSubNum NOT IN (SELECT InsSubNum FROM etrans) ORDER BY InsSubNum LIMIT 1)").Select(y => new ReadCase("InsSubNum "+y,() => {
						InsSub insSub=InsSubs.GetOne(y);
						return string.Join("\n",BenefitRequestShown.Read(insSub.PlanNum,y,insSub.Subscriber).Select(z => string.Join("|",z.Request.EtransNum,z.Request.Etype,z.Request.DateTimeTrans.ToString("s"),
							z.Request.PatNum,z.Name,z.Request.Note)));
					})) };
			yield return new ReadTrial("The plans of Trojan's file") { Covers=new[] { "TrojanQueries.GetPendingDeletion","TrojanQueries.GetPlanWithTrojanID" },
				Operations=new[] { ApiRowTables.Get<DbInsPlan>().List!,ApiRowTables.Get<DbInsSub>().List!,ApiRowTables.Get<DbPatPlan>().List!,ApiRowTables.Get<DbPatient>().List! },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule,EnumPermType.AccountModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule },
				Cases=x => x.GetNums("(SELECT MIN(PlanNum) FROM insplan WHERE TrojanID!='' GROUP BY TrojanID ORDER BY MIN(PlanNum) LIMIT 3) UNION SELECT 0").Select(y => {
					string trojanID=y==0 ? "no such ID" : InsPlans.GetPlan(y,null).TrojanID;
					Collection<string[]> collectionRecords=new Collection<string[]> { new[] { trojanID,"P","","T","","","","" } };
					return new ReadCase("PlanNum "+y,() => TrojanQueries.GetPlanWithTrojanID(trojanID)?.PlanNum+"\n"+string.Join("\n",TrojanQueries.GetPendingDeletionTable(collectionRecords).Rows.Cast<DataRow>().Select(z =>
						string.Join("|",z.ItemArray.Where((w,i) => i!=4 && i!=5)))));//without the number and the birth date, which this user may not see
				}) };
			yield return new ReadTrial("The plans of a carrier for a pending insurance") { Covers=new[] { "InsPendings.GetPlansForCarrier" },Operations=new[] { ApiRowTables.Get<DbInsPlan>().List! },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule,EnumPermType.AccountModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule,EnumPermType.InsuranceVerification },Cases=x => x.GetNums("(SELECT CarrierNum FROM insplan GROUP BY CarrierNum ORDER BY COUNT(*) DESC,CarrierNum LIMIT 2) UNION "
					+"(SELECT CarrierNum FROM insplan WHERE IsHidden=1 ORDER BY PlanNum LIMIT 1)").Select(y => new ReadCase("CarrierNum "+y,() => InsPendings.GetPlansForCarrier(y))) };
		}

		///<summary>The first ones, one of a family with several, and one with a subscriber of another family.</summary>
		private static List<long> GetPendings(ReadData readData) {
			return readData.GetNums("SELECT InsPendingNum FROM inspending ORDER BY InsPendingNum LIMIT 3")
				.Concat(readData.GetNums("SELECT InsPendingNum FROM inspending INNER JOIN patient ON patient.PatNum=inspending.PatNum GROUP BY Guarantor ORDER BY COUNT(*) DESC,InsPendingNum LIMIT 1"))
				.Concat(readData.GetNums("SELECT InsPendingNum FROM inspending INNER JOIN patient p ON p.PatNum=inspending.PatNum INNER JOIN patient s ON s.PatNum=PatNumSubscriber WHERE s.Guarantor!=p.Guarantor ORDER BY InsPendingNum LIMIT 1"))
				.Distinct().ToList();
		}

		///<summary>The rows with their dates, and what the window needs to know of each.</summary>
		private static string ToText(InsHistShown insHistShown) {
			return "Other rows: "+insHistShown.HasOtherRows+"\n"+string.Join("\n",insHistShown.DictProceduresByRow.Select(x => x.Key+(insHistShown.HashSetRowsWithoutCode.Contains(x.Key) ? " without a code" : "")+": "
				+string.Join("; ",x.Value.Select(y => string.Join("|",y.ProcNum,y.ProcStatus,y.CodeNum,y.Surf,y.ProcDate.Year<1880 ? "" : y.ProcDate.ToString("yyyy-MM-dd"),
					y.DateEntryC.Year<1880 ? "" : y.DateEntryC.ToString("yyyy-MM-dd"))))));
		}

		private static string ToText(BenefitRequestData? benefitRequestData) {
			if(benefitRequestData==null) {
				return "gone";
			}
			return string.Join("|",benefitRequestData.Request.EtransNum,benefitRequestData.Request.Note,benefitRequestData.Request.PatNum,benefitRequestData.RequestText,benefitRequestData.Answer?.EtransNum,
				benefitRequestData.Answer?.Etype,benefitRequestData.AnswerText,benefitRequestData.Page,benefitRequestData.GroupNum,benefitRequestData.CarrierName,benefitRequestData.NameLF,benefitRequestData.NameFL,
				benefitRequestData.SubscriberNameFL);
		}

		private static string ToText(InsPendingReviewData? insPendingReviewData) {
			if(insPendingReviewData==null) {
				return "gone";
			}
			DbInsPending insPending=insPendingReviewData.InsPending;
			StringBuilder stringBuilder=new StringBuilder(string.Join("|",insPending.PatNum,insPending.PatNumSubscriber,insPending.Relationship,insPending.Ordinal,insPending.CarrierName,insPending.GroupName,insPending.GroupNum,
				insPending.Employer,insPending.SubscriberID,insPendingReviewData.PatPlanCount,insPendingReviewData.SubscriberOutside?.GetNameFL()));
			foreach(DbPatient patient in insPendingReviewData.Family.ListPats) {
				stringBuilder.Append('\n').Append(patient.PatNum).Append(' ').Append(patient.GetNameFL()).Append(' ').Append(patient.PatStatus);
			}
			return stringBuilder.ToString();
		}

		///<summary>The coverages with the most history, with the most payments received, and one without either.</summary>
		private static IEnumerable<ReadCase> GetHistoryCases(ReadData readData) {
			string MakeCommand(ClaimProcStatus claimProcStatus) => "SELECT PatPlanNum FROM patplan INNER JOIN claimproc ON claimproc.PatNum=patplan.PatNum AND claimproc.InsSubNum=patplan.InsSubNum AND claimproc.Status="
				+(int)claimProcStatus+" GROUP BY PatPlanNum ORDER BY COUNT(*) DESC,PatPlanNum LIMIT 2";
			List<long> listPatPlanNums=readData.GetNums(MakeCommand(ClaimProcStatus.InsHist)).Concat(readData.GetNums(MakeCommand(ClaimProcStatus.Received)))
				.Concat(readData.GetNums("SELECT PatPlanNum FROM patplan LEFT JOIN claimproc ON claimproc.InsSubNum=patplan.InsSubNum WHERE claimproc.ClaimProcNum IS NULL ORDER BY PatPlanNum LIMIT 1")).Distinct().ToList();
			foreach(DbPatPlan patPlan in listPatPlanNums.Select(PatPlans.GetByPatPlanNum)) {
				yield return new ReadCase("PatPlanNum "+patPlan.PatPlanNum,() => ToText(InsHistDates.GetShown(patPlan.PatNum,patPlan.InsSubNum,InsHistCategories.GetAll())));
			}
		}

		///<summary>With the most subscriptions, with one that covers the most, and nobody's. None whose plan is gone: that would be repaired.</summary>
		private static IEnumerable<ReadCase> GetSubscriberCases(ReadData readData) {
			const string WHOLE=" WHERE Subscriber NOT IN (SELECT s.Subscriber FROM inssub s LEFT JOIN insplan ON insplan.PlanNum=s.PlanNum WHERE insplan.PlanNum IS NULL)";
			List<long> listPatNums=readData.GetNums("SELECT Subscriber FROM inssub"+WHOLE+" GROUP BY Subscriber ORDER BY COUNT(*) DESC,Subscriber LIMIT 2")
				.Concat(readData.GetNums("SELECT Subscriber FROM inssub INNER JOIN patplan ON patplan.InsSubNum=inssub.InsSubNum"+WHOLE+" GROUP BY Subscriber,inssub.InsSubNum ORDER BY COUNT(*) DESC,Subscriber LIMIT 2"))
				.Concat(readData.GetNums("SELECT PatNum FROM patient WHERE PatNum NOT IN (SELECT Subscriber FROM inssub) ORDER BY PatNum LIMIT 1")).Distinct().ToList();
			return listPatNums.Select(patNum => new ReadCase("PatNum "+patNum,() => SubscriberPlans.Read(patNum).Select(x => new SubscriberPlanShown {
				InsSubNum=x.InsSubNum,CarrierName=x.CarrierName,GroupNum=x.GroupNum,IsPlanGone=x.IsPlanGone,PatNumsCovered=string.Join(",",x.PatNumsCovered.OrderBy(y => y)) }).ToList()) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]=nameof(SubscriberPlanShown.InsSubNum) } } });
		}

		public sealed class SubscriberPlanShown {
			public long InsSubNum { get; set; }
			public string CarrierName { get; set; }="";
			public string GroupNum { get; set; }="";
			public bool IsPlanGone { get; set; }
			public string PatNumsCovered { get; set; }="";
		}
	}
}
