// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "What the automations ask"): which automations are to happen, in one question to the OpenPMS API. It looks at the conditions itself and
// answers only which are met, so nobody needs a right for what a condition looks at. What an automation does stays with the program and its saves.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>One trigger for one patient. Asks when the first automation with something to look at comes, and only then.</summary>
	public sealed class AutomationsAsked {
		public static bool IsOn() {
			return ClinicalCalls.IsPlainReadOn();
		}

		private readonly long _patNum;
		private readonly EnumAutomationTrigger _automationTrigger;
		private readonly List<string>? _listProcCodes;
		private readonly object? _triggerObj;
		private AutomationsToRun? _automationsToRun;
		private bool _isSheetNew;

		///<param name="triggerObj">The prescriptions written (List of RxPat) or the lines of the claim (List of ClaimProc). Their numbers are sent: they are stored before an automation is triggered.</param>
		public AutomationsAsked(long patNum,EnumAutomationTrigger automationTrigger,List<string>? listProcCodes,object? triggerObj) {
			_patNum=patNum;
			_automationTrigger=automationTrigger;
			_listProcCodes=listProcCodes;
			_triggerObj=triggerObj;
		}

		///<summary>For an automation of this trigger and its codes: whether its conditions are met. Throws ApiException.</summary>
		public bool IsMet(Automation automation,List<AutomationCondition> listAutomationConditions) {
			if(listAutomationConditions.Count==0) {
				return true;
			}
			if(_isSheetNew && listAutomationConditions.Any(x => x.CompareField==AutoCondField.NeedsSheet)) {//an automation before this one showed a sheet, which may be the one it needs
				_automationsToRun=null;
			}
			return Get().Items.Any(x => x.AutomationNum==automation.AutomationNum);
		}

		///<summary>An automation showed a sheet.</summary>
		public void NoteSheetShown() {
			_isSheetNew=true;
		}

		///<summary>Of an automation that prints a referral letter: who referred the patient; 0 for nobody.</summary>
		public long GetReferralNum(long automationNum) {
			return Get().Items.FirstOrDefault(x => x.AutomationNum==automationNum)?.ReferralNum??0;
		}

		private AutomationsToRun Get() {
			if(_automationsToRun!=null) {
				return _automationsToRun;
			}
			List<(string name,string value)> listQuery=new List<(string name,string value)> { ("PatNum",_patNum.ToString(CultureInfo.InvariantCulture)),("Trigger",_automationTrigger.ToString()) };
			if(_listProcCodes!=null && _listProcCodes.Count>0) {
				listQuery.Add(("ProcCodes",string.Join(",",_listProcCodes.Distinct())));
			}
			if(_triggerObj is List<RxPat> listRxPats) {
				List<long> listRxNums=listRxPats.Select(x => x.RxNum).Where(x => x>0).Distinct().ToList();
				if(listRxNums.Count>0) {
					listQuery.Add(("RxNums",string.Join(",",listRxNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))));
				}
				if(listRxPats.Any(x => x.RxNum<=0 && x.IsControlled)) {//a medication that the patient reported to the electronic prescribing service: no prescription, so it has no number
					listQuery.Add(("HasControlledWithoutRx","true"));
				}
			}
			else if(_triggerObj is List<DbClaimProc> listClaimProcs && listClaimProcs.Any(x => x.ClaimNum>0)) {
				listQuery.Add(("ClaimNum",listClaimProcs.First(x => x.ClaimNum>0).ClaimNum.ToString(CultureInfo.InvariantCulture)));
			}
			_isSheetNew=false;
			_automationsToRun=ClinicalCalls.Read<AutomationsToRun>(ApiOperations.ListAutomationsToRun,null,listQuery.ToArray()).Value!;
			return _automationsToRun;
		}
	}
}
