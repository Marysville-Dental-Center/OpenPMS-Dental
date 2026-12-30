// READS-TP (docs/port-notes/READS-TP.md, part 1): everything the Treatment Plan module shows of a patient from getTreatPlanModule, in one answer: the plans, the rows of each with their amounts, the coverage or the
// discount plan, the preauthorizations. The answer has facts; here they are made into what the module draws, and TreatmentPlanModules.MakeCurrentRows and GetArchivedTpRows make the rows, as for the database.
// The rows here are not whole: a plan is without its signatures, a procedure has what a row shows. None of them is ever saved, and a window that needs a whole one reads it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	///<summary>What an answer has beside the plans. The names are the specification's.</summary>
	[Flags]
	public enum TreatPlanModuleParts {
		None=0,
		Summary=1,
		PreAuths=2,
		SavedRows=4,
		ToothChart=8,
		///<summary>Only of one plan.</summary>
		Signatures=16,
		///<summary>Those that Popups.GetForPatient finds.</summary>
		PopUps=32,
	}

	///<summary>The question for one patient. Two are equal when they ask the same.</summary>
	public sealed class TreatPlanModuleQuestion:IApiScreenAsked,IEquatable<TreatPlanModuleQuestion> {
		public const TreatPlanModuleParts PartsShown=TreatPlanModuleParts.Summary|TreatPlanModuleParts.PreAuths|TreatPlanModuleParts.SavedRows|TreatPlanModuleParts.PopUps;
		private const string ASOF="AsOf";
		public long PatNum { get; }
		///<summary>Null: as of today.</summary>
		public DateTime? DateAsOf { get; }
		///<summary>0: the rows of all plans, as many as the service brings at once; else of this plan alone.</summary>
		public long TreatPlanNum { get; }
		public TreatPlanModuleParts Parts { get; }

		///<param name="dateAsOf">Counts only while the practice checks frequencies.</param>
		public TreatPlanModuleQuestion(long patNum,DateTime dateAsOf,long treatPlanNum=0,TreatPlanModuleParts parts=PartsShown) {
			PatNum=patNum;
			DateAsOf=PrefC.GetBool(PrefName.InsChecksFrequency) && dateAsOf.Date!=DateTime.Today ? dateAsOf.Date : (DateTime?)null;
			TreatPlanNum=treatPlanNum;
			Parts=parts;
		}

		public ApiCall MakeCall() {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(DateAsOf!=null) {
				listQuery.Add(KeyValuePair.Create(ASOF,DateAsOf.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)));
			}
			if(TreatPlanNum!=0) {
				listQuery.Add(KeyValuePair.Create(nameof(TreatPlanNum),TreatPlanNum.ToString(CultureInfo.InvariantCulture)));
			}
			listQuery.Add(KeyValuePair.Create(nameof(Parts),string.Join(",",Enum.GetValues<TreatPlanModuleParts>().Where(x => x!=TreatPlanModuleParts.None && Parts.HasFlag(x)))));
			return new ApiCall(ApiOperations.GetTreatPlanModule) { PathValues=new Dictionary<string,long> { [nameof(PatNum)]=PatNum },Query=listQuery };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(MakeCall().Query!.Select(x => x.Key),funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:PatNum);
		}

		///<summary>Another day, or the rows of another plan, is no second opening of the patient.</summary>
		public bool IsSameOpening(IApiScreenAsked apiScreenAskedBefore) {
			return apiScreenAskedBefore is TreatPlanModuleQuestion treatPlanModuleQuestion && treatPlanModuleQuestion.PatNum==PatNum;
		}

		public bool Equals(TreatPlanModuleQuestion? other) {
			return other!=null && PatNum==other.PatNum && DateAsOf==other.DateAsOf && TreatPlanNum==other.TreatPlanNum && Parts==other.Parts;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as TreatPlanModuleQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(PatNum,DateAsOf,TreatPlanNum,Parts);
		}
	}

	///<summary>An answer, made into what the module draws off the window's thread.</summary>
	public sealed class TreatPlanModuleData {
		private static readonly string _operationId=ApiOperations.GetTreatPlanModule.OperationId;
		private readonly bool _isSortedByTooth;
		private readonly bool _isCategoryPercentage;
		private readonly Dictionary<long,List<TpRowFacts>> _dictRowFacts=new Dictionary<long,List<TpRowFacts>>();
		private readonly HashSet<long> _hashSetLeftOut=new HashSet<long>();
		private readonly HashSet<long> _hashSetProcTPNumsSubst=new HashSet<long>();
		private readonly List<DbAppointment> _listAppointments=new List<DbAppointment>();
		private readonly Dictionary<long,List<long>> _dictPreAuthProcNums=new Dictionary<long,List<long>>();
		public TreatPlanModuleQuestion Question { get; }
		///<summary>The patient, the discount plan, and as much of the coverage, the plans, their procedures, the saved rows and the preauthorizations as the module shows.</summary>
		public TPModuleData ModuleData { get; }
		///<summary>By the declined plan.</summary>
		public Dictionary<long,TreatPlanDecline> DictDeclines { get; }=new Dictionary<long,TreatPlanDecline>();
		///<summary>Last name, first name, by the person's number.</summary>
		public Dictionary<long,string> DictResponsPartyNames { get; }=new Dictionary<long,string>();
		///<summary>As of the day of the answer.</summary>
		public List<CoverageLeft> ListCoverages { get; }=new List<CoverageLeft>();
		public double? DiscountPlanUsed { get; }
		///<summary>The procedures that need a preauthorization and have none, before the provider's decisions.</summary>
		public List<PreAuthNeed> ListPreAuthNeeds { get; }=new List<PreAuthNeed>();
		///<summary>The version of a procedure of a current plan, by its number, with which deleteProcedures takes it. A procedure that is not in it (a locked one, or any of a service that does not tell them) is read for it.</summary>
		public Dictionary<long,string> DictProcETags { get; }=new Dictionary<long,string>();
		///<summary>Null without the part PopUps.</summary>
		public IReadOnlyList<Popup>? PopUps { get; }
		///<summary>Null when it was not asked for.</summary>
		public ToothChartFacts? ToothChart { get; }
		private readonly HashSet<long> _hashSetFileThere=new HashSet<long>();
		///<summary>Whether the plans and the stored estimates go with the procedures. The rows are right either way.</summary>
		public bool IsInStep { get; }

		///<summary>Throws ApiException when a part that was asked for is missing or cannot be read.</summary>
		public TreatPlanModuleData(TreatPlanModuleQuestion treatPlanModuleQuestion,JsonObject jsonObject) {
			Question=treatPlanModuleQuestion;
			TreatPlanModule treatPlanModule=ReadFacts(jsonObject);
			void CheckPart(TreatPlanModuleParts part,string name) {
				if(Question.Parts.HasFlag(part) && jsonObject[name]==null) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,name);//missing is not empty
				}
			}
			CheckPart(TreatPlanModuleParts.Summary,nameof(TreatPlanModule.Summary));
			CheckPart(TreatPlanModuleParts.PreAuths,nameof(TreatPlanModule.PreAuths));
			CheckPart(TreatPlanModuleParts.ToothChart,nameof(TreatPlanModule.ToothChart));
			CheckPart(TreatPlanModuleParts.PopUps,nameof(TreatPlanModule.PopUps));
			if(Question.Parts.HasFlag(TreatPlanModuleParts.PopUps)) {
				PopUps=AppointmentPeriodTables.ReadRows<Popup>(jsonObject[nameof(TreatPlanModule.PopUps)],_operationId);
			}
			_isSortedByTooth=treatPlanModule.IsSortedByTooth;
			_isCategoryPercentage=treatPlanModule.PatPlans.Count>0 && treatPlanModule.PatPlans[0].PlanType=="";
			IsInStep=treatPlanModule.IsInStep;
			DbPatient patient=ReadRow<DbPatient>(jsonObject["Patient"]);
			ModuleData=new TPModuleData {
				Pat=patient,
				DiscountPlanSub=jsonObject["DiscountPlanSub"]==null ? null : ReadRow<DiscountPlanSub>(jsonObject["DiscountPlanSub"]),
				DiscountPlan=jsonObject["DiscountPlan"]==null ? null : ReadRow<DiscountPlan>(jsonObject["DiscountPlan"]),
				PatPlanList=treatPlanModule.PatPlans.Select(x => new PatPlan { PatPlanNum=x.PatPlanNum,PatNum=Question.PatNum,InsSubNum=x.InsSubNum,Ordinal=(byte)Math.Clamp(x.Ordinal,0,255) }).ToList(),
				SubList=treatPlanModule.PatPlans.GroupBy(x => x.InsSubNum).Select(x => new InsSub { InsSubNum=x.Key,PlanNum=x.First().PlanNum }).ToList(),
				InsPlanList=treatPlanModule.PatPlans.GroupBy(x => x.PlanNum).Select(x => new InsPlan { PlanNum=x.Key,CarrierNum=x.First().CarrierNum??0,PlanType=x.First().PlanType }).ToList(),
				ClaimList=new List<DbClaim>(),ListProcedures=new List<DbProcedure>(),ListTreatPlans=new List<TreatPlan>(),ListProcTPs=new List<ProcTP>(),
			};
			for(int i=0;i<treatPlanModule.TreatPlans.Count;i++) {
				FillPlan(treatPlanModule,treatPlanModule.TreatPlans[i],jsonObject[nameof(TreatPlanModule.TreatPlans)]![i]!);
			}
			FillPreAuths(treatPlanModule.PreAuths??new List<TreatPlanModulePreAuthsItem>());
			if(treatPlanModule.ToothChart!=null) {
				ToothChart=MakeToothChart(Question.PatNum,treatPlanModule.ToothChart,jsonObject[nameof(TreatPlanModule.ToothChart)]!);
			}
			if(treatPlanModule.Summary!=null) {
				DiscountPlanUsed=(double?)treatPlanModule.Summary.DiscountPlanUsed;
				ListCoverages=MakeCoverages(treatPlanModule.Summary.Coverages);
			}
		}

		private static TreatPlanModule ReadFacts(JsonObject jsonObject) {
			try {
				return jsonObject.Deserialize<TreatPlanModule>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
		}

		private static T ReadRow<T>(JsonNode? jsonNode) where T:TableBase {
			return (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),(jsonNode as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row"),_operationId);
		}

		private static DateTime ToDate(DateOnly? dateOnly) {
			return dateOnly?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
		}

		///<summary>A name that this program does not know is the first member, as in a row.</summary>
		private static T ToEnum<T>(string? name) where T:struct,Enum {
			return Enum.TryParse(name,out T value) ? value : default;
		}

		#region The plans
		private void FillPlan(TreatPlanModule treatPlanModule,TreatPlanModulePlan treatPlanModulePlan,JsonNode jsonNodePlan) {
			TreatPlan treatPlan=new TreatPlan {
				TreatPlanNum=treatPlanModulePlan.TreatPlanNum,PatNum=Question.PatNum,TPStatus=ToEnum<TreatPlanStatus>(treatPlanModulePlan.TPStatus),TPType=ToEnum<TreatPlanType>(treatPlanModulePlan.TPType),
				Heading=treatPlanModulePlan.Heading,Note=treatPlanModulePlan.Note,DateTP=ToDate(treatPlanModulePlan.DateTP),ResponsParty=treatPlanModulePlan.ResponsParty??0,DocNum=treatPlanModulePlan.DocNum??0,
				UserNumPresenter=treatPlanModulePlan.UserNumPresenter??0,Signature="",SignaturePractice="",SignatureText="",SignaturePracticeText="",
				HasSignatureUnread=treatPlanModulePlan.IsSignedByPatient,HasSignaturePracticeUnread=treatPlanModulePlan.IsSignedByPractice,
			};
			if(Question.Parts.HasFlag(TreatPlanModuleParts.Signatures) && treatPlan.TreatPlanNum==Question.TreatPlanNum) {
				TakeSignatures(treatPlan,treatPlanModulePlan.Signatures??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(TreatPlanModulePlan.Signatures)));
			}
			if(treatPlanModulePlan.IsFileThere==true) {
				_hashSetFileThere.Add(treatPlan.TreatPlanNum);
			}
			ModuleData.ListTreatPlans.Add(treatPlan);
			if(treatPlanModulePlan.DateTDeclined!=null) {
				DictDeclines[treatPlan.TreatPlanNum]=new TreatPlanDecline { TreatPlanNum=treatPlan.TreatPlanNum,TreatPlanNumChosen=treatPlanModulePlan.TreatPlanNumChosen??0,
					DateTDeclined=PracticeClock.FromApi(treatPlanModulePlan.DateTDeclined.Value) };
			}
			if(treatPlanModulePlan.ResponsPartyName is PatientNames patientNames) {
				DictResponsPartyNames[treatPlan.ResponsParty]=TreatPlanEditData.GetNameLF(patientNames);
			}
			if(treatPlanModulePlan.IsRowsLeftOut) {
				_hashSetLeftOut.Add(treatPlan.TreatPlanNum);
				return;
			}
			if(treatPlan.TPStatus==TreatPlanStatus.Saved) {
				if(Question.Parts.HasFlag(TreatPlanModuleParts.SavedRows)) {
					FillSavedRows(treatPlanModulePlan,jsonNodePlan);
				}
				return;
			}
			_dictRowFacts[treatPlan.TreatPlanNum]=(treatPlanModulePlan.Rows??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(TreatPlanModulePlan.Rows))).Select(x => MakeFacts(treatPlanModule,x)).ToList();
		}

		private static void TakeSignatures(TreatPlan treatPlan,TreatPlanModulePlanSignatures signatures) {
			treatPlan.HasSignatureUnread=false;
			treatPlan.HasSignaturePracticeUnread=false;
			treatPlan.Signature=signatures.Signature;
			treatPlan.SigIsTopaz=signatures.SigIsTopaz;
			treatPlan.SignatureText=signatures.SignatureText;
			treatPlan.DateTSigned=PracticeClock.FromApi(signatures.DateTSigned);
			treatPlan.SignaturePractice=signatures.SignaturePractice;
			treatPlan.SignaturePracticeText=signatures.SignaturePracticeText;
			treatPlan.DateTPracticeSigned=PracticeClock.FromApi(signatures.DateTPracticeSigned);
		}

		///<summary>Also for the patient dashboard, whose answer has the same.</summary>
		internal static List<CoverageLeft> MakeCoverages(List<PatPlanBenefitsLeft> listPatPlanBenefitsLefts) {
			return listPatPlanBenefitsLefts.Select(x => new CoverageLeft { PatPlanNum=x.PatPlanNum,FamilyAnnualMax=(double?)x.FamilyAnnualMax,FamilyDeductible=(double?)x.FamilyDeductible,
				AnnualMax=(double?)x.AnnualMax,Deductible=(double?)x.Deductible,DeductibleRemaining=(double?)x.DeductibleRemaining,Remaining=(double?)x.Remaining,Pending=(double)x.PendingInsEst,
				Used=(double)x.InsUsed }).ToList();
		}

		///<summary>Also for the patient dashboard, whose answer has the same.</summary>
		internal static ToothChartFacts MakeToothChart(long patNum,ToothChartDrawn toothChartDrawn,JsonNode jsonNode) {
			List<DbProcedure> listProcedures=toothChartDrawn.Procedures.Select(x => new DbProcedure { ProcNum=x.ProcNum,PatNum=patNum,ProcDate=ToDate(x.ProcDate),CodeNum=x.CodeNum,
				ProcStatus=ToEnum<ProcStat>(x.ProcStatus),ToothNum=x.ToothNum,ToothRange=x.ToothRange,Surf=x.Surf,ProvNum=x.ProvNum??0,HideGraphics=x.HideGraphics,MedicalCode="" }).ToList();
			return new ToothChartFacts(listProcedures,toothChartDrawn.Procedures.Where(x => x.IsLingualClassV).Select(x => x.ProcNum).ToHashSet(),
				jsonNode[nameof(ToothChartDrawn.ToothInitials)]!.AsArray().Select(x => ReadRow<ToothInitial>(x)).ToList(),
				jsonNode[nameof(ToothChartDrawn.OrthoHardwares)]!.AsArray().Select(x => ReadRow<OrthoHardware>(x)).ToList());
		}

		private TpRowFacts MakeFacts(TreatPlanModule treatPlanModule,TreatPlanModuleRow row) {
			DbProcedure procedure=new DbProcedure {
				ProcNum=row.ProcNum,PatNum=Question.PatNum,ProcStatus=ToEnum<ProcStat>(row.ProcStatus),Priority=row.Priority??0,CodeNum=row.CodeNum,MedicalCode=row.MedicalCode,ProcNumLab=row.ProcNumLab??0,ToothNum=row.ToothNum,
				ToothRange=row.ToothRange,Surf=row.Surf,Dx=row.Dx??0,Prognosis=row.Prognosis??0,ProvNum=row.ProvNum??0,ClinicNum=row.ClinicNum??0,DateTP=ToDate(row.DateTP),ProcDate=ToDate(row.ProcDate),NoBillIns=row.NoBillIns,
				AptNum=row.AptNum??0,PlannedAptNum=row.PlannedAptNum??0,
			};
			if(!ModuleData.ListProcedures.Exists(x => x.ProcNum==procedure.ProcNum)) {//a procedure can be on several inactive plans
				ModuleData.ListProcedures.Add(procedure);
				if(!string.IsNullOrEmpty(row.ETag)) {
					DictProcETags[row.ProcNum]=row.ETag;
				}
				if(row.PreAuthNeed!=null) {
					ListPreAuthNeeds.Add(new PreAuthNeed { ProcNum=row.ProcNum,PatNum=Question.PatNum,AptNum=procedure.AptNum,PlannedAptNum=procedure.PlannedAptNum,CodeNum=row.CodeNum,ToothNum=row.ToothNum,Surf=row.Surf,
						IsPracticeListOnly=row.PreAuthNeed=="Practice" });
				}
			}
			TreatPlanModuleCoverage? coveragePri=GetCoverage(treatPlanModule,row,0);
			TreatPlanModuleCoverage? coverageSec=GetCoverage(treatPlanModule,row,1);
			return new TpRowFacts(procedure,procedure.Priority) {
				AptStatus=ToEnum<ApptStatus>(row.AptStatus),//None when the appointment is gone
				SurfShown=Tooth.SurfTidyFromDbToDisplay(Tooth.SurfMarkLingualClassV(row.Surf,row.IsLingualClassV),row.ToothNum),
				Fee=row.FeeAmt,CatPercUCR=row.CatPercUCR,Tax=row.TaxAmt,ProcDiscount=row.ProcDiscount,WriteOff=row.WriteOff,
				Allowed=treatPlanModule.PatPlans.Count==0 ? 0 : row.FeeAllowed??-1,
				DiscountPlanAmt=row.DiscountPlanAmt,IsOverFrequency=row.IsOverFrequency,IsOverAnnualMax=row.IsOverAnnualMax,
				CoveragePri=treatPlanModule.PatPlans.Count>0 ? MakeCoverage(coveragePri) : null,
				CoverageSec=treatPlanModule.PatPlans.Count>1 ? MakeCoverage(coverageSec) : null,
				EstimateNotes=row.EstimateNotes,
				EstimateDateNote=row.IsByAppointment && row.EstimateDate!=treatPlanModule.AsOf ? TpEstimateDates.GetEstimateDateNote(ToDate(row.EstimateDate)) : "",
				FrequencyReason=TpFrequencyReason.GetFromNotes(coveragePri?.IsZeroForFrequency==true ? coveragePri.FrequencyNote : null,coverageSec?.IsZeroForFrequency==true ? coverageSec.FrequencyNote : null,
					x => Lans.g("TableTP",x)),
				PatAmt=row.PatAmt,PatAmtWithoutMax=row.PatAmtWithoutMax,HasSubstCode=row.HasSubstCode,
			};
		}

		private static TreatPlanModuleCoverage? GetCoverage(TreatPlanModule treatPlanModule,TreatPlanModuleRow row,int index) {
			TreatPlanModulePatPlansItem? patPlan=treatPlanModule.PatPlans.ElementAtOrDefault(index);
			return patPlan==null ? null : row.Coverages.Find(x => x.HasEstimate && x.PlanNum==patPlan.PlanNum && x.InsSubNum==patPlan.InsSubNum);
		}

		private static TpCoverageFacts MakeCoverage(TreatPlanModuleCoverage? coverage) {
			if(coverage==null) {
				return new TpCoverageFacts(0,0,0);
			}
			return new TpCoverageFacts(coverage.InsEst,coverage.IsZeroForFrequency ? 0 : coverage.BaseEst,coverage.IsZeroForFrequency ? 0 : (double)coverage.DeductibleApplied);
		}

		private void FillSavedRows(TreatPlanModulePlan treatPlanModulePlan,JsonNode jsonNodePlan) {
			List<TreatPlanModuleSavedRow> listSavedRows=treatPlanModulePlan.SavedRows??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(TreatPlanModulePlan.SavedRows));
			for(int i=0;i<listSavedRows.Count;i++) {
				TreatPlanModuleSavedRow savedRow=listSavedRows[i];
				ProcTP procTP=ReadRow<ProcTP>(jsonNodePlan[nameof(TreatPlanModulePlan.SavedRows)]![i]);
				ModuleData.ListProcTPs.Add(procTP);
				if(savedRow.HasSubstCode) {
					_hashSetProcTPNumsSubst.Add(procTP.ProcTPNum);
				}
				if(savedRow.AptNum!=null && savedRow.AptStatus!=null && !_listAppointments.Exists(x => x.AptNum==savedRow.AptNum)) {
					_listAppointments.Add(new DbAppointment { AptNum=savedRow.AptNum.Value,AptStatus=ToEnum<ApptStatus>(savedRow.AptStatus) });
				}
				//The current plans are first in the answer, and know more of a procedure.
				if(procTP.ProcNumOrig!=0 && !ModuleData.ListProcedures.Exists(x => x.ProcNum==procTP.ProcNumOrig)) {
					ModuleData.ListProcedures.Add(new DbProcedure { ProcNum=procTP.ProcNumOrig,PatNum=Question.PatNum,ProcStatus=savedRow.IsDone ? ProcStat.C : default,AptNum=savedRow.AptNum??0,PlannedAptNum=savedRow.PlannedAptNum??0,ProcNumLab=savedRow.ProcNumLab??0,
						ToothNum="",ToothRange="",Surf="",MedicalCode="" });
				}
			}
		}

		private void FillPreAuths(List<TreatPlanModulePreAuthsItem> listPreAuths) {
			foreach(TreatPlanModulePreAuthsItem preAuth in listPreAuths) {
				ModuleData.ClaimList.Add(new DbClaim { ClaimNum=preAuth.ClaimNum,PatNum=Question.PatNum,ClaimType="PreAuth",ClaimStatus=preAuth.ClaimStatus,DateSent=ToDate(preAuth.DateSent),
					ClinicNum=preAuth.ClinicNum??0,MedType=ToEnum<EnumClaimMedType>(preAuth.MedType),
					PlanNum=preAuth.CarrierNum==null ? 0 : preAuth.PlanNum??0 });//0 shows "Unknown", as a plan that is gone
				_dictPreAuthProcNums[preAuth.ClaimNum]=preAuth.ProcNums;
				if(preAuth.PlanNum!=null && preAuth.CarrierNum!=null && !ModuleData.InsPlanList.Exists(x => x.PlanNum==preAuth.PlanNum)) {//of a coverage that is over
					ModuleData.InsPlanList.Add(new InsPlan { PlanNum=preAuth.PlanNum.Value,CarrierNum=preAuth.CarrierNum.Value,PlanType="" });
				}
			}
		}
		#endregion The plans

		#region What the module asks of it
		///<summary>For the dashboard: only what is whole here. The rows of the module are not, so it does not get them; the figures of its boxes are as of today.</summary>
		public TPModuleData MakeDashboardData() {
			return new TPModuleData { Pat=ModuleData.Pat,DiscountPlan=ModuleData.DiscountPlan,DiscountPlanSub=ModuleData.DiscountPlanSub,
				ListCoverages=Question.DateAsOf==null && Question.Parts.HasFlag(TreatPlanModuleParts.Summary) ? ListCoverages : null,DiscountPlanUsed=DiscountPlanUsed };
		}

		///<summary>One answer that is kept, for a window or for paper. It waits. Throws ApiException; its Status is 404 when the plan is gone.</summary>
		public static TreatPlanModuleData Read(TreatPlanModuleQuestion treatPlanModuleQuestion,bool isReread=true) {
			ApiCall apiCall=treatPlanModuleQuestion.MakeCall();
			apiCall.IsReread=isReread;//the module has the patient open: no second opening for the audit trail
			return new TreatPlanModuleData(treatPlanModuleQuestion,TreatPlanCalls.GetSession().Send<JsonObject>(apiCall).Value!);
		}

		///<summary>Whether the plan has a stored copy whose file is there.</summary>
		public bool IsFileThere(long treatPlanNum) {
			return _hashSetFileThere.Contains(treatPlanNum);
		}

		///<summary>The answer has the plan and says that its rows are not in it.</summary>
		public bool IsLeftOut(long treatPlanNum) {
			return _hashSetLeftOut.Contains(treatPlanNum);
		}

		///<summary>The rows of an active or inactive plan. loadActiveTPData: its procedures in the order of the rows, and their priorities on it.</summary>
		public List<TpRow> GetCurrentRows(long treatPlanNum,bool isSortByTooth,bool showMaxDeductions,bool showSubTotals,bool showTotals,out LoadActiveTPData loadActiveTPData) {
			List<TpRowFacts> listTpRowFacts=_dictRowFacts.TryGetValue(treatPlanNum,out List<TpRowFacts>? listFound) ? listFound : new List<TpRowFacts>();
			loadActiveTPData=new LoadActiveTPData {
				ListTreatPlanAttaches=listTpRowFacts.Select(x => new TreatPlanAttach { TreatPlanNum=treatPlanNum,ProcNum=x.Proc.ProcNum,Priority=x.Priority }).ToList(),
			};
			if(isSortByTooth!=_isSortedByTooth) {//the choice of this computer: it moves the rows, and never the amounts
				List<long> listProcNums=Procedures.SortListByTreatPlanPriority(listTpRowFacts.Select(x => x.Proc).ToList(),isSortByTooth,loadActiveTPData.ListTreatPlanAttaches).Select(x => x.ProcNum).ToList();
				listTpRowFacts=listTpRowFacts.OrderBy(x => listProcNums.IndexOf(x.Proc.ProcNum)).ToList();
			}
			loadActiveTPData.listProcForTP=listTpRowFacts.Select(x => x.Proc).ToList();
			return TreatmentPlanModules.MakeCurrentRows(listTpRowFacts,showMaxDeductions,showSubTotals,showTotals,_isCategoryPercentage);
		}

		///<summary>TreatPlanDeclines.GetDeclinedOnlyForPat, from this answer: the procedures that only declined plans hold, with the last decline. Empty when the rows of a saved plan are left out: that plan may hold them too.</summary>
		public Dictionary<long,DateTime> GetDeclinedOnly() {
			List<TreatPlan> listTreatPlansSaved=ModuleData.ListTreatPlans.FindAll(x => x.TPStatus==TreatPlanStatus.Saved);
			if(DictDeclines.Count==0 || !Question.Parts.HasFlag(TreatPlanModuleParts.SavedRows) || listTreatPlansSaved.Exists(x => IsLeftOut(x.TreatPlanNum))) {
				return new Dictionary<long,DateTime>();
			}
			return TreatPlanDeclines.GetDeclinedOnly(ModuleData.ListProcTPs.Where(x => x.ProcNumOrig>0).Select(x => new TreatPlanSavedProc { TreatPlanNum=x.TreatPlanNum,ProcNumOrig=x.ProcNumOrig,TPStatus=TreatPlanStatus.Saved,
				ProcStatus=ModuleData.ListProcedures.Find(y => y.ProcNum==x.ProcNumOrig)?.ProcStatus??ProcStat.D }).ToList(),DictDeclines);//the current plans have every procedure that is planned
		}

		///<summary>The rows of a saved plan.</summary>
		public List<TpRow> GetSavedRows(TreatPlan treatPlan,bool showSubTotals,bool showTotals) {
			List<ProcTP> listProcTPs=ModuleData.ListProcTPs.FindAll(x => x.TreatPlanNum==treatPlan.TreatPlanNum);
			List<TpRow> listTpRows=TreatmentPlanModules.GetArchivedTpRows(showSubTotals,showTotals,treatPlan,listProcTPs,ModuleData.ListProcedures,listAppointments:_listAppointments);
			foreach(TpRow tpRow in listTpRows) {
				if(tpRow.Tag is ProcTP procTP) {
					tpRow.HasSubstCode=_hashSetProcTPNumsSubst.Contains(procTP.ProcTPNum);
				}
			}
			return listTpRows;
		}

		public List<long> GetPreAuthProcNums(long claimNum) {
			return _dictPreAuthProcNums.TryGetValue(claimNum,out List<long>? listProcNums) ? listProcNums : new List<long>();
		}
		#endregion What the module asks of it
	}
}
