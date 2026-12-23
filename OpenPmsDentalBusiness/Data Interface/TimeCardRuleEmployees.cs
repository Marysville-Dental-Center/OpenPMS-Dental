// BUGS-TIME (docs/specs/api-accounting-time-supplies.md, section 9, 6): the employees a time card rule can be given to in its window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The employee list of the Time Card Rule window.</summary>
	public static class TimeCardRuleEmployees {
		///<summary>The employees shown, and the rule's own when they are not among them (hidden, or of another clinic). A rule for everyone (0), or of an
		///employee who was deleted, adds nobody.</summary>
		public static List<Employee> GetForEdit(List<Employee> listEmployeesShown,long employeeNumRule,Func<long,Employee?> funcGetEmployee) {
			Meth.NoCheckMiddleTierRole();
			List<Employee> listEmployees=listEmployeesShown.ToList();
			if(employeeNumRule==0 || listEmployees.Any(x => x.EmployeeNum==employeeNumRule)) {
				return listEmployees;
			}
			Employee? employee=funcGetEmployee(employeeNumRule);
			if(employee!=null) {
				listEmployees.Add(employee);
			}
			return listEmployees;
		}
	}
}
