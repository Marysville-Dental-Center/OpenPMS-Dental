// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, S1 to S5): Edit Insurance Plan through the OpenPMS API: its Save as one request (saveInsPlanEdit), the empty
// insurance made before it opens (addPatientInsurance) and taken back (cancelNewInsPlanEdit). The API decides which plan is written (InsPlanEditSave.GetWrite),
// makes the carrier, the employer and the fee schedule that are missing, writes the logs, and brings the estimates, the claims, the appointments, the blue book
// and patient.HasIns up to date. Only what the window changed is sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>What Edit Insurance Plan saves: each part as it is to be, beside the part as the window loaded it.</summary>
	public sealed class InsPlanEditRequest {
		///<summary>The plan shown, as edited, and as it was read. Its CarrierNum is not looked at when CarrierTyped is set, its EmployerNum never.</summary>
		public InsPlan Plan=null!;
		public InsPlan PlanOriginal=null!;
		///<summary>The subscription and the coverage; null from the list of plans.</summary>
		public InsSub? Sub;
		public InsSub? SubOld;
		public PatPlan? PatPlan;
		public PatPlan? PatPlanOld;
		public List<Benefit> ListBenefits=new List<Benefit>();
		public List<Benefit> ListBenefitsOriginal=new List<Benefit>();
		///<summary>Null when the substitution codes were not edited.</summary>
		public List<SubstitutionLink>? ListSubstitutionLinks;
		public List<SubstitutionLink>? ListSubstitutionLinksOriginal;
		///<summary>The carrier typed that does not exist yet; null when the plan's CarrierNum says which.</summary>
		public Carrier? CarrierTyped;
		///<summary>With CarrierTyped: the carrier that was shown before it was typed over, the plan's or one picked. The new one takes what the window does not show from
		///it.</summary>
		public long CarrierNumShown;
		///<summary>The window was started over with "Blank Plan" and shows the subscription's own plan as an empty one: CarrierNumShown is 0, or the carrier picked since.</summary>
		public bool IsBlankPlan;
		public string EmployerName="";
		///<summary>The two "last verified" dates (none is DateTime.MinValue); null when the user did not change them.</summary>
		public DateTime? DateBenefitsVerified;
		public DateTime? DateEligibilityVerified;
		public bool IsNewPlan;
		public bool IsNewPatPlan;
		///<summary>With IsNewPatPlan: the audit trail has the coverage already (one entry for a family whose super family's insurance was added).</summary>
		public bool IsCoverageLogged;
		public bool IsForAll;
		///<summary>Insurance history was entered in the window, on the plan it opened on.</summary>
		public bool HasInsHist;
		///<summary>The user has InsPlanEdit. Without it nothing of the plan is sent.</summary>
		public bool CanEditPlan;
		///<summary>What the window asked already, by the API's code of the question (InsPlanEditCalls.Code...): it is not asked twice.</summary>
		public Dictionary<string,string> Answers=new Dictionary<string,string>(StringComparer.Ordinal);
	}

	///<summary>What Edit Insurance Plan's Save did.</summary>
	public sealed class InsPlanEditResult {
		///<summary>The billing type the plan gives a patient with new primary coverage, for the program to save on the patient; 0 for none.</summary>
		public long BillingType;
		///<summary>What was saved but not finished, in words to show.</summary>
		public List<string> ListWarnings=new List<string>();
	}

	///<summary>Insurance added to a patient, before Edit Insurance Plan opens on it.</summary>
	public sealed class InsuranceAdded {
		public InsPlan InsPlan=null!;
		public InsSub InsSub=null!;
		public PatPlan PatPlan=null!;
	}

	public static class InsPlanEditCalls {
		public const string CodeBlueBookDeleted="blue_book_deleted";
		public const string CodeReceivedClaims="carrier_received_claims";
		public const string CodeHiddenFeeSched="hidden_fee_sched";
		public const string TextChanged="This insurance plan was changed in another window or on another computer after this window opened, so it was not saved. "
			+"Close this window and open the plan again to see the changes, then make your edits again.";
		///<summary>patplan's stored position while the window is open belongs to the last one who moved it.</summary>
		private const string SUBSCRIPTION="subscription";
		private const string COVERAGE="coverage";
		private static readonly string[] _arrayBenefitColumns=new[] { nameof(Benefit.CovCatNum),nameof(Benefit.BenefitType),nameof(Benefit.Percent),nameof(Benefit.MonetaryAmt),
			nameof(Benefit.TimePeriod),nameof(Benefit.QuantityQualifier),nameof(Benefit.Quantity),nameof(Benefit.CodeNum),nameof(Benefit.CoverageLevel),nameof(Benefit.CodeGroupNum),
			nameof(Benefit.TreatArea),nameof(Benefit.ToothRange) };

		#region Save
		///<summary>Whether the plan is changed for everybody on it, and their estimates and appointments with it: that can take minutes (InsuranceCalls.TimeoutMany), so not on the window's thread.</summary>
		public static bool IsForMany(InsPlanEditRequest request) {
			return request.IsForAll || GetWhose(request).key==0;
		}

		///<summary>Saves it, or throws: ApiPreconditionFailedException when another window or computer changed what this window edits, ApiConfirmDeclinedException
		///when the user stopped at a question of the API, else ApiException. funcAsk is asked a question the window has not asked yet. Afterwards request.Plan,
		///Sub and PatPlan are as stored: the plan is the one the subscription is on now.</summary>
		public static InsPlanEditResult Save(InsPlanEditRequest request,Func<ApiQuestion,bool> funcAsk) {
			ApiOperation apiOperation=ApiOperations.SaveInsPlanEdit;
			JsonObject jsonObject;
			try {
				//The same request sent again after a lost answer, or after a save that stopped part way, goes word for word and with its key: the API goes on from there.
				ApiKeptSave? apiKeptSave=SetupListCalls.GetSession().KeptSaves.Get(request.Plan);
				string signature=MakeBody(request,null).ToJsonString();
				string eTag=apiKeptSave?.ETag??"";
				JsonObject body=apiKeptSave?.Body??new JsonObject();
				if(apiKeptSave==null || !apiKeptSave.Signature.EndsWith(" "+signature,StringComparison.Ordinal)) {
					ApiResponse<JsonObject> apiResponse=Read(request);
					eTag=apiResponse.ETag;
					body=MakeBody(request,apiResponse.Value!);
				}
				jsonObject=InsuranceCalls.Save<JsonObject>(request.Plan,apiOperation,body,"",x => funcAsk(x) ? InsuranceCalls.Yes : null,funcReadETag:() => eTag,
					timeout:IsForMany(request) ? InsuranceCalls.TimeoutMany : (TimeSpan?)null,signature:signature);
			}
			catch(ApiPreconditionFailedException ex) when(ex.Code!=CODE_CHANGED) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,TextChanged);
			}
			return TakeStored(request,jsonObject);
		}

		///<summary>Whether a Save of this plan got no answer, or stopped part way, and its request is still kept: SaveAgain finishes it. isBefore: whether it was so before, which is the answer while nobody is signed in to the API.</summary>
		public static bool IsUnanswered(InsPlan insPlan,bool isBefore) {
			try {
				return SetupListCalls.GetSession().KeptSaves.IsUnanswered(insPlan);
			}
			catch(ApiException) {
				return isBefore;
			}
		}

		///<summary>For request.Plan with IsUnanswered: the request of that Save once more, word for word and with its key, whatever the rows of request have by now. The API answers with what it did, or goes on
		///from there, which can take minutes: not on the window's thread. Of request only Plan, Sub and PatPlan are looked at: they are as stored afterwards. Throws as Save.</summary>
		public static InsPlanEditResult SaveAgain(InsPlanEditRequest request,Func<ApiQuestion,bool> funcAsk) {
			ApiOperation apiOperation=ApiOperations.SaveInsPlanEdit;
			ApiKeptSave apiKeptSave=SetupListCalls.GetSession().KeptSaves.Get(request.Plan)??throw ApiPreconditionFailedException.WithMessage(apiOperation.OperationId,CODE_CHANGED,"",TextChanged);
			try {
				return TakeStored(request,InsuranceCalls.SaveKept<JsonObject>(request.Plan,apiOperation,apiKeptSave,x => funcAsk(x) ? InsuranceCalls.Yes : null,InsuranceCalls.TimeoutMany));
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,TextChanged);
			}
		}

		private static InsPlanEditResult TakeStored(InsPlanEditRequest request,JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.SaveInsPlanEdit;
			JsonObject jsonObjectEdit=jsonObject["Edit"] as JsonObject??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Edit");
			SetupListRefusal.CopyColumns(InsuranceCalls.FromJson<InsPlan>(jsonObjectEdit["Plan"],apiOperation),request.Plan);
			if(request.Sub!=null) {
				SetupListRefusal.CopyColumns(InsuranceCalls.FromJson<InsSub>(jsonObjectEdit["InsSub"],apiOperation),request.Sub);
			}
			if(request.PatPlan!=null) {
				SetupListRefusal.CopyColumns(InsuranceCalls.FromJson<PatPlan>(jsonObjectEdit["PatPlan"],apiOperation),request.PatPlan);
			}
			return new InsPlanEditResult { BillingType=SetupListsApi.GetLong(jsonObject["SetBillingType"]),
				ListWarnings=(jsonObject["Warnings"] as JsonArray??new JsonArray()).Select(x => (string?)x??"").Where(x => x!="").ToList() };
		}

		private const string CODE_CHANGED="changed_elsewhere";

		///<summary>Whose plan it is: the coverage, or the subscription alone when the window has no coverage (Plans for Family), or neither from the list of plans. The API takes one of the two.</summary>
		private static (string name,long key) GetWhose(InsPlanEditRequest request) {
			return request.PatPlan!=null ? (nameof(PatPlan.PatPlanNum),request.PatPlan.PatPlanNum) : (nameof(InsSub.InsSubNum),request.Sub?.InsSubNum??0);
		}

		private static ApiResponse<JsonObject> Read(InsPlanEditRequest request) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetInsPlanEdit) { PathValues=SetupListCalls.Path(nameof(InsPlan.PlanNum),request.Plan.PlanNum) };
			(string name,long key)=GetWhose(request);
			if(key!=0) {
				apiCall.Query=new[] { new KeyValuePair<string,string>(name,InsuranceCalls.ToText(key)) };
			}
			ApiResponse<JsonObject> apiResponse=SetupListCalls.Send<JsonObject>(apiCall);
			return apiResponse.ETag!="" ? apiResponse : throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,"its ETag");
		}

		///<summary>The parts that changed. jsonObjectStored is what getInsPlanEdit answered: a plan, benefit or substitution that is not as the window loaded it stops
		///the save, and so does a field of the subscription or coverage that someone else changed too. Null: the request alone, to know the same save again.</summary>
		private static JsonObject MakeBody(InsPlanEditRequest request,JsonObject? jsonObjectStored) {
			JsonObject jsonObjectBody=new JsonObject { [nameof(SaveInsPlanEditRequest.PlanNum)]=request.Plan.PlanNum };
			(string nameWhose,long keyWhose)=GetWhose(request);
			if(keyWhose!=0) {
				jsonObjectBody[nameWhose]=keyWhose;
			}
			foreach((string name,bool isSet) in new[] { (nameof(SaveInsPlanEditRequest.IsNewPlan),request.IsNewPlan),(nameof(SaveInsPlanEditRequest.IsNewPatPlan),request.IsNewPatPlan),
				(nameof(SaveInsPlanEditRequest.CoverageLogged),request.IsNewPatPlan && request.IsCoverageLogged),
				(nameof(SaveInsPlanEditRequest.ForAll),request.IsForAll),(nameof(SaveInsPlanEditRequest.HasInsHist),request.HasInsHist) })
			{
				if(isSet) {
					jsonObjectBody[name]=true;
				}
			}
			if(request.CanEditPlan) {
				AddPlan(request,jsonObjectStored,jsonObjectBody);
			}
			if(request.Sub!=null) {
				InsSub insSub=request.Sub.Copy();
				insSub.PlanNum=request.SubOld!.PlanNum;//the plan shown is sent as PlanNum
				if(jsonObjectStored!=null && SetupListsApi.GetLong(jsonObjectStored["InsSub"]?["PlanNum"])!=request.SubOld.PlanNum) {
					throw MakeChanged("InsSub.PlanNum");
				}
				AddRow(jsonObjectBody,"InsSub",ApiRowTables.Get<InsSub>(),insSub,request.SubOld,jsonObjectStored,SUBSCRIPTION);
			}
			if(request.PatPlan!=null) {
				AddRow(jsonObjectBody,"PatPlan",ApiRowTables.Get<PatPlan>(),request.PatPlan,request.PatPlanOld!,jsonObjectStored,COVERAGE);
			}
			if(request.DateBenefitsVerified!=null) {
				jsonObjectBody[nameof(SaveInsPlanEditRequest.DateBenefitsVerified)]=InsuranceCalls.ToDayJson(request.DateBenefitsVerified.Value);
			}
			if(request.DateEligibilityVerified!=null) {
				jsonObjectBody[nameof(SaveInsPlanEditRequest.DateEligibilityVerified)]=InsuranceCalls.ToDayJson(request.DateEligibilityVerified.Value);
			}
			if(request.Answers.Count>0) {
				jsonObjectBody["Answers"]=new JsonObject(request.Answers.OrderBy(x => x.Key,StringComparer.Ordinal)
					.Select(x => new KeyValuePair<string,JsonNode?>(x.Key,x.Value)));
			}
			return jsonObjectBody;
		}

		private static void AddPlan(InsPlanEditRequest request,JsonObject? jsonObjectStored,JsonObject jsonObjectBody) {
			ApiRowTable apiRowTable=ApiRowTables.Get<InsPlan>();
			if(jsonObjectStored!=null) {
				InsPlan insPlanStored=InsuranceCalls.FromJson<InsPlan>(jsonObjectStored["Plan"],ApiOperations.GetInsPlanEdit);
				if(PatientCalls.GetChanged(apiRowTable,insPlanStored,request.PlanOriginal).Count>0) {
					throw MakeChanged("Plan");
				}
			}
			InsPlan insPlan=request.Plan.Copy();
			insPlan.EmployerNum=request.PlanOriginal.EmployerNum;
			insPlan.SecUserNumEntry=request.PlanOriginal.SecUserNumEntry;//a plan started over with "Blank Plan" has none, and it is not the window's to change
			insPlan.SecDateEntry=request.PlanOriginal.SecDateEntry;
			insPlan.SecDateTEdit=request.PlanOriginal.SecDateTEdit;
			if(request.IsBlankPlan) {
				jsonObjectBody[nameof(SaveInsPlanEditRequest.IsBlankPlan)]=true;
			}
			if(request.CarrierTyped!=null) {
				insPlan.CarrierNum=request.CarrierNumShown==0 ? request.PlanOriginal.CarrierNum : request.CarrierNumShown;
				jsonObjectBody[nameof(SaveInsPlanEditRequest.Carrier)]=InsuranceCalls.ToBody(CarrierCalls.ToDetails(request.CarrierTyped));
			}
			List<ApiRowField> listChanged=PatientCalls.GetChanged(apiRowTable,insPlan,request.PlanOriginal);
			if(request.IsBlankPlan && (request.CarrierTyped==null || request.CarrierNumShown!=0) && !listChanged.Exists(x => x.Column.Name==nameof(InsPlan.CarrierNum))) {
				listChanged.Add(apiRowTable.Fields.First(x => x.Column.Name==nameof(InsPlan.CarrierNum)));//the carrier the plan had, chosen again
			}
			if(listChanged.Count>0) {
				jsonObjectBody[nameof(SaveInsPlanEditRequest.Plan)]=PatientCalls.ToBody(apiRowTable,insPlan,listChanged);
			}
			jsonObjectBody[nameof(SaveInsPlanEditRequest.EmployerName)]=request.EmployerName;
			AddList(jsonObjectBody,nameof(SaveInsPlanEditRequest.Benefits),ToJson(request.ListBenefits),ToJson(request.ListBenefitsOriginal),jsonObjectStored);
			if(request.ListSubstitutionLinks!=null) {
				AddList(jsonObjectBody,nameof(SaveInsPlanEditRequest.SubstitutionLinks),ToJson(request.ListSubstitutionLinks),
					ToJson(request.ListSubstitutionLinksOriginal??new List<SubstitutionLink>()),jsonObjectStored);
			}
		}

		///<summary>A list as it is to be, sent when it differs from the one the window loaded, which must still be the one stored.</summary>
		private static void AddList(JsonObject jsonObjectBody,string name,JsonArray jsonArrayNew,JsonArray jsonArrayOld,JsonObject? jsonObjectStored) {
			if(jsonObjectStored!=null && !IsSame(jsonArrayOld,jsonObjectStored[name])) {
				throw MakeChanged(name);
			}
			if(!IsSame(jsonArrayNew,jsonArrayOld)) {
				jsonObjectBody[name]=jsonArrayNew;
			}
		}

		private static bool IsSame(JsonNode? jsonNode1,JsonNode? jsonNode2) {
			return SetupListsApi.Holds(jsonNode1,jsonNode2);
		}

		private static void AddRow(JsonObject jsonObjectBody,string part,ApiRowTable apiRowTable,TableBase row,TableBase rowOld,JsonObject? jsonObjectStored,string what) {
			List<ApiRowField> listChanged=PatientCalls.GetChanged(apiRowTable,row,rowOld);
			if(jsonObjectStored!=null) {
				JsonObject jsonObjectPart=jsonObjectStored[part] as JsonObject??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetInsPlanEdit.OperationId,part);
				listChanged=PatientCalls.GetToSend(apiRowTable,row,rowOld,listChanged,jsonObjectPart,ApiOperations.GetInsPlanEdit.OperationId,what,ApiOperations.SaveInsPlanEdit);
			}
			if(listChanged.Count>0) {
				jsonObjectBody[part]=PatientCalls.ToBody(apiRowTable,row,listChanged);
			}
		}

		///<summary>Refused as the API's own 412 is, with nothing sent. The log names the part, never a value.</summary>
		private static ApiPreconditionFailedException MakeChanged(string part) {
			ApiPreconditionFailedException apiPreconditionFailedException=ApiPreconditionFailedException.WithMessage(ApiOperations.SaveInsPlanEdit.OperationId,CODE_CHANGED,"",TextChanged);
			ApiLog.Write(apiPreconditionFailedException.ToLogLine()+" "+part);
			return apiPreconditionFailedException;
		}
		#endregion Save

		#region Benefits and substitution codes
		///<summary>Benefits as the API takes and answers them: whether each is the patient's own instead of whose it is, and none of an amount or percentage as null.
		///</summary>
		public static JsonArray ToJson(IEnumerable<Benefit> enumerableBenefits) {
			ApiRowTable apiRowTable=ApiRowTables.Get<Benefit>();
			List<ApiRowField> listFields=apiRowTable.Fields.Where(x => _arrayBenefitColumns.Contains(x.Column.Name)).ToList();
			bool isYearlyMaximumKept=InsuranceCalls.IsYearlyMaximumKept();
			return SetupListsApi.Rows(enumerableBenefits,x => {
				JsonObject jsonObject=new JsonObject { [nameof(Benefit.BenefitNum)]=SetupListsApi.Key(x.BenefitNum),[nameof(InsPlanEditBenefit.IsPatientOwn)]=x.PatPlanNum!=0 };
				foreach(ApiRowField apiRowField in listFields) {
					jsonObject[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,x);
				}
				if(x.Percent==-1) {
					jsonObject[nameof(Benefit.Percent)]=null;
				}
				if(x.MonetaryAmt==-1) {
					jsonObject[nameof(Benefit.MonetaryAmt)]=null;
				}
				if(isYearlyMaximumKept) {//only a limit of its own has a decision: the API refuses one on anything else
					jsonObject[nameof(Benefit.YearlyMaximum)]=SetupListsApi.Name(Benefits.IsLimitOfItsOwn(x) ? x.YearlyMaximum : EnumYearlyMaximum.Undecided);
				}
				return jsonObject;
			});
		}

		private static JsonArray ToJson(IEnumerable<SubstitutionLink> enumerableLinks) {
			return SetupListsApi.Rows(enumerableLinks,x => new JsonObject { [nameof(SubstitutionLink.SubstitutionLinkNum)]=SetupListsApi.Key(x.SubstitutionLinkNum),
				[nameof(SubstitutionLink.CodeNum)]=x.CodeNum,[nameof(SubstitutionLink.SubstitutionCode)]=SetupListsApi.Text(x.SubstitutionCode),
				[nameof(SubstitutionLink.SubstOnlyIf)]=SetupListsApi.Name(x.SubstOnlyIf) });
		}
		#endregion Benefits and substitution codes

		#region Add and take back
		///<summary>Covers the patient with a subscription the subscriber has (insSubNum), or with a new empty plan and subscription (0), for Edit Insurance Plan to
		///fill. saved: what stands for this click, so that a second try after a lost answer adds nothing twice. A subscription that somebody else has deleted since
		///it was picked is refused in the program's words, not as a field of the request.</summary>
		public static InsuranceAdded Add(object saved,long patNum,long subscriber,long insSubNum) {
			ApiOperation apiOperation=ApiOperations.AddPatientInsurance;
			JsonObject jsonObject;
			try {
				jsonObject=InsuranceCalls.Save<JsonObject>(saved,apiOperation,new AddPatientInsuranceRequest { PatNum=patNum,Subscriber=subscriber,
					InsSubNum=SetupListCalls.ToKey(insSubNum) },"",isCreating:true);
			}
			catch(ApiException ex) when(ex.FieldErrors.Any(x => x.Field=="InsSubNum" && x.Code=="not_found")) {
				throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,Lans.g("InsuranceCalls","This plan was removed by another user and no longer exists."),null,ex);
			}
			return new InsuranceAdded { InsPlan=InsuranceCalls.FromJson<InsPlan>(jsonObject["Plan"],apiOperation),
				InsSub=InsuranceCalls.FromJson<InsSub>(jsonObject["InsSub"],apiOperation),PatPlan=InsuranceCalls.FromJson<PatPlan>(jsonObject["PatPlan"],apiOperation) };
		}

		///<summary>Edit Insurance Plan closed without a save. Throws ApplicationException (InsuranceCalls.Refusing) when something refers to the new insurance
		///already: it is kept. Somebody else has deleted it meanwhile: there is nothing left to take back, and nothing to say.</summary>
		public static void CancelNew(long patPlanNum,bool isNewPlan) {
			InsuranceCalls.Refusing(() => {
				try {
					InsuranceCalls.Post<ApiEmpty>(ApiOperations.CancelNewInsPlanEdit,new CancelNewInsPlanEditRequest { IsNewPlan=isNewPlan },nameof(PatPlan.PatPlanNum),patPlanNum);
				}
				catch(ApiException ex) when(ex.Status==404) {
					return;
				}
			});
		}
		#endregion Add and take back
	}
}
