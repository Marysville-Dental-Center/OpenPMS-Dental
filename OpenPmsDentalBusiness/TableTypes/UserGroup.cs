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
		///<summary>FK to usergroup.UserGroupNum.  The user group num within the Central Manager database.  Only editable via CEMT.  Can change when CEMT syncs.</summary>
		public long UserGroupNumCEMT {
			get { return GetIfKnown(_userGroupNumCEMT,nameof(UserGroupNumCEMT)); }
			set { _userGroupNumCEMT=value; }
		}
		[ColumnField(nameof(UserGroupNumCEMT))]
		private long _userGroupNumCEMT;
		///<summary>Whether the Central Manager keeps this user group. The OpenPMS API says only this, never the number, which none but the Central Manager needs.</summary>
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













