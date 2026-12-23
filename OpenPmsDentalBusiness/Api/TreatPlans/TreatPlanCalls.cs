// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, sections 5 and 7): what the saves of treatment plans through the OpenPMS API share: whether the area is routed,
// a plan read with its ETag, one save with its Idempotency-Key kept until an answer came, and a refusal in words for the user.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	///<summary>The area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class TreatPlanCalls {
		///<summary>What a refusal calls what someone else changed.</summary>
		public const string What="treatment plan";
		public const string CodePlanSigned="plan_signed";
		public const string CodeNotPlanned="not_planned";

		#region Whether the area is routed
		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return ApiRouting.IsRouted(ApiArea.TreatmentPlans);
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API: for a window that opens, and for what is not a save.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.TreatmentPlans)
				: ApiRouting.AreasInThisBuild.Contains(ApiArea.TreatmentPlans);
		}

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API, so it stops and names itself.</summary>
		public static void CheckDirect(string method) {
			if(IsOn()) {
				throw new InvalidOperationException(method+" writes the database, and treatment plans are saved through the OpenPMS API.");
			}
		}
		#endregion Whether the area is routed

		#region Calls
		public static ApiSession GetSession() {
			IsRouted();//throws when the API cannot be used
			return SetupListCalls.GetSession();
		}

		///<summary>The plan as it is stored now, with its ETag.</summary>
		public static (TreatPlan treatPlan,string eTag) Read(long treatPlanNum) {
			ApiOperation apiOperation=TreatPlanTables.TreatPlan.Get!;
			ApiResponse<JsonObject> apiResponse=GetSession().Send<JsonObject>(new ApiCall(apiOperation) { PathValues=SetupListCalls.Path("TreatPlanNum",treatPlanNum) });
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			return (ToPlan(apiResponse.Value!,apiOperation),apiResponse.ETag);
		}

		public static TreatPlan ToPlan(JsonObject jsonObject,ApiOperation apiOperation) {
			return (TreatPlan)ApiRowValues.FromJson(TreatPlanTables.TreatPlan,jsonObject,apiOperation.OperationId);
		}

		///<summary>One save. saved: what the program saves (a window's plan), with which the save's Idempotency-Key is kept while no answer came, so that Save pressed
		///again does nothing twice. treatPlanNum: the plan in the path, 0 for none. funcReadETag: reads the ETag of what is saved, and throws when someone else
		///changed it since; called unless the same save is sent again. isCreating: a new record: the key of a try without an answer goes with it, also when it was
		///changed since. actionComplete: puts into the body what is made anew each time (a PDF), so that it does not make the same save another one.</summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,JsonObject body,long treatPlanNum=0,Func<string>? funcReadETag=null,bool isCreating=false,
			Action<JsonObject>? actionComplete=null,TimeSpan? timeout=null) where T:class
		{
			ApiSession apiSession=GetSession();
			string signature=apiOperation.OperationId+" "+ProcedureCalls.ToText(treatPlanNum)+" "+body.ToJsonString();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				string eTag=funcReadETag?.Invoke()??"";
				actionComplete?.Invoke(body);
				apiKeptSave=new ApiKeptSave(signature,eTag,body,isCreating ? apiKeptSave?.IdempotencyKey : null);
			}
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=treatPlanNum==0 ? null : SetupListCalls.Path("TreatPlanNum",treatPlanNum),Body=apiKeptSave.Body };
			if(apiKeptSave.ETag!="") {
				apiCall.IfMatch=apiKeptSave.ETag;
			}
			if(timeout!=null) {
				apiCall.Timeout=timeout;
			}
			try {
				ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
				apiSession.KeptSaves.Forget(saved);
				return apiResponse;
			}
			catch(ApiPreconditionFailedException ex) {//changed between the read and the save
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,What);
			}
		}
		#endregion Calls

		#region Refusals
		///<summary>A refusal with the program's own message, made here: nothing was sent.</summary>
		internal static ApiException MakeRefused(ApiOperation apiOperation,string code,string message) {
			ApiException apiException=new ApiException(apiOperation.OperationId,409,code,"",message);
			ApiLog.Write("MA-ROUTE-TP: "+apiException.ToLogLine());
			return apiException;
		}

		///<summary>A refusal in words for the user: the program's own words, which the API gives, else the problem's title.</summary>
		public static string GetUserText(ApiException apiException) {
			if(apiException.Code==CodeNotPlanned) {
				//The API names the procedure by its number, which says nothing to staff.
				return Lans.g("FormTreatPlanCurEdit","A procedure on this plan was completed or deleted while the plan was open here, so nothing was saved. Close this window and "
					+"open the plan again.");
			}
			if(apiException.OperationId==ApiOperations.SaveTreatPlan.OperationId && apiException.FieldErrors.Any(x => x.Code=="not_found")) {
				//The same for a procedure of Save TP: the API answers its place in the list.
				return Lans.g("ControlTreat","A procedure of this plan was deleted meanwhile, so the plan was not saved. It is shown now as it is: save it again.");
			}
			return ProcedureCalls.GetUserText(apiException);
		}

		///<summary>What the user is shown of an exception: a refusal of the API in its words, else its message.</summary>
		public static string GetTextShown(Exception ex) {
			ApiException? apiException=ex as ApiException??ex.InnerException as ApiException;
			return apiException==null ? ex.Message : GetUserText(apiException);
		}
		#endregion Refusals
	}
}
