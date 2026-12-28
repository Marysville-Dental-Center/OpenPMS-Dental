// The insurance setup and fees area: the checks of Database Maintenance that fix its tables, each on what it looks for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ApiTrialTests.Actions {
	public static class InsuranceSetupMaintenanceActions {
		///<summary>A key that no row has.</summary>
		private const string GONE="987654321";

		public static readonly TrialAction[] Actions=new[] {
			Make(nameof(DatabaseMaintenances.BenefitsWithExactDuplicatesForInsPlan),
				"INSERT INTO benefit (PlanNum,CovCatNum,BenefitType,Percent,MonetaryAmt,TimePeriod,CoverageLevel) VALUES ({plan},1,1,50,-1,2,0),({plan},1,1,50,-1,2,0)"),
			Make(nameof(DatabaseMaintenances.CanadaCarriersCdaMissingInfo),"INSERT INTO carrier (CarrierName,ElectID,IsCDA,CDAnetVersion,CanadianSupportedTypes) VALUES ('Example Life','000016',1,'',0)"),
			Make(nameof(DatabaseMaintenances.DiscountPlanSubWithInvalidDiscountPlanNum),"INSERT INTO discountplansub (DiscountPlanNum,PatNum,DateEffective,DateTerm,SubNote) VALUES ("
				+GONE+",{patient},CURDATE(),'0001-01-01','')"),
			Make(nameof(DatabaseMaintenances.FeeDeleteDuplicates),"INSERT INTO fee (FeeSched,CodeNum,Amount) SELECT {feesched},CodeNum,Amount FROM fee WHERE FeeSched={feesched}"),
			Make(nameof(DatabaseMaintenances.FeeDeleteForInvalidProc),"INSERT INTO fee (FeeSched,CodeNum,Amount) VALUES ({feesched},"+GONE+",25)"),
			Make(nameof(DatabaseMaintenances.FeeScheduleHiddenWithPatient),"UPDATE feesched SET IsHidden=1 WHERE FeeSchedNum={feesched}","UPDATE patient SET FeeSched={feesched} WHERE PatNum={patient}"),
			Make(nameof(DatabaseMaintenances.InsPlanInvalidCarrier),"UPDATE insplan SET CarrierNum="+GONE+" WHERE PlanNum={plan}"),
			Make(nameof(DatabaseMaintenances.InsPlanNoClaimForm),"UPDATE insplan SET ClaimFormNum=0 WHERE PlanNum={plan}"),
			Make(nameof(DatabaseMaintenances.PatPlanDeleteWithInvalidInsSubNum),"INSERT INTO patplan (PatNum,Ordinal,InsSubNum) VALUES ({patient},2,"+GONE+")"),
			Make(nameof(DatabaseMaintenances.PatPlanDeleteWithInvalidPatNum),"INSERT INTO patplan (PatNum,Ordinal,InsSubNum) VALUES ("+GONE+",1,{inssub})"),
			Make(nameof(DatabaseMaintenances.PatPlanOrdinalZeroToOne),"UPDATE patplan SET Ordinal=0 WHERE PatPlanNum={patplan}"),
			Make(nameof(DatabaseMaintenances.PatPlanOrdinalTwoToOne),"UPDATE patplan SET Ordinal=2 WHERE PatPlanNum={patplan}"),
			Make(nameof(DatabaseMaintenances.InsPendingWithInvalidPatient),"INSERT INTO inspending (PatNum,PatNumSubscriber,Ordinal,CarrierName) VALUES ("+GONE+","+GONE+",1,'Example Pending Plan')"),
			Make(nameof(DatabaseMaintenances.InsVerifyRedundantEntries),"INSERT INTO insverify (DateLastVerified,UserNum,VerifyType,FKey,Note) VALUES (CURDATE()-INTERVAL 40 DAY,1,1,{plan},'Older'),"
				+"(CURDATE()-INTERVAL 80 DAY,1,2,{patplan},'Oldest'),(CURDATE()-INTERVAL 20 DAY,1,2,{patplan},'Older')"),
			Make(nameof(DatabaseMaintenances.DatesNoZeros),"UPDATE inssub SET DateTerm='0000-00-00' WHERE InsSubNum={inssub}"),
		};

		private static TrialAction Make(string check,params string[] arrayCommands) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				InsuranceSetupRows.ArrangePlan(x);
				x.Keys["feesched"]=InsuranceSetupRows.NewFeeSched(FeeScheduleType.Normal,"Example Schedule",900,70);
				DataCore.NonQ("SET SESSION sql_mode=''");
				foreach(string command in arrayCommands) {
					DataCore.NonQ(x.Keys.Aggregate(command,(y,key) => y.Replace("{"+key.Key+"}",POut.Long(key.Value))));
				}
				FeeScheds.RefreshCache();
				Carriers.RefreshCache();
			},x => {
				MethodInfo methodInfo=typeof(DatabaseMaintenances).GetMethod(check)!;
				void Fix() {
					x.Say("The window's text",methodInfo.Invoke(null,methodInfo.GetParameters().Length==2 ? new object[] { true,DbmMode.Fix } : new object[] { true,DbmMode.Fix,0L }));
				}
				try {
					if(check==nameof(DatabaseMaintenances.CanadaCarriersCdaMissingInfo)) {
						InsuranceSetupRows.InCanada(Fix);
					}
					else {
						Fix();
					}
					DatabaseMaintenances.UpdateDateLastRun(check);//as the window does after a fix
				}
				catch(TargetInvocationException ex) when(ex.InnerException!=null) {
					System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}
	}
}
