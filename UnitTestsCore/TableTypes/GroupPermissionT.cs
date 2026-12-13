using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OpenPmsDentalBusiness;

namespace UnitTestsCore {
	public class GroupPermissionT {
		//<summary>Deletes everything from the grouppermission table.  Does not truncate the table so that PKs are not reused on accident.</summary>
		public static void ClearGroupPermissionTable() {
			//The first ~300 group permissions are from the original SQL dump (and initialization) and need to stick around no matter what.
			string command="DELETE FROM grouppermission WHERE GroupPermNum >= 293";
			DataCore.NonQ(command);
			//The grants of the program's own permissions are in forkgrouppermission (FORK-ROWS); the fork grant steps wrote them after the ~300 rows
			//above, so they went with them before they moved.
			if(GroupPermissions.HasForkTable()) {
				DataCore.NonQ("DELETE FROM "+GroupPermissions.TABLE_FORK_GROUP_PERMISSION);
			}
		}
	}
}
