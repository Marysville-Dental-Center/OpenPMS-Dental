// DBM-LEDGER (docs/specs/api-ledger.md, section 9, 84): the balances of the families whose payments a tool of Database Maintenance changed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public partial class DatabaseMaintenances {
		///<summary>Ages the families of these patients once, after the changes. A failure undoes nothing: returns what to tell staff then, else "".</summary>
		private static string AgeFamiliesOf(List<long> listPatNums) {
			Meth.NoCheckMiddleTierRole();//Private method
			List<long> listPatNumsChanged=listPatNums.Where(x => x>0).Distinct().ToList();
			if(listPatNumsChanged.Count==0) {
				return "";
			}
			int countFamilies=listPatNumsChanged.Count;
			try {
				List<long> listGuarantorNums=Patients.GetGuarantorsForPatNums(listPatNumsChanged);
				countFamilies=listGuarantorNums.Count;
				if(countFamilies==0) {
					return "";
				}
				if(countFamilies==1 || Api.ApiRouting.IsRouted(Api.ApiArea.Statements)) {//one family needs no famaging table, and the API keeps no lock
					Ledgers.ComputeAging(listGuarantorNums,DateTime.Today);
					return "";
				}
				Prefs.RefreshCache();
				if(PrefC.IsAgingAllowedToStart()) {
					Prefs.UpdateString(PrefName.AgingBeginDateTime,POut.DateT(MiscData.GetNowDateTime(),false));//keeps others from starting aging
					Signalods.SetInvalid(InvalidType.Prefs);
					try {
						Ledgers.ComputeAging(listGuarantorNums,DateTime.Today);
					}
					finally {
						Prefs.UpdateString(PrefName.AgingBeginDateTime,"");
						Signalods.SetInvalid(InvalidType.Prefs);
					}
					return "";
				}
			}
			catch(Exception ex) {//whatever it is, the changes are made: it is told, not thrown
				Logger.WriteException(ex,"DatabaseMaintenance");
			}
			return Lans.g(_lanThis,"The balances of")+" "+countFamilies.ToString(CultureInfo.CurrentCulture)+" "+Lans.g(_lanThis,"families are not up to date yet: aging could not run now. "
				+"Run it in the A/R Manager or the Billing window.");
		}
	}
}
