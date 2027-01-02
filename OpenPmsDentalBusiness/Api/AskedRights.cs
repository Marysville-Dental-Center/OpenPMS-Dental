// Operations that began to ask for a permission with a later server: their button is closed by the permission that the specification names, but only where the server asks for it. An earlier server
// takes the operation from everybody, and the button works as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api {
	public static class AskedRights {
		///<summary>The name that the capabilities list at the operation's path where the server asks.</summary>
		public const string FEATURE="AsksPermission";

		///<summary>The server asks for a permission, and the user holds none that would do. False too when it is not known whether the server asks: its refusal says it then. funcHasPermission: null for the
		///signed-in user, by the permissions this computer has in memory: no window waits. One that is limited by date counts as held, because the server looks at the date.</summary>
		public static bool IsClosed(ApiOperation apiOperation,SystemCapabilities? systemCapabilities,Func<EnumPermType,bool>? funcHasPermission=null) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,apiOperation.PathTemplate,FEATURE)
				&& apiOperation.Permission!="" && !OperationRights.GetPermissions(apiOperation).Exists(x => funcHasPermission?.Invoke(x)??(Security.CurUser!=null && GroupPermissions.HasPermission(Security.CurUser,x,0)));
		}

		///<summary>For tests of a window: instead of the server's capabilities and the signed-in user.</summary>
		public static Func<ApiOperation,bool>? FuncIsClosedOverride { get; set; }

		///<summary>The same of the connected server.</summary>
		public static bool IsClosed(ApiOperation apiOperation) {
			return FuncIsClosedOverride!=null ? FuncIsClosedOverride(apiOperation) : IsClosed(apiOperation,ApiConnection.GetCapabilities());
		}

		///<summary>As Security.IsAuthorized says it.</summary>
		public static string GetText(ApiOperation apiOperation) {
			return Lans.g("Security","Not authorized for")+"\r\n"+OperationRights.GetNames(apiOperation);
		}
	}
}
