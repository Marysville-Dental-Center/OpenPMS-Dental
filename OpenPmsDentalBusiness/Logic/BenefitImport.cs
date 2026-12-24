// Whose the benefits of an eligibility answer (271) are when they are imported in the insurance plan's window (docs/specs/api-insurance-setup.md, section 9, 60).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>The history of an insurance plan's window lists the answers about every family member on the plan, while the window is open for one of them.</summary>
	public static class BenefitImport {
		///<summary>Gives each picked benefit its owner and returns those to import: the subscriber's answer is the plan's own, and so is a family benefit of anybody's answer; any other
		///benefit of a dependent's answer is an override of that dependent. One of another patient than the window's stays out and is not changed. listPicked: each has a Benefitt.
		///isDependent: the answer is about somebody else than the subscriber. patPlanNum: the coverage the window is open for. isForItsPatient: the answer is about that coverage's
		///patient. countLeftOut: how many stay out.</summary>
		public static List<EB271> SetOwners(List<EB271> listPicked,long planNum,long patPlanNum,bool isDependent,bool isForItsPatient,out int countLeftOut) {
			List<EB271> listToImport=new List<EB271>();
			countLeftOut=0;
			foreach(EB271 eB271 in listPicked) {
				Benefit benefit=eB271.Benefitt;
				if(!isDependent || benefit.CoverageLevel==BenefitCoverageLevel.Family) {
					benefit.PlanNum=planNum;
				}
				else if(isForItsPatient) {
					benefit.PlanNum=0;//Must be 0 when setting PatPlanNum.
					benefit.PatPlanNum=patPlanNum;
				}
				else {
					countLeftOut++;
					continue;
				}
				listToImport.Add(eB271);
			}
			return listToImport;
		}

		///<summary>What the user is told when benefits stayed out. name: the patient the answer is about.</summary>
		public static string GetTextLeftOut(string name) {
			return Lans.g("FormEtrans270Edit","This answer is about")+" "+name+". "+Lans.g("FormEtrans270Edit","Open")+" "+name
				+Lans.g("FormEtrans270Edit","'s insurance plan to import the individual benefits.");
		}
	}
}
