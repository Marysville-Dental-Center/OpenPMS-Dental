// OS-OPTOUT (with OS-EMAIL; OpenPMS-Dental-API 4a16456, OpenPMS-Dental-API-Service docs/comm-optouts-area.md, section 10): the chart's
// communication opt-outs through the OpenPMS API, its one writer (feature CommOptOutArea on /patients). Edit Patient's "Exclude from" box reads
// getPatientCommOptOuts and saves with updatePatientCommOptOuts; Statements is never offered (the owner, 2026-12-12: statements cannot be opted
// out of).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>A patient's opt-outs as Edit Patient shows them: Text and Email each opted out of everything (All) or not, and what the API
	///returned, with its ETag for the save.</summary>
	public sealed class PatientCommOptOutsState {
		public long PatNum;
		public List<string> ListText=new List<string>();
		public List<string> ListEmail=new List<string>();
		public string ETag="";

		public bool IsTextAll {
			get {
				return ListText.Contains(PatientCommOptOutsApi.KindAll);
			}
		}

		public bool IsEmailAll {
			get {
				return ListEmail.Contains(PatientCommOptOutsApi.KindAll);
			}
		}
	}

	///<summary>The two operations and Edit Patient's rule. Throws ApiException (ApiPreconditionFailedException when the opt-outs changed since they
	///were read).</summary>
	public static class PatientCommOptOutsApi {
		public const string ResourcePath="/patients";
		public const string FeatureCommOptOutArea="CommOptOutArea";
		public const string KindAll="All";
		///<summary>422: a list named Statements, which is never optional.</summary>
		public const string CodeStatementsNotOptional="statements_not_optional";

		///<summary>Every operation the area needs.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=new[] {
			ApiOperations.GetPatientCommOptOuts.OperationId,
			ApiOperations.UpdatePatientCommOptOuts.OperationId,
		};

		///<summary>Tests only: the session the calls go through (one to the fake API). Null in the program, which uses ApiConnection's.</summary>
		public static Func<ApiSession>? FuncGetSessionOverride { get; set; }

		private static ApiSession GetSession() {
			return (FuncGetSessionOverride??ApiConnection.GetSession)();
		}

		private static Dictionary<string,long> Path(long patNum) {
			return new Dictionary<string,long> { { "PatNum",patNum } };
		}

		public static PatientCommOptOutsState Get(long patNum) {
			ApiResponse<PatientCommOptOuts> apiResponse=GetSession().Send<PatientCommOptOuts>(new ApiCall(ApiOperations.GetPatientCommOptOuts) {
				PathValues=Path(patNum) });
			return ToState(patNum,apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>The save of Edit Patient's box: only the modes whose state changed since the box was filled, so a patient's own choices of kinds
		///(the portal's, the unsubscribe link's) stay as they are unless staff change that mode. Null when nothing changed (no call).</summary>
		public static PatientCommOptOutsUpdate? MakeUpdate(PatientCommOptOutsState state,bool isTextAll,bool isEmailAll) {
			PatientCommOptOutsUpdate patientCommOptOutsUpdate=new PatientCommOptOutsUpdate();
			if(isTextAll!=state.IsTextAll) {
				patientCommOptOutsUpdate.Text=isTextAll ? new List<string> { KindAll } : new List<string>();
			}
			if(isEmailAll!=state.IsEmailAll) {
				patientCommOptOutsUpdate.Email=isEmailAll ? new List<string> { KindAll } : new List<string>();
			}
			if(patientCommOptOutsUpdate.Text==null && patientCommOptOutsUpdate.Email==null) {
				return null;
			}
			return patientCommOptOutsUpdate;
		}

		///<summary>updatePatientCommOptOuts with If-Match the state's ETag. Returns the new state.</summary>
		public static PatientCommOptOutsState Update(PatientCommOptOutsState state,PatientCommOptOutsUpdate patientCommOptOutsUpdate) {
			ApiResponse<PatientCommOptOuts> apiResponse=GetSession().Send<PatientCommOptOuts>(new ApiCall(ApiOperations.UpdatePatientCommOptOuts) {
				PathValues=Path(state.PatNum),
				IfMatch=state.ETag,
				Body=patientCommOptOutsUpdate,
			});
			return ToState(state.PatNum,apiResponse.Value!,apiResponse.ETag);
		}

		public static PatientCommOptOutsState ToState(long patNum,PatientCommOptOuts patientCommOptOuts,string eTag) {
			return new PatientCommOptOutsState {
				PatNum=patNum,
				ListText=(patientCommOptOuts.Text??new List<string>()).ToList(),
				ListEmail=(patientCommOptOuts.Email??new List<string>()).ToList(),
				ETag=eTag??"",
			};
		}

		///<summary>The words Edit Patient shows when another computer changed the opt-outs since the window opened; the box is filled again.</summary>
		public static string GetChangedText() {
			return Lans.g("CommOptOuts","The patient's communication opt-outs were changed on another computer while this window was open. The "
				+"\"Exclude from\" box now shows them; check it and click OK again.");
		}
	}
}
