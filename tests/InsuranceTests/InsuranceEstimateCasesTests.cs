// The made-up cases of EstimateCases.json: what is left of a deductible, and of an estimate after the limits, straight through Benefits.GetDeductibleByCode and Benefits.GetLimitationByCode, and what the insurance boxes show (BenefitsLeft.GetCoverages), on a scratch
// database (the insurance categories come from it). The OpenPMS API can run the same file. Synthetic data only.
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
	public class InsuranceEstimateCasesTests {
		private const long PLAN_NUM=890001;
		private const long PAT_PLAN_NUM=890002;
		private const long INS_SUB_NUM=890003;
		private const long PAT_NUM=890004;
		private const int AGE=30;

		[TestInitialize]
		public void TestInitialize() {
			InsDb.Begin();
		}

		[TestMethod]
		public void EveryCase_GivesWhatIsExpected() {
			CovCat covCatOwn=CovCatT.CreateCovCat("Own");
			CovCat covCatHidden=CovCatT.CreateCovCat("Hidden",isHidden:true);
			List<CovSpan> listCovSpans=new[] { covCatOwn,covCatHidden }.Select(x => CovSpanT.CreateCovSpan(x.CovCatNum,"D2700","D2799")).ToList();
			try {
				RunCases();
			}
			finally {
				listCovSpans.ForEach(x => CovSpans.Delete(x));
				CovCats.Delete(covCatOwn);
				CovCats.Delete(covCatHidden);
				CovCats.RefreshCache();
				CovSpans.RefreshCache();
			}
		}

		private static void RunCases() {
			using Stream stream=typeof(InsuranceEstimateCasesTests).Assembly.GetManifestResourceStream("EstimateCases.json")!;
			using JsonDocument jsonDocument=JsonDocument.Parse(stream);
			foreach(JsonProperty jsonProperty in jsonDocument.RootElement.GetProperty("Categories").EnumerateObject()) {
				Assert.AreEqual(jsonProperty.Value.GetString(),string.Join(",",CovSpans.GetForCat(GetCovCatNum(jsonProperty.Name)).OrderBy(x => x.FromCode).Select(x => x.FromCode+"-"+x.ToCode)),jsonProperty.Name);
			}
			Dictionary<string,long> dictionaryCodeGroupNums=new Dictionary<string,long>();
			List<string> listWrong=new List<string>();
			int count=0;
			foreach(JsonElement jsonElement in jsonDocument.RootElement.GetProperty("Cases").EnumerateArray()) {
				count++;
				string expected=jsonElement.GetProperty("Expected").TryGetProperty("Deductible",out JsonElement jsonElementDeductible) ? Text(jsonElementDeductible.GetDouble())
					: jsonElement.GetProperty("Expected").TryGetProperty("Shown",out JsonElement _) ? GetNumber(jsonElement.GetProperty("Expected"),"Shown")+" "+GetNumber(jsonElement.GetProperty("Expected"),"Left")
					: Text(jsonElement.GetProperty("Expected").GetProperty("Estimate").GetDouble())+" "+jsonElement.GetProperty("Expected").GetProperty("Note").GetString();
				string actual=Run(jsonElement,dictionaryCodeGroupNums);
				if(actual!=expected) {
					listWrong.Add(jsonElement.GetProperty("Name").GetString()+": expected "+expected+", is "+actual);
				}
			}
			Assert.IsTrue(count>50);
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		private static string Run(JsonElement jsonElement,Dictionary<string,long> dictionaryCodeGroupNums) {
			List<Benefit> listBenefits=new List<Benefit>();
			foreach(JsonElement element in jsonElement.GetProperty("Benefits").EnumerateArray()) {
				bool isOfPatient=element.TryGetProperty("Of",out JsonElement _) && Is(element,"Of","Patient","Plan");
				Benefit benefit=new Benefit { BenefitNum=listBenefits.Count+1,PlanNum=isOfPatient ? 0 : PLAN_NUM,PatPlanNum=isOfPatient ? PAT_PLAN_NUM : 0,Percent=-1,MonetaryAmt=element.GetProperty("Amount").GetDouble(),
					BenefitType=Is(element,"Type","Deductible","Limit") ? InsBenefitType.Deductible : InsBenefitType.Limitations,
					CoverageLevel=Is(element,"Level","Family","Person") ? BenefitCoverageLevel.Family : BenefitCoverageLevel.Individual,
					TimePeriod=Is(element,"Period","Lifetime","Year") ? BenefitTimePeriod.Lifetime : BenefitTimePeriod.CalendarYear };
				if(element.TryGetProperty("Category",out JsonElement category)) {
					benefit.CovCatNum=GetCovCatNum(category.GetString()!);
				}
				if(element.TryGetProperty("Code",out JsonElement code)) {
					benefit.CodeNum=GetCodeNum(code.GetString()!);
				}
				if(element.TryGetProperty("CodeGroup",out JsonElement codeGroup)) {
					string codes=codeGroup.GetString()!;
					GetCodeNum(codes);
					if(!dictionaryCodeGroupNums.ContainsKey(codes)) {
						dictionaryCodeGroupNums.Add(codes,CodeGroupDbTests.NewCodeGroup(codes).CodeGroupNum);
					}
					benefit.CodeGroupNum=dictionaryCodeGroupNums[codes];
				}
				if(element.TryGetProperty("YearlyMaximum",out JsonElement _)) {//absent: nobody decided
					benefit.YearlyMaximum=Is(element,"YearlyMaximum","Separate","Counts") ? EnumYearlyMaximum.Separate : EnumYearlyMaximum.Counts;
				}
				listBenefits.Add(benefit);
			}
			listBenefits.Sort();//as Benefits.Refresh gives them
			List<ClaimProcHist> listClaimProcHists=new List<ClaimProcHist>();
			List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
			foreach(JsonElement element in jsonElement.GetProperty("Used").EnumerateArray()) {
				bool isPlan=Is(element,"From","Plan","Claim");
				string code=element.GetProperty("Code").GetString()!;
				if(code!="") {//an adjustment to insurance benefits is of no procedure
					GetCodeNum(code);
				}
				(isPlan ? listClaimProcHistsLoop : listClaimProcHists).Add(new ClaimProcHist { ProcDate=GetDate(element),StrProcCode=code,Amount=element.GetProperty("Paid").GetDouble(),
					Deduct=element.GetProperty("Deductible").GetDouble(),PlanNum=PLAN_NUM,InsSubNum=INS_SUB_NUM,PatNum=Is(element,"Who","Other","Patient") ? PAT_NUM+1 : PAT_NUM,
					Status=isPlan ? ClaimProcStatus.Estimate : ClaimProcStatus.Received,IsDateAsOf=isPlan,Surf="",ToothNum="",ToothRange="" });
			}
			JsonElement jsonElementAsked=jsonElement.GetProperty("Asked");
			string what=jsonElementAsked.GetProperty("What").GetString()!;
			if(what.StartsWith("Shown")) {
				bool isFamily=Is(jsonElementAsked,"Level","Family","Person");
				CoverageLeft coverageLeft=BenefitsLeft.GetCoverages(new Patient { PatNum=PAT_NUM },new List<PatPlan> { new PatPlan { PatPlanNum=PAT_PLAN_NUM,PatNum=PAT_NUM,InsSubNum=INS_SUB_NUM } },
					new List<InsSub> { new InsSub { InsSubNum=INS_SUB_NUM,PlanNum=PLAN_NUM } },new List<InsPlan> { new InsPlan { PlanNum=PLAN_NUM } },listBenefits,listClaimProcHists,GetDate(jsonElementAsked)).Single();
				if(what=="Shown deductible") {
					return Show(isFamily ? coverageLeft.FamilyDeductible : coverageLeft.Deductible)+" "+Show(isFamily ? null : coverageLeft.DeductibleRemaining);
				}
				Assert.AreEqual("Shown maximum",what);
				return Show(isFamily ? coverageLeft.FamilyAnnualMax : coverageLeft.AnnualMax)+" "+Show(isFamily ? null : coverageLeft.Remaining);
			}
			string codeAsked=jsonElementAsked.GetProperty("Code").GetString()!;
			GetCodeNum(codeAsked);
			InsPlan insPlan=new InsPlan { PlanNum=PLAN_NUM };
			if(Is(jsonElementAsked,"What","Deductible","Limit")) {
				return Text(Benefits.GetDeductibleByCode(listBenefits,PLAN_NUM,PAT_PLAN_NUM,GetDate(jsonElementAsked),codeAsked,listClaimProcHists,listClaimProcHistsLoop,insPlan,PAT_NUM));
			}
			double left=Benefits.GetLimitationByCode(listBenefits,PLAN_NUM,PAT_PLAN_NUM,GetDate(jsonElementAsked),codeAsked,listClaimProcHists,listClaimProcHistsLoop,insPlan,PAT_NUM,out string note,
				jsonElementAsked.GetProperty("Estimate").GetDouble(),AGE,INS_SUB_NUM,-1,out LimitationTypeMet _);
			return Text(left)+" "+note;
		}

		///<summary>True for the first word, false for the second; any other word is a mistake in the file.</summary>
		private static bool Is(JsonElement jsonElement,string name,string wordTrue,string wordFalse) {
			string word=jsonElement.GetProperty(name).GetString()!;
			Assert.IsTrue(word==wordTrue || word==wordFalse,name+": "+word);
			return word==wordTrue;
		}

		private static string GetNumber(JsonElement jsonElement,string name) {
			return Show(jsonElement.GetProperty(name).ValueKind==JsonValueKind.Null ? (double?)null : jsonElement.GetProperty(name).GetDouble());
		}

		private static string Show(double? amount) {
			return amount==null ? "none" : Text(amount.Value);
		}

		private static DateTime GetDate(JsonElement jsonElement) {
			return DateTime.ParseExact(jsonElement.GetProperty("Date").GetString()!,"yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static long GetCovCatNum(string description) {
			return CovCats.GetDeepCopy().Single(x => x.Description==description).CovCatNum;
		}

		private static long GetCodeNum(string code) {
			ProcedureCodeT.AddIfNotPresent(code);
			return ProcedureCodeT.GetCodeNum(code);
		}

		private static string Text(double amount) {
			return amount.ToString("0.00",CultureInfo.InvariantCulture);
		}
	}
}
