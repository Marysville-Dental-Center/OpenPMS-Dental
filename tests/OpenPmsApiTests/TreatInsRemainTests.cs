// READS-TP (docs/port-notes/READS-TP.md, step 5): Insurance Remaining looks the same, to the cent, read from the database and from the stand-in of the API (getPatientInsuranceSummary), in one call and without a question to
// the database; and an answer that lacks something is refused, not shown as an empty box. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using DbCarrier=OpenPmsDentalBusiness.Carrier;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Patient=OpenPmsDentalBusiness.Patient;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	public partial class TreatModuleTests {
		private const string PATH_SUMMARY="/patplans/Summary";

		///<summary>getPatientInsuranceSummary, by the words of the specification, as of today.</summary>
		private static JsonObject GetSummaryAnswer(long patNum) {
			Family family=Patients.GetFamily(patNum);
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<Benefit> listBenefits=Benefits.Refresh(listPatPlans,listInsSubs);
			List<CoverageLeft> listCoverages=BenefitsLeft.GetCoverages(family.GetPatient(patNum),listPatPlans,listInsSubs,listInsPlans,listBenefits,
				ClaimProcs.GetHistList(patNum,listBenefits,listPatPlans,listInsPlans,DateTime.Today,listInsSubs),DateTime.Today);
			List<Procedure> listProcedures=Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.C && x.ProcDate<=DateTime.Today);
			List<DbClaimProc> listClaimProcs=ClaimProcs.Refresh(patNum);
			JsonNode? ToMoney(double? amount) => amount==null ? null : JsonValue.Create((decimal)amount.Value);
			JsonObject GetLimit(Benefit benefit,InsSub insSub,InsPlan insPlan) {
				DateTime dateStart=new DateTime(DateTime.Today.Year,1,1);
				if(benefit.TimePeriod==BenefitTimePeriod.ServiceYear) {
					dateStart=new DateTime(DateTime.Today.Year,Math.Max((int)insPlan.MonthRenew,1),1);
					dateStart=dateStart>DateTime.Today ? dateStart.AddYears(-1) : dateStart;
				}
				else if(benefit.TimePeriod==BenefitTimePeriod.NumberInLast12Months) {
					dateStart=DateTime.Today.AddYears(-1).AddDays(1);
				}
				return new JsonObject { ["BenefitNum"]=benefit.BenefitNum,["CovCatNum"]=benefit.CovCatNum,["CoverageLevel"]=benefit.CoverageLevel.ToString(),["TimePeriod"]=benefit.TimePeriod.ToString(),
					["Quantity"]=(int)benefit.Quantity,["Used"]=listProcedures.Where(x => x.ProcDate>=dateStart && listClaimProcs.Exists(y => y.ProcNum==x.ProcNum && y.InsSubNum==insSub.InsSubNum)
						&& CovSpans.GetCats(ProcedureCodes.GetProcCode(x.CodeNum).ProcCode).Contains(benefit.CovCatNum)).Sum(x => (decimal)ProcedureCodes.GetProcCode(x.CodeNum).CanadaTimeUnits) };
			}
			JsonArray arrayItems=new JsonArray();
			foreach(PatPlan patPlan in listPatPlans) {
				InsSub insSub=InsSubs.GetSub(patPlan.InsSubNum,listInsSubs);
				InsPlan insPlan=InsPlans.GetPlan(insSub.PlanNum,listInsPlans);
				DbCarrier carrier=Carriers.GetCarrier(insPlan.CarrierNum);
				Patient subscriber=Patients.GetLim(insSub.Subscriber);
				CoverageLeft coverageLeft=listCoverages.Single(x => x.PatPlanNum==patPlan.PatPlanNum);
				arrayItems.Add(new JsonObject {
					["PatPlan"]=ApiRowValues.ToJson(ApiRowTables.Get<PatPlan>(),patPlan),["InsSub"]=ApiRowValues.ToJson(ApiRowTables.Get<InsSub>(),insSub),["InsPlan"]=ApiRowValues.ToJson(ApiRowTables.Get<InsPlan>(),insPlan),
					["Carrier"]=ApiRowValues.ToJson(ApiRowTables.Get<DbCarrier>(),carrier),["IsTerminated"]=false,
					["Subscriber"]=ScreenPractice.ToNode(new PatientNames { PatNum=subscriber.PatNum,LName=subscriber.LName,FName=subscriber.FName,MiddleI=subscriber.MiddleI,Preferred=subscriber.Preferred }),
					["FamilyAnnualMax"]=ToMoney(coverageLeft.FamilyAnnualMax),["FamilyDeductible"]=ToMoney(coverageLeft.FamilyDeductible),["AnnualMax"]=ToMoney(coverageLeft.AnnualMax),["InsUsed"]=ToMoney(coverageLeft.Used),
					["PendingInsEst"]=ToMoney(coverageLeft.Pending),["RemainingAfterPending"]=ToMoney(coverageLeft.Remaining),["Deductible"]=ToMoney(coverageLeft.Deductible),
					["DeductibleRemaining"]=ToMoney(coverageLeft.DeductibleRemaining),
					["ServiceLimits"]=ScreenPractice.ToArray(listBenefits.FindAll(x => x.CovCatNum!=0 && x.BenefitType==InsBenefitType.Limitations && x.QuantityQualifier==BenefitQuantity.NumberOfServices
						&& (x.PatPlanNum==patPlan.PatPlanNum || x.PatPlanNum==0 && x.PlanNum==insPlan.PlanNum)).Select(x => GetLimit(x,insSub,insPlan))),
				});
			}
			return new JsonObject { ["PatNum"]=patNum,["Items"]=arrayItems };
		}

		private static string GetTextOfRemaining(FormInsRemain form) {
			return GetTextOfWindow(form)+"\n"+GetTextOfGrids(WindowRig.Get<GridOD>(form,"gridRemainTimeUnits"));
		}

		[TestMethod]
		[Timeout(240000)]
		public void InsuranceRemaining_OpensTheSame_FromTheDatabase_AndFromTheApi() {
			List<string> listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				Patient lena=_treatDb.AddLena();
				Patient[] arrayPatients=new[] { lena,_treatDb.Tina,_treatDb.Nora };
				List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi:isApi);
					foreach(Patient patient in arrayPatients) {
						if(isApi) {
							moduleRig.Kit!.Lists.Documents[PATH_SUMMARY]=GetSummaryAnswer(patient.PatNum);
							moduleRig.SwitchSavesOn();
							moduleRig.TakeCalls();
						}
						List<string> listCommands=Watch(() => {
							using FormInsRemain form=Place(new FormInsRemain(patient.PatNum));
							moduleRig.WaitUntil(() => WindowRig.Get<Control>(form,"gridRemainTimeUnits").Enabled,"the window");
							moduleRig.Pump(50);
							arrayTexts[isApi ? 1 : 0].Add(GetTextOfRemaining(form));
						});
						if(!isApi) {
							Assert.IsTrue(listCommands.Count>0,"The monitor sees today's questions.");
							continue;
						}
						Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
						RecordedRequest recordedRequest=moduleRig.Kit!.Server.GetRequests().Single();
						StringAssert.EndsWith(recordedRequest.PathAndQuery,PATH_SUMMARY+"?PatNum="+patient.PatNum);
					}
					if(!isApi) {
						continue;
					}
					//What is missing is a broken answer: no box stays empty for it
					foreach(string part in new[] { "DeductibleRemaining","ServiceLimits","FamilyDeductible","Subscriber" }) {
						JsonObject jsonObject=GetSummaryAnswer(lena.PatNum);
						jsonObject["Items"]![0]!.AsObject().Remove(part);
						moduleRig.Kit!.Lists.Documents[PATH_SUMMARY]=jsonObject;
						using FormInsRemain form=Place(new FormInsRemain(lena.PatNum));
						moduleRig.WaitUntil(() => form.DialogResult==DialogResult.Cancel,"the end without "+part);
					}
				}
				for(int i=0;i<arrayPatients.Length;i++) {
					Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i],arrayPatients[i].FName);
				}
				Console.WriteLine(arrayTexts[1][0]);
				foreach(string text in new[] { "Lena 'Leni' Q Sampleton","Example Life","Unused Mutual"," | Perio | 8 | 3.00 | 5.00"," | Perio | 6 | "," | Diagnostic | 2 | 0.00 | 2.00"," | Perio | 4 | 2.50 | 1.50"," | Preventive | 1 | 0.00 | 1.00",
					" | Perio | 1 | 2.00 | 0" })
				{
					StringAssert.Contains(arrayTexts[1][0],text);
				}
				StringAssert.Contains(arrayTexts[1][0],"20.00","What is left of the family's deductible, not the 30.00 of the patient's own.");
			});
			Assert.AreEqual(4,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Insurance Remaining cannot be opened now.");
		}
	}
}
