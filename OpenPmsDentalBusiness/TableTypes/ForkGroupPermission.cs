// The program's own permission grants (docs/specs/fork-rows.md, package FORK-ROWS): one grant of one of the program's permissions (EnumPermType
// 10000 and up). A fork table; Open Dental has no such table.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness {
	///<summary>A grant of one of the program's own permissions (forkgrouppermission): a row means what a grouppermission row means, a group's grant,
	///limited by NewerDate or NewerDays where the permission takes dates and to one item by FKey. Used only inside GroupPermissions, which converts
	///each row to a GroupPermission (GroupPermNum = ForkGroupPermNum) and writes a GroupPermission whose PermType is one of the program's values
	///(ForkEnums.IsForkOnly) here; everything else works with GroupPermission objects.</summary>
	[Serializable]
	[CrudTable(IsSynchable=true)]
	public class ForkGroupPermission:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long ForkGroupPermNum;
		///<summary>Only granted permission if newer than this date. Can be Minimum (01-01-0001) to always grant permission.</summary>
		public DateTime NewerDate;
		///<summary>Can be 0 to always grant permission. Otherwise, only granted permission if item is newer than the given number of days.</summary>
		public int NewerDays;
		///<summary>FK to usergroup.UserGroupNum. The user group for which this permission is granted.</summary>
		public long UserGroupNum;
		///<summary>Enum:EnumPermType One of the program's own permissions: 10000 and up, never one of Open Dental's.</summary>
		public EnumPermType PermType;
		///<summary>Generic foreign key to any other table, as in grouppermission.</summary>
		public long FKey;

		///<summary></summary>
		public ForkGroupPermission Copy() {
			return (ForkGroupPermission)this.MemberwiseClone();
		}

		///<summary>The grant as a GroupPermission, its GroupPermNum this row's key.</summary>
		public GroupPermission ToGroupPermission() {
			return new GroupPermission {
				GroupPermNum=ForkGroupPermNum,
				NewerDate=NewerDate,
				NewerDays=NewerDays,
				UserGroupNum=UserGroupNum,
				PermType=PermType,
				FKey=FKey,
			};
		}

		///<summary>The row of a GroupPermission of one of the program's permissions, its ForkGroupPermNum the GroupPermission's key.</summary>
		public static ForkGroupPermission FromGroupPermission(GroupPermission groupPermission) {
			return new ForkGroupPermission {
				ForkGroupPermNum=groupPermission.GroupPermNum,
				NewerDate=groupPermission.NewerDate,
				NewerDays=groupPermission.NewerDays,
				UserGroupNum=groupPermission.UserGroupNum,
				PermType=groupPermission.PermType,
				FKey=groupPermission.FKey,
			};
		}
	}
}
