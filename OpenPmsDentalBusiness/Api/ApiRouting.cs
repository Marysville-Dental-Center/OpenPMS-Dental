// The areas of the program that can move to the OpenPMS API, whether one is routed, and what a server's capabilities serve. Package API-0
// (docs/specs/openpms-api-mode.md, sections 3.1 and 3.11): no area yet.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The areas this build has adapters for, one value per area (3.1). None yet: the package that routes the first area adds its value, its
	///operations to ApiRouting.GetOperationIds and its office-wide preference.</summary>
	public enum ApiArea {
	}

	///<summary>Whether a business method's area goes to the API (3.1): this build has the area's adapters, the server lists every operation they use, and
	///the office turned the area on. In API-0 no area exists, so IsRouted is false for every value and every business method runs as before.</summary>
	public static class ApiRouting {
		///<summary>The areas this build has, in their order. Empty in API-0.</summary>
		public static IReadOnlyList<ApiArea> AreasInThisBuild { get; }=Array.Empty<ApiArea>();

		///<summary>False: no area is routed in this build (3.11).</summary>
		public static bool IsRouted(ApiArea apiArea) {
			return false;
		}

		///<summary>The operationIds the area's adapters use; the server must list them all for the area to be served. Empty for an area this build does
		///not have.</summary>
		public static IReadOnlyList<string> GetOperationIds(ApiArea apiArea) {
			return Array.Empty<string>();
		}

		///<summary>The areas of this build whose every operation the capabilities list in an enabled part. Empty in API-0.</summary>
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
