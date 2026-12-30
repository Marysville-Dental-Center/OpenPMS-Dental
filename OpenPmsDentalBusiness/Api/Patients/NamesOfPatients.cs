// READS-SETUP (docs/port-notes/READS-SETUP.md): the names of some patients by their numbers, for a window whose rows have only the numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class NamesOfPatients {
		///<summary>Only the number and the names (LName, FName, MiddleI, Preferred) of these patients are for use: the rest is not the same both ways. A number without a patient is passed over.
		///Throws ApiException.</summary>
		public static List<Patient> Get(IEnumerable<long> enumerablePatNums) {
			List<long> listPatNums=enumerablePatNums.Where(x => x>0).Distinct().ToList();
			if(ApiRouting.IsReadRouted(ApiArea.Patients)) {
				return PatientRows.GetMany(listPatNums);
			}
			return OpenPmsDentalBusiness.Patients.GetLimForPats(listPatNums);
		}

		///<summary>The same of one patient; without names for a number without a patient. Never null. Throws ApiException.</summary>
		public static Patient GetOne(long patNum) {
			return Get(new[] { patNum }).FirstOrDefault()??new Patient();
		}
	}
}
