using System;

namespace OpenPmsDentalBusiness{

	///<summary>A group of users.  Security permissions are determined by the usergroup of a user.</summary>
	[Serializable]
	public class UserGroup:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long UserGroupNum;
		///<summary>.</summary>
		public string Description;
		///<summary>FK to usergroup.UserGroupNum.  Of a group that a Central Manager once put into this database: the number there. Such a group is one like all others
		///(docs/specs/central-manager-removal.md).</summary>
		public long UserGroupNumCEMT {
			get { return GetIfKnown(_userGroupNumCEMT,nameof(UserGroupNumCEMT)); }
			set { _userGroupNumCEMT=value; }
		}
		[ColumnField(nameof(UserGroupNumCEMT))]
		private long _userGroupNumCEMT;
		///<summary>Whether UserGroupNumCEMT is set, which is all that the OpenPMS API says of it. Nothing asks for it.</summary>
		[CrudColumn(IsNotDbColumn=true)]
		public bool IsFromCentralManager {
			get { return _isFromCentralManager??UserGroupNumCEMT!=0; }
		}
		[ColumnField(nameof(IsFromCentralManager))]
		private bool? _isFromCentralManager;

		///<summary></summary>
		public UserGroup Copy(){
			return (UserGroup)this.MemberwiseClone();//also what the row came without (TableBase.GetIfKnown)
		}

		

	}
 
	

	
}













