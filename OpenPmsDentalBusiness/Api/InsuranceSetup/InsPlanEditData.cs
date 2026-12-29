// READS-INS, piece 2 (docs/port-notes/READS-INS.md): everything that Edit Insurance Plan shows of a plan, a subscription and a coverage: one call to the OpenPMS API (getInsPlanEdit), or the same from the
// database by the questions the window has always asked. And what the window asks at a click: who else is on the plan, another subscriber's note, what stops another subscriber, the subscriber's family.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

	///<summary>What the window is opened on: a plan, and the subscription and the coverage it is opened from, 0 for none. The plan can be one picked from the list, that the subscription is not on yet.</summary>
	public readonly struct InsPlanEditKeys {
		public long PlanNum { get; }
		public long InsSubNum { get; }
		public long PatPlanNum { get; }

		public InsPlanEditKeys(long planNum,long insSubNum,long patPlanNum) {
			PlanNum=planNum;
			InsSubNum=insSubNum;
			PatPlanNum=patPlanNum;
		}

		///<summary>The query of getInsPlanEdit, and the fields of saveInsPlanEdit. A subscription is named only without a coverage, whose subscription it is otherwise.</summary>
		internal List<KeyValuePair<string,string>> ToQuery() {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(PatPlanNum!=0) {
				listQuery.Add(new KeyValuePair<string,string>(nameof(PatPlan.PatPlanNum),InsuranceCalls.ToText(PatPlanNum)));
			}
			else if(InsSubNum!=0) {
				listQuery.Add(new KeyValuePair<string,string>(nameof(InsSub.InsSubNum),InsuranceCalls.ToText(InsSubNum)));
			}
			return listQuery;
		}
	}

	///<summary>As of one moment. The rows are the window's own to change; the lists here stay as they were read.</summary>
	public sealed class InsPlanEditData {
		///<summary>The names of the other subscribers that the window lists; with more it has a button for them.</summary>
		private const int SUBSCRIBERS_LISTED_DB=10000;

		public InsPlanEditKeys Keys { get; private set; }
		///<summary>Null when it is gone, as Sub and PatPlan, which are also null when the window was opened without one.</summary>
		public InsPlan? Plan { get; private set; }
		public InsSub? Sub { get; private set; }
		public PatPlan? PatPlan { get; private set; }
		///<summary>The plan's, and the patient's own.</summary>
		public IReadOnlyList<Benefit> Benefits { get; private set; }=Array.Empty<Benefit>();
		///<summary>"" without a subscription.</summary>
		public string SubscriberName { get; private set; }="";
		///<summary>The covered patient's.</summary>
		public string PatientName { get; private set; }="";
		///<summary>The adjustments to the patient's benefits. Through the API a row has its keys, day and two amounts, and nothing else.</summary>
		public IReadOnlyList<ClaimProc> Adjustments { get; private set; }=Array.Empty<ClaimProc>();
		///<summary>The plan's subscriptions besides the window's.</summary>
		public int OtherSubscriptionCount { get; private set; }
		public IReadOnlyList<string> OtherSubscribers { get; private set; }=Array.Empty<string>();
		///<summary>OtherSubscribers are not all: the window has a button for them instead.</summary>
		public bool HasMoreSubscribers { get; private set; }
		///<summary>0001-01-01 for never, as the next two.</summary>
		public DateTime DateLastBenefitRequest { get; private set; }
		public DateTime DateBenefitsVerified { get; private set; }
		public DateTime DateEligibilityVerified { get; private set; }

		///<summary>Through the API only: the plan's, from the same answer (GetSubstitutionLinks).</summary>
		private List<SubstitutionLink> _listSubstitutionLinks=new List<SubstitutionLink>();
		///<summary>Through the API only: the family of the subscriber who is stored, in the order in which they are chosen from (GetFamilyOfSubscriber).</summary>
		private List<Patient> _listPatientsFamily=new List<Patient>();
		///<summary>ReadNow through the API only: the plan that the coverage is on.</summary>
		private InsPlan? _insPlanOfCoverage;

		private InsPlanEditData() {
		}

		#region Read
		///<summary>Whether this build reads them through the API, answered without the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.InsuranceSetup);
		}

		///<summary>Throws ApiException when they are read through the API and it gives no answer. A plan or a coverage that is gone is no exception: it is null.</summary>
		public static InsPlanEditData Read(InsPlanEditKeys insPlanEditKeys) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return ReadFromDb(insPlanEditKeys);
			}
			JsonObject jsonObject;
			try {
				jsonObject=SetupListCalls.Send<JsonObject>(MakeCall(insPlanEditKeys)).Value!;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return new InsPlanEditData { Keys=insPlanEditKeys };
			}
			return FromAnswer(insPlanEditKeys,jsonObject);
		}

		internal static ApiCall MakeCall(InsPlanEditKeys insPlanEditKeys) {
			return new ApiCall(ApiOperations.GetInsPlanEdit) { PathValues=SetupListCalls.Path(nameof(InsPlan.PlanNum),insPlanEditKeys.PlanNum),Query=insPlanEditKeys.ToQuery() };
		}

		private static InsPlanEditData ReadFromDb(InsPlanEditKeys insPlanEditKeys) {
			long planNum=insPlanEditKeys.PlanNum;
			InsPlanEditData insPlanEditData=new InsPlanEditData { Keys=insPlanEditKeys };
			insPlanEditData.Plan=InsPlans.GetPlan(planNum,null);
			insPlanEditData.PatPlan=insPlanEditKeys.PatPlanNum==0 ? null : PatPlans.GetByPatPlanNum(insPlanEditKeys.PatPlanNum);
			insPlanEditData.Sub=insPlanEditKeys.InsSubNum==0 ? null : InsSubs.GetOne(insPlanEditKeys.InsSubNum);
			insPlanEditData.Benefits=OpenPmsDentalBusiness.Benefits.GetForPlanOrPatPlan(planNum,insPlanEditKeys.PatPlanNum);
			if(insPlanEditData.Sub!=null) {
				insPlanEditData.SubscriberName=Patients.GetLim(insPlanEditData.Sub.Subscriber).GetNameLF();
			}
			if(insPlanEditData.PatPlan!=null) {
				insPlanEditData.PatientName=Patients.GetNameLF(insPlanEditData.PatPlan.PatNum);
				insPlanEditData.Adjustments=GetAdjustmentsFromDb(insPlanEditData.PatPlan.PatNum,insPlanEditKeys.InsSubNum);
				insPlanEditData.DateEligibilityVerified=GetDate(InsVerifies.GetOneByFKey(insPlanEditKeys.PatPlanNum,VerifyTypes.PatientEnrollment));
			}
			insPlanEditData.OtherSubscriptionCount=InsSubs.GetSubscriberCountForPlan(planNum,insPlanEditKeys.InsSubNum);
			insPlanEditData.HasMoreSubscribers=insPlanEditData.OtherSubscriptionCount>SUBSCRIBERS_LISTED_DB;
			if(!insPlanEditData.HasMoreSubscribers) {
				insPlanEditData.OtherSubscribers=InsSubs.GetSubscribersForPlan(planNum,insPlanEditKeys.InsSubNum);
			}
			insPlanEditData.DateLastBenefitRequest=Etranss.GetLastDate270(planNum);
			insPlanEditData.DateBenefitsVerified=GetDate(InsVerifies.GetOneByFKey(planNum,VerifyTypes.InsuranceBenefit));
			return insPlanEditData;
		}

		private static List<ClaimProc> GetAdjustmentsFromDb(long patNum,long insSubNum) {
			return ClaimProcs.Refresh(patNum).FindAll(x => x.InsSubNum==insSubNum && x.Status==ClaimProcStatus.Adjustment);
		}

		private static DateTime GetDate(InsVerify? insVerify) {
			return insVerify==null ? DateTime.MinValue : insVerify.DateLastVerified.Date;
		}
		#endregion Read

		#region The API's answer
		private static InsPlanEditData FromAnswer(InsPlanEditKeys insPlanEditKeys,JsonObject jsonObject) {
			InsPlanEdit insPlanEdit;
			try {
				insPlanEdit=jsonObject.Deserialize<InsPlanEdit>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetInsPlanEdit.OperationId,"a part");
			}
			InsPlanEditData insPlanEditData=new InsPlanEditData { Keys=insPlanEditKeys };
			insPlanEditData.Plan=ToRow<InsPlan>(jsonObject["Plan"]);
			insPlanEditData.Sub=ToRow<InsSub>(jsonObject["InsSub"]);
			insPlanEditData.PatPlan=ToRow<PatPlan>(jsonObject["PatPlan"]);
			insPlanEditData.Benefits=ToBenefits(jsonObject["Benefits"],insPlanEditKeys.PlanNum,insPlanEditKeys.PatPlanNum);
			insPlanEditData._listSubstitutionLinks=ToObjects(jsonObject["SubstitutionLinks"]).Select(x => ToRow(x,new SubstitutionLink { PlanNum=insPlanEditKeys.PlanNum })).ToList();
			insPlanEditData.SubscriberName=ToName(insPlanEdit.Subscriber);
			insPlanEditData._listPatientsFamily=insPlanEdit.SubscriberFamily.Select(ToPatient).ToList();
			insPlanEditData.PatientName=ToName(insPlanEdit.Patient);
			insPlanEditData.Adjustments=ToObjects(jsonObject["Adjustments"]).Select(x => ToAdjustment(x,insPlanEditData.PatPlan,insPlanEditData.Sub)).ToList();
			insPlanEditData.OtherSubscriptionCount=insPlanEdit.OtherSubscriptionCount;
			insPlanEditData.OtherSubscribers=insPlanEdit.OtherSubscribers.Items.Select(x => ToName(x.LName,x.FName)).ToList();
			insPlanEditData.HasMoreSubscribers=insPlanEdit.OtherSubscribers.HasMore;
			insPlanEditData.DateLastBenefitRequest=ToDate(insPlanEdit.DateLastBenefitRequest);
			insPlanEditData.DateBenefitsVerified=ToDate(insPlanEdit.DateBenefitsVerified);
			insPlanEditData.DateEligibilityVerified=ToDate(insPlanEdit.DateEligibilityVerified);
			return insPlanEditData;
		}

		///<summary>As the program sorts them (Benefits.GetForPlanOrPatPlan). The answer says whether one is the patient's own, not whose the others are, and has null for "no percentage" and "no amount".</summary>
		internal static List<Benefit> ToBenefits(JsonNode? jsonNode,long planNum,long patPlanNum) {
			List<Benefit> listBenefits=ToObjects(jsonNode).Select(x => {
				bool isPatientOwn=x["IsPatientOwn"]?.GetValue<bool>()==true;
				Benefit benefit=new Benefit { PlanNum=isPatientOwn ? 0 : planNum,PatPlanNum=isPatientOwn ? patPlanNum : 0,ToothRange="" };
				JsonObject jsonObject=(JsonObject)x.DeepClone();
				if(jsonObject[nameof(Benefit.Percent)]==null) {
					jsonObject[nameof(Benefit.Percent)]=-1;
				}
				if(jsonObject[nameof(Benefit.MonetaryAmt)]==null) {
					jsonObject[nameof(Benefit.MonetaryAmt)]=-1;
				}
				benefit=ToRow(jsonObject,benefit);
				benefit.YearlyMaximum=ApiRowValues.ToYearlyMaximum(x);//not a column of the table
				return benefit;
			}).ToList();
			listBenefits.Sort();
			return listBenefits;
		}

		///<summary>The number, the name and the status, and nothing else.</summary>
		private static Patient ToPatient(InsPlanEditFamilyMember insPlanEditFamilyMember) {
			if(!Enum.TryParse(insPlanEditFamilyMember.PatStatus,out PatientStatus patientStatus) || patientStatus.ToString()!=insPlanEditFamilyMember.PatStatus) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetInsPlanEdit.OperationId,"a patient's status");
			}
			Patient patient=new Patient { PatNum=insPlanEditFamilyMember.PatNum,LName=insPlanEditFamilyMember.LName,FName=insPlanEditFamilyMember.FName,MiddleI=insPlanEditFamilyMember.MiddleI,
				Preferred=insPlanEditFamilyMember.Preferred,PatStatus=patientStatus };
			string[] arrayKnown={ nameof(Patient.PatNum),nameof(Patient.LName),nameof(Patient.FName),nameof(Patient.MiddleI),nameof(Patient.Preferred),nameof(Patient.PatStatus) };
			patient.SetColumnsNotKnown(ApiRowTable.GetDbFields(typeof(Patient)).Select(x => x.Name).Where(x => !arrayKnown.Contains(x)).ToArray());
			return patient;
		}

		private static ClaimProc ToAdjustment(JsonObject jsonObject,PatPlan? patPlan,InsSub? insSub) {
			ClaimProc claimProc=ToRow(jsonObject,new ClaimProc { PatNum=patPlan?.PatNum??0,InsSubNum=insSub?.InsSubNum??0,Status=ClaimProcStatus.Adjustment });
			string[] arrayKnown={ nameof(ClaimProc.ClaimProcNum),nameof(ClaimProc.PatNum),nameof(ClaimProc.PlanNum),nameof(ClaimProc.InsSubNum),nameof(ClaimProc.Status),nameof(ClaimProc.ProcDate),
				nameof(ClaimProc.InsPayAmt),nameof(ClaimProc.DedApplied) };
			claimProc.SetColumnsNotKnown(ApiRowTable.GetDbFields(typeof(ClaimProc)).Select(x => x.Name).Where(x => !arrayKnown.Contains(x)).ToArray());
			return claimProc;
		}

		///<summary>A whole row, or null for none.</summary>
		private static T? ToRow<T>(JsonNode? jsonNode) where T:TableBase {
			return jsonNode==null ? null : (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),AsObject(jsonNode),ApiOperations.GetInsPlanEdit.OperationId);
		}

		///<summary>A part of a row: what the answer does not have of it is as in rowElse.</summary>
		private static T ToRow<T>(JsonObject jsonObject,T rowElse) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			JsonObject jsonObjectWhole=ApiRowValues.ToJson(apiRowTable,rowElse);
			foreach(string name in apiRowTable.Fields.Select(x => x.Column.Name).Where(jsonObject.ContainsKey)) {
				jsonObjectWhole[name]=jsonObject[name]?.DeepClone();
			}
			//As from the network: a row is read from JSON values, not from C# ones.
			return (T)ApiRowValues.FromRead(apiRowTable,JsonNode.Parse(jsonObjectWhole.ToJsonString())!.AsObject(),ApiOperations.GetInsPlanEdit.OperationId);
		}

		private static IEnumerable<JsonObject> ToObjects(JsonNode? jsonNode) {
			return (jsonNode as JsonArray??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetInsPlanEdit.OperationId,"a list")).Select(AsObject);
		}

		private static JsonObject AsObject(JsonNode? jsonNode) {
			return jsonNode as JsonObject??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetInsPlanEdit.OperationId,"a row");
		}

		private static string ToName(PatientNames? patientNames) {
			return patientNames==null ? "" : Patients.GetNameLF(patientNames.LName,patientNames.FName,patientNames.Preferred,patientNames.MiddleI);
		}

		///<summary>As InsSubs.GetSubscribersForPlan writes it: "" for a subscriber who is gone.</summary>
		private static string ToName(string lName,string fName) {
			return lName=="" && fName=="" ? "" : lName+", "+fName;
		}

		private static DateTime ToDate(DateOnly? date) {
			return date==null ? DateTime.MinValue : date.Value.ToDateTime(TimeOnly.MinValue);
		}
		#endregion The API's answer

		#region How it is now
		///<summary>The plan, the subscription and the coverage as they are now, for the checks before a save, and nothing else that the window shows. From the database each of the questions below reads
		///again; through the API they are answered as of this reading, and saveInsPlanEdit refuses what changed since. Throws ApiException.</summary>
		public static InsPlanEditData ReadNow(InsPlanEditKeys insPlanEditKeys) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return new InsPlanEditData { Keys=insPlanEditKeys,Plan=InsPlans.GetPlan(insPlanEditKeys.PlanNum,null),
					PatPlan=insPlanEditKeys.PatPlanNum==0 ? null : PatPlans.GetByPatPlanNum(insPlanEditKeys.PatPlanNum) };
			}
			InsPlanEditData insPlanEditData=Read(insPlanEditKeys);
			insPlanEditData._insPlanOfCoverage=insPlanEditData.Plan;
			if(insPlanEditData.Sub!=null && insPlanEditData.Sub.PlanNum!=insPlanEditKeys.PlanNum) {//a plan picked, that the subscription is not on yet
				insPlanEditData._insPlanOfCoverage=Read(new InsPlanEditKeys(insPlanEditData.Sub.PlanNum,0,0)).Plan;//by the window's own question, for whoever may open the window
			}
			return insPlanEditData;
		}

		///<summary>The plan that the coverage is on. Null when the coverage, its subscription or the plan is gone.</summary>
		public InsPlan? GetPlanOfCoverage() {
			Meth.NoCheckMiddleTierRole();
			if(IsOn()) {
				return PatPlan==null || Sub==null ? null : _insPlanOfCoverage;
			}
			PatPlan? patPlan=PatPlans.GetByPatPlanNum(Keys.PatPlanNum);
			InsSub? insSub=patPlan==null ? null : InsSubs.GetOne(patPlan.InsSubNum);
			return insSub==null ? null : InsPlans.GetPlan(insSub.PlanNum,null);
		}

		///<summary>The plan shown, or the one the coverage is on. Null when it is gone.</summary>
		public InsPlan? GetPlanNow(long planNum) {
			Meth.NoCheckMiddleTierRole();
			if(!IsOn()) {
				return InsPlans.GetPlan(planNum,null);
			}
			return planNum==Plan?.PlanNum ? Plan : planNum==_insPlanOfCoverage?.PlanNum ? _insPlanOfCoverage : null;
		}

		///<summary>Whether planNum, the plan that the window has the subscription on, was merged into another. Through the API a subscription moved to another plan is not looked at here: the save is refused
		///for it, as changed elsewhere.</summary>
		public bool IsPlanOfSubscriptionGone(long planNum) {
			Meth.NoCheckMiddleTierRole();
			return IsOn() ? Sub==null : InsPlans.GetPlan(planNum,null)==null;
		}
		#endregion How it is now

		#region At a click
		///<summary>The substitution codes of the plan shown. From the database as they are now.</summary>
		public List<SubstitutionLink> GetSubstitutionLinks(long planNum) {
			Meth.NoCheckMiddleTierRole();
			return IsOn() ? _listSubstitutionLinks.Select(SetupListRefusal.CopyOf).ToList() : SubstitutionLinks.GetAllForPlans(planNum);
		}

		public static IReadOnlyList<ClaimProc> GetAdjustments(InsPlanEditKeys insPlanEditKeys) {
			Meth.NoCheckMiddleTierRole();
			if(ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return Read(insPlanEditKeys).Adjustments;
			}
			PatPlan? patPlan=PatPlans.GetByPatPlanNum(insPlanEditKeys.PatPlanNum);
			return patPlan==null ? new List<ClaimProc>() : GetAdjustmentsFromDb(patPlan.PatNum,insPlanEditKeys.InsSubNum);
		}

		public static DateTime GetDateLastBenefitRequest(InsPlanEditKeys insPlanEditKeys) {
			Meth.NoCheckMiddleTierRole();
			return ApiRouting.IsReadRouted(ApiArea.InsuranceSetup) ? Read(insPlanEditKeys).DateLastBenefitRequest : Etranss.GetLastDate270(insPlanEditKeys.PlanNum);
		}

		///<summary>The other subscriptions on the plan as of now.</summary>
		public static int CountOtherSubscriptions(InsPlanEditKeys insPlanEditKeys) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return InsSubs.GetSubscriberCountForPlan(insPlanEditKeys.PlanNum,insPlanEditKeys.InsSubNum);
			}
			return ReadSubscribers(insPlanEditKeys,0,0).Count;
		}

		///<summary>All the plan's other subscribers.</summary>
		public static List<string> GetOtherSubscribers(InsPlanEditKeys insPlanEditKeys) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return InsSubs.GetSubscribersForPlan(insPlanEditKeys.PlanNum,insPlanEditKeys.InsSubNum);
			}
			List<string> listNames=new List<string>();
			InsPlanSubscriberPage insPlanSubscriberPage;
			do {
				insPlanSubscriberPage=ReadSubscribers(insPlanEditKeys,listNames.Count,1000);
				listNames.AddRange(insPlanSubscriberPage.Items.Select(x => ToName(x.LName,x.FName)));
			} while(insPlanSubscriberPage.HasMore && insPlanSubscriberPage.Items.Count>0);
			return listNames;
		}

		private static InsPlanSubscriberPage ReadSubscribers(InsPlanEditKeys insPlanEditKeys,int offset,int limit) {
			List<KeyValuePair<string,string>> listQuery=GetExcept(insPlanEditKeys);
			if(offset>0) {
				listQuery.Add(new KeyValuePair<string,string>("Offset",InsuranceCalls.ToText(offset)));
			}
			listQuery.Add(new KeyValuePair<string,string>("Limit",InsuranceCalls.ToText(limit)));
			return SetupListCalls.Send<InsPlanSubscriberPage>(new ApiCall(ApiOperations.ListInsPlanSubscribers) { PathValues=SetupListCalls.Path(nameof(InsPlan.PlanNum),insPlanEditKeys.PlanNum),
				Query=listQuery }).Value!;
		}

		private static List<KeyValuePair<string,string>> GetExcept(InsPlanEditKeys insPlanEditKeys) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(insPlanEditKeys.InsSubNum!=0) {
				listQuery.Add(new KeyValuePair<string,string>("ExceptInsSubNum",InsuranceCalls.ToText(insPlanEditKeys.InsSubNum)));
			}
			return listQuery;
		}

		///<summary>The benefit note of another subscription on the plan, "" for none.</summary>
		public static string GetBenefitNotesOfOther(InsPlanEditKeys insPlanEditKeys) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return InsSubs.GetBenefitNotes(insPlanEditKeys.PlanNum,insPlanEditKeys.InsSubNum);
			}
			return SetupListCalls.Send<InsPlanBenefitNotes>(new ApiCall(ApiOperations.GetInsPlanBenefitNotes) { PathValues=SetupListCalls.Path(nameof(InsPlan.PlanNum),insPlanEditKeys.PlanNum),
				Query=GetExcept(insPlanEditKeys) }).Value!.BenefitNotes;
		}

		///<summary>Why the subscription should not get another subscriber (a claim, an electronic transaction or a payment plan names it), "" when nothing stops it.</summary>
		public static string GetReasonNotToChangeSubscriber(long insSubNum) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				try {
					InsSubs.ValidateNoKeys(insSubNum,false);
				}
				catch(ApplicationException ex) {
					return ex.Message;
				}
				return "";
			}
			InsSubUse insSubUse=SetupListCalls.Send<InsSubUse>(new ApiCall(ApiOperations.GetInsSubUse) { PathValues=SetupListCalls.Path(nameof(InsSub.InsSubNum),insSubNum) }).Value!;
			if(!insSubUse.StopsChange) {
				return "";
			}
			return insSubUse.ClaimCount>0 ? InsSubs.GetTextExistingClaims() : insSubUse.EtransCount>0 ? InsSubs.GetTextExistingEtrans() : InsSubs.GetTextExistingPayPlans();
		}

		///<summary>The family to choose another subscriber from, the guarantor first and the others by age, as Patients.GetFamily. patNum: the window's subscriber, who may be chosen and not saved yet. Through the API
		///the patients have their number, name and status only.</summary>
		public static Family GetFamilyOfSubscriber(InsPlanEditKeys insPlanEditKeys,long patNum) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return Patients.GetFamily(patNum);
			}
			List<Patient> listPatientsFamily=Read(insPlanEditKeys)._listPatientsFamily;
			if(listPatientsFamily.Any(x => x.PatNum==patNum)) {
				return new Family { ListPats=listPatientsFamily.ToArray() };
			}
			return ReadFamily(patNum);//Somebody of another family was chosen, and is not saved yet.
		}

		///<summary>Patients.GetFamily: the guarantor first, the others by age. Nobody when there is no such patient. Throws ApiException when it is read through the API and it gives no answer.</summary>
		internal static Family ReadFamily(long patNum) {
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return Patients.GetFamily(patNum);
			}
			Patient? patient=ApiRows.Get<Patient>(patNum);
			if(patient==null) {
				return new Family { ListPats=Array.Empty<Patient>() };
			}
			List<Patient> listPatients=ApiRows.List(new PatientFilter { Guarantor=patient.Guarantor }).OrderBy(x => x.PatNum!=x.Guarantor).ThenBy(x => x.Birthdate).ToList();
			foreach(Patient patientFam in listPatients) {
				patientFam.Age=Patients.DateToAge(patientFam.Birthdate);
			}
			return new Family { ListPats=listPatients.ToArray() };
		}

		///<summary>As the window writes a subscriber's name.</summary>
		public static string GetSubscriberName(long patNum) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return Patients.GetLim(patNum).GetNameLF();
			}
			return ApiRows.Get<Patient>(patNum)?.GetNameLF()??"";
		}

		///<summary>An adjustment to open: whole, where it is still saved as a whole row.</summary>
		public static ClaimProc GetToEdit(ClaimProc claimProc) {
			Meth.NoCheckMiddleTierRole();
			if(!IsOn() || ApiClaims.IsClaimsAreaServed()) {
				return claimProc;
			}
			return ApiRows.Get<ClaimProc>(claimProc.ClaimProcNum)??claimProc;
		}
		#endregion At a click
	}
}
