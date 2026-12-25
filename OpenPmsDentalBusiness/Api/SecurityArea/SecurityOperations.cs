// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, sections 5 and 7.1): the operations of users, user groups, their permissions and a user's own settings, and the feature
// under which the API lists the area.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	public static class SecurityOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API saves everything of users, user groups, permissions, providers and clinics.</summary>
		public const string ResourcePath="/userods";
		public const string FeatureSecurityArea="SecurityArea";

		private static readonly ApiOperation[] _arrayOperations=new[] {
			//users
			ApiOperations.GetUserodWhole,ApiOperations.SaveUserod,ApiOperations.CopyUserod,ApiOperations.UnlockUserod,ApiOperations.SetUserodBadgeId,ApiOperations.SetUserodInboxes,
			ApiOperations.CreateProviderUsers,ApiOperations.SetUserodPasswordHash,
			//user groups and their permissions
			ApiOperations.GetUserGroup,ApiOperations.CreateUserGroup,ApiOperations.UpdateUserGroup,ApiOperations.DeleteUserGroup,ApiOperations.SetDentalSchoolUserGroup,
			ApiOperations.ListGroupPermissions,ApiOperations.SetUserGroupPermissions,ApiOperations.SetItemPermissions,
			//a user's own settings
			ApiOperations.SetUserOdPrefs,
			//providers, clinics, old Audit Trail entries, SSH host keys, replication servers and the maintenance checks come here with the second half (docs/port-notes/MA-ROUTE-SECURITY.md)
		};

		///<summary>The operations the area's saves use; the server must list them all.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Select(x => x.OperationId).Distinct().ToArray();

		private static readonly HashSet<string> _hashSetOperationIds=new HashSet<string>(OperationIds,StringComparer.Ordinal);

		///<summary>Whether a refusal of the operation says why in the problem's detail, in the program's words, which are then shown to the user.</summary>
		public static bool IsDetailForUser(string operationId) {
			return _hashSetOperationIds.Contains(operationId);
		}
	}
}
