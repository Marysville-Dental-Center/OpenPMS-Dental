// Frequency limits with the level Individual in an estimate (docs/specs/frequency-limits-individual.md): the made-up cases of FrequencyCases.json, each with a plan, a history and a planned procedure on the scratch database, through
// Procedures.ComputeEstimates. The OpenPMS API runs the same file. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace InsuranceTests {
	[TestClass]
	public class FrequencyCasesTests {
		[TestMethod]
		public void EveryCase_GivesWhatIsExpected() {
			CheckCases("After");
		}

		private static void CheckCases(string expected) {
			InsDb.Begin();
			using Stream stream=typeof(FrequencyCasesTests).Assembly.GetManifestResourceStream("FrequencyCases.json")!;
			using JsonDocument jsonDocument=JsonDocument.Parse(stream);
			JsonElement root=jsonDocument.RootElement;
			long covCatNum=CovCats.GetForEbenCat(EbenefitCategory.RoutinePreventive).CovCatNum;
			Assert.AreEqual(root.GetProperty("Categories").GetProperty("RoutinePreventive").GetString(),string.Join(",",CovSpans.GetForCat(covCatNum).Select(x => x.FromCode+"-"+x.ToCode)));
			string[] arrayCodes=root.GetProperty("CodeGroups").GetProperty("Cleanings").EnumerateArray().Select(x => x.GetString()!).ToArray();
			foreach(string code in arrayCodes) {
				ProcedureCodeT.CreateProcCode(code);
			}
			ProcedureCodes.RefreshCache();
			long codeGroupNum=CodeGroupDbTests.NewCodeGroup(string.Join(",",arrayCodes)).CodeGroupNum;
			bool isChecked=PrefC.GetBool(PrefName.InsChecksFrequency);
			List<string> listWrong=new List<string>();
			int count=0;
			try {
				foreach(JsonElement jsonElement in root.GetProperty("Cases").EnumerateArray()) {
					count++;
					PrefT.UpdateBool(PrefName.InsChecksFrequency,!jsonElement.TryGetProperty("ChecksFrequency",out JsonElement checks) || checks.GetBoolean());
					JsonElement jsonElementExpected=jsonElement.GetProperty(expected);
					string textExpected=jsonElementExpected.GetProperty("Insurance").GetDouble()+" "+jsonElementExpected.GetProperty("Patient").GetDouble()+" "+jsonElementExpected.GetProperty("Note").GetString();
					string textActual=Run(jsonElement,covCatNum,codeGroupNum);
					if(textActual!=textExpected) {
						listWrong.Add(jsonElement.GetProperty("Id").GetInt32()+" "+jsonElement.GetProperty("Name").GetString()+": expected "+textExpected+", is "+textActual);
					}
				}
			}
			finally {
				PrefT.UpdateBool(PrefName.InsChecksFrequency,isChecked);
			}
			Assert.IsTrue(count>=36);
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		private static string Run(JsonElement jsonElement,long covCatNum,long codeGroupNum) {
			string name="Freq"+jsonElement.GetProperty("Id").GetInt32();
			Patient patient=PatientT.CreatePatient(name,birthDate:new DateTime(1996,1,1));
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Synthetic Payer "+name,monthRenew:jsonElement.TryGetProperty("RenewMonth",out JsonElement renewMonth) ? renewMonth.GetInt32() : 0);
			InsPlan insPlan=insuranceInfo.PriInsPlan;
			long insSubNum=insuranceInfo.PriInsSub.InsSubNum;
			Benefits.Insert(new Benefit { PlanNum=insPlan.PlanNum,BenefitType=InsBenefitType.CoInsurance,Percent=100 });
			foreach(JsonElement element in jsonElement.GetProperty("Benefits").EnumerateArray()) {
				Benefits.Insert(MakeBenefit(element,insPlan.PlanNum,insuranceInfo.PriPatPlan.PatPlanNum,covCatNum,codeGroupNum));
			}
			foreach(JsonElement element in jsonElement.GetProperty("History").EnumerateArray()) {
				Procedure procedureDone=CreateProcedure(patient,element,ProcStat.C,100);
				ClaimProcs.Insert(new ClaimProc { ProcNum=procedureDone.ProcNum,PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSubNum,InsPayAmt=element.GetProperty("Paid").GetDouble(),ProcDate=procedureDone.ProcDate,
					DateCP=procedureDone.ProcDate,Status=element.GetProperty("Status").GetString()=="InsHist" ? ClaimProcStatus.InsHist : ClaimProcStatus.Received });
			}
			JsonElement planned=jsonElement.GetProperty("Planned");
			Procedure procedure=CreateProcedure(patient,planned,ProcStat.TP,planned.GetProperty("Fee").GetDouble());
			List<Benefit> listBenefits=Benefits.Refresh(insuranceInfo.ListPatPlans,insuranceInfo.ListInsSubs);
			List<ClaimProcHist> listClaimProcHists=ClaimProcs.GetHistList(patient.PatNum,listBenefits,insuranceInfo.ListPatPlans,insuranceInfo.ListInsPlans,procedure.ProcDate,insuranceInfo.ListInsSubs);
			List<ClaimProc> listClaimProcs=new List<ClaimProc>();
			Procedures.ComputeEstimates(procedure,patient.PatNum,ref listClaimProcs,false,insuranceInfo.ListInsPlans,insuranceInfo.ListPatPlans,listBenefits,listClaimProcHists,new List<ClaimProcHist>(),true,30,insuranceInfo.ListInsSubs);
			ClaimProc claimProc=ClaimProcs.Refresh(patient.PatNum).Single(x => x.ProcNum==procedure.ProcNum);
			return claimProc.InsEstTotal+" "+(procedure.ProcFee-claimProc.InsEstTotal)+" "+claimProc.EstimateNote;
		}

		private static Procedure CreateProcedure(Patient patient,JsonElement jsonElement,ProcStat procStat,double fee) {
			return ProcedureT.CreateProcedure(patient,jsonElement.GetProperty("Code").GetString(),procStat,jsonElement.TryGetProperty("Tooth",out JsonElement tooth) ? tooth.GetString() : "",fee,
				DateTime.ParseExact(jsonElement.GetProperty("Date").GetString()!,"yyyy-MM-dd",CultureInfo.InvariantCulture));
		}

		private static Benefit MakeBenefit(JsonElement jsonElement,long planNum,long patPlanNum,long covCatNum,long codeGroupNum) {
			bool isOfPatient=Word(jsonElement,"Of","Plan","Patient")=="Patient";
			string level=Word(jsonElement,"Level","None","Person","Family");
			Benefit benefit=new Benefit { PlanNum=isOfPatient ? 0 : planNum,PatPlanNum=isOfPatient ? patPlanNum : 0,BenefitType=InsBenefitType.Limitations,Quantity=(byte)jsonElement.GetProperty("Quantity").GetInt32(),
				CoverageLevel=level=="None" ? BenefitCoverageLevel.None : level=="Family" ? BenefitCoverageLevel.Family : BenefitCoverageLevel.Individual };
			if(jsonElement.TryGetProperty("Code",out JsonElement code)) {
				benefit.CodeNum=ProcedureCodeT.CreateProcCode(code.GetString()).CodeNum;
			}
			else if(jsonElement.TryGetProperty("CodeGroup",out JsonElement _)) {
				benefit.CodeGroupNum=codeGroupNum;
			}
			else {
				Assert.AreEqual("RoutinePreventive",jsonElement.GetProperty("Category").GetString());
				benefit.CovCatNum=covCatNum;
			}
			if(Word(jsonElement,"Kind","Frequency","Age")=="Age") {
				benefit.QuantityQualifier=BenefitQuantity.AgeLimit;
				return benefit;
			}
			string unit=Word(jsonElement,"Unit","PerCalendarYear","PerServiceYear","InLast12Months","Lifetime","EveryMonths","EveryYears");
			benefit.QuantityQualifier=unit=="EveryMonths" ? BenefitQuantity.Months : unit=="EveryYears" ? BenefitQuantity.Years : BenefitQuantity.NumberOfServices;
			benefit.TimePeriod=unit=="PerCalendarYear" ? BenefitTimePeriod.CalendarYear : unit=="PerServiceYear" ? BenefitTimePeriod.ServiceYear : unit=="InLast12Months" ? BenefitTimePeriod.NumberInLast12Months
				: unit=="Lifetime" ? BenefitTimePeriod.Lifetime : BenefitTimePeriod.None;
			return benefit;
		}

		///<summary>Any other word is a mistake in the file.</summary>
		private static string Word(JsonElement jsonElement,string name,params string[] arrayWords) {
			string word=jsonElement.GetProperty(name).GetString()!;
			CollectionAssert.Contains(arrayWords,word,name);
			return word;
		}
	}
}
