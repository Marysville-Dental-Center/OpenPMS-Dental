// READS-G10: Edit Insurance Plan (docs/port-notes/READS-INS.md, section 2): what it opens with, how everything is now before a save, what it asks at a click, and what its older eligibility request says.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using DbBenefit=OpenPmsDentalBusiness.Benefit;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace ApiTrialTests.Reads {
	public static class InsPlanEditReads {
		private const string TABLE=ReadResult.NAME+".";
		private const string FROM_COVERAGE=" FROM patplan INNER JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum INNER JOIN insplan ON insplan.PlanNum=inssub.PlanNum ";
		private const string FROM_SUB=" FROM inssub INNER JOIN insplan ON insplan.PlanNum=inssub.PlanNum ";
		///<summary>With more, the window has a button in place of the names, sooner than with the database (READS-INS, section 2).</summary>
		private const int SUBSCRIBERS_LISTED=500;
		private const string NOT_SHOWN="The birth date is not shown to this user, so there is no request.";
		private static readonly EnumPermType[] _arrayRights={ EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule,EnumPermType.InsuranceVerification };
		private static readonly EnumPermType[] _arrayRightsPatient={ EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ImagingModule,EnumPermType.ManageModule,EnumPermType.ClaimView };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Edit Insurance Plan, as it opens") { Covers=new[] { "InsPlanEditData.Read" },Operations=new[] { ApiOperations.GetInsPlanEdit },Rights=_arrayRights,
				Cases=x => GetOpened(x).Select(y => new ReadCase(ToText(y),() => Show(InsPlanEditData.Read(y))) { Rules=GetRules() }) };
			yield return new ReadTrial("Edit Insurance Plan, how it is now") { Covers=new[] { "InsPlanEditData.ReadNow" },Operations=new[] { ApiOperations.GetInsPlanEdit },Rights=_arrayRights,
				Cases=x => GetOpened(x).Select(y => new ReadCase(ToText(y),() => ShowNow(InsPlanEditData.ReadNow(y))) { Rules=GetRules() }) };
			yield return new ReadTrial("InsPlanEditData.GetAdjustments") { Covers=new[] { "InsPlanEditData.GetAdjustments" },Operations=new[] { ApiOperations.GetInsPlanEdit },Rights=_arrayRights,
				Cases=x => GetCoverages(x).Select(y => new ReadCase(ToText(y),() => MakeAdjustments(InsPlanEditData.GetAdjustments(y))) { Rules=GetRules() }) };
			yield return new ReadTrial("InsPlanEditData.GetDateLastBenefitRequest") { Covers=new[] { "InsPlanEditData.GetDateLastBenefitRequest" },Operations=new[] { ApiOperations.GetInsPlanEdit },Rights=_arrayRights,
				Cases=x => GetCoverages(x).Select(y => new ReadCase(ToText(y),() => InsPlanEditData.GetDateLastBenefitRequest(y).Date)) };//the window shows the day
			yield return new ReadTrial("InsPlanEditData.CountOtherSubscriptions") { Covers=new[] { "InsPlanEditData.CountOtherSubscriptions" },Operations=new[] { ApiOperations.ListInsPlanSubscribers },Rights=_arrayRights,
				Cases=x => GetShared(x).Select(y => new ReadCase(ToText(y),() => InsPlanEditData.CountOtherSubscriptions(y))) };
			yield return new ReadTrial("InsPlanEditData.GetOtherSubscribers") { Covers=new[] { "InsPlanEditData.GetOtherSubscribers" },Operations=new[] { ApiOperations.ListInsPlanSubscribers },Rights=_arrayRights,
				Cases=x => GetShared(x).Select(y => new ReadCase(ToText(y),() => InsPlanEditData.GetOtherSubscribers(y))) };
			yield return new ReadTrial("InsPlanEditData.GetBenefitNotesOfOther") { Covers=new[] { "InsPlanEditData.GetBenefitNotesOfOther" },Operations=new[] { ApiOperations.GetInsPlanBenefitNotes },Rights=_arrayRights,
				Cases=x => GetNoted(x).Select(y => new ReadCase(ToText(y),() => InsPlanEditData.GetBenefitNotesOfOther(y))) };
			yield return new ReadTrial("InsPlanEditData.GetReasonNotToChangeSubscriber") { Covers=new[] { "InsPlanEditData.GetReasonNotToChangeSubscriber" },Operations=new[] { ApiOperations.GetInsSubUse },
				Rights=_arrayRights,Cases=x => GetUsed(x).Select(y => new ReadCase("InsSubNum "+y,() => InsPlanEditData.GetReasonNotToChangeSubscriber(y))) };
			ApiOperation[] arrayOperations={ ApiRowTables.Get<DbPatient>().Get!,ApiRowTables.Get<DbPatient>().List! };
			yield return new ReadTrial("InsPlanEditData.GetFamilyOfSubscriber") { Covers=new[] { "InsPlanEditData.GetFamilyOfSubscriber" },Operations=new[] { ApiOperations.GetInsPlanEdit },Rights=_arrayRights,
				Cases=x => GetSubscribers(x).Select(y => new ReadCase("PatNum "+y,() => MakeFamily(x,InsPlanEditData.GetFamilyOfSubscriber(GetKeysOf(x,y),y)))
					{ Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" },OrderColumns={ [ReadResult.NAME]="IsGuarantor,Birthdate" } } }) };
			yield return new ReadTrial("InsPlanEditData.GetSubscriberName") { Covers=new[] { "InsPlanEditData.GetSubscriberName" },Operations=arrayOperations.Take(1).ToArray(),Rights=_arrayRightsPatient,
				Cases=x => GetSubscribers(x).Select(y => new ReadCase("PatNum "+y,() => InsPlanEditData.GetSubscriberName(y))) };
			yield return new ReadTrial("DciEligibilityValues.Read") { Covers=new[] { "DciEligibilityValues.Read" },Operations=arrayOperations.Skip(1).ToArray(),Rights=_arrayRightsPatient,
				Cases=x => GetCovered(x).Select(y => new ReadCase("PatNum "+y.patNum+", PatNumSubscriber "+y.patNumSubscriber,() => ShowEligibility(y.patNum,y.patNumSubscriber,isRouted:false),
					() => ShowEligibility(y.patNum,y.patNumSubscriber,isRouted:true))) };
			//From the lists in memory, compared as the database compares
			yield return new ReadTrial("Edit Insurance Plan, the carrier and the employer typed") { Covers=new[] { "Carriers.GetIdenticalNum","Carriers.GetCarrierDB","Employers.GetByName","Employers.GetAllByName" },
				Operations=new[] { ApiOperations.GetReferenceData },Cases=GetTyped };
		}

		#region What it is opened on
		private static string ToText(InsPlanEditKeys keys) {
			return "PlanNum "+keys.PlanNum+", InsSubNum "+keys.InsSubNum+", PatPlanNum "+keys.PatPlanNum;
		}

		private static InsPlanEditKeys MakeKeys(ReadData readData,long insSubNum,long patPlanNum) {
			return new InsPlanEditKeys(readData.GetNums("SELECT PlanNum FROM inssub WHERE InsSubNum="+insSubNum).Single(),insSubNum,patPlanNum);
		}

		///<summary>From a coverage: with the most benefits, benefits of its own, adjustments, others on the plan, a benefits request, a day of verification, and the first ones.</summary>
		private static List<InsPlanEditKeys> GetCoverages(ReadData readData) {
			List<long> listPatPlanNums=new List<long>();
			void Add(string join,string order,int count) => listPatPlanNums.AddRange(readData.GetNums("SELECT patplan.PatPlanNum"+FROM_COVERAGE+join+" GROUP BY patplan.PatPlanNum ORDER BY "+order+"patplan.PatPlanNum LIMIT "+count));
			Add("INNER JOIN benefit ON benefit.PlanNum=insplan.PlanNum","COUNT(*) DESC,",2);
			Add("INNER JOIN benefit ON benefit.PatPlanNum=patplan.PatPlanNum","COUNT(*) DESC,",2);
			Add("INNER JOIN claimproc ON claimproc.PatNum=patplan.PatNum AND claimproc.InsSubNum=inssub.InsSubNum AND claimproc.Status="+(int)ClaimProcStatus.Adjustment,"COUNT(*) DESC,",3);
			Add("INNER JOIN inssub other ON other.PlanNum=insplan.PlanNum","COUNT(*)>"+(SUBSCRIBERS_LISTED+1)+",COUNT(*) DESC,",2);
			Add("INNER JOIN etrans ON etrans.PlanNum=insplan.PlanNum AND etrans.Etype IN ("+(int)EtransType.BenefitInquiry270+","+(int)EtransType.Eligibility_CA+")","",2);
			Add("INNER JOIN insverify ON insverify.FKey=patplan.PatPlanNum AND insverify.VerifyType="+(int)VerifyTypes.PatientEnrollment,"",2);
			Add("","",3);
			return listPatPlanNums.Distinct().Select(x => MakeKeys(readData,readData.GetNums("SELECT InsSubNum FROM patplan WHERE PatPlanNum="+x).Single(),x)).ToList();
		}

		///<summary>From everywhere: a coverage, one with another plan picked from the list, a subscription that nobody is covered by, a plan from the list of plans, and a plan that is not there. Without the plans
		///whose names the window lists only with the database.</summary>
		private static List<InsPlanEditKeys> GetOpened(ReadData readData) {
			List<InsPlanEditKeys> listKeys=GetCoverages(readData);
			List<long> listPlanNums=new List<long>();
			void Add(string command) => listPlanNums.AddRange(readData.GetNums(command));
			Add("SELECT PlanNum FROM insplan WHERE PlanNum IN (SELECT PlanNum FROM benefit) ORDER BY PlanNum LIMIT 1");
			Add("SELECT insplan.PlanNum FROM insplan INNER JOIN substitutionlink ON substitutionlink.PlanNum=insplan.PlanNum GROUP BY insplan.PlanNum ORDER BY COUNT(*) DESC,insplan.PlanNum LIMIT 2");
			Add("SELECT insplan.PlanNum FROM insplan INNER JOIN insverify ON insverify.FKey=insplan.PlanNum AND insverify.VerifyType="+(int)VerifyTypes.InsuranceBenefit+" ORDER BY insplan.PlanNum LIMIT 1");
			Add("SELECT PlanNum FROM insplan WHERE IsHidden=1 ORDER BY PlanNum LIMIT 1");
			Add("SELECT PlanNum FROM insplan WHERE PlanNum NOT IN (SELECT PlanNum FROM inssub) ORDER BY PlanNum LIMIT 1");
			Add("SELECT MAX(PlanNum)+1000 FROM insplan");
			if(listKeys.Count>0) {
				listKeys.AddRange(readData.GetNums("SELECT PlanNum FROM insplan WHERE PlanNum!="+listKeys[0].PlanNum+" ORDER BY PlanNum LIMIT 1").Select(x => new InsPlanEditKeys(x,listKeys[0].InsSubNum,listKeys[0].PatPlanNum)));
			}
			listKeys.AddRange(readData.GetNums("SELECT inssub.InsSubNum"+FROM_SUB+"WHERE inssub.InsSubNum NOT IN (SELECT InsSubNum FROM patplan) ORDER BY inssub.InsSubNum LIMIT 2").Select(x => MakeKeys(readData,x,0)));
			listKeys.AddRange(listPlanNums.Distinct().Select(x => new InsPlanEditKeys(x,0,0)));
			return listKeys.FindAll(x => readData.GetNums("SELECT COUNT(*) FROM inssub WHERE PlanNum="+x.PlanNum+" AND InsSubNum!="+x.InsSubNum)[0]<=SUBSCRIBERS_LISTED);
		}

		///<summary>The plans that most are on, however many: from the list of plans, and from one of the subscriptions.</summary>
		private static IEnumerable<InsPlanEditKeys> GetShared(ReadData readData) {
			return readData.GetNums("SELECT inssub.PlanNum"+FROM_SUB+"GROUP BY inssub.PlanNum ORDER BY COUNT(*) DESC,inssub.PlanNum LIMIT 3")
				.SelectMany(x => new[] { new InsPlanEditKeys(x,0,0),new InsPlanEditKeys(x,readData.GetNums("SELECT MIN(InsSubNum) FROM inssub WHERE PlanNum="+x)[0],0) });
		}

		///<summary>Of the plans with one note, as the program takes any of several: from the list of plans, and from the subscription that has it. And one without a note.</summary>
		private static IEnumerable<InsPlanEditKeys> GetNoted(ReadData readData) {
			return readData.GetNums("SELECT inssub.PlanNum"+FROM_SUB+"WHERE inssub.BenefitNotes!='' GROUP BY inssub.PlanNum HAVING COUNT(*)=1 ORDER BY inssub.PlanNum LIMIT 3")
				.SelectMany(x => new[] { new InsPlanEditKeys(x,0,0),new InsPlanEditKeys(x,readData.GetNums("SELECT InsSubNum FROM inssub WHERE BenefitNotes!='' AND PlanNum="+x)[0],0) })
				.Concat(readData.GetNums("SELECT PlanNum FROM insplan WHERE PlanNum NOT IN (SELECT PlanNum FROM inssub WHERE BenefitNotes!='') ORDER BY PlanNum LIMIT 1").Select(x => new InsPlanEditKeys(x,0,0)));
		}

		///<summary>Named by a claim, as its second coverage too, by an electronic transaction, by a payment plan, and by nothing.</summary>
		private static IEnumerable<long> GetUsed(ReadData readData) {
			return new[] { "IN (SELECT InsSubNum FROM claim)","IN (SELECT InsSubNum2 FROM claim)","IN (SELECT InsSubNum FROM etrans)","IN (SELECT InsSubNum FROM payplan)",
					"NOT IN (SELECT InsSubNum FROM claim UNION SELECT InsSubNum2 FROM claim UNION SELECT InsSubNum FROM etrans UNION SELECT InsSubNum FROM payplan)" }
				.SelectMany(x => readData.GetNums("SELECT InsSubNum FROM inssub WHERE InsSubNum "+x+" ORDER BY InsSubNum LIMIT 2")).Distinct();
		}

		///<summary>With the largest families, and not the guarantor.</summary>
		private static IEnumerable<long> GetSubscribers(ReadData readData) {
			return readData.GetNums("SELECT patient.PatNum FROM inssub INNER JOIN insplan ON insplan.PlanNum=inssub.PlanNum INNER JOIN patient ON patient.PatNum=inssub.Subscriber INNER JOIN patient member ON member.Guarantor=patient.Guarantor "
					+"GROUP BY patient.PatNum ORDER BY COUNT(*) DESC,patient.PatNum LIMIT 3")
				.Concat(readData.GetNums("SELECT patient.PatNum FROM inssub INNER JOIN insplan ON insplan.PlanNum=inssub.PlanNum INNER JOIN patient ON patient.PatNum=inssub.Subscriber WHERE patient.Guarantor!=patient.PatNum ORDER BY patient.PatNum LIMIT 2")).Distinct();
		}

		///<summary>The subscriber, and one covered by somebody else's subscription. Both have a birth date: what the window does with one that is hidden is compared, not with one that is missing.</summary>
		private static IEnumerable<(long patNum,long patNumSubscriber)> GetCovered(ReadData readData) {
			return new[] { "=","!=" }.SelectMany(x => readData.GetNums("SELECT MIN(patplan.PatPlanNum)"+FROM_COVERAGE+"INNER JOIN patient ON patient.PatNum=patplan.PatNum INNER JOIN patient sub ON sub.PatNum=inssub.Subscriber "
					+"WHERE patient.Birthdate>'1880-01-01' AND sub.Birthdate>'1880-01-01' AND inssub.Subscriber"+x+"patplan.PatNum GROUP BY patplan.PatNum ORDER BY patplan.PatNum LIMIT 3"))
				.Select(x => (readData.GetNums("SELECT PatNum FROM patplan WHERE PatPlanNum="+x)[0],readData.GetNums("SELECT inssub.Subscriber"+FROM_COVERAGE+"WHERE patplan.PatPlanNum="+x)[0]));
		}

		///<summary>The carrier and the employer of the first few plans whose names are there once, also in capitals, and names that are not there.</summary>
		private static IEnumerable<ReadCase> GetTyped(ReadData readData) {
			foreach(long carrierNum in readData.GetNums("SELECT MIN(CarrierNum) FROM carrier WHERE CarrierName!='' GROUP BY CarrierName HAVING COUNT(*)=1 ORDER BY MIN(CarrierNum) LIMIT 5")) {
				Carrier carrier=Carriers.GetCarrier(carrierNum).Copy();
				yield return new ReadCase("CarrierNum "+carrierNum,() => Carriers.GetCarrierDB(carrierNum)?.CarrierName);
				yield return new ReadCase("the carrier typed, CarrierNum "+carrierNum,() => Carriers.GetIdenticalNum(carrier));
				Carrier carrierCapitals=carrier.Copy();
				carrierCapitals.CarrierName=carrier.CarrierName.ToUpperInvariant();
				yield return new ReadCase("the carrier typed in capitals, CarrierNum "+carrierNum,() => Carriers.GetIdenticalNum(carrierCapitals));
				Carrier carrierOther=carrier.Copy();
				carrierOther.Address2+=" Suite 000";
				yield return new ReadCase("the carrier at another address, CarrierNum "+carrierNum,() => Carriers.GetIdenticalNum(carrierOther));
			}
			foreach(long employerNum in readData.GetNums("SELECT MIN(EmployerNum) FROM employer WHERE EmpName!='' GROUP BY EmpName HAVING COUNT(*)=1 ORDER BY MIN(EmployerNum) LIMIT 5")) {
				string name=Employers.GetName(employerNum);
				yield return new ReadCase("the employer typed, EmployerNum "+employerNum,() => Employers.GetByName(name)?.EmployerNum);
				yield return new ReadCase("every employer of the name typed, EmployerNum "+employerNum,() => string.Join(",",Employers.GetAllByName(name).Select(x => x.EmployerNum).OrderBy(x => x)));
				yield return new ReadCase("the employer typed in capitals, EmployerNum "+employerNum,() => Employers.GetByName(name.ToUpperInvariant())?.EmployerNum);
				yield return new ReadCase("an employer that is not there, by EmployerNum "+employerNum,() => Employers.GetByName(name+" 000")?.EmployerNum);
			}
		}
		#endregion What it is opened on

		#region What it shows
		private static ReadRules GetRules() {
			return new ReadRules {
				Keys={ [TABLE+"Plan"]="PlanNum",[TABLE+"PlanOfCoverage"]="PlanNum",[TABLE+"InsSub"]="InsSubNum",[TABLE+"PatPlan"]="PatPlanNum",[TABLE+"Benefits"]="BenefitNum",[TABLE+"SubstitutionLinks"]="SubstitutionLinkNum",
					[TABLE+"Facts"]="Fact",[TABLE+"Adjustments"]="ClaimProcNum" },
				//The benefits are sorted in memory both ways, where many are alike; the program asks for no order of the codes and the adjustments.
				TablesWithoutOrder=new[] { TABLE+"Benefits",TABLE+"SubstitutionLinks",TABLE+"Adjustments" } };
		}

		private static DataSet Show(InsPlanEditData insPlanEditData) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Plan",new[] { insPlanEditData.Plan }));
			dataSet.Tables.Add(FamilyReads.MakeRows("InsSub",new[] { insPlanEditData.Sub }));
			dataSet.Tables.Add(FamilyReads.MakeRows("PatPlan",new[] { insPlanEditData.PatPlan }));
			//Not when a benefit was entered and changed, which the window does not show
			dataSet.Tables.Add(FamilyReads.MakeRows("Benefits",insPlanEditData.Benefits,nameof(DbBenefit.BenefitNum),nameof(DbBenefit.PlanNum),nameof(DbBenefit.PatPlanNum),nameof(DbBenefit.CovCatNum),nameof(DbBenefit.BenefitType),
				nameof(DbBenefit.Percent),nameof(DbBenefit.MonetaryAmt),nameof(DbBenefit.TimePeriod),nameof(DbBenefit.QuantityQualifier),nameof(DbBenefit.Quantity),nameof(DbBenefit.CodeNum),nameof(DbBenefit.CoverageLevel),
				nameof(DbBenefit.CodeGroupNum),nameof(DbBenefit.TreatArea),nameof(DbBenefit.ToothRange)));
			dataSet.Tables.Add(FamilyReads.MakeRows("SubstitutionLinks",insPlanEditData.GetSubstitutionLinks(insPlanEditData.Keys.PlanNum)));
			dataSet.Tables.Add(MakeAdjustments(insPlanEditData.Adjustments));
			DataTable tableFacts=new DataTable("Facts") { Columns={ "Fact","Value" } };
			void AddFact(string fact,object? value) => tableFacts.Rows.Add(fact,ReadResult.ToText(value));
			AddFact("subscriber",insPlanEditData.SubscriberName);
			AddFact("patient",insPlanEditData.PatientName);
			AddFact("other subscriptions",insPlanEditData.OtherSubscriptionCount);
			AddFact("other subscribers",string.Join("; ",insPlanEditData.OtherSubscribers));
			AddFact("more subscribers than listed",insPlanEditData.HasMoreSubscribers);
			AddFact("last benefits request",insPlanEditData.DateLastBenefitRequest.Date);
			AddFact("benefits verified",insPlanEditData.DateBenefitsVerified);
			AddFact("eligibility verified",insPlanEditData.DateEligibilityVerified);
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}

		///<summary>The answers to the window's checks before a save.</summary>
		private static DataSet ShowNow(InsPlanEditData insPlanEditData) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Plan",new[] { insPlanEditData.GetPlanNow(insPlanEditData.Keys.PlanNum) }));
			dataSet.Tables.Add(FamilyReads.MakeRows("PatPlan",new[] { insPlanEditData.PatPlan }));
			dataSet.Tables.Add(FamilyReads.MakeRows("PlanOfCoverage",new[] { insPlanEditData.Keys.PatPlanNum==0 ? null : insPlanEditData.GetPlanOfCoverage() }));
			DataTable tableFacts=new DataTable("Facts") { Columns={ "Fact","Value" } };
			tableFacts.Rows.Add("the subscription's plan is gone",ReadResult.ToText(insPlanEditData.Keys.InsSubNum!=0 && insPlanEditData.IsPlanOfSubscriptionGone(insPlanEditData.Keys.PlanNum)));
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}

		private static DataTable MakeAdjustments(IEnumerable<DbClaimProc> enumerableClaimProcs) {
			return FamilyReads.MakeRows("Adjustments",enumerableClaimProcs,nameof(DbClaimProc.ClaimProcNum),nameof(DbClaimProc.PatNum),nameof(DbClaimProc.InsSubNum),nameof(DbClaimProc.PlanNum),nameof(DbClaimProc.Status),
				nameof(DbClaimProc.ProcDate),nameof(DbClaimProc.InsPayAmt),nameof(DbClaimProc.DedApplied));
		}

		private static InsPlanEditKeys GetKeysOf(ReadData readData,long subscriber) {
			return MakeKeys(readData,readData.GetNums("SELECT MIN(inssub.InsSubNum)"+FROM_SUB+"WHERE inssub.Subscriber="+subscriber)[0],0);
		}

		///<summary>As the list to choose from has them. What they are ordered by is not in the API's answer: it is looked up here for both.</summary>
		private static DataTable MakeFamily(ReadData readData,Family family) {
			DataTable table=new DataTable("Family") { Columns={ "PatNum","IsGuarantor","Birthdate","Name","PatStatus" } };
			foreach(DbPatient patient in family.ListPats??Array.Empty<DbPatient>()) {
				long GetNum(string column) => readData.GetNums("SELECT "+column+" FROM patient WHERE PatNum="+patient.PatNum)[0];
				table.Rows.Add(patient.PatNum.ToString(CultureInfo.InvariantCulture),ReadResult.ToText(GetNum("Guarantor")==patient.PatNum),ReadResult.ToText(GetNum("TO_DAYS(Birthdate)")),patient.GetNameFL(),
					patient.PatStatus.ToString());
			}
			return table;
		}

		///<summary>Without the right to a birth date the API's rows are without it, and the request is refused.</summary>
		private static object ShowEligibility(long patNum,long patNumSubscriber,bool isRouted) {
			if(!isRouted) {
				return Patients.IsBirthdateHidden() ? NOT_SHOWN : (object)DciEligibilityValues.Read(patNum,patNumSubscriber);
			}
			try {
				return DciEligibilityValues.Read(patNum,patNumSubscriber);
			}
			catch(ODException) {
				return NOT_SHOWN;
			}
		}
		#endregion What it shows
	}
}
