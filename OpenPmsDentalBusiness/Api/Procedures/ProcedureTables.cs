// MA-ROUTE-PROC (docs/specs/api-procedures.md): the rows of procedures, procedure codes, their notes and code groups, described as tools/api-client/rows.txt
// describes the plain tables (docs/specs/api-rows.md, section 2). They are to move there: made by the same generator from the pinned specification, b6429d1.
// A procedure is never saved as a plain row (section 6): its description only turns what a save changes into the request, and an answer into the row.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class ProcedureTables {
		private static readonly ApiRowEnum _enumBypassLockStatus=new ApiRowEnum("BypassLockStatus",("NeverBypass",0),("BypassIfZero",1),("BypassAlways",2));
		private static readonly ApiRowEnum _enumEnumCodeGroupFixed=new ApiRowEnum("EnumCodeGroupFixed",("None",0),("BW",1),("PanoFMX",2),("Exam",3),("Perio",4),("Prophy",5),("SRP",6),("FMDebride",7),("Fluoride",8),("Sealant",9));
		private static readonly ApiRowEnum _enumEnumProcDrugUnit=new ApiRowEnum("EnumProcDrugUnit",("None",0),("InternationalUnit",1),("Gram",2),("Milligram",3),("Milliliter",4),("Unit",5));
		private static readonly ApiRowEnum _enumPlaceOfService=new ApiRowEnum("PlaceOfService",("Office",0),("PatientsHome",1),("InpatHospital",2),("OutpatHospital",3),("SkilledNursFac",4),("CustodialCareFacility",5),("OtherLocation",6),("MobileUnit",7),("School",8),("MilitaryTreatFac",9),("FederalHealthCenter",10),("PublicHealthClinic",11),("RuralHealthClinic",12),("EmergencyRoomHospital",13),("AmbulatorySurgicalCenter",14),("TelehealthOutsideHome",15),("TelehealthInHome",16),("OutreachSiteOrStreet",17));
		private static readonly ApiRowEnum _enumProcStat=new ApiRowEnum("ProcStat",("TP",1),("C",2),("EC",3),("EO",4),("R",5),("D",6),("Cn",7),("TPi",8));
		private static readonly ApiRowEnum _enumProcUnitQtyType=new ApiRowEnum("ProcUnitQtyType",("MultProcs",0),("MinutesAnesth",1),("ServiceUnits",2),("Days",3));
		private static readonly ApiRowEnum _enumProcUrgency=new ApiRowEnum("ProcUrgency",("Normal",0),("Emergency",1));
		private static readonly ApiRowEnum _enumSubstitutionCondition=new ApiRowEnum("SubstitutionCondition",("Always",0),("Molar",1),("SecondMolar",2),("Never",3),("Posterior",4));
		private static readonly ApiRowEnum _enumToothPaintingType=new ApiRowEnum("ToothPaintingType",("None",0),("Extraction",1),("Implant",2),("RCT",3),("PostBU",4),("FillingDark",5),("FillingLight",6),("CrownDark",7),("CrownLight",8),("BridgeDark",9),("BridgeLight",10),("DentureDark",11),("DentureLight",12),("Sealant",13),("Veneer",14),("Text",15),("RetainedRoot",16),("SpaceMaintainer",17),("TextBelow",18));
		private static readonly ApiRowEnum _enumTreatmentArea=new ApiRowEnum("TreatmentArea",("None",0),("Surf",1),("Tooth",2),("Mouth",3),("Quad",4),("Sextant",5),("Arch",6),("ToothRange",7));

		///<summary>A procedure. Its create is an entry of createProcedures, its update the Procedure of saveProcedure.</summary>
		public static ApiRowTable Procedure { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Procedure),"procedurelog","/procedurelogs","ProcNum",new[] {
			new ApiRowColumn("ProcNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("AptNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ProcDate",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ProcFee",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Surf",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ToothNum",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ToothRange",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Priority",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ProcStatus",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumProcStat),
			new ApiRowColumn("ProvNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Dx",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("PlannedAptNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("PlaceService",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumPlaceOfService),
			new ApiRowColumn("Prosthesis",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateOriginalProsth",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ClaimNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateEntryC",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("ClinicNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("MedicalCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DiagnosticCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsPrincDiag",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcNumLab",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("BillingTypeOne",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("BillingTypeTwo",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("CodeNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("CodeMod1",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CodeMod2",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CodeMod3",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CodeMod4",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("RevCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("UnitQty",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("BaseUnits",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("StartTime",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("StopTime",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateTP",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SiteNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("HideGraphics",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CanadianTypeCodes",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcTime",ApiRowKind.Time,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcTimeEnd",ApiRowKind.Time,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("Prognosis",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DrugUnit",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumEnumProcDrugUnit),
			new ApiRowColumn("DrugQty",ApiRowKind.Number,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("UnitQtyType",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumProcUnitQtyType),
			new ApiRowColumn("StatementNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("IsLocked",ApiRowKind.YesNo,ApiRowUse.None),
			new ApiRowColumn("BillingNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("RepeatChargeNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DiagnosticCode2",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DiagnosticCode3",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DiagnosticCode4",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Discount",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SnomedBodySite",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProvOrderOverride",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("IsDateProsthEst",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IcdVersion",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsCpoe",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DateComplete",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("OrderingReferralNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("TaxAmt",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("Urgency",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumProcUrgency),
			new ApiRowColumn("DiscountPlanAmt",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("NoBillIns",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getProcedure","GET","/procedurelogs/{ProcNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"ChartModule,TPModule,AccountModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			notServed:new Dictionary<string,string> { ["OldCode"]="a code of long ago, which nothing writes" });

		///<summary>A procedure code: added and changed, never deleted.</summary>
		public static ApiRowTable Code { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.ProcedureCode),"procedurecode","/procedurecodes","CodeNum",new[] {
			new ApiRowColumn("CodeNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("ProcCode",ApiRowKind.Text,ApiRowUse.Create),
			new ApiRowColumn("Descript",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("AbbrDesc",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcTime",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcCat",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("TreatArea",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumTreatmentArea),
			new ApiRowColumn("NoBillIns",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsProsth",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DefaultNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsHygiene",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("GTypeNum",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("AlternateCode1",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("MedicalCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsTaxed",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PaintType",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumToothPaintingType),
			new ApiRowColumn("GraphicColor",ApiRowKind.Colour,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("LaymanTerm",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsCanadianLab",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PreExisting",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("BaseUnits",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SubstitutionCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SubstOnlyIf",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumSubstitutionCondition),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("IsMultiVisit",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DrugNDC",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("RevenueCodeDefault",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProvNumDefault",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("CanadaTimeUnits",ApiRowKind.Number,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsRadiology",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DefaultClaimNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DefaultTPNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("BypassGlobalLock",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumBypassLockStatus),
			new ApiRowColumn("TaxCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PaintText",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("AreaAlsoToothRange",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DiagnosticCodes",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getProcedureCode","GET","/procedurecodes/{CodeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createProcedureCode","POST","/procedurecodes","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,permission:"ProcCodeEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateProcedureCode","PUT","/procedurecodes/{CodeNum}","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:true,permission:"ProcCodeEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)));

		///<summary>A provider's default note and time for a code.</summary>
		public static ApiRowTable ProcCodeNote { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.ProcCodeNote),"proccodenote","/proccodenotes","ProcCodeNoteNum",new[] {
			new ApiRowColumn("ProcCodeNoteNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("CodeNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ProvNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcTime",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcStatus",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumProcStat),
		},
			get:new ApiOperation("getProcCodeNote","GET","/proccodenotes/{ProcCodeNoteNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createProcCodeNote","POST","/proccodenotes","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,permission:"ProcCodeEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateProcCodeNote","PUT","/proccodenotes/{ProcCodeNoteNum}","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:true,permission:"ProcCodeEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteProcCodeNote","DELETE","/proccodenotes/{ProcCodeNoteNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,permission:"ProcCodeEdit",typeRequest:null,typeResponse:null));

		///<summary>A code group, saved with the whole list.</summary>
		public static ApiRowTable CodeGroup { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.CodeGroup),"codegroup","/codegroups","CodeGroupNum",new[] {
			new ApiRowColumn("CodeGroupNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("GroupName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ProcCodes",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ItemOrder",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CodeGroupFixed",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace,apiRowEnum:_enumEnumCodeGroupFixed),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ShowInAgeLimit",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ShowInFrequency",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ShowInOther",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ShowInHistory",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("HistProcCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("IsPerioFourQuads",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
		},
			get:new ApiOperation("getCodeGroup","GET","/codegroups/{CodeGroupNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createCodeGroup","POST","/codegroups","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateCodeGroup","PUT","/codegroups/{CodeGroupNum}","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:true,permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteCodeGroup","DELETE","/codegroups/{CodeGroupNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,permission:"Setup",typeRequest:null,typeResponse:null),
			getAll:new ApiOperation("getAllCodeGroups","GET","/codegroups/All","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			replaceAll:new ApiOperation("replaceCodeGroups","PUT","/codegroups","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:true,permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			placeColumn:"ItemOrder");
	}
}
