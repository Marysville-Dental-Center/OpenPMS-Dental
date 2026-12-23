// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, section 6): the rows of the treatment plans area, described as tools/api-client/rows.txt describes the plain
// tables (docs/specs/api-rows.md, section 2). They are to move there: from the specification at 720d4db.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	public static class TreatPlanTables {
		private static readonly ApiRowEnum _enumTreatPlanStatus=new ApiRowEnum("TreatPlanStatus",("Saved",0),("Active",1),("Inactive",2));
		private static readonly ApiRowEnum _enumTreatPlanType=new ApiRowEnum("TreatPlanType",("Insurance",0),("Discount",1));

		///<summary>A treatment plan. Never saved as a plain row: its description turns what a save changes into the request, and an answer into the row. Update: what
		///Edit Treatment Plan changes of a saved plan.</summary>
		public static ApiRowTable TreatPlan { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.TreatPlan),"treatplan","/treatplans","TreatPlanNum",new[] {
			new ApiRowColumn("TreatPlanNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("DateTP",ApiRowKind.Date,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Heading",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Signature",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("SigIsTopaz",ApiRowKind.YesNo,ApiRowUse.None),
			new ApiRowColumn("ResponsParty",ApiRowKind.Key,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DocNum",ApiRowKind.Key,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("TPStatus",ApiRowKind.Enum,ApiRowUse.None,apiRowEnum:_enumTreatPlanStatus),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("UserNumPresenter",ApiRowKind.Key,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("TPType",ApiRowKind.Enum,ApiRowUse.Create,apiRowEnum:_enumTreatPlanType),
			new ApiRowColumn("SignaturePractice",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("DateTSigned",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DateTPracticeSigned",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SignatureText",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("SignaturePracticeText",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("MobileAppDeviceNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
		},
			get:Read("getTreatPlan","/treatplans/{TreatPlanNum}"));

		///<summary>A row of a saved plan: changed and deleted one by one in its own window, made with its plan.</summary>
		public static ApiRowTable ProcTP { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.ProcTP),"proctp","/proctps","ProcTPNum",new[] {
			new ApiRowColumn("ProcTPNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("TreatPlanNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("ProcNumOrig",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("ItemOrder",ApiRowKind.Whole,ApiRowUse.None),
			new ApiRowColumn("Priority",ApiRowKind.Key,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ToothNumTP",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("Surf",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("ProcCode",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("Descript",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("FeeAmt",ApiRowKind.Money,ApiRowUse.Update),
			new ApiRowColumn("PriInsAmt",ApiRowKind.Money,ApiRowUse.Update),
			new ApiRowColumn("SecInsAmt",ApiRowKind.Money,ApiRowUse.Update),
			new ApiRowColumn("PatAmt",ApiRowKind.Money,ApiRowUse.Update),
			new ApiRowColumn("Discount",ApiRowKind.Money,ApiRowUse.Update),
			new ApiRowColumn("Prognosis",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("Dx",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("ProcAbbr",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("FeeAllowed",ApiRowKind.Money,ApiRowUse.Update),
			new ApiRowColumn("TaxAmt",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("ProvNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DateTP",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("ClinicNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("CatPercUCR",ApiRowKind.Money,ApiRowUse.None),
		},
			get:Read("getProcTP","/proctps/{ProcTPNum}"),
			update:new ApiOperation("updateProcTP","PUT","/proctps/{ProcTPNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,permission:"TreatPlanEdit",typeRequest:typeof(ProcTPUpdate),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteProcTP","DELETE","/proctps/{ProcTPNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,permission:"TreatPlanEdit",typeRequest:null,typeResponse:null));

		private static ApiOperation Read(string operationId,string path) {
			return new ApiOperation(operationId,"GET",path,"1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"TPModule",typeRequest:null,typeResponse:typeof(JsonObject));
		}
	}
}
