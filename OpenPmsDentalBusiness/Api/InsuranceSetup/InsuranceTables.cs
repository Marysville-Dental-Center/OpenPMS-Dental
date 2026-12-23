// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, section 6): the tables of insurance setup and fees as the specification has them, for Api.Rows (the one
// adapter) and for the saves of this folder that send only the columns that changed. Written here as tools/api-client/generate_api_client.py gives them from the
// pinned specification: to be moved to its rows.txt, where the other tables are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class InsuranceTables {
		#region Enums: each member's name and the number the program stores
		private static readonly ApiRowEnum _enumBenefitCoverageLevel=new ApiRowEnum("BenefitCoverageLevel",("None",0),("Individual",1),("Family",2));
		private static readonly ApiRowEnum _enumBenefitQuantity=new ApiRowEnum("BenefitQuantity",("None",0),("NumberOfServices",1),("AgeLimit",2),("Visits",3),("Years",4),("Months",5));
		private static readonly ApiRowEnum _enumBenefitTimePeriod=new ApiRowEnum("BenefitTimePeriod",("None",0),("ServiceYear",1),("CalendarYear",2),("Lifetime",3),("Years",4),("NumberInLast12Months",5));
		private static readonly ApiRowEnum _enumCanSupTransTypes=new ApiRowEnum("CanSupTransTypes",("None",0),("EligibilityTransaction_08",1),("EligibilityResponse_18",2),("CobClaimTransaction_07",4),("ClaimAckEmbedded_11e",8),("ClaimEobEmbedded_21e",16),("ClaimReversal_02",32),("ClaimReversalResponse_12",64),("PredeterminationSinglePage_03",128),("PredeterminationMultiPage_03",256),("PredeterminationAck_13",512),("PredeterminationAckEmbedded_13e",1024),("RequestForOutstandingTrans_04",2048),("OutstandingTransAck_14",4096),("EmailTransaction_24",8192),("RequestForSummaryReconciliation_05",16384),("SummaryReconciliation_15",32768),("RequestForPaymentReconciliation_06",65536),("PaymentReconciliation_16",131072),("Attachment_09",262144));
		private static readonly ApiRowEnum _enumEbenefitCategory=new ApiRowEnum("EbenefitCategory",("None",0),("General",1),("Diagnostic",2),("Periodontics",3),("Restorative",4),("Endodontics",5),("MaxillofacialProsth",6),("Crowns",7),("Accident",8),("Orthodontics",9),("Prosthodontics",10),("OralSurgery",11),("RoutinePreventive",12),("DiagnosticXRay",13),("Adjunctive",14));
		private static readonly ApiRowEnum _enumEclaimCobInsPaidBehavior=new ApiRowEnum("EclaimCobInsPaidBehavior",("Default",0),("ClaimLevel",1),("ProcedureLevel",2),("Both",3));
		private static readonly ApiRowEnum _enumEnumCobRule=new ApiRowEnum("EnumCobRule",("Basic",0),("Standard",1),("CarveOut",2),("SecondaryMedicaid",3));
		private static readonly ApiRowEnum _enumEnumOrthoInsPayConsolidate=new ApiRowEnum("EnumOrthoInsPayConsolidate",("Global",0),("ForceConsolidateOn",1),("ForceConsolidateOff",2));
		private static readonly ApiRowEnum _enumEnumPaySuiteTransTypes=new ApiRowEnum("EnumPaySuiteTransTypes",("None",0),("ExtendedReversal",1),("PlanDetails",2),("Both",3));
		private static readonly ApiRowEnum _enumEraAutomationMode=new ApiRowEnum("EraAutomationMode",("UseGlobal",0),("ReviewAll",1),("SemiAutomatic",2),("FullyAutomatic",3));
		private static readonly ApiRowEnum _enumExclusionRule=new ApiRowEnum("ExclusionRule",("PracticeDefault",0),("DoNothing",1),("UseUcrFee",2));
		private static readonly ApiRowEnum _enumFeeScheduleType=new ApiRowEnum("FeeScheduleType",("Normal",0),("CoPay",1),("OutNetwork",2),("FixedBenefit",3),("ManualBlueBook",4));
		private static readonly ApiRowEnum _enumInsBenefitType=new ApiRowEnum("InsBenefitType",("ActiveCoverage",0),("CoInsurance",1),("Deductible",2),("CoPayment",3),("Exclusions",4),("Limitations",5),("WaitingPeriod",6));
		private static readonly ApiRowEnum _enumNoSendElectType=new ApiRowEnum("NoSendElectType",("SendElect",0),("NoSendElect",1),("NoSendSecondaryElect",2));
		private static readonly ApiRowEnum _enumOrthoAutoProcFrequency=new ApiRowEnum("OrthoAutoProcFrequency",("Monthly",0),("Quarterly",1),("SemiAnnual",2),("Annual",3));
		private static readonly ApiRowEnum _enumOrthoClaimType=new ApiRowEnum("OrthoClaimType",("InitialClaimOnly",0),("InitialPlusVisit",1),("InitialPlusPeriodic",2));
		private static readonly ApiRowEnum _enumRelat=new ApiRowEnum("Relat",("Self",0),("Spouse",1),("Child",2),("Employee",3),("HandicapDep",4),("SignifOther",5),("InjuredPlaintiff",6),("LifePartner",7),("Dependent",8));
		private static readonly ApiRowEnum _enumSubstitutionCondition=new ApiRowEnum("SubstitutionCondition",("Always",0),("Molar",1),("SecondMolar",2),("Never",3),("Posterior",4));
		private static readonly ApiRowEnum _enumTreatmentArea=new ApiRowEnum("TreatmentArea",("None",0),("Surf",1),("Tooth",2),("Mouth",3),("Quad",4),("Sextant",5),("Arch",6),("ToothRange",7));
		private static readonly ApiRowEnum _enumTrustedEtransTypes=new ApiRowEnum("TrustedEtransTypes",("None",0),("RealTimeEligibility",1));
		private static readonly ApiRowEnum _enumVerifyTypes=new ApiRowEnum("VerifyTypes",("None",0),("InsuranceBenefit",1),("PatientEnrollment",2));
		private static readonly ApiRowEnum _enumYN=new ApiRowEnum("YN",("Unknown",0),("Yes",1),("No",2));
		#endregion Enums

		///<summary>A plan. Its window saves it whole (InsPlanEditCalls).</summary>
		public static ApiRowTable InsPlan { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.InsPlan),"insplan","/insplans","PlanNum",new[] {
			new ApiRowColumn("PlanNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("GroupName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("GroupNum",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PlanNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FeeSched",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("PlanType",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ClaimFormNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("UseAltCode",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ClaimsUseUCR",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CopayFeeSched",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("EmployerNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("CarrierNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("AllowedFeeSched",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("TrojanID",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DivisionNo",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsMedical",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FilingCode",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DentaideCardSequence",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ShowBaseUnits",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CodeSubstNone",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("MonthRenew",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FilingCodeSubtype",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("CanadianPlanFlag",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CanadianDiagnosticCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CanadianInstitutionCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("RxBIN",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CobRule",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumEnumCobRule),
			new ApiRowColumn("SopCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("HideFromVerifyList",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("OrthoType",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumOrthoClaimType),
			new ApiRowColumn("OrthoAutoProcFreq",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumOrthoAutoProcFrequency),
			new ApiRowColumn("OrthoAutoProcCodeNumOverride",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("OrthoAutoFeeBilled",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("OrthoAutoClaimDaysWait",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("BillingType",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("HasPpoSubstWriteoffs",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ExclusionFeeRule",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumExclusionRule),
			new ApiRowColumn("ManualFeeSchedNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("IsBlueBookEnabled",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("InsPlansZeroWriteOffsOnAnnualMaxOverride",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumYN),
			new ApiRowColumn("InsPlansZeroWriteOffsOnFreqOrAgingOverride",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumYN),
			new ApiRowColumn("PerVisitPatAmount",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PerVisitInsAmount",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getInsPlan","GET","/insplans/{PlanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,ClaimView,TPModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createInsPlan","POST","/insplans","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateInsPlan","PUT","/insplans/{PlanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteInsPlan","DELETE","/insplans/{PlanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:null,typeResponse:null));

		///<summary>A subscription.</summary>
		public static ApiRowTable InsSub { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.InsSub),"inssub","/inssubs","InsSubNum",new[] {
			new ApiRowColumn("InsSubNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PlanNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("Subscriber",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateEffective",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTerm",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ReleaseInfo",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("AssignBen",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SubscriberID",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("BenefitNotes",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SubscNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getInsSub","GET","/inssubs/{InsSubNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,ClaimView",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createInsSub","POST","/inssubs","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateInsSub","PUT","/inssubs/{InsSubNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteInsSub","DELETE","/inssubs/{InsSubNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:null,typeResponse:null),
			notServed:new Dictionary<string,string> { ["SecurityHash"]="the hash is no longer checked; no window changes it" });

		///<summary>A patient's coverage.</summary>
		public static ApiRowTable PatPlan { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.PatPlan),"patplan","/patplans","PatPlanNum",new[] {
			new ApiRowColumn("PatPlanNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Ordinal",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsPending",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Relationship",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumRelat),
			new ApiRowColumn("PatID",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("InsSubNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("OrthoAutoFeeBilledOverride",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("OrthoAutoNextClaimDate",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SecDateTEntry",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getPatPlan","GET","/patplans/{PatPlanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,ClaimView,TPModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createPatPlan","POST","/patplans","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updatePatPlan","PUT","/patplans/{PatPlanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deletePatPlan","DELETE","/patplans/{PatPlanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:null,typeResponse:null));

		///<summary>A benefit, read with its plan.</summary>
		public static ApiRowTable Benefit { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Benefit),"benefit","/benefits","BenefitNum",new[] {
			new ApiRowColumn("BenefitNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PlanNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("PatPlanNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("CovCatNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("BenefitType",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumInsBenefitType),
			new ApiRowColumn("Percent",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("MonetaryAmt",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("TimePeriod",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumBenefitTimePeriod),
			new ApiRowColumn("QuantityQualifier",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumBenefitQuantity),
			new ApiRowColumn("Quantity",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CodeNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("CoverageLevel",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumBenefitCoverageLevel),
			new ApiRowColumn("SecDateTEntry",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("CodeGroupNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("TreatArea",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumTreatmentArea),
			new ApiRowColumn("ToothRange",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getBenefit","GET","/benefits/{BenefitNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,TPModule,ClaimView",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createBenefit","POST","/benefits","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateBenefit","PUT","/benefits/{BenefitNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteBenefit","DELETE","/benefits/{BenefitNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:null,typeResponse:null));

		///<summary>A plan's procedure substitution.</summary>
		public static ApiRowTable SubstitutionLink { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.SubstitutionLink),"substitutionlink","/substitutionlinks","SubstitutionLinkNum",new[] {
			new ApiRowColumn("SubstitutionLinkNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PlanNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("CodeNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("SubstitutionCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SubstOnlyIf",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumSubstitutionCondition),
		},
			get:new ApiOperation("getSubstitutionLink","GET","/substitutionlinks/{SubstitutionLinkNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,TPModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createSubstitutionLink","POST","/substitutionlinks","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateSubstitutionLink","PUT","/substitutionlinks/{SubstitutionLinkNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteSubstitutionLink","DELETE","/substitutionlinks/{SubstitutionLinkNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:null,typeResponse:null));

		///<summary>An insurance carrier.</summary>
		public static ApiRowTable Carrier { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Carrier),"carrier","/carriers","CarrierNum",new[] {
			new ApiRowColumn("CarrierNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("CarrierName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Address",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Address2",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("City",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("State",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Zip",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Phone",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ElectID",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("NoSendElect",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumNoSendElectType),
			new ApiRowColumn("IsCDA",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CDAnetVersion",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CanadianNetworkNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CanadianEncryptionMethod",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CanadianSupportedTypes",ApiRowKind.Flags,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumCanSupTransTypes),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("TIN",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CarrierGroupName",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ApptTextBackColor",ApiRowKind.Colour,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsCoinsuranceInverted",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("TrustedEtransFlags",ApiRowKind.Flags,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumTrustedEtransTypes),
			new ApiRowColumn("CobInsPaidBehaviorOverride",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumEclaimCobInsPaidBehavior),
			new ApiRowColumn("EraAutomationOverride",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumEraAutomationMode),
			new ApiRowColumn("OrthoInsPayConsolidate",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumEnumOrthoInsPayConsolidate),
			new ApiRowColumn("PaySuiteTransSup",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumEnumPaySuiteTransTypes),
			new ApiRowColumn("PreAuthCodes",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getCarrier","GET","/carriers/{CarrierNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,ClaimView",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createCarrier","POST","/carriers","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"CarrierCreate",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateCarrier","PUT","/carriers/{CarrierNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"CarrierEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteCarrier","DELETE","/carriers/{CarrierNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"CarrierEdit",typeRequest:null,typeResponse:null));

		///<summary>A fee.</summary>
		public static ApiRowTable Fee { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Fee),"fee","/fees","FeeNum",new[] {
			new ApiRowColumn("FeeNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("Amount",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FeeSched",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("UseDefaultFee",ApiRowKind.YesNo,ApiRowUse.None),
			new ApiRowColumn("UseDefaultCov",ApiRowKind.YesNo,ApiRowUse.None),
			new ApiRowColumn("CodeNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("ClinicNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("ProvNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DateEffective",ApiRowKind.Date,ApiRowUse.Create,isNullable:true),
		},
			get:new ApiOperation("getFee","GET","/fees/{FeeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createFee","POST","/fees","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"FeeSchedEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateFee","PUT","/fees/{FeeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"FeeSchedEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteFee","DELETE","/fees/{FeeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"FeeSchedEdit",typeRequest:null,typeResponse:null),
			notServed:new Dictionary<string,string> { ["OldCode"]="replaced by CodeNum; no window changes it" });

		///<summary>A fee schedule: hidden, never deleted.</summary>
		public static ApiRowTable FeeSched { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.FeeSched),"feesched","/feescheds","FeeSchedNum",new[] {
			new ApiRowColumn("FeeSchedNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("Description",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FeeSchedType",ApiRowKind.Enum,ApiRowUse.Create,apiRowEnum:_enumFeeScheduleType),
			new ApiRowColumn("ItemOrder",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsGlobal",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getFeeSched","GET","/feescheds/{FeeSchedNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createFeeSched","POST","/feescheds","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"FeeSchedEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateFeeSched","PUT","/feescheds/{FeeSchedNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"FeeSchedEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)));

		///<summary>A group of clinics that share a schedule's fees.</summary>
		public static ApiRowTable FeeSchedGroup { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.FeeSchedGroup),"feeschedgroup","/feeschedgroups","FeeSchedGroupNum",new[] {
			new ApiRowColumn("FeeSchedGroupNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("Description",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("FeeSchedNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("ClinicNums",ApiRowKind.Text,ApiRowUse.None),
		},
			get:new ApiOperation("getFeeSchedGroup","GET","/feeschedgroups/{FeeSchedGroupNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteFeeSchedGroup","DELETE","/feeschedgroups/{FeeSchedGroupNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"FeeSchedEdit",typeRequest:null,typeResponse:null));

		///<summary>A note about a fee schedule.</summary>
		public static ApiRowTable FeeSchedNote { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.FeeSchedNote),"feeschednote","/feeschednotes","FeeSchedNoteNum",new[] {
			new ApiRowColumn("FeeSchedNoteNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("FeeSchedNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ClinicNums",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateEntry",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getFeeSchedNote","GET","/feeschednotes/{FeeSchedNoteNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createFeeSchedNote","POST","/feeschednotes","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"FeeSchedEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateFeeSchedNote","PUT","/feeschednotes/{FeeSchedNoteNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"FeeSchedEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteFeeSchedNote","DELETE","/feeschednotes/{FeeSchedNoteNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"FeeSchedEdit",typeRequest:null,typeResponse:null));

		///<summary>A discount plan: hidden or merged, never deleted.</summary>
		public static ApiRowTable DiscountPlan { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.DiscountPlan),"discountplan","/discountplans","DiscountPlanNum",new[] {
			new ApiRowColumn("DiscountPlanNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("Description",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FeeSchedNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DefNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PlanNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ExamFreqLimit",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("XrayFreqLimit",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProphyFreqLimit",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FluorideFreqLimit",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PerioFreqLimit",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("LimitedExamFreqLimit",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PAFreqLimit",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("AnnualMax",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getDiscountPlan","GET","/discountplans/{DiscountPlanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createDiscountPlan","POST","/discountplans","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateDiscountPlan","PUT","/discountplans/{DiscountPlanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)));

		///<summary>A patient's discount plan.</summary>
		public static ApiRowTable DiscountPlanSub { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.DiscountPlanSub),"discountplansub","/discountplansubs","DiscountSubNum",new[] {
			new ApiRowColumn("DiscountSubNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("DiscountPlanNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("DateEffective",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTerm",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SubNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getDiscountPlanSub","GET","/discountplansubs/{DiscountSubNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,TPModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createDiscountPlanSub","POST","/discountplansubs","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateDiscountPlanSub","PUT","/discountplansubs/{DiscountSubNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteDiscountPlanSub","DELETE","/discountplansubs/{DiscountSubNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:null,typeResponse:null));

		///<summary>An insurance category: hidden, never deleted.</summary>
		public static ApiRowTable CovCat { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.CovCat),"covcat","/covcats","CovCatNum",new[] {
			new ApiRowColumn("CovCatNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("Description",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DefaultPercent",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CovOrder",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("EbenefitCat",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumEbenefitCategory),
		},
			get:new ApiOperation("getCovCat","GET","/covcats/{CovCatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createCovCat","POST","/covcats","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateCovCat","PUT","/covcats/{CovCatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)));

		///<summary>A category's range of codes.</summary>
		public static ApiRowTable CovSpan { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.CovSpan),"covspan","/covspans","CovSpanNum",new[] {
			new ApiRowColumn("CovSpanNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("CovCatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("FromCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ToCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getCovSpan","GET","/covspans/{CovSpanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createCovSpan","POST","/covspans","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateCovSpan","PUT","/covspans/{CovSpanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteCovSpan","DELETE","/covspans/{CovSpanNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:null,typeResponse:null));

		///<summary>An insurance filing code.</summary>
		public static ApiRowTable InsFilingCode { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.InsFilingCode),"insfilingcode","/insfilingcodes","InsFilingCodeNum",new[] {
			new ApiRowColumn("InsFilingCodeNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("Descript",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("EclaimCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ItemOrder",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("GroupType",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ExcludeOtherCoverageOnPriClaims",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getInsFilingCode","GET","/insfilingcodes/{InsFilingCodeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createInsFilingCode","POST","/insfilingcodes","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateInsFilingCode","PUT","/insfilingcodes/{InsFilingCodeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteInsFilingCode","DELETE","/insfilingcodes/{InsFilingCodeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:null,typeResponse:null));

		///<summary>A filing code's subtype.</summary>
		public static ApiRowTable InsFilingCodeSubtype { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.InsFilingCodeSubtype),"insfilingcodesubtype","/insfilingcodesubtypes","InsFilingCodeSubtypeNum",new[] {
			new ApiRowColumn("InsFilingCodeSubtypeNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("InsFilingCodeNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Descript",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getInsFilingCodeSubtype","GET","/insfilingcodesubtypes/{InsFilingCodeSubtypeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createInsFilingCodeSubtype","POST","/insfilingcodesubtypes","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateInsFilingCodeSubtype","PUT","/insfilingcodesubtypes/{InsFilingCodeSubtypeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteInsFilingCodeSubtype","DELETE","/insfilingcodesubtypes/{InsFilingCodeSubtypeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:null,typeResponse:null));

		///<summary>A payer's electronic ID.</summary>
		public static ApiRowTable ElectID { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.ElectID),"electid","/electids","ElectIDNum",new[] {
			new ApiRowColumn("ElectIDNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PayorID",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CarrierName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsMedicaid",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProviderTypes",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Comments",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getElectID","GET","/electids/{ElectIDNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createElectID","POST","/electids","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateElectID","PUT","/electids/{ElectIDNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			notServed:new Dictionary<string,string> { ["CommBridge"]="set by the payer lists of a connection (upsertElectIDs)",["Attributes"]="set by the payer lists of a connection (upsertElectIDs)" });

		///<summary>Insurance a patient entered, waiting for staff.</summary>
		public static ApiRowTable InsPending { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.InsPending),"inspending","/inspendings","InsPendingNum",new[] {
			new ApiRowColumn("InsPendingNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("PatNumSubscriber",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Ordinal",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Relationship",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumRelat),
			new ApiRowColumn("GroupNum",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("GroupName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Employer",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SubscriberID",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Phone",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CarrierName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getInsPending","GET","/inspendings/{InsPendingNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createInsPending","POST","/inspendings","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateInsPending","PUT","/inspendings/{InsPendingNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteInsPending","DELETE","/inspendings/{InsPendingNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsPlanEdit",typeRequest:null,typeResponse:null));

		///<summary>The verification of a plan's benefits or a patient's coverage.</summary>
		public static ApiRowTable InsVerify { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.InsVerify),"insverify","/insverifies","InsVerifyNum",new[] {
			new ApiRowColumn("InsVerifyNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("DateLastVerified",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("UserNum",ApiRowKind.Key,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("VerifyType",ApiRowKind.Enum,ApiRowUse.None,apiRowEnum:_enumVerifyTypes),
			new ApiRowColumn("FKey",ApiRowKind.Whole,ApiRowUse.None),
			new ApiRowColumn("DefNum",ApiRowKind.Key,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateLastAssigned",ApiRowKind.DateTime,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("DateTimeEntry",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("HoursAvailableForVerification",ApiRowKind.Number,ApiRowUse.None),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getInsVerify","GET","/insverifies/{InsVerifyNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"InsuranceVerification,InsPlanVerifyList",typeRequest:null,typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateInsVerify","PUT","/insverifies/{InsVerifyNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"InsuranceVerification",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			notServed:new Dictionary<string,string> { ["SecurityHash"]="the hash is no longer checked; no window changes it" });

		///<summary>A field of a claim form, saved with its form (ClaimFormCalls).</summary>
		public static ApiRowTable ClaimFormItem { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.ClaimFormItem),"claimformitem","/claimformitems","ClaimFormItemNum",new[] {
			new ApiRowColumn("ClaimFormItemNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("ClaimFormNum",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ImageFileName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FieldName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FormatString",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("XPos",ApiRowKind.Number,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("YPos",ApiRowKind.Number,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Width",ApiRowKind.Number,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Height",ApiRowKind.Number,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getClaimFormItem","GET","/claimformitems/{ClaimFormItemNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createClaimFormItem","POST","/claimformitems","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateClaimFormItem","PUT","/claimformitems/{ClaimFormItemNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteClaimFormItem","DELETE","/claimformitems/{ClaimFormItemNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:null,typeResponse:null));

		///<summary>A claim form.</summary>
		public static ApiRowTable ClaimForm { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.ClaimForm),"claimform","/claimforms","ClaimFormNum",new[] {
			new ApiRowColumn("ClaimFormNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("Description",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.None),
			new ApiRowColumn("FontName",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("FontSize",ApiRowKind.Number,ApiRowUse.None),
			new ApiRowColumn("UniqueID",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("PrintImages",ApiRowKind.YesNo,ApiRowUse.None),
			new ApiRowColumn("OffsetX",ApiRowKind.Whole,ApiRowUse.None),
			new ApiRowColumn("OffsetY",ApiRowKind.Whole,ApiRowUse.None),
			new ApiRowColumn("Width",ApiRowKind.Whole,ApiRowUse.None),
			new ApiRowColumn("Height",ApiRowKind.Whole,ApiRowUse.None),
		},
			get:new ApiOperation("getClaimForm","GET","/claimforms/{ClaimFormNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteClaimForm","DELETE","/claimforms/{ClaimFormNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"Setup",typeRequest:null,typeResponse:null));

		public static IReadOnlyList<ApiRowTable> All { get; }=new[] { InsPlan,InsSub,PatPlan,Benefit,SubstitutionLink,Carrier,Fee,FeeSched,FeeSchedGroup,FeeSchedNote,DiscountPlan,DiscountPlanSub,CovCat,CovSpan,InsFilingCode,InsFilingCodeSubtype,ElectID,InsPending,InsVerify,ClaimFormItem,ClaimForm };

		public static ApiRowTable Get(Type typeRow) {
			return All.First(x => x.TypeRow==typeRow);
		}
	}
}
