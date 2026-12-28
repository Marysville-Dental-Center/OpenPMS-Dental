// The recalls after an action that changes procedures or appointments: the API works them out in every build, so the direct side does it here, as the program did (ServedBefore).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace ApiTrialTests.Actions {
	public static class RecallRule {
		///<summary>For the areas whose saves end with the recalls. The rule runs only when the action changed what it reads: the patient's completed and existing work, or the appointments.
		///An action that calls a rule of its own is not changed by this one: the rule gives the same rows again.</summary>
		public static TrialAction Follow(TrialAction trialAction) {
			if(trialAction.ChangesNothing!="") {
				return trialAction;
			}
			System.Action<TrialContext> act=trialAction.Act;
			trialAction.Act=x => {
				if(!PatientCalls.IsDirect() || !x.Keys.TryGetValue("patient",out long patNum) || patNum==0) {
					act(x);
					return;
				}
				string workBefore=ReadWork(patNum);
				string visitsBefore=ReadVisits(patNum);
				act(x);
				if(Patients.GetPat(patNum)==null) {
					return;
				}
				if(ReadWork(patNum)!=workBefore) {
					ServedBefore.SynchRecalls(patNum);
				}
				else if(ReadVisits(patNum)!=visitsBefore) {
					ServedBefore.SynchRecallsScheduled(patNum);
				}
			};
			return trialAction;
		}

		///<summary>The cleaning (D1110) calls for the first type of recall, Prophy. The start's own triggers name codes nobody charts.</summary>
		public static void ArrangeTrigger() {
			DataCore.NonQ("INSERT INTO recalltrigger (RecallTypeNum,CodeNum) SELECT "+POut.Long(RecallTypes.ProphyType)+",CodeNum FROM procedurecode WHERE ProcCode='D1110' "
				+"AND CodeNum NOT IN (SELECT CodeNum FROM recalltrigger)");
			RecallTriggers.RefreshCache();
			RecallTypes.RefreshCache();
		}

		///<summary>A recall that is due since ten days.</summary>
		public static void ArrangeDue(long patNum) {
			DataCore.NonQ("INSERT INTO recall (PatNum,DateDueCalc,DateDue,DatePrevious,RecallInterval,Note,DateTStamp,RecallTypeNum) VALUES ("+POut.Long(patNum)
				+",CURDATE()-INTERVAL 10 DAY,CURDATE()-INTERVAL 10 DAY,CURDATE()-INTERVAL 200 DAY,393216,'',NOW(),"+POut.Long(RecallTypes.ProphyType)+")");
		}

		private static string ReadWork(long patNum) {
			return Read("SELECT ProcNum,ProcStatus,CodeNum,ProcDate FROM procedurelog WHERE ProcStatus IN (2,3,4) AND PatNum="+POut.Long(patNum)+" ORDER BY ProcNum");
		}

		private static string ReadVisits(long patNum) {
			return Read("SELECT ProcNum,AptNum FROM procedurelog WHERE ProcStatus!=6 AND PatNum="+POut.Long(patNum)+" ORDER BY ProcNum")
				+Read("SELECT AptNum,AptStatus,AptDateTime FROM appointment WHERE PatNum="+POut.Long(patNum)+" ORDER BY AptNum");
		}

		private static string Read(string command) {
			System.Text.StringBuilder stringBuilder=new System.Text.StringBuilder();
			foreach(System.Data.DataRow dataRow in DataCore.GetTable(command).Rows) {
				stringBuilder.Append(string.Join(",",dataRow.ItemArray)).Append(';');
			}
			return stringBuilder.ToString();
		}
	}
}
