// The checks of Database Maintenance that the claims area's service runs (docs/specs/claims-move-program.md, G12): each fixes the old rows of the start that it finds, and one it is given here.
// They come last in the area's list, because they put right what the other actions need wrong.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClaimsWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ClaimsMaintenanceActions {
		///<summary>A key that no table has.</summary>
		private const string GONE="6999999";
		private const string OF_CLAIM=" WHERE ClaimNum={claim}";
		private const string OF_FILLING=" WHERE ProcNum={filling} AND ClaimNum={claim}";
		///<summary>An estimate of the filling that is on no claim.</summary>
		private const string ESTIMATE="UPDATE claimproc SET ClaimNum=0,Status=6 WHERE ProcNum={filling}";

		public static readonly TrialAction[] Actions=new[] {
			Make(nameof(DatabaseMaintenances.ClaimDeleteWithNoClaimProcs),"DELETE FROM claimproc"+OF_CLAIM),
			Make(nameof(DatabaseMaintenances.ClaimPaymentCheckAmt),"UPDATE claimpayment SET CheckAmt=550 WHERE ClaimPaymentNum={check}"),
			Make(nameof(DatabaseMaintenances.ClaimPaymentDetachMissingDeposit),"UPDATE claimpayment SET DepositNum="+GONE+" WHERE ClaimPaymentNum={check}"),
			Make(nameof(DatabaseMaintenances.ClaimProcDateNotMatchCapComplete),"UPDATE claimproc SET Status=7,ClaimPaymentNum=0,DateCP=CURDATE()"+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcDateNotMatchPayment),"UPDATE claimproc SET DateCP=CURDATE()-INTERVAL 3 DAY"+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcDeleteCapEstimateWithProcComplete),"UPDATE claimproc SET Status=8,ClaimNum=0,ClaimPaymentNum=0,InsPayAmt=0"+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcDeleteDroppedInsPlanEstimates),ESTIMATE,"DELETE FROM patplan WHERE PatNum={patient}",
				"DELETE FROM inseditpatlog"),//its lines name the plan's number, which is another on each side
			Make(nameof(DatabaseMaintenances.ClaimProcDeleteDuplicateEstimateForSameInsPlan),
				"INSERT INTO claimproc (ProcNum,PatNum,ProvNum,PlanNum,InsSubNum,Status,ProcDate,DateCP,InsPayEst) SELECT ProcNum,PatNum,ProvNum,PlanNum,InsSubNum,6,ProcDate,DateCP,100 FROM claimproc"+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcDeleteEstimateWithInvalidProcNum),ESTIMATE,"UPDATE claimproc SET ProcNum="+GONE+" WHERE ProcNum={filling}"),
			Make(nameof(DatabaseMaintenances.ClaimProcDeleteInvalidAdjustments),"INSERT INTO claimproc (PatNum,PlanNum,Status,ProcDate,InsPayAmt) VALUES ({patient},"+GONE+",3,CURDATE(),100)"),
			Make(nameof(DatabaseMaintenances.ClaimProcDeleteMismatchPatNum),ESTIMATE,"UPDATE claimproc SET PatNum={other},InsPayAmt=0,WriteOff=0 WHERE ProcNum={filling}"),
			Make(nameof(DatabaseMaintenances.ClaimProcDeleteWithInvalidClaimNum),"UPDATE claimproc SET InsPayAmt=0,WriteOff=0,ClaimPaymentNum=0,ClaimNum="+GONE+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcEstNoBillIns),"UPDATE claimproc SET NoBillIns=1,InsPayEst=100"+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcEstWithInsPaidAmt),ESTIMATE,"UPDATE claimproc SET InsPayAmt=20 WHERE ProcNum={filling}"),
			Make(nameof(DatabaseMaintenances.ClaimProcEstimateAttachedToGroupNote),ESTIMATE,"UPDATE claimproc SET ClaimPaymentNum=0 WHERE ProcNum={filling}",
				"UPDATE procedurelog SET CodeNum=(SELECT CodeNum FROM procedurecode WHERE ProcCode='~GRP~'),ProcStatus=3 WHERE ProcNum={filling}"),
			Make(nameof(DatabaseMaintenances.ClaimProcPatNumMissing),"UPDATE claimproc SET PatNum=0,InsPayAmt=0,WriteOff=0"+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcProvNumMissing),ESTIMATE,"UPDATE claimproc SET ProvNum=0 WHERE ProcNum={filling}"),
			Make(nameof(DatabaseMaintenances.ClaimProcTotalPaymentWithInvalidDate),"INSERT INTO claimproc (ProcNum,ClaimNum,PatNum,PlanNum,InsSubNum,Status,InsPayAmt,ProcDate) "
				+"VALUES (0,{claim},{patient},{plan},{inssub},1,10,'0001-01-01')"),
			Make(nameof(DatabaseMaintenances.ClaimProcUpdateStatusWithInvalidClaim),"UPDATE claimproc SET ClaimNum=0,Status=0,InsPayAmt=0,WriteOff=0,ClaimPaymentNum=0"+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcWithInvalidClaimNum),"UPDATE claimproc SET ClaimNum="+GONE+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcWithInvalidClaimPaymentNum),"UPDATE claimproc SET ClaimPaymentNum="+GONE+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcWithInvalidPayPlanNum),"UPDATE claimproc SET PayPlanNum="+GONE+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcWithInvalidProvNum),"UPDATE claimproc SET ProvNum="+GONE+OF_FILLING),
			Make(nameof(DatabaseMaintenances.ClaimProcWithInvalidSubNum),ESTIMATE,"UPDATE claimproc SET InsSubNum="+GONE+" WHERE ProcNum={filling}"),
			Make(nameof(DatabaseMaintenances.ClaimWithInvalidInsSub),"UPDATE claim SET PlanNum=0,InsSubNum="+GONE+OF_CLAIM),
			Make(nameof(DatabaseMaintenances.ClaimWithInvalidPatNum),"UPDATE claim SET PatNum="+GONE+OF_CLAIM),
			Make(nameof(DatabaseMaintenances.ClaimWithInvalidProvTreat),"UPDATE claim SET ProvTreat="+GONE+OF_CLAIM),
			Make(nameof(DatabaseMaintenances.ClaimWriteoffSum),"UPDATE claimproc SET WriteOff=30"+OF_FILLING,"UPDATE claim SET WriteOff=0"+OF_CLAIM),
			Make(nameof(DatabaseMaintenances.Etrans835AttachWithInvalidClaimNum),"INSERT INTO etrans835attach (EtransNum,ClaimNum,ClpSegmentIndex,DateTimeEntry) VALUES ("+GONE+","+GONE+",9,NOW())"),
			Make(nameof(DatabaseMaintenances.TablesWithClinicNumNegative),"UPDATE claim SET ClinicNum=-1"+OF_CLAIM,"UPDATE claimproc SET ClinicNum=-1"+OF_CLAIM),
		};

		///<summary>The action of the same check, which comes before the races, has put the old rows right: here the check finds the claim of the race alone.</summary>
		public static readonly TrialRace[] Races=new[] {
			new TrialRace("A claim is saved while Database Maintenance corrects its write-off",x => {
				ArrangeCheck(x);
				DataCore.NonQ("UPDATE claimproc SET WriteOff=30 WHERE ProcNum="+POut.Long(x.Keys["filling"])+" AND ClaimNum="+POut.Long(x.Keys["claim"]));
				DataCore.NonQ("UPDATE claim SET WriteOff=0 WHERE ClaimNum="+POut.Long(x.Keys["claim"]));
			},x => Edit(x,form => Type(form,"textNote","First")),x => MaintenanceActions.Fix(x,nameof(DatabaseMaintenances.ClaimWriteoffSum)),x => {
				x.Say("The claim's note",Claims.GetClaim(x.Keys["claim"]).ClaimNote);
				ClaimsActions.SayAfter(x);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
		};

		///<summary>arrayCommands: what makes the wrong row; {claim} is the key of that row.</summary>
		private static TrialAction Make(string check,params string[] arrayCommands) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				ArrangeCheck(x);
				x.Keys["other"]=Rows.NewPatient(fName:"Kim").PatNum;
				foreach(string command in arrayCommands) {
					DataCore.NonQ(x.Keys.Aggregate(command,(y,key) => y.Replace("{"+key.Key+"}",POut.Long(key.Value))));
				}
			},x => MaintenanceActions.Fix(x,check)) { User=TrialUser.Administrator,Permission=EnumPermType.Setup,
				ChangesNothing=check==nameof(DatabaseMaintenances.ClaimPaymentCheckAmt) ? "the check only tells of it: staff put it right" : "" };
		}
	}
}
