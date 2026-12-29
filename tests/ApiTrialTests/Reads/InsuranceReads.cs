// READS-G10: insurance plans (docs/port-notes/READS-INS.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace ApiTrialTests.Reads {
	public static class InsuranceReads {
		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Select Insurance Plan") { Covers=new[] { "InsPlanChoices.Read" },Operations=new[] { ApiOperations.GetInsPlansToChoose },
				Rights=new[] { EnumPermType.AccountModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.ClaimView,EnumPermType.FamilyModule,EnumPermType.ImagingModule,EnumPermType.ManageModule,
					EnumPermType.TPModule },
				Cases=x => GetPatNums(x).Select(patNum => new ReadCase("PatNum "+patNum,() => InsPlanChoices.Read(patNum)) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME+"."+nameof(InsPlanChoices.Items)]=nameof(InsPlanChoice.InsSubNum) } } }) };
		}

		///<summary>A few of each kind. The window opens for a patient who is there, so one who is gone is none of them.</summary>
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			const string COVERAGES="SELECT DISTINCT p.PatNum FROM patplan INNER JOIN patient p ON p.PatNum=patplan.PatNum INNER JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum LEFT JOIN patient s ON s.PatNum=inssub.Subscriber "
				+"LEFT JOIN insplan ON insplan.PlanNum=inssub.PlanNum WHERE ";
			//The families with the most subscriptions
			Add("SELECT g.PatNum FROM inssub INNER JOIN patient p ON p.PatNum=inssub.Subscriber INNER JOIN patient g ON g.PatNum=p.Guarantor GROUP BY g.PatNum ORDER BY COUNT(*) DESC,g.PatNum LIMIT 3");
			//With several coverages, and with exactly one, which some windows take without asking
			Add("SELECT p.PatNum FROM patplan INNER JOIN patient p ON p.PatNum=patplan.PatNum GROUP BY p.PatNum HAVING COUNT(*)>1 ORDER BY COUNT(*) DESC,p.PatNum LIMIT 2");
			Add("SELECT p.PatNum FROM patplan INNER JOIN patient p ON p.PatNum=patplan.PatNum GROUP BY p.PatNum HAVING COUNT(*)=1 ORDER BY p.PatNum LIMIT 2");
			//Covered by somebody of another family, by somebody who is gone, and by a plan that is gone
			Add(COVERAGES+"s.Guarantor!=p.Guarantor ORDER BY p.PatNum DESC LIMIT 2");
			Add(COVERAGES+"s.PatNum IS NULL ORDER BY p.PatNum LIMIT 1");
			Add(COVERAGES+"insplan.PlanNum IS NULL ORDER BY p.PatNum LIMIT 2");
			//Nobody of the family has or had insurance
			Add("SELECT PatNum FROM patient WHERE PatStatus=0 AND Guarantor NOT IN (SELECT f.Guarantor FROM patient f WHERE f.PatNum IN (SELECT PatNum FROM patplan) OR f.PatNum IN (SELECT Subscriber FROM inssub)) "
				+"ORDER BY PatNum LIMIT 1");
			return listPatNums.Distinct().ToList();
		}
	}
}
