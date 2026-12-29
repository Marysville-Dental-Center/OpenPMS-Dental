using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness {
	///<summary>The Trojan benefit service's queries. The Trojan Express Collect queries (last procedure and payment dates, the export file number)
	///went with that bridge, which Open Dental 26.2 deprecated because the service is no longer offered (P262-LINKS).</summary>
	public class TrojanQueries {

		///<summary>Get the list of records for the pending plan deletion report for plans that need to be brought to the patient's attention.</summary>
		public static DataTable GetPendingDeletionTable(Collection<string[]> deletePatientRecords) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),deletePatientRecords);
			}
			return GetPendingDeletion(deletePatientRecords);
		}

		///<summary>Get the list of records for the pending plan deletion report for plans which need to be bought to Trojan's attention.</summary>
		public static DataTable GetPendingDeletionTableTrojan(Collection<string[]> deleteTrojanRecords) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),deleteTrojanRecords);
			}
			return GetPendingDeletion(deleteTrojanRecords);
		}

		///<summary>The patients covered by the plans with the Trojan IDs of the records, one row each. The IDs come from Trojan's file. A blank one is left out: it would be the ID of
		///every plan that is not Trojan's (api-insurance-setup.md, bug 54).</summary>
		private static DataTable GetPendingDeletion(Collection<string[]> collectionRecords) {
			Meth.NoCheckMiddleTierRole();//Private method.
			List<OdSqlParameter> listParameters=collectionRecords.Select(x => x[TrojanDeletedPlans.IndexTrojanID]).Where(x => TrojanDeletedPlans.IsTrojanID(x)).Distinct()
				.Select((x,i) => new OdSqlParameter("paramTrojanID"+i,OdDbType.Text,x)).ToList();
			if(listParameters.Count==0) {
				return new DataTable();
			}
			string command="SELECT DISTINCT "+
					"p.FName,"+
					"p.LName,"+
					"p.FName,"+
					"p.LName,"+
					"p.SSN,"+
					"p.Birthdate,"+
					"i.GroupNum,"+
					"s.SubscriberID,"+
					"i.TrojanID,"+
					"CASE i.EmployerNum WHEN 0 THEN '' ELSE e.EmpName END,"+
					"CASE i.EmployerNum WHEN 0 THEN '' ELSE e.Phone END,"+
					"c.CarrierName,"+
					"c.Phone "+
					"FROM patient p,insplan i,employer e,carrier c,inssub s "+
					"WHERE p.PatNum=s.Subscriber AND "+
					"i.TrojanID IN ("+string.Join(",",listParameters.Select(x => DbHelper.ParamChar+x.ParameterName))+") AND i.TrojanID!='' AND "+
					"i.CarrierNum=c.CarrierNum AND "+
					"s.PlanNum=i.PlanNum AND "+
					"(i.EmployerNum=e.EmployerNum OR i.EmployerNum=0) AND "+
					"(SELECT COUNT(*) FROM patplan a WHERE a.PatNum=p.PatNum AND a.InsSubNum=s.InsSubNum) > 0 "+
					"ORDER BY i.TrojanID,p.LName,p.FName";
			return Db.GetTable(command,listParameters);
		}

		///<summary>Null when there is none, and for a blank ID, which is that of every plan that is not Trojan's (api-insurance-setup.md, bug 54).</summary>
		public static InsPlan GetPlanWithTrojanID(string trojanID){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<InsPlan>(MethodBase.GetCurrentMethod(),trojanID);
			}
			if(!TrojanDeletedPlans.IsTrojanID(trojanID)) {
				return null;
			}
			string command="SELECT * FROM insplan WHERE TrojanID = '"+POut.String(trojanID)+"' AND TrojanID != ''";
			return Crud.InsPlanCrud.SelectOne(command);
		}

		///<summary>This returns the number of plans affected.</summary>
		public static void UpdatePlan(TrojanObject troj,long planNum,bool updateBenefits) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),troj,planNum,updateBenefits);
				return;
			}
			InsuranceCalls.CheckDirect("TrojanQueries.UpdatePlan");
			long employerNum=Employers.GetEmployerNum(troj.ENAME);
			string command;
			//for(int i=0;i<planNums.Count;i++) {
			command="UPDATE insplan SET "
				+"EmployerNum="  +POut.Long  (employerNum)+", "
				+"GroupName='"   +POut.String(InsPlans.FitGroupName(troj.PLANDESC))+"', "
				+"GroupNum='"    +POut.String(InsPlans.FitGroupNum(troj.POLICYNO))+"', "
				+"CarrierNum= "  +POut.Long  (troj.CarrierNum)+" "
				+"WHERE PlanNum="+POut.Long  (planNum);
			Db.NonQ(command);
			command=$@"UPDATE insbluebook SET
				insbluebook.GroupNum='{POut.String(troj.POLICYNO)}',
				insbluebook.CarrierNum={POut.Long(troj.CarrierNum)}
				WHERE insbluebook.PlanNum={POut.Long(planNum)}";
			Db.NonQ(command);
			command="UPDATE inssub SET "
				+"BenefitNotes='"+POut.String(troj.BenefitNotes)+"' "
				+"WHERE PlanNum="+POut.Long(planNum);
			Db.NonQ(command);
			if(updateBenefits) {
				BenefitYearlyMaxes.CarryOver(Benefits.GetForPlanOrPatPlan(planNum,0),troj.BenefitList);
				//clear benefits
				BenefitYearlyMaxes.DeleteForBenefits("PlanNum="+POut.Long(planNum));
				command="DELETE FROM benefit WHERE PlanNum="+POut.Long(planNum);
				Db.NonQ(command);
				//benefitList
				for(int j=0;j<troj.BenefitList.Count;j++) {
					troj.BenefitList[j].PlanNum=planNum;
					Benefits.Insert(troj.BenefitList[j]);
				}
				InsPlans.ComputeEstimatesForTrojanPlan(planNum);
			}
		}

	}

	///<summary>This is used as a container for plan and benefit info coming in from Trojan.</summary>
	[Serializable()]
	public class TrojanObject {
		///<summary>TrojanID</summary>
		public string TROJANID;
		///<summary>Employer name</summary>
		public string ENAME;
		///<summary>GroupName</summary>
		public string PLANDESC;
		///<summary>Carrier phone</summary>
		public string ELIGPHONE;
		///<summary>GroupNum</summary>
		public string POLICYNO;
		///<summary>Accepts eclaims</summary>
		public bool ECLAIMS;
		///<summary>ElectID</summary>
		public string PAYERID;
		///<summary>CarrierName</summary>
		public string MAILTO;
		///<summary>Address</summary>
		public string MAILTOST;
		///<summary>City</summary>
		public string MAILCITYONLY;
		///<summary>State</summary>
		public string MAILSTATEONLY;
		///<summary>Zip</summary>
		public string MAILZIPONLY;
		///<summary>The only thing that will be missing from these benefits is the PlanNum.</summary>
		public List<Benefit> BenefitList;
		///<summary>This can be filled at some point based on the carrier fields.</summary>
		public long CarrierNum;
		///<summary></summary>
		public string BenefitNotes;
		///<summary></summary>
		public string PlanNote;
		///<summary></summary>
		public int MonthRenewal;
	}


}
