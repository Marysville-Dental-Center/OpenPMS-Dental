// Whether the user may use an operation of the OpenPMS API, by the permission that the specification names for it: for what a window offers before it asks. The server decides in any case.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness.Api {
	public static class OperationRights {
		///<summary>Any one of them is enough. Without those that this version of the program doesn't know.</summary>
		public static List<EnumPermType> GetPermissions(ApiOperation apiOperation) {
			List<EnumPermType> listEnumPermTypes=new List<EnumPermType>();
			foreach(string name in apiOperation.Permission.Split(',')) {
				if(WorkflowAccess.TryGetPermission(name.Trim(),out EnumPermType enumPermType)) {
					listEnumPermTypes.Add(enumPermType);
				}
			}
			return listEnumPermTypes;
		}

		///<summary>The operation names no permission, or the user holds one of those it names. Shows nothing. funcHasPermission: null for the signed-in user.</summary>
		public static bool IsAllowed(ApiOperation apiOperation,Func<EnumPermType,bool>? funcHasPermission=null) {
			return apiOperation.Permission=="" || GetPermissions(apiOperation).Exists(x => funcHasPermission==null ? Security.IsAuthorized(x,true) : funcHasPermission(x));
		}

		///<summary>As staff know them: "Claim Send or Claim View".</summary>
		public static string GetNames(ApiOperation apiOperation) {
			return string.Join(" "+Lans.g("OperationRights","or")+" ",GetPermissions(apiOperation).Select(x => x==EnumPermType.Setup ? "Setup" : GroupPermissions.GetDesc(x)));
		}
	}
}
