// READS-INS, piece 1 (docs/port-notes/READS-INS.md): the insurance plans that somebody can choose from for a patient, for Select Insurance Plan and the windows that open it.
// One call to the OpenPMS API (getInsPlansToChoose), or the same rows from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>A subscription that somebody of the family is the subscriber of or is covered by, with what the windows take from it and its plan. Immutable.</summary>
	public sealed class InsPlanChoice {
		public long InsSubNum { get; private set; }
		public long PlanNum { get; private set; }
		public string SubscriberName { get; private set; }="";
		///<summary>First name first, as a payment plan's text has it.</summary>
		public string SubscriberNameFL { get; private set; }="";
		///<summary>"" when the plan or its carrier is gone.</summary>
		public string CarrierName { get; private set; }="";
		///<summary>0001-01-01 for none, as DateTerm.</summary>
		public DateTime DateEffective { get; private set; }
		public DateTime DateTerm { get; private set; }
		///<summary>The patient has this coverage now.</summary>
		public bool IsOfPatient { get; private set; }
		///<summary>Of the patient's coverage: 1 primary, 2 secondary. 0 when the patient does not have it.</summary>
		public int Ordinal { get; private set; }
		///<summary>How many coverages use the subscription, of anybody.</summary>
		public int PatPlanCount { get; private set; }
		///<summary>The plan's own, 0 for none.</summary>
		public long ClaimFormNum { get; private set; }
		public bool IsMedical { get; private set; }
		///<summary>The subscription names a plan that is not there: it is shown, and cannot be chosen.</summary>
		public bool IsPlanGone { get; private set; }

		private InsPlanChoice() {
		}

		internal static InsPlanChoice From(InsPlanToChoose insPlanToChoose,int ordinal) {
			PatientNames? patientNames=insPlanToChoose.SubscriberName;
			return new InsPlanChoice {
				InsSubNum=insPlanToChoose.InsSubNum,PlanNum=insPlanToChoose.PlanNum,CarrierName=insPlanToChoose.CarrierName,
				SubscriberName=patientNames==null ? "" : Patients.GetNameLF(patientNames.LName,patientNames.FName,patientNames.Preferred,patientNames.MiddleI),
				SubscriberNameFL=patientNames==null ? "" : Patients.GetNameFL(patientNames.LName,patientNames.FName,patientNames.Preferred,patientNames.MiddleI),
				DateEffective=ToDate(insPlanToChoose.DateEffective),DateTerm=ToDate(insPlanToChoose.DateTerm),IsOfPatient=insPlanToChoose.IsOfPatient,
				PatPlanCount=insPlanToChoose.PatPlanCount,ClaimFormNum=insPlanToChoose.ClaimFormNum??0,IsMedical=insPlanToChoose.IsMedical,IsPlanGone=insPlanToChoose.IsPlanGone,Ordinal=ordinal,
			};
		}

		internal static InsPlanChoice From(InsSub insSub,InsPlan? insPlan,string subscriberName,string subscriberNameFL,PatPlan? patPlan,int patPlanCount) {
			return new InsPlanChoice {
				InsSubNum=insSub.InsSubNum,PlanNum=insSub.PlanNum,CarrierName=insPlan==null ? "" : Carriers.GetName(insPlan.CarrierNum),SubscriberName=subscriberName,SubscriberNameFL=subscriberNameFL,
				DateEffective=insSub.DateEffective,DateTerm=insSub.DateTerm,IsOfPatient=patPlan!=null,Ordinal=patPlan?.Ordinal??0,PatPlanCount=patPlanCount,ClaimFormNum=insPlan?.ClaimFormNum??0,
				IsMedical=insPlan?.IsMedical??false,IsPlanGone=insPlan==null,
			};
		}

		private static DateTime ToDate(DateOnly? date) {
			return date==null ? DateTime.MinValue : date.Value.ToDateTime(TimeOnly.MinValue);
		}
	}

	///<summary>What Select Insurance Plan shows for a patient. Immutable.</summary>
	public sealed class InsPlanChoices {
		///<summary>By DateEffective, then InsSubNum.</summary>
		public IReadOnlyList<InsPlanChoice> Items { get; }
		///<summary>That of the patient's coverage when there is exactly one, which needs no asking. Null otherwise, and when its subscription or plan is gone.</summary>
		public InsPlanChoice? Only { get; }
		///<summary>The patient's relationship to the subscriber of Only.</summary>
		public Relat RelatOfOnly { get; }

		private InsPlanChoices(IReadOnlyList<InsPlanChoice> items,IReadOnlyList<(long insSubNum,Relat relat)> listCoverages) {
			Items=items;
			if(listCoverages.Count!=1) {
				return;
			}
			Only=items.FirstOrDefault(x => x.InsSubNum==listCoverages[0].insSubNum && !x.IsPlanGone);
			RelatOfOnly=Only==null ? Relat.Self : listCoverages[0].relat;
		}

		///<summary>Whether this build reads them through the API, answered without the API.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsReadRoutedOverride!=null ? ApiRouting.FuncIsReadRoutedOverride(ApiArea.InsuranceSetup) : ApiRouting.AreasReadInThisBuild.Contains(ApiArea.InsuranceSetup);
		}

		///<summary>Throws ApiException when they are read through the API and it gives no answer.</summary>
		public static InsPlanChoices Read(long patNum) {
			Meth.NoCheckMiddleTierRole();
			if(ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				ApiOperation apiOperation=ApiOperations.GetInsPlansToChoose;
				return From(SetupListCalls.Send<InsPlansToChoose>(new ApiCall(apiOperation) { PathValues=SetupListCalls.Path("PatNum",patNum) }).Value!);
			}
			Family family=Patients.GetFamily(patNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			Dictionary<long,InsPlan> dictInsPlans=InsPlans.RefreshForSubList(listInsSubs).ToDictionary(x => x.PlanNum);
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
			Dictionary<long,int> dictCounts=PatPlans.GetCountsBySubNum(listInsSubs.Select(x => x.InsSubNum).ToList());
			return new InsPlanChoices(listInsSubs.Select(x => InsPlanChoice.From(x,dictInsPlans.TryGetValue(x.PlanNum,out InsPlan? insPlan) ? insPlan : null,family.GetNameInFamLF(x.Subscriber),family.GetNameInFamFL(x.Subscriber),
				listPatPlans.Find(y => y.InsSubNum==x.InsSubNum),dictCounts.TryGetValue(x.InsSubNum,out int count) ? count : 0)).ToList(),
				listPatPlans.Select(x => (x.InsSubNum,x.Relationship)).ToList());
		}

		///<summary>As Read, for Plans for Family: a subscription whose plan is gone is repaired first, as whenever they are read. One that could not be repaired is still there.</summary>
		public static InsPlanChoices ReadRepaired(long patNum) {
			Meth.NoCheckMiddleTierRole();
			InsPlanChoices insPlanChoices=Read(patNum);
			List<long> listInsSubNumsGone=insPlanChoices.Items.Where(x => x.IsPlanGone).Select(x => x.InsSubNum).ToList();
			if(listInsSubNumsGone.Count==0) {
				return insPlanChoices;
			}
			SubscriberPlans.Repair(listInsSubNumsGone);
			return Read(patNum);
		}

		///<summary>Throws ApiException (invalid_answer) for an answer that cannot be used.</summary>
		private static InsPlanChoices From(InsPlansToChoose insPlansToChoose) {
			List<(long,Relat)> listCoverages=new List<(long,Relat)>();
			foreach(InsPlansToChoosePatPlansItem patPlan in insPlansToChoose.PatPlans) {
				if(!Enum.TryParse(patPlan.Relationship,out Relat relat) || !Enum.IsDefined(typeof(Relat),relat)) {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetInsPlansToChoose.OperationId,"Relationship");
				}
				listCoverages.Add((patPlan.InsSubNum,relat));
			}
			return new InsPlanChoices(insPlansToChoose.InsSubs.Select(x => InsPlanChoice.From(x,insPlansToChoose.PatPlans.Find(y => y.InsSubNum==x.InsSubNum)?.Ordinal??0)).ToList(),listCoverages);
		}
	}
}
