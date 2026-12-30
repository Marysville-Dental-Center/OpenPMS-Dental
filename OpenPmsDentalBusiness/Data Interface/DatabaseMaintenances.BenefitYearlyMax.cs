// Database Maintenance check BenefitYearlyMaxWithInvalidBenefit (package YEARLY-MAX, docs/specs/yearly-maximum-mark.md): decisions about the yearly
// maximum whose benefit is gone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness {
	public partial class DatabaseMaintenances {
		///<summary>Rows of benefityearlymax whose benefit was deleted beside the program, or whose number belongs to another benefit now. They mean nothing already; Fix removes them.</summary>
		[DbmMethodAttr]
		public static string BenefitYearlyMaxWithInvalidBenefit(bool verbose,DbmMode dbmMode) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod(),verbose,dbmMode);
			}
			if(InsuranceMaintenance.IsFixRouted(dbmMode)) {
				return InsuranceMaintenance.RunFix(nameof(BenefitYearlyMaxWithInvalidBenefit),verbose);
			}
			const string FROM="FROM benefityearlymax WHERE NOT EXISTS(SELECT * FROM benefit WHERE benefit.BenefitNum=benefityearlymax.BenefitNum AND benefit.SecDateTEntry=benefityearlymax.BenefitDateTEntry)";
			string log="";
			switch(dbmMode) {
				case DbmMode.Check:
					int numFound=PIn.Int(Db.GetCount("SELECT COUNT(*) "+FROM));
					if(numFound>0 || verbose) {
						log+=Lans.g("FormDatabaseMaintenance","Decisions about the yearly maximum without their benefit found")+": "+numFound.ToString()+"\r\n";
					}
					break;
				case DbmMode.Fix:
					int numFixed=(int)Db.NonQ("DELETE "+FROM);
					if(numFixed>0 || verbose) {
						log+=Lans.g("FormDatabaseMaintenance","Decisions about the yearly maximum without their benefit deleted")+": "+numFixed.ToString()+"\r\n";
					}
					break;
			}
			return log;
		}
	}
}
