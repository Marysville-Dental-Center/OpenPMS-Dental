// The areas of the program that can move to the OpenPMS API, whether one is routed, and what a server's capabilities serve. Package API-0
// (docs/specs/openpms-api-mode.md, sections 3.1 and 3.11); the first area, routine maintenance, and its switch, start-up check and fail-fast:
// MAINT-API-1 (docs/specs/maintenance-api.md, section 5).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The areas this build has adapters for, one value per area (3.1), each with its operations (ApiRouting.GetOperationIds) and its
	///office-wide switch (ApiAreaSwitches). A value's name is part of its switch's key: never rename one.</summary>
	public enum ApiArea {
		///<summary>Routine maintenance: maintitem, maintstep, maintfield, maintrecord, maintrecordvalue (docs/specs/maintenance-api.md).</summary>
		Maintenance,
	}

	///<summary>Whether a business method's area goes to the API (3.1): the office turned the area on (ApiAreaSwitches, read when the workstation
	///started), and then the server must serve every operation the area's adapters use. An area turned on but not served, or with the API down,
	///is unavailable (ApiAreaUnavailableException): it is never written directly instead, so each table keeps one writer.</summary>
	public static class ApiRouting {
		///<summary>The areas this build has, in their order.</summary>
		public static IReadOnlyList<ApiArea> AreasInThisBuild { get; }=new[] { ApiArea.Maintenance };

		///<summary>The operations of routine maintenance: the specification's Equipment Maintenance part, all 26 (docs/specs/maintenance-api.md,
		///section 3; OpenPMS-Dental-API 69f9d67). Until the server lists all of them, maintenance is not served.</summary>
		private static readonly string[] _arrayOperationsMaintenance=new[] {
			"listMaintFields","createMaintField","getMaintField","updateMaintField","deleteMaintField",
			"listMaintItems","createMaintItem","getMaintItem","updateMaintItem","deleteMaintItem",
			"listMaintRecords","createMaintRecord","getMaintRecord","correctMaintRecord",
			"listMaintRecordValues","getMaintRecordValue",
			"listMaintSteps","createMaintStep","getMaintStep","updateMaintStep","deleteMaintStep",
			"createMaintItemSetup","saveMaintItemSetup","getMaintWorkDays","getMaintWorkDaySettings","updateMaintWorkDaySettings",
		};

		///<summary>Whether the business methods of the area go to the API on this workstation: false when the office has not turned it on (as read
		///at start-up); true when it is on and this sign-in's server serves it. Throws ApiAreaUnavailableException when it is on but cannot be used
		///(not served, the API down, or down a moment ago: ApiFailFast), and ApiConfigurationException when this computer has no address or no
		///user is signed in. Never false for an area that is on.</summary>
		public static bool IsRouted(ApiArea apiArea) {
			if(FuncIsRoutedOverride!=null) {
				return FuncIsRoutedOverride(apiArea);
			}
			return IsRouted(apiArea,ApiConnection.GetAreaSwitches(),ApiConnection.GetCapabilitiesOpening,ApiConnection.FailFast,
				ApiConnection.GetAddressText());
		}

		///<summary>Tests only: decides IsRouted instead of the switches and the server, so a test runs the business methods against the fake API
		///without a database (any direct database access then fails, which is the write guard of docs/specs/maintenance-api.md, section 5). Null in
		///the program.</summary>
		public static Func<ApiArea,bool>? FuncIsRoutedOverride { get; set; }

		///<summary>IsRouted with its inputs, for the tests: funcGetCapabilities opens the session when needed and returns what the server serves
		///(null when they could not be read); it throws ApiException when the API cannot be reached.</summary>
		public static bool IsRouted(ApiArea apiArea,ApiAreaSwitches apiAreaSwitches,Func<SystemCapabilities?> funcGetCapabilities,ApiFailFast apiFailFast,
			string addressText)
		{
			if(!apiAreaSwitches.IsOn(apiArea)) {
				return false;
			}
			if(apiFailFast.IsFailing()) {
				throw ApiAreaUnavailableException.MakeNotAnswering(apiArea,addressText);
			}
			SystemCapabilities? systemCapabilities;
			try {
				systemCapabilities=funcGetCapabilities();
			}
			catch(ApiConfigurationException) {
				throw;
			}
			catch(ApiException ex) when(ex.Status==0 && ex.Code!="signed_out") {//No answer came.
				apiFailFast.NoteFailure();
				throw ApiAreaUnavailableException.MakeNotAnswering(apiArea,addressText,ex);
			}
			if(systemCapabilities==null || !IsApiVersionSupported(systemCapabilities.ApiVersion) || !IsServed(systemCapabilities,GetOperationIds(apiArea))) {
				throw ApiAreaUnavailableException.MakeNotServed(apiArea);
			}
			apiFailFast.NoteSuccess();
			return true;
		}

		///<summary>How staff read the area's name in a sentence.</summary>
		public static string GetAreaText(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.Maintenance:
					return "maintenance";
				default:
					return apiArea.ToString();
			}
		}

		///<summary>The operationIds the area's adapters use; the server must list them all for the area to be served. Empty for an area this build does
		///not have.</summary>
		public static IReadOnlyList<string> GetOperationIds(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.Maintenance:
					return _arrayOperationsMaintenance;
				default:
					return Array.Empty<string>();
			}
		}

		///<summary>The areas of this build whose every operation the capabilities list in an enabled part.</summary>
		public static List<ApiArea> GetAreasServed(SystemCapabilities systemCapabilities) {
			return AreasInThisBuild.Where(x => IsServed(systemCapabilities,GetOperationIds(x))).ToList();
		}

		///<summary>Whether the server serves a feature that uses these operations (3.1): every one listed by a resource of a part that is not turned off.
		///A resource that lists no Operations serves none; an empty list of operations is not served. For the areas and for the API-owned features
		///(Front Desk Devices, Workflow Alerts) alike.</summary>
		public static bool IsServed(SystemCapabilities systemCapabilities,IReadOnlyCollection<string> operationIds) {
			if(operationIds.Count==0) {
				return false;
			}
			HashSet<string> hashSetOperations=GetOperationsListed(systemCapabilities);
			return operationIds.All(x => hashSetOperations.Contains(x));
		}

		///<summary>Every operationId the capabilities list, in the parts that are not turned off.</summary>
		public static HashSet<string> GetOperationsListed(SystemCapabilities systemCapabilities) {
			HashSet<string> hashSetOperations=new HashSet<string>(StringComparer.Ordinal);
			foreach(SystemPart systemPart in systemCapabilities.Parts) {
				if(systemPart.Enabled==false) {
					continue;
				}
				foreach(SystemPartResourcesItem systemPartResourcesItem in systemPart.Resources) {
					foreach(string operationId in systemPartResourcesItem.Operations??new List<string>()) {
						hashSetOperations.Add(operationId);
					}
				}
			}
			return hashSetOperations;
		}

		///<summary>Whether this build can use a server that implements the specification version apiVersion: the same major version (the base path
		///is api/v1; within v1 changes are additive only).</summary>
		public static bool IsApiVersionSupported(string? apiVersion) {
			string version=(apiVersion??"").Trim();
			int indexDot=version.IndexOf('.');
			string major=indexDot<0 ? version : version.Substring(0,indexDot);
			return major=="1";
		}
	}
}
