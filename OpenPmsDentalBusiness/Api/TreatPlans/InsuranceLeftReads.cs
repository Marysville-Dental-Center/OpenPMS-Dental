// READS-TP (docs/port-notes/READS-TP.md, step 5): what the Insurance Remaining window shows, in one answer of the OpenPMS API (getPatientInsuranceSummary) as of today: what each coverage has and what is left of it, and its
// limits by a number of services.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	public sealed class InsuranceLeftData {
		private static readonly string _operationId=ApiOperations.GetPatientInsuranceSummary.OperationId;
		///<summary>Of every coverage, in its order.</summary>
		public List<CoverageLeft> ListCoverages { get; }=new List<CoverageLeft>();
		///<summary>In the order of Benefits.GetServiceLimitsLeft.</summary>
		public List<ServiceLimitLeft> ListServiceLimits { get; }

		///<summary>Throws ApiException for an answer that cannot be used. A member that is missing is not an empty box.</summary>
		public InsuranceLeftData(JsonObject jsonObject) {
			List<(CoverageServiceLimit limit,ServiceLimitLeft left)> listLimits=new List<(CoverageServiceLimit,ServiceLimitLeft)>();
			PatPlanSummary patPlanSummary;
			try {
				patPlanSummary=jsonObject.Deserialize<PatPlanSummary>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
			for(int i=0;i<patPlanSummary.Items.Count;i++) {
				PatPlanSummaryItem item=patPlanSummary.Items[i];
				JsonObject jsonObjectItem=(JsonObject)jsonObject[nameof(PatPlanSummary.Items)]![i]!;
				foreach(string part in new[] { nameof(item.FamilyAnnualMax),nameof(item.FamilyDeductible),nameof(item.AnnualMax),nameof(item.Deductible),nameof(item.DeductibleRemaining),nameof(item.RemainingAfterPending),nameof(item.InsUsed),
					nameof(item.PendingInsEst),nameof(item.ServiceLimits),nameof(item.Subscriber) })
				{
					if(!jsonObjectItem.ContainsKey(part)) {
						throw ApiRowValues.MakeInvalidAnswer(_operationId,part);
					}
				}
				if(item.PatPlan.PatPlanNum==null || item.InsUsed==null || item.PendingInsEst==null || item.ServiceLimits==null) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");
				}
				ListCoverages.Add(new CoverageLeft { PatPlanNum=item.PatPlan.PatPlanNum.Value,FamilyAnnualMax=(double?)item.FamilyAnnualMax,FamilyDeductible=(double?)item.FamilyDeductible,AnnualMax=(double?)item.AnnualMax,
					Deductible=(double?)item.Deductible,DeductibleRemaining=(double?)item.DeductibleRemaining,Remaining=(double?)item.RemainingAfterPending,Pending=(double)item.PendingInsEst.Value,
					Used=(double)item.InsUsed.Value });
				PatientNames? patientNames=item.Subscriber;//null when the person is gone
				foreach(CoverageServiceLimit limit in item.ServiceLimits) {
					CovCat? covCat=CovCats.GetCovCat(limit.CovCatNum);
					if(covCat==null) {
						continue;//as from the database
					}
					listLimits.Add((limit,new ServiceLimitLeft { CarrierName=item.Carrier?.CarrierName,Quantity=limit.Quantity,Used=(double)limit.Used,CategoryDescription=covCat.Description,
						SubscriberName=patientNames==null ? null : Patients.GetNameFL(patientNames.LName,patientNames.FName,patientNames.Preferred,patientNames.MiddleI) }));
				}
			}
			//The database is asked for the benefits of all coverages together, in the order of Benefit.CompareTo; the answer has them for each coverage.
			ListServiceLimits=listLimits.OrderBy(x => SetupListCalls.ToEnum<BenefitCoverageLevel>(x.limit.CoverageLevel,_operationId,nameof(x.limit.CoverageLevel)))
				.ThenBy(x => CovCats.GetFindIndex(y => y.CovCatNum==x.limit.CovCatNum))
				.ThenBy(x => SetupListCalls.ToEnum<BenefitTimePeriod>(x.limit.TimePeriod,_operationId,nameof(x.limit.TimePeriod))==BenefitTimePeriod.NumberInLast12Months)
				.Select(x => x.left).ToList();
		}

		///<summary>Waits. Throws ApiException.</summary>
		public static InsuranceLeftData Read(long patNum) {
			return new InsuranceLeftData(TreatPlanCalls.GetSession().Send<JsonObject>(new ApiCall(ApiOperations.GetPatientInsuranceSummary) {
				Query=new List<KeyValuePair<string,string>> { KeyValuePair.Create(nameof(PatPlan.PatNum),patNum.ToString(CultureInfo.InvariantCulture)) } }).Value!);
		}
	}
}
